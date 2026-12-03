using FourDotnet.BoogaBooster.Core;
using FourDotnet.BoogaBooster.DigitalTwin.Domain;
using Xunit;

namespace FourDotnet.BoogaBooster.DigitalTwin.Tests;

/// <summary>
/// Covers a <see cref="Passenger"/>'s mood on the ride against the worked values in
/// <c>docs/06-rider-experience.md</c> §6.4–6.6.
/// </summary>
public sealed class PassengerMoodTests
{
    private const double Tolerance = 1e-6;
    private const double FineStep = 1d / 120d;

    private static Passenger Rider(double happiness = 50d, int preferred = 50, double nausea = 0d) =>
        new(new PassengerProfile(new PassengerWeight(75d), happiness, preferred, nausea));

    private static void Ride(Passenger passenger, double intensity, double seconds, double dt = FineStep)
    {
        var steps = (int)Math.Round(seconds / dt);
        for (var i = 0; i < steps; i++)
        {
            passenger.ExperienceIntensity(intensity, dt);
        }
    }

    [Fact]
    public void Constructor_CarriesTheProfile()
    {
        var passenger = new Passenger(new PassengerProfile(new PassengerWeight(82d), 61d, 88, 7d));

        Assert.Equal(82d, passenger.Weight.Kilograms);
        Assert.Equal(61d, passenger.Happiness);
        Assert.Equal(88, passenger.PreferredRideIntensity);
        Assert.Equal(7d, passenger.Nausea);
    }

    [Fact]
    public void Constructor_RejectsANullProfile()
    {
        Assert.Throws<ArgumentNullException>(() => new Passenger(null!));
    }

    [Fact]
    public void OfWeight_BoardsWithTheNeutralMood()
    {
        var passenger = Passenger.OfWeight(90d);

        Assert.Equal(90d, passenger.Weight.Kilograms);
        Assert.Equal(75d, passenger.Happiness);
        Assert.Equal(75, passenger.PreferredRideIntensity);
        Assert.Equal(0d, passenger.Nausea);
    }

    [Theory]
    [InlineData(50, 50d)]
    [InlineData(100, 100d)]
    public void PerfectMatch_GainsTenPointsInTenSeconds(int preferred, double intensity)
    {
        var passenger = Rider(happiness: 50d, preferred: preferred);

        Ride(passenger, intensity, seconds: 10d);

        Assert.Equal(60d, passenger.Happiness, Tolerance);
    }

    [Fact]
    public void PartialMatch_GainsHalfTheRate()
    {
        var passenger = Rider(happiness: 50d, preferred: 60);

        Ride(passenger, intensity: 52.5d, seconds: 10d);

        Assert.Equal(55d, passenger.Happiness, Tolerance);
    }

    [Fact]
    public void FarOffIntensity_GainsAndLosesNothing()
    {
        var passenger = Rider(happiness: 50d, preferred: 100);

        Ride(passenger, intensity: 50d, seconds: 10d);

        Assert.Equal(50d, passenger.Happiness);
    }

    [Fact]
    public void AtTheEdgeOfTheBand_GainsNothing()
    {
        var passenger = Rider(happiness: 50d, preferred: 50);

        Ride(passenger, intensity: 65d, seconds: 10d);

        Assert.Equal(50d, passenger.Happiness);
    }

    [Fact]
    public void Happiness_NeverExceedsOneHundred()
    {
        var passenger = Rider(happiness: 99.5d, preferred: 50);

        Ride(passenger, intensity: 50d, seconds: 10d);

        Assert.Equal(100d, passenger.Happiness);
    }

    [Fact]
    public void Nausea_AfterFortySecondsAtAThirtyPointGap_IsFifteen()
    {
        var passenger = Rider(preferred: 50);

        Ride(passenger, intensity: 80d, seconds: 40d);

        Assert.Equal(15d, passenger.Nausea, precision: 3);
    }

    [Theory]
    [InlineData(20d, 3d)]
    [InlineData(60d, 63d)]
    public void Nausea_FollowsTheDerivedTable(double seconds, double expected)
    {
        var passenger = Rider(preferred: 50);

        Ride(passenger, intensity: 80d, seconds: seconds);

        Assert.Equal(expected, passenger.Nausea, precision: 3);
    }

    [Fact]
    public void Nausea_DoesNotDependOnTheStepSize()
    {
        var fine = Rider(preferred: 50);
        var coarse = Rider(preferred: 50);

        Ride(fine, intensity: 80d, seconds: 40d, dt: FineStep);
        Ride(coarse, intensity: 80d, seconds: 40d, dt: 1d);

        Assert.Equal(fine.Nausea, coarse.Nausea, precision: 9);
    }

    [Fact]
    public void Nausea_UnderAThirtyPointGap_StaysAsItIs()
    {
        var passenger = Rider(preferred: 50, nausea: 4d);

        Ride(passenger, intensity: 79d, seconds: 60d);

        Assert.Equal(4d, passenger.Nausea);
    }

    [Fact]
    public void Nausea_OnARideBelowPreference_StaysAsItIs()
    {
        var passenger = Rider(preferred: 100, nausea: 4d);

        Ride(passenger, intensity: 22d, seconds: 60d);

        Assert.Equal(4d, passenger.Nausea);
    }

    [Fact]
    public void Nausea_IsCappedAtOneHundred()
    {
        var passenger = Rider(preferred: 50, nausea: 99d);

        Ride(passenger, intensity: 100d, seconds: 60d);

        Assert.Equal(100d, passenger.Nausea);
    }

    [Theory]
    [InlineData(double.NaN, 1d)]
    [InlineData(double.PositiveInfinity, 1d)]
    [InlineData(50d, double.NaN)]
    [InlineData(50d, double.NegativeInfinity)]
    [InlineData(50d, -0.01d)]
    public void ExperienceIntensity_RejectsInvalidInput(double intensity, double dt)
    {
        var passenger = Rider();

        Assert.Throws<DomainValidationException>(() => passenger.ExperienceIntensity(intensity, dt));
        Assert.Equal(50d, passenger.Happiness);
    }

    [Fact]
    public void SufferOverGShock_AddsTwentyFivePoints()
    {
        var passenger = Rider(nausea: 10d);

        passenger.SufferOverGShock();

        Assert.Equal(35d, passenger.Nausea);
    }

    [Fact]
    public void SufferOverGShock_IsCappedAtOneHundred()
    {
        var passenger = Rider(nausea: 90d);

        passenger.SufferOverGShock();

        Assert.Equal(100d, passenger.Nausea);
    }

    [Fact]
    public void Riding_DoesNotChangeWeightOrPreference()
    {
        var passenger = Rider(preferred: 50);

        Ride(passenger, intensity: 80d, seconds: 5d);

        Assert.Equal(75d, passenger.Weight.Kilograms);
        Assert.Equal(50, passenger.PreferredRideIntensity);
    }
}
