using FourDotnet.BoogaBooster.DigitalTwin.Abstractions;
using FourDotnet.BoogaBooster.DigitalTwin.Domain;
using Xunit;

namespace FourDotnet.BoogaBooster.DigitalTwin.Tests;

/// <summary>
/// Covers the rider experience a <see cref="Gondola"/> drives in its physics step
/// (rider-experience spec; <c>docs/06-rider-experience.md</c> §6.2, §6.5, §6.6). The
/// felt G-force is set directly through the hub speed: with the mill still and the
/// gondola braked, the riders feel only the hub's centripetal field,
/// <c>ω_hub² · L_hub</c>.
/// </summary>
public class GondolaRiderExperienceTests
{
    private static readonly double Dt = TestHelpers.Dt.TotalSeconds;

    /// <summary>The hub speed at which the riders feel exactly <paramref name="g"/> (rad/s).</summary>
    private static double HubOmegaFor(double g) => Math.Sqrt(g * RideParameters.Gravity / RideParameters.HubArmLength);

    /// <summary>Comfortably above the maximum allowed G-force (≈ 7.3 g).</summary>
    private const double HubOmegaAboveMaxG = 6d;

    /// <summary>Well below the maximum allowed G-force (≈ 0.2 g).</summary>
    private const double HubOmegaBelowMaxG = 1d;

    /// <summary>
    /// A braked gondola with two riders who prefer the full intensity, so the
    /// mismatch-nausea rule never fires and any nausea comes from max-G episodes only.
    /// </summary>
    private static (Gondola Gondola, Passenger Left, Passenger Right) Loaded(double nausea = 0d, double preferred = 100d)
    {
        var gondola = new Gondola(0, 0);
        var left = Rider(preferred, nausea);
        var right = Rider(preferred, nausea);
        gondola.Board(SeatPosition.Left, left, TimeSpan.Zero);
        gondola.Board(SeatPosition.Right, right, TimeSpan.Zero);
        return (gondola, left, right);
    }

    private static Passenger Rider(double preferred, double nausea, double happiness = 60d) =>
        new(new PassengerWeight(75), new Rating(happiness), new Rating(preferred), new Rating(nausea));

    private static void Ride(Gondola gondola, double hubOmega, double seconds)
    {
        var ticks = (int)Math.Round(seconds / Dt);
        for (var tick = 0; tick < ticks; tick++)
        {
            gondola.AdvancePhysics(millAngle: 0d, millOmega: 0d, hubAngle: 0d, hubOmega, Dt);
        }
    }

    // --- Experienced intensity ---

    [Fact]
    public void AtHalfTheMaximumG_RidersExperienceFiftyPercent()
    {
        var (gondola, _, _) = Loaded();

        Ride(gondola, HubOmegaFor(RideParameters.MaxGForce / 2d), seconds: Dt);

        Assert.Equal(50d, gondola.ExperiencedIntensity, precision: 9);
    }

    [Fact]
    public void BeyondTheMaximumG_IntensityIsCappedAtOneHundred()
    {
        var (gondola, _, _) = Loaded();

        Ride(gondola, HubOmegaAboveMaxG, seconds: Dt);

        Assert.Equal(100d, gondola.ExperiencedIntensity);
    }

    [Fact]
    public void AStationaryRide_HasZeroIntensityForEveryGondola()
    {
        var mill = new GreatMill();
        foreach (var hub in mill.Hubs)
        {
            TestHelpers.FillHub(hub, 75d);
        }

        TestHelpers.StepMill(mill, steps: 120);

        Assert.All(
            mill.Hubs.SelectMany(hub => hub.Gondolas),
            gondola => Assert.Equal(0d, gondola.ExperiencedIntensity));
    }

    [Fact]
    public void BothRiders_ExperienceTheGondolasIntensity()
    {
        var gondola = new Gondola(0, 0);
        var left = Rider(preferred: 50, nausea: 0);
        var right = Rider(preferred: 50, nausea: 0);
        gondola.Board(SeatPosition.Left, left, TimeSpan.Zero);
        gondola.Board(SeatPosition.Right, right, TimeSpan.Zero);

        Ride(gondola, HubOmegaFor(RideParameters.MaxGForce / 2d), seconds: 10);

        Assert.Equal(70d, left.Happiness.Value, precision: 3);
        Assert.Equal(left.Happiness, right.Happiness);
    }

    [Fact]
    public void AnEmptyGondola_StepsWithoutRiders()
    {
        var gondola = new Gondola(0, 0);

        Ride(gondola, HubOmegaAboveMaxG, seconds: 3);

        Assert.Equal(100d, gondola.ExperiencedIntensity);
    }

    // --- Max-G episodes ---

    [Fact]
    public void OneSustainedEpisode_AddsTwentyFiveOnce()
    {
        var (gondola, left, right) = Loaded();

        Ride(gondola, HubOmegaAboveMaxG, seconds: 3);

        Assert.Equal(25d, left.Nausea.Value);
        Assert.Equal(25d, right.Nausea.Value);
    }

    [Fact]
    public void ABriefTouch_DoesNotCount()
    {
        var (gondola, left, right) = Loaded();

        Ride(gondola, HubOmegaAboveMaxG, seconds: 0.5);
        Ride(gondola, HubOmegaBelowMaxG, seconds: 2);

        Assert.Equal(0d, left.Nausea.Value);
        Assert.Equal(0d, right.Nausea.Value);
    }

    [Fact]
    public void JustUnderTheSustainDuration_DoesNotCount()
    {
        var (gondola, left, _) = Loaded();

        Ride(gondola, HubOmegaAboveMaxG, seconds: 1d - Dt);
        Ride(gondola, HubOmegaBelowMaxG, seconds: 1);

        Assert.Equal(0d, left.Nausea.Value);
    }

    [Fact]
    public void TwoSeparateEpisodes_AddTwentyFiveEach()
    {
        var (gondola, left, right) = Loaded();

        Ride(gondola, HubOmegaAboveMaxG, seconds: 1.5);
        Ride(gondola, HubOmegaBelowMaxG, seconds: 0.5);
        Ride(gondola, HubOmegaAboveMaxG, seconds: 1.5);

        Assert.Equal(50d, left.Nausea.Value);
        Assert.Equal(50d, right.Nausea.Value);
    }

    [Fact]
    public void AnEpisode_CapsNauseaAtOneHundred()
    {
        var (gondola, left, right) = Loaded(nausea: 90d);

        Ride(gondola, HubOmegaAboveMaxG, seconds: 1.5);

        Assert.Equal(100d, left.Nausea.Value);
        Assert.Equal(100d, right.Nausea.Value);
    }

    [Fact]
    public void ResetRiderExperience_ClearsTheIntensityAndEndsTheEpisode()
    {
        var (gondola, left, _) = Loaded();
        Ride(gondola, HubOmegaAboveMaxG, seconds: 0.6);

        gondola.ResetRiderExperience();

        Assert.Equal(0d, gondola.ExperiencedIntensity);

        // Without the reset the two 0.6 s stretches would join into one 1.2 s episode.
        Ride(gondola, HubOmegaAboveMaxG, seconds: 0.6);
        Assert.Equal(0d, left.Nausea.Value);
    }

    [Fact]
    public void AMildPreference_SuffersBothTheEpisodeAndTheMismatch()
    {
        // docs/06 §6.5: a guest preferring 60 % at max G is also past the 30-point
        // excess, so the two nausea rules stack.
        var (gondola, left, _) = Loaded(preferred: 60d);

        Ride(gondola, HubOmegaAboveMaxG, seconds: 3);

        Assert.True(left.Nausea.Value > 25d);
    }
}
