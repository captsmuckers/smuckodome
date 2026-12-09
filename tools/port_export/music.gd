extends RefCounted
## Golden cases: scripts/music.gd (C#: port/core/Audio/MusicPlan.cs, tests: port/tests/Audio/MusicPlanTests.cs).
## The manifest is passed as text (case "manifest"); set_for gets the mode's META facts as inputs.

const Music = preload("res://scripts/music.gd")
const Registry = preload("res://scripts/registry.gd")
const Game = preload("res://scripts/game.gd")
const SRC := "scripts/music.gd"


## An object with a `music` var, like a mode node that sets its own music.
func _own(v: String) -> Object:
	var s := GDScript.new()
	s.source_code = "extends RefCounted\nvar music := %s\n" % JSON.stringify(v)
	s.reload()
	return s.new()


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 9113
	var items: Array

	# manifest(): the real audio/music.txt plus hand-made edge texts (comments, short lines, blank sets, aliases).
	items = []
	var real := FileAccess.get_file_as_string(Music.MANIFEST)
	var texts := [real, "", "# only a comment\n\n",
		"a.ogg|round, lobby ,,menu|T|A|U|L|LU\nshort|line\n  b.ogg | tense |Title 2| Me |u|l|lu|extra\n#c.ogg|x|y|z|u|l|lu",
		"x.ogg||Silent|N|U|L|LU\r\ny.ogg|party,round|P|Q|R|S|T\n",
		"\t z.ogg |sneaky,sporty, racing|Z|Y|X|W|V   \n\n\n"]
	for k in texts.size():
		items.append({"id": "manifest#%d" % k, "in": {"text": texts[k]}, "out": _parse(texts[k])})
	w.write_case("manifest", SRC, items)

	# tracks(set) over the real manifest.
	var sets: Array = Music.SETS.duplicate() + ["round", "nope", ""]
	for id in Registry.ids():
		sets.append(id)
	for id in Game.MODES.keys():
		sets.append(id)
	items = []
	for s in sets:
		items.append({"id": "tracks(%s)" % s, "in": {"set": s}, "out": Music.tracks(s)})
	w.write_case("tracks", SRC, items)

	# set_for(id, mode): every registry id, built-in id and some unknowns; with and without the mode's own var.
	# The test passes the META facts from "in" (meta_music = str(META.music) or null when absent).
	items = []
	var ids: Array = []
	for id in Registry.ids():
		ids.append(id)
	for id in Game.MODES.keys():
		ids.append(id)
	ids += ["unknown_game", "", "round", "party"]
	for id in ids:
		var m: Dictionary = Registry.meta(id)
		var mm = str(m.music) if m.has("music") else null
		var inp := {"id": id, "own": null, "meta_music": mm, "meta_long": bool(m.get("long", false)),
			"meta_type": str(m.get("type", ""))}
		items.append({"id": "set_for(%s)" % id, "in": inp, "out": Music.set_for(id, null)})
		for own in ["", "round", "tense", "my_own"]:
			var inp2 := inp.duplicate()
			inp2["own"] = own
			items.append({"id": "set_for(%s, own=%s)" % [id, own], "in": inp2, "out": Music.set_for(id, _own(own))})
	w.write_case("set_for", SRC, items)

	# canon, valid_set (registry ids are passed in as "registry"), place.
	items = []
	var builtin: Array = Game.MODES.keys()
	var reg: Array = Registry.ids()
	for s in sets + ["zz", "Menu", "results"]:
		items.append({"id": "names(%s)" % s, "in": {"s": s, "builtin": builtin, "registry": reg},
			"out": {"canon": Music.canon(s), "valid": Music.valid_set(s, builtin), "valid_nobuiltin": Music.valid_set(s)}})
	items.append({"id": "place", "in": {"s": "", "builtin": [], "registry": reg},
		"out": {"canon": "", "valid": Music.valid_set("", []), "valid_nobuiltin": Music.valid_set(""),
			"place_true": Music.place(true), "place_false": Music.place(false)}})
	w.write_case("names", SRC, items)

	items = []
	var lens := [-1.0, 0.0, 0.001, 1.0, 7.5, 10.0, 13.3, 44.999, 45.0, 45.001, 80.0, 123.456]
	for k in 200:
		lens.append(snappedf(g.randf_range(0.01, 200.0), 0.001))
	for L in lens:
		items.append({"id": "play_time(%s)" % L, "in": {"length": L}, "out": Music.play_time(L)})
	w.write_case("play_time", SRC, items)

	# shuffle(n, last, rng): seeded rng; the state after proves the draw count.
	items = []
	for k in 400:
		var n: int = [0, 1, 2, 3, 5, 8, 13][k % 7] if k < 70 else g.randi_range(0, 20)
		var last := g.randi_range(-1, n)
		var s := g.randi_range(0, 1 << 30) if k > 2 else k
		var rng := RandomNumberGenerator.new()
		rng.seed = s
		var order := Music.shuffle(n, last, rng)
		items.append({"id": "shuffle#%d n=%d last=%d" % [k, n, last], "in": {"n": n, "last": last, "seed": s},
			"out": {"order": order, "state": rng.state}})
	w.write_case("shuffle", SRC, items)


## manifest() on a given text: the real parser from scripts/music.gd, with MANIFEST pointed at a temp file.
func _parse(text: String) -> Array:
	var path := "user://_port_export_music.txt"
	var f := FileAccess.open(path, FileAccess.WRITE)
	f.store_string(text)
	f.close()
	var src := FileAccess.get_file_as_string("res://scripts/music.gd")
	var key := 'const MANIFEST := "res://audio/music.txt"'
	assert(src.contains(key))
	var s := GDScript.new()
	s.source_code = src.replace(key, 'const MANIFEST := "%s"' % path)
	s.reload()
	var rows: Array = s.manifest()
	DirAccess.remove_absolute(ProjectSettings.globalize_path(path))
	return rows
