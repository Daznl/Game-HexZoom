using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using RaceProgression.Compat;
using Xunit;
using Xunit.Abstractions;
using static MapData;

// Diagnostic: races on islands. For every race, its home landmass (land tiles joined to its spawn
// over land), how far over water the nearest other land is, and after ISLAND_YEARS: when it learned
// Rafts and Sailing, its settlements, known land, scouting trips and races met. Writes
// race-progression/diagnostics/islands-seed<N>.txt.
// Run with: dotnet test Tests -c Release --filter IslandMonitor --logger "console;verbosity=detailed"
// Settings (environment variables, optional): ISLAND_SEED=1 ISLAND_YEARS=150
// ISLAND_WORLD=<path to a generated world .json> (default: the bundled test world)
[Trait("Category", "Diagnostic")]
public class IslandMonitor
{
    private const double Frame = 1.0 / 60;
    private readonly ITestOutputHelper output;

    public IslandMonitor(ITestOutputHelper output) => this.output = output;

    private static readonly (int dx, int dy)[] Steps = { (1, 0), (-1, 0), (0, 1), (0, -1) };

    // Land tiles joined to (x, y) over land.
    public static HashSet<(int x, int y)> Landmass(Dictionary<GenericCoordinate, Block> map, int x, int y)
    {
        var seen = new HashSet<(int, int)>();
        var queue = new Queue<(int x, int y)>();
        queue.Enqueue((x, y));
        seen.Add((x, y));
        while (queue.Count > 0)
        {
            var (cx, cy) = queue.Dequeue();
            foreach (var (dx, dy) in Steps)
            {
                var n = (cx + dx, cy + dy);
                if (seen.Contains(n)) continue;
                if (!map.TryGetValue(new GenericCoordinate(n.Item1, n.Item2), out Block b) || ExpeditionManager.IsWater(b)) continue;
                seen.Add(n);
                queue.Enqueue(n);
            }
        }
        return seen;
    }

    // Tiles of water to cross from the landmass to the nearest other land (-1: none).
    public static int WaterToOtherLand(Dictionary<GenericCoordinate, Block> map, HashSet<(int x, int y)> land, bool raftsOnly = false)
    {
        var dist = new Dictionary<(int, int), int>();
        var queue = new Queue<(int x, int y)>();
        foreach (var t in land) { dist[t] = 0; queue.Enqueue(t); }
        while (queue.Count > 0)
        {
            var c = queue.Dequeue();
            foreach (var (dx, dy) in Steps)
            {
                var n = (c.x + dx, c.y + dy);
                if (dist.ContainsKey(n) || !map.TryGetValue(new GenericCoordinate(n.Item1, n.Item2), out Block b)) continue;
                if (!ExpeditionManager.IsWater(b)) return dist[c];
                if (raftsOnly && !(b.isLake || b.blockType == Blocktype.Shallowwater)) continue;
                dist[n] = dist[c] + 1;
                queue.Enqueue(n);
            }
        }
        return -1;
    }

    [Fact]
    public void Monitor_Islands()
    {
        int seed = int.TryParse(Environment.GetEnvironmentVariable("ISLAND_SEED"), out int s) ? s : 1;
        int years = int.TryParse(Environment.GetEnvironmentVariable("ISLAND_YEARS"), out int y) ? y : 150;
        Rng.InitState(seed);
        var previousSink = Debug.Sink;
        Debug.Sink = (level, message) => { };
        var sb = new StringBuilder($"Islands, seed {seed}, year {years}\n");
        try
        {
            string worldFile = Environment.GetEnvironmentVariable("ISLAND_WORLD");
            GameManager gameManager;
            if (string.IsNullOrEmpty(worldFile)) gameManager = TestWorld.LoadedGameManager();
            else
            {
                gameManager = TestWorld.CreateGameManager();
                gameManager.LoadWorld(worldFile);
                gameManager.LoadMap();
                sb.Append($"world {Path.GetFileName(worldFile)}\n");
            }
            var map = gameManager.globalMap;
            var clock = new TimeCounter();
            var races = new RaceSystem(gameManager, clock);
            races.CreateRaces.CreateRacesStart();
            var homes = races.RaceDataHolder.raceManagersList.Where(r => r.spawnPoint != null)
                .ToDictionary(r => r, r => Landmass(map, r.spawnPoint.x, r.spawnPoint.y));
            var learned = new Dictionary<(RaceManager, string), int>();
            clock.Update(true, Frame);
            while (clock.totalDays < years * clock.daysInYear)
            {
                clock.Update(false, Frame);
                foreach (var race in homes.Keys)
                {
                    foreach (string tech in new[] { "rafts", "sailing", "navigation" })
                    {
                        if (race.technology?.Knows(tech) == true && !learned.ContainsKey((race, tech))) learned[(race, tech)] = clock.currentYear;
                    }
                }
            }
            sb.Append("race         | home land | water to other land (by raft) | rafts sailing nav | towns | known | trips (lost) | met\n");
            foreach (var (race, land) in homes)
            {
                string Year(string tech) => learned.TryGetValue((race, tech), out int yr) ? $"Y{yr}" : "-";
                var ex = race.explorationManager;
                var townsOff = race.buildingManager.AllTowns.Count(t => !land.Contains((t.Location.x, t.Location.y)));
                sb.Append($"{race.raceProperties.RaceName,-12} | {land.Count,9} | {WaterToOtherLand(map, land),19} ({WaterToOtherLand(map, land, true),3}) | {Year("rafts"),5} {Year("sailing"),7} {Year("navigation"),4} | " +
                          $"{race.buildingManager.AllTowns.Count,2} ({townsOff} off) | {ex.accessibleBlocks.ExploredBlocks.Count,5} | {ex.ExpeditionsSent,5} ({ex.ExpeditionsLost}) | {race.technology.Contacts.Count}\n");
            }

            // Each race's settlements: when and why founded, and its people; its sea voyages; the
            // years it wanted a settlement but knew no site, by reason.
            sb.Append("\nSettlements (year founded, why, people now), voyages, years with no site:\n");
            foreach (var (race, land) in homes)
            {
                var census = Settlements.Census(race);
                var ex = race.explorationManager;
                sb.Append($"{race.raceProperties.RaceName} ({land.Count} tiles of home land, {census.Values.Sum()} people):\n  ");
                sb.Append(string.Join(", ", race.buildingManager.AllTowns.Select(t =>
                    $"{t.Name} Y{t.FoundedYear} {t.FoundedFor ?? "first"} {census.GetValueOrDefault(t)}{(land.Contains((t.Location.x, t.Location.y)) ? "" : ex.BesideWater(t.Location.x, t.Location.y) ? " (overseas, shore)" : " (overseas, inland)")}")));
                var voyages = ex.Trips.Where(t => t.Voyage).ToList();
                sb.Append($"\n  voyages {voyages.Count} ({voyages.Count(v => v.Success)} succeeded, {voyages.Count(v => v.OutOfFood)} turned back for food, {voyages.Count(v => v.Lost)} lost, furthest {(voyages.Count == 0 ? 0 : voyages.Max(v => v.Distance))} tiles)");
                var noSite = ex.NoSiteYears.Where(kv => kv.Value.Count > 0).Select(kv => $"{kv.Key} {kv.Value.Count}y (from Y{kv.Value.Min()})");
                sb.Append($"; no site: {(noSite.Any() ? string.Join(", ", noSite) : "-")}; foundings given up: {race.buildingManager.FoundingsGivenUp}\n");
                foreach (var l in ex.Landfalls)
                    sb.Append($"  landfall: sighted Y{l.YearSighted} {l.Distance} tiles from {l.From}{(l.YearLanded != null ? $", landed Y{l.YearLanded}" : ", not landed")}\n");
            }
        }
        finally { Debug.Sink = previousSink; }

        string dir = Path.GetFullPath(Path.Combine(TestWorld.DataDirectory, "..", "..", "diagnostics"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, $"islands-seed{seed}.txt"), sb.ToString());
        output.WriteLine(sb.ToString());
    }
}
