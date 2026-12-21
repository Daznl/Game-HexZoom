using System;
using System.Collections.Generic;
using System.Linq;
using static MapData;

// The trips from a settlement to the hexes it works. Each has a route, the easiest way there, and its length in "open flat
// hexes" is what the day's walk costs (JobManager.SetEffort): climbs, forest, swamp and unbridged rivers make it longer.
// Where people walk the same way month after month a footpath wears in, which shortens it; unused, it grows over. And a
// settlement builds a road to a site when what its users gain pays back the labour soon enough: the place where many walk,
// or where the money is, gets one, and a few people's camp that brings in little never does.
public static class Tracks
{
    // A road or a footpath makes a step this much of an open one.
    public const float RoadStep = 0.6f, PathStep = 0.8f;
    // A link walked by this many in a month wears by one (else it loses one); it shows as a path from Worn, up to Deepest.
    public const int Walkers = 2, Worn = 3, Deepest = 8;
    // A site's road must pay for itself within this many days.
    public const float PaybackDays = 2 * 360f;
    // What a load is worth to a town, against a load of food.
    public static float Worth(GameResource r) => r switch
    {
        GameResource.MainOre => 4f,
        GameResource.BonusOre => 6f,
        GameResource.LuxuryResource => 12f,
        GameResource.Precious => 20f,
        GameResource.BonusFood or GameResource.BonusWood => 1.5f,
        _ => 1f,
    };

    public static int Link(IGrid grid, (int x, int y) a, (int x, int y) b)
    {
        int i = grid.Index(a.x, a.y), j = grid.Index(b.x, b.y);
        return i < j ? i * 6 + grid.SideTo(a.x, a.y, b.x, b.y) : j * 6 + grid.SideTo(b.x, b.y, a.x, a.y);
    }

    // What one step adds to a trip; null where nobody can walk on.
    public static float? Step(TileLayer<Block> map, int[] heights, (int x, int y) from, (int x, int y) to, int cameBy, bool road, bool path)
    {
        IGrid grid = map.Grid;
        Block here = map[from.x, from.y], there = map[to.x, to.y];
        if (there == null || there.blockType == Blocktype.Peak) return null;
        if (road) return RoadStep;
        float cost = 1f;
        if (!ExpeditionManager.IsWater(there))
        {
            if (there.blockType is Blocktype.Swamp or Blocktype.Swamplowland or Blocktype.Mountain or Blocktype.Snow) cost += 0.25f;
            if (there.hasWood || there.hasBonusWood) cost += 0.1f;
        }
        // Only a steep step slows a walker much: a climb or drop beyond 200 m.
        if (heights != null)
        {
            int climb = heights[grid.Index(to.x, to.y)] - heights[grid.Index(from.x, from.y)];
            cost += Math.Max(0, Math.Abs(climb) - 200) / 800f;
        }
        if (here.isRiver && here.riverSides != 0 && Roads.Crosses(here.riverSides, cameBy, grid.SideTo(from.x, from.y, to.x, to.y)))
            cost += 0.25f * Terrain.CrossingFactor(here);
        return path ? cost * PathStep : cost;
    }

    // Whether there is a way between the middles of two neighbouring tiles, over them and the tiles beside them, with no
    // step steeper than walkers go (Roads.MaxWalk). Always, where either is water: boats and shores.
    public static bool CanWalk(GameManager game, (int x, int y) a, (int x, int y) b)
    {
        SmallGround small = game.small;
        if (small == null) return true;
        IGrid grid = game.Grid;
        int from = grid.Index(a.x, a.y), to = grid.Index(b.x, b.y);
        long key = (long)Math.Min(from, to) * grid.Count + Math.Max(from, to);
        if (small.Walkable.TryGetValue(key, out bool known)) return known;

        bool found = ExpeditionManager.IsWater(game.gameMapBlocks[a.x, a.y]) || ExpeditionManager.IsWater(game.gameMapBlocks[b.x, b.y]);
        if (!found)
        {
            var tiles = new HashSet<int> { from, to };
            foreach (var end in new[] { a, b })
                foreach (var (x, y) in grid.Neighbours(end.x, end.y)) tiles.Add(grid.Index(x, y));
            int goal = SmallGround.Middle(to);
            var seen = new HashSet<int> { SmallGround.Middle(from) };
            var open = new Queue<int>(seen);
            while (!found && open.Count > 0)
            {
                int here = open.Dequeue();
                for (int side = 0; side < 6 && !found; side++)
                {
                    int next = small.Neighbours[here * 6 + side];
                    if (!tiles.Contains(SmallGround.Tile(next)) || Math.Abs(small.Heights[next] - small.Heights[here]) > Roads.MaxWalk
                        || small.Land[next] == SmallGround.Kind.Peak && next != goal || !seen.Add(next)) continue;
                    found = next == goal;
                    open.Enqueue(next);
                }
            }
        }
        small.Walkable[key] = found;
        return found;
    }

    // The easiest way from a settlement to every tile within reach steps of it: how long it is, and the tile before.
    public static Dictionary<(int x, int y), (float effort, (int x, int y) from)> From(RaceManager race, (int x, int y) town, int reach)
    {
        var map = race.gameManager.gameMapBlocks;
        var links = race.gameManager.roadLinks;
        var wear = race.TrackWear;
        IGrid grid = map.Grid;
        var found = new Dictionary<(int x, int y), (float effort, (int x, int y) from)> { [town] = (0f, town) };
        var open = new PriorityQueue<(int x, int y), float>();
        open.Enqueue(town, 0f);
        while (open.TryDequeue(out var here, out float spent))
        {
            var (best, before) = found[here];
            if (spent > best + 1e-4f) continue;
            int cameBy = here == town ? -1 : grid.SideTo(here.x, here.y, before.x, before.y);
            foreach (var next in grid.Neighbours(here.x, here.y))
            {
                if (grid.Steps(town.x, town.y, next.x, next.y) > reach) continue;
                bool road = (links[here.x, here.y] & GameManager.RoadBit(grid.SideTo(here.x, here.y, next.x, next.y))) != 0;
                if (!road && !CanWalk(race.gameManager, here, next)) continue;
                float? step = Step(map, race.gameManager.heights, here, next, cameBy, road, wear.GetValueOrDefault(Link(grid, here, next)) >= Worn);
                if (step == null) continue;
                float total = best + step.Value;
                if (found.TryGetValue(next, out var known) && known.effort <= total) continue;
                found[next] = (total, here);
                open.Enqueue(next, total);
            }
        }
        return found;
    }

    // Once a month: the trips are measured again, the paths wear or grow over, and each settlement may start a road to a site.
    public static void Month(RaceManager race)
    {
        var map = race.gameManager?.gameMapBlocks;
        if (map == null || race.gameManager.roadLinks == null) return;
        IGrid grid = map.Grid;
        int reach = JobManager.Reach(race);
        var trips = race.jobManager.Trips().ToList();
        var walked = new Dictionary<int, int>();

        foreach (Town town in race.buildingManager.AllTowns)
        {
            var home = (town.Location.x, town.Location.y);
            var here = trips.Where(t => t.Town == town).ToList();
            if (here.Count == 0) continue;
            var ways = From(race, home, reach + 2);
            // For each link of a route: who walks it, and what they bring in a day.
            var users = new Dictionary<int, float>();
            foreach (var trip in here)
            {
                var at = (trip.X, trip.Y);
                // Beyond a cliff, or too long a way round one: that land isn't worked from here.
                if (race.gameManager.small != null) race.jobManager.SetCutOff(race, at, !ways.ContainsKey(at));
                if (!ways.ContainsKey(at)) continue;
                race.jobManager.SetEffort(race, at, ways[at].effort);
                if (trip.Workers == 0) continue;
                for (; at != home; at = ways[at].from)
                {
                    int link = Link(grid, at, ways[at].from);
                    walked[link] = walked.GetValueOrDefault(link) + trip.Workers;
                    users[link] = users.GetValueOrDefault(link) + trip.Value;
                }
            }
            SiteRoad(race, town, here, users);
        }

        var wear = race.TrackWear;
        foreach (int link in wear.Keys.Union(walked.Keys).OrderBy(k => k).ToList())
        {
            int now = Math.Clamp(wear.GetValueOrDefault(link) + (walked.GetValueOrDefault(link) >= Walkers ? 1 : -1), 0, Deepest);
            if (now == 0) wear.Remove(link);
            else wear[link] = now;
        }
    }

    // The steps from tile to tile that a planned road would newly lay: those with work in them since the last one.
    private static IEnumerable<((int x, int y) a, (int x, int y) b)> NewLinks(IGrid grid, RoadProject plan)
    {
        int work = 0;
        for (int i = 0; i < plan.Labour.Count; i++)
        {
            work += plan.Labour[i];
            var a = plan.Small == null ? plan.Path[i] : grid.TileAt(SmallGround.Tile(plan.Small[i]));
            var b = plan.Small == null ? plan.Path[i + 1] : grid.TileAt(SmallGround.Tile(plan.Small[i + 1]));
            if (a == b) continue;
            if (work > 0) yield return (a, b);
            work = 0;
        }
    }

    // The road that pays back soonest, if any pays back soon enough. One at a time for each settlement.
    private static void SiteRoad(RaceManager race, Town town, List<Trip> trips, Dictionary<int, float> users)
    {
        if (race.technology?.Knows(Roads.Tech) != true || race.RoadWorks.Any(w => w.From == town && w.ToSite)) return;
        var map = race.gameManager.gameMapBlocks;
        var links = race.gameManager.roadLinks;
        IGrid grid = map.Grid;
        var home = (town.Location.x, town.Location.y);
        int workers = trips.Sum(t => t.Workers);
        if (workers == 0) return;
        // What a day of one of the town's people is worth: a builder's day is one not spent bringing that in.
        float day = trips.Sum(t => t.Value) / workers;

        RoadProject best = null;
        float soonest = PaybackDays;
        foreach (Trip trip in trips.Where(t => t.Workers > 0).OrderByDescending(t => t.Value).ThenBy(t => t.X).ThenBy(t => t.Y).Take(3))
        {
            Block there = map[trip.X, trip.Y];
            if (ExpeditionManager.IsWater(there) || there.blockType == Blocktype.Peak) continue;
            RoadProject plan = Roads.Plan(race.gameManager, home, (trip.X, trip.Y), out _, Roads.MaxClimb(race.technology));
            if (plan == null) continue;
            int labour = plan.Labour.Sum();
            if (labour == 0) continue;
            // What the road would bring in more each day: its users' walk is that much shorter, and the time goes to work.
            float gain = 0f;
            foreach (var (a, b) in NewLinks(grid, plan))
                if (users.TryGetValue(Link(grid, a, b), out float value))
                    gain += value * (1f - RoadStep) * JobManager.TileCost(race) / race.raceProperties.Stamina;
            if (gain <= 0f) continue;
            float payback = labour / (float)race.raceProperties.Stamina * day / gain;
            if (payback >= soonest) continue;
            (best, soonest, plan.From, plan.To, plan.ToSite) = (plan, payback, town, town, true);
        }
        if (best == null) return;
        race.RoadWorks.Add(best);
        race.explorationManager?.Log($"{town.Name} began a road to a busy site");
    }
}

// The trips to one worked hex: whose it is, how many go, and what they bring in a day in loads of food.
public struct Trip
{
    public int X, Y, Workers;
    public Town Town;
    public float Value;
}
