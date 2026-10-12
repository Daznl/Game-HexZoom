using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using RaceProgression.Compat;
using Xunit;
using Xunit.Abstractions;

// Diagnostic: resources and settlements over time (see docs/RESOURCES_PLAN.md). Every RES_EVERY
// years, all races together: people, settlements, settlements by why they were founded, hungry
// settlements, wood and ore brought in a day and in store, and woodcutters and miners. At the
// end, the same per race. Writes race-progression/diagnostics/resources-seed<N>.txt.
// Run with: dotnet test Tests -c Release --filter ResourceMonitor --logger "console;verbosity=detailed"
// Settings (environment variables, optional): RES_SEED=1 RES_YEARS=150 RES_EVERY=10
// RES_WORLD=<path to a generated world .json> (default: the bundled test world)
[Trait("Category", "Diagnostic")]
public class ResourceMonitor
{
    private const double Frame = 1.0 / 60;
    private readonly ITestOutputHelper output;

    public ResourceMonitor(ITestOutputHelper output) => this.output = output;

    // Town.FoundedFor (ExplorationManager.Reason); "first" for a race's first settlement.
    private static readonly string[] Reasons = { "first", "land", "crowding", "ore", "wood", "luxury" };

    private static bool Wood(GameResource r) => r is GameResource.MainWood or GameResource.BonusWood;
    private static bool Ore(GameResource r) => r is GameResource.MainOre or GameResource.BonusOre;

    private static string Row(string label, IReadOnlyCollection<RaceManager> races)
    {
        int people = 0, hungry = 0, woodIn = 0, oreIn = 0, wood = 0, ore = 0, cutters = 0, miners = 0;
        var why = Reasons.ToDictionary(r => r, r => 0);
        int towns = 0;
        var stocks = new HashSet<TileStock>();
        foreach (RaceManager race in races)
        {
            var census = Settlements.Census(race);
            people += census.Values.Sum();
            foreach (Town t in race.buildingManager.AllTowns)
            {
                towns++;
                string reason = t.FoundedFor ?? "first";
                why[why.ContainsKey(reason) ? reason : "first"]++;
                if (t.FoodState.UnfedFraction > 0f) hungry++;
                woodIn += t.Store.WoodProductionRate + t.Store.BonusWoodProductionRate;
                oreIn += t.Store.OreProductionRate + t.Store.BonusOreProductionRate;
                wood += BuildingMaterial.Stock(t.Store, BuildingMaterial.Wood);
                ore += BuildingMaterial.Stock(t.Store, BuildingMaterial.Ore);
            }
            cutters += race.jobManager.activeJobs.Count(j => Wood(j.ResourceType));
            miners += race.jobManager.activeJobs.Count(j => Ore(j.ResourceType));
            // The land its jobs work (each tile once).
            foreach (TileStock st in race.jobManager.Jobs.Where(j => j.Stock != null).Select(j => j.Stock)) stocks.Add(st);
        }
        float Share(Func<TileStock, float> now, Func<TileStock, float> full)
        {
            // Cleared land no longer counts as forest.
            var counted = stocks.Where(st => st.Forest != Forestry.Cleared).ToList();
            float f = counted.Sum(full);
            return f <= 0f ? 100f : 100f * counted.Sum(now) / f;
        }
        int spent = stocks.Count(st => st.OreFull > 0f && st.Ore <= 0f);
        int Forest(Forestry f) => stocks.Count(st => st.WoodFull > 0f && st.Forest == f);
        string reasons = string.Join(" ", Reasons.Select(r => $"{why[r],3}"));
        return $"{label,-12} | {people,7} | {towns,5} | {reasons} | {hungry,6} | {woodIn,6} {wood,8} | {oreIn,5} {ore,8} | {cutters,7} {miners,6} | "
               + $"{Share(st => st.Wood, st => st.WoodFull),5:0}% {Share(st => st.Ore, st => st.OreFull),4:0}% {spent,5} {Share(st => st.Game, st => st.GameFull),4:0}% {Share(st => st.Fish, st => st.FishFull),4:0}% | "
               + $"{Forest(Forestry.WorkedHard),4} {Forest(Forestry.Clearing),5} {Forest(Forestry.Cleared),7}\n";
    }

    private static string Header(string first) =>
        $"{first,-12} | people | towns | {string.Join(" ", Reasons.Select(r => r.Substring(0, 3)))} | hungry | wood/day  stored | ore/day stored | cutters miners | "
        + "left: wood   ore spent  game  fish | hard clear cleared\n";

    [Fact]
    public void Monitor_Resources()
    {
        int seed = int.TryParse(Environment.GetEnvironmentVariable("RES_SEED"), out int s) ? s : 1;
        int years = int.TryParse(Environment.GetEnvironmentVariable("RES_YEARS"), out int y) ? y : 150;
        int every = int.TryParse(Environment.GetEnvironmentVariable("RES_EVERY"), out int e) ? e : 10;
        Rng.InitState(seed);
        var previousSink = Debug.Sink;
        Debug.Sink = (level, message) => { };
        var sb = new StringBuilder($"Resources, seed {seed}, year {years}\n");
        try
        {
            string worldFile = Environment.GetEnvironmentVariable("RES_WORLD");
            GameManager gameManager;
            if (string.IsNullOrEmpty(worldFile)) gameManager = TestWorld.LoadedGameManager();
            else
            {
                gameManager = TestWorld.CreateGameManager();
                gameManager.LoadWorld(worldFile);
                gameManager.LoadMap();
                sb.Append($"world {Path.GetFileName(worldFile)}\n");
            }
            var clock = new TimeCounter();
            var system = new RaceSystem(gameManager, clock);
            system.CreateRaces.CreateRacesStart();
            List<RaceManager> Living() => system.RaceDataHolder.raceManagersList.Where(r => r.hasSpawnedInitialCharacters).ToList();

            sb.Append("\nAll races (settlements by why founded: first, farmland, crowding, ore, wood, rare stones):\n");
            sb.Append(Header("year"));
            clock.Update(true, Frame);
            int next = every;
            while (clock.totalDays < years * clock.daysInYear)
            {
                clock.Update(false, Frame);
                if (clock.totalDays < next * clock.daysInYear) continue;
                sb.Append(Row($"Y{next}", Living()));
                next += every;
            }

            sb.Append($"\nEach race at Y{years}:\n");
            sb.Append(Header("race"));
            foreach (RaceManager race in Living().OrderByDescending(r => r.aliveCharacters.Characters.Count))
                sb.Append(Row(race.raceProperties.RaceName, new[] { race }));
        }
        finally { Debug.Sink = previousSink; }

        string dir = Path.GetFullPath(Path.Combine(TestWorld.DataDirectory, "..", "..", "diagnostics"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, $"resources-seed{seed}.txt"), sb.ToString());
        output.WriteLine(sb.ToString());
    }
}
