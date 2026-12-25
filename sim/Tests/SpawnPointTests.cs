using System.Collections.Generic;
using System.Linq;
using RaceProgression.Compat;
using Xunit;
using static MapData;

// Where a race starts (FindSpawnPointsByPreference).
public class SpawnPointTests
{
    [Fact]
    public void A_race_never_starts_on_water_even_where_lakes_and_rivers_outscore_the_land()
    {
        var previous = Debug.Sink;
        try
        {
            Debug.Sink = (level, message) => { };
            GameManager gameManager = TestWorld.LoadedGameManager();
            var finder = new FindSpawnPointsByPreference();
            finder.initialize(gameManager);
            var blocks = gameManager.gameMapBlocks;
            IGrid grid = gameManager.Grid;

            // Water by rivers and lakes scores 100-165 on water features alone; one bare inland tile
            // with nothing near it scores far less, but it is the only land.
            var territory = new HashSet<GenericCoordinate>();
            for (int i = 0; i < grid.Count && territory.Count < 200; i++)
            {
                var (x, y) = grid.TileAt(i);
                var block = new GenericCoordinate(x, y);
                if (blocks[x, y].blockType == Blocktype.Shallowwater && finder.S.IsRiverBlock(block)) territory.Add(block);
            }
            Assert.True(territory.Count > 20, $"only {territory.Count} river water tiles in the bundled world");
            GenericCoordinate inland = Enumerable.Range(0, grid.Count).Select(i => grid.TileAt(i)).Select(t => new GenericCoordinate(t.x, t.y))
                .First(b => FindSpawnPointsByPreference.IsLand(blocks[b.x, b.y].blockType) && !finder.S.IsRiverBlock(b));
            territory.Add(inland);

            foreach (var points in new[] { finder.FindSpawnPointsForSwamp(territory), finder.FindSpawnPointsForLand(territory), finder.FindSpawnPointsForLowland(territory) })
            {
                Assert.NotEmpty(points);
                Assert.All(points, p => Assert.True(FindSpawnPointsByPreference.IsLand(blocks[p.x, p.y].blockType), $"spawn point on {blocks[p.x, p.y].blockType} at ({p.x}, {p.y})"));
            }
        }
        finally { Debug.Sink = previous; }
    }

    [Fact]
    public void A_race_starts_on_the_terrain_it_likes()
    {
        var previous = Debug.Sink;
        try
        {
            Debug.Sink = (level, message) => { };
            GameManager gameManager = TestWorld.LoadedGameManager();
            var finder = new FindSpawnPointsByPreference();
            finder.initialize(gameManager);
            var blocks = gameManager.gameMapBlocks;
            IGrid grid = gameManager.Grid;
            // Tiles of one terrain with no river, lake or coast near them, so only the terrain counts.
            List<GenericCoordinate> Plain(Blocktype type) => Enumerable.Range(0, grid.Count)
                .Select(i => grid.TileAt(i)).Select(t => new GenericCoordinate(t.x, t.y))
                .Where(b => blocks[b.x, b.y].blockType == type && finder.S.CalculateWaterFeatureScore(b, new FindSpawnPointsByPreference.WaterFeatureScores(1, 1, 1)) == 0)
                .Take(60).ToList();

            var grass = Plain(Blocktype.Land);
            foreach (var (liked, find) in new (Blocktype, System.Func<HashSet<GenericCoordinate>, List<CoordinateWithAmount>>)[]
                     {
                         (Blocktype.Mountain, finder.FindSpawnPointsForMountain),
                         (Blocktype.Highland, finder.FindSpawnPointsForHighland),
                         (Blocktype.Swamp, finder.FindSpawnPointsForSwamp),
                     })
            {
                var tiles = Plain(liked);
                if (tiles.Count < 10) continue;   // the bundled world has too little of it
                var points = find(new HashSet<GenericCoordinate>(tiles.Concat(grass)));
                Assert.NotEmpty(points);
                Assert.All(points, p => Assert.Equal(liked, blocks[p.x, p.y].blockType));
            }
        }
        finally { Debug.Sink = previous; }
    }
}
