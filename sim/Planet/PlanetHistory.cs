using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using HexZoom;
using RaceProgression.Compat;
using SimPlanet.Saving;
using Debug = RaceProgression.Compat.Debug;

namespace SimPlanet
{
    public sealed class HistoryOptions
    {
        public string WorldFile;
        public int Years = 150;
        public int Seed = 1;
        /// <summary>Where the timeline files and pictures go (nothing is written when null).</summary>
        public string OutDirectory;
        /// <summary>A picture every this many years (0: only the last).</summary>
        public int PictureEvery;
        /// <summary>Pixels to a tile across in the pictures.</summary>
        public int TilePixels = 3;
        /// <summary>Whether to draw at all.</summary>
        public bool Pictures = true;
        /// <summary>A saved history to carry on from (its seed is used, and its planet).</summary>
        public string LoadFile;
        /// <summary>Where to save the history, at SaveAt or else at the end.</summary>
        public string SaveFile;
        /// <summary>When to save (SavePoint.Parse), several to a comma; each then gets its own file.</summary>
        public string SaveAt;
        /// <summary>Whether to write realism.csv and realism-towns.csv too (sim/reference/realism.ps1).</summary>
        public bool Realism;
    }

    public sealed class HistoryResult
    {
        public string Report;
        public string Summary;
        public List<string> Files = new List<string>();
        public int Races;
        public TimeSpan Elapsed;
        public int Extinct;
        public int People;
        public int Settlements;
        public PlanetWorld Planet;
        public Homelands Homelands;
        public RaceSystem Races_;
        public TimelineRecorder Recorder;
        public GameManager GameManager;
    }

    /// <summary>
    /// Runs the whole simulation on a planet with no window, and says what happened: each race's people, settlements and technology,
    /// foundings and why, first contacts, plagues, famines and extinctions; and writes the timeline and pictures. The sim keeps its
    /// state in statics (its dice, its logs), so one history runs at a time in a process: several seeds run as several processes.
    /// </summary>
    public static class PlanetHistory
    {
        /// <summary>Finds the sim's Data folder (name lists) above the program, or where HEXZOOM_SIM_DATA says.</summary>
        public static string FindData()
        {
            string given = Environment.GetEnvironmentVariable("HEXZOOM_SIM_DATA");
            if (!string.IsNullOrEmpty(given) && File.Exists(Path.Combine(given, "world1.json"))) return given;
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                foreach (string candidate in new[] { Path.Combine(dir.FullName, "Data"), Path.Combine(dir.FullName, "sim", "Data") })
                    if (File.Exists(Path.Combine(candidate, "world1.json"))) return candidate;
                dir = dir.Parent;
            }
            throw new DirectoryNotFoundException("Can't find the simulation's Data folder (sim/Data) above " + AppContext.BaseDirectory + ". Set HEXZOOM_SIM_DATA.");
        }

        public static GameManager NewGameManager(string dataDirectory)
        {
            Debug.InfoEnabled = false;
            Debug.Sink = (level, message) => { };
            TextFileFunctions.TextLoader = path =>
            {
                string file = Path.Combine(dataDirectory, path + ".txt");
                return File.Exists(file) ? File.ReadAllText(file) : null;
            };
            var json = new Json(Path.Combine(Path.GetTempPath(), "hexzoom-history-" + Guid.NewGuid().ToString("N")));
            return new GameManager(json, new BlockArrayCreator());
        }

        public static HistoryResult Run(HistoryOptions o, Action<string> progress = null)
        {
            var watch = Stopwatch.StartNew();
            string data = FindData();
            progress?.Invoke("Making the planet...");
            var planet = PlanetWorld.FromFile(o.WorldFile);
            return Run(planet, o, data, watch, progress);
        }

        /// <summary>Everything a history is made of, once the races are created and before the first day.</summary>
        public sealed class HistoryRun
        {
            public GameManager GameManager;
            public TimeCounter Clock;
            public RaceSystem Races;
            public Homelands Homelands;
            public TimelineRecorder Recorder;
        }

        /// <summary>
        /// Sets up a history exactly as hexzoom history does: the dice, the world, the races on their homelands, the recorder. The
        /// game runs the days itself (TimeCounter.AdvanceOneDay) and gets the same history, as the days come in the same order
        /// however they are paced. Resets the per-run counters the sim keeps in statics, so one process can run several in turn
        /// (never two at once).
        /// </summary>
        public static HistoryRun Begin(PlanetWorld planet, int seed, string dataDirectory)
        {
            Rng.InitState(seed);
            RaceManager.ResetInstanceIds();
            GameManager gameManager = NewGameManager(dataDirectory);
            planet.LoadInto(gameManager);
            gameManager.InitialiseBuildingArray();

            var clock = new TimeCounter();
            var races = new RaceSystem(gameManager, clock);
            var homelands = new Homelands(planet);
            races.CreateRaces.Homelands = homelands;
            races.CreateRaces.CreateRacesStart();
            var recorder = new TimelineRecorder(clock, races.RaceDataHolder.raceManagersList);
            return new HistoryRun { GameManager = gameManager, Clock = clock, Races = races, Homelands = homelands, Recorder = recorder };
        }

        public static HistoryResult Run(PlanetWorld planet, HistoryOptions o, string dataDirectory, Stopwatch watch = null, Action<string> progress = null)
        {
            watch ??= Stopwatch.StartNew();
            var points = SavePoint.Parse(o.SaveAt);
            var saved = new List<string>();
            HistorySession session;
            if (o.LoadFile == null) session = HistorySession.Start(planet, o.Seed, dataDirectory, $"{Path.GetFileName(o.WorldFile)} seed {o.Seed}");
            else
            {
                var loading = Stopwatch.StartNew();
                session = HistorySession.Load(o.LoadFile, planet.Source, dataDirectory, out string warning);
                if (warning != null) progress?.Invoke(warning);
                progress?.Invoke(string.Format(CultureInfo.InvariantCulture, "loaded {0} (day {1}, year {2}) in {3:0.00} s", o.LoadFile, session.Day, session.Day / 360, loading.Elapsed.TotalSeconds));
                planet = session.Planet;
                o.Seed = session.Seed;
                if (o.Years * 360 < session.Day) throw new SaveException($"The save is already at year {session.Day / 360}: ask for that many years or more.");
            }
            HistoryRun begun = session.Run;
            GameManager gameManager = begun.GameManager;
            var clock = begun.Clock;
            var races = begun.Races;
            var homelands = begun.Homelands;
            var recorder = begun.Recorder;
            RealismRecorder realism = o.Realism && o.OutDirectory != null
                ? new RealismRecorder(clock, gameManager, races.RaceDataHolder.raceManagersList) : null;
            var result = new HistoryResult
            {
                Planet = planet, Homelands = homelands, Races_ = races, Recorder = recorder, GameManager = gameManager,
                Races = races.RaceDataHolder.raceManagersList.Count,
            };

            if (o.OutDirectory != null) Directory.CreateDirectory(o.OutDirectory);
            HistoryPicture picture = null;
            var owner = OwnerByTile(planet);
            if (o.Pictures && o.OutDirectory != null) picture = new HistoryPicture(planet, o.TilePixels);
            // The races in the order of their homelands, for colours.
            var territoryRaces = races.RaceDataHolder.raceManagersList.Where(r => r.allocatedTerritory != null).OrderBy(r => r.allocatedTerritory.id).ToList();
            void Draw(string name)
            {
                if (picture == null) return;
                string path = Path.Combine(o.OutDirectory, name);
                File.WriteAllBytes(path, picture.Draw(TownsOf(territoryRaces), gameManager.roadLinks, owner));
                result.Files.Add(path);
            }
            if (o.PictureEvery > 0)
                clock.OnYearIncremented += () => { if (clock.currentYear > 0 && clock.currentYear % o.PictureEvery == 0) Draw($"history-year-{clock.currentYear:0000}.png"); };

            progress?.Invoke($"Running {o.Years} years with {result.Races} races...");
            void Save(string path)
            {
                var saving = Stopwatch.StartNew();
                session.Save(path);
                saved.Add(path);
                progress?.Invoke(string.Format(CultureInfo.InvariantCulture, "saved {0} (day {1}, year {2}, {3:N0} bytes) in {4:0.00} s",
                    path, session.Day, session.Day / 360, new FileInfo(path).Length, saving.Elapsed.TotalSeconds));
            }
            string PathFor(SavePoint p) => points.Count == 1 ? o.SaveFile
                : Path.Combine(Path.GetDirectoryName(o.SaveFile) ?? "", Path.GetFileNameWithoutExtension(o.SaveFile) + "-" + p.Label + Path.GetExtension(o.SaveFile));

            int reported = clock.currentYear / 10 * 10;
            while (clock.totalDays < o.Years * clock.daysInYear)
            {
                session.AdvanceOneDay();
                if (o.SaveFile != null)
                    foreach (SavePoint point in points)
                        if (point.Reached(session)) Save(PathFor(point));
                if (clock.currentYear >= reported + 10) { reported = clock.currentYear; progress?.Invoke($"  year {reported}: {territoryRaces.Sum(r => r.aliveCharacters.Characters.Count):N0} people"); }
            }
            if (o.SaveFile != null && points.Count == 0) Save(o.SaveFile);
            foreach (SavePoint point in points.Where(p => !p.Done)) progress?.Invoke($"NOT SAVED: {point.Label} never came");
            watch.Stop();
            result.Elapsed = watch.Elapsed;
            result.Files.AddRange(saved);

            result.People = territoryRaces.Sum(r => r.aliveCharacters.Characters.Count);
            result.Settlements = territoryRaces.Sum(r => r.buildingManager.AllTowns.Count);
            result.Extinct = recorder.Tracks.Count(t => t.ExtinctYear != null);
            result.Report = Report(o, planet, homelands, territoryRaces, recorder, clock, result.Elapsed);
            result.Summary = Summary(o, territoryRaces, recorder, result);

            if (o.OutDirectory != null)
            {
                Draw("history.png");
                string report = Path.Combine(o.OutDirectory, "history.txt");
                File.WriteAllText(report, result.Report);
                File.WriteAllText(Path.Combine(o.OutDirectory, "timeline.txt"), TimelineReport.Render(recorder, new TimelineReport.Options { Title = $"{Path.GetFileName(o.WorldFile)} seed {o.Seed}" }));
                File.WriteAllText(Path.Combine(o.OutDirectory, "timeline.csv"), TimelineReport.Csv(recorder));
                File.WriteAllText(Path.Combine(o.OutDirectory, "timeline-events.csv"), TimelineReport.EventsCsv(recorder));
                if (realism != null)
                {
                    File.WriteAllText(Path.Combine(o.OutDirectory, "realism.csv"), realism.RaceCsv);
                    File.WriteAllText(Path.Combine(o.OutDirectory, "realism-towns.csv"), realism.TownCsv);
                    File.WriteAllText(Path.Combine(o.OutDirectory, "realism-race.csv"), realism.MoreCsv);
                    File.WriteAllText(Path.Combine(o.OutDirectory, "realism-world.csv"), realism.WorldCsv);
                    File.WriteAllText(Path.Combine(o.OutDirectory, "realism-end.csv"), realism.EndCsv());
                    File.WriteAllText(Path.Combine(o.OutDirectory, "realism-land.csv"), realism.LandCsv());
                }
                result.Files.AddRange(new[] { report, Path.Combine(o.OutDirectory, "timeline.txt"), Path.Combine(o.OutDirectory, "timeline.csv"), Path.Combine(o.OutDirectory, "timeline-events.csv") });
            }
            return result;
        }

        // ---- What the picture needs ----

        private static int[] OwnerByTile(PlanetWorld planet)
        {
            var owner = new int[planet.Grid.Count];
            for (int n = 0; n < owner.Length; n++) owner[n] = planet.Blocks[n].isTerritory ? planet.Blocks[n].territory : -1;
            return owner;
        }

        private static IEnumerable<(int tile, int level, int race)> TownsOf(List<RaceManager> races)
        {
            for (int i = 0; i < races.Count; i++)
                foreach (Town town in races[i].buildingManager.AllTowns)
                    yield return (town.Location.y * HexGrid.Row + town.Location.x, town.TownLevel, i);
        }

        // ---- The report ----

        // planet and homelands are null for a square map (Aethelgard, in PlanetStartMonitor), which has neither to describe.
        public static string Report(HistoryOptions o, PlanetWorld planet, Homelands homelands, List<RaceManager> races, TimelineRecorder recorder, TimeCounter clock, TimeSpan elapsed)
        {
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            string tierName(int level) => Settlements.Tiers[Math.Clamp(level, 1, Settlements.Tiers.Count) - 1].Name;
            var tracks = recorder.Tracks.ToDictionary(t => t.Source);

            if (planet == null)
            {
                sb.AppendLine($"HISTORY of {Path.GetFileName(o.WorldFile)}, {o.Years} years, simulation seed {o.Seed}; {races.Count} races; ran in {elapsed.TotalSeconds:0.0} s");
                sb.AppendLine();
            }
            else
            {
                sb.AppendLine($"HISTORY of {Path.GetFileName(o.WorldFile)} (seed {planet.Source.Seed}, radius {planet.Source.Radius}), {o.Years} years, simulation seed {o.Seed}");
                sb.AppendLine($"{races.Count} races on {homelands.UsableLand:N0} tiles of land (not counting ice); ran in {elapsed.TotalSeconds:0.0} s");
                sb.AppendLine();

                sb.AppendLine("HOMELANDS");
                foreach (string note in homelands.Notes) sb.AppendLine("  " + note);
                int unowned = Enumerable.Range(0, planet.Grid.Count).Count(n => !ExpeditionManager.IsWater(planet.Blocks[n]) && planet.Blocks[n].blockType != MapData.Blocktype.Snow && !planet.Blocks[n].isTerritory);
                sb.AppendLine($"  land with no homeland (islands too small to start a race, left to sailors): {unowned:N0} tiles");
                sb.AppendLine();
            }

            sb.AppendLine($"AFTER {o.Years} YEARS");
            sb.AppendLine("  race (likes)                  start   people  camps villages towns cities  settlements  techs  era                  contacts  fate");
            foreach (RaceManager r in races)
            {
                var t = tracks[r];
                var towns = r.buildingManager.AllTowns;
                int[] by = new int[7];
                foreach (Town town in towns) by[Math.Clamp(town.TownLevel, 1, 6)]++;
                string fate = t.ExtinctYear != null ? $"EXTINCT Y{t.ExtinctYear}" : "alive";
                sb.AppendLine($"  {Pad(r.raceProperties.RaceName + " (" + r.raceProperties.LandPreference + ")", 30)}{r.raceProperties.RaceStart,5}  {r.aliveCharacters.Characters.Count,7}  {by[1],5} {by[2],8} {by[3],5} {by[4] + by[5] + by[6],6}  {towns.Count,11}  {r.technology.Known.Count,5}  {Pad(r.technology.CurrentEraName, 20)} {r.technology.Contacts.Count,8}  {fate}");
            }
            sb.AppendLine();

            sb.AppendLine("SETTLEMENTS (every one standing at the end: year founded, size, what it was founded for, and why there)");
            foreach (RaceManager r in races)
            {
                sb.AppendLine($"  {r.raceProperties.RaceName}:");
                foreach (Town town in r.buildingManager.AllTowns.OrderBy(x => x.FoundedYear))
                    sb.AppendLine($"    Y{town.FoundedYear,-3} {Pad(town.Name, 18)} {Pad(tierName(town.TownLevel), 8)} {town.FoundedFor}{(string.IsNullOrEmpty(town.FoundingStory) ? "" : " - " + town.FoundingStory)}{(town == r.Capital ? " (capital)" : "")}");
                foreach (Town town in r.buildingManager.Ruins)
                    sb.AppendLine($"    Y{town.FoundedYear,-3} {Pad(town.Name, 18)} abandoned in year {town.AbandonedYear}");
            }
            sb.AppendLine();

            void Events(string title, Func<TimelineRecorder.Event, bool> keep)
            {
                var lines = new List<(int year, string race, string text)>();
                foreach (RaceManager r in races)
                    foreach (var e in tracks[r].Events.Where(keep))
                        lines.Add((e.Year, r.raceProperties.RaceName, e.Text));
                sb.AppendLine($"{title} ({lines.Count})");
                foreach (var (year, race, text) in lines.OrderBy(l => l.year).ThenBy(l => l.race, StringComparer.Ordinal))
                    sb.AppendLine($"  Y{year,-3} {Pad(race, 18)} {text}");
                sb.AppendLine();
            }
            Events("FOUNDINGS, with their reasons", e => e.Text.StartsWith("Founded"));
            Events("FIRST CONTACTS", e => e.Text.StartsWith("met "));
            Events("PLAGUES", e => e.Text.StartsWith("PLAGUE"));
            Events("FAMINES (a settlement gone hungry, a drought or a blight)", e => e.Text.StartsWith("HUNGER") || e.Text == "DROUGHT" || e.Text == "BLIGHT");
            Events("FLOODS and families driven off by famine", e => e.Text == "FLOOD" || e.Text == "EXODUS");
            WorldLedger books = races.Count > 0 ? races[0].gameManager?.Ledger : null;
            if (books != null)
            {
                sb.AppendLine("SHOCKS (what each has done, all races)");
                foreach (var tally in books.Tallies.OrderBy(t => t.Key.shock, StringComparer.Ordinal).ThenBy(t => t.Key.what, StringComparer.Ordinal))
                    sb.AppendLine($"  {Pad(tally.Key.shock, 10)} {Pad(tally.Key.what, 22)} {tally.Value:N0}");
                sb.AppendLine();
            }
            Events("EXTINCTIONS and settlements lost", e => e.Text == "EXTINCT" || e.Text.StartsWith("LOST"));

            sb.AppendLine("DEATHS");
            foreach (RaceManager r in races)
            {
                var d = r.DeathsByCause;
                sb.AppendLine($"  {Pad(r.raceProperties.RaceName, 18)} " + string.Join(", ", d.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value:N0}")));
            }
            return sb.ToString();
        }

        private static string Pad(string text, int width) => text.Length >= width ? text : text.PadRight(width);

        private static string Summary(HistoryOptions o, List<RaceManager> races, TimelineRecorder recorder, HistoryResult r)
        {
            int towns = races.Sum(x => x.buildingManager.AllTowns.Count);
            int cities = races.Sum(x => x.buildingManager.AllTowns.Count(t => t.TownLevel >= 4));
            int contacts = recorder.Tracks.Sum(t => t.Events.Count(e => e.Text.StartsWith("met ")));
            int plagues = recorder.Tracks.Sum(t => t.Events.Count(e => e.Text.StartsWith("PLAGUE")));
            int famines = recorder.Tracks.Sum(t => t.Events.Count(e => e.Text.StartsWith("HUNGER") || e.Text == "DROUGHT" || e.Text == "BLIGHT"));
            return $"seed {o.Seed}: {races.Count} races, {r.Extinct} extinct, {r.People:N0} people, {towns} settlements ({cities} cities), {contacts / 2} contacts, {plagues} plagues, {famines} famines, {r.Elapsed.TotalSeconds:0} s";
        }
    }
}
