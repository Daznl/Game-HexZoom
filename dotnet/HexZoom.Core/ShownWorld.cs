using System;
using System.Collections.Generic;

namespace HexZoom
{
    /// <summary>
    /// What a world shows on every level from 1 to <see cref="Levels"/>, kept in arrays by hex number (see
    /// <see cref="Planet.NumberOf"/>): the land after edits and smoothing, and how high each hex's top stands. The same answers
    /// as <see cref="HexWorld.LandsOn"/>, <see cref="HexWorld.TerrainAt(HexAddress)"/> and <see cref="HexWorld.GroundAt(HexAddress)"/>,
    /// but kept, so that after an edit only what's inside it is worked out again. The game draws from this.
    /// </summary>
    public sealed class ShownWorld
    {
        private const byte None = 255;
        /// <summary>With more changed edits than this, everything is worked out again: it's quicker.</summary>
        public const int MostChanges = 50;

        public HexWorld World { get; }
        public WorldMap Map { get; }
        public Planet Planet { get; }
        /// <summary>How many levels are kept, 1 to <see cref="WorldMap.Deepest"/>.</summary>
        public int Levels { get; }
        /// <summary>For each level (from 1), every hex's land, as a <see cref="Land"/> number.</summary>
        public byte[][] Lands { get; }
        /// <summary>For each level (from 1), how many metres above the sea every hex's top is, after edits.</summary>
        public int[][] Tops { get; }
        /// <summary>For each level (from 1), the highest and lowest tops.</summary>
        public int[] Tallest { get; }
        public int[] Lowest { get; }
        /// <summary>
        /// The highest top in and around each level 2 hex, so the game can skip empty air. Raised for painted land, but never
        /// lowered again: too high is only a little slower to draw. Empty with fewer than 3 levels.
        /// </summary>
        public int[] Roofs { get; private set; } = Array.Empty<int>();

        // Everything decided about each hex so far, for each level, by number.
        private readonly ulong[][] _random;
        private readonly byte[][] _biome, _altitude, _highLow, _rolled, _painted; // None for none
        private readonly bool[][] _edited; // a biome, altitude or high/low edit applies, so the land is rolled from those
        private readonly Dictionary<int, HexEdit>[] _edits;
        private readonly int[] _peaks; // each level's highest top before any edits
        private readonly SortedSet<(int Top, int Number)>[] _reshaped; // each level's hexes whose top suits an edit's land, by top
        private readonly byte[] _unsmoothed = Array.Empty<byte>(), _first = Array.Empty<byte>(); // level 4 before smoothing, after one pass
        private readonly int[] _around = Array.Empty<int>(); // level 4's neighbours

        public ShownWorld(HexWorld world, int levels)
        {
            World = world;
            Map = world.Map;
            Planet = world.Planet;
            Levels = Math.Clamp(levels, 1, WorldMap.Deepest);
            int count = Levels + 1;
            Lands = new byte[count][];
            Tops = new int[count][];
            Tallest = new int[count];
            Lowest = new int[count];
            _peaks = new int[count];
            _reshaped = new SortedSet<(int, int)>[count];
            _random = new ulong[count][];
            _biome = new byte[count][];
            _altitude = new byte[count][];
            _highLow = new byte[count][];
            _rolled = new byte[count][];
            _painted = new byte[count][];
            _edited = new bool[count][];
            _edits = new Dictionary<int, HexEdit>[count];
            Lands[0] = Array.Empty<byte>();
            Tops[0] = Array.Empty<int>();
            for (int level = 1; level <= Levels; level++)
            {
                int size = checked((int)Planet.CountAt(level));
                Lands[level] = new byte[size];
                _random[level] = new ulong[size];
                _biome[level] = new byte[size];
                _altitude[level] = new byte[size];
                _highLow[level] = new byte[size];
                _rolled[level] = new byte[size];
                _painted[level] = new byte[size];
                _edited[level] = new bool[size];
                _reshaped[level] = new SortedSet<(int, int)>();
                int lowest = int.MaxValue, highest = int.MinValue;
                foreach (int top in Map.Surfaces[level])
                {
                    lowest = Math.Min(lowest, top);
                    highest = Math.Max(highest, top);
                }
                Lowest[level] = lowest;
                _peaks[level] = highest;
            }
            if (Levels >= HexWorld.SmoothLevel)
            {
                int size = Lands[HexWorld.SmoothLevel].Length;
                _unsmoothed = new byte[size];
                _first = new byte[size];
                _around = Map.Neighbours[HexWorld.SmoothLevel];
            }
            IndexEdits();
            WorkOutAll();
            FindRoofs();
            RaiseAll(1);
        }

        /// <summary>
        /// Works out again what's inside edits that changed in <see cref="HexWorld.Edits"/> (added, removed or different), by
        /// their addresses. The seed and radius must be the same: for another planet make a new ShownWorld.
        /// Returns the shallowest level that can have changed: an edit only changes its own level and those below it. More
        /// than Levels if none.
        /// </summary>
        public int Update(ICollection<string> changed)
        {
            IndexEdits();
            int from = Levels + 1;
            if (changed.Count > MostChanges)
            {
                WorkOutAll();
                RaiseAll(1);
                return 1;
            }
            foreach (string address in changed)
                from = Math.Min(from, WorkOutInside(address));
            for (int level = from; level <= Levels; level++) FindTallest(level);
            return from;
        }

        /// <summary>Works everything out again from the edits, as when it was made.</summary>
        public void UpdateAll()
        {
            IndexEdits();
            WorkOutAll();
            RaiseAll(1);
        }

        public Land LandOf(int level, int number) => (Land)Lands[level][number];

        /// <summary>The same as <see cref="HexWorld.TerrainAt(HexAddress)"/>.</summary>
        public Terrain TerrainOf(int level, int number)
        {
            Land shown = (Land)Lands[level][number];
            if (!_edited[level][number])
            {
                Land made = Map.Lands[level][number];
                return new Terrain(TerrainRules.BiomeOf(made), TerrainRules.AltitudeOf(made, Map.Heights[level][number]), null, shown);
            }
            byte highLow = _highLow[level][number];
            return new Terrain((Biome)_biome[level][number], (Altitude)_altitude[level][number],
                highLow == None ? (HighLow?)null : (HighLow)highLow, shown);
        }

        /// <summary>The same as <see cref="HexWorld.GroundAt(HexAddress)"/>.</summary>
        public Ground GroundOf(int level, int number) => World.GroundAt(level, number, (Land)Lands[level][number]);

        /// <summary>Changed edits between two lists of them, by address: added, removed, or with other values.</summary>
        public static List<string> Differences(IReadOnlyDictionary<string, HexEdit> before, IReadOnlyDictionary<string, HexEdit> after)
        {
            var changed = new List<string>();
            foreach (var pair in before)
                if (!after.TryGetValue(pair.Key, out HexEdit? now) || !Same(pair.Value, now)) changed.Add(pair.Key);
            foreach (string address in after.Keys)
                if (!before.ContainsKey(address)) changed.Add(address);
            return changed;
        }

        private static bool Same(HexEdit a, HexEdit b) => a.Name == b.Name && a.Note == b.Note && a.Biome == b.Biome &&
            a.Altitude == b.Altitude && a.HighLow == b.HighLow && a.Land == b.Land;

        // ---- Working it out ----

        private void IndexEdits()
        {
            for (int level = 1; level <= Levels; level++) _edits[level] = new Dictionary<int, HexEdit>();
            foreach (var pair in World.Edits)
            {
                if (!HexAddress.TryParse(pair.Key, out HexAddress? address) || address!.Level > Levels) continue;
                if (Planet.Find(address) is { } cell) _edits[address.Level][(int)Planet.NumberOf(cell)] = pair.Value;
            }
        }

        private void WorkOutAll()
        {
            for (int level = 1; level <= Levels; level++) WorkOut(level, 0, Lands[level].Length);
            if (Levels < HexWorld.SmoothLevel) return;
            var everything = new int[Lands[HexWorld.SmoothLevel].Length];
            for (int n = 0; n < everything.Length; n++) everything[n] = n;
            Smooth(everything, everything);
        }

        /// <summary>
        /// Works out again what's inside one hex, and the tops of every hex whose land that can change. Returns its level, or
        /// more than Levels if there's no such hex.
        /// </summary>
        private int WorkOutInside(string text)
        {
            if (!HexAddress.TryParse(text, out HexAddress? address) || address!.Level > Levels) return Levels + 1;
            if (!(Planet.Find(address) is { } cell)) return Levels + 1;
            long number = Planet.NumberOf(cell);
            long span = 1;
            for (int level = address.Level; level <= Levels; level++)
            {
                WorkOut(level, (int)(number * span), (int)((number + 1) * span));
                if (level == HexWorld.SmoothLevel)
                {
                    // The first pass can change one hex further out than what was worked out, and the second pass two.
                    var inside = new List<int>();
                    for (long n = number * span; n < (number + 1) * span; n++) inside.Add((int)n);
                    int[] one = Spread(inside);
                    int[] two = Spread(one);
                    Smooth(one, two);
                    foreach (int n in two) Raise(level, n);
                }
                else
                    for (long n = number * span; n < (number + 1) * span; n++) Raise(level, (int)n);
                span *= 7;
            }
            return address.Level;
        }

        /// <summary>Works out hexes from to to - 1 on a level. Their parents must be worked out already.</summary>
        private void WorkOut(int level, int from, int to)
        {
            ulong seedMix = HexWorld.Mix((ulong)(uint)World.Seed);
            Dictionary<int, HexEdit> edits = _edits[level];
            Land[] made = Map.Lands[level];
            int[] heights = Map.Heights[level];
            byte[] output = level == HexWorld.SmoothLevel ? _unsmoothed : Lands[level];
            for (int n = from; n < to; n++)
            {
                ulong random;
                byte biome = 0, altitude = 0, highLow = None, rolled = None, painted = None;
                bool edited = false;
                if (level == 1) random = HexWorld.Mix(seedMix ^ (ulong)n);
                else
                {
                    int up = n / 7;
                    random = HexWorld.Mix(_random[level - 1][up] ^ (ulong)('0' + n % 7)); // the petal's character, as HexWorld does
                    biome = _biome[level - 1][up];
                    altitude = _altitude[level - 1][up];
                    highLow = _highLow[level - 1][up];
                    painted = _painted[level - 1][up];
                    edited = _edited[level - 1][up];
                }
                if (level == 3 && highLow == None) highLow = (byte)((random >> 20) % 2);

                if (edits.TryGetValue(n, out HexEdit? edit))
                {
                    if (edit.Biome != null || edit.Altitude != null || edit.HighLow != null)
                    {
                        if (!edited)
                        {
                            biome = (byte)TerrainRules.BiomeOf(made[n]);
                            altitude = (byte)TerrainRules.AltitudeOf(made[n], heights[n]);
                        }
                        if (edit.Biome is { } b) biome = (byte)b;
                        if (edit.Altitude is { } a) altitude = (byte)a;
                        if (edit.HighLow is { } h) highLow = (byte)h;
                        painted = None;
                        edited = true;
                    }
                    if (edit.Land is { } land) painted = (byte)land;
                }
                if (edited && level == HexWorld.SmoothLevel)
                    rolled = (byte)TerrainRules.Roll((Biome)biome, (Altitude)altitude, highLow == None ? HighLow.Low : (HighLow)highLow, random);

                _random[level][n] = random;
                _biome[level][n] = biome;
                _altitude[level][n] = altitude;
                _highLow[level][n] = highLow;
                _rolled[level][n] = rolled;
                _painted[level][n] = painted;
                _edited[level][n] = edited;
                output[n] = painted != None ? painted
                    : !edited ? (byte)made[n]
                    : rolled != None ? rolled
                    : (byte)TerrainRules.Overview((Biome)biome, (Altitude)altitude);
            }
        }

        /// <summary>Smooths level 4 twice over: the first pass for the hexes in first, then the second for those in second.</summary>
        private void Smooth(int[] first, int[] second)
        {
            int level = HexWorld.SmoothLevel;
            foreach (int n in first) _first[n] = Vote(level, n, _unsmoothed);
            foreach (int n in second) Lands[level][n] = Vote(level, n, _first);
        }

        /// <summary>
        /// One smoothing step for a level 4 hex, as <see cref="HexWorld.Vote"/>. Only land rolled inside a biome, altitude or
        /// high/low edit is smoothed: generated and painted land is left alone.
        /// </summary>
        private byte Vote(int level, int n, byte[] from)
        {
            byte own = from[n];
            if (_painted[level][n] != None || !_edited[level][n]) return own;
            int at = n * 6, same = 0;
            for (int d = 0; d < 6; d++)
                if (from[_around[at + d]] == own) same++;
            if (same > 1) return own;
            byte best = None;
            int most = 0;
            for (int d = 0; d < 6; d++)
            {
                byte land = from[_around[at + d]];
                int times = 0;
                for (int e = 0; e < 6; e++)
                    if (from[_around[at + e]] == land) times++;
                if (times > most || (times == most && land < best))
                {
                    best = land;
                    most = times;
                }
            }
            return most >= 3 ? best : own;
        }

        /// <summary>The hexes given and all their neighbours on level 4.</summary>
        private int[] Spread(IEnumerable<int> hexes)
        {
            var seen = new HashSet<int>();
            foreach (int n in hexes)
            {
                seen.Add(n);
                for (int d = 0; d < 6; d++) seen.Add(_around[n * 6 + d]);
            }
            var all = new int[seen.Count];
            seen.CopyTo(all);
            return all;
        }

        // ---- Heights ----

        /// <summary>
        /// Works out how high every hex stands: where the generator put it, or wherever suits the land an edit shows instead
        /// (<see cref="TerrainRules.Reshape"/>), on every level from from down.
        /// </summary>
        private void RaiseAll(int from)
        {
            for (int level = Math.Max(1, from); level <= Levels; level++)
            {
                Tops[level] = (int[])Map.Surfaces[level].Clone();
                _reshaped[level].Clear();
                Land[] made = Map.Lands[level];
                byte[] shown = Lands[level];
                for (int n = 0; n < shown.Length; n++)
                    if ((byte)made[n] != shown[n] && shown[n] > (byte)Land.ShallowWater) Raise(level, n);
                FindTallest(level);
            }
        }

        /// <summary>Works out one hex's top again, for the land it shows now.</summary>
        private void Raise(int level, int n)
        {
            int[] top = Tops[level];
            _reshaped[level].Remove((top[n], n));
            Land made = Map.Lands[level][n];
            byte shown = Lands[level][n];
            if ((byte)made == shown || shown <= (byte)Land.ShallowWater)
            {
                top[n] = Map.Surfaces[level][n];
                return;
            }
            top[n] = TerrainRules.Reshape(Map.GroundAt(level, n), made, (Land)shown).Surface;
            _reshaped[level].Add((top[n], n));
            if (level >= 3) LiftRoof(n / (level == 3 ? 7 : 49), top[n]);
        }

        private void FindTallest(int level) =>
            Tallest[level] = _reshaped[level].Count == 0 ? _peaks[level] : Math.Max(_peaks[level], _reshaped[level].Max.Top);

        private void FindRoofs()
        {
            if (Levels < 3) return;
            var highest = new int[Planet.CountAt(2)];
            Array.Fill(highest, short.MinValue);
            for (int level = 3; level <= Levels; level++)
            {
                int[] top = Map.Surfaces[level];
                int span = level == 3 ? 7 : 49;
                for (int n = 0; n < top.Length; n++) highest[n / span] = Math.Max(highest[n / span], top[n]);
            }
            int[] around = Map.Neighbours[2];
            Roofs = (int[])highest.Clone();
            for (int x = 0; x < Roofs.Length; x++)
                for (int d = 0; d < 6; d++) Roofs[x] = Math.Max(Roofs[x], highest[around[x * 6 + d]]);
        }

        /// <summary>
        /// Makes room for a painted hex in level 2 hex x, there and all round it. (The game's old GDScript copy stopped early
        /// when x's own roof was high enough, so a neighbour's could stay too low.)
        /// </summary>
        private void LiftRoof(int x, int top)
        {
            Roofs[x] = Math.Max(Roofs[x], top);
            int[] around = Map.Neighbours[2];
            for (int d = 0; d < 6; d++) Roofs[around[x * 6 + d]] = Math.Max(Roofs[around[x * 6 + d]], top);
        }
    }
}
