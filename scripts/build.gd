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
