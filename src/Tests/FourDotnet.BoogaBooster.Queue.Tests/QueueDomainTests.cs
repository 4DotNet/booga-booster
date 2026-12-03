using FourDotnet.BoogaBooster.Core;
using FourDotnet.BoogaBooster.Queue.Domain;
using Xunit;

namespace FourDotnet.BoogaBooster.Queue.Tests;

/// <summary>
/// Covers the validation invariants of the Queue domain value objects and
/// aggregate constructors (ADR-0003).
/// </summary>
public class QueueDomainTests
{
    [Fact]
    public void Person_WithNonPositiveNumber_Throws()
    {
        Assert.Throws<DomainValidationException>(() => QueueTestData.Person(number: 0));
    }

    [Fact]
    public void Person_WithBlankName_Throws()
    {
        Assert.Throws<DomainValidationException>(() => QueueTestData.Person(name: "  "));
    }

    [Theory]
    [InlineData(Person.MinWeightInKilograms - 1)]
    [InlineData(Person.MaxWeightInKilograms + 1)]
    public void Person_WithWeightOutOfRange_Throws(int weight)
    {
        Assert.Throws<DomainValidationException>(() => QueueTestData.Person(weightInKilograms: weight));
    }

    [Theory]
    [InlineData(Person.MinScore - 1)]
    [InlineData(Person.MaxScore + 1)]
    public void Person_WithHappinessOutOfRange_Throws(int happiness)
    {
        Assert.Throws<DomainValidationException>(() => QueueTestData.Person(arrivalHappiness: happiness));
    }

    [Theory]
    [InlineData(Person.MinScore - 1)]
    [InlineData(Person.MaxScore + 1)]
    public void Person_WithPreferredIntensityOutOfRange_Throws(int intensity)
    {
        Assert.Throws<DomainValidationException>(() => QueueTestData.Person(preferredRideIntensity: intensity));
    }

    [Theory]
    [InlineData(Person.MinScore - 1)]
    [InlineData(Person.MaxScore + 1)]
    public void Person_WithNauseaOutOfRange_Throws(int nausea)
    {
        Assert.Throws<DomainValidationException>(() => QueueTestData.Person(nausea: nausea));
    }

    [Theory]
    [InlineData(Person.MinScore)]
    [InlineData(Person.MaxScore)]
    public void Person_WithScoresOnTheBounds_IsAccepted(int score)
    {
        var person = QueueTestData.Person(arrivalHappiness: score, preferredRideIntensity: score, nausea: score);

        Assert.Equal(score, person.ArrivalHappiness);
        Assert.Equal(score, person.PreferredRideIntensity);
        Assert.Equal(score, person.Nausea);
    }

    [Fact]
    public void Person_WithValidValues_HasIdentityMoodAndStartsNew()
    {
        var person = QueueTestData.Person(42, "Alice", 80, arrivalHappiness: 70, preferredRideIntensity: 90, nausea: 0);

        Assert.Equal(42, person.Number);
        Assert.Equal("Alice", person.Name);
        Assert.Equal(80, person.WeightInKilograms);
        Assert.Equal(70, person.ArrivalHappiness);
        Assert.Equal(90, person.PreferredRideIntensity);
        Assert.Equal(0, person.Nausea);
        Assert.Equal(DomainModelState.New, person.State);
    }

    [Theory]
    [InlineData(0, 75)]
    [InlineData(4 * 60 + 59, 75)]
    [InlineData(5 * 60, 75)]
    [InlineData(10 * 60, 70)]
    [InlineData(15 * 60, 60)]
    [InlineData(20 * 60, 40)]
    [InlineData(25 * 60, 0)]
    [InlineData(30 * 60, 0)]
    public void Person_HappinessAfterWaiting_FollowsTheLossCurve(int waitSeconds, double expected)
    {
        var person = QueueTestData.Person(arrivalHappiness: 75);

        Assert.Equal(expected, person.HappinessAfterWaiting(TimeSpan.FromSeconds(waitSeconds)), precision: 9);
    }

    [Fact]
    public void Person_HappinessAfterWaiting_BottomsOutAtZero()
    {
        var person = QueueTestData.Person(arrivalHappiness: 65);

        Assert.Equal(0, person.HappinessAfterWaiting(TimeSpan.FromMinutes(30)));
    }

    [Fact]
    public void Person_HappinessAfterWaiting_NegativeWaitKeepsArrivalHappiness()
    {
        var person = QueueTestData.Person(arrivalHappiness: 80);

        Assert.Equal(80, person.HappinessAfterWaiting(TimeSpan.FromMinutes(-1)));
    }

    [Fact]
    public void Person_HappinessAfterWaiting_DoesNotChangeTheOtherScores()
    {
        var person = QueueTestData.Person(arrivalHappiness: 80, preferredRideIntensity: 60, nausea: 5);

        _ = person.HappinessAfterWaiting(TimeSpan.FromMinutes(20));

        Assert.Equal(80, person.ArrivalHappiness);
        Assert.Equal(60, person.PreferredRideIntensity);
        Assert.Equal(5, person.Nausea);
    }

    [Fact]
    public void GroupArrival_WithEmptyGroupId_Throws()
    {
        var members = new[] { QueueTestData.Person() };

        Assert.Throws<DomainValidationException>(() => new GroupArrival(Guid.Empty, members));
    }

    [Fact]
    public void GroupArrival_WithNoMembers_Throws()
    {
        Assert.Throws<DomainValidationException>(() => new GroupArrival(Guid.NewGuid(), []));
    }

    [Fact]
    public void GroupArrival_WithNullMembers_Throws()
    {
        Assert.Throws<DomainValidationException>(() => new GroupArrival(Guid.NewGuid(), null!));
    }

    [Fact]
    public void GroupArrival_WithNullPerson_Throws()
    {
        var members = new Person[] { QueueTestData.Person(), null! };

        Assert.Throws<DomainValidationException>(() => new GroupArrival(Guid.NewGuid(), members));
    }

    [Fact]
    public void PersonGenerator_CreateGroup_BelowOne_Throws()
    {
        Assert.Throws<DomainValidationException>(() => QueueTestData.Generator().CreateGroup(0));
    }

    [Fact]
    public void PersonGenerator_CreateGroup_CreatesDistinctPeopleUnderOneGroup()
    {
        var arrival = QueueTestData.Generator().CreateGroup(3);

        Assert.Equal(3, arrival.Size);
        Assert.NotEqual(Guid.Empty, arrival.GroupId);
        Assert.Equal(3, arrival.Members.Select(m => m.Number).Distinct().Count());
        Assert.All(arrival.Members, m => Assert.False(string.IsNullOrWhiteSpace(m.Name)));
        Assert.All(
            arrival.Members,
            m => Assert.InRange(m.WeightInKilograms, Person.MinWeightInKilograms, Person.MaxWeightInKilograms));
    }

    private const int GeneratedPeopleForRangeCheck = 1000;

    [Fact]
    public void PersonGenerator_Next_DrawsMoodWithinTheArrivalRanges()
    {
        var generator = QueueTestData.Generator();

        var people = Enumerable.Range(0, GeneratedPeopleForRangeCheck).Select(_ => generator.Next()).ToArray();

        Assert.All(people, p =>
        {
            Assert.InRange(p.ArrivalHappiness, Person.ArrivalHappinessMin, Person.ArrivalHappinessMax);
            Assert.InRange(p.PreferredRideIntensity, Person.PreferredIntensityMin, Person.PreferredIntensityMax);
            Assert.Equal(0, p.Nausea);
        });
        Assert.True(people.Select(p => p.ArrivalHappiness).Distinct().Count() > 1);
        Assert.True(people.Select(p => p.PreferredRideIntensity).Distinct().Count() > 1);
    }

    [Fact]
    public void PersonGenerator_WithTheSameSeed_ReproducesTheSameMoods()
    {
        const int count = 10;
        var first = QueueTestData.Generator(seed: 7);
        var second = QueueTestData.Generator(seed: 7);

        var a = Enumerable.Range(0, count).Select(_ => first.Next()).ToArray();
        var b = Enumerable.Range(0, count).Select(_ => second.Next()).ToArray();

        Assert.Equal(a.Select(p => p.ArrivalHappiness), b.Select(p => p.ArrivalHappiness));
        Assert.Equal(a.Select(p => p.PreferredRideIntensity), b.Select(p => p.PreferredRideIntensity));
        Assert.Equal(a.Select(p => p.Name), b.Select(p => p.Name));
    }

    [Fact]
    public void RideQueue_WithEmptyRideId_Throws()
    {
        Assert.Throws<DomainValidationException>(() => new RideQueue(Guid.Empty, maxPeople: 10, maxBoardableGroupSize: 32));
    }

    [Fact]
    public void RideQueue_WithNonPositiveMax_Throws()
    {
        Assert.Throws<DomainValidationException>(() => new RideQueue(Guid.NewGuid(), maxPeople: 0, maxBoardableGroupSize: 32));
    }

    [Fact]
    public void RideQueue_CanAccept_NonPositiveSize_IsFalse()
    {
        var queue = new RideQueue(Guid.NewGuid(), maxPeople: 10, maxBoardableGroupSize: 32);

        Assert.False(queue.CanAccept(0));
        Assert.False(queue.CanAccept(-3));
    }

    [Fact]
    public void RideQueue_Enqueue_NullArrival_Throws()
    {
        var queue = new RideQueue(Guid.NewGuid(), maxPeople: 10, maxBoardableGroupSize: 32);

        Assert.Throws<ArgumentNullException>(() => queue.Enqueue(null!, QueueTestData.QueuedAt));
    }
}
