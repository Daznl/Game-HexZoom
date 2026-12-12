using System;
using RaceProgression.Compat;
using Xunit;

// The sim's own dice (Core/Compat/SimRandom.cs) must be .NET's seeded Random, draw for draw: every history depends on it.
public class SimRandomTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(42)]
    [InlineData(-7)]
    [InlineData(int.MaxValue)]
    [InlineData(int.MinValue)]
    public void Draws_what_System_Random_draws(int seed)
    {
        var theirs = new Random(seed);
        var ours = new SimRandom(seed);
        for (int i = 0; i < 20_000; i++)
        {
            switch (i % 4)
            {
                case 0: Assert.Equal(theirs.NextDouble(), ours.NextDouble()); break;
                case 1: Assert.Equal(theirs.Next(0, 100), ours.Next(0, 100)); break;
                case 2: Assert.Equal(theirs.Next(-50, i + 1), ours.Next(-50, i + 1)); break;
                default: Assert.Equal(theirs.Next(int.MinValue, int.MaxValue), ours.Next(int.MinValue, int.MaxValue)); break;
            }
        }
    }

    [Fact]
    public void Carries_on_from_its_saved_state()
    {
        var one = new SimRandom(5);
        for (int i = 0; i < 1000; i++) one.NextDouble();
        var two = new SimRandom(99);
        two.Restore(one.Save());
        for (int i = 0; i < 1000; i++) Assert.Equal(one.Next(0, 1000), two.Next(0, 1000));
    }
}
