using System;
using System.Collections.Generic;
using System.Linq;

// A race's trades: crafters who turn materials into goods, and services such as healers and guards.
//
// Monthly, each trade is given as many jobs as it can use (see Plan):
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
// (Modifier), which add to the race's technology modifiers.
public class TradeManager
{
    public const float StockDrawdownMonths = 24f;
    public const float RefillMonths = 6f;
    public const float SpareShare = 0.25f;
    public const float IncomeShare = 0.75f;     // of wood/ore/luxury income; the rest is left for building
    public const float GrowthPerMonth = 0.5f;
    public const float ShrinkPerMonth = 0.25f;
    public const float HidesPerHunter = 1f;     // per worker-day
    public const float WoolPerHerder = 1f;
    public const float HidesPerHerder = 0.2f;

    public TradeCatalogue Catalogue { get; }
    private readonly RaceManager race;

    private readonly Dictionary<string, float> goods = new Dictionary<string, float>();
    // Hides and wool (the other materials live in the race's resource store).
    private readonly Dictionary<string, float> materials = new Dictionary<string, float>();
    // Material income: this month so far, and last month's.
    private readonly Dictionary<string, float> monthIncome = new Dictionary<string, float>();
    private readonly Dictionary<string, float> lastIncome = new Dictionary<string, float>();
    private readonly Dictionary<TradeDefinition, List<Job>> jobs = new Dictionary<TradeDefinition, List<Job>>();
    // Worker-days actually worked this month (materials permitting), per trade.
    private readonly Dictionary<TradeDefinition, float> workedDays = new Dictionary<TradeDefinition, float>();
    private readonly Dictionary<string, float> modifiers = new Dictionary<string, float>();
    private int daysThisMonth;

    // Most workers each trade has had, and the target each trade was last given (for diagnostics).
    public Dictionary<string, int> PeakWorkers { get; } = new Dictionary<string, int>();
    public Dictionary<string, int> Targets { get; } = new Dictionary<string, int>();
    // Share of each good's users who have one, and of each service's posts filled (0-1).
    public Dictionary<string, float> Coverage { get; } = new Dictionary<string, float>();
    // Wood, ore and rare stones the trades wanted at the last plan and couldn't have, per month
    // (see ResourceNeeds).
    public Dictionary<string, float> Shortfall { get; } = new Dictionary<string, float>();

    public TradeManager(RaceManager race, TradeCatalogue catalogue = null)
    {
        this.race = race;
        Catalogue = catalogue ?? TradeCatalogue.Standard;
    }

    public float Modifier(string effect) => modifiers.GetValueOrDefault(effect);
    public float GoodStock(string id) => goods.GetValueOrDefault(id);
    public float MaterialStock(string id) => materials.GetValueOrDefault(id);
    // What came in of a material last month.
    public float Income(string material) => lastIncome.GetValueOrDefault(material);
    public int Workers(TradeDefinition trade) => jobs.TryGetValue(trade, out var list) ? list.Count(j => j.AssignedCharacter != null) : 0;
    public int Workers(string tradeId) => Catalogue.Trade(tradeId) is TradeDefinition t ? Workers(t) : 0;
    public int CraftWorkers => jobs.Where(kv => kv.Key.IsCraft).Sum(kv => kv.Value.Count(j => j.AssignedCharacter != null));
    public int ServiceWorkers => jobs.Where(kv => kv.Key.IsService).Sum(kv => kv.Value.Count(j => j.AssignedCharacter != null));
    public int OpenJobs(TradeDefinition trade) => jobs.TryGetValue(trade, out var list) ? list.Count : 0;

    // ---- Daily ----

    public void Day()
    {
        daysThisMonth++;
        ResourceStruct store = race.resourceManager.resourceStruct;
        AddIncome(TradeMaterial.Wood, store.WoodProductionRate + store.BonusWoodProductionRate);
        AddIncome(TradeMaterial.Ore, store.OreProductionRate + store.BonusOreProductionRate);
        AddIncome(TradeMaterial.Luxury, store.LuxuryResourceProductionRate);

        int hunters = 0, herders = 0;
        foreach (Job job in race.jobManager.activeJobs)
        {
            if (job.ResourceType == GameResource.BonusFood) hunters++;
            else if (job.ResourceType == GameResource.Herd) herders++;
        }
        AddMaterial(TradeMaterial.Hides, hunters * HidesPerHunter + herders * HidesPerHerder);
        AddMaterial(TradeMaterial.Wool, herders * WoolPerHerder);

        foreach (var (trade, list) in jobs)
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
            foreach (var (material, amount) in trade.Inputs) working = Math.Min(working, (float)Math.Floor(Available(material) / amount));
            if (working <= 0) continue;
            foreach (var (material, amount) in trade.Inputs) Take(material, working * amount);
            if (trade.IsCraft) goods[trade.Makes] = goods.GetValueOrDefault(trade.Makes) + working * trade.PerDay;
            workedDays[trade] = workedDays.GetValueOrDefault(trade) + working;
        }
    }

    private void AddIncome(string material, float amount) => monthIncome[material] = monthIncome.GetValueOrDefault(material) + amount;

    private void AddMaterial(string material, float amount)
    {
        if (amount <= 0) return;
        materials[material] = materials.GetValueOrDefault(material) + amount;
        AddIncome(material, amount);
    }

    // What is in store to work with today.
    private float Available(string material)
    {
        ResourceStruct store = race.resourceManager.resourceStruct;
        return material switch
        {
            TradeMaterial.Food => Math.Max(0f, store.Food - FoodReserve()),
            TradeMaterial.Wood => BuildingMaterial.Stock(store, BuildingMaterial.Wood),
            TradeMaterial.Ore => BuildingMaterial.Stock(store, BuildingMaterial.Ore),
            TradeMaterial.Luxury => store.LuxuryResource,
            _ => materials.GetValueOrDefault(material),
        };
    }

    private void Take(string material, float amount)
    {
        ResourceManager resources = race.resourceManager;
        int whole = (int)Math.Ceiling(amount);
        switch (material)
        {
            case TradeMaterial.Food: resources.resourceStruct.Food -= whole; break;
            case TradeMaterial.Wood: BuildingMaterial.Take(ref resources.resourceStruct, BuildingMaterial.Wood, whole); break;
            case TradeMaterial.Ore: BuildingMaterial.Take(ref resources.resourceStruct, BuildingMaterial.Ore, whole); break;
            case TradeMaterial.Luxury: resources.resourceStruct.LuxuryResource -= whole; break;
            default: materials[material] = Math.Max(0f, materials.GetValueOrDefault(material) - amount); break;
        }
    }

    // Food crafts (brewing) may only use what is stored beyond a year's need.
    private float FoodReserve() => race.aliveCharacters.Characters.Count * race.raceProperties.FoodConsumption * (float)race.timeCounter.daysInYear;

    // ---- Monthly ----

    public void Month()
    {
        foreach (var (trade, list) in jobs)
        {
            int workers = list.Count(j => j.AssignedCharacter != null);
            if (workers > PeakWorkers.GetValueOrDefault(trade.Id)) PeakWorkers[trade.Id] = workers;
        }
        WearGoods();
        UpdateCoverageAndModifiers();
        SellToContacts();
        Plan();
        RollIncome();
    }

    // ---- Trade with other races ----

    // How much of what other races lack the race's traders can reach: none without merchants;
    // more with coin and caravans.
    public static readonly IReadOnlyList<(string tech, float reach)> TradeReaches = new List<(string, float)>
    {
        ("barter", 0.3f), ("currency", 0.6f), ("trade_routes", 1f),
    };

    // Goods wanted last month that the race's own crafters couldn't make: what traders can sell it.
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

    private float ExportDemand(GoodDefinition good)
    {
        float reach = TradeReach();
        return reach <= 0f || !good.Traded ? 0f : reach * Partners().Sum(p => p.Unmet.GetValueOrDefault(good.Id));
    }

    // Spare goods go to races in contact that are short of them, the shortest first.
    private void SellToContacts()
    {
        float reach = TradeReach();
        if (reach <= 0f) return;
        foreach (GoodDefinition good in Catalogue.Goods.Where(g => g.Traded))
        {
            float spare = goods.GetValueOrDefault(good.Id) - Need(good) * (1f + SpareShare);
            foreach (TradeManager partner in Partners().OrderByDescending(p => p.Unmet.GetValueOrDefault(good.Id)))
            {
                if (spare <= 0f) break;
                float amount = Math.Min(spare, partner.Unmet.GetValueOrDefault(good.Id) * reach);
                if (amount <= 0f) continue;
                spare -= amount;
                goods[good.Id] -= amount;
                partner.goods[good.Id] = partner.goods.GetValueOrDefault(good.Id) + amount;
                partner.Unmet[good.Id] -= amount;
                Exported += amount;
                partner.Imported += amount;
            }
        }
    }

    private void RollIncome()
    {
        // Scale a part month (the race's first) up to a whole one.
        float scale = daysThisMonth > 0 ? race.timeCounter.daysInMonth / (float)daysThisMonth : 1f;
        lastIncome.Clear();
        foreach (var (material, amount) in monthIncome) lastIncome[material] = amount * scale;
        monthIncome.Clear();
        workedDays.Clear();
        daysThisMonth = 0;
    }

    // Goods in use wear out; spares on the shelf keep.
    private void WearGoods()
    {
        foreach (GoodDefinition good in Catalogue.Goods)
        {
            float stock = goods.GetValueOrDefault(good.Id);
            if (stock <= 0) continue;
            float inUse = Math.Min(stock, Need(good));
            goods[good.Id] = Math.Max(0f, stock - inUse / good.LifeMonths);
        }
    }

    public int UserCount(string users) => users switch
    {
        "people" => race.aliveCharacters.Characters.Count,
        "workers" => race.aliveCharacters.Employed.Count,
        "households" => race.livingTogetherManager.LivingGroups.Count(g => g.Members.Count > 0),
        "guards" => Workers("guard"),
        _ => 0,
    };

    // Goods the users want in use, before and after taking out those served by a better good.
    private float BaseNeed(GoodDefinition good) => UserCount(good.UsedBy) * good.PerUser;

    private float Need(GoodDefinition good)
    {
        float need = BaseNeed(good);
        GoodDefinition better = Catalogue.Good(good.ReplacedBy);
        if (better != null) need -= Math.Min(goods.GetValueOrDefault(better.Id), Need(better)) / better.PerUser * good.PerUser;
        return Math.Max(0f, need);
    }

    // The ideal number of posts for a service (unrounded).
    private float ServicePosts(TradeDefinition trade)
    {
        float basis = trade.Basis == "towns" ? race.buildingManager.AllTowns.Count : race.aliveCharacters.Characters.Count;
        return basis / trade.Ratio;
    }

    private void UpdateCoverageAndModifiers()
    {
        modifiers.Clear();
        Coverage.Clear();
        foreach (GoodDefinition good in Catalogue.Goods)
        {
            float baseNeed = BaseNeed(good);
            float stock = goods.GetValueOrDefault(good.Id);
            if (baseNeed <= 0 || stock <= 0) continue;
            float share = Math.Min(1f, Math.Min(stock, Need(good)) / baseNeed);
            Coverage[good.Id] = share;
            foreach (var (effect, value) in good.Effects) modifiers[effect] = modifiers.GetValueOrDefault(effect) + value * share;
        }
        foreach (TradeDefinition trade in Catalogue.Trades.Where(t => t.IsService))
        {
            float posts = ServicePosts(trade);
            float worked = workedDays.GetValueOrDefault(trade) / Math.Max(1, daysThisMonth);
            if (posts <= 0 || worked <= 0) continue;
            float share = Math.Min(1f, worked / posts);
            Coverage[trade.Id] = share;
            foreach (var (effect, value) in trade.Effects) modifiers[effect] = modifiers.GetValueOrDefault(effect) + value * share;
        }
    }

    // Sets each trade's number of jobs for the coming month.
    public void Plan()
    {
        TechnologyManager tech = race.technology;
        var pool = MaterialPool();
        float WorkersFor(TradeDefinition trade)
        {
            float workers = float.MaxValue;
            foreach (var (material, amount) in trade.Inputs)
            {
                workers = Math.Min(workers, pool.GetValueOrDefault(material) / (amount * race.timeCounter.daysInMonth));
            }
            return workers;
        }
        // Records the wood, ore and rare stones a trade would need for the workers it wants beyond
        // what the pool holds.
        Shortfall.Clear();
        void Lack(TradeDefinition trade, float desired)
        {
            foreach (var (material, amount) in trade.Inputs)
            {
                if (material is not (TradeMaterial.Wood or TradeMaterial.Ore or TradeMaterial.Luxury)) continue;
                float need = desired * amount * race.timeCounter.daysInMonth;
                float have = pool.GetValueOrDefault(material);
                if (need > have) Shortfall[material] = Shortfall.GetValueOrDefault(material) + need - have;
            }
        }
        void Use(TradeDefinition trade, float workers)
        {
            foreach (var (material, amount) in trade.Inputs)
            {
                pool[material] = Math.Max(0f, pool.GetValueOrDefault(material) - workers * amount * race.timeCounter.daysInMonth);
            }
        }

        var targets = new Dictionary<TradeDefinition, float>();
        // A trade works only in its buildings (see TownPlanner): what it would like is recorded, so
        // more get built, and only as many as there is room for work.
        float Housed(TradeDefinition trade, float workers)
        {
            if (race.works == null) return workers;
            // Rounded as the target is, so nothing is built for a post nobody would fill.
            race.works.Wanted[trade.Id] = (int)Math.Floor(workers + 0.5f);
            return Math.Min(workers, race.works.Room(trade.Id));
        }
        // Higher-priority trades get first call on shared materials.
        var open = Catalogue.Trades.Where(t => t.Unlocked(tech)).OrderByDescending(t => t.Priority).ToList();

        foreach (TradeDefinition trade in open.Where(t => t.IsService))
        {
            Lack(trade, ServicePosts(trade));
            float workers = Housed(trade, Math.Min(ServicePosts(trade), WorkersFor(trade)));
            targets[trade] = workers;
            Use(trade, workers);
        }

        foreach (GoodDefinition good in Catalogue.Goods)
        {
            float need = Need(good), stock = goods.GetValueOrDefault(good.Id);
            float local = WantedPerMonth(need, stock, good.LifeMonths);
            // Traders can sell what races they know can't make for themselves, less what is
            // already spare on the shelves.
            float spare = Math.Max(0f, stock - need * (1f + SpareShare));
            float export = Math.Max(0f, ExportDemand(good) - spare / RefillMonths);
            float wanted = local + export, made = 0f;
            foreach (TradeDefinition maker in Catalogue.MakersOf(good).Where(open.Contains))
            {
                float perWorker = maker.PerDay * race.timeCounter.daysInMonth;
                Lack(maker, Math.Max(0f, wanted / perWorker));
                float workers = Housed(maker, Math.Max(0f, Math.Min(wanted / perWorker, WorkersFor(maker))));
                targets[maker] = workers;
                Use(maker, workers);
                wanted -= workers * perWorker;
                made += workers * perWorker;
            }
            Unmet[good.Id] = Math.Max(0f, local - made);
        }

        foreach (TradeDefinition trade in Catalogue.Trades)
        {
            int target = (int)Math.Floor(targets.GetValueOrDefault(trade) + 0.5f);
            Targets[trade.Id] = target;
            SetJobs(trade, target, trade.Title(tech));
            int workers = Workers(trade);
            if (workers > PeakWorkers.GetValueOrDefault(trade.Id)) PeakWorkers[trade.Id] = workers;
        }
    }

    // Material available to the trades over the next month: last month's income plus a share of
    // the stockpile. Wood and ore keep back what building sites still owe and two houses' worth.
    private Dictionary<string, float> MaterialPool()
    {
        ResourceStruct store = race.resourceManager.resourceStruct;
        var pool = new Dictionary<string, float>();
        foreach (string material in TradeMaterial.All)
        {
            float income = lastIncome.GetValueOrDefault(material);
            float stock = material switch
            {
                TradeMaterial.Food => Math.Max(0f, store.Food - FoodReserve()),
                TradeMaterial.Wood => Math.Max(0f, BuildingMaterial.Stock(store, BuildingMaterial.Wood) - BuildingReserve(BuildingMaterial.Wood)),
                TradeMaterial.Ore => Math.Max(0f, BuildingMaterial.Stock(store, BuildingMaterial.Ore) - BuildingReserve(BuildingMaterial.Ore)),
                TradeMaterial.Luxury => store.LuxuryResource,
                _ => materials.GetValueOrDefault(material),
            };
            bool shared = material == TradeMaterial.Wood || material == TradeMaterial.Ore || material == TradeMaterial.Luxury;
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

    private float BuildingReserve(string material)
    {
        var sites = HousingPlanner.Sites(race);
        int owed = sites.Sum(s => s.building.Definition.Cost.GetValueOrDefault(material) - s.paid.GetValueOrDefault(material));
        BuildingDefinition best = BuildingCatalogue.Standard.Houses.Where(h => BuildingCatalogue.Standard.Unlocked(h, race.technology))
                                                                    .OrderByDescending(h => h.Capacity).FirstOrDefault();
        return owed + 2 * (best?.Cost.GetValueOrDefault(material) ?? 0);
    }

    // Moves the trade's number of jobs towards the target: up by half (+2), down by a quarter
    // (at least 1). Vacant jobs go first; then workers are let go.
    private void SetJobs(TradeDefinition trade, int target, string title)
    {
        if (!jobs.TryGetValue(trade, out var list))
        {
            if (target <= 0) return;
            list = jobs[trade] = new List<Job>();
        }
        int goal = StepTowards(list.Count, target);

        foreach (Job job in list) job.JobName = title;
        while (list.Count < goal)
        {
            var job = new Job(title, trade.IsCraft ? GameResource.Craft : GameResource.Service, 0, trade.Priority, null) { Trade = trade };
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
