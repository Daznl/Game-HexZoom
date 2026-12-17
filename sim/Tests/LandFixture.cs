using System;
using System.Collections.Generic;
using System.Linq;
using RaceProgression.Compat;
using static MapData;

// One race with its first settlement on the bundled map, for the tests of the land packages (docs/REAL_WORLD_PLAN.md, L1-L7).
// The tests set up exactly the state they ask about and call the monthly rules themselves.
public class LandFixture
{
    public readonly GameManager Game;
    public readonly RaceSystem System;
    public readonly TimeCounter Clock;
    public readonly RaceDataHolder Holder;
    public readonly RaceManager Race;
    public readonly Town Town;

    public LandFixture(int seed = 1)
    {
        Debug.Sink = (level, message) => { };
        Rng.InitState(seed);
        Game = TestWorld.LoadedGameManager();
        Clock = new TimeCounter();
        System = new RaceSystem(Game, Clock);
        System.CreateRaces.CreateRacesStart();
        Holder = System.RaceDataHolder;
        // The race with the most fields round its first settlement.
        Race = Holder.raceManagersList.Where(r => r.jobManager?.Jobs != null)
                     .OrderByDescending(r => r.jobManager.Jobs.Count(j => j.SiteTag == "food")).First();
        if (!Race.hasSpawnedInitialCharacters) Race.characterFunctions.SpawnInitialCharacters(Race, Race.timeCounter);
        Town = Race.buildingManager.StartingTown;
    }

    // Puts the calendar in a month of a year (0 = first of spring).
    public void At(int year, int month)
    {
        Clock.totalDays = year * Clock.daysInYear + month * Clock.daysInMonth;
        Clock.currentYear = year;
        Clock.currentMonth = month;
        Race.timeCounter.totalDays = Clock.totalDays;
        Race.timeCounter.currentYear = year;
        Race.timeCounter.currentMonth = month;
    }

    public void Learn(params string[] ids)
    {
        foreach (string id in ids) Race.technology.Learn(id, 0);
    }

    // A worked tile with fields, the nearest first.
    public IEnumerable<TileStock> FieldTiles =>
        Race.jobManager.Jobs.Where(j => j.SiteTag == "food" && j.Stock != null).Select(j => j.Stock).Distinct()
            .OrderBy(s => Race.Grid.Steps(Town.Location.x, Town.Location.y, s.X, s.Y)).ThenBy(s => s.X).ThenBy(s => s.Y);

    public TileStock FieldTile => FieldTiles.First();

    public Block BlockOf(TileStock stock) => Game.globalMap[new GenericCoordinate(stock.X, stock.Y)];

    // Nothing built anywhere, the founders' plots too.
    public void Clear()
    {
        foreach (TileStock stock in Game.Land.Tiles.Values)
        {
            foreach (Site site in stock.AllSites)
            {
                Sites.Remove(site);
                site.Resting = site.RestFrom = site.CropDays = site.CropYears = 0;
                site.Wear = site.RestOwed = 0;
                site.Fallow = false;
            }
            stock.Pasture.Herd.Animals = 0;
        }
    }

    // Puts someone on the job for the slot (nobody else is moved).
    public Job Staff(Site site, int slot)
    {
        Job job = Race.jobManager.Jobs.First(j => j.Site == site && j.SiteSlot == slot);
        job.AssignedCharacter = Race.aliveCharacters.Characters[slot % Race.aliveCharacters.Characters.Count];
        return job;
    }

    public void Unstaff()
    {
        foreach (Job job in Race.jobManager.Jobs) job.AssignedCharacter = null;
    }

    // A comfortable store, a year of surplus behind it and materials to hand.
    public void Comfortable()
    {
        Town.Store.Food = (int)Town.FoodState.StorageCapacity;
        Town.Store.Wood = 100_000;
        Town.Store.Ore = 100_000;
        Town.Store.LuxuryResource = 100_000;
        Months(Town, i => (200, 100));
    }

    // The last year's food, month by month: what was brought in against what was needed.
    public static void Months(Town town, Func<int, (long produced, long needed)> month)
    {
        var months = (Queue<(long, long)>)typeof(TownFood).GetField("Months", global::System.Reflection.BindingFlags.Instance | global::System.Reflection.BindingFlags.NonPublic)
                                                          .GetValue(town.FoodState);
        months.Clear();
        for (int i = 0; i < 12; i++) months.Enqueue(month(i));
    }

    public void Harvest(float factor) =>
        typeof(ResourceManager).GetProperty("HarvestFactor").GetSetMethod(true).Invoke(Race.resourceManager, new object[] { factor });

    public IEnumerable<Construction> LandUnderWay => Town.constructionsInProgress.Where(c => c.building.Definition.IsLand);

    public void SitesMonth(int months = 1)
    {
        for (int i = 0; i < months; i++) Sites.Month(Game, Holder, Clock);
    }
}
