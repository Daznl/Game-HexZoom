extends SceneTree
## Opens a world on its saved history (nothing is replayed) and takes pictures of the small hexes in use, on levels 2 to 4, flat and tilted.
##   godot --path godot -s tests/work_shots.gd -- --world COPY.json --out FOLDER [--size 1600x900] [--only NAME,NAME]
##     [--year 5,15,40,100] [--picture-set towns] [--id ID]
## --year takes the pictures at each of those years (files start y005-...), from saves made first with
##   hexzoom history --world COPY.json --years 100 --pictures no --save "COPY.histories/Seed 1.hxz" --save-at 5,15,40,100
## --picture-set towns shoots the three most different settlements in place of the usual views, and towns.png puts them side by side.
## --id ID sends the pictures to ../HexZoomWorld/real-ID-pictures when there is no --out.
## Give it a copy of a world and its histories folder. Needs a display (tools/hidden.ps1 gives it one that isn't shown).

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
	var fallback := OS.get_user_data_dir()
	if _args("--id", "") != "":
		fallback = ProjectSettings.globalize_path("res://").path_join("../../HexZoomWorld/real-%s-pictures" % _args("--id", "")).simplify_path()
	var out := _args("--out", fallback)
	var wanted := _args("--size", "1600x900").split("x")
	DisplayServer.window_set_size(Vector2i(int(wanted[0]), int(wanted[1])))
	DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
	DirAccess.make_dir_recursive_absolute(out)
	for i in 8: await process_frame
	while not main.loaded: await process_frame
	var sim: RefCounted = main.sim
	var years: PackedStringArray = _args("--year", "").split(",", false)
	if years.is_empty():
		await _shoot_history(sim, out, "")
	else:
		for year: String in years:
			var file := ""
			for save: Dictionary in sim.Saves():
				if save["year"] == int(year) and save["problem"] == "": file = save["file"]
			if file == "":
				printerr("no save at year %s: make one with hexzoom history --save-at (see the top of this file)" % year)
				continue
			main._open_history(file)
			await process_frame
			await _shoot_history(sim, out, "y%03d-" % int(year))
	main.queue_free()
	await process_frame
	quit()


## The pictures of the history now open; prefix starts every file's name.
func _shoot_history(sim: RefCounted, out: String, prefix: String) -> void:
	while not sim.HasSnapshot or sim.StateCode == 1: await process_frame
	sim.Paused = true
	main._spinning = false
	for i in 30: await process_frame
	if _args("--picture-set", "") == "towns":
		await _shoot_towns(sim, out, prefix)
		return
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
	# Every tier of settlement: of each, the one with the most built, then the most people.
	var best := {}
	var tally := [0, 0, 0, 0, 0, 0]
	for t: Dictionary in sim.Towns():
		var tier: int = t["size"]
		tally[tier] += 1
		var score := 0
		for bit in 8: score += (int(t["built"]) >> bit & 1) * 100000
		score += int(t["people"])
		if not best.has(tier) or score > best[tier][0]: best[tier] = [score, t]
	print("settlements by tier: %s" % [tally.slice(1)])
	for tier: int in [1, 2, 3, 4, 5]:
		if not best.has(tier):
			print("tier %d: none in this history" % tier)
			continue
		var t: Dictionary = best[tier][1]
		print("tier %d: %s, %d people, built %d, hex %d" % [tier, t["name"], t["people"], t["built"], t["tile"]])
		places["tier%d" % tier] = Vector2i(int(t["tile"]) * 7, 4)
		views.append_array([
			["tier%d-l4-flat" % tier, 4, 150.0, 0.0, 0.0, "tier%d" % tier], ["tier%d-l4-tilt" % tier, 4, 150.0, 1.05, 0.7, "tier%d" % tier],
			["tier%d-l3-flat" % tier, 3, 130.0, 0.0, 0.0, "tier%d" % tier], ["tier%d-l3-tilt" % tier, 3, 130.0, 0.95, 0.7, "tier%d" % tier],
			["tier%d-l2-flat" % tier, 2, 90.0, 0.0, 0.0, "tier%d" % tier], ["tier%d-l2-tilt" % tier, 2, 90.0, 0.9, 0.5, "tier%d" % tier],
		])
	for view: Array in views:
		if not only.is_empty() and not Array(only).any(func(part: String) -> bool: return view[0].begins_with(part)): continue
		if not places.has(view[5]):
			print("%s: nowhere in this history" % view[0])
			continue
		await _take([prefix + view[0]] + view.slice(1), places[view[5]], out)


## The three settlements most unlike each other: the oldest (of those, the biggest), the youngest (of those, the smallest), and the
## one that differs most from both in age, size, people and what is built there.
func _three_towns(sim: RefCounted) -> Array:
	var towns: Array = []
	for t: Dictionary in sim.Towns():
		var whole := t.duplicate()
		whole["founded"] = sim.TownAt(t["tile"]).get("founded", 0)
		towns.append(whole)
	if towns.size() <= 3: return towns
	towns.sort_custom(func(a: Dictionary, b: Dictionary) -> bool:
		if a["founded"] != b["founded"]: return a["founded"] < b["founded"]
		if a["people"] != b["people"]: return a["people"] > b["people"]
		return a["tile"] < b["tile"])
	var oldest: Dictionary = towns.pop_front()
	var youngest: Dictionary = towns.pop_back()
	var span := maxf(1.0, youngest["founded"] - oldest["founded"])
	var most := 1.0
	for t: Dictionary in towns + [oldest, youngest]: most = maxf(most, t["people"])
	var apart := func(a: Dictionary, b: Dictionary) -> float:
		var built := 0
		for bit in 8: built += (int(a["built"]) ^ int(b["built"])) >> bit & 1
		return absf(a["founded"] - b["founded"]) / span + absf(a["size"] - b["size"]) / 4.0 + absf(a["people"] - b["people"]) / most + built / 8.0
	var third: Dictionary = towns[0]
	var best := -1.0
	for t: Dictionary in towns:
		var score := minf(apart.call(t, oldest), apart.call(t, youngest))
		if score > best:
			best = score
			third = t
	return [oldest, third, youngest]


func _shoot_towns(sim: RefCounted, out: String, prefix: String) -> void:
	var shots: Array[Image] = []
	var number := 0
	for t: Dictionary in _three_towns(sim):
		number += 1
		print("year %d, town %d: %s, founded year %d, %d people, tier %d, built %d" % [sim.Year, number, t["name"], t["founded"], t["people"], t["size"], t["built"]])
		var small := Vector2i(int(t["tile"]) * 7, 4)
		var tilted := "%stown%d-l4-tilt" % [prefix, number]
		await _take(["%stown%d-l4-flat" % [prefix, number], 4, 130.0, 0.0, 0.0], small, out)
		await _take([tilted, 4, 130.0, 1.05, 0.7], small, out)
		shots.append(Image.load_from_file("%s/%s.png" % [out, tilted]))
		await _take(["%stown%d-l3-tilt" % [prefix, number], 3, 110.0, 0.95, 0.7], small, out)
	if shots.is_empty(): return
	# The middle third of each, side by side: the town is in the middle of its picture.
	var wide := shots[0].get_width() / 3
	var sheet := Image.create_empty(wide * shots.size(), shots[0].get_height(), false, shots[0].get_format())
	for i in shots.size():
		sheet.blit_rect(shots[i], Rect2i(wide, 0, wide, shots[i].get_height()), Vector2i(wide * i, 0))
	sheet.save_png("%s/%stowns.png" % [out, prefix])


## Small hexes to look at: for each use one among many of the same, one by the biggest settlement, and one with the most kinds round it.
func _places(sim: RefCounted) -> Dictionary:
	var pixels: PackedByteArray = sim.FolkPixels()
	var row: int = sim.FolkRows()[2] + sim.FolkRows()[3] / 4 # four equal parts, then the footpaths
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
