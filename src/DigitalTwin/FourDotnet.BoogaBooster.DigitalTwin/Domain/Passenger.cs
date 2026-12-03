using FourDotnet.BoogaBooster.Core;

namespace FourDotnet.BoogaBooster.DigitalTwin.Domain;

/// <summary>
/// A single rider the twin accepts as a load. A passenger has a body weight and a
/// mood — happiness, a preferred ride intensity and nausea (<c>docs/06</c>). Where
/// they sit and whether their restraint is secured is owned by the
/// <see cref="Seat"/> they board. Weight and preferred intensity never change;
/// happiness and nausea change only through <see cref="ExperienceIntensity"/> and
/// <see cref="SufferOverGShock"/>, each clamped to [0, 100].
/// </summary>
public sealed class Passenger : DomainModel
{
    public Passenger(PassengerProfile profile)
        : base(isNew: true)
    {
        ArgumentNullException.ThrowIfNull(profile);

        Weight = profile.Weight;
        PreferredRideIntensity = profile.PreferredRideIntensity;
        Happiness = profile.Happiness;
        Nausea = profile.Nausea;
    }

    /// <summary>The passenger's body weight.</summary>
    public PassengerWeight Weight { get; }

    /// <summary>The ride intensity the passenger likes best, within [0, 100]. Never changes.</summary>
    public int PreferredRideIntensity { get; }

    /// <summary>How happy the passenger is, within [0, 100].</summary>
    public double Happiness { get; private set; }

    /// <summary>How nauseous the passenger is, within [0, 100].</summary>
    public double Nausea { get; private set; }

    /// <summary>Creates a neutral-mood passenger of the given weight in kilograms.</summary>
    public static Passenger OfWeight(double kilograms) =>
        new(PassengerProfile.Neutral(new PassengerWeight(kilograms)));

    /// <summary>
    /// Lets the passenger ride for <paramref name="dt"/> seconds in a gondola of the
    /// given <paramref name="intensity"/> (docs/06 §6.4–6.5). With
    /// <c>Δ = intensity − preferred</c>, happiness gains up to
    /// <see cref="RideParameters.HappinessGainRate"/> per second, falling linearly to
    /// zero at <c>|Δ| = </c><see cref="RideParameters.HappinessBand"/>; a mismatch never
    /// lowers it. When <c>Δ ≥ </c><see cref="RideParameters.NauseaGap"/> nausea grows
    /// exponentially (the exact solution over the step, so it does not depend on
    /// <paramref name="dt"/>); otherwise it holds.
    /// </summary>
    /// <exception cref="DomainValidationException">
    /// <paramref name="intensity"/> or <paramref name="dt"/> is not finite, or <paramref name="dt"/> is negative.
    /// </exception>
    public void ExperienceIntensity(double intensity, double dt)
    {
        if (!double.IsFinite(intensity) || !double.IsFinite(dt) || dt < 0d)
        {
            throw new DomainValidationException("Ride intensity and the time step must be finite, and the step must not be negative.");
        }

        var gap = intensity - PreferredRideIntensity;
        var happiness = Happiness;
        var nausea = Nausea;

        var match = Math.Max(0d, 1d - (Math.Abs(gap) / RideParameters.HappinessBand));
        if (match > 0d)
        {
            happiness = ClampScore(happiness + (RideParameters.HappinessGainRate * match * dt));
        }

        if (gap >= RideParameters.NauseaGap)
        {
            var grown = ((nausea + RideParameters.NauseaOffset) * Math.Exp(RideParameters.NauseaGrowthRate * dt))
                - RideParameters.NauseaOffset;
            nausea = ClampScore(grown);
        }

        if (happiness == Happiness && nausea == Nausea)
        {
            return;
        }

        Happiness = happiness;
        Nausea = nausea;
        MarkChanged();
    }

    /// <summary>Adds the over-G shock (docs/06 §6.6) to the passenger's nausea.</summary>
    public void SufferOverGShock()
    {
        var nausea = ClampScore(Nausea + RideParameters.OverGShock);
        if (nausea == Nausea)
        {
            return;
        }

        Nausea = nausea;
        MarkChanged();
    }

    private static double ClampScore(double score) =>
        Math.Clamp(score, RideParameters.MinMoodScore, RideParameters.MaxMoodScore);
}
