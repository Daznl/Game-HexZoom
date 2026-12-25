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
    // The shape of the map (sim/Core/Grid): every question of where tiles are and how they join.
    // Null until LoadMap.
    public IGrid Grid { get; private set; }
    public TileLayer<Block> gameMapBlocks;

    public TileLayer<BuildingInfo> mapBuildings;
    // The roads leaving each tile, one bit per side (see RoadBit); 0 is no road.
    public TileLayer<byte> roadLinks;
    // Metres above sea level by tile number, on a planet (null on a square map): what a road pays to climb. From the planet, so not saved.
    public int[] heights;
    // The planet's small hexes (null on a square map), and the roads as laid over them: for each small hex with a road, a
    // bit for each side it leaves by (bit d for side d). roadLinks says the same tile by tile.
    public SmallGround small;
    public System.Collections.Generic.Dictionary<int, byte> smallRoads = new System.Collections.Generic.Dictionary<int, byte>();

    // Footpaths as they lie in the land, by the link walked (see Ways); smallTrails is the same as sides of small hexes.
    public System.Collections.Generic.Dictionary<int, Trail> trails = new System.Collections.Generic.Dictionary<int, Trail>();
    public System.Collections.Generic.Dictionary<int, byte> smallTrails = new System.Collections.Generic.Dictionary<int, byte>();
    public System.Collections.Generic.Dictionary<int, int> trailNodes = new System.Collections.Generic.Dictionary<int, int>();
    // Years of neglect of each step of road that has any.
    public System.Collections.Generic.Dictionary<int, int> roadIdle = new System.Collections.Generic.Dictionary<int, int>();

    public static byte RoadBit(MapData.Direction direction) => (byte)(1 << (int)direction);
    // The bit for a grid side: side s is Direction s + 1, so the bits are as they were on the square map.
    public static byte RoadBit(int side) => (byte)(1 << (side + 1));

    // How much food a tile's land gives, against a flat field of the square map (1 there). A planet sets it below 1 because a worker's
    // reach of 3 steps covers 37 hexes where the square map's covers 25 (PlanetTuning.FarmYieldPercent). Read by Terrain.Fertility.
    public float FertilityScale = 1f;

    // The block at (x, y); null where there is no such place or no map.
    public Block BlockAt(int x, int y)
    {
        Block block = null;
        globalMap?.TryGetValue(new GenericCoordinate(x, y), out block);
        return block;
    }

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
        mapBuildings = new TileLayer<BuildingInfo>(Grid);
        roadLinks = new TileLayer<byte>(Grid);
        smallRoads = new System.Collections.Generic.Dictionary<int, byte>();
        trails = new System.Collections.Generic.Dictionary<int, Trail>();
        smallTrails = new System.Collections.Generic.Dictionary<int, byte>();
        trailNodes = new System.Collections.Generic.Dictionary<int, int>();
        roadIdle = new System.Collections.Generic.Dictionary<int, int>();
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
        // The world file is a square map (godot-2d-map): the square grid it describes.
        Block[,] blocks = blockArrayCreator.CreateBlockArray(LoadedWorld);
        Grid = new SquareGrid(blocks.GetLength(0), blocks.GetLength(1));
        gameMapBlocks = new TileLayer<Block>(Grid);
        foreach (Block block in blocks) gameMapBlocks[block.Coordinate.x, block.Coordinate.y] = block;

        InitialiseGlobalMap();

        Debug.Log("Setting up game/RenderMap");
        MapLoaded?.Invoke();
    }

    // Loads a world that isn't a square map file: the grid it is on and a block for every tile. The world holds
    // what the map says of whole regions (territories, water bodies); its square arrays are empty. This is how a
    // planet comes in (sim/Planet).
    public void LoadMap(MapData.World world, IGrid grid, TileLayer<Block> blocks)
    {
        LoadedWorld = world;
        UpdateMapInformation(world);
        Grid = grid;
        gameMapBlocks = blocks;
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
        globalMap = new Dictionary<GenericCoordinate, Block>(gameMapBlocks.Count);
        Land = new LandStocks();
        Ledger = new WorldLedger();
        // In tile number order (column by column on the square map, as before).
        for (int i = 0; i < gameMapBlocks.Count; i++)
        {
            var block = gameMapBlocks[i];
            globalMap.Add(block.Coordinate, block);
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
