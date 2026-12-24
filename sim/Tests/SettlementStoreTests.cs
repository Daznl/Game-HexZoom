using System;
using System.Collections.Generic;
using System.Linq;
using RaceProgression.Compat;
using Xunit;
using static MapData;

// Each settlement its own store, land and work (see docs/SETTLEMENT_STORES.md).
public class SettlementStoreTests
{
    private static RaceManager FarmingRace()
    {
        Rng.InitState(1);
        var gameManager = TestWorld.LoadedGameManager();
        var races = new RaceSystem(gameManager, new TimeCounter());
        races.CreateRaces.CreateRacesStart();
        return races.RaceDataHolder.raceManagersList.Where(r => r.jobManager?.Jobs != null)
                    .OrderByDescending(r => r.jobManager.Jobs.Count(j => j.ResourceType == GameResource.MainFood)).First();
    }

    private static T Quietly<T>(Func<T> run)
    {
        var previous = Debug.Sink;
        Debug.Sink = (level, message) => { };
        try { return run(); }
        finally { Debug.Sink = previous; }
    }

    private static (int x, int y) At(Job job)
    {
        var at = job.JobName.Substring(job.JobName.LastIndexOf("(") + 1).TrimEnd(')').Split(',').Select(s => int.Parse(s.Trim())).ToArray();
        return (at[0], at[1]);
    }

    private static bool IsGathering(Job job) => job.JobName.StartsWith("Gathering");

    [Fact]
    public void The_first_settlement_holds_the_store()
    {
        var race = Quietly(FarmingRace);
        Town capital = race.buildingManager.StartingTown;
        Assert.True(capital.Store.Food > 0);
        capital.Store.Wood = 123;
        Assert.Equal(123, race.resourceManager.Totals.Wood);
    }

    [Fact]
    public void Land_belongs_to_the_nearest_settlement_and_moves_to_a_closer_one()
    {
        var race = Quietly(FarmingRace);
        var jobs = race.jobManager;
        var spawn = race.spawnPoint;
        Town capital = race.buildingManager.StartingTown;
        Assert.All(jobs.Jobs.Where(IsGathering), j => Assert.Same(capital, j.Town));

        // Fields three tiles out on either side; a new settlement two tiles towards one of them.
        Job Field(int dx) => jobs.Jobs.Where(j => j.ResourceType == GameResource.MainFood && !j.JobName.Contains("worker"))
                                      .FirstOrDefault(j => At(j) == (spawn.x + dx, spawn.y));
        int side = Field(3) != null && Field(-3) != null ? 1 : throw new InvalidOperationException("no fields either side");
        var outpost = new Town("Outpost", new Vector2Int(spawn.x + 2 * side, spawn.y));
        Quietly(() => { jobs.CreateJobsAround(race, outpost.Location.x, outpost.Location.y, outpost); return 0; });

        Assert.Same(outpost, Field(3 * side).Town);
        Assert.Same(outpost, jobs.TownOfTile(spawn.x + 3 * side, spawn.y));
        // Every job on the tile moves with it.
        var (fx, fy) = At(Field(3 * side));
        Assert.All(jobs.Jobs.Where(j => IsGathering(j) && At(j) == (fx, fy)), j => Assert.Same(outpost, j.Town));
        // Equally far from both (one tile out from the spawn, one back from the outpost): the older keeps it.
        Assert.Same(capital, jobs.TownOfTile(spawn.x + side, spawn.y));
        Assert.Same(capital, Field(-3 * side).Town);
    }

    // Seed 8 after 60 years, and then until some race has people in a second settlement (at most 60 more): the races with more than one settlement (run once for the tests below).
    // The tests need single people at home, which not every seed gives.
    private static readonly Lazy<List<RaceManager>> Grown = new Lazy<List<RaceManager>>(() => Quietly(() =>
    {
        Rng.InitState(8);
        var gameManager = TestWorld.LoadedGameManager();
        var clock = new TimeCounter();
        var races = new RaceSystem(gameManager, clock);
        races.CreateRaces.CreateRacesStart();
        clock.Update(true, 1.0 / 60);
        bool Spread() => races.RaceDataHolder.raceManagersList.Any(r => r.hasSpawnedInitialCharacters
            && r.buildingManager.AllTowns.Count(t => Settlements.People(t, r) >= 5) > 1);
        while (clock.totalDays < 60 * clock.daysInYear) clock.Update(false, 1.0 / 60);
        for (int year = 0; year < 60 && !Spread(); year++)
            for (int until = clock.totalDays + clock.daysInYear; clock.totalDays < until;) clock.Update(false, 1.0 / 60);
        return races.RaceDataHolder.raceManagersList.Where(r => r.hasSpawnedInitialCharacters && r.buildingManager.AllTowns.Count > 1).ToList();
    }));

    // The race whose second-largest settlement has the most people, with nobody but its expeditions away from home.
    private static (RaceManager race, Town big, Town small) TwoSettlements()
    {
        var races = Grown.Value;
        Assert.NotEmpty(races);
        RaceManager race = races.OrderByDescending(r => r.buildingManager.AllTowns.Select(t => Settlements.People(t, r)).OrderByDescending(p => p).ElementAt(1)).First();
        // Whoever happens to be visiting or on the road would be counted along with those the test sends.
        foreach (Character c in race.travel.Away.Keys.ToList()) race.aliveCharacters.OnExpedition.Remove(c);
        race.travel.Away.Clear();
        var towns = race.buildingManager.AllTowns.OrderByDescending(t => Settlements.People(t, race)).ToList();
        return (race, towns[0], towns[1]);
    }

    [Trait("Category", "Simulation")]
    [Fact]
    public void People_work_only_for_their_own_settlement_and_each_is_counted_once()
    {
        foreach (RaceManager race in Grown.Value)
        {
            foreach (Job job in race.jobManager.activeJobs)
            {
                if (job.Town == null || job.ResourceType == GameResource.Explorer) continue;
                Assert.Same(job.Town, Settlements.HomeOf(job.AssignedCharacter, race));
            }
            Assert.Equal(race.aliveCharacters.Characters.Count, Settlements.Census(race).Values.Sum());
        }
    }

    [Trait("Category", "Simulation")]
    [Fact]
    public void Workers_on_the_land_are_on_their_tile_and_everyone_else_at_home_is_in_their_settlement()
    {
        int onLand = 0;
        foreach (RaceManager race in Grown.Value)
        {
            foreach (Character c in race.aliveCharacters.Characters.Where(c => !race.aliveCharacters.OnExpedition.Contains(c)))
            {
                Town home = Settlements.HomeOf(c, race);
                Job job = c.Data.job;
                if (job != null && job.OnTile && (job.TileX, job.TileY) != (home.Location.x, home.Location.y))
                {
                    onLand++;
                    Assert.Equal((job.TileX, job.TileY), race.travel.Position(c));
                    Assert.Equal(At(job), (job.TileX, job.TileY));
                    Assert.EndsWith($"from {home.Name}", race.travel.Describe(c));
                }
                else
                {
                    Assert.Equal((home.Location.x, home.Location.y), race.travel.Position(c));
                    Assert.Equal($"In {home.Name}", race.travel.Describe(c));
                }
            }
        }
        Assert.True(onLand > 0);
    }

    [Trait("Category", "Simulation")]
    [Fact]
    public void Partners_are_found_only_among_people_where_they_are()
    {
        int found = 0;
        foreach (RaceManager race in Grown.Value)
        {
            foreach (Character c in race.aliveCharacters.Adults.Where(c => !c.LinkManager.IsLinked))
            {
                Character partner = race.characterFunctions.FindAcceptableCharacter(race, c);
                if (partner == null) continue;
                found++;
                Town here = race.travel.SettlementOf(c);
                if (here == null) { Assert.Equal(race.travel.MeetingSpot(c), race.travel.MeetingSpot(partner)); continue; }
                Town there = race.travel.SettlementOf(partner);
                Assert.Contains(there, race.travel.MeetingPlaces(here));
                Assert.True(there == here || Founding.RouteDays(race, here.Location.x, here.Location.y, there.Location.x, there.Location.y) <= Travel.MeetDays);
            }
        }
        Assert.True(found > 0);
    }

    [Trait("Category", "Simulation")]
    [Fact]
    public void Two_people_on_the_same_tile_of_the_road_can_become_partners()
    {
        // A race with a single woman and a few single men at home.
        List<Character> Singles(RaceManager r) => r.aliveCharacters.Adults.Where(c => !c.LinkManager.IsLinked && !r.aliveCharacters.OnExpedition.Contains(c)).ToList();
        RaceManager race = Grown.Value.First(r => Singles(r).Count(c => c.Data.gender == Gender.Female) >= 1 && Singles(r).Count(c => c.Data.gender == Gender.Male) >= 3);
        var singles = Singles(race);
        Character a = singles.First(c => c.Data.gender == Gender.Female);
        Character b = singles.First(c => c.Data.gender == Gender.Male && !a.FamilyRelations.Siblings.Contains(c)
                                         && !a.FamilyRelations.Parents.Contains(c) && !a.FamilyRelations.Children.Contains(c)
                                         && !a.FamilyRelations.StepSiblings.Contains(c));
        Character c2 = singles.First(c => c.Data.gender == Gender.Male && c != b);
        int today = race.timeCounter.totalDays;
        Whereabouts Road(int fromX) => new Whereabouts { OnTheWay = true, Home = true, Why = "test", FromX = fromX, FromY = 0, ToX = 10, ToY = 0, DepartDay = today, ArriveDay = today + 10 };
        try
        {
            // Both set out from the same place on the same day: they walk together.
            race.travel.Away[a] = Road(0);
            race.travel.Away[b] = Road(0);
            race.aliveCharacters.OnExpedition.Add(a);
            race.aliveCharacters.OnExpedition.Add(b);
            Assert.Same(b, race.characterFunctions.FindAcceptableCharacter(race, a));
            // A man on the same road but a day behind is somewhere else.
            race.travel.Away[b] = Road(-1);
            Assert.Null(race.characterFunctions.FindAcceptableCharacter(race, a));
            // Nobody at home meets someone on the road.
            Assert.NotSame(a, race.characterFunctions.FindAcceptableCharacter(race, c2));
        }
        finally
        {
            race.travel.Away.Remove(a);
            race.travel.Away.Remove(b);
            race.aliveCharacters.OnExpedition.Remove(a);
            race.aliveCharacters.OnExpedition.Remove(b);
        }
    }

    [Trait("Category", "Simulation")]
    [Fact]
    public void A_settlement_with_an_empty_store_goes_hungry_while_its_sister_eats()
    {
        var (race, big, small) = TwoSettlements();
        Assert.True(Settlements.People(small, race) > 0);
        small.Store.Food = 0;
        big.Store.Food = 1_000_000;
        // Even its own fields can't feed everyone in winter; what they bring in today is all it has.
        small.FoodState.CrowdingFoodFactor = 0f;
        race.resourceManager.Day(race);
        Assert.True(small.FoodState.UnfedFraction > 0.9f, $"unfed {small.FoodState.UnfedFraction}");
        Assert.Equal(0f, big.FoodState.UnfedFraction);
        Assert.True(big.Store.Food > 900_000);
    }

    [Trait("Category", "Simulation")]
    [Fact]
    public void Movers_walk_to_their_new_home_with_their_share_of_food_at_most_a_year_each()
    {
        var (race, big, small) = TwoSettlements();
        var movers = race.aliveCharacters.Characters
            .Where(c => Settlements.HomeOf(c, race) == small && !race.aliveCharacters.OnExpedition.Contains(c)).Take(5).ToList();
        foreach (Character c in movers) c.FedBy = big; // they lived in the big one last month
        int eat = race.raceProperties.FoodConsumption;
        int year = eat * race.timeCounter.daysInYear;
        int days = (int)Math.Ceiling(Founding.RouteDays(race, big.Location.x, big.Location.y, small.Location.x, small.Location.y));

        big.Store.Food = 10_000_000;
        int smallBefore = small.Store.Food;
        race.travel.Moved();
        // They set out from the old settlement with a year's food each and the road's; nothing has
        // reached the new one yet, and they are on the road.
        Assert.Equal(10_000_000 - movers.Count * (year + days * eat), big.Store.Food);
        Assert.Equal(smallBefore, small.Store.Food);
        foreach (Character c in movers)
        {
            Assert.True(race.travel.Away[c].OnTheWay);
            Assert.Contains(c, race.aliveCharacters.OnExpedition);
            Assert.StartsWith("On the way home (moving house)", race.travel.Describe(c));
        }
        // Away, they don't eat from either store.
        var eaters = race.travel.Eaters(Settlements.Census(race));
        Assert.Equal(Settlements.Census(race)[small] - race.aliveCharacters.OnExpedition.Count(c => Settlements.HomeOf(c, race) == small), eaters[small]);

        // They arrive after the journey and unload.
        int start = race.timeCounter.totalDays;
        while (movers.Any(race.travel.IsAway) && race.timeCounter.totalDays < start + days + 1)
        {
            race.timeCounter.totalDays++;
            race.travel.Day();
        }
        Assert.Equal(start + days, race.timeCounter.totalDays);
        Assert.True(small.Store.Food >= smallBefore + movers.Count * year);
        Assert.All(movers, c => Assert.Same(small, c.FedBy));
    }

    [Trait("Category", "Simulation")]
    [Fact]
    public void A_builder_from_another_settlement_walks_there_works_eats_there_and_walks_home()
    {
        var (race, big, small) = TwoSettlements();
        int days = (int)Math.Ceiling(Founding.RouteDays(race, big.Location.x, big.Location.y, small.Location.x, small.Location.y));
        Assert.True(days > 0);
        Construction site = race.buildingManager.StartHouse(small, BuildingCatalogue.Standard.Get("landing"));
        var job = new Job("Build Landing", GameResource.Builder, 0, 40, null);
        site.jobs.Add(job);
        race.jobManager.AddJob(job);
        Character builder = race.aliveCharacters.Characters.First(c => Settlements.HomeOf(c, race) == big && c.Data.job != null
                                                                       && c.Data.job.ResourceType != GameResource.Explorer && !race.travel.IsAway(c));
        race.jobManager.UnassignJob(race, builder, builder.Data.job);
        race.jobManager.AssignJob(race, builder, job);

        race.travel.Day();
        Assert.True(race.travel.Away[builder].OnTheWay);
        Assert.False(race.travel.IsAt(builder, small));
        race.buildingManager.ProgressBuilding(race, small);
        Assert.Equal(0, site.progress);

        int start = race.timeCounter.totalDays;
        while (!race.travel.IsAt(builder, small) && race.timeCounter.totalDays < start + days + 1)
        {
            race.timeCounter.totalDays++;
            race.travel.Day();
        }
        Assert.Equal(start + days, race.timeCounter.totalDays);
        // There, they build, and eat from that settlement's store, not their own.
        race.buildingManager.ProgressBuilding(race, small);
        Assert.True(site.progress > 0);
        var census = Settlements.Census(race);
        var eaters = race.travel.Eaters(census);
        Assert.Equal(census[small] + race.travel.Away.Count(kv => !kv.Value.OnTheWay && kv.Value.Town == small)
                     - race.aliveCharacters.OnExpedition.Count(c => Settlements.HomeOf(c, race) == small), eaters[small]);

        // The work done (job gone), they walk home.
        site.jobs.Remove(job);
        race.jobManager.RemoveJob(race, job);
        race.travel.Day();
        Assert.True(race.travel.Away[builder].Home);
        // The way back can cross other ground than the way there (the route steps differ).
        int back = (int)Math.Ceiling(Founding.RouteDays(race, small.Location.x, small.Location.y, big.Location.x, big.Location.y));
        for (int i = 0; i <= back && race.travel.IsAway(builder); i++)
        {
            race.timeCounter.totalDays++;
            race.travel.Day();
        }
        Assert.False(race.travel.IsAway(builder));
        Assert.True(race.travel.IsAt(builder, big));
    }
}
