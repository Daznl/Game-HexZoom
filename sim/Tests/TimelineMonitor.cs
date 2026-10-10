using System;
using System.IO;
using RaceProgression.Compat;
using Xunit;
using Xunit.Abstractions;

// Diagnostic: runs a headless simulation and writes a sparkline timeline of every race to
// race-progression/diagnostics/ (timeline.txt, plus timeline.csv and timeline-events.csv for drilling in).
// Run with: dotnet test Tests --filter TimelineMonitor
// Settings (environment variables, all optional):
//   TIMELINE_SEED=1  TIMELINE_YEARS=100  TIMELINE_FROM / TIMELINE_TO (zoom the report)
//   TIMELINE_WIDTH=60  TIMELINE_TECHS=0 (era changes only)  TIMELINE_RACES=Elves,Dwarves
[Trait("Category", "Diagnostic")]
public class TimelineMonitor
{
    private const double Frame = 1.0 / 60;
    private readonly ITestOutputHelper output;

    public TimelineMonitor(ITestOutputHelper output) => this.output = output;

    [Fact]
    public void Monitor_Timeline()
    {
        int seed = Env("TIMELINE_SEED", 1);
        int years = Env("TIMELINE_YEARS", 100);

        Rng.InitState(seed);
        var previousSink = Debug.Sink;
        Debug.Sink = (level, message) => { };
        try
        {
            var gameManager = TestWorld.LoadedGameManager();
            var clock = new TimeCounter();
            var races = new RaceSystem(gameManager, clock);
            races.CreateRaces.CreateRacesStart();
            var recorder = new TimelineRecorder(clock, races.RaceDataHolder.raceManagersList);

            clock.Update(true, Frame);
            while (clock.totalDays < years * clock.daysInYear) clock.Update(false, Frame);

            var options = new TimelineReport.Options
            {
                Title = $"seed {seed}",
                From = Env("TIMELINE_FROM", 0),
                To = Env("TIMELINE_TO", int.MaxValue),
                Width = Env("TIMELINE_WIDTH", 60),
                Techs = Env("TIMELINE_TECHS", 1) != 0,
                Races = Environment.GetEnvironmentVariable("TIMELINE_RACES")?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            };
            string report = TimelineReport.Render(recorder, options);

            string dir = Path.GetFullPath(Path.Combine(TestWorld.DataDirectory, "..", "..", "diagnostics"));
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "timeline.txt"), report);
            File.WriteAllText(Path.Combine(dir, "timeline.csv"), TimelineReport.Csv(recorder));
            File.WriteAllText(Path.Combine(dir, "timeline-events.csv"), TimelineReport.EventsCsv(recorder));
            output.WriteLine(report);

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
