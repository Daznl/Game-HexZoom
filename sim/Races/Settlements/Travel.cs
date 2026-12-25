using System;
using System.Collections.Generic;
using System.Linq;

// Where a person is when not at home: on the road (with a position every day), or staying in
// another settlement or at a settlement being founded (see docs/TRAVEL.md, "Going places").
public class Whereabouts
{
    // Where they are staying or heading: another settlement, a site being founded, or home.
    public Town Town;
    public TownConstruction Site;
    public bool Home;
    public bool OnTheWay;
    public int FromX, FromY, ToX, ToY, DepartDay, ArriveDay;
    // Food carried to unload on arrival (beyond what they eat on the road, packed when they left).
    public int Food;
    public string Why;

    public string Destination => Home ? "home" : Site != null ? Site.town.Name : Town?.Name;

    // Where on the map they are on a day: along the straight line while on the road.
    public (int x, int y) Position(int today, IGrid grid)
    {
        if (!OnTheWay) return (ToX, ToY);
        float f = ArriveDay <= DepartDay ? 1f : Math.Clamp((today - DepartDay) / (float)(ArriveDay - DepartDay), 0f, 1f);
        return grid.Along(FromX, FromY, ToX, ToY, f);
    }
}

// Nothing happens at a distance at once: people go to their work and their new homes on foot or by
// boat, taking days, and eat from the food they carry; while away they eat where they are. People
// away (and scouts and porters) are in AliveCharacters.OnExpedition: they take no other work there.
public class Travel
{
    private readonly RaceManager race;
    public Dictionary<Character, Whereabouts> Away { get; } = new Dictionary<Character, Whereabouts>();

    // Days of food a builder brings to a site being founded, on top of the road's.
    public const int SiteFoodDays = 30;
    // A household moving house takes its share of its old settlement's food, at most this many years' eating each.
    public const float CarriedYears = 1f;

    public Travel(RaceManager race) { this.race = race; }

    private int Eat => Math.Max(1, race.raceProperties.FoodConsumption);

    // ---- Where people are ----

    public bool IsAway(Character c) => Away.ContainsKey(c);

    public bool IsAt(Character c, Town town) =>
        Away.TryGetValue(c, out var w) ? !w.OnTheWay && w.Site == null && w.Town == town : Settlements.HomeOf(c, race) == town;

    public bool IsAtSite(Character c, TownConstruction site) =>
        Away.TryGetValue(c, out var w) && !w.OnTheWay && w.Site == site;

    // The settlement a person is in today (living there, or staying there from elsewhere); null
    // while on the road, at a site being founded, scouting or carrying.
    public Town SettlementOf(Character c)
    {
        if (Away.TryGetValue(c, out var w)) return w.OnTheWay || w.Site != null ? null : w.Town;
        return race.aliveCharacters.OnExpedition.Contains(c) ? null : Settlements.HomeOf(c, race);
    }

    // Where a person can meet others today: the settlement they are in, the site being founded they
    // are building, the scouting party, porters or carriers they travel with, or (travelling alone)
    // their tile on the road. Two people meet when their spots are the same (Equals); people in
    // settlements also meet those of nearby settlements (MeetingPlaces).
    public object MeetingSpot(Character c)
    {
        if (Away.TryGetValue(c, out var w))
        {
            if (!w.OnTheWay) return (object)w.Site ?? w.Town;
            return w.Position(race.timeCounter.totalDays, race.Grid);
        }
        if (!race.aliveCharacters.OnExpedition.Contains(c)) return Settlements.HomeOf(c, race);
        return (object)race.explorationManager?.expeditionManager?.expeditions.FirstOrDefault(e => e.Members.Contains(c))
               ?? (object)race.buildingManager.SupplyRuns.FirstOrDefault(r => r.Porters.Contains(c))
               ?? race.market.Caravans.FirstOrDefault(r => r.Carriers.Contains(c));
    }

    // People meet those in their own settlement and in settlements within this many days' walk
    // (neighbours at markets and festivals).
    public const float MeetDays = 5f;
    private readonly Dictionary<Town, HashSet<Town>> neighbours = new Dictionary<Town, HashSet<Town>>();

    // The settlements whose people those in a settlement meet, itself included. Kept for the month
    // (Moved clears it), so finding partners doesn't walk the map every time.
    public HashSet<Town> MeetingPlaces(Town town)
    {
        if (neighbours.TryGetValue(town, out var set)) return set;
        set = new HashSet<Town> { town };
        // No tile of the way takes less than this, so settlements further off in steps are skipped
        // without walking the route.
        float pace = ExpeditionManager.DaysPerTile(race.technology);
        float fastest = race.technology?.Knows("rafts") == true ? Math.Min(pace, ExpeditionManager.WaterDaysPerTile) : pace;
        foreach (Town other in race.buildingManager.AllTowns)
        {
            int steps = race.Grid.Steps(other.Location.x, other.Location.y, town.Location.x, town.Location.y);
            if (other == town || steps * fastest > MeetDays) continue;
            if (Founding.RouteDays(race, town.Location.x, town.Location.y, other.Location.x, other.Location.y) <= MeetDays) set.Add(other);
        }
        neighbours[town] = set;
        return set;
    }

    // Where a person is on the map today. Workers on the land are on their job's tile (the walk
    // there and back is in their day's stamina, see TRAVEL.md); everyone else at home is in their
    // settlement. Worked out when asked, nothing is kept or updated daily.
    public (int x, int y) Position(Character c) => Locate(c).position;

    // "In Toramere", "Farming at 46,57, 2 tiles from Toramere", "At the site of Yarhill",
    // "On the way to Yarhill from Toramere (day 3 of 9), at 120,44"
    public string Describe(Character c) => Locate(c).text;

    private ((int x, int y) position, string text) Locate(Character c)
    {
        int today = race.timeCounter.totalDays;
        if (race.aliveCharacters.OnExpedition.Contains(c) && !Away.ContainsKey(c))
        {
            Expedition party = race.explorationManager?.expeditionManager?.expeditions.FirstOrDefault(e => e.Members.Contains(c));
            if (party != null) return ((party.X, party.Y), $"Scouting, at {party.X},{party.Y}");
            SupplyRun run = race.buildingManager.SupplyRuns.FirstOrDefault(r => r.Porters.Contains(c));
            if (run != null)
            {
                var (x, y) = run.Position(today, race);
                return ((x, y), $"Carrying supplies {(run.Delivered ? "back from" : "to")} {run.Site.town.Name}, at {x},{y}");
            }
            Caravan caravan = race.market.Caravans.FirstOrDefault(r => r.Carriers.Contains(c));
            if (caravan != null) return (caravan.Position(today, race.Grid), caravan.Describe(today, race.Grid));
        }
        if (Away.TryGetValue(c, out var w))
        {
            if (!w.OnTheWay) return ((w.ToX, w.ToY), w.Site != null ? $"At the site of {w.Site.town.Name}" : $"In {w.Town.Name} ({w.Why})");
            var (px, py) = w.Position(today, race.Grid);
            return ((px, py), $"On the way {(w.Home ? "home" : "to " + w.Destination)} ({w.Why}), day {today - w.DepartDay + 1} of {Math.Max(1, w.ArriveDay - w.DepartDay)}, at {px},{py}");
        }
        Town home = Settlements.HomeOf(c, race);
        Job job = c.Data.job;
        if (job != null && job.OnTile && (job.TileX != home.Location.x || job.TileY != home.Location.y))
        {
            int steps = race.Grid.Steps(job.TileX, job.TileY, home.Location.x, home.Location.y);
            return ((job.TileX, job.TileY), $"{Working(job.ResourceType)} at {job.TileX},{job.TileY}, {steps} {(steps == 1 ? "tile" : "tiles")} from {home.Name}");
        }
        return ((home.Location.x, home.Location.y), $"In {home.Name}");
    }

    private static string Working(GameResource resource) => resource switch
    {
        GameResource.MainFood => "Farming",
        GameResource.BonusFood => "Hunting",
        GameResource.Fish => "Fishing",
        GameResource.Herd => "Herding",
        GameResource.MainWood or GameResource.BonusWood => "Cutting wood",
        GameResource.MainOre or GameResource.BonusOre => "Mining",
        GameResource.LuxuryResource => "Quarrying rare stones",
        GameResource.Precious => "Digging gold and silver",
        _ => "Working",
    };

    // People eating from each settlement's store today: those living there and there, and those
    // staying there from elsewhere (builders). People on the road eat what they carry; builders at a
    // site eat the site's food (Founding).
    public Dictionary<Town, int> Eaters(Dictionary<Town, int> census)
    {
        var eaters = new Dictionary<Town, int>(census);
        foreach (Character c in race.aliveCharacters.OnExpedition)
        {
            Town home = Settlements.HomeOf(c, race);
            eaters[home] = Math.Max(0, eaters.GetValueOrDefault(home) - 1);
        }
        foreach (Whereabouts w in Away.Values)
        {
            if (!w.OnTheWay && w.Site == null && w.Town != null) eaters[w.Town] = eaters.GetValueOrDefault(w.Town) + 1;
        }
        return eaters;
    }

    // ---- Daily ----

    public void Day()
    {
        int today = race.timeCounter.totalDays;
        foreach (Character dead in Away.Keys.Where(c => c.Data.deathCause != DeathCause.None).ToList())
        {
            Ledger.Out(race, TradeMaterial.Food, "lost with the dead on the road", Away[dead].Food);
            Leave(dead);
        }

        // Where each builder's work is.
        var workAt = new Dictionary<Character, (Town town, TownConstruction site)>();
        foreach (TownConstruction site in race.buildingManager.Foundings)
            foreach (Job job in site.jobs)
                if (job.AssignedCharacter != null) workAt[job.AssignedCharacter] = (null, site);
        foreach (Town town in race.buildingManager.AllTowns)
            foreach (Construction construction in town.constructionsInProgress)
                foreach (Job job in construction.jobs)
                    if (job.AssignedCharacter != null) workAt[job.AssignedCharacter] = (town, null);

        // Arrivals.
        foreach (var (c, w) in Away.Where(kv => kv.Value.OnTheWay && today >= kv.Value.ArriveDay).ToList()) Arrive(c, w);

        // Builders set out for their work; those away with no work there (or heading for work they
        // no longer have) go home.
        foreach (var (c, (town, site)) in workAt)
        {
            if (c.Data.deathCause != DeathCause.None) continue;
            bool there = site != null ? IsAtSite(c, site) : IsAt(c, town);
            bool going = Away.TryGetValue(c, out var w) && w.OnTheWay && !w.Home && w.Site == site && w.Town == (site == null ? town : null);
            if (there || going) continue;
            if (site == null && Away.TryGetValue(c, out var heading) && heading.OnTheWay && heading.Home && Settlements.HomeOf(c, race) == town) continue;
            Go(c, town, site, site != null ? "to build" : "to build");
        }
        foreach (var (c, w) in Away.ToList())
        {
            if (w.Home) continue;
            bool wanted = workAt.TryGetValue(c, out var place) && place.site == w.Site && (w.Site != null || place.town == w.Town);
            if (!wanted) Go(c, null, null, "work done");
        }
    }

    // Monthly, after households move: people whose home is now another settlement set out for it,
    // carrying their share of the old one's food.
    public void Moved()
    {
        // Settlements and the ways between them may have changed: who meets whom is worked out afresh.
        neighbours.Clear();
        var census = Settlements.Census(race);
        var movers = new Dictionary<(Town from, Town to), List<Character>>();
        foreach (Character c in race.aliveCharacters.Characters)
        {
            Town home = Settlements.HomeOf(c, race);
            if (c.FedBy == null) { c.FedBy = home; continue; }
            if (c.FedBy == home || Away.ContainsKey(c) || race.aliveCharacters.OnExpedition.Contains(c)) continue;
            var key = (c.FedBy, home);
            if (!movers.TryGetValue(key, out var list)) movers[key] = list = new List<Character>();
            list.Add(c);
        }
        int yearEach = (int)(Eat * race.timeCounter.daysInYear * CarriedYears);
        foreach (var ((from, to), people) in movers)
        {
            // Their share of the store as it was, counting them among its people.
            int before = census.GetValueOrDefault(from) + people.Count;
            int share = (int)((long)Math.Max(0, from.Store.Food) * people.Count / Math.Max(1, before));
            // Whole food each, so none is lost in the sharing out.
            int carried = Math.Min(share, people.Count * yearEach) / people.Count * people.Count;
            from.Store.Food -= carried;
            foreach (Character c in people)
            {
                Depart(c, from.Location.x, from.Location.y, ref from.Store, to.Location.x, to.Location.y, null, null, home: true, "moving house", carried / people.Count);
            }
        }
    }

    // ---- Setting out and arriving ----

    // From where the person is now to a settlement, a site, or (both null) home.
    private void Go(Character c, Town town, TownConstruction site, string why)
    {
        int today = race.timeCounter.totalDays;
        Town home = Settlements.HomeOf(c, race);
        bool toHome = town == null && site == null || town == home && site == null;
        int toX = site != null ? site.location.x : (toHome ? home : town).Location.x;
        int toY = site != null ? site.location.y : (toHome ? home : town).Location.y;

        int fromX, fromY;
        if (Away.TryGetValue(c, out var now))
        {
            (fromX, fromY) = now.Position(today, race.Grid);
            if (now.OnTheWay)
            {
                // Turning round on the road: the food they carry comes with them.
                StartTrip(c, fromX, fromY, toX, toY, town, site, toHome, why, now.Food);
                return;
            }
            if (now.Site != null)
            {
                ref ResourceStruct store = ref now.Site.Built ? ref now.Site.town.Store : ref now.Site.Stock;
                Depart(c, fromX, fromY, ref store, toX, toY, toHome ? null : town, site, toHome, why);
            }
            else Depart(c, fromX, fromY, ref now.Town.Store, toX, toY, toHome ? null : town, site, toHome, why);
            return;
        }
        Depart(c, home.Location.x, home.Location.y, ref home.Store, toX, toY, toHome ? null : town, site, toHome, why);
    }

    // Packs food for the road from the store where they are (and, for a site being founded, some
    // to stay on) and sets out.
    private void Depart(Character c, int fromX, int fromY, ref ResourceStruct store, int toX, int toY, Town town, TownConstruction site, bool home, string why, int carried = 0)
    {
        int days = (int)Math.Ceiling(Founding.RouteDays(race, fromX, fromY, toX, toY));
        int road = Math.Min(Math.Max(0, store.Food), days * Eat);
        store.Food -= road;
        Ledger.Out(race, TradeMaterial.Food, Ledger.Eaten, road);
        int stay = 0;
        if (site != null)
        {
            stay = Math.Min(Math.Max(0, store.Food), SiteFoodDays * Eat);
            store.Food -= stay;
        }
        StartTrip(c, fromX, fromY, toX, toY, town, site, home, why, stay + carried);
    }

    private void StartTrip(Character c, int fromX, int fromY, int toX, int toY, Town town, TownConstruction site, bool home, string why, int food)
    {
        int today = race.timeCounter.totalDays;
        int days = (int)Math.Ceiling(Founding.RouteDays(race, fromX, fromY, toX, toY));
        var w = new Whereabouts
        {
            Town = town, Site = site, Home = home, OnTheWay = true, Why = why, Food = food,
            FromX = fromX, FromY = fromY, ToX = toX, ToY = toY, DepartDay = today, ArriveDay = today + days,
        };
        Away[c] = w;
        race.aliveCharacters.OnExpedition.Add(c);
        if (days == 0) Arrive(c, w);
    }

    private void Arrive(Character c, Whereabouts w)
    {
        w.OnTheWay = false;
        if (w.Home)
        {
            Town home = Settlements.HomeOf(c, race);
            if (w.ToX != home.Location.x || w.ToY != home.Location.y)
            {
                // Home changed on the way (a partner met on the road): on to the new one, food and all.
                StartTrip(c, w.ToX, w.ToY, home.Location.x, home.Location.y, null, null, true, w.Why, w.Food);
                return;
            }
            home.Store.Food += w.Food;
            c.FedBy = home;
            Leave(c);
            return;
        }
        if (w.Site != null)
        {
            if (w.Site.Built) w.Site.town.Store.Food += w.Food;
            else if (w.Site.Abandoned) Ledger.Out(race, TradeMaterial.Food, "left at an abandoned site", w.Food);
            else w.Site.Stock.Food += w.Food;
        }
        else w.Town.Store.Food += w.Food;
        w.Food = 0;
    }

    private void Leave(Character c)
    {
        Away.Remove(c);
        race.aliveCharacters.OnExpedition.Remove(c);
    }
}
