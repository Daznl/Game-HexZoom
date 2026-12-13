extends SceneTree
## Opens a world on its saved history (nothing is replayed) and takes pictures of the small hexes in use, on levels 2 to 4, flat and tilted.
##   godot --path godot -s tests/work_shots.gd -- --world COPY.json --out FOLDER [--size 1600x900] [--only NAME,NAME]
## Give it a copy of a world and its histories folder. Needs a display.

const USES := ["", "farm", "camp", "logging", "mine", "quarry", "pasture", "fishing"]

var main: Control


func _initialize() -> void:
	main = (load("res://main.tscn") as PackedScene).instantiate()
	root.add_child(main)
	_play()


func _args(name: String, fallback: String) -> String:
	var arguments := OS.get_cmdline_user_args()
	var at := arguments.find(name)
	return arguments[at + 1] if at >= 0 and at + 1 < arguments.size() else fallback


func _play() -> void:
	var out := _args("--out", OS.get_user_data_dir())
	var wanted := _args("--size", "1600x900").split("x")
	DisplayServer.window_set_size(Vector2i(int(wanted[0]), int(wanted[1])))
	DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
	DirAccess.make_dir_recursive_absolute(out)
	for i in 8: await process_frame
	while not main.loaded: await process_frame
	var sim: RefCounted = main.sim
	while not sim.HasSnapshot or sim.StateCode == 1: await process_frame
	sim.Paused = true
	main._spinning = false
	for i in 30: await process_frame
	print("year %d: %d people, %d settlements" % [sim.Year, sim.People, sim.SettlementCount])
	var places := _places(sim)
	var only: PackedStringArray = _args("--only", "").split(",", false)
	# name, level, how big that level's hexes are, tilt, turn, place
	var views := []
	for use in range(1, 8):
		views.append(["l4-%s-flat" % USES[use], 4, 130.0, 0.0, 0.0, USES[use]])
		views.append(["l4-%s-tilt" % USES[use], 4, 130.0, 1.05, 0.7, USES[use]])
	views.append_array([
		["l4-city-flat", 4, 75.0, 0.0, 0.0, "city"], ["l4-city-tilt", 4, 75.0, 1.05, 0.9, "city"],
		["l4-mixed-flat", 4, 80.0, 0.0, 0.0, "mixed"], ["l4-mixed-tilt", 4, 80.0, 1.05, 2.4, "mixed"],
		["l4-wide-tilt", 4, 34.0, 0.9, 0.3, "city"],
		["l3-city-flat", 3, 90.0, 0.0, 0.0, "city"], ["l3-city-tilt", 3, 90.0, 1.0, 0.9, "city"],
		["l3-wide-flat", 3, 32.0, 0.0, 0.0, "city"], ["l3-wide-tilt", 3, 32.0, 0.9, 0.3, "city"],
		["l2-flat", 2, 60.0, 0.0, 0.0, "city"], ["l2-tilt", 2, 60.0, 0.9, 0.5, "city"],
	])
	for view: Array in views:
		if not only.is_empty() and not view[0] in only: continue
		if not places.has(view[5]):
			print("%s: nowhere in this history" % view[0])
			continue
		await _take(view, places[view[5]], out)
	main.queue_free()
	await process_frame
	quit()


## Small hexes to look at: for each use one among many of the same, one by the biggest settlement, and one with the most kinds round it.
func _places(sim: RefCounted) -> Dictionary:
	var pixels: PackedByteArray = sim.FolkPixels()
	var row: int = sim.FolkRows()[2] + sim.FolkHeight / 2
	var planet: Planet = main.world.planet
	var tiles := {}
	var hexes := [0, 0, 0, 0, 0, 0, 0, 0]
	for n in planet.count(3):
		var at := (row * 2048 + n) * 4
		var bits := pixels[at] | pixels[at + 1] << 8 | pixels[at + 2] << 16
		if bits == 0: continue
		var uses := []
		for k in 7:
			var use := bits >> 3 * k & 7
			uses.append(use)
			hexes[use] += 1
		tiles[n] = uses
	print("region hexes in use: %d; small hexes by use: %s" % [tiles.size(),
		", ".join(range(1, 8).map(func(u: int) -> String: return "%s %d" % [USES[u], hexes[u]]))])
	var places := {}
	var best := [0, 0, 0, 0, 0, 0, 0, 0]
	var most := 0
	for n: int in tiles:
		var uses: Array = tiles[n]
		var here := planet.position_of(Vector2i(n, 3))
		var near := [0, 0, 0, 0, 0, 0, 0, 0]
		for side in 6:
			var beside := planet.at(3, here + Vector2.from_angle(side * PI / 3.0) / main.ROOT7 / main.ROOT7)
			for u: int in tiles.get(beside.x, []): near[u] += 1
		var kinds := {}
		for k in 7:
			var u: int = uses[k]
			if u == 0: continue
			kinds[u] = true
			near[u] += 0
			var score: int = uses.count(u) * 20 + near[u] + 1
			if score > best[u]:
				best[u] = score
				places[USES[u]] = Vector2i(n * 7 + k, 4)
		var variety: int = kinds.size() * 100 + near.reduce(func(a: int, b: int) -> int: return a + b, 0) - near[0]
		if variety > most:
			most = variety
			places["mixed"] = Vector2i(n * 7, 4)
	var city := -1
	var score := -1
	for t: Dictionary in sim.Towns():
		var s: int = t["size"] * 1000000 + t["people"]
		if s > score:
			score = s
			city = t["tile"]
	if city >= 0: places["city"] = Vector2i(city * 7, 4)
	return places


func _take(view: Array, small: Vector2i, out: String) -> void:
	var planet: Planet = main.world.planet
	var level: int = view[1]
	var hex := small
	if level == 3: hex = Vector2i(small.x / 7, 3)
	elif level == 2: hex = Vector2i(small.x / 49, 2)
	main.level = level
	main._target_tilt = view[3]
	main.tilt = view[3]
	main._target_turn = view[4]
	main.turn = view[4]
	main.px = float(view[2]) * planet.ball * pow(main.ROOT7, level - 1)
	main._target_px = main.px
	var spot := planet.position_of(hex)
	main.bring(Vector3(spot.x, spot.y, main.top_of(hex)), main.size / 2.0)
	main._mouse_over = false
	for i in 5: await process_frame
	var started := Time.get_ticks_usec()
	for i in 40: await process_frame
	var ms := (Time.get_ticks_usec() - started) / 40000.0
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("%s/%s.png" % [out, view[0]])
	print("%s: %.1f ms a frame  (%d samples, hex %d)" % [view[0], ms, main._material.get_shader_parameter("samples") if main._material.get_shader_parameter("samples") != null else 4, small.x])
