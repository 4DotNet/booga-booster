namespace FourDotnet.BoogaBooster.Queue.Abstractions.DataTransferObjects;

/// <summary>
/// A single person waiting in a ride's queue: their unique number, name, weight in
/// kilograms and mood. <paramref name="Happiness"/> is the current happiness with the
/// wait in the queue already applied; <paramref name="PreferredRideIntensity"/> and
/// <paramref name="Nausea"/> are the person's scores. All three moods are within
/// [0, 100].
/// </summary>
/// <remarks>
/// Shared by several of the module's features and by
/// <see cref="IRideQueueService"/>, so it sits directly under
/// <c>DataTransferObjects</c> rather than inside one feature's namespace.
/// </remarks>
public sealed record PersonDto(
    long Number,
    string Name,
    int WeightInKilograms,
    double Happiness,
    int PreferredRideIntensity,
    double Nausea);
