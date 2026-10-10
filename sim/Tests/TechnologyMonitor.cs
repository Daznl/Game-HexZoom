using System.Linq;
using RaceProgression.Compat;
using Xunit;
using Xunit.Abstractions;

// Diagnostic: runs a normal simulation and prints each race's technology progress, for tuning costs.
// Run with: dotnet test Tests --filter TechnologyMonitor --logger "console;verbosity=detailed"
[Trait("Category", "Diagnostic")]
public class TechnologyMonitor
{
    private const double Frame = 1.0 / 60;
    private readonly ITestOutputHelper output;

    public TechnologyMonitor(ITestOutputHelper output) => this.output = output;

    [Theory]
    [InlineData(1, 600)]
    [InlineData(7, 600)]
    public void Monitor_Technology(int seed, int years)
    {
        Rng.InitState(seed);
        var previousSink = Debug.Sink;
        Debug.Sink = (level, message) => { };
        try
        {
            var gameManager = TestWorld.LoadedGameManager();
            var clock = new TimeCounter();
            var races = new RaceSystem(gameManager, clock);
            races.CreateRaces.CreateRacesStart();
            var rms = races.RaceDataHolder.raceManagersList.Where(r => r.technology != null).ToList();
            var tree = TechnologyTree.Standard;

            foreach (var rm in rms)
            {
                rm.technology.TechnologyDiscovered += (t, d) =>
                {
                    if (tree.Get(d.TechId).ExclusiveGroup != "government") return;
                    output.WriteLine($"GOV {rm.raceProperties.RaceName} chose {d.TechId} in {d.Year}: " + string.Join(", ",
                        tree.Technologies.Where(x => x.ExclusiveGroup == "government" && x.Id != d.TechId)
                            .Select(x => $"{x.Id} {(t.PrerequisitesMet(x) ? "" : "(locked) ")}{t.Progress(x.Id) / x.Cost:P0}")));
                };
            }

            clock.OnYearIncremented += () =>
            {
                if (clock.currentYear % 100 != 0) return;
                foreach (var rm in rms.Where(r => r.hasSpawnedInitialCharacters))
                {
                    var t = rm.technology;
                    string acts = string.Join(" ", t.ActivityTotals.Where(a => a.Value > 0).Select(a => $"{a.Key}={a.Value / 1000:0.#}k"));
                    var next = t.InProgress().Take(3).Select(p => $"{p.tech.Name} {p.fraction:P0}");
                    output.WriteLine($"Y{clock.currentYear,3} {rm.raceProperties.RaceName,-12} pop={t.Population,4} towns={t.Towns} era={t.CurrentEraName,-9} known={t.Known.Count,2} contacts={t.Contacts.Count} | {acts}");
                    output.WriteLine($"      next: {string.Join(", ", next)}");
                }
            };

            clock.Update(true, Frame);
            while (clock.totalDays < years * clock.daysInYear) clock.Update(false, Frame);

            foreach (var rm in rms)
            {
                var t = rm.technology;
                string gov = t.Discoveries.Where(d => tree.Get(d.TechId).ExclusiveGroup == "government").Select(d => tree.Get(d.TechId).Name + "@" + d.Year).FirstOrDefault() ?? "none";
                string eras = string.Join(" ", Enumerable.Range(1, tree.Eras.Count - 1).Select(e =>
                    $"{tree.Eras[e]}@{t.Discoveries.Where(d => tree.Get(d.TechId).Era == e).Select(d => d.Year).DefaultIfEmpty(-1).Min()}"));
                int borrowed = t.Discoveries.Count(d => d.LearnedFrom != null);
                string magic = string.Join(",", t.Discoveries.Where(d => tree.Get(d.TechId).Category == "Magic").Select(d => d.TechId + (d.LearnedFrom != null ? "*" : "")));
                output.WriteLine($"--- {rm.raceProperties.RaceName} (start {rm.raceProperties.RaceStart}): {eras} gov={gov} borrowed={borrowed} magic={magic}");
            }
        }
        finally
        {
            Debug.Sink = previousSink;
        }
    }
}
