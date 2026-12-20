using System;
using System.Collections.Generic;
using System.Linq;
using static MapData;

// Roads between a race's settlements, drawn on the map (GameManager.roadLinks). Once the race
// knows Trails & Paths, each settlement is joined to the nearest one already on the network,
// the first settlement being where it starts: of the nearest few, the one the cheapest road
// reaches. The road takes the cheapest way over land: level ground before climbs (a steep step
// costs far more than two gentle ones), open ground before forest and swamp, existing road
// before new, and a river is paid for only where the road crosses it. Nothing is free: a road is
// a project that builders lay step by step, and a bridge takes wood. A settlement with no way
// over land to the nearest few stays off the network.
// A road being laid: the tiles from one settlement to the other, what each step costs, and how far the work has got.
public class RoadProject
{
    public Town From, To;
    public List<(int x, int y)> Path;
    public List<int> Labour, Wood; // for the step from Path[i] to Path[i + 1]
    public int Next, Progress;
    public bool BridgePaid, ForTrade, Waiting;
    // A settlement's own road out to a site it works (see Tracks), not one to another settlement.
    public bool ToSite;
    public List<Job> Jobs = new List<Job>();

    public bool Done => Next >= Labour.Count;
}

public static class Roads
{
    public const string Tech = "trails";

    // Cost of a tile already on a road, and of bridging a river of size 1 (more for bigger ones: Terrain.CrossingFactor).
    public const float RoadCost = 0.4f, RiverCost = 3f, StreamCost = 0.5f, ForestCost = 2f;
    // Builder stamina-days for each unit of cost, wood for a bridge over a river of size 1, and a road crew's size.
    public const int LabourPerCost = 300, BridgeWood = 60, Crew = 4, Priority = 15;
    // How many of the nearest settlements a new road is priced to, and the most a road may cost: the search stops there.
    public const int Candidates = 6;
    public const float TooDear = 300f;
    // The most of a slope that builders pay for in work: above this it only weighs against choosing the way.
    public const float SlopeWork = 8f;

    // The most a road may climb or drop in one step, in metres: more as the race learns to cut and bank.
    public static int MaxClimb(TechnologyManager tech) =>
        tech?.Knows("trade_routes") == true ? 600 : tech?.Knows("roads") == true ? 400 : tech?.Knows("masonry") == true ? 300 : 200;

    // Plans roads for settlements that aren't on the network yet, and for busy trade routes; the work is done in Day.
    public static void Month(RaceManager race)
    {
        var map = race.gameManager?.gameMapBlocks;
        var links = race.gameManager?.roadLinks;
        if (map == null || links == null || race.technology?.Knows(Tech) != true) return;

        IGrid grid = race.Grid;
        var towns = race.buildingManager.AllTowns;
        towns[0].OnRoad = towns[0].Linked = true;
        // Once a year those with no way found are looked at again: the race may have learned to climb higher.
        if (race.timeCounter.currentMonth % 12 == 0)
            foreach (Town town in towns.Where(t => !t.Linked && !race.RoadWorks.Any(w => w.From == t)))
                town.OnRoad = false;
        foreach (Town town in towns.Where(t => !t.OnRoad).ToList())
        {
            var near = towns.Where(t => t != town && t.Linked)
                .OrderBy(t => grid.Steps(t.Location.x, t.Location.y, town.Location.x, town.Location.y))
                .Take(Candidates);
            RoadProject best = null;
            float cheapest = float.MaxValue;
            foreach (Town other in near)
            {
                RoadProject plan = Plan(map, links, (town.Location.x, town.Location.y), (other.Location.x, other.Location.y), out float cost, race.gameManager.heights, MaxClimb(race.technology));
                if (plan == null || cost >= cheapest) continue;
                (best, cheapest, plan.From, plan.To) = (plan, cost, town, other);
            }
            town.OnRoad = true;
            if (best != null) race.RoadWorks.Add(best);
        }
        Busy(race, map, links);
    }

    // A busy route gets a road of its own where there is none, or only a roundabout one (see RoadNeed).
    public const float Detour = 1.25f;

    private static void Busy(RaceManager race, TileLayer<Block> map, TileLayer<byte> links)
    {
        if (race.technology?.Knows("the_wheel") != true) return;
        IGrid grid = race.Grid;
        var towns = race.buildingManager.AllTowns;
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
                if (race.RoadWorks.Any(w => (w.From == town && w.To == route.Other) || (w.From == route.Other && w.To == town))) continue;
                int road = new RoadDistances(race).Between(town, route.Other);
                int steps = grid.Steps(town.Location.x, town.Location.y, route.Other.Location.x, route.Other.Location.y);
                if (road >= 0 && road <= Detour * steps) continue;
                RoadProject plan = Plan(map, links, (town.Location.x, town.Location.y), (route.Other.Location.x, route.Other.Location.y), out _, race.gameManager.heights, MaxClimb(race.technology));
                if (plan == null) continue;
                (plan.From, plan.To, plan.ForTrade) = (town, route.Other, true);
                race.RoadWorks.Add(plan);
            }
        }
    }

    // Gives each road under way a crew from the builders the building sites leave over (the first always gets one).
    public static void Staff(RaceManager race, int left)
    {
        var towns = race.buildingManager.AllTowns;
        foreach (RoadProject work in race.RoadWorks.ToList())
        {
            if (towns.Contains(work.From) && towns.Contains(work.To)) continue;
            SetCrew(race, work, 0);
            race.RoadWorks.Remove(work);
        }
        for (int i = 0; i < race.RoadWorks.Count; i++)
        {
            RoadProject work = race.RoadWorks[i];
            int want = Math.Max(0, Math.Min(work.Waiting ? 1 : Crew, left));
            if (i == 0) want = Math.Max(1, want);
            left -= want;
            SetCrew(race, work, want);
        }
    }

    private static void SetCrew(RaceManager race, RoadProject work, int want)
    {
        while (work.Jobs.Count < want)
        {
            var job = new Job("Lay road", GameResource.Builder, 0, Priority, null);
            work.Jobs.Add(job);
            race.jobManager.AddJob(job);
        }
        while (work.Jobs.Count > want)
        {
            Job job = work.Jobs.FirstOrDefault(j => j.AssignedCharacter == null) ?? work.Jobs[^1];
            work.Jobs.Remove(job);
            race.jobManager.RemoveJob(race, job);
        }
    }

    // A day's work on every road: each finished step shows on the map at once.
    public static void Day(RaceManager race)
    {
        if (race.RoadWorks.Count == 0) return;
        bool laid = false;
        foreach (RoadProject work in race.RoadWorks.ToList())
        {
            float builders = 0f;
            foreach (Job job in work.Jobs)
                if (job.AssignedCharacter != null && (race.travel == null || race.travel.IsAt(job.AssignedCharacter, work.From)))
                    builders += ProfessionManager.SkillOf(race, job);
            int labour = (int)Math.Round(builders * race.raceProperties.Stamina
                                         * CharacterFunctions.TechMultiplier(race, TechEffect.BuildSpeed));
            laid |= Advance(race, work, labour);
            if (!work.Done) continue;

            SetCrew(race, work, 0);
            race.RoadWorks.Remove(work);
            if (work.From.Linked || work.To.Linked) work.From.Linked = work.To.Linked = true;
            if (!work.ForTrade) continue;
            Needs.Finished(race, work.From, "road");
            race.explorationManager?.Log($"{work.From.Name} and {work.To.Name} laid a road for their trade");
        }
        if (laid) race.gameManager.UpdateBuildingOverlay();
    }

    // Puts labour into a road, its bridges' wood out of the store of the settlement that began it. True when a step was finished.
    public static bool Advance(RaceManager race, RoadProject work, int labour)
    {
        var links = race.gameManager.roadLinks;
        bool laid = false;
        work.Waiting = false;
        while (!work.Done)
        {
            var (a, b) = (work.Path[work.Next], work.Path[work.Next + 1]);
            if (work.Wood[work.Next] > 0 && !work.BridgePaid)
            {
                int wood = work.Wood[work.Next];
                if (BuildingMaterial.Stock(work.From.Store, BuildingMaterial.Wood) < wood) { work.Waiting = true; break; }
                BuildingMaterial.Take(ref work.From.Store, BuildingMaterial.Wood, wood);
                race.gameManager.Ledger?.Out(BuildingMaterial.Wood, Ledger.Built, wood);
                work.BridgePaid = true;
            }
            int used = Math.Min(labour, work.Labour[work.Next] - work.Progress);
            work.Progress += used;
            labour -= used;
            if (work.Progress < work.Labour[work.Next]) break;
            Link(links, a, b);
            laid = true;
            work.Next++;
            work.Progress = 0;
            work.BridgePaid = false;
        }
        return laid;
    }

    private static void Link(TileLayer<byte> links, (int x, int y) a, (int x, int y) b)
    {
        IGrid grid = links.Grid;
        int side = grid.SideTo(a.x, a.y, b.x, b.y);
        links[a.x, a.y] |= GameManager.RoadBit(side);
        links[b.x, b.y] |= GameManager.RoadBit(grid.Opposite(side));
    }

    // Lays the cheapest road between two tiles at once, free: for tests. False when there's no way over land.
    public static bool Lay(TileLayer<Block> map, TileLayer<byte> links, (int x, int y) from, (int x, int y) to, int[] heights = null)
    {
        RoadProject plan = Plan(map, links, from, to, out _, heights);
        if (plan == null) return false;
        for (int i = 1; i < plan.Path.Count; i++) Link(links, plan.Path[i - 1], plan.Path[i]);
        return true;
    }

    // The cost of the ground of a tile for a road; null where no road can go.
    public static float? Cost(Block block, bool onRoad)
    {
        if (ExpeditionManager.IsWater(block) || block.blockType == Blocktype.Peak) return null;
        if (onRoad) return RoadCost;
        float cost = block.blockType switch
        {
            Blocktype.Swamp or Blocktype.Swamplowland => 3f,
            Blocktype.Mountain or Blocktype.Snow => 2f,
            _ => 1f,
        };
        if (block.isSnowCovered) cost *= ExpeditionManager.SnowCoverHardship;
        if (block.hasWood || block.hasBonusWood) cost += ForestCost;
        return cost;
    }

    // What crossing a tile's water adds: a ford over a stream, else a bridge, dearer the bigger the river.
    public static float CrossingCost(Block block) => block.isRiver ? RiverCost * Terrain.CrossingFactor(block) : StreamCost;

    // What climbing or dropping from one tile to the next adds: it grows with the square of the slope, so two gentle
    // steps cost less than one steep one.
    public static float SlopeCost(int from, int to)
    {
        float climb = Math.Abs(to - from) / 100f;
        return climb + 2f * climb * climb;
    }

    // Whether a road that comes in by one side of a tile and leaves by another has the tile's river between them.
    public static bool Crosses(int riverSides, int cameBy, int leaveBy)
    {
        if (riverSides == 0 || cameBy < 0 || cameBy == leaveBy) return false;
        bool Between(int a, int b)
        {
            for (int s = (a + 1) % 6; s != b; s = (s + 1) % 6)
                if ((riverSides & (1 << s)) != 0) return true;
            return false;
        }
        return Between(cameBy, leaveBy) && Between(leaveBy, cameBy);
    }

    // The cheapest road between two tiles, as a project not yet given to anyone; null with no way over land. A* over
    // (tile, the side it was entered by), as whether a river is crossed depends on both sides.
    public static RoadProject Plan(TileLayer<Block> map, TileLayer<byte> links, (int x, int y) from, (int x, int y) to, out float total, int[] heights = null, int maxClimb = int.MaxValue)
    {
        IGrid grid = map.Grid;
        var start = (from.x, from.y, side: -1);
        var best = new Dictionary<(int x, int y, int side), float> { [start] = 0f };
        var cameFrom = new Dictionary<(int x, int y, int side), ((int x, int y, int side) state, float cost, int wood)>();
        var open = new PriorityQueue<(int x, int y, int side), float>();
        open.Enqueue(start, 0f);
        float Guess(int x, int y) => RoadCost * grid.Steps(x, y, to.x, to.y);
        total = 0f;

        while (open.TryDequeue(out var here, out float priority))
        {
            float spent = best[here];
            if (here.x == to.x && here.y == to.y)
            {
                total = spent;
                var path = new List<(int x, int y)> { to };
                var labour = new List<int>();
                var wood = new List<int>();
                for (var at = here; cameFrom.TryGetValue(at, out var step); at = step.state)
                {
                    path.Add((step.state.x, step.state.y));
                    labour.Add((int)Math.Round(step.cost * LabourPerCost));
                    wood.Add(step.wood);
                }
                path.Reverse();
                labour.Reverse();
                wood.Reverse();
                return new RoadProject { Path = path, Labour = labour, Wood = wood };
            }
            if (priority > spent + Guess(here.x, here.y) + 1e-4f) continue;
            Block block = map[here.x, here.y];
            foreach (var (x, y) in grid.Neighbours(here.x, here.y))
            {
                Block there = map[x, y];
                bool laid = (links[here.x, here.y] & GameManager.RoadBit(grid.SideTo(here.x, here.y, x, y))) != 0;
                // The settlements themselves can always be reached.
                float? ground = (x, y) == to ? 1f : Cost(there, links[x, y] != 0);
                if (ground == null) continue;
                // Too steep for them, unless a road is there already.
                int climb = heights == null ? 0 : heights[grid.Index(x, y)] - heights[grid.Index(here.x, here.y)];
                if (!laid && Math.Abs(climb) > maxClimb) continue;
                float cost = ground.Value, build = 0f;
                int wood = 0;
                if (laid) cost = RoadCost;
                else
                {
                    float slope = heights == null ? 0f : SlopeCost(heights[grid.Index(here.x, here.y)], heights[grid.Index(x, y)]);
                    float river = 0f;
                    if (block.riverSides != 0)
                    {
                        if (Crosses(block.riverSides, here.side, grid.SideTo(here.x, here.y, x, y)))
                        {
                            river = CrossingCost(block);
                            if (block.isRiver) wood = (int)(BridgeWood * Terrain.CrossingFactor(block));
                        }
                    }
                    // A square map's river has no sides: it is bridged wherever the road enters it.
                    else if (there.isRiver && there.riverSides == 0) river = CrossingCost(there);
                    cost += slope + river;
                    build = cost - slope + Math.Min(slope, SlopeWork);
                }
                var next = (x, y, side: grid.SideTo(x, y, here.x, here.y));
                float sum = spent + cost;
                if (sum > TooDear) continue;
                if (best.TryGetValue(next, out float known) && known <= sum) continue;
                best[next] = sum;
                cameFrom[next] = (here, build, wood);
                open.Enqueue(next, sum + Guess(x, y));
            }
        }
        return null;
    }
}
