extends RefCounted
const Models = preload("res://scripts/models.gd")
## Geometry helpers. Levels are built from code so every file stays plain text.

static var _mats := {}


static func mat(c: Color) -> StandardMaterial3D:
	var k := c.to_html()
	if not _mats.has(k):
		var m := StandardMaterial3D.new()
		m.albedo_color = c
		m.roughness = 0.85
		if c.a < 0.99:
			m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		_mats[k] = m
	return _mats[k]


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
				model(parent, "suburban/" + HOUSES[rng.randi() % HOUSES.size()], base, Vector3(rng.randf_range(11, 14), 0, 0), sp[4])
			var tp := center + out * (depth + gap * 0.45) + along * (t + 8.0 + rng.randf_range(-2, 2))
			if absf(t + 8.0) <= len:
				model(parent, TREES[rng.randi() % TREES.size()], tp, Vector3(0, rng.randf_range(5.0, 8.0), 0), rng.randf() * 360.0)
			for k in 2:
				var bp := center + out * (depth + rng.randf_range(1.2, 3.0)) + along * (t + rng.randf_range(-6, 6))
				model(parent, BUSHES[rng.randi() % BUSHES.size()], bp, Vector3(0, rng.randf_range(0.6, 1.3), 0), rng.randf() * 360.0)
			t += 16.0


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
		mi.material_override = mat(color)
		root.add_child(mi)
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
		mi.material_override = mat(color)
		root.add_child(mi)
	root.position = pos
	root.rotation_degrees = rot_deg
	parent.add_child(root)
	return root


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
			mi.material_override = mat(p.get("color", Color.WHITE))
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
