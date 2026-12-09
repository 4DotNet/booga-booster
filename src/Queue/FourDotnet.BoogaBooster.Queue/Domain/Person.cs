using FourDotnet.BoogaBooster.Core;

namespace FourDotnet.BoogaBooster.Queue.Domain;

/// <summary>
/// A single person waiting for a ride (ADR-0003). Identity is the unique
/// <see cref="Number"/>; a person also carries a <see cref="Name"/> and a
/// <see cref="WeightInKilograms"/> that the booster's downstream weight
/// calculations depend on, and the <see cref="Mood"/> they joined the queue with.
/// All values are validated on construction and never change afterwards: waiting
/// erodes happiness, but that is evaluated on read, so the stored mood stays the
/// guest's mood on arrival. Instances are produced by
/// <see cref="Filling.PersonGenerator"/>, which supplies the unique number, a
/// generated name, a realistically distributed weight and the initial mood.
/// </summary>
public sealed class Person : DomainModel
{
    /// <summary>The lightest weight a person may have, in whole kilograms.</summary>
    public const int MinWeightInKilograms = 30;

    /// <summary>The heaviest weight a person may have, in whole kilograms.</summary>
    public const int MaxWeightInKilograms = 150;

    public Person(long number, string name, int weightInKilograms, GuestMood mood)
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

        Number = number;
        Name = name;
        WeightInKilograms = weightInKilograms;
        Mood = mood;
    }

    /// <summary>A process-unique, ever-increasing number identifying this person.</summary>
    public long Number { get; private set; }

    /// <summary>The person's full name.</summary>
    public string Name { get; private set; }

    /// <summary>The person's weight in whole kilograms, within [30, 150].</summary>
    public int WeightInKilograms { get; private set; }

    /// <summary>
    /// The guest's mood when they joined the queue. Each rating is range-validated by
    /// <see cref="Rating"/> on construction, so the mood can never be out of range.
    /// </summary>
    public GuestMood Mood { get; private set; }
}
