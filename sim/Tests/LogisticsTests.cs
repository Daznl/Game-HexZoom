using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using static MapData;

// Logistics and limits (S4).
public class LogisticsTests
{
    private static void Balanced(LandFixture f, List<string> before) =>
        Assert.Equal(before, Ledger.Mismatches(f.Game, f.Holder.raceManagersList));

    [Fact]
    public void Each_better_way_of_carrying_delivers_more_of_the_same_load()
    {
        var modes = new[] { CarryMode.Porter, CarryMode.PackAnimal, CarryMode.TrailCart, CarryMode.RoadCart, CarryMode.RiverBoat, CarryMode.SeaShip };
        var delivered = modes.Select(m => new CarryWay { Mode = m, Tiles = 20 }.Delivered).ToList();
        for (int i = 1; i < delivered.Count; i++) Assert.True(delivered[i] > delivered[i - 1], modes[i].ToString());
        Assert.Equal(0.5f, delivered[0], 3);
        Assert.True(new CarryWay { Mode = CarryMode.Porter, Tiles = 40 }.Delivered < delivered[0]);
    }

    [Fact]
    public void The_way_taken_is_the_best_the_race_knows()
    {
        var f = new LandFixture();
        Town other = TownFixture.Another(f, "Other", 6);
        Assert.Equal(CarryMode.Porter, Transport.Way(f.Race, f.Town, other).Mode);
        float porter = Transport.Way(f.Race, f.Town, other).Delivered;
        f.Learn("animal_taming");
        typeof(TechnologyManager).GetProperty("AnimalsAtHand").GetSetMethod(true).Invoke(f.Race.technology, new object[] { 0 });
        Assert.Equal(CarryMode.PackAnimal, Transport.Way(f.Race, f.Town, other).Mode);
        Assert.True(Transport.Way(f.Race, f.Town, other).Delivered > porter);
    }

    [Fact]
    public void Only_the_food_that_arrives_counts_and_the_rest_is_booked_as_lost()
    {
        var f = new LandFixture();
        Town other = TownFixture.Another(f, "Other");
        var food = Market.Items(f.Race.trades.Catalogue).First(i => i.IsFood);
        // A hundred loads of food on the road, of which half will arrive.
        var caravan = new Caravan { Home = f.Town, Other = other, SellerCarries = true, Share = 0.5f, ArriveDay = 0, HomeDay = 1 };
        caravan.Goods.Add((food, 100));
        f.Race.market.Caravans.Add(caravan);
        f.Game.Ledger.In(TradeMaterial.Food, "test", 100);
        var before = Ledger.Mismatches(f.Game, f.Holder.raceManagersList);
        int held = other.Store.Food;
        f.At(1, 0);
        Market.UpdateCaravans(f.Race);
        Assert.Equal(held + 50, other.Store.Food);
        Assert.Equal(50f, other.FoodState.ImportedThisMonth);
        Assert.Contains(f.Game.Ledger.Flows.Keys, k => k.reason == "lost on the way to market");
        Balanced(f, before);
    }

    [Fact]
    public void Fuel_burnt_from_the_store_is_booked()
    {
        var f = new LandFixture();
        f.Race.jobManager.Forsake(f.Race, f.Town);   // no forests of its own: everything it burns is short
        TownFixture.Households(f, (f.Town, 120));
        f.Town.Store.Wood = 1000;
        f.Game.Ledger.In(TradeMaterial.Wood, "test", 1000);
        var before = Ledger.Mismatches(f.Game, f.Holder.raceManagersList);
        Settlements.Measure(f.Race);
        Assert.True(f.Town.Store.Wood < 1000);
        Assert.Contains(f.Game.Ledger.Flows.Keys, k => k.reason == "burnt for fuel");
        Balanced(f, before);
    }

    [Fact]
    public void Towns_are_unhealthy_from_sixty_percent_full_and_wells_and_sanitation_halve_it()
    {
        var f = new LandFixture();
        Town town = f.Town;
        TownFixture.Supplied(town, 150, 150, 150);
        town.Headcount = 119;
        Assert.Equal(0f, Settlements.UrbanStrain(town, f.Race));
        TownFixture.Supplied(town, 200, 200, 200);
        town.Headcount = 120;
        Assert.Equal(0f, Settlements.UrbanStrain(town, f.Race), 3);
        TownFixture.Supplied(town, 150, 150, 150);
        float bare = Settlements.UrbanStrain(town, f.Race);
        Assert.Equal(0.5f, bare, 3);
        f.Learn("wells");
        Assert.Equal(bare / 2, Settlements.UrbanStrain(town, f.Race), 3);
        f.Learn("sanitation");
        Assert.Equal(bare / 4, Settlements.UrbanStrain(town, f.Race), 3);
    }

    private static (LandFixture f, Town[] villages) City(float cityPurse, float villagePurse)
    {
        var f = new LandFixture();
        Town[] villages = { TownFixture.Another(f, "First", 4), TownFixture.Another(f, "Second", 6) };
        TownFixture.Households(f, (f.Town, 130), (villages[0], 40), (villages[1], 40));
        // Everyone has work, so only arrivals move anyone.
        var busy = new Job("Busy", GameResource.MainWood, 1, 0, null);
        foreach (Character c in f.Race.aliveCharacters.Workers) c.Data.job = busy;
        f.Town.Wealth = cityPurse;
        foreach (Town village in villages) village.Wealth = villagePurse;
        TownFixture.Supplied(f.Town, 1000);
        foreach (Town village in villages) TownFixture.Supplied(village, 1000);
        return (f, villages);
    }

    [Fact]
    public void A_town_that_pays_best_draws_a_household_from_each_village()
    {
        var (f, villages) = City(100_000, 10);
        Settlements.Migrate(f.Race);
        Assert.Equal(131, TownFixture.In(f, f.Town));
        Assert.Equal(39, TownFixture.In(f, villages[0]));

        var (poor, others) = City(10, 100_000);
        Settlements.Migrate(poor.Race);
        Assert.Equal(130, TownFixture.In(poor, poor.Town));
        Assert.Equal(40, TownFixture.In(poor, others[0]));
    }

    private static int RoadSteps(LandFixture f, Town to) => new RoadDistances(f.Race).Between(f.Town, to);

    [Fact]
    public void A_busy_route_gets_one_road()
    {
        var f = new LandFixture();
        f.Learn("trails", "the_wheel");
        Town other = TownFixture.Another(f, "Other", 5);
        // Neither is looked at for the ordinary trails, so only the traffic can join them.
        f.Town.OnRoad = other.OnRoad = true;
        f.Town.Needs.Routes.Add(new RouteTraffic { Other = other, Average = 30, BusyMonths = RoadNeed.Months });
        other.Needs.Routes.Add(new RouteTraffic { Other = f.Town, Average = 30, BusyMonths = RoadNeed.Months });
        Assert.Equal(-1, RoadSteps(f, other));
        Roads.Month(f.Race);
        RoadProject work = Assert.Single(f.Race.RoadWorks);
        Assert.Equal(-1, RoadSteps(f, other)); // planned, not yet built
        Assert.False(Roads.Advance(f.Race, work, work.Labour[0] - 1));
        Assert.True(Roads.Advance(f.Race, work, 1)); // one step, and only one, is on the map
        Assert.False(work.Done);
        Roads.Advance(f.Race, work, int.MaxValue);
        Assert.True(work.Done);
        Assert.True(RoadSteps(f, other) > 0);
        Roads.Month(f.Race);
        Assert.Single(f.Race.RoadWorks);
    }
}
