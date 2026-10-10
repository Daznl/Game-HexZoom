using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

// The world list reads only each file's summary (Json.ReadWorldSummary), streaming, instead of
// parsing whole worlds; it must show the same as a full parse did.
public class WorldListTests
{
    private readonly ITestOutputHelper output;

    public WorldListTests(ITestOutputHelper output) => this.output = output;

    // The bundled world, plus any saved worlds and map-generator outputs on this machine.
    private static IEnumerable<string> WorldFiles()
    {
        yield return Path.Combine(TestWorld.DataDirectory, "world1.json");
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        foreach (string dir in new[]
                 {
                     Path.Combine(appData, "Godot", "app_userdata", "God Simulator Rebuilt", "worlds"),
                     Path.GetFullPath(Path.Combine(TestWorld.DataDirectory, "..", "..", "..", "map-generator", "out")),
                 })
        {
            if (!Directory.Exists(dir)) continue;
            foreach (string file in Directory.GetFiles(dir, "*.json")) yield return file;
        }
    }

    [Fact]
    public void Summary_Matches_A_Full_Parse()
    {
        foreach (string file in WorldFiles())
        {
            var watch = Stopwatch.StartNew();
            Json.SavedWorldInfo summary = Json.ReadWorldSummary(file);
            long summaryMs = watch.ElapsedMilliseconds;

            watch.Restart();
            var obj = JToken.Parse(File.ReadAllText(file)) as JObject;
            long fullMs = watch.ElapsedMilliseconds;
            output.WriteLine($"{Path.GetFileName(file)}: summary {summaryMs} ms, full parse {fullMs} ms");

            bool isWorld = obj != null && ((obj["worldSize"]?.Value<int>() ?? 0) > 0 || obj["World"] != null || obj["blockTypes"] != null);
            Assert.Equal(isWorld, summary != null);
            if (!isWorld) continue;
            Assert.Equal(obj["mapName"]?.ToString() ?? Path.GetFileNameWithoutExtension(file), summary.Name);
            Assert.Equal(obj["worldSize"]?.Value<int>() ?? 0, summary.WorldSize);
            Assert.Equal(obj["seed"]?.Value<int>() ?? 0, summary.Seed);
            Assert.Equal((obj["territories"] as JArray)?.Count ?? (obj["World"]?["territory"] as JArray)?.Count ?? 0, summary.TerritoryCount);
        }
    }

    [Fact]
    public void Non_World_Json_Is_Not_Listed()
    {
        string file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, "{ \"settings\": { \"volume\": 3 }, \"list\": [1, 2, 3] }");
            Assert.Null(Json.ReadWorldSummary(file));
            File.WriteAllText(file, "[1, 2, 3]");
            Assert.Null(Json.ReadWorldSummary(file));
        }
        finally
        {
            File.Delete(file);
        }
    }
}
