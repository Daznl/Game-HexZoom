using System;
using System.Collections.Generic;
using System.Linq;

// The capital is the settlement with the most wealth and surplus food (docs/REAL_WORLD_PLAN.md, package S5), and moves when
// another clearly passes it. StartingTown stays where the race began.
public static class Capitals
{
    // A challenger must score this much more than the capital, and the capital must have held for this long.
    public const float Margin = 1.25f;
    public const int LeastYears = 5;

    // A settlement's share of the race's wealth plus its share of the race's surplus food (0 to 2).
    public static float Score(Town town, IReadOnlyList<Town> towns)
    {
        float wealth = towns.Sum(t => t.Wealth), surplus = towns.Sum(Surplus);
        return (wealth > 0f ? town.Wealth / wealth : 0f) + (surplus > 0f ? Surplus(town) / surplus : 0f);
    }

    // People its food would feed beyond its own.
    private static float Surplus(Town town) => Math.Max(0f, town.FoodSupport - town.Headcount);

    private static Town Best(RaceManager race, Dictionary<Town, int> census)
    {
        var towns = race.buildingManager.AllTowns;
        return towns.Where(t => census.GetValueOrDefault(t) > 0)
                    .OrderByDescending(t => Score(t, towns))
                    .ThenByDescending(t => census.GetValueOrDefault(t))
                    .FirstOrDefault();
    }

    // A capital with nobody left hands over at once.
    public static void Vacated(RaceManager race, Dictionary<Town, int> census)
    {
        if (census.GetValueOrDefault(race.Capital) > 0) return;
        if (Best(race, census) is Town best) Move(race, best, $"{race.Capital.Name} stands empty");
    }

    // Once a year, after the settlements have earned and been measured.
    public static void Month(RaceManager race)
    {
        if (Sites.MonthOfYear(race.timeCounter) != 0 || race.timeCounter.currentYear - race.CapitalSince < LeastYears) return;
        var towns = race.buildingManager.AllTowns;
        Town best = Best(race, Settlements.Census(race)), capital = race.Capital;
        if (best == null || best == capital || Score(best, towns) <= Margin * Score(capital, towns)) return;
        Move(race, best, $"{best.Name} had outgrown {capital.Name} in wealth and stores");
    }

    private static void Move(RaceManager race, Town to, string why)
    {
        Town from = race.Capital;
        // Households that never had a house or a settlement of their own are the old capital's, and stay there.
        foreach (LivingGroup group in race.livingTogetherManager.LivingGroups)
            if (group.Town == null && !group.IsHoused) group.Town = from;
        race.SetCapital(to);
        int year = race.timeCounter.currentYear;
        to.FoundingStory = $"{to.FoundingStory} It became the capital in Y{year}: {why}.".TrimStart();
        race.explorationManager?.Log($"{to.Name} becomes the capital: {why}", "capital", to.Location.x, to.Location.y);
    }
}
