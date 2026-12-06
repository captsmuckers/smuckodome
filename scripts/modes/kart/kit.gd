extends "res://scripts/modes/kart/track.gd"
## Shared builders for the hand-made Cul-de-sac Cup tracks added for the cups (2026-12-05: Sunnyside Elementary,
## Main Street, MegaMart Lot, Phase 2, Country Club, Lakeside Drive, Miller Farm, Prestige Estates, the Storm
## Drain). Every one is flat (ground_h 0), so CPU karts only have to follow the waypoints; the scenery keeps
## CLEAR metres off the road edge so a kart running wide meets grass before it meets a wall.
## Water: Rect2 holes in the ground (water[]) with a pool bed under them; bridge() spans the road over one.
## Crossers: a frozen prop sliding part-way across the road and back (Dad's van on Maple Court, generalised);
## CPU karts steer round them (obstacles()).

const CLEAR := 3.0          # m from the road edge to anything solid
const STONE := Color(0.62, 0.6, 0.57)
const BRICK := Color(0.62, 0.3, 0.24)
const SAND := Color(0.86, 0.78, 0.55)
const LEAF := Color(0.24, 0.5, 0.22)

var water: Array = []        # Rect2 (x, z) holes in the ground
var ground_c := GRASS
var lava := false            # the holes hold glowing lava, not water (same splash-and-respawn)
var margin := 70.0           # ground beyond the course on every side
var _solid: Array = []       # [Vector2, radius] of placed solid scenery (nothing on top of anything else)
var crossers: Array = []     # {"prop", "a", "b", "yaw", "period", "t", "size", "model", "snd"}
var no_scenery: Array = []   # Rect2 areas kept empty (a shortcut's surroundings, a ramp...)


func is_water(p: Vector2) -> bool:
	for r in water:
		if (r as Rect2).has_point(p):
			return true
	return false


func no_grass(p: Vector2) -> bool:
	return is_water(p)


## The course's bounding rect (waypoints and shortcuts).
func extent() -> Rect2:
	var r := Rect2(wp[0], Vector2.ZERO)
	for p in wp:
		r = r.expand(p)
	for sc in shortcuts:
		for p in sc.pts:
			r = r.expand(p)
	return r


## The ground: one box per cell of a grid cut by the water holes (top at y = 0), a bed and a surface in each hole.
func build_ground() -> void:
	var e := extent().grow(margin)
	var xs: Array = [e.position.x, e.end.x]
	var zs: Array = [e.position.y, e.end.y]
	for r: Rect2 in water:
		xs += [r.position.x, r.end.x]
		zs += [r.position.y, r.end.y]
	xs.sort()
	zs.sort()
	for i in xs.size() - 1:
		for j in zs.size() - 1:
			var x0: float = xs[i]
			var x1: float = xs[i + 1]
			var z0: float = zs[j]
			var z1: float = zs[j + 1]
			if x1 - x0 < 0.01 or z1 - z0 < 0.01 or is_water(Vector2((x0 + x1) * 0.5, (z0 + z1) * 0.5)):
				continue
			Build.box(m, Vector3(x1 - x0, 1, z1 - z0), Vector3((x0 + x1) * 0.5, -0.5, (z0 + z1) * 0.5), ground_c)
	for r: Rect2 in water:
		var c := r.get_center()
		Build.box(m, Vector3(r.size.x, 1, r.size.y), Vector3(c.x, -4.5, c.y), Color(0.35, 0.3, 0.22))
		if lava:
			glow(Vector3(r.size.x, 0.05, r.size.y), Vector3(c.x, -1.2, c.y), Color(1.0, 0.35, 0.05), 0.0, 3.0)
		else:
			Build.box(m, Vector3(r.size.x, 0.05, r.size.y), Vector3(c.x, -2.4, c.y), Color(0.3, 0.55, 0.85, 0.8), Vector3.ZERO, false)


## A concrete bridge carrying the road (segment a -> b, the part over water) with knee-high rails.
func bridge(a: Vector2, b: Vector2, width := -1.0) -> void:
	var w := W if width < 0.0 else width
	var d := b - a
	var yaw := rad_to_deg(yaw_of(d))
	var mid := (a + b) * 0.5
	Build.box(m, Vector3(w, 0.5, d.length()), w3(mid, -0.25), CONCRETE, Vector3(0, yaw, 0))
	var r := Vector2(-d.y, d.x).normalized()
	for side: float in [-1.0, 1.0]:
		Build.box(m, Vector3(0.4, 0.7, d.length()), w3(mid + r * side * (w * 0.5 + 0.2), 0.35), Color(0.85, 0.85, 0.82), Vector3(0, yaw, 0))


## Is p free for solid scenery of radius rad? (off the road by CLEAR, off the shortcuts, out of the water,
## clear of the start area and of everything placed so far)
func spot_ok(p: Vector2, rad: float) -> bool:
	if float(road_dist(p)[0]) < W * 0.5 + CLEAR + rad:
		return false
	for sc in shortcuts:
		var pts: Array = sc.pts
		for i in pts.size() - 1:
			if float(seg(p, pts[i], pts[i + 1])[0]) < float(sc.w) * 0.5 + CLEAR + rad:
				return false
	for r: Rect2 in water:
		if r.grow(rad + 1.0).has_point(p):
			return false
	for r: Rect2 in no_scenery:
		if r.grow(rad).has_point(p):
			return false
	if absf(p.x) < W * 0.5 + 9.0 + rad and p.y > -6.0 and p.y < 50.0:
		return false   # (the gate, the grid and the bleachers)
	for q in _solid:
		if p.distance_to(q[0]) < rad + float(q[1]):
			return false
	return true


func claim(p: Vector2, rad: float) -> void:
	_solid.append([p, rad])


## A solid box standing on the ground (collider) if spot_ok; returns whether it was built.
func block(p: Vector2, size: Vector3, color: Color, yaw := 0.0, force := false) -> bool:
	var rad := Vector2(size.x, size.z).length() * 0.5
	if not force and not spot_ok(p, rad):
		return false
	claim(p, rad)
	Build.box(m, size, w3(p, size.y * 0.5), color, Vector3(0, yaw, 0))
	return true


## A model with a box collider (the model is the look).
func solid_model(name: String, p: Vector2, fit: Vector3, col: Vector3, yaw := 0.0, force := false) -> bool:
	var rad := Vector2(col.x, col.z).length() * 0.5
	if not force and not spot_ok(p, rad):
		return false
	claim(p, rad)
	if Build.model(m, name, w3(p), fit, yaw) == null:
		Build.box(m, col, w3(p, col.y * 0.5), Color(0.6, 0.6, 0.62), Vector3(0, yaw, 0), false)
	Build.collider(m, col, w3(p, col.y * 0.5), yaw)
	return true


func tree(p: Vector2, rng: RandomNumberGenerator, force := false) -> bool:
	var n: String = Build.TREES[rng.randi() % Build.TREES.size()]
	var h := rng.randf_range(5.0, 8.0)
	var yaw := rng.randf() * 360.0
	if not force and not spot_ok(p, 1.0):
		return false
	claim(p, 1.0)
	Build.model(m, n, w3(p), Vector3(0, h, 0), yaw)
	ModelHull.trunk(m, n, w3(p), Vector3(0, h, 0), yaw, 0.6, 3.0)
	return true


## A bush or flowers (no collider).
func shrub(p: Vector2, rng: RandomNumberGenerator) -> void:
	var n: String = Build.BUSHES[rng.randi() % Build.BUSHES.size()]
	var s := rng.randf_range(0.8, 1.4)
	var yaw := rng.randf() * 360.0
	if float(road_dist(p)[0]) < W * 0.5 + 1.0 or is_water(p):
		return
	Build.model(m, n, w3(p), Vector3(0, s, 0), yaw)


## A street lamp: a thin pole (solid) with a lamp head over the road side.
func lamp(p: Vector2, toward: Vector2) -> bool:
	if not spot_ok(p, 0.3):
		return false
	claim(p, 0.3)
	Build.cyl(m, 0.12, 5.0, w3(p, 2.5), Color(0.25, 0.27, 0.3))
	Build.box(m, Vector3(0.3, 0.12, 1.4), w3(p + toward.normalized() * 0.6, 5.0), Color(0.25, 0.27, 0.3), Vector3(0, rad_to_deg(yaw_of(toward)), 0), false)
	var head := w3(p + toward.normalized() * 1.1, 4.92)
	if night:
		glow(Vector3(0.4, 0.1, 0.6), head, lamp_color, rad_to_deg(yaw_of(toward)))
		light(head - Vector3(0, 0.6, 0), lamp_color)
	else:
		Build.box(m, Vector3(0.4, 0.1, 0.6), head, Color(1.0, 0.95, 0.7), Vector3(0, rad_to_deg(yaw_of(toward)), 0), false)
	return true


var lamp_color := Color(1.0, 0.85, 0.6)
var _lights := 0
const MAX_LIGHTS := 48   # (night tracks: omni lights, no shadows; clustered, cheap on a real GPU)


## A point light (night tracks), skipped where nothing draws and past MAX_LIGHTS.
func light(pos: Vector3, c: Color, rng_m := 16.0, energy := 2.2) -> void:
	if Net.dedicated or DisplayServer.get_name() == "headless" or _lights >= MAX_LIGHTS:
		return
	_lights += 1
	var ol := OmniLight3D.new()
	ol.light_color = c
	ol.light_energy = energy
	ol.omni_range = rng_m
	ol.omni_attenuation = 1.2
	ol.shadow_enabled = false
	ol.position = pos
	m.add_child(ol)


## A glowing box (neon, lamp heads, lava): emissive, no collider.
func glow(size: Vector3, pos: Vector3, c: Color, yaw := 0.0, energy := 2.5) -> void:
	if Net.dedicated:
		return
	var mi := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = size
	mi.mesh = bm
	var mat := StandardMaterial3D.new()
	mat.albedo_color = c
	mat.emission_enabled = true
	mat.emission = c
	mat.emission_energy_multiplier = energy
	mi.material_override = mat
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	mi.position = pos
	mi.rotation_degrees.y = yaw
	m.add_child(mi)


## A cone (mountains, volcanoes): visual only (pair it with a collider if karts can reach it).
func cone(r_bottom: float, r_top: float, h: float, pos: Vector3, c: Color) -> void:
	if Net.dedicated:
		return
	var mi := MeshInstance3D.new()
	var cm := CylinderMesh.new()
	cm.bottom_radius = r_bottom
	cm.top_radius = r_top
	cm.height = h
	cm.radial_segments = 24
	mi.mesh = cm
	mi.material_override = Build.mat(c)
	mi.position = pos + Vector3(0, h * 0.5, 0)
	m.add_child(mi)


## Glowing letters (neon signs): a Label3D with an emissive-looking colour, shaded off.
func neon(txt: String, pos: Vector3, yaw: float, c: Color, size := 64, px := 0.02) -> void:
	var l := Build.label(m, txt, pos, size, c, false)
	l.pixel_size = px
	l.outline_size = 8
	l.outline_modulate = c.darkened(0.6)
	l.shaded = false
	l.rotation_degrees.y = yaw


## A parked car (model + collider), facing yaw.
func parked(p: Vector2, yaw: float, rng: RandomNumberGenerator, force := false) -> bool:
	var kinds := ["car/sedan", "car/suv", "car/hatchback-sports", "car/van", "car/taxi", "car/truck"]
	var k: String = kinds[rng.randi() % kinds.size()]
	return solid_model(k, p, Vector3(0, 0, 4.4), Vector3(2.0, 1.5, 4.4), yaw, force)


## Walk both sides of every segment at `off` metres from the centre line, every `step` metres: fn(p, face, along)
## where face points back toward the road. (Skips the ring of a roundabout: segments shorter than step.)
func along_road(off: float, step: float, fn: Callable, start := 0.5) -> void:
	var n := wp.size()
	for i in n:
		var a: Vector2 = wp[i]
		var b: Vector2 = wp[(i + 1) % n]
		var L := a.distance_to(b)
		if L < step:
			continue
		var f := (b - a) / L
		var r := Vector2(-f.y, f.x)
		var k := step * start
		while k < L - 2.0:
			for side: float in [-1.0, 1.0]:
				fn.call(a + f * k + r * side * off, -r * side, f)
			k += step


## Houses along the streets (track.gd house(): model, hull collider, driveway, mailbox, maybe a tree).
func houses_along(rng: RandomNumberGenerator, step := 17.0, skip: Callable = Callable()) -> void:
	var fn := func(p: Vector2, face: Vector2, f: Vector2):
		if skip.is_valid() and skip.call(p):
			return
		if not spot_ok(p, 7.5):
			return
		claim(p, 7.5)
		house(p, face, p + face * 11.0, f, rng)
	along_road(W * 0.5 + 11.0, step, fn, 0.45)


## A spot on the course: [centre, direction] t of the way along segment i (boost pads: pads.append(pad_at(i, t))).
func pad_at(i: int, t: float) -> Array:
	var a: Vector2 = wp[i]
	var b: Vector2 = wp[(i + 1) % wp.size()]
	return [a.lerp(b, t), (b - a).normalized()]


## A low building block with a flat roof and a front sign board (shops, the school...): solid.
func shop(p: Vector2, face: Vector2, size: Vector3, wall: Color, roof: Color, sign_txt := "", sign_c := Color(0.95, 0.9, 0.7)) -> bool:
	var yaw := rad_to_deg(atan2(face.x, face.y))
	var rad := Vector2(size.x, size.z).length() * 0.5
	if not spot_ok(p, rad):
		return false
	claim(p, rad)
	Build.box(m, size, w3(p, size.y * 0.5), wall, Vector3(0, yaw, 0))
	Build.box(m, Vector3(size.x + 0.4, 0.3, size.z + 0.4), w3(p, size.y + 0.15), roof, Vector3(0, yaw, 0), false)
	var front := p + face * (size.z * 0.5 + 0.06)
	# windows and a door on the front
	var rt := Vector2(face.y, -face.x)
	var nw := int(size.x / 3.5)
	for k in nw:
		var wx := (k - (nw - 1) * 0.5) * 3.2
		Build.box(m, Vector3(1.8, 1.4, 0.08), w3(front + rt * wx, 1.7), Color(0.55, 0.75, 0.9), Vector3(0, yaw, 0), false)
	if sign_txt != "":
		var sp := front + face * 0.1
		Build.box(m, Vector3(minf(size.x - 1.0, 9.0), 1.1, 0.12), w3(sp, size.y - 0.8), sign_c, Vector3(0, yaw, 0), false)
		var l := Build.label(m, sign_txt, w3(sp + face * 0.08, size.y - 0.8), 44, Color(0.15, 0.1, 0.1), false)
		l.pixel_size = 0.012
		l.outline_size = 0
		l.rotation_degrees.y = yaw
	return true


## A painted sign on two posts, facing the road (track furniture: no collider beyond the posts).
func board_sign(p: Vector2, face: Vector2, txt: String, col := Color(0.95, 0.92, 0.7), ink := Color(0.15, 0.12, 0.1)) -> void:
	if not spot_ok(p, 1.2):
		return
	claim(p, 1.2)
	var yaw := rad_to_deg(atan2(face.x, face.y))
	var rt := Vector2(face.y, -face.x)
	for s: float in [-1.0, 1.0]:
		Build.box(m, Vector3(0.12, 2.0, 0.12), w3(p + rt * s * 1.1, 1.0), DARK_WOOD, Vector3(0, yaw, 0))
	Build.box(m, Vector3(2.8, 1.1, 0.08), w3(p, 2.1), col, Vector3(0, yaw, 0), false)
	for back in [false, true]:
		var l := Build.label(m, txt, w3(p + face * (-0.05 if back else 0.05), 2.1), 40, ink, false)
		l.pixel_size = 0.008
		l.outline_size = 0
		l.rotation_degrees.y = yaw + (180.0 if back else 0.0)


## Many copies of one small visual box in a single MultiMesh (paint lines, corn stalks...): xfs = [[Vector3 pos, yaw deg], ...].
func multi_box(xfs: Array, size: Vector3, color: Color) -> void:
	if Net.dedicated or xfs.is_empty():
		return
	var bm := BoxMesh.new()
	bm.size = size
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.mesh = bm
	mm.instance_count = xfs.size()
	for k in xfs.size():
		mm.set_instance_transform(k, Transform3D(Basis(Vector3.UP, deg_to_rad(float(xfs[k][1]))), xfs[k][0]))
	var mi := MultiMeshInstance3D.new()
	mi.multimesh = mm
	mi.material_override = Build.mat(color)
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF if size.y < 0.2 else GeometryInstance3D.SHADOW_CASTING_SETTING_ON
	m.add_child(mi)


## Sprinkle trees and shrubs over the empty ground (deterministic).
func scatter(rng: RandomNumberGenerator, n_trees: int, n_shrubs: int, area := Rect2()) -> void:
	var e := extent().grow(margin * 0.8) if area.size == Vector2.ZERO else area
	var tries := 0
	var got := 0
	while got < n_trees and tries < n_trees * 6:
		tries += 1
		var p := Vector2(rng.randf_range(e.position.x, e.end.x), rng.randf_range(e.position.y, e.end.y))
		if tree(p, rng):
			got += 1
	for k in n_shrubs:
		var p := Vector2(rng.randf_range(e.position.x, e.end.x), rng.randf_range(e.position.y, e.end.y))
		if float(road_dist(p)[0]) > W * 0.5 + 2.0 and spot_ok(p, 0.0):
			shrub(p, rng)


# ------------------------------------------------------------------ crossers (server)

## A frozen prop that slides from a (parked, off the road) to b (part-way across the road) and back:
## waits `wait` s at each end, takes `move` s each way. snd = a sound when it sets off.
func add_crosser(model: String, size: Vector3, a: Vector2, b: Vector2, yaw: float, wait := 3.0, move := 2.0, snd := "", t0 := 0.0, color := Color(0.6, 0.6, 0.6)) -> void:
	crossers.append({"prop": null, "a": a, "b": b, "yaw": yaw, "wait": wait, "move": move, "t": t0, "size": size,
		"model": model, "snd": snd, "color": color})


func spawn_crossers() -> void:
	for c in crossers:
		var d := {"size": c.size, "frozen": true, "nograb": true, "fragility": 0.0, "mass": 900.0, "name": "", "color": c.color}
		if str(c.model) != "":
			d["model"] = c.model
		c.prop = m.game.spawn("prop", Transform3D(Basis(Vector3.UP, deg_to_rad(c.yaw)), w3(c.a, c.size.y * 0.5 + 0.05)), d)


func tick_crossers(dt: float) -> void:
	for c in crossers:
		if c.prop == null or not is_instance_valid(c.prop):
			continue
		var before := float(c.t)
		c.t = float(c.t) + dt
		var cyc := 2.0 * (float(c.wait) + float(c.move))
		var t := fmod(float(c.t), cyc)
		var w: float = c.wait
		var mv: float = c.move
		var s := 0.0
		if t < w:
			s = 0.0
		elif t < w + mv:
			s = smoothstep(w, w + mv, t)
		elif t < 2.0 * w + mv:
			s = 1.0
		else:
			s = 1.0 - smoothstep(2.0 * w + mv, cyc, t)
		var p: Vector2 = (c.a as Vector2).lerp(c.b, s)
		c.prop.global_transform = Transform3D(Basis(Vector3.UP, deg_to_rad(c.yaw)), w3(p, c.size.y * 0.5 + 0.05))
		if c.snd != "" and fmod(before, cyc) < w and t >= w:
			m.snd(c.snd, c.prop.global_position, 1.0)


func crosser_obstacles() -> Array:
	var out: Array = []
	for c in crossers:
		if c.prop != null and is_instance_valid(c.prop):
			out.append([Vector2(c.prop.global_position.x, c.prop.global_position.z), maxf(c.size.x, c.size.z) * 0.6])
	return out


## Box rows stay clear of the crossers' paths.
func crosser_keep() -> Array:
	var out: Array = []
	for c in crossers:
		out.append([c.a, c.b])
	return out


func server_props() -> void:
	spawn_curb_props()
	spawn_crossers()


func tick(dt: float) -> void:
	tick_crossers(dt)


func obstacles() -> Array:
	return crosser_obstacles()


func keep_away() -> Array:
	return crosser_keep()
