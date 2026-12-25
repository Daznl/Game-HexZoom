using System;
using System.Collections.Generic;
using System.Linq;

// The market between settlements (see docs/WEALTH.md). Each settlement weighs, for every item, its
// supply against its demand over the next TargetMonths:
//   supply = stock + TargetMonths x monthly income
//   demand = TargetMonths x monthly use (+ what it wants on hand)
//   value  = base price x clamp(demand / supply, MinFactor, MaxFactor)
// A trade happens when the buyer's value beats the seller's plus the carrying cost; the price is
// halfway between. How dear carrying is depends on the way (see Transport). Food isn't charged for
// carriage: part of it is eaten or spoils on the way, so the buyer values a load only by the share
// that will arrive. Values are worked out again after every lot, so a seller keeps selling what it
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
    // Tiles at which a porter's carrying doubles an item's cost; a better mode goes as many times further as it carries better.
    public const float FootRange = 15f;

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
                                      : town.FoodState.Rations(Settlements.People(town, race)) * race.raceProperties.FoodConsumption * monthDays;
            s.Demand = months * s.Use;
        }
        else if (item.Material != null)
        {
            s.Stock = item.Material switch
            {
                TradeMaterial.Wood => BuildingMaterial.Stock(town.Store, BuildingMaterial.Wood),
                TradeMaterial.Ore => BuildingMaterial.Stock(town.Store, BuildingMaterial.Ore),
                TradeMaterial.Luxury => town.Store.LuxuryResource,
                TradeMaterial.Precious => town.Store.Precious,
                _ => trades?.MaterialStock(town, item.Material) ?? 0f,
            };
            s.Income = trades?.Income(town, item.Material) ?? 0f;
            s.Use = trades?.MaterialWanted(town, item.Material) ?? 0f;
            // Fuel its own forests don't give (see Settlements.MeasureFuel).
            if (item.Material == TradeMaterial.Wood) s.Use += town.FuelShortfall / 12f;
            s.Demand = months * s.Use;
            if (item.Material is TradeMaterial.Wood or TradeMaterial.Ore)
            {
                // Everything its building sites still owe.
                string building = item.Material == TradeMaterial.Wood ? BuildingMaterial.Wood : BuildingMaterial.Ore;
                s.Demand += town.constructionsInProgress.Sum(c => Math.Max(0, c.CostOf(building) - c.paid.GetValueOrDefault(building)));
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

    public static float Distance(IGrid grid, Town a, Town b) => grid.Straight(a.Location.x, a.Location.y, b.Location.x, b.Location.y);

    public static float CarryCost(Item item, CarryWay way) => item.Price * item.Bulk * way.Effort / FootRange;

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
        public CarryWay Way;
        // Of what is sent, the share that arrives (less than all only for food).
        public float Share => Item.IsFood ? Way.Delivered : 1f;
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
    // of docs/WEALTH.md; other races come in step 4). The goods and the price travel: carriers from
    // the larger of the two settlements take one to the other and bring the other back (Caravan).
    // What was bought and sold is kept in the race's ledger when the carriers set out.
    public static Result Run(RaceManager race, TradeCatalogue catalogue = null)
    {
        var items = Items(catalogue ?? race.trades?.Catalogue ?? TradeCatalogue.Standard);
        var result = new Result { Items = items };
        if (race.trades == null || race.buildingManager.AllTowns.Count < 2) return result;
        var parties = Parties(new[] { race }, items, result);
        Match(parties, items, Sellers(parties, otherRaces: false), result);
        int year = race.timeCounter?.currentYear ?? 0;
        var people = parties.ToDictionary(p => p.Town, p => p.People);
        foreach (var pair in result.Deals.GroupBy(d => (d.Seller, d.Buyer))) Send(race, pair.ToList(), people, year);
        return result;
    }

    // ---- Carrying ----

    // A settlement keeps at most this share of its people away carrying for the market at once (at least one).
    public const float CarrierShare = 0.1f;

    // Carriers set out with one pair's deals. They come from the larger settlement (by people), as
    // many as the loads need (Founding.Load each, by boat when the way crosses water) and it can
    // spare; the deals shrink to what they can carry. The seller's goods and the buyer's price leave
    // their stores now, so nothing is sold or spent twice.
    private static void Send(RaceManager race, List<Deal> deals, Dictionary<Town, int> people, int year)
    {
        Town seller = deals[0].Seller, buyer = deals[0].Buyer;
        // The store may hold a little less than the matching counted (whole units).
        foreach (Deal deal in deals) Shrink(deal, Math.Min(deal.Amount, Held(race, seller, deal.Item)));
        float loads = deals.Sum(d => d.Amount * d.Item.Bulk);
        if (loads <= 0f) return;

        bool sellerCarries = people.GetValueOrDefault(seller) >= people.GetValueOrDefault(buyer);
        Town home = sellerCarries ? seller : buyer, other = sellerCarries ? buyer : seller;
        bool byBoat = deals[0].Way.ByWater
                      || (Founding.CrossesWater(race, home.Location.x, home.Location.y, other.Location.x, other.Location.y)
                          && race.technology?.Knows("rafts") == true);
        float load = Founding.Load(race, byBoat);
        int away = race.market.Caravans.Where(c => c.Home == home).Sum(c => c.Carriers.Count);
        int allowed = Math.Max(1, (int)(CarrierShare * people.GetValueOrDefault(home))) - away;
        int wanted = Math.Min(allowed, (int)Math.Ceiling(loads / load));

        var caravan = new Caravan { Home = home, Other = other, SellerCarries = sellerCarries, Share = deals[0].Way.Delivered };
        for (int i = 0; i < wanted; i++)
        {
            if (!Founding.TakePorter(race, home, "Carry for the market", caravan.Carriers, caravan.Jobs)) break;
        }
        if (caravan.Carriers.Count == 0)
        {
            foreach (Deal deal in deals) Shrink(deal, 0f);
            return;
        }
        // What they can carry, in the order the deals were made.
        float room = caravan.Carriers.Count * load;
        foreach (Deal deal in deals)
        {
            Shrink(deal, Math.Min(deal.Amount, (float)Math.Floor(room / deal.Item.Bulk)));
            room -= deal.Amount * deal.Item.Bulk;
            if (deal.Amount < 1f) continue;
            Put(race, seller, deal.Item, -deal.Amount);
            buyer.Wealth -= deal.Paid;
            caravan.Goods.Add((deal.Item, deal.Amount));
            caravan.Price += deal.Paid;
            race.market.Record(year, deal);
        }

        // For the need of a road between the two (see Needs).
        float carried = caravan.Goods.Sum(g => g.amount * g.item.Bulk);
        if (carried > 0f)
        {
            seller.Needs.Carried(buyer, carried);
            buyer.Needs.Carried(seller, carried);
        }

        // For the need of a market and a harbour (see Needs).
        foreach (Town town in new[] { seller, buyer })
        {
            town.Needs.TradeThisMonth += caravan.Price;
            if (byBoat) town.Needs.SeaTradeThisMonth += caravan.Price;
        }

        int today = race.timeCounter.totalDays;
        int days = Math.Max(1, (int)Math.Ceiling(Founding.RouteDays(race, home.Location.x, home.Location.y, other.Location.x, other.Location.y)));
        // Their own food for the road there and back comes out of their store.
        int road = Math.Min(Math.Max(0, home.Store.Food), 2 * days * caravan.Carriers.Count * Math.Max(1, race.raceProperties.FoodConsumption));
        home.Store.Food -= road;
        Ledger.Out(race, TradeMaterial.Food, Ledger.Eaten, road);
        caravan.DepartDay = today;
        caravan.ArriveDay = today + days;
        caravan.HomeDay = today + 2 * days;
        race.market.Caravans.Add(caravan);
    }

    // A deal cut down to whole units it can really have; the price follows.
    private static void Shrink(Deal deal, float amount)
    {
        amount = (float)Math.Floor(Math.Max(0f, amount));
        if (amount >= deal.Amount) return;
        deal.Paid = amount < 1f ? 0f : deal.Paid * amount / deal.Amount;
        deal.Amount = amount < 1f ? 0f : amount;
    }

    // Daily: carriers reach the other settlement and hand over what they brought out (the goods,
    // when the seller carries; the price, when the buyer does) and take the rest home.
    public static void UpdateCaravans(RaceManager race)
    {
        int today = race.timeCounter.totalDays;
        foreach (Caravan caravan in race.market.Caravans.ToList())
        {
            Founding.StrikeOffDead(race, caravan.Carriers);
            if (!caravan.Arrived && today >= caravan.ArriveDay)
            {
                caravan.Arrived = true;
                if (caravan.SellerCarries) Unload(race, caravan, caravan.Other);
                else caravan.Other.Wealth += caravan.Price;
            }
            if (today < caravan.HomeDay) continue;
            if (caravan.SellerCarries) caravan.Home.Wealth += caravan.Price;
            else Unload(race, caravan, caravan.Home);
            Founding.ReleasePorters(race, caravan.Carriers, caravan.Jobs);
            race.market.Caravans.Remove(caravan);
        }
    }

    private static void Unload(RaceManager race, Caravan caravan, Town buyer)
    {
        foreach (var (item, sent) in caravan.Goods)
        {
            float amount = sent;
            if (item.IsFood)
            {
                // The carriers eat of it on the way, and some spoils.
                amount = (float)Math.Floor(sent * caravan.Share);
                Ledger.Out(race, TradeMaterial.Food, "lost on the way to market", (int)sent - (int)amount);
            }
            Put(race, buyer, item, amount);
            if (item.IsFood && amount > 0) buyer.FoodState.ImportedThisMonth += amount;
            if (item.Material == TradeMaterial.Wood && amount > 0) buyer.WoodImportedThisMonth += amount;
        }
        caravan.Delivered = true;
    }

    // Adds an item to a settlement's store (a negative amount takes it out).
    private static void Put(RaceManager race, Town town, Item item, float amount)
    {
        int whole = (int)amount;
        switch (item.Material)
        {
            case TradeMaterial.Food: town.Store.Food += whole; break;
            case TradeMaterial.Wood:
                if (whole < 0) BuildingMaterial.Take(ref town.Store, BuildingMaterial.Wood, -whole); else town.Store.Wood += whole;
                break;
            case TradeMaterial.Ore:
                if (whole < 0) BuildingMaterial.Take(ref town.Store, BuildingMaterial.Ore, -whole); else town.Store.Ore += whole;
                break;
            case TradeMaterial.Luxury: town.Store.LuxuryResource += whole; break;
            case TradeMaterial.Precious: town.Store.Precious += whole; break;
            case null: race.trades.AddGood(town, item.Id, amount); break;
            default: race.trades.AddMaterial(town, item.Material, amount); break;
        }
    }

    // What is on the road to a settlement of an item, bought and not yet delivered.
    private static float Inbound(RaceManager race, Town town, Item item)
    {
        float sum = 0f;
        foreach (Caravan c in race.market?.Caravans ?? Enumerable.Empty<Caravan>())
        {
            if (c.Delivered || c.Buyer != town) continue;
            foreach (var (it, amount) in c.Goods) if (it.Id == item.Id) sum += it.IsFood ? amount * c.Share : amount;
        }
        return sum;
    }

    // What a settlement really holds of an item.
    private static float Held(RaceManager race, Town town, Item item) => item.Material switch
    {
        TradeMaterial.Food => town.Store.Food,
        TradeMaterial.Wood => BuildingMaterial.Stock(town.Store, BuildingMaterial.Wood),
        TradeMaterial.Ore => BuildingMaterial.Stock(town.Store, BuildingMaterial.Ore),
        TradeMaterial.Luxury => town.Store.LuxuryResource,
        TradeMaterial.Precious => town.Store.Precious,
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
                    Standings = items.Select(i => WithInbound(StandingOf(race, town, i), Inbound(race, town, i))).ToArray(),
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

    // Goods bought and on the road count towards supply, so a settlement doesn't buy them again
    // (but it can't sell them before they arrive).
    private static Standing WithInbound(Standing s, float inbound)
    {
        s.Supply += inbound;
        return s;
    }

    // Who each settlement may buy from: its race's nearest, and (otherRaces) the nearest of each
    // race it trades with.
    private static Dictionary<Party, List<(Party seller, CarryWay way, float reach)>> Sellers(List<Party> parties, bool otherRaces)
    {
        var sellersOf = new Dictionary<Party, List<(Party seller, CarryWay way, float reach)>>();
        var roads = new Dictionary<RaceManager, RoadDistances>();
        foreach (Party buyer in parties)
        {
            IGrid grid = buyer.Race.Grid;
            var list = new List<(Party, CarryWay, float)>();
            if (!roads.TryGetValue(buyer.Race, out RoadDistances network)) roads[buyer.Race] = network = new RoadDistances(buyer.Race);
            foreach (var group in parties.Where(p => p != buyer).GroupBy(p => p.Race))
            {
                bool same = group.Key == buyer.Race;
                if (!same && !otherRaces) continue;
                float reach = same ? 1f : RaceReach(buyer.Race, group.Key);
                if (reach <= 0f) continue;
                foreach (Party p in group.OrderBy(p => Distance(grid, buyer.Town, p.Town)).ThenBy(p => p.Order).Take(Neighbours))
                {
                    list.Add((p, Transport.Way(buyer.Race, buyer.Town, p.Town, same, network), reach));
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
                              Dictionary<Party, List<(Party seller, CarryWay way, float reach)>> sellersOf, Result result)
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
                    CarryWay bestWay = default;
                    float bestGain = 0f, bestDelivered = 0f, bestWorth = 0f, bestReach = 0f, bestRoom = 0f;
                    bool anyStock = false, anyCheapEnough = false;
                    foreach (var (seller, way, reach) in sellersOf[buyer])
                    {
                        if (seller.Bought[i] || seller.Standings[i].Stock < 1f) continue;
                        anyStock = true;
                        // What a unit sent is worth to the buyer, and what it costs to send.
                        float worth = item.IsFood ? want * way.Delivered : want;
                        float delivered = ValueOf(seller) + (item.IsFood ? 0f : CarryCost(item, way));
                        if (delivered >= worth) continue;
                        anyCheapEnough = true;
                        float room = item.Bulk > 0f ? CapacityLeft(buyer, seller, reach) / item.Bulk : float.MaxValue;
                        if (room < 1f) continue;
                        if (worth - delivered > bestGain)
                        {
                            best = seller; bestGain = worth - delivered; bestDelivered = delivered; bestWorth = worth; bestWay = way;
                            bestReach = reach; bestRoom = room;
                        }
                    }
                    if (best == null)
                    {
                        stopped = !anyStock ? "nobody has any" : !anyCheapEnough ? "too dear or too far" : "no carrying capacity left";
                        break;
                    }
                    float price = (bestWorth + bestDelivered) / 2f;
                    float affordable = (float)Math.Floor(Math.Max(0f, buyer.Purse - buyer.Keep) / price);
                    if (affordable < 1f) { stopped = CantPay; break; }
                    float amount = (float)Math.Floor(Math.Min(Math.Min(Math.Min(lot, best.Standings[i].Stock), bestRoom), affordable));
                    if (amount < 1f) { stopped = "no carrying capacity left"; break; }
                    buyer.Purse -= amount * price;
                    best.Purse += amount * price;

                    buyer.Bought[i] = best.Sold[i] = true;
                    float arriving = item.IsFood ? amount * bestWay.Delivered : amount;
                    buyer.Standings[i].Supply += arriving;
                    buyer.Standings[i].Stock += arriving;
                    best.Standings[i].Supply -= amount;
                    best.Standings[i].Stock -= amount;
                    UseCapacity(buyer, best, amount * item.Bulk);
                    if (!deals.TryGetValue((buyer, best, item), out Deal deal))
                    {
                        deals[(buyer, best, item)] = deal = new Deal
                        {
                            BuyerRace = buyer.Race, SellerRace = best.Race, Buyer = buyer.Town, Seller = best.Town, Item = item, Way = bestWay, Distance = Distance(buyer.Race.Grid, buyer.Town, best.Town),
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

// Carriers taking market goods between two of a race's settlements (see Market.Send): out to the
// other settlement with the goods or the price, and home with the other.
public class Caravan
{
    // Where the carriers live, and where they go.
    public Town Home, Other;
    // Whether the carriers are the seller's (taking the goods out, bringing the price back) or the
    // buyer's (taking the price out, bringing the goods back).
    public bool SellerCarries;
    public readonly List<(Market.Item item, float amount)> Goods = new List<(Market.Item, float)>();
    public float Price;
    // Of the food sent, the share that arrives (see Transport).
    public float Share = 1f;
    public readonly List<Character> Carriers = new List<Character>();
    public readonly List<Job> Jobs = new List<Job>();
    public int DepartDay, ArriveDay, HomeDay;
    public bool Arrived, Delivered;

    public Town Seller => SellerCarries ? Home : Other;
    public Town Buyer => SellerCarries ? Other : Home;

    // "40 ore, 120 tools"
    public string Load => string.Join(", ", Goods.Select(g => $"{g.amount:N0} {g.item.Id.Replace('_', ' ')}"));

    // Where the carriers are: along the straight line out, then back.
    public (int x, int y) Position(int today, IGrid grid)
    {
        float f = today < ArriveDay
            ? (today - DepartDay) / (float)Math.Max(1, ArriveDay - DepartDay)
            : 1f - (today - ArriveDay) / (float)Math.Max(1, HomeDay - ArriveDay);
        f = Math.Clamp(f, 0f, 1f);
        return grid.Along(Home.Location.x, Home.Location.y, Other.Location.x, Other.Location.y, f);
    }

    // "Carrying 40 ore to Ashford, at 120,44" / "Bringing 40 ore back from Ashford, at 118,44"
    public string Describe(int today, IGrid grid)
    {
        var (x, y) = Position(today, grid);
        string what = SellerCarries
            ? (Arrived ? $"Bringing the price of {Load} back from {Other.Name}" : $"Carrying {Load} to {Other.Name} for the market")
            : (Arrived ? $"Bringing {Load} back from {Other.Name}, bought at market" : $"Going to {Other.Name} to fetch {Load}, bought at market");
        return $"{what}, at {x},{y}";
    }
}
