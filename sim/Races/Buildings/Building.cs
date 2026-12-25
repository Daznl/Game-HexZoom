using RaceProgression.Compat;
using System;
using System.Collections.Generic;
using static MapData;

public class Building
{
    public enum BuildingFunction
    {
        House,     // homes where characters live
        Workplace, // where a trade works (see TownPlanner)
        Civic,     // a settlement's shrines, halls and walls
        Land,      // fields, pasture and camps out on a tile (see LandPlanner); part of the tile, not of the town
    }

    public BuildingFunction Function { get; set; } // Specifies the function of the building
    public LivingGroup OccupantGroup { get; set; }

    // What kind of building this is (buildings.json) and, for a house, how many people it sleeps.
    public BuildingDefinition Definition { get; }
    // The town the building stands in (set when it is added to a town).
    public Town Town { get; set; }
    // Months it has stood with nobody to keep it up (see LifeCycle).
    public int EmptyMonths;
    public int Capacity => Definition?.Capacity ?? 0;

    public Building(BuildingDefinition definition)
    {
        Function = definition == null || definition.IsHouse ? BuildingFunction.House
                 : definition.IsWorkplace ? BuildingFunction.Workplace
                 : definition.IsLand ? BuildingFunction.Land : BuildingFunction.Civic;
        Definition = definition;
    }

    public void SetOccupantGroup(LivingGroup group)
    {
        OccupantGroup = group;
        if (group != null)
        {
            group.IsHoused = true;
            group.CurrentHome = this;
            EmptyMonths = 0;
            if (Town != null) group.Town = Town;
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

public class Construction
{
    public Town town;
    public int totalToConstruct; // labour (builder stamina-days)
    public int progress;
    public Building building;
    public List<Job> jobs;
    // Land only: the tile it is raised on (-1 for a building in the settlement).
    public int TileX = -1, TileY = -1;
    // Land only: it is woodland, cleared as the work goes (its wood to the store).
    public bool Clears;
    // The share of the definition's materials it needs: less than 1 when land let go is brought back (Races: Sites).
    public float CostShare = 1f;
    public int CostOf(string material) => (int)Math.Ceiling(building.Definition.Cost.GetValueOrDefault(material) * (double)CostShare - 0.0001);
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
