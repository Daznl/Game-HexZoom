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
    // Exploring done by people who travel for their work (scouts count a point a day).
    public const float ExplorePerFisher = 0.25f;
    // A craftsperson's or servant's day teaches this many times what a labourer's does: a scribe
    // learns more about writing than a farmer about farming.
    public const float SpecialistFactor = 10f;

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
    // Indexed by activity: these are added to for every worker every day, so arrays, not dictionaries.
    private static readonly TechActivity[] Activities = (TechActivity[])Enum.GetValues(typeof(TechActivity));
    private readonly float[] today = new float[Activities.Length];
    // Today's activity by the era it was done at: todayAt[activity][era].
    private readonly float[][] todayAt = new float[Activities.Length][];
    // Per activity, a bit per era of the known technologies it teaches (see LineEras).
    private readonly int[] lineEras = new int[Activities.Length];
    // The eras of each trade and house being worked (see TradeEras, BuilderEras). They only change
    // when a technology is learned, so they are kept until then.
    private readonly Dictionary<TradeDefinition, int> tradeEras = new Dictionary<TradeDefinition, int>();
    private readonly Dictionary<BuildingDefinition, int> builderEras = new Dictionary<BuildingDefinition, int>();

    // Races this race has met: its scouts reached their settlements or met their scouts (see
    // ExpeditionManager).
    public HashSet<RaceManager> Contacts { get; } = new HashSet<RaceManager>();

    // The species that have lived on the land the race works, and those its neighbours' herds brought (bits, see Animals). What it
    // can tame, ride and yoke comes from these. 0 where the animals aren't known (the square maps): nothing is held back there.
    public int AnimalsAtHand { get; private set; }

    public IReadOnlyCollection<string> Known => known;
    public IReadOnlyList<Discovery> Discoveries => discoveries;

    public event Action<TechnologyManager, Discovery> TechnologyDiscovered;

    public TechnologyManager(RaceManager race, TechnologyTree tree = null)
    {
        Race = race;
        Tree = tree ?? TechnologyTree.Standard;
        for (int a = 0; a < Activities.Length; a++) todayAt[a] = new float[Tree.Eras.Count];
    }

    public bool Knows(string id) => known.Contains(id);
    public float Progress(string id) => progress.GetValueOrDefault(id);
    // An effect's total: known technologies plus the race's goods and services (see TradeManager)
    // and its buildings (see TownPlanner).
    public float Modifier(string effect) => TechModifier(effect) + (Race?.trades?.Modifier(effect) ?? 0f) + (Race?.works?.Modifier(effect) ?? 0f);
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
        return Population >= tech.MinPopulation && Towns >= tech.MinTowns && Contacts.Count >= tech.MinContacts && HasAnimalsFor(tech.Id);
    }

    private bool HasAnimalsFor(string id)
    {
        int needed = id switch
        {
            "husbandry" => Animals.Herded,
            "horseback_riding" => Animals.Ridden,
            "the_wheel" => Animals.Draught,
            "plough" => Animals.Ploughing,
            _ => 0,
        };
        return needed == 0 || AnimalsAtHand == 0 || (AnimalsAtHand & needed) != 0;
    }

    // Once a month: what lives on the worked land, and what races in contact that keep herds can pass on.
    public void LookForAnimals()
    {
        if (Race == null) return;
        AnimalsAtHand |= Race.jobManager.AnimalsOnWorkedLand(Race);
        if (AnimalsAtHand == 0) return;
        foreach (RaceManager other in Contacts)
            if (other.technology?.Knows("husbandry") == true) AnimalsAtHand |= other.technology.AnimalsAtHand & Animals.Herded;
    }

    public int Population => Race?.aliveCharacters?.Characters.Count ?? 0;
    public int Towns => Race?.buildingManager?.TownCount ?? 0;

    // --- Activity recording ---

    // Work done at the activity's usual eras (see LineEras).
    public void AddActivity(TechActivity activity, float amount) => AddActivity(activity, amount, LineEras(activity));

    // Work done at the given eras (a bit per era).
    public void AddActivity(TechActivity activity, float amount, int eras)
    {
        today[(int)activity] += amount;
        float[] at = todayAt[(int)activity];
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
        return 1 | lineEras[(int)activity];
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
    public int BuilderEras(BuildingDefinition building)
    {
        if (building == null) return 1;
        if (!builderEras.TryGetValue(building, out int eras)) builderEras[building] = eras = 1 | ErasOf(building.Requires);
        return eras;
    }

    // A craftsperson or servant works at the eras of their trade's technologies they know
    // (Priest: Priesthood, Physician: Medicine).
    public int TradeEras(TradeDefinition trade)
    {
        if (!tradeEras.TryGetValue(trade, out int eras))
            tradeEras[trade] = eras = ErasOf(trade.Requires.Concat(trade.RequiresAny).Concat(trade.Titles.Where(t => t.Tech != null).Select(t => t.Tech)));
        return eras;
    }

    // Work done today at an era (for tests).
    public float TodayAt(TechActivity activity, int era) => todayAt[(int)activity][era];

    public void RecordDeath() => AddActivity(TechActivity.Faith, FaithPerDeath);

    // Counts today's activity from the race's state: one point per worker on each kind of job,
    // plus the population-driven activities.
    public void RecordDay()
    {
        foreach (Job job in Race.jobManager.activeJobs)
        {
            // A skilled worker's day teaches more: 0.8 for a Novice to 1.5 for a Master (see ProfessionManager.Practice).
            float practice = Race.professions?.Practice(job) ?? 1f;
            if (job.Trade != null)
            {
                if (job.Trade.Activity.HasValue) AddActivity(job.Trade.Activity.Value, job.Trade.ActivityPoints * SpecialistFactor * practice, TradeEras(job.Trade));
                // Merchants and carters travel.
                if (job.Trade.ExplorePoints > 0) AddActivity(TechActivity.Explore, job.Trade.ExplorePoints);
                continue;
            }
            TechActivity? activity = ActivityFor(job.ResourceType);
            if (!activity.HasValue) continue;
            if (job.ResourceType == GameResource.Builder) AddActivity(activity.Value, practice, BuilderEras(job.Building));
            else AddActivity(activity.Value, practice);
            // Rare ore is still ore: its miners learn about ore too.
            if (job.ResourceType == GameResource.BonusOre) AddActivity(TechActivity.Ore, practice);
            // Fishers go out on the water: they learn about boats as well as food.
            if (job.ResourceType == GameResource.Fish)
            {
                AddActivity(TechActivity.Explore, ExplorePerFisher);
                AddActivity(TechActivity.Fish, practice);
            }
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
        GameResource.Precious => TechActivity.Luxury,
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
                float work = tech.Era == 0 ? today[(int)activity] : todayAt[(int)activity][tech.Era - 1];
                gain += work * weight;
                practised |= work > 0;
            }
            // Everyday life teaches a little of the simple things.
            if (tech.Insight && tech.Era <= MaxInsightEra) gain += today[(int)TechActivity.Community] * InsightShare;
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

        foreach (TechActivity activity in Activities)
        {
            ActivityTotals[activity] += today[(int)activity];
            today[(int)activity] = 0f;
            Array.Clear(todayAt[(int)activity]);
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
        foreach (TechActivity activity in tech.LearnedBy.Keys) lineEras[(int)activity] |= 1 << tech.Era;
        tradeEras.Clear();
        builderEras.Clear();
        if (tech.ExclusiveGroup != null) closedGroups.Add(tech.ExclusiveGroup);
        foreach (var (effect, value) in tech.Effects)
        {
            modifiers[effect] = modifiers.GetValueOrDefault(effect) + value;
        }
        // Walking got cheaper: every settlement works its land again with the new reach.
        if (tech.Effects.ContainsKey(TechEffect.WalkOut) || tech.Effects.ContainsKey(TechEffect.WalkHome))
        {
            Race?.jobManager?.TravelChanged(Race);
        }

        var discovery = new Discovery { TechId = id, Year = year, LearnedFrom = learnedFrom };
        discoveries.Add(discovery);
        TechnologyDiscovered?.Invoke(this, discovery);
    }

    // --- Contact ---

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
