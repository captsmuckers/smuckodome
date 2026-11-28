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
