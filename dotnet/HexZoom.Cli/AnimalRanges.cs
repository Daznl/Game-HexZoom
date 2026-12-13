using System.Text;
using SimPlanet;

namespace HexZoom.Cli;

/// <summary>hexzoom animals: where each wild species lives on a world (sim/Planet/Wildlife.cs), in figures and with --out in pictures.</summary>
public static class AnimalRanges
{
    public static string Run(string file, Dictionary<string, string> options)
    {
        if (!File.Exists(file)) throw new UsageException($"No world at {Path.GetFullPath(file)}.");
        int scale = 2;
        if (options.TryGetValue("scale", out string? given) && (!int.TryParse(given, out scale) || scale < 1 || scale > 8))
            throw new UsageException("--scale is 1 to 8.");
        var planet = PlanetWorld.FromFile(file);
        var blocks = planet.Blocks;
        int count = planet.Grid.Count;
        int land = Enumerable.Range(0, count).Count(n => planet.Lands[n] > HexZoom.Land.ShallowWater);
        string? folder = options.GetValueOrDefault("out");
        HistoryPicture? picture = folder == null ? null : new HistoryPicture(planet, scale);
        if (folder != null) Directory.CreateDirectory(folder);

        var sb = new StringBuilder();
        sb.AppendLine("Species             tiles  of land  separate lands");
        foreach (global::Animals.Species species in global::Animals.All)
        {
            var lives = new bool[count];
            for (int n = 0; n < count; n++) lives[n] = global::Animals.Has(blocks[n].animals, species.Animal);
            int tiles = lives.Count(x => x);
            // The landmasses it is found on, those with more than a handful of tiles of it.
            int lands = planet.Landmasses.Count(m => m.Tiles.Count(t => lives[t]) >= 50);
            sb.AppendLine($"{species.Name,-18}{tiles,7:N0}{100.0 * tiles / Math.Max(1, land),8:0.0}%{lands,9}");
            if (picture == null) continue;
            string path = Path.Combine(folder!, species.Name.Replace(' ', '-') + ".png");
            File.WriteAllBytes(path, picture.DrawRange(n => lives[n], (230, 40, 40)));
        }
        if (folder != null) sb.AppendLine("wrote a picture of each to " + Path.GetFullPath(folder));
        return sb.ToString();
    }
}
