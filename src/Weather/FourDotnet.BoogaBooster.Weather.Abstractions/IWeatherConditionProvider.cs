namespace FourDotnet.BoogaBooster.Weather.Abstractions;

/// <summary>
/// Exposes the current weather conditions to other modules without them
/// referencing the Weather module project (modular-monolith-project-structure). The returned snapshot is
/// consistent with what the Weather read endpoint serves.
/// </summary>
public interface IWeatherConditionProvider
{
    /// <summary>Returns the current weather conditions.</summary>
    WeatherConditionDto GetCurrentConditions();
}
