using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using SimPlanet.Saving;

namespace SimPlanet
{
    /// <summary>What became of one save.</summary>
    public sealed class SaveResult
    {
        public string File, Name, Error;          // Error is null when it was written
        public bool Auto;
        public int Day;
        public double HeldMs;                     // how long the simulation waited: taking the state, between two days
        public double TotalMs;                    // until the file was in place
        public long Bytes;
    }

    // Saving a running history: the state is taken on the simulation's thread, between two days; the picture, the
    // compression and the disk are another thread's work, one save after another.
    public sealed partial class LiveSim
    {
        private SaveStore store;
        private volatile string historyName = "History";
        private volatile string view;
        private volatile int autosaveYears;
        private volatile int savedDay;            // the day of the newest state saved or loaded
        private Task writing = Task.CompletedTask;
        private HistoryPicture picture;           // the writing thread's
        private readonly Stopwatch sinceAutosave = new Stopwatch();

        /// <summary>Where saves go. Set before Start.</summary>
        public SaveStore Store { set => store = value; }
        /// <summary>The history's name, which its autosaves go by.</summary>
        public string HistoryName { get => historyName; set => historyName = value; }
        /// <summary>How the screen looks, kept in every save (the game's own words).</summary>
        public string View { set => view = value; }
        /// <summary>Game years between autosaves (0: never).</summary>
        public int AutosaveYears { get => autosaveYears; set => autosaveYears = value; }
        /// <summary>Seconds of real time at least between two autosaves: early years pass in a moment.</summary>
        public double AutosaveGapSeconds { get; set; } = 20;
        /// <summary>Saves finished since last asked, for the game to tell of.</summary>
        public ConcurrentQueue<SaveResult> Saved { get; } = new ConcurrentQueue<SaveResult>();

        /// <summary>Saves to a file at the next break between two days, without waiting.</summary>
        public void Save(string file, bool auto = false) => Post(() => SaveNow(file, auto));

        /// <summary>Waits for saves already asked for (for tests and for leaving).</summary>
        public bool WaitForSaves(int milliseconds) => Invoke(_ => writing).Wait(milliseconds);

        private void AutosaveIfDue()
        {
            int years = autosaveYears;
            if (years <= 0 || store == null || day % (years * 360) != 0) return;
            if (sinceAutosave.IsRunning && sinceAutosave.Elapsed.TotalSeconds < AutosaveGapSeconds) return;
            SaveNow(store.AutoPathOf(historyName), true);
        }

        // Leaving: what has happened since the last save is not to be lost.
        private void SaveOnLeaving()
        {
            if (store != null && day > savedDay) SaveNow(store.AutoPathOf(historyName), true);
        }

        private void SaveNow(string file, bool auto)
        {
            var watch = Stopwatch.StartNew();
            var result = new SaveResult { File = file, Name = historyName, Auto = auto, Day = day };
            try
            {
                var (header, state) = session.Capture();
                header.Name = result.Name;
                header.View = view;
                var towns = new List<(int tile, int level, int race)>();
                for (int i = 0; i < races.Count; i++)
                    foreach (Town town in races[i].buildingManager.AllTowns)
                        towns.Add((town.Location.y * HexGrid.Row + town.Location.x, town.TownLevel, i));
                var owners = last?.Owner;
                var roads = new TileLayer<byte>(planet.Grid);
                for (int n = 0; n < roads.Count; n++) roads[n] = run.GameManager.roadLinks[n];
                result.HeldMs = watch.Elapsed.TotalMilliseconds;
                savedDay = day;
                if (auto) sinceAutosave.Restart();
                int previous = day;
                writing = writing.ContinueWith(_ =>
                {
                    try
                    {
                        header.Picture = Draw(towns, roads, owners);
                        SaveFile.Write(file, header, state);
                        result.Bytes = new System.IO.FileInfo(file).Length;
                        store?.SetFailed(file, false);
                        if (auto) store?.Prune(result.Name);
                    }
                    catch (Exception e)
                    {
                        result.Error = e.Message;
                        if (savedDay == previous) savedDay = 0; // nothing was kept: leaving tries again
                    }
                    result.TotalMs = watch.Elapsed.TotalMilliseconds;
                    Saved.Enqueue(result);
                }, TaskScheduler.Default);
            }
            catch (Exception e) // a save that can't be taken mustn't end the history
            {
                result.Error = e.Message;
                result.TotalMs = watch.Elapsed.TotalMilliseconds;
                Saved.Enqueue(result);
            }
        }

        private byte[] Draw(List<(int tile, int level, int race)> towns, TileLayer<byte> roads, byte[] owners)
        {
            picture ??= new HistoryPicture(planet, 1);
            var owner = new int[planet.Grid.Count];
            for (int n = 0; n < owner.Length; n++) owner[n] = owners == null ? -1 : owners[n] - 1;
            return picture.Draw(towns, roads, owner);
        }
    }
}
