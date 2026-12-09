using FourDotnet.BoogaBooster.Core;
using FourDotnet.BoogaBooster.IntegrationMessages;
using FourDotnet.BoogaBooster.IntegrationMessages.Events.Queue;
using FourDotnet.BoogaBooster.Queue.Abstractions.DataTransferObjects;
using FourDotnet.BoogaBooster.Queue.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace FourDotnet.BoogaBooster.Queue.Tests;

public class RideQueueServiceTests
{
    private static (RideQueueService service, Mock<IIntegrationEventPublisher> publisher, IRideQueueStore store) CreateService(
        int maxQueueLength = 100,
        int maxSingles = 50)
    {
        var options = Options.Create(new QueueModuleOptions
        {
            MaxQueueLength = maxQueueLength,
            MaxSingleRiderQueueLength = maxSingles,
        });
        var store = new InMemoryRideQueueStore(options);
        var publisher = new Mock<IIntegrationEventPublisher>();
        publisher
            .Setup(p => p.PublishAsync(It.IsAny<GroupQueuedIntegrationEvent>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        publisher
            .Setup(p => p.PublishAsync(It.IsAny<SingleRiderQueuedIntegrationEvent>(), It.IsAny<CancellationToken>()))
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

    [Fact]
    public async Task EnqueueSingleRiderAsync_PublishesSingleRiderQueuedEvent_ForThatPerson()
    {
        var (service, publisher, _) = CreateService();
        var rideId = Guid.NewGuid();

        var rider = await service.EnqueueSingleRiderAsync(rideId, CancellationToken.None);

        Assert.True(rider.Number > 0);
        Assert.False(string.IsNullOrWhiteSpace(rider.Name));
        Assert.InRange(rider.WeightInKilograms, Domain.Person.MinWeightInKilograms, Domain.Person.MaxWeightInKilograms);
        publisher.Verify(
            p => p.PublishAsync(
                It.Is<SingleRiderQueuedIntegrationEvent>(e => e.RideId == rideId && e.PersonNumber == rider.Number),
                It.IsAny<CancellationToken>()),
            Times.Once);
        publisher.Verify(
            p => p.PublishAsync(It.IsAny<GroupQueuedIntegrationEvent>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task EnqueueSingleRiderAsync_AtCapacity_IsRefused_AndPublishesNothing()
    {
        var (service, publisher, _) = CreateService(maxSingles: 1);
        var rideId = Guid.NewGuid();
        await service.EnqueueSingleRiderAsync(rideId, CancellationToken.None);
        publisher.Invocations.Clear();

        await Assert.ThrowsAsync<DomainValidationException>(
            () => service.EnqueueSingleRiderAsync(rideId, CancellationToken.None));

        Assert.Equal(1, service.GetStatus(rideId).SingleRidersWaiting);
        Assert.Empty(publisher.Invocations);
    }

    [Fact]
    public async Task EnqueueSingleRiderAsync_WhenTheEventCannotBePublished_WithdrawsTheRider_AndRethrows()
    {
        var (service, publisher, _) = CreateService();
        var rideId = Guid.NewGuid();
        var waiting = await service.EnqueueSingleRiderAsync(rideId, CancellationToken.None);
        publisher
            .Setup(p => p.PublishAsync(It.IsAny<SingleRiderQueuedIntegrationEvent>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("event bus unreachable"));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.EnqueueSingleRiderAsync(rideId, CancellationToken.None));

        // Only the rider whose arrival was announced is still in line.
        var status = service.GetStatus(rideId);
        Assert.Equal(waiting.Number, Assert.Single(status.SingleRiders).Number);
    }

    [Fact]
    public async Task EnqueueSingleRiderAsync_WhenPublishingFailsAfterTheRiderWasTaken_StillRethrows()
    {
        var (service, publisher, _) = CreateService();
        var rideId = Guid.NewGuid();
        IReadOnlyList<PersonDto> takenDuringPublish = [];
        publisher
            .Setup(p => p.PublishAsync(It.IsAny<SingleRiderQueuedIntegrationEvent>(), It.IsAny<CancellationToken>()))
            .Returns(async () =>
            {
                // A loading pass takes the rider while the event is in flight.
                takenDuringPublish = await service.TakeSingleRidersAsync(rideId, 1, CancellationToken.None);
                throw new InvalidOperationException("event bus unreachable");
            });

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.EnqueueSingleRiderAsync(rideId, CancellationToken.None));

        Assert.Single(takenDuringPublish);
        Assert.Equal(0, service.GetStatus(rideId).SingleRidersWaiting);
    }

    [Fact]
    public async Task TakeSingleRidersAsync_ReturnsAndRemovesTheFront_InArrivalOrder()
    {
        var (service, _, _) = CreateService();
        var rideId = Guid.NewGuid();
        var a = await service.EnqueueSingleRiderAsync(rideId, CancellationToken.None);
        var b = await service.EnqueueSingleRiderAsync(rideId, CancellationToken.None);
        var c = await service.EnqueueSingleRiderAsync(rideId, CancellationToken.None);

        var taken = await service.TakeSingleRidersAsync(rideId, 2, CancellationToken.None);

        Assert.Equal([a, b], taken);
        Assert.Equal([c], service.GetStatus(rideId).SingleRiders);
    }

    [Fact]
    public async Task TakeSingleRidersAsync_MoreThanWaiting_ReturnsEveryone()
    {
        var (service, _, _) = CreateService();
        var rideId = Guid.NewGuid();
        await service.EnqueueSingleRiderAsync(rideId, CancellationToken.None);

        var taken = await service.TakeSingleRidersAsync(rideId, 5, CancellationToken.None);

        Assert.Single(taken);
        Assert.Equal(0, service.GetStatus(rideId).SingleRidersWaiting);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(0)]
    public async Task TakeSingleRidersAsync_ForUnknownRide_ReturnsEmpty(int count)
    {
        var (service, _, store) = CreateService();
        var rideId = Guid.NewGuid();

        var taken = await service.TakeSingleRidersAsync(rideId, count, CancellationToken.None);

        Assert.Empty(taken);
        Assert.Null(store.FindSingles(rideId));
    }

    [Fact]
    public async Task TakeSingleRidersAsync_FromAnEmptyLine_ReturnsEmpty()
    {
        var (service, _, _) = CreateService();
        var rideId = Guid.NewGuid();
        await service.EnqueueSingleRiderAsync(rideId, CancellationToken.None);
        await service.TakeSingleRidersAsync(rideId, 1, CancellationToken.None);

        Assert.Empty(await service.TakeSingleRidersAsync(rideId, 1, CancellationToken.None));
    }

    [Fact]
    public async Task RequeueSingleRidersAsync_RestoresRidersToTheFront_InTheirOriginalOrder()
    {
        var (service, _, _) = CreateService();
        var rideId = Guid.NewGuid();
        var a = await service.EnqueueSingleRiderAsync(rideId, CancellationToken.None);
        var b = await service.EnqueueSingleRiderAsync(rideId, CancellationToken.None);
        var c = await service.EnqueueSingleRiderAsync(rideId, CancellationToken.None);
        var taken = await service.TakeSingleRidersAsync(rideId, 2, CancellationToken.None);

        await service.RequeueSingleRidersAsync(rideId, taken, CancellationToken.None);

        Assert.Equal([a, b, c], service.GetStatus(rideId).SingleRiders);
    }

    [Fact]
    public async Task RequeueSingleRidersAsync_WithNobody_DoesNotCreateALine()
    {
        var (service, _, store) = CreateService();
        var rideId = Guid.NewGuid();

        await service.RequeueSingleRidersAsync(rideId, [], CancellationToken.None);

        Assert.Null(store.FindSingles(rideId));
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => service.RequeueSingleRidersAsync(rideId, null!, CancellationToken.None));
    }

    [Fact]
    public async Task GetStatus_ReportsBothLines_WithGroupCountsUnaffectedBySingles()
    {
        var (service, _, _) = CreateService();
        var rideId = Guid.NewGuid();
        await service.EnqueueGroupAsync(rideId, 2, CancellationToken.None);
        await service.EnqueueGroupAsync(rideId, 3, CancellationToken.None);
        await service.EnqueueGroupAsync(rideId, 4, CancellationToken.None);
        var before = service.GetStatus(rideId);

        for (var i = 0; i < 4; i++)
        {
            await service.EnqueueSingleRiderAsync(rideId, CancellationToken.None);
        }

        var status = service.GetStatus(rideId);
        Assert.Equal(3, status.GroupCount);
        Assert.Equal(9, status.PeopleWaiting);
        Assert.Equal(before.GroupCount, status.GroupCount);
        Assert.Equal(before.PeopleWaiting, status.PeopleWaiting);
        Assert.Equal(4, status.SingleRidersWaiting);
        Assert.Equal(4, status.SingleRiders.Count);
        Assert.Equal(13, status.TotalPeopleWaiting);
        Assert.DoesNotContain(
            status.SingleRiders,
            rider => status.Groups.SelectMany(g => g.People).Any(p => p.Number == rider.Number));
    }

    [Fact]
    public async Task GetStatus_AGroupOfOne_IsNotASingleRider()
    {
        var (service, _, _) = CreateService();
        var rideId = Guid.NewGuid();

        await service.EnqueueGroupAsync(rideId, 1, CancellationToken.None);

        var status = service.GetStatus(rideId);
        Assert.Equal(1, status.GroupCount);
        Assert.Equal(0, status.SingleRidersWaiting);
    }
}
