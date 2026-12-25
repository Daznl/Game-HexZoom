using RaceProgression.Compat;
using System.Collections;
using System.Collections.Generic;
using System;
using System.Linq;
using static MapData;
using System.Text;

public class Job
{
    //public int JobId { get; private set; }

    public string JobName;
    public GameResource ResourceType;
    public int ResourcesGathered;
    // A field's, orchard's or herd's exact food a day; ResourcesGathered is it rounded. A first field gives about 1.8, which whole
    // numbers can't hold. 0 for every other job.
    public float FieldYield;
    public float Amount => FieldYield > 0f ? FieldYield : ResourcesGathered;
    public int Priority;
    public Character AssignedCharacter;
    // A technology the race must know before anyone can take this job (null = always open).
    public string RequiresTech;
    // The trade, for Craft and Service jobs (see TradeManager).
    public TradeDefinition Trade;
    // The building, for builder jobs (builders practise its technologies, see TechnologyManager).
    public BuildingDefinition Building;
    // The settlement the job works for: a gathering job's tile belongs to the nearest one, a
    // trade works in its settlement's workshops, a scout for the settlement it set out from. Null
    // for work any settlement's people may take (builders, who build wherever the race needs).
    public Town Town;
    // The tile a gathering job works (-1 for work in a settlement or wherever the race needs).
    public int TileX = -1, TileY = -1;
    public bool OnTile => TileX >= 0;
    // What is left on that tile (Land), taken from as the job gathers; null off the map.
    public TileStock Stock;
    // Closed by the settlement for now (it needs no more of what the job brings in, see Forests).
    public bool Closed;
    // No way there on foot from its settlement (see Tracks.Walk).
    public bool CutOff;
    // Felling a forest being cleared for fields: planned work, ranked above everyday gathering.
    public bool Clearing;
    // The built land this job works a slot of (fields, pasture, camps; null for work that needs none), its slot and its tag.
    public Site Site;
    public int SiteSlot;
    public string SiteTag;

    // The holder's level on this job, asked for every working day (see ProfessionManager.LevelOn);
    // kept until the month, the holder, their experience or the work changes.
    internal ProfessionLevel CachedLevel;
    internal Character CachedLevelHolder;
    internal int CachedLevelMonth = int.MinValue;
    internal int CachedLevelVersion;
    internal GameResource CachedLevelResource;
    internal TradeDefinition CachedLevelTrade;

    // Adjusted constructor
    public Job(string jobName, GameResource resourceType, int resourcesGathered, int priority, Character assignedCharacter)
    {
        JobName = jobName;
        ResourceType = resourceType;
        ResourcesGathered = resourcesGathered;
        Priority = priority;
        AssignedCharacter = assignedCharacter;
    }
}
public class JobManager
{
    private int nextJobId = 1; // Unique job ID generator for this instance

    public List<Job> Jobs;
    public List<Job> availableJobs;
    public List<Job> activeJobs;

    public List<Job> activeBuildJobs;


    public void Initialise(RaceManager raceManager)
    {
        Jobs = new List<Job>();
        activeJobs = new List<Job>();
        availableJobs = new List<Job>();
        activeBuildJobs = new List<Job>();

        CreateJobsAroundSpawn(raceManager);
    }

    // What the first farmer brings in, in grown-ups fed (rations, decision 282), before any farming technology: on flat ground two steps from the
    // settlement, where a worker has ReferenceGathered stamina left (7, less 2 a step). Nearer land gives more, further less.
    // technologies.json raises it through foodYield: agriculture 1.5, plough 1.8, iron working 1.9, crop rotation 2.2.
    public const float FirstFieldFeeds = 1.8f;
    private const float ReferenceGathered = 3f;
    private const float FieldScale = FirstFieldFeeds / ReferenceGathered;

    // Workers one food tile can take: each extra worker yields less (diminishing returns), so a
    // growing village farms its land harder for less food per person instead of standing idle.
    // Workers 4-5 need Agriculture, 6 Irrigation. A slot that would bring in next to nothing (on poor, distant tiles)
    // isn't offered.
    public static readonly IReadOnlyList<(float yield, string tech)> FoodSlots = new List<(float, string)>
    {
        (FieldScale, null), (FieldScale * 5 / 7, null), (FieldScale * 3.5f / 7, null),
        (FieldScale * 2.5f / 7, "agriculture"), (FieldScale * 2 / 7, "agriculture"), (FieldScale * 1.5f / 7, "irrigation"),
    };

    // Water can't be farmed. Anyone can gather shellfish and wade for fish along the shore; nets,
    // weirs and boats let more people fish further out.
    public static readonly IReadOnlyList<(float yield, string tech)> WaterFishSlots = new List<(float, string)>
    {
        (0.5f, null), (0.4f, "fishing"), (0.3f, "fishing"), (0.25f, "rafts"), (0.2f, "sailing"), (0.15f, "navigation"),
    };
    // Fields beside a river or the sea also have a little fishing.
    public static readonly IReadOnlyList<(float yield, string tech)> ShoreFishSlots = new List<(float, string)>
    {
        (0.4f, "fishing"), (0.25f, "rafts"),
    };
    // Herds graze the land around the fields. One herder tends a whole pasture (Herds.PerHerder), so a pasture feeds far fewer
    // people for its ground than a field, and its other places are work only where the fields round it feed more animals. The figure is what
    // the herder brings in with all of them there (Herds.Share), on the best grazing (Terrain.Grazing).
    public static readonly IReadOnlyList<(float yield, string tech)> HerdSlots = new List<(float, string)>
    {
        (0.3f, "husbandry"), (0.3f, "husbandry"), (0.3f, "husbandry"),
    };
    // Rough land's own table until decision 269. Nothing new uses it, but saves from before then point to it by name.
    public static readonly IReadOnlyList<(float yield, string tech)> RoughLandHerdSlots = new List<(float, string)>
    {
        (0.35f, "husbandry"), (0.35f, "husbandry"), (0.35f, "husbandry"),
    };
    // Wood, ore, rare stone and the sea's edge can be picked over by hand (the first, "free" slot: nothing to build, so a young
    // settlement is never locked out of building). The others need a logging camp, a mine, a quarry or a fishing camp.
    public static readonly IReadOnlyList<(float yield, string tech)> WoodSlots = new List<(float, string)> { (0.6f, null), (1f, null), (1f, null) };
    public static readonly IReadOnlyList<(float yield, string tech)> OreSlots = new List<(float, string)>
    {
        (0.5f, null), (1f, "mining"), (1f, "mining"), (1f, "mining"), (1f, "mining"),
    };
    public static readonly IReadOnlyList<(float yield, string tech)> StoneSlots = new List<(float, string)> { (0.5f, null), (1f, "mining"), (1f, "mining") };
    // Gold and silver are washed out of the gravel and picked from the surface from the start; a mine reaches more. A day's
    // digging gives very little (decision 288), but each bit is worth PreciousWorth loads of anything else.
    public const int PreciousWorth = 6;
    public static readonly IReadOnlyList<(float yield, string tech)> PreciousSlots = new List<(float, string)>
    {
        (0.12f, null), (0.12f, null), (0.2f, "mining"), (0.2f, "mining"),
    };
    // Fruit and nuts from planted trees: less than a first field, and nothing for six years.
    public static readonly IReadOnlyList<(float yield, string tech)> OrchardSlots = new List<(float, string)>
    {
        (FieldScale * 4.5f / 7, "tree_planting"), (FieldScale * 3.5f / 7, "tree_planting"),
    };
    private const string OrchardTag = "orchard";

    // Births by the share of workers with no job: unchanged up to 10 % idle (people between jobs),
    // then falling, to almost none at 55 % idle. Couples who can't make a living wait.
    public static float BirthModifierForIdle(float idleShare) => Math.Clamp(1f - 2f * (idleShare - 0.1f), 0.05f, 1f);

    public static float IdleShare(RaceManager race)
    {
        int workers = race.aliveCharacters.Workers.Count;
        return workers == 0 ? 0f : race.aliveCharacters.UnEmployed.Count / (float)workers;
    }

    // Jobs that feed people.
    public static bool IsFood(GameResource resource) =>
        resource == GameResource.MainFood || resource == GameResource.BonusFood || resource == GameResource.Fish || resource == GameResource.Herd;

    private static bool IsWater(Block block) =>
        block != null && (block.isOcean || block.isLake || block.blockType == Blocktype.Water
                          || block.blockType == Blocktype.Shallowwater || block.blockType == Blocktype.Deepwater);

    private static bool IsPasture(Block block) =>
        block != null && !IsWater(block) && block.blockType != Blocktype.Mountain && block.blockType != Blocktype.Peak && block.blockType != Blocktype.Snow
        && block.blockType != Blocktype.Swamp && block.blockType != Blocktype.Swamplowland;

    // Open, and the slot it works is built and sown: the jobs people can be given. A hungry settlement also forages and hunts
    // where no camp stands.
    public static bool Workable(Job job, RaceManager raceManager) =>
        IsOpen(job, raceManager)
        && (job.Site == null
            || job.SiteSlot < job.Site.Capacity && Sites.Ripeness(job, raceManager) > 0f
            || IsWild(job) && job.Town != null && Hungry(job.Town));

    // Food that is there without anything built (a camp only makes room for more of it in good times).
    private static bool IsWild(Job job) => job.SiteTag is "forage" or "game" or "fish";

    // Under this share of the store's room a settlement lives off the wild and starts no land.
    public const float HungerShare = 0.25f;
    public static bool Hungry(Town town) => town.Store.Food < HungerShare * town.FoodState.StorageCapacity;

    // Whether the race can take this job yet, and its settlement hasn't closed it.
    public static bool IsOpen(Job job, RaceManager raceManager) => !job.Closed && Unlocked(job, raceManager) && !HuntedThin(job) && !WorkedOut(job);

    // A seam with nothing left in it.
    public static bool WorkedOut(Job job) =>
        job.Stock != null
        && (job.ResourceType is GameResource.MainOre or GameResource.BonusOre && job.Stock.Ore < 1
            || job.ResourceType == GameResource.LuxuryResource && job.Stock.Stone < 1
            || job.ResourceType == GameResource.Precious && job.Stock.Precious < 1);

    // Game so scarce that nobody would set out after it (see Land.WorthHunting). The ground is left to recover.
    private static bool HuntedThin(Job job) =>
        job.ResourceType == GameResource.BonusFood && job.Stock != null && job.Stock.Animals != 0 && Land.Catch(job.Stock) < Land.WorthHunting;

    // Whether the race knows what the job needs (closed or not).
    public static bool Unlocked(Job job, RaceManager raceManager) =>
        !job.CutOff && (job.RequiresTech == null || raceManager.technology?.Knows(job.RequiresTech) == true);

    // ---- Forests (see Forests, docs/RESOURCES_PLAN.md phase 2) ----

    // A tile with trees on it: no fields until it is cleared.
    public static bool Wooded(Block block) => block != null && (block.hasWood || block.hasBonusWood);

    // Extra woodcutters on a forest being cleared for fields.
    // Below builders on a new settlement (Founding.BuilderPriority 40), above everyday work.
    public const int ClearingPriority = 20;
    public static readonly IReadOnlyList<(float yield, string tech)> ClearingSlots = new List<(float, string)> { (1f, null), (1f, null), (1f, null) };
    private const string ClearingTag = "clearing";
    // Woodland gives a little food to gatherers (nuts, berries, roots): one job, under a third of a
    // first field. Clearing the tile replaces it with fields.
    public static readonly IReadOnlyList<(float yield, string tech)> ForageSlots = new List<(float, string)> { (0.2f, null) };
    private const string ForageTag = "forage";

    // Closes a job for now (its worker, if any, looks for other work) or opens it again.
    public void SetClosed(RaceManager raceManager, Job job, bool closed)
    {
        if (job.Closed == closed) return;
        job.Closed = closed;
        if (closed && job.AssignedCharacter != null) UnassignJob(raceManager, job.AssignedCharacter, job);
    }

    public void SetCutOff(RaceManager raceManager, (int x, int y) at, bool cutOff)
    {
        if (!workedTiles.TryGetValue(at, out WorkedTile tile)) return;
        foreach (Job job in tile.Work.SelectMany(w => w.Jobs))
        {
            if (job.CutOff == cutOff) continue;
            job.CutOff = cutOff;
            if (cutOff && job.AssignedCharacter != null) UnassignJob(raceManager, job.AssignedCharacter, job);
        }
    }

    // A forest tile begins being cleared: more woodcutters can work it.
    public void BeginClearing(RaceManager raceManager, int x, int y)
    {
        if (!workedTiles.TryGetValue((x, y), out WorkedTile tile) || tile.Work.Any(w => w.Tag == ClearingTag)) return;
        tile.Work.Add(new TileWork { Resource = GameResource.MainWood, Tag = ClearingTag, Slots = ClearingSlots });
        Refresh(raceManager, tile);
    }

    // A forest tile cut bare: its woodcutting ends, the trees are gone from the map and it gets fields.
    public void ClearForest(RaceManager raceManager, int x, int y)
    {
        if (!workedTiles.TryGetValue((x, y), out WorkedTile tile)) return;
        foreach (TileWork work in tile.Work.Where(w => w.Resource is GameResource.MainWood or GameResource.BonusWood).ToList())
        {
            foreach (Job job in work.Jobs) RemoveJob(raceManager, job);
            tile.Work.Remove(work);
        }
        Block block = null;
        raceManager.gameManager?.globalMap?.TryGetValue(new GenericCoordinate(x, y), out block);
        if (block != null) block.hasWood = block.hasBonusWood = false;
        // Grass comes up where the trees stood.
        foreach (TileWork herd in tile.Work.Where(w => w.Resource == GameResource.Herd)) herd.Fertility = Terrain.Grazing(raceManager, block);
        // With the trees go the logging camps, and the open ground can take an orchard.
        if (raceManager.gameManager?.Land?.At(x, y) is TileStock bare) Sites.Remove(bare.Logging);
        if (TakesOrchard(block) && !tile.Work.Any(w => w.Tag == OrchardTag))
            tile.Work.Add(new TileWork { Resource = GameResource.MainFood, Tag = OrchardTag, Slots = OrchardSlots, Fertility = Terrain.Fertility(raceManager, block) });
        foreach (TileWork forage in tile.Work.Where(w => w.Tag == ForageTag).ToList())
        {
            foreach (Job job in forage.Jobs) RemoveJob(raceManager, job);
            tile.Work.Remove(forage);
        }
        if (!IsWater(block) && !tile.Work.Any(w => w.Resource == GameResource.MainFood))
            tile.Work.Add(new TileWork { Resource = GameResource.MainFood, Tag = "food", Slots = FoodSlots, Fertility = Terrain.Fertility(raceManager, block) });
        Refresh(raceManager, tile);
    }

    // A cleared tile gone back to woodland: its work is described again, as for a forest nobody has touched.
    public void Rewild(RaceManager raceManager, int x, int y)
    {
        if (!workedTiles.TryGetValue((x, y), out WorkedTile tile)) return;
        foreach (Job job in tile.Work.SelectMany(w => w.Jobs).ToList()) RemoveJob(raceManager, job);
        tile.Work.Clear();
        DescribeWork(raceManager, tile);
        Refresh(raceManager, tile);
    }

    // --- Walking to work (see docs/TRAVEL.md) ---
    // A worker has Stamina for the day. The walk out and the loaded walk home are paid first, and
    // what is left goes to gathering. Paths, baskets, pack animals, carts and roads make each leg
    // cheaper (the walkOut and walkHome effects), so the same tile yields more and land further
    // out comes within reach. Each leg costs at least MinLegCost of the race's MovementCost a tile.
    public const float MinLegCost = 0.1f;

    // Stamina per tile of distance, there and back.
    public static float TileCost(RaceManager race)
    {
        TechnologyManager tech = race.technology;
        float walkOut = Math.Max(MinLegCost, 1f + (tech?.TechModifier(TechEffect.WalkOut) ?? 0f));
        float walkHome = Math.Max(MinLegCost, 1f + (tech?.TechModifier(TechEffect.WalkHome) ?? 0f));
        return race.raceProperties.MovementCost * (walkOut + walkHome);
    }

    // Stamina left for gathering on a tile this far from the settlement.
    public static float Gathered(RaceManager race, int distance) =>
        race.raceProperties.Stamina - distance * TileCost(race);

    // The furthest tile (in steps) a worker can reach with at least 1 stamina left to gather.
    public static int Reach(RaceManager race)
    {
        float cost = TileCost(race);
        return cost <= 0f ? 0 : (int)Math.Floor((race.raceProperties.Stamina - 1) / cost + 1e-4f);
    }

    // One kind of work on a tile: its slot table (null for a single job) and the jobs made so far.
    private class TileWork
    {
        public GameResource Resource;
        public string Tag;
        public IReadOnlyList<(float yield, string tech)> Slots;
        // The first slots that need nothing built.
        public int Free;
        // Food from the land: the share of a flat tile's harvest it gives this race (see Terrain).
        public float Fertility = 1f;
        public readonly List<Job> Jobs = new List<Job>();
    }

    // A tile some settlement works: the nearest settlement (the older one on a tie), its walk from
    // there, and the work on it.
    private class WorkedTile
    {
        public int X, Y;
        public int Distance;
        // How long the trip is in open flat hexes (see Tracks); 0 until measured, when the distance stands for it.
        public float Effort;
        public Town Town;
        public readonly List<TileWork> Work = new List<TileWork>();
    }

    // Tiles that already have gathering jobs, so towns with overlapping land don't double them up.
    private readonly Dictionary<(int x, int y), WorkedTile> workedTiles = new Dictionary<(int x, int y), WorkedTile>();
    // Every settlement whose land is worked, so new reach can be opened around each of them.
    private readonly List<(int x, int y)> centres = new List<(int x, int y)>();
    private readonly List<Town> centreTowns = new List<Town>();

    // The settlement a worked tile belongs to (null if it isn't worked, or in tests without towns).
    public Town TownOfTile(int x, int y) => workedTiles.TryGetValue((x, y), out WorkedTile tile) ? tile.Town : null;
    // The TileCost the jobs' yields were worked out with.
    private float tileCost = -1f;

    // Every worked tile, with who walks there and what they bring in (in order of place, so that dice don't depend on it).
    public IEnumerable<Trip> Trips() => workedTiles.Values.OrderBy(t => t.X).ThenBy(t => t.Y).Select(t =>
    {
        var trip = new Trip { X = t.X, Y = t.Y, Town = t.Town };
        foreach (Job job in t.Work.SelectMany(w => w.Jobs))
        {
            if (job.AssignedCharacter == null) continue;
            trip.Workers++;
            trip.Value += job.ResourcesGathered * Tracks.Worth(job.ResourceType);
        }
        return trip;
    });

    // The length of the trip to a tile has been measured: its yields follow when that changes them.
    public void SetEffort(RaceManager raceManager, (int x, int y) at, float effort)
    {
        if (!workedTiles.TryGetValue(at, out WorkedTile tile) || Math.Abs(tile.Effort - effort) < 0.05f) return;
        tile.Effort = effort;
        Refresh(raceManager, tile);
    }

    public bool IsWorked(int x, int y) => workedTiles.ContainsKey((x, y));
    public int WorkedTileCount => workedTiles.Count;

    // A tile another race already works, or another race's settlement stands on: it is theirs, so
    // this race never works it (first come, first served; see docs/TRAVEL.md).
    public static bool ClaimedByOther(RaceManager raceManager, int x, int y)
    {
        foreach (RaceManager other in raceManager.AllRaces)
        {
            if (other == raceManager) continue;
            // Ground another race is building a settlement on is theirs from the day they chose it (decision 280).
            if (other.buildingManager?.StartingTown?.townConstructionInProgress.Exists(s => s.location.x == x && s.location.y == y) == true) return true;
            if (other.jobManager == null) continue;
            if (other.jobManager.workedTiles.ContainsKey((x, y)) || other.jobManager.centres.Contains((x, y))) return true;
        }
        return false;
    }

    // A tile this race could still start working: not worked by it, and not another race's.
    public bool IsFree(RaceManager raceManager, int x, int y) => !workedTiles.ContainsKey((x, y)) && !ClaimedByOther(raceManager, x, y);

    // How many tiles in walking range of (centreX, centreY) have no gathering jobs yet (by this race
    // or any other), i.e. how much new land a town there would open up. Same reach as CreateJobsAround.
    public int UnworkedTilesAround(RaceManager raceManager, int centreX, int centreY)
    {
        int reach = Reach(raceManager);
        int count = 0;
        foreach (var (x, y) in raceManager.Grid.Within(centreX, centreY, reach))
        {
            if (x == centreX && y == centreY) continue;
            if (IsFree(raceManager, x, y)) count++;
        }
        return count;
    }

    public const float WoodedSiteShare = 0.3f;

    // What a settlement here would open up, in flat-land tiles: each free tile in walking range
    // counts its fertility for this race (see Terrain), water a little for fishing.
    public float SiteValue(RaceManager raceManager, int centreX, int centreY)
    {
        int reach = Reach(raceManager);
        var map = raceManager.gameManager?.globalMap;
        float value = 0f;
        foreach (var (x, y) in raceManager.Grid.Within(centreX, centreY, reach))
        {
            if (x == centreX && y == centreY) continue;
            if (!IsFree(raceManager, x, y)) continue;
            Block block = null;
            map?.TryGetValue(new GenericCoordinate(x, y), out block);
            // Woodland counts for a share: it has to be cleared before it is farmed.
            value += IsWater(block) ? Terrain.WaterSiteValue : Terrain.Fertility(raceManager, block) * (Wooded(block) ? WoodedSiteShare : 1f);
        }
        return value;
    }

    public void CreateJobsAroundSpawn(RaceManager raceManager)
    {
        CreateJobsAround(raceManager, raceManager.spawnPoint.x, raceManager.spawnPoint.y, raceManager.buildingManager?.StartingTown);
    }

    // Creates gathering jobs on the unworked tiles within walking range of a settlement.
    // Called for the spawn point and for every completed expansion town.
    public void CreateJobsAround(RaceManager raceManager, int centreX, int centreY, Town town = null)
    {
        if (tileCost < 0f) tileCost = TileCost(raceManager);
        centres.Add((centreX, centreY));
        centreTowns.Add(town);
        OpenLandAround(raceManager, centreX, centreY, town);
        // A race that has not arrived yet gets its plots when it does (FoundSpawnLand): laid now they would be scrub by then.
        if (raceManager.hasSpawnedInitialCharacters) FoundLand(raceManager, centreX, centreY);
    }

    // The first band has arrived: its plots round the spawn point.
    public void FoundSpawnLand(RaceManager raceManager) => FoundLand(raceManager, raceManager.spawnPoint.x, raceManager.spawnPoint.y);

    // The settlers' first plots: at most three, one slot each, the best by first-slot yield close to a new settlement, of the uses the
    // race can already work (a plot is one use of one tile; a pasture needs husbandry). Everything else is built (see LandPlanner).
    private void FoundLand(RaceManager raceManager, int centreX, int centreY)
    {
        int year = raceManager.timeCounter?.currentYear ?? 0;
        var plots = new List<(float score, int x, int y, Site site)>();
        bool spare = Herds.HasSpare(raceManager);
        foreach (WorkedTile tile in workedTiles.Values)
        {
            if (raceManager.Grid.Steps(centreX, centreY, tile.X, tile.Y) > Sites.FoundersReach) continue;
            foreach (Job job in tile.Work.SelectMany(w => w.Jobs))
                // A pasture is a founding plot only where there are animals to put in it.
                if (job.Site != null && job.SiteSlot == 0 && job.SiteTag != OrchardTag && IsFood(job.ResourceType) && Unlocked(job, raceManager)
                    && (job.SiteTag != "herd" || Herds.Promise(raceManager, job.Stock, spare) > 0f))
                    plots.Add((job.Amount * Tilth.Yield(job), tile.X, tile.Y, job.Site));
        }
        // OrderBy is stable, so a tile's uses of equal yield keep the order its work was described in.
        foreach (var plot in plots.OrderByDescending(p => p.score).ThenBy(p => p.x).ThenBy(p => p.y).Take(Sites.FoundersPlots))
            Sites.Found(plot.site, Sites.FoundersSlots, year);
    }

    /// <summary>The tiles this race works.</summary>
    public IEnumerable<(int x, int y)> WorkedTiles => workedTiles.Keys;

    // Once a month: the field jobs on resting or flooded slots are closed and the others opened (see Tilth, Shocks).
    public void SiteMonth(RaceManager raceManager)
    {
        List<Job> built = Jobs.Where(j => j.Site != null).ToList();
        foreach (Job job in built)
            if (job.SiteTag == "food") SetClosed(raceManager, job, job.Site.Rests(job.SiteSlot) || job.Site.SpoiledAt(job.SiteSlot));
            else if (job.SiteTag == "fish") SetClosed(raceManager, job, job.Site.SpoiledAt(job.SiteSlot));
    }

    // What the standing forests on the land a settlement works regrow in a year between them.
    public double Regrowth(RaceManager raceManager, Town town)
    {
        double regrowth = 0;
        foreach (WorkedTile tile in workedTiles.Values)
            if (tile.Town == town && raceManager.gameManager.Land.At(tile.X, tile.Y) is TileStock forest) regrowth += Forests.Regrowth(forest);
        return regrowth;
    }

    // What a settlement's forests regrow in a year, less what is lost hauling it in from where they stand (see Transport).
    public double HauledRegrowth(RaceManager raceManager, Town town)
    {
        TechnologyManager tech = raceManager.technology;
        float power = Transport.Power(tech?.Knows("the_wheel") == true ? CarryMode.TrailCart
                                      : tech?.Knows("animal_taming") == true ? CarryMode.PackAnimal : CarryMode.Porter);
        double regrowth = 0;
        foreach (WorkedTile tile in workedTiles.Values)
            if (tile.Town == town && raceManager.gameManager.Land.At(tile.X, tile.Y) is TileStock forest)
                regrowth += Forests.Regrowth(forest) / (1f + tile.Distance / power * Transport.LossPerTile);
        return regrowth;
    }

    // What a settlement's land gives its fires in a year besides forest wood: brush, straw and dung (see Forests).
    public double OtherFuel(RaceManager raceManager, Town town)
    {
        double fuel = 0;
        foreach (WorkedTile tile in workedTiles.Values)
        {
            if (tile.Town != town || raceManager.gameManager?.Land?.At(tile.X, tile.Y) is not TileStock land) continue;
            if (Forests.Regrowth(land) <= 0 && !ExpeditionManager.IsWater(raceManager.gameManager.BlockAt(tile.X, tile.Y))) fuel += Forests.BrushPerTile;
            fuel += land.Field.Capacity * Forests.StrawPerSlot + land.Pasture.Herd.Animals * Forests.DungPerAnimal;
        }
        return fuel;
    }

    // Households fetch firewood out of the settlement's forests, the nearest first, down to where each is let be. Returns what they got.
    public float GatherFirewood(RaceManager raceManager, Town town, float wanted)
    {
        LandStocks land = raceManager.gameManager?.Land;
        if (land == null || wanted < 1f) return 0f;
        float got = 0f;
        foreach (WorkedTile tile in workedTiles.Values.Where(t => t.Town == town).OrderBy(t => t.Distance).ThenBy(t => t.X).ThenBy(t => t.Y))
        {
            if (land.At(tile.X, tile.Y) is not TileStock forest || forest.WoodFull <= 0 || forest.Forest is not (Forestry.Kept or Forestry.WorkedHard)) continue;
            got += Land.Take(land, forest, GameResource.MainWood, wanted - got, raceManager.gameManager.Ledger);
            if (wanted - got < 1f) break;
        }
        return got;
    }

    // What one worker brings in a day here, with what the race knows: what the food work and land of a settlement are ranked by.
    private static float Worth(RaceManager raceManager, Job job, float share)
    {
        float bonus = raceManager.technology == null ? 0f : ResourceManager.YieldBonus(job.ResourceType, raceManager.technology);
        return job.Amount * Land.Catch(job) * share * Math.Max(0f, 1f + bonus);
    }

    // How much more a pasture by the fields is wanted than another pasture out on its own (never than a field).
    public const float PastureByFields = 1.25f;

    // Pasture on ground fit for the plough: at most this many slots to each slot of field the settlement keeps.
    public const float ArablePasture = 0.35f;
    // Poorer ground does instead when its grass is at least this share as good.
    public const float PoorerGrass = 0.5f;

    private bool BesideFields(RaceManager raceManager, Town town, int x, int y)
    {
        bool Field(int tx, int ty) => TownOfTile(tx, ty) == town && raceManager.gameManager.Land.At(tx, ty) is TileStock s && s.Field.Standing;
        return Field(x, y) || raceManager.Grid.Neighbours(x, y).Any(n => Field(n.x, n.y));
    }

    // Good ground is for crops (docs/DECISIONS.md 277): a settlement makes pasture of it only among its fields, where their fallow and
    // stubble would feed as many animals again as the pasture does and so spare the ground, and only so much of it. Where poorer ground in reach would do, that is made pasture in its place. Poorer
    // ground is free to herds, so a people whose land bears few crops lives off them.
    private void KeepForThePlough(RaceManager raceManager, Town town, List<LandWant> wants)
    {
        bool Good(int x, int y, bool open)
        {
            Block block = null;
            raceManager.gameManager?.globalMap?.TryGetValue(new GenericCoordinate(x, y), out block);
            return Terrain.Ploughable(raceManager, block) && !(open && Wooded(block));
        }
        var good = wants.Where(w => w.Kind == "pasture" && Good(w.X, w.Y, true)).ToList();
        if (good.Count == 0) return;
        int fields = 0, grass = 0;
        foreach (WorkedTile tile in workedTiles.Values)
        {
            if (tile.Town != town || raceManager.gameManager.Land.At(tile.X, tile.Y) is not TileStock stock) continue;
            fields += stock.Field.Capacity;
            grass += stock.Pasture.Capacity + stock.Pasture.Raising;
        }
        int plot = BuildingCatalogue.Standard.LandOf("pasture").Min(b => b.Slots);
        foreach (LandWant want in good.Where(w => Herds.StubbleFor(raceManager, town, w.X, w.Y) < Herds.PerHerder).ToList())
        {
            good.Remove(want);
            wants.Remove(want);
        }
        if (good.Count == 0) return;
        // To the nearest whole plot, so that a small village can have one.
        float best = good.Max(w => w.Worth);
        LandWant poorer = wants.Where(w => w.Kind == "pasture" && !Good(w.X, w.Y, false) && w.Worth >= PoorerGrass * best)
                               .OrderByDescending(w => w.Worth).ThenBy(w => w.X).ThenBy(w => w.Y).FirstOrDefault();
        bool room = grass + 0.5f * plot <= ArablePasture * fields;
        // Wanted as much as the good ground it spares.
        if (room && poorer != null) poorer.Worth = Math.Max(poorer.Worth, best);
        if (!room || poorer != null) wants.RemoveAll(good.Contains);
    }

    // The land a settlement could start now, best first: the next slot of a site it has tiles for, or a new field cleared out of
    // woodland (ranked lower by the extra labour), with the foods the settlement misses put higher (tastes: its shares, see Diet).
    // Only land that grows outward from what stands (LandPlanner.Joins).
    public List<LandWant> LandCandidates(RaceManager raceManager, Town town, float[] tastes = null)
    {
        var wants = new List<LandWant>();
        var beside = new HashSet<LandWant>();
        float woodland = BuildingCatalogue.Standard.LandOf("field").Max(b => b.Woodland);
        // What the settlement's forests regrow between them, and what it needs of that.
        double regrowth = Regrowth(raceManager, town);
        float? use = raceManager.forests?.YearlyUse(town);
        bool spare = Herds.HasSpare(raceManager);

        foreach (WorkedTile tile in workedTiles.Values)
        {
            if (tile.Town != town) continue;
            foreach (Job job in tile.Work.SelectMany(w => w.Jobs))
            {
                if (!IsFood(job.ResourceType) || job.Site == null || job.Site.Raising > 0 || job.SiteSlot != job.Site.Capacity
                    || !IsOpen(job, raceManager) || Sites.Ripening(job.Site, raceManager)) continue;
                // An orchard bears in six years, so it is no answer to a shortfall (LandPlanner plants from surplus).
                if (job.SiteTag == OrchardTag) continue;
                string kind = Sites.Kinds.First(k => Sites.OfKind(job.Stock, k) == job.Site);
                // Land let go is still ours to bring back, wherever it lies.
                bool again = job.SiteSlot < job.Site.Peak;
                // A fishing camp goes where the water is.
                if (!again && kind != "fishing" && !LandPlanner.Joins(raceManager, town, tile.X, tile.Y, kind)) continue;
                // A pasture is worth what the animals that will come to it are.
                float share = job.SiteTag != "herd" ? Sites.Ripeness(job, raceManager) : Herds.Promise(raceManager, job.Stock, spare);
                if (share <= 0f) continue;
                var want = new LandWant { X = tile.X, Y = tile.Y, Kind = kind, Slot = job.SiteSlot, Worth = Worth(raceManager, job, share), Again = again };
                wants.Add(want);
                if (job.SiteTag == "herd" && BesideFields(raceManager, town, tile.X, tile.Y)) beside.Add(want);
            }

            Block block = null;
            raceManager.gameManager?.globalMap?.TryGetValue(new GenericCoordinate(tile.X, tile.Y), out block);
            if (!Wooded(block) || IsWater(block)) continue;
            TileStock stock = Land.Of(raceManager, tile.X, tile.Y);
            if (stock == null || stock.Field.Capacity > 0 || stock.Field.Raising > 0 || stock.Forest is Forestry.Clearing or Forestry.Cleared) continue;
            if (!LandPlanner.Joins(raceManager, town, tile.X, tile.Y, "field")) continue;
            if (stock.WoodFull > 0 && regrowth - Forests.Regrowth(stock) < use) continue;
            float yield = Gathered(raceManager, tile.Distance) * FoodSlots[0].yield * Terrain.Fertility(raceManager, block) * Tilth.Yield(stock.Soil)
                          * (raceManager.technology == null ? 1f : Math.Max(0f, 1f + ResourceManager.YieldBonus(GameResource.MainFood, raceManager.technology)));
            if (yield > 0) wants.Add(new LandWant { X = tile.X, Y = tile.Y, Kind = "field", Slot = 0, Worth = yield / woodland, Woodland = true });
        }
        KeepForThePlough(raceManager, town, wants);
        if (tastes != null) foreach (LandWant want in wants) want.Worth *= Diet.Worth(tastes[(int)Diet.Of(want)]);
        List<LandWant> Ranked(IEnumerable<LandWant> some, Func<LandWant, float> by) =>
            some.OrderByDescending(by).ThenByDescending(w => w.Again).ThenBy(w => w.X).ThenBy(w => w.Y).ThenBy(w => w.Kind, StringComparer.Ordinal).ToList();
        List<LandWant> ranked = Ranked(wants, w => w.Worth);
        // Animals are driven to where they are wanted, and they are wanted beside the fields, where they graze the stubble and
        // manure the ground, and under the settlement's eye: among the pastures those come sooner, in the pastures' own places.
        var pastures = new Queue<LandWant>(Ranked(wants.Where(w => w.Kind == "pasture"), w => beside.Contains(w) ? w.Worth * PastureByFields : w.Worth));
        for (int i = 0; i < ranked.Count; i++)
            if (ranked[i].Kind == "pasture") ranked[i] = pastures.Dequeue();
        return ranked;
    }

    // Called when the race learns a technology that changes walking: every worked tile's jobs get
    // the new yields, and each settlement opens the land that has come within reach. Only the
    // worked tiles and the rings around the settlements are visited, once per such technology.
    public void TravelChanged(RaceManager raceManager)
    {
        float cost = TileCost(raceManager);
        if (Math.Abs(cost - tileCost) < 1e-4f) return;
        tileCost = cost;
        foreach (WorkedTile tile in workedTiles.Values) Refresh(raceManager, tile);
        for (int i = 0; i < centres.Count; i++) OpenLandAround(raceManager, centres[i].x, centres[i].y, centreTowns[i]);
    }

    // Works every tile within reach of (centreX, centreY): new explored tiles get jobs, and tiles
    // already worked from further away are now walked from here, so they yield more and belong to
    // this settlement.
    private void OpenLandAround(RaceManager raceManager, int centreX, int centreY, Town town)
    {
        int reach = Reach(raceManager);
        // People who walk the land every day know it.
        if (reach > 0) raceManager.explorationManager?.ExploreAround(centreX, centreY, reach);

        foreach (var (tileX, tileY) in raceManager.Grid.Within(centreX, centreY, reach))
        {
            if (tileX == centreX && tileY == centreY) continue; // the settlement itself
            int distance = raceManager.Grid.Steps(centreX, centreY, tileX, tileY);

            if (workedTiles.TryGetValue((tileX, tileY), out WorkedTile worked))
            {
                if (distance < worked.Distance)
                {
                    worked.Distance = distance;
                    worked.Effort = 0f;
                    worked.Town = town;
                    Refresh(raceManager, worked);
                }
                continue;
            }

            // Only land the race has explored is worked (see ExplorationManager), and never land
            // another race already works.
            if (raceManager.explorationManager?.IsExplored(tileX, tileY) == false) continue;
            if (ClaimedByOther(raceManager, tileX, tileY)) continue;
            WorkedTile tile = new WorkedTile { X = tileX, Y = tileY, Distance = distance, Town = town };
            DescribeWork(raceManager, tile);
            workedTiles.Add((tileX, tileY), tile);
            Refresh(raceManager, tile);
        }
    }

    // An abandoned settlement's land and work are given up. What lies within reach of another settlement is taken up
    // again from there; the rest goes back to the wild (Sites).
    public void Forsake(RaceManager raceManager, Town town)
    {
        foreach (Job job in Jobs.Where(j => j.Town == town).ToList()) RemoveJob(raceManager, job);
        foreach (var key in workedTiles.Where(t => t.Value.Town == town).Select(t => t.Key).ToList())
        {
            foreach (Job job in workedTiles[key].Work.SelectMany(w => w.Jobs)) RemoveJob(raceManager, job);
            workedTiles.Remove(key);
        }
        for (int i = centres.Count - 1; i >= 0; i--)
        {
            if (centreTowns[i] != town) continue;
            centres.RemoveAt(i);
            centreTowns.RemoveAt(i);
        }
        for (int i = 0; i < centres.Count; i++) OpenLandAround(raceManager, centres[i].x, centres[i].y, centreTowns[i]);
    }

    // What can be gathered on a tile (its jobs are made by Refresh).
    private static void DescribeWork(RaceManager raceManager, WorkedTile tile)
    {
        Block block = null;
        raceManager.gameManager?.globalMap?.TryGetValue(new GenericCoordinate(tile.X, tile.Y), out block);

        // What grows or lies on the tile: from the map, so a settlement outside the
        // race's home territory works what is there too (without a map, the territory's lists).
        var territory = raceManager.allocatedTerritory.TerritoryResources;
        bool On(List<CoordinateWithAmount> list) => list.Any(r => r.x == tile.X && r.y == tile.Y);
        void Add(bool present, GameResource resource, string tag, IReadOnlyList<(float yield, string tech)> slots = null, float fertility = 1f, int free = 0)
        {
            if (present) tile.Work.Add(new TileWork { Resource = resource, Tag = tag, Slots = slots, Fertility = fertility, Free = free });
        }

        bool water = IsWater(block);

        // Food grows on all land, best on flat land (see Terrain), and a tile can be worked
        // harder: each extra worker on it brings in less (see FoodSlots), and the later slots
        // need farming technology. Water is fished instead. (Without a map, every tile is land.)
        // Woodland has no fields until it is cleared (see Forests), only a little foraging.
        Add(!water && !Wooded(block), GameResource.MainFood, "food", FoodSlots, Terrain.Fertility(raceManager, block));
        Add(!water && Wooded(block), GameResource.MainFood, ForageTag, ForageSlots, Terrain.Fertility(raceManager, block));
        Add(water, GameResource.Fish, "fish", WaterFishSlots, free: 1);
        Add(!water && block != null && (block.isRiver || block.isCoast), GameResource.Fish, "fish", ShoreFishSlots);
        if (IsPasture(block)) Add(true, GameResource.Herd, "herd", HerdSlots, Terrain.Grazing(raceManager, block));

        // Game animals live on the bonus food tiles and, where the animals are known, thinly on all the land they range over.
        Add(block != null ? Land.Huntable(block) : On(territory.bonusFood), GameResource.BonusFood, "game");
        Add(block != null ? block.hasWood : On(territory.mainWood), GameResource.MainWood, "main wood", WoodSlots, free: 1);
        Add(block != null ? block.hasBonusWood : On(territory.bonusWood), GameResource.BonusWood, "bonus wood", WoodSlots, free: 1);
        Add(block != null ? block.hasMainOre : On(territory.mainOre), GameResource.MainOre, "main ore", OreSlots, free: 1);
        Add(block != null ? block.hasBonusOre : On(territory.bonusOre), GameResource.BonusOre, "bonus ore", OreSlots, free: 1);
        Add(block != null ? block.hasLuxuryResource : On(territory.luxuryResource), GameResource.LuxuryResource, "luxury resource", StoneSlots, free: 1);
        Add(block?.hasPrecious == true, GameResource.Precious, "gold and silver", PreciousSlots, free: 2);
        Add(TakesOrchard(block), GameResource.MainFood, OrchardTag, OrchardSlots, Terrain.Fertility(raceManager, block));
    }

    // Open ground that trees can be planted on.
    private static bool TakesOrchard(Block block) => IsPasture(block) && !Wooded(block);

    // The wild animals living on the land the race's settlements work (see TechnologyManager.LookForAnimals).
    public int AnimalsOnWorkedLand(RaceManager raceManager)
    {
        int animals = 0;
        var map = raceManager.gameManager?.globalMap;
        if (map == null) return 0;
        foreach (var (x, y) in workedTiles.Keys)
            if (map.TryGetValue(new GenericCoordinate(x, y), out Block block)) animals |= block.animals;
        return animals;
    }

    // A history saved before decision 269 has its land's yields as they were then: they are worked out afresh.
    public void NewYields(RaceManager raceManager)
    {
        foreach (WorkedTile tile in workedTiles.Values)
        {
            Block block = null;
            raceManager.gameManager?.globalMap?.TryGetValue(new GenericCoordinate(tile.X, tile.Y), out block);
            foreach (TileWork herd in tile.Work.Where(w => w.Resource == GameResource.Herd))
            {
                herd.Slots = HerdSlots;
                herd.Fertility = Terrain.Grazing(raceManager, block);
            }
            Refresh(raceManager, tile);
        }
    }

    // A history saved before decision 288 digs gold as fast as stone: its diggings are brought to today's yields. The deposits keep
    // what they held.
    public void NewDiggings(RaceManager raceManager)
    {
        foreach (WorkedTile tile in workedTiles.Values)
        {
            var old = tile.Work.Where(w => w.Resource == GameResource.Precious && w.Slots != null && w.Slots[0].yield != PreciousSlots[0].yield).ToList();
            if (old.Count == 0) continue;
            foreach (TileWork gold in old) gold.Slots = PreciousSlots;
            Refresh(raceManager, tile);
        }
    }

    // Sets the yield of every job on the tile from its distance and today's walking cost, and adds
    // the slots that now bring in something. Jobs are never removed, so workers keep their places.
    private void Refresh(RaceManager raceManager, WorkedTile tile)
    {
        // However rough the way, a tile in reach leaves a little of the day to work.
        float walk = tile.Effort > 0f ? Math.Min(tile.Effort, Math.Max(tile.Distance, Reach(raceManager))) : tile.Distance;
        float gathered = raceManager.raceProperties.Stamina - walk * TileCost(raceManager);
        foreach (TileWork work in tile.Work)
        {
            int slots = work.Slots?.Count ?? 1;
            for (int slot = 0; slot < slots; slot++)
            {
                // One job per slot, each bringing in its share of what the tile gives. A slot that
                // would bring in nothing isn't offered (the first food slot always brings in at least 1).
                float exact = gathered * (work.Slots?[slot].yield ?? 1f) * work.Fertility;
                int amount = (int)Math.Round(exact);
                if (slot == 0 && (work.Slots == null || work.Resource == GameResource.MainFood || work.Free > 0)) amount = Math.Max(1, amount);
                // Fields, orchards and herds keep the fraction; wild food stays in whole loads.
                float field = work.Resource == GameResource.MainFood && work.Tag != ForageTag || work.Resource == GameResource.Herd ? exact : 0f;
                string tag = slot == 0 ? work.Tag : $"{work.Tag} (worker {slot + 1})";
                if (slot < work.Jobs.Count)
                {
                    Job job = work.Jobs[slot];
                    job.Town = tile.Town;
                    job.ResourcesGathered = Math.Max(1, amount);
                    job.FieldYield = field;
                    job.JobName = GatheringName(job.ResourcesGathered, tag, tile.X, tile.Y);
                    continue;
                }
                if (amount == 0) break;
                Job created = new Job(GatheringName(amount, tag, tile.X, tile.Y), work.Resource, amount, 0, null);
                created.FieldYield = field;
                created.RequiresTech = work.Slots?[slot].tech;
                created.Clearing = work.Tag == ClearingTag;
                created.Town = tile.Town;
                created.TileX = tile.X;
                created.TileY = tile.Y;
                created.Stock = Land.Of(raceManager, tile.X, tile.Y);
                if (slot >= work.Free && created.Stock != null && Sites.Of(created.Stock, work.Tag) is Site built)
                {
                    created.Site = built;
                    created.SiteTag = work.Tag;
                }
                AddJob(created);
                work.Jobs.Add(created);
            }
        }
        NumberSlots(tile);
    }

    // Each job on built land takes one slot of it. A camp serves both foraging and hunting, so the slots are counted per site, not per kind of work.
    private static void NumberSlots(WorkedTile tile)
    {
        var taken = new Dictionary<Site, int>();
        foreach (Job job in tile.Work.SelectMany(w => w.Jobs))
        {
            if (job.Site == null) continue;
            job.SiteSlot = taken.GetValueOrDefault(job.Site);
            taken[job.Site] = job.SiteSlot + 1;
        }
    }

    private static string GatheringName(int amount, string tag, int x, int y) => $"Gathering {amount} {tag} at ({x}, {y})";

    public void AddJob(Job job)
    {
        availableJobs.Add(job);
        Jobs.Add(job);
    }


    public void AssignJob(RaceManager raceManager, Character character, Job jobToAssign)
    {
        if (jobToAssign == null || character == null)
        {
            Debug.LogError("AssignJob: jobToAssign or character is null");
            return;
        }

        // Link the job to the character
        character.Data.job = jobToAssign;
        jobToAssign.AssignedCharacter = character;

        // Move the job from available to active
        availableJobs.Remove(jobToAssign);
        activeJobs.Add(jobToAssign);

        // Update character status
        raceManager.aliveCharacters.UnEmployed.Remove(character);
        raceManager.aliveCharacters.Employed.Add(character);
    }

    // The day's dead free their jobs here; they leave activeJobs in one pass at the end of the day's
    // death rolls (see CharacterFunctions.HandleCharacterDeath), not one search per death. The
    // character lists (Employed and the rest) are cleared there too.
    public void FreeJobOfDead(Character character, Job job, HashSet<Job> freed)
    {
        character.Data.job = null;
        job.AssignedCharacter = null;
        freed.Add(job);
        availableJobs.Add(job);
    }

    public void RemoveFreedJobs(HashSet<Job> freed)
    {
        if (freed.Count > 8) activeJobs.RemoveAll(freed.Contains);
        else foreach (Job job in freed) activeJobs.Remove(job);
    }

    public void UnassignJob(RaceManager raceManager, Character character, Job jobToUnassign)
    {
        if (jobToUnassign == null || character == null || character.Data.job != jobToUnassign)
        {
            Debug.LogError("UnassignJob: jobToUnassign, character, or character's job is null or does not match jobToUnassign");
            return;
        }

        // Clear the job assignment from the character
        character.Data.job = null;
        jobToUnassign.AssignedCharacter = null;

        // Move the job from active back to available
        activeJobs.Remove(jobToUnassign);
        availableJobs.Add(jobToUnassign);

        // Update character status
        raceManager.aliveCharacters.Employed.Remove(character);
        raceManager.aliveCharacters.UnEmployed.Add(character);
    }

    public void RemoveJob(RaceManager raceManager, Job job)
    {
        activeJobs.Remove(job);
        availableJobs.Remove(job);
        Jobs.Remove(job);

        if (job.AssignedCharacter != null)
        {
            Character character = job.AssignedCharacter;

            character.Data.job = null; // Clear the job reference

            // Remove the character from the employed list and add to the unemployed list
            raceManager.aliveCharacters.Employed.Remove(character);
            if (!raceManager.aliveCharacters.UnEmployed.Contains(character))
            {
                raceManager.aliveCharacters.UnEmployed.Add(character);
            }
        }

        Debug.Log($"{job.JobName} removed successfully from all lists.");
        
    }

    // ---- Each settlement's own work (see docs/SETTLEMENT_STORES.md) ----
    // People take only the jobs of the settlement they live in: its land, its building sites, its
    // workshops. A job with no settlement (Town null) is open to anyone.

    public static bool Fits(Job job, Town town) => job.Town == null || job.Town == town;

    // The settlement whose store a job fills (the capital for work any settlement may take).
    public static Town TownOf(Job job, RaceManager race) => job.Town ?? race.Capital;

    // People who moved settlement leave the work of the old one (scouts away keep theirs).
    public void LeaveOtherSettlementsWork(RaceManager raceManager)
    {
        foreach (Job job in activeJobs.ToList())
        {
            Character worker = job.AssignedCharacter;
            if (worker == null || job.Town == null || job.ResourceType == GameResource.Explorer) continue;
            if (Settlements.HomeOf(worker, raceManager) != job.Town) UnassignJob(raceManager, worker, job);
        }
    }

    public void CalculateJobPriority(RaceManager raceManager)
    {
        Town capital = raceManager.Capital;
        // All jobs, not only vacant ones, so priorities of jobs people hold stay current (bug #4).
        // Each settlement's store sets what its own people are keenest to gather.
        foreach (var job in Jobs)
        {
            ref ResourceStruct store = ref (job.Town ?? capital).Store;
            switch (job.ResourceType)
            {
                case GameResource.MainFood:
                case GameResource.Fish:
                case GameResource.Herd:
                    float there = job.SiteTag == "herd" && job.Site != null ? Herds.Share(job.Site, job.SiteSlot) : Tilth.Yield(job);
                    job.Priority = (int)(job.ResourcesGathered * there * store.FoodPriority);
                    break;
                case GameResource.MainWood when job.Clearing:
                    job.Priority = ClearingPriority;
                    break;
                case GameResource.MainWood:
                    job.Priority = (int)(job.ResourcesGathered * store.WoodPriority);
                    break;
                case GameResource.MainOre:
                    job.Priority = (int)(job.ResourcesGathered * store.OrePriority);
                    break;
                case GameResource.BonusFood:
                    job.Priority = (int)(job.ResourcesGathered * Land.Catch(job) * store.BonusFoodPriority);
                    break;
                case GameResource.BonusWood:
                    job.Priority = (int)(job.ResourcesGathered * store.BonusWoodPriority);
                    break;
                case GameResource.BonusOre:
                    job.Priority = (int)(job.ResourcesGathered * store.BonusOrePriority);
                    break;
                case GameResource.LuxuryResource:
                    job.Priority = (int)(job.ResourcesGathered * store.LuxuryResourcePriority);
                    break;
                case GameResource.Precious:
                    job.Priority = (int)(job.ResourcesGathered * PreciousWorth * store.PreciousPriority);
                    break;
            }
        }

        // Sort the list of jobs by priority, highest first
        availableJobs.Sort((job1, job2) => job2.Priority.CompareTo(job1.Priority));
    }

    // The race's working people by settlement (scouts away excluded).
    private static Dictionary<Town, List<Character>> ByTown(RaceManager raceManager, IEnumerable<Character> people)
    {
        var byTown = new Dictionary<Town, List<Character>>();
        var away = raceManager.aliveCharacters.OnExpedition;
        foreach (Character c in people)
        {
            if (away.Contains(c)) continue;
            Town town = Settlements.HomeOf(c, raceManager);
            if (!byTown.TryGetValue(town, out var list)) byTown[town] = list = new List<Character>();
            list.Add(c);
        }
        return byTown;
    }

    // The settlement of each worker on a job, for the jobs that match.
    private IEnumerable<Job> HeldIn(RaceManager raceManager, Town town, Func<Job, bool> match) =>
        activeJobs.Where(j => j.AssignedCharacter != null && match(j) && Settlements.HomeOf(j.AssignedCharacter, raceManager) == town);

    public void ReassignJobsBasedOnPriority(RaceManager raceManager)
    {
        // Bug #4 fix: move the worker on the *lowest*-priority job (was .Last(), the highest).
        // Food workers (farmers, fishers, herders, hunters) are left alone; BalanceFoodWorkers decides
        // how many the village needs.
        // Up to one worker in 50 changes job a month, so new trades fill even when nobody is idle.
        // Each settlement on its own: its workers move to its own open work.
        var open = availableJobs.Where(j => Workable(j, raceManager)).OrderByDescending(j => j.Priority).ToList();
        foreach (Town town in raceManager.buildingManager.AllTowns)
        {
            var held = HeldIn(raceManager, town, j => true).ToList();
            var movable = held.Where(j => !IsFood(j.ResourceType)
                                          && j.ResourceType != GameResource.Explorer)
                              .OrderBy(j => j.Priority).ToList();
            var openHere = open.Where(j => j.AssignedCharacter == null && Fits(j, town)).ToList();
            int moves = Math.Min(Math.Max(1, held.Count / 50), Math.Min(movable.Count, openHere.Count));
            for (int i = 0; i < moves; i++)
            {
                Job leastImportant = movable[i];
                Job bestOpen = openHere[i];
                if (bestOpen.Priority <= leastImportant.Priority) break;

                Character characterToReassign = leastImportant.AssignedCharacter;
                UnassignJob(raceManager, characterToReassign, leastImportant);
                AssignJob(raceManager, characterToReassign, bestOpen);
            }
        }
    }

    // Food first: like a real village, make sure enough people farm to feed everyone plus a
    // surplus to store for winter (more while the store is below a year's need). Workers are
    // taken from the unemployed first, then from other gathering, then from building.
    // Explorers are away and are never pulled back. Each settlement feeds itself.
    public const float FoodSurplusTarget = 1.25f;       // winter (x0.2 for three months) needs a reserve
    public const float FoodSurplusTargetWhenLow = 1.6f;
    // Unbuilt land is wanted when it yields this many times what the best standing free land does.
    public const float BuildMargin = 1.25f;

    public void BalanceFoodWorkers(RaceManager raceManager)
    {
        var idle = ByTown(raceManager, raceManager.aliveCharacters.UnEmployed);
        foreach (Town town in raceManager.buildingManager.AllTowns) BalanceFoodWorkers(raceManager, town, idle.GetValueOrDefault(town));
    }

    private void BalanceFoodWorkers(RaceManager raceManager, Town town, List<Character> idle)

    {
        // Hunters whose ground has given out, and miners whose seam has, come home and look for other work, the fields first.
        foreach (Job spent in HeldIn(raceManager, town, j => HuntedThin(j) || WorkedOut(j)).ToList())
        {
            Character hunter = spent.AssignedCharacter;
            UnassignJob(raceManager, hunter, spent);
            (idle ??= new List<Character>()).Add(hunter);
        }

        // Herders whose animals are gone look for other work too.
        foreach (Job bare in HeldIn(raceManager, town, j => j.SiteTag == "herd" && j.Site != null && Herds.Share(j.Site, j.SiteSlot) <= 0f).ToList())
        {
            Character herder = bare.AssignedCharacter;
            UnassignJob(raceManager, herder, bare);
            (idle ??= new List<Character>()).Add(herder);
        }

        // Once the store is comfortable again, those out foraging and hunting without a camp come home.
        if (town.Store.Food >= 0.5f * town.FoodState.StorageCapacity)
            foreach (Job wild in HeldIn(raceManager, town, j => IsWild(j) && j.SiteSlot >= j.Site.Capacity).ToList())
            {
                Character gatherer = wild.AssignedCharacter;
                UnassignJob(raceManager, gatherer, wild);
                (idle ??= new List<Character>()).Add(gatherer);
            }

        TownFood food = town.FoodState;
        float dailyNeed = food.Rations(Settlements.People(town, raceManager)) * raceManager.raceProperties.FoodConsumption;
        // Low: under half of what the settlement can store (food beyond storage only rots).
        bool storeLow = town.Store.Food < 0.5f * food.StorageCapacity;
        // A full store doesn't lower the target: farmers sow a margin against a bad year, and it is from that margin that new
        // land is started and families grow (docs/DECISIONS.md 184).
        float target = dailyNeed * (storeLow ? FoodSurplusTargetWhenLow : FoodSurplusTarget);
        town.WantsLand = null;

        // Hunters feed the village too, and technologies raise what each worker brings in.
        float farmed = HeldIn(raceManager, town, j => IsFood(j.ResourceType)).Sum(j => ResourceManager.JobYield(j, raceManager.technology));
        float[] shares = Diet.Shares(HeldIn(raceManager, town, j => IsFood(j.ResourceType)), j => ResourceManager.JobYield(j, raceManager.technology));
        if (shares != null) food.Variety = Diet.Variety(shares);
        // People with enough in store miss the foods they seldom get; short of it, only the amount counts.
        float[] tastes = storeLow ? null : shares;
        if (farmed > target * FoodReleaseMargin) ReleaseSurplusFarmers(raceManager, town, farmed - target * FoodReleaseMargin, tastes);
        List<LandWant> missed = tastes == null || Hungry(town) ? null : Vary(raceManager, town, tastes);
        if (missed != null)
        {
            town.WantsLand = missed;
            town.LandShortfall = missed[0].Worth;
        }
        if (farmed >= target) return;

        // Fields, fishing, herds and hunting, best first. A hungry settlement turns to everything but its crops first.
        bool hungry = Hungry(town);
        float Worth(Job j) => JobManager.Worth(raceManager, j, Sites.Ripeness(j, raceManager)) * (tastes == null ? 1f : Diet.Worth(tastes[(int)Diet.Of(j)]));
        var fields = new Queue<Job>(availableJobs.Where(j => IsFood(j.ResourceType)
                                                             && Fits(j, town) && Workable(j, raceManager))
                                                 .OrderByDescending(j => hungry && j.SiteTag != "food")
                                                 .ThenByDescending(Worth));
        // Land not yet built, which the settlement wants when it beats the best standing free slot by BuildMargin, or when no
        // standing slot is free (see LandPlanner). A hungry settlement wants none: it can't wait a year for a harvest.
        List<LandWant> unbuilt = hungry ? new List<LandWant>() : LandCandidates(raceManager, town, tastes);
        float best = fields.Count == 0 ? 0f : Worth(fields.Peek());
        Want(unbuilt.Where(w => w.Worth >= BuildMargin * best).ToList());
        void Want(List<LandWant> wanted)
        {
            if (wanted.Count == 0) return;
            // Land for a food that is missed is started before the rest.
            town.WantsLand = missed == null ? wanted : missed.Take(1).Concat(wanted).ToList();
            town.LandShortfall = target - farmed + (missed == null ? 0f : missed[0].Worth);
        }
        while (farmed < target)
        {
            if (fields.Count == 0) { Want(unbuilt); break; }
            Job field = fields.Dequeue();

            // Hunger takes specialists first (docs/DECISIONS.md 196): while the food brought in is under the day's need,
            // crafts and services go back to it before anyone else is moved, then the builders.
            bool deficit = farmed < dailyNeed;
            // Builders leave their sites when food is running short: otherwise no house or settlement would ever be finished
            // while the fields want more hands. Those raising land stay (it is what will feed the settlement), and so does
            // a small crew, so a young settlement still gets its huts.
            Character TakeBuilder() => activeJobs.Count(j => j.ResourceType == GameResource.Builder) <= BuilderWorkforce.KeptBuilders ? null
                : TakeWorkerFrom(raceManager, j => j.ResourceType == GameResource.Builder
                                                   && !(j.Building?.IsLand == true && Sites.Feeds(j.Building.SiteKind)), town);
            Character worker = TakeIdle(idle)
                ?? (deficit ? TakeWorkerFrom(raceManager, j => j.ResourceType is GameResource.Craft or GameResource.Service, town) ?? TakeBuilder() : null)
                ?? TakeWorkerFrom(raceManager, j => !IsFood(j.ResourceType) && j.ResourceType != GameResource.Builder && j.ResourceType != GameResource.Explorer, town)
                ?? (storeLow ? TakeBuilder() : null);
            if (worker == null) return; // nobody left to farm

            AssignJob(raceManager, worker, field);
            farmed += ResourceManager.JobYield(field, raceManager.technology);
        }
    }

    // In a settlement with a good store, one worker a month turns from the food there is most of to the kind it misses most, if
    // that is worth it to people who miss it (Diet.Worth). Returns the land for a kind that has no free place, or null.
    private List<LandWant> Vary(RaceManager raceManager, Town town, float[] shares)
    {
        float Gives(Job j) => ResourceManager.JobYield(j, raceManager.technology);
        int most = Array.IndexOf(shares, shares.Max());
        bool swapped = false;
        List<LandWant> candidates = null;
        foreach (int missed in Enumerable.Range(0, Diet.Groups).Where(g => shares[g] < Diet.Enough).OrderBy(g => shares[g]).ThenBy(g => g))
        {
            Job open = availableJobs.Where(j => IsFood(j.ResourceType) && (int)Diet.Of(j) == missed && Fits(j, town) && Workable(j, raceManager)
                                                && !(IsWild(j) && j.SiteSlot >= j.Site.Capacity))
                                    .OrderByDescending(Gives).FirstOrDefault();
            if (open != null)
            {
                Job left = swapped ? null : HeldIn(raceManager, town, j => IsFood(j.ResourceType) && (int)Diet.Of(j) == most).OrderBy(Gives).FirstOrDefault();
                if (left == null || Gives(open) * Diet.Worth(shares[missed]) <= Gives(left) * Diet.Worth(shares[most])) continue;
                Character worker = left.AssignedCharacter;
                UnassignJob(raceManager, worker, left);
                AssignJob(raceManager, worker, open);
                swapped = true;
                continue;
            }
            candidates ??= LandCandidates(raceManager, town, shares);
            var land = candidates.Where(w => (int)Diet.Of(w) == missed).ToList();
            if (missed == (int)FoodGroup.Fruit && land.Count == 0) land = OrchardsToPlant(raceManager, town);
            if (land.Count > 0) return land;
        }
        return null;
    }

    // Where a settlement that misses fruit could plant, best first; none while trees it has are still growing.
    private List<LandWant> OrchardsToPlant(RaceManager raceManager, Town town)
    {
        var trees = workedTiles.Values.Where(t => t.Town == town).SelectMany(t => t.Work).SelectMany(w => w.Jobs).Where(j => j.SiteTag == OrchardTag).ToList();
        if (trees.Any(j => j.Site.Raising > 0 || Sites.Ripening(j.Site, raceManager))) return new List<LandWant>();
        return trees.Where(j => j.SiteSlot == j.Site.Capacity && IsOpen(j, raceManager) && LandPlanner.Joins(raceManager, town, j.TileX, j.TileY, OrchardTag))
                    .Select(j => new LandWant { X = j.TileX, Y = j.TileY, Kind = OrchardTag, Slot = j.SiteSlot, Worth = Worth(raceManager, j, 1f), Again = j.SiteSlot < j.Site.Peak })
                    .Where(w => w.Worth > 0f)
                    .OrderByDescending(w => w.Worth).ThenBy(w => w.X).ThenBy(w => w.Y).ToList();
    }

    // The first of a settlement's idle people still without work.
    private static Character TakeIdle(List<Character> idle)
    {
        if (idle == null) return null;
        while (idle.Count > 0)
        {
            Character c = idle[0];
            idle.RemoveAt(0);
            if (c.Data.job == null) return c;
        }
        return null;
    }

    // Some always dig: while a settlement has ore to work, a few of its people mine even when
    // nothing needs ore yet, so the race learns to work metal (see TechnologyManager, "Practice").
    // They come from the idle or from other work that isn't food, never from the fields.
    public const float MinerShare = 0.02f;

    public void KeepMiners(RaceManager raceManager)
    {
        bool IsMining(Job j) => j.ResourceType is GameResource.MainOre or GameResource.BonusOre;
        var workers = ByTown(raceManager, raceManager.aliveCharacters.Workers);
        var idle = ByTown(raceManager, raceManager.aliveCharacters.UnEmployed);
        foreach (Town town in raceManager.buildingManager.AllTowns)
        {
            var mines = new Queue<Job>(availableJobs.Where(j => IsMining(j) && Fits(j, town) && Workable(j, raceManager)).OrderByDescending(j => j.ResourcesGathered));
            if (mines.Count == 0) continue;
            int want = Math.Max(1, (int)(workers.GetValueOrDefault(town)?.Count * MinerShare ?? 0));
            int have = HeldIn(raceManager, town, IsMining).Count();
            List<Character> idleHere = idle.GetValueOrDefault(town);
            while (have < want && mines.Count > 0)
            {
                Character worker = TakeIdle(idleHere)
                    ?? TakeWorkerFrom(raceManager, j => !IsFood(j.ResourceType) && !IsMining(j) && j.ResourceType != GameResource.Builder && j.ResourceType != GameResource.Explorer, town);
                if (worker == null) break;
                AssignJob(raceManager, worker, mines.Dequeue());
                have++;
            }
        }
    }

    // With food well past the target, the least productive food workers move to open work that
    // isn't food (healers, crafts, builders...), best first, but only as many as there is work for:
    // otherwise people would never leave the fields once there.
    public const float FoodReleaseMargin = 1.15f;

    private void ReleaseSurplusFarmers(RaceManager raceManager, Town town, float surplus, float[] tastes = null)
    {
        var openWork = new Queue<Job>(availableJobs.Where(j => !IsFood(j.ResourceType) && j.ResourceType != GameResource.Explorer && Fits(j, town) && Workable(j, raceManager))
                                                   .OrderByDescending(j => j.Priority));
        foreach (Job food in HeldIn(raceManager, town, j => IsFood(j.ResourceType))
                                 .OrderBy(j => tastes != null && tastes[(int)Diet.Of(j)] < Diet.Enough).ThenBy(j => j.Amount).ToList())
        {
            if (openWork.Count == 0) return;
            float yield = ResourceManager.JobYield(food, raceManager.technology);
            if (yield > surplus) return;
            surplus -= yield;
            Character worker = food.AssignedCharacter;
            UnassignJob(raceManager, worker, food);
            AssignJob(raceManager, worker, openWork.Dequeue());
        }
    }

    // Frees the worker on the least productive matching job, or returns null. With a settlement,
    // only its own people are taken.
    public Character TakeWorkerFrom(RaceManager raceManager, Func<Job, bool> match, Town town = null)
    {
        // The least important work goes first (a woodcutter before a healer), then the least productive.
        var held = town == null ? activeJobs.Where(j => match(j) && j.AssignedCharacter != null) : HeldIn(raceManager, town, match);
        Job job = held.OrderBy(j => j.Priority).ThenBy(j => j.ResourcesGathered).FirstOrDefault();
        if (job == null) return null;
        Character worker = job.AssignedCharacter;
        UnassignJob(raceManager, worker, job);
        return worker;
    }

    // Everyone idle takes the most important open job of their own settlement.
    public void AssignJobsToUnemployed(RaceManager raceManager)
    {
        // Open jobs in priority order, split by settlement (jobs any settlement may take in a shared list).
        var bySettlement = new Dictionary<Town, Queue<Job>>();
        var anyone = new Queue<Job>();
        foreach (Job job in availableJobs)
        {
            if (!Workable(job, raceManager)) continue;
            if (job.Town == null) { anyone.Enqueue(job); continue; }
            if (!bySettlement.TryGetValue(job.Town, out var queue)) bySettlement[job.Town] = queue = new Queue<Job>();
            queue.Enqueue(job);
        }
        foreach (Character unemployed in raceManager.aliveCharacters.UnEmployed.ToList())
        {
            if (raceManager.aliveCharacters.OnExpedition.Contains(unemployed)) continue;
            Queue<Job> own = bySettlement.GetValueOrDefault(Settlements.HomeOf(unemployed, raceManager));
            // Whichever comes first in the priority order.
            Job jobToAssign = own != null && own.Count > 0 && (anyone.Count == 0 || own.Peek().Priority >= anyone.Peek().Priority)
                ? own.Dequeue()
                : anyone.Count > 0 ? anyone.Dequeue() : null;
            if (jobToAssign != null) AssignJob(raceManager, unemployed, jobToAssign);
        }
    }

    // Births by the share of each settlement's workers with no job (see BirthModifierForIdle).
    public void SetWorkBirthModifiers(RaceManager raceManager)
    {
        var workers = ByTown(raceManager, raceManager.aliveCharacters.Workers);
        var idle = ByTown(raceManager, raceManager.aliveCharacters.UnEmployed);
        foreach (Town town in raceManager.buildingManager.AllTowns)
        {
            int all = workers.GetValueOrDefault(town)?.Count ?? 0;
            float share = all == 0 ? 0f : (idle.GetValueOrDefault(town)?.Count ?? 0) / (float)all;
            town.FoodState.WorkBirthModifier = BirthModifierForIdle(share);
        }
    }
}
