using System;
using System.Collections.Generic;
using System.Linq;
using HexZoom;
using HLand = HexZoom.Land;

namespace SimPlanet
{
    /// <summary>
    /// Where each wild species lives. A species arises in one or a few places that suit it and spreads over land from there: easily
    /// through country that suits it, slowly through country it can only get by in, with difficulty across country that doesn't
    /// suit it at all (where it does not stay), and never over sea. So each is native to some lands and missing from others with the
    /// same climate. Worked out from the world alone (land, warmth, rain, the world's seed), in whole numbers; nothing is stored.
    /// </summary>
    public static class Wildlife
    {
        // What a step costs while spreading, against a species' budget: a tile is about 60 km, so a budget of 90 is a continent.
        private const int GoodStep = 1, FairStep = 3, CrossingStep = 12;
        // An origin that leads to fewer tiles than this (a small island) is passed over, unless nothing better is found.
        private const int SmallestRange = 150;
        private const int Tries = 40;
        private const ulong Salt = 0xA411;

        private readonly struct Site
        {
            public readonly HLand Land;
            public readonly int Temperature, Wet, Height;
            public readonly bool Coast;
            public Site(HLand land, int temperature, int wet, int height, bool coast)
            {
                Land = land; Temperature = temperature; Wet = wet; Height = height; Coast = coast;
            }
        }

        /// <summary>How many origins a species has, and how far it spreads from each.</summary>
        private static (int origins, int budget) Spread(Animal animal) => animal switch
        {
            Animal.SmallGame => (8, 200),
            Animal.Deer => (4, 150),
            Animal.Wolf => (4, 150),
            Animal.Bear => (3, 120),
            Animal.BigCat => (3, 120),
            Animal.Bees => (3, 100),
            Animal.Seal => (4, 120),
            Animal.WildBoar => (2, 120),
            Animal.WildSheep or Animal.WildGoat or Animal.Wildcat or Animal.WildCattle => (2, 90),
            _ => (1, 90),
        };

        // 2 suits it, 1 it can get by, 0 it doesn't live there.
        private static int Suits(Animal animal, in Site s)
        {
            HLand land = s.Land;
            int t = s.Temperature, wet = s.Wet;
            if (land == HLand.IceCap || land == HLand.Peak) return animal == Animal.Seal && s.Coast ? 1 : 0;
            bool open = land == HLand.Land || land == HLand.LowLand;
            bool rough = land == HLand.Hill || land == HLand.HighLand;
            bool mountain = land == HLand.Mountain;
            bool forest = land == HLand.Forest, jungle = land == HLand.Jungle, swamp = land == HLand.Swamp;
            bool tundra = land == HLand.Tundra;
            bool desert = land == HLand.Sand || land == HLand.Dunes;
            static int By(bool good, bool fair) => good ? 2 : fair ? 1 : 0;

            switch (animal)
            {
                case Animal.SmallGame: return t < -150 ? 0 : By(!desert && !tundra && !mountain, true);
                case Animal.Deer: return t < -60 || t > 240 ? 0 : By(forest, open || rough || swamp);
                case Animal.Bison: return t < -20 || t > 170 ? 0 : By(open && wet >= 40 && wet < 120, rough || forest);
                case Animal.Seal: return !s.Coast || t > 90 ? 0 : By(t < 30, true);
                case Animal.Zebra: return t < 180 ? 0 : By(open && wet >= 30 && wet < 100, rough && wet < 100);
                case Animal.WildCattle: return t < 30 || t > 240 ? 0 : By(open && wet >= 60, forest || swamp || rough);
                case Animal.WaterBuffalo: return t < 180 ? 0 : By(swamp || (land == HLand.LowLand && wet >= 100), jungle || (open && wet >= 80));
                case Animal.WildBoar: return t < 30 ? 0 : By(forest || swamp, jungle || ((open || rough) && wet >= 60));
                case Animal.WildSheep: return t < -20 || t > 200 ? 0 : By(rough && wet < 100, mountain || (open && wet < 60));
                case Animal.WildGoat: return t < -20 || t > 240 ? 0 : By(mountain || (rough && wet < 70), rough || (open && wet < 40) || (desert && wet >= 20));
                case Animal.WildHorse: return t < -40 || t > 140 ? 0 : By(open && wet >= 30 && wet < 90, rough && wet < 90);
                case Animal.WildAss: return t < 130 ? 0 : By((open || rough) && wet < 50, desert);
                case Animal.WildCamel: return t < 40 ? 0 : By(desert, (open || rough) && wet < 30);
                case Animal.Guanaco: return t > 180 ? 0 : By((mountain || land == HLand.HighLand) && s.Height >= 1200, rough);
                case Animal.Reindeer: return t > 30 ? 0 : By(tundra, t < 0 && (open || rough || forest));
                case Animal.Junglefowl: return t < 190 ? 0 : By(jungle, forest);
                case Animal.Elephant: return t < 200 ? 0 : By(jungle || forest, (open || swamp) && wet >= 50);
                case Animal.Wildcat: return t < 100 ? 0 : By((open || rough) && wet < 60, desert || forest);
                case Animal.Bees: return t < 60 || wet < 50 ? 0 : By(forest || (open && wet >= 70), jungle || open || rough);
                case Animal.Wolf: return t > 200 ? 0 : By(forest || tundra, open || rough || mountain);
                case Animal.BigCat: return t < 180 ? 0 : By(jungle || (open && wet >= 30), forest || rough || swamp);
                case Animal.Bear: return t > 170 || t < -120 ? 0 : By(forest, rough || mountain || tundra);
                default: return 0;
            }
        }

        /// <summary>The animals living on each tile, as bits (see Animals).</summary>
        public static int[] Live(PlanetWorld planet)
        {
            HexGrid grid = planet.Grid;
            int count = grid.Count;
            var land = new bool[count];
            var sites = new Site[count];
            for (int n = 0; n < count; n++)
            {
                HLand kind = planet.Lands[n];
                Ground g = planet.Grounds[n];
                land[n] = kind > HLand.ShallowWater;
                if (!land[n]) continue;
                bool coast = false;
                for (int side = 0; side < 6; side++)
                {
                    int next = grid.NeighbourNumber(n, side);
                    if (planet.Lands[next] <= HLand.ShallowWater && planet.Grounds[next].Water == WaterKind.Ocean) coast = true;
                }
                sites[n] = new Site(kind, g.Temperature, PlanetWorld.Wetness(g.Temperature, g.Rain), g.Height, coast);
            }

            var animals = new int[count];
            var suits = new byte[count];
            foreach (Animals.Species species in Animals.All)
            {
                for (int n = 0; n < count; n++) suits[n] = land[n] ? (byte)Suits(species.Animal, sites[n]) : (byte)0;
                var (origins, budget) = Spread(species.Animal);
                ulong salt = Names.Mix(Names.Mix(Salt + (ulong)species.Animal) ^ (ulong)(uint)planet.Source.Seed);
                // The places it could have arisen, in an order the world's seed decides.
                var candidates = Enumerable.Range(0, count).Where(n => suits[n] == 2).OrderBy(n => Names.Mix(salt ^ (ulong)n)).ToList();
                int bit = Animals.Bit(species.Animal);
                var range = new bool[count];
                for (int origin = 0; origin < origins; origin++)
                {
                    List<int> best = null;
                    int tried = 0;
                    foreach (int start in candidates)
                    {
                        if (range[start]) continue;
                        var reached = Flood(grid, land, suits, start, budget);
                        if (best == null || reached.Count > best.Count) best = reached;
                        if (best.Count >= SmallestRange || ++tried >= Tries) break;
                    }
                    if (best == null) break;
                    foreach (int n in best) { range[n] = true; animals[n] |= bit; }
                }
            }
            return animals;
        }

        // Every tile that suits the species and can be walked to from the start within the budget.
        private static List<int> Flood(HexGrid grid, bool[] land, byte[] suits, int start, int budget)
        {
            var cost = new Dictionary<int, int> { [start] = 0 };
            var queue = new List<int>[budget + 1];
            (queue[0] = new List<int>()).Add(start);
            var reached = new List<int>();
            for (int at = 0; at <= budget; at++)
            {
                if (queue[at] == null) continue;
                for (int i = 0; i < queue[at].Count; i++)
                {
                    int n = queue[at][i];
                    if (cost[n] != at) continue; // reached more cheaply already
                    if (suits[n] > 0) reached.Add(n);
                    for (int side = 0; side < 6; side++)
                    {
                        int next = grid.NeighbourNumber(n, side);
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
