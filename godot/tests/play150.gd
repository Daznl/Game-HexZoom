extends SceneTree
## Plays a history in the real game to year 150, the way a player would watch it: close and tilted on the biggest settlement, with its
## inspector open. Says how long frames took up to years 1, 100 and 150, saves a picture at each, and checks that the history is byte for
## byte the one `hexzoom history` gives.
##   godot --path godot -s tests/play150.gd -- --world COPY.json --ref FOLDER --out FOLDER [--uncapped yes] [--panels yes] [--size 2560x1400]
## --panels yes: the Races, Technology and People panels are all asked for from start to end, and used all the way (switched,
## filtered, sorted, someone opened and followed); pictures of each at years 10, 100 and 150, and how long the People list takes to answer.
## The history must still be byte for byte the same. The history also pauses on foundings, first contacts and discoveries and is
## sent on again, and frames are timed with each panel open and the names showing.
## --ref: `hexzoom history --world COPY.json --seed 1 --years 150 --pictures no --out FOLDER`, from that same copy. Needs a display.
## --uncapped yes turns vsync off, so a frame's real cost shows and not the screen's beat.

# the year, how many years of frames before it to count, and the speed to get there (0 slow: a year in 5 seconds; 3 max)
const MARKS := [[1, 1.0, 0], [100, 2.0, 3], [150, 1.0, 3]]
const YOUNG := [10, 1.0, 3] # a young world, for the panels' pictures
const FILES := ["timeline.txt", "timeline.csv", "timeline-events.csv"]

var main: Control
var sim: RefCounted
var failures := 0
var panels := false
var random := RandomNumberGenerator.new()
var used := 0 # things done with the panels while the history ran
var pauses := 0 # times it halted on a kind of event and was sent on
var _last_use := "" # what was last done with the panels, for a slow frame's line
var _gc := 0.0
const PAUSE_ON := (1 << 0) | (1 << 3) | (1 << 4) # settlements, first contacts, discoveries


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
	panels = _args("--panels", "") == "yes"
	random.seed = 5
	var size := _args("--size", "")
	if size != "":
		var wanted := Vector2i(int(size.split("x")[0]), int(size.split("x")[1]))
		DisplayServer.window_set_flag(DisplayServer.WINDOW_FLAG_BORDERLESS, true)
		DisplayServer.window_set_size(wanted)
		DisplayServer.window_set_position(DisplayServer.screen_get_position())
		for i in 30: await process_frame
		_check(main.size == Vector2(wanted), "window size is %s" % main.size)
	main._spinning = false
	sim = main.sim
	main._start_history(1)
	while sim.StateCode == 1: await process_frame

	var began := Time.get_ticks_msec()
	var longest := 0.0
	print("%-34s %7s %8s %8s %8s %8s" % ["frames (ms)", "count", "mean", "p95", "p99", "max"])
	var marks := MARKS.duplicate()
	if panels:
		marks.insert(1, YOUNG)
		main.dock.AskEverything = true
		sim.PauseOn = PAUSE_ON
	var next_use := 0
	for mark: Array in marks:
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
			var gc: float = sim.GcMilliseconds
			if ms > 40.0:
				print("  slow frame: %.0f ms in year %d, panel %d, after '%s'; garbage collection %.0f ms of it" % [ms, sim.Year, main.dock.Kind, _last_use, gc - _gc])
			_gc = gc
			_last_use = ""
			if panels and sim.Paused and not sim.PausedFor().is_empty():
				pauses += 1
				sim.Paused = false
				last = Time.get_ticks_usec()
			if panels and sim.HasSnapshot and Time.get_ticks_msec() >= next_use:
				next_use = Time.get_ticks_msec() + 700
				_use()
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
		if panels and year > 1: await _look(out, year)
		print("  year %d: %d people, %d settlements, %d races alive; inspector: %s" % [
			sim.Year, sim.People, sim.SettlementCount, sim.RacesAlive, "settlement shown" if "People: " in main._details.text else "no settlement"])
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("%s/play-year%03d.png" % [out, year])
	if panels:
		_check(used > 40, "the panels were used %d times while it ran" % used)
		_check(pauses > 40, "it halted on a kind of event and went on %d times" % pauses)
		_check(sim.Events().size() > 500, "%d events were told of" % sim.Events().size())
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


## One thing done with the panels, as the history runs.
func _use() -> void:
	used += 1
	var dock: Control = main.dock
	_last_use = "using panel %d" % dock.Kind
	if dock.Kind == 0 or random.randf() < 0.25:
		dock.Open(random.randi_range(1, 5))
		_last_use = "opening panel %d" % dock.Kind
	elif dock.Kind == 4:
		var options := ["Important", "Gather", "Settlements", "Hunger", "Lost scouts"]
		var chips := _shown("Button").filter(func(b: Button) -> bool: return b.text == options[random.randi_range(0, 1)])
		if not chips.is_empty():
			chips[0].button_pressed = not chips[0].button_pressed
			chips[0].pressed.emit()
	elif dock.Kind == 5:
		pass # its graphs and timeline redraw by themselves
	elif dock.Kind == 1:
		var table: Tree = _shown("Tree")[0]
		var tabs := ["Overview", "Lives", "Settlements", "Stores", "Work", "Scouting", "Nature", "Everything"]
		_press(tabs[random.randi_range(0, tabs.size() - 1)])
		table.column_title_clicked.emit(random.randi_range(0, 3), MOUSE_BUTTON_LEFT)
		var root_item := table.get_root()
		if root_item and root_item.get_first_child() and random.randf() < 0.5: root_item.get_first_child().select(0)
	elif dock.Kind == 2:
		var race: OptionButton = _shown("OptionButton")[0]
		if race.item_count > 0:
			var chosen := random.randi_range(0, race.item_count - 1)
			race.select(chosen)
			race.item_selected.emit(chosen)
		_press("Buildings" if random.randf() < 0.5 else "Tree")
	else:
		var options := _shown("OptionButton")
		var list: ItemList = _shown("ItemList")[0]
		var roll := random.randf()
		if roll < 0.35:
			var box: OptionButton = options[random.randi_range(0, options.size() - 1)]
			if box.item_count > 0:
				var chosen := random.randi_range(0, box.item_count - 1)
				box.select(chosen)
				box.item_selected.emit(chosen)
		elif roll < 0.45: _press("Reset")
		elif list.item_count > 0:
			var row := random.randi_range(0, list.item_count - 1)
			list.select(row)
			list.item_selected.emit(row)
			if random.randf() < 0.3: _press("Follow")


## A picture of each panel over the history as it stands, and how long the People list takes to answer.
func _look(out: String, year: int) -> void:
	var dock: Control = main.dock
	dock.StopFollowing()
	main._panel.visible = false
	main.selected = Vector2i.ZERO
	dock.Open(1)
	await _settle()
	_press("Overview")
	await _settle()
	await _save("%s/races-year%03d.png" % [out, year])
	dock.Open(2)
	await _settle()
	_press("Tree")
	var race: OptionButton = _shown("OptionButton")[0]
	race.select(0)
	race.item_selected.emit(0)
	await _settle()
	await _save("%s/technology-year%03d.png" % [out, year])
	_press("Buildings")
	await _settle()
	await _save("%s/buildings-year%03d.png" % [out, year])
	_press("Tree")
	dock.Open(3)
	await _settle()
	_press("Reset")
	var everyone: OptionButton = _shown("OptionButton")[0]
	everyone.select(0)
	everyone.item_selected.emit(0)
	await _settle()
	var list: ItemList = _shown("ItemList")[0]
	var sorts: OptionButton = _shown("OptionButton").filter(func(o: OptionButton) -> bool: return o.get_item_text(0) == "By name")[0]
	for way in [["most children", 5], ["by name", 0], ["highest level", 4]]:
		var before := _rows(list)
		var began := Time.get_ticks_usec()
		sorts.select(way[1])
		sorts.item_selected.emit(way[1])
		var longest := 0.0
		var last := began
		# in a small world two orders can be the same, and then there is no change to wait for
		var patience := 5000000 if sim.People > 1000 else 500000
		while (list.item_count == 0 or _rows(list) == before) and Time.get_ticks_usec() - began < patience:
			await process_frame
			var now := Time.get_ticks_usec()
			longest = maxf(longest, (now - last) / 1000.0)
			last = now
		var took := (Time.get_ticks_usec() - began) / 1000.0
		print("  year %d, %d people: sorted %s in %.0f ms (longest frame %.1f ms)" % [year, sim.People, way[0], took, longest])
		_check(list.item_count == mini(200, sim.People) and (sim.People <= 1000 or took < 2000.0), "the list answers, %d rows" % list.item_count)
	list.select(0)
	list.item_selected.emit(0)
	await _settle()
	await _save("%s/people-year%03d.png" % [out, year])
	_press("Follow")
	await _settle()
	await _settle()
	await _save("%s/following-year%03d.png" % [out, year])
	dock.StopFollowing()

	dock.Open(4)
	await _settle()
	await _save("%s/events-year%03d.png" % [out, year])
	dock.Open(5)
	await _settle()
	await _settle()
	await _save("%s/history-year%03d.png" % [out, year])
	dock.Close()

	# Frames with each panel open, the names showing, close on the biggest settlement.
	_aim()
	main._panel.visible = false
	main.selected = Vector2i.ZERO
	for kind in 6:
		if kind == 0: dock.Close()
		else: dock.Open(kind)
		await _settle()
		_check(main.names.placed.size() > 0 or year < 10, "%d names showing" % main.names.placed.size())
		await _time("year %d, %s" % [year, ["no panel", "Races", "Technology", "People", "Events", "History"][kind]])
	dock.Close()
	# And the names at their most: the whole planet, and a region.
	for view: Array in [["region", 14.0], ["planet", 0.0]]:
		main._target_px = main._whole_planet_px() if view[1] == 0.0 else view[1] * main.world.planet.ball * pow(main.ROOT7, 2)
		main._anchor_at = Vector3.INF
		await _settle()
		await _settle()
		await _time("year %d, %s, %d names" % [year, view[0], main.names.placed.size()])
		await _save("%s/names-%s-year%03d.png" % [out, view[0], year])
		main.names.shown = false
		await _time("year %d, %s, names off" % [year, view[0]])
		main.names.shown = true


func _time(what: String) -> void:
	var times: Array[float] = []
	await process_frame
	var last := Time.get_ticks_usec()
	for i in 300:
		await process_frame
		var now := Time.get_ticks_usec()
		times.append((now - last) / 1000.0)
		last = now
	_report(what, times)


func _rows(list: ItemList) -> PackedStringArray:
	var texts := PackedStringArray()
	for i in list.item_count: texts.append(list.get_item_text(i))
	return texts


func _settle() -> void:
	var end := Time.get_ticks_msec() + 900
	while Time.get_ticks_msec() < end: await process_frame


func _save(path: String) -> void:
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(path)


func _shown(type: String) -> Array:
	return main.dock.find_children("*", type, true, false).filter(func(n: Control) -> bool: return n.is_visible_in_tree())


func _press(text: String) -> void:
	for found: Button in _shown("Button"):
		if found.text == text and not found.disabled:
			if found.toggle_mode: found.button_pressed = not found.button_pressed
			found.pressed.emit()
			return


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
