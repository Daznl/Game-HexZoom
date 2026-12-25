using System;
using System.Collections.Generic;
using System.Linq;

// A building company: a master builder and the regular companions they employ. Companies form once
// a race knows Master Builders. Members keep their place between jobs: with no site they go back to
// ordinary work, and are called back first when the company takes on a new building.
public class BuilderCompany
{
    public const int MaxMembers = 6; // the leader and up to five companions

    public Character Leader;
    public List<Character> Members { get; } = new List<Character>(); // includes the leader, in joining order
    public Construction Site;
    public int FoundedYear;
}

// Decides each month how many builder jobs every building site gets. The total grows with the
// race's population; jobs are added and removed as sites start and finish, so builders return to
// other work when nothing needs building. Builders work for the whole race: they build in any of
// its settlements, as settlers do (a new camp has nobody to raise its first houses); the
// materials come from the site's own settlement.
public class BuilderWorkforce
{
    public const string CompaniesTechnology = "master_builders";
    public const int BaseBuilders = 3;
    public const int PeoplePerBuilder = 15;              // before Master Builders
    public const int PeoplePerBuilderWithCompanies = 8;  // companies take on more work at once

    public List<BuilderCompany> Companies { get; } = new List<BuilderCompany>();

    public static bool HasCompanies(RaceManager race) => race.technology?.Knows(CompaniesTechnology) == true;

    // Builders a deficit never takes off their sites (JobManager.BalanceFoodWorkers).
    public const int KeptBuilders = 2;

    // Builder jobs the race can support at once: as many as its size calls for, but beyond the first few only as many as the
    // settlements' surpluses can feed (see Specialists).
    public static int Capacity(RaceManager race)
    {
        int population = race.aliveCharacters.Characters.Count;
        int bySize = BaseBuilders + population / (HasCompanies(race) ? PeoplePerBuilderWithCompanies : PeoplePerBuilder);
        return Math.Min(bySize, Math.Max(BaseBuilders, Specialists.Fed(race)));
    }

    public int ActiveBuilders(RaceManager race) =>
        race.jobManager.activeJobs.Count(j => j.ResourceType == GameResource.Builder);

    // A site nobody can work for now (land out of season): its builders and company go to other work.
    public void StandDown(RaceManager race, Construction site)
    {
        SetJobs(race, site, 0, 0);
        if (site.company != null) site.company.Site = null;
        site.company = null;
        site.waitingForMaterials = false;
    }

    // Sites are in the order they were started; earlier sites are staffed first.
    public void Update(RaceManager race, List<Construction> sites, int priority)
    {
        if (HasCompanies(race)) UpdateCompanies(race, sites, priority);
        else UpdatePool(race, sites, priority);
    }

    // Before Master Builders: each site gets its usual crew while builders are available.
    private void UpdatePool(RaceManager race, List<Construction> sites, int priority)
    {
        int left = Capacity(race);
        foreach (Construction site in sites)
        {
            int want = Math.Min(site.waitingForMaterials ? 1 : site.building.Definition.Builders, left);
            left -= want;
            SetJobs(race, site, want, priority);
        }
    }

    private void UpdateCompanies(RaceManager race, List<Construction> sites, int priority)
    {
        RemoveDeparted(race);

        foreach (BuilderCompany company in Companies)
        {
            if (company.Site != null && !sites.Contains(company.Site)) company.Site = null;
            if (company.Site != null) HireWorkersOnSite(company);
        }

        int left = Capacity(race);
        foreach (Construction site in sites)
        {
            if (left <= 0)
            {
                SetJobs(race, site, 0, priority);
                continue;
            }

            if (site.company == null || !Companies.Contains(site.company))
            {
                site.company = Companies.Where(c => c.Site == null).OrderByDescending(c => c.Members.Count).FirstOrDefault()
                               ?? FoundCompany(race);
                if (site.company != null) site.company.Site = site;
            }

            // A site waiting for materials keeps one builder; the rest go back to ordinary work.
            int want = Math.Min(site.waitingForMaterials ? 1 : BuilderCompany.MaxMembers, left);
            left -= want;
            SetJobs(race, site, want, priority);
            if (site.company != null) CallMembersIn(race, site.company, site);
        }
    }

    // Anyone working a company's site who isn't yet a member joins it, while there is room.
    private void HireWorkersOnSite(BuilderCompany company)
    {
        foreach (Job job in company.Site.jobs)
        {
            Character worker = job.AssignedCharacter;
            if (worker == null || company.Members.Count >= BuilderCompany.MaxMembers) continue;
            if (Companies.Any(c => c.Members.Contains(worker))) continue;
            company.Members.Add(worker);
        }
    }

    // A new company is led by a working builder, else an idle worker, else whoever is on the least
    // important ordinary job.
    private BuilderCompany FoundCompany(RaceManager race)
    {
        var inCompany = new HashSet<Character>(Companies.SelectMany(c => c.Members));
        bool Free(Character c) => !inCompany.Contains(c) && !race.aliveCharacters.OnExpedition.Contains(c);

        Character leader =
            race.jobManager.activeJobs.Where(j => j.ResourceType == GameResource.Builder).Select(j => j.AssignedCharacter).FirstOrDefault(c => c != null && Free(c))
            ?? race.aliveCharacters.UnEmployed.FirstOrDefault(Free)
            ?? race.jobManager.activeJobs.Where(j => Movable(j) && j.AssignedCharacter != null && Free(j.AssignedCharacter))
                                          .OrderBy(j => j.Priority).Select(j => j.AssignedCharacter).FirstOrDefault();
        if (leader == null) return null;

        var company = new BuilderCompany { Leader = leader, FoundedYear = race.timeCounter.currentYear };
        company.Members.Add(leader);
        Companies.Add(company);
        return company;
    }

    // Puts the company's own members on the site's vacant jobs, leader first. Members are taken off
    // ordinary work, but never off farming, hunting or an expedition. Vacancies left over are filled
    // by the normal job assignment, and those workers are hired next month.
    private void CallMembersIn(RaceManager race, BuilderCompany company, Construction site)
    {
        foreach (Character member in company.Members)
        {
            Job vacant = site.jobs.FirstOrDefault(j => j.AssignedCharacter == null);
            if (vacant == null) return;
            Job current = member.Data.job;
            if (current != null && site.jobs.Contains(current)) continue;
            if (race.aliveCharacters.OnExpedition.Contains(member)) continue;
            if (current != null)
            {
                if (!Movable(current)) continue;
                race.jobManager.UnassignJob(race, member, current);
            }
            else if (!race.aliveCharacters.UnEmployed.Contains(member))
            {
                continue; // not a worker (yet)
            }
            race.jobManager.AssignJob(race, member, vacant);
        }
    }

    private static bool Movable(Job job) =>
        job.ResourceType != GameResource.MainFood && job.ResourceType != GameResource.BonusFood
        && job.ResourceType != GameResource.Explorer && job.ResourceType != GameResource.Builder;

    // Drops members who have died; a company whose leader dies is led by its longest-serving member.
    private void RemoveDeparted(RaceManager race)
    {
        var alive = new HashSet<Character>(race.aliveCharacters.Characters);
        foreach (BuilderCompany company in Companies.ToList())
        {
            company.Members.RemoveAll(m => !alive.Contains(m));
            if (company.Members.Count == 0)
            {
                if (company.Site != null) company.Site.company = null;
                Companies.Remove(company);
            }
            else if (!company.Members.Contains(company.Leader))
            {
                company.Leader = company.Members[0];
            }
        }
    }

    // Adds or removes the site's builder jobs to match the wanted number (vacant jobs go first).
    private static void SetJobs(RaceManager race, Construction site, int want, int priority)
    {
        while (site.jobs.Count < want)
        {
            var job = new Job("Build " + site.building.Definition.Name, GameResource.Builder, 0, priority, null) { Building = site.building.Definition };
            site.jobs.Add(job);
            race.jobManager.AddJob(job);
        }
        while (site.jobs.Count > want)
        {
            Job job = site.jobs.FirstOrDefault(j => j.AssignedCharacter == null) ?? site.jobs[^1];
            site.jobs.Remove(job);
            race.jobManager.RemoveJob(race, job);
        }
        // Food land's builders are wanted even when nobody is homeless.
        if (site.building.Definition.IsLand && global::Sites.Feeds(site.building.Definition.SiteKind)) priority = Math.Max(priority, LandPlanner.BuilderPriority);
        foreach (Job job in site.jobs) job.Priority = priority;
    }
}
