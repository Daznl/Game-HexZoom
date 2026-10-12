using System;
using System.Collections.Generic;
using System.Linq;
using RaceProgression.Compat;
using static MapData;

// A new settlement is built on its site like a building (see docs/FOUNDING.md): labour and wood,
// used in step with the work from what has got there. Builders travel there (Travel), bringing
// food to live on, and stay until it is done, eating the site's food; porters carry wood and more
// food from the nearest settlements that can spare them, as many trips as it takes. The work goes
// on with what has arrived and waits when the site runs out. Builders with nothing to build with
// and forest round the site fell their own wood.
public static class Founding
{
    public const int Labour = 2000;
    public const int Wood = 100;
    // Porters keep this many days of food at the site for its builders.
    public const int FoodDays = 60;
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
    // The site's builder jobs outrank most work, so the monthly reshuffle leaves its builders there.
    public const int BuilderPriority = 40;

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

    // Builders at the site eat its food, and those fed build with the wood that is there.
    private static void Build(RaceManager race, TownConstruction site, int today)
    {
        int assigned = 0, onSite = 0;
        foreach (Job job in site.jobs)
        {
            Character c = job.AssignedCharacter;
            if (c == null) continue;
            assigned++;
            if (race.travel.IsAtSite(c, site)) onSite++;
        }
        site.BuildersOnSite = onSite;
        site.BuildersOnTheWay = assigned - onSite;
        if (onSite == 0) return;

        int eat = Math.Max(1, race.raceProperties.FoodConsumption);
        int fed = Math.Min(onSite, Math.Max(0, site.Stock.Food) / eat);
        site.Stock.Food -= fed * eat;
        Ledger.Out(race, TradeMaterial.Food, Ledger.Eaten, fed * eat);
        site.Eaten += fed * eat;
        site.HungryBuilders = onSite - fed;
        if (fed == 0) return;

        int work = fed * race.raceProperties.Stamina;
        int done = Pay(site, work, race.gameManager?.Ledger);
        if (done < work && site.Stock.Wood <= 0 && ForestNear(race, site))
        {
            // Nothing to build with: those idle fell trees round the site (from its forests).
            int idle = (work - done) / Math.Max(1, race.raceProperties.Stamina);
            site.Stock.Wood += Fell(race, site, idle * FellPerDay);
        }
        site.WaitingForMaterials = done < work;
        site.progress += done;
        if (done > 0) site.LastWorkDay = today;
    }

    // Wood is used in step with the work, as for a building (BuildingManager.PayForWork).
    public static int Pay(TownConstruction site, int work, WorldLedger ledger = null)
    {
        int labour = site.totalToConstruct;
        int paid = site.Paid.GetValueOrDefault(BuildingMaterial.Wood);
        int target = Math.Min(site.progress + work, labour);
        target = Math.Min(target, (int)((long)(paid + site.Stock.Wood) * labour / Wood));
        target = Math.Max(target, site.progress);
        int owed = (int)(((long)Wood * target + labour - 1) / labour) - paid;
        if (owed > 0)
        {
            site.Stock.Wood -= owed;
            site.Paid[BuildingMaterial.Wood] = paid + owed;
            ledger?.Out(TradeMaterial.Wood, Ledger.Built, owed);
        }
        return target - site.progress;
    }

    // Wood felled from the forests within FellRadius of the site (as much as they give, down to
    // each forest's floor); without a map, what was wanted.
    private static int Fell(RaceManager race, TownConstruction site, int wanted)
    {
        var map = race.gameManager?.globalMap;
        if (map == null) return wanted;
        int got = 0;
        for (int dx = -FellRadius; dx <= FellRadius && got < wanted; dx++)
        {
            for (int dy = -FellRadius; dy <= FellRadius && got < wanted; dy++)
            {
                int x = site.location.x + dx, y = site.location.y + dy;
                if (!map.TryGetValue(new GenericCoordinate(x, y), out Block b) || !(b.hasWood || b.hasBonusWood)) continue;
                TileStock stock = Land.Of(race, x, y);
                if (stock != null) got += (int)Land.Take(race.gameManager.Land, stock, GameResource.MainWood, wanted - got, race.gameManager.Ledger);
            }
        }
        return got;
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

    // Food the site should hold: FoodDays for each of its builder jobs.
    public static int FoodWanted(RaceManager race, TownConstruction site) =>
        site.jobs.Count * FoodDays * Math.Max(1, race.raceProperties.FoodConsumption);

    // Still to be sent: wood the site needs beyond what it has used, holds and has on the way;
    // food to bring its larder up to FoodWanted.
    public static int Outstanding(RaceManager race, TownConstruction site, string material)
    {
        int onTheWay = race.buildingManager.SupplyRuns.Where(r => r.Site == site && !r.Delivered).Sum(r => r.Carrying(material));
        return material == BuildingMaterial.Wood
            ? Math.Max(0, Wood - site.Paid.GetValueOrDefault(BuildingMaterial.Wood) - site.Stock.Wood - onTheWay)
            : Math.Max(0, FoodWanted(race, site) - site.Stock.Food - onTheWay);
    }

    // Porters set out from the nearest settlement that can spare what the site still needs, with
    // food for the road there and back.
    private static void Dispatch(RaceManager race, TownConstruction site, int today)
    {
        if (race.buildingManager.SupplyRuns.Count(r => r.Site == site && !r.Delivered) >= MaxRuns) return;
        int wood = Outstanding(race, site, BuildingMaterial.Wood), food = Outstanding(race, site, TradeMaterial.Food);
        if (wood <= 0 && food <= 0) return;
        Town from = race.buildingManager.AllTowns
            .Where(t => !race.buildingManager.SupplyRuns.Any(r => r.Site == site && r.From == t && !r.Delivered))
            .Where(t => (wood > 0 && Spare(t, BuildingMaterial.Wood) > 0) || (food > 0 && Spare(t, TradeMaterial.Food) > 0))
            .OrderBy(t => RouteDays(race, t.Location.x, t.Location.y, site.location.x, site.location.y))
            .FirstOrDefault(t => HasPorter(race, t));
        if (from == null) return;

        bool byBoat = CrossesWater(race, from.Location.x, from.Location.y, site.location.x, site.location.y)
                      && race.technology?.Knows("rafts") == true;
        int load = Load(race, byBoat);
        int sendWood = Math.Min(wood, Spare(from, BuildingMaterial.Wood));
        int sendFood = Math.Min(food, Spare(from, TradeMaterial.Food));
        int porters = Math.Min(MaxPorters, (sendWood + sendFood + load - 1) / load);
        var run = new SupplyRun { Site = site, From = from, DepartDay = today };
        for (int i = 0; i < porters; i++)
        {
            if (!TakePorter(race, from, "Carry supplies", run.Porters, run.Jobs)) break;
        }
        if (run.Porters.Count == 0) return;
        int days = Math.Max(1, (int)Math.Ceiling(RouteDays(race, from.Location.x, from.Location.y, site.location.x, site.location.y)));
        // Their own food for the road there and back comes out of the store first.
        int road = Math.Min(Math.Max(0, from.Store.Food), 2 * days * run.Porters.Count * Math.Max(1, race.raceProperties.FoodConsumption));
        from.Store.Food -= road;
        Ledger.Out(race, TradeMaterial.Food, Ledger.Eaten, road);
        // What they can carry, wood first (the work can't start without it).
        int room = run.Porters.Count * load;
        run.Wood = Math.Min(sendWood, room);
        run.Food = Math.Max(0, Math.Min(Math.Min(sendFood, room - run.Wood), from.Store.Food));
        BuildingMaterial.Take(ref from.Store, BuildingMaterial.Wood, run.Wood);
        from.Store.Food -= run.Food;
        run.ArriveDay = today + days;
        run.HomeDay = today + 2 * days;
        race.buildingManager.SupplyRuns.Add(run);
        site.RunsSent++;
    }

    // Takes someone at home in the settlement off their work to carry (idle people first, then work
    // other than food, then food work) and gives them a carrying job; false when nobody can go.
    public static bool TakePorter(RaceManager race, Town from, string jobName, List<Character> porters, List<Job> jobs)
    {
        Character porter = race.aliveCharacters.UnEmployed.FirstOrDefault(c => !race.aliveCharacters.OnExpedition.Contains(c) && Settlements.HomeOf(c, race) == from)
            ?? race.jobManager.TakeWorkerFrom(race, j => !JobManager.IsFood(j.ResourceType) && j.ResourceType != GameResource.Builder && j.ResourceType != GameResource.Explorer, from)
            ?? race.jobManager.TakeWorkerFrom(race, j => JobManager.IsFood(j.ResourceType), from);
        if (porter == null) return false;
        var job = new Job(jobName, GameResource.Explorer, 0, 0, null) { Town = from };
        race.jobManager.AddJob(job);
        race.jobManager.AssignJob(race, porter, job);
        race.aliveCharacters.OnExpedition.Add(porter);
        porters.Add(porter);
        jobs.Add(job);
        return true;
    }

    // Porters who died on the way are struck off (what they carried goes on with the others).
    public static void StrikeOffDead(RaceManager race, List<Character> porters)
    {
        foreach (Character c in porters.Where(c => c.Data.deathCause != DeathCause.None).ToList())
        {
            porters.Remove(c);
            race.aliveCharacters.OnExpedition.Remove(c);
        }
    }

    // Porters home again: their carrying jobs end and they look for work.
    public static void ReleasePorters(RaceManager race, List<Character> porters, List<Job> jobs)
    {
        foreach (Job job in jobs) race.jobManager.RemoveJob(race, job);
        foreach (Character c in porters) race.aliveCharacters.OnExpedition.Remove(c);
    }

    // Whether anyone at home in the settlement could carry: someone idle, or on work a porter may be taken from.
    private static bool HasPorter(RaceManager race, Town town)
    {
        var away = race.aliveCharacters.OnExpedition;
        return race.aliveCharacters.UnEmployed.Any(c => !away.Contains(c) && Settlements.HomeOf(c, race) == town)
               || race.jobManager.activeJobs.Any(j => j.Town == town && j.AssignedCharacter != null && !away.Contains(j.AssignedCharacter)
                                                      && j.ResourceType != GameResource.Builder && j.ResourceType != GameResource.Explorer);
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
            StrikeOffDead(race, run.Porters);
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
            ReleasePorters(race, run.Porters, run.Jobs);
            race.buildingManager.SupplyRuns.Remove(run);
        }
    }

    // A site nobody has worked for years is given up; what is there stays there.
    public static bool GivenUp(RaceManager race, TownConstruction site) =>
        race.timeCounter.totalDays - (site.LastWorkDay ?? site.StartDay ?? race.timeCounter.totalDays) > AbandonDays;

    // "Yarhill: 40% built, wood 40/100, food for 25 days; 3 builders there, 2 on the way; 1 load on the road"
    public static string Describe(RaceManager race, TownConstruction site)
    {
        int loads = race.buildingManager.SupplyRuns.Count(r => r.Site == site && !r.Delivered);
        int eat = Math.Max(1, race.raceProperties.FoodConsumption);
        string food = site.BuildersOnSite == 0 ? $"food {site.Stock.Food}" : $"food for {site.Stock.Food / (eat * site.BuildersOnSite)} days";
        string hungry = site.HungryBuilders > 0 ? $" ({site.HungryBuilders} hungry)" : "";
        return $"{site.town.Name}: {site.progress * 100 / Math.Max(1, site.totalToConstruct)}% built, wood {site.Paid.GetValueOrDefault(BuildingMaterial.Wood) + site.Stock.Wood}/{Wood}, {food}; "
               + $"{site.BuildersOnSite} builders there{hungry}, {site.BuildersOnTheWay} on the way; {loads} {(loads == 1 ? "load" : "loads")} on the road";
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
    public int DepartDay, ArriveDay, HomeDay;
    public bool Delivered;

    public int Carrying(string material) => material == BuildingMaterial.Wood ? Wood : Food;

    // Where the porters are: along the straight line out, then back.
    public (int x, int y) Position(int today, RaceManager race)
    {
        float f = today < ArriveDay
            ? (today - DepartDay) / (float)Math.Max(1, ArriveDay - DepartDay)
            : 1f - (today - ArriveDay) / (float)Math.Max(1, HomeDay - ArriveDay);
        f = Math.Clamp(f, 0f, 1f);
        return ((int)Math.Round(From.Location.x + (Site.location.x - From.Location.x) * f),
                (int)Math.Round(From.Location.y + (Site.location.y - From.Location.y) * f));
    }
}
