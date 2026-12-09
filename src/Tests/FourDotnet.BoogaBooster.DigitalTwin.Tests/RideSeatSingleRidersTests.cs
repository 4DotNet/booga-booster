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

    /// <summary>
    /// Boards a group of <paramref name="size"/> into the named empty gondolas, so a
    /// test can arrange exactly which gondolas are full or hold a lone rider.
    /// </summary>
    private static void BoardAt(Ride ride, int size, params (int Hub, int Gondola)[] gondolas)
    {
        var empty = ride.Mill.EmptyGondolas().ToList();
        int[] picks = [.. gondolas.Select(t => empty.FindIndex(g => g.HubIndex == t.Hub && g.Index == t.Gondola))];
        ride.BoardGroup(Riders(size), NoDelay, (_, _) => picks);
    }

    [Fact]
    public void AnEmptyRide_HasEverySeatFree()
    {
        var ride = Ride.Create();

        Assert.Equal(TotalSeats, ride.FreeSeatCount);
        Assert.Equal(TotalSeats, ride.GroupBoardableSeats);
        Assert.Empty(ride.Mill.PartlyOccupiedGondolas());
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
    public void PartlyOccupiedGondolas_ListsOnlyGondolasWithOneFreeSeat_InStableOrder()
    {
        var ride = Ride.Create();
        BoardAt(ride, 1, (1, 1)); // alone
        BoardAt(ride, 2, (0, 0)); // full
        BoardAt(ride, 1, (0, 2)); // alone

        var partly = ride.Mill.PartlyOccupiedGondolas().Select(g => (g.HubIndex, g.Index)).ToArray();

        Assert.Equal([(0, 2), (1, 1)], partly);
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
    public void StrandedSeats_AreFilledBeforeAnEmptyGondolaIsOpened()
    {
        var ride = Ride.Create();
        BoardAt(ride, 1, (0, 3)); // alone
        BoardAt(ride, 3, (1, 3), (2, 1)); // pair in hub 1 gondola 3, odd member alone in hub 2 gondola 1

        ride.SeatSingleRiders(Riders(3), NoDelay);

        // Both stranded seats are filled; only the third rider opens an empty gondola.
        Assert.Single(ride.Mill.PartlyOccupiedGondolas()); // only the third rider, alone in a fresh gondola
        Assert.Equal(2, GondolaAt(ride, 0, 3).OccupiedSeatCount);
        Assert.Equal(2, ride.Mill.GetHub(2).GetGondola(1).OccupiedSeatCount);
        Assert.Equal(TotalGondolas - 4, ride.EmptyGondolaCount);
    }

    [Fact]
    public void TheSelector_ChoosesWhichStrandedSeat_WhenThereAreMoreThanRiders()
    {
        var ride = Ride.Create();
        BoardAt(ride, 1, (0, 0));
        BoardAt(ride, 1, (1, 1));

        ride.SeatSingleRiders(Riders(1), NoDelay, (total, count) =>
        {
            Assert.Equal((2, 1), (total, count));
            return [1];
        });

        Assert.Equal(2, ride.Mill.GetHub(1).GetGondola(1).OccupiedSeatCount);
        Assert.Equal(1, GondolaAt(ride, 0, 0).OccupiedSeatCount);
    }

    [Fact]
    public void TheSelector_ChoosesWhichEmptyGondolas_PairsFill_WithAnOddLastRiderAlone()
    {
        var ride = Ride.Create();

        ride.SeatSingleRiders(
            [new PassengerWeight(60d), new PassengerWeight(70d), new PassengerWeight(90d)],
            NoDelay,
            (total, count) =>
            {
                Assert.Equal((TotalGondolas, 2), (total, count));
                return [5, 2];
            });

        var paired = ride.Mill.GetHub(1).GetGondola(1);
        Assert.Equal(60d, paired.GetSeat(SeatPosition.Left).OccupiedKg);
        Assert.Equal(70d, paired.GetSeat(SeatPosition.Right).OccupiedKg);
        Assert.Equal(90d, GondolaAt(ride, 0, 2).GetSeat(SeatPosition.Left).OccupiedKg);
        Assert.False(IsOccupied(ride, 0, 2, SeatPosition.Right));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    [InlineData(2024)]
    public void ThroughTheStore_WithTheRealSampler_ASingleRiderAlwaysFillsTheStrandedSeat(int seed)
    {
        // Production path: random gondola choice for the group, random choice for the
        // single — yet the single must still land beside the lone group member.
        var store = new RideStore(new RandomRideEventSampler(seed));
        store.RequestStateTransition(RideState.Loading);
        store.BoardGroup(Riders(3));
        Assert.Equal(TotalSeats - 3, store.FreeSeatCount);

        store.SeatSingleRiders(Riders(1));

        var telemetry = store.GetTelemetry();
        Assert.DoesNotContain(telemetry.Gondolas, g => g.Seats.Count(s => s.IsOccupied) == 1);
        Assert.Equal(TotalSeats - 4, store.FreeSeatCount);
    }

    [Fact]
    public void ThroughTheStore_TwoSingleRidersShareAnEmptyGondola()
    {
        var store = new RideStore(new RandomRideEventSampler(seed: 3));
        store.RequestStateTransition(RideState.Loading);

        store.SeatSingleRiders(Riders(2));

        Assert.Equal(TotalSeats - 2, store.FreeSeatCount);
        Assert.Equal(TotalGondolas - 1, store.EmptyGondolaCount);
    }

    [Fact]
    public void ANegativeDelayForALaterRider_SeatsNobody_AndLeavesTheRideIdle()
    {
        var ride = Ride.Create();
        var delays = new Queue<TimeSpan>([TimeSpan.Zero, TimeSpan.FromSeconds(-1)]);

        Assert.Throws<DomainValidationException>(() => ride.SeatSingleRiders(Riders(2), delays.Dequeue));

        Assert.True(ride.Mill.IsEmpty);
        Assert.Equal(TotalSeats, ride.FreeSeatCount);
        Assert.Equal(RideState.Idle, ride.CurrentState);
    }

    [Theory]
    [InlineData(new[] { 0 })] // too few picks
    [InlineData(new[] { 0, 0 })] // not distinct
    [InlineData(new[] { 0, 16 })] // out of range
    [InlineData(new[] { -1, 0 })] // negative
    public void AnInvalidGondolaSelection_Throws_AndSeatsNobody(int[] picks)
    {
        var ride = Ride.Create();

        Assert.Throws<DomainValidationException>(() => ride.SeatSingleRiders(Riders(3), NoDelay, (_, _) => picks));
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
