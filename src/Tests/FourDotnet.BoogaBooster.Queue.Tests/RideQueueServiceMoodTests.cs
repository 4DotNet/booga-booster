using FourDotnet.BoogaBooster.IntegrationMessages;
using FourDotnet.BoogaBooster.IntegrationMessages.Events.Queue;
using FourDotnet.BoogaBooster.Queue.Domain;
using FourDotnet.BoogaBooster.Queue.Filling;
using FourDotnet.BoogaBooster.Queue.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Xunit;

namespace FourDotnet.BoogaBooster.Queue.Tests;

/// <summary>
/// Covers how <see cref="RideQueueService"/> reports guest mood: happiness declines
/// with the wait on a controllable clock, status and <c>TakeGroupAsync</c> agree, and
/// the average is absent for an empty queue (docs/06 §6.2).
/// </summary>
public class RideQueueServiceMoodTests
{
    private const int GroupSize = 3;
    private const double AveragePrecision = 9;

    private static (RideQueueService service, FakeTimeProvider time) CreateService(params Person[] people)
    {
        var generator = new Mock<IPersonGenerator>();
        generator
            .Setup(g => g.CreateGroup(It.IsAny<int>()))
            .Returns(() => new GroupArrival(Guid.NewGuid(), people));

        var publisher = new Mock<IIntegrationEventPublisher>();
        publisher
            .Setup(p => p.PublishAsync(It.IsAny<GroupQueuedIntegrationEvent>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var time = new FakeTimeProvider(QueueTestData.QueuedAt);
        var store = new InMemoryRideQueueStore(Options.Create(new QueueModuleOptions()));
        var service = new RideQueueService(
            store,
            generator.Object,
            publisher.Object,
            time,
            NullLogger<RideQueueService>.Instance);

        return (service, time);
    }

    [Fact]
    public async Task GetStatus_AveragesTheCurrentHappinessOfEveryoneWaiting()
    {
        var (service, _) = CreateService(
            QueueTestData.Person(1, arrivalHappiness: 60),
            QueueTestData.Person(2, arrivalHappiness: 70),
            QueueTestData.Person(3, arrivalHappiness: 80));
        var rideId = Guid.NewGuid();
        await service.EnqueueGroupAsync(rideId, GroupSize, TestContext.Current.CancellationToken);

        var status = service.GetStatus(rideId);

        Assert.Equal(70, status.AverageHappiness!.Value, AveragePrecision);
        Assert.Equal([60.0, 70.0, 80.0], status.Groups.Single().People.Select(p => p.Happiness));
    }

    [Fact]
    public void GetStatus_ForAnUnknownRide_HasNoAverage()
    {
        var (service, _) = CreateService();

        Assert.Null(service.GetStatus(Guid.NewGuid()).AverageHappiness);
    }

    [Fact]
    public async Task GetStatus_AfterTheOnlyGroupLeaves_HasNoAverage()
    {
        var (service, _) = CreateService(QueueTestData.Person());
        var rideId = Guid.NewGuid();
        var group = (await service.EnqueueGroupAsync(rideId, 1, TestContext.Current.CancellationToken)).Single();
        await service.TakeGroupAsync(rideId, group.GroupId, TestContext.Current.CancellationToken);

        var status = service.GetStatus(rideId);

        Assert.Equal(0, status.PeopleWaiting);
        Assert.Null(status.AverageHappiness);
    }

    [Fact]
    public async Task GetStatus_AppliesTheWaitDecline_AsTheClockAdvances()
    {
        var (service, time) = CreateService(QueueTestData.Person(arrivalHappiness: 75));
        var rideId = Guid.NewGuid();
        await service.EnqueueGroupAsync(rideId, 1, TestContext.Current.CancellationToken);

        time.Advance(TimeSpan.FromMinutes(4) + TimeSpan.FromSeconds(59));
        Assert.Equal(75, service.GetStatus(rideId).AverageHappiness!.Value, AveragePrecision);

        time.Advance(TimeSpan.FromSeconds(1) + TimeSpan.FromMinutes(5));
        Assert.Equal(70, service.GetStatus(rideId).AverageHappiness!.Value, AveragePrecision);

        time.Advance(TimeSpan.FromMinutes(10));
        Assert.Equal(40, service.GetStatus(rideId).AverageHappiness!.Value, AveragePrecision);
    }

    [Fact]
    public async Task TakeGroupAsync_ReportsTheDeclinedHappinessWithTheOtherScores()
    {
        var (service, time) = CreateService(
            QueueTestData.Person(arrivalHappiness: 80, preferredRideIntensity: 60, nausea: 0));
        var rideId = Guid.NewGuid();
        var group = (await service.EnqueueGroupAsync(rideId, 1, TestContext.Current.CancellationToken)).Single();
        time.Advance(TimeSpan.FromMinutes(15));

        var taken = await service.TakeGroupAsync(rideId, group.GroupId, TestContext.Current.CancellationToken);

        var person = Assert.Single(taken!.People);
        Assert.Equal(65, person.Happiness, AveragePrecision);
        Assert.Equal(60, person.PreferredRideIntensity);
        Assert.Equal(0, person.Nausea);
    }

    [Fact]
    public async Task StatusAndTake_AgreeOnTheHappinessAtTheSameInstant()
    {
        var (service, time) = CreateService(QueueTestData.Person(arrivalHappiness: 75));
        var rideId = Guid.NewGuid();
        var group = (await service.EnqueueGroupAsync(rideId, 1, TestContext.Current.CancellationToken)).Single();
        time.Advance(TimeSpan.FromMinutes(20));

        var statusHappiness = service.GetStatus(rideId).Groups.Single().People.Single().Happiness;
        var taken = await service.TakeGroupAsync(rideId, group.GroupId, TestContext.Current.CancellationToken);

        Assert.Equal(statusHappiness, taken!.People.Single().Happiness);
    }

    [Fact]
    public async Task EnqueueGroupAsync_ReportsArrivalHappiness_WithoutAnyWait()
    {
        var (service, _) = CreateService(QueueTestData.Person(arrivalHappiness: 72));

        var group = (await service.EnqueueGroupAsync(Guid.NewGuid(), 1, TestContext.Current.CancellationToken)).Single();

        Assert.Equal(72, group.People.Single().Happiness);
    }
}
