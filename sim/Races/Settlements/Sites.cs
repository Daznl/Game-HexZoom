using System;
using System.Collections.Generic;
using System.Linq;

// Fields, pasture and camps are built (docs/DECISIONS.md, "built land"): a slot on one costs wood from the settlement's store and
// worker-days on the spot, stands for as long as people use it, and falls to ruin a slot at a time once left idle for a year.
// Raising a ruined slot again costs a share of a new one. Nothing here is drawn from the jobs: the picture reads the sites.
public static class Sites
{
    // Wood and worker-days to raise one slot.
    public const int FieldWood = 10, FieldDays = 6, PastureWood = 20, PastureDays = 8, CampWood = 4, CampDays = 2;
    // A slot that stood before costs this share of that to raise again.
    public const float RepairShare = 0.4f;
    // Months a slot may stand unused before it falls into ruin.
    public const int GraceMonths = 36;
    // The first settlers' land: the best few tiles this near a new settlement start with a slot of each use the race knows, raised by the founders.
    public const int FoundersReach = 2, FoundersPlots = 3, FoundersSlots = 1;

    public static Site Of(TileStock stock, string tag) => tag switch
    {
        "food" => stock.Field,
        "herd" => stock.Pasture,
        "forage" or "game" => stock.Camp,
        _ => null,
    };

    private static (int wood, int days) Cost(Site site, string tag) => tag switch
    {
        "food" => (FieldWood, FieldDays),
        "herd" => (PastureWood, PastureDays),
        _ => (CampWood, CampDays),
    };

    // Raised by the founders, with nothing owed.
    public static void Found(Site site, int slots, int year)
    {
        if (site.Capacity >= slots) return;
        site.Capacity = site.Building = site.Peak = Math.Max(site.Peak, slots);
        site.BuiltYear = year;
    }

    // Orders the slot a job works raised, paying the wood from the town's store. False if it can't be paid.
    public static bool Order(RaceManager race, Town town, Job job)
    {
        Site site = job.Site;
        if (site == null || job.SiteSlot < site.Building) return true;
        (int wood, int days) = Cost(site, job.SiteTag);
        float share = job.SiteSlot < site.Peak ? RepairShare : 1f;
        int cost = (int)Math.Ceiling(wood * share);
        if (BuildingMaterial.Stock(town.Store, BuildingMaterial.Wood) < cost) return false;
        BuildingMaterial.Take(ref town.Store, BuildingMaterial.Wood, cost);
        Ledger.Out(race, TradeMaterial.Wood, Ledger.Built, cost);
        site.Building = job.SiteSlot + 1;
        site.LaborLeft += days * share;
        return true;
    }

    // A day of a worker's work on a slot that is still being raised.
    public static void Work(RaceManager race, Job job)
    {
        Site site = job.Site;
        site.LaborLeft -= 1f;
        site.UsedThisMonth++;
        if (site.LaborLeft > 0f) return;
        site.LaborLeft = 0f;
        site.Capacity = site.Building;
        site.Peak = Math.Max(site.Peak, site.Capacity);
        site.BuiltYear = race.timeCounter?.currentYear ?? 0;
    }

    // Once a month: what was used keeps standing; a site that held more than its people used for a year loses its top slot.
    public static void Month(RaceManager race, IEnumerable<Job> jobs)
    {
        foreach (Job job in jobs)
            if (job.Site != null && job.AssignedCharacter != null && job.SiteSlot < job.Site.Capacity) job.Site.UsedThisMonth++;
        var seen = new HashSet<Site>();
        foreach (Job job in jobs)
        {
            Site site = job.Site;
            if (site == null || !seen.Add(site) || !site.Standing) continue;
            bool used = site.UsedThisMonth >= site.Capacity || site.Building > site.Capacity;
            site.UsedThisMonth = 0;
            if (used) { site.IdleMonths = 0; continue; }
            if (++site.IdleMonths < GraceMonths) continue;
            site.IdleMonths = 0;
            // The top slot's worker, if any, goes (it is the least productive).
            Job top = jobs.FirstOrDefault(j => j.Site == site && j.SiteSlot == site.Capacity - 1);
            if (top?.AssignedCharacter != null) continue;
            site.Capacity--;
            site.Building = site.Capacity;
        }
    }
}
