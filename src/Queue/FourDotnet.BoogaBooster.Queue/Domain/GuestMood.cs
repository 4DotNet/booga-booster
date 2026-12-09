namespace FourDotnet.BoogaBooster.Queue.Domain;

/// <summary>
/// A guest's mood as they join the queue (ADR-0003): their happiness, the ride
/// intensity they prefer, and their nausea. The three values are set together, so
/// they travel as one value object; each is a validated <see cref="Rating"/>, which
/// makes an out-of-range mood impossible to construct.
/// </summary>
/// <param name="Happiness">How happy the guest is (0 very sad, 100 extremely happy).</param>
/// <param name="PreferredIntensity">
/// The ride intensity the guest enjoys most, as a percentage of the ride's maximum
/// allowed G-force. Fixed for the visit.
/// </param>
/// <param name="Nausea">How nauseous the guest is (0 not at all, 100 extremely).</param>
public readonly record struct GuestMood(Rating Happiness, Rating PreferredIntensity, Rating Nausea)
{
    /// <summary>
    /// Creates a mood from raw ratings.
    /// </summary>
    /// <exception cref="FourDotnet.BoogaBooster.Core.DomainValidationException">
    /// Any of the values lies outside <c>[0, 100]</c>.
    /// </exception>
    public static GuestMood Of(double happiness, double preferredIntensity, double nausea) =>
        new(new Rating(happiness), new Rating(preferredIntensity), new Rating(nausea));
}
