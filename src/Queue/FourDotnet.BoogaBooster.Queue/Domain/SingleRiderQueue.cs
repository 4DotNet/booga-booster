using FourDotnet.BoogaBooster.Core;

namespace FourDotnet.BoogaBooster.Queue.Domain;

/// <summary>
/// Aggregate root for a single ride's single-riders line (ADR-0003): individual
/// guests who have agreed to be seated beside a stranger, held in arrival order.
/// It is deliberately a separate aggregate from <see cref="RideQueue"/> — a party
/// that happens to be one person never consented to sharing a gondola, so a group
/// of one and a single rider are different things. All mutation goes through
/// intent-revealing methods; a per-ride lock protects ordering against concurrent
/// filling and boarding.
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
            throw new DomainValidationException("Maximum single-riders queue length must be at least one.");
        }

        RideId = rideId;
        MaxPeople = maxPeople;
    }

    public Guid RideId { get; private set; }

    /// <summary>The maximum number of single riders that may wait in this line at once.</summary>
    public int MaxPeople { get; private set; }

    /// <summary>How many single riders are waiting.</summary>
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
    /// exceeding <see cref="MaxPeople"/>. A count below one is never acceptable.
    /// </summary>
    public bool CanAccept(int count)
    {
        lock (_gate)
        {
            return CanAcceptCore(count);
        }
    }

    /// <summary>
    /// Appends <paramref name="person"/> at the back of the line and marks the
    /// aggregate changed.
    /// </summary>
    /// <exception cref="DomainValidationException">
    /// The line is already at <see cref="MaxPeople"/>; the waiting people are left
    /// untouched.
    /// </exception>
    public void Enqueue(Person person)
    {
        ArgumentNullException.ThrowIfNull(person);

        lock (_gate)
        {
            if (!CanAcceptCore(1))
            {
                throw new DomainValidationException(
                    $"Ride {RideId} single-riders queue is full: it already holds the maximum of {MaxPeople}.");
            }

            _people.AddLast(person);
            MarkChanged();
        }
    }

    /// <summary>
    /// Takes back a person whose arrival could not be completed (for example, their
    /// arrival event could not be published), wherever they now stand in the line.
    /// Returns <c>false</c> — and leaves the line untouched — when they are no longer
    /// waiting because a loading pass has already taken them.
    /// </summary>
    public bool Withdraw(Person person)
    {
        ArgumentNullException.ThrowIfNull(person);

        lock (_gate)
        {
            var removed = _people.Remove(person);
            MarkChanged(removed);
            return removed;
        }
    }

    /// <summary>
    /// Removes and returns up to <paramref name="count"/> single riders from the
    /// front of the line in one locked step, longest-waiting first. Returns fewer
    /// when fewer are waiting, and an empty list when the line is empty or
    /// <paramref name="count"/> is zero or less — it never throws for those cases.
    /// The aggregate is marked changed only when somebody was actually removed.
    /// </summary>
    public IReadOnlyList<Person> TakeUpTo(int count)
    {
        lock (_gate)
        {
            if (count <= 0 || _people.Count == 0)
            {
                MarkChanged(false);
                return [];
            }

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
    /// Returns <paramref name="people"/> — single riders taken for boarding who could
    /// not be seated — to the <em>front</em> of the line in their original relative
    /// order, so a failed boarding neither loses a guest nor costs them their place.
    /// </summary>
    /// <remarks>
    /// Capacity is deliberately not enforced here: these guests already held a place
    /// in the line, and refusing them would make them vanish. The line may therefore
    /// briefly exceed <see cref="MaxPeople"/> if arrivals filled it in the meantime;
    /// <see cref="CanAccept"/> then refuses further arrivals until it drains.
    /// </remarks>
    public void RequeueFront(IReadOnlyList<Person> people)
    {
        ArgumentNullException.ThrowIfNull(people);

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
            // Walk backwards so the first person ends up at the very front.
            for (var i = people.Count - 1; i >= 0; i--)
            {
                _people.AddFirst(people[i]);
            }

            MarkChanged();
        }
    }

    /// <summary>Returns the single riders currently waiting, in arrival order.</summary>
    public IReadOnlyList<Person> SnapshotPeople()
    {
        lock (_gate)
        {
            return [.. _people];
        }
    }

    private bool CanAcceptCore(int count) =>
        count >= 1 && _people.Count + count <= MaxPeople;
}
