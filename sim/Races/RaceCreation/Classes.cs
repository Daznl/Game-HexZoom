using RaceProgression.Compat;
using System.Collections;
using System.Collections.Generic;
using System;
using static MapData;

public class Couple
{
    public List<Character> characters { get; set; }

    public Couple(Character partner1, Character partner2)
    {
        characters = new List<Character> { partner1, partner2 };
    }
}
public class Building
{
    public enum BuildingFunction
    {
        House,     // homes where characters live
        Workplace, // where a trade works (see TownPlanner)
        Civic,     // a settlement's shrines, halls and walls
    }

    public BuildingFunction Function { get; set; } // Specifies the function of the building
    public LivingGroup OccupantGroup { get; set; }
    /*public List<Character> Occupants { get; set; } = new List<Character>();*/ // Characters living in the building

    // What kind of building this is (buildings.json) and, for a house, how many people it sleeps.
    public BuildingDefinition Definition { get; }
    // The town the building stands in (set when it is added to a town).
    public Town Town { get; set; }
    public int Capacity => Definition?.Capacity ?? 0;

    public Building(BuildingDefinition definition)
    {
        Function = definition == null || definition.IsHouse ? BuildingFunction.House
                 : definition.IsWorkplace ? BuildingFunction.Workplace : BuildingFunction.Civic;
        Definition = definition;
    }

    public void SetOccupantGroup(LivingGroup group)
    {
        OccupantGroup = group;
        if (group != null)
        {
            group.IsHoused = true;
            group.CurrentHome = this;
        }
    }

    public void ClearOccupantGroup()
    {
        if (OccupantGroup != null)
        {
            OccupantGroup.IsHoused = false;
            OccupantGroup.CurrentHome = null;
            OccupantGroup = null;
        }
    }
}

public class Town
{
    public string Name { get; set; }
    public Vector2Int Location { get; set; }

    // The settlement's tier, 1 (camp) to 5 (great city); see Settlements.
    public int TownLevel { get; set; }
    // Why and when it was founded ("land", "ore", "wood", "crowding"; null for the first).
    public string FoundedFor { get; set; }
    public int FoundedYear { get; set; }
    // The year it fell below half its tier's population (-1 when it hasn't).
    public int LowSinceYear { get; set; } = -1;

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

    public Town(string name, Vector2Int location, int level)
    {
        Name = name;
        Location = location;
        TownLevel = level;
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

public class TownConstruction
{
    //public Town town;
    public int totalToConstruct;
    public int progress;
    public List<Job> jobs;
    public Vector2Int location;
    public Town town;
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
public class Construction
{
    public Town town;
    public int totalToConstruct; // labour (builder stamina-days)
    public int progress;
    public Building building;
    public List<Job> jobs;
    // Materials paid so far; a site pays for its progress as it goes and stalls when the store is empty.
    public Dictionary<string, int> paid = new Dictionary<string, int>();
    public bool waitingForMaterials;
    // The building company working this site (races with Master Builders only).
    public BuilderCompany company;

    public Construction(Building inBuilding, Town inTown)
    {
        building = inBuilding;
        town = inTown;
        totalToConstruct = inBuilding.Definition.Labour;
        progress = 0;
        jobs = new List<Job>();
    }
}

public class LivingGroup
{
    public List<Character> Members { get; set; }
    public bool IsHoused { get; set; }
    public Building CurrentHome { get; set; } // This could be null for homeless groups

    public LivingGroup(List<Character> members, bool isHoused, Building currentHome = null)
    {
        Members = members;
        IsHoused = isHoused;
        CurrentHome = currentHome;
    }
}

public enum Gender
{
    Male,
    Female
}
public struct Date
{
    public int Years { get; set; }
    public int Days { get; set; }

    public Date(int years, int days)
    {
        Years = years;
        Days = days;
    }

    public override string ToString()
    {
        return $"Year: {Years}, Day: {Days}";
    }

}

public enum GameResource
{
    MainFood,
    MainWood,
    MainOre,
    BonusFood,
    BonusWood,
    BonusOre,
    LuxuryResource,
    Builder,
    Explorer,
    Fish,       // food from water tiles (and rivers, coasts)
    Herd,       // food from grazing herds, plus wool and hides
    Craft,      // a trade that makes goods (see TradeManager)
    Service,    // a trade that serves the people: healers, guards...
}

public struct ResourceStruct
{
    public int Food, Wood, Ore, BonusFood, BonusWood, BonusOre, LuxuryResource;
    public int FoodProductionRate, WoodProductionRate, OreProductionRate, BonusFoodProductionRate, BonusWoodProductionRate, BonusOreProductionRate, LuxuryResourceProductionRate;
    public int FoodConsumptionRate, WoodConsumptionRate, OreConsumptionRate, BonusFoodConsumptionRate, BonusWoodConsumptionRate, BonusOreConsumptionRate, LuxuryResourceConsumptionRate;
    public float FoodPriority, WoodPriority, OrePriority, BonusFoodPriority, BonusWoodPriority, BonusOrePriority, LuxuryResourcePriority;

    public ResourceStruct(
        int foodTotal, int woodTotal, int oreTotal, int bonusFoodTotal, int bonusWoodTotal, int bonusOreTotal, int luxuryResourceTotal)
    {
        Food = foodTotal;
        Wood = woodTotal;
        Ore = oreTotal;
        BonusFood = bonusFoodTotal;
        BonusWood = bonusWoodTotal;
        BonusOre = bonusOreTotal;
        LuxuryResource = luxuryResourceTotal;

        FoodProductionRate = 0;
        WoodProductionRate = 0;
        OreProductionRate = 0;
        BonusFoodProductionRate = 0;
        BonusWoodProductionRate = 0;
        BonusOreProductionRate = 0;
        LuxuryResourceProductionRate = 0;

        FoodConsumptionRate = 0;
        WoodConsumptionRate = 0;
        OreConsumptionRate = 0;
        BonusFoodConsumptionRate = 0;
        BonusWoodConsumptionRate = 0;
        BonusOreConsumptionRate = 0;
        LuxuryResourceConsumptionRate = 0;

        FoodPriority = 0;
        WoodPriority = 0;
        OrePriority = 0;
        BonusFoodPriority = 0;
        BonusWoodPriority = 0;
        BonusOrePriority = 0;
        LuxuryResourcePriority = 0;
    }
    public ResourceStruct SetAllResourcePriorities(float foodPriority, float woodPriority, float orePriority, float bonusFoodPriority, float bonusWoodPriority, float bonusOrePriority, float luxuryResourcePriority)
    {
        // Create a new instance of ResourceManagement with the current values
        ResourceStruct updated = this;

        // Update priorities
        updated.FoodPriority = foodPriority;
        updated.WoodPriority = woodPriority;
        updated.OrePriority = orePriority;
        updated.BonusFoodPriority = bonusFoodPriority;
        updated.BonusWoodPriority = bonusWoodPriority;
        updated.BonusOrePriority = bonusOrePriority;
        updated.LuxuryResourcePriority = luxuryResourcePriority;

        // Return the updated struct
        return updated;
    }

    // Method to adjust the priority of a single resource
    public void AdjustResourcePriority(GameResource resource, float newPriority)
    {
        switch (resource)
        {
            case GameResource.MainFood:
                FoodPriority = newPriority;
                break;
            case GameResource.MainWood:
                WoodPriority = newPriority;
                break;
            case GameResource.MainOre:
                OrePriority = newPriority;
                break;
            case GameResource.BonusFood:
                BonusFoodPriority = newPriority;
                break;
            case GameResource.BonusWood:
                BonusWoodPriority = newPriority;
                break;
            case GameResource.BonusOre:
                BonusOrePriority = newPriority;
                break;
            case GameResource.LuxuryResource:
                LuxuryResourcePriority = newPriority;
                break;
                // Add cases for other resources as necessary
        }
    }

    public ResourceStruct SetAllResourceProductionRates(int foodProduction, int woodProduction, int oreProduction, int bonusFoodProduction, int bonusWoodProduction, int bonusOreProduction, int luxuryResourceProduction)
    {
        // Create a new instance of ResourceManagement with the current values
        ResourceStruct updated = this;

        // Update production rates
        updated.FoodProductionRate = foodProduction;
        updated.WoodProductionRate = woodProduction;
        updated.OreProductionRate = oreProduction;
        updated.BonusFoodProductionRate = bonusFoodProduction;
        updated.BonusWoodProductionRate = bonusWoodProduction;
        updated.BonusOreProductionRate = bonusOreProduction;
        updated.LuxuryResourceProductionRate = luxuryResourceProduction;

        // Return the updated struct
        return updated;
    }

    public void AddResource()
    {
        this.Food += this.FoodProductionRate;
        this.Wood += this.WoodProductionRate;
        this.Ore += this.OreProductionRate;
        this.BonusFood += this.BonusFoodProductionRate;
        this.BonusWood += this.BonusWoodProductionRate;
        this.BonusOre += this.BonusOreProductionRate;
        this.LuxuryResource += this.LuxuryResourceProductionRate;
    }
    public void ConsumeResource()
    {
        Food = Math.Max(0, Food - FoodConsumptionRate);
        Wood = Math.Max(0, Wood - WoodConsumptionRate);
        Ore = Math.Max(0, Ore - OreConsumptionRate);
        BonusFood = Math.Max(0, BonusFood - BonusFoodConsumptionRate);
        BonusWood = Math.Max(0, BonusWood - BonusWoodConsumptionRate);
        BonusOre = Math.Max(0, BonusOre - BonusOreConsumptionRate);
        LuxuryResource = Math.Max(0, LuxuryResource - LuxuryResourceConsumptionRate);
    }
}


public class Classes
{

}
