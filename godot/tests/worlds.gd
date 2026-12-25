extends SceneTree
## Makes a new world from the Worlds screen, watches it being made, and takes pictures. Give it a copy of a world in an
## empty folder of its own (the new world is saved there):  --world COPY.json --shots FOLDER

var _game: Control


func _initialize() -> void:
	_game = load("res://main.tscn").instantiate()
	root.add_child(_game)
	_run.call_deferred()


func _run() -> void:
	var arguments := OS.get_cmdline_user_args()
	var shots: String = arguments[arguments.find("--shots") + 1]
	await _until(func() -> bool: return _game.loaded)
	_game.worlds.open(_game.world.path)
	_game.worlds._seed.text = "42"
	await _shot(shots, "menu")
	var started := Time.get_ticks_msec()
	_game.worlds._create()
	var taken := {}
	var worst := 0.0
	while not (_game.loaded and _game.worlds._made):
		await process_frame
		worst = maxf(worst, Performance.get_monitor(Performance.TIME_PROCESS))
	print("made radius %d in %d ms (%d ms of it the planet), %d pictures" % [_game.world.planet.radius,
		Time.get_ticks_msec() - started, _game.world.build_ms, _game.world.bridge().FrameCount()])
	var bridge: RefCounted = _game.world.bridge()
	for i in bridge.FrameCount():
		var title: String = bridge.FrameTitle(i)
		taken[title] = i
	var n := 0
	for title: String in taken:
		bridge.FrameImage(taken[title]).save_png("%s/step%02d.png" % [shots, n])
		n += 1
	await create_timer(2.0).timeout
	await _shot(shots, "watching")
	_game.worlds.close()
	await create_timer(2.0).timeout
	await _shot(shots, "planet")
	var frames := Engine.get_frames_drawn()
	await create_timer(3.0).timeout
	print("planet drawn at %.0f frames a second" % ((Engine.get_frames_drawn() - frames) / 3.0))
	_game.change_level(3)
	_game.zoom_by(20.0, _game.size / 2)
	await create_timer(2.0).timeout
	await _shot(shots, "close")
	frames = Engine.get_frames_drawn()
	await create_timer(3.0).timeout
	print("close up on level %d at %.0f frames a second" % [_game.level, (Engine.get_frames_drawn() - frames) / 3.0])
	# A history on it.
	_game._start_history(1)
	started = Time.get_ticks_msec()
	await _until(func() -> bool: return _game.sim.StateCode >= 2)
	_game._set_speed(3)
	print("history state %d after %d ms" % [_game.sim.StateCode, Time.get_ticks_msec() - started])
	await create_timer(30.0).timeout
	await _shot(shots, "history")
	print(_game._clock_label.text)
	quit()


func _until(done: Callable) -> void:
	while not done.call(): await process_frame


func _shot(folder: String, name: String) -> void:
	await process_frame
	await process_frame
	root.get_texture().get_image().save_png("%s/%s.png" % [folder, name])
