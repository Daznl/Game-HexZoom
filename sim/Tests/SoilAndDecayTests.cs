using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

// Soil and fallow (L3) and the way back to the wild (L5).
public class SoilAndDecayTests
{
    private static (LandFixture f, TileStock stock) Field(int slots = 2)
    {
        var f = new LandFixture();
        f.Clear();
        f.Unstaff();
        TileStock stock = f.FieldTile;
        stock.Soil = stock.SoilFull = 1;
        Sites.Found(stock.Field, slots, 0);
        return (f, stock);
    }

    private static void Tilled(LandFixture f, int year, int month)
    {
        f.At(year, month);
        Tilth.Month(f.Game, f.Holder, f.Clock);
    }

    // ---- L3 ----

    [Fact]
    public void Cropping_tires_the_soil_and_only_autumn_charges_it()
    {
        var (f, stock) = Field();
        Job job = f.Staff(stock.Field, 0);
        for (int day = 0; day < f.Race.timeCounter.daysInYear; day++) Tilth.Cropped(f.Race, job);
        Tilled(f, 1, 3);
        Assert.Equal(1, stock.Soil, 6);
        Tilled(f, 1, Site.Autumn);
        Assert.Equal(1 - Tilth.Wear, stock.Soil, 6);
        Tilled(f, 1, Site.Autumn + 1);
        Assert.Equal(1 - Tilth.Wear, stock.Soil, 6);
    }

    [Fact]
    public void Rested_land_recovers_faster_beside_a_herd_and_never_past_its_own_strength()
    {
        var (f, stock) = Field();
        stock.Soil = 0.5;
        Tilled(f, 1, 0);
        Assert.Equal(0.5 + Tilth.Rest, stock.Soil, 6);

        TileStock beside = f.Game.Grid.Neighbours(stock.X, stock.Y).Select(n => Land.Of(f.Race, n.x, n.y)).First(s => s != null);
        beside.Pasture.Herd.Animals = Herds.PerSlot;
        stock.Soil = 0.5;
        Tilled(f, 2, 0);
        Assert.Equal(0.5 + Tilth.Rest + Tilth.Dung, stock.Soil, 6);

        stock.SoilFull = 0.6;
        stock.Soil = 0.59;
        Tilled(f, 3, 0);
        Assert.Equal(0.6, stock.Soil, 6);
    }

    [Fact]
    public void Without_rotation_a_field_lies_long_fallow_after_two_cropped_years()
    {
        var (f, stock) = Field();
        stock.Soil = 0.7;
        for (int year = 1; year <= Tilth.CroppedYears; year++)
        {
            stock.Field.CropDays = 100;
            Tilled(f, year, 0);
        }
        Assert.True(stock.Field.Fallow);
        Assert.True(stock.Field.Rests(0) && stock.Field.Rests(1));
        int years = 0;
        for (; stock.Field.Fallow && years < 20; years++) Tilled(f, 3 + years, 0);
        Assert.False(stock.Field.Fallow);
        Assert.True(stock.Soil > Tilth.Recovered, $"{stock.Soil}");
    }

    [Theory]
    [InlineData(false, 1, 0.5f)]
    [InlineData(false, 4, 0.5f)]
    [InlineData(true, 1, 0.33f)]
    [InlineData(true, 6, 0.33f)]
    public void Rotation_rests_a_share_of_the_slots_and_moves_on_each_year(bool breeding, int slots, float share)
    {
        var (f, stock) = Field(slots);
        f.Learn("crop_rotation");
        if (breeding) f.Learn("selective_breeding");
        var rested = new int[slots];
        const int years = 60;
        for (int year = 1; year <= years; year++)
        {
            stock.Field.CropDays = 100;
            Tilled(f, year, 0);
            Assert.False(stock.Field.Fallow);
            for (int i = 0; i < slots; i++)
                if (stock.Field.Rests(i)) rested[i]++;
        }
        Assert.InRange(rested.Sum(), (int)(years * slots * share) - 1, (int)(years * slots * share) + 1);
        Assert.All(rested, n => Assert.True(n > 0, "a slot never rests"));
    }

    [Fact]
    public void Resting_slots_are_kept_and_their_jobs_close_until_they_are_cropped_again()
    {
        var (f, stock) = Field();
        stock.Field.Fallow = true;
        f.At(10, 0);
        f.SitesMonth(Sites.WildAfter);
        Assert.Equal(2, stock.Field.Capacity);
        Assert.Equal(2, stock.Field.Peak);
        f.Race.jobManager.SiteMonth(f.Race);
        var jobs = f.Race.jobManager.Jobs.Where(j => j.Site == stock.Field && j.SiteSlot < 2).ToList();
        Assert.Equal(2, jobs.Count);
        Assert.All(jobs, j => Assert.True(j.Closed));
        stock.Field.Fallow = false;
        f.Race.jobManager.SiteMonth(f.Race);
        Assert.All(jobs, j => Assert.False(j.Closed));
    }

    // ---- L5 ----

    [Fact]
    public void Unworked_land_is_neglected_then_scrub_then_young_forest_then_wild()
    {
        var (f, stock) = Field();
        Site site = stock.Field;
        f.At(1, 0);
        int months = 0;
        SlotState After(int total)
        {
            f.SitesMonth(total - months);
            months = total;
            return Sites.StateOf(stock, site, 0);
        }
        Assert.Equal(SlotState.Standing, After(Sites.NeglectedAfter - 1));
        Assert.Equal(SlotState.Neglected, After(Sites.NeglectedAfter));
        Assert.Equal(SlotState.Neglected, After(Sites.ScrubAfter - 1));
        Assert.Equal(SlotState.Scrub, After(Sites.ScrubAfter));
        Assert.Equal(0, site.Capacity);
        Assert.Equal(SlotState.Scrub, After(Sites.YoungAfter - 1));
        Assert.Equal(SlotState.Young, After(Sites.YoungAfter));
        After(Sites.WildAfter - 1);
        Assert.Equal(2, site.Peak);
        After(Sites.WildAfter);
        Assert.Equal(0, site.Peak);
    }

    [Fact]
    public void A_worked_slot_never_ages()
    {
        var (f, stock) = Field(1);
        f.Staff(stock.Field, 0);
        f.At(1, 0);
        f.SitesMonth(Sites.WildAfter);
        Assert.Equal(1, stock.Field.Capacity);
        Assert.Equal(SlotState.Standing, Sites.StateOf(stock, stock.Field, 0));
    }

    [Fact]
    public void A_pasture_without_a_herd_and_a_hunted_out_camp_go_fast()
    {
        var (f, stock) = Field(1);
        f.At(1, 0);
        Sites.Found(stock.Pasture, 1, 0);
        f.SitesMonth(1);
        Assert.Equal(SlotState.Neglected, Sites.StateOf(stock, stock.Pasture, 0));

        Sites.Found(stock.Camp, 1, 0);
        stock.Animals = Animals.Bit(Animal.Deer);
        stock.GameFull = 1000;
        stock.Game = 0;
        stock.GameTaken = 1000;
        Assert.True(Sites.HuntedOut(stock, stock.Camp));
        f.SitesMonth(5); // hunters away a few months: the tents stay
        Assert.Equal(SlotState.Standing, Sites.StateOf(stock, stock.Camp, 0));
        f.SitesMonth(1);
        Assert.Equal(SlotState.Neglected, Sites.StateOf(stock, stock.Camp, 0));
        f.SitesMonth(6);
        Assert.Equal(SlotState.Scrub, Sites.StateOf(stock, stock.Camp, 0));
        f.SitesMonth(24);
        Assert.Equal(SlotState.Young, Sites.StateOf(stock, stock.Camp, 0));
    }

    [Fact]
    public void Bringing_land_back_costs_less_than_building_it_new()
    {
        var stock = new TileStock();
        Site site = stock.Field;
        site.Peak = 1;
        site.NeglectMonths.Add(Sites.ScrubAfter);
        Assert.Equal((Sites.ScrubCost, Sites.ScrubCost), Sites.Share(stock, site, 1, 2f));
        site.NeglectMonths[0] = Sites.YoungAfter;
        Assert.Equal((Sites.YoungCost, Sites.YoungCost), Sites.Share(stock, site, 1, 2f));
        stock.ClearedYear = 3;      // cleared out of woodland: the young trees come down again
        Assert.Equal((Sites.YoungCost, Sites.YoungCost * 2f), Sites.Share(stock, site, 1, 2f));
        site.Peak = 0;
        site.NeglectMonths.Clear();
        Assert.Equal((1f, 1f), Sites.Share(stock, site, 1, 2f));
    }

    [Fact]
    public void A_cleared_tile_gone_wild_is_woodland_again_and_its_woodcutting_returns()
    {
        var f = new LandFixture();
        f.Clear();
        f.Unstaff();
        TileStock stock = f.Race.jobManager.Jobs.First(j => j.ResourceType == GameResource.MainWood && j.Stock.WoodFull > 0).Stock;
        f.Race.jobManager.ClearForest(f.Race, stock.X, stock.Y);
        stock.Forest = Forestry.Cleared;
        stock.ClearedYear = 0;
        stock.Wood = 0;
        Assert.DoesNotContain(f.Race.jobManager.Jobs, j => j.TileX == stock.X && j.TileY == stock.Y && j.ResourceType == GameResource.MainWood);
        Sites.Found(stock.Field, 1, 0);
        f.At(1, 0);
        f.SitesMonth(Sites.WildAfter);
        Assert.Equal(Forestry.Kept, stock.Forest);
        Assert.Contains(f.Race.jobManager.Jobs, j => j.TileX == stock.X && j.TileY == stock.Y && j.ResourceType == GameResource.MainWood);
        for (int month = 0; month < 120; month++) Land.Month(f.Game.Land);
        Assert.True(stock.Wood > 0, "no trees came back");
    }

    [Fact]
    public void Land_of_a_race_that_has_died_out_ages_too()
    {
        var (f, stock) = Field(1);
        f.Staff(stock.Field, 0);
        f.Race.aliveCharacters.Characters.Clear();
        f.At(1, 0);
        f.SitesMonth(Sites.NeglectedAfter);
        Assert.Equal(SlotState.Neglected, Sites.StateOf(stock, stock.Field, 0));
    }
}
