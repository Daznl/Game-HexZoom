using System;
using System.Collections.Generic;
using System.Linq;

// Each settlement's purse (see docs/WEALTH.md). Monthly, a settlement earns from its people:
//   income = people x PerPerson x (1 + the race's "wealth" modifier: Barter, Currency, Trade Routes, Guilds)
// and holds at most CapYears of that income, so a settlement with nothing to buy can't pile up a
// fortune. A new settlement is handed a purse by the one that founded it (the capital): a year of
// the capital's income, no more than half its purse.
//
// PerPerson is pegged to what people produce: at base prices a person brings in about 2.5-5 a
// month (1.5-2.5 of it food) and uses 2-3.5, so 0.5 is about 15 % of their output, roughly what a
// pre-industrial town trades rather than uses itself.
public static class Wealth
{
    // Settable only so MarketMonitor can try other levels (MARKET_WEALTH); the game never changes it.
    public static float PerPerson { get; set; } = 0.5f;
    public const float CapYears = 5f;
    public const float FoundingYears = 1f;
    public const float FoundingShare = 0.5f;

    // Income from people this month, before the cap.
    public static float Income(RaceManager race, Town town, int people) =>
        people * PerPerson * Math.Max(0f, 1f + (race.technology?.Modifier(TechEffect.Wealth) ?? 0f));

    public static float Cap(Town town) => town.WealthIncome * 12f * CapYears;

    public static void Month(RaceManager race)
    {
        var census = Settlements.Census(race);
        foreach (Town town in race.buildingManager.AllTowns)
        {
            town.WealthIncome = Income(race, town, census.GetValueOrDefault(town));
            // A settlement already over its cap (its people fell away) keeps what it has.
            town.Wealth = Math.Max(town.Wealth, Math.Min(town.Wealth + town.WealthIncome, Cap(town)));
        }
    }

    // The founder hands the new settlement its first purse.
    public static void Found(Town founder, Town town)
    {
        float purse = Math.Min(founder.WealthIncome * 12f * FoundingYears, founder.Wealth * FoundingShare);
        if (purse <= 0f) return;
        founder.Wealth -= purse;
        town.Wealth += purse;
    }

    // In the purses, and prices paid that have not yet reached the seller (set aside or on the road).
    public static float Total(RaceManager race) => race.buildingManager.AllTowns.Sum(t => t.Wealth) + race.market.Caravans.Sum(c => c.SellerCarries || !c.Arrived ? c.Price : 0f);
}
