using System.Linq;
using RaceProgression.Compat;
using Xunit;
using static MapData;

public class RaceCreationTests
{
    private static RaceSystem CreateRacesOnBundledWorld(int seed)
    {
        Rng.InitState(seed);
        var gameManager = TestWorld.LoadedGameManager();
        var races = new RaceSystem(gameManager, new TimeCounter());
        races.CreateRaces.CreateRacesStart();
        return races;
    }

    [Fact]
    public void CreateRaces_MakesOneRacePerTerritory()
    {
        var races = CreateRacesOnBundledWorld(1);

        Assert.Equal(5, races.RaceDataHolder.raceManagersList.Count);
        Assert.Equal(5, races.RaceDataHolder.RaceDictionary.Count);
        Assert.Equal(5, races.RaceDataHolder.RacePropertyTexts.Count);
        Assert.All(races.RaceDataHolder.raceManagersList, rm => Assert.EndsWith(" RaceManager", rm.name));
    }

    // With more territories than the six land preferences, races sharing a preference used to go
    // without (one territory per preference); the rest now settle the normal biome. The bundled
    // world has only five territories (some without land), so the bigger ones are split in three.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void CreateRaces_EveryTerritoryWithLandGetsARace(int seed)
    {
        Rng.InitState(seed);
        var gameManager = TestWorld.LoadedGameManager();
        var world = gameManager.LoadedWorld;
        foreach (Territory territory in world.territory.Where(t => t.blocks.Count >= 30).ToList())
        {
            var blocks = territory.blocks.OrderBy(b => b.x).ThenBy(b => b.y).ToList();
            int third = blocks.Count / 3;
            territory.blocks = blocks.Take(third).ToList();
            for (int part = 1; part < 3; part++)
            {
                var piece = blocks.Skip(third * part).Take(part == 2 ? blocks.Count : third).ToList();
                world.territory.Add(new Territory(piece[piece.Count / 2], territory.id + 1000 * part, territory.name + " " + part, territory.biome)
                {
                    blocks = piece,
                    TerritoryResources = territory.TerritoryResources,
                });
            }
        }
        var races = new RaceSystem(gameManager, new TimeCounter());
        races.CreateRaces.CreateRacesStart();

        var placed = races.RaceDataHolder.raceManagersList.Where(rm => rm.allocatedTerritory != null).ToList();
        int withLand = world.territory.Count(t => t.blocks.Count > 0);
        Assert.True(withLand > 6);
        Assert.Equal(withLand, placed.Count);
        Assert.All(placed, rm =>
        {
            Assert.NotNull(rm.spawnPoint);
            Assert.Contains(rm.spawnPoint, rm.allocatedTerritory.blocks);
        });
    }

    [Fact]
    public void CreateRaces_EachAllocatedRaceSpawnsInsideItsTerritory()
    {
        var races = CreateRacesOnBundledWorld(2);
        var gameManager = races.GameManager;

        var allocated = races.RaceDataHolder.raceManagersList.Where(rm => rm.allocatedTerritory != null).ToList();
        Assert.NotEmpty(allocated);

        // No territory is handed to two races.
        Assert.Equal(allocated.Count, allocated.Select(rm => rm.allocatedTerritory.id).Distinct().Count());

        foreach (RaceManager raceManager in allocated.Where(rm => rm.spawnPoint != null))
        {
            Assert.Contains(raceManager.spawnPoint, raceManager.allocatedTerritory.blocks);

            // The spawn point is drawn on the building overlay and owned by this race.
            var building = gameManager.mapBuildings[raceManager.spawnPoint.x, raceManager.spawnPoint.y];
            Assert.NotNull(building);
            Assert.Equal(BuildingType.SpawnPoint, building.Type);
            Assert.Equal("SpawnPoint", building.BuildingSprite);
            Assert.Equal(raceManager.InstanceId, building.OwnerID);

            // Initialise ran: managers exist and gathering jobs were created around the spawn.
            Assert.NotNull(raceManager.jobManager);
            Assert.NotEmpty(raceManager.jobManager.availableJobs);
            // The first settlement is a named camp.
            Assert.False(string.IsNullOrWhiteSpace(raceManager.buildingManager.StartingTown.Name));
            Assert.Equal(1, raceManager.buildingManager.StartingTown.TownLevel);
        }
    }

    [Fact]
    public void CreateRaces_WithoutLoadedWorld_LogsErrorAndDoesNothing()
    {
        var gameManager = TestWorld.CreateGameManager();
        var races = new RaceSystem(gameManager, new TimeCounter());

        races.CreateRaces.CreateRacesStart();

        Assert.Empty(races.RaceDataHolder.raceManagersList);
    }
}
