using System.Collections.Generic;
using System.Linq;
using RaceProgression.Compat;
using Xunit;
using Xunit.Abstractions;

public class SimulationTests
{
    private const double Frame = 1.0 / 60;

    private readonly ITestOutputHelper output;

    public SimulationTests(ITestOutputHelper output)
    {
        this.output = output;
    }

    // Runs the clock at 60 fps until the given number of years have passed.
    private static void RunYears(TimeCounter clock, int years)
    {
        clock.Update(togglePressed: !clock.IsCounting, Frame);
        while (clock.totalDays < years * clock.daysInYear) clock.Update(togglePressed: false, Frame);
    }

    // Bug #1 fix: every day, month and year fires exactly once, in order.
    [Fact]
    public void Clock_FiresEveryDayMonthAndYear()
    {
        var clock = new TimeCounter();
        int dayEvents = 0, monthEvents = 0, yearEvents = 0;
        var yearsFired = new List<int>();
        clock.OnDayIncremented += () => dayEvents++;
        clock.OnMonthIncremented += () => monthEvents++;
        clock.OnYearIncremented += () => { yearEvents++; yearsFired.Add(clock.currentYear); };

        RunYears(clock, 100);

        Assert.Equal(100 * 360, clock.totalDays);
        Assert.Equal(clock.totalDays, dayEvents);
        Assert.Equal(100 * 12, monthEvents);
        Assert.Equal(Enumerable.Range(1, 100), yearsFired);
        Assert.Equal("<color=#FFFFFF>100 Years, 0 Months, 0 Days</color>", clock.TimeText);
    }

    [Fact]
    public void Clock_RunsOneYearPerSecond()
    {
        var clock = new TimeCounter();
        clock.Update(togglePressed: true, 0);
        for (int i = 0; i < 60; i++) clock.Update(false, Frame);

        Assert.InRange(clock.totalDays, 359, 360);
    }

    [Fact]
    public void Clock_SpaceTogglesCounting()
    {
        var clock = new TimeCounter();
        clock.Update(false, 1);
        Assert.Equal(0, clock.totalDays);

        clock.Update(true, 0.1);
        Assert.True(clock.IsCounting);
        Assert.Equal(30, clock.totalDays);

        clock.Update(true, 0.1);
        Assert.False(clock.IsCounting);
        clock.Update(false, 0.1);
        Assert.Equal(30, clock.totalDays);
    }

    // A long frame (e.g. a stutter) is capped instead of simulating months in one go.
    [Fact]
    public void Clock_CapsDaysPerFrame()
    {
        var clock = new TimeCounter();
        clock.Update(true, 5); // 5 seconds = 1800 days of backlog

        Assert.Equal(clock.MaxDaysPerUpdate, clock.totalDays);

        clock.Update(false, Frame);
        Assert.Equal(clock.MaxDaysPerUpdate + 6, clock.totalDays); // backlog was dropped
    }

    // Each race starts at its designated RaceStart year (calculated from lifespan),
    // having 0 characters before that year and spawning 10 characters and 5 houses when that year is reached.
    [Fact]
    public void Races_StartAtTheirDesignatedStartYear()
    {
        Rng.InitState(1);
        var gameManager = TestWorld.LoadedGameManager();
        var clock = new TimeCounter();
        var races = new RaceSystem(gameManager, clock);
        races.CreateRaces.CreateRacesStart();
        var started = races.RaceDataHolder.raceManagersList.Where(r => r.aliveCharacters != null).ToList();
        Assert.NotEmpty(started);

        // All races have start years within the expected [2, 50] range
        Assert.All(started, rm => Assert.InRange(rm.raceProperties.RaceStart, 2, 50));

        // Before any race starts (year 1), no characters have spawned
        RunYears(clock, 1);
        Assert.All(started, rm => Assert.Empty(rm.aliveCharacters.Characters));
        Assert.All(started, rm => Assert.False(rm.hasSpawnedInitialCharacters));

        int maxStart = started.Max(r => r.raceProperties.RaceStart);

        // Advance through years up to maxStart, verifying each race spawns exactly when its start year arrives
        for (int y = 2; y <= maxStart; y++)
        {
            RunYears(clock, y);
            foreach (RaceManager rm in started)
            {
                if (clock.currentYear < rm.raceProperties.RaceStart)
                {
                    Assert.False(rm.hasSpawnedInitialCharacters);
                    Assert.Empty(rm.aliveCharacters.Characters);
                }
                else if (clock.currentYear == rm.raceProperties.RaceStart)
                {
                    Assert.True(rm.hasSpawnedInitialCharacters);
                    Assert.Equal(10, rm.aliveCharacters.Characters.Count);
                    Assert.Equal(5, rm.aliveCharacters.Characters.Count(c => c.Data.gender == Gender.Male));
                    Assert.Equal(5, rm.buildingManager.StartingTown.Houses.Count);
                }
                else
                {
                    Assert.True(rm.hasSpawnedInitialCharacters);
                }
            }
        }
    }

    // Runs the whole simulation for 100 years with several seeds: births, linking, jobs, housing,
    // construction, exploration and deaths, to catch exceptions in the ported code.
    [Trait("Category", "Simulation")]
    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    public void Simulation_RunsForAHundredYears(int seed)
    {
        Rng.InitState(seed);
        var errors = new List<string>();
        var previousSink = Debug.Sink;
        Debug.Sink = (level, message) => { if (level == LogLevel.Error) errors.Add(message); };

        try
        {
            var gameManager = TestWorld.LoadedGameManager();
            var clock = new TimeCounter();
            var races = new RaceSystem(gameManager, clock);
            races.CreateRaces.CreateRacesStart();

            RunYears(clock, 100);

            var started = races.RaceDataHolder.raceManagersList.Where(r => r.aliveCharacters != null).ToList();
            Assert.NotEmpty(started);
            foreach (RaceManager rm in started)
            {
                output.WriteLine($"{rm.raceProperties.RaceName}: lifespan={rm.raceProperties.LifeSpan} birthingAge={rm.raceProperties.BirthingAge} " +
                                 $"alive={rm.aliveCharacters.Characters.Count} dead={rm.deadCharacters.Characters.Count} " +
                                 $"adults={rm.aliveCharacters.Adults.Count} employed={rm.aliveCharacters.Employed.Count} " +
                                 $"houses={rm.buildingManager.StartingTown.Houses.Count} towns={rm.buildingManager.Expansion.Count} " +
                                 $"food={rm.resourceManager.Totals.Food} wood={rm.resourceManager.Totals.Wood}");

                // Everyone ever born is either alive or dead, never both.
                Assert.Empty(rm.aliveCharacters.Characters.Intersect(rm.deadCharacters.Characters));
                Assert.True(rm.aliveCharacters.Characters.Count + rm.deadCharacters.Characters.Count >= 10);
                Assert.NotEmpty(rm.CounterStats);
            }
            // Every race has the same scouting rows in the Races tab; scouts' reports show in a few
            // words, the whole report on hover.
            Assert.All(started, rm => Assert.Equal(3, rm.CounterStats.Count(s => s.Section == "Scout Reports")));
            Assert.All(started, rm => Assert.Equal(4, rm.CounterStats.Count(s => s.Section == "Other Races")));
            Assert.Contains(started, rm => rm.CounterStats.Any(s => s.Section == "Scout Reports" && s.Tooltip != null));
            foreach (CounterStat s in started.SelectMany(rm => rm.CounterStats).Where(s => s.Section is "Scout Reports" or "Other Races").Take(14))
                output.WriteLine($"  {s.Section} / {s.Label}: {s.Value}  [{s.Tooltip}]");
            output.WriteLine($"Logged errors: {errors.Count}");
            foreach (var e in errors.GroupBy(e => e).Take(10)) output.WriteLine($"  {e.Count()}x {e.Key}");
        }
        finally
        {
            Debug.Sink = previousSink;
        }
    }
}
