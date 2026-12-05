extends "res://scripts/modes/kart/track.gd"
## MAPLE COURT: the classic. Elm St north past Dad's minivan backing out of his driveway, 240 degrees round the
## Maple Court cul-de-sac island, east down Hedge Row and over the Hendersons' hedge (ramp jump), south on Oak
## Avenue over the creek, west on Birch Lane, back over the creek to the line. Wide roads, fast and flowing.
## Backyard shortcut off Oak Ave: past the trampoline, over a footbridge with no railings, onto Birch Ln.

const CREEK_Z := Vector2(30.0, 38.0)
const RING_C := Vector2(8, -108)
const RING_R := 16.0
const TRAMPOLINE := Vector2(113, 8)
const RAMP_X := Vector2(84, 92)    # hedge jump ramp on Hedge Row (z = -100)
const HEDGE_X := 95.5
const BUSHES_RING := ["nature/flower_redA", "nature/plant_bush", "nature/flower_yellowA", "nature/plant_bushLarge"]

var van = null
var _van_t := 0.0


func define() -> void:
	id = "court"
	title = "MAPLE COURT"
	blurb = "Maple Court: round the cul-de-sac, over the Hendersons' hedge. Shortcut through the backyard."
	W = 11.0
	wp = [Vector2(0, 0), Vector2(0, -30), Vector2(0, -62)]
	for a in [250.0, 220.0, 190.0, 160.0, 130.0, 100.0, 70.0, 40.0, 10.0]:
		wp.append(RING_C + RING_R * Vector2(cos(deg_to_rad(a)), -sin(deg_to_rad(a))))
	wp += [Vector2(44, -100), Vector2(70, -100), Vector2(110, -100), Vector2(128, -88), Vector2(132, -60),
		Vector2(132, -30), Vector2(132, 0), Vector2(132, 26), Vector2(132, 46), Vector2(120, 60), Vector2(82, 62),
		Vector2(40, 62), Vector2(10, 58), Vector2(0, 42), Vector2(0, 20)]
	# 0 finish, 2 Elm St, 7 top of the cul-de-sac, 13 Hedge Row, 16 Oak Ave, 23 Birch Ln (after the shortcut rejoins), 25 creek
	cps = [0, 2, 7, 13, 16, 23, 25]
	box_rows = [[0, 1, 0.75], [12, 13, 0.6], [16, 17, 0.5], [22, 23, 0.55]]
	shortcuts = [{"name": "backyard", "pts": [Vector2(132, -6), Vector2(122, 2), Vector2(104, 14), Vector2(96, 22),
		Vector2(96, 46), Vector2(88, 56), Vector2(80, 62)], "w": 6.0, "from": 17, "to": 23, "speed": 1.0, "bot": 0.35, "respawn": 3}]
	# Seeded box rows pick 4 of these ([a, b, t, side of a shortcut mouth just ahead]; the first four are the classic rows)
	row_cands = [[0, 1, 0.75, 0], [12, 13, 0.6, 0], [16, 17, 0.5, 0], [22, 23, 0.55, 0], [17, 18, 0.55, 1], [19, 20, 0.5, 0]]
	curb_props = [[1, 0.3, 1.0], [1, 0.55, -1.0], [13, 0.2, 1.0], [17, 0.4, -1.0], [18, 0.6, 1.0], [22, 0.3, -1.0], [23, 0.7, 1.0]]
	fall_y = -1.6


## Box rows keep ROW_CLEAR from the hedge jump (ramp, lip, hedge) and Dad's van's path across Elm St.
func keep_away() -> Array:
	return [[Vector2(RAMP_X.x, -100), Vector2(HEDGE_X + 1.0, -100)], [Vector2(2, -44), Vector2(15, -44)]]


func in_creek(p: Vector2) -> bool:
	return p.y > CREEK_Z.x and p.y < CREEK_Z.y


func is_water(p: Vector2) -> bool:
	return in_creek(p)


func no_grass(p: Vector2) -> bool:
	return in_creek(p)


func _is_ring(i: int) -> bool:
	return i >= 3 and i < 11


func build_scene() -> void:
	# Lawns, with the creek cut between them
	Build.box(m, Vector3(300, 1, 200), Vector3(70, -0.5, CREEK_Z.x - 100.0), GRASS)
	Build.box(m, Vector3(300, 1, 80), Vector3(70, -0.5, CREEK_Z.y + 40.0), GRASS)
	Build.box(m, Vector3(300, 1, 10), Vector3(70, -4.5, (CREEK_Z.x + CREEK_Z.y) * 0.5), Color(0.35, 0.3, 0.22))
	Build.box(m, Vector3(300, 0.05, CREEK_Z.y - CREEK_Z.x), Vector3(70, -2.4, (CREEK_Z.x + CREEK_Z.y) * 0.5), Color(0.3, 0.55, 0.85, 0.8), Vector3.ZERO, false)
	build_flat_road(ASPHALT, true, _is_ring)
	build_flat_path(shortcuts[0], Color(0.55, 0.5, 0.36), in_creek)
	_build_bridges()
	_build_ring()
	_build_hedge_jump()
	_build_backyard()
	_build_houses()
	# Bleachers for the neighbours
	for side: float in [-1.0, 1.0]:
		for k in 3:
			Build.box(m, Vector3(1.2, 0.5 + k * 0.5, 12), Vector3(side * (W * 0.5 + 3.5 + k * 1.2), 0.25 + k * 0.25, 10), Color(0.7, 0.72, 0.78))


func _build_bridges() -> void:
	var cz := (CREEK_Z.x + CREEK_Z.y) * 0.5
	var span := CREEK_Z.y - CREEK_Z.x + 3.0
	for x in [0.0, 132.0]:
		Build.box(m, Vector3(W, 0.5, span), Vector3(x, -0.25, cz), CONCRETE)
		Build.box(m, Vector3(W - 0.4, 0.03, span), Vector3(x, 0.02, cz), ASPHALT, Vector3.ZERO, false)
		for side: float in [-1.0, 1.0]:
			Build.box(m, Vector3(0.4, 0.7, span), Vector3(x + side * (W * 0.5 + 0.2), 0.35, cz), Color(0.85, 0.85, 0.82))
		Build.box(m, Vector3(3, 4, 0.8), Vector3(x, -2.0, cz), CONCRETE.darkened(0.2))
	# The footbridge on the shortcut: a few planks and no railings
	Build.box(m, Vector3(3.2, 0.3, span), Vector3(96, -0.15, cz), WOOD)
	for k in 8:
		Build.box(m, Vector3(3.2, 0.03, 0.12), Vector3(96, 0.02, CREEK_Z.x - 1.2 + k * 1.4), DARK_WOOD, Vector3.ZERO, false)
	Build.hint(m, "FOOTBRIDGE\nno karts (please)", Vector3(99.5, 2.2, CREEK_Z.x - 3.0), 36, Color(0.9, 0.9, 1), 35.0)


func _build_ring() -> void:
	var c := w3(RING_C)
	Build.cyl(m, RING_R + W * 0.5, 0.04, c + Vector3(0, 0.026, 0), ASPHALT, Vector3.ZERO, false)
	Build.cyl(m, RING_R - W * 0.5 - 0.6, 0.6, c + Vector3(0, 0.3, 0), Color(0.85, 0.82, 0.75))
	Build.cyl(m, RING_R - W * 0.5 - 1.0, 0.1, c + Vector3(0, 0.62, 0), GRASS.lightened(0.1), Vector3.ZERO, false)
	Build.cyl(m, 1.6, 1.2, c + Vector3(0, 1.2, 0), Color(0.8, 0.8, 0.82))
	Build.cyl(m, 1.3, 0.05, c + Vector3(0, 1.82, 0), Color(0.4, 0.7, 1.0, 0.85), Vector3.ZERO, false)
	Build.model(m, "nature/tree_oak", c + Vector3(5, 0.6, 3), Vector3(0, 7, 0), 20.0)
	Build.model(m, "nature/tree_fat", c + Vector3(-5, 0.6, -2), Vector3(0, 6, 0), 70.0)
	for k in 6:
		var a := k * TAU / 6.0
		Build.model(m, BUSHES_RING[k % BUSHES_RING.size()], c + Vector3(cos(a) * 7.5, 0.6, sin(a) * 7.5), Vector3(0, 1.0, 0), k * 50.0)
	Build.hint(m, "MAPLE COURT\n(cul-de-sac)", c + Vector3(0, 4.0, 0), 64, Color(1, 1, 0.7), 35.0)


func _build_hedge_jump() -> void:
	var z := -100.0
	var len := RAMP_X.y - RAMP_X.x
	Build.ramp(m, W, len, 1.5, Vector3((RAMP_X.x + RAMP_X.y) * 0.5, 0.7, z), -90.0, Color(0.72, 0.5, 0.3))
	Build.box(m, Vector3(0.2, 1.5, W), Vector3(RAMP_X.y, 0.75, z), DARK_WOOD)
	# The hedge: knee-high to hit, bigger to look at
	Build.collider(m, Vector3(2.0, 0.9, W + 6), Vector3(HEDGE_X, 0.45, z))
	if not Net.dedicated:
		var placed := 0
		for k in 7:
			if Build.model(m, "platformer/hedge", Vector3(HEDGE_X, 0, z - (W + 4) * 0.5 + 1.0 + k * (W + 4) / 7.0), Vector3(2.2, 1.6, 2.4), 0.0, true) != null:
				placed += 1
		if placed == 0:
			Build.box(m, Vector3(2.0, 1.6, W + 6), Vector3(HEDGE_X, 0.8, z), Color(0.2, 0.45, 0.2), Vector3.ZERO, false)
	Build.hint(m, "THE HENDERSONS' HEDGE\nPLEASE DO NOT JUMP", Vector3(HEDGE_X + 1.0, 3.6, z), 56, Color(0.7, 1, 0.6), 35.0)


func _build_backyard() -> void:
	var t := w3(TRAMPOLINE)
	Build.cyl(m, 2.0, 0.3, t + Vector3(0, 0.15, 0), Color(0.2, 0.4, 0.9))
	Build.cyl(m, 1.75, 0.05, t + Vector3(0, 0.32, 0), Color(0.08, 0.08, 0.1), Vector3.ZERO, false)
	Build.hint(m, "BOING", t + Vector3(0, 2.0, 0), 48, Color(0.6, 0.8, 1), 35.0)
	Build.hint(m, "PRIVATE PROPERTY", Vector3(127, 2.6, -9), 44, Color(1, 0.7, 0.5), 35.0)
	var pts: Array = shortcuts[0].pts
	for i in [1, 2]:
		var a: Vector2 = pts[i]
		var b: Vector2 = pts[i + 1]
		var d := (b - a).normalized()
		var r := Vector2(-d.y, d.x)
		for side: float in [-1.0, 1.0]:
			var o: Vector2 = r * side * (shortcuts[0].w * 0.5 + 0.6)
			Build.fence_line(m, w3(a + o + d * 2.0), w3(b + o - d * 2.0))
	Build.box(m, Vector3(1.6, 0.05, 1.6), Vector3(108, 0.03, 4), Color(0.4, 0.7, 1.0), Vector3.ZERO, false)  # kiddie pool
	Build.cyl(m, 1.0, 0.3, Vector3(117, 0.15, 13), Color(0.3, 0.65, 0.95))


## Houses along both sides of every street, facing the road. Deterministic (seeded) so every peer builds the same colliders.
func _build_houses() -> void:
	var rng := RandomNumberGenerator.new()
	rng.seed = 4242
	var placed: Array = []
	var n := wp.size()
	for i in n:
		var a: Vector2 = wp[i]
		var b: Vector2 = wp[(i + 1) % n]
		var d := b - a
		var L := d.length()
		var f := d / L
		var r := Vector2(-f.y, f.x)
		var k := 7.0
		while k < L - 4.0:
			for side: float in [-1.0, 1.0]:
				var out := r * side
				if _is_ring(i) and out.dot(a + f * k - RING_C) < 0.0:
					continue   # don't build inside the island
				var pos: Vector2 = a + f * k + out * (W * 0.5 + 11.0)
				if not _house_ok(pos, placed):
					continue
				placed.append(pos)
				house(pos, -out, a + f * k + out * (W * 0.5), f, rng)
			k += 17.0
	for ang in [205.0, 160.0, 115.0, 70.0, 30.0, 300.0]:
		var o := Vector2(cos(deg_to_rad(ang)), -sin(deg_to_rad(ang)))
		var pos: Vector2 = RING_C + o * (RING_R + W * 0.5 + 11.0)
		if _house_ok(pos, placed):
			placed.append(pos)
			house(pos, -o, RING_C + o * (RING_R + W * 0.5), Vector2(-o.y, o.x), rng)
	# Dad's driveway (the minivan backs out of it)
	Build.box(m, Vector3(14.0, 0.03, 3.4), Vector3(12.5, 0.02, -44), Color(0.7, 0.7, 0.68), Vector3.ZERO, false)


func _house_ok(pos: Vector2, placed: Array) -> bool:
	if road_dist(pos)[0] < W * 0.5 + 9.0 or shortcut_dist(pos)[0] < 9.5:
		return false
	if pos.y > CREEK_Z.x - 7.0 and pos.y < CREEK_Z.y + 7.0:
		return false
	if pos.distance_to(TRAMPOLINE) < 8.0 or pos.distance_to(Vector2(0, 10)) < 16.0 or pos.distance_to(Vector2(16, -44)) < 10.0:
		return false
	for q in placed:
		if pos.distance_to(q) < 14.0:
			return false
	return true


# ------------------------------------------------------------------ server

func server_props() -> void:
	spawn_curb_props()
	for k in 6:
		var a := deg_to_rad(250.0 - k * 40.0)
		var p := RING_C + Vector2(cos(a), -sin(a)) * (RING_R - W * 0.5 + 0.9)
		m.game.spawn("prop", w3(p, 0.4), {"shape": "cyl", "radius": 0.2, "height": 0.7, "mass": 2.0, "fragility": 0.0,
			"color": Color(1, 0.45, 0.1), "model": "car/cone", "name": ""})
	van = m.game.spawn("prop", Transform3D(Basis(Vector3.UP, PI * 0.5), Vector3(14, 0.8, -44)), {"size": Vector3(1.9, 1.5, 4.3),
		"frozen": true, "nograb": true, "fragility": 0.0, "mass": 900.0, "model": "car/van", "model_yaw": 180.0, "name": "",
		"hull": true, "hull_opts": {"slice": 1.0, "band": 0.5, "floor": 0.35}})   # (its own shape: the old box ran up to the roof over the hood)


## Dad backs out across Elm St (beep beep beep), waits, pulls back in. Repeat forever.
func tick(dt: float) -> void:
	if van == null or not is_instance_valid(van):
		return
	_van_t += dt
	var cyc := fmod(_van_t, 9.0)
	var s := 0.0
	if cyc < 3.0:
		s = 0.0
	elif cyc < 5.0:
		s = smoothstep(3.0, 5.0, cyc)
	elif cyc < 6.5:
		s = 1.0
	else:
		s = 1.0 - smoothstep(6.5, 8.5, cyc)
	van.global_transform = Transform3D(Basis(Vector3.UP, PI * 0.5), Vector3(lerpf(14.0, 3.2, s), 0.8, -44))
	if cyc > 3.0 and cyc < 3.0 + dt:
		m.snd("kart_beepback", van.global_position, 1.0)


func obstacles() -> Array:
	if van == null or not is_instance_valid(van):
		return []
	return [[Vector2(van.global_position.x, van.global_position.z), 2.6]]


func on_kart(r: Dictionary, pos: Vector2) -> void:
	var v = r.kart
	if pos.distance_to(TRAMPOLINE) < 2.0 and v.global_position.y < 1.2 and v.linear_velocity.y < 1.0:
		v.linear_velocity = Vector3(v.linear_velocity.x, 9.0, v.linear_velocity.z)
		m.game.fx("poof", v.global_position, 0.8)
		m.snd("jump", v.global_position, 1.4, 0.6)
