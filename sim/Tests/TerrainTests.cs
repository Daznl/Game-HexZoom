using System;
using System.Collections.Generic;
using System.Linq;
using RaceProgression.Compat;
using Xunit;
using static MapData;
using Pref = RacePreference.RaceLandPreference;

// Terrain and farming: flat land feeds best, a race farms its own kind of land well, and new
// settlements go where the land would feed them (see docs/EXPLORATION_AND_SETTLEMENTS.md).
public class TerrainTests
{
    private static Block Tile(Blocktype type, bool river = false) => new Block { blockType = type, isRiver = river };

    [Fact]
    public void Flat_land_farms_best_and_a_race_farms_its_own_land_well()
    {
        // A race of the plains: flat land in full, mountains hardly at all, river land a little more.
        Assert.Equal(1f, Terrain.Fertility(Pref.Land, Tile(Blocktype.Lowland)));
        Assert.Equal(1f, Terrain.Fertility(Pref.Land, Tile(Blocktype.Land)));
        Assert.Equal(1.15f, Terrain.Fertility(Pref.Land, Tile(Blocktype.Land, river: true)), 3);
        Assert.Equal(0.85f, Terrain.Fertility(Pref.Land, Tile(Blocktype.Hill)), 3); // liked 10
        Assert.Equal(0.25f, Terrain.Fertility(Pref.Land, Tile(Blocktype.Mountain)));
        Assert.Equal(0.55f, Terrain.Fertility(Pref.Land, Tile(Blocktype.Highland)));

        // Mountain folk farm the slopes as well as anyone farms the plains.
        Assert.Equal(1f, Terrain.Fertility(Pref.Mountain, Tile(Blocktype.Mountain)));
        Assert.Equal(1f, Terrain.Fertility(Pref.Mountain, Tile(Blocktype.Land)));
        Assert.Equal(0.6f, Terrain.Fertility(Pref.Mountain, Tile(Blocktype.Highland)), 3); // liked 5

        // Desert and swamp races live off their own land.
        Assert.Equal(1f, Terrain.Fertility(Pref.Desert, Tile(Blocktype.DryLand)));
        Assert.Equal(1f, Terrain.Fertility(Pref.Desert, Tile(Blocktype.Sand)));
        Assert.Equal(1f, Terrain.Fertility(Pref.Swamp, Tile(Blocktype.Swamplowland)));
        Assert.Equal(0.35f, Terrain.Fertility(Pref.Land, Tile(Blocktype.Sand)));

        // Every land terrain has a fertility, and none is better than flat land.
        foreach (Blocktype type in Enum.GetValues<Blocktype>().Where(t => t is not (Blocktype.Nothing or Blocktype.Water or Blocktype.Shallowwater or Blocktype.Deepwater)))
        {
            Assert.True(Terrain.BaseFertility.ContainsKey(type), $"{type} has no fertility");
            Assert.InRange(Terrain.BaseFertility[type], 0f, 1f);
        }
    }

    [Fact]
    public void Snow_cover_keeps_the_ground_but_halves_its_food_and_slows_travellers()
    {
        Block bareHill = Tile(Blocktype.Hill);
        Block snowyHill = new Block { blockType = Blocktype.Hill, isSnowCovered = true };
        Block snowyLand = new Block { blockType = Blocktype.Land, isSnowCovered = true };

        Assert.Equal(Terrain.Fertility(Pref.Land, bareHill) * Terrain.SnowCoverFertility, Terrain.Fertility(Pref.Land, snowyHill), 3);
        Assert.Equal(0.5f, Terrain.Fertility(Pref.Land, snowyLand), 3);
        // Mountain folk farm snowy hills better than other races, but still worse than bare ones.
        Assert.True(Terrain.Fertility(Pref.Mountain, snowyHill) < Terrain.Fertility(Pref.Mountain, bareHill));

        // Slower and more dangerous than the bare ground, never worse than a mountain.
        Assert.Equal(3f, ExpeditionManager.TerrainSlowness(snowyHill));
        Assert.Equal(1.5f, ExpeditionManager.TerrainSlowness(snowyLand));
        Assert.True(ExpeditionManager.TerrainDanger(snowyLand) > ExpeditionManager.TerrainDanger(Tile(Blocktype.Land)));
        Assert.True(ExpeditionManager.TerrainDanger(snowyHill) <= ExpeditionManager.TerrainDanger(Tile(Blocktype.Mountain)));
        Assert.True(ExpeditionManager.IsHigh(snowyHill));
        Assert.False(ExpeditionManager.IsHigh(snowyLand));
    }

    [Fact]
    public void Mountain_fields_feed_a_plains_race_less_and_its_sites_are_worth_less()
    {
        var previous = Debug.Sink;
        try
        {
            var (gameManager, races) = World();
            RaceManager race = races.First();
            race.raceProperties.LandPreference = Pref.Land;
            var map = gameManager.globalMap;
            int reach = JobManager.Reach(race);

            // A spot of open land well away from every settlement.
            var towns = races.SelectMany(r => r.buildingManager.AllTowns).ToList();
            GenericCoordinate spot = map.Keys
                .Where(c => towns.All(t => Math.Abs(t.Location.x - c.x) + Math.Abs(t.Location.y - c.y) > 3 * reach))
                .Where(c => Around(c, reach).All(a => map.TryGetValue(a, out Block b) && !IsWater(b)))
                .Where(c => race.jobManager.IsFree(race, c.x, c.y))
                .OrderBy(c => c.x).ThenBy(c => c.y)
                .First();
            void Paint(Func<GenericCoordinate, Blocktype> type)
            {
                foreach (GenericCoordinate c in Around(spot, reach))
                {
                    map[c].blockType = type(c);
                    map[c].isRiver = false;
                    // Open ground: woodland would have to be cleared before it is farmed.
                    map[c].hasWood = map[c].hasBonusWood = false;
                }
            }
            int tiles = Around(spot, reach).Count() - 1;

            Paint(_ => Blocktype.Land);
            Assert.Equal(tiles, race.jobManager.SiteValue(race, spot.x, spot.y), 3);
            Paint(_ => Blocktype.Mountain);
            Assert.Equal(tiles * 0.25f, race.jobManager.SiteValue(race, spot.x, spot.y), 3);
            race.raceProperties.LandPreference = Pref.Mountain;
            Assert.Equal(tiles, race.jobManager.SiteValue(race, spot.x, spot.y), 3);
            race.raceProperties.LandPreference = Pref.Land;

            // Fields: flat land to the east, mountains to the west. The first field on each side,
            // one step out, gives the plains race far less on the mountain.
            Paint(c => c.x >= spot.x ? Blocktype.Land : Blocktype.Mountain);
            race.explorationManager.ExploreAround(spot.x, spot.y, reach);
            race.jobManager.CreateJobsAround(race, spot.x, spot.y);
            int Field(int x) => race.jobManager.Jobs
                .Where(j => j.ResourceType == GameResource.MainFood && !j.JobName.Contains("worker") && j.JobName.EndsWith($"({x}, {spot.y})"))
                .Single().ResourcesGathered;
            int flat = Field(spot.x + 1), mountain = Field(spot.x - 1);
            Assert.True(mountain * 3 <= flat, $"mountain field {mountain}, flat field {flat}");
        }
        finally { Debug.Sink = previous; }
    }

    private static IEnumerable<GenericCoordinate> Around(GenericCoordinate c, int reach)
    {
        for (int dx = -reach; dx <= reach; dx++)
        {
            int span = reach - Math.Abs(dx);
            for (int dy = -span; dy <= span; dy++) yield return new GenericCoordinate(c.x + dx, c.y + dy);
        }
    }

    private static bool IsWater(Block b) =>
        b.isOcean || b.isLake || b.blockType is Blocktype.Water or Blocktype.Shallowwater or Blocktype.Deepwater;

    private static (GameManager, List<RaceManager>) World()
    {
        Rng.InitState(1);
        Debug.Sink = (level, message) => { };
        var gameManager = TestWorld.LoadedGameManager();
        var races = new RaceSystem(gameManager, new TimeCounter());
        races.CreateRaces.CreateRacesStart();
        return (gameManager, races.RaceDataHolder.raceManagersList.Where(r => r.jobManager?.Jobs != null).ToList());
    }
}
