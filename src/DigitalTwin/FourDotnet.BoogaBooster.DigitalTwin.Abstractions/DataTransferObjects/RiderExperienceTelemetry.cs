namespace FourDotnet.BoogaBooster.DigitalTwin.Abstractions.DataTransferObjects;

/// <summary>
/// How the passengers on board are experiencing the ride, aggregated across every
/// occupied seat. Part of each <see cref="RideTelemetry"/> snapshot; per-seat moods are
/// deliberately not streamed, to keep the 30 Hz payload small.
/// </summary>
/// <remarks>
/// Shared by the GetRideTelemetry feature and the live telemetry stream, so it sits
/// directly under <c>DataTransferObjects</c> rather than inside one feature's namespace.
/// </remarks>
/// <param name="RiderCount">How many passengers are on board.</param>
/// <param name="AverageHappiness">
/// The riders' average happiness (0–100), or <c>null</c> when nobody is on board.
/// </param>
/// <param name="AveragePreferredIntensity">
/// The riders' average preferred intensity (0–100, a percentage of the maximum allowed
/// G-force), or <c>null</c> when nobody is on board.
/// </param>
/// <param name="AverageNausea">
/// The riders' average nausea (0–100), or <c>null</c> when nobody is on board.
/// </param>
public sealed record RiderExperienceTelemetry(
    int RiderCount,
    double? AverageHappiness,
    double? AveragePreferredIntensity,
    double? AverageNausea);
