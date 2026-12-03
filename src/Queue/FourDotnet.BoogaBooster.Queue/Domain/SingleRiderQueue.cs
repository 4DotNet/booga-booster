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
    /// Whether <paramref name="count"/> more single riders would still fit without
    /// exceeding <see cref="MaxPeople"/>.
    /// </summary>
    public bool CanAccept(int count)
    {
        if (count < 1)
        {
            return false;
        }

        lock (_gate)
        {
            return _people.Count + count <= MaxPeople;
        }
    }

    /// <summary>Appends <paramref name="person"/> at the back of the line.</summary>
    /// <exception cref="DomainValidationException">The line is already at <see cref="MaxPeople"/>.</exception>
    public void Enqueue(Person person)
    {
        ArgumentNullException.ThrowIfNull(person);

        lock (_gate)
        {
            if (_people.Count + 1 > MaxPeople)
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

            MarkChanged(taken.Count > 0);
            return taken;
        }
    }

    /// <summary>
    /// Puts <paramref name="people"/> back at the head of the line, keeping their
    /// original relative order, so they are the next to be taken. Deliberately
    /// ignores <see cref="MaxPeople"/>: these guests already held a place in line.
    /// </summary>
    public void RequeueFront(IReadOnlyList<Person> people)
    {
        ArgumentNullException.ThrowIfNull(people);

        if (people.Count == 0)
        {
            return;
        }

        lock (_gate)
        {
            for (var i = people.Count - 1; i >= 0; i--)
            {
                _people.AddFirst(people[i]);
            }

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
