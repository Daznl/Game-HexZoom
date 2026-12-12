extends SceneTree
## Plays a history in the real game to year 150, the way a player would watch it: close and tilted on the biggest settlement, with its
## inspector open. Says how long frames took up to years 1, 100 and 150, saves a picture at each, and checks that the history is byte for
## byte the one `hexzoom history` gives.
##   godot --path godot -s tests/play150.gd -- --world COPY.json --ref FOLDER --out FOLDER [--uncapped yes]
## --ref: `hexzoom history --world COPY.json --seed 1 --years 150 --pictures no --out FOLDER`, from that same copy. Needs a display.
## --uncapped yes turns vsync off, so a frame's real cost shows and not the screen's beat.

# the year, how many years of frames before it to count, and the speed to get there (0 slow: a year in 5 seconds; 3 max)
const MARKS := [[1, 1.0, 0], [100, 2.0, 3], [150, 1.0, 3]]
const FILES := ["timeline.txt", "timeline.csv", "timeline-events.csv"]

var main: Control
var sim: RefCounted
var failures := 0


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
	var out := _args("--out", OS.get_user_data_dir())
	var ref := _args("--ref", "")
	DirAccess.make_dir_recursive_absolute(out)
	if _args("--uncapped", "") == "yes": DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
	main._spinning = false
	sim = main.sim
	main._start_history(1)
	while sim.StateCode == 1: await process_frame

	var began := Time.get_ticks_msec()
	var longest := 0.0
	print("%-34s %7s %8s %8s %8s %8s" % ["frames (ms)", "count", "mean", "p95", "p99", "max"])
	for mark: Array in MARKS:
		var year: int = mark[0]
		sim.SpeedIndex = mark[2]
		sim.PauseAtYear(year)
		sim.Paused = false
		var times: Array[float] = []
		var aimed := -1
		var last := Time.get_ticks_usec()
		while sim.Day < year * 360 and sim.StateCode == 2:
			await process_frame
			var now := Time.get_ticks_usec()
			var ms := (now - last) / 1000.0
			last = now
			if sim.HasSnapshot and sim.SettlementCount > 0 and sim.Year / 10 != aimed: # the biggest settlement moves over the years
				aimed = sim.Year / 10
				_aim()
				last = Time.get_ticks_usec()
				continue
			longest = maxf(longest, ms)
			if sim.Day >= (year - float(mark[1])) * 360.0: times.append(ms)
		if sim.StateCode != 2:
			_check(false, "the history stopped: %s" % sim.Status)
			break
		_report("running, up to year %d" % year, times)
		for i in 30: await process_frame
		_aim()
		for i in 60: await process_frame
		times.clear()
		last = Time.get_ticks_usec()
		for i in 600:
			await process_frame
			var now := Time.get_ticks_usec()
			times.append((now - last) / 1000.0)
			last = now
		_report("paused at year %d" % year, times)
		print("  year %d: %d people, %d settlements, %d races alive; inspector: %s" % [
			sim.Year, sim.People, sim.SettlementCount, sim.RacesAlive, "settlement shown" if "People: " in main._details.text else "no settlement"])
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("%s/play-year%03d.png" % [out, year])
	print("longest frame while it ran: %.1f ms; 150 years took %.0f s" % [longest, (Time.get_ticks_msec() - began) / 1000.0])

	var folder := out + "/timeline"
	sim.WriteTimeline(folder)
	for file: String in FILES:
		var mine := FileAccess.get_file_as_bytes(folder + "/" + file)
		var theirs := FileAccess.get_file_as_bytes(ref + "/" + file)
		_check(mine.size() > 0 and mine == theirs, "%s is byte for byte hexzoom history's (%d bytes)" % [file, mine.size()])
	print("ALL PASSED" if failures == 0 else "%d FAILED" % failures)
	quit(failures)


func _check(ok: bool, what: String) -> void:
	print("%s  %s" % ["ok  " if ok else "FAIL", what])
	if not ok: failures += 1


## Level 3, close and tilted, on the biggest settlement, with its inspector open.
func _aim() -> void:
	var tile := -1
	var score := -1
	for t: Dictionary in sim.Towns():
		var s: int = t["size"] * 1000000 + t["people"]
		if s > score:
			score = s
			tile = t["tile"]
	if tile < 0: return
	var planet: Planet = main.world.planet
	var hex := Vector2i(tile, 3)
	main.level = 3
	main.tilt = 1.1
	main._target_tilt = 1.1
	main.turn = 0.9
	main._target_turn = 0.9
	main.px = 55.0 * planet.ball * pow(main.ROOT7, 2)
	main._target_px = main.px
	var spot := planet.position_of(hex)
	main.bring(Vector3(spot.x, spot.y, main.top_of(hex)), main.size / 2.0)
	main._mouse_over = false
	main.selected = hex
	main._show_selected()


func _report(what: String, times: Array[float]) -> void:
	if times.is_empty():
		print("%-34s no frames" % what)
		return
	var sorted := times.duplicate()
	sorted.sort()
	var total := 0.0
	for t in sorted: total += t
	var n := sorted.size()
	print("%-34s %7d %8.2f %8.2f %8.2f %8.2f" % [what, n, total / n, sorted[int(n * 0.95)], sorted[int(n * 0.99)], sorted[n - 1]])
