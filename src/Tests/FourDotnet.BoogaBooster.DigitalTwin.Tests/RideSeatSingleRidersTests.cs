using FourDotnet.BoogaBooster.Core;
using FourDotnet.BoogaBooster.DigitalTwin.Abstractions;
using FourDotnet.BoogaBooster.DigitalTwin.Application;
using FourDotnet.BoogaBooster.DigitalTwin.Domain;
using Xunit;

namespace FourDotnet.BoogaBooster.DigitalTwin.Tests;

/// <summary>
/// Covers <see cref="Ride.SeatSingleRiders"/> and the free-seat measures it relies on:
/// single riders may take the seat beside a stranger, groups still need entirely empty
/// gondolas, and capacity and state are enforced.
/// </summary>
public sealed class RideSeatSingleRidersTests
{
    private const int TotalGondolas = RideParameters.HubCount * RideParameters.GondolasPerHub;
    private const int TotalSeats = TotalGondolas * RideParameters.SeatsPerGondola;

    private static readonly Func<TimeSpan> NoDelay = () => TimeSpan.Zero;

    private static IReadOnlyList<PassengerWeight> Riders(int count, double kilograms = 70d) =>
        Enumerable.Range(0, count).Select(_ => new PassengerWeight(kilograms)).ToArray();

    private static Gondola FirstGondola(Ride ride) => ride.Mill.Hubs[0].Gondolas[0];

    [Fact]
    public void FreeSeatCount_OnAnEmptyRide_IsEverySeat()
    {
        var ride = Ride.Create();

        Assert.Equal(TotalSeats, ride.FreeSeatCount);
        Assert.Equal(TotalSeats, ride.Mill.FreeSeats().Count());
    }

    [Fact]
    public void FreeSeatCount_CountsTheSeatBesideALoneRider_ButGroupBoardableSeatsDoesNot()
    {
        var ride = Ride.Create();

        ride.BoardGroup(Riders(1), NoDelay);

        Assert.Equal(TotalSeats - 1, ride.FreeSeatCount);
        Assert.Equal((TotalGondolas - 1) * RideParameters.SeatsPerGondola, ride.GroupBoardableSeats);
        Assert.Equal(TotalGondolas - 1, ride.EmptyGondolaCount);
    }

    [Fact]
    public void FreeSeats_YieldsTheStableHubThenGondolaOrder_LeftBeforeRight()
    {
        var ride = Ride.Create();
        ride.BoardGroup(Riders(1), NoDelay); // takes hub 0, gondola 0, left seat

        var firstTwo = ride.Mill.FreeSeats().Take(2).ToArray();

        Assert.Same(FirstGondola(ride), firstTwo[0].Gondola);
        Assert.Equal(SeatPosition.Right, firstTwo[0].Seat);
        Assert.Same(ride.Mill.Hubs[0].Gondolas[1], firstTwo[1].Gondola);
        Assert.Equal(SeatPosition.Left, firstTwo[1].Seat);
    }

    [Fact]
    public void SeatSingleRiders_FillsTheSeatBesideAnEarlierGroupsLoneMember()
    {
        var ride = Ride.Create();
        ride.BoardGroup(Riders(1), NoDelay);
        Assert.Equal(1, FirstGondola(ride).OccupiedSeatCount);

        ride.SeatSingleRiders(Riders(1), NoDelay);

        Assert.Equal(2, FirstGondola(ride).OccupiedSeatCount);
        Assert.Equal(TotalSeats - 2, ride.FreeSeatCount);
    }

    [Fact]
    public void SeatSingleRiders_TwoSinglesShareAnEmptyGondola()
    {
        var ride = Ride.Create();

        ride.SeatSingleRiders(Riders(2), NoDelay);

        Assert.Equal(2, FirstGondola(ride).OccupiedSeatCount);
        Assert.Equal(TotalGondolas - 1, ride.EmptyGondolaCount);
    }

    [Fact]
    public void BoardGroup_IsStillRefusedAPartlyOccupiedGondola()
    {
        var ride = Ride.Create();
        // Leave exactly one seat free, and it is beside a single rider.
        ride.BoardGroup(Riders(TotalSeats - 2), NoDelay);
        ride.SeatSingleRiders(Riders(1), NoDelay);
        Assert.Equal(1, ride.FreeSeatCount);
        Assert.Equal(0, ride.EmptyGondolaCount);

        Assert.Throws<DomainValidationException>(() => ride.BoardGroup(Riders(1), NoDelay));
        Assert.Equal(1, ride.FreeSeatCount);
    }

    [Fact]
    public void SeatSingleRiders_FillsEveryFreeSeatWhenAsManyRidersAsSeatsArrive()
    {
        var ride = Ride.Create();
        ride.BoardGroup(Riders(3), NoDelay); // 2 gondolas, one holds a lone member

        var free = ride.FreeSeatCount;
        ride.SeatSingleRiders(Riders(free), NoDelay);

        Assert.Equal(0, ride.FreeSeatCount);
        Assert.Equal(TotalSeats, ride.Mill.BoardedPassengerCount);
    }

    [Fact]
    public void SeatSingleRiders_MoreRidersThanFreeSeats_ThrowsAndSeatsNoOne()
    {
        var ride = Ride.Create();
        ride.BoardGroup(Riders(TotalSeats - 2), NoDelay);

        Assert.Throws<DomainValidationException>(() => ride.SeatSingleRiders(Riders(3), NoDelay));

        Assert.Equal(2, ride.FreeSeatCount);
    }

    [Fact]
    public void SeatSingleRiders_HonoursTheGondolaSelection()
    {
        var ride = Ride.Create();

        // Empty-gondola index 1 on a fresh ride is hub 0, gondola 1; its left seat is taken first.
        ride.SeatSingleRiders(Riders(1), NoDelay, selectIndices: (_, _) => [1]);

        var gondola = ride.Mill.Hubs[0].Gondolas[1];
        Assert.True(gondola.GetSeat(SeatPosition.Left).IsOccupied);
        Assert.False(gondola.GetSeat(SeatPosition.Right).IsOccupied);
        Assert.Equal(1, ride.Mill.BoardedPassengerCount);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(11)]
    [InlineData(42)]
    [InlineData(1234)]
    public void SeatSingleRiders_WithTheRandomSampler_PairsRidersInAsFewGondolasAsPossible(int seed)
    {
        var ride = Ride.Create();
        var sampler = new RandomRideEventSampler(seed);

        ride.SeatSingleRiders(Riders(10), NoDelay, sampler.NextGondolaSelection);

        Assert.Equal(10, ride.Mill.BoardedPassengerCount);
        Assert.Equal(TotalGondolas - 5, ride.EmptyGondolaCount);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(11)]
    [InlineData(42)]
    public void SeatSingleRiders_WithTheRandomSampler_TwoSinglesShareOneGondola(int seed)
    {
        var ride = Ride.Create();
        var sampler = new RandomRideEventSampler(seed);

        ride.SeatSingleRiders(Riders(2), NoDelay, sampler.NextGondolaSelection);

        Assert.Equal(TotalGondolas - 1, ride.EmptyGondolaCount);
        Assert.Equal(TotalSeats - 2, ride.FreeSeatCount);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(11)]
    [InlineData(42)]
    public void SeatSingleRiders_WithTheRandomSampler_FillsSeatsBesideSeatedRidersBeforeOpeningAnEmptyGondola(int seed)
    {
        var ride = Ride.Create();
        ride.BoardGroup(Riders(1), NoDelay);
        ride.BoardGroup(Riders(3), NoDelay); // two lone members now sit beside a free seat
        var emptyBefore = ride.EmptyGondolaCount;
        var sampler = new RandomRideEventSampler(seed);

        ride.SeatSingleRiders(Riders(3), NoDelay, sampler.NextGondolaSelection);

        // Two riders take the seats beside the lone members; only the third opens a gondola.
        Assert.Equal(emptyBefore - 1, ride.EmptyGondolaCount);
        Assert.Equal(TotalSeats - 7, ride.FreeSeatCount);
        Assert.Single(ride.Mill.Hubs.SelectMany(hub => hub.Gondolas), gondola => gondola.OccupiedSeatCount == 1);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(11)]
    [InlineData(42)]
    public void SeatSingleRiders_WithTheRandomSampler_FewerRidersThanSeatsBesideSeatedRiders_OpensNoGondola(int seed)
    {
        var ride = Ride.Create();
        ride.BoardGroup(Riders(1), NoDelay);
        ride.BoardGroup(Riders(3), NoDelay); // two lone members now sit beside a free seat
        var emptyBefore = ride.EmptyGondolaCount;
        var sampler = new RandomRideEventSampler(seed);

        ride.SeatSingleRiders(Riders(1), NoDelay, sampler.NextGondolaSelection);

        Assert.Equal(emptyBefore, ride.EmptyGondolaCount);
        Assert.Single(ride.Mill.Hubs.SelectMany(hub => hub.Gondolas), gondola => gondola.OccupiedSeatCount == 1);
    }

    [Fact]
    public void SeatSingleRiders_WithAnInvalidSelectionOfSeatsBesideSeatedRiders_SeatsNobody()
    {
        var ride = Ride.Create();
        ride.BoardGroup(Riders(1), NoDelay);
        ride.BoardGroup(Riders(3), NoDelay);
        var boardedBefore = ride.Mill.BoardedPassengerCount;

        Assert.Throws<DomainValidationException>(
            () => ride.SeatSingleRiders(Riders(1), NoDelay, selectIndices: (_, _) => [2]));

        Assert.Equal(boardedBefore, ride.Mill.BoardedPassengerCount);
    }

    [Fact]
    public void SeatSingleRiders_WhenALaterRestraintDelayIsInvalid_SeatsNobody()
    {
        var ride = Ride.Create();
        var delays = new Queue<TimeSpan>([TimeSpan.Zero, TimeSpan.FromSeconds(-1)]);

        Assert.Throws<DomainValidationException>(
            () => ride.SeatSingleRiders(Riders(2), delays.Dequeue));

        Assert.Equal(0, ride.Mill.BoardedPassengerCount);
        Assert.Equal(TotalSeats, ride.FreeSeatCount);
        Assert.Equal(RideState.Idle, ride.CurrentState);
    }

    [Theory]
    [MemberData(nameof(InvalidSelections))]
    public void SeatSingleRiders_WithAnInvalidSelection_ThrowsAndSeatsNobody(int[] selection)
    {
        var ride = Ride.Create();

        Assert.Throws<DomainValidationException>(
            () => ride.SeatSingleRiders(Riders(4), NoDelay, selectIndices: (_, _) => selection));

        Assert.Equal(0, ride.Mill.BoardedPassengerCount);
        Assert.Equal(RideState.Idle, ride.CurrentState);
    }

    public static TheoryData<int[]> InvalidSelections() => new()
    {
        new[] { 0 },                // too few gondolas for four riders
        new[] { 0, 0 },             // the same gondola twice
        new[] { 0, -1 },            // below range
        new[] { 0, TotalGondolas }, // beyond range
    };

    [Fact]
    public void SeatSingleRiders_CountsWeightAndMovesTheRideToLoading()
    {
        var ride = Ride.Create();

        ride.SeatSingleRiders([new PassengerWeight(60d), new PassengerWeight(90d)], NoDelay);

        Assert.Equal(150d, ride.Mill.PassengerLoadKg);
        Assert.Equal(RideState.Loading, ride.CurrentState);
    }

    [Fact]
    public void SeatSingleRiders_WithNoRiders_Throws()
    {
        var ride = Ride.Create();

        Assert.Throws<DomainValidationException>(() => ride.SeatSingleRiders([], NoDelay));
    }

    [Fact]
    public void SeatSingleRiders_RejectsNullArguments()
    {
        var ride = Ride.Create();

        Assert.Throws<ArgumentNullException>(() => ride.SeatSingleRiders(null!, NoDelay));
        Assert.Throws<ArgumentNullException>(() => ride.SeatSingleRiders(Riders(1), null!));
    }

    [Fact]
    public void SeatSingleRiders_WhenTheRideIsNotLoadable_Throws()
    {
        var ride = Ride.Create();
        ride.RequestTransition(RideState.Loading);
        ride.RequestTransition(RideState.Safe);

        Assert.Throws<DomainValidationException>(() => ride.SeatSingleRiders(Riders(1), NoDelay));

        ride.RequestTransition(RideState.Started);
        Assert.Throws<DomainValidationException>(() => ride.SeatSingleRiders(Riders(1), NoDelay));
        Assert.True(ride.Mill.IsEmpty);
    }
}
