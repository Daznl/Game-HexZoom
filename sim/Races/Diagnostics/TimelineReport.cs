using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Kind = TimelineRecorder.MetricKind;

// Renders a TimelineRecorder as compact text: one sparkline per metric per race, a shared-scale
// population chart for comparing races, detected population crashes with their causes, and a
// packed event log. Designed so a whole run fits in a few hundred lines of plain text.
public static class TimelineReport
{
    public class Options
    {
        public int From = 0;
        public int To = int.MaxValue;
        public int Width = 60;
        public bool Techs = true;            // list every discovery, not only era changes
        public string[] Races;               // null = all
        public string Title = "";
    }

    private const string Bars = "▁▂▃▄▅▆▇█";
    private const int LabelWidth = 10;
    private const int EventLineWidth = 118;

    public static string Render(TimelineRecorder recorder, Options options = null)
    {
        options ??= new Options();
        int from = Math.Max(0, options.From);
        int to = Math.Min(options.To, recorder.LastYear);
        if (to < from) return "TIMELINE: no years recorded yet\n";

        int span = to - from + 1;
        int perCol = Math.Max(1, (int)Math.Ceiling(span / (double)options.Width));
        int cols = (int)Math.Ceiling(span / (double)perCol);
        var tracks = recorder.Tracks
            .Where(t => options.Races == null || options.Races.Any(n => string.Equals(n, t.Name, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        var sb = new StringBuilder();
        sb.AppendLine($"TIMELINE {options.Title} Y{from}-Y{to} | {perCol}y/col | rows scaled 0..row max: ·=0 {Bars} blank=no data");
        sb.AppendLine("  per col: births/d.* summed, foodLow=min, unfed%=max, rest averaged | max/last/total are yearly values");

        // Shared-scale population comparison.
        int popIdx = TimelineRecorder.MetricIndex("pop");
        float worldMax = tracks.SelectMany(t => Column(t, popIdx, Kind.Level, from, perCol, cols)).Where(v => v.HasValue).Select(v => v.Value).DefaultIfEmpty(0).Max();
        sb.AppendLine();
        sb.AppendLine($"WORLD pop, shared scale (max {Num(worldMax)})");
        sb.AppendLine(Axis(from, perCol, cols));
        foreach (var t in tracks)
        {
            var col = Column(t, popIdx, Kind.Level, from, perCol, cols);
            string fate = t.ExtinctYear != null ? $"extinct Y{t.ExtinctYear}" : $"last {Num(Last(t, popIdx, to))}";
            sb.AppendLine(Label(t.Name) + Spark(col, worldMax) + "  " + fate);
        }

        foreach (var t in tracks) RenderRace(sb, t, from, to, perCol, cols, options);
        return sb.ToString();
    }

    private static void RenderRace(StringBuilder sb, TimelineRecorder.RaceTrack t, int from, int to, int perCol, int cols, Options options)
    {
        var p = t.Race.raceProperties;
        sb.AppendLine();
        string props = $" | lifespan {p.LifeSpan} birthAge {p.BirthingAge} maxKids {p.MaximumChildAmount}";
        string fate = t.SpawnYear == null ? "never spawned" : t.ExtinctYear != null ? $"EXTINCT Y{t.ExtinctYear}" : "alive";
        sb.AppendLine($"== {t.Name} | start Y{t.Start} | {fate}{props} ==");
        if (t.SpawnYear == null) return;

        sb.AppendLine(Axis(from, perCol, cols));
        var zero = new List<string>();
        var constant = new List<string>();
        for (int i = 0; i < TimelineRecorder.Metrics.Count; i++)
        {
            var m = TimelineRecorder.Metrics[i];
            var yearly = t.Years.Where(y => y.Key >= from && y.Key <= to).Select(y => (year: y.Key, v: y.Value[i])).ToList();
            if (yearly.Count == 0 || yearly.All(y => y.v == 0)) { zero.Add(m.Name); continue; }
            if (yearly.All(y => y.v == yearly[0].v)) { constant.Add($"{m.Name}={Num(yearly[0].v)}"); continue; }

            var col = Column(t, i, m.Kind, from, perCol, cols);
            float colMax = col.Where(v => v.HasValue).Select(v => v.Value).DefaultIfEmpty(0).Max();
            var peak = yearly.OrderByDescending(y => y.v).First();
            string stats = m.Kind == Kind.Flow
                ? $"total {Num(yearly.Sum(y => y.v))} max {Num(peak.v)}@Y{peak.year}"
                : $"max {Num(peak.v)}@Y{peak.year} last {Num(yearly[^1].v)}";
            sb.AppendLine(Label(m.Name) + Spark(col, colMax) + "  " + stats);
        }
        if (constant.Count > 0) sb.AppendLine("  constant: " + string.Join(" ", constant));
        if (zero.Count > 0) sb.AppendLine("  always 0: " + string.Join(" ", zero));

        var crashes = Crashes(t, from, to);
        foreach (var c in crashes) sb.AppendLine("  " + c);

        // Every trade that has had workers: workers now / most ever.
        var trades = t.Race?.trades;
        if (trades != null && trades.PeakWorkers.Count > 0)
        {
            var parts = trades.Catalogue.Trades.Where(d => trades.PeakWorkers.GetValueOrDefault(d.Id) > 0)
                .Select(d => $"{d.Id} {trades.Workers(d)}/{trades.PeakWorkers[d.Id]}");
            sb.AppendLine("  trades now/peak: " + string.Join(", ", parts));
            var goods = trades.Coverage.Select(kv => $"{kv.Key} {kv.Value * 100:0}%");
            sb.AppendLine("  coverage now: " + string.Join(", ", goods));
        }

        var events = t.Events.Where(e => e.Year >= from && e.Year <= to)
            .Where(e => options.Techs || !e.Text.StartsWith("+"))
            .GroupBy(e => e.Year)
            .Select(g => $"Y{g.Key} " + string.Join(" ", g.Select(e => e.Text)))
            .ToList();
        if (events.Count > 0)
        {
            sb.AppendLine("  events:");
            var line = new StringBuilder("   ");
            foreach (var e in events)
            {
                if (line.Length > 3 && line.Length + e.Length + 2 > EventLineWidth)
                {
                    sb.AppendLine(line.ToString());
                    line.Clear().Append("   ");
                }
                line.Append(line.Length > 3 ? "; " : "").Append(e);
            }
            sb.AppendLine(line.ToString());
        }
    }

    // A crash is a fall to 70% or less of the running peak (peak >= 20). It runs until the
    // population stops falling, and is reported with the deaths and births in between.
    private static IEnumerable<string> Crashes(TimelineRecorder.RaceTrack t, int from, int to)
    {
        int pop = TimelineRecorder.MetricIndex("pop");
        int births = TimelineRecorder.MetricIndex("births");
        var deathIdx = TimelineRecorder.Metrics.Select((m, i) => (m, i)).Where(x => x.m.Name.StartsWith("d.")).ToList();
        var years = t.Years.Where(y => y.Key >= from && y.Key <= to).ToList();

        int peakAt = 0;
        for (int k = 1; k < years.Count; k++)
        {
            float v = years[k].Value[pop];
            if (v > years[peakAt].Value[pop]) { peakAt = k; continue; }
            float peak = years[peakAt].Value[pop];
            if (peak < 20 || v > peak * 0.7f) continue;

            int trough = k;
            while (trough + 1 < years.Count && years[trough + 1].Value[pop] <= years[trough].Value[pop]) trough++;

            var window = years.Skip(peakAt + 1).Take(trough - peakAt).ToList();
            string deaths = string.Join(" ", deathIdx
                .Select(d => (d.m.Name, sum: window.Sum(y => y.Value[d.i])))
                .Where(d => d.sum > 0).OrderByDescending(d => d.sum)
                .Select(d => $"{d.Name.Substring(2)} {Num(d.sum)}"));
            float troughPop = years[trough].Value[pop];
            yield return $"CRASH Y{years[peakAt].Key}->Y{years[trough].Key} pop {Num(peak)}->{Num(troughPop)} " +
                         $"(-{(1 - troughPop / peak) * 100:0}%) deaths: {deaths} | births {Num(window.Sum(y => y.Value[births]))}";
            peakAt = trough;
            k = trough;
        }
    }

    private static List<float?> Column(TimelineRecorder.RaceTrack t, int metric, Kind kind, int from, int perCol, int cols)
    {
        var result = new List<float?>(cols);
        for (int c = 0; c < cols; c++)
        {
            int start = from + c * perCol;
            var vals = t.Years.Where(y => y.Key >= start && y.Key < start + perCol).Select(y => y.Value[metric]).ToList();
            if (vals.Count == 0) { result.Add(null); continue; }
            result.Add(kind switch
            {
                Kind.Flow => vals.Sum(),
                Kind.MonthlyMin => vals.Min(),
                Kind.MonthlyMax => vals.Max(),
                _ => vals.Average(),
            });
        }
        return result;
    }

    private static float Last(TimelineRecorder.RaceTrack t, int metric, int to) =>
        t.Years.Where(y => y.Key <= to).Select(y => y.Value[metric]).DefaultIfEmpty(0).Last();

    private static string Spark(List<float?> col, float max)
    {
        var sb = new StringBuilder(col.Count);
        foreach (var v in col)
        {
            if (v == null) sb.Append(' ');
            else if (v.Value <= 0 || max <= 0) sb.Append('·');
            else sb.Append(Bars[Math.Clamp((int)Math.Ceiling(v.Value / max * Bars.Length) - 1, 0, Bars.Length - 1)]);
        }
        return sb.ToString();
    }

    // Year labels placed above the columns they start at.
    private static string Axis(int from, int perCol, int cols)
    {
        int span = perCol * cols;
        int step = new[] { 10, 20, 25, 50, 100, 200, 250, 500, 1000, 2000 }.FirstOrDefault(s => span / s <= 8);
        if (step == 0) step = 5000;
        var line = new char[cols + 8];
        Array.Fill(line, ' ');
        int nextFree = 0;
        for (int year = (from + step - 1) / step * step; year < from + span; year += step)
        {
            int c = (year - from) / perCol;
            string label = "|" + year;
            if (c < nextFree || c + label.Length > line.Length) continue;
            label.CopyTo(0, line, c, label.Length);
            nextFree = c + label.Length + 1;
        }
        return Label("year") + new string(line).TrimEnd();
    }

    private static string Label(string name) => (" " + name).PadRight(LabelWidth).Substring(0, LabelWidth);

    private static string Num(float v)
    {
        float a = Math.Abs(v);
        if (a >= 1e6f) return (v / 1e6f).ToString("0.#", CultureInfo.InvariantCulture) + "M";
        if (a >= 1e4f) return (v / 1e3f).ToString("0.#", CultureInfo.InvariantCulture) + "k";
        if (a >= 100 || v == Math.Round(v)) return Math.Round(v).ToString(CultureInfo.InvariantCulture);
        return v.ToString("0.#", CultureInfo.InvariantCulture);
    }

    // Every yearly value, for drilling into specifics with grep instead of reading it all.
    public static string Csv(TimelineRecorder recorder)
    {
        var sb = new StringBuilder();
        sb.AppendLine("race,year," + string.Join(",", TimelineRecorder.Metrics.Select(m => m.Name)));
        foreach (var t in recorder.Tracks)
            foreach (var y in t.Years)
                sb.AppendLine($"{t.Name},{y.Key}," + string.Join(",", y.Value.Select(v => v.ToString("0.##", CultureInfo.InvariantCulture))));
        return sb.ToString();
    }

    public static string EventsCsv(TimelineRecorder recorder)
    {
        var sb = new StringBuilder("race,year,event\n");
        foreach (var t in recorder.Tracks)
            foreach (var e in t.Events)
                sb.AppendLine($"{t.Name},{e.Year},{e.Text}");
        return sb.ToString();
    }
}
