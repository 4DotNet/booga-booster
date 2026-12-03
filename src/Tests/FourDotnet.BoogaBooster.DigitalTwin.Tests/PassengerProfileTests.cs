using FourDotnet.BoogaBooster.Core;
using FourDotnet.BoogaBooster.DigitalTwin.Domain;
using Xunit;

namespace FourDotnet.BoogaBooster.DigitalTwin.Tests;

/// <summary>Covers <see cref="PassengerProfile"/> validation and its neutral factory.</summary>
public sealed class PassengerProfileTests
{
    private static readonly PassengerWeight Weight = new(80d);

    [Fact]
    public void Constructor_WithScoresInRange_CarriesExactlyThoseValues()
    {
        var profile = new PassengerProfile(Weight, happiness: 70d, preferredRideIntensity: 90, nausea: 12.5d);

        Assert.Same(Weight, profile.Weight);
        Assert.Equal(70d, profile.Happiness);
        Assert.Equal(90, profile.PreferredRideIntensity);
        Assert.Equal(12.5d, profile.Nausea);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    public void Constructor_AcceptsTheBounds(int score)
    {
        var profile = new PassengerProfile(Weight, score, score, score);

        Assert.Equal(score, profile.Happiness);
        Assert.Equal(score, profile.PreferredRideIntensity);
        Assert.Equal(score, profile.Nausea);
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(100.1)]
    [InlineData(double.NaN)]
    public void Constructor_RejectsHappinessOutOfRange(double happiness)
    {
        Assert.Throws<DomainValidationException>(() => new PassengerProfile(Weight, happiness, 50, 0d));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void Constructor_RejectsPreferredIntensityOutOfRange(int intensity)
    {
        Assert.Throws<DomainValidationException>(() => new PassengerProfile(Weight, 50d, intensity, 0d));
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(100.1)]
    [InlineData(double.NaN)]
    public void Constructor_RejectsNauseaOutOfRange(double nausea)
    {
        Assert.Throws<DomainValidationException>(() => new PassengerProfile(Weight, 50d, 50, nausea));
    }

    [Fact]
    public void Constructor_RejectsNullWeight()
    {
        Assert.Throws<ArgumentNullException>(() => new PassengerProfile(null!, 50d, 50, 0d));
    }

    [Fact]
    public void Neutral_UsesTheNeutralMood()
    {
        var profile = PassengerProfile.Neutral(Weight);

        Assert.Same(Weight, profile.Weight);
        Assert.Equal(75d, profile.Happiness);
        Assert.Equal(75, profile.PreferredRideIntensity);
        Assert.Equal(0d, profile.Nausea);
    }
}
