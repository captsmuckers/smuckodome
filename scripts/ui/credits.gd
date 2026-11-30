extends RefCounted
## Settings > Credits: built at runtime from audio/music.txt (the music manifest, scripts/music.gd) and the
## CREDITS.txt files, so the list can't drift from them.

const UI = preload("res://scripts/ui/theme.gd")
const Music = preload("res://scripts/music.gd")
const FILES := ["res://audio/CREDITS.txt", "res://models/CREDITS.txt", "res://models/surfaces/CREDITS.txt",
	"res://models/characters/CREDITS.txt", "res://models/wear/CREDITS.txt"]
const SET_NAMES := {"menu": "Main menu", "lobby": "The backyard", "casino": "SMUCKO'S (the casino)",
	"party": "Party games", "racing": "Racing", "tense": "Big battles", "sporty": "Sports",
	"sneaky": "Sneaky games", "results": "Results"}


## [{file, sets, title, author, url, licence, licence_url}] from audio/music.txt.
static func music_rows() -> Array:
	return Music.manifest()


## Every other line worth showing (sounds, models...), per file.
static func other_lines() -> Array:
	var out: Array = []
	for path in FILES:
		for line: String in _lines(path):
			if not line.begins_with("#"):
				out.append(line)
	return out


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
	var by := {}
	var order: Array = []
	var lic := {}
	for r in music_rows():
		var s: String = str(r.sets[0]) if not (r.sets as Array).is_empty() else ""
		if not by.has(s):
			by[s] = []
			order.append(s)
		by[s].append(r)
		lic[str(r.licence)] = str(r.licence_url)
	for s in order:
		_sub(v, str(SET_NAMES.get(s, s)))
		for r in by[s]:
			var l := _text(v, "\"%s\"  by %s  (%s)" % [r.title, r.author, r.licence], 15, UI.INK)
			l.tooltip_text = "%s\n%s" % [r.url, r.licence_url]
	for k in lic:
		_text(v, "%s: %s" % [k, lic[k]], 13, UI.MUTED)
	_text(v, "Some tracks are trimmed, faded and volume-matched.", 13, UI.MUTED)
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
