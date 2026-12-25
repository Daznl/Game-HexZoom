extends SceneTree
## Measures how long the game's frames take while a long history runs at full speed beside it, bracket by bracket, and saves a picture.
##   godot --path godot -s tests/live_frames.gd -- --world COPY.json [--to-year 140] [--bracket 10] [--minutes 20] [--level 2] [--out FOLDER] [--look big] [--uncapped yes]
## --look big keeps the view on level 3, close and tilted, on the biggest settlement (the most to draw), and at the end pauses and measures
## the same view with the history drawn and with it off. --uncapped yes turns vsync off, so a frame's real cost shows.
## --saved yes replays nothing: it measures on the history the world opens on (--look big is implied). --at-level 4 looks at the small
## hexes close up instead of level 3, --looks 1, 2 or 4 holds the looks a pixel there (4), and --tile N at level 3 hex N instead of the biggest settlement.
## Needs a display. Give it a copy of a world (it does not paint, but the history reads it).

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
	while not main.loaded: await process_frame
	var to_year := int(_args("--to-year", "140"))
	var bracket := int(_args("--bracket", "10"))
	var limit := int(_args("--minutes", "20")) * 60000
	var out := _args("--out", OS.get_user_data_dir())
	main.level = int(_args("--level", "2"))
	var sim: RefCounted = main.sim
	var look := _args("--look", "") == "big"
	if _args("--uncapped", "") == "yes": DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
	if _args("--size", "") != "":
		var wanted := _args("--size", "").split("x")
		DisplayServer.window_set_size(Vector2i(int(wanted[0]), int(wanted[1])))
		for i in 8: await process_frame
	main._spinning = false
	if _args("--saved", "") == "yes":
		while not sim.HasSnapshot or sim.StateCode == 1: await process_frame
		await _paused(sim, out)
		return
	main._start_history(1)
	while sim.StateCode == 1: await process_frame
	sim.SpeedIndex = 3 # max: as fast as the thread can go
	print("%-12s %7s %8s %8s %8s %8s %8s %10s %8s" % ["years", "frames", "mean ms", "p50", "p95", "p99", "max", "years/s", "people"])

	var began := Time.get_ticks_msec()
	var times: Array[float] = []
	var from_year := 0
	var from_ms := Time.get_ticks_msec()
	var last := Time.get_ticks_usec()
	var shot := false
	while sim.Year < to_year and sim.StateCode == 2 and Time.get_ticks_msec() - began < limit:
		await process_frame
		var now := Time.get_ticks_usec()
		times.append((now - last) / 1000.0)
		last = now
		if sim.Year >= from_year + bracket:
			_report(times, from_year, sim.Year, Time.get_ticks_msec() - from_ms)
			times.clear()
			from_year = sim.Year
			from_ms = Time.get_ticks_msec()
			if look:
				_aim()
				last = Time.get_ticks_usec()
		if not shot and sim.Year >= to_year - bracket:
			shot = true
			await RenderingServer.frame_post_draw
			root.get_viewport().get_texture().get_image().save_png("%s/live-late.png" % out)
			last = Time.get_ticks_usec()
	if not times.is_empty(): _report(times, from_year, sim.Year, Time.get_ticks_msec() - from_ms)
	print("reached year %d (day %d) in %.0f s, state %d: %s" % [sim.Year, sim.Day, (Time.get_ticks_msec() - began) / 1000.0, sim.StateCode, sim.Status])
	if look and sim.StateCode == 2:
		await _paused(sim, out)
		return
	main.queue_free()
	await process_frame
	quit(0)


## Pauses and times the view on the biggest settlement with the history drawn and with it off.
func _paused(sim: RefCounted, out: String) -> void:
	sim.Paused = true
	_aim()
	for i in 60: await process_frame
	print("paused, year %d, %d people, %d settlements, level %d:" % [sim.Year, sim.People, sim.SettlementCount, main.level])
	for drawn: bool in [true, false, true, false]:
		main._material.set_shader_parameter("history", drawn)
		for i in 30: await process_frame
		main._samples = int(_args("--looks", "4")) # the game halves this when frames are slow: put it back, so that runs compare
		main._slow = 0.0
		for i in 10: await process_frame
		var began_at := Time.get_ticks_usec()
		for i in 600:
			main._samples = int(_args("--looks", "4")) # held, so that runs compare
			await process_frame
		print("  history %s: %.2f ms a frame (%d looks a pixel at the end)" % ["drawn" if drawn else "off  ", (Time.get_ticks_usec() - began_at) / 600000.0, main._samples])
	main._material.set_shader_parameter("history", true)
	for i in 10: await process_frame
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("%s/frames-big-city.png" % out)
	main.queue_free()
	await process_frame
	quit(0)


## Level 3, close and tilted, on the biggest settlement.
func _aim() -> void:
	var tile := -1
	var score := -1
	for t: Dictionary in main.sim.Towns():
		var s: int = t["size"] * 1000000 + t["people"]
		if s > score:
			score = s
			tile = t["tile"]
	tile = int(_args("--tile", str(tile)))
	if tile < 0: return
	var planet: Planet = main.world.planet
	var hex := Vector2i(tile, 3)
	var level := int(_args("--at-level", "3"))
	main.level = level
	main.tilt = 1.1
	main._target_tilt = 1.1
	main.turn = 0.9
	main._target_turn = 0.9
	if level == 4: hex = Vector2i(tile * 7 + 1, 4)
	main.px = (55.0 if level == 3 else 75.0) * planet.ball * pow(main.ROOT7, level - 1)
	main._target_px = main.px
	var spot := planet.position_of(hex)
	main.bring(Vector3(spot.x, spot.y, main.top_of(hex)), main.size / 2.0)
	main._mouse_over = false


func _report(times: Array[float], from_year: int, to_year: int, ms: int) -> void:
	var sorted := times.duplicate()
	sorted.sort()
	var total := 0.0
	for t in sorted: total += t
	var n := sorted.size()
	print("%-12s %7d %8.1f %8.1f %8.1f %8.1f %8.1f %10.2f %8d" % ["%d-%d" % [from_year, to_year], n, total / n, sorted[n / 2],
		sorted[int(n * 0.95)], sorted[int(n * 0.99)], sorted[n - 1], (to_year - from_year) * 1000.0 / maxf(ms, 1), main.sim.People])
