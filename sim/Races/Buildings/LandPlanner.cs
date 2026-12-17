using System;
using System.Collections.Generic;
using System.Linq;

// A piece of land a settlement could start: the next slot of a tile's site, or a new field cleared out of woodland.
public class LandWant
{
    public int X, Y;
    public string Kind;   // Sites.Kinds
    public int Slot;      // the first slot it would add
    public float Worth;   // what one worker there brings in a day
    public bool Woodland; // the trees have to come down first
    public bool Again;    // land let go, to be brought back
}

// Monthly, for one race: each settlement starts buildings on the land it wants (Town.WantsLand, left by
// JobManager.BalanceFoodWorkers). The builders raise them like any other building (BuilderWorkforce), from the
// settlement's wood, and when one is finished its slots stand on the tile (Sites.Raised).
//
// Land grows as a real settlement's does (docs/REAL_WORLD_PLAN.md, L2): outward from what stands, no faster than hands and
// tools allow, only after a year of surplus, only in autumn and winter, and never while hungry.
public static class LandPlanner
{
    // Land buildings a settlement raises at once: one, plus one per this many of its people.
    public const int PeoplePerExtraSite = 200;
    // Above everyday work and clearing, below the builders of a new settlement (Founding.BuilderPriority).
    public const int BuilderPriority = 30;
    // A surplus year: at least this many of the last twelve months brought in this many times what was needed,
    // and the store is this full.
    public const int SurplusMonths = 6;
    public const float SurplusShare = 1.1f, SurplusStore = 0.5f;

    // Slots of new land one food worker can open in a year, by the race's tools.
    public static float ClearingRate(TechnologyManager tech)
    {
        bool Knows(string id) => tech?.Knows(id) == true;
        float rate = Knows("iron_working") ? 0.30f : Knows("plough") ? 0.25f : Knows("agriculture") ? 0.15f : 0.10f;
        return Knows("the_wheel") ? rate + 0.05f : rate;
    }

    // Whether a plot here would join up with the settlement: within a step of it, or of a tile where it has a standing
    // site of the same kind.
    public static bool Joins(RaceManager race, Town town, int x, int y, string kind)
    {
        if (race.Grid.Steps(town.Location.x, town.Location.y, x, y) <= 1) return true;
        bool Stands(int tx, int ty) =>
            race.jobManager.TownOfTile(tx, ty) == town && race.gameManager.Land.At(tx, ty) is TileStock s && Sites.OfKind(s, kind).Standing;
        return Stands(x, y) || race.Grid.Neighbours(x, y).Any(n => Stands(n.x, n.y));
    }

    private static bool Surplus(Town town)
    {
        TownFood food = town.FoodState;
        return town.Store.Food > SurplusStore * food.StorageCapacity
               && food.Months.Count(m => m.needed > 0 && m.produced >= SurplusShare * m.needed) >= SurplusMonths;
    }

    public static void Update(RaceManager race)
    {
        if (race.gameManager?.Land == null) return;
        BuildingCatalogue catalogue = BuildingCatalogue.Standard;
        int largest = Sites.Kinds.SelectMany(catalogue.LandOf).Max(b => b.Slots);
        var farmers = race.jobManager.activeJobs.Where(j => j.Town != null && j.AssignedCharacter != null && JobManager.IsFood(j.ResourceType))
                                                .GroupBy(j => j.Town).ToDictionary(g => g.Key, g => g.Count());
        bool season = Sites.BuildingSeason(race);
        int year = race.timeCounter?.currentYear ?? 0;
        foreach (Town town in race.buildingManager.AllTowns)
        {
            var wants = town.WantsLand;
            town.WantsLand = null;
            // A year's clearing builds up month by month; no more than that is saved up (or one of the largest plots, so a
            // small band can ever start one).
            float perYear = farmers.GetValueOrDefault(town) * ClearingRate(race.technology);
            town.LandAllowance = Math.Min(town.LandAllowance + perYear / 12f, Math.Max(perYear, largest));
            if (!season) continue;
            if (JobManager.Hungry(town))
            {
                if (town.HungerLoggedYear != year)
                {
                    town.HungerLoggedYear = year;
                    race.explorationManager?.Log($"{town.Name}: hunger: no new land started", null, town.Location.x, town.Location.y);
                }
                continue;
            }
            if (wants == null || !Surplus(town)) continue;

            int limit = 1 + Settlements.People(town, race) / PeoplePerExtraSite;
            int underWay = town.constructionsInProgress.Count(c => c.building.Definition.IsLand);
            float covered = 0f;
            foreach (LandWant want in wants)
            {
                if (underWay >= limit || covered >= town.LandShortfall) break;
                // The land may have been built, begun or cleared since it was wanted.
                TileStock stock = Land.Of(race, want.X, want.Y);
                if (stock == null) continue;
                Site site = Sites.OfKind(stock, want.Kind);
                if (site.Raising > 0 || site.Capacity != want.Slot || Sites.Ripening(site, race)) continue;
                if (want.Woodland && stock.Forest is Forestry.Clearing or Forestry.Cleared) continue;

                var materials = new MaterialCheck(race, town);
                // Bringing back land let go takes less of everything, the year's clearing included.
                (float materials, float labour) Share(BuildingDefinition b) => Sites.Share(stock, site, b.Slots, b.Woodland);
                BuildingDefinition kind = catalogue.LandOf(want.Kind)
                    .Where(b => catalogue.Unlocked(b, race.technology) && b.Slots * Share(b).materials <= town.LandAllowance
                                && materials.CanGet(b, Share(b).materials))
                    .OrderByDescending(b => b.Slots).ThenBy(b => b.Labour).FirstOrDefault();
                if (kind == null) continue;
                var share = Share(kind);

                Construction construction = race.buildingManager.StartHouse(town, kind);
                construction.TileX = want.X;
                construction.TileY = want.Y;
                construction.CostShare = share.materials;
                construction.Clears = want.Woodland;
                construction.totalToConstruct = Math.Max(1, (int)Math.Round(kind.Labour * (want.Woodland ? kind.Woodland : share.labour)));
                site.Raising += kind.Slots;
                town.LandAllowance -= kind.Slots * share.materials;
                covered += want.Worth * kind.Slots;
                underWay++;
                string where = want.Woodland ? "clearing woodland" : want.Again ? "on land let go" : "on open ground";
                race.explorationManager?.Log($"{town.Name} started a {kind.Name.ToLowerInvariant()}, {where}, after a surplus year", null, want.X, want.Y);
            }
        }
    }
}
