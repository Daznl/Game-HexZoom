using System;
using System.Linq;
using Xunit;
using static MapData;

// Size from the food hinterland (S1) and specialists from surplus (S2).
public class TownTests
{
    // ---- S1 ----

    [Fact]
    public void The_name_is_read_off_the_place_and_only_rises_with_people_and_functions()
    {
        int[] people = { 0, 29, 30, 119, 120, 499, 500, 1999, 2000, 100_000 };
        bool[] flags = { false, true };
        foreach (bool market in flags) foreach (bool defence in flags) foreach (bool hub in flags)
        {
            for (int i = 1; i < people.Length; i++)
                Assert.True(Settlements.TierOf(people[i], market, defence, hub, 1f) >= Settlements.TierOf(people[i - 1], market, defence, hub, 1f));
        }
        foreach (int n in people)
        {
            Assert.True(Settlements.TierOf(n, true, false, false, 1f) >= Settlements.TierOf(n, false, false, false, 1f));
            Assert.True(Settlements.TierOf(n, true, true, false, 1f) >= Settlements.TierOf(n, true, false, false, 1f));
            Assert.True(Settlements.TierOf(n, true, true, true, 1f) >= Settlements.TierOf(n, true, true, false, 1f));
        }
        Assert.Equal(5, Settlements.TierOf(2000, true, true, true, 1f));
        Assert.Equal(2, Settlements.TierOf(2000, false, true, true, 1f));
        // However many they are, people who farm live in a village; a place of 120 that lives by its trades is a town.
        Assert.Equal(2, Settlements.TierOf(2000, true, true, true, 0.1f));
        Assert.Equal(3, Settlements.TierOf(120, true, false, false, Settlements.TownShare));
        // Nothing can write it.
        Assert.False(typeof(Town).GetProperty(nameof(Town.TownLevel)).CanWrite);
    }

    [Fact]
    public void Capacity_is_the_smallest_of_food_water_and_fuel_and_crowding_goes_by_it()
    {
        var f = new LandFixture();
        TownFixture.Supplied(f.Town, 500, 180, 300);
        Assert.Equal(180, Settlements.Capacity(f.Town));
        Assert.Equal("water", Settlements.Limit(f.Town));
        TownFixture.Supplied(f.Town, 90, 180, 300);
        Assert.Equal(90, Settlements.Capacity(f.Town));
        Assert.Equal("food", Settlements.Limit(f.Town));
        TownFixture.Supplied(f.Town, 500, 180, 70);
        Assert.Equal(70, Settlements.Capacity(f.Town));
        Assert.Equal("fuel", Settlements.Limit(f.Town));
        TownFixture.Supplied(f.Town, 0, 180, 300);
        Assert.Equal(Settlements.MinCapacity, Settlements.Capacity(f.Town));

        TownFixture.Supplied(f.Town, 60, 180, 300);
        TownFixture.Households(f, (f.Town, 90));
        Assert.Equal(1.5f, Settlements.Overcrowding(f.Town, f.Race), 3);
    }

    [Fact]
    public void Without_a_well_water_holds_only_what_springs_and_a_waterside_give()
    {
        var f = new LandFixture();
        float expected = Settlements.BaseWater + (Settlements.IsWaterside(f.Town, f.Race) ? Settlements.WatersideWater : 0f);
        Settlements.Measure(f.Race);
        Assert.Equal(expected, f.Town.WaterSupport);
        Assert.True(Settlements.Capacity(f.Town) <= expected);
        TownFixture.Build(f.Town, "well");
        Settlements.Measure(f.Race);
        Assert.Equal(expected + Settlements.WaterPerWell, f.Town.WaterSupport);
    }

    // ---- S2 ----

    [Fact]
    public void A_first_field_two_steps_out_feeds_what_it_should_and_technology_raises_it_in_steps()
    {
        var f = new LandFixture();
        float first = JobManager.Gathered(f.Race, 2) * JobManager.FoodSlots[0].yield;
        Assert.Equal(JobManager.FirstFieldFeeds, first, 2);
        float Fed() => first * (1f + ResourceManager.YieldBonus(GameResource.MainFood, f.Race.technology));
        // The plan's ladder, within a twentieth (decision 194), from the first field it was drawn for (1.3). Other techs the race starts with may only add.
        foreach (var (tech, people) in new[] { ("foraging_lore", 1.365f), ("seed_gathering", 1.4f), ("agriculture", 1.5f), ("plough", 1.8f),
                                               ("iron_working", 1.9f), ("crop_rotation", 2.2f), ("mills", 2.23f) })
        {
            f.Learn(tech);
            Assert.InRange(Fed() / first * 1.3f, people - 0.06f, people + 0.06f);
        }
    }

    private static readonly string[] Workshops = { "knapping_floor", "basket_hut", "fire_circle", "herbalists_hut", "watch_post", "smokehouse" };

    // Enough people counted for each trade to want several workers.
    private const int People = 500;

    // Every worker of the race free, workshops standing, and the surplus given.
    private static LandFixture Crafts(int surplus)
    {
        var f = new LandFixture();
        f.Unstaff();
        foreach (string id in Workshops) TownFixture.Build(f.Town, id);
        foreach (string tech in new[] { "stone_tools", "oral_tradition", "herbalism", "basket_weaving", "food_drying" }) f.Learn(tech);
        TownFixture.Households(f, (f.Town, People));
        f.Town.Headcount = People;
        TownFixture.Supplied(f.Town, f.Town.Headcount + surplus);
        f.Town.FoodState.FoodOutlook = 2f;
        f.Town.Store.Wood = f.Town.Store.Ore = f.Town.Store.Food = 1_000_000;
        return f;
    }

    private static int CraftJobs(LandFixture f) =>
        f.Race.jobManager.Jobs.Count(j => j.ResourceType is GameResource.Craft or GameResource.Service);

    [Fact]
    public void Crafts_and_services_open_only_as_far_as_the_surplus_feeds_them()
    {
        var none = Crafts(0);
        for (int i = 0; i < 12; i++) none.Race.trades.Month();
        Assert.Equal(0, CraftJobs(none));

        var rich = Crafts(1000);
        for (int i = 0; i < 12; i++) rich.Race.trades.Month();
        Assert.True(CraftJobs(rich) > 2, $"only {CraftJobs(rich)} craft jobs with a large surplus: the test sets up no trade");

        var some = Crafts(2);
        for (int i = 0; i < 12; i++) some.Race.trades.Month();
        Assert.InRange(CraftJobs(some), 1, 2);

        // A year that fell short feeds nobody, whatever the support figure says.
        var short_ = Crafts(1000);
        short_.Town.FoodState.FoodOutlook = 0.9f;
        for (int i = 0; i < 12; i++) short_.Race.trades.Month();
        Assert.Equal(0, CraftJobs(short_));
    }

    [Fact]
    public void A_deficit_takes_specialists_back_to_food_before_anyone_else()
    {
        var f = Crafts(1000);
        for (int i = 0; i < 12; i++) f.Race.trades.Month();
        var workers = f.Race.aliveCharacters.Workers.ToList();
        var crafts = f.Race.jobManager.Jobs.Where(j => j.ResourceType is GameResource.Craft or GameResource.Service).ToList();
        int n = Math.Min(crafts.Count, workers.Count);
        for (int i = 0; i < n; i++) f.Race.jobManager.AssignJob(f.Race, workers[i], crafts[i]);
        // Everyone else is already on other work that isn't food, building or scouting.
        for (int i = n; i < workers.Count; i++)
        {
            var wood = new Job("Cut wood", GameResource.MainWood, 1, 0, null) { Town = f.Town };
            f.Race.jobManager.AddJob(wood);
            f.Race.jobManager.AssignJob(f.Race, workers[i], wood);
        }
        f.Town.Store.Food = 0;
        f.Race.jobManager.BalanceFoodWorkers(f.Race);
        var moved = workers.Where(w => w.Data.job != null && JobManager.IsFood(w.Data.job.ResourceType)).ToList();
        Assert.NotEmpty(moved);
        // Specialists went first: none of the woodcutters moved while a craftsman was still at the bench.
        if (moved.Any(w => workers.IndexOf(w) >= n))
            Assert.True(workers.Take(n).All(w => w.Data.job == null || JobManager.IsFood(w.Data.job.ResourceType)));
    }

    [Fact]
    public void With_no_surplus_there_are_still_the_three_builders_and_no_more()
    {
        var f = Crafts(0);
        Assert.Equal(BuilderWorkforce.BaseBuilders, BuilderWorkforce.Capacity(f.Race));
        var rich = Crafts(1000);
        Assert.Equal(BuilderWorkforce.BaseBuilders + rich.Race.aliveCharacters.Characters.Count / BuilderWorkforce.PeoplePerBuilder,
                     BuilderWorkforce.Capacity(rich.Race));
    }
}
