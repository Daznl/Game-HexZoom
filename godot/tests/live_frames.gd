extends SceneTree
## Measures how long the game's frames take while a long history runs at full speed beside it, bracket by bracket, and saves a picture.
##   godot --path godot -s tests/live_frames.gd -- --world COPY.json [--to-year 140] [--bracket 10] [--minutes 20] [--level 2] [--out FOLDER]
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
		if not shot and sim.Year >= to_year - bracket:
			shot = true
			await RenderingServer.frame_post_draw
			root.get_viewport().get_texture().get_image().save_png("%s/live-late.png" % out)
			last = Time.get_ticks_usec()
	if not times.is_empty(): _report(times, from_year, sim.Year, Time.get_ticks_msec() - from_ms)
	print("reached year %d (day %d) in %.0f s, state %d: %s" % [sim.Year, sim.Day, (Time.get_ticks_msec() - began) / 1000.0, sim.StateCode, sim.Status])
	main.queue_free()
	await process_frame
	quit(0)


func _report(times: Array[float], from_year: int, to_year: int, ms: int) -> void:
	var sorted := times.duplicate()
	sorted.sort()
	var total := 0.0
	for t in sorted: total += t
	var n := sorted.size()
	print("%-12s %7d %8.1f %8.1f %8.1f %8.1f %8.1f %10.2f %8d" % ["%d-%d" % [from_year, to_year], n, total / n, sorted[n / 2],
		sorted[int(n * 0.95)], sorted[int(n * 0.99)], sorted[n - 1], (to_year - from_year) * 1000.0 / maxf(ms, 1), main.sim.People])
