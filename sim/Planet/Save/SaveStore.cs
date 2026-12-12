using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using HexZoom;

namespace SimPlanet.Saving
{
    /// <summary>One save in a world's folder, as the list shows it.</summary>
    public sealed class SaveEntry
    {
        public string File;                 // the full path
        public string Name;                 // the history's
        public bool Auto;
        public int Day, People, Races;
        public DateTime Saved;              // local time
        public byte[] Picture;              // a PNG, or null
        public string Problem;              // why it can't be read or loaded; null when it can, as far as its header shows
        public bool Failed;                 // tried, and couldn't be loaded: kept as it is
        public int Year => Day / 360;
    }

    /// <summary>
    /// The histories kept beside a world file, in "name.histories": one file a save ("Seed 1.hxz") and the last few autosaves of
    /// each history ("Seed 1.auto-....hxz"). A save that once failed to load is never written over or cleared away
    /// (failed.txt). Nothing here touches the world file.
    /// </summary>
    public sealed class SaveStore
    {
        public const string Extension = ".hxz";
        public const int AutosavesKept = 3;
        private readonly object gate = new object();

        public string Folder { get; }

        public SaveStore(string worldFile)
        {
            string full = Path.GetFullPath(worldFile);
            Folder = Path.Combine(Path.GetDirectoryName(full), Path.GetFileNameWithoutExtension(full) + ".histories");
        }

        // ---- What is there ----

        /// <summary>Every save, the newest first.</summary>
        public List<SaveEntry> List()
        {
            var list = new List<SaveEntry>();
            if (!Directory.Exists(Folder)) return list;
            foreach (string file in Directory.EnumerateFiles(Folder, "*" + Extension))
            {
                if (!file.EndsWith(Extension, StringComparison.OrdinalIgnoreCase)) continue;
                list.Add(Entry(file));
            }
            return list.OrderByDescending(e => e.Saved).ThenBy(e => e.File, StringComparer.Ordinal).ToList();
        }

        private SaveEntry Entry(string file)
        {
            string stem = Path.GetFileNameWithoutExtension(file);
            int auto = stem.LastIndexOf(".auto-", StringComparison.Ordinal);
            var entry = new SaveEntry { File = file, Name = auto < 0 ? stem : stem.Substring(0, auto), Auto = auto >= 0 };
            try
            {
                entry.Saved = System.IO.File.GetLastWriteTime(file);
                SaveHeader h = SaveFile.ReadHeader(file);
                if (!string.IsNullOrEmpty(h.Name)) entry.Name = h.Name;
                entry.Day = h.Day;
                entry.People = h.People;
                entry.Races = h.Races;
                entry.Picture = h.Picture;
                if (h.SavedAt != default) entry.Saved = h.SavedAt.ToLocalTime();
            }
            catch (SaveException e)
            {
                entry.Problem = e.Problem switch
                {
                    SaveProblem.Newer => "Saved by a newer version of Hex Zoom.",
                    SaveProblem.NotASave => "Not a saved history.",
                    _ => "Damaged: this file can't be read.",
                };
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { entry.Problem = "This file can't be read."; }
            if (IsFailed(file))
            {
                // A file cut short still has its header, which would pass for a good save: go by the file's own name.
                entry.Failed = true;
                entry.Problem ??= "Couldn't be loaded. The file is kept as it is.";
            }
            return entry;
        }

        /// <summary>The history to carry on when the world is opened: what was open last, or else the newest; null if none.</summary>
        public string Latest()
        {
            string last = ReadLast().File;
            if (last != null && System.IO.File.Exists(Path.Combine(Folder, last))) return Path.Combine(Folder, last);
            var all = List();
            return (all.FirstOrDefault(e => e.Problem == null) ?? all.FirstOrDefault())?.File;
        }

        // ---- Names ----

        /// <summary>A history's name as a file name.</summary>
        public static string FileNameOf(string name)
        {
            var clean = new StringBuilder();
            foreach (char c in (name ?? "").Trim())
                clean.Append(c < ' ' || "<>:\"/\\|?*.".IndexOf(c) >= 0 ? '-' : c);
            string text = clean.ToString().Trim();
            if (text.Length > 60) text = text.Substring(0, 60).Trim();
            if (text.Length == 0) text = "History";
            string[] devices = { "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "LPT1", "LPT2", "LPT3" };
            return devices.Contains(text, StringComparer.OrdinalIgnoreCase) ? text + "-" : text;
        }

        /// <summary>A name no save in the folder has: "Seed 1", then "Seed 1 (2)".</summary>
        public string NewName(string wanted)
        {
            wanted = FileNameOf(wanted);
            var taken = new HashSet<string>(List().SelectMany(e => new[] { FileNameOf(e.Name), Path.GetFileNameWithoutExtension(e.File) }), StringComparer.OrdinalIgnoreCase);
            if (!taken.Contains(wanted)) return wanted;
            for (int n = 2; ; n++)
                if (!taken.Contains($"{wanted} ({n})")) return $"{wanted} ({n})";
        }

        public string PathOf(string name) => Path.Combine(Folder, FileNameOf(name) + Extension);

        public string AutoPathOf(string name)
        {
            string stem = Path.Combine(Folder, FileNameOf(name) + ".auto-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
            string path = stem + Extension;
            for (int n = 2; System.IO.File.Exists(path); n++) path = $"{stem}-{n}{Extension}";
            return path;
        }

        // ---- Keeping and removing ----

        /// <summary>Removes a history's oldest autosaves, beyond those kept. Only ones that read, and never one that failed to load.</summary>
        public void Prune(string name, int keep = AutosavesKept)
        {
            string wanted = FileNameOf(name);
            var autos = List().Where(e => e.Auto && e.Problem == null
                && string.Equals(FileNameOf(e.Name), wanted, StringComparison.OrdinalIgnoreCase)).ToList();
            foreach (SaveEntry old in autos.Skip(keep)) System.IO.File.Delete(old.File);
        }

        /// <summary>Removes a save the player asked to be rid of.</summary>
        public void Delete(string file)
        {
            if (!Inside(file)) throw new SaveException($"{file} isn't one of this world's saves.");
            System.IO.File.Delete(file);
            SetFailed(file, false);
        }

        private bool Inside(string file) => string.Equals(Path.GetDirectoryName(Path.GetFullPath(file)), Folder, StringComparison.OrdinalIgnoreCase);

        // ---- Saves that failed to load ----

        private string FailedList => Path.Combine(Folder, "failed.txt");

        public bool IsFailed(string file)
        {
            lock (gate)
                return System.IO.File.Exists(FailedList) && System.IO.File.ReadAllLines(FailedList).Contains(Path.GetFileName(file), StringComparer.OrdinalIgnoreCase);
        }

        public void SetFailed(string file, bool failed)
        {
            if (!Inside(file)) return;
            lock (gate)
            {
                var names = System.IO.File.Exists(FailedList) ? System.IO.File.ReadAllLines(FailedList).ToList() : new List<string>();
                bool was = names.RemoveAll(n => string.Equals(n, Path.GetFileName(file), StringComparison.OrdinalIgnoreCase)) > 0;
                if (failed) names.Add(Path.GetFileName(file));
                if (failed || was) System.IO.File.WriteAllLines(FailedList, names);
            }
        }

        // ---- What was open, and how often to autosave ----

        private sealed class Last { public string File { get; set; } public string View { get; set; } }
        private sealed class Settings { public int AutosaveYears { get; set; } = 10; }

        private T Read<T>(string name) where T : new()
        {
            try
            {
                string path = Path.Combine(Folder, name);
                return System.IO.File.Exists(path) ? JsonSerializer.Deserialize<T>(System.IO.File.ReadAllText(path)) ?? new T() : new T();
            }
            catch (Exception e) when (e is JsonException || e is IOException) { return new T(); }
        }

        private void Write<T>(string name, T value)
        {
            Directory.CreateDirectory(Folder);
            string path = Path.Combine(Folder, name);
            System.IO.File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(value));
            System.IO.File.Move(path + ".tmp", path, overwrite: true);
        }

        /// <summary>The save last open (its file name, or null) and how the screen looked then.</summary>
        public (string File, string View) ReadLast()
        {
            lock (gate)
            {
                Last last = Read<Last>("last.json");
                return (last.File, last.View);
            }
        }

        public void WriteLast(string file, string view)
        {
            lock (gate) Write("last.json", new Last { File = file == null ? null : Path.GetFileName(file), View = view });
        }

        public int AutosaveYears
        {
            get { lock (gate) return Math.Max(0, Read<Settings>("settings.json").AutosaveYears); }
            set { lock (gate) Write("settings.json", new Settings { AutosaveYears = Math.Max(0, value) }); }
        }

        /// <summary>Checks a save all the way through before anything is given up for it: returns a warning (or null), throws if it can't be loaded.</summary>
        public static string Check(string file, HexWorld world)
        {
            var (header, _) = SaveFile.Read(file);
            return SaveFile.Compare(header, world);
        }
    }
}
