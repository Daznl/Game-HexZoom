using System;
using System.Collections.Generic;
using System.Linq;
using static MapData;

// One tier of settlement: only a name, read off what the place is (see Settlements.TierOf).
public class SettlementTier
{
    public int Level;
    public string Name;
    public int People;          // residents from which a place with its functions is called this
}

// Settlements: how many each can feed, water and warm (its capacity), what overcrowding does, and what it is called.
// A settlement has no cap, but above its capacity its people fall ill more, bring in less food, have fewer children and
// suffer more accidents, steeply. See docs/EXPLORATION_AND_SETTLEMENTS.md.
public static class Settlements
{
    public static readonly IReadOnlyList<SettlementTier> Tiers = new List<SettlementTier>
    {
        new SettlementTier { Level = 1, Name = "Camp",       People = 0 },
        new SettlementTier { Level = 2, Name = "Village",    People = 30 },
        new SettlementTier { Level = 3, Name = "Town",       People = 120 },    // with a market, and enough town work (TownShare)
        new SettlementTier { Level = 4, Name = "City",       People = 500 },    // and a defensive work
        new SettlementTier { Level = 5, Name = "Great City", People = 2000 },   // and a harbour or road hub
    };

    // ---- Capacity ----

    // What water holds: what springs and streams give anyone, each well, and a river, lake or coast beside the place.
    public const float BaseWater = 60f, WaterPerWell = 120f, WatersideWater = 200f;
    // No place holds fewer than a camp's people, whatever its figures say: a band just arrived or a camp just founded has
    // brought in nothing yet, and lives off the land round it.
    public const float MinCapacity = 30f;
    // A place above this share of its capacity is pressed; pressed this long, it sends settlers to found (ExplorationManager).
    public const float PressureShare = 0.85f;
    public const int PressureMonths = 36;
    // Months of food brought in and bought that the food support is averaged over.
    public const int FoodMonths = 12;

    // The people the settlement can support: the smallest of food, water and fuel (as last measured, see Measure).
    public static float Capacity(Town town) =>
        Math.Max(MinCapacity, Math.Min(town.FoodSupport, Math.Min(town.WaterSupport, town.FuelSupport)));

    // Which of the three is the smallest.
    public static string Limit(Town town) =>
        town.WaterSupport <= town.FoodSupport && town.WaterSupport <= town.FuelSupport ? "water"
        : town.FuelSupport <= town.FoodSupport ? "fuel" : "food";

    public static bool Pressed(Town town) => town.PressedMonths >= PressureMonths;

    // A river, lake or sea on the settlement's tile or beside it.
    public static bool IsWaterside(Town town, RaceManager race)
    {
        if (race.gameManager?.globalMap == null) return false;
        IGrid grid = race.Grid;
        bool Water(int x, int y)
        {
            Block block = race.gameManager.BlockAt(x, y);
            return block != null && (block.isRiver || block.isCoast || block.isLake || ExpeditionManager.IsWater(block));
        }
        if (grid.Contains(town.Location.x, town.Location.y) && Water(town.Location.x, town.Location.y)) return true;
        foreach (var (x, y) in grid.Touching(town.Location.x, town.Location.y))
            if (Water(x, y)) return true;
        return false;
    }

    public static int Wells(Town town) => town.Works.Count(b => b.Definition.Id == "well");

    // Water binds and the place is filling it: another well would let it hold more.
    public static bool WantsWell(Town town) =>
        town.Headcount > PressureShare * town.WaterSupport && town.WaterSupport <= Math.Min(town.FoodSupport, town.FuelSupport);

    // Takes the month's food figures and works out the three supports.
    private static void MeasureSupports(Town town, RaceManager race)
    {
        TownFood food = town.FoodState;
        food.Yields.Enqueue(food.BaseFoodProductionRate);
        while (food.Yields.Count > FoodMonths) food.Yields.Dequeue();
        food.Imports.Enqueue(food.ImportedThisMonth);
        while (food.Imports.Count > FoodMonths) food.Imports.Dequeue();
        food.ImportedThisMonth = 0f;

        // Food a day: what its workers bring in, and what caravans bring.
        float daily = food.Yields.Average() + food.Imports.Average() / Math.Max(1, race.timeCounter.daysInMonth);
        town.FoodSupport = daily / Math.Max(1, race.raceProperties.FoodConsumption) / food.Rations(1);
        town.WaterSupport = BaseWater + WaterPerWell * Wells(town) + (IsWaterside(town, race) ? WatersideWater : 0f);
        MeasureFuel(town, race);
    }

    // Fuel: what the forests within reach regrow, less what is lost hauling it in, the brush, straw and dung of its other land, and the
    // wood bought and brought in over the last year. Its households gather their firewood themselves, out of the nearest forests that
    // have any to give (decision 283); what those don't give is burnt from its store, and wanted from market (Market.StandingOf).
    private static void MeasureFuel(Town town, RaceManager race)
    {
        town.WoodImports.Enqueue(town.WoodImportedThisMonth);
        while (town.WoodImports.Count > FoodMonths) town.WoodImports.Dequeue();
        town.WoodImportedThisMonth = 0f;
        // Without land stocks (some tests) fuel is no limit.
        if (race.gameManager?.Land == null)
        {
            town.FuelSupport = float.MaxValue;
            town.FuelShortfall = 0f;
            return;
        }
        float each = Forests.FuelPerPerson(race, town), other = (float)race.jobManager.OtherFuel(race, town);
        float local = (float)race.jobManager.HauledRegrowth(race, town) + other;
        float bought = town.WoodImports.Average() * 12f;
        town.FuelSupport = (local + bought) / each;
        town.FuelShortfall = Math.Max(0f, town.Headcount * each - local);
        float wanted = (float)Math.Ceiling(Math.Max(0f, town.Headcount * each - other) / 12f);
        float gathered = race.jobManager.GatherFirewood(race, town, wanted);
        Ledger.Out(race, TradeMaterial.Wood, "burnt for fuel", gathered);

        // What the forests didn't give this month goes on the fire from the store, but not the wood its building sites still owe.
        float owed = town.constructionsInProgress.Sum(c => Math.Max(0, c.CostOf(BuildingMaterial.Wood) - c.paid.GetValueOrDefault(BuildingMaterial.Wood)));
        float spare = BuildingMaterial.Stock(town.Store, BuildingMaterial.Wood) - owed;
        int burnt = (int)Math.Max(0f, Math.Min(wanted - gathered, spare));
        if (burnt <= 0) return;
        BuildingMaterial.Take(ref town.Store, BuildingMaterial.Wood, burnt);
        Ledger.Out(race, TradeMaterial.Wood, "burnt for fuel", burnt);
    }

    // ---- Town life ----

    // Towns are unhealthy before they are full (package S4): from this share of capacity, in places of town size, births fall
    // and illness rises, in step with how full the place is, up to MaxStrain. Wells halve it, and sanitation halves it again.
    public const int CrowdedPeople = 120;
    public const float StrainShare = 0.6f;
    public const float MaxStrain = 1.5f;
    // At strain 1 (a town just full, with neither): half the births lost, and twice the everyday illness.
    public const float StrainBirths = 0.5f, StrainIllness = 1f;

    public static float UrbanStrain(Town town, RaceManager race)
    {
        if (town.Headcount < CrowdedPeople) return 0f;
        float full = town.Headcount / Capacity(town);
        float strain = Math.Clamp((full - StrainShare) / (1f - StrainShare), 0f, MaxStrain);
        if (race.technology?.Knows("wells") == true) strain /= 2f;
        if (race.technology?.Knows("sanitation") == true) strain /= 2f;
        return strain;
    }

    public static float StrainBirthFactor(Town town) => Math.Max(0.25f, 1f - StrainBirths * town.CrowdStrain);
    public static float StrainIllnessFactor(Town town) => 1f + StrainIllness * town.CrowdStrain;

    // ---- The tier ----

    public static bool HasMarket(Town town) => town.Has("marketplace") || town.Has("trading_post");
    public static bool HasDefence(Town town) => town.Has("palisade") || town.Has("stone_walls") || town.Has("warded_walls") || town.Has("castle");

    // The share of its workers that must live by crafts, trade, services or mining before a place is a town (decision 287). A big
    // village that farms is still a village, and a small stop on a road that lives by its travellers becomes a town.
    public const float TownShare = 0.25f;

    // What a place of this many people, functions and town work is called, 1 to 5. Each name needs those below it.
    public static int TierOf(int people, bool market, bool defence, bool hub, float townWork)
    {
        if (people < Tiers[1].People) return 1;
        if (people < Tiers[2].People || !market || townWork < TownShare) return 2;
        if (people < Tiers[3].People || !defence) return 3;
        if (people < Tiers[4].People || !hub) return 4;
        return 5;
    }

    public static int TierOf(Town town) =>
        TierOf(town.Headcount, HasMarket(town), HasDefence(town), town.Has("harbour") || town.RoadHub, town.TownWork);

    public static SettlementTier Tier(Town town) => Tiers[TierOf(town) - 1];

    // Roads leaving the settlement's tile in this many directions make it a hub.
    public const int HubRoads = 3;

    // The share of the gold and silver in a settlement's store that is gone each year: worn away, buried with the dead, or hidden
    // and never found again. Two in a hundred, as historians reckon for old coinages (decision 288).
    public const float PreciousLoss = 0.02f;

    private static void LosePrecious(Town town, RaceManager race)
    {
        int lost = (int)Math.Round(Math.Max(0, town.Store.Precious) * PreciousLoss);
        if (lost <= 0) return;
        town.Store.Precious -= lost;
        Ledger.Out(race, TradeMaterial.Precious, "worn, buried and hidden", lost);
    }

    private static bool IsRoadHub(Town town, RaceManager race)
    {
        var links = race.gameManager?.roadLinks;
        if (links == null || !race.Grid.Contains(town.Location.x, town.Location.y)) return false;
        int bits = links[town.Location.x, town.Location.y], roads = 0;
        for (; bits != 0; bits &= bits - 1) roads++;
        return roads >= HubRoads;
    }

    // Land round a settlement its people keep explored: further the more of them there are.
    public static int KnownRadius(int people) => people < 100 ? 5 : people < 500 ? 6 : people < 2000 ? 7 : 8;

    public static bool IsCapital(Town town, RaceManager race) => race.Capital == town;

    // People living in the settlement, housed or homeless (a homeless household stays where it
    // last lived; the first homeless, before any houses, are the capital's).
    public static int People(Town town, RaceManager race)
    {
        int people = town.Residents;
        foreach (LivingGroup group in race.livingTogetherManager.LivingGroups)
        {
            if (!group.IsHoused && (group.Town ?? race.Capital) == town) people += group.Members.Count;
        }
        return people;
    }

    // Everyone's settlement at once: people per settlement (every settlement listed).
    public static Dictionary<Town, int> Census(RaceManager race)
    {
        var census = new Dictionary<Town, int>();
        foreach (Town town in race.buildingManager.AllTowns) census[town] = town.Residents;
        Town capital = race.Capital;
        foreach (LivingGroup group in race.livingTogetherManager.LivingGroups)
        {
            if (group.IsHoused) continue;
            Town town = group.Town ?? capital;
            census[town] = census.GetValueOrDefault(town) + group.Members.Count;
        }
        return census;
    }

    // People over capacity (1 = just full; 2 = twice as many).
    public static float Overcrowding(Town town, RaceManager race) => People(town, race) / Capacity(town);

    // The drawbacks, by how overcrowded a settlement is. None up to 1; at 1.5x, 2x and 3x:
    //   food -10 %, -25 %, -50 %;  births -10 %, -25 %, -50 %;  accidents x1.25, x1.5, x2.5;
    //   illness x1.5, x2, x3 (see HealthManager.Crowding).
    public static float FoodLoss(float over) => Math.Min(0.8f, Curve(over, 0.1f, 0.25f, 0.5f));
    public static float BirthLoss(float over) => Math.Min(0.9f, Curve(over, 0.1f, 0.25f, 0.5f));
    public static float AccidentFactor(float over) => 1f + Math.Min(4f, Curve(over, 0.25f, 0.5f, 1.5f));
    public static float IllnessFactor(float over) => Math.Clamp(over, 1f, 3f);

    // Straight lines through (1, 0), (1.5, a), (2, b) and (3, c), carrying on beyond 3.
    private static float Curve(float over, float a, float b, float c)
    {
        if (over <= 1f) return 0f;
        if (over <= 1.5f) return a * (over - 1f) / 0.5f;
        if (over <= 2f) return a + (b - a) * (over - 1.5f) / 0.5f;
        return b + (c - b) * (over - 2f);
    }

    // A settlement beside water (sea, lake or river mouth): it can have a landing or a harbour.
    public static bool IsCoastal(Town town, RaceManager race)
    {
        var map = race.gameManager?.globalMap;
        if (map == null) return false;
        IGrid grid = race.Grid;
        // The settlement's own tile counts too (a river mouth).
        if (grid.Contains(town.Location.x, town.Location.y) && ExpeditionManager.IsWater(race.gameManager.BlockAt(town.Location.x, town.Location.y))) return true;
        foreach (var (x, y) in grid.Touching(town.Location.x, town.Location.y))
        {
            if (ExpeditionManager.IsWater(race.gameManager.BlockAt(x, y))) return true;
        }
        return false;
    }

    // Whether boats put out from the settlement: it has a landing or a harbour.
    public static bool HasDock(Town town) => town.Has("landing") || town.Has("harbour");

    // The settlement a person lives in (a homeless household's last one; else the capital).
    public static Town HomeOf(Character character, RaceManager race)
    {
        LivingGroup group = character.Data.LivingGroup;
        return group?.CurrentHome?.Town ?? group?.Town ?? race.Capital;
    }

    // ---- Moving (monthly) ----

    // Households move to the sister settlement with the most work going spare, and live there
    // (homeless until a house is built, see HousingPlanner) and work its land, when
    //   - they have no work, and their settlement has none for them: idle people beyond this
    //     share of a settlement's workers (at least MinIdle) are more than people between jobs;
    //   - or their settlement's land barely feeds it (food outlook under PoorOutlook) while the
    //     other's feeds it well (over GoodOutlook): a few households a month (HungryShare).
    public const float IdleShareBeforeMoving = 0.05f;
    public const int MinIdle = 2;
    public const float PoorOutlook = 1.25f;
    public const float GoodOutlook = 1.5f;
    public const float HungryShare = 0.02f;

    public static int Migrate(RaceManager race)
    {
        var towns = race.buildingManager.AllTowns;
        if (towns.Count < 2) return 0;
        var away = race.aliveCharacters.OnExpedition;
        var idle = new Dictionary<Town, int>();
        var workers = new Dictionary<Town, int>();
        foreach (Character c in race.aliveCharacters.Workers)
        {
            if (away.Contains(c)) continue;
            Town home = HomeOf(c, race);
            workers[home] = workers.GetValueOrDefault(home) + 1;
            if (c.Data.job == null) idle[home] = idle.GetValueOrDefault(home) + 1;
        }
        // Work going spare in each settlement: its own open jobs beyond its own idle people.
        var open = new Dictionary<Town, int>();
        foreach (Job job in race.jobManager.availableJobs)
        {
            if (job.Town != null && JobManager.IsOpen(job, race)) open[job.Town] = open.GetValueOrDefault(job.Town) + 1;
        }
        int Spare(Town t) => open.GetValueOrDefault(t) - idle.GetValueOrDefault(t);

        var census = Census(race);
        int moved = 0;
        foreach (Town from in towns)
        {
            int excess = Spare(from) >= 0 ? 0 : idle.GetValueOrDefault(from) - Math.Max(MinIdle, (int)(workers.GetValueOrDefault(from) * IdleShareBeforeMoving));
            bool hungry = excess <= 0 && from.FoodState.FoodOutlook < PoorOutlook;
            if (hungry) excess = Math.Max(1, (int)(census.GetValueOrDefault(from) * HungryShare));
            if (excess <= 0) continue;
            // Households whose workers are mostly idle, the most idle first; for land that can't
            // feed them, any household with workers, the smallest first.
            var households = race.livingTogetherManager.LivingGroups
                .Where(g => g.Members.Count > 0 && (g.CurrentHome?.Town ?? g.Town ?? race.Capital) == from)
                .Select(g => (group: g, idle: g.Members.Count(m => m.Data.job == null && race.aliveCharacters.Workers.Contains(m)),
                              working: g.Members.Count(m => m.Data.job != null)))
                .Where(h => (hungry ? h.idle + h.working > 0 : h.idle > 0 && h.idle >= h.working) && !h.group.Members.Any(away.Contains))
                .OrderByDescending(h => h.idle).ThenBy(h => h.group.Members.Count).ToList();
            foreach (var (group, idleHere, workingHere) in households)
            {
                if (excess <= 0) break;
                Town to = towns.Where(t => t != from && t.FamineYears < Shocks.FamineYearsToLeave && !LifeCycle.Failing(t) && (!hungry || t.FoodState.FoodOutlook > GoodOutlook)).OrderByDescending(Spare).FirstOrDefault();
                int hands = idleHere + (hungry ? workingHere : 0);
                if (to == null || Spare(to) < hands) break;
                Migration.Move(group, from, to);
                idle[from] = idle.GetValueOrDefault(from) - idleHere;
                idle[to] = idle.GetValueOrDefault(to) + hands;
                excess -= hungry ? group.Members.Count : idleHere;
                moved += group.Members.Count;
            }
        }
        return moved + DrawIn(race, census, Spare, idle);
    }

    // ---- Arrivals (monthly, package S4) ----

    // The share of its people a town takes in from the villages in a month, where it has work going spare and room.
    public const float ArrivalShare = 0.004f;

    // Households leave villages for the town that pays best (the fullest purse a head, see Wealth), a household a village
    // a month at most, so that towns, which lose more than they bear, are kept up.
    private static int DrawIn(RaceManager race, Dictionary<Town, int> census, Func<Town, int> spare, Dictionary<Town, int> idle)
    {
        var towns = race.buildingManager.AllTowns;
        float Pay(Town t) => t.Wealth / Math.Max(1, census.GetValueOrDefault(t));
        Town city = towns.Where(t => census.GetValueOrDefault(t) >= CrowdedPeople && census.GetValueOrDefault(t) < Capacity(t)
                                     && t.FamineYears == 0 && !LifeCycle.Failing(t) && spare(t) > 0)
                         .OrderByDescending(Pay).FirstOrDefault();
        if (city == null) return 0;
        var away = race.aliveCharacters.OnExpedition;
        IGrid grid = race.Grid;
        int wanted = (int)Math.Ceiling(census[city] * ArrivalShare), moved = 0;
        foreach (Town village in towns.Where(t => t != city && census.GetValueOrDefault(t) > MinCapacity
                                                  && census.GetValueOrDefault(t) < CrowdedPeople && Pay(t) < Pay(city))
                                      .OrderBy(t => grid.Steps(t.Location.x, t.Location.y, city.Location.x, city.Location.y)))
        {
            if (moved >= wanted) break;
            int room = spare(city);
            var household = race.livingTogetherManager.LivingGroups
                .Where(g => g.Members.Count > 0 && Migration.Of(g, race) == village && !g.Members.Any(away.Contains))
                .Select(g => (group: g, hands: g.Members.Count(m => race.aliveCharacters.Workers.Contains(m))))
                .Where(h => h.hands > 0 && h.hands <= room)
                .OrderBy(h => h.group.Members.Count).FirstOrDefault();
            if (household.group == null) continue;
            Migration.Move(household.group, village, city);
            // They are looking for work there now.
            idle[city] = idle.GetValueOrDefault(city) + household.hands;
            moved += household.group.Members.Count;
        }
        return moved;
    }

    // ---- Measuring (monthly) ----

    // Each settlement's workers with a job, and those of them who live by town work: crafts, services, ore, stone and gold.
    // Builders and scouts count as neither: they come from field and workshop alike.
    private static Dictionary<Town, (int town, int all)> Employed(RaceManager race)
    {
        var found = new Dictionary<Town, (int town, int all)>();
        foreach (Job job in race.jobManager?.activeJobs ?? new List<Job>())
        {
            if (job.AssignedCharacter == null || job.ResourceType is GameResource.Builder or GameResource.Explorer) continue;
            Town home = HomeOf(job.AssignedCharacter, race);
            if (home == null) continue;
            bool townWork = job.ResourceType is GameResource.Craft or GameResource.Service or GameResource.MainOre or GameResource.BonusOre
                or GameResource.LuxuryResource or GameResource.Precious;
            var (town, all) = found.GetValueOrDefault(home);
            found[home] = (town + (townWork ? 1 : 0), all + 1);
        }
        return found;
    }

    // How far below a name's people a place must fall before it is told that it shrank, so one on the line isn't told of
    // every month.
    public const float ShrankShare = 0.8f;

    // Each settlement's people, capacity and pressure. Returns those whose name has changed, for the race's log.
    public static List<(Town town, bool rose)> Measure(RaceManager race)
    {
        var changes = new List<(Town, bool)>();
        var census = Census(race);
        var employed = Employed(race);
        foreach (Town town in race.buildingManager.AllTowns)
        {
            town.Headcount = census.GetValueOrDefault(town);
            town.RoadHub = IsRoadHub(town, race);
            // Over about a year, so that a name doesn't come and go with the season.
            float share = employed.TryGetValue(town, out var hands) ? hands.town / (float)hands.all : 0f;
            town.TownWork += (share - town.TownWork) / 12f;
            MeasureSupports(town, race);
            if (race.timeCounter.currentMonth % 12 == 0) LosePrecious(town, race);
            town.CrowdStrain = UrbanStrain(town, race);
            town.PressedMonths = town.Headcount > PressureShare * Capacity(town) ? town.PressedMonths + 1 : 0;

            int radius = KnownRadius(town.Headcount);
            if (radius > town.ExploredRadius)
            {
                town.ExploredRadius = radius;
                race.explorationManager?.ExploreAround(town.Location.x, town.Location.y, radius);
            }

            int level = town.TownLevel;
            if (level > town.ToldLevel) changes.Add((town, true));
            else if (level < town.ToldLevel && town.Headcount < ShrankShare * Tiers[town.ToldLevel - 1].People) changes.Add((town, false));
            else continue;
            town.ToldLevel = level;
        }
        return changes;
    }

    // ---- The drawbacks, worked out monthly for the whole race ----

    // Share of the race's food lost to overcrowding: each settlement's loss, weighted by its people.
    public static float RaceFoodFactor(RaceManager race)
    {
        int total = race.aliveCharacters.Characters.Count;
        if (total == 0) return 1f;
        float lost = 0f;
        foreach (Town town in race.buildingManager.AllTowns)
        {
            lost += People(town, race) * FoodLoss(Overcrowding(town, race));
        }
        return Math.Max(0.2f, 1f - lost / total);
    }

    // ---- Names ----

    private static readonly string[] Starts = { "Ash", "Bar", "Cal", "Dun", "El", "Fen", "Gar", "Hal", "Ir", "Kel", "Lin", "Mor", "Nor", "Os", "Pen", "Rav", "Sel", "Tor", "Ul", "Vor", "Wen", "Yar" };
    private static readonly string[] Middles = { "", "", "", "a", "e", "i", "o", "en", "ar", "il" };
    private static readonly string[] Ends = { "mere", "ford", "holm", "by", "wick", "stead", "dale", "ton", "moor", "brook", "hill", "fell", "wood", "haven", "gate" };

    // A settlement name, the same for the same race and number every run.
    public static string Name(RaceManager race, int number)
    {
        var rng = new Random(race.InstanceId * 7919 + number * 104729);
        string name = Starts[rng.Next(Starts.Length)] + Middles[rng.Next(Middles.Length)] + Ends[rng.Next(Ends.Length)];
        return name;
    }

    public static string Describe(Town town) => $"{town.Name} ({Tier(town).Name.ToLowerInvariant()})";

    // The map marker for a settlement: its tier, with a gold border for the capital.
    public static string MarkerSprite(Town town, RaceManager race) => Tier(town).Name.Replace(" ", "") + (IsCapital(town, race) ? "Capital" : "");
}
