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
        site.Raising = Math.Max(0, site.Raising - kind.Slots);
        site.Capacity += kind.Slots;
        site.Peak = Math.Max(site.Peak, site.Capacity);
        site.IdleMonths = 0;
        site.BuiltYear = race.timeCounter?.currentYear ?? 0;
    }

    // Once a month: a site not fully worked for GraceMonths loses its top slot. A slot someone works is never taken.
    public static void Month(IReadOnlyList<Job> jobs)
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
            if (!site.Standing) continue;
            if (hands >= site.Capacity) { site.IdleMonths = 0; continue; }
            if (++site.IdleMonths < GraceMonths) continue;
            // The top slot's worker, if any, stays; the slot goes the first month it is free.
            if (jobs.Any(j => j.Site == site && j.SiteSlot == site.Capacity - 1 && j.AssignedCharacter != null)) continue;
            site.IdleMonths = 0;
            site.Capacity--;
        }
    }
}
