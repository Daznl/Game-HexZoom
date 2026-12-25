using System.Collections.Generic;
using System.Linq;
using RaceProgression.Compat;
using Xunit;
using static MapData;

// The features held against real life in docs/CIVILISATION_FEATURES.md (decisions 281-284): ore left in the ground, children's
// rations, firewood and raids.
public class CivilisationTests
{
    // ---- 281: ore ----

    [Fact]
    public void Ore_wanted_grows_with_people_and_with_what_its_sites_owe()
    {
        var f = new LandFixture();
        f.Town.Headcount = 10;
        float few = LandPlanner.OreKept(f.Race, f.Town);
        Assert.True(few >= 5 * LandPlanner.OreReserve);
        f.Town.Headcount = 500;
        float many = LandPlanner.OreKept(f.Race, f.Town);
        Assert.True(many >= 500 * LandPlanner.OrePerPerson);
        f.Town.constructionsInProgress.Add(new Construction(new Building(BuildingCatalogue.Standard.Get("stone_house")), f.Town));
        Assert.Equal(many + 300, LandPlanner.OreKept(f.Race, f.Town), 0);
    }

    // ---- 282: children's rations ----

    [Fact]
    public void Children_eat_less_and_the_settlement_needs_less_food_for_them()
    {
        var f = new LandFixture();
        f.Town.FoodState.Ration = 1f;
        Assert.Equal(100f, f.Town.FoodState.Rations(100));
        f.Town.FoodState.Ration = 1f - 0.4f * (1f - TownFood.ChildRation);
        Assert.Equal(84f, f.Town.FoodState.Rations(100), 2);
        f.Town.FoodState.Ration = 0f;      // a save from before
        Assert.Equal(100f, f.Town.FoodState.Rations(100));
    }

    // ---- 283: firewood ----

    [Fact]
    public void The_colder_the_land_the_more_a_person_burns_within_limits()
    {
        var f = new LandFixture();
        Block block = f.Game.BlockAt(f.Town.Location.x, f.Town.Location.y);
        float At(int temperature) { block.rain = 700; block.temperature = temperature; return Forests.FuelPerPerson(f.Race, f.Town); }
        Assert.Equal(Forests.WoodPerPersonYear, At(Forests.MildYear), 3);
        Assert.Equal(1.5f * Forests.WoodPerPersonYear, At(0), 3);
        Assert.Equal(Forests.MostWarmth * Forests.WoodPerPersonYear, At(-500), 3);
        Assert.Equal(Forests.LeastWarmth * Forests.WoodPerPersonYear, At(300), 3);
        block.rain = -1;                   // a map without a climate
        Assert.Equal(Forests.WoodPerPersonYear, Forests.FuelPerPerson(f.Race, f.Town), 3);
    }

    [Fact]
    public void Households_take_firewood_from_the_forest_and_it_is_booked()
    {
        var f = new LandFixture();
        TileStock forest = f.Race.jobManager.WorkedTiles.Select(t => f.Game.Land.At(t.x, t.y))
            .First(s => s != null && s.WoodFull > 0 && f.Race.jobManager.TownOfTile(s.X, s.Y) == f.Town);
        forest.Forest = Forestry.Kept;
        double before = f.Race.jobManager.WorkedTiles.Sum(t => f.Game.Land.At(t.x, t.y)?.Wood ?? 0);
        float got = f.Race.jobManager.GatherFirewood(f.Race, f.Town, 50);
        double after = f.Race.jobManager.WorkedTiles.Sum(t => f.Game.Land.At(t.x, t.y)?.Wood ?? 0);
        Assert.InRange(got, 1, 50);
        Assert.Equal(before - after, got, 3);
    }

    // ---- 285: clans ----

    [Fact]
    public void A_clan_takes_a_quarter_of_the_households_and_its_share_of_the_food()
    {
        var f = new LandFixture();
        Town to = TownFixture.Another(f, "New Home");
        TownFixture.Households(f, (f.Town, 40));
        f.Town.SplitYear = 60;
        f.Town.Store.Food = 1000;
        to.Store.Food = 0;
        f.Race.explorationManager.MoveClan(to);
        Assert.Equal(10, TownFixture.In(f, to));
        Assert.Equal(30, TownFixture.In(f, f.Town));
        Assert.Equal(250, to.Store.Food);
        Assert.Equal(750, f.Town.Store.Food);
    }

    [Fact]
    public void Nobody_moves_when_no_village_split()
    {
        var f = new LandFixture();
        Town to = TownFixture.Another(f, "New Home");
        TownFixture.Households(f, (f.Town, 40));
        f.Race.explorationManager.MoveClan(to);
        Assert.Equal(0, TownFixture.In(f, to));
    }

    // ---- 284: raids ----

    // The fixture's race and a neighbour of another people it knows, with a settlement near its own.
    private static (LandFixture f, RaceManager other, Town theirs) Neighbours()
    {
        var f = new LandFixture();
        RaceManager other = f.Holder.raceManagersList.First(r => r != f.Race && r.jobManager?.Jobs != null && r.buildingManager?.StartingTown != null);
        if (!other.hasSpawnedInitialCharacters) other.characterFunctions.SpawnInitialCharacters(other, other.timeCounter);
        Shocks.Month(f.Game, f.Holder, f.Clock);
        return (f, other, other.buildingManager.StartingTown);
    }

    // More grown-ups, all workers at home in the race's first settlement.
    private static void Workers(RaceManager race, int count)
    {
        while (race.aliveCharacters.Workers.Count < count) race.characterFunctions.SpawnInitialCharacters(race, race.timeCounter);
    }

    [Fact]
    public void Only_a_settlement_with_a_reason_raids_and_trade_makes_it_rarer()
    {
        var (f, other, _) = Neighbours();
        f.Town.HungryThisYear = false;
        f.Town.FamineYears = 0;
        TownFixture.Supplied(f.Town);
        Assert.Equal(0f, Raids.Chance(f.Race, f.Town, other));
        f.Town.HungryThisYear = true;
        Assert.InRange(Raids.Chance(f.Race, f.Town, other), Raids.HungryChance * Raids.TradeFactor, Raids.HungryChance);
    }

    [Fact]
    public void Walls_and_weapons_count()
    {
        var f = new LandFixture();
        Assert.Equal(1f, Raids.Walls(f.Town));
        TownFixture.Build(f.Town, "palisade");
        Assert.True(Raids.Walls(f.Town) > 1f);
        float before = Raids.Arms(f.Race.technology);
        f.Learn("bronze_weapons");
        Assert.True(Raids.Arms(f.Race.technology) > before);
    }

    [Fact]
    public void A_raid_moves_food_kills_a_few_books_everything_and_is_remembered()
    {
        int won = 0, lost = 0;
        for (int seed = 1; seed <= 12 && (won == 0 || lost == 0); seed++)
        {
            var (f, other, theirs) = Neighbours();
            Workers(f.Race, 40);
            Workers(other, 25);
            theirs.Store.Food = 10_000;
            f.Town.Store.Food = 0;
            // A herd for them to drive off: everything taken must still be in the books.
            TileStock grass = other.jobManager.WorkedTiles.Where(t => other.jobManager.TownOfTile(t.x, t.y) == theirs)
                .Select(t => f.Game.Land.At(t.x, t.y)).First(s => s != null);
            Sites.Found(grass.Pasture, 1, 0);
            grass.Pasture.Herd.Animals = 20;
            // What is held and not booked (the test's own food and herd) must be the same after the raid.
            List<string> Unbooked() => Ledger.Mismatches(f.Game, f.Holder.raceManagersList)
                .Select(m => m.Substring(0, m.IndexOf(':')) + m.Substring(m.IndexOf('('))).ToList();
            var books = Unbooked();
            Rng.InitState(seed);
            int people = f.Race.aliveCharacters.Characters.Count + other.aliveCharacters.Characters.Count;
            var told = new List<string>();
            bool through = Raids.Raid(f.Game, f.Race, f.Town, other, theirs, (raided, by, town, text, important) =>
            {
                Assert.Same(other, raided);
                Assert.Same(f.Race, by);
                told.Add(text);
            });
            int dead = people - f.Race.aliveCharacters.Characters.Count - other.aliveCharacters.Characters.Count;
            Assert.Equal(dead, f.Race.DeathsByCause.GetValueOrDefault(DeathCause.Raid) + other.DeathsByCause.GetValueOrDefault(DeathCause.Raid));
            Assert.InRange(dead, 0, 12);
            Assert.Equal(books, Unbooked());
            Assert.Equal(through, theirs.Store.Food < 10_000);
            Assert.InRange(theirs.Store.Food, (int)(10_000 * (1 - Raids.FoodShare)), 10_000);
            Assert.Equal(through ? 14 : 20, grass.Pasture.Herd.Animals);
            Assert.Equal(through, f.Town.Store.Food > 0);
            Assert.Single(told);
            if (through) won++; else lost++;
        }
        Assert.True(won > 0 && lost > 0, $"{won} got through, {lost} beaten off");
    }

    [Fact]
    public void The_years_of_an_older_save_get_the_figures_added_since()
    {
        var f = new LandFixture();
        var recorder = new TimelineRecorder(f.Clock, f.Holder.raceManagersList);
        var tracks = (List<TimelineRecorder.RaceTrack>)recorder.Tracks;
        if (tracks.Count == 0) tracks.Add((TimelineRecorder.RaceTrack)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(TimelineRecorder.RaceTrack)));
        var years = new SortedDictionary<int, float[]> { [5] = Enumerable.Repeat(7f, TimelineRecorder.Metrics.Count - 1).ToArray() };
        typeof(TimelineRecorder.RaceTrack).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .First(x => x.FieldType == years.GetType()).SetValue(tracks[0], years);
        recorder.Upgrade();
        Assert.Equal(TimelineRecorder.Metrics.Count, years[5].Length);
        Assert.Equal(7f, years[5][0]);
        Assert.Equal(0f, years[5][TimelineRecorder.MetricIndex("d.raid")]);
    }

    [Fact]
    public void A_raid_in_memory_makes_the_raiders_hostile()
    {
        var (f, other, theirs) = Neighbours();
        Assert.False(Raids.Hostile(other, f.Race));
        f.Race.shocks.Log.Add(new Shock { Kind = ShockKind.Raid, Race = f.Race, By = other, Year = f.Race.timeCounter.currentYear, Text = "test" });
        Assert.True(Raids.Hostile(other, f.Race));
        Assert.False(Raids.Hostile(f.Race, other));
        f.Race.timeCounter.currentYear += Raids.Grudge + 1;
        Assert.False(Raids.Hostile(other, f.Race));
    }
}
