using System;
using System.Collections.Generic;
using RaceProgression.Compat;
using static MapData;

// Holds the currently imported world (LoadWorld + LoadMap) and the building overlay.
// Race progression reads the imported world from here.
// Port of the Unity GameManager minus its rendering references: instead of calling the
// renderer / minimap / TMP text directly, it raises events that the Godot layer handles.
public class GameManager
{
    public Json json;
    public BlockArrayCreator blockArrayCreator;

    //Details of map
    public Dictionary<GenericCoordinate, Block> globalMap;
    // What is left on each worked tile (wood, ore, game, fish, soil; see TileStock).
    public LandStocks Land { get; private set; } = new LandStocks();
    // The world's books: every unit of stuff that enters or leaves what the world holds.
    public WorldLedger Ledger { get; private set; } = new WorldLedger();
    public int mapSize;
    public string mapName;
    public int numberOfTerritories;
    public float percentageOfLand;
    public int numberOfRivers;
    public int numberOfMountainRanges;

    // Most recently created instance (Unity used a scene singleton).
    public static GameManager Instance { get; private set; }

    // The loaded world
    public MapData.World LoadedWorld { get; private set; }
    public Block[,] gameMapBlocks;

    public BuildingInfo[,] mapBuildings;
    // The roads leaving each tile, one bit per MapData.Direction (see RoadBit); 0 is no road.
    public byte[,] roadLinks;

    public static byte RoadBit(MapData.Direction direction) => (byte)(1 << (int)direction);

    // Raised after LoadMap has built gameMapBlocks/globalMap (Unity: RenderMap + GenerateFullMapImage + GenerateMiniMap).
    public event Action MapLoaded;
    // Raised whenever the building overlay changes (Unity: UpdateBuildingOverlay + UpdateMiniMap).
    public event Action BuildingOverlayChanged;
    // Raised with the map information text (Unity rich-text markup) after LoadWorld.
    public event Action<string> MapInformationChanged;

    public string MapInformationText { get; private set; } = "";

    public class BuildingInfo
    {
        public Vector2Int Coordinates;
        // Sprite key (see BuildingSprites); the renderer maps it to a texture. Null means nothing is drawn.
        public string BuildingSprite;
        public int OwnerID;
        public BuildingType Type; // Add building type
        // A settlement's name and tier, e.g. "Ashmere (village)"; null for other markers.
        public string Name;
        // A settlement's buildings other than houses, e.g. "Smithy x2, Temple"; null for none.
        public string Buildings;
        // Why the settlement was founded there (Town.FoundingStory); null for none.
        public string Founded;
        // Its purse and income, e.g. "1,240 (+18 a month)"; null for none.
        public string Wealth;

        public BuildingInfo(Vector2Int coordinates, string buildingSprite, int ownerID, BuildingType type)
        {
            Coordinates = coordinates;
            BuildingSprite = buildingSprite;
            OwnerID = ownerID;
            Type = type;
        }
    }

    public GameManager(Json json, BlockArrayCreator blockArrayCreator)
    {
        this.json = json;
        this.blockArrayCreator = blockArrayCreator;
        Instance = this;
    }

    public void InitialiseBuildingArray()
    {
        mapBuildings = new BuildingInfo[mapSize, mapSize];
        roadLinks = new byte[mapSize, mapSize];
    }

    // Raised when the land itself changes (a forest cleared): the map redraws its resources.
    public event Action LandChanged;
    public void UpdateLand() => LandChanged?.Invoke();

    public void UpdateBuildingOverlay()
    {
        BuildingOverlayChanged?.Invoke();
    }

    public void LoadMap()
    {
        // Setup the game with the loaded world

        Debug.Log("Setting up game/CreateBlockArray");
        gameMapBlocks = blockArrayCreator.CreateBlockArray(LoadedWorld);

        InitialiseGlobalMap();

        Debug.Log("Setting up game/RenderMap");
        MapLoaded?.Invoke();
    }

    public void LoadWorld()
    {
        LoadWorld("world1");
    }

    public void LoadWorld(string worldName)
    {
        LoadedWorld = json.LoadGameData(worldName);
        if (LoadedWorld != null)
        {
            UpdateMapInformation(LoadedWorld);
            SetLoadedWorld(LoadedWorld);
        }
    }

    public void LoadWorld(MapData.World world)
    {
        if (world != null)
        {
            LoadedWorld = world;
            UpdateMapInformation(LoadedWorld);
            SetLoadedWorld(LoadedWorld);
        }
    }

    public void UpdateMapInformation(World world)
    {
        mapSize = world.worldSize;
        mapName = world.mapName;
        numberOfTerritories = world.territory.Count;



        DisplayMapInformation();
    }

    public void InitialiseGlobalMap()
    {
        Debug.Log("Initialise GlobalMap");
        int totalBlocks = gameMapBlocks.GetLength(0) * gameMapBlocks.GetLength(1);
        globalMap = new Dictionary<GenericCoordinate, Block>(totalBlocks);
        Land = new LandStocks();
        Ledger = new WorldLedger();
        for (int x = 0; x < gameMapBlocks.GetLength(0); x++)
        {
            for (int y = 0; y < gameMapBlocks.GetLength(1); y++)
            {
                var block = gameMapBlocks[x, y];
                globalMap.Add(block.Coordinate, block);
            }
        }
    }

    public void SetLoadedWorld(MapData.World world)
    {
        LoadedWorld = world;
    }

    public void DisplayMapInformation()
    {
        string mapInfo = $"<b><size=+2>{mapName}</size></b>\n" +  // Make map name bold and slightly larger
                         $"World size: {mapSize}x{mapSize}\n" +
                         $"Number of Territories: {numberOfTerritories}";

        MapInformationText = mapInfo;
        MapInformationChanged?.Invoke(mapInfo);
    }
}
