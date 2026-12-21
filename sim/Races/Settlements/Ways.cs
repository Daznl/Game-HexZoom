using System;
using System.Collections.Generic;
using System.Linq;

// Footpaths and roads as part of the land (on a planet; decisions 256-259). A footpath is laid over the small hexes where a
// link first wears in (see Tracks) and stays on that line: walked, it is as new; left alone, it grows over and after
// TrailMonths is gone. A road keeps while it joins lived-in settlements or runs where people walk to work; else it breaks up,
// and after RoadYears there is nothing left of it. Both make a later road's way easier while they can be seen (Roads.Route).
public static class Ways
{
    public const int TrailMonths = 72, RoadYears = 40;
    // A year's use mends this many years of neglect.
    public const int Mends = 5;

    public static void Month(GameManager game, IReadOnlyList<RaceManager> races, int month)
    {
        if (game?.small == null || game.roadLinks == null) return;
        Trails(game, races);
        if (month == 0) Age(game, races);
    }

    public static int Edge(SmallGround small, int a, int b) => a < b ? a * 6 + small.SideTo(a, b) : b * 6 + small.SideTo(b, a);

    private static void Trails(GameManager game, IReadOnlyList<RaceManager> races)
    {
        IGrid grid = game.Grid;
        var worn = new HashSet<int>(races.SelectMany(r => r.TrackWear).Where(p => p.Value >= Tracks.Worn).Select(p => p.Key));

        // Under a road the walking is on the road, so the old path beside it is left to grow over.
        foreach (var pair in game.trails.OrderBy(p => p.Key).ToList())
        {
            if (worn.Contains(pair.Key) && !Roaded(game, pair.Key)) pair.Value.Idle = 0;
            else if (++pair.Value.Idle >= TrailMonths) game.trails.Remove(pair.Key);
        }

        var links = new List<(int link, int a, int b)>();
        foreach (int link in worn.OrderBy(k => k))
        {
            if (game.trails.ContainsKey(link) || Roaded(game, link)) continue;
            var (x, y) = grid.TileAt(link / 6);
            foreach (var (nx, ny) in grid.Neighbours(x, y))
                if (grid.SideTo(x, y, nx, ny) == link % 6) links.Add((link, link / 6, grid.Index(nx, ny)));
        }
        var goes = new Dictionary<int, List<int>>();
        foreach (var (_, a, b) in links)
            foreach (var (tile, other) in new[] { (a, b), (b, a) })
            {
                if (!goes.TryGetValue(tile, out List<int> to)) goes[tile] = to = new List<int>();
                to.Add(other);
            }
        foreach (var pair in goes.OrderBy(p => p.Key))
            if (!game.trailNodes.ContainsKey(pair.Key)) game.trailNodes[pair.Key] = Node(game, pair.Key, pair.Value);

        foreach (var (link, a, b) in links)
        {
            // As gentle as a road where there is such a way, else the gentlest there is, so that no place is cut off.
            (List<int> cells, List<int> labour, List<int> wood)? way = null;
            foreach (int step in new[] { Roads.MaxStep, 50, 100, 200, int.MaxValue })
                if ((way = Roads.Route(game, a, b, step, null, out _, game.trailNodes[a], game.trailNodes[b])) != null) break;
            if (way == null) continue;
            game.trails[link] = new Trail { Way = way.Value.cells };
            Mark(game, way.Value.cells); // so that the next one found can follow it
        }

        game.smallTrails.Clear();
        var used = new HashSet<int>();
        foreach (var pair in game.trails.OrderBy(p => p.Key))
        {
            Mark(game, pair.Value.Way);
            used.Add(SmallGround.Tile(pair.Value.Way[0]));
            used.Add(SmallGround.Tile(pair.Value.Way[^1]));
        }
        foreach (int tile in game.trailNodes.Keys.Where(t => !used.Contains(t)).ToList()) game.trailNodes.Remove(tile);
    }

    private static void Mark(GameManager game, List<int> way)
    {
        for (int i = 1; i < way.Count; i++)
        {
            int side = game.small.SideTo(way[i - 1], way[i]);
            game.smallTrails[way[i - 1]] = (byte)(game.smallTrails.GetValueOrDefault(way[i - 1]) | 1 << side);
            game.smallTrails[way[i]] = (byte)(game.smallTrails.GetValueOrDefault(way[i]) | 1 << (side + 3) % 6);
        }
    }

    private static bool Roaded(GameManager game, int link)
    {
        var (x, y) = game.Grid.TileAt(link / 6);
        return (game.roadLinks[x, y] & GameManager.RoadBit(link % 6)) != 0;
    }

    // The small hex of a tile that is most level with the tiles the first paths through it go on to: a path need not cross
    // the exact middle, which may sit on a knoll or in a hollow. Where a road runs it takes the middle, so that the two meet.
    private static int Node(GameManager game, int tile, List<int> goes)
    {
        int middle = SmallGround.Middle(tile);
        var (x, y) = game.Grid.TileAt(tile);
        if (game.roadLinks[x, y] != 0) return middle;
        SmallGround small = game.small;
        int Uneven(int cell) => goes.Sum(other => Math.Abs(small.Heights[cell] - small.Heights[SmallGround.Middle(other)]));
        int best = middle, least = Uneven(middle);
        for (int cell = middle + 1; cell < middle + 7; cell++)
        {
            if (small.Land[cell] is SmallGround.Kind.Water or SmallGround.Kind.Peak || small.Rivers[cell] != 0) continue;
            int uneven = Uneven(cell);
            if (uneven < least) (best, least) = (cell, uneven);
        }
        return best;
    }

    // Once a year: the roads in use are mended by the feet on them, the others break up.
    private static void Age(GameManager game, IReadOnlyList<RaceManager> races)
    {
        if (game.smallRoads.Count == 0) return;
        var used = Used(game, races);
        foreach (var (a, b) in Edges(game).ToList())
        {
            int edge = Edge(game.small, a, b);
            int idle = game.roadIdle.GetValueOrDefault(edge);
            idle = used.Contains(edge) ? idle - Mends : idle + 1;
            if (idle <= 0) game.roadIdle.Remove(edge);
            else if (idle < RoadYears) game.roadIdle[edge] = idle;
            else
            {
                game.roadIdle.Remove(edge);
                Remove(game, a, b);
            }
        }
    }

    // Every step of road, once.
    private static IEnumerable<(int a, int b)> Edges(GameManager game)
    {
        foreach (var pair in game.smallRoads.OrderBy(p => p.Key))
            for (int side = 0; side < 6; side++)
            {
                if ((pair.Value & 1 << side) == 0) continue;
                int next = game.small.Neighbours[pair.Key * 6 + side];
                if (pair.Key < next) yield return (pair.Key, next);
            }
    }

    // The road steps somebody still goes over: the ways between lived-in settlements, and the tiles walked to work.
    private static HashSet<int> Used(GameManager game, IReadOnlyList<RaceManager> races)
    {
        IGrid grid = game.Grid;
        var homes = new List<int>();
        var walked = new HashSet<int>();
        foreach (RaceManager race in races)
        {
            foreach (Town town in race.buildingManager.AllTowns)
            {
                int tile = grid.Index(town.Location.x, town.Location.y);
                homes.Add(SmallGround.Middle(tile));
                walked.Add(tile);
            }
            foreach (int link in race.TrackWear.Keys)
            {
                var (x, y) = grid.TileAt(link / 6);
                foreach (var (nx, ny) in grid.Neighbours(x, y))
                    if (grid.SideTo(x, y, nx, ny) == link % 6)
                    {
                        walked.Add(link / 6);
                        walked.Add(grid.Index(nx, ny));
                    }
            }
        }

        var used = new HashSet<int>();
        foreach (var (a, b) in Edges(game))
            if (walked.Contains(SmallGround.Tile(a)) && walked.Contains(SmallGround.Tile(b))) used.Add(Edge(game.small, a, b));

        homes = homes.Where(game.smallRoads.ContainsKey).Distinct().OrderBy(h => h).ToList();
        for (int i = 0; i < homes.Count - 1; i++)
        {
            var from = new Dictionary<int, int> { [homes[i]] = homes[i] };
            var open = new Queue<int>();
            open.Enqueue(homes[i]);
            while (open.Count > 0)
            {
                int here = open.Dequeue();
                byte bits = game.smallRoads.GetValueOrDefault(here);
                for (int side = 0; side < 6; side++)
                {
                    int next = game.small.Neighbours[here * 6 + side];
                    if ((bits & 1 << side) != 0 && from.TryAdd(next, here)) open.Enqueue(next);
                }
            }
            for (int j = i + 1; j < homes.Count; j++)
                if (from.ContainsKey(homes[j]))
                    for (int at = homes[j]; at != homes[i]; at = from[at]) used.Add(Edge(game.small, at, from[at]));
        }
        return used;
    }

    // Takes a step of road out of the land, and the tiles' link with it when no other step joins them.
    private static void Remove(GameManager game, int a, int b)
    {
        int side = game.small.SideTo(a, b);
        foreach (var (cell, bit) in new[] { (a, side), (b, (side + 3) % 6) })
        {
            byte bits = (byte)(game.smallRoads.GetValueOrDefault(cell) & ~(1 << bit));
            if (bits == 0) game.smallRoads.Remove(cell);
            else game.smallRoads[cell] = bits;
        }
        int from = SmallGround.Tile(a), to = SmallGround.Tile(b);
        if (from == to) return;
        for (int cell = from * 7; cell < from * 7 + 7; cell++)
        {
            byte bits = game.smallRoads.GetValueOrDefault(cell);
            for (int s = 0; s < 6; s++)
                if ((bits & 1 << s) != 0 && SmallGround.Tile(game.small.Neighbours[cell * 6 + s]) == to) return;
        }
        IGrid grid = game.Grid;
        var (x, y) = grid.TileAt(from);
        var (nx, ny) = grid.TileAt(to);
        int across = grid.SideTo(x, y, nx, ny);
        game.roadLinks[x, y] &= (byte)~GameManager.RoadBit(across);
        game.roadLinks[nx, ny] &= (byte)~GameManager.RoadBit(grid.Opposite(across));
    }
}
