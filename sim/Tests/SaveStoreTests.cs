using System;
using System.IO;
using System.Linq;
using HexZoom;
using SimPlanet;
using SimPlanet.Saving;
using Xunit;

// The folder of saves beside a world (sim/Planet/Save/SaveStore.cs), and saving a history that runs on its own thread
// (sim/Planet/LiveSaving.cs). The game's menus and restarts are godot/tests/drive.gd and resume.gd.
public class SaveStoreTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "hexzoom-store-" + Guid.NewGuid().ToString("N"));
    private SaveStore Store => new SaveStore(Path.Combine(folder, "world.json"));

    public void Dispose() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

    private static HexWorld World() => new HexWorld { Seed = 42, Radius = 30 };

    private static LiveSim Live(SaveStore store, string name, string file = null)
    {
        var sim = new LiveSim(World(), 1, TestWorld.DataDirectory, "world.json seed 1", startPaused: false, speed: LiveSim.Max, loadFile: file)
            { Store = store, HistoryName = name, AutosaveGapSeconds = 0 };
        return sim;
    }

    private static void RunTo(LiveSim sim, int day)
    {
        Assert.NotNull(sim.WaitForDay(day, 120000));
    }

    [Fact]
    public void A_running_history_saves_autosaves_keeps_the_last_three_and_carries_on()
    {
        SaveStore store = Store;
        LiveSim sim = Live(store, "First");
        sim.AutosaveYears = 1;
        sim.PauseAtDay = 6 * 360;
        sim.Start();
        try
        {
            RunTo(sim, 6 * 360);
            sim.View = "as it looked";
            sim.Save(store.PathOf("First"));
            Assert.True(sim.WaitForSaves(60000));
        }
        finally { Assert.True(sim.Stop(60000, save: true)); }

        var results = sim.Saved.ToArray();
        Assert.All(results, r => Assert.Null(r.Error));
        var entries = store.List();
        Assert.Equal(SaveStore.AutosavesKept, entries.Count(e => e.Auto));
        SaveEntry kept = entries.Single(e => !e.Auto);
        Assert.Equal(("First", 6, (string)null), (kept.Name, kept.Year, kept.Problem));
        Assert.True(kept.Picture.Length > 1000);
        Assert.Equal("as it looked", SaveFile.ReadHeader(kept.File).View);
        Assert.Equal(kept.File, store.Latest());

        LiveSim again = Live(store, "First", kept.File);
        again.PauseAtDay = 8 * 360;
        again.Start();
        try
        {
            RunTo(again, 8 * 360);
            Assert.Equal(8 * 360, again.Latest.Day);
        }
        finally { Assert.True(again.Stop(60000, save: true)); }
        Assert.Equal(8, store.List().First().Year); // leaving kept what was new
    }

    [Fact]
    public void Leaving_with_nothing_new_writes_nothing()
    {
        SaveStore store = Store;
        LiveSim sim = Live(store, "Once");
        sim.PauseAtDay = 360;
        sim.Start();
        RunTo(sim, 360);
        sim.Save(store.PathOf("Once"));
        Assert.True(sim.WaitForSaves(60000));
        Assert.True(sim.Stop(60000, save: true));
        Assert.Single(store.List());
    }

    [Fact]
    public void A_save_that_failed_to_load_is_marked_left_alone_and_not_carried_on_first()
    {
        SaveStore store = Store;
        Directory.CreateDirectory(store.Folder);
        string junk = store.PathOf("Junk");
        File.WriteAllText(junk, "not a save");
        SaveEntry listed = Assert.Single(store.List());
        Assert.Equal("Not a saved history.", listed.Problem);
        var refused = Assert.Throws<SaveException>(() => SaveStore.Check(junk, World()));
        Assert.Equal(SaveProblem.NotASave, refused.Problem);

        store.SetFailed(junk, true);
        Assert.True(store.IsFailed(junk));
        Assert.True(store.List().Single().Failed);
        store.Prune("Junk", keep: 0);
        Assert.True(File.Exists(junk));
        Assert.Equal("Junk (2)", store.NewName("Junk"));

        store.Delete(junk);
        Assert.False(store.IsFailed(junk));
        Assert.Empty(store.List());
    }

    [Fact]
    public void Names_become_safe_file_names_and_only_the_worlds_own_saves_can_be_deleted()
    {
        Assert.Equal("a-b-c", SaveStore.FileNameOf(" a/b:c "));
        Assert.Equal("History", SaveStore.FileNameOf("  "));
        Assert.Equal("CON-", SaveStore.FileNameOf("CON"));
        Assert.Throws<SaveException>(() => Store.Delete(Path.Combine(folder, "world.json")));
    }
}
