using System;
using System.Collections.Generic;
using System.Linq;
using RaceProgression.Compat;
using Xunit;

// The market's prices, values and dry run (see docs/WEALTH.md). Step 0: nothing here changes the game.
public class MarketTests
{
    [Fact]
    public void Every_material_and_traded_good_has_a_price_and_bulk()
    {
        TradeCatalogue catalogue = TradeCatalogue.Standard;
        foreach (string material in TradeMaterial.All)
        {
            MaterialDefinition m = catalogue.Material(material);
            Assert.True(m != null && m.Price > 0 && m.Bulk > 0, $"material {material}");
        }
        foreach (GoodDefinition good in catalogue.Goods)
        {
            Assert.True(good.Price > 0 && good.Bulk > 0, $"good {good.Id}");
        }
        var items = Market.Items(catalogue).Select(i => i.Id).ToList();
        Assert.Contains("ore", items);
        Assert.Contains("metal_tools", items);
        Assert.DoesNotContain("ale", items);        // perishable
        Assert.DoesNotContain("jewellery", items);  // tier 3, later
    }

    [Fact]
    public void Value_follows_supply_against_demand()
    {
        var ore = Market.Items(TradeCatalogue.Standard).Single(i => i.Id == "ore");
        Assert.Equal(ore.Price * Market.MaxFactor, Market.Value(ore, 0f, 100f), 4);       // none, and needed
        Assert.Equal(ore.Price * 2f, Market.Value(ore, 50f, 100f), 4);                   // half of demand
        Assert.Equal(ore.Price, Market.Value(ore, 100f, 100f), 4);                       // supply meets demand
        Assert.Equal(ore.Price * Market.MinFactor, Market.Value(ore, 1000f, 100f), 4);   // plenty
        Assert.Equal(ore.Price * Market.MinFactor, Market.Value(ore, 10f, 0f), 4);       // has it, doesn't use it
        Assert.Equal(0f, Market.Value(ore, 0f, 0f));                                      // takes no part
    }

    [Fact]
    public void Dry_run_moves_ore_from_plenty_to_a_stalled_site_and_changes_nothing()
    {
        var previous = Debug.Sink;
        try
        {
            RaceManager race = World().First();
            Town capital = race.buildingManager.StartingTown;
            capital.constructionsInProgress.Clear();
            capital.Store.Ore = 5000;
            capital.Wealth = 0;
            capital.Store.BonusOre = 0;
            // A camp 8 tiles away with no ore and a stone house waiting for 300.
            var camp = new Town("Ashford", new Vector2Int(capital.Location.x + 8, capital.Location.y), 1);
            race.buildingManager.Expansion.Add(camp);
            camp.Wealth = 1000;
            camp.constructionsInProgress.Add(new Construction(new Building(BuildingCatalogue.Standard.Get("stone_house")), camp) { waitingForMaterials = true });

            var result = Market.Preview(new[] { race });

            var ore = result.Deals.Where(d => d.Item.Id == "ore").ToList();
            Assert.Contains(ore, d => d.Buyer == camp && d.Seller == capital && d.Amount > 0);
            Assert.DoesNotContain(ore, d => d.Buyer == capital);
            Market.Deal first = ore.First(d => d.Buyer == camp);
            // Paid more than the capital's own value and less than the camp's.
            Assert.True(first.Price > result.Before[(capital, first.Item)].value);
            Assert.True(first.Price < result.Before[(camp, first.Item)].value);
            Assert.True(first.SameRace);
            // A dry run: the stores are untouched.
            Assert.Equal(5000, capital.Store.Ore);
            Assert.Equal(0, camp.Store.Ore);
        }
        finally { Debug.Sink = previous; }
    }

    // ---- The market in the game (step 3): a race's own settlements ----

    // A race whose capital has its first people, no building sites and an empty store and purse.
    private static RaceManager Race()
    {
        RaceManager race = World().First();
        if (!race.hasSpawnedInitialCharacters) race.characterFunctions.SpawnInitialCharacters(race, race.timeCounter);
        Town capital = race.buildingManager.StartingTown;
        capital.constructionsInProgress.Clear();
        capital.Store.Food = capital.Store.Wood = capital.Store.BonusWood = capital.Store.Ore = capital.Store.BonusOre = 0;
        capital.Wealth = capital.WealthIncome = 0;
        return race;
    }

    private static Town Camp(RaceManager race, string name, int dx, int dy = 0)
    {
        Town capital = race.buildingManager.StartingTown;
        var camp = new Town(name, new Vector2Int(capital.Location.x + dx, capital.Location.y + dy), 1);
        race.buildingManager.Expansion.Add(camp);
        return camp;
    }

    // A building site waiting for its materials.
    private static void Site(Town town, string building = "stone_house") =>
        town.constructionsInProgress.Add(new Construction(new Building(BuildingCatalogue.Standard.Get(building)), town) { waitingForMaterials = true });

    private static int Ore(Town town) => BuildingMaterial.Stock(town.Store, BuildingMaterial.Ore);
    private static int Wood(Town town) => BuildingMaterial.Stock(town.Store, BuildingMaterial.Wood);

    // Days pass until every market carrier is home.
    private static void Carry(RaceManager race)
    {
        for (int day = 0; day < 1000 && race.market.Caravans.Count > 0; day++) Pass(race, 1);
    }

    private static void Pass(RaceManager race, int days)
    {
        for (int i = 0; i < days; i++)
        {
            race.timeCounter.totalDays++;
            Market.UpdateCaravans(race);
        }
    }

    [Fact]
    public void Goods_and_the_price_travel_with_the_carriers()
    {
        var previous = Debug.Sink;
        try
        {
            RaceManager race = Race();
            Town capital = race.buildingManager.StartingTown;
            capital.Store.Ore = 5000;
            Town camp = Camp(race, "Ashford", 8);
            camp.Wealth = 1000;
            Site(camp);

            Market.Run(race);

            // The capital (the larger) sends its own carriers with the ore; the camp has paid.
            Caravan caravan = Assert.Single(race.market.Caravans);
            Assert.True(caravan.SellerCarries);
            Assert.Equal(capital, caravan.Home);
            int people = Settlements.Census(race)[capital];
            Assert.InRange(caravan.Carriers.Count, 1, Math.Max(1, (int)(Market.CarrierShare * people)));
            Assert.All(caravan.Carriers, c => Assert.Contains(c, race.aliveCharacters.OnExpedition));
            Assert.StartsWith("Carrying", race.travel.Describe(caravan.Carriers[0]));
            int sent = 5000 - Ore(capital);
            Assert.True(sent > 0);
            Assert.True(sent * 0.5f <= caravan.Carriers.Count * Founding.Load(race, false), "no more than they can carry");
            Assert.Equal(0, Ore(camp));
            float paid = 1000 - camp.Wealth;
            Assert.True(paid > 0f);
            Assert.Equal(0f, capital.Wealth);
            Assert.Equal(paid, Wealth.Total(race) - camp.Wealth, 2);

            // The ore arrives after the walk; the price reaches the capital when they are home.
            Pass(race, caravan.ArriveDay - race.timeCounter.totalDays);
            Assert.Equal(sent, Ore(camp));
            Assert.Equal(0f, capital.Wealth);
            Assert.StartsWith("Bringing", race.travel.Describe(caravan.Carriers[0]));
            Carry(race);
            Assert.Equal(paid, capital.Wealth, 2);
            Assert.Empty(race.market.Caravans);
            Assert.DoesNotContain(caravan.Carriers[0], race.aliveCharacters.OnExpedition);
        }
        finally { Debug.Sink = previous; }
    }

    [Fact]
    public void A_buyer_larger_than_the_seller_fetches_the_goods_itself()
    {
        var previous = Debug.Sink;
        try
        {
            // Nobody lives at the granary, so the capital's own people go for the food.
            RaceManager race = Race();
            Town capital = race.buildingManager.StartingTown;
            capital.Wealth = 1000;
            Town granary = Camp(race, "Granary", 6);
            granary.Store.Food = 100000;

            Market.Run(race);

            Caravan caravan = Assert.Single(race.market.Caravans);
            Assert.False(caravan.SellerCarries);
            Assert.Equal(capital, caravan.Home);
            Assert.True(granary.Store.Food < 100000, "the food is set aside when they set out");
            Pass(race, caravan.ArriveDay - race.timeCounter.totalDays);
            Assert.True(granary.Wealth > 0f, "paid when the carriers get there");
            Assert.Equal(0, capital.Store.Food);
            Carry(race);
            Assert.Equal(100000 - granary.Store.Food, capital.Store.Food);
        }
        finally { Debug.Sink = previous; }
    }

    [Fact]
    public void Ore_goes_to_a_stalled_site_and_wealth_goes_back()
    {
        var previous = Debug.Sink;
        try
        {
            RaceManager race = Race();
            Town capital = race.buildingManager.StartingTown;
            capital.Store.Ore = 5000;
            Town camp = Camp(race, "Ashford", 8);
            camp.Wealth = 1000;
            Site(camp);

            Market.Run(race);
            Carry(race);

            int bought = Ore(camp);
            Assert.True(bought > 0);
            Assert.Equal(5000 - bought, Ore(capital));
            float paid = 1000 - camp.Wealth;
            Assert.True(paid > 0f);
            Assert.Equal(paid, capital.Wealth, 2);
            // Paid more than base price (the camp was desperate) but no more than 4x.
            Assert.InRange(paid / bought, 0.25f, 1f);
            var own = race.market.This.Own;
            Assert.Equal(bought, own["ore"].units, 1);
        }
        finally { Debug.Sink = previous; }
    }

    [Fact]
    public void A_settlement_sells_ore_it_uses_to_a_desperate_buyer_but_not_to_a_comfortable_one()
    {
        var previous = Debug.Sink;
        try
        {
            // The capital has just what its own stone house needs.
            RaceManager race = Race();
            Town capital = race.buildingManager.StartingTown;
            Site(capital);
            capital.Store.Ore = 300;
            // A camp with no ore at all for its stone house: desperate.
            Town desperate = Camp(race, "Ashford", 8);
            desperate.Wealth = 1000;
            Site(desperate);
            Market.Run(race);
            Carry(race);
            Assert.True(Ore(desperate) > 0, "the desperate camp buys");
            Assert.True(Ore(capital) > 0, "the capital keeps some for itself");

            // A camp nearly supplied: it would pay a little over base, not enough to beat the capital's own need.
            RaceManager again = Race();
            Town capital2 = again.buildingManager.StartingTown;
            Site(capital2);
            capital2.Store.Ore = 300;
            Town comfortable = Camp(again, "Bramford", 8);
            comfortable.Wealth = 1000;
            Site(comfortable);
            comfortable.Store.Ore = 250;
            Market.Run(again);
            Carry(again);
            Assert.Equal(250, Ore(comfortable));
            Assert.Equal(300, Ore(capital2));
        }
        finally { Debug.Sink = previous; }
    }

    [Fact]
    public void The_nearer_of_two_equal_sellers_sells_first()
    {
        var previous = Debug.Sink;
        try
        {
            RaceManager race = Race();
            Town capital = race.buildingManager.StartingTown;
            capital.Wealth = 1000;
            Site(capital);
            Town near = Camp(race, "Nearby", 5), far = Camp(race, "Faraway", -20);
            near.Store.Ore = far.Store.Ore = 2000;

            Market.Run(race);
            Carry(race);

            Assert.True(2000 - Ore(near) > 2000 - Ore(far));
            Assert.True(Ore(capital) > 0);
        }
        finally { Debug.Sink = previous; }
    }

    [Fact]
    public void A_poor_settlement_buys_only_what_it_can_pay_for()
    {
        var previous = Debug.Sink;
        try
        {
            RaceManager race = Race();
            Town capital = race.buildingManager.StartingTown;
            capital.Store.Ore = 5000;
            Town camp = Camp(race, "Ashford", 8);
            camp.Wealth = 10;
            Site(camp);

            Market.Run(race);
            Carry(race);

            Assert.True(Ore(camp) > 0);
            Assert.True(Ore(camp) < 40, $"bought {Ore(camp)}");   // 10 wealth at 0.25 or more a unit
            Assert.True(camp.Wealth >= 0f);
        }
        finally { Debug.Sink = previous; }
    }

    [Fact]
    public void A_hungry_settlement_buys_food_from_a_full_one()
    {
        var previous = Debug.Sink;
        try
        {
            RaceManager race = Race();
            Town capital = race.buildingManager.StartingTown;
            capital.Wealth = 1000;
            Town granary = Camp(race, "Granary", 6);
            granary.Store.Food = 100000;

            Market.Run(race);
            Carry(race);

            Assert.True(capital.Store.Food > 0);
            Assert.Equal(100000 - capital.Store.Food, granary.Store.Food);
            Assert.True(granary.Wealth > 0f);
        }
        finally { Debug.Sink = previous; }
    }

    [Fact]
    public void Roads_make_a_far_trade_happen_that_did_not_on_foot()
    {
        var previous = Debug.Sink;
        try
        {
            // The capital is half short of wood for a stone house (worth 2x to it); a camp 40 tiles off
            // has plenty. On foot, carrying wood 40 tiles costs more than the difference.
            RaceManager race = Race();
            Town capital = race.buildingManager.StartingTown;
            capital.Wealth = 1000;
            Site(capital);
            capital.Store.Wood = 50;
            Town camp = Camp(race, "Woodhall", 40);
            camp.Store.Wood = 20000;
            Market.Run(race);
            Carry(race);
            Assert.Equal(50, Wood(capital));

            // With Trails and both on the road, it is worth it.
            RaceManager again = Race();
            Town capital2 = again.buildingManager.StartingTown;
            capital2.Wealth = 1000;
            Site(capital2);
            capital2.Store.Wood = 50;
            Town camp2 = Camp(again, "Woodhall", 40);
            camp2.Store.Wood = 20000;
            again.technology.Learn(Roads.Tech, 0);
            capital2.OnRoad = camp2.OnRoad = true;
            Market.Run(again);
            Carry(again);
            Assert.True(Wood(capital2) > 50);
        }
        finally { Debug.Sink = previous; }
    }

    private static List<RaceManager> World()
    {
        Rng.InitState(1);
        Debug.Sink = (level, message) => { };
        var gameManager = TestWorld.LoadedGameManager();
        var races = new RaceSystem(gameManager, new TimeCounter());
        races.CreateRaces.CreateRacesStart();
        return races.RaceDataHolder.raceManagersList.Where(r => r.jobManager?.Jobs != null).ToList();
    }
}
