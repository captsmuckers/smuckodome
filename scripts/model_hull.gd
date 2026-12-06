extends RefCounted
## Colliders that follow a model's mesh (2026-12-04, the owner: the CUL-DE-SAC van "was blocking my shots
## because its hitbox was much larger than the model itself"). Built from the .glb's triangles on every peer
## (the dedicated server too: it has the files, just no renderer), so everyone gets the same shapes.
##
##   ModelHull.body(parent, "car/sedan", pos, fit, yaw, stretch)   a StaticBody3D placed like Build.model()
##   ModelHull.shapes(name, fit, stretch, opts) -> [[Shape3D, Transform3D], ...] in the holder's space
##
## opts (all optional):
##   "kind"    "hull" (default): convex pieces, one per cell of a grid of slices along the model's long
##             horizontal axis ("slice" m, default 0.3) and height bands ("band" m, default 0.35): each is the convex hull of the mesh
##             clipped to its cell, so the roof line, windows, hood and bumpers follow the model within a
##             few cm, and the pieces are smooth (nothing to snag a capsule on). Statics or movers.
##             "trimesh": the exact triangles (concave, statics only: open shelves, see-through frames).
##             "exact" (body() only): trimesh for everything + the hull pieces for players (see body()).
##   "y_min" / "y_max"  only the mesh between these heights (a tree's trunk below its canopy: trunk_top()).
##   "skip"    part names containing any of these strings are left out.
##   "split"   part names containing these get one convex hull each (default ["wheel"]: no slab between
##             two wheels under the car).
##   "floor"   a box under the hull pieces from the ground up to this height (low parts can keep a
##             simple box: no gap under a car to wedge into). 0 = none.
## Shapes are cached per model + fit + options. Missing model: [] (callers keep their old box).

const Models = preload("res://scripts/models.gd")

static var _cache := {}


static func shapes(name: String, fit := Vector3.ZERO, stretch := false, opts := {}) -> Array:
	var key := "%s|%s|%s|%s" % [name, fit, stretch, opts]
	if _cache.has(key):
		return _cache[key]
	var out: Array = []
	# Uniformly scaled convex pieces: cut once at the model's own size (cells and heights scaled to match)
	# and scale the copy, so 30 houses of 14 models in random sizes cost 14 cuts (the kart streets).
	if not stretch and fit != Vector3.ZERO and str(opts.get("kind", "hull")) == "hull":
		var sz := Models.size_of(name)
		var s := Models.fit_scale(AABB(Vector3.ZERO, sz), fit, false).x if sz.x > 0.0001 else 1.0
		if absf(s - 1.0) > 0.0001:
			var o := opts.duplicate()
			o["slice"] = float(opts.get("slice", 0.3)) / s
			o["band"] = float(opts.get("band", 0.35)) / s
			o["_unit"] = 1.0 / s   # (_hulls' 1 cm point merge and sliver test stay 1 cm in the world)
			for k in ["y_min", "y_max", "floor"]:
				if o.has(k):
					o[k] = float(o[k]) / s
			for it in shapes(name, Vector3.ZERO, false, o):
				out.append(_scaled(it[0], it[1], s))
			_cache[key] = out
			return out
	var parts := Models.faces(name, fit, stretch)
	if parts.is_empty():
		_cache[key] = out
		return out
	var skip: Array = opts.get("skip", [])
	var y_min: float = opts.get("y_min", -INF)
	var y_max: float = opts.get("y_max", INF)
	var split: Array = opts.get("split", ["wheel"])
	var hull_kind := str(opts.get("kind", "hull")) == "hull"
	var unit: float = opts.get("_unit", 1.0)
	var all := PackedVector3Array()
	for pt in parts:
		var nm: String = pt[0]
		if skip.any(func(sk): return nm.contains(sk)):
			continue
		if hull_kind and split.any(func(sp): return nm.contains(sp)):
			var pf: PackedVector3Array = pt[1]
			out.append_array(_hulls(pf, 1e6, 1e6, y_min, y_max, unit))   # a wheel: one hull of its own
			continue
		all.append_array(pt[1])
	if all.is_empty():
		_cache[key] = out
		return out
	if not hull_kind:
		var tri := PackedVector3Array()
		for i in range(0, all.size() - 2, 3):
			var ty := minf(all[i].y, minf(all[i + 1].y, all[i + 2].y))
			if ty <= y_max and maxf(all[i].y, maxf(all[i + 1].y, all[i + 2].y)) >= y_min:
				tri.append(all[i])
				tri.append(all[i + 1])
				tri.append(all[i + 2])
		var cp := ConcavePolygonShape3D.new()
		cp.set_faces(tri)
		out.append([cp, Transform3D()])
		_cache[key] = out
		return out
	out.append_array(_hulls(all, float(opts.get("slice", 0.3)), float(opts.get("band", 0.35)), y_min, y_max, unit))
	var fl: float = opts.get("floor", 0.0)
	if fl > 0.0 and not out.is_empty():
		var ab := AABB(all[0], Vector3.ZERO)
		for v in all:
			ab = ab.expand(v)
		var bx := BoxShape3D.new()
		bx.size = Vector3(ab.size.x * 0.9, fl, ab.size.z * 0.9)
		out.append([bx, Transform3D(Basis(), Vector3(ab.get_center().x, fl * 0.5, ab.get_center().z))])
	_cache[key] = out
	return out


static func _scaled(sh: Shape3D, xf: Transform3D, s: float) -> Array:
	var out: Shape3D = sh
	if sh is ConvexPolygonShape3D:
		var pts := (sh as ConvexPolygonShape3D).points
		for i in pts.size():
			pts[i] *= s
		var cp := ConvexPolygonShape3D.new()
		cp.points = pts
		out = cp
	elif sh is BoxShape3D:
		var bx := BoxShape3D.new()
		bx.size = (sh as BoxShape3D).size * s
		out = bx
	return [out, Transform3D(xf.basis, xf.origin * s)]


## A StaticBody3D at pos turned by yaw_deg with the model's shapes (null if the model isn't there).
## kind "exact" (statics): the exact triangles on layer 1 (paint, balls, props, sight lines: what you see
## is what you hit) plus the convex pieces on a players-only child body (layer 2): people slide along the
## smooth pieces, which wrap the mesh, so they never snag on (or tunnel through) the thin triangles.
static func body(parent: Node, name: String, pos: Vector3, fit := Vector3.ZERO, yaw_deg := 0.0, stretch := false, opts := {}) -> StaticBody3D:
	var exact := str(opts.get("kind", "hull")) == "exact"
	var o1 := opts.duplicate()
	if exact:
		o1["kind"] = "trimesh"
	var sh := shapes(name, fit, stretch, o1)
	if sh.is_empty():
		return null
	var sb := StaticBody3D.new()
	add_to(sb, sh, Transform3D())
	sb.position = pos
	sb.rotation_degrees.y = yaw_deg
	sb.set_meta("model", name)
	parent.add_child(sb)
	if exact:
		var o2 := opts.duplicate()
		o2["kind"] = "hull"
		sb.add_child(player_body(shapes(name, fit, stretch, o2), Transform3D()))
	return sb


## The other modes' version of a fitted collider (2026-12-05 hitbox pass): the model's convex pieces on
## layer 1 (what players, karts, props and balls all hit), or the old box when the model file is missing:
## fallback = [size, centre(, its own yaw)] (Build.collider, turned by yaw unless given).
## HOUSE: cells for a house people walk round (LTW): window bays and porches stay within ~0.5 m.
const HOUSE := {"slice": 1.0, "band": 0.6}


static func solid(parent: Node, name: String, pos: Vector3, fit: Vector3, yaw_deg := 0.0, stretch := false, opts := {}, fallback := []) -> StaticBody3D:
	var sb := body(parent, name, pos, fit, yaw_deg, stretch, opts)
	if sb == null and fallback.size() >= 2:
		sb = _box(parent, fallback[0], fallback[1], float(fallback[2]) if fallback.size() > 2 else yaw_deg)
	return sb


## A tree's trunk (what you see below the canopy, from 0.3 m up) for a tree placed like Build.model(name,
## pos, fit, yaw); the canopy is foliage (nothing). Fallback: a `w` wide box `h` tall.
static func trunk(parent: Node, name: String, pos: Vector3, fit: Vector3, yaw_deg := 0.0, w := 0.6, h := 3.0) -> StaticBody3D:
	var top := trunk_top(name, fit)
	var sb: StaticBody3D = null
	if top > 0.6:
		sb = body(parent, name, pos, fit, yaw_deg, false, {"y_min": 0.3, "y_max": top - 0.2, "slice": 10.0, "band": 0.5})
	if sb == null:
		sb = _box(parent, Vector3(w, h, w), pos + Vector3(0, h * 0.5, 0), 0.0)
	return sb


static func _box(parent: Node, size: Vector3, pos: Vector3, yaw_deg: float) -> StaticBody3D:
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


## A players-only body (layer 2, like Build.barrier) holding shapes moved by xf.
static func player_body(sh: Array, xf: Transform3D) -> StaticBody3D:
	var pb := StaticBody3D.new()
	pb.name = "PlayerHull"
	pb.collision_layer = 2
	pb.collision_mask = 0
	add_to(pb, sh, xf)
	return pb


## Add shapes to a body, each moved by xf (in the body's space).
static func add_to(body: CollisionObject3D, sh: Array, xf: Transform3D) -> void:
	for it in sh:
		var cs := CollisionShape3D.new()
		cs.shape = it[0]
		cs.transform = xf * (it[1] as Transform3D)
		body.add_child(cs)


## Where a tree's trunk meets its canopy (holder space y): the first height band, going up, where the mesh
## spreads to more than twice the trunk's width.
static var _top_cache := {}


static func trunk_top(name: String, fit := Vector3.ZERO, stretch := false) -> float:
	# (cached: the profile clips every triangle into 10 cm bands, ~4 ms a tree; the yard rebuilt its five trees'
	# profiles on every return from a match. 2026-12-05 perf pass)
	var key := "%s|%s|%s" % [name, fit, stretch]
	if not _top_cache.has(key):
		_top_cache[key] = _trunk_top(name, fit, stretch)
	return _top_cache[key]


static func _trunk_top(name: String, fit: Vector3, stretch: bool) -> float:
	var prof := radius_profile(name, fit, stretch, 0.1)
	if prof.is_empty():
		return 0.0
	# the trunk's width: the narrowest band in the lower third (roots and a ground disc can flare the base)
	var n := prof.size()
	var base_r := INF
	for i in range(0, maxi(1, n / 3)):
		if prof[i] > 0.0:
			base_r = minf(base_r, prof[i])
	var seen_narrow := false
	for i in n:
		if prof[i] <= base_r * 1.25 + 0.02:
			seen_narrow = true
		elif seen_narrow and prof[i] > base_r * 2.0 + 0.05:
			return i * 0.1
	return n * 0.1


## The mesh's widest horizontal reach from the model's centre line per `step`-high band, from the ground up.
static func radius_profile(name: String, fit := Vector3.ZERO, stretch := false, step := 0.1) -> Array:
	var parts := Models.faces(name, fit, stretch)
	var f := PackedVector3Array()
	for pt in parts:
		f.append_array(pt[1])
	if f.is_empty():
		return []
	var top := 0.0
	for v in f:
		top = maxf(top, v.y)
	var n := int(ceil(top / step))
	var out: Array = []
	out.resize(n)
	out.fill(0.0)
	for i in range(0, f.size() - 2, 3):
		var tri := [f[i], f[i + 1], f[i + 2]]
		var y0 := minf(f[i].y, minf(f[i + 1].y, f[i + 2].y))
		var y1 := maxf(f[i].y, maxf(f[i + 1].y, f[i + 2].y))
		for k in range(clampi(int(y0 / step), 0, n - 1), clampi(int(y1 / step), 0, n - 1) + 1):
			var poly := _clip(_clip(tri, 1, k * step, 1.0), 1, (k + 1) * step, -1.0)
			for v in poly:
				out[k] = maxf(out[k], Vector2((v as Vector3).x, (v as Vector3).z).length())
	return out


static func _hulls(f: PackedVector3Array, slice: float, band: float, y_min: float, y_max: float, unit := 1.0) -> Array:
	var ab := AABB(f[0], Vector3.ZERO)
	for v in f:
		ab = ab.expand(v)
	var ax := 0 if ab.size.x >= ab.size.z else 2   # slice along the long horizontal axis
	var a0: float = ab.position[ax]
	var alen: float = ab.size[ax]
	var lo_y := maxf(ab.position.y, y_min)
	var hi_y := minf(ab.end.y, y_max)
	if hi_y <= lo_y:
		return []
	var ns := maxi(1, int(ceil(alen / slice)))
	var nb := maxi(1, int(ceil((hi_y - lo_y) / band)))
	var sl := alen / ns
	var bh := (hi_y - lo_y) / nb
	var cells := {}   # cell index -> {quantised point: point}
	for i in range(0, f.size() - 2, 3):
		var tri := [f[i], f[i + 1], f[i + 2]]
		var tmin := Vector2(INF, INF)
		var tmax := Vector2(-INF, -INF)
		for v in tri:
			tmin = Vector2(minf(tmin.x, v[ax]), minf(tmin.y, v.y))
			tmax = Vector2(maxf(tmax.x, v[ax]), maxf(tmax.y, v.y))
		if tmax.y < lo_y or tmin.y > hi_y:
			continue
		var s0 := clampi(int(floor((tmin.x - a0) / sl)), 0, ns - 1)
		var s1 := clampi(int(floor((tmax.x - a0) / sl)), 0, ns - 1)
		var b0 := clampi(int(floor((tmin.y - lo_y) / bh)), 0, nb - 1)
		var b1 := clampi(int(floor((tmax.y - lo_y) / bh)), 0, nb - 1)
		for si in range(s0, s1 + 1):
			for bi in range(b0, b1 + 1):
				var poly: Array = tri
				poly = _clip(poly, ax, a0 + si * sl, 1.0)
				poly = _clip(poly, ax, a0 + (si + 1) * sl, -1.0)
				poly = _clip(poly, 1, lo_y + bi * bh, 1.0)
				poly = _clip(poly, 1, lo_y + (bi + 1) * bh, -1.0)
				if poly.size() < 3:
					continue
				var k := si * nb + bi
				if not cells.has(k):
					cells[k] = {}
				var d: Dictionary = cells[k]
				for v in poly:
					d[Vector3i((v as Vector3) * (100.0 / unit))] = v
	var out: Array = []
	for k in cells:
		var pts: Array = cells[k].values()
		if pts.size() < 4:
			continue
		var cab := AABB(pts[0], Vector3.ZERO)
		for v in pts:
			cab = cab.expand(v)
		if minf(cab.size.x, minf(cab.size.y, cab.size.z)) < 0.01 * unit:
			continue   # a flat sliver (a face lying on the cell wall): the neighbour has it
		var cp := ConvexPolygonShape3D.new()
		cp.points = PackedVector3Array(pts)
		out.append([cp, Transform3D()])
	return out


## Sutherland-Hodgman: keep the part of the polygon where side * (v[axis] - at) >= 0.
static func _clip(poly: Array, axis: int, at: float, side: float) -> Array:
	var out: Array = []
	var n := poly.size()
	for i in n:
		var a: Vector3 = poly[i]
		var b: Vector3 = poly[(i + 1) % n]
		var da := side * (a[axis] - at)
		var db := side * (b[axis] - at)
		if da >= 0.0:
			out.append(a)
		if (da >= 0.0) != (db >= 0.0):
			var t := da / (da - db)
			out.append(a.lerp(b, t))
	return out
