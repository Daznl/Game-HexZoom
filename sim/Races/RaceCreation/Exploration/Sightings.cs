using System;
using System.Collections.Generic;
using System.Linq;

// What a race knows of other races' settlements: what its scouts saw, when, and how big it was
// then. A new sighting of a settlement replaces the old one; nothing is known of a settlement no
// scout has seen. Nothing uses this yet: it is the groundwork for war (where the neighbours are
// and how strong). See docs/EXPLORATION_AND_SETTLEMENTS.md, "Knowing other races".
public class Sighting
{
    public RaceManager Race;
    public Town Town;
    public string Name;
    public int X, Y;
    public string Size;   // camp, village, town, city, great city
    public int People;    // as counted then
    public int Year;

    public string Describe(int now) =>
        $"{Name}, a {Size} of {Sightings.RoughPeople(People)} (seen Y{Year}{(now - Year >= Sightings.OldYears ? ", long ago" : "")})";
}

public static class Sightings
{
    // A sighting this many years old is marked as old news.
    public const int OldYears = 20;

    // A scout's guess at a settlement's size: a handful, a few dozen, about 300, ...
    public static string RoughPeople(int n)
    {
        if (n < 10) return "a handful of people";
        if (n < 40) return "a few dozen people";
        int magnitude = (int)Math.Pow(10, Math.Floor(Math.Log10(n)));
        int rounded = (int)Math.Round(n / (double)magnitude) * magnitude;
        return $"about {rounded:N0} people";
    }

    // Other races' settlements within sight of (x, y), as they are now.
    public static IEnumerable<Sighting> InSight(RaceManager race, int x, int y, int radius)
    {
        foreach (RaceManager other in race.AllRaces)
        {
            if (other == race || other.buildingManager == null || !other.hasSpawnedInitialCharacters) continue;
            foreach (Town t in other.buildingManager.AllTowns)
            {
                if (Math.Abs(t.Location.x - x) > radius || Math.Abs(t.Location.y - y) > radius) continue;
                yield return new Sighting
                {
                    Race = other, Town = t, Name = t.Name, X = t.Location.x, Y = t.Location.y,
                    Size = Settlements.Tier(t).Name.ToLowerInvariant(), People = Settlements.People(t, other),
                    Year = race.timeCounter.currentYear,
                };
            }
        }
    }

    // Each known race and what is known of its settlements, biggest first.
    public static IEnumerable<(RaceManager race, List<Sighting> seen)> ByRace(Dictionary<Town, Sighting> known) =>
        known.Values.GroupBy(s => s.Race).Select(g => (g.Key, g.OrderByDescending(s => s.People).ToList()))
            .OrderByDescending(r => r.Item2.Sum(s => s.People));
}
