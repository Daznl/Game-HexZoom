using System.Linq;
using System.Text;
using HexZoom;
using SimPlanet;
using Xunit;
using Xunit.Abstractions;

// Diagnostic: how each race starts on a planet. For each world seed (PLANET_SEEDS, default "7,42,99,1234,5,2024") it runs PLANET_YEARS
// (default 40) and lists, per race: the land it likes, its start tile and what lies round it (3 steps), its people at the end.
// Run with: dotnet test sim/Tests -c Release --filter PlanetStartMonitor --logger "console;verbosity=detailed"
[Trait("Category", "Diagnostic")]
public class PlanetStartMonitor
{
    private readonly ITestOutputHelper output;
    public PlanetStartMonitor(ITestOutputHelper output) => this.output = output;

    [Fact]
    public void Starts()
    {
        var seeds = (System.Environment.GetEnvironmentVariable("PLANET_SEEDS") ?? "7,42,99,1234,5,2024").Split(',').Select(int.Parse);
        int years = int.Parse(System.Environment.GetEnvironmentVariable("PLANET_YEARS") ?? "40");
        var sb = new StringBuilder();
        foreach (int seed in seeds)
        {
            var r = PlanetHistory.Run(new PlanetWorld(new HexWorld { Seed = seed, Radius = 30 }),
                new HistoryOptions { Seed = 1, Years = years, Pictures = false }, TestWorld.DataDirectory);
            sb.AppendLine($"== world seed {seed}: {r.Races} races, {r.Extinct} extinct, {r.People} people, {r.Settlements} settlements after {years} years");
            var gm = r.GameManager;
            foreach (var race in r.Races_.RaceDataHolder.raceManagersList.Where(x => x.spawnPoint != null))
            {
                var sp = race.spawnPoint;
                var b = gm.BlockAt(sp.x, sp.y);
                int land = 0, food = 0, water = 0, wood = 0, game = 0; double fert = 0;
                foreach (var (x, y) in gm.Grid.WithinBox(sp.x, sp.y, 3))
                {
                    var t = gm.BlockAt(x, y);
                    if (ExpeditionManager.IsWater(t)) { water++; fert += Terrain.WaterSiteValue; } else { fert += Terrain.Fertility(RacePreference.RaceLandPreference.Land, t); land++; if (t.hasFood) food++; if (t.hasWood) wood++; if (t.hasBonusFood) game++; }
                }
                int okWood = 0, okFarm = 0, okBoth = 0;
                foreach (var c in race.allocatedTerritory.blocks)
                {
                    var tb = gm.BlockAt(c.x, c.y);
                    if (ExpeditionManager.IsWater(tb)) continue;
                    bool w = false; double f = 0;
                    foreach (var (x, y) in gm.Grid.WithinBox(c.x, c.y, 3))
                    {
                        var t = gm.BlockAt(x, y);
                        if (t.hasWood || t.hasBonusWood) w = true;
                        f += ExpeditionManager.IsWater(t) ? Terrain.WaterSiteValue : Terrain.Fertility(RacePreference.RaceLandPreference.Land, t);
                    }
                    if (w) okWood++; if (f >= 24) okFarm++; if (w && f >= 24) okBoth++;
                }
                bool alive = race.aliveCharacters != null && race.aliveCharacters.Characters.Count > 0;
                sb.AppendLine($"  {race.raceProperties.RaceName,-12} likes {race.raceProperties.LandPreference,-8} on {b.blockType,-10} land {land,2} water {water,2} fert {fert,5:0.0} game {game,2} wood {wood,2} territory {race.allocatedTerritory?.blocks.Count,5} (wood ok {okWood}, farm ok {okFarm}, both {okBoth}) -> {(alive ? race.aliveCharacters.Characters.Count + " people" : "DEAD")}");
            }
        }
        output.WriteLine(sb.ToString());
        System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "planet-starts.txt"), sb.ToString());
    }

    // The same report for Aethelgard (the old square map): AETH_WORLD=<Aethelgard.json> AETH_OUT=<folder> AETH_YEARS=150
    [Fact]
    public void Aethelgard_figures()
    {
        string world = System.Environment.GetEnvironmentVariable("AETH_WORLD"), outDir = System.Environment.GetEnvironmentVariable("AETH_OUT");
        if (string.IsNullOrEmpty(world) || string.IsNullOrEmpty(outDir)) return;
        int years = int.Parse(System.Environment.GetEnvironmentVariable("AETH_YEARS") ?? "150");
        RaceProgression.Compat.Rng.InitState(1);
        var previous = RaceProgression.Compat.Debug.Sink;
        RaceProgression.Compat.Debug.Sink = (l, m) => { };
        try
        {
            var gm = TestWorld.CreateGameManager();
            gm.LoadWorld(world);
            gm.LoadMap();
            var clock = new TimeCounter();
            var races = new RaceSystem(gm, clock);
            races.CreateRaces.CreateRacesStart();
            var recorder = new TimelineRecorder(clock, races.RaceDataHolder.raceManagersList);
            clock.Update(true, 1.0 / 60);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (clock.totalDays < years * clock.daysInYear) clock.Update(false, 1.0 / 60);
            var list = races.RaceDataHolder.raceManagersList.OrderBy(r => r.raceProperties.RaceStart).ToList();
            string text = PlanetHistory.Report(new HistoryOptions { Years = years, Seed = 1, WorldFile = world }, null, null, list, recorder, clock, watch.Elapsed);
            System.IO.Directory.CreateDirectory(outDir);
            System.IO.File.WriteAllText(System.IO.Path.Combine(outDir, "history.txt"), text);
        }
        finally { RaceProgression.Compat.Debug.Sink = previous; }
    }
}
