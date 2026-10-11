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
            var types = gameManager.LoadedWorld.worldBlockTypesArray;
            int size = types.GetLength(0);

            // Water by rivers and lakes scores 100-165 on water features alone; one bare inland tile
            // with nothing near it scores far less, but it is the only land.
            var territory = new HashSet<GenericCoordinate>();
            for (int x = 0; x < size && territory.Count < 200; x++)
            {
                for (int y = 0; y < size && territory.Count < 200; y++)
                {
                    var block = new GenericCoordinate(x, y);
                    if (types[x, y] == Blocktype.Shallowwater && finder.S.IsRiverBlock(block)) territory.Add(block);
                }
            }
            Assert.True(territory.Count > 20, $"only {territory.Count} river water tiles in the bundled world");
            GenericCoordinate inland = Enumerable.Range(0, size * size).Select(i => new GenericCoordinate(i / size, i % size))
                .First(b => FindSpawnPointsByPreference.IsLand(types[b.x, b.y]) && !finder.S.IsRiverBlock(b));
            territory.Add(inland);

            foreach (var points in new[] { finder.FindSpawnPointsForSwamp(territory), finder.FindSpawnPointsForLand(territory), finder.FindSpawnPointsForLowland(territory) })
            {
                Assert.NotEmpty(points);
                Assert.All(points, p => Assert.True(FindSpawnPointsByPreference.IsLand(types[p.x, p.y]), $"spawn point on {types[p.x, p.y]} at ({p.x}, {p.y})"));
            }
        }
        finally { Debug.Sink = previous; }
    }
}
