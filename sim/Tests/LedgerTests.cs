using System;
using System.Collections.Generic;
using System.Linq;
using RaceProgression.Compat;
using Xunit;
using Xunit.Abstractions;

// Nothing from nothing (docs/RESOURCES_PLAN.md, "The world ledger"): everything the world holds
// must match its books every month. Stuff still made from nothing is booked as such ("from
// nothing: herds") and listed, so this fails only on a change nobody booked.
public class LedgerTests
{
    private readonly ITestOutputHelper output;
    public LedgerTests(ITestOutputHelper output) => this.output = output;

    [Trait("Category", "Simulation")]
    [Fact]
    public void The_world_holds_exactly_what_its_books_say_every_month_for_150_years()
    {
        var previous = Debug.Sink;
        try
        {
            Debug.Sink = (level, message) => { };
            Rng.InitState(1);
            var gm = TestWorld.LoadedGameManager();
            var clock = new TimeCounter();
            var system = new RaceSystem(gm, clock);
            system.CreateRaces.CreateRacesStart();
            var races = system.RaceDataHolder.raceManagersList;
            clock.Update(true, 1.0 / 60);
            int month = 0;
            while (clock.totalDays < 150 * clock.daysInYear)
            {
                clock.Update(false, 1.0 / 60);
                if (clock.totalDays / clock.daysInMonth == month) continue;
                month = clock.totalDays / clock.daysInMonth;
                List<string> wrong = Ledger.Mismatches(gm, races);
                Assert.True(wrong.Count == 0, $"Y{clock.currentYear} month {clock.currentMonth}: {string.Join("; ", wrong)}");
            }
            // What still comes from nothing, for the record.
            foreach (string material in gm.Ledger.Materials)
            {
                var leaks = gm.Ledger.Flows.Where(kv => kv.Key.material == material && kv.Key.reason.StartsWith(WorldLedger.FromNothing)).ToList();
                if (leaks.Count > 0) output.WriteLine($"{material}: {string.Join("; ", leaks.Select(kv => $"{kv.Key.reason} {kv.Value:N0}"))}");
            }
        }
        finally { Debug.Sink = previous; }
    }

    [Fact]
    public void A_tiles_stuff_enters_the_books_when_it_is_first_worked_and_regrowth_is_booked_as_grown()
    {
        var previous = Debug.Sink;
        try
        {
            Debug.Sink = (level, message) => { };
            Rng.InitState(1);
            var gm = TestWorld.LoadedGameManager();
            var system = new RaceSystem(gm, new TimeCounter());
            system.CreateRaces.CreateRacesStart();
            double wood = gm.Land.Tiles.Values.Sum(s => s.WoodFull);
            Assert.True(wood > 0);
            Assert.Equal(wood, gm.Ledger.Flows[(TradeMaterial.Wood, Ledger.Opening)], 3);

            TileStock forest = gm.Land.Tiles.Values.First(s => s.WoodFull > 0 && s.Forest == Forestry.Kept);
            Land.Take(gm.Land, forest, GameResource.MainWood, 500, gm.Ledger);
            double before = gm.Ledger.Net(TradeMaterial.Wood);
            Land.Month(gm.Land, gm.Ledger);
            double grown = gm.Ledger.Net(TradeMaterial.Wood) - before;
            Assert.True(grown > 0);
            // The 500 taken here went nowhere (no store got it): the tiles hold the books' wood less it.
            Assert.Equal(gm.Ledger.Net(TradeMaterial.Wood) - 500, gm.Land.Tiles.Values.Sum(s => s.Wood), 3);
        }
        finally { Debug.Sink = previous; }
    }
}
