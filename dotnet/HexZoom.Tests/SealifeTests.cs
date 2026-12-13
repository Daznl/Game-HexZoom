namespace HexZoom.Tests;

public class SealifeTests
{
    [Theory]
    [InlineData(42)]
    [InlineData(7)]
    public void Reefs_and_fish_live_only_in_water_that_suits_them(int seed)
    {
        var map = new WorldMap(seed, new Planet(10));
        Land[] lands = map.Lands[Sealife.Level];
        WaterKind[] waters = map.Waters[Sealife.Level];
        int[] fish = map.Fish;
        bool[] reefs = map.Reefs;
        for (int n = 0; n < lands.Length; n++)
        {
            bool wet = lands[n] <= Land.ShallowWater;
            if (reefs[n])
            {
                Assert.True(lands[n] == Land.ShallowWater && waters[n] == WaterKind.Ocean);
                Assert.True(map.Temperatures[Sealife.Level][n] >= 210);
                Assert.True((fish[n] & 1 << (int)FishKind.ReefFish) != 0);
            }
            if (fish[n] == 0) continue;
            // In the sea or a lake, or else on land with a river, and there only the kinds of fresh water.
            if (wet) continue;
            Assert.NotEqual(0, map.Rivers[Sealife.Level][n]);
            for (int kind = 0; kind < Sealife.Kinds; kind++)
                if ((fish[n] & 1 << kind) != 0) Assert.True(kind == (int)FishKind.Salmon || Sealife.Fresh((FishKind)kind));
        }
        Assert.Contains(fish, f => f != 0);
        var again = Sealife.Live(map, seed);
        Assert.Equal(fish, again.Fish);
        Assert.Equal(reefs, again.Reefs);
    }
}
