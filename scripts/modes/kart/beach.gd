extends "res://scripts/modes/kart/kit.gd"
## SUNNY BOARDWALK: a seaside promenade. Out past the lifeguard tower, round the lagoon (deep: don't), along the
## dunes to the pier and the Ferris wheel, back down the beach road. A giant crab scuttles across by the snack
## shack. Shortcut: straight over the SANDBAR (soft sand, a bit slower).

const LAGOON := Rect2(Vector2(96, -70), Vector2(22, 18))
const SEA_X := 196.0
const BOARDS := Color(0.72, 0.56, 0.38)
const PALM_LEAF := Color(0.25, 0.6, 0.25)
const UMBRELLA := [Color(0.95, 0.3, 0.3), Color(0.2, 0.6, 0.95), Color(1.0, 0.85, 0.2), Color(0.3, 0.8, 0.5)]


func define() -> void:
	id = "beach"
	title = "SUNNY BOARDWALK"
	blurb = "Sunny Boardwalk: round the lagoon, out to the pier. Mind the crab."
	W = 10.0
	wp = [Vector2(0, 0), Vector2(0, -36), Vector2(4, -64), Vector2(18, -84), Vector2(40, -92), Vector2(62, -86),
		Vector2(74, -70), Vector2(72, -50), Vector2(80, -32), Vector2(98, -24), Vector2(118, -30), Vector2(132, -48),
		Vector2(150, -56), Vector2(168, -46), Vector2(172, -24), Vector2(162, -4), Vector2(140, 8), Vector2(112, 12),
		Vector2(84, 18), Vector2(64, 32), Vector2(40, 42), Vector2(20, 58), Vector2(4, 54), Vector2(0, 40)]
	# 0 finish, 3 lifeguard tower, 6 by the lagoon, 9 snack shack, 12 the pier, 15 beach road, 18 dunes, 21 last bend
	cps = [0, 3, 6, 9, 15, 18, 21]   # (none inside the sandbar shortcut: 11 -> 15)
	shortcuts = [{"name": "sandbar", "pts": [Vector2(137, -52), Vector2(148, -42), Vector2(156, -26), Vector2(163, -9)], "w": 5.0,
		"from": 11, "to": 15, "speed": 0.88, "bot": 0.35, "respawn": 0}]
	water = [LAGOON, Rect2(Vector2(SEA_X, -260), Vector2(200, 420))]
	pads = [pad_at(1, 0.45), pad_at(16, 0.45), pad_at(18, 0.3)]
	box_rows = [[3, 4, 0.5], [15, 16, 0.5], [17, 18, 0.5], [19, 20, 0.5]]
	row_cands = [[3, 4, 0.5, 0], [8, 9, 0.5, 0], [15, 16, 0.5, 0], [19, 20, 0.5, 0], [10, 11, 0.4, 1], [6, 7, 0.5, 0],
		[13, 14, 0.5, 0], [17, 18, 0.5, 0]]
	curb_props = [[1, 0.3, 1.0], [4, 0.6, -1.0], [8, 0.5, 1.0], [12, 0.5, -1.0], [16, 0.7, 1.0], [20, 0.4, -1.0]]
	offroad = 0.6
	fall_y = -1.6
	ground_c = SAND
	margin = 60.0
	add_crosser("", Vector3(3.2, 1.4, 2.2), Vector2(89, -12), Vector2(89, -25.5), 0.0, 3.0, 2.6, "", 0.5, Color(0.9, 0.25, 0.15))
	look = {"top": Color(0.15, 0.45, 0.9), "horizon": Color(0.7, 0.88, 0.98), "haze": Color(1.0, 0.9, 0.7), "clouds": 0.3,
		"fog": Color(0.8, 0.9, 0.95), "fog_begin": 60.0, "fog_end": 300.0, "sun": 1.9}


func build_scene() -> void:
	build_ground()
	build_flat_road(BOARDS, false)
	_plank_lines()
	build_flat_path(shortcuts[0], SAND.darkened(0.12))
	var rng := RandomNumberGenerator.new()
	rng.seed = 7501
	_shore(rng)
	_pier()
	# palms along the promenade, umbrellas and towels on the sand
	along_road(W * 0.5 + 4.0, 16.0, func(p: Vector2, _face: Vector2, _f: Vector2): _palm(p, rng))
	for k in 40:
		var p := Vector2(rng.randf_range(-40, 190), rng.randf_range(-130, 90))
		if not spot_ok(p, 1.4):
			continue
		claim(p, 1.4)
		var c: Color = UMBRELLA[k % UMBRELLA.size()]
		Build.cyl(m, 0.06, 2.4, w3(p, 1.2), WHITE)
		Build.cyl(m, 1.4, 0.25, w3(p, 2.4), c, Vector3.ZERO, false)
		Build.box(m, Vector3(1.0, 0.02, 2.0), w3(p + Vector2(1.6, 0.4), 0.02), UMBRELLA[(k + 1) % UMBRELLA.size()], Vector3(0, rng.randf() * 180, 0), false)
	_lifeguard(Vector2(30, -70))
	# the snack shack the crab lives under
	block(Vector2(89, -2), Vector3(8, 3.5, 6), Color(0.95, 0.85, 0.6), 0.0, true)
	Build.box(m, Vector3(8.6, 0.3, 6.6), Vector3(89, 3.65, -2), Color(0.9, 0.3, 0.3), Vector3.ZERO, false)
	no_scenery.append(Rect2(Vector2(84, -16), Vector2(10, 18)))
	board_sign(Vector2(78, -6), Vector2(0, -1), "SNACKS\nCRAB CROSSING")
	board_sign(Vector2(146, -64), Vector2(-1, 0), "SANDBAR\nAT YOUR OWN RISK")


func _plank_lines() -> void:
	var xfs: Array = []
	for i in wp.size():
		var a: Vector2 = wp[i]
		var b: Vector2 = wp[(i + 1) % wp.size()]
		var L := a.distance_to(b)
		var f := (b - a) / L
		var k := 0.6
		while k < L:
			xfs.append([w3(a + f * k, 0.052), rad_to_deg(yaw_of(f))])
			k += 1.2
	multi_box(xfs, Vector3(W - 0.4, 0.01, 0.08), BOARDS.darkened(0.3))


## A palm: a leaning trunk of a few segments and a crown of fronds. Solid trunk.
func _palm(p: Vector2, rng: RandomNumberGenerator) -> void:
	if not spot_ok(p, 0.5):
		return
	claim(p, 0.5)
	var lean := Vector2(rng.randf_range(-1, 1), rng.randf_range(-1, 1)).normalized() * 0.35
	var top := w3(p)
	for k in 5:
		Build.cyl(m, 0.28 - k * 0.03, 1.4, top + Vector3(0, 0.7, 0), Color(0.55, 0.42, 0.28), Vector3(lean.y * 20.0, 0, -lean.x * 20.0), k == 0)
		top += Vector3(lean.x * 0.5, 1.35, lean.y * 0.5)
	for k in 7:
		var a := k * TAU / 7.0
		Build.box(m, Vector3(0.7, 0.08, 3.0), top + Vector3(cos(a) * 1.3, -0.3, sin(a) * 1.3), PALM_LEAF,
			Vector3(-25, rad_to_deg(atan2(cos(a), sin(a))), 0), false)


## The sea along the east, a band of wet sand and foam.
func _shore(_rng: RandomNumberGenerator) -> void:
	Build.box(m, Vector3(8, 0.03, 420), Vector3(SEA_X - 4.0, 0.02, -50), SAND.darkened(0.15), Vector3.ZERO, false)
	Build.box(m, Vector3(1.0, 0.04, 420), Vector3(SEA_X - 0.5, 0.03, -50), WHITE, Vector3.ZERO, false)
	Build.box(m, Vector3(200, 0.05, 420), Vector3(SEA_X + 100.0, -0.6, -50), Color(0.2, 0.55, 0.85, 0.85), Vector3.ZERO, false)
	for k in 6:
		Build.box(m, Vector3(LAGOON.size.x + 2.0, 0.05, 1.0), w3(LAGOON.position + Vector2(LAGOON.size.x * 0.5, -0.5 + (LAGOON.size.y + 1.0) * (k % 2)), 0.03), WHITE, Vector3.ZERO, false)


## The pier out into the sea past the far turn, with the Ferris wheel on it (solid legs, out of the road's way).
func _pier() -> void:
	var y := 0.0
	Build.box(m, Vector3(60, 0.5, 10), Vector3(SEA_X + 28, y - 0.25, -40), BOARDS)
	for k in 7:
		for s: float in [-1.0, 1.0]:
			Build.cyl(m, 0.3, 4.0, Vector3(SEA_X + 2 + k * 9, -2.0, -40 + s * 4.5), DARK_WOOD)
	var wc := Vector3(SEA_X + 40, 13.0, -40)
	for k in 16:
		var a := k * TAU / 16.0
		Build.box(m, Vector3(0.3, 0.3, 24.0), wc, Color(0.9, 0.9, 0.95), Vector3(rad_to_deg(a), 90, 0), false)
		var cab := wc + Vector3(0, sin(a) * 12.0, cos(a) * 12.0)
		Build.box(m, Vector3(1.6, 1.4, 1.6), cab, UMBRELLA[k % UMBRELLA.size()], Vector3.ZERO, false)
	Build.box(m, Vector3(0.6, 13.0, 0.6), wc + Vector3(0, -6.5, 4), Color(0.9, 0.9, 0.95), Vector3(18, 0, 0), false)
	Build.box(m, Vector3(0.6, 13.0, 0.6), wc + Vector3(0, -6.5, -4), Color(0.9, 0.9, 0.95), Vector3(-18, 0, 0), false)


func _lifeguard(p: Vector2) -> void:
	if not block(p, Vector3(3, 0.4, 3), WHITE):
		return
	for s in [Vector2(-1.2, -1.2), Vector2(1.2, -1.2), Vector2(-1.2, 1.2), Vector2(1.2, 1.2)]:
		Build.box(m, Vector3(0.2, 3.5, 0.2), w3(p + s, 1.75), WHITE)
	Build.box(m, Vector3(3.2, 2.0, 3.2), w3(p, 4.5), Color(0.95, 0.3, 0.25))
	Build.box(m, Vector3(3.6, 0.2, 3.6), w3(p, 5.6), WHITE, Vector3.ZERO, false)
