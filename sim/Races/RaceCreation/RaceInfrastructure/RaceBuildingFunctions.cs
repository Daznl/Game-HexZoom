using RaceProgression.Compat;
using System.Collections;
using System.Collections.Generic;
using static GameManager;

public class RaceBuildingFunctions
{
    public List<RaceBuildingElement> BuildingElements { get; private set; } = new List<RaceBuildingElement>();
    public BuildingSprites buildingSprites;
    public GameManager gameManager;

    // Represents a single building element

    public class RaceBuildingElement
    {
        public Vector2Int Location { get; set; }
        public string BuildingSprite { get; set; } // sprite key, see BuildingSprites
        public int RaceID { get; set; } // Identifies which race the building belongs to
        public BuildingType Type { get; set; } // Include the building type

        // Constructor
        public RaceBuildingElement(Vector2Int location, string buildingSprite, int raceID, BuildingType type)
        {
            Location = location;
            BuildingSprite = buildingSprite;
            RaceID = raceID;
            Type = type;
        }
    }
    // Unity: Awake() found the GameManager in the scene
    public RaceBuildingFunctions(GameManager gameManager)
    {
        this.gameManager = gameManager;
        if (gameManager == null)
        {
            Debug.LogError("GameManager not found in the scene.");
        }
    }

    // Removes a building based on location
    public void AddBuildingElement(Vector2Int location, string buildingSprite, int raceID, BuildingType type, string name = null)
    {
        // Create the building element with type
        RaceBuildingElement newBuildingElement = new RaceBuildingElement(location, buildingSprite, raceID, type);
        BuildingElements.Add(newBuildingElement); // Add to the local list

        if (location.x >= 0 && location.x < gameManager.mapBuildings.GetLength(0) && location.y >= 0 && location.y < gameManager.mapBuildings.GetLength(1))
        {
            // Update the GameManager's mapBuildings array with the new building info
            gameManager.mapBuildings[location.x, location.y] = new GameManager.BuildingInfo(location, buildingSprite, raceID, type) { Name = name };

            // Call a method to update the map overlay, reflecting the new building
            gameManager.UpdateBuildingOverlay();
        }
        else
        {
            Debug.LogError("Tried to add building outside of map bounds.");
        }

        // Optionally, create a BuildingInfo instance if needed to update the gameManager's mapBuildings array
        //BuildingInfo newBuildingInfo = new BuildingInfo(location, buildingSprite, raceID, type); // BuildingInfo might need adjustment to include type
    }
}
