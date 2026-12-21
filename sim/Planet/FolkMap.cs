using System;
using System.Collections.Generic;
using HexZoom;

namespace SimPlanet
{
    /// <summary>
    /// The history as a picture for the shader: one texture, 2048 texels wide, with every level's hexes in rows (hex n at
    /// (n % 2048, row + n / 2048)), level 3 first, then 2, then 1. Four bytes a hex:
    ///   R  the owner (race number + 1, bits 0-4) and the size of the settlement (1-5, bits 5-7);
    ///   G  the roads leaving it, a bit for each side as the simulation keeps them (bit side + 1), and how good they are
    ///      (0 a trail, 1 cart road, 2 paved road, 3 trade route) in bit 0 (low) and bit 7 (high);
    ///   B  the sides on which the neighbour has another owner, one bit a side (bits 0-5), and on level 3 whether the game has been
    ///      hunted out there (bit 6: its wild animals aren't drawn) or thinned (bit 7: fewer are);
    ///   A  where the settlement stands in its hex (bits 0-2: 0-5 towards that side, 6 in the middle; also where the roads meet in a river's hex), whether it is a capital (bit 3),
    ///      and how much of its full size it has room for beside the river (bits 4-7, 0-15).
    /// Levels 2 and 1 are summed up: the commonest owner (it takes a quarter of the hexes inside to own one), the biggest settlement, the
    /// roads that cross between hexes. Level 4 reads its level 3 parent. Display only: the simulation never reads this.
    ///
    /// The second half of the rows says what the small hexes of each level 3 hex are used for (the upper levels read it through them,
    /// so its rows for levels 2 and 1 are empty): 24 bits in R, G and B, three for each of the seven level 4 hexes (child k at bit 3k, the
    /// low bits of a <see cref="Use"/>), then the crop of its fields (bits 21-22: 0 wheat, 1 barley, 2 millet, 3 rice) and whether
    /// they're irrigated (bit 23). A holds the fourth bit of each child's use (bit k for child k).
    ///
    /// The third part of the rows, laid out like the first, is about settlements and ruins: on level 3, R the small hexes it covers (bit
    /// k for child k) and whether walls are being raised (bit 7), G what it has built (the low eight bits of TownInfo.Built), and A how
    /// much of it is ruins in sevenths (bits 0-2) and, for an abandoned one only, its size 1-5 (bits 3-5); on level 2, G and A those of
    /// the biggest settlement inside, or else of a ruin. An abandoned place has no owner and no size in the first part, so it claims
    /// nothing and counts as no settlement. On level 3, B is the herd of its pastures: the animal (an <see cref="Animal"/> number) in
    /// bits 0-4 and how many to draw a small hex in bits 5-7.
    ///
    /// The fourth part of the rows, laid out like the second, is the state of the built land: in R, G and B three bits for each of the
    /// seven level 4 hexes (child k at bit 3k, a <see cref="LandState"/>), then the soil band of its fields (bits 21-22: 0 not told,
    /// 1 tired, 2 middling, 3 rich). Its A, on level 3, is a settlement's or ruin's landing or harbour: the small hex it is on (bits
    /// 0-2), the side that faces the water (bits 3-5) and which it is (bits 6-7: 1 a landing, 2 a harbour, 0 none).
    /// </summary>
    public enum Use { None, Farm, Camp, Logging, Mine, Quarry, Pasture, Fishing, Orchard, Racks }

    /// <summary>
    /// What has become of a slot of built land. The shader knows these numbers (farms.gdshaderinc). Sown is a new field with no crop yet.
    /// Fallow is resting cropland; Neglected, Scrub and YoungForest are land going back to the wild (Sites). Ruin is no longer
    /// given.
    /// </summary>
    public enum LandState : byte { Standing, Sown, Fallow, Neglected, Scrub, YoungForest, Ruin }

    /// <summary>One kind of built land on a level 3 hex: what it is drawn as, and each slot's state, by slot number.</summary>
    public readonly struct BuiltLand
    {
        public readonly Use Use;
        public readonly LandState[] Slots;
        public BuiltLand(Use use, LandState[] slots) { Use = use; Slots = slots; }
        public int Count => Slots?.Length ?? 0;
    }

    /// <summary>What one level 3 hex is used for: its built land, of each kind the picture can show.</summary>
    public readonly struct Worked
    {
        public readonly int Tile;       // a level 3 hex
        public readonly BuiltLand Field, Pasture, Camp;
        public readonly BuiltLand Logging, Mine, Quarry, Fishing, Orchard, Racks;
        public readonly bool Irrigated;
        public readonly int Soil;       // the fields' soil band, 0-3 (0: not told)
        public readonly byte Herd;      // the pastures' animals (LiveSim.HerdByte)
        public Worked(int tile, BuiltLand field, BuiltLand pasture, BuiltLand camp, BuiltLand logging, BuiltLand mine, BuiltLand quarry,
            BuiltLand fishing, BuiltLand orchard, BuiltLand racks, bool irrigated, int soil, byte herd = 0)
        {
            Tile = tile; Field = field; Pasture = pasture; Camp = camp; Logging = logging; Mine = mine; Quarry = quarry; Fishing = fishing;
            Orchard = orchard; Racks = racks; Irrigated = irrigated; Soil = soil; Herd = herd;
        }
    }

    public sealed class FolkMap
    {
        public const int Wide = 2048;
        public int Rows;
        /// <summary>The first row of the level 4 roads and footpaths: R the sides a road leaves by (bit d for side d), G a footpath's,
        /// B the road's quality (0-3).</summary>
        public int SmallRow;
        public int RowLevel1, RowLevel2, RowLevel3;
        public byte[] Pixels;

        /// <summary>How far from the middle a settlement stands when the river is in the way, in hex widths.</summary>
        public const double Away = 0.26;
        /// <summary>The half-width of what each size's picture shows (not its see-through edge), in hex widths, when it has all the room. The shader's CANVAS is that over how much of the picture it fills.</summary>
        public static readonly double[] HalfSize = { 0, 0.18, 0.245, 0.30, 0.34, 0.36 };

        public static int RowsFor(int hexes) => (hexes + Wide - 1) / Wide;

        public static FolkMap Build(PlanetWorld planet, IReadOnlyList<TownInfo> towns, byte[] owner, byte[] roads, int[] roadClassByRace, IReadOnlyCollection<int> huntedOut, IReadOnlyCollection<int> thinned,
            IReadOnlyList<Worked> worked, IReadOnlyList<TownInfo> ruins = null, IReadOnlyDictionary<int, byte> smallRoads = null,
            IReadOnlyDictionary<int, byte> paths = null, IReadOnlyDictionary<int, byte> faded = null)
        {
            WorldMap map = planet.Source.Map;
            int[] nb3 = map.Neighbours[3], nb2 = map.Neighbours[2], nb1 = map.Neighbours[1];
            int n3 = nb3.Length / 6, n2 = nb2.Length / 6, n1 = nb1.Length / 6;
            var folk = new FolkMap { RowLevel3 = 0, RowLevel2 = RowsFor(n3), RowLevel1 = RowsFor(n3) + RowsFor(n2) };
            int half = folk.RowLevel1 + RowsFor(n1);
            folk.SmallRow = 4 * half;
            folk.Rows = folk.SmallRow + RowsFor(n3 * 7);
            byte[] px = folk.Pixels = new byte[folk.Rows * Wide * 4];

            // ---- Level 3 ----
            var tier = new byte[n3];
            var anchor = new byte[n3];
            byte[] rivers = map.Rivers[3], flows = map.Flows[3];
            foreach (TownInfo t in towns)
            {
                tier[t.Tile] = (byte)t.Level;
                anchor[t.Tile] = Place(t.Level, rivers[t.Tile], flows[t.Tile], t.Capital);
            }
            byte[] roadClass = RoadClasses(nb3, owner, roads, roadClassByRace);
            // Where roads meet in a river's hex, they meet on a bank and not in the water, so that each crossing is a clear bridge.
            for (int n = 0; n < n3; n++)
                if (tier[n] == 0 && roads[n] != 0 && (rivers[n] & 63) != 0) anchor[n] = RoadBank(rivers[n], roads[n], Place(1, rivers[n], flows[n], false));
            // The ruins to draw: one a hex, and none where somebody lives again.
            var fallen = new Dictionary<int, TownInfo>();
            if (ruins != null)
                foreach (TownInfo t in ruins)
                    if (tier[t.Tile] == 0) fallen[t.Tile] = t;
            foreach (TownInfo t in fallen.Values) anchor[t.Tile] = Place(t.Level, rivers[t.Tile], flows[t.Tile], false);

            for (int n = 0; n < n3; n++)
            {
                int at = (folk.RowLevel3 * Wide + n) * 4; // level 3 starts at row 0, so hex n is at texel n (rows of 2048 follow on)
                byte own = owner[n];
                px[at] = (byte)(own | tier[n] << 5);
                byte r = roads[n];
                if (r != 0)
                {
                    int c = roadClass[n];
                    r = (byte)((r & 0x7E) | (c & 1) | ((c >> 1) << 7));
                }
                px[at + 1] = r;
                px[at + 2] = Borders(nb3, owner, n);
                px[at + 3] = anchor[n];
            }
            foreach (int n in huntedOut) px[(folk.RowLevel3 * Wide + n) * 4 + 2] |= 64;
            foreach (int n in thinned) px[(folk.RowLevel3 * Wide + n) * 4 + 2] |= 128;

            // ---- Level 2: the 7 hexes inside each ----
            var owner2 = new byte[n2];
            var tier2 = new byte[n2];
            var capital2 = new bool[n2];
            var roads2 = new byte[n2];
            var class2 = new byte[n2];
            var counts = new int[33];
            for (int m = 0; m < n2; m++)
            {
                Array.Clear(counts);
                int best = 0, kids = 0;
                byte big = 0, bigOwner = 0;
                for (int k = 0; k < 7; k++)
                {
                    int c = 7 * m + k;
                    if (c >= n3) break;
                    byte o = owner[c];
                    if (o != 0) { kids++; counts[o]++; }
                    if (tier[c] > big) { big = tier[c]; bigOwner = o; }
                    if ((anchor[c] & 8) != 0) capital2[m] = true;
                }
                for (int o = 1; o < counts.Length; o++) if (counts[o] > counts[best == 0 ? 1 : best] || (best == 0 && counts[o] > 0)) best = o;
                owner2[m] = (byte)(kids >= 2 ? best : 0);
                if (big > 0 && bigOwner != 0) owner2[m] = bigOwner; // a hex with a settlement is its race's
                tier2[m] = big;
            }
            // Roads between level 2 hexes: wherever a road crosses from one to another.
            for (int a = 0; a < n3; a++)
            {
                byte r = roads[a];
                if (r == 0) continue;
                for (int s = 0; s < 6; s++)
                {
                    if ((r & (1 << (s + 1))) == 0) continue;
                    int b = nb3[a * 6 + s];
                    int pa = a / 7, pb = b / 7;
                    if (pa == pb) continue;
                    for (int t = 0; t < 6; t++)
                        if (nb2[pa * 6 + t] == pb) { roads2[pa] |= (byte)(1 << (t + 1)); class2[pa] = Math.Max(class2[pa], roadClass[a]); break; }
                }
            }
            for (int m = 0; m < n2; m++)
            {
                int at = (folk.RowLevel2 * Wide + m) * 4;
                px[at] = (byte)(owner2[m] | tier2[m] << 5);
                byte r = roads2[m];
                if (r != 0) r = (byte)((r & 0x7E) | (class2[m] & 1) | ((class2[m] >> 1) << 7));
                px[at + 1] = r;
                px[at + 2] = Borders(nb2, owner2, m);
                px[at + 3] = (byte)(6 | (capital2[m] ? 8 : 0) | 15 << 4);
            }

            // ---- Level 1: the 7 hexes inside each of those (49 tiles) ----
            var owner1 = new byte[n1];
            for (int q = 0; q < n1; q++)
            {
                Array.Clear(counts);
                int kids = 0, best = 0;
                for (int k = 0; k < 7; k++)
                {
                    int c = 7 * q + k;
                    if (c >= n2) break;
                    byte o = owner2[c];
                    if (o != 0) { kids++; counts[o]++; }
                }
                for (int o = 1; o < counts.Length; o++) if (counts[o] > counts[best == 0 ? 1 : best] || (best == 0 && counts[o] > 0)) best = o;
                owner1[q] = (byte)(kids >= 1 ? best : 0);
            }
            for (int q = 0; q < n1; q++)
            {
                int at = (folk.RowLevel1 * Wide + q) * 4;
                px[at] = owner1[q];
                px[at + 2] = Borders(nb1, owner1, q);
                px[at + 3] = 6 | 15 << 4;
            }
            var drawn = new List<TownInfo>(towns);
            drawn.AddRange(fallen.Values);
            drawn.Sort((a, b) => a.Tile.CompareTo(b.Tile));
            var docks = new Dictionary<int, byte>();
            Dictionary<int, int> covered = AddTowns(map, px, folk, half, anchor, drawn, docks);
            AddUses(map, px, folk, half, covered, worked);
            // After the uses, whose writing fills this byte too.
            foreach (var pair in docks) px[((3 * half + folk.RowLevel3) * Wide + pair.Key) * 4 + 3] = pair.Value;
            if (smallRoads != null)
                foreach (var pair in smallRoads)
                {
                    int at = (folk.SmallRow * Wide + pair.Key) * 4;
                    px[at] = pair.Value;
                    px[at + 2] = roadClass[pair.Key / 7];
                }
            if (paths != null)
                foreach (var pair in paths) px[(folk.SmallRow * Wide + pair.Key) * 4 + 1] = pair.Value;
            if (faded != null)
                foreach (var pair in faded) px[(folk.SmallRow * Wide + pair.Key) * 4 + 3] = pair.Value;
            return folk;
        }

        /// <summary>How many of its level 3 hex's seven small hexes a settlement fills.</summary>
        public static int Spread(int level, int people)
        {
            switch (level)
            {
                case 3: return 3;
                case 4: return people >= 900 ? 5 : 4;
                case 5: return people >= 1800 ? 7 : 6;
                default: return 1;
            }
        }

        /// <summary>Says which small hexes each settlement or ruin covers and what stands in it. Returns the covered ones by level 3 hex.</summary>
        private static Dictionary<int, int> AddTowns(WorldMap map, byte[] px, FolkMap folk, int half, byte[] anchor, IReadOnlyList<TownInfo> towns,
            Dictionary<int, byte> docks)
        {
            var covered = new Dictionary<int, int>(towns.Count);
            var biggest = new Dictionary<int, TownInfo>();
            foreach (TownInfo t in towns)
            {
                int n = t.Tile, first = (anchor[n] & 7) >= 6 ? 0 : (anchor[n] & 7) + 1;
                int mask = Cover(map, n, first, Spread(t.Level, t.People));
                int dock = t.Built >> 8 & 3;
                if (dock != 0 && Waterside(map, n, mask, out int child, out int side))
                {
                    mask |= 1 << child; // the waterside belongs to the place
                    docks[n] = (byte)(child | side << 3 | dock << 6);
                }
                covered[n] = mask;
                int at = ((2 * half + folk.RowLevel3) * Wide + n) * 4;
                px[at] = (byte)(mask | ((t.Built & 1024) != 0 ? 128 : 0));
                px[at + 1] = (byte)t.Built;
                px[at + 3] = Decay(t);
                // Level 2 shows the biggest lived-in place, and a ruin only where nobody lives.
                if (!biggest.TryGetValue(n / 7, out TownInfo other) || Rank(other) < Rank(t)) biggest[n / 7] = t;
            }
            foreach (var pair in biggest)
            {
                int at = ((2 * half + folk.RowLevel2) * Wide + pair.Key) * 4;
                px[at + 1] = (byte)pair.Value.Built;
                px[at + 3] = Decay(pair.Value);
            }
            return covered;
        }

        private static int Rank(TownInfo t) => t.Ruin ? t.Level : 10 + t.Level;

        private static byte Decay(TownInfo t) => (byte)((t.Fallen & 7) | (t.Ruin ? t.Level << 3 : 0));

        /// <summary>
        /// Where a landing or harbour stands: a dry small hex of the settlement with water (or else a river) on it or beside it,
        /// failing that any other dry one of its level 3 hex, and the side that faces the water.
        /// </summary>
        private static bool Waterside(WorldMap map, int tile, int mask, out int child, out int side)
        {
            child = side = 0;
            int[] beside = map.Neighbours[4];
            double most = 0;
            for (int k = 0; k < 7; k++)
            {
                int n = tile * 7 + k;
                if (map.Lands[4][n] <= HexZoom.Land.ShallowWater) continue;
                int river = map.Rivers[4][n] & 63;
                for (int s = 0; s < 6; s++)
                {
                    double suits = 0;
                    if (map.Lands[4][beside[n * 6 + s]] <= HexZoom.Land.ShallowWater) suits = 2;
                    else if (river != 0 && (river >> s & 1) == 0) suits = 1; // from the bank out to the river in the middle
                    if (suits == 0) continue;
                    if ((mask >> k & 1) != 0) suits += 0.5;
                    if (suits > most) { most = suits; child = k; side = s; }
                }
            }
            return most > 0;
        }

        /// <summary>
        /// The small hexes a settlement fills: it starts where its picture stands (or the nearest dry ground) and grows into the
        /// neighbours, the flattest and most central first, never onto water. 0 only if the whole hex is water. order, if given, gets
        /// each filled child's place in that sequence.
        /// </summary>
        private static int Cover(WorldMap map, int tile, int first, int count, int[] order = null)
        {
            int mask = 0;
            for (int i = 0; i < count; i++)
            {
                int best = -1;
                double most = double.NegativeInfinity;
                for (int k = 0; k < 7; k++)
                {
                    if ((mask >> k & 1) != 0) continue;
                    HexZoom.Land land = map.Lands[4][tile * 7 + k];
                    if (land <= HexZoom.Land.ShallowWater) continue;
                    int beside = 0;
                    for (int j = 0; j < 7; j++)
                        if ((mask >> j & 1) != 0 && Adjacent(j, k)) beside++;
                    double suits = beside + (k == 0 ? 0.6 : 0) + (i == 0 && k == first ? 10 : 0) - (Bare(land) ? 5 : 0)
                        + (uint)((tile * 7 + k) * 2654435761u) / (double)uint.MaxValue * 0.3;
                    if (suits > most) { most = suits; best = k; }
                }
                if (best < 0) break;
                mask |= 1 << best;
                if (order != null) order[best] = i;
            }
            return mask;
        }

        private static bool Bare(HexZoom.Land land) => land == HexZoom.Land.Mountain || land == HexZoom.Land.Peak || land == HexZoom.Land.IceCap;

        // Child 0 is in the middle and children 1 to 6 go round it in order.
        private static bool Adjacent(int a, int b) => a == 0 || b == 0 || (a - b + 6) % 6 == 1 || (b - a + 6) % 6 == 1;

        private static void AddUses(WorldMap map, byte[] px, FolkMap folk, int half, Dictionary<int, int> covered, IReadOnlyList<Worked> worked)
        {
            int[] temperatures = map.Temperatures[3], rains = map.Rains[3];
            foreach (Worked w in worked)
            {
                int n = w.Tile;
                covered.TryGetValue(n, out int town); // the settlement's own small hexes
                int bits = Deal(map, n, town, w, out int states, out int high);
                bits |= Crop(temperatures[n], rains[n], w.Irrigated || (map.Rivers[3][n] & 63) != 0) << 21;
                if (w.Irrigated) bits |= 1 << 23;
                states |= (w.Soil & 3) << 21;
                Put(px, ((half + folk.RowLevel3) * Wide + n) * 4, bits);
                px[((half + folk.RowLevel3) * Wide + n) * 4 + 3] = (byte)high;
                Put(px, ((3 * half + folk.RowLevel3) * Wide + n) * 4, states);
                px[((2 * half + folk.RowLevel3) * Wide + n) * 4 + 2] = w.Herd;
            }
        }

        private static void Put(byte[] px, int at, int bits)
        {
            px[at] = (byte)bits;
            px[at + 1] = (byte)(bits >> 8);
            px[at + 2] = (byte)(bits >> 16);
            px[at + 3] = 255;
        }

        // The places of the hex's order each kind of built land calls its own: fields, pasture, camps.
        private static readonly int[][] Homes = { new[] { 0, 1, 2 }, new[] { 3, 4 }, new[] { 5, 6 } };

        /// <summary>
        /// Gives each slot of built land a small hex, one each. The hex's seven have a fixed order that doesn't depend on what is
        /// built or who lives there (dry, gentle ground without a deposit first, and among equals what a settlement would fill last).
        /// Fields, pasture and camps have their own places in that order; fishing camps, mines, quarries, logging camps, orchards and
        /// drying racks take the free place that suits them best. Every kind gets its first slot before any gets a second, so that
        /// each shows while there is room. Returns the low three bits of each use, the fourth in high and the states in states.
        /// </summary>
        private static int Deal(WorldMap map, int tile, int town, in Worked w, out int states, out int high)
        {
            var order = new int[7];
            for (int k = 0; k < 7; k++) order[k] = -1;
            byte anchor = Place(1, map.Rivers[3][tile], map.Flows[3][tile], false);
            Cover(map, tile, (anchor & 7) >= 6 ? 0 : (anchor & 7) + 1, 7, order);
            var places = new int[7];
            var rank = new int[7];
            for (int k = 0; k < 7; k++)
            {
                int n = tile * 7 + k;
                HexZoom.Land land = map.Lands[4][n];
                int worse = land <= HexZoom.Land.ShallowWater ? 3 : Bare(land) ? 2 : map.Resources[4][n] != Resource.None ? 1 : 0;
                places[k] = k;
                rank[k] = worse * 8 + 6 - order[k];
            }
            Array.Sort(places, (a, b) => rank[a] != rank[b] ? rank[a].CompareTo(rank[b]) : a.CompareTo(b));

            BuiltLand[] kinds = { w.Field, w.Pasture, w.Camp };
            BuiltLand[] grounds = { w.Fishing, w.Mine, w.Quarry, w.Logging, w.Orchard, w.Racks };
            int bits = 0, fourth = 0, marks = 0, taken = 0;
            bool Take(int k, Use use, LandState state)
            {
                HexZoom.Land land = map.Lands[4][tile * 7 + k];
                if ((town >> k & 1) != 0 || (taken >> k & 1) != 0 || land <= HexZoom.Land.ShallowWater && use != Use.Fishing
                    || use is Use.Farm or Use.Pasture or Use.Orchard && Bare(land)) return false;
                taken |= 1 << k;
                bits |= ((int)use & 7) << 3 * k;
                fourth |= ((int)use >> 3) << k;
                marks |= (int)state << 3 * k;
                return true;
            }

            var left = new List<(int kind, int slot)>();
            void Home(int kind, int i)
            {
                if (i >= Homes[kind].Length || !Take(places[Homes[kind][i]], kinds[kind].Use, kinds[kind].Slots[i])) left.Add((kind, i));
            }
            // What is tied to the ground: fishing to the water, mines and quarries to the deposits and hills, logging to the woods.
            void Ground(BuiltLand ground, int i)
            {
                int child = -1;
                double best = 0;
                for (int k = 0; k < 7; k++)
                {
                    if ((town >> k & 1) != 0 || (taken >> k & 1) != 0) continue;
                    double suits = Suits(map, ground.Use, tile * 7 + k);
                    if (suits > best) { best = suits; child = k; }
                }
                if (child >= 0) Take(child, ground.Use, ground.Slots[i]);
            }

            // The first of each kind, then the rest.
            for (int kind = 0; kind < kinds.Length; kind++)
                if (kinds[kind].Count > 0) Home(kind, 0);
            foreach (BuiltLand ground in grounds)
                if (ground.Count > 0) Ground(ground, 0);
            for (int kind = 0; kind < kinds.Length; kind++)
                for (int i = 1; i < kinds[kind].Count; i++) Home(kind, i);
            foreach (BuiltLand ground in grounds)
                for (int i = 1; i < ground.Count; i++) Ground(ground, i);

            // What has no place of its own left: what still stands before what has been let go, lower slots first.
            left.Sort((a, b) =>
            {
                bool gone = kinds[a.kind].Slots[a.slot] >= LandState.Scrub, other = kinds[b.kind].Slots[b.slot] >= LandState.Scrub;
                return gone != other ? gone.CompareTo(other) : a.slot != b.slot ? a.slot.CompareTo(b.slot) : a.kind.CompareTo(b.kind);
            });
            foreach (var (kind, slot) in left)
                foreach (int k in places)
                    if (Take(k, kinds[kind].Use, kinds[kind].Slots[slot])) break;
            states = marks;
            high = fourth;
            return bits;
        }

        /// <summary>How well a kind of work suits a level 4 hex: 0 for not at all.</summary>
        private static double Suits(WorldMap map, Use use, int n)
        {
            HexZoom.Land land = map.Lands[4][n];
            bool water = land <= HexZoom.Land.ShallowWater;
            bool river = (map.Rivers[4][n] & 63) != 0;
            bool deposit = map.Resources[4][n] != Resource.None;
            bool woods = land == HexZoom.Land.Forest || land == HexZoom.Land.Jungle;
            bool high = land >= HexZoom.Land.Hill && land <= HexZoom.Land.Peak;
            double own = (uint)(n * 2654435761u) / (double)uint.MaxValue * 0.5; // a fixed order of the hex's own between equals
            if (use == Use.Fishing) return own + (water ? 4 : river ? 3 : 0.5);
            if (water) return 0;
            if (use == Use.Orchard) return own + (deposit ? 0.5 : high ? 1 : 3); // gentle ground
            if (use == Use.Racks) return own + (deposit ? 0.5 : 2);
            if (use == Use.Logging) return own + (deposit ? 0.5 : woods ? 3 : land == HexZoom.Land.Swamp ? 2 : 1);
            return own + (deposit ? 4 : high ? 2 : 1); // mines and quarries
        }

        /// <summary>What a field grows, by its warmth (tenths of a degree) and rain (mm a year): 0 wheat, 1 barley, 2 millet, 3 rice.</summary>
        public static byte Crop(int temperature, int rain, bool water) => (byte)Crops.Of(temperature, rain, water);

        private static byte Borders(int[] nb, byte[] owner, int n)
        {
            if (owner[n] == 0) return 0;
            byte bits = 0;
            for (int s = 0; s < 6; s++)
                if (owner[nb[n * 6 + s]] != owner[n]) bits |= (byte)(1 << s);
            return bits;
        }

        /// <summary>
        /// How good each road tile is: its owner's best road technology, and for a stretch nobody owns, that of the road it joins (spread along
        /// the roads, so a road keeps one width between two towns).
        /// </summary>
        private static byte[] RoadClasses(int[] nb3, byte[] owner, byte[] roads, int[] byRace)
        {
            var cls = new byte[roads.Length];
            var known = new bool[roads.Length];
            var queue = new Queue<int>();
            for (int n = 0; n < roads.Length; n++)
                if (roads[n] != 0 && owner[n] != 0)
                {
                    cls[n] = (byte)byRace[owner[n] - 1];
                    known[n] = true;
                    queue.Enqueue(n);
                }
            while (queue.Count > 0)
            {
                int n = queue.Dequeue();
                for (int s = 0; s < 6; s++)
                {
                    if ((roads[n] & (1 << (s + 1))) == 0) continue;
                    int next = nb3[n * 6 + s];
                    if (known[next]) continue;
                    known[next] = true;
                    cls[next] = cls[n];
                    queue.Enqueue(next);
                }
            }
            return cls;
        }

        // ---- Where a settlement stands ----

        // The side of a river's hex to put a road junction towards: on the bank with most of the roads' sides.
        private static byte RoadBank(byte river, byte roads, byte otherwise)
        {
            int water = river & 63, links = (roads >> 1) & 63, best = -1;
            byte pick = otherwise;
            for (int c = 0; c < 6; c++)
            {
                if ((water & (1 << c)) != 0) continue;
                int same = 0;
                for (int side = 0; side < 6; side++)
                    if ((links & (1 << side)) != 0 && !Roads.Crosses(water, c, side)) same++;
                if (same > best) (best, pick) = (same, (byte)c);
            }
            return pick;
        }

        /// <summary>
        /// Chooses where in its hex a settlement stands so that its picture clears the river: the middle if there is no river, else the spot
        /// (the middle or a point towards one of the six sides) with the most room between it and every branch of the river, which runs from the middle to
        /// the side it crosses, as wide as its flow makes it (the shader's river_wide, with room for the way it wanders).
        /// </summary>
        public static byte Place(int size, byte river, byte flow, bool capital)
        {
            int sides = river & 63;
            double half = HalfSize[Math.Clamp(size, 1, 5)];
            int best = 6;
            double bestRoom = half;
            if (sides != 0)
            {
                double wide = RiverHalfWidth(flow);
                bestRoom = double.NegativeInfinity;
                for (int c = 6; c >= 0; c--) // the middle first, so on a tie it keeps the middle
                {
                    double px = c == 6 ? 0 : Away * Math.Cos(c * Math.PI / 3), py = c == 6 ? 0 : Away * Math.Sin(c * Math.PI / 3);
                    double room = double.PositiveInfinity;
                    for (int s = 0; s < 6; s++)
                    {
                        if ((sides & (1 << s)) == 0) continue;
                        double qx = 0.5 * Math.Cos(s * Math.PI / 3), qy = 0.5 * Math.Sin(s * Math.PI / 3);
                        room = Math.Min(room, DistanceToSegment(px, py, 0, 0, qx, qy) - wide - 0.14);
                    }
                    double fits = Math.Min(room, c == 6 ? half : Math.Min(half, 0.47 - Away));
                    if (fits > bestRoom + 1e-9) { bestRoom = fits; best = c; }
                }
            }
            double scale = Math.Clamp(bestRoom / half, 0.35, 1.0);
            int fit = (int)Math.Round(scale * 15);
            return (byte)(best | (capital ? 8 : 0) | fit << 4);
        }

        /// <summary>Half as wide as a river with this flow code is, in hexes (the shader's river_wide on level 3).</summary>
        public static double RiverHalfWidth(int code)
        {
            double wide = 0.00061 * Math.Pow(2, 0.43 * (8.0 + code / 16.0));
            return wide / Math.Sqrt(Math.Sqrt(1.0 + Math.Pow(wide / 0.26, 4))) * (0.4 + 0.15 * 3);
        }

        private static double DistanceToSegment(double px, double py, double ax, double ay, double bx, double by)
        {
            double dx = bx - ax, dy = by - ay;
            double t = Math.Clamp(((px - ax) * dx + (py - ay) * dy) / (dx * dx + dy * dy), 0, 1);
            return Math.Sqrt((px - ax - t * dx) * (px - ax - t * dx) + (py - ay - t * dy) * (py - ay - t * dy));
        }
    }
}
