using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HexZoom;
using RaceProgression.Compat;
using SimPlanet;
using Xunit;

// Diagnostic: converts planets and prints what each holds beside Aethelgard's figures (the owner's flat map the simulation was
// balanced on). Writes diagnostics/planet-census.txt. Run it with: dotnet test sim/Tests -c Release --filter PlanetCensus
// Settings: PLANET_SEEDS=7,42,99,1234,5,2024 (radius 30 each), PLANET_GOD=<god-world.json> (the owner's own, with its edits).
[Trait("Category", "Diagnostic")]
public class PlanetCensus
{
    [Fact]
    public void Print_What_Each_Planet_Holds()
    {
        var previousSink = Debug.Sink;
        Debug.Sink = (level, message) => { };
        try
        {
            var columns = new List<BlockCensus>();
            string aethelgard = Environment.ExpandEnvironmentVariables(@"%APPDATA%\Godot\app_userdata\God Simulator Rebuilt\worlds\Aethelgard.json");
            if (File.Exists(aethelgard))
            {
                var gm = TestWorld.CreateGameManager();
                gm.LoadWorld(aethelgard);
                gm.LoadMap();
                columns.Add(BlockCensus.Of("Aethelgard", gm.gameMapBlocks));
            }
            string seeds = Environment.GetEnvironmentVariable("PLANET_SEEDS") ?? "7,42,99,1234,5,2024";
            foreach (int seed in seeds.Split(',').Select(int.Parse))
            {
                var planet = new PlanetWorld(new HexWorld { Seed = seed, Radius = 30 });
                columns.Add(BlockCensus.Of("seed " + seed, planet.Blocks));
            }
            string god = Environment.GetEnvironmentVariable("PLANET_GOD") ?? FindGodWorld();
            if (god != null) columns.Add(BlockCensus.Of("god-world", PlanetWorld.FromFile(god).Blocks));

            string table = BlockCensus.Table(columns);
            Directory.CreateDirectory(Path.Combine(TestWorld.SimDirectory, "diagnostics"));
            File.WriteAllText(Path.Combine(TestWorld.SimDirectory, "diagnostics", "planet-census.txt"), table);
            Console.WriteLine(table);
        }
        finally { Debug.Sink = previousSink; }
    }

    private static string FindGodWorld()
    {
        var dir = new DirectoryInfo(TestWorld.SimDirectory);
        while (dir != null)
        {
            string candidate = Path.Combine(dir.FullName, "HexZoomWorld", "god-world.json");
            if (File.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }
        return null;
    }
}
