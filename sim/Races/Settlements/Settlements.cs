using System;
using System.Collections.Generic;
using System.Linq;
using static MapData;

// One tier of settlement: a camp rises to a village, a town, a city.
public class SettlementTier
{
    public int Level;
    public string Name;
    public int RisesAt;         // residents needed to rise to this tier
    public string Tech;         // technology the race must know to rise to it (null: none)
    public int Comfortable;     // residents it holds before overcrowding starts
    public int KnownRadius;     // land the settlement keeps explored around it
}

// Settlement tiers and overcrowding. A settlement has no cap, but above its tier's comfortable
// size its people fall ill more, bring in less food, have fewer children and suffer more
// accidents, steeply. Rising a tier lifts the comfortable size; a race that can't rise yet has
// to found new settlements instead. See docs/EXPLORATION_AND_SETTLEMENTS.md.
public static class Settlements
{
    public static readonly IReadOnlyList<SettlementTier> Tiers = new List<SettlementTier>
    {
        new SettlementTier { Level = 1, Name = "Camp",       RisesAt = 0,    Tech = null,           Comfortable = 40,   KnownRadius = 5 },
        new SettlementTier { Level = 2, Name = "Village",    RisesAt = 30,   Tech = "kinship",      Comfortable = 120,  KnownRadius = 5 },
        new SettlementTier { Level = 3, Name = "Town",       RisesAt = 100,  Tech = "chiefdom",     Comfortable = 400,  KnownRadius = 6 },
        new SettlementTier { Level = 4, Name = "City",       RisesAt = 300,  Tech = "code_of_laws", Comfortable = 1200, KnownRadius = 7 },
        new SettlementTier { Level = 5, Name = "Great City", RisesAt = 1000, Tech = null,           Comfortable = 3000, KnownRadius = 8 },
    };
    // A Great City needs either of these.
    public static readonly string[] GreatCityTechs = { "guilds", "feudalism" };

    public const float CapitalFactor = 1.5f;
    public const float RoadsBonus = 0.25f;
    // A settlement below half the population it rose at for this long drops a tier.
    public const int DropAfterYears = 5;

    public static SettlementTier Tier(Town town) => Tiers[Math.Clamp(town.TownLevel, 1, Tiers.Count) - 1];

    // The race's first settlement is its capital.
    public static bool IsCapital(Town town, RaceManager race) => race.buildingManager.StartingTown == town;

    public static int ComfortableSize(Town town, RaceManager race)
    {
        float size = Tier(town).Comfortable;
        if (IsCapital(town, race)) size *= CapitalFactor;
        if (race.technology?.Knows("roads") == true) size *= 1f + RoadsBonus;
        return (int)size;
    }

    // People living in the settlement, housed or homeless (a homeless household stays where it
    // last lived; the first homeless, before any houses, are the capital's).
    public static int People(Town town, RaceManager race)
    {
        int people = town.Residents;
        foreach (LivingGroup group in race.livingTogetherManager.LivingGroups)
        {
            if (!group.IsHoused && (group.Town ?? race.buildingManager.StartingTown) == town) people += group.Members.Count;
        }
        return people;
    }

    // Everyone's settlement at once: people per settlement (every settlement listed).
    public static Dictionary<Town, int> Census(RaceManager race)
    {
        var census = new Dictionary<Town, int>();
        foreach (Town town in race.buildingManager.AllTowns) census[town] = town.Residents;
        Town capital = race.buildingManager.StartingTown;
        foreach (LivingGroup group in race.livingTogetherManager.LivingGroups)
        {
            if (group.IsHoused) continue;
            Town town = group.Town ?? capital;
            census[town] = census.GetValueOrDefault(town) + group.Members.Count;
        }
        return census;
    }

    // Residents over the comfortable size (1 = just full; 2 = twice as many).
    public static float Overcrowding(Town town, RaceManager race) => People(town, race) / (float)Math.Max(1, ComfortableSize(town, race));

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
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                if (map.TryGetValue(new GenericCoordinate(town.Location.x + dx, town.Location.y + dy), out Block b) && ExpeditionManager.IsWater(b)) return true;
            }
        }
        return false;
    }

    // Whether boats put out from the settlement: it has a landing or a harbour.
    public static bool HasDock(Town town) => town.Has("landing") || town.Has("harbour");

    // The settlement a person lives in (a homeless household's last one; else the capital).
    public static Town HomeOf(Character character, RaceManager race)
    {
        LivingGroup group = character.Data.LivingGroup;
        return group?.CurrentHome?.Town ?? group?.Town ?? race.buildingManager.StartingTown;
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
                .Where(g => g.Members.Count > 0 && (g.CurrentHome?.Town ?? g.Town ?? race.buildingManager.StartingTown) == from)
                .Select(g => (group: g, idle: g.Members.Count(m => m.Data.job == null && race.aliveCharacters.Workers.Contains(m)),
                              working: g.Members.Count(m => m.Data.job != null)))
                .Where(h => (hungry ? h.idle + h.working > 0 : h.idle > 0 && h.idle >= h.working) && !h.group.Members.Any(away.Contains))
                .OrderByDescending(h => h.idle).ThenBy(h => h.group.Members.Count).ToList();
            foreach (var (group, idleHere, workingHere) in households)
            {
                if (excess <= 0) break;
                Town to = towns.Where(t => t != from && (!hungry || t.FoodState.FoodOutlook > GoodOutlook)).OrderByDescending(Spare).FirstOrDefault();
                int hands = idleHere + (hungry ? workingHere : 0);
                if (to == null || Spare(to) < hands) break;
                if (group.CurrentHome != null)
                {
                    Building house = group.CurrentHome;
                    house.ClearOccupantGroup();
                    from.OccupiedHouse.Remove(house);
                    if (!from.UnoccupiedHouse.Contains(house)) from.UnoccupiedHouse.Add(house);
                }
                group.Town = to;
                idle[from] = idle.GetValueOrDefault(from) - idleHere;
                idle[to] = idle.GetValueOrDefault(to) + hands;
                excess -= hungry ? group.Members.Count : idleHere;
                moved += group.Members.Count;
            }
        }
        return moved;
    }

    // People who moved to another settlement since last month take their share of their old
    // settlement's food, at most a year's eating each. New settlers arrive with something to eat,
    // and those left behind keep what is theirs. In stage 1 this is the only way food moves
    // between a race's settlements.
    public const float CarriedYears = 1f;

    public static void CarryFood(RaceManager race)
    {
        var census = Census(race);
        var moves = new Dictionary<(Town from, Town to), int>();
        foreach (Character character in race.aliveCharacters.Characters)
        {
            Town now = HomeOf(character, race);
            Town was = character.FedBy;
            character.FedBy = now;
            if (was == null || was == now) continue;
            moves[(was, now)] = moves.GetValueOrDefault((was, now)) + 1;
        }
        int yearEach = (int)(race.raceProperties.FoodConsumption * race.timeCounter.daysInYear * CarriedYears);
        foreach (var ((from, to), movers) in moves)
        {
            // Their share of the store as it was, counting them among its people.
            int before = census.GetValueOrDefault(from) + movers;
            int share = (int)((long)from.Store.Food * movers / Math.Max(1, before));
            int carried = Math.Min(share, movers * yearEach);
            if (carried <= 0) continue;
            from.Store.Food -= carried;
            to.Store.Food += carried;
        }
    }

    // ---- Rising and dropping (monthly) ----

    public static bool CanRiseTo(SettlementTier tier, RaceManager race)
    {
        if (tier.Level == 5) return GreatCityTechs.Any(t => race.technology?.Knows(t) == true);
        return tier.Tech == null || race.technology?.Knows(tier.Tech) == true;
    }

    // The tier a settlement of this many people rises to from its current one: each next tier
    // needs its population and the race's technology.
    public static int RiseTo(int level, int people, Func<SettlementTier, bool> canRise)
    {
        level = Math.Clamp(level, 1, Tiers.Count);
        while (level < Tiers.Count && people >= Tiers[level].RisesAt && canRise(Tiers[level])) level++;
        return level;
    }

    // Returns the settlements that rose or dropped, for the race's log.
    public static List<(Town town, bool rose)> UpdateTiers(RaceManager race, int year)
    {
        var changes = new List<(Town, bool)>();
        foreach (Town town in race.buildingManager.AllTowns)
        {
            int people = People(town, race);
            int level = RiseTo(town.TownLevel, people, tier => CanRiseTo(tier, race));
            if (level > town.TownLevel)
            {
                for (int l = town.TownLevel; l < level; l++) changes.Add((town, true));
                town.TownLevel = level;
                town.LowSinceYear = -1;
                race.explorationManager?.ExploreAround(town.Location.x, town.Location.y, Tier(town).KnownRadius);
                continue;
            }

            // Too few people for its tier for years: it drops one.
            bool low = level > 1 && people < Tiers[level - 1].RisesAt / 2;
            if (!low) town.LowSinceYear = -1;
            else if (town.LowSinceYear < 0) town.LowSinceYear = year;
            else if (year - town.LowSinceYear >= DropAfterYears)
            {
                town.TownLevel = level - 1;
                town.LowSinceYear = -1;
                changes.Add((town, false));
            }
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
