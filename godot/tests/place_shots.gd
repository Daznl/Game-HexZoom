extends SceneTree
## Takes the pictures a list asks for, each from the saved history of its year.
##   godot --path godot -s tests/place_shots.gd -- --world COPY.json --shots LIST.json --out FOLDER [--size 1600x900]
## LIST.json is an array of {name, year, tile (a level 3 hex), level, px, tilt, turn, small (which small hex, 0-6)}.
## The saves are made with hexzoom history --save-at (see work_shots.gd). Needs a display (tools/hidden.ps1).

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
	var shots: Array = JSON.parse_string(FileAccess.get_file_as_string(_args("--shots", "")))
	shots.sort_custom(func(a: Dictionary, b: Dictionary) -> bool: return a["year"] < b["year"])
	var open := -1
	for shot: Dictionary in shots:
		var year := int(shot["year"])
		if year != open:
			var file := ""
			for save: Dictionary in sim.Saves():
				if save["year"] == year and save["problem"] == "": file = save["file"]
			if file == "":
				printerr("no save at year %d" % year)
				continue
			main._open_history(file)
			await process_frame
			while not sim.HasSnapshot or sim.StateCode == 1 or sim.Year != year: await process_frame
			sim.Paused = true
			main._spinning = false
			for i in 30: await process_frame
			open = year
		await _take(shot, out)
	main.queue_free()
	await process_frame
	quit()


func _take(shot: Dictionary, out: String) -> void:
	var planet: Planet = main.world.planet
	var level := int(shot["level"])
	var tile := int(shot["tile"])
	var hex := Vector2i(tile * 7 + int(shot.get("small", 0)), 4)
	if level == 3: hex = Vector2i(tile, 3)
	elif level == 2: hex = Vector2i(tile / 7, 2)
	main.level = level
	main.tilt = shot.get("tilt", 0.0)
	main._target_tilt = main.tilt
	main.turn = shot.get("turn", 0.0)
	main._target_turn = main.turn
	main.px = float(shot["px"]) * planet.ball * pow(main.ROOT7, level - 1)
	main._target_px = main.px
	var spot := planet.position_of(hex)
	main.bring(Vector3(spot.x, spot.y, main.top_of(hex)), main.size / 2.0)
	main._mouse_over = false
	for i in 30: await process_frame
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("%s/%s.png" % [out, shot["name"]])
	print("shot %s" % shot["name"])
