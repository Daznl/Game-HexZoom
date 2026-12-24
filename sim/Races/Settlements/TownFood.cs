using System.Collections.Generic;

// One settlement's food: who it feeds, what its fields brought in, how well fed it is and what
// that does to its people (see ResourceManager and docs/SETTLEMENT_STORES.md). The food
// itself is in the settlement's store (Town.Store).
public class TownFood
{
    // People it fed today (the homeless count where they last lived).
    public int People;
    // What its average person eats of a grown-up's ration: children eat less (decision 282). Worked out daily.
    public const float ChildRation = 0.6f;
    public float Ration = 1f;
    // The grown-ups' rations this many of its people eat in a day.
    public float Rations(int people) => people * (Ration > 0f ? Ration : 1f);
    // Share of today's food need that couldn't be met (0 = everyone fed, 1 = nobody fed).
    public float UnfedFraction;
    // Food from its fields today, before season and harvest scaling.
    public int BaseFoodProductionRate;
    // The parts of it from fields and from herds (the harvest hits these; fish and game it doesn't).
    public int CropFood, HerdFood;
    // And from fishing.
    public int FishFood;

    // The last twelve months brought in against a year's need, plus a little for food in store.
    public float FoodOutlook = 2f;
    public float StorageCapacity = ResourceManager.MinStorage;

    // What the food does to its people, set monthly: births by the outlook, rations and deaths by
    // the days of food in store, births by the share of idle hands.
    public float BirthModifier = 1f;
    public float DeathModifier = 1f;
    public float ConsumptionModifier = 1f;
    public float WorkBirthModifier = 1f;
    // How varied it is: 1 for enough of every kind of food, 0 for only one (see Diet). Halfway until it is known.
    public float Variety = 0.5f;
    // What a save from before variety counted gives.
    public const float Unknown = -1f;
    // Food lost to overcrowding (1 = none).
    public float CrowdingFoodFactor = 1f;

    // For the food support (Settlements.Measure): each of the last months' daily food brought in and food bought, and what
    // caravans have brought this month.
    internal readonly Queue<float> Yields = new Queue<float>();
    internal readonly Queue<float> Imports = new Queue<float>();
    public float ImportedThisMonth;

    internal readonly Queue<(long produced, long needed)> Months = new Queue<(long, long)>();
    internal long MonthProduced, MonthNeeded;
}
