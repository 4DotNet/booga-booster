using FourDotnet.BoogaBooster.Core;
using FourDotnet.BoogaBooster.DigitalTwin.Domain;
using Xunit;

namespace FourDotnet.BoogaBooster.DigitalTwin.Tests;

/// <summary>
/// Covers <see cref="RiderExperienceModel"/> and the DigitalTwin <see cref="Rating"/>
/// against <c>docs/06-rider-experience.md</c> and the rider-experience spec scenarios
/// that need no gondola. Every ride is stepped at the real fixed 1/120 s tick.
/// </summary>
public class RiderExperienceModelTests
{
    private const double Dt = 1d / 120d;
    private const int TicksPerSecond = 120;

    private static Rating R(double value) => new(value);

    /// <summary>Happiness after riding <paramref name="seconds"/> at a constant intensity.</summary>
    private static double HappinessAfter(double start, double preferred, double intensity, double seconds)
    {
        var happiness = R(start);
        for (var tick = 0; tick < seconds * TicksPerSecond; tick++)
        {
            happiness = RiderExperienceModel.HappinessAfter(happiness, R(preferred), intensity, Dt);
        }

        return happiness.Value;
    }

    /// <summary>Nausea after riding <paramref name="seconds"/> at a constant intensity.</summary>
    private static double NauseaAfter(double start, double preferred, double intensity, double seconds)
    {
        var nausea = R(start);
        for (var tick = 0; tick < seconds * TicksPerSecond; tick++)
        {
            nausea = RiderExperienceModel.NauseaAfter(nausea, R(preferred), intensity, Dt);
        }

        return nausea.Value;
    }

    // --- Rating ---

    [Theory]
    [InlineData(-1d)]
    [InlineData(101d)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Rating_OutsideTheScale_Throws(double value)
    {
        Assert.Throws<DomainValidationException>(() => new Rating(value));
    }

    [Theory]
    [InlineData(99d, 5d, 100d)]
    [InlineData(3d, -5d, 0d)]
    [InlineData(40d, 2.5d, 42.5d)]
    public void Rating_Add_SaturatesAtTheBounds(double start, double points, double expected)
    {
        Assert.Equal(expected, R(start).Add(points).Value);
    }

    [Fact]
    public void Rating_Saturated_RejectsNaN()
    {
        Assert.Throws<DomainValidationException>(() => Rating.Saturated(double.NaN));
    }

    [Theory]
    [InlineData(double.PositiveInfinity, 100d)]
    [InlineData(double.NegativeInfinity, 0d)]
    public void Rating_Saturated_ClampsInfinities(double value, double expected)
    {
        Assert.Equal(expected, Rating.Saturated(value).Value);
    }

    // --- Experienced intensity (spec: "Experienced intensity is the gondola's felt G-force relative to the maximum") ---

    [Fact]
    public void FeltG_IsTheHorizontalMagnitude()
    {
        Assert.Equal(5d, RiderExperienceModel.FeltG(lateralG: 3d, forwardG: -4d), precision: 12);
    }

    [Fact]
    public void ExperiencedIntensity_AtHalfTheMaximumG_IsFifty()
    {
        Assert.Equal(50d, RiderExperienceModel.ExperiencedIntensity(2.25d), precision: 12);
    }

    [Theory]
    [InlineData(4.5d)]
    [InlineData(4.6d)]
    [InlineData(20d)]
    [InlineData(double.PositiveInfinity)]
    public void ExperiencedIntensity_AtOrBeyondTheMaximumG_IsCappedAtOneHundred(double feltG)
    {
        Assert.Equal(100d, RiderExperienceModel.ExperiencedIntensity(feltG));
    }

    [Fact]
    public void ExperiencedIntensity_AtRest_IsZero()
    {
        Assert.Equal(0d, RiderExperienceModel.ExperiencedIntensity(RiderExperienceModel.FeltG(0d, 0d)));
    }

    [Fact]
    public void ExperiencedIntensity_OfANonFiniteReading_IsZero()
    {
        Assert.Equal(0d, RiderExperienceModel.ExperiencedIntensity(double.NaN));
    }

    [Theory]
    [InlineData(4.5d, true)]
    [InlineData(6d, true)]
    [InlineData(4.4999d, false)]
    [InlineData(0d, false)]
    public void IsAtMaxG_IsInclusiveOfTheLimit(double feltG, bool expected)
    {
        Assert.Equal(expected, RiderExperienceModel.IsAtMaxG(feltG));
    }

    // --- Happiness (spec: "Matching intensity makes passengers happier") ---

    [Fact]
    public void Happiness_PreferringFifty_PeaksNearFiftyPercent()
    {
        var atMatch = HappinessAfter(start: 60, preferred: 50, intensity: 50, seconds: 10) - 60;
        var atEighty = HappinessAfter(start: 60, preferred: 50, intensity: 80, seconds: 10) - 60;

        Assert.True(atMatch >= 5d, $"gained {atMatch}");
        Assert.True(atMatch > atEighty);
    }

    [Fact]
    public void Happiness_PreferringOneHundred_PeaksAtMaxG()
    {
        var atMax = HappinessAfter(start: 60, preferred: 100, intensity: 100, seconds: 10) - 60;
        var atSixty = HappinessAfter(start: 60, preferred: 100, intensity: 60, seconds: 10) - 60;

        Assert.True(atMax >= 5d, $"gained {atMax}");
        Assert.True(atMax > atSixty);
    }

    [Fact]
    public void Happiness_AtAPerfectMatch_GainsThePeakRate()
    {
        // docs/06 §6.3: R_h = 1 pt/s, so 10 s at a perfect match adds 10 points.
        Assert.Equal(70d, HappinessAfter(start: 60, preferred: 75, intensity: 75, seconds: 10), precision: 9);
    }

    [Fact]
    public void Happiness_AtAThirtyPointMismatch_GainsANegligibleAmount()
    {
        // docs/06 §6.3: exp(−4.5) ≈ 0.0111 pt/s.
        var gainPerSecond = HappinessAfter(start: 60, preferred: 50, intensity: 80, seconds: 1) - 60;

        Assert.Equal(Math.Exp(-4.5d), gainPerSecond, precision: 9);
        Assert.True(gainPerSecond < 0.012d);
    }

    [Fact]
    public void Happiness_FallsOffSymmetricallyAroundThePreference()
    {
        var below = HappinessAfter(start: 50, preferred: 70, intensity: 60, seconds: 1);
        var above = HappinessAfter(start: 50, preferred: 70, intensity: 80, seconds: 1);

        Assert.Equal(below, above, precision: 12);
    }

    [Fact]
    public void Happiness_SaturatesAtOneHundred()
    {
        var happiness = R(99);
        for (var tick = 0; tick < 60 * TicksPerSecond; tick++)
        {
            happiness = RiderExperienceModel.HappinessAfter(happiness, R(70), 70, Dt);
            Assert.True(happiness.Value <= 100d);
        }

        Assert.Equal(100d, happiness.Value);
    }

    // --- Nausea (spec: "Far too intense a ride makes passengers nauseous exponentially") ---

    [Fact]
    public void Nausea_FromExcessIntensity_Starts()
    {
        Assert.True(NauseaAfter(start: 0, preferred: 50, intensity: 85, seconds: 5) > 0d);
    }

    [Fact]
    public void Nausea_Growth_Accelerates()
    {
        var atFive = NauseaAfter(start: 0, preferred: 50, intensity: 90, seconds: 5);
        var atTen = NauseaAfter(start: 0, preferred: 50, intensity: 90, seconds: 10);

        Assert.True(atTen - atFive > atFive - 0d);
    }

    [Fact]
    public void Nausea_FromATwentyNinePointExcess_DoesNotGrow()
    {
        Assert.Equal(0d, NauseaAfter(start: 0, preferred: 50, intensity: 79, seconds: 60));
    }

    [Fact]
    public void Nausea_FromExactlyTheThreshold_Grows()
    {
        Assert.True(NauseaAfter(start: 0, preferred: 50, intensity: 80, seconds: 1) > 0d);
    }

    [Theory]
    [InlineData(10, 11.6056)]
    [InlineData(20, 63.6185)]
    public void Nausea_MatchesTheWorkedNumbersOfTheDoc(int seconds, double expected)
    {
        // docs/06 §6.4: N(t) = (r₀/k)(e^(k·t) − 1) — ≈ 12 after 10 s, ≈ 63 after 20 s.
        Assert.Equal(expected, NauseaAfter(start: 0, preferred: 50, intensity: 100, seconds: seconds), precision: 3);
    }

    [Fact]
    public void Nausea_Step_IsIndependentOfTheStepSize()
    {
        var oneStep = RiderExperienceModel.NauseaAfter(R(10), R(50), 100, dtSeconds: 5d).Value;
        var manySteps = NauseaAfter(start: 10, preferred: 50, intensity: 100, seconds: 5);

        Assert.Equal(oneStep, manySteps, precision: 9);
    }

    [Fact]
    public void Nausea_SaturatesAtOneHundred()
    {
        Assert.Equal(100d, NauseaAfter(start: 0, preferred: 50, intensity: 100, seconds: 60));
    }

    [Fact]
    public void Nausea_AfterAMaxGEpisode_GainsTwentyFive()
    {
        Assert.Equal(35d, RiderExperienceModel.NauseaAfterMaxGEpisode(R(10)).Value);
    }

    [Fact]
    public void Nausea_AfterAMaxGEpisode_IsCapped()
    {
        Assert.Equal(100d, RiderExperienceModel.NauseaAfterMaxGEpisode(R(90)).Value);
    }
}
