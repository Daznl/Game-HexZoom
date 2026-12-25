using System;
using System.Collections.Generic;
using System.Linq;

// Records a compact yearly history of every race: a fixed set of metrics sampled each year, plus
// notable events (spawn, discoveries, eras, towns, contacts, extinction). TimelineReport turns it
// into sparkline text small enough to read at a glance. It only observes the simulation; nothing
// here changes it.
public class TimelineRecorder
{
    // Level: the value at year end. Flow: how much a running total grew during the year.
    // MonthlyMin / MonthlyMax / MonthlyMean: the extreme or average of the month-end values in the year.
    public enum MetricKind { Level, Flow, MonthlyMin, MonthlyMax, MonthlyMean }

    public class Metric
    {
        public string Name;
        public MetricKind Kind;
        public Func<RaceManager, float> Read;
        public Metric(string name, MetricKind kind, Func<RaceManager, float> read) { Name = name; Kind = kind; Read = read; }
    }

    public static readonly IReadOnlyList<Metric> Metrics = new List<Metric>
    {
        new Metric("pop",       MetricKind.Level,      r => r.aliveCharacters.Characters.Count),
        new Metric("children",  MetricKind.Level,      r => r.aliveCharacters.Children.Count),
        new Metric("employed",  MetricKind.Level,      r => r.aliveCharacters.Employed.Count),
        new Metric("idle",      MetricKind.Level,      r => r.aliveCharacters.UnEmployed.Count),
        new Metric("idle%",     MetricKind.MonthlyMean, r => 100f * r.aliveCharacters.UnEmployed.Count / Math.Max(1, r.aliveCharacters.Workers.Count)),
        new Metric("farmers",   MetricKind.Level,      r => r.jobManager.activeJobs.Count(j => j.ResourceType == GameResource.MainFood)),
        new Metric("fishers",   MetricKind.Level,      r => r.jobManager.activeJobs.Count(j => j.ResourceType == GameResource.Fish)),
        new Metric("herders",   MetricKind.Level,      r => r.jobManager.activeJobs.Count(j => j.ResourceType == GameResource.Herd)),
        new Metric("hunters",   MetricKind.Level,      r => r.jobManager.activeJobs.Count(j => j.ResourceType == GameResource.BonusFood)),
        new Metric("gatherers", MetricKind.Level,      r => r.jobManager.activeJobs.Count(j => j.ResourceType is GameResource.MainWood or GameResource.BonusWood or GameResource.MainOre or GameResource.BonusOre or GameResource.LuxuryResource or GameResource.Precious)),
        new Metric("crafts",    MetricKind.Level,      r => r.trades?.CraftWorkers ?? 0),
        new Metric("services",  MetricKind.Level,      r => r.trades?.ServiceWorkers ?? 0),
        new Metric("smiths",    MetricKind.MonthlyMax, r => r.trades?.Workers("smith") ?? 0),
        new Metric("skill%",    MetricKind.MonthlyMean, r => 100f * (r.professions?.AverageSkill ?? 0)),
        new Metric("masters",   MetricKind.Level,      r => r.professions?.Masters ?? 0),
        new Metric("exports",   MetricKind.Flow,       r => r.trades?.Exported ?? 0),
        new Metric("imports",   MetricKind.Flow,       r => r.trades?.Imported ?? 0),
        new Metric("tools%",    MetricKind.MonthlyMean, r => 100f * (r.trades?.Coverage.GetValueOrDefault("tools") ?? 0)),
        new Metric("metal%",    MetricKind.MonthlyMean, r => 100f * (r.trades?.Coverage.GetValueOrDefault("metal_tools") ?? 0)),
        new Metric("clothes%",  MetricKind.MonthlyMean, r => 100f * (r.trades?.Coverage.GetValueOrDefault("clothing") ?? 0)),
        new Metric("births",    MetricKind.Flow,       r => r.aliveCharacters.Characters.Count + r.deadCharacters.Characters.Count),
        new Metric("d.old",     MetricKind.Flow,       r => Deaths(r, DeathCause.OldAge)),
        new Metric("d.accid",   MetricKind.Flow,       r => Deaths(r, DeathCause.Accident) + Deaths(r, DeathCause.Hunting)),
        new Metric("d.hunger",  MetricKind.Flow,       r => Deaths(r, DeathCause.Hunger)),
        new Metric("d.disease", MetricKind.Flow,       r => Deaths(r, DeathCause.Disease)),
        new Metric("d.epidem", MetricKind.Flow,       r => r.health?.EpidemicDeaths ?? 0),
        new Metric("d.child",  MetricKind.Flow,       r => r.health?.ChildDeaths ?? 0),
        new Metric("child%",   MetricKind.MonthlyMean, r => 100f * (r.health?.ChildMortality() ?? 0)),
        new Metric("outbreaks", MetricKind.MonthlyMax, r => r.health?.ActiveOutbreaks ?? 0),
        new Metric("crowd%",   MetricKind.MonthlyMax, r => 100f * (r.health?.WorstCrowding ?? 1)),
        new Metric("d.exped",   MetricKind.Flow,       r => Deaths(r, DeathCause.Expedition)),
        new Metric("food",      MetricKind.Level,      r => r.resourceManager.Totals.Food),
        new Metric("foodLow",   MetricKind.MonthlyMin, r => r.resourceManager.Totals.Food),
        new Metric("foodProd",  MetricKind.MonthlyMean,     r => r.resourceManager.Totals.FoodProductionRate),
        new Metric("foodUse",   MetricKind.MonthlyMean,     r => r.resourceManager.Totals.FoodConsumptionRate),
        new Metric("unfed%",    MetricKind.MonthlyMax, r => r.resourceManager.UnfedFraction * 100f),
        new Metric("hungryTowns", MetricKind.MonthlyMax, r => r.buildingManager.AllTowns.Count(t => t.FoodState.UnfedFraction > 0)),
        new Metric("outlook%",  MetricKind.MonthlyMean, r => r.resourceManager.FoodOutlook * 100f),
        new Metric("birthMod%", MetricKind.MonthlyMean, r => r.birthModifier * 100f),
        new Metric("workBirth%", MetricKind.MonthlyMean, r => r.workBirthModifier * 100f),
        new Metric("storeCap",  MetricKind.Level,      r => r.resourceManager.StorageCapacity),
        new Metric("harvest%",  MetricKind.Level,      r => r.resourceManager.HarvestFactor * 100f),
        new Metric("wood",      MetricKind.Level,      r => BuildingMaterial.Stock(r.resourceManager.Totals, BuildingMaterial.Wood)),
        new Metric("ore",       MetricKind.Level,      r => BuildingMaterial.Stock(r.resourceManager.Totals, BuildingMaterial.Ore)),
        new Metric("woodShort%", MetricKind.MonthlyMean, r => 100f * (r.explorationManager?.Needs?.Shortage(ExploreReason.Wood) ?? 0f)),
        new Metric("oreShort%",  MetricKind.MonthlyMean, r => 100f * (r.explorationManager?.Needs?.Shortage(ExploreReason.Ore) ?? 0f)),
        new Metric("gemShort%",  MetricKind.MonthlyMean, r => 100f * (r.explorationManager?.Needs?.Shortage(ExploreReason.Luxury) ?? 0f)),
        new Metric("houses",    MetricKind.Level,      r => r.buildingManager.AllTowns.Sum(t => t.Houses.Count)),
        new Metric("beds",      MetricKind.Level,      r => r.buildingManager.AllTowns.Sum(t => t.Beds)),
        new Metric("homeless",  MetricKind.Level,      r => r.housing?.HomelessPeople ?? 0),
        new Metric("crowded",   MetricKind.Level,      r => r.housing?.CrowdedHouseholds ?? 0),
        new Metric("works",     MetricKind.Level,      r => r.buildingManager.AllTowns.Sum(t => t.Works.Count)),
        new Metric("sites",     MetricKind.Level,      r => HousingPlanner.Sites(r).Count),
        new Metric("builders",  MetricKind.Level,      r => r.jobManager.activeJobs.Count(j => j.ResourceType == GameResource.Builder)),
        new Metric("companies", MetricKind.Level,      r => r.housing?.Builders.Companies.Count ?? 0),
        new Metric("towns",     MetricKind.Level,      r => r.buildingManager.AllTowns.Count),
        new Metric("villages+", MetricKind.Level,      r => r.buildingManager.AllTowns.Count(t => t.TownLevel >= 2)),
        new Metric("towns+",    MetricKind.Level,      r => r.buildingManager.AllTowns.Count(t => t.TownLevel >= 3)),
        new Metric("cities",    MetricKind.Level,      r => r.buildingManager.AllTowns.Count(t => t.TownLevel >= 4)),
        new Metric("over%",     MetricKind.MonthlyMax, r => 100f * r.TownCrowding.Values.DefaultIfEmpty(0f).Max()),
        new Metric("foodCrowd%", MetricKind.MonthlyMean, r => 100f * r.crowdingFoodFactor),
        new Metric("known",     MetricKind.Level,      r => r.explorationManager.accessibleBlocks.ExploredBlocks.Count),
        new Metric("scouts",    MetricKind.MonthlyMax, r => r.explorationManager.expeditionManager.expeditions.Sum(e => e.Members.Count)),
        new Metric("porters",   MetricKind.MonthlyMax, r => r.buildingManager.SupplyRuns.Sum(s => s.Porters.Count)),
        new Metric("carriers",  MetricKind.MonthlyMax, r => r.market.Caravans.Sum(c => c.Carriers.Count)),
        new Metric("onRoad",   MetricKind.MonthlyMax, r => r.travel.Away.Values.Count(w => w.OnTheWay)),
        new Metric("awayStay",  MetricKind.MonthlyMax, r => r.travel.Away.Values.Count(w => !w.OnTheWay)),
        new Metric("expeds",    MetricKind.Flow,       r => r.explorationManager.ExpeditionsSent),
        new Metric("lost",      MetricKind.Flow,       r => r.explorationManager.ExpeditionsLost),
        new Metric("jobs",      MetricKind.Level,      r => r.jobManager.Jobs.Count),
        new Metric("techs",     MetricKind.Level,      r => r.technology.Known.Count),
        new Metric("contacts",  MetricKind.Level,      r => r.technology.Contacts.Count),
        new Metric("wealth",    MetricKind.Level,      r => Wealth.Total(r)),
        // Wealth paid between its own settlements so far this year.
        new Metric("market",    MetricKind.Level,      r => r.market.Current(r.timeCounter.currentYear).OwnPaid),
        // Last, as the years of older saves have no value for it (see Upgrade): put new figures after it.
        new Metric("d.raid",    MetricKind.Flow,       r => Deaths(r, DeathCause.Raid)),
    };

    private static float Deaths(RaceManager r, DeathCause cause) => r.DeathsByCause.GetValueOrDefault(cause);

    public static int MetricIndex(string name) => Metrics.ToList().FindIndex(m => m.Name == name);

    // The years of an older save have fewer figures: those added at the end of the list since are nothing in them.
    public void Upgrade()
    {
        static float[] Full(float[] had, float[] fresh) => had == null || had.Length >= fresh.Length ? had : had.Concat(fresh.Skip(had.Length)).ToArray();
        foreach (RaceTrack track in Tracks)
        {
            foreach (int year in track.Years.Keys.ToList()) track.Years[year] = Full(track.Years[year], new float[Metrics.Count]);
            track.LastTotals = Full(track.LastTotals, new float[Metrics.Count]);
            track.MonthExtremes = Full(track.MonthExtremes, NewExtremes());
        }
    }

    public class Event
    {
        public int Year;
        public string Text;
        public Event(int year, string text) { Year = year; Text = text; }
    }

    public class RaceTrack
    {
        public string Name;
        public int Start;
        public int? SpawnYear;
        public int? ExtinctYear;
        // Year -> one value per entry in Metrics.
        public SortedDictionary<int, float[]> Years { get; } = new SortedDictionary<int, float[]>();
        public List<Event> Events { get; } = new List<Event>();

        internal RaceManager Race;
        public RaceManager Source => Race;
        internal float[] LastTotals;      // running totals for Flow metrics
        internal float[] MonthExtremes;   // MonthlyMin / MonthlyMax extremes, MonthlyMean sums
        internal int Months;              // month ends seen this year
        internal int Towns;
        internal int Era;
        internal HashSet<RaceManager> Contacts = new HashSet<RaceManager>();
        internal HashSet<string> HouseTypes = new HashSet<string>();
        internal bool HadCompanies;
        internal HashSet<string> Trades = new HashSet<string>();
        internal int ShocksSeen;
        internal int OutbreaksSeen;
        // Settlements that went hungry this year and last (each feeds itself from its own store).
        internal HashSet<string> HungryTowns = new HashSet<string>();
        internal HashSet<string> HungryLastYear = new HashSet<string>();
        internal int ExplorationEventsSeen;
    }

    private readonly TimeCounter clock;
    private readonly List<RaceTrack> tracks;

    public IReadOnlyList<RaceTrack> Tracks => tracks;
    public int LastYear { get; private set; }

    public TimelineRecorder(TimeCounter clock, IEnumerable<RaceManager> races)
    {
        this.clock = clock;
        tracks = races.Where(r => r.aliveCharacters != null && r.technology != null)
            .Select(r => new RaceTrack { Name = r.raceProperties.RaceName, Start = r.raceProperties.RaceStart, Race = r })
            .ToList();

        foreach (var track in tracks)
        {
            var t = track;
            t.Race.technology.TechnologyDiscovered += (tech, d) => OnDiscovery(t, tech, d);
        }

        clock.OnMonthIncremented += OnMonth;
        clock.OnYearIncremented += OnYear;
    }

    public void Detach()
    {
        clock.OnMonthIncremented -= OnMonth;
        clock.OnYearIncremented -= OnYear;
        // Discovery handlers die with the races, which are replaced when a new world is created.
    }

    private void OnDiscovery(RaceTrack track, TechnologyManager tech, TechnologyManager.Discovery d)
    {
        var def = tech.Tree.Get(d.TechId);
        track.Events.Add(new Event(d.Year, "+" + d.TechId + (d.LearnedFrom != null ? "<" + d.LearnedFrom : "")));
        if (def.Era > track.Era)
        {
            track.Era = def.Era;
            track.Events.Add(new Event(d.Year, "ERA " + tech.Tree.Eras[def.Era]));
        }
    }

    private void OnMonth()
    {
        foreach (var t in tracks)
        {
            if (!t.Race.hasSpawnedInitialCharacters || t.ExtinctYear != null) continue;
            if (t.MonthExtremes == null) t.MonthExtremes = NewExtremes();
            t.Months++;
            foreach (Town town in t.Race.buildingManager.AllTowns)
            {
                if (town.FoodState.UnfedFraction > 0) t.HungryTowns.Add(town.Name);
            }
            for (int i = 0; i < Metrics.Count; i++)
            {
                var m = Metrics[i];
                if (m.Kind == MetricKind.MonthlyMin) t.MonthExtremes[i] = Math.Min(t.MonthExtremes[i], m.Read(t.Race));
                else if (m.Kind == MetricKind.MonthlyMax) t.MonthExtremes[i] = Math.Max(t.MonthExtremes[i], m.Read(t.Race));
                else if (m.Kind == MetricKind.MonthlyMean) t.MonthExtremes[i] += m.Read(t.Race);
            }
        }
    }

    private static float[] NewExtremes() =>
        Metrics.Select(m => m.Kind == MetricKind.MonthlyMin ? float.MaxValue : m.Kind == MetricKind.MonthlyMean ? 0f : float.MinValue).ToArray();

    private void OnYear()
    {
        int year = clock.currentYear;
        LastYear = year;
        foreach (var t in tracks)
        {
            var r = t.Race;
            if (!r.hasSpawnedInitialCharacters || t.ExtinctYear != null) continue;

            if (t.SpawnYear == null)
            {
                // First snapshot after spawning. Flows count from zero, except that the founders
                // were spawned rather than born.
                t.SpawnYear = year;
                t.LastTotals = Metrics.Select(m => m.Name == "births" ? (float)Founders : 0f).ToArray();
                t.Events.Add(new Event(year, "spawned"));
                t.Towns = r.buildingManager.AllTowns.Count;
            }

            var values = new float[Metrics.Count];
            for (int i = 0; i < Metrics.Count; i++)
            {
                var m = Metrics[i];
                switch (m.Kind)
                {
                    case MetricKind.Level: values[i] = m.Read(r); break;
                    case MetricKind.Flow:
                        float total = m.Read(r);
                        values[i] = total - t.LastTotals[i];
                        t.LastTotals[i] = total;
                        break;
                    case MetricKind.MonthlyMean:
                        values[i] = t.Months > 0 ? t.MonthExtremes[i] / t.Months : m.Read(r);
                        break;
                    default:
                        float extreme = t.MonthExtremes?[i] ?? m.Read(r);
                        values[i] = extreme == float.MaxValue || extreme == float.MinValue ? m.Read(r) : extreme;
                        break;
                }
            }
            t.MonthExtremes = NewExtremes();
            t.Months = 0;
            t.Years[year] = values;

            int towns = r.buildingManager.AllTowns.Count;
            if (towns > t.Towns) t.Events.Add(new Event(year, towns - t.Towns == 1 ? $"town #{towns}" : $"towns -> {towns}"));
            else if (towns < t.Towns) t.Events.Add(new Event(year, $"LOST towns -> {towns}"));
            t.Towns = towns;

            foreach (var type in r.buildingManager.AllTowns.SelectMany(town => town.Houses.Concat(town.Works)).Select(h => h.Definition?.Id).Where(id => id != null).Distinct())
            {
                if (t.HouseTypes.Add(type) && t.SpawnYear != year) t.Events.Add(new Event(year, "first " + type));
                else if (t.SpawnYear == year) t.HouseTypes.Add(type);
            }

            bool hasCompanies = (r.housing?.Builders.Companies.Count ?? 0) > 0;
            if (hasCompanies && !t.HadCompanies) t.Events.Add(new Event(year, "building companies"));
            t.HadCompanies |= hasCompanies;

            // A settlement going hungry while its sisters eat (only a race with more than one).
            var newlyHungry = t.HungryTowns.Where(n => !t.HungryLastYear.Contains(n)).ToList();
            if (newlyHungry.Count > 0 && towns > 1 && t.HungryTowns.Count < towns) t.Events.Add(new Event(year, "HUNGER " + string.Join(",", newlyHungry)));
            (t.HungryLastYear, t.HungryTowns) = (t.HungryTowns, t.HungryLastYear);
            t.HungryTowns.Clear();

            if (r.shocks != null)
            {
                // Plagues have their own line below.
                foreach (Shock shock in r.shocks.Log)
                    if (shock.Seq > t.ShocksSeen && shock.Race == r && shock.Kind != ShockKind.Plague)
                        t.Events.Add(new Event(year, shock.Kind.ToString().ToUpper()));
                t.ShocksSeen = r.shocks.Seq;
            }

            if (r.health != null && r.health.Outbreaks.Count > t.OutbreaksSeen)
            {
                var fresh = r.health.Outbreaks.Skip(t.OutbreaksSeen).ToList();
                t.OutbreaksSeen = r.health.Outbreaks.Count;
                var races = fresh.Where(o => o.FromOtherRace).Select(o => o.From).Distinct().ToList();
                string from = races.Count > 0 ? " <" + string.Join(",", races) : "";
                t.Events.Add(new Event(year, fresh.Count == 1 ? $"PLAGUE {fresh[0].Town}{from}" : $"PLAGUE x{fresh.Count} towns{from}"));
            }

            if (r.trades != null)
            {
                foreach (var trade in r.trades.Catalogue.Trades)
                {
                    if (r.trades.PeakWorkers.GetValueOrDefault(trade.Id) > 0 && t.Trades.Add(trade.Id)) t.Events.Add(new Event(year, "first " + trade.Id));
                }
            }

            // Settlements founded, rising and falling, and what scouts found.
            var exploration = r.explorationManager;
            int newEvents = Math.Min(exploration.Events.Count, exploration.EventsLogged - t.ExplorationEventsSeen);
            t.ExplorationEventsSeen = exploration.EventsLogged;
            foreach (var e in exploration.Events.Skip(exploration.Events.Count - newEvents))
            {
                if (e.Text.StartsWith("Founded") || e.Text.Contains("grew into") || e.Text.Contains("shrank") || e.Text.Contains("ore seam") || e.Text.Contains("never came back"))
                    t.Events.Add(new Event(e.Year, e.Text));
            }

            foreach (var other in r.technology.Contacts.Where(c => !t.Contacts.Contains(c)).ToList())
            {
                t.Contacts.Add(other);
                t.Events.Add(new Event(year, "met " + other.raceProperties.RaceName));
            }

            if (r.aliveCharacters.Characters.Count == 0)
            {
                t.ExtinctYear = year;
                t.Events.Add(new Event(year, "EXTINCT"));
            }
        }
    }

    // CharacterFunctions.SpawnInitialCharacters spawns five of each gender.
    private const int Founders = 10;
}
