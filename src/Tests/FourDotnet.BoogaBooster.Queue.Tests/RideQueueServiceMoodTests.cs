using FourDotnet.BoogaBooster.IntegrationMessages;
using FourDotnet.BoogaBooster.IntegrationMessages.Events.Queue;
using FourDotnet.BoogaBooster.Queue.Domain;
using FourDotnet.BoogaBooster.Queue.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Xunit;

namespace FourDotnet.BoogaBooster.Queue.Tests;

/// <summary>
/// Covers how <see cref="RideQueueService"/> tracks a waiting guest's mood against
/// the injected clock (guest-mood spec): the enqueue time it stamps, the decayed
/// happiness it reports and hands over, and the queue's average happiness.
/// </summary>
public class RideQueueServiceMoodTests
{
    private static readonly DateTimeOffset Start = new(2026, 7, 1, 10, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _clock = new(Start);
    private readonly Mock<IIntegrationEventPublisher> _publisher = new();
    private readonly IRideQueueStore _store;
    private readonly RideQueueService _service;
    private readonly Guid _rideId = Guid.NewGuid();

    public RideQueueServiceMoodTests()
    {
        var options = Options.Create(new QueueModuleOptions());
        _store = new InMemoryRideQueueStore(options);
        _publisher
            .Setup(p => p.PublishAsync(It.IsAny<GroupQueuedIntegrationEvent>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        _service = new RideQueueService(
            _store,
            QueueTestData.Generator(),
            _publisher.Object,
            _clock,
            options,
            NullLogger<RideQueueService>.Instance);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task EnqueueGroupAsync_StampsTheGroupWithTheCurrentTime()
    {
        _clock.Advance(TimeSpan.FromSeconds(42));

        var enqueued = (await _service.EnqueueGroupAsync(_rideId, groupSize: 2, Ct)).Single();

        var group = Assert.Single(_store.GetOrCreate(_rideId).SnapshotGroups());
        Assert.Equal(enqueued.GroupId, group.GroupId);
        Assert.Equal(Start.AddSeconds(42), group.EnqueuedAt);
        _publisher.Verify(
            p => p.PublishAsync(
                It.Is<GroupQueuedIntegrationEvent>(e => e.QueuedAt == Start.AddSeconds(42)),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task EnqueueGroupAsync_StampsEachGroupWithTheTimeItJoined()
    {
        await _service.EnqueueGroupAsync(_rideId, groupSize: 1, Ct);
        _clock.Advance(TimeSpan.FromMinutes(3));
        await _service.EnqueueGroupAsync(_rideId, groupSize: 1, Ct);

        var groups = _store.GetOrCreate(_rideId).SnapshotGroups();

        Assert.Equal([Start, Start.AddMinutes(3)], groups.Select(g => g.EnqueuedAt));
    }

    [Fact]
    public async Task EnqueueGroupAsync_ReportsTheGuestsWithTheirInitialMood()
    {
        var enqueued = (await _service.EnqueueGroupAsync(_rideId, groupSize: 3, Ct)).Single();

        var stored = _store.GetOrCreate(_rideId).SnapshotGroups().Single().Members;
        Assert.Equal(stored.Select(p => p.Mood.Happiness.Value), enqueued.People.Select(p => p.Happiness));
        Assert.Equal(
            stored.Select(p => p.Mood.PreferredIntensity.Value),
            enqueued.People.Select(p => p.PreferredRideIntensity));
        Assert.All(enqueued.People, p => Assert.Equal(0d, p.Nausea));
    }

    [Fact]
    public void GetStatus_AveragesTheHappinessOfEveryWaitingGuest()
    {
        Enqueue(GuestWithHappiness(60), GuestWithHappiness(70));
        Enqueue(GuestWithHappiness(80));

        var status = _service.GetStatus(_rideId);

        Assert.Equal(70d, status.AverageHappiness);
    }

    [Fact]
    public void GetStatus_ForAnUnknownRide_HasNoAverageHappiness()
    {
        Assert.Null(_service.GetStatus(Guid.NewGuid()).AverageHappiness);
    }

    [Fact]
    public async Task GetStatus_ForAQueueThatEmptied_HasNoAverageHappiness()
    {
        var group = Enqueue(GuestWithHappiness(80));
        await _service.TakeGroupAsync(_rideId, group.GroupId, Ct);

        var status = _service.GetStatus(_rideId);

        Assert.Equal(0, status.PeopleWaiting);
        Assert.Null(status.AverageHappiness);
    }

    [Fact]
    public void GetStatus_WithinTheGracePeriod_ReportsTheInitialHappiness()
    {
        Enqueue(GuestWithHappiness(80));
        _clock.Advance(TimeSpan.FromMinutes(4) + TimeSpan.FromSeconds(59));

        var status = _service.GetStatus(_rideId);

        Assert.Equal(80d, status.Groups.Single().People.Single().Happiness);
        Assert.Equal(80d, status.AverageHappiness);
    }

    [Fact]
    public void GetStatus_PastTheGracePeriod_ReportsTheDecayedHappiness()
    {
        Enqueue(GuestWithHappiness(80));
        _clock.Advance(TimeSpan.FromMinutes(15));

        var status = _service.GetStatus(_rideId);

        Assert.InRange(status.Groups.Single().People.Single().Happiness, 29.3d, 29.5d);
        Assert.InRange(Assert.NotNull(status.AverageHappiness), 29.3d, 29.5d);
    }

    [Fact]
    public void GetStatus_DecaysEachGroupByItsOwnWait()
    {
        Enqueue(GuestWithHappiness(80));
        _clock.Advance(TimeSpan.FromMinutes(10));
        Enqueue(GuestWithHappiness(80));
        _clock.Advance(TimeSpan.FromMinutes(5));

        var happiness = _service.GetStatus(_rideId).Groups.Select(g => g.People.Single().Happiness).ToArray();

        Assert.InRange(happiness[0], 29.3d, 29.5d); // waited 15 minutes
        Assert.Equal(80d, happiness[1]);            // waited exactly the grace period
    }

    [Fact]
    public async Task TakeGroupAsync_AfterFifteenMinutes_HandsTheGuestOverWithTheDecayedMood()
    {
        var group = Enqueue(new Person(1, "Ada", 70, GuestMood.Of(happiness: 80, preferredIntensity: 72, nausea: 0)));
        _clock.Advance(TimeSpan.FromMinutes(15));

        var taken = await _service.TakeGroupAsync(_rideId, group.GroupId, Ct);

        Assert.NotNull(taken);
        var person = Assert.Single(taken.People);
        Assert.InRange(person.Happiness, 80d * Math.Exp(-1d) - 0.1d, 80d * Math.Exp(-1d) + 0.1d);
        Assert.Equal(72d, person.PreferredRideIntensity);
        Assert.Equal(0d, person.Nausea);
    }

    [Fact]
    public void GetStatus_AfterALongWait_KeepsThePreferredIntensity()
    {
        // guest-mood spec: "Preferred ride intensity is fixed for the visit".
        Enqueue(new Person(1, "Ada", 70, GuestMood.Of(happiness: 80, preferredIntensity: 72, nausea: 0)));
        _clock.Advance(TimeSpan.FromMinutes(20));

        var person = _service.GetStatus(_rideId).Groups.Single().People.Single();

        Assert.Equal(72d, person.PreferredRideIntensity);
    }

    private static long _nextNumber = 1;

    private static Person GuestWithHappiness(double happiness) =>
        new(Interlocked.Increment(ref _nextNumber), "Guest", 80, GuestMood.Of(happiness, preferredIntensity: 75, nausea: 0));

    /// <summary>Puts a group of the given guests into the ride's line at the clock's current time.</summary>
    private QueuedGroup Enqueue(params Person[] members) =>
        _store.GetOrCreate(_rideId).Enqueue(new GroupArrival(Guid.NewGuid(), members), _clock.GetUtcNow());
}
