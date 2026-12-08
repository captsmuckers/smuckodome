extends Node3D
## One playing card lying on a table, for drawing card games in 3D (client only; the casino blackjack
## table uses it). Built to read from a normal player camera: a big rank in the top-left corner, a big
## suit pip under it and a bigger one bottom-right, red or black. Cards overlap left-to-right like a dealt
## hand, so the left half of each card (rank + pip) stays visible.
##
## Card ints are the games/blackjack/rules.gd encoding, which is also the cell layout of
## games/blackjack/cards.png: suit * 13 + rank (rank 0 = ace .. 12 = king; suits spades, hearts,
## diamonds, clubs). -1 = face down. The faces are composed once from that atlas (4 suit faces + the back),
## the rank is a Label3D, so 52 cards cost 5 small textures.
##
## The node's own transform is where the card lies (local -Z = the top of the card, +Y = up); deal(),
## slide(), flip() and sweep() animate it with its own _process and stop processing when idle.

const ATLAS := "res://games/blackjack/cards.png"
const CELL := Vector2i(140, 190)
const W := 0.22
const H := 0.31
const RANKS := ["A", "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K"]
const RED := Color(0.8, 0.1, 0.13)
const BLACK := Color(0.07, 0.07, 0.09)
const SLIDE := 0.32
const FLIP := 0.35

static var _faces := {}   # suit 0..3 -> material, -1 -> the back
static var _quad: QuadMesh = null

var face := -2            # -2 not set yet, -1 face down, 0..51
var _body: Node3D         # flips (squash) and lifts; the outer node only moves
var _mesh: MeshInstance3D
var _rank: Label3D
var _from := Transform3D()
var _to := Transform3D()
var _k := 1.0
var _wait := 0.0
var _flip_to := -3
var _flip_k := 0.0
var _flip_wait := 0.0
var _free_after := false
var _snd := ""            # the sound when the next move starts: a deal slides out, a sweep shoves away
static var sounds := 0    # card sounds played (labs: counted even on a headless host)
const AudioS = preload("res://scripts/audio.gd")
var _dark := false


static func suit(c: int) -> int:
	return c / 13


static func is_red(c: int) -> bool:
	return c >= 0 and (suit(c) == 1 or suit(c) == 2)


## The atlas as an Image (the imported texture, or the raw PNG for a content update without its import).
static func _atlas_image() -> Image:
	var img: Image = null
	if ResourceLoader.exists(ATLAS):
		var tex := load(ATLAS) as Texture2D
		if tex != null:
			img = tex.get_image()
	if img == null:
		img = Image.new()
		var buf := FileAccess.get_file_as_bytes(ATLAS)
		if buf.is_empty() or img.load_png_from_buffer(buf) != OK:
			return null
	if img.is_compressed():
		img.decompress()
	if img.has_mipmaps():
		img.clear_mipmaps()
	img.convert(Image.FORMAT_RGBA8)
	return img


static func _mat(img: Image) -> StandardMaterial3D:
	if not img.has_mipmaps():
		img.generate_mipmaps()
	var m := StandardMaterial3D.new()
	m.albedo_texture = ImageTexture.create_from_image(img)
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED   # readable in the dim casino
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA_SCISSOR   # the rounded corners
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	m.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
	return m


## The face image for suit s (-1 = the back), mipmapped. Pure image work: safe on a worker thread.
static func _face_image(src: Image, s: int) -> Image:
	var img: Image
	if s < 0:
		img = src.get_region(Rect2i(0, CELL.y * 4, CELL.x, CELL.y))
	else:
		# The ace's cell, emptied (keeps the real border and corners), then its centre pip, bigger, twice.
		img = src.get_region(Rect2i(0, CELL.y * s, CELL.x, CELL.y))
		img.fill_rect(Rect2i(4, 10, CELL.x - 8, CELL.y - 20), Color.WHITE)
		img.fill_rect(Rect2i(10, 4, CELL.x - 20, CELL.y - 8), Color.WHITE)
		var pip := src.get_region(Rect2i(50, CELL.y * s + 75, 40, 40))
		var small := pip.duplicate() as Image
		small.resize(54, 54, Image.INTERPOLATE_LANCZOS)
		img.blit_rect(small, Rect2i(0, 0, 54, 54), Vector2i(10, 98))
		pip.resize(64, 64, Image.INTERPOLATE_LANCZOS)
		img.blit_rect(pip, Rect2i(0, 0, 64, 64), Vector2i(66, 114))
	img.generate_mipmaps()
	return img


## Compose the faces on a worker thread ahead of time (perf 2026-12-07: done on the first deal it was ~30 ms of
## the casino's build on the owner's PC, ~100 ms here). material() picks them up when they're ready.
static var _task := -1
static var _ready_imgs := {}    # suit -> Image (filled by the worker)
static var _atlas_src: Image = null


static func prepare_async() -> void:
	if _task >= 0 or _faces.has(-1) or not _ready_imgs.is_empty() or DisplayServer.get_name() == "headless":
		return
	_atlas_src = _atlas_image()   # (main thread: reads the texture back)
	if _atlas_src == null:
		return
	_task = WorkerThreadPool.add_task(func():
		var out := {}
		for st in [-1, 0, 1, 2, 3]:
			out[st] = _face_image(_atlas_src, st)
		_ready_imgs = out)


static func _wait_prepared() -> void:
	if _task >= 0:
		WorkerThreadPool.wait_for_task_completion(_task)
		_task = -1
		_atlas_src = null


## suit 0..3 -> a face with that suit's pips (the rank is drawn on top); -1 -> the card back.
## dark: the same, greyed (a dead hand).
static func material(s: int, dark := false) -> StandardMaterial3D:
	if dark:
		if not _faces.has(s + 100):
			var d := material(s).duplicate() as StandardMaterial3D
			d.albedo_color = Color(0.42, 0.42, 0.42)
			_faces[s + 100] = d
		return _faces[s + 100]
	if _faces.has(s):
		return _faces[s]
	_wait_prepared()
	var m: StandardMaterial3D
	if _ready_imgs.has(s):
		m = _mat(_ready_imgs[s])
		_ready_imgs.erase(s)
	else:
		var src := _atlas_image()
		if src == null:
			m = StandardMaterial3D.new()
			m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
			m.albedo_color = Color(0.75, 0.15, 0.15) if s < 0 else Color.WHITE
		else:
			m = _mat(_face_image(src, s))
	_faces[s] = m
	return m


func _init() -> void:
	if _quad == null:
		_quad = QuadMesh.new()
		_quad.size = Vector2(W, H)
	_body = Node3D.new()
	add_child(_body)
	_mesh = MeshInstance3D.new()
	_mesh.mesh = _quad
	_mesh.rotation.x = -PI * 0.5   # flat, texture top toward local -Z
	_mesh.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_body.add_child(_mesh)
	_rank = Label3D.new()
	_rank.font_size = 96
	_rank.pixel_size = W * 0.0053
	_rank.outline_size = 0
	_rank.shaded = false
	_rank.double_sided = true
	_rank.alpha_cut = Label3D.ALPHA_CUT_DISCARD
	_rank.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_rank.rotation.x = -PI * 0.5
	_rank.position = Vector3(-W * 0.25, 0.0012, -H * 0.27)
	_body.add_child(_rank)
	set_process(false)


func _show(c: int) -> void:
	face = c
	_mesh.material_override = material(-1 if c < 0 else suit(c), _dark)
	_rank.visible = c >= 0
	if c >= 0:
		_rank.text = RANKS[c % 13]
		_rank.font_size = 80 if c % 13 == 9 else 96   # "10" is wide
		_rank.modulate = (RED if is_red(c) else BLACK).darkened(0.5 if _dark else 0.0)


## Lie at xf now (late joiners, first sync).
func place(xf: Transform3D, c: int) -> void:
	_show(c)
	transform = xf
	_to = xf
	_k = 1.0
	visible = true


## Slide out of the shoe (from) onto the table (to), after `wait` seconds (hidden until then).
func deal(from: Transform3D, to: Transform3D, c: int, wait := 0.0) -> void:
	_show(c)
	transform = from
	_from = from
	_to = to
	_k = 0.0
	_wait = wait
	_snd = "cs_card_deal"
	visible = wait <= 0.0
	set_process(true)


## Move to a new spot (the hand re-centres when it grows).
func slide(to: Transform3D, wait := 0.0) -> void:
	if to.is_equal_approx(_to):
		return
	_from = transform if _k >= 1.0 else _from
	_to = to
	if _k >= 1.0:
		_k = 0.0
		_wait = wait
	set_process(true)


## Turn over to face c (after `wait` seconds).
func flip(c: int, wait := 0.0) -> void:
	if c == face and _flip_to == -3:
		return
	_flip_to = c
	_flip_k = 0.0
	_flip_wait = wait
	set_process(true)


## Slide away (to the discard rack) and free itself.
func sweep(to: Transform3D, wait := 0.0) -> void:
	_from = transform
	_to = to
	_k = 0.0
	_wait = wait
	_free_after = true
	_snd = "cs_card_sweep"
	set_process(true)


## A dead hand (bust) fades on the felt.
func dim(on: bool) -> void:
	if on != _dark:
		_dark = on
		_show(face)


func busy() -> bool:
	return _k < 1.0 or _flip_to != -3


func _process(dt: float) -> void:
	var moving := false
	if _k < 1.0:
		moving = true
		if _wait > 0.0:
			_wait -= dt
		else:
			visible = true
			if _snd != "":
				_sound(_snd)
				_snd = ""
			_k = minf(1.0, _k + dt / SLIDE)
			var e := 1.0 - pow(1.0 - _k, 3.0)
			transform = _from.interpolate_with(_to, e)
			position.y += sin(_k * PI) * 0.05
			if _k >= 1.0:
				transform = _to
				if _free_after:
					queue_free()
					return
	if _flip_to != -3:
		moving = true
		if _flip_wait > 0.0:
			_flip_wait -= dt
		elif _k >= 1.0:
			if _flip_k <= 0.0:
				_sound("cs_card_flip")
			_flip_k = minf(1.0, _flip_k + dt / FLIP)
			if _flip_k >= 0.5 and face != _flip_to:
				_show(_flip_to)
			_body.scale.x = maxf(absf(cos(_flip_k * PI)), 0.04)
			_body.position.y = sin(_flip_k * PI) * 0.07
			if _flip_k >= 1.0:
				_body.scale.x = 1.0
				_body.position.y = 0.0
				_flip_to = -3
	if not moving:
		set_process(false)


func _sound(ev: String) -> void:
	sounds += 1
	if is_inside_tree():
		AudioS.at(ev, global_position, 0.8)
