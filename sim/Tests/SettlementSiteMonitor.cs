using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using RaceProgression.Compat;
using Xunit;
using Xunit.Abstractions;
using static MapData;

// Diagnostic: where races found their settlements. For every race: its land preference, each
// settlement's tile and the terrain of the land in walking reach of it, and the same mix for the
// whole explored map (what it could have picked from). Writes
// race-progression/diagnostics/settlement-sites-seed<N>.txt.
// Run with: dotnet test Tests -c Release --filter SettlementSiteMonitor --logger "console;verbosity=detailed"
// Settings (environment variables, optional): SITES_YEARS=150
[Trait("Category", "Diagnostic")]
public class SettlementSiteMonitor
{
    private const double Frame = 1.0 / 60;
    private readonly ITestOutputHelper output;

    public SettlementSiteMonitor(ITestOutputHelper output) => this.output = output;

    // Terrain groups, in report order.
    private static readonly (string name, Blocktype[] types)[] Groups =
    {
        ("flat", new[] { Blocktype.Land, Blocktype.Lowland }),
        ("hill", new[] { Blocktype.Hill, Blocktype.Highland }),
        ("mountain", new[] { Blocktype.Mountain, Blocktype.Peak }),
        ("dry", new[] { Blocktype.DryLand, Blocktype.Sand }),
        ("swamp", new[] { Blocktype.Swamp, Blocktype.Swamplowland }),
    };

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Monitor_SettlementSites(int seed)
    {
        int years = int.TryParse(Environment.GetEnvironmentVariable("SITES_YEARS"), out int y) ? y : 150;

        Rng.InitState(seed);
        var previousSink = Debug.Sink;
        Debug.Sink = (level, message) => { };
        try
        {
            var gameManager = TestWorld.LoadedGameManager();
            var clock = new TimeCounter();
            var races = new RaceSystem(gameManager, clock);
            races.CreateRaces.CreateRacesStart();
            clock.Update(true, Frame);
            while (clock.totalDays < years * clock.daysInYear) clock.Update(false, Frame);

            var map = gameManager.globalMap;
            var sb = new StringBuilder($"Settlement sites, seed {seed}, year {years}\n");
            sb.Append("Terrain shares are of land tiles (water left out). reach = tiles in walking reach of the settlement.\n");
            var totals = new Dictionary<string, (Dictionary<string, int> picked, Dictionary<string, int> known, int towns)>();
            foreach (RaceManager race in races.RaceDataHolder.raceManagersList.Where(r => r.hasSpawnedInitialCharacters))
            {
                var towns = race.buildingManager.AllTowns;
                int reach = JobManager.Reach(race);
                string pref = race.raceProperties.LandPreference.ToString();
                sb.Append($"\n{race.raceProperties.RaceName} (prefers {pref}), {race.aliveCharacters.Characters.Count} alive, {towns.Count} settlements, reach {reach}\n");

                var known = Mix(race.explorationManager.accessibleBlocks.ExploredBlocks.Select(c => map.TryGetValue(c, out Block b) ? b : null));
                sb.Append($"  explored land      {Format(known)}\n");
                var allPicked = new Dictionary<string, int>();
                foreach (Town town in towns)
                {
                    map.TryGetValue(new GenericCoordinate(town.Location.x, town.Location.y), out Block centre);
                    var around = Mix(Around(map, town.Location.x, town.Location.y, reach));
                    foreach (var (k, v) in around) allPicked[k] = allPicked.GetValueOrDefault(k) + v;
                    string water = centre != null && (centre.isRiver || centre.isCoast || centre.isLake) ? " water" : "";
                    sb.Append($"  {town.Name,-14} {centre?.blockType.ToString() ?? "?",-12}{water,-6} Y{town.FoundedYear,-4} {town.FoundedFor ?? "first",-8} reach {Format(around)}\n");
                    if (town.FoundingStory != null) sb.Append($"      {town.FoundingStory}\n");
                }
                sb.Append($"  all settlements    {Format(allPicked)}\n");

                if (!totals.ContainsKey(pref)) totals[pref] = (new Dictionary<string, int>(), new Dictionary<string, int>(), 0);
                var t = totals[pref];
                foreach (var (k, v) in allPicked) t.picked[k] = t.picked.GetValueOrDefault(k) + v;
                foreach (var (k, v) in known) t.known[k] = t.known.GetValueOrDefault(k) + v;
                totals[pref] = (t.picked, t.known, t.towns + towns.Count);
            }

            sb.Append("\nBy preference: land in reach of settlements vs explored land\n");
            foreach (var (pref, t) in totals.OrderBy(kv => kv.Key))
            {
                sb.Append($"  {pref,-9} {t.towns,3} settlements  reach {Format(t.picked)}\n");
                sb.Append($"  {"",-9} {"",3}               known {Format(t.known)}\n");
            }

            string report = sb.ToString();
            string dir = Path.GetFullPath(Path.Combine(TestWorld.DataDirectory, "..", "..", "diagnostics"));
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, $"settlement-sites-seed{seed}.txt"), report);
            output.WriteLine(report);
            Assert.NotEmpty(totals);
        }
        finally
        {
            Debug.Sink = previousSink;
        }
    }

    private static IEnumerable<Block> Around(Dictionary<GenericCoordinate, Block> map, int cx, int cy, int reach)
    {
        for (int dx = -reach; dx <= reach; dx++)
        {
            int span = reach - Math.Abs(dx);
            for (int dy = -span; dy <= span; dy++)
            {
                if (map.TryGetValue(new GenericCoordinate(cx + dx, cy + dy), out Block b)) yield return b;
            }
        }
    }

    private static Dictionary<string, int> Mix(IEnumerable<Block> blocks)
    {
        var mix = new Dictionary<string, int>();
        foreach (Block b in blocks)
        {
            if (b == null || b.isOcean || b.isLake || b.blockType is Blocktype.Water or Blocktype.Shallowwater or Blocktype.Deepwater) continue;
            string group = Groups.FirstOrDefault(g => g.types.Contains(b.blockType)).name ?? "other";
            mix[group] = mix.GetValueOrDefault(group) + 1;
        }
        return mix;
    }

    private static string Format(Dictionary<string, int> mix)
    {
        int all = mix.Values.Sum();
        if (all == 0) return "(no land)";
        return string.Join("  ", Groups.Select(g => g.name).Append("other")
            .Where(n => mix.ContainsKey(n))
            .Select(n => $"{n} {100.0 * mix[n] / all:0}%"));
    }
}
