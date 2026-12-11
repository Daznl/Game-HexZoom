using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

// Follows every worker of one race month by month and measures how often people change the kind
// of work they do (WorkKind): changes per worker-year, how long a spell in each kind lasts, and the
// commonest moves. Being idle counts as a kind. It only observes the simulation; nothing here
// changes it. Used by the JobChurnMonitor test (see docs/PROFESSIONS_PLAN.md, phase 1).
public class JobChurnTracker
{
    private class Life
    {
        public string Kind;
        public int SpellStart;
        public int FirstSeen;
        public int LastSeen;
        public int Changes;
        public readonly HashSet<string> Kinds = new HashSet<string>();
    }

    public const int LongMonths = 120; // "10+ years" of watching a worker

    private readonly RaceManager race;
    private readonly Dictionary<Character, Life> lives = new Dictionary<Character, Life>();
    private readonly Dictionary<string, List<int>> spells = new Dictionary<string, List<int>>();
    private readonly Dictionary<(string from, string to), int> moves = new Dictionary<(string, string), int>();

    public JobChurnTracker(RaceManager race) => this.race = race;

    public string RaceName => race.raceProperties.RaceName;

    // Call once a month (month = a running month number, e.g. TimeCounter.totalDays / daysInMonth).
    public void Sample(int month)
    {
        if (!race.hasSpawnedInitialCharacters || race.aliveCharacters == null) return;
        foreach (Character worker in race.aliveCharacters.Workers)
        {
            string kind = WorkKind.Of(worker.Data.job);
            if (!lives.TryGetValue(worker, out Life life))
            {
                life = new Life { Kind = kind, SpellStart = month, FirstSeen = month };
                life.Kinds.Add(kind);
                lives[worker] = life;
            }
            else if (life.Kind != kind)
            {
                // A spell is complete only when the worker moves on; spells cut short by death,
                // retirement or the end of watching aren't counted.
                if (!spells.TryGetValue(life.Kind, out var list)) spells[life.Kind] = list = new List<int>();
                list.Add(month - life.SpellStart);
                moves[(life.Kind, kind)] = moves.GetValueOrDefault((life.Kind, kind)) + 1;
                life.Kind = kind;
                life.SpellStart = month;
                life.Changes++;
                life.Kinds.Add(kind);
            }
            life.LastSeen = month;
        }
    }

    public int Workers => lives.Count;
    public double WorkerYears => lives.Values.Sum(l => l.LastSeen - l.FirstSeen + 1) / 12.0;
    public int Changes => lives.Values.Sum(l => l.Changes);
    public double ChangesPerWorkerYear => WorkerYears > 0 ? Changes / WorkerYears : 0;

    private IEnumerable<Life> LongWatched => lives.Values.Where(l => l.LastSeen - l.FirstSeen + 1 >= LongMonths);
    public int LongWatchedCount => LongWatched.Count();
    public double NeverChangedShare => LongWatchedCount == 0 ? 0 : LongWatched.Count(l => l.Changes == 0) / (double)LongWatchedCount;
    public double MedianKindsHeld => Median(LongWatched.Select(l => l.Kinds.Count));
    public int MostKindsHeld => LongWatched.Select(l => l.Kinds.Count).DefaultIfEmpty(0).Max();

    // Median length in months of a completed spell in the kind of work (NaN if none).
    public double MedianSpell(string kind) => spells.TryGetValue(kind, out var list) ? Median(list) : double.NaN;

    public IEnumerable<(string kind, int spells, double median)> SpellsByKind() =>
        spells.Select(s => (s.Key, s.Value.Count, Median(s.Value))).OrderByDescending(s => s.Item2);

    public IEnumerable<(string from, string to, int count)> TopMoves(int n) =>
        moves.OrderByDescending(m => m.Value).Take(n).Select(m => (m.Key.from, m.Key.to, m.Value));

    public string Report()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"--- {RaceName}: {Workers} workers watched, {WorkerYears:0} worker-years");
        sb.AppendLine($"  changes of kind of work per worker-year: {ChangesPerWorkerYear:0.00}");
        sb.AppendLine($"  watched 10+ years: {LongWatchedCount}, never changed: {NeverChangedShare:P0}, kinds held median {MedianKindsHeld:0} most {MostKindsHeld}");
        sb.AppendLine("  median months in a kind before leaving it (spells):");
        foreach (var (kind, count, median) in SpellsByKind())
            sb.AppendLine($"    {kind,-14} {median,5:0} ({count})");
        sb.AppendLine("  commonest moves: " + string.Join(", ", TopMoves(8).Select(m => $"{m.from} -> {m.to} ({m.count})")));
        return sb.ToString();
    }

    private static double Median(IEnumerable<int> values)
    {
        var sorted = values.OrderBy(v => v).ToList();
        if (sorted.Count == 0) return double.NaN;
        int mid = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2.0;
    }
}
