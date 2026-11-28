extends RefCounted
## Kenney models by name: Models.spawn("suburban/building-type-a") -> Node3D (or null).
## Files live in res://models/<kit>/<name>.glb (+ <kit>/Textures/colormap.png).
## Built-in models load from Godot's import; models that arrive later in a content update
## load from the raw .glb at runtime, so new art ships without a new .exe.
## Models are visual only: collisions stay the simple shapes each object already has.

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
	return n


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
	var holder := Node3D.new()
	holder.name = name.get_file()
	parent.add_child(holder)
	holder.position = pos
	holder.rotation_degrees.y = yaw_deg
	holder.add_child(n)
	n.scale = s
	# bottom-centre of the model on the holder's origin
	n.position = -Vector3((b.position.x + b.size.x * 0.5) * s.x, b.position.y * s.y, (b.position.z + b.size.z * 0.5) * s.z)
	return holder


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
