using System.Linq;
using RaceProgression.Compat;
using Xunit;
using static MapData;

// Functions from need (S3): each rule fires on its need and not without it.
public class NeedTests
{
    private static float Score(LandFixture f, string building) => Needs.Rules[building].Score(f.Race, f.Town);
    private static bool Met(LandFixture f, string building) => Needs.Met(f.Race, f.Town, building);

    [Fact]
    public void A_market_needs_two_busy_years()
    {
        var f = new LandFixture();
        Assert.False(Met(f, "marketplace"));
        for (int month = 0; month < 40; month++)
        {
            f.Town.Needs.TradeThisMonth = MarketNeed.Threshold * 3;
            Needs.Month(f.Race);
            if (month == 5) Assert.False(Met(f, "marketplace"));
        }
        Assert.True(Met(f, "marketplace"));
        Assert.True(Met(f, "trading_post"));
    }

    [Fact]
    public void A_granary_needs_two_short_autumns()
    {
        var f = new LandFixture();
        f.Town.Needs.ShortAutumns = 1;
        Assert.False(Met(f, "granary"));
        f.Town.Needs.ShortAutumns = 2;
        Assert.True(Met(f, "granary"));
    }

    [Fact]
    public void A_well_needs_disease_dryness_or_binding_water_and_baths_need_disease()
    {
        var f = new LandFixture();
        Town town = f.Town;
        TownFixture.Supplied(town);
        town.Headcount = 40;
        bool dry = !Needs.HasFreshWater(town, f.Race);
        town.Needs.SickAboveMedian = false;
        Assert.Equal(dry, Met(f, "well"));
        Assert.False(Met(f, "bathhouse"));
        town.Needs.SickAboveMedian = true;
        Assert.True(Met(f, "well"));
        Assert.True(Met(f, "bathhouse"));

        // With one well, only binding water asks for another.
        TownFixture.Build(town, "well");
        Assert.False(Met(f, "well"));
        TownFixture.Supplied(town, 1000, 40, 1000);
        Assert.True(Met(f, "well"));
    }

    [Fact]
    public void Walls_need_a_raid_within_ten_years()
    {
        var f = new LandFixture();
        f.At(20, 0);
        foreach (string id in new[] { "palisade", "watch_post", "stone_walls", "warded_walls", "castle" }) Assert.False(Met(f, id), id);
        Needs.Raided(f.Race, f.Town);
        foreach (string id in new[] { "palisade", "watch_post", "stone_walls", "warded_walls", "castle" }) Assert.True(Met(f, id), id);
        f.At(31, 0);
        Assert.False(Met(f, "palisade"));
    }

    [Fact]
    public void Temples_need_five_years_of_surplus_and_a_full_house_of_their_trade()
    {
        var f = new LandFixture();
        f.Town.Needs.SurplusMonths = FaithNeed.Months - 1;
        Assert.False(Met(f, "spirit_shrine"));
        f.Town.Needs.SurplusMonths = FaithNeed.Months;
        Assert.True(Met(f, "spirit_shrine"));
        Assert.False(Met(f, "temple"));
    }

    [Fact]
    public void A_landing_needs_water_and_fishing_or_boat_trade()
    {
        var f = new LandFixture();
        IGrid grid = f.Game.Grid;
        var shore = f.Game.globalMap.Keys.Select(k => (k.x, k.y)).OrderBy(t => t.x).ThenBy(t => t.y)
            .First(t => !ExpeditionManager.IsWater(f.Game.BlockAt(t.x, t.y))
                        && grid.Touching(t.x, t.y).Any(n => ExpeditionManager.IsWater(f.Game.BlockAt(n.x, n.y))));
        var inland = f.Game.globalMap.Keys.Select(k => (k.x, k.y)).OrderBy(t => t.x).ThenBy(t => t.y)
            .First(t => !ExpeditionManager.IsWater(f.Game.BlockAt(t.x, t.y))
                        && !grid.Touching(t.x, t.y).Any(n => ExpeditionManager.IsWater(f.Game.BlockAt(n.x, n.y))));
        var coast = new Town("Coast", new Vector2Int(shore.x, shore.y));
        var dry = new Town("Dry", new Vector2Int(inland.x, inland.y));
        INeed dock = Needs.Rules["landing"];
        Assert.True(dock.Score(f.Race, coast) < 1f);
        foreach (Town town in new[] { coast, dry })
            for (int i = 0; i < 12; i++) town.Needs.Fish.Enqueue((int)(DockNeed.FishFed * f.Race.raceProperties.FoodConsumption) + 1);
        Assert.True(dock.Score(f.Race, coast) >= 1f);
        Assert.Equal(0f, dock.Score(f.Race, dry));
    }

    [Fact]
    public void A_mill_needs_a_year_of_grain()
    {
        var f = new LandFixture();
        int enough = (int)(MillNeed.CropFed * f.Race.raceProperties.FoodConsumption) + 1;
        for (int i = 0; i < 11; i++) f.Town.Needs.Crops.Enqueue(enough);
        Assert.False(Met(f, "mill"));
        f.Town.Needs.Crops.Enqueue(enough);
        Assert.True(Met(f, "mill"));
        f.Town.Needs.Crops.Clear();
        for (int i = 0; i < 12; i++) f.Town.Needs.Crops.Enqueue(enough / 2);
        Assert.False(Met(f, "mill"));
    }

    [Fact]
    public void Schools_need_writing_and_people_off_the_land_and_halls_need_households()
    {
        var f = new LandFixture();
        f.Town.Needs.Workers = 40;
        f.Town.Needs.NonFarmers = 10;
        Assert.False(Met(f, "school"));
        f.Learn("writing");
        Assert.True(Met(f, "school"));
        Assert.False(Met(f, "great_library"));
        f.Town.Needs.NonFarmers = 9;
        Assert.False(Met(f, "school"));

        f.Town.Headcount = 29;
        Assert.False(Met(f, "meeting_hall"));
        f.Town.Headcount = 30;
        Assert.True(Met(f, "meeting_hall"));
    }

    [Fact]
    public void A_road_needs_carts_and_a_year_of_heavy_traffic()
    {
        var f = new LandFixture();
        var route = new RouteTraffic { Other = TownFixture.Another(f, "Other"), BusyMonths = RoadNeed.Months };
        f.Town.Needs.Routes.Add(route);
        Assert.False(Met(f, "road"));
        f.Learn("the_wheel");
        Assert.True(Met(f, "road"));
        route.BusyMonths = RoadNeed.Months - 1;
        Assert.False(Met(f, "road"));
    }

    [Fact]
    public void A_need_is_written_down_once_and_finished_once()
    {
        var f = new LandFixture();
        f.At(3, 0);
        f.Town.Needs.ShortAutumns = 2;
        Needs.Month(f.Race);
        NeedRecord record = f.Town.Needs.Records["granary"];
        int arose = record.Arose;
        Assert.Equal(f.Clock.totalDays, arose);
        Assert.Equal(-1, record.Finished);
        f.At(5, 0);
        Needs.Month(f.Race);
        Needs.Finished(f.Race, f.Town, "granary");
        int finished = f.Clock.totalDays;
        f.At(9, 0);
        Needs.Finished(f.Race, f.Town, "granary");
        Assert.Equal(arose, f.Town.Needs.Records["granary"].Arose);
        Assert.Equal(finished, f.Town.Needs.Records["granary"].Finished);
    }
}

// Over a run, nothing that answers to a need stands without its need having been written down.
public class NeedHistoryTests
{
    [Xunit.Trait("Category", "Simulation")]
    [Xunit.Fact]
    public void No_building_with_a_rule_stands_without_a_record()
    {
        var session = SimPlanet.Saving.HistorySession.Start(new SimPlanet.PlanetWorld(new HexZoom.HexWorld { Seed = 42, Radius = 30 }), 1, TestWorld.DataDirectory);
        while (session.Day < 100 * 360) session.AdvanceOneDay();
        var unneeded = new System.Collections.Generic.List<string>();
        int built = 0;
        foreach (RaceManager race in session.Run.Races.RaceDataHolder.raceManagersList)
            foreach (Town town in race.buildingManager?.AllTowns ?? new System.Collections.Generic.List<Town>())
                foreach (Building work in town.Works)
                {
                    if (!Needs.Rules.ContainsKey(work.Definition.Id)) continue;
                    built++;
                    if (!town.Needs.Records.TryGetValue(work.Definition.Id, out NeedRecord record) || record.Finished < record.Arose)
                        unneeded.Add($"{race.raceProperties.RaceName}, {town.Name}: {work.Definition.Id}");
                }
        Xunit.Assert.True(built > 0, "nothing with a rule was ever built");
        Xunit.Assert.True(unneeded.Count == 0, string.Join("; ", unneeded));
    }
}
