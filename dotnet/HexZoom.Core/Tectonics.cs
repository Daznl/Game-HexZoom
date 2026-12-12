using System;
using System.Collections.Generic;

namespace HexZoom
{
    /// <summary>
    /// The crust's history, run round by round: plates shift and turn, new ocean floor forms where they part, ocean floor dives
    /// under what it meets, continents that collide pile up, and large plates split. Each plate keeps its crust in a frame of
    /// its own that moves with it, so carrying it along never blurs its shape. All in whole numbers.
    /// </summary>
    public sealed class Tectonics
    {
        /// <summary>A normal continent's crust. Stretched crust is thinner, crumpled crust thicker.</summary>
        public const int Normal = 100;

        public struct Crust
        {
            public bool Land;      // continental crust, else ocean floor
            public short Thick;    // continental only
            public short Born;     // the round ocean floor formed in
            public short Struck;   // the last round a collision thickened it, or 0
            public bool Core;      // part of a craton: old, cold, strong crust that doesn't tear
        }

        private const int Thickest = 600, Spreads = 135, ShelfReach = 7, Unit = 1024;

        private sealed class Plate
        {
            public int Centre;               // the hex its frame is measured from
            public long Tx, Ty;              // how far it has moved, in thousandths of a half hex
            public int Angle;                // how far it has turned, in thousandths of a degree
            public int Vx, Vy, Spin;         // the same, per round
            public Crust[] Cells = null!;    // by place in its frame
            public bool[] Has = null!;
            public int Size;
            public int Settled;              // the round until which it holds its course
            public int Rank;                 // of two plates meeting, the lower rank rides over the other
            public int Cos, Sin;             // of Angle, times Unit
        }

        private readonly int _n, _span;
        private readonly int[] _nb;
        private readonly Hex[] _hex;         // each cell's coordinates, the nearest copy to the middle
        private readonly int[] _wrapped;     // the cell at any coordinates within _span of the middle
        private readonly int _reach;         // no frame reaches further than this from its centre, in steps
        private ulong _state;
        private readonly List<Plate> _plates = new List<Plate>();

        /// <summary>For each hex: which plate it's on, after the last round.</summary>
        public int[] PlateOf { get; }
        /// <summary>For each hex: its crust, after the last round.</summary>
        public Crust[] Ground { get; }
        public int Round { get; private set; }
        public int PlateCount => _plates.Count;
        /// <summary>How a plate moved in the last round, in thousandths of a half hex, at a hex.</summary>
        public void Velocity(int cell, out int x, out int y)
        {
            Plate p = _plates[PlateOf[cell]];
            Hex away = _hex[Cell(_hex[cell] - _hex[p.Centre] - Moved(p))];
            long ax = (2L * away.Q + away.R) * 1000, ay = away.R * 1732L;
            x = (int)(p.Vx - ay * p.Spin / 57296);
            y = (int)(p.Vy + ax * p.Spin / 57296);
        }

        /// <param name="neighbours">Six per hex.</param>
        /// <param name="cells">Each hex's coordinates on its grid.</param>
        /// <param name="wrap">Which hex is at any coordinates.</param>
        /// <param name="start">Which hexes start as continent.</param>
        public Tectonics(int[] neighbours, Hex[] cells, Func<Hex, int> wrap, bool[] start, bool[] cores, int plates, ulong seed)
        {
            _nb = neighbours;
            _n = cells.Length;
            _state = seed;
            _hex = cells;
            int widest = 0;
            foreach (Hex h in cells) widest = Math.Max(widest, h.Length);
            _reach = widest * 85 / 100;
            _span = widest * 2 + 2;
            int side = _span * 2 + 1;
            _wrapped = new int[side * side];
            for (int q = -_span; q <= _span; q++)
                for (int r = -_span; r <= _span; r++)
                    _wrapped[(q + _span) * side + r + _span] = wrap(new Hex(q, r));
            PlateOf = new int[_n];
            Ground = new Crust[_n];
            for (int c = 0; c < _n; c++) Ground[c] = new Crust { Land = start[c], Core = start[c] && cores[c], Thick = (short)(start[c] ? Normal : 0) };
            Begin(plates);
        }

        private int Below(int n)
        {
            ulong value = HexWorld.Mix(_state);
            unchecked { _state += 0x9E3779B97F4A7C15; }
            return (int)(value % (ulong)n);
        }

        private int Cell(Hex at)
        {
            int q = Math.Clamp(at.Q, -_span, _span), r = Math.Clamp(at.R, -_span, _span);
            return _wrapped[(q + _span) * (_span * 2 + 1) + r + _span];
        }

        private static long Divide(long a, long b) => a >= 0 ? (a + b / 2) / b : -((-a + b / 2) / b);

        private static Hex Rounded(long x, long y)
        {
            // x = (2q + r) * 1000, y = r * 1732
            long r = y * 1000 / 1732, q = (x - r) / 2; // both in thousandths of a hex
            long s = -q - r;
            long rq = Divide(q, 1000), rr = Divide(r, 1000), rs = Divide(s, 1000);
            long dq = Math.Abs(rq * 1000 - q), dr = Math.Abs(rr * 1000 - r), ds = Math.Abs(rs * 1000 - s);
            if (dq > dr && dq > ds) rq = -rr - rs;
            else if (dr > ds) rr = -rq - rs;
            return new Hex((int)rq, (int)rr);
        }

        private static Hex Moved(Plate p) => Rounded(p.Tx, p.Ty);

        /// <summary>Where in a plate's frame the world hex is, or -1 if the plate can't reach it.</summary>
        private int Key(Plate p, int cell)
        {
            Hex away = _hex[Cell(_hex[cell] - _hex[p.Centre] - Moved(p))];
            if (away.Length > _reach) return -1;
            long x = (2L * away.Q + away.R) * 1000, y = away.R * 1732L;
            Hex own = Rounded((x * p.Cos + y * p.Sin) / Unit, (y * p.Cos - x * p.Sin) / Unit);
            return own.Length > _reach ? -1 : Cell(own);
        }

        // Bhaskara's sine, in whole numbers: within 0.2 % of the real one.
        private static int Sine(int milli)
        {
            long a = ((milli % 360000) + 360000) % 360000;
            int sign = 1;
            if (a >= 180000) { a -= 180000; sign = -1; }
            long p = a * (180000 - a);
            return (int)(sign * (4 * p * Unit / (40500L * 1000000 - p)));
        }

        private static void Turn(Plate p)
        {
            p.Sin = Sine(p.Angle);
            p.Cos = Sine(p.Angle + 90000);
        }

        private void Wander(Plate p)
        {
            p.Vx = Below(9001) - 4500;
            p.Vy = Below(9001) - 4500;
            p.Spin = Below(4001) - 2000;
        }

        /// <summary>The middle of a set of hexes, measured the short way round from the first.</summary>
        private int Middle(List<int> cells)
        {
            long q = 0, r = 0;
            Hex first = _hex[cells[0]];
            foreach (int c in cells)
            {
                Hex away = _hex[Cell(_hex[c] - first)];
                q += away.Q;
                r += away.R;
            }
            return Cell(first + new Hex((int)Divide(q, cells.Count), (int)Divide(r, cells.Count)));
        }

        /// <summary>A new plate made of these hexes, as they lie now.</summary>
        private Plate Make(List<int> cells)
        {
            var p = new Plate { Rank = Below(1 << 30), Centre = Middle(cells), Cells = new Crust[_n], Has = new bool[_n] };
            Turn(p);
            foreach (int c in cells)
            {
                int key = Key(p, c);
                if (key < 0) continue;
                p.Cells[key] = Ground[c];
                p.Has[key] = true;
            }
            p.Size = cells.Count;
            return p;
        }

        /// <summary>Grows a region from each seed through the hexes allowed, ragged because each step is only taken sometimes.</summary>
        private int[] Grow(List<int> seeds, int[] pace, Func<int, bool> allowed, bool whole = false)
        {
            var owner = new int[_n];
            Array.Fill(owner, -1);
            var queue = new Queue<int>();
            for (int i = 0; i < seeds.Count; i++)
            {
                owner[seeds[i]] = i;
                queue.Enqueue(seeds[i]);
            }
            while (queue.Count > 0)
            {
                int cell = queue.Dequeue();
                bool open = false;
                for (int d = 0; d < 6; d++)
                {
                    int next = _nb[cell * 6 + d];
                    if (owner[next] >= 0 || !allowed(next)) continue;
                    if (Below(100) < pace[owner[cell]])
                    {
                        owner[next] = owner[cell];
                        queue.Enqueue(next);
                        if (!whole || !Ground[next].Core) continue;
                        var core = new List<int> { next };
                        for (int i = 0; i < core.Count; i++)
                            for (int e = 0; e < 6; e++)
                            {
                                int more = _nb[core[i] * 6 + e];
                                if (owner[more] >= 0 || !Ground[more].Core || !allowed(more)) continue;
                                owner[more] = owner[cell];
                                queue.Enqueue(more);
                                core.Add(more);
                            }
                    }
                    else open = true;
                }
                if (open) queue.Enqueue(cell);
            }
            return owner;
        }

        private void Begin(int plates)
        {
            var seeds = new List<int>();
            var pace = new int[plates];
            for (int i = 0; i < plates; i++)
            {
                int c;
                do c = Below(_n); while (seeds.Contains(c));
                seeds.Add(c);
                pace[i] = 15 + Below(75);
            }
            int[] owner = Grow(seeds, pace, _ => true);
            var cells = new List<int>[plates];
            for (int i = 0; i < plates; i++) cells[i] = new List<int>();
            for (int c = 0; c < _n; c++) cells[owner[c]].Add(c);
            foreach (List<int> mine in cells)
            {
                Plate p = Make(mine);
                Wander(p);
                foreach (int c in mine) PlateOf[c] = _plates.Count;
                _plates.Add(p);
            }
        }

        public void Step()
        {
            Round++;
            int count = _plates.Count;
            foreach (Plate p in _plates)
            {
                p.Tx += p.Vx;
                p.Ty += p.Vy;
                p.Angle += p.Spin;
                Turn(p);
                p.Size = 0;
            }

            var owner = new int[_n];
            var keys = new int[count];
            var lost = new List<(int plate, int key)>();
            var kept = new List<(int plate, int key, int cell)>();
            var crushed = new int[count * count]; // hexes of continent each pair pushed together
            for (int c = 0; c < _n; c++)
            {
                int best = -1;
                for (int i = 0; i < count; i++)
                {
                    int key = keys[i] = Key(_plates[i], c);
                    if (key < 0 || !_plates[i].Has[key]) { keys[i] = -1; continue; }
                    if (best < 0) { best = i; continue; }
                    bool land = _plates[i].Cells[key].Land, other = _plates[best].Cells[keys[best]].Land;
                    // Continent rides over ocean floor. Alike, one whole plate rides over the other, so they never interleave.
                    if (land != other ? land : _plates[i].Rank < _plates[best].Rank) best = i;
                }
                owner[c] = best;
                if (best < 0) continue;
                Crust top = _plates[best].Cells[keys[best]];
                for (int i = 0; i < count; i++)
                {
                    if (i == best || keys[i] < 0) continue;
                    Crust under = _plates[i].Cells[keys[i]];
                    lost.Add((i, keys[i]));
                    if (!under.Land || !top.Land) continue;
                    top.Thick = (short)Math.Min(Thickest, top.Thick + under.Thick);
                    top.Struck = (short)Round;
                    crushed[Math.Min(i, best) * count + Math.Max(i, best)]++;
                }
                Ground[c] = top;
                _plates[best].Size++;
                kept.Add((best, keys[best], c));
            }

            Fill(owner);
            Array.Copy(owner, PlateOf, _n);
            Tidy();
            Settle();

            // Back into the frames: what went under is gone, and what's on top is as it is now.
            foreach ((int plate, int key) in lost) _plates[plate].Has[key] = false;
            foreach ((int plate, int key, int cell) in kept)
            {
                _plates[plate].Cells[key] = Ground[cell];
                _plates[plate].Has[key] = true;
            }
            // Crust that's changed plates or spread onto new ground goes into its plate's frame too.
            for (int c = 0; c < _n; c++)
            {
                Plate p = _plates[PlateOf[c]];
                int key = Key(p, c);
                if (key < 0) continue;
                p.Cells[key] = Ground[c];
                p.Has[key] = true;
            }

            // Continents that have run into each other hard stick together.
            for (int a = 0; a < count; a++)
                for (int b = a + 1; b < count; b++)
                {
                    if (crushed[a * count + b] * 25 < Math.Min(_plates[a].Size, _plates[b].Size)) continue;
                    Plate p = _plates[a], q = _plates[b];
                    if (Round < p.Settled && Round < q.Settled) continue;
                    long all = p.Size + q.Size + 1;
                    p.Vx = q.Vx = (int)(((long)p.Vx * p.Size + (long)q.Vx * q.Size) / all);
                    p.Vy = q.Vy = (int)(((long)p.Vy * p.Size + (long)q.Vy * q.Size) / all);
                    p.Spin = q.Spin = 0;
                }

            Reshuffle();
            if (Round % 8 == 0) Recentre();
        }

        /// <summary>Plates are torn along their edges, not dusted into each other: a stray hex joins what surrounds it.</summary>
        private void Tidy()
        {
            var near = new int[6];
            for (int pass = 0; pass < 2; pass++)
            {
                var next = (int[])PlateOf.Clone();
                for (int c = 0; c < _n; c++)
                {
                    int mine = 0, most = 0, other = -1;
                    for (int d = 0; d < 6; d++)
                    {
                        near[d] = PlateOf[_nb[c * 6 + d]];
                        if (near[d] == PlateOf[c]) mine++;
                    }
                    if (mine >= 3) continue;
                    for (int d = 0; d < 6; d++)
                    {
                        int count = 0;
                        for (int e = 0; e < 6; e++) if (near[e] == near[d]) count++;
                        if (near[d] != PlateOf[c] && count > most) (most, other) = (count, near[d]);
                    }
                    if (most > mine) next[c] = other;
                }
                Array.Copy(next, PlateOf, _n);
            }
            foreach (Plate p in _plates) p.Size = 0;
            foreach (int p in PlateOf) _plates[p].Size++;
        }

        /// <summary>A plate that has grown far from where its frame was measured gets a new one, round where it is now.</summary>
        private void Recentre()
        {
            var cells = new List<int>[_plates.Count];
            for (int i = 0; i < cells.Length; i++) cells[i] = new List<int>();
            for (int c = 0; c < _n; c++) cells[PlateOf[c]].Add(c);
            for (int i = 0; i < cells.Length; i++)
            {
                if (cells[i].Count == 0) continue;
                Plate old = _plates[i], p = Make(cells[i]);
                (p.Vx, p.Vy, p.Spin, p.Rank, p.Settled) = (old.Vx, old.Vy, old.Spin, old.Rank, old.Settled);
                _plates[i] = p;
            }
        }

        /// <summary>Hexes no plate covers: where plates have parted, hot rock wells up and makes new ocean floor.</summary>
        private void Fill(int[] owner)
        {
            var gaps = new List<int>();
            for (int c = 0; c < _n; c++) if (owner[c] < 0) gaps.Add(c);
            var same = new int[6];
            while (gaps.Count > 0)
            {
                var found = new List<(int cell, int plate, Crust crust)>();
                foreach (int c in gaps)
                {
                    int filled = 0, land = 0, from = -1, thick = 0;
                    for (int d = 0; d < 6; d++)
                    {
                        int next = _nb[c * 6 + d];
                        if (owner[next] < 0) continue;
                        same[filled++] = next;
                        if (Ground[next].Land) { land++; thick += Ground[next].Thick; }
                    }
                    if (filled == 0) continue;
                    from = same[Below(filled)];
                    // A lone hex missed inside a continent is rounding, not a rift.
                    Crust crust = land >= 5 ? new Crust { Land = true, Thick = (short)(thick / land) } : new Crust { Born = (short)Round };
                    found.Add((c, owner[from], crust));
                }
                foreach ((int cell, int plate, Crust crust) in found)
                {
                    owner[cell] = plate;
                    Ground[cell] = crust;
                    Plate p = _plates[plate];
                    p.Size++;
                    int key = Key(p, cell);
                    if (key < 0) continue;
                    p.Cells[key] = crust;
                    p.Has[key] = true;
                }
                gaps.RemoveAll(c => owner[c] >= 0);
                if (found.Count == 0) break;
            }
        }

        /// <summary>
        /// Crust too thick to hold itself up spreads sideways, and rain wears the high parts down and drops them round the edges.
        /// Neither makes or loses any continent: thickness only moves.
        /// </summary>
        private void Settle()
        {
            for (int pass = 0; pass < 6; pass++)
                for (int c = 0; c < _n; c++)
                {
                    if (!Ground[c].Land || Ground[c].Thick <= Spreads) continue;
                    int thinnest = -1;
                    int first = Below(6);
                    for (int i = 0; i < 6; i++)
                    {
                        int next = _nb[c * 6 + (first + i) % 6];
                        if (!Ground[next].Land && (LandBeside(next) < 2 || Fresh(next))) continue;
                        int there = Ground[next].Land ? Ground[next].Thick : 0;
                        if (thinnest < 0 || there < (Ground[thinnest].Land ? Ground[thinnest].Thick : 0)) thinnest = next;
                    }
                    if (thinnest < 0) continue;
                    int give = (Ground[c].Thick - Spreads + 1) / 2;
                    if (!Ground[thinnest].Land)
                    {
                        give = Math.Min(Ground[c].Thick / 2, Normal * 3 / 4); // enough to make new continent
                        Ground[thinnest] = new Crust { Land = true, Thick = 0, Struck = (short)Round };
                    }
                    Ground[c].Thick -= (short)give;
                    Ground[thinnest].Thick += (short)give;
                }
            // Stretched crust that's been left alone cools, thickens and fills with mud, so torn coasts heal.
            for (int c = 0; c < _n; c++)
                if (Ground[c].Land && Ground[c].Thick < Normal && Below(3) == 0) Ground[c].Thick += 2;
            Founder();
            // A patch of ocean floor nearly shut in by continent fills with its mud and becomes part of it, thin and low.
            for (int c = 0; c < _n; c++)
                if (!Ground[c].Land && !Fresh(c) && LandBeside(c) >= 4 && Below(3) == 0) Ground[c] = new Crust { Land = true, Thick = Normal * 6 / 10 };
            for (int c = 0; c < _n; c++)
            {
                if (!Ground[c].Land || Ground[c].Thick <= Normal + 10) continue;
                // Rain wears the high ground, and rivers carry it downhill until it reaches thin crust or the sea, where it
                // builds the coast out. So a range is low and broad long after its collision, unless another strikes it.
                int worn = (Ground[c].Thick - Normal) / 10, at = c;
                if (worn == 0) continue;
                for (int step = 0; step < 40 && Ground[at].Land && Ground[at].Thick >= Normal; step++)
                {
                    int next = _nb[at * 6 + Below(6)];
                    if (!Ground[next].Land ? LandBeside(next) >= 2 && !Fresh(next) : Ground[next].Thick <= Ground[at].Thick) at = next;
                }
                Ground[c].Thick -= (short)worn;
                // What reaches the deep sea is carried down with the floor under it, and lost.
                if (Ground[at].Land && Ground[at].Thick < Normal) Ground[at].Thick += (short)worn;
            }
        }

        /// <summary>A small scrap of continent on its own has no thick root to hold it up: it thins and slips under the sea.</summary>
        private void Founder()
        {
            var seen = new bool[_n];
            var patch = new List<int>();
            for (int start = 0; start < _n; start++)
            {
                if (seen[start] || !Ground[start].Land) continue;
                seen[start] = true;
                patch.Clear();
                patch.Add(start);
                for (int i = 0; i < patch.Count; i++)
                    for (int d = 0; d < 6; d++)
                    {
                        int next = _nb[patch[i] * 6 + d];
                        if (seen[next] || !Ground[next].Land) continue;
                        seen[next] = true;
                        patch.Add(next);
                    }
                if (patch.Count >= _n / 250 || patch.Exists(c => Ground[c].Core)) continue;
                foreach (int c in patch) Ground[c].Thick = (short)Math.Max(Ground[c].Thick - 6, Normal * 4 / 10);
            }
        }

        /// <summary>
        /// A sea shut inside continents takes all the mud of the land around it: unless it's very big it fills, as one body,
        /// to a low plain. Done once, when the history ends: done all along, it would weld the continents into one. Stretched crust with no way to the ocean fills the same way, so no wide sag is left to hold a lake.
        /// </summary>
        public void Silt()
        {
            Drown();
            foreach (List<int> sea in Patches(c => !Ground[c].Land))
            {
                if (sea.Count >= _n / 50) continue;
                foreach (int c in sea) Ground[c] = new Crust { Land = true, Thick = Normal * 85 / 100 };
            }
            var open = new bool[_n]; // floor of an ocean, or beside it
            for (int c = 0; c < _n; c++)
            {
                if (Ground[c].Land) continue;
                open[c] = true;
                for (int d = 0; d < 6; d++) open[_nb[c * 6 + d]] = true;
            }
            foreach (List<int> sag in Patches(c => Ground[c].Land && Ground[c].Thick < Normal * 9 / 10))
            {
                if (sag.Exists(c => open[c])) continue;
                foreach (int c in sag) Ground[c].Thick = (short)(Normal * 9 / 10);
            }
        }

        /// <summary>
        /// Thin crust is a continent's shelf only near its thick part. Scraps of it out on their own have cooled like the
        /// floor round them and lie as deep, so they don't show as pale blotches in the open sea.
        /// </summary>
        private void Drown()
        {
            var away = new int[_n];
            Array.Fill(away, -1);
            var queue = new Queue<int>();
            foreach (List<int> solid in Patches(c => Ground[c].Land && Ground[c].Thick >= Normal * 9 / 10))
            {
                if (solid.Count < _n / 500) continue; // too little to carry a shelf
                foreach (int c in solid) { away[c] = 0; queue.Enqueue(c); }
            }
            while (queue.Count > 0)
            {
                int c = queue.Dequeue();
                if (away[c] >= ShelfReach) continue;
                for (int d = 0; d < 6; d++)
                {
                    int next = _nb[c * 6 + d];
                    if (away[next] >= 0 || !Ground[next].Land) continue;
                    away[next] = away[c] + 1;
                    queue.Enqueue(next);
                }
            }
            for (int c = 0; c < _n; c++)
                if (Ground[c].Land && away[c] < 0) Ground[c] = new Crust { Born = (short)(Round - 40) };
        }

        /// <summary>The connected stretches of the hexes that belong.</summary>
        private List<List<int>> Patches(Func<int, bool> belongs)
        {
            var seen = new bool[_n];
            var patches = new List<List<int>>();
            for (int start = 0; start < _n; start++)
            {
                if (seen[start] || !belongs(start)) continue;
                seen[start] = true;
                var patch = new List<int> { start };
                for (int i = 0; i < patch.Count; i++)
                    for (int d = 0; d < 6; d++)
                    {
                        int next = _nb[patch[i] * 6 + d];
                        if (seen[next] || !belongs(next)) continue;
                        seen[next] = true;
                        patch.Add(next);
                    }
                patches.Add(patch);
            }
            return patches;
        }

        private bool Fresh(int c) => Round - Ground[c].Born < 15;

        private int LandBeside(int c)
        {
            int land = 0;
            for (int d = 0; d < 6; d++) if (Ground[_nb[c * 6 + d]].Land) land++;
            return land;
        }

        /// <summary>Scraps of plate join their neighbours, big plates split, and now and then a plate changes course.</summary>
        private void Reshuffle()
        {
            int target = Math.Max(Wanted, 2);
            for (int i = _plates.Count - 1; i >= 0; i--)
            {
                if (_plates[i].Size > _n / 100) continue;
                Dissolve(i);
            }
            if (Round % 6 == 0)
                for (int i = 0; i < _plates.Count; i++)
                    if (Round >= _plates[i].Settled && Below(4) == 0) Wander(_plates[i]);

            if (Round % 6 == 3) Rift();

            int largest = 0;
            for (int i = 1; i < _plates.Count; i++) if (_plates[i].Size > _plates[largest].Size) largest = i;
            if (_plates[largest].Size > _n * 28 / 100 || (Round % 4 == 0 && _plates.Count < target)) Split(largest);
            else if (Round % 10 == 5 && _plates.Count < Wanted) Split(Below(_plates.Count));
        }

        /// <summary>Heat builds up under a very large continent until it tears: the plate holding most of it is split.</summary>
        private void Rift()
        {
            var seen = new bool[_n];
            var biggest = new List<int>();
            for (int start = 0; start < _n; start++)
            {
                if (seen[start] || !Ground[start].Land) continue;
                seen[start] = true;
                var mass = new List<int> { start };
                for (int i = 0; i < mass.Count; i++)
                    for (int d = 0; d < 6; d++)
                    {
                        int next = _nb[mass[i] * 6 + d];
                        if (seen[next] || !Ground[next].Land) continue;
                        seen[next] = true;
                        mass.Add(next);
                    }
                if (mass.Count > biggest.Count) biggest = mass;
            }
            if (biggest.Count < _n * 17 / 100 || _plates.Count >= Wanted + 4) return;
            var share = new int[_plates.Count];
            foreach (int c in biggest) share[PlateOf[c]]++;
            int most = 0;
            for (int i = 1; i < share.Length; i++) if (share[i] > share[most]) most = i;
            Split(most);
        }

        /// <summary>How many plates splitting works towards.</summary>
        public int Wanted { get; set; } = 12;

        private void Dissolve(int gone)
        {
            var mine = new List<int>();
            for (int c = 0; c < _n; c++) if (PlateOf[c] == gone) mine.Add(c);
            while (mine.Count > 0)
            {
                var moves = new List<(int cell, int plate)>();
                foreach (int c in mine)
                    for (int d = 0; d < 6; d++)
                    {
                        int other = PlateOf[_nb[c * 6 + d]];
                        if (other == gone) continue;
                        moves.Add((c, other));
                        break;
                    }
                if (moves.Count == 0) break;
                foreach ((int cell, int plate) in moves)
                {
                    PlateOf[cell] = plate;
                    Plate p = _plates[plate];
                    p.Size++;
                    int key = Key(p, cell);
                    if (key < 0) continue;
                    p.Cells[key] = Ground[cell];
                    p.Has[key] = true;
                }
                mine.RemoveAll(c => PlateOf[c] != gone);
            }
            _plates.RemoveAt(gone);
            for (int c = 0; c < _n; c++) if (PlateOf[c] > gone) PlateOf[c]--;
        }

        /// <summary>
        /// Tears a plate in two. The halves head apart, and the continent along the tear is stretched thin first, which is
        /// what makes a wide shelf there.
        /// </summary>
        private void Split(int which)
        {
            var mine = new List<int>();
            for (int c = 0; c < _n; c++) if (PlateOf[c] == which) mine.Add(c);
            if (mine.Count < _n / 40) return;
            int a = mine[Below(mine.Count)], b = a, furthest = 0;
            for (int i = 0; i < 12; i++)
            {
                int c = mine[Below(mine.Count)];
                int away = _hex[Cell(_hex[c] - _hex[a])].Length;
                if (away > furthest) (b, furthest) = (c, away);
            }
            if (a == b) return;
            int[] half = Grow(new List<int> { a, b }, new[] { 30 + Below(50), 30 + Below(50) }, c => PlateOf[c] == which, true);
            var first = new List<int>();
            var second = new List<int>();
            var near = new int[_n]; // steps from the tear, plus one
            var queue = new Queue<int>();
            foreach (int c in mine)
            {
                (half[c] == 1 ? second : first).Add(c);
                for (int d = 0; d < 6; d++)
                {
                    int next = _nb[c * 6 + d];
                    if (PlateOf[next] == which && half[next] != half[c] && near[c] == 0) { near[c] = 1; queue.Enqueue(c); }
                }
            }
            if (first.Count == 0 || second.Count == 0) return;
            int wide = 3 + Below(5);
            while (queue.Count > 0)
            {
                int c = queue.Dequeue();
                if (Ground[c].Land && !Ground[c].Core) Ground[c].Thick = (short)(Ground[c].Thick * (55 + 45 * (near[c] - 1) / wide) / 100);
                if (near[c] >= wide) continue;
                for (int d = 0; d < 6; d++)
                {
                    int next = _nb[c * 6 + d];
                    if (PlateOf[next] != which || near[next] != 0) continue;
                    near[next] = near[c] + 1;
                    queue.Enqueue(next);
                }
            }

            Hex apart = _hex[Cell(_hex[Middle(second)] - _hex[Middle(first)])];
            long x = 2 * apart.Q + apart.R, y = apart.R * 17 / 10;
            long length = Math.Max(1, Math.Abs(x) + Math.Abs(y));
            int push = 3000 + Below(2000);
            Plate old = _plates[which], one = Make(first), two = Make(second);
            one.Vx = old.Vx - (int)(x * push / length);
            one.Vy = old.Vy - (int)(y * push / length);
            two.Vx = old.Vx + (int)(x * push / length);
            two.Vy = old.Vy + (int)(y * push / length);
            one.Spin = Below(3001) - 1500;
            two.Spin = Below(3001) - 1500;
            one.Settled = two.Settled = Round + 20;
            _plates[which] = one;
            foreach (int c in second) PlateOf[c] = _plates.Count;
            _plates.Add(two);
        }
    }
}
