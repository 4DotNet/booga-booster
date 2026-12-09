using FourDotnet.BoogaBooster.Core;
using FourDotnet.BoogaBooster.DigitalTwin.Domain;
using Xunit;

namespace FourDotnet.BoogaBooster.DigitalTwin.Tests;

/// <summary>
/// Covers the mood a <see cref="Passenger"/> carries and how its intent-revealing
/// operations evolve it (rider-experience spec).
/// </summary>
public class PassengerMoodTests
{
    private const double Dt = 1d / 120d;

    private static Passenger Rider(double happiness, double preferred, double nausea) =>
        new(new PassengerWeight(80), new Rating(happiness), new Rating(preferred), new Rating(nausea));

    [Fact]
    public void OfWeight_BoardsWithANeutralMood()
    {
        var passenger = Passenger.OfWeight(80);

        Assert.Equal(80d, passenger.Weight.Kilograms);
        Assert.Equal(75d, passenger.Happiness.Value);
        Assert.Equal(75d, passenger.PreferredIntensity.Value);
        Assert.Equal(0d, passenger.Nausea.Value);
    }

    [Fact]
    public void Constructor_CarriesTheGivenMood()
    {
        // rider-experience spec: "Mood carried onto the ride".
        var passenger = Rider(happiness: 74, preferred: 60, nausea: 0);

        Assert.Equal(74d, passenger.Happiness.Value);
        Assert.Equal(60d, passenger.PreferredIntensity.Value);
        Assert.Equal(0d, passenger.Nausea.Value);
        Assert.Equal(DomainModelState.New, passenger.State);
    }

    [Fact]
    public void Constructor_WithNullWeight_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new Passenger(null!, new Rating(1), new Rating(1), new Rating(1)));
    }

    [Fact]
    public void ExperienceIntensity_AtTheirPreference_MakesThemHappier()
    {
        var passenger = Rider(happiness: 60, preferred: 50, nausea: 0);

        for (var tick = 0; tick < 1_200; tick++)
        {
            passenger.ExperienceIntensity(50, Dt);
        }

        Assert.Equal(70d, passenger.Happiness.Value, precision: 9);
        Assert.Equal(0d, passenger.Nausea.Value);
    }

    [Fact]
    public void ExperienceIntensity_FarTooIntense_MakesThemNauseous()
    {
        var passenger = Rider(happiness: 60, preferred: 50, nausea: 0);

        for (var tick = 0; tick < 600; tick++)
        {
            passenger.ExperienceIntensity(85, Dt);
        }

        Assert.True(passenger.Nausea.Value > 0d);
    }

    [Fact]
    public void ExperienceIntensity_NeverChangesThePreference()
    {
        var passenger = Rider(happiness: 60, preferred: 72, nausea: 0);

        for (var tick = 0; tick < 2_400; tick++)
        {
            passenger.ExperienceIntensity(tick % 101, Dt);
        }

        Assert.Equal(72d, passenger.PreferredIntensity.Value);
    }

    [Theory]
    [InlineData(-0.1d)]
    [InlineData(100.1d)]
    [InlineData(double.NaN)]
    public void ExperienceIntensity_OutsideTheScale_Throws(double intensity)
    {
        Assert.Throws<DomainValidationException>(() => Rider(60, 50, 0).ExperienceIntensity(intensity, Dt));
    }

    [Theory]
    [InlineData(0d)]
    [InlineData(-Dt)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void ExperienceIntensity_WithANonPositiveStep_Throws(double dtSeconds)
    {
        Assert.Throws<DomainValidationException>(() => Rider(60, 50, 0).ExperienceIntensity(50, dtSeconds));
    }

    [Fact]
    public void SufferMaxGEpisode_AddsTwentyFiveNausea()
    {
        var passenger = Rider(happiness: 60, preferred: 50, nausea: 10);

        passenger.SufferMaxGEpisode();

        Assert.Equal(35d, passenger.Nausea.Value);
        Assert.Equal(60d, passenger.Happiness.Value);
    }

    [Fact]
    public void SufferMaxGEpisode_IsCappedAtOneHundred()
    {
        var passenger = Rider(happiness: 60, preferred: 50, nausea: 90);

        passenger.SufferMaxGEpisode();

        Assert.Equal(100d, passenger.Nausea.Value);
    }
}
