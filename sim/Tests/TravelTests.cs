using System;
using System.Linq;
using RaceProgression.Compat;
using Xunit;
using static MapData;

// Walking to work: the walk out and the loaded walk home are paid from a worker's stamina before
// gathering, and travel technologies make both cheaper (see docs/TRAVEL.md).
public class TravelTests
{
    private static RaceManager FarmingRace()
    {
        Rng.InitState(1);
        var gameManager = TestWorld.LoadedGameManager();
        var races = new RaceSystem(gameManager, new TimeCounter());
        races.CreateRaces.CreateRacesStart();
        // The race with the most farmland (some start on the shore and only fish).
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

    private static int Steps((int x, int y) a, GenericCoordinate b) => Math.Abs(a.x - b.x) + Math.Abs(a.y - b.y);

    [Fact]
    public void On_foot_a_worker_reaches_three_tiles_and_the_far_ones_yield_little()
    {
        var race = Quietly(FarmingRace);
        Assert.Equal(2f, JobManager.TileCost(race), 3);
        Assert.Equal(3, JobManager.Reach(race));
        Assert.Equal(5f, JobManager.Gathered(race, 1), 3);
        Assert.Equal(1f, JobManager.Gathered(race, 3), 3);
        Assert.All(race.jobManager.Jobs.Where(j => JobManager.IsFood(j.ResourceType) || j.ResourceType == GameResource.MainWood),
                   j => Assert.InRange(Steps(At(j), race.spawnPoint), 1, 3));
    }

    [Fact]
    public void Travel_technologies_cut_the_walk_and_every_settlement_works_further_out()
    {
        var race = Quietly(FarmingRace);
        var jobs = race.jobManager;
        var spawn = race.spawnPoint;
        Job farThen = jobs.Jobs.First(j => j.ResourceType == GameResource.MainFood && Steps(At(j), spawn) == 3 && !j.JobName.Contains("worker"));
        Job nearThen = jobs.Jobs.First(j => j.ResourceType == GameResource.MainFood && Steps(At(j), spawn) == 1 && !j.JobName.Contains("worker"));
        int farYield = farThen.ResourcesGathered, nearYield = nearThen.ResourcesGathered;
        int jobCount = jobs.Jobs.Count;

        // Paths make both legs cheaper; baskets the loaded walk home.
        Quietly(() => { race.technology.Learn("trails", 0); race.technology.Learn("basket_weaving", 0); return 0; });
        Assert.Equal(0.85f + 0.6f, JobManager.TileCost(race), 3);
        Assert.Equal(4, JobManager.Reach(race));

        // The same jobs (workers keep their places) now bring in more, the far ones most.
        Assert.Contains(farThen, jobs.Jobs);
        Assert.True(farThen.ResourcesGathered > farYield, $"far field {farYield} -> {farThen.ResourcesGathered}");
        Assert.True(nearThen.ResourcesGathered >= nearYield);
        Assert.True(farThen.ResourcesGathered / (float)farYield > nearThen.ResourcesGathered / (float)nearYield);

        // Land four tiles out is worked now, and no tile got its work twice.
        Assert.True(jobs.Jobs.Count > jobCount);
        Assert.Contains(jobs.Jobs, j => j.ResourceType == GameResource.MainFood && Steps(At(j), spawn) == 4);
        Assert.Equal(jobs.Jobs.Count, jobs.Jobs.Select(j => j.JobName).Distinct().Count());
        Assert.Equal(0, jobs.UnworkedTilesAround(race, spawn.x, spawn.y));

        // The whole road network: reach 8.
        Quietly(() =>
        {
            foreach (string id in new[] { "husbandry", "horseback_riding", "the_wheel", "roads" }) race.technology.Learn(id, 0);
            return 0;
        });
        Assert.Equal(8, JobManager.Reach(race));
        Assert.Contains(jobs.Jobs, j => j.ResourceType == GameResource.MainFood && Steps(At(j), spawn) == 8);
    }

    [Fact]
    public void A_tile_is_walked_from_the_nearest_settlement()
    {
        var race = Quietly(FarmingRace);
        var jobs = race.jobManager;
        var spawn = race.spawnPoint;
        // A field three tiles out, and a new settlement two tiles beyond the spawn in its direction.
        Job field = jobs.Jobs.Where(j => j.ResourceType == GameResource.MainFood && !j.JobName.Contains("worker"))
                             .First(j => { var a = At(j); return a.y == spawn.y && Math.Abs(a.x - spawn.x) == 3; });
        int before = field.ResourcesGathered;
        int side = Math.Sign(At(field).x - spawn.x);
        Quietly(() => { jobs.CreateJobsAround(race, spawn.x + 2 * side, spawn.y); return 0; });

        // One tile from the new settlement: the walk costs 2 instead of 6 (and the land gives what its terrain allows).
        race.gameManager.globalMap.TryGetValue(new GenericCoordinate(At(field).x, At(field).y), out var block);
        float fertility = Terrain.Fertility(race, block);
        Assert.Equal((int)Math.Round(JobManager.Gathered(race, 1) * JobManager.FoodSlots[0].yield * fertility), field.ResourcesGathered);
        Assert.True(field.ResourcesGathered > before);
        var (fx, fy) = At(field);
        Assert.Single(jobs.Jobs, j => j.JobName.EndsWith($" food at ({fx}, {fy})"));
    }

    [Fact]
    public void Learning_other_technologies_leaves_the_jobs_alone()
    {
        var race = Quietly(FarmingRace);
        var before = race.jobManager.Jobs.Select(j => (j, j.ResourcesGathered)).ToList();
        Quietly(() => { race.technology.Learn("fire", 0); race.technology.Learn("stone_tools", 0); return 0; });
        Assert.Equal(before.Count, race.jobManager.Jobs.Count);
        Assert.All(before, b => Assert.Equal(b.ResourcesGathered, b.j.ResourcesGathered));
    }
}
