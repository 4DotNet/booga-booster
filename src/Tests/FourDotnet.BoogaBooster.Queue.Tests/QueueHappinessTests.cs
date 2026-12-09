using FourDotnet.BoogaBooster.Queue.Domain;
using Xunit;

namespace FourDotnet.BoogaBooster.Queue.Tests;

/// <summary>
/// Covers the waiting-time decay of <see cref="QueueHappiness"/> (guest-mood spec,
/// "Happiness holds during a 5-minute grace period" and "Happiness decays
/// exponentially after 5 minutes of waiting").
/// </summary>
public class QueueHappinessTests
{
    private static readonly Rating Initial = new(80);
    private static readonly TimeSpan Grace = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan Tau = TimeSpan.FromMinutes(10);

    private static double After(TimeSpan waited) => QueueHappiness.Current(Initial, waited, Grace, Tau).Value;

    [Fact]
    public void Current_JustInsideTheGracePeriod_IsUnchanged()
    {
        Assert.Equal(80d, After(TimeSpan.FromMinutes(4) + TimeSpan.FromSeconds(59)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-30)]
    [InlineData(300)]
    public void Current_AtOrBeforeTheEndOfTheGracePeriod_IsUnchanged(int waitedSeconds)
    {
        Assert.Equal(80d, After(TimeSpan.FromSeconds(waitedSeconds)));
    }

    [Fact]
    public void Current_OneTimeConstantPastTheGracePeriod_IsOneOverE()
    {
        var happiness = After(TimeSpan.FromMinutes(15));

        Assert.Equal(80d * Math.Exp(-1d), happiness, precision: 10);
        Assert.InRange(happiness, 29.4d - 0.1d, 29.4d + 0.1d);
    }

    [Fact]
    public void Current_PastTheGracePeriod_IsStrictlyDecreasingAndNeverNegative()
    {
        var at6 = After(TimeSpan.FromMinutes(6));
        var at8 = After(TimeSpan.FromMinutes(8));
        var at12 = After(TimeSpan.FromMinutes(12));

        Assert.True(at6 < 80d);
        Assert.True(at8 < at6);
        Assert.True(at12 < at8);
        Assert.True(at12 >= 0d);
    }

    [Fact]
    public void Current_AfterAVeryLongWait_StaysAValidRating()
    {
        Assert.InRange(After(TimeSpan.FromDays(30)), 0d, 80d);
    }

    [Fact]
    public void Current_WithNegativeGracePeriod_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => QueueHappiness.Current(Initial, TimeSpan.Zero, TimeSpan.FromSeconds(-1), Tau));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Current_WithNonPositiveTimeConstant_Throws(int tauSeconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => QueueHappiness.Current(Initial, TimeSpan.Zero, Grace, TimeSpan.FromSeconds(tauSeconds)));
    }
}
