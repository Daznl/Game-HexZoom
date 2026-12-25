extends SceneTree
## Runs histories in the real game, with the simulation on its own thread, and checks they are the ones `hexzoom history` gives.
##   godot --path godot -s tests/live.gd -- --world COPY.json --refs FOLDER --out FOLDER [--cases 1:1:0,2:2:1,3:3:2,1:25:3]
## Each case is seed:years:speed (0 slow, 1 normal, 2 fast, 3 max). FOLDER/--refs holds `hexzoom history --world COPY.json --seed S --years Y
## --out FOLDER/seedS-yY` for each case, made from the same file. The game is paused and resumed at random all the way, and the three
## timeline files are compared byte for byte. It also checks the screen never waits for the simulation (longest frame while it ran),
## that a new history can follow another, that changing the world stops it, and that a failure is shown and not a freeze.
## Needs a display. Give it a copy of a world.

var main: Control
var failures := 0
var rng := RandomNumberGenerator.new()


func _initialize() -> void:
	main = (load("res://main.tscn") as PackedScene).instantiate()
	root.add_child(main)
	_play()


func _args(name: String, fallback: String) -> String:
	var arguments := OS.get_cmdline_user_args()
	var at := arguments.find(name)
	return arguments[at + 1] if at >= 0 and at + 1 < arguments.size() else fallback


func _play() -> void:
	rng.seed = 7
	while not main.loaded: await process_frame
	var refs := _args("--refs", "")
	var out := _args("--out", OS.get_user_data_dir() + "/live")
	var cases := _args("--cases", "1:1:0,2:2:1,3:3:2,1:25:3").split(",")
	var sim: RefCounted = main.sim

	for text in cases:
		var parts := text.split(":")
		var seed_number := int(parts[0])
		var years := int(parts[1])
		var speed := int(parts[2])
		var name := "seed%d-y%d" % [seed_number, years]
		var began := Time.get_ticks_msec()
		main._start_history(seed_number)
		check(sim.StateCode == 1, "%s: a new history is starting, with progress shown (%s)" % [name, sim.Status])
		var shown_progress := false
		while sim.StateCode == 1:
			shown_progress = shown_progress or main._sim_note.text != ""
			await process_frame
		check(sim.StateCode == 2, "%s: it is running, not %d (%s)" % [name, sim.StateCode, sim.Status])
		check(shown_progress, "%s: progress was shown while the races were made" % name)
		print("      %s: planet and races made in %d ms" % [name, Time.get_ticks_msec() - began])
		sim.SpeedIndex = speed
		sim.PauseAtYear(years)

		# Pause and resume at random until it reaches the year, watching how long the screen takes.
		var pauses := 0
		var longest := 0.0
		var last := Time.get_ticks_usec()
		var next_toggle := Time.get_ticks_msec() + rng.randi_range(20, 200)
		var deadline := Time.get_ticks_msec() + 600000
		while sim.Day < years * 360 and sim.StateCode == 2 and Time.get_ticks_msec() < deadline:
			await process_frame
			var now := Time.get_ticks_usec()
			longest = maxf(longest, (now - last) / 1000.0)
			last = now
			if Time.get_ticks_msec() >= next_toggle:
				main._toggle_pause()
				pauses += 1
				next_toggle = Time.get_ticks_msec() + rng.randi_range(20, 250)
		check(sim.StateCode == 2 and sim.Day == years * 360, "%s: it reached year %d (day %d, %s)" % [name, years, sim.Day, sim.Status])
		if sim.Paused: main._toggle_pause()
		check(pauses > 3, "%s: it was paused and resumed %d times" % [name, pauses])
		check(longest < 250.0, "%s: the longest frame while it ran was %.0f ms" % [name, longest])
		check(main._clock_label.text.begins_with("Year %d," % years), "%s: the clock shows the year: '%s'" % [name, main._clock_label.text])
		# races start in their own years, so a short history has few people yet
		check(sim.SettlementCount >= 13 and (years < 20 or sim.People > 100), "%s: the snapshot has %d people in %d settlements" % [name, sim.People, sim.SettlementCount])
		var folder := "%s/%s" % [out, name]
		check(sim.WriteTimeline(folder), "%s: the timeline was written" % name)
		if refs != "":
			for file in ["timeline.txt", "timeline.csv", "timeline-events.csv"]:
				var mine := FileAccess.get_file_as_bytes("%s/%s" % [folder, file])
				var theirs := FileAccess.get_file_as_bytes("%s/%s/%s" % [refs, name, file])
				check(mine.size() > 0 and mine == theirs, "%s: %s is byte for byte what hexzoom history gave (%d and %d bytes)" % [name, file, mine.size(), theirs.size()])

	# Changing the world stops the history, and says so.
	main._start_history(1)
	while sim.StateCode == 1: await process_frame
	var path: String = main.world.path
	var original := FileAccess.get_file_as_string(path) # put back at the end: the copy is changed here
	var data: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(path))
	data["Seed"] = int(data["Seed"]) + 1
	data["Radius"] = 5
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_string(JSON.stringify(data))
	file.close()
	var waited := 0
	while sim.StateCode != 0 and waited < 600:
		await process_frame
		waited += 1
	check(sim.StateCode == 0, "changing the world stopped the history (state %d)" % sim.StateCode)
	check(main._sim_note.text.contains("world changed"), "and said so: '%s'" % main._sim_note.text)

	# A failure on the thread is shown in the game, in red, and the game carries on: another history can follow.
	main._start_history(1)
	while sim.StateCode == 1: await process_frame
	sim.CrashForTest()
	waited = 0
	while sim.StateCode != 3 and waited < 600:
		await process_frame
		waited += 1
	check(sim.StateCode == 3, "a crash on the thread was noticed (state %d)" % sim.StateCode)
	await process_frame
	check(main._sim_note.text.begins_with("The history stopped") and main._sim_note.text.contains("crash made for a test"), "and shown in the game: '%s'" % main._sim_note.text)
	check(String(sim.Error).contains("InvalidOperationException"), "with the whole error kept")
	var frames := 0
	for i in 20:
		await process_frame
		frames += 1
	check(frames == 20 and main.loaded, "the game kept going")
	main._start_history(1)
	while sim.StateCode == 1: await process_frame
	check(sim.StateCode == 2, "a new history could follow the failed one")
	main._stop_history("done")
	check(sim.StateCode == 0, "stopping cleanly")

	var back := FileAccess.open(path, FileAccess.WRITE)
	back.store_string(original)
	back.close()
	print("      closing")
	main.queue_free()
	await process_frame
	print("")
	if failures == 0: print("ALL PASSED")
	else: print("%d FAILED" % failures)
	quit(0 if failures == 0 else 1)


func check(ok: bool, message: String) -> void:
	if ok: print("  ok  ", message)
	else:
		failures += 1
		print("FAIL  ", message)
