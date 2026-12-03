using System.Text.Json;
using FourDotnet.BoogaBooster.DigitalTwin.Abstractions;
using FourDotnet.BoogaBooster.DigitalTwin.Application;
using FourDotnet.BoogaBooster.DigitalTwin.Domain;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace FourDotnet.BoogaBooster.DigitalTwin.Tests;

/// <summary>
/// Pins the wire shape of <c>riderExperience</c>. The GET endpoint (<c>Results.Ok</c>) and
/// the SSE stream (<c>TypedResults.ServerSentEvents</c>) both serialise <see cref="RideTelemetry"/>
/// with ASP.NET Core's web JSON defaults (no host overrides exist), so both are checked
/// here with <see cref="JsonSerializerDefaults.Web"/> — GET via the store snapshot, SSE via a stream frame.
/// </summary>
public sealed class RiderExperienceSerializationTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static RideStore StoreWithRiders()
    {
        var store = new RideStore(new RandomRideEventSampler(seed: 1));
        store.BoardGroup(
        [
            new PassengerProfile(new PassengerWeight(70d), 60d, 50, 0d),
            new PassengerProfile(new PassengerWeight(80d), 80d, 70, 20d),
        ]);
        return store;
    }

    private static void AssertCamelCaseRiderExperience(string json)
    {
        using var document = JsonDocument.Parse(json);
        var experience = document.RootElement.GetProperty("riderExperience");

        Assert.False(document.RootElement.TryGetProperty("RiderExperience", out _));
        Assert.Equal(2, experience.GetProperty("riderCount").GetInt32());
        Assert.Equal(70d, experience.GetProperty("averageHappiness").GetDouble());
        Assert.Equal(60d, experience.GetProperty("averagePreferredRideIntensity").GetDouble());
        Assert.Equal(10d, experience.GetProperty("averageNausea").GetDouble());
    }

    [Fact]
    public void GetTelemetry_SerialisesRiderExperienceInCamelCase()
    {
        var json = JsonSerializer.Serialize(StoreWithRiders().GetTelemetry(), Web);

        AssertCamelCaseRiderExperience(json);
    }

    [Fact]
    public async Task StreamFrame_SerialisesRiderExperienceInCamelCase()
    {
        var stream = new RideTelemetryStream(StoreWithRiders(), new FakeTimeProvider());

        await using var frames = stream.Stream(TestContext.Current.CancellationToken).GetAsyncEnumerator();
        Assert.True(await frames.MoveNextAsync());

        AssertCamelCaseRiderExperience(JsonSerializer.Serialize(frames.Current, Web));
    }

    [Fact]
    public void EmptyRide_SerialisesNullAverages()
    {
        var store = new RideStore(new RandomRideEventSampler(seed: 1));

        using var document = JsonDocument.Parse(JsonSerializer.Serialize(store.GetTelemetry(), Web));
        var experience = document.RootElement.GetProperty("riderExperience");

        Assert.Equal(0, experience.GetProperty("riderCount").GetInt32());
        Assert.Equal(JsonValueKind.Null, experience.GetProperty("averageHappiness").ValueKind);
        Assert.Equal(JsonValueKind.Null, experience.GetProperty("averagePreferredRideIntensity").ValueKind);
        Assert.Equal(JsonValueKind.Null, experience.GetProperty("averageNausea").ValueKind);
    }
}
