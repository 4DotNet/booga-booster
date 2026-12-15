using FourDotnet.BoogaBooster.Core;

namespace FourDotnet.BoogaBooster.Queue.Domain;

/// <summary>
/// Aggregate root for a single ride's single-riders line (pragmatic-domain-driven-design):
/// individual guests, each waiting on their own, who accept being seated next to a
/// stranger. Held apart from the ride's <see cref="RideQueue"/> on purpose — a party
/// of one in the group queue never consented to sharing a gondola, a single rider
/// did, so the two are different types with independent order and capacity.
/// Riders are interchangeable for boarding, so they leave the line in bulk from the
/// front rather than by identity. A per-ride lock protects ordering against
/// concurrent filling, taking and reads.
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

    /// <summary>The maximum number of individuals that may wait in this line at once.</summary>
    public int MaxPeople { get; private set; }

    /// <summary>The number of individuals currently waiting.</summary>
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
    /// Whether <paramref name="count"/> more individuals would still fit without
    /// exceeding <see cref="MaxPeople"/>. A count below one never fits.
    /// </summary>
    public bool CanAccept(int count)
    {
        lock (_gate)
        {
            return CanAcceptCore(count);
        }
    }

    /// <summary>
    /// Appends <paramref name="person"/> to the back of the line and marks the
    /// aggregate changed.
    /// </summary>
    /// <exception cref="DomainValidationException">
    /// The person is missing, or the line is already at <see cref="MaxPeople"/>; the
    /// people already waiting are left untouched.
    /// </exception>
    public void Enqueue(Person person)
    {
        if (person is null)
        {
            throw new DomainValidationException("A single rider cannot be null.");
        }

        lock (_gate)
        {
            if (!CanAcceptCore(1))
            {
                throw new DomainValidationException(
                    $"Ride {RideId} single-riders line is full: at most {MaxPeople} may wait.");
            }

            _people.AddLast(person);
            MarkChanged();
        }
    }

    /// <summary>
    /// Removes up to <paramref name="count"/> individuals from the front of the line,
    /// in arrival order, and returns them. Returns fewer when fewer are waiting, and
    /// an empty list when nobody is waiting or <paramref name="count"/> is zero or
    /// less. The aggregate is marked changed only when someone actually left.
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
    /// Puts <paramref name="people"/> — individuals taken with <see cref="TakeUpTo"/>
    /// that could not be seated — back at the <em>front</em> of the line in their
    /// original relative order, so a failed boarding costs nobody their place.
    /// <see cref="MaxPeople"/> is deliberately not enforced: these guests were
    /// already admitted, and refusing them would make them vanish.
    /// </summary>
    /// <exception cref="DomainValidationException">The list or one of its people is missing.</exception>
    public void RequeueFront(IReadOnlyList<Person> people)
    {
        if (people is null)
        {
            throw new DomainValidationException("The people to requeue are required.");
        }

        if (people.Any(p => p is null))
        {
            throw new DomainValidationException("A requeued single rider cannot be null.");
        }

        if (people.Count == 0)
        {
            return;
        }

        lock (_gate)
        {
            // Walk backwards so that each AddFirst leaves the earlier person in front.
            for (var i = people.Count - 1; i >= 0; i--)
            {
                _people.AddFirst(people[i]);
            }

            MarkChanged();
        }
    }

    /// <summary>Returns the individuals currently waiting, in arrival order.</summary>
    public IReadOnlyList<Person> SnapshotPeople()
    {
        lock (_gate)
        {
            return [.. _people];
        }
    }

    private bool CanAcceptCore(int count) => count >= 1 && _people.Count + count <= MaxPeople;
}
