using FourDotnet.BoogaBooster.Core;
using FourDotnet.BoogaBooster.DigitalTwin.Abstractions;
using FourDotnet.BoogaBooster.DigitalTwin.Application;
using FourDotnet.BoogaBooster.DigitalTwin.Domain;
using Xunit;

namespace FourDotnet.BoogaBooster.DigitalTwin.Tests;

/// <summary>
/// Covers <see cref="Ride.SeatSingleRiders"/> and the free-seat measures it relies
/// on (single-rider-loading spec): a single rider may take any unoccupied seat,
/// including the one beside a stranger, while a group is still confined to whole
/// empty gondolas.
/// </summary>
public sealed class RideSeatSingleRidersTests
{
    private const int TotalGondolas = RideParameters.HubCount * RideParameters.GondolasPerHub;
    private const int TotalSeats = TotalGondolas * RideParameters.SeatsPerGondola;

    private static readonly Func<TimeSpan> NoDelay = () => TimeSpan.Zero;

    private static IReadOnlyList<PassengerWeight> Riders(int count, double kilograms = 75d) =>
        Enumerable.Range(0, count).Select(_ => new PassengerWeight(kilograms)).ToArray();

    private static Gondola GondolaAt(Ride ride, int hub, int gondola) => ride.Mill.GetHub(hub).GetGondola(gondola);

    private static bool IsOccupied(Ride ride, int hub, int gondola, SeatPosition seat) =>
        GondolaAt(ride, hub, gondola).GetSeat(seat).IsOccupied;

    [Fact]
    public void AnEmptyRide_HasEverySeatFree()
    {
        var ride = Ride.Create();

        Assert.Equal(TotalSeats, ride.FreeSeatCount);
        Assert.Equal(TotalSeats, ride.GroupBoardableSeats);
        Assert.Equal(TotalSeats, ride.Mill.FreeSeats().Count());
    }

    [Fact]
    public void ALoneGroupMember_LeavesASeatFreeForSingles_ButNotForGroups()
    {
        var ride = Ride.Create();

        ride.BoardGroup(Riders(1), NoDelay);

        Assert.Equal(TotalSeats - 1, ride.FreeSeatCount);
        Assert.Equal(TotalSeats - 2, ride.GroupBoardableSeats);
        Assert.Equal(TotalGondolas - 1, ride.EmptyGondolaCount);
    }

    [Fact]
    public void FreeSeats_FollowsHubThenGondolaOrder_LeftBeforeRight()
    {
        var ride = Ride.Create();
        ride.BoardGroup(Riders(1), NoDelay); // hub 0, gondola 0, left seat

        var free = ride.Mill.FreeSeats().Take(3).ToArray();

        Assert.Equal((0, 0, SeatPosition.Right), (free[0].Gondola.HubIndex, free[0].Gondola.Index, free[0].Seat));
        Assert.Equal((0, 1, SeatPosition.Left), (free[1].Gondola.HubIndex, free[1].Gondola.Index, free[1].Seat));
        Assert.Equal((0, 1, SeatPosition.Right), (free[2].Gondola.HubIndex, free[2].Gondola.Index, free[2].Seat));
    }

    [Fact]
    public void ASingleRider_FillsTheSeatBesideAnEarlierGroupsLoneMember()
    {
        var ride = Ride.Create();
        ride.BoardGroup(Riders(3), NoDelay); // a pair in gondola 0, the odd member alone in gondola 1
        Assert.False(IsOccupied(ride, 0, 1, SeatPosition.Right));

        ride.SeatSingleRiders(Riders(1), NoDelay);

        Assert.True(IsOccupied(ride, 0, 1, SeatPosition.Right));
        Assert.Equal(2, GondolaAt(ride, 0, 1).OccupiedSeatCount);
        Assert.Equal(TotalGondolas - 2, ride.EmptyGondolaCount);
    }

    [Fact]
    public void TwoSingleRiders_ShareAnEmptyGondola()
    {
        var ride = Ride.Create();

        ride.SeatSingleRiders(Riders(2), NoDelay);

        Assert.Equal(2, GondolaAt(ride, 0, 0).OccupiedSeatCount);
        Assert.Equal(TotalGondolas - 1, ride.EmptyGondolaCount);
    }

    [Fact]
    public void AGroup_IsStillRefusedAPartlyOccupiedGondola()
    {
        var ride = Ride.Create();
        // Leave exactly one gondola that is only half full: 30 riders fill 15 gondolas,
        // then a single rider takes one seat of the last.
        ride.BoardGroup(Riders(30), NoDelay);
        ride.SeatSingleRiders(Riders(1), NoDelay);
        Assert.Equal(1, ride.FreeSeatCount);
        Assert.Equal(0, ride.EmptyGondolaCount);

        Assert.Throws<DomainValidationException>(() => ride.BoardGroup(Riders(1), NoDelay));
        Assert.Equal(1, ride.FreeSeatCount);
    }

    [Fact]
    public void EveryFreeSeat_CanBeFilled()
    {
        var ride = Ride.Create();
        ride.BoardGroup(Riders(5), NoDelay); // strands one seat

        ride.SeatSingleRiders(Riders(TotalSeats - 5), NoDelay);

        Assert.Equal(0, ride.FreeSeatCount);
        Assert.Equal(TotalSeats, ride.Mill.BoardedPassengerCount);
    }

    [Fact]
    public void SeatingMoreRidersThanFreeSeats_Throws_AndSeatsNobody()
    {
        var ride = Ride.Create();
        ride.BoardGroup(Riders(TotalSeats - 2), NoDelay);

        Assert.Throws<DomainValidationException>(() => ride.SeatSingleRiders(Riders(3), NoDelay));
        Assert.Equal(2, ride.FreeSeatCount);
    }

    [Fact]
    public void SeatSelection_IsHonoured()
    {
        var ride = Ride.Create();

        // Free-seat indices 5 and 0: hub 0 gondola 2 right seat, then hub 0 gondola 0 left seat.
        ride.SeatSingleRiders([new PassengerWeight(60d), new PassengerWeight(90d)], NoDelay, (_, _) => [5, 0]);

        Assert.Equal(60d, GondolaAt(ride, 0, 2).GetSeat(SeatPosition.Right).OccupiedKg);
        Assert.Equal(90d, GondolaAt(ride, 0, 0).GetSeat(SeatPosition.Left).OccupiedKg);
        Assert.Equal(TotalSeats - 2, ride.FreeSeatCount);
    }

    [Fact]
    public void RandomSeatSelection_SeatsEveryRiderInADistinctFreeSeat()
    {
        var ride = Ride.Create();
        var sampler = new RandomRideEventSampler(seed: 11);
        ride.BoardGroup(Riders(7), NoDelay);

        ride.SeatSingleRiders(Riders(10), NoDelay, sampler.NextSeatSelection);

        Assert.Equal(17, ride.Mill.BoardedPassengerCount);
        Assert.Equal(TotalSeats - 17, ride.FreeSeatCount);
    }

    [Theory]
    [InlineData(new[] { 0 })] // too few picks
    [InlineData(new[] { 0, 0 })] // not distinct
    [InlineData(new[] { 0, 32 })] // out of range
    [InlineData(new[] { -1, 0 })] // negative
    public void AnInvalidSeatSelection_Throws_AndSeatsNobody(int[] picks)
    {
        var ride = Ride.Create();

        Assert.Throws<DomainValidationException>(() => ride.SeatSingleRiders(Riders(2), NoDelay, (_, _) => picks));
        Assert.True(ride.Mill.IsEmpty);
        Assert.Equal(RideState.Idle, ride.CurrentState);
    }

    [Fact]
    public void Seating_FromIdle_MovesTheRideToLoading()
    {
        var ride = Ride.Create();

        ride.SeatSingleRiders(Riders(1), NoDelay);

        Assert.Equal(RideState.Loading, ride.CurrentState);
    }

    [Fact]
    public void Seating_DrawsARestraintDelayPerRider()
    {
        var ride = Ride.Create();
        var draws = 0;

        ride.SeatSingleRiders(Riders(3), () =>
        {
            draws++;
            return TimeSpan.FromSeconds(10);
        });

        Assert.Equal(3, draws);
    }

    [Theory]
    [InlineData(RideState.Safe)]
    [InlineData(RideState.Started)]
    public void Seating_FromANonLoadableState_Throws(RideState state)
    {
        var ride = Ride.Create();
        ride.RequestTransition(RideState.Loading);
        ride.RequestTransition(RideState.Safe);
        if (state == RideState.Started)
        {
            ride.RequestTransition(RideState.Started);
        }

        Assert.Throws<DomainValidationException>(() => ride.SeatSingleRiders(Riders(1), NoDelay));
        Assert.True(ride.Mill.IsEmpty);
    }

    [Fact]
    public void Seating_NobodyOrNull_IsRejected()
    {
        var ride = Ride.Create();

        Assert.Throws<DomainValidationException>(() => ride.SeatSingleRiders([], NoDelay));
        Assert.Throws<ArgumentNullException>(() => ride.SeatSingleRiders(null!, NoDelay));
        Assert.Throws<ArgumentNullException>(() => ride.SeatSingleRiders(Riders(1), null!));
    }
}
