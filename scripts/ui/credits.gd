extends RefCounted
## Settings > Credits: built from the CREDITS.txt files at runtime, so the list can't drift from them.
## Music rows in audio/CREDITS.txt look like (one per file; the music_pick lab checks every track has one):
##   MUSIC: music_lobby/Wallpaper.ogg | Wallpaper | Kevin MacLeod (incompetech.com) | <source URL> | CC BY 4.0 | <licence URL>
## Other non-comment lines are shown as they are.

const UI = preload("res://scripts/ui/theme.gd")
const FILES := ["res://audio/CREDITS.txt", "res://models/CREDITS.txt", "res://models/surfaces/CREDITS.txt",
	"res://models/characters/CREDITS.txt", "res://models/wear/CREDITS.txt"]
const SET_NAMES := {"music_menu": "Main menu", "music_lobby": "The backyard", "music_casino": "SMUCKO'S (the casino)",
	"music_round": "Party games", "music_racing": "Racing", "music_tense": "Big battles", "music_sporty": "Sports",
	"music_sneaky": "Sneaky games", "music_results": "Results"}


## [{file, title, author, url, licence, licence_url}] from audio/CREDITS.txt.
static func music_rows() -> Array:
	var out: Array = []
	for line: String in _lines("res://audio/CREDITS.txt"):
		if not line.begins_with("MUSIC:"):
			continue
		var f := line.substr(6).split("|")
		if f.size() < 6:
			continue
		out.append({"file": f[0].strip_edges(), "title": f[1].strip_edges(), "author": f[2].strip_edges(),
			"url": f[3].strip_edges(), "licence": f[4].strip_edges(), "licence_url": f[5].strip_edges()})
	return out


## Every other line worth showing (sounds, models...), per file.
static func other_lines() -> Array:
	var out: Array = []
	for path in FILES:
		for line: String in _lines(path):
			if line.begins_with("MUSIC:") or line.begins_with("#"):
				continue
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
	for r in music_rows():
		var set_dir: String = str(r.file).get_slice("/", 0)
		if not by.has(set_dir):
			by[set_dir] = []
			order.append(set_dir)
		by[set_dir].append(r)
	for set_dir in order:
		_sub(v, str(SET_NAMES.get(set_dir, set_dir)))
		for r in by[set_dir]:
			var l := _text(v, "\"%s\"  by %s  (%s)" % [r.title, r.author, r.licence], 15, UI.INK)
			l.tooltip_text = "%s\n%s" % [r.url, r.licence_url]
	_text(v, "Kevin MacLeod tracks (incompetech.com) are licensed under Creative Commons: By Attribution 4.0, creativecommons.org/licenses/by/4.0/. Tracks marked CC0 are public domain. Some tracks are trimmed and volume-matched.", 13, UI.MUTED)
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
