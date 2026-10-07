using RaceProgression.Compat;
using System;
using System.Collections.Generic;
using System.Linq;
using static BuildingManager;

public class ResourceManager
{
    public ResourceStruct resourceStruct;

    // Village food cycle: seasons, a yearly harvest roll, spoilage and hunger.
    public enum Season { Spring, Summer, Autumn, Winter }
    public Season CurrentSeason { get; private set; } = Season.Spring;
    // This year's harvest quality: usually 0.8-1.2, sometimes a poor year at 0.5.
    public float HarvestFactor { get; private set; } = 1f;
    public bool IsPoorHarvest => HarvestFactor < 0.75f;
    // Share of today's food need that couldn't be met (0 = everyone fed, 1 = nobody fed).
    public float UnfedFraction { get; private set; }
    // Food production from the fields worked today, before season and harvest scaling.
    public int BaseFoodProductionRate { get; private set; }

    // Food outlook: what the last twelve months brought in against a year's need (1 = just
    // enough), plus a little for food in store (half a year's store adds 0.25, no more: a store
    // buys time, it doesn't feed a bigger village for good). People have fewer children as the
    // outlook tightens, so a village levels off with enough spare to carry it through winter
    // instead of growing until a famine.
    public float FoodOutlook { get; private set; } = 2f;
    public const float OutlookStoreWeight = 0.5f;
    public const float OutlookStoreCap = 0.5f; // in years of need
    private readonly Queue<(long produced, long needed)> foodMonths = new Queue<(long, long)>();
    private long monthProduced, monthNeeded;

    // Births per outlook: almost none at 20 % spare, about normal at 45 %, up to 1.8x with plenty.
    public static float BirthModifierFor(float outlook) => Math.Clamp((outlook - 1.2f) * 4f, 0.02f, 1.8f);

    public void RecordFoodDay(int produced, int needed)
    {
        monthProduced += produced;
        monthNeeded += needed;
    }

    // Called monthly: rolls the twelve-month window and updates FoodOutlook.
    public void CloseFoodMonth()
    {
        if (monthNeeded <= 0) return;
        foodMonths.Enqueue((monthProduced, monthNeeded));
        if (foodMonths.Count > 12) foodMonths.Dequeue();
        monthProduced = monthNeeded = 0;

        float scale = 12f / foodMonths.Count; // a young race has fewer than 12 months of history
        float yearProduced = foodMonths.Sum(m => m.produced) * scale;
        float yearNeeded = foodMonths.Sum(m => m.needed) * scale;
        yearNeeded = Math.Max(1f, yearNeeded);
        FoodOutlook = yearProduced / yearNeeded + OutlookStoreWeight * Math.Min(resourceStruct.Food / yearNeeded, OutlookStoreCap);
    }

    public const float PoorHarvestChance = 0.1f;
    public const float PoorHarvestFactor = 0.5f;
    public const float MonthlySpoilage = 0.02f;

    public void Initialise()
    {
        resourceStruct = new ResourceStruct(20000, 0, 0, 0, 0, 0, 0);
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

    // Called once a year: good and bad years give each village its own history.
    // poorHarvestMultiplier scales the poor-harvest chance (technologies such as Irrigation lower it).
    public void RollHarvest(float poorHarvestMultiplier = 1f)
    {
        HarvestFactor = Rng.Range(0f, 1f) < PoorHarvestChance * poorHarvestMultiplier ? PoorHarvestFactor : Rng.Range(0.8f, 1.2f);
    }

    // Called once a month: stored food slowly rots, so villages can't live off one big stockpile.
    public void ApplySpoilage(float spoilageMultiplier = 1f)
    {
        resourceStruct.Food -= (int)(resourceStruct.Food * MonthlySpoilage * spoilageMultiplier);
    }

    public void CalculateProductionAndConsumption(JobManager jobManager, RaceManager raceManager, Town town)
    {
        TechnologyManager tech = raceManager.technology;
        CalculateResourceProductionRate(jobManager, tech);
        // Hunted game feeds people the same as gathered food.
        BaseFoodProductionRate = resourceStruct.FoodProductionRate + resourceStruct.BonusFoodProductionRate;
        resourceStruct.BonusFoodProductionRate = 0;
        float season = SeasonFoodMultiplier(CurrentSeason);
        if (CurrentSeason == Season.Winter && tech != null) season += tech.Modifier(TechEffect.WinterFood);
        resourceStruct.FoodProductionRate = (int)Math.Round(BaseFoodProductionRate * season * HarvestFactor);
        resourceStruct.AddResource();
        CalculateResourceConsumptionRate(raceManager, town);

        // Rationing (foodConsumptionModifier below 1) stretches the store, but people on short
        // rations are still going hungry: the shortfall is measured against a full day's food.
        int need = resourceStruct.FoodConsumptionRate;
        int fullNeed = raceManager.aliveCharacters.Characters.Count * raceManager.raceProperties.FoodConsumption;
        RecordFoodDay(resourceStruct.FoodProductionRate, fullNeed);
        int eaten = Math.Min(resourceStruct.Food, need);
        UnfedFraction = fullNeed > 0 ? Math.Max(0f, 1f - eaten / (float)fullNeed) : 0f;

        resourceStruct.ConsumeResource();
    }

    public void CalculateResourceConsumptionRate(RaceManager raceManager, Town town)
    {
        CalculateFoodConsumptionRate(raceManager);
        CalculateWoodConsumptionRate(raceManager, town);

    }
    public void CalculateFoodConsumptionRate(RaceManager raceManager)
    {
        int aliveCharactersCount = 0;

        foreach (var character in raceManager.aliveCharacters.Characters)
        {
            aliveCharactersCount++;
        }

        // Assuming each alive character consumes 1 unit of food per time period
        // Adjust the consumption rate per character as necessary
        resourceStruct.FoodConsumptionRate = (int)(aliveCharactersCount * raceManager.raceProperties.FoodConsumption * raceManager.foodConsumptionModifier);
    }

    public void CalculateWoodConsumptionRate(RaceManager raceManager, Town town)
    {
        // Building sites pay for their wood (and ore) as they progress (BuildingManager.PayForWork),
        // so nothing is drained here.
        resourceStruct.WoodConsumptionRate = 0;
    }
    // Output of one job after technology bonuses.
    public static int JobYield(Job job, TechnologyManager tech)
    {
        if (tech == null) return job.ResourcesGathered;
        return Yield(job.ResourcesGathered, YieldBonus(job.ResourceType, tech));
    }

    private static int Yield(int gathered, float bonus) => (int)Math.Round(gathered * Math.Max(0f, 1f + bonus));

    // The technology (and goods) bonus on one kind of job's output.
    public static float YieldBonus(GameResource resource, TechnologyManager tech)
    {
        float bonus = resource switch
        {
            GameResource.MainFood => tech.Modifier(TechEffect.FoodYield),
            GameResource.BonusFood or GameResource.Herd => tech.Modifier(TechEffect.HuntYield),
            GameResource.MainWood or GameResource.BonusWood => tech.Modifier(TechEffect.WoodYield),
            GameResource.MainOre or GameResource.BonusOre => tech.Modifier(TechEffect.OreYield),
            _ => 0f,
        };
        bool gathering = resource != GameResource.Builder && resource != GameResource.Explorer
                         && resource != GameResource.Craft && resource != GameResource.Service;
        if (gathering) bonus += tech.Modifier(TechEffect.AllYield);
        return bonus;
    }

    public void CalculateResourceProductionRate(JobManager jobManager, TechnologyManager tech = null)
    {
        int totalFoodProduction = 0;
        int totalWoodProduction = 0;
        int totalOreProduction = 0;
        int totalBonusFoodProduction = 0;
        int totalBonusWoodProduction = 0;
        int totalBonusOreProduction = 0;
        int totalLuxuryResourceProduction = 0;

        // The bonuses are the same for every job of a kind, so look them up once a day.
        var bonuses = new float?[Enum.GetValues(typeof(GameResource)).Length];
        foreach (Job job in jobManager.activeJobs)
        {
            int gathered = job.ResourcesGathered;
            if (tech != null)
            {
                int kind = (int)job.ResourceType;
                bonuses[kind] ??= YieldBonus(job.ResourceType, tech);
                gathered = Yield(gathered, bonuses[kind].Value);
            }
            switch (job.ResourceType)
            {
                case GameResource.MainFood:
                case GameResource.Fish:
                case GameResource.Herd:
                    totalFoodProduction += gathered;
                    break;
                case GameResource.MainWood:
                    totalWoodProduction += gathered;
                    break;
                case GameResource.MainOre:
                    totalOreProduction += gathered;
                    break;
                case GameResource.BonusFood:
                    totalBonusFoodProduction += gathered;
                    break;
                case GameResource.BonusWood:
                    totalBonusWoodProduction += gathered;
                    break;
                case GameResource.BonusOre:
                    totalBonusOreProduction += gathered;
                    break;
                case GameResource.LuxuryResource:
                    totalLuxuryResourceProduction += gathered;
                    break;
                default:
                    // Handle any cases that might have been missed
                    break;
            }
        }

        // Update the resourceStruct with the calculated production rates
        resourceStruct = resourceStruct.SetAllResourceProductionRates(totalFoodProduction,
            totalWoodProduction, totalOreProduction, totalBonusFoodProduction, totalBonusWoodProduction,
            totalBonusOreProduction, totalLuxuryResourceProduction);
    }

    public void DetermineFoodState(RaceManager raceManager)
    {
        float half = 0.5f;
        float low = 0.75f;
        float standard = 1.0f;
        float veryHigh = 1.5f;

        // Births follow the year's food outlook rather than this month's store.
        CloseFoodMonth();
        raceManager.birthModifier = BirthModifierFor(FoodOutlook);


        // Food state is judged per person: how many days the stock would feed everyone at the
        // normal rate. (Fixed thresholds meant a big race counted as well fed on the same stock
        // that fed a small one.)
        int alive = raceManager.aliveCharacters.Characters.Count;
        float dailyNeed = System.Math.Max(1, alive * raceManager.raceProperties.FoodConsumption);
        float daysOfFood = resourceStruct.Food / dailyNeed;

        if (daysOfFood < 30)
        {
            raceManager.deathModifier = veryHigh;
            raceManager.foodConsumptionModifier = half;
            resourceStruct = resourceStruct.SetAllResourcePriorities(2, 0.5f, 0.5f, 0.5f, 0.5f, 0.5f, 0.5f);
        }
        else if (daysOfFood < 180)
        {
            raceManager.deathModifier = standard;
            raceManager.foodConsumptionModifier = standard;
            resourceStruct = resourceStruct.SetAllResourcePriorities(1, 1, 1, 1, 1, 1, 1);
        }
        else if (daysOfFood < 720)
        {
            raceManager.deathModifier = low;
            raceManager.foodConsumptionModifier = standard; // well-fed villages save the surplus for winter
            resourceStruct = resourceStruct.SetAllResourcePriorities(0.75f, 1, 1, 1, 1, 1, 1);
        }
        else
        {
            raceManager.deathModifier = half;
            raceManager.foodConsumptionModifier = 1.1f;
            resourceStruct = resourceStruct.SetAllResourcePriorities(0.5f, 1.25f, 1.25f, 1.25f, 1.25f, 1.25f, 1.25f);
        }
    }

    public int DetermineMaxFoodOutput(RaceManager raceManager)
    {
        int maxFoodOutput = 0;
        foreach (Job job in raceManager.jobManager.Jobs)
        {
            if (job.ResourceType == GameResource.MainFood && JobManager.IsOpen(job, raceManager))
            {
                maxFoodOutput += job.ResourcesGathered;
            }
        }

        return maxFoodOutput;
    }
}

//logic such that food does not drop past 0

