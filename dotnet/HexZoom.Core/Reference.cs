using System;

namespace HexZoom
{
    // Hills, coasts and continents should be the same size in kilometres however many hexes a world has. So on a world bigger
    // than the reference size their shapes are worked out on a map of that size and laid over the world's hexes. Both maps
    // join their opposite edges as a hexagon does, so one fits onto the other with no seam. All in whole numbers.
    public sealed partial class WorldMap
    {
        private const int ReferenceRadius = 20;

        private Planet? _reference;
        private int[][]? _refNeighbours;
        // For each level 3 hex: the three reference hexes round its place, and their shares of it, out of _whole.
        private int[] _near = new int[0];
        private int[] _share = new int[0];
        private Hex[] _place = new Hex[0]; // its place on the reference map, times _whole
        private int _whole;

        private void MapReference(Planet planet)
        {
            _reference = new Planet(ReferenceRadius);
            _refNeighbours = _reference.NeighbourTables(SimLevel);
            var period = new Hex(planet.Radius + 1, planet.Radius);
            var back = new Hex(period.Q + period.R, -period.R); // the period mirrored: times the period, it's a plain number
            Hex over = new Hex(ReferenceRadius + 1, ReferenceRadius).Times(back);
            _whole = period.Q * period.Q + period.Q * period.R + period.R * period.R;
            _near = new int[_n * 3];
            _share = new int[_n * 3];
            _place = new Hex[_n];
            int roots = (int)planet.CountAt(1);
            for (int root = 0; root < roots; root++)
            {
                Hex one = Hex.FromSpiralIndex(root);
                for (int a = 0; a < 7; a++)
                {
                    Hex two = one.Child(a);
                    for (int b = 0; b < 7; b++)
                    {
                        int n = (root * 7 + a) * 7 + b;
                        _place[n] = two.Child(b).Times(over);
                        Surround(_place[n], n);
                    }
                }
            }
        }

        private static int Floor(int value, int by) => value >= 0 ? value / by : -((by - 1 - value) / by);

        private int ReferenceHex(int q, int r) => (int)_reference!.NumberOf(_reference.Wrap(SimLevel, new Hex(q, r)));

        private void Surround(Hex place, int n)
        {
            int q = Floor(place.Q, _whole), r = Floor(place.R, _whole);
            int fq = place.Q - q * _whole, fr = place.R - r * _whole;
            bool low = fq + fr <= _whole; // which of the two triangles between four hex middles
            _near[n * 3] = low ? ReferenceHex(q, r) : ReferenceHex(q + 1, r + 1);
            _share[n * 3] = low ? _whole - fq - fr : fq + fr - _whole;
            _near[n * 3 + 1] = ReferenceHex(q + 1, r);
            _share[n * 3 + 1] = low ? fq : _whole - fr;
            _near[n * 3 + 2] = ReferenceHex(q, r + 1);
            _share[n * 3 + 2] = low ? fr : _whole - fq;
        }

        /// <summary>
        /// Smooth noise for every level 3 hex, with features as big as <see cref="Noise"/> makes them on a world of the
        /// reference size (or this one's own size, if that's smaller).
        /// </summary>
        private int[] Broad(int salt, params int[] amps)
        {
            bool wide = _wide > 1000;
            int[][] tables = wide ? _refNeighbours! : Neighbours;
            int[] noise = NoiseOn(tables, salt, amps);
            int[] nb = tables[SimLevel];
            var fine = new int[nb.Length / 6];
            int step = 1;
            for (int level = amps.Length; level < SimLevel; level++) step *= 7;
            for (int c = 0; c < fine.Length; c++) fine[c] = noise[c / step];
            if (!wide) return fine;
            if (step > 1) fine = Blur(Blur(fine, nb), nb);
            var broad = new int[_n];
            for (int c = 0; c < _n; c++)
            {
                long total = 0;
                for (int k = 0; k < 3; k++) total += (long)fine[_near[c * 3 + k]] * _share[c * 3 + k];
                broad[c] = (int)(total / _whole);
            }
            return broad;
        }

        /// <summary>For each level 3 hex, the reference hex at its place, pushed a little aside: coasts wind in and out.</summary>
        private int[] Warped()
        {
            int[] east = Noise(WarpSalt, 0, 2400, 1200), north = Noise(WarpSalt + 3, 0, 2400, 1200);
            var over = new int[_n];
            for (int c = 0; c < _n; c++)
            {
                int q = _place[c].Q + (int)((long)east[c] * _whole / WarpBy), r = _place[c].R + (int)((long)north[c] * _whole / WarpBy);
                over[c] = ReferenceHex(Floor(q + _whole / 2, _whole), Floor(r + _whole / 2, _whole));
            }
            return over;
        }

        private const int WarpBy = 250; // noise of this much pushes a place one reference hex aside
    }
}
