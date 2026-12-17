using System;
using System.Collections.Generic;
using System.Linq;

// Fields, pasture and camps are buildings (buildings.json, category Land; docs/DECISIONS.md 106 on). The settlement's builders raise
// them from its wood (LandPlanner, BuildingManager), they stay on the tile (Site), and a job there takes one built slot. Nothing here
// is drawn from the jobs: the picture reads the sites.
public static class Sites
{
    public static readonly string[] Kinds = { "field", "pasture", "camp" };
    // Months a site may go without being fully worked before it loses its top slot.
    public const int GraceMonths = 36;
    // The first settlers' land: at most this many plots this near a new settlement start with a slot.
    public const int FoundersReach = 2, FoundersPlots = 3, FoundersSlots = 1;

    // The built land a kind of work on a tile needs (null: none yet).
    public static Site Of(TileStock stock, string tag) => tag switch
    {
        "food" => stock.Field,
        "herd" => stock.Pasture,
        "forage" or "game" => stock.Camp,
        _ => null,
    };

    public static int MonthOfYear(TimeCounter clock) => clock.totalDays % clock.daysInYear / clock.daysInMonth;

    // Land is cleared and raised only in autumn and winter.
    public static bool BuildingSeason(RaceManager race) => race.timeCounter == null || MonthOfYear(race.timeCounter) >= Site.Autumn;

    // The share of a full yield a job's slot gives: less than 1 only for cropland, by its soil (Tilth) and, newly built, by how far
    // its first crops are (Site.Maturity), and for herding, by the animals on the slot (Herds).
    public static float Ripeness(Job job, RaceManager race)
    {
        if (job.SiteTag == "herd" && job.Site != null) return Herds.Share(job.Site, job.SiteSlot);
        float soil = Tilth.Yield(job);
        if (job.Site == null || job.SiteTag != "food" || race?.timeCounter == null) return soil;
        if (job.SiteSlot < job.Site.Capacity - job.Site.NewSlots) return soil;
        return soil * job.Site.Maturity(race.timeCounter.currentYear, MonthOfYear(race.timeCounter));
    }

    // Whether the site's newest slots have yet to give a full crop.
    public static bool Ripening(Site site, RaceManager race) =>
        site.NewSlots > 0 && race.timeCounter != null && site.Maturity(race.timeCounter.currentYear, MonthOfYear(race.timeCounter)) < 1f;

    public static Site OfKind(TileStock stock, string kind) => kind switch
    {
        "field" => stock.Field,
        "pasture" => stock.Pasture,
        "camp" => stock.Camp,
        _ => null,
    };

    // Raised by the founders, with nothing owed.
    public static void Found(Site site, int slots, int year)
    {
        if (site.Capacity >= slots) return;
        site.Capacity = slots;
        site.Peak = Math.Max(site.Peak, slots);
        site.BuiltYear = year;
    }

    // A land building is finished: its slots stand.
    public static void Raised(RaceManager race, Construction construction)
    {
        TileStock stock = Land.Of(race, construction.TileX, construction.TileY);
        if (stock == null) return;
        BuildingDefinition kind = construction.building.Definition;
        Site site = OfKind(stock, kind.SiteKind);
        int year = race.timeCounter?.currentYear ?? 0;
        if (construction.Clears && stock.Forest != Forestry.Cleared)
        {
            // The trees are gone: the tile is farmland now.
            stock.Forest = Forestry.Cleared;
            stock.ClearedYear = year;
            race.jobManager.ClearForest(race, construction.TileX, construction.TileY);
            race.gameManager?.UpdateLand();
        }
        if (kind.SiteKind == "field")
        {
            site.ReadyYear = year + 1;
            site.NewSlots = kind.Slots;
        }
        site.Raising = Math.Max(0, site.Raising - kind.Slots);
        site.Capacity += kind.Slots;
        site.Peak = Math.Max(site.Peak, site.Capacity);
        site.IdleMonths = 0;
        site.BuiltYear = year;
    }

    // Woodland being cleared for a plot: its standing wood goes to the settlement's store in step with the work.
    public static void Fell(RaceManager race, Town town, Construction construction, int before, int done)
    {
        TileStock stock = Land.Of(race, construction.TileX, construction.TileY);
        int left = construction.totalToConstruct - before;
        if (stock == null || done <= 0 || left <= 0) return;
        double felled = Math.Floor(done >= left ? stock.Wood : stock.Wood * done / left);
        stock.Wood -= felled;
        stock.WoodTaken += felled;
        town.Store.Wood += (int)felled;
    }

    // Once a month: a site not fully worked for GraceMonths loses its top slot. A slot someone works is never taken.
    public static void Month(RaceManager race, IReadOnlyList<Job> jobs)
    {
        var worked = new Dictionary<Site, int>();
        foreach (Job job in jobs)
        {
            if (job.Site == null) continue;
            int hands = job.AssignedCharacter != null && job.SiteSlot < job.Site.Capacity ? 1 : 0;
            worked[job.Site] = worked.GetValueOrDefault(job.Site) + hands;
        }
        foreach (var (site, hands) in worked)
        {
            // A crop still coming in has nothing to work yet, so it doesn't count as neglect.
            if (!site.Standing || Ripening(site, race)) continue;
            // A resting slot has nobody on it by design: it is not neglect. A field resting whole keeps its count as it was.
            int resting = Enumerable.Range(0, site.Capacity).Count(site.Rests);
            if (resting == site.Capacity) continue;
            // A pasture with animals on it is in use, however few herd them.
            if (hands >= site.Capacity - resting || site.Herd?.Animals > 0) { site.IdleMonths = 0; continue; }
            if (++site.IdleMonths < GraceMonths) continue;
            // A resting top slot stays. Its worker, if any, stays too; the slot goes the first month it is free.
            if (site.Rests(site.Capacity - 1)) continue;
            if (jobs.Any(j => j.Site == site && j.SiteSlot == site.Capacity - 1 && j.AssignedCharacter != null)) continue;
            site.IdleMonths = 0;
            site.Capacity--;
            if (site.NewSlots > 0) site.NewSlots--;
        }
    }
}
