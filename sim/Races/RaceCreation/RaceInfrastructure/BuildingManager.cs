using RaceProgression.Compat;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using static BuildingManager;

public class BuildingManager
{
    public Town StartingTown;

    public List<Town> Expansion { get; set; } = new List<Town>();
    // Porters on their way to (or back from) a settlement being founded.
    public List<SupplyRun> SupplyRuns { get; } = new List<SupplyRun>();
    public int FoundingsGivenUp { get; private set; }

    // Settlements abandoned (see LifeCycle), the oldest ruin first.
    public List<Town> Ruins { get; } = new List<Town>();
    // Settlements being founded. The list is kept on the starting town, whether or not anyone still lives there.
    public List<TownConstruction> Foundings => StartingTown.townConstructionInProgress;

    // Every settlement still lived in, the starting town first (a snapshot, safe to iterate while towns are added).
    public List<Town> AllTowns => (StartingTown.Abandoned ? Expansion : new List<Town> { StartingTown }.Concat(Expansion)).ToList();
    // How many there are, without the snapshot.
    public int TownCount => (StartingTown.Abandoned ? 0 : 1) + Expansion.Count;

    public void Abandon(Town town)
    {
        Expansion.Remove(town);
        Ruins.Add(town);
    }

    public RaceManager raceManager;



    // Initialize with the initial spawn point town
    public void Initialise(RaceManager raceManager)
    {
        Vector2Int initialSpawnPoint = new Vector2Int(raceManager.spawnPoint.x, raceManager.spawnPoint.y);
        StartingTown = new Town(Settlements.Name(raceManager, 0), initialSpawnPoint)
        {
            FoundingStory = $"Where {raceManager.raceProperties.RaceName} first settled, in the land they were given.",
        };

    }

    // Starts a building of the given kind in the town. HousingPlanner (houses) and TownPlanner
    // (workplaces, civic buildings) decide when and what; the builder jobs are added by BuilderWorkforce.
    public Construction StartHouse(Town town, BuildingDefinition definition)
    {
        var construction = new Construction(new Building(definition), town);
        town.constructionsInProgress.Add(construction);
        Debug.Log($"Adding construction: {definition.Name} in {town.Name}");
        return construction;
    }

    // Settlers set out to found a camp at the site (see ExplorationManager.HandleExpansion).
    public void ConstructNewTown(MapData.CoordinateWithAmount location, RaceManager raceManager, string foundedFor = "land", string story = null)
    {
        Vector2Int townLocation = new Vector2Int(location.x, location.y);
        Town newTown = new Town(Settlements.Name(raceManager, Expansion.Count + Ruins.Count(t => t != StartingTown) + 1), townLocation)
        {
            FoundedFor = foundedFor,
            FoundedYear = raceManager.timeCounter.currentYear,
            FoundingStory = story,
        };

        TownConstruction newConstruction = new TownConstruction(Founding.Labour, townLocation, newTown) { StartDay = raceManager.timeCounter.totalDays };
        Foundings.Add(newConstruction);
        Debug.Log($"Adding town construction: {newConstruction}");

        CreateNewTownJob(newConstruction, raceManager, 10, Founding.BuilderPriority);
    }

    public void CreateNewTownJob(TownConstruction newConstruction, RaceManager raceManager, int numberOfJobs, int jobPriority)
    {
        for (int i = 0; i < numberOfJobs; i++)
        {
            Debug.Log($"Created New Building Job priority {jobPriority} ");
            Job job = new Job("Build Town", GameResource.Builder, 0, jobPriority, null);
            newConstruction.jobs.Add(job);
            raceManager.jobManager.AddJob(job);
            Debug.Log($"Creating {job.JobName} Job");

        }
    }

    public void ProgressBuilding(RaceManager raceManager, Town town)
    {
        List<Construction> completedConstructions = new List<Construction>();

        bool landSeason = Sites.BuildingSeason(raceManager);
        foreach (Construction construction in town.constructionsInProgress)
        {
            // Nothing is done on the land in spring and summer.
            if (!landSeason && construction.building.Definition.IsLand) continue;
            // Each builder counts by their skill (see ProfessionManager.Skill).
            float builders = 0f;
            foreach (Job job in construction.jobs)
            {
                // Only builders who are there: one from another settlement walks over first (Travel).
                if (job.AssignedCharacter != null && (raceManager.travel == null || raceManager.travel.IsAt(job.AssignedCharacter, town)))
                    builders += ProfessionManager.SkillOf(raceManager, job);
            }
            int work = (int)System.Math.Round(builders * raceManager.raceProperties.Stamina
                                              * CharacterFunctions.TechMultiplier(raceManager, TechEffect.BuildSpeed));
            int done = PayForWork(ref town.Store, construction, work, raceManager.gameManager?.Ledger);
            construction.waitingForMaterials = done < work;
            if (construction.Clears) Sites.Fell(raceManager, town, construction, construction.progress, done);
            construction.progress += done;

            if (construction.progress >= construction.totalToConstruct)
            {
                completedConstructions.Add(construction);
                Debug.Log($"Construction completed. Total progress={construction.progress}");
            }
        }

        foreach (Construction completedConstruction in completedConstructions)
        {
            CompleteConstruction(raceManager, completedConstruction, town);
        }

    }

    // Daily: settlements being founded. Builders travel there and build with what porters bring.
    public void ProgressFoundings(RaceManager raceManager)
    {
        foreach (TownConstruction construction in Foundings.ToList())
        {
            Founding.Day(raceManager, construction);
            // Another race has the ground (two chose it in the same month, or a race woke there): its builders turn back.
            if (JobManager.ClaimedByOther(raceManager, construction.location.x, construction.location.y)) AbandonTownConstruction(raceManager, construction, "another people has the land");
            else if (construction.progress >= construction.totalToConstruct) CompleteTownConstruction(raceManager, construction);
            else if (Founding.GivenUp(raceManager, construction)) AbandonTownConstruction(raceManager, construction);
        }
    }

    // A founding nobody could work on for years is given up, so the race can choose another site.
    public void AbandonTownConstruction(RaceManager raceManager, TownConstruction townConstruction, string why = null)
    {
        townConstruction.Abandoned = true;
        // What was carried there stays there, out of anyone's reach.
        Ledger.Out(raceManager, TradeMaterial.Food, "left at an abandoned site", townConstruction.Stock.Food);
        Ledger.Out(raceManager, TradeMaterial.Wood, "left at an abandoned site", townConstruction.Stock.Wood + townConstruction.Stock.BonusWood);
        townConstruction.Stock = default;
        FoundingsGivenUp++;
        foreach (Job job in townConstruction.jobs) raceManager.jobManager.RemoveJob(raceManager, job);
        Foundings.Remove(townConstruction);
        raceManager.explorationManager.constructingNewTown = false;
        raceManager.explorationManager.Log($"Gave up founding {townConstruction.town.Name}: {why ?? $"no work done on it for {Founding.AbandonDays / 360} years"}", "gaveup", townConstruction.town.Location.x, townConstruction.town.Location.y);
    }

    // Materials are paid in step with the work: reaching progress p of a building costing C over
    // labour L has cost C * p / L in total. Returns how much of the work the store can pay for.
    public static int PayForWork(ref ResourceStruct store, Construction construction, int work, WorldLedger ledger = null)
    {
        var cost = construction.building.Definition.Cost;
        int labour = construction.totalToConstruct;
        int target = System.Math.Min(construction.progress + work, labour);
        foreach (string material in cost.Keys)
        {
            int total = construction.CostOf(material);
            if (total <= 0) continue;
            int paid = construction.paid.GetValueOrDefault(material);
            int stock = BuildingMaterial.Stock(store, material);
            int affordable = (int)((long)(paid + stock) * labour / total);
            target = System.Math.Min(target, affordable);
        }
        target = System.Math.Max(target, construction.progress);

        foreach (string material in cost.Keys)
        {
            int total = construction.CostOf(material);
            if (total <= 0) continue;
            int owed = (int)(((long)total * target + labour - 1) / labour) - construction.paid.GetValueOrDefault(material);
            if (owed <= 0) continue;
            BuildingMaterial.Take(ref store, material, owed);
            construction.paid[material] = construction.paid.GetValueOrDefault(material) + owed;
            ledger?.Out(material, Ledger.Built, owed);
        }
        return target - construction.progress;
    }

    public void CompleteConstruction(RaceManager raceManager, Construction constructionToRemove, Town town)
    {
        Debug.Log("Construction complete");

        // Land becomes part of its tile, not of the town.
        if (constructionToRemove.building.Function == Building.BuildingFunction.Land) Sites.Raised(raceManager, constructionToRemove);
        else if (constructionToRemove.building.Function == Building.BuildingFunction.House) town.AddUnoccupiedHouse(constructionToRemove.building);
        else
        {
            town.AddWork(constructionToRemove.building);
            Needs.Finished(raceManager, town, constructionToRemove.building.Definition.Id);
        }

        foreach (Job job in constructionToRemove.jobs.ToList())
        {
            raceManager.jobManager.RemoveJob(raceManager, job);
        }
        constructionToRemove.jobs.Clear();
        if (constructionToRemove.company != null) constructionToRemove.company.Site = null;

        town.constructionsInProgress.Remove(constructionToRemove);
    }

    public void CompleteTownConstruction(RaceManager raceManager, TownConstruction townConstruction)
    {
        Debug.Log("Town Construction complete");

        Expansion.Add(townConstruction.town);
        townConstruction.Built = true;
        // What the porters brought and the builders didn't use is the new settlement's first store.
        townConstruction.town.Store.Wood += System.Math.Max(0, townConstruction.Stock.Wood);
        townConstruction.town.Store.Food += System.Math.Max(0, townConstruction.Stock.Food);
        townConstruction.Stock = default;
        // The capital hands it a purse.
        Wealth.Found(raceManager.Capital, townConstruction.town);
        townConstruction.town.FoundedYear = raceManager.timeCounter.currentYear;
        raceManager.explorationManager.TownFounded(townConstruction.town, townConstruction);

        // The new town opens up the land around it for gathering.
        raceManager.jobManager.CreateJobsAround(raceManager, townConstruction.town.Location.x, townConstruction.town.Location.y, townConstruction.town);

        // Remove associated jobs
        foreach (Job job in townConstruction.jobs)
        {
            raceManager.jobManager.RemoveJob(raceManager, job);
        }

        Foundings.Remove(townConstruction);
        if (townConstruction.town.FoundedFor == ExplorationManager.Reason(ExploreReason.Split)) raceManager.explorationManager.MoveClan(townConstruction.town);

        raceManager.explorationManager.constructingNewTown = false;
    }
}
