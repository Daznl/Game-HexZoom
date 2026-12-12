using System;
using System.Collections.Generic;
using Godot;
using HexZoom;
using SimPlanet;
using GArray = Godot.Collections.Array;
using GDictionary = Godot.Collections.Dictionary;

/// <summary>
/// The game's way to the race simulation (sim/Planet/LiveSim.cs), which runs on its own thread. The game never reads live simulation
/// data: Poll() takes the newest finished snapshot, and everything this gives is from that one snapshot. Only the main thread calls
/// this. The simulation keeps a few things in statics, so only one history runs at a time: Begin() stops the one before.
/// </summary>
public partial class SimHost : RefCounted
{
    // Days a second for each speed button: slow is a year in 5 seconds, normal a year a second, fast five years a second.
    private static readonly double[] Speeds = { LiveSim.Slow, LiveSim.Normal, LiveSim.Fast, LiveSim.Max };
    private static readonly string[] SpeedNames = { "Slow", "Normal", "Fast", "Max" };

    private LiveSim? _sim;
    private SimSnapshot? _seen;
    private int _seenEvent;
    private readonly List<SimEvent> _log = new List<SimEvent>();   // everything that has happened in this history
    private int _taken;
    private int _pauseOn;
    private int _speed = 1;

    // ---- Starting and stopping ----

    /// <summary>
    /// Starts a new history on a copy of the world as it is now (painting after this doesn't reach the simulation). The planet and the
    /// races are made on the simulation's thread, so this returns at once and Status says how far it has got. Stops the last history first.
    /// </summary>
    public void Begin(WorldBridge world, int seed, string title)
    {
        End();
        HexWorld copy = world.CopyOfWorld();
        _speed = 1;
        Generation++;
        _sim = new LiveSim(copy, seed, PlanetHistory.FindData(), title, startPaused: false, speed: Speeds[_speed]);
        _sim.PauseOn = _pauseOn;
        _sim.Start();
    }

    /// <summary>Stops the simulation after the day it is in. Safe to call at any time, also with nothing running.</summary>
    public void End()
    {
        LiveSim? sim = _sim;
        _sim = null;
        _seen = null;
        _seenEvent = 0;
        _log.Clear();
        _taken = 0;
        Generation++;
        if (sim != null && !sim.Stop(8000)) GD.PushWarning("The simulation took too long to stop.");
    }

    // ---- The panels (godot/panels) ----

    /// <summary>Goes up when a history starts or stops: what was open belonged to the one before.</summary>
    public int Generation { get; private set; }

    /// <summary>The snapshot everything here answers from, or null.</summary>
    public SimSnapshot? Seen => _seen;

    /// <summary>What the panels have open (null: nothing). See LiveSim.Ask.</summary>
    public void Ask(PanelQuery? query) => _sim?.Ask(query!);

    // ---- State: 0 nothing, 1 starting, 2 running, 3 failed ----

    public int StateCode => _sim == null ? 0 : _sim.State switch
    {
        LiveState.Starting => 1,
        LiveState.Running => 2,
        LiveState.Failed => 3,
        _ => 0,
    };

    /// <summary>"Making the planet...", "Making the races...", "Running", or why it stopped.</summary>
    public string Status => _sim?.Status ?? "";

    /// <summary>The whole error, with where it happened, if it failed.</summary>
    public string Error => _sim?.Error ?? "";

    public int Seed => _sim?.Seed ?? 0;

    // ---- The clock ----

    public bool Paused
    {
        get => _sim?.Paused ?? false;
        set { if (_sim != null) _sim.Paused = value; }
    }

    /// <summary>0 slow, 1 normal, 2 fast, 3 max.</summary>
    public int SpeedIndex
    {
        get => _speed;
        set
        {
            _speed = Math.Clamp(value, 0, Speeds.Length - 1);
            if (_sim != null) _sim.Speed = Speeds[_speed];
        }
    }

    public string SpeedName => SpeedNames[_speed];

    /// <summary>Years a second it is really getting through (less than asked for when the history is heavy).</summary>
    public double YearsPerSecond => (_sim?.ActualSpeed ?? 0) / 360.0;

    /// <summary>Years a second asked for, or -1 for max.</summary>
    public double WantedYearsPerSecond => double.IsPositiveInfinity(Speeds[_speed]) ? -1 : Speeds[_speed] / 360.0;

    /// <summary>Runs on until the first day of this year, then pauses (0: no limit).</summary>
    public void PauseAtYear(int year)
    {
        if (_sim != null) _sim.PauseAtDay = year * 360;
    }

    // ---- The snapshot ----

    /// <summary>Takes the newest snapshot. True if it is a new one, so the screen should look at what it has.</summary>
    public bool Poll()
    {
        SimSnapshot? now = _sim?.Latest;
        if (now == null || ReferenceEquals(now, _seen)) return false;
        _seen = now;
        foreach (SimEvent e in now.Events)
        {
            if (e.Seq <= _seenEvent) continue;
            _seenEvent = e.Seq;
            _log.Add(e);
        }
        _sim!.Acknowledge(_seenEvent);
        return true;
    }

    public bool HasSnapshot => _seen != null;
    public int Day => _seen?.Day ?? 0;
    public int Year => _seen?.Year ?? 0;
    public int Season => _seen?.Season ?? 0;
    public string SeasonName => _seen?.SeasonName ?? "";
    public int People => _seen?.People ?? 0;
    public int SettlementCount => _seen?.Towns.Count ?? 0;
    public int Version => _seen?.Version ?? 0;
    /// <summary>Goes up when the owner map is a new array, so a reader copies it only then.</summary>
    public int OwnerVersion => _seen?.OwnerVersion ?? 0;
    public int RoadVersion => _seen?.RoadVersion ?? 0;
    public int TravellerCount => _seen?.Travellers.Count ?? 0;

    /// <summary>"Year 12, Spring"</summary>
    public string ClockText => _seen == null ? "" : $"Year {_seen.Year}, {_seen.SeasonName}";

    /// <summary>Goes up when the picture for the shader (FolkPixels) changed.</summary>
    public int FolkVersion => _seen?.FolkVersion ?? 0;
    /// <summary>The first row of each level's hexes in FolkPixels' texture: {level 1, level 2, level 3}.</summary>
    public int[] FolkRows() => _seen?.Folk is { } f ? new[] { f.RowLevel1, f.RowLevel2, f.RowLevel3 } : new[] { 0, 0, 0 };
    public int FolkHeight => _seen?.Folk?.Rows ?? 0;
    /// <summary>The history as a 2048 wide RGBA texture (see FolkMap in sim/Planet), a copy.</summary>
    public byte[] FolkPixels() => (byte[])(_seen?.Folk?.Pixels.Clone() ?? Array.Empty<byte>());

    /// <summary>The owner of every level 3 tile (race number + 1, 0 for nobody). A copy.</summary>
    public byte[] OwnerMap() => (byte[])(_seen?.Owner?.Clone() ?? Array.Empty<byte>());

    /// <summary>The roads leaving every level 3 tile, a bit for each side. A copy.</summary>
    public byte[] RoadMap() => (byte[])(_seen?.Roads?.Clone() ?? Array.Empty<byte>());

    /// <summary>Each race: {name, people, settlements, techs, era, contacts, extinct}, in the order of the colours.</summary>
    public GArray Races()
    {
        var list = new GArray();
        if (_seen == null) return list;
        foreach (RaceTotals r in _seen.Races)
            list.Add(new GDictionary
            {
                ["name"] = r.Name, ["people"] = r.People, ["settlements"] = r.Settlements, ["techs"] = r.Techs, ["era"] = r.Era,
                ["contacts"] = r.Contacts, ["extinct"] = r.Extinct,
            });
        return list;
    }

    /// <summary>Every settlement: {tile, race, size, people, capital, name}, by tile number.</summary>
    public GArray Towns()
    {
        var list = new GArray();
        if (_seen == null) return list;
        foreach (TownInfo t in _seen.Towns)
            list.Add(new GDictionary { ["tile"] = t.Tile, ["race"] = t.Race, ["size"] = t.Level, ["people"] = t.People, ["capital"] = t.Capital, ["name"] = t.Name });
        return list;
    }

    /// <summary>The settlement on a level 3 hex (its number), as {race, race_name, name, size, people, founded, for, story, capital}, or an empty dictionary.</summary>
    public GDictionary TownAt(int tile)
    {
        TownInfo? t = _seen?.TownAt(tile);
        if (t == null || _seen == null) return new GDictionary();
        return new GDictionary
        {
            ["race"] = t.Race, ["race_name"] = _seen.Races[t.Race].Name, ["name"] = t.Name, ["size"] = t.Level, ["people"] = t.People,
            ["founded"] = t.FoundedYear, ["for"] = t.FoundedFor ?? "", ["story"] = t.Story ?? "", ["capital"] = t.Capital,
        };
    }

    // ---- The inspector ----

    /// <summary>Asks for the latest about a level 3 hex in every snapshot from now on (-1: none). Returns at once.</summary>
    public void Watch(int tile) => _sim?.Watch(tile);

    /// <summary>
    /// What the newest snapshot says about the watched hex: {land, settlement} as lines of text, or an empty dictionary while the answer
    /// is not in yet (it comes with the next snapshot, between two days).
    /// </summary>
    public GDictionary Report(int tile)
    {
        TileReport? r = _seen?.Report;
        if (r == null || r.Tile != tile) return new GDictionary();
        return new GDictionary { ["land"] = ToArray(r.Land), ["settlement"] = ToArray(r.Settlement) };
    }

    private static string[] ToArray(IReadOnlyList<string> lines)
    {
        var array = new string[lines.Count];
        for (int i = 0; i < array.Length; i++) array[i] = lines[i];
        return array;
    }

    /// <summary>The settlements inside a level 1 or 2 hex, biggest first: {tile, race_name, name, size, people, capital}.</summary>
    public GArray TownsIn(int level, int number)
    {
        var list = new GArray();
        if (_seen == null) return list;
        int wide = level == 1 ? 49 : level == 2 ? 7 : 1;
        IReadOnlyList<TownInfo> towns = _seen.Towns; // by tile number, so those inside are next to each other
        int low = 0, high = towns.Count;
        while (low < high)
        {
            int middle = (low + high) / 2;
            if (towns[middle].Tile < number * wide) low = middle + 1; else high = middle;
        }
        var inside = new List<TownInfo>();
        for (int i = low; i < towns.Count && towns[i].Tile < (number + 1) * wide; i++) inside.Add(towns[i]);
        inside.Sort((a, b) => b.People != a.People ? b.People.CompareTo(a.People) : a.Tile.CompareTo(b.Tile));
        foreach (TownInfo t in inside)
            list.Add(new GDictionary
            {
                ["tile"] = t.Tile, ["race_name"] = _seen.Races[t.Race].Name, ["name"] = t.Name, ["size"] = t.Level,
                ["people"] = t.People, ["capital"] = t.Capital,
            });
        return list;
    }

    /// <summary>The name of the race whose land a level 3 hex is, or "" (from the same snapshot's borders).</summary>
    public string OwnerAt(int tile)
    {
        if (_seen?.Owner == null || tile < 0 || tile >= _seen.Owner.Length) return "";
        int owner = _seen.Owner[tile];
        return owner == 0 ? "" : _seen.Races[owner - 1].Name;
    }

    /// <summary>Races with anybody alive.</summary>
    public int RacesAlive
    {
        get
        {
            int alive = 0;
            if (_seen != null) foreach (RaceTotals r in _seen.Races) if (!r.Extinct && r.People > 0) alive++;
            return alive;
        }
    }

    // ---- What has happened ----

    /// <summary>Everything since the history began, oldest first.</summary>
    public IReadOnlyList<SimEvent> Log => _log;

    /// <summary>The kinds of event to halt on, a bit for each EventCategory. Kept for the next history too.</summary>
    public int PauseOn
    {
        get => _pauseOn;
        set { _pauseOn = value; if (_sim != null) _sim.PauseOn = value; }
    }

    private static GDictionary Told(SimEvent e) => new GDictionary
    {
        ["seq"] = e.Seq, ["year"] = e.Year, ["day"] = e.Day, ["race"] = e.Race, ["tile"] = e.Tile, ["text"] = e.Text, ["important"] = e.Important,
        ["category"] = (int)e.Category, ["kind"] = e.Kind.ToString(),
    };

    /// <summary>What happened since this was last asked: {seq, year, day, race, tile, text, important, category, kind}, oldest first.</summary>
    public GArray TakeEvents()
    {
        var list = new GArray();
        for (; _taken < _log.Count; _taken++) list.Add(Told(_log[_taken]));
        return list;
    }

    /// <summary>All of them, oldest first (for tests).</summary>
    public GArray Events()
    {
        var list = new GArray();
        foreach (SimEvent e in _log) list.Add(Told(e));
        return list;
    }

    /// <summary>The event the history is paused for, or an empty dictionary.</summary>
    public GDictionary PausedFor() => _seen?.PausedFor is SimEvent e ? Told(e) : new GDictionary();

    public Color RaceColour(int race) => Ui.RaceColour(race);

    // ---- For tests ----

    /// <summary>How long .NET has stopped everything to collect garbage, in all, in milliseconds.</summary>
    public double GcMilliseconds => GC.GetTotalPauseDuration().TotalMilliseconds;

    /// <summary>Makes the simulation's thread fail, to check that the game shows the error and carries on.</summary>
    public void CrashForTest() => _sim?.Post(() => throw new InvalidOperationException("a crash made for a test"));

    /// <summary>Writes the timeline files as `hexzoom history` does. Runs between two days on the simulation's thread.</summary>
    public bool WriteTimeline(string folder)
    {
        if (_sim == null) return false;
        _sim.WriteTimeline(folder);
        return true;
    }
}
