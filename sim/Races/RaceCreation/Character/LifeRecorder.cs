// Writes the events of people's lives that have no single moment in the code (see LifeLog): once
// a month, after jobs change hands, everyone's home town and kind of work are compared with what
// was seen before. Moving town is logged; so is taking up a different kind of work, once they
// have kept at it for SteadyWorkMonths (dated from when they started), so the monthly reshuffling
// of jobs doesn't fill the story. Months idle or out scouting (logged by the expedition) don't count.
public static class LifeRecorder
{
    public const int SteadyWorkMonths = 3;

    public static void Month(RaceManager race)
    {
        int day = race.timeCounter.totalDays;
        ProfessionManager professions = race.professions;
        foreach (Character character in race.aliveCharacters.Characters)
        {
            LifeLog life = character.Life;

            Town town = Settlements.HomeOf(character, race);
            if (life.LastTown != null && town != life.LastTown) life.Add(day, LifeEventKind.Moved, $"Moved to {town.Name}");
            life.LastTown = town;

            Job job = character.Data.job;
            if (job == null || job.ResourceType == GameResource.Explorer) continue;
            string kind = WorkKind.Of(job);
            if (kind == life.LastWork)
            {
                life.PendingWork = null;
                continue;
            }
            if (kind != life.PendingWork)
            {
                life.PendingWork = kind;
                life.PendingSince = day;
                life.PendingMonths = 0;
            }
            if (++life.PendingMonths < SteadyWorkMonths) continue;

            string title = WorkTitle(kind, professions, race);
            string was = life.LastWork == null ? "" : $" (was {WorkTitle(life.LastWork, professions, race)})";
            life.Add(life.PendingSince, LifeEventKind.Work, $"Went to work as {title}{was}");
            life.LastWork = kind;
            life.PendingWork = null;
        }
    }

    private static string WorkTitle(string kind, ProfessionManager professions, RaceManager race) =>
        professions == null ? kind : professions.Catalogue.Title(professions.Catalogue.Kind(kind), race.technology);

    public static string DeathText(DeathCause cause, int age) => cause switch
    {
        DeathCause.Accident => $"Died in an accident, aged {age}",
        DeathCause.OldAge => $"Died of old age, aged {age}",
        DeathCause.Hunger => $"Died of hunger, aged {age}",
        DeathCause.Disease => $"Died of illness, aged {age}",
        DeathCause.Expedition => $"Died on an expedition, aged {age}",
        DeathCause.Hunting => $"Killed hunting, aged {age}",
        DeathCause.Raid => $"Killed in a raid, aged {age}",
        _ => $"Died, aged {age}",
    };
}
