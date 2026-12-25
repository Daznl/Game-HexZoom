using System;
using System.Linq;
using Xunit;
using static MapData;

// Slopes, towns and gold as they are in real life (decisions 286-288).
public class RealLifeTests
{
    [Fact]
    public void A_slope_makes_a_walk_longer_up_or_down_and_level_ground_does_not()
    {
        Assert.Equal(1f, Tracks.SlopeFactor(0), 4);
        Assert.Equal(Tracks.SlopeFactor(150), Tracks.SlopeFactor(-150), 4);
        for (int climb = 25; climb <= Roads.MaxWalk; climb += 25) Assert.True(Tracks.SlopeFactor(climb) > Tracks.SlopeFactor(climb - 25));
        Assert.InRange(Tracks.SlopeFactor(60), 1.05f, 1.2f);
        Assert.InRange(Tracks.SlopeFactor(Roads.MaxWalk), 1.9f, 2.2f);
    }

    [Fact]
    public void Gold_wears_away_and_is_buried_a_little_every_year()
    {
        var f = new LandFixture();
        f.At(5, 0);
        f.Town.Store.Precious = 1000;
        Settlements.Measure(f.Race);
        Assert.Equal(980, f.Town.Store.Precious);
        f.At(5, 1);
        Settlements.Measure(f.Race);
        Assert.Equal(980, f.Town.Store.Precious);
    }

    [Fact]
    public void Two_people_empty_a_middling_gold_deposit_by_hand_in_two_to_fifteen_years()
    {
        var block = new Block { hasPrecious = true };
        block.resourcesAmount[7] = 40;
        double held = Land.Untouched(block, 0, 0).PreciousFull;
        Assert.InRange(held / (2 * 360), 2, 15); // each brings in 1 a day
    }
}
