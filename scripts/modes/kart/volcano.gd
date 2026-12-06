extends "res://scripts/modes/kart/kit.gd"
## MOUNT KABOOM: a basalt road round the foot of a live volcano at dusk. Through the lava-pool chicane, a jump off
## the rock ramp over the lava channel on the west road, past the boulder that rolls out of the cliff on the
## bottom road. Lava = back to the last checkpoint.

const S := 1.15                         # (laid out small, scaled up)
const RAMP_Z := Vector2(-8.0, 1.0)      # the rock ramp on the west road (x = -82 * S), heading south
const CHANNEL := 3.4                    # the lava channel after the ramp lip (m across)
const ROCK := Color(0.2, 0.18, 0.18)
const BASALT := Color(0.28, 0.25, 0.24)


func define() -> void:
	id = "volcano"
	title = "MOUNT KABOOM"
	blurb = "Mount Kaboom: jump the lava channel, dodge the boulder."
	W = 11.0
	var raw := [Vector2(0, 0), Vector2(0, -40), Vector2(0, -74), Vector2(-8, -92), Vector2(-26, -102), Vector2(-56, -102),
		Vector2(-76, -94), Vector2(-84, -74), Vector2(-74, -56), Vector2(-86, -38), Vector2(-82, -14), Vector2(-82, 20),
		Vector2(-74, 44), Vector2(-54, 58), Vector2(-24, 60), Vector2(-8, 56), Vector2(0, 42)]
	wp = raw.map(func(p): return p * S)
	# 0 finish, 3 top corner, 6 into the chicane, 9 out of it, 11 after the jump, 13 bottom road, 15 last corner
	cps = [0, 3, 6, 9, 11, 13, 15]
	pads = [pad_at(1, 0.4), pad_at(4, 0.5), pad_at(13, 0.2)]
	box_rows = [[2, 3, 0.4], [5, 6, 0.4], [11, 12, 0.6], [14, 15, 0.4]]
	row_cands = [[2, 3, 0.4, 0], [5, 6, 0.4, 0], [11, 12, 0.6, 0], [14, 15, 0.4, 0], [11, 12, 0.5, 0], [12, 13, 0.5, 0],
		[0, 1, 0.8, 0], [7, 8, 0.5, 0]]
	curb_props = [[1, 0.3, 1.0], [4, 0.6, -1.0], [8, 0.5, 1.0], [11, 0.25, -1.0], [13, 0.3, 1.0]]
	offroad = 0.6
	ground_c = BASALT
	lava = true
	var x := -82.0 * S
	var z1 := RAMP_Z.y * S
	# the channel right after the lip (cleared by the jump), and lava pools off the road in the chicane
	water = [Rect2(Vector2(x - W * 0.5 - 4.0, z1 + 1.0), Vector2(W + 8.0, CHANNEL)),
		Rect2(Vector2(-125, -80), Vector2(16, 22)), Rect2(Vector2(-36, 28), Vector2(14, 16)), Rect2(Vector2(-60, 0), Vector2(20, 22))]
	add_crosser("", Vector3(4.0, 4.0, 4.0), Vector2(-40, 58) * S + Vector2(0, 12.0), Vector2(-40, 58) * S + Vector2(0, 4.5),
		0.0, 4.0, 2.4, "", 3.0, ROCK)
	look = {"top": Color(0.12, 0.05, 0.08), "horizon": Color(0.75, 0.25, 0.1), "haze": Color(1.0, 0.45, 0.15),
		"ground": Color(0.1, 0.05, 0.05), "clouds": 0.7, "cloud_lit": Color(0.9, 0.4, 0.2), "cloud_shade": Color(0.2, 0.1, 0.12),
		"ambient": 0.45, "sun": 1.0, "sun_color": Color(1.0, 0.5, 0.3), "sun_rot": Vector3(-14, 60, 0),
		"fog": Color(0.45, 0.2, 0.15), "fog_begin": 35.0, "fog_end": 200.0, "exposure": 1.1}


## The ramp, the channel and its landing, and the boulder's path.
func keep_away() -> Array:
	var x := -82.0 * S
	return crosser_keep() + [[Vector2(x, RAMP_Z.x * S - 2.0), Vector2(x, RAMP_Z.y * S + 10.0)]]


## The lava channel is bridged for the CPUs' sake? No: they jump it like everyone (the ramp is full width).
func build_scene() -> void:
	build_ground()
	build_flat_road(Color(0.16, 0.15, 0.15), false)
	_ramp()
	var rng := RandomNumberGenerator.new()
	rng.seed = 7401
	_volcano()
	# rock spires and boulders along the road, glowing cracks
	along_road(W * 0.5 + 5.0, 12.0, func(p: Vector2, _face: Vector2, _f: Vector2):
		var h := rng.randf_range(1.0, 7.0)
		var r := rng.randf_range(0.8, 2.2)
		if rng.randf() < 0.55 and spot_ok(p, r):
			claim(p, r)
			Build.cyl(m, r, h, w3(p, h * 0.5), ROCK.lightened(rng.randf() * 0.1))
			Build.cyl(m, r * 0.6, h * 0.5, w3(p, h + h * 0.25), ROCK, Vector3.ZERO, false))
	for k in 40:
		var p := Vector2(rng.randf_range(-160, 70), rng.randf_range(-170, 130))
		if float(road_dist(p)[0]) > W * 0.5 + 1.5 and not is_water(p):
			glow(Vector3(rng.randf_range(2, 6), 0.03, 0.3), w3(p, 0.02), Color(1.0, 0.4, 0.05), rng.randf() * 180.0, 2.0)
	# lava pool rims
	for r: Rect2 in water.slice(1):
		light(w3(r.get_center(), 1.5), Color(1.0, 0.45, 0.15), 16.0, 2.5)
	board_sign(Vector2(30, -20), Vector2(-1, 0), "DANGER\nACTIVE VOLCANO\nNO SWIMMING", Color(1.0, 0.8, 0.2))


## The rock ramp across the whole west road (heading south), 1.3 m up; the lava channel right after it.
func _ramp() -> void:
	var x := -82.0 * S
	var z0 := RAMP_Z.x * S
	var z1 := RAMP_Z.y * S
	var len := z1 - z0
	Build.ramp(m, W, len, 1.3, Vector3(x, 0.6, (z0 + z1) * 0.5), 180.0, Color(0.32, 0.28, 0.26))
	Build.box(m, Vector3(W, 1.3, 0.3), Vector3(x, 0.65, z1), Color(0.25, 0.22, 0.2))
	for side: float in [-1.0, 1.0]:
		Build.cyl(m, 0.25, 2.0, Vector3(x + side * (W * 0.5 + 0.8), 1.0, z0 - 1.0), Color(0.95, 0.75, 0.2))
	no_scenery.append(Rect2(Vector2(x - W, z0 - 6.0), Vector2(W * 2.0, len + 22.0)))
	light(Vector3(x, 1.0, z1 + 1.0 + CHANNEL * 0.5), Color(1.0, 0.45, 0.15), 14.0, 3.0)


## The volcano itself, off in the middle of the loop: stacked cones, a glowing crater, lava streaks.
func _volcano() -> void:
	var c := Vector2(-40, -30) * S
	claim(c, 34.0)
	Build.cyl(m, 29.0, 4.0, w3(c, 2.0), ROCK)   # (the solid foot; the cone above is out of reach)
	cone(30.0, 5.0, 42.0, w3(c), ROCK.lightened(0.04))
	glow(Vector3(5.0, 0.4, 5.0), w3(c, 42.5), Color(1.0, 0.5, 0.1), 45.0, 4.0)
	light(w3(c, 46.0), Color(1.0, 0.45, 0.15), 40.0, 4.0)
	for k in 6:
		var a := k * TAU / 6.0 + 0.4
		var d := Vector2(cos(a), sin(a))
		for j in 6:
			var rr := 30.0 - 25.0 * (41.0 - j * 6.0) / 42.0 + 0.4   # (on the cone's surface)
			glow(Vector3(1.2, 0.5, 4.5), w3(c + d * rr, 41.0 - j * 6.0), Color(1.0, 0.35, 0.05), rad_to_deg(yaw_of(d)), 2.5)
