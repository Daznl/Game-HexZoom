using System;
using System.Linq;
using RaceProgression.Compat;
using Xunit;

// What the land holds and how it comes back (see docs/RESOURCES_PLAN.md, phase 1).
public class LandTests
{
    [Fact]
    public void Ore_taken_never_comes_back_but_wood_game_and_fish_regrow()
    {
        var land = new LandStocks();
        var stock = new TileStock { Wood = 1000, WoodFull = 1000, Ore = 500, OreFull = 500, Game = 200, GameFull = 200, Fish = 300, FishFull = 300 };
        Land.Take(land, stock, GameResource.MainOre, 600);
        Land.Take(land, stock, GameResource.MainWood, 500);
        Land.Take(land, stock, GameResource.BonusFood, 100);
        Land.Take(land, stock, GameResource.Fish, 150);
        Assert.Equal(0f, stock.Ore);
        Assert.Equal(500f, stock.OreTaken);      // only what was there
        Assert.Equal(500f, stock.Wood);
        Assert.Contains(stock, land.Regrowing);

        for (int month = 0; month < 12; month++) Land.Month(land);
        Assert.Equal(0f, stock.Ore);
        // A year at half full (the fastest point): a quarter of the yearly rate of full. Wood
        // grows a little (2.75 %), game and fish far more (12.5 %, 15 %).
        Assert.InRange(stock.Wood, 520f, 540f);
        Assert.InRange(stock.Game, 120f, 130f);
        Assert.InRange(stock.Fish, 180f, 200f);

        // Left alone long enough, everything that regrows is back to full and leaves the list.
        for (int month = 0; month < 12 * 150; month++) Land.Month(land);
        Assert.Equal(1000f, stock.Wood);
        Assert.Equal(200f, stock.Game);
        Assert.DoesNotContain(stock, land.Regrowing);
    }

    [Fact]
    public void A_kept_forest_is_cut_only_to_half_one_worked_hard_to_a_quarter_one_cleared_to_nothing()
    {
        var land = new LandStocks();
        var kept = new TileStock { Wood = 800, WoodFull = 800 };
        Assert.Equal(400f, Land.Take(land, kept, GameResource.MainWood, 1000));
        Assert.Equal(0f, Land.Take(land, kept, GameResource.MainWood, 10));
        var hard = new TileStock { Wood = 800, WoodFull = 800, Forest = Forestry.WorkedHard };
        Assert.Equal(600f, Land.Take(land, hard, GameResource.MainWood, 1000));
        var clearing = new TileStock { Wood = 800, WoodFull = 800, Forest = Forestry.Clearing };
        Assert.Equal(800f, Land.Take(land, clearing, GameResource.MainWood, 1000));

        // Left alone, a kept forest grows back; one being cleared does not.
        for (int month = 0; month < 12 * 60; month++) Land.Month(land);
        Assert.True(kept.Wood > 700f, $"{kept.Wood}");
        Assert.Equal(0f, clearing.Wood);
    }

    [Fact]
    public void A_forest_cut_almost_bare_still_grows_back()
    {
        var land = new LandStocks();
        var stock = new TileStock { Wood = 0, WoodFull = 800 };
        land.Regrowing.Add(stock);
        for (int month = 0; month < 12 * 80; month++) Land.Month(land);
        Assert.True(stock.Wood > 700f, $"{stock.Wood}");
    }

    private static (GameManager gm, RaceManager race) Start()
    {
        Debug.Sink = (level, message) => { };
        Rng.InitState(1);
        var gameManager = TestWorld.LoadedGameManager();
        var races = new RaceSystem(gameManager, new TimeCounter());
        races.CreateRaces.CreateRacesStart();
        var race = races.RaceDataHolder.raceManagersList
            .Where(r => r.jobManager?.Jobs != null)
            .OrderByDescending(r => r.jobManager.Jobs.Count(j => j.ResourceType == GameResource.MainWood)).First();
        if (!race.hasSpawnedInitialCharacters) race.characterFunctions.SpawnInitialCharacters(race, race.timeCounter);
        return (gameManager, race);
    }

    private static bool IsWood(Job j) => j.ResourceType is GameResource.MainWood or GameResource.BonusWood;

    [Fact]
    public void Woodland_is_only_foraged_until_it_is_cleared_then_it_gets_fields()
    {
        var previous = Debug.Sink;
        try
        {
            var (gm, race) = Start();
            Job wood = race.jobManager.Jobs.First(j => IsWood(j) && j.Stock.Forest == Forestry.Kept);
            var (x, y) = (wood.TileX, wood.TileY);
            var food = race.jobManager.Jobs.Where(j => j.OnTile && (j.TileX, j.TileY) == (x, y) && j.ResourceType == GameResource.MainFood).ToList();
            Assert.All(food, j => Assert.Contains("forage", j.JobName));

            wood.Stock.Forest = Forestry.Cleared;
            race.jobManager.ClearForest(race, x, y);
            var after = race.jobManager.Jobs.Where(j => j.OnTile && (j.TileX, j.TileY) == (x, y)).ToList();
            Assert.DoesNotContain(after, IsWood);
            Assert.Contains(after, j => j.ResourceType == GameResource.MainFood && !j.JobName.Contains("forage"));
            Assert.DoesNotContain(after, j => j.JobName.Contains("forage"));
            Assert.False(JobManager.Wooded(gm.gameMapBlocks[x, y]));
        }
        finally { Debug.Sink = previous; }
    }

    // Decision 118 (package L2, step 7 of the plan): no free clearing round a new settlement. Its wooded neighbours start as
    // woodland: the trees stand, there are no fields on them, and only foraging until someone does the work of clearing.
    [Fact]
    public void A_new_settlements_wooded_neighbours_stay_woodland()
    {
        var previous = Debug.Sink;
        try
        {
            Debug.Sink = (level, message) => { };
            Rng.InitState(1);
            var gm = TestWorld.LoadedGameManager();
            var wooded = gm.globalMap.Where(t => JobManager.Wooded(t.Value)).Select(t => (t.Key.x, t.Key.y)).ToHashSet();
            var races = new RaceSystem(gm, new TimeCounter());
            races.CreateRaces.CreateRacesStart();
            int checkedTiles = 0;
            foreach (RaceManager race in races.RaceDataHolder.raceManagersList.Where(r => r.jobManager?.Jobs != null && r.spawnPoint != null))
            {
                if (!race.hasSpawnedInitialCharacters) race.characterFunctions.SpawnInitialCharacters(race, race.timeCounter);
                foreach (var (x, y) in race.Grid.Within(race.spawnPoint.x, race.spawnPoint.y, 1))
                {
                    if ((x, y) == (race.spawnPoint.x, race.spawnPoint.y) || !wooded.Contains((x, y)) || !race.jobManager.IsWorked(x, y)) continue;
                    checkedTiles++;
                    Assert.True(JobManager.Wooded(gm.gameMapBlocks[x, y]), $"{x},{y} was cleared for free");
                    TileStock stock = Land.Of(race, x, y);
                    Assert.NotEqual(Forestry.Cleared, stock.Forest);
                    Assert.Equal(0, stock.Field.Capacity);
                    var food = race.jobManager.Jobs.Where(job => job.OnTile && (job.TileX, job.TileY) == (x, y) && job.ResourceType == GameResource.MainFood);
                    Assert.All(food, job => Assert.Contains("forage", job.JobName));
                }
            }
            Assert.True(checkedTiles > 0, "no settlement has a wooded neighbour: nothing was checked");
        }
        finally { Debug.Sink = previous; }
    }

    [Fact]
    public void What_a_clearing_settlement_cannot_use_is_burnt()
    {
        var previous = Debug.Sink;
        try
        {
            var (gm, race) = Start();
            Town capital = race.buildingManager.StartingTown;
            var woodJobs = race.jobManager.Jobs.Where(j => IsWood(j) && (j.Town ?? capital) == capital).ToList();
            Assert.NotEmpty(woodJobs);
            foreach (Job j in woodJobs) j.Stock.Forest = Forestry.Kept;

            // Not clearing: a big store stays.
            capital.Store.Wood = 1_000_000;
            capital.Store.BonusWood = 0;
            race.forests.Month();
            bool clearing = woodJobs.Any(j => j.Stock.Forest == Forestry.Clearing);
            if (!clearing) Assert.Equal(1_000_000, capital.Store.Wood);

            woodJobs[0].Stock.Forest = Forestry.Clearing;
            woodJobs[0].Stock.Wood = woodJobs[0].Stock.WoodFull;
            capital.Store.Wood = 1_000_000;
            double before = gm.Ledger.Net("wood");
            race.forests.Month();
            Assert.InRange(capital.Store.Wood, 100, 100_000);
            Assert.Equal(before - (1_000_000 - capital.Store.Wood), gm.Ledger.Net("wood"));
        }
        finally { Debug.Sink = previous; }
    }

    [Fact]
    public void A_settlement_cuts_wood_only_while_it_needs_some()
    {
        var previous = Debug.Sink;
        try
        {
            var (_, race) = Start();
            Town capital = race.buildingManager.StartingTown;
            var woodJobs = race.jobManager.Jobs.Where(j => IsWood(j) && (j.Town ?? capital) == capital).ToList();
            Assert.NotEmpty(woodJobs);

            // Package L7 (decisions 170 and 174): a logging camp's places are jobs before it is built. They stay open, so that the
            // camp can be wanted, but nobody can work them. Every place that stands (by hand or at a camp) is closed.
            bool Stands(Job j) => j.Site == null || j.SiteSlot < j.Site.Capacity;
            capital.Store.Wood = 1_000_000;
            race.forests.Month();
            var idle = woodJobs.Where(j => !j.Clearing).ToList();
            Assert.Contains(idle, Stands);
            Assert.All(idle.Where(Stands), j => Assert.True(j.Closed));
            Assert.All(idle, j => Assert.False(JobManager.Workable(j, race)));
            Assert.All(idle, j => Assert.Null(j.AssignedCharacter));
            Assert.All(woodJobs, j => Assert.NotEqual(Forestry.WorkedHard, j.Stock.Forest));

            capital.Store.Wood = capital.Store.BonusWood = 0;
            race.forests.Month();
            Assert.Contains(woodJobs, j => JobManager.Workable(j, race));
            Assert.Contains(woodJobs, j => j.Stock.Forest == Forestry.WorkedHard);
        }
        finally { Debug.Sink = previous; }
    }

    [Fact]
    public void Gathering_jobs_work_their_tiles_stock_made_from_the_maps_richness()
    {
        var previous = Debug.Sink;
        try
        {
            Debug.Sink = (level, message) => { };
            Rng.InitState(1);
            var gameManager = TestWorld.LoadedGameManager();
            var races = new RaceSystem(gameManager, new TimeCounter());
            races.CreateRaces.CreateRacesStart();
            var race = races.RaceDataHolder.raceManagersList.First(r => r.jobManager?.Jobs.Any(j => j.ResourceType == GameResource.MainWood) == true);
            Job job = race.jobManager.Jobs.First(j => j.ResourceType == GameResource.MainWood);
            Assert.NotNull(job.Stock);
            Assert.Equal((job.TileX, job.TileY), (job.Stock.X, job.Stock.Y));
            var block = gameManager.gameMapBlocks[job.TileX, job.TileY];
            Assert.Equal(((block.hasWood ? block.resourcesAmount[2] : 0) + (block.hasBonusWood ? block.resourcesAmount[3] : 0)) * Land.WoodPerPoint, job.Stock.WoodFull);
            // Every job on a tile shares its stock.
            Assert.All(race.jobManager.Jobs.Where(j => j.OnTile && (j.TileX, j.TileY) == (job.TileX, job.TileY)), j => Assert.Same(job.Stock, j.Stock));
            Assert.Same(job.Stock, gameManager.Land.At(job.TileX, job.TileY));
        }
        finally { Debug.Sink = previous; }
    }
}
