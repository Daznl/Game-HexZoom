using System;
using System.Collections.Generic;
using System.Diagnostics;
using Godot;
using HexZoom;
using GDictionary = Godot.Collections.Dictionary;

/// <summary>
/// The game's way into the .NET planet (dotnet/HexZoom.Core). It reads and writes the world file, makes the planet with
/// WorldMap and keeps what every level shows with ShownWorld. Everything comes out a whole level at a time, as packed
/// arrays, never a call per hex. hex_world.gd wraps it, so the rest of the game sees the same HexWorld as before.
/// Levels are numbered from 1, as in Core.
/// </summary>
public partial class WorldBridge : RefCounted
{
    public const int MaxLevels = 4, MaxRadius = 60, NewRadius = 30;
    public const int MaxHexes = 4000000; // on the deepest level. Fewer levels are shown if there would be more.

    private static readonly string[] BiomeNames = Enum.GetNames(typeof(Biome));
    private static readonly string[] AltitudeNames = Enum.GetNames(typeof(Altitude));
    private static readonly string[] HighLowNames = Enum.GetNames(typeof(HighLow));
    private static readonly string[] LandNames = Enum.GetNames(typeof(HexZoom.Land));

    /// <summary>The world file, as Godot names it (user:// works too).</summary>
    public string Path { get; set; } = "";
    /// <summary>The file as last read or written: Seed, Radius, Levels and Edits. Shared with GDScript, not copied.</summary>
    public GDictionary Data { get; private set; } = new GDictionary();
    /// <summary>Goes up each time a new planet is made (another seed, radius or levels), but not for edits.</summary>
    public int Generation { get; private set; }
    /// <summary>How long the last new planet took to make, in milliseconds.</summary>
    public int BuildMilliseconds { get; private set; }
    public int Seed => _world?.Seed ?? 0;
    public int Radius => _world?.Radius ?? 0;
    public int Levels => _shown?.Levels ?? 0;

    // ---- Watching a world being made: see MakingPainter ----

    /// <summary>Set before a Reload to have pictures taken of the world as it's made.</summary>
    public bool Record { get; set; }
    private readonly List<(byte[] Pixels, string Title)> _frames = new(); // added to on the loading thread
    internal void AddFrame(byte[] pixels, string title) { lock (_frames) _frames.Add((pixels, title)); }
    public int FrameCount() { lock (_frames) return _frames.Count; }
    public string FrameTitle(int i) { lock (_frames) return _frames[i].Title; }
    public Image FrameImage(int i)
    {
        lock (_frames) return Image.CreateFromData(MakingPainter.Width, MakingPainter.Height, false, Image.Format.Rgb8, _frames[i].Pixels);
    }
    public void ForgetFrames() { lock (_frames) _frames.Clear(); }

    private HexWorld? _world;
    private ShownWorld? _shown;
    private string _digest = "";
    private int _changedFrom = 1; // the shallowest level changed since TakeChangedFrom was last asked

    // ---- The file ----

    /// <summary>True if the file isn't what was last read or written.</summary>
    public bool FileChanged()
    {
        if (!FileAccess.FileExists(Path)) return false;
        string digest = FileAccess.GetMd5(Path);
        return digest != "" && digest != _digest;
    }

    /// <summary>
    /// Reads the file again if it has changed. Returns true if it had. Another seed, radius or number of levels makes a new
    /// planet (about a second at radius 30); otherwise only what's inside changed edits is worked out again.
    /// </summary>
    public bool Reload()
    {
        if (!FileChanged()) return false;
        string digest = FileAccess.GetMd5(Path);
        Variant parsed = Godot.Json.ParseString(FileAccess.GetFileAsString(Path));
        if (parsed.VariantType != Variant.Type.Dictionary) return false;
        GDictionary data = parsed.AsGodotDictionary();
        // JSON numbers arrive as decimals. Files without a radius are from when it was always 5.
        foreach (var (key, fallback) in new[] { ("Seed", 0), ("Radius", 5), ("Levels", 4) })
            data[key] = data.TryGetValue(key, out Variant value) && value.VariantType is Variant.Type.Float or Variant.Type.Int
                ? (int)value.AsDouble() : fallback;
        if (!data.TryGetValue("Edits", out Variant edits) || edits.VariantType != Variant.Type.Dictionary) data["Edits"] = new GDictionary();
        _digest = digest;
        Data = data;

        int seed = data["Seed"].AsInt32();
        int radius = Math.Clamp(data["Radius"].AsInt32(), 1, MaxRadius);
        int levels = Math.Clamp(data["Levels"].AsInt32(), 1, MaxLevels);
        int? Asked(string key) => data.TryGetValue(key, out Variant v) && v.VariantType is Variant.Type.Float or Variant.Type.Int
            ? (int)v.AsDouble() : null;
        int? plates = Asked("Plates"), continents = Asked("Continents");
        if (plates != null) data["Plates"] = plates.Value;
        if (continents != null) data["Continents"] = continents.Value;
        var planet = new Planet(radius);
        while (levels > 1 && planet.CountAt(levels) > MaxHexes) levels--;
        Dictionary<string, HexEdit> read = ReadEdits(data["Edits"].AsGodotDictionary());

        if (_world == null || _shown == null || _world.Seed != seed || _world.Radius != radius || _shown.Levels != levels
            || _world.Plates != plates || _world.Continents != continents)
        {
            var timer = Stopwatch.StartNew();
            var world = new HexWorld { Seed = seed, Radius = radius, Levels = levels, Plates = plates, Continents = continents, Edits = read };
            if (Record) world.MakeMap(new MakingPainter(world.Planet, this).Paint);
            _shown = new ShownWorld(world, levels);
            _world = world;
            BuildMilliseconds = (int)timer.ElapsedMilliseconds;
            Generation++;
            _changedFrom = 1;
            return true;
        }
        List<string> changed = ShownWorld.Differences(_world.Edits, read);
        _world.Edits = read;
        _changedFrom = Math.Min(_changedFrom, _shown.Update(changed));
        return true;
    }

    /// <summary>Writes the file: to a spare one first, then swapped in, so an interrupted save can't leave half a world.</summary>
    public bool Save()
    {
        string temporary = Path + ".tmp";
        using (FileAccess? file = FileAccess.Open(temporary, FileAccess.ModeFlags.Write))
        {
            if (file == null) return false;
            file.StoreString(Godot.Json.Stringify(Data, "  ", false));
        }
        if (DirAccess.RenameAbsolute(temporary, Path) != Error.Ok) return false;
        _digest = FileAccess.GetMd5(Path);
        return true;
    }

    /// <summary>Replaces a hex's edit and saves. An empty edit removes it. Anything changed in the file is picked up first.</summary>
    public bool SetEdit(string address, GDictionary edit)
    {
        Reload();
        if (_world == null || _shown == null) return false;
        GDictionary edits = Data["Edits"].AsGodotDictionary();
        if (edit.Count == 0)
        {
            edits.Remove(address);
            _world.Edits.Remove(address);
        }
        else
        {
            edits[address] = edit;
            _world.Edits[address] = ReadEdit(edit);
        }
        _changedFrom = Math.Min(_changedFrom, _shown.Update(new[] { address }));
        return Save();
    }

    /// <summary>Works everything out again from the edits. Only for checking that SetEdit's shortcut gives the same.</summary>
    public void UpdateAll()
    {
        _shown?.UpdateAll();
        _changedFrom = 1;
    }

    /// <summary>
    /// The shallowest level whose lands or tops have changed since this was last asked (more than Levels if none), so only
    /// those need copying again. An edit only changes its own level and those below it.
    /// </summary>
    public int TakeChangedFrom()
    {
        int from = _changedFrom;
        _changedFrom = MaxLevels + 1;
        return from;
    }

    private static Dictionary<string, HexEdit> ReadEdits(GDictionary edits)
    {
        var read = new Dictionary<string, HexEdit>();
        foreach (var (address, edit) in edits)
            if (edit.VariantType == Variant.Type.Dictionary) read[address.AsString()] = ReadEdit(edit.AsGodotDictionary());
        return read;
    }

    /// <summary>A name the game doesn't know counts as the first biome, altitude or high/low, as it always has; an unknown land is ignored.</summary>
    private static HexEdit ReadEdit(GDictionary edit)
    {
        int Find(string[] names, string key) => Math.Max(0, Array.IndexOf(names, edit[key].AsString()));
        var read = new HexEdit();
        if (edit.TryGetValue("Name", out Variant name)) read.Name = name.AsString();
        if (edit.TryGetValue("Note", out Variant note)) read.Note = note.AsString();
        if (edit.ContainsKey("Biome")) read.Biome = (Biome)Find(BiomeNames, "Biome");
        if (edit.ContainsKey("Altitude")) read.Altitude = (Altitude)Find(AltitudeNames, "Altitude");
        if (edit.ContainsKey("HighLow")) read.HighLow = (HighLow)Find(HighLowNames, "HighLow");
        if (edit.TryGetValue("Land", out Variant land) && Array.IndexOf(LandNames, land.AsString()) is var l && l >= 0) read.Land = (HexZoom.Land)l;
        return read;
    }

    /// <summary>
    /// A world of its own, the same planet with the same edits, for the simulation to build its planet from on its thread. Painting
    /// afterwards changes this world's edits and not the copy's. Call it from the main thread, with no reload running.
    /// </summary>
    public HexWorld CopyOfWorld()
    {
        HexWorld world = _world ?? throw new InvalidOperationException("No world is loaded.");
        return new HexWorld { Seed = world.Seed, Radius = world.Radius, Levels = world.Levels,
            Plates = world.Plates, Continents = world.Continents, Edits = new Dictionary<string, HexEdit>(world.Edits) };
    }

    // ---- Whole levels ----

    private ShownWorld Shown => _shown ?? throw new InvalidOperationException("No world is loaded.");
    private WorldMap Map => Shown.Map;

    /// <summary>Every hex's land on a level, as a Land number, after edits.</summary>
    public byte[] LandsOn(int level) => Shown.Lands[level];
    /// <summary>How many metres above the sea every hex's top is on a level, after edits.</summary>
    public int[] TopsOn(int level) => Shown.Tops[level];
    /// <summary>Each level's highest and lowest tops, from level 1.</summary>
    public int[] Tallest() => Shown.Tallest[1..];
    public int[] Lowest() => Shown.Lowest[1..];
    /// <summary>The highest top in and around each level 2 hex: see ShownWorld.Roofs.</summary>
    public int[] Roofs() => Shown.Roofs;
    /// <summary>Every hex's 6 neighbours on a level: hex n's are at 6n to 6n + 5, in direction order.</summary>
    public int[] NeighboursOn(int level) => Map.Neighbours[level];

    // What the generator made, before edits.
    public byte[] MadeLandsOn(int level) => Bytes(Map.Lands[level]);
    public int[] HeightsOn(int level) => Map.Heights[level];
    public int[] SurfacesOn(int level) => Map.Surfaces[level];
    public byte[] WatersOn(int level) => Bytes(Map.Waters[level]);
    public int[] TemperaturesOn(int level) => Map.Temperatures[level];
    public int[] RainsOn(int level) => Map.Rains[level];
    public byte[] RiversOn(int level) => Map.Rivers[level];
    public byte[] FlowsOn(int level) => Map.Flows[level];
    public byte[] OutletsOn(int level) => Map.Outlets[level];
    public byte[] ResourcesOn(int level) => Bytes(Map.Resources[level]);
    public byte[] ShoresOn(int level) => Map.Shores[level];
    /// <summary>Which way the waves travel over each level 3 hex and how big they are (see WorldMap.SwellPicture).</summary>
    public byte[] Swell() => Map.SwellPicture();
    /// <summary>The wild species on each level 3 hex, as bits (see Wildlife): none where water shows.</summary>
    public int[] Animals()
    {
        var animals = (int[])Map.Animals.Clone();
        for (int n = 0; n < animals.Length; n++)
            if (Shown.Lands[Wildlife.Level][n] <= (byte)HexZoom.Land.ShallowWater) animals[n] = 0;
        return animals;
    }

    /// <summary>
    /// The sea life of each level 3 hex: the fish there in bits 0-13 and a coral reef in bit 16 (see Sealife). None where
    /// painting has turned water to land or land to water, and a reef only where the shallows still show.
    /// </summary>
    public int[] Fish()
    {
        var sea = (int[])Map.Fish.Clone();
        for (int n = 0; n < sea.Length; n++)
        {
            var shown = (HexZoom.Land)Shown.Lands[Sealife.Level][n];
            if (Map.Reefs[n] && shown == HexZoom.Land.ShallowWater) sea[n] |= 1 << 16;
            if (shown <= HexZoom.Land.ShallowWater != Map.Lands[Sealife.Level][n] <= HexZoom.Land.ShallowWater) sea[n] = 0;
        }
        return sea;
    }
    public byte[] WashedOn() => Array.ConvertAll(Map.Washed, w => w ? (byte)1 : (byte)0);
    public int[] HoldsOn(int level) => Array.ConvertAll(Map.Holds[level], h => (int)h);

    private static byte[] Bytes<T>(T[] values) where T : Enum
    {
        var bytes = new byte[values.Length];
        for (int i = 0; i < values.Length; i++) bytes[i] = Convert.ToByte(values[i]);
        return bytes;
    }

    // ---- One hex, for the panel ----

    /// <summary>{"biome", "altitude", "high_low", "land"} as numbers, -1 for none.</summary>
    public GDictionary TerrainOf(int level, int number)
    {
        HexZoom.Terrain terrain = Shown.TerrainOf(level, number);
        return new GDictionary
        {
            ["biome"] = (int)terrain.Biome, ["altitude"] = terrain.Altitude is { } a ? (int)a : -1,
            ["high_low"] = terrain.HighLow is { } h ? (int)h : -1, ["land"] = (int)terrain.Land,
        };
    }

    /// <summary>What the generator worked out for a hex, with the height and water edits change: see Ground.</summary>
    public GDictionary GroundOf(int level, int number)
    {
        Ground ground = Shown.GroundOf(level, number);
        // Animals are known on level 3 and the hexes inside it.
        int animals = level < Wildlife.Level || Shown.LandOf(level, number) <= HexZoom.Land.ShallowWater ? 0
            : Map.Animals[level > Wildlife.Level ? number / 7 : number];
        // Fish and reefs too.
        int under = level < Sealife.Level ? -1 : level > Sealife.Level ? number / 7 : number;
        bool wet = Shown.LandOf(level, number) <= HexZoom.Land.ShallowWater;
        bool fits = under >= 0 && wet == Map.Lands[Sealife.Level][under] <= HexZoom.Land.ShallowWater;
        return new GDictionary
        {
            ["fish"] = fits ? string.Join(", ", Sealife.Named(Map.Fish[under])) : "",
            ["reef"] = fits && wet && Map.Reefs[under],
            ["height"] = ground.Height, ["surface"] = ground.Surface, ["water"] = (int)ground.Water,
            ["temperature"] = ground.Temperature, ["rain"] = ground.Rain, ["sides"] = ground.RiverSides, ["size"] = ground.RiverSize,
            ["resource"] = (int)ground.Resource, ["holds"] = ground.Holds, ["shore"] = ground.Shore,
            ["animals"] = string.Join(", ", Wildlife.Named(animals)),
        };
    }
}
