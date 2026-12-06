extends Control
## LEVEL CLIP: a level's animated preview, for map / track / cup pickers (the pre-game map vote, the vote menu's
## DEFAULT MAP card, and the pre-match screen to come). A flipbook of a fly-over pre-rendered by
## tools/level_clips.sh (scripts/clip_render.gd) into one JPG sheet per level: ui/clips/<mode>_<level>.jpg,
## COLS x ROWS frames of TILE pixels, played at FPS with a crossfade between frames. No 3D, no SubViewport:
## it costs two TextureRects, and it only advances while visible in the tree.
##
## API (all client-side, no networking):
##   var c = preload("res://scripts/ui/level_clip.gd").new()   # a Control: size it like any other
##   c.show_level("kart", "court")                 # one level, looping
##   c.show_levels("kart", ["court", "beach", ...]) # several in turn (a cup): one pass each, then round again
##   c.show_still(texture)                         # a still picture (RANDOM, a level with no clip yet)
##   c.level_changed (signal: index) / c.current_index() / c.current_level()   # which one is showing (the cup row)
##   LevelClip.has_clip(mode, level) / LevelClip.path_for(mode, level)
## A level without a clip file falls back to its still card picture (ui/levels/<mode>_<level>.png) or blank.

signal level_changed(index: int)

const COLS := 6
const ROWS := 4
const FRAMES := 24
const TILE := Vector2i(256, 144)
const FPS := 6.0

var _a: TextureRect
var _b: TextureRect
var _sheets: Array = []      # Texture2D (or null) per level
var _stills: Array = []
var _levels: Array = []
var _mode := ""
var _t := 0.0
var _idx := 0
var _frames_a: Array = []    # AtlasTextures for the current sheet (built once per sheet)
static var _cache := {}      # path -> Texture2D


static func path_for(mode_id: String, level_id: String) -> String:
	return "res://ui/clips/%s_%s.jpg" % [mode_id, level_id]


static func has_clip(mode_id: String, level_id: String) -> bool:
	return ResourceLoader.exists(path_for(mode_id, level_id))


static func _load(path: String) -> Texture2D:
	if _cache.has(path):
		return _cache[path]
	var t: Texture2D = load(path) as Texture2D if ResourceLoader.exists(path) else null
	_cache[path] = t
	return t


func _init() -> void:
	clip_contents = true
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	_a = _rect()
	_b = _rect()
	add_child(_a)
	add_child(_b)


func _rect() -> TextureRect:
	var r := TextureRect.new()
	r.mouse_filter = Control.MOUSE_FILTER_IGNORE
	r.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	r.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	r.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	return r


func show_level(mode_id: String, level_id: String) -> void:
	show_levels(mode_id, [level_id])


func show_levels(mode_id: String, levels: Array) -> void:
	if mode_id == _mode and levels == _levels:
		return
	_mode = mode_id
	_levels = levels.duplicate()
	_sheets.clear()
	_stills.clear()
	for l in _levels:
		_sheets.append(_load(path_for(mode_id, str(l))))
		_stills.append(_load("res://ui/levels/%s_%s.png" % [mode_id, str(l)]))
	_idx = 0
	_t = 0.0
	_use(0)


func show_still(tex: Texture2D) -> void:
	_mode = ""
	_levels = []
	_sheets = [null]
	_stills = [tex]
	_idx = 0
	_use(0)


func current_index() -> int:
	return _idx


func current_level() -> String:
	return str(_levels[_idx]) if _idx < _levels.size() else ""


func _use(i: int) -> void:
	_idx = i
	_frames_a.clear()
	var sh: Texture2D = _sheets[i] if i < _sheets.size() else null
	if sh != null:
		for k in FRAMES:
			var at := AtlasTexture.new()
			at.atlas = sh
			at.region = Rect2((k % COLS) * TILE.x, (k / COLS) * TILE.y, TILE.x, TILE.y)
			_frames_a.append(at)
		_a.texture = _frames_a[0]
		_b.texture = _frames_a[1]
		_b.modulate.a = 0.0
	else:
		_a.texture = _stills[i] if i < _stills.size() else null
		_b.texture = null
	level_changed.emit(i)


func _process(dt: float) -> void:
	if _frames_a.is_empty() or not is_visible_in_tree():
		return
	_t += dt * FPS
	if _t >= float(FRAMES):
		_t -= float(FRAMES)
		if _levels.size() > 1:   # (a cup: the next track's clip)
			_use((_idx + 1) % _levels.size())
			if _frames_a.is_empty():
				return
	var k := int(_t) % FRAMES
	_a.texture = _frames_a[k]
	_b.texture = _frames_a[(k + 1) % FRAMES]
	_b.modulate.a = _t - floorf(_t)
