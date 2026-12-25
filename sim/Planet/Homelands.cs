using System;
using System.Collections.Generic;
using System.Linq;
using HexZoom;
using static MapData;
using static RacePreference;
using static SimPlanet.PlanetTuning;

namespace SimPlanet
{
    /// <summary>
    /// Homelands on a planet: a good starting place for each race, by food, water, wood, climate and room and by the land the race
    /// likes, and then the land shared out from those places, breadth first through one queue of whole-number costs, so a border
    /// falls where land is dear to cross: mountains, big rivers, swamp. Seas, lakes and ice are never in one. Nothing here rolls
    /// the simulation's dice, so a planet and its races always give the same homelands.
    /// </summary>
    public sealed class Homelands : IHomelands
    {
        private readonly PlanetWorld planet;
        private readonly HexGrid grid;
        private readonly TileLayer<Block> blocks;
        private readonly int count;

        private readonly bool[] usable;      // land that can be someone's: not water, not ice
        private readonly int[] farmNear;     // farming within 3 steps, in hundredths of a flat field
        private readonly int[] woodNear;     // tiles with trees within 3 steps
        private readonly int[] quality;      // how good a place to start, 0-100, for usable tiles
        private int usableCount;

        public int[] Owner { get; private set; }           // each tile's territory (race order), or -1
        public List<int> Seeds { get; } = new List<int>(); // each territory's starting tile
        public List<string> Notes { get; } = new List<string>();

        public float MinStartFertility => PlanetTuning.MinStartFertility;
        public bool RequireWoodAtStart => true;

        public Homelands(PlanetWorld planet)
        {
            this.planet = planet;
            grid = planet.Grid;
            blocks = planet.Blocks;
            count = grid.Count;
            usable = new bool[count];
            quality = new int[count];
            woodNear = new int[count];
            farmNear = new int[count];
            Owner = new int[count];
            Array.Fill(Owner, -1);
            for (int n = 0; n < count; n++)
            {
                Block b = blocks[n];
                usable[n] = !ExpeditionManager.IsWater(b) && b.blockType != Blocktype.Snow;
                if (usable[n]) usableCount++;
            }
        }

        public int UsableLand => usableCount;

        // ---- How many races ----

        /// <summary>About one race to every 2,900 tiles of land that isn't ice: 13 on a radius 30 planet, fewer on a smaller one.</summary>
        public int RaceCount(World world)
        {
            int races = (int)Math.Round(usableCount / (double)LandPerRace);
            return Math.Clamp(races, usableCount >= MinLandForRace ? 1 : 0, MostRaces);
        }

        // ---- A good place to start ----

        private IEnumerable<int> Disc(int n, int reach)
        {
            foreach (var (x, y) in grid.Within(HexGrid.NameOf(n).x, HexGrid.NameOf(n).y, reach)) yield return grid.NumberOf(x, y);
        }

        private void ScoreSites()
        {
            for (int n = 0; n < count; n++)
            {
                if (!usable[n] || blocks[n].blockType == Blocktype.Peak) continue;
                int food = 0, wooded = 0, tiles = 0, river = 0, lake = 0, coast = 0;
                foreach (int t in Disc(n, 3))
                {
                    Block b = blocks[t];
                    tiles++;
                    if (ExpeditionManager.IsWater(b)) { food += (int)(Terrain.WaterSiteValue * 100); if (b.isLake) lake = 1; continue; }
                    food += (int)(Terrain.Fertility(RaceLandPreference.Land, b) * 100);
                    if (b.hasWood || b.hasBonusWood) wooded++;
                    if (b.isRiver) river = Math.Max(river, b.riverSize >= 2 ? 60 : 40);
                    if (b.isCoast) coast = 1;
                }
                int foodScore = Math.Min(100, food / tiles);
                int waterScore = Math.Min(100, river + (lake != 0 ? 25 : 0) + (coast != 0 ? 25 : 0));
                int woodScore = Math.Min(100, wooded * 100 / (tiles / 4 + 1));
                int room = 0;
                foreach (int t in Disc(n, 6)) if (usable[t]) room++;
                int roomScore = room * 100 / 127;
                int climate = ClimateScore(planet.Grounds[n]);
                woodNear[n] = wooded;
                farmNear[n] = food;
                quality[n] = (foodScore * 3 + waterScore * 2 + woodScore + climate * 2 + roomScore * 2) / 10;
            }
        }

        // 100 from 10 to 22 degrees, falling to 0 at -5 and at 35, and cut by a dry year.
        private static int ClimateScore(Ground g)
        {
            int t = g.Temperature;
            int warmth = t < 100 ? Math.Max(0, (t + 50) * 100 / 150) : t > 220 ? Math.Max(0, (350 - t) * 100 / 130) : 100;
            int wet = PlanetWorld.Wetness(t, g.Rain);
            int rain = wet >= 60 ? 100 : wet * 100 / 60;
            return Math.Min(warmth, Math.Max(rain, 20));
        }

        // How much the land round a tile (2 steps) is what a preference likes, as a share of the most it could like.
        private int Affinity(int n, RaceLandPreference preference)
        {
            var likes = Likes[preference];
            int sum = 0, tiles = 0;
            foreach (int t in Disc(n, 2))
            {
                tiles++;
                if (likes.TryGetValue(blocks[t].blockType, out int like)) sum += like;
            }
            return sum * 100 / (tiles * likes.Values.Max());
        }

        private static readonly Dictionary<RaceLandPreference, Dictionary<Blocktype, int>> Likes = new RacePreference().LandPreferences;

        // ---- The land, shared out ----

        public void Allocate(IReadOnlyList<RaceManager> races, World world)
        {
            ScoreSites();
            var territories = new List<Territory>();
            if (races.Count == 0) return;

            int[] landmass = Landmasses(out List<int> landmassUsable);
            int[] quotas = Quotas(landmassUsable, races.Count);

            // Races with the rarest land to like choose first (swamp, desert, mountain...), then by their start.
            var order = Enumerable.Range(0, races.Count).OrderBy(i => Rarity(races[i].raceProperties.LandPreference)).ThenBy(i => i).ToList();
            int landPerRace = Math.Max(1, usableCount / races.Count);
            int apart = Math.Max(6, (int)(Math.Sqrt(landPerRace / 3.0) * SeedApartShare / 100));
            var seedOf = new int[races.Count];
            foreach (int i in order)
            {
                RaceLandPreference want = races[i].raceProperties.LandPreference;
                int best = ChooseSeed(want, landmass, quotas, apart);
                seedOf[i] = best;
                quotas[landmass[best]]--;
                Seeds.Add(best);
            }

            Share(seedOf, landmass);

            var members = new List<int>[races.Count];
            for (int i = 0; i < races.Count; i++) members[i] = new List<int>();
            for (int n = 0; n < count; n++) if (Owner[n] >= 0) members[Owner[n]].Add(n);
            var taken = new HashSet<string>();
            for (int i = 0; i < races.Count; i++)
            {
                var (sx, sy) = HexGrid.NameOf(seedOf[i]);
                var territory = new Territory(new GenericCoordinate(sx, sy), i, "", Biome(members[i]));
                territory.name = Names.Unused(Names.Mix((ulong)(uint)planet.Source.Seed ^ 0x7E44 ^ (ulong)seedOf[i]), taken, "{0} " + Suffix(territory.biome));
                foreach (int n in members[i])
                {
                    var (x, y) = HexGrid.NameOf(n);
                    territory.blocks.Add(new GenericCoordinate(x, y));
                    blocks[n].isTerritory = true;
                    blocks[n].territory = i;
                }
                territories.Add(territory);
                RaceManager race = races[i];
                race.allocatedTerritory = territory;
                var state = RaceTerritoryState.For(territory);
                state.isAllocated = true;
                state.occupantRaceName = race.raceProperties.RaceName;
                Notes.Add($"{race.raceProperties.RaceName} ({race.raceProperties.LandPreference}) starts at {territory.name}: {members[i].Count} tiles, {territory.biome}");
            }
            world.territory.Clear();
            world.territory.AddRange(territories);
        }

        private static int Rarity(RaceLandPreference p) => p switch
        {
            RaceLandPreference.Swamp => 0, RaceLandPreference.Desert => 1, RaceLandPreference.Mountain => 2,
            RaceLandPreference.Highland => 3, RaceLandPreference.Lowland => 4, _ => 5,
        };

        private static string Suffix(string biome) => biome switch
        {
            "Mountain" => "Heights", "Desert" => "Wastes", "Swamp" => "Fens", "Highland" => "Uplands", "Lowland" => "Vale", "Island" => "Isle", _ => "Reach",
        };

        // The land a territory is mostly of.
        private string Biome(List<int> tiles)
        {
            if (tiles.Count == 0) return "Plains";
            int Share(Func<Blocktype, bool> test) => tiles.Count(n => test(blocks[n].blockType)) * 100 / tiles.Count;
            if (Share(t => t == Blocktype.Mountain || t == Blocktype.Peak) >= 25) return "Mountain";
            if (Share(t => t == Blocktype.Sand || t == Blocktype.DryLand) >= 35) return "Desert";
            if (Share(t => t == Blocktype.Swamp || t == Blocktype.Swamplowland) >= 12) return "Swamp";
            if (Share(t => t == Blocktype.Highland || t == Blocktype.Hill) >= 45) return "Highland";
            if (Share(t => t == Blocktype.Lowland) >= 35) return "Lowland";
            return "Temperate";
        }

        // Connected usable land, and how much each stretch holds.
        private int[] Landmasses(out List<int> sizes)
        {
            var mass = new int[count];
            Array.Fill(mass, -1);
            sizes = new List<int>();
            var queue = new List<int>();
            for (int start = 0; start < count; start++)
            {
                if (!usable[start] || mass[start] >= 0) continue;
                int id = sizes.Count;
                queue.Clear();
                queue.Add(start);
                mass[start] = id;
                for (int i = 0; i < queue.Count; i++)
                    for (int side = 0; side < 6; side++)
                    {
                        int next = grid.NeighbourNumber(queue[i], side);
                        if (!usable[next] || mass[next] >= 0) continue;
                        mass[next] = id;
                        queue.Add(next);
                    }
                sizes.Add(queue.Count);
            }
            return mass;
        }

        // How many races each stretch of land is given: by its size, the large remainders last, and none for what is too small to hold one.
        private int[] Quotas(List<int> sizes, int races)
        {
            var quota = new int[sizes.Count];
            int total = sizes.Sum();
            if (total == 0) return quota;
            double average = total / (double)races;
            var fraction = new List<(double part, int id)>();
            int given = 0;
            for (int m = 0; m < sizes.Count; m++)
            {
                if (sizes[m] < average * SmallestLandShare / 100) continue; // islands left to sailors
                double exact = sizes[m] * (double)races / total;
                quota[m] = (int)exact;
                if (quota[m] == 0 && sizes[m] >= average * WorthASeedShare / 100) quota[m] = 1;
                given += quota[m];
                fraction.Add((exact - Math.Floor(exact), m));
            }
            foreach (var (_, m) in fraction.OrderByDescending(f => f.part).ThenBy(f => f.id))
            {
                if (given >= races) break;
                quota[m]++;
                given++;
            }
            // Too many given (the small ones that rounded up): take from the stretches with most.
            while (given > races)
            {
                int most = Enumerable.Range(0, quota.Length).OrderByDescending(m => quota[m] - sizes[m] / average).First();
                quota[most]--;
                given--;
            }
            // Too few (everything small): the biggest stretches take the rest.
            while (given < races)
            {
                int biggest = Enumerable.Range(0, quota.Length).OrderByDescending(m => sizes[m] / (double)(quota[m] + 1)).First();
                quota[biggest]++;
                given++;
            }
            return quota;
        }

        // The best tile for a race that likes this land, on a stretch with room for another, and apart from the seeds already chosen.
        private int ChooseSeed(RaceLandPreference want, int[] landmass, int[] quotas, int apart)
        {
            for (int relax = 0; ; relax++)
            {
                int best = -1, bestScore = int.MinValue;
                int minApart = apart * (4 - Math.Min(relax, 4)) / 4;
                for (int n = 0; n < count; n++)
                {
                    if (!usable[n] || quality[n] < LivableQuality || (relax < 2 && quotas[landmass[n]] <= 0)) continue;
                    if (relax < 5 && (woodNear[n] < MinWoodAtStart || farmNear[n] < MinStartFertility * 100)) continue;
                    if (blocks[n].blockType == Blocktype.Peak || blocks[n].blockType == Blocktype.Mountain) continue;
                    int score = quality[n] * (100 - AffinityWeight) + Affinity(n, want) * AffinityWeight;
                    if (score <= bestScore) continue;
                    var (x, y) = HexGrid.NameOf(n);
                    bool crowded = false;
                    foreach (int seed in Seeds)
                    {
                        var (sx, sy) = HexGrid.NameOf(seed);
                        if (grid.Steps(x, y, sx, sy) < minApart) { crowded = true; break; }
                    }
                    if (crowded) continue;
                    best = n; bestScore = score;
                }
                if (best >= 0) { if (relax >= 5) Notes.Add($"(seed for {want} chosen at relax {relax})"); return best; }
                if (relax > 8) throw new InvalidOperationException("No place left to start a race.");
            }
        }

        // What it costs to walk into a tile: land is dear to cross where it is rough or wet or cut by a big river.
        private int Cost(int n)
        {
            Block b = blocks[n];
            int cost = StepCost;
            switch (b.blockType)
            {
                case Blocktype.Mountain: cost += MountainCost; break;
                case Blocktype.Peak: cost += PeakCost; break;
                case Blocktype.Highland: cost += HighlandCost; break;
                case Blocktype.Hill: cost += HillCost; break;
                case Blocktype.Swamp: case Blocktype.Swamplowland: cost += SwampCost; break;
                case Blocktype.Sand: case Blocktype.DryLand: cost += DesertCost; break;
            }
            if (b.isRiver && b.riverSize >= 2) cost += b.riverSize >= 3 ? GreatRiverCost : BigRiverCost;
            if (b.isSnowCovered) cost += SnowCoverCost;
            return cost;
        }

        // Every territory grows from its seed at the same pace through one queue, a tile going to whoever reaches it cheapest
        // (then the lowest territory). A tile cut off from every seed stays nobody's.
        private void Share(int[] seeds, int[] landmass)
        {
            var queue = new PriorityQueue<(int tile, int owner), (long cost, int owner, int tile)>();
            var spent = new long[count];
            Array.Fill(spent, long.MaxValue);
            for (int i = 0; i < seeds.Length; i++)
            {
                spent[seeds[i]] = 0;
                queue.Enqueue((seeds[i], i), (0, i, seeds[i]));
            }
            while (queue.TryDequeue(out var item, out var key))
            {
                if (Owner[item.tile] >= 0) continue;
                Owner[item.tile] = item.owner;
                for (int side = 0; side < 6; side++)
                {
                    int next = grid.NeighbourNumber(item.tile, side);
                    if (!usable[next] || Owner[next] >= 0) continue;
                    long cost = key.cost + Cost(next);
                    if (cost >= spent[next]) continue;
                    spent[next] = cost;
                    queue.Enqueue((next, item.owner), (cost, item.owner, next));
                }
            }
        }
    }
}
