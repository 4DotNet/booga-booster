using FourDotnet.BoogaBooster.Core;
using FourDotnet.BoogaBooster.Queue.Domain;
using Xunit;

namespace FourDotnet.BoogaBooster.Queue.Tests;

/// <summary>
/// Covers the <see cref="Rating"/> and <see cref="GuestMood"/> value objects: every
/// mood rating lives on the closed scale [0, 100] (guest-mood spec, "Every guest
/// carries three mood ratings").
/// </summary>
public class GuestMoodTests
{
    [Theory]
    [InlineData(0d)]
    [InlineData(42.5d)]
    [InlineData(100d)]
    public void Rating_WithinBounds_IsAccepted(double value)
    {
        Assert.Equal(value, new Rating(value).Value);
    }

    [Theory]
    [InlineData(-1d)]
    [InlineData(101d)]
    [InlineData(-0.0001d)]
    [InlineData(100.0001d)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void Rating_OutsideBoundsOrNotFinite_Throws(double value)
    {
        Assert.Throws<DomainValidationException>(() => new Rating(value));
    }

    [Fact]
    public void Rating_Default_IsAValidZero()
    {
        Assert.Equal(0d, default(Rating).Value);
    }

    [Fact]
    public void GuestMood_AtTheBounds_IsCreatedWithExactlyThoseRatings()
    {
        var mood = GuestMood.Of(happiness: 0, preferredIntensity: 100, nausea: 100);

        Assert.Equal(0d, mood.Happiness.Value);
        Assert.Equal(100d, mood.PreferredIntensity.Value);
        Assert.Equal(100d, mood.Nausea.Value);
    }

    [Theory]
    [InlineData(101d, 50d, 0d)]
    [InlineData(70d, 50d, -1d)]
    [InlineData(70d, 101d, 0d)]
    public void GuestMood_WithARatingOutOfRange_Throws(double happiness, double preferred, double nausea)
    {
        Assert.Throws<DomainValidationException>(() => GuestMood.Of(happiness, preferred, nausea));
    }

    [Fact]
    public void GuestMood_IsAValueObject()
    {
        Assert.Equal(GuestMood.Of(70, 60, 0), GuestMood.Of(70, 60, 0));
        Assert.NotEqual(GuestMood.Of(70, 60, 0), GuestMood.Of(71, 60, 0));
    }
}
