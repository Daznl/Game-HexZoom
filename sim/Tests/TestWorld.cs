using System;
using System.IO;
using RaceProgression.Compat;

// Shared setup: points the loaders at the bundled data (sim/Data; Game/Data in God Simulator Rebuilt).
public static class TestWorld
{
    public static readonly string DataDirectory = FindDataDirectory();

    // The folder holding Core, Races, Tests and Data (diagnostics/ is written here).
    public static readonly string SimDirectory = Path.GetFullPath(Path.Combine(DataDirectory, ".."));

    private static string FindDataDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            string candidate = Path.Combine(dir.FullName, "Data");
            if (File.Exists(Path.Combine(candidate, "world1.json"))) return candidate;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not find Data/world1.json above " + AppContext.BaseDirectory);
    }

    // A GameManager whose save directory is empty, so LoadWorld falls back to the bundled world1.json.
    public static GameManager CreateGameManager()
    {
        Debug.InfoEnabled = false;

        TextFileFunctions.TextLoader = path =>
        {
            string file = Path.Combine(DataDirectory, path + ".txt");
            return File.Exists(file) ? File.ReadAllText(file) : null;
        };

        string emptySaveDir = Path.Combine(Path.GetTempPath(), "RaceProgressionTests", Guid.NewGuid().ToString("N"));
        var json = new Json(emptySaveDir)
        {
            FallbackLoader = name =>
            {
                string file = Path.Combine(DataDirectory, name + ".json");
                return File.Exists(file) ? File.ReadAllText(file) : null;
            }
        };

        return new GameManager(json, new BlockArrayCreator());
    }

    // Load World + Load Map, as the buttons do.
    public static GameManager LoadedGameManager()
    {
        var gameManager = CreateGameManager();
        gameManager.LoadWorld();
        gameManager.LoadMap();
        return gameManager;
    }
}
