using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using static MapData;

// The grid (sim/Core/Grid): every question it answers, on a small square map, at the middle, the
// edges and the corners. Where the simulation used to do the maths by hand, the old loop is kept
// here as the oracle: the grid must give the same tiles in the same order, as the order decides
// which tile wins a tie and when dice are rolled.
public class GridTests
{
    private const int W = 7, H = 6;
    private static readonly SquareGrid Grid = new SquareGrid(W, H);

    private static IEnumerable<(int x, int y)> AllPlaces(int margin = 2)
    {
        for (int x = -margin; x < W + margin; x++)
            for (int y = -margin; y < H + margin; y++)
                yield return (x, y);
    }

    private static bool OnMap(int x, int y) => x >= 0 && y >= 0 && x < W && y < H;

    // ---- Places ----

    [Fact]
    public void Contains_the_map_and_nothing_past_its_edges()
    {
        Assert.True(Grid.Contains(0, 0));
        Assert.True(Grid.Contains(W - 1, 0));
        Assert.True(Grid.Contains(0, H - 1));
        Assert.True(Grid.Contains(W - 1, H - 1));
        Assert.False(Grid.Contains(-1, 0));
        Assert.False(Grid.Contains(0, -1));
        Assert.False(Grid.Contains(W, 0));
        Assert.False(Grid.Contains(0, H));
        Assert.False(Grid.Contains(W, H));
        foreach (var (x, y) in AllPlaces()) Assert.Equal(OnMap(x, y), Grid.Contains(x, y));
        Assert.True(SquareGrid.Unbounded.Contains(-1000, 5000));
        Assert.False(new SquareGrid(0, 0).Contains(0, 0));
    }

    [Fact]
    public void Every_tile_has_a_stable_number_column_by_column()
    {
        Assert.Equal(W * H, Grid.Count);
        var seen = new HashSet<int>();
        int expected = 0;
        for (int x = 0; x < W; x++)
        {
            for (int y = 0; y < H; y++)
            {
                int i = Grid.Index(x, y);
                Assert.Equal(expected++, i); // the order the map's arrays were laid out in
                Assert.True(seen.Add(i));
                Assert.Equal((x, y), Grid.TileAt(i));
            }
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => Grid.Index(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Grid.Index(W, H - 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Grid.TileAt(W * H));
        Assert.Throws<ArgumentOutOfRangeException>(() => Grid.TileAt(-1));
        Assert.Throws<InvalidOperationException>(() => SquareGrid.Unbounded.Count);
        Assert.Throws<InvalidOperationException>(() => SquareGrid.Unbounded.Index(0, 0));
    }

    // ---- How far apart ----

    [Fact]
    public void Distances_in_steps_straight_and_box()
    {
        foreach (var (ax, ay) in AllPlaces(1))
        {
            foreach (var (bx, by) in AllPlaces(1))
            {
                int dx = ax - bx, dy = ay - by;
                Assert.Equal(Math.Abs(dx) + Math.Abs(dy), Grid.Steps(ax, ay, bx, by));
                Assert.Equal(Math.Max(Math.Abs(dx), Math.Abs(dy)), Grid.Box(ax, ay, bx, by));
                // As Market and HealthManager worked it out.
                float fdx = ax - bx, fdy = ay - by;
                Assert.Equal((float)Math.Sqrt(fdx * fdx + fdy * fdy), Grid.Straight(ax, ay, bx, by));
                Assert.Equal(Grid.Steps(ax, ay, bx, by), Grid.Steps(bx, by, ax, ay));
                Assert.Equal(Grid.Straight(ax, ay, bx, by), Grid.Straight(bx, by, ax, ay));
            }
        }
        Assert.Equal(0, Grid.Steps(3, 3, 3, 3));
        Assert.Equal(W - 1 + H - 1, Grid.Steps(0, 0, W - 1, H - 1)); // corner to corner: no way round
        Assert.Equal(5f, Grid.Straight(0, 0, 3, 4));
    }

    [Fact]
    public void Central_is_the_tile_nearest_the_middle_first_on_a_tie()
    {
        var tiles = new List<GenericCoordinate> { new(0, 0), new(4, 0), new(2, 1), new(2, 0) };
        Assert.Same(tiles[3], Grid.Central(tiles)); // middle (2, 0.25): (2, 0) is 0.25 away, (2, 1) 0.75
        var tie = new List<GenericCoordinate> { new(1, 0), new(0, 0), new(2, 0), new(3, 0) };
        Assert.Same(tie[0], Grid.Central(tie)); // middle 1.5: (1, 0) and (2, 0) tie, the first wins
        // As ScoutReports picked it: OrderBy the distance to the average, then First.
        var rng = new Random(3);
        for (int n = 0; n < 200; n++)
        {
            var some = Enumerable.Range(0, rng.Next(1, 9)).Select(_ => new GenericCoordinate(rng.Next(W), rng.Next(H))).ToList();
            double mx = some.Average(c => c.x), my = some.Average(c => c.y);
            Assert.Same(some.OrderBy(c => Math.Abs(c.x - mx) + Math.Abs(c.y - my)).First(), Grid.Central(some));
        }
        Assert.Throws<ArgumentException>(() => Grid.Central(new List<GenericCoordinate>()));
    }

    // ---- Neighbours ----

    [Fact]
    public void Neighbours_right_left_up_down_only_on_the_map()
    {
        Assert.Equal(new[] { (4, 3), (2, 3), (3, 4), (3, 2) }, Grid.Neighbours(3, 3));
        Assert.Equal(new[] { (1, 0), (0, 1) }, Grid.Neighbours(0, 0));
        Assert.Equal(new[] { (W - 2, H - 1), (W - 1, H - 2) }, Grid.Neighbours(W - 1, H - 1));
        Assert.Equal(new[] { (1, 3), (0, 4), (0, 2) }, Grid.Neighbours(0, 3));
        Assert.Equal(new[] { (4, 0), (2, 0), (3, 1) }, Grid.Neighbours(3, 0));
        Assert.Equal(4, Grid.Sides);
        foreach (var (x, y) in AllPlaces(0))
        {
            for (int side = 0; side < Grid.Sides; side++)
            {
                var (nx, ny) = Grid.Neighbour(x, y, side);
                Assert.Equal(1, Grid.Steps(x, y, nx, ny));
                Assert.Equal(side, Grid.SideTo(x, y, nx, ny));
                Assert.Equal((x, y), Grid.Neighbour(nx, ny, Grid.Opposite(side)));
            }
            Assert.Equal(-1, Grid.SideTo(x, y, x, y));
            Assert.Equal(-1, Grid.SideTo(x, y, x + 1, y + 1));
        }
        // Side s is MapData.Direction s + 1 (roads store their links by Direction).
        Assert.Equal((4, 3), Grid.Neighbour(3, 3, (int)Direction.right - 1));
        Assert.Equal((2, 3), Grid.Neighbour(3, 3, (int)Direction.left - 1));
        Assert.Equal((3, 4), Grid.Neighbour(3, 3, (int)Direction.up - 1));
        Assert.Equal((3, 2), Grid.Neighbour(3, 3, (int)Direction.down - 1));
    }

    [Fact]
    public void Touching_is_the_eight_round_a_tile()
    {
        Assert.Equal(new[] { (2, 2), (2, 3), (2, 4), (3, 2), (3, 4), (4, 2), (4, 3), (4, 4) }, Grid.Touching(3, 3));
        Assert.Equal(new[] { (0, 1), (1, 0), (1, 1) }, Grid.Touching(0, 0));
        Assert.Equal(new[] { (W - 2, H - 2), (W - 2, H - 1), (W - 1, H - 2) }, Grid.Touching(W - 1, H - 1));
        Assert.Equal(5, Grid.Touching(0, 3).Count());
    }

    // ---- Within reach: the old loops, as oracles ----

    private static List<(int, int)> OldDiamond(int x, int y, int reach)
    {
        var list = new List<(int, int)>();
        for (int dx = -reach; dx <= reach; dx++)
        {
            int span = reach - Math.Abs(dx);
            for (int dy = -span; dy <= span; dy++)
                if (OnMap(x + dx, y + dy)) list.Add((x + dx, y + dy));
        }
        return list;
    }

    // ExplorationManager.Near and the resource loops: the box, skipping what is too many steps away.
    private static List<(int, int)> OldBoxFilteredBySteps(int x, int y, int reach)
    {
        var list = new List<(int, int)>();
        for (int dx = -reach; dx <= reach; dx++)
            for (int dy = -reach; dy <= reach; dy++)
                if (Math.Abs(dx) + Math.Abs(dy) <= reach && OnMap(x + dx, y + dy)) list.Add((x + dx, y + dy));
        return list;
    }

    private static List<(int, int)> OldBox(int x, int y, int reach)
    {
        var list = new List<(int, int)>();
        for (int dx = -reach; dx <= reach; dx++)
            for (int dy = -reach; dy <= reach; dy++)
                if (OnMap(x + dx, y + dy)) list.Add((x + dx, y + dy));
        return list;
    }

    private static List<(int, int)> OldCircle(int x, int y, int radius)
    {
        var list = new List<(int, int)>();
        for (int dx = -radius; dx <= radius; dx++)
            for (int dy = -radius; dy <= radius; dy++)
                if (dx * dx + dy * dy <= radius * radius + radius && OnMap(x + dx, y + dy)) list.Add((x + dx, y + dy));
        return list;
    }

    // ExpeditionManager.ShoreSteps' rings.
    private static List<(int, int)> OldRing(int x, int y, int d)
    {
        var list = new List<(int, int)>();
        for (int dx = -d; dx <= d; dx++)
        {
            int dy = d - Math.Abs(dx);
            if (OnMap(x + dx, y + dy)) list.Add((x + dx, y + dy));
            if (dy != 0 && OnMap(x + dx, y - dy)) list.Add((x + dx, y - dy));
        }
        return list;
    }

    [Fact]
    public void Within_reach_gives_the_old_tiles_in_the_old_order_everywhere()
    {
        foreach (var (x, y) in AllPlaces(2))
        {
            for (int r = 0; r <= 5; r++)
            {
                Assert.Equal(OldDiamond(x, y, r), Grid.Within(x, y, r).ToList());
                Assert.Equal(OldBoxFilteredBySteps(x, y, r), Grid.Within(x, y, r).ToList());
                Assert.Equal(OldBox(x, y, r), Grid.WithinBox(x, y, r).ToList());
                Assert.Equal(OldCircle(x, y, r), Grid.WithinCircle(x, y, r).ToList());
                if (r > 0) Assert.Equal(OldRing(x, y, r), Grid.Ring(x, y, r).ToList());
                Assert.All(Grid.Within(x, y, r), t => Assert.True(Grid.Steps(x, y, t.x, t.y) <= r));
                Assert.All(Grid.Ring(x, y, r), t => Assert.Equal(r, Grid.Steps(x, y, t.x, t.y)));
                Assert.All(Grid.WithinBox(x, y, r), t => Assert.True(Grid.Box(x, y, t.x, t.y) <= r));
            }
        }
    }

    [Fact]
    public void Within_reach_counts_in_the_middle_and_at_a_corner()
    {
        var big = new SquareGrid(30, 30);
        for (int r = 0; r <= 6; r++)
        {
            Assert.Equal(2 * r * r + 2 * r + 1, big.Within(15, 15, r).Count());
            Assert.Equal(r == 0 ? 1 : 4 * r, big.Ring(15, 15, r).Count());
            Assert.Equal((2 * r + 1) * (2 * r + 1), big.WithinBox(15, 15, r).Count());
            Assert.Equal((r + 1) * (r + 2) / 2, big.Within(0, 0, r).Count()); // a quarter of the diamond
            Assert.Equal((r + 1) * (r + 1), big.WithinBox(0, 0, r).Count());
        }
        Assert.Equal(new[] { (3, 3) }, Grid.Within(3, 3, 0));
        Assert.Equal(new[] { (3, 3) }, Grid.Ring(3, 3, 0));
        Assert.Empty(Grid.Ring(-5, -5, 0));
        Assert.Empty(Grid.Within(3, 3, -1));
        Assert.Empty(Grid.Within(-10, -10, 3)); // all off the map
        Assert.Equal(69, SquareGrid.Unbounded.WithinCircle(-50, -50, 4).Count()); // 9 + 2 x (9 + 9 + 7 + 5): nothing cut off
    }

    // ---- Going places ----

    [Fact]
    public void Steps_towards_go_the_longer_way_first_across_on_a_tie()
    {
        Assert.Equal((4, 3), Grid.StepTowards(3, 3, 6, 4));
        Assert.Equal((3, 4), Grid.StepTowards(3, 3, 4, 6));
        Assert.Equal((4, 3), Grid.StepTowards(3, 3, 5, 5)); // tie: across
        Assert.Equal((2, 3), Grid.StepTowards(3, 3, 1, 1)); // tie: across
        Assert.Equal((3, 2), Grid.StepTowards(3, 3, 3, 0));
        Assert.Equal((3, 3), Grid.StepTowards(3, 3, 3, 3)); // there
    }

    // Founding.RouteDays, CrossesWater and ShoreSteps' walk.
    private static List<(int, int)> OldWalk(int x, int y, int tx, int ty)
    {
        var list = new List<(int, int)>();
        while (x != tx || y != ty)
        {
            int dx = tx - x, dy = ty - y;
            if (Math.Abs(dx) >= Math.Abs(dy)) x += Math.Sign(dx);
            else y += Math.Sign(dy);
            list.Add((x, y));
        }
        return list;
    }

    [Fact]
    public void A_walk_is_one_step_at_a_time_and_ends_there()
    {
        foreach (var (ax, ay) in AllPlaces(0))
        {
            foreach (var (bx, by) in AllPlaces(0))
            {
                var walk = Grid.Walk(ax, ay, bx, by).ToList();
                Assert.Equal(OldWalk(ax, ay, bx, by), walk);
                Assert.Equal(Grid.Steps(ax, ay, bx, by), walk.Count);
                if (walk.Count > 0) Assert.Equal((bx, by), walk[^1]);
                var (px, py) = (ax, ay);
                foreach (var (x, y) in walk)
                {
                    Assert.True(Grid.Contains(x, y)); // a walk between two places stays on the map
                    Assert.True(Grid.SideTo(px, py, x, y) >= 0);
                    (px, py) = (x, y);
                }
            }
        }
        Assert.Empty(Grid.Walk(2, 2, 2, 2));
    }

    [Fact]
    public void Along_the_way_as_travellers_were_placed()
    {
        Assert.Equal((0, 0), Grid.Along(0, 0, 6, 5, 0f));
        Assert.Equal((6, 5), Grid.Along(0, 0, 6, 5, 1f));
        Assert.Equal((2, 2), Grid.Along(0, 0, 5, 5, 0.5f)); // 2.5 rounds to even
        Assert.Equal((5, 1), Grid.Along(6, 0, 0, 5, 0.2f));
        // As Whereabouts, SupplyRun and Caravan worked it out.
        foreach (float f in new[] { 0f, 0.1f, 0.25f, 1f / 3, 0.5f, 0.7f, 0.999f, 1f })
        {
            foreach (var (ax, ay) in AllPlaces(0))
            {
                var (bx, by) = (W - 1 - ax, H - 1 - ay);
                Assert.Equal(((int)Math.Round(ax + (bx - ax) * f), (int)Math.Round(ay + (by - ay) * f)), Grid.Along(ax, ay, bx, by, f));
            }
        }
    }

    [Fact]
    public void Out_on_a_bearing()
    {
        Assert.Equal((8, 3), Grid.OnBearing(3, 3, 0, 5));
        Assert.Equal((3, 8), Grid.OnBearing(3, 3, Math.PI / 2, 5));
        Assert.Equal((-2, 3), Grid.OnBearing(3, 3, Math.PI, 5)); // off the map: the caller checks Contains
        Assert.Equal((3, 3), Grid.OnBearing(3, 3, 1.234, 0));
        // As ExplorationManager.VoyageTarget worked it out, on its 16 bearings.
        for (int i = 0; i < 16; i++)
        {
            double angle = i * 2 * Math.PI / 16;
            for (int t = 1; t <= 12; t++)
                Assert.Equal((3 + (int)Math.Round(t * Math.Cos(angle)), 2 + (int)Math.Round(t * Math.Sin(angle))), Grid.OnBearing(3, 2, angle, t));
        }
    }

    [Fact]
    public void Compass_points_with_north_still_at_minus_y()
    {
        Assert.Equal("", Grid.Compass(3, 3, 3, 3));
        Assert.Equal("east", Grid.Compass(0, 0, 5, 0));
        Assert.Equal("west", Grid.Compass(5, 0, 0, 0));
        // Kept from before the grid, though the map file has y growing north (docs/DECISIONS.md):
        Assert.Equal("north", Grid.Compass(0, 5, 0, 0));
        Assert.Equal("south", Grid.Compass(0, 0, 0, 5));
        Assert.Equal("south-west", Grid.Compass(4, 0, 0, 4));
        Assert.Equal("north-east", Grid.Compass(0, 4, 4, 0));
        Assert.Equal("east", Grid.Compass(0, 0, 10, 2)); // 11 degrees: still east
        Assert.Equal("north-east", Grid.Compass(0, 0, 10, -5)); // 27 degrees
        var names = new HashSet<string>();
        foreach (var (x, y) in Grid.WithinBox(3, 3, 3)) names.Add(Grid.Compass(3, 3, x, y));
        Assert.Equal(9, names.Count); // eight points and ""
    }

    // ---- Layers ----

    [Fact]
    public void A_tile_layer_keeps_a_value_for_every_tile()
    {
        var layer = new TileLayer<int>(Grid);
        Assert.Equal(W * H, layer.Count);
        foreach (var (x, y) in AllPlaces(0)) layer[x, y] = x * 100 + y;
        foreach (var (x, y) in AllPlaces(0)) Assert.Equal(x * 100 + y, layer[x, y]);
        Assert.Equal(W * 100 - 100 + H - 1, layer[Grid.Index(W - 1, H - 1)]);
        Assert.Equal(0, layer.At(-1, 0));
        Assert.Equal(0, layer.At(W, H));
        Assert.Equal(205, layer.At(2, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => layer[W, 0]);
        Assert.Throws<ArgumentNullException>(() => new TileLayer<int>(null));
    }
}
