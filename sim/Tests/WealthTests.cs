using System;
using System.Collections.Generic;
using System.Linq;
using RaceProgression.Compat;
using Xunit;

// Each settlement's purse (see docs/WEALTH.md, section 1, and Wealth).
public class WealthTests
{
    [Fact]
    public void Income_grows_with_people_and_technology_and_the_purse_stops_at_its_cap()
    {
        var previous = Debug.Sink;
        try
        {
            RaceManager race = World().First();
            Town capital = race.buildingManager.StartingTown;
            float few = Wealth.Income(race, capital, 10), many = Wealth.Income(race, capital, 100);
            Assert.Equal(10 * Wealth.PerPerson, few, 3);
            Assert.Equal(10f * few, many, 3);

            race.technology.Learn("barter", 0);
            Assert.Equal(10 * Wealth.PerPerson * 1.25f, Wealth.Income(race, capital, 10), 3);

            // Month after month the purse fills, up to CapYears of income, and no further.
            if (!race.hasSpawnedInitialCharacters) race.characterFunctions.SpawnInitialCharacters(race, race.timeCounter);
            for (int month = 0; month < 12 * 8; month++) Wealth.Month(race);
            Assert.True(capital.WealthIncome > 0f);
            Assert.Equal(Wealth.Cap(capital), capital.Wealth, 1);
            Assert.Equal(capital.WealthIncome * 12f * Wealth.CapYears, capital.Wealth, 1);
        }
        finally { Debug.Sink = previous; }
    }

    [Fact]
    public void A_new_settlement_gets_a_purse_from_the_capital()
    {
        var capital = new Town("Capital", new Vector2Int(0, 0), 1) { WealthIncome = 10f, Wealth = 1000f };
        var camp = new Town("Camp", new Vector2Int(10, 0), 1);
        Wealth.Found(capital, camp);
        Assert.Equal(120f, camp.Wealth, 3);      // a year of the capital's income
        Assert.Equal(880f, capital.Wealth, 3);

        // A poor capital gives no more than half its purse.
        var poor = new Town("Poor", new Vector2Int(0, 0), 1) { WealthIncome = 10f, Wealth = 100f };
        var other = new Town("Other", new Vector2Int(10, 0), 1);
        Wealth.Found(poor, other);
        Assert.Equal(50f, other.Wealth, 3);
        Assert.Equal(50f, poor.Wealth, 3);
    }

    private static List<RaceManager> World()
    {
        Rng.InitState(1);
        Debug.Sink = (level, message) => { };
        var gameManager = TestWorld.LoadedGameManager();
        var races = new RaceSystem(gameManager, new TimeCounter());
        races.CreateRaces.CreateRacesStart();
        return races.RaceDataHolder.raceManagersList.Where(r => r.jobManager?.Jobs != null).ToList();
    }
}
