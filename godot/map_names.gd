extends RefCounted
## The names on the map: the player's own places first, then races and settlements by how much they matter and how close the view is.
## A name that would overlap one already placed is left out, and so is one gone over the edge of the ball.

const SIZES := [12, 12, 13, 14, 15] # the font for a camp, village, town, city and great city
const RACE_SIZE := 18
# How many pixels a level 3 hex has to be before a settlement of each size is named (a capital: CAPITAL_FROM).
const FROM := [22.0, 12.0, 7.0, 3.0, 0.0]
const CAPITAL_FROM := 4.0
const RACES_UNTIL := 34.0 # closer than this, one is among a race's settlements and its own name is left out

var shown := true # race and settlement names; the player's are always shown
var placed: Array = [] # what was drawn last: {text, rect, kind, tile}, for tests
var _towns: Array = []
var _races: Array = [] # {name, colour, at: Vector2, tile} for each race with a settlement
var _version := -1


## Takes what the newest snapshot says, if it is a new one.
func update(main: Control) -> void:
	var sim: RefCounted = main.sim
	if not sim.HasSnapshot:
		clear()
		return
	if sim.Version == _version: return
	_version = sim.Version
	_towns = sim.Towns()
	var planet: Planet = main.world.planet
	var races: Array = sim.Races()
	var homes := {} # race -> its capital's hex
	for t: Dictionary in _towns:
		if t["capital"]: homes[t["race"]] = Vector2i(t["tile"], 3)
	var sum := {}
	var weight := {}
	for t: Dictionary in _towns:
		var race: int = t["race"]
		if not homes.has(race) or t["people"] <= 0: continue
		var from: Vector2 = planet.position_of(homes[race])
		sum[race] = sum.get(race, Vector2.ZERO) + planet.way(from, planet.position_of(Vector2i(t["tile"], 3))) * t["people"]
		weight[race] = weight.get(race, 0) + t["people"]
	_races = []
	for race: int in weight:
		var colour: Color = sim.RaceColour(race)
		_races.append({"name": races[race]["name"], "colour": colour.lightened(0.45), "tile": homes[race].x, "people": weight[race],
			"at": planet.way(Vector2.ZERO, planet.position_of(homes[race]) + sum[race] / weight[race])})


func clear() -> void:
	_towns = []
	_races = []
	_version = -1


func draw(main: Control, on: CanvasItem) -> void:
	placed = []
	var taken: Array[Rect2] = []
	var font: Font = main.get_theme_default_font()
	var planet: Planet = main.world.planet
	var hex_px: float = main.px / planet.ball / pow(main.ROOT7, 2)
	var screen := Rect2(Vector2.ZERO, main.size)

	var mine := {} # hexes the player has named, as level 3 numbers
	for address: String in main.world.data.get("Edits", {}):
		var called: String = main.world.edit_at(address).get("Name", "")
		var hex := planet.find(address)
		if called == "" or hex.y == 0: continue
		if hex.y == 3: mine[hex.x] = true
		var at: Vector3 = main.to_screen(planet.position_of(hex), main.top_of(hex))
		var clear := smoothstep(0.0, 0.2, at.z) # fade out as it goes over the horizon
		if clear <= 0.0: continue
		var spot := Vector2(at.x, at.y)
		on.draw_circle(spot, 7.0, Color(Color.WHITE, clear), true, -1.0, true)
		on.draw_circle(spot, 4.5, Color(0.86, 0.16, 0.2, clear), true, -1.0, true)
		var wide := font.get_string_size(called, HORIZONTAL_ALIGNMENT_LEFT, -1, 17).x
		# beside its dot, or a line or more below or above where another of the player's names is already there
		var start := spot + Vector2(12, 6)
		var rect := Rect2()
		for line in [0, 1, -1, 2, -2, 3, -3, 4, -4]:
			start = spot + Vector2(12, 6 + line * 22)
			rect = Rect2(start - Vector2(0, 17), Vector2(wide + 2, 21))
			if not taken.any(func(other: Rect2) -> bool: return other.intersects(rect)): break
		on.draw_string_outline(font, start, called, HORIZONTAL_ALIGNMENT_LEFT, -1, 17, 6, Color(0, 0, 0, 0.85 * clear))
		on.draw_string(font, start, called, HORIZONTAL_ALIGNMENT_LEFT, -1, 17, Color(Color.WHITE, clear))
		taken.append(rect)
		taken.append(Rect2(spot - Vector2(8, 8), Vector2(16, 16)))
		placed.append({"text": called, "rect": rect, "kind": "mine", "tile": hex.x})
	if not shown: return
	# no name under a panel: it would only show faintly through it
	for panel: Control in [main.dock, main._panel]:
		if panel.visible: taken.append(panel.get_global_rect())

	var wanted: Array = [] # [how much it matters, text, size, colour, where on the screen, below it by, kind, tile, clearness]
	if hex_px < RACES_UNTIL:
		for race: Dictionary in _races:
			var hex := Vector2i(race["tile"], 3)
			var at: Vector3 = main.to_screen(race["at"], main.top_of(hex))
			wanted.append([1e9 + race["people"], race["name"], RACE_SIZE, race["colour"], at, -maxf(16.0, hex_px * 0.6), "race", race["tile"]])
	for t: Dictionary in _towns:
		var size: int = t["size"]
		var capital: bool = t["capital"]
		if hex_px < (minf(FROM[size - 1], CAPITAL_FROM) if capital else FROM[size - 1]) or mine.has(t["tile"]): continue
		var hex := Vector2i(t["tile"], 3)
		var at: Vector3 = main.to_screen(planet.position_of(hex), main.top_of(hex))
		var matters: float = size * 1e6 + (5e5 if capital else 0.0) + t["people"]
		wanted.append([matters, t["name"], SIZES[size - 1], Color(1.0, 0.93, 0.7) if capital else Color.WHITE, at,
			maxf(13.0, hex_px * 0.5), "town", t["tile"]])
	wanted.sort_custom(func(a: Array, b: Array) -> bool: return a[0] > b[0])

	for label: Array in wanted:
		var at: Vector3 = label[4]
		var clear := smoothstep(0.12, 0.3, at.z) # gone before the ball turns it away
		if clear <= 0.0 or not screen.has_point(Vector2(at.x, at.y)): continue
		var size: int = label[2]
		var text: String = label[1]
		var extent := font.get_string_size(text, HORIZONTAL_ALIGNMENT_LEFT, -1, size)
		# where it belongs, or else on the other side of its spot, or a line further off
		var rect := Rect2()
		var middle := Vector2.ZERO
		var found := false
		# (a race has few others to be, so it looks further)
		var line := signf(label[5]) * (extent.y + 3.0)
		var offs: Array = [label[5], -label[5], label[5] + line]
		if label[6] == "race": offs += [-label[5] - line, label[5] + 2 * line, -label[5] - 2 * line, label[5] + 3 * line]
		for off: float in offs:
			middle = Vector2(at.x, at.y + off)
			rect = Rect2(middle - Vector2(extent.x / 2.0 + 5.0, extent.y / 2.0 + 1.0), extent + Vector2(10, 2))
			if not taken.any(func(other: Rect2) -> bool: return other.intersects(rect)):
				found = true
				break
		if not found: continue
		taken.append(rect)
		placed.append({"text": text, "rect": rect, "kind": label[6], "tile": label[7]})
		on.draw_rect(rect, Color(0.04, 0.05, 0.08, 0.62 * clear)) # a dark plate, so that it reads on snow and sand as on sea
		var start := Vector2(rect.position.x + 5.0, middle.y + font.get_ascent(size) - extent.y / 2.0)
		on.draw_string_outline(font, start, text, HORIZONTAL_ALIGNMENT_LEFT, -1, size, 4, Color(0, 0, 0, 0.9 * clear))
		on.draw_string(font, start, text, HORIZONTAL_ALIGNMENT_LEFT, -1, size, Color(label[3], clear))
