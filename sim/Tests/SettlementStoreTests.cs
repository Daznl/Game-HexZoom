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
        var outpost = new Town("Outpost", new Vector2Int(spawn.x + 2 * side, spawn.y), 1);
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

    // Seed 1 after 60 years: the races with more than one settlement (run once for the tests below).
    private static readonly Lazy<List<RaceManager>> Grown = new Lazy<List<RaceManager>>(() => Quietly(() =>
    {
        Rng.InitState(1);
        var gameManager = TestWorld.LoadedGameManager();
        var clock = new TimeCounter();
        var races = new RaceSystem(gameManager, clock);
        races.CreateRaces.CreateRacesStart();
        clock.Update(true, 1.0 / 60);
        while (clock.totalDays < 60 * clock.daysInYear) clock.Update(false, 1.0 / 60);
        return races.RaceDataHolder.raceManagersList.Where(r => r.hasSpawnedInitialCharacters && r.buildingManager.AllTowns.Count > 1).ToList();
    }));

    // The race whose second-largest settlement has the most people.
    private static (RaceManager race, Town big, Town small) TwoSettlements()
    {
        var races = Grown.Value;
        Assert.NotEmpty(races);
        RaceManager race = races.OrderByDescending(r => r.buildingManager.AllTowns.Select(t => Settlements.People(t, r)).OrderByDescending(p => p).ElementAt(1)).First();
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
    public void Movers_take_their_share_of_food_at_most_a_year_each()
    {
        var (race, big, small) = TwoSettlements();
        Settlements.CarryFood(race); // everyone's last settlement is where they live now
        var movers = race.aliveCharacters.Characters.Where(c => Settlements.HomeOf(c, race) == small).Take(5).ToList();
        foreach (Character c in movers) c.FedBy = big; // they lived in the big one last month
        int year = race.raceProperties.FoodConsumption * race.timeCounter.daysInYear;

        big.Store.Food = 10_000_000;
        int before = small.Store.Food;
        Settlements.CarryFood(race);
        Assert.Equal(before + movers.Count * year, small.Store.Food);

        // From a nearly empty store, only their share.
        foreach (Character c in movers) c.FedBy = big;
        big.Store.Food = 1000;
        before = small.Store.Food;
        int bigPeople = Settlements.People(big, race);
        Settlements.CarryFood(race);
        Assert.Equal(before + 1000L * movers.Count / (bigPeople + movers.Count), small.Store.Food);
    }
}
