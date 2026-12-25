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
        race.travel.Day();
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
            var builders = site.jobs.Select(j => j.AssignedCharacter).ToList();

            race.travel.Day();
            Founding.Day(race, site);
            Assert.Equal(0, site.progress);
            // Builders are on the road, each from their own settlement, carrying food to live on.
            Assert.True(site.BuildersOnTheWay > 0);
            foreach (Character b in builders)
            {
                Whereabouts w = race.travel.Away[b];
                Assert.True(w.OnTheWay);
                Assert.Same(site, w.Site);
                Town from = Settlements.HomeOf(b, race);
                Assert.Equal(clock.totalDays + (int)Math.Ceiling(Founding.RouteDays(race, from.Location.x, from.Location.y, site.location.x, site.location.y)), w.ArriveDay);
                Assert.True(w.Food > 0);
            }
            // Porters set out with wood from the nearest settlement that can send them.
            SupplyRun run = Assert.Single(race.buildingManager.SupplyRuns);
            Town source = run.From;
            Assert.True(run.Wood > 0);
            Assert.True(source != home || home.Store.Wood < 1000);
            Assert.All(run.Porters, p => Assert.Contains(p, race.aliveCharacters.OnExpedition));
            int days = (int)Math.Ceiling(Founding.RouteDays(race, source.Location.x, source.Location.y, site.location.x, site.location.y));
            Assert.Equal(clock.totalDays + days, run.ArriveDay);

            // Nothing is built before both the builders and the first load are there.
            int firstBuilder = builders.Min(b => race.travel.Away[b].ArriveDay);
            int start = clock.totalDays;
            while (site.progress == 0 && clock.totalDays < start + 1000) NextDay(clock, race, site);
            Assert.True(clock.totalDays >= Math.Max(firstBuilder, run.ArriveDay), $"building began on day {clock.totalDays - start}, before the builders ({firstBuilder - start}) or the wood ({run.ArriveDay - start}) got there");
            Assert.All(builders.Where(b => race.travel.IsAtSite(b, site)), b => Assert.Equal($"At the site of {site.town.Name}", race.travel.Describe(b)));

            // It is finished with exactly its wood used, over several trips; the builders lived on
            // the site's food.
            while (site.progress < site.totalToConstruct && clock.totalDays < start + 3000) NextDay(clock, race, site);
            Assert.True(site.progress >= site.totalToConstruct);
            Assert.Equal(Founding.Wood, site.Paid[BuildingMaterial.Wood]);
            Assert.True(site.Eaten > 0);
            Assert.True(site.RunsSent > 1);

            // What is left at the site becomes the new settlement's store; the builders walk home,
            // and so do the porters.
            int leftFood = site.Stock.Food;
            race.buildingManager.CompleteTownConstruction(race, site);
            Assert.Equal(leftFood, site.town.Store.Food);
            race.travel.Day();
            Assert.All(builders.Where(b => b.Data.deathCause == DeathCause.None), b => Assert.True(race.travel.Away[b].OnTheWay && race.travel.Away[b].Home));
            for (int i = 0; i < 400 && (race.buildingManager.SupplyRuns.Count > 0 || builders.Any(race.travel.IsAway)); i++)
            {
                clock.totalDays++;
                race.travel.Day();
                Founding.UpdateRuns(race);
            }
            Assert.Empty(race.buildingManager.SupplyRuns);
            Assert.DoesNotContain(builders, race.travel.IsAway);
            Assert.DoesNotContain(run.Porters, p => race.aliveCharacters.OnExpedition.Contains(p));
            Assert.DoesNotContain(builders, b => race.aliveCharacters.OnExpedition.Contains(b));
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


    // Decision 280: ground chosen for a settlement is the founders' from that day.
    [Fact]
    public void No_other_race_works_or_settles_the_ground_a_race_is_founding_on()
    {
        var previous = Debug.Sink;
        try
        {
            var (clock, race) = Race();
            RaceManager other = race.AllRaces.First(r => r != race && r.jobManager?.Jobs != null);
            Block at = Site(race, 8, forest: true);
            int x = at.Coordinate.x, y = at.Coordinate.y;
            Assert.False(JobManager.ClaimedByOther(other, x, y));
            TownConstruction site = Start(race, at);
            Assert.True(JobManager.ClaimedByOther(other, x, y));
            Assert.False(JobManager.ClaimedByOther(race, x, y));

            // A people that wakes on the very ground has it: the builders turn back and nothing is founded there.
            other.jobManager.CreateJobsAround(other, x, y, other.buildingManager.StartingTown);
            site.progress = site.totalToConstruct;
            race.buildingManager.ProgressFoundings(race);
            Assert.True(site.Abandoned);
            Assert.DoesNotContain(site.town, race.buildingManager.AllTowns);
            Assert.Empty(race.buildingManager.Foundings);
            Assert.False(race.explorationManager.constructingNewTown);
        }
        finally { Debug.Sink = previous; }
    }
}
