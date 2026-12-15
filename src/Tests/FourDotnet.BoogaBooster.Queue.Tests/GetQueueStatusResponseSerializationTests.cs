using System.Text.Json;
using FourDotnet.BoogaBooster.Queue.Abstractions.DataTransferObjects;
using FourDotnet.BoogaBooster.Queue.Abstractions.DataTransferObjects.GetQueueStatus;
using Xunit;

namespace FourDotnet.BoogaBooster.Queue.Tests;

/// <summary>
/// Pins the JSON wire shape of <c>GET /rides/{rideId}/queue</c> as the API emits it
/// with the ASP.NET Core web defaults. The Angular queue panel reads
/// <c>groupCount</c>, <c>peopleWaiting</c> and <c>singleRidersWaiting</c> by name, so
/// a rename on this side must fail here rather than compile and show nothing.
/// </summary>
public class GetQueueStatusResponseSerializationTests
{
    [Fact]
    public void Serializes_WithTheCamelCaseNamesTheFrontendReads()
    {
        var person = new PersonDto(7, "Single Rider", 70);
        var response = new GetQueueStatusResponse(
            RideId: Guid.Parse("11111111-1111-1111-1111-111111111111"),
            GroupCount: 1,
            PeopleWaiting: 2,
            Groups: [new QueuedGroupDto(Guid.NewGuid(), [new PersonDto(1, "A", 80), new PersonDto(2, "B", 90)])],
            SingleRidersWaiting: 1,
            SingleRiders: [person]);

        using var json = JsonDocument.Parse(JsonSerializer.Serialize(response, JsonSerializerOptions.Web));
        var root = json.RootElement;

        Assert.Equal("11111111-1111-1111-1111-111111111111", root.GetProperty("rideId").GetString());
        Assert.Equal(1, root.GetProperty("groupCount").GetInt32());
        Assert.Equal(2, root.GetProperty("peopleWaiting").GetInt32());
        Assert.Equal(1, root.GetProperty("singleRidersWaiting").GetInt32());
        Assert.Equal(3, root.GetProperty("totalPeopleWaiting").GetInt32());
        Assert.Equal(1, root.GetProperty("groups").GetArrayLength());

        var single = Assert.Single(root.GetProperty("singleRiders").EnumerateArray());
        Assert.Equal(7, single.GetProperty("number").GetInt64());
        Assert.Equal("Single Rider", single.GetProperty("name").GetString());
        Assert.Equal(70, single.GetProperty("weightInKilograms").GetInt32());
    }
}
