#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace HexZoom
{
    /// <summary>The fish, one bit each in a hex's fish (in this order: add new ones at the end; the shader reads the numbers).</summary>
    public enum FishKind
    {
        Sardine, Herring, Cod, Mackerel, Tuna, Shark, Ray, ReefFish, Salmon,
        Trout, Carp, Pike, Catfish, Tilapia,
    }

    /// <summary>
    /// Where fish and coral reefs are, worked out on level 3 from the generated world, like <see cref="Wildlife"/>: nothing is
    /// stored in the world file and painting doesn't move them. Sea fish go by the warmth and depth of the water, since the seas
    /// are joined. Fresh water fish can't cross the sea: each arises in a few places, spreads over that land through country that
    /// suits it, and lives in its rivers and lakes. Reefs grow as coral does, in warm, shallow, clear sea: by a coast or along the
    /// shelf's edge, and not where a river clouds the water.
    /// </summary>
    public static class Sealife
    {
        public const int Level = 3;
        public const int Kinds = 14;
        private const FishKind FirstFresh = FishKind.Trout;

        /// <summary>What each is called, by FishKind.</summary>
        public static readonly string[] Names =
        {
            "sardines", "herring", "cod", "mackerel", "tuna", "sharks", "rays", "reef fish", "salmon",
            "trout", "carp", "pike", "catfish", "tilapia",
        };

        /// <summary>The names of the fish in a hex's bits.</summary>
        public static List<string> Named(int fish) => Names.Where((name, i) => (fish & 1 << i) != 0).ToList();

        private const int ReefWarmth = 210;      // the coolest sea coral grows in, tenths of a degree on average over the year
        private const int BigRiverSilt = 3;      // how many hexes round a river's mouth its mud keeps coral away
        private const int ReefPatches = 55;      // out of 100 places fit for coral, how many have a reef
        private const ulong Salt = 0xF154;

        /// <summary>For each level 3 hex, the fish there as bits, and whether it has a coral reef.</summary>
        public static (int[] Fish, bool[] Reefs) Live(WorldMap map, int seed)
        {
            Land[] lands = map.Lands[Level];
            WaterKind[] waters = map.Waters[Level];
            byte[] rivers = map.Rivers[Level], outlets = map.Outlets[Level];
            int[] neighbours = map.Neighbours[Level], temperatures = map.Temperatures[Level];
            int count = lands.Length;

            bool Wet(int n) => lands[n] <= Land.ShallowWater;
            bool Sea(int n) => Wet(n) && waters[n] == WaterKind.Ocean;

            // Where rivers cloud the sea: round their mouths, further for a bigger river.
            var silt = new int[count];
            var queue = new Queue<int>();
            for (int n = 0; n < count; n++)
            {
                if (Wet(n) || rivers[n] >> 6 == 0) continue;
                for (int side = 0; side < 6; side++)
                {
                    if ((outlets[n] & 1 << side) == 0) continue;
                    int next = neighbours[6 * n + side];
                    int far = (rivers[n] >> 6) >= 2 ? BigRiverSilt : 1;
                    if (Sea(next) && silt[next] < far) { silt[next] = far; queue.Enqueue(next); }
                }
            }
            while (queue.Count > 0)
            {
                int n = queue.Dequeue();
                if (silt[n] <= 1) continue;
                for (int side = 0; side < 6; side++)
                {
                    int next = neighbours[6 * n + side];
                    if (Sea(next) && silt[next] < silt[n] - 1) { silt[next] = silt[n] - 1; queue.Enqueue(next); }
                }
            }

            var reefs = new bool[count];
            var coast = new bool[count];
            ulong reefSalt = Mix(Salt ^ (ulong)(uint)seed);
            for (int n = 0; n < count; n++)
            {
                if (!Sea(n)) continue;
                bool edge = false;
                for (int side = 0; side < 6; side++)
                {
                    int next = neighbours[6 * n + side];
                    if (!Wet(next)) coast[n] = true;
                    else if (lands[next] < Land.ShallowWater) edge = true;
                }
                // A fringing reef by the shore, or a barrier where the shallows drop away.
                reefs[n] = lands[n] == Land.ShallowWater && (coast[n] || edge) && temperatures[n] >= ReefWarmth && silt[n] == 0
                    && Mix(reefSalt ^ (ulong)n) % 100 < ReefPatches;
            }

            var fish = new int[count];
            var dice = Mix(Salt + 1 ^ (ulong)(uint)seed);
            for (int n = 0; n < count; n++)
            {
                int t = temperatures[n];
                if (Sea(n))
                {
                    bool shelf = lands[n] == Land.ShallowWater;
                    bool deep = lands[n] == Land.DeepWater;
                    void Put(FishKind kind, bool suits, int percent)
                    {
                        if (suits && Mix(dice ^ Mix((ulong)n * 31 + (ulong)kind)) % 100 < (ulong)percent) fish[n] |= 1 << (int)kind;
                    }
                    Put(FishKind.Sardine, !deep && t >= 120 && t <= 250, shelf || coast[n] ? 60 : 15);
                    Put(FishKind.Herring, !deep && t >= 20 && t <= 130, shelf || coast[n] ? 60 : 15);
                    Put(FishKind.Cod, shelf && t >= -20 && t <= 100, 55);
                    Put(FishKind.Mackerel, t >= 80 && t <= 200, deep ? 8 : 30);
                    Put(FishKind.Tuna, !shelf && t >= 160, deep ? 14 : 22);
                    Put(FishKind.Shark, t >= 100, shelf ? 10 : 4);
                    Put(FishKind.Ray, shelf && t >= 160, 14);
                    Put(FishKind.ReefFish, reefs[n], 100);
                    Put(FishKind.Salmon, coast[n] && t >= -20 && t <= 110, 30);
                }
            }

            // Fresh water: spread over the land it lives on, then only in that land's rivers and lakes.
            var suits = new bool[count];
            for (var kind = FishKind.Salmon; kind < (FishKind)Kinds; kind++)
            {
                var (origins, low, high) = kind switch
                {
                    FishKind.Salmon => (3, -40, 110),
                    FishKind.Trout => (4, -40, 140),
                    FishKind.Carp => (3, 80, 230),
                    FishKind.Pike => (2, -20, 130),
                    FishKind.Catfish => (4, 150, 320),
                    _ => (2, 200, 320),
                };
                for (int n = 0; n < count; n++)
                    suits[n] = (!Wet(n) || waters[n] == WaterKind.Lake) && lands[n] != Land.IceCap && temperatures[n] >= low && temperatures[n] <= high;
                ulong salt = Mix(Mix(Salt + 2 + (ulong)kind) ^ (ulong)(uint)seed);
                var candidates = Enumerable.Range(0, count).Where(n => suits[n] && (waters[n] == WaterKind.Lake || rivers[n] != 0))
                    .OrderBy(n => Mix(salt ^ (ulong)n)).ToList();
                var range = new bool[count];
                int arisen = 0;
                foreach (int start in candidates)
                {
                    if (arisen >= origins) break;
                    if (range[start]) continue;
                    arisen++;
                    range[start] = true;
                    queue.Enqueue(start);
                    while (queue.Count > 0)
                    {
                        int n = queue.Dequeue();
                        for (int side = 0; side < 6; side++)
                        {
                            int next = neighbours[6 * n + side];
                            if (range[next] || !suits[next]) continue;
                            range[next] = true;
                            queue.Enqueue(next);
                        }
                    }
                }
                for (int n = 0; n < count; n++)
                    if (range[n] && (waters[n] == WaterKind.Lake ? Wet(n) : !Wet(n) && rivers[n] != 0)) fish[n] |= 1 << (int)kind;
            }
            return (fish, reefs);
        }

        /// <summary>Whether a kind lives in rivers and lakes (salmon live in both them and the sea).</summary>
        public static bool Fresh(FishKind kind) => kind >= FirstFresh;

        // splitmix64: the same spread of numbers on every machine.
        private static ulong Mix(ulong x)
        {
            x += 0x9E3779B97F4A7C15UL;
            x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
            x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
            return x ^ (x >> 31);
        }
    }
}
