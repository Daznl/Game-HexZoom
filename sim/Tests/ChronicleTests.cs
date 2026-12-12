using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using HexZoom;
using SimPlanet;
using Xunit;
using Xunit.Abstractions;

// The events the game tells of (sim/Planet/Chronicle.cs).
public class ChronicleTests
{
    private const int Years = 60;
    private static readonly string[] TimelineFiles = { "timeline.txt", "timeline.csv", "timeline-events.csv" };
    private readonly ITestOutputHelper output;
    public ChronicleTests(ITestOutputHelper output) => this.output = output;

    private static string Temp(string name) => Path.Combine(Path.GetTempPath(), "hexzoom-events-" + name + "-" + Guid.NewGuid().ToString("N"));

    // Runs to the last year, pausing on these kinds and going on again, and gathers what was told.
    private static (List<SimEvent> events, int pauses, string folder) Run(int pauseOn)
    {
        var sim = new LiveSim(new HexWorld { Seed = 42, Radius = 30 }, 1, TestWorld.DataDirectory, "god-world.json seed 1", false, LiveSim.Max);
        sim.PauseAtDay = Years * 360;
        sim.PauseOn = pauseOn;
        sim.Start();
        var events = new List<SimEvent>();
        int pauses = 0, seen = 0;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            while (true)
            {
                Assert.True(watch.Elapsed.TotalMinutes < 5, "stuck: " + sim.Status);
                Assert.NotEqual(LiveState.Failed, sim.State);
                SimSnapshot now = sim.Latest;
                if (now == null) { Thread.Sleep(1); continue; }
                events.AddRange(now.Events.Where(e => e.Seq > seen));
                if (events.Count > 0) seen = events[^1].Seq;
                sim.Acknowledge(seen);
                if (sim.Paused && now.PausedFor != null && now.Day == now.PausedFor.Day)
                {
                    // Halted on the very day of one, with nothing of a later day.
                    Assert.True((pauseOn & (1 << (int)now.PausedFor.Category)) != 0);
                    Assert.All(now.Events, e => Assert.True(e.Day <= now.Day));
                    pauses++;
                    sim.Paused = false;
                }
                else if (now.Day >= Years * 360) break;
                Thread.Sleep(1);
            }
            string folder = Temp("watched");
            sim.WriteTimeline(folder);
            return (events, pauses, folder);
        }
        finally { Assert.True(sim.Stop()); }
    }

    [Fact]
    public void Events_are_the_same_halted_on_or_not_and_watching_leaves_the_history_as_it_was()
    {
        string expected = Temp("reference");
        PlanetHistory.Run(new PlanetWorld(new HexWorld { Seed = 42, Radius = 30 }),
            new HistoryOptions { WorldFile = "god-world.json", Seed = 1, Years = Years, Pictures = false, OutDirectory = expected }, TestWorld.DataDirectory);

        var straight = Run(0);
        var halted = Run((1 << (int)EventCategory.Settlements) | (1 << (int)EventCategory.Discovery) | (1 << (int)EventCategory.Contact));

        foreach (var group in straight.events.GroupBy(e => e.Kind).OrderBy(g => g.Key))
            output.WriteLine($"{group.Key}: {group.Count()}, e.g. Y{group.First().Year} {group.First().Text}");

        static string Line(SimEvent e) => $"{e.Seq} {e.Day} {e.Race} {e.Kind} {e.Tile} {e.Important} {e.Text}";
        Assert.Equal(straight.events.Select(Line), halted.events.Select(Line));
        Assert.Equal(0, straight.pauses);
        Assert.True(halted.pauses > 10, $"{halted.pauses} pauses");
        Assert.Equal(13, straight.events.Count(e => e.Kind == EventKind.Arrival));
        Assert.Contains(straight.events, e => e.Kind == EventKind.Founded);
        Assert.Contains(straight.events, e => e.Kind == EventKind.Technology);
        Assert.Contains(straight.events, e => e.Kind == EventKind.Era);
        Assert.All(straight.events, e =>
        {
            Assert.InRange(e.Tile, 0, 2791 * 49 - 1);
            Assert.InRange(e.Race, 0, 12);
            Assert.False(string.IsNullOrEmpty(e.Text));
        });
        foreach (string folder in new[] { straight.folder, halted.folder })
            foreach (string file in TimelineFiles)
                Assert.True(File.ReadAllBytes(Path.Combine(expected, file)).AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(folder, file))), $"{file} differs when watched");
    }
}
