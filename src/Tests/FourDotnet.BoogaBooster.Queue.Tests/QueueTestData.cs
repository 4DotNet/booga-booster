using FourDotnet.BoogaBooster.Queue.Domain;
using FourDotnet.BoogaBooster.Queue.Filling;
using Microsoft.Extensions.Options;

namespace FourDotnet.BoogaBooster.Queue.Tests;

/// <summary>
/// Shared factories for the Queue tests: builds simple people and group arrivals
/// without pulling in randomness, and a seeded <see cref="PersonGenerator"/> for
/// tests that exercise real generation.
/// </summary>
internal static class QueueTestData
{
    /// <summary>A valid person with sensible defaults; override any field as needed.</summary>
    public static Person Person(
        long number = 1,
        string name = "Test Person",
        int weightInKilograms = 80,
        int arrivalHappiness = DefaultArrivalHappiness,
        int preferredRideIntensity = DefaultPreferredRideIntensity,
        int nausea = 0) =>
        new(number, name, weightInKilograms, arrivalHappiness, preferredRideIntensity, nausea);

    /// <summary>The enqueue time the tests stamp groups with.</summary>
    public static readonly DateTimeOffset QueuedAt = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    /// <summary>The happiness <see cref="Person"/> arrives with unless overridden.</summary>
    public const int DefaultArrivalHappiness = 75;

    /// <summary>The preferred ride intensity <see cref="Person"/> has unless overridden.</summary>
    public const int DefaultPreferredRideIntensity = 60;

    /// <summary>A group arrival of <paramref name="size"/> distinct, valid people.</summary>
    public static GroupArrival Group(int size) =>
        new(Guid.NewGuid(), Enumerable.Range(1, size).Select(n => Person(number: n)).ToArray());

    /// <summary>A deterministically seeded person generator.</summary>
    public static PersonGenerator Generator(int? seed = 123) =>
        new(Options.Create(new QueueModuleOptions { RandomSeed = seed }));
}
