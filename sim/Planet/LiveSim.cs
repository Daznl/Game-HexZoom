using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using HexZoom;
using SimPlanet.Saving;

namespace SimPlanet
{
    public enum LiveState { Starting, Running, Failed, Stopped }

    /// <summary>
    /// The simulation running on its own thread, one day at a time, for the game to watch. The thread owns every live object of the
    /// simulation; nothing else reads them. After a day it hands over a SimSnapshot, a finished picture that never changes, so the
    /// screen never waits for the simulation and never sees it half way through a day.
    ///
    /// The days come in the same order however they are paced (speed, pauses, a slow day), so the history is exactly what
    /// `hexzoom history` gives for the same world and seed. The simulation keeps a few things in statics (its dice, its logs), so
    /// only one LiveSim may run at a time: stop one before starting the next.
    /// </summary>
    public sealed partial class LiveSim
    {
        // Speeds, in days a second (a year is 360 days).
        public const double Slow = 72, Normal = 360, Fast = 1800, Max = double.PositiveInfinity;

        private const int PublishMilliseconds = 100;   // at most this often while days are quick
        private const int SliceMilliseconds = 40;      // longest the thread runs days before it looks at commands and the clock again
        private const double BacklogSeconds = 2.0;     // further behind than this, the clock gives up catching up

        private readonly HexWorld source;
        private volatile int seed;
        private readonly string dataDirectory;
        private string title;
        private readonly string loadFile;       // a saved history to carry on, or null for a new one
        private readonly Thread thread;
        private readonly ConcurrentQueue<Action> mailbox = new ConcurrentQueue<Action>();
        private readonly AutoResetEvent wake = new AutoResetEvent(false);

        private volatile bool stopping;
        private volatile bool saveOnStop;
        private volatile bool paused;
        private long speedBits = BitConverter.DoubleToInt64Bits(Normal);
        private int pauseAtDay;
        private volatile SimSnapshot latest;
        private volatile string status = "Starting";
        private volatile string error;
        private volatile int stateValue = (int)LiveState.Starting;
        private int acknowledged;
        private volatile int watched = -1;
        private volatile PanelQuery query;      // what the panels have open, or null
        private long actualBits;

        // Owned by the thread.
        private PlanetWorld planet;
        private PlanetHistory.HistoryRun run;
        private List<RaceManager> races;
        private int day;
        private int version;
        private HistorySession session;        // the history itself; its Events are all that has happened
        private Chronicle chronicle;
        private volatile int pauseOn;           // a bit for each EventCategory
        private SimEvent pausedFor;
        private SimSnapshot last;
        private int reportedFor = -1;   // the watched hex the last snapshot answered
        private PanelQuery answered;    // the query the last snapshot answered
        private PanelReader panels;
        private ulong townSignature = ulong.MaxValue;
        private int ownerVersion, roadVersion, folkVersion;
        private ulong folkSignature = ulong.MaxValue;
        private Worked[] worked = Array.Empty<Worked>();
        private int workedMonth = -1;

        /// <param name="source">A world of this class's own: it must not be changed afterwards (the game passes a copy).</param>
        /// <param name="title">What the timeline report is headed, as `hexzoom history` heads it: "world.json seed 1".</param>
        public LiveSim(HexWorld source, int seed, string dataDirectory, string title = null, bool startPaused = false, double speed = Normal,
            string loadFile = null)
        {
            this.loadFile = loadFile;
            this.source = source;
            this.seed = seed;
            this.dataDirectory = dataDirectory;
            this.title = title ?? $"seed {seed}";
            paused = startPaused;
            Speed = speed;
            thread = new Thread(Run) { IsBackground = true, Name = "Simulation" };
        }

        // ---- What the game asks of it ----

        public int Seed => seed;
        /// <summary>The save being carried on, or null for a new history.</summary>
        public string LoadFile => loadFile;
        /// <summary>After a failed start: what was wrong with the save.</summary>
        public SaveProblem Problem { get; private set; }
        public LiveState State => (LiveState)stateValue;
        /// <summary>What it is doing while it starts ("Making the planet...", "Making the races...") and "Running" after.</summary>
        public string Status => status;
        /// <summary>Why it failed, in full; null while it hasn't.</summary>
        public string Error => error;
        /// <summary>The newest snapshot, or null before the first.</summary>
        public SimSnapshot Latest => latest;
        public bool Paused { get => paused; set { if (!value) pausedFor = null; paused = value; wake.Set(); } }

        /// <summary>
        /// The kinds of event to pause on, a bit for each EventCategory (0: none). The history halts after the very day of one, and
        /// SimSnapshot.PausedFor says which it was.
        /// </summary>
        public int PauseOn { get => pauseOn; set => pauseOn = value; }
        /// <summary>Days a second wanted; Max runs as fast as it can.</summary>
        public double Speed
        {
            get => BitConverter.Int64BitsToDouble(Interlocked.Read(ref speedBits));
            set { Interlocked.Exchange(ref speedBits, BitConverter.DoubleToInt64Bits(value)); wake.Set(); }
        }
        /// <summary>Days a second it is really getting through, over the last second or so.</summary>
        public double ActualSpeed => BitConverter.Int64BitsToDouble(Interlocked.Read(ref actualBits));
        /// <summary>Pauses itself on reaching this day (0: never). For tests and for "run to".</summary>
        public int PauseAtDay { get => Volatile.Read(ref pauseAtDay); set { Volatile.Write(ref pauseAtDay, value); wake.Set(); } }

        public void Start() => thread.Start();

        /// <summary>Stops the thread after the day it is in (a day can take up to a second late in a history). True if it stopped in time.</summary>
        public bool Stop(int waitMilliseconds = 5000, bool save = false)
        {
            saveOnStop = save;
            stopping = true;
            wake.Set();
            if (!thread.IsAlive) return true;
            return thread.Join(waitMilliseconds);
        }

        /// <summary>
        /// Asks for a report on a level 3 hex (-1: none) in every snapshot from now on. The simulation's thread writes it between two
        /// days, also while it is paused; the game reads it from the snapshot and never waits.
        /// </summary>
        public void Watch(int tile) { watched = tile; wake.Set(); }

        /// <summary>
        /// What the panels have open (null: nothing). Snapshots from now on carry the answers (SimSnapshot.Panels), written between two
        /// days, also while paused. The query must not be changed after it is handed over: ask with a new one instead.
        /// </summary>
        public void Ask(PanelQuery wanted) { query = wanted; wake.Set(); }

        /// <summary>Says the reader has all events up to this number, so later snapshots leave them out.</summary>
        public void Acknowledge(int seq) { int seen; do { seen = Volatile.Read(ref acknowledged); } while (seq > seen && Interlocked.CompareExchange(ref acknowledged, seq, seen) != seen); }

        /// <summary>Runs something on the simulation's thread between two days, without waiting. If it throws, the simulation stops with that error (for tests).</summary>
        public void Post(Action work) { mailbox.Enqueue(work); wake.Set(); }

        /// <summary>Runs something on the simulation's thread between two days, and waits for its answer. Only for when the simulation is paused or the answer is needed.</summary>
        public T Invoke<T>(Func<PlanetHistory.HistoryRun, T> work, int waitMilliseconds = 60000)
        {
            if (State != LiveState.Running) throw new InvalidOperationException("The simulation isn't running.");
            T answer = default;
            Exception failure = null;
            using (var done = new ManualResetEventSlim())
            {
                mailbox.Enqueue(() => { try { answer = work(run); } catch (Exception e) { failure = e; } finally { done.Set(); } });
                wake.Set();
                if (!done.Wait(waitMilliseconds)) throw new TimeoutException("The simulation didn't answer in time.");
            }
            if (failure != null) throw new InvalidOperationException(failure.Message, failure);
            return answer;
        }

        /// <summary>Waits until a snapshot at or after this day exists (or the time runs out); returns it, or null.</summary>
        public SimSnapshot WaitForDay(int atLeast, int waitMilliseconds)
        {
            var watch = Stopwatch.StartNew();
            while (watch.ElapsedMilliseconds < waitMilliseconds)
            {
                SimSnapshot s = latest;
                if (s != null && s.Day >= atLeast) return s;
                if (State == LiveState.Failed || State == LiveState.Stopped) return null;
                Thread.Sleep(2);
            }
            return null;
        }

        /// <summary>Writes the timeline files as `hexzoom history` does, so two histories can be compared byte for byte. Runs between days.</summary>
        public void WriteTimeline(string folder) => Invoke(r =>
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "timeline.txt"), TimelineReport.Render(r.Recorder, new TimelineReport.Options { Title = title }));
            File.WriteAllText(Path.Combine(folder, "timeline.csv"), TimelineReport.Csv(r.Recorder));
            File.WriteAllText(Path.Combine(folder, "timeline-events.csv"), TimelineReport.EventsCsv(r.Recorder));
            return true;
        });

        // ---- The thread ----

        private void Run()
        {
            try
            {
                if (loadFile == null)
                {
                    status = "Making the planet...";
                    var made = new PlanetWorld(source);
                    if (stopping) return;
                    status = "Making the races...";
                    session = HistorySession.Start(made, seed, dataDirectory, title);
                }
                else
                {
                    status = "Loading the history...";
                    session = HistorySession.Load(loadFile, source, dataDirectory, out _);
                    seed = session.Seed;
                    title = session.Title;
                }
                planet = session.Planet;
                run = session.Run;
                races = session.Races;
                chronicle = session.Chronicle;
                panels = new PanelReader(run, races);
                day = session.Day;
                savedDay = day;
                status = "Running";
                stateValue = (int)LiveState.Running;
                Publish();
                Loop();
                while (mailbox.TryDequeue(out Action work)) work();
                if (saveOnStop) SaveOnLeaving();
                writing.Wait();
            }
            catch (Exception e)
            {
                Problem = (e as SaveException)?.Problem ?? SaveProblem.Other;
                error = e.ToString();
                status = "Stopped: " + e.Message;
                stateValue = (int)LiveState.Failed;
                paused = true;
                return;
            }
            stateValue = (int)LiveState.Stopped;
            status = "Stopped";
        }

        private void Loop()
        {
            var clock = Stopwatch.StartNew();
            double lastSeconds = clock.Elapsed.TotalSeconds;
            double target = day;
            long lastPublish = clock.ElapsedMilliseconds;
            long windowStart = lastPublish;
            int windowDays = 0;
            bool waitedForSpeed = false;
            while (!stopping)
            {
                while (mailbox.TryDequeue(out Action work)) work();

                double now = clock.Elapsed.TotalSeconds;
                double delta = now - lastSeconds;
                lastSeconds = now;
                double speed = Speed;
                int stopAt = PauseAtDay;
                bool halted = paused || (stopAt > 0 && day >= stopAt);
                int ran = 0;
                if (halted) target = day;
                else
                {
                    target = double.IsPositiveInfinity(speed) ? day + 1_000_000 : target + delta * speed;
                    // Too far behind (a heavy stretch of history): give up the backlog, as the old clock did, so a pause or a slower
                    // speed takes hold at once and years simply pass more slowly.
                    if (!double.IsPositiveInfinity(speed) && target - day > speed * BacklogSeconds) target = day;
                    long sliceStart = clock.ElapsedMilliseconds;
                    while (day < (int)Math.Floor(target) && !stopping && (stopAt <= 0 || day < stopAt))
                    {
                        run.Clock.AdvanceOneDay();
                        day++;
                        ran++;
                        bool halt = Chronicled();
                        AutosaveIfDue();
                        if (halt) break;
                        if (clock.ElapsedMilliseconds - sliceStart > SliceMilliseconds) break;
                    }
                }
                windowDays += ran;

                long ms = clock.ElapsedMilliseconds;
                if (ms - windowStart >= 1000)
                {
                    double actual = windowDays * 1000.0 / (ms - windowStart);
                    Interlocked.Exchange(ref actualBits, BitConverter.DoubleToInt64Bits(actual));
                    windowStart = ms; windowDays = 0;
                }
                bool asked = last != null && (watched != reportedFor || !ReferenceEquals(query, answered));
                bool changed = last == null || last.Day != day || asked || halted && panels.Behind;
                // After a day that took long, or when nothing is left to run, the picture is shown at once.
                if (changed && (asked || ms - lastPublish >= PublishMilliseconds || ran == 0))
                {
                    Publish(halted);
                    lastPublish = clock.ElapsedMilliseconds;
                }
                if (ran == 0)
                {
                    if (halted) { Interlocked.Exchange(ref actualBits, 0); windowStart = ms; windowDays = 0; }
                    waitedForSpeed = wake.WaitOne(halted ? 50 : 4);
                }
            }
            _ = waitedForSpeed;
        }

        // Writes down what the day brought. True if it was of a kind to pause on: the history halts here, between two days.
        private bool Chronicled()
        {
            List<SimEvent> events = session.Events;
            int before = events.Count;
            chronicle.Observe(day);
            int kinds = pauseOn;
            for (int i = before; kinds != 0 && i < events.Count; i++)
                if ((kinds & (1 << (int)events[i].Category)) != 0)
                {
                    pausedFor = events[i];
                    paused = true;
                    return true;
                }
            return false;
        }

        // ---- Snapshots ----

        private void Publish(bool still = false)
        {
            var towns = new List<TownInfo>();
            var ruins = new List<TownInfo>();
            var raceTotals = new List<RaceTotals>(races.Count);
            int people = 0;
            for (int i = 0; i < races.Count; i++)
            {
                RaceManager r = races[i];
                var census = Settlements.Census(r);
                var all = r.buildingManager.AllTowns;
                foreach (Town t in all)
                {
                    int living = census.TryGetValue(t, out int p) ? p : 0;
                    towns.Add(new TownInfo
                    {
                        Tile = t.Location.y * HexGrid.Row + t.Location.x, Race = i, Level = Math.Clamp(t.TownLevel, 1, 5), Name = t.Name,
                        People = living,
                        Capacity = (int)Settlements.Capacity(t), Limit = Settlements.Limit(t), FoundedYear = t.FoundedYear, FoundedFor = t.FoundedFor,
                        Story = t.FoundingStory, Capital = r.Capital == t, Built = Landmarks(t), Fallen = Decayed(t, living),
                    });
                }
                // What has been abandoned is drawn for as long as the simulation keeps it (only reading).
                foreach (Town t in r.buildingManager.Ruins)
                    ruins.Add(new TownInfo
                    {
                        Tile = t.Location.y * HexGrid.Row + t.Location.x, Race = i, Level = RuinSize(t), Name = t.Name, FoundedYear = t.FoundedYear,
                        Built = Landmarks(t) & ~1024, Fallen = Sevenths(t.RuinedHouses, t.Houses.Count + t.RuinedHouses), Ruin = true,
                    });
                int count = r.aliveCharacters.Characters.Count;
                people += count;
                var track = run.Recorder.Tracks.FirstOrDefault(x => x.Source == r);
                raceTotals.Add(new RaceTotals
                {
                    Index = i, Name = r.raceProperties.RaceName, People = count, Settlements = all.Count, Techs = r.technology.Known.Count,
                    Era = r.technology.CurrentEraName, Contacts = r.technology.Contacts.Count, Extinct = track?.ExtinctYear != null,
                });
            }
            towns.Sort((a, b) => a.Tile.CompareTo(b.Tile));
            // Of two ruins on a hex, the later one; a stable sort keeps the races' and their ruins' order.
            ruins = ruins.OrderBy(t => t.Tile).ToList();

            // The big arrays are made again only when they changed.
            ulong signature = 1469598103934665603UL;
            foreach (TownInfo t in towns) signature = (signature ^ (ulong)(t.Tile * 64 + t.Level * 8 + t.Race)) * 1099511628211UL;
            byte[] owner = last?.Owner;
            if (owner == null || signature != townSignature)
            {
                owner = Claims.Compute(planet, towns);
                townSignature = signature;
                ownerVersion++;
            }
            byte[] roads = ReadRoads(last?.Roads, out bool roadsChanged);
            if (roadsChanged) roadVersion++;

            Dictionary<int, byte> paths = ReadPaths(out Dictionary<int, byte> faded);

            // The shader's picture of all this, made again only when something in it changed.
            int[] classes = races.Select(RoadClass).ToArray();
            ulong folkSig = townSignature * 31 + (ulong)roadVersion;
            foreach (int c in classes) folkSig = folkSig * 7 + (ulong)c;
            // The hunting grounds that are thinned or have nothing left on them (only reading).
            var huntedOut = new List<int>();
            var thinned = new List<int>();
            foreach (TileStock s in run.GameManager.Land.Tiles.Values)
            {
                if (s.Animals == 0 || s.GameFull <= 0) continue;
                if (s.Game <= 0) huntedOut.Add(planet.Grid.Index(s.X, s.Y));
                else if (Land.Abundance(s) < 1f) thinned.Add(planet.Grid.Index(s.X, s.Y));
            }
            // The roads and footpaths over the small hexes, whatever order they are kept in.
            ulong lines = 0;
            foreach (var pair in run.GameManager.smallRoads) lines += Names.Mix((ulong)pair.Key * 128 + pair.Value);
            foreach (var pair in paths) lines += Names.Mix((ulong)pair.Key * 128 + pair.Value + 64);
            foreach (var pair in faded) lines += Names.Mix((ulong)pair.Key * 256 + pair.Value + (1UL << 40));
            folkSig = folkSig * 1099511628211UL + lines;
            huntedOut.Sort();
            thinned.Sort();
            foreach (int n in huntedOut) folkSig = folkSig * 1099511628211UL + (ulong)n;
            folkSig = folkSig * 31 + (ulong)thinned.Count;
            foreach (int n in thinned) folkSig = folkSig * 1099511628211UL + (ulong)n;
            // What a settlement has built, and how many small hexes its people fill.
            foreach (TownInfo t in towns)
                folkSig = folkSig * 1099511628211UL + (ulong)(t.Built | t.Fallen << 11 | FolkMap.Spread(t.Level, t.People) << 14 | (t.Capital ? 1 << 18 : 0));
            foreach (TownInfo t in ruins)
                folkSig = folkSig * 1099511628211UL + (ulong)t.Tile * 1048576UL + (ulong)(t.Built | t.Fallen << 11 | t.Level << 14);
            // What the land is used for follows the workers, looked at once a month so that the picture isn't made again every day (only reading).
            if (workedMonth != day / 30)
            {
                workedMonth = day / 30;
                worked = ReadWorked(owner);
            }
            foreach (Worked w in worked)
            {
                folkSig = folkSig * 1099511628211UL + (ulong)(w.Tile * 8 + w.Soil * 2 + (w.Irrigated ? 1 : 0));
                folkSig = folkSig * 1099511628211UL + w.Herd;
                foreach (BuiltLand built in new[] { w.Field, w.Pasture, w.Camp, w.Logging, w.Mine, w.Quarry, w.Fishing, w.Orchard, w.Racks })
                {
                    folkSig = folkSig * 1099511628211UL + (ulong)(built.Count * 8 + (int)built.Use);
                    for (int i = 0; i < built.Count; i++) folkSig = folkSig * 1099511628211UL + (ulong)built.Slots[i];
                }
            }
            FolkMap folk = last?.Folk;
            if (folk == null || folkSig != folkSignature)
            {
                folk = FolkMap.Build(planet, towns, owner, roads, classes, huntedOut, thinned, worked, ruins, run.GameManager.smallRoads, paths, faded);
                folkSignature = folkSig;
                folkVersion++;
            }

            // What the reader hasn't said it has: after loading, that is everything.
            int ack = Volatile.Read(ref acknowledged);
            List<SimEvent> happened = session.Events;
            int unread = happened.Count;
            while (unread > 0 && happened[unread - 1].Seq > ack) unread--;

            int watching = reportedFor = watched;
            TileReport report = watching >= 0 && watching < planet.Grid.Count ? TileReport.Read(run, races, watching) : null;

            PanelQuery wanted = answered = query;

            var snapshot = new SimSnapshot
            {
                Panels = panels.Read(wanted, day, still),
                Report = report,
                Version = ++version, Day = day, People = people, Races = raceTotals, Towns = towns, Ruins = ruins, Owner = owner, OwnerVersion = ownerVersion,
                Roads = roads, RoadVersion = roadVersion, Folk = folk, FolkVersion = folkVersion, Travellers = TravellersToday(), Events = happened.GetRange(unread, happened.Count - unread).ToArray(), PausedFor = paused ? pausedFor : null,
            };
            last = snapshot;
            latest = snapshot;
        }

        /// <summary>What a settlement has finished, as TownInfo.Built (only reading).</summary>
        private static int Landmarks(Town town)
        {
            int walls = town.Has("warded_walls") ? 3 : town.Has("stone_walls") ? 2 : town.Has("palisade") ? 1 : 0;
            int dock = town.Has("harbour") ? 2 : town.Has("landing") ? 1 : 0;
            bool raising = town.IsBuilding("palisade") || town.IsBuilding("stone_walls") || town.IsBuilding("warded_walls");
            return walls | (town.Has("marketplace") || town.Has("trading_post") ? 4 : 0) | (town.Has("temple") ? 8 : 0)
                | (town.Has("castle") ? 16 : 0) | (town.Has("mill") ? 32 : 0) | (town.Has("granary") ? 64 : 0) | (town.Has("well") ? 128 : 0)
                | dock << 8 | (raising ? 1024 : 0);
        }

        /// <summary>
        /// How much of a lived-in settlement to draw as ruins: none unless it is declining (failing, or stood empty after having
        /// had people), and then its empty and fallen houses, at least two sevenths and never the whole place (only reading).
        /// </summary>
        private static int Decayed(Town town, int people)
        {
            if (!LifeCycle.Failing(town) && !(people == 0 && town.Peopled)) return 0;
            return Math.Clamp(Sevenths(town.UnoccupiedHouse.Count + town.RuinedHouses, town.Houses.Count + town.RuinedHouses), 2, 6);
        }

        private static int Sevenths(int part, int all) => all <= 0 ? 0 : Math.Clamp((14 * part + all) / (2 * all), 0, 7);

        /// <summary>The size a ruin is drawn at, from the houses it had: nobody is left to name it by.</summary>
        private static int RuinSize(Town town)
        {
            int houses = town.Houses.Count + town.RuinedHouses;
            return houses < 6 ? 1 : houses < 28 ? 2 : houses < 110 ? 3 : houses < 450 ? 4 : 5;
        }

        /// <summary>
        /// Every level 3 hex with built land. All of it is read from the built sites alone, whoever works them today.
        /// </summary>
        private Worked[] ReadWorked(byte[] owner)
        {
            // The sites are on the land, not with a race, so abandoned ones show too.
            var sites = new SortedDictionary<int, TileStock>();
            foreach (TileStock stock in run.GameManager.Land.Tiles.Values)
            {
                if (!stock.AnyBuilt) continue;
                sites[planet.Grid.Index(stock.X, stock.Y)] = stock;
            }

            TimeCounter clock = races.Count > 0 ? races[0].timeCounter : null;
            var found = new List<Worked>(sites.Count);
            foreach (var (tile, stock) in sites)
            {
                // A field is a farm once farmers have held it (before that, a gatherers' camp), whoever claims the tile now.
                RaceManager race = owner[tile] > 0 ? races[owner[tile] - 1] : null;
                bool farms = stock.Field.Farmed || race?.technology?.Knows("agriculture") == true;
                bool irrigated = farms && stock.Field.Capacity > 0 && race?.technology?.Knows("irrigation") == true;
                int band = stock.Field.Peak > 0 ? SoilBand(stock) : 0;
                found.Add(new Worked(tile,
                    new BuiltLand(farms ? Use.Farm : Use.Camp, SlotStates(stock, stock.Field, clock)),
                    new BuiltLand(Use.Pasture, SlotStates(stock, stock.Pasture, clock)),
                    new BuiltLand(Use.Camp, SlotStates(stock, stock.Camp, clock)),
                    new BuiltLand(Use.Logging, SlotStates(stock, stock.Logging, clock)),
                    new BuiltLand(Use.Mine, SlotStates(stock, stock.Mine.Peak > 0 ? stock.Mine : stock.GoldMine, clock)),
                    new BuiltLand(Use.Quarry, SlotStates(stock, stock.Quarry, clock)),
                    new BuiltLand(Use.Fishing, SlotStates(stock, stock.Fishing, clock)),
                    new BuiltLand(Use.Orchard, SlotStates(stock, stock.Orchard, clock)),
                    new BuiltLand(Use.Racks, SlotStates(stock, stock.Racks, clock)),
                    irrigated, band, HerdByte(stock)));
            }
            return found.ToArray();
        }


        // What the picture is told of a pasture's herd: the wild animal it looks like in bits 0-4 and, in bits 5-7, how many to
        // draw on each of its small hexes (0 to 5, by how full its slots are). 0 where no herd grazes.
        private byte HerdByte(TileStock stock)
        {
            Site site = stock.Pasture;
            // Fields with no pasture of their own: the herd next door is out on the fallow, one or two to a small hex.
            bool visiting = site.Peak == 0;
            if (visiting)
            {
                if (!stock.Field.Standing) return 0;
                site = planet.Grid.Neighbours(stock.X, stock.Y).Select(t => run.GameManager.Land.At(t.x, t.y)?.Pasture)
                    .Where(p => p != null && p.Standing && p.Herd.Stubble > 0 && p.Herd.Animals > 1).OrderByDescending(p => p.Herd.Animals).FirstOrDefault();
                if (site == null) return 0;
            }
            Animal looks = site.Herd.Species switch
            {
                HerdSpecies.Sheep => Animal.WildSheep, HerdSpecies.Pigs => Animal.WildBoar, HerdSpecies.Horses => Animal.WildHorse, _ => Animal.WildCattle,
            };
            int beasts = site.Herd.Animals == 0 || site.Capacity == 0 ? 0
                : Math.Clamp((int)Math.Ceiling(site.Herd.Animals * 5.0 / Herds.Room(site)), 1, 5);
            if (visiting) beasts = beasts > 2 ? 2 : 1;
            return (byte)((int)looks | beasts << 5);
        }

        // The picture's three bands of soil, by how much of the tile's own strength is left: 1 tired, 2 middling, 3 rich.
        private const double RichSoil = 0.85, MiddlingSoil = 0.6;

        private static int SoilBand(TileStock stock)
        {
            double left = stock.SoilFull > 0 ? stock.Soil / stock.SoilFull : 0;
            return left >= RichSoil ? 3 : left >= MiddlingSoil ? 2 : 1;
        }

        /// <summary>
        /// The state of every slot of a site: the standing ones, which may be resting (fields), neglected or, the newest, without
        /// a crop yet, and above them those let go to scrub or young forest. Wild land has no slots.
        /// </summary>
        private static LandState[] SlotStates(TileStock stock, Site site, TimeCounter clock)
        {
            var slots = new LandState[Math.Max(site.Capacity, site.Peak)];
            bool sown = site.NewSlots > 0 && clock != null && site.Maturity(clock.currentYear, Sites.MonthOfYear(clock)) <= 0f;
            for (int i = 0; i < slots.Length; i++)
            {
                SlotState state = global::Sites.StateOf(stock, site, i);
                slots[i] = state == SlotState.Young ? LandState.YoungForest
                    : state == SlotState.Scrub ? LandState.Scrub
                    : site.Rests(i) ? LandState.Fallow
                    : state == SlotState.Neglected ? LandState.Neglected
                    : sown && i >= site.Capacity - site.NewSlots ? LandState.Sown : LandState.Standing;
            }
            return slots;
        }

        /// <summary>How good a race's roads are: a trail (0), a cart road after the wheel (1), a paved road (2), a trade route (3).</summary>
        private static int RoadClass(RaceManager race)
        {
            var tech = race.technology;
            return tech == null ? 0 : tech.Knows("trade_routes") ? 3 : tech.Knows("roads") ? 2 : tech.Knows("the_wheel") ? 1 : 0;
        }

        private byte[] ReadRoads(byte[] before, out bool changed)
        {
            TileLayer<byte> links = run.GameManager.roadLinks;
            var now = new byte[links.Count];
            int i = 0;
            foreach (byte b in links) now[i++] = b;
            changed = before == null || !now.AsSpan().SequenceEqual(before);
            return changed ? now : before;
        }

        // The footpaths in the land, as the sides of small hexes they leave by; and in faded how overgrown the footpaths (high
        // four bits) and the roads (low four) of a small hex are, 0 for as good as new (only reading).
        private Dictionary<int, byte> ReadPaths(out Dictionary<int, byte> faded)
        {
            GameManager game = run.GameManager;
            var path = new Dictionary<int, int>(); // the freshest of a hex's footpaths, in months idle
            foreach (Trail trail in game.trails.Values)
                foreach (int cell in trail.Way)
                    if (!path.TryGetValue(cell, out int idle) || trail.Idle < idle) path[cell] = trail.Idle;
            var road = new Dictionary<int, int>(); // and of its road steps, in years idle
            foreach (var pair in game.smallRoads)
                for (int side = 0; side < 6; side++)
                {
                    if ((pair.Value & 1 << side) == 0) continue;
                    int edge = Ways.Edge(game.small, pair.Key, game.small.Neighbours[pair.Key * 6 + side]);
                    int idle = game.roadIdle.GetValueOrDefault(edge);
                    if (!road.TryGetValue(pair.Key, out int best) || idle < best) road[pair.Key] = idle;
                }
            faded = new Dictionary<int, byte>();
            foreach (var pair in path)
                if (pair.Value > 0) faded[pair.Key] = (byte)(Math.Min(15, pair.Value * 16 / Ways.TrailMonths) << 4);
            foreach (var pair in road)
                if (pair.Value > 0) faded[pair.Key] = (byte)(faded.GetValueOrDefault(pair.Key) | Math.Min(15, pair.Value * 16 / Ways.RoadYears));
            return new Dictionary<int, byte>(game.smallTrails);
        }

        private List<Traveller> TravellersToday()
        {
            var list = new List<Traveller>();
            var seen = new HashSet<(int, int, TravellerKind)>(); // people walking together are one dot
            IGrid grid = planet.Grid;
            int today = day;
            for (int i = 0; i < races.Count; i++)
            {
                RaceManager r = races[i];
                foreach (Expedition e in r.explorationManager?.expeditionManager?.expeditions ?? new List<Expedition>())
                    list.Add(new Traveller { Tile = grid.Index(e.X, e.Y), Race = i, Kind = TravellerKind.Scouts });
                foreach (SupplyRun s in r.buildingManager.SupplyRuns)
                {
                    var (x, y) = s.Position(today, r);
                    list.Add(new Traveller { Tile = grid.Index(x, y), Race = i, Kind = TravellerKind.Porters });
                }
                if (r.market != null)
                    foreach (Caravan c in r.market.Caravans)
                    {
                        var (x, y) = c.Position(today, grid);
                        list.Add(new Traveller { Tile = grid.Index(x, y), Race = i, Kind = TravellerKind.Carriers });
                    }
                foreach (Whereabouts w in r.travel.Away.Values)
                    if (w.OnTheWay)
                    {
                        var (x, y) = w.Position(today, grid);
                        if (seen.Add((grid.Index(x, y), i, TravellerKind.Walkers))) list.Add(new Traveller { Tile = grid.Index(x, y), Race = i, Kind = TravellerKind.Walkers });
                    }
            }
            return list;
        }
    }
}
