using System.Collections.Generic;
using System.Linq;
using RaceProgression.Compat;
using static MapData;

// Extras on LandFixture for the town packages (docs/REAL_WORLD_PLAN.md, S1-S5): more settlements, households and buildings.
public static class TownFixture
{
    public static Building Build(Town town, string id)
    {
        var building = new Building(BuildingCatalogue.Standard.Get(id));
        town.AddWork(building);
        return building;
    }

    // Another settlement of the race, on dry land the given number of steps or more from the first.
    public static Town Another(LandFixture f, string name, int steps = 4)
    {
        var taken = f.Race.buildingManager.AllTowns.Select(t => (t.Location.x, t.Location.y)).ToHashSet();
        var at = f.Game.globalMap.Keys.Select(k => (k.x, k.y))
            .Where(t => !ExpeditionManager.IsWater(f.Game.BlockAt(t.x, t.y)) && !taken.Contains(t))
            .Where(t => f.Game.Grid.Steps(f.Town.Location.x, f.Town.Location.y, t.x, t.y) >= steps)
            .OrderBy(t => f.Game.Grid.Steps(f.Town.Location.x, f.Town.Location.y, t.x, t.y)).ThenBy(t => t.x).ThenBy(t => t.y).First();
        var town = new Town(name, new Vector2Int(at.x, at.y));
        f.Race.buildingManager.Expansion.Add(town);
        return town;
    }

    // Replaces the race's households: each entry is so many households of one person, homeless in that settlement.
    public static void Households(LandFixture f, params (Town town, int count)[] places)
    {
        var groups = f.Race.livingTogetherManager.LivingGroups;
        groups.Clear();
        var people = f.Race.aliveCharacters.Characters;
        int next = 0;
        foreach (var (town, count) in places)
            for (int i = 0; i < count; i++)
                groups.Add(new LivingGroup(new List<Character> { people[next++ % people.Count] }, false) { Town = town });
    }

    public static int In(LandFixture f, Town town) =>
        f.Race.livingTogetherManager.LivingGroups.Where(g => g.Town == town).Sum(g => g.Members.Count);

    // A settlement measured and well supplied: room for the people given.
    public static void Supplied(Town town, float food = 1000, float water = 1000, float fuel = 1000)
    {
        town.FoodSupport = food;
        town.WaterSupport = water;
        town.FuelSupport = fuel;
    }

    public static IEnumerable<string> Story(LandFixture f, string tag) =>
        f.Race.explorationManager.Events.Where(e => e.Tag == tag).Select(e => e.Text);
}
