using System;
using System.Collections.Generic;
using System.Linq;

// Fields, pasture and camps are buildings (buildings.json, category Land; docs/DECISIONS.md 106 on). The settlement's builders raise
// them from its wood (LandPlanner, BuildingManager), they stay on the tile (Site), and a job there takes one built slot. Nothing here
// is drawn from the jobs: the picture reads the sites.
//
// Land left unworked goes back to the wild by stages (package L5, docs/DECISIONS.md 150 on): neglected (still standing, anyone
// may take it up again), scrub and young forest (lost until brought back, for less than new land costs), and then wild, when
// the site is gone and a tile cleared out of woodland grows its trees again.
public enum SlotState { Standing, Neglected, Scrub, Young }

public static class Sites
{
    public static readonly string[] Kinds = { "field", "pasture", "camp", "fishing", "logging", "mine", "quarry", "orchard", "racks", "goldmine" };
    // Land that brings food: it grows by the surplus and allowance rules, and its builders come before everything (LandPlanner).
    public static bool Feeds(string kind) => kind is "field" or "pasture" or "camp" or "fishing" or "orchard";
    // The years before a new orchard bears.
    public const int OrchardYears = 6;
    // Each shaft of a mine goes deeper: a slot costs this much more than the one before it.
    public const float DeepShaft = 0.5f;
    // Months unworked before a slot shows as neglected (at once for a pasture without a herd or a dug-out seam), goes to
    // scrub, to young forest, and is wild again.
    public const int NeglectedAfter = 12, ScrubAfter = 5 * 12, YoungAfter = 20 * 12, WildAfter = 40 * 12;
    // A camp's count runs further before it shows: hunters leave thinned ground and are back within months, and a camp that
    // lost and raised its tents each time flickered. Half a year on hunted-out ground.
    public const int CampNeglectedAfter = 30;
    // A hunted-out camp counts this many months a month up to scrub and then this many, so it is scrub in 1 year, young forest
    // in about 3 and wild in about 5 and a half.
    private const int HuntedToScrub = 5, HuntedAfter = 8;
    // What bringing a slot back costs, as a share of building it new.
    public const float ScrubCost = 0.4f, YoungCost = 0.8f;
    // The first settlers' land: at most this many plots this near a new settlement start with a slot.
    public const int FoundersReach = 2, FoundersPlots = 3, FoundersSlots = 1;

    // The built land a kind of work on a tile needs (null: none yet).
    public static Site Of(TileStock stock, string tag) => tag switch
    {
        "food" => stock.Field,
        "herd" => stock.Pasture,
        "forage" or "game" => stock.Camp,
        "fish" => stock.Fishing,
        "main wood" or "bonus wood" => stock.Logging,
        "main ore" or "bonus ore" => stock.Mine,
        "gold and silver" => stock.GoldMine,
        "luxury resource" => stock.Quarry,
        "orchard" => stock.Orchard,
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
        if (job.Site == null || job.SiteTag is not ("food" or "orchard") || race?.timeCounter == null) return soil;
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
        "fishing" => stock.Fishing,
        "logging" => stock.Logging,
        "mine" => stock.Mine,
        "quarry" => stock.Quarry,
        "orchard" => stock.Orchard,
        "racks" => stock.Racks,
        "goldmine" => stock.GoldMine,
        _ => null,
    };

    // A mine or quarry with nothing left to dig.
    public static bool DugOut(TileStock stock, Site site) =>
        site == stock.Mine && stock.Ore < 1 || site == stock.Quarry && stock.Stone < 1 || site == stock.GoldMine && stock.Precious < 1;

    // A camp whose game has been hunted thin.
    public static bool HuntedOut(TileStock stock, Site site) =>
        site == stock.Camp && stock.Animals != 0 && stock.GameTaken > 0 && Land.Catch(stock) < Land.WorthHunting;

    // What has become of a slot (below Peak; resting by rotation is Site.Rests, apart from this).
    public static SlotState StateOf(TileStock stock, Site site, int slot)
    {
        int months = slot < site.NeglectMonths.Count ? site.NeglectMonths[slot] : 0;
        if (slot >= site.Capacity) return months >= YoungAfter ? SlotState.Young : SlotState.Scrub;
        bool atOnce = site == stock.Pasture && site.Herd.Animals == 0 || DugOut(stock, site);
        // One threshold a kind, whatever the game is doing this month, so that the state can't swing back and forth.
        return months >= (atOnce ? 1 : site == stock.Camp ? CampNeglectedAfter : NeglectedAfter) ? SlotState.Neglected : SlotState.Standing;
    }

    // The share of a new plot's cost that raising `slots` more slots takes, in materials and in labour. Young forest has to be
    // cleared again, which on land that was woodland takes `woodland` times the labour.
    public static (float materials, float labour) Share(TileStock stock, Site site, int slots, float woodland)
    {
        float materials = 0f, labour = 0f;
        for (int slot = site.Capacity; slot < site.Capacity + slots; slot++)
        {
            float cost = slot >= site.Peak ? 1f : StateOf(stock, site, slot) == SlotState.Young ? YoungCost : ScrubCost;
            bool clear = cost == YoungCost && (site == stock.Field || site == stock.Orchard) && stock.ClearedYear >= 0;
            float deep = site == stock.Mine || site == stock.GoldMine ? 1f + DeepShaft * slot : 1f;
            materials += cost * deep;
            labour += (clear ? cost * woodland : cost) * deep;
        }
        return (materials / slots, labour / slots);
    }

    // A slot left unworked is neglected at once (a plague's idle land). False if it already was.
    public static bool Neglect(Site site, int slot)
    {
        while (site.NeglectMonths.Count < site.Peak) site.NeglectMonths.Add(0);
        if (site.NeglectMonths[slot] >= NeglectedAfter) return false;
        site.NeglectMonths[slot] = NeglectedAfter;
        return true;
    }

    // A slot is destroyed: neglected, and not to be worked for some months (a flood).
    public static void Spoil(Site site, int slot, int months)
    {
        Neglect(site, slot);
        while (site.Spoiled.Count <= slot) site.Spoiled.Add(0);
        site.Spoiled[slot] = months;
    }

    // The slots from `from` to `to` have just been built or brought back.
    private static void Fresh(Site site, int from, int to)
    {
        for (int i = from; i < Math.Min(to, site.NeglectMonths.Count); i++) site.NeglectMonths[i] = 0;
        for (int i = from; i < Math.Min(to, site.Spoiled.Count); i++) site.Spoiled[i] = 0;
    }

    // Raised by the founders, with nothing owed.
    public static void Found(Site site, int slots, int year)
    {
        if (site.Capacity >= slots) return;
        Fresh(site, site.Capacity, slots);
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
        if (kind.SiteKind is "field" or "orchard")
        {
            site.ReadyYear = year + (kind.SiteKind == "orchard" ? OrchardYears : 1);
            site.NewSlots = kind.Slots;
        }
        site.Raising = Math.Max(0, site.Raising - kind.Slots);
        Fresh(site, site.Capacity, site.Capacity + kind.Slots);
        site.Capacity += kind.Slots;
        site.Peak = Math.Max(site.Peak, site.Capacity);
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

    // The trees of a tile are gone: there is nothing left to log there.
    public static void Remove(Site site)
    {
        site.Capacity = site.Peak = site.Raising = site.NewSlots = 0;
        site.NeglectMonths.Clear();
        site.Spoiled.Clear();
        site.ReadyYear = site.BuiltYear = -1;
    }

    // Once a month for the whole world, before the races' months, so that land nobody is left to work ages too. A worked slot
    // starts again from nothing; a resting one and a crop still coming in keep their count; a pasture with a herd somebody
    // owns is in use, however few tend it.
    public static void Month(GameManager game, RaceDataHolder holder, TimeCounter clock)
    {
        List<RaceManager> races = holder?.raceManagersList.Where(r => r.jobManager != null && r.aliveCharacters.Characters.Count > 0).ToList()
                                  ?? new List<RaceManager>();
        var worked = new HashSet<(Site, int)>();
        // Tiles with anyone at work: drying racks are tended by whoever works there.
        var peopled = new HashSet<(int, int)>();
        foreach (RaceManager race in races)
            foreach (Job job in race.jobManager.Jobs)
            {
                if (job.AssignedCharacter == null) continue;
                if (job.OnTile) peopled.Add((job.TileX, job.TileY));
                if (job.Site != null) worked.Add((job.Site, job.SiteSlot));
            }
        int year = clock.currentYear, month = MonthOfYear(clock);

        // In a fixed order, as a tile going back to woodland changes the races' jobs.
        foreach (TileStock stock in game.Land.Tiles.Values.Where(s => s.AnyBuilt)
                                                          .OrderBy(s => s.X).ThenBy(s => s.Y).ToList())
        {
            RaceManager owner = races.FirstOrDefault(r => r.jobManager.IsWorked(stock.X, stock.Y));
            bool owned = owner != null;
            if (stock.Field.Peak > 0 && owner?.technology?.Knows("agriculture") == true) stock.Field.Farmed = true;
            bool wild = false;
            foreach (Site site in stock.AllSites)
                if (site.Peak > 0) wild |= Age(stock, site, worked, owned, year, month, site == stock.Racks && peopled.Contains((stock.X, stock.Y)));
            if (wild) Rewild(game, races, stock);
        }
    }

    // A month on one site. Returns whether it has just gone wild.
    private static bool Age(TileStock stock, Site site, HashSet<(Site, int)> worked, bool owned, int year, int month, bool tended)
    {
        List<int> months = site.NeglectMonths;
        while (months.Count < site.Peak) months.Add(0);
        bool herded = owned && site.Herd?.Animals > 0 || tended;
        bool hunted = HuntedOut(stock, site);
        bool ripening = site.NewSlots > 0 && site.Maturity(year, month) < 1f;
        for (int i = 0; i < site.Spoiled.Count; i++)
            if (site.Spoiled[i] > 0) site.Spoiled[i]--;
        for (int i = 0; i < site.Peak; i++)
        {
            if (i < site.Capacity)
            {
                if (herded || worked.Contains((site, i))) { months[i] = 0; continue; }
                if (owned && site.Rests(i) || ripening && i >= site.Capacity - site.NewSlots) continue;
            }
            int step = !hunted ? 1 : months[i] < ScrubAfter ? HuntedToScrub : HuntedAfter;
            months[i] = Math.Min(WildAfter, months[i] + step);
        }

        // Standing slots are lost from the top. One somebody works has a count of nothing, so it is never taken.
        while (site.Capacity > 0 && months[site.Capacity - 1] >= ScrubAfter)
        {
            site.Capacity--;
            if (site.NewSlots > 0) site.NewSlots--;
        }
        site.Resting = Math.Min(site.Resting, site.Capacity);
        if (site.Capacity == 0) site.Fallow = false;

        // What is being brought back stays until it is done; nobody will finish it on land nobody works.
        if (!owned) site.Raising = 0;
        if (site.Raising > 0) return false;
        while (site.Peak > site.Capacity && months[site.Peak - 1] >= WildAfter)
        {
            months.RemoveAt(--site.Peak);
        }
        if (site.Peak > 0) return false;

        months.Clear();
        site.Spoiled.Clear();
        site.ReadyYear = site.BuiltYear = -1;
        site.NewSlots = site.CropDays = site.CropYears = site.Resting = site.RestFrom = 0;
        site.Wear = site.RestOwed = 0;
        site.Farmed = false;
        return true;
    }

    // With nothing left built on a tile cleared out of woodland, the forest is kept again: its trees regrow (Land.Month) and
    // the races that work the tile get its woodland jobs back.
    private static void Rewild(GameManager game, List<RaceManager> races, TileStock stock)
    {
        if (stock.Forest != Forestry.Cleared || stock.WoodFull <= 0) return;
        foreach (Site site in stock.AllSites)
            if (site.Peak > 0 || site.Raising > 0) return;
        stock.Forest = Forestry.Kept;
        stock.ClearedYear = stock.ClearingYear = -1;
        game.Land.Regrowing.Add(stock);
        if (game.globalMap != null && game.globalMap.TryGetValue(new MapData.GenericCoordinate(stock.X, stock.Y), out MapData.Block block))
        {
            // Clearing only unmarks the trees; what kinds grew here is still in the block's richness.
            block.hasWood = block.resourcesAmount[2] > 0;
            block.hasBonusWood = block.resourcesAmount[3] > 0;
        }
        foreach (RaceManager race in races) race.jobManager.Rewild(race, stock.X, stock.Y);
        game.UpdateLand();
    }
}
