using FourDotnet.BoogaBooster.Core;
using FourDotnet.BoogaBooster.DigitalTwin.Abstractions;
using FourDotnet.BoogaBooster.DigitalTwin.Domain;
using Xunit;

namespace FourDotnet.BoogaBooster.DigitalTwin.Tests;

/// <summary>
/// Covers <see cref="Ride.SeatSingleRiders"/> and the free-seat measures behind it
/// (spec: single-rider-loading): single riders may take the seat beside a stranger,
/// two singles may share an empty gondola, groups still need whole empty gondolas,
/// the capacity guard, seat selection and state gating.
/// </summary>
public sealed class RideSeatSingleRidersTests
{
    private const int TotalGondolas = RideParameters.HubCount * RideParameters.GondolasPerHub;
    private const int TotalSeats = TotalGondolas * RideParameters.SeatsPerGondola;

    private static readonly Func<TimeSpan> NoDelay = () => TimeSpan.Zero;

    private static IReadOnlyList<PassengerWeight> Riders(int count, double kilograms = 75d) =>
        Enumerable.Range(0, count).Select(_ => new PassengerWeight(kilograms)).ToArray();

    private static Gondola GondolaAt(Ride ride, int hub, int gondola) => ride.Mill.GetHub(hub).GetGondola(gondola);

    /// <summary>A ride whose only room left is the seat beside a group's lone member.</summary>
    private static Ride WithOnlyTheSeatBesideALoneRiderFree()
    {
        var ride = Ride.Create();
        ride.BoardGroup(Riders(TotalSeats - 1), NoDelay);
        Assert.Equal(1, ride.FreeSeatCount);
        Assert.Equal(0, ride.EmptyGondolaCount);
        return ride;
    }

    [Fact]
    public void FreeSeatCount_OnAnEmptyRide_IsEverySeat()
    {
        var ride = Ride.Create();

        Assert.Equal(TotalSeats, ride.FreeSeatCount);
        Assert.Equal(TotalSeats, ride.GroupBoardableSeats);
        Assert.Equal(TotalSeats, ride.Mill.FreeSeats().Count());
    }

    [Fact]
    public void FreeSeatCount_CountsTheSeatBesideALoneRider_WhileGroupBoardableSeatsDoesNot()
    {
        var ride = Ride.Create();

        ride.BoardGroup(Riders(3), NoDelay);

        Assert.Equal(TotalSeats - 3, ride.FreeSeatCount);
        Assert.Equal(TotalSeats - 4, ride.GroupBoardableSeats);
    }

    [Fact]
    public void FreeSeats_FollowsTheStableHubThenGondolaOrder_LeftBeforeRight()
    {
        var ride = Ride.Create();
        ride.BoardPassenger(0, 0, SeatPosition.Left, Passenger.OfWeight(75), TimeSpan.Zero);

        var first = ride.Mill.FreeSeats().Take(3).Select(s => (s.Gondola.HubIndex, s.Gondola.Index, s.Seat)).ToArray();

        Assert.Equal(
            [(0, 0, SeatPosition.Right), (0, 1, SeatPosition.Left), (0, 1, SeatPosition.Right)],
            first);
    }

    [Fact]
    public void SeatSingleRiders_FillsTheSeatBesideAGroupsLoneMember()
    {
        var ride = WithOnlyTheSeatBesideALoneRiderFree();

        ride.SeatSingleRiders(Riders(1), NoDelay);

        Assert.Equal(0, ride.FreeSeatCount);
        Assert.Equal(TotalSeats, ride.Mill.BoardedPassengerCount);
    }

    [Fact]
    public void SeatSingleRiders_TwoSinglesShareAnEmptyGondola()
    {
        var ride = Ride.Create();

        ride.SeatSingleRiders(Riders(2), NoDelay);

        var gondola = GondolaAt(ride, 0, 0);
        Assert.True(gondola.GetSeat(SeatPosition.Left).IsOccupied);
        Assert.True(gondola.GetSeat(SeatPosition.Right).IsOccupied);
        Assert.Equal(TotalGondolas - 1, ride.EmptyGondolaCount);
    }

    [Fact]
    public void BoardGroup_IsStillRefusedAPartlyOccupiedGondola()
    {
        var ride = Ride.Create();
        // Leave exactly one empty gondola, then put a single rider in it: the ride now
        // has a free seat but no whole empty gondola.
        ride.BoardGroup(Riders(TotalSeats - RideParameters.SeatsPerGondola), NoDelay);
        ride.SeatSingleRiders(Riders(1), NoDelay);
        Assert.Equal(1, ride.FreeSeatCount);

        Assert.Throws<DomainValidationException>(() => ride.BoardGroup(Riders(2), NoDelay));
        Assert.Throws<DomainValidationException>(() => ride.BoardGroup(Riders(1), NoDelay));
        Assert.Equal(1, ride.FreeSeatCount);
    }

    [Fact]
    public void SeatSingleRiders_MoreRidersThanFreeSeats_ThrowsAndSeatsNobody()
    {
        var ride = WithOnlyTheSeatBesideALoneRiderFree();

        Assert.Throws<DomainValidationException>(() => ride.SeatSingleRiders(Riders(2), NoDelay));

        Assert.Equal(1, ride.FreeSeatCount);
    }

    [Fact]
    public void SeatSingleRiders_HonoursTheSeatSelection()
    {
        var ride = Ride.Create();

        // Free seats in natural order: (0,0,L)=0, (0,0,R)=1, (0,1,L)=2, (0,1,R)=3 ...
        ride.SeatSingleRiders(Riders(2), NoDelay, selectSeats: (total, count) =>
        {
            Assert.Equal(TotalSeats, total);
            Assert.Equal(2, count);
            return [3, 0];
        });

        Assert.True(GondolaAt(ride, 0, 1).GetSeat(SeatPosition.Right).IsOccupied);
        Assert.True(GondolaAt(ride, 0, 0).GetSeat(SeatPosition.Left).IsOccupied);
        Assert.False(GondolaAt(ride, 0, 0).GetSeat(SeatPosition.Right).IsOccupied);
        Assert.False(GondolaAt(ride, 0, 1).GetSeat(SeatPosition.Left).IsOccupied);
    }

    [Theory]
    [InlineData(new[] { 0 })]        // too few seats for two riders
    [InlineData(new[] { 0, 0 })]     // the same seat twice
    [InlineData(new[] { 0, -1 })]    // out of range, low
    [InlineData(new[] { 0, 9999 })]  // out of range, high
    public void SeatSingleRiders_WithAnInvalidSeatSelection_ThrowsAndSeatsNobody(int[] picks)
    {
        var ride = Ride.Create();

        Assert.Throws<DomainValidationException>(
            () => ride.SeatSingleRiders(Riders(2), NoDelay, selectSeats: (_, _) => picks));

        Assert.True(ride.Mill.IsEmpty);
        Assert.Equal(RideState.Idle, ride.CurrentState);
    }

    [Fact]
    public void SeatSingleRiders_CountsEachRidersWeight_AndDrawsADelayPerRider()
    {
        var ride = Ride.Create();
        var delaysDrawn = 0;

        ride.SeatSingleRiders([new PassengerWeight(60d), new PassengerWeight(90d)], () =>
        {
            delaysDrawn++;
            return TimeSpan.Zero;
        });

        Assert.Equal(150d, ride.Mill.Hubs.Sum(h => h.PassengerLoadKg));
        Assert.Equal(2, delaysDrawn);
    }

    [Fact]
    public void SeatSingleRiders_FromIdle_MovesTheRideToLoading()
    {
        var ride = Ride.Create();

        ride.SeatSingleRiders(Riders(1), NoDelay);

        Assert.Equal(RideState.Loading, ride.CurrentState);
    }

    [Fact]
    public void SeatSingleRiders_WithNoRiders_IsRejected()
    {
        var ride = Ride.Create();

        Assert.Throws<DomainValidationException>(() => ride.SeatSingleRiders([], NoDelay));
        Assert.Equal(RideState.Idle, ride.CurrentState);
    }

    [Theory]
    [InlineData(RideState.Safe)]
    [InlineData(RideState.Started)]
    public void SeatSingleRiders_OutsideIdleOrLoading_IsRejected(RideState state)
    {
        var ride = Ride.Create();
        // An empty ride is safe, so it can be driven through Safe to Started.
        ride.RequestTransition(RideState.Loading);
        ride.RequestTransition(RideState.Safe);
        if (state == RideState.Started)
        {
            ride.RequestTransition(RideState.Started);
        }

        Assert.Throws<DomainValidationException>(() => ride.SeatSingleRiders(Riders(1), NoDelay));
        Assert.True(ride.Mill.IsEmpty);
    }
}
