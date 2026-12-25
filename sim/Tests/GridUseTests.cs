using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;
using static MapData;

// The simulation asks the grid (sim/Core/Grid) every question about where tiles are; these keep it so.
public class GridUseTests
{
    // Where square maths is allowed: the grid itself, and what reads or draws the square world file
    // (godot-2d-map): its loader, its data format, the pieces drawn for it, Unity's Vector2Int.
    private static readonly string[] Allowed =
    {
        "Core/Grid/", "Core/Json.cs", "Core/BlockArrayCreator.cs", "Core/GameManager.cs", "Core/MapData/",
        "Core/MapRenderer/", "Core/Compat/",
    };

    private static readonly Regex Coordinate = new Regex(@"\b[xXyY]\b|\.[xXyY]\b|\bd[xy]\b|TileX|TileY|TargetX|TargetY|FromX|FromY|ToX|ToY|Location");

    private static readonly (string what, Regex pattern)[] HandWritten =
    {
        ("distance or direction maths on coordinates", new Regex(@"Math\.(Abs|Sign|Sqrt|Atan2|Cos|Sin)\(")),
        ("a width x height array", new Regex(@"GetLength\(")),
        ("a hand-written step", new Regex(@"\(-?1, ?0\)|\(0, ?-?1\)")),
        ("an offset to a coordinate", new Regex(@"\.[xXyY]\s*[+-]\s*\d")),
    };

    [Fact]
    public void Nothing_outside_the_grid_does_its_own_square_maths()
    {
        string root = TestWorld.SimDirectory;
        var found = new List<string>();
        foreach (string dir in new[] { "Core", "Races" })
        {
            foreach (string file in Directory.EnumerateFiles(Path.Combine(root, dir), "*.cs", SearchOption.AllDirectories))
            {
                string relative = Path.GetRelativePath(root, file).Replace('\\', '/');
                if (relative.Contains("/obj/") || relative.Contains("/bin/") || Allowed.Any(a => relative.StartsWith(a))) continue;
                string[] lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.StartsWith("//")) continue;
                    foreach (var (what, pattern) in HandWritten)
                    {
                        // Maths in the simulation that isn't about places (ledgers, rates) has no coordinates in it.
                        bool aboutPlaces = what != "distance or direction maths on coordinates" || Coordinate.IsMatch(line);
                        if (aboutPlaces && pattern.IsMatch(line)) found.Add($"{relative}:{i + 1}: {what}: {line}");
                    }
                }
            }
        }
        Assert.True(found.Count == 0, "Ask the grid (race.Grid) instead:\n" + string.Join("\n", found));
    }

    [Fact]
    public void The_loaded_map_is_numbered_by_the_grid()
    {
        GameManager gameManager = TestWorld.LoadedGameManager();
        IGrid grid = gameManager.Grid;
        Assert.Equal(100 * 100, grid.Count);
        Assert.Equal(grid.Count, gameManager.gameMapBlocks.Count);
        Assert.Equal(grid.Count, gameManager.globalMap.Count);
        int i = 0;
        foreach (var pair in gameManager.globalMap.Take(500))
        {
            var (x, y) = grid.TileAt(i);
            Assert.Equal(new GenericCoordinate(x, y), pair.Key); // the map's dictionary keeps the grid's order
            Assert.Same(pair.Value, gameManager.gameMapBlocks[i]);
            Assert.Equal(i, grid.Index(pair.Value.Coordinate.x, pair.Value.Coordinate.y));
            i++;
        }
        Assert.All(gameManager.globalMap.Keys, c => Assert.True(grid.Contains(c.x, c.y)));
        Assert.False(grid.Contains(100, 0));
        Assert.False(grid.Contains(0, -1));
    }

    [Fact]
    public void What_is_seen_from_a_place_stops_at_the_map_edge_and_has_no_edge_without_a_map()
    {
        var seen = new HashSet<GenericCoordinate>();
        ExplorationManager.AddCircle(SquareGrid.Unbounded, -40, 70, 3, seen);
        Assert.Equal(37, seen.Count); // dx² + dy² at most 12
        var small = new HashSet<GenericCoordinate>();
        ExplorationManager.AddCircle(new SquareGrid(3, 3), 0, 0, 3, small);
        Assert.Equal(9, small.Count); // the whole 3x3 map, and nothing past its corner
        Assert.All(small, c => Assert.True(c.x >= 0 && c.x < 3 && c.y >= 0 && c.y < 3));
    }

    [Fact]
    public void Without_a_map_a_race_has_a_grid_where_every_place_exists()
    {
        var race = new RaceManager(new TimeCounter(), null);
        Assert.Same(SquareGrid.Unbounded, race.Grid);
        GameManager loaded = TestWorld.LoadedGameManager();
        var raceWithMap = new RaceManager(new TimeCounter(), loaded);
        Assert.Same(loaded.Grid, raceWithMap.Grid);
    }
}
