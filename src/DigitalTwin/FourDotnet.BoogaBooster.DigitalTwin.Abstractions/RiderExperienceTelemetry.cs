namespace FourDotnet.BoogaBooster.DigitalTwin.Abstractions;

/// <summary>
/// How the riders currently on the ride are feeling, averaged across everyone seated.
/// </summary>
/// <param name="RiderCount">How many passengers are seated (equals the ride's boarded passenger count).</param>
/// <param name="AverageHappiness">Mean happiness, 0–100; <c>null</c> when nobody is riding.</param>
/// <param name="AveragePreferredRideIntensity">Mean preferred ride intensity, 0–100; <c>null</c> when nobody is riding.</param>
/// <param name="AverageNausea">Mean nausea, 0–100; <c>null</c> when nobody is riding.</param>
public sealed record RiderExperienceTelemetry(
    int RiderCount,
    double? AverageHappiness,
    double? AveragePreferredRideIntensity,
    double? AverageNausea);
