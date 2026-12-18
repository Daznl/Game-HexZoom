using System;
using System.Collections.Generic;
using System.Linq;
using static MapData;

// Roads between a race's settlements, drawn on the map (GameManager.roadLinks). Once the race
// knows Trails & Paths, each settlement is joined to the nearest one already on the network,
// the first settlement being where it starts. The road takes the easiest way over land: open
// ground before hills, forest and swamp, existing road before new, and rivers only where it
// must cross. A settlement with no way over land to the nearest few stays off the network.
public static class Roads
{
    public const string Tech = "trails";

    // Cost of a tile already on a road, and the extra for bridging a river.
    public const float RoadCost = 0.4f, RiverCost = 3f;

    // Joins settlements that aren't on the road yet; true when a road was laid.
    public static bool Month(RaceManager race)
    {
        var map = race.gameManager?.gameMapBlocks;
        var links = race.gameManager?.roadLinks;
        if (map == null || links == null || race.technology?.Knows(Tech) != true) return false;

        IGrid grid = race.Grid;
        var towns = race.buildingManager.AllTowns;
        towns[0].OnRoad = towns[0].Linked = true;
        bool laid = false;
        foreach (Town town in towns.Where(t => !t.OnRoad))
        {
            town.OnRoad = true;
            // The nearest that can be reached over land, of the closest few.
            var nearest = towns.Where(t => t != town && t.Linked)
                .OrderBy(t => grid.Steps(t.Location.x, t.Location.y, town.Location.x, town.Location.y))
                .Take(3);
            foreach (Town other in nearest)
            {
                if (!Lay(map, links, (town.Location.x, town.Location.y), (other.Location.x, other.Location.y))) continue;
                laid = town.Linked = true;
                break;
            }
        }
        return Busy(race, map, links) || laid;
    }

    // A busy route gets a road of its own where there is none, or only a roundabout one (see RoadNeed).
    public const float Detour = 1.25f;

    private static bool Busy(RaceManager race, TileLayer<Block> map, TileLayer<byte> links)
    {
        if (race.technology?.Knows("the_wheel") != true) return false;
        IGrid grid = race.Grid;
        var towns = race.buildingManager.AllTowns;
        bool laid = false;
        foreach (Town town in towns)
        {
            if (!Needs.Met(race, town, "road")) continue;
            foreach (RouteTraffic route in town.Needs.Routes)
            {
                if (route.BusyMonths < RoadNeed.Months || !towns.Contains(route.Other)) continue;
                Needs.Arose(race, town, "road");
                // Looked at once a year of traffic, from both ends.
                route.BusyMonths = 0;
                foreach (RouteTraffic back in route.Other.Needs.Routes)
                    if (back.Other == town) back.BusyMonths = 0;
                // Walked afresh: an earlier road this month may have changed the way.
                int road = new RoadDistances(race).Between(town, route.Other);
                int steps = grid.Steps(town.Location.x, town.Location.y, route.Other.Location.x, route.Other.Location.y);
                if (road >= 0 && road <= Detour * steps) continue;
                if (!Lay(map, links, (town.Location.x, town.Location.y), (route.Other.Location.x, route.Other.Location.y))) continue;
                if (town.Linked || route.Other.Linked) town.Linked = route.Other.Linked = true;
                Needs.Finished(race, town, "road");
                race.explorationManager?.Log($"{town.Name} and {route.Other.Name} laid a road for their trade");
                laid = true;
            }
        }
        return laid;
    }

    // Lays the easiest road between two tiles; false when there's no way over land.
    public static bool Lay(TileLayer<Block> map, TileLayer<byte> links, (int x, int y) from, (int x, int y) to)
    {
        IGrid grid = map.Grid;
        List<(int x, int y)> path = FindPath(grid, map, links, from, to);
        if (path == null) return false;
        for (int i = 1; i < path.Count; i++)
        {
            var (a, b) = (path[i - 1], path[i]);
            int side = grid.SideTo(a.x, a.y, b.x, b.y);
            links[a.x, a.y] |= GameManager.RoadBit(side);
            links[b.x, b.y] |= GameManager.RoadBit(grid.Opposite(side));
        }
        return true;
    }

    // The cost of putting a road on the tile; null where no road can go.
    public static float? Cost(Block block, bool onRoad)
    {
        if (ExpeditionManager.IsWater(block) || block.blockType == Blocktype.Peak) return null;
        if (onRoad) return RoadCost;
        return ExpeditionManager.TerrainSlowness(block) + (block.isRiver ? RiverCost * Terrain.CrossingFactor(block) : 0f);
    }

    // A* over each tile's neighbours.
    private static List<(int x, int y)> FindPath(IGrid grid, TileLayer<Block> map, TileLayer<byte> links, (int x, int y) from, (int x, int y) to)
    {
        var best = new Dictionary<(int, int), float> { [from] = 0f };
        var cameFrom = new Dictionary<(int, int), (int x, int y)>();
        var open = new PriorityQueue<(int x, int y), float>();
        open.Enqueue(from, 0f);
        float Guess((int x, int y) p) => RoadCost * grid.Steps(p.x, p.y, to.x, to.y);

        while (open.TryDequeue(out var here, out float priority))
        {
            if (here == to)
            {
                var path = new List<(int x, int y)> { to };
                while (cameFrom.TryGetValue(path[^1], out var previous)) path.Add(previous);
                path.Reverse();
                return path;
            }
            float spent = best[here];
            if (priority > spent + Guess(here) + 1e-4f) continue;
            foreach (var next in grid.Neighbours(here.x, here.y))
            {
                // The settlements themselves can always be reached.
                float? cost = next == to ? 1f : Cost(map[next.x, next.y], links[next.x, next.y] != 0);
                if (cost == null) continue;
                float total = spent + cost.Value;
                if (best.TryGetValue(next, out float known) && known <= total) continue;
                best[next] = total;
                cameFrom[next] = here;
                open.Enqueue(next, total + Guess(next));
            }
        }
        return null;
    }
}
