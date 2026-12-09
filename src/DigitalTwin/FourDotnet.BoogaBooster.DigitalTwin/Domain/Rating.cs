using FourDotnet.BoogaBooster.Core;

namespace FourDotnet.BoogaBooster.DigitalTwin.Domain;

/// <summary>
/// A passenger mood rating on the closed scale <c>[0, 100]</c> (ADR-0003): 0 is the
/// lowest (very sad, no appetite for intensity, not nauseous) and 100 the highest.
/// Validated on construction; the ride evolves ratings through <see cref="Add"/>, which
/// saturates at the bounds instead of overflowing (<c>docs/06-rider-experience.md</c>).
/// </summary>
/// <remarks>
/// Deliberately the DigitalTwin's own type rather than a shared one (design D1): Core
/// must not hold module concepts, and the ride evolves ratings where the queue only
/// reads them. A <see langword="readonly"/> struct, because ratings are recomputed for
/// every passenger on every 1/120 s tick and a value type keeps that path free of
/// allocations. Its <see langword="default"/> is 0, itself a valid rating.
/// </remarks>
public readonly record struct Rating
{
    /// <summary>The lowest rating.</summary>
    public const double Min = 0d;

    /// <summary>The highest rating.</summary>
    public const double Max = 100d;

    /// <exception cref="DomainValidationException">
    /// <paramref name="value"/> is not a finite number within <c>[0, 100]</c>.
    /// </exception>
    public Rating(double value)
    {
        if (!double.IsFinite(value) || value is < Min or > Max)
        {
            throw new DomainValidationException($"A rating must be a number between {Min} and {Max}.");
        }

        Value = value;
    }

    /// <summary>The rating, within <c>[0, 100]</c>.</summary>
    public double Value { get; }

    /// <summary>
    /// Returns this rating moved by <paramref name="points"/>, saturated to
    /// <c>[0, 100]</c>: a rating can reach a bound but never pass it.
    /// </summary>
    /// <exception cref="DomainValidationException"><paramref name="points"/> is NaN.</exception>
    public Rating Add(double points) => Saturated(Value + points);

    /// <summary>
    /// A rating from <paramref name="value"/>, saturated to <c>[0, 100]</c>
    /// (infinities saturate to the matching bound).
    /// </summary>
    /// <exception cref="DomainValidationException"><paramref name="value"/> is NaN.</exception>
    public static Rating Saturated(double value)
    {
        if (double.IsNaN(value))
        {
            throw new DomainValidationException("A rating must be a number.");
        }

        return new Rating(Math.Clamp(value, Min, Max));
    }
}
