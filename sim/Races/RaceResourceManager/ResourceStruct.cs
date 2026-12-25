using RaceProgression.Compat;
using System;
using System.Collections.Generic;
using static MapData;

public enum GameResource
{
    MainFood,
    MainWood,
    MainOre,
    BonusFood,
    BonusWood,
    BonusOre,
    LuxuryResource,
    Builder,
    Explorer,
    Fish,       // food from water tiles (and rivers, coasts)
    Herd,       // food from grazing herds, plus wool and hides
    Craft,      // a trade that makes goods (see TradeManager)
    Service,    // a trade that serves the people: healers, guards...
    Precious,   // gold and silver
}

public struct ResourceStruct
{
    public int Food, Wood, Ore, BonusFood, BonusWood, BonusOre, LuxuryResource;
    public int FoodProductionRate, WoodProductionRate, OreProductionRate, BonusFoodProductionRate, BonusWoodProductionRate, BonusOreProductionRate, LuxuryResourceProductionRate;
    public int FoodConsumptionRate, WoodConsumptionRate, OreConsumptionRate, BonusFoodConsumptionRate, BonusWoodConsumptionRate, BonusOreConsumptionRate, LuxuryResourceConsumptionRate;
    public float FoodPriority, WoodPriority, OrePriority, BonusFoodPriority, BonusWoodPriority, BonusOrePriority, LuxuryResourcePriority;

    public int Precious, PreciousProductionRate;
    public float PreciousPriority;

    public ResourceStruct(
        int foodTotal, int woodTotal, int oreTotal, int bonusFoodTotal, int bonusWoodTotal, int bonusOreTotal, int luxuryResourceTotal)
    {
        Food = foodTotal;
        Wood = woodTotal;
        Ore = oreTotal;
        BonusFood = bonusFoodTotal;
        BonusWood = bonusWoodTotal;
        BonusOre = bonusOreTotal;
        LuxuryResource = luxuryResourceTotal;
        Precious = 0;
        PreciousProductionRate = 0;
        PreciousPriority = 0;

        FoodProductionRate = 0;
        WoodProductionRate = 0;
        OreProductionRate = 0;
        BonusFoodProductionRate = 0;
        BonusWoodProductionRate = 0;
        BonusOreProductionRate = 0;
        LuxuryResourceProductionRate = 0;

        FoodConsumptionRate = 0;
        WoodConsumptionRate = 0;
        OreConsumptionRate = 0;
        BonusFoodConsumptionRate = 0;
        BonusWoodConsumptionRate = 0;
        BonusOreConsumptionRate = 0;
        LuxuryResourceConsumptionRate = 0;

        FoodPriority = 0;
        WoodPriority = 0;
        OrePriority = 0;
        BonusFoodPriority = 0;
        BonusWoodPriority = 0;
        BonusOrePriority = 0;
        LuxuryResourcePriority = 0;
    }
    public ResourceStruct SetAllResourcePriorities(float foodPriority, float woodPriority, float orePriority, float bonusFoodPriority, float bonusWoodPriority, float bonusOrePriority, float luxuryResourcePriority)
    {
        // Create a new instance of ResourceManagement with the current values
        ResourceStruct updated = this;

        // Update priorities
        updated.FoodPriority = foodPriority;
        updated.WoodPriority = woodPriority;
        updated.OrePriority = orePriority;
        updated.BonusFoodPriority = bonusFoodPriority;
        updated.BonusWoodPriority = bonusWoodPriority;
        updated.BonusOrePriority = bonusOrePriority;
        updated.LuxuryResourcePriority = luxuryResourcePriority;

        // Return the updated struct
        return updated;
    }

    // Method to adjust the priority of a single resource
    public void AdjustResourcePriority(GameResource resource, float newPriority)
    {
        switch (resource)
        {
            case GameResource.MainFood:
                FoodPriority = newPriority;
                break;
            case GameResource.MainWood:
                WoodPriority = newPriority;
                break;
            case GameResource.MainOre:
                OrePriority = newPriority;
                break;
            case GameResource.BonusFood:
                BonusFoodPriority = newPriority;
                break;
            case GameResource.BonusWood:
                BonusWoodPriority = newPriority;
                break;
            case GameResource.BonusOre:
                BonusOrePriority = newPriority;
                break;
            case GameResource.LuxuryResource:
                LuxuryResourcePriority = newPriority;
                break;
            case GameResource.Precious:
                PreciousPriority = newPriority;
                break;
                // Add cases for other resources as necessary
        }
    }

    public ResourceStruct SetAllResourceProductionRates(int foodProduction, int woodProduction, int oreProduction, int bonusFoodProduction, int bonusWoodProduction, int bonusOreProduction, int luxuryResourceProduction)
    {
        // Create a new instance of ResourceManagement with the current values
        ResourceStruct updated = this;

        // Update production rates
        updated.FoodProductionRate = foodProduction;
        updated.WoodProductionRate = woodProduction;
        updated.OreProductionRate = oreProduction;
        updated.BonusFoodProductionRate = bonusFoodProduction;
        updated.BonusWoodProductionRate = bonusWoodProduction;
        updated.BonusOreProductionRate = bonusOreProduction;
        updated.LuxuryResourceProductionRate = luxuryResourceProduction;

        // Return the updated struct
        return updated;
    }

    // Two stores added up (amounts and today's rates; priorities are this one's).
    public ResourceStruct Plus(ResourceStruct other)
    {
        ResourceStruct sum = this;
        sum.Food += other.Food; sum.Wood += other.Wood; sum.Ore += other.Ore;
        sum.BonusFood += other.BonusFood; sum.BonusWood += other.BonusWood; sum.BonusOre += other.BonusOre;
        sum.LuxuryResource += other.LuxuryResource;
        sum.Precious += other.Precious;
        sum.PreciousProductionRate += other.PreciousProductionRate;
        sum.FoodProductionRate += other.FoodProductionRate; sum.WoodProductionRate += other.WoodProductionRate;
        sum.OreProductionRate += other.OreProductionRate; sum.BonusFoodProductionRate += other.BonusFoodProductionRate;
        sum.BonusWoodProductionRate += other.BonusWoodProductionRate; sum.BonusOreProductionRate += other.BonusOreProductionRate;
        sum.LuxuryResourceProductionRate += other.LuxuryResourceProductionRate;
        sum.FoodConsumptionRate += other.FoodConsumptionRate; sum.WoodConsumptionRate += other.WoodConsumptionRate;
        return sum;
    }

    public void AddResource()
    {
        this.Food += this.FoodProductionRate;
        this.Wood += this.WoodProductionRate;
        this.Ore += this.OreProductionRate;
        this.BonusFood += this.BonusFoodProductionRate;
        this.BonusWood += this.BonusWoodProductionRate;
        this.BonusOre += this.BonusOreProductionRate;
        this.LuxuryResource += this.LuxuryResourceProductionRate;
        this.Precious += this.PreciousProductionRate;
    }
    public void ConsumeResource()
    {
        Food = Math.Max(0, Food - FoodConsumptionRate);
        Wood = Math.Max(0, Wood - WoodConsumptionRate);
        Ore = Math.Max(0, Ore - OreConsumptionRate);
        BonusFood = Math.Max(0, BonusFood - BonusFoodConsumptionRate);
        BonusWood = Math.Max(0, BonusWood - BonusWoodConsumptionRate);
        BonusOre = Math.Max(0, BonusOre - BonusOreConsumptionRate);
        LuxuryResource = Math.Max(0, LuxuryResource - LuxuryResourceConsumptionRate);
    }
}
