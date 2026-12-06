extends RefCounted
## Kenney models by name: Models.spawn("suburban/building-type-a") -> Node3D (or null).
## Files live in res://models/<kit>/<name>.glb (+ <kit>/Textures/colormap.png).
## Built-in models load from Godot's import; models that arrive later in a content update
## load from the raw .glb at runtime, so new art ships without a new .exe.
## Models are visual only; scripts/model_hull.gd builds colliders that follow a model's mesh (faces()).

const ROOT := "res://models"

static var _cache := {}    # name -> PackedScene (or null if missing)
static var _aabbs := {}    # name -> AABB of the unscaled model


static func path_of(name: String) -> String:
	return ROOT.path_join(name + ".glb")


static func exists(name: String) -> bool:
	return _scene(name) != null


static func _scene(name: String) -> PackedScene:
	if _cache.has(name):
		return _cache[name]
	var path := path_of(name)
	var ps: PackedScene = null
	if ResourceLoader.exists(path):
		ps = load(path) as PackedScene
	if ps == null and FileAccess.file_exists(path):
		var doc := GLTFDocument.new()
		var st := GLTFState.new()
		if doc.append_from_file(path, st) == OK:
			var root := doc.generate_scene(st)
			if root != null:
				for c in root.find_children("*", "", true, false):
					c.owner = root
				ps = PackedScene.new()
				ps.pack(root)
				root.free()
	_cache[name] = ps
	return ps


## A fresh copy of the model, or null if it isn't there.
static func spawn(name: String) -> Node3D:
	var ps := _scene(name)
	if ps == null:
		return null
	var n := ps.instantiate() as Node3D
	if n != null and not _aabbs.has(name):
		_aabbs[name] = bounds(n)
	if n != null:
		stylise(n)
	return n


static var _styled := {}   # Kenney material -> its house-style copy
static var _build: GDScript = null


## The house look on a model: the same soft toon light, warm grade and ink outline as code-built boxes
## (scripts/build.gd). Materials are shared, so each Kenney material is converted once.
static func stylise(root: Node) -> void:
	if _build == null:
		_build = load("res://scripts/build.gd")
	if _build.call("_style") == "flat":
		return
	for node in root.find_children("*", "MeshInstance3D", true, false):
		var mi := node as MeshInstance3D
		if mi.mesh == null:
			continue
		for i in mi.mesh.get_surface_count():
			var src := mi.get_surface_override_material(i)
			if src == null:
				src = mi.mesh.surface_get_material(i)
			if src is BaseMaterial3D:
				mi.set_surface_override_material(i, _styled_copy(src))


static func _styled_copy(src: BaseMaterial3D) -> BaseMaterial3D:
	if _styled.has(src):
		return _styled[src]
	if _styled.values().has(src):
		return src
	var m: BaseMaterial3D = src.duplicate()
	if m.albedo_texture == null:   # colormaps are graded on disk (tools/grade_colormaps.py)
		m.albedo_color = _build.call("grade", m.albedo_color)
	m.metallic = 0.0
	_build.call("toon", m)
	_styled[src] = m
	return m


## Combined mesh bounds in the node's own space.
static func bounds(root: Node3D) -> AABB:
	var out := AABB()
	var first := true
	for mi in root.find_children("*", "MeshInstance3D", true, false):
		var m := mi as MeshInstance3D
		var xf := _rel_xf(root, m)
		var b := xf * m.get_aabb()
		out = b if first else out.merge(b)
		first = false
	return out


static func _rel_xf(root: Node3D, n: Node3D) -> Transform3D:
	var xf := Transform3D()
	var cur: Node = n
	while cur != null and cur != root:
		if cur is Node3D:
			xf = (cur as Node3D).transform * xf
		cur = cur.get_parent()
	return xf


static func size_of(name: String) -> Vector3:
	if not _aabbs.has(name):
		var n := spawn(name)
		if n != null:
			n.free()
	return (_aabbs.get(name, AABB()) as AABB).size


## Add a model under parent, scaled so its bounding box fits `fit` (uniformly unless stretch),
## sitting on `pos` (bottom-centre), turned by yaw_deg. Returns the model node (or null).
static func place(parent: Node, name: String, pos: Vector3, fit := Vector3.ZERO, yaw_deg := 0.0, stretch := false) -> Node3D:
	var n := spawn(name)
	if n == null:
		return null
	var b: AABB = _aabbs.get(name, bounds(n))
	var s := fit_scale(b, fit, stretch)
	var holder := Node3D.new()
	holder.name = name.get_file()
	parent.add_child(holder)
	holder.position = pos
	holder.rotation_degrees.y = yaw_deg
	holder.add_child(n)
	n.scale = s
	# bottom-centre of the model on the holder's origin
	n.position = -Vector3((b.position.x + b.size.x * 0.5) * s.x, b.position.y * s.y, (b.position.z + b.size.z * 0.5) * s.z)
	# Ink outline on things big enough to read (flowers and tiny bits skip it: it's an extra draw each).
	if not no_ink and maxf(b.size.x * s.x, maxf(b.size.y * s.y, b.size.z * s.z)) >= 0.6:
		for mi in n.find_children("*", "MeshInstance3D", true, false):
			_build.call("ink", mi, 0.0)
	return holder


## Recolour the surfaces of a placed model whose material is named in `names` (a per-player body colour).
static func tint(holder: Node, names: Array, c: Color) -> void:
	if DisplayServer.get_name() == "headless":
		return   # (nothing draws; the dummy renderer also errors on freeing the copies)
	for mi in holder.find_children("*", "MeshInstance3D", true, false):
		var mesh: Mesh = (mi as MeshInstance3D).mesh
		if mesh == null:
			continue
		for k in mesh.get_surface_count():
			var mat := mesh.surface_get_material(k)
			if mat == null or not names.has(mat.resource_name):
				continue
			var cur: Material = (mi as MeshInstance3D).get_surface_override_material(k)   # (the house-style copy)
			var src: Material = cur if cur != null else mat
			var nm := (src as BaseMaterial3D).duplicate() if src is BaseMaterial3D else null
			if nm == null:
				continue
			nm.albedo_color = c
			(mi as MeshInstance3D).set_surface_override_material(k, nm)


## The scale place() gives a model with bounds b for `fit` (uniform unless stretch).
static func fit_scale(b: AABB, fit: Vector3, stretch: bool) -> Vector3:
	var s := Vector3.ONE
	if fit != Vector3.ZERO and b.size.x > 0.0001:
		var r := Vector3(
			fit.x / b.size.x if fit.x > 0 else INF,
			fit.y / b.size.y if fit.y > 0 else INF,
			fit.z / b.size.z if fit.z > 0 else INF)
		if stretch:
			# Axes without a target follow the smallest given scale (keeps thin things in proportion).
			var m := minf(r.x, minf(r.y, r.z))
			s = Vector3(r.x if r.x != INF else m, r.y if r.y != INF else m, r.z if r.z != INF else m)
		else:
			var u := minf(r.x, minf(r.y, r.z))
			s = Vector3.ONE * (u if u != INF else 1.0)
	return s


## The model's mesh triangles (PackedVector3Array, 3 per triangle) in the space of the holder place() makes
## (bottom-centre on the origin, scaled for `fit`, before the yaw), one entry per mesh part: [[part name, faces]].
## Works without a renderer (dedicated server) as long as the .glb is there; [] if it isn't.
static func faces(name: String, fit := Vector3.ZERO, stretch := false) -> Array:
	var n := spawn(name)
	if n == null:
		return []
	var b: AABB = _aabbs.get(name, bounds(n))
	var s := fit_scale(b, fit, stretch)
	var root := Transform3D(Basis.from_scale(s), -Vector3((b.position.x + b.size.x * 0.5) * s.x, b.position.y * s.y, (b.position.z + b.size.z * 0.5) * s.z))
	var out: Array = []
	for mi in n.find_children("*", "MeshInstance3D", true, false):
		var m := mi as MeshInstance3D
		if m.mesh == null:
			continue
		var xf := root * _rel_xf(n, m)
		var f := m.mesh.get_faces()
		for i in f.size():
			f[i] = xf * f[i]
		out.append([str(m.name), f])
	n.free()
	return out


## Set while placing background scenery (Build.surround) so it skips outlines.
static var no_ink := false


## Play an animation on a placed model (characters); returns its AnimationPlayer or null.
static func play(node: Node, anim: String, loop := true, blend := 0.2) -> AnimationPlayer:
	if node == null:
		return null
	var aps := node.find_children("*", "AnimationPlayer", true, false)
	if aps.is_empty():
		return null
	var ap: AnimationPlayer = aps[0]
	if ap.has_animation(anim):
		if loop:
			ap.get_animation(anim).loop_mode = Animation.LOOP_LINEAR
		if ap.current_animation != anim:
			ap.play(anim, blend)
	return ap
