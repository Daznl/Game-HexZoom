using System;
using System.IO;
using RaceProgression.Compat;
using Xunit;

// Diagnostic: one history written to a folder of your choice, for comparing runs byte for byte
// (sim/reference/compare.ps1). The same as TimelineMonitor, but on any world and without
// touching diagnostics/, so several can run side by side.
// Settings (environment variables):
//   HISTORY_OUT=<folder> (required)  HISTORY_SEED=1  HISTORY_YEARS=150
//   HISTORY_WORLD=<world .json> (optional; the bundled world1.json when empty)
// Writes timeline.txt, timeline.csv and timeline-events.csv.
[Trait("Category", "Diagnostic")]
public class ReferenceHistory
{
    private const double Frame = 1.0 / 60;

    [Fact]
    public void Write_History()
    {
        string outDir = Environment.GetEnvironmentVariable("HISTORY_OUT");
        if (string.IsNullOrEmpty(outDir)) return; // nothing asked for
        int seed = Env("HISTORY_SEED", 1);
        int years = Env("HISTORY_YEARS", 150);
        string worldFile = Environment.GetEnvironmentVariable("HISTORY_WORLD");

        Rng.InitState(seed);
        var previousSink = Debug.Sink;
        Debug.Sink = (level, message) => { };
        try
        {
            GameManager gameManager;
            if (string.IsNullOrEmpty(worldFile)) gameManager = TestWorld.LoadedGameManager();
            else
            {
                gameManager = TestWorld.CreateGameManager();
                gameManager.LoadWorld(worldFile);
                gameManager.LoadMap();
            }
            var clock = new TimeCounter();
            var races = new RaceSystem(gameManager, clock);
            races.CreateRaces.CreateRacesStart();
            var recorder = new TimelineRecorder(clock, races.RaceDataHolder.raceManagersList);

            clock.Update(true, Frame);
            while (clock.totalDays < years * clock.daysInYear) clock.Update(false, Frame);

            var options = new TimelineReport.Options { Title = $"seed {seed}" };
            Directory.CreateDirectory(outDir);
            File.WriteAllText(Path.Combine(outDir, "timeline.txt"), TimelineReport.Render(recorder, options));
            File.WriteAllText(Path.Combine(outDir, "timeline.csv"), TimelineReport.Csv(recorder));
            File.WriteAllText(Path.Combine(outDir, "timeline-events.csv"), TimelineReport.EventsCsv(recorder));

            Assert.NotEmpty(recorder.Tracks);
            Assert.True(recorder.LastYear >= years - 1);
        }
        finally
        {
            Debug.Sink = previousSink;
        }
    }

    private static int Env(string name, int fallback) =>
        int.TryParse(Environment.GetEnvironmentVariable(name), out int v) ? v : fallback;
}
