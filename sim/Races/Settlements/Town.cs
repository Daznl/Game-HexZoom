using RaceProgression.Compat;
using System;
using System.Collections.Generic;
using static MapData;

public class Town
{
    public string Name { get; set; }
    public Vector2Int Location { get; set; }

    // What the place is called, 1 (camp) to 5 (great city): read off what it is (see Settlements.TierOf), and nothing
    // in its growth depends on it.
    public int TownLevel => Settlements.TierOf(this);
    // As measured each month (see Settlements.Measure): its people, whether roads meet here, the people its food, water and
    // fuel support, and the months in a row it has been near the smallest of those.
    public int Headcount { get; set; }
    public bool RoadHub { get; set; }
    // The share of its workers who live by crafts, trade, services or mining, not by the land, over the last year or so (see Settlements.TierOf).
    public float TownWork { get; set; }
    public float FoodSupport { get; set; }
    public float WaterSupport { get; set; }
    public float FuelSupport { get; set; }
    public int PressedMonths { get; set; }
    // The name last told of, for the log and the events, and how far round it has explored.
    public int ToldLevel { get; set; } = 1;
    public int ExploredRadius { get; set; } = 5;
    // Why and when it was founded ("land", "ore", "wood", "crowding"; null for the first).
    public string FoundedFor { get; set; }
    public int FoundedYear { get; set; }
    // Why the race settled here, for the tile inspector (see ExplorationManager.FoundingStory).
    public string FoundingStory { get; set; }
    // Whether a road has been looked for to the race's other settlements (see Roads).
    public bool OnRoad { get; set; }
    // Whether it is joined to the race's road network (see Roads).
    public bool Linked { get; set; }
    // How hard town life is on it (0: not at all; see Settlements.UrbanStrain), worked out monthly.
    public float CrowdStrain { get; set; }
    // Fuel (see Settlements.MeasureFuel): wood a year it needs beyond what its own forests give, the wood bought and delivered
    // this month, and in each of the last months.
    public float FuelShortfall { get; set; }
    public float WoodImportedThisMonth;
    internal readonly Queue<float> WoodImports = new Queue<float>();

    // Its decline and end (see LifeCycle): months in a row it has been failing, or has had nobody; whether it has ever had
    // people, or fuel enough; the year it was abandoned; and what has fallen to ruin in it.
    public int FailingMonths, EmptyMonths;
    public bool Peopled, HadFuel;
    public int? AbandonedYear;
    public bool Abandoned => AbandonedYear != null;
    public int RuinedHouses, RuinedWorks;
    // The year a clan last split off it (see ExplorationManager.SplittingTown).
    public int SplitYear;

    // What the settlement holds: food, wood, ore and rare stones, and what its workers bring in a
    // day (see docs/SETTLEMENT_STORES.md). A field, so it can be passed by ref.
    public ResourceStruct Store;
    // The unbuilt land the settlement wants, best first, and the food a day it is short of, left by JobManager.BalanceFoodWorkers
    // for LandPlanner (null: none).
    public List<LandWant> WantsLand;
    public float LandShortfall;
    // Slots of new land its hands and tools can still open (LandPlanner), and the year it last reported hunger.
    public float LandAllowance;
    public int HungerLoggedYear = -1;
    // Whether it has gone hungry this year, and in how many years running (see Shocks).
    public bool HungryThisYear;
    public int FamineYears;
    // Its purse, and its income from people last month (see Wealth, docs/WEALTH.md).
    public float Wealth;
    public float WealthIncome;
    // How well it is fed (see ResourceManager).
    public TownFood FoodState { get; } = new TownFood();
    // What it needs in the way of civic buildings (see Needs).
    public NeedState Needs { get; } = new NeedState();

    public List<Construction> constructionsInProgress = new List<Construction>();
    public List<TownConstruction> townConstructionInProgress = new List<TownConstruction>();

    public List<Building> Houses { get; private set; } = new List<Building>();
    public List<Building> OccupiedHouse { get; private set; } = new List<Building>();
    public List<Building> UnoccupiedHouse { get; private set; } = new List<Building>();
    // Workplaces and civic buildings (see TownPlanner).
    public List<Building> Works { get; private set; } = new List<Building>();

    public bool Has(string buildingId) => Works.Exists(b => b.Definition.Id == buildingId);
    public bool IsBuilding(string buildingId) => constructionsInProgress.Exists(c => c.building.Definition.Id == buildingId);

    // People the town's houses sleep, and people living in them.
    public int Beds => System.Linq.Enumerable.Sum(Houses, h => h.Capacity);
    public int Residents => System.Linq.Enumerable.Sum(OccupiedHouse, h => h.OccupantGroup?.Members.Count ?? 0);

    public Town(string name, Vector2Int location)
    {
        Name = name;
        Location = location;
    }

    public void AddWork(Building building)
    {
        Works.Add(building);
        building.Town = this;
    }

    // Method to add a building as unoccupied initially
    public void AddUnoccupiedHouse(Building building)
    {
        UnoccupiedHouse.Add(building);
        Houses.Add(building);
        building.Town = this;
    }

    // Method to move a building from unoccupied to occupied
    // This could be called when characters move into an unoccupied home
    public void OccupyHouse(Building building)
    {
        if (UnoccupiedHouse.Remove(building))
        {
            OccupiedHouse.Add(building);
        }
    }
}

// A settlement being founded, built on its site like a building (see Founding).
public class TownConstruction
{
    public int totalToConstruct;
    public int progress;
    public List<Job> jobs;
    public Vector2Int location;
    public Town town;
    // Wood and food carried to the site and not yet used; what the work has used; all delivered.
    public ResourceStruct Stock;
    public Dictionary<string, int> Paid = new Dictionary<string, int>();
    public Dictionary<string, int> Delivered = new Dictionary<string, int>();

    public int BuildersOnSite, BuildersOnTheWay, HungryBuilders, RunsSent, Eaten;
    public bool WaitingForMaterials;
    public int? StartDay, LastWorkDay;
    // Finished (the settlement stands), or given up.
    public bool Built, Abandoned;

    public TownConstruction(int inTotalToConstruct, Vector2Int inLocation, Town inTown)
    {
        totalToConstruct = inTotalToConstruct;
        progress = 0; // Assuming progress should start at 0
        jobs = new List<Job>(); // Initialize the jobs list
        location = inLocation;
        town = inTown;
        //this.town = town;
    }
}
