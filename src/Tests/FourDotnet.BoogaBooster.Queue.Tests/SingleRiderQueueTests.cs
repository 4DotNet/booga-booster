using FourDotnet.BoogaBooster.Core;
using FourDotnet.BoogaBooster.Queue.Domain;
using Xunit;

namespace FourDotnet.BoogaBooster.Queue.Tests;

/// <summary>
/// Covers the <see cref="SingleRiderQueue"/> aggregate: arrival order, bulk taking
/// from the front, its own capacity, requeueing to the front, and construction
/// validation (single-riders-queue spec).
/// </summary>
public class SingleRiderQueueTests
{
    private static SingleRiderQueue NewQueue(int maxPeople = 100) => new(Guid.NewGuid(), maxPeople);

    private static SingleRiderQueue QueueWith(params long[] numbers)
    {
        var queue = NewQueue();
        foreach (var number in numbers)
        {
            queue.Enqueue(QueueTestData.Person(number));
        }

        return queue;
    }

    private static long[] Numbers(IEnumerable<Person> people) => people.Select(p => p.Number).ToArray();

    [Fact]
    public void Constructor_SetsRideAndCapacity_AndStartsEmpty()
    {
        var rideId = Guid.NewGuid();

        var queue = new SingleRiderQueue(rideId, maxPeople: 7);

        Assert.Equal(rideId, queue.RideId);
        Assert.Equal(7, queue.MaxPeople);
        Assert.Equal(0, queue.PeopleWaiting);
        Assert.Empty(queue.SnapshotPeople());
        Assert.Equal(DomainModelState.New, queue.State);
    }

    [Fact]
    public void Constructor_WithEmptyRideId_Throws()
    {
        Assert.Throws<DomainValidationException>(() => new SingleRiderQueue(Guid.Empty, maxPeople: 10));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_WithNonPositiveCapacity_Throws(int maxPeople)
    {
        Assert.Throws<DomainValidationException>(() => new SingleRiderQueue(Guid.NewGuid(), maxPeople));
    }

    [Fact]
    public void Withdraw_RemovesThatPerson_Wherever_TheyStand()
    {
        var queue = NewQueue();
        var first = QueueTestData.Person(1);
        var middle = QueueTestData.Person(2);
        var last = QueueTestData.Person(3);
        queue.Enqueue(first);
        queue.Enqueue(middle);
        queue.Enqueue(last);

        Assert.True(queue.Withdraw(middle));

        Assert.Equal([1L, 3L], Numbers(queue.SnapshotPeople()));
    }

    [Fact]
    public void Withdraw_SomebodyNoLongerWaiting_ReturnsFalse_AndLeavesTheLineAlone()
    {
        var queue = NewQueue();
        var rider = QueueTestData.Person(1);
        queue.Enqueue(rider);
        queue.Enqueue(QueueTestData.Person(2));
        queue.TakeUpTo(1);

        Assert.False(queue.Withdraw(rider));

        Assert.Equal([2L], Numbers(queue.SnapshotPeople()));
    }

    [Fact]
    public void Enqueue_PreservesArrivalOrder()
    {
        var queue = QueueWith(1, 2, 3);

        Assert.Equal([1L, 2L, 3L], Numbers(queue.SnapshotPeople()));
        Assert.Equal(3, queue.PeopleWaiting);
    }

    [Fact]
    public void Enqueue_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => NewQueue().Enqueue(null!));
    }

    [Fact]
    public void Enqueue_AtCapacity_IsRefused_AndLeavesTheLineUnchanged()
    {
        var queue = NewQueue(maxPeople: 2);
        queue.Enqueue(QueueTestData.Person(1));
        queue.Enqueue(QueueTestData.Person(2));

        Assert.False(queue.CanAccept(1));
        Assert.Throws<DomainValidationException>(() => queue.Enqueue(QueueTestData.Person(3)));

        Assert.Equal([1L, 2L], Numbers(queue.SnapshotPeople()));
    }

    [Theory]
    [InlineData(0, 1, true)]
    [InlineData(0, 3, true)]
    [InlineData(0, 4, false)]
    [InlineData(2, 1, true)]
    [InlineData(3, 1, false)]
    [InlineData(0, 0, false)]
    [InlineData(0, -1, false)]
    public void CanAccept_HonoursCapacity(int waiting, int count, bool expected)
    {
        var queue = NewQueue(maxPeople: 3);
        for (var n = 1; n <= waiting; n++)
        {
            queue.Enqueue(QueueTestData.Person(n));
        }

        Assert.Equal(expected, queue.CanAccept(count));
    }

    [Fact]
    public void TakeUpTo_FewerThanWaiting_ReturnsTheFrontInOrder_AndKeepsTheRest()
    {
        var queue = QueueWith(1, 2, 3, 4, 5);

        var taken = queue.TakeUpTo(3);

        Assert.Equal([1L, 2L, 3L], Numbers(taken));
        Assert.Equal([4L, 5L], Numbers(queue.SnapshotPeople()));
    }

    [Fact]
    public void TakeUpTo_MoreThanWaiting_ReturnsEveryone_AndEmptiesTheLine()
    {
        var queue = QueueWith(1, 2);

        var taken = queue.TakeUpTo(5);

        Assert.Equal([1L, 2L], Numbers(taken));
        Assert.Equal(0, queue.PeopleWaiting);
    }

    [Fact]
    public void TakeUpTo_FromAnEmptyLine_ReturnsNobody_WithoutThrowing()
    {
        var queue = NewQueue();

        Assert.Empty(queue.TakeUpTo(3));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void TakeUpTo_ZeroOrLess_TakesNobody(int count)
    {
        var queue = QueueWith(1, 2);

        Assert.Empty(queue.TakeUpTo(count));
        Assert.Equal([1L, 2L], Numbers(queue.SnapshotPeople()));
    }

    [Fact]
    public void TakeUpTo_FreesCapacityForNewArrivals()
    {
        var queue = NewQueue(maxPeople: 1);
        queue.Enqueue(QueueTestData.Person(1));

        queue.TakeUpTo(1);

        Assert.True(queue.CanAccept(1));
    }

    [Fact]
    public void RequeueFront_RestoresPeopleToTheFront_InTheirOriginalOrder()
    {
        var queue = QueueWith(1, 2, 3);
        var taken = queue.TakeUpTo(2);

        queue.RequeueFront(taken);

        Assert.Equal([1L, 2L, 3L], Numbers(queue.SnapshotPeople()));
    }

    [Fact]
    public void RequeueFront_GoesAheadOfLaterArrivals()
    {
        var queue = QueueWith(1, 2);
        var taken = queue.TakeUpTo(2);
        queue.Enqueue(QueueTestData.Person(3));

        queue.RequeueFront(taken);

        Assert.Equal([1L, 2L, 3L], Numbers(queue.SnapshotPeople()));
    }

    [Fact]
    public void RequeueFront_IsNotRefusedByCapacity_SoNoGuestIsLost()
    {
        var queue = NewQueue(maxPeople: 1);
        queue.Enqueue(QueueTestData.Person(1));
        var taken = queue.TakeUpTo(1);
        queue.Enqueue(QueueTestData.Person(2));

        queue.RequeueFront(taken);

        Assert.Equal([1L, 2L], Numbers(queue.SnapshotPeople()));
        Assert.False(queue.CanAccept(1));
    }

    [Fact]
    public void RequeueFront_WithNobody_LeavesTheLineUnchanged()
    {
        var queue = QueueWith(1);

        queue.RequeueFront([]);

        Assert.Equal([1L], Numbers(queue.SnapshotPeople()));
    }

    [Fact]
    public void RequeueFront_RejectsNullListAndNullPeople()
    {
        var queue = NewQueue();

        Assert.Throws<ArgumentNullException>(() => queue.RequeueFront(null!));
        Assert.Throws<DomainValidationException>(() => queue.RequeueFront([QueueTestData.Person(1), null!]));
        Assert.Equal(0, queue.PeopleWaiting);
    }

    [Fact]
    public void SnapshotPeople_IsACopy_UnaffectedByLaterChanges()
    {
        var queue = QueueWith(1);

        var snapshot = queue.SnapshotPeople();
        queue.Enqueue(QueueTestData.Person(2));

        Assert.Single(snapshot);
    }
}
