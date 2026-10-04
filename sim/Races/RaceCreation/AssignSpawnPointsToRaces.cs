using RaceProgression.Compat;
using System;
using System.Collections.Generic;
using System.Linq;
using static MapData;

public class AssignSpawnPointsToRaces
{
    // Unity used an unseeded System.Random here; the shared Rng is used instead so runs can be seeded.
    public void AssignSpawnPoints(GameManager gameManager, List<RaceManager> raceManagers)
    {

        foreach (var raceManager in raceManagers)
        {
            var raceName = raceManager.raceProperties.RaceName;
            var territory = gameManager.LoadedWorld.territory.FirstOrDefault(t => RaceTerritoryState.For(t).occupantRaceName == raceName);

            if (territory != null)
            {
                if (RaceTerritoryState.For(territory).spawnPointsByPreference.ContainsKey(raceManager.raceProperties.LandPreference))
                {
                    List<CoordinateWithAmount> spawnPoints = RaceTerritoryState.For(territory).spawnPointsByPreference[raceManager.raceProperties.LandPreference];

                    if (spawnPoints.Count > 0)
                    {
                        var topChoices = spawnPoints.Take(Math.Min(10, spawnPoints.Count)).ToList();
                        int selectedIndex = Rng.Range(0, topChoices.Count);
                        var selectedSpawnPoint = topChoices[selectedIndex];

                        // Assign the selected spawn point to the RaceManager
                        raceManager.spawnPoint = new GenericCoordinate(selectedSpawnPoint.x, selectedSpawnPoint.y);

                        Debug.Log($"Assigned spawn point for {raceName} in territory '{territory.name}' at location ({selectedSpawnPoint.x}, {selectedSpawnPoint.y}).");
                    }
                }
                else
                {
                    Debug.LogError($"Land preference '{raceManager.raceProperties.LandPreference}' not found for race '{raceName}'.");
                }
            }
        }
    }
}
