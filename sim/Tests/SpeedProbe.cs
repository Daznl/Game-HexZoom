using System;
using System.Diagnostics;
using System.Linq;
using RaceProgression.Compat;
using Xunit;
using Xunit.Abstractions;

// Diagnostic: wall time, towns, population, jobs and houses every 10 years (PROBE_YEARS, default 140).
// Run with: dotnet test Tests --filter SpeedProbe --logger "console;verbosity=detailed"
[Trait("Category", "Diagnostic")]
public class SpeedProbe
{
    private const double Frame = 1.0 / 60;
    private readonly ITestOutputHelper output;
    public SpeedProbe(ITestOutputHelper output) => this.output = output;

    [Fact]
    public void Probe_Speed()
    {
        int years = int.TryParse(Environment.GetEnvironmentVariable("PROBE_YEARS"), out int y) ? y : 140;
        Rng.InitState(1);
        var previousSink = RaceProgression.Compat.Debug.Sink;
        RaceProgression.Compat.Debug.Sink = (level, message) => { };
        try
        {
            var gameManager = TestWorld.LoadedGameManager();
            var clock = new TimeCounter();
            var races = new RaceSystem(gameManager, clock);
            races.CreateRaces.CreateRacesStart();
            var list = races.RaceDataHolder.raceManagersList;
            var sw = Stopwatch.StartNew();
            var lap = Stopwatch.StartNew();
            clock.OnYearIncremented += () =>
            {
                if (clock.currentYear % 10 != 0) return;
                string rows = string.Join(" | ", list.Where(r => r.hasSpawnedInitialCharacters).Select(r =>
                    $"{r.raceProperties.RaceName.Substring(0, Math.Min(5, r.raceProperties.RaceName.Length))} p{r.aliveCharacters.Characters.Count} t{r.buildingManager.AllTowns.Count} j{r.jobManager.Jobs.Count} h{r.buildingManager.AllTowns.Sum(t => t.Houses.Count)}"));
                output.WriteLine($"Y{clock.currentYear} {lap.Elapsed.TotalSeconds:0.0}s (total {sw.Elapsed.TotalSeconds:0}s) {rows}");
                Console.WriteLine($"Y{clock.currentYear} {lap.Elapsed.TotalSeconds:0.0}s (total {sw.Elapsed.TotalSeconds:0}s) {rows}");
                lap.Restart();
            };
            clock.Update(true, Frame);
            while (clock.totalDays < years * clock.daysInYear && sw.Elapsed.TotalSeconds < 240) clock.Update(false, Frame);
        }
        finally
        {
            RaceProgression.Compat.Debug.Sink = previousSink;
        }
    }
}
