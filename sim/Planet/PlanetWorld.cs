using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using HexZoom;
using HLand = HexZoom.Land;
using static MapData;
using static SimPlanet.PlanetTuning;

namespace SimPlanet
{
    /// <summary>A connected stretch of land, with a name.</summary>
    public sealed class Landmass
    {
        public string Name;
        public int Id;
        public List<int> Tiles = new List<int>();
    }

    /// <summary>
    /// A Hex Zoom planet as the simulation's world: a block for every level 3 hex on a hex grid, and an empty World shell for what
    /// the map says of whole regions (water bodies with names; the territories come with the homelands). Reads the planet through
    /// ShownWorld, so land the owner has painted counts and the sea and lakes are what they show.
    ///
    /// What the sim finds on a tile is worked out here and only here (docs/DECISIONS.md, stage 3): the land type, water, rivers,
    /// ore and stones, wood, game and fish. Nothing is stamped; each comes from the land, the warmth and rain, and dice that are
    /// whole-number hashes of the tile.
    /// </summary>
    public sealed class PlanetWorld
    {
        public HexWorld Source { get; }
        public ShownWorld Shown { get; }
        public HexGrid Grid { get; }
        public TileLayer<Block> Blocks { get; }
        // Metres above sea level of each land tile.
        public int[] Heights { get; private set; }
        public World World { get; }

        /// <summary>What lies under each tile (the planet's Resource), on land and under the water.</summary>
        public TileLayer<Resource> Deposits { get; }
        /// <summary>Oil waits: a richness for each tile that has it, which nothing uses yet.</summary>
        public TileLayer<byte> Oil { get; }
        public List<Landmass> Landmasses { get; } = new List<Landmass>();
        /// <summary>The land and water hexes the owner has named (edits on level 3 and above, as the tiles they cover).</summary>
        public Dictionary<int, string> PlaceNames { get; } = new Dictionary<int, string>();

        private readonly HLand[] lands;
        private readonly Ground[] grounds;
        /// <summary>The land and the ground each tile shows, by number (painted land counted).</summary>
        public IReadOnlyList<HLand> Lands => lands;
        public IReadOnlyList<Ground> Grounds => grounds;
        private readonly bool[] water, sea;

        internal static readonly JsonSerializerOptions FileOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            IgnoreReadOnlyProperties = true,
            Converters = { new JsonStringEnumConverter() },
        };

        public static HexWorld LoadFile(string path)
        {
            HexWorld world = JsonSerializer.Deserialize<HexWorld>(File.ReadAllText(path), FileOptions)
                ?? throw new InvalidDataException(path + " is empty");
            if (world.Radius < 1 || world.Radius > HexWorld.MaxRadius) throw new InvalidDataException($"{path}: radius must be 1 to {HexWorld.MaxRadius}");
            return world;
        }

        public static PlanetWorld FromFile(string path) => new PlanetWorld(LoadFile(path));

        public PlanetWorld(HexWorld source)
        {
            Source = source;
            Shown = new ShownWorld(source, HexGrid.Level);
            Grid = new HexGrid(source.Planet);
            int count = Grid.Count;
            Blocks = new TileLayer<Block>(Grid);
            Heights = new int[Grid.Count];
            Deposits = new TileLayer<Resource>(Grid);
            Oil = new TileLayer<byte>(Grid);
            World = new World(0) { mapName = $"Planet {source.Seed}", generationSeed = source.Seed };

            lands = new HLand[count];
            grounds = new Ground[count];
            water = new bool[count];
            sea = new bool[count];
            for (int n = 0; n < count; n++)
            {
                lands[n] = Shown.LandOf(HexGrid.Level, n);
                grounds[n] = Shown.GroundOf(HexGrid.Level, n);
                water[n] = lands[n] <= HLand.ShallowWater;
                sea[n] = water[n] && grounds[n].Water == WaterKind.Ocean;
            }
            for (int n = 0; n < count; n++) Blocks[n] = MakeBlock(n);
            int[] animals = (int[])Shown.Map.Animals.Clone();
            for (int n = 0; n < count; n++)
            {
                if (water[n]) animals[n] = 0; // painted over
                // Game worth hunting is always something: where no larger beast lives it is small game.
                if (Blocks[n].hasBonusFood && !Animals.AnyHunted(animals[n])) animals[n] |= Animals.Bit(Animal.SmallGame);
                Blocks[n].animals = animals[n];
            }
            NameWaterAndLand();
            NameOwnersPlaces();
        }

        /// <summary>What the generator made of a level 3 hex, before any edit.</summary>
        public static HLand LandOfTile(HexWorld world, int number) => world.Map.LandAt(HexGrid.Level, number);

        /// <summary>Hands the world to the simulation: its grid, its blocks, its shell.</summary>
        public void LoadInto(GameManager gameManager)
        {
            gameManager.FertilityScale = PlanetTuning.FarmYieldPercent / 100f;
            gameManager.heights = Heights;
            gameManager.small = Small;
            gameManager.LoadMap(World, Grid, Blocks);
        }

        private SmallGround small;

        /// <summary>The level 4 hexes as roads see them: seven in each tile.</summary>
        public SmallGround Small => small ??= ReadSmall();

        private SmallGround ReadSmall()
        {
            const int Level = HexGrid.Level + 1;
            var shown = new ShownWorld(Source, Level);
            int count = checked((int)Source.Planet.CountAt(Level));
            var ground = new SmallGround
            {
                Neighbours = Source.Planet.NeighbourTables(Level)[Level],
                Heights = new int[count], Land = new SmallGround.Kind[count], Rivers = new byte[count], RiverSize = new byte[count],
            };
            for (int n = 0; n < count; n++)
            {
                HLand land = shown.LandOf(Level, n);
                Ground g = shown.GroundOf(Level, n);
                bool wet = land <= HLand.ShallowWater;
                ground.Heights[n] = wet ? g.Surface : g.Height;
                ground.Land[n] = wet ? SmallGround.Kind.Water : land switch
                {
                    HLand.Peak => SmallGround.Kind.Peak,
                    HLand.Forest or HLand.Jungle => SmallGround.Kind.Forest,
                    HLand.Swamp => SmallGround.Kind.Swamp,
                    HLand.Mountain or HLand.IceCap => SmallGround.Kind.Rough,
                    _ => SmallGround.Kind.Open,
                };
                ground.Rivers[n] = (byte)g.RiverSides;
                ground.RiverSize[n] = (byte)g.RiverSize;
            }
            return ground;
        }

        // ---- One tile ----

        private static ulong Hash(ulong salt, int n) => Names.Mix(Names.Mix(salt) ^ (ulong)n);
        private static int Roll(ulong hash, int below) => (int)(hash % (ulong)below);
        private const ulong OreSalt = 0x0DE5, WoodSalt = 0x300D, GameSalt = 0x6A3E;

        /// <summary>The rain as a percentage of what the warmth could dry up (the generator's own measure).</summary>
        public static int Wetness(int temperature, int rain) => rain * 100 / (350 + 4 * Math.Max(temperature, 0));

        private Block MakeBlock(int n)
        {
            var (x, y) = HexGrid.NameOf(n);
            HLand land = lands[n];
            Ground g = grounds[n];
            bool isWater = water[n];
            int wet = Wetness(g.Temperature, g.Rain);
            bool coast = !isWater && TouchesSea(n);
            var block = new Block { Coordinate = new GenericCoordinate(x, y), temperature = g.Temperature, rain = g.Rain };

            Deposits[n] = g.Resource;

            if (isWater)
            {
                block.blockType = land == HLand.DeepWater ? Blocktype.Deepwater : land == HLand.Water ? Blocktype.Water : Blocktype.Shallowwater;
                if (sea[n]) { block.isOcean = true; block.ocean = 1; }
                else block.isLake = true;
                block.fishStock = WaterFish(n);
            }
            else
            {
                block.blockType = LandType(n, land, g, wet, coast);
                Heights[n] = g.Height;
                block.isCoast = coast;
                block.isSnowCovered = land == HLand.Tundra
                    || (g.Temperature < SnowBelow && (land == HLand.Hill || land == HLand.HighLand));

                int sides = g.RiverSides;
                if (sides != 0)
                {
                    block.riverSides = sides;
                    block.riverSize = g.RiverSize;
                    block.riverFlow = Shown.Map.FlowAt(HexGrid.Level, n);
                    block.isRiver = g.RiverSize >= RiverFromSize; // a stream is water on the tile's sides, not a river to bridge
                }
                Wood(block, n, land, g, wet);
                Game(block, n, land, g, wet);
                for (var r = Resource.Marble; r <= Resource.Gems; r++)
                    if (g.Has(r)) Minerals(block, n, r);
                block.fishStock = ShoreFish(block, g, coast);
            }
            if (g.Has(Resource.Oil))
                Oil[n] = (byte)(30 + Roll(Hash(OreSalt + 7, n), 61));
            return block;
        }

        private bool TouchesSea(int n)
        {
            for (int side = 0; side < 6; side++)
                if (sea[Grid.NeighbourNumber(n, side)]) return true;
            return false;
        }

        private bool TouchesLand(int n)
        {
            for (int side = 0; side < 6; side++)
                if (!water[Grid.NeighbourNumber(n, side)]) return true;
            return false;
        }

        // What each Hex Zoom land is in the sim's terms (docs/DECISIONS.md): flat ground of the right height for forests, snow for ice.
        private static Blocktype LandType(int n, HLand land, Ground g, int wet, bool coast)
        {
            switch (land)
            {
                case HLand.Sand:
                    // Beaches, coasts and salt flats are sand; the bare ground of an inland desert is dry land.
                    return g.Sand > 0 || coast || g.Water == WaterKind.DryLake ? Blocktype.Sand : Blocktype.DryLand;
                case HLand.Dunes: return Blocktype.Sand;
                case HLand.LowLand: return Blocktype.Lowland;
                case HLand.Land: return g.Temperature >= WarmFrom && wet < DryWetness ? Blocktype.DryLand : Blocktype.Land;
                case HLand.Hill: return Blocktype.Hill;
                case HLand.HighLand: return Blocktype.Highland;
                case HLand.Mountain: return Blocktype.Mountain;
                case HLand.Peak: return Blocktype.Peak;
                case HLand.IceCap: return Blocktype.Snow;
                case HLand.Tundra: return Blocktype.Land; // lies under snow: see isSnowCovered
                case HLand.Forest:
                case HLand.Jungle: return g.Height < LowlandBelow ? Blocktype.Lowland : Blocktype.Land;
                case HLand.Swamp: return Blocktype.Swamp;
                default: return Blocktype.Land;
            }
        }

        // ---- Wood ----

        private static int Clamp(int value, int low, int high) => value < low ? low : value > high ? high : value;

        private void Wood(Block block, int n, HLand land, Ground g, int wet)
        {
            ulong hash = Hash(WoodSalt, n);
            int jitter = Roll(hash, 21) - 10;
            if (land == HLand.Forest || land == HLand.Jungle)
            {
                int richness = ForestBase + Math.Min(ForestMostWetter, Math.Max(0, wet - 90) / 2)
                    + (g.Temperature >= 200 ? WarmForest : g.Temperature < 0 ? -ColdForest : 0) + jitter;
                if (land == HLand.Jungle)
                {
                    richness += JungleExtra;
                    block.hasBonusWood = true;
                    block.resourcesAmount[3] = Clamp(JungleBonusBase + Roll(Names.Mix(hash), 21), 1, 100);
                }
                block.hasWood = true;
                block.resourcesAmount[2] = Clamp(richness, 10, 100);
                return;
            }
            // Open woodland on land that isn't forest by the land rules (hills and plains wetter than the plains average).
            if (g.Temperature <= 0 || wet < WoodlandFrom || g.Height >= 2200) return;
            if (land != HLand.Land && land != HLand.LowLand && land != HLand.Hill && land != HLand.HighLand && land != HLand.Swamp) return;
            int chance = Math.Min(WoodlandMostPerMille, (wet - WoodlandFrom + 1) * WoodlandPerMille);
            if (Roll(Names.Mix(hash + 1), 1000) >= chance) return;
            block.hasWood = true;
            block.resourcesAmount[2] = Clamp(WoodlandBase + Roll(Names.Mix(hash + 2), WoodlandRange + 1), 1, 100);
        }

        // ---- Game ----

        // Chance in a thousand that a land tile holds game worth hunting.
        private static int GamePerMille(HLand land)
        {
            switch (land)
            {
                case HLand.Land: return 100;
                case HLand.LowLand: return 80;
                case HLand.Forest: return 90;
                case HLand.Jungle: return 80;
                case HLand.Hill: return 70;
                case HLand.HighLand: return 55;
                case HLand.Tundra: return 50;
                case HLand.Swamp: return 45;
                case HLand.Dunes: return 5;
                case HLand.Sand: return 10;
                case HLand.Mountain: return 15;
                default: return 0; // peaks and ice
            }
        }

        private void Game(Block block, int n, HLand land, Ground g, int wet)
        {
            int chance = GamePerMille(land);
            if (chance == 0 || g.Temperature < -150) return;
            if (wet < GameDryWetness) chance /= 4;
            ulong hash = Hash(GameSalt, n);
            if (Roll(hash, 1000) >= chance) return;
            block.hasBonusFood = true;
            block.resourcesAmount[1] = Clamp(GameBase + Math.Min(GameByRain, wet / 4) + Roll(Names.Mix(hash), GameByDice + 1), 1, 100);
        }

        // ---- Ore and stones ----

        // The richness of each kind: its base here, and what the rock's story adds (a vein is richer where its neighbours
        // hold the same, as ore comes in belts along a collision, a rift or a chain of volcanoes).
        private static int OreBase(Resource kind)
        {
            switch (kind)
            {
                case Resource.Iron: return 45;
                case Resource.Copper: return 40;
                case Resource.Tin: return 35;
                case Resource.Coal: return 40;
                case Resource.Gold: return 20;
                case Resource.Silver: return 25;
                case Resource.Gems: return 15;
                case Resource.Marble: return 35;
                case Resource.Salt: return 40;
                default: return 0;
            }
        }

        private void Minerals(Block block, int n, Resource kind)
        {
            if (kind == Resource.None || kind == Resource.Oil) return;
            int same = 0;
            for (int side = 0; side < 6; side++)
                if (grounds[Grid.NeighbourNumber(n, side)].Has(kind)) same++;
            int richness = OreBase(kind) + Roll(Hash(OreSalt, n), 40) + 8 * same;
            bool ore = kind == Resource.Iron || kind == Resource.Copper || kind == Resource.Tin || kind == Resource.Coal;
            richness = Clamp(richness * (ore ? OreScale : StoneScale) / 100, 1, 100);
            if (kind == Resource.Gold || kind == Resource.Silver) { block.hasPrecious = true; block.resourcesAmount[7] = Math.Max(block.resourcesAmount[7], richness); }
            else if (kind == Resource.Iron || kind == Resource.Copper) { block.hasMainOre = true; block.resourcesAmount[4] = Math.Max(block.resourcesAmount[4], richness); }
            else if (ore) { block.hasBonusOre = true; block.resourcesAmount[5] = Math.Max(block.resourcesAmount[5], richness); }
            else { block.hasLuxuryResource = true; block.resourcesAmount[6] = Math.Max(block.resourcesAmount[6], richness); }
        }

        // ---- Fish ----

        // How well living things do at this warmth (tenths of a degree): frozen water holds little, cool water the most.
        private static int Warmth(int temperature) =>
            temperature < -100 ? 30 : temperature < 0 ? 60 : temperature < 150 ? 100 : temperature < 250 ? 90 : 75;

        private int WaterFish(int n)
        {
            HLand land = lands[n];
            Ground g = grounds[n];
            if (sea[n])
            {
                int stock = land == HLand.ShallowWater ? ShelfFish : land == HLand.Water ? SeaFish : DeepFish;
                int bonus = 0;
                if (TouchesLand(n)) bonus += NearLandPercent;
                if (TouchesBigRiver(n)) bonus += RiverMouthPercent;
                return stock * Warmth(g.Temperature) / 100 * (100 + bonus) / 100;
            }
            return (land == HLand.ShallowWater ? LakeFish : DeepLakeFish) * Warmth(g.Temperature) / 100;
        }

        private bool TouchesBigRiver(int n)
        {
            for (int side = 0; side < 6; side++)
            {
                int next = Grid.NeighbourNumber(n, side);
                if (!water[next] && grounds[next].RiverSides != 0 && grounds[next].RiverSize >= 2) return true;
            }
            return false;
        }

        // Fish in the river or off the shore of a land tile; 0 where there is no water to fish (the sim's own rule for those).
        private static int ShoreFish(Block block, Ground g, bool coast)
        {
            int stock = coast ? CoastFish : 0;
            if (block.riverSides != 0) stock += g.RiverSize == 0 ? 300 : g.RiverSize == 1 ? 600 : g.RiverSize == 2 ? 1000 : 1500;
            return stock * Warmth(g.Temperature) / 100;
        }

        // ---- Names ----

        private void NameWaterAndLand()
        {
            int count = Grid.Count;
            var taken = new HashSet<string>();
            ulong seed = (ulong)(uint)Source.Seed;

            // Bodies of water: every sea (connected sea tiles) and every lake, from their lowest tile.
            var body = new int[count];
            Array.Fill(body, -1);
            var oceans = new List<WaterBody>();
            for (int start = 0; start < count; start++)
            {
                if (!water[start] || body[start] >= 0) continue;
                bool isSea = sea[start];
                var tiles = Flood(start, body, n => water[n] && sea[n] == isSea, World.waterBodies.Count);
                bool deep = tiles.Any(t => lands[t] == HLand.DeepWater);
                string type = isSea
                    ? tiles.Count >= 2000 ? "Ocean" : tiles.Count >= 150 && deep ? "Inland Sea" : tiles.Count <= 40 && !deep ? "Lagoon" : "Lake"
                    : tiles.Count <= 8 ? "Pond" : "Lake";
                ulong hash = Names.Mix(seed ^ (ulong)start * 31UL);
                string name = Names.Unused(hash, taken, type == "Ocean" ? "{0} Ocean" : type == "Inland Sea" ? "{0} Sea" : type == "Lagoon" ? "{0} Lagoon" : type == "Pond" ? "{0} Pond" : "Lake {0}");
                var (bx, by) = HexGrid.NameOf(start);
                var item = new WaterBody { name = name, type = type, x = bx, y = by, deepest = deep ? "Deepwater" : tiles.Any(t => lands[t] == HLand.Water) ? "Water" : "Shallowwater" };
                foreach (int t in tiles)
                {
                    var (tx, ty) = HexGrid.NameOf(t);
                    item.blocks.Add(new GenericCoordinate(tx, ty));
                    if (isSea) Blocks[t].ocean = World.waterBodies.Count + 1;
                    else Blocks[t].Lake = World.waterBodies.Count;
                }
                World.waterBodies.Add(item);
                if (type == "Ocean" && (World.ocean.name == null || World.ocean.name.Length == 0 || tiles.Count > World.ocean.blocks.Count))
                {
                    World.ocean.name = name;
                    World.ocean.blocks = item.blocks;
                }
            }

            // Landmasses: connected land, big ones and islands.
            var mass = new int[count];
            Array.Fill(mass, -1);
            for (int start = 0; start < count; start++)
            {
                if (water[start] || mass[start] >= 0) continue;
                var tiles = Flood(start, mass, n => !water[n], Landmasses.Count);
                ulong hash = Names.Mix(seed ^ 0x1A4D ^ (ulong)start * 17UL);
                string name = Names.Unused(hash, taken, tiles.Count < 400 ? "{0} Isle" : "{0}");
                Landmasses.Add(new Landmass { Name = name, Id = Landmasses.Count, Tiles = tiles });
            }
        }

        // The tiles connected to start by sides, that the test accepts; marks them with the id.
        private List<int> Flood(int start, int[] mark, Func<int, bool> accepts, int id)
        {
            var tiles = new List<int> { start };
            mark[start] = id;
            for (int i = 0; i < tiles.Count; i++)
            {
                for (int side = 0; side < 6; side++)
                {
                    int next = Grid.NeighbourNumber(tiles[i], side);
                    if (mark[next] >= 0 || !accepts(next)) continue;
                    mark[next] = id;
                    tiles.Add(next);
                }
            }
            return tiles;
        }

        // The owner's own names stay: a name on a level 3 or 4 hex is on its level 3 tile, on a bigger hex on every tile inside it.
        private void NameOwnersPlaces()
        {
            Planet planet = Source.Planet;
            foreach (var pair in Source.Edits)
            {
                if (string.IsNullOrEmpty(pair.Value.Name) || !HexAddress.TryParse(pair.Key, out HexAddress address) || address == null) continue;
                if (planet.Find(address) == null) continue;
                if (address.Level >= HexGrid.Level)
                {
                    PlaceNames[(int)planet.NumberOf(planet.Find(address.AncestorAt(HexGrid.Level))!.Value)] = pair.Value.Name;
                    continue;
                }
                foreach (var (_, cell) in planet.Descendants(address, HexGrid.Level - address.Level))
                    PlaceNames[(int)planet.NumberOf(cell)] = pair.Value.Name;
            }
        }
    }
}
