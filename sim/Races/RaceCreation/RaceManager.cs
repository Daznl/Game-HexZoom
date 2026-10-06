using RaceProgression.Compat;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using static MapData;
using System;

public class RaceManager
{
    public class AliveCharacters
    {
        public List<Character> Characters { get; set; } = new List<Character>();

        public List<Character> OnExpedition { get; set; } = new List<Character>();
        public List<Character> Children { get; set; } = new List<Character>();
        public List<Character> Adults { get; set; } = new List<Character>();
        public List<Character> NotWorkers { get; set; } = new List<Character>();
        public List<Character> Workers { get; set; } = new List<Character>();
        public List<Character> UnEmployed { get; set; } = new List<Character>();
        public List<Character> Employed { get; set; } = new List<Character>();
        public List<Couple> CoupleLookingForHome { get; set; } = new List<Couple>();
        public List<Character> SingleLookingForHome { get; set; } = new List<Character>();
    }

    public class DeadCharacters
    {
        public List<Character> Characters { get; set; } = new List<Character>();
        public List<Character> Children { get; set; } = new List<Character>();
        public List<Character> Adults { get; set; } = new List<Character>();

    }

    public event Action DayIncrementedForCharacters;

    public AliveCharacters aliveCharacters;
    public DeadCharacters deadCharacters;

    // Unity: the GameObject name ("<RaceName> RaceManager") and GetInstanceID().
    public string name;
    public int InstanceId { get; }
    private static int nextInstanceId = 1;

    // Unity wrote the counter text into a UI Text (totalDisplay); the UI now reads/observes this.
    public string CounterText { get; private set; } = "";
    // The same counters as structured rows; empty until the first update.
    public IReadOnlyList<CounterStat> CounterStats { get; private set; } = new List<CounterStat>();
    public event Action<RaceManager> CounterTextChanged;

    // Unity: the RaceBuildingFunctions component on the RaceManager GameObject.
    public RaceBuildingFunctions buildingFunctions;

    public TimeCounter timeCounter;
    public RaceProperties raceProperties;
    public CharacterFunctions characterFunctions;
    public bool hasSpawnedInitialCharacters = false;

    public List<List<Character>> LivingTogether;

    public List<Couple> CoupleLookingForHome;
    public List<Character> SingleLookingForHome;

    // Running totals of deaths by cause, for the dashboard.
    public Dictionary<DeathCause, int> DeathsByCause { get; } = new Dictionary<DeathCause, int>();

    public float deathModifier = 1.0f;
    public float birthModifier = 1.0f;
    public float foodConsumptionModifier = 1.0f;

    public MapData.Territory allocatedTerritory { get; set; }
    public GenericCoordinate spawnPoint;

    public GameManager gameManager;
    public BuildingManager buildingManager;
    public ResourceManager resourceManager;
    public JobManager jobManager;
    public ExplorationManager explorationManager;
    public LivingTogetherManager livingTogetherManager;
    public LivingGroupMovement livingGroupMovement;
    public TechnologyManager technology;

    // Every race in the world (set by CreateRaces), so races can meet and learn from each other.
    public IReadOnlyList<RaceManager> AllRaces { get; set; } = new List<RaceManager>();


    // Unity: Awake()
    public RaceManager(TimeCounter timeCounter, GameManager gameManager)
    {
        InstanceId = nextInstanceId++;

        buildingFunctions = new RaceBuildingFunctions(gameManager);

        characterFunctions = new CharacterFunctions();

        this.timeCounter = timeCounter;

        this.gameManager = gameManager;
    }

    public void SetCounterText(string text, IReadOnlyList<CounterStat> stats)
    {
        CounterText = text;
        CounterStats = stats;
        CounterTextChanged?.Invoke(this);
    }

    // Unity: OnDestroy()
    public void Unsubscribe()
    {
        timeCounter.OnYearIncremented -= OnYearIncremented;
        timeCounter.OnMonthIncremented -= OnMonthIncremented;
        timeCounter.OnDayIncremented -= OnDayIncremented;
    }

    public void Initialise()
    {
        aliveCharacters = new AliveCharacters();
        deadCharacters = new DeadCharacters();

        CoupleLookingForHome = new List<Couple>();
        SingleLookingForHome = new List<Character>();

        timeCounter.SubscribeToRaceStart(raceProperties.RaceStart, _ => characterFunctions.SpawnInitialCharacters(this, timeCounter));

        resourceManager = new ResourceManager();
        resourceManager.Initialise();

        jobManager = new JobManager();
        jobManager.Initialise(this);

        livingTogetherManager = new LivingTogetherManager();
        livingTogetherManager.Initilise();

        buildingManager = new BuildingManager();
        buildingManager.Initialise(this);

        explorationManager = new ExplorationManager();
        explorationManager.Initialise(this,gameManager);

        livingGroupMovement = new LivingGroupMovement();

        technology = new TechnologyManager(this);

        timeCounter.OnYearIncremented += OnYearIncremented;
        timeCounter.OnMonthIncremented += OnMonthIncremented;
        timeCounter.OnDayIncremented += OnDayIncremented;

        // Not in Unity: fill in the counters straight away so they show before the clock starts.
        characterFunctions.UpdateCounterText(this);
    }

    private void OnYearIncremented()
    {
        if (!hasSpawnedInitialCharacters) return;
        resourceManager.RollHarvest(technology.Multiplier(TechEffect.PoorHarvest));
        characterFunctions.IncrementAge(this);
        characterFunctions.UpdateAdultStatus(this);
        characterFunctions.UpdateWorkingStatus(this);
        characterFunctions.UpdateCounterText(this);
    }

    private void OnMonthIncremented()
    {
        if (!hasSpawnedInitialCharacters) return;
        resourceManager.UpdateSeason(timeCounter);
        resourceManager.ApplySpoilage(technology.Multiplier(TechEffect.Spoilage));
        resourceManager.DetermineFoodState(this);
        // Every town builds its own houses (only the starting town used to).
        foreach (Town town in buildingManager.AllTowns) buildingManager.HandleBuilding(this, town);

        explorationManager.HandleExpansion(this);
        technology.UpdateContacts(AllRaces, gameManager?.globalMap);

        jobManager.CalculateJobPriority(resourceManager);

        jobManager.AssignJobsToUnemployed(this);

        jobManager.ReassignJobsBasedOnPriority(this);
        jobManager.BalanceFoodWorkers(this);
        characterFunctions.UpdateCounterText(this);
        livingGroupMovement.MoveGroupsIntoHomes(this);
        foreach (Town town in buildingManager.AllTowns) livingGroupMovement.UpdateHouseOccupancyStatus(this, town);
    }
    private void OnDayIncremented()
    {
        if (!hasSpawnedInitialCharacters) return;
        DayIncrementedForCharacters?.Invoke();
        explorationManager.expeditionManager.UpdateExpeditions(this);

        resourceManager.CalculateProductionAndConsumption(jobManager, this, buildingManager.StartingTown);
        technology.RecordDay();
        technology.AdvanceDay(timeCounter.currentYear);
        characterFunctions.HandleCharacterDeath(this);
        characterFunctions.UpdateAdultThings(this);
        characterFunctions.UpdateCounterText(this);

        foreach (Town town in buildingManager.AllTowns) buildingManager.ProgressBuilding(this, town);
    }
}
