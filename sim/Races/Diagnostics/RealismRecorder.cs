using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

// The figures of docs/REAL_WORLD_PLAN.md section 2 that the timeline doesn't have: farmers' share of workers, land worked and
// standing, and each settlement's people, tier, births and deaths, year by year (docs/DECISIONS.md 102-104). It only reads the
// simulation. It is not part of a saved history, and its figures are not in timeline.csv, so neither changes.
public class RealismRecorder
{
    public const int UrbanTier = 3;

    private class TownTrack
    {
        public int Id, Births, Deaths;
        public string Name;
    }

    private class RaceState
    {
        public RaceManager Race;
        public string Name;
        public int Months;
        public long FoodJobs, Jobs, LandWorked, BuilderJobs, LandBuilderJobs;
        public readonly Dictionary<Town, TownTrack> Towns = new Dictionary<Town, TownTrack>();
        // Everyone alive at the last month end, and where they lived then.
        public Dictionary<Character, Town> Homes;
        public int DeadSeen;
    }

    private readonly TimeCounter clock;
    private readonly GameManager game;
    private readonly List<RaceState> races;
    private readonly StringBuilder raceRows = new StringBuilder("race,year,people,food_jobs,jobs,land_worked,slots_standing,builder_jobs,land_builder_jobs\n");
    private readonly StringBuilder townRows = new StringBuilder("race,year,town,name,founded,tier,people,births,deaths\n");

    public RealismRecorder(TimeCounter clock, GameManager game, IEnumerable<RaceManager> managers)
    {
        this.clock = clock;
        this.game = game;
        races = managers.Where(r => r.aliveCharacters != null && r.technology != null)
            .Select(r => new RaceState { Race = r, Name = r.raceProperties.RaceName }).ToList();
        clock.OnMonthIncremented += OnMonth;
        clock.OnYearIncremented += OnYear;
    }

    public string RaceCsv => raceRows.ToString();
    public string TownCsv => townRows.ToString();

    private static bool IsFood(GameResource r) =>
        r == GameResource.MainFood || r == GameResource.Fish || r == GameResource.Herd || r == GameResource.BonusFood;

    private static TownTrack TrackOf(RaceState s, Town town)
    {
        if (!s.Towns.TryGetValue(town, out TownTrack track)) s.Towns[town] = track = new TownTrack { Id = s.Towns.Count + 1, Name = town.Name };
        return track;
    }

    private void OnMonth()
    {
        foreach (RaceState s in races)
        {
            RaceManager r = s.Race;
            if (!r.hasSpawnedInitialCharacters) continue;
            s.Months++;
            foreach (Job job in r.jobManager.activeJobs)
            {
                s.Jobs++;
                if (IsFood(job.ResourceType)) s.FoodJobs++;
                // Land that feeds: mines, quarries and logging camps are not counted here.
                if (IsFood(job.ResourceType) && job.Site != null && job.SiteSlot < job.Site.Capacity) s.LandWorked++;
                if (job.ResourceType == GameResource.Builder)
                {
                    s.BuilderJobs++;
                    if (job.Building?.IsLand == true) s.LandBuilderJobs++;
                }
            }
            CountBirthsAndDeaths(s);
        }
    }

    // Who is new and who has gone since the last month end, each counted to the settlement they lived in (a newborn: a parent's).
    private static void CountBirthsAndDeaths(RaceState s)
    {
        RaceManager r = s.Race;
        List<Character> dead = r.deadCharacters.Characters;
        var now = new Dictionary<Character, Town>();
        foreach (Character c in r.aliveCharacters.Characters) now[c] = Settlements.HomeOf(c, r);
        if (s.Homes != null)
        {
            Town BirthPlace(Character c)
            {
                foreach (Character parent in c.FamilyRelations.Parents)
                    if (parent != null && (now.TryGetValue(parent, out Town home) || s.Homes.TryGetValue(parent, out home))) return home;
                return Settlements.HomeOf(c, r);
            }
            foreach (Character c in now.Keys)
                if (!s.Homes.ContainsKey(c)) TrackOf(s, BirthPlace(c)).Births++;
            for (int i = s.DeadSeen; i < dead.Count; i++)
            {
                Character c = dead[i];
                if (s.Homes.TryGetValue(c, out Town home)) TrackOf(s, home).Deaths++;
                else
                {
                    // Born and died within the month.
                    Town born = BirthPlace(c);
                    TrackOf(s, born).Births++;
                    TrackOf(s, born).Deaths++;
                }
            }
        }
        s.Homes = now;
        s.DeadSeen = dead.Count;
    }

    private void OnYear()
    {
        int year = clock.currentYear;
        var inv = CultureInfo.InvariantCulture;
        foreach (RaceState s in races)
        {
            RaceManager r = s.Race;
            if (!r.hasSpawnedInitialCharacters) continue;
            int people = r.aliveCharacters.Characters.Count;
            double months = Math.Max(1, s.Months);
            // Slots standing on the tiles this race has work on (each site once).
            int standing = r.jobManager.Jobs.Where(j => j.Site != null && IsFood(j.ResourceType)).Select(j => j.Site).Distinct().Sum(site => site.Capacity);
            raceRows.AppendLine(string.Format(inv, "{0},{1},{2},{3:0.##},{4:0.##},{5:0.##},{6},{7:0.##},{8:0.##}",
                s.Name, year, people, s.FoodJobs / months, s.Jobs / months, s.LandWorked / months, people == 0 ? 0 : standing, s.BuilderJobs / months, s.LandBuilderJobs / months));
            var census = people == 0 ? new Dictionary<Town, int>() : Settlements.Census(r);
            var standingTowns = r.buildingManager.AllTowns;
            foreach (Town town in standingTowns)
            {
                TownTrack t = TrackOf(s, town);
                townRows.AppendLine($"{s.Name},{year},{t.Id},{t.Name},{town.FoundedYear},{town.TownLevel},{census.GetValueOrDefault(town)},{t.Births},{t.Deaths}");
                t.Births = t.Deaths = 0;
            }
            s.Months = 0;
            s.FoodJobs = s.Jobs = s.LandWorked = s.BuilderJobs = s.LandBuilderJobs = 0;
        }
    }
}
