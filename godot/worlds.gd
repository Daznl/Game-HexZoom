extends Control
## The Worlds screen: make a new world (size, plates, continents, seed) or open one kept beside the current one, and
## watch a new one being made, from the pictures WorldBridge takes (see MakingPainter.cs). main.gd does the switching.

signal open_chosen(path: String, watch: bool)

const SIZES := [20, 30, 40, 50, 60] # radius: rings of level 1 hexes round hex 0
const STEP_TIME := 0.09 # seconds a picture shows while a step is moving
const HOLD_TIME := 1.1 # and the last picture of each step
const END_TIME := 4.0 # and the finished world, before going to the planet by itself

var _current := ""
var _menu := ColorRect.new()
var _list := VBoxContainer.new()
var _size := OptionButton.new()
var _plates := SpinBox.new()
var _continents := SpinBox.new()
var _seed := LineEdit.new()
var _watch := CheckBox.new()
var _problem := Label.new()

var _making := ColorRect.new()
var _picture := TextureRect.new()
var _caption := Label.new()
var _pause := Button.new()
var _done := Button.new()
var _bridge: RefCounted
var _shown := -1
var _wait := 0.0
var _made := false # the planet itself is ready


func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	_build_menu()
	_build_making()


func is_open() -> bool:
	return _menu.visible or _making.visible


func open(current: String) -> void:
	_current = current
	_problem.text = ""
	_seed.text = str(randi() % 1000000)
	_fill_list()
	_menu.visible = true


func close() -> void:
	_menu.visible = false
	if _making.visible:
		_making.visible = false
		_picture.texture = null
		_bridge.ForgetFrames()
		_bridge = null


# ---- The menu ----

func _build_menu() -> void:
	var column := _window(_menu, Color(0, 0, 0, 0.6))
	column.custom_minimum_size.x = 520
	column.add_child(_heading("New world"))

	var grid := GridContainer.new()
	grid.columns = 2
	grid.add_theme_constant_override("h_separation", 16)
	column.add_child(grid)
	for radius: int in SIZES:
		_size.add_item("%s big hexes (radius %d)" % [_thousands(HexWorld_count(radius)), radius])
	_size.select(SIZES.size() - 1)
	for spin: Array in [[_plates, 2, 40, 15], [_continents, 1, 12, 7]]:
		var box: SpinBox = spin[0]
		box.min_value = spin[1]
		box.max_value = spin[2]
		box.value = spin[3]
	_watch.text = "Watch it being made"
	_watch.button_pressed = true
	for row: Array in [["Size", _size], ["Tectonic plates", _plates], ["Continents", _continents], ["Seed", _seed]]:
		var label := Label.new()
		label.text = row[0]
		grid.add_child(label)
		row[1].size_flags_horizontal = Control.SIZE_EXPAND_FILL
		grid.add_child(row[1])
	column.add_child(_watch)
	column.add_child(_button("Make this world", _create))
	_problem.add_theme_color_override("font_color", Color(1.0, 0.45, 0.4))
	column.add_child(_problem)

	column.add_child(HSeparator.new())
	column.add_child(_heading("Your worlds"))
	var scroll := ScrollContainer.new()
	scroll.custom_minimum_size.y = 200
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_list.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	scroll.add_child(_list)
	column.add_child(scroll)
	column.add_child(_button("Close (Esc)", close))


static func HexWorld_count(radius: int) -> int:
	return 3 * radius * (radius + 1) + 1


static func _thousands(n: int) -> String:
	return str(n) if n < 1000 else "%d,%03d" % [floori(n / 1000.0), n % 1000]


## The world files in the current world's folder.
func _fill_list() -> void:
	for child in _list.get_children():
		_list.remove_child(child)
		child.queue_free()
	var folder := _current.get_base_dir()
	for file in DirAccess.get_files_at(folder):
		if file.get_extension() != "json": continue
		var path := folder.path_join(file)
		var data: Variant = JSON.parse_string(FileAccess.get_file_as_string(path))
		if not data is Dictionary or not data.has("Seed"): continue
		var button := _button("%s     radius %d, seed %d%s" % [file.get_basename(), int(data.get("Radius", 5)), int(data["Seed"]),
			"     (open now)" if file == _current.get_file() else ""], func() -> void: _choose(path, false))
		button.alignment = HORIZONTAL_ALIGNMENT_LEFT
		button.disabled = file == _current.get_file()
		_list.add_child(button)


## Writes the new world beside the current one, never over a file that's there.
func _create() -> void:
	if not _seed.text.is_valid_int() or int(_seed.text) < 0:
		_problem.text = "The seed must be a whole number."
		return
	var radius: int = SIZES[_size.selected]
	var base := _current.get_base_dir().path_join("world-r%d-%d" % [radius, int(_seed.text)])
	var path := base + ".json"
	var again := 1
	while FileAccess.file_exists(path):
		again += 1
		path = "%s-%d.json" % [base, again]
	var world := HexWorld.new()
	world.path = path
	if not world.create(int(_seed.text), radius, int(_plates.value), int(_continents.value)):
		_problem.text = "Couldn't save %s." % path
		return
	_choose(path, _watch.button_pressed)


func _choose(path: String, watch: bool) -> void:
	_menu.visible = false
	open_chosen.emit(path, watch)


# ---- Watching ----

func _build_making() -> void:
	var column := _window(_making, Color(0.04, 0.05, 0.07, 1.0))
	_caption.add_theme_font_size_override("font_size", 20)
	_caption.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	column.add_child(_caption)
	_picture.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_picture.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	column.add_child(_picture)
	var row := HBoxContainer.new()
	row.alignment = BoxContainer.ALIGNMENT_CENTER
	row.add_theme_constant_override("separation", 12)
	_pause.text = "Pause"
	_pause.toggle_mode = true
	_pause.focus_mode = Control.FOCUS_NONE
	row.add_child(_pause)
	_done.focus_mode = Control.FOCUS_NONE
	_done.pressed.connect(func() -> void: if _made: close())
	row.add_child(_done)
	column.add_child(row)


## Shows the pictures as the bridge takes them, until the player has seen enough.
func watch(bridge: RefCounted) -> void:
	_bridge = bridge
	_shown = -1
	_wait = 0.0
	_made = false
	_pause.button_pressed = false
	_caption.text = "Making the planet..."
	_making.visible = true


## The planet is ready: it can be gone to.
func made() -> void:
	_made = true


func _process(delta: float) -> void:
	if not _making.visible: return
	_picture.custom_minimum_size = Vector2(size.x - 60, size.y - 130).max(Vector2(100, 100))
	var count: int = _bridge.FrameCount()
	var ended := _made and _shown == count - 1
	_done.disabled = not _made
	_done.text = "See the planet" if ended else ("Skip to the planet" if _made else "Still making it...")
	if _pause.button_pressed: return
	_wait -= delta
	if ended:
		_caption.text = "Your planet is ready. Going there in %d..." % maxi(1, ceili(_wait))
		if _wait <= 0.0: close()
		return
	if _wait > 0.0 or _shown + 1 >= count: return
	_shown += 1
	_picture.texture = ImageTexture.create_from_image(_bridge.FrameImage(_shown))
	_caption.text = _bridge.FrameTitle(_shown)
	var last: bool = _shown + 1 >= count or _bridge.FrameTitle(_shown + 1) != _caption.text
	_wait = END_TIME if _made and _shown + 1 >= count else (HOLD_TIME if last else STEP_TIME)


# ---- Parts ----

## A shade over the game with a box in the middle of it. Returns the box's column.
func _window(shade: ColorRect, colour: Color) -> VBoxContainer:
	shade.color = colour
	shade.visible = false
	shade.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(shade)
	var middle := CenterContainer.new()
	middle.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	middle.mouse_filter = Control.MOUSE_FILTER_IGNORE
	shade.add_child(middle)
	var box := PanelContainer.new()
	var style := StyleBoxFlat.new()
	style.bg_color = Color(0.09, 0.1, 0.13, 0.98)
	style.set_corner_radius_all(10)
	style.set_content_margin_all(14)
	box.add_theme_stylebox_override("panel", style)
	middle.add_child(box)
	var column := VBoxContainer.new()
	column.add_theme_constant_override("separation", 8)
	box.add_child(column)
	return column


static func _heading(text: String) -> Label:
	var label := Label.new()
	label.text = text
	label.add_theme_font_size_override("font_size", 20)
	label.add_theme_color_override("font_color", Color(1.0, 0.82, 0.25))
	return label


static func _button(text: String, pressed: Callable) -> Button:
	var button := Button.new()
	button.text = text
	button.focus_mode = Control.FOCUS_NONE
	button.pressed.connect(pressed)
	return button
