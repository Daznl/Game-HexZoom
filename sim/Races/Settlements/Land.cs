using System;
using System.Collections.Generic;
using System.Linq;
using static MapData;

// What the land holds and how it comes back (see docs/RESOURCES_PLAN.md). Each worked tile has a
// TileStock, made the first time it is worked from the map's richness (0-100 per resource):
// wood standing, ore and rare stone in the ground, game, fish. Whatever is gathered each day is
// taken from it; once a month the tiles below full regrow (wood, game, fish; ore and stone never).
//
// Built so far: phase 1 (kept and shown) and phase 2 (forests: woodcutters get only what the
// forest gives, down to the floor of how it is managed; see Forests).
public static class Land
{
    // Starting stocks: per point of the map's richness, and fish by the water.
    // A kept forest of richness 50 (50,000 wood) regrows about 1,400 a year at half: about what one
    // woodcutter brings in, so a kept forest tile keeps one woodcutter busy for good.
    public const float WoodPerPoint = 1000f, OrePerPoint = 100f, StonePerPoint = 50f, GamePerPoint = 20f;
    public const float SeaFish = 5000f, LakeFish = 2000f, ShoreFish = 1000f;
    // Regrowth a year at its fastest (a logistic curve: fastest at half full, slowest near empty
    // and near full). Wood takes about 40 years from a tenth to nine tenths, game about 9, fish 7.
    public const float WoodGrowth = 0.11f, GameGrowth = 0.5f, FishGrowth = 0.6f;
    // A stock regrows from at least this share of full (seedlings, a few animals left).
    public const float Seed = 0.02f;
    // Within this share of full counts as full.
    public const float Full = 0.995f;

    // The tile's stock, made on first asking; null without a map (some tests).
    public static TileStock Of(RaceManager race, int x, int y)
    {
        GameManager gm = race.gameManager;
        if (gm?.globalMap == null || !gm.globalMap.TryGetValue(new GenericCoordinate(x, y), out Block block)) return null;
        TileStock stock = gm.Land.At(x, y);
        if (stock != null) return stock;
        int[] r = block.resourcesAmount;
        stock = new TileStock { X = x, Y = y };
        stock.Wood = stock.WoodFull = ((block.hasWood ? r[2] : 0) + (block.hasBonusWood ? r[3] : 0)) * WoodPerPoint;
        stock.Ore = stock.OreFull = ((block.hasMainOre ? r[4] : 0) + (block.hasBonusOre ? r[5] : 0)) * OrePerPoint;
        stock.Stone = stock.StoneFull = (block.hasLuxuryResource ? r[6] : 0) * StonePerPoint;
        stock.Game = stock.GameFull = (block.hasBonusFood ? r[1] : 0) * GamePerPoint;
        stock.Fish = stock.FishFull = block.isOcean ? SeaFish : block.isLake ? LakeFish : block.isRiver || block.isCoast ? ShoreFish
                                    : ExpeditionManager.IsWater(block) ? SeaFish : 0f;
        gm.Land.Tiles[(x, y)] = stock;
        return stock;
    }

    // How low each way of managing a forest lets its wood be cut (a share of full): a kept forest
    // only to half (where it regrows fastest, so the most wood year after year), one worked hard to
    // a quarter, one being cleared to nothing.
    public const float KeptFloor = 0.5f, HardFloor = 0.25f;
    // Clearing fells and burns: a tile takes this many worker-days to clear however much wood it
    // holds (four clearers, under a year); the woodcutters carry home only their day's load.
    public const float ClearingWorkerDays = 1000f;

    public static float WoodFloor(TileStock stock) => stock.Forest switch
    {
        Forestry.Kept => KeptFloor * stock.WoodFull,
        Forestry.WorkedHard => HardFloor * stock.WoodFull,
        _ => 0f,
    };

    // A day's gathering taken from the tile: what there is to take (wood down to its floor).
    // Returns what was taken.
    public static float Take(LandStocks land, TileStock stock, GameResource resource, float amount)
    {
        switch (resource)
        {
            case GameResource.MainWood: case GameResource.BonusWood:
                if (stock.Forest == Forestry.Clearing)
                {
                    float felled = Math.Min(stock.Wood, Math.Max(amount, stock.WoodFull / ClearingWorkerDays));
                    stock.Wood -= felled;
                    stock.WoodTaken += felled;
                    amount = Math.Min(amount, felled);
                    break;
                }
                amount = Math.Clamp(stock.Wood - WoodFloor(stock), 0f, amount); stock.Wood -= amount; stock.WoodTaken += amount; break;
            case GameResource.MainOre: case GameResource.BonusOre:
                amount = Math.Min(amount, stock.Ore); stock.Ore -= amount; stock.OreTaken += amount; return amount;
            case GameResource.LuxuryResource:
                amount = Math.Min(amount, stock.Stone); stock.Stone -= amount; stock.StoneTaken += amount; return amount;
            case GameResource.BonusFood:
                amount = Math.Min(amount, stock.Game); stock.Game -= amount; stock.GameTaken += amount; break;
            case GameResource.Fish:
                amount = Math.Min(amount, stock.Fish); stock.Fish -= amount; stock.FishTaken += amount; break;
            default: return amount;
        }
        if (amount > 0f) land.Regrowing.Add(stock);
        return amount;
    }

    // Whether the store gets only what the land gave (a resource whose phase is built), rather than
    // the job's full yield (see the plan's phases): wood since phase 2.
    public static bool Limits(GameResource resource) => resource is GameResource.MainWood or GameResource.BonusWood;

    // Monthly: wood, game and fish grow back on the tiles below full.
    public static void Month(LandStocks land)
    {
        if (land.Regrowing.Count == 0) return;
        foreach (TileStock s in land.Regrowing.ToList())
        {
            // Fields on cleared land, and a forest being cut down, don't grow back.
            if (s.Forest is Forestry.Kept or Forestry.WorkedHard) s.Wood = Grow(s.Wood, s.WoodFull, WoodGrowth);
            s.Game = Grow(s.Game, s.GameFull, GameGrowth);
            s.Fish = Grow(s.Fish, s.FishFull, FishGrowth);
            bool woodDone = s.Wood >= s.WoodFull || s.Forest is Forestry.Clearing or Forestry.Cleared;
            if (woodDone && s.Game >= s.GameFull && s.Fish >= s.FishFull) land.Regrowing.Remove(s);
        }
    }

    private static float Grow(float now, float full, float rate)
    {
        if (full <= 0f || now >= full) return full > 0f ? full : now;
        float from = Math.Max(now, Seed * full);
        float next = now + rate / 12f * from * (1f - from / full);
        // The curve only nears full; close enough is full, so the tile leaves the regrowing list.
        return next >= Full * full ? full : next;
    }
}
