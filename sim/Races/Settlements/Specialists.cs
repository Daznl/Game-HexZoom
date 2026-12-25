using System;
using System.Linq;

// People who don't bring in food (crafts, services, soldiers and builders) are there because the others bring in more than
// they eat (docs/REAL_WORLD_PLAN.md, package S2). A settlement feeds as many of them as its surplus food a day would:
// (food brought in and bought - food eaten) / food a person eats. Reads only.
public static class Specialists
{
    // Workers the settlement's surplus can feed. FoodSupport is the year's food a day in people, so what is over the people
    // living there is the surplus. None in a year that fell short.
    public static int Free(Town town)
    {
        if (!Measured(town)) return int.MaxValue;
        if (town.FoodState.FoodOutlook < 1f) return 0;
        return Math.Max(0, (int)Math.Floor(town.FoodSupport - town.Headcount));
    }

    // Settlements.Measure runs each month before anyone asks; only a test or a place not a month old has no figures yet.
    private static bool Measured(Town town) => town.WaterSupport > 0f;

    // Over all the race's settlements (no limit while any is unmeasured): builders work for the whole race.
    public static int Fed(RaceManager race)
    {
        var towns = race.buildingManager?.AllTowns;
        if (towns == null || towns.Any(t => !Measured(t))) return int.MaxValue;
        return towns.Sum(t => Free(t));
    }

    // What is left for crafts and services once the builders living in the settlement are counted.
    public static int RoomForTrades(Town town, RaceManager race)
    {
        if (!Measured(town)) return int.MaxValue;
        int builders = race.jobManager.activeJobs.Count(j => j.ResourceType == GameResource.Builder && j.AssignedCharacter != null
                                                             && Settlements.HomeOf(j.AssignedCharacter, race) == town);
        return Math.Max(0, Free(town) - builders);
    }
}
