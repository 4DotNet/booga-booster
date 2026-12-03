using FourDotnet.BoogaBooster.Core;

namespace FourDotnet.BoogaBooster.Queue.Domain;

/// <summary>
/// Aggregate root for a single ride's single-riders line (ADR-0003): individual
/// guests who agreed to be seated beside a stranger, in arrival order. It is kept
/// apart from <see cref="RideQueue"/> on purpose — a <em>group of one</em> never
/// consented to share a gondola, a single rider did — so the two lines never share
/// ordering or capacity. All mutation goes through intent-revealing methods under a
/// per-ride lock.
/// </summary>
public sealed class SingleRiderQueue : DomainModel
{
    private readonly Lock _gate = new();
    private readonly LinkedList<Person> _people = new();

    // Places still held by riders taken for boarding but not yet confirmed seated or
    // returned. They count against MaxPeople so a failed boarding can always put its
    // riders back without overfilling the line.
    private int _reserved;

    public SingleRiderQueue(Guid rideId, int maxPeople)
        : base(isNew: true)
    {
        if (rideId == Guid.Empty)
        {
            throw new DomainValidationException("Ride id is required.");
        }

        if (maxPeople < 1)
        {
            throw new DomainValidationException("Maximum single-riders line length must be at least one.");
        }

        RideId = rideId;
        MaxPeople = maxPeople;
    }

    public Guid RideId { get; private set; }

    /// <summary>The maximum number of single riders that may wait at once.</summary>
    public int MaxPeople { get; private set; }

    /// <summary>The number of single riders currently waiting.</summary>
    public int PeopleWaiting
    {
        get
        {
            lock (_gate)
            {
                return _people.Count;
            }
        }
    }

    /// <summary>
    /// The number of places held by riders taken for boarding whose seating has been
    /// neither confirmed (<see cref="ConfirmBoarded"/>) nor undone
    /// (<see cref="RequeueFront"/>).
    /// </summary>
    public int PlacesReserved
    {
        get
        {
            lock (_gate)
            {
                return _reserved;
            }
        }
    }

    /// <summary>
    /// Whether <paramref name="count"/> more single riders would still fit without
    /// exceeding <see cref="MaxPeople"/>, counting the places reserved for riders
    /// that are being boarded.
    /// </summary>
    public bool CanAccept(int count)
    {
        if (count < 1)
        {
            return false;
        }

        lock (_gate)
        {
            return _people.Count + _reserved + count <= MaxPeople;
        }
    }

    /// <summary>Appends <paramref name="person"/> at the back of the line.</summary>
    /// <exception cref="DomainValidationException">
    /// The line, together with the places reserved for riders being boarded, is
    /// already at <see cref="MaxPeople"/>.
    /// </exception>
    public void Enqueue(Person person)
    {
        ArgumentNullException.ThrowIfNull(person);

        lock (_gate)
        {
            if (_people.Count + _reserved + 1 > MaxPeople)
            {
                throw new DomainValidationException(
                    $"Ride {RideId} single-riders line is full: the maximum is {MaxPeople}.");
            }

            _people.AddLast(person);
            MarkChanged();
        }
    }

    /// <summary>
    /// Removes and returns up to <paramref name="count"/> people from the front, in
    /// arrival order. Returns an empty list — never throws — for a count of zero or
    /// less or an empty line, and everyone waiting when asked for more than that.
    /// The aggregate is marked changed only when somebody was actually removed.
    /// <para>
    /// The places of the people taken stay <em>reserved</em> until the boarding is
    /// settled: <see cref="ConfirmBoarded"/> releases them once the riders are seated,
    /// and <see cref="RequeueFront"/> turns them back into waiting places when
    /// seating fails. New arrivals cannot take a reserved place in the meantime.
    /// </para>
    /// </summary>
    public IReadOnlyList<Person> TakeUpTo(int count)
    {
        if (count <= 0)
        {
            return [];
        }

        lock (_gate)
        {
            var taken = new List<Person>(Math.Min(count, _people.Count));
            while (taken.Count < count && _people.First is { } first)
            {
                taken.Add(first.Value);
                _people.RemoveFirst();
            }

            _reserved += taken.Count;
            MarkChanged(taken.Count > 0);
            return taken;
        }
    }

    /// <summary>
    /// Settles a successful boarding: releases the places reserved for
    /// <paramref name="count"/> riders taken by <see cref="TakeUpTo"/> who are now
    /// seated, so new arrivals may use them.
    /// </summary>
    /// <exception cref="DomainValidationException">
    /// <paramref name="count"/> is negative or exceeds the places currently reserved.
    /// </exception>
    public void ConfirmBoarded(int count)
    {
        lock (_gate)
        {
            if (count < 0 || count > _reserved)
            {
                throw new DomainValidationException(
                    $"Cannot confirm {count} boarded single rider(s): {_reserved} place(s) are reserved.");
            }

            if (count == 0)
            {
                return;
            }

            _reserved -= count;
            MarkChanged();
        }
    }

    /// <summary>
    /// Puts <paramref name="people"/> back at the head of the line, keeping their
    /// original relative order, so they are the next to be taken. They return into
    /// the places reserved for them by <see cref="TakeUpTo"/>, so the line never
    /// exceeds <see cref="MaxPeople"/> and no new arrival can have taken their place.
    /// </summary>
    /// <exception cref="DomainValidationException">
    /// More people are returned than places are reserved — they were never taken
    /// from this line.
    /// </exception>
    public void RequeueFront(IReadOnlyList<Person> people)
    {
        ArgumentNullException.ThrowIfNull(people);

        if (people.Count == 0)
        {
            return;
        }

        lock (_gate)
        {
            if (people.Count > _reserved)
            {
                throw new DomainValidationException(
                    $"Cannot return {people.Count} single rider(s): only {_reserved} place(s) are reserved.");
            }

            for (var i = people.Count - 1; i >= 0; i--)
            {
                _people.AddFirst(people[i]);
            }

            _reserved -= people.Count;
            MarkChanged();
        }
    }

    /// <summary>Returns the people currently waiting, in arrival order.</summary>
    public IReadOnlyList<Person> SnapshotPeople()
    {
        lock (_gate)
        {
            return [.. _people];
        }
    }
}
