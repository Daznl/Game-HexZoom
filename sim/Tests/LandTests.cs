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
    public void A_forest_cut_bare_still_grows_back()
    {
        var land = new LandStocks();
        var stock = new TileStock { Wood = 800, WoodFull = 800 };
        Land.Take(land, stock, GameResource.MainWood, 800);
        Assert.Equal(0f, stock.Wood);
        for (int month = 0; month < 12 * 80; month++) Land.Month(land);
        Assert.True(stock.Wood > 700f, $"{stock.Wood}");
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
