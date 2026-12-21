using RaceProgression.Compat;

// Builds the race-progression object graph. In Unity these objects were components on the
// WorldCreator/CreateRaces GameObjects, wired together in the inspector; this does the same wiring in code.
public class RaceSystem
{
    public GameManager GameManager { get; }
    public TimeCounter TimeCounter { get; }
    public RaceDataHolder RaceDataHolder { get; }
    public CreateRaces CreateRaces { get; }

    public RaceSystem(GameManager gameManager, TimeCounter timeCounter)
    {
        GameManager = gameManager;
        TimeCounter = timeCounter;

        var racePreference = new RacePreference();

        var createRacesFunction = new CreateRacesFunction
        {
            racePreference = racePreference,
            racePreferenceManager = new RacePreferenceManager(),
        };

        var raceRelatedFunctions = new RaceRelatedFunctions(timeCounter, createRacesFunction, gameManager);

        var findSpawnPoints = new FindSpawnPoints();
        findSpawnPoints.Initialize(gameManager);

        var territoryAllocate = new TerritoryAllocate
        {
            racePreference = racePreference,
            gameManager = gameManager,
        };

        RaceDataHolder = new RaceDataHolder();

        CreateRaces = new CreateRaces(gameManager, raceRelatedFunctions, findSpawnPoints, new AssignSpawnPointsToRaces(),
            territoryAllocate, RaceDataHolder, new BuildingSprites());

        territoryAllocate.createRaces = CreateRaces;

        // The land regrows once a month for the whole world, before the races' months.
        timeCounter.OnMonthIncremented += () =>
        {
            if (gameManager?.Land == null) return;
            Land.Month(gameManager.Land, gameManager.Ledger, stock => Land.GameNextDoor(gameManager, stock));
            // The soil tires and recovers, and each new year settles which fields rest (see Tilth).
            Tilth.Month(gameManager, RaceDataHolder, timeCounter);
            // Herds breed, sicken and starve, and empty pastures are stocked (see Herds).
            Herds.Month(gameManager, RaceDataHolder, timeCounter);
            // Unworked land goes back to the wild (see Sites).
            Sites.Month(gameManager, RaceDataHolder, timeCounter);
            // Footpaths are worn and grow over, and roads nobody uses break up (see Ways).
            Ways.Month(gameManager, RaceDataHolder.raceManagersList
                .FindAll(r => r.buildingManager != null && r.aliveCharacters.Characters.Count > 0), Sites.MonthOfYear(timeCounter));
            // Droughts, floods, blight, plague's idle land and families leaving a famine (see Shocks).
            Shocks.Month(gameManager, RaceDataHolder, timeCounter);
        };
    }
}
