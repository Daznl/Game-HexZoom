using System.Collections.Generic;
using System.Runtime.CompilerServices;
using static MapData;

// How goods get from one settlement to another (docs/REAL_WORLD_PLAN.md, package S4): on a porter's back, a pack animal,
// a cart on a trail or a road, a river boat or a sea ship. Each mode has a carrying power compared with a porter; the
// further and the weaker, the dearer the carriage and the more of a food load is eaten and spoilt on the way.
public enum CarryMode { Porter, PackAnimal, TrailCart, RoadCart, RiverBoat, SeaShip }

// The best way between two settlements: how, and how many tiles.
public struct CarryWay
{
    public CarryMode Mode;
    public float Tiles;
    public float Power => Transport.Power(Mode);
    public bool ByWater => Mode is CarryMode.RiverBoat or CarryMode.SeaShip;
    // The tiles as a porter would feel them: what carriage costs and what is lost go by this.
    public float Effort => Tiles / Power;
    // Of food sent, the share that arrives.
    public float Delivered => 1f / (1f + Effort * Transport.LossPerTile);
}

public static class Transport
{
    // A porter's load loses this much of what arrives for each tile: half of it is gone after 20 tiles.
    public const float LossPerTile = 0.05f;

    public static float Power(CarryMode mode) => mode switch
    {
        CarryMode.PackAnimal => 2f,
        CarryMode.TrailCart => 3f,
        CarryMode.RoadCart => 5f,
        CarryMode.RiverBoat => 15f,
        CarryMode.SeaShip => 25f,
        _ => 1f,
    };

    public static string Name(CarryMode mode) => mode switch
    {
        CarryMode.PackAnimal => "pack animal",
        CarryMode.TrailCart => "cart",
        CarryMode.RoadCart => "cart on a road",
        CarryMode.RiverBoat => "river boat",
        CarryMode.SeaShip => "ship",
        _ => "porter",
    };

    // The best way for race to carry between two settlements. sameRace: roads are only a race's own. roads: the month's
    // road distances, so that many pairs don't walk the network again and again (null: walk it now).
    public static CarryWay Way(RaceManager race, Town from, Town to, bool sameRace = true, RoadDistances roads = null)
    {
        IGrid grid = race.Grid;
        float straight = grid.Straight(from.Location.x, from.Location.y, to.Location.x, to.Location.y);
        TechnologyManager tech = race.technology;
        var best = new CarryWay { Mode = CarryMode.Porter, Tiles = straight };
        if (tech == null) return best;

        void Offer(CarryMode mode, float tiles)
        {
            var way = new CarryWay { Mode = mode, Tiles = tiles };
            if (way.Effort < best.Effort) best = way;
        }

        if (tech.Knows("animal_taming") && (tech.AnimalsAtHand == 0 || (tech.AnimalsAtHand & Animals.Carrying) != 0))
            Offer(CarryMode.PackAnimal, straight);
        if (sameRace && tech.Knows("the_wheel"))
        {
            int steps = (roads ?? new RoadDistances(race)).Between(from, to);
            if (steps >= 0) Offer(tech.Knows("roads") ? CarryMode.RoadCart : CarryMode.TrailCart, steps);
        }
        if (tech.Knows("rafts") && Waterways.Joined(race, from, to, fresh: true)) Offer(CarryMode.RiverBoat, straight);
        if (tech.Knows("sailing") && Waterways.Joined(race, from, to, fresh: false)) Offer(CarryMode.SeaShip, straight);
        return best;
    }
}

// Tiles by road between settlements. Made where it is used and thrown away: each start is walked once.
public class RoadDistances
{
    private readonly RaceManager race;
    private readonly Dictionary<(int, int), Dictionary<(int, int), int>> from = new Dictionary<(int, int), Dictionary<(int, int), int>>();

    public RoadDistances(RaceManager race) { this.race = race; }

    // Steps along the road from one settlement to the other; -1 where no road joins them.
    public int Between(Town a, Town b)
    {
        var links = race.gameManager?.roadLinks;
        if (links == null) return -1;
        var start = (a.Location.x, a.Location.y);
        if (!from.TryGetValue(start, out var steps)) from[start] = steps = Walk(links, start);
        return steps.TryGetValue((b.Location.x, b.Location.y), out int n) ? n : -1;
    }

    private Dictionary<(int, int), int> Walk(TileLayer<byte> links, (int x, int y) start)
    {
        IGrid grid = links.Grid;
        var steps = new Dictionary<(int, int), int>();
        if (!grid.Contains(start.x, start.y)) return steps;
        steps[start] = 0;
        var queue = new Queue<(int x, int y)>();
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            var here = queue.Dequeue();
            byte bits = links[here.x, here.y];
            if (bits == 0) continue;
            foreach (var next in grid.Neighbours(here.x, here.y))
            {
                if ((bits & GameManager.RoadBit(grid.SideTo(here.x, here.y, next.x, next.y))) == 0 || steps.ContainsKey(next)) continue;
                steps[next] = steps[here] + 1;
                queue.Enqueue(next);
            }
        }
        return steps;
    }
}

// Which stretches of water are joined: rivers and lakes (for river boats), and the sea (for ships). Worked out from the
// terrain alone as tiles are asked about, and only ever compared with one another, so it needs no saving.
public static class Waterways
{
    private class Index
    {
        public readonly Dictionary<(int x, int y), int> Fresh = new Dictionary<(int x, int y), int>();
        public readonly Dictionary<(int x, int y), int> Sea = new Dictionary<(int x, int y), int>();
        public int Next;
    }

    private static readonly ConditionalWeakTable<Dictionary<GenericCoordinate, Block>, Index> indexes =
        new ConditionalWeakTable<Dictionary<GenericCoordinate, Block>, Index>();

    private static bool IsFresh(Block b) => b != null && (b.isRiver || b.isLake);
    private static bool IsSea(Block b) => b != null && !b.isLake && ExpeditionManager.IsWater(b);

    // Whether water of the kind lies on or beside both settlements and joins them.
    public static bool Joined(RaceManager race, Town a, Town b, bool fresh)
    {
        var map = race.gameManager?.globalMap;
        if (map == null) return false;
        Index index = indexes.GetValue(map, _ => new Index());
        lock (index)
        {
            var at = At(race.Grid, map, index, a, fresh);
            return at.Count > 0 && At(race.Grid, map, index, b, fresh).Overlaps(at);
        }
    }

    private static HashSet<int> At(IGrid grid, Dictionary<GenericCoordinate, Block> map, Index index, Town town, bool fresh)
    {
        var found = new HashSet<int>();
        void Look(int x, int y)
        {
            int id = Of(grid, map, index, x, y, fresh);
            if (id >= 0) found.Add(id);
        }
        int tx = town.Location.x, ty = town.Location.y;
        if (grid.Contains(tx, ty)) Look(tx, ty);
        foreach (var (x, y) in grid.Touching(tx, ty)) Look(x, y);
        return found;
    }

    private static int Of(IGrid grid, Dictionary<GenericCoordinate, Block> map, Index index, int x, int y, bool fresh)
    {
        var ids = fresh ? index.Fresh : index.Sea;
        if (ids.TryGetValue((x, y), out int id)) return id;
        bool Is(int cx, int cy) => map.TryGetValue(new GenericCoordinate(cx, cy), out Block b) && (fresh ? IsFresh(b) : IsSea(b));
        if (!grid.Contains(x, y) || !Is(x, y)) return -1;
        id = index.Next++;
        var queue = new Queue<(int x, int y)>();
        queue.Enqueue((x, y));
        ids[(x, y)] = id;
        while (queue.Count > 0)
        {
            var (cx, cy) = queue.Dequeue();
            foreach (var n in grid.Neighbours(cx, cy))
            {
                if (ids.ContainsKey(n) || !Is(n.x, n.y)) continue;
                ids[n] = id;
                queue.Enqueue(n);
            }
        }
        return id;
    }
}
