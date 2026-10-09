using RaceProgression.Compat;
using System;
using System.Collections.Generic;
using System.Linq;
using static MapData;

// What a race knows of the world, why it sends scouts out, and where it founds new settlements.
// See docs/EXPLORATION_AND_SETTLEMENTS.md.
//
//   Known map: tiles explored (terrain and resources known) and seen (terrain only). A race starts
//   knowing the land around its spawn point, each settlement keeps its surroundings explored, and
//   scouts bring back the rest. Settlements are founded only on explored land.
//   Monthly: the reasons to explore (land for food, a missing resource, overcrowding, curiosity)
//   get a pressure from 0 to 1; the strongest sends a party of scouts (ExpeditionManager). Then
//   the race founds a new settlement if one is needed and a good site is known.
public class ExplorationManager
{
    public ExpeditionManager expeditionManager;
    public RaceManager raceManager;
    public GameManager gameManager;

    public bool constructingNewTown;

    public class AccessibleBlocks
    {
        public HashSet<GenericCoordinate> ExploredBlocks { get; set; } = new HashSet<GenericCoordinate>();
        public HashSet<GenericCoordinate> SeenBlocks { get; set; } = new HashSet<GenericCoordinate>();
    }

    public AccessibleBlocks accessibleBlocks;

    // Explored around the spawn point at the start; seen this much further.
    public const int StartExplored = 5;
    public const int SeenBeyond = 2;

    // Pressure needed to send scouts, and curiosity's share.
    public const float SendPressure = 0.3f;
    public const float CuriosityBase = 0.1f;
    // Years between scouting trips out of curiosity alone (halved by each exploring technology).
    public const float CuriosityYears = 8f;
    // Workers a race needs before it can spare scouts, and the most it sends (a share of its workers).
    public const int MinWorkersToScout = 15;
    public const float MaxScoutShare = 0.1f;
    // Days between parties, and the longest a race waits after trips that found nothing.
    public const int MinDaysBetweenTrips = 180;
    public const int MaxBackoffYears = 16;
    // Years after founding a settlement before the race founds another for farmland. (Anyone
    // may work any settlement's fields, so a new settlement's land is in use long before many
    // people live there; the land being full is what counts.)
    public const int YearsBetweenFoundings = 2;
    // Farmland and room are wanted urgently: the wait after fruitless trips is shorter.
    public const int MaxLandBackoffYears = 4;

    // Founding.
    public const float LandFullShare = 0.85f;
    public const float PoorFieldShare = 0.5f;
    public const float CrowdedToFound = 1.2f;
    public const int MinNewTilesForTown = 10;
    public const int MinTownSpacing = 4;
    public const int NearDistance = 12, NearDistanceWithRoads = 20, MaxSettleDistance = 30;
    public const int FoundingLabour = 2000;
    public const int FoundingWood = 100;
    public const int ResourceReach = 3;

    public static readonly ExploreReason[] Reasons = { ExploreReason.Land, ExploreReason.Ore, ExploreReason.Wood, ExploreReason.Crowding, ExploreReason.Curiosity };
    public Dictionary<ExploreReason, float> Pressures { get; } = Reasons.ToDictionary(r => r, r => 0f);
    // Reasons a new settlement was wanted but no good site was known (they push scouts out harder).
    private readonly HashSet<ExploreReason> noSite = new HashSet<ExploreReason>();
    private int lastSentDay = int.MinValue / 2;
    // Trips in a row that found nothing for a reason, and the first day another may go for it.
    private readonly Dictionary<ExploreReason, int> fruitless = Reasons.ToDictionary(r => r, r => 0);
    private readonly Dictionary<ExploreReason, int> nextTripDay = Reasons.ToDictionary(r => r, r => 0);

    // What happened, newest last, for the game log and the timeline.
    public class Event { public int Year; public string Text; }
    public List<Event> Events { get; } = new List<Event>();
    public int EventsLogged { get; private set; }
    public int ExpeditionsSent { get; set; }
    public int ExpeditionsLost { get; set; }
    public int ScoutDeaths { get; set; }
    public int SettlementsFounded { get; private set; }

    public void Initialise(RaceManager inRaceManager, GameManager inGameManager)
    {
        constructingNewTown = false;
        gameManager = inGameManager;
        raceManager = inRaceManager;
        accessibleBlocks = new AccessibleBlocks();
        expeditionManager = new ExpeditionManager { gameManager = inGameManager };
        expeditionManager.Initialise();
        ExploreAround(raceManager.spawnPoint.x, raceManager.spawnPoint.y, StartExplored);
    }

    public Dictionary<GenericCoordinate, Block> Map => gameManager?.globalMap;
    public bool HasMap => Map != null && Map.Count > 0;

    public void Log(string text)
    {
        Events.Add(new Event { Year = raceManager?.timeCounter?.currentYear ?? 0, Text = text });
        EventsLogged++;
        if (Events.Count > 200) Events.RemoveAt(0);
    }

    // ---- The known map ----

    public void ExploreAround(int x, int y, int radius)
    {
        AddCircle(x, y, radius, accessibleBlocks.ExploredBlocks, Map);
        AddCircle(x, y, radius + SeenBeyond, accessibleBlocks.SeenBlocks, Map);
    }

    public static void AddCircle(int x, int y, int radius, HashSet<GenericCoordinate> into, Dictionary<GenericCoordinate, Block> map)
    {
        for (int dx = -radius; dx <= radius; dx++)
        {
            for (int dy = -radius; dy <= radius; dy++)
            {
                if (dx * dx + dy * dy > radius * radius + radius) continue;
                var c = new GenericCoordinate(x + dx, y + dy);
                if (map == null || map.ContainsKey(c)) into.Add(c);
            }
        }
    }

    // Without a map (some tests) everything counts as explored.
    public bool IsExplored(int x, int y) => !HasMap || accessibleBlocks.ExploredBlocks.Contains(new GenericCoordinate(x, y));

    public Block BlockAt(int x, int y)
    {
        Block block = null;
        Map?.TryGetValue(new GenericCoordinate(x, y), out block);
        return block;
    }

    public int KnownTiles(Func<Block, bool> match)
    {
        if (!HasMap) return 0;
        int count = 0;
        foreach (GenericCoordinate c in accessibleBlocks.ExploredBlocks)
        {
            if (Map.TryGetValue(c, out Block b) && match(b)) count++;
        }
        return count;
    }

    // ---- Monthly ----

    public void Month()
    {
        UpdatePressures();
        HandleExpansion(raceManager);
        MaybeSendScouts();
    }

    // The race wants ore once it knows how to use it (quarries and mines, stone houses, smiths)
    // and has no ore seam it works; wood whenever it has none at all.
    public bool NeedsOre() =>
        raceManager.technology != null
        && (raceManager.technology.Knows("mining") || raceManager.technology.Knows("masonry") || raceManager.technology.Knows("copper_working"))
        && !raceManager.jobManager.Jobs.Any(j => j.ResourceType == GameResource.MainOre);

    public bool NeedsWood() => !raceManager.jobManager.Jobs.Any(j => j.ResourceType == GameResource.MainWood || j.ResourceType == GameResource.BonusWood);

    // Share of the open food jobs that are taken. The land also counts as full (1) when the best
    // field nobody works brings in less than PoorFieldShare of a field by a new settlement: with
    // carts and roads a settlement has many far, poor fields, and nobody farms those for long
    // when better land can be settled (see docs/TRAVEL.md).
    public float FoodLandTaken()
    {
        int open = 0, taken = 0, bestFree = 0;
        foreach (Job j in raceManager.jobManager.Jobs)
        {
            if (j.ResourceType != GameResource.MainFood || !JobManager.IsOpen(j, raceManager)) continue;
            open++;
            if (j.AssignedCharacter != null) taken++;
            else bestFree = Math.Max(bestFree, j.ResourcesGathered);
        }
        if (open == 0 || bestFree < PoorFieldShare * NewFieldYield()) return 1f;
        return taken / (float)open;
    }

    // What the first farmer on a field two steps from a new settlement brings in.
    public float NewFieldYield() => JobManager.Gathered(raceManager, 2) * JobManager.FoodSlots[0].yield;

    // The most overcrowded settlement that can't rise to the next tier yet, and how overcrowded it is.
    public (Town town, float over) WorstCrowding()
    {
        Town worst = null;
        float most = 0f;
        foreach (Town town in raceManager.buildingManager.AllTowns)
        {
            float over = Settlements.Overcrowding(town, raceManager);
            if (over > most) { most = over; worst = town; }
        }
        return (worst, most);
    }

    // A reason pushes scouts out only when the race has no answer to it on the land it knows: no
    // site to settle while it wants (or will soon want) a new settlement, no ore seam while it
    // needs ore. Once a site is known it founds a settlement there instead.
    private void UpdatePressures()
    {
        var (_, over) = WorstCrowding();
        float landTaken = FoodLandTaken();
        bool siteKnown = (landTaken >= 0.75f || over >= 1f) && PickExpansionLocation() != null;
        Pressures[ExploreReason.Land] = siteKnown ? 0f : noSite.Contains(ExploreReason.Land) ? 1f : Math.Clamp((landTaken - 0.75f) / 0.1f, 0f, 0.6f);
        Pressures[ExploreReason.Crowding] = siteKnown ? 0f : noSite.Contains(ExploreReason.Crowding) ? 1f : Math.Clamp((over - 1f) / 0.5f, 0f, 0.6f);
        // A missing resource nobody has found yet pushes hardest; once a seam is known the race
        // founds a settlement by it instead of exploring.
        Pressures[ExploreReason.Ore] = NeedsOre() && ResourceSite(ExploreReason.Ore) == null ? 1f : 0f;
        Pressures[ExploreReason.Wood] = NeedsWood() && ResourceSite(ExploreReason.Wood) == null ? 0.8f : 0f;
        Pressures[ExploreReason.Curiosity] = CuriosityBase;
    }

    private int ExploringTechs() =>
        new[] { "trails", "rafts", "horseback_riding", "sailing", "navigation" }.Count(t => raceManager.technology?.Knows(t) == true);

    private void MaybeSendScouts()
    {
        if (!HasMap || raceManager.aliveCharacters.Workers.Count < MinWorkersToScout) return;
        bool city = raceManager.buildingManager.AllTowns.Any(t => t.TownLevel >= 4);
        if (expeditionManager.expeditions.Count >= (city ? 2 : 1)) return;
        int today = raceManager.timeCounter.totalDays;
        if (today - lastSentDay < MinDaysBetweenTrips) return;

        var (reason, pressure) = Pressures.Where(p => today >= nextTripDay[p.Key]).OrderByDescending(p => p.Value).FirstOrDefault();
        if (pressure < SendPressure)
        {
            // Curiosity alone: now and then.
            float years = CuriosityYears / (1f + ExploringTechs());
            if (today - lastSentDay < years * raceManager.timeCounter.daysInYear) return;
            reason = ExploreReason.Curiosity;
        }

        Town home = reason == ExploreReason.Crowding ? WorstCrowding().town : raceManager.buildingManager.StartingTown;
        home ??= raceManager.buildingManager.StartingTown;
        var target = PickTarget(reason, home);
        if (target == null) return;
        int workers = raceManager.aliveCharacters.Workers.Count;
        int size = Math.Min(workers >= 200 ? 4 : workers >= 60 ? 3 : 2, Math.Max(1, (int)(workers * MaxScoutShare)));
        if (expeditionManager.Send(raceManager, reason, home, target.Value, size) != null) lastSentDay = today;
    }

    // Where scouts head: an unexplored tile the race can see from its land, scored by what they
    // look for (hills for ore, forest for wood, open land for farms), nearer ones first. If
    // nothing is in sight, a far point in a random direction.
    public (int x, int y)? PickTarget(ExploreReason reason, Town home)
    {
        int range = ExpeditionManager.Range(raceManager.technology);
        var towns = raceManager.buildingManager.AllTowns;
        (int x, int y)? best = null;
        float bestScore = float.MinValue;
        foreach (GenericCoordinate c in accessibleBlocks.SeenBlocks)
        {
            if (accessibleBlocks.ExploredBlocks.Contains(c)) continue;
            int distance = Math.Abs(c.x - home.Location.x) + Math.Abs(c.y - home.Location.y);
            if (distance > range) continue;
            Block block = BlockAt(c.x, c.y);
            if (block == null || !ExpeditionManager.Passable(block, raceManager.technology)) continue;

            float score = Rng.Range(0f, 2f) - distance * 0.05f;
            switch (reason)
            {
                case ExploreReason.Ore:
                    if (ExpeditionManager.IsHigh(block)) score += 5f;
                    break;
                case ExploreReason.Wood:
                    if (block.hasWood || block.hasBonusWood) score += 5f;
                    break;
                case ExploreReason.Land:
                case ExploreReason.Crowding:
                    if (block.blockType == Blocktype.Land || block.blockType == Blocktype.Lowland) score += 3f;
                    else if (block.blockType == Blocktype.Hill || block.blockType == Blocktype.Highland) score += 1f;
                    if (towns.All(t => Math.Abs(t.Location.x - c.x) + Math.Abs(t.Location.y - c.y) >= MinTownSpacing)) score += 2f;
                    break;
                default:
                    score += distance * 0.1f; // the unknown far off
                    break;
            }
            if (score > bestScore) { bestScore = score; best = (c.x, c.y); }
        }
        // Nothing unexplored within reach (an islet without boats): no one goes.
        return best;
    }

    // A trip that found what it went for clears the way for the next; one that didn't (or never
    // came back) makes the race wait longer before trying again for that reason: 1, 2, 4... years.
    public void ExpeditionReturned(Expedition expedition, bool success)
    {
        ExploreReason goal = expedition.Goal;
        fruitless[goal] = success ? 0 : fruitless[goal] + 1;
        int cap = goal is ExploreReason.Land or ExploreReason.Crowding ? MaxLandBackoffYears : MaxBackoffYears;
        int years = success ? 0 : Math.Min(cap, 1 << Math.Min(4, fruitless[goal] - 1));
        nextTripDay[goal] = raceManager.timeCounter.totalDays + years * raceManager.timeCounter.daysInYear;
        // New land may hold the site that was missing.
        if (success) noSite.Clear();
    }

    // ---- Founding settlements ----

    // A race founds a new settlement when a settlement is overcrowded and can't rise yet, when its
    // farmland is nearly all worked, or when it needs ore or wood and knows where some is. It
    // needs a good site on land it has explored; without one it explores instead.
    public void HandleExpansion(RaceManager race)
    {
        if (constructingNewTown) return;
        ExploreReason? reason = WhyFound();
        if (reason == null) return;

        CoordinateWithAmount site = reason is ExploreReason.Ore or ExploreReason.Wood ? ResourceSite(reason.Value) : PickExpansionLocation();
        if (site == null)
        {
            noSite.Add(reason.Value);
            return;
        }
        noSite.Remove(reason.Value);

        // The settlers take wood for their first shelters, as much as can be spared (they don't
        // wait for it: a race short of wood is often the one that most needs a new settlement).
        race.resourceManager.resourceStruct.Wood -= Math.Min(FoundingWood, Math.Max(0, race.resourceManager.resourceStruct.Wood));
        race.buildingManager.ConstructNewTown(site, race, Reason(reason.Value));
        constructingNewTown = true;
    }

    public static string Reason(ExploreReason reason) => reason switch
    {
        ExploreReason.Ore => "ore",
        ExploreReason.Wood => "wood",
        ExploreReason.Crowding => "crowding",
        _ => "land",
    };

    public ExploreReason? WhyFound()
    {
        if (NeedsOre() && ResourceSite(ExploreReason.Ore) != null) return ExploreReason.Ore;
        if (NeedsWood() && ResourceSite(ExploreReason.Wood) != null) return ExploreReason.Wood;

        // A couple of years after the last founding: a new camp takes time to draw people.
        var towns = raceManager.buildingManager.AllTowns;
        Town newest = towns.OrderByDescending(t => t.FoundedYear).First();
        bool settled = newest == raceManager.buildingManager.StartingTown
                       || raceManager.timeCounter.currentYear - newest.FoundedYear >= YearsBetweenFoundings;
        if (!settled) return null;

        var (crowded, over) = WorstCrowding();
        if (crowded != null && over >= CrowdedToFound) return ExploreReason.Crowding;

        // The land is nearly all worked.
        if (FoodLandTaken() >= LandFullShare)
        {
            return ExploreReason.Land;
        }
        return null;
    }

    private int NearLimit() => raceManager.technology?.Knows("roads") == true ? NearDistanceWithRoads : NearDistance;

    // Whether a tile is a legal place for a settlement: explored land, not too close to any
    // settlement (ours or another race's), not too far from ours.
    private bool CanSettle(GenericCoordinate c, Block block, List<Town> towns, List<Town> others, out int nearest)
    {
        nearest = int.MaxValue;
        if (block == null || ExpeditionManager.IsWater(block) || block.blockType == Blocktype.Peak) return false;
        // Not on land another race works.
        if (JobManager.ClaimedByOther(raceManager, c.x, c.y)) return false;
        foreach (Town t in towns)
        {
            int d = Math.Abs(t.Location.x - c.x) + Math.Abs(t.Location.y - c.y);
            if (d < MinTownSpacing) return false;
            nearest = Math.Min(nearest, d);
        }
        if (nearest > MaxSettleDistance) return false;
        foreach (Town t in others)
        {
            if (Math.Abs(t.Location.x - c.x) + Math.Abs(t.Location.y - c.y) < MinTownSpacing) return false;
        }
        return true;
    }

    private List<Town> OtherRacesTowns() =>
        raceManager.AllRaces.Where(r => r != raceManager && r.buildingManager != null).SelectMany(r => r.buildingManager.AllTowns).ToList();

    private static readonly RacePreference Preferences = new RacePreference();

    // How good a site is: the new land it opens up, water close by, the race's favourite terrain,
    // less the further it is from the race's other settlements.
    private float SiteScore(GenericCoordinate c, Block block, int gain, int nearest)
    {
        float score = gain;
        if (Near(c.x, c.y, 1, b => b.isRiver || b.isCoast || b.isLake)) score += 5f;
        if (Preferences.LandPreferences.TryGetValue(raceManager.raceProperties.LandPreference, out var liked))
        {
            score += liked.GetValueOrDefault(block.blockType) / 5f;
        }
        score -= Math.Max(0, nearest - NearLimit());
        return score;
    }

    private bool Near(int x, int y, int radius, Func<Block, bool> match)
    {
        for (int dx = -radius; dx <= radius; dx++)
        {
            for (int dy = -radius; dy <= radius; dy++)
            {
                if (Math.Abs(dx) + Math.Abs(dy) > radius) continue;
                Block b = BlockAt(x + dx, y + dy);
                if (b != null && match(b)) return true;
            }
        }
        return false;
    }

    // The best explored site for farmland: it must open up at least MinNewTilesForTown unworked tiles.
    public CoordinateWithAmount PickExpansionLocation()
    {
        if (!HasMap) return null;
        var towns = raceManager.buildingManager.AllTowns;
        var others = OtherRacesTowns();
        CoordinateWithAmount best = null;
        float bestScore = float.MinValue;
        foreach (GenericCoordinate c in accessibleBlocks.ExploredBlocks)
        {
            Block block = BlockAt(c.x, c.y);
            if (!CanSettle(c, block, towns, others, out int nearest)) continue;
            int gain = raceManager.jobManager.UnworkedTilesAround(raceManager, c.x, c.y);
            if (gain < MinNewTilesForTown) continue;
            float score = SiteScore(c, block, gain, nearest);
            if (score > bestScore) { bestScore = score; best = new CoordinateWithAmount(c.x, c.y, gain); }
        }
        return best;
    }

    // The best explored site within reach of a known, unworked seam of ore (or stand of wood).
    public CoordinateWithAmount ResourceSite(ExploreReason resource)
    {
        if (!HasMap) return null;
        Func<Block, bool> has = resource == ExploreReason.Ore ? (b => b.hasMainOre) : (b => b.hasWood || b.hasBonusWood);
        var deposits = accessibleBlocks.ExploredBlocks
            .Where(c => Map.TryGetValue(c, out Block b) && has(b) && raceManager.jobManager.IsFree(raceManager, c.x, c.y))
            .ToList();
        if (deposits.Count == 0) return null;

        var towns = raceManager.buildingManager.AllTowns;
        var others = OtherRacesTowns();
        var candidates = new HashSet<GenericCoordinate>();
        foreach (GenericCoordinate d in deposits)
        {
            for (int dx = -ResourceReach; dx <= ResourceReach; dx++)
            {
                for (int dy = -ResourceReach; dy <= ResourceReach; dy++)
                {
                    if (Math.Abs(dx) + Math.Abs(dy) > ResourceReach) continue;
                    var c = new GenericCoordinate(d.x + dx, d.y + dy);
                    if (accessibleBlocks.ExploredBlocks.Contains(c)) candidates.Add(c);
                }
            }
        }

        CoordinateWithAmount best = null;
        float bestScore = float.MinValue;
        foreach (GenericCoordinate c in candidates)
        {
            Block block = BlockAt(c.x, c.y);
            if (!CanSettle(c, block, towns, others, out int nearest)) continue;
            int gain = raceManager.jobManager.UnworkedTilesAround(raceManager, c.x, c.y);
            int found = deposits.Count(d => Math.Abs(d.x - c.x) + Math.Abs(d.y - c.y) <= ResourceReach);
            float score = SiteScore(c, block, gain, nearest) + 10f * found;
            if (score > bestScore) { bestScore = score; best = new CoordinateWithAmount(c.x, c.y, gain); }
        }
        return best;
    }

    public void TownFounded(Town town)
    {
        SettlementsFounded++;
        ExploreAround(town.Location.x, town.Location.y, Settlements.Tier(town).KnownRadius);
        string why = town.FoundedFor switch
        {
            "ore" => "to mine ore",
            "wood" => "for wood",
            "crowding" => "for room",
            _ => "for farmland",
        };
        Log($"Founded {town.Name}, a camp, {why}");
    }
}
