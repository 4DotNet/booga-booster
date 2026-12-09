using FourDotnet.BoogaBooster.DigitalTwin.Abstractions;
using FourDotnet.BoogaBooster.DigitalTwin.Domain;
using Xunit;

namespace FourDotnet.BoogaBooster.DigitalTwin.Tests;

/// <summary>
/// Covers when, across the ride's lifecycle, moods evolve (<c>docs/06-rider-experience.md</c>
/// §6.1): only while the physics runs. Seated passengers waiting for dispatch are neither
/// rewarded nor penalised, and nothing of a ride's intensity lingers once it is at rest.
/// </summary>
public class RideMoodLifecycleTests
{
    /// <summary>
    /// Fills every seat with equal-weight riders (so the load is balanced) whose mood is
    /// deliberately far from neutral, and returns them.
    /// </summary>
    private static Passenger[] FillWithMoodyRiders(Ride ride)
    {
        var riders = new List<Passenger>();
        foreach (var hub in ride.Mill.Hubs)
        {
            foreach (var gondola in hub.Gondolas)
            {
                foreach (var seat in new[] { SeatPosition.Left, SeatPosition.Right })
                {
                    var rider = new Passenger(new PassengerWeight(75d), new Rating(42d), new Rating(5d), new Rating(17d));
                    ride.BoardPassenger(hub.Index, gondola.Index, seat, rider, TimeSpan.Zero);
                    riders.Add(rider);
                }
            }
        }

        return [.. riders];
    }

    private static void AssertMoodsUnchanged(IEnumerable<Passenger> riders)
    {
        Assert.All(riders, rider =>
        {
            Assert.Equal(42d, rider.Happiness.Value);
            Assert.Equal(5d, rider.PreferredIntensity.Value);
            Assert.Equal(17d, rider.Nausea.Value);
        });
    }

    [Fact]
    public void WhileLoading_SeatedRidersMoodsDoNotChange()
    {
        var ride = Ride.Create();
        var riders = FillWithMoodyRiders(ride);

        RideSafetyTests.Advance(ride, seconds: 5d);

        Assert.Equal(RideState.Loading, ride.CurrentState);
        AssertMoodsUnchanged(riders);
    }

    [Fact]
    public void WhileSafeAndWaitingForDispatch_SeatedRidersMoodsDoNotChange()
    {
        var ride = Ride.Create();
        var riders = FillWithMoodyRiders(ride);
        RideSafetyTests.Advance(ride, seconds: 1d);
        ride.RequestTransition(RideState.Safe);

        RideSafetyTests.Advance(ride, seconds: 5d);

        Assert.Equal(RideState.Safe, ride.CurrentState);
        AssertMoodsUnchanged(riders);
    }

    [Fact]
    public void OnceStarted_TheRideDoesMoveTheMoods()
    {
        // Counterpart of the two tests above, so they cannot pass merely because
        // these riders' moods never move.
        var ride = Ride.Create();
        var riders = FillWithMoodyRiders(ride);
        RideSafetyTests.Advance(ride, seconds: 1d);
        ride.RequestTransition(RideState.Safe);
        ride.RequestTransition(RideState.Started);
        ride.SetMainEnginePower(new EnginePower(100));
        ride.SetHubEnginePower(new EnginePower(100));

        RideSafetyTests.Advance(ride, seconds: 10d);

        Assert.Contains(riders, rider => rider.Nausea.Value > 17d);
    }

    [Fact]
    public void AfterTheRideStops_EveryGondolaReadsZeroIntensity()
    {
        var ride = Ride.Create();
        FillWithMoodyRiders(ride);
        RideSafetyTests.Advance(ride, seconds: 1d);
        ride.RequestTransition(RideState.Safe);
        ride.RequestTransition(RideState.Started);
        ride.SetMainEnginePower(new EnginePower(100));
        ride.SetHubEnginePower(new EnginePower(100));
        RideSafetyTests.Advance(ride, seconds: 10d);
        var gondolas = ride.Mill.Hubs.SelectMany(hub => hub.Gondolas).ToArray();
        Assert.Contains(gondolas, gondola => gondola.ExperiencedIntensity > 0d);

        ride.RequestTransition(RideState.Stopping);
        RideSafetyTests.Advance(ride, seconds: 15d);

        Assert.NotEqual(RideState.Stopping, ride.CurrentState);
        Assert.All(gondolas, gondola => Assert.Equal(0d, gondola.ExperiencedIntensity));
    }
}
