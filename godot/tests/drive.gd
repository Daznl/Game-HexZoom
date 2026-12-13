extends SceneTree
## Plays the real game with simulated input, checks the results and saves screenshots.
##   godot --path godot -s tests/drive.gd -- --world COPY.json --shots FOLDER [--size 1280x720]
## --size: the window to play in (without a frame, so that it can be as big as the screen); 1280x800 if not given.
## It paints and renames, so give it a copy of a world (radius 3 or more; a history needs land for its races, as radius 30 has),
## in a folder of its own with no "name.histories" beside it: saving and carrying on are tried too, and the game is started again
## (--resume and --broken are how it starts itself; they aren't for a player).

var main: Control
var shots: String
var failures := 0
var main_world: String # the world file in full, for starting the game again


func _initialize() -> void:
	var arguments := OS.get_cmdline_user_args()
	shots = arguments[arguments.find("--shots") + 1]
	DirAccess.make_dir_recursive_absolute(shots)
	main = (load("res://main.tscn") as PackedScene).instantiate()
	root.add_child(main)
	_play()


func _play() -> void:
	var began := Time.get_ticks_msec()
	while not main.loaded: await process_frame
	if "--resume" in OS.get_cmdline_user_args():
		await resume(argument("--resume"))
		return
	if "--broken" in OS.get_cmdline_user_args():
		await broken(argument("--broken"))
		return
	print("      the game was ready %d ms after it started (the planet itself %d ms)" % [
		Time.get_ticks_msec() - began, main.world.build_ms])
	await wait(0.5)
	var wanted := Vector2i(1280, 800)
	var at := OS.get_cmdline_user_args().find("--size")
	if at >= 0:
		var parts := OS.get_cmdline_user_args()[at + 1].split("x")
		wanted = Vector2i(int(parts[0]), int(parts[1]))
		DisplayServer.window_set_flag(DisplayServer.WINDOW_FLAG_BORDERLESS, true)
		DisplayServer.window_set_size(wanted)
		DisplayServer.window_set_position(DisplayServer.screen_get_position())
		await wait(0.5)
	check(main.size == Vector2(wanted), "window size is %s" % main.size)
	var facing: Vector2 = main.cam
	await wait(0.3)
	check(main.cam != facing, "the planet turns until it's touched")
	await shot("1-start")

	# Every pixel the screen maths thinks is a hex must be that hex, all over the planet.
	click(Vector2(20, 400))
	await wait(0.1)
	if "--facing" in OS.get_cmdline_user_args(): # start somewhere particular, instead of wherever it had turned to
		main.cam.x = float(OS.get_cmdline_user_args()[OS.get_cmdline_user_args().find("--facing") + 1])
		main.cam.y = main.cam.x * 0.7
	check(main.selected == Vector2i.ZERO and not main._spinning, "clicking space selects nothing and stops it turning")
	check(round_trips() == 0, "screen positions round trip")

	# Scrolling zooms on the spot under the mouse, and never changes the level.
	var spot := main.size / 2.0 + Vector2(150, -90)
	move(spot)
	var before: Vector3 = main.pick(spot)
	var px_before: float = main.px
	for i in 6:
		wheel(spot, MOUSE_BUTTON_WHEEL_UP)
		await wait(0.05)
	await wait(0.8)
	check(main.px > px_before * 3.0, "scrolling zooms in, %.0f px to %.0f px" % [px_before, main.px])
	check(main.level == 1, "zooming doesn't change the level, got %d" % main.level)
	check(off_by(before, spot) < 1.5, "zooming kept its place, drifted %.2f px" % off_by(before, spot))

	# E and Q change the level at once, and don't move or zoom the view at all.
	var cam_before: Vector2 = main.cam
	px_before = main.px
	key(KEY_E)
	check(main.level == 2, "E goes down to level 2, got %d" % main.level)
	check(main.px == px_before and main.cam == cam_before, "changing level doesn't zoom or move")
	await wait(0.1)
	await shot("2-level2")
	for i in 3: key(KEY_E) # one more than needed: E does nothing on the deepest level
	check(main.level == 4, "E reaches level 4, got %d" % main.level)
	key(KEY_Q)
	check(main.level == 3, "Q goes back up to level 3, got %d" % main.level)
	check(absf(main.px - px_before) < 0.5 and main.cam.distance_to(cam_before) < 0.001, "still no zoom or move")
	key(KEY_E)

	# Zoom in until level 4 hexes are big enough to click.
	var scrolls := 0
	while main._target_px / main.world.planet.ball / pow(main.ROOT7, 3) < 120.0 and scrolls < 60:
		wheel(spot, MOUSE_BUTTON_WHEEL_UP)
		scrolls += 1
		await wait(0.03)
	await wait(1.0)
	check(main.level == 4, "%d scrolls later it's still level 4" % scrolls)
	check(round_trips() == 0, "screen positions round trip close up, tilted")
	await shot("3-tilted")
	var hex: Vector2i = main.hex_under(spot)
	main._mouse_over = true # the real pointer may be outside the window, which would switch hovering off
	move(spot)
	await wait(0.1)
	check(main.hover == hex, "hovering a hex")

	# Select, name, then click another to finish.
	click(spot)
	await wait(0.1)
	check(main.selected == hex and main._panel.visible, "clicking selects")
	var address: String = main.world.planet.address_of(hex)
	main._name.grab_focus()
	main._name.text = "Testville"
	var below: Vector2i = main.hex_under(spot + Vector2(0, 170))
	click(spot + Vector2(0, 170))
	await wait(0.1)
	check(main.selected == below and below != hex, "clicking another selects that instead")
	check(saved().get(address, {}).get("Name") == "Testville", "the name was saved on the right hex")
	check(main._name.text == "", "the name box moved on to the new hex")

	# Tilting and turning goes round what's in the middle, and T looks straight down and back.
	var middle := main.size / 2.0
	var there: Vector3 = main.pick(middle)
	press(middle, true, MOUSE_BUTTON_RIGHT)
	for i in 20: move(middle + Vector2(i * 8, i * 4), MOUSE_BUTTON_MASK_RIGHT, Vector2(8, 4))
	press(middle + Vector2(152, 76), false, MOUSE_BUTTON_RIGHT)
	await wait(1.0)
	check(main.turn > 0.8 and main.tilt < 0.6, "right-dragging turns and tilts, %.2f and %.2f" % [main.turn, main.tilt])
	check(off_by(there, middle) < 1.5, "the middle stayed put, moved %.2f px" % off_by(there, middle))
	check(round_trips() == 0, "screen positions round trip, turned")
	await shot("3-turned")
	key(KEY_T)
	await wait(1.0)
	check(main.leaning() < 0.01 and absf(main.turn) < 0.01, "T looks straight down with north up")
	key(KEY_EQUAL)
	check(main.relief > 1.2, "+ makes it taller")
	key(KEY_MINUS)
	key(KEY_T)
	await wait(1.0)
	check(main.leaning() > 0.8, "T tilts it back")

	# Paint a stroke, then undo it all.
	var original := saved()
	var history: int = main._undo.size()
	main._pick_brush(HexWorld.LANDS.find("Peak"))
	press(spot + Vector2(-300, 0), true)
	for x in range(-300, 1, 20):
		move(spot + Vector2(x, 60), MOUSE_BUTTON_MASK_LEFT)
		await wait(0.03)
	press(spot + Vector2(0, 60), false)
	await wait(0.2)
	var painted: int = main._undo.size() - history
	check(painted >= 2 and saved() != original, "painting made %d edits" % painted)
	var peak: Vector2i = main.world.planet.find(main._undo[-1][0])
	check(main.world.tops[peak.y - 1][peak.x] >= 4500, "a painted peak stands %d m up" % main.world.tops[peak.y - 1][peak.x])
	var after_paint: PackedByteArray = main.world.lands[-1].duplicate()
	main.world.update_all()
	check(main.world.lands[-1] == after_paint, "redoing just around the paint matches redoing everything")
	await shot("4-painted")
	var started := Time.get_ticks_usec()
	main._upload()
	print("      redrawing after a paint takes %.1f ms" % ((Time.get_ticks_usec() - started) / 1000.0))
	var last: String = main._undo[-1][0]
	started = Time.get_ticks_usec()
	main.world.set_edit(last, main.world.edit_at(last).duplicate())
	print("      working out and saving a painted hex takes %.1f ms" % ((Time.get_ticks_usec() - started) / 1000.0))
	started = Time.get_ticks_usec()
	main._change(last, {"Land": "Hill"})
	print("      a whole paint (working out, saving, redrawing) takes %.1f ms" % ((Time.get_ticks_usec() - started) / 1000.0))
	started = Time.get_ticks_usec()
	main._undo_last()
	print("      a whole undo takes %.1f ms" % ((Time.get_ticks_usec() - started) / 1000.0))
	for i in painted: key(KEY_Z, true)
	await wait(0.2)
	check(saved() == original, "undo put everything back")
	main._pick_brush(main.LOOK)

	# Dragging moves the map and must not select.
	var chosen: Vector2i = main.selected
	var held: Vector3 = main.pick(spot)
	press(spot, true)
	for x in range(0, 100, 10): move(spot + Vector2(x, 0), MOUSE_BUTTON_MASK_LEFT, Vector2(10, 0))
	press(spot + Vector2(90, 0), false)
	await wait(0.1)
	check(off_by(held, spot + Vector2(90, 0)) < 0.5 and main.selected == chosen, "dragging holds its spot and doesn't select")

	# An outside change appears by itself.
	var file := FileAccess.get_file_as_string(main.world.path)
	var data: Dictionary = JSON.parse_string(file)
	data["Edits"]["0"] = {"Land": "IceCap", "Name": "From outside"}
	var out := FileAccess.open(main.world.path, FileAccess.WRITE)
	out.store_string(JSON.stringify(data))
	out.close()
	await wait(1.2)
	check(main.world.terrain("0-000")["land"] == HexWorld.LANDS.find("IceCap"), "outside changes load by themselves")

	# Back up to level 1, then zoom all the way out.
	for i in 6: key(KEY_Q)
	check(main.level == 1, "Q goes back up to level 1, got %d" % main.level)
	for i in 40: wheel(main.size / 2.0, MOUSE_BUTTON_WHEEL_DOWN)
	await wait(1.2)
	check(absf(main.px - main._whole_planet_px()) < 0.5, "zooms back out to the whole planet")
	await shot("5-out")

	# Roll right round every way. It should never jump, and in the end everything should have come past.
	var seen := {}
	for drag: Vector2 in [Vector2(220, 0), Vector2(0, 220), Vector2(-160, 130)]:
		var lurch := 0.0
		for turn in 14:
			var from := main.size / 2.0 - drag / 2.0
			press(from, true)
			for i in range(1, 26):
				var was: Vector2 = main.cam
				move(from + drag * i / 25.0, MOUSE_BUTTON_MASK_LEFT, drag / 25.0)
				lurch = maxf(lurch, main.world.planet.way(was, main.cam).length())
			press(from + drag, false)
			await wait(0.03)
			seen[main.hex_under(main.size / 2.0)] = true
		check(lurch < 0.5, "rolls smoothly, biggest jump %.2f hexes" % lurch)
	check(seen.size() > 15, "rolled over %d different hexes" % seen.size())
	await shot("6-round")
	await history()
	await panels()
	await events_and_names()
	await saving()
	await started_again()
	print("ALL PASSED" if failures == 0 else "%d FAILED" % failures)
	quit(failures)


func argument(called: String) -> String:
	var arguments := OS.get_cmdline_user_args()
	return arguments[arguments.find(called) + 1]


## The Saves menu, used as a player would: save, save as, delete, load, and files that can't be loaded.
func saving() -> void:
	var sim: RefCounted = main.sim
	var saves: Control = main.saves
	sim.Paused = true
	main._set_speed(2)
	sim.Paused = true
	while main.level > 2: key(KEY_Q)
	while main.level < 2: key(KEY_E)
	key(KEY_F4)
	await wait(0.8)

	button(main, "Saves").pressed.emit()
	await wait(0.3)
	check(saves.IsOpen, "the Saves button opens the list")
	check(not await held_d_moves(), "held keys move nothing while it is open")
	var first: String = sim.HistoryName
	var year: int = sim.Year
	var people: int = sim.People
	button(saves, "Save").pressed.emit()
	await until(func() -> bool: return not entry(first).is_empty(), 30.0)
	var kept := entry(first)
	check(kept.get("year", -1) == year and kept.get("people", -1) == people and kept.get("races", 0) > 0 and kept.get("picture_bytes", 0) > 1000,
		"Save keeps '%s': year %s, %s people, %s races, a picture" % [first, kept.get("year"), kept.get("people"), kept.get("races")])
	var path: String = kept.get("file", "")
	check(path.get_base_dir().to_lower().ends_with(".histories"), "beside the world file, in %s" % path.get_base_dir().get_file())
	await wait(0.2)
	check(shown(saves, "Label").any(func(l: Label) -> bool: return l.text.begins_with("Saved \"%s\"" % first)), "and the list says it is saved")

	var named: LineEdit = shown(saves, "LineEdit")[0]
	named.text = "Second age"
	button(saves, "Save as").pressed.emit()
	await until(func() -> bool: return not entry("Second age").is_empty(), 30.0)
	check(sim.HistoryName == "Second age", "Save as keeps it under a new name, which it goes by from then on")
	named.text = first
	button(saves, "Save as").pressed.emit()
	await wait(0.2)
	check("Replace" in saves.Message, "Save as onto another save asks first: %s" % saves.Message)
	button(saves, "Cancel").pressed.emit()
	await wait(0.2)
	check(sim.HistoryName == "Second age", "and Cancel leaves it")
	await shot("25-saves")

	var doomed: String = entry("Second age")["file"]
	button(row_of(doomed), "Delete").pressed.emit()
	await wait(0.3)
	check("Delete 'Second age'" in saves.Message, "Delete asks first: %s" % saves.Message)
	await shot("26-delete-asks")
	button(saves, "Cancel").pressed.emit()
	await wait(0.2)
	check(FileAccess.file_exists(doomed), "and Cancel keeps it")
	button(row_of(doomed), "Delete").pressed.emit()
	await wait(0.2)
	button(saves.get_node("Confirm"), "Delete").pressed.emit()
	await wait(0.3)
	check(not FileAccess.file_exists(doomed) and entry("Second age").is_empty(), "Delete removes it")
	button(saves, "Close").pressed.emit()

	# Go on, change what is on the screen, then load: the history and the screen come back.
	var events: int = sim.Events().size()
	var speed: int = sim.SpeedIndex
	sim.PauseAtYear(year + 3)
	sim.Paused = false
	await until(func() -> bool: return sim.Year >= year + 3, 120.0)
	sim.PauseAtYear(0)
	sim.Paused = true
	key(KEY_F4)
	key(KEY_Q)
	main._set_speed(0)
	sim.Paused = true
	await wait(0.8)
	key(KEY_O, true)
	await wait(0.3)
	check(saves.IsOpen, "Ctrl+O opens the list")
	button(row_of(path), "Load").pressed.emit()
	await until(func() -> bool: return sim.StateCode == 2 and sim.HasSnapshot, 120.0)
	await wait(1.0)
	check(sim.Year == year and sim.People == people and sim.Paused, "Load carries it on, paused, at year %d with %d people" % [sim.Year, sim.People])
	check(main.level == 2 and main._layers == 23 and sim.SpeedIndex == speed, "with the view, the layers and the speed as saved (level %d, layers %d, speed %d)" % [main.level, main._layers, sim.SpeedIndex])
	check(sim.Events().size() >= mini(events, 100), "and the events of the past (%d of %d)" % [sim.Events().size(), events])
	check(saves.BannerShown, "and says which was loaded")
	check(button(saves, "New history").visible, "offering to start a new one instead")
	await shot("27-loaded")
	key(KEY_F4)

	# Files that can't be loaded say why, are left alone, and the running history goes on.
	var folder := path.get_base_dir()
	var whole := FileAccess.get_file_as_bytes(path)
	await refused(write(folder + "/Cut short.hxz", whole.slice(0, whole.size() / 2)), "damaged", "a file cut short")
	await shot("28-damaged")
	button(saves, "OK").pressed.emit()
	await refused(write(folder + "/Junk.hxz", "not a save at all".to_utf8_buffer()), "not a saved history", "a file that isn't a save")
	button(saves, "OK").pressed.emit()
	var newer := whole.slice(0, whole.size() - 32)
	newer.encode_s32(6, 99) # the version, after the six letters
	var hashing := HashingContext.new()
	hashing.start(HashingContext.HASH_SHA256)
	hashing.update(newer)
	newer.append_array(hashing.finish())
	await refused(write(folder + "/Later.hxz", newer), "newer version", "a save from a newer version")
	button(saves, "OK").pressed.emit()
	main._open_history(folder + "/Gone.hxz")
	await wait(0.3)
	check("no longer there" in saves.Message and sim.StateCode == 2, "a missing file: %s" % saves.Message.get_slice("\n", 0))
	button(saves, "OK").pressed.emit()
	key(KEY_O, true)
	await wait(0.3)
	named = shown(saves, "LineEdit")[0]
	named.text = "Cut short"
	button(saves, "Save as").pressed.emit()
	await wait(0.3)
	check("never written over" in saves.Message, "a save that failed to load is never written over: %s" % saves.Message)
	button(saves, "OK").pressed.emit()
	var listed: Array = sim.Saves().filter(func(e: Dictionary) -> bool: return e["problem"] != "").map(func(e: Dictionary) -> String: return "%s: %s" % [String(e["file"]).get_file(), e["problem"]])
	check(listed.size() == 3, "the list says which can't be loaded: %s" % [listed])
	await shot("29-damaged-listed")
	button(saves, "Close").pressed.emit()

	# Painting since the save: it loads, with a warning.
	var original := saved()
	main._change("9-000", {"Land": "Peak"})
	main._open_history(path)
	await until(func() -> bool: return sim.StateCode == 2 and sim.HasSnapshot, 120.0)
	await wait(0.5)
	check(saves.Message != "" and sim.StateCode == 2, "a world painted since: loaded, with a warning: %s" % saves.Message)
	await shot("30-edited-world")
	button(saves, "OK").pressed.emit()
	main._undo_last()
	await wait(0.3)
	check(saved() == original, "the paint is undone")

	# Autosaves: every so many years, and only the last three of a history are kept.
	sim.AutosaveYears = 1
	sim.AutosaveGapSeconds = 0.0
	sim.SpeedIndex = 3
	var from: int = sim.Year
	sim.PauseAtYear(from + 5)
	sim.Paused = false
	await until(func() -> bool: return sim.Year >= from + 5, 180.0)
	sim.Paused = true
	sim.PauseAtYear(0)
	await wait(3.0)
	var autos: Array = sim.Saves().filter(func(e: Dictionary) -> bool: return e["auto"] and e["name"] == sim.HistoryName)
	check(autos.size() == 3 and autos[0]["year"] == sim.Year, "autosaves: the last %d are kept, the newest of year %s" % [autos.size(), autos[0]["year"] if autos else "?"])
	sim.AutosaveYears = 10
	sim.AutosaveGapSeconds = 20.0
	sim.SpeedIndex = 2
	sim.Paused = true


## The game is closed and started again, three times, each a process of its own.
func started_again() -> void:
	var sim: RefCounted = main.sim
	# Days nobody saved, so that leaving has something to keep.
	var from: int = sim.Year
	sim.PauseAtYear(from + 2)
	sim.Paused = false
	await until(func() -> bool: return sim.Year >= from + 2, 120.0)
	sim.PauseAtYear(0)
	sim.Paused = true
	await wait(1.0)
	var expected := shots + "/expected.json"
	note(expected)
	print("      leaving, and starting again")
	main.queue_free() # leaving the tree saves, as quitting does
	await process_frame
	await process_frame
	child(["--resume", expected])
	child(["--resume", expected]) # the second run ended by the window's close button
	var histories: String = main_world.get_basename() + ".histories"
	var last: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(histories + "/last.json"))
	var latest: String = histories + "/" + last["File"]
	var whole := FileAccess.get_file_as_bytes(latest)
	write(latest, whole.slice(0, whole.size() - 1000))
	child(["--broken", latest])


func child(more: Array) -> void:
	var arguments := ["--path", ProjectSettings.globalize_path("res://"), "-s", "tests/drive.gd", "--", "--world", main_world, "--shots", shots]
	var said := []
	var code := OS.execute(OS.get_executable_path(), arguments + more, said, true)
	for line: String in "".join(said).split("\n"):
		if line.begins_with("ok  ") or line.begins_with("FAIL") or "ERROR" in line or line.begins_with("Saved") or line.begins_with("Autosaved"):
			print("    > ", line.strip_edges())
	check(code == 0, "that run of the game ended well (exit %d)" % code)


## What the next run of the game should find.
func note(path: String) -> void:
	var sim: RefCounted = main.sim
	main_world = ProjectSettings.globalize_path(main.world.path)
	write(path, JSON.stringify({
		"day": sim.Day, "people": sim.People, "name": sim.HistoryName, "level": main.level, "layers": main._layers,
		"speed": sim.SpeedIndex}).to_utf8_buffer())


## The game, started again: it carries the latest history on. Then it plays on and is closed with the window's button.
func resume(path: String) -> void:
	var expected: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(path))
	var sim: RefCounted = main.sim
	await until(func() -> bool: return sim.StateCode == 2 and sim.HasSnapshot, 120.0)
	await wait(1.0)
	check(sim.StateCode == 2 and sim.Paused, "opening the world carries its history on, paused")
	check(sim.Day == int(expected["day"]) and sim.People == int(expected["people"]), "at day %d with %d people (left at %d with %d)" % [sim.Day, sim.People, expected["day"], expected["people"]])
	check(sim.HistoryName == expected["name"], "the history '%s'" % sim.HistoryName)
	check(main.level == int(expected["level"]) and main._layers == int(expected["layers"]) and sim.SpeedIndex == int(expected["speed"]), "with its view, layers and speed")
	check(main.saves.BannerShown and button(main.saves, "New history").visible, "saying so, and offering a new one")
	await shot("31-carried-on")
	var from: int = sim.Year
	sim.PauseAtYear(from + 2)
	sim.Paused = false
	await until(func() -> bool: return sim.Year >= from + 2, 120.0)
	sim.PauseAtYear(0)
	sim.Paused = true
	await wait(1.0)
	note(path)
	print("ALL PASSED" if failures == 0 else "%d FAILED" % failures)
	if failures > 0:
		quit(failures)
		return
	main.notification(Node.NOTIFICATION_WM_CLOSE_REQUEST) # main saves and quits


## The game, started with its latest save damaged: it says so, starts nothing over it and leaves the file as it is.
func broken(path: String) -> void:
	var sim: RefCounted = main.sim
	var before := FileAccess.get_file_as_bytes(path)
	await wait(1.5)
	check("damaged" in main.saves.Message and sim.StateCode == 0, "started with a damaged save: %s" % main.saves.Message.get_slice("\n", 0))
	await shot("32-damaged-at-start")
	button(main.saves, "OK").pressed.emit()
	main.queue_free()
	await process_frame
	await process_frame
	check(FileAccess.get_file_as_bytes(path) == before, "the file is as it was")
	print("ALL PASSED" if failures == 0 else "%d FAILED" % failures)
	quit(failures)


func refused(path: String, says: String, what: String) -> void:
	var sim: RefCounted = main.sim
	var day: int = sim.Day
	var name: String = sim.HistoryName
	var before := FileAccess.get_file_as_bytes(path)
	main._open_history(path)
	await wait(0.3)
	check(says in main.saves.Message, "%s: %s" % [what, main.saves.Message.get_slice("\n", 0)])
	check(sim.StateCode == 2 and sim.Day == day and sim.HistoryName == name and FileAccess.get_file_as_bytes(path) == before,
		"the history goes on and the file is left alone")


func write(path: String, bytes: PackedByteArray) -> String:
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_buffer(bytes)
	file.close()
	return path


## The newest save of this name that isn't an autosave.
func entry(called: String) -> Dictionary:
	for found: Dictionary in main.sim.Saves():
		if found["name"] == called and not found["auto"]: return found
	return {}


## The line of the list for a file.
func row_of(file: String) -> Node:
	for row: Node in main.saves.find_children("*", "PanelContainer", true, false):
		if row.has_meta("file") and String(row.get_meta("file")).get_file() == file.get_file(): return row
	check(false, "the list has a line for %s" % file.get_file())
	return main.saves


## A history in the game: the clock, the inspector on a settlement and on bigger hexes, the switches and the levels.
func history() -> void:
	var sim: RefCounted = main.sim
	DirAccess.make_dir_recursive_absolute(shots)
	main._start_history(1)
	await until(func() -> bool: return sim.StateCode != 1, 60.0)
	check(sim.StateCode == 2, "a history starts: %s" % sim.Status)
	for i in 4:
		key([KEY_1, KEY_2, KEY_3, KEY_4][i])
		check(sim.SpeedIndex == i and not sim.Paused, "key %d sets speed %d" % [i + 1, i])
		await wait(0.3)
	var day: int = sim.Day
	await until(func() -> bool: return sim.Day > day, 10.0)
	check(sim.Day > day, "the days pass")
	sim.PauseAtYear(40)
	await until(func() -> bool: return sim.Year >= 40, 240.0)
	sim.PauseAtYear(0)
	key(KEY_SPACE)
	await wait(0.3)
	day = sim.Day
	await wait(0.5)
	check(sim.Paused and sim.Day == day, "Space pauses, at day %d" % day)
	check(main._totals.visible and main._totals_label.text.begins_with("Year %d" % sim.Year) and "races alive" in main._totals_label.text,
		"the totals bar says: %s" % main._totals_label.text)

	# Go to the biggest settlement on level 3 and click it.
	var towns: Array = sim.Towns()
	var town: Dictionary = towns[0]
	for t: Dictionary in towns:
		if t["people"] > town["people"]: town = t
	var planet: Planet = main.world.planet
	var hex := Vector2i(town["tile"], 3)
	while main.level < 3: key(KEY_E)
	while main.level > 3: key(KEY_Q)
	main.tilt = 0.0
	main._target_tilt = 0.0
	main.turn = 0.0
	main._target_turn = 0.0
	main.px = 110.0 * planet.ball * pow(main.ROOT7, 2)
	main._target_px = main.px
	var spot := planet.position_of(hex)
	main.bring(Vector3(spot.x, spot.y, main.top_of(hex)), main.size / 2.0)
	await wait(0.2)
	click(main.size / 2.0)
	await until(func() -> bool: return "Founded" in main._details.text, 10.0)
	var text: String = main._details.text
	check(main.selected == hex and main._panel.visible, "clicking the settlement selects its hex")
	for wanted: String in [town["name"], "Land of the ", "People: ", "Founded: year ", "Why here: ", "Food: ", "Stores: ", "Buildings: ", "Left on the land", "C on average"]:
		check(wanted in text, "the inspector says '%s'" % wanted)
	await wait(0.2)
	var room: Rect2 = main._panel.get_global_rect()
	check(room.position.x > 700 and room.end.y <= main.size.y - 180, "the inspector fits above the bars, %s" % room)
	await shot("7-town")
	main._scroll.scroll_vertical = 100000
	await wait(0.2)
	check(main._scroll.scroll_vertical > 0 or main._details.size.y <= main._scroll.size.y + 1.0, "the rest of it can be scrolled to")
	await shot("8-town-land")

	# The inspector still names and undoes, with a history there.
	var original := saved()
	var address: String = planet.address_of(hex)
	main._name.grab_focus()
	main._name.text = "Oldtown"
	main.grab_focus()
	await wait(0.2)
	check(saved().get(address, {}).get("Name") == "Oldtown", "a settlement's hex can be named")
	key(KEY_Z, true)
	await wait(0.2)
	check(saved() == original, "and undone")

	# The switches.
	for i in 4:
		var bit: int = main.LAYERS[i][1]
		key([KEY_F1, KEY_F2, KEY_F3, KEY_F4][i])
		check(main._layers & bit == 0 and not main._layer_buttons[bit].button_pressed, "F%d hides %s" % [i + 1, main.LAYERS[i][0]])
	await wait(0.2)
	await shot("9-switched-off")
	for i in 4: key([KEY_F1, KEY_F2, KEY_F3, KEY_F4][i])
	check(main._layers == 31, "and shows them again")

	# Bigger hexes list the settlements inside; a smaller one shows the level 3 hex it is in.
	key(KEY_Q)
	click(main.size / 2.0)
	await wait(0.3)
	check(main.selected.y == 2 and town["name"] in main._details.text and "inside:" in main._details.text, "a level 2 hex lists the settlements inside")
	await shot("10-level2")
	key(KEY_Q)
	click(main.size / 2.0)
	await wait(0.3)
	check(main.selected.y == 1 and town["name"] in main._details.text and "inside:" in main._details.text, "so does a level 1 hex")
	await shot("11-level1")
	for i in 3: key(KEY_E)
	click(main.size / 2.0)
	await until(func() -> bool: return "Left on the land" in main._details.text, 10.0)
	check(main.selected.y == 4 and "Left on the land" in main._details.text, "a level 4 hex tells of the level 3 hex it is in")
	key(KEY_ESCAPE)
	check(not main._panel.visible, "Esc closes the inspector")

	# Running again, with a settlement watched: it goes on answering.
	while main.level > 3: key(KEY_Q)
	main.bring(Vector3(spot.x, spot.y, main.top_of(hex)), main.size / 2.0)
	await wait(0.1)
	click(main.size / 2.0)
	key(KEY_4)
	day = sim.Day
	await wait(2.0)
	check(not sim.Paused and sim.Day > day and "People: " in main._details.text, "the inspector stays up to date while the years pass")


## The Races, Technology and People panels, used as a player would, over the history that history() left running.
func panels() -> void:
	var sim: RefCounted = main.sim
	var dock: Control = main.dock
	key(KEY_ESCAPE)
	sim.PauseAtYear(45)
	await until(func() -> bool: return sim.Year >= 45, 240.0)

	# The top two rows stay clear of the inspector, and help hides behind H and ?.
	check(not main._help.visible, "the help is out of the way")
	key(KEY_H)
	check(main._help.visible, "H shows the help")
	key(KEY_H)
	button(main, " ? ").pressed.emit()
	check(main._help.visible, "and so does the ? button")
	key(KEY_ESCAPE)
	check(not main._help.visible, "Esc puts it away")

	# Held keys move the map only when nothing is being typed or read.
	check(await held_d_moves(), "D rolls the map with nothing open")
	for box: LineEdit in [main._name, main._seed_edit]:
		if box == main._name: click(main.size / 2.0)
		await wait(0.2)
		box.grab_focus()
		check(not await held_d_moves(), "but not while typing in the %s box" % ("name" if box == main._name else "seed"))
		main.grab_focus()
	key(KEY_ESCAPE)

	# Races.
	main._panel_buttons[1].pressed.emit()
	await wait(0.5)
	check(dock.visible and dock.Kind == 1 and not main._brush_bar.visible, "the Races button opens its panel")
	check_room("Races")
	check(not await held_d_moves(), "held keys move nothing while a panel is open")
	var zoomed: float = main._target_px
	for i in 30: wheel(dock.get_global_rect().get_center(), MOUSE_BUTTON_WHEEL_DOWN)
	check(main._target_px == zoomed, "the wheel over a panel doesn\u0027t zoom the planet")
	var table: Tree = shown(dock, "Tree")[0]
	await until(func() -> bool: return rows(table).size() >= 13, 10.0)
	check(rows(table).size() == sim.Races().size(), "a line for each of the %d races" % sim.Races().size())
	table.column_title_clicked.emit(1, MOUSE_BUTTON_LEFT)
	await wait(0.3)
	var people := rows(table).map(func(item: TreeItem) -> int: return int(item.get_text(1).replace(",", "")))
	var ordered := people.duplicate()
	ordered.sort()
	ordered.reverse()
	check(people == ordered and people[0] > 0, "sorted by people: %s" % [people])
	for tab in ["Lives", "Settlements", "Stores", "Work", "Scouting", "Nature", "Everything", "Overview"]:
		button(dock, tab).pressed.emit()
		await wait(0.2)
		check(rows(table).size() >= 13, "the %s columns fill" % tab)
		await shot("12-races-" + tab.to_lower())
	rows(table)[0].select(0)
	await wait(0.3)
	var about: RichTextLabel = shown(dock, "RichTextLabel")[0]
	check("Capital: " in about.text and "Scouts" in about.text, "a race\u0027s line tells of its capital and scouting")
	button(dock, "Fly to capital").pressed.emit()
	await wait(1.5)
	var capital: Vector2i = main._marked
	check(capital.y == 3 and sim.TownAt(capital.x)["capital"], "Fly to capital picks a capital")
	var there: Vector3 = main.to_screen(main.world.planet.position_of(capital), main.top_of(capital))
	check(Vector2(there.x, there.y).distance_to(main.middle()) < 4.0, "and puts it in the middle of what is left of the screen, %.1f px off" % Vector2(there.x, there.y).distance_to(main.middle()))
	check(main.middle().x < dock.position.x, "which is beside the panel")
	await shot("12-races-flown")

	# A hex clicked with a panel open is inspected clear of it.
	click(main.middle())
	await wait(0.5)
	check(main._panel.visible and main._panel.get_global_rect().end.x <= dock.position.x, "a clicked hex is inspected beside the panel, %s" % main._panel.get_global_rect())
	await shot("13-inspected")

	# Technology.
	main._panel_buttons[2].pressed.emit()
	await wait(0.8)
	check(dock.Kind == 2, "switching to Technology")
	check_room("Technology")
	var cards := shown(dock, "ProgressBar").size() + dock.find_children("*", "ProgressBar", true, false).filter(func(b: Control) -> bool: return not b.visible).size()
	check(cards > 40, "the tree has its cards (%d)" % cards)
	var texts := shown(dock, "RichTextLabel")
	var details: RichTextLabel = texts[-1]
	check("Discoveries" in details.text and "Y" in details.text, "with nothing chosen it lists what they have discovered")
	details.meta_clicked.emit("stone_tools")
	await wait(0.3)
	check("Stone Tools" in details.text and "Learned by" in details.text, "a technology says what it does and how it is learned")
	await shot("14-technology")
	button(dock, "Buildings").pressed.emit()
	await wait(0.3)
	var buildings: RichTextLabel = shown(dock, "RichTextLabel").filter(func(t: RichTextLabel) -> bool: return "kinds of building" in t.text)[0]
	check("Still to come" in buildings.text and "built" in buildings.text, "the Buildings view")
	await shot("15-buildings")
	button(dock, "Tree").pressed.emit()

	# People.
	main._panel_buttons[3].pressed.emit()
	await wait(0.8)
	check(dock.Kind == 3, "switching to People")
	check_room("People")
	var list: ItemList = shown(dock, "ItemList")[0]
	await until(func() -> bool: return list.item_count > 0, 10.0)
	check(list.item_count == mini(200, sim.People), "the first 200 of %d people" % sim.People)
	button(dock, ">").pressed.emit()
	await wait(0.6)
	check(shown(dock, "Label").any(func(l: Label) -> bool: return l.text.begins_with("201-")), "and the next page")
	var search: LineEdit = shown(dock, "LineEdit")[0]
	search.grab_focus()
	var faced: Vector2 = main.cam
	var level_was: int = main.level
	for code in [KEY_E, KEY_Q, KEY_W, KEY_A, KEY_T]: key(code)
	check(main.level == level_was and main.cam == faced and not await held_d_moves(), "typing a name moves nothing")
	search.text = "ar"
	search.text_submitted.emit("ar")
	await wait(0.8)
	var found := range(list.item_count).all(func(i: int) -> bool: return list.get_item_text(i).to_lower().split(",")[0].contains("ar"))
	check(list.item_count > 0 and found, "searching by name")
	await shot("16-people")
	# Someone with children, and on to one of them.
	var sorts: OptionButton = shown(dock, "OptionButton").filter(func(o: OptionButton) -> bool: return o.get_item_text(0) == "By name")[0]
	search.text = ""
	search.text_submitted.emit("")
	sorts.select(5)
	sorts.item_selected.emit(5)
	await wait(0.8)
	list.select(0)
	list.item_selected.emit(0)
	var page: RichTextLabel = shown(dock, "RichTextLabel")[-1]
	await until(func() -> bool: return "Children (" in page.text, 10.0)
	var parent: String = page.text.get_slice("[b]", 1).get_slice("[/b]", 0)
	for wanted in ["Now:", "Work", "Health", "Family", "Life", "lifespan"]:
		check(wanted in page.text, "a person\u0027s page says \u0027%s\u0027" % wanted)
	await shot("17-person")
	var child := page.text.get_slice("Children (", 1).get_slice("[url=", 1).get_slice("]", 0)
	page.meta_clicked.emit(child)
	await until(func() -> bool: return "Parents: " in page.text and page.text.get_slice("Parents: ", 1).get_slice("\n", 0).contains(parent), 10.0)
	check(page.text.get_slice("Parents: ", 1).get_slice("\n", 0).contains(parent), "a child\u0027s name leads to them, and back to %s" % parent)
	button(dock, "Back").pressed.emit()
	await until(func() -> bool: return page.text.get_slice("[b]", 1).begins_with(parent), 10.0)
	check(page.text.get_slice("[b]", 1).begins_with(parent), "Back returns to them")
	button(dock, "Fly to them").pressed.emit()
	await wait(1.5)
	check(main._marked_for > 0.0 and main._marked.y == 3, "Fly to them")
	button(dock, "Follow").pressed.emit()
	await until(func() -> bool: return dock.FollowTile >= 0, 10.0)
	await wait(1.5)
	check(dock.Following and main._follow_bar.visible and main._follow_label.text.begins_with("Following "), "Follow: %s" % main._follow_label.text)
	await shot("18-following")
	check(not main._panel.visible, "following puts the inspector away, so that they can be seen")
	click(main.middle())
	await wait(0.5)
	check(main._panel.visible and dock.Following and not main._follow_bar.get_global_rect().intersects(main._panel.get_global_rect()),
		"a hex clicked while following is inspected clear of the line about who is followed")
	key(KEY_ESCAPE)
	check(not dock.visible and main._brush_bar.visible and main.shift == Vector2.ZERO, "Esc closes the panel, and the map comes back to the middle")
	check(dock.Following, "still following with the panel closed")
	var hex := Vector2i(dock.FollowTile, 3)
	await wait(1.0)
	hex = Vector2i(dock.FollowTile, 3)
	there = main.to_screen(main.world.planet.position_of(hex), main.top_of(hex))
	check(Vector2(there.x, there.y).distance_to(main.middle()) < 40.0, "the map stays on them")
	press(main.middle(), true)
	for i in 8: move(main.middle() + Vector2(i * 12, 0), MOUSE_BUTTON_MASK_LEFT, Vector2(12, 0))
	press(main.middle() + Vector2(96, 0), false)
	await wait(0.2)
	check(not dock.Following and not main._follow_bar.visible, "dragging the map stops following")

	# Esc works from inside a text box, the layer keys with a panel open, and painting after one.
	main._panel_buttons[3].pressed.emit()
	await wait(0.3)
	search.grab_focus()
	key(KEY_ESCAPE)
	check(not dock.visible, "Esc closes the panel from inside its search box")
	check(await held_d_moves(), "and the keys move the map again")
	main._panel_buttons[1].pressed.emit()
	key(KEY_F1)
	check(main._layers == 30, "F1 with a panel open")
	key(KEY_F1)
	button(dock, "Close").pressed.emit()
	check(not dock.visible, "the Close button")
	var original := saved()
	main._pick_brush(HexWorld.LANDS.find("Peak"))
	click(main.size / 2.0)
	await wait(0.3)
	check(saved() != original, "painting still works")
	key(KEY_Z, true)
	await wait(0.3)
	check(saved() == original, "and undo")
	main._pick_brush(main.LOOK)


## The event list, the pop-up and pause-on-kind, the history view, and the names on the map.
func events_and_names() -> void:
	var sim: RefCounted = main.sim
	var dock: Control = main.dock

	# The last three things that happened are buttons that go there.
	var lines: Array = main._news_box.get_children().filter(func(b: Button) -> bool: return b.visible)
	check(lines.size() == 3 and main._news_box.is_visible_in_tree(), "three event lines at the bottom left: %s" % [lines.map(func(b: Button) -> String: return b.text)])
	var tile: int = lines[0].get_meta("tile")
	lines[0].pressed.emit()
	await land(tile, "an event line")
	check(main._panel.visible and main._panel.get_global_rect().position.x > main.size.x / 2.0, "and opens the hex, in the inspector")
	await shot("19-line-flown")

	# The list of events.
	main._panel_buttons[4].pressed.emit()
	await wait(1.0)
	check(dock.Kind == 4, "the Events button opens its panel")
	check_room("Events")
	var list: RichTextLabel = shown(dock, "RichTextLabel")[0]
	await until(func() -> bool: return "[url=" in list.text, 10.0)
	var all := list.text.count("[url=")
	check(all > 20, "it lists what has happened, %d lines" % all)
	check(main.middle().x > main._panel.get_global_rect().end.x if main._panel.visible else true, "the planet's middle is clear of the inspector")
	await shot("20-events")
	var shows: Array = shown(dock, "Button").filter(func(b: Button) -> bool: return b.text == "Settlements")
	press_chip(shows[0])
	await wait(0.3)
	check(list.text.count("[url=") != all and not " found " in list.text, "a kind can be left out")
	press_chip(shows[0])
	var race: OptionButton = shown(dock, "OptionButton")[0]
	race.select(1)
	race.item_selected.emit(1)
	await wait(0.3)
	var called: String = race.get_item_text(1)
	var rows := list.text.split("\n", false)
	check(rows.size() > 0 and Array(rows).all(func(row: String) -> bool: return called in row), "one race only: %d lines of the %s" % [rows.size(), called])
	race.select(0)
	race.item_selected.emit(0)
	press_chip(button(dock, "Important"))
	await wait(0.3)
	check(list.text.count("[url=") > 0 and list.text.count("[url=") < all, "only the important ones: %d" % list.text.count("[url="))
	press_chip(button(dock, "Important"))
	await wait(0.3)

	# Choosing one goes there.
	var seq := list.text.get_slice("[url=", 3).get_slice("]", 0)
	var wanted := -1
	for told: Dictionary in told_events():
		if str(told["seq"]) == seq: wanted = told["tile"]
	list.meta_clicked.emit(seq)
	await land(wanted, "a line of the list")
	check(main._panel.visible and dock.Kind == 4 and main.selected == Vector2i(wanted, 3), "and opens the hex with the list still there")
	check(not main._panel.get_global_rect().has_point(main.middle()) and not dock.get_global_rect().has_point(main.middle()), "neither covers the place")
	await shot("21-event-flown")

	# Pause on a kind: the history halts on its day, says why, and goes on when asked.
	var chips: Array = shown(dock, "Button").filter(func(b: Button) -> bool: return b.text == "Discovery")
	press_chip(chips[1])
	sim.PauseAtYear(0)
	sim.Paused = false
	main._set_speed(3)
	await until(func() -> bool: return sim.Paused and not sim.PausedFor().is_empty(), 120.0)
	var why: Dictionary = sim.PausedFor()
	check(sim.Paused and why.get("category", -1) == 4, "paused on a discovery: %s" % why.get("text", "nothing"))
	await wait(0.5)
	check(main._toast.visible and main._toast_button.text.begins_with("Paused: "), "a pop-up says why: %s" % main._toast_button.text)
	var day: int = sim.Day
	check(day == why.get("day", -1), "on the very day of it")
	await wait(0.5)
	check(sim.Day == day, "and it stays there")
	await shot("22-paused-on-kind")
	main._toast_button.pressed.emit()
	await land(why.get("tile", -1), "the pop-up")
	press_chip(chips[1])
	main._set_speed(3)
	sim.PauseAtYear(sim.Year + 3)
	await wait(2.0)
	check(sim.Day > day, "it goes on once asked")

	# The whole world's history, and its timeline.
	main._panel_buttons[5].pressed.emit()
	await wait(1.5)
	check(dock.Kind == 5, "the History button opens its panel")
	check_room("History")
	var timeline: Control = dock.find_child("Timeline", true, false)
	await shot("23-history")
	var room := timeline.get_global_rect()
	check(room.end.y <= dock.get_global_rect().end.y + 1.0, "the timeline is all on the panel")
	var marks: Array = told_events().filter(func(e: Dictionary) -> bool: return e["kind"] == "Arrival")
	var there: Vector2 = room.position + Vector2(82.0 + (room.size.x - 92.0) * marks[-1]["day"] / (360.0 * sim.Year), 7 * 19 + 9.5)
	click(there)
	await wait(0.3)
	check(dock.Kind == 4, "a mark on the timeline goes to the list of events")
	await land(main.selected.x, "a mark on the timeline")
	check(told_events().any(func(e: Dictionary) -> bool: return e["tile"] == main.selected.x), "at the event's place")
	key(KEY_ESCAPE)
	check(not dock.visible, "Esc closes it")
	key(KEY_ESCAPE)
	await wait(0.3)

	# Names: none overlapping, none from the far side, the player's own first.
	var chosen: int = -1
	for t: Dictionary in sim.Towns():
		if t["capital"]: chosen = t["tile"]
	main.show_place(chosen)
	await wait(2.0)
	var address: String = main.world.planet.address_of(Vector2i(chosen, 3))
	var original := saved()
	main._name.grab_focus()
	main._name.text = "My Own Place"
	main.grab_focus()
	key(KEY_ESCAPE)
	for view: Array in [["close", 45.0], ["region", 14.0], ["planet", 0.0]]:
		main._target_px = main._whole_planet_px() if view[1] == 0.0 else view[1] * main.world.planet.ball * pow(main.ROOT7, 2)
		main._anchor_at = Vector3.INF
		await wait(1.5)
		var labels: Array = main.names.placed
		var clash := 0
		var behind := 0
		for i in labels.size():
			for j in range(i + 1, labels.size()):
				if labels[i]["rect"].intersects(labels[j]["rect"]): clash += 1
			var hex := Vector2i(labels[i]["tile"], 3)
			if labels[i]["kind"] == "town" and main.to_screen(main.world.planet.position_of(hex), main.top_of(hex)).z <= 0.12: behind += 1
		var kinds := {}
		for label: Dictionary in labels: kinds[label["kind"]] = kinds.get(label["kind"], 0) + 1
		check(labels.size() > 1 and clash == 0 and behind == 0, "%s: names %s, %d overlapping, %d from behind the ball" % [view[0], kinds, clash, behind])
		check(labels.any(func(l: Dictionary) -> bool: return l["text"] == "My Own Place"), "%s: the player's name is there" % view[0])
		if view[0] == "planet": check(kinds.get("race", 0) > 0, "races are named from afar")
		await shot("24-names-" + view[0])
	# Turned to each race in turn, from afar, it is named.
	var seen := {}
	for faced: Dictionary in main.names._races:
		main.cam = faced["at"]
		await wait(0.2)
		for label: Dictionary in main.names.placed:
			if label["kind"] == "race": seen[label["text"]] = true
	check(seen.size() == main.names._races.size(), "each of the %d races is named when it is faced, %d were" % [main.names._races.size(), seen.size()])
	check(saved().get(address, {}).get("Name") == "My Own Place", "the name is saved as before")
	key(KEY_F5)
	await wait(0.3)
	check(main.names.placed.size() > 0 and main.names.placed.all(func(l: Dictionary) -> bool: return l["kind"] == "mine"), "F5 hides all but the player's own")
	key(KEY_F5)
	key(KEY_Z, true)
	await wait(0.3)
	check(saved() == original, "undo takes the name away")


## Everything that has happened, as the list and the pop-ups have it.
func told_events() -> Array:
	return main.sim.Events()


## Waits for the glide and checks that the hex ends in the middle of what is free of the screen.
func land(tile: int, from: String) -> void:
	await wait(2.5)
	var hex := Vector2i(tile, 3)
	var there: Vector3 = main.to_screen(main.world.planet.position_of(hex), main.top_of(hex))
	var off := Vector2(there.x, there.y).distance_to(main.middle())
	check(tile >= 0 and main.level == 3 and off < 4.0, "%s lands on its hex, %.1f px off" % [from, off])


func press_chip(chip: Button) -> void:
	chip.button_pressed = not chip.button_pressed
	chip.pressed.emit()


## Whether holding D rolls the map.
func held_d_moves() -> bool:
	main._spinning = false
	await process_frame
	var before: Vector2 = main.cam
	var event := InputEventKey.new()
	event.physical_keycode = KEY_D
	event.keycode = KEY_D
	event.pressed = true
	Input.parse_input_event(event)
	Input.flush_buffered_events()
	await wait(0.15)
	var up := event.duplicate()
	up.pressed = false
	Input.parse_input_event(up)
	Input.flush_buffered_events()
	await process_frame
	return main.cam.distance_to(before) > 0.001


## The panel is on the screen, clear of the top rows and the clock, with a good part of the planet beside it.
func check_room(called: String) -> void:
	var room: Rect2 = main.dock.get_global_rect()
	check(room.position.x >= main.size.x * 0.4 and room.position.y >= 90.0 and room.end.x <= main.size.x and room.end.y <= main._clock_bar.get_global_rect().position.y,
		"%s fits at %s: %s" % [called, main.size, room])


func shown(under: Node, type: String) -> Array:
	return under.find_children("*", type, true, false).filter(func(n: Control) -> bool: return n.is_visible_in_tree())


func button(under: Node, text: String) -> Button:
	for found: Button in shown(under, "Button"):
		if found.text == text: return found
	check(false, "there is a button \u0027%s\u0027" % text)
	return Button.new()


func rows(table: Tree) -> Array:
	return table.get_root().get_children() if table.get_root() else []


## Waits until something is so, or gives up after so many seconds.
func until(so: Callable, seconds: float) -> void:
	var end := Time.get_ticks_msec() + int(seconds * 1000.0)
	while not so.call() and Time.get_ticks_msec() < end: await process_frame


func saved() -> Dictionary:
	return JSON.parse_string(FileAccess.get_file_as_string(main.world.path))["Edits"]


func check(ok: bool, what: String) -> void:
	print("%s  %s" % ["ok  " if ok else "FAIL", what])
	if not ok: failures += 1


## How many pixels something pick() found is from a point on the screen.
func off_by(there: Vector3, screen: Vector2) -> float:
	var on_screen: Vector3 = main.to_screen(Vector2(there.x, there.y), there.z)
	return Vector2(on_screen.x, on_screen.y).distance_to(screen)


## How many of a grid of points on the screen aren't where what's found there would be drawn.
func round_trips() -> int:
	var wrong := 0
	for x in range(380, 900, 13):
		for y in range(140, 660, 13):
			var there: Vector3 = main.pick(Vector2(x, y))
			if there.is_finite() and off_by(there, Vector2(x, y)) > 0.2: wrong += 1
	if wrong > 0: print("      %d wrong" % wrong)
	return wrong


func wait(seconds: float) -> void:
	await create_timer(seconds).timeout


func shot(called: String) -> void:
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("%s/%s.png" % [shots, called])


func move(at: Vector2, buttons := 0, relative := Vector2.ZERO) -> void:
	var event := InputEventMouseMotion.new()
	event.position = at
	event.relative = relative
	event.button_mask = buttons
	root.push_input(event, true)


func press(at: Vector2, down: bool, button := MOUSE_BUTTON_LEFT) -> void:
	move(at)
	var event := InputEventMouseButton.new()
	event.position = at
	event.button_index = button
	event.pressed = down
	root.push_input(event, true)


func click(at: Vector2) -> void:
	press(at, true)
	press(at, false)


func wheel(at: Vector2, button: MouseButton) -> void:
	press(at, true, button)
	press(at, false, button)


func key(code: Key, ctrl := false) -> void:
	for down in [true, false]:
		var event := InputEventKey.new()
		event.keycode = code
		event.ctrl_pressed = ctrl
		event.pressed = down
		root.push_input(event, true)
