using RaceProgression.Compat;
using System;
using System.Collections.Generic;
using System.Linq;
using static MapData;
using static RacePreference;

public class AssignSpawnPointsToRaces
{
    // Unity used an unseeded System.Random here; the shared Rng is used instead so runs can be seeded.
    public void AssignSpawnPoints(GameManager gameManager, List<RaceManager> raceManagers)
    {

        foreach (var raceManager in raceManagers)
        {
            var raceName = raceManager.raceProperties.RaceName;
            // The territory the race was given (two races can share a random name).
            var territory = raceManager.allocatedTerritory
                ?? gameManager.LoadedWorld.territory.FirstOrDefault(t => RaceTerritoryState.For(t).occupantRaceName == raceName);

            if (territory != null)
            {
                var state = RaceTerritoryState.For(territory);
                // Its own biome (or the one it was given), else the normal biome, else any with a spot.
                var biome = state.spawnBiome ?? raceManager.raceProperties.LandPreference;
                var biomes = new[] { biome, RaceLandPreference.Land }.Concat(state.spawnPointsByPreference.Keys);
                List<CoordinateWithAmount> spawnPoints = biomes
                    .Select(b => state.spawnPointsByPreference.TryGetValue(b, out var points) ? points : null)
                    .FirstOrDefault(points => points != null && points.Count > 0);

                if (spawnPoints != null)
                {
                    var topChoices = spawnPoints.Take(Math.Min(10, spawnPoints.Count)).ToList();
                    int selectedIndex = Rng.Range(0, topChoices.Count);
                    var selectedSpawnPoint = topChoices[selectedIndex];

                    // Assign the selected spawn point to the RaceManager
                    raceManager.spawnPoint = new GenericCoordinate(selectedSpawnPoint.x, selectedSpawnPoint.y);

                    Debug.Log($"Assigned spawn point for {raceName} in territory '{territory.name}' at location ({selectedSpawnPoint.x}, {selectedSpawnPoint.y}).");
                }
                else
                {
                    Debug.LogError($"No spawn point in territory '{territory.name}' for race '{raceName}'.");
                }
            }
        }
    }
}
