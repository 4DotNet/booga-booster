using System.Text.Json;
using FourDotnet.BoogaBooster.Queue.Abstractions.DataTransferObjects;
using FourDotnet.BoogaBooster.Queue.Abstractions.DataTransferObjects.GetQueueStatus;
using Xunit;

namespace FourDotnet.BoogaBooster.Queue.Tests;

/// <summary>
/// Pins the JSON property names <c>GET /rides/{rideId}/queue</c> serves, using the
/// web defaults minimal APIs apply. The Angular queue model reads these names, so a
/// C# rename that compiles on both sides would otherwise reach the panel as
/// <c>undefined</c>.
/// </summary>
public sealed class GetQueueStatusResponseWireTests
{
    [Fact]
    public void Serializes_BothLines_UnderTheNamesTheFrontendReads()
    {
        var rider = new PersonDto(7, "Lone Rider", 70);
        var response = new GetQueueStatusResponse(
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            GroupCount: 1,
            PeopleWaiting: 2,
            Groups: [new QueuedGroupDto(Guid.NewGuid(), [new PersonDto(1, "A", 80), new PersonDto(2, "B", 90)])],
            SingleRidersWaiting: 1,
            SingleRiders: [rider]);

        using var json = JsonDocument.Parse(JsonSerializer.Serialize(response, JsonSerializerOptions.Web));
        var root = json.RootElement;

        Assert.Equal("11111111-1111-1111-1111-111111111111", root.GetProperty("rideId").GetString());
        Assert.Equal(1, root.GetProperty("groupCount").GetInt32());
        Assert.Equal(2, root.GetProperty("peopleWaiting").GetInt32());
        Assert.Equal(1, root.GetProperty("groups").GetArrayLength());
        Assert.Equal(1, root.GetProperty("singleRidersWaiting").GetInt32());
        Assert.Equal(3, root.GetProperty("totalPeopleWaiting").GetInt32());

        var single = Assert.Single(root.GetProperty("singleRiders").EnumerateArray());
        Assert.Equal(7, single.GetProperty("number").GetInt64());
        Assert.Equal("Lone Rider", single.GetProperty("name").GetString());
        Assert.Equal(70, single.GetProperty("weightInKilograms").GetInt32());
    }
}
