using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

// The data files are checked when they load, but technology ids written into the code (Knows("mining"),
// a tier's Tech = "kinship", a slot's (0.25f, "agriculture")) are only strings: a typo there would
// silently never fire. This reads the source and checks every one names a real technology.
public class CodeReferenceTests
{
    private static readonly Regex[] TechPatterns =
    {
        new Regex(@"\b(?:Knows|Learn)\(\s*""([a-z_]+)"""),                // Knows("mining"), Learn("fire", 0)
        new Regex(@"\b(?:Tech|\w*Technology)\s*=\s*""([a-z_]+)"""),        // Tech = "kinship", CompaniesTechnology = "master_builders"
        new Regex(@"\(\s*[0-9.]+f\s*,\s*""([a-z_]+)""\s*\)"),              // job slots: (0.25f, "agriculture")
        new Regex(@"\(\s*""([a-z_]+)""\s*,\s*[0-9.]+f\s*\)"),              // (technology, weight): ("barter", 0.3f)
    };
    // String arrays of technology ids: "...Techs = { ... }", or new[] { ... } read with Knows.
    private static readonly Regex TechArray = new Regex(@"(?:Techs\s*=\s*|new\[\]\s*)\{([^}]*)\}(?=[^\n]*(?:Knows|;))");

    [Fact]
    public void Every_technology_named_in_the_code_exists()
    {
        string root = Path.GetFullPath(Path.Combine(TestWorld.DataDirectory, "..", ".."));
        var files = new[] { "Races", "Game", "Core", "Tests" }
            .Select(d => Path.Combine(root, d))
            .Where(Directory.Exists)
            .SelectMany(d => Directory.EnumerateFiles(d, "*.cs", SearchOption.AllDirectories))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .ToList();
        Assert.NotEmpty(files);

        var found = new List<(string file, string id)>();
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (Regex pattern in TechPatterns)
            {
                foreach (Match m in pattern.Matches(text)) found.Add((file, m.Groups[1].Value));
            }
            foreach (Match m in TechArray.Matches(text))
            {
                var ids = Regex.Matches(m.Groups[1].Value, @"""([a-z_]+)""").Select(x => x.Groups[1].Value).ToList();
                // Only arrays made wholly of known-looking ids count (others hold names or keys).
                if (ids.Count > 0 && ids.Any(id => TechnologyTree.Standard.Get(id) != null)) found.AddRange(ids.Select(id => (file, id)));
            }
        }

        // The patterns must keep finding the references (there are dozens); a refactor that
        // changes how the code names technologies should update them.
        Assert.True(found.Count >= 30, $"only {found.Count} technology references found; update the patterns");
        var unknown = found.Where(f => TechnologyTree.Standard.Get(f.id) == null)
                           .Select(f => $"{Path.GetRelativePath(root, f.file)}: \"{f.id}\"").Distinct().ToList();
        Assert.True(unknown.Count == 0, "Unknown technologies in code:\n" + string.Join("\n", unknown));
    }
}
