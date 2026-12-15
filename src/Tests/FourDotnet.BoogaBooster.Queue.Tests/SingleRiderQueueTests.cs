using FourDotnet.BoogaBooster.Core;
using FourDotnet.BoogaBooster.Queue.Domain;
using Xunit;

namespace FourDotnet.BoogaBooster.Queue.Tests;

/// <summary>
/// Covers the <see cref="SingleRiderQueue"/> aggregate: arrival order, bulk take
/// from the front, its own capacity, requeueing at the front and construction
/// validation (spec: single-riders-queue).
/// </summary>
public class SingleRiderQueueTests
{
    private static SingleRiderQueue NewLine(int maxPeople = 100) => new(Guid.NewGuid(), maxPeople);

    /// <summary>Enqueues people numbered 1..<paramref name="count"/> and returns them.</summary>
    private static Person[] Fill(SingleRiderQueue line, int count)
    {
        var people = Enumerable.Range(1, count).Select(n => QueueTestData.Person(number: n)).ToArray();
        foreach (var person in people)
        {
            line.Enqueue(person);
        }

        return people;
    }

    private static long[] Numbers(IEnumerable<Person> people) => [.. people.Select(p => p.Number)];

    [Fact]
    public void Constructor_SetsRideAndCapacity_AndStartsEmpty()
    {
        var rideId = Guid.NewGuid();

        var line = new SingleRiderQueue(rideId, maxPeople: 7);

        Assert.Equal(rideId, line.RideId);
        Assert.Equal(7, line.MaxPeople);
        Assert.Equal(0, line.PeopleWaiting);
        Assert.Empty(line.SnapshotPeople());
        Assert.Equal(DomainModelState.New, line.State);
    }

    [Fact]
    public void Constructor_RejectsAnEmptyRideId()
    {
        Assert.Throws<DomainValidationException>(() => new SingleRiderQueue(Guid.Empty, maxPeople: 10));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_RejectsANonPositiveCapacity(int maxPeople)
    {
        Assert.Throws<DomainValidationException>(() => new SingleRiderQueue(Guid.NewGuid(), maxPeople));
    }

    [Fact]
    public void Enqueue_PreservesArrivalOrder()
    {
        var line = NewLine();

        Fill(line, 3);

        Assert.Equal([1L, 2L, 3L], Numbers(line.SnapshotPeople()));
        Assert.Equal(3, line.PeopleWaiting);
    }

    [Fact]
    public void Enqueue_RejectsANullPerson()
    {
        var line = NewLine();

        Assert.Throws<DomainValidationException>(() => line.Enqueue(null!));
        Assert.Equal(0, line.PeopleWaiting);
    }

    [Fact]
    public void Enqueue_WhenFull_ThrowsAndLeavesTheLineUnchanged()
    {
        var line = NewLine(maxPeople: 2);
        Fill(line, 2);

        Assert.Throws<DomainValidationException>(() => line.Enqueue(QueueTestData.Person(number: 99)));

        Assert.Equal([1L, 2L], Numbers(line.SnapshotPeople()));
    }

    [Fact]
    public void CanAccept_ReflectsRemainingCapacity()
    {
        var line = NewLine(maxPeople: 3);
        Fill(line, 2);

        Assert.True(line.CanAccept(1));
        Assert.False(line.CanAccept(2));
        Assert.False(line.CanAccept(0));
        Assert.False(line.CanAccept(-1));
    }

    [Fact]
    public void TakeUpTo_FewerThanWaiting_ReturnsTheFrontAndKeepsTheRestInOrder()
    {
        var line = NewLine();
        Fill(line, 5);

        var taken = line.TakeUpTo(3);

        Assert.Equal([1L, 2L, 3L], Numbers(taken));
        Assert.Equal([4L, 5L], Numbers(line.SnapshotPeople()));
    }

    [Fact]
    public void TakeUpTo_MoreThanWaiting_ReturnsEveryoneAndEmptiesTheLine()
    {
        var line = NewLine();
        Fill(line, 2);

        var taken = line.TakeUpTo(5);

        Assert.Equal([1L, 2L], Numbers(taken));
        Assert.Equal(0, line.PeopleWaiting);
    }

    [Fact]
    public void TakeUpTo_FromAnEmptyLine_ReturnsNobody()
    {
        var line = NewLine();

        Assert.Empty(line.TakeUpTo(3));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void TakeUpTo_ZeroOrLess_TakesNobody(int count)
    {
        var line = NewLine();
        Fill(line, 2);

        Assert.Empty(line.TakeUpTo(count));
        Assert.Equal([1L, 2L], Numbers(line.SnapshotPeople()));
    }

    [Fact]
    public void TakeUpTo_FreesCapacityForNewArrivals()
    {
        var line = NewLine(maxPeople: 2);
        Fill(line, 2);

        line.TakeUpTo(1);

        Assert.True(line.CanAccept(1));
    }

    [Fact]
    public void RequeueFront_PutsPeopleBackAtTheFrontInTheirOriginalOrder()
    {
        var line = NewLine();
        Fill(line, 3);
        var taken = line.TakeUpTo(2);

        line.RequeueFront(taken);

        Assert.Equal([1L, 2L, 3L], Numbers(line.SnapshotPeople()));
    }

    [Fact]
    public void RequeueFront_IgnoresCapacity_SoNoAdmittedGuestIsLost()
    {
        var line = NewLine(maxPeople: 2);
        Fill(line, 2);
        var taken = line.TakeUpTo(2);
        line.Enqueue(QueueTestData.Person(number: 3));
        line.Enqueue(QueueTestData.Person(number: 4));

        line.RequeueFront(taken);

        Assert.Equal([1L, 2L, 3L, 4L], Numbers(line.SnapshotPeople()));
    }

    [Fact]
    public void RequeueFront_WithNobody_LeavesTheLineUnchanged()
    {
        var line = NewLine();
        Fill(line, 2);

        line.RequeueFront([]);

        Assert.Equal([1L, 2L], Numbers(line.SnapshotPeople()));
    }

    [Fact]
    public void RequeueFront_RejectsMissingPeople()
    {
        var line = NewLine();

        Assert.Throws<DomainValidationException>(() => line.RequeueFront(null!));
        Assert.Throws<DomainValidationException>(() => line.RequeueFront([null!]));
        Assert.Equal(0, line.PeopleWaiting);
    }
}
