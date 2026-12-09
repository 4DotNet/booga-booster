using FourDotnet.BoogaBooster.Core;

namespace FourDotnet.BoogaBooster.Queue.Domain;

/// <summary>
/// A guest mood rating on the closed scale <c>[0, 100]</c> (ADR-0003): 0 is the lowest
/// (very sad, no appetite for intensity, not nauseous) and 100 the highest. Validated
/// on construction so it can never hold an out-of-range or non-finite value.
/// </summary>
/// <remarks>
/// A <see langword="readonly"/> struct: a rating is a single <see cref="double"/>, so a
/// value type avoids a heap allocation per rating. Its <see langword="default"/> is 0,
/// which is itself a valid rating, so an uninitialised value can never be invalid.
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
}
