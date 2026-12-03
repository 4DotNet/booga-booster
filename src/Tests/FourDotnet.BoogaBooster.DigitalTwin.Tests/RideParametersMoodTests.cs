using FourDotnet.BoogaBooster.DigitalTwin.Domain;
using Xunit;

namespace FourDotnet.BoogaBooster.DigitalTwin.Tests;

/// <summary>
/// Pins the guest-mood tuning constants to the values derived in
/// <c>docs/06-rider-experience.md</c> and <c>docs/appendix-parameters.md</c>, so a
/// retune is a deliberate, visible change.
/// </summary>
public sealed class RideParametersMoodTests
{
    [Fact]
    public void MoodScale_IsZeroToOneHundred()
    {
        Assert.Equal(0d, RideParameters.MinMoodScore);
        Assert.Equal(100d, RideParameters.MaxMoodScore);
    }

    [Fact]
    public void NeutralMood_IsTheArrivalRangeMidpoint()
    {
        Assert.Equal(75d, RideParameters.NeutralHappiness);
        Assert.Equal(75, RideParameters.NeutralPreferredIntensity);
        Assert.Equal(0d, RideParameters.NeutralNausea);
    }

    [Fact]
    public void HappinessModel_MatchesTheDerivedConstants()
    {
        Assert.Equal(1d, RideParameters.HappinessGainRate);
        Assert.Equal(15d, RideParameters.HappinessBand);
    }

    [Fact]
    public void NauseaModel_DoublesEveryTenSeconds()
    {
        Assert.Equal(30d, RideParameters.NauseaGap);
        Assert.Equal(1d, RideParameters.NauseaOffset);
        Assert.Equal(Math.Log(2d) / 10d, RideParameters.NauseaGrowthRate, precision: 12);
    }

    [Fact]
    public void OverGShock_IsTwentyFivePointsAfterOneSecond()
    {
        Assert.Equal(1d, RideParameters.OverGDwellSeconds);
        Assert.Equal(25d, RideParameters.OverGShock);
        Assert.Equal(1d, RideParameters.RestingFeltG);
    }
}
