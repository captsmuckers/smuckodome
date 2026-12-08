extends "res://scripts/modes/mode.gd"
## Teams. Two back yards, one tall fence, ONE brick TOWER each with 100 HP. Destroy theirs to win.
## BUILD (20 s): carry fort pieces to your tower and press Use (or just drop them there): each one snaps into
##   the next free slot of a hut round the tower (roofs first, then walls). Snapped pieces stay put until a
##   shot knocks them loose; grabbing one pulls it off again.
## SIEGE: one GUNNER per catapult. Click MAN IT on the gunner post, then the stick slides the landing ring anywhere in
##   their yard and Jump fires. The bucket reloads itself from your junk pile (junk that lands in your yard
##   becomes yours). Teammates load special ammo (Use while holding it by the bucket). People can't be fired.
## DAMAGE: anything of theirs that hits your tower at speed takes mass x speed x DMG_K HP off it (a cinder
##   block ~11, a recliner ~22, a flamingo the minimum 2). Hut pieces in the way soak the hit instead.
## NO CROSSING: a player-only wall stands over the fence, and anyone who ends up in the other yard anyway is
##   sent straight home (so nobody can knock their tower about by hand).
## ALLOWANCE: team money from time, deliveries, damage, catches. The SHOP counter sells one shot each, dropped
##   straight into your bucket (watermelon, bowling ball, wind-up robot, THE TOILET); the UPGRADES counter sells
##   team upgrades (brick patch, quick reload, spiked junk). BRACE: the plunger by your tower restores every
##   hut piece (team cooldown). Every one of these is a world button (scripts/world_buttons.gd): aim, click.
## Tower at 0 HP loses on the spot; at the bell the tower with more HP left wins.

const BUILD_TIME := 20.0
const ROUND_TIME := 180.0   # (240 -> 180, review 3.7: a game that can stall)
const CATCH_R := 1.2       # catch reach (1.7 -> 1.2, review 3.7 S5), and you must face the shot:
const CATCH_FACE := 0.5    # cos of the widest angle between where you look and where it comes from (60 deg)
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
# The tower, in yard coordinates (x = distance from the fence, z). Off to one side, so the gunner has to aim.
const TOWER := Vector2(15.5, -2.5)
const TOWER_W := 1.3       # footprint (square)
const TOWER_H := 2.2       # just under the hut roof
const TOWER_HP := 100.0
const DMG_K := 0.05        # tower damage per kg*m/s of impact
const MIN_HIT_V := 4.0     # slower than this is a bump, not a hit
const MIN_DMG := 2.0       # however light the junk, a real hit chips it
const MAX_DMG := 30.0
const ROBOT_DMG := 1.0     # per wind-up robot bonk (one every 0.8 s while it's at the tower)
const TOILET_DMG := 12.0   # the toilet's splash on top of its own hit, when it lands within 4 m
const HUT_BLEED := 0.25    # a shot that hits a hut piece still does this share of its damage to the tower
const PAY_PER_HP := 0.3    # allowance per HP dealt...
const PITY_PER_HP := 0.1   # ...and for the team taking it
const BRACE_CD := 40.0     # the BRACE ability, per team
const SEAT_SPOT := Vector2(-0.3, 3.3)   # the gunner post, relative to the pivot (x toward the enemy)
const INCOME := 0.75       # $ per second per team during the siege
const BUILD_INCOME := 0.25
const DELIVERY := 1.0      # each launched thing that lands in their yard pays this
const AMMO_CAP := 10       # junk per team before the pile stops refilling
const JUNK_EVERY := 6.0
const LOAD_R := 6.0        # the bucket reloads itself from junk this close
const SNAP_R := 2.8        # how close to your tower a fort piece snaps on
const ROOF_Y := 2.32       # underside of the hut roof (the tower tops out at 2.2)
const WALL_Y := 1.55
# Fort slots round the tower, in fill order: [kind, x toward the enemy, z].
# Shots aimed at the tower cross roof height ~0.7 m in front of its middle, so the first roof sits forward;
# the porch roof and the outer wall catch the short ones.
const SLOTS := [["roof", 0.5, 0.0], ["front", 1.2, 0.0], ["roof", -0.45, 0.0], ["roof", 1.45, 0.0], ["side", 0.0, -1.2],
	["side", 0.0, 1.2], ["front", 2.3, 0.0], ["back", -1.2, 0.0]]
# The allowance shop: one shot each, dropped straight into your bucket. "at": the item's spot on the SHOP counter.
const SHOP := [
	{"id": "melon", "name": "WATERMELON", "cost": 10, "what": "splat! knocks people over", "at": Vector2(11.8, -10.75), "color": Color(0.35, 0.85, 0.35)},
	{"id": "bowling", "name": "BOWLING BALL", "cost": 20, "what": "smashes fort pieces", "at": Vector2(13.2, -10.75), "color": Color(0.6, 0.5, 1.0)},
	{"id": "robot", "name": "WIND-UP ROBOT", "cost": 25, "what": "walks to their tower, chips it", "at": Vector2(14.6, -10.75), "color": Color(0.8, 0.85, 0.95)},
	{"id": "toilet", "name": "THE TOILET", "cost": 50, "what": "flattens a fort, +12 splash", "at": Vector2(16.0, -10.75), "color": Color(1.0, 0.85, 0.2)},
]
# Team upgrades: bought once, they last the whole round. The patch: up to PATCH_MAX times, dearer each time.
# "at": the upgrade's spot on the UPGRADES counter.
const UPGRADES := [
	{"id": "patch", "name": "BRICK PATCH", "cost": 15, "what": "+15 HP (3 max, +$10 each)", "at": Vector2(11.0, 10.75), "color": Color(0.85, 0.45, 0.35)},
	{"id": "reload", "name": "QUICK RELOAD", "cost": 30, "what": "reload 4 s -> 2.5 s", "at": Vector2(12.6, 10.75), "color": Color(0.4, 0.85, 0.9)},
	{"id": "spiked", "name": "SPIKED JUNK", "cost": 35, "what": "+50% tower damage", "at": Vector2(14.2, 10.75), "color": Color(0.95, 0.55, 0.2)},
]
const PATCH_HP := 15.0
const PATCH_MAX := 3
const PATCH_STEP := 10     # each patch costs this much more than the last
const QUICK_RELOAD := 2.5
const SPIKED_MUL := 1.5

var cats: Array = []       # per team: {arm, base, r, swing, cd, aim, dist, tgt, gunner, yaw_prev, load_t}
var hp := [TOWER_HP, TOWER_HP]
var slots: Array = []      # [team][slot] -> snapped piece or null
var owned := [{}, {}]      # per team: upgrade id -> true
var brace_cd := [0.0, 0.0]
var _tower_col := [null, null]   # the tower's collider (switched off when it falls)
var _vmem := {}            # eid -> velocity last tick, for things near a tower (the hit speed)
var money := [0.0, 0.0]
var _build_t := BUILD_TIME
var _clock := 0.0
var _prev_b := {}
var _raw := {}             # peer -> {m, b} read before the gunner's input was pinned
var _held_prev := {}       # peer -> what they held last tick (dropping a fort piece by the tower snaps it)
var _junk_t := [3.0, 3.0]
var _winner := -1
var _flying: Array = []    # [body, launch time, team]
var _shot_id := 0
# awards
var damage := {}           # peer -> tower HP dealt
var braces := {}
var snaps := {}
var wrecks := {}
var rips := {}
var shots := {}
var catches := {}
var blocks := {}
var spenders := {}
var robot_dmg := [0.0, 0.0]
var sent_home := {}


func _init() -> void:
	cam_dist = 11.0
	cam_pitch = -30.0
	title = "NEIGHBOR SIEGE"
	blurb = "Knock their tower down."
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


## The tower's footprint centre on the ground.
func _tower_pos(t: int) -> Vector3:
	return _yard(t, TOWER)


func _upg_pos(t: int, i: int) -> Vector3:
	return _yard(t, UPGRADES[i]["at"])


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
func _slot_pos(t: int, k: int) -> Vector3:
	var s: Array = SLOTS[k]
	var g := _tower_pos(t)
	return Vector3(g.x + _f(t) * float(s[1]), ROOF_Y if s[0] == "roof" else WALL_Y, g.z + float(s[2]))


func _shop_pos(t: int, i: int) -> Vector3:
	return _yard(t, SHOP[i]["at"])


func spawn_data(pid: int) -> Dictionary:
	return team_spawn_data(pid)


## Team identity (scripts/ui/team_banner.gd): the camera starts turned toward your own tower.
func home_dir(team: int, from: Vector3) -> Vector3:
	return _yard(team, TOWER) - from


func spawn_point(pid: int, idx: int) -> Vector3:
	var t := team_of(pid)
	return _yard(t, Vector2(5.0 + (idx % 2) * 1.3, 3.8 + (idx / 2 % 3) * 1.3), 1.3)


## Pre-match SETTINGS (docs/designs/prematch_screen.md 4.2), read with setting(id) on the server.
static func settings() -> Array:
	return [
		{"id": "round_time", "label": "ROUND TIME", "default": 180, "applies": "level", "choices": [[120, "2:00"], [180, "3:00"], [300, "5:00"]],
			"help": "When the bell rings. The tower with more HP wins then."},
		{"use": "bots"},
	]


func build_static() -> void:
	if game != null and game.is_server:
		time_left = float(setting("round_time"))   # (here, before game.gd's short-rounds cut)
	wall_in(Vector3(-21, -3, -12), Vector3(21, 0, 12))   # hard walls: nobody leaves the map (playtest 2026-11-28)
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
		# The gunner post: a post with a wheel beside the catapult, a big MAN IT button on the wheel's hub (no
		# floor mat: 2026-11-29 "pads are a terrible design") and an LED over it (FREE / the gunner's name).
		var cp := _seat_pos(t)
		Build.box(self, Vector3(0.2, 1.1, 0.2), cp + Vector3(0, 0.55, -0.6), DARK_WOOD)
		Build.cyl(self, 0.38, 0.08, cp + Vector3(0, 1.15, -0.6), col.darkened(0.2), Vector3(90, 0, 0), false)
		buttons.add(self, "gun.%d" % t, self, WorldButtons.face(cp + Vector3(0, 1.15, -0.555), Vector3.BACK, Vector3.UP),
			{"label": "MAN IT", "glyph": "MAN IT", "round": true, "size": Vector3(0.34, 0.09, 0.34), "glyph_h": 0.075,
			"color": Color(0.9, 0.18, 0.15), "team": t, "led": "gun.%d" % t})
		Build.box(self, Vector3(0.08, 0.5, 0.08), cp + Vector3(0, 1.6, -0.62), DARK_WOOD, Vector3.ZERO, false)
		buttons.led(self, "gun.%d" % t, self, WorldButtons.face(cp + Vector3(0, 1.92, -0.6), Vector3.BACK, Vector3.UP),
			{"size": Vector2(0.95, 0.24), "text": "FREE"})
		Build.hint(self, "GUNNER", cp + Vector3(0, 2.35, -0.6), 32, gold, 16.0)
		_build_brace(t, col)
		# The tower: brick, a team band, battlements, a door, a flag over the hut roof. Posts carry the hut.
		var tp := _tower_pos(t)
		var tv := Node3D.new()
		add_child(tv)
		_tower_vis[t] = tv
		_tower_col[t] = Build.box(tv, Vector3(TOWER_W, TOWER_H, TOWER_W), tp + Vector3(0, TOWER_H * 0.5, 0), BRICK)
		Build.box(tv, Vector3(TOWER_W + 0.06, 0.28, TOWER_W + 0.06), tp + Vector3(0, 1.5, 0), col, Vector3.ZERO, false)
		for cx in [-0.45, 0.45]:
			for cz in [-0.45, 0.45]:
				Build.box(tv, Vector3(0.3, 0.1, 0.3), tp + Vector3(cx, TOWER_H + 0.05, cz), BRICK.darkened(0.2), Vector3.ZERO, false)
		Build.box(tv, Vector3(0.05, 0.85, 0.55), tp + Vector3(_f(t) * (TOWER_W * 0.5 + 0.03), 0.43, 0), DARK_WOOD, Vector3.ZERO, false)
		Build.cyl(tv, 0.035, 2.0, tp + Vector3(0, TOWER_H + 1.0, 0), Color(0.85, 0.85, 0.85), Vector3.ZERO, false)
		Build.box(tv, Vector3(0.05, 0.42, 0.7), tp + Vector3(0, TOWER_H + 1.75, 0.36), col, Vector3.ZERO, false)
		# What's left when it falls (shown by the client once the synced HP hits 0).
		var rb := Node3D.new()
		add_child(rb)
		rb.visible = false
		_rubble[t] = rb
		for i in 7:
			var a := float(i) * 2.4
			Build.box(rb, Vector3(0.45, 0.3, 0.35), tp + Vector3(cos(a) * (0.2 + i * 0.12), 0.15, sin(a) * (0.2 + i * 0.12)), BRICK, Vector3(0, i * 37, 0), false)
		Build.box(self, Vector3(4.6, 0.02, 3.2), tp + Vector3(_f(t) * 0.7, 0.01, 0), col.darkened(0.3), Vector3.ZERO, false)
		for cx in [-1.25, 1.25, 1.95]:
			for cz in [-1.25, 1.25]:
				Build.box(self, Vector3(0.09, ROOF_Y, 0.09), tp + Vector3(_f(t) * cx, ROOF_Y * 0.5, cz), WOOD.lightened(0.2), Vector3.ZERO, false)
		# The UPGRADES and SHOP counters: a button per thing on a slanted console, its name and price on an LED.
		_build_counter(t, 1, UPGRADES, "upg")
		Build.board(self, "UPGRADES\nlast the whole round", _yard(t, Vector2(12.6, 11.55)), 180.0, 36, Build.SIGN_INK, gold.lerp(WHITE, 0.4), 1.0)
		_build_counter(t, -1, SHOP, "shop")
		Build.board(self, "SHOP\ndrops into your bucket", _yard(t, Vector2(13.9, -11.55)), 0.0, 36, Build.SIGN_INK, gold.lerp(WHITE, 0.4), 1.0)
	# Kenney neighbourhood around the play area (visual only)
	Build.surround(self, Vector3(0, 0, 0), Vector2(21, 12), 17, "nwe")
	if not Net.dedicated:
		_build_arcs()
		_build_ghosts()
		_build_bars()
		_build_ui()


# ------------------------------------------------------------------ world buttons (scripts/world_buttons.gd)
# 2026-11-29, the owner: "Pads are a terrible design across the board." Everything you used to stand on is a
# button on an object now, aimed with the crosshair and clicked ({grab}; {use} works too):
#   shop.<t>.<i>  the SHOP counter (one shot into your bucket)    upg.<t>.<i>  the UPGRADES counter
#   gun.<t>       MAN IT on the gunner post (press again to get off)   brace.<t>  the BRACE plunger by the tower
# Each has an LED with the same id. Only your own team's buttons light up (team), and refusals flash on the
# LED (NEED $6, SOLD OUT, 23), never as a line on screen.
const COUNTER_H := 0.95
const COUNTER_TILT := 40.0
const COUNTER_D := 0.7


## A counter along the yard's edge (zs = +1: the +z edge, facing -z; -1: the -z edge): a slanted console with
## one button per item, the items standing behind it, an LED with the name and price under each button.
func _build_counter(t: int, zs: int, items: Array, kind: String) -> void:
	var x0: float = items[0]["at"].x
	var x1: float = items[items.size() - 1]["at"].x
	var gap := (x1 - x0) / float(maxi(1, items.size() - 1))
	var length := x1 - x0 + gap
	var zc := float(zs) * (absf(items[0]["at"].y) + 0.0)
	var c := _yard(t, Vector2((x0 + x1) * 0.5, zc))
	Build.box(self, Vector3(length, COUNTER_H, COUNTER_D), c + Vector3(0, COUNTER_H * 0.5, 0), WOOD)
	Build.box(self, Vector3(length + 0.08, 0.06, COUNTER_D + 0.08), c + Vector3(0, COUNTER_H + 0.03, 0), DARK_WOOD, Vector3.ZERO, false)
	var a := deg_to_rad(COUNTER_TILT)
	var n := Vector3(0, cos(a), -float(zs) * sin(a))      # out of the console, up and toward the yard
	var up := Vector3(0, sin(a), float(zs) * cos(a))      # up the slope
	var front := -float(zs)                               # the counter's front face looks this way (z)
	var con := c + Vector3(0, COUNTER_H + 0.06 + 0.13, front * (COUNTER_D * 0.5 - 0.2))
	Build.box(self, Vector3(length - 0.1, 0.05, 0.38), con, Color(0.16, 0.15, 0.17), Vector3(-float(zs) * COUNTER_TILT, 0, 0), false)
	for i in items.size():
		var it: Dictionary = items[i]
		var at := _yard(t, it["at"])
		var bid := "%s.%d.%d" % [kind, t, i]
		var col: Color = it["color"]
		buttons.add(self, bid, self, WorldButtons.face(Vector3(at.x, con.y, con.z) + n * 0.026, n, up),
			{"label": it["name"], "glyph": "BUY", "color": col, "size": Vector3(0.3, 0.08, 0.24), "team": t, "led": bid})
		buttons.led(self, bid, self, WorldButtons.face(Vector3(at.x, COUNTER_H * 0.52, c.z + front * (COUNTER_D * 0.5 + 0.002)), Vector3(0, 0, front), Vector3.UP),
			{"size": Vector2(gap - 0.14, 0.3), "text_h": 0.1, "text": "%s\n$%d" % [it["name"], it["cost"]]})
		# the thing itself, standing on the counter behind its button
		var on := Vector3(at.x, COUNTER_H + 0.06, c.z - front * 0.14)
		match str(it["id"]):
			"melon":
				Build.model(self, "food/watermelon", on, Vector3(0.42, 0.42, 0.42))
			"bowling":
				Build.cyl(self, 0.17, 0.32, on + Vector3(0, 0.16, 0), Color(0.12, 0.1, 0.3), Vector3.ZERO, false)
			"robot":
				Build.box(self, Vector3(0.3, 0.34, 0.24), on + Vector3(0, 0.17, 0), Color(0.75, 0.78, 0.82), Vector3.ZERO, false)
				Build.box(self, Vector3(0.2, 0.06, 0.02), on + Vector3(0, 0.24, front * 0.13), Color(0.3, 0.9, 1.0), Vector3.ZERO, false)
			"toilet":
				Build.model(self, "furniture/toilet", on, Vector3(0.5, 0.6, 0.55))
			"patch":
				for k in 3:
					Build.box(self, Vector3(0.24, 0.11, 0.12), on + Vector3(-0.13 + k * 0.13, 0.055 + (k % 2) * 0.11, 0), BRICK, Vector3.ZERO, false)
			"reload":
				Build.cyl(self, 0.13, 0.04, on + Vector3(0, 0.25, 0), Color(0.85, 0.85, 0.8), Vector3(90, 0, 0), false)
				Build.box(self, Vector3(0.04, 0.22, 0.04), on + Vector3(0, 0.11, 0), DARK_WOOD, Vector3.ZERO, false)
			"spiked":
				Build.box(self, Vector3(0.3, 0.3, 0.3), on + Vector3(0, 0.15, 0), Color(0.5, 0.5, 0.52), Vector3.ZERO, false)
				for k in 4:
					Build.box(self, Vector3(0.05, 0.16, 0.05), on + Vector3(-0.1 + (k % 2) * 0.2, 0.36, -0.1 + (k / 2) * 0.2), col, Vector3.ZERO, false)
		if not Net.dedicated:   # what it does, on a little card standing behind it (flat, so the cards never overlap)
			var card := Label3D.new()
			card.text = it["what"]
			card.font_size = 48
			card.pixel_size = 0.13 / 48.0
			card.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
			card.width = (gap - 0.25) / card.pixel_size
			card.modulate = Color(1, 0.97, 0.88)
			card.outline_size = 10
			card.outline_modulate = Color(0.1, 0.07, 0.05)
			card.double_sided = false
			card.position = Vector3(at.x, 1.68, c.z - front * 0.25)
			card.rotation.y = 0.0 if front > 0.0 else PI
			add_child(card)


## The BRACE plunger: a hazard-striped box on a post beside the hut, facing the catapult side; its LED counts
## the team cooldown down.
func _build_brace(t: int, col: Color) -> void:
	var at := _brace_post(t)
	var n := Vector3(_f(t), 0, 0)
	Build.box(self, Vector3(0.16, 1.0, 0.16), at + Vector3(0, 0.5, 0), DARK_WOOD)
	Build.box(self, Vector3(0.14, 0.42, 0.5), at + Vector3(0, 1.12, 0), Color(0.95, 0.8, 0.15))
	for k in 3:
		Build.box(self, Vector3(0.145, 0.06, 0.5), at + Vector3(0, 0.96 + k * 0.13, 0), BLACK, Vector3(0, 0, 0), false)
	buttons.add(self, "brace.%d" % t, self, WorldButtons.face(at + Vector3(0, 1.12, 0) + n * 0.07, n, Vector3.UP),
		{"label": "BRACE", "glyph": "BRACE", "round": true, "size": Vector3(0.3, 0.1, 0.3), "glyph_h": 0.07,
		"color": Color(0.95, 0.35, 0.1), "team": t, "led": "brace.%d" % t})
	buttons.led(self, "brace.%d" % t, self, WorldButtons.face(at + Vector3(0, 1.55, 0) + n * 0.02, n, Vector3.UP),
		{"size": Vector2(0.5, 0.2), "text": "BRACE"})
	Build.box(self, Vector3(0.05, 0.25, 0.05), at + Vector3(0, 1.42, 0), DARK_WOOD, Vector3.ZERO, false)
	Build.box(self, Vector3(0.03, 0.08, 0.58), at + Vector3(0, 1.34, 0), col.darkened(0.2), Vector3.ZERO, false)   # (a team stripe)


## Where the BRACE post stands: beside the hut, on the yard's open side, toward the catapult.
func _brace_post(t: int) -> Vector3:
	return _yard(t, Vector2(TOWER.x - 1.0, TOWER.y + 2.15))


func _bkey(bid: String) -> String:
	return "m|" + bid


## Server: a press that passed reach, sight, team and rate (world_buttons.gd).
func on_button(pid: int, bid: String) -> void:
	var parts := bid.split(".")
	var t := int(parts[1])
	match parts[0]:
		"shop":
			_buy(t, int(parts[2]), pid)
		"upg":
			_upgrade(t, int(parts[2]), pid)
		"gun":
			var c: Dictionary = cats[t]
			if c.gunner == pid:
				c.gunner = 0
			elif c.gunner == 0:
				c.gunner = pid
				c["pull"] = 1.2   # (pressed from up to 3 m away: pulled onto the post)
			_led_tick()
		"brace":
			_brace(t, pid)


func button_enabled(pid: int, bid: String) -> bool:
	var parts := bid.split(".")
	var t := int(parts[1])
	match parts[0]:
		"gun":
			return cats.size() > t and (cats[t].gunner == 0 or cats[t].gunner == pid)
		"brace":
			return _build_t <= 0.0 and brace_cd[t] <= 0.0
	return true


func button_refused(pid: int, bid: String, why: String) -> void:
	var parts := bid.split(".")
	var t := int(parts[1])
	if why == "disabled" and parts[0] == "gun":
		buttons.flash(pid, "m", bid, "TAKEN")
	elif why == "disabled" and parts[0] == "brace":
		buttons.flash(pid, "m", bid, "AFTER BUILD" if _build_t > 0.0 else str(ceili(brace_cd[t])))


## Client: lit = worth pressing for me now (my team is checked by world_buttons.gd).
func button_lit(bid: String) -> bool:
	var parts := bid.split(".")
	var t := int(parts[1])
	var fl := _cl_flags(t)
	match parts[0]:
		"upg":
			var id: String = UPGRADES[int(parts[2])]["id"]
			if id == "patch":
				return (fl >> 29) & 3 < PATCH_MAX
			return not (fl & (1 << (26 if id == "reload" else 27)))
		"gun":
			var me = _cl_me()
			var mine: bool = me != null and (fl & 128) and _near2(me.global_position, _seat_pos(t), 0.8)
			return not (fl & 128) or mine
		"brace":
			return not (fl & 32) and (fl & (1 << 28)) != 0
	return true


func button_label(bid: String) -> String:
	if bid.begins_with("gun."):
		var t := int(bid.get_slice(".", 1))
		var me = _cl_me()
		if me != null and (_cl_flags(t) & 128) and _near2(me.global_position, _seat_pos(t), 0.8):
			return "GET OFF"
	return ""


## Client: each LED's text from the synced catapult flags (null = the server's text: the gunner, BRACE).
func led_text(lid: String):
	var parts := lid.split(".")
	var t := int(parts[1])
	var fl := _cl_flags(t)
	var cash := (fl >> 8) & 1023
	var ok := Color(0.55, 1.0, 0.55)
	var short := Color(1.0, 0.4, 0.3)
	match parts[0]:
		"shop":
			var it: Dictionary = SHOP[int(parts[2])]
			return ["%s\n$%d" % [it["name"], it["cost"]], ok if cash >= int(it["cost"]) else short]
		"upg":
			var i := int(parts[2])
			var up: Dictionary = UPGRADES[i]
			var np := (fl >> 29) & 3
			if up["id"] == "patch":
				if np >= PATCH_MAX:
					return ["BRICK PATCH\nSOLD OUT", Color(0.7, 0.7, 0.7)]
				var cost := _upg_cost(t, i, np)
				return ["BRICK PATCH %d/%d\n$%d" % [np + 1, PATCH_MAX, cost], ok if cash >= cost else short]
			if fl & (1 << (26 if up["id"] == "reload" else 27)):
				return ["%s\nOWNED" % up["name"], Color(1, 0.85, 0.35)]
			return ["%s\n$%d" % [up["name"], up["cost"]], ok if cash >= int(up["cost"]) else short]
		"brace":
			if fl & 32:
				return ["BUILD", short]   # (BRACE opens when the siege starts)
	return null


## Server: the LEDs only the server knows (the gunner's name, the BRACE countdown); sent when they change.
func _led_tick() -> void:
	if not multiplayer.has_multiplayer_peer() or not multiplayer.is_server() or cats.size() < 2:
		return
	for t in 2:
		var g: int = cats[t].gunner
		buttons.set_led("m", "gun.%d" % t, pname_of(g).to_upper().left(12) if g != 0 else "FREE", Color(1, 0.85, 0.35) if g != 0 else Color(0.55, 1.0, 0.55))
		if brace_cd[t] > 0.0:
			buttons.set_led("m", "brace.%d" % t, str(ceili(brace_cd[t])), Color(1.0, 0.4, 0.3))
		else:
			buttons.set_led("m", "brace.%d" % t, "READY", Color(0.55, 1.0, 0.55))


## A short word on a button's LED for one player (a refusal), or for a whole team (a buy).
func _say(pid: int, lid: String, text: String, team := false, col := Color(1, 0.3, 0.25)) -> void:
	if pid <= 0:
		return
	if team:
		for p in team_players(team_of(pid)):
			buttons.flash(p.peer_id, "m", lid, text, 1.6, col)
	else:
		buttons.flash(pid, "m", lid, text, 1.4, col)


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
		var sl: Array = []
		sl.resize(SLOTS.size())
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


## The fort kit lies round the tower (a couple of spares further off, for rebuilding).
const KIT := [["door", 13.9, 2.9, 0.1], ["box", 15.0, 0.6, 0.5], ["door", 17.4, 1.3, 0.1], ["box", 18.4, 0.4, 0.5],
	["mattress", 18.8, -3.0, 0.2], ["box", 18.4, -5.8, 0.5], ["plank", 15.5, -5.9, 0.15], ["box", 12.8, -5.6, 0.5],
	["door", 11.6, -3.6, 0.1], ["bin", 12.2, 3.2, 0.5], ["sandbag", 16.2, 3.2, 0.2], ["box", 10.6, -7.0, 0.5]]


func _fort_kit(t: int) -> void:
	for k in KIT:
		_piece(t, k[0], _yard(t, Vector2(k[1], k[2]), k[3]))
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
func _slot_xf(t: int, k: int, piece) -> Transform3D:
	var kind: String = SLOTS[k][0]
	var fwd := Vector3(_f(t), 0, 0)
	var side := Vector3(0, 0, 1)
	var d: Dictionary = piece.data
	var dims := _dims(d)
	var pos := _slot_pos(t, k)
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


func _free_slot(t: int) -> int:
	for k in SLOTS.size():
		var s = slots[t][k]
		if s == null or not is_instance_valid(s) or not s.has_meta("slot"):
			return k
	return -1


## True when pos is close enough to team t's standing tower for a fort piece to snap on.
func _at_tower(t: int, pos: Vector3, r := SNAP_R) -> bool:
	var c := _tower_pos(t) + Vector3(_f(t) * 0.7, 0, 0)   # the hut reaches further forward than back
	return hp[t] > 0.0 and _near2(pos, c, r)


## Snap a fort piece into team t's next free hut slot. It freezes there until a shot knocks it loose.
func _snap(piece, t: int, by := 0) -> bool:
	var k := _free_slot(t)
	if k < 0:
		return false
	for q in players():
		if q.grab_target == piece:
			q._release()
			q.grab_lock = true
	game.untape(piece)
	# Teleport first, then freeze STATIC: a kinematic freeze would sweep it into the slot and swat people.
	piece.freeze = false
	piece.global_transform = _slot_xf(t, k, piece)
	piece.linear_velocity = Vector3.ZERO
	piece.angular_velocity = Vector3.ZERO
	piece.last_v = Vector3.ZERO
	piece.freeze_mode = RigidBody3D.FREEZE_MODE_STATIC
	piece.freeze = true
	piece.set_meta("slot", [t, k])
	piece.set_meta("grab_frozen", true)   # (people can still grab it: that pulls it off, _hands_tick; review 3.7 S2)
	piece.set_meta("hp", _piece_hp(piece))
	slots[t][k] = piece
	game.fx("tape", piece.global_position, 1.0)
	if by != 0:
		snaps[by] = snaps.get(by, 0) + 1
	return true


## Hits a snapped piece takes before it's knocked loose (the mattress takes 3).
func _piece_hp(piece) -> int:
	return 3 if piece.data.get("bounce", 0.0) > 0.5 else 2


## Knock a snapped piece loose. push = its new velocity.
func _unslot(piece, push := Vector3.ZERO) -> void:
	if not is_instance_valid(piece) or not piece.has_meta("slot"):
		return
	var s: Array = piece.get_meta("slot")
	slots[s[0]][s[1]] = null
	piece.remove_meta("slot")
	piece.remove_meta("hp")
	piece.remove_meta("grab_frozen")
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
		for k in SLOTS.size():
			var s = slots[t][k]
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


## Use while holding something (player.gd calls this). Near your bucket: load it. Near your tower: snap it on.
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
		if _at_tower(t, p.global_position) and not _snap(held, t, p.peer_id):
			game.announce("Your hut is finished. Keep that one for repairs")
	return true   # no free taping in this mode


## Fort pieces dropped by your tower snap on; grabbing a snapped piece pulls it off.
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
			if _at_tower(t, prev.global_position, 2.2):
				_snap(prev, t, p.peer_id)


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
			for tt in 2:
				if _near2(pos, _tower_pos(tt), 4.0) and teams.get(by, 1 - tt) != tt:
					_damage(tt, TOILET_DMG, by)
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


## Things sitting in the bucket (free props; not people, snapped pieces or held things).
func _bucket(t: int, yaw: float) -> Array:
	var q := PhysicsShapeQueryParameters3D.new()
	var s := SphereShape3D.new()
	s.radius = 0.95
	q.shape = s
	q.transform = Transform3D(Basis(), _rest_bucket(t, yaw) + Vector3.UP * 0.35)
	var out: Array = []
	for h in get_world_3d().direct_space_state.intersect_shape(q, 32):
		var body = h["collider"]
		if not (body is RigidBody3D) or out.has(body) or body.freeze:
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
		if pressed & (1 | 4):   # the throw button fires (review 3.7 N1); jump still does too
			for t in 2:
				if cats[t].gunner == p.peer_id:
					_fire(t, p.peer_id)
	for t in 2:
		_gun_tick(t, dt)


## {use} not aimed at a button: the gunner gets off. (Taking the post, the shop, the upgrades and BRACE are
## world buttons now: on_button.)
func _use_pressed(p) -> void:
	for t in 2:
		var c: Dictionary = cats[t]
		if c.gunner == p.peer_id:
			c.gunner = 0
			_led_tick()
			return


## The gunner: pinned to the post, the stick slides the ring around their yard (camera-relative).
func _gun_tick(t: int, dt: float) -> void:
	var c: Dictionary = cats[t]
	if c.gunner == 0:
		return
	var p = game.players_by_peer.get(c.gunner)
	var pull := float(c.get("pull", 0.0))
	c["pull"] = maxf(0.0, pull - dt)
	if p == null or not is_instance_valid(p) or p.knocked > 0.0 or p.grab_target != null or p.vehicle != null \
			or not _near2(p.global_position, _seat_pos(t), 3.6 if pull > 0.0 else 1.8):
		c.gunner = 0
		_led_tick()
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
	var hv := (Vector3(spot.x - p.global_position.x, 0, spot.z - p.global_position.z) * 6.0).limit_length(6.0)
	p.linear_velocity = Vector3(hv.x, p.linear_velocity.y, hv.z)
	p.facing = Vector3(_f(t), 0, 0)


func _fire(t: int, pid: int) -> void:
	var c: Dictionary = cats[t]
	if _build_t > 0.0:
		# only the gunner who tried hears it, on the post's LED (review 3.7 S4: it was everyone's screen)
		buttons.flash(pid, "m", "gun.%d" % t, "BUILD %d" % int(ceil(_build_t)), 1.2)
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
	c.swing = 1.8
	c.cd = QUICK_RELOAD if owned[t].has("reload") else RELOAD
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
			# The hut soaks most of it; a bit still shakes the tower (once per shot).
			var ft: int = int(piece.get_meta("fort", -1))
			if ft >= 0 and ft != int(b.get_meta("live_team", ft)) and not hit.has(-1):
				hit.append(-1)
				_damage(ft, clampf(b.mass * b.last_v.length() * DMG_K, MIN_DMG, MAX_DMG) * HUT_BLEED, int(b.get_meta("last_toucher", 0)), true)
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
				game.announce("BLOCKED!")
				_landed(b)
				return true
			continue
		var held: int = int(_read(p).b)
		# facing the shot: where you look vs where it comes from (review 3.7 S5)
		var from := -Vector3(b.linear_velocity.x, 0, b.linear_velocity.z)
		var facing: bool = from.length() < 0.5 or (p.aim_flat as Vector3).dot(from.normalized()) >= CATCH_FACE
		if (held & 2) and p.grab_target == null and d < CATCH_R and facing and b.has_meta("boom"):
			# a special bursts in your hands: the melon splats, the toilet lands on you, the ball flattens you
			var kind: String = b.get_meta("boom")
			var by: int = b.get_meta("last_toucher", 0)
			_landed(b)
			if kind == "bowling":
				p.knock(1.6)
				p.apply_central_impulse(b.linear_velocity * minf(b.mass, 20.0) * 0.3)
			else:
				_burst(kind, bp, by)
				b.remove_meta("boom")
				if kind != "toilet":
					b.dead = true
					game.despawn(b.eid)
			return true
		if (held & 2) and p.grab_target == null and d < CATCH_R and facing:
			b.linear_velocity = p.linear_velocity
			b.angular_velocity = Vector3.ZERO
			b.last_v = b.linear_velocity
			_landed(b)
			p._grab(b)
			catches[p.peer_id] = catches.get(p.peer_id, 0) + 1
			money[team_of(p.peer_id)] += 3.0
			game.announce("CAUGHT!")
			return true
	return false


# ------------------------------------------------------------------ allowance & shop

func _buy(t: int, i: int, pid: int) -> bool:
	var lid := "shop.%d.%d" % [t, i]
	if team_of(pid) != t:
		return false
	var it: Dictionary = SHOP[i]
	var cost: int = it["cost"]
	if money[t] < cost:
		_say(pid, lid, "NEED $%d" % ceili(cost - money[t]))
		return false
	money[t] -= cost
	spenders[pid] = spenders.get(pid, 0) + cost
	_ammo(t, it["id"], false, _rest_bucket(t, _yaw(t)) + Vector3(0, 0.7, 0))
	game.fx("poof", _rest_bucket(t, _yaw(t)) + Vector3(0, 0.9, 0), 1.0)
	_say(pid, lid, "IN BUCKET", true, Color(0.55, 1.0, 0.55))
	_sync_flags()
	return true


## What upgrade i costs team t now (the patch gets dearer). Works on clients too, from the synced count.
func _upg_cost(t: int, i: int, patches := -1) -> int:
	var it: Dictionary = UPGRADES[i]
	if it["id"] != "patch":
		return it["cost"]
	var n: int = patches if patches >= 0 else int(owned[t].get("patch", 0))
	return int(it["cost"]) + PATCH_STEP * n


func _upgrade(t: int, i: int, pid: int) -> bool:
	if team_of(pid) != t:
		return false
	var it: Dictionary = UPGRADES[i]
	var id: String = it["id"]
	var cost: int = _upg_cost(t, i)
	var lid := "upg.%d.%d" % [t, i]
	if id == "patch" and int(owned[t].get("patch", 0)) >= PATCH_MAX:
		_say(pid, lid, "SOLD OUT")
		return false
	if owned[t].has(id) and id != "patch":
		_say(pid, lid, "OWNED")
		return false
	if id == "patch" and hp[t] >= TOWER_HP:
		_say(pid, lid, "FULL HP")
		return false
	if money[t] < cost:
		_say(pid, lid, "NEED $%d" % ceili(cost - money[t]))
		return false
	money[t] -= cost
	spenders[pid] = spenders.get(pid, 0) + cost
	if id == "patch":
		owned[t]["patch"] = int(owned[t].get("patch", 0)) + 1
		hp[t] = minf(TOWER_HP, hp[t] + PATCH_HP)
		game.fx("tape", _tower_pos(t) + Vector3.UP * 1.2, 1.2)
		_say(pid, lid, "%d HP" % ceili(hp[t]), true, Color(0.55, 1.0, 0.55))
	else:
		owned[t][id] = true
		_say(pid, lid, "BOUGHT", true, Color(0.55, 1.0, 0.55))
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


## Wind-up robots: once they land in the other yard they march on the tower and bonk it (ROBOT_DMG a bonk),
## until they run down (20 s), get grabbed, or get knocked flat. Short enough to duck under hut walls.
const ROBOT_WIND := 20.0


func _robot_tick(dt: float) -> void:
	for e in game.entities.values():
		if not is_instance_valid(e) or not e.has_meta("robot") or e.has_meta("live") or e.get("dead"):
			continue
		var pos: Vector3 = e.global_position
		var enemy := 0 if pos.x < 0.0 else 1   # it works for whoever's yard it isn't in...
		var owner_t: int = int(e.get_meta("robot_team", e.get_meta("ammo")))
		if enemy == owner_t or int(e.get_meta("grabbers", 0)) > 0 or hp[enemy] <= 0.0:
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
		var best := _tower_pos(enemy)
		var to := Vector3(best.x - pos.x, 0, best.z - pos.z)
		var hv := Vector3(e.linear_velocity.x, 0, e.linear_velocity.z)
		e.apply_central_force((to.normalized() * 1.3 - hv) * 8.0 * e.mass)
		e.apply_torque(up.cross(Vector3.UP) * e.mass * 4.0 - e.angular_velocity * e.mass * 0.5)
		var fwd: Vector3 = -e.global_basis.z
		fwd.y = 0.0
		if fwd.length() > 0.1:
			e.angular_velocity.y = clampf(fwd.normalized().signed_angle_to(to.normalized(), Vector3.UP) * 4.0, -4.0, 4.0)
		if to.length() < TOWER_W * 0.5 + 0.55 and _clock - float(e.get_meta("bonk_t", -10.0)) > 0.8:
			e.set_meta("bonk_t", _clock)
			game.fx("poof", pos + Vector3.UP * 0.5, 0.4)
			robot_dmg[owner_t] += ROBOT_DMG
			_damage(enemy, ROBOT_DMG, int(e.get_meta("last_toucher", 0)), true)


## Clients can't see the server's state, so the catapult pieces carry it in their net flags.
## Turntable: bit5 locked (build), bit6 reloading, bit7 gunner on, bits 8-17 allowance, bits 18-25 tower HP
## (rounded up), bit26 QUICK RELOAD, bit27 SPIKED JUNK, bit28 BRACE ready, bits 29-30 patches bought.
## Arm: bits 1-15 range in decimetres, bits 16-21 BUILD seconds left (the HUD's countdown). (Bit 0 tints
## kinematics yellow, so it stays clear.)
func _sync_flags() -> void:
	for t in 2:
		if t >= cats.size():
			return
		var c: Dictionary = cats[t]
		c.base.net_flags = ((1 if _build_t > 0.0 else 0) << 5) | ((1 if c.cd > 0.0 or c.swing > 0.0 else 0) << 6) \
			| ((1 if c.gunner != 0 else 0) << 7) | (clampi(int(money[t]), 0, 999) << 8) \
			| (clampi(ceili(hp[t]), 0, 255) << 18) | ((1 if owned[t].has("reload") else 0) << 26) \
			| ((1 if owned[t].has("spiked") else 0) << 27) | ((1 if brace_cd[t] <= 0.0 else 0) << 28) \
			| (clampi(int(owned[t].get("patch", 0)), 0, 3) << 29)
		c.arm.net_flags = (clampi(int(round(float(c.dist) * 10.0)), 0, 32767) << 1) | (clampi(ceili(_build_t), 0, 63) << 16)


# ------------------------------------------------------------------ towers

## Anything of theirs that reaches a tower at speed takes HP off it: mass x speed x DMG_K (SPIKED JUNK: x1.5).
## The speed is the faster of this tick and the last (the hit itself has already slowed it by now).
func _tower_tick() -> void:
	var mem := {}
	for t in 2:
		if hp[t] <= 0.0:
			continue
		var c := _tower_pos(t) + Vector3.UP * TOWER_H * 0.5
		var q := PhysicsShapeQueryParameters3D.new()
		var s := SphereShape3D.new()
		s.radius = 3.4
		q.shape = s
		q.transform = Transform3D(Basis(), c)
		q.collision_mask = 1
		for h in get_world_3d().direct_space_state.intersect_shape(q, 48):
			var b = h["collider"]
			if not (b is RigidBody3D) or b.freeze or b.has_meta("is_player") or b.get("dead") or not ("eid" in b):
				continue
			var v_now: Vector3 = b.linear_velocity
			var v_was: Vector3 = _vmem.get(b.eid, v_now)
			mem[b.eid] = v_now
			var l: Vector3 = b.global_position - c
			_roll_off(t, b, v_now)
			var r := _reach(b) + 0.12
			if absf(l.x) > TOWER_W * 0.5 + r or absf(l.z) > TOWER_W * 0.5 + r or l.y > TOWER_H * 0.5 + r:
				continue
			var sp := maxf(v_now.length(), v_was.length())
			if sp < MIN_HIT_V or _clock - float(b.get_meta("tower_t", -10.0)) < 0.8:
				continue
			# Only the other team's stuff counts: a shot of theirs, or something one of them threw.
			var by: int = int(b.get_meta("last_toucher", 0))
			var from_t: int = int(b.get_meta("live_team", -1)) if b.has_meta("live") else int(teams.get(by, -1))
			if from_t != 1 - t:
				continue
			b.set_meta("tower_t", _clock)
			var dmg := clampf(b.mass * sp * DMG_K, MIN_DMG, MAX_DMG)
			if Net.lab != "":
				lab_m["hits"] = lab_m.get("hits", []) + ["%s %.0fkg %.1fm/s %.1f" % [str(b.data.get("name", "")) if b.data.get("name", "") != "" else str(b.data.get("model", "junk")).get_file(), b.mass, sp, dmg * (SPIKED_MUL if owned[from_t].has("spiked") else 1.0)]]
			_damage(t, dmg, by)
	_vmem = mem


## Hut roofs are sloped: junk that comes to rest on one slides off sideways (else a pile of it is a shield).
func _roll_off(t: int, b, v: Vector3) -> void:
	if v.length() > 1.0 or b.has_meta("live") or int(b.get_meta("grabbers", 0)) > 0 or b.global_position.y < ROOF_Y + 0.1:
		return
	var l: Vector3 = b.global_position - _tower_pos(t)
	if absf(l.x) > 2.1 or absf(l.z) > 1.4:
		return
	var side := 1.0 if l.z >= 0.0 else -1.0
	b.linear_velocity = Vector3(0, 1.5, side * 3.0)
	b.last_v = b.linear_velocity


## Take HP off team t's tower (the other team's SPIKED JUNK multiplies it; robots and splashes too).
func _damage(t: int, dmg: float, by: int, quiet := false) -> void:
	if hp[t] <= 0.0 or _winner >= 0:
		return
	if owned[1 - t].has("spiked"):
		dmg *= SPIKED_MUL
	dmg = minf(dmg, hp[t])
	hp[t] -= dmg
	money[1 - t] += dmg * PAY_PER_HP
	money[t] += dmg * PITY_PER_HP
	if by != 0 and teams.get(by, -1) == 1 - t:
		damage[by] = damage.get(by, 0.0) + dmg
	game.fx("poof", _tower_pos(t) + Vector3.UP * 1.6, 0.9 if dmg > 8.0 else 0.5)
	if hp[t] <= 0.0:
		_tower_down(t, by)
	elif not quiet and dmg >= 12.0:
		game.announce("BIG HIT! %s tower -%d  (%d HP left)" % [TEAM_NAMES[t], int(round(dmg)), ceili(hp[t])])


func _tower_down(t: int, by: int) -> void:
	hp[t] = 0.0
	_winner = 1 - t
	_tower_col[t].collision_layer = 0
	var c := _tower_pos(t)
	game.fx("boom", c + Vector3.UP * 1.2, 1.6)
	game.fx("poof", c + Vector3.UP * 0.6, 2.0)
	for k in SLOTS.size():
		var s = slots[t][k]
		if s != null and is_instance_valid(s):
			var away: Vector3 = s.global_position - c
			away.y = 0.0
			_unslot(s, away.normalized() * 2.0 + Vector3.UP * 2.0)
	var who := (" Final blow: %s." % pname_of(by)) if by != 0 and teams.get(by, -1) == 1 - t else ""
	game.announce("%s's TOWER IS DOWN! %s WINS!%s" % [TEAM_NAMES[t], TEAM_NAMES[1 - t], who], true)
	if Net.lab != "":
		lab_m["fell_at"] = snappedf(_clock, 0.1)


## BRACE (the builder's ability): the plunger by your tower (a world button) puts every snapped hut piece
## back to full strength. One per team every BRACE_CD seconds.
func _brace(t: int, pid: int) -> void:
	if brace_cd[t] > 0.0:
		_say(pid, "brace.%d" % t, str(ceili(brace_cd[t])))
		return
	var n := 0
	for k in SLOTS.size():
		var s = slots[t][k]
		if s != null and is_instance_valid(s) and s.has_meta("slot"):
			if int(s.get_meta("hp", 0)) < _piece_hp(s):
				n += 1
			s.set_meta("hp", _piece_hp(s))
			game.fx("tape", s.global_position, 0.6)
	brace_cd[t] = BRACE_CD
	braces[pid] = braces.get(pid, 0) + 1
	game.fx("tape", _tower_pos(t) + Vector3.UP * 1.6, 1.4)
	_say(pid, "brace.%d" % t, "+%d" % n, true, Color(0.55, 1.0, 0.55))
	_led_tick()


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
			game.announce("SIEGE!", true)
	_input_tick(dt)
	for t in 2:
		_cat_tick(t, dt)
	_hands_tick()
	_tower_tick()
	_flight_tick()
	_robot_tick(dt)
	_money_tick(dt)
	for t in 2:
		brace_cd[t] = maxf(0.0, brace_cd[t] - dt)
	_sync_flags()
	if Engine.get_physics_frames() % 15 == 0:
		_led_tick()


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
var _ghosts: Array = []    # [team][slot] -> MeshInstance3D
var _gun_cam := false
const ARC_DOTS := 30
const BAR_W := 3.0
const BAR_H := 0.45
const BRICK := Color(0.66, 0.3, 0.26)
var _tower_vis := [null, null]
var _rubble := [null, null]
var _bar_fill := [null, null]
var _bar_label := [null, null]
var _bar_shown := [-1, -1]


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


## See-through outlines of the free hut slots round your own tower.
func _build_ghosts() -> void:
	for t in 2:
		var m := StandardMaterial3D.new()
		m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		var col: Color = TEAM_COLORS[t].lightened(0.5)
		m.albedo_color = Color(col.r, col.g, col.b, 0.3)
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
			mi.position = _slot_pos(t, k) + (Vector3.UP * 0.04 if SLOTS[k][0] == "roof" else Vector3.ZERO)
			mi.visible = false
			add_child(mi)
			row.append(mi)
		_ghosts.append(row)


## An HP bar floating over each tower (billboarded, drawn on top so roofs don't hide it) and a label.
func _build_bars() -> void:
	for t in 2:
		var top := _tower_pos(t) + Vector3.UP * 3.8
		for k in 2:
			var qm := QuadMesh.new()
			qm.size = Vector2(BAR_W + 0.14, BAR_H + 0.14) if k == 0 else Vector2(BAR_W, BAR_H)
			var m := StandardMaterial3D.new()
			m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
			m.billboard_mode = BaseMaterial3D.BILLBOARD_ENABLED
			m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
			m.no_depth_test = true
			m.render_priority = k
			m.albedo_color = Color(0.06, 0.06, 0.06, 0.85) if k == 0 else TEAM_COLORS[t].lightened(0.15)
			var mi := MeshInstance3D.new()
			mi.mesh = qm
			mi.material_override = m
			mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			mi.position = top
			add_child(mi)
			if k == 1:
				_bar_fill[t] = mi
		var l := Build.label(self, "%s TOWER" % TEAM_NAMES[t], top + Vector3.UP * 0.7, 72, TEAM_COLORS[t].lightened(0.45))
		l.no_depth_test = true
		_bar_label[t] = l


## The bar, the label and the tower itself follow the synced HP (turntable flags, bits 18-25).
func _bar_tick(t: int, fl: int) -> void:
	var v := (fl >> 18) & 255
	if v == _bar_shown[t] or _bar_fill[t] == null:
		return
	_bar_shown[t] = v
	var frac := clampf(float(v) / TOWER_HP, 0.0, 1.0)
	var qm: QuadMesh = _bar_fill[t].mesh
	qm.size = Vector2(maxf(BAR_W * frac, 0.001), BAR_H)
	qm.center_offset = Vector3(-BAR_W * (1.0 - frac) * 0.5, 0, 0.01)
	var m: StandardMaterial3D = _bar_fill[t].material_override
	m.albedo_color = TEAM_COLORS[t].lightened(0.15) if frac > 0.3 else Color(1.0, 0.85, 0.2)
	_bar_label[t].text = "%s TOWER  %d" % [TEAM_NAMES[t], v] if v > 0 else "%s TOWER DOWN" % TEAM_NAMES[t]
	_tower_vis[t].visible = v > 0
	_rubble[t].visible = v <= 0
	if v <= 0 and _tower_col[t] != null:
		_tower_col[t].collision_layer = 0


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
	var d := float((int(_cl_arm[t].net_flags) >> 1) & 32767) / 10.0 if _cl_arm[t] != null else 0.0
	return d if d > 1.0 else PIVOT_X + 12.0


func _cl_me():
	if game == null or not multiplayer.has_multiplayer_peer():
		return null
	var me = game.players_by_peer.get(Net.my_id())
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
	_ui_tick()
	var me = _cl_me()
	var gun_t := -1
	for t in 2:
		var fl := _cl_flags(t)
		var yaw := _cl_yaw(t)
		if me != null and (fl & 128) and _cl_team(me) == t and _near2(me.global_position, _seat_pos(t), 0.8):
			gun_t = t
		var show: bool = _cl_base[t] != null
		if show:
			_bar_tick(t, fl)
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
	# Everything near my tower, once per frame.
	var near: Array = []
	var standing := my_t >= 0 and _cl_base[my_t] != null and ((_cl_flags(my_t) >> 18) & 255) > 0
	if standing:
		var c := _tower_pos(my_t) + Vector3(_f(my_t) * 0.7, 0, 0)
		for e in game.entities.values():
			if is_instance_valid(e) and e is RigidBody3D and _near2(e.global_position, c, 3.2):
				near.append(e.global_position)
	for t in 2:
		for k in SLOTS.size():
			var gh: MeshInstance3D = _ghosts[t][k]
			if t != my_t or not standing:
				gh.visible = false
				continue
			var sp := _slot_pos(t, k)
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
			return "SHIELD UP"
		if _near2(pos, _rest_bucket(my_t, _cl_yaw(my_t)), 2.6):
			return "{use} load"
		if d.get("fort", false):
			if _near2(pos, _tower_pos(my_t) + Vector3(_f(my_t) * 0.7, 0, 0), SNAP_R):
				return "{use} snap on"
			return "carry to TOWER"
		if d.get("ammo", false):
			return "carry to BUCKET    {slap} throw"
		return ""
	for t in 2:
		var fl := _cl_flags(t)
		if _near2(pos, _seat_pos(t), 0.8) and (fl & 128) and t == my_t:
			if fl & 32:
				return "{aim} aim    LOCKED    {use} get off"
			return "{aim} aim    {jump} FIRE    {use} get off"
		if _near2(pos, _seat_pos(t), 1.1) and t != my_t and (fl & 128):
			return "{slap} knock gunner off"
	var mf := _cl_flags(my_t)
	if mf & 32:
		return "{grab} grab a piece"
	return ""


func is_over() -> bool:
	if Net.lab.begins_with("siege"):
		return false   # the lab reports (and quits) by itself
	return _winner >= 0 or time_left == 0.0


## The generic HUD draws the title, the clock and the two tower HP bars; the rest (money, upgrades, the phase,
## your role and the prompt pill) is our own client UI (below), fed by the synced catapult flags.
func hud() -> Dictionary:
	var bars: Array = []
	for t in 2:
		bars.append({"text": "%s TOWER  %d HP" % [TEAM_NAMES[t], ceili(hp[t])], "v": hp[t] / TOWER_HP, "c": TEAM_COLORS[t]})
	return {"title": title, "timer": time_left, "lines": [], "bars": bars}


func results_text() -> String:
	var lines: Array = ["NEIGHBOR SIEGE", ""]
	var w := _winner
	if w < 0:
		w = 0 if ceili(hp[0]) > ceili(hp[1]) else (1 if ceili(hp[1]) > ceili(hp[0]) else -1)
	if w >= 0:
		var names: Array = []
		for pid in teams:
			if teams[pid] == w and game.players_by_peer.has(pid):
				names.append(pname_of(pid))
		if hp[1 - w] <= 0.0:
			lines.append("%s WINS: the %s tower is rubble" % [TEAM_NAMES[w], TEAM_NAMES[1 - w]])
		else:
			lines.append("%s WINS on tower HP, %d to %d" % [TEAM_NAMES[w], ceili(hp[w]), ceili(hp[1 - w])])
		note_all(team_ids(w), "Won the siege")
		lines.append(", ".join(PackedStringArray(names)))
	else:
		lines.append("A DRAW. Both towers are judging you.")
	lines.append("")
	award(lines, damage, "Tower buster: %s (%d HP of damage)")
	award(lines, wrecks, "Wrecking ball: %s (%d fort pieces knocked loose)")
	award(lines, catches, "Safe hands: %s (%d catches)")
	award(lines, blocks, "Lid lord: %s (%d blocks)")
	award(lines, shots, "Artillery officer: %s (%d shots fired)")
	award(lines, snaps, "Architect: %s (%d fort pieces snapped on)")
	award(lines, spenders, "Big spender: %s ($%d of allowance)")
	award(lines, braces, "Foreman: %s (%d BRACEs)")
	award(lines, sent_home, "Border jumper: %s (sent home %d times)", "shame")
	return "\n".join(PackedStringArray(lines))


# ------------------------------------------------------------------ headless lab
## --lab=siege       a new player: walks to the GUNNER post, clicks MAN IT, slides the ring onto their TOWER with the
##                   stick and fires a cinder block (time_to_fire ~1.5 s, tower_dmg ~9)
## --lab=siege_solo  same with a tire (lighter: less damage)
## --lab=siege_aim   same at the far back corner of their yard (land_err: the arc is honest out there too)
## --lab=siege_ride  host sits in the bucket, a teammate gunner fires at the tower: the host stays put
##                   (no AIR MAIL: rider_flew false, tower untouched)
## --lab=siege_home  RED host dropped in the BLUE yard sprinting at the tower, flung at the fence from their own
##                   yard, and dropped mid-air over the BLUE yard: back home each time (back_s < 0.5), tower untouched
## --lab=siege_load  host grabs a watermelon by the bucket and presses Use: it loads; then it's fired
## --lab=siege_fort  host (BLUE) snaps 3 pieces onto its tower's hut with Use and drops a 4th by it;
##                   RED fires blocks at the tower: the hut soaks the first hits (dmg list starts with zeros)
## --lab=siege_hut   a full 8-piece hut soaks recliner shots: far less damage than the same shots on a bare tower
## --lab=siege_toilet host buys THE TOILET at the SHOP counter (its button, server path); a full hut round their
##                   tower gets flattened, +splash
## --lab=siege_robot a red wind-up robot dropped in the blue yard marches on the tower and bonks it
## --lab=siege_tower damage table: each ammo kind thrown at the tower at 14 m/s; the synced HP matches; then the
##                   last HP goes and the tower falls (winner RED, collider off)
## --lab=siege_upgrade RED buys QUICK RELOAD, SPIKED JUNK and a BRICK PATCH at the UPGRADES counter, then BRACEs its
##                   hut with the plunger (all world-button presses through the server path)
## --lab=siege_buttons every Siege world button: picked from an orbit-camera pose, team / money / owned / taken /
##                   cooldown refusals (nothing changes), the buys that pass, MAN IT from 2.5 m pulls you onto the
##                   post and pressing it again lets you off, BRACE locked in the build, and a click on the SHOP
##                   button never grabs the fort piece lying in front of it
## --lab=siege_buttons_view  screenshot setup (never reports): the host at the RED SHOP counter
## --lab=siege_1v1 / siege_3v3  scripted teams build, fire, rebuild, shop and upgrade until a tower falls or
##                   the bell (240 s)
## --lab=siege_view / siege_gunview  screenshot setups (never report); gunview puts the host on the GUNNER post

var _lab_proj = null
var _lab_fired := -1.0
var _lab_dummy = null
var _lab_phase := 0
var _lab_go := 0.0
var _lab_bots: Array = []
var _lab_piece = null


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
		"siege_bots":
			_lab_bots_match(me)
		"siege_view", "siege_gunview":
			_lab_view()
		"siege_buttons":
			_lab_buttons(me)
		"siege_buttons_view":
			_lab_buttons_view(me)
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
		"siege_tower":
			_lab_tower()
		"siege_upgrade":
			_lab_upgrade(me)
		"siege_catch":
			_lab_catch()
		"siege_settings":
			pass   # (scripts/mode_settings_lab.gd)
		_:
			_lab_shot(me)


## --lab=siege_catch (review 3.7): a RED player grabs a snapped piece of their hut (it comes off in their
## hands: grab_frozen), then catching: facing the shot within 1.2 m catches it, facing away doesn't, and a
## watermelon caught bursts in your hands.
var _lc := {}


func _lab_catch() -> void:
	if _lc.is_empty():
		_snap(_piece(0, "box", _tower_pos(0) + Vector3(-3.0, 0.6, 2.0)), 0, 0)   # the front roof (out of reach)
		var piece = _piece(0, "box", _tower_pos(0) + Vector3(-3.0, 0.6, 0.0))
		_snap(piece, 0, 0)   # the front wall
		var pp: Vector3 = piece.global_position
		var tp := _tower_pos(0)
		var stand := Vector3(tp.x + _f(0) * 1.9, 1.0, tp.z)   # in front of the hut (slot 0 is its front roof)
		_lc = {"piece": piece, "ripper": game.spawn("player", stand, {"peer": 960, "name": "Ripper", "color": Color.GRAY, "team": 0, "hat": TEAM_COLORS[0]}),
			"catcher": game.spawn("player", Vector3(-6.0, 1.0, 4.0), {"peer": 961, "name": "Catcher", "color": Color.GRAY, "team": 0, "hat": TEAM_COLORS[0]}),
			"t0": _clock}
		teams[960] = 0
		teams[961] = 0
		lab_m["snapped"] = piece.has_meta("slot")
		return
	var e: float = _clock - float(_lc.t0)
	var piece = _lc.piece
	var rp = _lc.ripper
	var cp = _lc.catcher
	var to: Vector3 = (piece.global_position - rp.global_position) if is_instance_valid(piece) else Vector3.RIGHT
	game.inputs[960] = {"m": Vector2.ZERO, "a": to.normalized(), "b": 2 if e > 0.3 and e < 1.4 else 0}
	var face := Vector3(1, 0, 0)
	var away: bool = e > 1.75 and e < 2.1
	game.inputs[961] = {"m": Vector2.ZERO, "a": -face if away else face, "b": 2 if e > 1.45 else 0}
	if e > 1.2 and not _lc.has("rip"):
		_lc["rip"] = true
		lab_m["rip_unslotted"] = is_instance_valid(piece) and not piece.has_meta("slot")
		lab_m["rip_held"] = rp.grab_target == piece
		lab_m["rip_dist"] = rp.global_position.distance_to(piece.global_position) if is_instance_valid(piece) else -1.0
	for k in [[1.6, "caught_facing", "block"], [2.0, "caught_away", "block"], [2.4, "melon_burst", "melon"]]:
		if e > float(k[0]) and not _lc.has(k[1]):
			_lc[k[1]] = true
			if cp.grab_target != null:
				cp._release()
			var b = game.spawn("prop", cp.global_position + face * 0.8 + Vector3.UP * 0.3, {"size": Vector3(0.45, 0.3, 0.3), "mass": 6.0, "name": "", "fragility": 0.0})
			if k[2] == "melon":
				b.set_meta("boom", "melon")
			b.linear_velocity = -face * 10.0
			var got: bool = _defend(b, 1)
			lab_m[k[1]] = got and (k[2] != "melon" or not is_instance_valid(b) or b.dead)
			if k[2] == "melon":
				lab_m["catcher_knocked"] = cp.knocked > 0.0
	if e > 2.6:
		lab_m["ok"] = bool(lab_m["snapped"]) and bool(lab_m["rip_unslotted"]) and bool(lab_m["rip_held"]) and bool(lab_m["caught_facing"]) \
			and not bool(lab_m["caught_away"]) and bool(lab_m["melon_burst"]) and bool(lab_m["catcher_knocked"])
		lab_report()


## A spot just in front of team t's tower, where the ring goes to hit it.
func _lab_tower_tgt(t: int) -> Vector3:
	return _tower_pos(t)


## Track a launched thing against its predicted landing and the tower it was aimed at.
func _lab_track(t: int) -> void:
	if _lab_fired < 0.0 and cats[t].swing > 0.0:
		_lab_fired = _clock
		lab_m["_pred"] = _shot(t, _yaw(t), cats[t].dist)[2]
	if _lab_fired > 0.0 and is_instance_valid(_lab_proj):
		var pos: Vector3 = _lab_proj.global_position
		lab_m["max_y"] = maxf(lab_m.get("max_y", 0.0), snappedf(pos.y, 0.01))
		var tc := _tower_pos(1 - t) + Vector3.UP * TOWER_H * 0.5
		lab_m["tower_miss"] = minf(lab_m.get("tower_miss", 99.0), snappedf(pos.distance_to(tc), 0.01))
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
		lab_m["tower_dmg"] = snappedf(TOWER_HP - hp[1 - t], 0.1)
		lab_report()
		return true
	return false


## A new player, start to finish through real inputs: walk to the post, Use, steer the ring, Jump.
func _lab_gunner(dt: float, me) -> void:
	var goal := _lab_tower_tgt(1)
	if Net.lab == "siege_aim":
		goal = _yard(1, Vector2(AIM_FAR, -AIM_SIDE))
	if _lab_phase == 0:
		_build_t = 0.0
		teams[1] = 0
		me.team = 0
		respawn(me, spawn_point(1, 0))
		# One known piece of junk in the bucket, so the result doesn't hang on what the pile happened to drop.
		for e in _bucket(0, _yaw(0)):
			reset_prop(e, _yard(0, Vector2(12.0, 0.0), 0.5))
		_ammo(0, "tire" if Net.lab == "siege_solo" else "block", false, _rest_bucket(0, _yaw(0)) + Vector3(0, 0.4, 0))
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
		2:   # take it: MAN IT, through the server path (what the client's click sends)
			buttons.aim_at(1, _bkey("gun.0"))
			lab_m["man_it"] = buttons.press(1, "m", "gun.0")
			buttons.aim_at(1, "")
			_lab_phase = 3
		3:   # steer the ring onto the target
			if cats[0].gunner != 1:
				lab_m["error"] = "didn't get the post"
				lab_report()
				return
			lab_m["took_post"] = true
			var err := Vector2(goal.x - cats[0].tgt.x, goal.z - cats[0].tgt.z)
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
				lab_m["ammo"] = str(_lab_proj.data.get("model", "block")).get_file()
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
		c.tgt = _clamp_tgt(0, _lab_tower_tgt(1))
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
				respawn(me, buttons.spot_for(_bkey("shop.0.3")))
				_lab_full_hut(1)
				lab_m["hut_pieces"] = SLOTS.size() - _free_slot_count(1)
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
		# Hand over the melon, then Use by the bucket.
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
		lab_m["buy"] = buttons.press(1, "m", "shop.0.3")   # THE TOILET's BUY button (server path)
		_lab_phase = 1
		return
	if Net.lab == "siege_toilet" and _lab_phase == 1:
		lab_m["money_left"] = int(money[0])   # 120 - 30 - 35 - 15 = 40: the second QUICK RELOAD was refused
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
		lab_m["hut_left"] = SLOTS.size() - _free_slot_count(1)
	if Net.lab == "siege_ride" and _lab_fired > 0.0:
		lab_m["rider_flew"] = lab_m.get("rider_flew", false) or me.global_position.x > 0.0 or me.global_position.y > 3.0
		lab_m["rider_home"] = me.global_position.x < 0.0
		if _clock - _lab_fired > 3.0:
			lab_m["tower_dmg"] = snappedf(TOWER_HP - hp[1], 0.1)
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


func _free_slot_count(t: int) -> int:
	var n := 0
	for k in SLOTS.size():
		var s = slots[t][k]
		if s == null or not is_instance_valid(s) or not s.has_meta("slot"):
			n += 1
	return n


func _lab_full_hut(t: int) -> void:
	for kind in ["door", "box", "mattress", "door", "box", "box", "box", "plank"]:
		_snap(_piece(t, kind, _tower_pos(t) + Vector3(0, 5, 5)), t)


## A RED gunner (peer 900) on the post, aimed at BLUE's tower, no auto-reload.
func _lab_red_gunner() -> void:
	var c: Dictionary = cats[0]
	_build_t = 0.0
	teams[900] = 0
	_lab_dummy = game.spawn("player", _seat_pos(0) + Vector3(0, 0.9, 0), {"peer": 900, "name": "Gunner", "color": Color.GRAY, "team": 0, "hat": TEAM_COLORS[0]})
	c.gunner = 900
	c.tgt = _clamp_tgt(0, _lab_tower_tgt(1))
	_aim_at_tgt(0)
	c.load_t = 99.0
	for e in _bucket(0, _yaw(0)):
		reset_prop(e, _yard(0, Vector2(12.0, 0.0), 0.5))


## RED fires `kind` at BLUE's tower whenever it's ready, n times; lab_m["dmg"] gets the damage each shot did.
func _lab_volley(kind: String, n: int) -> bool:
	var c: Dictionary = cats[0]
	game.inputs[900] = {"m": Vector2.ZERO, "b": 0}
	if not _aim_settled(0):
		return false
	var shots_n: int = lab_m.get("shots", 0)
	if c.cd <= 0.0 and c.swing <= 0.0 and hp[1] > 0.0 and shots_n < n:
		if _bucket(0, _yaw(0)).is_empty():
			_ammo(0, kind, false, _rest_bucket(0, _yaw(0)) + Vector3(0, 0.6, 0))
			return false
		if lab_m.has("_hp_before"):
			lab_m["dmg"] = lab_m.get("dmg", []) + [snappedf(float(lab_m["_hp_before"]) - hp[1], 0.1)]
		lab_m["_hp_before"] = hp[1]
		game.inputs[900] = {"m": Vector2.ZERO, "b": 1}
		lab_m["shots"] = shots_n + 1
		lab_m["_shot_t"] = _clock
		return false
	var done: bool = (shots_n >= n or hp[1] <= 0.0) and _clock - float(lab_m.get("_shot_t", 0.0)) > 4.5
	if done and lab_m.has("_hp_before"):
		lab_m["dmg"] = lab_m.get("dmg", []) + [snappedf(float(lab_m["_hp_before"]) - hp[1], 0.1)]
		lab_m.erase("_hp_before")
	return done


## BLUE builds round its tower by hand (Use, and a drop), then RED shells it with cinder blocks.
func _lab_fort(me) -> void:
	var home := _tower_pos(1)
	if _lab_dummy == null:
		teams[1] = 1
		me.team = 1
		_lab_red_gunner()
		respawn(me, home + Vector3(-1.0, 0.3, 2.6))
		me.facing = Vector3(0, 0, 1)   # beside the hut, toward the middle of the yard
		_lab_phase = 0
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
		elif n < 3:
			b = 8
		else:
			me._release()
			reset_prop(_lab_piece, home + Vector3(-1.0, 0.2, 1.7))   # carried up to the tower and just dropped
		_lab_phase += 1
		game.inputs[1] = {"m": Vector2.ZERO, "b": b}
		return
	if _lab_phase == 8:
		respawn(me, spawn_point(1, 0))
		_lab_phase = 9
		return
	if _lab_phase == 9:
		lab_m["hut_pieces"] = SLOTS.size() - _free_slot_count(1)
		lab_m["dropped_snapped"] = is_instance_valid(_lab_piece) and _lab_piece.has_meta("slot")
		_lab_phase = 10
	game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
	if _lab_volley("block", 6) or _clock > 60.0:
		lab_m["hut_left"] = SLOTS.size() - _free_slot_count(1)
		lab_m["wrecks"] = wrecks.get(900, 0)
		lab_m["hp"] = snappedf(hp[1], 0.1)
		lab_report()


## A full 8-piece hut round BLUE's tower, then 8 recliners (30 kg); siege_hut reports the damage per shot.
func _lab_hut() -> void:
	if _lab_phase == 0:
		_lab_red_gunner()
		_lab_full_hut(1)
		lab_m["hut_pieces"] = SLOTS.size() - _free_slot_count(1)
		_lab_phase = 1
		return
	if _lab_volley("recliner", 8) or _clock > 70.0:
		lab_m["hut_left"] = SLOTS.size() - _free_slot_count(1)
		lab_m["hp"] = snappedf(hp[1], 0.1)
		lab_report()


## Three ways into the BLUE yard for a RED player; each one must end with them back home, tower untouched.
func _lab_home(me) -> void:
	if _lab_phase == 0:
		_build_t = 0.0
		teams[1] = 0
		me.team = 0
		respawn(me, spawn_point(1, 0))
		lab_m["back_s"] = []
		_lab_phase = 1
		_lab_go = _clock + 0.5
		return
	lab_m["max_x"] = maxf(float(lab_m.get("max_x", -99.0)), snappedf(me.global_position.x, 0.01))
	if lab_m.has("_placed") and me.global_position.x < 0.0:
		lab_m["back_s"].append(snappedf(_clock - float(lab_m["_placed"]), 0.01))
		lab_m.erase("_placed")
	if _clock < _lab_go:
		return
	var tw := _tower_pos(1) + Vector3.UP * 1.0
	match _lab_phase:
		1:   # standing in their yard, sprinting at the tower
			respawn(me, tw + Vector3(-1.8, 0.2, 0))
			me.linear_velocity = Vector3(7.0, 0, 0)
			lab_m["_placed"] = _clock
		2:   # flung hard at the fence from our own yard
			respawn(me, Vector3(-2.5, 1.5, tw.z))
			me.linear_velocity = Vector3(10.0, 9.0, 0)
		3:   # already over it, mid-air, on a line onto the tower
			respawn(me, Vector3(2.0, 5.0, tw.z))
			me.linear_velocity = _vel_to(me.global_position, tw) * 0.9
			lab_m["_placed"] = _clock
		4:
			lab_m["sent_home"] = sent_home.get(1, 0)
			lab_m["tower_hp"] = hp[1]
			lab_report()
			return
	_lab_phase += 1
	_lab_go = _clock + 2.0


func _lab_robot() -> void:
	if _lab_proj == null:
		_build_t = 0.0
		var g := _tower_pos(1)
		_lab_proj = _ammo(0, "robot", false, Vector3(g.x - 4.0, 0.5, g.z - 3.0))
		lab_m["start_dist"] = Vector2(4, 3).length()
	else:
		if robot_dmg[0] > 0.0 and not lab_m.has("first_bonk"):
			lab_m["first_bonk"] = snappedf(_clock, 0.01)
		if _clock > ROBOT_WIND + 2.0:
			lab_m["robot_dmg"] = robot_dmg[0]
			lab_m["tower_hp"] = snappedf(hp[1], 0.1)
			lab_report()


## The damage table: each kind thrown (by a RED player) straight at BLUE's bare tower at 14 m/s.
const LAB_KINDS := ["flamingo", "melon", "tire", "bowling", "block", "recliner", "toilet"]


func _lab_tower() -> void:
	if _lab_phase == 0:
		_build_t = 0.0
		teams[900] = 0
		_lab_dummy = game.spawn("player", spawn_point(900, 1), {"peer": 900, "name": "Thrower", "color": Color.GRAY, "team": 0, "hat": TEAM_COLORS[0]})
		lab_m["dmg"] = {}
		_lab_phase = 1
		_lab_go = _clock + 0.5
		return
	if _clock < _lab_go:
		return
	var tc := _tower_pos(1) + Vector3.UP * 1.1
	var i := _lab_phase - 1
	if i > 0 and i <= LAB_KINDS.size():
		lab_m["dmg"][LAB_KINDS[i - 1]] = snappedf(float(lab_m["_hp_before"]) - hp[1], 0.1)
	if i < LAB_KINDS.size():
		hp[1] = TOWER_HP
		lab_m["_hp_before"] = hp[1]
		var from := tc + Vector3(-_f(1) * 3.0, 0.3, 0)
		var e := _ammo(0, LAB_KINDS[i], false, from)
		e.set_meta("last_toucher", 900)
		e.set_meta("was_held", true)   # so specials go off as if thrown
		e.linear_velocity = (tc - from).normalized() * 14.0
		e.last_v = e.linear_velocity
		_lab_phase += 1
		_lab_go = _clock + 1.5
		return
	match _lab_phase:
		8:   # what the clients read
			_sync_flags()
			lab_m["synced_hp"] = (int(cats[1].base.net_flags) >> 18) & 255
			lab_m["hp"] = ceili(hp[1])
			hp[1] = 5.0
			var from := tc + Vector3(-_f(1) * 3.0, 0.3, 0)
			var e := _ammo(0, "block", false, from)
			e.set_meta("last_toucher", 900)
			e.linear_velocity = (tc - from).normalized() * 14.0
			_lab_phase = 9
			_lab_go = _clock + 1.5
		9:
			lab_m["winner"] = TEAM_NAMES[_winner] if _winner >= 0 else "-"
			lab_m["collider_off"] = _tower_col[1].collision_layer == 0
			lab_m["final_blow"] = damage.has(900)
			lab_report()


## RED shops at its UPGRADE pads through real Use presses, then braces its own hut.
func _lab_upgrade(me) -> void:
	if _lab_phase == 0:
		_build_t = 0.0
		teams[1] = 0
		me.team = 0
		money[0] = 120.0
		hp[0] = 60.0
		_snap(_piece(0, "door", _tower_pos(0) + Vector3(0, 5, 5)), 0)
		_snap(_piece(0, "box", _tower_pos(0) + Vector3(0, 5, 6)), 0)
		for k in 2:
			slots[0][k].set_meta("hp", 1)
		_lab_phase = 1
		return
	var stops := ["upg.0.1", "upg.0.2", "upg.0.0", "upg.0.1", "brace.0", "brace.0"]
	var step := (_lab_phase - 1) / 2
	if step >= stops.size():
		lab_m["owned"] = owned[0]
		lab_m["reload_cd"] = QUICK_RELOAD if owned[0].has("reload") else RELOAD
		lab_m["hp"] = snappedf(hp[0], 0.1)
		lab_m["money_left"] = int(money[0])   # 120 - 30 - 35 - 15 = 40: the second QUICK RELOAD was refused
		lab_m["hut_hp"] = [int(slots[0][0].get_meta("hp", 0)), int(slots[0][1].get_meta("hp", 0))]
		lab_m["brace_cd"] = snappedf(brace_cd[0], 0.1)
		lab_m["braces"] = braces.get(1, 0)
		# SPIKED JUNK: the same cinder block on BLUE's tower now does x1.5.
		lab_m["spiked_mul"] = SPIKED_MUL if owned[0].has("spiked") else 1.0
		lab_m["ok"] = lab_m.presses == ["", "", "", "", "", "disabled"] and owned[0].has("reload") and owned[0].has("spiked") \
			and int(owned[0].get("patch", 0)) == 1 and int(money[0]) == 40 and int(braces.get(1, 0)) == 1
		lab_report()
		return
	game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
	if _lab_phase % 2 == 1:
		respawn(me, buttons.spot_for(_bkey(stops[step])))
	else:
		buttons.aim_at(1, _bkey(stops[step]))
		lab_m["presses"] = lab_m.get("presses", []) + [buttons.press(1, "m", stops[step])]
		buttons.aim_at(1, "")
	_lab_phase += 1


## Lab bots: step up to a world button and press it through the server path (reach, sight, team all checked).
func _lab_press(p, bid: String) -> String:
	respawn(p, buttons.spot_for(_bkey(bid)))
	return buttons.press(p.peer_id, "m", bid)


## --lab=siege_buttons (see the list above).
var _lb := {}


func _lab_buttons(me) -> void:
	var B = buttons
	var t := _clock
	if _lab_phase == 0:
		teams[1] = 0
		me.team = 0
		teams[900] = 0
		teams[901] = 1
		_lab_bots = [game.spawn("player", spawn_point(900, 1), {"peer": 900, "name": "Mate", "color": Color.GRAY, "team": 0, "hat": TEAM_COLORS[0]}),
			game.spawn("player", spawn_point(901, 0), {"peer": 901, "name": "Foe", "color": Color.GRAY, "team": 1, "hat": TEAM_COLORS[1]})]
		_lab_phase = 1
		_lab_go = t
		return
	var dt := t - _lab_go
	game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
	match _lab_phase:
		1:   # in the build: pick from the orbit camera, refusals, a buy
			var key := _bkey("shop.0.0")
			respawn(me, B.spot_for(key))
			var space := get_world_3d().direct_space_state
			var body: Vector3 = B.spot_for(key)
			var cam := body + Vector3(0.8, 2.7, 6.0)
			_lb["pick_shop"] = str(WorldButtons.pick(space, cam, B.pos_of(key) - cam, body, [me.get_rid()]).get("key", "")) == key
			var gk := _bkey("gun.0")
			var gb: Vector3 = _seat_pos(0) + Vector3(0, 0.95, 0.9)
			var gcam := gb + Vector3(0.0, 2.8, 6.5)
			_lb["pick_gun"] = str(WorldButtons.pick(space, gcam, B.pos_of(gk) - gcam, gb, [me.get_rid()]).get("key", "")) == gk
			var bk := _bkey("brace.0")
			var bb: Vector3 = B.spot_for(bk)
			var bcam: Vector3 = bb + Vector3(_f(0) * 6.0, 2.8, 1.0)
			_lb["pick_brace"] = str(WorldButtons.pick(space, bcam, B.pos_of(bk) - bcam, bb, [me.get_rid()]).get("key", "")) == bk
			var uk := _bkey("upg.0.1")
			var ub: Vector3 = B.spot_for(uk)
			var ucam: Vector3 = ub + Vector3(0.5, 2.7, -6.0)
			_lb["pick_upg"] = str(WorldButtons.pick(space, ucam, B.pos_of(uk) - ucam, ub, [me.get_rid()]).get("key", "")) == uk
			money[0] = 5.0
			var ammo0 := _count(0, "ammo")
			_lb["broke"] = B.press(1, "m", "shop.0.0")
			_lb["broke_money"] = money[0]
			_lb["broke_ammo"] = _count(0, "ammo") - ammo0
			respawn(_lab_bots[1], B.spot_for(key))
			_lb["foe"] = B.press(901, "m", "shop.0.0")
			respawn(_lab_bots[1], spawn_point(901, 0))
			money[0] = 100.0
			_lb["buy"] = B.press(1, "m", "shop.0.0")
			_lb["buy_money"] = int(money[0])
			_lb["brace_build"] = _lab_press(me, "brace.0")
			_lab_phase = 2
			_lab_go = t
		2:   # upgrades: QUICK RELOAD, then again (OWNED: nothing changes)
			if dt < 0.1:
				return
			_lb["reload"] = _lab_press(me, "upg.0.1")
			var m0: float = money[0]
			_lb["reload_again"] = B.press(1, "m", "upg.0.1")
			_lb["reload_again_free"] = money[0] == m0
			# MAN IT from 2.5 m: pulled onto the post
			respawn(me, _seat_pos(0) + Vector3(0, 0.95, 2.4))
			_lab_phase = 3
			_lab_go = t
		3:
			if dt < 0.1:
				return
			_lb["man_dist"] = snappedf(me.global_position.distance_to(B.pos_of(_bkey("gun.0"))), 0.01)
			_lb["man_it"] = B.press(1, "m", "gun.0")
			_lb["gunner"] = cats[0].gunner
			respawn(_lab_bots[0], _seat_pos(0) + Vector3(0.9, 0.95, 1.2))
			_lab_phase = 4
			_lab_go = t
		4:
			if dt < 1.5:
				return
			_lb["pulled"] = snappedf(Vector2(me.global_position.x - _seat_pos(0).x, me.global_position.z - _seat_pos(0).z).length(), 0.01)
			_lb["still_gunner"] = cats[0].gunner == 1
			_lb["mate_taken"] = B.press(900, "m", "gun.0")
			_lb["off"] = B.press(1, "m", "gun.0")
			_lb["gunner_after_off"] = cats[0].gunner
			# the build ends: BRACE works once, then it's on its cooldown
			_build_t = 0.0
			_lab_phase = 5
			_lab_go = t
		5:
			if dt < 0.1:
				return
			_lb["brace"] = _lab_press(me, "brace.0")
			_lb["brace_cd"] = snappedf(brace_cd[0], 0.1)
			_lb["brace_again"] = B.press(1, "m", "brace.0")
			# the mask: a fort piece lying right in front of the SHOP counter
			var key := _bkey("shop.0.1")
			respawn(me, B.spot_for(key, 1.2))
			_lab_piece = _piece(0, "box", B.spot_for(key, 0.55) + Vector3(0, -0.45, 0))
			_lab_phase = 6
			_lab_go = t
		6:
			B.aim_at(1, _bkey("shop.0.1"))
			game.inputs[1] = {"m": Vector2.ZERO, "b": 2}
			B.filter(game.inputs)   # (what game.gd does before the mode reads the input)
			if dt > 0.5:
				_lb["grabbed_on_button"] = me.grab_target != null
				_lb["cand_hidden"] = (me.net_flags >> 8) == 0
				B.aim_at(1, "")
				_lab_phase = 7
				_lab_go = t
		7:
			game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
			if dt > 0.2:
				_lab_phase = 8
				_lab_go = t
		8:
			game.inputs[1] = {"m": Vector2.ZERO, "b": 2}   # control: no button aimed at
			if dt > 0.5:
				_lb["control_grabbed"] = me.grab_target != null
				_lb["stats"] = B.stats
				lab_m["b"] = _lb
				lab_m["ok"] = _lb.pick_shop and _lb.pick_gun and _lb.pick_brace and _lb.pick_upg \
					and _lb.broke == "" and _lb.broke_money == 5.0 and _lb.broke_ammo == 0 and _lb.foe == "team" \
					and _lb.buy == "" and _lb.buy_money == 90 and _lb.brace_build == "disabled" \
					and _lb.reload == "" and _lb.reload_again == "" and _lb.reload_again_free \
					and _lb.man_it == "" and _lb.gunner == 1 and float(_lb.man_dist) > 1.8 and float(_lb.pulled) < 0.8 and _lb.still_gunner \
					and _lb.mate_taken == "disabled" and _lb.off == "" and _lb.gunner_after_off == 0 \
					and _lb.brace == "" and float(_lb.brace_cd) > 39.0 and _lb.brace_again == "disabled" \
					and not _lb.grabbed_on_button and _lb.control_grabbed
				lab_report()


## Screenshot setup (never reports): RED at its SHOP counter with $22 (two things affordable), mid-siege.
func _lab_buttons_view(me) -> void:
	if lab_m.has("_v"):
		return
	lab_m["_v"] = true
	_build_t = 0.0
	money = [22.0, 30.0]
	owned[0]["reload"] = true
	teams[1] = 0
	me.team = 0
	var bid := "shop.0.1"   # --wb-at=<button id> stands somewhere else (upg.0.1, gun.0, brace.0)
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--wb-at="):
			bid = a.substr(8)
	respawn(me, buttons.spot_for(_bkey(bid), 1.1))
	if bid.begins_with("brace"):
		brace_cd[0] = 23.0


## Screenshot setup (never reports): siege phase, half-built huts, both catapults aimed, a dented tower.
func _lab_view() -> void:
	if lab_m.has("_v"):
		return
	lab_m["_v"] = true
	_build_t = 0.0
	money = [42.0, 17.0]
	hp = [78.0, 46.0]
	cats[0].tgt = _clamp_tgt(0, _lab_tower_tgt(1))
	cats[1].tgt = _clamp_tgt(1, _lab_tower_tgt(0))
	_aim_at_tgt(0)
	_aim_at_tgt(1)
	for kind in ["door", "box", "mattress", "box", "box"]:
		_snap(_piece(0, kind, _tower_pos(0) + Vector3(0, 3, 5)), 0)
	for kind in ["door", "box"]:
		_snap(_piece(1, kind, _tower_pos(1) + Vector3(0, 3, 5)), 1)
	var me = game.players_by_peer.get(1)
	if me != null and Net.lab == "siege_gunview":
		teams[1] = 0
		me.team = 0
		respawn(me, _seat_pos(0) + Vector3(0, 0.9, 0))
		cats[0].gunner = 1


## Scripted teams: build for 20 s (snapping kit pieces), then each team's gunner fires at their tower
## whenever it's loaded, with a little aim wobble; the rest rebuild a loose piece every few seconds, and the
## team buys shots and upgrades when it can afford them.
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
	if _winner >= 0 or _clock > ROUND_TIME:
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
			if _free_slot_count(t) > 0:
				for e in game.entities.values():
					if is_instance_valid(e) and e.has_meta("fort") and int(e.get_meta("fort")) == t and not e.has_meta("shield") \
							and not e.has_meta("slot") and not e.freeze and absf(e.global_position.x) < 21.0:
						if _snap(e, t, crew[0].peer_id):
							lab_m["built"][t] += 1
						break
			elif _build_t <= 0.0 and brace_cd[t] <= 0.0 and crew.size() > 1:
				_lab_press(crew[1], "brace.%d" % t)
		if _build_t > 0.0:
			continue
		var c: Dictionary = cats[t]
		var gunner = crew[0]
		if c.gunner != gunner.peer_id:
			respawn(gunner, _seat_pos(t) + Vector3(0, 0.9, 0))
			buttons.press(gunner.peer_id, "m", "gun.%d" % t)   # MAN IT (server path)
		# Upgrades first (reload, then spiked, a patch when hurt), then shots: now and then, with $5 spare.
		if randf() < 0.02:
			var want := -1
			if not owned[t].has("reload"):
				want = 1
			elif not owned[t].has("spiked"):
				want = 2
			elif hp[t] < TOWER_HP - PATCH_HP and int(owned[t].get("patch", 0)) < PATCH_MAX:
				want = 0
			var shopper = crew[1] if crew.size() > 1 else gunner   # (walks over, presses the button, walks back)
			if want >= 0:   # saving up for it
				var spent: float = money[t]
				if money[t] >= _upg_cost(t, want) + 5 and _lab_press(shopper, "upg.%d.%d" % [t, want]) == "" and money[t] < spent:
					lab_m["items"] = lab_m.get("items", []) + ["%s:%s@%d" % [TEAM_NAMES[t][0], UPGRADES[want]["id"], int(_clock)]]
			else:
				for i in range(SHOP.size() - 1, -1, -1):
					if money[t] >= SHOP[i]["cost"] + 5:
						var spent: float = money[t]
						if _lab_press(shopper, "shop.%d.%d" % [t, i]) == "" and money[t] < spent:
							lab_m["bought"][t] += 1
							lab_m["items"] = lab_m.get("items", []) + ["%s:%s" % [TEAM_NAMES[t][0], SHOP[i]["id"]]]
						break
		if c.cd <= 0.0 and c.swing <= 0.0 and not _bucket(t, _yaw(t)).is_empty():
			if not c.has("_bot_aimed"):
				var g := _tower_pos(1 - t)
				c.tgt = _clamp_tgt(t, g + Vector3(randf_range(-0.9, 0.9), 0, randf_range(-0.9, 0.9)))
				_aim_at_tgt(t)
				c["_bot_aimed"] = true
			elif _aim_settled(t):
				game.inputs[gunner.peer_id] = {"m": Vector2.ZERO, "b": 1}
				c.erase("_bot_aimed")


## --lab=siege_bots: 3v3, every player (the host too) is a bot (bot_input, docs/designs/bots.md): both teams
## build their hut by hand in BUILD, both gunners hit the other tower, somebody shops.
func _lab_bots_match(me) -> void:
	if _lab_bots.is_empty():
		teams[1] = 0
		me.team = 0
		_lab_bots.append(me)
		for i in 5:
			var pid := 900 + i
			var t := 1 if i < 3 else 0
			teams[pid] = t
			_lab_bots.append(game.spawn("player", spawn_point(pid, i), {"peer": pid, "name": "Bot%d" % i, "color": Color.GRAY, "team": t, "hat": TEAM_COLORS[t]}))
		return
	for p in _lab_bots:
		if is_instance_valid(p):
			game.inputs[p.peer_id] = bot_input(p.peer_id, _clock)
	if _build_t > 0.0:
		lab_m["built_in_build"] = [SLOTS.size() - _free_slot_count(0), SLOTS.size() - _free_slot_count(1)]
	if _winner >= 0 or _clock > BUILD_TIME + ROUND_TIME:
		var spent := 0
		for k in spenders:
			spent += int(spenders[k])
		lab_m["spent"] = spent
		lab_m["upgrades"] = [owned[0].keys(), owned[1].keys()]
		lab_m["catches"] = catches.values().reduce(func(a, c): return a + c, 0)
		lab_m["dmg"] = [snappedf(TOWER_HP - hp[0], 0.1), snappedf(TOWER_HP - hp[1], 0.1)]
		var b: Array = lab_m.get("built_in_build", [0, 0])
		lab_m["ok"] = int(b[0]) >= 3 and int(b[1]) >= 3 and float(lab_m.dmg[0]) > 5.0 and float(lab_m.dmg[1]) > 5.0 \
				and (not owned[0].is_empty() or not owned[1].is_empty())
		_lab_end()


func _lab_end() -> void:
	lab_m["hp"] = [snappedf(hp[0], 0.1), snappedf(hp[1], 0.1)]
	lab_m["winner"] = TEAM_NAMES[_winner] if _winner >= 0 else ("bell: " + (TEAM_NAMES[0] if hp[0] > hp[1] else (TEAM_NAMES[1] if hp[1] > hp[0] else "draw")))
	lab_m["t"] = snappedf(_clock, 0.1)
	lab_m["money"] = [int(money[0]), int(money[1])]
	lab_m["shots"] = shots.values().reduce(func(a, b): return a + b, 0)
	lab_m["wrecks"] = wrecks.values().reduce(func(a, b): return a + b, 0)
	lab_m["ammo"] = [_count(0, "ammo"), _count(1, "ammo")]
	lab_m.erase("hits")
	lab_report()


# ------------------------------------------------------------------ on-screen UI (clients)
# Like Team LTW: Control nodes built in code on clients only. Top: the generic HUD draws the title, the clock
# and the two tower HP bars in team colours; under each bar its allowance and upgrades, under the clock the
# phase (BUILD countdown / SIEGE). Bottom: the prompt pill, led by a chip with your team and role. Everything
# reads the synced catapult flags (_cl_flags / the arm's build seconds), so it works on every client.

const UI = preload("res://scripts/ui/theme.gd")
const PANEL_BG := Color(0.1, 0.08, 0.16, 0.82)
const GOLD_UI := Color(1, 0.85, 0.25)

var _ui: Control = null
var _ui_t := 0.0
var _team_money: Array = []     # [Label, Label] under the bars
var _team_ups: Array = []       # [HBoxContainer, HBoxContainer]: upgrade chips
var _phase_box: PanelContainer
var _phase_lbl: Label
var _prompt_box: Control
var _role_chip: PanelContainer
var _role_lbl: Label
var _prompt_lbl: Label
var _prompt_row: HBoxContainer


func _sb(bg: Color, border := Color(0, 0, 0, 0), bw := 0, r := 10, pad_h := 10.0, pad_v := 6.0) -> StyleBoxFlat:
	var s := StyleBoxFlat.new()
	s.bg_color = bg
	s.set_corner_radius_all(r)
	s.set_border_width_all(bw)
	s.border_color = border
	s.content_margin_left = pad_h
	s.content_margin_right = pad_h
	s.content_margin_top = pad_v
	s.content_margin_bottom = pad_v
	s.anti_aliasing = true
	return s


func _lbl(parent: Node, size: int, c := Color.WHITE, bold := false, outline := 6) -> Label:
	var l := Label.new()
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", c)
	if outline > 0:
		l.add_theme_constant_override("outline_size", outline)
		l.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.9))
	if bold:
		l.add_theme_font_override("font", UI.bold())
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	parent.add_child(l)
	return l


func _chip(parent: Node, text: String, c: Color) -> void:
	var p := PanelContainer.new()
	p.add_theme_stylebox_override("panel", _sb(Color(c, 0.85), Color(0, 0, 0, 0.5), 1, 8, 7, 1))
	p.mouse_filter = Control.MOUSE_FILTER_IGNORE
	parent.add_child(p)
	_lbl(p, 13, Color.WHITE, true, 4).text = text


func _build_ui() -> void:
	var cl := CanvasLayer.new()
	cl.layer = 2
	add_child(cl)
	_ui = Control.new()
	_ui.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_ui.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ui.visible = false
	cl.add_child(_ui)
	# --- top: allowance + upgrade chips under each HP bar (the bars sit at x = centre -330..-70 / 70..330).
	for i in 2:
		var row := HBoxContainer.new()
		row.anchor_left = 0.5
		row.anchor_right = 0.5
		row.offset_left = -330.0 if i == 0 else 70.0
		row.offset_right = -70.0 if i == 0 else 330.0
		row.offset_top = 88
		row.offset_bottom = 112
		row.alignment = BoxContainer.ALIGNMENT_END if i == 0 else BoxContainer.ALIGNMENT_BEGIN
		row.add_theme_constant_override("separation", 6)
		row.mouse_filter = Control.MOUSE_FILTER_IGNORE
		_ui.add_child(row)
		var ups := HBoxContainer.new()
		ups.add_theme_constant_override("separation", 4)
		ups.mouse_filter = Control.MOUSE_FILTER_IGNORE
		var money_l := _lbl(row, 20, GOLD_UI, true, 6)
		if i == 0:
			row.move_child(money_l, 0)
			row.add_child(ups)
			row.move_child(ups, 0)   # RED: [chips] $47 (toward the clock)
		else:
			row.add_child(ups)       # BLUE: $47 [chips]
		_team_money.append(money_l)
		_team_ups.append(ups)
	# --- under the clock: the phase.
	var pc := CenterContainer.new()
	pc.anchor_left = 0.5
	pc.anchor_right = 0.5
	pc.offset_left = -170
	pc.offset_right = 170
	pc.offset_top = 118
	pc.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ui.add_child(pc)
	_phase_box = PanelContainer.new()
	_phase_box.mouse_filter = Control.MOUSE_FILTER_IGNORE
	pc.add_child(_phase_box)
	_phase_lbl = _lbl(_phase_box, 16, Color.WHITE, true, 5)
	# --- bottom: the prompt pill (role chip + what to do right here).
	var pr := CenterContainer.new()
	pr.anchor_left = 0.0
	pr.anchor_right = 1.0
	pr.anchor_top = 1.0
	pr.anchor_bottom = 1.0
	pr.offset_top = -112
	pr.offset_bottom = -58
	pr.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ui.add_child(pr)
	var pp := PanelContainer.new()
	pp.add_theme_stylebox_override("panel", _sb(PANEL_BG, Color(1, 0.85, 0.3, 0.9), 2, 14, 8, 5))
	pp.mouse_filter = Control.MOUSE_FILTER_IGNORE
	pr.add_child(pp)
	var ph := HBoxContainer.new()
	ph.add_theme_constant_override("separation", 10)
	ph.mouse_filter = Control.MOUSE_FILTER_IGNORE
	pp.add_child(ph)
	_role_chip = PanelContainer.new()
	_role_chip.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_role_chip.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	ph.add_child(_role_chip)
	_role_lbl = _lbl(_role_chip, 15, Color.WHITE, true, 4)
	_prompt_lbl = _lbl(ph, 19, Color(1, 0.96, 0.75), true, 0)
	_prompt_lbl.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	_prompt_lbl.visible = false   # holds the text; _prompt_row draws it as key-cap chips (hud.fill_chips)
	_prompt_row = HBoxContainer.new()
	_prompt_row.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_prompt_row.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	_prompt_row.add_theme_constant_override("separation", 18)
	ph.add_child(_prompt_row)
	_prompt_box = pr


func _ui_vis(on: bool) -> void:
	if _ui != null:
		_ui.visible = on
	var h = game.hud if game != null else null
	if h != null and is_instance_valid(h) and h.get("_prompt") != null:
		h._prompt.modulate.a = 0.0 if on else 1.0   # our pill shows that text instead


func _exit_tree() -> void:
	_ui_vis(false)   # the next mode gets the plain prompt back


## Your role right now, from what the client can see.
func _cl_role(me, t: int, fl: int) -> String:
	if (fl & 128) and _near2(me.global_position, _seat_pos(t), 0.8):
		return "GUNNER"
	if me.net_flags & 1:
		return "CARRYING"
	return "BUILDER" if fl & 32 else "CREW"


## Every frame on clients: show/hide and mirror the prompt; the rest at 10 Hz.
func _ui_tick() -> void:
	if _ui == null:
		return
	var h = game.hud
	var vis: bool = h != null and h.visible and _cl_base[0] != null and not OS.get_cmdline_user_args().has("--no-hud")
	if vis and (h._vote.visible or h._results.visible or h._intro.visible or h._picker.visible or h._pregame_on):
		vis = false
	if vis != _ui.visible:
		_ui_vis(vis)
	if not vis:
		return
	var me = _cl_me()
	var my_t: int = _cl_team(me) if me != null else 0
	var mf := _cl_flags(my_t)
	var txt: String = h._prompt.text   # empty: just the role chip (the Tab card explains the jobs)
	if _prompt_lbl.text != txt:
		_prompt_lbl.text = txt
		h.fill_chips(_prompt_row, txt, 19)
	_prompt_box.visible = me != null
	_ui_t -= get_process_delta_time()
	if _ui_t > 0.0:
		return
	_ui_t = 0.1
	if me != null:
		_role_lbl.text = "%s  ·  %s" % [TEAM_NAMES[my_t], _cl_role(me, my_t, mf)]
		_role_chip.add_theme_stylebox_override("panel", _sb(TEAM_COLORS[my_t].darkened(0.1), Color(1, 1, 1, 0.5), 1, 10, 8, 2))
	for t in 2:
		var fl := _cl_flags(t)
		var ml: Label = _team_money[t]
		ml.text = "$%d" % ((fl >> 8) & 1023)
		var key := "%d%d%d%d" % [(fl >> 26) & 1, (fl >> 27) & 1, (fl >> 29) & 3, (fl >> 28) & 1]
		var ups: HBoxContainer = _team_ups[t]
		if ups.get_meta("key", "") == key:
			continue
		ups.set_meta("key", key)
		for c in ups.get_children():
			c.queue_free()
		var np := (fl >> 29) & 3
		if np > 0:
			_chip(ups, "PATCH %d/%d" % [np, PATCH_MAX], UPGRADES[0]["color"].darkened(0.25))
		if fl & (1 << 26):
			_chip(ups, "RELOAD", UPGRADES[1]["color"].darkened(0.3))
		if fl & (1 << 27):
			_chip(ups, "SPIKED", UPGRADES[2]["color"].darkened(0.25))
		if not (fl & 32) and fl & (1 << 28):
			_chip(ups, "BRACE", Color(0.35, 0.7, 0.35))
	var build := (int(_cl_arm[0].net_flags) >> 16) & 63 if _cl_arm[0] != null else 0
	if mf & 32:
		_phase_lbl.text = "BUILD YOUR HUT  ·  %d s" % build if build > 0 else "BUILD YOUR HUT"
		_phase_box.add_theme_stylebox_override("panel", _sb(Color(0.95, 0.6, 0.15, 0.92), Color(1, 0.9, 0.5), 2, 12, 12, 2))
	else:
		_phase_lbl.text = "SIEGE  ·  knock their tower down"
		_phase_box.add_theme_stylebox_override("panel", _sb(PANEL_BG, Color(1, 1, 1, 0.25), 2, 12, 12, 2))


# ------------------------------------------------------------------ bots (docs/designs/bots.md)
## Roles by team order: the first bot (or the only one) mans the catapult once the siege starts; everyone
## builds during BUILD (carry the nearest loose fort piece to the tower, Use snaps it on); after it the
## others rebuild knocked-off pieces, BRACE when the hut is half gone, and one of them shops: upgrades
## first (reload, spiked, a patch when hurt), then special shots. All presses walk up to the world button.
## The gunner steers the landing ring onto their tower with the stick (aim error by skill) and fires when
## the bucket is loaded and the turntable has turned. A lone bot also does the gunning.
const BotBrain = preload("res://scripts/bot_brain.gd")


func bot_input(pid: int, _t: float) -> Dictionary:
	var p = game.players_by_peer.get(pid)
	var t := team_of(pid)
	if p == null or not is_instance_valid(p) or t < 0 or _winner >= 0 or p.knocked > 0.0:
		return {}
	var bm := BotBrain.mem(self, pid)
	var crew := team_players(t)
	var c: Dictionary = cats[t]
	# The gunner: the first player on the team who is a bot, unless a person already mans it.
	var mine := BotBrain.driven(self, crew)
	var gunner_bot = mine[0] if not mine.is_empty() else p
	var gunner_free: bool = c.gunner == 0 or c.gunner == pid or not game.players_by_peer.has(c.gunner)
	if _build_t <= 0.0 and gunner_bot == p and gunner_free:
		return _bot_gun(p, bm, t)
	if c.gunner == pid:
		return {"m": Vector2.ZERO, "b": BotBrain.press(bm, 8, true)}   # (not my job any more: get off)
	# Shopper: the second bot (or the gunner's mate) spends the allowance now and then.
	if _build_t <= 0.0 and str(bm.get("job", "")) == "" and _clock > float(bm.get("shop_t", 0.0)):
		bm["shop_t"] = _clock + randf_range(4.0, 8.0)
		var bid := _bot_shop_pick(t)
		if bid != "" and (mine.find(p) == 1 or mine.size() <= 2) and mine.find(p) != 0:
			bm["job"] = bid
	if str(bm.get("job", "")) != "":
		var r := _bot_press(p, bm, str(bm.job))
		if not r.is_empty():
			return r
	return _bot_build(p, bm, t)


## Walk up to a world button and press it (the server path checks reach and sight). {} when done.
func _bot_press(p, bm: Dictionary, bid: String) -> Dictionary:
	var key := _bkey(bid)
	var spot: Vector3 = buttons.spot_for(key)
	if p.grab_target != null:
		return {"m": Vector2.ZERO, "b": 0}
	if float(bm.get("job_since", -1.0)) < 0.0:
		bm["job_since"] = _clock
	if _clock - float(bm.job_since) > 12.0 or not spot.is_finite():
		bm.erase("job")
		bm["job_since"] = -1.0
		return {}
	# Stand in front of it (where a person would: the press needs sight of its face), aim, press once.
	if Vector2(spot.x - p.global_position.x, spot.z - p.global_position.z).length() < 0.6:
		if _clock >= float(bm.get("press_t", 0.0)):
			bm["press_t"] = _clock + 0.5
			buttons.aim_at(p.peer_id, key)
			var why: String = buttons.press(p.peer_id, "m", bid)
			buttons.aim_at(p.peer_id, "")
			if why not in ["sight", "range", "rate"]:
				bm.erase("job")
				bm["job_since"] = -1.0
				return {}
		return {"m": Vector2.ZERO, "b": 0}
	var st := BotBrain.steer(self, p, spot, 0.3)
	return {"m": st.m, "b": int(st.b)}


## What the team buys next ("" = save up): quick reload, spiked junk, a patch when hurt, then a shot.
func _bot_shop_pick(t: int) -> String:
	var want := -1
	if not owned[t].has("reload"):
		want = 1
	elif not owned[t].has("spiked"):
		want = 2
	elif hp[t] < TOWER_HP - PATCH_HP and int(owned[t].get("patch", 0)) < PATCH_MAX:
		want = 0
	if want >= 0:
		return "upg.%d.%d" % [t, want] if money[t] >= _upg_cost(t, want) + 5 else ""
	for i in range(SHOP.size() - 1, -1, -1):
		if money[t] >= SHOP[i]["cost"] + 5:
			return "shop.%d.%d" % [t, i]
	return ""


func _bot_gun(p, bm: Dictionary, t: int) -> Dictionary:
	var c: Dictionary = cats[t]
	if c.gunner != p.peer_id:
		if p.grab_target != null:
			return {"m": Vector2.ZERO, "b": 0}
		bm["job"] = "gun.%d" % t
		var r := _bot_press(p, bm, "gun.%d" % t)
		return r if not r.is_empty() else {"m": Vector2.ZERO, "b": 0}
	# On the post: pick an aim point on their tower (a new error after each shot), steer the ring there.
	if not bm.has("aim_pt") or int(bm.get("aim_shot", -1)) != int(shots.get(p.peer_id, 0)):
		bm["aim_shot"] = int(shots.get(p.peer_id, 0))
		bm["aim_pt"] = _tower_pos(1 - t) + BotBrain.aim_error(p.peer_id, 4.0)
		bm["aim_wait"] = _clock + BotBrain.reaction(p.peer_id)
	var tgt := _clamp_tgt(t, bm.aim_pt)
	var d: Vector3 = tgt - c.tgt
	d.y = 0.0
	var m := Vector2.ZERO
	if d.length() > 0.15:
		m = Vector2(d.x, d.z).normalized() * clampf(d.length() / 1.5, 0.15, 1.0)
	var ready: bool = d.length() <= 0.4 and _aim_settled(t) and c.cd <= 0.0 and c.swing <= 0.0 and _clock > float(bm.aim_wait) \
			and not _bucket(t, _yaw(t)).is_empty()
	return {"m": m, "b": BotBrain.press(bm, 4, ready)}


## Catching: an enemy shot that will come down within reach in the next ~0.8 s (its arc is in plain view).
## Sharp bots try for it (step under it, face where it comes from, hold {grab}); specials burst in your
## hands, so everyone steps away from those instead.
func _bot_catch(p, bm: Dictionary, t: int) -> Dictionary:
	if p.grab_target != null or _build_t > 0.0:
		return {}
	var chest: Vector3 = p.global_position + Vector3.UP * 0.3
	var g := Vector3(0, -_g(), 0)
	for f in _flying:
		var b = f[0]
		if not is_instance_valid(b) or int(f[2]) == t:
			continue
		var v: Vector3 = b.linear_velocity
		var best_d := 1e9
		var best_at := Vector3.ZERO
		var tau := 0.0
		while tau < 0.8:
			var at: Vector3 = b.global_position + v * tau + g * (0.5 * tau * tau)
			var dd := at.distance_to(chest)
			if dd < best_d:
				best_d = dd
				best_at = at
			tau += 0.05
		if best_d > 2.5:
			continue
		var away: Vector3 = chest - best_at
		away.y = 0.0
		if b.has_meta("boom"):
			return {"m": Vector2(away.x, away.z).normalized(), "b": 0}
		var key := "catch%d" % int(b.eid)
		if not bm.has(key):
			bm[key] = float(bm._sk) > 0.5 and randf() < float(bm._sk) * 0.8
		if not bool(bm[key]):
			continue
		var from := -Vector3(v.x, 0, v.z)
		var aim: Vector3 = from.normalized() if from.length() > 0.5 else p.aim_flat
		var mv := Vector2(-away.x, -away.z)
		mv = mv.limit_length(1.0) if mv.length() > 0.2 else Vector2.ZERO
		return {"m": mv, "a": aim, "b": 2 if best_d < 1.8 else 0}
	return {}


func _bot_build(p, bm: Dictionary, t: int) -> Dictionary:
	var held = p.grab_target
	var catch := _bot_catch(p, bm, t)
	if not catch.is_empty():
		return catch
	var tower := _tower_pos(t)
	if held != null and is_instance_valid(held) and held.has_meta("fort") and int(held.get_meta("fort")) == t and not held.has_meta("slot"):
		if _free_slot(t) < 0:
			return {"m": Vector2.ZERO, "b": 0}   # hut is full: put it down
		if _at_tower(t, p.global_position, SNAP_R - 0.6):
			return {"m": Vector2.ZERO, "b": 2 | BotBrain.press(bm, 8, true)}
		var st := BotBrain.steer(self, p, tower + Vector3(_f(t) * 0.7, 0, 0), SNAP_R - 0.8)
		return {"m": st.m, "b": 2 | int(st.b)}
	if held != null:
		return {"m": Vector2.ZERO, "b": 0}
	# BRACE when half the hut is gone (after the build).
	if _build_t <= 0.0 and brace_cd[t] <= 0.0 and _free_slot_count(t) >= SLOTS.size() / 2:
		bm["job"] = "brace.%d" % t
		return {"m": Vector2.ZERO, "b": 0}
	if _free_slot(t) < 0:
		# Hut done: hang about near the tower (between it and the fence: the shots come from there).
		var st2 := BotBrain.steer(self, p, tower + Vector3(_f(t) * 3.0, 0, (float(bm._sk) - 0.5) * 6.0), 1.0)
		return {"m": st2.m, "b": int(st2.b)}
	# The nearest loose fort piece of ours that a teammate isn't already carrying.
	var best = null
	var bd := 1e9
	for e in game.entities.values():
		if not is_instance_valid(e) or not e.has_meta("fort") or not (e.get_meta("fort") is int) or int(e.get_meta("fort")) != t:
			continue
		if e.has_meta("shield") or e.has_meta("slot") or e.freeze or int(e.get_meta("grabbers", 0)) > 0:
			continue
		if absf(e.global_position.x) < 1.0 or e.global_position.x * _f(t) > 0.0 or e.global_position.y < -2.0:
			continue
		var dd: float = e.global_position.distance_to(p.global_position)
		if dd < bd:
			bd = dd
			best = e
	if best == null:
		var st3 := BotBrain.steer(self, p, tower + Vector3(_f(t) * 3.0, 0, 2.0), 1.0)
		return {"m": st3.m, "b": int(st3.b)}
	var to: Vector3 = best.global_position - p.global_position
	to.y = 0.0
	if to.length() < 1.3:
		return {"m": Vector2(to.x, to.z).normalized() * 0.25, "a": (to.normalized() + Vector3(0, -0.4, 0)).normalized(), "b": 2}
	var st4 := BotBrain.steer(self, p, best.global_position, 1.0)
	return {"m": st4.m, "b": int(st4.b)}


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## Your own yard (spawn_point). The gunner is pinned to the catapult post, so there's nothing to unstick.
func unstuck_allowed(p) -> String:
	for c in cats:
		if c is Dictionary and int(c.get("gunner", 0)) == p.peer_id:
			return "You're on the catapult: press Use to get off first."
	return ""
