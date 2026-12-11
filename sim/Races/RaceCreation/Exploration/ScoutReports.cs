using System;
using System.Collections.Generic;
using System.Linq;
using RaceProgression.Compat;
using static MapData;

// What a returning party tells its race: what it went for, what it found and roughly where, in
// words rather than exact counts ("a forest of about a dozen tiles 9 tiles east of Vorilstead").
// The race keeps its latest reports (ExplorationManager.Reports); the Races tab lists them and a
// founding note names the report it relied on. See docs/EXPLORATION_AND_SETTLEMENTS.md.
public class ScoutReport
{
    public class Find
    {
        // Ore, Wood, Luxury, or Land (good farmland).
        public ExploreReason Kind;
        public int X, Y;
        public string Text;
        public string Short;
    }

    public int Year;
    public ExploreReason Goal;
    public string Home;
    public readonly List<Find> Finds = new List<Find>();
    public readonly List<string> Met = new List<string>();
    // The whole report in a sentence, and a few words for the Races tab.
    public string Text;
    public string Short;
}

public static class ScoutReports
{
    // Reports a race keeps.
    public const int Kept = 12;
    // Farmland worth reporting: what this race farms at least this well.
    public const float GoodFarmland = 0.85f;
    // A founding note cites a report whose find lies this close to the site.
    public const int CiteDistance = 8;

    // Rough sizes, the way a scout would put it.
    public static string Amount(int n) =>
        n <= 1 ? "one" : n <= 3 ? "a few" : n <= 8 ? "several" : n <= 16 ? "about a dozen" : n <= 40 ? "dozens of" : "a great many";

    // Eight compass points; y grows southwards on the map.
    public static string Direction(int dx, int dy)
    {
        if (dx == 0 && dy == 0) return "";
        double angle = Math.Atan2(-dy, dx) * 180 / Math.PI; // 0 = east, 90 = north
        string[] names = { "east", "north-east", "north", "north-west", "west", "south-west", "south", "south-east" };
        int i = (int)Math.Round(((angle + 360) % 360) / 45) % 8;
        return names[i];
    }

    private static readonly Dictionary<string, string> ShortDirection = new Dictionary<string, string>
    {
        ["east"] = "E", ["north-east"] = "NE", ["north"] = "N", ["north-west"] = "NW",
        ["west"] = "W", ["south-west"] = "SW", ["south"] = "S", ["south-east"] = "SE", [""] = "",
    };

    public static string Where(int x, int y, Town home)
    {
        int d = Math.Abs(x - home.Location.x) + Math.Abs(y - home.Location.y);
        return d <= 1 ? $"by {home.Name}" : $"{d} tiles {Direction(x - home.Location.x, y - home.Location.y)} of {home.Name}";
    }

    private static string ShortWhere(int x, int y, Town home)
    {
        int d = Math.Abs(x - home.Location.x) + Math.Abs(y - home.Location.y);
        return $"{d}{ShortDirection[Direction(x - home.Location.x, y - home.Location.y)]}";
    }

    // The report of a party just home. newWood: forest tiles the race had never seen; newOre,
    // newGems: seams and rare stones it had never explored; newFarmland: good fields it had never
    // explored. Reads only; draws no random numbers.
    public static ScoutReport Make(RaceManager race, Expedition e, List<GenericCoordinate> newWood, List<GenericCoordinate> newOre,
                                   List<GenericCoordinate> newGems, List<GenericCoordinate> newFarmland, List<string> met,
                                   List<Sighting> seen = null)
    {
        Town home = e.Home ?? race.buildingManager.StartingTown;
        var report = new ScoutReport { Year = e.StartYear, Goal = e.Goal, Home = home.Name };
        void Add(ExploreReason kind, List<GenericCoordinate> tiles, Func<int, string> words, string shortName)
        {
            if (tiles.Count == 0) return;
            // Where most of it lies: the tile nearest the middle of what was found.
            double mx = tiles.Average(c => c.x), my = tiles.Average(c => c.y);
            GenericCoordinate at = tiles.OrderBy(c => Math.Abs(c.x - mx) + Math.Abs(c.y - my)).First();
            report.Finds.Add(new ScoutReport.Find
            {
                Kind = kind, X = at.x, Y = at.y,
                Text = $"{words(tiles.Count)} {Where(at.x, at.y, home)}",
                Short = $"{shortName} {ShortWhere(at.x, at.y, home)}",
            });
        }
        Add(ExploreReason.Ore, newOre, n => n == 1 ? "an ore seam" : $"{Amount(n)} ore seams", "ore");
        Add(ExploreReason.Wood, newWood, n => n <= 3 ? "a few trees" : n <= 16 ? $"a forest of {Amount(n)} tiles" : "a large forest", "forest");
        Add(ExploreReason.Luxury, newGems, n => n == 1 ? "rare stones" : $"rare stones in {Amount(n)} places", "gems");
        Add(ExploreReason.Land, newFarmland, n => n <= 3 ? "a little good farmland" : $"good farmland ({Amount(n)} fields)", "farmland");
        report.Met.AddRange(met);

        // What it went for first.
        ExploreReason sought = e.Goal == ExploreReason.Crowding ? ExploreReason.Land : e.Goal;
        report.Finds.Sort((a, b) => (b.Kind == sought).CompareTo(a.Kind == sought));
        var parts = report.Finds.Select(f => f.Text).Concat(met.Select(m => $"met the {m}")).ToList();
        // Other races' settlements in sight, the biggest first.
        foreach (Sighting s in (seen ?? new List<Sighting>()).OrderByDescending(s => s.People).Take(2))
            parts.Add($"saw {s.Name}, a {s.Race.raceProperties.RaceName} {s.Size} of {Sightings.RoughPeople(s.People)}, {Where(s.X, s.Y, home)}");
        bool missed = !e.Survey && e.Goal != ExploreReason.Curiosity && report.Finds.All(f => f.Kind != sought);
        string direction = Direction(e.TargetX - home.Location.x, e.TargetY - home.Location.y);
        string none = $"no {(sought == ExploreReason.Land ? "good farmland" : ExpeditionManager.Describe(sought))}{(direction == "" ? "" : $" to the {direction}")}";
        if (missed) parts.Insert(0, none);
        report.Text = parts.Count == 0 ? $"nothing of note {(direction == "" ? "nearby" : $"to the {direction}")}" : string.Join(", ", parts);
        if (e.OutOfFood) report.Text += "; turned back short of food";
        if (e.LostDays > 0) report.Text += $"; lost their way for {e.LostDays} {(e.LostDays == 1 ? "day" : "days")}";

        if (e.Survey)
        {
            report.Text = $"surveyed the site {Where(e.TargetX, e.TargetY, home)}" + (parts.Count > 0 ? ": " + string.Join(", ", parts) : ", nothing new");
            report.Short = $"Y{report.Year} survey {ShortWhere(e.TargetX, e.TargetY, home)}";
            return report;
        }
        ScoutReport.Find main = report.Finds.FirstOrDefault();
        report.Short = $"Y{report.Year} " + (missed ? $"no {(sought == ExploreReason.Land ? "farmland" : ExpeditionManager.Describe(sought))}"
                                                     + (main != null ? $"; {main.Short}" : "")
                                         : main != null ? main.Short
                                         : met.Count > 0 ? $"met {met[0]}" : "nothing");
        return report;
    }

    // The latest report of a find of this kind close to (x, y), if any.
    public static ScoutReport.Find Cited(IEnumerable<ScoutReport> reports, ExploreReason kind, int x, int y, out ScoutReport report)
    {
        report = null;
        if (kind == ExploreReason.Crowding) kind = ExploreReason.Land;
        foreach (ScoutReport r in reports.Reverse())
        {
            ScoutReport.Find f = r.Finds.FirstOrDefault(f => f.Kind == kind && Math.Abs(f.X - x) + Math.Abs(f.Y - y) <= CiteDistance);
            if (f == null) continue;
            report = r;
            return f;
        }
        return null;
    }
}
