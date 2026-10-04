using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using RaceProgression.Compat;
using static MapData;

// Loads (and saves) world files. Supports both the new "godot-2d-map" format and legacy Unity saves.
// Unity read <persistentDataPath>/<name>.json; here the host sets SaveDirectory (Godot: user://)
// and, optionally, FallbackLoader to supply a bundled copy of the world when the save directory doesn't have one yet.
public class Json
{
    public class SaveDataContainer
    {
        public MapData.World World;
    }

    // Absolute directory that holds <fileName>.json.
    public string SaveDirectory { get; set; }

    // Returns the JSON text for a file name (without extension), or null if unavailable.
    public Func<string, string> FallbackLoader { get; set; }

    public Json(string saveDirectory)
    {
        SaveDirectory = saveDirectory;
    }

    public class SavedWorldInfo
    {
        public string Name { get; set; }
        public string FilePath { get; set; }
        public int WorldSize { get; set; }
        public int TerritoryCount { get; set; }
        public int Seed { get; set; }
        public DateTime LastModified { get; set; }
        public bool IsBundled { get; set; }
    }

    public class SimulationSaveInfo
    {
        public string WorldName { get; set; }
        public string WorldFilePath { get; set; }
        public int Year { get; set; }
        public int Month { get; set; }
        public int Day { get; set; }
        public string SavedDate { get; set; }
        public List<RaceSaveSummary> Races { get; set; } = new List<RaceSaveSummary>();
    }

    public class RaceSaveSummary
    {
        public string RaceName { get; set; }
        public int Population { get; set; }
        public int Houses { get; set; }
        public int Towns { get; set; }
        public float Food { get; set; }
        public float Wood { get; set; }
        public float Ore { get; set; }
    }

    public string GetSavePath(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return SaveDirectory;
        if (Path.IsPathRooted(fileName))
        {
            return fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? fileName : fileName + ".json";
        }
        string withExt = fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? fileName : fileName + ".json";
        return Path.Combine(SaveDirectory, withExt);
    }

    public void SaveGameData(MapData.World world, string fileName)
    {
        try
        {
            SaveDataContainer container = new SaveDataContainer { World = world };
            var settings = new JsonSerializerSettings { ReferenceLoopHandling = ReferenceLoopHandling.Ignore };

            string savePath = GetSavePath(fileName);

            // Ensure the directory exists
            Directory.CreateDirectory(Path.GetDirectoryName(savePath));

            string jsonData = JsonConvert.SerializeObject(container, settings);
            File.WriteAllText(savePath, jsonData);
        }
        catch (Exception ex)
        {
            Debug.LogError("Error saving game data: " + ex.Message);
        }
    }

    public void SaveSimulationState(SimulationSaveInfo saveInfo, string saveFileName)
    {
        try
        {
            string savesDir = Path.Combine(SaveDirectory, "saves");
            Directory.CreateDirectory(savesDir);
            string savePath = Path.Combine(savesDir, saveFileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? saveFileName : saveFileName + ".json");
            string json = JsonConvert.SerializeObject(saveInfo, Formatting.Indented);
            File.WriteAllText(savePath, json);
            Debug.Log($"Simulation saved to: {savePath}");
        }
        catch (Exception ex)
        {
            Debug.LogError("Error saving simulation state: " + ex.Message);
        }
    }

    public MapData.World LoadGameData(string fileName)
    {
        try
        {
            string loadPath = GetSavePath(fileName);
            string jsonData = null;

            if (File.Exists(loadPath))
            {
                jsonData = File.ReadAllText(loadPath);
            }
            else
            {
                // Check in worlds/ subfolder
                string cleanName = Path.GetFileName(fileName);
                string inWorlds = Path.Combine(SaveDirectory, "worlds", cleanName.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? cleanName : cleanName + ".json");
                if (File.Exists(inWorlds))
                {
                    loadPath = inWorlds;
                    jsonData = File.ReadAllText(loadPath);
                }
                else if (FallbackLoader != null)
                {
                    string fallbackKey = Path.GetFileNameWithoutExtension(fileName);
                    jsonData = FallbackLoader(fallbackKey);
                    if (jsonData != null)
                    {
                        Debug.Log($"No {loadPath}; using the bundled {fallbackKey}.json");
                    }
                }
            }

            if (jsonData == null)
            {
                Debug.LogError("File not found: " + loadPath);
                return null;
            }

            return ParseWorldJson(jsonData);
        }
        catch (Exception ex)
        {
            Debug.LogError("Error loading game data: " + ex.Message);
            return null;
        }
    }

    public List<SavedWorldInfo> ListSavedWorlds(string extraDirectory = null)
    {
        var result = new List<SavedWorldInfo>();
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void ScanDirectory(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return;
            foreach (string file in Directory.GetFiles(dir, "*.json"))
            {
                if (seenPaths.Contains(file)) continue;
                seenPaths.Add(file);
                try
                {
                    string text = File.ReadAllText(file);
                    var token = JToken.Parse(text);
                    if (token is JObject obj)
                    {
                        string mapName = obj["mapName"]?.ToString() ?? Path.GetFileNameWithoutExtension(file);
                        int worldSize = obj["worldSize"]?.Value<int>() ?? 0;
                        int seed = obj["seed"]?.Value<int>() ?? 0;
                        int territoryCount = (obj["territories"] as JArray)?.Count ?? (obj["World"]?["territory"] as JArray)?.Count ?? 0;

                        if (worldSize > 0 || obj["World"] != null || obj["blockTypes"] != null)
                        {
                            result.Add(new SavedWorldInfo
                            {
                                Name = mapName,
                                FilePath = file,
                                WorldSize = worldSize,
                                TerritoryCount = territoryCount,
                                Seed = seed,
                                LastModified = File.GetLastWriteTime(file),
                                IsBundled = false
                            });
                        }
                    }
                }
                catch { }
            }
        }

        // 1. Check user://worlds/
        ScanDirectory(Path.Combine(SaveDirectory, "worlds"));

        // 2. Check user:// root
        ScanDirectory(SaveDirectory);

        // 3. Check extra directory (e.g. map-generator/out/)
        if (!string.IsNullOrWhiteSpace(extraDirectory))
        {
            ScanDirectory(extraDirectory);
        }

        // 4. Ensure bundled world1 is included
        if (FallbackLoader != null && !result.Any(w => w.Name == "Galathia" || Path.GetFileNameWithoutExtension(w.FilePath).Equals("world1", StringComparison.OrdinalIgnoreCase)))
        {
            result.Insert(0, new SavedWorldInfo
            {
                Name = "Galathia (Bundled)",
                FilePath = "world1",
                WorldSize = 100,
                TerritoryCount = 5,
                Seed = 42,
                LastModified = DateTime.MinValue,
                IsBundled = true
            });
        }

        return result;
    }

    public static MapData.World ParseWorldJson(string jsonData)
    {
        if (string.IsNullOrWhiteSpace(jsonData))
        {
            Debug.LogError("JSON data is empty");
            return null;
        }

        var token = JToken.Parse(jsonData);
        if (token is JObject obj)
        {
            // Detect format: godot-2d-map (new format)
            if (obj["format"]?.ToString() == "godot-2d-map" || (obj["World"] == null && obj["blockTypes"] != null))
            {
                return ParseGodot2DMap(obj);
            }

            // Legacy Unity save: {"World": { ... }}
            if (obj["World"] is JObject)
            {
                var container = JsonConvert.DeserializeObject<SaveDataContainer>(jsonData);
                return container?.World;
            }
        }

        // Default fallback
        var fallbackContainer = JsonConvert.DeserializeObject<SaveDataContainer>(jsonData);
        return fallbackContainer?.World;
    }

    private static MapData.World ParseGodot2DMap(JObject root)
    {
        int worldSize = root["worldSize"]?.Value<int>() ?? 0;
        var world = new MapData.World(worldSize)
        {
            mapName = root["mapName"]?.ToString() ?? "Unknown",
            generationSeed = root["seed"]?.Value<int>() ?? 0
        };

        // blockTypes (blockTypes[x][y])
        if (root["blockTypes"] is JArray columns)
        {
            for (int x = 0; x < Math.Min(worldSize, columns.Count); x++)
            {
                if (columns[x] is JArray col)
                {
                    for (int y = 0; y < Math.Min(worldSize, col.Count); y++)
                    {
                        world.worldBlockTypesArray[x, y] = (Blocktype)col[y].Value<int>();
                    }
                }
            }
        }

        // ocean
        world.ocean = ParseArea(root["ocean"]);

        // rivers (list of GenericArea)
        world.rivers = ParseAreaList(root["rivers"] as JArray);

        // riverBlocks (sparse list of RiverBlock structs) -> populate riverBlockDataArray
        world.riverBlockDataArray = new RiverBlockData[worldSize, worldSize];
        if (root["riverBlocks"] is JArray riverBlocks)
        {
            foreach (var rbToken in riverBlocks)
            {
                int x = rbToken["x"]?.Value<int>() ?? 0;
                int y = rbToken["y"]?.Value<int>() ?? 0;
                if (x >= 0 && x < worldSize && y >= 0 && y < worldSize)
                {
                    world.riverBlockDataArray[x, y] = new RiverBlockData
                    {
                        x = x,
                        y = y,
                        isRiver = true,
                        riverNumber = rbToken["riverNumber"]?.Value<int>() ?? -1,
                        internalRiverNumber = rbToken["internalRiverNumber"]?.Value<int>() ?? 0,
                        previousRiverDirection = ParseDirection(rbToken["previousDirection"] ?? rbToken["previousRiverDirection"]),
                        nextRiverDirection = ParseDirection(rbToken["nextDirection"] ?? rbToken["nextRiverDirection"]),
                        firstMergeDirection = ParseDirection(rbToken["firstMergeDirection"]),
                        secondMergeDirection = ParseDirection(rbToken["secondMergeDirection"])
                    };
                }
            }
        }

        // forests
        world.forests = ParseAreaList(root["forests"] as JArray);
        world.forestBlocks = new List<GenericCoordinate>();

        // worldResources
        world.worldResources = ParseResourceList(root["resources"] ?? root["worldResources"]);

        // territories
        world.territory = new List<Territory>();
        if (root["territories"] is JArray territories)
        {
            foreach (var tToken in territories)
            {
                int id = tToken["id"]?.Value<int>() ?? 0;
                string name = tToken["name"]?.ToString() ?? $"Territory {id}";
                string biome = tToken["biome"]?.ToString() ?? "Temperate";
                GenericCoordinate center = ParseCoordinate(tToken["center"]);

                var territory = new Territory(center, id, name, biome)
                {
                    blocks = ParseCoordinateList(tToken["blocks"] as JArray),
                    peaks = ParseLocationList(tToken["peaks"] as JArray),
                    mountainRanges = ParseAreaList(tToken["mountainRanges"] as JArray),
                    lakes = ParseAreaList(tToken["lakes"] as JArray),
                    borders = ParseAreaList(tToken["borders"] as JArray),
                    coast = ParseArea(tToken["coast"]),
                    TerritoryResources = ParseResourceList(tToken["resources"] ?? tToken["TerritoryResources"])
                };

                if (tToken["landConnections"] is JArray conns)
                {
                    foreach (var c in conns)
                    {
                        territory.landConnections.Add(c.Value<int>());
                    }
                }

                if (tToken["rivers"] is JArray tRivers)
                {
                    foreach (var rToken in tRivers)
                    {
                        territory.rivers.Add(new RiverBlockData
                        {
                            x = rToken["x"]?.Value<int>() ?? 0,
                            y = rToken["y"]?.Value<int>() ?? 0,
                            isRiver = true,
                            riverNumber = rToken["riverNumber"]?.Value<int>() ?? -1,
                            internalRiverNumber = rToken["internalRiverNumber"]?.Value<int>() ?? 0,
                            previousRiverDirection = ParseDirection(rToken["previousDirection"] ?? rToken["previousRiverDirection"]),
                            nextRiverDirection = ParseDirection(rToken["nextDirection"] ?? rToken["nextRiverDirection"]),
                            firstMergeDirection = ParseDirection(rToken["firstMergeDirection"]),
                            secondMergeDirection = ParseDirection(rToken["secondMergeDirection"])
                        });
                    }
                }

                world.territory.Add(territory);
            }
        }

        return world;
    }

    public static GenericCoordinate ParseCoordinate(JToken token)
    {
        if (token is JArray arr && arr.Count >= 2)
        {
            return new GenericCoordinate(arr[0].Value<int>(), arr[1].Value<int>());
        }
        if (token is JObject obj)
        {
            return new GenericCoordinate(obj["x"]?.Value<int>() ?? 0, obj["y"]?.Value<int>() ?? 0);
        }
        return new GenericCoordinate(0, 0);
    }

    public static List<GenericCoordinate> ParseCoordinateList(JArray arr)
    {
        var list = new List<GenericCoordinate>();
        if (arr == null) return list;
        foreach (var item in arr)
        {
            list.Add(ParseCoordinate(item));
        }
        return list;
    }

    public static GenericLocation ParseLocation(JToken token)
    {
        if (token == null) return new GenericLocation();
        return new GenericLocation(
            token["x"]?.Value<int>() ?? 0,
            token["y"]?.Value<int>() ?? 0,
            token["name"]?.ToString() ?? ""
        );
    }

    public static List<GenericLocation> ParseLocationList(JArray arr)
    {
        var list = new List<GenericLocation>();
        if (arr == null) return list;
        foreach (var item in arr)
        {
            list.Add(ParseLocation(item));
        }
        return list;
    }

    public static GenericArea ParseArea(JToken token)
    {
        if (token == null || !token.HasValues) return new GenericArea();
        var area = new GenericArea(
            token["x"]?.Value<int>() ?? 0,
            token["y"]?.Value<int>() ?? 0,
            token["name"]?.ToString() ?? ""
        )
        {
            number = token["number"]?.Value<int>() ?? -1,
            blocks = ParseCoordinateList(token["blocks"] as JArray),
            keyLocations = ParseLocationList(token["keyLocations"] as JArray)
        };
        return area;
    }

    public static List<GenericArea> ParseAreaList(JArray arr)
    {
        var list = new List<GenericArea>();
        if (arr == null) return list;
        foreach (var item in arr)
        {
            list.Add(ParseArea(item));
        }
        return list;
    }

    public static CoordinateWithAmount ParseCoordinateWithAmount(JToken token)
    {
        if (token is JArray arr && arr.Count >= 3)
        {
            return new CoordinateWithAmount(arr[0].Value<int>(), arr[1].Value<int>(), arr[2].Value<int>());
        }
        if (token is JObject obj)
        {
            return new CoordinateWithAmount(obj["x"]?.Value<int>() ?? 0, obj["y"]?.Value<int>() ?? 0, obj["amount"]?.Value<int>() ?? 0);
        }
        return new CoordinateWithAmount(0, 0, 0);
    }

    public static List<CoordinateWithAmount> ParseResourceCategory(JArray arr)
    {
        var list = new List<CoordinateWithAmount>();
        if (arr == null) return list;
        foreach (var item in arr)
        {
            list.Add(ParseCoordinateWithAmount(item));
        }
        return list;
    }

    public static ResourceList ParseResourceList(JToken token)
    {
        var rl = new ResourceList();
        if (token == null) return rl;
        rl.mainFood = ParseResourceCategory(token["mainFood"] as JArray);
        rl.bonusFood = ParseResourceCategory(token["bonusFood"] as JArray);
        rl.mainWood = ParseResourceCategory(token["mainWood"] as JArray);
        rl.bonusWood = ParseResourceCategory(token["bonusWood"] as JArray);
        rl.mainOre = ParseResourceCategory(token["mainOre"] as JArray);
        rl.bonusOre = ParseResourceCategory(token["bonusOre"] as JArray);
        rl.luxuryResource = ParseResourceCategory(token["luxuryResource"] as JArray);
        return rl;
    }

    public static Direction ParseDirection(JToken token)
    {
        if (token == null) return Direction.NoDirection;
        if (token.Type == JTokenType.Integer)
        {
            int val = token.Value<int>();
            return Enum.IsDefined(typeof(Direction), val) ? (Direction)val : Direction.NoDirection;
        }
        string s = token.ToString();
        if (int.TryParse(s, out int intVal))
        {
            return Enum.IsDefined(typeof(Direction), intVal) ? (Direction)intVal : Direction.NoDirection;
        }
        switch (s.ToLowerInvariant())
        {
            case "right": return Direction.right;
            case "left": return Direction.left;
            case "up": return Direction.up;
            case "down": return Direction.down;
            default: return Direction.NoDirection;
        }
    }
}
