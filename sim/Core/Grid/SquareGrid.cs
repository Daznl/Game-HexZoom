using System;
using System.Collections.Generic;
using static MapData;

// The square map the simulation was written for: width x height tiles, (0, 0) at a corner, edges
// all round, 4 neighbours side to side. Every answer is exactly what the simulation worked out by
// hand before the grid existed, in the same order, so runs are the same to the last byte
// (sim/reference/compare.ps1). Unbounded is the square map without edges, for tests without a map.
public sealed class SquareGrid : IGrid
{
    public readonly int Width, Height;
    private readonly bool bounded;

    public SquareGrid(int width, int height)
    {
        if (width < 0 || height < 0) throw new ArgumentOutOfRangeException(nameof(width), "A map can't have a negative size.");
        Width = width;
        Height = height;
        bounded = true;
    }

    private SquareGrid()
    {
        bounded = false;
    }

    // Every (x, y) exists: what the simulation assumed when it had no map loaded.
    public static readonly SquareGrid Unbounded = new SquareGrid();

    public bool IsBounded => bounded;

    // ---- Places ----

    public bool Contains(int x, int y) => !bounded || (x >= 0 && y >= 0 && x < Width && y < Height);

    public int Count => bounded ? Width * Height : throw new InvalidOperationException("An unbounded map has no numbered tiles.");

    // Column by column, as the map's arrays were laid out.
    public int Index(int x, int y)
    {
        if (!bounded) throw new InvalidOperationException("An unbounded map has no numbered tiles.");
        if (!Contains(x, y)) throw new ArgumentOutOfRangeException(nameof(x), $"({x}, {y}) is off the {Width}x{Height} map.");
        return x * Height + y;
    }

    public (int x, int y) TileAt(int index)
    {
        if (index < 0 || index >= Count) throw new ArgumentOutOfRangeException(nameof(index));
        return (index / Height, index % Height);
    }

    // ---- How far apart ----

    public int Steps(int ax, int ay, int bx, int by) => Math.Abs(bx - ax) + Math.Abs(by - ay);

    public float Straight(int ax, int ay, int bx, int by)
    {
        int dx = ax - bx, dy = ay - by;
        return (float)Math.Sqrt(dx * dx + dy * dy);
    }

    public int Box(int ax, int ay, int bx, int by) => Math.Max(Math.Abs(bx - ax), Math.Abs(by - ay));

    // The middle is the average of x and of y; nearest by steps from there.
    public GenericCoordinate Central(IReadOnlyList<GenericCoordinate> tiles)
    {
        if (tiles == null || tiles.Count == 0) throw new ArgumentException("No tiles to find the middle of.", nameof(tiles));
        long sx = 0, sy = 0;
        foreach (GenericCoordinate c in tiles) { sx += c.x; sy += c.y; }
        double mx = (double)sx / tiles.Count, my = (double)sy / tiles.Count;
        GenericCoordinate best = null;
        double bestDistance = double.MaxValue;
        foreach (GenericCoordinate c in tiles)
        {
            double d = Math.Abs(c.x - mx) + Math.Abs(c.y - my);
            if (d < bestDistance) { bestDistance = d; best = c; }
        }
        return best;
    }

    // ---- Neighbours ----

    // Right, left, up, down: the order the simulation always took them in (and MapData.Direction's
    // right, left, up, down are 1 to 4, so side s is Direction s + 1).
    private static readonly (int dx, int dy)[] SideSteps = { (1, 0), (-1, 0), (0, 1), (0, -1) };

    public int Sides => 4;

    public (int x, int y) Neighbour(int x, int y, int side)
    {
        var (dx, dy) = SideSteps[side];
        return (x + dx, y + dy);
    }

    public int Opposite(int side) => side ^ 1;

    public int SideTo(int ax, int ay, int bx, int by)
    {
        for (int side = 0; side < SideSteps.Length; side++)
        {
            if (ax + SideSteps[side].dx == bx && ay + SideSteps[side].dy == by) return side;
        }
        return -1;
    }

    public IEnumerable<(int x, int y)> Neighbours(int x, int y)
    {
        foreach (var (dx, dy) in SideSteps)
        {
            if (Contains(x + dx, y + dy)) yield return (x + dx, y + dy);
        }
    }

    // The 8 round it, column by column.
    public IEnumerable<(int x, int y)> Touching(int x, int y)
    {
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                if ((dx != 0 || dy != 0) && Contains(x + dx, y + dy)) yield return (x + dx, y + dy);
            }
        }
    }

    // ---- Within reach ----

    // A diamond, column by column from the left, each from the bottom up.
    public IEnumerable<(int x, int y)> Within(int x, int y, int reach)
    {
        for (int dx = -reach; dx <= reach; dx++)
        {
            int span = reach - Math.Abs(dx);
            for (int dy = -span; dy <= span; dy++)
            {
                if (Contains(x + dx, y + dy)) yield return (x + dx, y + dy);
            }
        }
    }

    // From the left; in each column the upper tile, then the lower.
    public IEnumerable<(int x, int y)> Ring(int x, int y, int steps)
    {
        if (steps == 0)
        {
            if (Contains(x, y)) yield return (x, y);
            yield break;
        }
        for (int dx = -steps; dx <= steps; dx++)
        {
            int dy = steps - Math.Abs(dx);
            if (Contains(x + dx, y + dy)) yield return (x + dx, y + dy);
            if (dy != 0 && Contains(x + dx, y - dy)) yield return (x + dx, y - dy);
        }
    }

    public IEnumerable<(int x, int y)> WithinBox(int x, int y, int reach)
    {
        for (int dx = -reach; dx <= reach; dx++)
        {
            for (int dy = -reach; dy <= reach; dy++)
            {
                if (Contains(x + dx, y + dy)) yield return (x + dx, y + dy);
            }
        }
    }

    // dx² + dy² at most radius² + radius: a disc that takes in the tiles half way out at its rim.
    public IEnumerable<(int x, int y)> WithinCircle(int x, int y, int radius)
    {
        for (int dx = -radius; dx <= radius; dx++)
        {
            for (int dy = -radius; dy <= radius; dy++)
            {
                if (dx * dx + dy * dy > radius * radius + radius) continue;
                if (Contains(x + dx, y + dy)) yield return (x + dx, y + dy);
            }
        }
    }

    // ---- Going places ----

    // Along whichever way is further to go (across on a tie).
    public (int x, int y) StepTowards(int x, int y, int tx, int ty)
    {
        int dx = tx - x, dy = ty - y;
        if (dx == 0 && dy == 0) return (x, y);
        if (Math.Abs(dx) >= Math.Abs(dy)) return (x + Math.Sign(dx), y);
        return (x, y + Math.Sign(dy));
    }

    public IEnumerable<(int x, int y)> Walk(int ax, int ay, int bx, int by)
    {
        int x = ax, y = ay;
        while (x != bx || y != by)
        {
            (x, y) = StepTowards(x, y, bx, by);
            yield return (x, y);
        }
    }

    public (int x, int y) Along(int ax, int ay, int bx, int by, float along) =>
        ((int)Math.Round(ax + (bx - ax) * along), (int)Math.Round(ay + (by - ay) * along));

    public (int x, int y) OnBearing(int x, int y, double angle, int distance) =>
        (x + (int)Math.Round(distance * Math.Cos(angle)), y + (int)Math.Round(distance * Math.Sin(angle)));

    // Eight points. NOTE: this calls -y north, but the map file has y growing north (docs/DATA_CONTRACT.md),
    // so north and south are swapped in what scouts report. Kept as it was so runs don't change;
    // see docs/DECISIONS.md for stage 3.
    private static readonly string[] Points = { "east", "north-east", "north", "north-west", "west", "south-west", "south", "south-east" };

    public string Compass(int ax, int ay, int bx, int by)
    {
        int dx = bx - ax, dy = by - ay;
        if (dx == 0 && dy == 0) return "";
        double angle = Math.Atan2(-dy, dx) * 180 / Math.PI; // 0 = east, 90 = "north"
        int i = (int)Math.Round(((angle + 360) % 360) / 45) % 8;
        return Points[i];
    }
}
