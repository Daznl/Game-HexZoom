using System.Linq;
using Xunit;

// People want variety as well as enough (Diet).
public class DietTests
{
    [Fact]
    public void A_food_seldom_had_is_worth_more_until_there_is_enough_of_it()
    {
        Assert.Equal(1f + Diet.Craving, Diet.Worth(0f));
        Assert.True(Diet.Worth(0.05f) > Diet.Worth(0.10f));
        Assert.Equal(1f, Diet.Worth(Diet.Enough));
        Assert.Equal(1f, Diet.Worth(0.9f));
    }

    [Fact]
    public void One_food_is_dull_and_all_four_are_varied_and_healthier()
    {
        Assert.Equal(0f, Diet.Variety(new[] { 0f, 0f, 1f, 0f }));
        Assert.Equal(1f, Diet.Variety(new[] { 0.55f, 0.15f, 0.15f, 0.15f }), 4);
        Assert.InRange(Diet.Variety(new[] { 0.5f, 0f, 0.5f, 0f }), 0.3f, 0.4f);
        Assert.True(Diet.IllnessFactor(1f) < 1f && Diet.IllnessFactor(0f) > 1f);
    }

    // A settlement living on its fields alone, with more than it needs, and a camp standing ready beside them.
    private static (LandFixture f, Job hunt) FieldsOnly(bool comfortable)
    {
        var f = new LandFixture();
        f.Clear();
        JobManager jobs = f.Race.jobManager;
        foreach (Job held in jobs.activeJobs.Where(j => j.AssignedCharacter != null).ToList()) jobs.UnassignJob(f.Race, held.AssignedCharacter, held);
        foreach (TileStock stock in f.FieldTiles.Take(4)) Sites.Found(stock.Field, 3, -5);
        f.At(3, 1);
        var fields = jobs.Jobs.Where(j => j.SiteTag == "food" && j.SiteSlot < j.Site.Capacity && j.Town == f.Town).OrderByDescending(j => j.Amount).ToList();
        var people = f.Race.aliveCharacters.Workers.Where(c => Settlements.HomeOf(c, f.Race) == f.Town).ToList();
        foreach (var (field, person) in fields.Zip(people)) jobs.AssignJob(f.Race, person, field);
        Job hunt = jobs.Jobs.First(j => j.SiteTag == "forage" && j.Town == f.Town && j.SiteSlot == 0);
        Sites.Found(hunt.Site, 1, 0);
        f.Town.Store.Food = comfortable ? (int)f.Town.FoodState.StorageCapacity : (int)(0.3f * f.Town.FoodState.StorageCapacity);
        return (f, hunt);
    }

    [Fact]
    public void With_enough_in_store_somebody_turns_to_a_food_that_is_missed()
    {
        var (f, other) = FieldsOnly(true);
        f.Race.jobManager.BalanceFoodWorkers(f.Race);
        Assert.Equal(0f, f.Town.FoodState.Variety);
        Assert.Contains(f.Race.jobManager.activeJobs, j => j.AssignedCharacter != null && JobManager.IsFood(j.ResourceType) && Diet.Of(j) != FoodGroup.Crops);
        f.Race.jobManager.BalanceFoodWorkers(f.Race);
        Assert.True(f.Town.FoodState.Variety > 0f);
    }

    // The store is what makes people choosy, not the day's surplus: hardly any settlement has both (decision 274).
    [Fact]
    public void A_good_store_is_enough_to_want_land_for_a_food_that_is_missed()
    {
        var (f, other) = FieldsOnly(true);
        JobManager jobs = f.Race.jobManager;
        other.Site.Capacity = 0;
        foreach (Job held in jobs.activeJobs.Where(j => j.AssignedCharacter != null && j.SiteTag == "food").Skip(1).ToList()) jobs.UnassignJob(f.Race, held.AssignedCharacter, held);
        jobs.BalanceFoodWorkers(f.Race);
        Assert.NotNull(f.Town.WantsLand);
        Assert.NotEqual(FoodGroup.Crops, Diet.Of(f.Town.WantsLand[0]));
    }

    [Fact]
    public void Short_of_food_only_the_amount_counts()
    {
        var (f, _) = FieldsOnly(false);
        var before = f.Race.jobManager.activeJobs.Where(j => j.AssignedCharacter != null && j.SiteTag == "food").ToList();
        f.Race.jobManager.BalanceFoodWorkers(f.Race);
        // Nobody is taken off a field for the sake of the table.
        Assert.All(before, j => Assert.NotNull(j.AssignedCharacter));
    }
}
