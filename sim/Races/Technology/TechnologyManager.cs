using System;
using System.Collections.Generic;
using System.Linq;
using RaceProgression.Compat;
using static MapData;

// A race's technologies. Nothing is bought: each day the race's activities (who farmed, hunted,
// mined, built, explored; how many live together; deaths and hunger; other races met) add progress
// to every technology it could learn next, weighted by that technology's "learnedBy" table.
// Races in contact also slowly pick up technologies the other knows.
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
    // Share of today's Community activity that goes to every available technology.
    public const float InsightShare = 0.1f;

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

    // Races this race has met (seen their land while exploring).
    public HashSet<RaceManager> Contacts { get; } = new HashSet<RaceManager>();

    public IReadOnlyCollection<string> Known => known;
    public IReadOnlyList<Discovery> Discoveries => discoveries;

    public event Action<TechnologyManager, Discovery> TechnologyDiscovered;

    public TechnologyManager(RaceManager race, TechnologyTree tree = null)
    {
        Race = race;
        Tree = tree ?? TechnologyTree.Standard;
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

    public void AddActivity(TechActivity activity, float amount)
    {
        today[activity] += amount;
    }

    public void RecordDeath() => AddActivity(TechActivity.Faith, FaithPerDeath);

    // Counts today's activity from the race's state: one point per worker on each kind of job,
    // plus the population-driven activities.
    public void RecordDay()
    {
        foreach (Job job in Race.jobManager.activeJobs)
        {
            if (job.Trade != null)
            {
                if (job.Trade.Activity.HasValue) AddActivity(job.Trade.Activity.Value, job.Trade.ActivityPoints);
                continue;
            }
            TechActivity? activity = ActivityFor(job.ResourceType);
            if (activity.HasValue) AddActivity(activity.Value, 1f);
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

            float gain = 0f;
            foreach (var (activity, weight) in tech.LearnedBy)
            {
                gain += today[activity] * weight;
            }
            // Everyday life teaches a little of everything, so a race whose land lacks (say) ore
            // still gets there, only much more slowly than one that mines.
            if (tech.Insight) gain += today[TechActivity.Community] * InsightShare;
            gain *= research;

            // A race picks its own government; it isn't taught by its neighbours.
            int teachers = tech.ExclusiveGroup != null ? 0 : Contacts.Count(c => c.technology != null && c.technology.Knows(tech.Id));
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
