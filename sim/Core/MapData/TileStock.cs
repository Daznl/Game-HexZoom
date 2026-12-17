using System.Collections.Generic;

// How a settlement manages a forest tile (see Races: Forests).
public enum Forestry { Kept, WorkedHard, Clearing, Cleared }

// A built use of a tile: fields, pasture or a camp. It costs wood and worker-days to raise (Races: Sites), stands until
// the people stop using it, and then falls to ruin a slot at a time, which is cheaper to raise again than new.
public class Site
{
    // Slots (workers) the standing buildings take, and the slots being raised (never fewer than Capacity).
    public int Capacity, Building;
    // Worker-days still owed on what is being raised.
    public float LaborLeft;
    // The most slots it has ever had: below this, raising again is repair.
    public int Peak;
    // Months in which fewer people worked it than it holds.
    public int IdleMonths;
    // Year the latest slot was finished, and the people who used it this month.
    public int BuiltYear = -1;
    public int UsedThisMonth;
    public bool Standing => Capacity > 0;
    public bool Ruined => Capacity == 0 && Peak > 0;
}

// What is left on one tile of the land: wood standing, ore and rare stone in the ground, game and
// fish, and the soil's strength (see race-progression/docs/RESOURCES_PLAN.md). Kept for the land,
// not a race, so a forest cut by a settlement that is later abandoned goes on regrowing. Made the
// first time a tile is worked (the rules are in Races: Land).
public class TileStock
{
    public int X, Y;
    public double Wood, WoodFull, Ore, OreFull, Stone, StoneFull, Game, GameFull, Fish, FishFull;
    // 1 = full strength; fields that are cropped every year tire (later phase).
    public double Soil = 1;
    // What people have built here (Site).
    public Site Field = new Site(), Pasture = new Site(), Camp = new Site();
    // The wild animals of the tile (Block.animals). Where there are some, hunting takes what the game gives, no more.
    public int Animals;
    // The part of a hunter's catch under one unit, carried to the next day.
    public double GameCarry;
    // How the forest is managed, and the years it began being cleared and was cleared (-1: not).
    public Forestry Forest;
    public int ClearingYear = -1, ClearedYear = -1;
    // All the wood, ore, stone, game and fish ever taken.
    public double WoodTaken, OreTaken, StoneTaken, GameTaken, FishTaken;
}

// Every tile's stock, made as tiles are first worked, and the tiles below full that regrow.
public class LandStocks
{
    public readonly Dictionary<(int x, int y), TileStock> Tiles = new Dictionary<(int x, int y), TileStock>();
    public readonly HashSet<TileStock> Regrowing = new HashSet<TileStock>();
    public TileStock At(int x, int y) => Tiles.TryGetValue((x, y), out TileStock stock) ? stock : null;
}
