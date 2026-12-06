extends "res://scripts/modes/kart/kit.gd"
## GIZMO WORKS: the toy factory floor, roof off. Up aisle A, hairpin round the press, down aisle B between the
## conveyor lines, round the robot arms, up aisle C (a forklift pulls out across it), the long run past the
## furnace and back along the loading docks. Wide aisles; off them it's the factory floor (slower, never grass).

const FLOOR := Color(0.45, 0.46, 0.48)
const STEEL := Color(0.5, 0.53, 0.58)
const HAZARD := Color(0.95, 0.75, 0.1)
const MACHINE := [Color(0.85, 0.35, 0.2), Color(0.25, 0.5, 0.8), Color(0.3, 0.65, 0.4), Color(0.75, 0.75, 0.78)]


func define() -> void:
	id = "factory"
	title = "GIZMO WORKS"
	blurb = "Gizmo Works: hairpins round the factory floor. Watch for the forklift."
	W = 13.0
	wp = [Vector2(0, 0), Vector2(0, -45), Vector2(0, -84), Vector2(6, -98), Vector2(22, -104), Vector2(38, -98),
		Vector2(44, -84), Vector2(44, -40), Vector2(50, -26), Vector2(66, -20), Vector2(82, -26), Vector2(88, -40),
		Vector2(88, -84), Vector2(94, -98), Vector2(110, -104), Vector2(126, -98), Vector2(132, -84), Vector2(132, 36),
		Vector2(126, 52), Vector2(110, 58), Vector2(22, 58), Vector2(6, 54), Vector2(0, 40)]
	# 0 finish, 4 the press, 7 aisle B, 9 the robots, 12 aisle C, 14 second hairpin, 17 furnace side, 20 docks
	cps = [0, 4, 7, 9, 12, 14, 17, 20]
	pads = [pad_at(1, 0.5), pad_at(7, 0.3), pad_at(17, 0.35)]
	box_rows = [[2, 3, 0.1], [6, 7, 0.6], [11, 12, 0.25], [19, 20, 0.5]]
	row_cands = [[2, 3, 0.1, 0], [6, 7, 0.6, 0], [11, 12, 0.25, 0], [19, 20, 0.5, 0], [16, 17, 0.7, 0], [16, 17, 0.15, 0],
		[19, 20, 0.2, 0], [0, 1, 0.75, 0]]
	curb_props = [[1, 0.3, 1.0], [6, 0.2, -1.0], [11, 0.5, 1.0], [16, 0.5, -1.0], [16, 0.85, 1.0], [19, 0.7, -1.0]]
	offroad = 0.72
	ground_c = FLOOR
	add_crosser("", Vector3(1.6, 2.2, 3.2), Vector2(100, -62), Vector2(92.0, -62), 90.0, 3.0, 2.5, "kart_beepback", 0.0, HAZARD)
	look = {"horizon": Color(0.85, 0.78, 0.68), "haze": Color(1.0, 0.8, 0.55), "fog": Color(0.75, 0.7, 0.62),
		"fog_begin": 40.0, "fog_end": 220.0, "clouds": 0.55, "sun_color": Color(1.0, 0.86, 0.68)}


func build_scene() -> void:
	build_ground()
	build_flat_road(Color(0.3, 0.31, 0.33))
	_floor_paint()
	var rng := RandomNumberGenerator.new()
	rng.seed = 7301
	_islands(rng)
	_outside(rng)
	along_road(W * 0.5 + 4.0, 26.0, func(p: Vector2, face: Vector2, _f: Vector2): lamp(p, face))


## Yellow-black hazard lines along every aisle edge and walkway stripes over the floor (visual).
func _floor_paint() -> void:
	var xfs: Array = []
	for i in wp.size():
		var a: Vector2 = wp[i]
		var b: Vector2 = wp[(i + 1) % wp.size()]
		var d := (b - a)
		var L := d.length()
		var f := d / L
		var r := Vector2(-f.y, f.x)
		var k := 1.0
		while k < L - 1.0:
			for side: float in [-1.0, 1.0]:
				xfs.append([w3(a + f * k + r * side * (W * 0.5 + 0.4), 0.05), rad_to_deg(yaw_of(f)) + 35.0])
			k += 1.6
	multi_box(xfs, Vector3(0.25, 0.02, 0.9), HAZARD)


## Machines in the islands between the aisles: presses, conveyor lines with boxes on them, robot arms.
func _islands(rng: RandomNumberGenerator) -> void:
	# the press at the top of aisle A's hairpin and the robot arms in the B/C hairpin
	if block(Vector2(22, -86), Vector3(8, 9, 6), MACHINE[0], 0.0):
		Build.box(m, Vector3(6, 1.0, 4), Vector3(22, 6.0, -86), STEEL, Vector3.ZERO, false)
		glow(Vector3(0.3, 0.3, 0.1), Vector3(22, 8.0, -82.95), Color(1, 0.2, 0.1))
	for x: float in [60.0, 72.0]:
		if block(Vector2(x, -44), Vector3(2.4, 1.2, 2.4), STEEL):
			Build.box(m, Vector3(0.6, 4.0, 0.6), Vector3(x, 3.2, -44), HAZARD, Vector3(0, 0, 18), false)
			Build.box(m, Vector3(0.5, 0.5, 3.0), Vector3(x + 0.6, 5.0, -45.2), HAZARD, Vector3(30, 0, 0), false)
	# conveyor lines down the islands (solid belts, boxes riding them)
	for x0: float in [22.0, 66.0, 110.0]:
		var z0 := -76.0
		var z1 := -34.0 if x0 != 110.0 else 36.0
		if x0 == 66.0:
			z1 = -54.0
		var L := z1 - z0
		var c := Vector2(x0, (z0 + z1) * 0.5)
		if not spot_ok(c + Vector2(0, -L * 0.5 + 1.5), 1.6) or not spot_ok(c + Vector2(0, L * 0.5 - 1.5), 1.6):
			continue
		claim(c, 0.1)
		Build.box(m, Vector3(2.4, 1.0, L), w3(c, 0.5), Color(0.18, 0.18, 0.2))
		Build.box(m, Vector3(2.0, 0.06, L), w3(c, 1.03), Color(0.1, 0.1, 0.1), Vector3.ZERO, false)
		var z := z0 + 2.0
		while z < z1 - 2.0:
			if rng.randf() < 0.6:
				Build.box(m, Vector3(1.0, 0.8, 1.0), Vector3(x0, 1.45, z), Color(0.75, 0.58, 0.36), Vector3(0, rng.randf() * 30.0, 0), false)
			z += 3.0
		for side: float in [-1.0, 1.0]:
			var zz := z0 + 6.0
			while zz < z1 - 4.0:
				if rng.randf() < 0.5:
					var mc: Color = MACHINE[rng.randi() % MACHINE.size()]
					if block(Vector2(x0 + side * 5.5, zz), Vector3(3.0, rng.randf_range(2.0, 4.5), 3.0), mc):
						glow(Vector3(0.25, 0.25, 0.25), Vector3(x0 + side * 5.5, 0.6, zz) + Vector3(0, 1.8, 0), Color(0.2, 1, 0.3), 0.0, 2.0)
				zz += 6.0


## The factory walls round it all, smokestacks, the furnace and the loading docks.
func _outside(rng: RandomNumberGenerator) -> void:
	var e := extent().grow(22.0)
	var wc := Color(0.55, 0.4, 0.34)
	block(Vector2(e.get_center().x, e.position.y), Vector3(e.size.x, 14, 2), wc, 0.0, true)
	block(Vector2(e.position.x, e.get_center().y), Vector3(2, 14, e.size.y), wc, 0.0, true)
	block(Vector2(e.end.x, e.get_center().y), Vector3(2, 14, e.size.y), wc, 0.0, true)
	# windows along the walls
	for k in 12:
		Build.box(m, Vector3(6, 3, 0.1), Vector3(e.position.x + 12 + k * (e.size.x - 24) / 11.0, 9, e.position.y + 1.06), Color(0.6, 0.75, 0.85), Vector3.ZERO, false)
	for x: float in [30.0, 70.0, 110.0]:
		Build.cyl(m, 2.2, 30.0, Vector3(x, 15.0, e.position.y - 6.0), Color(0.6, 0.35, 0.3))
		Build.cyl(m, 2.4, 1.0, Vector3(x, 29.0, e.position.y - 6.0), Color(0.3, 0.3, 0.32), Vector3.ZERO, false)
	# the furnace by the long run (glowing mouth)
	var fu := Vector2(152, -20)
	if block(fu, Vector3(8, 10, 12), Color(0.3, 0.3, 0.32)):
		glow(Vector3(0.1, 3.0, 6.0), Vector3(fu.x - 4.06, 2.5, fu.y), Color(1.0, 0.45, 0.1), 0.0, 4.0)
		light(Vector3(fu.x - 6, 2.5, fu.y), Color(1.0, 0.5, 0.2), 18.0, 3.0)
	# loading docks along the bottom with crates
	for x in range(24, 112, 12):
		var p := Vector2(float(x), 78)
		if block(p, Vector3(8, 4.5, 6), Color(0.35, 0.38, 0.42)):
			Build.box(m, Vector3(6, 3.5, 0.1), w3(p + Vector2(0, -3.06), 1.9), Color(0.5, 0.52, 0.55), Vector3.ZERO, false)
	for k in 10:
		var p := Vector2(rng.randf_range(-20, 150), rng.randf_range(66, 74))
		block(p, Vector3(1.4, 1.4, 1.4), Color(0.72, 0.56, 0.34), rng.randf() * 90.0)
	board_sign(Vector2(-18, -24), Vector2(1, 0), "GIZMO WORKS\n0 DAYS SINCE\nLAST KART", Color(0.95, 0.95, 0.9), Color(0.6, 0.1, 0.1))
