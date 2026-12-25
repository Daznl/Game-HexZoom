using System;
using System.Collections.Generic;
using System.Linq;
using HexZoom;
using SimPlanet;
using Xunit;

// The hex planet's grid (sim/Planet/HexGrid.cs): every question IGrid asks, on small planets checked tile by tile
// against a breadth-first search over the neighbour table, and on the real radius 30 planet by sampling.
public class HexGridTests
{
    private static readonly HexGrid Small = new HexGrid(new Planet(3));   // 1,813 tiles
    private static readonly HexGrid Tiny = new HexGrid(new Planet(2));    // 931 tiles
    private static readonly HexGrid Big = new HexGrid(new Planet(30));    // 136,759 tiles

    private static (int x, int y) T(HexGrid g, int n) => g.TileAt(n);

    // Distance from one tile to all others, by walking neighbour to neighbour: the oracle.
    private static int[] Bfs(HexGrid g, int from)
    {
        var distance = new int[g.Count];
        Array.Fill(distance, -1);
        distance[from] = 0;
        var queue = new Queue<int>();
        queue.Enqueue(from);
        while (queue.Count > 0)
        {
            int at = queue.Dequeue();
            for (int side = 0; side < 6; side++)
            {
                int next = g.NeighbourNumber(at, side);
                if (distance[next] >= 0) continue;
                distance[next] = distance[at] + 1;
                queue.Enqueue(next);
            }
        }
        return distance;
    }

    private static IEnumerable<int> Sample(HexGrid g, int count, int seed)
    {
        var random = new Random(seed);
        for (int i = 0; i < count; i++) yield return random.Next(g.Count);
    }

    private static Hex HexOf(Planet planet, int number)
    {
        // The level 3 hex with that number: its level 1 root by spiral index, then its two petals.
        int root = number / 49, a = number / 7 % 7, b = number % 7;
        return Hex.FromSpiralIndex(root).Child(a).Child(b);
    }

    // ---- Places ----

    [Fact]
    public void One_tile_per_level_3_hex_numbered_as_the_planet_numbers_them()
    {
        Assert.Equal(136_759, Big.Count);
        Assert.Equal(1_813, Small.Count);
        var planet = new Planet(3);
        foreach (var (address, cell) in planet.AllAt(3))
        {
            int n = (int)planet.NumberOf(cell);
            // Its neighbours, by the planet's own wrapping, are the grid's, side by side.
            var expected = planet.Neighbors(cell).Select(c => (int)planet.NumberOf(c)).ToArray();
            var (x, y) = Small.TileAt(n);
            var got = Enumerable.Range(0, 6).Select(s => { var (nx, ny) = Small.Neighbour(x, y, s); return Small.Index(nx, ny); }).ToArray();
            Assert.Equal(expected, got);
        }
    }

    [Fact]
    public void Tiles_have_stable_numbers_and_two_numbers_as_the_textures_keep_them()
    {
        for (int n = 0; n < Big.Count; n += 7)
        {
            var (x, y) = Big.TileAt(n);
            Assert.Equal((n % 2048, n / 2048), (x, y));
            Assert.True(Big.Contains(x, y));
            Assert.Equal(n, Big.Index(x, y));
        }
        Assert.False(Big.Contains(-1, 0));
        Assert.False(Big.Contains(2048, 0));
        Assert.False(Big.Contains(0, -1));
        var (lastX, lastY) = Big.TileAt(Big.Count - 1);
        Assert.True(Big.Contains(lastX, lastY));
        Assert.False(Big.Contains(lastX + 1, lastY));
        Assert.False(Big.Contains(0, lastY + 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Big.Index(2048, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Big.TileAt(Big.Count));
        Assert.Throws<ArgumentOutOfRangeException>(() => Big.TileAt(-1));
    }

    // ---- Neighbours and walking round ----

    [Fact]
    public void Every_tile_has_6_neighbours_and_each_side_leads_back_by_its_opposite()
    {
        Assert.Equal(6, Big.Sides);
        for (int n = 0; n < Big.Count; n += 13)
        {
            var (x, y) = T(Big, n);
            var around = Big.Neighbours(x, y).ToList();
            Assert.Equal(6, around.Count);
            Assert.Equal(6, around.Distinct().Count());
            Assert.Equal(around, Big.Touching(x, y).ToList());
            for (int side = 0; side < 6; side++)
            {
                var (nx, ny) = Big.Neighbour(x, y, side);
                Assert.Equal(around[side], (nx, ny));
                Assert.Equal((x, y), Big.Neighbour(nx, ny, Big.Opposite(side)));
                Assert.Equal(side, Big.SideTo(x, y, nx, ny));
                Assert.Equal(1, Big.Steps(x, y, nx, ny));
            }
            Assert.Equal(-1, Big.SideTo(x, y, x, y));
        }
        Assert.Equal(3, Big.Opposite(0));
        Assert.Equal(0, Big.Opposite(3));
    }

    [Fact]
    public void A_walk_round_the_planet_comes_home()
    {
        foreach (HexGrid grid in new[] { Tiny, Small })
        {
            for (int side = 0; side < 6; side++)
            {
                foreach (int start in new[] { 0, grid.Count / 2, grid.Count - 1 })
                {
                    var (sx, sy) = T(grid, start);
                    var (x, y) = (sx, sy);
                    var visited = new HashSet<(int, int)>();
                    int steps = 0;
                    do
                    {
                        Assert.True(visited.Add((x, y)), "walked into a tile it had been on before reaching home");
                        (x, y) = grid.Neighbour(x, y, side);
                        steps++;
                        Assert.True(steps <= grid.Count, "never got home");
                    } while ((x, y) != (sx, sy));
                    // It crossed the joined edge on the way, and the way back by the opposite side is as long.
                    Assert.True(steps > 1);
                    (x, y) = (sx, sy);
                    for (int i = 0; i < steps; i++) (x, y) = grid.Neighbour(x, y, grid.Opposite(side));
                    Assert.Equal((sx, sy), (x, y));
                }
            }
        }
    }

    [Fact]
    public void Walking_out_and_back_across_the_joined_edge_on_the_real_planet_comes_home()
    {
        // 200 steps in any direction go well past the planet's edge (it is about 125 level 3 hexes across).
        foreach (int start in Sample(Big, 30, 1))
        {
            for (int side = 0; side < 6; side++)
            {
                var (x, y) = T(Big, start);
                var there = (x, y);
                for (int i = 0; i < 200; i++) there = Big.Neighbour(there.x, there.y, side);
                var back = there;
                for (int i = 0; i < 200; i++) back = Big.Neighbour(back.x, back.y, Big.Opposite(side));
                Assert.Equal((x, y), back);
            }
        }
    }

    [Fact]
    public void Walking_round_a_hexagon_of_sides_comes_home()
    {
        // k steps along each of the 6 turning directions closes a loop, wrapped or not.
        foreach (int start in Sample(Big, 20, 2))
        {
            foreach (int k in new[] { 1, 5, 40, 90 })
            {
                var (x, y) = T(Big, start);
                var at = (x, y);
                for (int side = 0; side < 6; side++)
                    for (int i = 0; i < k; i++) at = Big.Neighbour(at.x, at.y, (side + 2) % 6);
                // Going k NW, k W, k SW, k SE, k E, k NE returns to where it began, over any joins.
                Assert.Equal((x, y), at);
            }
        }
    }

    // ---- How far apart ----

    [Fact]
    public void Steps_are_the_true_walking_distance_on_small_planets_and_the_same_both_ways()
    {
        foreach (HexGrid grid in new[] { Tiny, Small })
        {
            var distances = new int[grid.Count][];
            for (int a = 0; a < grid.Count; a++)
            {
                int[] oracle = Bfs(grid, a);
                var (ax, ay) = T(grid, a);
                for (int b = 0; b < grid.Count; b++)
                {
                    var (bx, by) = T(grid, b);
                    Assert.True(oracle[b] == grid.Steps(ax, ay, bx, by), $"{a} to {b}: {oracle[b]} steps, grid says {grid.Steps(ax, ay, bx, by)}");
                }
                if (a % 29 == 0)
                    foreach (int b in Sample(grid, 40, a))
                    {
                        var (bx, by) = T(grid, b);
                        Assert.Equal(grid.Steps(ax, ay, bx, by), grid.Steps(bx, by, ax, ay));
                        Assert.Equal(grid.Box(ax, ay, bx, by), grid.Steps(ax, ay, bx, by));
                        Assert.Equal(grid.Straight(ax, ay, bx, by), grid.Straight(bx, by, ax, ay));
                    }
            }
        }
    }

    [Fact]
    public void Distances_on_the_real_planet_are_symmetric_and_not_longer_than_steps()
    {
        var random = new Random(3);
        for (int i = 0; i < 4000; i++)
        {
            int a = random.Next(Big.Count), b = random.Next(Big.Count);
            var (ax, ay) = T(Big, a);
            var (bx, by) = T(Big, b);
            int steps = Big.Steps(ax, ay, bx, by);
            Assert.Equal(steps, Big.Steps(bx, by, ax, ay));
            Assert.Equal(steps, Big.Box(ax, ay, bx, by));
            float straight = Big.Straight(ax, ay, bx, by);
            Assert.Equal(straight, Big.Straight(bx, by, ax, ay));
            // The straight line is never longer than the steps, and never less than 0.866 of them.
            Assert.True(straight <= steps + 1e-3f);
            Assert.True(straight >= steps * 0.866f - 1e-3f);
        }
    }

    // ---- Within reach ----

    [Fact]
    public void Every_reach_has_the_right_number_of_hexes_in_the_right_order()
    {
        foreach (int start in Sample(Big, 25, 4))
        {
            var (x, y) = T(Big, start);
            for (int reach = 0; reach <= 8; reach++)
            {
                var within = Big.Within(x, y, reach).ToList();
                Assert.Equal(3 * reach * (reach + 1) + 1, within.Count);
                Assert.Equal(within.Count, within.Distinct().Count());
                Assert.Equal((x, y), within[0]); // the middle first, then ring by ring
                Assert.All(within, t => Assert.True(Big.Steps(x, y, t.x, t.y) <= reach));
                var ring = Big.Ring(x, y, reach).ToList();
                Assert.Equal(reach == 0 ? 1 : 6 * reach, ring.Count);
                Assert.Equal(ring.Count, ring.Distinct().Count());
                Assert.All(ring, t => Assert.Equal(reach, Big.Steps(x, y, t.x, t.y)));
                Assert.Equal(within.Skip(reach == 0 ? 0 : 3 * (reach - 1) * reach + 1), ring);
            }
            Assert.Equal(37, Big.WithinCircle(x, y, 3).Count());
            Assert.Equal(37, Big.WithinBox(x, y, 3).Count());
            // the square map's disc of radius 3 (dx*dx + dy*dy <= 12) holds 37 as well
            Assert.Equal(7, Big.Within(x, y, 1).Count());
            Assert.Equal(19, Big.Within(x, y, 2).Count());
        }
    }

    [Fact]
    public void Reach_on_a_small_planet_counts_each_tile_once_even_past_half_way_round()
    {
        foreach (HexGrid grid in new[] { Tiny, Small })
        {
            foreach (int start in new[] { 0, grid.Count / 3, grid.Count - 1 })
            {
                var (x, y) = T(grid, start);
                int[] oracle = Bfs(grid, start);
                int farthest = oracle.Max();
                for (int reach = 0; reach <= farthest + 3; reach++)
                {
                    var within = grid.Within(x, y, reach).ToList();
                    Assert.Equal(oracle.Count(d => d <= reach), within.Count);
                    Assert.Equal(within.Count, within.Distinct().Count());
                    Assert.Equal(reach == 0 ? 1 : oracle.Count(d => d == reach), grid.Ring(x, y, reach).Count());
                }
            }
        }
    }

    // ---- Going places ----

    [Fact]
    public void Each_step_towards_a_tile_gets_one_step_nearer_even_across_the_joined_edges()
    {
        foreach (HexGrid grid in new[] { Tiny, Small })
        {
            for (int a = 0; a < grid.Count; a += 3)
                for (int b = 0; b < grid.Count; b += 5)
                    CheckWalk(grid, a, b);
        }
        var random = new Random(5);
        for (int i = 0; i < 400; i++) CheckWalk(Big, random.Next(Big.Count), random.Next(Big.Count));
        // and from one end of the planet to its far side
        CheckWalk(Big, 0, Big.Count - 1);
    }

    private static void CheckWalk(HexGrid grid, int a, int b)
    {
        var (ax, ay) = T(grid, a);
        var (bx, by) = T(grid, b);
        int total = grid.Steps(ax, ay, bx, by);
        Assert.Equal((ax, ay), grid.StepTowards(ax, ay, ax, ay));
        var at = (x: ax, y: ay);
        int left = total;
        var walked = grid.Walk(ax, ay, bx, by).ToList();
        Assert.Equal(total, walked.Count);
        foreach (var step in walked)
        {
            Assert.Equal(1, grid.Steps(at.x, at.y, step.x, step.y));
            left--;
            Assert.Equal(left, grid.Steps(step.x, step.y, bx, by));
            at = step;
        }
        Assert.Equal((bx, by), at);
        Assert.Equal(grid.StepTowards(ax, ay, bx, by), total == 0 ? (ax, ay) : walked[0]);
    }

    [Fact]
    public void A_place_along_the_way_lies_between_the_ends_and_the_ends_are_the_ends()
    {
        var random = new Random(6);
        for (int i = 0; i < 500; i++)
        {
            var (ax, ay) = T(Big, random.Next(Big.Count));
            var (bx, by) = T(Big, random.Next(Big.Count));
            Assert.Equal((ax, ay), Big.Along(ax, ay, bx, by, 0f));
            Assert.Equal((bx, by), Big.Along(ax, ay, bx, by, 1f));
            int total = Big.Steps(ax, ay, bx, by);
            var (mx, my) = Big.Along(ax, ay, bx, by, 0.5f);
            int there = Big.Steps(ax, ay, mx, my), back = Big.Steps(mx, my, bx, by);
            Assert.InRange(there + back, total, total + 1);
            Assert.InRange(there - back, -1, 1);
        }
    }

    // ---- The compass: the real bearing, north +Y ----

    [Fact]
    public void The_compass_gives_the_real_bearing_with_north_at_plus_y()
    {
        Assert.Equal("", Big.Compass(5, 5, 5, 5));
        var random = new Random(7);
        string[] points = { "east", "north-east", "north", "north-west", "west", "south-west", "south", "south-east" };
        for (int i = 0; i < 300; i++)
        {
            var (x, y) = T(Big, random.Next(Big.Count));
            for (int k = 0; k < 8; k++)
            {
                // 12 tiles out on the bearing: whole tiles are never more than 5 degrees off it.
                var (tx, ty) = Big.OnBearing(x, y, k * Math.PI / 4, 12);
                Assert.Equal(points[k], Big.Compass(x, y, tx, ty));
            }
        }
    }

    [Fact]
    public void The_hex_planets_sides_are_turned_from_the_maps_frame_so_a_sides_bearing_is_true_not_east()
    {
        // Level 3's grid is turned 2 x 19.1 = 38.2 degrees from the map's (Planet.Position divides by the zoom twice), so side 0,
        // east in the level's own frame, points 38 degrees south of east on the map: south-east.
        var (x, y) = T(Big, 70_000);
        var (nx, ny) = Big.Neighbour(x, y, 0);
        Assert.Equal("south-east", Big.Compass(x, y, nx, ny));
        // The planet's own positions agree with the grid's compass, for places up to 12 tiles apart.
        var planet = Big.Planet;
        string[] points = { "east", "north-east", "north", "north-west", "west", "south-west", "south", "south-east" };
        var rnd = new Random(10);
        for (int i = 0; i < 2000; i++)
        {
            var (ax, ay) = T(Big, rnd.Next(Big.Count));
            var (bx, by) = T(Big, rnd.Next(Big.Count));
            if (Big.Steps(ax, ay, bx, by) is < 8 or > 40) { (bx, by) = Big.OnBearing(ax, ay, rnd.NextDouble() * 6.28, 8 + rnd.Next(30)); }
            var from = planet.Find(planet.AddressOf(new PlanetCell(3, HexOf(planet, Big.Index(ax, ay)))))!.Value;
            var to = planet.Find(planet.AddressOf(new PlanetCell(3, HexOf(planet, Big.Index(bx, by)))))!.Value;
            var way = planet.Way(planet.Position(from), planet.Position(to));
            double degrees = (Math.Atan2(way.Imaginary, way.Real) * 180 / Math.PI + 360) % 360;
            string expected = points[(int)Math.Round(degrees / 45) % 8];
            // a bearing within a few degrees of a boundary between two points can round either way
            if (Math.Abs(degrees % 45 - 22.5) > 3) Assert.Equal(expected, Big.Compass(ax, ay, bx, by));
        }
        // and the compass is the same whichever way round: a to b is opposite to b to a
        var opposite = new Dictionary<string, string>
        {
            ["east"] = "west", ["west"] = "east", ["north"] = "south", ["south"] = "north",
            ["north-east"] = "south-west", ["south-west"] = "north-east", ["north-west"] = "south-east", ["south-east"] = "north-west",
        };
        var random = new Random(8);
        for (int i = 0; i < 500; i++)
        {
            var (ax, ay) = T(Big, random.Next(Big.Count));
            var (bx, by) = T(Big, random.Next(Big.Count));
            if ((ax, ay) == (bx, by)) continue;
            string there = Big.Compass(ax, ay, bx, by), back = Big.Compass(bx, by, ax, ay);
            // Straight across the planet (the two ways round tie) can break it; those are far apart.
            if (Big.Steps(ax, ay, bx, by) < 100) Assert.Equal(opposite[there], back);
        }
    }

    [Fact]
    public void A_bearing_the_far_way_round_crosses_the_joined_edge_and_wraps()
    {
        var (x, y) = T(Big, 0);
        // 125 hexes is about a whole planet's width: further than half way, so it comes out on the far side.
        var (tx, ty) = Big.OnBearing(x, y, 0.3, 250);
        Assert.True(Big.Contains(tx, ty));
        Assert.True(Big.Steps(x, y, tx, ty) <= 250);
    }

    // ---- The middle of a group ----

    [Fact]
    public void The_middle_of_a_group_is_its_middle_tile_even_across_the_joined_edge()
    {
        foreach (HexGrid grid in new[] { Small, Big })
        {
            foreach (int start in Sample(grid, 200, 9).Concat(new[] { 0, grid.Count - 1, grid.Count / 2 }))
            {
                var (x, y) = T(grid, start);
                var group = grid.Within(x, y, 2).Select(t => new MapData.GenericCoordinate(t.x, t.y)).ToList();
                var middle = grid.Central(group);
                Assert.Equal((x, y), (middle.x, middle.y));
            }
        }
        Assert.Throws<ArgumentException>(() => Big.Central(new List<MapData.GenericCoordinate>()));
    }

    [Fact]
    public void Steps_are_whole_number_quick()
    {
        // 2 million distances; the sim asks for them in its hottest loops.
        var watch = System.Diagnostics.Stopwatch.StartNew();
        long sum = 0;
        for (int i = 0; i < 2_000_000; i++)
        {
            int a = (int)((i * 7919L) % Big.Count), b = (int)((i * 104729L + 13) % Big.Count);
            var (ax, ay) = Big.TileAt(a);
            var (bx, by) = Big.TileAt(b);
            sum += Big.Steps(ax, ay, bx, by);
        }
        Assert.True(sum > 0);
        Assert.True(watch.ElapsedMilliseconds < 4000, $"2 million distances took {watch.ElapsedMilliseconds} ms");
    }
}
