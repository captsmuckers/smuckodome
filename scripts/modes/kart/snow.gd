extends "res://scripts/modes/kart/kit.gd"
## FROSTBITE PASS: a ploughed mountain road through the pines. Up past the ski lodge, across the top under the
## chairlift, down the S-bends by the frozen falls, round the far hairpin and back past the snowmen. The plough
## backs out across the road by the lodge. Shortcut: down the SKI RUN instead of the S-bends (powder: slower).

const ICE_ROAD := Color(0.62, 0.66, 0.72)
const SNOW := Color(0.92, 0.94, 0.98)
const PINE := ["nature/tree_pineRoundA", "nature/tree_tall"]


func define() -> void:
	id = "snow"
	title = "FROSTBITE PASS"
	blurb = "Frostbite Pass: through the pines, down the ski run if you dare."
	W = 10.0
	wp = [Vector2(0, 0), Vector2(0, -50), Vector2(0, -96), Vector2(10, -114), Vector2(30, -120), Vector2(70, -120),
		Vector2(92, -110), Vector2(100, -90), Vector2(96, -66), Vector2(84, -50), Vector2(84, -26), Vector2(96, -6),
		Vector2(116, 4), Vector2(130, 22), Vector2(128, 46), Vector2(110, 60), Vector2(80, 62), Vector2(50, 56),
		Vector2(30, 62), Vector2(12, 60), Vector2(0, 46), Vector2(0, 26)]
	# 0 finish, 3 the lodge corner, 5 under the chairlift, 8 S-bends, 11 frozen falls, 13 far hairpin, 16 snowmen, 19 last bend
	cps = [0, 3, 5, 7, 12, 14, 16, 19]   # (none inside the ski run: 7 -> 12)
	shortcuts = [{"name": "ski run", "pts": [Vector2(99, -84), Vector2(106, -62), Vector2(110, -32), Vector2(114, 0)], "w": 5.0,
		"from": 7, "to": 12, "speed": 0.85, "bot": 0.35, "respawn": 0}]
	pads = [pad_at(1, 0.45), pad_at(4, 0.6), pad_at(15, 0.4)]
	box_rows = [[2, 3, 0.2], [5, 6, 0.5], [9, 10, 0.5], [17, 18, 0.5]]
	row_cands = [[2, 3, 0.2, 0], [5, 6, 0.5, 0], [9, 10, 0.5, 0], [17, 18, 0.5, 0], [6, 7, 0.6, 1], [13, 14, 0.5, 0],
		[16, 17, 0.5, 0], [0, 1, 0.75, 0]]
	curb_props = [[1, 0.3, 1.0], [4, 0.4, -1.0], [9, 0.15, 1.0], [12, 0.5, -1.0], [16, 0.5, 1.0], [18, 0.5, -1.0]]
	offroad = 0.55
	ground_c = SNOW
	add_crosser("", Vector3(2.6, 2.8, 5.0), Vector2(-14, -30), Vector2(-3.5, -30), 90.0, 4.0, 2.4, "kart_beepback", 1.0, Color(0.95, 0.5, 0.1))
	look = {"top": Color(0.45, 0.58, 0.75), "horizon": Color(0.85, 0.88, 0.92), "haze": Color(0.95, 0.95, 1.0), "clouds": 0.75,
		"cloud_lit": Color(0.95, 0.96, 1.0), "cloud_shade": Color(0.7, 0.74, 0.82), "sun": 1.3, "sun_color": Color(0.9, 0.95, 1.0),
		"fog": Color(0.86, 0.89, 0.94), "fog_begin": 30.0, "fog_end": 200.0, "exposure": 0.92, "ambient": 0.9}


func build_scene() -> void:
	build_ground()
	build_flat_road(ICE_ROAD, false)
	build_flat_path(shortcuts[0], SNOW.darkened(0.06))
	var rng := RandomNumberGenerator.new()
	rng.seed = 7701
	_lodge(Vector2(-26, -40))
	_lift()
	_falls(Vector2(66, -40))
	# reflector poles along the road, snowbanks a little further out
	along_road(W * 0.5 + 3.4, 9.0, func(p: Vector2, _face: Vector2, _f: Vector2):
		if rng.randf() < 0.55 and spot_ok(p, 0.2):
			claim(p, 0.2)
			Build.box(m, Vector3(0.12, 1.6, 0.12), w3(p, 0.8), Color(0.9, 0.25, 0.15)))
	along_road(W * 0.5 + 5.5, 11.0, func(p: Vector2, _face: Vector2, _f: Vector2):
		if rng.randf() < 0.45 and spot_ok(p, 1.2):
			claim(p, 1.2)
			Build.cyl(m, 1.2, 0.8, w3(p, 0.3), SNOW.darkened(0.03)), 0.25)
	# snowmen by the bottom road
	for p: Vector2 in [Vector2(60, 74), Vector2(70, 75), Vector2(90, 76), Vector2(40, 46)]:
		if block(p, Vector3(1.6, 1.4, 1.6), SNOW):
			Build.cyl(m, 0.6, 1.0, w3(p, 1.9), SNOW, Vector3.ZERO, false)
			Build.cyl(m, 0.4, 0.7, w3(p, 2.75), SNOW, Vector3.ZERO, false)
			Build.box(m, Vector3(0.12, 0.12, 0.5), w3(p, 2.75) + Vector3(0, 0, -0.55), Color(1, 0.5, 0.1), Vector3.ZERO, false)
			Build.cyl(m, 0.45, 0.5, w3(p, 3.3), BLACK, Vector3.ZERO, false)
	# the pines, thick
	var e := extent().grow(margin * 0.8)
	var got := 0
	for k in 600:
		if got >= 150:
			break
		var p := Vector2(rng.randf_range(e.position.x, e.end.x), rng.randf_range(e.position.y, e.end.y))
		if spot_ok(p, 1.0):
			claim(p, 1.0)
			var n: String = PINE[rng.randi() % PINE.size()]
			var h := rng.randf_range(7.0, 12.0)
			Build.model(m, n, w3(p), Vector3(0, h, 0), rng.randf() * 360.0)
			ModelHull.trunk(m, n, w3(p), Vector3(0, h, 0), 0.0, 0.6, 3.0)
			got += 1
	# mountains all round
	for k in 10:
		var a := k * TAU / 10.0
		var c := extent().get_center() + Vector2(cos(a), sin(a)) * 260.0
		Build.cyl(m, 70.0, 60.0, w3(c, 30.0), Color(0.55, 0.58, 0.64), Vector3.ZERO, false)
		Build.cyl(m, 40.0, 30.0, w3(c, 75.0), SNOW, Vector3.ZERO, false)


func _lodge(p: Vector2) -> void:
	if not block(p, Vector3(14, 6, 20), Color(0.5, 0.32, 0.2), 0.0, true):
		return
	Build.box(m, Vector3(16, 0.6, 22), w3(p, 6.6), SNOW, Vector3(0, 0, 0), false)
	Build.box(m, Vector3(1.6, 4.0, 1.6), w3(p + Vector2(4, -6), 8.0), Color(0.5, 0.48, 0.45))
	for k in 4:
		glow(Vector3(0.1, 1.2, 2.0), w3(p + Vector2(7.05, -7 + k * 4.6), 3.0), Color(1.0, 0.8, 0.45), 0.0, 1.5)
	var l := Build.label(m, "FROSTBITE LODGE", w3(p + Vector2(7.1, 0), 5.2), 64, Color(0.95, 0.9, 0.7), false)
	l.pixel_size = 0.012
	l.rotation_degrees.y = 90.0
	# the plough's bay
	no_scenery.append(Rect2(Vector2(-20, -36), Vector2(16, 12)))


## A chairlift crossing over the top road: towers off the road, a cable and chairs (visual above).
func _lift() -> void:
	var a := Vector2(46, -170)
	var b := Vector2(46, -60)
	for t in [0.0, 0.25, 0.75, 1.0]:
		var p := a.lerp(b, t)
		if spot_ok(p, 0.8):
			claim(p, 0.8)
			Build.box(m, Vector3(0.8, 12, 0.8), w3(p, 6.0), Color(0.4, 0.42, 0.46))
			Build.box(m, Vector3(5, 0.4, 0.4), w3(p, 12.0), Color(0.4, 0.42, 0.46), Vector3.ZERO, false)
	for s: float in [-1.0, 1.0]:
		Build.box(m, Vector3(0.06, 0.06, b.distance_to(a)), w3((a + b) * 0.5 + Vector2(s * 2.2, 0), 11.8), BLACK, Vector3.ZERO, false)
		for k in 9:
			var q := a.lerp(b, (k + 0.5) / 9.0) + Vector2(s * 2.2, 0)
			Build.box(m, Vector3(1.4, 0.5, 0.6), w3(q, 10.2), Color(0.2, 0.3, 0.7), Vector3.ZERO, false)


## A frozen waterfall on a cliff inside the S-bends.
func _falls(p: Vector2) -> void:
	if not block(p, Vector3(10, 14, 8), Color(0.5, 0.52, 0.56)):
		return
	Build.box(m, Vector3(4, 13, 0.6), w3(p + Vector2(0, 4.2), 6.5), Color(0.7, 0.88, 1.0), Vector3.ZERO, false)
	Build.cyl(m, 4.0, 0.2, w3(p + Vector2(0, 8.0), 0.1), Color(0.75, 0.9, 1.0), Vector3.ZERO, false)
