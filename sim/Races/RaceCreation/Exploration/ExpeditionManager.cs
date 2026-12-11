using System;
using System.Collections.Generic;
using System.Linq;
using RaceProgression.Compat;
using static MapData;

// Why a race sends scouts out (see ExplorationManager.Pressures).
public enum ExploreReason { Land, Ore, Wood, Crowding, Curiosity, Luxury }

// A party of scouts. It walks out towards a target a tile at a time, looks around there for a
// few days, then walks back the way it came, so it always finds its way home. What it sees joins
// the race's map only when someone gets back.
public class Expedition
{
    public ExploreReason Goal;
    public Town Home;
    public readonly List<Character> Members = new List<Character>();
    public readonly List<Job> Jobs = new List<Job>();
    public int X, Y;
    public int TargetX, TargetY;
    // Tiles walked on the way out, so the party can walk back.
    public readonly Stack<(int x, int y)> Path = new Stack<(int, int)>();
    public readonly HashSet<(int x, int y)> Visited = new HashSet<(int, int)>();
    public int MaxSteps;
    public int SearchDaysLeft;
    public bool Returning;
    public float Progress;
    public int Days;
    public int StartYear;
    public readonly HashSet<GenericCoordinate> Explored = new HashSet<GenericCoordinate>();
    public readonly HashSet<GenericCoordinate> Seen = new HashSet<GenericCoordinate>();
    // Races whose scouts this party met in the field (they meet when either party gets home).
    public readonly HashSet<RaceManager> Met = new HashSet<RaceManager>();
    public int Deaths;
    // A voyage of discovery: sailing out towards the unknown with nothing in sight (see
    // ExplorationManager.VoyageTarget).
    public bool Voyage;
    // A survey party: it walks to a site the race means to settle and looks over the land in
    // walking reach of it (ExplorationManager.HandleExpansion).
    public bool Survey;
    public bool Surveyed;
    // Food carried (days of food for one scout x scouts), days spent lost, and whether the party
    // turned back for want of food or set out in winter.
    public float Supplies;
    // Food each scout has eaten on the way out, and tiles walked out: what the way home will cost.
    public float EatenOut;
    public int StepsOut;
    // Other races' settlements the party saw (they join what the race knows when it gets home).
    public readonly Dictionary<Town, Sighting> Sightings = new Dictionary<Town, Sighting>();
    public int LostDays;
    public bool OutOfFood;
    public bool Winter;
    // Filled in on the way home, for the trip record (ExplorationManager.Trips).
    public int NewTiles;
    public string Found;
    public bool Success;
}

// A finished scouting trip, kept for the ScoutingMonitor and the race's reports.
public class ScoutTrip
{
    public int Year;
    public ExploreReason Goal;
    public string From;
    public int FromX, FromY, TargetX, TargetY;
    public int Scouts, Days, Deaths, NewTiles;
    public bool Lost, Voyage, Survey, Success, OutOfFood, Winter;
    public int LostDays;
    public float Supplies;
    public string Found;
    public int Distance => Math.Abs(TargetX - FromX) + Math.Abs(TargetY - FromY);
}

public class ExpeditionManager
{
    // Range (tiles out) and days per tile, by technology.
    public const int BaseRange = 15, TrailsRange = 20, HorseRange = 30, SailingRange = 40, NavigationRange = 60;
    public const float BaseDaysPerTile = 1f, TrailsDaysPerTile = 0.75f, HorseDaysPerTile = 0.4f, WaterDaysPerTile = 0.3f;
    public const float RoadsRange = 1.25f, RoadsSpeed = 0.75f;
    public const int SearchDays = 6;
    // A scout's chance of dying per day away, before terrain and technology (about 5-10 % per trip).
    public const float DeathChancePerDay = 0.0015f;
    // Races meet when their scouts come this close to each other, or to a settlement.
    public const int MeetDistance = 3;
    // From a settlement with a landing or a harbour, boats go further and lose fewer at sea.
    public const float DockRange = 1.5f, DockSafety = 0.5f;
    // Tiles a party sees from a boat: on open water the view runs to the horizon (on land, 2
    // beyond the tiles it explores).
    public const int SeaSight = 8;
    // How far from a settlement a party looks for the shore it puts out from.
    public const int ShoreSearch = 10;
    // Supplies: a party packs food for the trip it plans (out and back at this much slower than
    // open land, plus the days looking around), but no more than this share of its settlement's
    // store. Foraging on land with food on it feeds a scout half a day's need.
    public const float PlanSlowness = 1.3f, MaxStoreShare = 0.2f, ForageShare = 0.5f;
    // A party turns back while it still has food for the way home with this much to spare.
    public const float HomeMargin = 1.2f;
    // Without food, every day away is this much more dangerous.
    public const float HungerDanger = 4f;
    // Winter: trips set out with this share of the range and every winter day is more dangerous.
    public const float WinterRange = 0.6f, WinterDanger = 2f;
    // In forest, swamp and mountains a party without Trails & Paths may lose a day wandering.
    public const float LostChance = 0.04f;

    public List<Expedition> expeditions = new List<Expedition>();
    public GameManager gameManager;

    public void Initialise() => expeditions = new List<Expedition>();

    public static int Range(TechnologyManager tech)
    {
        float range = BaseRange;
        if (tech?.Knows("trails") == true) range = TrailsRange;
        if (tech?.Knows("horseback_riding") == true) range = HorseRange;
        if (tech?.Knows("roads") == true) range *= RoadsRange;
        if (tech?.Knows("sailing") == true) range = Math.Max(range, SailingRange);
        if (tech?.Knows("navigation") == true) range = Math.Max(range, NavigationRange);
        return (int)range;
    }

    // How far a voyage of discovery from this settlement can go: further from one with a dock, once
    // the race has boats. Scouts on foot keep Range(tech) wherever they set out from.
    public static int VoyageRange(RaceManager race, Town home)
    {
        int range = Range(race.technology);
        bool boats = race.technology?.Knows("rafts") == true;
        return boats && home != null && Settlements.HasDock(home) ? (int)(range * DockRange) : range;
    }

    public static float DaysPerTile(TechnologyManager tech)
    {
        float days = BaseDaysPerTile;
        if (tech?.Knows("trails") == true) days = TrailsDaysPerTile;
        if (tech?.Knows("horseback_riding") == true) days = HorseDaysPerTile;
        if (tech?.Knows("roads") == true) days *= RoadsSpeed;
        return days;
    }

    public static bool IsWater(Block block) =>
        block == null || block.isOcean || block.isLake || block.blockType == Blocktype.Water
        || block.blockType == Blocktype.Shallowwater || block.blockType == Blocktype.Deepwater || block.blockType == Blocktype.Nothing;

    public static bool IsHigh(Block block) =>
        block != null && (block.blockType == Blocktype.Hill || block.blockType == Blocktype.Highland
                          || block.blockType == Blocktype.Mountain || block.blockType == Blocktype.Peak || block.blockType == Blocktype.Snow);

    // Snow cover on land, hill or highland makes it this much slower and more dangerous, never
    // worse than a mountain.
    public const float SnowCoverHardship = 1.5f;

    // How much slower than open land a tile is to cross.
    public static float TerrainSlowness(Block block)
    {
        if (block == null) return 1f;
        switch (block.blockType)
        {
            case Blocktype.Mountain: case Blocktype.Peak: case Blocktype.Snow: return 3f;
        }
        float slowness = block.blockType switch
        {
            Blocktype.Hill or Blocktype.Highland or Blocktype.Swamp or Blocktype.Swamplowland => 2f,
            _ => block.hasWood || block.hasBonusWood ? 1.5f : 1f,
        };
        return block.isSnowCovered ? Math.Min(3f, slowness * SnowCoverHardship) : slowness;
    }

    // How much more dangerous than open land a tile is.
    public static float TerrainDanger(Block block)
    {
        if (block == null) return 1f;
        switch (block.blockType)
        {
            case Blocktype.Mountain: case Blocktype.Peak: case Blocktype.Snow: return 3f;
            case Blocktype.Swamp: case Blocktype.Swamplowland: case Blocktype.DryLand: case Blocktype.Sand: return 2f;
        }
        if (IsWater(block)) return 1.5f;
        return block.isSnowCovered ? SnowCoverHardship : 1f;
    }

    // Whether the race's scouts can cross the tile: land always; lakes and coastal water with
    // Rafts & Canoes; open sea with Sailing.
    public static bool Passable(Block block, TechnologyManager tech)
    {
        if (block == null || block.blockType == Blocktype.Nothing) return false;
        if (!IsWater(block)) return true;
        if (tech?.Knows("sailing") == true) return true;
        if (tech?.Knows("rafts") == true) return block.isLake || block.blockType == Blocktype.Shallowwater;
        return false;
    }

    // ---- Sending ----

    // minSteps: a party heading for a place it knows the distance to (land sighted on an earlier
    // voyage) plans for that distance, whatever its usual range.
    public Expedition Send(RaceManager race, ExploreReason goal, Town home, (int x, int y) target, int size, bool voyage = false, bool survey = false, int minSteps = 0)
    {
        int distance = Math.Abs(target.x - home.Location.x) + Math.Abs(target.y - home.Location.y);
        var expedition = new Expedition
        {
            Goal = goal, Home = home, X = home.Location.x, Y = home.Location.y, TargetX = target.x, TargetY = target.y,
            MaxSteps = Math.Max(TripRange(race, home, voyage, size), minSteps), StartYear = race.timeCounter.currentYear,
            Voyage = voyage, Survey = survey, Winter = IsWinter(race),
        };
        // A survey goes as far as the site, whatever its usual range.
        if (survey) expedition.MaxSteps = Math.Max(expedition.MaxSteps, distance + 2);
        for (int i = 0; i < size; i++)
        {
            Character scout = race.aliveCharacters.UnEmployed.FirstOrDefault(c => !race.aliveCharacters.OnExpedition.Contains(c))
                ?? race.jobManager.TakeWorkerFrom(race, j => !JobManager.IsFood(j.ResourceType) && j.ResourceType != GameResource.Builder && j.ResourceType != GameResource.Explorer)
                ?? race.jobManager.TakeWorkerFrom(race, j => JobManager.IsFood(j.ResourceType));
            if (scout == null) break;
            var job = new Job("Scout", GameResource.Explorer, 0, 0, null) { Town = home };
            race.jobManager.AddJob(job);
            race.jobManager.AssignJob(race, scout, job);
            race.aliveCharacters.OnExpedition.Add(scout);
            expedition.Members.Add(scout);
            expedition.Jobs.Add(job);
        }
        if (expedition.Members.Count == 0) return null;
        expedition.Supplies = Pack(race, home, expedition.MaxSteps, voyage, expedition.Members.Count, voyage ? target : null);
        // The food goes with them (scouts away eat what they carry, not from the store).
        int packed = (int)Math.Ceiling(expedition.Supplies * Math.Max(1, race.raceProperties.FoodConsumption));
        home.Store.Food -= packed;
        expedition.Supplies = packed / (float)Math.Max(1, race.raceProperties.FoodConsumption);
        string party = expedition.Members.Count == 1 ? "Set out alone" : $"Set out with {expedition.Members.Count - 1} other scouts";
        string purpose = survey ? $"to survey a site for {Describe(goal)}" : $"looking for {Describe(goal)}";
        foreach (Character member in expedition.Members)
            member.Life.Add(race.timeCounter.totalDays, LifeEventKind.Expedition, $"{party} from {home.Name}, {purpose}");
        expedition.Visited.Add((expedition.X, expedition.Y));
        expeditions.Add(expedition);
        return expedition;
    }

    public static bool IsWinter(RaceManager race) => race.resourceManager?.CurrentSeason == ResourceManager.Season.Winter;

    // Food the party packs, in scout-days: enough for the trip it plans, as far as its
    // settlement's store allows (a settlement short of food sends a shorter trip). toward: where a
    // voyage is headed (it walks to the shore that way first).
    public static float Pack(RaceManager race, Town home, int steps, bool voyage, int scouts, (int x, int y)? toward = null)
    {
        float wanted = (Wanted(race, home, steps, voyage, toward) + SearchDays) * scouts; // out, look round, home with a margin
        int eat = Math.Max(1, race.raceProperties.FoodConsumption);
        float spare = home == null ? wanted : Math.Max(0, home.Store.Food) * MaxStoreShare / eat;
        return Math.Min(wanted, spare);
    }

    // Food one scout needs to go this many tiles out and back with the margin: a voyage walks to
    // the shore first (ShoreSteps) and sails the rest.
    public static float Wanted(RaceManager race, Town home, int steps, bool voyage, (int x, int y)? toward = null) =>
        Wanted(steps, GroundCost(race, home), voyage ? ShoreSteps(race, home, toward) : -1);

    // shore: tiles walked before a voyage puts out (-1: the whole trip is on foot).
    private static float Wanted(int steps, float ground, int shore)
    {
        if (shore < 0) return (1 + HomeMargin) * steps * ground;
        shore = Math.Min(steps, shore);
        return (1 + HomeMargin) * (shore * ground + (steps - shore) * WaterDaysPerTile);
    }

    // Whether the settlement's store can feed a party of this size for a trip this long.
    public static bool CanPack(RaceManager race, Town home, int steps, bool voyage, int scouts, (int x, int y)? toward = null) =>
        Pack(race, home, steps, voyage, scouts, toward) >= (Wanted(race, home, steps, voyage, toward) + SearchDays) * scouts - 0.01f;

    // Tiles of land a voyage walks before it puts out: towards its target, the land on the way
    // to the first water (all of it if there is none); with no target, to the nearest water
    // (ShoreSearch when none is that close).
    public static int ShoreSteps(RaceManager race, Town home, (int x, int y)? toward = null)
    {
        var map = race.gameManager?.globalMap;
        if (home == null || map == null) return 0;
        if (toward != null)
        {
            int x = home.Location.x, y = home.Location.y, walked = 0;
            while (x != toward.Value.x || y != toward.Value.y)
            {
                int dx = toward.Value.x - x, dy = toward.Value.y - y;
                if (Math.Abs(dx) >= Math.Abs(dy)) x += Math.Sign(dx);
                else y += Math.Sign(dy);
                if (map.TryGetValue(new GenericCoordinate(x, y), out Block b) && IsWater(b)) return walked;
                walked++;
            }
            return walked;
        }
        for (int d = 1; d <= ShoreSearch; d++)
        {
            for (int dx = -d; dx <= d; dx++)
            {
                int dy = d - Math.Abs(dx);
                if (map.TryGetValue(new GenericCoordinate(home.Location.x + dx, home.Location.y + dy), out Block a) && IsWater(a)) return d - 1;
                if (dy != 0 && map.TryGetValue(new GenericCoordinate(home.Location.x + dx, home.Location.y - dy), out Block b) && IsWater(b)) return d - 1;
            }
        }
        return ShoreSearch;
    }

    // How far a party of this size can go from home now: its range (voyages from a dock further),
    // shorter in winter, and no further than the food it can pack allows.
    public static int TripRange(RaceManager race, Town home, bool voyage, int scouts)
    {
        int steps = voyage ? VoyageRange(race, home) : Range(race.technology);
        if (IsWinter(race)) steps = (int)(steps * WinterRange);
        scouts = Math.Max(1, scouts);
        float perScout = Pack(race, home, steps, voyage, scouts) / scouts - SearchDays;
        float ground = GroundCost(race, home);
        int shore = voyage ? ShoreSteps(race, home) : -1;
        while (steps > 0 && Wanted(steps, ground, shore) > perScout + 0.01f) steps--;
        return steps;
    }

    // Land round a settlement a party judges the going by.
    public const int GroundRadius = 6;

    // What a tile of walking costs a scout in food (days on the way x how fast the ground eats
    // supplies), on average over the land round the settlement: in mountains several times what it
    // costs on the plains. At least PlanSlowness x the open-land pace.
    public static float GroundCost(RaceManager race, Town home)
    {
        float pace = DaysPerTile(race.technology);
        var map = race.gameManager?.globalMap;
        if (home == null || map == null) return pace * PlanSlowness;
        float sum = 0f;
        int count = 0;
        for (int dx = -GroundRadius; dx <= GroundRadius; dx++)
        {
            int span = GroundRadius - Math.Abs(dx);
            for (int dy = -span; dy <= span; dy++)
            {
                if (!map.TryGetValue(new GenericCoordinate(home.Location.x + dx, home.Location.y + dy), out Block b) || IsWater(b)) continue;
                sum += TerrainSlowness(b) * GroundHunger(b);
                count++;
            }
        }
        return pace * Math.Max(PlanSlowness, count == 0 ? 1f : sum / count);
    }

    // How much faster than on open land a party eats its supplies on this ground.
    public static float GroundHunger(Block block) => 1f + 0.5f * (TerrainSlowness(block) - 1f);

    // Whether a party can lose its way on this tile (forest, swamp, mountains) without trails.
    public static bool CanGetLost(Block block, TechnologyManager tech)
    {
        if (block == null || tech?.Knows("trails") == true || IsWater(block)) return false;
        return block.hasWood || block.hasBonusWood || block.blockType is Blocktype.Swamp or Blocktype.Swamplowland
               or Blocktype.Mountain or Blocktype.Peak or Blocktype.Snow;
    }

    // ---- Daily ----

    public void UpdateExpeditions(RaceManager race)
    {
        if (expeditions.Count == 0) return;
        foreach (Expedition expedition in expeditions.ToList()) Day(race, expedition);
    }

    private void Day(RaceManager race, Expedition e)
    {
        e.Days++;
        // Scouts can also die of anything else while away.
        foreach (Character c in e.Members.Where(c => c.Data.deathCause != DeathCause.None).ToList()) e.Members.Remove(c);

        TechnologyManager tech = race.technology;
        Block here = BlockAt(e.X, e.Y);

        // Eating: from the supplies, less what the land gives; rough ground eats them faster.
        float need = e.Members.Count * GroundHunger(here);
        if (here != null && !IsWater(here) && (here.hasFood || here.hasBonusFood)) need *= 1f - ForageShare;
        bool fed = e.Supplies >= need;
        float left = Math.Max(0f, e.Supplies - need);
        Ledger.Out(race, TradeMaterial.Food, Ledger.Eaten, (e.Supplies - left) * Math.Max(1, race.raceProperties.FoodConsumption));
        e.Supplies = left;
        if (!e.Returning) e.EatenOut += need / e.Members.Count;

        float danger = DeathChancePerDay * TerrainDanger(here) * DangerFactor(race);
        if (IsWater(here) && e.Home != null && Settlements.HasDock(e.Home)) danger *= DockSafety;
        if (!fed) danger *= HungerDanger;
        if (IsWinter(race)) danger *= WinterDanger;
        foreach (Character c in e.Members.ToList())
        {
            if (Rng.Range(0f, 1f) >= danger) continue;
            e.Members.Remove(c);
            e.Deaths++;
            race.aliveCharacters.OnExpedition.Remove(c);
            race.characterFunctions.ProcessDeath(race, c, DeathCause.Expedition);
        }
        if (e.Members.Count == 0)
        {
            race.explorationManager.Log($"An expedition looking for {Describe(e.Goal)} never came back");
            race.explorationManager.ExpeditionReturned(e, success: false);
            End(race, e, home: false);
            return;
        }

        if (!e.Returning && e.SearchDaysLeft == 0 && e.Path.Count > 0 && e.X == e.TargetX && e.Y == e.TargetY) e.SearchDaysLeft = SearchDays;
        if (e.Survey && !e.Surveyed && e.SearchDaysLeft > 0) LookOverSite(race, e);

        // Food for the way home running low: turn back.
        if (!e.Returning && e.Supplies < HomeMargin * FoodHome(race, e) * e.Members.Count)
        {
            e.Returning = true;
            e.OutOfFood = true;
        }
        // Lost in the woods, swamps or mountains: a day wandering.
        if (CanGetLost(here, tech) && Rng.Range(0f, 1f) < LostChance)
        {
            e.LostDays++;
            return;
        }

        // Walking: a day's progress, slower over rough ground; boats are quick.
        float daysPerTile = IsWater(here) ? WaterDaysPerTile : DaysPerTile(tech) * TerrainSlowness(here);
        e.Progress += 1f / daysPerTile;
        while (e.Progress >= 1f)
        {
            e.Progress -= 1f;
            if (e.Returning)
            {
                if (e.Path.Count == 0) { Arrive(race, e); return; }
                var (x, y) = e.Path.Pop();
                MoveTo(race, e, x, y);
                if (e.Path.Count == 0) { Arrive(race, e); return; }
            }
            else if (e.SearchDaysLeft > 0 || e.Path.Count >= e.MaxSteps)
            {
                // Looking around near the target, then home.
                if (e.SearchDaysLeft <= 0) e.SearchDaysLeft = SearchDays;
                e.SearchDaysLeft--;
                if (e.SearchDaysLeft <= 0 || !Wander(race, e)) e.Returning = true;
            }
            else if (!StepTowardsTarget(race, e))
            {
                e.SearchDaysLeft = SearchDays; // can't get any closer: look around here
                if (e.Survey && !e.Surveyed) LookOverSite(race, e);
            }
        }
        // A party that can never get home (it shouldn't happen) is called back after two years.
        if (e.Days > 720) e.Returning = true;
    }

    // Food a scout needs to walk home the way the party came, judged by what each tile out has
    // cost so far (by the ground round home before the first step).
    private static float FoodHome(RaceManager race, Expedition e) =>
        e.Path.Count * (e.StepsOut > 0 ? e.EatenOut / e.StepsOut : e.Voyage ? WaterDaysPerTile : GroundCost(race, e.Home));

    // A survey party at the site (or as close as it can get) looks over the land in walking reach.
    private void LookOverSite(RaceManager race, Expedition e)
    {
        e.Surveyed = true;
        int reach = JobManager.Reach(race);
        ExplorationManager.AddCircle(e.X, e.Y, reach, e.Explored, gameManager?.globalMap);
        ExplorationManager.AddCircle(e.X, e.Y, reach + 2, e.Seen, gameManager?.globalMap);
    }

    private float DangerFactor(RaceManager race)
    {
        float factor = 1f;
        if (race.technology?.Knows("trails") == true) factor *= 0.75f;
        if (race.technology?.Knows("horseback_riding") == true) factor *= 0.75f;
        factor *= 1f - 0.3f * (race.trades?.Coverage.GetValueOrDefault("weapons") ?? 0f);
        return factor;
    }

    // One tile towards the target, preferring tiles not yet walked (and on a voyage, water: the
    // party sails rather than walking along the coast). False when stuck.
    private bool StepTowardsTarget(RaceManager race, Expedition e)
    {
        var options = new List<(int x, int y)> { (e.X + 1, e.Y), (e.X - 1, e.Y), (e.X, e.Y + 1), (e.X, e.Y - 1) };
        int current = Math.Abs(e.X - e.TargetX) + Math.Abs(e.Y - e.TargetY);
        var best = options
            .Where(p => !e.Visited.Contains(p) && Passable(BlockAt(p.x, p.y), race.technology))
            .Select(p => (p, d: Math.Abs(p.x - e.TargetX) + Math.Abs(p.y - e.TargetY)))
            .Where(o => o.d < current)
            .OrderBy(o => o.d).ThenBy(o => e.Voyage && !IsWater(BlockAt(o.p.x, o.p.y)) ? 1 : 0)
            .ThenBy(o => TerrainSlowness(BlockAt(o.p.x, o.p.y)))
            .Select(o => o.p).ToList();
        if (best.Count == 0) return false;
        e.Path.Push((e.X, e.Y));
        MoveTo(race, e, best[0].x, best[0].y);
        return true;
    }

    // A step to a neighbouring tile the party hasn't walked, if there is one.
    private bool Wander(RaceManager race, Expedition e)
    {
        var options = new List<(int x, int y)> { (e.X + 1, e.Y), (e.X - 1, e.Y), (e.X, e.Y + 1), (e.X, e.Y - 1) }
            .Where(p => !e.Visited.Contains(p) && Passable(BlockAt(p.x, p.y), race.technology)).ToList();
        if (options.Count == 0) return false;
        var next = options[Rng.Range(0, options.Count)];
        e.Path.Push((e.X, e.Y));
        MoveTo(race, e, next.x, next.y);
        return true;
    }

    private void MoveTo(RaceManager race, Expedition e, int x, int y)
    {
        if (!e.Returning) e.StepsOut++;
        e.X = x;
        e.Y = y;
        e.Visited.Add((x, y));
        Block here = BlockAt(x, y);
        int radius = IsHigh(here) ? 2 : 1;
        int sight = IsWater(here) ? SeaSight : radius + 2;
        ExplorationManager.AddCircle(x, y, radius, e.Explored, gameManager?.globalMap);
        ExplorationManager.AddCircle(x, y, sight, e.Seen, gameManager?.globalMap);
        foreach (Sighting s in global::Sightings.InSight(race, x, y, sight)) e.Sightings[s.Town] = s;
        MeetOthers(race, e);
    }

    // Reaching another race's settlement meets that race there and then; meeting its scouts in
    // the field is news the party carries home.
    public void MeetOthers(RaceManager race, Expedition e)
    {
        foreach (RaceManager other in race.AllRaces)
        {
            if (other == race || other.technology == null || !other.hasSpawnedInitialCharacters) continue;
            bool known = race.technology.Contacts.Contains(other);
            if (!known && other.buildingManager.AllTowns.Any(t => Math.Abs(t.Location.x - e.X) <= MeetDistance && Math.Abs(t.Location.y - e.Y) <= MeetDistance))
            {
                race.technology.MeetRace(other);
                race.explorationManager.Log($"Scouts reached {other.raceProperties.RaceName} land and met its people");
                other.explorationManager?.Log($"Scouts of {race.raceProperties.RaceName} came to one of our settlements");
                continue;
            }
            if (known || other.explorationManager?.expeditionManager == null) continue;
            foreach (Expedition theirs in other.explorationManager.expeditionManager.expeditions)
            {
                if (Math.Abs(theirs.X - e.X) > MeetDistance || Math.Abs(theirs.Y - e.Y) > MeetDistance) continue;
                e.Met.Add(other);
                theirs.Met.Add(race);
            }
        }
    }

    // Home: what was seen joins the race's map, and races met in the field are now known.
    private void Arrive(RaceManager race, Expedition e)
    {
        ExplorationManager exploration = race.explorationManager;
        var known = exploration.accessibleBlocks;
        // What the race didn't know before: forests show from afar (seen tiles), seams, rare
        // stones and farmland need a scout on the spot (explored tiles).
        var newWood = e.Seen.Concat(e.Explored).Distinct()
            .Where(c => !known.SeenBlocks.Contains(c) && BlockAt(c.x, c.y) is Block b && ResourceNeeds.Has(ExploreReason.Wood, b)).ToList();
        var newlyExplored = e.Explored.Where(c => !known.ExploredBlocks.Contains(c)).ToList();
        var newOre = newlyExplored.Where(c => BlockAt(c.x, c.y)?.hasMainOre == true).ToList();
        var newGems = newlyExplored.Where(c => BlockAt(c.x, c.y)?.hasLuxuryResource == true).ToList();
        var newFarmland = newlyExplored.Where(c => BlockAt(c.x, c.y) is Block b && !IsWater(b)
                                                   && Terrain.Fertility(race, b) >= ScoutReports.GoodFarmland).ToList();
        // Land across the sea first sighted on this trip, and land across the sea set foot on.
        exploration.NoteLandfalls(e);
        known.ExploredBlocks.UnionWith(e.Explored);
        known.SeenBlocks.UnionWith(e.Seen);
        known.SeenBlocks.UnionWith(e.Explored);
        int newTiles = newlyExplored.Count;

        foreach (Sighting s in e.Sightings.Values) exploration.Remember(s);
        var met = new List<string>();
        foreach (RaceManager other in e.Met)
        {
            if (race.technology.Contacts.Contains(other)) continue;
            race.technology.MeetRace(other);
            met.Add(other.raceProperties.RaceName);
            other.explorationManager?.Log($"Scouts of {race.raceProperties.RaceName} were met in the wilds");
        }
        ScoutReport report = ScoutReports.Make(race, e, newWood, newOre, newGems, newFarmland, met, e.Sightings.Values.ToList());
        exploration.AddReport(report);
        string lost = e.Deaths > 0 ? $", {e.Deaths} lost" : "";
        string trip = e.Survey ? $"surveying a site for {Describe(e.Goal)}" : $"looking for {Describe(e.Goal)}";
        exploration.Log($"Scouts back from {trip} after {e.Days} days{lost}: {report.Text}");
        bool success = e.Survey || e.Goal switch
        {
            ExploreReason.Ore => newOre.Count > 0,
            ExploreReason.Wood => newWood.Count > 0,
            ExploreReason.Luxury => newGems.Count > 0,
            ExploreReason.Land or ExploreReason.Crowding => exploration.PickExpansionLocation() != null,
            _ => true,
        };
        e.NewTiles = newTiles;
        e.Found = report.Text;
        e.Success = success;
        exploration.ExpeditionReturned(e, success);
        End(race, e, home: true);
    }

    private void End(RaceManager race, Expedition e, bool home)
    {
        foreach (Job job in e.Jobs) race.jobManager.RemoveJob(race, job);
        foreach (Character c in e.Members) race.aliveCharacters.OnExpedition.Remove(c);
        if (home)
        {
            foreach (Character c in e.Members)
                c.Life.Add(race.timeCounter.totalDays, LifeEventKind.Expedition, $"Came back from scouting after {e.Days} days");
            // What they didn't eat goes back in the store.
            int back = e.Home != null ? (int)(e.Supplies * Math.Max(1, race.raceProperties.FoodConsumption)) : 0;
            if (e.Home != null) e.Home.Store.Food += back;
            Ledger.Out(race, TradeMaterial.Food, Ledger.Eaten, e.Supplies * Math.Max(1, race.raceProperties.FoodConsumption) - back);
        }
        if (!home) Ledger.Out(race, TradeMaterial.Food, "lost with scouts", e.Supplies * Math.Max(1, race.raceProperties.FoodConsumption));
        expeditions.Remove(e);
        race.explorationManager.ExpeditionsSent++;
        if (!home) race.explorationManager.ExpeditionsLost++;
        race.explorationManager.ScoutDeaths += e.Deaths;
        race.explorationManager.Trips.Add(new ScoutTrip
        {
            Year = e.StartYear, Goal = e.Goal, From = e.Home?.Name, FromX = e.Home?.Location.x ?? e.X, FromY = e.Home?.Location.y ?? e.Y,
            TargetX = e.TargetX, TargetY = e.TargetY, Scouts = e.Members.Count + e.Deaths, Days = e.Days, Deaths = e.Deaths,
            LostDays = e.LostDays, OutOfFood = e.OutOfFood, Winter = e.Winter, Supplies = e.Supplies,
            Lost = !home, Voyage = e.Voyage, Survey = e.Survey, Success = home && e.Success, NewTiles = e.NewTiles, Found = e.Found,
        });
    }

    public static string Describe(ExploreReason reason) => reason switch
    {
        ExploreReason.Land => "farmland",
        ExploreReason.Ore => "ore",
        ExploreReason.Wood => "wood",
        ExploreReason.Crowding => "room to settle",
        ExploreReason.Luxury => "rare stones",
        _ => "what lies beyond",
    };

    private Block BlockAt(int x, int y)
    {
        Block block = null;
        gameManager?.globalMap?.TryGetValue(new GenericCoordinate(x, y), out block);
        return block;
    }
}
