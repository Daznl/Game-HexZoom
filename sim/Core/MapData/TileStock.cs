using System.Collections.Generic;

// How a settlement manages a forest tile (see Races: Forests).
public enum Forestry { Kept, WorkedHard, Clearing, Cleared }

// What a pasture's herd is (Races: Herds).
public enum HerdSpecies { None, Cattle, Sheep, Pigs, Horses }

// The animals a pasture holds.
public class Herd
{
    public int Animals;
    public HerdSpecies Species;
    // The share of them that are grown: newly caught and newly born ones are not.
    public float Age;
    // The part of a young one owed, carried to the next year.
    public double Carry;
    // The animals the fields round the pasture feed, on their fallow and stubble, over what the pasture itself carries (Races: Herds).
    public int Stubble;
}

// A built use of a tile: fields, pasture or a camp. A settlement's builders raise it as a building (Races: LandPlanner), it
// stays on the tile, whoever lives there. Slots nobody works are neglected, then go to scrub and young forest, and at last
// the site is wild again (Races: Sites).
public class Site
{
    // Slots (workers) the standing buildings take, and the slots under construction (not yet workable).
    public int Capacity, Raising;
    // A field that farmers have held. It stays a farm in the picture whoever claims the tile later; nothing else reads it.
    public bool Farmed;
    // The slots there are, kept up or let go: those from Capacity up to Peak are scrub or young forest. Peak falls back as
    // they go wild.
    public int Peak;
    // For each slot up to Peak, how long it has gone unworked, in months (a hunted-out camp's count runs faster).
    public List<int> NeglectMonths = new List<int>();
    // For each slot, the months it still can't be worked (flooded; Races: Shocks).
    public List<int> Spoiled = new List<int>();
    public bool SpoiledAt(int slot) => slot < Spoiled.Count && Spoiled[slot] > 0;
    // Year the latest building on it was finished.
    public int BuiltYear = -1;
    // Crops only: the latest building's slots (the top NewSlots) are sown the spring after it was finished and first harvested
    // that autumn, in year ReadyYear (-1: nothing waiting, as for founders' plots, camps and pasture).
    public int ReadyYear = -1, NewSlots;
    // The month of the year (0 = first of spring) autumn starts in.
    public const int Autumn = 6;
    // How much of a full crop the newest slots give: nothing before that autumn, half for a year from it, then all.
    public float Maturity(int year, int month)
    {
        if (ReadyYear < 0) return 1f;
        int since = (year - ReadyYear) * 12 + month - Autumn;
        return since < 0 ? 0f : since < 12 ? 0.5f : 1f;
    }
    // Cropland's soil (Races: Tilth): what the cropping has taken but autumn not yet charged, and the slot-days worked this year.
    public double Wear;
    public int CropDays;
    // Without crop rotation: the years cropped in a row, and whether the whole field is lying fallow to recover.
    public int CropYears;
    public bool Fallow;
    // With it: how many slots rest this year, which is the first of them, and the part of a slot's rest still owed.
    public int Resting, RestFrom;
    public double RestOwed;
    // Whether a slot is closed for the year. A fallow field is closed whole, the slots not yet built too.
    public bool Rests(int slot) => Fallow || slot < Capacity && (slot - RestFrom % Capacity + Capacity) % Capacity < Resting;
    // A pasture's herd (null on fields and camps).
    public Herd Herd;
    public bool Standing => Capacity > 0;
    // Nothing standing, but not yet wild.
    public bool LetGo => Capacity == 0 && Peak > 0;
}

// What is left on one tile of the land: wood standing, ore and rare stone in the ground, game and
// fish, and the soil's strength (see race-progression/docs/RESOURCES_PLAN.md). Kept for the land,
// not a race, so a forest cut by a settlement that is later abandoned goes on regrowing. Made the
// first time a tile is worked (the rules are in Races: Land).
public class TileStock
{
    public int X, Y;
    public double Wood, WoodFull, Ore, OreFull, Stone, StoneFull, Game, GameFull, Fish, FishFull, Precious, PreciousFull;
    // 1 = full strength. Cropping tires it and rest restores it, up to SoilFull, the terrain's fertility (Races: Tilth).
    public double Soil = 1, SoilFull = 1;
    // What people have built here (Site).
    public Site Field = new Site(), Pasture = new Site { Herd = new Herd() }, Camp = new Site();
    // Fishing camps, logging camps, mines, quarries, orchards and drying racks (package L7).
    public Site Fishing = new Site(), Logging = new Site(), Mine = new Site(), Quarry = new Site(), Orchard = new Site(), Racks = new Site();
    public Site GoldMine = new Site();
    // Every kind's site, in the order of Sites.Kinds.
    public IEnumerable<Site> AllSites
    {
        get
        {
            yield return Field; yield return Pasture; yield return Camp; yield return Fishing; yield return Logging;
            yield return Mine; yield return Quarry; yield return Orchard; yield return Racks; yield return GoldMine;
        }
    }
    public bool AnyBuilt
    {
        get
        {
            foreach (Site site in AllSites) if (site.Peak > 0) return true;
            return false;
        }
    }
    // The wild animals of the tile (Block.animals). Where there are some, hunting takes what the game gives, no more.
    public int Animals;
    // The part of a hunter's catch under one unit, carried to the next day.
    public double GameCarry;
    // How the forest is managed, and the years it began being cleared and was cleared (-1: not).
    public Forestry Forest;
    public int ClearingYear = -1, ClearedYear = -1;
    // All the wood, ore, stone, game and fish ever taken.
    public double WoodTaken, OreTaken, StoneTaken, PreciousTaken, GameTaken, FishTaken;
}

// Every tile's stock, made as tiles are first worked, and the tiles below full that regrow.
public class LandStocks
{
    public readonly Dictionary<(int x, int y), TileStock> Tiles = new Dictionary<(int x, int y), TileStock>();
    public readonly HashSet<TileStock> Regrowing = new HashSet<TileStock>();
    public TileStock At(int x, int y) => Tiles.TryGetValue((x, y), out TileStock stock) ? stock : null;
}
