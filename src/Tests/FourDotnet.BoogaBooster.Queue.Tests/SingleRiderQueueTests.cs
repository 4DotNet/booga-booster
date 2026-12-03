using FourDotnet.BoogaBooster.Core;
using FourDotnet.BoogaBooster.Queue.Domain;
using Xunit;

namespace FourDotnet.BoogaBooster.Queue.Tests;

public class SingleRiderQueueTests
{
    private static SingleRiderQueue NewQueue(int maxPeople = 50) => new(Guid.NewGuid(), maxPeople);

    private static Person[] People(int count, long firstNumber = 1) =>
        Enumerable.Range(0, count).Select(i => QueueTestData.Person(number: firstNumber + i)).ToArray();

    private static long[] Numbers(IEnumerable<Person> people) => [.. people.Select(p => p.Number)];

    [Fact]
    public void Constructor_RejectsEmptyRideId()
    {
        Assert.Throws<DomainValidationException>(() => new SingleRiderQueue(Guid.Empty, 10));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Constructor_RejectsNonPositiveCapacity(int maxPeople)
    {
        Assert.Throws<DomainValidationException>(() => new SingleRiderQueue(Guid.NewGuid(), maxPeople));
    }

    [Fact]
    public void Constructor_ExposesRideIdAndCapacity_AndStartsEmpty()
    {
        var rideId = Guid.NewGuid();

        var queue = new SingleRiderQueue(rideId, 7);

        Assert.Equal(rideId, queue.RideId);
        Assert.Equal(7, queue.MaxPeople);
        Assert.Equal(0, queue.PeopleWaiting);
        Assert.Empty(queue.SnapshotPeople());
    }

    [Fact]
    public void Enqueue_AppendsInArrivalOrder()
    {
        var queue = NewQueue();

        foreach (var person in People(3))
        {
            queue.Enqueue(person);
        }

        Assert.Equal(3, queue.PeopleWaiting);
        Assert.Equal([1L, 2L, 3L], Numbers(queue.SnapshotPeople()));
    }

    [Fact]
    public void Enqueue_RejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => NewQueue().Enqueue(null!));
    }

    [Fact]
    public void Enqueue_AtCapacity_ThrowsAndLeavesWaitingPeopleUntouched()
    {
        var queue = NewQueue(maxPeople: 2);
        queue.Enqueue(QueueTestData.Person(1));
        queue.Enqueue(QueueTestData.Person(2));

        Assert.False(queue.CanAccept(1));
        Assert.Throws<DomainValidationException>(() => queue.Enqueue(QueueTestData.Person(3)));

        Assert.Equal([1L, 2L], Numbers(queue.SnapshotPeople()));
    }

    [Fact]
    public void CanAccept_ReflectsRemainingRoom_AndRejectsNonPositiveCounts()
    {
        var queue = NewQueue(maxPeople: 3);
        queue.Enqueue(QueueTestData.Person(1));

        Assert.True(queue.CanAccept(2));
        Assert.False(queue.CanAccept(3));
        Assert.False(queue.CanAccept(0));
    }

    [Fact]
    public void TakeUpTo_FewerThanWaiting_RemovesFromTheFront()
    {
        var queue = NewQueue();
        foreach (var person in People(4))
        {
            queue.Enqueue(person);
        }

        var taken = queue.TakeUpTo(2);

        Assert.Equal([1L, 2L], Numbers(taken));
        Assert.Equal([3L, 4L], Numbers(queue.SnapshotPeople()));
        Assert.Equal(2, queue.PeopleWaiting);
    }

    [Fact]
    public void TakeUpTo_MoreThanWaiting_ReturnsEveryone()
    {
        var queue = NewQueue();
        foreach (var person in People(2))
        {
            queue.Enqueue(person);
        }

        var taken = queue.TakeUpTo(10);

        Assert.Equal([1L, 2L], Numbers(taken));
        Assert.Equal(0, queue.PeopleWaiting);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void TakeUpTo_NonPositiveCount_ReturnsEmptyAndRemovesNobody(int count)
    {
        var queue = NewQueue();
        queue.Enqueue(QueueTestData.Person(1));

        var taken = queue.TakeUpTo(count);

        Assert.Empty(taken);
        Assert.Equal(1, queue.PeopleWaiting);
    }

    [Fact]
    public void TakeUpTo_EmptyLine_ReturnsEmptyWithoutThrowing()
    {
        var queue = NewQueue();

        Assert.Empty(queue.TakeUpTo(5));
        Assert.Equal(DomainModelState.New, queue.State);
    }

    [Fact]
    public void RequeueFront_PutsPeopleAtTheHeadInTheirOriginalOrder()
    {
        var queue = NewQueue();
        queue.Enqueue(QueueTestData.Person(10));
        queue.Enqueue(QueueTestData.Person(11));

        queue.RequeueFront(People(3));

        Assert.Equal([1L, 2L, 3L, 10L, 11L], Numbers(queue.SnapshotPeople()));
    }

    [Fact]
    public void RequeueFront_AfterTake_RestoresTheLineAsItWas()
    {
        var queue = NewQueue();
        foreach (var person in People(4))
        {
            queue.Enqueue(person);
        }

        var taken = queue.TakeUpTo(3);
        queue.RequeueFront(taken);

        Assert.Equal([1L, 2L, 3L, 4L], Numbers(queue.SnapshotPeople()));
    }

    [Fact]
    public void RequeueFront_IgnoresCapacity_BecauseTheGuestsAlreadyHeldAPlace()
    {
        var queue = NewQueue(maxPeople: 1);
        queue.Enqueue(QueueTestData.Person(5));

        queue.RequeueFront([QueueTestData.Person(1)]);

        Assert.Equal([1L, 5L], Numbers(queue.SnapshotPeople()));
    }

    [Fact]
    public void RequeueFront_EmptyList_IsANoOp()
    {
        var queue = NewQueue();
        queue.Enqueue(QueueTestData.Person(1));

        queue.RequeueFront([]);

        Assert.Equal([1L], Numbers(queue.SnapshotPeople()));
    }

    [Fact]
    public void RequeueFront_RejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => NewQueue().RequeueFront(null!));
    }
}
