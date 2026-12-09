using FourDotnet.BoogaBooster.IntegrationMessages;
using FourDotnet.BoogaBooster.IntegrationMessages.Events.Queue;
using FourDotnet.BoogaBooster.Queue.Filling;
using FourDotnet.BoogaBooster.Queue.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Xunit;

namespace FourDotnet.BoogaBooster.Queue.Tests;

/// <summary>
/// Covers the single-riders arrival stream of <see cref="RideQueueFillerService"/>:
/// individuals arrive every cycle within their own bounds, follow the weather, stop
/// at their own capacity, and leave the group stream exactly as it was
/// (single-riders-queue spec). Cycles are run directly with a seeded generator, so
/// every outcome is deterministic.
/// </summary>
public sealed class SingleRiderArrivalStreamTests
{
    private static (RideQueueFillerService Filler, IRideQueueStore Store, Mock<IIntegrationEventPublisher> Publisher) Create(
        QueueModuleOptions options,
        double? niceWeather = null)
    {
        var opts = Options.Create(options);
        var store = new InMemoryRideQueueStore(opts);
        var publisher = new Mock<IIntegrationEventPublisher>();
        publisher
            .Setup(p => p.PublishAsync(It.IsAny<GroupQueuedIntegrationEvent>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        publisher
            .Setup(p => p.PublishAsync(It.IsAny<SingleRiderQueuedIntegrationEvent>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        IWeatherInfluence weather;
        if (niceWeather is { } reading)
        {
            var influence = new Mock<IWeatherInfluence>();
            influence.SetupGet(i => i.Current).Returns(reading);
            weather = influence.Object;
        }
        else
        {
            weather = new WeatherInfluence(opts);
        }

        var time = new FakeTimeProvider();
        var queueService = new RideQueueService(
            store, QueueTestData.Generator(), publisher.Object, time, NullLogger<RideQueueService>.Instance);
        var filler = new RideQueueFillerService(
            queueService, store, weather, opts, time, NullLogger<RideQueueFillerService>.Instance);

        return (filler, store, publisher);
    }

    private static QueueModuleOptions OptionsFor(
        Guid rideId,
        int minSingles = 1,
        int maxSingles = 3,
        int maxSinglesQueue = 200,
        int maxQueue = 500,
        int seed = 123) => new()
    {
        RideIds = [rideId],
        MinArrivalsPerCycle = 4,
        MaxArrivalsPerCycle = 8,
        MinGroupSize = 1,
        MaxGroupSize = 5,
        MaxQueueLength = maxQueue,
        MinSingleArrivalsPerCycle = minSingles,
        MaxSingleArrivalsPerCycle = maxSingles,
        MaxSingleRiderQueueLength = maxSinglesQueue,
        RandomSeed = seed,
    };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public void Defaults_AddOneToThreeSingleRidersPerCycle_CappedAtTwoHundred()
    {
        var options = new QueueModuleOptions();

        Assert.Equal(1, options.MinSingleArrivalsPerCycle);
        Assert.Equal(3, options.MaxSingleArrivalsPerCycle);
        Assert.Equal(200, options.MaxSingleRiderQueueLength);
    }

    [Fact]
    public async Task FillCycle_AddsSingleRidersWithinTheConfiguredBounds_EveryCycle()
    {
        var rideId = Guid.NewGuid();
        var (filler, store, publisher) = Create(OptionsFor(rideId, minSingles: 2, maxSingles: 4));

        var waiting = new List<int>();
        for (var cycle = 0; cycle < 5; cycle++)
        {
            await filler.RunFillCycleAsync(Ct);
            waiting.Add(store.FindSingles(rideId)!.PeopleWaiting);
        }

        var perCycle = waiting.Zip([0, .. waiting], (now, before) => now - before);
        Assert.All(perCycle, added => Assert.InRange(added, 2, 4));
        publisher.Verify(
            p => p.PublishAsync(
                It.Is<SingleRiderQueuedIntegrationEvent>(e => e.RideId == rideId),
                It.IsAny<CancellationToken>()),
            Times.Exactly(waiting[^1]));
    }

    [Fact]
    public async Task FillCycle_InTheWorstWeather_AddsNoSingleRider()
    {
        var rideId = Guid.NewGuid();
        var (filler, store, publisher) = Create(OptionsFor(rideId, minSingles: 3, maxSingles: 3), niceWeather: 0d);

        await filler.RunFillCycleAsync(Ct);

        Assert.Null(store.FindSingles(rideId));
        publisher.Verify(
            p => p.PublishAsync(It.IsAny<SingleRiderQueuedIntegrationEvent>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task FillCycle_InTheBestWeather_AddsThePlannedNumber()
    {
        var rideId = Guid.NewGuid();
        var (filler, store, _) = Create(OptionsFor(rideId, minSingles: 3, maxSingles: 3), niceWeather: 1d);

        await filler.RunFillCycleAsync(Ct);

        Assert.Equal(3, store.FindSingles(rideId)!.PeopleWaiting);
    }

    [Fact]
    public async Task FillCycle_StopsAtTheSingleRidersCapacity_AndDropsTheRest()
    {
        var rideId = Guid.NewGuid();
        var (filler, store, publisher) = Create(
            OptionsFor(rideId, minSingles: 5, maxSingles: 5, maxSinglesQueue: 3));

        await filler.RunFillCycleAsync(Ct);
        await filler.RunFillCycleAsync(Ct);

        Assert.Equal(3, store.FindSingles(rideId)!.PeopleWaiting);
        publisher.Verify(
            p => p.PublishAsync(It.IsAny<SingleRiderQueuedIntegrationEvent>(), It.IsAny<CancellationToken>()),
            Times.Exactly(3));
    }

    [Fact]
    public async Task AFullSingleRidersLine_DoesNotBlockGroupArrivals()
    {
        var rideId = Guid.NewGuid();
        var (filler, store, _) = Create(OptionsFor(rideId, minSingles: 3, maxSingles: 3, maxSinglesQueue: 1));
        store.GetOrCreateSingles(rideId).Enqueue(QueueTestData.Person(999));

        await filler.RunFillCycleAsync(Ct);

        Assert.Equal(1, store.FindSingles(rideId)!.PeopleWaiting);
        Assert.InRange(store.Find(rideId)!.PeopleWaiting, 4, 8);
    }

    [Fact]
    public async Task AFullGroupLine_DoesNotBlockSingleRiderArrivals()
    {
        var rideId = Guid.NewGuid();
        var (filler, store, _) = Create(OptionsFor(rideId, minSingles: 2, maxSingles: 2, maxQueue: 4));
        store.GetOrCreate(rideId).Enqueue(QueueTestData.Group(4));

        await filler.RunFillCycleAsync(Ct);

        Assert.Equal(4, store.Find(rideId)!.PeopleWaiting);
        Assert.Equal(2, store.FindSingles(rideId)!.PeopleWaiting);
    }

    [Theory]
    [InlineData(123)]
    [InlineData(2024)]
    [InlineData(-7)]
    public async Task GroupArrivals_AreUnchanged_WithTheSingleRidersStreamEnabled(int seed)
    {
        var withoutRide = Guid.NewGuid();
        var withRide = Guid.NewGuid();
        var (without, withoutStore, _) = Create(OptionsFor(withoutRide, minSingles: 0, maxSingles: 0, seed: seed));
        var (with, withStore, _) = Create(OptionsFor(withRide, minSingles: 1, maxSingles: 3, seed: seed));

        for (var cycle = 0; cycle < 6; cycle++)
        {
            await without.RunFillCycleAsync(Ct);
            await with.RunFillCycleAsync(Ct);

            // Pacing draws from the group generator too, so it must stay in step.
            Assert.Equal(without.PlanNextInterval(), with.PlanNextInterval());
        }

        Assert.Equal(
            withoutStore.Find(withoutRide)!.SnapshotGroups().Select(g => g.Size),
            withStore.Find(withRide)!.SnapshotGroups().Select(g => g.Size));
        Assert.Equal(0, withoutStore.FindSingles(withoutRide)?.PeopleWaiting ?? 0);
        Assert.True(withStore.FindSingles(withRide)!.PeopleWaiting >= 6);
    }

    [Fact]
    public async Task ASeededRun_IsReproducible()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var (a, aStore, _) = Create(OptionsFor(first, minSingles: 0, maxSingles: 10));
        var (b, bStore, _) = Create(OptionsFor(second, minSingles: 0, maxSingles: 10));

        for (var cycle = 0; cycle < 4; cycle++)
        {
            await a.RunFillCycleAsync(Ct);
            await b.RunFillCycleAsync(Ct);
            Assert.Equal(
                aStore.FindSingles(first)?.PeopleWaiting ?? 0,
                bStore.FindSingles(second)?.PeopleWaiting ?? 0);
        }
    }
}
