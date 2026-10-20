# Data Contract: Map Generation & Race Progression

This document defines the formal boundary and data interchange contract between **Map Generator** (`map-generator/`) and **Race Progression** (`race-progression/`).

---

## 1. Principles of Isolation

1. **Independent Subsystems:**
   - `map-generator/` is responsible solely for procedural geography, elevation, biomes, rivers, territories, and natural resources. It has **no knowledge of races, characters, buildings, or population**.
   - `race-progression/` is responsible for societal simulation (races, characters, jobs, food, housing, expansion, diplomacy). It **does not generate geography**; it only consumes maps.

2. **No Direct Code Dependencies:**
   - Neither subsystem references or imports code from the other.
   - Map Generator is written in **GDScript** (`generator/*.gd`).
   - Race Progression core simulation is written in **C# .NET 8** (`Core/`, `Races/`).

3. **Data Contract as the Single Source of Truth:**
   - The two subsystems communicate solely via the **`godot-2d-map` (version 5)** data contract.
   - Any modifications made to `map-generator` (algorithms, generation speed, noise, biomes, island generation, UI) **will not break** `race-progression` as long as the generated output conforms to this schema.

---

## 2. JSON Schema: `godot-2d-map` (Version 5)

Output format serialized by `map-generator/generator/serializer.gd` and deserialized by `race-progression/Core/Json.cs`:

```jsonc
{
  "format": "godot-2d-map",
  "version": 5,                         // 2 added waterBodies (optional when reading; version-1 files have none); 3 added Snow; 4 added snow (cover); 5 added features
  "mapName": "Galathia",
  "worldSize": 100,
  "seed": 42,
  "blockTypeNames": [
    "Nothing", "Water", "Shallowwater", "Deepwater", "Land", "Mountain",
    "Highland", "Hill", "Peak", "Sand", "Lowland", "DryLand", "Swamp", "Swamplowland", "Snow"
  ],                                    // Snow (14, version 3): snow-covered mountain round the peaks of Mountain-biome territories
  "blockTypes": [ [3, 3, ...], ... ],   // blockTypes[x][y] = index into blockTypeNames (x: 0..worldSize-1, y: 0..worldSize-1)
  "territories": [ Territory, ... ],
  "ocean": Area,
  "rivers": [ Area, ... ],
  "riverBlocks": [ RiverBlock, ... ],   // Sparse list of river tiles
  "forests": [],                        // Optional generic areas
  "waterBodies": [ WaterBody, ... ],    // Every body of water and its type (version 2+)
  "snow": [[x, y], ...],                // Snow cover (version 4+, optional when reading): Land, Hill or Highland tiles under snow; they keep their type
  "features": [ Feature, ... ],         // Named landforms (version 5+, optional when reading): canyons, ...
  "resources": ResourceList             // All resources distributed across the world
}
```

### Coordinate System
- Coordinates are `[x, y]` integers.
- `(0, 0)` is at the **bottom-left** with `y` pointing upwards (consistent across data models).
- Tile rendering engines flip `y` for Godot TileMapLayer rendering: cell `(x, worldSize - 1 - y)`.

### Supporting Data Structures

#### Area
```jsonc
{
  "name": "Lake Mirror",
  "x": 12,
  "y": 40,
  "number": -1,
  "blocks": [[12, 40], [13, 40]],
  "keyLocations": [{ "x": 12, "y": 40, "name": "Ironheart Peak" }]
}
```


#### WaterBody (version 2+)
```jsonc
{
  "name": "Crystal Lagoon",
  "type": "Lagoon",              // "Ocean" | "Pond" | "Lagoon" | "Inland Sea" | "Lake"
  "x": 7,
  "y": 25,
  "size": 16,                    // number of tiles
  "deepest": "Shallowwater",     // deepest block type in the body (a blockTypeNames entry)
  "blocks": [[7, 25], [8, 25]]   // every tile; each water tile is in exactly one body
}
```
Type rules (in order): Ocean touches the map edge; Pond is enclosed and ≤ 8 tiles; Lagoon is
enclosed, ≤ 40 tiles, has no deep water and is ≤ 2 land tiles from the ocean; Inland Sea is
enclosed, ≥ 150 tiles and has deep water; anything else is a Lake. See
`map-generator/docs/JSON_FORMAT.md`.
#### Feature (version 5+)
```jsonc
{
  "id": 0,                       // index in features
  "type": "Canyon",              // "Canyon" | "Valley" | "Gorge" | "Mountain Pass" | "Sea Cliff" (more to come: `map-generator/docs/MAP_FEATURES_PLAN.md`)
  "name": "Redwall Canyon",      // unique on the map
  "territory": 3,                // territory holding most of its tiles
  "x": 41, "y": 17,              // label point, one of its tiles
  "blocks": [[41, 17], ...],     // every tile of the feature (a tile's feature name comes from here)
  "keyLocations": []             // named points in it
}
```
A tile is in at most one feature of each type. Canyon blocks are the canyon floor (Sand) and
the open tile at each mouth; Valley blocks are the tiles a river cut down (one or two levels
lower, never below lowland); Gorge blocks are a gorge's floor (two levels below its walls); Mountain Pass blocks are the
lowest route over the high ground between two territories, its one key location `Crossing` (the
route's highest tile); Sea Cliff blocks are hill-or-higher land tiles on the sea shore (not lakes or
ponds), one feature per touching run. See `map-generator/docs/JSON_FORMAT.md`.

#### Territory
```jsonc
{
  "id": 0,
  "name": "Territory 0",
  "biome": "Temperate",          // "Temperate" | "Desert" | "Swamp" | "Mountain" | "Plains" | "Island"
  "center": [78, 10],
  "blocks": [[x, y], ...],      // Every tile belonging to this territory
  "peaks": [{ "x": 75, "y": 12, "name": "Peak Name" }],
  "mountainRanges": [Area],
  "lakes": [Area],
  "landConnections": [1, 2],    // IDs of adjacent territories reachable by land
  "borders": [Area],            // Border tiles grouped by neighbour ID
  "coast": Area,                // Coastal land tiles
  "rivers": [RiverBlock],       // River blocks inside this territory
  "resources": ResourceList     // Resources inside this territory
}
```

#### RiverBlock
```jsonc
{
  "x": 40,
  "y": 51,
  "riverNumber": 0,
  "internalRiverNumber": 3,
  "previousDirection": "up",     // "none" | "right" | "left" | "up" | "down"
  "nextDirection": "left",
  "firstMergeDirection": "none",
  "secondMergeDirection": "none"
}
```

#### ResourceList
```jsonc
{
  "mainFood": [],
  "bonusFood": [[x, y, amount], ...],
  "mainWood": [...],
  "bonusWood": [...],
  "mainOre": [...],
  "bonusOre": [...],
  "luxuryResource": [...]
}
```

---

## 3. How Changes Are Verified

- **If modifying `map-generator`**:
  Run tests: `godot --headless --path map-generator -s res://tests/run_tests.gd`
  Ensure `test_serializer.gd` passes (lossless round-trip & schema validation).

- **If modifying `race-progression`**:
  Run tests: `dotnet test race-progression/Tests`
  Ensure `WorldImportTests.cs` passes (verifies parsing of `godot-2d-map` JSON).
