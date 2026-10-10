using System;
using System.Linq;
using RaceProgression.Compat;
using Xunit;
using static MapData;

// Each settlement its own store, land and work (see docs/SETTLEMENT_STORES_PLAN.md).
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
        race.resourceManager.resourceStruct.Wood = 123;
        Assert.Equal(123, capital.Store.Wood);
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
}
