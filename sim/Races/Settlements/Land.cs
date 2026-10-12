using System;
using System.Collections.Generic;
using System.Linq;
using static MapData;

// What the land holds and how it comes back (see docs/RESOURCES_PLAN.md). Each worked tile has a
// TileStock, made the first time it is worked from the map's richness (0-100 per resource):
// wood standing, ore and rare stone in the ground, game, fish. Whatever is gathered each day is
// taken from it; once a month the tiles below full regrow (wood, game, fish; ore and stone never).
//
// Phase 1: kept and shown, but no yield depends on it yet (runs are unchanged).
public static class Land
{
    // Starting stocks: per point of the map's richness, and fish by the water.
    public const float WoodPerPoint = 100f, OrePerPoint = 100f, StonePerPoint = 50f, GamePerPoint = 20f;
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

    // A day's gathering taken from the tile.
    public static void Take(LandStocks land, TileStock stock, GameResource resource, float amount)
    {
        switch (resource)
        {
            case GameResource.MainWood: case GameResource.BonusWood:
                amount = Math.Min(amount, stock.Wood); stock.Wood -= amount; stock.WoodTaken += amount; break;
            case GameResource.MainOre: case GameResource.BonusOre:
                amount = Math.Min(amount, stock.Ore); stock.Ore -= amount; stock.OreTaken += amount; return;
            case GameResource.LuxuryResource:
                amount = Math.Min(amount, stock.Stone); stock.Stone -= amount; stock.StoneTaken += amount; return;
            case GameResource.BonusFood:
                amount = Math.Min(amount, stock.Game); stock.Game -= amount; stock.GameTaken += amount; break;
            case GameResource.Fish:
                amount = Math.Min(amount, stock.Fish); stock.Fish -= amount; stock.FishTaken += amount; break;
            default: return;
        }
        if (amount > 0f) land.Regrowing.Add(stock);
    }

    // Monthly: wood, game and fish grow back on the tiles below full.
    public static void Month(LandStocks land)
    {
        if (land.Regrowing.Count == 0) return;
        foreach (TileStock s in land.Regrowing.ToList())
        {
            s.Wood = Grow(s.Wood, s.WoodFull, WoodGrowth);
            s.Game = Grow(s.Game, s.GameFull, GameGrowth);
            s.Fish = Grow(s.Fish, s.FishFull, FishGrowth);
            if (s.Wood >= s.WoodFull && s.Game >= s.GameFull && s.Fish >= s.FishFull) land.Regrowing.Remove(s);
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
