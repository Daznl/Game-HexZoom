extends Control
## Hex Zoom: E and Q to go down and up the levels, scroll to zoom, drag to roll the planet, right-drag to tilt and turn the
## view, click to inspect, pick a land to paint.
## Hexes are Vector2i(number, level), as in Planet.

const ROOT7 := 2.6457513
const LOOK := -1
const ERASE := -2
const GOLD := Color(1.0, 0.82, 0.25)
const VERSIONS := 4 # pictures of each land, so the same one isn't on every hex. The shader picks by the hex's number.
const WIDE := 2048 # how wide the textures of lands are
const LIFT := 5.5e-6 # how far a metre of height sticks out, for a ball 1 big. The real Earth's is 1.6e-7: we'd see nothing.
const STEEPEST := 1.2 # the furthest the view tilts close up, in radians from straight down
const STEEPEST_FAR := 0.45 # and with the whole planet showing, where tilting would only roll it

var world := HexWorld.new()
var cam := Vector2.ZERO # what's in the middle of the screen, at sea level: level 1 hexes east and north of hex 0
var tilt := 0.85 # how far the view leans, in radians from straight down: see leaning()
var relief := 1.0 # how much taller or flatter than LIFT says the player wants it
var turn := 0.0 # how far it's turned round, in radians anticlockwise
var px := 300.0 # the ball's radius in pixels
var level := 1 # the level shown. Only E and Q change it: zooming doesn't.
var brush := LOOK
var hover := Vector2i.ZERO
var selected := Vector2i.ZERO

var _target_px := 300.0
var _target_tilt := 0.85
var _target_turn := 0.0
var _anchor := Vector2.ZERO # the screen position that stays still while zooming, tilting and turning
var _anchor_at := Vector3.INF # what's there: see pick(). INF means nothing but space.
var _sides: Array = range(6).map(func(side: int) -> Vector2: return Vector2.from_angle(side * PI / 3))
var _samples := 4 # looks per pixel: see _process
var _slow := 0.0 # how long frames have been taking too long
var _spinning := true # until something is pressed
var _grabbed := Vector3.INF # the spot being dragged
var _mouse := Vector2.ZERO
var _mouse_over := false
var _pressed := false
var _dragging := false
var _press_at := Vector2.ZERO
var _last_painted := Vector2i.ZERO
var _undo: Array = [] # [address, the edit before]

var _material := ShaderMaterial.new()
var _overlay := Control.new()
var _status := Label.new()
var _panel := PanelContainer.new()
var _title := Label.new()
var _details := Label.new()
var _name := LineEdit.new()
var _scroll := ScrollContainer.new() # the inspector's text: a settlement says more than fits
var _totals := PanelContainer.new()
var _totals_label := Label.new()
var _watched := -1 # the level 3 hex the simulation is asked about
var _brushes := {}
var _lands: Array[ImageTexture] = [] # each level's land texture, then their river and resource ones, then their heights
var _sent := -1 # the world.generation whose rivers, resources and shores the shader has
var _map := ColorRect.new()
var loaded := false # the planet has been made and shown. Until then nothing reacts.
var _reloading := false # world.start_reload() is working: see _process

# The race simulation, which runs on its own thread (SimHost.cs). The game only ever reads the finished snapshot Poll() takes.
const SPEEDS := ["Slow", "Normal", "Fast", "Max"]
const SPEED_KEYS := [KEY_1, KEY_2, KEY_3, KEY_4]
var sim: RefCounted = load("res://SimHost.cs").new()
var _clock_label := Label.new()
var _sim_note := Label.new() # progress while the races are made, and why a history stopped
var _news_box := VBoxContainer.new() # the last three things that happened, each a button that goes there
var _toast := PanelContainer.new() # something important, or what the history is paused for
var _toast_button := Button.new()
var _toast_left := 0.0 # seconds it has still to show
var _toast_tile := -1
var _paused_for := -1 # the event shown because the history is paused for it
var _seed_edit := LineEdit.new()
var _pause_button := Button.new()
var _speed_buttons: Array[Button] = []
var _news: Array = [] # as SimHost.TakeEvents gives them
var names: RefCounted = load("res://map_names.gd").new()
var _names_button := Button.new()
var _sim_state := 0 # what sim.StateCode said last time: 0 nothing, 1 starting, 2 running, 3 failed
var _auto_history := -1 # --history SEED: start one as soon as the planet is shown
var _auto_speed := -1 # --speed slow|normal|fast|max
var _auto_stop_year := 0 # --stop-year N: pause there

# What is drawn of a history, and what can be switched off. The bits are the shader's `layers`.
const SIZES := ["camp", "village", "town", "city", "great city"]
const LAYERS := [["Borders", 1, KEY_F1], ["Settlements", 2, KEY_F2], ["Roads", 4, KEY_F3], ["Resources", 8, KEY_F4], ["Animals", 16, KEY_F6]]
# The settlements are drawn by art-source/make_settlements.py: a picture for each size, a mask of its roofs (which take the race's colour), a pennant.
const SETTLEMENT_ART := ["Camp", "Village", "Town", "City", "GreatCity", "CampMask", "VillageMask", "TownMask", "CityMask", "GreatCityMask", "Capital"]
var _layers := 31
var _layer_buttons := {}
var _folk_sent := -1 # the sim.FolkVersion the shader has

# The Races, Technology and People panels (godot/panels). While one is open the map sits beside it.
const PANELS := [["Races", 1], ["Technology", 2], ["People", 3], ["Events", 4], ["History", 5]]
const EVENTS_PANEL := 4
const INSPECTOR := 356.0 # the inspector's right edge, beside a panel
const TOP := 96.0 # below the two top rows
var dock: PanelContainer = load("res://panels/PanelDock.cs").new()
var saves: Control = load("res://panels/SavesMenu.cs").new() # saved histories, messages and the "carried on" banner
var worlds: Control = load("res://worlds.gd").new() # making and opening worlds
var _quiet_feed := false # just loaded: what comes is the past, not news
var _view_due := 0.0 # seconds until the screen's state is noted again, for saves
var _note_left := 0.0 # seconds a note about saving has still to show
var _quitting := false
var shift := Vector2.ZERO # the planet's middle, in pixels from the screen's
var _panel_buttons := {}
var _brush_bar := PanelContainer.new()
var _clock_bar := PanelContainer.new()
var _help := PanelContainer.new()
var _follow_bar := PanelContainer.new()
var _follow_label := Label.new()
var _inspector_wanted := true # false just after a panel opens, so the inspector doesn't sit on the planet until a hex is clicked
var _flying := Vector2i.ZERO # the hex the map is gliding to
var _followed := false
var _marked := Vector2i.ZERO # the hex just flown to, ringed for a moment
var _marked_for := 0.0


func _ready() -> void:
	focus_mode = Control.FOCUS_ALL
	mouse_entered.connect(func() -> void: _mouse_over = true)
	mouse_exited.connect(func() -> void: _mouse_over = false)
	resized.connect(func() -> void: _samples = 4) # a smaller window may be able to keep up again
	_build_map()
	_build_ui()
	_build_clock()
	_build_layers()
	_build_dock()
	_build_saves()
	add_child(worlds)
	worlds.open_chosen.connect(_switch_world)

	var arguments := OS.get_cmdline_user_args()
	var at := arguments.find("--world")
	world.path = arguments[at + 1] if at >= 0 and at + 1 < arguments.size() else "user://world.json"
	var wanted := arguments.find("--history")
	if wanted >= 0 and wanted + 1 < arguments.size(): _auto_history = int(arguments[wanted + 1])
	wanted = arguments.find("--speed")
	if wanted >= 0 and wanted + 1 < arguments.size(): _auto_speed = maxi(0, SPEEDS.find(arguments[wanted + 1].capitalize()))
	wanted = arguments.find("--stop-year")
	if wanted >= 0 and wanted + 1 < arguments.size(): _auto_stop_year = int(arguments[wanted + 1])
	if not FileAccess.file_exists(world.path) and not world.create(randi() % 1000000):
		return _fail("Couldn't save a new world to %s." % world.path)
	sim.SetWorld(ProjectSettings.globalize_path(world.path)) # saves go in a folder beside the world file
	get_tree().auto_accept_quit = false # closing the window saves first: see _quit
	# The planet is made on another thread: see _process.
	_map.visible = false
	_status.text = "Making the planet..."
	world.start_reload()
	_reloading = true

	var timer := Timer.new()
	timer.wait_time = 0.5
	timer.timeout.connect(_check_for_changes)
	add_child(timer)
	timer.start()


func _exit_tree() -> void:
	sim.End() # saves what is new, and the simulation's thread stops after the day it is in


func _notification(what: int) -> void:
	if what == NOTIFICATION_WM_CLOSE_REQUEST: _quit()


## Saves the running history before the game goes, saying so while it does.
func _quit() -> void:
	if _quitting: return
	_quitting = true
	if sim.StateCode == 2:
		_note_view()
		_note_save("Saving the history...", false, INF)
		await get_tree().process_frame
		await get_tree().process_frame
	sim.End()
	get_tree().quit()


## Leaves this world for another, saving its history first. watch: show it being made.
func _switch_world(path: String, watch: bool) -> void:
	if _reloading: return
	if sim.StateCode != 0:
		_note_view()
		_stop_history("")
	dock.Close()
	dock.StopFollowing()
	saves.HideBanner()
	_clear_history_view()
	world = HexWorld.new()
	world.path = path
	sim.SetWorld(ProjectSettings.globalize_path(path))
	loaded = false
	_sent = -1
	_undo.clear()
	selected = Vector2i.ZERO
	hover = Vector2i.ZERO
	_flying = Vector2i.ZERO
	_marked = Vector2i.ZERO
	_show_selected()
	level = 1
	cam = Vector2.ZERO
	_spinning = true
	_map.visible = false
	_status.text = "Making the planet..."
	if watch:
		world.bridge().Record = true
		worlds.watch(world.bridge())
	world.start_reload()
	_reloading = true


func _fail(message: String) -> void:
	_status.text = message
	set_process(false)
	mouse_filter = Control.MOUSE_FILTER_IGNORE


## Shows edits made with the hexzoom command while the game is running. Reading them happens on another thread, as another
## seed or size means a whole new planet.
func _check_for_changes() -> void:
	if loaded and not _reloading and world.file_changed():
		world.start_reload()
		_reloading = true


## When world.start_reload() is done, shows what it found. Returns false while it's still working.
func _finish_reload() -> bool:
	if world.busy(): return false
	_reloading = false
	world.bridge().Record = false
	worlds.made()
	if not loaded:
		if not world.changed or world.planet == null:
			_fail("%s isn't a world file." % world.path)
			return false
		print("Made the planet in %d ms" % world.build_ms)
		loaded = true
		_map.visible = true
		_upload()
		px = _whole_planet_px()
		_target_px = px
		if _auto_history >= 0: _start_history(_auto_history)
		elif sim.LatestSave() != "": _open_history(sim.LatestSave(), true) # carry on where the world was left
	elif world.changed:
		_undo.clear()
		level = mini(level, world.planet.levels)
		if world.generation != _sent and sim.StateCode != 0: # another planet: the history was of the old one
			_stop_history("The world changed, so its history was stopped.")
		_upload()
		_show_selected()
	return true


@warning_ignore("integer_division")
func _upload() -> void:
	var planet := world.planet
	var fresh := world.generation != _sent # the generated world is new, not just an edit
	_sent = world.generation
	for i in planet.levels:
		# Hex n is at (n % WIDE, n / WIDE). Every hex is worked out by the shader, so only what's in each is sent: its land
		# and height (which edits change), and its river, resource and shore (which they don't, so they're sent once per world).
		var size := world.lands[i].size()
		var rows := ceili(float(size) / WIDE)
		var lands := world.lands[i].duplicate()
		lands.resize(rows * WIDE)
		_send("land%d" % (i + 1), i, Image.create_from_data(WIDE, rows, false, Image.FORMAT_R8, lands))
		# The bytes of each whole number, lowest first, go in red, green, blue and alpha.
		var tops := world.tops[i].duplicate()
		tops.resize(rows * WIDE)
		_send("height%d" % (i + 1), 2 * planet.levels + i,
			Image.create_from_data(WIDE, rows, false, Image.FORMAT_RGBA8, tops.to_byte_array()))
		if not fresh: continue
		var sides: PackedByteArray = world.rivers[i + 1]
		var found: PackedByteArray = world.resources[i + 1]
		var flows: PackedByteArray = world.flows[i + 1]
		var outlets: PackedByteArray = world.outlets[i + 1]
		var shores: PackedByteArray = world.shores[i + 1]
		var washed: PackedByteArray = world._bridge.WashedOn() if i == 3 else PackedByteArray() # loose gold, sent as resource 11
		var extra := PackedByteArray()
		extra.resize(rows * WIDE * 4)
		for n in size:
			extra[n * 4] = sides[n]
			extra[n * 4 + 1] = (11 if n < washed.size() and washed[n] else found[n]) | (shores[n] & 15) << 4
			extra[n * 4 + 2] = flows[n]
			extra[n * 4 + 3] = outlets[n]
		_send("extra%d" % (i + 1), planet.levels + i, Image.create_from_data(WIDE, rows, false, Image.FORMAT_RGBA8, extra))
	# The waves, one texel for each level 3 hex.
	if fresh and not world.swell.is_empty():
		var waves := world.swell.duplicate()
		waves.resize(ceili(float(waves.size() / 4) / WIDE) * WIDE * 4)
		_send("swell_map", 3 * planet.levels + 2, Image.create_from_data(WIDE, waves.size() / 4 / WIDE, false, Image.FORMAT_RGBA8, waves))
	# The wild animals, a whole number for each level 3 hex; painting water over them or back changes them.
	if not world.animals.is_empty():
		var beasts := world.animals.duplicate()
		beasts.resize(ceili(float(beasts.size()) / WIDE) * WIDE)
		_send("beasts", 3 * planet.levels + 1, Image.create_from_data(WIDE, beasts.size() / WIDE, false, Image.FORMAT_RGBA8, beasts.to_byte_array()))
	# The fish and reefs, likewise.
	if not world.fish.is_empty():
		var sea := world.fish.duplicate()
		sea.resize(ceili(float(sea.size()) / WIDE) * WIDE)
		_send("sealife", 3 * planet.levels + 3, Image.create_from_data(WIDE, sea.size() / WIDE, false, Image.FORMAT_RGBA8, sea.to_byte_array()))
	var roofs := world.roofs.duplicate()
	roofs.resize(maxi(1, ceili(float(roofs.size()) / WIDE)) * WIDE)
	_send("roofs", 3 * planet.levels, Image.create_from_data(WIDE, roofs.size() / WIDE, false, Image.FORMAT_RGBA8, roofs.to_byte_array()))
	_material.set_shader_parameter("radius", planet.radius)
	_material.set_shader_parameter("period_hex", planet.periods[0])
	_material.set_shader_parameter("period", planet.period)
	_material.set_shader_parameter("ball", planet.ball)


## Hands the shader a texture, reusing the one in that slot if it's the same size.
func _send(parameter: String, slot: int, image: Image) -> void:
	while _lands.size() <= slot: _lands.append(null)
	var texture := _lands[slot]
	if texture and texture.get_size() == Vector2(image.get_size()) and texture.get_format() == image.get_format():
		texture.update(image)
	else:
		texture = ImageTexture.create_from_image(image)
		_lands[slot] = texture
	_material.set_shader_parameter(parameter, texture)


# ---- View ----
# Space is measured in level 1 hexes from the ball's centre, as in hex_map.gdshader: +z comes out through cam, +y is away from
# us when the view is tilted, and +x is to the right.

func level_shown() -> float:
	return float(level)


## How close up we are: 0 with the whole planet showing, 1 from three times nearer.
func _nearness() -> float:
	return smoothstep(0.0, 1.0, log(px / _whole_planet_px()) / log(3.0))


## How far the view really leans: less from far away.
func leaning() -> float:
	return minf(tilt, lerpf(STEEPEST_FAR, STEEPEST, _nearness()))


## How far out a metre of height is.
func _lift() -> float:
	return LIFT * relief * world.planet.ball


func _to_us() -> Vector3:
	return Vector3(0, -sin(leaning()), cos(leaning()))


func _upward() -> Vector3:
	return Vector3(0, cos(leaning()), sin(leaning()))


## A point on the line of sight through a point on the screen. The line runs along _to_us().
func _sight(screen: Vector2) -> Vector3:
	var p := (screen - middle()) / px * world.planet.ball
	return Vector3(p.x, 0, world.planet.ball * _nearness()) - _upward() * p.y


## How far along a line it first meets a ball of some size (which -1) or leaves it (1), or INF if it never does.
static func _meets(from: Vector3, way: Vector3, size_of: float, which: float) -> float:
	var b := from.dot(way)
	var inside := b * b - from.length_squared() + size_of * size_of
	return INF if inside < 0.0 else -b + which * sqrt(inside)


## How far from cam a point in space is on the map.
func _over(at: Vector3) -> Vector2:
	var flat := Vector2(at.x, at.y)
	var out := flat.length()
	return flat.rotated(turn) * (1.0 / at.z if out < 1e-5 else atan2(out, at.z) / out) * world.planet.ball


## What's at a point on the screen: how far east and north it is on the map, and how far above the sea, all in level 1 hexes.
## INF if it's space. Follows the line of sight in until it runs into a hex's column, the same way as the shader.
func pick(screen: Vector2) -> Vector3:
	var planet := world.planet
	var lift := _lift()
	var way := -_to_us()
	var from := _sight(screen)
	var outer := planet.ball + (world.tallest[level - 1] + 1) * lift
	var start := _meets(from, way, outer, -1.0)
	if start == INF: return Vector3.INF
	var far := minf(_meets(from, way, planet.ball + world.lowest[level - 1] * lift - 1e-5, -1.0), _meets(from, way, outer, 1.0)) - start
	from += way * start
	var tops := world.tops[level - 1]
	var hex_wide := pow(ROOT7, 1 - level)
	var shortest := 0.0 if far / hex_wide * 2.2 < 220.0 else far / 220.0
	var along := 0.0
	while true:
		var at := from + way * along
		var spot := _on_grid(at)
		var hex := Hex.at(spot)
		var top := planet.ball + tops[planet.number_of(level, hex)] * lift
		if at.length() <= top: return _found(at) # it came in through the side
		# Where does it leave this hex? Over such a short way the map is as good as flat.
		var off := spot - Hex.position(hex)
		var over_there := _on_grid(at + way * hex_wide) - spot
		var leaves := 1.0
		for outward in _sides:
			var speed := over_there.dot(outward)
			if speed > 1e-5: leaves = minf(leaves, maxf(0.0, 0.5 - off.dot(outward)) / speed)
		var next := minf(along + maxf((leaves + 0.004) * hex_wide, shortest), far)
		if (from + way * next).length() <= top: # it comes down on the top before then
			return _found(from + way * clampf(_meets(from, way, top, -1.0), along, next))
		if next >= far: break
		along = next
	return Vector3.INF


func _found(at: Vector3) -> Vector3:
	var spot := cam + _over(at)
	return Vector3(spot.x, spot.y, at.length() - world.planet.ball)


## The spot on the shown level's grid that a point in space is over.
func _on_grid(at: Vector3) -> Vector2:
	return Hex.to_level(cam + _over(at), level)


## The spot on the map at a point on the screen, or INF if it's space.
func to_map(screen: Vector2) -> Vector2:
	var there := pick(screen)
	return Vector2(there.x, there.y) if there.is_finite() else Vector2.INF


## Where a spot is on the screen, so far above the sea. z is above 0 if it's on our side of the planet.
func to_screen(spot: Vector2, above := 0.0) -> Vector3:
	var ball := world.planet.ball
	var away := world.planet.way(cam, spot).rotated(-turn) / ball
	var angle := away.length()
	if angle > PI: return Vector3(0, 0, -1)
	var flat := away * (sin(angle) / angle if angle > 0.0001 else 1.0)
	var out := Vector3(flat.x, flat.y, cos(angle))
	var at := out * (ball + above) - Vector3(0, 0, ball * _nearness())
	return Vector3(middle().x + at.x * px / ball, middle().y - at.dot(_upward()) * px / ball, out.dot(_to_us()))


## How far above the sea a hex's top is, in level 1 hexes.
func top_of(hex: Vector2i) -> float:
	return world.tops[hex.y - 1][hex.x] * _lift()


## Rolls the planet so something pick() found is at a point on the screen. Returns false if it can't.
func bring(there: Vector3, screen: Vector2) -> bool:
	if not there.is_finite(): return false
	var from := _sight(screen)
	var along := _meets(from, -_to_us(), world.planet.ball + there.z, -1.0)
	if along == INF: return false
	cam = world.planet.way(Vector2.ZERO, Vector2(there.x, there.y) - _over(from - _to_us() * along))
	return true


func hex_under(screen: Vector2) -> Vector2i:
	var spot := to_map(screen)
	return world.planet.at(roundi(level_shown()), spot) if spot.is_finite() else Vector2i.ZERO


## How big the ball is when all of it fits on the screen above the panels.
func _whole_planet_px() -> float:
	return minf(size.x, size.y - 210.0) / 2.0


## Moves down (step 1) or up (step -1) a level. The view stays exactly as it is: each hex's 7 children are drawn
## inside it, turned 19.1 degrees, or each family of 7 is drawn as its parent.
func change_level(step: int) -> void:
	_spinning = false
	level = clampi(level + step, 1, world.planet.levels)


## Zooms smoothly, keeping what's under the mouse under the mouse. Never changes the level.
func zoom_by(factor: float, around: Vector2) -> void:
	var largest := 320.0 * pow(ROOT7, world.planet.levels - 1) * world.planet.ball # deepest hexes about 320 px
	_target_px = clampf(_target_px * factor, _whole_planet_px(), largest)
	_hold(around)


## Keeps what's at a point on the screen there, while the view zooms, tilts and turns.
func _hold(around: Vector2) -> void:
	_anchor = around
	_anchor_at = pick(around)
	_spinning = false


## Where the planet's middle is on the screen.
func middle() -> Vector2:
	return size / 2.0 + shift


## Whether the keys are being typed into a box, any box.
func _typing() -> bool:
	var focused := get_viewport().gui_get_focus_owner()
	return focused is LineEdit or focused is TextEdit


## Leans the view over and turns it round, about the middle of the screen.
func orbit(lean: float, round_by: float) -> void:
	_target_tilt = clampf(minf(_target_tilt, lerpf(STEEPEST_FAR, STEEPEST, _nearness())) + lean, 0.0, STEEPEST)
	_target_turn += round_by
	_hold(middle())


func _process(delta: float) -> void:
	if _reloading and not _finish_reload(): return
	if not loaded: return
	_view_due -= delta
	if _view_due <= 0.0: _note_view()
	# Smooth edges cost the most to draw, so they go first on a computer that can't keep up.
	_slow = maxf(0.0, _slow + (delta if delta > 0.02 and delta < 0.5 else -delta))
	if _slow > 2.0 and _samples > 1:
		_samples /= 2
		_slow = 0.0

	if not is_equal_approx(px, _target_px) or not is_equal_approx(tilt, _target_tilt) or not is_equal_approx(turn, _target_turn):
		var part := 1.0 - exp(-12.0 * delta)
		px = exp(lerpf(log(px), log(_target_px), part))
		tilt = lerpf(tilt, _target_tilt, part)
		turn = lerpf(turn, _target_turn, part)
		bring(_anchor_at, _anchor)
	if _spinning: cam = world.planet.way(Vector2.ZERO, cam + Vector2(-delta * 0.25, 0))

	if not _typing() and not dock.IsOpen and not saves.IsOpen and not worlds.is_open(): # held keys move nothing while something is being typed or read
		var push := Vector2(
			float(Input.is_physical_key_pressed(KEY_D)) - float(Input.is_physical_key_pressed(KEY_A)),
			float(Input.is_physical_key_pressed(KEY_S)) - float(Input.is_physical_key_pressed(KEY_W)))
		if push != Vector2.ZERO:
			_stop_gliding()
			_roll(-push.normalized() * 600.0 * delta)
		var lean := _held(KEY_R, KEY_UP) - _held(KEY_F, KEY_DOWN)
		var round_by := _held(KEY_RIGHT, KEY_RIGHT) - _held(KEY_LEFT, KEY_LEFT)
		if lean != 0.0 or round_by != 0.0: orbit(lean * 1.2 * delta, round_by * 1.5 * delta)

	_update_history()
	_glide(delta)
	_place_toast(delta)
	hover = hex_under(_mouse) if _mouse_over else Vector2i.ZERO

	var settings := {
		"size": size, "shift": shift, "px": px, "cam": cam, "level": level, "samples": _samples, "tilt": leaning(),
		"turn": Vector2.from_angle(turn), "pivot": _nearness(), "lift": _lift(),
		"tallest": float(world.tallest[level - 1]), "lowest": float(world.lowest[level - 1]),
		"hover": hover, "hover_parent": world.planet.parent_of(hover).x if hover.y > 1 else -1, "selected": selected}
	for key: String in settings: _material.set_shader_parameter(key, settings[key])
	_overlay.queue_redraw()

	_status.text = "Level %d of %d" % [level, world.planet.levels]
	if hover.y > 0:
		_status.text += "     %s  %s" % [world.planet.address_of(hover), _spaced(HexWorld.LANDS[world.lands[hover.y - 1][hover.x]])]


static func _held(key: Key, other: Key) -> float:
	return 1.0 if Input.is_physical_key_pressed(key) or Input.is_physical_key_pressed(other) else 0.0


## Rolls the planet as if its surface had been pushed by some pixels.
func _roll(by: Vector2) -> void:
	_spinning = false
	var push := Vector2(by.x, -by.y / cos(leaning())) / px * world.planet.ball # ground we see at a slant looks shorter
	cam = world.planet.way(Vector2.ZERO, cam - push.rotated(turn))
	_anchor_at = pick(_anchor)


# ---- Input ----

func _gui_input(event: InputEvent) -> void:
	if not loaded or _reloading: return
	if event is InputEventMouse: _mouse = event.position
	if event is InputEventMouseButton:
		if event.pressed and event.button_index == MOUSE_BUTTON_WHEEL_UP: zoom_by(1.25, event.position)
		elif event.pressed and event.button_index == MOUSE_BUTTON_WHEEL_DOWN: zoom_by(0.8, event.position)
		elif event.button_index == MOUSE_BUTTON_LEFT:
			if event.pressed:
				grab_focus() # also finishes typing a name, so do this before the selection changes
				_spinning = false
				_flying = Vector2i.ZERO
				_press_at = event.position
				_last_painted = Vector2i.ZERO
				if brush != LOOK: _paint(hex_under(event.position))
			elif _pressed and not _dragging and brush == LOOK:
				selected = hex_under(event.position)
				_inspector_wanted = true
				_show_selected()
			_pressed = event.pressed
			_dragging = false
		if event.pressed: _grabbed = pick(event.position)
	elif event is InputEventKey and event.keycode in [KEY_UP, KEY_DOWN, KEY_LEFT, KEY_RIGHT]:
		accept_event() # they turn the view, so they mustn't move to another control
	elif event is InputEventMouseMotion:
		var right: bool = event.button_mask & (MOUSE_BUTTON_MASK_RIGHT | MOUSE_BUTTON_MASK_MIDDLE)
		if _pressed and event.position.distance_to(_press_at) > 5.0: _dragging = true
		if right: orbit(-event.relative.y * 0.005, event.relative.x * 0.006)
		elif _dragging and brush == LOOK:
			_spinning = false
			_stop_gliding()
			if not bring(_grabbed, event.position):
				_roll(event.relative)
				_grabbed = pick(event.position)
		elif _pressed and brush != LOOK: _paint(hex_under(event.position))


func _unhandled_key_input(event: InputEvent) -> void:
	if not loaded or _reloading: return
	_spinning = false
	if worlds.is_open():
		if event.pressed and event.keycode == KEY_ESCAPE: worlds.close()
		return
	if not event.pressed or _typing() or saves.IsOpen: return
	if event.keycode == KEY_Z and event.ctrl_pressed: _undo_last()
	elif event.keycode == KEY_O and event.ctrl_pressed: saves.Open()
	elif event.keycode == KEY_N and event.ctrl_pressed: worlds.open(world.path)
	elif event.keycode == KEY_S and event.ctrl_pressed:
		if event.shift_pressed or sim.StateCode != 2: saves.OpenToName()
		else: saves.Save()
	elif event.keycode == KEY_H or event.unicode == 63 or event.keycode == KEY_QUESTION: _help.visible = not _help.visible
	elif event.keycode == KEY_SPACE: _toggle_pause()
	elif event.keycode in [KEY_F1, KEY_F2, KEY_F3, KEY_F4, KEY_F6]: _toggle_layer(LAYERS[[KEY_F1, KEY_F2, KEY_F3, KEY_F4, KEY_F6].find(event.keycode)][1])
	elif event.keycode == KEY_F5: _names_button.button_pressed = not _names_button.button_pressed
	elif event.keycode in SPEED_KEYS: _set_speed(SPEED_KEYS.find(event.keycode))
	elif event.keycode == KEY_E: change_level(1)
	elif event.keycode == KEY_Q: change_level(-1)
	elif event.keycode in [KEY_MINUS, KEY_EQUAL, KEY_KP_SUBTRACT, KEY_KP_ADD]: # flatter or taller
		_hold(middle())
		relief = clampf(relief * (1.25 if event.keycode in [KEY_EQUAL, KEY_KP_ADD] else 0.8), 0.2, 4.0)
		_anchor_at.z = top_of(hex_under(middle())) if _anchor_at.is_finite() else INF
		bring(_anchor_at, _anchor)
	elif event.keycode == KEY_T: # straight down, or tilted again
		_hold(middle())
		_target_tilt = 0.0 if leaning() > 0.1 else 0.85
		_target_turn = roundf(turn / TAU) * TAU # and north up
	elif event.keycode == KEY_ESCAPE:
		_help.visible = false
		dock.StopFollowing()
		_pick_brush(LOOK)
		selected = Vector2i.ZERO
		_show_selected()


# ---- Editing ----

func _paint(hex: Vector2i) -> void:
	if hex.y == 0 or hex == _last_painted: return
	_last_painted = hex
	var address := world.planet.address_of(hex)
	var edit := world.edit_at(address).duplicate()
	if brush == ERASE:
		for key in ["Land", "Biome", "Altitude", "HighLow"]: edit.erase(key)
	else: edit["Land"] = HexWorld.LANDS[brush]
	_change(address, edit)


func _change(address: String, edit: Dictionary, remember := true) -> void:
	var before := world.edit_at(address).duplicate()
	if edit == before: return
	if remember: _undo.append([address, before])
	if not world.set_edit(address, edit): OS.alert("Couldn't save %s" % world.path, "Hex Zoom")
	_upload()
	_show_selected()


func _undo_last() -> void:
	if _undo.is_empty(): return
	var last: Array = _undo.pop_back()
	_change(last[0], last[1], false)


func _rename() -> void:
	if selected.y == 0: return
	var address := world.planet.address_of(selected)
	var edit := world.edit_at(address).duplicate()
	var text := _name.text.strip_edges()
	if text == "": edit.erase("Name")
	else: edit["Name"] = text
	_change(address, edit)


func _pick_brush(which: int) -> void:
	brush = which
	for key in _brushes: _brushes[key].set_pressed_no_signal(key == which)


func _show_selected() -> void:
	_panel.visible = selected.y > 0 and _inspector_wanted
	_watch_selected()
	if selected.y == 0: return
	var address := world.planet.address_of(selected)
	var state := world.terrain(address)
	var edit := world.edit_at(address)
	_title.text = "Hex %s" % address

	# Whose it is and any settlement come first, as they're what one clicks for; then the land, and what's left on it.
	var history := _history_of(selected) if sim.HasSnapshot else {}
	var lines: Array[String] = []
	lines.append_array(history.get("who", []))
	lines.append_array([_spaced(HexWorld.LANDS[state["land"]]), "%s biome" % HexWorld.BIOMES[state["biome"]]])
	if state["altitude"] >= 0: lines.append("%s altitude" % HexWorld.ALTITUDES[state["altitude"]])
	if state["high_low"] >= 0: lines.append("%s ground" % HexWorld.HIGH_LOW[state["high_low"]])
	lines.append_array(_describe(world.ground(selected)))
	lines.append_array(history.get("land", []))
	var outer := world.planet.parent_of(selected)
	while outer.y > 0:
		var inside := world.planet.address_of(outer)
		outer = world.planet.parent_of(outer)
		var called: String = world.edit_at(inside).get("Name", "")
		lines.append("Inside %s%s" % [inside, " (%s)" % called if called != "" else ""])
	if edit.has("Note"): lines.append("\n%s" % edit["Note"])
	_details.text = "\n".join(lines)
	if not _name.has_focus(): _name.text = edit.get("Name", "")
	_fit_panel()


## The level 3 hex a selection is in, or -1 for a bigger one.
func _tile_of(hex: Vector2i) -> int:
	if hex.y < 3: return -1
	return hex.x if hex.y == 3 else hex.x / 7


## Tells the simulation which hex to report on. It answers in a later snapshot, so nothing waits for it.
func _watch_selected() -> void:
	var tile := _tile_of(selected)
	if tile == _watched: return
	_watched = tile
	sim.Watch(tile)
	_scroll.scroll_vertical = 0


## What the history says of a hex, from the picture the simulation handed over: {who} is whose it is and the settlement,
## {land} what's left on it and who works there. A bigger hex lists the settlements inside it.
func _history_of(hex: Vector2i) -> Dictionary:
	var who: Array[String] = []
	var land: Array[String] = []
	var tile := _tile_of(hex)
	if tile < 0:
		var towns: Array = sim.TownsIn(hex.y, hex.x)
		who.append("No settlements inside" if towns.is_empty() else "%d settlement%s inside:" % [towns.size(), "" if towns.size() == 1 else "s"])
		for town: Dictionary in towns:
			who.append("  %s, %s%s of the %s, %s people" % [town["name"], "capital " if town["capital"] else "",
				SIZES[town["size"] - 1], town["race_name"], _thousands(town["people"])])
	else:
		var owner: String = sim.OwnerAt(tile)
		who.append("Land of the %s" % owner if owner != "" else "Nobody's land")
		var report: Dictionary = sim.Report(tile)
		if report.is_empty(): land.append("Asking the simulation...")
		else:
			var settlement: PackedStringArray = report["settlement"]
			if not settlement.is_empty():
				who.append("")
				who.append_array(Array(settlement))
			land.append_array(Array(report["land"]))
		land.push_front("")
	who.append("")
	return {"who": who, "land": land}


## Gives the inspector's text as much height as it wants, up to what fits above the bars.
func _fit_panel() -> void:
	var room := maxf(120.0, size.y - 330.0)
	_scroll.custom_minimum_size.y = minf(_details.get_combined_minimum_size().y, room)
	_panel.size.y = 0 # shrink again after a long one


## What the generator worked out about a hex, as lines for the panel.
static func _describe(ground: Dictionary) -> Array[String]:
	var lines: Array[String] = []
	var height: int = ground["height"]
	var surface: int = ground["surface"]
	match ground["water"]:
		HexWorld.OCEAN: lines.append("Sea, %s m deep" % _thousands(-height))
		HexWorld.LAKE: lines.append("Lake, %s m deep, %s m up" % [_thousands(surface - height), _thousands(surface)])
		HexWorld.DRY_LAKE: lines.append("Dry lake bed, %s m up" % _thousands(height))
		_: lines.append("%s m above the sea" % _thousands(height))
	var warmth: int = ground["temperature"]
	lines.append("%.1f C on average, %s mm of %s a year" % [warmth / 10.0, _thousands(ground["rain"]),
		"rain and snow" if warmth < 0 else "rain"])
	if ground["sides"] != 0:
		lines.append(["A stream", "A river", "A big river", "A great river"][ground["size"]] + " runs through it")
	var shore: int = ground["shore"]
	if shore != 0:
		lines.append(["Calm water", "Small waves", "Big waves", "Huge waves"][shore >> 2 & 3] + (", a cliff" if shore & 16 else "")
			+ ["", ", a sandy beach", ", sand piled up along the shore"][shore & 3])
	if ground["holds"] != 0:
		var held := PackedStringArray()
		for r in range(HexWorld.RESOURCES.size() - 1, 0, -1):
			if ground["holds"] & 1 << (r - 1): held.append(HexWorld.RESOURCES[r])
		lines.append("%s: %s" % ["Resource" if held.size() == 1 else "Resources", ", ".join(held)])
	if ground["reef"]:
		lines.append("A coral reef")
	if ground["fish"] != "":
		lines.append("Fish: %s" % ground["fish"])
	if ground["animals"] != "":
		lines.append("Wild animals: %s" % ground["animals"])
	return lines


static func _thousands(n: int) -> String:
	var text := str(absi(n))
	var i := text.length() - 3
	while i > 0:
		text = text.insert(i, ",")
		i -= 3
	return ("-" if n < 0 else "") + text


# ---- The history ----

## Starts a new history on the world as it is now. The planet and the races are made on the simulation's thread.
func _start_history(seed_number: int) -> void:
	if not loaded or _reloading: return
	_clear_history_view()
	saves.HideBanner()
	_quiet_feed = false
	_seed_edit.text = str(seed_number)
	sim.Begin(world.bridge(), seed_number, "%s seed %d" % [world.path.get_file(), seed_number])
	_sim_state = -1 # so _update_history shows it
	if _auto_speed >= 0: sim.SpeedIndex = _auto_speed
	if _auto_stop_year > 0: sim.PauseAtYear(_auto_stop_year)


## Forgets what the screen showed of the history before.
func _clear_history_view() -> void:
	_forget_news()
	_material.set_shader_parameter("history", false) # until the new history has something to show
	_folk_sent = -1
	_watched = -1
	_totals.visible = false
	_clock_label.text = ""


## Carries a saved history on, paused, with the screen as it was. A save that can't be loaded says why and changes nothing.
func _open_history(file: String, carried := false) -> void:
	if not loaded or _reloading: return
	var opened: Dictionary = sim.Open(world.bridge(), file)
	if opened.has("error"):
		saves.Tell(opened["error"])
		return
	_clear_history_view()
	_quiet_feed = true
	_sim_state = -1
	_restore_view(opened["view"])
	saves.ShowBanner("%s \"%s\", paused" % ["Carried on" if carried else "Loaded", sim.HistoryName])
	if opened["warning"] != "": saves.Tell(opened["warning"])
	if selected.y > 0: _show_selected()


## Notes how the screen looks, for the saves.
func _note_view() -> void:
	_view_due = 0.5
	if not loaded: return
	sim.SetView(JSON.stringify({
		"cam": [cam.x, cam.y], "px": _target_px, "tilt": _target_tilt, "turn": _target_turn, "relief": relief, "level": level,
		"speed": sim.SpeedIndex, "layers": _layers, "layer_bits": _all_layers(), "names": _names_button.button_pressed, "selected": [selected.x, selected.y],
		"seed": _seed_edit.text, "events": Array(dock.EventsState())}))


static func _all_layers() -> int:
	var bits := 0
	for layer: Array in LAYERS: bits |= layer[1]
	return bits


## Puts the screen, the speed, the layers and the list of events back as a save has them.
func _restore_view(text: String) -> void:
	var view: Variant = JSON.parse_string(text) if text != "" else null
	if not view is Dictionary: return
	_spinning = false
	_flying = Vector2i.ZERO
	cam = world.planet.way(Vector2.ZERO, Vector2(view.get("cam", [0, 0])[0], view.get("cam", [0, 0])[1]))
	level = clampi(int(view.get("level", level)), 1, world.planet.levels)
	px = maxf(float(view.get("px", px)), _whole_planet_px())
	_target_px = px
	tilt = float(view.get("tilt", tilt))
	_target_tilt = tilt
	turn = float(view.get("turn", turn))
	_target_turn = turn
	relief = float(view.get("relief", relief))
	_anchor_at = Vector3.INF
	sim.SpeedIndex = int(view.get("speed", 1))
	# A switch that didn't exist when the view was saved stays as it is. Before "layer_bits" there were the first four.
	var known := int(view.get("layer_bits", 15))
	var layers := (int(view.get("layers", _layers)) & known) | (_layers & ~known)
	for layer: Array in LAYERS:
		if (layers ^ _layers) & layer[1]: _toggle_layer(layer[1])
	_names_button.button_pressed = view.get("names", true)
	var chosen: Array = view.get("selected", [0, 0])
	selected = Vector2i(int(chosen[0]), int(chosen[1]))
	_inspector_wanted = true
	_seed_edit.text = str(view.get("seed", _seed_edit.text))
	var events: Array = view.get("events", [])
	if events.size() == 4: dock.RestoreEvents(PackedInt32Array(events))
	_refresh_clock_buttons()


## A line over the clock about saving, for a few seconds.
func _note_save(text: String, bad := false, seconds := 4.0) -> void:
	_sim_note.text = text
	_sim_note.add_theme_color_override("font_color", Color(1.0, 0.45, 0.4) if bad else Color.WHITE)
	_note_left = seconds


func _tell_saves(delta: float) -> void:
	if _note_left > 0.0:
		_note_left -= delta
		if _note_left <= 0.0 and sim.StateCode == 2: _sim_note.text = ""
	var done: Array = sim.TakeSaves()
	for save: Dictionary in done:
		print("%s %s: year %d, %d bytes, the history held %.0f ms, %.0f ms in all%s" % ["Autosaved" if save["auto"] else "Saved", save["name"],
			save["year"], save["bytes"], save["held_ms"], save["total_ms"], "" if save["error"] == "" else ": " + save["error"]])
		if save["error"] != "":
			saves.Status("Couldn't save: %s" % save["error"], true)
			_note_save("Couldn't save: %s" % save["error"], true, 15.0)
		else:
			_note_save("%s \"%s\", year %d" % ["Autosaved" if save["auto"] else "Saved", save["name"], save["year"]])
	if not done.is_empty() and saves.IsOpen:
		saves.Refresh()
		var last: Dictionary = done.back()
		if last["error"] == "": saves.Status("Saved \"%s\", year %d." % [last["name"], last["year"]], false)


func _build_saves() -> void:
	saves.Setup(sim)
	add_child(saves)
	saves.LoadChosen.connect(_open_history)
	saves.NewChosen.connect(func() -> void: _start_history(int(_seed_edit.text)))
	saves.Saving.connect(_note_view)


func _stop_history(note: String) -> void:
	sim.End()
	sim.TakeSaves() # leaving it autosaved: that mustn't be told over why it stopped
	_note_left = 0.0
	_watched = -1
	_totals.visible = false
	_material.set_shader_parameter("history", false)
	_folk_sent = -1
	_sim_state = 0
	_sim_note.text = note
	_sim_note.add_theme_color_override("font_color", Color.WHITE)
	_clock_label.text = ""
	_forget_news()
	_refresh_clock_buttons()


func _toggle_pause() -> void:
	if sim.StateCode != 2: return
	sim.Paused = not sim.Paused
	_refresh_clock_buttons()


func _set_speed(index: int) -> void:
	if sim.StateCode == 0: return
	sim.SpeedIndex = index
	if sim.Paused: sim.Paused = false
	_refresh_clock_buttons()


## Looks at what the simulation has handed over. Cheap: it takes a snapshot only when there is a new one.
func _update_history() -> void:
	var failed: String = sim.TakeLoadFailure()
	if failed != "":
		_clear_history_view()
		saves.HideBanner()
		_sim_state = 0
		_sim_note.text = ""
		_refresh_clock_buttons()
		saves.Tell(failed)
	_tell_saves(get_process_delta_time())
	var state: int = sim.StateCode
	if state != _sim_state:
		_sim_state = state
		match state:
			1:
				_sim_note.text = String(sim.Status)
				_sim_note.add_theme_color_override("font_color", Color.WHITE)
			3: # shown in the game, and in full in the console, instead of the game freezing or the history quietly stopping
				_sim_note.text = "The history stopped: %s" % sim.Status.trim_prefix("Stopped: ")
				_sim_note.add_theme_color_override("font_color", Color(1.0, 0.45, 0.4))
				printerr("The simulation failed:\n", sim.Error)
			2: _sim_note.text = ""
		_refresh_clock_buttons()
	if state == 1: _sim_note.text = String(sim.Status)
	if state == 0 or state == 1: return
	if sim.Poll():
		if sim.FolkVersion != _folk_sent: _send_folk()
		_show_totals()
		if selected.y > 0: _show_selected() # what's left and who works there change as the years pass
		_tell(sim.TakeEvents())
		_quiet_feed = false
		names.update(self)
	if sim.HasSnapshot:
		var text := "%s   %s" % [sim.ClockText, "Paused" if sim.Paused else SPEEDS[sim.SpeedIndex]]
		var wanted: float = sim.WantedYearsPerSecond
		var actual: float = sim.YearsPerSecond
		if not sim.Paused and state == 2:
			if actual > 0.0 and (wanted < 0.0 or actual < wanted * 0.8): text += "  (%.2f years a second)" % actual
		_clock_label.text = text


func _forget_news() -> void:
	_news.clear()
	_show_news()
	_toast.visible = false
	_toast_left = 0.0
	_paused_for = -1
	names.clear()


func _show_news() -> void:
	var races: Array = sim.Races() if not _news.is_empty() else []
	for i in _news_box.get_child_count():
		var line: Button = _news_box.get_child(i)
		line.visible = i < _news.size()
		if not line.visible: continue
		var event: Dictionary = _news[i]
		line.text = "Y%d   %s" % [event["year"], event["text"]]
		line.set_meta("tile", event["tile"])
		line.add_theme_color_override("font_color", sim.RaceColour(event["race"]).lightened(0.55) if event["race"] < races.size() else Color.WHITE)


## New events: the last three at the bottom left, the last important one as a pop-up, and what a pause is for.
func _tell(fresh: Array) -> void:
	if not fresh.is_empty():
		for event: Dictionary in fresh.slice(maxi(0, fresh.size() - 3)): _news.append(event)
		while _news.size() > 3: _news.pop_front()
		_show_news()
	var paused: Dictionary = sim.PausedFor()
	if not paused.is_empty():
		if paused["seq"] != _paused_for:
			_paused_for = paused["seq"]
			_pop("Paused: %s (year %d)" % [paused["text"], paused["year"]], paused["tile"], INF)
		_refresh_clock_buttons()
		return
	if _paused_for >= 0: # going on again
		_paused_for = -1
		_toast_left = 0.0
	if _quiet_feed: return
	if _toast_left > 3.0: return # the one showing has not been up long enough to be read
	for i in range(fresh.size() - 1, -1, -1):
		if fresh[i]["important"]:
			_pop("%s (year %d)" % [fresh[i]["text"], fresh[i]["year"]], fresh[i]["tile"], 7.0)
			return


func _pop(text: String, tile: int, seconds: float) -> void:
	_toast_button.text = text
	_toast_tile = tile
	_toast_left = seconds
	_toast.visible = true


## Puts the pop-up over the middle of the planet, under the top rows, and takes it away when its time is up.
func _place_toast(delta: float) -> void:
	_toast_left -= delta
	_toast.visible = _toast_left > 0.0
	if not _toast.visible: return
	var left := INSPECTOR if _panel.visible and dock.IsOpen else 0.0
	var right: float = dock.position.x if dock.IsOpen else size.x - (INSPECTOR if _panel.visible else 0.0)
	var width := clampf(right - left - 24.0, 180.0, 520.0)
	_toast_button.custom_minimum_size.x = width
	_toast.size = Vector2.ZERO # as small as what it holds
	var x := clampf(middle().x - _toast.size.x / 2.0, left + 8.0, maxf(left + 8.0, right - _toast.size.x - 8.0))
	_toast.position = Vector2(x, TOP + (_follow_bar.size.y + 8.0 if _follow_bar.visible else 0.0))


## Goes to where something happened and opens that hex. A panel that would be in the way gives place to the list of events.
func show_place(tile: int) -> void:
	if not loaded or _reloading or tile < 0: return
	if dock.IsOpen and dock.Kind != EVENTS_PANEL: dock.Open(EVENTS_PANEL)
	fly_to(tile)
	_pick_brush(LOOK)
	selected = Vector2i(tile, 3)
	_inspector_wanted = true
	_show_selected()


func _show_totals() -> void:
	_totals.visible = sim.HasSnapshot
	_totals_label.text = "Year %d    %s people    %d races alive    %d settlements" % [
		sim.Year, _thousands(sim.People), sim.RacesAlive, sim.SettlementCount]


## Hands the shader the history's picture: owners, roads and settlements of every level in one texture (FolkMap in sim/Planet).
func _send_folk() -> void:
	_folk_sent = sim.FolkVersion
	var pixels: PackedByteArray = sim.FolkPixels()
	if pixels.is_empty(): return
	_send("folk", 3 * world.planet.levels + 1, Image.create_from_data(WIDE, sim.FolkHeight, false, Image.FORMAT_RGBA8, pixels))
	var rows: PackedInt32Array = sim.FolkRows()
	_material.set_shader_parameter("folk_rows", Vector3i(rows[0], rows[1], rows[2]))
	_material.set_shader_parameter("track_row", rows[3])
	_material.set_shader_parameter("history", true)


func _toggle_layer(bit: int) -> void:
	_layers ^= bit
	_material.set_shader_parameter("layers", _layers)
	for key: int in _layer_buttons: _layer_buttons[key].set_pressed_no_signal(_layers & key != 0)


## The switches for what is drawn: owners and borders, settlements, roads, resources.
func _build_layers() -> void:
	var bar := PanelContainer.new()
	bar.add_theme_stylebox_override("panel", _box(6))
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 4)
	bar.add_child(row)
	for layer: Array in LAYERS:
		var button := Button.new()
		button.text = layer[0]
		button.toggle_mode = true
		button.button_pressed = true
		button.focus_mode = Control.FOCUS_NONE
		button.tooltip_text = "Show or hide %s (%s)" % [String(layer[0]).to_lower(), OS.get_keycode_string(layer[2])]
		_mark_chosen(button) # so it can be told at a glance which are on
		button.pressed.connect(_toggle_layer.bind(layer[1]))
		_layer_buttons[layer[1]] = button
		row.add_child(button)
	_names_button.text = "Names"
	_names_button.toggle_mode = true
	_names_button.button_pressed = true
	_names_button.focus_mode = Control.FOCUS_NONE
	_names_button.tooltip_text = "Show or hide the names of races and settlements (F5)"
	_mark_chosen(_names_button)
	_names_button.toggled.connect(func(on: bool) -> void: names.shown = on)
	row.add_child(_names_button)
	row.add_child(VSeparator.new())
	for panel: Array in PANELS:
		var button := Button.new()
		button.text = panel[0]
		button.toggle_mode = true
		button.focus_mode = Control.FOCUS_NONE
		button.tooltip_text = "Open or close the %s panel" % panel[0]
		_mark_chosen(button)
		button.pressed.connect(func() -> void: dock.Toggle(panel[1]))
		_panel_buttons[panel[1]] = button
		row.add_child(button)
	row.add_child(VSeparator.new())
	var planets := Button.new()
	planets.text = "Worlds"
	planets.focus_mode = Control.FOCUS_NONE
	planets.tooltip_text = "Make a new world, or open another (Ctrl+N)"
	planets.pressed.connect(func() -> void: if loaded and not _reloading: worlds.open(world.path))
	row.add_child(planets)
	var saved := Button.new()
	saved.text = "Saves"
	saved.focus_mode = Control.FOCUS_NONE
	saved.tooltip_text = "Save, load and the saved histories (Ctrl+S saves, Ctrl+O opens this)"
	saved.pressed.connect(func() -> void: saves.Open())
	row.add_child(saved)
	var ask := Button.new()
	ask.text = " ? "
	ask.focus_mode = Control.FOCUS_NONE
	ask.tooltip_text = "How to play (H or ?)"
	ask.pressed.connect(func() -> void: _help.visible = not _help.visible)
	row.add_child(ask)
	bar.position = Vector2(16, 44) # the second row
	add_child(bar)
	_material.set_shader_parameter("layers", _layers)


func _refresh_clock_buttons() -> void:
	var running: bool = sim.StateCode == 2
	_pause_button.disabled = not running
	_pause_button.set_pressed_no_signal(running and sim.Paused)
	for i in _speed_buttons.size():
		_speed_buttons[i].disabled = sim.StateCode == 0 or sim.StateCode == 3
		_speed_buttons[i].set_pressed_no_signal(running and not sim.Paused and sim.SpeedIndex == i)


func _build_clock() -> void:
	var bar := _clock_bar
	bar.add_theme_stylebox_override("panel", _box())
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 6)
	bar.add_child(row)

	_clock_label.custom_minimum_size.x = 400
	_clock_label.text = ""
	_clock_label.add_theme_font_size_override("font_size", 16)
	row.add_child(_clock_label)

	_pause_button.text = "Pause"
	_pause_button.toggle_mode = true
	_pause_button.focus_mode = Control.FOCUS_NONE
	_pause_button.tooltip_text = "Pause or go on (Space)"
	_pause_button.pressed.connect(_toggle_pause)
	_mark_chosen(_pause_button)
	row.add_child(_pause_button)
	for i in SPEEDS.size():
		var button := Button.new()
		button.text = SPEEDS[i]
		button.toggle_mode = true
		button.focus_mode = Control.FOCUS_NONE
		button.tooltip_text = "%s (%d)" % [SPEEDS[i], i + 1]
		button.pressed.connect(_set_speed.bind(i))
		_mark_chosen(button)
		_speed_buttons.append(button)
		row.add_child(button)

	row.add_child(VSeparator.new())
	_seed_edit.text = "1"
	_seed_edit.custom_minimum_size.x = 80
	_seed_edit.tooltip_text = "The seed of the history: the same world and seed always give the same history"
	_seed_edit.text_submitted.connect(func(_text: String) -> void: grab_focus())
	row.add_child(_seed_edit)
	var start := Button.new()
	start.text = "New history"
	start.focus_mode = Control.FOCUS_NONE
	start.tooltip_text = "Races are born on this world and live out their history, here, as you watch"
	start.pressed.connect(func() -> void: _start_history(int(_seed_edit.text)))
	row.add_child(start)

	bar.set_anchors_and_offsets_preset(Control.PRESET_CENTER_BOTTOM)
	bar.grow_horizontal = Control.GROW_DIRECTION_BOTH
	bar.grow_vertical = Control.GROW_DIRECTION_BEGIN
	bar.position.y -= 108
	add_child(bar)

	# Progress and errors, over the bar; and what has happened, at the bottom left.
	_sim_note.set_anchors_and_offsets_preset(Control.PRESET_CENTER_BOTTOM)
	_sim_note.grow_horizontal = Control.GROW_DIRECTION_BOTH
	_sim_note.grow_vertical = Control.GROW_DIRECTION_BEGIN
	_sim_note.position.y -= 160
	_sim_note.add_theme_font_size_override("font_size", 18)
	_sim_note.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.8))
	_sim_note.add_theme_constant_override("outline_size", 6)
	_sim_note.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(_sim_note)

	for i in 3:
		var line := Button.new()
		line.flat = true
		line.focus_mode = Control.FOCUS_NONE
		line.alignment = HORIZONTAL_ALIGNMENT_LEFT
		line.clip_text = true
		line.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		line.custom_minimum_size = Vector2(420, 0)
		line.tooltip_text = "Go there"
		line.add_theme_font_size_override("font_size", 13)
		line.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.85))
		line.add_theme_constant_override("outline_size", 6)
		for style in ["normal", "hover", "pressed"]: line.add_theme_stylebox_override(style, StyleBoxEmpty.new())
		line.visible = false
		line.pressed.connect(func() -> void: show_place(line.get_meta("tile", -1)))
		_news_box.add_child(line)
	_news_box.add_theme_constant_override("separation", 0)
	_news_box.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_news_box.set_anchors_and_offsets_preset(Control.PRESET_BOTTOM_LEFT)
	_news_box.grow_vertical = Control.GROW_DIRECTION_BEGIN
	_news_box.position += Vector2(16, -172) # above the clock bar and the brushes
	add_child(_news_box)

	_toast.add_theme_stylebox_override("panel", _box(6))
	_toast_button.flat = true
	_toast_button.focus_mode = Control.FOCUS_NONE
	_toast_button.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_toast_button.tooltip_text = "Go there"
	_toast_button.add_theme_font_size_override("font_size", 14)
	_toast_button.add_theme_color_override("font_color", GOLD)
	_toast_button.pressed.connect(func() -> void: show_place(_toast_tile))
	_toast.add_child(_toast_button)
	_toast.visible = false
	add_child(_toast)
	_refresh_clock_buttons()


# ---- The panels ----

func _build_dock() -> void:
	dock.Setup(sim)
	add_child(dock)
	dock.Changed.connect(_place_dock)
	dock.FlyTo.connect(fly_to)
	dock.ShowPlace.connect(show_place)
	resized.connect(_place_dock)

	_follow_bar.add_theme_stylebox_override("panel", _box(6))
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 10)
	_follow_label.add_theme_font_size_override("font_size", 14)
	_follow_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_follow_label.custom_minimum_size.x = 360
	row.add_child(_follow_label)
	var stop := Button.new()
	stop.text = "Stop following"
	stop.focus_mode = Control.FOCUS_NONE
	stop.pressed.connect(func() -> void: dock.StopFollowing())
	row.add_child(stop)
	_follow_bar.add_child(row)
	_follow_bar.position = Vector2(16, TOP)
	_follow_bar.visible = false
	add_child(_follow_bar)


## Puts the dock down the right side and the planet's middle in what is left, with the clock under them.
func _place_dock() -> void:
	var open: bool = dock.IsOpen
	for kind: int in _panel_buttons: _panel_buttons[kind].set_pressed_no_signal(dock.Kind == kind)
	var events: bool = dock.Kind == EVENTS_PANEL
	var width := clampf(size.x * 0.36, 450.0, 620.0) if events else clampf(size.x * 0.56, 700.0, 1400.0)
	if open:
		if _brush_bar.visible: # it has just opened
			_inspector_wanted = false
			_pick_brush(LOOK)
		elif not events: # a wide panel leaves no room for it beside the planet
			_inspector_wanted = false
		var bottom := 14.0 + _clock_bar.size.y + 8.0
		dock.position = Vector2(size.x - width - 10.0, TOP)
		dock.size = Vector2(width, size.y - TOP - bottom)
		# the list of events is narrow, and leaves room to inspect what is chosen in it: the planet goes between the two
		shift = Vector2(-(width + 10.0) / 2.0 + (INSPECTOR / 2.0 if events else 0.0), 0.0)
	else:
		_inspector_wanted = true
		shift = Vector2.ZERO
	_brush_bar.visible = not open
	_news_box.visible = not open
	_sim_note.visible = not open
	if open: _help.visible = false
	var lower := -14.0 if open else -108.0
	var by := lower - _clock_bar.offset_bottom
	_clock_bar.offset_top += by
	_clock_bar.offset_bottom += by
	# A hex clicked while a panel is open is inspected on the left, clear of it.
	_panel.set_anchors_preset(Control.PRESET_TOP_LEFT if open else Control.PRESET_TOP_RIGHT)
	_panel.grow_horizontal = Control.GROW_DIRECTION_END if open else Control.GROW_DIRECTION_BEGIN
	_panel.position = Vector2(16.0, TOP) if open else Vector2(size.x - _panel.size.x - 16.0, 16.0)
	if loaded and not _reloading: _show_selected()


## Glides the map to a level 3 hex (its number) and rings it for a moment.
func fly_to(tile: int) -> void:
	if not loaded or _reloading: return
	_spinning = false
	_flying = Vector2i(tile, 3)
	_marked = _flying
	_marked_for = 4.0
	_come_close()
	_clear_the_middle()


## Beside a panel the inspector lies over the planet's middle, so it goes when the map is sent somewhere. A click brings it back.
func _clear_the_middle() -> void:
	if not dock.IsOpen: return
	_inspector_wanted = false
	_panel.visible = false


## Down to level 3, near enough to see what stands on a hex.
func _come_close() -> void:
	level = 3
	_target_px = maxf(_target_px, 40.0 * world.planet.ball * pow(ROOT7, 2))
	_anchor_at = Vector3.INF


func _stop_gliding() -> void:
	_flying = Vector2i.ZERO
	if dock.Following: dock.StopFollowing()


## Moves the map a step towards where it has been asked to fly, or towards whoever is followed.
func _glide(delta: float) -> void:
	_marked_for = maxf(0.0, _marked_for - delta)
	var following: bool = dock.Following
	_follow_bar.visible = following
	if following: _follow_label.text = dock.FollowText
	if dock.IsOpen: # a hex inspected beside a panel sits under the line about who is followed
		_panel.position.y = TOP + (_follow_bar.size.y + 8.0 if following else 0.0)
	var tile: int = dock.FollowTile if following else -1
	if tile >= 0 and not _followed:
		_followed = true
		_spinning = false
		_come_close()
		_clear_the_middle()
	if not following: _followed = false
	var hex := Vector2i(tile, 3) if tile >= 0 else _flying
	if hex.y == 0: return
	_anchor_at = Vector3.INF
	var before := cam
	var spot := world.planet.position_of(hex)
	if not bring(Vector3(spot.x, spot.y, top_of(hex)), middle()): cam = spot # it's round the far side
	var left := world.planet.way(before, cam)
	cam = world.planet.way(Vector2.ZERO, before + left * (1.0 - exp(-7.0 * delta)))
	if tile < 0 and left.length() < 0.001 and is_equal_approx(px, _target_px): _flying = Vector2i.ZERO


## Esc closes a panel before anything else, even from inside one of its text boxes.
func _input(event: InputEvent) -> void:
	if event is InputEventKey and event.pressed and event.keycode == KEY_ESCAPE and saves.Back():
		get_viewport().set_input_as_handled()
	elif event is InputEventKey and event.pressed and event.keycode == KEY_ESCAPE and dock.IsOpen:
		dock.Close()
		get_viewport().set_input_as_handled()


# ---- Drawing and layout ----

func _draw_places() -> void:
	if not loaded: return
	if _marked_for > 0.0:
		var at := to_screen(world.planet.position_of(_marked), top_of(_marked))
		if at.z > 0.0:
			_overlay.draw_arc(Vector2(at.x, at.y), 22.0, 0.0, TAU, 40, Color(0, 0, 0, minf(1.0, _marked_for)), 6.0, true)
			_overlay.draw_arc(Vector2(at.x, at.y), 22.0, 0.0, TAU, 40, Color(GOLD, minf(1.0, _marked_for)), 3.0, true)
	var followed: int = dock.FollowTile if dock.Following else -1
	if followed >= 0: # a dot where whoever is followed now is
		var hex := Vector2i(followed, 3)
		var at := to_screen(world.planet.position_of(hex), top_of(hex))
		if at.z > 0.0:
			_overlay.draw_circle(Vector2(at.x, at.y), 9.0, Color(0, 0, 0, 0.85))
			_overlay.draw_circle(Vector2(at.x, at.y), 6.0, GOLD)
	names.draw(self, _overlay)


func _build_map() -> void:
	_material.shader = preload("res://hex_map.gdshader")
	var pictures: Array[Image] = []
	var textures: Array[Texture2D] = []
	for land in HexWorld.LANDS:
		for version in VERSIONS: textures.append(_art(land, version))
	for resource in HexWorld.RESOURCES.slice(1): textures.append(load("res://art/icons/%s.png" % resource))
	for picture in SETTLEMENT_ART: textures.append(load("res://art/settlements/%s.png" % picture)) # after the resources: the shader's SETTLE
	for texture in textures:
		var image := texture.get_image()
		image.decompress()
		image.convert(Image.FORMAT_RGBA8)
		image.resize(256, 256, Image.INTERPOLATE_NEAREST) # pixel art: keep the pixels square
		image.generate_mipmaps()
		pictures.append(image)
	var art := Texture2DArray.new()
	art.create_from_images(pictures)
	_material.set_shader_parameter("art", art)

	_map.material = _material
	_overlay.draw.connect(_draw_places)
	for layer: Control in [_map, _overlay]:
		layer.set_anchors_preset(Control.PRESET_FULL_RECT)
		layer.mouse_filter = Control.MOUSE_FILTER_IGNORE
		add_child(layer)


func _build_ui() -> void:
	# The first row: where one is, and the history's totals.
	var first := HBoxContainer.new()
	first.position = Vector2(16, 8)
	first.add_theme_constant_override("separation", 24)
	first.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_status.add_theme_font_size_override("font_size", 20)
	first.add_child(_status)
	_totals.add_theme_stylebox_override("panel", _box(4))
	_totals_label.add_theme_font_size_override("font_size", 15)
	_totals.add_child(_totals_label)
	_totals.visible = false
	first.add_child(_totals)
	add_child(first)

	var help := Label.new()
	help.text = "E / Q to go down / up a level   Scroll to zoom   Drag or WASD to roll the planet   Click to inspect   Ctrl+Z to undo\n" \
		+ "Right-drag, R / F or the arrow keys to tilt and turn   T for straight down   - / + for flatter or taller\n" \
			+ "New history (bottom) lets races live on this world   Space pause   1-4 speed   F1-F6 borders, settlements, roads, resources, names, animals\n" \
		+ "Click a hex for whose it is, what's left there and its settlement; on levels 1 and 2, the settlements inside\n" \
		+ "Races, Technology, People, Events and History (top) look into the history; Esc closes them.   H or ? shows and hides this\n" \
		+ "Ctrl+S saves the history, Ctrl+Shift+S saves it under a new name, Ctrl+O or Saves (top) lists them; it autosaves too\n" \
		+ "Worlds (top) or Ctrl+N makes a new world, of the size you choose, or opens another"
	help.add_theme_font_size_override("font_size", 14)
	_status.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.8))
	_status.add_theme_constant_override("outline_size", 6)
	_help.add_theme_stylebox_override("panel", _box(10))
	_help.add_child(help)
	_help.position = Vector2(16, TOP)
	_help.visible = false

	# The panel for the selected hex
	_panel.add_theme_stylebox_override("panel", _box())
	_panel.set_anchors_and_offsets_preset(Control.PRESET_TOP_RIGHT)
	_panel.grow_horizontal = Control.GROW_DIRECTION_BEGIN
	_panel.position += Vector2(-16, 16)
	_panel.custom_minimum_size.x = 340
	_panel.visible = false
	var column := VBoxContainer.new()
	column.add_theme_constant_override("separation", 8)
	_title.add_theme_font_size_override("font_size", 22)
	_title.add_theme_color_override("font_color", GOLD)
	_details.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_name.placeholder_text = "Name this place"
	_name.text_submitted.connect(func(_text: String) -> void: grab_focus())
	_name.focus_exited.connect(_rename)
	_details.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_scroll.add_child(_details)
	for part: Control in [_title, _scroll, _name]: column.add_child(part)
	_details.minimum_size_changed.connect(_fit_panel) # its height is known only once it has been laid out
	_panel.add_child(column)
	add_child(_panel)

	# The row of brushes
	var bar := _brush_bar
	bar.add_theme_stylebox_override("panel", _box())
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 4)
	bar.add_child(row)
	_add_brush(row, LOOK, "Look", null)
	for i in HexWorld.LANDS.size(): _add_brush(row, i, _spaced(HexWorld.LANDS[i]), _art(HexWorld.LANDS[i]))
	_add_brush(row, ERASE, "Erase", null)
	bar.set_anchors_and_offsets_preset(Control.PRESET_CENTER_BOTTOM)
	bar.grow_horizontal = Control.GROW_DIRECTION_BOTH
	bar.grow_vertical = Control.GROW_DIRECTION_BEGIN
	bar.position.y -= 14
	add_child(bar)
	_pick_brush(LOOK)
	add_child(_help) # over the map and the bars


func _add_brush(row: HBoxContainer, which: int, text: String, icon: Texture2D) -> void:
	var button := Button.new()
	button.toggle_mode = true
	button.focus_mode = Control.FOCUS_NONE
	button.custom_minimum_size = Vector2(56, 56)
	button.tooltip_text = "Paint %s" % text if icon else {LOOK: "Click hexes to inspect them", ERASE: "Put a hex back how it was"}[which]
	if icon:
		button.icon = icon
		button.expand_icon = true
		button.icon_alignment = HORIZONTAL_ALIGNMENT_CENTER
	else: button.text = text
	_mark_chosen(button, 5)
	button.pressed.connect(_pick_brush.bind(which))
	_brushes[which] = button
	row.add_child(button)


## A gold frame for a button that is switched on.
static func _mark_chosen(button: Button, margin := 4) -> void:
	var chosen := StyleBoxFlat.new()
	chosen.bg_color = Color(GOLD, 0.25)
	chosen.border_color = GOLD
	chosen.set_border_width_all(2)
	chosen.set_corner_radius_all(6)
	chosen.set_content_margin_all(margin)
	for look in ["pressed", "hover_pressed"]: button.add_theme_stylebox_override(look, chosen)


## One of a land's pictures: Forest.png, Forest2.png and so on.
static func _art(land: String, version := 0) -> Texture2D:
	return load("res://art/%s%s.png" % [land, version + 1 if version > 0 else ""])


static func _box(margin := 12) -> StyleBoxFlat:
	var box := StyleBoxFlat.new()
	box.bg_color = Color(0.09, 0.1, 0.13, 0.92)
	box.set_corner_radius_all(10)
	box.set_content_margin_all(margin)
	return box


## "ShallowWater" -> "Shallow water"
static func _spaced(land: String) -> String:
	return land[0] + land.to_snake_case().replace("_", " ").substr(1)
