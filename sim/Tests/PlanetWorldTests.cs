using System;
using System.Collections.Generic;
using System.Linq;
using HexZoom;
using HLand = HexZoom.Land;
using RaceProgression.Compat;
using SimPlanet;
using Xunit;
using static MapData;

// A planet as the simulation's world (sim/Planet/PlanetWorld.cs): every land type, the sea, lakes and coasts, rivers, ore and stones,
// wood, game and fish, names, and the sim reading it all through the hex grid.
public class PlanetWorldTests
{
    private static readonly Lazy<PlanetWorld> Seed42 = new Lazy<PlanetWorld>(() => new PlanetWorld(new HexWorld { Seed = 42, Radius = 30 }));
    private static PlanetWorld Planet => Seed42.Value;

    private static IEnumerable<int> Tiles(PlanetWorld p) => Enumerable.Range(0, p.Grid.Count);
    private static HLand LandOf(PlanetWorld p, int n) => p.Shown.LandOf(3, n);
    private static bool IsWaterBlock(Block b) => b.isOcean || b.isLake;

    // ---- Every tile ----

    [Fact]
    public void Every_tile_has_a_block_where_the_grid_says()
    {
        Assert.Equal(136_759, Planet.Blocks.Count);
        foreach (int n in Tiles(Planet).Where(n => n % 11 == 0))
        {
            var (x, y) = Planet.Grid.TileAt(n);
            Block block = Planet.Blocks[x, y];
            Assert.NotNull(block);
            Assert.Equal((x, y), (block.Coordinate.x, block.Coordinate.y));
            Assert.Same(block, Planet.Blocks[n]);
        }
        Assert.Equal(Planet.Grid.Count, Planet.World.worldSize + Planet.Grid.Count); // the shell's square arrays are empty
        Assert.Empty(Planet.World.territory);
    }

    [Fact]
    public void The_conversion_is_the_same_every_time_and_a_seed_of_its_own()
    {
        static ulong Fingerprint(PlanetWorld p)
        {
            ulong h = 1469598103934665603UL;
            foreach (Block b in p.Blocks)
            {
                ulong v = (ulong)b.blockType | (b.isOcean ? 1UL << 8 : 0) | (b.isLake ? 1UL << 9 : 0) | (b.isRiver ? 1UL << 10 : 0)
                    | (b.isCoast ? 1UL << 11 : 0) | (b.isSnowCovered ? 1UL << 12 : 0) | (b.hasWood ? 1UL << 13 : 0) | (b.hasBonusFood ? 1UL << 14 : 0)
                    | (b.hasMainOre ? 1UL << 15 : 0) | (b.hasBonusOre ? 1UL << 16 : 0) | (b.hasLuxuryResource ? 1UL << 17 : 0);
                foreach (int a in b.resourcesAmount) v = v * 131 + (ulong)a;
                v = v * 131 + (ulong)(b.fishStock + 1) + (ulong)b.riverSides * 7919 + (ulong)(b.riverSize + 1) * 104729 + (ulong)b.riverFlow * 1299709;
                h = (h ^ v) * 1099511628211UL;
            }
            return h;
        }
        var again = new PlanetWorld(new HexWorld { Seed = 42, Radius = 30 });
        Assert.Equal(Fingerprint(Planet), Fingerprint(again));
        Assert.NotEqual(Fingerprint(Planet), Fingerprint(new PlanetWorld(new HexWorld { Seed = 7, Radius = 30 })));
    }

    // ---- Land types ----

    [Fact]
    public void Each_land_becomes_the_sim_type_it_should()
    {
        var seen = new Dictionary<HLand, HashSet<Blocktype>>();
        foreach (int n in Tiles(Planet))
        {
            HLand land = LandOf(Planet, n);
            if (!seen.TryGetValue(land, out var types)) seen[land] = types = new HashSet<Blocktype>();
            types.Add(Planet.Blocks[n].blockType);
        }
        void Only(HLand land, params Blocktype[] allowed)
        {
            Assert.True(seen.ContainsKey(land), $"no {land} on this planet");
            Assert.True(seen[land].All(allowed.Contains), $"{land} became {string.Join(", ", seen[land])}, expected only {string.Join(", ", allowed)}");
        }
        Only(HLand.DeepWater, Blocktype.Deepwater);
        Only(HLand.Water, Blocktype.Water);
        Only(HLand.ShallowWater, Blocktype.Shallowwater);
        Only(HLand.Sand, Blocktype.Sand, Blocktype.DryLand);
        Only(HLand.Dunes, Blocktype.Sand);
        Only(HLand.LowLand, Blocktype.Lowland);
        Only(HLand.Land, Blocktype.Land, Blocktype.DryLand);
        Only(HLand.Hill, Blocktype.Hill);
        Only(HLand.HighLand, Blocktype.Highland);
        Only(HLand.Mountain, Blocktype.Mountain);
        Only(HLand.Peak, Blocktype.Peak);
        Only(HLand.IceCap, Blocktype.Snow);
        Only(HLand.Forest, Blocktype.Lowland, Blocktype.Land);
        Only(HLand.Swamp, Blocktype.Swamp);
        Only(HLand.Jungle, Blocktype.Lowland, Blocktype.Land);
        Only(HLand.Tundra, Blocktype.Land);
    }

    [Fact]
    public void Forest_and_jungle_are_ground_of_the_right_height_with_trees_on_it()
    {
        int forests = 0, jungles = 0;
        foreach (int n in Tiles(Planet))
        {
            HLand land = LandOf(Planet, n);
            if (land != HLand.Forest && land != HLand.Jungle) continue;
            Block b = Planet.Blocks[n];
            int height = Planet.Shown.GroundOf(3, n).Height;
            Assert.Equal(height < 250 ? Blocktype.Lowland : Blocktype.Land, b.blockType);
            Assert.True(b.hasWood);
            Assert.InRange(b.resourcesAmount[2], 10, 100);
            Assert.Equal(land == HLand.Jungle, b.hasBonusWood);
            if (land == HLand.Jungle) Assert.InRange(b.resourcesAmount[3], 25, 45);
            // trees slow the way and rule out fields until cleared: the sim's own rules for a wooded tile
            Assert.True(JobManager.Wooded(b));
            if (land == HLand.Forest) forests++; else jungles++;
        }
        Assert.True(forests > 100 && jungles > 10, $"{forests} forests, {jungles} jungles");
    }

    [Fact]
    public void Ice_and_tundra_become_snow()
    {
        int ice = 0, tundra = 0;
        foreach (int n in Tiles(Planet))
        {
            Block b = Planet.Blocks[n];
            switch (LandOf(Planet, n))
            {
                case HLand.IceCap: Assert.Equal(Blocktype.Snow, b.blockType); Assert.False(b.hasBonusFood); ice++; break;
                case HLand.Tundra:
                    Assert.Equal(Blocktype.Land, b.blockType);
                    Assert.True(b.isSnowCovered);
                    tundra++;
                    break;
            }
        }
        Assert.True(ice > 0 && tundra > 0, $"{ice} ice, {tundra} tundra");
        // snow slows the way as a mountain does, and tundra as land under snow (1.5 times)
        var snow = new Block { blockType = Blocktype.Snow };
        Assert.Equal(3f, ExpeditionManager.TerrainSlowness(snow));
        var covered = new Block { blockType = Blocktype.Land, isSnowCovered = true };
        Assert.Equal(1.5f, ExpeditionManager.TerrainSlowness(covered));
    }

    [Fact]
    public void Desert_ground_is_dry_land_beaches_and_salt_flats_are_sand()
    {
        int beach = 0, desert = 0;
        foreach (int n in Tiles(Planet))
        {
            Ground g = Planet.Shown.GroundOf(3, n);
            Block b = Planet.Blocks[n];
            if (LandOf(Planet, n) != HLand.Sand) continue;
            if (g.Sand > 0 || b.isCoast || g.Water == WaterKind.DryLake) { Assert.Equal(Blocktype.Sand, b.blockType); beach++; }
            else { Assert.Equal(Blocktype.DryLand, b.blockType); desert++; }
        }
        Assert.True(beach > 0 && desert > 0, $"{beach} sand, {desert} dry");
    }

    // ---- Water, coasts, lakes ----

    [Fact]
    public void Sea_lakes_shallows_and_deeps_and_coasts_are_marked()
    {
        int sea = 0, lakes = 0, coasts = 0, shallow = 0, deep = 0;
        foreach (int n in Tiles(Planet))
        {
            Block b = Planet.Blocks[n];
            HLand land = LandOf(Planet, n);
            Assert.Equal(land <= HLand.ShallowWater, ExpeditionManager.IsWater(b));
            if (b.isOcean)
            {
                sea++;
                Assert.False(b.isLake);
                if (b.blockType == Blocktype.Shallowwater) shallow++;
                if (b.blockType == Blocktype.Deepwater) deep++;
                Assert.False(b.isCoast); // land is coast, not sea
                Assert.False(b.isRiver);
            }
            else if (b.isLake)
            {
                lakes++;
                Assert.True(b.blockType == Blocktype.Water || b.blockType == Blocktype.Shallowwater);
                Assert.True(b.Lake >= 0);
            }
            if (b.isCoast)
            {
                coasts++;
                Assert.False(IsWaterBlock(b));
                Assert.Contains(Planet.Grid.Neighbours(b.Coordinate.x, b.Coordinate.y), t => Planet.Blocks[t.x, t.y].isOcean);
            }
            else if (!IsWaterBlock(b))
                Assert.DoesNotContain(Planet.Grid.Neighbours(b.Coordinate.x, b.Coordinate.y), t => Planet.Blocks[t.x, t.y].isOcean);
        }
        Assert.True(sea > 50_000 && lakes > 100 && coasts > 1_000 && shallow > 1_000 && deep > 10_000, $"{sea} sea, {lakes} lake, {coasts} coast, {shallow} shallow, {deep} deep");
    }

    [Fact]
    public void A_lake_is_water_the_scouts_can_raft_and_the_sea_needs_sailing()
    {
        Block lake = Planet.Blocks.First(b => b.isLake && b.blockType == Blocktype.Shallowwater);
        Block deepSea = Planet.Blocks.First(b => b.isOcean && b.blockType == Blocktype.Deepwater);
        // without boats neither can be crossed; the raft rule (a lake or the shallows) reads these two flags
        Assert.False(ExpeditionManager.Passable(lake, null));
        Assert.False(ExpeditionManager.Passable(deepSea, null));
        Assert.True(lake.isLake && !lake.isOcean);
        Assert.True(deepSea.isOcean && !deepSea.isLake && deepSea.blockType == Blocktype.Deepwater);
    }

    // ---- Rivers ----

    [Fact]
    public void Rivers_carry_their_sides_size_and_flow()
    {
        int rivers = 0, streams = 0, big = 0, great = 0;
        foreach (int n in Tiles(Planet))
        {
            Block b = Planet.Blocks[n];
            Ground g = Planet.Shown.GroundOf(3, n);
            if (IsWaterBlock(b)) { Assert.False(b.isRiver); Assert.Equal(0, b.riverSides); continue; }
            Assert.Equal(g.RiverSides, b.riverSides);
            if (g.RiverSides == 0) { Assert.False(b.isRiver); Assert.Equal(-1, b.riverSize); continue; }
            Assert.Equal(g.RiverSize, b.riverSize);
            Assert.Equal(Planet.Shown.Map.FlowAt(3, n), b.riverFlow);
            Assert.Equal(g.RiverSize >= PlanetTuning.RiverFromSize, b.isRiver);
            if (b.isRiver) rivers++;
            if (g.RiverSize == 0) streams++;
            if (g.RiverSize == 2) big++;
            if (g.RiverSize == 3) great++;
        }
        Assert.True(rivers > 3_000 && streams > 100 && big > 100 && great > 10, $"{rivers} rivers, {streams} streams, {big} big, {great} great");
    }

    [Fact]
    public void Bigger_rivers_are_richer_dearer_to_bridge_and_slower_to_cross_and_squares_are_untouched()
    {
        Block River(int size) => new Block { blockType = Blocktype.Land, isRiver = true, riverSize = size };
        float fertility(Block b) => Terrain.Fertility(RacePreference.RaceLandPreference.Land, b);
        Assert.True(fertility(River(2)) > fertility(River(1)));
        Assert.True(fertility(River(3)) > fertility(River(2)));
        Assert.True(Roads.CrossingCost(River(2)) > Roads.CrossingCost(River(1)));
        Assert.True(Roads.CrossingCost(River(3)) > Roads.CrossingCost(River(2)));
        Assert.True(ExpeditionManager.TerrainSlowness(River(3)) > ExpeditionManager.TerrainSlowness(River(2)));
        Assert.True(ExpeditionManager.TerrainSlowness(River(2)) > ExpeditionManager.TerrainSlowness(River(1)));
        // a square map's river has no size (-1) and behaves exactly as it always did
        Block square = River(-1);
        Assert.Equal(1f + Terrain.RiverBonus, fertility(square));
        Assert.Equal(Roads.RiverCost, Roads.CrossingCost(square));
        Assert.Equal(1f, ExpeditionManager.TerrainSlowness(square));
        Assert.True(Terrain.IsMajorRiver(square));
        Assert.False(Terrain.IsMajorRiver(River(1)));
        Assert.True(Terrain.IsMajorRiver(River(2)));
    }

    // ---- Ore and stones ----

    [Fact]
    public void Iron_copper_tin_and_coal_are_ore_gold_and_silver_precious_gems_marble_and_salt_rare_stones_and_oil_waits()
    {
        var found = new Dictionary<Resource, int>();
        foreach (int n in Tiles(Planet))
        {
            Block b = Planet.Blocks[n];
            Ground ground = Planet.Shown.GroundOf(3, n);
            Resource kind = ground.Resource; // the best of what it holds: a hex may hold several, and the sim gets them all
            Assert.Equal(kind, Planet.Deposits[n]);
            if (kind != Resource.None) found[kind] = found.GetValueOrDefault(kind) + 1;
            bool onLand = !IsWaterBlock(b);
            bool Has(params Resource[] any) => any.Any(ground.Has);
            Assert.Equal(onLand && Has(Resource.Iron, Resource.Copper), b.hasMainOre);
            Assert.Equal(onLand && Has(Resource.Tin, Resource.Coal), b.hasBonusOre);
            Assert.Equal(onLand && Has(Resource.Gems, Resource.Marble, Resource.Salt), b.hasLuxuryResource);
            Assert.Equal(onLand && Has(Resource.Gold, Resource.Silver), b.hasPrecious);
            Assert.InRange(b.resourcesAmount[7], b.hasPrecious ? 1 : 0, b.hasPrecious ? 100 : 0);
            Assert.Equal(Has(Resource.Oil), Planet.Oil[n] > 0); // oil waits: it is nothing to the sim yet
            // a richness from 1 to 100 for each, 0 where there is none
            Assert.InRange(b.resourcesAmount[4], b.hasMainOre ? 1 : 0, b.hasMainOre ? 100 : 0);
            Assert.InRange(b.resourcesAmount[5], b.hasBonusOre ? 1 : 0, b.hasBonusOre ? 100 : 0);
            Assert.InRange(b.resourcesAmount[6], b.hasLuxuryResource ? 1 : 0, b.hasLuxuryResource ? 100 : 0);
        }
        foreach (Resource kind in Enum.GetValues(typeof(Resource)).Cast<Resource>().Where(k => k != Resource.None))
            Assert.True(found.GetValueOrDefault(kind) > 0, $"no {kind} on this planet");
    }

    [Fact]
    public void A_vein_is_richer_where_its_neighbours_hold_the_same_rock()
    {
        double lonely = 0, belt = 0; int lonelyCount = 0, beltCount = 0;
        foreach (int n in Tiles(Planet))
        {
            Block b = Planet.Blocks[n];
            if (!b.hasMainOre) continue;
            Resource kind = Planet.Deposits[n];
            int same = 0;
            for (int side = 0; side < 6; side++) if (Planet.Deposits[Planet.Grid.NeighbourNumber(n, side)] == kind) same++;
            if (same == 0) { lonely += b.resourcesAmount[4]; lonelyCount++; } else { belt += b.resourcesAmount[4]; beltCount++; }
        }
        Assert.True(lonelyCount > 10 && beltCount > 10, $"{lonelyCount} lonely, {beltCount} in belts");
        Assert.True(belt / beltCount > lonely / lonelyCount + 5);
    }

    // ---- Wood, game, fish ----

    [Fact]
    public void Wood_and_game_come_from_the_land_and_climate_and_never_from_water_or_ice()
    {
        int wooded = 0, game = 0;
        double wetRich = 0, dryRich = 0; int wetCount = 0, dryCount = 0;
        foreach (int n in Tiles(Planet))
        {
            Block b = Planet.Blocks[n];
            Ground g = Planet.Shown.GroundOf(3, n);
            HLand land = LandOf(Planet, n);
            if (IsWaterBlock(b))
            {
                Assert.False(b.hasWood || b.hasBonusWood || b.hasBonusFood);
                continue;
            }
            Assert.Equal(b.hasWood, b.resourcesAmount[2] > 0);
            Assert.Equal(b.hasBonusFood, b.resourcesAmount[1] > 0);
            if (b.hasWood) { wooded++; Assert.True(g.Temperature > 0 || land == HLand.Forest || land == HLand.Jungle); Assert.False(land == HLand.Peak || land == HLand.IceCap || land == HLand.Mountain); }
            if (b.hasBonusFood)
            {
                game++;
                Assert.False(land == HLand.Peak || land == HLand.IceCap);
                Assert.InRange(b.resourcesAmount[1], 1, 100);
            }
            if (land == HLand.Forest)
            {
                if (PlanetWorld.Wetness(g.Temperature, g.Rain) >= 200) { wetRich += b.resourcesAmount[2]; wetCount++; }
                else if (PlanetWorld.Wetness(g.Temperature, g.Rain) < 110) { dryRich += b.resourcesAmount[2]; dryCount++; }
            }
        }
        Assert.True(wooded > 10_000 && game > 1_500, $"{wooded} wooded, {game} game");
        Assert.True(wetCount > 10 && dryCount > 10 && wetRich / wetCount > dryRich / dryCount + 10, "wetter forest is thicker");
    }

    [Fact]
    public void Fish_follow_the_kind_of_water_its_warmth_and_what_lies_beside_it()
    {
        double shelf = 0, deep = 0; int shelfCount = 0, deepCount = 0;
        double cold = 0, temperate = 0; int coldCount = 0, temperateCount = 0;
        foreach (int n in Tiles(Planet))
        {
            Block b = Planet.Blocks[n];
            Ground g = Planet.Shown.GroundOf(3, n);
            if (b.isOcean)
            {
                Assert.True(b.fishStock > 0);
                if (b.blockType == Blocktype.Shallowwater) { shelf += b.fishStock; shelfCount++; }
                if (b.blockType == Blocktype.Deepwater) { deep += b.fishStock; deepCount++; }
                if (b.blockType == Blocktype.Water) { if (g.Temperature < -100) { cold += b.fishStock; coldCount++; } else if (g.Temperature is >= 0 and < 150) { temperate += b.fishStock; temperateCount++; } }
            }
            else if (b.isLake) Assert.InRange(b.fishStock, 1, 2000);
            else if (!b.isCoast && b.riverSides == 0) Assert.Equal(0, b.fishStock);
            else Assert.InRange(b.fishStock, 1, 2500);
        }
        Assert.True(shelf / shelfCount > deep / deepCount * 2, "the shelf holds more than the deeps");
        Assert.True(coldCount > 10 && temperateCount > 10 && temperate / temperateCount > cold / coldCount * 1.5, "frozen seas hold little");
    }

    [Fact]
    public void The_sim_stocks_a_tile_with_the_fish_the_planet_says()
    {
        GameManager gm = LoadedGameManager();
        var race = RaceWithGameManager(gm);
        Block sea = gm.gameMapBlocks.First(b => b.isOcean && b.blockType == Blocktype.Shallowwater);
        TileStock stock = Land.Of(race, sea.Coordinate.x, sea.Coordinate.y);
        Assert.Equal((double)sea.fishStock, stock.FishFull);
        // and wood, ore and game as before: richness times the sim's amounts
        Block wooded = gm.gameMapBlocks.First(b => b.hasWood && !b.hasBonusWood);
        Assert.Equal((double)wooded.resourcesAmount[2] * Land.WoodPerPoint, Land.Of(race, wooded.Coordinate.x, wooded.Coordinate.y).WoodFull);
    }

    // ---- Names ----

    [Fact]
    public void Seas_lakes_and_lands_have_names_and_every_tile_is_in_one()
    {
        var names = new HashSet<string>();
        var seen = new HashSet<int>();
        foreach (WaterBody body in Planet.World.waterBodies)
        {
            Assert.False(string.IsNullOrWhiteSpace(body.name));
            Assert.True(names.Add(body.name), "two bodies of water called " + body.name);
            Assert.Contains(body.type, new[] { "Ocean", "Inland Sea", "Lagoon", "Lake", "Pond" });
            foreach (GenericCoordinate c in body.blocks) Assert.True(seen.Add(Planet.Grid.Index(c.x, c.y)));
        }
        int water = Tiles(Planet).Count(n => LandOf(Planet, n) <= HLand.ShallowWater);
        Assert.Equal(water, seen.Count);
        Assert.Contains(Planet.World.waterBodies, b => b.type == "Ocean");
        Assert.Contains(Planet.World.waterBodies, b => b.type == "Lake" || b.type == "Pond");
        Assert.Contains("Ocean", Planet.World.ocean.name);
        Assert.NotNull(Planet.World.FindWaterBody(Planet.World.waterBodies[0].blocks[0].x, Planet.World.waterBodies[0].blocks[0].y));

        var land = new HashSet<int>();
        foreach (Landmass mass in Planet.Landmasses)
        {
            Assert.True(names.Add(mass.Name), "two names the same: " + mass.Name);
            foreach (int t in mass.Tiles) Assert.True(land.Add(t));
        }
        Assert.Equal(Tiles(Planet).Count(n => LandOf(Planet, n) > HLand.ShallowWater), land.Count);
        Assert.Contains(Planet.Landmasses, m => m.Tiles.Count > 3000);
        // The same planet gives the same names; another seed gives others.
        var again = new PlanetWorld(new HexWorld { Seed = 42, Radius = 30 });
        Assert.Equal(Planet.World.waterBodies.Select(b => b.name), again.World.waterBodies.Select(b => b.name));
        Assert.Equal(Planet.Landmasses.Select(m => m.Name), again.Landmasses.Select(m => m.Name));
    }

    [Fact]
    public void The_owners_own_names_stay_on_the_tiles_they_cover()
    {
        // The owner's names are on level 4 hexes: each is on the level 3 tile it is inside. A name on a bigger hex covers every tile in it.
        var world = new HexWorld { Seed = 42, Radius = 30 };
        world.Edits["4-000"] = new HexEdit { Name = "Greenhollow" };
        world.Edits["1-000"] = new HexEdit { Name = "Eastmark" };
        world.Edits["0-250"] = new HexEdit { Name = "Old Watch", Land = HLand.Peak };
        world.Edits["5"] = new HexEdit { Name = "Bigland" };
        world.Edits["6-3"] = new HexEdit { Name = "Midland" };
        var p = new PlanetWorld(world);
        Planet planet = world.Planet;
        int Tile(HexAddress a) => (int)planet.NumberOf(planet.Find(a)!.Value);
        Assert.Equal("Greenhollow", p.PlaceNames[Tile(new HexAddress(4, "00"))]);
        Assert.Equal("Eastmark", p.PlaceNames[Tile(new HexAddress(1, "00"))]);
        Assert.Equal("Old Watch", p.PlaceNames[Tile(new HexAddress(0, "25"))]);
        Assert.Equal(1, p.PlaceNames.Count(pair => pair.Value == "Eastmark"));
        Assert.Equal(49, p.PlaceNames.Count(pair => pair.Value == "Bigland"));
        Assert.Equal(7, p.PlaceNames.Count(pair => pair.Value == "Midland"));
        // a peak painted on a level 4 hex is inside the level 3 tile: the tile's own land is unchanged (level 4 is for showing a place)
        Assert.Equal(PlanetWorld.LandOfTile(world, Tile(new HexAddress(0, "25"))), p.Shown.LandOf(3, Tile(new HexAddress(0, "25"))));
    }

    // ---- Painted land counts ----

    [Fact]
    public void Painted_land_is_the_land_the_sim_finds()
    {
        var world = new HexWorld { Seed = 42, Radius = 30 };
        var map = world.Map;
        Planet planet = world.Planet;
        int landTile = Enumerable.Range(0, (int)planet.CountAt(3)).First(n => map.LandAt(3, n) == HLand.Land);
        int seaTile = Enumerable.Range(0, (int)planet.CountAt(3)).First(n => map.LandAt(3, n) == HLand.DeepWater && n > 60_000);
        string Address(int n)
        {
            int root = n / 49, a = n / 7 % 7, b = n % 7;
            return new HexAddress(root, "" + a + b).ToString();
        }
        world.Edits[Address(landTile)] = new HexEdit { Land = HLand.Peak };
        world.Edits[Address(seaTile)] = new HexEdit { Land = HLand.Forest };
        var p = new PlanetWorld(world);
        Assert.Equal(Blocktype.Peak, p.Blocks[landTile].blockType);
        Assert.False(IsWaterBlock(p.Blocks[landTile]));
        Block grown = p.Blocks[seaTile];
        Assert.False(IsWaterBlock(grown), "a forest painted on the sea is land");
        Assert.True(grown.hasWood);
        Assert.False(grown.isOcean);
    }

    [Fact]
    public void Every_land_type_painted_is_understood()
    {
        var world = new HexWorld { Seed = 42, Radius = 30 };
        Planet planet = world.Planet;
        string Address(int n) => new HexAddress(n / 49, "" + (n / 7 % 7) + (n % 7)).ToString();
        var painted = new Dictionary<HLand, int>();
        int next = 40_000;
        foreach (HLand land in Enum.GetValues(typeof(HLand)).Cast<HLand>())
        {
            painted[land] = next;
            world.Edits[Address(next)] = new HexEdit { Land = land };
            next += 211;
        }
        var p = new PlanetWorld(world);
        foreach (var (land, n) in painted)
        {
            Block b = p.Blocks[n];
            bool water = land <= HLand.ShallowWater;
            Assert.Equal(water, ExpeditionManager.IsWater(b));
            switch (land)
            {
                case HLand.DeepWater: Assert.Equal(Blocktype.Deepwater, b.blockType); break;
                case HLand.Water: Assert.Equal(Blocktype.Water, b.blockType); break;
                case HLand.ShallowWater: Assert.Equal(Blocktype.Shallowwater, b.blockType); break;
                case HLand.Hill: Assert.Equal(Blocktype.Hill, b.blockType); break;
                case HLand.HighLand: Assert.Equal(Blocktype.Highland, b.blockType); break;
                case HLand.Mountain: Assert.Equal(Blocktype.Mountain, b.blockType); break;
                case HLand.Peak: Assert.Equal(Blocktype.Peak, b.blockType); break;
                case HLand.IceCap: Assert.Equal(Blocktype.Snow, b.blockType); break;
                case HLand.Swamp: Assert.Equal(Blocktype.Swamp, b.blockType); break;
                case HLand.LowLand: Assert.Equal(Blocktype.Lowland, b.blockType); break;
                case HLand.Forest: case HLand.Jungle: Assert.True(b.hasWood); Assert.True(b.blockType == Blocktype.Lowland || b.blockType == Blocktype.Land); break;
                case HLand.Tundra: Assert.True(b.isSnowCovered); break;
                default: Assert.True(b.blockType is Blocktype.Sand or Blocktype.DryLand or Blocktype.Land); break;
            }
            Assert.NotNull(Land.Of(RaceWithGameManager(LoadedWorldFor(p)), b.Coordinate.x, b.Coordinate.y));
        }
    }

    // ---- The sim reads it ----

    private static GameManager LoadedGameManager() => LoadedWorldFor(Planet);

    private static GameManager LoadedWorldFor(PlanetWorld planet)
    {
        GameManager gm = TestWorld.CreateGameManager();
        planet.LoadInto(gm);
        gm.InitialiseBuildingArray();
        return gm;
    }

    private static RaceManager RaceWithGameManager(GameManager gm) => new RaceManager(new TimeCounter(), gm);

    [Fact]
    public void The_sim_loads_the_planet_through_the_hex_grid()
    {
        GameManager gm = LoadedGameManager();
        Assert.IsType<HexGrid>(gm.Grid);
        Assert.Equal(136_759, gm.Grid.Count);
        Assert.Equal(136_759, gm.globalMap.Count);
        Assert.Equal(6, gm.Grid.Sides);
        Assert.Same(Planet.Blocks, gm.gameMapBlocks);
        var (x, y) = Planet.Grid.TileAt(70_000);
        Assert.Same(Planet.Blocks[x, y], gm.BlockAt(x, y));
        Assert.Null(gm.BlockAt(5000, 5000));
        Assert.Equal(Planet.Grid.Count, gm.mapBuildings.Count);
        Assert.Equal(Planet.Grid.Count, gm.roadLinks.Count);
    }

    [Fact]
    public void A_road_on_a_planet_is_planned_and_traced_small_hex_by_small_hex()
    {
        GameManager gm = LoadedGameManager();
        var map = gm.gameMapBlocks;
        SmallGround small = gm.small;
        Assert.Equal(7 * gm.Grid.Count, small.Land.Length);

        // Two land tiles a few steps apart that have a road between them.
        Landmass big = Planet.Landmasses.OrderByDescending(m => m.Tiles.Count).First();
        var good = big.Tiles.Where(t => map[t].blockType != Blocktype.Peak).Select(Planet.Grid.TileAt).ToList();
        var from = good[0];
        RoadProject plan = null;
        var to = from;
        // Not every spot has a way out gentle enough for a road (Roads.MaxStep): try a few.
        foreach (var start in good.Where((_, i) => i % 97 == 0).Take(40))
        {
            from = start;
            foreach (var t in good.Where(t => Planet.Grid.Steps(start.x, start.y, t.x, t.y) == 6))
                if ((plan = Roads.Plan(gm, start, t, out _, 100_000)) != null) { to = t; break; }
            if (plan != null) break;
        }
        Assert.NotNull(plan);
        for (int i = 1; i < plan.Small.Count; i++)
            Assert.True(Math.Abs(small.Heights[plan.Small[i]] - small.Heights[plan.Small[i - 1]]) <= Roads.MaxStep);

        Assert.Equal(Planet.Grid.Index(from.x, from.y) * 7, plan.Small[0]);
        Assert.Equal(Planet.Grid.Index(to.x, to.y) * 7, plan.Small[^1]);
        Assert.Equal(plan.Small.Count - 1, plan.Labour.Count);
        Assert.Equal(plan.Small.Count - 1, plan.Wood.Count);
        for (int i = 1; i < plan.Small.Count; i++) Assert.True(small.SideTo(plan.Small[i - 1], plan.Small[i]) >= 0);
        for (int i = 2; i < plan.Small.Count; i++) Assert.NotEqual(plan.Small[i - 2], plan.Small[i]); // no turning back

        // A save from before has the tiles' links only: tracing them gives a line over the small hexes.
        var (nx, ny) = Planet.Grid.TileAt(plan.Small.Select(SmallGround.Tile).First(t => t != plan.Small[0] / 7));
        int side = Planet.Grid.SideTo(from.x, from.y, nx, ny);
        gm.roadLinks[from.x, from.y] |= GameManager.RoadBit(side);
        gm.roadLinks[nx, ny] |= GameManager.RoadBit(Planet.Grid.Opposite(side));
        Roads.Retrace(gm);
        Assert.True(gm.smallRoads.ContainsKey(Planet.Grid.Index(from.x, from.y) * 7));
        Assert.True(gm.smallRoads.ContainsKey(Planet.Grid.Index(nx, ny) * 7));

        // A road nobody goes over breaks up and is gone, tile links and all; an old footpath grows over sooner.
        var none = new List<RaceManager>();
        gm.trails[1] = new Trail { Way = new List<int>(plan.Small) };
        for (int month = 1; month < Ways.TrailMonths; month++) Ways.Month(gm, none, 1);
        Assert.NotEmpty(gm.smallTrails);
        Ways.Month(gm, none, 1);
        Assert.Empty(gm.trails);
        Assert.Empty(gm.smallTrails);
        for (int year = 1; year < Ways.RoadYears; year++) Ways.Month(gm, none, 0);
        Assert.NotEmpty(gm.smallRoads);
        Ways.Month(gm, none, 0);
        Assert.Empty(gm.smallRoads);
        Assert.Equal(0, gm.roadLinks[from.x, from.y]);
    }

    [Fact]
    public void A_road_over_a_planet_crosses_the_joined_edge_by_the_hex_sides()
    {
        GameManager gm = LoadedGameManager();
        var map = gm.gameMapBlocks;
        // two land tiles on the biggest landmass, far apart
        Landmass big = Planet.Landmasses.OrderByDescending(m => m.Tiles.Count).First();
        var good = big.Tiles.Where(t => map[t].blockType != Blocktype.Peak && !map[t].hasWood).ToList();
        var from = Planet.Grid.TileAt(good[0]);
        var to = good.Select(Planet.Grid.TileAt).OrderByDescending(t => Planet.Grid.Steps(from.x, from.y, t.x, t.y)).First();
        Assert.True(Roads.Lay(map, gm.roadLinks, from, to), "no road over the biggest land");
        int roads = 0;
        foreach (int n in Tiles(Planet))
        {
            byte links = gm.roadLinks[n];
            if (links == 0) continue;
            roads++;
            var (x, y) = Planet.Grid.TileAt(n);
            for (int side = 0; side < 6; side++)
            {
                if ((links & GameManager.RoadBit(side)) == 0) continue;
                var (nx, ny) = Planet.Grid.Neighbour(x, y, side);
                Assert.True((gm.roadLinks[nx, ny] & GameManager.RoadBit(Planet.Grid.Opposite(side))) != 0, "a road leaves a tile and doesn't arrive");
                Assert.False(ExpeditionManager.IsWater(map[nx, ny]));
            }
        }
        Assert.True(roads >= Planet.Grid.Steps(from.x, from.y, to.x, to.y));
    }

    [Fact]
    public void Starting_places_for_a_race_can_be_scored_on_the_planet()
    {
        GameManager gm = LoadedGameManager();
        var scorer = new SpawnPointFilterFunctions();
        scorer.Initialize(gm);
        Block land = gm.gameMapBlocks.First(b => b.blockType == Blocktype.Land && !b.isRiver);
        var tile = new GenericCoordinate(land.Coordinate.x, land.Coordinate.y);
        // the scorers look round a tile through the hex grid: 37 tiles, not the square map's 49
        int resources = scorer.ScoreResourcesAroundBlock(tile, new FindSpawnPointsByPreference.ResourceScores(100, 50, 50, 25, 50, 25, 25));
        Assert.True(resources >= 0);
        Assert.IsType<bool>(scorer.IsRiverBlock(tile));
        Assert.IsType<bool>(scorer.IsLakeAdjacent(tile));
    }
}
