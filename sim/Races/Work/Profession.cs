using System;
using System.Collections.Generic;
using System.Linq;

// A person's working life: years of experience in each kind of work (WorkKind), the level that
// gives them, and their calling, the kind they think of as theirs. Experience grows a month for
// each month worked and fades slowly once out of the work. Months are running month numbers
// (TimeCounter.totalDays / daysInMonth). See docs/PROFESSIONS_PLAN.md.
public class Profession
{
    private class Skill
    {
        public float Years;     // as of LastMonth
        public int LastMonth;   // the last month worked
        public int BestLevel;   // the highest level ever reached on their own experience
    }

    private Dictionary<string, Skill> skills;

    public bool HasExperience => skills != null && skills.Count > 0;

    // A month's work in the kind. Returns the level if it is the highest they have reached in the
    // kind on their own experience (for their life story), otherwise -1.
    public int Work(string kind, int month, ProfessionCatalogue catalogue)
    {
        if (kind == null || kind == WorkKind.Idle) return -1;
        skills ??= new Dictionary<string, Skill>();
        if (!skills.TryGetValue(kind, out Skill skill))
        {
            skills[kind] = skill = new Skill { LastMonth = month - 1 };
        }
        if (skill.LastMonth >= month) return -1;
        ProfessionKind def = catalogue.Kind(kind);
        skill.Years = Faded(skill, def, month - 1, catalogue) + 1f / 12f;
        skill.LastMonth = month;
        int level = catalogue.LevelFor(def, skill.Years);
        bool rose = level > skill.BestLevel;
        skill.BestLevel = Math.Max(skill.BestLevel, level);
        cachedMonth = int.MinValue;
        Changes++;
        return rose ? level : -1;
    }

    // Goes up whenever anyone's experience changes, so levels kept on jobs (see
    // ProfessionManager.LevelOn) are looked up again; one counter for everyone, so checking it
    // doesn't touch the worker.
    public static int Changes { get; private set; }

    // Own experience in the kind today, after any fading.
    public float Years(string kind, int month, ProfessionCatalogue catalogue)
    {
        if (skills == null || kind == null || !skills.TryGetValue(kind, out Skill skill)) return 0f;
        return Faded(skill, catalogue.Kind(kind), month, catalogue);
    }

    // Experience that counts in the kind: their own, or a share of a related kind's if that's more.
    public float EffectiveYears(string kind, int month, ProfessionCatalogue catalogue)
    {
        float years = Years(kind, month, catalogue);
        if (skills == null) return years;
        foreach (var (other, share) in catalogue.Kind(kind).Related)
        {
            if (skills.ContainsKey(other)) years = Math.Max(years, share * Years(other, month, catalogue));
        }
        return years;
    }

    public int Level(string kind, int month, ProfessionCatalogue catalogue) =>
        catalogue.LevelFor(catalogue.Kind(kind), EffectiveYears(kind, month, catalogue));

    // Level asked for every working day: kept for the month, per kind (it only changes monthly).
    private string cachedKind;
    private int cachedMonth = int.MinValue;
    private int cachedLevel;

    public int CurrentLevel(string kind, int month, ProfessionCatalogue catalogue)
    {
        if (kind != cachedKind || month != cachedMonth)
        {
            cachedLevel = Level(kind, month, catalogue);
            cachedKind = kind;
            cachedMonth = month;
        }
        return cachedLevel;
    }

    // The kind they have most experience in (null before any).
    public string Calling(int month, ProfessionCatalogue catalogue)
    {
        if (skills == null) return null;
        string best = null;
        float bestYears = 0f;
        foreach (var (kind, skill) in skills)
        {
            float years = Faded(skill, catalogue.Kind(kind), month, catalogue);
            if (years > bestYears) { best = kind; bestYears = years; }
        }
        return best;
    }

    // Every kind they've worked, most experience first.
    public IEnumerable<(string kind, float years)> History(int month, ProfessionCatalogue catalogue) =>
        skills == null ? Enumerable.Empty<(string, float)>()
            : skills.Select(s => (s.Key, Faded(s.Value, catalogue.Kind(s.Key), month, catalogue))).OrderByDescending(s => s.Item2);

    // "Master Blacksmith", "Journeyman Potter", "Farmer" (a Novice is just the trade), or null.
    public string Title(int month, ProfessionCatalogue catalogue, TechnologyManager tech)
    {
        string calling = Calling(month, catalogue);
        if (calling == null) return null;
        return Title(calling, Level(calling, month, catalogue), catalogue, tech);
    }

    public static string Title(string kind, int level, ProfessionCatalogue catalogue, TechnologyManager tech)
    {
        string title = catalogue.Title(catalogue.Kind(kind), tech);
        return level == 0 ? title : $"{catalogue.Levels[level].Name} {title}";
    }

    // Out of the work for more than fadeAfterYears, experience fades by fadePerYear a year, but
    // never below the keep level once they climbed above it.
    private static float Faded(Skill skill, ProfessionKind kind, int month, ProfessionCatalogue catalogue)
    {
        float yearsOut = (month - skill.LastMonth) / 12f - catalogue.FadeAfterYears;
        if (yearsOut <= 0f) return skill.Years;
        float years = skill.Years * MathF.Pow(1f - catalogue.FadePerYear, yearsOut);
        if (skill.BestLevel > catalogue.KeepLevel) years = Math.Max(years, catalogue.YearsFor(kind, catalogue.KeepLevel));
        return years;
    }
}
