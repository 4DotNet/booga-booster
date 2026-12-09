using System.Text.Json;
using System.Text.Json.Nodes;
using FourDotnet.BoogaBooster.DigitalTwin.Application;
using FourDotnet.BoogaBooster.DigitalTwin.Domain;
using Xunit;

namespace FourDotnet.BoogaBooster.DigitalTwin.Tests;

/// <summary>
/// Pins the JSON shape of the rider-experience summary on the wire, serialised with the
/// web defaults ASP.NET Core uses for the HTTP and SSE payloads. The Angular telemetry
/// mapper reads exactly these names, and treats an explicit <c>null</c> average as the
/// "no riders" empty state.
/// </summary>
public class RiderExperienceWireContractTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static JsonObject RiderExperienceJson(Abstractions.RideTelemetry telemetry)
    {
        var json = Assert.IsType<JsonObject>(JsonNode.Parse(JsonSerializer.Serialize(telemetry, Web)));
        return Assert.IsType<JsonObject>(json["riderExperience"]);
    }

    private static T Value<T>(JsonObject json, string name) =>
        Assert.IsAssignableFrom<JsonValue>(json[name]).GetValue<T>();

    [Fact]
    public void ABoardedRide_SerialisesTheCountAndAverages()
    {
        var store = new RideStore(new RandomRideEventSampler(seed: 1));
        var telemetry = store.BoardGroup(
        [
            new Passenger(new PassengerWeight(75), new Rating(60), new Rating(50), new Rating(0)),
            new Passenger(new PassengerWeight(75), new Rating(80), new Rating(90), new Rating(40)),
        ]);

        var experience = RiderExperienceJson(telemetry);

        Assert.Equal(2, Value<int>(experience, "riderCount"));
        Assert.Equal(70d, Value<double>(experience, "averageHappiness"));
        Assert.Equal(70d, Value<double>(experience, "averagePreferredIntensity"));
        Assert.Equal(20d, Value<double>(experience, "averageNausea"));
    }

    [Fact]
    public void AnEmptyRide_SerialisesExplicitNullAverages()
    {
        var experience = RiderExperienceJson(Ride.Create().ToTelemetry());

        Assert.Equal(0, Value<int>(experience, "riderCount"));
        foreach (var name in new[] { "averageHappiness", "averagePreferredIntensity", "averageNausea" })
        {
            // Present with a null value — not omitted, and not 0.
            Assert.True(experience.ContainsKey(name), $"'{name}' is missing");
            Assert.Null(experience[name]);
        }
    }
}
