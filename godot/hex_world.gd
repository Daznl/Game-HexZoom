class_name HexWorld
## A world file shared with the hexzoom command: a seed, a radius and a list of edits, and everything the game draws from it.
## The planet comes from the .NET version, dotnet/HexZoom.Core, through WorldBridge.cs. With --source old on the command line
## it comes from the GDScript copy instead (hex_world_old.gd and world_map.gd), so the two can be compared until that copy goes.
## Hexes are Vector2i(number, level), as in Planet. Arrays of lands and tops are by level - 1; the generator's are by level.

const BIOMES: Array[String] = ["Mountain", "Plains", "Desert", "Water", "Forest", "Swamp"]
const ALTITUDES: Array[String] = ["Low", "Middle", "High"]
const HIGH_LOW: Array[String] = ["Low", "High"]
const LANDS: Array[String] = ["DeepWater", "Water", "ShallowWater", "Sand", "Dunes", "LowLand", "Land", "Hill",
	"HighLand", "Mountain", "Peak", "IceCap", "Forest", "Swamp", "Jungle", "Tundra"]
const RESOURCES: Array[String] = ["None", "Marble", "Salt", "Coal", "Iron", "Tin", "Copper", "Oil", "Silver", "Gold", "Gems"]
const WATERS: Array[String] = ["None", "Ocean", "Lake", "DryLake"]
const OCEAN := 1
const LAKE := 2
const DRY_LAKE := 3
const NEW_RADIUS := 30

var path: String
var data: Dictionary # the file as last read: Seed, Radius, Levels, Edits
var planet: Planet # the maths of where hexes are, for the screen. Stores nothing per hex.
var source := "new" # "new" for the .NET planet, "old" for the GDScript copy
var lands: Array[PackedByteArray] = [] # for each level - 1, the land of every hex by number, after edits
var tops: Array[PackedInt32Array] = [] # and how many metres above the sea its top is
var tallest := PackedInt32Array() # each level's highest and lowest tops, by level - 1
var lowest := PackedInt32Array()
var roofs := PackedInt32Array() # the highest top in and around each level 2 hex, for the shader to skip empty air
# What the generator made, by level (index 0 is empty). Edits don't change these.
var rivers: Array[PackedByteArray] = [] # bits 0-5: the sides a river runs through; bits 6-7: how big it is
var flows: Array[PackedByteArray] = [] # how much water it carries
var outlets: Array[PackedByteArray] = [] # which of its sides the water leaves through
var resources: Array[PackedByteArray] = []
var shores: Array[PackedByteArray] = []
var generation := 0 # goes up each time a new planet is made, but not for edits
var build_ms := 0 # how long the last new planet took to make
var changed := false # what the last start_reload() found: see busy()

var _bridge: RefCounted # WorldBridge, for the new source
var _old: OldHexWorld # for the old one
var _thread: Thread


func _init() -> void:
	var arguments := OS.get_cmdline_user_args()
	var at := arguments.find("--source")
	if at >= 0 and at + 1 < arguments.size(): source = arguments[at + 1]
	if "--source=old" in arguments: source = "old"
	if source == "old": _old = OldHexWorld.new()
	else:
		source = "new"
		_bridge = load("res://WorldBridge.cs").new()


# ---- Loading and saving ----

## Reads the file again if it has changed. Returns true if it had. A new seed, radius or number of levels makes a new planet.
func reload() -> bool:
	if _old:
		_old.path = path
		var before := _old.map
		var started := Time.get_ticks_msec()
		if not _old.reload(): return false
		if _old.map != before:
			build_ms = Time.get_ticks_msec() - started
			generation += 1
		_take_old(_old.map != before or rivers.is_empty())
		return true
	_bridge.Path = path
	var before: int = _bridge.Generation
	if not _bridge.Reload(): return false
	_take_new(_bridge.Generation != before)
	return true


## Starts reload() on another thread, so the screen doesn't freeze while a new planet is made. Until busy() is false,
## nothing else of this may be used. Then changed says whether anything had.
func start_reload() -> void:
	if _thread: return
	changed = false
	_thread = Thread.new()
	_thread.start(func() -> void: changed = reload())


## True while start_reload() is still working.
func busy() -> bool:
	if _thread and not _thread.is_alive():
		_thread.wait_to_finish()
		_thread = null
	return _thread != null


## True if the file isn't what was last read or written. Quick: it only looks at the file's digest.
func file_changed() -> bool:
	if _old: return FileAccess.file_exists(path) and FileAccess.get_md5(path) not in ["", _old._digest]
	_bridge.Path = path
	return _bridge.FileChanged()


## Writes a new world with a random seed, without making it yet: reload() or start_reload() does that.
func create(random_seed: int) -> bool:
	var file := FileAccess.open(path, FileAccess.WRITE)
	if file == null: return false
	file.store_string(JSON.stringify({"Seed": random_seed, "Radius": NEW_RADIUS, "Levels": 4, "Edits": {}}, "  ", false))
	file.close()
	return true


func edit_at(address: String) -> Dictionary:
	return data["Edits"].get(address, {})


## Replaces a hex's edit and saves. An empty edit removes it. Only what's inside it is worked out again.
func set_edit(address: String, edit: Dictionary) -> bool:
	if _old:
		var saved := _old.set_edit(address, edit)
		_take_old(false)
		return saved
	var before: int = _bridge.Generation
	var saved: bool = _bridge.SetEdit(address, edit)
	_take_new(_bridge.Generation != before)
	return saved


## Works out everything again from the edits. Only for tests: set_edit's shortcut must give the same.
func update_all() -> void:
	if _old:
		_old._fill_all()
		_take_old(false)
		return
	_bridge.UpdateAll()
	_take_new(false)


## Takes everything from the bridge, a whole level at a time. The generator's arrays only for a new planet.
func _take_new(fresh: bool) -> void:
	data = _bridge.Data
	var levels: int = _bridge.Levels
	if fresh:
		planet = Planet.new(_bridge.Radius, levels)
		build_ms = _bridge.BuildMilliseconds
		generation += 1
		for list: Array in [rivers, flows, outlets, resources, shores]:
			list.clear()
			list.append(PackedByteArray())
		for level in range(1, levels + 1):
			rivers.append(_bridge.RiversOn(level))
			flows.append(_bridge.FlowsOn(level))
			outlets.append(_bridge.OutletsOn(level))
			resources.append(_bridge.ResourcesOn(level))
			shores.append(_bridge.ShoresOn(level))
	lands.clear()
	tops.clear()
	for level in range(1, levels + 1):
		lands.append(_bridge.LandsOn(level))
		tops.append(_bridge.TopsOn(level))
	tallest = _bridge.Tallest()
	lowest = _bridge.Lowest()
	roofs = _bridge.Roofs()


## The old source's arrays are shared, not copied.
func _take_old(fresh: bool) -> void:
	data = _old.data
	planet = _old.planet
	lands = _old.lands
	tops = _old.tops
	tallest = _old.tallest
	lowest = _old.lowest
	roofs = _old.roofs
	if fresh:
		rivers = _old.map.rivers
		flows = _old.map.flows
		outlets = _old.map.outlets
		resources = _old.map.resources
		shores = _old.map.shores


# ---- One hex ----

## {"biome", "altitude", "high_low", "land"} for a hex, as numbers, with -1 for none. Outside biome, altitude and high/low
## edits, the biome and altitude come from the generated land and there's no high/low.
func terrain(address: String) -> Dictionary:
	var hex := planet.find(address)
	if _old:
		var state := _old.terrain(address)
		return {"biome": state[1], "altitude": state[2], "high_low": state[3], "land": state[6]}
	return _bridge.TerrainOf(hex.y, hex.x)


## What the generator worked out for a hex: {"height", "surface", "water", "temperature", "rain", "sides", "size",
## "resource", "shore"}. See the Ground struct in the .NET version. Edits only change the height and water, where they show another land.
func ground(hex: Vector2i) -> Dictionary:
	return _old.ground(hex) if _old else _bridge.GroundOf(hex.y, hex.x)
