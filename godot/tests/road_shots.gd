extends SceneTree
## Opens a world on its saved history (nothing is replayed) and takes pictures of its roads: round the biggest settlements and at
## river crossings, on levels 2 to 4. --list FILE keeps the places chosen, or takes those of an earlier run, to compare two builds.
##   godot --path godot -s tests/road_shots.gd -- --world COPY.json --out FOLDER [--list FILE]
## Give it a copy of a world and its histories folder. Needs a display (tools/hidden.ps1 gives it one that isn't shown).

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
	var list := _args("--list", "")
	DisplayServer.window_set_size(Vector2i(1600, 900))
	DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
	DirAccess.make_dir_recursive_absolute(out)
	for i in 8: await process_frame
	while not main.loaded: await process_frame
	var sim: RefCounted = main.sim
	while not sim.HasSnapshot or sim.StateCode == 1: await process_frame
	sim.Paused = true
	main._spinning = false
	for i in 30: await process_frame
	var places: Array = []
	if list != "" and FileAccess.file_exists(list):
		places = JSON.parse_string(FileAccess.get_file_as_string(list))
	else:
		places = _places(sim)
		if list != "": FileAccess.open(list, FileAccess.WRITE).store_string(JSON.stringify(places))
	var planet: Planet = main.world.planet
	for place: Array in places:
		var tile := int(place[1])
		# name, level, how big that level's hexes are, tilt
		for view: Array in [["l4-flat", 4, 75.0, 0.0], ["l4-tilt", 4, 90.0, 1.0], ["l3", 3, 90.0, 0.0], ["l2", 2, 90.0, 0.0]]:
			var level: int = view[1]
			var hex := Vector2i(tile * 7, 4) if level == 4 else (Vector2i(tile, 3) if level == 3 else Vector2i(tile / 7, 2))
			main.level = level
			main._target_tilt = view[3]
			main.tilt = view[3]
			main._target_turn = 0.0
			main.turn = 0.0
			main.px = float(view[2]) * planet.ball * pow(main.ROOT7, level - 1)
			main._target_px = main.px
			var spot := planet.position_of(hex)
			main.bring(Vector3(spot.x, spot.y, main.top_of(hex)), main.size / 2.0)
			main._mouse_over = false
			for i in 45: await process_frame
			await RenderingServer.frame_post_draw
			var name := "%s-%s" % [place[0], view[0]]
			root.get_texture().get_image().save_png("%s/%s.png" % [out, name])
			print(name, " tile ", tile)
	main.queue_free()
	await process_frame
	quit()


## The two biggest settlements, and two hexes where a road crosses a river.
func _places(sim: RefCounted) -> Array:
	var places: Array = []
	var towns: Array = sim.Towns()
	towns.sort_custom(func(a: Dictionary, b: Dictionary) -> bool: return a["people"] > b["people"])
	for i in mini(2, towns.size()): places.append(["town%d" % (i + 1), towns[i]["tile"]])
	var roads: PackedByteArray = sim.RoadMap()
	var rivers: PackedByteArray = main.world.bridge().RiversOn(3)
	var planet: Planet = main.world.planet
	var crossings := 0
	for n in roads.size():
		if crossings == 2 or roads[n] == 0: continue
		if rivers[n] & 63 == 0: continue
		var links := 0
		for side in 6:
			if roads[n] & (2 << side): links += 1
		if links < 2: continue
		crossings += 1
		places.append(["river%d" % crossings, n])
	return places
