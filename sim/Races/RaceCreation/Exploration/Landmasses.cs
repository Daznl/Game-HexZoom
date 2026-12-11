using System.Collections.Generic;
using System.Runtime.CompilerServices;
using RaceProgression.Compat;
using static MapData;

// Which landmass each land tile is on (land joined over land, side to side), worked out the
// first time a tile of it is asked about and shared by every race on the same map.
public static class Landmasses
{
    private class Index
    {
        public readonly Dictionary<(int x, int y), int> Id = new Dictionary<(int x, int y), int>();
        public readonly List<int> Size = new List<int>();
    }

    private static readonly ConditionalWeakTable<Dictionary<GenericCoordinate, Block>, Index> indexes =
        new ConditionalWeakTable<Dictionary<GenericCoordinate, Block>, Index>();

    private static readonly (int dx, int dy)[] Steps = { (1, 0), (-1, 0), (0, 1), (0, -1) };

    // The landmass (x, y) is on; -1 for water or off the map.
    public static int Of(Dictionary<GenericCoordinate, Block> map, int x, int y)
    {
        if (map == null) return -1;
        Index index = indexes.GetValue(map, _ => new Index());
        lock (index)
        {
            if (index.Id.TryGetValue((x, y), out int id)) return id;
            if (!map.TryGetValue(new GenericCoordinate(x, y), out Block start) || ExpeditionManager.IsWater(start)) return -1;
            id = index.Size.Count;
            var queue = new Queue<(int x, int y)>();
            queue.Enqueue((x, y));
            index.Id[(x, y)] = id;
            int size = 0;
            while (queue.Count > 0)
            {
                var (cx, cy) = queue.Dequeue();
                size++;
                foreach (var (dx, dy) in Steps)
                {
                    var n = (cx + dx, cy + dy);
                    if (index.Id.ContainsKey(n)) continue;
                    if (!map.TryGetValue(new GenericCoordinate(n.Item1, n.Item2), out Block b) || ExpeditionManager.IsWater(b)) continue;
                    index.Id[n] = id;
                    queue.Enqueue(n);
                }
            }
            index.Size.Add(size);
            return id;
        }
    }

    // Land tiles on the landmass (x, y) is on (0 for water).
    public static int SizeOf(Dictionary<GenericCoordinate, Block> map, int x, int y)
    {
        int id = Of(map, x, y);
        if (id < 0) return 0;
        Index index = indexes.GetValue(map, _ => new Index());
        lock (index) return index.Size[id];
    }
}
