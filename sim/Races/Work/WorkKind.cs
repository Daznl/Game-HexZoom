// The kind of work a job is, as a person would name their trade: farming, fishing, building, or a
// trade's id ("smith", "potter"...). Jobs on different tiles or sites are the same kind of work.
// Professions (experience, skill, callings) are kept per kind; see docs/PROFESSIONS_PLAN.md.
public static class WorkKind
{
    public const string Idle = "idle";

    public static string Of(Job job)
    {
        if (job == null) return Idle;
        switch (job.ResourceType)
        {
            case GameResource.MainFood: return "farming";
            case GameResource.Fish: return "fishing";
            case GameResource.Herd: return "herding";
            case GameResource.BonusFood: return "hunting";
            case GameResource.MainWood:
            case GameResource.BonusWood: return "woodcutting";
            case GameResource.MainOre:
            case GameResource.BonusOre: return "mining";
            case GameResource.LuxuryResource: case GameResource.Precious: return "rare stones";
            case GameResource.Builder: return "building";
            case GameResource.Explorer: return "scouting";
            case GameResource.Craft:
            case GameResource.Service: return job.Trade?.Id ?? "trade";
            default: return job.ResourceType.ToString();
        }
    }
}
