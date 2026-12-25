using RaceProgression.Compat;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System;
using static MapData;

// Entry point for race creation (Unity: the "Create Races" button / P key).
// In Unity the collaborators were inspector references on the CreateRaces GameObject; here they are
// passed in by RaceSystem, which builds the whole object graph.
public class CreateRaces
{
    public GameManager gameManager;
    public RaceRelatedFunctions raceRelatedFunctions;
    public FindSpawnPoints findSpawnPoints;
    public AssignSpawnPointsToRaces assignSpawnPointsToRaces;
    public TerritoryAllocate territoryAllocate;
    public World world;
    // Set for a planet, which has no territories in its file: it makes the homelands once the races are known.
    public IHomelands Homelands;

    private Dictionary<string, RaceProperties> raceDictionary;

    public RaceDataHolder raceDataHolder;

    public BuildingSprites spawnPointScriptable;

    // Raised once CreateRacesStart has finished setting up every race.
    public event Action RacesCreated;

    public CreateRaces(GameManager gameManager, RaceRelatedFunctions raceRelatedFunctions, FindSpawnPoints findSpawnPoints,
        AssignSpawnPointsToRaces assignSpawnPointsToRaces, TerritoryAllocate territoryAllocate, RaceDataHolder raceDataHolder,
        BuildingSprites spawnPointScriptable)
    {
        this.gameManager = gameManager;
        this.raceRelatedFunctions = raceRelatedFunctions;
        this.findSpawnPoints = findSpawnPoints;
        this.assignSpawnPointsToRaces = assignSpawnPointsToRaces;
        this.territoryAllocate = territoryAllocate;
        this.raceDataHolder = raceDataHolder;
        this.spawnPointScriptable = spawnPointScriptable;
    }

    public void CreateRacesStart()
    {
        if (gameManager == null || gameManager.LoadedWorld == null || gameManager.LoadedWorld.territory == null)
        {
            Debug.LogError("CreateRaces: LoadedWorld or territory is null! Ensure a map/world is loaded first.");
            return;
        }

        if (gameManager.gameMapBlocks == null)
        {
            // Unity threw a NullReferenceException in spawn-point scoring here; fail with a clear message instead.
            Debug.LogError("CreateRaces: the map has not been loaded! Press Load Map after Load World.");
            return;
        }

        if (raceDataHolder.raceManagersList.Count > 0)
        {
            // Unity allowed a second run, which added another set of races to the same territories. Races are
            // matched to territories by name, so a repeated random name gave a race a spawn point but no
            // territory, and it crashed in JobManager.CreateJobsAroundSpawn.
            Debug.LogWarning("CreateRaces: races have already been created for this world.");
            return;
        }

        world = gameManager.LoadedWorld;
        int numRaces = Homelands != null ? Homelands.RaceCount(world) : world.territory.Count;
        // Create the race dictionary
        raceDictionary = raceRelatedFunctions.CreateRaceDictionary(numRaces);

        // Assign the race dictionary to the RaceDataHolder
        raceDataHolder.SetRaceDictionary(raceDictionary);

        // Write the race descriptions (Unity: into the UI Text components)
        raceDataHolder.RacePropertyTexts = raceRelatedFunctions.WriteRaceProperties(raceDictionary);

        foreach (var entry in raceDictionary)
        {
            // Call the CreateRaceManager function to create and initialize a new RaceManager
            RaceManager raceManager = raceRelatedFunctions.CreateRaceManager(entry.Value);

            // Set the RaceManager name using entry.Value.RaceName
            raceManager.name = entry.Value.RaceName + " RaceManager";

            // Add the RaceManager reference to the RaceDataHolder
            raceDataHolder.raceManagersList.Add(raceManager);
        }
        raceDataHolder.LogRaceManagers();

        //Ordering and scoring races with locations:
        List<RaceManager> sortedRaceManagers = raceDataHolder.raceManagersList.OrderBy(rm => rm.raceProperties.RaceStart).ToList();
        Homelands?.Allocate(sortedRaceManagers, world);
        territoryAllocate.AllocateTerritoriesBasedOnPreferences(sortedRaceManagers, world);

        //creates a list of spawn points for every race inside every territory
        findSpawnPoints.F.RequireWoodAtStart = Homelands?.RequireWoodAtStart ?? false;
        findSpawnPoints.F.MinStartFertility = Homelands?.MinStartFertility ?? 0f;
        findSpawnPoints.FindSpawnPointsForEachTerritory();

        assignSpawnPointsToRaces.AssignSpawnPoints(gameManager, raceDataHolder.raceManagersList);

        gameManager.InitialiseBuildingArray();

        // Loop through all race managers to set their spawn points and Initialize resource and jobmanager
        foreach (RaceManager raceManager in raceDataHolder.raceManagersList)
        {
            if (raceManager.spawnPoint != null)
            {
                // Convert the generic coordinate to Vector2Int for the building location
                Vector2Int spawnPointLocation = new Vector2Int(raceManager.spawnPoint.x, raceManager.spawnPoint.y);

                // Retrieve the spawn point sprite from the scriptable object
                string spawnPointSprite = spawnPointScriptable != null ? spawnPointScriptable.spawnPointSprite : null;

                // Access the RaceBuildingFunctions component to add the spawn point building
                RaceBuildingFunctions buildingFunctions = raceManager.buildingFunctions;

                if (buildingFunctions != null)
                {
                    // Add the spawn point building element
                    buildingFunctions.AddBuildingElement(spawnPointLocation, spawnPointSprite, raceManager.InstanceId, BuildingType.SpawnPoint);
                }
                else
                {
                    Debug.LogWarning("RaceBuildingFunctions component not found on " + raceManager.name);
                }

                raceManager.AllRaces = raceDataHolder.raceManagersList;
                raceManager.Initialise();
            }
            else
            {
                Debug.LogWarning($"Spawn point not set for {raceManager.name}");
            }
        }

        // Call UpdateBuildingOverlay after adding all spawn points to optimize performance
        gameManager.UpdateBuildingOverlay();

        RacesCreated?.Invoke();
    }
}
