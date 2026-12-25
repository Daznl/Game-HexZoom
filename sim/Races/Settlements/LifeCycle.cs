using System;
using System.Collections.Generic;
using System.Linq;

// The ends of a settlement's life (docs/REAL_WORLD_PLAN.md, package S5). Nothing here rolls dice or drops a place on a timer:
// a settlement that has lost its food, water or fuel loses its households to better places (besides famine, plague and the
// exodus of Shocks), one with nobody left is abandoned, and what stands empty goes to ruin by what it is built of. Its land
// is nobody's work then, and goes back through the states of Sites.
public static class LifeCycle
{
    // ---- Decline ----

    // A settlement is failing while its people go hungry, are this far over what it can support, or have lost the fuel it
    // once had (less than this share of what they need). Failing this long, households leave.
    public const float FailingOver = 1.2f;
    public const float LostFuelShare = 0.5f;
    public const int FailingMonths = 12;
    public const float LeavingShare = 0.05f;
    // What is left of an old place this small moves in with a neighbour.
    public const int RemnantPeople = 10;
    public const int RemnantAge = 5;
    // A new camp is not judged: it lives off the land round it at first.
    public const int SettlingYears = 2;

    public static bool Failing(Town town) => town.FailingMonths >= FailingMonths;

    // ---- Abandonment ----

    // Months with nobody before a place is abandoned: one that has had people, and a new camp nobody came to.
    public const int EmptyMonths = 12;
    public const int NeverPeopledMonths = 5 * 12;

    // ---- Ruin ----

    // Years a building stands with nobody to keep it up, by what it is made of.
    public const int HutYears = 10, TimberYears = 25, StoneYears = 100, WallYears = 150;
    // A house of at most this much labour, without stone, is a hut.
    public const int HutLabour = 600;

    public static int RuinYears(BuildingDefinition kind) =>
        kind.Id is "palisade" or "stone_walls" or "warded_walls" or "castle" ? WallYears
        : kind.Cost.GetValueOrDefault(BuildingMaterial.Ore) > 0 ? StoneYears
        : kind.Cost.Count == 0 || kind.IsHouse && kind.Labour <= HutLabour ? HutYears
        : TimberYears;

    // Monthly, after the settlements are measured. Returns whether anyone moved.
    public static bool Month(RaceManager race)
    {
        // Whatever has since reached a ruin (someone who was still on the road there) is taken on to the capital.
        foreach (Town ruin in race.buildingManager.Ruins)
        {
            if (race.Capital == ruin) continue;
            race.Capital.Store = race.Capital.Store.Plus(ruin.Store);
            ruin.Store = default;
        }
        var census = Settlements.Census(race);
        bool moved = Decline(race, census);
        if (moved) census = Settlements.Census(race);
        // An empty capital hands over before it can be abandoned.
        Capitals.Vacated(race, census);
        foreach (Town town in race.buildingManager.AllTowns) Watch(race, town, census.GetValueOrDefault(town));
        Ruin(race, census);
        return moved;
    }

    private static bool IsFailing(RaceManager race, Town town, int people)
    {
        if (people <= 0 || race.timeCounter.currentYear - town.FoundedYear < SettlingYears) return false;
        if (town.FuelSupport >= people) town.HadFuel = true;
        return town.FoodState.UnfedFraction >= Shocks.FamineShare
               || people > FailingOver * Settlements.Capacity(town)
               || town.HadFuel && town.FuelSupport < LostFuelShare * people;
    }

    private static bool Decline(RaceManager race, Dictionary<Town, int> census)
    {
        var towns = race.buildingManager.AllTowns;
        foreach (Town town in towns)
            town.FailingMonths = IsFailing(race, town, census.GetValueOrDefault(town)) ? town.FailingMonths + 1 : 0;
        if (towns.Count < 2) return false;

        var away = race.aliveCharacters.OnExpedition;
        IGrid grid = race.Grid;
        bool moved = false;
        foreach (Town from in towns)
        {
            int people = census.GetValueOrDefault(from);
            if (people <= 0) continue;
            bool remnant = people <= RemnantPeople && race.timeCounter.currentYear - from.FoundedYear >= RemnantAge;
            if (!remnant && !Failing(from)) continue;
            // A remnant goes to any neighbour that isn't failing itself; a failing place sends people only where there is room.
            // A small place doesn't take in a bigger one's remnant, and the capital is nobody's remnant.
            if (remnant && !Failing(from) && from == race.Capital) continue;
            Town to = towns.Where(t => t != from && t.FailingMonths == 0 && t.FamineYears == 0 && census.GetValueOrDefault(t) > (remnant ? people : 0)
                                       && (remnant || census.GetValueOrDefault(t) < Settlements.PressureShare * Settlements.Capacity(t)))
                           .OrderBy(t => grid.Steps(from.Location.x, from.Location.y, t.Location.x, t.Location.y))
                           .FirstOrDefault();
            if (to == null) continue;
            var households = race.livingTogetherManager.LivingGroups
                .Where(g => g.Members.Count > 0 && Migration.Of(g, race) == from && !g.Members.Any(away.Contains))
                .OrderBy(g => g.Members.Count).ToList();
            if (households.Count == 0) continue;
            int leaving = remnant ? households.Count : Math.Max(1, (int)Math.Ceiling(households.Count * LeavingShare));
            int gone = 0;
            foreach (LivingGroup group in households.Take(leaving))
            {
                Migration.Move(group, from, to);
                gone += group.Members.Count;
            }
            census[from] = people - gone;
            census[to] = census.GetValueOrDefault(to) + gone;
            moved = true;
            // Told once, when the leaving starts.
            if (remnant && leaving == households.Count)
                race.explorationManager?.Log($"The last {gone} of {from.Name} move to {to.Name}", "declined", from.Location.x, from.Location.y);
            else if (from.FailingMonths == FailingMonths)
                race.explorationManager?.Log($"People begin to leave {from.Name}, short of {Why(from)}", "declined", from.Location.x, from.Location.y);
        }
        return moved;
    }

    private static string Why(Town town) =>
        town.FoodState.UnfedFraction >= Shocks.FamineShare ? "food" : Settlements.Limit(town);

    private static void Watch(RaceManager race, Town town, int people)
    {
        if (people > 0)
        {
            town.Peopled = true;
            town.EmptyMonths = 0;
            return;
        }
        town.EmptyMonths++;
        if (town.EmptyMonths < (town.Peopled ? EmptyMonths : NeverPeopledMonths)) return;
        // The race keeps its last settlement (and its capital), if only as a place with empty houses.
        if (town == race.Capital || race.buildingManager.TownCount < 2) return;
        // Not while carriers are still on their way to or from it.
        if (race.market.Caravans.Any(c => c.Home == town || c.Other == town)
            || race.buildingManager.SupplyRuns.Any(r => r.From == town)) return;
        Abandon(race, town);
    }

    private static void Abandon(RaceManager race, Town town)
    {
        Town capital = race.Capital;
        race.explorationManager?.Log($"{town.Name} is abandoned", "emptied", town.Location.x, town.Location.y);

        // What is in the store and the purse goes to the capital; what is on the workshops' shelves stays in the ruin.
        capital.Store = capital.Store.Plus(town.Store);
        town.Store = default;
        capital.Wealth += town.Wealth;
        town.Wealth = 0f;
        town.WealthIncome = 0f;
        if (race.trades != null)
        {
            foreach (var (id, amount) in race.trades.Holdings(town).ToList()) Ledger.Out(race, id, "left in a ruin", amount);
            race.trades.Forget(town);
        }

        foreach (Construction construction in town.constructionsInProgress.ToList())
        {
            foreach (Job job in construction.jobs.ToList()) race.jobManager.RemoveJob(race, job);
            construction.jobs.Clear();
            if (construction.company != null) construction.company.Site = null;
            if (construction.building.Definition.IsLand && Land.Of(race, construction.TileX, construction.TileY) is TileStock stock
                && Sites.OfKind(stock, construction.building.Definition.SiteKind) is Site site)
                site.Raising = Math.Max(0, site.Raising - construction.building.Definition.Slots);
        }
        town.constructionsInProgress.Clear();

        race.livingGroupMovement.UpdateHouseOccupancyStatus(race, town);
        race.jobManager.Forsake(race, town);
        race.health?.Forget(town);
        race.TownCrowding.Remove(town);
        race.RemoveMarker(town);
        town.WantsLand = null;
        town.Headcount = 0;
        town.AbandonedYear = race.timeCounter.currentYear;
        race.buildingManager.Abandon(town);
    }

    // Empty houses, and everything in a place with nobody, weather until they fall.
    private static void Ruin(RaceManager race, Dictionary<Town, int> census)
    {
        foreach (Town town in race.buildingManager.AllTowns.Concat(race.buildingManager.Ruins))
        {
            foreach (Building house in town.UnoccupiedHouse.ToList())
            {
                if (++house.EmptyMonths < 12 * RuinYears(house.Definition)) continue;
                town.UnoccupiedHouse.Remove(house);
                town.Houses.Remove(house);
                town.RuinedHouses++;
            }
            if (census.GetValueOrDefault(town) > 0)
            {
                foreach (Building work in town.Works) work.EmptyMonths = 0;
                continue;
            }
            foreach (Building work in town.Works.ToList())
            {
                if (++work.EmptyMonths < 12 * RuinYears(work.Definition)) continue;
                town.Works.Remove(work);
                town.RuinedWorks++;
            }
        }
    }
}
