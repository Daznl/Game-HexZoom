using RaceProgression.Compat;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using static MapData;
using static RacePreference;

// Race-owned data about an imported territory. Kept out of MapData.Territory so the
// shared map format has no dependency on race progression.
public class RaceTerritoryState
{
    private static readonly ConditionalWeakTable<Territory, RaceTerritoryState> states = new ConditionalWeakTable<Territory, RaceTerritoryState>();

    public bool isAllocated;
    public string occupantRaceName { get; set; }
    public Dictionary<RaceLandPreference, List<CoordinateWithAmount>> spawnPointsByPreference = new Dictionary<RaceLandPreference, List<CoordinateWithAmount>>();

    public static RaceTerritoryState For(Territory territory)
    {
        return states.GetValue(territory, _ => new RaceTerritoryState());
    }
}
