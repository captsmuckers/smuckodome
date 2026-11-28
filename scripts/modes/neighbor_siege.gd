extends "res://scripts/modes/mode.gd"
## Teams. Two back yards, one tall fence, THREE garden gnomes each (front, middle, back).
## BUILD (30 s): tape a fort round your gnomes out of boxes, sandbags, planks, doors, bins, a mattress.
## SIEGE: load junk (or a teammate) into the bucket, aim with the CRANK (interact at it, then push the stick toward
## where you want the landing ring), then STOMP the pad (jump on it). The trajectory arc shows the landing.
## Weight on the pad sets the range: each stomper or sandbag lying on the pad = 1.
## 1 = front gnome row, 2 = middle, 3 = back, 4+ = over the back fence.
## Allowance (team money, a nod to Preschool Tech Wars): spend it on two auto-producing "junk machines"
## (SCIENCE FAIR = better ammo, ARTS & CRAFTS = fort supplies + a sprinkler tower) and, with both
## upgraded, SHOW & TELL: a mega shot. Knock all 3 of their gnomes, or more than them by the bell.

const BUILD_TIME := 30.0
const ROUND_TIME := 240.0
const PIVOT_X := 7.0       # catapult pivot distance from the fence
const PIVOT_Y := 1.0
const ARM_PAD := 1.6       # pivot -> pad tip (toward the enemy)
const ARM_BUCKET := 2.2    # pivot -> bucket (away from the enemy)
const REST_R := 17.0       # resting arm angle (pad up, bucket down)
const FIRE_R := -28.0
const STOMP_WINDOW := 0.4
const LAUNCH_ANGLE := 55.0
const RELOAD := 2.5
const FENCE_H := 2.0
const BARRIER_H := 4.0
const AIM_MAX := 32.0      # crank range either side, degrees
const CRANK_SPEED := 24.0  # degrees per second at full stick
const TARGET_Y := 1.3
# Gnomes in yard coordinates: x = distance from the fence, z. Ranges below are tuned to them.
const GNOMES := [Vector2(8.0, -6.0), Vector2(13.0, 6.0), Vector2(17.5, -2.0)]
const GNOME_NAMES := ["FRONT", "MIDDLE", "BACK"]
# Landing distance from the catapult pivot for a weight of 1, 2, 3, 4+ (front, middle, back gnome, long).
const RANGES := [16.16, 20.88, 24.58, 29.0]
const CRANK_SPOT := Vector2(-0.3, 3.3)   # relative to the pivot (x toward the enemy)
# Allowance shop (yard coordinates) and prices.
const SHOP_SCI := Vector2(11.5, -10.3)
const SHOP_ART := Vector2(10.0, 10.3)
const SHOP_SHOW := Vector2(19.3, 8.5)
const TECH_COST := [20, 35, 50]
const SHOW_COST := 40
const INCOME := 1.0          # $ per second per team during the siege (starting rate)
const INVEST := 0.25         # each upgrade bought adds this much income
const DELIVERY := 1.0        # each launched thing that lands in the enemy yard pays this
const BUILD_INCOME := 0.5
const AMMO_CAP := 12         # per yard
const FORT_CAP := 30         # extra fort pieces per yard

var cats: Array = []       # per team: {arm, base, r, swing, cd, stomps, first, aim, carry, crank}
var gnomes: Array = [[], []]
var down: Array = [[false, false, false], [false, false, false]]
var points := [0, 0]
var money := [0.0, 0.0]
var income := [INCOME, INCOME]   # $ per second; every upgrade raises it (invest to earn)
var sci := [0, 0]          # SCIENCE FAIR level 0-3
var art := [0, 0]          # ARTS & CRAFTS level 0-3
var _build_t := BUILD_TIME
var _clock := 0.0
var _prev_b := {}
var _gnome_touch: Array = []    # per team, per gnome: [peer, time]
var _last_shot := [{}, {}]      # per team: {"t", "by"}
var _sci_t := [4.0, 4.0]
var _art_t := [6.0, 6.0]
var _spray_t := [0.0, 0.0]
var _winner := -1
var _flying: Array = []    # [body, launch time, team, shot id]
var _shot_id := 0
var _crank_m := {}         # peer -> last move read while cranking
# awards
var gnome_kills := {}
var hand_delivered := {}
var own_goals := {}
var air_miles := {}
var tapes := {}
var rips := {}
var shots := {}
var catches := {}
var blocks := {}
var aimers := {}
var spenders := {}
var sprayed := {}
var robot_kills := [0, 0]


func _init() -> void:
	cam_dist = 11.0
	cam_pitch = -30.0
	title = "NEIGHBOR SIEGE"
	blurb = "BUILD a fort round your 3 gnomes (hold junk against junk + interact = tape). Then load the bucket,\naim it with the CRANK (interact, then push the stick), and jump on the pad to STOMP. Weight on the pad = range."
	time_left = ROUND_TIME
	kill_y = -6.0
	allow_tape = true
	tape_flex_deg = 5.0
	cam_focus = Vector3(0, 0, 0)
	cam_offset = Vector3(0, 24, 19)


# ------------------------------------------------------------------ geometry (same on every peer)

## RED is on -x and fires toward +x. f = direction toward the enemy.
func _f(t: int) -> float:
	return 1.0 if t == 0 else -1.0


## Yard coordinates (x = distance from the fence) -> world.
func _yard(t: int, v: Vector2, y := 0.0) -> Vector3:
	return Vector3(-_f(t) * v.x, y, v.y)


func _pivot(t: int) -> Vector3:
	return Vector3(-_f(t) * PIVOT_X, PIVOT_Y, 0)


func _base_yaw(t: int) -> float:
	return 0.0 if t == 0 else PI


func _gnome_home(t: int, i: int) -> Vector3:
	return _yard(t, GNOMES[i], 1.0)


func _crank_pos(t: int) -> Vector3:
	return _pivot(t) + Vector3(_f(t) * CRANK_SPOT.x, -PIVOT_Y, CRANK_SPOT.y)


func _dir(yaw: float) -> Vector3:
	return Vector3(cos(yaw), 0, -sin(yaw))


func _arm_xf_y(t: int, yaw: float, r_deg: float) -> Transform3D:
	return Transform3D(Basis(Vector3.UP, yaw) * Basis(Vector3(0, 0, 1), deg_to_rad(r_deg)), _pivot(t))


func _rest_bucket(t: int, yaw: float) -> Vector3:
	return _arm_xf_y(t, yaw, REST_R) * Vector3(-ARM_BUCKET, 0.3, 0)


func _rest_pad(t: int, yaw: float) -> Vector3:
	return _arm_xf_y(t, yaw, REST_R) * Vector3(ARM_PAD - 0.45, 0.2, 0)


func _range(w: int) -> float:
	return RANGES[clampi(w, 1, 4) - 1]


## The shot for a given aim and weight: [start, velocity, landing point, flight time]. Deterministic,
## so the arc every peer draws is exactly where the junk goes.
func _shot(t: int, yaw: float, w: int) -> Array:
	var from := _rest_bucket(t, yaw)
	var dir := _dir(yaw)
	var target := _pivot(t) + dir * _range(w)
	target.y = TARGET_Y
	var flat := Vector3(target.x - from.x, 0, target.z - from.z)
	var d := flat.length()
	var th := deg_to_rad(LAUNCH_ANGLE)
	var g := _g()
	var dy := target.y - from.y
	var den := 2.0 * cos(th) * cos(th) * (d * tan(th) - dy)
	var v := sqrt(g * d * d / maxf(den, 0.1))
	var vel := flat.normalized() * v * cos(th) + Vector3.UP * v * sin(th)
	return [from, vel, target, d / (v * cos(th))]


func _g() -> float:
	return ProjectSettings.get_setting("physics/3d/default_gravity", 9.8)


func _near2(a: Vector3, b: Vector3, r: float) -> bool:
	return Vector2(a.x - b.x, a.z - b.z).length() < r


func _on_pad_at(pos: Vector3, pad: Vector3, lo := -0.2, hi := 1.8) -> bool:
	var d: Vector3 = pos - pad
	return Vector2(d.x, d.z).length() < 0.95 and d.y > lo and d.y < hi


func spawn_data(pid: int) -> Dictionary:
	return team_spawn_data(pid)


func spawn_point(pid: int, idx: int) -> Vector3:
	var t := team_of(pid)
	return _yard(t, Vector2(5.0 + (idx % 2) * 1.3, 3.8 + (idx / 2 % 3) * 1.3), 1.3)


func build_static() -> void:
	Build.box(self, Vector3(42, 1, 24), Vector3(0, -0.5, 0), GRASS)
	# The fence. Props hit it, players can never get past it on foot.
	var fence := Color(0.7, 0.55, 0.38)
	Build.box(self, Vector3(0.2, FENCE_H, 24), Vector3(0, FENCE_H * 0.5, 0), fence)
	for i in 13:
		Build.box(self, Vector3(0.3, FENCE_H + 0.3, 0.15), Vector3(0, (FENCE_H + 0.3) * 0.5, -11.5 + i * 1.92), fence.darkened(0.25))
	Build.barrier(self, Vector3(0.6, BARRIER_H, 24), Vector3(0, BARRIER_H * 0.5, 0))
	# Yard edges: low fences you can fall over.
	for z in [-12.0, 12.0]:
		Build.fence_wall(self, Vector3(42, 0.8, 0.15), Vector3(0, 0.4, z))
	for x in [-21.0, 21.0]:
		Build.fence_wall(self, Vector3(0.15, 0.8, 24), Vector3(x, 0.4, 0))
	var gold := Color(1, 0.9, 0.4)
	for t in 2:
		var f := _f(t)
		var pv := _pivot(t)
		var col: Color = TEAM_COLORS[t]
		Build.label(self, TEAM_NAMES[t] + " YARD", _yard(t, Vector2(12, -9), 4.5), 100, col)
		# Launch deck next to the pad, with a ramp up from the fence side.
		Build.box(self, Vector3(1.7, 1.45, 3.4), Vector3(pv.x + f * 2.55, 0.725, 0), WOOD)
		Build.ramp(self, 2.0, 2.8, 1.45, Vector3(pv.x + f * 4.8, 0.725, 0), 90.0 if f > 0 else -90.0, WOOD.lightened(0.1))
		Build.label(self, "STOMP\n(jump here together)", Vector3(pv.x + f * 1.4, 3.1, 0), 40, gold)
		Build.label(self, "LOAD", Vector3(pv.x - f * ARM_BUCKET, 2.4, -1.3), 40, gold)
		# The crank: a post with a wheel beside the catapult.
		var cp := _crank_pos(t)
		Build.box(self, Vector3(0.2, 1.1, 0.2), cp + Vector3(0, 0.55, -0.6), DARK_WOOD)
		Build.cyl(self, 0.38, 0.08, cp + Vector3(0, 1.15, -0.6), col.darkened(0.2), Vector3(90, 0, 0), false)
		Build.box(self, Vector3(0.08, 0.5, 0.08), cp + Vector3(0, 1.15, -0.45), WHITE, Vector3.ZERO, false)
		Build.box(self, Vector3(1.4, 0.02, 1.4), cp + Vector3(0, 0.01, 0), col.darkened(0.45), Vector3.ZERO, false)
		Build.label(self, "CRANK\n(aim)", cp + Vector3(0, 2.1, -0.6), 40, gold)
		# Three gnome birdbaths.
		for i in 3:
			var gh := _gnome_home(t, i)
			Build.cyl(self, 0.18, 0.9, Vector3(gh.x, 0.45, gh.z), WHITE)
			Build.cyl(self, 0.6, 0.12, Vector3(gh.x, 0.94, gh.z), WHITE)
			Build.box(self, Vector3(3.0, 0.02, 3.0), Vector3(gh.x, 0.01, gh.z), col.darkened(0.3), Vector3.ZERO, false)
		# Allowance shop pads.
		for s in [[SHOP_SCI, "SCIENCE FAIR\n(better ammo)", Color(0.35, 0.8, 1.0)],
				[SHOP_ART, "ARTS & CRAFTS\n(fort supplies)", Color(1.0, 0.55, 0.85)],
				[SHOP_SHOW, "SHOW & TELL\n(mega shot)", Color(1.0, 0.85, 0.2)]]:
			var sp := _yard(t, s[0])
			Build.cyl(self, 0.9, 0.06, sp + Vector3(0, 0.03, 0), s[2], Vector3.ZERO, false)
			_shop_labels[t].append(Build.label(self, s[1], sp + Vector3(0, 1.9, 0), 52, s[2]))
	# Kenney neighbourhood around the play area (visual only)
	Build.surround(self, Vector3(0, 0, 0), Vector2(21, 12), 17, "nwe")
	if not Net.dedicated:
		_build_arcs()


func server_start() -> void:
	for t in 2:
		var y := _base_yaw(t)
		var arm = game.spawn("kinematic", _arm_xf_y(t, y, REST_R), {"parts": [
			{"size": Vector3(ARM_PAD + ARM_BUCKET, 0.14, 0.5), "offset": Vector3((ARM_PAD - ARM_BUCKET) * 0.5, 0.0, 0), "color": WOOD},
			{"size": Vector3(0.9, 0.08, 1.0), "offset": Vector3(ARM_PAD - 0.45, 0.1, 0), "color": TEAM_COLORS[t]},
			{"size": Vector3(1.1, 0.1, 1.2), "offset": Vector3(-ARM_BUCKET, 0.1, 0), "color": DARK_WOOD},
			{"size": Vector3(0.1, 0.45, 1.2), "offset": Vector3(-ARM_BUCKET - 0.55, 0.32, 0), "color": DARK_WOOD},
			{"size": Vector3(0.1, 0.25, 1.2), "offset": Vector3(-ARM_BUCKET + 0.55, 0.22, 0), "color": DARK_WOOD},
			{"size": Vector3(1.1, 0.35, 0.1), "offset": Vector3(-ARM_BUCKET, 0.27, 0.6), "color": DARK_WOOD},
			{"size": Vector3(1.1, 0.35, 0.1), "offset": Vector3(-ARM_BUCKET, 0.27, -0.6), "color": DARK_WOOD},
		]})
		arm.sync_to_physics = false   # teleporting the arm must not sweep people across the yard
		arm.global_transform = _arm_xf_y(t, y, REST_R)
		# Turntable: the frame turns with the crank (visual; the arm carries the collision).
		var base = game.spawn("kinematic", Transform3D(Basis(Vector3.UP, y), Vector3(_pivot(t).x, 0, 0)), {"parts": [
			{"shape": "cyl", "radius": 0.9, "height": 0.12, "offset": Vector3(0, 0.06, 0), "color": DARK_WOOD.lightened(0.15), "nocol": true},
			{"size": Vector3(0.3, PIVOT_Y, 0.2), "offset": Vector3(0, PIVOT_Y * 0.5 - 0.1, 0.75), "color": DARK_WOOD, "nocol": true},
			{"size": Vector3(0.3, PIVOT_Y, 0.2), "offset": Vector3(0, PIVOT_Y * 0.5 - 0.1, -0.75), "color": DARK_WOOD, "nocol": true},
			{"shape": "cyl", "radius": 0.07, "height": 1.7, "offset": Vector3(0, PIVOT_Y, 0), "rot": Vector3(90, 0, 0), "color": Color(0.5, 0.5, 0.55), "nocol": true},
		]})
		base.sync_to_physics = false
		cats.append({"arm": arm, "base": base, "r": REST_R, "swing": 0.0, "cd": 0.0, "stomps": [], "first": -1.0, "aim": 0.0, "carry": [], "crank": 0})
		var touch: Array = []
		for i in 3:
			touch.append([0, -10.0])
			gnomes[t].append(game.spawn("prop", _gnome_home(t, i) + Vector3(0, 0.5, 0), {"name": "%s %s Gnome" % [TEAM_NAMES[t].capitalize(), GNOME_NAMES[i].capitalize()],
				"parts": [
					{"shape": "cyl", "radius": 0.26, "height": 0.5, "color": Color(0.3, 0.45, 0.9) if t == 1 else Color(0.25, 0.6, 0.3)},
					{"shape": "sphere", "radius": 0.2, "offset": Vector3(0, 0.38, 0), "color": Color(1, 0.8, 0.65)},
					{"shape": "sphere", "radius": 0.17, "offset": Vector3(0, 0.25, -0.12), "color": WHITE, "nocol": true},
					{"shape": "cyl", "radius": 0.15, "height": 0.4, "offset": Vector3(0, 0.68, 0), "color": TEAM_COLORS[t]},
				], "mass": 12.0, "nograb": true, "fragility": 0.0, "friction": 0.9, "label_h": 1.3}))
		_gnome_touch.append(touch)
		_fort_kit(t)
		for i in 6:
			_ammo(t, AMMO_JUNK[i % AMMO_JUNK.size()] if i % 2 == 0 else AMMO_TIER1[i % AMMO_TIER1.size()])
	_sync_flags()


# ------------------------------------------------------------------ fort pieces

const FORT := {
	"box": {"name": "", "size": Vector3(0.9, 0.9, 0.9), "color": Color(0.78, 0.62, 0.4), "mass": 3.0, "model": "furniture/cardboardBoxClosed"},
	"sandbag": {"name": "", "size": Vector3(0.75, 0.32, 0.45), "color": Color(0.72, 0.62, 0.42), "mass": 25.0, "friction": 1.0, "sandbag": true},
	"plank": {"name": "", "size": Vector3(2.4, 0.12, 0.4), "color": WOOD, "mass": 10.0},
	"door": {"name": "", "size": Vector3(2.0, 0.08, 0.9), "color": Color(0.9, 0.9, 0.85), "mass": 16.0},
	"bin": {"name": "", "shape": "cyl", "radius": 0.35, "height": 0.9, "color": Color(0.3, 0.4, 0.35), "mass": 8.0, "model": "furniture/trashcan"},
	"lid": {"name": "Trash-can lid", "parts": [
		{"shape": "cyl", "radius": 0.42, "height": 0.05, "rot": Vector3(90, 0, 0), "color": Color(0.55, 0.6, 0.58)},
		{"size": Vector3(0.22, 0.06, 0.08), "offset": Vector3(0, 0, 0.06), "color": Color(0.3, 0.33, 0.32), "nocol": true},
	], "mass": 2.0, "shield": true},
	"mattress": {"name": "Bouncy mattress", "size": Vector3(1.0, 0.3, 2.0), "color": Color(0.9, 0.9, 1.0), "mass": 18.0, "bounce": 0.9, "model": "furniture/bedSingle"},
}


func _piece(t: int, kind: String, pos: Vector3, from_sky := false) -> Node3D:
	var d: Dictionary = FORT[kind].duplicate(true)
	d["fragility"] = 0.0
	var p = game.spawn("prop", pos + (Vector3.UP * 5.0 if from_sky else Vector3.ZERO), d)
	p.set_meta("fort", t)
	if d.get("sandbag", false):
		p.set_meta("sandbag", true)
	if d.get("shield", false):
		p.set_meta("shield", true)
	return p


func _fort_kit(t: int) -> void:
	for i in 3:
		var g := _gnome_home(t, i)
		var toward := Vector3(_f(t), 0, 0)   # the enemy side
		_piece(t, "box", g + toward * 1.6 + Vector3(0, -0.5, -0.6))
		_piece(t, "box", g + toward * 1.6 + Vector3(0, -0.5, 0.6))
		_piece(t, "sandbag", g + toward * 1.0 + Vector3(0, -0.8, 1.5))
	for i in 3:
		_piece(t, "plank", _yard(t, Vector2(15.5, 9.0), 0.15 + i * 0.14))
	for i in 2:
		_piece(t, "door", _yard(t, Vector2(5.5, -9.0 + i * 1.2), 0.1))
		_piece(t, "bin", _yard(t, Vector2(16.0, -6.0 + i * 1.0), 0.5))
		_piece(t, "sandbag", _yard(t, Vector2(PIVOT_X + 2.6, -2.4 - i * 0.6), 0.2))
	_piece(t, "lid", _yard(t, Vector2(4.5, 6.0), 0.4))
	_piece(t, "mattress", _yard(t, Vector2(10.0, -7.5), 0.2))


func _count(t: int, meta: String) -> int:
	var n := 0
	for e in game.entities.values():
		if is_instance_valid(e) and e.has_meta(meta) and e.get_meta(meta) is int and int(e.get_meta(meta)) == t:
			n += 1
	return n


# ------------------------------------------------------------------ ammo

const AMMO := {
	"block": {"name": "", "size": Vector3(0.45, 0.22, 0.22), "color": Color(0.6, 0.6, 0.62), "mass": 15.0},
	"tire": {"name": "", "shape": "cyl", "radius": 0.35, "height": 0.25, "rot": Vector3(90, 0, 0), "color": Color(0.1, 0.1, 0.1), "mass": 9.0, "bounce": 0.5, "model": "car/debris-tire"},
	"flamingo": {"name": "", "parts": [
		{"shape": "cyl", "radius": 0.03, "height": 0.6, "color": Color(0.2, 0.2, 0.2)},
		{"size": Vector3(0.35, 0.2, 0.12), "offset": Vector3(0, 0.38, 0), "color": Color(1, 0.4, 0.7)},
		{"shape": "cyl", "radius": 0.03, "height": 0.3, "offset": Vector3(0.15, 0.55, 0), "color": Color(1, 0.4, 0.7), "nocol": true},
	], "mass": 2.0},
	"recliner": {"name": "", "size": Vector3(0.9, 0.9, 0.9), "color": Color(0.5, 0.3, 0.25), "mass": 30.0, "model": "furniture/loungeChair"},
	"melon": {"name": "Watermelon", "shape": "sphere", "radius": 0.26, "color": Color(0.2, 0.55, 0.2), "mass": 6.0, "model": "food/watermelon", "boom": "melon"},
	"balloon": {"name": "Water balloon", "shape": "sphere", "radius": 0.22, "color": Color(0.3, 0.6, 1.0, 0.85), "mass": 1.5, "boom": "balloon"},
	"bowling": {"name": "Bowling ball", "shape": "sphere", "radius": 0.2, "color": Color(0.12, 0.1, 0.3), "mass": 12.0, "boom": "bowling"},
	"firework": {"name": "Firework", "parts": [
		{"shape": "cyl", "radius": 0.09, "height": 0.55, "color": Color(0.9, 0.15, 0.15)},
		{"shape": "cyl", "radius": 0.02, "height": 0.25, "offset": Vector3(0, 0.38, 0), "color": Color(0.9, 0.85, 0.5), "nocol": true},
	], "mass": 2.0, "boom": "firework"},
	"robot": {"name": "Wind-up robot", "parts": [
		{"size": Vector3(0.4, 0.45, 0.3), "offset": Vector3(0, 0.1, 0), "color": Color(0.75, 0.78, 0.82)},
		{"size": Vector3(0.3, 0.22, 0.25), "offset": Vector3(0, 0.45, 0), "color": Color(0.85, 0.85, 0.9)},
		{"shape": "cyl", "radius": 0.12, "height": 0.04, "offset": Vector3(0, 0.15, 0.17), "rot": Vector3(90, 0, 0), "color": Color(0.95, 0.75, 0.2), "nocol": true},
		{"size": Vector3(0.08, 0.08, 0.02), "offset": Vector3(0.07, 0.48, -0.13), "color": Color(1, 0.2, 0.2), "nocol": true},
		{"size": Vector3(0.08, 0.08, 0.02), "offset": Vector3(-0.07, 0.48, -0.13), "color": Color(1, 0.2, 0.2), "nocol": true},
	], "mass": 6.0, "friction": 0.4, "lock_tilt": true, "robot": true},
	"toilet": {"name": "THE TOILET", "size": Vector3(0.7, 0.8, 0.9), "color": WHITE, "mass": 30.0, "model": "furniture/toilet", "boom": "toilet"},
}
const AMMO_JUNK := ["block", "tire", "flamingo", "block", "tire", "recliner"]
const AMMO_TIER1 := ["melon", "balloon"]
const AMMO_TIER2 := ["bowling", "robot"]
const AMMO_TIER3 := ["firework"]


## Science Fair level decides what the junk machine drops.
func _ammo_pool(t: int) -> Array:
	var pool: Array = ["block", "tire", "flamingo"]
	if sci[t] >= 1:
		pool += AMMO_TIER1 + AMMO_TIER1
	if sci[t] >= 2:
		pool += AMMO_TIER2 + AMMO_TIER2
	if sci[t] >= 3:
		pool += AMMO_TIER3 + AMMO_TIER3 + AMMO_TIER3
	return pool


func _ammo(t: int, kind: String, from_sky := false, at = null) -> Node3D:
	var d: Dictionary = AMMO[kind].duplicate(true)
	d["fragility"] = 0.0
	var pos: Vector3 = at if at != null else _yard(t, Vector2(PIVOT_X + ARM_BUCKET + 1.6 + randi() % 2 * 0.9, randf_range(-2.4, 2.4)), 0.4)
	if from_sky:
		pos.y += 6.0
	var p = game.spawn("prop", pos, d)
	p.set_meta("ammo", t)
	if d.get("robot", false):
		p.set_meta("robot", 0.0)   # seconds marched so far
	if d.has("boom"):
		p.set_meta("boom", d["boom"])
		p.contact_monitor = true
		p.max_contacts_reported = 4
		p.body_entered.connect(_ammo_contact.bind(p))
	return p


## Special ammo goes off when it hits something after a catapult launch or a throw.
func _ammo_contact(body: Node, p) -> void:
	if not is_instance_valid(p) or p.get("dead") or not p.has_meta("boom"):
		return
	var live: bool = p.has_meta("live")
	var thrown: bool = p.get_meta("was_held", false) and int(p.get_meta("grabbers", 0)) == 0
	if not live and not thrown:
		return
	if p.last_v.length() < 4.0:
		return
	if body is AnimatableBody3D:
		return
	if body.has_meta("live") and body.get_meta("live") == p.get_meta("live"):
		return   # its shot-mates in the air
	var by: int = p.get_meta("last_toucher", 0)
	var kind: String = p.get_meta("boom")
	if kind == "bowling":
		if body is RigidBody3D and not body.has_meta("is_player"):
			if int(body.get_meta("taped", 0)) > 0:
				game.untape(body, by)
				game.announce("STRIKE! A bowling ball smashed through the fort")
			body.apply_central_impulse(p.last_v * p.mass * 1.5)
			game.fx("poof", p.global_position, 0.8)
		return
	_burst(kind, p.global_position, by)
	if kind == "toilet":
		p.remove_meta("live")
		p.remove_meta("boom")
		return
	p.dead = true
	game.despawn(p.eid)


func _burst(kind: String, pos: Vector3, by: int) -> void:
	var radius := 1.4
	var push := 5.0
	var knock_t := 1.6
	var untape_r := 0.0
	match kind:
		"melon":
			game.fx("splat", pos, 1.8)
		"balloon":
			radius = 2.6
			push = 3.5
			knock_t = 1.2
			game.fx("splash", pos, 2.0)
		"firework":
			radius = 3.0
			push = 8.0
			knock_t = 1.8
			untape_r = 2.0
			game.fx("boom", pos, 1.0)
			game.fx("fire", pos + Vector3.UP * 0.5, 1.2)
		"toilet":
			radius = 4.5
			push = 10.0
			knock_t = 2.2
			untape_r = 4.0
			game.fx("boom", pos, 2.2)
			game.fx("splash", pos, 3.5)
			game.announce("THE TOILET HAS LANDED", true)
	var q := PhysicsShapeQueryParameters3D.new()
	var s := SphereShape3D.new()
	s.radius = radius
	q.shape = s
	q.transform = Transform3D(Basis(), pos)
	var seen := {}
	var knocked: Array = []
	for h in get_world_3d().direct_space_state.intersect_shape(q, 48):
		var b = h["collider"]
		if not (b is RigidBody3D) or seen.has(b) or b.freeze:
			continue
		seen[b] = true
		var away: Vector3 = b.global_position - pos
		away.y = 0.0
		var out := (away.normalized() if away.length() > 0.05 else Vector3.ZERO) * push + Vector3.UP * push * 0.5
		if b.has_meta("is_player"):
			if b.vehicle != null or _shielded(b):
				continue
			b.knock(knock_t)
			b.apply_central_impulse(out * b.mass)
			knocked.append(b.pname)
		else:
			if untape_r > 0.0 and away.length() < untape_r and int(b.get_meta("taped", 0)) > 0:
				game.untape(b, by)
			b.apply_central_impulse(out * minf(b.mass, 40.0) * 0.6)
			if by != 0:
				b.set_meta("last_toucher", by)
	if knocked.size() >= 2 and kind != "toilet":
		game.announce("%s took out %d people!" % [kind.capitalize(), knocked.size()])


## Holding a trash-can lid: splashes don't knock you over and you can bat incoming junk away.
func _shielded(p) -> bool:
	return p.grab_target != null and is_instance_valid(p.grab_target) and p.grab_target.has_meta("shield")


# ------------------------------------------------------------------ catapults

func _yaw(t: int) -> float:
	return _base_yaw(t) + deg_to_rad(cats[t].aim)


func _pad_pos(t: int) -> Vector3:
	return cats[t].arm.global_transform * Vector3(ARM_PAD - 0.45, 0.2, 0)


func _on_pad(p, t: int) -> bool:
	return _on_pad_at(p.global_position, _pad_pos(t))


func _bags_on_pad(t: int) -> Array:
	var out: Array = []
	var pad := _rest_pad(t, _yaw(t))
	for e in game.entities.values():
		if is_instance_valid(e) and e.has_meta("sandbag") and not e.freeze and int(e.get_meta("grabbers", 0)) == 0 \
				and _on_pad_at(e.global_position, pad, -0.5, 1.2):
			out.append(e)
	return out


func _stomp_tick(dt: float) -> void:
	for p in players():
		var b: int = game.inputs.get(p.peer_id, {}).get("b", 0)
		var pressed: int = b & ~int(_prev_b.get(p.peer_id, 0))
		_prev_b[p.peer_id] = b
		if p.knocked > 0.0 or p.vehicle != null:
			continue
		if pressed & 8:
			_use_pressed(p)
		if not (pressed & 1):
			continue
		for t in 2:
			if _on_pad(p, t):
				var c: Dictionary = cats[t]
				if _build_t > 0.0:
					game.announce("Catapults unlock in %d s. BUILD!" % int(ceil(_build_t)))
				elif c.cd <= 0.0 and not c.stomps.has(p.peer_id):
					c.stomps.append(p.peer_id)
					if c.first < 0.0:
						c.first = _clock
	for t in 2:
		var c: Dictionary = cats[t]
		c.cd = maxf(0.0, c.cd - dt)
		if c.first >= 0.0 and _clock - c.first >= STOMP_WINDOW:
			_fire(t, c.stomps.duplicate())
			c.stomps.clear()
			c.first = -1.0
		# Arm animation: snap forward, ease back.
		if c.swing > 0.0:
			c.swing = maxf(0.0, c.swing - dt)
			var k: float = 1.0 - c.swing / 1.8
			if k < 0.12:
				c.r = lerpf(REST_R, FIRE_R, k / 0.12)
			else:
				c.r = lerpf(FIRE_R, REST_R, smoothstep(0.35, 1.0, k))
			if k > 0.35:
				c.arm.collision_layer = 1
		c.arm.global_transform = _arm_xf_y(t, _yaw(t), c.r)
		c.base.global_transform = Transform3D(Basis(Vector3.UP, _yaw(t)), Vector3(_pivot(t).x, 0, 0))
		# Sandbags ride the pad through the swing, so the counterweight stays put.
		for cw in c.carry:
			if is_instance_valid(cw[0]):
				cw[0].global_transform = c.arm.global_transform * cw[1]
		if c.swing <= 0.0 and not c.carry.is_empty():
			for cw in c.carry:
				if is_instance_valid(cw[0]):
					cw[0].freeze = false
					cw[0].linear_velocity = Vector3.ZERO
					cw[0].angular_velocity = Vector3.ZERO
			c.carry.clear()


func _use_pressed(p) -> void:
	if p.grab_target != null:
		return
	for t in 2:
		var c: Dictionary = cats[t]
		if c.crank == p.peer_id:
			_crank_off(t)
			return
		if c.crank == 0 and _near2(p.global_position, _crank_pos(t), 1.1):
			c.crank = p.peer_id
			_crank_m.erase(p.peer_id)
			var mine := team_of(p.peer_id) == t
			game.announce("%s is at the %s crank%s" % [p.pname, TEAM_NAMES[t], "" if mine else " (sabotage!)"])
			return
		var shop := _shop_at(p.global_position, t)
		if shop != "":
			_buy(t, shop, p.peer_id)
			return


func _crank_off(t: int) -> void:
	cats[t].crank = 0


func _crank_tick(dt: float) -> void:
	for t in 2:
		var c: Dictionary = cats[t]
		if c.crank == 0:
			continue
		var p = game.players_by_peer.get(c.crank)
		if p == null or not is_instance_valid(p) or p.knocked > 0.0 or p.grab_target != null or p.vehicle != null \
				or not _near2(p.global_position, _crank_pos(t), 1.8):
			_crank_off(t)
			continue
		var inp: Dictionary = game.inputs.get(p.peer_id, {})
		if inp.get("b", 0) & 1:
			_crank_off(t)
			continue
		# The stick pushes the landing ring around (camera-relative), and doesn't walk you away.
		var m: Vector2 = inp.get("m", Vector2.ZERO)
		if inp.has("_crank"):
			m = _crank_m.get(p.peer_id, Vector2.ZERO)
		else:
			_crank_m[p.peer_id] = m
			inp["_crank"] = true
		inp["m"] = Vector2.ZERO
		var y := _yaw(t)
		var side := Vector3(-sin(y), 0, -cos(y))   # d(dir)/d(yaw)
		var rate := Vector3(m.x, 0, m.y).dot(side)
		if absf(rate) > 0.05:
			c.aim = clampf(c.aim + rate * CRANK_SPEED * dt, -AIM_MAX, AIM_MAX)
			aimers[p.peer_id] = aimers.get(p.peer_id, 0.0) + dt
		var spot := _crank_pos(t)
		var hv := Vector3(spot.x - p.global_position.x, 0, spot.z - p.global_position.z) * 6.0
		p.linear_velocity = Vector3(hv.x, p.linear_velocity.y, hv.z)
		p.facing = Vector3(0, 0, -1)


func _fire(t: int, by: Array) -> void:
	var c: Dictionary = cats[t]
	var bags := _bags_on_pad(t)
	var n := by.size()
	var w := n + bags.size()
	var sh := _shot(t, _yaw(t), w)
	var from: Vector3 = sh[0]
	var vel: Vector3 = sh[1]
	_shot_id += 1
	var q := PhysicsShapeQueryParameters3D.new()
	var s := SphereShape3D.new()
	s.radius = 0.95
	q.shape = s
	q.transform = Transform3D(Basis(), from + Vector3.UP * 0.35)
	var flown := 0
	var seen := {}
	var all_gnomes: Array = gnomes[0] + gnomes[1]
	for h in get_world_3d().direct_space_state.intersect_shape(q, 32):
		var body = h["collider"]
		if not (body is RigidBody3D) or seen.has(body) or body.freeze or all_gnomes.has(body):
			continue
		seen[body] = true
		if body.has_meta("is_player"):
			if body.vehicle != null:
				continue
			body.knock(3.0)
			air_miles[body.peer_id] = air_miles.get(body.peer_id, 0) + 1
			game.announce("%s is AIR MAIL!" % body.pname, true)
		else:
			if int(body.get_meta("grabbers", 0)) > 0:
				continue
			game.untape(body)
			body.set_meta("last_toucher", by[0] if n > 0 else 0)
		body.set_meta("live", _shot_id)
		body.set_meta("live_team", t)
		body.linear_damp_mode = RigidBody3D.DAMP_MODE_REPLACE
		body.linear_damp = 0.0
		_flying.append([body, _clock, t])
		body.linear_velocity = vel
		body.angular_velocity = Vector3(randf_range(-4, 4), randf_range(-4, 4), randf_range(-4, 4))
		body.last_v = body.linear_velocity
		flown += 1
	for pid in by:
		shots[pid] = shots.get(pid, 0) + 1
		var p = game.players_by_peer.get(pid)
		if p != null and is_instance_valid(p):
			p.apply_central_impulse(Vector3.DOWN * 2.0 * p.mass)
	c.carry.clear()
	for bag in bags:
		bag.freeze_mode = RigidBody3D.FREEZE_MODE_KINEMATIC
		bag.freeze = true
		c.carry.append([bag, c.arm.global_transform.affine_inverse() * bag.global_transform])
	_last_shot[t] = {"t": _clock, "by": by}
	c.swing = 1.8
	c.cd = RELOAD
	c.arm.collision_layer = 0   # don't bat the payload while it swings
	game.fx("poof", from, 1.0 + w * 0.3)
	var how: String = ["", "FRONT ROW", "MIDDLE ROW", "BACK ROW", "WAY LONG"][mini(w, 4)]
	var extra := " (+%d sandbag%s)" % [bags.size(), "" if bags.size() == 1 else "s"] if bags.size() > 0 else ""
	if flown == 0:
		game.announce("%s fired an empty bucket. Load it first!" % TEAM_NAMES[t])
	else:
		game.announce("%s: %d-stomp%s launch! %s" % [TEAM_NAMES[t], n, extra, how])


## Launched stuff flies without drag (so the arc is honest) until it lands; fireworks pop on a fuse.
func _flight_tick() -> void:
	var keep: Array = []
	for fl in _flying:
		var b = fl[0]
		if not is_instance_valid(b) or b.get("dead"):
			continue
		var age: float = _clock - float(fl[1])
		if b.get_meta("boom", "") == "firework" and age > 3.4 and b.has_meta("live"):
			_burst("firework", b.global_position, b.get_meta("last_toucher", 0))
			b.dead = true
			game.despawn(b.eid)
			continue
		if age > 0.5 and (b.linear_velocity.length() < 3.0 or age > 6.0):
			_landed(b)
			continue
		if b.has_meta("live") and age > 0.3 and _defend(b, int(fl[2])):
			continue
		keep.append(fl)
	_flying = keep


func _landed(b) -> void:
	if b.has_meta("is_player"):
		b.linear_damp_mode = RigidBody3D.DAMP_MODE_COMBINE
		b.linear_damp = 0.0
	else:
		b.linear_damp_mode = RigidBody3D.DAMP_MODE_COMBINE
		b.linear_damp = float(b.data.get("damp", 0.05))
	if b.has_meta("live"):
		b.remove_meta("live")
		# Delivery pay: junk (or a teammate) that lands in the enemy yard earns allowance.
		var lt: int = b.get_meta("live_team", -1)
		if lt >= 0 and (b.global_position.x > 0.5) == (lt == 0) and absf(b.global_position.x) < 21.0 and absf(b.global_position.z) < 12.0:
			money[lt] += DELIVERY * (2.0 if b.has_meta("is_player") else 1.0)


## Defenders: grab (hold the button) right as junk arrives to CATCH it; a trash-can lid bats it away.
## Returns true when the body stops flying.
func _defend(b, launch_team: int) -> bool:
	if b.has_meta("is_player"):
		return false
	var bp: Vector3 = b.global_position
	for p in players():
		if p.knocked > 0.0 or p.vehicle != null or team_of(p.peer_id) == launch_team:
			continue
		var d: float = bp.distance_to(p.global_position + Vector3.UP * 0.3)
		if _shielded(p):
			var lid = p.grab_target
			var n: Vector3 = bp - lid.global_position
			if n.length() < 1.3 and b.linear_velocity.dot(n) < 0.0:
				b.linear_velocity = b.linear_velocity.bounce(n.normalized()) * 0.45
				b.last_v = b.linear_velocity
				blocks[p.peer_id] = blocks.get(p.peer_id, 0) + 1
				money[team_of(p.peer_id)] += 2.0
				game.fx("poof", bp, 0.8)
				game.announce("BLOCKED by %s's trash-can lid!" % p.pname)
				_landed(b)
				return true
			continue
		var held: int = game.inputs.get(p.peer_id, {}).get("b", 0)
		if (held & 2) and p.grab_target == null and d < 1.7:
			b.linear_velocity = p.linear_velocity
			b.angular_velocity = Vector3.ZERO
			b.last_v = b.linear_velocity
			_landed(b)
			p._grab(b)
			catches[p.peer_id] = catches.get(p.peer_id, 0) + 1
			money[team_of(p.peer_id)] += 3.0
			game.announce("CAUGHT by %s! Throw it back!" % p.pname)
			return true
	return false


# ------------------------------------------------------------------ allowance & junk machines

func _shop_at(pos: Vector3, t: int) -> String:
	if _near2(pos, _yard(t, SHOP_SCI), 1.0):
		return "sci"
	if _near2(pos, _yard(t, SHOP_ART), 1.0):
		return "art"
	if _near2(pos, _yard(t, SHOP_SHOW), 1.0):
		return "show"
	return ""


func _buy(t: int, what: String, pid: int) -> bool:
	if team_of(pid) != t:
		game.announce("That's the %s shop. Spend your own allowance!" % TEAM_NAMES[t])
		return false
	var cost := 0
	match what:
		"sci":
			if sci[t] >= 3:
				game.announce("SCIENCE FAIR is maxed out")
				return false
			cost = TECH_COST[sci[t]]
		"art":
			if art[t] >= 3:
				game.announce("ARTS & CRAFTS is maxed out")
				return false
			cost = TECH_COST[art[t]]
		"show":
			if sci[t] < 2 or art[t] < 2:
				game.announce("SHOW & TELL needs SCIENCE FAIR 2 and ARTS & CRAFTS 2")
				return false
			cost = SHOW_COST
	if money[t] < cost:
		game.announce("%s needs $%d (has $%d)" % [TEAM_NAMES[t], cost, int(money[t])])
		return false
	money[t] -= cost
	income[t] += INVEST
	spenders[pid] = spenders.get(pid, 0) + cost
	match what:
		"sci":
			sci[t] += 1
			game.announce("%s bought SCIENCE FAIR %d: %s" % [TEAM_NAMES[t], sci[t], ["", "watermelons + water balloons", "bowling balls + WIND-UP ROBOTS", "fireworks"][sci[t]]], true)
			_sci_t[t] = 0.5
		"art":
			art[t] += 1
			game.announce("%s bought ARTS & CRAFTS %d: %s" % [TEAM_NAMES[t], art[t], ["", "boxes + sandbags", "doors + lids", "mattresses + SPRINKLER"][art[t]]], true)
			_art_t[t] = 0.5
		"show":
			_ammo(t, "toilet", true, _rest_bucket(t, _yaw(t)) + Vector3.UP * 0.6)
			game.announce("%s's SHOW & TELL: a TOILET drops into the bucket. Stomp it over!" % TEAM_NAMES[t], true)
	_sync_flags()
	return true


func _machines_tick(dt: float) -> void:
	for t in 2:
		money[t] += dt * (BUILD_INCOME if _build_t > 0.0 else income[t])
		# Science Fair junk machine: ammo drops by the bucket.
		_sci_t[t] -= dt
		if _sci_t[t] <= 0.0:
			_sci_t[t] = 9.0 - sci[t] * 1.5
			if _count(t, "ammo") < AMMO_CAP:
				var pool := _ammo_pool(t)
				_ammo(t, pool[randi() % pool.size()], true)
		# Arts & Crafts machine: fort supplies by a random gnome.
		if art[t] >= 1:
			_art_t[t] -= dt
			if _art_t[t] <= 0.0:
				_art_t[t] = 11.0 - art[t] * 1.5
				if _count(t, "fort") < FORT_CAP + 20:
					var kinds: Array = ["box", "box", "sandbag"]
					if art[t] >= 2:
						kinds += ["door", "lid"]
					if art[t] >= 3:
						kinds += ["mattress", "sandbag"]
					var g := _gnome_home(t, randi() % 3)
					_piece(t, kinds[randi() % kinds.size()], g + Vector3(_f(t) * randf_range(1.0, 2.0), 0.0, randf_range(-1.5, 1.5)), true)
		# ARTS & CRAFTS 3: a sprinkler tower soaks invaders near your gnomes.
		if art[t] >= 3:
			_spray_t[t] -= dt
			if _spray_t[t] <= 0.0:
				_spray_t[t] = 1.5
				for p in players():
					if team_of(p.peer_id) == t or p.vehicle != null or p.knocked > 0.0:
						continue
					if (p.global_position.x < 0.0) != (t == 0):
						continue   # not in our yard
					for i in 3:
						if _near2(p.global_position, _gnome_home(t, i), 5.0):
							p.knock(0.7)
							p.apply_central_impulse((Vector3(_f(t), 0, 0) * 5.0 + Vector3.UP * 2.5) * p.mass)
							game.fx("splash", p.global_position, 1.2)
							sprayed[p.peer_id] = sprayed.get(p.peer_id, 0) + 1
							break


## Wind-up robots (the "units" of a tech war): once they land in the other yard they march on the
## nearest standing gnome and shove it, until they run down (20 s), get grabbed, or get knocked flat.
const ROBOT_WIND := 20.0


func _robot_tick(dt: float) -> void:
	for e in game.entities.values():
		if not is_instance_valid(e) or not e.has_meta("robot") or e.has_meta("live") or e.get("dead"):
			continue
		var owner_t: int = e.get_meta("ammo")
		var pos: Vector3 = e.global_position
		var enemy := 1 - owner_t
		if (pos.x < 0.0) != (enemy == 0) or int(e.get_meta("grabbers", 0)) > 0:
			continue   # only marches in their yard, and not while someone holds it
		var marched: float = e.get_meta("robot")
		if marched > ROBOT_WIND:
			continue
		e.set_meta("robot", marched + dt)
		if marched + dt > ROBOT_WIND:
			game.fx("poof", pos, 0.5)
			continue
		var up: Vector3 = e.global_basis.y
		if up.dot(Vector3.UP) < 0.5:
			e.apply_torque(up.cross(Vector3.UP) * e.mass * 6.0)   # tries to stand back up
			continue
		var best := Vector3.INF
		for i in 3:
			if not down[enemy][i]:
				var g := _gnome_home(enemy, i)
				if best == Vector3.INF or _near2(pos, g, pos.distance_to(best)):
					best = g
		if best == Vector3.INF:
			continue
		var to := Vector3(best.x - pos.x, 0, best.z - pos.z)
		var hv := Vector3(e.linear_velocity.x, 0, e.linear_velocity.z)
		e.apply_central_force((to.normalized() * 1.3 - hv) * 8.0 * e.mass)
		e.apply_torque(up.cross(Vector3.UP) * e.mass * 4.0 - e.angular_velocity * e.mass * 0.5)
		# Face where it walks (yaw).
		var fwd: Vector3 = -e.global_basis.z
		fwd.y = 0.0
		if fwd.length() > 0.1:
			e.angular_velocity.y = clampf(fwd.normalized().signed_angle_to(to.normalized(), Vector3.UP) * 4.0, -4.0, 4.0)
		if to.length() < 0.9 and _clock - float(e.get_meta("bonk_t", -10.0)) > 0.8:
			# Bonk the birdbath: a few of these and the gnome slides off.
			e.set_meta("bonk_t", _clock)
			game.fx("poof", pos + Vector3.UP * 0.5, 0.4)
			for i in 3:
				var g = gnomes[enemy][i]
				if not down[enemy][i] and is_instance_valid(g) and _near2(g.global_position, pos, 0.9):
					var push := Vector3(g.global_position.x - pos.x, 0, g.global_position.z - pos.z)
					push = push.normalized() if push.length() > 0.05 else fwd.normalized()
					g.apply_central_impulse((push * 2.2 + Vector3.UP * 0.6) * g.mass)
					g.set_meta("robot_push", [owner_t, _clock])


## Clients can't see the server's state, so the catapult turntable carries it in its net flags:
## bit1-2 Science, bit3-4 Crafts, bit5 locked, bit6 reloading, bit7 crank in use, bit8+ allowance.
## (Bit 0 tints kinematics yellow, so it stays clear.)
func _sync_flags() -> void:
	for t in 2:
		if t >= cats.size():
			return
		var c: Dictionary = cats[t]
		c.base.net_flags = (sci[t] << 1) | (art[t] << 3) | ((1 if _build_t > 0.0 else 0) << 5) \
			| ((1 if c.cd > 0.0 else 0) << 6) | ((1 if c.crank != 0 else 0) << 7) | (mini(int(money[t]), 999) << 8)


# ------------------------------------------------------------------ gnomes

func _gnome_tick() -> void:
	for t in 2:
		for i in 3:
			if down[t][i]:
				continue
			var g = gnomes[t][i]
			if g == null or not is_instance_valid(g):
				continue
			var who: int = g.get_meta("last_toucher", 0)
			if who != 0:
				_gnome_touch[t][i] = [who, _clock]
				g.set_meta("last_toucher", 0)
			var home := _gnome_home(t, i)
			var off := Vector2(g.global_position.x - home.x, g.global_position.z - home.z).length()
			if off > 0.55 or g.global_position.y < home.y - 0.2 or g.global_basis.y.dot(Vector3.UP) < 0.35:
				_gnome_down(t, i)


func _gnome_down(t: int, i: int) -> void:
	var other := 1 - t
	down[t][i] = true
	game.fx("boom", gnomes[t][i].global_position, 0.7)
	var credit := ""
	var touch: Array = _gnome_touch[t][i]
	var shot: Dictionary = _last_shot[other]
	var rp: Array = gnomes[t][i].get_meta("robot_push", [-1, -10.0])
	if int(rp[0]) == other and _clock - float(rp[1]) < 2.0:
		credit = "a wind-up robot got it"
		robot_kills[other] += 1
	elif _clock - float(touch[1]) < 2.5 and game.players_by_peer.has(int(touch[0])):
		var pid: int = touch[0]
		if teams.get(pid, -1) == t:
			own_goals[pid] = own_goals.get(pid, 0) + 1
			credit = "OWN GOAL by %s!" % pname_of(pid)
		else:
			hand_delivered[pid] = hand_delivered.get(pid, 0) + 1
			credit = "hand-delivered by %s" % pname_of(pid)
	elif not shot.is_empty() and _clock - float(shot.t) < 8.0:
		var names: Array = []
		for pid in shot.by:
			gnome_kills[pid] = gnome_kills.get(pid, 0) + 1
			names.append(pname_of(pid))
		credit = "air strike by " + " + ".join(PackedStringArray(names)) if not names.is_empty() else "air strike"
	points[other] += 1
	money[other] += 10.0
	money[t] += 15.0   # pity allowance for the team that lost one
	game.announce("%s's %s GNOME IS DOWN! (%s)  %s %d - %d %s" % [TEAM_NAMES[t], GNOME_NAMES[i], credit if credit != "" else "who did that?",
		TEAM_NAMES[0], points[0], points[1], TEAM_NAMES[1]], true)
	if points[other] >= 3:
		_winner = other


# ------------------------------------------------------------------ round

func server_tick(dt: float) -> void:
	super.server_tick(dt)
	_clock += dt
	_lab_siege(dt)
	if _winner >= 0:
		return
	if _build_t > 0.0:
		_build_t -= dt
		if _build_t <= 0.0:
			game.announce("SIEGE! Load the bucket, aim with the crank, stomp the pad.", true)
	_crank_tick(dt)
	_stomp_tick(dt)
	_gnome_tick()
	_flight_tick()
	_robot_tick(dt)
	_machines_tick(dt)
	_sync_flags()


func on_player_fell(p) -> void:
	respawn(p, spawn_point(p.peer_id, randi() % 6))


func on_tape(_a, _b, by := 0) -> void:
	if by != 0:
		tapes[by] = tapes.get(by, 0) + 1


func on_untape(_a, by: int) -> void:
	if by != 0:
		rips[by] = rips.get(by, 0) + 1
		var t: int = teams.get(by, -1)
		if t >= 0 and absf(_a.global_position.x) > 1.0 and (_a.global_position.x > 0) == (t == 0):
			game.announce("%s is ripping up the %s fort!" % [pname_of(by), TEAM_NAMES[1 - t]])


# ------------------------------------------------------------------ client side: arcs, prompts

var _cl_base := [null, null]
var _shop_labels: Array = [[], []]
var _cl_arm := [null, null]
var _arc_dots: Array = [[], []]
var _arc_ring := [null, null]
var _arc_label := [null, null]
const ARC_DOTS := 30


func _build_arcs() -> void:
	for t in 2:
		var col: Color = TEAM_COLORS[t].lightened(0.35)
		var m := StandardMaterial3D.new()
		m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		m.albedo_color = Color(col.r, col.g, col.b, 0.85)
		var sm := SphereMesh.new()
		sm.radius = 0.08
		sm.height = 0.16
		sm.radial_segments = 8
		sm.rings = 4
		for i in ARC_DOTS:
			var mi := MeshInstance3D.new()
			mi.mesh = sm
			mi.material_override = m
			mi.visible = false
			add_child(mi)
			_arc_dots[t].append(mi)
		var ring := MeshInstance3D.new()
		var tm := TorusMesh.new()
		tm.inner_radius = 0.65
		tm.outer_radius = 0.85
		ring.mesh = tm
		ring.material_override = m
		ring.visible = false
		add_child(ring)
		_arc_ring[t] = ring
		var l := Build.label(self, "", Vector3.ZERO, 48, col)
		l.no_depth_test = true
		l.visible = false
		_arc_label[t] = l


## Find the synced catapult pieces by where they sit (arm origin at the pivot, turntable on the ground).
func _cl_find(t: int) -> void:
	if _cl_base[t] != null and is_instance_valid(_cl_base[t]) and _cl_arm[t] != null and is_instance_valid(_cl_arm[t]):
		return
	_cl_base[t] = null
	_cl_arm[t] = null
	if game == null:
		return
	var pv := _pivot(t)
	for e in game.entities.values():
		if not is_instance_valid(e) or not (e is AnimatableBody3D):
			continue
		if e.global_position.distance_to(pv) < 0.3:
			_cl_arm[t] = e
		elif e.global_position.distance_to(Vector3(pv.x, 0, 0)) < 0.3:
			_cl_base[t] = e


func _cl_flags(t: int) -> int:
	_cl_find(t)
	return int(_cl_base[t].net_flags) if _cl_base[t] != null else 0


func _cl_yaw(t: int) -> float:
	_cl_find(t)
	if _cl_base[t] == null:
		return _base_yaw(t)
	var bx: Vector3 = _cl_base[t].global_basis.x
	return atan2(-bx.z, bx.x)


## Weight that a stomp would put on the pad right now: sandbags lying on it + people standing on it (at least 1).
func _cl_weight(t: int, yaw: float) -> int:
	var pad := _rest_pad(t, yaw)
	var people := 0
	var bags := 0
	for e in game.entities.values():
		if not is_instance_valid(e):
			continue
		if e.has_meta("is_player"):
			if _on_pad_at(e.global_position, pad):
				people += 1
		elif e.get("data") is Dictionary and e.data.get("sandbag", false) and _on_pad_at(e.global_position, pad, -0.5, 1.2):
			bags += 1
	return bags + maxi(1, people)


func _process(_dt: float) -> void:
	if Net.dedicated or game == null or _arc_ring[0] == null:
		return
	for t in 2:
		var fl := _cl_flags(t)
		if _cl_base[t] != null:
			_shop_text(t, fl)
		var show: bool = _cl_base[t] != null and not (fl & 32)
		if not show:
			for d in _arc_dots[t]:
				d.visible = false
			_arc_ring[t].visible = false
			_arc_label[t].visible = false
			continue
		var yaw := _cl_yaw(t)
		var w := _cl_weight(t, yaw)
		var sh := _shot(t, yaw, w)
		var from: Vector3 = sh[0]
		var vel: Vector3 = sh[1]
		var tl: float = sh[3]
		var g := _g()
		var dim: bool = (fl & 64) != 0
		for i in ARC_DOTS:
			var s := tl * float(i + 1) / float(ARC_DOTS + 1)
			var d: MeshInstance3D = _arc_dots[t][i]
			d.visible = not dim or i % 3 == 0
			d.position = from + vel * s + Vector3.DOWN * 0.5 * g * s * s
		var land: Vector3 = sh[2]
		_arc_ring[t].visible = true
		_arc_ring[t].position = Vector3(land.x, 0.08, land.z)
		_arc_label[t].visible = true
		_arc_label[t].position = Vector3(land.x, 1.9, land.z)
		_arc_label[t].text = "%d %s" % [w, ["", "FRONT", "MIDDLE", "BACK", "LONG"][mini(w, 4)]] + ("  (reloading)" if dim else "")


## Shop signs show each junk machine's current level and the next price (from the synced flags).
func _shop_text(t: int, fl: int) -> void:
	if _shop_labels[t].size() < 3:
		return
	var s := (fl >> 1) & 3
	var a := (fl >> 3) & 3
	var stars := func(n: int) -> String: return "*".repeat(n) + "-".repeat(3 - n)
	_shop_labels[t][0].text = "SCIENCE FAIR [%s]\n%s" % [stars.call(s), "maxed" if s >= 3 else "$%d: %s" % [TECH_COST[s], ["melons + balloons", "bowling + robots", "fireworks"][s]]]
	_shop_labels[t][1].text = "ARTS & CRAFTS [%s]\n%s" % [stars.call(a), "maxed" if a >= 3 else "$%d: %s" % [TECH_COST[a], ["boxes + sandbags", "doors + lids", "mattress + sprinkler"][a]]]
	_shop_labels[t][2].text = "SHOW & TELL\n%s" % ("$%d: mega toilet" % SHOW_COST if s >= 2 and a >= 2 else "needs both at 2")


## Client prompts (geometry + the synced turntable flags; works on clients).
func prompt_for(p) -> String:
	var pos: Vector3 = p.global_position
	var my_t: int = p.team if p.get("team") != null and p.team >= 0 else 0
	for t in 2:
		var fl := _cl_flags(t)
		var yaw := _cl_yaw(t)
		if _on_pad_at(pos, _rest_pad(t, yaw), -0.5, 2.0):
			if fl & 32:
				return "Catapult locked: BUILD your fort first!"
			var w := _cl_weight(t, yaw)
			return "{jump} STOMP!  Weight %d = %s row. More stompers or sandbags on the pad = further" % [w, ["", "FRONT", "MIDDLE", "BACK", "LONG"][mini(w, 4)]]
		if _near2(pos, _rest_bucket(t, yaw), 0.9) and pos.y < 2.6:
			return "You're in the bucket: get a teammate to STOMP the pad to launch you!"
		if _near2(pos, _crank_pos(t), 0.7) and fl & 128:
			return "CRANKING: push the stick toward where the ring should land.  {use}/{jump} let go"
		if _near2(pos, _crank_pos(t), 1.1):
			return "{use} Take the crank (aim the catapult)" + ("" if t == my_t else "  ...THEIR crank. Sabotage!")
		var shop := _shop_at(pos, t)
		if shop != "":
			if t != my_t:
				return "That's the other team's shop."
			var s := (fl >> 1) & 3
			var a := (fl >> 3) & 3
			var cash := fl >> 8
			match shop:
				"sci":
					return "SCIENCE FAIR %d/3 (maxed)" % s if s >= 3 else "{use} SCIENCE FAIR %d: $%d (you have $%d). Unlocks %s" % [s + 1, TECH_COST[s], cash, ["melons + water balloons", "bowling balls + wind-up robots", "fireworks"][s]]
				"art":
					return "ARTS & CRAFTS %d/3 (maxed)" % a if a >= 3 else "{use} ARTS & CRAFTS %d: $%d (you have $%d). Drops %s" % [a + 1, TECH_COST[a], cash, ["boxes + sandbags", "doors + lids", "mattresses + a SPRINKLER tower"][a]]
				"show":
					if s < 2 or a < 2:
						return "SHOW & TELL needs SCIENCE FAIR 2 + ARTS & CRAFTS 2"
					return "{use} SHOW & TELL: $%d (you have $%d). A mega TOILET in your bucket" % [SHOW_COST, cash]
	var held = game.entities.get(p.net_flags >> 8) if (p.net_flags & 1) else null
	if held != null and is_instance_valid(held) and held.get("data") is Dictionary:
		if held.data.get("shield", false):
			return "Shield up: incoming junk bounces off, splashes can't knock you"
		if held.data.get("sandbag", false):
			return "Sandbag: drop it on your stomp pad = +1 range"
	return ""


func is_over() -> bool:
	if Net.lab.begins_with("siege"):
		return false   # the lab reports (and quits) by itself
	return _winner >= 0 or time_left == 0.0


func _dots(t: int) -> String:
	var s := ""
	for i in 3:
		s += "x" if down[t][i] else "o"
	return s


func hud() -> Dictionary:
	var lines: Array = ["RED %d - %d BLUE  (knock all 3)" % [points[0], points[1]],
		"RED [%s] $%d +%.2f/s" % [_dots(0), int(money[0]), income[0]],
		"BLUE [%s] $%d +%.2f/s" % [_dots(1), int(money[1]), income[1]]]
	if _build_t > 0.0:
		lines.append("BUILD YOUR FORT: %d s" % int(ceil(_build_t)))
		lines.append("junk against junk + interact = tape")
	else:
		lines.append("CRANK to aim, STOMP to fire")
		lines.append("weight 1/2/3 = front/middle/back row")
	return {"title": title, "timer": time_left, "lines": lines}


func results_text() -> String:
	var lines: Array = ["NEIGHBOR SIEGE", ""]
	var w := _winner
	if w < 0:
		w = 0 if points[0] > points[1] else (1 if points[1] > points[0] else -1)
	if w >= 0:
		var names: Array = []
		for pid in teams:
			if teams[pid] == w and game.players_by_peer.has(pid):
				names.append(pname_of(pid))
		lines.append("%s WINS %d-%d" % [TEAM_NAMES[w], points[w], points[1 - w]])
		note_all(team_ids(w), "Won the siege")
		lines.append(", ".join(PackedStringArray(names)))
	else:
		lines.append("A DRAW. All the gnomes are judging you.")
	lines.append("")
	award(lines, gnome_kills, "Gnome slayer: %s (%d air strikes)")
	award(lines, hand_delivered, "Hand-delivered: %s (%d gnomes knocked off in person)")
	award(lines, catches, "Safe hands: %s (%d catches)")
	award(lines, blocks, "Lid lord: %s (%d blocks)")
	award(lines, aimers, "Artillery officer: %s (%d s on the crank)")
	award(lines, air_miles, "Frequent flyer: %s (launched %d times)")
	award(lines, shots, "Stomp enthusiast: %s (%d stomps)")
	award(lines, spenders, "Big spender: %s ($%d of allowance)")
	award(lines, tapes, "Architect: %s (%d tape)")
	award(lines, rips, "Saboteur: %s (ripped %d tape)")
	award(lines, sprayed, "Soggy: %s (sprinklered %d times)", "shame")
	award(lines, own_goals, "OWN GOAL: %s (%d)", "shame")
	return "\n".join(PackedStringArray(lines))


# ------------------------------------------------------------------ headless lab
## --lab=siege       host + 1 teammate stomp together (weight 2) at the MIDDLE gnome, cinder block
## --lab=siege_solo  host stomps alone (weight 1) at the FRONT gnome
## --lab=siege_ride  host sits in the bucket, a teammate stomps alone: lands in the front row
## --lab=siege_aim   host takes the crank and steers the ring onto the MIDDLE gnome with the stick,
##                   then a 2-stomp knocks it off
## --lab=siege_bags  host alone + 2 sandbags on the pad (weight 3) at the BACK gnome
## --lab=siege_toilet buys SHOW & TELL and 2-stomps the toilet at the MIDDLE gnome
## --lab=siege_robot a red wind-up robot dropped in the blue yard marches on the middle gnome
## --lab=siege_1v1 / siege_3v3  scripted teams play 100 s: load, aim, stomp, buy upgrades

var _lab_proj = null
var _lab_fired := -1.0
var _lab_dummy = null
var _lab_phase := 0
var _lab_go := 0.0
var _lab_gnome := 1
var _lab_bots: Array = []


func _lab_aim_at(t: int, i: int) -> float:
	var g := _gnome_home(1 - t, i) - _pivot(t)
	return rad_to_deg(wrapf(atan2(-g.z, g.x) - _base_yaw(t), -PI, PI))


func _lab_siege(dt: float) -> void:
	if not Net.lab.begins_with("siege"):
		return
	var me = game.players_by_peer.get(1)
	if me == null:
		return
	if not lab_m.has("_aimed") and not Net.lab in ["siege_aim", "siege_1v1", "siege_3v3", "siege_robot"]:
		# Aim first, load later: snapping the arm round in one frame swats whatever sits in the bucket.
		lab_m["_aimed"] = true
		_lab_gnome = {"siege": 1, "siege_solo": 0, "siege_ride": 0, "siege_bags": 2, "siege_toilet": 1}[Net.lab]
		cats[0].aim = _lab_aim_at(0, _lab_gnome)
		_stomp_tick(0.0)
	if _clock < 0.3:
		return
	if Net.lab == "siege_1v1" or Net.lab == "siege_3v3":
		_lab_match(dt, me)
		return
	if Net.lab == "siege_view":
		# Screenshot setup (never reports): siege phase, some upgrades, both catapults aimed.
		if not lab_m.has("_v"):
			lab_m["_v"] = true
			_build_t = 0.0
			sci[0] = 2
			art[0] = 1
			sci[1] = 1
			money = [42.0, 17.0]
			cats[0].aim = _lab_aim_at(0, 1)
			cats[1].aim = _lab_aim_at(1, 0)
			_piece(0, "sandbag", _rest_pad(0, _yaw(0)) + Vector3(0, 0.4, 0))
			_ammo(0, "melon", false, _rest_bucket(0, _yaw(0)) + Vector3(0, 0.4, 0))
			_ammo(1, "robot", false, _gnome_home(1, 0) + Vector3(-2.5, -0.5, 1.0))
		return
	if Net.lab == "siege_robot":
		if _lab_proj == null:
			_build_t = 0.0
			var g := _gnome_home(1, 1)
			_lab_proj = _ammo(0, "robot", false, Vector3(g.x - 4.0, 0.5, g.z - 3.0))
			lab_m["start_dist"] = Vector2(4, 3).length()
		elif down[1][1] or _clock > 20.0:
			lab_m["gnome_down"] = down[1][1]
			lab_m["robot_kills"] = robot_kills[0]
			lab_m["t"] = _clock
			lab_report()
		return
	if _lab_dummy == null:
		_build_t = 0.0
		teams[1] = 0
		me.team = 0
		var solo: bool = Net.lab in ["siege_solo", "siege_bags"]
		if Net.lab == "siege_aim":
			_lab_gnome = 1
		var pad := _pad_pos(0)
		var bucket := _rest_bucket(0, _yaw(0))
		if not solo:
			teams[900] = 0
			_lab_dummy = game.spawn("player", pad + Vector3(0, 0.9, 0.35), {"peer": 900, "name": "Dummy", "color": Color.GRAY, "team": 0, "hat": TEAM_COLORS[0]})
		else:
			_lab_dummy = me
		if Net.lab == "siege_bags":
			for i in 2:
				_piece(0, "sandbag", pad + Vector3(0.0, 0.35 + i * 0.4, 0.3 - i * 0.6))
		if Net.lab == "siege_ride":
			respawn(me, bucket + Vector3(0, 0.9, 0))
			_lab_proj = me
		elif Net.lab == "siege_aim":
			respawn(me, _crank_pos(0) + Vector3(0, 1.0, 0))
			_lab_dummy.global_position = pad + Vector3(0, 0.9, 0.35)
			_lab_proj = game.spawn("prop", bucket + Vector3(0, 0.3, 0), {"name": "", "size": Vector3(0.45, 0.22, 0.22), "color": Color.GRAY, "mass": 15.0, "fragility": 0.0})
		elif Net.lab == "siege_toilet":
			respawn(me, pad + Vector3(0, 0.9, -0.35))
			money[0] = 999.0
			sci[0] = 2
			art[0] = 2
			lab_m["bought"] = _buy(0, "show", 1)
			for e in game.entities.values():
				if is_instance_valid(e) and e.get_meta("boom", "") == "toilet":
					_lab_proj = e
			for e in game.entities.values():
				if is_instance_valid(e) and e.has_meta("fort") and int(e.get_meta("fort")) == 1 and absf(e.global_position.x - _gnome_home(1, 1).x) < 3.0:
					game.tape(e, gnomes[1][1])   # a fort piece taped near the target, to see it ripped off
					lab_m["_taped"] = e
					break
			_lab_go = 2.5
		else:
			respawn(me, pad + Vector3(0, 0.9, -0.35))
			_lab_proj = game.spawn("prop", bucket + Vector3(0, 0.3, 0), {"name": "", "size": Vector3(0.45, 0.22, 0.22), "color": Color.GRAY, "mass": 15.0, "fragility": 0.0})
		_lab_go = 1.5
		return
	var stompers: Array = [] if Net.lab == "siege_ride" else [me]
	if _lab_dummy != me:
		stompers.append(_lab_dummy)
	var m := Vector2.ZERO
	var b := 0
	if Net.lab == "siege_aim" and _lab_phase < 3:
		# Phase 0: take the crank. 1: steer by the error. 2: let go and get on the pad.
		var want := _lab_aim_at(0, _lab_gnome)
		if _lab_phase == 0:
			b = 8 if _clock > 0.6 and _clock < 0.65 else 0
			if cats[0].crank == 1:
				_lab_phase = 1
				lab_m["crank_taken"] = true
				lab_m["aim_start"] = cats[0].aim
		elif _lab_phase == 1:
			var err: float = want - cats[0].aim
			var y := _yaw(0)
			var side := Vector3(-sin(y), 0, -cos(y))
			var k := signf(err) * clampf(absf(err) / 4.0, 0.15, 1.0)
			m = Vector2(side.x, side.z) * k
			lab_m["crank_drift"] = maxf(lab_m.get("crank_drift", 0.0), Vector2(me.global_position.x - _crank_pos(0).x, me.global_position.z - _crank_pos(0).z).length())
			if absf(err) < 0.15:
				_lab_phase = 2
				lab_m["aim_end"] = cats[0].aim
				lab_m["aim_want"] = want
				lab_m["crank_s"] = _clock
				b = 8
		elif _lab_phase == 2:
			lab_m["crank_released"] = cats[0].crank == 0
			respawn(me, _pad_pos(0) + Vector3(0, 0.9, -0.35))
			_lab_phase = 3
			_lab_go = _clock + 1.0
	var jump := (_lab_phase >= 3 or Net.lab != "siege_aim") and _clock > _lab_go and _clock < _lab_go + 0.05
	for p in [me, _lab_dummy]:
		game.inputs[p.peer_id] = {"m": m if p == me else Vector2.ZERO, "b": (1 if (jump and stompers.has(p)) else 0) | (b if p == me else 0)}
	if _lab_fired < 0.0 and cats[0].swing > 0.0:
		_lab_fired = _clock
		lab_m["stompers"] = _last_shot[0].get("by", []).size()
		lab_m["weight"] = lab_m["stompers"] + cats[0].carry.size()
		var pred: Vector3 = _shot(0, _yaw(0), int(lab_m["weight"]))[2]
		lab_m["_pred"] = pred
	if _lab_fired > 0.0 and is_instance_valid(_lab_proj):
		var pos: Vector3 = _lab_proj.global_position
		lab_m["max_y"] = maxf(lab_m.get("max_y", 0.0), pos.y)
		var gp: Vector3 = gnomes[1][_lab_gnome].global_position
		lab_m["gnome_miss"] = minf(lab_m.get("gnome_miss", 99.0), pos.distance_to(gp))
		if not lab_m.has("_gp0"):
			lab_m["_gp0"] = gp
		lab_m["gnome_moved"] = gp.distance_to(lab_m["_gp0"])
		if absf(pos.x) < 0.4:
			lab_m["y_at_fence"] = pos.y
		if not lab_m.has("land_err"):
			var pred: Vector3 = lab_m["_pred"]
			if pos.y < pred.y + 0.4 and _lab_proj.linear_velocity.y < 0.0 and _clock - _lab_fired > 0.4:
				lab_m["land_err"] = Vector2(pos.x - pred.x, pos.z - pred.z).length()
				lab_m["flight_s"] = _clock - _lab_fired
	var settled: bool = lab_m.has("flight_s") and _clock - _lab_fired > lab_m["flight_s"] + 2.0
	if settled or _clock > 14.0:
		lab_m["gnome_aimed"] = GNOME_NAMES[_lab_gnome]
		lab_m["gnome_down"] = down[1][_lab_gnome]
		lab_m["blue_down"] = points[0]
		if lab_m.has("_taped"):
			lab_m["fort_untaped"] = int(lab_m["_taped"].get_meta("taped", 0)) == 0
		lab_report()


## Scripted teams: every reload, put the nearest ammo in the bucket, aim at a standing gnome,
## stomp with as much weight as the team has (sandbags make up the rest), buy upgrades when rich.
func _lab_match(dt: float, me) -> void:
	var per := 1 if Net.lab == "siege_1v1" else 3
	if _lab_bots.is_empty():
		teams[1] = 0
		me.team = 0
		_lab_bots.append(me)
		for i in per * 2 - 1:
			var pid := 900 + i
			var t := 1 if i < per else 0
			teams[pid] = t
			_lab_bots.append(game.spawn("player", spawn_point(pid, i), {"peer": pid, "name": "Bot%d" % i, "color": Color.GRAY, "team": t, "hat": TEAM_COLORS[t]}))
		lab_m["players"] = _lab_bots.size()
		_lab_go = BUILD_TIME + 0.5
		return
	for p in _lab_bots:
		if is_instance_valid(p):
			game.inputs[p.peer_id] = {"m": Vector2.ZERO, "b": 0}
	if _clock < _lab_go or _winner >= 0:
		if _winner >= 0 or _clock > 130.0:
			_lab_end()
		return
	# Every 3 s each team takes a turn.
	var step := int((_clock - _lab_go) / 3.0)
	var ph := fmod(_clock - _lab_go, 3.0)
	for t in 2:
		var crew: Array = []
		for p in _lab_bots:
			if is_instance_valid(p) and team_of(p.peer_id) == t:
				crew.append(p)
		var standing: Array = []
		for i in 3:
			if not down[1 - t][i]:
				standing.append(i)
		if standing.is_empty():
			continue
		var gi: int = standing[step % standing.size()]
		if ph < dt * 1.5:
			for what in ["show", "sci", "art"]:
				_buy(t, what, crew[0].peer_id)
			cats[t].aim = _lab_aim_at(t, gi)
			# Load: nearest own ammo into the bucket.
			var bucket := _rest_bucket(t, _yaw(t))
			var best = null
			var bd := 1e9
			for e in game.entities.values():
				if is_instance_valid(e) and e.has_meta("ammo") and int(e.get_meta("ammo")) == t and not e.has_meta("live") and not e.get("dead"):
					var d: float = e.global_position.distance_to(bucket)
					if d < bd:
						bd = d
						best = e
			if best != null:
				reset_prop(best, bucket + Vector3(0, 0.4, 0))
				lab_m["loaded_%d" % t] = lab_m.get("loaded_%d" % t, 0) + 1
			var need := gi + 1
			var stompers := mini(need, crew.size())
			for k in crew.size():
				if k < stompers:
					respawn(crew[k], _pad_pos(t) + Vector3(0, 0.9, (k - 1) * 0.35))
				else:
					respawn(crew[k], spawn_point(crew[k].peer_id, k))
			var bags := _bags_on_pad(t).size()
			for k in maxi(0, need - stompers - bags):
				_piece(t, "sandbag", _pad_pos(t) + Vector3(0, 0.35, 0.25 - k * 0.5))
			lab_m["_stompers_%d" % t] = stompers
		elif ph > 0.8 and ph < 0.8 + dt * 1.5:
			for k in int(lab_m.get("_stompers_%d" % t, 0)):
				game.inputs[crew[k].peer_id] = {"m": Vector2.ZERO, "b": 1}
	if _clock > 130.0:
		_lab_end()


func _lab_end() -> void:
	lab_m["red_pts"] = points[0]
	lab_m["blue_pts"] = points[1]
	lab_m["winner"] = TEAM_NAMES[_winner] if _winner >= 0 else "-"
	lab_m["t"] = _clock
	lab_m["sci"] = sci.duplicate()
	lab_m["art"] = art.duplicate()
	lab_m["money"] = [int(money[0]), int(money[1])]
	lab_m["shots"] = shots.values().reduce(func(a, b): return a + b, 0)
	lab_m["fort_pieces"] = [_count(0, "fort"), _count(1, "fort")]
	lab_m["ammo"] = [_count(0, "ammo"), _count(1, "ammo")]
	lab_report()
