using RaceProgression.Compat;
using System;
using System.Collections.Generic;
using System.Linq;
using static BuildingManager;

// A race's food and materials. Each settlement keeps its own store (Town.Store) and is fed from
// it (Town.FoodState): its workers bring in what its land gives, its people eat from it, and it
// goes hungry on its own (see docs/SETTLEMENT_STORES.md). The season and the year's ordinary
// weather are the race's; droughts and blights fall on regions (see Shocks). The race-wide figures here (Totals, UnfedFraction,
// FoodOutlook...) add up or average its settlements, for the screens and the monitors.
public class ResourceManager
{
    private RaceManager race;
    // Until the race has its first settlement (and in tests without a race), the manager's own store.
    private ResourceStruct ownStore;

    // A race's first band arrives with a season's food, gathered from the land round where it
    // settles (owner: nothing from nothing; it used to be 20,000 from nowhere, five years' food).
    public const int StartingBand = 10, StartingFoodDays = 90;

    // Hands the starting store to the race's first settlement.
    public void Attach(RaceManager race)
    {
        this.race = race;
        if (race.gameManager?.Ledger != null)
        {
            ownStore.Food = StartingBand * StartingFoodDays * Math.Max(1, race.raceProperties.FoodConsumption);
            Ledger.In(race, TradeMaterial.Food, "gathered by the first band", ownStore.Food);
        }
        race.buildingManager.StartingTown.Store = ownStore;
    }

    private IEnumerable<Town> Towns => race?.buildingManager?.AllTowns ?? Enumerable.Empty<Town>();

    // Everything the race's settlements hold and bring in a day, added up (priorities: the capital's).
    public ResourceStruct Totals
    {
        get
        {
            if (race == null) return ownStore;
            ResourceStruct total = race.Capital.Store;
            foreach (Town town in race.buildingManager.AllTowns) if (town != race.Capital) total = total.Plus(town.Store);
            return total;
        }
    }

    // Village food cycle: seasons, a yearly harvest roll, spoilage and hunger.
    public enum Season { Spring, Summer, Autumn, Winter }
    public Season CurrentSeason { get; private set; } = Season.Spring;
    // This year's ordinary weather, 0.8-1.2.
    public float HarvestFactor { get; private set; } = 1f;
    // Whether a drought left any settlement a poor harvest today.
    public bool IsPoorHarvest { get; private set; }
    // Share of today's food need that couldn't be met, over all the race's people.
    public float UnfedFraction { get; private set; }
    // Food production from the fields worked today, before season and harvest scaling.
    public int BaseFoodProductionRate { get; private set; }

    // Food outlook: what the last twelve months brought in against a year's need (1 = just
    // enough), plus a little for food in store (half a year's store adds 0.25, no more: a store
    // buys time, it doesn't feed a bigger village for good). People have fewer children as the
    // outlook tightens, so a village levels off with enough spare to carry it through winter
    // instead of growing until a famine. Worked out per settlement; this is the race's average.
    public float FoodOutlook { get; private set; } = 2f;
    public const float OutlookStoreWeight = 0.5f;
    public const float OutlookStoreCap = 0.25f; // in years of need: a full store adds 0.125

    // Births per outlook: almost none at 10 % spare, about normal at 35 %, up to 1.8x with plenty.
    // So a race grows until it eats nearly all it grows, and a bad year bites.
    public static float BirthModifierFor(float outlook) => Math.Clamp((outlook - 1.1f) * 4f, 0.02f, 1.8f);

    // Rolls a settlement's twelve-month window and updates its outlook.
    private static void CloseFoodMonth(Town town)
    {
        TownFood food = town.FoodState;
        if (food.MonthNeeded <= 0) return;
        food.Months.Enqueue((food.MonthProduced, food.MonthNeeded));
        if (food.Months.Count > 12) food.Months.Dequeue();
        food.MonthProduced = food.MonthNeeded = 0;

        float scale = 12f / food.Months.Count; // a young settlement has fewer than 12 months of history
        float yearProduced = food.Months.Sum(m => m.produced) * scale;
        float yearNeeded = food.Months.Sum(m => m.needed) * scale;
        yearNeeded = Math.Max(1f, yearNeeded);
        food.FoodOutlook = yearProduced / yearNeeded + OutlookStoreWeight * Math.Min(town.Store.Food / yearNeeded, OutlookStoreCap);
    }

    public const float MonthlySpoilage = 0.02f;
    // Storing food better slows rot but never stops it: at most a 75% cut (0.5 % a month).
    public const float MinSpoilageMultiplier = 0.25f;

    // Food can only be kept as long as there is somewhere to keep it: a winter's worth to begin
    // with, more with pots, drying racks and granaries (the "storage" effect, in years). Food beyond
    // that rots quickly, so a race lives on what it grows, not on a mountain of stored grain.
    public const float BaseStorageYears = 0.25f;
    public const float OverflowSpoilage = 0.5f; // share of the food beyond storage lost each month
    public const int MinStorage = 5000;         // a newly founded village keeps its founding store
    // What the race's settlements can store between them.
    public float StorageCapacity { get; private set; } = MinStorage;

    public static float StorageCapacityFor(int people, int foodPerPersonDay, float storageYears, int daysInYear) =>
        Math.Max(MinStorage, people * foodPerPersonDay * Math.Max(0f, storageYears) * daysInYear);

    public void Initialise()
    {
        ownStore = new ResourceStruct(20000, 0, 0, 0, 0, 0, 0);
    }

    public static float SeasonFoodMultiplier(Season season) => season switch
    {
        Season.Spring => 1.0f,
        Season.Summer => 1.3f,
        Season.Autumn => 1.6f, // harvest
        _ => 0.2f,             // winter
    };

    // Month of the year 0-11: spring is months 0-2, summer 3-5, autumn 6-8, winter 9-11.
    public void UpdateSeason(TimeCounter timeCounter)
    {
        int monthOfYear = (timeCounter.totalDays % timeCounter.daysInYear) / timeCounter.daysInMonth;
        CurrentSeason = (Season)(monthOfYear / 3);
    }

    // Called once a year: the ordinary good and bad of the weather.
    public void RollHarvest() => HarvestFactor = Rng.Range(0.8f, 1.2f);

    // Called once a month for each store: stored food slowly rots, so villages can't live off one
    // big stockpile, and food beyond what the settlement can store rots fast.
    public static void ApplySpoilage(ref ResourceStruct store, float spoilageMultiplier = 1f, float storageCapacity = float.MaxValue)
    {
        float food = store.Food;
        float overflow = Math.Max(0f, food - storageCapacity);
        float rate = MonthlySpoilage * Math.Max(MinSpoilageMultiplier, spoilageMultiplier);
        store.Food -= (int)((food - overflow) * rate + overflow * OverflowSpoilage);
    }

    // ---- Daily ----

    // What each settlement's workers bring in today, by kind of work (a row per settlement).
    private readonly Dictionary<Town, float[]> todaysWork = new Dictionary<Town, float[]>();
    private static readonly int ResourceKinds = Enum.GetValues(typeof(GameResource)).Length;

    // Each settlement's workers fill its store, and its people eat from it.
    public void Day(RaceManager raceManager)
    {
        TechnologyManager tech = raceManager.technology;
        Town capital = raceManager.Capital;
        var towns = raceManager.buildingManager.AllTowns;
        // Each settlement feeds the people there today (people away eat what they carry, or where they are).
        var census = Settlements.Census(raceManager);
        if (raceManager.travel != null) census = raceManager.travel.Eaters(census);
        // The children at home in each, who eat a smaller ration.
        var children = new Dictionary<Town, int>();
        foreach (Character child in raceManager.aliveCharacters.Children)
        {
            if (raceManager.aliveCharacters.OnExpedition.Contains(child)) continue;
            Town home = Settlements.HomeOf(child, raceManager);
            children[home] = children.GetValueOrDefault(home) + 1;
        }
        todaysWork.Clear();
        foreach (Town town in towns) todaysWork[town] = new float[ResourceKinds];

        LandStocks land = raceManager.gameManager?.Land;
        WorldLedger ledger = raceManager.gameManager?.Ledger;
        // The bonuses are the same for every job of a kind, so look them up once a day.
        var bonuses = new float?[ResourceKinds];
        // Each settlement's field food that blight took today (see Shocks).
        var blighted = new Dictionary<Town, float>();
        // Settlements with all the ore they have a use for: their miners look for seams and learn, but haul none home (decision 281).
        var oreFull = new Dictionary<Town, bool>();
        bool OreFull(Town at)
        {
            if (!oreFull.TryGetValue(at, out bool full))
                oreFull[at] = full = BuildingMaterial.Stock(at.Store, BuildingMaterial.Ore) >= LandPlanner.OreKept(raceManager, at);
            return full;
        }
        foreach (Job job in raceManager.jobManager.activeJobs)
        {
            int kind = (int)job.ResourceType;
            int gathered = job.ResourcesGathered;
            if (gathered == 0) continue;
            if (job.ResourceType is GameResource.MainOre or GameResource.BonusOre && OreFull(job.Town != null && todaysWork.ContainsKey(job.Town) ? job.Town : capital)) continue;
            // A field or orchard gives a fraction (Job.FieldYield), which the town's day adds up before it is rounded.
            float field = job.FieldYield;
            if (tech != null)
            {
                bonuses[kind] ??= YieldBonus(job.ResourceType, tech);
                float skill = ProfessionManager.SkillOf(tech.Race, job);
                gathered = Yield(gathered, bonuses[kind].Value, skill);
                field *= Math.Max(0f, 1f + bonuses[kind].Value) * skill;
            }
            // A field gives by its soil, and a newly broken one half its crop the first year.
            float ripe = Sites.Ripeness(job, raceManager);
            if (ripe > 0f) Tilth.Cropped(raceManager, job);
            if (ripe < 1f) gathered = (int)Math.Round(gathered * ripe);
            field *= Math.Min(1f, ripe);
            // What is gathered comes off the tile (Land); for what the land limits, only what it gave.
            // The books (Ledger): wood moves tile to store; game and fish become food; ore, rare
            // stone and anything gathered off the map still come partly from nothing.
            if (job.Stock != null)
            {
                float taken = Land.Take(land, job.Stock, job.ResourceType, gathered, ledger);
                if (Land.Limits(job.ResourceType, job.Stock))
                {
                    gathered = (int)taken;
                    // Wood only moves from the tile to the store; game is used up to make food.
                    if (job.ResourceType == GameResource.BonusFood) ledger?.Out(Ledger.Game, "hunted", taken);
                }
                else if (ledger != null)
                {
                    string material = Ledger.MaterialOf(job.ResourceType);
                    if (material == Ledger.Game) ledger.Out(Ledger.Game, "hunted", taken);
                    else if (material == Ledger.Fish) ledger.Out(Ledger.Fish, "fished", taken);
                }
            }
            else if (ledger != null && Ledger.MaterialOf(job.ResourceType) is string m && m != TradeMaterial.Food && m != Ledger.Game && m != Ledger.Fish)
                Ledger.FromNothing(raceManager, m, "gathered off the map", gathered);
            Town town = job.Town != null && todaysWork.ContainsKey(job.Town) ? job.Town : capital;
            float brought = job.FieldYield > 0f ? field : gathered;
            float healthy = Shocks.BlightFactor(raceManager, job);
            if (healthy < 1f)
            {
                float left = job.FieldYield > 0f ? brought * healthy : (float)Math.Round(brought * healthy);
                blighted[town] = blighted.GetValueOrDefault(town) + brought - left;
                brought = left;
            }
            todaysWork[town][kind] += brought;
        }

        float season = SeasonFoodMultiplier(CurrentSeason);
        if (CurrentSeason == Season.Winter && tech != null) season += tech.Modifier(TechEffect.WinterFood);
        // The weather and drought are about the fields; herds lose half as much as the grass dries;
        // fish and game don't care.
        float usualHerd = 0.5f + 0.5f * HarvestFactor;
        IsPoorHarvest = false;
        int foodPerPerson = raceManager.raceProperties.FoodConsumption;
        long people = 0, unfed = 0;
        int baseFood = 0;
        foreach (Town town in towns)
        {
            // Whole food and materials from here on.
            int[] work = Array.ConvertAll(todaysWork[town], amount => (int)Math.Round(amount));
            TownFood food = town.FoodState;
            food.People = census.GetValueOrDefault(town);
            food.Ration = food.People <= 0 ? 1f
                : 1f - (1f - TownFood.ChildRation) * Math.Min(1f, children.GetValueOrDefault(town) / (float)food.People);
            food.CropFood = work[(int)GameResource.MainFood];
            food.HerdFood = work[(int)GameResource.Herd];
            food.FishFood = work[(int)GameResource.Fish];
            // Hunted game feeds people the same as gathered food.
            int fishAndGame = work[(int)GameResource.Fish] + work[(int)GameResource.BonusFood];
            food.BaseFoodProductionRate = food.CropFood + food.HerdFood + fishAndGame;
            baseFood += food.BaseFoodProductionRate;

            ref ResourceStruct store = ref town.Store;
            float drought = Shocks.DroughtFactor(raceManager, town);
            if (drought < Shocks.PoorHarvestBelow) IsPoorHarvest = true;
            float harvest = HarvestFactor * drought;
            float herdFactor = 0.5f + 0.5f * harvest;
            // Overcrowded settlements walk further to their fields and bring in less (see Settlements).
            int grown = (int)Math.Round((food.CropFood * harvest + food.HerdFood * herdFactor + fishAndGame) * season * food.CrowdingFoodFactor);
            // The books: field food grows on the land, herds give theirs (see Herds), and the rest is
            // made from the game and fish taken above.
            if (ledger != null && grown != 0)
            {
                int crop = (int)Math.Round(food.CropFood * harvest * season * food.CrowdingFoodFactor);
                int herd = (int)Math.Round(food.HerdFood * herdFactor * season * food.CrowdingFoodFactor);
                ledger.In(TradeMaterial.Food, "grown: fields", crop);
                ledger.In(TradeMaterial.Food, Herds.FromHerd, herd);
                ledger.In(TradeMaterial.Food, "made from game and fish", grown - crop - herd);
            }
            // What drought and blight took is booked as grown and lost, so the books show it.
            if (ledger != null)
            {
                float scale = season * food.CrowdingFoodFactor;
                int parched = (int)Math.Round((food.CropFood * (HarvestFactor - harvest) + food.HerdFood * (usualHerd - herdFactor)) * scale);
                int rotted = (int)Math.Round(blighted.GetValueOrDefault(town) * harvest * scale);
                ledger.In(TradeMaterial.Food, "grown: fields", parched + rotted);
                ledger.Out(TradeMaterial.Food, "lost to drought", parched);
                ledger.Out(TradeMaterial.Food, "lost to blight", rotted);
            }
            store = store.SetAllResourceProductionRates(grown, work[(int)GameResource.MainWood], work[(int)GameResource.MainOre], 0,
                work[(int)GameResource.BonusWood], work[(int)GameResource.BonusOre], work[(int)GameResource.LuxuryResource]);
            store.PreciousProductionRate = work[(int)GameResource.Precious];
            store.AddResource();

            // Rationing (ConsumptionModifier below 1) stretches the store, but people on short
            // rations are still going hungry: the shortfall is measured against a full day's food.
            // Building sites pay for their wood (and ore) as they progress (BuildingManager.PayForWork).
            int fullNeed = (int)Math.Round(food.Rations(food.People) * foodPerPerson);
            store.FoodConsumptionRate = (int)(fullNeed * food.ConsumptionModifier);
            store.WoodConsumptionRate = 0;
            food.MonthProduced += grown;
            food.MonthNeeded += fullNeed;
            int eaten = Math.Min(store.Food, store.FoodConsumptionRate);
            food.UnfedFraction = fullNeed > 0 ? Math.Max(0f, 1f - eaten / (float)fullNeed) : 0f;
            ResourceStruct before = store;
            store.ConsumeResource();
            if (ledger != null)
            {
                int ate = Math.Max(0, Math.Min(before.Food, before.FoodConsumptionRate));
                ledger.Out(TradeMaterial.Food, Ledger.Eaten, ate);
                // A store that had gone below nothing is set back to nothing: booked, so it shows.
                Ledger.FromNothing(raceManager, TradeMaterial.Food, "store below zero", store.Food + store.BonusFood - before.Food - before.BonusFood + ate);
                Ledger.FromNothing(raceManager, TradeMaterial.Wood, "store below zero", store.Wood + store.BonusWood - before.Wood - before.BonusWood);
                Ledger.FromNothing(raceManager, TradeMaterial.Ore, "store below zero", store.Ore + store.BonusOre - before.Ore - before.BonusOre);
                Ledger.FromNothing(raceManager, TradeMaterial.Luxury, "store below zero", store.LuxuryResource - before.LuxuryResource);
                Ledger.FromNothing(raceManager, TradeMaterial.Precious, "store below zero", store.Precious - before.Precious);
            }

            people += food.People;
            unfed += (long)Math.Round(food.UnfedFraction * food.People * 1000f);
        }
        BaseFoodProductionRate = baseFood;
        UnfedFraction = people > 0 ? unfed / 1000f / people : 0f;
    }

    // Output of one job after technology bonuses and its worker's skill.
    // A whole number for everything but fields and orchards, which keep the fraction (see Job.FieldYield).
    public static float JobYield(Job job, TechnologyManager tech)
    {
        // Thinned or poor game gives a hunter less, big game more; a new field less than an old one.
        float catches = Land.Catch(job) * Sites.Ripeness(job, tech?.Race);
        if (job.FieldYield > 0f)
            return job.FieldYield * catches
                   * (tech == null ? 1f : Math.Max(0f, 1f + YieldBonus(job.ResourceType, tech)) * ProfessionManager.SkillOf(tech.Race, job));
        int gathered = tech == null ? job.ResourcesGathered
            : Yield(job.ResourcesGathered, YieldBonus(job.ResourceType, tech), ProfessionManager.SkillOf(tech.Race, job));
        return catches == 1f ? gathered : (int)Math.Round(gathered * catches);
    }

    // A skilled worker brings in more (see ProfessionManager.Skill: 0.8 for a Novice to 1.3 for a Master).
    private static int Yield(int gathered, float bonus, float skill) => (int)Math.Round(gathered * Math.Max(0f, 1f + bonus) * skill);

    // The technology (and goods) bonus on one kind of job's output.
    public static float YieldBonus(GameResource resource, TechnologyManager tech)
    {
        float bonus = resource switch
        {
            GameResource.MainFood => tech.Modifier(TechEffect.FoodYield),
            GameResource.BonusFood or GameResource.Herd => tech.Modifier(TechEffect.HuntYield),
            GameResource.Fish => tech.Modifier(TechEffect.FishYield),
            GameResource.MainWood or GameResource.BonusWood => tech.Modifier(TechEffect.WoodYield),
            GameResource.MainOre or GameResource.BonusOre => tech.Modifier(TechEffect.OreYield),
            _ => 0f,
        };
        bool gathering = resource != GameResource.Builder && resource != GameResource.Explorer
                         && resource != GameResource.Craft && resource != GameResource.Service;
        if (gathering) bonus += tech.Modifier(TechEffect.AllYield);
        // Fields take their technologies in full: technologies.json gives the steps a farmer feeds (JobManager.FirstFieldFeeds).
        return JobManager.IsFood(resource) && resource != GameResource.MainFood ? FoodBonus(bonus) : bonus;
    }

    // Herds, game and fish give diminishing returns: every technology raises the catch, but less and less.
    // +25 % counts as +20 %, +100 % as +50 %, and +240 % as about +70 %.
    public static float FoodBonus(float bonus) => bonus > 0f ? bonus / (1f + bonus) : bonus;

    // ---- Monthly ----

    // Each settlement's food rots, and how well fed it is sets its people's births, rations and
    // deaths and how keen they are to farm.
    public void Month(RaceManager raceManager)
    {
        UpdateSeason(raceManager.timeCounter);
        TechnologyManager tech = raceManager.technology;
        float storageYears = BaseStorageYears + tech.Modifier(TechEffect.Storage);
        Dictionary<Town, int> racks = Racks(raceManager);
        float spoilage = tech.Multiplier(TechEffect.Spoilage);
        var census = Settlements.Census(raceManager);
        float capacity = 0f, outlook = 0f, births = 0f, deaths = 0f, rations = 0f;
        int people = 0;
        foreach (Town town in raceManager.buildingManager.AllTowns)
        {
            TownFood food = town.FoodState;
            int here = census.GetValueOrDefault(town);
            float kept = storageYears + RackStorage * Math.Min(MostRacks, racks.GetValueOrDefault(town));
            food.StorageCapacity = StorageCapacityFor((int)Math.Ceiling(food.Rations(here)), raceManager.raceProperties.FoodConsumption, kept, raceManager.timeCounter.daysInYear);
            int unspoiled = town.Store.Food;
            ApplySpoilage(ref town.Store, spoilage, food.StorageCapacity);
            Ledger.Out(raceManager, TradeMaterial.Food, Ledger.Rotted, unspoiled - town.Store.Food);
            DetermineFoodState(raceManager, town, here);

            capacity += food.StorageCapacity;
            people += here;
            outlook += food.FoodOutlook * here;
            births += food.BirthModifier * here;
            deaths += food.DeathModifier * here;
            rations += food.ConsumptionModifier * here;
        }
        StorageCapacity = capacity;
        if (people <= 0) return;
        FoodOutlook = outlook / people;
        raceManager.birthModifier = births / people;
        raceManager.deathModifier = deaths / people;
        raceManager.foodConsumptionModifier = rations / people;
    }

    // What each set of drying racks adds to what its settlement can store, in years of food, and how many count.
    public const float RackStorage = 0.02f;
    public const int MostRacks = 5;

    // Each settlement's drying racks in use, on the land it works.
    private static Dictionary<Town, int> Racks(RaceManager race)
    {
        var racks = new Dictionary<Town, int>();
        LandStocks land = race.gameManager?.Land;
        if (land == null) return racks;
        foreach (var (x, y) in race.jobManager.WorkedTiles)
        {
            if (land.At(x, y) is not TileStock stock || !stock.Racks.Standing || race.jobManager.TownOfTile(x, y) is not Town town) continue;
            for (int slot = 0; slot < stock.Racks.Capacity; slot++)
                if (Sites.StateOf(stock, stock.Racks, slot) == SlotState.Standing) racks[town] = racks.GetValueOrDefault(town) + 1;
        }
        return racks;
    }

    private static void DetermineFoodState(RaceManager raceManager, Town town, int people)
    {
        const float half = 0.5f;
        const float low = 0.75f;
        const float standard = 1.0f;
        const float veryHigh = 1.5f;
        TownFood food = town.FoodState;
        ref ResourceStruct store = ref town.Store;

        // Births follow the year's food outlook rather than this month's store.
        CloseFoodMonth(town);
        food.BirthModifier = BirthModifierFor(food.FoodOutlook);

        // Hunting is food: game follows the food priority (it used to fall with the other
        // gathering, so a starving band left its hunting for poor fields).
        // Food state is judged per person: how many days the stock would feed everyone at the
        // normal rate. (Fixed thresholds meant a big settlement counted as well fed on the same
        // stock that fed a small one.)
        float dailyNeed = Math.Max(1f, food.Rations(people) * raceManager.raceProperties.FoodConsumption);
        float daysOfFood = store.Food / dailyNeed;

        if (daysOfFood < 30)
        {
            food.DeathModifier = veryHigh;
            food.ConsumptionModifier = half;
            store = store.SetAllResourcePriorities(2, 0.5f, 0.5f, 2, 0.5f, 0.5f, 0.5f);
            store.PreciousPriority = 0.75f;
        }
        else if (daysOfFood < 180)
        {
            food.DeathModifier = standard;
            food.ConsumptionModifier = standard;
            store = store.SetAllResourcePriorities(1, 1, 1, 1, 1, 1, 1);
            store.PreciousPriority = 1.75f;
        }
        else if (daysOfFood < 720)
        {
            food.DeathModifier = low;
            food.ConsumptionModifier = standard; // well-fed villages save the surplus for winter
            store = store.SetAllResourcePriorities(0.75f, 1, 1, 0.75f, 1, 1, 1);
            store.PreciousPriority = 2;
        }
        else
        {
            food.DeathModifier = half;
            food.ConsumptionModifier = 1.1f;
            store = store.SetAllResourcePriorities(0.5f, 1.25f, 1.25f, 0.5f, 1.25f, 1.25f, 1.25f);
            store.PreciousPriority = 2.25f;
        }
    }
}
