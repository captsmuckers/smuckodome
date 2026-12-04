extends RefCounted
const Models = preload("res://scripts/models.gd")
## Geometry helpers. Levels are built from code so every file stays plain text.

static var _mats := {}

# ---- Look: one house style for code-built boxes and Kenney models ("toy diorama") ----
# Every colour a mode passes is graded into a tight warm palette and gets a soft painted surface
# (grass, planks, asphalt, brick, siding...) picked from its colour, mapped in metres (triplanar,
# object space) so big boxes never stretch and moving props don't swim. Soft two-tone (toon) light +
# a thin warm ink outline on small/medium things ties them to the Kenney models, which get the same
# treatment in models.gd. Textures: models/surfaces (tools/gen_surfaces.py); the two shaders are inline below
# so content updates (which ship .gd and raw .png only) carry them. Physics is untouched.
const SURF := "res://models/surfaces/"
# Semantic colours (same values as Mode.GRASS etc.) -> surface. Anything else is classified by hue.
const _EXACT := [[Color(0.36, 0.62, 0.28), "grass"], [Color(0.22, 0.22, 0.24), "asphalt"], [Color(0.93, 0.88, 0.78), "siding"],
	[Color(0.55, 0.38, 0.22), "planks"], [Color(0.32, 0.2, 0.12), "planks"], [Color(0.95, 0.95, 0.95), "paint"],
	[Color(0.08, 0.08, 0.08), "paint"]]
# surface -> [texture, metres per tile, roughness]
const _SURFS := {
	"grass": ["grass", 4.0, 1.0], "asphalt": ["asphalt", 3.0, 0.9], "siding": ["siding", 1.6, 0.8],
	"planks": ["planks", 2.0, 0.75], "grain": ["grain", 1.5, 0.7], "paint": ["paint", 3.0, 0.7],
	"concrete": ["concrete", 3.0, 0.9], "brick": ["brick", 1.6, 0.9], "tiles": ["tiles", 1.2, 0.4],
	"dirt": ["dirt", 3.0, 1.0], "leaves": ["leaves", 1.5, 1.0]}
## "toy" (default): soft toon + ink outlines. "flat": the old untextured look. "clean": textures, plain light.
## "paint": textures + soft toon, no outlines. Pick with --style=NAME (comparison shots).
static var style := ""
## Ink outlines on boxes and models: one extra unlit draw per outlined mesh (about +40-70% draw calls
## in a busy level). A "Low" graphics preset can set Build.outlines = false before a level is built.
static var outlines := true
static var _tex := {}
static var _outline: ShaderMaterial = null
static var _water: Dictionary = {}


static func _style() -> String:
	if style == "":
		style = "toy"
		for a in OS.get_cmdline_user_args():
			if a.begins_with("--style="):
				style = a.substr(8)
		if style != "toy":
			outlines = false
	return style


static func surface_tex(n: String) -> Texture2D:
	if not _tex.has(n):
		_tex[n] = png(SURF + n + ".png")
	return _tex[n]


## A texture from a .png: the imported one, or (a content update that arrived without Godot's import
## files) the raw PNG read straight from the pack, with mipmaps. Null if it isn't there.
static func png(path: String) -> Texture2D:
	if ResourceLoader.exists(path):
		var t = load(path)
		if t is Texture2D:
			return t
	var buf := FileAccess.get_file_as_bytes(path)
	var img := Image.new()
	if buf.size() == 0 or img.load_png_from_buffer(buf) != OK:
		return null
	img.generate_mipmaps()
	return ImageTexture.create_from_image(img)


## Which painted surface a colour gets.
static func surface_of(c: Color) -> String:
	for e in _EXACT:
		if Color(c, 1.0).is_equal_approx(e[0]):
			return e[1]
	var h := c.h
	var s := c.s
	var v := c.v
	if s < 0.22:
		if v < 0.2:
			return "asphalt"
		if v < 0.4:
			return "brick"   # dark grey walls read as cinder block
		return "concrete" if v < 0.8 else "paint"
	if h >= 0.17 and h <= 0.45 and s > 0.3 and v < 0.85:
		return "leaves" if v < 0.5 else "grass"
	if (h <= 0.04 or h >= 0.97) and s > 0.45 and s < 0.82 and v > 0.35 and v < 0.75:
		return "brick"
	if h > 0.04 and h < 0.13 and s > 0.3 and v < 0.75:
		return "grain" if v > 0.2 else "dirt"
	if h > 0.5 and h < 0.62 and s > 0.4 and v > 0.7:
		return "tiles"
	return "paint"


## The house palette: everything a bit softer and warmer (team colours stay readable).
static func grade(c: Color) -> Color:
	if _style() == "flat":
		return c
	var h := c.h
	var s := minf(c.s * 0.85, 0.72)
	var v := 0.04 + c.v * 0.88
	if h > 0.17 and h < 0.52:   # greens/teals: calmer, a touch toward leaf green (no neon, no olive)
		h = lerpf(h, 0.3, 0.3)
		s = minf(s, 0.55)
	var o := Color.from_hsv(h, s, v, c.a)
	return Color(o.r * 1.03, o.g * 1.0, o.b * 0.94, c.a)


## Shared material for a colour (also what props, players and modes use).
static func mat(c: Color) -> StandardMaterial3D:
	var k := c.to_html()
	if not _mats.has(k):
		var m := StandardMaterial3D.new()
		m.albedo_color = c
		m.roughness = 0.85
		if c.a < 0.99:
			m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		_stylise(m, surface_of(c))
		_mats[k] = m
	return _mats[k]


static func _stylise(m: StandardMaterial3D, surf: String) -> void:
	var st := _style()
	if st == "flat":
		return
	var c := grade(m.albedo_color)
	var sd: Array = _SURFS.get(surf, _SURFS["paint"])
	var t := surface_tex(sd[0])
	if t != null and m.transparency == BaseMaterial3D.TRANSPARENCY_DISABLED:
		m.albedo_texture = t
		m.uv1_triplanar = true
		m.uv1_triplanar_sharpness = 4.0
		m.uv1_scale = Vector3.ONE / float(sd[1])
		m.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
		if surf != "paint" and surf != "tiles":
			c = Color(c.r * 1.1, c.g * 1.1, c.b * 1.1, c.a)   # those detail maps average ~0.9
	m.albedo_color = c
	m.roughness = sd[2]
	toon(m)


## Soft toon lighting for any StandardMaterial3D (models.gd uses it on Kenney materials too).
static func toon(m: BaseMaterial3D) -> void:
	match _style():
		"toy":
			m.diffuse_mode = BaseMaterial3D.DIFFUSE_TOON
			m.specular_mode = BaseMaterial3D.SPECULAR_DISABLED
			m.roughness = 0.7   # toon: roughness = softness of the light/shadow edge
			m.rim_enabled = true
			m.rim = 0.12
			m.rim_tint = 0.6
		"paint":
			m.diffuse_mode = BaseMaterial3D.DIFFUSE_TOON
			m.specular_mode = BaseMaterial3D.SPECULAR_DISABLED
			m.roughness = 0.9
			m.rim_enabled = true
			m.rim = 0.3
			m.rim_tint = 0.5
		"clean":
			m.diffuse_mode = BaseMaterial3D.DIFFUSE_LAMBERT_WRAP
			m.specular_mode = BaseMaterial3D.SPECULAR_SCHLICK_GGX
			m.metallic_specular = 0.25


static var _shaders := {}


static func _shader(code: String) -> Shader:
	if not _shaders.has(code):
		var sh := Shader.new()
		sh.code = code
		_shaders[code] = sh
	return _shaders[code]


const OUTLINE_SHADER := """// Ink outline for the "toy" look (scripts/build.gd ink()). Used as material_overlay: the back faces,
// pushed out along the normal by an amount that grows with distance, so the line stays about the same
// width on screen whatever the model's scale. One extra cheap unlit pass per outlined mesh.
shader_type spatial;
render_mode unshaded, cull_front, depth_draw_opaque, shadows_disabled;

uniform vec4 ink : source_color = vec4(0.2, 0.13, 0.11, 1.0);
uniform float width = 0.0035;
// Half size of a box (or cylinder) in its own space. When the camera is inside it, this pass would show
// the inside of the hull as a solid wall of ink, so the outline is dropped (zero = not a box).
instance uniform vec3 half_ext = vec3(0.0);

void vertex() {
	vec3 cl = (inverse(MODEL_MATRIX) * vec4(CAMERA_POSITION_WORLD, 1.0)).xyz;
	if (half_ext.x > 0.0 && all(lessThan(abs(cl), half_ext + vec3(0.3)))) {
		POSITION = vec4(0.0, 0.0, 2.0, 1.0);   // outside the clip volume: nothing drawn
	} else {
		vec3 wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
		vec3 wn = normalize(mat3(MODEL_MATRIX) * NORMAL);
		float d = clamp(length(CAMERA_POSITION_WORLD - wp), 2.0, 45.0);
		wp += wn * width * d;
		POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(wp, 1.0);
	}
}

void fragment() {
	ALBEDO = ink.rgb;
}"""

const WATER_SHADER := """// Cartoon water for see-through blue boxes/cylinders (scripts/build.gd water_mat()).
// Two drifting copies of a soft noise make wobbly light lines; edges get a bit brighter.
shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_toon, specular_toon;

uniform vec4 tint : source_color = vec4(0.3, 0.6, 0.95, 0.7);
uniform sampler2D ripples : hint_default_white, filter_linear_mipmap, repeat_enable;

varying vec3 wpos;

void vertex() {
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 uv = wpos.xz * 0.22;
	float a = texture(ripples, uv + TIME * vec2(0.021, 0.013)).r;
	float b = texture(ripples, uv * 1.31 + vec2(0.37, 0.11) - TIME * vec2(0.015, 0.024)).r;
	float x = a + b - 1.0;
	float lines = (1.0 - smoothstep(0.0, 0.04 + fwidth(x) * 1.5, abs(x))) * clamp(1.0 - fwidth(x) * 6.0, 0.0, 1.0);
	float fres = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	float hi = clamp(lines * 0.55 + fres * 0.35, 0.0, 1.0);
	ALBEDO = mix(tint.rgb, vec3(0.9, 0.97, 1.0), hi);
	ALPHA = mix(tint.a, 0.95, hi);
	ROUGHNESS = 0.35;
	SPECULAR = 0.5;
}"""


## The ink outline (material_overlay; constant-ish pixel width at any model scale).
static func outline_mat() -> ShaderMaterial:
	if _outline == null:
		_outline = ShaderMaterial.new()
		_outline.shader = _shader(OUTLINE_SHADER)
	return _outline


## Puts the outline on a mesh (skipped for huge things like ground slabs, and in other styles).
static func ink(mi: GeometryInstance3D, size := 0.0, half_ext := Vector3.ZERO) -> void:
	_style()
	if outlines and size < 16.0:
		mi.material_overlay = outline_mat()
		if half_ext != Vector3.ZERO:
			mi.set_instance_shader_parameter("half_ext", half_ext)


## Clear water with drifting ripples (for see-through blue boxes/cylinders).
static func water_mat(c: Color) -> Material:
	var k := c.to_html()
	if not _water.has(k):
		var m := ShaderMaterial.new()
		m.shader = _shader(WATER_SHADER)
		var g := grade(c)
		m.set_shader_parameter("tint", Color(g.r, g.g, g.b, clampf(c.a + 0.1, 0.5, 0.9)))
		m.set_shader_parameter("ripples", surface_tex("ripples"))
		_water[k] = m
	return _water[k]


## The see-through blues modes use for pools, ponds and creeks (team pads and blankets stay plain).
const WATERS := [Color(0.35, 0.7, 1.0, 0.55), Color(0.3, 0.55, 0.85, 0.8), Color(0.25, 0.6, 0.95, 0.75),
	Color(0.45, 0.75, 1.0, 0.6), Color(0.35, 0.7, 0.95, 0.85), Color(0.4, 0.7, 1.0, 0.85), Color(0.3, 0.6, 1.0, 0.6)]


static func _is_water(c: Color) -> bool:
	if _style() == "flat" or c.a > 0.95:
		return false
	for w in WATERS:
		if c.is_equal_approx(w):
			return true
	return false


## Material for flat static level geometry (see-through blue gets the water shader).
static func surface_mat(c: Color) -> Material:
	return water_mat(c) if _is_water(c) else mat(c)


## Static box. Returns the StaticBody3D (or a plain Node3D when collide is false).
## A Kenney model as scenery (visual only; nothing on headless servers). See models.gd.
static func model(parent: Node, name: String, pos: Vector3, fit := Vector3.ZERO, yaw_deg := 0.0, stretch := false) -> Node3D:
	if Net.dedicated:
		return null
	return Models.place(parent, name, pos, fit, yaw_deg, stretch)


## An invisible solid box (pairs with model(): the model is the look, this is what you bump into).
static func collider(parent: Node, size: Vector3, pos: Vector3, yaw_deg := 0.0) -> StaticBody3D:
	var sb := StaticBody3D.new()
	var cs := CollisionShape3D.new()
	var sh := BoxShape3D.new()
	sh.size = size
	cs.shape = sh
	sb.add_child(cs)
	sb.position = pos
	sb.rotation_degrees.y = yaw_deg
	parent.add_child(sb)
	return sb


## A run of fence models from a to b (on the ground), each segment `seg` metres long.
static func fence_line(parent: Node, a: Vector3, b: Vector3, kind := "suburban/fence", seg := 1.75, h := 1.0) -> void:
	if Net.dedicated:
		return
	var d := b - a
	var n := maxi(1, int(round(d.length() / seg)))
	var yaw := rad_to_deg(atan2(-d.z, d.x))   # turns the model's +X along a->b
	for i in n:
		var p := a + d * ((i + 0.5) / n)
		model(parent, kind, p, Vector3(d.length() / n, h, 0), yaw, true)


const HOUSES := ["building-type-a", "building-type-b", "building-type-c", "building-type-d", "building-type-e",
	"building-type-f", "building-type-h", "building-type-j", "building-type-k", "building-type-n", "building-type-o",
	"building-type-s", "building-type-t", "building-type-u"]
const TREES := ["nature/tree_oak", "nature/tree_default", "nature/tree_detailed", "nature/tree_fat", "nature/tree_simple", "suburban/tree-large"]
const BUSHES := ["nature/plant_bush", "nature/plant_bushLarge", "nature/plant_bushDetailed", "nature/flower_redA", "nature/flower_yellowA", "nature/flower_purpleA"]


## A suburban neighbourhood around a play area (visual only): houses set back from each edge facing
## in, trees between them, bushes along the edge, and a lawn under it all. sides: which edges get
## houses ("n" = -z, "s" = +z, "w" = -x, "e" = +x).
static func surround(parent: Node, center: Vector3, half: Vector2, seed_n := 1, sides := "nswe", gap := 9.0) -> void:
	if Net.dedicated:
		return
	var rng := RandomNumberGenerator.new()
	rng.seed = seed_n
	Models.no_ink = true   # background scenery: no outlines (cheaper; also reads as further away)
	box(parent, Vector3(half.x * 2 + 90, 0.1, half.y * 2 + 90), center + Vector3(0, -0.12, 0), Color(0.33, 0.58, 0.26), Vector3.ZERO, false)
	var specs := {"n": [Vector3(0, 0, -1), Vector3(1, 0, 0), half.x, half.y, 0.0],
		"s": [Vector3(0, 0, 1), Vector3(1, 0, 0), half.x, half.y, 180.0],
		"w": [Vector3(-1, 0, 0), Vector3(0, 0, 1), half.y, half.x, 90.0],
		"e": [Vector3(1, 0, 0), Vector3(0, 0, 1), half.y, half.x, -90.0]}
	for sd in sides:
		var sp: Array = specs[sd]
		var out: Vector3 = sp[0]
		var along: Vector3 = sp[1]
		var len: float = sp[2] + 8.0
		var depth: float = sp[3]
		var t := -len
		while t <= len:
			var base := center + out * (depth + gap + 6.0) + along * t
			if rng.randf() < 0.85:
				cam_block(model(parent, "suburban/" + HOUSES[rng.randi() % HOUSES.size()], base, Vector3(rng.randf_range(11, 14), 0, 0), sp[4]))
			var tp := center + out * (depth + gap * 0.45) + along * (t + 8.0 + rng.randf_range(-2, 2))
			if absf(t + 8.0) <= len:
				cam_block(model(parent, TREES[rng.randi() % TREES.size()], tp, Vector3(0, rng.randf_range(5.0, 8.0), 0), rng.randf() * 360.0), 0.8)
			for k in 2:
				var bp := center + out * (depth + rng.randf_range(1.2, 3.0)) + along * (t + rng.randf_range(-6, 6))
				model(parent, BUSHES[rng.randi() % BUSHES.size()], bp, Vector3(0, rng.randf_range(0.6, 1.3), 0), rng.randf() * 360.0)
			t += 16.0
	Models.no_ink = false


## Camera-only blockers: scenery with no collider (the houses and trees round a level) that the orbit
## camera must still not end up inside (2026-12-03: a Big Rick burp shoved you back and the camera sat in a
## tree, the whole screen one green leaf). No physics body (a collider on a spare layer would be hit by
## every query that leaves its mask at all layers): camera_rig.gd shortens its arm with cam_clear().
static var cam_boxes: Array = []   # [placed model holder, AABB in its space]


## Register a placed model (Build.model's holder; null is fine) as a camera blocker: its box, shrunk to
## `k` of its width and depth (a tree's canopy is round, its corners are air).
static func cam_block(holder: Node3D, k := 0.9) -> void:
	if holder == null:
		return
	var b := Models.bounds(holder)
	if b.size.length() < 0.5:
		return
	var c := b.get_center()
	var s := Vector3(b.size.x * k, b.size.y, b.size.z * k)
	cam_boxes.append([holder, AABB(Vector3(c.x - s.x * 0.5, b.position.y, c.z - s.z * 0.5), s)])


## How far along `dir` (unit) from `from` the camera can go (at most `length`) before it enters a camera
## blocker, less `margin`. Boxes that contain `from` are skipped (you're the one inside: nothing to do).
static func cam_clear(from: Vector3, dir: Vector3, length: float, margin := 0.4) -> float:
	var best := length
	var i := cam_boxes.size() - 1
	while i >= 0:
		var e: Array = cam_boxes[i]
		if not is_instance_valid(e[0]) or not (e[0] as Node3D).is_inside_tree():
			if not is_instance_valid(e[0]):
				cam_boxes.remove_at(i)
			i -= 1
			continue
		var inv: Transform3D = (e[0] as Node3D).global_transform.affine_inverse()
		var o: Vector3 = inv * from
		var d: Vector3 = inv.basis * dir
		var b: AABB = e[1]
		if not b.has_point(o):
			var t0 := 0.0
			var t1 := best + margin
			var hit := true
			for a in 3:
				if absf(d[a]) < 1e-6:
					if o[a] < b.position[a] or o[a] > b.end[a]:
						hit = false
						break
					continue
				var ta: float = (b.position[a] - o[a]) / d[a]
				var tb: float = (b.end[a] - o[a]) / d[a]
				t0 = maxf(t0, minf(ta, tb))
				t1 = minf(t1, maxf(ta, tb))
				if t0 > t1:
					hit = false
					break
			if hit:
				best = minf(best, maxf(t0 - margin, 0.0))
		i -= 1
	return best


## A wall that looks like a picket fence (collider + fence models), or a plain box without models.
static func fence_wall(parent: Node, size: Vector3, pos: Vector3, color := Color(0.95, 0.95, 0.9)) -> void:
	if Net.dedicated or not Models.exists("suburban/fence"):
		box(parent, size, pos, color)
		return
	collider(parent, size, pos)
	var along_x := size.x >= size.z
	var half := (size.x if along_x else size.z) * 0.5
	var ground := pos.y - size.y * 0.5
	var a := pos + (Vector3(-half, 0, 0) if along_x else Vector3(0, 0, -half))
	var b := pos + (Vector3(half, 0, 0) if along_x else Vector3(0, 0, half))
	a.y = ground
	b.y = ground
	fence_line(parent, a, b, "suburban/fence", 1.75, maxf(size.y, 0.9))


static func box(parent: Node, size: Vector3, pos: Vector3, color: Color, rot_deg := Vector3.ZERO, collide := true) -> Node3D:
	var root: Node3D
	if collide:
		var sb := StaticBody3D.new()
		var cs := CollisionShape3D.new()
		var sh := BoxShape3D.new()
		sh.size = size
		cs.shape = sh
		sb.add_child(cs)
		root = sb
	else:
		root = Node3D.new()
	if not Net.dedicated:
		var mi := MeshInstance3D.new()
		var bm := BoxMesh.new()
		bm.size = size
		mi.mesh = bm
		mi.material_override = surface_mat(color) if size.y < 1.0 else mat(color)
		if color.a > 0.99 and size.y > 0.08:
			ink(mi, maxf(size.x, size.z), size * 0.5)
		root.add_child(mi)
		if color.a > 0.99 and Color(color, 1.0).is_equal_approx(_EXACT[1][0]):
			_road_lines(root, size)
	root.position = pos
	root.rotation_degrees = rot_deg
	parent.add_child(root)
	return root


static func cyl(parent: Node, radius: float, height: float, pos: Vector3, color: Color, rot_deg := Vector3.ZERO, collide := true) -> Node3D:
	var root: Node3D
	if collide:
		var sb := StaticBody3D.new()
		var cs := CollisionShape3D.new()
		var sh := CylinderShape3D.new()
		sh.radius = radius
		sh.height = height
		cs.shape = sh
		sb.add_child(cs)
		root = sb
	else:
		root = Node3D.new()
	if not Net.dedicated:
		var mi := MeshInstance3D.new()
		var cm := CylinderMesh.new()
		cm.top_radius = radius
		cm.bottom_radius = radius
		cm.height = height
		mi.mesh = cm
		mi.material_override = surface_mat(color) if height < 1.0 else mat(color)
		if color.a > 0.99 and height > 0.08:
			ink(mi, radius * 2.0, Vector3(radius, height * 0.5, radius))
		root.add_child(mi)
	root.position = pos
	root.rotation_degrees = rot_deg
	parent.add_child(root)
	return root


## Painted edge lines on a long flat asphalt strip (Mode.ASPHALT roads), visual only.
static func _road_lines(root: Node3D, size: Vector3) -> void:
	if _style() == "flat" or size.y > 0.3:
		return
	var along_x := size.x >= size.z
	var ln := size.x if along_x else size.z
	var w := size.z if along_x else size.x
	if ln < 3.0 * w or w < 4.0:
		return
	for sgn in [-1.0, 1.0]:
		var mi := MeshInstance3D.new()
		var bm := BoxMesh.new()
		bm.size = Vector3(ln - 1.0, 0.01, 0.16) if along_x else Vector3(0.16, 0.01, ln - 1.0)
		mi.mesh = bm
		var off: float = sgn * (w * 0.5 - 0.45)
		mi.position = Vector3(0, size.y * 0.5 + 0.006, off) if along_x else Vector3(off, size.y * 0.5 + 0.006, 0)
		mi.material_override = mat(Color(0.93, 0.92, 0.86))
		mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		root.add_child(mi)


## Axis-aligned wall between two XZ points.
static func wall(parent: Node, x0: float, z0: float, x1: float, z1: float, base_y: float, h: float, color: Color, thick := 0.3) -> Node3D:
	var sx := maxf(absf(x1 - x0), thick)
	var sz := maxf(absf(z1 - z0), thick)
	return box(parent, Vector3(sx, h, sz), Vector3((x0 + x1) * 0.5, base_y + h * 0.5, (z0 + z1) * 0.5), color)


## A slab that rises toward local -Z (rotate with yaw_deg). center is the middle of the slope.
static func ramp(parent: Node, width: float, length: float, rise: float, center: Vector3, yaw_deg: float, color: Color) -> Node3D:
	var slope := sqrt(length * length + rise * rise)
	var ang := rad_to_deg(atan2(rise, length))
	return box(parent, Vector3(width, 0.2, slope), center, color, Vector3(ang, yaw_deg, 0))


static func label(parent: Node, text: String, pos: Vector3, size := 64, color := Color.WHITE, billboard := true) -> Label3D:
	var l := Label3D.new()
	l.text = text
	l.position = pos
	l.font_size = size
	l.pixel_size = 0.01
	l.outline_size = 14
	l.modulate = color
	if billboard:
		l.billboard = BaseMaterial3D.BILLBOARD_ENABLED
	parent.add_child(l)
	return l


# ------------------------------------------------------------------ world text without the clutter
# Floating billboard text everywhere reads as cheap. Pick the least floaty one that still does the job:
#   board()  a real board on posts, text painted on both faces (place names, "DUNK HERE")
#   banner() a team-coloured board on tall poles (team sides, team bases)
#   paint()  text painted flat on the ground (zones, lanes, lines)
#   hint()   small floating help text that only shows when you're close (pads, shop items)

const SIGN_FACE := Color(0.95, 0.91, 0.8)
const SIGN_INK := Color(0.22, 0.15, 0.1)
const SIGN_WOOD := Color(0.45, 0.32, 0.2)
const SIGN_PX := 0.006


## Text size in metres for a sign/paint label of this font size and pixel size.
static func text_size(text: String, size: int, px: float) -> Vector2:
	var f := ThemeDB.fallback_font
	var s := f.get_multiline_string_size(text, HORIZONTAL_ALIGNMENT_CENTER, -1, size)
	return s * px


## The biggest font size (lo..hi, steps of 2) at which `text` fits in `box` metres at `px` metres a pixel.
static func fit_font(text: String, box: Vector2, px: float, lo := 16, hi := 64) -> int:
	var f := hi
	while f > lo:
		var s := text_size(text, f, px)
		if s.x <= box.x and s.y <= box.y:
			return f
		f -= 2
	return lo


## A board on two posts at ground point `pos`, facing +Z turned by `yaw_deg`, text on both faces.
## Visual only (no collider). Returns the sign's root node.
static func board(parent: Node, text: String, pos: Vector3, yaw_deg := 0.0, size := 40, ink := SIGN_INK,
		face := SIGN_FACE, h := 1.2, post := SIGN_WOOD) -> Node3D:
	var root := Node3D.new()
	root.position = pos
	root.rotation_degrees.y = yaw_deg
	parent.add_child(root)
	var ts := text_size(text, size, SIGN_PX)
	var w := ts.x * 1.1 + 0.3
	var th := ts.y + 0.16
	var cy := h + th * 0.5
	box(root, Vector3(w, th, 0.07), Vector3(0, cy, 0), face, Vector3.ZERO, false)
	box(root, Vector3(w + 0.08, 0.06, 0.09), Vector3(0, h + th + 0.03, 0), post, Vector3.ZERO, false)
	for sx in [-1.0, 1.0]:
		box(root, Vector3(0.09, h + th, 0.09), Vector3(sx * (w * 0.5 - 0.12), (h + th) * 0.5, -0.07), post, Vector3.ZERO, false)
	for back in [false, true]:
		var l := label(root, text, Vector3(0, cy, -0.04 if back else 0.04), size, ink, false)
		l.pixel_size = SIGN_PX
		l.outline_size = 0
		l.shaded = true
		l.double_sided = false
		if back:
			l.rotation_degrees.y = 180
	return root


## A team-coloured banner on two tall poles (text in white), for team sides and bases.
static func banner(parent: Node, text: String, pos: Vector3, team_color: Color, yaw_deg := 0.0, size := 72, h := 2.4) -> Node3D:
	return board(parent, text, pos, yaw_deg, size, Color(1, 1, 1), team_color.darkened(0.1), h, Color(0.75, 0.75, 0.78))


## Text painted flat on the ground at `pos` (readable from +Z, turned by `yaw_deg`).
static func paint(parent: Node, text: String, pos: Vector3, size := 96, color := Color.WHITE, yaw_deg := 0.0) -> Label3D:
	var l := label(parent, text, pos + Vector3(0, 0.015, 0), size, Color(color, color.a * 0.85), false)
	l.rotation_degrees = Vector3(-90, yaw_deg, 0)
	l.outline_size = 0
	l.shaded = true
	l.double_sided = false
	return l


## Small floating help text that only shows when the camera is within `near` metres (it fades out).
## The orbit camera sits ~7.5 m behind you, so near = 12 means "you're standing a few steps away".
static func hint(parent: Node, text: String, pos: Vector3, size := 30, color := Color(1, 1, 0.9), near := 12.0) -> Label3D:
	var l := label(parent, text, pos, size, color)
	l.pixel_size = 0.008
	l.outline_size = 10
	fade_near(l, near)
	return l


## Make any geometry (a Label3D, a marker) show only when the camera is within `near` metres.
static func fade_near(g: GeometryInstance3D, near: float) -> void:
	g.visibility_range_end = near
	g.visibility_range_end_margin = 2.5
	g.visibility_range_fade_mode = GeometryInstance3D.VISIBILITY_RANGE_FADE_SELF


## Adds collision shapes + meshes to a physics body from a list of part dictionaries:
## {"shape": "box"|"cyl"|"sphere", "size"|"radius"+"height", "offset", "rot", "color", "nocol"}
static func add_parts(body: Node3D, parts: Array, visual := true) -> Array:
	var meshes: Array = []
	for p in parts:
		var kind: String = p.get("shape", "box")
		var off: Vector3 = p.get("offset", Vector3.ZERO)
		var rot: Vector3 = p.get("rot", Vector3.ZERO)
		var mesh: Mesh
		var shape: Shape3D
		match kind:
			"cyl":
				var cm := CylinderMesh.new()
				cm.top_radius = p["radius"]
				cm.bottom_radius = p["radius"]
				cm.height = p["height"]
				mesh = cm
				var cs := CylinderShape3D.new()
				cs.radius = p["radius"]
				cs.height = p["height"]
				shape = cs
			"sphere":
				var sm := SphereMesh.new()
				sm.radius = p["radius"]
				sm.height = p["radius"] * 2.0
				mesh = sm
				var ss := SphereShape3D.new()
				ss.radius = p["radius"]
				shape = ss
			_:
				var bm := BoxMesh.new()
				bm.size = p["size"]
				mesh = bm
				var bs := BoxShape3D.new()
				bs.size = p["size"]
				shape = bs
		if not p.get("nocol", false):
			var col := CollisionShape3D.new()
			col.shape = shape
			col.position = off
			col.rotation_degrees = rot
			body.add_child(col)
		if visual:
			var mi := MeshInstance3D.new()
			mi.mesh = mesh
			mi.position = off
			mi.rotation_degrees = rot
			var pc: Color = p.get("color", Color.WHITE)
			mi.material_override = mat(pc)
			if pc.a > 0.99:
				ink(mi)
			body.add_child(mi)
			meshes.append(mi)
	return meshes


## Rough bounding radius of a part list (for tape/grab range).
static func parts_radius(parts: Array) -> float:
	var r := 0.2
	for p in parts:
		var off: Vector3 = p.get("offset", Vector3.ZERO)
		var ext := 0.0
		match p.get("shape", "box"):
			"cyl":
				ext = maxf(float(p["radius"]), float(p["height"]) * 0.5)
			"sphere":
				ext = float(p["radius"])
			_:
				ext = (p["size"] as Vector3).length() * 0.5
		r = maxf(r, off.length() + ext)
	return r


## Invisible wall that only blocks players (layer 2), so thrown stuff passes through.
static func barrier(parent: Node, size: Vector3, pos: Vector3) -> StaticBody3D:
	var sb := StaticBody3D.new()
	sb.collision_layer = 2
	sb.collision_mask = 0
	var cs := CollisionShape3D.new()
	var sh := BoxShape3D.new()
	sh.size = size
	cs.shape = sh
	sb.add_child(cs)
	sb.position = pos
	parent.add_child(sb)
	return sb
