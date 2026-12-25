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
//   Monthly: the reasons to explore (land for food, a missing resource, crowding, curiosity)
//   get a pressure from 0 to 1; the strongest sends a party of scouts (ExpeditionManager). Then
//   the race founds a new settlement if one is needed and a good site is known.
public class ExplorationManager
{
    public ExpeditionManager expeditionManager;
    // How short the race is of wood, ore and rare stones.
    public ResourceNeeds Needs;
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
    // Years before a fruitless voyage of discovery sets out again.
    public const int VoyageRetryYears = 1;

    // Founding.
    public const float LandFullShare = 0.85f;
    public const float PoorFieldShare = 0.5f;
    public const int MinNewTilesForTown = 10;
    public const int MinTownSpacing = 4;
    public const int NearDistance = 12, NearDistanceWithRoads = 20, MaxSettleDistance = 30;
    public const int ResourceReach = 3;
    // Site score per free source of a material in walking reach, times how short the race is of it.
    public const float NeedWeight = 8f;

    public static readonly ExploreReason[] Reasons = { ExploreReason.Land, ExploreReason.Ore, ExploreReason.Wood, ExploreReason.Luxury, ExploreReason.Crowding, ExploreReason.Curiosity, ExploreReason.Trade, ExploreReason.Split };
    public Dictionary<ExploreReason, float> Pressures { get; } = Reasons.ToDictionary(r => r, r => 0f);
    // Reasons a new settlement was wanted but no good site was known (they push scouts out harder).
    private readonly HashSet<ExploreReason> noSite = new HashSet<ExploreReason>();
    private int lastSentDay = int.MinValue / 2;
    // Trips in a row that found nothing for a reason, and the first day another may go for it.
    private readonly Dictionary<ExploreReason, int> fruitless = Reasons.ToDictionary(r => r, r => 0);
    private readonly Dictionary<ExploreReason, int> nextTripDay = Reasons.ToDictionary(r => r, r => 0);

    // What happened, newest last, for the game log and the timeline.
    // Tag and X, Y say what kind of thing it was and on which tile, for the game's event feed (null and -1 when it isn't told of
    // there). Nothing in the simulation reads them.
    public class Event { public int Year; public string Text; public string Tag; public int X = -1, Y = -1; }
    public List<Event> Events { get; } = new List<Event>();
    public int EventsLogged { get; private set; }
    public int ExpeditionsSent { get; set; }
    public int ExpeditionsLost { get; set; }
    public int ScoutDeaths { get; set; }
    public int SettlementsFounded { get; private set; }
    // Every finished scouting trip, and the years the race wanted a settlement for a reason but
    // knew no site for it (for the ScoutingMonitor).
    public List<ScoutTrip> Trips { get; } = new List<ScoutTrip>();
    public Dictionary<ExploreReason, HashSet<int>> NoSiteYears { get; } = Reasons.ToDictionary(r => r, r => new HashSet<int>());
    // Other races' settlements the race's scouts have seen, as they were then (see Sightings).
    public Dictionary<Town, Sighting> KnownSettlements { get; } = new Dictionary<Town, Sighting>();

    public void Remember(Sighting sighting)
    {
        if (KnownSettlements.TryGetValue(sighting.Town, out Sighting old) && old.Year > sighting.Year) return;
        KnownSettlements[sighting.Town] = sighting;
    }

    // The latest scout reports, newest last (ScoutReports.Kept of them).
    public List<ScoutReport> Reports { get; } = new List<ScoutReport>();

    public void AddReport(ScoutReport report)
    {
        Reports.Add(report);
        if (Reports.Count > ScoutReports.Kept) Reports.RemoveAt(0);
    }

    // Where the race knows of a source: forests show from afar (seen tiles); seams and rare
    // stones only once a scout has been there (explored tiles).
    public HashSet<GenericCoordinate> KnownFor(ExploreReason resource) =>
        resource == ExploreReason.Wood ? accessibleBlocks.SeenBlocks : accessibleBlocks.ExploredBlocks;

    public void Initialise(RaceManager inRaceManager, GameManager inGameManager)
    {
        constructingNewTown = false;
        gameManager = inGameManager;
        raceManager = inRaceManager;
        accessibleBlocks = new AccessibleBlocks();
        expeditionManager = new ExpeditionManager { gameManager = inGameManager };
        expeditionManager.Initialise();
        Needs = new ResourceNeeds(raceManager);
        ExploreAround(raceManager.spawnPoint.x, raceManager.spawnPoint.y, StartExplored);
    }

    public Dictionary<GenericCoordinate, Block> Map => gameManager?.globalMap;
    // The map's shape: every distance, neighbour and reach is asked of it.
    private IGrid Grid => raceManager.Grid;
    public bool HasMap => Map != null && Map.Count > 0;

    public void Log(string text, string tag = null, int x = -1, int y = -1)
    {
        Events.Add(new Event { Year = raceManager?.timeCounter?.currentYear ?? 0, Text = text, Tag = tag, X = x, Y = y });
        EventsLogged++;
        if (Events.Count > 200) Events.RemoveAt(0);
    }

    // ---- The known map ----

    public void ExploreAround(int x, int y, int radius)
    {
        AddCircle(Grid, x, y, radius, accessibleBlocks.ExploredBlocks);
        AddCircle(Grid, x, y, radius + SeenBeyond, accessibleBlocks.SeenBlocks);
    }

    // Adds the tiles seen from (x, y) out to a radius that exist (without a map, all of them).
    public static void AddCircle(IGrid grid, int x, int y, int radius, HashSet<GenericCoordinate> into)
    {
        foreach (var (cx, cy) in grid.WithinCircle(x, y, radius)) into.Add(new GenericCoordinate(cx, cy));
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
        Needs.Month();
        UpdatePressures();
        HandleExpansion(raceManager);
        MaybeSendScouts();
    }

    // The race wants ore once it knows how to use it (quarries and mines, stone houses, smiths)
    // and has no ore seam it works; wood whenever it has none at all.
    public bool NeedsOre() =>
        raceManager.technology != null
        && (raceManager.technology.Knows("mining") || raceManager.technology.Knows("masonry") || raceManager.technology.Knows("copper_working"))
        && !raceManager.jobManager.Jobs.Any(j => j.ResourceType == GameResource.MainOre && !JobManager.WorkedOut(j));

    public bool NeedsWood() => !raceManager.jobManager.Jobs.Any(j => j.ResourceType == GameResource.MainWood || j.ResourceType == GameResource.BonusWood);

    // Share of the open food jobs that are taken. The land also counts as full (1) when the best
    // field nobody works brings in less than PoorFieldShare of a field by a new settlement: with
    // carts and roads a settlement has many far, poor fields, and nobody farms those for long
    // when better land can be settled (see docs/TRAVEL.md).
    public float FoodLandTaken()
    {
        int open = 0, taken = 0;
        float bestFree = 0f;
        foreach (Job j in raceManager.jobManager.Jobs)
        {
            if (j.ResourceType != GameResource.MainFood || j.SiteTag == "orchard" || !JobManager.IsOpen(j, raceManager)) continue;
            open++;
            if (j.AssignedCharacter != null) taken++;
            else bestFree = Math.Max(bestFree, j.Amount);
        }
        if (open == 0 || bestFree < PoorFieldShare * NewFieldYield()) return 1f;
        return taken / (float)open;
    }

    // What the first farmer on a field two steps from a new settlement brings in.
    public float NewFieldYield() => JobManager.Gathered(raceManager, 2) * JobManager.FoodSlots[0].yield;

    // The most overcrowded settlement, and how overcrowded it is.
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

    // The fullest settlement that has been near its capacity for years (see Settlements.Pressed), or null.
    public Town PressedTown() =>
        raceManager.buildingManager.AllTowns.Where(Settlements.Pressed)
            .OrderByDescending(t => Settlements.Overcrowding(t, raceManager)).FirstOrDefault();

    // A reason pushes scouts out only when the race has no answer to it on the land it knows: no
    // site to settle while it wants (or will soon want) a new settlement, no ore seam while it
    // needs ore. Once a site is known it founds a settlement there instead.
    private void UpdatePressures()
    {
        var (_, over) = WorstCrowding();
        float landTaken = FoodLandTaken();
        bool pressed = PressedTown() != null;
        bool siteKnown = (landTaken >= 0.75f || over >= 1f || pressed) && PickExpansionLocation() != null;
        Pressures[ExploreReason.Land] = siteKnown ? 0f : noSite.Contains(ExploreReason.Land) ? 1f : Math.Clamp((landTaken - 0.75f) / 0.1f, 0f, 0.6f);
        Pressures[ExploreReason.Crowding] = siteKnown ? 0f : noSite.Contains(ExploreReason.Crowding) ? 1f : pressed ? 0.6f : Math.Clamp((over - 1f) / 0.5f, 0f, 0.6f);
        // A missing resource nobody has found yet pushes hardest, a short one as hard as it is
        // short; once a source is known the race founds a settlement by it instead of exploring.
        foreach (ExploreReason material in ResourceNeeds.Materials)
        {
            float push = !Needs.Wants(material) || ResourceSite(material) != null ? 0f : Needs.Shortage(material);
            Pressures[material] = push * material switch { ExploreReason.Wood => 0.8f, ExploreReason.Luxury => 0.7f, _ => 1f };
        }
        Pressures[ExploreReason.Curiosity] = CuriosityBase;
    }

    private int ExploringTechs() =>
        new[] { "trails", "rafts", "horseback_riding", "sailing", "navigation" }.Count(t => raceManager.technology?.Knows(t) == true);

    private void MaybeSendScouts()
    {
        if (!HasMap || raceManager.aliveCharacters.Workers.Count < MinWorkersToScout) return;
        // A race with a great many people in one place can keep two parties out.
        bool city = raceManager.buildingManager.AllTowns.Any(t => t.Headcount >= Settlements.Tiers[3].People);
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

        Town home = reason == ExploreReason.Crowding ? PressedTown() ?? WorstCrowding().town : SetOutFrom();
        home ??= raceManager.Capital;
        int workers = raceManager.aliveCharacters.Workers.Count;
        int size = Math.Min(workers >= 200 ? 4 : workers >= 60 ? 3 : 2, Math.Max(1, (int)(workers * MaxScoutShare)));
        var target = PickTarget(reason, home, size);
        if (target == null)
        {
            // Nothing worth scouting for this need within reach: put it off for a year, so
            // curiosity can take the scouts further meanwhile.
            if (reason != ExploreReason.Curiosity) nextTripDay[reason] = today + raceManager.timeCounter.daysInYear;
            return;
        }
        bool isVoyage = LastPickWasVoyage || !SameLandmass(home, target.Value.x, target.Value.y);
        if (expeditionManager.Send(raceManager, reason, home, target.Value, size, isVoyage, minSteps: LastPickSteps) != null) lastSentDay = today;
    }

    // Scouts set out from the biggest settlement with a landing or a harbour (voyages go further
    // from one), else from the capital.
    private Town SetOutFrom() =>
        raceManager.buildingManager.AllTowns.Where(Settlements.HasDock).OrderByDescending(t => Settlements.People(t, raceManager)).FirstOrDefault()
        ?? raceManager.Capital;

    // A need trip's target loses this much score per tile from home (a forest 25 tiles off still
    // beats open land 5 tiles off; of two forests the nearer wins).
    public const float NeedDistanceWeight = 0.12f;

    // Whether the last PickTarget chose a voyage of discovery.
    public bool LastPickWasVoyage { get; private set; }
    // Tiles the last PickTarget's trip plans for, when it heads for a known distance (0: its range).
    public int LastPickSteps { get; private set; }

    // Where scouts head: an unexplored tile the race can see from its land, scored by what they
    // look for (hills for ore, forest for wood, open land for farms). Trips for a need only aim
    // at land the race could use: within MaxSettleDistance of one of its settlements (ResourceReach
    // further for a source), the nearer the better. Curiosity prefers the far unknown. With no
    // land in sight to aim for, a race with boats sails out into the unknown (VoyageTarget).
    public (int x, int y)? PickTarget(ExploreReason reason, Town home, int scouts = 2)
    {
        LastPickWasVoyage = false;
        LastPickSteps = 0;
        // As far as a party can go now (season, food in store).
        int range = ExpeditionManager.TripRange(raceManager, home, false, scouts);
        var towns = raceManager.buildingManager.AllTowns;
        bool need = reason != ExploreReason.Curiosity;
        int usable = MaxSettleDistance + (reason is ExploreReason.Ore or ExploreReason.Wood or ExploreReason.Luxury ? ResourceReach : 0);
        (int x, int y)? best = null;
        float bestScore = float.MinValue;
        foreach (GenericCoordinate c in accessibleBlocks.SeenBlocks)
        {
            if (accessibleBlocks.ExploredBlocks.Contains(c)) continue;
            int distance = Grid.Steps(c.x, c.y, home.Location.x, home.Location.y);
            if (distance > range) continue;
            if (need && !towns.Any(t => Grid.Steps(t.Location.x, t.Location.y, c.x, c.y) <= usable)) continue;
            Block block = BlockAt(c.x, c.y);
            if (block == null || !ExpeditionManager.Passable(block, raceManager.technology)) continue;

            float score = Rng.Range(0f, 2f) - distance * (need ? NeedDistanceWeight : 0.05f);
            // Gold draws people whatever they set out for.
            if (block.hasPrecious) score += 4f;
            switch (reason)
            {
                case ExploreReason.Ore:
                    if (ExpeditionManager.IsHigh(block)) score += 5f;
                    if (block.hasMainOre) score += 3f;
                    break;
                case ExploreReason.Luxury:
                    if (block.hasLuxuryResource) score += 5f;
                    if (block.hasPrecious) score += 8f;
                    if (ExpeditionManager.IsHigh(block)) score += 2f;
                    break;
                case ExploreReason.Wood:
                    if (block.hasWood || block.hasBonusWood) score += 5f;
                    break;
                case ExploreReason.Land:
                case ExploreReason.Crowding:
                    if (block.blockType == Blocktype.Land || block.blockType == Blocktype.Lowland) score += 3f;
                    else if (block.blockType == Blocktype.Hill || block.blockType == Blocktype.Highland) score += 1f;
                    if (towns.All(t => Grid.Steps(t.Location.x, t.Location.y, c.x, c.y) >= MinTownSpacing)) score += 2f;
                    break;
                default:
                    score += distance * 0.1f; // the unknown far off
                    break;
            }
            if (score > bestScore) { bestScore = score; best = (c.x, c.y); }
        }
        // No land in sight to aim for (only water, or nothing at all): with boats, a voyage.
        bool landInSight = best != null && !ExpeditionManager.IsWater(BlockAt(best.Value.x, best.Value.y));
        if (!landInSight)
        {
            // Land sighted on an earlier voyage: sail back on that bearing, packed for the distance.
            var landfall = LandfallTarget(home, scouts);
            if (landfall != null)
            {
                LastPickWasVoyage = true;
                LastPickSteps = landfall.Value.steps;
                return (landfall.Value.x, landfall.Value.y);
            }
            var voyage = VoyageTarget(home, ExpeditionManager.TripRange(raceManager, home, true, scouts));
            if (voyage != null)
            {
                LastPickWasVoyage = true;
                return voyage;
            }
        }
        // Nothing unexplored within reach (an island without boats): no one goes.
        return best;
    }

    // Bearings a voyage of discovery may take (every 22.5 degrees).
    public const int VoyageBearings = 16;
    // A voyage sets out from a shore no further than this from the settlement.
    public const int ShoreDistance = 3;

    // A voyage of discovery: along each bearing from the settlement that reaches the water within
    // ShoreDistance tiles, out over the water as far as the boats can go (Rafts & Canoes: lakes and
    // shallows; Sailing: open sea) and the scouts' range allows, or to the first landfall; the
    // bearing that crosses the most tiles the race has never seen wins (the race doesn't know
    // what lies there). Null without boats or with nowhere new to sail.
    public (int x, int y)? VoyageTarget(Town home, int range)
    {
        TechnologyManager tech = raceManager.technology;
        if (tech?.Knows("rafts") != true || !HasMap) return null;
        (int x, int y)? best = null;
        float bestScore = 0f;
        for (int i = 0; i < VoyageBearings; i++)
        {
            double angle = i * 2 * Math.PI / VoyageBearings;
            (int x, int y)? end = null;
            int unknown = 0;
            bool afloat = false;
            for (int t = 1; t <= range; t++)
            {
                var (x, y) = Grid.OnBearing(home.Location.x, home.Location.y, angle, t);
                // No further than the party can go (it moves from tile to tile).
                if (Grid.Steps(x, y, home.Location.x, home.Location.y) > range) break;
                if (!Grid.Contains(x, y)) break;
                Block block = BlockAt(x, y);
                if (!ExpeditionManager.Passable(block, tech)) break;
                bool water = ExpeditionManager.IsWater(block);
                if (!afloat && !water && t >= ShoreDistance) break; // no shore this way
                // Aimed at the furthest tile along it the race has never seen.
                if (!accessibleBlocks.SeenBlocks.Contains(new GenericCoordinate(x, y)))
                {
                    unknown++;
                    end = (x, y);
                }
                if (afloat && !water) break; // landfall
                afloat |= water;
            }
            if (!afloat || end == null || unknown == 0) continue;
            float score = unknown + Rng.Range(0f, 2f);
            if (score > bestScore) { bestScore = score; best = end; }
        }
        return best;
    }

    // A trip that found what it went for clears the way for the next; one that didn't (or never
    // came back) makes the race wait longer before trying again for that reason: 1, 2, 4... years.
    public void ExpeditionReturned(Expedition expedition, bool success)
    {
        if (expedition.Survey)
        {
            // News for the founding it was sent for; no wait for the next trip.
            if (Survey == expedition) Survey = null;
            surveyDay = raceManager.timeCounter.totalDays;
            surveyYear = raceManager.timeCounter.currentYear;
            return;
        }
        ExploreReason goal = expedition.Goal;
        fruitless[goal] = success ? 0 : fruitless[goal] + 1;
        int cap = goal is ExploreReason.Land or ExploreReason.Crowding ? MaxLandBackoffYears : MaxBackoffYears;
        int years = success ? 0 : Math.Min(cap, 1 << Math.Min(4, fruitless[goal] - 1));
        // A race that has to sail to find new land tries again the next year: there is more sea.
        if (!success && expedition.Voyage) years = Math.Min(years, VoyageRetryYears);
        nextTripDay[goal] = raceManager.timeCounter.totalDays + years * raceManager.timeCounter.daysInYear;
        // New land may hold the site that was missing.
        if (success) noSite.Clear();
    }

    // ---- Founding settlements ----

    // A race founds a new settlement when it has no ore or wood at all and knows where some is,
    // when a settlement has been near its capacity for years, when it is short of ore, wood or rare
    // stones with its own sources all worked (ResourceNeeds) and knows of more, or when its
    // farmland is nearly all worked. It needs a good site on land it has explored; without one it
    // explores instead.
    public void HandleExpansion(RaceManager race)
    {
        if (constructingNewTown) return;
        ExploreReason? reason = WhyFound();
        if (reason == null) return;

        var shortlist = new List<CoordinateWithAmount>();
        CoordinateWithAmount site = reason is ExploreReason.Ore or ExploreReason.Wood or ExploreReason.Luxury ? ResourceSite(reason.Value, shortlist)
            : reason == ExploreReason.Trade ? PickTradeSite(shortlist) : PickExpansionLocation(shortlist);
        if (site == null)
        {
            noSite.Add(reason.Value);
            NoSiteYears[reason.Value].Add(raceManager.timeCounter.currentYear);
            return;
        }
        noSite.Remove(reason.Value);

        // Before settling, a survey party looks over the best site if the race doesn't yet know all
        // the land in walking reach of it; then the race founds at the best site on what it knows.
        // One survey per founding.
        int today = raceManager.timeCounter.totalDays;
        if (Survey != null) return; // still out
        bool surveyed = surveyDay != null && today - surveyDay.Value <= SurveyValidDays;
        if (!surveyed && !FullyExplored(site) && SendSurvey(reason.Value, site)) return;

        // The site is built like a building: builders travel there and porters carry its wood and
        // food from the nearest settlements (Founding).
        string story = FoundingStory(reason.Value, site) + Compared(site, shortlist, surveyed ? surveyYear : (int?)null);
        surveyDay = null;
        Town sender = reason == ExploreReason.Crowding ? PressedTown() : null;
        Town parent = reason == ExploreReason.Split ? SplittingTown() : null;
        race.buildingManager.ConstructNewTown(site, race, Reason(reason.Value), story);
        constructingNewTown = true;
        // Its settlers have gone: it is years again before it sends more.
        if (sender != null) sender.PressedMonths = 0;
        if (parent != null) parent.SplitYear = raceManager.timeCounter.currentYear;
        if (reason == ExploreReason.Trade) lastTradePostYear = raceManager.timeCounter.currentYear;
    }

    // ---- Surveys ----

    // Sites a race weighs before founding, and how long a survey's news counts for the founding.
    public const int ShortlistSize = 3;
    public const int SurveyValidDays = 2 * 360;
    public const int SurveySize = 2, MinWorkersToSurvey = 4;
    // The survey party out now, if any.
    public Expedition Survey { get; private set; }
    // When the last survey got home (or was lost), and its year.
    private int? surveyDay;
    private int surveyYear;
    public int SurveysSent { get; private set; }

    // Whether the race knows every land tile in walking reach of the site.
    public bool FullyExplored(CoordinateWithAmount site)
    {
        if (!HasMap) return true;
        int reach = JobManager.Reach(raceManager);
        foreach (var (x, y) in Grid.Within(site.x, site.y, reach))
        {
            if (!accessibleBlocks.ExploredBlocks.Contains(new GenericCoordinate(x, y))) return false;
        }
        return true;
    }

    // A small party from the nearest settlement walks to the site and looks over the land in
    // walking reach of it. False when no one can go (the race founds on what it knows).
    private bool SendSurvey(ExploreReason reason, CoordinateWithAmount site)
    {
        if (!HasMap || raceManager.aliveCharacters.Workers.Count < MinWorkersToSurvey) return false;
        Town from = raceManager.buildingManager.AllTowns
            .OrderBy(t => Grid.Steps(t.Location.x, t.Location.y, site.x, site.y)).First();
        bool voyage = !SameLandmass(from, site.x, site.y);
        Survey = expeditionManager.Send(raceManager, reason, from, (site.x, site.y), SurveySize, voyage: voyage, survey: true);
        if (Survey == null) return false;
        SurveysSent++;
        return true;
    }

    // What the founding was chosen over, for the founding note.
    private string Compared(CoordinateWithAmount site, List<CoordinateWithAmount> shortlist, int? surveyed)
    {
        var others = shortlist.Where(s => s.x != site.x || s.y != site.y).ToList();
        string after = surveyed != null ? $" after a survey in Y{surveyed}" : "";
        if (others.Count == 0) return surveyed != null ? $" Settled{after}." : "";
        var towns = raceManager.buildingManager.AllTowns;
        string Where(CoordinateWithAmount s) =>
            ScoutReports.Where(Grid, s.x, s.y, towns.OrderBy(t => Grid.Steps(t.Location.x, t.Location.y, s.x, s.y)).First());
        return $" Chosen over {others.Count} other {(others.Count == 1 ? "site" : "sites")} ({string.Join("; ", others.Select(Where))}){after}.";
    }

    // Keeps the best ShortlistSize sites, best first, one per place (a site next to a better one
    // is the same place).
    private void Shortlist(List<(CoordinateWithAmount site, float score)> best, CoordinateWithAmount site, float score)
    {
        int same = best.FindIndex(b => Grid.Steps(b.site.x, b.site.y, site.x, site.y) < MinTownSpacing);
        if (same >= 0)
        {
            if (score <= best[same].score) return;
            best.RemoveAt(same);
        }
        int i = best.FindIndex(b => score > b.score);
        if (i < 0) i = best.Count;
        if (i >= ShortlistSize) return;
        best.Insert(i, (site, score));
        if (best.Count > ShortlistSize) best.RemoveAt(best.Count - 1);
    }

    // Why the race settled here, for the tile inspector: what it needed when it decided (WhyFound)
    // and what this site offered (SiteScore, ResourceSite). Reads only; draws no random numbers.
    public string FoundingStory(ExploreReason reason, CoordinateWithAmount site)
    {
        string race = raceManager.raceProperties.RaceName;
        string what = ExpeditionManager.Describe(reason);
        bool resource = reason is ExploreReason.Ore or ExploreReason.Wood or ExploreReason.Luxury;
        string need = reason switch
        {
            ExploreReason.Ore when NeedsOre() => $"{race} had no ore at all",
            ExploreReason.Wood when NeedsWood() => $"{race} had no wood at all",
            _ when resource => $"{race} was {Needs?.Shortage(reason) ?? 0f:P0} short of {what}, with its own sources all worked",
            ExploreReason.Crowding when PressedTown() is Town from =>
                $"{from.Name} had been near all it could support for years, short of {Settlements.Limit(from)} ({Settlements.Overcrowding(from, raceManager):P0} full)",
            ExploreReason.Crowding => $"{WorstCrowding().town?.Name} was {WorstCrowding().over:P0} full",
            ExploreReason.Trade => $"{race}'s goods were moving between their settlements and had nowhere to change hands on the water",
            ExploreReason.Split when SplittingTown() is Town parent => $"A clan of {parent.Name}, grown to {parent.Headcount} people, went its own way",
            _ => $"{FoodLandTaken():P0} of {race}'s fields were worked",
        };

        var here = new List<string>();
        if (resource)
        {
            var sources = new List<int>();
            foreach (var (x, y) in Grid.Within(site.x, site.y, ResourceReach))
            {
                var c = new GenericCoordinate(x, y);
                if (!KnownFor(reason).Contains(c)) continue;
                Block b = BlockAt(c.x, c.y);
                if (b != null && ResourceNeeds.Has(reason, b) && raceManager.jobManager.IsFree(raceManager, c.x, c.y)) sources.Add(Grid.Steps(site.x, site.y, x, y));
            }
            if (sources.Count > 0)
                here.Add($"{sources.Count} known {what} {(sources.Count == 1 ? "tile" : "tiles")} within {ResourceReach} tiles ({(sources.Min() == 0 ? "one on the site itself" : $"the nearest {sources.Min()} away")})");
        }
        here.Add($"farmland worth {site.amount} flat fields in walking reach");
        if (Near(site.x, site.y, 1, b => b.isRiver || b.isCoast || b.isLake)) here.Add("beside water");
        Block centre = BlockAt(site.x, site.y);
        Town ruin = raceManager.buildingManager.Ruins.LastOrDefault(t => t.Location.x == site.x && t.Location.y == site.y);
        if (ruin != null) here.Add($"by the ruins of {ruin.Name}");
        if (centre != null && Terrain.Liking(raceManager.raceProperties.LandPreference, centre.blockType) > 0)
            here.Add($"on {centre.blockType.ToString().ToLowerInvariant()}, which they like");
        Town nearest = raceManager.buildingManager.AllTowns
            .OrderBy(t => Grid.Steps(t.Location.x, t.Location.y, site.x, site.y)).FirstOrDefault();
        if (nearest != null)
        {
            int dist = Grid.Steps(nearest.Location.x, nearest.Location.y, site.x, site.y);
            string via = SameLandmass(nearest, site.x, site.y) ? "" : " (overseas)";
            here.Add($"{dist} tiles from {nearest.Name}{via}");
        }

        string because = char.ToUpperInvariant(need[0]) + need.Substring(1);
        string story = $"For {what}, Y{raceManager.timeCounter.currentYear}. {because}. This site: {string.Join("; ", here)}.";
        // The scout report it relied on, if scouts found what drew the race here.
        ScoutReport.Find cited = ScoutReports.Cited(Grid, Reports, reason, site.x, site.y, out ScoutReport report);
        if (cited != null) story += $" Scouts reported {cited.Text} in Y{report.Year}.";
        return story;
    }

    public static string Reason(ExploreReason reason) => reason switch
    {
        ExploreReason.Ore => "ore",
        ExploreReason.Wood => "wood",
        ExploreReason.Crowding => "crowding",
        ExploreReason.Luxury => "luxury",
        ExploreReason.Trade => "trade",
        ExploreReason.Split => "split",
        _ => "land",
    };

    // A band smaller than this founds nothing: split in two it would die of old age.
    public const int MinPeopleToFound = 40;
    // A settlement this big can lose a clan, and not again for this many years.
    public const int SplitPeople = 150;
    public const int YearsBetweenSplits = 20;
    // The share of its households that go, with their share of its food (decision 285).
    public const float ClanShare = 0.25f;

    // The clan moves to the settlement that was founded for it: households of the place that split, whole, until its share has gone.
    public void MoveClan(Town to)
    {
        Town from = raceManager.buildingManager.AllTowns.Where(t => t != to && t.SplitYear > 0).OrderByDescending(t => t.SplitYear)
                                                        .ThenByDescending(t => t.Headcount).FirstOrDefault();
        if (from == null) return;
        var away = raceManager.aliveCharacters.OnExpedition;
        var homes = raceManager.livingTogetherManager.LivingGroups.Where(g => g.Members.Count > 0 && Migration.Of(g, raceManager) == from).ToList();
        int people = homes.Sum(g => g.Members.Count), wanted = (int)(people * ClanShare), moved = 0;
        foreach (LivingGroup home in homes)
        {
            if (moved >= wanted) break;
            if (home.Members.Any(away.Contains)) continue;
            Migration.Move(home, from, to);
            moved += home.Members.Count;
        }
        if (moved == 0) return;
        int food = (int)((long)from.Store.Food * moved / people);
        from.Store.Food -= food;
        to.Store.Food += food;
        Log($"{moved} people of {from.Name} went to live at {to.Name}", null, to.Location.x, to.Location.y);
    }
    // Trade between settlements a month before a post is founded for it, and years between posts.
    public const float TradeForPost = 2f * MarketNeed.Threshold;
    public const int YearsBetweenPosts = 30;
    private int? lastTradePostYear;

    // The settlement a clan would leave: the biggest that is big enough and has not lost one lately, or null.
    public Town SplittingTown()
    {
        int year = raceManager.timeCounter.currentYear;
        return raceManager.buildingManager.AllTowns
            .Where(t => t.Headcount >= SplitPeople && year - Math.Max(t.SplitYear, t.FoundedYear) >= YearsBetweenSplits)
            .OrderByDescending(t => t.Headcount).FirstOrDefault();
    }

    private bool WantsTradePost()
    {
        var towns = raceManager.buildingManager.AllTowns;
        if (towns.Count < 2 || !towns.Any(Settlements.HasMarket)) return false;
        if (lastTradePostYear != null && raceManager.timeCounter.currentYear - lastTradePostYear.Value < YearsBetweenPosts) return false;
        return towns.Sum(t => t.Needs.Trade.Count == 0 ? 0f : t.Needs.Trade.Average()) >= TradeForPost;
    }

    // The best explored site for a trading post: on a river (a crossing) or the shore (a harbour), and the nearer the
    // race's other settlements the better. It needs less farmland than a farming camp.
    public CoordinateWithAmount PickTradeSite(List<CoordinateWithAmount> shortlist = null)
    {
        if (!HasMap) return null;
        var towns = raceManager.buildingManager.AllTowns;
        var others = OtherRacesTowns();
        CoordinateWithAmount best = null;
        float bestScore = float.MinValue;
        var top = new List<(CoordinateWithAmount site, float score)>();
        foreach (GenericCoordinate c in accessibleBlocks.ExploredBlocks)
        {
            Block block = BlockAt(c.x, c.y);
            if (block == null || !(block.isRiver || block.isCoast) || !CanSettle(c, block, towns, others, out int nearest)) continue;
            float value = raceManager.jobManager.SiteValue(raceManager, c.x, c.y);
            if (value < MinNewTilesForTown / 2f) continue;
            int reach = towns.Count(t => Grid.Steps(t.Location.x, t.Location.y, c.x, c.y) <= 2 * NearLimit());
            float score = SiteScore(c, block, value, nearest) + 10f * reach + (block.isRiver && block.isCoast ? 10f : 0f);
            if (score > bestScore) { bestScore = score; best = new CoordinateWithAmount(c.x, c.y, (int)value); }
            if (shortlist != null) Shortlist(top, new CoordinateWithAmount(c.x, c.y, (int)value), score);
        }
        shortlist?.AddRange(top.Select(t => t.site));
        return best;
    }

    public ExploreReason? WhyFound()
    {
        if (raceManager.aliveCharacters.Characters.Count < MinPeopleToFound) return null;
        if (NeedsOre() && ResourceSite(ExploreReason.Ore) != null) return ExploreReason.Ore;
        if (NeedsWood() && ResourceSite(ExploreReason.Wood) != null) return ExploreReason.Wood;

        // A couple of years after the last founding: a new camp takes time to draw people.
        var towns = raceManager.buildingManager.AllTowns;
        Town newest = towns.OrderByDescending(t => t.FoundedYear).First();
        bool settled = newest == raceManager.buildingManager.StartingTown
                       || raceManager.timeCounter.currentYear - newest.FoundedYear >= YearsBetweenFoundings;
        if (!settled) return null;

        // A village too big to live by kinship breaks up before it is short of room.
        if (SplittingTown() != null && PickExpansionLocation() != null) return ExploreReason.Split;
        if (PressedTown() != null) return ExploreReason.Crowding;

        // Short of something, with its own sources all worked: the shortest first.
        foreach (ExploreReason material in ResourceNeeds.Materials.Where(Needs.Wants).OrderByDescending(Needs.Shortage))
        {
            if (ResourceSite(material) != null) return material;
        }

        // The land is nearly all worked, and no settlement is clearing forest for fields or could
        // (clearing comes before founding; see Forests).
        if (FoodLandTaken() >= LandFullShare && raceManager.forests?.Clearing != true)
        {
            return ExploreReason.Land;
        }
        if (WantsTradePost() && PickTradeSite() != null) return ExploreReason.Trade;
        return null;
    }

    private int NearLimit() => raceManager.technology?.Knows("roads") == true ? NearDistanceWithRoads : NearDistance;

    // ---- Land across the sea ----

    // Land on another landmass the race's scouts have sighted from a boat: the nearest tile of it
    // they saw and how far that is from where they set out (the bearing and the distance a later
    // voyage sails back on), and once scouts have set foot on it, where they landed.
    public class Landfall
    {
        public int Landmass;
        public int X, Y, Distance, YearSighted;
        public string From;
        public int FromX, FromY;
        public int? YearLanded;
        public int LandingX, LandingY;
    }

    public List<Landfall> Landfalls { get; } = new List<Landfall>();
    // A voyage back to sighted land plans for its distance and this many tiles more, to look round.
    public const int LandfallMargin = 5;
    // A landmass this small or smaller counts as an island (sites across the sea from one are
    // favoured once it is full).
    public const int IslandSize = 2000;

    public int LandmassAt(int x, int y) => Landmasses.Of(Grid, Map, x, y);
    public int HomeLandmass => raceManager.spawnPoint == null ? -1 : LandmassAt(raceManager.spawnPoint.x, raceManager.spawnPoint.y);

    public bool SameLandmass(Town town, int x, int y)
    {
        int id = LandmassAt(town.Location.x, town.Location.y);
        return id >= 0 && id == LandmassAt(x, y);
    }

    // On another landmass than the one the race started on.
    public bool IsOverseas(int x, int y) => HasMap && HomeLandmass >= 0 && LandmassAt(x, y) != HomeLandmass;

    // After a trip: land on a landmass with none of the race's settlements that scouts saw for the
    // first time is a landfall; one they walked on is landed.
    public void NoteLandfalls(Expedition e)
    {
        if (!HasMap || e.Home == null) return;
        var ours = raceManager.buildingManager.AllTowns.Select(t => LandmassAt(t.Location.x, t.Location.y)).ToHashSet();
        int Dist(GenericCoordinate c) => Grid.Steps(c.x, c.y, e.Home.Location.x, e.Home.Location.y);
        var byLandmass = e.Seen.Concat(e.Explored)
            .Select(c => (c, id: LandmassAt(c.x, c.y)))
            .Where(p => p.id >= 0 && !ours.Contains(p.id))
            .GroupBy(p => p.id);
        foreach (var land in byLandmass)
        {
            var nearest = land.Select(p => p.c).OrderBy(Dist).First();
            Landfall known = Landfalls.FirstOrDefault(l => l.Landmass == land.Key);
            if (known == null)
            {
                known = new Landfall { Landmass = land.Key, YearSighted = raceManager.timeCounter.currentYear, Distance = int.MaxValue };
                Landfalls.Add(known);
                Log($"Scouts from {e.Home.Name} sighted land across the sea, {Dist(nearest)} tiles to the {Grid.Compass(e.Home.Location.x, e.Home.Location.y, nearest.x, nearest.y)}", "sighted", nearest.x, nearest.y);
            }
            if (Dist(nearest) < known.Distance)
            {
                known.X = nearest.x;
                known.Y = nearest.y;
                known.Distance = Dist(nearest);
                known.From = e.Home.Name;
                known.FromX = e.Home.Location.x;
                known.FromY = e.Home.Location.y;
            }
            if (known.YearLanded == null && land.Any(p => e.Explored.Contains(p.c)))
            {
                var landing = land.Select(p => p.c).Where(e.Explored.Contains).OrderBy(Dist).First();
                known.YearLanded = raceManager.timeCounter.currentYear;
                known.LandingX = landing.x;
                known.LandingY = landing.y;
                Log($"Scouts from {e.Home.Name} landed on the land across the sea, {Dist(landing)} tiles to the {Grid.Compass(e.Home.Location.x, e.Home.Location.y, landing.x, landing.y)}", "landed", landing.x, landing.y);
            }
        }
    }

    // A voyage back to land the race has sighted but never set foot on, if a settlement with a
    // way to the sea can pack for the distance: the nearest such landfall.
    public (int x, int y, int steps)? LandfallTarget(Town home, int scouts)
    {
        if (raceManager.technology?.Knows("rafts") != true || !HasMap) return null;
        foreach (Landfall l in Landfalls.Where(l => l.YearLanded == null)
                     .OrderBy(l => Grid.Steps(l.X, l.Y, home.Location.x, home.Location.y)))
        {
            int steps = Grid.Steps(l.X, l.Y, home.Location.x, home.Location.y) + LandfallMargin;
            if (!ExpeditionManager.Passable(BlockAt(l.X, l.Y), raceManager.technology)) continue;
            if (!ExpeditionManager.CanPack(raceManager, home, steps, true, scouts, (l.X, l.Y))) continue;
            return (l.X, l.Y, steps);
        }
        return null;
    }

    // Whether a site on another landmass is within settling reach of where the race's scouts
    // landed on it.
    private bool NearLanding(GenericCoordinate c)
    {
        int id = LandmassAt(c.x, c.y);
        return Landfalls.Any(l => l.YearLanded != null && l.Landmass == id
                                  && Grid.Steps(l.LandingX, l.LandingY, c.x, c.y) <= MaxSettleDistance);
    }

    // Whether the race has a settlement on the landmass (x, y) is on.
    public bool OnOurLand(int x, int y)
    {
        int id = LandmassAt(x, y);
        return id >= 0 && raceManager.buildingManager.AllTowns.Any(t => LandmassAt(t.Location.x, t.Location.y) == id);
    }

    // A tile with water beside it (side or corner): settlers coming by boat land there, and a
    // settlement there can have a landing (Settlements.IsCoastal).
    public bool BesideWater(int x, int y)
    {
        foreach (var (nx, ny) in Grid.Touching(x, y))
        {
            if (ExpeditionManager.IsWater(BlockAt(nx, ny))) return true;
        }
        return false;
    }

    // The shortest crossing the race knows to the landmass (x, y) is on: the nearest its scouts
    // sighted it from a settlement (null: none sighted).
    private int? Crossing(int x, int y)
    {
        int id = LandmassAt(x, y);
        var known = Landfalls.Where(l => l.Landmass == id).ToList();
        return known.Count == 0 ? null : known.Min(l => l.Distance);
    }

    // Whether a tile is a legal place for a settlement: explored land, not too close to any
    // settlement (ours or another race's, standing or being built), within MaxSettleDistance of one of ours (across water
    // only once the race has boats), or of where the race's scouts landed on a landmass across
    // the sea. On a landmass where the race has no settlement yet, the first one is a landing
    // place on the shore: settlers come by boat and don't carry their goods far inland.
    public bool CanSettle(GenericCoordinate c, Block block, List<Town> towns, List<Town> others, out int nearest)
    {
        nearest = int.MaxValue;
        if (block == null || ExpeditionManager.IsWater(block) || block.blockType == Blocktype.Peak) return false;
        // Not on land another race works.
        if (JobManager.ClaimedByOther(raceManager, c.x, c.y)) return false;
        bool boats = raceManager.technology?.Knows("rafts") == true;
        bool inReach = false;
        foreach (Town t in towns)
        {
            int d = Grid.Steps(t.Location.x, t.Location.y, c.x, c.y);
            if (d < MinTownSpacing) return false;
            nearest = Math.Min(nearest, d);
            if (d <= MaxSettleDistance && (boats || !HasMap || SameLandmass(t, c.x, c.y))) inReach = true;
        }
        if (HasMap && !OnOurLand(c.x, c.y))
        {
            if (!BesideWater(c.x, c.y)) return false;
            if (!inReach && !NearLanding(c)) return false;
        }
        else if (!inReach) return false;
        foreach (Town t in others)
        {
            if (Grid.Steps(t.Location.x, t.Location.y, c.x, c.y) < MinTownSpacing) return false;
        }
        return true;
    }

    private List<Town> OtherRacesTowns() =>
        raceManager.AllRaces.Where(r => r != raceManager && r.buildingManager?.StartingTown != null)
            .SelectMany(r => r.buildingManager.AllTowns.Concat(r.buildingManager.Foundings.Select(s => s.town))).ToList();

    public const float OverseasBonus = 10f;

    // How good a site is: what the new land it opens up would grow for this race (SiteValue, in
    // flat-land tiles), the free sources in reach of what the race is short of, water close by,
    // the race's favourite terrain underfoot, less the further it is from the race's other
    // settlements (unless it is overseas and home farmland is mostly worked).
    public float SiteScore(GenericCoordinate c, Block block, float value, int nearest)
    {
        float score = value + NeedBonus(c);
        if (Near(c.x, c.y, 1, b => b.isRiver || b.isCoast || b.isLake)) score += 5f;
        score += Terrain.Liking(raceManager.raceProperties.LandPreference, block.blockType) / 5f;
        // An island race with its island full (or no wood or ore on it) looks across the sea; its
        // first settlement there loses a point a tile beyond the shortest crossing it knows, so
        // the settlers land where the sea is narrowest.
        bool overseasWelcome = IsOverseas(c.x, c.y)
                               && Landmasses.SizeOf(Grid, Map, raceManager.spawnPoint.x, raceManager.spawnPoint.y) <= IslandSize
                               && (FoodLandTaken() >= LandFullShare || NeedsWood() || NeedsOre());
        int far = nearest - NearLimit();
        if (overseasWelcome && !OnOurLand(c.x, c.y)) far = nearest - (Crossing(c.x, c.y) ?? nearest);
        score -= Math.Max(0, far);
        if (overseasWelcome) score += OverseasBonus;
        return score;
    }

    // NeedWeight for each free source in walking reach of a material the race is short of, times
    // how short it is.
    private float NeedBonus(GenericCoordinate c)
    {
        if (Needs == null) return 0f;
        var wanted = ResourceNeeds.Materials.Where(m => Needs.Shortage(m) > 0.05f).ToList();
        if (wanted.Count == 0) return 0f;
        int reach = JobManager.Reach(raceManager);
        float bonus = 0f;
        foreach (var (x, y) in Grid.Within(c.x, c.y, reach))
        {
            Block b = BlockAt(x, y);
            if (b == null || !raceManager.jobManager.IsFree(raceManager, x, y)) continue;
            foreach (ExploreReason m in wanted)
            {
                if (ResourceNeeds.Has(m, b)) bonus += NeedWeight * Needs.Shortage(m);
            }
        }
        return bonus;
    }

    private bool Near(int x, int y, int radius, Func<Block, bool> match)
    {
        foreach (var (nx, ny) in Grid.Within(x, y, radius))
        {
            Block b = BlockAt(nx, ny);
            if (b != null && match(b)) return true;
        }
        return false;
    }

    // The best explored site for farmland: what it opens up must grow at least as much as
    // MinNewTilesForTown tiles of flat land.
    public CoordinateWithAmount PickExpansionLocation(List<CoordinateWithAmount> shortlist = null)
    {
        if (!HasMap) return null;
        var towns = raceManager.buildingManager.AllTowns;
        var others = OtherRacesTowns();
        CoordinateWithAmount best = null;
        float bestScore = float.MinValue;
        var top = new List<(CoordinateWithAmount site, float score)>();
        foreach (GenericCoordinate c in accessibleBlocks.ExploredBlocks)
        {
            Block block = BlockAt(c.x, c.y);
            if (!CanSettle(c, block, towns, others, out int nearest)) continue;
            float value = raceManager.jobManager.SiteValue(raceManager, c.x, c.y);
            if (value < MinNewTilesForTown) continue;
            float score = SiteScore(c, block, value, nearest);
            if (score > bestScore) { bestScore = score; best = new CoordinateWithAmount(c.x, c.y, (int)value); }
            if (shortlist != null) Shortlist(top, new CoordinateWithAmount(c.x, c.y, (int)value), score);
        }
        shortlist?.AddRange(top.Select(t => t.site));
        return best;
    }

    // The best explored site within reach of a known, unworked seam of ore (or stand of wood, or
    // rare stones).
    public CoordinateWithAmount ResourceSite(ExploreReason resource, List<CoordinateWithAmount> shortlist = null)
    {
        if (!HasMap) return null;
        Func<Block, bool> has = b => ResourceNeeds.Has(resource, b);
        var deposits = KnownFor(resource)
            .Where(c => Map.TryGetValue(c, out Block b) && has(b) && raceManager.jobManager.IsFree(raceManager, c.x, c.y))
            .ToList();
        if (deposits.Count == 0) return null;

        var towns = raceManager.buildingManager.AllTowns;
        var others = OtherRacesTowns();
        var candidates = new HashSet<GenericCoordinate>();
        foreach (GenericCoordinate d in deposits)
        {
            foreach (var (x, y) in Grid.Within(d.x, d.y, ResourceReach))
            {
                var c = new GenericCoordinate(x, y);
                if (accessibleBlocks.ExploredBlocks.Contains(c)) candidates.Add(c);
            }
        }

        CoordinateWithAmount best = null;
        float bestScore = float.MinValue;
        var top = new List<(CoordinateWithAmount site, float score)>();
        foreach (GenericCoordinate c in candidates)
        {
            Block block = BlockAt(c.x, c.y);
            if (!CanSettle(c, block, towns, others, out int nearest)) continue;
            float value = raceManager.jobManager.SiteValue(raceManager, c.x, c.y);
            int found = deposits.Count(d => Grid.Steps(d.x, d.y, c.x, c.y) <= ResourceReach);
            float score = SiteScore(c, block, value, nearest) + 10f * found;
            if (score > bestScore) { bestScore = score; best = new CoordinateWithAmount(c.x, c.y, (int)value); }
            if (shortlist != null) Shortlist(top, new CoordinateWithAmount(c.x, c.y, (int)value), score);
        }
        shortlist?.AddRange(top.Select(t => t.site));
        return best;
    }

    public void TownFounded(Town town, TownConstruction site = null)
    {
        SettlementsFounded++;
        ExploreAround(town.Location.x, town.Location.y, town.ExploredRadius);
        string why = town.FoundedFor switch
        {
            "ore" => "to mine ore",
            "wood" => "for wood",
            "luxury" => "for rare stones",
            "crowding" => "for room",
            "trade" => "to trade",
            "split" => "as a clan of its own",
            _ => "for farmland",
        };
        string built = site?.StartDay == null ? "" : $", after {raceManager.timeCounter.totalDays - site.StartDay} days of building ({site.RunsSent} {(site.RunsSent == 1 ? "load" : "loads")} carried there)";
        Log($"Founded {town.Name}, a camp, {why}{built}");
    }
}
