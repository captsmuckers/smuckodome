extends RefCounted
## Settings > Credits: built at runtime from audio/music.txt (the music manifest, scripts/music.gd) and the
## CREDITS.txt files, so the list can't drift from them.

const UI = preload("res://scripts/ui/theme.gd")
const Music = preload("res://scripts/music.gd")
const FILES := ["res://audio/CREDITS.txt", "res://models/CREDITS.txt", "res://models/surfaces/CREDITS.txt",
	"res://models/characters/CREDITS.txt", "res://models/wear/CREDITS.txt"]
## Where a set plays (a set is a place, a shared set or a game id: scripts/music.gd).
const SET_NAMES := {"menu": "Main menu", "lobby": "The yard", "casino": "SMUCKO'S (the casino)",
	"party": "Party games", "racing": "Racing games", "tense": "Big battles", "sporty": "Sports",
	"sneaky": "Sneaky games", "results": "Results",
	# built-in games (add-on games use their META name)
	"moving": "Moving Day", "elevator": "Elevator of Doom", "fire": "Fire Wars", "bridge": "Duct Tape Bridge",
	"hottub": "Hot Tub Rally", "tug": "Tug of War", "siege": "Neighbor Siege", "kart": "Cul-de-sac Cup",
	"paintball": "Backyard Paintball", "lunch": "Lunch Wars", "ltw": "Tower Wars", "tltw": "Tower Wars (teams)",
	"derby": "Cart Derby", "bombs": "Bomb Squad", "lab": "The lab"}
## The licence lines as the authors ask for them (incompetech.com's CC BY wording).
const LICENCE_TEXT := {"CC BY 4.0": "Licensed under Creative Commons: By Attribution 4.0",
	"CC BY 3.0": "Licensed under Creative Commons: By Attribution 3.0", "CC0 1.0": "Creative Commons Zero (CC0)"}
const Registry = preload("res://scripts/registry.gd")


## [{file, sets, title, author, url, licence, licence_url}] from audio/music.txt.
static func music_rows() -> Array:
	return Music.manifest()


## Where a track plays, in words: "Neighbor Siege, Tug of War".
static func places(sets: Array) -> String:
	var out: Array = []
	for s in sets:
		var n := str(SET_NAMES.get(s, ""))
		if n == "" and Registry.has(str(s)):
			n = str(Registry.meta(str(s)).get("name", s)).capitalize()
		out.append(n if n != "" else str(s))
	return ", ".join(out)


## Every other line worth showing (sounds, models...), per file. (CC BY model blocks: MODELS (CC BY) shows them.)
static func other_lines() -> Array:
	var out: Array = []
	for path in FILES:
		var skip := false   # (audio/CREDITS.txt's music block: the MUSIC part of the page shows it)
		var cc_by := false
		for line: String in _lines(path):
			if not line.begins_with("- "):
				cc_by = _is_cc_by(line)
			if line.begins_with("# music begin"):
				skip = true
			elif line.begins_with("# music end"):
				skip = false
			elif not line.begins_with("#") and not skip and not cc_by:
				out.append(line)
	return out


## Models under an attribution licence (CC BY), from the model CREDITS.txt files: a block is a header line
## naming the licence ("... CC BY 3.0, https://creativecommons.org/...") and "- file: "Title" by Author (url)"
## lines. -> [{title, author, url, where, licence, licence_url}]. Shown where players see them (CC BY asks it).
static func cc_by_models() -> Array:
	var out: Array = []
	var re_item := RegEx.create_from_string("^- [^:]+: \"([^\"]+)\" by (.+?) \\((https?://[^)]+)\\)")
	var re_lic := RegEx.create_from_string("CC BY (\\d\\.\\d)")
	var re_url := RegEx.create_from_string("https://creativecommons\\.org/licenses/by/[0-9.]+/?")
	for path in FILES:
		if not str(path).begins_with("res://models"):
			continue
		var head := {}
		for line: String in _lines(path):
			if not line.begins_with("- "):
				head = {}
				if _is_cc_by(line):
					var lm := re_lic.search(line)
					var um := re_url.search(line)
					head = {"where": line.get_slice(" (", 0).trim_suffix(":"), "licence": "CC BY " + (lm.get_string(1) if lm else "3.0"),
						"licence_url": um.get_string() if um else ""}
			elif not head.is_empty():
				var m := re_item.search(line)
				if m:
					out.append({"title": m.get_string(1), "author": m.get_string(2), "url": m.get_string(3),
						"where": head.where, "licence": head.licence, "licence_url": head.licence_url})
	return out


static func _is_cc_by(line: String) -> bool:
	return line.contains("CC BY") or line.contains("CC-BY")


static func _lines(path: String) -> Array:
	var out: Array = []
	if not FileAccess.file_exists(path):
		return out
	for l in FileAccess.get_file_as_string(path).split("\n"):
		var s := l.strip_edges()
		if s != "":
			out.append(s)
	return out


## The Settings page.
static func page() -> Control:
	var sc := ScrollContainer.new()
	sc.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 6)
	v.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	sc.add_child(v)
	_head(v, "MUSIC")
	# One group per author + licence: each track as "Title" Author, where it plays, then the licence lines.
	var by := {}
	var order: Array = []
	for r in music_rows():
		var k := "%s|%s" % [r.author, r.licence]
		if not by.has(k):
			by[k] = []
			order.append(k)
		by[k].append(r)
	for k in order:
		var rows: Array = by[k]
		for r in rows:
			var l := _text(v, "\"%s\" %s" % [r.title, r.author], 15, UI.INK)
			l.tooltip_text = str(r.url)
			_text(v, "    " + places(r.sets), 13, UI.MUTED)
		var lic := str(rows[0].licence)
		_text(v, str(LICENCE_TEXT.get(lic, lic)), 14, UI.INK)
		_text(v, str(rows[0].licence_url), 14, UI.INK)
	_text(v, "Some tracks are trimmed, faded and volume-matched.", 13, UI.MUTED)
	# Attribution models (CC BY): the same layout as the music, title + author, where, licence, link
	var models := cc_by_models()
	if not models.is_empty():
		_head(v, "MODELS (CC BY)")
		for r in models:
			var l2 := _text(v, "\"%s\" %s" % [r.title, r.author], 15, UI.INK)
			l2.tooltip_text = str(r.url)
			_text(v, "    %s  ·  %s" % [r.where, r.url], 13, UI.MUTED)
			_text(v, str(LICENCE_TEXT.get(r.licence, r.licence)), 14, UI.INK)
			_text(v, str(r.licence_url), 14, UI.INK)
	_head(v, "SOUNDS AND MODELS")
	for line in other_lines():
		_text(v, line, 14, UI.INK)
	return sc


static func _head(v: Control, t: String) -> void:
	var l := Label.new()
	l.text = t
	l.add_theme_font_override("font", UI.bold())
	l.add_theme_font_size_override("font_size", 20)
	v.add_child(l)


static func _sub(v: Control, t: String) -> void:
	var l := Label.new()
	l.text = t
	l.add_theme_font_override("font", UI.bold())
	l.add_theme_font_size_override("font_size", 16)
	l.add_theme_color_override("font_color", UI.MUTED)
	v.add_child(l)


static func _text(v: Control, t: String, size: int, col: Color) -> Label:
	var l := Label.new()
	l.text = t
	l.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", col)
	l.mouse_filter = Control.MOUSE_FILTER_PASS
	v.add_child(l)
	return l
