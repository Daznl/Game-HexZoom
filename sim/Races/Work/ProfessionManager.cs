using System.Collections.Generic;
using System.Linq;

// Gives every worker a month's experience in the kind of work they did, and keeps a monthly
// summary of the race's trades (who works each kind, at what level, how many masters). Phase 2
// of docs/PROFESSIONS_PLAN.md: it records skill but doesn't change the simulation yet.
public class ProfessionManager
{
    public class KindSummary
    {
        public string Kind;
        public int Workers;          // working the kind this month
        public int Masters;          // of them, at Master level
        public float SkillSum;       // sum of the workers' level multipliers
        public float AverageSkill => Workers == 0 ? 0f : SkillSum / Workers;
    }

    private readonly RaceManager race;
    public readonly ProfessionCatalogue Catalogue;

    public ProfessionManager(RaceManager race, ProfessionCatalogue catalogue = null)
    {
        this.race = race;
        Catalogue = catalogue ?? ProfessionCatalogue.Standard;
    }

    public int Month => race.timeCounter.totalDays / race.timeCounter.daysInMonth;

    // By kind of work, busiest first.
    public IReadOnlyList<KindSummary> Summary { get; private set; } = new List<KindSummary>();
    public int Masters { get; private set; }
    // Average level multiplier of everyone working (1 = Journeyman).
    public float AverageSkill { get; private set; }

    // Call once a month, before jobs change hands, so the month just worked is credited.
    public void MonthTick()
    {
        int month = Month;
        var byKind = new Dictionary<string, KindSummary>();
        foreach (Character worker in race.aliveCharacters.Workers)
        {
            Job job = worker.Data.job;
            if (job == null) continue;
            string kind = WorkKind.Of(job);
            int reached = worker.Profession.Work(kind, month, Catalogue);
            if (reached > 0)
                worker.Life.Add(race.timeCounter.totalDays, LifeEventKind.Level, $"Became {Profession.Title(kind, reached, Catalogue, race.technology)}");
            int level = worker.Profession.Level(kind, month, Catalogue);
            if (!byKind.TryGetValue(kind, out var summary)) byKind[kind] = summary = new KindSummary { Kind = kind };
            summary.Workers++;
            summary.SkillSum += Catalogue.Levels[level].Multiplier;
            if (level == Catalogue.MasterLevel) summary.Masters++;
        }
        Summary = byKind.Values.OrderByDescending(s => s.Workers).ToList();
        Masters = Summary.Sum(s => s.Masters);
        int workers = Summary.Sum(s => s.Workers);
        AverageSkill = workers == 0 ? 0f : Summary.Sum(s => s.SkillSum) / workers;
    }

    public string Title(Character character) => character.Profession.Title(Month, Catalogue, race.technology);

    // The level of the worker on the job in its kind of work (null if nobody holds it).
    private ProfessionLevel LevelOn(Job job)
    {
        Character worker = job.AssignedCharacter;
        if (worker == null) return null;
        int month = Month;
        int version = Profession.Changes;
        if (job.CachedLevelHolder != worker || job.CachedLevelMonth != month || job.CachedLevelVersion != version
            || job.CachedLevelResource != job.ResourceType || job.CachedLevelTrade != job.Trade)
        {
            job.CachedLevel = Catalogue.Levels[worker.Profession.CurrentLevel(WorkKind.Of(job), month, Catalogue)];
            job.CachedLevelHolder = worker;
            job.CachedLevelMonth = month;
            job.CachedLevelVersion = version;
            job.CachedLevelResource = job.ResourceType;
            job.CachedLevelTrade = job.Trade;
        }
        return job.CachedLevel;
    }

    // What the worker on the job gathers, makes, serves or builds against the old balance: their
    // level's multiplier (0.8 Novice to 1.3 Master) over a typical workforce's (balanceMultiplier).
    // A job nobody holds is reckoned at Journeyman.
    public float Skill(Job job) => (LevelOn(job)?.Multiplier ?? 1f) / Catalogue.BalanceMultiplier;

    // How much their day teaches towards technologies, the same way (0.8 Novice to 1.5 Master).
    public float Practice(Job job) => (LevelOn(job)?.Practice ?? 1f) / Catalogue.BalancePractice;

    // For code that may run without a race's professions (tests, old saves): 1 = Journeyman.
    public static float SkillOf(RaceManager race, Job job) => race?.professions?.Skill(job) ?? 1f;
}
