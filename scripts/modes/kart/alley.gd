extends "res://scripts/modes/kart/track.gd"
## BACK ALLEY 500: behind the houses. Narrow fenced alleys, nine right-angle corners (drift every one), a chicane
## and a side alley, garbage day in full swing.
## Shortcuts: through the Kowalskis' garage (the doors open and shut on their own; time it) and along the
## Nguyens' pool deck (cuts the chicane; don't fall in the pool).

const WALL_H := 1.9
const POOL_LO := Vector2(95.2, -40.0)
const POOL_HI := Vector2(102.0, -12.0)
const POOL_Y := -0.6
const GARAGE_C := Vector2(34, -94)
const GARAGE_DIR := Vector2(0.5547, -0.8321)   # (30,-88) -> (38,-100)
const TRUCK := Vector2(93.6, -86.0)

var doors: Array = []     # [prop, closed position]
var _door_t := 0.0
var _door_open := true
var _door_up := 1.0
var truck = null


func define() -> void:
	id = "alley"
	title = "BACK ALLEY 500"
	blurb = "Back Alley 500: tight corners behind the houses. Time the garage doors; mind the pool."
	W = 8.0
	wp = [Vector2(0, 0), Vector2(0, -40), Vector2(0, -76), Vector2(46, -76), Vector2(46, -112), Vector2(96, -112),
		Vector2(96, -52), Vector2(82, -40), Vector2(82, -14), Vector2(96, -2), Vector2(96, 34), Vector2(64, 34),
		Vector2(64, 60), Vector2(28, 60), Vector2(28, 34), Vector2(0, 34)]
	# 0 finish, 2 first corner, 4 top of the zigzag, 6 Garbage Day Alley, 9 after the chicane, 11 side alley, 13 last corners
	cps = [0, 2, 4, 6, 9, 11, 13]
	box_rows = [[0, 1, 0.6], [4, 5, 0.45], [9, 10, 0.5], [12, 13, 0.5]]
	box_n = 3
	shortcuts = [
		{"name": "garage", "pts": [Vector2(26, -76), Vector2(30, -88), Vector2(38, -100), Vector2(44, -106)], "w": 4.6,
			"from": 2, "to": 4, "speed": 1.0, "bot": 0.3, "respawn": 0},
		{"name": "pool", "pts": [Vector2(95.5, -47), Vector2(92.6, -38), Vector2(92.6, -14), Vector2(95.5, -6)], "w": 4.0,
			"from": 6, "to": 9, "speed": 1.0, "bot": 0.3, "respawn": 0},
	]
	row_cands = [[0, 1, 0.6, 0], [4, 5, 0.45, 0], [9, 10, 0.5, 0], [12, 13, 0.5, 0], [2, 3, 0.3, -1], [1, 2, 0.5, 0], [10, 11, 0.5, 0]]
	curb_props = [[1, 0.25, 1.0], [1, 0.7, -1.0], [3, 0.5, 1.0], [5, 0.2, -1.0], [5, 0.6, 1.0], [8, 0.5, -1.0],
		[10, 0.3, 1.0], [10, 0.8, -1.0], [11, 0.6, 1.0], [13, 0.4, -1.0], [15, 0.5, 1.0]]
	fall_y = -1.1
	offroad = 0.55


func in_pool(p: Vector2) -> bool:
	return p.x > POOL_LO.x and p.x < POOL_HI.x and p.y > POOL_LO.y and p.y < POOL_HI.y


func is_water(p: Vector2) -> bool:
	return in_pool(p)


func no_grass(p: Vector2) -> bool:
	return in_pool(p)


# ------------------------------------------------------------------ building

func build_scene() -> void:
	_build_floor()
	build_flat_road(Color(0.42, 0.42, 0.43), false)
	# a drain line down the middle of every alley
	var n := wp.size()
	for i in n:
		var a: Vector2 = wp[i]
		var b: Vector2 = wp[(i + 1) % n]
		Build.box(m, Vector3(0.5, 0.02, a.distance_to(b)), w3((a + b) * 0.5, 0.06), Color(0.32, 0.32, 0.34), Vector3(0, rad_to_deg(yaw_of(b - a)), 0), false)
	build_flat_path(shortcuts[0], Color(0.62, 0.6, 0.56))
	build_flat_path(shortcuts[1], Color(0.85, 0.8, 0.7), in_pool)
	_build_walls()
	_build_garage()
	_build_pool()
	_build_yards()
	Build.hint(m, "GARBAGE DAY ALLEY", Vector3(96, 3.6, -100), 56, Color(0.8, 1, 0.6), 35.0)


func _build_floor() -> void:
	# Lawns everywhere, with a hole for the pool
	var lo := Vector2(-80, -170)
	var hi := Vector2(180, 110)
	var g := GRASS
	Build.box(m, Vector3(POOL_LO.x - lo.x, 1, hi.y - lo.y), Vector3((lo.x + POOL_LO.x) * 0.5, -0.5, (lo.y + hi.y) * 0.5), g)
	Build.box(m, Vector3(hi.x - POOL_HI.x, 1, hi.y - lo.y), Vector3((POOL_HI.x + hi.x) * 0.5, -0.5, (lo.y + hi.y) * 0.5), g)
	Build.box(m, Vector3(POOL_HI.x - POOL_LO.x, 1, POOL_LO.y - lo.y), Vector3((POOL_LO.x + POOL_HI.x) * 0.5, -0.5, (lo.y + POOL_LO.y) * 0.5), g)
	Build.box(m, Vector3(POOL_HI.x - POOL_LO.x, 1, hi.y - POOL_HI.y), Vector3((POOL_LO.x + POOL_HI.x) * 0.5, -0.5, (POOL_HI.y + hi.y) * 0.5), g)


## Fences and walls along both sides of every alley (mitred at the corners), with gaps where the shortcuts leave.
func _build_walls() -> void:
	var n := wp.size()
	var off := W * 0.5 + 0.3
	var looks := [[Color(0.6, 0.45, 0.3), 1.0], [Color(0.62, 0.32, 0.25), 1.15], [Color(0.85, 0.85, 0.82), 0.9], [Color(0.5, 0.36, 0.24), 1.0]]
	for side: float in [-1.0, 1.0]:
		var pts: Array = []
		for i in n:
			var a: Vector2 = wp[(i - 1 + n) % n]
			var b: Vector2 = wp[i]
			var c: Vector2 = wp[(i + 1) % n]
			var n0 := Vector2(-(b - a).normalized().y, (b - a).normalized().x)
			var n1 := Vector2(-(c - b).normalized().y, (c - b).normalized().x)
			var mi := (n0 + n1).normalized()
			pts.append(b + mi * side * off / maxf(mi.dot(n0), 0.4))
		for i in n:
			var a: Vector2 = pts[i]
			var b: Vector2 = pts[(i + 1) % n]
			var lk: Array = looks[(i * 2 + (1 if side > 0 else 0)) % looks.size()]
			_wall_run(a, b, lk[0], WALL_H * lk[1])


## One straight run of wall, in 2 m pieces, skipping pieces where a shortcut passes (and the start gate).
func _wall_run(a: Vector2, b: Vector2, col: Color, hgt: float) -> void:
	var L := a.distance_to(b)
	var k := maxi(1, int(ceil(L / 2.0)))
	var d := (b - a) / L
	var yaw := rad_to_deg(yaw_of(d))
	var i := 0
	while i < k:
		# merge consecutive kept pieces into one box
		var j := i
		while j < k and _keep_piece(a.lerp(b, (j + 0.5) / k)):
			j += 1
		if j > i:
			var p0 := a.lerp(b, float(i) / k)
			var p1 := a.lerp(b, float(j) / k)
			Build.box(m, Vector3(0.3, hgt, p0.distance_to(p1) + 0.3), w3((p0 + p1) * 0.5, hgt * 0.5), col, Vector3(0, yaw, 0))
			# a cap rail on top (fence look)
			Build.box(m, Vector3(0.42, 0.08, p0.distance_to(p1) + 0.3), w3((p0 + p1) * 0.5, hgt + 0.04), col.darkened(0.25), Vector3(0, yaw, 0), false)
			i = j
		else:
			i += 1


func _keep_piece(p: Vector2) -> bool:
	for sc in shortcuts:
		var pts: Array = sc.pts
		for q in pts.size() - 1:
			if seg(p, pts[q], pts[q + 1])[0] < sc.w * 0.5 + 0.9:
				return false
	return true


func _build_garage() -> void:
	var c := GARAGE_C
	var f := GARAGE_DIR
	var r := Vector2(-f.y, f.x)
	var yaw := rad_to_deg(yaw_of(f))
	var L := 9.0
	for side: float in [-1.0, 1.0]:
		Build.box(m, Vector3(0.35, 3.0, L), w3(c + r * side * 2.9, 1.5), Color(0.8, 0.78, 0.72), Vector3(0, yaw, 0))
	Build.box(m, Vector3(6.4, 0.3, L + 0.6), w3(c, 3.15), Color(0.45, 0.3, 0.25), Vector3(0, yaw, 0))
	# door frames
	for end: float in [-1.0, 1.0]:
		Build.box(m, Vector3(6.2, 0.4, 0.4), w3(c + f * end * L * 0.5, 2.8), Color(0.9, 0.9, 0.88), Vector3(0, yaw, 0), false)
	Build.box(m, Vector3(5.4, 0.03, L), w3(c, 0.04), Color(0.55, 0.55, 0.56), Vector3(0, yaw, 0), false)
	Build.hint(m, "THE KOWALSKIS' GARAGE", w3(c - f * 7.0 + r * 5.0, 3.8), 44, Color(1, 0.8, 0.5), 35.0)
	# junk along the inside walls (visual)
	Build.model(m, "furniture/washer", w3(c + r * 2.2 + f * 2.0), Vector3(0.9, 0, 0), yaw + 90.0)
	Build.model(m, "survival/barrel", w3(c - r * 2.2 - f * 1.5), Vector3(0, 1.0, 0), 0.0)


func _build_pool() -> void:
	var cx := (POOL_LO.x + POOL_HI.x) * 0.5
	var cz := (POOL_LO.y + POOL_HI.y) * 0.5
	var sx := POOL_HI.x - POOL_LO.x
	var sz := POOL_HI.y - POOL_LO.y
	Build.box(m, Vector3(sx, 0.4, sz), Vector3(cx, -2.6, cz), Color(0.55, 0.75, 0.85))
	for side: float in [-1.0, 1.0]:
		Build.box(m, Vector3(0.2, 2.6, sz), Vector3(cx + side * sx * 0.5, -1.3, cz), Color(0.5, 0.75, 0.9), Vector3.ZERO, false)
		Build.box(m, Vector3(sx, 2.6, 0.2), Vector3(cx, -1.3, cz + side * sz * 0.5), Color(0.5, 0.75, 0.9), Vector3.ZERO, false)
	Build.box(m, Vector3(sx, 0.05, sz), Vector3(cx, POOL_Y, cz), Color(0.25, 0.6, 0.95, 0.75), Vector3.ZERO, false)
	# white coping round the edge
	Build.box(m, Vector3(0.4, 0.06, sz + 0.8), Vector3(POOL_LO.x - 0.2, 0.03, cz), WHITE, Vector3.ZERO, false)
	Build.box(m, Vector3(0.4, 0.06, sz + 0.8), Vector3(POOL_HI.x + 0.2, 0.03, cz), WHITE, Vector3.ZERO, false)
	# a hedge keeps the deck narrow on the other side
	Build.collider(m, Vector3(1.0, 1.2, 26.0), Vector3(89.8, 0.6, -26.0))
	if not Net.dedicated:
		var placed := 0
		for k in 6:
			if Build.model(m, "platformer/hedge", Vector3(89.8, 0, -37.0 + k * 4.4), Vector3(1.2, 1.3, 4.6), 0.0, true) != null:
				placed += 1
		if placed == 0:
			Build.box(m, Vector3(1.0, 1.2, 26.0), Vector3(89.8, 0.6, -26.0), Color(0.2, 0.45, 0.2), Vector3.ZERO, false)
	# the far fence of the yard
	Build.box(m, Vector3(0.3, WALL_H, 48.0), Vector3(105.5, WALL_H * 0.5, -26.0), Color(0.6, 0.45, 0.3))
	Build.model(m, "furniture/loungeChair", Vector3(103.5, 0, -30), Vector3(0.8, 0, 0), 90.0)
	Build.model(m, "furniture/loungeChair", Vector3(103.5, 0, -22), Vector3(0.8, 0, 0), 90.0)
	Build.hint(m, "THE NGUYENS' POOL\nNO RUNNING (OR KARTS)", Vector3(99, 2.8, -44), 44, Color(0.6, 0.9, 1), 35.0)


## Houses backing onto the alleys, sheds, clotheslines, trees.
func _build_yards() -> void:
	var rng := RandomNumberGenerator.new()
	rng.seed = 5150
	var placed: Array = []
	var n := wp.size()
	for i in n:
		var a: Vector2 = wp[i]
		var b: Vector2 = wp[(i + 1) % n]
		var d := b - a
		var L := d.length()
		var f := d / L
		var r := Vector2(-f.y, f.x)
		var k := 8.0
		while k < L - 6.0:
			for side: float in [-1.0, 1.0]:
				var out := r * side
				var pos: Vector2 = a + f * k + out * (W * 0.5 + 12.0)
				if not _yard_ok(pos, placed):
					continue
				placed.append(pos)
				# the house faces away from the alley; its back yard (and shed) is on our side
				house(pos, out, pos, f, rng, false)
				var shed := pos - out * 6.5 + f * (rng.randf_range(-3.0, 3.0))
				if rng.randf() < 0.5 and road_dist(shed)[0] > W * 0.5 + 2.5 and shortcut_dist(shed)[0] > 4.0:
					Build.box(m, Vector3(2.4, 2.2, 2.0), w3(shed, 1.1), [Color(0.75, 0.3, 0.25), Color(0.4, 0.55, 0.7), Color(0.85, 0.8, 0.6)][rng.randi() % 3], Vector3(0, rad_to_deg(yaw_of(f)), 0))
				elif road_dist(shed)[0] > W * 0.5 + 1.5:
					# a clothesline with the washing out
					var p0 := shed - f * 2.5
					var p1 := shed + f * 2.5
					Build.box(m, Vector3(0.08, 2.0, 0.08), w3(p0, 1.0), DARK_WOOD, Vector3.ZERO, false)
					Build.box(m, Vector3(0.08, 2.0, 0.08), w3(p1, 1.0), DARK_WOOD, Vector3.ZERO, false)
					Build.box(m, Vector3(0.02, 0.02, 5.0), w3(shed, 1.9), WHITE, Vector3(0, rad_to_deg(yaw_of(f)), 0), false)
					for q in 4:
						var cp := p0.lerp(p1, (q + 0.6) / 4.6)
						Build.box(m, Vector3(0.05, 0.7, 0.8), w3(cp, 1.5), Color.from_hsv(rng.randf(), 0.5, 0.95), Vector3(0, rad_to_deg(yaw_of(f)), 0), false)
			k += 16.0


func _yard_ok(pos: Vector2, placed: Array) -> bool:
	if road_dist(pos)[0] < W * 0.5 + 10.0 or shortcut_dist(pos)[0] < 9.0:
		return false
	if pos.x > POOL_LO.x - 12.0 and pos.x < POOL_HI.x + 8.0 and pos.y > POOL_LO.y - 8.0 and pos.y < POOL_HI.y + 8.0:
		return false
	if pos.distance_to(GARAGE_C) < 12.0 or pos.distance_to(Vector2(0, 14)) < 12.0:
		return false
	for q in placed:
		if pos.distance_to(q) < 14.0:
			return false
	return true


# ------------------------------------------------------------------ server

func server_props() -> void:
	spawn_curb_props()
	# The garage doors (closed position: across each end)
	for end: float in [-1.0, 1.0]:
		var p := GARAGE_C + GARAGE_DIR * end * 4.3
		var xf := Transform3D(Basis(Vector3.UP, yaw_of(GARAGE_DIR)), w3(p, 1.3))
		var dr = m.game.spawn("prop", xf, {"size": Vector3(5.4, 2.6, 0.2), "frozen": true, "nograb": true, "fragility": 0.0,
			"mass": 200.0, "color": Color(0.92, 0.92, 0.9), "name": ""})
		doors.append([dr, xf])
	# Garbage day: the truck parked half across the long alley
	truck = m.game.spawn("prop", Transform3D(Basis(), w3(TRUCK, 1.4)), {"size": Vector3(2.4, 2.8, 6.4), "frozen": true,
		"nograb": true, "fragility": 0.0, "mass": 2000.0, "model": "car/garbage-truck", "model_yaw": 0.0, "name": "",
		"hull": true, "hull_opts": {"slice": 1.0, "band": 0.5, "floor": 0.35}})   # (its own shape: the box ran a metre over the cab)
	# Bins out for collection all along the alleys
	for k in 6:
		var a: Vector2 = wp[5]
		var b: Vector2 = wp[6]
		var p := a.lerp(b, 0.5 + k * 0.06) + Vector2(1.0, 0) * (W * 0.5 - 0.7)
		m.game.spawn("prop", w3(p, 0.5), {"shape": "cyl", "radius": 0.35, "height": 0.95, "mass": 8.0, "fragility": 0.0,
			"color": Color(0.25, 0.35, 0.6), "model": "furniture/trashcan", "name": ""})


## Garage doors: open 4 s, shut 2.5 s, on a loop (they rise and fall over half a second).
func tick(dt: float) -> void:
	_door_t += dt
	var cyc := fmod(_door_t, 6.5)
	var up := 1.0
	if cyc > 4.0:
		up = 1.0 - smoothstep(4.0, 4.5, cyc)
		if cyc > 6.0:
			up = smoothstep(6.0, 6.5, cyc)
	_door_up = up
	var open := cyc < 4.25 or cyc > 6.25
	if open != _door_open:
		_door_open = open
		m.snd("kart_door", w3(GARAGE_C, 1.5), 1.0, 0.9 if open else 0.7)
	for d in doors:
		if is_instance_valid(d[0]):
			var xf: Transform3D = d[1]
			d[0].global_transform = Transform3D(xf.basis, xf.origin + Vector3.UP * up * 2.7)


## CPUs wait at the garage while its doors are down (or about to come down) instead of ramming them.
func bot_hold(p: Vector2) -> bool:
	var cyc := fmod(_door_t, 6.5)
	if _door_up > 0.95 and cyc < 3.4:
		return false
	var rel := p - GARAGE_C
	var along := rel.dot(GARAGE_DIR)
	var lat := absf(rel.dot(Vector2(-GARAGE_DIR.y, GARAGE_DIR.x)))
	if lat > 4.0:
		return false
	return (along < -4.6 and along > -11.0) or (along > -4.0 and along < 3.6 and _door_up < 0.95)


## Box rows keep ROW_CLEAR from the garbage truck, the bins down Garbage Day Alley and the garage doors.
func keep_away() -> Array:
	return [[TRUCK, TRUCK], [(wp[5] as Vector2).lerp(wp[6], 0.5), (wp[5] as Vector2).lerp(wp[6], 0.8)],
		[GARAGE_C - GARAGE_DIR * 4.3, GARAGE_C + GARAGE_DIR * 4.3]]


func obstacles() -> Array:
	return [[TRUCK, 3.4]]
