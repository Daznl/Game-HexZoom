using HexZoom;

namespace HexZoom.Tests;

/// <summary>ShownWorld keeps what every level shows in arrays. It must always agree with HexWorld's own answers.</summary>
public class ShownWorldTests
{
    /// <summary>Every hex on every level against LandsOn, TerrainAt and GroundAt, and the tops and roofs against the hexes.</summary>
    private static void AssertMatches(HexWorld world, ShownWorld shown)
    {
        Planet planet = world.Planet;
        for (int level = 1; level <= shown.Levels; level++)
        {
            Land[] lands = world.LandsOn(level);
            Assert.Equal(lands.Length, shown.Lands[level].Length);
            for (int n = 0; n < lands.Length; n++)
                Assert.True(lands[n] == shown.LandOf(level, n), $"level {level} hex {n}: {lands[n]} against {shown.LandOf(level, n)}");
            foreach (var (address, cell) in planet.AllAt(level))
            {
                int n = (int)planet.NumberOf(cell);
                Assert.Equal(world.TerrainAt(address), shown.TerrainOf(level, n));
                Ground ground = world.GroundAt(address);
                Assert.Equal(ground, shown.GroundOf(level, n));
                Assert.Equal(ground.Surface, shown.Tops[level][n]);
                Assert.True(shown.Tallest[level] >= ground.Surface, $"level {level}: tallest {shown.Tallest[level]} under {ground.Surface}");
            }
        }
        // Worked out again only where edits changed, the tallest tops are still exactly what working out everything gives.
        Assert.Equal(new ShownWorld(world, shown.Levels).Tallest, shown.Tallest);
        if (shown.Levels < 3) return;
        int[] around = world.Map.Neighbours[2];
        for (int level = 3; level <= shown.Levels; level++)
        {
            int span = level == 3 ? 7 : 49;
            for (int n = 0; n < shown.Tops[level].Length; n++)
            {
                int x = n / span;
                Assert.True(shown.Roofs[x] >= shown.Tops[level][n], $"roof {x} under level {level} hex {n}");
                for (int d = 0; d < 6; d++) Assert.True(shown.Roofs[around[x * 6 + d]] >= shown.Tops[level][n]);
            }
        }
    }

    /// <summary>An edit somewhere random: painted land, or a biome, altitude or high/low, or a name, or taken away.</summary>
    private static (string Address, HexEdit? Edit) RandomEdit(Random dice, HexWorld world, int levels)
    {
        int level = dice.Next(1, levels + 1);
        string address = dice.Next((int)world.Planet.CountAt(1)).ToString();
        if (level > 1) address += "-" + string.Concat(Enumerable.Range(0, level - 1).Select(_ => dice.Next(7)));
        switch (dice.Next(6))
        {
            case 0: return (address, null);
            case 1: return (address, new HexEdit { Land = (Land)dice.Next(16) });
            case 2: return (address, new HexEdit { Biome = (Biome)dice.Next(6) });
            case 3: return (address, new HexEdit { Altitude = (Altitude)dice.Next(3), HighLow = (HighLow)dice.Next(2) });
            case 4: return (address, new HexEdit { Biome = (Biome)dice.Next(6), Land = (Land)dice.Next(16) });
            default: return (address, new HexEdit { Name = "Somewhere" });
        }
    }

    private static void Apply(HexWorld world, (string Address, HexEdit? Edit) change)
    {
        if (change.Edit == null) world.Edits.Remove(change.Address);
        else world.Edits[change.Address] = change.Edit;
    }

    [Theory]
    [InlineData(2, 7)]
    [InlineData(3, 42)]
    public void Matches_the_world_after_random_edits_one_at_a_time(int radius, int seed)
    {
        var world = new HexWorld { Seed = seed, Radius = radius };
        var shown = new ShownWorld(world, 4);
        AssertMatches(world, shown);
        var dice = new Random(seed);
        for (int round = 0; round < 6; round++)
        {
            for (int i = 0; i < 4; i++)
            {
                var change = RandomEdit(dice, world, 4);
                Apply(world, change);
                shown.Update(new[] { change.Address });
            }
            AssertMatches(world, shown);
        }
    }

    [Fact]
    public void Matches_the_world_after_many_edits_at_once_and_when_made_with_edits()
    {
        var world = new HexWorld { Seed = 99, Radius = 3 };
        var shown = new ShownWorld(world, 4);
        var before = new Dictionary<string, HexEdit>(world.Edits);
        var dice = new Random(5);
        for (int i = 0; i < ShownWorld.MostChanges + 20; i++) Apply(world, RandomEdit(dice, world, 4));
        var changed = ShownWorld.Differences(before, world.Edits);
        Assert.True(changed.Count > ShownWorld.MostChanges);
        shown.Update(changed);
        AssertMatches(world, shown);
        AssertMatches(world, new ShownWorld(world, 4));
    }

    [Fact]
    public void Painted_peaks_stand_tall_and_raise_the_roof()
    {
        var world = new HexWorld { Seed = 7, Radius = 3 };
        var shown = new ShownWorld(world, 4);
        int sea = Array.FindIndex(shown.Lands[4], land => land == (byte)Land.DeepWater);
        string address = world.Planet.AddressOf(world.Planet.AllAt(4).ElementAt(0).Cell).ToString();
        foreach (var (a, cell) in world.Planet.AllAt(4))
            if (world.Planet.NumberOf(cell) == sea) address = a.ToString();
        world.Edits[address] = new HexEdit { Land = Land.Peak };
        Assert.Equal(4, shown.Update(new[] { address })); // only level 4 can have changed
        Assert.Equal((byte)Land.Peak, shown.Lands[4][sea]);
        Assert.Equal(4500, shown.Tops[4][sea]);
        Assert.True(shown.Roofs[sea / 49] >= 4500);
        world.Edits.Remove(address);
        shown.Update(new[] { address });
        Assert.Equal(world.Map.Surfaces[4][sea], shown.Tops[4][sea]);
    }

    [Fact]
    public void Fewer_levels_and_bad_addresses_are_fine()
    {
        var world = new HexWorld { Seed = 3, Radius = 2 };
        world.Edits["1-23"] = new HexEdit { Land = Land.Forest };
        world.Edits["1-2345"] = new HexEdit { Land = Land.Peak }; // deeper than shown
        world.Edits["999"] = new HexEdit { Land = Land.Peak }; // no such hex
        world.Edits["x"] = new HexEdit { Land = Land.Peak };
        var shown = new ShownWorld(world, 3);
        Assert.Equal(3, shown.Levels);
        AssertMatches(world, shown);
        shown.Update(new[] { "1-2345", "999", "x" });
        AssertMatches(world, shown);
    }

    [Fact]
    public void Differences_finds_added_removed_and_changed_edits()
    {
        var before = new Dictionary<string, HexEdit>
        {
            ["1"] = new() { Land = Land.Peak }, ["2"] = new() { Name = "A" }, ["3"] = new() { Biome = Biome.Water },
        };
        var after = new Dictionary<string, HexEdit>
        {
            ["1"] = new() { Land = Land.Peak }, ["2"] = new() { Name = "B" }, ["4"] = new() { Land = Land.Sand },
        };
        Assert.Equal(new[] { "2", "3", "4" }, ShownWorld.Differences(before, after).OrderBy(a => a));
    }
}
