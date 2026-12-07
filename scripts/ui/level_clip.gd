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
##
## MODE CLIPS ("how it plays", the pre-match screen; docs/designs/prematch_screen.md section 3):
##   var ok: bool = c.show_mode_clip("paintball")  # loops the mode's gameplay clip; false = no clip yet, so it
##                                                  # shows the vote tile's still picture, slowly panning, with a
##                                                  # small CLIP SOON tag (c.fallback_tag = false hides the tag)
##   LevelClip.has_mode_clip(mode_id)               # is there one
##   Give it a 16:9 size (clips are 640x360; a .ogv stretches to the Control, pictures are cropped to cover it).
## Clips (tools/clips.sh records them; scripts/clips.gd lists them) are res://clips/<mode>.ogv, 640x360 Ogg Theora
## at ~12 fps played by a VideoStreamPlayer child (a short dip at the loop point), or res://clips/<mode>.sdclip,
## a WebP flipbook (tools/clip_pack.py) decoded one frame at a time into one ImageTexture, its last LOOP_FADE
## frames crossfaded into the start. They aren't in git: clips/ is gitignored and tools/pack.gd puts them in
## content.pck when the publishing machine has them (scripts/clips.gd says why). Calling show_level /
## show_levels / show_still afterwards switches back to the level flipbook.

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

const Clips = preload("res://scripts/clips.gd")
const LOOP_FADE := 6           # mode clips: frames crossfaded from the end into the start
const PAN_TIME := 14.0         # the still fallback's slow pan, seconds one way
var fallback_tag := true
var _clip := {}              # the playing mode clip: {"h": header, "bytes", "base", "t", "shown", "tex_a", "tex_b"}
var _pan := -1.0             # still fallback: >= 0 while panning
var _tag: Label
var _video: VideoStreamPlayer
const VIDEO_DIP := 0.3         # .ogv clips: seconds of fade at each end of the loop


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


static func has_mode_clip(mode_id: String) -> bool:
	return Clips.path_for(mode_id) != ""


## A clip file's length in seconds (0 = missing or doesn't decode). The clip_present lab uses it.
static func clip_seconds(path: String) -> float:
	if path.ends_with(".ogv"):
		var v := VideoStreamPlayer.new()
		var s := VideoStreamTheora.new()
		s.file = path
		v.stream = s
		var n := v.get_stream_length()
		v.free()
		return n
	var c := read_sdclip(path)
	if c.is_empty() or decode_frame(c, 0) == null or decode_frame(c, int(c.h.frames) - 1) == null:
		return 0.0
	return float(c.h.frames) / maxf(1.0, float(c.h.get("fps", 12)))


## {"h": header, "bytes": PackedByteArray, "base": blob start} or {} (missing / damaged).
static func read_sdclip(path: String) -> Dictionary:
	var b := FileAccess.get_file_as_bytes(path)
	if b.size() < 12 or b.slice(0, 8).get_string_from_ascii() != "SDCLIP1\n":
		return {}
	var n := b.decode_u32(8)
	var h = JSON.parse_string(b.slice(12, 12 + n).get_string_from_utf8())
	if not (h is Dictionary) or int(h.get("frames", 0)) < 1 or (h.get("offsets", []) as Array).size() != int(h.frames):
		return {}
	return {"h": h, "bytes": b, "base": 12 + n}


static func decode_frame(c: Dictionary, k: int) -> Image:
	var h: Dictionary = c.h
	var o := int(c.base) + int(h.offsets[k])
	var data: PackedByteArray = (c.bytes as PackedByteArray).slice(o, o + int(h.sizes[k]))
	var im := Image.new()
	var err := im.load_webp_from_buffer(data) if str(h.get("fmt", "webp")) == "webp" else im.load_jpg_from_buffer(data)
	return im if err == OK else null


## Play the mode's gameplay clip (true), or its still picture with a slow pan (false). See the top of the file.
func show_mode_clip(mode_id: String) -> bool:
	if _mode == "clip:" + mode_id:
		return not _clip.is_empty()
	_mode = "clip:" + mode_id
	_levels = []
	_sheets = []
	_stills = []
	_frames_a.clear()
	_clip = {}
	_b.texture = null
	_b.modulate.a = 0.0
	_a.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_pan = -1.0
	_stop_video()
	var path := Clips.path_for(mode_id)
	if path.ends_with(".ogv"):
		if _video == null:
			_video = VideoStreamPlayer.new()
			_video.mouse_filter = Control.MOUSE_FILTER_IGNORE
			_video.expand = true
			_video.loop = true
			_video.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
			add_child(_video)
			move_child(_video, 2)   # (over the pictures, under the tag)
		var s := VideoStreamTheora.new()
		s.file = path
		_video.stream = s
		_video.visible = true
		_video.autoplay = true   # (not in the tree yet: it starts when it gets there)
		_a.texture = _load(Clips.still_path(mode_id))   # (under the video: shows through the loop dip)
		if _video.is_inside_tree():
			_video.play()
		_clip = {"video": true}
		_set_tag(false)
		return true
	if path != "":
		var c := read_sdclip(path)
		var im := decode_frame(c, 0) if not c.is_empty() else null
		if im != null:
			c["t"] = 0.0
			c["shown"] = 0
			c["tex_a"] = ImageTexture.create_from_image(im)
			c["tex_b"] = ImageTexture.create_from_image(im)
			_clip = c
			_a.texture = c.tex_a
			_b.texture = c.tex_b
			_set_tag(false)
			return true
	_a.texture = _load(Clips.still_path(mode_id))
	_pan = 0.0
	_set_tag(fallback_tag)
	return false


func _stop_video() -> void:
	if _video != null:
		_video.stop()
		_video.stream = null
		_video.visible = false


func showing_mode_clip() -> bool:
	return not _clip.is_empty()


func _set_tag(on: bool) -> void:
	if on and _tag == null:
		_tag = Label.new()
		_tag.text = "CLIP SOON"
		_tag.mouse_filter = Control.MOUSE_FILTER_IGNORE
		_tag.add_theme_font_size_override("font_size", 12)
		_tag.add_theme_constant_override("outline_size", 5)
		_tag.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.8))
		_tag.set_anchors_and_offsets_preset(Control.PRESET_BOTTOM_RIGHT)
		_tag.grow_horizontal = Control.GROW_DIRECTION_BEGIN
		_tag.grow_vertical = Control.GROW_DIRECTION_BEGIN
		_tag.offset_right = -8
		_tag.offset_bottom = -6
		add_child(_tag)
	if _tag != null:
		_tag.visible = on


func _clip_tick(dt: float) -> void:
	if _clip.has("video"):
		var dur := _video.get_stream_length()
		var pos := _video.stream_position
		_video.modulate.a = clampf(minf(pos, dur - pos) / VIDEO_DIP, 0.0, 1.0) if dur > VIDEO_DIP * 4.0 else 1.0
		return
	var h: Dictionary = _clip.h
	var n := int(h.frames)
	var fade := LOOP_FADE if n > LOOP_FADE * 3 else 0
	_clip.t = float(_clip.t) + dt * float(h.get("fps", 12))
	if float(_clip.t) >= float(n):   # (from the second pass on the loop starts at `fade`: those frames faded in)
		_clip.t = fmod(float(_clip.t) - float(n), float(n - fade)) + float(fade)
	var k := int(_clip.t)
	if k == int(_clip.shown):
		return
	_clip.shown = k
	var im := decode_frame(_clip, k)
	if im != null:
		(_clip.tex_a as ImageTexture).update(im)
	if fade > 0 and k >= n - fade:
		var j := k - (n - fade)
		var im2 := decode_frame(_clip, j)
		if im2 != null:
			(_clip.tex_b as ImageTexture).update(im2)
		_b.modulate.a = float(j + 1) / float(fade + 1)
	else:
		_b.modulate.a = 0.0


## The still fallback: a slow side-to-side pan over a slightly enlarged picture.
func _pan_tick(dt: float) -> void:
	_pan += dt
	var u := 0.5 - 0.5 * cos(PI * _pan / PAN_TIME)
	var extra := size * 0.08
	_a.set_anchors_preset(Control.PRESET_TOP_LEFT)
	_a.size = size + extra
	_a.position = Vector2(-extra.x * u, -extra.y * 0.5)


func show_levels(mode_id: String, levels: Array) -> void:
	if mode_id == _mode and levels == _levels:
		return
	_leave_mode_clip()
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
	_leave_mode_clip()
	_mode = ""
	_levels = []
	_sheets = [null]
	_stills = [tex]
	_idx = 0
	_use(0)


func _leave_mode_clip() -> void:
	if _clip.is_empty() and _pan < 0.0:
		return
	_clip = {}
	_pan = -1.0
	_stop_video()
	_set_tag(false)
	_a.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_b.modulate.a = 0.0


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
	var shown := is_visible_in_tree()
	if _video != null and _video.is_playing() and _video.paused == shown:
		_video.paused = not shown   # (a hidden clip stops decoding)
	if not shown:
		return
	if not _clip.is_empty():
		_clip_tick(dt)
		return
	if _pan >= 0.0:
		_pan_tick(dt)
		return
	if _frames_a.is_empty():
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
