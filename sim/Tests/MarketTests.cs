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
