using FourDotnet.BoogaBooster.Core;
using FourDotnet.BoogaBooster.IntegrationMessages;
using FourDotnet.BoogaBooster.IntegrationMessages.Events.Queue;
using FourDotnet.BoogaBooster.Queue.Abstractions.DataTransferObjects;
using FourDotnet.BoogaBooster.Queue.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Xunit;

namespace FourDotnet.BoogaBooster.Queue.Tests;

public class RideQueueServiceTests
{
    private static (RideQueueService service, Mock<IIntegrationEventPublisher> publisher, IRideQueueStore store) CreateService(
        int maxQueueLength = 100,
        int maxSingleRiderQueueLength = 100)
    {
        var options = Options.Create(new QueueModuleOptions
        {
            MaxQueueLength = maxQueueLength,
            MaxSingleRiderQueueLength = maxSingleRiderQueueLength,
        });
        var store = new InMemoryRideQueueStore(options);
        var publisher = new Mock<IIntegrationEventPublisher>();
        publisher
            .Setup(p => p.PublishAsync(It.IsAny<GroupQueuedIntegrationEvent>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var service = new RideQueueService(
            store,
            QueueTestData.Generator(),
            publisher.Object,
            TimeProvider.System,
            NullLogger<RideQueueService>.Instance);

        return (service, publisher, store);
    }

    [Fact]
    public async Task EnqueueGroupAsync_PublishesGroupQueuedEvent_WithGroupIdAndCount()
    {
        var (service, publisher, _) = CreateService();
        var rideId = Guid.NewGuid();

        var result = (await service.EnqueueGroupAsync(rideId, groupSize: 3, CancellationToken.None)).Single();

        Assert.Equal(3, result.Size);
        publisher.Verify(
            p => p.PublishAsync(
                It.Is<GroupQueuedIntegrationEvent>(e =>
                    e.RideId == rideId &&
                    e.GroupId == result.GroupId &&
                    e.PeopleCount == 3),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task EnqueueGroupAsync_AddsGroupToRideStatus()
    {
        var (service, _, _) = CreateService();
        var rideId = Guid.NewGuid();

        await service.EnqueueGroupAsync(rideId, 2, CancellationToken.None);
        await service.EnqueueGroupAsync(rideId, 4, CancellationToken.None);

        var status = service.GetStatus(rideId);

        Assert.Equal(rideId, status.RideId);
        Assert.Equal(2, status.GroupCount);
        Assert.Equal(6, status.PeopleWaiting);
        Assert.Equal([2, 4], status.Groups.Select(g => g.Size));
    }

    [Fact]
    public async Task EnqueueGroupAsync_PopulatesGroupWithRealPeople()
    {
        var (service, _, _) = CreateService();

        var result = (await service.EnqueueGroupAsync(Guid.NewGuid(), groupSize: 4, CancellationToken.None)).Single();

        Assert.Equal(4, result.People.Count);
        Assert.Equal(4, result.People.Select(p => p.Number).Distinct().Count());
        Assert.All(result.People, p => Assert.False(string.IsNullOrWhiteSpace(p.Name)));
        Assert.All(
            result.People,
            p => Assert.InRange(
                p.WeightInKilograms,
                Domain.Person.MinWeightInKilograms,
                Domain.Person.MaxWeightInKilograms));
        Assert.Equal(result.People.Sum(p => p.WeightInKilograms), result.TotalWeightInKilograms);
    }

    [Fact]
    public async Task EnqueueGroupAsync_RejectsNonPositiveSize()
    {
        var (service, publisher, _) = CreateService();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => service.EnqueueGroupAsync(Guid.NewGuid(), 0, CancellationToken.None));

        publisher.Verify(
            p => p.PublishAsync(It.IsAny<GroupQueuedIntegrationEvent>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task TakeGroupAsync_RemovesTheChosenGroup_AndReturnsIt()
    {
        var (service, _, _) = CreateService();
        var rideId = Guid.NewGuid();
        await service.EnqueueGroupAsync(rideId, 2, CancellationToken.None);
        var second = (await service.EnqueueGroupAsync(rideId, 4, CancellationToken.None)).Single();

        var taken = await service.TakeGroupAsync(rideId, second.GroupId, CancellationToken.None);

        Assert.NotNull(taken);
        Assert.Equal(second.GroupId, taken!.GroupId);
        Assert.Equal(4, taken.Size);

        var status = service.GetStatus(rideId);
        Assert.Equal(1, status.GroupCount);
        Assert.Equal(2, status.PeopleWaiting);
        Assert.DoesNotContain(status.Groups, g => g.GroupId == second.GroupId);
    }

    [Fact]
    public async Task TakeGroupAsync_ForAbsentOrAlreadyTakenGroup_ReturnsNull()
    {
        var (service, _, _) = CreateService();
        var rideId = Guid.NewGuid();
        var group = (await service.EnqueueGroupAsync(rideId, 3, CancellationToken.None)).Single();

        Assert.Null(await service.TakeGroupAsync(rideId, Guid.NewGuid(), CancellationToken.None));

        Assert.NotNull(await service.TakeGroupAsync(rideId, group.GroupId, CancellationToken.None));
        Assert.Null(await service.TakeGroupAsync(rideId, group.GroupId, CancellationToken.None));
    }

    [Fact]
    public async Task TakeGroupAsync_ForUnknownRide_ReturnsNull()
    {
        var (service, _, _) = CreateService();

        var taken = await service.TakeGroupAsync(Guid.NewGuid(), Guid.NewGuid(), CancellationToken.None);

        Assert.Null(taken);
    }

    [Fact]
    public void GetStatus_ForUnknownRide_ReturnsEmptySnapshot()
    {
        var (service, _, _) = CreateService();
        var rideId = Guid.NewGuid();

        var status = service.GetStatus(rideId);

        Assert.Equal(rideId, status.RideId);
        Assert.Equal(0, status.GroupCount);
        Assert.Equal(0, status.PeopleWaiting);
        Assert.Empty(status.Groups);
        Assert.Equal(0, status.SingleRidersWaiting);
        Assert.Empty(status.SingleRiders);
        Assert.Equal(0, status.TotalPeopleWaiting);
    }

    // --- Single riders (spec: single-riders-queue) ---

    private static async Task<PersonDto[]> EnqueueSinglesAsync(RideQueueService service, Guid rideId, int count)
    {
        var people = new PersonDto[count];
        for (var i = 0; i < count; i++)
        {
            people[i] = await service.EnqueueSingleRiderAsync(rideId, CancellationToken.None);
        }

        return people;
    }

    [Fact]
    public async Task EnqueueSingleRiderAsync_PublishesSingleRiderQueuedEvent_ForThatPerson()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 7, 1, 12, 0, 0, TimeSpan.Zero));
        var publisher = new Mock<IIntegrationEventPublisher>();
        var service = new RideQueueService(
            new InMemoryRideQueueStore(Options.Create(new QueueModuleOptions())),
            QueueTestData.Generator(),
            publisher.Object,
            time,
            NullLogger<RideQueueService>.Instance);
        var rideId = Guid.NewGuid();

        var person = await service.EnqueueSingleRiderAsync(rideId, CancellationToken.None);

        Assert.True(person.Number > 0);
        Assert.False(string.IsNullOrWhiteSpace(person.Name));
        publisher.Verify(
            p => p.PublishAsync(
                new SingleRiderQueuedIntegrationEvent(rideId, person.Number, time.GetUtcNow()),
                It.IsAny<CancellationToken>()),
            Times.Once);
        publisher.Verify(
            p => p.PublishAsync(It.IsAny<GroupQueuedIntegrationEvent>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task EnqueueSingleRiderAsync_WhenTheLineIsFull_Throws_AndPublishesNothing()
    {
        var (service, publisher, _) = CreateService(maxSingleRiderQueueLength: 1);
        var rideId = Guid.NewGuid();
        await service.EnqueueSingleRiderAsync(rideId, CancellationToken.None);
        publisher.Invocations.Clear();

        await Assert.ThrowsAsync<DomainValidationException>(
            () => service.EnqueueSingleRiderAsync(rideId, CancellationToken.None));

        Assert.Empty(publisher.Invocations);
        Assert.Equal(1, service.GetStatus(rideId).SingleRidersWaiting);
    }

    [Fact]
    public async Task GetStatus_ReportsBothLines_WithGroupFiguresCountingOnlyGroups()
    {
        var (service, _, _) = CreateService();
        var rideId = Guid.NewGuid();
        await service.EnqueueGroupAsync(rideId, 2, CancellationToken.None);
        await service.EnqueueGroupAsync(rideId, 3, CancellationToken.None);
        await service.EnqueueGroupAsync(rideId, 4, CancellationToken.None);
        var singles = await EnqueueSinglesAsync(service, rideId, 4);

        var status = service.GetStatus(rideId);

        Assert.Equal(3, status.GroupCount);
        Assert.Equal(9, status.PeopleWaiting);
        Assert.Equal(4, status.SingleRidersWaiting);
        Assert.Equal(singles, status.SingleRiders);
        Assert.Equal(13, status.TotalPeopleWaiting);
    }

    [Fact]
    public async Task EnqueueSingleRiderAsync_LeavesTheGroupQueueUnchanged()
    {
        var (service, _, _) = CreateService();
        var rideId = Guid.NewGuid();
        await service.EnqueueGroupAsync(rideId, 4, CancellationToken.None);
        var before = service.GetStatus(rideId);

        await EnqueueSinglesAsync(service, rideId, 2);

        var after = service.GetStatus(rideId);
        Assert.Equal(before.GroupCount, after.GroupCount);
        Assert.Equal(before.PeopleWaiting, after.PeopleWaiting);
        Assert.Equal(before.Groups.Select(g => g.GroupId), after.Groups.Select(g => g.GroupId));
    }

    [Fact]
    public async Task EnqueueGroupAsync_OfOne_IsNotASingleRider()
    {
        var (service, _, _) = CreateService();
        var rideId = Guid.NewGuid();

        await service.EnqueueGroupAsync(rideId, 1, CancellationToken.None);

        var status = service.GetStatus(rideId);
        Assert.Equal(1, status.GroupCount);
        Assert.Equal(0, status.SingleRidersWaiting);
        Assert.Empty(status.SingleRiders);
    }

    [Fact]
    public async Task TakeSingleRidersAsync_ReturnsAndRemovesFromTheFront_InArrivalOrder()
    {
        var (service, _, _) = CreateService();
        var rideId = Guid.NewGuid();
        var singles = await EnqueueSinglesAsync(service, rideId, 3);

        var taken = await service.TakeSingleRidersAsync(rideId, 2, CancellationToken.None);

        Assert.Equal(singles[..2], taken);
        Assert.Equal([singles[2]], service.GetStatus(rideId).SingleRiders);
    }

    [Fact]
    public async Task TakeSingleRidersAsync_LeavesTheGroupQueueUnchanged()
    {
        var (service, _, _) = CreateService();
        var rideId = Guid.NewGuid();
        await service.EnqueueGroupAsync(rideId, 3, CancellationToken.None);
        await EnqueueSinglesAsync(service, rideId, 2);

        await service.TakeSingleRidersAsync(rideId, 2, CancellationToken.None);

        var status = service.GetStatus(rideId);
        Assert.Equal(1, status.GroupCount);
        Assert.Equal(3, status.PeopleWaiting);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task TakeSingleRidersAsync_ForZeroOrLess_TakesNobody(int count)
    {
        var (service, _, _) = CreateService();
        var rideId = Guid.NewGuid();
        await EnqueueSinglesAsync(service, rideId, 2);

        var taken = await service.TakeSingleRidersAsync(rideId, count, CancellationToken.None);

        Assert.Empty(taken);
        Assert.Equal(2, service.GetStatus(rideId).SingleRidersWaiting);
    }

    [Fact]
    public async Task TakeSingleRidersAsync_ForAnUnknownRide_ReturnsNobody()
    {
        var (service, _, _) = CreateService();

        var taken = await service.TakeSingleRidersAsync(Guid.NewGuid(), 5, CancellationToken.None);

        Assert.Empty(taken);
    }

    [Fact]
    public async Task RequeueSingleRidersAsync_RestoresTheFrontOfTheLine_InOriginalOrder()
    {
        var (service, _, _) = CreateService();
        var rideId = Guid.NewGuid();
        var singles = await EnqueueSinglesAsync(service, rideId, 3);
        var taken = await service.TakeSingleRidersAsync(rideId, 2, CancellationToken.None);

        await service.RequeueSingleRidersAsync(rideId, taken, CancellationToken.None);

        Assert.Equal(singles, service.GetStatus(rideId).SingleRiders);
    }

    [Fact]
    public async Task RequeueSingleRidersAsync_WithNobody_DoesNotCreateALine()
    {
        var (service, _, store) = CreateService();
        var rideId = Guid.NewGuid();

        await service.RequeueSingleRidersAsync(rideId, [], CancellationToken.None);

        Assert.Null(store.FindSingles(rideId));
    }
}
