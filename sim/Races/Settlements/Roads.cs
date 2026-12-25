using System;
using System.Collections.Generic;
using System.Linq;
using static MapData;

// Roads between a race's settlements, drawn on the map (GameManager.roadLinks). On a planet they are planned and laid small
// hex by small hex (GameManager.smallRoads), so that they follow the ground as it is seen and turn gently, and the tiles'
// links are read off the line they take. Once the race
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
    public List<(int x, int y)> Path; // the tiles, on a square map; null on a planet, where Small has the way
    public List<int> Small;           // the small hexes
    public List<int> Labour, Wood;    // for each step from one of those to the next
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

    // On a planet: the most a road may climb or drop from one small hex to the next, in metres, whatever the race knows
    // (decision 260).
    public const int MaxStep = 25;
    // The most anybody walks up or down with a load from one small hex to the next, in metres (decision 286). As the planet is
    // drawn, 100 m is a slope of about 13 %, so this is one of 25 %, as steep as porters' and mule paths usually go.
    public const int MaxWalk = 200;
    // What each step along a river adds: the bank is soft and floods, but it is the way through a gorge.
    public const float BankCost = 0.1f;
    // The most a road may climb or drop in one step of a square map's tiles, in metres: more as the race learns to cut and bank.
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
                RoadProject plan = Plan(race.gameManager, (town.Location.x, town.Location.y), (other.Location.x, other.Location.y), out float cost, MaxClimb(race.technology));
                if (plan == null || cost >= cheapest) continue;
                (best, cheapest, plan.From, plan.To) = (plan, cost, town, other);
            }
            town.OnRoad = true;
            if (best != null) race.RoadWorks.Add(best);
        }
        Busy(race);
    }

    // A busy route gets a road of its own where there is none, or only a roundabout one (see RoadNeed).
    public const float Detour = 1.25f;

    private static void Busy(RaceManager race)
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
                RoadProject plan = Plan(race.gameManager, (town.Location.x, town.Location.y), (route.Other.Location.x, route.Other.Location.y), out _, MaxClimb(race.technology));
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
        bool laid = false;
        work.Waiting = false;
        while (!work.Done)
        {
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
            if (work.Small != null) LinkSmall(race.gameManager, work.Small[work.Next], work.Small[work.Next + 1]);
            else Link(race.gameManager.roadLinks, work.Path[work.Next], work.Path[work.Next + 1]);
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

    // Joins two neighbouring small hexes, and their tiles where the road passes from one to the next.
    private static void LinkSmall(GameManager game, int a, int b)
    {
        int side = game.small.SideTo(a, b);
        game.smallRoads[a] = (byte)(game.smallRoads.GetValueOrDefault(a) | 1 << side);
        game.smallRoads[b] = (byte)(game.smallRoads.GetValueOrDefault(b) | 1 << (side + 3) % 6);
        int from = SmallGround.Tile(a), to = SmallGround.Tile(b);
        if (from != to) Link(game.roadLinks, game.Grid.TileAt(from), game.Grid.TileAt(to));
    }

    // A road between two tiles as a project: over the small hexes where the map has them, else tile by tile.
    public static RoadProject Plan(GameManager game, (int x, int y) from, (int x, int y) to, out float total, int maxClimb)
    {
        if (game.small == null) return Plan(game.gameMapBlocks, game.roadLinks, from, to, out total, game.heights, maxClimb);
        IGrid grid = game.Grid;
        var way = Route(game, grid.Index(from.x, from.y), grid.Index(to.x, to.y), Math.Min(maxClimb, MaxStep), game.smallRoads, out total);
        return way == null ? null : new RoadProject { Small = way.Value.cells, Labour = way.Value.labour, Wood = way.Value.wood };
    }

    // Small hexes are a third of a tile's step apart, so each costs that much of one.
    private const float SmallStep = 1f / 3f;
    // What turning adds, gently (60 degrees) and sharply (120). Turning back isn't done.
    public const float Turn = 0.03f, SharpTurn = 0.4f;
    // A small lake's hex inside a tile of land is crossed by a causeway.
    private const float SmallWaterCost = 6f;
    // Where a footpath already runs the ground is trodden and cleared: a road along it is this much of the work.
    public const float TrodCost = 0.7f;

    // The cheapest way from the middle of one tile to the middle of another, small hex by small hex, with what each step
    // takes to build; null with no way. roads are those already laid. A* over (small hex, the side it was entered by), for
    // turns and river crossings. The search is bounded, so that a place there is no way to doesn't cost the whole continent.
    public static (List<int> cells, List<int> labour, List<int> wood)? Route(GameManager game, int fromTile, int toTile, int maxStep,
        Dictionary<int, byte> roads, out float total, int start = -1, int goal = -1)
    {
        SmallGround small = game.small;
        TileLayer<Block> map = game.gameMapBlocks;
        IGrid grid = game.Grid;
        var (fromX, fromY) = grid.TileAt(fromTile);
        var (toX, toY) = grid.TileAt(toTile);
        if (start < 0) start = SmallGround.Middle(fromTile);
        if (goal < 0) goal = SmallGround.Middle(toTile);
        // A state is the small hex * 7 + the side it was entered by + 1 (0 at the start).
        var best = new Dictionary<int, float> { [start * 7] = 0f };
        var cameFrom = new Dictionary<int, (int state, float build, int wood)>();
        var open = new PriorityQueue<int, (float, int)>();
        open.Enqueue(start * 7, (0f, start * 7));
        float Guess(int cell)
        {
            var (x, y) = grid.TileAt(SmallGround.Tile(cell));
            return 0.6f * Math.Max(0, grid.Steps(x, y, toX, toY) - 1);
        }
        total = 0f;
        int left = 40000 + 5000 * grid.Steps(fromX, fromY, toX, toY);

        while (left-- > 0 && open.TryDequeue(out int here, out var priority))
        {
            float spent = best[here];
            int cell = here / 7, cameBy = here % 7 - 1;
            if (cell == goal)
            {
                total = spent;
                var cells = new List<int> { goal };
                var labour = new List<int>();
                var wood = new List<int>();
                for (int at = here; cameFrom.TryGetValue(at, out var step); at = step.state)
                {
                    cells.Add(step.state / 7);
                    labour.Add((int)Math.Round(step.build * LabourPerCost));
                    wood.Add(step.wood);
                }
                cells.Reverse();
                labour.Reverse();
                wood.Reverse();
                return (cells, labour, wood);
            }
            if (priority.Item1 > spent + Guess(cell) + 1e-4f) continue;
            int river = small.Rivers[cell];
            for (int side = 0; side < 6; side++)
            {
                if (side == cameBy) continue;
                int next = small.Neighbours[cell * 6 + side];
                bool laid = roads != null && (roads.GetValueOrDefault(cell) & (1 << side)) != 0;
                int tile = SmallGround.Tile(next);
                var (x, y) = grid.TileAt(tile);
                Block block = map[x, y];
                // Only over tiles a road can go on, and the settlements' own.
                if (tile != toTile && tile != fromTile && Cost(block, false) == null) continue;
                SmallGround.Kind kind = small.Land[next];
                if (kind == SmallGround.Kind.Peak && next != goal && !laid) continue;
                int climb = small.Heights[next] - small.Heights[cell];
                if (!laid && Math.Abs(climb) > maxStep) continue;

                float ground = RoadCost * SmallStep, build = 0f, turn = 0f;
                int timber = 0;
                if (cameBy >= 0)
                {
                    int bend = (side - cameBy + 6) % 6;
                    turn = bend == 3 ? 0f : bend == 2 || bend == 4 ? Turn : SharpTurn;
                }
                if (!laid)
                {
                    ground = kind switch
                    {
                        SmallGround.Kind.Forest => 1f + ForestCost,
                        SmallGround.Kind.Swamp => 3f,
                        SmallGround.Kind.Rough => 2f,
                        SmallGround.Kind.Water => SmallWaterCost,
                        _ => 1f,
                    } * SmallStep;
                    if (block.isSnowCovered) ground *= ExpeditionManager.SnowCoverHardship;
                    // The same slope costs the same as over a tile's one step.
                    float rise = Math.Abs(climb) / 100f, slope = rise + 12f * rise * rise;
                    float water = 0f;
                    if (river != 0 && Crosses(river, cameBy, side))
                    {
                        int size = small.RiverSize[cell];
                        if (size == 0) water = StreamCost;
                        else
                        {
                            float factor = Terrain.CrossingFactor(size);
                            water = RiverCost * factor;
                            timber = (int)(BridgeWood * factor);
                        }
                    }
                    if (kind != SmallGround.Kind.Water && (game.smallTrails.GetValueOrDefault(cell) & (1 << side)) != 0) ground *= TrodCost;
                    if ((river & (1 << side)) != 0) ground += BankCost; // along the bank
                    ground += slope + water;
                    build = ground - slope + Math.Min(slope, SlopeWork * SmallStep);
                }

                int state = next * 7 + (side + 3) % 6 + 1;
                float sum = spent + ground + turn;
                if (sum > TooDear) continue;
                if (best.TryGetValue(state, out float known) && known <= sum) continue;
                best[state] = sum;
                cameFrom[state] = (here, build, timber);
                open.Enqueue(state, (sum + Guess(next), state));
            }
        }
        return null;
    }

    // Traces roads that are only known tile by tile (an older save's) over the small hexes, so that they can be seen.
    public static void Retrace(GameManager game)
    {
        if (game.small == null || game.roadLinks == null || game.smallRoads.Count > 0) return;
        IGrid grid = game.Grid;
        var pairs = new List<(int a, int b)>();
        for (int n = 0; n < grid.Count; n++)
        {
            var (x, y) = grid.TileAt(n);
            byte bits = game.roadLinks[x, y];
            if (bits == 0) continue;
            foreach (var (nx, ny) in grid.Neighbours(x, y))
                if (grid.Index(nx, ny) > n && (bits & GameManager.RoadBit(grid.SideTo(x, y, nx, ny))) != 0) pairs.Add((n, grid.Index(nx, ny)));
        }
        foreach (var (a, b) in pairs)
        {
            var way = Route(game, a, b, int.MaxValue / 2, game.smallRoads, out _);
            if (way == null) continue;
            var cells = way.Value.cells;
            for (int i = 1; i < cells.Count; i++) LinkSmall(game, cells[i - 1], cells[i]);
        }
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
        return climb + 4f * climb * climb;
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
