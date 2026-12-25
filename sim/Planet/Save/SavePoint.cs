using System;
using System.Collections.Generic;
using System.Linq;

namespace SimPlanet.Saving
{
    /// <summary>
    /// When to save during a run: "50" (the end of year 50), "day400", or the first day from a year on when something is
    /// going on: "winter@30", "midmonth@3", "voyage@60", "founding@10", "porters@10", "caravan@40", "outbreak@20".
    /// </summary>
    public sealed class SavePoint
    {
        public string Label { get; private set; }
        private int from;
        private Func<HistorySession, bool> when;
        public bool Done { get; private set; }

        private static readonly Dictionary<string, Func<HistorySession, bool>> Conditions = new Dictionary<string, Func<HistorySession, bool>>
        {
            ["winter"] = s => s.Day % 360 >= 270,
            ["midmonth"] = s => s.Day % 30 == 15,
            ["voyage"] = s => Races(s).Any(r => r.explorationManager.expeditionManager.expeditions.Any(e => e.Voyage)),
            ["founding"] = s => Races(s).Any(r => r.buildingManager.StartingTown?.townConstructionInProgress.Count > 0),
            ["porters"] = s => Races(s).Any(r => r.buildingManager.SupplyRuns.Count > 0),
            ["caravan"] = s => Races(s).Any(r => r.market.Caravans.Count > 0),
            ["outbreak"] = s => Races(s).Any(r => r.health.Outbreaks.Any(o => o.MonthsLeft > 0)),
        };

        private static IEnumerable<RaceManager> Races(HistorySession s) => s.Run.Races.RaceDataHolder.raceManagersList.Where(r => r.hasSpawnedInitialCharacters);

        public static List<SavePoint> Parse(string list)
        {
            var points = new List<SavePoint>();
            foreach (string item in (list ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var point = new SavePoint { Label = item.Replace("@", "-") };
                string[] parts = item.Split('@');
                if (parts.Length == 2 && Conditions.TryGetValue(parts[0], out var condition) && int.TryParse(parts[1], out int year) && year >= 0)
                {
                    point.from = year * 360;
                    point.when = condition;
                }
                else if (item.StartsWith("day") && int.TryParse(item.AsSpan(3), out int day) && day > 0) point.from = day;
                else if (int.TryParse(item, out int years) && years > 0) point.from = years * 360;
                else throw new ArgumentException($"'{item}' isn't a time to save at: a year (50), day400, or one of {string.Join(", ", Conditions.Keys)} with a year (voyage@60).");
                points.Add(point);
            }
            return points;
        }

        /// <summary>True on the one day this point falls on.</summary>
        public bool Reached(HistorySession session)
        {
            if (Done || session.Day < from || (when != null && !when(session))) return false;
            return Done = true;
        }
    }
}
