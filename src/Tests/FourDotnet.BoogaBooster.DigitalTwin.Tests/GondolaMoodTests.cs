using FourDotnet.BoogaBooster.DigitalTwin.Abstractions;
using FourDotnet.BoogaBooster.DigitalTwin.Domain;
using Xunit;

namespace FourDotnet.BoogaBooster.DigitalTwin.Tests;

/// <summary>Ride intensity and the over-G shock on a <see cref="Gondola"/> (docs/06 §6.3, §6.6).</summary>
public sealed class GondolaMoodTests
{
    private const double Step = 1d / 120d;
    private const double Tolerance = 1e-6;
    private const double OverG = 4.6d;
    private const double JustUnderDwellSeconds = 0.9d;
    private const double WellOverDwellSeconds = 3d;

    private static Gondola Loaded(out Passenger left, out Passenger right)
    {
        var gondola = new Gondola(0, 0);
        left = Passenger.OfWeight(80d);
        right = Passenger.OfWeight(70d);
        gondola.Board(SeatPosition.Left, left, TimeSpan.FromSeconds(10));
        gondola.Board(SeatPosition.Right, right, TimeSpan.FromSeconds(10));
        return gondola;
    }

    private static void Hold(Gondola gondola, double seconds, double forwardG)
    {
        gondola.SetGForcesForTest(forwardG, lateralG: 0d);
        var steps = (int)Math.Round(seconds / Step);
        for (var i = 0; i < steps; i++)
        {
            gondola.AdvanceMood(Step);
        }
    }

    [Fact]
    public void Intensity_AtRest_IsAboutTwentyTwo()
    {
        var gondola = new Gondola(0, 0);

        Assert.Equal(100d / RideParameters.MaxGForce, gondola.Intensity, Tolerance);
    }

    [Fact]
    public void Intensity_AtTwoPointTwoFiveG_IsFifty()
    {
        var gondola = new Gondola(0, 0);
        var forward = Math.Sqrt((2.25d * 2.25d) - 1d);
        gondola.SetGForcesForTest(forward, 0d);

        Assert.Equal(50d, gondola.Intensity, Tolerance);
    }

    [Fact]
    public void Intensity_CombinesForwardAndLateral()
    {
        var gondola = new Gondola(0, 0);
        var half = Math.Sqrt(((2.25d * 2.25d) - 1d) / 2d);
        gondola.SetGForcesForTest(half, half);

        Assert.Equal(50d, gondola.Intensity, Tolerance);
    }

    [Fact]
    public void Intensity_IsCappedAtOneHundred()
    {
        var gondola = new Gondola(0, 0);
        gondola.SetGForcesForTest(forwardG: 5d, lateralG: 0d);

        Assert.Equal(100d, gondola.Intensity);
    }

    [Fact]
    public void AdvanceMood_BothSeatsRideTheSameIntensity()
    {
        var gondola = Loaded(out var left, out var right);

        Hold(gondola, seconds: 1d, forwardG: 0d);

        Assert.Equal(left.Happiness, right.Happiness);
    }

    [Fact]
    public void OverG_HeldThreeSeconds_ChargesOneShockToEachRider()
    {
        var gondola = Loaded(out var left, out var right);

        Hold(gondola, WellOverDwellSeconds, OverG);

        Assert.Equal(RideParameters.OverGShock, left.Nausea, precision: 6);
        Assert.Equal(RideParameters.OverGShock, right.Nausea, precision: 6);
    }

    [Fact]
    public void OverG_BrieflyTouched_ChargesNothing()
    {
        var gondola = Loaded(out var left, out _);

        Hold(gondola, JustUnderDwellSeconds, OverG);

        Assert.Equal(0d, left.Nausea);
    }

    [Fact]
    public void OverG_TwoSeparateEpisodes_ChargeTwoShocks()
    {
        var gondola = Loaded(out var left, out _);

        Hold(gondola, WellOverDwellSeconds, OverG);
        Hold(gondola, seconds: 1d, forwardG: 0d);
        Hold(gondola, WellOverDwellSeconds, OverG);

        Assert.True(left.Nausea >= 2d * RideParameters.OverGShock - Tolerance);
    }

    [Fact]
    public void AdvancePhysics_UpdatesMoodEvenWithTheBrakeEngaged()
    {
        var gondola = new Gondola(0, 0);
        var left = new Passenger(new PassengerProfile(new PassengerWeight(80d), 50d, 22, 0d));
        gondola.Board(SeatPosition.Left, left, TimeSpan.FromSeconds(10));
        var before = left.Happiness;

        for (var i = 0; i < 1200; i++)
        {
            gondola.AdvancePhysics(0d, 0d, 0d, 0d, Step);
        }

        Assert.Equal(GondolaBrakeState.Engaged, gondola.Brake);
        Assert.NotEqual(before, left.Happiness);
    }
}
