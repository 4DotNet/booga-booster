using Xunit;

namespace FourDotnet.BoogaBooster.Queue.Tests;

/// <summary>
/// Covers the initial mood drawn by <see cref="Filling.PersonGenerator"/> (guest-mood
/// spec, "Mood is initialised when a guest is generated").
/// </summary>
public class PersonGeneratorMoodTests
{
    [Fact]
    public void Next_OverAThousandGuests_DrawsEveryRatingWithinItsRange()
    {
        var generator = QueueTestData.Generator(seed: 2024);

        for (var i = 0; i < 1_000; i++)
        {
            var mood = generator.Next().Mood;

            Assert.InRange(mood.Happiness.Value, 65d, 85d);
            Assert.InRange(mood.PreferredIntensity.Value, 50d, 100d);
            Assert.Equal(0d, mood.Nausea.Value);
        }
    }

    [Fact]
    public void Next_OverAThousandGuests_SpreadsAcrossTheRanges()
    {
        // A uniform draw over a thousand guests reaches close to both ends of each
        // range; a constant or narrowly clustered mood would not.
        var generator = QueueTestData.Generator(seed: 7);
        var moods = Enumerable.Range(0, 1_000).Select(_ => generator.Next().Mood).ToArray();

        Assert.True(moods.Min(m => m.Happiness.Value) < 67d);
        Assert.True(moods.Max(m => m.Happiness.Value) > 83d);
        Assert.True(moods.Min(m => m.PreferredIntensity.Value) < 55d);
        Assert.True(moods.Max(m => m.PreferredIntensity.Value) > 95d);
    }

    [Fact]
    public void Next_WithTheSameSeed_ReproducesTheMoods()
    {
        var first = QueueTestData.Generator(seed: 99);
        var second = QueueTestData.Generator(seed: 99);

        for (var i = 0; i < 10; i++)
        {
            var a = first.Next();
            var b = second.Next();

            Assert.Equal(a.Mood.Happiness, b.Mood.Happiness);
            Assert.Equal(a.Mood.PreferredIntensity, b.Mood.PreferredIntensity);
            Assert.Equal(a.WeightInKilograms, b.WeightInKilograms);
        }
    }
}
