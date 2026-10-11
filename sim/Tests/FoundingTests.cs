using System;
using System.Collections.Generic;
using System.Linq;
using RaceProgression.Compat;
using Xunit;
using static MapData;

// A new settlement is built on its site like a building: builders travel there, porters carry its
// wood and food (see docs/FOUNDING.md).
public class FoundingTests
{
    private static (TimeCounter clock, RaceManager race) Race()
    {
        Rng.InitState(1);
        Debug.Sink = (level, message) => { };
        var gameManager = TestWorld.LoadedGameManager();
        var clock = new TimeCounter();
        var races = new RaceSystem(gameManager, clock);
        races.CreateRaces.CreateRacesStart();
        RaceManager race = races.RaceDataHolder.raceManagersList.First(r => r.jobManager?.Jobs != null);
        clock.Update(true, 1.0 / 60);
        while (race.aliveCharacters.Workers.Count < 25) clock.Update(false, 1.0 / 60);
        return (clock, race);
    }

    private static bool ForestNear(RaceManager race, int x, int y)
    {
        for (int dx = -Founding.FellRadius; dx <= Founding.FellRadius; dx++)
            for (int dy = -Founding.FellRadius; dy <= Founding.FellRadius; dy++)
                if (race.gameManager.globalMap.TryGetValue(new GenericCoordinate(x + dx, y + dy), out Block b) && (b.hasWood || b.hasBonusWood)) return true;
        return false;
    }

    // A land tile this far from home, reached over land, with or without forest round it.
    private static Block Site(RaceManager race, int distance, bool forest)
    {
        Town home = race.buildingManager.StartingTown;
        return race.gameManager.globalMap.Values.First(b =>
            !ExpeditionManager.IsWater(b) && b.blockType != Blocktype.Peak
            && Math.Abs(b.Coordinate.x - home.Location.x) + Math.Abs(b.Coordinate.y - home.Location.y) == distance
            && !Founding.CrossesWater(race, home.Location.x, home.Location.y, b.Coordinate.x, b.Coordinate.y)
            && ForestNear(race, b.Coordinate.x, b.Coordinate.y) == forest);
    }

    private static TownConstruction Start(RaceManager race, Block at)
    {
        race.buildingManager.ConstructNewTown(new CoordinateWithAmount(at.Coordinate.x, at.Coordinate.y), race);
        TownConstruction site = race.buildingManager.StartingTown.townConstructionInProgress.Single();
        foreach (Job job in site.jobs)
        {
            Character worker = race.jobManager.TakeWorkerFrom(race, j => !JobManager.IsFood(j.ResourceType) && j.ResourceType != GameResource.Builder && j.ResourceType != GameResource.Explorer)
                               ?? race.jobManager.TakeWorkerFrom(race, j => JobManager.IsFood(j.ResourceType));
            race.jobManager.AssignJob(race, worker, job);
        }
        return site;
    }

    private static void NextDay(TimeCounter clock, RaceManager race, TownConstruction site)
    {
        clock.totalDays++;
        Founding.UpdateRuns(race);
        Founding.Day(race, site);
    }

    [Fact]
    public void Builders_build_only_once_they_and_the_porters_loads_have_got_there()
    {
        var previous = Debug.Sink;
        try
        {
            var (clock, race) = Race();
            Town home = race.buildingManager.StartingTown;
            home.Store.Wood = 1000;
            home.Store.Food = 10000;
            TownConstruction site = Start(race, Site(race, 15, forest: false));

            Founding.Day(race, site);
            Assert.Equal(0, site.progress);
            // Builders are on their way; porters set out with wood and food from home.
            Assert.True(site.BuildersOnTheWay > 0);
            SupplyRun run = Assert.Single(race.buildingManager.SupplyRuns);
            Assert.Equal(home, run.From);
            Assert.True(run.Wood > 0);
            Assert.True(home.Store.Wood < 1000);
            Assert.All(run.Porters, p => Assert.Contains(p, race.aliveCharacters.OnExpedition));
            int days = (int)Math.Ceiling(Founding.RouteDays(race, home.Location.x, home.Location.y, site.location.x, site.location.y));
            Assert.Equal(clock.totalDays + days, run.ArriveDay);

            // Nothing is built before both the builders and the first load are there.
            int builders = site.Arrivals.Values.Min();
            int start = clock.totalDays;
            while (site.progress == 0 && clock.totalDays < start + 1000) NextDay(clock, race, site);
            Assert.True(clock.totalDays >= Math.Max(builders, run.ArriveDay), $"building began on day {clock.totalDays - start}, before the builders ({builders - start}) or the wood ({run.ArriveDay - start}) got there");

            // It is finished with exactly its cost used, over several trips.
            while (site.progress < site.totalToConstruct && clock.totalDays < start + 3000) NextDay(clock, race, site);
            Assert.True(site.progress >= site.totalToConstruct);
            Assert.Equal(Founding.Wood, site.Paid[BuildingMaterial.Wood]);
            Assert.Equal(Founding.Food, site.Paid[TradeMaterial.Food]);
            Assert.True(site.RunsSent > 1);

            // What is left at the site becomes the new settlement's store; porters come home.
            int leftFood = site.Stock.Food;
            race.buildingManager.CompleteTownConstruction(race, site);
            Assert.Equal(leftFood, site.town.Store.Food);
            for (int i = 0; i < 2 * days + 2; i++) { clock.totalDays++; Founding.UpdateRuns(race); }
            Assert.Empty(race.buildingManager.SupplyRuns);
            Assert.DoesNotContain(run.Porters, p => race.aliveCharacters.OnExpedition.Contains(p));
        }
        finally { Debug.Sink = previous; }
    }

    [Fact]
    public void With_no_wood_to_send_builders_fell_trees_round_the_site()
    {
        var previous = Debug.Sink;
        try
        {
            var (clock, race) = Race();
            foreach (Town t in race.buildingManager.AllTowns) { t.Store.Wood = 0; t.Store.BonusWood = 0; t.Store.Food = 10000; }
            TownConstruction site = Start(race, Site(race, 8, forest: true));
            int start = clock.totalDays;
            while (site.progress < site.totalToConstruct && clock.totalDays < start + 3000) NextDay(clock, race, site);
            Assert.True(site.progress >= site.totalToConstruct);
            Assert.Equal(0, site.Delivered.GetValueOrDefault(BuildingMaterial.Wood));
        }
        finally { Debug.Sink = previous; }
    }

    [Fact]
    public void Porters_carry_more_with_pack_animals_carts_and_boats()
    {
        var previous = Debug.Sink;
        try
        {
            var (_, race) = Race();
            Assert.Equal(Founding.CarryLoad, Founding.Load(race, byBoat: false));
            Assert.Equal(Founding.BoatLoad, Founding.Load(race, byBoat: true));
            race.technology.Learn("husbandry", 0);
            race.technology.Learn("the_wheel", 0);
            Assert.Equal(4 * Founding.CarryLoad, Founding.Load(race, byBoat: false));
        }
        finally { Debug.Sink = previous; }
    }

    [Fact]
    public void A_site_nobody_can_work_for_years_is_given_up()
    {
        var previous = Debug.Sink;
        try
        {
            var (clock, race) = Race();
            TownConstruction site = Start(race, Site(race, 8, forest: true));
            site.StartDay = clock.totalDays;
            Assert.False(Founding.GivenUp(race, site));
            clock.totalDays += Founding.AbandonDays + 1;
            Assert.True(Founding.GivenUp(race, site));
            race.buildingManager.AbandonTownConstruction(race, site);
            Assert.Empty(race.buildingManager.StartingTown.townConstructionInProgress);
            Assert.False(race.explorationManager.constructingNewTown);
        }
        finally { Debug.Sink = previous; }
    }
}
