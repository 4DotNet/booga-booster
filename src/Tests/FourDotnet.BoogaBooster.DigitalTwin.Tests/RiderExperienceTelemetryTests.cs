using FourDotnet.BoogaBooster.DigitalTwin.Abstractions;
using FourDotnet.BoogaBooster.DigitalTwin.Domain;
using Xunit;

namespace FourDotnet.BoogaBooster.DigitalTwin.Tests;

public sealed class RiderExperienceTelemetryTests
{
    private static Passenger Rider(double happiness, int preferred, double nausea) =>
        new(new PassengerProfile(new PassengerWeight(75d), happiness, preferred, nausea));

    [Fact]
    public void EmptyRide_ReportsZeroRidersAndNullAverages()
    {
        var experience = Ride.Create().ToTelemetry().RiderExperience;

        Assert.Equal(0, experience.RiderCount);
        Assert.Null(experience.AverageHappiness);
        Assert.Null(experience.AveragePreferredRideIntensity);
        Assert.Null(experience.AverageNausea);
    }

    [Fact]
    public void TwoRiders_AreAveraged()
    {
        var ride = Ride.Create();
        ride.BoardPassenger(0, 0, SeatPosition.Left, Rider(60d, 50, 0d), TimeSpan.Zero);
        ride.BoardPassenger(2, 3, SeatPosition.Right, Rider(80d, 70, 20d), TimeSpan.Zero);

        var telemetry = ride.ToTelemetry();

        Assert.Equal(2, telemetry.RiderExperience.RiderCount);
        Assert.Equal(70d, telemetry.RiderExperience.AverageHappiness);
        Assert.Equal(60d, telemetry.RiderExperience.AveragePreferredRideIntensity);
        Assert.Equal(10d, telemetry.RiderExperience.AverageNausea);
    }

    [Fact]
    public void RiderCount_MatchesBoardedPassengerCount()
    {
        var ride = Ride.Create();
        ride.BoardGroup([.. Enumerable.Repeat(PassengerProfile.Neutral(new PassengerWeight(70d)), 5)], () => TimeSpan.Zero);

        var telemetry = ride.ToTelemetry();

        Assert.Equal(5, telemetry.BoardedPassengerCount);
        Assert.Equal(telemetry.BoardedPassengerCount, telemetry.RiderExperience.RiderCount);
    }
}
