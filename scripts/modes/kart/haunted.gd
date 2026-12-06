extends "res://scripts/modes/kart/kit.gd"
## GHOUL MANOR: a moonlit drive round a haunted estate. Up the avenue of dead trees, round the mansion's turning
## circle, down through the graveyard bends, past the crypt (a coffin slides out of it across the road) and back
## by the pumpkin patch. Lanterns light the way.

const MANSION := Vector2(-48, -88)
const GRAVES := Rect2(Vector2(-30, -40), Vector2(26, 30))
const DEAD := Color(0.18, 0.15, 0.14)
const GHOST := Color(0.6, 1.0, 0.75)


func define() -> void:
	id = "haunted"
	title = "GHOUL MANOR"
	blurb = "Ghoul Manor: round the haunted house at midnight. Mind the coffin."
	W = 12.0
	night = true
	wp = [Vector2(0, 0), Vector2(0, -50), Vector2(0, -90), Vector2(-6, -112), Vector2(-24, -128), Vector2(-50, -134),
		Vector2(-76, -126), Vector2(-92, -108), Vector2(-96, -84), Vector2(-88, -62), Vector2(-70, -52), Vector2(-50, -50),
		Vector2(-34, -40), Vector2(-30, -20), Vector2(-40, 0), Vector2(-56, 12), Vector2(-68, 30), Vector2(-62, 52),
		Vector2(-44, 62), Vector2(-20, 62), Vector2(-6, 54), Vector2(0, 40)]
	# 0 finish, 3 top of the avenue, 6 behind the manor, 9 west lawn, 12 graveyard bends, 15 the crypt, 18 pumpkins
	cps = [0, 3, 6, 9, 12, 15, 18]
	pads = [pad_at(1, 0.5), pad_at(5, 0.5), pad_at(18, 0.5)]
	box_rows = [[2, 3, 0.3], [7, 8, 0.5], [13, 14, 0.5], [19, 20, 0.4]]
	row_cands = [[2, 3, 0.3, 0], [7, 8, 0.5, 0], [13, 14, 0.5, 0], [19, 20, 0.4, 0], [4, 5, 0.5, 0], [10, 11, 0.5, 0],
		[16, 17, 0.5, 0], [0, 1, 0.75, 0]]
	curb_props = [[1, 0.3, 1.0], [4, 0.5, -1.0], [8, 0.5, 1.0], [11, 0.5, -1.0], [16, 0.5, 1.0], [19, 0.6, -1.0]]
	ground_c = Color(0.16, 0.22, 0.14)
	lamp_color = Color(1.0, 0.6, 0.25)
	add_crosser("", Vector3(2.4, 1.0, 5.0), Vector2(-84, 22), Vector2(-67, 24), 84.0, 3.5, 2.0, "", 0.5, Color(0.25, 0.15, 0.1))
	look = {"top": Color(0.02, 0.03, 0.06), "horizon": Color(0.12, 0.16, 0.2), "haze": Color(0.35, 0.4, 0.35),
		"ground": Color(0.03, 0.04, 0.04), "clouds": 0.5, "cloud_lit": Color(0.35, 0.38, 0.45), "cloud_shade": Color(0.06, 0.07, 0.1),
		"sky_energy": 0.75, "ambient": 0.45, "sun": 0.45, "sun_color": Color(0.6, 0.7, 1.0), "sun_rot": Vector3(-40, -40, 0),
		"fog": Color(0.18, 0.24, 0.22), "fog_begin": 25.0, "fog_end": 170.0, "exposure": 1.35}


func build_scene() -> void:
	build_ground()
	build_flat_road(Color(0.3, 0.28, 0.26), false)
	var rng := RandomNumberGenerator.new()
	rng.seed = 7801
	_mansion()
	_graveyard(rng)
	_crypt(Vector2(-90, 22))
	along_road(W * 0.5 + 4.0, 22.0, func(p: Vector2, face: Vector2, _f: Vector2): lamp(p, face))
	# dead trees along the avenue and everywhere else
	for k in 400:
		var p := Vector2(rng.randf_range(-170, 70), rng.randf_range(-200, 130))
		if k > 140:
			break
		_dead_tree(p, rng)
	# the pumpkin patch
	for k in 26:
		var p := Vector2(rng.randf_range(-50, -10), rng.randf_range(74, 96))
		if float(road_dist(p)[0]) > W * 0.5 + 2.0:
			Build.cyl(m, 0.5, 0.6, w3(p, 0.3), Color(0.95, 0.45, 0.08), Vector3.ZERO, false)
			if k % 3 == 0:
				glow(Vector3(0.3, 0.15, 0.05), w3(p, 0.35) + Vector3(0, 0, 0.5), Color(1.0, 0.7, 0.1), 0.0, 4.0)
	# a moon
	glow(Vector3(30, 30, 1), Vector3(-260, 120, -330), Color(0.9, 0.95, 1.0), 30.0, 2.0)


func _mansion() -> void:
	var p := MANSION
	if not block(p, Vector3(30, 14, 18), Color(0.28, 0.24, 0.3), 0.0, true):
		return
	block(p + Vector2(-13, 0), Vector3(6, 22, 6), Color(0.25, 0.22, 0.28), 0.0, true)
	Build.cyl(m, 3.6, 4.0, w3(p + Vector2(-13, 0), 24.0), DEAD, Vector3.ZERO, false)
	Build.box(m, Vector3(31, 1.0, 19), w3(p, 14.5), DEAD, Vector3.ZERO, false)
	for i in 6:
		for j in 3:
			var lit := (i * 3 + j) % 4 != 1
			var c := Color(1.0, 0.75, 0.3) if lit else Color(0.05, 0.05, 0.08)
			glow(Vector3(2.0, 2.4, 0.1), w3(p + Vector2(-11 + i * 4.4, 9.06), 2.5 + j * 4.0), c, 0.0, 1.8 if lit else 0.0)
	light(w3(p + Vector2(0, 12), 4.0), Color(1.0, 0.7, 0.35), 20.0, 2.5)
	# the ghost in the tower window
	glow(Vector3(1.2, 2.0, 0.1), w3(p + Vector2(-13, 3.06), 17.0), GHOST, 0.0, 3.0)


## Headstones and an iron fence round the graveyard inside the bends.
func _graveyard(rng: RandomNumberGenerator) -> void:
	var r := GRAVES
	for i in 5:
		for j in 6:
			var p := r.position + Vector2(3 + i * 5.0, 3 + j * 4.6) + Vector2(rng.randf_range(-0.6, 0.6), rng.randf_range(-0.5, 0.5))
			if not spot_ok(p, 0.6):
				continue
			claim(p, 0.6)
			if rng.randf() < 0.25:
				Build.box(m, Vector3(0.25, 1.8, 0.25), w3(p, 0.9), Color(0.6, 0.6, 0.62))
				Build.box(m, Vector3(1.0, 0.25, 0.25), w3(p, 1.3), Color(0.6, 0.6, 0.62), Vector3.ZERO, false)
			else:
				Build.box(m, Vector3(1.0, rng.randf_range(0.9, 1.4), 0.3), w3(p, 0.6), Color(0.55, 0.55, 0.58), Vector3(rng.randf_range(-8, 8), 0, rng.randf_range(-6, 6)))
	for k in 6:
		glow(Vector3(0.4, 0.4, 0.4), w3(r.position + Vector2(rng.randf() * r.size.x, rng.randf() * r.size.y), 1.6 + rng.randf()), GHOST, 0.0, 2.0)
	light(w3(r.get_center(), 3.0), GHOST, 18.0, 1.5)


func _crypt(p: Vector2) -> void:
	if not block(p + Vector2(-3, 0), Vector3(8, 6, 10), Color(0.45, 0.45, 0.48), 0.0, true):
		return
	Build.box(m, Vector3(8.6, 1.0, 10.6), w3(p + Vector2(-3, 0), 6.5), DEAD, Vector3.ZERO, false)
	Build.box(m, Vector3(0.1, 3.0, 2.4), w3(p + Vector2(1.06, 0), 1.5), Color(0.02, 0.02, 0.02), Vector3.ZERO, false)
	no_scenery.append(Rect2(p + Vector2(0, -4), Vector2(14, 10)))


func _dead_tree(p: Vector2, rng: RandomNumberGenerator) -> void:
	if not spot_ok(p, 0.6):
		return
	claim(p, 0.6)
	var h := rng.randf_range(4.0, 8.0)
	Build.cyl(m, 0.3, h, w3(p, h * 0.5), DEAD)
	for k in 4:
		var a := rng.randf() * TAU
		var y := h * rng.randf_range(0.5, 0.95)
		Build.box(m, Vector3(0.15, 0.15, rng.randf_range(1.5, 3.0)), w3(p, y) + Vector3(cos(a), 0.4, sin(a)) * 0.9, DEAD,
			Vector3(rng.randf_range(-35, -15), rad_to_deg(a), 0), false)
