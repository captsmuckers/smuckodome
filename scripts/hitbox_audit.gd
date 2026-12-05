extends Node
## --lab=hitbox_<mode> / hitbox_paintball_<map>: do the colliders match what you see? Works in every mode.
## Every visible mesh of the level (MeshInstance3D and each MultiMesh instance) is copied into a trimesh
## body on an audit-only layer. Then a grid of rays is fired at every collider and every mesh, from 4 sides
## and from above, starting a little outside its box, once against the real colliders (layer 1, players
## left out: what paint, balls and bots' sight lines hit) and once against the copy. Per ray:
##   phantom  the collider is hit more than TOL before anything visible: an invisible blocker, or a box
##            bigger than its model (the CUL-DE-SAC van, 2026-12-04). Charged to the collider hit.
##   thru     the mesh is hit more than TOL before any collider: shots pass through solid-looking stuff.
##            Charged to the mesh hit.
## An object is listed when its bad rays cover >= AREA m2 and stick out > TOL. Meshes that are see-through
## (water, glass), off (hidden) or outside the play area are skipped; so are thin things (< THIN thick).
## Prints LAB hitbox_... {"mode", "colliders", "meshes", "rays", "phantom": [...], "thru": [...]} and FAIL
## when anything is listed, unless the lab name is in REPORT_ONLY (the other modes' audit: listed, not failed).
## HITBOX_ALL=1 prints every object with any bad ray (for tuning).

const VIS_LAYER := 1 << 30
const TOL := 0.10
const AREA := 0.04
const STEP := 0.12
const MAXN := 16
const OUT := 0.6
const THIN := 0.12
const SETTLE_T := 4.0
const LOW := 0.2          # visible things lower than this (kerbs, lids, decals) may let paint over them
## Model names drawn as foliage (paint may pass through; colliders still may not stick out of them).
const FOLIAGE := ["tree_", "tree-", "plant_", "flower_", "grass", "lily", "bush", "hedge_"]

## --lab=hitbox_fit_<mode>[_<track>]: at most this many m2 of collider standing [> 0.25 m, > 0.5 m, > 1 m]
## clear of anything visible (the probe's gap steps), keyed by the lab name after hitbox_fit_. Set from the
## fitted levels + slack (2026-12-05 pass; what's left is mostly karts' own floating boxes, window bays,
## props). Before the pass: kart_court 10186 / 9993 / 9887, kart_alley 8675 / 8524 / 8467 (houses in
## 8.5 x 6 x 8.5 boxes), kart_park 720 / 67 / 0 (tree trunks), hottub_hill 2205 / 2036 / 1948, _creek
## 1422 / 1421 / 1391, _golf 1258 / 1258 / 1258 (houses in 5 x 4 x 6 boxes, the cars), ltw 438 / 0 / 0 (a 4 m
## box round a 3.5 m house), derby 170 / 166 / 0 (parked cars, the cop), driveway_avalanche 2994 / 2994 /
## 2821 (the car, bushes; its side walls and far curb are boundaries: now hitbox_skip), prop_hunt 93 / 35 / 0
## (sofa, tub, car, bushes), fire 21 / 0 / 0 (the truck), moving 40 / 18 / 0 (parked cars).
const FIT_BUDGET := {
	"kart_court": [110.0, 110.0, 10.0], "kart_park": [110.0, 110.0, 10.0], "kart_alley": [150.0, 80.0, 10.0],
	"hottub_hill": [60.0, 20.0, 5.0], "hottub_creek": [30.0, 10.0, 5.0], "hottub_golf": [30.0, 10.0, 5.0],
	"ltw": [340.0, 10.0, 0.0], "derby": [30.0, 10.0, 5.0], "driveway_avalanche": [100.0, 90.0, 10.0],
	"prop_hunt": [80.0, 15.0, 5.0], "fire": [15.0, 5.0, 0.0], "moving": [35.0, 8.0, 0.0],
}

var game
var report_only := false   # list, don't FAIL (tools/hitbox_audit.sh for the other modes)
var show := false          # --show-hitboxes (screenshots): draw what paint hits (layer 1) in magenta, no audit
var _t := 0.0
var _phase := 0
var _vis_body: StaticBody3D
var _vis: Array = []        # shape idx -> {name, aabb}
var _cols := {}             # CollisionShape3D -> {name, aabb}
var _bad_c := {}            # CollisionShape3D -> {n, area, max}
var _bad_v := {}            # vis idx -> {n, area, max}
var _rays := 0
var _excl: Array = []
var _play := AABB()
var _mode_id := ""
var _sphere := SphereShape3D.new()
var _mm_unknown := 0
var _sq := PhysicsShapeQueryParameters3D.new()
var _pq := PhysicsPointQueryParameters3D.new()


func _physics_process(dt: float) -> void:
	if game == null or game.mode == null:
		return
	_t += dt
	if _t < SETTLE_T:
		_mode_id = game.mode_id
		return
	if show:
		if _phase == 0:
			_draw_shapes()
			_phase = 1
		return
	if Net.lab == "hitbox_trees_lobby":
		if _phase == 0:
			_trees()
			_phase = 1
		return
	game._state = "intro"   # hold the mode (like the wall audit): we test the level, not the rules
	game._intro_t = 1e9
	if _phase == 0:
		if game.mode.has_method("hitbox_setup"):
			game.mode.hitbox_setup()   # (paintball: spawn the props / hedges a match would have)
		_phase = 1
		return
	if _phase == 1:
		_freeze_props()
		_collect()
		_phase = 2
		return
	if _phase < 4:   # let the copy reach the broadphase
		_phase += 1
		return
	_audit()
	_finish()


## --lab=hitbox_trees_lobby: the yard's 5 trees are solid (2026-12-05: their 0.7 m box was only made where the
## model was drawn, so the dedicated server had none) and as thick as the drawn trunk. Rays from 8 sides at
## knee and chest height must hit the tree's own body (layer 1: players, props, balls) no further out than
## the mesh's widest reach at that height (+5 cm), and not in its axis.
## Also passes as a real dedicated server: godot --headless -- --server --port=P --mode=lobby --lab=hitbox_trees_lobby
func _trees() -> void:
	const MH = preload("res://scripts/model_hull.gd")
	var space: PhysicsDirectSpaceState3D = (game.mode as Node3D).get_world_3d().direct_space_state
	var prof := MH.radius_profile("suburban/tree-large", Vector3(0, 7.5, 0), false, 0.1)
	var trees: Array = _all(game).filter(func(n): return n is StaticBody3D and n.has_meta("tree"))
	var bad: Array = []
	var radii: Array = []
	for b in trees:
		var c: Vector3 = (b as Node3D).global_position
		for y in [0.8, 1.5]:
			var mesh_r: float = prof[int(y / 0.1)] if int(y / 0.1) < prof.size() else 0.0
			for k in 8:
				var d := Vector3(cos(TAU * k / 8.0), 0, sin(TAU * k / 8.0))
				var q := PhysicsRayQueryParameters3D.create(c + Vector3(0, y, 0) + d * 3.0, c + Vector3(0, y, 0), 1)
				q.exclude = game.players_by_peer.values().filter(func(p): return is_instance_valid(p)).map(func(p): return p.get_rid())
				var h := space.intersect_ray(q)
				for _i in 6:   # (a planter or the fence in the way: look past it, we want the tree)
					if h.is_empty() or h.collider == b:
						break
					q.exclude = q.exclude + [h.rid]
					h = space.intersect_ray(q)
				var r := Vector2(h.position.x - c.x, h.position.z - c.z).length() if not h.is_empty() else -1.0
				radii.append(snappedf(r, 0.01))
				if h.is_empty() or h.collider != b or r > mesh_r + 0.05 or r < 0.02:
					bad.append("%s y%.1f dir%d r=%.2f mesh=%.2f" % [c, y, k, r, mesh_r])
	var ok := trees.size() == 5 and bad.is_empty() and not prof.is_empty()
	print("LAB hitbox_trees_lobby %s%s" % ["" if ok else "FAIL ", JSON.stringify({"trees": trees.size(),
		"trunk_r": [radii.min() if not radii.is_empty() else 0, radii.max() if not radii.is_empty() else 0],
		"mesh_r": [snappedf(prof[8], 0.01) if prof.size() > 15 else 0, snappedf(prof[15], 0.01) if prof.size() > 15 else 0],
		"dedicated": Net.dedicated, "bad": bad.slice(0, 6)})])
	game.get_tree().quit()


## --show-hitboxes: every layer-1 shape (what paint, balls and props hit; players excluded) drawn see-through
## magenta on top of the level, and the players-only shapes (layer 2 only) faint cyan.
func _draw_shapes() -> void:
	var m1 := StandardMaterial3D.new()
	m1.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m1.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m1.albedo_color = Color(1.0, 0.1, 0.8, 0.38)
	m1.cull_mode = BaseMaterial3D.CULL_DISABLED
	m1.grow = true   # (a hair outside the surface: an exact collider shows as a skin, a fat one as a box round it)
	m1.grow_amount = 0.025
	var m2 := m1.duplicate() as StandardMaterial3D
	m2.albedo_color = Color(0.2, 0.9, 1.0, 0.10)
	for n in _all(game):
		if not (n is CollisionShape3D):
			continue
		var cs := n as CollisionShape3D
		var body := cs.get_parent()
		if cs.disabled or cs.shape == null or not (body is CollisionObject3D) or body is Area3D or _under_player(cs):
			continue
		var layer: int = (body as CollisionObject3D).collision_layer
		if not (layer & 3) or cs.shape is WorldBoundaryShape3D:
			continue
		var ab: AABB = cs.global_transform * cs.shape.get_debug_mesh().get_aabb()
		if ab.size.x > 60.0 or ab.size.z > 60.0 or ab.size.y > 30.0 or ab.end.y < 0.1:
			continue   # (the ground, the cage)
		var mi := MeshInstance3D.new()
		mi.mesh = _solid_mesh(cs.shape)
		mi.material_override = m1 if layer & 1 else m2
		mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		cs.add_child(mi)


func _solid_mesh(sh: Shape3D) -> Mesh:
	if sh is BoxShape3D:
		var bm := BoxMesh.new()
		bm.size = (sh as BoxShape3D).size
		return bm
	if sh is CylinderShape3D:
		var cm := CylinderMesh.new()
		cm.top_radius = (sh as CylinderShape3D).radius
		cm.bottom_radius = (sh as CylinderShape3D).radius
		cm.height = (sh as CylinderShape3D).height
		return cm
	if sh is ConcavePolygonShape3D:
		var am := ArrayMesh.new()
		var arr := []
		arr.resize(Mesh.ARRAY_MAX)
		arr[Mesh.ARRAY_VERTEX] = (sh as ConcavePolygonShape3D).get_faces()
		am.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arr)
		return am
	return sh.get_debug_mesh()   # (convex pieces: their outline)


func _freeze_props() -> void:
	for n in _all(game):
		if n is RigidBody3D and not _is_player(n):
			(n as RigidBody3D).freeze = true


func _is_player(n: Node) -> bool:
	var s = n.get_script()
	return s != null and str(s.resource_path).ends_with("entities/player.gd")


func _all(root: Node) -> Array:
	var out: Array = []
	var stack: Array = [root]
	while not stack.is_empty():
		var n: Node = stack.pop_back()
		if n is CanvasLayer or n is Control:
			continue
		out.append(n)
		for c in n.get_children():
			stack.append(c)
	return out


func _under_player(n: Node) -> bool:
	var c := n
	while c != null:
		if _is_player(c):
			return true
		c = c.get_parent()
	return false


## Not meant to stop anything: inside a body with no solid shape on layer 1 (pickups: walk-over items), or
## marked with meta "hitbox_skip" on it or a parent, or a world button / LED. Meta "hitbox_skip" = "foliage"
## (tree canopies, bushes) is kept: colliders may not stick out of it, but paint may pass through it.
func _skip(n: Node) -> bool:
	var c := n
	while c != null and c != game:
		if c.has_meta("hitbox_skip") and str(c.get_meta("hitbox_skip")) != "foliage":
			return true
		if str(c.name).begins_with("WBtn_") or str(c.name).begins_with("WLed_"):
			return true   # world buttons / LEDs: pick-only by design (scripts/world_buttons.gd)
		if c is CollisionObject3D and not (n is CollisionShape3D):
			var co := c as CollisionObject3D
			if not (co.collision_layer & 1) or co.get_shape_owners().is_empty():
				return true
			var any := false
			for o in co.get_shape_owners():
				if not co.is_shape_owner_disabled(o):
					any = true
			return not any
		c = c.get_parent()
	return false


## A body drawn see-through (glass, chain link, water): solid on purpose, nothing visible to compare.
func _glass(body: Node) -> bool:
	for c in body.get_children():
		if c is MeshInstance3D:
			var mi := c as MeshInstance3D
			if _see_through(mi, mi.material_override):
				return true
	return false


func _see_through(g: GeometryInstance3D, mat: Material) -> bool:
	if g.transparency > 0.01:
		return true
	if mat is BaseMaterial3D:
		var bm := mat as BaseMaterial3D
		return bm.transparency != BaseMaterial3D.TRANSPARENCY_DISABLED and bm.albedo_color.a < 0.95
	if mat is ShaderMaterial:
		var code: String = (mat as ShaderMaterial).shader.code if (mat as ShaderMaterial).shader else ""
		return code.contains("ALPHA") and not code.contains("ALPHA_SCISSOR")
	return false


## Where the shooting happens: the mode's hard walls, else the box round its colliders.
func _play_area() -> AABB:
	var pa: Array = game.mode.get("play_areas") if game.mode.get("play_areas") != null else []
	if not pa.is_empty():
		var b: AABB = pa[0]
		for a in pa:
			b = b.merge(a)
		return b
	return game.mode.level_box() if game.mode.has_method("level_box") else AABB(Vector3(-100, -20, -100), Vector3(200, 80, 200))


func _name_of(n: Node) -> String:
	var c := n
	while c != null and c != game.mode and c != game:
		var nm := str(c.name)
		if not nm.begins_with("@") and not nm in ["MeshInstance3D", "CollisionShape3D", "StaticBody3D", "Node3D", "RootNode"] and not nm.contains("Mesh"):
			return nm
		c = c.get_parent()
	return n.get_class()


func _collect() -> void:
	_play = _play_area()
	for p in game.players_by_peer.values():
		if is_instance_valid(p):
			_excl.append(p.get_rid())
	_vis_body = StaticBody3D.new()
	_vis_body.name = "HitboxAuditCopy"
	_vis_body.collision_layer = VIS_LAYER
	_vis_body.collision_mask = 0
	game.add_child(_vis_body)
	for n in _all(game):
		if n == _vis_body:
			continue
		if n is CollisionShape3D:
			var cs := n as CollisionShape3D
			var body := cs.get_parent()
			if cs.disabled or cs.shape == null or not (body is CollisionObject3D) or not ((body as CollisionObject3D).collision_layer & 1):
				continue
			if body is Area3D or _under_player(cs) or cs.shape is WorldBoundaryShape3D or _skip(cs) or _glass(body):
				continue
			var ab: AABB = cs.global_transform * cs.shape.get_debug_mesh().get_aabb()
			if not ab.intersects(_play) or ab.size.x > 60.0 or ab.size.z > 60.0:
				continue
			_cols[cs] = {"name": _name_of(body), "aabb": ab}
		elif n is MeshInstance3D:
			var mi := n as MeshInstance3D
			if mi.mesh == null or not mi.is_visible_in_tree() or _under_player(mi) or _skip(mi):
				continue
			var mat: Material = mi.material_override if mi.material_override else (mi.get_surface_override_material(0) if mi.get_surface_override_material_count() > 0 else null)
			if mat == null and mi.mesh.get_surface_count() > 0:
				mat = mi.mesh.surface_get_material(0)
			if _see_through(mi, mat):
				continue
			_add_vis(mi.mesh, mi.global_transform, _name_of(mi), _foliage(mi))
		elif n is MultiMeshInstance3D:
			var mmi := n as MultiMeshInstance3D
			if mmi.multimesh == null or mmi.multimesh.mesh == null or not mmi.is_visible_in_tree() or _skip(mmi):
				continue
			var mm := mmi.multimesh
			var nm := str(mm.mesh.resource_name) if mm.mesh.resource_name != "" else "multimesh"
			# (headless keeps no MultiMesh data: pb_kit.gd Batch leaves its transforms in meta "xfs")
			var xfs: Array = mmi.get_meta("xfs", [])
			if xfs.is_empty():
				for i in mm.instance_count:
					xfs.append(mm.get_instance_transform(i))
				if mm.instance_count > 1 and xfs.all(func(x): return x == Transform3D()):
					_mm_unknown += 1
					continue
			for xf in xfs:
				_add_vis(mm.mesh, mmi.global_transform * xf, "mm:" + nm, _foliage(mmi))


func _foliage(n: Node) -> bool:
	var c := n
	while c != null and c != game:
		if str(c.get_meta("hitbox_skip", "")) == "foliage":
			return true
		var nm := str(c.name).to_lower()
		for k in FOLIAGE:
			if nm.begins_with(k):
				return true
		c = c.get_parent()
	if n is MultiMeshInstance3D and (n as MultiMeshInstance3D).multimesh.mesh != null:
		var rn := str((n as MultiMeshInstance3D).multimesh.mesh.resource_name).to_lower()
		for k in FOLIAGE:
			if rn.begins_with(k):
				return true
	return false


func _add_vis(mesh: Mesh, xf: Transform3D, nm: String, foliage := false) -> void:
	var ab: AABB = xf * mesh.get_aabb()
	if not ab.intersects(_play) or ab.size.x > 60.0 or ab.size.z > 60.0:
		return
	if minf(ab.size.x, minf(ab.size.y, ab.size.z)) < 0.002:
		return   # flat decals (road lines, painted words)
	var faces := mesh.get_faces()
	if faces.is_empty():
		return
	for i in faces.size():
		faces[i] = xf * faces[i]
	var sh := ConcavePolygonShape3D.new()
	sh.set_faces(faces)
	sh.backface_collision = true   # (back faces only for the inside test: _inside())
	var cs := CollisionShape3D.new()
	cs.shape = sh
	_vis_body.add_child(cs)
	_vis.append({"name": nm, "aabb": ab, "foliage": foliage})


func _cast(space: PhysicsDirectSpaceState3D, a: Vector3, b: Vector3, mask: int) -> Dictionary:
	var q := PhysicsRayQueryParameters3D.create(a, b, mask)
	q.exclude = _excl
	q.hit_back_faces = false
	return space.intersect_ray(q)


func _audit() -> void:
	var space := _vis_body.get_world_3d().direct_space_state
	_sq.shape = _sphere
	_sq.exclude = _excl
	_pq.collision_mask = 1
	_pq.exclude = _excl
	# one probe box per body (a car's hull pieces are probed from outside the car, not from inside it)
	var per_body := {}
	for cs in _cols:
		var body: Node = (cs as Node).get_parent()
		per_body[body] = (per_body[body] as AABB).merge(_cols[cs].aabb) if per_body.has(body) else _cols[cs].aabb
	var boxes: Array = per_body.values()
	for v in _vis:
		boxes.append(v.aabb)
	for ab in boxes:
		_probe_box(space, ab)


## Rays at a box from +-x, +-z and above, on a grid over each face (cell <= STEP, at most MAXN a side).
func _probe_box(space: PhysicsDirectSpaceState3D, ab: AABB) -> void:
	var c := ab.get_center()
	var e := ab.size * 0.5
	for f in 5:
		var n: Vector3 = [Vector3.RIGHT, Vector3.LEFT, Vector3.BACK, Vector3.FORWARD, Vector3.UP][f]
		var u: Vector3 = Vector3.UP if f < 4 else Vector3.RIGHT
		var w: Vector3 = (Vector3.BACK if f < 2 else (Vector3.RIGHT if f < 4 else Vector3.BACK))
		var eu: float = absf(e.dot(u))
		var ew: float = absf(e.dot(w))
		var depth: float = absf(e.dot(n)) * 2.0
		var nu := clampi(int(ceil(eu * 2.0 / STEP)), 1, MAXN)
		var nw := clampi(int(ceil(ew * 2.0 / STEP)), 1, MAXN)
		var cell := (eu * 2.0 / nu) * (ew * 2.0 / nw)
		for i in nu:
			for j in nw:
				var p: Vector3 = c + n * absf(e.dot(n)) + u * (-eu + (i + 0.5) * eu * 2.0 / nu) + w * (-ew + (j + 0.5) * ew * 2.0 / nw)
				if p.y < 0.02:
					continue
				var a := p + n * OUT
				var b := p - n * (depth + 0.05)
				_pq.position = a
				if not space.intersect_point(_pq, 1).is_empty():
					continue   # starts inside something solid: nothing to compare
				_rays += 1
				var hc := _cast(space, a, b, 1)
				var hv := _cast(space, a, b, VIS_LAYER)
				var dc := a.distance_to(hc.position) if not hc.is_empty() else INF
				var dv := a.distance_to(hv.position) if not hv.is_empty() else INF
				if dc + TOL < dv:
					# the collider first: is anything visible within TOL of that point?
					var key = _col_key(hc)
					if key != null:
						var ex := _gap(space, hc.position, VIS_LAYER)
						if ex > TOL and not _inside(space, a, b):   # (started inside a closed mesh: can't tell)
							_charge(_bad_c, key, ex, cell, hc.position, -n)
				elif dv + TOL < dc and not _vis[int(hv.shape)].foliage:
					var ex := _gap(space, hv.position, 1)
					if ex > TOL and not _inside(space, a, b):
						_charge(_bad_v, int(hv.shape), ex, cell, hv.position, -n)


## How far the nearest thing on `mask` is from `p`: TOL (close enough), else 0.13 / 0.17 / 0.25 / 0.5 / 1 / 2.
func _gap(space: PhysicsDirectSpaceState3D, p: Vector3, mask: int) -> float:
	for r in [TOL, 0.13, 0.17, 0.25, 0.5, 1.0]:
		_sphere.radius = r
		_sq.transform = Transform3D(Basis(), p)
		_sq.collision_mask = mask
		if not space.intersect_shape(_sq, 1).is_empty():
			return r
	return 2.0


## Is `a` inside a closed visible mesh? (the first face the ray a -> b meets faces away from it)
## Tried along the probe and across it (a point inside an open-ended tube, like a trunk going up into a
## canopy, meets no face along the tube but does across it).
func _inside(space: PhysicsDirectSpaceState3D, a: Vector3, b: Vector3) -> bool:
	var d := (b - a).normalized()
	var side := d.cross(Vector3.UP)
	if side.length() < 0.1:
		side = Vector3.RIGHT
	side = side.normalized()
	var up := d.cross(side).normalized()
	for dir in [d, side, -side, up, -up]:
		# (Jolt turns a back face's normal toward the ray, so compare with a front-faces-only cast instead)
		var q := PhysicsRayQueryParameters3D.create(a, a + (dir as Vector3) * 8.0, VIS_LAYER)
		q.hit_back_faces = true
		var hb := space.intersect_ray(q)
		if hb.is_empty():
			continue
		q.hit_back_faces = false
		var hf := space.intersect_ray(q)
		if hf.is_empty() or a.distance_to(hf.position) > a.distance_to(hb.position) + 0.001:
			return true
	return false


func _col_key(h: Dictionary):
	var body = h.get("collider")
	if not (body is CollisionObject3D):
		return null
	var owner_id: int = body.shape_find_owner(int(h.shape))
	var cs = body.shape_owner_get_owner(owner_id)
	return cs if _cols.has(cs) else null


func _charge(d: Dictionary, key, ex: float, cell: float, at: Vector3, dir: Vector3) -> void:
	var r: Dictionary = d.get(key, {"n": 0, "area": 0.0, "max": 0.0, "eg": ""})
	r.n += 1
	r.area += cell
	if ex > r.max:
		r.eg = "%.2f,%.2f,%.2f dir %d,%d,%d" % [at.x, at.y, at.z, dir.x, dir.y, dir.z]
	r.max = maxf(r.max, ex)
	d[key] = r


func _row(info: Dictionary, r: Dictionary) -> Dictionary:
	var ab: AABB = info.aabb
	var c := ab.get_center()
	return {"name": info.name, "at": "%.1f,%.1f,%.1f" % [c.x, c.y, c.z], "size": "%.2fx%.2fx%.2f" % [ab.size.x, ab.size.y, ab.size.z],
		"rays": r.n, "area": snappedf(r.area, 0.01), "max": snappedf(r.max, 0.01), "eg": r.eg}


func _finish() -> void:
	var all := OS.get_environment("HITBOX_ALL") == "1"
	# phantom rays per body (a car's hull pieces are one car)
	var per_body := {}
	for cs in _bad_c:
		var r: Dictionary = _bad_c[cs]
		var body: Node = (cs as Node).get_parent()
		if not per_body.has(body):
			per_body[body] = {"r": {"n": 0, "area": 0.0, "max": 0.0, "eg": ""}, "aabb": _cols[cs].aabb,
				"name": str(body.get_meta("model", _cols[cs].name))}
		var pb: Dictionary = per_body[body]
		pb.r.n += r.n
		pb.r.area += r.area
		if r.max > pb.r.max:
			pb.r.max = r.max
			pb.r.eg = r.eg
	for cs in _cols:
		var body: Node = (cs as Node).get_parent()
		if per_body.has(body):
			per_body[body].aabb = (per_body[body].aabb as AABB).merge(_cols[cs].aabb)
	var ph: Array = []
	for body in per_body:
		var pb: Dictionary = per_body[body]
		if all or (pb.r.area >= AREA and pb.r.max > TOL):
			ph.append(_row({"name": pb.name, "aabb": pb.aabb}, pb.r))
	var th: Array = []
	for k in _bad_v:
		var r: Dictionary = _bad_v[k]
		var ab: AABB = _vis[k].aabb
		var thin := minf(ab.size.x, minf(ab.size.y, ab.size.z)) < THIN or ab.end.y < LOW
		if all or (r.area >= AREA and r.max > TOL and not thin):
			th.append(_row(_vis[k], r))
	ph.sort_custom(func(a, b): return a.area > b.area)
	th.sort_custom(func(a, b): return a.area > b.area)
	var mp = game.mode.get("map")
	var res := {"mode": game.mode_id, "map": mp.id if mp != null and mp.get("id") != null else "", "colliders": _cols.size(),
		"meshes": _vis.size(), "mm_unknown": _mm_unknown, "rays": _rays, "phantom": ph, "thru": th}
	var ok := report_only or Net.lab.begins_with("hitbox_report") or (ph.is_empty() and th.is_empty())
	if Net.lab.begins_with("hitbox_fit_"):
		# The other modes' check (2026-12-05 pass): no exact match asked for (windows sit in, a convex piece
		# spans a dormer), just no invisible blockers: the collider area standing > 0.25 / 0.5 / 1 m clear of
		# anything visible must stay under the mode's budget (FIT_BUDGET). Intentional invisible volumes are
		# marked meta "hitbox_skip" (skipped). Thru (paint passing solid-looking things) is listed, not failed.
		var air := [0.0, 0.0, 0.0]
		for r in ph:
			for k in 3:
				if float(r.max) >= [0.5, 1.0, 2.0][k]:   # (r.max is the gap step: 0.5 = more than 0.25 m)
					air[k] += float(r.area)
		var bud: Array = FIT_BUDGET.get(Net.lab.trim_prefix("hitbox_fit_"), [0.0, 0.0, 0.0])
		res["fit"] = {"air": air.map(func(x): return snappedf(x, 0.1)), "budget": bud}
		ok = true
		for k in 3:
			ok = ok and air[k] <= float(bud[k])
	print("LAB %s %s%s" % [Net.lab, "" if ok else "FAIL ", JSON.stringify(res)])
	game.get_tree().quit()
