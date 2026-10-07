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
