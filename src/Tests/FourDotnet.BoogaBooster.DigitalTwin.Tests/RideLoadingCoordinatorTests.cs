using Bogus;
using FourDotnet.BoogaBooster.Core;
using FourDotnet.BoogaBooster.DigitalTwin.Abstractions;
using FourDotnet.BoogaBooster.DigitalTwin.Application;
using FourDotnet.BoogaBooster.DigitalTwin.Domain;
using FourDotnet.BoogaBooster.Queue.Abstractions;
using FourDotnet.BoogaBooster.Queue.Abstractions.DataTransferObjects;
using FourDotnet.BoogaBooster.Queue.Abstractions.DataTransferObjects.GetQueueStatus;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace FourDotnet.BoogaBooster.DigitalTwin.Tests;

/// <summary>
/// Covers the loading algorithm in <see cref="RideLoadingCoordinator"/>: front-of-line
/// drain, look-ahead/backfill across the first three groups, the "full" stop
/// condition, mid-loading arrivals, and state gating. The ride is a real
/// <see cref="RideStore"/> so the empty-gondola capacity is exercised end to end; the
/// queue is an in-memory fake so groups can be arranged and observed by position.
/// </summary>
public sealed class RideLoadingCoordinatorTests
{
    private const int TotalGondolas = RideParameters.HubCount * RideParameters.GondolasPerHub;

    private static readonly Faker Faker = new() { Random = new Randomizer(8675309) };
    private static long _nextPersonNumber = 1;

    private static RideStore NewStore() => new(new RandomRideEventSampler(seed: 1));

    private static RideLoadingCoordinator NewCoordinator(RideStore store, IRideQueueService queue) =>
        new(store, NullLogger<RideLoadingCoordinator>.Instance, queue);

    /// <summary>A store already in <see cref="RideState.Loading"/> with all gondolas free.</summary>
    private static (RideLoadingCoordinator Coordinator, RideStore Store, FakeRideQueueService Queue, Guid RideId) Loading()
    {
        var store = NewStore();
        store.RequestStateTransition(RideState.Loading);
        var queue = new FakeRideQueueService();
        return (NewCoordinator(store, queue), store, queue, Guid.NewGuid());
    }

    private static QueuedGroupDto MakeGroup(int size)
    {
        var people = Enumerable.Range(0, size)
            .Select(_ => new PersonDto(
                _nextPersonNumber++,
                Faker.Name.FullName(),
                Faker.Random.Int(30, 150),
                Happiness: Faker.Random.Int(65, 85),
                PreferredRideIntensity: Faker.Random.Int(50, 100),
                Nausea: 0))
            .ToArray();
        return new QueuedGroupDto(Guid.NewGuid(), people);
    }

    /// <summary>Fills gondolas (two riders each) until exactly <paramref name="desiredEmpty"/> remain free.</summary>
    private static void LeaveEmptyGondolas(RideStore store, int desiredEmpty)
    {
        var seats = (TotalGondolas - desiredEmpty) * RideParameters.SeatsPerGondola;
        var members = Enumerable.Range(0, seats)
            .Select(_ => PassengerProfile.Neutral(new PassengerWeight(75d)))
            .ToArray();
        store.BoardGroup(members);
        Assert.Equal(desiredEmpty, store.EmptyGondolaCount);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // 4.1 — Fit + drain.

    [Fact]
    public async Task RunLoadingPass_BoardsEveryFittingGroup_AndEmptiesTheQueue()
    {
        var (coordinator, store, queue, rideId) = Loading();
        queue.Enqueue(MakeGroup(2));
        queue.Enqueue(MakeGroup(2));
        queue.Enqueue(MakeGroup(2));

        await coordinator.RunLoadingPassAsync(rideId, Ct);

        Assert.Empty(queue.Groups);
        Assert.Equal(TotalGondolas - 3, store.EmptyGondolaCount);
    }

    [Fact]
    public async Task RunLoadingPass_AdvancesTheFrontOfTheLine()
    {
        var (coordinator, store, queue, rideId) = Loading();
        LeaveEmptyGondolas(store, 1); // Room for exactly one more group.
        var first = queue.Enqueue(MakeGroup(2));
        var second = queue.Enqueue(MakeGroup(2));

        await coordinator.RunLoadingPassAsync(rideId, Ct);

        // The front group boards and the one behind it becomes the new front.
        Assert.DoesNotContain(queue.Groups, g => g.GroupId == first.GroupId);
        var front = Assert.Single(queue.Groups);
        Assert.Equal(second.GroupId, front.GroupId);
    }

    // 4.2 — Look-ahead / backfill.

    [Fact]
    public async Task RunLoadingPass_SkipsTooLargeFront_ToBoardTheSecondGroup()
    {
        var (coordinator, store, queue, rideId) = Loading();
        LeaveEmptyGondolas(store, 2);
        var big = queue.Enqueue(MakeGroup(6));   // needs 3 gondolas — does not fit
        var mid = queue.Enqueue(MakeGroup(3));   // needs 2 — fits
        var tail = queue.Enqueue(MakeGroup(9));

        await coordinator.RunLoadingPassAsync(rideId, Ct);

        Assert.DoesNotContain(queue.Groups, g => g.GroupId == mid.GroupId);
        Assert.Equal(new[] { big.GroupId, tail.GroupId }, queue.Groups.Select(g => g.GroupId));
        Assert.Equal(0, store.EmptyGondolaCount);
    }

    [Fact]
    public async Task RunLoadingPass_ReachesTheThirdGroup_WhenTheFirstTwoDoNotFit()
    {
        var (coordinator, store, queue, rideId) = Loading();
        LeaveEmptyGondolas(store, 2);
        var big1 = queue.Enqueue(MakeGroup(6)); // needs 3 — no
        var big2 = queue.Enqueue(MakeGroup(6)); // needs 3 — no
        var small = queue.Enqueue(MakeGroup(2)); // needs 1 — yes

        await coordinator.RunLoadingPassAsync(rideId, Ct);

        Assert.DoesNotContain(queue.Groups, g => g.GroupId == small.GroupId);
        Assert.Equal(new[] { big1.GroupId, big2.GroupId }, queue.Groups.Select(g => g.GroupId));
    }

    [Fact]
    public async Task RunLoadingPass_KeepsBackfilling_WhileCapacityAndFittingGroupsRemain()
    {
        var (coordinator, store, queue, rideId) = Loading();
        LeaveEmptyGondolas(store, 3);
        var big = queue.Enqueue(MakeGroup(8)); // needs 4 — never fits the 3 free gondolas
        queue.Enqueue(MakeGroup(2));
        queue.Enqueue(MakeGroup(2));
        queue.Enqueue(MakeGroup(2));

        await coordinator.RunLoadingPassAsync(rideId, Ct);

        // All three small groups backfill (the window slides forward as each boards);
        // only the too-large front group is left.
        var remaining = Assert.Single(queue.Groups);
        Assert.Equal(big.GroupId, remaining.GroupId);
        Assert.Equal(0, store.EmptyGondolaCount);
    }

    // 4.3 — Full.

    [Fact]
    public async Task RunLoadingPass_WhenNoneOfTheFirstThreeFit_TakesNothing()
    {
        var (coordinator, store, queue, rideId) = Loading();
        LeaveEmptyGondolas(store, 2);
        queue.Enqueue(MakeGroup(6));
        queue.Enqueue(MakeGroup(6));
        queue.Enqueue(MakeGroup(6));

        await coordinator.RunLoadingPassAsync(rideId, Ct);

        Assert.Equal(3, queue.Groups.Count);
        Assert.Equal(2, store.EmptyGondolaCount);
    }

    [Fact]
    public async Task RunLoadingPass_WithNoEmptyGondola_IsImmediatelyFull()
    {
        var (coordinator, store, queue, rideId) = Loading();
        LeaveEmptyGondolas(store, 0);
        queue.Enqueue(MakeGroup(2));

        await coordinator.RunLoadingPassAsync(rideId, Ct);

        Assert.Single(queue.Groups);
        Assert.Equal(0, store.EmptyGondolaCount);
    }

    [Fact]
    public async Task RunLoadingPass_DoesNotReachAFittingFourthGroup()
    {
        var (coordinator, store, queue, rideId) = Loading();
        LeaveEmptyGondolas(store, 2);
        queue.Enqueue(MakeGroup(6));
        queue.Enqueue(MakeGroup(6));
        queue.Enqueue(MakeGroup(6));
        var fourth = queue.Enqueue(MakeGroup(2)); // would fit, but is beyond the window

        await coordinator.RunLoadingPassAsync(rideId, Ct);

        Assert.Contains(queue.Groups, g => g.GroupId == fourth.GroupId);
        Assert.Equal(4, queue.Groups.Count);
    }

    // 4.4 — Mid-loading arrivals.

    [Fact]
    public async Task RunLoadingPass_BoardsAGroupThatArrivesDuringLoading()
    {
        var (coordinator, store, queue, rideId) = Loading();

        // First pass with an empty line boards no one.
        await coordinator.RunLoadingPassAsync(rideId, Ct);
        Assert.Equal(TotalGondolas, store.EmptyGondolaCount);

        // A group joins mid-loading; the next pass boards it on the spot.
        queue.Enqueue(MakeGroup(2));
        await coordinator.RunLoadingPassAsync(rideId, Ct);

        Assert.Empty(queue.Groups);
        Assert.Equal(TotalGondolas - 1, store.EmptyGondolaCount);
    }

    [Fact]
    public async Task RunLoadingPass_LeavesAnOversizedArrivalQueued_WhileFull()
    {
        var (coordinator, store, queue, rideId) = Loading();
        LeaveEmptyGondolas(store, 0);

        queue.Enqueue(MakeGroup(2));
        await coordinator.RunLoadingPassAsync(rideId, Ct);

        Assert.Single(queue.Groups);
        Assert.Equal(0, store.EmptyGondolaCount);
    }

    [Fact]
    public async Task RunLoadingPass_DoesNotBoardAGroupThatArrivesAfterLoadingEnds()
    {
        var (coordinator, store, queue, rideId) = Loading();
        store.RequestStateTransition(RideState.Safe); // empty ride is safe, so this is legal

        queue.Enqueue(MakeGroup(2));
        await coordinator.RunLoadingPassAsync(rideId, Ct);

        Assert.Single(queue.Groups);
        Assert.Equal(TotalGondolas, store.EmptyGondolaCount);
    }

    // 4.5 — State gating.

    [Theory]
    [InlineData(false)] // Idle
    [InlineData(true)]  // Started
    public async Task RunLoadingPass_DoesNothing_WhenTheRideIsNotLoading(bool started)
    {
        var store = NewStore();
        if (started)
        {
            store.RequestStateTransition(RideState.Loading);
            store.RequestStateTransition(RideState.Safe);
            store.RequestStateTransition(RideState.Started);
        }

        var queue = new FakeRideQueueService();
        queue.Enqueue(MakeGroup(2));
        var coordinator = NewCoordinator(store, queue);

        await coordinator.RunLoadingPassAsync(Guid.NewGuid(), Ct);

        Assert.Single(queue.Groups);
    }

    [Fact]
    public async Task RunLoadingPass_WithAnEmptyQueue_SeatsNoOne()
    {
        var (coordinator, store, _, rideId) = Loading();

        await coordinator.RunLoadingPassAsync(rideId, Ct);

        Assert.Equal(TotalGondolas, store.EmptyGondolaCount);
        Assert.Equal(RideState.Loading, store.CurrentState);
    }

    [Fact]
    public async Task RunLoadingPass_CarriesEachGuestsMoodOntoTheirSeat()
    {
        var store = new Moq.Mock<IRideStore>();
        store.SetupGet(s => s.CurrentState).Returns(RideState.Loading);
        store.SetupGet(s => s.EmptyGondolaCount).Returns(TotalGondolas);
        IReadOnlyList<PassengerProfile>? boarded = null;
        store.Setup(s => s.BoardGroup(Moq.It.IsAny<IReadOnlyList<PassengerProfile>>()))
            .Callback<IReadOnlyList<PassengerProfile>>(members => boarded = members)
            .Returns((RideTelemetry)null!);
        var queue = new FakeRideQueueService();
        queue.Enqueue(new QueuedGroupDto(
            Guid.NewGuid(),
            [
                new PersonDto(1, "Ada", 64, Happiness: 41.5, PreferredRideIntensity: 88, Nausea: 7.25),
                new PersonDto(2, "Bo", 91, Happiness: 99, PreferredRideIntensity: 12, Nausea: 0),
            ]));
        var coordinator = new RideLoadingCoordinator(store.Object, NullLogger<RideLoadingCoordinator>.Instance, queue);

        await coordinator.RunLoadingPassAsync(Guid.NewGuid(), Ct);

        Assert.NotNull(boarded);
        Assert.Equal(2, boarded.Count);
        Assert.Equal(64d, boarded[0].Weight.Kilograms);
        Assert.Equal(41.5, boarded[0].Happiness);
        Assert.Equal(88, boarded[0].PreferredRideIntensity);
        Assert.Equal(7.25, boarded[0].Nausea);
        Assert.Equal(91d, boarded[1].Weight.Kilograms);
        Assert.Equal(12, boarded[1].PreferredRideIntensity);
    }

    // Single-rider top-up.

    private const int TotalSeats = TotalGondolas * RideParameters.SeatsPerGondola;

    [Fact]
    public async Task RunLoadingPass_BoardsAFittingGroup_BeforeAnySingleRider()
    {
        var (coordinator, store, queue, rideId) = Loading();
        queue.Enqueue(MakeGroup(2));
        queue.EnqueueSingles(2);

        await coordinator.RunLoadingPassAsync(rideId, Ct);

        Assert.Empty(queue.Groups);
        Assert.Empty(queue.Singles);
        Assert.Equal(4, store.GetTelemetry().BoardedPassengerCount);
    }

    [Fact]
    public async Task RunLoadingPass_TopsUpOnlyAfterNoGroupFits()
    {
        var (coordinator, store, queue, rideId) = Loading();
        LeaveEmptyGondolas(store, 1);
        var big = queue.Enqueue(MakeGroup(6)); // needs 3 gondolas — does not fit
        queue.EnqueueSingles(5);               // 2 free seats in the last gondola

        await coordinator.RunLoadingPassAsync(rideId, Ct);

        Assert.Equal(big.GroupId, Assert.Single(queue.Groups).GroupId);
        Assert.Equal(0, store.FreeSeatCount);
        Assert.Equal(3, queue.Singles.Count);
    }

    [Fact]
    public async Task RunLoadingPass_TopsUpWhenTheGroupQueueIsEmpty()
    {
        var (coordinator, store, queue, rideId) = Loading();
        queue.EnqueueSingles(3);

        await coordinator.RunLoadingPassAsync(rideId, Ct);

        Assert.Empty(queue.Singles);
        Assert.Equal(TotalSeats - 3, store.FreeSeatCount);
    }

    [Fact]
    public async Task RunLoadingPass_FillsTheSeatBesideAGroupsLoneMember()
    {
        var (coordinator, store, queue, rideId) = Loading();
        LeaveEmptyGondolas(store, 1);
        queue.Enqueue(MakeGroup(1)); // boards alone into the last empty gondola
        queue.EnqueueSingles(1);

        await coordinator.RunLoadingPassAsync(rideId, Ct);

        Assert.Empty(queue.Groups);
        Assert.Empty(queue.Singles);
        Assert.Equal(0, store.FreeSeatCount);
    }

    [Fact]
    public async Task RunLoadingPass_FillsEveryFreeSeat_WhenEnoughRidersWait()
    {
        var (coordinator, store, queue, rideId) = Loading();
        LeaveEmptyGondolas(store, 2);
        queue.EnqueueSingles(10);

        await coordinator.RunLoadingPassAsync(rideId, Ct);

        Assert.Equal(0, store.FreeSeatCount);
        Assert.Equal(6, queue.Singles.Count);
    }

    [Fact]
    public async Task RunLoadingPass_LeavesSeatsFree_WhenFewerRidersThanSeatsWait()
    {
        var (coordinator, store, queue, rideId) = Loading();
        queue.EnqueueSingles(2);

        await coordinator.RunLoadingPassAsync(rideId, Ct);

        Assert.Empty(queue.Singles);
        Assert.Equal(TotalSeats - 2, store.FreeSeatCount);
    }

    [Fact]
    public async Task RunLoadingPass_WhenTheRideIsFull_TakesNoSingleRider()
    {
        var (coordinator, store, queue, rideId) = Loading();
        LeaveEmptyGondolas(store, 0);
        queue.EnqueueSingles(2);

        await coordinator.RunLoadingPassAsync(rideId, Ct);

        Assert.Equal(0, queue.TakeSingleCalls);
        Assert.Equal(2, queue.Singles.Count);
    }

    [Fact]
    public async Task RunLoadingPass_WithNoSingleRiders_ChangesNothing()
    {
        var (coordinator, store, queue, rideId) = Loading();

        await coordinator.RunLoadingPassAsync(rideId, Ct);

        Assert.Equal(TotalSeats, store.FreeSeatCount);
        Assert.Equal(RideState.Loading, store.CurrentState);
    }

    [Theory]
    [InlineData("idle")]
    [InlineData("safe")]
    [InlineData("started")]
    public async Task RunLoadingPass_TakesAndSeatsNoSingleRider_WhenNotLoading(string state)
    {
        var store = NewStore();
        if (state != "idle")
        {
            store.RequestStateTransition(RideState.Loading);
            store.RequestStateTransition(RideState.Safe);
        }

        if (state == "started")
        {
            store.RequestStateTransition(RideState.Started);
        }

        var queue = new FakeRideQueueService();
        queue.EnqueueSingles(2);
        var coordinator = NewCoordinator(store, queue);

        await coordinator.RunLoadingPassAsync(Guid.NewGuid(), Ct);

        Assert.Equal(0, queue.TakeSingleCalls);
        Assert.Equal(2, queue.Singles.Count);
        Assert.Equal(TotalSeats, store.FreeSeatCount);
    }

    [Fact]
    public async Task RunLoadingPass_SeatsASingleRiderWhoJoinsMidLoading_OnALaterPass()
    {
        var (coordinator, store, queue, rideId) = Loading();

        await coordinator.RunLoadingPassAsync(rideId, Ct);
        Assert.Equal(TotalSeats, store.FreeSeatCount);

        queue.EnqueueSingles(1);
        await coordinator.RunLoadingPassAsync(rideId, Ct);

        Assert.Empty(queue.Singles);
        Assert.Equal(TotalSeats - 1, store.FreeSeatCount);
    }

    [Fact]
    public async Task RunLoadingPass_WhenTheRideFillsAfterTheTake_SeatsWhatFitsAndRequeuesTheRestToTheFront()
    {
        var (coordinator, store, queue, rideId) = Loading();
        LeaveEmptyGondolas(store, 1);
        queue.EnqueueSingles(2);
        var waiting = queue.Singles;
        // A rider is seated elsewhere between the take and the seating, leaving one seat.
        queue.OnSinglesTaken = () => store.SeatSingleRiders([PassengerProfile.Neutral(new PassengerWeight(70d))]);

        await coordinator.RunLoadingPassAsync(rideId, Ct);

        Assert.Equal(0, store.FreeSeatCount);
        Assert.Equal(waiting[1].Number, Assert.Single(queue.Singles).Number);
    }

    [Fact]
    public async Task RunLoadingPass_WhenSeatingFails_ReturnsTheRidersToTheFrontOfTheLine()
    {
        var queue = new FakeRideQueueService();
        queue.EnqueueSingles(3);
        var before = queue.Singles;
        var store = new Mock<IRideStore>();
        store.SetupGet(s => s.CurrentState).Returns(RideState.Loading);
        store.SetupGet(s => s.EmptyGondolaCount).Returns(0);
        store.SetupGet(s => s.FreeSeatCount).Returns(2);
        store.Setup(s => s.SeatSingleRiders(It.IsAny<IReadOnlyList<PassengerProfile>>()))
            .Throws(new DomainValidationException("boom"));
        var coordinator = new RideLoadingCoordinator(store.Object, NullLogger<RideLoadingCoordinator>.Instance, queue);

        await Assert.ThrowsAsync<DomainValidationException>(() => coordinator.RunLoadingPassAsync(Guid.NewGuid(), Ct));

        Assert.Equal(before.Select(p => p.Number), queue.Singles.Select(p => p.Number));
    }

    /// <summary>
    /// In-memory <see cref="IRideQueueService"/> for the coordinator tests: an ordered
    /// list of groups that supports the status snapshot and take-by-id the coordinator
    /// uses. Enqueue only exists to arrange the line; the real service is covered by
    /// the Queue module's own tests.
    /// </summary>
    private sealed class FakeRideQueueService : IRideQueueService
    {
        private readonly List<QueuedGroupDto> _groups = [];
        private readonly LinkedList<PersonDto> _singles = new();

        public IReadOnlyList<QueuedGroupDto> Groups => _groups;

        public IReadOnlyList<PersonDto> Singles => [.. _singles];

        public int TakeSingleCalls { get; private set; }

        /// <summary>Runs right after singles are taken, to simulate the ride changing mid-pass.</summary>
        public Action? OnSinglesTaken { get; set; }

        public void EnqueueSingles(int count)
        {
            for (var i = 0; i < count; i++)
            {
                EnqueueSingleRiderAsync(Guid.Empty, CancellationToken.None);
            }
        }

        public QueuedGroupDto Enqueue(QueuedGroupDto group)
        {
            _groups.Add(group);
            return group;
        }

        public Task<IReadOnlyList<QueuedGroupDto>> EnqueueGroupAsync(Guid rideId, int groupSize, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public GetQueueStatusResponse GetStatus(Guid rideId) =>
            new(rideId, _groups.Count, _groups.Sum(g => g.Size), [.. _groups], SingleRidersWaiting: 0, SingleRiders: [], AverageHappiness: null);

        public Task<PersonDto> EnqueueSingleRiderAsync(Guid rideId, CancellationToken cancellationToken)
        {
            var person = new PersonDto(_nextPersonNumber++, Faker.Name.FullName(), Faker.Random.Int(30, 150), Happiness: 75, PreferredRideIntensity: 75, Nausea: 0);
            _singles.AddLast(person);
            return Task.FromResult(person);
        }

        public Task<IReadOnlyList<PersonDto>> TakeSingleRidersAsync(Guid rideId, int count, CancellationToken cancellationToken)
        {
            TakeSingleCalls++;
            var taken = new List<PersonDto>();
            while (taken.Count < count && _singles.First is { } node)
            {
                taken.Add(node.Value);
                _singles.RemoveFirst();
            }

            OnSinglesTaken?.Invoke();
            return Task.FromResult<IReadOnlyList<PersonDto>>(taken);
        }

        public Task RequeueSingleRidersAsync(Guid rideId, IReadOnlyList<PersonDto> people, CancellationToken cancellationToken)
        {
            for (var i = people.Count - 1; i >= 0; i--)
            {
                _singles.AddFirst(people[i]);
            }

            return Task.CompletedTask;
        }

        public Task<QueuedGroupDto?> TakeGroupAsync(Guid rideId, Guid groupId, CancellationToken cancellationToken)
        {
            var index = _groups.FindIndex(g => g.GroupId == groupId);
            if (index < 0)
            {
                return Task.FromResult<QueuedGroupDto?>(null);
            }

            var group = _groups[index];
            _groups.RemoveAt(index);
            return Task.FromResult<QueuedGroupDto?>(group);
        }
    }
}
