using System;
using System.Collections.Generic;
using System.Linq;
using RaceProgression.Compat;
using Xunit;
using static MapData;

// Shocks (L6): drought, blight, flood, plague's idle land and families leaving a famine.
public class ShockTests
{
    private static ShockState State(LandFixture f)
    {
        f.At(1, 4);      // a month in which nothing new is rolled
        Shocks.Month(f.Game, f.Holder, f.Clock);
        return f.Race.shocks;
    }

    [Fact]
    public void A_drought_covers_its_region_only_and_technology_softens_it()
    {
        var f = new LandFixture();
        ShockState state = State(f);
        var region = new Region { Kind = ShockKind.Drought, X = f.Town.Location.x, Y = f.Town.Location.y, Radius = Shocks.DroughtRadius, Loss = 0.5f, YearsLeft = 1 };
        state.Regions.Add(region);
        Assert.Equal(0.5f, Shocks.DroughtFactor(f.Race, f.Town), 3);
        var far = f.Game.globalMap.Keys.Select(k => (k.x, k.y)).First(t => f.Game.Grid.Steps(region.X, region.Y, t.x, t.y) == Shocks.DroughtRadius + 1);
        Assert.Equal(1f, Shocks.DroughtFactor(f.Race, new Town("Far", new Vector2Int(far.x, far.y), 1)), 3);
        f.Learn("irrigation");
        Assert.InRange(Shocks.DroughtFactor(f.Race, f.Town), 0.501f, 0.999f);
    }

    [Theory]
    [InlineData(false, 0.5f)]
    [InlineData(true, 0.75f)]
    public void Blight_takes_part_of_its_own_crop_only(bool rotation, float left)
    {
        var f = new LandFixture();
        ShockState state = State(f);
        if (rotation) f.Learn("crop_rotation");
        Job job = f.Race.jobManager.Jobs.First(j => j.SiteTag == "food" && j.Stock != null);
        Block block = f.BlockOf(job.Stock);
        int crop = block.rain < 0 ? Crops.Wheat : Crops.Of(block.temperature, block.rain, block.isRiver);
        var region = new Region { Kind = ShockKind.Blight, X = job.Stock.X, Y = job.Stock.Y, Radius = 0, Crop = crop, YearsLeft = 1 };
        state.Regions.Add(region);
        Assert.Equal(left, Shocks.BlightFactor(f.Race, job), 3);
        region.Crop = crop + 1;
        Assert.Equal(1f, Shocks.BlightFactor(f.Race, job), 3);
    }

    [Fact]
    public void A_flood_drowns_one_or_two_plots_and_a_fishing_place_for_six_months_and_leaves_silt()
    {
        var f = new LandFixture();
        f.Clear();
        TileStock stock = f.FieldTile;
        Block block = f.BlockOf(stock);
        block.isRiver = true;
        block.riverSize = 3;
        Sites.Found(stock.Field, 4, 0);
        Sites.Found(stock.Fishing, 2, 0);
        stock.Soil = 0.5;
        f.At(1, 0);
        for (int i = 0; i < 500 && !stock.Field.SpoiledAt(3); i++) Shocks.Month(f.Game, f.Holder, new TimeCounter { totalDays = 30, currentYear = 1 });
        int drowned = Enumerable.Range(0, 4).Count(stock.Field.SpoiledAt);
        Assert.InRange(drowned, 1, 2);
        Assert.Equal(1, Enumerable.Range(0, 2).Count(stock.Fishing.SpoiledAt));
        Assert.Equal(0.5 + Shocks.Silt, stock.Soil, 3);
        Assert.Equal(SlotState.Neglected, Sites.StateOf(stock, stock.Field, 3));
        f.Race.jobManager.SiteMonth(f.Race);
        Job under = f.Race.jobManager.Jobs.First(j => j.Site == stock.Field && j.SiteSlot == 3);
        Assert.True(under.Closed);
        f.SitesMonth(Shocks.FloodMonths);
        f.Race.jobManager.SiteMonth(f.Race);
        Assert.False(stock.Field.SpoiledAt(3));
        Assert.False(under.Closed);
    }

    [Fact]
    public void A_plague_leaves_the_idle_plots_neglected()
    {
        var f = new LandFixture();
        f.Clear();
        f.Unstaff();
        TileStock stock = f.FieldTile;
        Sites.Found(stock.Field, 2, 0);
        f.Staff(stock.Field, 0);
        var health = (HealthManager.TownHealth)typeof(HealthManager)
            .GetMethod("HealthOf", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(f.Race.health, new object[] { f.Town });
        health.Outbreak = new HealthManager.Outbreak { Deaths = 3 };
        State(f);
        Assert.Equal(SlotState.Standing, Sites.StateOf(stock, stock.Field, 0));
        Assert.Equal(SlotState.Neglected, Sites.StateOf(stock, stock.Field, 1));
        Assert.Contains(f.Race.shocks.Log, s => s.Kind == ShockKind.Plague);
    }

    // Puts households of the race in the starting town, with a second town to go to.
    private static (LandFixture f, Town to, int households) Hungry()
    {
        var f = new LandFixture();
        var to = new Town("Elsewhere", new Vector2Int(f.Town.Location.x + 4, f.Town.Location.y), 1);
        f.Race.buildingManager.Expansion.Add(to);
        var living = f.Race.livingTogetherManager.LivingGroups;
        living.Clear();
        foreach (Character c in f.Race.aliveCharacters.Characters.Take(8))
        {
            var group = new LivingGroup(new List<Character> { c }, false) { Town = f.Town };
            living.Add(group);
        }
        return (f, to, living.Count);
    }

    private static void NewYear(LandFixture f, bool hungry, int year)
    {
        f.Town.FoodState.People = 8;
        f.Town.FoodState.UnfedFraction = hungry ? 1f : 0f;
        f.At(year, 0);
        Shocks.Month(f.Game, f.Holder, f.Clock);
    }

    [Fact]
    public void Two_hungry_years_drive_a_quarter_of_the_families_away_and_one_does_not()
    {
        var (f, to, households) = Hungry();
        NewYear(f, true, 1);
        Assert.DoesNotContain(f.Race.livingTogetherManager.LivingGroups, g => g.Town == to);
        NewYear(f, true, 2);
        Assert.Equal((int)(households * Shocks.LeavingShare), f.Race.livingTogetherManager.LivingGroups.Count(g => g.Town == to));

        var (g, other, _) = Hungry();
        NewYear(g, true, 1);
        NewYear(g, false, 2);
        NewYear(g, true, 3);
        Assert.DoesNotContain(g.Race.livingTogetherManager.LivingGroups, x => x.Town == other);
    }

    [Fact]
    public void The_same_seed_brings_the_same_shocks()
    {
        string Run()
        {
            var f = new LandFixture(7);
            for (int month = 0; month < 12 * 60; month++)
            {
                f.At(1 + month / 12, month % 12);
                Shocks.Month(f.Game, f.Holder, f.Clock);
            }
            // Not the text: town names come from a count kept for the whole process.
            return string.Join("\n", f.Race.shocks.Log.Select(s => $"{s.Year} {s.Kind} {s.X},{s.Y}"));
        }
        string first = Run();
        Assert.Contains("Drought", first);
        Assert.Equal(first, Run());
    }
}
