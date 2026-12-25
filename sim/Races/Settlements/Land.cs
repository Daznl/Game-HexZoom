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
    // Ore and rare stone come only out of the seam (package L7), so the seams hold enough for generations of digging.
    // Gold and silver lie in small amounts: two people washing the gravel empty a middling deposit in about three years, a rich one in seven (decision 288).
    public const float PreciousPerPoint = 50f;
    public const float WoodPerPoint = 1000f, OrePerPoint = 1000f, StonePerPoint = 500f, GamePerPoint = 20f;
    // On a planet, where the animals are known, a game tile holds enough to keep about one hunter busy if it is not overhunted.
    public const float WildGamePerPoint = 500f;
    // Hunters bring home a full load while the game is at least this share of full; thinner game is harder to find.
    public const float EasyHunting = 0.5f;
    // Land with animals that isn't one of the rich game tiles holds this much (in the map's points of richness; game tiles hold 5 and
    // up): enough to live on for a while, soon hunted thin.
    public const int ThinGamePoints = 5;
    // Below this share of a full load of deer, hunting is not worth the walk.
    public const float WorthHunting = 0.4f;
    // Under this share of full the last animals are gone; they come back only if some wander in from next door.
    public const float GoneShare = 0.02f;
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
        stock = Untouched(block, x, y);
        stock.Soil = stock.SoilFull = Tilth.Full(race, block);
        gm.Land.Tiles[(x, y)] = stock;
        // The land's stuff enters the books when the tile is first worked.
        gm.Ledger.In(TradeMaterial.Wood, Ledger.Opening, stock.WoodFull);
        gm.Ledger.In(TradeMaterial.Ore, Ledger.Opening, stock.OreFull);
        gm.Ledger.In(TradeMaterial.Luxury, Ledger.Opening, stock.StoneFull);
        gm.Ledger.In(TradeMaterial.Precious, Ledger.Opening, stock.PreciousFull);
        gm.Ledger.In(Ledger.Game, Ledger.Opening, stock.GameFull);
        gm.Ledger.In(Ledger.Fish, Ledger.Opening, stock.FishFull);
        return stock;
    }

    // What a tile holds before anyone has worked it. Only worked out, nothing is kept or booked, so the game can ask about any tile.
    public static TileStock Untouched(Block block, int x, int y)
    {
        int[] r = block.resourcesAmount;
        TileStock stock = new TileStock { X = x, Y = y };
        stock.Wood = stock.WoodFull = ((block.hasWood ? r[2] : 0) + (block.hasBonusWood ? r[3] : 0)) * WoodPerPoint;
        stock.Ore = stock.OreFull = ((block.hasMainOre ? r[4] : 0) + (block.hasBonusOre ? r[5] : 0)) * OrePerPoint;
        stock.Stone = stock.StoneFull = (block.hasLuxuryResource ? r[6] : 0) * StonePerPoint;
        stock.Precious = stock.PreciousFull = (block.hasPrecious ? r[7] : 0) * PreciousPerPoint;
        stock.Animals = block.animals;
        int game = block.hasBonusFood ? r[1] : ThinGame(block) ? ThinGamePoints : 0;
        stock.Game = stock.GameFull = game * (block.animals != 0 ? WildGamePerPoint : GamePerPoint);
        stock.Fish = stock.FishFull = block.fishStock >= 0 ? block.fishStock
                                    : block.isOcean ? SeaFish : block.isLake ? LakeFish : block.isRiver || block.isCoast ? ShoreFish
                                    : ExpeditionManager.IsWater(block) ? SeaFish : 0;
        return stock;
    }

    // Whether the tile has only the thin game of ordinary land: something to hunt lives there, but it isn't a game tile.
    private static bool ThinGame(Block block) => block.animals != 0 && !ExpeditionManager.IsWater(block) && Animals.AnyHunted(block.animals);

    // Whether there is any hunting to be done on the tile at all.
    public static bool Huntable(Block block) => block.hasBonusFood || ThinGame(block);

    // How low each way of managing a forest lets its wood be cut (a share of full): a kept forest
    // only to half (where it regrows fastest, so the most wood year after year), one worked hard to
    // a quarter, one being cleared to nothing.
    public const float KeptFloor = 0.5f, HardFloor = 0.25f;
    // Clearing: a tile takes this many worker-days to clear however much wood it holds (four
    // clearers, under a year), and all its standing wood goes to the store.
    public const float ClearingWorkerDays = 1000f;

    public static double WoodFloor(TileStock stock) => stock.Forest switch
    {
        Forestry.Kept => KeptFloor * stock.WoodFull,
        Forestry.WorkedHard => HardFloor * stock.WoodFull,
        _ => 0,
    };

    // A day's gathering taken from the tile, in whole units: what there is to take (wood down to
    // its floor). Returns what was taken; wood burnt in clearing is booked as burnt.
    public static float Take(LandStocks land, TileStock stock, GameResource resource, float wanted, WorldLedger ledger = null)
    {
        // Thinned game is a smaller catch over many days, not a smaller whole number each day.
        if (resource == GameResource.BonusFood && stock.Animals != 0)
        {
            stock.GameCarry += wanted * Catch(stock);
            wanted = (float)Math.Floor(stock.GameCarry);
            stock.GameCarry -= wanted;
        }
        double amount = Math.Floor(wanted);
        switch (resource)
        {
            case GameResource.MainWood: case GameResource.BonusWood:
                if (stock.Forest == Forestry.Clearing)
                {
                    double felled = Math.Floor(Math.Min(stock.Wood, Math.Max(amount, stock.WoodFull / ClearingWorkerDays)));
                    stock.Wood -= felled;
                    stock.WoodTaken += felled;
                    // All that is felled reaches the store, not only a day's load.
                    amount = felled;
                    break;
                }
                amount = Math.Floor(Math.Clamp(stock.Wood - WoodFloor(stock), 0, amount)); stock.Wood -= amount; stock.WoodTaken += amount; break;
            case GameResource.MainOre: case GameResource.BonusOre:
                amount = Math.Floor(Math.Min(amount, stock.Ore)); stock.Ore -= amount; stock.OreTaken += amount; return (float)amount;
            case GameResource.LuxuryResource:
                amount = Math.Floor(Math.Min(amount, stock.Stone)); stock.Stone -= amount; stock.StoneTaken += amount; return (float)amount;
            case GameResource.Precious:
                amount = Math.Floor(Math.Min(amount, stock.Precious)); stock.Precious -= amount; stock.PreciousTaken += amount; return (float)amount;
            case GameResource.BonusFood:
                amount = Math.Floor(Math.Min(amount, stock.Game)); stock.Game -= amount; stock.GameTaken += amount;
                if (stock.Animals != 0 && stock.Game < GoneShare * stock.GameFull)
                {
                    ledger?.Out(Ledger.Game, "died out", stock.Game);
                    stock.Game = 0;
                    land.Regrowing.Add(stock);
                }
                break;
            case GameResource.Fish:
                amount = Math.Floor(Math.Min(amount, stock.Fish)); stock.Fish -= amount; stock.FishTaken += amount; break;
            default: return (float)amount;
        }
        if (amount > 0) land.Regrowing.Add(stock);
        return (float)amount;
    }

    // Whether the store gets only what the land gave (a resource whose phase is built), rather than
    // the job's full yield (see the plan's phases): wood since phase 2, game where the animals are known.
    public static bool Limits(GameResource resource, TileStock stock) =>
        resource is GameResource.MainWood or GameResource.BonusWood or GameResource.MainOre or GameResource.BonusOre or GameResource.LuxuryResource or GameResource.Precious
        || (resource == GameResource.BonusFood && stock.Animals != 0);

    // The share of a full load a hunter brings home from this tile (1 where animals aren't known).
    public static float Abundance(TileStock stock) =>
        stock.Animals == 0 || stock.GameFull <= 0 ? 1f : (float)Math.Min(1.0, stock.Game / (EasyHunting * stock.GameFull));

    // What a hunter brings home here, beside a full load of deer: how plentiful the game is and what kind it is (1 where animals
    // aren't known).
    public static float Catch(TileStock stock) =>
        stock.Animals == 0 ? 1f : Abundance(stock) * global::Animals.Meat(stock.Animals);

    // The same for a job: 1 for anything but hunting.
    public static float Catch(Job job) => job.ResourceType == GameResource.BonusFood && job.Stock != null ? Catch(job.Stock) : 1f;

    // Monthly: wood, game and fish grow back on the tiles below full (booked as grown).
    // gameNextDoor: whether animals could wander into a tile where they are gone (always, if not said).
    public static void Month(LandStocks land, WorldLedger ledger = null, Func<TileStock, bool> gameNextDoor = null)
    {
        if (land.Regrowing.Count == 0) return;
        double wood = 0, game = 0, fish = 0;
        foreach (TileStock s in land.Regrowing.ToList())
        {
            // Fields on cleared land, and a forest being cut down, don't grow back.
            if (s.Forest is Forestry.Kept or Forestry.WorkedHard) wood += Grow(ref s.Wood, s.WoodFull, WoodGrowth);
            if (s.Animals == 0) game += Grow(ref s.Game, s.GameFull, GameGrowth);
            else if (s.Game > 0 || gameNextDoor == null || gameNextDoor(s))
                game += Grow(ref s.Game, s.GameFull, global::Animals.Growth(s.Animals));
            fish += Grow(ref s.Fish, s.FishFull, FishGrowth);
            bool woodDone = s.Wood >= s.WoodFull || s.Forest is Forestry.Clearing or Forestry.Cleared;
            if (woodDone && s.Game >= s.GameFull && s.Fish >= s.FishFull) land.Regrowing.Remove(s);
        }
        ledger?.In(TradeMaterial.Wood, Ledger.Grown, wood);
        ledger?.In(Ledger.Game, Ledger.Grown, game);
        ledger?.In(Ledger.Fish, Ledger.Grown, fish);
    }

    // Whether any tile beside this one still has the same animals: wild country, or a hunting ground not yet emptied.
    public static bool GameNextDoor(GameManager gm, TileStock stock)
    {
        foreach (var (x, y) in gm.Grid.Neighbours(stock.X, stock.Y))
        {
            if (!gm.globalMap.TryGetValue(new GenericCoordinate(x, y), out Block block) || (block.animals & stock.Animals) == 0) continue;
            TileStock next = gm.Land.At(x, y);
            if (next == null || next.GameFull <= 0 || next.Game >= 0.1 * next.GameFull) return true;
        }
        return false;
    }

    // A month's growth along the logistic curve; returns what grew.
    private static double Grow(ref double now, double full, double rate)
    {
        if (full <= 0 || now >= full) return 0;
        double from = Math.Max(now, Seed * full);
        double next = now + rate / 12 * from * (1 - from / full);
        // The curve only nears full; close enough is full, so the tile leaves the regrowing list.
        if (next >= Full * full) next = full;
        double grown = next - now;
        now = next;
        return grown;
    }
}
