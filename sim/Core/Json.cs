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

    // What the world list shows (name, size, seed, territory count), read by streaming through the
    // file: a world is tens of megabytes, and parsing every one whole made the list (and each
    // delete, which refreshed it) take seconds. A "godot-2d-map" file has these fields near the
    // start, so reading stops after the territories; a legacy save is read to the end. Null if
    // the file isn't a world.
    public static SavedWorldInfo ReadWorldSummary(string file)
    {
        using var reader = new JsonTextReader(new StreamReader(file));
        if (!reader.Read() || reader.TokenType != JsonToken.StartObject) return null;
        string mapName = null;
        int worldSize = 0, seed = 0, territoryCount = 0;
        bool isWorld = false, haveTerritories = false;
        while (reader.Read() && reader.TokenType == JsonToken.PropertyName)
        {
            string property = (string)reader.Value;
            reader.Read();
            switch (property)
            {
                case "mapName":
                    mapName = reader.Value?.ToString();
                    break;
                case "worldSize":
                    worldSize = Convert.ToInt32(reader.Value);
                    break;
                case "seed":
                    seed = Convert.ToInt32(reader.Value);
                    break;
                case "territories":
                    if (reader.TokenType == JsonToken.StartArray) territoryCount = CountItems(reader);
                    else reader.Skip();
                    haveTerritories = true;
                    break;
                case "World":
                    isWorld = true;
                    if (reader.TokenType == JsonToken.StartObject && !haveTerritories) territoryCount = LegacyTerritoryCount(reader);
                    else reader.Skip();
                    break;
                case "blockTypes":
                    isWorld = true;
                    reader.Skip();
                    break;
                default:
                    reader.Skip();
                    break;
            }
            if (haveTerritories && mapName != null && worldSize > 0) break;
        }
        if (worldSize <= 0 && !isWorld) return null;
        return new SavedWorldInfo
        {
            Name = mapName ?? Path.GetFileNameWithoutExtension(file),
            FilePath = file,
            WorldSize = worldSize,
            TerritoryCount = territoryCount,
            Seed = seed,
            LastModified = File.GetLastWriteTime(file),
            IsBundled = false
        };
    }

    // The number of items in the array the reader is at the start of; leaves it at the array's end.
    private static int CountItems(JsonTextReader reader)
    {
        int count = 0;
        while (reader.Read() && reader.TokenType != JsonToken.EndArray)
        {
            count++;
            reader.Skip();
        }
        return count;
    }

    // A legacy save's World.territory count; leaves the reader at the end of World.
    private static int LegacyTerritoryCount(JsonTextReader reader)
    {
        int count = 0;
        while (reader.Read() && reader.TokenType == JsonToken.PropertyName)
        {
            string property = (string)reader.Value;
            reader.Read();
            if (property == "territory" && reader.TokenType == JsonToken.StartArray) count = CountItems(reader);
            else reader.Skip();
        }
        return count;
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
                    SavedWorldInfo info = ReadWorldSummary(file);
                    if (info != null) result.Add(info);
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

        MapData.World world = null;
        var token = JToken.Parse(jsonData);
        if (token is JObject obj)
        {
            // Detect format: godot-2d-map (new format)
            if (obj["format"]?.ToString() == "godot-2d-map" || (obj["World"] == null && obj["blockTypes"] != null))
            {
                world = ParseGodot2DMap(obj);
            }
            // Legacy Unity save: {"World": { ... }}
            else if (obj["World"] is JObject)
            {
                var container = JsonConvert.DeserializeObject<SaveDataContainer>(jsonData);
                world = container?.World;
            }
        }

        if (world == null)
        {
            // Default fallback
            var fallbackContainer = JsonConvert.DeserializeObject<SaveDataContainer>(jsonData);
            world = fallbackContainer?.World;
        }

        if (world != null)
        {
            ScrubRiversOnWater(world);
            CleanRiverBlockConnections(world);
        }

        return world;
    }

    private static void ScrubRiversOnWater(MapData.World world)
    {
        if (world.worldBlockTypesArray == null) return;
        int size = world.worldSize;

        if (world.riverBlockDataArray != null)
        {
            for (int x = 0; x < size; x++)
            {
                for (int y = 0; y < size; y++)
                {
                    Blocktype bt = world.worldBlockTypesArray[x, y];
                    if (bt == Blocktype.Water || bt == Blocktype.Shallowwater || bt == Blocktype.Deepwater)
                    {
                        world.riverBlockDataArray[x, y] = default(RiverBlockData);
                    }
                }
            }
        }

        if (world.territory != null)
        {
            foreach (var t in world.territory)
            {
                if (t.rivers != null)
                {
                    t.rivers.RemoveAll(r =>
                    {
                        if (r.x < 0 || r.x >= size || r.y < 0 || r.y >= size) return false;
                        Blocktype bt = world.worldBlockTypesArray[r.x, r.y];
                        return bt == Blocktype.Water || bt == Blocktype.Shallowwater || bt == Blocktype.Deepwater;
                    });
                }
            }
        }
    }

    private static void CleanRiverBlockConnections(MapData.World world)
    {
        if (world.worldBlockTypesArray == null || world.riverBlockDataArray == null) return;
        int size = world.worldSize;

        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                RiverBlockData rb = world.riverBlockDataArray[x, y];
                if (!rb.isRiver) continue;

                bool IsWaterOrOutOfBounds(int nx, int ny)
                {
                    if (nx < 0 || nx >= size || ny < 0 || ny >= size) return true;
                    Blocktype bt = world.worldBlockTypesArray[nx, ny];
                    return bt == Blocktype.Water || bt == Blocktype.Shallowwater || bt == Blocktype.Deepwater;
                }

                (int nx, int ny) Step(int cx, int cy, Direction d) => d switch
                {
                    Direction.right => (cx + 1, cy),
                    Direction.left => (cx - 1, cy),
                    Direction.up => (cx, cy + 1),
                    Direction.down => (cx, cy - 1),
                    _ => (cx, cy)
                };

                // Merge directions cannot point to water or outside bounds
                if (rb.firstMergeDirection != Direction.NoDirection)
                {
                    var (mx, my) = Step(x, y, rb.firstMergeDirection);
                    if (IsWaterOrOutOfBounds(mx, my))
                    {
                        rb.firstMergeDirection = Direction.NoDirection;
                    }
                }

                if (rb.secondMergeDirection != Direction.NoDirection)
                {
                    var (m2x, m2y) = Step(x, y, rb.secondMergeDirection);
                    if (IsWaterOrOutOfBounds(m2x, m2y))
                    {
                        rb.secondMergeDirection = Direction.NoDirection;
                    }
                }

                // If first merge is NoDirection but second merge is present, promote second to first
                if (rb.firstMergeDirection == Direction.NoDirection && rb.secondMergeDirection != Direction.NoDirection)
                {
                    rb.firstMergeDirection = rb.secondMergeDirection;
                    rb.secondMergeDirection = Direction.NoDirection;
                }

                // Collect unique non-NoDirection directions
                var dirs = new List<Direction>(4);
                void AddDir(Direction d)
                {
                    if (d != Direction.NoDirection && !dirs.Contains(d))
                        dirs.Add(d);
                }
                AddDir(rb.previousRiverDirection);
                AddDir(rb.nextRiverDirection);
                AddDir(rb.firstMergeDirection);
                AddDir(rb.secondMergeDirection);

                if (dirs.Count <= 2)
                {
                    rb.firstMergeDirection = Direction.NoDirection;
                    rb.secondMergeDirection = Direction.NoDirection;
                    if (dirs.Count == 2)
                    {
                        if (rb.previousRiverDirection == Direction.NoDirection)
                        {
                            rb.previousRiverDirection = dirs[0] == rb.nextRiverDirection ? dirs[1] : dirs[0];
                        }
                        else if (rb.nextRiverDirection == Direction.NoDirection)
                        {
                            rb.nextRiverDirection = dirs[0] == rb.previousRiverDirection ? dirs[1] : dirs[0];
                        }
                    }
                }

                world.riverBlockDataArray[x, y] = rb;
            }
        }

        if (world.territory != null)
        {
            foreach (var t in world.territory)
            {
                if (t.rivers != null)
                {
                    for (int i = 0; i < t.rivers.Count; i++)
                    {
                        var tr = t.rivers[i];
                        if (tr.x >= 0 && tr.x < size && tr.y >= 0 && tr.y < size)
                        {
                            t.rivers[i] = world.riverBlockDataArray[tr.x, tr.y];
                        }
                    }
                }
            }
        }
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
                    Blocktype bt = world.worldBlockTypesArray != null ? world.worldBlockTypesArray[x, y] : Blocktype.Nothing;
                    if (bt != Blocktype.Water && bt != Blocktype.Shallowwater && bt != Blocktype.Deepwater)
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
        }

        // forests
        world.forests = ParseAreaList(root["forests"] as JArray);
        world.forestBlocks = new List<GenericCoordinate>();

        // snow (version 4+): tiles of land, hill or highland under snow cover
        if (root["snow"] is JArray snow)
        {
            world.snowCover = new bool[worldSize, worldSize];
            foreach (var p in snow)
            {
                int x = p[0]?.Value<int>() ?? -1;
                int y = p[1]?.Value<int>() ?? -1;
                if (x >= 0 && x < worldSize && y >= 0 && y < worldSize) world.snowCover[x, y] = true;
            }
        }

        // features (version 5+): named landforms, each with every tile it covers
        world.features = new List<MapData.MapFeature>();
        if (root["features"] is JArray features)
        {
            foreach (var fToken in features)
            {
                world.features.Add(new MapData.MapFeature
                {
                    id = world.features.Count,
                    type = fToken["type"]?.ToString() ?? "",
                    name = fToken["name"]?.ToString() ?? "",
                    territory = fToken["territory"]?.Value<int>() ?? -1,
                    x = fToken["x"]?.Value<int>() ?? 0,
                    y = fToken["y"]?.Value<int>() ?? 0,
                    blocks = ParseCoordinateList(fToken["blocks"] as JArray),
                    keyLocations = ParseLocationList(fToken["keyLocations"] as JArray),
                });
            }
        }

        // waterBodies (version 2+): every body of water and its type
        world.waterBodies = new List<MapData.WaterBody>();
        if (root["waterBodies"] is JArray waterBodies)
        {
            foreach (var wbToken in waterBodies)
            {
                world.waterBodies.Add(new MapData.WaterBody
                {
                    name = wbToken["name"]?.ToString() ?? "",
                    type = wbToken["type"]?.ToString() ?? "",
                    x = wbToken["x"]?.Value<int>() ?? 0,
                    y = wbToken["y"]?.Value<int>() ?? 0,
                    deepest = wbToken["deepest"]?.ToString() ?? "",
                    blocks = ParseCoordinateList(wbToken["blocks"] as JArray),
                });
            }
        }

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
                        int rx = rToken["x"]?.Value<int>() ?? 0;
                        int ry = rToken["y"]?.Value<int>() ?? 0;
                        Blocktype rbt = (rx >= 0 && rx < worldSize && ry >= 0 && ry < worldSize && world.worldBlockTypesArray != null)
                            ? world.worldBlockTypesArray[rx, ry]
                            : Blocktype.Nothing;
                        if (rbt != Blocktype.Water && rbt != Blocktype.Shallowwater && rbt != Blocktype.Deepwater)
                        {
                            territory.rivers.Add(new RiverBlockData
                            {
                                x = rx,
                                y = ry,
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
