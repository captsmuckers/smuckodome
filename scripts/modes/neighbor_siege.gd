extends "res://scripts/modes/mode.gd"
## Teams. Two back yards, one tall fence, THREE garden gnomes each (front, middle, back).
## BUILD (20 s): carry fort pieces to one of your gnomes and press Use (or just drop them there): each one
##   snaps into the next free slot of a little hut round the gnome (roof first, then walls). Snapped pieces
##   stay put until a shot knocks them loose; grabbing one pulls it off again.
## SIEGE: one GUNNER per catapult. Use at the gunner post, then the stick slides the landing ring anywhere in
##   their yard and Jump fires. The bucket reloads itself from your junk pile (junk that lands in your yard
##   becomes yours). Teammates load special ammo (Use while holding it by the bucket). People can't be fired.
## NO CROSSING: a player-only wall stands over the fence, and anyone who ends up in the other yard anyway is
##   sent straight home (so nobody can knock their gnomes over by hand).
## ALLOWANCE: team money from time, hits and catches. Shop pads sell one shot each, dropped straight into
##   your bucket: watermelon, bowling ball, wind-up robot, THE TOILET.
## Knock all 3 of their gnomes, or more than they knock by the bell.

const BUILD_TIME := 20.0
const ROUND_TIME := 240.0
const PIVOT_X := 7.0       # catapult pivot distance from the fence
const PIVOT_Y := 1.0
const ARM_PAD := 1.6       # pivot -> front end (toward the enemy)
const ARM_BUCKET := 2.2    # pivot -> bucket (away from the enemy)
const REST_R := 17.0       # resting arm angle (front up, bucket down)
const FIRE_R := -28.0
const LAUNCH_ANGLE := 55.0
const RELOAD := 4.0
const FENCE_H := 2.0
const BARRIER_H := 14.0     # player-only wall over the fence: nobody walks, jumps or gets flung over
const HOME_X := 0.35       # a player whose centre is this far into the other yard is sent home
const TARGET_Y := 1.3
const AIM_SPEED := 10.0    # m/s the landing ring slides at full stick
const TURN_SPEED := 90.0   # deg/s the turntable follows it (a sudden jump would swat the bucket)
const AIM_NEAR := 2.5      # ring limits in their yard: distance from the fence...
const AIM_FAR := 19.5
const AIM_SIDE := 10.5     # ...and to either side
# Gnomes in yard coordinates: x = distance from the fence, z.
const GNOMES := [Vector2(8.0, -6.0), Vector2(13.0, 6.0), Vector2(17.5, -2.0)]
const GNOME_NAMES := ["FRONT", "MIDDLE", "BACK"]
const SEAT_SPOT := Vector2(-0.3, 3.3)   # the gunner post, relative to the pivot (x toward the enemy)
const INCOME := 0.75       # $ per second per team during the siege
const BUILD_INCOME := 0.25
const DELIVERY := 1.0      # each launched thing that lands in their yard pays this
const AMMO_CAP := 10       # junk per team before the pile stops refilling
const JUNK_EVERY := 6.0
const LOAD_R := 6.0        # the bucket reloads itself from junk this close
const SNAP_R := 2.6        # how close to a gnome a fort piece snaps on
const ROOF_Y := 2.32       # underside of the hut roof (a gnome's hat tops out at ~2.15)
const WALL_Y := 1.55
# Fort slots round each gnome, in fill order: [kind, x toward the enemy, z].
# Shots aimed at a gnome cross roof height ~0.7 m in front of it, so the first roof sits forward of it.
const SLOTS := [["roof", 0.5, 0.0], ["front", 1.2, 0.0], ["roof", -0.45, 0.0], ["side", 0.0, -1.2], ["side", 0.0, 1.2], ["back", -1.2, 0.0]]
# The allowance shop: one shot each, dropped straight into your bucket.
const SHOP := [
	{"id": "melon", "name": "WATERMELON", "cost": 10, "what": "splat! knocks people over", "at": Vector2(10.0, -10.2), "color": Color(0.35, 0.85, 0.35)},
	{"id": "bowling", "name": "BOWLING BALL", "cost": 20, "what": "smashes fort pieces", "at": Vector2(12.6, -10.2), "color": Color(0.6, 0.5, 1.0)},
	{"id": "robot", "name": "WIND-UP ROBOT", "cost": 25, "what": "walks to a gnome, shoves it", "at": Vector2(15.2, -10.2), "color": Color(0.8, 0.85, 0.95)},
	{"id": "toilet", "name": "THE TOILET", "cost": 50, "what": "flattens a whole fort", "at": Vector2(17.8, -10.2), "color": Color(1.0, 0.85, 0.2)},
]

var cats: Array = []       # per team: {arm, base, r, swing, cd, aim, dist, tgt, gunner, yaw_prev, load_t}
var gnomes: Array = [[], []]
var down: Array = [[false, false, false], [false, false, false]]
var slots: Array = []      # [team][gnome][slot] -> snapped piece or null
var points := [0, 0]
var money := [0.0, 0.0]
var _build_t := BUILD_TIME
var _clock := 0.0
var _prev_b := {}
var _raw := {}             # peer -> {m, b} read before the gunner's input was pinned
var _held_prev := {}       # peer -> what they held last tick (dropping a fort piece by a gnome snaps it)
var _gnome_touch: Array = []    # per team, per gnome: [peer, time]
var _last_shot := [{}, {}]      # per team: {"t", "by"}
var _junk_t := [3.0, 3.0]
var _winner := -1
var _flying: Array = []    # [body, launch time, team]
var _shot_id := 0
# awards
var gnome_kills := {}
var hand_delivered := {}
var own_goals := {}
var snaps := {}
var wrecks := {}
var rips := {}
var shots := {}
var catches := {}
var blocks := {}
var spenders := {}
var robot_kills := [0, 0]
var sent_home := {}


func _init() -> void:
	cam_dist = 11.0
	cam_pitch = -30.0
	title = "NEIGHBOR SIEGE"
	blurb = "BUILD: carry boxes, doors and planks to your gnomes; interact snaps them into a hut.\nSIEGE: interact at the GUNNER post, slide the ring onto their gnome, jump to FIRE."
	time_left = ROUND_TIME
	kill_y = -6.0
	allow_tape = true   # so Use-while-holding reaches on_use_held (snapping and loading; no free taping)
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


func _seat_pos(t: int) -> Vector3:
	return _pivot(t) + Vector3(_f(t) * SEAT_SPOT.x, -PIVOT_Y, SEAT_SPOT.y)


func _dir(yaw: float) -> Vector3:
	return Vector3(cos(yaw), 0, -sin(yaw))


func _arm_xf_y(t: int, yaw: float, r_deg: float) -> Transform3D:
	return Transform3D(Basis(Vector3.UP, yaw) * Basis(Vector3(0, 0, 1), deg_to_rad(r_deg)), _pivot(t))


func _rest_bucket(t: int, yaw: float) -> Vector3:
	return _arm_xf_y(t, yaw, REST_R) * Vector3(-ARM_BUCKET, 0.3, 0)


## Where team t's ring may go: inside the other yard, clear of the fence.
func _clamp_tgt(t: int, v: Vector3) -> Vector3:
	var f := _f(t)
	return Vector3(f * clampf(v.x * f, AIM_NEAR, AIM_FAR), 0, clampf(v.z, -AIM_SIDE, AIM_SIDE))


## The shot for a given aim and distance: [start, velocity, landing point, flight time]. Deterministic,
## so the arc every peer draws is exactly where the junk goes.
func _shot(t: int, yaw: float, dist: float) -> Array:
	var from := _rest_bucket(t, yaw)
	var target := _pivot(t) + _dir(yaw) * dist
	target.y = TARGET_Y
	var vel := _vel_to(from, target)
	var hv := Vector2(vel.x, vel.z).length()
	return [from, vel, target, Vector2(target.x - from.x, target.z - from.z).length() / maxf(hv, 0.1)]


## Launch velocity (at LAUNCH_ANGLE, no drag) that lands at target.
func _vel_to(from: Vector3, target: Vector3) -> Vector3:
	var flat := Vector3(target.x - from.x, 0, target.z - from.z)
	var d := flat.length()
	var th := deg_to_rad(LAUNCH_ANGLE)
	var dy := target.y - from.y
	var den := 2.0 * cos(th) * cos(th) * (d * tan(th) - dy)
	var v := sqrt(_g() * d * d / maxf(den, 0.1))
	return flat.normalized() * v * cos(th) + Vector3.UP * v * sin(th)


func _g() -> float:
	return ProjectSettings.get_setting("physics/3d/default_gravity", 9.8)


func _near2(a: Vector3, b: Vector3, r: float) -> bool:
	return Vector2(a.x - b.x, a.z - b.z).length() < r


## A fort slot's centre (roof slots: the underside; the piece sits on it).
func _slot_pos(t: int, gi: int, k: int) -> Vector3:
	var s: Array = SLOTS[k]
	var g := _gnome_home(t, gi)
	return Vector3(g.x + _f(t) * float(s[1]), ROOF_Y if s[0] == "roof" else WALL_Y, g.z + float(s[2]))


func _shop_pos(t: int, i: int) -> Vector3:
	return _yard(t, SHOP[i]["at"])


func _shop_at(pos: Vector3, t: int) -> int:
	for i in SHOP.size():
		if _near2(pos, _shop_pos(t, i), 1.0):
			return i
	return -1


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
		var pv := _pivot(t)
		var col: Color = TEAM_COLORS[t]
		Build.banner(self, TEAM_NAMES[t] + " YARD", _yard(t, Vector2(9, -11.5)), col, 0.0, 90, 2.0)
		Build.hint(self, "BUCKET", Vector3(pv.x - _f(t) * ARM_BUCKET, 2.0, -1.3), 28, gold)
		# The gunner post: a post with a wheel beside the catapult.
		var cp := _seat_pos(t)
		Build.box(self, Vector3(0.2, 1.1, 0.2), cp + Vector3(0, 0.55, -0.6), DARK_WOOD)
		Build.cyl(self, 0.38, 0.08, cp + Vector3(0, 1.15, -0.6), col.darkened(0.2), Vector3(90, 0, 0), false)
		Build.box(self, Vector3(0.08, 0.5, 0.08), cp + Vector3(0, 1.15, -0.45), WHITE, Vector3.ZERO, false)
		Build.box(self, Vector3(1.4, 0.02, 1.4), cp + Vector3(0, 0.01, 0), col.darkened(0.45), Vector3.ZERO, false)
		Build.hint(self, "GUNNER", cp + Vector3(0, 1.9, -0.6), 32, gold, 16.0)
		# Gnome birdbaths, each with four corner posts the hut pieces snap to.
		for i in 3:
			var gh := _gnome_home(t, i)
			Build.cyl(self, 0.18, 0.9, Vector3(gh.x, 0.45, gh.z), WHITE)
			Build.cyl(self, 0.6, 0.12, Vector3(gh.x, 0.94, gh.z), WHITE)
			Build.box(self, Vector3(3.2, 0.02, 3.2), Vector3(gh.x, 0.01, gh.z), col.darkened(0.3), Vector3.ZERO, false)
			for cx in [-1.25, 1.25]:
				for cz in [-1.25, 1.25]:
					Build.box(self, Vector3(0.09, ROOF_Y, 0.09), Vector3(gh.x + cx, ROOF_Y * 0.5, gh.z + cz), WOOD.lightened(0.2), Vector3.ZERO, false)
		# The allowance shop: one pad per item, its price and what it does on the sign.
		for i in SHOP.size():
			var it: Dictionary = SHOP[i]
			var sp := _shop_pos(t, i)
			Build.cyl(self, 0.9, 0.06, sp + Vector3(0, 0.03, 0), it["color"], Vector3.ZERO, false)
			Build.cyl(self, 0.25, 0.5, sp + Vector3(0, 0.25, 0), WHITE, Vector3.ZERO, false)
			match it["id"]:
				"melon":
					Build.model(self, "food/watermelon", sp + Vector3(0, 0.5, 0), Vector3(0.5, 0.5, 0.5))
				"bowling":
					Build.cyl(self, 0.2, 0.38, sp + Vector3(0, 0.69, 0), Color(0.12, 0.1, 0.3), Vector3.ZERO, false)
				"robot":
					Build.box(self, Vector3(0.36, 0.4, 0.28), sp + Vector3(0, 0.7, 0), Color(0.75, 0.78, 0.82), Vector3.ZERO, false)
				"toilet":
					Build.model(self, "furniture/toilet", sp + Vector3(0, 0.5, 0), Vector3(0.6, 0.7, 0.7))
			Build.hint(self, "%s  $%d" % [it["name"], it["cost"]], sp + Vector3(0, 1.75, 0), 30, it["color"], 11.0)
			Build.hint(self, it["what"], sp + Vector3(0, 1.45, 0), 22, WHITE, 11.0)
		Build.board(self, "SHOP\ndrops into your bucket", _yard(t, Vector2(13.9, -11.5)), 0.0, 36, Build.SIGN_INK, gold.lerp(WHITE, 0.4), 1.0)
	# Kenney neighbourhood around the play area (visual only)
	Build.surround(self, Vector3(0, 0, 0), Vector2(21, 12), 17, "nwe")
	if not Net.dedicated:
		_build_arcs()
		_build_ghosts()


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
		# Turntable: the frame turns with the aim (visual; the arm carries the collision).
		var base = game.spawn("kinematic", Transform3D(Basis(Vector3.UP, y), Vector3(_pivot(t).x, 0, 0)), {"parts": [
			{"shape": "cyl", "radius": 0.9, "height": 0.12, "offset": Vector3(0, 0.06, 0), "color": DARK_WOOD.lightened(0.15), "nocol": true},
			{"size": Vector3(0.3, PIVOT_Y, 0.2), "offset": Vector3(0, PIVOT_Y * 0.5 - 0.1, 0.75), "color": DARK_WOOD, "nocol": true},
			{"size": Vector3(0.3, PIVOT_Y, 0.2), "offset": Vector3(0, PIVOT_Y * 0.5 - 0.1, -0.75), "color": DARK_WOOD, "nocol": true},
			{"shape": "cyl", "radius": 0.07, "height": 1.7, "offset": Vector3(0, PIVOT_Y, 0), "rot": Vector3(90, 0, 0), "color": Color(0.5, 0.5, 0.55), "nocol": true},
		]})
		base.sync_to_physics = false
		var tgt := _clamp_tgt(t, Vector3(_f(t) * 12.0, 0, 0))
		cats.append({"arm": arm, "base": base, "r": REST_R, "swing": 0.0, "cd": 0.0, "aim": 0.0, "aim_want": 0.0, "dist": 0.0,
			"tgt": tgt, "gunner": 0, "yaw_prev": y, "load_t": 0.0})
		_aim_at_tgt(t)
		cats[t].aim = cats[t].aim_want
		cats[t].yaw_prev = _yaw(t)
		var touch: Array = []
		var sl: Array = []
		for i in 3:
			touch.append([0, -10.0])
			sl.append([null, null, null, null, null, null])
			gnomes[t].append(game.spawn("prop", _gnome_home(t, i) + Vector3(0, 0.5, 0), {"name": "%s %s Gnome" % [TEAM_NAMES[t].capitalize(), GNOME_NAMES[i].capitalize()],
				"parts": [
					{"shape": "cyl", "radius": 0.26, "height": 0.5, "color": Color(0.3, 0.45, 0.9) if t == 1 else Color(0.25, 0.6, 0.3)},
					{"shape": "sphere", "radius": 0.2, "offset": Vector3(0, 0.38, 0), "color": Color(1, 0.8, 0.65)},
					{"shape": "sphere", "radius": 0.17, "offset": Vector3(0, 0.25, -0.12), "color": WHITE, "nocol": true},
					{"shape": "cyl", "radius": 0.15, "height": 0.4, "offset": Vector3(0, 0.68, 0), "color": TEAM_COLORS[t]},
				], "mass": 12.0, "nograb": true, "fragility": 0.0, "friction": 0.9, "label_h": 1.3}))
		for g in gnomes[t]:
			g.set_meta("gnome", t)
		_gnome_touch.append(touch)
		slots.append(sl)
		_fort_kit(t)
		for i in 5:
			_ammo(t, AMMO_JUNK[i % AMMO_JUNK.size()])
	_sync_flags()


# ------------------------------------------------------------------ fort pieces

const FORT := {
	"box": {"name": "", "size": Vector3(0.9, 0.9, 0.9), "color": Color(0.78, 0.62, 0.4), "mass": 3.0, "model": "furniture/cardboardBoxClosed"},
	"sandbag": {"name": "", "size": Vector3(0.75, 0.32, 0.45), "color": Color(0.72, 0.62, 0.42), "mass": 25.0, "friction": 1.0},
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
	if not d.get("shield", false):
		d["fort"] = true   # clients read this from the spawn data (prompts)
	var p = game.spawn("prop", pos + (Vector3.UP * 5.0 if from_sky else Vector3.ZERO), d)
	p.set_meta("fort", t)
	if d.get("shield", false):
		p.set_meta("shield", true)
	return p


## Each gnome starts with four pieces lying beside it; a few extras sit mid-yard.
func _fort_kit(t: int) -> void:
	for i in 3:
		var g := _gnome_home(t, i)
		var side := 1.0 if GNOMES[i].y < 0.0 else -1.0   # toward the middle of the yard
		var back := Vector3(-_f(t), 0, 0)
		_piece(t, "door", Vector3(g.x, 0.1, g.z + side * 2.2) + back * 0.6)
		_piece(t, "box", Vector3(g.x, 0.5, g.z + side * 2.3) - back * 0.8)
		_piece(t, "box", Vector3(g.x, 0.5, g.z + side * 2.3) + back * 1.8)
		_piece(t, "plank", Vector3(g.x, 0.15, g.z + side * 3.2))
	_piece(t, "mattress", _yard(t, Vector2(12.5, -3.5), 0.2))
	_piece(t, "bin", _yard(t, Vector2(14.5, -5.0), 0.5))
	_piece(t, "sandbag", _yard(t, Vector2(14.5, 2.0), 0.2))
	_piece(t, "lid", _yard(t, Vector2(4.5, 6.0), 0.4))


func _count(t: int, meta: String) -> int:
	var n := 0
	for e in game.entities.values():
		if is_instance_valid(e) and e.has_meta(meta) and e.get_meta(meta) is int and int(e.get_meta(meta)) == t:
			n += 1
	return n


func _dims(d: Dictionary) -> Vector3:
	if d.has("size"):
		return d["size"]
	var r := float(d.get("radius", 0.4))
	return Vector3(r * 2.0, float(d.get("height", 0.8)), r * 2.0)


## Where a piece sits in a slot: walls stand up (longest side along the wall), roofs lie flat.
func _slot_xf(t: int, gi: int, k: int, piece) -> Transform3D:
	var kind: String = SLOTS[k][0]
	var fwd := Vector3(_f(t), 0, 0)
	var side := Vector3(0, 0, 1)
	var d: Dictionary = piece.data
	var dims := _dims(d)
	var pos := _slot_pos(t, gi, k)
	var b := Basis()
	if d.get("shape", "box") == "cyl" and kind != "roof":
		b = Basis()   # bins stand upright in a wall
	else:
		var ax := [0, 1, 2]
		ax.sort_custom(func(a, c): return dims[a] > dims[c])   # longest, middle, shortest
		var want: Array
		match kind:
			"roof":
				want = [side, fwd, Vector3.UP]
			"side":
				want = [fwd, Vector3.UP, side]
			_:
				want = [side, Vector3.UP, fwd]
		var cols := [Vector3.ZERO, Vector3.ZERO, Vector3.ZERO]
		for i in 3:
			cols[ax[i]] = want[i]
		b = Basis(cols[0], cols[1], cols[2])
		if b.determinant() < 0.0:
			b.z = -b.z
		if kind == "roof":
			pos.y += dims[ax[2]] * 0.5
	return Transform3D(b, pos)


func _free_slot(t: int, gi: int) -> int:
	for k in SLOTS.size():
		var s = slots[t][gi][k]
		if s == null or not is_instance_valid(s) or not s.has_meta("slot"):
			return k
	return -1


## The nearest standing gnome of team t within SNAP_R of pos (-1: none).
func _gnome_near(t: int, pos: Vector3) -> int:
	var best := -1
	var bd := SNAP_R
	for i in 3:
		if down[t][i]:
			continue
		var d := Vector2(pos.x - _gnome_home(t, i).x, pos.z - _gnome_home(t, i).z).length()
		if d < bd:
			bd = d
			best = i
	return best


## Snap a fort piece into gnome gi's next free slot. It freezes there until a shot knocks it loose.
func _snap(piece, t: int, gi: int, by := 0) -> bool:
	var k := _free_slot(t, gi)
	if k < 0:
		return false
	for q in players():
		if q.grab_target == piece:
			q._release()
			q.grab_lock = true
	game.untape(piece)
	# Teleport first, then freeze STATIC: a kinematic freeze would sweep it into the slot and swat the gnome.
	piece.freeze = false
	piece.global_transform = _slot_xf(t, gi, k, piece)
	piece.linear_velocity = Vector3.ZERO
	piece.angular_velocity = Vector3.ZERO
	piece.last_v = Vector3.ZERO
	piece.freeze_mode = RigidBody3D.FREEZE_MODE_STATIC
	piece.freeze = true
	piece.set_meta("slot", [t, gi, k])
	piece.set_meta("hp", 3 if piece.data.get("bounce", 0.0) > 0.5 else 2)   # hits it takes; the mattress takes 3
	slots[t][gi][k] = piece
	game.fx("tape", piece.global_position, 1.0)
	if by != 0:
		snaps[by] = snaps.get(by, 0) + 1
	return true


## Knock a snapped piece loose. push = its new velocity.
func _unslot(piece, push := Vector3.ZERO) -> void:
	if not is_instance_valid(piece) or not piece.has_meta("slot"):
		return
	var s: Array = piece.get_meta("slot")
	slots[s[0]][s[1]][s[2]] = null
	piece.remove_meta("slot")
	piece.remove_meta("hp")
	piece.freeze = false
	piece.linear_velocity = push.limit_length(9.0)
	piece.angular_velocity = Vector3(randf_range(-3, 3), randf_range(-3, 3), randf_range(-3, 3))
	piece.last_v = piece.linear_velocity
	game.fx("poof", piece.global_position, 0.6)


## A shot hits a snapped piece: the first hit only rattles it, the second knocks it loose (the mattress
## takes three). by = the gunner.
func _hit_piece(piece, v: Vector3, by: int) -> void:
	if piece.has_meta("hp") and int(piece.get_meta("hp")) > 1:
		piece.set_meta("hp", int(piece.get_meta("hp")) - 1)
		game.fx("poof", piece.global_position, 0.4)
		if piece.data.get("bounce", 0.0) > 0.5:
			game.announce("BOING! The mattress roof held")
		return
	_unslot(piece, v * 0.35 + Vector3.UP * 2.0)
	if by != 0 and teams.get(by, -1) != int(piece.get_meta("fort", -1)):
		wrecks[by] = wrecks.get(by, 0) + 1


## Knock loose every snapped piece within r of pos. Returns how many.
func _smash(pos: Vector3, r: float, push: float, by: int) -> int:
	var n := 0
	for t in 2:
		for gi in 3:
			for k in SLOTS.size():
				var s = slots[t][gi][k]
				if s == null or not is_instance_valid(s) or not s.has_meta("slot"):
					continue
				var away: Vector3 = s.global_position - pos
				if away.length() > r:
					continue
				away.y = 0.0
				s.remove_meta("hp")
				_hit_piece(s, (away.normalized() if away.length() > 0.05 else Vector3.ZERO) * push / 0.35, by)
				n += 1
	return n


## Use while holding something (player.gd calls this). Near your bucket: load it. Near your gnome: snap it on.
func on_use_held(p, held) -> bool:
	if not is_instance_valid(held):
		return true
	var t := team_of(p.peer_id)
	var bucket := _rest_bucket(t, _yaw(t))
	if _near2(p.global_position, bucket, 2.6) and not held.has_meta("slot"):
		if held.has_meta("is_player"):
			game.announce("No AIR MAIL: people stay on their own side of the fence")
			return true
		for q in players():
			if q.grab_target == held:
				q._release()
				q.grab_lock = true
		game.untape(held)
		reset_prop(held, bucket + Vector3(0, 0.55, 0))
		game.fx("poof", bucket + Vector3.UP * 0.5, 0.5)
		return true
	if held.has_meta("fort") and not held.has_meta("shield"):
		var gi := _gnome_near(t, p.global_position)
		if gi >= 0 and not _snap(held, t, gi, p.peer_id):
			game.announce("That gnome's hut is finished. Try another gnome")
	return true   # no free taping in this mode


## Fort pieces dropped by a gnome snap on; grabbing a snapped piece pulls it off.
func _hands_tick() -> void:
	for p in players():
		var cur = p.grab_target if is_instance_valid(p.grab_target) else null
		var prev = _held_prev.get(p.peer_id)
		_held_prev[p.peer_id] = cur
		if cur != null and cur.has_meta("slot"):
			var ft := int(cur.get_meta("fort", -1))
			_unslot(cur)
			if ft >= 0 and ft != team_of(p.peer_id):
				rips[p.peer_id] = rips.get(p.peer_id, 0) + 1
				game.announce("%s is ripping up the %s fort!" % [p.pname, TEAM_NAMES[ft]])
		if prev != null and prev != cur and is_instance_valid(prev) and prev.has_meta("fort") \
				and not prev.has_meta("shield") and not prev.has_meta("slot") and not prev.freeze:
			var t := team_of(p.peer_id)
			var gi := _gnome_near(t, prev.global_position)
			if gi >= 0 and _near2(prev.global_position, _gnome_home(t, gi), 2.0):
				_snap(prev, t, gi, p.peer_id)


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
	"bowling": {"name": "Bowling ball", "shape": "sphere", "radius": 0.2, "color": Color(0.12, 0.1, 0.3), "mass": 12.0, "boom": "bowling"},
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


func _ammo(t: int, kind: String, from_sky := false, at = null) -> Node3D:
	var d: Dictionary = AMMO[kind].duplicate(true)
	d["fragility"] = 0.0
	d["ammo"] = true   # clients read this from the spawn data (prompts)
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
			if _smash(p.global_position, 1.0, 6.0, by) > 0:
				game.announce("STRIKE! A bowling ball smashed through the fort")
			if not body.freeze:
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
	var radius := 1.6
	var push := 5.0
	var knock_t := 1.6
	match kind:
		"melon":
			game.fx("splat", pos, 1.8)
		"toilet":
			radius = 4.5
			push = 10.0
			knock_t = 2.2
			_smash(pos, 4.0, 7.0, by)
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
		if kind != "toilet" and b.has_meta("gnome"):
			continue   # a melon splash knocks people over, not gnomes off their birdbaths
		if b.has_meta("is_player"):
			if b.vehicle != null or _shielded(b):
				continue
			b.knock(knock_t)
			b.apply_central_impulse(out * b.mass)
			knocked.append(b.pname)
		else:
			b.apply_central_impulse(out * minf(b.mass, 40.0) * 0.6)
			if by != 0:
				b.set_meta("last_toucher", by)
	if knocked.size() >= 2 and kind != "toilet":
		game.announce("SPLAT! The %s took out %d people!" % [kind, knocked.size()])


## Holding a trash-can lid: splashes don't knock you over and you can bat incoming junk away.
func _shielded(p) -> bool:
	return p.grab_target != null and is_instance_valid(p.grab_target) and p.grab_target.has_meta("shield")


# ------------------------------------------------------------------ catapults

func _yaw(t: int) -> float:
	return _base_yaw(t) + deg_to_rad(cats[t].aim)


## Turn the turntable to face the ring and set the range to reach it.
func _aim_at_tgt(t: int) -> void:
	var c: Dictionary = cats[t]
	var d: Vector3 = c.tgt - _pivot(t)
	c.dist = Vector2(d.x, d.z).length()
	c.aim_want = rad_to_deg(wrapf(atan2(-d.z, d.x) - _base_yaw(t), -PI, PI))


func _aim_settled(t: int) -> bool:
	return absf(float(cats[t].aim_want) - float(cats[t].aim)) < 0.3


## Things sitting in the bucket (free props; not people, snapped pieces, gnomes or held things).
func _bucket(t: int, yaw: float) -> Array:
	var q := PhysicsShapeQueryParameters3D.new()
	var s := SphereShape3D.new()
	s.radius = 0.95
	q.shape = s
	q.transform = Transform3D(Basis(), _rest_bucket(t, yaw) + Vector3.UP * 0.35)
	var out: Array = []
	var all_gnomes: Array = gnomes[0] + gnomes[1]
	for h in get_world_3d().direct_space_state.intersect_shape(q, 32):
		var body = h["collider"]
		if not (body is RigidBody3D) or out.has(body) or body.freeze or all_gnomes.has(body):
			continue
		if body.has_meta("is_player") or int(body.get_meta("grabbers", 0)) > 0:
			continue   # people never fly: no AIR MAIL into their yard
		out.append(body)
	return out


## Input as the player sent it (the gunner's gets pinned after we read it, so remember the raw copy).
func _read(p) -> Dictionary:
	var inp: Dictionary = game.inputs.get(p.peer_id, {})
	if inp.has("_gun"):
		return _raw.get(p.peer_id, {"m": Vector2.ZERO, "b": 0})
	var r := {"m": inp.get("m", Vector2.ZERO), "b": int(inp.get("b", 0))}
	_raw[p.peer_id] = r
	return r


func _input_tick(dt: float) -> void:
	for p in players():
		var r := _read(p)
		var b: int = r.b
		var pressed: int = b & ~int(_prev_b.get(p.peer_id, 0))
		_prev_b[p.peer_id] = b
		if p.knocked > 0.0 or p.vehicle != null:
			continue
		if (pressed & 8) and p.grab_target == null:
			_use_pressed(p)
		if pressed & 1:
			for t in 2:
				if cats[t].gunner == p.peer_id:
					_fire(t, p.peer_id)
	for t in 2:
		_gun_tick(t, dt)


func _use_pressed(p) -> void:
	for t in 2:
		var c: Dictionary = cats[t]
		if c.gunner == p.peer_id:
			c.gunner = 0
			return
		if _near2(p.global_position, _seat_pos(t), 1.1):
			if team_of(p.peer_id) != t:
				game.announce("That's the %s catapult. Slap their gunner off it instead!" % TEAM_NAMES[t])
			elif c.gunner != 0:
				game.announce("%s is already the %s gunner" % [pname_of(c.gunner), TEAM_NAMES[t]])
			else:
				c.gunner = p.peer_id
				game.announce("%s is the %s GUNNER" % [p.pname, TEAM_NAMES[t]])
			return
		var si := _shop_at(p.global_position, t)
		if si >= 0:
			_buy(t, si, p.peer_id)
			return


## The gunner: pinned to the post, the stick slides the ring around their yard (camera-relative).
func _gun_tick(t: int, dt: float) -> void:
	var c: Dictionary = cats[t]
	if c.gunner == 0:
		return
	var p = game.players_by_peer.get(c.gunner)
	if p == null or not is_instance_valid(p) or p.knocked > 0.0 or p.grab_target != null or p.vehicle != null \
			or not _near2(p.global_position, _seat_pos(t), 1.8):
		c.gunner = 0
		return
	var m: Vector2 = _read(p).m
	var inp: Dictionary = game.inputs.get(p.peer_id, {})
	if game.inputs.has(p.peer_id):
		inp["_gun"] = true
		inp["m"] = Vector2.ZERO
		inp["b"] = int(_raw[p.peer_id].b) & ~1   # Jump fires; it doesn't hop you off the post
	if m.length() > 0.05:
		c.tgt = _clamp_tgt(t, c.tgt + Vector3(m.x, 0, m.y) * AIM_SPEED * dt)
		_aim_at_tgt(t)
	var spot := _seat_pos(t)
	var hv := Vector3(spot.x - p.global_position.x, 0, spot.z - p.global_position.z) * 6.0
	p.linear_velocity = Vector3(hv.x, p.linear_velocity.y, hv.z)
	p.facing = Vector3(_f(t), 0, 0)


func _fire(t: int, pid: int) -> void:
	var c: Dictionary = cats[t]
	if _build_t > 0.0:
		game.announce("Catapults unlock in %d s. BUILD your fort!" % int(ceil(_build_t)))
		return
	if c.cd > 0.0 or c.swing > 0.0:
		return
	var sh := _shot(t, _yaw(t), c.dist)
	var from: Vector3 = sh[0]
	var target: Vector3 = sh[2]
	_shot_id += 1
	var flown := 0
	for body in _bucket(t, _yaw(t)):
		game.untape(body)
		body.set_meta("last_toucher", pid)
		body.set_meta("live", _shot_id)
		body.set_meta("live_team", t)
		body.linear_damp_mode = RigidBody3D.DAMP_MODE_REPLACE
		body.linear_damp = 0.0
		_flying.append([body, _clock, t])
		body.linear_velocity = _vel_to(body.global_position, target)   # everything in the bucket lands on the ring
		body.angular_velocity = Vector3(randf_range(-4, 4), randf_range(-4, 4), randf_range(-4, 4))
		body.last_v = body.linear_velocity
		flown += 1
	shots[pid] = shots.get(pid, 0) + 1
	_last_shot[t] = {"t": _clock, "by": [pid]}
	c.swing = 1.8
	c.cd = RELOAD
	c.arm.collision_layer = 0   # don't bat the payload while it swings
	game.fx("poof", from, 1.3)
	if flown == 0:
		game.announce("%s fired an empty bucket! It reloads from the junk pile" % TEAM_NAMES[t])


func _cat_tick(t: int, dt: float) -> void:
	var c: Dictionary = cats[t]
	c.cd = maxf(0.0, c.cd - dt)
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
	if c.swing <= 0.0:
		c.aim = move_toward(float(c.aim), float(c.aim_want), TURN_SPEED * dt)
	var y := _yaw(t)
	if absf(y - float(c.yaw_prev)) > 0.0001 and c.swing <= 0.0:
		# Turning the turntable carries what's in the bucket round with it.
		var rot := Basis(Vector3.UP, y - float(c.yaw_prev))
		var pv := _pivot(t)
		for b in _bucket(t, c.yaw_prev):
			b.global_position = pv + rot * (b.global_position - pv)
			if not b.has_meta("is_player"):
				b.global_basis = rot * b.global_basis
	c.yaw_prev = y
	c.arm.global_transform = _arm_xf_y(t, y, c.r)
	c.base.global_transform = Transform3D(Basis(Vector3.UP, y), Vector3(_pivot(t).x, 0, 0))
	# The bucket reloads itself from your junk pile once the arm is back.
	c.load_t -= dt
	if c.load_t <= 0.0 and c.swing <= 0.0:
		c.load_t = 0.5
		if _bucket(t, y).is_empty():
			var bucket := _rest_bucket(t, y)
			var best = null
			var bd := LOAD_R
			for e in game.entities.values():
				if not is_instance_valid(e) or not e.has_meta("ammo") or int(e.get_meta("ammo")) != t or e.has_meta("live") \
						or e.get("dead") or e.freeze or int(e.get_meta("grabbers", 0)) > 0:
					continue
				var d: float = e.global_position.distance_to(bucket)
				if d < bd:
					bd = d
					best = e
			if best != null:
				reset_prop(best, bucket + Vector3(0, 0.55, 0))
				game.fx("poof", bucket + Vector3.UP * 0.5, 0.4)


## Launched stuff flies without drag (so the arc is honest) until it lands, knocking fort pieces loose.
func _flight_tick() -> void:
	var keep: Array = []
	for fl in _flying:
		var b = fl[0]
		if not is_instance_valid(b) or b.get("dead"):
			continue
		var age: float = _clock - float(fl[1])
		if age > 0.5 and (b.linear_velocity.length() < 3.0 or age > 6.0):
			_landed(b)
			continue
		if b.has_meta("live") and age > 0.3:
			_fort_hits(b)
			if _defend(b, int(fl[2])):
				continue
		keep.append(fl)
	_flying = keep


func _fort_hits(b) -> void:
	var q := PhysicsShapeQueryParameters3D.new()
	var s := SphereShape3D.new()
	s.radius = 0.55
	q.shape = s
	q.transform = Transform3D(Basis(), b.global_position)
	var hit: Array = b.get_meta("hit", [])
	for h in get_world_3d().direct_space_state.intersect_shape(q, 8):
		var piece = h["collider"]
		if piece is RigidBody3D and piece.has_meta("slot") and not hit.has(piece.eid):
			hit.append(piece.eid)
			_hit_piece(piece, b.last_v, int(b.get_meta("last_toucher", 0)))
	# A direct hit on a gnome knocks it off, however light the junk (the ring on a gnome = a hit).
	var bp: Vector3 = b.global_position
	var reach := 0.3 + _reach(b)
	for t in 2:
		for i in 3:
			var g = gnomes[t][i]
			if down[t][i] or not is_instance_valid(g) or hit.has(g.eid) or bp.distance_to(g.global_position) > reach:
				continue
			hit.append(g.eid)
			var flat := Vector3(b.last_v.x, 0, b.last_v.z)
			g.apply_central_impulse((flat.normalized() * 3.0 + Vector3.UP * 1.0) * g.mass)
	b.set_meta("hit", hit)


## Roughly how far a thing sticks out from its centre (for direct hits).
func _reach(b) -> float:
	if b.has_meta("is_player"):
		return 0.4
	var d = b.get("data")
	if not (d is Dictionary):
		return 0.2
	if d.has("size"):
		return clampf((d["size"] as Vector3)[(d["size"] as Vector3).max_axis_index()] * 0.4, 0.15, 0.45)
	return clampf(float(d.get("radius", 0.2)), 0.15, 0.45)


func _landed(b) -> void:
	b.linear_damp_mode = RigidBody3D.DAMP_MODE_COMBINE
	b.linear_damp = 0.0 if b.has_meta("is_player") else float(b.data.get("damp", 0.05))
	b.remove_meta("hit")
	if b.has_meta("live"):
		b.remove_meta("live")
		# Delivery pay: junk (or a teammate) that lands in the enemy yard earns allowance.
		var lt: int = b.get_meta("live_team", -1)
		if b.has_meta("robot") and lt >= 0:
			b.set_meta("robot_team", lt)   # a fired robot marches for whoever fired it (the ammo meta flips below)
		var inside: bool = absf(b.global_position.x) < 21.0 and absf(b.global_position.z) < 12.0
		if lt >= 0 and (b.global_position.x > 0.5) == (lt == 0) and inside:
			money[lt] += DELIVERY * (2.0 if b.has_meta("is_player") else 1.0)
	# Junk that lands in a yard belongs to that yard now: send it back!
	if b.has_meta("ammo") and absf(b.global_position.x) > 0.5:
		b.set_meta("ammo", 0 if b.global_position.x < 0.0 else 1)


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
		var held: int = int(_read(p).b)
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


# ------------------------------------------------------------------ allowance & shop

func _buy(t: int, i: int, pid: int) -> bool:
	if team_of(pid) != t:
		game.announce("That's the %s shop. Spend your own allowance!" % TEAM_NAMES[t])
		return false
	var it: Dictionary = SHOP[i]
	var cost: int = it["cost"]
	if money[t] < cost:
		game.announce("%s costs $%d. %s has $%d" % [it["name"], cost, TEAM_NAMES[t], int(money[t])])
		return false
	money[t] -= cost
	spenders[pid] = spenders.get(pid, 0) + cost
	_ammo(t, it["id"], false, _rest_bucket(t, _yaw(t)) + Vector3(0, 0.7, 0))
	game.announce("%s bought %s: it's in the bucket. FIRE!" % [TEAM_NAMES[t], it["name"]], it["id"] == "toilet")
	_sync_flags()
	return true


func _money_tick(dt: float) -> void:
	for t in 2:
		money[t] += dt * (BUILD_INCOME if _build_t > 0.0 else INCOME)
		# The junk pile tops itself up.
		_junk_t[t] -= dt
		if _junk_t[t] <= 0.0:
			_junk_t[t] = JUNK_EVERY
			if _count(t, "ammo") < AMMO_CAP:
				_ammo(t, AMMO_JUNK[randi() % AMMO_JUNK.size()], true)


## Wind-up robots: once they land in the other yard they march on the nearest standing gnome and shove it,
## until they run down (20 s), get grabbed, or get knocked flat. Short enough to duck under hut walls.
const ROBOT_WIND := 20.0


func _robot_tick(dt: float) -> void:
	for e in game.entities.values():
		if not is_instance_valid(e) or not e.has_meta("robot") or e.has_meta("live") or e.get("dead"):
			continue
		var pos: Vector3 = e.global_position
		var enemy := 0 if pos.x < 0.0 else 1   # it works for whoever's yard it isn't in...
		var owner_t: int = int(e.get_meta("robot_team", e.get_meta("ammo")))
		if enemy == owner_t or int(e.get_meta("grabbers", 0)) > 0:
			continue   # ...so only marches in their yard, and not while someone holds it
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


## Clients can't see the server's state, so the catapult pieces carry it in their net flags.
## Turntable: bit5 locked (build), bit6 reloading, bit7 gunner on, bit8+ allowance.
## Arm: bit1+ range in decimetres. (Bit 0 tints kinematics yellow, so it stays clear.)
func _sync_flags() -> void:
	for t in 2:
		if t >= cats.size():
			return
		var c: Dictionary = cats[t]
		c.base.net_flags = ((1 if _build_t > 0.0 else 0) << 5) | ((1 if c.cd > 0.0 or c.swing > 0.0 else 0) << 6) \
			| ((1 if c.gunner != 0 else 0) << 7) | (clampi(int(money[t]), 0, 999) << 8)
		c.arm.net_flags = int(round(float(c.dist) * 10.0)) << 1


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
	if Net.lab != "":
		var hp: Array = []
		for k in SLOTS.size():
			var sp = slots[t][i][k]
			hp.append(int(sp.get_meta("hp", 0)) if sp != null and is_instance_valid(sp) and sp.has_meta("slot") else 0)
		lab_m["huts"] = lab_m.get("huts", []) + [str(hp)]
	game.fx("boom", gnomes[t][i].global_position, 0.7)
	# The hut falls apart.
	for k in SLOTS.size():
		var s = slots[t][i][k]
		if s != null and is_instance_valid(s):
			var away: Vector3 = s.global_position - _gnome_home(t, i)
			away.y = 0.0
			_unslot(s, away.normalized() * 2.0 + Vector3.UP * 2.0)
	var credit := ""
	var touch: Array = _gnome_touch[t][i]
	var shot: Dictionary = _last_shot[other]
	var rp: Array = gnomes[t][i].get_meta("robot_push", [-1, -10.0])
	if int(rp[0]) == other and _clock - float(rp[1]) < 2.0:
		credit = "a wind-up robot got it"
		robot_kills[other] += 1
	elif _clock - float(touch[1]) < 2.5 and game.players_by_peer.has(int(touch[0])) \
			and not (not shot.is_empty() and _clock - float(shot.t) < 8.0 and shot.by.has(int(touch[0]))):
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
	if Net.lab != "":
		lab_m["kills"] = lab_m.get("kills", []) + ["%.0f %s %s" % [_clock, GNOME_NAMES[i], credit.get_slice(" by", 0)]]
	points[other] += 1
	money[other] += 5.0
	money[t] += 5.0   # pity allowance for the team that lost one
	game.announce("%s's %s GNOME IS DOWN! (%s)  %s %d - %d %s" % [TEAM_NAMES[t], GNOME_NAMES[i], credit if credit != "" else "who did that?",
		TEAM_NAMES[0], points[0], points[1], TEAM_NAMES[1]], true)
	if points[other] >= 3:
		_winner = other


# ------------------------------------------------------------------ round

func server_tick(dt: float) -> void:
	super.server_tick(dt)
	_clock += dt
	_home_tick()
	_lab_siege(dt)
	if _winner >= 0:
		return
	if _build_t > 0.0:
		_build_t -= dt
		if _build_t <= 0.0:
			game.announce("SIEGE! Get on the GUNNER post, slide the ring onto a gnome, jump to FIRE.", true)
	_input_tick(dt)
	for t in 2:
		_cat_tick(t, dt)
	_hands_tick()
	_gnome_tick()
	_flight_tick()
	_robot_tick(dt)
	_money_tick(dt)
	_sync_flags()


## Nobody plays in the other yard: anyone who gets over (flung, glitched, whatever) goes straight home.
func _home_tick() -> void:
	for p in players():
		var t := team_of(p.peer_id)
		if t < 0 or p.global_position.x * _f(t) < HOME_X:
			continue
		if p.grab_target != null:
			p._release()
		for q in players():
			if q.grab_target == p:
				q._release()
		respawn(p, spawn_point(p.peer_id, randi() % 6))
		game.announce("%s got sent home" % p.pname)
		sent_home[p.peer_id] = sent_home.get(p.peer_id, 0) + 1


func on_player_fell(p) -> void:
	respawn(p, spawn_point(p.peer_id, randi() % 6))


# ------------------------------------------------------------------ client side: arcs, ghosts, camera, prompts

var _cl_base := [null, null]
var _cl_arm := [null, null]
var _arc_dots: Array = [[], []]
var _arc_ring := [null, null]
var _arc_label := [null, null]
var _ghosts: Array = []    # [team][gnome][slot] -> MeshInstance3D
var _gun_cam := false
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


## See-through outlines of the free hut slots round your own gnomes.
func _build_ghosts() -> void:
	for t in 2:
		var m := StandardMaterial3D.new()
		m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		var col: Color = TEAM_COLORS[t].lightened(0.5)
		m.albedo_color = Color(col.r, col.g, col.b, 0.3)
		var per: Array = []
		for gi in 3:
			var row: Array = []
			for k in SLOTS.size():
				var bm := BoxMesh.new()
				match SLOTS[k][0]:
					"roof":
						bm.size = Vector3(0.9, 0.08, 1.8)
					"side":
						bm.size = Vector3(1.8, 0.9, 0.08)
					_:
						bm.size = Vector3(0.08, 0.9, 1.8)
				var mi := MeshInstance3D.new()
				mi.mesh = bm
				mi.material_override = m
				mi.position = _slot_pos(t, gi, k) + (Vector3.UP * 0.04 if SLOTS[k][0] == "roof" else Vector3.ZERO)
				mi.visible = false
				add_child(mi)
				row.append(mi)
			per.append(row)
		_ghosts.append(per)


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


func _cl_dist(t: int) -> float:
	_cl_find(t)
	var d := float(int(_cl_arm[t].net_flags) >> 1) / 10.0 if _cl_arm[t] != null else 0.0
	return d if d > 1.0 else PIVOT_X + 12.0


func _cl_me():
	if game == null or not multiplayer.has_multiplayer_peer():
		return null
	var me = game.players_by_peer.get(multiplayer.get_unique_id())
	return me if me != null and is_instance_valid(me) else null


func _cl_team(p) -> int:
	return p.team if p.get("team") != null and p.team >= 0 else 0


## True when something (not a person) sits in team t's bucket, as this peer sees it.
func _cl_loaded(t: int, yaw: float) -> bool:
	var b := _rest_bucket(t, yaw) + Vector3.UP * 0.35
	for e in game.entities.values():
		if is_instance_valid(e) and e is RigidBody3D and e.global_position.distance_to(b) < 0.95:
			return true
	return false


func _process(_dt: float) -> void:
	if Net.dedicated or game == null or _arc_ring[0] == null:
		return
	var me = _cl_me()
	var gun_t := -1
	for t in 2:
		var fl := _cl_flags(t)
		var yaw := _cl_yaw(t)
		if me != null and (fl & 128) and _cl_team(me) == t and _near2(me.global_position, _seat_pos(t), 0.8):
			gun_t = t
		var show: bool = _cl_base[t] != null
		if not show:
			for d in _arc_dots[t]:
				d.visible = false
			_arc_ring[t].visible = false
			_arc_label[t].visible = false
			continue
		var sh := _shot(t, yaw, _cl_dist(t))
		var from: Vector3 = sh[0]
		var vel: Vector3 = sh[1]
		var tl: float = sh[3]
		var g := _g()
		var locked: bool = (fl & 32) != 0
		var dim: bool = locked or (fl & 64) != 0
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
		var state := "READY"
		if locked:
			state = "LOCKED (build)"
		elif fl & 64:
			state = "reloading"
		elif not _cl_loaded(t, yaw):
			state = "bucket empty"
		_arc_label[t].text = "%s %s" % [TEAM_NAMES[t], state]
	_ghost_tick(me)
	# The gunner's camera: high behind the catapult, the whole enemy yard in view; the stick slides the ring.
	var rig = game.get("rig")
	if rig != null:
		if gun_t >= 0:
			var f := _f(gun_t)
			rig.override_xf = Transform3D(Basis(), Vector3(-f * 9.0, 13.0, 0)).looking_at(Vector3(f * 10.5, 0, 0), Vector3.UP)
			rig.yaw = atan2(-f, 0.0)
			_gun_cam = true
		elif _gun_cam:
			rig.override_xf = null
			_gun_cam = false


func _ghost_tick(me) -> void:
	if _ghosts.is_empty():
		return
	var my_t: int = _cl_team(me) if me != null else -1
	# Everything near my gnomes, once per frame.
	var near: Array = []
	if my_t >= 0:
		for e in game.entities.values():
			if not is_instance_valid(e) or not (e is RigidBody3D):
				continue
			var ep: Vector3 = e.global_position
			for gi in 3:
				if _near2(ep, _gnome_home(my_t, gi), 2.0):
					near.append(ep)
					break
	for t in 2:
		for gi in 3:
			var standing := false
			if t == my_t:
				var h := _gnome_home(t, gi)
				for ep in near:
					if _near2(ep, h, 0.45) and ep.y > 1.0 and ep.y < 1.8:
						standing = true
						break
			for k in SLOTS.size():
				var gh: MeshInstance3D = _ghosts[t][gi][k]
				if not standing:
					gh.visible = false
					continue
				var sp := _slot_pos(t, gi, k)
				var taken := false
				for ep in near:
					var dy: float = ep.y - sp.y
					if _near2(ep, sp, 0.3) and dy > -0.3 and dy < 0.7:
						taken = true
						break
				gh.visible = not taken


## Client prompts (geometry + the synced turntable flags; works on clients).
func prompt_for(p) -> String:
	var pos: Vector3 = p.global_position
	var my_t := _cl_team(p)
	var held = game.entities.get(p.net_flags >> 8) if (p.net_flags & 1) else null
	if held != null and is_instance_valid(held) and held.get("data") is Dictionary:
		var d: Dictionary = held.data
		if d.get("shield", false):
			return "Shield up: incoming junk bounces off you, splashes can't knock you"
		if _near2(pos, _rest_bucket(my_t, _cl_yaw(my_t)), 2.6):
			return "{use} Load it into the bucket"
		if d.get("fort", false):
			for gi in 3:
				if _near2(pos, _gnome_home(my_t, gi), SNAP_R):
					return "{use} Snap it onto this gnome's hut (or just drop it here)"
			return "Carry it to one of your gnomes: {use} snaps it onto the hut"
		if d.get("ammo", false):
			return "Carry it to your BUCKET and {use} to load it.  {slap} throws it"
		return ""
	for t in 2:
		var fl := _cl_flags(t)
		if _near2(pos, _seat_pos(t), 0.8) and (fl & 128) and t == my_t:
			if fl & 32:
				return "GUNNER: {aim} slides the ring. Catapults unlock after the BUILD.  {use} get off"
			return "GUNNER: {aim} slides the ring onto a gnome.  {jump} FIRE   {use} get off"
		if _near2(pos, _seat_pos(t), 1.1):
			if t != my_t:
				return "Their catapult. {slap} their gunner off it!"
			return "{use} Be the GUNNER (aim with {aim}, {jump} fires)" if not (fl & 128) else "Someone's already the gunner. Load the bucket or build!"
		var si := _shop_at(pos, t)
		if si >= 0:
			if t != my_t:
				return "That's the other team's shop."
			var it: Dictionary = SHOP[si]
			return "{use} Buy %s for $%d (you have $%d): %s. It drops into your bucket" % [it["name"], it["cost"], fl >> 8, it["what"]]
	if _cl_flags(my_t) & 32:
		return "BUILD: {grab} a box, door or plank and carry it to one of your gnomes"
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
		"RED gnomes [%s]  $%d" % [_dots(0), int(money[0])],
		"BLUE gnomes [%s]  $%d" % [_dots(1), int(money[1])]]
	if _build_t > 0.0:
		lines.append("BUILD YOUR FORTS: %d s" % int(ceil(_build_t)))
		lines.append("carry pieces to a gnome, interact = snap on")
	else:
		lines.append("GUNNER post: slide the ring, jump = FIRE")
		lines.append("spend $ at the SHOP: it drops in your bucket")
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
	award(lines, wrecks, "Wrecking ball: %s (%d fort pieces knocked loose)")
	award(lines, catches, "Safe hands: %s (%d catches)")
	award(lines, blocks, "Lid lord: %s (%d blocks)")
	award(lines, shots, "Artillery officer: %s (%d shots fired)")
	award(lines, snaps, "Architect: %s (%d fort pieces snapped on)")
	award(lines, spenders, "Big spender: %s ($%d of allowance)")
	award(lines, rips, "Saboteur: %s (ripped off %d of their fort pieces)")
	award(lines, own_goals, "OWN GOAL: %s (%d)", "shame")
	award(lines, sent_home, "Border jumper: %s (sent home %d times)", "shame")
	return "\n".join(PackedStringArray(lines))


# ------------------------------------------------------------------ headless lab
## --lab=siege       a new player: walks to the GUNNER post, takes it, slides the ring onto the MIDDLE gnome
##                   with the stick and fires the junk the bucket loaded by itself (time_to_fire < 10 s)
## --lab=siege_solo  same at the FRONT gnome
## --lab=siege_aim   same at the BACK gnome (the far corner)
## --lab=siege_ride  host sits in the bucket, a teammate gunner fires at the FRONT gnome: the host stays put
##                   (no AIR MAIL: rider_flew false, gnome_down false)
## --lab=siege_home  RED host dropped in the BLUE yard sprinting at a gnome, flung at the fence from their own
##                   yard, and dropped mid-air over the BLUE yard: back home each time (back_s < 0.5), gnomes untouched
## --lab=siege_load  host grabs a watermelon by the bucket and presses Use: it loads; then it's fired
## --lab=siege_fort  host (BLUE) snaps 3 pieces onto the middle gnome with Use and drops a 4th by it;
##                   RED fires at it until it falls: the fort soaks hits (shots_to_kill > 1)
## --lab=siege_hut   a full 6-piece hut round their FRONT gnome soaks recliner shots (shots_to_kill >= 4)
## --lab=siege_toilet host buys THE TOILET at the shop; a full hut round their middle gnome gets flattened
## --lab=siege_robot a red wind-up robot dropped in the blue yard marches on the middle gnome
## --lab=siege_1v1 / siege_3v3  scripted teams build, fire, rebuild and shop for 130 s
## --lab=siege_view / siege_gunview  screenshot setups (never report); gunview puts the host on the GUNNER post

var _lab_proj = null
var _lab_fired := -1.0
var _lab_dummy = null
var _lab_phase := 0
var _lab_go := 0.0
var _lab_gnome := 1
var _lab_bots: Array = []
var _lab_piece = null


func _lab_aim_at(t: int, i: int) -> float:
	var g := _gnome_home(1 - t, i) - _pivot(t)
	return rad_to_deg(wrapf(atan2(-g.z, g.x) - _base_yaw(t), -PI, PI))


func _lab_siege(dt: float) -> void:
	if not Net.lab.begins_with("siege"):
		return
	var me = game.players_by_peer.get(1)
	if me == null:
		return
	if _clock < 0.3:
		return
	match Net.lab:
		"siege_1v1", "siege_3v3":
			_lab_match(dt, me)
		"siege_view", "siege_gunview":
			_lab_view()
		"siege_robot":
			_lab_robot()
		"siege", "siege_solo", "siege_aim":
			_lab_gunner(dt, me)
		"siege_fort":
			_lab_fort(me)
		"siege_hut":
			_lab_hut()
		"siege_home":
			_lab_home(me)
		_:
			_lab_shot(me)


## Track a launched thing against its predicted landing and the gnome it was aimed at.
func _lab_track(t: int) -> void:
	if _lab_fired < 0.0 and cats[t].swing > 0.0:
		_lab_fired = _clock
		lab_m["_pred"] = _shot(t, _yaw(t), cats[t].dist)[2]
	if _lab_fired > 0.0 and is_instance_valid(_lab_proj):
		var pos: Vector3 = _lab_proj.global_position
		lab_m["max_y"] = maxf(lab_m.get("max_y", 0.0), snappedf(pos.y, 0.01))
		var gp: Vector3 = gnomes[1 - t][_lab_gnome].global_position
		lab_m["gnome_miss"] = minf(lab_m.get("gnome_miss", 99.0), snappedf(pos.distance_to(gp), 0.01))
		if absf(pos.x) < 0.4:
			lab_m["y_at_fence"] = snappedf(pos.y, 0.01)
		if not lab_m.has("land_err"):
			var pred: Vector3 = lab_m["_pred"]
			if pos.y < pred.y + 0.4 and _lab_proj.linear_velocity.y < 0.0 and _clock - _lab_fired > 0.4:
				lab_m["land_err"] = snappedf(Vector2(pos.x - pred.x, pos.z - pred.z).length(), 0.01)
				lab_m["flight_s"] = snappedf(_clock - _lab_fired, 0.01)


func _lab_done(t: int) -> bool:
	var settled: bool = lab_m.has("flight_s") and _clock - _lab_fired > lab_m["flight_s"] + 2.0
	if settled or _clock > 25.0:
		lab_m["gnome_aimed"] = GNOME_NAMES[_lab_gnome]
		lab_m["gnome_down"] = down[1 - t][_lab_gnome]
		lab_m["knocked"] = points[t]
		lab_report()
		return true
	return false


## A new player, start to finish through real inputs: walk to the post, Use, steer the ring, Jump.
func _lab_gunner(dt: float, me) -> void:
	if _lab_phase == 0:
		_build_t = 0.0
		teams[1] = 0
		me.team = 0
		_lab_gnome = {"siege": 1, "siege_solo": 0, "siege_aim": 2}[Net.lab]
		respawn(me, spawn_point(1, 0))
		# A cinder block in the bucket, so the result doesn't hang on which junk the pile happened to drop.
		for e in _bucket(0, _yaw(0)):
			reset_prop(e, _yard(0, Vector2(12.0, 0.0), 0.5))
		_ammo(0, "block", false, _rest_bucket(0, _yaw(0)) + Vector3(0, 0.4, 0))
		lab_m["_t0"] = _clock
		_lab_phase = 1
		return
	var m := Vector2.ZERO
	var b := 0
	var seat := _seat_pos(0)
	match _lab_phase:
		1:   # walk to the post
			var to := Vector2(seat.x - me.global_position.x, seat.z - me.global_position.z)
			if to.length() < 0.5:
				_lab_phase = 2
			else:
				m = to.normalized()
		2:   # take it
			b = 8
			_lab_phase = 3
		3:   # steer the ring onto the gnome
			if cats[0].gunner != 1:
				lab_m["error"] = "didn't get the post"
				lab_report()
				return
			lab_m["took_post"] = true
			var g := _gnome_home(1, _lab_gnome)
			var err := Vector2(g.x - cats[0].tgt.x, g.z - cats[0].tgt.z)
			lab_m["post_drift"] = maxf(lab_m.get("post_drift", 0.0), snappedf(Vector2(me.global_position.x - seat.x, me.global_position.z - seat.z).length(), 0.01))
			if err.length() < 0.12:
				_lab_phase = 4
				lab_m["ring_err"] = snappedf(err.length(), 0.01)
			else:
				m = err.normalized() * clampf(err.length() / 2.0, 0.15, 1.0)
		4:   # fire
			if cats[0].cd <= 0.0 and _aim_settled(0) and not _bucket(0, _yaw(0)).is_empty():
				var load: Array = _bucket(0, _yaw(0))
				_lab_proj = load[0]
				lab_m["ammo"] = str(_lab_proj.data.get("model", _lab_proj.data.get("name", "")))
				lab_m["ammo_kg"] = _lab_proj.mass
				b = 1
				lab_m["time_to_fire"] = snappedf(_clock - float(lab_m["_t0"]), 0.01)
				_lab_phase = 5
		_:
			pass
	game.inputs[1] = {"m": m, "b": b}
	_lab_track(0)
	if _lab_phase >= 5:
		_lab_done(0)
	elif _clock > 25.0:
		lab_m["error"] = "never fired (phase %d)" % _lab_phase
		lab_report()


## Shots fired by a teammate gunner (peer 900): ride, load, toilet.
func _lab_shot(me) -> void:
	var c: Dictionary = cats[0]
	if _lab_dummy == null:
		_build_t = 0.0
		teams[1] = 0
		me.team = 0
		teams[900] = 0
		_lab_dummy = game.spawn("player", _seat_pos(0) + Vector3(0, 0.9, 0), {"peer": 900, "name": "Dummy", "color": Color.GRAY, "team": 0, "hat": TEAM_COLORS[0]})
		c.gunner = 900
		_lab_gnome = 0 if Net.lab == "siege_ride" else 1
		c.tgt = _clamp_tgt(0, _gnome_home(1, _lab_gnome))
		_aim_at_tgt(0)
		c.load_t = 99.0   # no auto-loading: these labs load by hand
		var bucket := _rest_bucket(0, _yaw(0))
		match Net.lab:
			"siege_ride":
				_lab_phase = 10   # climb in once the arm has turned
				_lab_go = 99.0
			"siege_load":
				_lab_proj = _ammo(0, "melon", false, me.global_position)
				respawn(me, bucket + Vector3(-_f(0) * 1.6, 1.0, 0.8))
				reset_prop(_lab_proj, me.global_position + Vector3(0, 0, -0.7))
				_lab_go = 99.0
			"siege_toilet":
				money[0] = 60.0
				respawn(me, _shop_pos(0, 3) + Vector3(0, 1.0, 0))
				for k in SLOTS.size():
					var kinds := ["door", "box", "door", "box", "box", "plank"]
					_snap(_piece(1, kinds[k], _gnome_home(1, 1) + Vector3(0, 3, 4)), 1, 1)
				lab_m["hut_pieces"] = SLOTS.size() - _free_slot_count(1, 1)
				_lab_go = 99.0
		return
	if not _aim_settled(0):
		return   # let the turntable turn first (it carries the bucket round; a snap would swat it)
	var b := 0
	if _lab_phase == 10:
		respawn(me, _rest_bucket(0, _yaw(0)) + Vector3(0, 0.9, 0))
		_lab_proj = me
		_lab_phase = 11
		_lab_go = _clock + 1.2
	if Net.lab == "siege_load" and _lab_phase < 3:
		# Grab the melon, then Use by the bucket.
		if _lab_phase == 0:
			me._grab(_lab_proj)   # handed over (no button: a fresh grab press would toggle it back down)
			_lab_phase = 1
		elif _lab_phase == 1:
			b = 8
			_lab_phase = 2
		elif not lab_m.has("_waited"):
			lab_m["_waited"] = true   # one tick for the physics to see it in the bucket
		else:
			lab_m["loaded"] = _bucket(0, _yaw(0)).has(_lab_proj)
			lab_m["holding"] = me.grab_target != null
			_lab_phase = 3
			_lab_go = _clock + 1.0
		game.inputs[1] = {"m": Vector2.ZERO, "b": b}
	if Net.lab == "siege_toilet" and _lab_phase == 0:
		game.inputs[1] = {"m": Vector2.ZERO, "b": 8}
		_lab_phase = 1
		return
	if Net.lab == "siege_toilet" and _lab_phase == 1:
		lab_m["money_left"] = int(money[0])
		for e in _bucket(0, _yaw(0)):
			if e.get_meta("boom", "") == "toilet":
				_lab_proj = e
		lab_m["toilet_in_bucket"] = _lab_proj != null
		_lab_phase = 2
		_lab_go = _clock + 1.0
	var jump := _clock > _lab_go and _clock < _lab_go + 0.05
	game.inputs[900] = {"m": Vector2.ZERO, "b": 1 if jump else 0}
	if Net.lab == "siege_load" and _lab_phase >= 3 and _lab_fired > 0.0 and not lab_m.has("melon_burst"):
		if not is_instance_valid(_lab_proj) or _lab_proj.get("dead"):
			lab_m["melon_burst"] = true
	if Net.lab == "siege_toilet" and _lab_fired > 0.0:
		lab_m["hut_left"] = SLOTS.size() - _free_slot_count(1, 1)
	if Net.lab == "siege_ride" and _lab_fired > 0.0:
		lab_m["rider_flew"] = lab_m.get("rider_flew", false) or me.global_position.x > 0.0 or me.global_position.y > 3.0
		lab_m["rider_home"] = me.global_position.x < 0.0
		if _clock - _lab_fired > 3.0:
			lab_m["gnome_aimed"] = GNOME_NAMES[_lab_gnome]
			lab_m["gnome_down"] = down[1][_lab_gnome]
			lab_report()
			_lab_fired = 1e9
		return
	if is_instance_valid(_lab_proj) and not _lab_proj.get("dead"):
		_lab_track(0)
	elif _lab_fired < 0.0 and c.swing > 0.0:
		_lab_fired = _clock
	if Net.lab == "siege_load" and _lab_fired > 0.0 and not lab_m.has("flight_s") and lab_m.get("melon_burst", false):
		lab_m["flight_s"] = snappedf(_clock - _lab_fired, 0.01)
	_lab_done(0)


func _free_slot_count(t: int, gi: int) -> int:
	var n := 0
	for k in SLOTS.size():
		var s = slots[t][gi][k]
		if s == null or not is_instance_valid(s) or not s.has_meta("slot"):
			n += 1
	return n


## BLUE builds round its middle gnome by hand (Use, and a drop), then RED shells it until it falls.
func _lab_fort(me) -> void:
	var c: Dictionary = cats[0]
	var home := _gnome_home(1, 1)
	if _lab_dummy == null:
		_build_t = 0.0
		teams[1] = 1
		me.team = 1
		teams[900] = 0
		_lab_dummy = game.spawn("player", _seat_pos(0) + Vector3(0, 0.9, 0), {"peer": 900, "name": "Gunner", "color": Color.GRAY, "team": 0, "hat": TEAM_COLORS[0]})
		c.gunner = 900
		c.tgt = _clamp_tgt(0, home)
		_aim_at_tgt(0)
		_lab_gnome = 1
		respawn(me, home + Vector3(0, 0.3, 2.4))
		me.facing = Vector3(0, 0, 1)   # beside the hut, toward the middle of the yard
		_lab_phase = 0
		lab_m["shots"] = 0
		return
	var b := 0
	if _lab_phase < 8:
		# Even phases: a piece appears in my hands. Odd: Use (or, for the last one, let go).
		var kinds := ["door", "box", "mattress", "box"]
		var n := _lab_phase / 2
		if _lab_phase % 2 == 0:
			me.facing = Vector3(0, 0, 1)
			_lab_piece = _piece(1, kinds[n], me.global_position + me.facing * 0.9 + Vector3(0, 0.3, 0))
			me._grab(_lab_piece)
			b = 2
		elif n < 3:
			b = 2 | 8
		else:
			reset_prop(_lab_piece, home + Vector3(0, 0.2, 1.6))   # carried up to the gnome...
			b = 0   # ...and just dropped
		_lab_phase += 1
		game.inputs[1] = {"m": Vector2.ZERO, "b": b}
		return
	if _lab_phase == 8:
		respawn(me, spawn_point(1, 0))
		_lab_phase = 9
	elif _lab_phase == 9:
		lab_m["hut_pieces"] = SLOTS.size() - _free_slot_count(1, 1)
		lab_m["dropped_snapped"] = is_instance_valid(_lab_piece) and _lab_piece.has_meta("slot")
		_lab_phase = 10
	game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
	# RED fires whenever it's ready, at the gnome, until it falls (or 8 shots).
	var ready: bool = c.cd <= 0.0 and c.swing <= 0.0 and _aim_settled(0) and not _bucket(0, _yaw(0)).is_empty()
	var fire: bool = ready and not down[1][1] and int(lab_m["shots"]) < 8
	game.inputs[900] = {"m": Vector2.ZERO, "b": 1 if fire else 0}
	if fire:
		lab_m["shots"] = int(lab_m["shots"]) + 1
		if int(lab_m["shots"]) == 1:
			lab_m["_t1"] = _clock
	if lab_m.has("_t1") and not lab_m.has("after_1") and _clock - float(lab_m["_t1"]) > 3.2:
		lab_m["after_1"] = {"gnome_down": down[1][1], "hut_left": SLOTS.size() - _free_slot_count(1, 1)}
	if down[1][1] and not lab_m.has("shots_to_kill"):
		lab_m["shots_to_kill"] = lab_m["shots"]
	if (down[1][1] and _clock - float(lab_m.get("_t1", _clock)) > 1.0) or _clock > 50.0:
		lab_m["gnome_down"] = down[1][1]
		lab_m["wrecks"] = wrecks.get(900, 0)
		lab_report()


## A full hut (6 pieces) round BLUE's FRONT gnome; RED fires recliners (30 kg) at the gnome until it falls.
func _lab_hut() -> void:
	var c: Dictionary = cats[0]
	_lab_gnome = 0
	if _lab_phase == 0:
		_build_t = 0.0
		teams[900] = 0
		_lab_dummy = game.spawn("player", _seat_pos(0) + Vector3(0, 0.9, 0), {"peer": 900, "name": "Gunner", "color": Color.GRAY, "team": 0, "hat": TEAM_COLORS[0]})
		c.gunner = 900
		c.tgt = _clamp_tgt(0, _gnome_home(1, 0))
		_aim_at_tgt(0)
		c.load_t = 99.0
		for kind in ["door", "box", "mattress", "box", "box", "plank"]:
			_snap(_piece(1, kind, _gnome_home(1, 0) + Vector3(0, 4, 3)), 1, 0)
		for e in _bucket(0, _yaw(0)):
			reset_prop(e, _yard(0, Vector2(12.0, 0.0), 0.5))
		lab_m["shots"] = 0
		lab_m["hut"] = []
		_lab_phase = 1
		return
	if not _aim_settled(0):
		return
	game.inputs[900] = {"m": Vector2.ZERO, "b": 0}
	if c.cd <= 0.0 and c.swing <= 0.0 and not down[1][0] and int(lab_m["shots"]) < 12:
		if _bucket(0, _yaw(0)).is_empty():
			_ammo(0, "recliner", false, _rest_bucket(0, _yaw(0)) + Vector3(0, 0.6, 0))
			return
		game.inputs[900] = {"m": Vector2.ZERO, "b": 1}
		lab_m["shots"] = int(lab_m["shots"]) + 1
		lab_m["_shot_t"] = _clock
	if lab_m.has("_shot_t") and _clock - float(lab_m["_shot_t"]) > 3.9 and _clock - float(lab_m["_shot_t"]) < 3.92:
		var hp: Array = []
		for k in SLOTS.size():
			var sp = slots[1][0][k]
			hp.append(int(sp.get_meta("hp", 0)) if sp != null and is_instance_valid(sp) and sp.has_meta("slot") else 0)
		lab_m["hut"].append("".join(PackedStringArray(hp.map(func(x): return str(x)))))
	if down[1][0] or int(lab_m["shots"]) >= 12 and c.cd <= 0.0:
		lab_m["gnome_down"] = down[1][0]
		lab_m["shots_to_kill"] = lab_m["shots"] if down[1][0] else -1
		lab_report()


## Three ways into the BLUE yard for a RED player; each one must end with them back home, gnomes untouched.
func _lab_home(me) -> void:
	if _lab_phase == 0:
		_build_t = 0.0
		teams[1] = 0
		me.team = 0
		respawn(me, spawn_point(1, 0))
		lab_m["_g0"] = gnomes[1].map(func(g): return g.global_position)
		lab_m["gnome_moved"] = 0.0
		lab_m["back_s"] = []
		_lab_phase = 1
		_lab_go = _clock + 0.5
		return
	var g0: Array = lab_m["_g0"]
	for i in 3:
		lab_m["gnome_moved"] = maxf(float(lab_m["gnome_moved"]), snappedf(gnomes[1][i].global_position.distance_to(g0[i]), 0.001))
	lab_m["max_x"] = maxf(float(lab_m.get("max_x", -99.0)), snappedf(me.global_position.x, 0.01))
	if lab_m.has("_placed") and me.global_position.x < 0.0:
		lab_m["back_s"].append(snappedf(_clock - float(lab_m["_placed"]), 0.01))
		lab_m.erase("_placed")
	if _clock < _lab_go:
		return
	var front := _gnome_home(1, 0)
	match _lab_phase:
		1:   # standing in their yard, sprinting at the front gnome
			respawn(me, front + Vector3(-1.6, 0.2, 0))
			me.linear_velocity = Vector3(7.0, 0, 0)
			lab_m["_placed"] = _clock
		2:   # flung hard at the fence from our own yard
			respawn(me, Vector3(-2.5, 1.5, front.z))
			me.linear_velocity = Vector3(10.0, 9.0, 0)
		3:   # already over it, mid-air, on a line onto the gnome
			respawn(me, Vector3(2.0, 5.0, front.z))
			me.linear_velocity = _vel_to(me.global_position, front + Vector3.UP * 0.5) * 0.9
			lab_m["_placed"] = _clock
		4:
			lab_m["sent_home"] = sent_home.get(1, 0)
			lab_m["gnomes_down"] = down[1].count(true)
			lab_report()
			return
	_lab_phase += 1
	_lab_go = _clock + 2.0


func _lab_robot() -> void:
	if _lab_proj == null:
		_build_t = 0.0
		var g := _gnome_home(1, 1)
		_lab_proj = _ammo(0, "robot", false, Vector3(g.x - 4.0, 0.5, g.z - 3.0))
		lab_m["start_dist"] = Vector2(4, 3).length()
	elif down[1][1] or _clock > 20.0:
		lab_m["gnome_down"] = down[1][1]
		lab_m["robot_kills"] = robot_kills[0]
		lab_m["t"] = snappedf(_clock, 0.01)
		lab_report()


## Screenshot setup (never reports): siege phase, a half-built hut, both catapults aimed, a gunner.
func _lab_view() -> void:
	if lab_m.has("_v"):
		return
	lab_m["_v"] = true
	_build_t = 0.0
	money = [42.0, 17.0]
	cats[0].tgt = _clamp_tgt(0, _gnome_home(1, 1))
	cats[1].tgt = _clamp_tgt(1, _gnome_home(0, 0))
	_aim_at_tgt(0)
	_aim_at_tgt(1)
	for kind in ["door", "mattress", "box", "box"]:
		_snap(_piece(0, kind, _gnome_home(0, 0) + Vector3(0, 3, 4)), 0, 0)
	for kind in ["door", "box"]:
		_snap(_piece(1, kind, _gnome_home(1, 1) + Vector3(0, 3, 4)), 1, 1)
	var me = game.players_by_peer.get(1)
	if me != null and Net.lab == "siege_gunview":
		teams[1] = 0
		me.team = 0
		respawn(me, _seat_pos(0) + Vector3(0, 0.9, 0))
		cats[0].gunner = 1


## Scripted teams: build for 20 s (snapping kit pieces), then each team's gunner fires at a standing gnome
## whenever it's loaded, with a little aim wobble; the rest rebuild a loose piece every few seconds and the
## team buys from the shop when it can afford something.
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
		lab_m["built"] = [0, 0]
		lab_m["bought"] = [0, 0]
		lab_m["_build_t"] = [0.0, 0.0]
		return
	for p in _lab_bots:
		if is_instance_valid(p):
			game.inputs[p.peer_id] = {"m": Vector2.ZERO, "b": 0}
	if _winner >= 0 or _clock > 130.0:
		_lab_end()
		return
	for t in 2:
		var crew: Array = []
		for p in _lab_bots:
			if is_instance_valid(p) and team_of(p.peer_id) == t:
				crew.append(p)
		# Builders: one loose piece snapped on every (1.6 s during the build, 6 s after) per builder.
		var builders := crew.size() if _build_t > 0.0 else maxi(1, crew.size() - 1)
		lab_m["_build_t"][t] -= dt
		if lab_m["_build_t"][t] <= 0.0:
			lab_m["_build_t"][t] = (1.6 if _build_t > 0.0 else 6.0) / float(builders)
			if per == 1 and _build_t <= 0.0:
				lab_m["_build_t"][t] = 9.0   # a lone player is mostly busy gunning
			var gi := -1
			var most := 0
			for i in 3:
				if not down[t][i] and _free_slot_count(t, i) > most:
					most = _free_slot_count(t, i)
					gi = i
			if gi >= 0:
				for e in game.entities.values():
					if is_instance_valid(e) and e.has_meta("fort") and int(e.get_meta("fort")) == t and not e.has_meta("shield") \
							and not e.has_meta("slot") and not e.freeze and absf(e.global_position.x) < 21.0:
						if _snap(e, t, gi, crew[0].peer_id):
							lab_m["built"][t] += 1
						break
		if _build_t > 0.0:
			continue
		var c: Dictionary = cats[t]
		var gunner = crew[0]
		if c.gunner != gunner.peer_id:
			respawn(gunner, _seat_pos(t) + Vector3(0, 0.9, 0))
			c.gunner = gunner.peer_id
		# Shop: buy the dearest thing it can afford, now and then.
		for i in range(SHOP.size() - 1, -1, -1):
			if money[t] >= SHOP[i]["cost"] + 5 and randf() < 0.02:
				if _buy(t, i, gunner.peer_id):
					lab_m["bought"][t] += 1
					lab_m["items"] = lab_m.get("items", []) + [SHOP[i]["id"]]
				break
		var standing: Array = []
		for i in 3:
			if not down[1 - t][i]:
				standing.append(i)
		if standing.is_empty():
			continue
		if c.cd <= 0.0 and c.swing <= 0.0 and not _bucket(t, _yaw(t)).is_empty():
			if not c.has("_bot_aimed"):
				var g := _gnome_home(1 - t, standing[randi() % standing.size()])
				c.tgt = _clamp_tgt(t, g + Vector3(randf_range(-0.7, 0.7), 0, randf_range(-0.7, 0.7)))
				_aim_at_tgt(t)
				c["_bot_aimed"] = true
			elif _aim_settled(t):
				game.inputs[gunner.peer_id] = {"m": Vector2.ZERO, "b": 1}
				c.erase("_bot_aimed")


func _lab_end() -> void:
	lab_m["red_pts"] = points[0]
	lab_m["blue_pts"] = points[1]
	lab_m["winner"] = TEAM_NAMES[_winner] if _winner >= 0 else "-"
	lab_m["t"] = snappedf(_clock, 0.1)
	lab_m["money"] = [int(money[0]), int(money[1])]
	lab_m["shots"] = shots.values().reduce(func(a, b): return a + b, 0)
	lab_m["wrecks"] = wrecks.values().reduce(func(a, b): return a + b, 0)
	lab_m["ammo"] = [_count(0, "ammo"), _count(1, "ammo")]
	lab_report()
