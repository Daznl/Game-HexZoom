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
    /// The second half of the rows holds the fields, laid out the same way: R how much of the hex is farmed (on level 3 its farmers,
    /// 0 to 6, as 0 to 255), G the crop (0 wheat, 1 barley, 2 millet, 3 rice), B irrigated (bit 0).
    /// </summary>
    public readonly struct Farm
    {
        public readonly int Tile;       // a level 3 hex
        public readonly byte Farmers;
        public readonly bool Irrigated;
        public Farm(int tile, byte farmers, bool irrigated) { Tile = tile; Farmers = farmers; Irrigated = irrigated; }
    }

    public sealed class FolkMap
    {
        public const int Wide = 2048;
        public int Rows;
        public int RowLevel1, RowLevel2, RowLevel3;
        public byte[] Pixels;

        /// <summary>How far from the middle a settlement stands when the river is in the way, in hex widths.</summary>
        public const double Away = 0.26;
        /// <summary>The half-width of what each size's picture shows (not its see-through edge), in hex widths, when it has all the room. The shader's CANVAS is that over how much of the picture it fills.</summary>
        public static readonly double[] HalfSize = { 0, 0.18, 0.245, 0.30, 0.34, 0.36 };

        public static int RowsFor(int hexes) => (hexes + Wide - 1) / Wide;

        public static FolkMap Build(PlanetWorld planet, IReadOnlyList<TownInfo> towns, byte[] owner, byte[] roads, int[] roadClassByRace, IReadOnlyCollection<int> huntedOut, IReadOnlyCollection<int> thinned,
            IReadOnlyList<Farm> farms)
        {
            WorldMap map = planet.Source.Map;
            int[] nb3 = map.Neighbours[3], nb2 = map.Neighbours[2], nb1 = map.Neighbours[1];
            int n3 = nb3.Length / 6, n2 = nb2.Length / 6, n1 = nb1.Length / 6;
            var folk = new FolkMap { RowLevel3 = 0, RowLevel2 = RowsFor(n3), RowLevel1 = RowsFor(n3) + RowsFor(n2) };
            int half = folk.RowLevel1 + RowsFor(n1);
            folk.Rows = 2 * half;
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
                if (tier[n] == 0 && roads[n] != 0 && (rivers[n] & 63) != 0) anchor[n] = Place(1, rivers[n], flows[n], false);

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
            AddFields(map, px, folk, half, n3, n2, farms);
            return folk;
        }

        private static void AddFields(WorldMap map, byte[] px, FolkMap folk, int half, int n3, int n2, IReadOnlyList<Farm> farms)
        {
            var share = new int[n2];
            var crop = new byte[n2];
            var watered = new byte[n2];
            int[] temperatures = map.Temperatures[3], rains = map.Rains[3];
            foreach (Farm farm in farms)
            {
                int n = farm.Tile, at = ((half + folk.RowLevel3) * Wide + n) * 4;
                byte grows = Crop(temperatures[n], rains[n], farm.Irrigated || (map.Rivers[3][n] & 63) != 0);
                px[at] = (byte)(Math.Min((int)farm.Farmers, 6) * 255 / 6);
                px[at + 1] = grows;
                px[at + 2] = (byte)(farm.Irrigated ? 1 : 0);
                share[n / 7] += px[at];
                crop[n / 7] = grows;
                if (farm.Irrigated) watered[n / 7] = 1;
            }
            var share1 = new int[(n2 + 6) / 7];
            for (int m = 0; m < n2; m++)
            {
                if (share[m] == 0) continue;
                int at = ((half + folk.RowLevel2) * Wide + m) * 4;
                px[at] = (byte)Math.Max(1, share[m] / 7);
                px[at + 1] = crop[m];
                px[at + 2] = watered[m];
                share1[m / 7] += px[at];
                int up = ((half + folk.RowLevel1) * Wide + m / 7) * 4;
                px[up] = (byte)Math.Max(1, share1[m / 7] / 7);
                px[up + 1] = crop[m];
            }
        }

        /// <summary>What a field grows, by its warmth (tenths of a degree) and rain (mm a year): 0 wheat, 1 barley, 2 millet, 3 rice.</summary>
        public static byte Crop(int temperature, int rain, bool water)
        {
            if (temperature < 80) return 1;
            if (temperature >= 200 && (rain >= 1400 || water && rain >= 900)) return 3;
            if (temperature >= 180 && rain < 700) return 2;
            return 0;
        }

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
