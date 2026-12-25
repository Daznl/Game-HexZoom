using RaceProgression.Compat;

// Unity: a ScriptableObject asset (BlockScriptables/RaceBuildings/SpawnPoint.asset) holding building
// sprites. Now it holds sprite keys; the Godot renderer maps each key to a texture
// ("SpawnPoint" -> Sprites/RaceSprites/Spawn.png, as the asset referenced).
public class BuildingSprites
{
    public string spawnPointSprite = "SpawnPoint"; // Add more sprites as needed
    // public string otherBuildingSprite; // Example of how to add more sprites
}
