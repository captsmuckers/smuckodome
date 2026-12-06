extends "res://scripts/modes/kart/kit.gd"
## NEON CITY: a street circuit downtown after dark. Up the boulevard between the towers, round the plaza
## (the hologram fountain in the middle), down Arcade Street past the signs, along the waterfront and back.
## A delivery van backs out of a loading bay on Arcade Street.

const RING_C := Vector2(84, -110)
const RING_R := 16.0
const NEONS := [Color(1.0, 0.2, 0.6), Color(0.2, 0.9, 1.0), Color(0.7, 0.3, 1.0), Color(1.0, 0.8, 0.2), Color(0.3, 1.0, 0.5),
	Color(1.0, 0.45, 0.15)]
const SIGNS := ["NOODLES", "ARCADE", "HOTEL", "KARAOKE", "24/7", "RAMEN", "CLUB", "BURGERS", "CINEMA", "DINER", "BOWLING",
	"TATTOO", "PIZZA", "RECORDS", "LASER TAG", "JAZZ"]
const TOWER := Color(0.16, 0.17, 0.22)


func define() -> void:
	id = "neon"
	title = "NEON CITY"
	blurb = "Neon City: a street circuit after dark. Round the plaza, down Arcade Street."
	W = 12.0
	night = true
	wp = [Vector2(0, 0), Vector2(0, -45), Vector2(0, -88), Vector2(8, -104), Vector2(24, -110), Vector2(48, -110)]
	for a in [165.0, 135.0, 105.0, 75.0, 45.0, 15.0, -15.0]:
		wp.append(RING_C + RING_R * Vector2(cos(deg_to_rad(a)), -sin(deg_to_rad(a))))
	wp += [Vector2(106, -86), Vector2(108, -50), Vector2(104, -24), Vector2(88, -12), Vector2(60, -10), Vector2(44, -4),
		Vector2(38, 12), Vector2(38, 40), Vector2(30, 58), Vector2(12, 64), Vector2(0, 50), Vector2(0, 26)]
	# 0 finish, 3 top of the boulevard, 7 into the plaza, 12 out of it, 14 Arcade St, 17 waterfront, 20 last bends
	cps = [0, 3, 7, 12, 14, 17, 20, 23]
	pads = [pad_at(1, 0.55), pad_at(14, 0.45), pad_at(17, 0.5)]
	box_rows = [[1, 2, 0.15], [13, 14, 0.5], [15, 16, 0.5], [19, 20, 0.5]]
	row_cands = [[1, 2, 0.15, 0], [13, 14, 0.5, 0], [15, 16, 0.5, 0], [19, 20, 0.5, 0], [4, 5, 0.5, 0], [16, 17, 0.45, 0],
		[21, 22, 0.5, 0], [14, 15, 0.85, 0]]
	curb_props = [[1, 0.25, 1.0], [2, 0.5, -1.0], [13, 0.4, 1.0], [14, 0.2, -1.0], [16, 0.6, 1.0], [19, 0.3, -1.0], [20, 0.6, 1.0]]
	add_crosser("car/delivery", Vector3(2.2, 2.6, 5.4), Vector2(119.5, -62), Vector2(110.5, -62), 90.0, 4.0, 2.0, "kart_beepback", 2.5)
	ground_c = Color(0.2, 0.2, 0.23)
	lamp_color = Color(0.75, 0.85, 1.0)
	look = {"top": Color(0.01, 0.01, 0.04), "horizon": Color(0.12, 0.06, 0.2), "haze": Color(0.35, 0.12, 0.3),
		"ground": Color(0.05, 0.05, 0.07), "clouds": 0.25, "cloud_lit": Color(0.25, 0.15, 0.35), "cloud_shade": Color(0.05, 0.04, 0.1),
		"sky_energy": 0.7, "ambient": 0.5, "sun": 0.35, "sun_color": Color(0.55, 0.6, 1.0), "sun_rot": Vector3(-50, 120, 0),
		"fog": Color(0.12, 0.06, 0.18), "fog_begin": 40.0, "fog_end": 240.0, "exposure": 1.4}


func _is_ring(i: int) -> bool:
	return i >= 5 and i < 13


func build_scene() -> void:
	build_ground()
	build_flat_road(Color(0.13, 0.13, 0.15), true, _is_ring)
	_plaza()
	var rng := RandomNumberGenerator.new()
	rng.seed = 7201
	var k := [0]
	# towers both sides, each with a neon sign over the street and lit window strips
	along_road(W * 0.5 + CLEAR + 8.5, 14.0, func(p: Vector2, face: Vector2, _f: Vector2):
		if p.distance_to(RING_C) < RING_R + W + 14.0:
			return
		var w := rng.randf_range(10.0, 13.0)
		var h := rng.randf_range(14.0, 42.0)
		var d := 10.0
		if not spot_ok(p, Vector2(w, d).length() * 0.5):
			return
		claim(p, Vector2(w, d).length() * 0.5)
		var yaw := rad_to_deg(atan2(face.x, face.y))
		Build.box(m, Vector3(w, h, d), w3(p, h * 0.5), TOWER.lightened(rng.randf() * 0.08), Vector3(0, yaw, 0))
		var c: Color = NEONS[k[0] % NEONS.size()]
		var front := p + face * (d * 0.5 + 0.08)
		var rt := Vector2(face.y, -face.x)
		var fl := 3.0
		while fl < h - 2.0:
			if rng.randf() < 0.7:
				glow(Vector3(w - 2.0, 0.5, 0.06), w3(front, fl), Color(1.0, 0.9, 0.6) if rng.randf() < 0.7 else Color(0.6, 0.8, 1.0), yaw, 0.8)
			fl += 3.2
		neon(SIGNS[k[0] % SIGNS.size()], w3(front + face * 0.1, 5.0), yaw, c, 96, 0.022)
		glow(Vector3(w - 0.5, 0.12, 0.12), w3(front + face * 0.1, 3.4), c, yaw, 3.0)
		if k[0] % 3 == 0:
			glow(Vector3(0.3, 6.0, 1.8), w3(front + face * 0.5 + rt * (w * 0.5 - 0.6), 9.0), NEONS[(k[0] + 2) % NEONS.size()], yaw, 2.5)
		k[0] += 1)
	along_road(W * 0.5 + 3.8, 24.0, func(p: Vector2, face: Vector2, _f: Vector2):
		if p.distance_to(RING_C) > RING_R + W + 6.0:
			lamp(p, face))
	# the loading bay on Arcade Street (the van backs out of it)
	Build.box(m, Vector3(12, 0.03, 4.0), Vector3(118, 0.02, -62), Color(0.25, 0.25, 0.27), Vector3.ZERO, false)
	block(Vector2(130, -62), Vector3(8, 7, 14), TOWER, 0.0, true)
	glow(Vector3(0.1, 0.4, 6.0), Vector3(125.9, 5.5, -62), Color(1.0, 0.6, 0.1), 0.0, 2.0)
	no_scenery.append(Rect2(Vector2(112, -68), Vector2(20, 12)))
	# the waterfront: dark water past the south blocks, a railing of lights
	for x in range(-40, 120, 8):
		glow(Vector3(0.2, 0.2, 0.2), Vector3(float(x), 1.2, 92), Color(1.0, 0.85, 0.5), 0.0, 3.0)
	Build.box(m, Vector3(400, 0.05, 120), Vector3(60, 0.03, 156), Color(0.04, 0.06, 0.12, 0.9), Vector3.ZERO, false)


func _plaza() -> void:
	var c := w3(RING_C)
	Build.cyl(m, RING_R + W * 0.5, 0.04, c + Vector3(0, 0.026, 0), Color(0.13, 0.13, 0.15), Vector3.ZERO, false)
	Build.cyl(m, RING_R - W * 0.5 - 0.6, 0.5, c + Vector3(0, 0.25, 0), Color(0.3, 0.3, 0.34))
	# the hologram fountain: a ring of light and a spinning-looking stack of glowing rings
	Build.cyl(m, 3.2, 0.9, c + Vector3(0, 0.95, 0), Color(0.25, 0.25, 0.3))
	for k in 5:
		var col: Color = NEONS[k % NEONS.size()]
		Build.cyl(m, 2.6 - k * 0.4, 0.08, c + Vector3(0, 2.0 + k * 1.1, 0), col, Vector3.ZERO, false)
		glow(Vector3(0.15, 0.15, 0.15), c + Vector3(0, 2.0 + k * 1.1, 0), col, 0.0, 1.0)
	light(c + Vector3(0, 5.0, 0), Color(0.8, 0.4, 1.0), 22.0, 3.0)
	# a giant billboard behind the plaza
	var bb := RING_C + Vector2(0, -RING_R - W * 0.5 - 12.0)
	if block(bb, Vector3(18, 22, 4), TOWER, 0.0, true):
		glow(Vector3(16, 9, 0.1), w3(bb + Vector2(0, 2.06), 16.0), Color(0.15, 0.05, 0.25), 0.0, 1.0)
		neon("GRAND\nPRIX", w3(bb + Vector2(0, 2.2), 16.0), 0.0, Color(1.0, 0.3, 0.7), 128, 0.03)
