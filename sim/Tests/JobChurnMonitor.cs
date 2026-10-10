using System;
using System.IO;
using System.Linq;
using System.Text;
using RaceProgression.Compat;
using Xunit;
using Xunit.Abstractions;

// Diagnostic: follows every worker month by month and reports how often people change the kind of
// work they do (JobChurnTracker), per race. Writes race-progression/diagnostics/job-churn-seed<N>.txt.
// Run with: dotnet test Tests --filter JobChurnMonitor --logger "console;verbosity=detailed"
// Settings (environment variables, all optional): CHURN_FROM=100 CHURN_TO=130 (years watched),
//   CHURN_RACES=Pellanor,Dwarves
[Trait("Category", "Diagnostic")]
public class JobChurnMonitor
{
    private const double Frame = 1.0 / 60;
    private readonly ITestOutputHelper output;

    public JobChurnMonitor(ITestOutputHelper output) => this.output = output;

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Monitor_JobChurn(int seed)
    {
        int from = Env("CHURN_FROM", 100);
        int to = Env("CHURN_TO", 130);
        var only = Environment.GetEnvironmentVariable("CHURN_RACES")?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        Rng.InitState(seed);
        var previousSink = Debug.Sink;
        Debug.Sink = (level, message) => { };
        try
        {
            var gameManager = TestWorld.LoadedGameManager();
            var clock = new TimeCounter();
            var races = new RaceSystem(gameManager, clock);
            races.CreateRaces.CreateRacesStart();
            var trackers = races.RaceDataHolder.raceManagersList
                .Where(r => only == null || only.Contains(r.raceProperties.RaceName))
                .Select(r => new JobChurnTracker(r)).ToList();

            clock.OnMonthIncremented += () =>
            {
                if (clock.currentYear < from || clock.currentYear >= to) return;
                int month = clock.totalDays / clock.daysInMonth;
                foreach (var t in trackers) t.Sample(month);
            };

            clock.Update(true, Frame);
            while (clock.totalDays < to * clock.daysInYear) clock.Update(false, Frame);

            var sb = new StringBuilder($"Job churn, seed {seed}, years {from}-{to}\n");
            foreach (var t in trackers.Where(t => t.Workers > 0)) sb.Append(t.Report());
            string report = sb.ToString();

            string dir = Path.GetFullPath(Path.Combine(TestWorld.DataDirectory, "..", "..", "diagnostics"));
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, $"job-churn-seed{seed}.txt"), report);
            output.WriteLine(report);

            Assert.Contains(trackers, t => t.Workers > 0);
        }
        finally
        {
            Debug.Sink = previousSink;
        }
    }

    private static int Env(string name, int fallback) =>
        int.TryParse(Environment.GetEnvironmentVariable(name), out int v) ? v : fallback;
}
