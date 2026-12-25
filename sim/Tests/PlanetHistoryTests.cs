using System.Linq;
using HexZoom;
using SimPlanet;
using Xunit;

// The race simulation on a planet (sim/Planet/PlanetHistory.cs).
public class PlanetHistoryTests
{
    private static HistoryResult Run(int seed, int years, int worldSeed = 42, int radius = 30) =>
        PlanetHistory.Run(new PlanetWorld(new HexWorld { Seed = worldSeed, Radius = radius }),
            new HistoryOptions { Seed = seed, Years = years, Pictures = false }, TestWorld.DataDirectory);

    [Fact]
    public void Homelands_are_about_13_races_on_radius_30_fewer_on_smaller_and_never_on_ice_or_water()
    {
        var big = new PlanetWorld(new HexWorld { Seed = 42, Radius = 30 });
        var small = new PlanetWorld(new HexWorld { Seed = 42, Radius = 12 });
        int bigRaces = new Homelands(big).RaceCount(null), smallRaces = new Homelands(small).RaceCount(null);
        Assert.InRange(bigRaces, 11, 15);
        Assert.True(smallRaces < bigRaces);
        var r = Run(1, 1);
        Assert.Equal(r.Races, r.Planet.World.territory.Count);
        foreach (var t in r.Planet.World.territory)
        {
            Assert.NotEmpty(t.blocks);
            Assert.All(t.blocks, c => { var b = r.Planet.Blocks[c.x, c.y]; Assert.False(ExpeditionManager.IsWater(b)); Assert.NotEqual(MapData.Blocktype.Snow, b.blockType); });
        }
        Assert.Equal(r.Races, r.Races_.RaceDataHolder.raceManagersList.Count(x => x.spawnPoint != null));
    }

    [Fact]
    public void The_same_seed_gives_the_same_history_twice()
    {
        var a = Run(3, 25);
        var b = Run(3, 25);
        Assert.Equal(TimelineReport.Csv(a.Recorder), TimelineReport.Csv(b.Recorder));
        Assert.Equal(TimelineReport.EventsCsv(a.Recorder), TimelineReport.EventsCsv(b.Recorder));
        Assert.Equal(a.Homelands.Notes, b.Homelands.Notes);
    }

    [Fact]
    public void A_50_year_run_stays_sound_and_the_ledgers_books_balance()
    {
        var r = Run(1, 50);
        Assert.True(r.People > 100);
        Assert.Equal(0, r.Extinct);
        var gm = r.GameManager;
        foreach (var race in r.Races_.RaceDataHolder.raceManagersList.Where(x => x.aliveCharacters != null))
        {
            Assert.All(race.buildingManager.AllTowns, t =>
            {
                Assert.True(gm.Grid.Contains(t.Location.x, t.Location.y));
                Assert.False(ExpeditionManager.IsWater(gm.BlockAt(t.Location.x, t.Location.y)), "a settlement in the water");
            });
        }
        // The books balance: what each race holds is what the ledger says (what still comes from nothing is recorded in LedgerTests).
        var wrong = Ledger.Mismatches(gm, r.Races_.RaceDataHolder.raceManagersList.Where(x => x.aliveCharacters != null).ToList());
        Assert.True(wrong.Count == 0, string.Join("; ", wrong));
    }

    // Late enough for firewood and mines that stand full, and then raids between its peoples; the run above stops at its other questions first.
    [Fact]
    public void The_books_still_balance_after_110_years_and_raids()
    {
        var r = Run(1, 110);
        var races = r.Races_.RaceDataHolder.raceManagersList.Where(x => x.aliveCharacters != null).ToList();
        var peoples = races.Where(x => x.aliveCharacters.Characters.Count >= 60).ToList();
        int won = 0;
        foreach (RaceManager from in peoples)
            foreach (RaceManager to in peoples.Where(x => x != from))
                if (Raids.Raid(r.GameManager, from, from.Capital, to, to.Capital)) won++;
        Assert.True(won > 3, $"{won} raids got through");
        var wrong = Ledger.Mismatches(r.GameManager, races);
        Assert.True(wrong.Count == 0, string.Join("; ", wrong));
    }

    [Fact]
    public void Every_race_on_six_planets_starts_with_trees_and_farmland_in_reach_and_food_is_scaled_for_the_hex_reach()
    {
        foreach (int seed in new[] { 7, 42, 99, 1234, 5, 2024 })
        {
            var r = Run(1, 1, worldSeed: seed);
            Assert.Equal(PlanetTuning.FarmYieldPercent / 100f, r.GameManager.FertilityScale);
            var gm = r.GameManager;
            var finder = new FindSpawnPointsByPreference();
            finder.initialize(gm);
            foreach (var race in r.Races_.RaceDataHolder.raceManagersList.Where(x => x.spawnPoint != null))
            {
                Assert.True(finder.S.HasWoodInReach(race.spawnPoint), $"world {seed}: {race.raceProperties.RaceName} starts with no trees in reach");
                Assert.True(finder.S.FertilityInReach(race.spawnPoint) >= PlanetTuning.MinStartFertility, $"world {seed}: {race.raceProperties.RaceName} starts on poor farmland");
            }
        }
    }
}
