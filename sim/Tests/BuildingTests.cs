using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RaceProgression.Compat;
using Xunit;

// Workplaces and civic buildings (see docs/BUILDINGS.md).
public class BuildingTests
{
    private const double Frame = 1.0 / 60;
    private static readonly BuildingCatalogue Catalogue = BuildingCatalogue.Standard;

    [Fact]
    public void Every_trade_has_a_workplace_it_can_build_as_soon_as_it_opens()
    {
        foreach (TradeDefinition trade in TradeCatalogue.Standard.Trades)
        {
            var known = new HashSet<string>(trade.Requires.Concat(trade.RequiresAny));
            // The first workplace needs nothing the trade itself doesn't.
            Assert.Contains(Catalogue.WorkplacesOf(trade.Id), b => b.AllRequirements.All(known.Contains));
        }
        // The blacksmith comes with iron, and holds more smiths than the copper smithy.
        Assert.Equal("smith", Catalogue.Get("blacksmith").Trade);
        Assert.Contains("iron_working", Catalogue.Get("blacksmith").Requires);
        Assert.True(Catalogue.Get("blacksmith").Workers > Catalogue.Get("smithy").Workers);
        // Civic buildings start with a village or a camp, never at a tier that doesn't exist.
        Assert.All(Catalogue.Civic, b => Assert.InRange(b.MinTier, 1, Settlements.Tiers.Count));
    }

    [Fact]
    public void Catalogue_rejects_workplaces_without_workers_or_a_known_trade_and_unknown_effects()
    {
        string Wrap(string building) => "{ \"materials\": [\"wood\"], \"buildings\": [ { \"id\": \"mud_hut\", \"category\": \"Housing\", \"capacity\": 6, \"labour\": 10 }, " + building + " ] }";
        var tree = TechnologyTree.Standard;
        var trades = TradeCatalogue.Standard;
        Assert.Throws<InvalidDataException>(() => BuildingCatalogue.Parse(Wrap("{ \"id\": \"x\", \"category\": \"Workplace\", \"trade\": \"smith\", \"labour\": 10 }"), tree));
        Assert.Throws<InvalidDataException>(() => BuildingCatalogue.Parse(Wrap("{ \"id\": \"x\", \"category\": \"Workplace\", \"trade\": \"nope\", \"workers\": 2, \"labour\": 10 }"), tree, trades));
        Assert.Throws<InvalidDataException>(() => BuildingCatalogue.Parse(Wrap("{ \"id\": \"x\", \"category\": \"Civic\", \"labour\": 10, \"effects\": { \"luck\": 1 } }"), tree));
        Assert.Throws<InvalidDataException>(() => BuildingCatalogue.Parse(Wrap("{ \"id\": \"x\", \"category\": \"Civic\", \"labour\": 10, \"minTier\": 9 }"), tree));
        Assert.Throws<InvalidDataException>(() => BuildingCatalogue.Parse(Wrap("{ \"id\": \"x\", \"category\": \"Barn\", \"labour\": 10 }"), tree));
        // With the trades given, a trade with nowhere to work is an error.
        Assert.Throws<InvalidDataException>(() => BuildingCatalogue.Parse(Wrap("{ \"id\": \"x\", \"category\": \"Workplace\", \"trade\": \"smith\", \"workers\": 2, \"labour\": 10 }"), tree, trades));
    }

    [Trait("Category", "Simulation")]
    [Fact]
    public void Over_a_century_trades_work_only_in_their_buildings_and_settlements_raise_civic_ones()
    {
        var previous = Debug.Sink;
        try
        {
            Rng.InitState(1);
            Debug.Sink = (level, message) => { };
            var gameManager = TestWorld.LoadedGameManager();
            var clock = new TimeCounter();
            var system = new RaceSystem(gameManager, clock);
            system.CreateRaces.CreateRacesStart();
            var races = system.RaceDataHolder.raceManagersList.Where(r => r.jobManager?.Jobs != null).ToList();
            clock.Update(true, Frame);

            while (clock.totalDays < 120 * clock.daysInYear)
            {
                clock.Update(false, Frame);
                if (clock.totalDays % (10 * clock.daysInYear) != 0) continue;
                // No trade ever has more workers than its buildings hold.
                foreach (RaceManager race in races)
                {
                    foreach (TradeDefinition trade in race.trades.Catalogue.Trades)
                    {
                        Assert.True(race.trades.Workers(trade) <= race.works.Room(trade.Id),
                            $"{race.raceProperties.RaceName}: {race.trades.Workers(trade)} {trade.Id} for room {race.works.Room(trade.Id)}");
                    }
                }
            }

            var works = races.SelectMany(r => r.buildingManager.AllTowns).SelectMany(t => t.Works).Select(b => b.Definition.Id).ToHashSet();
            // Primal and tribal trades get their first buildings.
            // Storytellers gather at a fire circle, or a clan longhouse once the race knows Kinship.
            Assert.True(works.Contains("fire_circle") || works.Contains("longhouse"), "no building for storytellers");
            Assert.Contains("knapping_floor", works);
            Assert.Contains("herbalists_hut", works);
            Assert.Contains("spirit_shrine", works);
            // The trades that have room have workers in it.
            Assert.Contains(races, r => r.trades.Workers("storyteller") > 0 && r.works.Room("storyteller") > 0);

            foreach (RaceManager race in races)
            {
                foreach (Town town in race.buildingManager.AllTowns)
                {
                    foreach (Building b in town.Works.Where(b => b.Function == Building.BuildingFunction.Civic))
                    {
                        // One of each civic building to a settlement, and only once the race knows how.
                        Assert.Equal(1, town.Works.Count(w => w.Definition == b.Definition));
                        Assert.True(Catalogue.Unlocked(b.Definition, race.technology), $"{b.Definition.Name} in {Settlements.Describe(town)}");
                    }
                }
                // Buildings with effects count towards the race's modifiers.
                if (race.buildingManager.AllTowns.Any(t => t.Has("spirit_shrine")))
                    Assert.True(race.works.Modifier(TechEffect.BirthRate) > 0f, race.raceProperties.RaceName);
            }
        }
        finally { Debug.Sink = previous; }
    }
}
