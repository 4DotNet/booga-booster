using FourDotnet.BoogaBooster.Core;

namespace FourDotnet.BoogaBooster.Queue.Domain;

/// <summary>
/// A single person waiting for a ride (ADR-0003). Identity is the unique
/// <see cref="Number"/>; a person also carries a <see cref="Name"/> and a
/// <see cref="WeightInKilograms"/> that the booster's downstream weight
/// calculations depend on. All values are validated on construction and never
/// change afterwards. Instances are produced by
/// <see cref="Filling.PersonGenerator"/>, which supplies the unique number, a
/// generated name and a realistically distributed weight.
/// </summary>
public sealed class Person : DomainModel
{
    /// <summary>The lightest weight a person may have, in whole kilograms.</summary>
    public const int MinWeightInKilograms = 30;

    /// <summary>The heaviest weight a person may have, in whole kilograms.</summary>
    public const int MaxWeightInKilograms = 150;

    /// <summary>The lowest value of any mood score (docs/06 §6).</summary>
    public const int MinScore = 0;

    /// <summary>The highest value of any mood score (docs/06 §6).</summary>
    public const int MaxScore = 100;

    /// <summary>The lowest happiness a person may arrive with (docs/06 §6.1).</summary>
    public const int ArrivalHappinessMin = 65;

    /// <summary>The highest happiness a person may arrive with (docs/06 §6.1).</summary>
    public const int ArrivalHappinessMax = 85;

    /// <summary>The lowest preferred ride intensity a person may arrive with (docs/06 §6.1).</summary>
    public const int PreferredIntensityMin = 50;

    /// <summary>The highest preferred ride intensity a person may arrive with (docs/06 §6.1).</summary>
    public const int PreferredIntensityMax = 100;

    /// <summary>How long a guest waits before their happiness starts to fall (docs/06 §6.2, <c>P</c>).</summary>
    public static readonly TimeSpan QueuePatience = TimeSpan.FromMinutes(5);

    /// <summary>The time over which the excess loss doubles (docs/06 §6.2, <c>T</c>).</summary>
    public static readonly TimeSpan QueueLossDoublingTime = TimeSpan.FromMinutes(5);

    /// <summary>The happiness lost, in points, when the doubling is first reached (docs/06 §6.2, <c>A</c>).</summary>
    public const double QueueLossScale = 5.0;

    /// <summary>
    /// The base of the loss curve: the loss doubles every <see cref="QueueLossDoublingTime"/>.
    /// </summary>
    private const double LossGrowthBase = 2.0;

    public Person(
        long number,
        string name,
        int weightInKilograms,
        int arrivalHappiness,
        int preferredRideIntensity,
        int nausea)
        : base(isNew: true)
    {
        if (number < 1)
        {
            throw new DomainValidationException("Person number must be a positive value.");
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainValidationException("Person name is required.");
        }

        if (weightInKilograms is < MinWeightInKilograms or > MaxWeightInKilograms)
        {
            throw new DomainValidationException(
                $"Person weight must be between {MinWeightInKilograms} and {MaxWeightInKilograms} kilograms.");
        }

        EnsureScore(arrivalHappiness, "Arrival happiness");
        EnsureScore(preferredRideIntensity, "Preferred ride intensity");
        EnsureScore(nausea, "Nausea");

        Number = number;
        Name = name;
        WeightInKilograms = weightInKilograms;
        ArrivalHappiness = arrivalHappiness;
        PreferredRideIntensity = preferredRideIntensity;
        Nausea = nausea;
    }

    /// <summary>A process-unique, ever-increasing number identifying this person.</summary>
    public long Number { get; private set; }

    /// <summary>The person's full name.</summary>
    public string Name { get; private set; }

    /// <summary>The person's weight in whole kilograms, within [30, 150].</summary>
    public int WeightInKilograms { get; private set; }

    /// <summary>
    /// The happiness the person arrived with, within [0, 100]. It never changes: the
    /// current happiness is derived from it and the wait, so a persistent queue must
    /// store this value and the time the group joined, not a reduced happiness.
    /// </summary>
    public int ArrivalHappiness { get; private set; }

    /// <summary>The ride intensity the person likes best, within [0, 100].</summary>
    public int PreferredRideIntensity { get; private set; }

    /// <summary>How nauseous the person is, within [0, 100]. Waiting does not change it.</summary>
    public int Nausea { get; private set; }

    /// <summary>
    /// The person's happiness after <paramref name="wait"/> in the queue (docs/06 §6.2):
    /// unchanged for the first <see cref="QueuePatience"/>, then falling at an
    /// accelerating rate, never below <see cref="MinScore"/>. A pure function of the
    /// arrival happiness and the wait; it does not mutate the person.
    /// </summary>
    public double HappinessAfterWaiting(TimeSpan wait)
    {
        if (wait <= QueuePatience)
        {
            return ArrivalHappiness;
        }

        var doublings = (wait - QueuePatience) / QueueLossDoublingTime;
        var loss = QueueLossScale * (Math.Pow(LossGrowthBase, doublings) - 1.0);

        return Math.Max(MinScore, ArrivalHappiness - loss);
    }

    private static void EnsureScore(int score, string label)
    {
        if (score is < MinScore or > MaxScore)
        {
            throw new DomainValidationException($"{label} must be between {MinScore} and {MaxScore}.");
        }
    }
}
