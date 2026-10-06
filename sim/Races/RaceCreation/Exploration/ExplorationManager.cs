using RaceProgression.Compat;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using static BuildingManager;
using static MapData;
using System;


public class ExplorationManager
{
    public bool initialSearch = false;

    public ExpeditionManager expeditionManager;
    public FindSpawnPoints findSpawnPoints;
    public RaceManager raceManager;
    public GameManager gameManager;

    public bool constructingNewTown;

    public class AccessibleBlocks
    {
        public HashSet<GenericCoordinate> ExploredBlocks { get; set; } = new HashSet<GenericCoordinate>();
        public HashSet<GenericCoordinate> SeenBlocks { get; set; } = new HashSet<GenericCoordinate>();
    }

    public AccessibleBlocks accessibleBlocks;

    public struct ResourceScores
    {
        public int FoodScore;
        public int WoodScore;
        public int OreScore;
        public int BonusFoodScore;
        public int BonusWoodScore;
        public int BonusOreScore;

    }
    public bool searchAroundTownsComplete;
    public bool searchAroundTownsInProgress;


    public void Initialise(RaceManager inRaceManager, GameManager inGameManager)
    {
        constructingNewTown = false;
        gameManager = inGameManager;
        expeditionManager = new ExpeditionManager();
        expeditionManager.Initialise();
        findSpawnPoints = new FindSpawnPoints();
        raceManager = inRaceManager;

        expeditionManager.gameManager = inGameManager;
        initialSearch = false;
        searchAroundTownsComplete = false;
        searchAroundTownsInProgress = false;
        accessibleBlocks = new AccessibleBlocks();

        UpdateExplorationAndVisibility(raceManager.spawnPoint, inGameManager.globalMap);
    }

    public void UpdateExplorationAndVisibility(GenericCoordinate currentPosition, Dictionary<GenericCoordinate, Block> globalMap)
    {
        UpdateExploredBlocks(currentPosition, globalMap);
        UpdateSeenBlocksBasedOnExplored(currentPosition, globalMap);
        //Debug.Log("UpdateExplorationAndVisibility");
    }

    // Updates explored blocks from the current position
    private void UpdateExploredBlocks(GenericCoordinate currentPosition, Dictionary<GenericCoordinate, Block> globalMap)
    {
        //Debug.Log("UpdateExploredBlocks");
        // Assuming the radius for directly explored blocks is smaller
        UpdateBlocksAroundPoint(currentPosition, 1, accessibleBlocks.ExploredBlocks, globalMap); // Example radius: 1
    }

    // Updates seen blocks based on the explored blocks
    private void UpdateSeenBlocksBasedOnExplored(GenericCoordinate currentPosition, Dictionary<GenericCoordinate, Block> globalMap)
    {
        //Debug.Log("UpdateSeenBlocksBasedOnExplored");
        // Iterate over each explored block and update surrounding blocks as "seen"
        // Assuming a larger radius for seen blocks around each explored block
        foreach (var exploredCoord in accessibleBlocks.ExploredBlocks)
        {
            UpdateBlocksAroundPoint(exploredCoord, 2, accessibleBlocks.SeenBlocks, globalMap); // Example radius: 2 for seen
        }

        // Directly update seen blocks around the current position with an even larger radius
        // This accounts for areas the explorer can see but hasn't directly explored
        UpdateBlocksAroundPoint(currentPosition, 3, accessibleBlocks.SeenBlocks, globalMap); // Example radius: 3 for seen
    }

    private void UpdateBlocksAroundPoint(GenericCoordinate center, int distance, HashSet<GenericCoordinate> targetSet, Dictionary<GenericCoordinate, Block> globalMap)
    {
        for (int dx = -distance; dx <= distance; dx++)
        {
            for (int dy = -distance; dy <= distance; dy++)
            {
                if (Math.Abs(dx) + Math.Abs(dy) <= distance)
                {
                    GenericCoordinate coord = new GenericCoordinate(center.x + dx, center.y + dy);
                    if (globalMap.ContainsKey(coord))
                    {
                        targetSet.Add(coord);
                    }
                }
            }
        }
    }


    // A race that has outgrown its land founds a new town. (This used to wait for an exploring
    // expedition, but expeditions rarely came back, so races hardly ever expanded. Races now know
    // the land within KnownRadius of their towns.)
    public void HandleExpansion(RaceManager raceManager)
    {
        if (constructingNewTown || !CheckIfShouldExpand(raceManager, raceManager.resourceManager, raceManager.buildingManager)) return;

        // Finding a site is costly; after a failed search, wait a year before looking again.
        if (raceManager.timeCounter.currentYear < nextSiteSearchYear) return;
        CoordinateWithAmount location = PickExpansionLocation();
        if (location == null)
        {
            nextSiteSearchYear = raceManager.timeCounter.currentYear + 1; // no land left nearby that would add enough
            return;
        }
        raceManager.buildingManager.ConstructNewTown(location, raceManager);
        constructingNewTown = true;
        Debug.Log("HandleExpansion: FindExpansionsLocation");
    }

    public const float LandFullShare = 0.85f;
    public const int MinNewTilesForTown = 10;
    public const int SettledTownResidents = 40;

    public bool CheckIfShouldExpand(RaceManager raceManager, ResourceManager resourceManager, BuildingManager buildingManager)
    {
        // The land is nearly all worked: most of the food jobs the race can take are taken, so
        // people leave to farm somewhere new, once every town has been settled (so a town whose
        // land adds little doesn't set off another straight away).
        var openFood = raceManager.jobManager.Jobs.Where(j => j.ResourceType == GameResource.MainFood && JobManager.IsOpen(j, raceManager)).ToList();
        if (openFood.Count > 0 && openFood.Count(j => j.AssignedCharacter != null) >= LandFullShare * openFood.Count
            && buildingManager.AllTowns.All(t => t.Residents >= SettledTownResidents))
        {
            return true;
        }

        // Then check if all towns, including starting and expansion, are at housing capacity
        return buildingManager.AllTownsFull();

    }

    public void SearchAroundTowns(Town town, JobManager jobManager)
    {
        List<Job> jobs = new List<Job>();
        Vector2Int location = new Vector2Int(town.Location.x, town.Location.y);

        string[] jobNames = new string[] { "Search North", "Search South", "Search East", "Search West" };
        List<SearchConditions> searchConditions = new List<SearchConditions>();

        foreach (string jobName in jobNames)
        {
            Job job = new Job(jobName, GameResource.Explorer, 0, 10, null);
            jobs.Add(job);
            jobManager.AddJob(job);
            Debug.Log($"Creating job '{jobName}' for Expedition");
            SearchConditions newSearchCondition = new SearchConditions();
            searchConditions.Add(newSearchCondition);

        }

        Expedition expedition = new Expedition(jobs, ExpeditionType.SearchNSEWFromPoint, searchConditions, location);
        expeditionManager.expeditions.Add(expedition);
        searchAroundTownsInProgress = true;
        Debug.Log($"Creating Expedition");
    }

    private int nextSiteSearchYear;
    public const int KnownRadius = 10;
    public const int MinTownSpacing = 4;

    // The best place for a new town: land within KnownRadius of a town, not too close to one, that
    // opens up at least MinNewTilesForTown unworked tiles. Of those, the race's land preference
    // picks a shortlist and the one adding the most land wins. Null if there is none.
    public CoordinateWithAmount PickExpansionLocation()
    {
        var towns = raceManager.buildingManager.AllTowns;
        var map = gameManager?.globalMap;
        if (map == null) return null;

        var candidates = new HashSet<GenericCoordinate>();
        var newTiles = new Dictionary<GenericCoordinate, int>();
        foreach (Town town in towns)
        {
            for (int dx = -KnownRadius; dx <= KnownRadius; dx++)
            {
                for (int dy = -KnownRadius; dy <= KnownRadius; dy++)
                {
                    var c = new GenericCoordinate(town.Location.x + dx, town.Location.y + dy);
                    if (candidates.Contains(c) || newTiles.ContainsKey(c)) continue;
                    if (!map.TryGetValue(c, out Block block) || block.isOcean || block.isLake) continue;
                    if (towns.Any(t => System.Math.Abs(t.Location.x - c.x) + System.Math.Abs(t.Location.y - c.y) < MinTownSpacing)) continue;
                    int gain = raceManager.jobManager.UnworkedTilesAround(raceManager, c.x, c.y);
                    newTiles[c] = gain;
                    if (gain >= MinNewTilesForTown) candidates.Add(c);
                }
            }
        }
        if (candidates.Count == 0) return null;

        findSpawnPoints.Initialize(gameManager);
        CoordinateWithAmount selectedLocation = findSpawnPoints.FindSpawnPointsForPreference(raceManager.raceProperties.LandPreference, candidates)
            .OrderByDescending(l => newTiles[new GenericCoordinate(l.x, l.y)]).ThenByDescending(l => l.amount)
            .FirstOrDefault();

        if (selectedLocation != null) Debug.Log($"Selected Expansion Location: X={selectedLocation.x}, Y={selectedLocation.y}");
        return selectedLocation;
    }
}
