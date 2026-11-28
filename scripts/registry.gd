extends RefCounted
## Every mini-game the lobby can vote for.
## - Built-in games live in scripts/modes/ and are listed in lobby.gd GAMES.
## - Add-on games live in their own folder games/<id>/ and register themselves: game.gd with a
##   `const META := {...}` (see docs/MINIGAMES.md). Drop the folder in and the game shows up in
##   the vote menu, the how-to-play card, the tests, and the content pack, with no other file to edit.

const DIR := "res://games"
const REQUIRED := ["id", "name", "type", "card"]
const TYPES := ["Free-for-all", "Teams", "1 vs All", "Co-op", "Crews"]

static var _scripts := {}   # id -> GDScript
static var _meta := {}      # id -> META
static var _scanned := false


static func _scan() -> void:
	if _scanned:
		return
	_scanned = true
	for sub in _list_dirs(DIR):
		if sub.begins_with("_"):
			continue   # _template and other non-games
		var path := "%s/%s/game.gd" % [DIR, sub]
		if not ResourceLoader.exists(path):
			continue
		var s = load(path)
		if not (s is GDScript) or not s.get_script_constant_map().has("META"):
			push_warning("games/%s: game.gd has no META, skipped" % sub)
			continue
		var m: Dictionary = s.get_script_constant_map()["META"]
		var bad := problems(m, sub)
		if not bad.is_empty():
			push_warning("games/%s skipped: %s" % [sub, "; ".join(PackedStringArray(bad))])
			continue
		_scripts[m.id] = s
		_meta[m.id] = m


## Works in the editor, in exported games and in content packs (ResourceLoader knows about remaps).
static func _list_dirs(path: String) -> Array:
	var out: Array = []
	if ResourceLoader.has_method("list_directory"):
		for e in ResourceLoader.list_directory(path):
			if str(e).ends_with("/"):
				out.append(str(e).trim_suffix("/"))
	else:
		var d := DirAccess.open(path)
		if d != null:
			for e in d.get_directories():
				out.append(e)
	out.sort()
	return out


## What's wrong with a META (empty = fine). Also used by tools/check_game.gd.
static func problems(m: Dictionary, folder: String) -> Array:
	var bad: Array = []
	for k in REQUIRED:
		if not m.has(k):
			bad.append("META is missing \"%s\"" % k)
	if bad.is_empty():
		if str(m.id) != folder:
			bad.append("META.id \"%s\" must match the folder name \"%s\"" % [m.id, folder])
		if not TYPES.has(str(m.type)):
			bad.append("META.type must be one of %s" % ", ".join(PackedStringArray(TYPES)))
		if not (m.card is Dictionary) or not m.card.has("goal") or not m.card.has("how"):
			bad.append("META.card needs \"goal\" and \"how\"")
		if str(m.id).to_lower() != str(m.id) or str(m.id).contains(" ") or str(m.id).contains(":"):
			bad.append("META.id must be lower_snake_case")
	return bad


static func ids() -> Array:
	_scan()
	return _meta.keys()


static func has(id: String) -> bool:
	_scan()
	return _meta.has(id)


static func script_of(id: String) -> GDScript:
	_scan()
	return _scripts.get(id)


static func meta(id: String) -> Dictionary:
	_scan()
	return _meta.get(id, {})


## [id, NAME, type] rows like lobby.gd GAMES.
static func game_rows() -> Array:
	_scan()
	var out: Array = []
	for id in _meta:
		out.append([id, _meta[id].name, _meta[id].type])
	return out


static func is_quick(id: String) -> bool:
	return bool(meta(id).get("quick", false))


static func picture_path(id: String) -> String:
	return "%s/%s/level.png" % [DIR, id]
