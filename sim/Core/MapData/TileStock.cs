using System.Collections.Generic;

// How a settlement manages a forest tile (see Races: Forests).
public enum Forestry { Kept, WorkedHard, Clearing, Cleared }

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
