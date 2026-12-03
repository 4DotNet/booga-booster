using FourDotnet.BoogaBooster.DigitalTwin.Abstractions;
using FourDotnet.BoogaBooster.DigitalTwin.Domain;
using Xunit;

namespace FourDotnet.BoogaBooster.DigitalTwin.Tests;

/// <summary>Mood only moves while the ride is in motion (docs/06 §6.7).</summary>
public sealed class RideMoodPhaseTests
{
    private const double SecondsToSettle = 2d;
    private const double SecondsObserved = 5d;
    private const int RestIntensity = 22;
    private const double StartHappiness = 50d;

    private static Passenger BoardOne(Ride ride)
    {
        var passenger = new Passenger(
            new PassengerProfile(new PassengerWeight(75d), StartHappiness, RestIntensity, RideParameters.NeutralNausea));
        ride.BoardPassenger(0, 0, SeatPosition.Left, passenger, TimeSpan.FromSeconds(1));
        return passenger;
    }

    [Fact]
    public void Mood_IsUnchanged_WhileLoadingAndSafe()
    {
        var ride = Ride.Create();
        var passenger = BoardOne(ride);

        RideSafetyTests.Advance(ride, SecondsToSettle);
        Assert.Equal(RideState.Loading, ride.CurrentState);
        ride.RequestTransition(RideState.Safe);
        RideSafetyTests.Advance(ride, SecondsObserved);

        Assert.Equal(StartHappiness, passenger.Happiness);
        Assert.Equal(RideParameters.NeutralNausea, passenger.Nausea);
    }

    [Fact]
    public void Mood_Changes_WhileStarted()
    {
        var ride = Ride.Create();
        var passenger = BoardOne(ride);
        RideSafetyTests.Advance(ride, SecondsToSettle);
        ride.RequestTransition(RideState.Safe);
        ride.RequestTransition(RideState.Started);

        RideSafetyTests.Advance(ride, SecondsObserved);

        Assert.True(passenger.Happiness > StartHappiness);
    }

    [Fact]
    public void Mood_IsUnchanged_WhileOffloading()
    {
        var ride = Ride.Create();
        var passenger = BoardOne(ride);
        RideSafetyTests.Advance(ride, SecondsToSettle);
        ride.RequestTransition(RideState.Safe);
        ride.RequestTransition(RideState.Started);
        ride.RequestTransition(RideState.Stopping);

        while (ride.CurrentState != RideState.Offloading)
        {
            ride.Advance(TestHelpers.Dt);
        }

        var atOffloading = passenger.Happiness;
        ride.Advance(TestHelpers.Dt);

        Assert.Equal(atOffloading, passenger.Happiness);
    }
}
