using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using RaceProgression.Compat;
using Xunit;
using Xunit.Abstractions;

// Diagnostic: what the market would do (see docs/WEALTH.md, step 0). Every MARKET_EVERY years it
// runs one month of the market as a dry run (Market.Preview, nothing changes) and writes, per race:
// each settlement's people and the items it is short of (value 2x base or more) or has to spare
// (stock it values at the floor); the trades that would happen (who buys what from whom, how much,
// at what price, paid from its purse); what buyers still lacked afterwards, and why; and its purses
// and income from people (to check the scale of prices).
// Writes race-progression/diagnostics/market-seed<N>.txt.
// Run with: dotnet test Tests -c Release --filter MarketMonitor --logger "console;verbosity=detailed"
// Settings (environment variables, optional): MARKET_SEED=1 MARKET_YEARS=100 MARKET_EVERY=25
// MARKET_MONTHS=24 (months of the frozen economy each dry run covers; see Market.Preview)
// MARKET_WEALTH=0.5 (income per person a month, to try other levels; see Wealth.PerPerson)
[Trait("Category", "Diagnostic")]
public class MarketMonitor
{
    private const double Frame = 1.0 / 60;
    private readonly ITestOutputHelper output;

    public MarketMonitor(ITestOutputHelper output) => this.output = output;

    private static int Env(string name, int fallback) => int.TryParse(Environment.GetEnvironmentVariable(name), out int v) ? v : fallback;

    [Fact]
    public void Monitor_Market()
    {
        int seed = Env("MARKET_SEED", 1), years = Env("MARKET_YEARS", 100), every = Math.Max(1, Env("MARKET_EVERY", 25)), months = Math.Max(1, Env("MARKET_MONTHS", 24));

        float wealthBefore = Wealth.PerPerson;
        if (float.TryParse(Environment.GetEnvironmentVariable("MARKET_WEALTH"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float perPerson))
        {
            Wealth.PerPerson = perPerson;
        }
        Rng.InitState(seed);
        var previousSink = Debug.Sink;
        Debug.Sink = (level, message) => { };
        var sb = new StringBuilder($"Market dry run, seed {seed}, one month every {every} years to Y{years}\n");
        sb.Append("Values are x base price. short = worth 2x or more to it; spare = stock it values at the floor.\n");
        try
        {
            var gameManager = TestWorld.LoadedGameManager();
            var clock = new TimeCounter();
            var races = new RaceSystem(gameManager, clock);
            races.CreateRaces.CreateRacesStart();
            clock.Update(true, Frame);
            for (int year = every; year <= years; year += every)
            {
                while (clock.totalDays < year * clock.daysInYear) clock.Update(false, Frame);
                var alive = races.RaceDataHolder.raceManagersList.Where(r => r.hasSpawnedInitialCharacters && r.aliveCharacters.Characters.Count > 0).ToList();
                Market.Result result = Market.Preview(alive, months);
                sb.Append($"\n=== Y{year} ===\n");
                float income = alive.Sum(r => r.buildingManager.AllTowns.Sum(t => t.WealthIncome));
                sb.Append($"Paid a month over {months} months (own settlements + between races; buyers out of money), against {income:0} income from people:\n");
                for (int m = 0; m < result.Months.Count; m++)
                {
                    if (m < 3 || (m + 1) % 6 == 0 || m == result.Months.Count - 1)
                    {
                        var (own, between, cantPay) = result.Months[m];
                        sb.Append($"  month {m + 1,2}: {own,8:0} + {between,8:0} = {(own + between) / Math.Max(1f, income),5:0.00}x income; {cantPay} out of money\n");
                    }
                }
                sb.Append($"The trades below are month {months}'s.\n");
                foreach (RaceManager race in alive) Write(sb, race, result);
            }
        }
        finally { Debug.Sink = previousSink; Wealth.PerPerson = wealthBefore; }

        string dir = Path.GetFullPath(Path.Combine(TestWorld.DataDirectory, "..", "..", "diagnostics"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, $"market-seed{seed}.txt"), sb.ToString());
        output.WriteLine(sb.ToString());
    }

    private static string Name(RaceManager race) => race.raceProperties.RaceName;

    private static void Write(StringBuilder sb, RaceManager race, Market.Result result)
    {
        var towns = race.buildingManager.AllTowns;
        var census = Settlements.Census(race);
        int people = census.Values.Sum();
        var bought = result.Deals.Where(d => d.BuyerRace == race).ToList();
        var sold = result.Deals.Where(d => d.SellerRace == race).ToList();
        float spent = bought.Sum(d => d.Paid);
        sb.Append($"\n{Name(race)}: {people} people in {towns.Count} settlements. Would buy for {spent:0.0} " +
                  $"(own {bought.Where(d => d.SameRace).Sum(d => d.Paid):0.0}, other races {bought.Where(d => !d.SameRace).Sum(d => d.Paid):0.0}), " +
                  $"sell to other races for {sold.Where(d => !d.SameRace).Sum(d => d.Paid):0.0}; " +
                  $"purses {Wealth.Total(race):0}, income from people {towns.Sum(t => t.WealthIncome):0.0} a month\n");
        // What its settlements bring in and use a month, at base prices, per person (the size of its economy).
        var standings = towns.SelectMany(t => result.Items.Where(i => result.Before.ContainsKey((t, i))).Select(i => (item: i, s: result.Before[(t, i)].standing))).ToList();
        float made = standings.Sum(x => x.s.Income * x.item.Price), used = standings.Sum(x => x.s.Use * x.item.Price);
        float madeFood = standings.Where(x => x.item.IsFood).Sum(x => x.s.Income * x.item.Price);
        float madeGoods = standings.Where(x => x.item.Good != null).Sum(x => x.s.Income * x.item.Price);
        int perPerson = Math.Max(1, people);
        sb.Append($"  A month at base prices, per person: brings in {made / perPerson:0.00} (food {madeFood / perPerson:0.00}, goods {madeGoods / perPerson:0.00}), " +
                  $"uses {used / perPerson:0.00}\n");
        var met = race.technology?.Contacts.Where(c => c.aliveCharacters?.Characters.Count > 0).OrderBy(c => c.InstanceId).ToList() ?? new List<RaceManager>();
        string trading = string.Join(", ", met.Where(c => Market.RaceReach(race, c) > 0f).Select(c => $"{Name(c)} {Market.RaceReach(race, c):0.00}"));
        sb.Append($"  Met: {(met.Count > 0 ? string.Join(", ", met.Select(Name)) : "nobody")}; own merchants' reach {race.trades.TradeReach():0.00}; " +
                  $"trades with: {(trading.Length > 0 ? trading : "nobody")}\n");

        foreach (Town town in towns)
        {
            var shortOf = new List<string>();
            var spare = new List<string>();
            foreach (Market.Item item in result.Items)
            {
                if (!result.Before.TryGetValue((town, item), out var before)) continue;
                float factor = before.value / item.Price;
                if (factor >= 2f) shortOf.Add($"{item.Id} {factor:0.0}x ({before.standing.Supply:0}/{before.standing.Demand:0})");
                else if (before.value > 0f && factor <= Market.MinFactor + 0.001f && before.standing.Stock >= 1f) spare.Add($"{item.Id} {before.standing.Stock:0}");
            }
            sb.Append($"  {town.Name,-14} {census.GetValueOrDefault(town),5} people, purse {town.Wealth,7:0} (+{town.WealthIncome:0}) | short: {(shortOf.Count > 0 ? string.Join(", ", shortOf) : "-")}\n");
            sb.Append($"  {"",-14} {"",5}                             | spare: {(spare.Count > 0 ? string.Join(", ", spare) : "-")}\n");
        }

        if (bought.Count > 0)
        {
            sb.Append("  Would buy:\n");
            foreach (var d in bought.OrderBy(d => d.Item.Id).ThenByDescending(d => d.Paid))
            {
                string from = d.SameRace ? d.Seller.Name : $"{d.Seller.Name} ({Name(d.SellerRace)})";
                sb.Append($"    {d.Buyer.Name,-14} <- {from,-24} {d.Amount,7:0} {d.Item.Id,-12} at {d.Price / d.Item.Price,4:0.00}x = {d.Paid,7:0.0} ({d.Distance:0} tiles)\n");
            }
        }
        var lacking = result.Short.Where(s => s.Race == race).ToList();
        if (lacking.Count > 0)
        {
            sb.Append("  Still short after the market:\n");
            // Goods nobody in reach has: one line per settlement.
            foreach (var group in lacking.Where(s => s.Reason == "nobody has any").GroupBy(s => s.Town))
            {
                sb.Append($"    {group.Key.Name,-14} nobody in reach has any: {string.Join(", ", group.Select(s => $"{s.Item.Id} {s.Value / s.Item.Price:0.0}x"))}\n");
            }
            foreach (var s in lacking.Where(s => s.Reason != "nobody has any").OrderBy(s => s.Item.Id).ThenByDescending(s => s.Value / s.Item.Price))
            {
                sb.Append($"    {s.Town.Name,-14} {s.Item.Id,-12} {s.Value / s.Item.Price,4:0.0}x, lacks {s.Missing,7:0}: {s.Reason}\n");
            }
        }
    }
}
