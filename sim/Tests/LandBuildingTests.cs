using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

// Land as buildings (L1), pace and capital (L2) and the other land uses (L7). See docs/REAL_WORLD_PLAN.md.
public class LandBuildingTests
{
    private static readonly BuildingCatalogue Catalogue = BuildingCatalogue.Standard;

    // ---- L1: the catalogue ----

    private static string Json(string land) =>
        "{\"materials\":[\"wood\",\"ore\"],\"buildings\":[{\"id\":\"hut\",\"name\":\"Hut\",\"category\":\"Housing\",\"capacity\":4,\"labour\":10}," +
        "{\"id\":\"plot\",\"name\":\"Plot\",\"category\":\"Land\",\"labour\":10" + land + "}]}";

    [Fact]
    public void The_catalogue_loads_and_refuses_land_without_a_site_or_slots()
    {
        foreach (string kind in Sites.Kinds) Assert.NotEmpty(Catalogue.LandOf(kind));
        BuildingCatalogue.Parse(Json(",\"site\":\"field\",\"slots\":1"), TechnologyTree.Standard);
        Assert.Throws<InvalidDataException>(() => BuildingCatalogue.Parse(Json(",\"slots\":1"), TechnologyTree.Standard));
        Assert.Throws<InvalidDataException>(() => BuildingCatalogue.Parse(Json(",\"site\":\"lake\",\"slots\":1"), TechnologyTree.Standard));
        Assert.Throws<InvalidDataException>(() => BuildingCatalogue.Parse(Json(",\"site\":\"field\""), TechnologyTree.Standard));
    }

    // ---- L1: founders, building, paying ----

    [Fact]
    public void Founders_get_up_to_three_plots_of_one_slot_when_they_arrive_however_late()
    {
        var f = new LandFixture();
        foreach (RaceManager race in f.Holder.raceManagersList.Where(r => r.jobManager != null && r != f.Race))
        {
            List<Site> Built() => race.jobManager.WorkedTiles.Select(t => f.Game.Land.At(t.x, t.y)).Where(s => s != null)
                                      .SelectMany(s => s.AllSites).Where(s => s.Peak > 0).ToList();
            if (race.hasSpawnedInitialCharacters) continue;
            // Years pass before this race arrives: nothing is there to go to ruin meanwhile.
            f.At(8, 0);
            f.SitesMonth(Sites.ScrubAfter);
            Assert.Empty(Built());
            race.characterFunctions.SpawnInitialCharacters(race, race.timeCounter);
            var plots = Built();
            Assert.InRange(plots.Count, 1, Sites.FoundersPlots);
            Assert.All(plots, s => Assert.Equal(Sites.FoundersSlots, s.Capacity));
        }
    }

    private static LandFixture Wanting()
    {
        var f = new LandFixture();
        f.Comfortable();
        f.At(3, Site.Autumn);
        f.Town.LandAllowance = 10f;
        var wants = f.Race.jobManager.LandCandidates(f.Race, f.Town);
        Assert.NotEmpty(wants);
        f.Town.WantsLand = wants;
        f.Town.LandShortfall = 1f;
        return f;
    }

    [Fact]
    public void A_settlement_that_wants_land_starts_one_pays_as_it_goes_and_its_slots_stand_on_completion()
    {
        var f = Wanting();
        LandPlanner.Update(f.Race);
        Construction c = Assert.Single(f.LandUnderWay, x => Sites.Feeds(x.building.Definition.SiteKind));
        TileStock stock = f.Game.Land.At(c.TileX, c.TileY);
        Site site = Sites.OfKind(stock, c.building.Definition.SiteKind);
        Assert.Equal(c.building.Definition.Slots, site.Raising);
        int before = site.Capacity;

        int wood = f.Town.Store.Wood;
        double booked = f.Game.Ledger.Flows.GetValueOrDefault((TradeMaterial.Wood, Ledger.Built));
        int half = BuildingManager.PayForWork(ref f.Town.Store, c, c.totalToConstruct / 2, f.Game.Ledger);
        c.progress += half;
        int paidHalf = wood - f.Town.Store.Wood;
        Assert.InRange(paidHalf, 1, c.CostOf("wood") - 1);
        Assert.Equal(before, site.Capacity);
        c.progress += BuildingManager.PayForWork(ref f.Town.Store, c, c.totalToConstruct, f.Game.Ledger);
        Assert.Equal(c.totalToConstruct, c.progress);
        Assert.Equal(c.CostOf("wood"), wood - f.Town.Store.Wood);
        Assert.Equal(-c.CostOf("wood"), f.Game.Ledger.Flows.GetValueOrDefault((TradeMaterial.Wood, Ledger.Built)) - booked, 3);

        f.Race.buildingManager.CompleteConstruction(f.Race, c, f.Town);
        Assert.Equal(before + c.building.Definition.Slots, site.Capacity);
        Assert.Equal(0, site.Raising);
        Assert.DoesNotContain(c, f.Town.constructionsInProgress);
    }

    // ---- L2: pace and capital ----

    [Fact]
    public void A_hungry_settlement_or_one_without_a_surplus_starts_no_land()
    {
        var hungry = Wanting();
        hungry.Town.Store.Food = 0;
        LandPlanner.Update(hungry.Race);
        Assert.Empty(hungry.LandUnderWay);

        var lean = Wanting();
        LandFixture.Months(lean.Town, i => (i < LandPlanner.SurplusMonths - 1 ? 200 : 90, 100));
        LandPlanner.Update(lean.Race);
        Assert.DoesNotContain(lean.LandUnderWay, c => Sites.Feeds(c.building.Definition.SiteKind));
    }

    [Fact]
    public void A_surplus_settlement_starts_no_more_than_its_allowance()
    {
        var f = Wanting();
        f.Unstaff();
        f.Town.LandAllowance = 0.5f;      // less than the smallest plot
        LandPlanner.Update(f.Race);
        Assert.DoesNotContain(f.LandUnderWay, c => Sites.Feeds(c.building.Definition.SiteKind));
    }

    [Fact]
    public void Land_is_worked_on_only_in_autumn_and_winter()
    {
        var f = Wanting();
        LandPlanner.Update(f.Race);
        Construction c = f.LandUnderWay.First();
        var builder = new Job("Build", GameResource.Builder, 0, 0, f.Race.aliveCharacters.Characters[0]) { Building = c.building.Definition };
        c.jobs.Add(builder);
        for (int month = 0; month < 12; month++)
        {
            f.At(3, month);
            int before = c.progress;
            f.Race.buildingManager.ProgressBuilding(f.Race, f.Town);
            if (month < Site.Autumn) Assert.Equal(before, c.progress);
            else if (month == Site.Autumn) Assert.True(c.progress > before, "no work in autumn");
            if (month >= Site.Autumn) break;
        }
    }

    [Fact]
    public void A_field_finished_in_winter_gives_nothing_until_autumn_and_half_for_a_year()
    {
        var f = new LandFixture();
        f.Clear();
        f.Learn("agriculture");
        TileStock stock = f.FieldTile;
        stock.Soil = stock.SoilFull = 1;
        f.At(2, 10);
        var c = new Construction(new Building(Catalogue.Get("field")), f.Town) { TileX = stock.X, TileY = stock.Y };
        Sites.Raised(f.Race, c);
        Job job = f.Staff(stock.Field, 0);
        foreach (var (year, month, ripe) in new[] { (2, 11, 0f), (3, 0, 0f), (3, 5, 0f), (3, 6, 0.5f), (4, 5, 0.5f), (4, 6, 1f) })
        {
            f.At(year, month);
            Assert.Equal(ripe, Sites.Ripeness(job, f.Race), 3);
        }
    }

    [Fact]
    public void Land_is_only_wanted_where_it_joins_what_stands()
    {
        var f = new LandFixture();
        f.Comfortable();
        var wants = f.Race.jobManager.LandCandidates(f.Race, f.Town);
        Assert.NotEmpty(wants);
        Assert.All(wants.Where(w => !w.Again && w.Kind != "fishing"),
                   w => Assert.True(LandPlanner.Joins(f.Race, f.Town, w.X, w.Y, w.Kind), $"{w.Kind} at {w.X},{w.Y}"));
        // Three steps from the town with nothing standing anywhere: not joined.
        f.Clear();
        var far = f.Race.jobManager.WorkedTiles.First(t => f.Race.Grid.Steps(f.Town.Location.x, f.Town.Location.y, t.x, t.y) >= 3);
        Assert.False(LandPlanner.Joins(f.Race, f.Town, far.x, far.y, "field"));
    }

    [Fact]
    public void Clearing_woodland_takes_twice_the_labour_and_its_wood_reaches_the_store()
    {
        Assert.Equal(2f, Catalogue.Get("garden_plot").Woodland);
        Assert.Equal(2f, Catalogue.Get("field").Woodland);
        var f = new LandFixture();
        TileStock stock = f.Game.Land.Tiles.Values.Concat(f.Race.jobManager.WorkedTiles.Select(t => Land.Of(f.Race, t.x, t.y)))
                           .First(s => s != null && s.WoodFull > 0 && s.Forest == Forestry.Kept && f.Race.jobManager.IsWorked(s.X, s.Y));
        BuildingDefinition plot = Catalogue.Get("garden_plot");
        var c = new Construction(new Building(plot), f.Town) { TileX = stock.X, TileY = stock.Y, Clears = true, totalToConstruct = plot.Labour * 2 };
        f.Town.constructionsInProgress.Add(c);
        double wood = stock.Wood;
        int store = f.Town.Store.Wood;
        for (int step = 0; step < 4; step++)
        {
            int work = c.totalToConstruct / 4;
            Sites.Fell(f.Race, f.Town, c, c.progress, work);
            c.progress += work;
        }
        Assert.Equal(0, stock.Wood, 0);
        Assert.Equal((int)wood, f.Town.Store.Wood - store);
        f.Race.buildingManager.CompleteConstruction(f.Race, c, f.Town);
        Assert.Equal(Forestry.Cleared, stock.Forest);
        Assert.Equal(plot.Slots, stock.Field.Capacity);
    }

    [Fact]
    public void Gatherers_without_a_camp_come_home_once_the_store_is_half_full()
    {
        var f = new LandFixture();
        f.Clear();
        f.Unstaff();
        Job wild = f.Race.jobManager.Jobs.First(j => j.SiteTag is "forage" or "game" or "fish" && j.Site != null && j.Town == f.Town);
        Character who = f.Race.aliveCharacters.UnEmployed.First();
        f.Town.Store.Food = 0;
        f.Race.jobManager.AssignJob(f.Race, who, wild);
        Assert.Same(who, wild.AssignedCharacter);
        f.Town.Store.Food = (int)f.Town.FoodState.StorageCapacity;
        f.Race.jobManager.BalanceFoodWorkers(f.Race);
        Assert.Null(wild.AssignedCharacter);
    }

    // ---- L7: the other land uses ----

    [Fact]
    public void A_young_settlement_gathers_wood_by_hand()
    {
        var f = new LandFixture();
        f.Clear();
        var wood = f.Race.jobManager.Jobs.Where(j => j.ResourceType is GameResource.MainWood or GameResource.BonusWood).ToList();
        Assert.NotEmpty(wood);
        Assert.Contains(wood, j => j.Site == null && JobManager.Workable(j, f.Race));
    }

    [Theory]
    [InlineData("camp")]
    [InlineData("fishing_camp")]
    [InlineData("logging_camp")]
    [InlineData("mine")]
    [InlineData("quarry")]
    [InlineData("orchard")]
    [InlineData("drying_racks")]
    public void Each_land_building_is_paid_raised_neglected_and_lost(string id)
    {
        var f = new LandFixture();
        f.Clear();
        f.Unstaff();
        BuildingDefinition kind = Catalogue.Get(id);
        TileStock stock = f.FieldTile;
        stock.Ore = stock.OreFull = Math.Max(stock.OreFull, 1000);
        stock.Stone = stock.StoneFull = Math.Max(stock.StoneFull, 1000);
        stock.Animals = 0;
        f.Town.Store.Wood = 10_000;
        var c = new Construction(new Building(kind), f.Town) { TileX = stock.X, TileY = stock.Y, totalToConstruct = kind.Labour };
        f.Town.constructionsInProgress.Add(c);
        c.progress += BuildingManager.PayForWork(ref f.Town.Store, c, kind.Labour, f.Game.Ledger);
        Assert.Equal(10_000 - kind.Cost.GetValueOrDefault("wood"), f.Town.Store.Wood);
        f.Race.buildingManager.CompleteConstruction(f.Race, c, f.Town);
        Site site = Sites.OfKind(stock, kind.SiteKind);
        Assert.Equal(kind.Slots, site.Capacity);

        f.At(20, 1);       // past any first crop
        f.SitesMonth(kind.SiteKind == "camp" ? Sites.CampNeglectedAfter : Sites.NeglectedAfter);
        Assert.Equal(SlotState.Neglected, Sites.StateOf(stock, site, 0));
        f.SitesMonth(Sites.ScrubAfter);
        Assert.Equal(0, site.Capacity);
        Assert.True(site.LetGo);
        f.SitesMonth(Sites.WildAfter);
        Assert.Equal(0, site.Peak);
    }

    [Theory]
    [InlineData("logging", "stone_tools")]
    [InlineData("mine", "mining")]
    [InlineData("quarry", "mining")]
    [InlineData("orchard", "tree_planting")]
    [InlineData("racks", "food_drying")]
    public void The_settlement_starts_each_of_the_works_when_it_has_reason_to(string kind, string tech)
    {
        var f = new LandFixture();
        f.Clear();
        f.Learn(tech);
        f.Comfortable();
        f.At(3, Site.Autumn);
        // Short of what this one gives, and nothing else; no free place to dig or cut by hand.
        if (kind == "logging") f.Town.Store.Wood = 25;
        if (kind == "mine") f.Town.Store.Ore = 0;
        if (kind == "quarry") f.Town.Store.LuxuryResource = 0;
        foreach (Job job in f.Race.jobManager.Jobs.Where(j => j.Site == null && j.OnTile)) job.AssignedCharacter = f.Race.aliveCharacters.Characters[0];
        TileStock ground = f.FieldTile;
        ground.Ore = ground.OreFull = Math.Max(ground.OreFull, 1000);
        if (kind == "racks") Sites.Found(ground.Camp, 1, 0);
        // Not every homeland has stone, or open ground for trees beside the town: put them there.
        if (kind is "quarry" or "orchard")
        {
            var block = f.BlockOf(ground);
            block.hasWood = block.hasBonusWood = false;
            block.blockType = MapData.Blocktype.Lowland;
            block.hasLuxuryResource = kind == "quarry";
            ground.Stone = ground.StoneFull = 1000;
            f.Race.jobManager.Rewild(f.Race, ground.X, ground.Y);
        }
        // A settlement big enough for orchards and racks (one person many times over will do for a head count).
        f.Race.livingTogetherManager.LivingGroups.Add(
            new LivingGroup(Enumerable.Repeat(f.Race.aliveCharacters.Characters[0], 100).ToList(), false) { Town = f.Town });
        f.Town.LandAllowance = 10f;
        LandPlanner.Update(f.Race);
        Assert.Single(f.LandUnderWay, c => c.building.Definition.SiteKind == kind);
    }

    [Fact]
    public void Each_shaft_of_a_mine_costs_more_than_the_last()
    {
        var stock = new TileStock { Ore = 100, OreFull = 100 };
        float last = 0f;
        for (int shaft = 0; shaft < 4; shaft++)
        {
            stock.Mine.Capacity = stock.Mine.Peak = shaft;
            var (materials, labour) = Sites.Share(stock, stock.Mine, 1, 1f);
            Assert.True(materials > last && labour == materials);
            last = materials;
        }
    }

    [Fact]
    public void No_ore_comes_from_beyond_the_seam_and_a_worked_out_seam_sends_its_miners_home()
    {
        var f = new LandFixture();
        f.Learn("mining");
        Job miner = f.Race.jobManager.Jobs.First(j => j.ResourceType is GameResource.MainOre or GameResource.BonusOre && j.Town == f.Town);
        TileStock stock = miner.Stock;
        f.Unstaff();
        float got = Land.Take(f.Game.Land, stock, miner.ResourceType, (int)stock.Ore + 500, f.Game.Ledger);
        Assert.Equal(0, stock.Ore, 3);
        Assert.True(got <= stock.OreFull);
        Assert.Equal(0f, Land.Take(f.Game.Land, stock, miner.ResourceType, 50, f.Game.Ledger));
        Assert.True(Land.Limits(miner.ResourceType, stock));
        Assert.True(JobManager.WorkedOut(miner));
        f.Race.jobManager.AssignJob(f.Race, f.Race.aliveCharacters.UnEmployed.First(), miner);
        f.Race.jobManager.BalanceFoodWorkers(f.Race);
        Assert.Null(miner.AssignedCharacter);
    }

    [Fact]
    public void An_orchard_bears_nothing_for_six_years()
    {
        var f = new LandFixture();
        f.Clear();
        f.Learn("tree_planting");
        TileStock stock = f.Race.jobManager.Jobs.First(j => j.SiteTag == "orchard").Stock;
        f.At(2, 9);
        Sites.Raised(f.Race, new Construction(new Building(Catalogue.Get("orchard")), f.Town) { TileX = stock.X, TileY = stock.Y });
        Job job = f.Staff(stock.Orchard, 0);
        for (int year = 2; year < 2 + Sites.OrchardYears; year++)
        {
            f.At(year, 9);
            Assert.Equal(0f, Sites.Ripeness(job, f.Race));
        }
        f.At(2 + Sites.OrchardYears + 1, 9);
        Assert.Equal(1f, Sites.Ripeness(job, f.Race));
    }

    [Fact]
    public void Drying_racks_raise_what_a_settlement_can_store()
    {
        var f = new LandFixture();
        f.Comfortable();
        // Great eaters, so that the store's room is well above its least.
        f.Race.raceProperties.FoodConsumption = 100_000;
        float Capacity()
        {
            f.Race.resourceManager.Month(f.Race);
            return f.Town.FoodState.StorageCapacity;
        }
        float without = Capacity();
        TileStock stock = f.FieldTile;
        Sites.Found(stock.Racks, 1, 0);
        Assert.True(Capacity() > without, "racks add no storage");
    }

    [Fact]
    public void Clearing_a_wood_removes_its_logging_camp()
    {
        var f = new LandFixture();
        Job logger = f.Race.jobManager.Jobs.First(j => j.SiteTag is "main wood" or "bonus wood");
        TileStock stock = logger.Stock;
        Sites.Found(stock.Logging, 2, 0);
        f.Race.jobManager.ClearForest(f.Race, stock.X, stock.Y);
        Assert.Equal(0, stock.Logging.Capacity);
        Assert.Equal(0, stock.Logging.Peak);
    }
}
