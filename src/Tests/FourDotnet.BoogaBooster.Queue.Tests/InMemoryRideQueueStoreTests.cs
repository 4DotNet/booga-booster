using FourDotnet.BoogaBooster.Queue.Infrastructure;
using Microsoft.Extensions.Options;
using Xunit;

namespace FourDotnet.BoogaBooster.Queue.Tests;

/// <summary>
/// Covers <see cref="InMemoryRideQueueStore"/>: one group line and one
/// single-riders line per ride, created lazily, sized from the options, and
/// independent of each other.
/// </summary>
public class InMemoryRideQueueStoreTests
{
    private static InMemoryRideQueueStore NewStore(int maxQueueLength = 500, int maxSingles = 200) =>
        new(Options.Create(new QueueModuleOptions
        {
            MaxQueueLength = maxQueueLength,
            MaxSingleRiderQueueLength = maxSingles,
        }));

    [Fact]
    public void FindSingles_BeforeFirstUse_ReturnsNull()
    {
        Assert.Null(NewStore().FindSingles(Guid.NewGuid()));
    }

    [Fact]
    public void GetOrCreateSingles_CreatesOnceAndReturnsTheSameLine()
    {
        var store = NewStore(maxSingles: 7);
        var rideId = Guid.NewGuid();

        var created = store.GetOrCreateSingles(rideId);

        Assert.Same(created, store.GetOrCreateSingles(rideId));
        Assert.Same(created, store.FindSingles(rideId));
        Assert.Equal(rideId, created.RideId);
        Assert.Equal(7, created.MaxPeople);
    }

    [Fact]
    public void SinglesAndGroupLines_AreIndependent()
    {
        var store = NewStore(maxQueueLength: 50, maxSingles: 7);
        var rideId = Guid.NewGuid();

        store.GetOrCreateSingles(rideId).Enqueue(QueueTestData.Person(1));

        Assert.Null(store.Find(rideId));
        var groups = store.GetOrCreate(rideId);
        Assert.Equal(50, groups.MaxPeople);
        Assert.Equal(0, groups.PeopleWaiting);
        Assert.Equal(1, store.FindSingles(rideId)!.PeopleWaiting);
    }
}
