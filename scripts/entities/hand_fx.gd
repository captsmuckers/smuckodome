extends Node3D
## What your hands are about to do, drawn on your own screen only (player.gd `_c_hand`):
## - a see-through GHOST where a tap of grab sets the carried thing down (green = fits; red = it won't,
##   striped so it reads without colour, and a tap then only bonks: player.gd `_tap_place`),
## - a dotted ARC and a ring where a throw lands while you wind it up.

const DOTS := 18

var _ghost: MeshInstance3D
var _ghost_mat: StandardMaterial3D
var _foot: MeshInstance3D
var _ring: MeshInstance3D
var _ring_mat: StandardMaterial3D
var _dots: Array = []
var _dot_mat: StandardMaterial3D
var _arc := []          # [p0, v0, land, charge]
var _ghost_xf := Transform3D()
var _has_ghost := false
var _t := 0.0
var _red_mat: StandardMaterial3D   # the red ghost: diagonal stripes (colour-blind friendly)
var _flash := 0.0                  # a bonk on red: the ghost pulses for a moment


func _ready() -> void:
	top_level = true
	physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF   # moved every frame (_process)
	global_transform = Transform3D()
	_ghost_mat = _mat(Color(0.35, 1.0, 0.45, 0.35))
	_red_mat = _mat(Color(1.0, 0.3, 0.25, 0.5))
	_red_mat.albedo_texture = _stripes()
	_red_mat.uv1_triplanar = true
	_red_mat.uv1_world_triplanar = true
	_red_mat.uv1_scale = Vector3.ONE * 2.5
	_red_mat.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	_ghost = MeshInstance3D.new()
	_ghost.mesh = BoxMesh.new()
	_ghost.material_override = _ghost_mat
	_ghost.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(_ghost)
	# A flat outline on the ground under the ghost, so you see the footprint from any angle.
	_foot = MeshInstance3D.new()
	var pm := PlaneMesh.new()
	pm.size = Vector2.ONE
	_foot.mesh = pm
	_foot.material_override = _ghost_mat
	_foot.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(_foot)
	_ring_mat = _mat(Color(1.0, 0.85, 0.2, 0.75))
	_ring = MeshInstance3D.new()
	var tm := TorusMesh.new()
	tm.inner_radius = 0.32
	tm.outer_radius = 0.42
	_ring.mesh = tm
	_ring.material_override = _ring_mat
	_ring.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(_ring)
	_dot_mat = _mat(Color(1.0, 0.95, 0.6, 0.85))
	var sm := SphereMesh.new()
	sm.radius = 0.06
	sm.height = 0.12
	sm.radial_segments = 8
	sm.rings = 4
	for i in DOTS:
		var d := MeshInstance3D.new()
		d.mesh = sm
		d.material_override = _dot_mat
		d.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		add_child(d)
		_dots.append(d)
	show_hand({})


## Diagonal stripes: solid bands and see-through gaps.
static func _stripes() -> ImageTexture:
	var n := 32
	var img := Image.create(n, n, true, Image.FORMAT_RGBA8)
	for y in n:
		for x in n:
			var on := ((x + y) % 16) < 7
			img.set_pixel(x, y, Color(1, 1, 1, 1.0 if on else 0.25))
	img.generate_mipmaps()
	return ImageTexture.create_from_image(img)


## A tap on red: bonk (the sound comes from player.gd `_c_feedback`).
func flash() -> void:
	_flash = 0.25


static func _mat(c: Color) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_color = c
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	return m


func show_hand(h: Dictionary) -> void:
	var g: Array = h.get("ghost", [])
	_has_ghost = not g.is_empty()
	_ghost.visible = _has_ghost
	_foot.visible = _has_ghost
	if _has_ghost:
		var xf: Transform3D = g[0]
		var box: AABB = g[1]
		var ok: bool = g[2]
		_ghost_mat.albedo_color = Color(0.35, 1.0, 0.45, 0.33)
		var mt := _ghost_mat if ok else _red_mat
		if _ghost.material_override != mt:
			_ghost.material_override = mt
			_foot.material_override = mt
		(_ghost.mesh as BoxMesh).size = box.size
		_ghost_xf = xf * Transform3D(Basis(), box.get_center())
		_foot.global_transform = Transform3D(xf.basis * Basis.from_scale(Vector3(box.size.x + 0.12, 1, box.size.z + 0.12)),
			xf * Vector3(box.get_center().x, box.position.y + 0.015, box.get_center().z))
	_arc = h.get("arc", [])
	_ring.visible = not _arc.is_empty()
	for d in _dots:
		d.visible = false


func _process(dt: float) -> void:
	_t += dt
	if _has_ghost:
		# Slides to the new spot instead of jumping (updates arrive ~20 times a second).
		var a := 1.0 - exp(-20.0 * dt)
		var cur := _ghost.global_transform
		if cur.origin.distance_to(_ghost_xf.origin) > 2.0:
			cur = _ghost_xf
		_ghost.global_transform = Transform3D(cur.basis.orthonormalized().slerp(_ghost_xf.basis.orthonormalized(), a), cur.origin.lerp(_ghost_xf.origin, a))
		_ghost_mat.albedo_color.a = 0.28 + sin(_t * 6.0) * 0.07
		_red_mat.albedo_color.a = 0.5 + sin(_t * 6.0) * 0.08
		if _flash > 0.0:
			_flash = maxf(0.0, _flash - dt)
			_red_mat.albedo_color.a = 0.85
			var k := 1.0 + _flash * 0.4
			_ghost.global_transform = Transform3D(_ghost.global_transform.basis.orthonormalized().scaled(Vector3.ONE * k), _ghost.global_transform.origin)
	if _arc.is_empty():
		return
	var p0: Vector3 = _arc[0]
	var v0: Vector3 = _arc[1]
	var land: Vector3 = _arc[2]
	var c: float = _arc[3]
	# Flight time to the landing point (horizontal distance / horizontal speed; straight up: solve y).
	var hv := Vector2(v0.x, v0.z).length()
	var tt := Vector2(land.x - p0.x, land.z - p0.z).length() / hv if hv > 0.5 else 1.0
	tt = maxf(tt, 0.05)
	for i in DOTS:
		var s := (i + 1.0) / (DOTS + 1.0) * tt
		var d: MeshInstance3D = _dots[i]
		d.visible = true
		d.global_position = p0 + v0 * s + Vector3.DOWN * 4.9 * s * s
	_ring.global_position = land + Vector3.UP * 0.05
	_ring.scale = Vector3.ONE * (0.8 + 0.2 * sin(_t * 8.0))
	_ring_mat.albedo_color = Color(1.0, 0.85 - c * 0.5, 0.2, 0.8)
