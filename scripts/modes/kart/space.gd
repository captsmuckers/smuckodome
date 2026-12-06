extends "res://scripts/modes/kart/kit.gd"
## STAR STATION: a walled track on the deck of an orbital station, the planet hanging overhead. Zig-zag corridors
## between glowing barrier walls, past the hangar, round the reactor ring and
## back along the observation deck. Walls everywhere: no grass to fall back on, so brake for the corners.

const DECK := Color(0.26, 0.28, 0.32)
const WALL := Color(0.55, 0.58, 0.64)
const CYAN := Color(0.2, 0.85, 1.0)
const MAGENTA := Color(1.0, 0.25, 0.75)
const WALL_H := 1.6
const WALL_OFF := 1.2   # m past the road edge


func define() -> void:
	id = "space"
	title = "STAR STATION"
	blurb = "Star Station: walled corridors on an orbital deck. Brake for the corners."
	W = 10.0
	night = true
	wp = [Vector2(0, 0), Vector2(0, -50), Vector2(0, -90), Vector2(14, -104), Vector2(40, -104), Vector2(54, -90),
		Vector2(54, -60), Vector2(68, -46), Vector2(96, -46), Vector2(110, -60), Vector2(110, -96), Vector2(124, -110),
		Vector2(150, -110), Vector2(164, -96), Vector2(164, -10), Vector2(150, 6), Vector2(110, 6), Vector2(96, 20),
		Vector2(96, 44), Vector2(82, 58), Vector2(14, 58), Vector2(0, 44)]
	# 0 finish, 3 first zig, 6 the hangar, 9 second zag, 12 the reactor, 14 long side, 16 back in, 19 observation deck
	cps = [0, 3, 6, 9, 12, 14, 16, 19]
	pads = [pad_at(1, 0.45), pad_at(13, 0.5), pad_at(19, 0.45)]
	box_rows = [[2, 3, 0.4], [5, 6, 0.5], [10, 11, 0.4], [15, 16, 0.5]]
	row_cands = [[2, 3, 0.4, 0], [6, 7, 0.4, 0], [10, 11, 0.4, 0], [15, 16, 0.5, 0], [5, 6, 0.5, 0], [9, 10, 0.5, 0],
		[13, 14, 0.75, 0], [19, 20, 0.2, 0], [17, 18, 0.5, 0]]
	curb_props = [[1, 0.3, 1.0], [5, 0.2, -1.0], [9, 0.5, 1.0], [13, 0.3, -1.0], [15, 0.15, 1.0], [19, 0.7, -1.0]]
	offroad = 0.75
	ground_c = Color(0.18, 0.19, 0.22)
	lamp_color = CYAN
	look = {"top": Color(0.0, 0.0, 0.02), "horizon": Color(0.05, 0.03, 0.12), "haze": Color(0.2, 0.1, 0.35),
		"ground": Color(0.0, 0.0, 0.02), "clouds": 0.0, "sky_energy": 0.5, "ambient": 0.4, "sun": 1.1,
		"sun_color": Color(0.85, 0.9, 1.0), "sun_rot": Vector3(-55, 30, 0), "fog": Color(0.02, 0.02, 0.06),
		"fog_begin": 80.0, "fog_end": 400.0, "exposure": 1.15}


func build_scene() -> void:
	build_ground()
	build_flat_road(DECK, false)
	_deck_grid()
	_walls()
	var rng := RandomNumberGenerator.new()
	rng.seed = 7901
	_reactor(Vector2(137, -60))
	_hangar(Vector2(82, -24))
	_sky(rng)
	# cargo crates and antenna masts off the track
	for k in 40:
		var p := Vector2(rng.randf_range(-40, 200), rng.randf_range(-150, 100))
		if spot_ok(p, 1.5):
			claim(p, 1.5)
			var h := rng.randf_range(1.0, 3.0)
			Build.box(m, Vector3(2.2, h, 2.2), w3(p, h * 0.5), [WALL, Color(0.8, 0.45, 0.15), Color(0.3, 0.32, 0.38)][k % 3])
			glow(Vector3(0.2, 0.2, 0.2), w3(p, h + 0.1), [CYAN, MAGENTA][k % 2], 0.0, 3.0)


## Glowing guide lines along the lanes and a deck-plate grid (visual).
func _deck_grid() -> void:
	var xfs: Array = []
	for i in wp.size():
		var a: Vector2 = wp[i]
		var b: Vector2 = wp[(i + 1) % wp.size()]
		var L := a.distance_to(b)
		var f := (b - a) / L
		var k := 2.0
		while k < L - 1.0:
			xfs.append([w3(a + f * k, 0.055), rad_to_deg(yaw_of(f))])
			k += 4.0
	multi_box(xfs, Vector3(W - 0.6, 0.01, 0.06), Color(0.12, 0.13, 0.16))
	for i in wp.size():
		var a: Vector2 = wp[i]
		var b: Vector2 = wp[(i + 1) % wp.size()]
		glow(Vector3(0.18, 0.02, a.distance_to(b)), w3((a + b) * 0.5, 0.06), CYAN.darkened(0.3), rad_to_deg(yaw_of(b - a)), 1.2)


## Barrier walls along both sides of every corridor (mitred at the corners) with a light strip on top, except at
## the start gate.
func _walls() -> void:
	var n := wp.size()
	var off := W * 0.5 + WALL_OFF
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
			if i == 0:
				a = a.lerp(b, 3.0 / a.distance_to(b))   # (clear of the gate posts at the line)
			if i == n - 1:
				b = b.lerp(a, 3.0 / a.distance_to(b))
			var d := b - a
			var yaw := rad_to_deg(yaw_of(d))
			Build.box(m, Vector3(0.5, WALL_H, d.length() + 0.5), w3((a + b) * 0.5, WALL_H * 0.5), WALL, Vector3(0, yaw, 0))
			glow(Vector3(0.52, 0.12, d.length() + 0.5), w3((a + b) * 0.5, WALL_H + 0.06), MAGENTA if side > 0 else CYAN, yaw, 2.0)
			if d.length() > 30.0:
				light(w3((a + b) * 0.5, 2.5), MAGENTA if side > 0 else CYAN, 18.0, 1.4)


## The reactor inside the east loop: a glowing core in a ring.
func _reactor(p: Vector2) -> void:
	claim(p, 16.0)
	Build.cyl(m, 12.0, 1.0, w3(p, 0.5), Color(0.3, 0.32, 0.36))
	Build.cyl(m, 3.0, 14.0, w3(p, 8.0), Color(0.3, 0.32, 0.36))
	glow(Vector3(3.4, 8.0, 3.4), w3(p, 9.0), CYAN, 45.0, 4.0)
	for k in 8:
		var a := k * TAU / 8.0
		Build.box(m, Vector3(1.0, 6.0, 1.0), w3(p + Vector2(cos(a), sin(a)) * 9.0, 4.0), WALL)
	light(w3(p, 12.0), CYAN, 30.0, 3.0)


## The hangar the cargo drone slides out of.
func _hangar(p: Vector2) -> void:
	block(p + Vector2(0, 4), Vector3(14, 8, 10), Color(0.4, 0.42, 0.48), 0.0, true)
	glow(Vector3(10, 0.3, 0.1), w3(p + Vector2(0, -1.06), 6.0), Color(1.0, 0.75, 0.1), 0.0, 3.0)
	no_scenery.append(Rect2(p + Vector2(-6, -12), Vector2(12, 14)))


## Stars, the planet and a ring of station modules on the horizon.
func _sky(rng: RandomNumberGenerator) -> void:
	if Net.dedicated:
		return
	var c := w3(extent().get_center())
	for k in 220:
		var dir := Vector3(rng.randf_range(-1, 1), rng.randf_range(0.05, 1), rng.randf_range(-1, 1)).normalized()
		var s := rng.randf_range(0.8, 2.2)
		glow(Vector3(s, s, s), c + dir * 600.0, Color(1, 1, 1) if k % 5 else Color(0.7, 0.8, 1.0), rng.randf() * 90.0, 2.0)
	# the planet
	var pl := MeshInstance3D.new()
	var sm := SphereMesh.new()
	sm.radius = 160.0
	sm.height = 320.0
	pl.mesh = sm
	var mat := StandardMaterial3D.new()
	mat.albedo_color = Color(0.25, 0.45, 0.85)
	mat.emission_enabled = true
	mat.emission = Color(0.1, 0.2, 0.45)
	pl.material_override = mat
	pl.position = c + Vector3(-300, 260, -500)
	pl.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	m.add_child(pl)
	for k in 10:
		var a := k * TAU / 10.0
		Build.box(m, Vector3(30, 12, 30), c + Vector3(cos(a), 0, sin(a)) * 260.0 + Vector3(0, -8, 0), Color(0.35, 0.37, 0.42), Vector3(0, rad_to_deg(a), 0), false)
