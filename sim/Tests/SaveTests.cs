using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HexZoom;
using SimPlanet;
using SimPlanet.Saving;
using Xunit;

// Saving and carrying on a history (sim/Planet/Save). The 150-year runs that load in a new process are
// sim/reference/resume.ps1; these are short ones, in one process, at awkward moments.
public class SaveTests
{
    private static PlanetWorld Planet() => new PlanetWorld(new HexWorld { Seed = 42, Radius = 30 });
    private static string Temp() => Path.Combine(Path.GetTempPath(), "hexzoom-save-" + Guid.NewGuid().ToString("N") + ".hxz");

    private static string[] Timeline(HistorySession s) => new[]
    {
        TimelineReport.Csv(s.Run.Recorder), TimelineReport.EventsCsv(s.Run.Recorder),
        string.Join("\n", s.Events.Select(e => $"{e.Seq} {e.Day} {e.Race} {e.Kind} {e.Tile} {e.Text}")),
    };

    private static void Run(HistorySession s, int toDay) { while (s.Day < toDay) s.AdvanceOneDay(); }

    private static void AssertSame(List<string> expected, List<string> actual, string what)
    {
        var differ = expected.Zip(actual).Where(p => p.First != p.Second).Select(p => p.First.Split(':')[0]).ToList();
        Assert.True(differ.Count == 0, $"{what}: differs in {string.Join(", ", differ)}");
    }

    // Saves at each point, runs on to the end, then loads each save and runs it to the same day.
    private static void SaveAndCarryOn(int seed, int years, string points, Action<HistorySession, string> atSave = null)
    {
        var saves = new List<(string label, string path, List<string> state)>();
        try
        {
            HistorySession first = HistorySession.Start(Planet(), seed, TestWorld.DataDirectory);
            var wanted = SavePoint.Parse(points);
            while (first.Day < years * 360)
            {
                first.AdvanceOneDay();
                foreach (SavePoint point in wanted)
                    if (point.Reached(first))
                    {
                        string path = Temp();
                        var before = StateFingerprint.Of(first);
                        first.Save(path);
                        AssertSame(before, StateFingerprint.Of(first), $"saving at {point.Label} changed the history");
                        saves.Add((point.Label, path, before));
                        atSave?.Invoke(first, point.Label);
                    }
            }
            Assert.True(saves.Count == wanted.Count, $"seed {seed}: never came: {string.Join(", ", wanted.Where(p => !p.Done).Select(p => p.Label))}");
            var end = StateFingerprint.Of(first);
            var timeline = Timeline(first);

            foreach (var (label, path, state) in saves)
            {
                HistorySession again = HistorySession.Load(path, Planet().Source, TestWorld.DataDirectory, out string warning);
                Assert.Null(warning);
                AssertSame(state, StateFingerprint.Of(again), $"seed {seed}, loaded at {label}");
                Run(again, years * 360);
                AssertSame(end, StateFingerprint.Of(again), $"seed {seed}, carried on from {label}");
                Assert.Equal(timeline, Timeline(again));
            }
        }
        finally
        {
            foreach (var save in saves) File.Delete(save.path);
        }
    }

    [Fact]
    public void Carries_on_exactly_from_awkward_moments() =>
        SaveAndCarryOn(1, 75, "day1,day355,midmonth@2,winter@20,founding@10,porters@10,caravan@30");

    [Theory]
    [InlineData(2, "")]
    [InlineData(5, ",voyage@40")]
    public void Carries_on_exactly_on_other_seeds(int seed, string more) => SaveAndCarryOn(seed, 85, "midmonth@20,founding@30,porters@35" + more);

    [Fact]
    public void Carries_on_after_a_race_has_died_out()
    {
        // Starve one race of its people: its empty lists and settlements still have to come back.
        HistorySession first = HistorySession.Start(Planet(), 3, TestWorld.DataDirectory);
        Run(first, 30 * 360);
        RaceManager doomed = first.Run.Races.RaceDataHolder.raceManagersList.First(r => r.aliveCharacters.Characters.Count > 0);
        foreach (Character c in doomed.aliveCharacters.Characters) c.Data.lifeSpan = 1;
        Run(first, 33 * 360 + 7);
        Assert.Empty(doomed.aliveCharacters.Characters);
        string path = Temp();
        try
        {
            var atSave = StateFingerprint.Of(first);
            first.Save(path);
            Run(first, 40 * 360);
            var end = StateFingerprint.Of(first);
            HistorySession again = HistorySession.Load(path, null, TestWorld.DataDirectory, out _);
            AssertSame(atSave, StateFingerprint.Of(again), "loaded after an extinction");
            Run(again, 40 * 360);
            AssertSame(end, StateFingerprint.Of(again), "after an extinction");
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData("RaceManager", "CharactersEverBorn")]
    [InlineData("Travel", "neighbours")]
    [InlineData("TechnologyManager", "progress")]
    [InlineData("LandStocks", "Regrowing")]
    public void A_field_left_out_of_the_save_is_caught(string typeName, string field)
    {
        Type type = typeof(RaceManager).Assembly.GetType(typeName) ?? typeof(MapData).Assembly.GetType(typeName);
        void Forget(GraphRules rules) => rules.Ignored.Add((type, field));
        HistorySession first = HistorySession.Start(Planet(), 1, TestWorld.DataDirectory);
        Run(first, 45 * 360 + 40);
        first.Tamper = Forget;
        var before = StateFingerprint.Of(first);
        string path = Temp();
        try
        {
            first.Save(path);
            bool caught;
            try
            {
                HistorySession again = HistorySession.Load(path, null, TestWorld.DataDirectory, out _, Forget);
                caught = !before.SequenceEqual(StateFingerprint.Of(again));
            }
            catch (NullReferenceException) { caught = true; }
            Assert.True(caught, $"leaving out {typeName}.{field} went unnoticed");
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Says_when_the_world_or_the_file_is_wrong()
    {
        HistorySession first = HistorySession.Start(Planet(), 1, TestWorld.DataDirectory);
        Run(first, 20 * 360);
        string path = Temp();
        try
        {
            first.Save(path);
            Assert.False(File.Exists(path + ".tmp"));
            var other = Assert.Throws<SaveException>(() => HistorySession.Load(path, new HexWorld { Seed = 7, Radius = 30 }, TestWorld.DataDirectory, out _));
            Assert.Contains("another world", other.Message);

            var painted = new HexWorld { Seed = 42, Radius = 30 };
            painted.Edits["9-364"] = new HexEdit { Name = "Here" };
            HistorySession.Load(path, painted, TestWorld.DataDirectory, out string warning);
            Assert.Contains("1 hexes", warning);

            byte[] bytes = File.ReadAllBytes(path);
            bytes[bytes.Length / 2] ^= 1;
            File.WriteAllBytes(path, bytes);
            var damaged = Assert.Throws<SaveException>(() => HistorySession.Load(path, null, TestWorld.DataDirectory, out _));
            Assert.Contains("damaged", damaged.Message);
            File.WriteAllBytes(path, bytes.Take(100).ToArray());
            Assert.Throws<SaveException>(() => HistorySession.Load(path, null, TestWorld.DataDirectory, out _));
        }
        finally { File.Delete(path); }
    }
}
