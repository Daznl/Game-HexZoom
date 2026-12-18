using System.Linq;
using RaceProgression.Compat;
using Xunit;
using static MapData;

// Decline, abandonment, ruin, capitals and foundings (S5).
public class LifeCycleTests
{
    private static void Month(LandFixture f, ref int month)
    {
        f.At(10 + month / 12, month % 12);
        LifeCycle.Month(f.Race);
        month++;
    }

    // The capital, a fed village and a starving one.
    private static (LandFixture f, Town fed, Town starved) Three()
    {
        var f = new LandFixture();
        f.At(10, 0);
        Town fed = TownFixture.Another(f, "Fed", 4), starved = TownFixture.Another(f, "Starved", 6);
        TownFixture.Households(f, (f.Town, 60), (fed, 40), (starved, 16));
        foreach (Town town in new[] { f.Town, fed, starved }) TownFixture.Supplied(town);
        starved.FoodState.UnfedFraction = 1f;
        return (f, fed, starved);
    }

    [Fact]
    public void A_starved_settlement_empties_and_is_abandoned_and_a_fed_one_never_is()
    {
        var (f, fed, starved) = Three();
        int month = 0;
        for (int i = 0; i < LifeCycle.FailingMonths - 1; i++) Month(f, ref month);
        Assert.Equal(16, TownFixture.In(f, starved));
        for (int i = 0; i < 60; i++) Month(f, ref month);
        Assert.Contains(starved, f.Race.buildingManager.Ruins);
        Assert.DoesNotContain(starved, f.Race.buildingManager.AllTowns);
        Assert.True(starved.Abandoned);
        Assert.Contains(fed, f.Race.buildingManager.AllTowns);
        Assert.Equal(116, TownFixture.In(f, f.Town) + TownFixture.In(f, fed));
        Assert.Contains(TownFixture.Story(f, "emptied"), t => t.Contains("Starved"));
    }

    [Fact]
    public void A_new_camp_nobody_came_to_gets_five_years()
    {
        var f = new LandFixture();
        Town camp = TownFixture.Another(f, "Camp");
        TownFixture.Households(f, (f.Town, 20));
        int month = 0;
        for (int i = 0; i < LifeCycle.NeverPeopledMonths - 1; i++) Month(f, ref month);
        Assert.Contains(camp, f.Race.buildingManager.AllTowns);
        Month(f, ref month);
        Assert.Contains(camp, f.Race.buildingManager.Ruins);
    }

    [Fact]
    public void The_last_settlement_is_never_abandoned()
    {
        var f = new LandFixture();
        TownFixture.Households(f);
        int month = 0;
        for (int i = 0; i < 200; i++) Month(f, ref month);
        Assert.Contains(f.Town, f.Race.buildingManager.AllTowns);
        Assert.Empty(f.Race.buildingManager.Ruins);
    }

    [Theory]
    [InlineData("mud_hut", 10)]
    [InlineData("timber_house", 25)]
    [InlineData("stone_house", 100)]
    [InlineData("palisade", 150)]
    [InlineData("stone_walls", 150)]
    public void Buildings_fall_by_what_they_are_built_of(string id, int years) =>
        Assert.Equal(years, LifeCycle.RuinYears(BuildingCatalogue.Standard.Get(id)));

    [Theory]
    [InlineData("mud_hut", 10)]
    [InlineData("timber_house", 25)]
    public void An_empty_house_stands_for_its_years_and_then_falls(string id, int years)
    {
        var f = new LandFixture();
        f.Town.Houses.Clear();
        f.Town.UnoccupiedHouse.Clear();
        f.Town.OccupiedHouse.Clear();
        f.Town.AddUnoccupiedHouse(new Building(BuildingCatalogue.Standard.Get(id)));
        int month = 0;
        for (int i = 0; i < years * 12 - 1; i++) Month(f, ref month);
        Assert.Single(f.Town.Houses);
        Month(f, ref month);
        Assert.Empty(f.Town.Houses);
        Assert.Equal(1, f.Town.RuinedHouses);
    }

    [Fact]
    public void The_ledger_balances_across_an_abandonment()
    {
        var f = new LandFixture();
        Town camp = TownFixture.Another(f, "Camp");
        camp.Peopled = true;
        TownFixture.Households(f, (f.Town, 20));
        camp.Store.Food = 500;
        camp.Store.Wood = 300;
        f.Game.Ledger.In(TradeMaterial.Food, "test", 500);
        f.Game.Ledger.In(TradeMaterial.Wood, "test", 300);
        var before = Ledger.Mismatches(f.Game, f.Holder.raceManagersList);
        int food = f.Town.Store.Food + 500;
        int month = 0;
        for (int i = 0; i < LifeCycle.EmptyMonths; i++) Month(f, ref month);
        Assert.Contains(camp, f.Race.buildingManager.Ruins);
        Assert.Equal(food, f.Town.Store.Food);
        Assert.Equal(before, Ledger.Mismatches(f.Game, f.Holder.raceManagersList));
    }

    private static (LandFixture f, Town rival) Rival(float capitalPurse, float rivalPurse, int year)
    {
        var f = new LandFixture();
        Town rival = TownFixture.Another(f, "Rival");
        TownFixture.Households(f, (f.Town, 40), (rival, 30));
        f.Town.Headcount = 40;
        rival.Headcount = 30;
        TownFixture.Supplied(f.Town, 40);   // no surplus: the purses decide
        TownFixture.Supplied(rival, 30);
        f.Town.Wealth = capitalPurse;
        rival.Wealth = rivalPurse;
        f.At(year, 0);
        return (f, rival);
    }

    [Fact]
    public void The_capital_moves_past_the_margin_after_five_years_and_at_once_when_it_stands_empty()
    {
        var (within, _) = Rival(45, 55, 10);
        Capitals.Month(within.Race);
        Assert.Same(within.Town, within.Race.Capital);

        var (past, rival) = Rival(40, 60, 10);
        Capitals.Month(past.Race);
        Assert.Same(rival, past.Race.Capital);
        Assert.Contains(TownFixture.Story(past, "capital"), t => t.Contains("Rival"));

        var (young, _) = Rival(40, 60, Capitals.LeastYears - 1);
        Capitals.Month(young.Race);
        Assert.Same(young.Town, young.Race.Capital);

        var (empty, heir) = Rival(1000, 1, 1);
        TownFixture.Households(empty, (heir, 30));
        Capitals.Vacated(empty.Race, Settlements.Census(empty.Race));
        Assert.Same(heir, empty.Race.Capital);
    }

    [Fact]
    public void A_clan_splits_only_from_a_big_place_that_has_not_lost_one_lately()
    {
        var f = new LandFixture();
        f.At(100, 0);
        f.Town.Headcount = ExplorationManager.SplitPeople - 1;
        Assert.Null(f.Race.explorationManager.SplittingTown());
        f.Town.Headcount = ExplorationManager.SplitPeople;
        Assert.Same(f.Town, f.Race.explorationManager.SplittingTown());
        f.Town.SplitYear = 100 - ExplorationManager.YearsBetweenSplits + 1;
        Assert.Null(f.Race.explorationManager.SplittingTown());
    }

    [Theory]
    [InlineData("trade", "to trade")]
    [InlineData("split", "as a clan of its own")]
    public void Trade_and_split_foundings_say_what_they_are_for(string purpose, string words)
    {
        var f = new LandFixture();
        Town camp = TownFixture.Another(f, "Post");
        camp.FoundedFor = purpose;
        f.Race.explorationManager.TownFounded(camp);
        Assert.Contains(f.Race.explorationManager.Events, e => e.Text.Contains("Post") && e.Text.Contains(words));
    }
}
