using System;
using System.Collections.Generic;
using System.Linq;

// The market between settlements (see docs/WEALTH.md). Each settlement weighs, for every item, its
// supply against its demand over the next TargetMonths:
//   supply = stock + TargetMonths x monthly income
//   demand = TargetMonths x monthly use (+ what it wants on hand)
//   value  = base price x clamp(demand / supply, MinFactor, MaxFactor)
// A trade happens when the buyer's value beats the seller's plus the carrying cost; the price is
// halfway between. Values are worked out again after every lot, so a seller keeps selling what it
// needs only while the buyer offers more than its own rising value.
//
// Run is the market in the game (monthly, between a race's own settlements so far). Preview runs
// the same matching on copies of the numbers (stores and purses) and reports the trades that would
// happen without touching the game (MarketMonitor). A buyer keeps back a month's income and buys
// only what it can pay for; the seller is paid.
public static class Market
{
    public const float FoodTargetMonths = 6f;
    public const float TargetMonths = 3f;
    public const float MinFactor = 0.25f, MaxFactor = 4f;
    // A buyer buys in lots of this share of a month's use (or of its demand spread over the target
    // months, for building sites), at most MaxLots a month per item.
    public const float LotMonths = 0.25f;
    public const int MaxLots = 8;
    // Sellers a buyer looks at: its race's nearest settlements, and the nearest of each race it trades with.
    public const int Neighbours = 12;
    // Loads (units x bulk) a pair of settlements can move in a month, per person of the larger one
    // (it does the carrying, so a new camp can still be supplied).
    public const float CarryPerPerson = 10f;
    // Tiles at which carrying doubles an item's cost: on foot, on the race's roads (Trails), with Roads.
    public const float FootRange = 15f, TrailRange = 30f, RoadRange = 45f;

    // A material or a good, as the market sees it.
    public sealed class Item
    {
        public string Id;
        public float Price, Bulk;
        public string Material;         // null for a good
        public GoodDefinition Good;     // null for a material
        public bool IsFood => Material == TradeMaterial.Food;
        public float Months => IsFood ? FoodTargetMonths : TargetMonths;
        public override string ToString() => Id;
    }

    // Materials first, then goods, in catalogue order. Goods kept off the market: ale (perishable,
    // "traded": false) and tier 3 comforts.
    public static List<Item> Items(TradeCatalogue catalogue)
    {
        var items = new List<Item>();
        foreach (MaterialDefinition m in catalogue.Materials.Where(m => m.Price > 0))
        {
            items.Add(new Item { Id = m.Id, Price = m.Price, Bulk = m.Bulk, Material = m.Id });
        }
        foreach (GoodDefinition g in catalogue.Goods.Where(g => g.Price > 0 && g.Traded && g.Tier < 3))
        {
            items.Add(new Item { Id = g.Id, Price = g.Price, Bulk = g.Bulk, Good = g });
        }
        return items;
    }

    // One settlement's position in one item: what it holds, brings in and uses a month, and its
    // supply and demand over the item's target months.
    public struct Standing
    {
        public float Stock, Income, Use, Supply, Demand;
    }

    public static Standing StandingOf(RaceManager race, Town town, Item item)
    {
        TradeManager trades = race.trades;
        float months = item.Months;
        var s = new Standing();
        if (item.IsFood)
        {
            var history = town.FoodState.Months;
            int monthDays = race.timeCounter?.daysInMonth ?? 30;
            s.Stock = town.Store.Food;
            s.Income = history.Count > 0 ? (float)history.Average(m => m.produced) : 0f;
            s.Use = history.Count > 0 ? (float)history.Average(m => m.needed)
                                      : Settlements.People(town, race) * race.raceProperties.FoodConsumption * monthDays;
            s.Demand = months * s.Use;
        }
        else if (item.Material != null)
        {
            s.Stock = item.Material switch
            {
                TradeMaterial.Wood => BuildingMaterial.Stock(town.Store, BuildingMaterial.Wood),
                TradeMaterial.Ore => BuildingMaterial.Stock(town.Store, BuildingMaterial.Ore),
                TradeMaterial.Luxury => town.Store.LuxuryResource,
                _ => trades?.MaterialStock(town, item.Material) ?? 0f,
            };
            s.Income = trades?.Income(town, item.Material) ?? 0f;
            s.Use = trades?.MaterialWanted(town, item.Material) ?? 0f;
            s.Demand = months * s.Use;
            if (item.Material is TradeMaterial.Wood or TradeMaterial.Ore)
            {
                // Everything its building sites still owe.
                string building = item.Material == TradeMaterial.Wood ? BuildingMaterial.Wood : BuildingMaterial.Ore;
                s.Demand += town.constructionsInProgress.Sum(c => Math.Max(0, c.building.Definition.Cost.GetValueOrDefault(building) - c.paid.GetValueOrDefault(building)));
            }
        }
        else
        {
            float need = trades?.GoodNeed(town, item.Good) ?? 0f;
            s.Stock = trades?.GoodStock(town, item.Id) ?? 0f;
            s.Income = trades?.GoodMade(town, item.Id) ?? 0f;
            s.Use = need / item.Good.LifeMonths;
            // What wears out, plus a full shelf.
            s.Demand = months * s.Use + need * (1f + TradeManager.SpareShare);
        }
        s.Supply = s.Stock + months * s.Income;
        return s;
    }

    // What one more unit is worth to the settlement. Zero when it neither has nor uses the item
    // (it takes no part).
    public static float Value(Item item, float supply, float demand)
    {
        if (demand <= 0f) return supply > 0f ? item.Price * MinFactor : 0f;
        if (supply <= 0f) return item.Price * MaxFactor;
        return item.Price * Math.Clamp(demand / supply, MinFactor, MaxFactor);
    }

    public static float Distance(Town a, Town b)
    {
        float dx = a.Location.x - b.Location.x, dy = a.Location.y - b.Location.y;
        return (float)Math.Sqrt(dx * dx + dy * dy);
    }

    // Tiles at which carrying doubles the cost between two settlements: roads only join a race's own.
    public static float Range(RaceManager race, Town a, Town b, bool sameRace)
    {
        if (!sameRace || !a.OnRoad || !b.OnRoad || race.technology?.Knows(Roads.Tech) != true) return FootRange;
        return race.technology.Knows("roads") ? RoadRange : TrailRange;
    }

    public static float CarryCost(Item item, float distance, float range) => item.Price * item.Bulk * distance / range;

    // Whether two races trade: they have met, one of them knows Barter and its merchants reach.
    public static float RaceReach(RaceManager a, RaceManager b)
    {
        if (a.technology?.Contacts.Contains(b) != true) return 0f;
        return Math.Max(a.trades?.TradeReach() ?? 0f, b.trades?.TradeReach() ?? 0f);
    }

    // ---- The dry run ----

    public sealed class Deal
    {
        public RaceManager BuyerRace, SellerRace;
        public Town Buyer, Seller;
        public Item Item;
        public float Amount, Paid, Distance;
        public bool SameRace => BuyerRace == SellerRace;
        public float Price => Amount > 0 ? Paid / Amount : 0f;
    }

    // A buyer that ended the month still short, and why.
    public sealed class Shortfall
    {
        public RaceManager Race;
        public Town Town;
        public Item Item;
        public float Value, Missing;
        public string Reason;
    }

    public sealed class Result
    {
        public List<Item> Items;
        // The last month's trades and what buyers still lacked after it.
        public List<Deal> Deals = new List<Deal>();
        public List<Shortfall> Short = new List<Shortfall>();
        // Each month of the run: wealth paid between a race's own settlements and between races,
        // and how many buyers ran out of money.
        public List<(float own, float between, int cantPay)> Months = new List<(float, float, int)>();
        // Each settlement's standing and value before the market.
        public Dictionary<(Town, Item), (Standing standing, float value)> Before = new Dictionary<(Town, Item), (Standing, float)>();
    }

    private sealed class Party
    {
        public RaceManager Race;
        public Town Town;
        public int Order, People;
        public float Carters, Purse, Keep;
        public Standing[] Standings;
        // Whether it has bought or sold each item this month: a settlement is on one side only, so
        // goods don't go back and forth.
        public bool[] Bought, Sold;
    }

    // Runs the matching on copies of the numbers, for one month or several. The game is not touched.
    // Over several months the economy is frozen as it is now: each month every store gains its
    // income and loses its use, and every purse its income from people (up to its cap); only the
    // trades move things. It shows whether trade keeps going once the first rush is bought.
    public static Result Preview(IEnumerable<RaceManager> races, int months = 1, TradeCatalogue catalogue = null)
    {
        var items = Items(catalogue ?? TradeCatalogue.Standard);
        var result = new Result { Items = items };
        var parties = Parties(races, items, result);
        var sellersOf = Sellers(parties, otherRaces: true);
        for (int month = 0; month < months; month++)
        {
            if (month > 0) NextMonth(parties, items);
            result.Deals.Clear();
            result.Short.Clear();
            Match(parties, items, sellersOf, result);
            result.Months.Add((result.Deals.Where(d => d.SameRace).Sum(d => d.Paid), result.Deals.Where(d => !d.SameRace).Sum(d => d.Paid),
                               result.Short.Count(sh => sh.Reason == CantPay)));
        }
        return result;
    }

    public const string CantPay = "can't pay";

    // The market as it runs in the game, monthly: a race's settlements buy from one another (step 3
    // of docs/WEALTH.md; other races come in step 4). Goods go from store to store and wealth from
    // purse to purse; what was bought and sold is kept in the race's ledger.
    public static Result Run(RaceManager race, TradeCatalogue catalogue = null)
    {
        var items = Items(catalogue ?? race.trades?.Catalogue ?? TradeCatalogue.Standard);
        var result = new Result { Items = items };
        if (race.trades == null || race.buildingManager.AllTowns.Count < 2) return result;
        var parties = Parties(new[] { race }, items, result);
        Match(parties, items, Sellers(parties, otherRaces: false), result);
        int year = race.timeCounter?.currentYear ?? 0;
        foreach (Deal deal in result.Deals) Deliver(deal, year);
        return result;
    }

    // Moves a deal's goods from the seller's store to the buyer's and its price from purse to purse.
    // The store may hold a little less than the matching counted (whole units): the price follows
    // what is really moved.
    private static void Deliver(Deal deal, int year)
    {
        Item item = deal.Item;
        float moved = (float)Math.Floor(Math.Min(deal.Amount, Held(deal.SellerRace, deal.Seller, item)));
        if (moved < 1f) { deal.Amount = deal.Paid = 0f; return; }
        switch (item.Material)
        {
            case TradeMaterial.Food:
                deal.Seller.Store.Food -= (int)moved; deal.Buyer.Store.Food += (int)moved; break;
            case TradeMaterial.Wood:
                BuildingMaterial.Take(ref deal.Seller.Store, BuildingMaterial.Wood, (int)moved); deal.Buyer.Store.Wood += (int)moved; break;
            case TradeMaterial.Ore:
                BuildingMaterial.Take(ref deal.Seller.Store, BuildingMaterial.Ore, (int)moved); deal.Buyer.Store.Ore += (int)moved; break;
            case TradeMaterial.Luxury:
                deal.Seller.Store.LuxuryResource -= (int)moved; deal.Buyer.Store.LuxuryResource += (int)moved; break;
            case null:
                deal.SellerRace.trades.MoveGood(deal.Seller, deal.BuyerRace.trades, deal.Buyer, item.Id, moved); break;
            default:
                deal.SellerRace.trades.MoveMaterial(deal.Seller, deal.BuyerRace.trades, deal.Buyer, item.Material, moved); break;
        }
        deal.Paid *= moved / deal.Amount;
        deal.Amount = moved;
        deal.Buyer.Wealth -= deal.Paid;
        deal.Seller.Wealth += deal.Paid;
        deal.BuyerRace.market.Record(year, deal);
        if (deal.SellerRace != deal.BuyerRace) deal.SellerRace.market.Record(year, deal);
    }

    // What a settlement really holds of an item.
    private static float Held(RaceManager race, Town town, Item item) => item.Material switch
    {
        TradeMaterial.Food => town.Store.Food,
        TradeMaterial.Wood => BuildingMaterial.Stock(town.Store, BuildingMaterial.Wood),
        TradeMaterial.Ore => BuildingMaterial.Stock(town.Store, BuildingMaterial.Ore),
        TradeMaterial.Luxury => town.Store.LuxuryResource,
        null => race.trades.GoodStock(town, item.Id),
        _ => race.trades.MaterialStock(town, item.Material),
    };

    // Each settlement as a party to the market, with its standing in every item (copies).
    private static List<Party> Parties(IEnumerable<RaceManager> races, List<Item> items, Result result)
    {
        var parties = new List<Party>();
        foreach (RaceManager race in races.Where(r => r.trades != null && r.buildingManager?.StartingTown != null).OrderBy(r => r.InstanceId))
        {
            var census = Settlements.Census(race);
            foreach (Town town in race.buildingManager.AllTowns)
            {
                var party = new Party
                {
                    Race = race, Town = town, Order = parties.Count, People = census.GetValueOrDefault(town),
                    Carters = race.trades.CoverageIn(town, "carter"),
                    Purse = town.Wealth, Keep = town.WealthIncome,
                    Standings = items.Select(i => StandingOf(race, town, i)).ToArray(),
                    Bought = new bool[items.Count], Sold = new bool[items.Count],
                };
                parties.Add(party);
                for (int i = 0; i < items.Count; i++)
                {
                    var st = party.Standings[i];
                    result.Before[(town, items[i])] = (st, Value(items[i], st.Supply, st.Demand));
                }
            }
        }
        return parties;
    }

    // Who each settlement may buy from: its race's nearest, and (otherRaces) the nearest of each
    // race it trades with.
    private static Dictionary<Party, List<(Party seller, float distance, float range, float reach)>> Sellers(List<Party> parties, bool otherRaces)
    {
        var sellersOf = new Dictionary<Party, List<(Party seller, float distance, float range, float reach)>>();
        foreach (Party buyer in parties)
        {
            var list = new List<(Party, float, float, float)>();
            foreach (var group in parties.Where(p => p != buyer).GroupBy(p => p.Race))
            {
                bool same = group.Key == buyer.Race;
                if (!same && !otherRaces) continue;
                float reach = same ? 1f : RaceReach(buyer.Race, group.Key);
                if (reach <= 0f) continue;
                foreach (Party p in group.OrderBy(p => Distance(buyer.Town, p.Town)).ThenBy(p => p.Order).Take(Neighbours))
                {
                    list.Add((p, Distance(buyer.Town, p.Town), Range(buyer.Race, buyer.Town, p.Town, same), reach));
                }
            }
            sellersOf[buyer] = list;
        }
        return sellersOf;
    }

    // A month of the frozen economy: stores gain income and lose use, purses gain income.
    private static void NextMonth(List<Party> parties, List<Item> items)
    {
        foreach (Party p in parties)
        {
            p.Purse = Math.Max(p.Purse, Math.Min(p.Purse + p.Keep, p.Keep * 12f * Wealth.CapYears));
            for (int i = 0; i < items.Count; i++)
            {
                ref Standing s = ref p.Standings[i];
                s.Stock = Math.Max(0f, s.Stock + s.Income - s.Use);
                s.Supply = s.Stock + items[i].Months * s.Income;
                p.Bought[i] = p.Sold[i] = false;
            }
        }
    }

    // One month's matching.
    private static void Match(List<Party> parties, List<Item> items,
                              Dictionary<Party, List<(Party seller, float distance, float range, float reach)>> sellersOf, Result result)
    {
        // Loads left to carry between each pair this month.
        var capacity = new Dictionary<(int, int), float>();
        float CapacityLeft(Party a, Party b, float reach)
        {
            var key = a.Order < b.Order ? (a.Order, b.Order) : (b.Order, a.Order);
            if (!capacity.TryGetValue(key, out float left))
            {
                float carters = 1f + (a.Carters + b.Carters) / 2f;
                capacity[key] = left = CarryPerPerson * Math.Max(1, Math.Max(a.People, b.People)) * carters * reach;
            }
            return left;
        }
        void UseCapacity(Party a, Party b, float loads)
        {
            var key = a.Order < b.Order ? (a.Order, b.Order) : (b.Order, a.Order);
            capacity[key] -= loads;
        }

        var deals = new Dictionary<(Party, Party, Item), Deal>();
        for (int i = 0; i < items.Count; i++)
        {
            Item item = items[i];
            float ValueOf(Party p) => Value(item, p.Standings[i].Supply, p.Standings[i].Demand);
            // The most desperate first.
            var buyers = parties.Where(p => ValueOf(p) > item.Price)
                                .OrderByDescending(p => ValueOf(p) / item.Price).ThenBy(p => p.Order).ToList();
            foreach (Party buyer in buyers)
            {
                if (buyer.Sold[i]) continue;
                float lot = Math.Max(1f, LotMonths * Math.Max(buyer.Standings[i].Use, buyer.Standings[i].Demand / item.Months));
                string stopped = null;
                for (int n = 0; n < MaxLots; n++)
                {
                    float want = ValueOf(buyer);
                    if (want <= item.Price) { stopped = null; break; }
                    Party best = null;
                    float bestDelivered = float.MaxValue, bestDistance = 0f, bestReach = 0f, bestRoom = 0f;
                    bool anyStock = false, anyCheapEnough = false;
                    foreach (var (seller, distance, range, reach) in sellersOf[buyer])
                    {
                        if (seller.Bought[i] || seller.Standings[i].Stock < 1f) continue;
                        anyStock = true;
                        float delivered = ValueOf(seller) + CarryCost(item, distance, range);
                        if (delivered >= want) continue;
                        anyCheapEnough = true;
                        float room = item.Bulk > 0f ? CapacityLeft(buyer, seller, reach) / item.Bulk : float.MaxValue;
                        if (room < 1f) continue;
                        if (delivered < bestDelivered)
                        {
                            best = seller; bestDelivered = delivered; bestDistance = distance; bestReach = reach; bestRoom = room;
                        }
                    }
                    if (best == null)
                    {
                        stopped = !anyStock ? "nobody has any" : !anyCheapEnough ? "too dear or too far" : "no carrying capacity left";
                        break;
                    }
                    float price = (want + bestDelivered) / 2f;
                    float affordable = (float)Math.Floor(Math.Max(0f, buyer.Purse - buyer.Keep) / price);
                    if (affordable < 1f) { stopped = CantPay; break; }
                    float amount = (float)Math.Floor(Math.Min(Math.Min(Math.Min(lot, best.Standings[i].Stock), bestRoom), affordable));
                    if (amount < 1f) { stopped = "no carrying capacity left"; break; }
                    buyer.Purse -= amount * price;
                    best.Purse += amount * price;

                    buyer.Bought[i] = best.Sold[i] = true;
                    buyer.Standings[i].Supply += amount;
                    buyer.Standings[i].Stock += amount;
                    best.Standings[i].Supply -= amount;
                    best.Standings[i].Stock -= amount;
                    UseCapacity(buyer, best, amount * item.Bulk);
                    if (!deals.TryGetValue((buyer, best, item), out Deal deal))
                    {
                        deals[(buyer, best, item)] = deal = new Deal
                        {
                            BuyerRace = buyer.Race, SellerRace = best.Race, Buyer = buyer.Town, Seller = best.Town, Item = item, Distance = bestDistance,
                        };
                        result.Deals.Add(deal);
                    }
                    deal.Amount += amount;
                    deal.Paid += amount * price;
                    if (n == MaxLots - 1) stopped = "bought its most lots this month";
                }
                var after = buyer.Standings[i];
                float missing = after.Demand - after.Supply;
                if (stopped != null && missing >= 1f)
                {
                    result.Short.Add(new Shortfall { Race = buyer.Race, Town = buyer.Town, Item = item, Value = ValueOf(buyer), Missing = missing, Reason = stopped });
                }
            }
        }
    }
}
