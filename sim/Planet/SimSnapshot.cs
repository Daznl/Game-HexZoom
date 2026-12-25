using System;
using System.Collections.Generic;

namespace SimPlanet
{
    /// <summary>One race's totals on the day of a snapshot.</summary>
    public sealed class RaceTotals
    {
        public int Index;          // its place in the order of homelands: the colour and the number in Owner
        public string Name;
        public int People;
        public int Settlements;
        public int Techs;
        public string Era;
        public int Contacts;
        public bool Extinct;
    }

    /// <summary>One settlement.</summary>
    public sealed class TownInfo
    {
        public int Tile;           // the level 3 hex it stands on
        public int Race;           // an index into SimSnapshot.Races
        public int Level;          // 1 (camp) to 5 (great city)
        public string Name;
        public int People;
        public int Capacity;       // the people its food, water and fuel support
        public string Limit;       // which of the three is smallest
        public int FoundedYear;
        public string FoundedFor; // "land", "ore", ..., null for the first
        public string Story;       // why the race settled there
        public bool Capital;
        /// <summary>
        /// What stands there, for the picture: bits 0-1 the walls (1 palisade, 2 stone, 3 warded), bit 2 a marketplace or trading
        /// post, 3 a temple, 4 a castle, 5 a mill, 6 a granary, 7 a well, bits 8-9 the waterside (1 a landing, 2 a harbour),
        /// bit 10 walls being raised.
        /// </summary>
        public int Built;
        /// <summary>For the picture: how much of the place is ruins, in sevenths (0 for a sound one).</summary>
        public int Fallen;
        /// <summary>Abandoned: it is in SimSnapshot.Ruins, not in Towns, and Level is read off the houses it had.</summary>
        public bool Ruin;
    }

    public enum TravellerKind : byte { Scouts = 1, Porters = 2, Carriers = 3, Walkers = 4 }

    /// <summary>Someone away from home on a tile.</summary>
    public struct Traveller
    {
        public int Tile;
        public int Race;
        public TravellerKind Kind;
    }

    /// <summary>
    /// A finished picture of the simulation at the end of a day. It is built by the simulation's thread and never changed afterwards,
    /// so any thread can read it without a lock. The big arrays are shared with the next snapshot when nothing changed in them
    /// (the version says), so a reader copies only what is new.
    /// </summary>
    public sealed class SimSnapshot
    {
        public int Version;
        public int Day;            // days since the start; a year is 360
        public int Year => Day / 360;
        public int Month => Day % 360 / 30;          // 0 to 11
        public int DayOfMonth => Day % 30;           // 0 to 29
        /// <summary>0 spring (months 0-2), 1 summer, 2 autumn, 3 winter.</summary>
        public int Season => Month / 3;
        public static readonly string[] SeasonNames = { "Spring", "Summer", "Autumn", "Winter" };
        public string SeasonName => SeasonNames[Season];

        public int People;
        public IReadOnlyList<RaceTotals> Races;
        public IReadOnlyList<TownInfo> Towns;     // by tile number
        public IReadOnlyList<TownInfo> Ruins;     // abandoned settlements, by tile number; for the picture only
        /// <summary>For each level 3 tile, who owns it: the race's index + 1, or 0. Display only; the simulation never reads it.</summary>
        public byte[] Owner;
        public int OwnerVersion;                  // goes up when Owner is a new array
        /// <summary>For each level 3 tile, the roads leaving it, a bit for each side as the simulation keeps them (bit side + 1).</summary>
        public byte[] Roads;
        public int RoadVersion;
        /// <summary>The history as the shader's texture (see FolkMap); the same object as in the last snapshot when nothing it holds changed.</summary>
        public FolkMap Folk;
        public int FolkVersion;
        public IReadOnlyList<Traveller> Travellers;
        /// <summary>The hex the game is watching (see LiveSim.Watch) as it was on this day, or null.</summary>
        public TileReport Report;
        /// <summary>The answers to what the panels have open (see LiveSim.Ask), or null when nothing is.</summary>
        public PanelData Panels;
        /// <summary>What happened that the reader has not yet acknowledged (see LiveSim.Acknowledge), oldest first.</summary>
        public IReadOnlyList<SimEvent> Events;
        /// <summary>The event the history is paused for (see LiveSim.PauseOn), or null.</summary>
        public SimEvent PausedFor;

        /// <summary>The settlement on a level 3 tile, or null.</summary>
        public TownInfo TownAt(int tile)
        {
            int low = 0, high = Towns.Count - 1;
            while (low <= high)
            {
                int middle = (low + high) / 2;
                int at = Towns[middle].Tile;
                if (at == tile) return Towns[middle];
                if (at < tile) low = middle + 1; else high = middle - 1;
            }
            return null;
        }
    }
}
