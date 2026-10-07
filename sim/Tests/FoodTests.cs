using System.Linq;
using RaceProgression.Compat;
using Xunit;

// Food that doesn't keep forever, births that follow work, land with diminishing returns, and
// droughts and blights.
public class FoodTests
{
    [Fact]
    public void Stored_food_always_rots_a_little_and_food_beyond_storage_rots_fast()
    {
        var village = new ResourceManager();
        village.Initialise();

        // However good the storage technology, some food spoils.
        village.resourceStruct.Food = 10000;
        village.ApplySpoilage(spoilageMultiplier: 0f, storageCapacity: 20000);
        Assert.Equal(10000 - (int)(10000 * ResourceManager.MonthlySpoilage * ResourceManager.MinSpoilageMultiplier), village.resourceStruct.Food);

        // Beyond what the race can store, half rots each month.
        village.resourceStruct.Food = 30000;
        village.ApplySpoilage(1f, storageCapacity: 10000);
        Assert.Equal(30000 - (int)(10000 * ResourceManager.MonthlySpoilage + 20000 * ResourceManager.OverflowSpoilage), village.resourceStruct.Food);
    }

    [Fact]
    public void Storage_grows_with_people_and_technology_but_keeps_a_founding_store()
    {
        Assert.Equal(ResourceManager.MinStorage, ResourceManager.StorageCapacityFor(10, 1, 0.25f, 360));
        Assert.Equal(1000 * 0.25f * 360, ResourceManager.StorageCapacityFor(1000, 1, 0.25f, 360));
        Assert.True(ResourceManager.StorageCapacityFor(1000, 1, 0.7f, 360) > ResourceManager.StorageCapacityFor(1000, 1, 0.25f, 360));
    }

    [Fact]
    public void Births_fall_when_there_is_no_work()
    {
        Assert.Equal(1f, JobManager.BirthModifierForIdle(0f));
        Assert.Equal(1f, JobManager.BirthModifierForIdle(0.1f));
        Assert.Equal(0.6f, JobManager.BirthModifierForIdle(0.3f), 3);
        Assert.Equal(0.05f, JobManager.BirthModifierForIdle(0.6f));
    }

    [Fact]
    public void Births_stop_before_food_runs_out()
    {
        Assert.Equal(0.02f, ResourceManager.BirthModifierFor(1.0f));
        Assert.True(ResourceManager.BirthModifierFor(1.1f) < 0.05f);
        Assert.Equal(1f, ResourceManager.BirthModifierFor(1.35f), 3);
        Assert.Equal(1.8f, ResourceManager.BirthModifierFor(3f));
    }

    [Fact]
    public void Land_gives_diminishing_returns()
    {
        Assert.Equal(0.2f, ResourceManager.FoodBonus(0.25f), 3);
        Assert.Equal(0.5f, ResourceManager.FoodBonus(1f), 3);
        Assert.True(ResourceManager.FoodBonus(2.4f) < 0.75f);
        Assert.True(ResourceManager.FoodBonus(2.4f) > ResourceManager.FoodBonus(1f)); // technology still helps
        Assert.Equal(-0.1f, ResourceManager.FoodBonus(-0.1f));
    }

    // Over many years droughts and blights come for everyone; technology softens them.
    [Fact]
    public void Droughts_and_blights_come_and_technology_softens_them()
    {
        Rng.InitState(7);
        var primitive = new ResourceManager();
        var advanced = new ResourceManager();
        float worstPrimitive = 1f, worstAdvanced = 1f;
        int droughtYears = 0, blights = 0;
        for (int year = 0; year < 2000; year++)
        {
            primitive.RollHarvest(1f);
            if (primitive.Disaster == "drought") droughtYears++;
            if (primitive.Disaster == "blight") blights++;
            if (primitive.Disaster != null) worstPrimitive = System.Math.Min(worstPrimitive, primitive.HarvestFactor);
            advanced.RollHarvest(0.25f);
            if (advanced.Disaster != null) worstAdvanced = System.Math.Min(worstAdvanced, advanced.HarvestFactor);
        }
        // About one drought every 40 years lasting 2-4 years, a blight every 50.
        Assert.InRange(droughtYears, 80, 250);
        Assert.InRange(blights, 20, 80);
        Assert.True(worstPrimitive < 0.5f, $"worst primitive harvest {worstPrimitive}");
        Assert.True(worstAdvanced > worstPrimitive, "technology didn't soften disasters");
        Assert.True(worstAdvanced < 0.8f, "advanced races still feel droughts");
    }
}
