extends RefCounted
## Building blocks the paintball maps share: walls with door / window holes, stairs, heckler decks,
## trees and repeated models drawn as one MultiMesh per mesh (cars, trees, posts), simple colliders.
## Physics stays on boxes; models are the look (nothing visual on a dedicated server).

const Build = preload("res://scripts/build.gd")
const Models = preload("res://scripts/models.gd")
const ModelHull = preload("res://scripts/model_hull.gd")

const DOOR := 2.3          # door holes: 0 .. 2.3 m (the capsule is 1.7 m)
const SILL := 1.0          # window holes: 1.0 .. 2.1 m (chest high: shoot through, can't walk through)
const HEAD := 2.1


## A wall along x at z = z, from x0 to x1, standing on y0, h tall. holes: [[a, b, bottom, top], ...] in
## world x (a, b any order), bottom / top over y0. Built as solid spans plus the bits above / below holes.
static func wall_x(m: Node, z: float, x0: float, x1: float, y0: float, h: float, color: Color, holes: Array = [], thick := 0.25) -> void:
	_wall(m, true, z, minf(x0, x1), maxf(x0, x1), y0, h, color, holes, thick)


## The same along z at x = x.
static func wall_z(m: Node, x: float, z0: float, z1: float, y0: float, h: float, color: Color, holes: Array = [], thick := 0.25) -> void:
	_wall(m, false, x, minf(z0, z1), maxf(z0, z1), y0, h, color, holes, thick)


static func _wall(m: Node, along_x: bool, at: float, lo: float, hi: float, y0: float, h: float, color: Color, holes: Array, thick: float) -> void:
	var hs: Array = []
	for hh in holes:
		hs.append([minf(hh[0], hh[1]), maxf(hh[0], hh[1]), float(hh[2]), float(hh[3])])
	hs.sort_custom(func(a, b): return a[0] < b[0])
	var cur := lo
	for hh in hs:
		var a: float = clampf(hh[0], lo, hi)
		var b: float = clampf(hh[1], lo, hi)
		if a > cur + 0.01:
			_seg(m, along_x, at, cur, a, y0, 0.0, h, color, thick)
		if hh[2] > 0.01:
			_seg(m, along_x, at, a, b, y0, 0.0, hh[2], color, thick)
		if hh[3] < h - 0.01:
			_seg(m, along_x, at, a, b, y0, hh[3], h, color, thick)
		cur = maxf(cur, b)
	if hi > cur + 0.01:
		_seg(m, along_x, at, cur, hi, y0, 0.0, h, color, thick)


static func _seg(m: Node, along_x: bool, at: float, a: float, b: float, y0: float, bot: float, top: float, color: Color, thick: float) -> void:
	var ln := b - a
	var hh := top - bot
	var mid := (a + b) * 0.5
	var y := y0 + (bot + top) * 0.5
	if along_x:
		Build.box(m, Vector3(ln, hh, thick), Vector3(mid, y, at), color)
	else:
		Build.box(m, Vector3(thick, hh, ln), Vector3(at, y, mid), color)


## A straight flight of stairs: a ramp collider (smooth to walk) with step treads drawn on it.
## Rises from `from` (bottom, on its floor) to `to` (top landing edge). Axis-aligned runs only.
static func stairs(m: Node, from: Vector3, to: Vector3, width: float, color: Color) -> void:
	var d := to - from
	var flat := Vector2(d.x, d.z)
	var ln := flat.length()
	var rise := d.y
	var yaw := rad_to_deg(atan2(-d.x, -d.z))   # Build.ramp rises toward local -Z
	var mid := (from + to) * 0.5
	Build.ramp(m, width, ln, rise, mid + Vector3(0, -0.1, 0), yaw, color)
	if Net.dedicated:
		return
	var n := int(ceil(rise / 0.25))
	var dir := Vector3(d.x, 0, d.z).normalized()
	for i in n:
		var f := (i + 0.5) / n
		var p := from + dir * ln * f + Vector3.UP * rise * f
		Build.box(m, Vector3(width, 0.06, ln / n * 0.55) if absf(dir.z) > 0.5 else Vector3(ln / n * 0.55, 0.06, width),
			p + Vector3(0, 0.02, 0), color.darkened(0.25), Vector3.ZERO, false)


## A heckler deck along z = side * deck_z (like THE BACKYARD's): a raised walkway the eliminated stand on,
## a rail, invisible walls so they stay up there. `x_half` wide, floor at y (= map.deck_y - 1 ish).
static func deck(m: Node, side: float, deck_z: float, x_half: float, y: float, color: Color, top: Color, rail := "suburban/fence") -> void:
	var dz := side * deck_z
	Build.box(m, Vector3(x_half * 2, y, 3.2), Vector3(0, y * 0.5, dz + side * 0.6), color)
	Build.box(m, Vector3(x_half * 2 + 0.4, 0.12, 3.4), Vector3(0, y + 0.06, dz + side * 0.6), top, Vector3.ZERO, false)
	if rail != "":
		var rh := Node3D.new()   # (the hecklers' rail: out of play, players only; scripts/hitbox_audit.gd skips it)
		rh.set_meta("hitbox_skip", "deck")
		m.add_child(rh)
		Build.fence_line(rh, Vector3(-x_half, y + 0.1, dz - side * 0.9), Vector3(x_half, y + 0.1, dz - side * 0.9), rail, 1.75, 0.9)
	Build.barrier(m, Vector3(x_half * 2 + 2, 3.0, 0.3), Vector3(0, y + 1.4, dz - side * 1.0))
	Build.barrier(m, Vector3(0.3, 3.0, 4), Vector3(-x_half - 0.2, y + 1.4, dz + side * 0.6))
	Build.barrier(m, Vector3(0.3, 3.0, 4), Vector3(x_half + 0.2, y + 1.4, dz + side * 0.6))
	Build.barrier(m, Vector3(x_half * 2 + 2, 3.0, 0.3), Vector3(0, y + 1.4, dz + side * 2.3))


## Team base marks: a tarp, the paint bucket, the name painted on the ground.
static func base(m: Node, map, t: int, tarp := Vector2(4.0, 7.0)) -> void:
	var cols := [Color(0.95, 0.25, 0.2), Color(0.25, 0.5, 1.0)]
	var names := ["RED", "BLUE"]
	var b: Vector3 = map.bases[t]
	Build.box(m, Vector3(tarp.x, 0.02, tarp.y), b + Vector3(0, 0.012, 0), Color(cols[t], 0.8), Vector3.ZERO, false)
	var bucket: Vector3 = map.buckets[t]
	bucket_body(m, bucket)
	if Build.model(m, "survival/bucket", bucket, Vector3(0, 0.7, 0)) == null:
		Build.cyl(m, 0.35, 0.6, bucket + Vector3(0, 0.3, 0), cols[t], Vector3.ZERO, false)
	Build.cyl(m, 0.3, 0.05, bucket + Vector3(0, 0.62, 0), cols[t], Vector3.ZERO, false)
	Build.paint(m, names[t] + "\nBASE", b + Vector3(0, 0.014, 0), 110, cols[t].lightened(0.55), 90.0 if t == 0 else -90.0)


## The base's paint bucket: solid (its own tapered shape) up to just under the lid; the lid is a world
## button, and a press must not hit the bucket first.
static func bucket_body(m: Node, at: Vector3) -> void:
	if ModelHull.body(m, "survival/bucket", at, Vector3(0, 0.7, 0), 0.0, false, {"y_max": 0.6, "slice": 10.0, "band": 0.2}) == null:
		Build.collider(m, Vector3(0.48, 0.6, 0.48), at + Vector3(0, 0.3, 0))


## A tree: a trunk collider that follows the model's trunk (shots and people stop on it; the canopy is
## foliage, paint goes through it) and the model, batched by `mm` if given.
static func tree(m: Node, pos: Vector3, model := "nature/tree_oak", h := 6.0, trunk := 0.7, mm = null) -> void:
	var fit := Vector3(0, h, 0)
	var top := ModelHull.trunk_top(model, fit)
	var sb: StaticBody3D = null
	if top > 0.3:
		sb = ModelHull.body(m, model, pos, fit, _tree_yaw(pos), false, {"kind": "exact", "y_min": 0.3, "y_max": top - 0.3, "slice": 10.0, "band": 0.15})
	if sb == null:
		Build.collider(m, Vector3(trunk, 4.0, trunk), pos + Vector3(0, 2.0, 0))
	Build.barrier(m, Vector3(trunk, 6.0, trunk), pos + Vector3(0, 7.0, 0))   # (players only: nobody lands on top of the trunk)
	if mm != null:
		mm.add(model, pos, fit, _tree_yaw(pos), true)
	else:
		var tv := Build.model(m, model, pos, fit, _tree_yaw(pos))
		if tv == null:
			Build.cyl(m, trunk * 0.5, 4.0, pos + Vector3(0, 2, 0), Color(0.32, 0.2, 0.12), Vector3.ZERO, false)
		else:
			tv.set_meta("hitbox_skip", "foliage")


static func _tree_yaw(pos: Vector3) -> float:
	return fmod(absf(pos.x * 37.0 + pos.z * 91.0), 360.0)


## A picket fence (Build.fence_wall's look): paint stops on the boards (up to 93% of the height, where
## the model's boards end; only post tops stick up above), a players-only wall the full height.
static func fence_wall(m: Node, size: Vector3, pos: Vector3, color := Color(0.95, 0.95, 0.9)) -> void:
	if not Models.exists("suburban/fence"):
		Build.box(m, size, pos, color)
		return
	var h := maxf(size.y, 0.9)
	var bottom := pos.y - size.y * 0.5
	var ph := h * 0.93
	Build.collider(m, Vector3(size.x, ph, size.z), Vector3(pos.x, bottom + ph * 0.5, pos.z))
	Build.barrier(m, size, pos)
	if Net.dedicated:
		return
	var along_x := size.x >= size.z
	var half := (size.x if along_x else size.z) * 0.5
	var a := Vector3(pos.x, bottom, pos.z) + (Vector3(-half, 0, 0) if along_x else Vector3(0, 0, -half))
	var b := Vector3(pos.x, bottom, pos.z) + (Vector3(half, 0, 0) if along_x else Vector3(0, 0, half))
	Build.fence_line(m, a, b, "suburban/fence", 1.75, h)


## A model that is solid where it looks solid: colliders from its mesh (scripts/model_hull.gd; default
## "exact": the triangles for paint, smooth convex pieces for players) plus the model (batched by mm if
## given). fallback: [size, centre] of the box to use when the model file is missing. Returns the body
## (null when it fell back).
static func solid(m: Node, model: String, pos: Vector3, fit: Vector3, yaw := 0.0, stretch := false, mm = null, opts := {}, fallback := []) -> StaticBody3D:
	if not opts.has("kind"):
		opts = opts.duplicate()
		opts["kind"] = "exact"
	var sb := ModelHull.body(m, model, pos, fit, yaw, stretch, opts)
	if sb == null and fallback.size() == 2:
		Build.collider(m, fallback[0], fallback[1], yaw)
	if mm != null and not stretch:
		mm.add(model, pos, fit, yaw)
	elif Build.model(m, model, pos, fit, yaw, stretch) == null and fallback.size() == 2 and not Net.dedicated:
		Build.box(m, fallback[0], fallback[1], Color(0.6, 0.6, 0.62), Vector3(0, yaw, 0), false)
	return sb


## A parked car: the exact triangles (roof line, windows, hood, wheels, the gap under it open) for paint and
## everything else, smooth convex pieces round them for players (model_hull.gd "exact"), and the model.
## Without the model file: two boxes (body + cabin).
## body: a StaticBody3D to add the shapes to (a whole row of cars as one body), or null for its own.
static func car(m: Node, pos: Vector3, yaw: float, model := "car/sedan", mm = null, length := 4.2, width := 1.9, body: StaticBody3D = null) -> void:
	var fit := Vector3(width, 0, length)   # Kenney cars point along their own z
	var sh := ModelHull.shapes(model, fit, false, {"kind": "trimesh"})
	if sh.is_empty():
		var along_z := absf(sin(deg_to_rad(yaw))) < 0.5
		var sz := Vector3(width, 1.0, length) if along_z else Vector3(length, 1.0, width)
		var cab := Vector3(width * 0.9, 0.6, length * 0.5) if along_z else Vector3(length * 0.5, 0.6, width * 0.9)
		if body != null:
			_shape(body, sz, pos + Vector3(0, 0.55, 0) - body.position)
			_shape(body, cab, pos + Vector3(0, 1.35, 0) - body.position)
		else:
			Build.collider(m, sz, pos + Vector3(0, 0.55, 0))
			Build.collider(m, cab, pos + Vector3(0, 1.35, 0))
	else:
		var b := body
		if b == null:
			b = StaticBody3D.new()
			b.position = pos
			m.add_child(b)
		var xf := Transform3D(Basis(Vector3.UP, deg_to_rad(yaw)), pos - b.position)
		ModelHull.add_to(b, sh, xf)
		b.add_child(ModelHull.player_body(ModelHull.shapes(model, fit), xf))
	if mm != null:
		mm.add(model, pos, fit, yaw)
	else:
		Build.model(m, model, pos, fit, yaw)


## Drop-in batcher: add(model, pos, fit, yaw) many times, then flush(m): one MultiMeshInstance3D per mesh
## of each model (a row of 30 cars costs a handful of draws instead of hundreds).
class Batch:
	var items := {}   # model -> [[pos, fit, yaw], ...]

	var foliage := {}   # models drawn as foliage (scripts/hitbox_audit.gd: paint may pass through)

	func add(model: String, pos: Vector3, fit: Vector3, yaw := 0.0, is_foliage := false) -> void:
		if not items.has(model):
			items[model] = []
		items[model].append([pos, fit, yaw])
		if is_foliage or model.begins_with("nature/plant") or model.begins_with("nature/flower") or model.begins_with("nature/grass"):
			foliage[model] = true

	func flush(m: Node) -> void:
		if Net.dedicated:
			return
		for model in items:
			_flush_one(m, model, items[model])
		items.clear()

	func _flush_one(m: Node, model: String, list: Array) -> void:
		# one placed copy per distinct fit, to read its scale and offset; then one MultiMesh per mesh
		var groups := {}   # fit -> [[pos, yaw], ...]
		for it in list:
			var k: Vector3 = it[1]
			if not groups.has(k):
				groups[k] = []
			groups[k].append([it[0], it[2]])
		for fit in groups:
			var probe := Models.place(m, model, Vector3.ZERO, fit)
			if probe == null:
				continue
			var parts: Array = []
			for mi in probe.find_children("*", "MeshInstance3D", true, false):
				var mesh: Mesh = (mi as MeshInstance3D).mesh
				if mesh == null:
					continue
				var mm_mesh: Mesh = mesh
				var has_ovr := false
				for i in mesh.get_surface_count():
					if mi.get_surface_override_material(i) != null:
						has_ovr = true
				if has_ovr and mesh is ArrayMesh:
					mm_mesh = mesh.duplicate()
					for i in mesh.get_surface_count():
						var ovr = mi.get_surface_override_material(i)
						if ovr != null:
							(mm_mesh as ArrayMesh).surface_set_material(i, ovr)
				parts.append([mm_mesh, Models._rel_xf(probe, mi)])
			probe.free()
			var at: Array = groups[fit]
			for pt in parts:
				var mmesh := MultiMesh.new()
				mmesh.transform_format = MultiMesh.TRANSFORM_3D
				mmesh.mesh = pt[0]
				mmesh.instance_count = at.size()
				var xfs: Array = []   # (kept in meta for scripts/hitbox_audit.gd: headless keeps no MultiMesh data)
				for i in at.size():
					var xf := Transform3D(Basis(Vector3.UP, deg_to_rad(float(at[i][1]))), at[i][0]) * (pt[1] as Transform3D)
					mmesh.set_instance_transform(i, xf)
					xfs.append(xf)
				var mmi := MultiMeshInstance3D.new()
				mmi.multimesh = mmesh
				mmi.set_meta("xfs", xfs)
				if foliage.has(model):
					mmi.set_meta("hitbox_skip", "foliage")
				if Build.outlines and Build._style() == "toy" and not Models.no_ink:
					mmi.material_overlay = Build.outline_mat()
				m.add_child(mmi)


## A framed (unfinished) wall: studs every `gap` m with top and bottom plates, from lo to hi along x (at
## z = at) or along z (at x = at). You can shoot between the studs but not walk through. holes: [[a, b]]
## door gaps (no studs, no bottom plate). All studs are one body (many shapes) and one MultiMesh.
static func frame_wall(m: Node, along_x: bool, at: float, lo: float, hi: float, y0: float, h: float, color: Color, holes: Array = [], gap := 0.62) -> void:
	var sb := StaticBody3D.new()
	m.add_child(sb)
	var xfs: Array = []
	var n := int(floor((hi - lo) / gap))
	var spans: Array = [[lo, hi]]
	for hh in holes:
		var a := minf(hh[0], hh[1])
		var b := maxf(hh[0], hh[1])
		var nxt: Array = []
		for sp in spans:
			if b <= sp[0] or a >= sp[1]:
				nxt.append(sp)
			else:
				if a > sp[0]:
					nxt.append([sp[0], a])
				if b < sp[1]:
					nxt.append([b, sp[1]])
		spans = nxt
	var stud := Vector3(0.1, h, 0.14) if along_x else Vector3(0.14, h, 0.1)
	for i in n + 1:
		var t := lo + (hi - lo) * float(i) / n
		var inside := false
		for sp in spans:
			if t >= sp[0] - 0.01 and t <= sp[1] + 0.01:
				inside = true
		if not inside:
			continue
		var p := Vector3(t, y0 + h * 0.5, at) if along_x else Vector3(at, y0 + h * 0.5, t)
		_shape(sb, stud, p)
		xfs.append(Transform3D(Basis(), p))
	# plates: top over the whole run (headers over the doors too), bottom under the solid spans
	var top := Vector3(hi - lo, 0.12, 0.16) if along_x else Vector3(0.16, 0.12, hi - lo)
	var tp := Vector3((lo + hi) * 0.5, y0 + h + 0.06, at) if along_x else Vector3(at, y0 + h + 0.06, (lo + hi) * 0.5)
	_shape(sb, top, tp)
	if not Net.dedicated:
		Build.box(m, top, tp, color.darkened(0.1), Vector3.ZERO, false)
		for sp in spans:
			var ln: float = sp[1] - sp[0]
			var bp := Vector3((sp[0] + sp[1]) * 0.5, y0 + 0.04, at) if along_x else Vector3(at, y0 + 0.04, (sp[0] + sp[1]) * 0.5)
			Build.box(m, Vector3(ln, 0.08, 0.16) if along_x else Vector3(0.16, 0.08, ln), bp, color.darkened(0.1), Vector3.ZERO, false)
		var bm := BoxMesh.new()
		bm.size = stud
		var mm := MultiMesh.new()
		mm.transform_format = MultiMesh.TRANSFORM_3D
		mm.mesh = bm
		mm.instance_count = xfs.size()
		for i in xfs.size():
			mm.set_instance_transform(i, xfs[i])
		var mmi := MultiMeshInstance3D.new()
		mmi.multimesh = mm
		mmi.set_meta("xfs", xfs)
		mmi.material_override = Build.mat(color)
		if Build.outlines and Build._style() == "toy":
			mmi.material_overlay = Build.outline_mat()
		m.add_child(mmi)


static func _shape(sb: StaticBody3D, size: Vector3, pos: Vector3) -> void:
	var cs := CollisionShape3D.new()
	var sh := BoxShape3D.new()
	sh.size = size
	cs.shape = sh
	cs.position = pos
	sb.add_child(cs)


## A round mound (a dirt pile, a hill): profile [[radius, height], ...] from the rim (height 0) to the
## top; a convex collider you can walk up and a smooth lathed mesh.
static func mound(m: Node, c: Vector3, profile: Array, color: Color, segs := 20) -> StaticBody3D:
	var sb := StaticBody3D.new()
	sb.position = c
	m.add_child(sb)
	var pts := PackedVector3Array()
	for pr in profile:
		for k in segs:
			var a := TAU * k / segs
			pts.append(Vector3(cos(a) * float(pr[0]), float(pr[1]), sin(a) * float(pr[0])))
	var cs := CollisionShape3D.new()
	var sh := ConvexPolygonShape3D.new()
	sh.points = pts
	cs.shape = sh
	sb.add_child(cs)
	if Net.dedicated:
		return sb
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	for i in profile.size() - 1:
		var r0: float = profile[i][0]
		var y0: float = profile[i][1]
		var r1: float = profile[i + 1][0]
		var y1: float = profile[i + 1][1]
		for k in segs:
			var a0 := TAU * k / segs
			var a1 := TAU * (k + 1) / segs
			var p00 := Vector3(cos(a0) * r0, y0, sin(a0) * r0)
			var p01 := Vector3(cos(a1) * r0, y0, sin(a1) * r0)
			var p10 := Vector3(cos(a0) * r1, y1, sin(a0) * r1)
			var p11 := Vector3(cos(a1) * r1, y1, sin(a1) * r1)
			for v in [p00, p01, p10, p01, p11, p10]:
				st.add_vertex(v)
	st.generate_normals()
	var mi := MeshInstance3D.new()
	mi.mesh = st.commit()
	mi.material_override = Build.mat(color)
	sb.add_child(mi)
	return sb


## Many thin boxes of one size and colour (painted lines, posts): one MultiMesh, no collision.
static func many(m: Node, size: Vector3, positions: Array, color: Color, ink := false) -> void:
	if Net.dedicated or positions.is_empty():
		return
	var bm := BoxMesh.new()
	bm.size = size
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.mesh = bm
	mm.instance_count = positions.size()
	for i in positions.size():
		mm.set_instance_transform(i, Transform3D(Basis(), positions[i]))
	var mmi := MultiMeshInstance3D.new()
	mmi.multimesh = mm
	mmi.set_meta("xfs", positions.map(func(q): return Transform3D(Basis(), q)))
	mmi.material_override = Build.mat(color)
	mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF if size.y < 0.05 else GeometryInstance3D.SHADOW_CASTING_SETTING_ON
	if ink and Build.outlines and Build._style() == "toy":
		mmi.material_overlay = Build.outline_mat()
	m.add_child(mmi)
