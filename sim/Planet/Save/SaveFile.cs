using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HexZoom;

namespace SimPlanet.Saving
{
    /// <summary>What a save says of itself, readable without unpacking the history.</summary>
    public sealed class SaveHeader
    {
        public string Title { get; set; }
        public int SimSeed { get; set; }
        public int Day { get; set; }
        /// <summary>The world as it was when the history started, in the world file's own form.</summary>
        public string World { get; set; }
        /// <summary>Of the tiles that world makes: a changed generator shows here.</summary>
        public string TileHash { get; set; }
        /// <summary>Of the simulation's data files.</summary>
        public string DataHash { get; set; }
    }

    /// <summary>
    /// The save file (docs/DECISIONS.md 75): "HZHIST", the format version, the header, the history's state compressed, and a
    /// SHA-256 of all of it. Written beside the target and then swapped in, so a save is whole or not there.
    /// </summary>
    public static class SaveFile
    {
        /// <summary>The version this program writes. Raise it when the layout changes, and keep reading the older ones.</summary>
        public const int Version = 1;
        private static readonly byte[] Magic = Encoding.ASCII.GetBytes("HZHIST");
        private const int HashLength = 32;

        public static void Write(string path, SaveHeader header, byte[] state)
        {
            var all = new MemoryStream();
            var w = new BinaryWriter(all);
            w.Write(Magic);
            w.Write(Version);
            w.Write(JsonSerializer.Serialize(header));
            w.Write(state.Length);
            using (var packed = new BrotliStream(all, CompressionLevel.Optimal, leaveOpen: true)) packed.Write(state);
            w.Flush();
            byte[] hash = SHA256.HashData(all.GetBuffer().AsSpan(0, (int)all.Length));

            string full = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            string temporary = full + ".tmp";
            using (var file = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                file.Write(all.GetBuffer(), 0, (int)all.Length);
                file.Write(hash);
                file.Flush(flushToDisk: true);
            }
            File.Move(temporary, full, overwrite: true);
        }

        public static (SaveHeader header, byte[] state) Read(string path)
        {
            if (!File.Exists(path)) throw new SaveException($"No saved history at {Path.GetFullPath(path)}.");
            byte[] bytes = File.ReadAllBytes(path);
            if (bytes.Length < Magic.Length + 4 + HashLength || !bytes.AsSpan(0, Magic.Length).SequenceEqual(Magic))
                throw new SaveException($"{path} is not a saved history.");
            int length = bytes.Length - HashLength;
            if (!SHA256.HashData(bytes.AsSpan(0, length)).AsSpan().SequenceEqual(bytes.AsSpan(length)))
                throw new SaveException($"{path} is damaged or cut short (its check doesn't match).");
            var stream = new MemoryStream(bytes, Magic.Length, length - Magic.Length, writable: false);
            var r = new BinaryReader(stream);
            int version = r.ReadInt32();
            if (version < 1 || version > Version) throw new SaveException($"{path} is save version {version}; this program reads up to {Version}.");
            // Version 1 is the only one so far: a later version branches here for the older layouts.
            SaveHeader header = JsonSerializer.Deserialize<SaveHeader>(r.ReadString());
            var state = new byte[r.ReadInt32()];
            using (var unpack = new BrotliStream(stream, CompressionMode.Decompress)) unpack.ReadExactly(state);
            return (header, state);
        }

        public static string WorldText(HexWorld world) => JsonSerializer.Serialize(world, PlanetWorld.FileOptions);

        public static HexWorld WorldFrom(string text) => JsonSerializer.Deserialize<HexWorld>(text, PlanetWorld.FileOptions);

        /// <summary>
        /// Whether a saved history belongs to a world: refuses another seed or size of planet, and returns a warning when only
        /// the edits differ (the history carries on with the planet it was saved on).
        /// </summary>
        public static string Compare(SaveHeader header, HexWorld now)
        {
            HexWorld then = WorldFrom(header.World);
            if (then.Seed != now.Seed || then.Radius != now.Radius || then.Levels != now.Levels)
                throw new SaveException($"This history is of another world: it was saved on seed {then.Seed}, radius {then.Radius}, {then.Levels} levels; "
                    + $"this world is seed {now.Seed}, radius {now.Radius}, {now.Levels} levels.");
            var before = Edits(then);
            var after = Edits(now);
            int differ = before.Keys.Union(after.Keys).Count(k => before.GetValueOrDefault(k) != after.GetValueOrDefault(k));
            return differ == 0 ? null
                : $"WARNING: the world has been changed since this history started ({differ} hexes' edits differ). "
                  + "The history carries on with the planet as it was; the changes don't reach it.";
        }

        private static Dictionary<string, string> Edits(HexWorld world) =>
            world.Edits.Where(e => !e.Value.IsEmpty).ToDictionary(e => e.Key, e => JsonSerializer.Serialize(e.Value, PlanetWorld.FileOptions));

        public static string TileHash(PlanetWorld planet, ulong[] marks)
        {
            var all = new MemoryStream();
            var w = new BinaryWriter(all);
            for (int n = 0; n < marks.Length; n++)
            {
                w.Write(marks[n]);
                w.Write((byte)planet.Lands[n]);
                w.Write((int)planet.Deposits[n]);
            }
            w.Flush();
            return Convert.ToHexString(SHA256.HashData(all.ToArray()));
        }

        /// <summary>Of the name lists the simulation reads (line endings aside).</summary>
        public static string DataHash(string dataDirectory)
        {
            var all = new MemoryStream();
            string folder = Path.Combine(dataDirectory, "TextFile");
            foreach (string file in Directory.EnumerateFiles(folder, "*.txt", SearchOption.AllDirectories)
                         .OrderBy(f => Path.GetRelativePath(folder, f).Replace('\\', '/'), StringComparer.Ordinal))
            {
                all.Write(Encoding.UTF8.GetBytes(Path.GetRelativePath(folder, file).Replace('\\', '/') + "\n"));
                all.Write(Encoding.UTF8.GetBytes(File.ReadAllText(file).Replace("\r\n", "\n")));
            }
            return Convert.ToHexString(SHA256.HashData(all.ToArray()));
        }
    }
}
