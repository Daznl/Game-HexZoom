using System;
using System.IO;
using System.Linq;
using System.Text;
using RaceProgression.Compat;
using Xunit;
using Xunit.Abstractions;

// Diagnostic: each settlement's people, work and store over a run (see
// docs/SETTLEMENT_STORES_PLAN.md). Every STORES_EVERY years, for every race and settlement:
// people (homeless), idle, jobs open to them, food in store and the food outlook, hunger, wood,
// ore and building sites. Writes race-progression/diagnostics/settlement-stores-seed<N>.txt.
// Run with: dotnet test Tests -c Release --filter SettlementStoreMonitor --logger "console;verbosity=detailed"
// Settings (environment variables, optional): STORES_SEED=1 STORES_YEARS=100 STORES_EVERY=10
[Trait("Category", "Diagnostic")]
public class SettlementStoreMonitor
{
    private const double Frame = 1.0 / 60;
    private readonly ITestOutputHelper output;

    public SettlementStoreMonitor(ITestOutputHelper output) => this.output = output;

    private static int Env(string name, int fallback) => int.TryParse(Environment.GetEnvironmentVariable(name), out int v) ? v : fallback;

    [Fact]
    public void Monitor_SettlementStores()
    {
        int seed = Env("STORES_SEED", 1), years = Env("STORES_YEARS", 100), every = Math.Max(1, Env("STORES_EVERY", 10));

        Rng.InitState(seed);
        var previousSink = Debug.Sink;
        Debug.Sink = (level, message) => { };
        var sb = new StringBuilder($"Settlement stores, seed {seed}, every {every} years to Y{years}\n");
        sb.Append("people (homeless) | idle | open jobs (food) | food store / capacity | outlook | unfed | wood | ore | sites (waiting)\n");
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
                sb.Append($"\n=== Y{year} ===\n");
                foreach (RaceManager race in races.RaceDataHolder.raceManagersList.Where(r => r.hasSpawnedInitialCharacters))
                {
                    sb.Append($"{race.raceProperties.RaceName}: {race.aliveCharacters.Characters.Count} alive, {race.aliveCharacters.UnEmployed.Count} idle, " +
                              $"{race.aliveCharacters.Workers.Count} of working age\n");
                    foreach (Town town in race.buildingManager.AllTowns)
                    {
                        int people = Settlements.People(town, race);
                        int homeless = people - town.Residents;
                        int idle = race.aliveCharacters.UnEmployed.Count(c => Settlements.HomeOf(c, race) == town && !race.aliveCharacters.OnExpedition.Contains(c));
                        var open = race.jobManager.availableJobs.Where(j => JobManager.IsOpen(j, race) && JobManager.Fits(j, town)).ToList();
                        int openFood = open.Count(j => JobManager.IsFood(j.ResourceType));
                        var food = town.FoodState;
                        int sites = town.constructionsInProgress.Count, waiting = town.constructionsInProgress.Count(c => c.waitingForMaterials);
                        sb.Append($"  {town.Name,-14} {Settlements.Tier(town).Name,-8} {people,5} ({homeless,4}) | idle {idle,4} | open {open.Count,4} ({openFood,4}) | " +
                                  $"food {town.Store.Food,7}/{food.StorageCapacity,7:0} | outlook {food.FoodOutlook,4:0.00} | unfed {food.UnfedFraction,4:0.00} | " +
                                  $"wood {town.Store.Wood + town.Store.BonusWood,6} | ore {town.Store.Ore + town.Store.BonusOre,6} | sites {sites} ({waiting})\n");
                    }
                }
            }
        }
        finally { Debug.Sink = previousSink; }

        string dir = Path.GetFullPath(Path.Combine(TestWorld.DataDirectory, "..", "..", "diagnostics"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, $"settlement-stores-seed{seed}.txt"), sb.ToString());
        output.WriteLine(sb.ToString());
    }
}
