using System;
using System.Collections.Generic;
using System.Linq;

namespace HexZoom
{
    /// <summary>
    /// The wild species, one bit each in a hex's animals (in this order: add new ones at the end). The simulation's own list
    /// (sim/Core/MapData/Animals.cs) has the same names in the same order.
    /// </summary>
    public enum Creature
    {
        SmallGame, Deer, Bison, Seal, Zebra,
        WildCattle, WaterBuffalo, WildBoar, WildSheep, WildGoat, WildHorse, WildAss, WildCamel, Guanaco, Reindeer, Junglefowl, Elephant, Wildcat, Bees,
        Wolf, BigCat, Bear,
    }

    /// <summary>
    /// Where each wild species lives, as resources lie where the world put them. A species arises in one or a few places that suit
    /// it and spreads over land from there: easily through country that suits it, slowly through country it can only get by in,
    /// with difficulty across country that doesn't suit it at all (where it does not stay), and never over water. So each is
    /// native to some lands and missing from others with the same climate. Worked out on level 3 from the generated land (painting
    /// doesn't move it) in whole numbers; nothing is stored in the world file.
    /// </summary>
    public static class Wildlife
    {
        public const int Level = 3;

        /// <summary>What each species is called, by Creature.</summary>
        public static readonly string[] Names =
        {
            "small game", "deer", "bison", "seals", "zebra", "wild cattle", "wild buffalo", "wild boar", "wild sheep", "wild goats",
            "wild horses", "wild asses", "wild camels", "guanacos", "reindeer", "junglefowl", "elephants", "wildcats", "wild bees",
            "wolves", "big cats", "bears",
        };

        /// <summary>The names of the species in a hex's bits.</summary>
        public static List<string> Named(int animals) => Names.Where((name, i) => (animals & 1 << i) != 0).ToList();

        // What a step costs while spreading, against a species' budget: a tile is about 60 km, so a budget of 90 is a continent.
        private const int GoodStep = 1, FairStep = 3, CrossingStep = 12;
        // An origin that leads to fewer tiles than this (a small island) is passed over, unless nothing better is found.
        private const int SmallestRange = 150;
        private const int Tries = 40;
        private const ulong Salt = 0xA411;

        private readonly struct Site
        {
            public readonly Land Land;
            public readonly int Temperature, Wet, Height;
            public readonly bool Coast;
            public Site(Land land, int temperature, int wet, int height, bool coast)
            {
                Land = land; Temperature = temperature; Wet = wet; Height = height; Coast = coast;
            }
        }

        /// <summary>How many origins a species has, and how far it spreads from each.</summary>
        private static (int origins, int budget) Spread(Creature animal) => animal switch
        {
            Creature.SmallGame => (8, 200),
            Creature.Deer => (4, 150),
            Creature.Wolf => (4, 150),
            Creature.Bear => (3, 120),
            Creature.BigCat => (3, 120),
            Creature.Bees => (3, 100),
            Creature.Seal => (4, 120),
            Creature.WildBoar => (2, 120),
            Creature.WildSheep or Creature.WildGoat or Creature.Wildcat or Creature.WildCattle => (2, 90),
            _ => (1, 90),
        };

        // 2 suits it, 1 it can get by, 0 it doesn't live there.
        private static int Suits(Creature animal, in Site s)
        {
            Land land = s.Land;
            int t = s.Temperature, wet = s.Wet;
            if (land == Land.IceCap || land == Land.Peak) return animal == Creature.Seal && s.Coast ? 1 : 0;
            bool open = land == Land.Land || land == Land.LowLand;
            bool rough = land == Land.Hill || land == Land.HighLand;
            bool mountain = land == Land.Mountain;
            bool forest = land == Land.Forest, jungle = land == Land.Jungle, swamp = land == Land.Swamp;
            bool tundra = land == Land.Tundra;
            bool desert = land == Land.Sand || land == Land.Dunes;
            static int By(bool good, bool fair) => good ? 2 : fair ? 1 : 0;

            switch (animal)
            {
                case Creature.SmallGame: return t < -150 ? 0 : By(!desert && !tundra && !mountain, true);
                case Creature.Deer: return t < -60 || t > 240 ? 0 : By(forest, open || rough || swamp);
                case Creature.Bison: return t < -20 || t > 170 ? 0 : By(open && wet >= 40 && wet < 120, rough || forest);
                case Creature.Seal: return !s.Coast || t > 90 ? 0 : By(t < 30, true);
                case Creature.Zebra: return t < 180 ? 0 : By(open && wet >= 30 && wet < 100, rough && wet < 100);
                case Creature.WildCattle: return t < 30 || t > 240 ? 0 : By(open && wet >= 60, forest || swamp || rough);
                case Creature.WaterBuffalo: return t < 180 ? 0 : By(swamp || (land == Land.LowLand && wet >= 100), jungle || (open && wet >= 80));
                case Creature.WildBoar: return t < 30 ? 0 : By(forest || swamp, jungle || ((open || rough) && wet >= 60));
                case Creature.WildSheep: return t < -20 || t > 200 ? 0 : By(rough && wet < 100, mountain || (open && wet < 60));
                case Creature.WildGoat: return t < -20 || t > 240 ? 0 : By(mountain || (rough && wet < 70), rough || (open && wet < 40) || (desert && wet >= 20));
                case Creature.WildHorse: return t < -40 || t > 140 ? 0 : By(open && wet >= 30 && wet < 90, rough && wet < 90);
                case Creature.WildAss: return t < 130 ? 0 : By((open || rough) && wet < 50, desert);
                case Creature.WildCamel: return t < 40 ? 0 : By(desert, (open || rough) && wet < 30);
                case Creature.Guanaco: return t > 180 ? 0 : By((mountain || land == Land.HighLand) && s.Height >= 1200, rough);
                case Creature.Reindeer: return t > 30 ? 0 : By(tundra, t < 0 && (open || rough || forest));
                case Creature.Junglefowl: return t < 190 ? 0 : By(jungle, forest);
                case Creature.Elephant: return t < 200 ? 0 : By(jungle || forest, (open || swamp) && wet >= 50);
                case Creature.Wildcat: return t < 100 ? 0 : By((open || rough) && wet < 60, desert || forest);
                case Creature.Bees: return t < 60 || wet < 50 ? 0 : By(forest || (open && wet >= 70), jungle || open || rough);
                case Creature.Wolf: return t > 200 ? 0 : By(forest || tundra, open || rough || mountain);
                case Creature.BigCat: return t < 180 ? 0 : By(jungle || (open && wet >= 30), forest || rough || swamp);
                case Creature.Bear: return t > 170 || t < -120 ? 0 : By(forest, rough || mountain || tundra);
                default: return 0;
            }
        }

        /// <summary>The animals living on each level 3 hex, as bits.</summary>
        public static int[] Live(WorldMap map, int seed)
        {
            Land[] lands = map.Lands[Level];
            WaterKind[] waters = map.Waters[Level];
            int[] neighbours = map.Neighbours[Level];
            int count = lands.Length;
            var land = new bool[count];
            var sites = new Site[count];
            for (int n = 0; n < count; n++)
            {
                land[n] = lands[n] > Land.ShallowWater;
                if (!land[n]) continue;
                bool coast = false;
                for (int side = 0; side < 6; side++)
                {
                    int next = neighbours[6 * n + side];
                    if (lands[next] <= Land.ShallowWater && waters[next] == WaterKind.Ocean) coast = true;
                }
                int temperature = map.Temperatures[Level][n];
                int wet = map.Rains[Level][n] * 100 / (350 + 4 * Math.Max(temperature, 0));
                sites[n] = new Site(lands[n], temperature, wet, map.Heights[Level][n], coast);
            }

            var animals = new int[count];
            var suits = new byte[count];
            for (var species = Creature.SmallGame; species <= Creature.Bear; species++)
            {
                for (int n = 0; n < count; n++) suits[n] = land[n] ? (byte)Suits(species, sites[n]) : (byte)0;
                var (origins, budget) = Spread(species);
                ulong salt = Mix(Mix(Salt + (ulong)species) ^ (ulong)(uint)seed);
                // The places it could have arisen, in an order the world's seed decides.
                var candidates = Enumerable.Range(0, count).Where(n => suits[n] == 2).OrderBy(n => Mix(salt ^ (ulong)n)).ToList();
                int bit = 1 << (int)species;
                var range = new bool[count];
                for (int origin = 0; origin < origins; origin++)
                {
                    List<int>? best = null;
                    int tried = 0;
                    foreach (int start in candidates)
                    {
                        if (range[start]) continue;
                        var reached = Flood(neighbours, land, suits, start, budget);
                        if (best == null || reached.Count > best.Count) best = reached;
                        if (best.Count >= SmallestRange || ++tried >= Tries) break;
                    }
                    if (best == null) break;
                    foreach (int n in best) { range[n] = true; animals[n] |= bit; }
                }
            }
            return animals;
        }

        // splitmix64: the same spread of numbers on every machine. The same as the simulation's Names.Mix, which the ranges were
        // first made with.
        private static ulong Mix(ulong x)
        {
            x += 0x9E3779B97F4A7C15UL;
            x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
            x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
            return x ^ (x >> 31);
        }

        // Every tile that suits the species and can be walked to from the start within the budget.
        private static List<int> Flood(int[] neighbours, bool[] land, byte[] suits, int start, int budget)
        {
            var cost = new Dictionary<int, int> { [start] = 0 };
            var queue = new List<int>?[budget + 1];
            queue[0] = new List<int> { start };
            var reached = new List<int>();
            for (int at = 0; at <= budget; at++)
            {
                List<int>? due = queue[at];
                if (due == null) continue;
                for (int i = 0; i < due.Count; i++)
                {
                    int n = due[i];
                    if (cost[n] != at) continue; // reached more cheaply already
                    if (suits[n] > 0) reached.Add(n);
                    for (int side = 0; side < 6; side++)
                    {
                        int next = neighbours[6 * n + side];
                        if (!land[next]) continue;
                        int to = at + (suits[next] == 2 ? GoodStep : suits[next] == 1 ? FairStep : CrossingStep);
                        if (to > budget || (cost.TryGetValue(next, out int known) && known <= to)) continue;
                        cost[next] = to;
                        (queue[to] ??= new List<int>()).Add(next);
                    }
                }
            }
            return reached;
        }
    }
}
