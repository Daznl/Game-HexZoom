using System;
using System.Collections.Generic;
using System.Linq;

// Booking stuff in the world's books (WorldLedger, on GameManager) and counting what the world
// holds, to check the two agree (see docs/RESOURCES_PLAN.md, "The world ledger"). Materials go by
// their trade names (food, wood, ore, luxury, hides, wool), goods by their ids, and what lives on
// the land as game and fish. Without a map (some tests) nothing is booked.
public static class Ledger
{
    public const string Game = "game", Fish = "fish", Livestock = "livestock";

    // Reasons used in more than one place.
    public const string Eaten = "eaten", Rotted = "rotted", Built = "built into buildings", Opening = "opening stock", Grown = "grown";

    public static void In(RaceManager race, string material, string reason, double amount) => race?.gameManager?.Ledger?.In(material, reason, amount);
    public static void Out(RaceManager race, string material, string reason, double amount) => race?.gameManager?.Ledger?.Out(material, reason, amount);

    // A known leak, booked so the books balance and the report lists it: "from nothing: hunters".
    public static void FromNothing(RaceManager race, string material, string what, double amount) =>
        In(race, material, $"{WorldLedger.FromNothing}: {what}", amount);

    public static string MaterialOf(GameResource resource) => resource switch
    {
        GameResource.MainWood or GameResource.BonusWood => TradeMaterial.Wood,
        GameResource.MainOre or GameResource.BonusOre => TradeMaterial.Ore,
        GameResource.LuxuryResource => TradeMaterial.Luxury,
        GameResource.Precious => TradeMaterial.Precious,
        GameResource.BonusFood => Game,
        GameResource.Fish => Fish,
        _ => TradeMaterial.Food,
    };

    // Everything the world holds, by material: on the land, in every settlement's store and
    // workshops, at settlements being founded, and on the road (porters, carriers, travellers,
    // scouts).
    public static Dictionary<string, double> Held(GameManager gm, IEnumerable<RaceManager> races)
    {
        var held = new Dictionary<string, double>();
        void Add(string material, double amount)
        {
            if (amount != 0) held[material] = held.GetValueOrDefault(material) + amount;
        }
        foreach (TileStock s in gm.Land.Tiles.Values)
        {
            Add(TradeMaterial.Wood, s.Wood);
            Add(TradeMaterial.Ore, s.Ore);
            Add(TradeMaterial.Luxury, s.Stone);
            Add(TradeMaterial.Precious, s.Precious);
            Add(Game, s.Game);
            Add(Fish, s.Fish);
            Add(Livestock, s.Pasture.Herd.Animals);
        }
        foreach (RaceManager race in races)
        {
            if (race.buildingManager?.StartingTown == null) continue;
            int eat = Math.Max(1, race.raceProperties.FoodConsumption);
            foreach (Town town in race.buildingManager.AllTowns)
            {
                ResourceStruct store = town.Store;
                Add(TradeMaterial.Food, store.Food + store.BonusFood);
                Add(TradeMaterial.Wood, store.Wood + store.BonusWood);
                Add(TradeMaterial.Ore, store.Ore + store.BonusOre);
                Add(TradeMaterial.Luxury, store.LuxuryResource);
                Add(TradeMaterial.Precious, store.Precious);
                if (race.trades != null) foreach (var (id, amount) in race.trades.Holdings(town)) Add(id, amount);
            }
            // What has reached a ruin and not yet been taken on (LifeCycle).
            foreach (Town ruin in race.buildingManager.Ruins)
            {
                Add(TradeMaterial.Food, ruin.Store.Food + ruin.Store.BonusFood);
                Add(TradeMaterial.Wood, ruin.Store.Wood + ruin.Store.BonusWood);
                Add(TradeMaterial.Ore, ruin.Store.Ore + ruin.Store.BonusOre);
                Add(TradeMaterial.Luxury, ruin.Store.LuxuryResource);
                Add(TradeMaterial.Precious, ruin.Store.Precious);
            }
            foreach (TownConstruction site in race.buildingManager.Foundings)
            {
                Add(TradeMaterial.Food, site.Stock.Food);
                Add(TradeMaterial.Wood, site.Stock.Wood + site.Stock.BonusWood);
            }
            foreach (SupplyRun run in race.buildingManager.SupplyRuns.Where(r => !r.Delivered))
            {
                Add(TradeMaterial.Wood, run.Wood);
                Add(TradeMaterial.Food, run.Food);
            }
            foreach (Caravan caravan in race.market.Caravans.Where(c => !c.Delivered))
                foreach (var (item, amount) in caravan.Goods) Add(item.Material ?? item.Id, amount);
            if (race.travel != null) foreach (Whereabouts w in race.travel.Away.Values) Add(TradeMaterial.Food, w.Food);
            foreach (Expedition e in race.explorationManager?.expeditionManager?.expeditions ?? Enumerable.Empty<Expedition>())
                Add(TradeMaterial.Food, e.Supplies * eat);
        }
        return held;
    }

    // Materials whose holdings and books disagree by more than the tolerance: "wood: held 1,204,
    // books 1,180 (+24 unbooked)".
    public static List<string> Mismatches(GameManager gm, IEnumerable<RaceManager> races, double tolerance = 1.0)
    {
        var held = Held(gm, races);
        var problems = new List<string>();
        foreach (string material in held.Keys.Union(gm.Ledger.Materials).OrderBy(m => m))
        {
            double h = held.GetValueOrDefault(material), books = gm.Ledger.Net(material);
            // Settlements keep goods and hides as single-precision numbers, which drift by about one in
            // ten thousand over the years (hides pile up by the hundred thousand); a real leak keeps
            // growing and is soon far larger.
            if (Math.Abs(h - books) > tolerance + 1e-4 * Math.Abs(books))
                problems.Add($"{material}: held {h:N1}, books {books:N1} ({h - books:+#,0.0;-#,0.0} unbooked)");
        }
        return problems;
    }

    // "food: grown: fields +1,204,000; eaten -1,100,000; ...", the largest flows first.
    public static string Report(GameManager gm, string material) =>
        string.Join("; ", gm.Ledger.Flows.Where(kv => kv.Key.material == material).OrderByDescending(kv => Math.Abs(kv.Value))
                              .Select(kv => $"{kv.Key.reason} {kv.Value:+#,0;-#,0}"));
}
