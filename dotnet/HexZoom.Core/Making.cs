using System;

namespace HexZoom
{
    /// <summary>The steps a world is made in, in order.</summary>
    public enum MakingStep { Plates, Continents, Mountains, Sea, Plains, Weather, Rivers, Coasts, Lakes, Land }

    /// <summary>
    /// The level 3 hexes as they stand part way through making a world. The arrays are the generator's own: read them while
    /// being told, and neither keep nor change them.
    /// </summary>
    public readonly struct MakingFrame
    {
        private readonly WorldMap _map;
        private readonly int[]? _height;

        internal MakingFrame(WorldMap map, MakingStep step, int[]? height) { _map = map; Step = step; _height = height; }

        public MakingStep Step { get; }
        public int Count => _map.MakingCount;
        /// <summary>The plate a hex is on, or -1 if none has reached it.</summary>
        public int Plate(int n) => _map.MakingPlate(n);
        /// <summary>The continent a hex is part of, or -1.</summary>
        public int Continent(int n) => _map.MakingContinent(n);
        /// <summary>Metres: of the rock at first, and above the sea from the Sea step on. 0 before the rock is raised.</summary>
        public int Height(int n) => _height == null ? 0 : _height[n];
        public int Rain(int n) => _map.MakingRain(n);
        public bool River(int n) => _map.MakingRiver(n);
        public bool Lake(int n) => _map.MakingLake(n);
        /// <summary>Only on the Land step.</summary>
        public Land Land(int n) => _map.Lands[3][n];
    }

    public sealed partial class WorldMap
    {
        /// <summary>The plates and continents asked for, or null where the generator chose.</summary>
        public int? PlatesAsked { get; }
        public int? ContinentsAsked { get; }

        private Action<MakingFrame>? _watch;

        private void Show(MakingStep step, int[]? height = null) => _watch?.Invoke(new MakingFrame(this, step, height));

        internal int MakingCount => _n;
        internal int MakingPlate(int n) => _plate[n];
        internal int MakingContinent(int n) => _crust[n];
        internal int MakingRain(int n) => _rain[n];
        internal bool MakingRiver(int n) => _down[n] >= 0 && RiverSize(_flow[n]) > 0;
        internal bool MakingLake(int n) => _group[n] >= 0;
    }
}
