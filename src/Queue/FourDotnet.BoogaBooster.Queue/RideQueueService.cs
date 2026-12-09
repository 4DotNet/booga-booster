using FourDotnet.BoogaBooster.Core.Observability;
using FourDotnet.BoogaBooster.IntegrationMessages;
using FourDotnet.BoogaBooster.IntegrationMessages.Events.Queue;
using FourDotnet.BoogaBooster.Queue.Abstractions;
using FourDotnet.BoogaBooster.Queue.Abstractions.DataTransferObjects;
using FourDotnet.BoogaBooster.Queue.Abstractions.DataTransferObjects.GetQueueStatus;
using FourDotnet.BoogaBooster.Queue.Domain;
using FourDotnet.BoogaBooster.Queue.Filling;
using FourDotnet.BoogaBooster.Queue.Infrastructure;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FourDotnet.BoogaBooster.Queue;

/// <summary>
/// Default <see cref="IRideQueueService"/>. Enqueues arriving groups onto the
/// in-memory per-ride queues and publishes a <see cref="GroupQueuedIntegrationEvent"/>
/// for every group that joins a line. Every group it reports carries its members'
/// mood as it stands at the moment of reading: waiting erodes happiness
/// (<see cref="QueueHappiness"/>), evaluated against the injected
/// <see cref="TimeProvider"/> rather than ticked (design D2).
/// </summary>
internal sealed class RideQueueService : IRideQueueService
{
    private readonly IRideQueueStore _store;
    private readonly IPersonGenerator _personGenerator;
    private readonly IIntegrationEventPublisher _publisher;
    private readonly TimeProvider _timeProvider;
    private readonly TimeSpan _happinessGracePeriod;
    private readonly TimeSpan _happinessDecayTimeConstant;
    private readonly ILogger<RideQueueService> _logger;

    public RideQueueService(
        IRideQueueStore store,
        IPersonGenerator personGenerator,
        IIntegrationEventPublisher publisher,
        TimeProvider timeProvider,
        IOptions<QueueModuleOptions> options,
        ILogger<RideQueueService> logger)
    {
        ArgumentNullException.ThrowIfNull(options);

        _store = store;
        _personGenerator = personGenerator;
        _publisher = publisher;
        _timeProvider = timeProvider;
        _happinessGracePeriod = options.Value.HappinessGracePeriod;
        _happinessDecayTimeConstant = options.Value.HappinessDecayTimeConstant;
        _logger = logger;
    }

    public async Task<IReadOnlyList<QueuedGroupDto>> EnqueueGroupAsync(
        Guid rideId,
        int groupSize,
        CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(groupSize, 1);

        var queue = _store.GetOrCreate(rideId);

        // A party too large to be seated in one boarding pass can never satisfy the
        // fully-fits rule, so it joins the line as several adjacent boardable groups.
        // Anything within capacity yields a single size and is never broken up.
        var sizes = GroupArrival.PartitionSizes(groupSize, queue.MaxBoardableGroupSize);
        if (sizes.Count > 1)
        {
            _logger.LogInformation(
                "Arrival of {Size} exceeds ride {RideId}'s boardable group size of {MaxBoardableGroupSize}; " +
                "splitting into {GroupCount} groups.",
                groupSize,
                rideId,
                queue.MaxBoardableGroupSize,
                sizes.Count);
        }

        // Admit the whole party in one step so a split arrival is never half-admitted
        // when the line is nearly full.
        var arrivals = sizes.Select(_personGenerator.CreateGroup).ToArray();
        var groups = queue.EnqueueAll(arrivals, _timeProvider.GetUtcNow());

        var enqueued = new List<QueuedGroupDto>(groups.Count);

        foreach (var group in groups)
        {
            _logger.LogInformation(
                "Group {GroupId} of {Size} ({Weight} kg) joined ride {RideId}; {PeopleWaiting} now waiting.",
                group.GroupId,
                group.Size,
                group.TotalWeightInKilograms,
                rideId,
                queue.PeopleWaiting);

            // Untagged: ride id and group id are unbounded, and both are already on
            // the span this runs under (design D6).
            BoogaBoosterTelemetry.QueueGroupsQueued.Add(1);
            BoogaBoosterTelemetry.QueuePeopleQueued.Add(group.Size);

            var integrationEvent = new GroupQueuedIntegrationEvent(
                RideId: rideId,
                GroupId: group.GroupId,
                PeopleCount: group.Size,
                QueuedAt: group.EnqueuedAt);

            await _publisher.PublishAsync(integrationEvent, cancellationToken);

            enqueued.Add(ToDto(group, group.EnqueuedAt));
        }

        return enqueued;
    }

    public GetQueueStatusResponse GetStatus(Guid rideId)
    {
        var queue = _store.Find(rideId);
        if (queue is null)
        {
            return new GetQueueStatusResponse(rideId, GroupCount: 0, PeopleWaiting: 0, Groups: [], AverageHappiness: null);
        }

        var now = _timeProvider.GetUtcNow();
        var snapshot = queue.SnapshotGroups();
        var groups = new QueuedGroupDto[snapshot.Count];
        var peopleWaiting = 0;
        var happinessSum = 0d;

        // One pass over the line: map each group at the same instant and accumulate
        // the headcount and happiness total, so the average needs no second walk.
        for (var i = 0; i < groups.Length; i++)
        {
            var group = ToDto(snapshot[i], now);
            groups[i] = group;
            peopleWaiting += group.Size;
            foreach (var person in group.People)
            {
                happinessSum += person.Happiness;
            }
        }

        return new GetQueueStatusResponse(
            rideId,
            GroupCount: groups.Length,
            PeopleWaiting: peopleWaiting,
            Groups: groups,
            AverageHappiness: peopleWaiting == 0 ? null : happinessSum / peopleWaiting);
    }

    public Task<QueuedGroupDto?> TakeGroupAsync(
        Guid rideId,
        Guid groupId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var queue = _store.Find(rideId);
        if (queue?.Remove(groupId) is not { } removed)
        {
            return Task.FromResult<QueuedGroupDto?>(null);
        }

        _logger.LogInformation(
            "Group {GroupId} of {Size} left ride {RideId}'s queue to board; {PeopleWaiting} still waiting.",
            removed.GroupId,
            removed.Size,
            rideId,
            queue.PeopleWaiting);

        // Hand the guests over with their mood as it stands now, waiting decay included.
        return Task.FromResult<QueuedGroupDto?>(ToDto(removed, _timeProvider.GetUtcNow()));
    }

    /// <summary>
    /// Maps a waiting group onto its DTO with each member's mood as it stands at
    /// <paramref name="now"/>: happiness decayed by the group's time in the line, and
    /// the preferred intensity and nausea the guest joined with.
    /// </summary>
    private QueuedGroupDto ToDto(QueuedGroup group, DateTimeOffset now)
    {
        var waited = now - group.EnqueuedAt;
        var members = group.Members;
        var people = new PersonDto[members.Count];
        for (var i = 0; i < people.Length; i++)
        {
            var person = members[i];
            var happiness = QueueHappiness.Current(
                person.Mood.Happiness,
                waited,
                _happinessGracePeriod,
                _happinessDecayTimeConstant);

            people[i] = new PersonDto(
                person.Number,
                person.Name,
                person.WeightInKilograms,
                happiness.Value,
                person.Mood.PreferredIntensity.Value,
                person.Mood.Nausea.Value);
        }

        return new QueuedGroupDto(group.GroupId, people);
    }
}
