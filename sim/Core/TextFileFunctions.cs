using System;
using System.Collections.Generic;
using RaceProgression.Compat;

// Picks random lines from the name lists (Unity: Resources.Load<TextAsset>("TextFile/...")).
// The host sets TextLoader, which returns a file's text for a path such as "TextFile/RaceNames"
// (no extension), or null if the file doesn't exist. Files are read once and cached; Unity
// re-read the asset on every call.
public static class TextFileFunctions
{
    public static Func<string, string> TextLoader { get; set; }

    private static readonly Dictionary<string, string[]> cache = new Dictionary<string, string[]>();

    public static string GetRandomLineFromTextFile(string filePath)
    {
        if (!cache.TryGetValue(filePath, out string[] lines))
        {
            string text = TextLoader?.Invoke(filePath);
            lines = text?.Split('\n');
            cache[filePath] = lines;
        }

        if (lines != null)
        {
            int randomIndex = Rng.Range(0, lines.Length);
            return lines[randomIndex].Trim();
        }
        else
        {
            //Debug.LogError("Text file not found at: " + filePath);
            return "NotFound";
        }
    }

    public static void ClearCache()
    {
        cache.Clear();
    }
}
