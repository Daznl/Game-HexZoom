using System;
using System.Collections.Generic;
using System.Linq;
using RaceProgression.Compat;
using static MapData;

// A new settlement is built like a building, on its site (see docs/FOUNDING.md). It needs labour,
// wood and food (the builders' rations), all of which have to get there: builders travel from
// their own settlements and work only once they arrive; porters carry the wood and food from the
// nearest settlements that can spare them, as many trips as it takes. The work goes on with what
// has arrived and waits when the site runs out. Builders with nothing to build with and forest
// round the site fell their own wood.
public static class Founding
{
    public const int Labour = 2000;
    public const int Wood = 100;
    // A day's food for each builder-day of work (Stamina 7 a day).
    public const int Food = 300;
    // What a porter carries: on foot, x2 with pack animals, x2 again with carts; by boat at least BoatLoad.
    public const int CarryLoad = 20, BoatLoad = 50;
    public const int MaxPorters = 4;
    // Trips under way to one site at a time.
    public const int MaxRuns = 2;
    // A settlement sends at most this share of its wood or food on one trip.
    public const float SendShare = 0.25f;
    // Wood a builder on site fells in a day instead of building, when the site has none and forest
    // is within FellRadius tiles.
    public const int FellPerDay = 3, FellRadius = 2;
    // A site with no work done for this long is given up.
    public const int AbandonDays = 5 * 360;

    public static readonly string[] Materials = { BuildingMaterial.Wood, TradeMaterial.Food };

    public static int Cost(string material) => material == BuildingMaterial.Wood ? Wood : Food;

    public static int Stock(TownConstruction site, string material) =>
        material == BuildingMaterial.Wood ? site.Stock.Wood : site.Stock.Food;

    // ---- Travel ----

    // Days to go from one place to another along the straight line: land at the race's walking
    // pace over each tile's ground, water at boat pace (twice the walk round without boats).
    public static float RouteDays(RaceManager race, int fromX, int fromY, int toX, int toY)
    {
        var map = race.gameManager?.globalMap;
        TechnologyManager tech = race.technology;
        float pace = ExpeditionManager.DaysPerTile(tech);
        bool boats = tech?.Knows("rafts") == true;
        float days = 0f;
        int x = fromX, y = fromY;
        while (x != toX || y != toY)
        {
            int dx = toX - x, dy = toY - y;
            if (Math.Abs(dx) >= Math.Abs(dy)) x += Math.Sign(dx);
            else y += Math.Sign(dy);
            Block b = null;
            map?.TryGetValue(new GenericCoordinate(x, y), out b);
            if (ExpeditionManager.IsWater(b)) days += boats ? ExpeditionManager.WaterDaysPerTile : 2f * pace;
            else days += pace * ExpeditionManager.TerrainSlowness(b);
        }
        return days;
    }

    public static bool CrossesWater(RaceManager race, int fromX, int fromY, int toX, int toY)
    {
        var map = race.gameManager?.globalMap;
        if (map == null) return false;
        int x = fromX, y = fromY;
        while (x != toX || y != toY)
        {
            int dx = toX - x, dy = toY - y;
            if (Math.Abs(dx) >= Math.Abs(dy)) x += Math.Sign(dx);
            else y += Math.Sign(dy);
            if (map.TryGetValue(new GenericCoordinate(x, y), out Block b) && ExpeditionManager.IsWater(b)) return true;
        }
        return false;
    }

    public static int Load(RaceManager race, bool byBoat)
    {
        int load = CarryLoad;
        if (race.technology?.Knows("husbandry") == true) load *= 2;
        if (race.technology?.Knows("the_wheel") == true) load *= 2;
        return byBoat ? Math.Max(load, BoatLoad) : load;
    }

    // ---- Daily ----

    public static void Day(RaceManager race, TownConstruction site)
    {
        int today = race.timeCounter.totalDays;
        site.StartDay ??= today;
        Recruit(race, site);
        Dispatch(race, site, today);
        Build(race, site, today);
    }

    // The site's builder jobs outrank most work, so the monthly reshuffle leaves its builders there.
    public const int BuilderPriority = 40;

    // The race sends builders to its empty jobs: idle people first, then workers off work other
    // than farming, fishing and herding, from the settlements nearest the site first.
    private static void Recruit(RaceManager race, TownConstruction site)
    {
        var vacant = site.jobs.Where(j => j.AssignedCharacter == null).ToList();
        if (vacant.Count == 0) return;
        var away = race.aliveCharacters.OnExpedition;
        var towns = race.buildingManager.AllTowns
            .OrderBy(t => RouteDays(race, t.Location.x, t.Location.y, site.location.x, site.location.y)).ToList();
        foreach (Job job in vacant)
        {
            Character builder = null;
            foreach (Town town in towns)
            {
                builder = race.aliveCharacters.UnEmployed.FirstOrDefault(c => !away.Contains(c) && Settlements.HomeOf(c, race) == town)
                          ?? race.jobManager.TakeWorkerFrom(race, j => !JobManager.IsFood(j.ResourceType) && j.ResourceType != GameResource.Builder
                                                                       && j.ResourceType != GameResource.Explorer, town);
                if (builder != null) break;
            }
            if (builder == null) return;
            race.jobManager.AssignJob(race, builder, job);
        }
    }

    // Builders on their way arrive; those on site build with what is there.
    private static void Build(RaceManager race, TownConstruction site, int today)
    {
        var onJobs = new HashSet<Character>();
        int onSite = 0;
        foreach (Job job in site.jobs)
        {
            Character c = job.AssignedCharacter;
            if (c == null || !race.jobManager.activeJobs.Contains(job)) continue;
            onJobs.Add(c);
            if (!site.Arrivals.TryGetValue(c, out int arrives))
            {
                Town home = Settlements.HomeOf(c, race);
                arrives = today + (int)Math.Ceiling(RouteDays(race, home.Location.x, home.Location.y, site.location.x, site.location.y));
                site.Arrivals[c] = arrives;
            }
            if (today >= arrives) onSite++;
        }
        // Someone who left the site has to walk back if they return.
        foreach (Character gone in site.Arrivals.Keys.Where(c => !onJobs.Contains(c)).ToList()) site.Arrivals.Remove(gone);
        site.BuildersOnSite = onSite;
        site.BuildersOnTheWay = onJobs.Count - onSite;
        if (onSite == 0) return;

        int work = onSite * race.raceProperties.Stamina;
        int done = Pay(site, work);
        if (done < work && site.Stock.Wood <= 0 && ForestNear(race, site))
        {
            // Nothing to build with: those idle fell trees round the site.
            int idle = (work - done) / Math.Max(1, race.raceProperties.Stamina);
            site.Stock.Wood += idle * FellPerDay;
        }
        site.WaitingForMaterials = done < work;
        site.progress += done;
        if (done > 0) site.LastWorkDay = today;
    }

    // Materials are used in step with the work, as for a building (BuildingManager.PayForWork).
    public static int Pay(TownConstruction site, int work)
    {
        int labour = site.totalToConstruct;
        int target = Math.Min(site.progress + work, labour);
        foreach (string m in Materials)
        {
            int total = Cost(m);
            int affordable = (int)((long)(site.Paid.GetValueOrDefault(m) + Stock(site, m)) * labour / total);
            target = Math.Min(target, affordable);
        }
        target = Math.Max(target, site.progress);
        foreach (string m in Materials)
        {
            int total = Cost(m);
            int owed = (int)(((long)total * target + labour - 1) / labour) - site.Paid.GetValueOrDefault(m);
            if (owed <= 0) continue;
            if (m == BuildingMaterial.Wood) site.Stock.Wood -= owed;
            else site.Stock.Food -= owed;
            site.Paid[m] = site.Paid.GetValueOrDefault(m) + owed;
        }
        return target - site.progress;
    }

    private static bool ForestNear(RaceManager race, TownConstruction site)
    {
        var map = race.gameManager?.globalMap;
        if (map == null) return false;
        for (int dx = -FellRadius; dx <= FellRadius; dx++)
        {
            for (int dy = -FellRadius; dy <= FellRadius; dy++)
            {
                if (map.TryGetValue(new GenericCoordinate(site.location.x + dx, site.location.y + dy), out Block b) && (b.hasWood || b.hasBonusWood)) return true;
            }
        }
        return false;
    }

    // Still to be sent: what the site needs beyond what it has used, holds and has on the way.
    public static int Outstanding(RaceManager race, TownConstruction site, string material) =>
        Math.Max(0, Cost(material) - site.Paid.GetValueOrDefault(material) - Stock(site, material)
                    - race.buildingManager.SupplyRuns.Where(r => r.Site == site && !r.Delivered).Sum(r => r.Carrying(material)));

    // Porters set out from the nearest settlement that can spare what the site still needs.
    private static void Dispatch(RaceManager race, TownConstruction site, int today)
    {
        if (race.buildingManager.SupplyRuns.Count(r => r.Site == site && !r.Delivered) >= MaxRuns) return;
        int wood = Outstanding(race, site, BuildingMaterial.Wood), food = Outstanding(race, site, TradeMaterial.Food);
        if (wood <= 0 && food <= 0) return;
        Town from = race.buildingManager.AllTowns
            .Where(t => !race.buildingManager.SupplyRuns.Any(r => r.Site == site && r.From == t && !r.Delivered))
            .Where(t => (wood > 0 && Spare(t, BuildingMaterial.Wood) > 0) || (food > 0 && Spare(t, TradeMaterial.Food) > 0))
            .OrderBy(t => RouteDays(race, t.Location.x, t.Location.y, site.location.x, site.location.y))
            .FirstOrDefault();
        if (from == null) return;

        bool byBoat = CrossesWater(race, from.Location.x, from.Location.y, site.location.x, site.location.y)
                      && race.technology?.Knows("rafts") == true;
        int load = Load(race, byBoat);
        int sendWood = Math.Min(wood, Spare(from, BuildingMaterial.Wood));
        int sendFood = Math.Min(food, Spare(from, TradeMaterial.Food));
        int porters = Math.Min(MaxPorters, (sendWood + sendFood + load - 1) / load);
        var run = new SupplyRun { Site = site, From = from };
        for (int i = 0; i < porters; i++)
        {
            Character porter = race.aliveCharacters.UnEmployed.FirstOrDefault(c => !race.aliveCharacters.OnExpedition.Contains(c) && Settlements.HomeOf(c, race) == from)
                ?? race.jobManager.TakeWorkerFrom(race, j => !JobManager.IsFood(j.ResourceType) && j.ResourceType != GameResource.Builder && j.ResourceType != GameResource.Explorer, from)
                ?? race.jobManager.TakeWorkerFrom(race, j => JobManager.IsFood(j.ResourceType), from);
            if (porter == null) break;
            var job = new Job("Carry supplies", GameResource.Explorer, 0, 0, null) { Town = from };
            race.jobManager.AddJob(job);
            race.jobManager.AssignJob(race, porter, job);
            race.aliveCharacters.OnExpedition.Add(porter);
            run.Porters.Add(porter);
            run.Jobs.Add(job);
        }
        if (run.Porters.Count == 0) return;
        // What they can carry, wood first (the work can't start without it).
        int room = run.Porters.Count * load;
        run.Wood = Math.Min(sendWood, room);
        run.Food = Math.Min(sendFood, room - run.Wood);
        BuildingMaterial.Take(ref from.Store, BuildingMaterial.Wood, run.Wood);
        from.Store.Food -= run.Food;
        int days = Math.Max(1, (int)Math.Ceiling(RouteDays(race, from.Location.x, from.Location.y, site.location.x, site.location.y)));
        run.ArriveDay = today + days;
        run.HomeDay = today + 2 * days;
        race.buildingManager.SupplyRuns.Add(run);
        site.RunsSent++;
    }

    // What a settlement can send on one trip.
    public static int Spare(Town town, string material) =>
        (int)(SendShare * (material == BuildingMaterial.Wood ? BuildingMaterial.Stock(town.Store, BuildingMaterial.Wood) : Math.Max(0, town.Store.Food)));

    // Porters arrive and unload (at the site, or the settlement once it is built), then walk home.
    public static void UpdateRuns(RaceManager race)
    {
        int today = race.timeCounter.totalDays;
        foreach (SupplyRun run in race.buildingManager.SupplyRuns.ToList())
        {
            foreach (Character c in run.Porters.Where(c => c.Data.deathCause != DeathCause.None).ToList()) run.Porters.Remove(c);
            if (!run.Delivered && today >= run.ArriveDay)
            {
                run.Delivered = true;
                // To the settlement once it is built; home again if the site was given up.
                Town built = run.Site.Built ? run.Site.town : run.Site.Abandoned ? run.From : null;
                if (built != null)
                {
                    built.Store.Wood += run.Wood;
                    built.Store.Food += run.Food;
                }
                else
                {
                    run.Site.Stock.Wood += run.Wood;
                    run.Site.Stock.Food += run.Food;
                }
                run.Site.Delivered[BuildingMaterial.Wood] = run.Site.Delivered.GetValueOrDefault(BuildingMaterial.Wood) + run.Wood;
                run.Site.Delivered[TradeMaterial.Food] = run.Site.Delivered.GetValueOrDefault(TradeMaterial.Food) + run.Food;
            }
            if (today < run.HomeDay) continue;
            foreach (Job job in run.Jobs) race.jobManager.RemoveJob(race, job);
            foreach (Character c in run.Porters) race.aliveCharacters.OnExpedition.Remove(c);
            race.buildingManager.SupplyRuns.Remove(run);
        }
    }

    // A site nobody has worked for years is given up; what is there stays there.
    public static bool GivenUp(RaceManager race, TownConstruction site) =>
        race.timeCounter.totalDays - (site.LastWorkDay ?? site.StartDay ?? race.timeCounter.totalDays) > AbandonDays;

    // "Yarhill: wood 40/100, food 120/300; 3 builders there, 2 on the way; 1 load on the road"
    public static string Describe(RaceManager race, TownConstruction site)
    {
        int Have(string m) => site.Paid.GetValueOrDefault(m) + Stock(site, m);
        int loads = race.buildingManager.SupplyRuns.Count(r => r.Site == site && !r.Delivered);
        return $"{site.town.Name}: {site.progress * 100 / Math.Max(1, site.totalToConstruct)}% built, wood {Have(BuildingMaterial.Wood)}/{Wood}, food {Have(TradeMaterial.Food)}/{Food}; "
               + $"{site.BuildersOnSite} builders there, {site.BuildersOnTheWay} on the way; {loads} {(loads == 1 ? "load" : "loads")} on the road";
    }
}

// Porters carrying wood and food to a settlement being founded.
public class SupplyRun
{
    public TownConstruction Site;
    public Town From;
    public int Wood, Food;
    public readonly List<Character> Porters = new List<Character>();
    public readonly List<Job> Jobs = new List<Job>();
    public int ArriveDay, HomeDay;
    public bool Delivered;

    public int Carrying(string material) => material == BuildingMaterial.Wood ? Wood : Food;
}
