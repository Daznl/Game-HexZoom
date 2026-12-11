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
                bool alive = race.aliveCharacters != null && race.aliveCharacters.Characters.Count > 0;
                sb.AppendLine($"  {race.raceProperties.RaceName,-12} likes {race.raceProperties.LandPreference,-8} on {b.blockType,-10} land {land,2} water {water,2} fert {fert,5:0.0} game {game,2} wood {wood,2} territory {race.allocatedTerritory?.blocks.Count,5} -> {(alive ? race.aliveCharacters.Characters.Count + " people" : "DEAD")}");
            }
        }
        output.WriteLine(sb.ToString());
        System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "planet-starts.txt"), sb.ToString());
    }
}
