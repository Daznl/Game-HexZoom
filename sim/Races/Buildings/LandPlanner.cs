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
    public const int SurplusMonths = 3;
    public const float SurplusShare = 1.1f, SurplusStore = 0.25f;

    // Slots of new land one food worker can open in a year, by the race's tools.
    public static float ClearingRate(TechnologyManager tech)
    {
        bool Knows(string id) => tech?.Knows(id) == true;
        float rate = Knows("iron_working") ? 0.90f : Knows("plough") ? 0.75f : Knows("agriculture") ? 0.45f : 0.30f;
        return Knows("the_wheel") ? rate + 0.15f : rate;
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
        var jobs = race.jobManager.Jobs.Where(j => j.Town != null && j.OnTile).GroupBy(j => j.Town).ToDictionary(g => g.Key, g => g.ToList());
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
            if (!JobManager.Hungry(town)) Works(race, town, jobs.GetValueOrDefault(town));
            if (JobManager.Hungry(town))
            {
                if (town.HungerLoggedYear != year)
                {
                    town.HungerLoggedYear = year;
                    race.explorationManager?.Log($"{town.Name}: hunger: no new land started", null, town.Location.x, town.Location.y);
                }
                continue;
            }
            if (!Surplus(town)) continue;

            int limit = 1 + Settlements.People(town, race) / PeoplePerExtraSite;
            int underWay = town.constructionsInProgress.Count(c => c.building.Definition.IsLand && Sites.Feeds(c.building.Definition.SiteKind));
            float covered = 0f;
            foreach (LandWant want in wants ?? new List<LandWant>())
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
                // A pasture is one herder's work, whatever its room.
                covered += want.Worth * (want.Kind == "pasture" ? 1 : kind.Slots);
                underWay++;
                string where = want.Woodland ? "clearing woodland" : want.Again ? "on land let go" : "on open ground";
                race.explorationManager?.Log($"{town.Name} started a {kind.Name.ToLowerInvariant()}, {where}, after a surplus year", null, want.X, want.Y);
            }
            if (underWay < limit) Plant(race, town, jobs.GetValueOrDefault(town));
        }
    }

    // ---- Orchards, and the works: logging camps, mines, quarries and drying racks (package L7) ----

    // People a settlement has for each orchard, and for each set of drying racks.
    public const int PeoplePerOrchard = 40, PeoplePerRacks = 50;
    // Ore and rare stone a settlement likes to have by, beyond what it owes and uses.
    public const int OreReserve = 100, StoneReserve = 20;
    // Once this many years of its use are in store as well, what its miners find is left in the ground (decision 281).
    public const float OreYears = 5f;

    // The ore a settlement brings home to: what its building sites owe, some years of its trades' use, and a little for everyone.
    public static float OreKept(RaceManager race, Town town)
    {
        float owed = town.constructionsInProgress.Sum(c => Math.Max(0, c.CostOf(BuildingMaterial.Ore) - c.paid.GetValueOrDefault(BuildingMaterial.Ore)));
        float use = 12f * (race.trades?.MaterialWanted(town, TradeMaterial.Ore) ?? 0f);
        return owed + OreYears * use + Math.Max(5 * OreReserve, OrePerPerson * town.Headcount);
    }
    // Stone for querns, hearths, axes and ochre: about what one stone house takes, for each person.
    public const float OrePerPerson = 10f;

    // From a surplus: trees for the years to come, within the year's clearing allowance.
    private static void Plant(RaceManager race, Town town, List<Job> jobs)
    {
        if (jobs == null) return;
        var trees = jobs.Where(j => j.SiteTag == "orchard").ToList();
        int planted = trees.Select(j => j.Site).Distinct().Count(s => s.Capacity > 0 || s.Raising > 0);
        if (planted >= Settlements.People(town, race) / PeoplePerOrchard) return;
        foreach (Job job in trees.Where(j => j.SiteSlot == j.Site.Capacity && j.Site.Raising == 0 && JobManager.IsOpen(j, race))
                                 .OrderByDescending(j => j.ResourcesGathered).ThenBy(j => j.TileX).ThenBy(j => j.TileY))
        {
            if (!Joins(race, town, job.TileX, job.TileY, "orchard")) continue;
            if (Start(race, town, job.Stock, "orchard", town.LandAllowance) is not BuildingDefinition kind) continue;
            town.LandAllowance = Math.Max(0f, town.LandAllowance - kind.Slots);
            race.explorationManager?.Log($"{town.Name} planted an orchard, after a surplus year", null, job.TileX, job.TileY);
            return;
        }
    }

    // One of these at a time: a camp, shaft or quarry where the settlement is short and it would beat every free place, or else
    // drying racks out of a surplus.
    private static void Works(RaceManager race, Town town, List<Job> jobs)
    {
        if (jobs == null || town.constructionsInProgress.Any(c => c.building.Definition.IsLand && !Sites.Feeds(c.building.Definition.SiteKind))) return;
        int Owed(string material) => town.constructionsInProgress.Sum(c => Math.Max(0, c.CostOf(material) - c.paid.GetValueOrDefault(material)));
        float Use(string material) => 12f * (race.trades?.MaterialWanted(town, material) ?? 0f);
        int people = Settlements.People(town, race);

        // Gold and silver are dug for whatever is already in store (decision 263).
        if (Dig(race, town, jobs, "goldmine", j => j.ResourceType == GameResource.Precious, always: true)) return;

        bool shortWood = BuildingMaterial.Stock(town.Store, BuildingMaterial.Wood)
                         < Owed(BuildingMaterial.Wood) + Use(TradeMaterial.Wood) + Math.Max(Forests.MinReserve, Forests.ReservePerPerson * people);
        if (shortWood && Dig(race, town, jobs, "logging", j => j.ResourceType is GameResource.MainWood or GameResource.BonusWood)) return;
        bool shortOre = BuildingMaterial.Stock(town.Store, BuildingMaterial.Ore) < Owed(BuildingMaterial.Ore) + Use(TradeMaterial.Ore) + OreReserve;
        if (shortOre && Dig(race, town, jobs, "mine", j => j.ResourceType is GameResource.MainOre or GameResource.BonusOre)) return;
        bool shortStone = town.Store.LuxuryResource < Use(TradeMaterial.Luxury) + StoneReserve;
        if (shortStone && Dig(race, town, jobs, "quarry", j => j.ResourceType == GameResource.LuxuryResource)) return;

        if (!Surplus(town)) return;
        // Racks stand where food is brought in: beside a camp or a fishing camp.
        var grounds = jobs.Where(j => j.Stock != null).Select(j => j.Stock).Distinct().ToList();
        if (grounds.Count(s => s.Racks.Capacity > 0) >= Math.Min(ResourceManager.MostRacks, people / PeoplePerRacks)) return;
        TileStock at = grounds.Where(s => (s.Camp.Standing || s.Fishing.Standing) && s.Racks.Capacity == 0 && s.Racks.Raising == 0)
                              .OrderBy(s => race.Grid.Steps(town.Location.x, town.Location.y, s.X, s.Y)).ThenBy(s => s.X).ThenBy(s => s.Y).FirstOrDefault();
        if (at != null && Start(race, town, at, "racks", float.MaxValue) != null)
            race.explorationManager?.Log($"{town.Name} set up drying racks, after a surplus year", null, at.X, at.Y);
    }

    private static bool Dig(RaceManager race, Town town, List<Job> jobs, string kind, Func<Job, bool> gives, bool always = false)
    {
        // Places that can be worked today (closed for want of need or not).
        bool Ready(Job j) => JobManager.Unlocked(j, race) && !JobManager.WorkedOut(j) && (j.Site == null || j.SiteSlot < j.Site.Capacity);
        var same = jobs.Where(gives).ToList();
        int vacant = same.Where(j => j.AssignedCharacter == null && Ready(j)).Select(j => j.ResourcesGathered).DefaultIfEmpty(0).Max();
        foreach (Job job in same.Where(j => j.Site != null && j.SiteSlot == j.Site.Capacity && j.Site.Raising == 0 && !JobManager.WorkedOut(j)
                                            && (kind != "logging" || j.Stock.Forest is Forestry.Kept or Forestry.WorkedHard))
                                .OrderByDescending(j => j.ResourcesGathered).ThenBy(j => j.TileX).ThenBy(j => j.TileY))
        {
            if (!always && job.ResourcesGathered < JobManager.BuildMargin * vacant) return false;
            if (Start(race, town, job.Stock, kind, float.MaxValue) is not BuildingDefinition started) continue;
            race.explorationManager?.Log($"{town.Name} started a {started.Name.ToLowerInvariant()}", null, job.TileX, job.TileY);
            return true;
        }
        return false;
    }

    // Starts the building of one kind on a tile, if the race knows it, the settlement can get its materials and the slots it
    // costs are within the allowance.
    private static BuildingDefinition Start(RaceManager race, Town town, TileStock stock, string kind, float allowance)
    {
        BuildingCatalogue catalogue = BuildingCatalogue.Standard;
        Site site = Sites.OfKind(stock, kind);
        var materials = new MaterialCheck(race, town);
        foreach (BuildingDefinition b in catalogue.LandOf(kind))
        {
            var share = Sites.Share(stock, site, b.Slots, b.Woodland);
            if (!catalogue.Unlocked(b, race.technology) || b.Slots * share.materials > allowance || !materials.CanGet(b, share.materials)) continue;
            Construction construction = race.buildingManager.StartHouse(town, b);
            construction.TileX = stock.X;
            construction.TileY = stock.Y;
            construction.CostShare = share.materials;
            construction.totalToConstruct = Math.Max(1, (int)Math.Round(b.Labour * share.labour));
            site.Raising += b.Slots;
            return b;
        }
        return null;
    }
}
