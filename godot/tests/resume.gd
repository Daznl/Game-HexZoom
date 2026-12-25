extends SceneTree
## Stage 6's main test inside the game: a history saved at year 100, carried on by the game started again, gives at year 150
## byte for byte what `hexzoom history` gives without stopping. It also times saving and loading at year 150.
## Three runs, each a process of its own, on a copy of a world named world.json with no world.histories beside it:
##   hexzoom history --world COPY/world.json --seed 1 --years 150 --out REF
##   godot --path godot -s tests/resume.gd -- --world COPY/world.json --phase save
##   godot --path godot -s tests/resume.gd -- --world COPY/world.json --phase load --ref REF --out DIR
##   godot --path godot -s tests/resume.gd -- --world COPY/world.json --phase time

var main: Control
var failures := 0
var longest := 0.0 # ms, the longest frame since it was last set to 0
var _last := 0


func _initialize() -> void:
	main = (load("res://main.tscn") as PackedScene).instantiate()
	root.add_child(main)
	process_frame.connect(_frame)
	_play()


func _frame() -> void:
	var now := Time.get_ticks_usec()
	if _last > 0: longest = maxf(longest, (now - _last) / 1000.0)
	_last = now


func _args(name: String) -> String:
	var arguments := OS.get_cmdline_user_args()
	var at := arguments.find(name)
	return arguments[at + 1] if at >= 0 and at + 1 < arguments.size() else ""


func _play() -> void:
	while not main.loaded: await process_frame
	var ready := Time.get_ticks_msec()
	var sim: RefCounted = main.sim
	match _args("--phase"):
		"save":
			main._start_history(1)
			while sim.StateCode == 1 or not sim.HasSnapshot: await process_frame
			await run_to(100)
			await save_as("at100")
			check(sim.Day == 36000, "saved at day %d" % sim.Day)
		"load":
			while sim.StateCode == 1 or not sim.HasSnapshot: await process_frame
			check(sim.StateCode == 2 and sim.HistoryName == "at100" and sim.Day == 36000 and sim.Paused,
				"the game started again carries on '%s' at day %d" % [sim.HistoryName, sim.Day])
			await run_to(150)
			var out := _args("--out")
			check(sim.WriteTimeline(out), "the timeline is written")
			for file in ["timeline.txt", "timeline.csv", "timeline-events.csv"]:
				var mine := FileAccess.get_file_as_bytes("%s/%s" % [out, file])
				var theirs := FileAccess.get_file_as_bytes("%s/%s" % [_args("--ref"), file])
				check(mine.size() > 0 and mine == theirs, "%s is byte for byte the uninterrupted one (%d and %d bytes)" % [file, mine.size(), theirs.size()])
			await create_timer(3.0).timeout
			await save_as("at150")
		"time":
			while sim.StateCode == 1 or not sim.HasSnapshot: await process_frame
			print("      opening the world to the year 150 history running again: %d ms after the planet showed" % (Time.get_ticks_msec() - ready))
			check(sim.StateCode == 2 and sim.HistoryName == "at150" and sim.Day == 54000, "at day %d, %d people" % [sim.Day, sim.People])
			var file: String = sim.LatestSave()
			for i in 3:
				longest = 0.0
				var began := Time.get_ticks_msec()
				main._open_history(file)
				var called := Time.get_ticks_msec() - began
				while sim.StateCode == 1 or not sim.HasSnapshot: await process_frame
				await process_frame
				check(sim.StateCode == 2 and sim.Day == 54000, "loaded in %d ms (the screen waited %d ms to check it; longest frame %.0f ms)" % [
					Time.get_ticks_msec() - began, called, longest])
	print("ALL PASSED" if failures == 0 else "%d FAILED" % failures)
	main.queue_free()
	await process_frame
	await process_frame
	quit(failures)


func run_to(year: int) -> void:
	var sim: RefCounted = main.sim
	var began := Time.get_ticks_msec()
	sim.SpeedIndex = 3
	sim.PauseAtYear(year)
	sim.Paused = false
	longest = 0.0
	while sim.Day < year * 360 and sim.StateCode == 2: await process_frame
	sim.Paused = true
	sim.PauseAtYear(0)
	print("      to year %d in %d s, longest frame %.0f ms" % [year, (Time.get_ticks_msec() - began) / 1000, longest])
	check(sim.StateCode == 2 and sim.Day == year * 360, "it reached year %d (day %d, %s)" % [year, sim.Day, sim.Status])


func save_as(called: String) -> void:
	var sim: RefCounted = main.sim
	await create_timer(2.0).timeout # let an autosave finish
	longest = 0.0
	var began := Time.get_ticks_msec()
	check(sim.SaveAs(called, false) == "", "Save as '%s'" % called)
	while not sim.Saves().any(func(e: Dictionary) -> bool: return e["name"] == called and not e["auto"]) and Time.get_ticks_msec() - began < 60000:
		await process_frame
	var took := Time.get_ticks_msec() - began
	await create_timer(0.5).timeout
	var file: String = sim.LatestSave()
	print("      %s: year %d, %d people, %d bytes, in place after %d ms, longest frame meanwhile %.0f ms" % [
		called, sim.Year, sim.People, FileAccess.get_file_as_bytes(file).size(), took, longest])


func check(ok: bool, what: String) -> void:
	print("%s  %s" % ["ok  " if ok else "FAIL", what])
	if not ok: failures += 1
