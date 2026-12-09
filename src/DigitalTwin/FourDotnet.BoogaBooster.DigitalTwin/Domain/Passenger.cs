using FourDotnet.BoogaBooster.Core;

namespace FourDotnet.BoogaBooster.DigitalTwin.Domain;

/// <summary>
/// A single rider the twin accepts as a load. A passenger is a validated body weight
/// plus their mood — happiness, preferred ride intensity and nausea — which the ride
/// evolves every physics tick (<c>docs/06-rider-experience.md</c>). Where they sit and
/// whether their restraint is secured is owned by the <see cref="Seat"/> they board.
/// </summary>
public sealed class Passenger : DomainModel
{
    /// <summary>The happiness of a passenger boarded without a known mood.</summary>
    public const double NeutralHappiness = 75d;

    /// <summary>The preferred intensity of a passenger boarded without a known mood.</summary>
    public const double NeutralPreferredIntensity = 75d;

    /// <summary>Creates a passenger of the given weight with a neutral mood (happiness 75, preference 75, nausea 0).</summary>
    public Passenger(PassengerWeight weight)
        : this(weight, new Rating(NeutralHappiness), new Rating(NeutralPreferredIntensity), new Rating(0d))
    {
    }

    /// <summary>Creates a passenger of the given weight who boards with the given mood.</summary>
    public Passenger(PassengerWeight weight, Rating happiness, Rating preferredIntensity, Rating nausea)
        : base(isNew: true)
    {
        ArgumentNullException.ThrowIfNull(weight);
        Weight = weight;
        Happiness = happiness;
        PreferredIntensity = preferredIntensity;
        Nausea = nausea;
    }

    /// <summary>The passenger's body weight.</summary>
    public PassengerWeight Weight { get; }

    /// <summary>How happy the passenger is; rises while the ride delivers the intensity they enjoy.</summary>
    public Rating Happiness { get; private set; }

    /// <summary>
    /// The intensity (a percentage of the maximum allowed G-force) the passenger enjoys
    /// most. A personal preference set before boarding; it never changes on the ride.
    /// </summary>
    public Rating PreferredIntensity { get; }

    /// <summary>How nauseous the passenger is; rises while the ride is far too intense or holds max G.</summary>
    public Rating Nausea { get; private set; }

    /// <summary>Creates a passenger of the given weight in kilograms, with a neutral mood.</summary>
    public static Passenger OfWeight(double kilograms) => new(new PassengerWeight(kilograms));

    /// <summary>
    /// Lets the passenger experience <paramref name="intensity"/> for one step of
    /// <paramref name="dtSeconds"/>: happiness rises with how well it matches their
    /// preference, and nausea grows while it is far too intense
    /// (<see cref="RiderExperienceModel"/>).
    /// </summary>
    /// <exception cref="DomainValidationException">
    /// <paramref name="intensity"/> is not within <c>[0, 100]</c>, or
    /// <paramref name="dtSeconds"/> is not a positive number of seconds.
    /// </exception>
    public void ExperienceIntensity(double intensity, double dtSeconds)
    {
        if (!(intensity is >= Rating.Min and <= Rating.Max))
        {
            throw new DomainValidationException($"An experienced intensity must be between {Rating.Min} and {Rating.Max}.");
        }

        if (!(dtSeconds > 0d) || double.IsPositiveInfinity(dtSeconds))
        {
            throw new DomainValidationException("The experience step must be a positive number of seconds.");
        }

        var happiness = RiderExperienceModel.HappinessAfter(Happiness, PreferredIntensity, intensity, dtSeconds);
        var nausea = RiderExperienceModel.NauseaAfter(Nausea, PreferredIntensity, intensity, dtSeconds);

        // A step that moves neither rating (saturated, or nothing to gain) is a no-op:
        // Touched, not Modified.
        var changed = happiness != Happiness || nausea != Nausea;
        Happiness = happiness;
        Nausea = nausea;
        MarkChanged(changed);
    }

    /// <summary>
    /// Applies the penalty for sitting through one sustained max-G episode: plus
    /// <see cref="RideParameters.MaxGNauseaPenalty"/> nausea, capped at 100.
    /// </summary>
    public void SufferMaxGEpisode()
    {
        var nausea = RiderExperienceModel.NauseaAfterMaxGEpisode(Nausea);
        var changed = nausea != Nausea;
        Nausea = nausea;
        MarkChanged(changed);
    }
}
