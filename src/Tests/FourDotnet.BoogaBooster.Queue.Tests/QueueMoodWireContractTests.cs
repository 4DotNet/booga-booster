using System.Text.Json;
using System.Text.Json.Nodes;
using FourDotnet.BoogaBooster.Queue.Abstractions.DataTransferObjects;
using FourDotnet.BoogaBooster.Queue.Abstractions.DataTransferObjects.GetQueueStatus;
using Xunit;

namespace FourDotnet.BoogaBooster.Queue.Tests;

/// <summary>
/// Pins the JSON shape of the guest mood on the queue-status wire, serialised with the
/// web defaults ASP.NET Core uses for HTTP responses. The Angular queue mapper reads
/// exactly these names, and treats an explicit <c>null</c> average as "no guests
/// waiting".
/// </summary>
public class QueueMoodWireContractTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static JsonObject Serialise(GetQueueStatusResponse response) =>
        Assert.IsType<JsonObject>(JsonNode.Parse(JsonSerializer.Serialize(response, Web)));

    private static T Value<T>(JsonObject json, string name) =>
        Assert.IsAssignableFrom<JsonValue>(json[name]).GetValue<T>();

    [Fact]
    public void AWaitingGuest_SerialisesTheirMoodAndTheAverage()
    {
        var person = new PersonDto(7, "Ada", 64, Happiness: 72.5, PreferredRideIntensity: 60, Nausea: 0);
        var response = new GetQueueStatusResponse(
            Guid.NewGuid(),
            GroupCount: 1,
            PeopleWaiting: 1,
            Groups: [new QueuedGroupDto(Guid.NewGuid(), [person])],
            AverageHappiness: 72.5);

        var json = Serialise(response);

        Assert.Equal(72.5d, Value<double>(json, "averageHappiness"));
        var group = Assert.IsType<JsonObject>(Assert.Single(Assert.IsType<JsonArray>(json["groups"])));
        var people = Assert.Single(Assert.IsType<JsonArray>(group["people"]));
        var guest = Assert.IsType<JsonObject>(people);
        Assert.Equal(72.5d, Value<double>(guest, "happiness"));
        Assert.Equal(60d, Value<double>(guest, "preferredRideIntensity"));
        Assert.Equal(0d, Value<double>(guest, "nausea"));
    }

    [Fact]
    public void AnEmptyQueue_SerialisesAnExplicitNullAverage()
    {
        var response = new GetQueueStatusResponse(
            Guid.NewGuid(), GroupCount: 0, PeopleWaiting: 0, Groups: [], AverageHappiness: null);

        var json = Serialise(response);

        // Present with a null value — not omitted, and not 0.
        Assert.True(json.ContainsKey("averageHappiness"));
        Assert.Null(json["averageHappiness"]);
    }
}
