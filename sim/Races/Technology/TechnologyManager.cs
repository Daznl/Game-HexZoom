using System;
using System.Collections.Generic;
using System.Linq;
using RaceProgression.Compat;
using static MapData;

// A race's technologies. Nothing is bought: each day the race's activities (who farmed, hunted,
// mined, built, explored; how many live together; deaths and hunger; other races met) add progress
// to every technology it could learn next, weighted by that technology's "learnedBy" table.
// Races in contact also slowly pick up technologies the other knows.
//
// Practice: a technology advances only from work one era below it. Every piece of work is done at
// some eras (see LineEras): a farmer works with every food technology the race knows, a builder
// with the technologies of the house they build, a smith with their trade's. A technology of era E
// takes only the work done at era E-1 (Primal technologies take any work), so berry pickers never
// push a Classical technology, and a race with no ore builds no stone houses and gets no further
// in building. Learning from other races also needs some work at era E-1.
public class TechnologyManager
{
    public enum TechState { Locked, Available, Known, Closed }

    public class Discovery
    {
        public string TechId;
        public int Year;
        public string LearnedFrom; // null when discovered by the race itself
    }

    // Activity points per person per day for the population-driven activities.
    public const float CommunityPerPerson = 0.25f;
    public const float FaithPerPerson = 0.03f;
    public const float FaithPerDeath = 15f;
    public const float FaithPerUnfedPerson = 0.5f;
    public const float ContactPerRacePerDay = 4f;
    // Share of a technology's cost learned per day from one race in contact that knows it
    // (40 years on its own, with no Diffusion bonuses). More teachers help with diminishing returns.
    public const float DiffusionPerDay = 1f / (360f * 40f);
    // Share of today's Community activity that goes to every available technology of era
    // MaxInsightEra or earlier (everyday life teaches only simple things).
    public const float InsightShare = 0.1f;
    public const int MaxInsightEra = 1;
    // Eras the population-driven activities (living together, faith) count as: Primal and Tribal.
    // Beyond that, officials, scribes, priests and monks carry the society and faith lines.
    public const int HeadcountEras = 0b11;
    // Exploring done by people who travel for their work (no one goes on expeditions any more).
    public const float ExplorePerFisher = 0.25f;
    // A craftsperson's or servant's day teaches this many times what a labourer's does: a scribe
    // learns more about writing than a farmer about farming.
    public const float SpecialistFactor = 10f;

    // Monthly chance of meeting a race that isn't met yet: on the same territory, on a territory
    // joined by land, or (with Sailing) anywhere else. Scaled by the Diffusion modifier.
    public const float MeetChanceSameTerritory = 1f / 60f;
    public const float MeetChanceNeighbour = 1f / 240f;
    public const float MeetChanceOverseas = 1f / 600f;

    public TechnologyTree Tree { get; }
    public RaceManager Race { get; }

    private readonly HashSet<string> known = new HashSet<string>();
    private readonly HashSet<string> closedGroups = new HashSet<string>();
    private readonly Dictionary<string, float> progress = new Dictionary<string, float>();
    // The part of each technology's progress that came from races in contact.
    private readonly Dictionary<string, float> learnedFromOthers = new Dictionary<string, float>();
    private readonly Dictionary<string, float> modifiers = new Dictionary<string, float>();
    private readonly List<Discovery> discoveries = new List<Discovery>();

    // Lifetime activity totals, and today's (being counted) activity.
    public Dictionary<TechActivity, float> ActivityTotals { get; } = Enum.GetValues(typeof(TechActivity)).Cast<TechActivity>().ToDictionary(a => a, a => 0f);
    private readonly Dictionary<TechActivity, float> today = Enum.GetValues(typeof(TechActivity)).Cast<TechActivity>().ToDictionary(a => a, a => 0f);
    // Today's activity by the era it was done at: todayAt[activity][era].
    private readonly Dictionary<TechActivity, float[]> todayAt = new Dictionary<TechActivity, float[]>();
    // Per activity, a bit per era of the known technologies it teaches (see LineEras).
    private readonly Dictionary<TechActivity, int> lineEras = new Dictionary<TechActivity, int>();

    // Races this race has met (seen their land while exploring).
    public HashSet<RaceManager> Contacts { get; } = new HashSet<RaceManager>();

    public IReadOnlyCollection<string> Known => known;
    public IReadOnlyList<Discovery> Discoveries => discoveries;

    public event Action<TechnologyManager, Discovery> TechnologyDiscovered;

    public TechnologyManager(RaceManager race, TechnologyTree tree = null)
    {
        Race = race;
        Tree = tree ?? TechnologyTree.Standard;
        foreach (TechActivity a in today.Keys) todayAt[a] = new float[Tree.Eras.Count];
    }

    public bool Knows(string id) => known.Contains(id);
    public float Progress(string id) => progress.GetValueOrDefault(id);
    // An effect's total: known technologies plus the race's goods and services (see TradeManager).
    public float Modifier(string effect) => TechModifier(effect) + (Race?.trades?.Modifier(effect) ?? 0f);
    // The part that comes from known technologies alone.
    public float TechModifier(string effect) => modifiers.GetValueOrDefault(effect);
    // 1 + the effect's sum, never below zero; for effects that scale a chance or rate.
    public float Multiplier(string effect) => Math.Max(0f, 1f + Modifier(effect));

    public int CurrentEra => known.Count == 0 ? 0 : known.Max(id => Tree.Get(id).Era);
    public string CurrentEraName => Tree.Eras[CurrentEra];

    public TechState State(TechnologyDefinition tech)
    {
        if (known.Contains(tech.Id)) return TechState.Known;
        if (tech.ExclusiveGroup != null && closedGroups.Contains(tech.ExclusiveGroup)) return TechState.Closed;
        return PrerequisitesMet(tech) && ConditionsMet(tech) ? TechState.Available : TechState.Locked;
    }

    public bool PrerequisitesMet(TechnologyDefinition tech)
    {
        return tech.Requires.All(known.Contains) && (tech.RequiresAny.Count == 0 || tech.RequiresAny.Any(known.Contains));
    }

    public bool ConditionsMet(TechnologyDefinition tech)
    {
        return Population >= tech.MinPopulation && Towns >= tech.MinTowns && Contacts.Count >= tech.MinContacts;
    }

    public int Population => Race?.aliveCharacters?.Characters.Count ?? 0;
    public int Towns => Race?.buildingManager?.AllTowns.Count() ?? 0;

    // --- Activity recording ---

    // Work done at the activity's usual eras (see LineEras).
    public void AddActivity(TechActivity activity, float amount) => AddActivity(activity, amount, LineEras(activity));

    // Work done at the given eras (a bit per era).
    public void AddActivity(TechActivity activity, float amount, int eras)
    {
        today[activity] += amount;
        float[] at = todayAt[activity];
        for (int era = 0; era < at.Length; era++)
        {
            if ((eras & (1 << era)) != 0) at[era] += amount;
        }
    }

    // The eras an activity is done at: Primal always (picking berries, felling trees, digging by
    // hand), plus the era of every known technology it teaches; a farmer works with all the food
    // technologies the race knows. Living together and faith count as Primal and Tribal only, and
    // building as Primal (builders add the eras of the house they build, see BuilderEras).
    public int LineEras(TechActivity activity)
    {
        if (activity is TechActivity.Community or TechActivity.Faith) return HeadcountEras;
        if (activity == TechActivity.Build) return 1;
        return 1 | lineEras.GetValueOrDefault(activity);
    }

    public int ErasOf(IEnumerable<string> techIds)
    {
        int eras = 0;
        foreach (string id in techIds)
        {
            if (known.Contains(id)) eras |= 1 << Tree.Get(id).Era;
        }
        return eras;
    }

    // A builder works at Primal and at the eras of the technologies their house needs.
    public int BuilderEras(BuildingDefinition building) => 1 | (building == null ? 0 : ErasOf(building.Requires));

    // A craftsperson or servant works at the eras of their trade's technologies they know
    // (Priest: Priesthood, Physician: Medicine).
    public int TradeEras(TradeDefinition trade) =>
        ErasOf(trade.Requires.Concat(trade.RequiresAny).Concat(trade.Titles.Where(t => t.Tech != null).Select(t => t.Tech)));

    // Work done today at an era (for tests).
    public float TodayAt(TechActivity activity, int era) => todayAt[activity][era];

    public void RecordDeath() => AddActivity(TechActivity.Faith, FaithPerDeath);

    // Counts today's activity from the race's state: one point per worker on each kind of job,
    // plus the population-driven activities.
    public void RecordDay()
    {
        foreach (Job job in Race.jobManager.activeJobs)
        {
            if (job.Trade != null)
            {
                if (job.Trade.Activity.HasValue) AddActivity(job.Trade.Activity.Value, job.Trade.ActivityPoints * SpecialistFactor, TradeEras(job.Trade));
                // Merchants and carters travel.
                if (job.Trade.ExplorePoints > 0) AddActivity(TechActivity.Explore, job.Trade.ExplorePoints);
                continue;
            }
            TechActivity? activity = ActivityFor(job.ResourceType);
            if (!activity.HasValue) continue;
            if (job.ResourceType == GameResource.Builder) AddActivity(activity.Value, 1f, BuilderEras(job.Building));
            else AddActivity(activity.Value, 1f);
            // Rare ore is still ore: its miners learn about ore too.
            if (job.ResourceType == GameResource.BonusOre) AddActivity(TechActivity.Ore, 1f);
            // Fishers go out on the water.
            if (job.ResourceType == GameResource.Fish) AddActivity(TechActivity.Explore, ExplorePerFisher);
        }

        int population = Population;
        AddActivity(TechActivity.Community, population * CommunityPerPerson);
        AddActivity(TechActivity.Faith, population * (FaithPerPerson + Race.resourceManager.UnfedFraction * FaithPerUnfedPerson));
        AddActivity(TechActivity.Contact, Contacts.Count * ContactPerRacePerDay);
    }

    public static TechActivity? ActivityFor(GameResource resource) => resource switch
    {
        GameResource.MainFood => TechActivity.Food,
        GameResource.Fish => TechActivity.Food,
        GameResource.BonusFood => TechActivity.Hunt,
        GameResource.Herd => TechActivity.Hunt,
        GameResource.MainWood => TechActivity.Wood,
        GameResource.BonusWood => TechActivity.Wood,
        GameResource.MainOre => TechActivity.Ore,
        GameResource.BonusOre => TechActivity.RareOre,
        GameResource.LuxuryResource => TechActivity.Luxury,
        GameResource.Builder => TechActivity.Build,
        GameResource.Explorer => TechActivity.Explore,
        _ => null,
    };

    // --- Daily progress ---

    // Turns today's activity into progress on every available technology, adds what is learned from
    // races in contact, and unlocks anything that is complete. Clears today's activity.
    public void AdvanceDay(int year)
    {
        float research = Multiplier(TechEffect.Research);
        float diffusion = Multiplier(TechEffect.Diffusion);
        List<TechnologyDefinition> completed = null;

        foreach (TechnologyDefinition tech in Tree.Technologies)
        {
            if (State(tech) != TechState.Available) continue;

            // Only work one era below counts (any work for a Primal technology).
            float gain = 0f;
            bool practised = tech.Era == 0;
            foreach (var (activity, weight) in tech.LearnedBy)
            {
                float work = tech.Era == 0 ? today[activity] : todayAt[activity][tech.Era - 1];
                gain += work * weight;
                practised |= work > 0;
            }
            // Everyday life teaches a little of the simple things.
            if (tech.Insight && tech.Era <= MaxInsightEra) gain += today[TechActivity.Community] * InsightShare;
            gain *= research;

            // A race picks its own government; it isn't taught by its neighbours. Others can only
            // teach a race that does some of the work one era below.
            int teachers = tech.ExclusiveGroup != null || !practised ? 0 : Contacts.Count(c => c.technology != null && c.technology.Knows(tech.Id));
            if (teachers > 0)
            {
                float taught = (float)Math.Sqrt(teachers) * tech.Cost * DiffusionPerDay * diffusion;
                learnedFromOthers[tech.Id] = learnedFromOthers.GetValueOrDefault(tech.Id) + taught;
                gain += taught;
            }

            if (gain <= 0) continue;
            float value = progress.GetValueOrDefault(tech.Id) + gain;
            progress[tech.Id] = value;
            if (value >= tech.Cost) (completed ??= new List<TechnologyDefinition>()).Add(tech);
        }

        foreach (TechActivity activity in today.Keys.ToList())
        {
            ActivityTotals[activity] += today[activity];
            today[activity] = 0f;
            Array.Clear(todayAt[activity]);
        }

        if (completed == null) return;
        // Several in the same exclusive group can finish the same day: the furthest along wins.
        foreach (TechnologyDefinition tech in completed.OrderByDescending(t => progress[t.Id] / t.Cost))
        {
            if (State(tech) != TechState.Available) continue;
            string teacher = Contacts.Where(c => c.technology != null && c.technology.Knows(tech.Id))
                                     .Select(c => c.raceProperties.RaceName).FirstOrDefault();
            // Count it as learned from another race only if most of the progress came from contact.
            bool selfTaught = teacher == null || learnedFromOthers.GetValueOrDefault(tech.Id) < tech.Cost * 0.5f;
            Learn(tech.Id, year, selfTaught ? null : teacher);
        }
    }

    // Marks a technology known (no checks) and applies its effects.
    public void Learn(string id, int year, string learnedFrom = null)
    {
        TechnologyDefinition tech = Tree.Get(id) ?? throw new ArgumentException($"Unknown technology '{id}'");
        if (!known.Add(id)) return;
        progress[id] = tech.Cost;
        foreach (TechActivity activity in tech.LearnedBy.Keys) lineEras[activity] = lineEras.GetValueOrDefault(activity) | 1 << tech.Era;
        if (tech.ExclusiveGroup != null) closedGroups.Add(tech.ExclusiveGroup);
        foreach (var (effect, value) in tech.Effects)
        {
            modifiers[effect] = modifiers.GetValueOrDefault(effect) + value;
        }

        var discovery = new Discovery { TechId = id, Year = year, LearnedFrom = learnedFrom };
        discoveries.Add(discovery);
        TechnologyDiscovered?.Invoke(this, discovery);
    }

    // --- Contact ---

    // Called monthly. A race meets another when it has explored or seen a tile of the other's
    // territory, or by chance: likely when they share a territory, less likely when their
    // territories are joined by land, and overseas only once it knows Sailing.
    public void UpdateContacts(IEnumerable<RaceManager> allRaces, Dictionary<GenericCoordinate, Block> globalMap)
    {
        var unmet = new List<RaceManager>();
        foreach (RaceManager other in allRaces)
        {
            if (other == Race || other.allocatedTerritory == null || other.technology == null || !other.hasSpawnedInitialCharacters) continue;
            if (!Contacts.Contains(other)) unmet.Add(other);
        }
        if (unmet.Count == 0) return;

        var accessible = Race.explorationManager?.accessibleBlocks;
        if (accessible != null && globalMap != null)
        {
            var unmetTerritories = new HashSet<int>(unmet.Select(r => r.allocatedTerritory.id));
            unmetTerritories.Remove(Race.allocatedTerritory?.id ?? -1);
            foreach (GenericCoordinate tile in accessible.SeenBlocks.Concat(accessible.ExploredBlocks))
            {
                if (unmetTerritories.Count == 0) break;
                if (!globalMap.TryGetValue(tile, out Block block) || !block.isTerritory) continue;
                if (!unmetTerritories.Remove(block.territory)) continue;
                foreach (RaceManager met in unmet.Where(r => r.allocatedTerritory.id == block.territory)) MeetRace(met);
            }
        }

        float travel = Multiplier(TechEffect.Diffusion);
        foreach (RaceManager other in unmet)
        {
            if (Contacts.Contains(other)) continue;
            float chance = MeetChance(other) * travel;
            if (chance > 0 && Rng.Range(0f, 1f) < chance) MeetRace(other);
        }
    }

    public float MeetChance(RaceManager other)
    {
        Territory mine = Race.allocatedTerritory;
        Territory theirs = other.allocatedTerritory;
        if (mine == null || theirs == null) return 0f;
        if (mine.id == theirs.id) return MeetChanceSameTerritory;
        if (mine.landConnections.Contains(theirs.id) || theirs.landConnections.Contains(mine.id)) return MeetChanceNeighbour;
        return Knows("sailing") ? MeetChanceOverseas : 0f;
    }

    // Contact goes both ways.
    public void MeetRace(RaceManager other)
    {
        if (other == Race || other.technology == null) return;
        Contacts.Add(other);
        other.technology.Contacts.Add(Race);
    }

    // The technologies being learned, most complete first.
    public IEnumerable<(TechnologyDefinition tech, float fraction)> InProgress()
    {
        return Tree.Technologies
            .Where(t => State(t) == TechState.Available && progress.GetValueOrDefault(t.Id) > 0)
            .Select(t => (t, progress[t.Id] / t.Cost))
            .OrderByDescending(p => p.Item2);
    }
}
