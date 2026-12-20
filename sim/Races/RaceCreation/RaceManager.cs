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

        // Away from home: scouts, porters, and people on the road or staying elsewhere (Travel).
        public HashSet<Character> OnExpedition { get; set; } = new HashSet<Character>();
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
    // A new history numbers its races from 1 again, so names and the order of trading are the same as in a fresh process (see PlanetHistory.Begin).
    public static void ResetInstanceIds() => nextInstanceId = 1;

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
    // Everyone ever born into the race; also each character's Id.
    public int CharactersEverBorn;

    public List<List<Character>> LivingTogether;

    public List<Couple> CoupleLookingForHome;
    public List<Character> SingleLookingForHome;

    // Running totals of deaths by cause, for the dashboard.
    public Dictionary<DeathCause, int> DeathsByCause { get; } = new Dictionary<DeathCause, int>();

    // Each settlement's food sets its own people's deaths, births and rations (Town.FoodState);
    // these are the race's averages, for the screens.
    public float deathModifier = 1.0f;
    public float birthModifier = 1.0f;
    // Births also follow work: couples with no living to be had marry later and have fewer
    // children (see JobManager.BirthModifierForIdle). Set monthly, for the race and for each
    // settlement (TownFood.WorkBirthModifier).
    public float workBirthModifier = 1.0f;
    // A band this small keeps having children whatever the work, so illness can't end it.
    public const int SmallBand = 40;
    public float foodConsumptionModifier = 1.0f;
    // Food lost to overcrowded settlements (1 = none), and how overcrowded each one is. Set monthly.
    public float crowdingFoodFactor = 1.0f;
    public Dictionary<Town, float> TownCrowding { get; } = new Dictionary<Town, float>();

    public MapData.Territory allocatedTerritory { get; set; }
    public GenericCoordinate spawnPoint;

    public GameManager gameManager;
    // The map's shape: every distance, neighbour and reach goes through it (sim/Core/Grid). Without a
    // map loaded (some tests) every place exists.
    public IGrid Grid => gameManager?.Grid ?? SquareGrid.Unbounded;
    public BuildingManager buildingManager;
    public ResourceManager resourceManager;
    public JobManager jobManager;
    public ExplorationManager explorationManager;
    public LivingTogetherManager livingTogetherManager;
    public LivingGroupMovement livingGroupMovement;
    public TechnologyManager technology;
    public HousingPlanner housing;
    // Workplaces and civic buildings (see TownPlanner).
    public TownPlanner works;
    public TradeManager trades;
    // What its settlements bought and sold on the market (see Market).
    public MarketLedger market = new MarketLedger();
    public HealthManager health;
    // The world's droughts and blights, shared by every race (see Shocks).
    public ShockState shocks;
    public Travel travel;
    // How each settlement manages its forests (see Forests).
    public Forests forests;
    // Experience and callings of the race's workers (see ProfessionManager).
    public ProfessionManager professions;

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

        // The first settlement exists before its land is opened for work.
        buildingManager = new BuildingManager();
        buildingManager.Initialise(this);
        resourceManager.Attach(this);

        jobManager = new JobManager();
        jobManager.Initialise(this);

        livingTogetherManager = new LivingTogetherManager();
        livingTogetherManager.Initilise();

        explorationManager = new ExplorationManager();
        explorationManager.Initialise(this,gameManager);

        livingGroupMovement = new LivingGroupMovement();

        technology = new TechnologyManager(this);
        housing = new HousingPlanner();
        works = new TownPlanner();
        trades = new TradeManager(this);
        health = new HealthManager(this);
        travel = new Travel(this);
        forests = new Forests(this);
        professions = new ProfessionManager(this);

        timeCounter.OnYearIncremented += OnYearIncremented;
        timeCounter.OnMonthIncremented += OnMonthIncremented;
        timeCounter.OnDayIncremented += OnDayIncremented;

        // Not in Unity: fill in the counters straight away so they show before the clock starts.
        characterFunctions.UpdateCounterText(this);
    }

    private void OnYearIncremented()
    {
        if (!hasSpawnedInitialCharacters) return;
        resourceManager.RollHarvest();
        characterFunctions.IncrementAge(this);
        characterFunctions.UpdateAdultStatus(this);
        characterFunctions.UpdateWorkingStatus(this);
        characterFunctions.UpdateCounterText(this);
    }

    private void OnMonthIncremented()
    {
        if (!hasSpawnedInitialCharacters) return;
        // Each settlement's food rots, and its stock sets its people's rations and births.
        resourceManager.Month(this);
        technology?.LookForAnimals();
        // People with no work where they live move to a sister settlement that has some.
        Settlements.Migrate(this);
        // Each settlement's capacity is measured and its name read off; overcrowded ones suffer (see Settlements).
        // Before anyone staffs a building site or a trade: both go by the surplus measured here.
        foreach (var (town, rose) in Settlements.Measure(this))
        {
            explorationManager.Log(rose ? $"{town.Name} grew into a {Settlements.Tier(town).Name.ToLowerInvariant()}" : $"{town.Name} shrank to a {Settlements.Tier(town).Name.ToLowerInvariant()}");
        }
        // Houses are built when households need them (see HousingPlanner).
        housing.Update(this);
        // People who moved settlement set out for their new home with their share of food.
        travel.Moved();

        // Failing places lose their people, empty ones are abandoned and what stands empty falls (see LifeCycle).
        if (LifeCycle.Month(this)) travel.Moved();
        TownCrowding.Clear();
        foreach (Town town in buildingManager.AllTowns) TownCrowding[town] = Settlements.Overcrowding(town, this);
        crowdingFoodFactor = Settlements.RaceFoodFactor(this);
        foreach (var (town, over) in TownCrowding) town.FoodState.CrowdingFoodFactor = 1f - Settlements.FoodLoss(over);
        UpdateSettlementMarkers();
        Roads.Month(this);
        Tracks.Month(this);
        // Scouts go out, and new settlements are founded where they found good land. Races meet
        // only when their scouts do.
        explorationManager.Month();
        health.Month();

        // The month just worked counts towards everyone's experience, before jobs change hands.
        professions.MonthTick();

        // Each settlement earns from its people, and the race's settlements buy from one another
        // what they are short of (see Wealth, Market).
        Wealth.Month(this);
        Capitals.Month(this);
        Market.Run(this);
        // Each settlement opens or closes its woodcutting by what it needs, and clears forest for
        // fields when its farmland is full (see Forests).
        forests.Month();
        // Resting fields' jobs are closed (see Tilth).
        jobManager.SiteMonth(this);
        // Trades (crafts and services) open or close jobs before people look for work.
        trades.Month();
        // What each settlement needs in the way of civic buildings (see Needs); built from next month.
        Needs.Month(this);
        jobManager.CalculateJobPriority(this);

        // People work for the settlement they live in (see docs/SETTLEMENT_STORES.md).
        jobManager.LeaveOtherSettlementsWork(this);
        jobManager.AssignJobsToUnemployed(this);

        jobManager.ReassignJobsBasedOnPriority(this);
        jobManager.BalanceFoodWorkers(this);
        jobManager.KeepMiners(this);
        workBirthModifier = aliveCharacters.Characters.Count < SmallBand ? 1f : JobManager.BirthModifierForIdle(JobManager.IdleShare(this));
        jobManager.SetWorkBirthModifiers(this);
        // Moves and changes of work for everyone's life story, once jobs have settled.
        LifeRecorder.Month(this);
        characterFunctions.UpdateCounterText(this);
    }
    // Roads being laid (see Roads).
    private List<RoadProject> roadWorks;
    public List<RoadProject> RoadWorks => roadWorks ??= new List<RoadProject>();

    // How worn each way its people walk is, by link (see Tracks).
    private Dictionary<int, int> trackWear;
    public Dictionary<int, int> TrackWear => trackWear ??= new Dictionary<int, int>();

    // The capital (see Capitals): where the race began until another settlement passes it.
    private Town capital;
    public Town Capital => capital ?? buildingManager?.StartingTown;
    public int CapitalSince { get; private set; }

    public void SetCapital(Town town)
    {
        capital = town;
        CapitalSince = timeCounter.currentYear;
    }

    // An abandoned settlement's marker leaves the map.
    public void RemoveMarker(Town town)
    {
        markedLevel.Remove(town);
        var map = gameManager?.mapBuildings;
        if (map == null || !gameManager.Grid.Contains(town.Location.x, town.Location.y)) return;
        if (map.At(town.Location.x, town.Location.y) is GameManager.BuildingInfo marker && marker.Type == BuildingType.Town)
        {
            map[town.Location.x, town.Location.y] = null;
            gameManager.UpdateBuildingOverlay();
        }
    }

    // Each settlement is drawn on the map by its tier; redrawn when that changes.
    private readonly Dictionary<Town, int> markedLevel = new Dictionary<Town, int>();

    private void UpdateSettlementMarkers()
    {
        if (gameManager?.mapBuildings == null || buildingFunctions == null) return;
        foreach (Town town in buildingManager.AllTowns)
        {
            // The tile inspector lists the settlement's buildings and why it was founded.
            var map = gameManager.mapBuildings;
            if (map.At(town.Location.x, town.Location.y) is GameManager.BuildingInfo marker && marker.Type == BuildingType.Town)
            {
                marker.Buildings = TownPlanner.Describe(town);
                marker.Founded = town.FoundingStory;
                var (spent, earned) = market.Current(timeCounter.currentYear).Towns.GetValueOrDefault(town);
                marker.Wealth = $"{town.Wealth:N0} (+{town.WealthIncome:N0} a month); this year spent {spent:N0}, earned {earned:N0} at market";
            }
            int drawn = town.TownLevel + (town == Capital ? 10 : 0);
            if (markedLevel.TryGetValue(town, out int level) && level == drawn) continue;
            markedLevel[town] = drawn;
            buildingFunctions.AddBuildingElement(new Vector2Int(town.Location.x, town.Location.y), Settlements.MarkerSprite(town, this),
                InstanceId, BuildingType.Town, Settlements.Describe(town));
        }
    }

    private void OnDayIncremented()
    {
        if (!hasSpawnedInitialCharacters) return;
        DayIncrementedForCharacters?.Invoke();
        explorationManager.expeditionManager.UpdateExpeditions(this);
        // People on the road arrive; builders set out for their work, and home when it is done.
        travel.Day();
        Roads.Day(this);

        resourceManager.Day(this);
        trades.Day();
        technology.RecordDay();
        technology.AdvanceDay(timeCounter.currentYear);
        health.Day();
        characterFunctions.HandleCharacterDeath(this);
        characterFunctions.UpdateAdultThings(this);
        // The counters are refreshed monthly (12 times a second at normal speed); rebuilding
        // them every day was a quarter of the simulation's time in big races.

        Founding.UpdateRuns(this);
        Market.UpdateCaravans(this);
        foreach (Town town in buildingManager.AllTowns) buildingManager.ProgressBuilding(this, town);
        buildingManager.ProgressFoundings(this);
    }
}
