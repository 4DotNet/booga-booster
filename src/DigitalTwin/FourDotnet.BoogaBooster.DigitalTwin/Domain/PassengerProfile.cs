using FourDotnet.BoogaBooster.Core;

namespace FourDotnet.BoogaBooster.DigitalTwin.Domain;

/// <summary>
/// Everything the ride needs to know about a passenger when they board: their body
/// weight and their mood — happiness, preferred ride intensity and nausea — each
/// score within [0, 100] (ADR-0003: a change to several values goes through one
/// validated value object). See <c>docs/06-rider-experience.md</c>.
/// </summary>
public sealed record PassengerProfile
{
    public PassengerProfile(PassengerWeight weight, double happiness, int preferredRideIntensity, double nausea)
    {
        ArgumentNullException.ThrowIfNull(weight);
        EnsureScore(happiness, "Happiness");
        EnsureScore(preferredRideIntensity, "Preferred ride intensity");
        EnsureScore(nausea, "Nausea");

        Weight = weight;
        Happiness = happiness;
        PreferredRideIntensity = preferredRideIntensity;
        Nausea = nausea;
    }

    /// <summary>The passenger's body weight.</summary>
    public PassengerWeight Weight { get; }

    /// <summary>How happy the passenger is when boarding, within [0, 100].</summary>
    public double Happiness { get; }

    /// <summary>The ride intensity the passenger likes best, within [0, 100].</summary>
    public int PreferredRideIntensity { get; }

    /// <summary>How nauseous the passenger is when boarding, within [0, 100].</summary>
    public double Nausea { get; }

    /// <summary>
    /// The profile of a passenger boarded straight into a seat by weight alone, with
    /// the neutral mood defined in <c>docs/06</c> §6.1.
    /// </summary>
    public static PassengerProfile Neutral(PassengerWeight weight) => new(
        weight,
        RideParameters.NeutralHappiness,
        RideParameters.NeutralPreferredIntensity,
        RideParameters.NeutralNausea);

    private static void EnsureScore(double score, string label)
    {
        if (double.IsNaN(score) || score < RideParameters.MinMoodScore || score > RideParameters.MaxMoodScore)
        {
            throw new DomainValidationException(
                $"{label} must be between {RideParameters.MinMoodScore} and {RideParameters.MaxMoodScore}.");
        }
    }
}
