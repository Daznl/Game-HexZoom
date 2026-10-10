using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RaceProgression.Compat;
using Xunit;
using static MapData;

public class WorkTests
{
    private const double Frame = 1.0 / 60;
    private static readonly TradeCatalogue Catalogue = TradeCatalogue.Standard;

    [Fact]
    public void Catalogue_loads_with_known_technologies_goods_and_effects()
    {
        Assert.NotEmpty(Catalogue.Trades);
        Assert.NotEmpty(Catalogue.Goods);
        foreach (TradeDefinition t in Catalogue.Trades)
        {
            Assert.All(t.Requires.Concat(t.RequiresAny), id => Assert.NotNull(TechnologyTree.Standard.Get(id)));
            if (t.IsCraft) Assert.NotNull(Catalogue.Good(t.Makes));
            else Assert.True(t.Ratio > 0, t.Id);
            Assert.NotNull(t.Activity);
        }
        // Every good has someone to make it.
        Assert.All(Catalogue.Goods, g => Assert.NotEmpty(Catalogue.MakersOf(g)));
        // Ale is drunk at home, not shipped to other races.
        Assert.False(Catalogue.Good("ale").Traded);
        Assert.Equal("metal_tools", Catalogue.Good("tools").ReplacedBy);
    }

    [Fact]
    public void Catalogue_rejects_bad_data()
    {
        string Wrap(string trade) => "{ \"goods\": [ { \"id\": \"tools\", \"usedBy\": \"workers\", \"lifeMonths\": 12 } ], \"trades\": [ " + trade + " ] }";
        var tree = TechnologyTree.Standard;
        Assert.Throws<InvalidDataException>(() => TradeCatalogue.Parse(Wrap("{ \"id\": \"x\", \"kind\": \"craft\", \"titles\": [{\"name\":\"X\"}], \"makes\": \"tools\", \"perDay\": 1, \"requires\": [\"nope\"] }"), tree));
        Assert.Throws<InvalidDataException>(() => TradeCatalogue.Parse(Wrap("{ \"id\": \"x\", \"kind\": \"craft\", \"titles\": [{\"name\":\"X\"}], \"makes\": \"gold\", \"perDay\": 1 }"), tree));
        Assert.Throws<InvalidDataException>(() => TradeCatalogue.Parse(Wrap("{ \"id\": \"x\", \"kind\": \"craft\", \"titles\": [{\"name\":\"X\"}], \"makes\": \"tools\", \"perDay\": 1, \"inputs\": { \"gold\": 1 } }"), tree));
        Assert.Throws<InvalidDataException>(() => TradeCatalogue.Parse(Wrap("{ \"id\": \"x\", \"kind\": \"service\", \"titles\": [{\"name\":\"X\"}], \"ratio\": 0 }"), tree));
        Assert.Throws<InvalidDataException>(() => TradeCatalogue.Parse(Wrap("{ \"id\": \"x\", \"kind\": \"service\", \"titles\": [{\"name\":\"X\"}], \"ratio\": 10, \"effects\": { \"luck\": 1 } }"), tree));
        Assert.Throws<InvalidDataException>(() => TradeCatalogue.Parse(Wrap("{ \"id\": \"x\", \"kind\": \"service\", \"titles\": [{\"name\":\"X\"}], \"ratio\": 10, \"activity\": \"dancing\" }"), tree));
    }

    // The owner's example: a race starts taking in ore for weapons. A big pile sets off a boom of
    // smiths; once the pile is worked through, only the few the mines can keep busy remain. With
    // plenty of ore coming in, many smiths stay (as many as there is demand for).
    [Theory]
    [InlineData(150f, 1, 3)]     // little ore coming in: the boom ends with 1-3 smiths
    [InlineData(20000f, 30, 60)] // plenty: as many as the demand needs
    public void A_stockpile_sets_off_a_boom_that_settles_to_what_income_supports(float orePerMonth, int minAfter, int maxAfter)
    {
        const float orePerSmithDay = 3f, toolsPerSmithDay = 0.15f, need = 3000f, lifeMonths = 18f;
        float ore = 60000f, tools = 0f;
        int smiths = 0, peak = 0;
        for (int month = 0; month < 240; month++)
        {
            float bySupply = TradeManager.MonthlySupply(orePerMonth, ore) / (orePerSmithDay * 30);
            float byDemand = TradeManager.WantedPerMonth(need, tools, lifeMonths) / (toolsPerSmithDay * 30);
            smiths = TradeManager.StepTowards(smiths, (int)Math.Floor(Math.Min(bySupply, byDemand) + 0.5f));
            peak = Math.Max(peak, smiths);

            float worked = Math.Min(smiths, (ore + orePerMonth) / (orePerSmithDay * 30));
            ore += orePerMonth - worked * orePerSmithDay * 30;
            tools += worked * toolsPerSmithDay * 30 - Math.Min(tools, need) / lifeMonths;
        }
        Assert.InRange(smiths, minAfter, maxAfter);
        if (orePerMonth < 1000) Assert.True(peak >= 10 * smiths, $"no boom: peak {peak}, now {smiths}");
    }

    [Fact]
    public void Trades_step_towards_their_target()
    {
        Assert.Equal(2, TradeManager.StepTowards(0, 50));   // a new trade starts small
        Assert.Equal(17, TradeManager.StepTowards(10, 50)); // and grows by half (+2) a month
        Assert.Equal(12, TradeManager.StepTowards(10, 12));
        Assert.Equal(15, TradeManager.StepTowards(20, 0));  // shrinks by a quarter
        Assert.Equal(0, TradeManager.StepTowards(1, 0));    // at least one a month
    }

    // Runs the bundled world and checks the work every few years.
    [Trait("Category", "Simulation")]
    [Fact]
    public void Races_take_up_trades_and_fish_the_water()
    {
        Rng.InitState(1);
        var previousSink = Debug.Sink;
        Debug.Sink = (level, message) => { };
        try
        {
            var gameManager = TestWorld.LoadedGameManager();
            var clock = new TimeCounter();
            var races = new RaceSystem(gameManager, clock);
            races.CreateRaces.CreateRacesStart();
            var rms = races.RaceDataHolder.raceManagersList.Where(r => r.aliveCharacters != null).ToList();

            bool IsWaterAt(string jobName)
            {
                // Job names end "at (x, y)".
                string at = jobName[(jobName.LastIndexOf('(') + 1)..^1];
                var parts = at.Split(',');
                gameManager.globalMap.TryGetValue(new GenericCoordinate(int.Parse(parts[0]), int.Parse(parts[1].Trim())), out Block b);
                return b != null && (b.isOcean || b.isLake || b.blockType is Blocktype.Water or Blocktype.Shallowwater or Blocktype.Deepwater);
            }

            foreach (var rm in rms)
            {
                // Nobody farms the sea; the water is fished instead.
                Assert.DoesNotContain(rm.jobManager.Jobs, j => j.ResourceType == GameResource.MainFood && IsWaterAt(j.JobName));
                Assert.All(rm.jobManager.Jobs.Where(j => j.ResourceType == GameResource.Fish && j.RequiresTech == null), j => Assert.True(IsWaterAt(j.JobName), j.JobName));
            }

            // The best tool coverage each race had at the checks from year 100 (a famine can take
            // every hand to the fields for a while, so one moment says little).
            var bestTools = new System.Collections.Generic.Dictionary<RaceManager, float>();
            clock.OnYearIncremented += () =>
            {
                if (clock.currentYear % 10 != 0) return;
                foreach (var rm in rms.Where(r => r.hasSpawnedInitialCharacters))
                {
                    if (clock.currentYear >= 100)
                    {
                        float tools = rm.trades.Coverage.GetValueOrDefault("tools") + rm.trades.Coverage.GetValueOrDefault("metal_tools");
                        bestTools[rm] = System.Math.Max(bestTools.GetValueOrDefault(rm), tools);
                    }
                    // Every trade job the race holds is one of its jobs, and only for trades it knows.
                    var tradeJobs = rm.jobManager.Jobs.Where(j => j.Trade != null).ToList();
                    Assert.All(tradeJobs, j => Assert.True(j.Trade.Unlocked(rm.technology) || j.AssignedCharacter == null || rm.trades.Targets[j.Trade.Id] < rm.trades.OpenJobs(j.Trade), j.Trade.Id));
                    Assert.All(tradeJobs, j => Assert.Equal(j.Trade.IsCraft ? GameResource.Craft : GameResource.Service, j.ResourceType));
                    // Goods and coverage stay sane.
                    Assert.All(rm.trades.Coverage.Values, c => Assert.InRange(c, 0f, 1f));
                    Assert.All(Catalogue.Goods, g => Assert.True(rm.trades.GoodStock(g.Id) >= 0));
                    Assert.True(rm.resourceManager.resourceStruct.Wood >= 0 && rm.resourceManager.resourceStruct.Ore >= 0);
                }
            };

            clock.Update(true, Frame);
            while (clock.totalDays < 150 * clock.daysInYear) clock.Update(false, Frame);

            var grown = rms.Where(r => r.aliveCharacters.Characters.Count >= 100).ToList();
            Assert.NotEmpty(grown);
            int checkedRaces = 0;
            var toolless = new List<string>();
            int toolRaces = 0;
            foreach (var rm in grown)
            {
                string name = rm.raceProperties.RaceName;
                // Food comes first: a race whose every worker produces food has no hands for trades.
                if (rm.jobManager.activeJobs.All(j => JobManager.IsFood(j.ResourceType))) continue;
                checkedRaces++;
                // A race that knows herbs takes up herbalists.
                if (rm.technology.Knows("herbalism")) Assert.True(rm.trades.PeakWorkers.GetValueOrDefault("healer") > 0, name + " never had healers");
                // Has taken up trades (a newly founded farming camp can draw everyone to the fields for a while).
                Assert.True(rm.trades.PeakWorkers.Values.Sum() > 0, name + " never had trades");
                if (rm.technology.Knows("stone_tools"))
                {
                    toolRaces++;
                    if (bestTools.GetValueOrDefault(rm) <= 0.5f) toolless.Add(name);
                }
            }
            Assert.True(checkedRaces > 0, "every grown race is busy producing food");
            // Most races that know stone tools keep their workers in them. Not every one: which races
            // grow and how is chaotic, and one that lives by fishing alone can go without for a
            // while (see the handoff), so a single race says little about the rule.
            Assert.True(toolless.Count * 3 <= toolRaces, $"{toolless.Count} of {toolRaces} races lack tools: {string.Join(", ", toolless)}");
            // Somebody herds or fishes.
            Assert.Contains(rms, r => r.jobManager.activeJobs.Any(j => j.ResourceType == GameResource.Fish));
            Assert.Contains(rms, r => r.jobManager.activeJobs.Any(j => j.ResourceType == GameResource.Herd));

            // Races trade goods, and every good sold is a good bought.
            float exported = rms.Sum(r => r.trades.Exported), imported = rms.Sum(r => r.trades.Imported);
            Assert.True(exported > 0, "no race sold anything");
            Assert.Equal(exported, imported, exported * 1e-4f);
            // Metal tools take over from stone where they are made.
            foreach (var rm in rms.Where(r => r.trades.Coverage.GetValueOrDefault("metal_tools") > 0.9f))
            {
                Assert.True(rm.trades.Coverage.GetValueOrDefault("tools") < 0.2f, rm.raceProperties.RaceName + " still uses stone tools");
            }
        }
        finally
        {
            Debug.Sink = previousSink;
        }
    }
}
