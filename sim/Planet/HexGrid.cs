using System;
using System.Collections.Generic;
using System.Numerics;
using HexZoom;
using static MapData;

namespace SimPlanet
{
    // The hex planet as the simulation's grid: one tile is one level 3 hex, with 6 neighbours and no edges (walk far
    // enough in any direction and you are home). Tiles are numbered as Hex Zoom numbers them (Planet.NumberOf), and
    // a tile's two numbers are where the game's textures keep it: x = n % 2048, y = n / 2048.
    //
    // Sides 0 to 5 are HexDirection's, anticlockwise from east: E, NE, NW, W, SW, SE. Everything in the hot loops
    // (steps, neighbours, reach, the next step) is whole numbers and table lookups.
    //
    // Hex Zoom's own frame is turned 2 x 19.1 degrees from the map's on level 3, so "north" and the compass are worked
    // out in the map's frame (north is +Y of Planet.Position), as the game shows it.
    public sealed class HexGrid : IGrid
    {
        public const int Level = 3;
        public const int Row = 2048;

        public Planet Planet { get; }
        public int Radius => Planet.Radius;

        private readonly int count;
        private readonly int[] nb;       // tile n's neighbour in side d at 6n + d (the planet wraps)
        private readonly int[] hq, hr;   // the tile's hex on level 3, axial
        private readonly int[] copyQ, copyR; // where the copies of the map are: 0 first, then the rest by size
        private readonly int nearestCopy;  // hex length of the nearest copy other than 0
        private readonly Complex mapTurn;  // turns a level 3 offset into the map's frame (unit length)

        private static readonly int[] StepQ = { 1, 0, -1, -1, 0, 1 };
        private static readonly int[] StepR = { 0, 1, 1, 0, -1, -1 };

        public HexGrid(Planet planet)
        {
            Planet = planet;
            count = checked((int)planet.CountAt(Level));
            nb = planet.NeighbourTables(Level)[Level];

            hq = new int[count];
            hr = new int[count];
            int roots = (int)planet.CountAt(1);
            for (int root = 0; root < roots; root++)
            {
                Hex one = Hex.FromSpiralIndex(root);
                for (int a = 0; a < 7; a++)
                {
                    Hex two = one.Child(a);
                    for (int b = 0; b < 7; b++)
                    {
                        Hex three = two.Child(b);
                        int n = (root * 7 + a) * 7 + b;
                        hq[n] = three.Q;
                        hr[n] = three.R;
                    }
                }
            }

            // The map repeats every period; its copies are the period times any hex (Planet.Wrap does the same).
            Hex period = new Hex(planet.Radius + 1, planet.Radius).Child(0).Child(0);
            var copies = new List<(int q, int r, int length)>();
            foreach (Hex c in new Hex(0, 0).Within(3))
            {
                Hex at = c.Times(period);
                copies.Add((at.Q, at.R, at.Length));
            }
            copies.Sort((a, b) => a.length != b.length ? a.length.CompareTo(b.length) : a.q != b.q ? a.q.CompareTo(b.q) : a.r.CompareTo(b.r));
            copyQ = new int[copies.Count];
            copyR = new int[copies.Count];
            for (int i = 0; i < copies.Count; i++) { copyQ[i] = copies[i].q; copyR[i] = copies[i].r; }
            nearestCopy = copies[1].length;

            Complex zoom = new Hex(2, 1).Position;
            Complex unit = zoom / zoom.Magnitude;
            mapTurn = unit * unit; // level 3 is the map's frame turned by this
        }

        // ---- Places ----

        public bool Contains(int x, int y) => x >= 0 && x < Row && y >= 0 && y * Row + x < count;

        public int Count => count;

        public int Index(int x, int y)
        {
            if (!Contains(x, y)) throw new ArgumentOutOfRangeException(nameof(x), $"({x}, {y}) is not a tile of this planet.");
            return y * Row + x;
        }

        public (int x, int y) TileAt(int index)
        {
            if (index < 0 || index >= count) throw new ArgumentOutOfRangeException(nameof(index));
            return (index % Row, index / Row);
        }

        private int N(int x, int y) => Index(x, y);
        private static (int x, int y) Name(int n) => (n % Row, n / Row);

        // ---- Offsets: the shortest way from one tile to another ----

        // The offset (dq, dr) from a to b by the shortest way round, in hex length; the first copy wins a tie.
        private (int q, int r) ShortestWay(int a, int b)
        {
            int dq = hq[b] - hq[a], dr = hr[b] - hr[a];
            int best = Length(dq, dr);
            if (best * 2 <= nearestCopy) return (dq, dr); // no other copy can be nearer
            int bq = dq, br = dr;
            for (int i = 1; i < copyQ.Length; i++)
            {
                int q = dq - copyQ[i], r = dr - copyR[i];
                int length = Length(q, r);
                if (length < best) { best = length; bq = q; br = r; }
            }
            return (bq, br);
        }

        // The same, by straight-line length (the Eisenstein norm q*q + q*r + r*r), for what is "nearest" to the eye.
        private (int q, int r) NearestWay(int a, int b)
        {
            int dq = hq[b] - hq[a], dr = hr[b] - hr[a];
            long best = Norm(dq, dr);
            int bq = dq, br = dr;
            // another copy is at least 0.866 of its hex length away, so none is nearer when 4 x norm <= 0.75 x length squared
            if (best * 16 <= 3L * nearestCopy * nearestCopy) return (bq, br);
            for (int i = 1; i < copyQ.Length; i++)
            {
                int q = dq - copyQ[i], r = dr - copyR[i];
                long norm = Norm(q, r);
                if (norm < best) { best = norm; bq = q; br = r; }
            }
            return (bq, br);
        }

        private static int Length(int q, int r) => (Math.Abs(q) + Math.Abs(r) + Math.Abs(q + r)) / 2;
        private static long Norm(int q, int r) => (long)q * q + (long)q * r + (long)r * r;

        // ---- How far apart ----

        public int Steps(int ax, int ay, int bx, int by)
        {
            var (q, r) = ShortestWay(N(ax, ay), N(bx, by));
            return Length(q, r);
        }

        public float Straight(int ax, int ay, int bx, int by)
        {
            var (q, r) = NearestWay(N(ax, ay), N(bx, by));
            return (float)Math.Sqrt(Norm(q, r));
        }

        // A box makes no sense on hexes: the round area of that many steps, so the same as Steps.
        public int Box(int ax, int ay, int bx, int by) => Steps(ax, ay, bx, by);

        // The middle of a group: the average of each tile's offset from the first (so a group across the joined edge
        // is not pulled apart), then the tile nearest to it (the first on a tie). Whole numbers all the way.
        public GenericCoordinate Central(IReadOnlyList<GenericCoordinate> tiles)
        {
            if (tiles == null || tiles.Count == 0) throw new ArgumentException("No tiles to find the middle of.", nameof(tiles));
            int first = N(tiles[0].x, tiles[0].y);
            var offsets = new (int q, int r)[tiles.Count];
            long sq = 0, sr = 0;
            for (int i = 0; i < tiles.Count; i++)
            {
                offsets[i] = ShortestWay(first, N(tiles[i].x, tiles[i].y));
                sq += offsets[i].q;
                sr += offsets[i].r;
            }
            GenericCoordinate best = null;
            long bestLength = long.MaxValue;
            for (int i = 0; i < tiles.Count; i++)
            {
                long dq = offsets[i].q * (long)tiles.Count - sq, dr = offsets[i].r * (long)tiles.Count - sr;
                long length = (Math.Abs(dq) + Math.Abs(dr) + Math.Abs(dq + dr)) / 2;
                if (length < bestLength) { bestLength = length; best = tiles[i]; }
            }
            return best;
        }

        // ---- Neighbours ----

        public int Sides => 6;

        public (int x, int y) Neighbour(int x, int y, int side) => Name(nb[N(x, y) * 6 + side]);

        public int Opposite(int side) => (side + 3) % 6;

        public int SideTo(int ax, int ay, int bx, int by)
        {
            int a = N(ax, ay), b = N(bx, by);
            for (int side = 0; side < 6; side++)
                if (nb[a * 6 + side] == b) return side;
            return -1;
        }

        public IEnumerable<(int x, int y)> Neighbours(int x, int y)
        {
            int n = N(x, y);
            for (int side = 0; side < 6; side++) yield return Name(nb[n * 6 + side]);
        }

        // A hex touches only by its sides.
        public IEnumerable<(int x, int y)> Touching(int x, int y) => Neighbours(x, y);

        // ---- Within reach ----

        // From the middle outwards, ring by ring.
        public IEnumerable<(int x, int y)> Within(int x, int y, int reach)
        {
            int n = N(x, y);
            if (reach < 0) yield break;
            // Past half the planet a ring meets itself from the other side: then list each tile once.
            HashSet<int> seen = reach * 2 + 1 >= nearestCopy ? new HashSet<int>() : null;
            if (seen == null || seen.Add(n)) yield return Name(n);
            for (int k = 1; k <= reach; k++)
                foreach (int t in RingTiles(n, k))
                    if (seen == null || seen.Add(t)) yield return Name(t);
        }

        public IEnumerable<(int x, int y)> Ring(int x, int y, int steps)
        {
            int n = N(x, y);
            if (steps == 0) { yield return Name(n); yield break; }
            if (steps < 0) yield break;
            // Past half the planet the walk round the ring meets tiles that are nearer by the other way: those are not on it.
            bool wraps = steps * 2 + 1 >= nearestCopy;
            HashSet<int> seen = wraps ? new HashSet<int>() : null;
            foreach (int t in RingTiles(n, steps))
            {
                if (wraps)
                {
                    var (q, r) = ShortestWay(n, t);
                    if (Length(q, r) != steps || !seen.Add(t)) continue;
                }
                yield return Name(t);
            }
        }

        // The ring k steps out: from the tile k steps east, anticlockwise.
        private IEnumerable<int> RingTiles(int n, int k)
        {
            int at = n;
            for (int i = 0; i < k; i++) at = nb[at * 6];
            for (int side = 0; side < 6; side++)
            {
                int walk = (side + 2) % 6;
                for (int i = 0; i < k; i++)
                {
                    yield return at;
                    at = nb[at * 6 + walk];
                }
            }
        }

        // There are no boxes on hexes: the same round area as Within.
        public IEnumerable<(int x, int y)> WithinBox(int x, int y, int reach) => Within(x, y, reach);

        // A disc of that many steps: 37 hexes at 3, the same as the square map's disc of radius 3 (dx*dx + dy*dy <= 12).
        public IEnumerable<(int x, int y)> WithinCircle(int x, int y, int radius) => Within(x, y, radius);

        // ---- Going places ----

        // The neighbour that gets nearest by the shortest way; of two as good, the one that leaves the straighter line.
        public (int x, int y) StepTowards(int x, int y, int tx, int ty)
        {
            int a = N(x, y), b = N(tx, ty);
            if (a == b) return (x, y);
            var (q, r) = ShortestWay(a, b);
            int bestSide = 0, bestLength = int.MaxValue;
            long bestNorm = long.MaxValue;
            for (int side = 0; side < 6; side++)
            {
                int rq = q - StepQ[side], rr = r - StepR[side];
                int length = Length(rq, rr);
                long norm = Norm(rq, rr);
                if (length < bestLength || (length == bestLength && norm < bestNorm))
                {
                    bestSide = side; bestLength = length; bestNorm = norm;
                }
            }
            return Name(nb[a * 6 + bestSide]);
        }

        public IEnumerable<(int x, int y)> Walk(int ax, int ay, int bx, int by)
        {
            int x = ax, y = ay;
            while (x != bx || y != by)
            {
                (x, y) = StepTowards(x, y, bx, by);
                yield return (x, y);
            }
        }

        public (int x, int y) Along(int ax, int ay, int bx, int by, float along)
        {
            int a = N(ax, ay);
            var (q, r) = ShortestWay(a, N(bx, by));
            return TileFrom(a, Hex.At((q + r * new Complex(0.5, Math.Sqrt(3) / 2)) * along));
        }

        // angle in radians from east, anticlockwise, in the map's frame.
        public (int x, int y) OnBearing(int x, int y, double angle, int distance)
        {
            int a = N(x, y);
            Complex way = Complex.FromPolarCoordinates(distance, angle) * mapTurn;
            return TileFrom(a, Hex.At(way));
        }

        // The tile at a hex offset (on level 3's own grid) from a tile, wrapped.
        private (int x, int y) TileFrom(int a, Hex offset)
        {
            Hex target = new Hex(hq[a] + offset.Q, hr[a] + offset.R);
            return Name((int)Planet.NumberOf(Planet.Wrap(Level, target)));
        }

        private static readonly string[] Points = { "east", "north-east", "north", "north-west", "west", "south-west", "south", "south-east" };

        // Which way b lies from a by the shortest way, in the map's frame: north is +Y, east +X. Eight points.
        public string Compass(int ax, int ay, int bx, int by)
        {
            int a = N(ax, ay), b = N(bx, by);
            if (a == b) return "";
            var (q, r) = NearestWay(a, b);
            Complex way = (q + r * new Complex(0.5, Math.Sqrt(3) / 2)) / mapTurn;
            double angle = Math.Atan2(way.Imaginary, way.Real) * 180 / Math.PI;
            int i = (int)Math.Round(((angle + 360) % 360) / 45) % 8;
            return Points[i];
        }

        // ---- For the bridge ----

        /// <summary>The tile a Hex Zoom number names, by its two numbers.</summary>
        public static (int x, int y) NameOf(int number) => Name(number);

        /// <summary>The planet's own tile number for a tile.</summary>
        public int NumberOf(int x, int y) => N(x, y);

        /// <summary>The neighbour of a tile by number.</summary>
        public int NeighbourNumber(int number, int side) => nb[number * 6 + side];
    }
}
