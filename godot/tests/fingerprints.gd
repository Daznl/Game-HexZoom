extends SceneTree
## Checks the game holds the same worlds as dotnet/HexZoom.Tests/fingerprints.json: for 7 worlds, the hash of every level's
## land, top, river, flow, outlets, resource and shore as the game got them, and of the roofs. FingerprintTests.cs checks
## Core against the same file, and every field (heights, water, weather too). Builds nothing: build godot/HexZoomGame.sln first.
##   godot --headless --path godot -s tests/fingerprints.gd

const FILE := "../dotnet/HexZoom.Tests/fingerprints.json"
const WORLD := "user://fingerprint-world.json"

var failures := 0


func _init() -> void:
	var book: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(ProjectSettings.globalize_path("res://").path_join(FILE)))
	for entry: Dictionary in book["Worlds"]:
		var file := FileAccess.open(WORLD, FileAccess.WRITE)
		file.store_string(JSON.stringify({"Seed": entry["Seed"], "Radius": entry["Radius"], "Levels": 4, "Edits": entry["Edits"]}))
		file.close()
		var world := HexWorld.new()
		world.path = WORLD
		var started := Time.get_ticks_msec()
		if not world.reload():
			_check(false, "radius %d seed %d doesn't load" % [entry["Radius"], entry["Seed"]])
			continue
		var took := Time.get_ticks_msec() - started
		var expected: Dictionary = entry["Fingerprints"]
		var wrong: Array[String] = []
		for level in range(1, world.planet.levels + 1):
			var fields := {"land": world.lands[level - 1], "top": world.tops[level - 1].to_byte_array(), "river": world.rivers[level],
				"flow": world.flows[level], "outlets": world.outlets[level], "resource": world.resources[level], "holds": world._bridge.HoldsOn(level).to_byte_array(), "shore": world.shores[level]}
			for field: String in fields:
				if _hash(fields[field]) != expected[str(level)][field]: wrong.append("level %d %s" % [level, field])
		if _hash(world.roofs.to_byte_array()) != expected["roofs"]["roofs"]: wrong.append("roofs")
		if world.planet.levels != 4: wrong.append("%d levels" % world.planet.levels)
		_check(wrong.is_empty(), "radius %d seed %d, %d edits, loaded in %d ms%s" % [entry["Radius"], entry["Seed"], entry["Edits"].size(),
			took, "" if wrong.is_empty() else ": " + ", ".join(wrong)])
	DirAccess.remove_absolute(ProjectSettings.globalize_path(WORLD))
	print("ALL PASSED" if failures == 0 else "%d FAILED" % failures)
	quit(failures)


static func _hash(bytes: PackedByteArray) -> String:
	var context := HashingContext.new()
	context.start(HashingContext.HASH_SHA256)
	context.update(bytes)
	return context.finish().hex_encode().substr(0, 16)


func _check(ok: bool, what: String) -> void:
	print("%s  %s" % ["ok  " if ok else "FAIL", what])
	if not ok: failures += 1
