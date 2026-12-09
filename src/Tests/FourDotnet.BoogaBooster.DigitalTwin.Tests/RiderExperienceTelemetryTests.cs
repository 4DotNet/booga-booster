using FourDotnet.BoogaBooster.DigitalTwin.Application;
using FourDotnet.BoogaBooster.DigitalTwin.Domain;
using Xunit;

namespace FourDotnet.BoogaBooster.DigitalTwin.Tests;

/// <summary>
/// Covers the rider-experience summary in every telemetry snapshot (rider-experience
/// spec, "Telemetry reports rider-experience averages").
/// </summary>
public class RiderExperienceTelemetryTests
{
    private static Passenger Rider(double happiness, double preferred, double nausea) =>
        new(new PassengerWeight(75), new Rating(happiness), new Rating(preferred), new Rating(nausea));

    [Fact]
    public void AnEmptyRide_ReportsNoRidersAndNoAverages()
    {
        var experience = Ride.Create().ToTelemetry().RiderExperience;

        Assert.Equal(0, experience.RiderCount);
        Assert.Null(experience.AverageHappiness);
        Assert.Null(experience.AveragePreferredIntensity);
        Assert.Null(experience.AverageNausea);
    }

    [Fact]
    public void BoardedRiders_AreAveraged()
    {
        var store = new RideStore(new RandomRideEventSampler(seed: 1));

        var telemetry = store.BoardGroup([Rider(60, 50, 0), Rider(80, 90, 40)]);

        Assert.Equal(2, telemetry.RiderExperience.RiderCount);
        Assert.Equal(70d, telemetry.RiderExperience.AverageHappiness);
        Assert.Equal(70d, telemetry.RiderExperience.AveragePreferredIntensity);
        Assert.Equal(20d, telemetry.RiderExperience.AverageNausea);
    }

    [Fact]
    public void RidersInDifferentGondolas_AreAllCounted()
    {
        var store = new RideStore(new RandomRideEventSampler(seed: 1));
        store.BoardGroup([Rider(60, 50, 0), Rider(80, 90, 40), Rider(100, 100, 100)]);

        var experience = store.GetTelemetry().RiderExperience;

        Assert.Equal(3, experience.RiderCount);
        Assert.Equal(80d, experience.AverageHappiness);
        Assert.Equal(80d, experience.AveragePreferredIntensity);
        Assert.Equal(140d / 3d, experience.AverageNausea);
    }

    [Fact]
    public void TheRiderCount_MatchesTheBoardedPassengerCount()
    {
        var store = new RideStore(new RandomRideEventSampler(seed: 1));

        var telemetry = store.BoardGroup([.. Enumerable.Range(0, 7).Select(_ => Passenger.OfWeight(70))]);

        Assert.Equal(telemetry.BoardedPassengerCount, telemetry.RiderExperience.RiderCount);
        Assert.Equal(Passenger.NeutralHappiness, telemetry.RiderExperience.AverageHappiness);
    }
}
