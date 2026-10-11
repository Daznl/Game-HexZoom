using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using RaceProgression.Compat;
using Xunit;
using Xunit.Abstractions;

// Diagnostic: every scouting trip of every race, and how scouting led to settlements. Writes
// race-progression/diagnostics/scouting-seed<N>.txt: a SUMMARY line (people, settlements, years
// to the first and second founding, trips, share that found something, scouts lost), then per
// race the share of trips for each goal, the share that found something, the years it wanted a
// settlement but knew no site, and every trip (year, goal, from, target, distance, days, deaths,
// what it found, and whether a settlement for that goal followed within 5 years).
// Run with: dotnet test Tests -c Release --filter ScoutingMonitor --logger "console;verbosity=detailed"
// Settings (environment variables, optional): SCOUT_SEED=1  SCOUT_YEARS=150
[Trait("Category", "Diagnostic")]
public class ScoutingMonitor
{
    private const double Frame = 1.0 / 60;
    // A settlement "followed" a trip when one for the same goal was founded this soon after.
    private const int FollowYears = 5;
    private readonly ITestOutputHelper output;

    public ScoutingMonitor(ITestOutputHelper output) => this.output = output;

    [Fact]
    public void Monitor_Scouting()
    {
        int seed = Env("SCOUT_SEED", 1);
        int years = Env("SCOUT_YEARS", 150);

        Rng.InitState(seed);
        var previousSink = Debug.Sink;
        Debug.Sink = (level, message) => { };
        try
        {
            var gameManager = TestWorld.LoadedGameManager();
            var clock = new TimeCounter();
            var races = new RaceSystem(gameManager, clock);
            races.CreateRaces.CreateRacesStart();
            clock.Update(true, Frame);
            while (clock.totalDays < years * clock.daysInYear) clock.Update(false, Frame);

            var spawned = races.RaceDataHolder.raceManagersList.Where(r => r.hasSpawnedInitialCharacters).ToList();
            var body = new StringBuilder();
            var firsts = new List<int>();
            var seconds = new List<int>();
            int people = 0, settlements = 0, trips = 0, found = 0, lost = 0, deaths = 0, surveys = 0, hungry = 0, lostDays = 0, winter = 0;
            foreach (RaceManager race in spawned)
            {
                var exploration = race.explorationManager;
                var towns = race.buildingManager.AllTowns;
                int start = race.buildingManager.StartingTown.FoundedYear;
                var founded = towns.Where(t => t != race.buildingManager.StartingTown).OrderBy(t => t.FoundedYear).ToList();
                int alive = race.aliveCharacters.Characters.Count;
                people += alive;
                settlements += towns.Count;
                if (founded.Count > 0) firsts.Add(founded[0].FoundedYear - start);
                if (founded.Count > 1) seconds.Add(founded[1].FoundedYear - start);
                var list = exploration.Trips;
                trips += list.Count;
                found += list.Count(t => t.Success);
                lost += list.Count(t => t.Lost);
                deaths += list.Sum(t => t.Deaths);
                surveys += list.Count(t => t.Survey);
                hungry += list.Count(t => t.OutOfFood);
                lostDays += list.Sum(t => t.LostDays);
                winter += list.Count(t => t.Winter);

                body.Append($"\n{race.raceProperties.RaceName} (prefers {race.raceProperties.LandPreference}), {alive} alive, {towns.Count} settlements, " +
                            $"first founding {(founded.Count > 0 ? $"Y{founded[0].FoundedYear}" : "never")}, spawned Y{start}\n");
                body.Append($"  {list.Count} trips, {Share(list.Count(t => t.Success), list.Count)} found something, {list.Count(t => t.Lost)} parties lost, " +
                            $"{list.Sum(t => t.Deaths)} scouts died, mean distance {(list.Count > 0 ? list.Average(t => t.Distance) : 0):0.0}\n");
                foreach (var group in list.GroupBy(t => t.Goal).OrderByDescending(g => g.Count()))
                {
                    var g = group.ToList();
                    body.Append($"    {ExpeditionManager.Describe(group.Key),-18} {g.Count,3} trips ({Share(g.Count, list.Count)}), found {Share(g.Count(t => t.Success), g.Count)}, " +
                                $"mean distance {g.Average(t => t.Distance):0.0}, mean days {g.Average(t => t.Days):0}\n");
                }
                foreach (var (reason, set) in exploration.NoSiteYears.Where(kv => kv.Value.Count > 0))
                    body.Append($"    wanted a settlement for {ExpeditionManager.Describe(reason)} but knew no site: {set.Count} years ({Span(set)})\n");
                foreach (Town town in founded) body.Append($"    founded {town.Name}: {town.FoundingStory}\n");
                foreach (var (other, seen) in Sightings.ByRace(exploration.KnownSettlements))
                    body.Append($"    knows of {other.raceProperties.RaceName}: {string.Join("; ", seen.Select(s => s.Describe(years)))}\n");
                foreach (string line in Reports(race)) body.Append($"    report: {line}\n");
                foreach (ScoutTrip t in list)
                {
                    bool followed = t.Goal != ExploreReason.Curiosity && towns.Any(town => town.FoundedFor == ExplorationManager.Reason(t.Goal)
                                                                                         && town.FoundedYear >= t.Year && town.FoundedYear <= t.Year + FollowYears);
                    string outcome = t.Lost ? "LOST" : t.Success ? "found" : "nothing";
                    body.Append($"    Y{t.Year,-4} {ExpeditionManager.Describe(t.Goal),-18} {(t.Voyage ? "voyage " : "")}{(t.Survey ? "survey " : "")}from {t.From} to ({t.TargetX},{t.TargetY}) " +
                                $"{t.Distance} tiles, {t.Days} days, {t.Scouts} scouts{(t.Deaths > 0 ? $", {t.Deaths} died" : "")}, {t.NewTiles} new tiles{(t.Winter ? ", winter" : "")}{(t.OutOfFood ? ", turned back for food" : "")}{(t.LostDays > 0 ? $", lost {t.LostDays} days" : "")}: {outcome}" +
                                $"{(t.Found != null ? $" ({t.Found})" : "")}{(followed ? ", settlement followed" : "")}\n");
                }
            }

            string summary = $"SUMMARY seed={seed} year={years} people={people} settlements={settlements} " +
                             $"firstFounding={Median(firsts)} secondFounding={Median(seconds)} racesNeverFounded={spawned.Count - firsts.Count} " +
                             $"trips={trips} found={Share(found, trips)} lost={lost} scoutDeaths={deaths} surveys={surveys} shortOfFood={hungry} winterTrips={winter} daysLost={lostDays}";
            string report = $"Scouting, seed {seed}, year {years}\n{summary}\n(founding years are median years after the race spawned)\n" + body;
            string dir = Path.GetFullPath(Path.Combine(TestWorld.DataDirectory, "..", "..", "diagnostics"));
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, $"scouting-seed{seed}.txt"), report);
            output.WriteLine(report);
            Assert.NotEmpty(spawned);
        }
        finally
        {
            Debug.Sink = previousSink;
        }
    }

    // The race's latest scout reports.
    private static IEnumerable<string> Reports(RaceManager race) =>
        race.explorationManager.Reports.Select(r => $"Y{r.Year} from {r.Home}, {ExpeditionManager.Describe(r.Goal)}: {r.Text}  [{r.Short}]");

    private static string Share(int part, int all) => all == 0 ? "-" : $"{100.0 * part / all:0}%";

    private static string Median(List<int> values)
    {
        if (values.Count == 0) return "-";
        var sorted = values.OrderBy(v => v).ToList();
        return sorted[sorted.Count / 2].ToString();
    }

    private static string Span(HashSet<int> years) => years.Count == 1 ? $"Y{years.Min()}" : $"Y{years.Min()}-Y{years.Max()}";

    private static int Env(string name, int fallback) =>
        int.TryParse(Environment.GetEnvironmentVariable(name), out int v) ? v : fallback;
}
