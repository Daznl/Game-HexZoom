using System;
using System.Collections.Generic;
using System.Linq;

// A race's trades: crafters who turn materials into goods, and services such as healers and guards.
// Each settlement runs its own (see docs/SETTLEMENT_STORES.md): its workshops' jobs go to its
// own people, its crafters work the materials in its store, and its goods serve its own people.
//
// Monthly, in each settlement, each trade is given as many jobs as it can use (see Plan):
//   craft   - limited by its materials and by the demand for its good. Materials count what came
//             in last month plus a share of any stockpile (StockDrawdownMonths), so a big pile of
//             ore sets off a boom of smiths that shrinks to what the mines bring in once the pile
//             is used up. Demand is what the users wear out plus refilling the stock: empty shelves
//             mean a rush of work, full ones only replacement.
//   service - one worker per `ratio` people (or towns), as long as its materials last.
// Trades grow at most by half (+2) a month and shrink by a quarter (at least 1), so booms and busts
// play out over months rather than overnight.
//
// Daily, everyone in a trade works if their materials are in store (see Day), and hunters and
// herders bring in hides and wool. The goods in use and the filled service posts give effects
// (Modifier): each settlement's, averaged over the race's people, add to the race's technology
// modifiers.
public class TradeManager
{
    public const float StockDrawdownMonths = 24f;
    public const float RefillMonths = 6f;
    public const float SpareShare = 0.25f;
    public const float IncomeShare = 0.75f;     // of wood/ore/luxury income; the rest is left for building
    public const float GrowthPerMonth = 0.5f;
    public const float ShrinkPerMonth = 0.25f;
    public const float HidesPerHunter = 1f;     // per worker-day

    public TradeCatalogue Catalogue { get; }
    private readonly RaceManager race;

    // One settlement's trades: its workshops' jobs, the goods and materials in its store, and what
    // they do for its people.
    private class TownTrades
    {
        public Town Town;
        public readonly Dictionary<string, float> Goods = new Dictionary<string, float>();
        // Hides and wool (the other materials live in the settlement's resource store).
        public readonly Dictionary<string, float> Materials = new Dictionary<string, float>();
        // Material income: this month so far, and last month's.
        public readonly Dictionary<string, float> MonthIncome = new Dictionary<string, float>();
        public readonly Dictionary<string, float> LastIncome = new Dictionary<string, float>();
        public readonly Dictionary<TradeDefinition, List<Job>> Jobs = new Dictionary<TradeDefinition, List<Job>>();
        // Worker-days actually worked this month (materials permitting), per trade.
        public readonly Dictionary<TradeDefinition, float> WorkedDays = new Dictionary<TradeDefinition, float>();
        public readonly Dictionary<string, float> Modifiers = new Dictionary<string, float>();
        public readonly Dictionary<string, float> Coverage = new Dictionary<string, float>();
        // Goods wanted last month that its own crafters couldn't make.
        public readonly Dictionary<string, float> Unmet = new Dictionary<string, float>();
        public readonly Dictionary<string, float> Shortfall = new Dictionary<string, float>();
        // Materials its trades would like to use in a month, at the last plan (see Market).
        public readonly Dictionary<string, float> Wanted = new Dictionary<string, float>();
        // Goods its crafters made: this month so far, and last month.
        public readonly Dictionary<string, float> MonthMade = new Dictionary<string, float>();
        public readonly Dictionary<string, float> LastMade = new Dictionary<string, float>();
        public readonly Dictionary<string, int> Targets = new Dictionary<string, int>();
        // Its users, counted monthly.
        public int People, Workers, Households;

        public int Count(TradeDefinition trade) => Jobs.TryGetValue(trade, out var list) ? list.Count(j => j.AssignedCharacter != null) : 0;
    }

    private readonly Dictionary<Town, TownTrades> settlements = new Dictionary<Town, TownTrades>();
    private readonly Dictionary<string, float> modifiers = new Dictionary<string, float>();
    private int daysThisMonth;

    private TownTrades Of(Town town)
    {
        if (!settlements.TryGetValue(town, out TownTrades trades)) settlements[town] = trades = new TownTrades { Town = town };
        return trades;
    }

    // An abandoned settlement has no trades.
    public void Forget(Town town) => settlements.Remove(town);

    // The race's settlements' trades, in settlement order (so a run plays out the same every time).
    private List<TownTrades> All => race.buildingManager.AllTowns.Select(Of).ToList();

    // Most workers each trade has had, and the target each trade was last given (for diagnostics).
    public Dictionary<string, int> PeakWorkers { get; } = new Dictionary<string, int>();
    public Dictionary<string, int> Targets { get; } = new Dictionary<string, int>();
    // Share of each good's users who have one, and of each service's posts filled (0-1), over the
    // whole race.
    public Dictionary<string, float> Coverage { get; } = new Dictionary<string, float>();
    // Wood, ore and rare stones the trades wanted at the last plan and couldn't have, per month,
    // all settlements together (see ResourceNeeds).
    public Dictionary<string, float> Shortfall { get; } = new Dictionary<string, float>();

    public TradeManager(RaceManager race, TradeCatalogue catalogue = null)
    {
        this.race = race;
        Catalogue = catalogue ?? TradeCatalogue.Standard;
    }

    public float Modifier(string effect) => modifiers.GetValueOrDefault(effect);
    public float GoodStock(string id) => All.Sum(t => t.Goods.GetValueOrDefault(id));
    public float GoodStock(Town town, string id) => Of(town).Goods.GetValueOrDefault(id);
    // Everything in the settlement's workshops and on its shelves: hides, wool and the like, and goods (Ledger).
    public IEnumerable<(string id, float amount)> Holdings(Town town)
    {
        TownTrades t = Of(town);
        foreach (var (id, amount) in t.Materials) yield return (id, amount);
        foreach (var (id, amount) in t.Goods) yield return (id, amount);
    }
    // Holdings without making an entry for a settlement that has none, for the game's inspector (reading must change nothing).
    public IEnumerable<(string id, float amount)> HoldingsSoFar(Town town) => settlements.ContainsKey(town) ? Holdings(town) : Enumerable.Empty<(string, float)>();
    public float MaterialStock(string id) => All.Sum(t => t.Materials.GetValueOrDefault(id));
    // What came in of a material last month (all settlements, or one).
    public float Income(string material) => All.Sum(t => t.LastIncome.GetValueOrDefault(material));
    public float Income(Town town, string material) => Of(town).LastIncome.GetValueOrDefault(material);
    // What one settlement's trades wanted and couldn't have, per month.
    public float ShortfallIn(Town town, string material) => Of(town).Shortfall.GetValueOrDefault(material);
    public Dictionary<string, float> ShortfallOf(Town town) => Of(town).Shortfall;
    public float CoverageIn(Town town, string id) => Of(town).Coverage.GetValueOrDefault(id);
    // For the market (docs/WEALTH.md): hides and wool in one settlement, what its trades would like
    // to use of a material in a month, what its crafters made of a good last month, and how many of
    // a good its users want in use.
    public float MaterialStock(Town town, string id) => Of(town).Materials.GetValueOrDefault(id);
    public float MaterialWanted(Town town, string material) => Of(town).Wanted.GetValueOrDefault(material);
    public float GoodMade(Town town, string id) => Of(town).LastMade.GetValueOrDefault(id);
    public float GoodNeed(Town town, GoodDefinition good) => Need(Of(town), good);
    // Goods, hides and wool sold on the market (see Market): taken off a settlement's shelves when
    // they set out (a negative amount), put on the buyer's when they arrive.
    public void AddGood(Town town, string id, float amount)
    {
        TownTrades t = Of(town);
        t.Goods[id] = Math.Max(0f, t.Goods.GetValueOrDefault(id) + amount);
    }
    public void AddMaterial(Town town, string material, float amount)
    {
        TownTrades t = Of(town);
        t.Materials[material] = Math.Max(0f, t.Materials.GetValueOrDefault(material) + amount);
    }
    public int Workers(TradeDefinition trade) => All.Sum(t => t.Count(trade));
    public int Workers(string tradeId) => Catalogue.Trade(tradeId) is TradeDefinition t ? Workers(t) : 0;
    public int Workers(Town town, TradeDefinition trade) => Of(town).Count(trade);
    public int CraftWorkers => All.Sum(t => t.Jobs.Where(kv => kv.Key.IsCraft).Sum(kv => kv.Value.Count(j => j.AssignedCharacter != null)));
    public int ServiceWorkers => All.Sum(t => t.Jobs.Where(kv => kv.Key.IsService).Sum(kv => kv.Value.Count(j => j.AssignedCharacter != null)));
    public int OpenJobs(TradeDefinition trade) => All.Sum(t => t.Jobs.TryGetValue(trade, out var list) ? list.Count : 0);

    // ---- Daily ----

    public void Day()
    {
        daysThisMonth++;
        var all = All;
        Town capital = race.Capital;
        var hunters = new Dictionary<Town, int>();
        // Herders' hides and wool come off the animals they tend (Herds).
        var herded = new Dictionary<Town, (float hides, float wool)>();
        foreach (Job job in race.jobManager.activeJobs)
        {
            if (job.ResourceType == GameResource.BonusFood) hunters[job.Town ?? capital] = hunters.GetValueOrDefault(job.Town ?? capital) + 1;
            else if (job.ResourceType == GameResource.Herd)
            {
                float share = Herds.Share(job.Site, job.SiteSlot);
                if (share <= 0f) continue;
                var (hides, wool) = herded.GetValueOrDefault(job.Town ?? capital);
                herded[job.Town ?? capital] = (hides + share * Herds.HidesPerHerder,
                                               wool + (job.Site.Herd.Species == HerdSpecies.Sheep ? share * Herds.WoolPerHerder : 0f));
            }
        }

        foreach (TownTrades t in all)
        {
            ResourceStruct store = t.Town.Store;
            AddIncome(t, TradeMaterial.Wood, store.WoodProductionRate + store.BonusWoodProductionRate);
            AddIncome(t, TradeMaterial.Ore, store.OreProductionRate + store.BonusOreProductionRate);
            AddIncome(t, TradeMaterial.Luxury, store.LuxuryResourceProductionRate);
            AddIncome(t, TradeMaterial.Precious, store.PreciousProductionRate);
            int hunting = hunters.GetValueOrDefault(t.Town);
            var (hidden, shorn) = herded.GetValueOrDefault(t.Town);
            AddMaterial(t, TradeMaterial.Hides, hunting * HidesPerHunter + hidden);
            Ledger.FromNothing(race, TradeMaterial.Hides, "hunters", hunting * HidesPerHunter);
            Ledger.In(race, TradeMaterial.Hides, Herds.FromHerd, hidden);
            AddMaterial(t, TradeMaterial.Wool, shorn);
            Ledger.In(race, TradeMaterial.Wool, Herds.FromHerd, shorn);

            foreach (var (trade, list) in t.Jobs)
            {
                // Each worker counts by their skill: a Master makes (or serves) 1.3 times a Journeyman's
                // share, from 1.3 times the materials; a Novice 0.8 (see ProfessionManager.Skill).
                float workers = 0f;
                foreach (Job job in list)
                {
                    if (job.AssignedCharacter != null) workers += ProfessionManager.SkillOf(race, job);
                }
                if (workers <= 0) continue;
                // As many as the materials in store allow get to work today.
                float working = workers;
                foreach (var (material, amount) in trade.Inputs) working = Math.Min(working, (float)Math.Floor(Available(t, material) / amount));
                if (working <= 0) continue;
                foreach (var (material, amount) in trade.Inputs) Ledger.Out(race, material, $"used: {trade.Id}", Take(t, material, working * amount));
                if (trade.IsCraft)
                {
                    t.Goods[trade.Makes] = t.Goods.GetValueOrDefault(trade.Makes) + working * trade.PerDay;
                    Ledger.In(race, trade.Makes, $"made: {trade.Id}", working * trade.PerDay);
                    t.MonthMade[trade.Makes] = t.MonthMade.GetValueOrDefault(trade.Makes) + working * trade.PerDay;
                }
                t.WorkedDays[trade] = t.WorkedDays.GetValueOrDefault(trade) + working;
            }
        }
    }

    private static void AddIncome(TownTrades t, string material, float amount) => t.MonthIncome[material] = t.MonthIncome.GetValueOrDefault(material) + amount;

    private static void AddMaterial(TownTrades t, string material, float amount)
    {
        if (amount <= 0) return;
        t.Materials[material] = t.Materials.GetValueOrDefault(material) + amount;
        AddIncome(t, material, amount);
    }

    // What is in the settlement's store to work with today.
    private float Available(TownTrades t, string material)
    {
        ResourceStruct store = t.Town.Store;
        return material switch
        {
            TradeMaterial.Food => Math.Max(0f, store.Food - FoodReserve(t.Town.FoodState.Rations(t.Town.FoodState.People))),
            TradeMaterial.Wood => BuildingMaterial.Stock(store, BuildingMaterial.Wood),
            TradeMaterial.Ore => BuildingMaterial.Stock(store, BuildingMaterial.Ore),
            TradeMaterial.Luxury => store.LuxuryResource,
            TradeMaterial.Precious => store.Precious,
            _ => t.Materials.GetValueOrDefault(material),
        };
    }

    // Takes a trade's materials from the store (whole units of store materials); returns what was taken.
    private static float Take(TownTrades t, string material, float amount)
    {
        ref ResourceStruct store = ref t.Town.Store;
        int whole = (int)Math.Ceiling(amount);
        switch (material)
        {
            case TradeMaterial.Food: store.Food -= whole; return whole;
            case TradeMaterial.Wood: BuildingMaterial.Take(ref store, BuildingMaterial.Wood, whole); return whole;
            case TradeMaterial.Ore: BuildingMaterial.Take(ref store, BuildingMaterial.Ore, whole); return whole;
            case TradeMaterial.Luxury: store.LuxuryResource -= whole; return whole;
            case TradeMaterial.Precious: store.Precious -= whole; return whole;
            default:
                float had = t.Materials.GetValueOrDefault(material);
                t.Materials[material] = Math.Max(0f, had - amount);
                return had - t.Materials[material];
        }
    }

    // Food crafts (brewing) may only use what is stored beyond a year's need.
    private float FoodReserve(float rations) => rations * race.raceProperties.FoodConsumption * (float)race.timeCounter.daysInYear;

    // ---- Monthly ----

    public void Month()
    {
        var all = All;
        CountUsers(all);
        foreach (TradeDefinition trade in Catalogue.Trades)
        {
            int workers = all.Sum(t => t.Count(trade));
            if (workers > PeakWorkers.GetValueOrDefault(trade.Id)) PeakWorkers[trade.Id] = workers;
        }
        foreach (TownTrades t in all) WearGoods(t);
        UpdateCoverageAndModifiers(all);
        SellToContacts(all);
        Plan(all);
        RollIncome(all);
    }

    // Each settlement's people, workers and households.
    private void CountUsers(List<TownTrades> all)
    {
        var census = Settlements.Census(race);
        Town capital = race.Capital;
        foreach (TownTrades t in all)
        {
            t.People = census.GetValueOrDefault(t.Town);
            t.Workers = 0;
            t.Households = 0;
        }
        foreach (Character worker in race.aliveCharacters.Employed) Of(Settlements.HomeOf(worker, race)).Workers++;
        foreach (LivingGroup group in race.livingTogetherManager.LivingGroups)
        {
            if (group.Members.Count > 0) Of(group.CurrentHome?.Town ?? group.Town ?? capital).Households++;
        }
    }

    // ---- Trade with other races ----

    // How much of what other races lack the race's traders can reach: none without merchants;
    // more with coin and caravans.
    public static readonly IReadOnlyList<(string tech, float reach)> TradeReaches = new List<(string, float)>
    {
        ("barter", 0.3f), ("currency", 0.6f), ("trade_routes", 1f),
    };

    // Goods wanted last month that the race's own crafters couldn't make (all settlements).
    public Dictionary<string, float> Unmet { get; } = new Dictionary<string, float>();
    // Running totals of goods sold to and bought from other races.
    public float Exported { get; private set; }
    public float Imported { get; private set; }

    public float TradeReach()
    {
        float reach = 0f;
        foreach (var (techId, value) in TradeReaches)
        {
            if (race.technology?.Knows(techId) == true) reach = value;
        }
        return reach * Coverage.GetValueOrDefault("merchant");
    }

    // In a fixed order (contacts are a set), so a run plays out the same every time.
    private IEnumerable<TradeManager> Partners() =>
        (race.technology?.Contacts ?? Enumerable.Empty<RaceManager>())
            .Where(r => r.trades != null && r.aliveCharacters?.Characters.Count > 0)
            .OrderBy(r => r.InstanceId)
            .Select(r => r.trades);

    // What traders could sell of a good, shared out over the settlements by their people.
    private float ExportDemand(GoodDefinition good, TownTrades t, int racePeople)
    {
        float reach = TradeReach();
        if (reach <= 0f || !good.Traded || racePeople <= 0) return 0f;
        return reach * Partners().Sum(p => p.Unmet.GetValueOrDefault(good.Id)) * t.People / racePeople;
    }

    // Spare goods go from each settlement to the settlements of races in contact that are short of
    // them, the nearest first.
    private void SellToContacts(List<TownTrades> all)
    {
        float reach = TradeReach();
        if (reach <= 0f) return;
        var buyers = Partners().SelectMany(p => p.All.Select(t => (partner: p, town: t))).ToList();
        if (buyers.Count == 0) return;
        foreach (TownTrades seller in all)
        {
            var nearest = buyers.OrderBy(b => race.Grid.Steps(seller.Town.Location.x, seller.Town.Location.y, b.town.Town.Location.x, b.town.Town.Location.y)).ToList();
            foreach (GoodDefinition good in Catalogue.Goods.Where(g => g.Traded))
            {
                float spare = seller.Goods.GetValueOrDefault(good.Id) - Need(seller, good) * (1f + SpareShare);
                foreach (var (partner, buyer) in nearest)
                {
                    if (spare <= 0f) break;
                    float amount = Math.Min(spare, buyer.Unmet.GetValueOrDefault(good.Id) * reach);
                    if (amount <= 0f) continue;
                    spare -= amount;
                    seller.Town.Needs.TradeThisMonth += amount * good.Price;
                    buyer.Town.Needs.TradeThisMonth += amount * good.Price;
                    seller.Goods[good.Id] -= amount;
                    buyer.Goods[good.Id] = buyer.Goods.GetValueOrDefault(good.Id) + amount;
                    buyer.Unmet[good.Id] -= amount;
                    partner.Unmet[good.Id] = Math.Max(0f, partner.Unmet.GetValueOrDefault(good.Id) - amount);
                    Exported += amount;
                    partner.Imported += amount;
                }
            }
        }
    }


    private static void RollIncome(List<TownTrades> all, float scale)
    {
        foreach (TownTrades t in all)
        {
            t.LastIncome.Clear();
            foreach (var (material, amount) in t.MonthIncome) t.LastIncome[material] = amount * scale;
            t.MonthIncome.Clear();
            t.LastMade.Clear();
            foreach (var (good, amount) in t.MonthMade) t.LastMade[good] = amount * scale;
            t.MonthMade.Clear();
            t.WorkedDays.Clear();
        }
    }

    private void RollIncome(List<TownTrades> all)
    {
        // Scale a part month (the race's first) up to a whole one.
        RollIncome(all, daysThisMonth > 0 ? race.timeCounter.daysInMonth / (float)daysThisMonth : 1f);
        daysThisMonth = 0;
    }

    // Goods in use wear out; spares on the shelf keep.
    private void WearGoods(TownTrades t)
    {
        foreach (GoodDefinition good in Catalogue.Goods)
        {
            float stock = t.Goods.GetValueOrDefault(good.Id);
            if (stock <= 0) continue;
            float inUse = Math.Min(stock, Need(t, good));
            float worn = Math.Min(stock, inUse / good.LifeMonths);
            t.Goods[good.Id] = stock - worn;
            Ledger.Out(race, good.Id, "worn out", worn);
        }
    }

    private int UserCount(TownTrades t, string users) => users switch
    {
        "people" => t.People,
        "workers" => t.Workers,
        "households" => t.Households,
        "guards" => Catalogue.Trade("guard") is TradeDefinition guard ? t.Count(guard) : 0,
        _ => 0,
    };

    // Goods a settlement's users want in use, before and after taking out those served by a better good.
    private float BaseNeed(TownTrades t, GoodDefinition good) => UserCount(t, good.UsedBy) * good.PerUser;

    private float Need(TownTrades t, GoodDefinition good)
    {
        float need = BaseNeed(t, good);
        GoodDefinition better = Catalogue.Good(good.ReplacedBy);
        if (better != null) need -= Math.Min(t.Goods.GetValueOrDefault(better.Id), Need(t, better)) / better.PerUser * good.PerUser;
        return Math.Max(0f, need);
    }

    // The ideal number of posts for a service in a settlement (unrounded).
    private static float ServicePosts(TownTrades t, TradeDefinition trade) => (trade.Basis == "towns" ? 1f : t.People) / trade.Ratio;

    // Each settlement's coverage and effects, and the race's: goods weighted by their users,
    // services by their posts, effects by people.
    private void UpdateCoverageAndModifiers(List<TownTrades> all)
    {
        modifiers.Clear();
        Coverage.Clear();
        int people = all.Sum(t => t.People);
        // Users (or posts) of each good and service over the race, the weights of the average.
        var weights = new Dictionary<string, float>();
        void Cover(TownTrades t, string id, float share, float weight, IReadOnlyDictionary<string, float> effects)
        {
            weights[id] = weights.GetValueOrDefault(id) + weight;
            if (share <= 0f) return;
            t.Coverage[id] = share;
            Coverage[id] = Coverage.GetValueOrDefault(id) + share * weight;
            foreach (var (effect, value) in effects) t.Modifiers[effect] = t.Modifiers.GetValueOrDefault(effect) + value * share;
        }
        foreach (TownTrades t in all)
        {
            t.Modifiers.Clear();
            t.Coverage.Clear();
            foreach (GoodDefinition good in Catalogue.Goods)
            {
                float baseNeed = BaseNeed(t, good);
                if (baseNeed <= 0) continue;
                float stock = t.Goods.GetValueOrDefault(good.Id);
                Cover(t, good.Id, stock <= 0 ? 0f : Math.Min(1f, Math.Min(stock, Need(t, good)) / baseNeed), baseNeed, good.Effects);
            }
            foreach (TradeDefinition trade in Catalogue.Trades.Where(tr => tr.IsService))
            {
                float posts = ServicePosts(t, trade);
                if (posts <= 0) continue;
                float worked = t.WorkedDays.GetValueOrDefault(trade) / Math.Max(1, daysThisMonth);
                Cover(t, trade.Id, Math.Min(1f, worked / posts), posts, trade.Effects);
            }
            if (people <= 0) continue;
            foreach (var (effect, value) in t.Modifiers) modifiers[effect] = modifiers.GetValueOrDefault(effect) + value * t.People / people;
        }
        foreach (string id in Coverage.Keys.ToList()) Coverage[id] /= weights[id];
    }

    // Sets each settlement's trades' number of jobs for the coming month.
    public void Plan() => Plan(All);

    private void Plan(List<TownTrades> all)
    {
        Shortfall.Clear();
        Unmet.Clear();
        Targets.Clear();
        int racePeople = all.Sum(t => t.People);
        foreach (TownTrades t in all)
        {
            Plan(t, racePeople);
            foreach (var (material, amount) in t.Shortfall) Shortfall[material] = Shortfall.GetValueOrDefault(material) + amount;
            foreach (var (good, amount) in t.Unmet) Unmet[good] = Unmet.GetValueOrDefault(good) + amount;
            foreach (var (trade, target) in t.Targets) Targets[trade] = Targets.GetValueOrDefault(trade) + target;
        }
        foreach (TradeDefinition trade in Catalogue.Trades)
        {
            int workers = all.Sum(t => t.Count(trade));
            if (workers > PeakWorkers.GetValueOrDefault(trade.Id)) PeakWorkers[trade.Id] = workers;
        }
    }

    private void Plan(TownTrades t, int racePeople)
    {
        TechnologyManager tech = race.technology;
        int days = race.timeCounter.daysInMonth;
        var pool = MaterialPool(t);
        float WorkersFor(TradeDefinition trade)
        {
            float workers = float.MaxValue;
            foreach (var (material, amount) in trade.Inputs)
            {
                workers = Math.Min(workers, pool.GetValueOrDefault(material) / (amount * days));
            }
            return workers;
        }
        // Records the wood, ore and rare stones a trade would need for the workers it wants beyond
        // what the pool holds.
        t.Shortfall.Clear();
        t.Wanted.Clear();
        void Lack(TradeDefinition trade, float desired)
        {
            foreach (var (material, amount) in trade.Inputs)
            {
                t.Wanted[material] = t.Wanted.GetValueOrDefault(material) + desired * amount * days;
                if (material is not (TradeMaterial.Wood or TradeMaterial.Ore or TradeMaterial.Luxury or TradeMaterial.Precious)) continue;
                float need = desired * amount * days;
                float have = pool.GetValueOrDefault(material);
                if (need > have) t.Shortfall[material] = t.Shortfall.GetValueOrDefault(material) + need - have;
            }
        }
        void Use(TradeDefinition trade, float workers)
        {
            foreach (var (material, amount) in trade.Inputs)
            {
                pool[material] = Math.Max(0f, pool.GetValueOrDefault(material) - workers * amount * days);
            }
        }

        var targets = new Dictionary<TradeDefinition, float>();
        // Workers each trade with a building to work in (or to be built) would take, before the surplus is counted.
        var sought = new Dictionary<TradeDefinition, int>();
        // A trade works only in its buildings (see TownPlanner): what it would like is recorded, so
        // more get built, and only as many as there is room for work.
        float Housed(TradeDefinition trade, float workers)
        {
            if (race.works == null) return workers;
            // Rounded as the target is, so nothing is built for a post nobody would fill.
            sought[trade] = (int)Math.Floor(workers + 0.5f);
            return Math.Min(workers, race.works.Room(t.Town, trade.Id));
        }
        // Higher-priority trades get first call on shared materials.
        var open = Catalogue.Trades.Where(tr => tr.Unlocked(tech)).OrderByDescending(tr => tr.Priority).ToList();

        foreach (TradeDefinition trade in open.Where(tr => tr.IsService))
        {
            Lack(trade, ServicePosts(t, trade));
            float workers = Housed(trade, Math.Min(ServicePosts(t, trade), WorkersFor(trade)));
            targets[trade] = workers;
            Use(trade, workers);
        }

        foreach (GoodDefinition good in Catalogue.Goods)
        {
            float need = Need(t, good), stock = t.Goods.GetValueOrDefault(good.Id);
            float local = WantedPerMonth(need, stock, good.LifeMonths);
            // Traders can sell what races they know can't make for themselves, less what is
            // already spare on the shelves.
            float spare = Math.Max(0f, stock - need * (1f + SpareShare));
            float export = Math.Max(0f, ExportDemand(good, t, racePeople) - spare / RefillMonths);
            float wanted = local + export, made = 0f;
            foreach (TradeDefinition maker in Catalogue.MakersOf(good).Where(open.Contains))
            {
                float perWorker = maker.PerDay * days;
                Lack(maker, Math.Max(0f, wanted / perWorker));
                float workers = Housed(maker, Math.Max(0f, Math.Min(wanted / perWorker, WorkersFor(maker))));
                targets[maker] = workers;
                Use(maker, workers);
                wanted -= workers * perWorker;
                made += workers * perWorker;
            }
            t.Unmet[good.Id] = Math.Max(0f, local - made);
        }

        // Crafts and services open only for the workers the surplus can feed, builders first, then the highest priority
        // (see Specialists).
        int room = Specialists.RoomForTrades(t.Town, race);
        var fed = new Dictionary<TradeDefinition, int>();
        foreach (TradeDefinition trade in open)
        {
            int target = (int)Math.Floor(targets.GetValueOrDefault(trade) + 0.5f);
            int allowed = Math.Min(room, sought.TryGetValue(trade, out int posts) ? posts : target);
            race.works?.SetWanted(t.Town, trade.Id, allowed);
            fed[trade] = Math.Min(target, allowed);
            room -= fed[trade];
            // What an unfed maker would have made is wanted still.
            if (trade.IsCraft && fed[trade] < target)
                t.Unmet[trade.Makes] = t.Unmet.GetValueOrDefault(trade.Makes) + (target - fed[trade]) * trade.PerDay * days;
        }

        foreach (TradeDefinition trade in Catalogue.Trades)
        {
            int target = fed.GetValueOrDefault(trade);
            t.Targets[trade.Id] = target;
            // Above what can be fed, jobs go at once; otherwise the trade grows and shrinks by steps.
            SetJobs(t, trade, target, trade.Title(tech), atOnce: target < (int)Math.Floor(targets.GetValueOrDefault(trade) + 0.5f));
        }
    }

    // Material available to a settlement's trades over the next month: last month's income plus a
    // share of the stockpile. Wood and ore keep back what its building sites still owe and two
    // houses' worth.
    private Dictionary<string, float> MaterialPool(TownTrades t)
    {
        ResourceStruct store = t.Town.Store;
        var pool = new Dictionary<string, float>();
        foreach (string material in TradeMaterial.All)
        {
            float income = t.LastIncome.GetValueOrDefault(material);
            float stock = material switch
            {
                TradeMaterial.Food => Math.Max(0f, store.Food - FoodReserve(t.People)),
                TradeMaterial.Wood => Math.Max(0f, BuildingMaterial.Stock(store, BuildingMaterial.Wood) - BuildingReserve(t.Town, BuildingMaterial.Wood)),
                TradeMaterial.Ore => Math.Max(0f, BuildingMaterial.Stock(store, BuildingMaterial.Ore) - BuildingReserve(t.Town, BuildingMaterial.Ore)),
                TradeMaterial.Luxury => store.LuxuryResource,
                TradeMaterial.Precious => store.Precious,
                _ => t.Materials.GetValueOrDefault(material),
            };
            bool shared = material == TradeMaterial.Wood || material == TradeMaterial.Ore || material == TradeMaterial.Luxury || material == TradeMaterial.Precious;
            pool[material] = MonthlySupply(shared ? income * IncomeShare : material == TradeMaterial.Food ? 0f : income, stock);
        }
        return pool;
    }

    // Goods a month's work should bring in: replace what wears out, and refill the shelves (with
    // some spare) over a few months.
    public static float WantedPerMonth(float need, float stock, float lifeMonths) =>
        need / lifeMonths + Math.Max(0f, need * (1f + SpareShare) - stock) / RefillMonths;

    // Material the trades may use in a month: the steady income plus a share of the stockpile.
    public static float MonthlySupply(float income, float stock) => income + stock / StockDrawdownMonths;

    // A trade's next number of jobs: up by half (+2), down by a quarter (at least 1).
    public static int StepTowards(int count, int target) =>
        target > count ? Math.Min(target, count + 2 + (int)(count * GrowthPerMonth))
                       : Math.Max(target, count - Math.Max(1, (int)Math.Ceiling(count * ShrinkPerMonth)));

    private float BuildingReserve(Town town, string material)
    {
        int owed = town.constructionsInProgress.Sum(s => s.CostOf(material) - s.paid.GetValueOrDefault(material));
        BuildingDefinition best = BuildingCatalogue.Standard.Houses.Where(h => BuildingCatalogue.Standard.Unlocked(h, race.technology))
                                                                    .OrderByDescending(h => h.Capacity).FirstOrDefault();
        return owed + 2 * (best?.Cost.GetValueOrDefault(material) ?? 0);
    }

    // Moves the trade's number of jobs in the settlement towards the target: up by half (+2), down
    // by a quarter (at least 1). Vacant jobs go first; then workers are let go.
    private void SetJobs(TownTrades t, TradeDefinition trade, int target, string title, bool atOnce = false)
    {
        if (!t.Jobs.TryGetValue(trade, out var list))
        {
            if (target <= 0) return;
            list = t.Jobs[trade] = new List<Job>();
        }
        int goal = atOnce ? Math.Min(target, StepTowards(list.Count, target)) : StepTowards(list.Count, target);

        foreach (Job job in list) job.JobName = title;
        while (list.Count < goal)
        {
            var job = new Job(title, trade.IsCraft ? GameResource.Craft : GameResource.Service, 0, trade.Priority, null) { Trade = trade, Town = t.Town };
            list.Add(job);
            race.jobManager.AddJob(job);
        }
        while (list.Count > goal)
        {
            Job job = list.LastOrDefault(j => j.AssignedCharacter == null) ?? list[^1];
            list.Remove(job);
            race.jobManager.RemoveJob(race, job);
        }
    }
}
