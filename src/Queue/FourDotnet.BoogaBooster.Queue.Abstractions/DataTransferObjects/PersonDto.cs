namespace FourDotnet.BoogaBooster.Queue.Abstractions.DataTransferObjects;

/// <summary>
/// A single person waiting in a ride's queue: their unique number, name, weight in
/// kilograms and current mood.
/// </summary>
/// <remarks>
/// Shared by several of the module's features and by
/// <see cref="IRideQueueService"/>, so it sits directly under
/// <c>DataTransferObjects</c> rather than inside one feature's namespace.
/// </remarks>
/// <param name="Number">A process-unique number identifying the person.</param>
/// <param name="Name">The person's full name.</param>
/// <param name="WeightInKilograms">The person's weight in whole kilograms.</param>
/// <param name="Happiness">
/// The person's happiness (0–100) as it stands at the moment the DTO was produced,
/// including any decay from waiting in the queue.
/// </param>
/// <param name="PreferredRideIntensity">
/// The ride intensity (0–100, a percentage of the ride's maximum allowed G-force) the
/// person enjoys most. Fixed for the visit.
/// </param>
/// <param name="Nausea">How nauseous the person is (0–100).</param>
public sealed record PersonDto(
    long Number,
    string Name,
    int WeightInKilograms,
    double Happiness,
    double PreferredRideIntensity,
    double Nausea);
