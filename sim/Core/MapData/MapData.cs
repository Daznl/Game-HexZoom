using System.Collections.Generic;

// Shared map data: the world format that race progression imports (world1.json).
// Nothing in here may depend on the Races assembly or on Godot.
public static class MapData
{
    public enum Direction
    {
        NoDirection, right, left, up, down,
    };

    public enum Blocktype
    {
        Nothing, Water, Shallowwater, Deepwater, Land, Mountain, Highland,
        Hill, Peak, Sand, Lowland, DryLand, Swamp, Swamplowland,
        Snow,  // contract version 3: high snow round Mountain-biome peaks
    }

    public class Block
    {
        // Unity's per-block Sprite lives in the Godot renderer now, so this class stays engine-free.
        public GenericCoordinate Coordinate { get; set; }
        public Blocktype blockType { get; set; }
        public bool isOcean { get; set; }
        public int ocean { get; set; }
        public bool isRiver { get; set; }
        // Snow lies on this land, hill or highland (contract version 4); the ground keeps its type.
        public bool isSnowCovered { get; set; }
        // Map features on this tile (contract version 5), at most one of each type; null when none.
        public List<MapFeature> features;

        /// <summary>The feature of this type on this tile (MapFeature.Canyon, ...), or null.</summary>
        public MapFeature Feature(string type)
        {
            if (features == null) return null;
            foreach (var f in features)
                if (f.type == type) return f;
            return null;
        }

        public RiverBlockData river;
        // Rivers on the planet (not set on the square maps, whose rivers are just isRiver): the sides of the tile the
        // river crosses (bit d for side d), how big it is (0 a stream, 1 a river, 2 a big river, 3 a great river; -1 unknown),
        // and how much water it carries (Hex Zoom's flow code). isRiver is true from size 1 up.
        public int riverSides;
        public int riverSize = -1;
        public int riverFlow;
        // What the water or the shore holds to fish, when the map says (a planet's); -1 gives the old fixed amounts.
        public int fishStock = -1;
        // The wild animals living here, one bit a species (see Animals); none on the square maps.
        public int animals;
        // The climate, when the map says (a planet's): warmth in tenths of a degree and rain in mm a year (-1: not known).
        public int temperature;
        public int rain = -1;
        public bool isLake { get; set; }
        public int Lake { get; set; }
        public bool isTerritory { get; set; }
        public int territory { get; set; }
        public bool isMountainRange { get; set; }
        public int mountainRange { get; set; }
        public bool isCoast { get; set; }
        public bool hasFood { get; set; }
        public bool hasBonusFood { get; set; }
        public bool hasWood { get; set; }
        public bool hasBonusWood { get; set; }
        public bool hasMainOre { get; set; }
        public bool hasBonusOre { get; set; }
        public bool hasLuxuryResource { get; set; }
        // Gold and silver: precious metals, apart from stone (decisions 261-265).
        public bool hasPrecious { get; set; }
        public int[] resourcesAmount;

        public Block()
        {
            resourcesAmount = new int[8]; // the last is gold and silver

            // Default values for boolean properties
            isOcean = false;
            isRiver = false;
            isLake = false;
            isTerritory = false;
            isMountainRange = false;
            isCoast = false;
            hasFood = false;
            hasBonusFood = false;
            hasWood = false;
            hasBonusWood = false;
            hasMainOre = false;
            hasBonusOre = false;
            hasLuxuryResource = false;
            hasPrecious = false;

            // Default values for integer properties
            ocean = -1; // Assuming -1 indicates no ocean
            territory = -1;
            Lake = -1;
            mountainRange = -1;
        }
    }
    public class ResourceList
    {
        public List<CoordinateWithAmount> mainFood;
        public List<CoordinateWithAmount> bonusFood;
        public List<CoordinateWithAmount> mainWood;
        public List<CoordinateWithAmount> bonusWood;
        public List<CoordinateWithAmount> mainOre;
        public List<CoordinateWithAmount> bonusOre;
        public List<CoordinateWithAmount> luxuryResource;

        public ResourceList()
        {
            mainFood = new List<CoordinateWithAmount>();
            bonusFood = new List<CoordinateWithAmount>();
            mainWood = new List<CoordinateWithAmount>();
            bonusWood = new List<CoordinateWithAmount>();
            mainOre = new List<CoordinateWithAmount>();
            bonusOre = new List<CoordinateWithAmount>();
            luxuryResource = new List<CoordinateWithAmount>();
        }
    }

    public class Resources
    {
        public int food;
        public int bonusFood;
        public int mainWood;
        public int bonusWood;
        public int mainOre;
        public int bonusOre;
        public int luxuryResource;
    }
    public class GenericCoordinate : System.IEquatable<GenericCoordinate>
    {
        public int x;
        public int y;
        public GenericCoordinate(int xVal = 0, int yVal = 0)
        {
            x = xVal;
            y = yVal;
        }

        public bool Equals(GenericCoordinate other)
        {
            if (ReferenceEquals(null, other)) return false;
            if (ReferenceEquals(this, other)) return true;
            return x == other.x && y == other.y;
        }

        public override bool Equals(object obj)
        {
            if (ReferenceEquals(null, obj)) return false;
            if (ReferenceEquals(this, obj)) return true;
            if (obj.GetType() != this.GetType()) return false;
            return Equals((GenericCoordinate)obj);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (x * 397) ^ y;
            }
        }
    }

    public class CoordinateWithAmount
    {
        public int x;
        public int y;
        public int amount;
        public CoordinateWithAmount(int xVal = 0, int yVal = 0, int amountvalue = 0)
        {
            x = xVal;
            y = yVal;
            amount = amountvalue;
        }
    }

    public class GenericLocation
    {
        public int x;
        public int y;
        public string name;

        public GenericLocation(int xVal = 0, int yVal = 0, string nameVal = "")
        {
            x = xVal;
            y = yVal;
            name = nameVal;
        }
    }

    public class GenericArea
    {
        public int x;
        public int y;
        public string name;
        public int number;
        public List<GenericCoordinate> blocks;
        public List<GenericLocation> keyLocations;

        public GenericArea(int xVal = 0, int yVal = 0, string nameVal = "")
        {
            x = xVal;
            y = yVal;
            name = nameVal;
            blocks = new List<GenericCoordinate>();
            keyLocations = new List<GenericLocation>();
        }
    }

    [System.Serializable]
    public struct RiverBlockData
    {
        public int x;
        public int y;
        public bool isRiver;
        public int riverNumber;
        public int internalRiverNumber;
        public Direction previousRiverDirection;
        public Direction nextRiverDirection;
        public Direction firstMergeDirection;
        public Direction secondMergeDirection;
    }

    public class Territory
    {
        public string name;
        public int id;
        public GenericCoordinate center;
        public string biome;
        public List<GenericCoordinate> blocks;
        public List<GenericLocation> peaks;
        public List<GenericArea> mountainRanges;
        public List<GenericArea> lakes;
        public List<int> landConnections;
        public List<GenericArea> borders;
        public GenericArea coast;
        public List<RiverBlockData> rivers;
        public ResourceList TerritoryResources;

        public Territory(GenericCoordinate centerVal, int intid, string continentName, string biomeVal = "Temperate")
        {
            name = continentName;
            landConnections = new List<int>();
            id = intid; 
            center = centerVal;
            biome = biomeVal;
            blocks = new List<GenericCoordinate>();
            peaks = new List<GenericLocation>();
            mountainRanges = new List<GenericArea>();
            lakes = new List<GenericArea>();
            coast = new GenericArea();
            rivers = new List<RiverBlockData>();
            TerritoryResources = new ResourceList();
            borders = new List<GenericArea>();
        }
    }

    /// <summary>
    /// One connected body of water from the map generator (godot-2d-map version 2+).
    /// type is "Ocean", "Pond", "Lagoon", "Inland Sea" or "Lake".
    /// </summary>
    public class WaterBody
    {
        public string name = "";
        public string type = "";
        public int x;
        public int y;
        public string deepest = "";
        public List<GenericCoordinate> blocks = new List<GenericCoordinate>();
    }

    /// <summary>A named landform (canyon, ...) over the terrain (contract version 5).
    /// Its blocks are every tile it covers.</summary>
    public class MapFeature
    {
        public const string Canyon = "Canyon";
        public const string Valley = "Valley";
        public const string Gorge = "Gorge";
        public const string MountainPass = "Mountain Pass";
        public const string SeaCliff = "Sea Cliff";

        public int id;
        public string type = "";
        public string name = "";
        public int territory = -1;
        public int x;
        public int y;
        public List<GenericCoordinate> blocks = new List<GenericCoordinate>();
        public List<GenericLocation> keyLocations = new List<GenericLocation>();
    }

    public class World
    {
        public string mapName;
        public int worldSize;
        public int generationSeed;
        public Blocktype[,] worldBlockTypesArray;
        public List<Territory> territory;
        public GenericArea ocean;
        public List<GenericArea> rivers;
        public RiverBlockData[,] riverBlockDataArray;
        public List<GenericArea> forests;
        public List<GenericCoordinate> forestBlocks;
        public ResourceList worldResources;
        // Every body of water and its type; empty for maps older than godot-2d-map version 2.
        public List<WaterBody> waterBodies = new List<WaterBody>();
        // Snow cover per tile (version 4); null for older maps.
        public bool[,] snowCover;
        // Named landforms (version 5); empty for older maps. features[i].id == i.
        public List<MapFeature> features = new List<MapFeature>();

        /// <summary>The water body containing tile (x, y), or null.</summary>
        public WaterBody FindWaterBody(int x, int y)
        {
            if (waterBodies == null) return null;
            foreach (var body in waterBodies)
            {
                if (body.blocks == null) continue;
                foreach (var b in body.blocks)
                {
                    if (b.x == x && b.y == y) return body;
                }
            }
            return null;
        }

        public World(int size)
        {
            //mapName = FunctionsScript.GetRandomLineFromTextFile("TextFile/RaceNames");
            worldSize = size;
            worldBlockTypesArray = new Blocktype[size, size];
            territory = new List<Territory>();
            ocean = new GenericArea();
            rivers = new List<GenericArea>();
            riverBlockDataArray = new RiverBlockData[size, size];
            forests = new List<GenericArea>();
            forestBlocks = new List<GenericCoordinate>();
            worldResources = new ResourceList();
        }

        public List<Territory> GetContinents()
        {
            return territory;
        }

        public void SetBlockTypes(Blocktype[,] blockTypes)
        {
            for (int i = 0; i < blockTypes.GetLength(0); i++)
            {
                for (int j = 0; j < blockTypes.GetLength(1); j++)
                {
                    worldBlockTypesArray[i, j] = blockTypes[i, j];
                }
            }
        }
    }
}
