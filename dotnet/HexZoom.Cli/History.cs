using System.Diagnostics;
using System.Text;
using SimPlanet;

namespace HexZoom.Cli;

/// <summary>
/// hexzoom history: the race simulation run on a planet, with no window (sim/Planet). Several seeds run side by side as several
/// processes, because the simulation keeps its dice and logs in statics.
/// </summary>
public static class History
{
    public static string Run(string file, Dictionary<string, string> options)
    {
        if (!File.Exists(file)) throw new UsageException($"No world at {Path.GetFullPath(file)}.");
        int years = Number(options, "years", 150, 1, 1000);
        int every = Number(options, "every", 0, 0, 1000);
        int scale = Number(options, "scale", 3, 1, 8);
        bool pictures = options.GetValueOrDefault("pictures", "yes") != "no";
        bool brief = options.GetValueOrDefault("brief", "no") == "yes";
        bool realism = options.GetValueOrDefault("realism", "no") == "yes";
        string? outFolder = options.GetValueOrDefault("out");
        string? load = options.GetValueOrDefault("load"), save = options.GetValueOrDefault("save"), saveAt = options.GetValueOrDefault("save-at");
        if (saveAt != null && save == null) throw new UsageException("--save-at needs --save FILE.");
        if (load != null && options.ContainsKey("seed")) throw new UsageException("A loaded history keeps its own seed: leave --seed out.");
        if (options.ContainsKey("seeds") && (load != null || save != null)) throw new UsageException("Save and load one history at a time (--seed, not --seeds).");

        if (options.TryGetValue("seeds", out string? list))
        {
            int[] seeds = list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(s => int.TryParse(s, out int n) ? n : throw new UsageException("--seeds is a list of numbers, like 1,2,3.")).ToArray();
            if (seeds.Length == 0) throw new UsageException("--seeds is a list of numbers, like 1,2,3.");
            return Several(file, seeds, years, every, scale, pictures, realism, outFolder ?? Path.Combine(Path.GetDirectoryName(Path.GetFullPath(file))!, "history"));
        }

        int seed = Number(options, "seed", 1, 0, int.MaxValue);
        var history = new HistoryOptions
        {
            WorldFile = file, Years = years, Seed = seed, OutDirectory = outFolder, PictureEvery = every, TilePixels = scale, Pictures = pictures,
            LoadFile = load, SaveFile = save, SaveAt = saveAt, Realism = realism,
        };
        HistoryResult result;
        try { result = PlanetHistory.Run(history, line => Console.Error.WriteLine(line)); }
        catch (Exception e) when (e is SimPlanet.Saving.SaveException or ArgumentException) { throw new UsageException(e.Message); }
        var sb = new StringBuilder();
        if (brief) sb.AppendLine(result.Summary);
        else sb.Append(result.Report).AppendLine(result.Summary);
        foreach (string path in result.Files) sb.AppendLine("wrote " + path);
        return sb.ToString();
    }

    private static string Several(string file, int[] seeds, int years, int every, int scale, bool pictures, bool realism, string folder)
    {
        string exe = Environment.ProcessPath ?? throw new UsageException("Can't find the program to run each seed with.");
        var runs = seeds.Select(seed =>
        {
            string output = Path.Combine(folder, "seed-" + seed);
            var start = new ProcessStartInfo(exe)
            {
                RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
            };
            foreach (string a in new[]
            {
                "history", "--world", file, "--years", years.ToString(), "--seed", seed.ToString(), "--out", output, "--every", every.ToString(),
                "--scale", scale.ToString(), "--pictures", pictures ? "yes" : "no", "--brief", "yes", "--realism", realism ? "yes" : "no",
            }) start.ArgumentList.Add(a);
            var process = Process.Start(start)!;
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            return (seed, process, stdout, stderr);
        }).ToList();
        var sb = new StringBuilder();
        foreach (var (seed, process, stdout, stderr) in runs)
        {
            process.WaitForExit();
            sb.Append(stdout.Result);
            if (process.ExitCode != 0) sb.AppendLine($"seed {seed} failed (exit {process.ExitCode}): {stderr.Result.Trim()}");
        }
        return sb.ToString();
    }

    private static int Number(Dictionary<string, string> options, string key, int fallback, int min, int max)
    {
        if (!options.TryGetValue(key, out string? text)) return fallback;
        return int.TryParse(text, out int n) && n >= min && n <= max ? n : throw new UsageException($"--{key} must be a number from {min} to {max}.");
    }
}
