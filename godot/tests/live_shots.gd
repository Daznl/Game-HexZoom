extends SceneTree
## Runs a history in the real game and takes pictures of it at chosen years, on every level, flat and tilted, and says how long frames take.
##   godot --path godot -s tests/live_shots.gd -- --world COPY.json --out FOLDER [--years 10,50,100,150] [--size 1600x900] [--only 1,3]
## --only limits the pictures to those view numbers (see VIEWS, counting from 1). Needs a display. Give it a copy of a world.

var main: Control
var sim: RefCounted
var out := ""

# name, level, how big that level's hexes are (0: the whole planet), tilt, turn, where: "big" the biggest settlement, "bridge" a road crossing a river, "cluster" a middle of many
const VIEWS := [
	["l1-flat", 1, 0.0, 0.0, 0.0, "big"],
	["l1-tilt", 1, 0.0, 0.8, 0.5, "big"],
	["l2-flat", 2, 0.0, 0.0, 0.0, "big"],
	["l2-tilt", 2, 0.0, 0.8, 0.5, "big"],
	["l2-near-flat", 2, 22.0, 0.0, 0.0, "cluster"],
	["l2-near-tilt", 2, 22.0, 1.0, 0.7, "cluster"],
	["l3-flat", 3, 55.0, 0.0, 0.0, "big"],
	["l3-tilt", 3, 55.0, 1.1, 0.9, "big"],
	["l3-wide", 3, 16.0, 0.9, 0.3, "cluster"],
	["l3-bridge", 3, 120.0, 0.0, 0.0, "bridge"],
	["l3-bridge-tilt", 3, 120.0, 1.0, 0.6, "bridge"],
	["l4-flat", 4, 70.0, 0.0, 0.0, "big"],
	["l4-tilt", 4, 70.0, 1.1, 0.9, "big"],
	["l3-bridge-close", 3, 420.0, 0.0, 0.0, "bridge"],
	["l3-camp", 3, 260.0, 0.0, 0.0, "camp"], # the smallest settlement that has a river in its hex
	["l3-camp-tilt", 3, 260.0, 1.0, 0.8, "camp"],
	# the settlement with the highest ground beside it, looked at from four sides: from one of them that ground is in front of it
	["l3-behind-a", 3, 130.0, 1.25, 0.0, "hill"],
	["l3-behind-b", 3, 130.0, 1.25, 1.57, "hill"],
	["l3-behind-c", 3, 130.0, 1.25, 3.14, "hill"],
	["l3-behind-d", 3, 130.0, 1.25, 4.71, "hill"],
	# a seventh number: how far round the ball from the middle of the screen the place is, in radians (past 1.57 it's on the far side)
	["l2-limb", 2, 0.0, 0.0, 0.0, "big", 1.35],
	["l2-farside", 2, 0.0, 0.0, 0.0, "big", 2.8],
]


func _initialize() -> void:
	main = (load("res://main.tscn") as PackedScene).instantiate()
	root.add_child(main)
	_play()


func _args(name: String, fallback: String) -> String:
	var arguments := OS.get_cmdline_user_args()
	var at := arguments.find(name)
	return arguments[at + 1] if at >= 0 and at + 1 < arguments.size() else fallback


func _play() -> void:
	var arguments := OS.get_cmdline_user_args()
	out = _args("--out", OS.get_user_data_dir())
	if "--size" in arguments:
		var wanted := _args("--size", "1600x900").split("x")
		DisplayServer.window_set_size(Vector2i(int(wanted[0]), int(wanted[1])))
	DirAccess.make_dir_recursive_absolute(out)
	for i in 8: await process_frame
	while not main.loaded: await process_frame
	main._spinning = false
	sim = main.sim
	var years := _args("--years", "10,50,100,150").split(",")
	var only: PackedStringArray = _args("--only", "").split(",") if "--only" in arguments else PackedStringArray()
	main._start_history(1)
	while sim.StateCode == 1: await process_frame
	for year_text in years:
		var year := int(year_text)
		sim.SpeedIndex = 3
		sim.PauseAtYear(year)
		sim.Paused = false
		while sim.Day < year * 360 and sim.StateCode == 2: await process_frame
		if sim.StateCode != 2:
			print("the history stopped: ", sim.Status)
			break
		for i in 12: await process_frame # the snapshot reaches the shader
		print("--- year %d: %d people, %d settlements" % [sim.Year, sim.People, sim.SettlementCount])
		var places := _places()
		for i in VIEWS.size():
			if not only.is_empty() and not str(i + 1) in only: continue
			await _take(VIEWS[i], places, year)
	main.queue_free()
	await process_frame
	quit()


## Where to look: the biggest settlement, the middle of a crowd of them, and a road crossing a river.
func _places() -> Dictionary:
	var towns: Array = sim.Towns()
	var big := -1
	var score := -1
	for t: Dictionary in towns:
		var s: int = t["size"] * 1000000 + t["people"]
		if t["capital"]: s += 1
		if s > score:
			score = s
			big = t["tile"]
	# the settlement with the most others within a few hexes
	var cluster := big
	var most := -1
	var planet: Planet = main.world.planet
	for t: Dictionary in towns:
		var count := 0
		var here := planet.position_of(Vector2i(t["tile"], 3))
		for o: Dictionary in towns:
			if planet.way(here, planet.position_of(Vector2i(o["tile"], 3))).length() < 3.0: count += 1
		if count > most:
			most = count
			cluster = t["tile"]
	var bridge := -1
	var roads: PackedByteArray = sim.RoadMap()
	var rivers: PackedByteArray = main.world.rivers[3]
	var best := 1000000.0
	var anchor := planet.position_of(Vector2i(big, 3))
	for n in roads.size():
		if roads[n] & 0x7E != 0 and rivers[n] & 63 != 0:
			var d := planet.way(anchor, planet.position_of(Vector2i(n, 3))).length()
			if d < best:
				best = d
				bridge = n
	var camp := big
	var smallest := 99
	for t: Dictionary in towns:
		if rivers[t["tile"]] & 63 != 0 and t["size"] < smallest:
			smallest = t["size"]
			camp = t["tile"]
	var hill := big
	var rise := -1.0
	for t: Dictionary in towns:
		var here := planet.position_of(Vector2i(t["tile"], 3))
		for side in 6:
			var beside := planet.at(3, here + Vector2.from_angle(side * PI / 3.0) / main.ROOT7 / main.ROOT7)
			var up: float = main.top_of(beside) - main.top_of(Vector2i(t["tile"], 3))
			if up > rise:
				rise = up
				hill = t["tile"]
	return {"hill": hill, "big": big, "cluster": cluster, "bridge": bridge if bridge >= 0 else big, "camp": camp}


func _take(view: Array, places: Dictionary, year: int) -> void:
	var planet: Planet = main.world.planet
	var tile: int = places[view[5]]
	var level: int = view[1]
	var hex := Vector2i(tile, 3)
	if level == 4: hex = Vector2i(tile * 7, 4)
	elif level == 2: hex = Vector2i(tile / 7, 2)
	elif level == 1: hex = Vector2i(tile / 49, 1)
	main.level = level
	main._target_tilt = view[3]
	main.tilt = view[3]
	main._target_turn = view[4]
	main.turn = view[4]
	main.px = float(view[2]) * planet.ball * pow(main.ROOT7, level - 1) if float(view[2]) > 0.0 else main._whole_planet_px()
	main._target_px = main.px
	var spot := planet.position_of(hex)
	main.bring(Vector3(spot.x, spot.y, main.top_of(hex)), main.size / 2.0)
	if view.size() > 6: main.cam = planet.way(Vector2.ZERO, spot - Vector2(0.0, float(view[6]) * planet.ball))
	main._mouse_over = false
	for i in 4: await process_frame
	var started := Time.get_ticks_usec()
	for i in 30: await process_frame
	var ms := (Time.get_ticks_usec() - started) / 30000.0
	await RenderingServer.frame_post_draw
	var path := "%s/y%03d-%s.png" % [out, year, view[0]]
	root.get_texture().get_image().save_png(path)
	print("%s: %.1f ms a frame  (%s at tile %d)" % [view[0], ms, view[5], tile])
