using System;
using System.IO;
using System.Linq;
using System.Threading;
using HexZoom;
using SimPlanet;
using Xunit;

// The simulation on its own thread for the game to watch (sim/Planet/LiveSim.cs).
public class LiveSimTests
{
    private const string Title = "god-world.json seed ";
    private static readonly string[] TimelineFiles = { "timeline.txt", "timeline.csv", "timeline-events.csv" };

    private static string Temp(string name) => Path.Combine(Path.GetTempPath(), "hexzoom-live-" + name + "-" + Guid.NewGuid().ToString("N"));

    private static string Reference(int seed, int years)
    {
        string folder = Temp("reference");
        PlanetHistory.Run(new PlanetWorld(new HexWorld { Seed = 42, Radius = 30 }),
            new HistoryOptions { WorldFile = "god-world.json", Seed = seed, Years = years, Pictures = false, OutDirectory = folder }, TestWorld.DataDirectory);
        return folder;
    }

    private static LiveSim Live(int seed, double speed, bool paused = false) =>
        new LiveSim(new HexWorld { Seed = 42, Radius = 30 }, seed, TestWorld.DataDirectory, Title + seed, paused, speed);

    private static void AssertSameTimeline(string expected, string actual, string what)
    {
        foreach (string file in TimelineFiles)
            Assert.True(File.ReadAllBytes(Path.Combine(expected, file)).AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(actual, file))), $"{what}: {file} differs");
    }

    // Runs a history to a number of years while another thread pauses and resumes it at random, then writes its timeline.
    private static string RunWithPauses(int seed, int years, double speed, int jiggleSeed)
    {
        LiveSim sim = Live(seed, speed);
        sim.PauseAtDay = years * 360;
        sim.Start();
        var random = new Random(jiggleSeed);
        int pauses = 0;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            while (true)
            {
                Assert.NotEqual(LiveState.Failed, sim.State);
                SimSnapshot s = sim.Latest;
                if (s != null && s.Day >= years * 360) break;
                Assert.True(watch.Elapsed.TotalSeconds < 300, "the history didn't finish: " + sim.Status);
                sim.Paused = true;
                pauses++;
                Thread.Sleep(random.Next(1, 25));
                sim.Paused = false;
                Thread.Sleep(random.Next(1, 40));
            }
            Assert.True(pauses > 3, "it should have been paused many times");
            string folder = Temp("live");
            sim.WriteTimeline(folder);
            Assert.Equal(years * 360, sim.Latest.Day);
            return folder;
        }
        finally { Assert.True(sim.Stop(), "the thread didn't stop"); }
    }

    [Fact]
    public void The_history_in_the_game_is_the_one_hexzoom_history_gives_at_every_speed_and_after_many_pauses()
    {
        foreach (var (seed, years, speed, name) in new[] { (1, 1, LiveSim.Slow, "slow"), (2, 2, LiveSim.Normal, "normal"), (3, 3, LiveSim.Fast, "fast"), (1, 25, LiveSim.Max, "max") })
        {
            string expected = Reference(seed, years);
            string actual = RunWithPauses(seed, years, speed, 100 + seed);
            AssertSameTimeline(expected, actual, $"{name}, seed {seed}, {years} years");
        }
    }

    // The inspector asks about hexes all through a history. Asking must not change it: several of the simulation's lookups make an entry
    // on first asking.
    [Fact]
    public void Watching_hexes_tells_what_is_there_and_leaves_the_history_as_it_was()
    {
        const int years = 30;
        string expected = Reference(1, years);
        LiveSim sim = Live(1, LiveSim.Max);
        sim.PauseAtDay = years * 360;
        sim.Start();
        try
        {
            Assert.NotNull(sim.WaitForDay(0, 120000));
            var random = new Random(7);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            int asked = 0;
            // A season at a time, so that hexes are asked about all through the history however fast the machine runs it.
            for (int day = 90; day <= years * 360; day += 90)
            {
                sim.PauseAtDay = day;
                do
                {
                    Assert.NotEqual(LiveState.Failed, sim.State);
                    Assert.True(watch.Elapsed.TotalSeconds < 300, "the history didn't finish: " + sim.Status);
                    var towns = sim.Latest.Towns;
                    // Settlements, hexes beside them (worked or not yet) and hexes anywhere.
                    int tile = towns.Count == 0 || asked % 3 == 2 ? random.Next(100000) : towns[random.Next(towns.Count)].Tile + asked % 3;
                    sim.Watch(tile);
                    asked++;
                    Thread.Sleep(3);
                }
                while (sim.Latest.Day < day);
            }

            // Paused, it still answers.
            SimSnapshot end = sim.Latest;
            TownInfo capital = end.Towns.Where(t => t.Capital).OrderByDescending(t => t.People).First();
            TileReport report = Ask(sim, capital.Tile);
            string town = string.Join("\n", report.Settlement);
            foreach (string wanted in new[] { capital.Name, "Capital ", "People: ", "Founded: year ", "Why here: ", "Food: ", "Stores: wood ", "Houses: ", "Buildings: " })
                Assert.Contains(wanted, town);
            Assert.Contains(report.Land, l => l.StartsWith("Left on the land"));
            Assert.Contains(report.Land, l => l == "Nobody works here" || l == "Who works here:");
            // Somewhere near a settlement, people are at work.
            Assert.Contains(end.Towns.SelectMany(t => Enumerable.Range(t.Tile - 3, 7)), tile => Ask(sim, tile).Land.Contains("Who works here:"));
            Assert.Empty(Ask(sim, 0).Settlement);
            sim.Watch(-1);

            string folder = Temp("watched");
            sim.WriteTimeline(folder);
            AssertSameTimeline(expected, folder, "with hexes watched");
        }
        finally { Assert.True(sim.Stop()); }
    }

    private static TileReport Ask(LiveSim sim, int tile)
    {
        sim.Watch(tile);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (sim.Latest.Report?.Tile != tile)
        {
            Assert.True(watch.Elapsed.TotalSeconds < 30, "no answer about tile " + tile);
            Thread.Sleep(1);
        }
        return sim.Latest.Report;
    }

    [Fact]
    public void A_history_that_runs_straight_through_and_one_run_in_two_halves_are_the_same()
    {
        string expected = Reference(5, 4);
        LiveSim sim = Live(5, LiveSim.Max);
        sim.PauseAtDay = 2 * 360;
        sim.Start();
        try
        {
            Assert.NotNull(sim.WaitForDay(2 * 360, 120000));
            Thread.Sleep(200); // paused at the day, a long while
            Assert.Equal(2 * 360, sim.Latest.Day);
            sim.PauseAtDay = 4 * 360;
            Assert.NotNull(sim.WaitForDay(4 * 360, 120000));
            string folder = Temp("halves");
            sim.WriteTimeline(folder);
            AssertSameTimeline(expected, folder, "in two halves");
        }
        finally { Assert.True(sim.Stop()); }
    }

    [Fact]
    public void Snapshots_are_finished_pictures_with_owners_towns_roads_and_events_and_share_what_has_not_changed()
    {
        LiveSim sim = Live(1, LiveSim.Max);
        sim.PauseAtDay = 100 * 360;
        sim.Start();
        try
        {
            SimSnapshot first = sim.WaitForDay(0, 120000);
            Assert.NotNull(first);
            Assert.Equal(LiveState.Running, sim.State);
            Assert.True(first.Races.Count >= 11); // races start in their own years, so on day 0 there are few people and no settlements yet
            SimSnapshot late = sim.WaitForDay(100 * 360, 240000);
            Assert.NotNull(late);

            Assert.True(late.Version > first.Version);
            Assert.True(late.Towns.Count > first.Towns.Count && late.People > 100, $"races started and settlements were founded: first day {first.Day} towns {first.Towns.Count}, late day {late.Day} towns {late.Towns.Count} people {late.People}");
            Assert.Equal(late.Towns.Count, late.Towns.Select(t => t.Tile).Distinct().Count());
            Assert.True(late.Towns.Zip(late.Towns.Skip(1), (a, b) => a.Tile < b.Tile).All(x => x), "towns are sorted by tile");
            foreach (TownInfo t in late.Towns)
            {
                Assert.Same(t, late.TownAt(t.Tile));
                Assert.Equal(t.Race + 1, late.Owner[t.Tile]); // a settlement's own tile is its race's
                Assert.InRange(t.Level, 1, 5);
                Assert.False(string.IsNullOrEmpty(t.Name));
            }
            Assert.Null(late.TownAt(-1));
            Assert.Equal(late.Races.Sum(r => r.People), late.People);

            // Display only, and sensible: nothing owned in water or on ice, and every owned tile is near a settlement of that race.
            sim.Invoke(run =>
            {
                var blocks = run.GameManager.gameMapBlocks;
                IGrid grid = run.GameManager.Grid;
                for (int n = 0; n < late.Owner.Length; n++)
                {
                    if (late.Owner[n] == 0) continue;
                    var block = blocks[n];
                    Assert.False(ExpeditionManager.IsWater(block) || block.blockType == MapData.Blocktype.Snow, "owned water or ice");
                    int race = late.Owner[n] - 1;
                    var (x, y) = HexGrid.NameOf(n);
                    Assert.Contains(late.Towns, t => t.Race == race && grid.Steps(x, y, t.Tile % HexGrid.Row, t.Tile / HexGrid.Row) <= Claims.ReachBySize[t.Level]);
                }
                return 0;
            });
            Assert.True(late.Owner.Count(o => o != 0) > late.Towns.Count, "claims are more than the settlements' own tiles");
            Assert.NotNull(late.Roads);
            Assert.Equal(late.Owner.Length, late.Roads.Length);

            // Events: all of them at first, none again once acknowledged, and later ones are new.
            Assert.NotEmpty(late.Events);
            Assert.Equal(Enumerable.Range(late.Events[0].Seq, late.Events.Count), late.Events.Select(e => e.Seq));
            Assert.Contains(late.Events, e => e.Kind == EventKind.Arrival);
            int top = late.Events[^1].Seq;
            sim.Acknowledge(top);
            sim.PauseAtDay = 101 * 360;
            SimSnapshot next = sim.WaitForDay(101 * 360, 120000);
            Assert.NotNull(next);
            Assert.All(next.Events, e => Assert.True(e.Seq > top));

            // What did not change is the same array, and what did is a new one with a new version.
            Assert.True(next.OwnerVersion == late.OwnerVersion ? ReferenceEquals(next.Owner, late.Owner) : !ReferenceEquals(next.Owner, late.Owner));
            Assert.True(next.RoadVersion == late.RoadVersion ? ReferenceEquals(next.Roads, late.Roads) : !ReferenceEquals(next.Roads, late.Roads));
        }
        finally { Assert.True(sim.Stop()); }
    }

    [Fact]
    public void The_speeds_and_the_clock_work_and_a_paused_history_stays_still()
    {
        LiveSim sim = Live(1, LiveSim.Normal, paused: true);
        sim.Start();
        try
        {
            SimSnapshot start = sim.WaitForDay(0, 120000);
            Assert.NotNull(start);
            Assert.Equal(0, start.Day);
            Thread.Sleep(300);
            Assert.Equal(0, sim.Latest.Day); // paused from the first day
            sim.Paused = false;
            sim.Speed = LiveSim.Normal;
            Thread.Sleep(2500); // about 900 days at a year a second
            sim.Paused = true;
            Thread.Sleep(300);
            int stopped = sim.Latest.Day;
            Assert.InRange(stopped, 400, 1400);
            Assert.InRange(sim.Latest.Month, 0, 11);
            Assert.Equal(stopped % 360 / 90, sim.Latest.Season);
            Thread.Sleep(300);
            Assert.Equal(stopped, sim.Latest.Day);
        }
        finally { Assert.True(sim.Stop()); }
    }

    [Fact]
    public void A_failure_on_the_thread_is_reported_and_the_game_is_not_stuck()
    {
        var sim = new LiveSim(null, 1, TestWorld.DataDirectory);
        sim.Start();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (sim.State == LiveState.Starting && watch.Elapsed.TotalSeconds < 30) Thread.Sleep(5);
        Assert.Equal(LiveState.Failed, sim.State);
        Assert.False(string.IsNullOrEmpty(sim.Error));
        Assert.StartsWith("Stopped:", sim.Status);
        Assert.True(sim.Stop());
        Assert.Throws<InvalidOperationException>(() => sim.Invoke(r => 0));
    }

    [Fact]
    public void Stopping_while_it_runs_is_clean_and_a_failure_in_work_given_to_it_does_not_stop_it()
    {
        LiveSim sim = Live(1, LiveSim.Max);
        sim.Start();
        Assert.NotNull(sim.WaitForDay(100, 120000));
        var ex = Assert.Throws<InvalidOperationException>(() => sim.Invoke<int>(r => throw new Exception("oops")));
        Assert.Equal("oops", ex.Message);
        Assert.Equal(LiveState.Running, sim.State);
        Assert.True(sim.Stop());
        Assert.Equal(LiveState.Stopped, sim.State);
        int day = sim.Latest.Day;
        Thread.Sleep(200);
        Assert.Equal(day, sim.Latest.Day);
    }
}
