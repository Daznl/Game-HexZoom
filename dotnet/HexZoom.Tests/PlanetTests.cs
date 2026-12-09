using System.Numerics;
using HexZoom.Cli;

namespace HexZoom.Tests;

public class PlanetTests
{
    public static TheoryData<int> Radii => [1, 2, 3, 5];

    private static HexAddress At(string text) => HexAddress.TryParse(text, out var a) ? a! : throw new ArgumentException(text);

    [Fact]
    public void Every_hex_belongs_to_exactly_one_flower()
    {
        foreach (Hex hex in default(Hex).Within(60))
        {
            Assert.Equal(hex, hex.Parent.Child(hex.Petal));
            for (int petal = 0; petal < 7; petal++) Assert.Equal(hex, hex.Child(petal).Parent);
        }
    }

    [Theory, MemberData(nameof(Radii))]
    public void Every_hex_is_the_same_size_with_six_neighbours(int radius)
    {
        var planet = new Planet(radius);
        for (int level = 1; level <= 3; level++)
        {
            var all = planet.AllAt(level).Select(h => h.Cell).ToHashSet();
            Assert.Equal(planet.CountAt(level), all.Count);
            double step = Math.Pow(7, -(level - 1) / 2.0);
            foreach (PlanetCell cell in all)
            {
                var around = planet.Neighbors(cell).ToList();
                Assert.Equal(6, around.Distinct().Count());
                Assert.All(around, n => Assert.True(all.Contains(n) && n != cell && planet.Neighbors(n).Contains(cell)));
                // Really identical: every neighbour is exactly one step away, even across the joined edges.
                Assert.All(around, n => Assert.Equal(step, planet.Way(planet.Position(cell), planet.Position(n)).Magnitude, 9));
                Assert.All(around, n => Assert.Equal(1, planet.Distance(cell, n)));
            }
        }
    }

    [Theory, MemberData(nameof(Radii))]
    public void Parents_children_addresses_and_positions_agree(int radius)
    {
        var planet = new Planet(radius);
        foreach (var (address, cell) in planet.AllAt(3))
        {
            Assert.Equal(cell, planet.Find(address));
            Assert.Equal(address, planet.AddressOf(cell));
            Assert.Equal(cell, planet.At(3, planet.Position(cell)));
            Assert.Equal(cell, planet.Wrap(3, cell.Hex));
            for (int petal = 0; petal < 7; petal++) Assert.Equal(cell, planet.Parent(planet.Child(cell, petal)));
        }
    }

    [Fact]
    public void Going_straight_on_brings_you_back()
    {
        var planet = new Planet(5);
        foreach (int level in new[] { 1, 2, 3, 4 })
            foreach (HexDirection direction in Enum.GetValues<HexDirection>())
            {
                PlanetCell start = planet.At(level, new Complex(1.3, 2.1)), here = start;
                int steps = 0;
                do here = planet.Wrap(level, here.Hex.Neighbor(direction)); while (++steps < 100_000 && here != start);
                Assert.Equal(start, here);
            }
    }

    [Fact]
    public void Distance_is_the_fewest_steps()
    {
        var planet = new Planet(2);
        PlanetCell start = planet.Find(At("18-3"))!.Value;
        var steps = new Dictionary<PlanetCell, int> { [start] = 0 };
        var queue = new Queue<PlanetCell>([start]);
        while (queue.TryDequeue(out PlanetCell here))
            foreach (PlanetCell next in planet.Neighbors(here))
                if (steps.TryAdd(next, steps[here] + 1)) queue.Enqueue(next);
        Assert.All(steps, s => Assert.Equal(s.Value, planet.Distance(start, s.Key)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("-3")]
    [InlineData("8-")]
    [InlineData("8-7")]
    [InlineData("x")]
    [InlineData("8-3-4")]
    [InlineData("8-00000000")]
    public void Bad_addresses_are_refused(string text) => Assert.False(HexAddress.TryParse(text, out _));
}

public class WorldTests
{
    private static HexAddress At(string text) => HexAddress.TryParse(text, out var a) ? a! : throw new ArgumentException(text);
    private static IEnumerable<HexAddress> Inside(HexWorld world, string address, int depth) =>
        world.Planet.Descendants(At(address), depth).Select(d => d.Address);

    [Fact]
    public void Same_seed_same_world_and_different_seed_different_world()
    {
        static List<Land> Lands(int seed)
        {
            var world = new HexWorld { Seed = seed };
            return world.Planet.AllAt(4).Select(h => world.TerrainAt(h.Address).Land).ToList();
        }
        Assert.Equal(Lands(1), Lands(1));
        Assert.NotEqual(Lands(1), Lands(2));
    }

    [Fact]
    public void Land_follows_the_weights()
    {
        var world = new HexWorld();
        for (int root = 0; root < world.Planet.CountAt(1); root++)
            world.Edits[root.ToString()] = new HexEdit { Biome = Biome.Mountain, Altitude = Altitude.High, HighLow = HighLow.High };
        var all = world.Planet.AllAt(4).Select(h => world.TerrainAt(h.Address).Land).ToList();
        Assert.InRange(all.Count(l => l == Land.Peak) / (double)all.Count, 0.47, 0.53);
        Assert.InRange(all.Count(l => l == Land.IceCap) / (double)all.Count, 0.47, 0.53);
    }

    [Fact]
    public void The_world_has_seas_mountains_rivers_lakes_and_resources()
    {
        var world = new HexWorld { Radius = 20, Seed = 5 };
        WorldMap map = world.Map;
        int sim = WorldMap.SimLevel;
        WaterKind[] waters = map.Waters[sim];
        Assert.InRange(waters.Count(w => w == WaterKind.Ocean) / (double)waters.Length, 0.55, 0.75);
        Assert.Contains(WaterKind.Lake, waters);
        Assert.Contains(Land.Peak, map.Lands[sim]);
        Assert.Contains(Land.Mountain, map.Lands[sim]);
        Assert.Contains(Land.Forest, map.Lands[sim]);
        Assert.True(map.Resources[sim].Distinct().Count() >= 8);
        Assert.True(map.Heights[sim].Max() > 4000 && map.Heights[sim].Min() < -4000);
        // The land on every level matches what TerrainAt says, with no edits.
        for (int level = 1; level <= 3; level++)
        {
            Land[] lands = world.LandsOn(level);
            Assert.Equal(map.Lands[level], lands);
        }
        // Sea is water (or ice, frozen over), land isn't, on every level.
        for (int level = 1; level <= WorldMap.Deepest; level++)
            for (int n = 0; n < map.Lands[level].Length; n++)
            {
                bool wet = map.Waters[level][n] is WaterKind.Ocean or WaterKind.Lake;
                Land land = map.Lands[level][n];
                Assert.True(wet ? land <= Land.ShallowWater || land == Land.IceCap : land > Land.ShallowWater);
            }
    }

    [Fact]
    public void The_sun_makes_hot_tropics_and_cold_poles()
    {
        var world = new HexWorld { Radius = 20, Seed = 5 };
        WorldMap map = world.Map;
        int sim = WorldMap.SimLevel;
        int[] latitudes = map.Latitudes;
        double Average(Func<int, bool> where, Func<int, int> what) =>
            Enumerable.Range(0, latitudes.Length).Where(where).Select(what).DefaultIfEmpty(0).Average();
        bool Tropics(int c) => Math.Abs(latitudes[c]) < 150;
        bool Polar(int c) => Math.Abs(latitudes[c]) > 700;
        bool Ocean(int c) => map.Waters[sim][c] == WaterKind.Ocean;
        Assert.True(Average(c => Tropics(c) && Ocean(c), c => map.Temperatures[sim][c]) > 240);
        Assert.True(Average(c => Polar(c) && Ocean(c), c => map.Temperatures[sim][c]) < -100);
        // Sea ice near the poles and none in the tropics; jungle only in the warm belts.
        Assert.Contains(Enumerable.Range(0, latitudes.Length), c => Polar(c) && Ocean(c) && map.Lands[sim][c] == Land.IceCap);
        Assert.DoesNotContain(Enumerable.Range(0, latitudes.Length), c => Tropics(c) && Ocean(c) && map.Lands[sim][c] == Land.IceCap);
        Assert.DoesNotContain(Enumerable.Range(0, latitudes.Length), c => Math.Abs(latitudes[c]) > 450 && map.Lands[sim][c] == Land.Jungle);
        // The rising air at the equator rains more than the sinking air round 25 degrees.
        bool Dry(int c) => map.Waters[sim][c] == WaterKind.None;
        Assert.True(Average(c => Tropics(c) && Dry(c), c => map.Rains[sim][c])
            > 2 * Average(c => Dry(c) && Math.Abs(latitudes[c]) is >= 200 and < 350, c => map.Rains[sim][c]));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(20)]
    public void Turns_match_on_every_level_and_wrap_round(int radius)
    {
        var planet = new Planet(radius);
        for (int axis = 0; axis < 2; axis++)
            for (int level = 1; level <= 4; level++)
            {
                int[] turns = planet.TurnsOn(level, axis);
                long count = planet.CountAt(level);
                foreach (var (_, cell) in planet.AllAt(level).Where((_, i) => i % 7 == 0))
                {
                    Assert.Equal(planet.TurnOf(cell, axis), turns[planet.NumberOf(cell)]);
                    // Neighbours are never far apart, even across the map's edges.
                    foreach (PlanetCell next in planet.Neighbors(cell))
                    {
                        long apart = Math.Abs(planet.TurnOf(next, axis) - planet.TurnOf(cell, axis));
                        Assert.True(Math.Min(apart, count - apart) * 4 * radius <= count * 3, $"{cell.Hex} to {next.Hex}");
                    }
                }
            }
    }

    [Theory]
    [InlineData(5, 3)]
    [InlineData(20, 5)]
    [InlineData(20, 42)]
    public void There_is_one_north_pole_and_one_south_pole(int radius, int seed)
    {
        var world = new HexWorld { Radius = radius, Seed = seed };
        WorldMap map = world.Map;
        int[] latitudes = map.Latitudes, nb = map.Neighbours[WorldMap.SimLevel];
        Assert.True(latitudes.Max() >= 890 && latitudes.Min() <= -890);
        // Half the planet is north, and the caps are as small as on a ball: 1 - sin(60) of each half is beyond 60 degrees.
        Assert.InRange(latitudes.Count(l => l > 0) / (double)latitudes.Length, 0.49, 0.51);
        Assert.InRange(latitudes.Count(l => l > 600) / (double)latitudes.Length, 0.06, 0.075);
        // Each polar cap is one patch, not a strip broken into pieces or a ring round the planet.
        foreach (int pole in new[] { 1, -1 })
        {
            bool Cap(int c) => latitudes[c] * pole > 600;
            var seen = new HashSet<int> { Enumerable.Range(0, latitudes.Length).First(Cap) };
            var queue = new Queue<int>(seen);
            while (queue.Count > 0)
            {
                int c = queue.Dequeue();
                for (int d = 0; d < 6; d++)
                    if (Cap(nb[c * 6 + d]) && seen.Add(nb[c * 6 + d])) queue.Enqueue(nb[c * 6 + d]);
            }
            Assert.Equal(latitudes.Count(l => l * pole > 600), seen.Count);
        }
        // Latitude changes smoothly from hex to hex.
        if (radius >= 20)
            for (int c = 0; c < latitudes.Length; c++)
                for (int d = 0; d < 6; d++)
                    Assert.True(Math.Abs(latitudes[c] - latitudes[nb[c * 6 + d]]) <= 120, $"{c}: {latitudes[c]} next to {latitudes[nb[c * 6 + d]]}");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    public void Neighbour_tables_match_the_planet(int radius)
    {
        var planet = new Planet(radius);
        int[][] tables = planet.NeighbourTables(4);
        for (int level = 1; level <= 4; level++)
            foreach (var (_, cell) in planet.AllAt(level).Where((_, i) => i % 13 == 0))
            {
                long n = planet.NumberOf(cell);
                var expected = planet.Neighbors(cell).Select(planet.NumberOf).ToArray();
                Assert.Equal(expected, Enumerable.Range(0, 6).Select(d => (long)tables[level][n * 6 + d]).ToArray());
            }
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(20, 42)]
    public void Rivers_run_downhill_and_join_up(int radius, int seed)
    {
        WorldMap map = new HexWorld { Radius = radius, Seed = seed }.Map;
        int sim = WorldMap.SimLevel;
        int[] down = map.Downstream;
        int[] surfaces = map.Surfaces[sim];
        int rivers = 0;
        for (int c = 0; c < down.Length; c++)
        {
            if (down[c] < 0) continue;
            rivers++;
            // Each river runs downhill (or along the flat) until it reaches water, or a lake basin where it's used up.
            int at = c;
            for (int steps = 0; down[at] >= 0; steps++)
            {
                Assert.True(steps < down.Length, "a river goes round in circles");
                if (map.Waters[sim][at] == WaterKind.None) Assert.True(surfaces[down[at]] <= surfaces[at], $"{at} flows uphill");
                at = down[at];
            }
            Assert.True(map.Waters[sim][at] != WaterKind.None || map.Rivers[sim][at] != 0);
        }
        Assert.True(rivers > 0);
        // Every river side on every level meets the same side of the hex next door.
        for (int level = 1; level <= WorldMap.Deepest; level++)
        {
            int[] nb = map.Neighbours[level];
            byte[] sides = map.Rivers[level];
            for (int n = 0; n < sides.Length; n++)
                for (int d = 0; d < 6; d++)
                    if ((sides[n] & 1 << d) != 0) Assert.True((sides[nb[n * 6 + d]] & 1 << (d + 3) % 6) != 0, $"level {level} hex {n}");
        }
    }

    [Fact]
    public void Smoothing_joins_lone_hexes_leaves_edits_alone_and_matches_hex_by_hex()
    {
        var world = new HexWorld { Seed = 7, Levels = 5 };
        world.Edits["3"] = new HexEdit { Biome = Biome.Water };
        world.Edits["5-1"] = new HexEdit { Land = Land.Peak };
        world.Edits["5-123"] = new HexEdit { Land = Land.Forest };
        Planet planet = world.Planet;
        Land[] lands = world.LandsOn(4);

        // The whole-level answer and the hex-by-hex answer agree.
        foreach (var (address, cell) in planet.AllAt(4))
            Assert.Equal(lands[planet.NumberOf(cell)], world.TerrainAt(address).Land);
        Land[] five = world.LandsOn(5);
        foreach (var (address, cell) in planet.AllAt(5).Where((_, i) => i % 97 == 0))
            Assert.Equal(five[planet.NumberOf(cell)], world.TerrainAt(address).Land);

        // Painted hexes stay as painted, even a lone one.
        Assert.Equal(Land.Forest, world.TerrainAt(At("5-123")).Land);
        Assert.All(Inside(world, "5-1", 2).Where(a => a.ToString() != "5-123"), a => Assert.Equal(Land.Peak, world.TerrainAt(a).Land));

        // Inside the biome edit, few hexes are left almost alone among neighbours that agree on something else.
        int lone = 0;
        foreach (var (_, cell) in planet.AllAt(4).Where(h => h.Address.Root == 3))
        {
            Land own = lands[planet.NumberOf(cell)];
            var around = planet.Neighbors(cell).Select(n => lands[planet.NumberOf(n)]).ToList();
            if (around.Count(l => l == own) <= 1 && around.GroupBy(l => l).Max(g => g.Count()) >= 3) lone++;
        }
        Assert.True(lone < 343 / 50, $"{lone} lone hexes");
    }

    [Fact]
    public void Numbers_count_children_in_petal_order()
    {
        var planet = new Planet(4);
        for (int level = 1; level <= 3; level++)
        {
            long expected = 0;
            foreach (var (_, cell) in planet.AllAt(level)) Assert.Equal(expected++, planet.NumberOf(cell));
        }
    }

    [Fact]
    public void Edits_reach_everything_inside_and_the_deepest_wins()
    {
        var world = new HexWorld { Levels = 6 };
        world.Edits["8"] = new HexEdit { Biome = Biome.Water };
        world.Edits["8-2"] = new HexEdit { Land = Land.Peak };
        world.Edits["8-21"] = new HexEdit { Biome = Biome.Desert, Altitude = Altitude.Low };
        Assert.All(Inside(world, "8-1", 2), a => Assert.True(world.TerrainAt(a).Land <= Land.ShallowWater));
        Assert.All(Inside(world, "8-20", 2), a => Assert.Equal(Land.Peak, world.TerrainAt(a).Land));
        Assert.All(Inside(world, "8-21", 2), a => Assert.True(world.TerrainAt(a).Land is Land.Sand or Land.Dunes or Land.LowLand));
        Assert.Equal(world.TerrainAt(At("5-123")).Land, world.TerrainAt(At("5-12345")).Land);
    }

    [Fact]
    public void Paths_are_connected_stay_dry_and_take_the_short_way_round()
    {
        var world = new HexWorld();
        Planet planet = world.Planet;
        for (int root = 0; root < 91; root++) world.Edits[root.ToString()] = new HexEdit { Land = Land.Land };
        // Far east to far west: straight over the joined edge, rather than all the way back across.
        HexAddress east = planet.AddressOf(planet.At(3, new Complex(4.5, 0))), west = planet.AddressOf(planet.At(3, new Complex(-4.5, 0)));
        HexPath direct = Pathfinder.Find(world, east, west, Travel.Walk)!;
        Assert.Equal(direct.Cost, direct.Steps.Count - 1);
        Assert.Equal(direct.Cost, planet.Distance(planet.Find(east)!.Value, planet.Find(west)!.Value));
        Assert.True(direct.Cost < 9 * 7 * 0.75);

        // Flood something on the way and it has to go round.
        int flooded = direct.Steps[direct.Steps.Count / 2].Root;
        world.Edits[flooded.ToString()] = new HexEdit { Land = Land.DeepWater };
        HexPath dry = Pathfinder.Find(world, east, west, Travel.Walk)!;
        Assert.DoesNotContain(dry.Steps, s => s.Root == flooded);
        Assert.True(dry.Cost >= direct.Cost);
        Assert.All(dry.Steps.Zip(dry.Steps.Skip(1)), p => Assert.Contains(planet.Find(p.Second)!.Value, planet.Neighbors(planet.Find(p.First)!.Value)));
    }

    [Fact]
    public void Routes_are_the_cheapest_possible()
    {
        // Compare against a search with no shortcuts.
        var world = new HexWorld { Seed = 3 };
        Planet planet = world.Planet;
        PlanetCell start = planet.Find(At("8-00"))!.Value;
        var cost = new Dictionary<PlanetCell, int> { [start] = 0 };
        var queue = new PriorityQueue<PlanetCell, int>();
        queue.Enqueue(start, 0);
        while (queue.TryDequeue(out PlanetCell here, out int spent))
        {
            if (spent > cost[here]) continue;
            foreach (PlanetCell next in planet.Neighbors(here))
                if (Pathfinder.CostToEnter(world.TerrainAt(next).Land, Travel.Walk) is { } step && spent + step < cost.GetValueOrDefault(next, int.MaxValue))
                    queue.Enqueue(next, cost[next] = spent + step);
        }
        foreach (string end in new[] { "20-00", "41-00", "15-33", "30-15", "3-21" })
        {
            PlanetCell goal = planet.Find(At(end))!.Value;
            Assert.Equal(cost.TryGetValue(goal, out int c) ? c : null, Pathfinder.Find(world, At("8-00"), At(end), Travel.Walk)?.Cost);
        }
    }

    [Fact]
    public void An_island_cannot_be_walked_off()
    {
        var world = new HexWorld();
        for (int root = 0; root < 91; root++) world.Edits[root.ToString()] = new HexEdit { Land = Land.Land };
        foreach (PlanetCell next in world.Planet.Neighbors(world.Planet.Find(At("0"))!.Value))
            world.Edits[world.Planet.AddressOf(next).ToString()] = new HexEdit { Land = Land.DeepWater };
        Assert.Null(Pathfinder.Find(world, At("0-00"), At("60-00"), Travel.Walk));
    }
}

public class CommandTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("hexzoom").FullName;
    private string World => Path.Combine(_folder, "w.json");
    public void Dispose() => Directory.Delete(_folder, true);
    private string Run(params string[] args) => Program.Run([.. args, "--world", World]);

    [Fact]
    public void Edits_are_saved_and_can_be_cleared()
    {
        Run("new", "--seed", "7");
        string before = Run("look", "9-364");
        Run("set", "9-364", "land=Peak", "name=Watchtower", "note=Seen from afar");
        Assert.Contains("\"Watchtower\"", Run("look", "9-364"));
        Assert.Contains("Terrain: Peak", Run("look", "9-364"));
        Assert.Contains("9-364", Run("find", "watch"));
        Run("set", "9-364", "name=", "note=");
        Assert.DoesNotContain("Watchtower", Run("info"));
        Run("clear", "9-364");
        Assert.Equal(before, Run("look", "9-364"));
    }

    [Fact]
    public void Every_command_works_on_a_fresh_world()
    {
        Run("new", "--seed", "7");
        Run("info");
        foreach (string a in new[] { "0", "0-1", "41-00", "90-666" }) Run("look", a);
        Assert.StartsWith("0  level 1", Run("at", "0.1", "-0.2", "--level", "1"));
        Run("at", "-30", "-12");
        Run("map");
        Run("map", "--level", "1", "--show", "id");
        foreach (string show in new[] { "land", "id", "region" }) Run("map", "0-00", "--radius", "4", "--show", show);
        Assert.Equal(1261, Run("list").Trim().Split('\n').Length);
        Run("find", "Water");
        Run("find", "Water", "--near", "0");
        Run("path", "0-000", "0-000");
        Run("path", "0-000", "41-000", "--by", "fly");
        string png = Path.Combine(_folder, "a.png");
        Run("render", "--out", png, "--size", "64");
        Run("render", "0", "--out", png, "--size", "64");
        Run("render", "9-36", "--out", png, "--size", "64", "--radius", "3");
        Assert.Equal(0x89, File.ReadAllBytes(png)[0]);
    }

    [Fact]
    public void Older_worlds_still_open()
    {
        File.WriteAllText(World, """{ "Seed": 42, "Radius": 3, "Levels": 4, "Edits": { "4-000": { "Name": "Greenhollow" } } }""");
        Assert.Contains("Greenhollow", Run("look", "4-000"));
        File.WriteAllText(World, """{ "Seed": 42, "Size": 3, "Levels": 4, "Edits": { "4-000": { "Name": "Greenhollow" } } }""");
        Assert.Contains("Greenhollow", Run("look", "4-000"));
    }

    [Fact]
    public void Mistakes_get_a_message_and_change_nothing()
    {
        Assert.Throws<UsageException>(() => Run("info"));
        Run("new", "--seed", "7");
        string saved = File.ReadAllText(World);
        Assert.Throws<UsageException>(() => Run("new"));
        Assert.Throws<UsageException>(() => Run("look", "1261"));
        Assert.Throws<UsageException>(() => Run("look", "0-0000"));
        Assert.Throws<UsageException>(() => Run("at", "x", "0"));
        Assert.Throws<UsageException>(() => Run("set", "0", "land=Lava"));
        Assert.Throws<UsageException>(() => Run("set", "0", "land=3"));
        Assert.Throws<UsageException>(() => Run("map", "0", "--wat", "1"));
        Assert.Throws<UsageException>(() => Run("path", "0", "0-1"));
        Assert.Equal(saved, File.ReadAllText(World));
    }
}
