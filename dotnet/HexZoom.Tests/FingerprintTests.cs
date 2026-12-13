using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HexZoom.Tests;

/// <summary>
/// Fingerprints of 7 worlds (the old parity worlds), checked into fingerprints.json: for each world, level and field, a hash
/// of every hex's value. Any change to the generator, the edits or the numbering shows up here as the fields and levels it
/// changed. godot/tests/fingerprints.gd checks the game against the same file.
///
/// When a change to the world is meant (and has been checked against the Earth and shown to the owner), write new ones:
///     $env:HEXZOOM_WRITE_FINGERPRINTS = 1; dotnet test dotnet/HexZoom.Net.sln --filter Fingerprint
/// </summary>
public class FingerprintTests
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };

    private static string FilePath([CallerFilePath] string here = "") => Path.Combine(Path.GetDirectoryName(here)!, "fingerprints.json");

    /// <summary>The first 16 hex digits of the SHA-256 of the values' bytes, lowest byte first, as Godot's to_byte_array gives them.</summary>
    public static string Hash<T>(T[] values) where T : struct =>
        Convert.ToHexString(SHA256.HashData(MemoryMarshal.AsBytes(values.AsSpan()))).Substring(0, 16).ToLowerInvariant();

    private static byte[] Bytes<T>(T[] values) where T : Enum => values.Select(v => Convert.ToByte(v)).ToArray();

    /// <summary>Every field of every level of a world, after its edits.</summary>
    public static SortedDictionary<string, SortedDictionary<string, string>> Fingerprints(HexWorld world)
    {
        var shown = new ShownWorld(world, WorldMap.Deepest);
        WorldMap map = shown.Map;
        var all = new SortedDictionary<string, SortedDictionary<string, string>>();
        for (int level = 1; level <= shown.Levels; level++)
        {
            int size = shown.Lands[level].Length;
            var height = new int[size];
            var water = new byte[size];
            for (int n = 0; n < size; n++)
            {
                Ground ground = shown.GroundOf(level, n);
                height[n] = ground.Height;
                water[n] = (byte)ground.Water;
            }
            all[level.ToString()] = new SortedDictionary<string, string>
            {
                ["land"] = Hash(shown.Lands[level]), // as shown, after edits
                ["top"] = Hash(shown.Tops[level]), // the surface, after edits
                ["height"] = Hash(height), // the ground, after edits
                ["water"] = Hash(water),
                ["temperature"] = Hash(map.Temperatures[level]),
                ["rain"] = Hash(map.Rains[level]),
                ["river"] = Hash(map.Rivers[level]),
                ["flow"] = Hash(map.Flows[level]),
                ["outlets"] = Hash(map.Outlets[level]),
                ["resource"] = Hash(Bytes(map.Resources[level])),
                ["holds"] = Hash(Array.ConvertAll(map.Holds[level], h => (int)h)),
                ["shore"] = Hash(map.Shores[level]),
            };
        }
        all["roofs"] = new SortedDictionary<string, string> { ["roofs"] = Hash(shown.Roofs) };
        return all;
    }

    private sealed class Entry
    {
        public int Radius { get; set; }
        public int Seed { get; set; }
        public Dictionary<string, HexEdit> Edits { get; set; } = new();
        public SortedDictionary<string, SortedDictionary<string, string>> Fingerprints { get; set; } = new();
    }

    private sealed class Book
    {
        public string About { get; set; } = "";
        public List<Entry> Worlds { get; set; } = new();
    }

    [Fact]
    public void Worlds_are_the_same_as_their_fingerprints()
    {
        Book book = JsonSerializer.Deserialize<Book>(File.ReadAllText(FilePath()), Options)!;
        Assert.Equal(7, book.Worlds.Count);
        var changed = new List<string>();
        foreach (Entry entry in book.Worlds)
        {
            var world = new HexWorld { Seed = entry.Seed, Radius = entry.Radius, Edits = entry.Edits };
            var now = Fingerprints(world);
            foreach (var (level, fields) in now)
                foreach (var (field, hash) in fields)
                    if (!entry.Fingerprints.TryGetValue(level, out var was) || !was.TryGetValue(field, out var old) || old != hash)
                        changed.Add($"radius {entry.Radius} seed {entry.Seed} level {level} {field}");
            entry.Fingerprints = now;
        }
        if (Environment.GetEnvironmentVariable("HEXZOOM_WRITE_FINGERPRINTS") == "1")
        {
            File.WriteAllText(FilePath(), JsonSerializer.Serialize(book, Options) + "\n");
            return;
        }
        Assert.True(changed.Count == 0, "Changed: " + string.Join(", ", changed));
    }
}
