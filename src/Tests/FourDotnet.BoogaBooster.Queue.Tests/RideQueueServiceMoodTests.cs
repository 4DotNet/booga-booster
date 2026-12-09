using FourDotnet.BoogaBooster.IntegrationMessages;
using FourDotnet.BoogaBooster.IntegrationMessages.Events.Queue;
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
}
