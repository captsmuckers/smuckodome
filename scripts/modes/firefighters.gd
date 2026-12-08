extends "res://scripts/modes/mode.gd"
## FIRE WARS (teams, mode id "fire"). Red and Blue houses face each other across the street,
## with a tall chain-link fence down the middle: nobody crosses, molotovs and water go over/through.
## Molotovs are ammo (no grabbing): aim at your MOLOTOVS crate and click (hold to fill up to 3; a world
## button, no pads since 2026-11-29), tap throw (RMB/RB) to lob one where the camera looks. Hoses: Use (E/X) next to one of your hoses takes it, hold throw to
## spray, Use again puts it down. Water knocks enemies flat and smashes the bottles they carry.
## Each house has 100% health. Every burning room drains it (0.25%/s, up to 0.6%/s fully ablaze).
## Cats jump out of burning windows: put them in the cat lady's basket on the fence for CAT_REPAIR % repairs.
## Most house left after ROUND_TIME wins. A house at 0% burns down and loses on the spot (both in the same
## tick: a draw). Hoses per yard scale with the team (1-3).

const Audio = preload("res://scripts/audio.gd")
const ModelHull = preload("res://scripts/model_hull.gd")
const Interp = preload("res://scripts/interp.gd")   # where bodies are drawn (physics interpolation)
const ROUND_TIME := 90.0             # (120 -> 90, review 3.3 N2)
const HP_MAX := 100.0
const DRAIN_MIN := 0.25              # % per second for a just-lit room...
const DRAIN_MAX := 0.6               # ...up to this when it's fully ablaze
const FRONT_Z := 10.0                # house fronts at z = -10 (RED) and +10 (BLUE)
const DEPTH := 8.0
const WIDTH := 14.0
const WALL_H := 6.6
const FENCE_H := 2.6                 # the chain-link down the middle of the street (visual)
const ROOM_X := [-4.5, 0.0, 4.5]
const ROOM_Y := [1.7, 4.7]
const NEIGHBORS := [[1, 3], [0, 2, 4], [1, 5], [0, 4], [1, 3, 5], [2, 4]]
const HYDRANT_X := [-8.5, 8.5, 0.0]   # a hose on the first N: clamp(ceil(team / 2), 1, 3) (review 3.3 S2)
const HYDRANT_Z := 5.6               # distance from the middle of the street
const CRATE_X := 3.0
const CRATE_Z := 6.0
const TETHER := 15.0
const SPRAY_R := 2.0
const CAT_LADY_X := -17.0
const BASKET := Vector3(-17.0, 1.25, 0.0)   # the cat lady's basket, on the fence: a cat in it is rescued
const BASKET_R := 0.75
const CAT_REPAIR := 3.0              # (5 -> 3, review 3.3 S1)
const SPRAY_RATE := 0.4              # fire intensity a hose takes off a room per second (1.0 -> 0.4, review 3.3 S1)
const SOAK_ENEMY := 0.8              # seconds of water before an enemy falls over (0.3 -> 0.8, review 3.3 N1)
const SOAK_MATE := 0.9
const AMMO_MAX := 3
const REFILL_T := 0.45               # seconds per bottle while you hold the crate's button
const THROW_CD := 0.5
const THROW_FLAT := 9.5              # molotov throw: flat speed along the camera...
const THROW_UP := 4.0                # ...plus this much up...
const THROW_AIM := 9.0               # ...plus this much per unit of camera pitch (look up = further)
const GROW := 0.08                   # fire intensity per second (0.04 -> 0.08, review 3.3 S1)
const SPREAD_T := 8.0
const HOUSE_COLORS := [Color(0.86, 0.32, 0.27), Color(0.33, 0.52, 0.9)]
const ROOF_COLORS := [Color(0.42, 0.12, 0.1), Color(0.12, 0.18, 0.4)]

var fire := [[], []]        # [team][room] intensity 0..1
var soot := [[], []]        # [team][room] 0..1, what the fire left on the wall
var igniter := [[], []]     # [team][room] who lit it
var rooms := [[], []]       # [team][room] entity (visual: flames, glow, soot)
var _spread_t := [[], []]
var hp := [HP_MAX, HP_MAX]
var hoses: Array = []
var ground_fires := {}      # eid -> {"t": life left, "by": peer}
var cats := {}              # eid -> {"t", "team", "jumped", "landed"}
var _burned := -1           # team whose house burned down (2 = both in the same tick: a draw)
var _t := 0.0
var _soak := {}
var _burn_cd := {}
var _neighbor_t := 10.0
var _neighbor_told := false
var _cat_t := 20.0
var _told := {}             # one-shot callouts
# Tools (server): molotov ammo per player, who holds which hose.
var ammo := {}              # peer -> bottles
var _refill := {}           # peer -> seconds toward the next bottle
var _throw_cd := {}
var _prev_b := {}
var held_hose := {}         # peer -> hose prop
var _st_t := 0.0
# awards
var arson := {}             # peer -> % of the enemy house burned
var put_out := {}
var hosed := {}             # enemies knocked flat with water
var hosed_mates := {}
var torched := {}           # people set on fire
var own_goals := {}
var caught := {}
var rescued_by := {}
var thrown := {}
var smashed := {}           # bottles knocked out of enemy hands with water
var hits := [0, 0]          # molotovs that lit a room, by thrower team
# client
var _st := {}               # peer -> [ammo, held hose eid] (synced)
var _cam_set := false
var _reticle: MeshInstance3D = null
var _bottles := {}          # player eid -> bottle mesh in hand


func _init() -> void:
	cam_dist = 8.0
	cam_pitch = -16.0
	title = "FIRE WARS"
	blurb = "Burn their house, save yours."
	time_left = ROUND_TIME
	cam_focus = Vector3(0, 1.5, 0)
	cam_offset = Vector3(0, 14, 16)


## RED lives at -z and throws toward +z. f = direction toward the enemy.
func _f(t: int) -> float:
	return 1.0 if t == 0 else -1.0


func front_z(t: int) -> float:
	return -_f(t) * FRONT_Z


func slot(t: int, i: int) -> Vector3:
	return Vector3(ROOM_X[i % 3], ROOM_Y[i / 3], front_z(t) + _f(t) * 0.3)


func crate_pos(t: int) -> Vector3:
	return Vector3(CRATE_X, 0.0, -_f(t) * CRATE_Z)


## A team's hoses (1-3, by team size at the start).
func hoses_of(t: int) -> Array:
	return hoses.filter(func(h): return is_instance_valid(h) and int(h.get_meta("team", -1)) == t)


## Hoses for a team of n: clamp(ceil(n / 2), 1, 3).
static func hose_count(n: int) -> int:
	return clampi(ceili(n / 2.0), 1, HYDRANT_X.size())


func hp_pct(t: int) -> int:
	return int(ceil(hp[t])) if hp[t] > 0.0 else 0


func spawn_data(pid: int) -> Dictionary:
	# Team hat, and the ring under your feet + your name in the team colour.
	var d := team_spawn_data(pid)
	d["color"] = TEAM_COLORS[int(d["team"])]
	return d


## Team identity (scripts/ui/team_banner.gd): the camera starts turned toward your own house (the one you defend).
func home_dir(team: int, from: Vector3) -> Vector3:
	return Vector3(0, 0, front_z(team) - _f(team) * DEPTH * 0.5) - from


func spawn_point(pid: int, idx: int) -> Vector3:
	var t := team_of(pid)
	return Vector3(-5.5 + (idx % 3) * 2.0, 1.3, -_f(t) * (4.0 + (idx / 3) * 1.2))


## Pre-match SETTINGS (docs/designs/prematch_screen.md 4.2), read with setting(id) on the server.
static func settings() -> Array:
	return [
		{"id": "round_time", "label": "ROUND TIME", "default": 90, "applies": "level", "choices": [[60, "1:00"], [90, "1:30"], [120, "2:00"]],
			"help": "How long the houses burn. Most house left at the end wins."},
		{"use": "bots"},
	]


# ------------------------------------------------------------------ level

func build_static() -> void:
	if game != null and game.is_server:
		time_left = float(setting("round_time"))   # (here, before game.gd's short-rounds cut)
	wall_in(Vector3(-24, -3, -26), Vector3(24, 0, 26))   # hard walls: nobody leaves the map (playtest 2026-11-28)
	Build.box(self, Vector3(48, 1, 52), Vector3(0, -0.5, 0), GRASS)
	Build.box(self, Vector3(48, 0.02, 8), Vector3(0, 0.01, 0), ASPHALT, Vector3.ZERO, false)
	for t in 2:
		var tc: Color = TEAM_COLORS[t]
		var s := -_f(t)
		# Curb painted in the team colour, a team stripe along the fence, and "RED SIDE" painted on the road.
		Build.box(self, Vector3(48, 0.12, 0.8), Vector3(0, 0.06, s * 4.4), tc.darkened(0.15), Vector3.ZERO, false)
		Build.box(self, Vector3(48, 0.03, 0.9), Vector3(0, 0.025, s * 0.6), tc, Vector3.ZERO, false)
		for x in [-13.0, 0.0, 13.0]:
			Build.paint(self, "%s SIDE" % TEAM_NAMES[t], Vector3(x, 0.035, s * 2.3), 220, tc.lightened(0.15), 180.0 if t == 0 else 0.0)   # readable from your own side
		_build_house(t)
	_build_fence()
	# The cat lady stands at the end of the street holding a wicker basket out over the fence (no pads,
	# 2026-11-29): carry or throw a cat into it from either side. An LED on its post says what it's worth.
	var bk := BASKET
	Build.cyl(self, 0.06, bk.y - 0.15, Vector3(bk.x, (bk.y - 0.15) * 0.5, bk.z), Color(0.45, 0.32, 0.2), Vector3.ZERO, false)
	Build.cyl(self, 0.55, 0.06, bk + Vector3(0, -0.15, 0), Color(0.62, 0.45, 0.25), Vector3.ZERO, false)
	for k in 12:
		var a := TAU * k / 12.0
		Build.box(self, Vector3(0.3, 0.42, 0.05), bk + Vector3(cos(a) * 0.55, 0.06, sin(a) * 0.55), Color(0.7, 0.52, 0.3), Vector3(0, -rad_to_deg(a) + 90.0, 0), false)
	Build.cyl(self, 0.5, 0.03, bk + Vector3(0, -0.1, 0), Color(1.0, 0.6, 0.8), Vector3.ZERO, false)
	for t in 2:
		buttons.led(self, "cat%d" % t, self, WorldButtons.face(Vector3(bk.x, 0.55, bk.z - _f(t) * 0.07), Vector3(0, 0, -_f(t)), Vector3.UP),
			{"size": Vector2(0.5, 0.2), "text": "+%d%%" % int(CAT_REPAIR), "color": Color(1.0, 0.6, 0.85)})
	var lady := Build.model(self, "characters/character-female-b", Vector3(CAT_LADY_X - 1.0, 0, 0), Vector3(0, 1.7, 0), 90.0)
	if lady != null:
		Build.Models.play(lady, "idle")
	Build.collider(self, Vector3(0.6, 1.7, 0.6), Vector3(CAT_LADY_X - 1.0, 0.85, 0))
	# The fire department showed up and decided to watch (parked on the fence line).
	# (2026-12-05 hitbox pass: its own shape, not the old 7 x 3 x 2.6 box; and fitted 2.6 m wide x 7 m long like
	# that box: Kenney cars point along their own z, so the old fit of 7.5 m in x drew a 16 m, 8 m tall truck)
	Build.model(self, "car/firetruck", Vector3(18.5, 0, 0), Vector3(2.6, 0, 7.0), 90.0, true)
	ModelHull.solid(self, "car/firetruck", Vector3(18.5, 0, 0), Vector3(2.6, 0, 7.0), 90.0, true, {"slice": 0.6, "band": 0.4}, [Vector3(7, 3, 2.6), Vector3(18.5, 1.5, 0), 0.0])
	if not Net.dedicated:
		# Spray hides where it hits the ground or a house (GPU particle collision; visual only).
		var g := GPUParticlesCollisionBox3D.new()
		g.size = Vector3(48, 1, 52)
		g.position = Vector3(0, -0.5, 0)
		add_child(g)
	Build.surround(self, Vector3(0, 0, 0), Vector2(24, 21), 21, "nswe")


## Chain-link down the middle of the street. Only players bump into it (Build.barrier is
## player-only): molotovs fly over, water goes through, cats squeeze through.
func _build_fence() -> void:
	Build.barrier(self, Vector3(48, 14, 0.5), Vector3(0, 7, 0))
	Build.box(self, Vector3(48, FENCE_H, 0.03), Vector3(0, FENCE_H * 0.5, 0), Color(0.75, 0.78, 0.82, 0.28), Vector3.ZERO, false)
	Build.box(self, Vector3(48, 0.1, 0.1), Vector3(0, FENCE_H, 0), Color(0.6, 0.62, 0.66), Vector3.ZERO, false)
	for i in 17:
		var x := -24.0 + i * 3.0
		Build.box(self, Vector3(0.12, FENCE_H + 0.1, 0.12), Vector3(x, (FENCE_H + 0.1) * 0.5, 0), Color(0.55, 0.57, 0.6), Vector3.ZERO, false)
	# Team pennants on top: red faces red, blue faces blue.
	for i in 16:
		var x := -22.5 + i * 3.0
		for t in 2:
			Build.box(self, Vector3(0.9, 0.5, 0.03), Vector3(x, FENCE_H - 0.35, -_f(t) * 0.04), TEAM_COLORS[t], Vector3.ZERO, false)


func _build_house(t: int) -> void:
	var f := _f(t)
	var fz := front_z(t)
	var zc := fz - f * DEPTH * 0.5
	var wall: Color = HOUSE_COLORS[t]
	var trim := WHITE
	var team_c: Color = TEAM_COLORS[t]
	Build.box(self, Vector3(WIDTH, WALL_H, DEPTH), Vector3(0, WALL_H * 0.5, zc), wall)
	# Roof: two slabs and an attic fill.
	var rise := DEPTH * 0.5 * tan(deg_to_rad(30.0))
	var slab_l := DEPTH * 0.5 / cos(deg_to_rad(30.0)) + 0.7
	var roof_c: Color = ROOF_COLORS[t]
	for s in [-1.0, 1.0]:
		Build.box(self, Vector3(WIDTH + 1.0, 0.25, slab_l), Vector3(0, WALL_H + rise * 0.5 + 0.1, zc + s * DEPTH * 0.25), roof_c, Vector3(s * 30.0, 0, 0))
	Build.box(self, Vector3(WIDTH - 0.3, rise * 0.55, DEPTH * 0.45), Vector3(0, WALL_H + rise * 0.27, zc), wall.darkened(0.1))
	Build.box(self, Vector3(0.9, 2.2, 0.9), Vector3(4.5, WALL_H + rise + 0.4, zc + f * 1.0), Color(0.55, 0.3, 0.25))
	# Front: floor trim, corner boards, windows with shutters, the door.
	var out := fz + f * 0.06
	Build.box(self, Vector3(WIDTH + 0.1, 0.2, 0.14), Vector3(0, 3.2, out), trim, Vector3.ZERO, false)
	Build.box(self, Vector3(WIDTH + 0.1, 0.2, 0.14), Vector3(0, WALL_H - 0.1, out), trim, Vector3.ZERO, false)
	for x in [-WIDTH * 0.5, WIDTH * 0.5]:
		Build.box(self, Vector3(0.25, WALL_H, 0.14), Vector3(x, WALL_H * 0.5, out), trim, Vector3.ZERO, false)
	for i in 6:
		var s := slot(t, i)
		var y := s.y
		var x := s.x
		Build.box(self, Vector3(1.7, 1.3, 0.04), Vector3(x, y, fz + f * 0.02), Color(0.16, 0.2, 0.28), Vector3.ZERO, false)
		Build.box(self, Vector3(1.9, 0.12, 0.12), Vector3(x, y + 0.7, out), trim, Vector3.ZERO, false)
		Build.box(self, Vector3(2.1, 0.12, 0.35), Vector3(x, y - 0.72, fz + f * 0.15), trim)
		Build.box(self, Vector3(0.1, 1.4, 0.12), Vector3(x - 0.9, y, out), trim, Vector3.ZERO, false)
		Build.box(self, Vector3(0.1, 1.4, 0.12), Vector3(x + 0.9, y, out), trim, Vector3.ZERO, false)
		Build.box(self, Vector3(0.06, 1.3, 0.08), Vector3(x, y, out), trim, Vector3.ZERO, false)
		for sx in [-1.25, 1.25]:
			Build.box(self, Vector3(0.5, 1.45, 0.08), Vector3(x + sx, y, out), trim, Vector3.ZERO, false)
	Build.box(self, Vector3(1.2, 2.3, 0.08), Vector3(-2.25, 1.15, out), DARK_WOOD, Vector3.ZERO, false)
	Build.box(self, Vector3(2.0, 0.25, 1.2), Vector3(-2.25, 0.12, fz + f * 0.6), Color(0.6, 0.6, 0.58))
	Build.box(self, Vector3(2.2, 0.12, 1.3), Vector3(-2.25, 2.6, fz + f * 0.62), trim, Vector3(-f * 12.0, 0, 0), false)
	# A path from the door to the street, painted in the team colour.
	var path_len := FRONT_Z - 4.8
	Build.box(self, Vector3(1.4, 0.03, path_len), Vector3(-2.25, 0.02, -f * (4.8 + path_len * 0.5)), team_c.darkened(0.25), Vector3.ZERO, false)
	# Yard: hydrants, the molotov crate, side fences, bushes.
	for hx in HYDRANT_X:
		var h := Vector3(hx, 0, -f * HYDRANT_Z)
		Build.cyl(self, 0.25, 0.8, h + Vector3(0, 0.4, 0), Color(0.9, 0.15, 0.1))
		Build.cyl(self, 0.3, 0.12, h + Vector3(0, 0.85, 0), Color(0.9, 0.15, 0.1))
		Build.cyl(self, 0.12, 0.3, h + Vector3(0, 0.5, 0), Color(0.85, 0.7, 0.3), Vector3(90, 0, 0), false)
	var c := crate_pos(t)
	if Build.model(self, "survival/box-large", c, Vector3(1.4, 0.5, 1.1), 0.0, true) == null:
		Build.box(self, Vector3(1.4, 0.5, 1.1), c + Vector3(0, 0.25, 0), WOOD, Vector3.ZERO, false)
	Build.collider(self, Vector3(1.4, 0.5, 1.1), c + Vector3(0, 0.25, 0))
	for k in 5:
		Build.cyl(self, 0.09, 0.3, c + Vector3(-0.5 + k * 0.25, 0.65, 0.1 * (k % 2)), Color(0.3, 0.6, 0.32, 0.9), Vector3.ZERO, false)
	# The crate is the button (no pads, 2026-11-29): aim at the bottles and click for one, hold to keep
	# filling (one every REFILL_T). Only your team's crate works for you. The LED faces the street.
	buttons.add(self, "crate%d" % t, self, WorldButtons.face(c + Vector3(0, 0.6, 0), Vector3.UP, Vector3(0, 0, f)),
		{"label": "MOLOTOVS", "visual": false, "sphere": true, "size": Vector3(1.3, 0.3, 1.3), "team": t, "hold": true, "led": "crate%d" % t})
	buttons.led(self, "crate%d" % t, self, WorldButtons.face(c + Vector3(0, 0.26, f * 0.56), Vector3(0, 0, f), Vector3.UP),
		{"size": Vector2(1.0, 0.24), "text": "MOLOTOVS", "color": team_c.lightened(0.35)})
	for sx in [-1.0, 1.0]:
		Build.fence_line(self, Vector3(sx * 11.5, 0, -f * 4.9), Vector3(sx * 11.5, 0, fz - f * DEPTH))
	for bx in [-6.2, 6.2]:
		Build.model(self, "nature/plant_bushLarge", Vector3(bx, 0, fz + f * 0.8), Vector3(1.6, 1.0, 1.0))
	if not Net.dedicated:
		var pc := GPUParticlesCollisionBox3D.new()
		pc.size = Vector3(WIDTH, WALL_H + 3.0, DEPTH)
		pc.position = Vector3(0, WALL_H * 0.5, zc)
		add_child(pc)


# ------------------------------------------------------------------ setup

func server_start() -> void:
	for t in 2:
		for i in 6:
			fire[t].append(0.0)
			soot[t].append(0.0)
			igniter[t].append(0)
			_spread_t[t].append(SPREAD_T)
			var r = game.spawn("prop", Transform3D(Basis(Vector3.UP, 0.0 if t == 0 else PI), slot(t, i)), {"parts": [
				{"shape": "sphere", "radius": 0.05, "color": Color(0, 0, 0, 0), "nocol": true},
			], "frozen": true, "nograb": true, "fragility": 0.0, "name": "", "fx": "window"})
			r.health = 0.0
			rooms[t].append(r)
		for hi in hose_count(_team_size_at_start(t)):
			var h := Vector3(HYDRANT_X[hi], 0, -_f(t) * HYDRANT_Z)
			var n = game.spawn("prop", Transform3D(Basis(Vector3.UP, 0.0 if t == 1 else PI), _hose_home(h, t)), {"parts": [
				{"shape": "cyl", "radius": 0.12, "height": 0.8, "rot": Vector3(90, 0, 0), "color": Color(0.75, 0.2, 0.15)},
				{"shape": "cyl", "radius": 0.08, "height": 0.25, "rot": Vector3(90, 0, 0), "offset": Vector3(0, 0, -0.5), "color": Color(0.85, 0.7, 0.3)},
			], "mass": 6.0, "fragility": 0.0, "tool": "hose", "anchor": h + Vector3(0, 0.8, 0), "label_h": 0.5, "nograb": true,
				"name": "Hose", "status": ["%s HOSE" % TEAM_NAMES[t], ""]})
			n.set_meta("team", t)
			hoses.append(n)
	if Net.lab != "":
		_cat_t = 1e9 if not Net.lab.begins_with("fire_") else _cat_t


## How big a team is when the round starts (the server's team plan, else half the players; labs say).
func _team_size_at_start(t: int) -> int:
	match Net.lab:
		"fire_3v3", "fire_demo", "fire_bots":
			return 3
		"fire_8v8":
			return 8
	var n := 0
	for pid in team_plan:
		if int(team_plan[pid]) == t:
			n += 1
	return maxi(n, ceili(Net.players.size() / 2.0))


func _hose_home(h: Vector3, t: int) -> Vector3:
	return h + Vector3(0, 1.0, _f(t) * 1.0)


func _molotov(t: int, pos: Vector3, vel: Vector3, by := 0):
	var d := {"name": "Molotov", "parts": [
		{"shape": "cyl", "radius": 0.09, "height": 0.3, "color": Color(0.3, 0.6, 0.32, 0.9)},
		{"shape": "cyl", "radius": 0.04, "height": 0.12, "offset": Vector3(0, 0.21, 0), "color": Color(0.3, 0.6, 0.32, 0.9), "nocol": true},
		{"size": Vector3(0.07, 0.12, 0.07), "offset": Vector3(0, 0.3, 0), "color": Color(0.95, 0.85, 0.6), "nocol": true},
	], "mass": 1.2, "fragility": 0.0, "splat": true, "splat_fx": "molotov", "fx": "wick", "fx_at": Vector3(0, 0.38, 0),
		"life": 12.0, "adamp": 1.0, "nograb": true, "vel": vel}
	var m = game.spawn("prop", pos, d)
	m.set_meta("molotov", t)
	if by != 0:
		m.set_meta("last_toucher", by)
	return m


## Molotov launch velocity for a camera aim (flat part along the aim; look up = higher = further).
static func throw_vel(aim: Vector3) -> Vector3:
	var flat := Vector3(aim.x, 0, aim.z)
	flat = flat.normalized() if flat.length() > 0.01 else Vector3(0, 0, -1)
	return flat * THROW_FLAT + Vector3.UP * (THROW_UP + clampf(aim.y, -1.0, 1.0) * THROW_AIM)


static func hand_pos(pos: Vector3, aim: Vector3) -> Vector3:
	var flat := Vector3(aim.x, 0, aim.z)
	flat = flat.normalized() if flat.length() > 0.01 else Vector3(0, 0, -1)
	return pos + flat * 0.7 + Vector3.UP * 0.5


# ------------------------------------------------------------------ fire

func _ignite(t: int, i: int, amount: float, by: int) -> void:
	if fire[t][i] > 0.0:
		fire[t][i] = minf(1.0, fire[t][i] + amount * 0.8)
	else:
		fire[t][i] = amount
		_spread_t[t][i] = SPREAD_T
	if by != 0:
		igniter[t][i] = by
	game.fx("fire", slot(t, i), 1.3)


func _extinguish(t: int, i: int, by: int) -> void:
	fire[t][i] = 0.0
	game.fx("steam", slot(t, i) + Vector3(0, 0.4, 0), 1.3)
	if by != 0:
		put_out[by] = put_out.get(by, 0) + 1


func _fires_tick(dt: float) -> void:
	for t in 2:
		for i in 6:
			var f: float = fire[t][i]
			if f > 0.0:
				f = minf(1.0, f + GROW * dt)
				fire[t][i] = f
				var dmg := (DRAIN_MIN + (DRAIN_MAX - DRAIN_MIN) * f) * dt
				hp[t] = maxf(0.0, hp[t] - dmg)
				var by: int = igniter[t][i]
				if by != 0 and teams.get(by, -1) != t:
					arson[by] = arson.get(by, 0.0) + dmg
				soot[t][i] = minf(1.0, soot[t][i] + f * dt * 0.04)
				if f >= 0.6:
					_spread_t[t][i] -= dt * (0.5 + f)
					if _spread_t[t][i] <= 0.0:
						_spread_t[t][i] = SPREAD_T
						var ns: Array = NEIGHBORS[i]
						# Fire climbs: upstairs neighbours catch more often.
						var n: int = ns[ns.size() - 1] if i < 3 and randf() < 0.5 else ns[randi() % ns.size()]
						if fire[t][n] <= 0.0:
							fire[t][n] = 0.2
							igniter[t][n] = igniter[t][i]
							game.fx("fire", slot(t, n), 1.0)
			var r = rooms[t][i]
			if is_instance_valid(r):
				r.health = f
				r.state = int(soot[t][i] * 100.0)
		if hp[t] < 50.0 and hp[t] > 0.0 and not _told.has("half%d" % t):
			_told["half%d" % t] = true
			_say("%s HOUSE IS HALF GONE" % TEAM_NAMES[t], true)


		# A house at 0% burns down; both in the same tick is a draw (review 3.3 S4: it used to go against RED).
	if _burned < 0 and (hp[0] <= 0.0 or hp[1] <= 0.0):
		_burned = 2 if hp[0] <= 0.0 and hp[1] <= 0.0 else (0 if hp[0] <= 0.0 else 1)
		_say("BOTH HOUSES BURNED DOWN" if _burned == 2 else "THE %s HOUSE BURNED DOWN" % TEAM_NAMES[_burned], true)


func burning(t: int) -> int:
	var n := 0
	for f in fire[t]:
		if f > 0.0:
			n += 1
	return n


## Molotovs: lit on whatever they hit (props splat on contact once thrown).
func on_splat(prop, body) -> void:
	if not prop.has_meta("molotov"):
		return
	var pos: Vector3 = prop.global_position
	var by: int = prop.get_meta("last_toucher", 0)
	var my_t: int = teams.get(by, -1)
	game.fx("fire", pos, 1.0)
	# A window close by? Otherwise the nearest room of a wall it hit, otherwise a puddle of fire.
	var best := [-1, -1]
	var bd := 2.4
	for t in 2:
		for i in 6:
			var d := pos.distance_to(slot(t, i))
			if d < bd:
				bd = d
				best = [t, i]
	if best[0] < 0:
		for t in 2:
			var zc := front_z(t) - _f(t) * DEPTH * 0.5
			if absf(pos.x) < WIDTH * 0.5 + 0.8 and pos.y < WALL_H + 3.0 and absf(pos.z - zc) < DEPTH * 0.5 + 0.8:
				bd = 4.5
				for i in 6:
					var d := pos.distance_to(slot(t, i))
					if d < bd:
						bd = d
						best = [t, i]
	if best[0] >= 0:
		var t: int = best[0]
		_ignite(t, best[1], 0.35 if bd < 2.4 else 0.2, by)
		if my_t >= 0:
			if my_t == t:
				own_goals[by] = own_goals.get(by, 0) + 1
				_say("OWN GOAL", true)
			else:
				hits[my_t] += 1
	elif pos.y < 2.0:
		var g = game.spawn("prop", Vector3(pos.x, 0.08, pos.z), {"parts": [
			{"shape": "sphere", "radius": 0.05, "color": Color(0, 0, 0, 0), "nocol": true},
		], "frozen": true, "nograb": true, "fragility": 0.0, "name": "", "fx": "ground"})
		ground_fires[g.eid] = {"t": 6.0, "by": by}
	# Anyone in the splash catches fire (falls over, flails).
	for p in players():
		if p.global_position.distance_to(pos) < 1.6 and p != body:
			_torch(p, pos, by)
	if body != null and body.has_meta("is_player"):
		_torch(body, pos, by)


func _torch(p, from: Vector3, by: int) -> void:
	if _burn_cd.get(p.peer_id, 0.0) > _t:
		return
	_burn_cd[p.peer_id] = _t + 1.2
	var away: Vector3 = p.global_position - from
	away.y = 0.0
	p.apply_central_impulse((away.normalized() * 2.5 + Vector3.UP * 3.0) * p.mass)
	p.knock(1.3)
	game.fx("fire", p.global_position, 0.7)
	if by != 0 and by != p.peer_id and teams.get(by, -1) != p.team:
		torched[by] = torched.get(by, 0) + 1


func _ground_fires_tick(dt: float) -> void:
	for id in ground_fires.keys():
		var g = game.entities.get(id)
		var info: Dictionary = ground_fires[id]
		info["t"] -= dt
		if g == null or not is_instance_valid(g) or info["t"] <= 0.0:
			ground_fires.erase(id)
			if g != null:
				game.despawn(id)
			continue
		g.health = clampf(info["t"] / 3.0, 0.15, 1.0)
		for p in players():
			var d: Vector3 = p.global_position - g.global_position
			if Vector2(d.x, d.z).length() < 1.3 and d.y < 1.6:
				_torch(p, g.global_position, info["by"])


# ------------------------------------------------------------------ tick

func server_tick(dt: float) -> void:
	super.server_tick(dt)
	_t += dt
	_lab_tick(dt)   # labs/bots write this tick's inputs before the tools read them
	_callouts()
	_tools_tick(dt)
	_fires_tick(dt)
	_ground_fires_tick(dt)
	_hoses_tick(dt)
	_cat_tick(dt)
	_neighbor_tick(dt)
	for pid in _soak.keys():
		_soak[pid] = maxf(0.0, _soak[pid] - dt * 0.5)
	_lab_war_end()
	_st_t -= dt
	if _st_t <= 0.0:
		_st_t = 0.1
		var st := {}
		for p in players():
			var h = held_hose.get(p.peer_id)
			st[p.peer_id] = [int(ammo.get(p.peer_id, 0)), h.eid if h != null and is_instance_valid(h) else 0]
		_fx_all("_c_state", [st])


func _callouts() -> void:
	if _t > 0.8 and not _told.has("start"):
		_told["start"] = true
		_say("BURN THEIRS, SAVE YOURS", true)
	if time_left > 0.0 and time_left <= 60.0 and not _told.has("60"):
		_told["60"] = true
		_say("ONE MINUTE", true)
	if time_left > 0.0 and time_left <= 15.0 and not _told.has("15"):
		_told["15"] = true
		_say("15 SECONDS!", true)


## Molotov ammo and hoses, all from the buttons (no grabbing).
## Throw (4) with molotovs = lob one. Use (8) next to your hose = take it / put it down.
func _tools_tick(dt: float) -> void:
	for p in players():
		var pid: int = p.peer_id
		var b: int = game.inputs.get(pid, {}).get("b", 0)
		var pressed: int = b & ~int(_prev_b.get(pid, 0))
		_prev_b[pid] = b
		_throw_cd[pid] = maxf(0.0, float(_throw_cd.get(pid, 0.0)) - dt)
		if not ammo.has(pid):
			ammo[pid] = AMMO_MAX   # everyone starts with a full hand
		var n: int = ammo[pid]
		var h = held_hose.get(pid)
		if h != null and not is_instance_valid(h):
			held_hose.erase(pid)
			h = null
		# (restocking: the crate's world button, on_button / on_hold below)
		if not buttons.hovering(pid):
			_refill[pid] = 0.0
		# Somebody on the wrong side of the fence (launched over it somehow)? Back home.
		if p.team >= 0 and p.global_position.z * _f(p.team) > 0.4:
			_drop_hose(pid)
			respawn(p)
			continue
		var busy: bool = p.knocked > 0.0 or p.vehicle != null or p.grab_target != null
		if h != null and (busy or (pressed & 8)):
			_drop_hose(pid)
			continue
		if busy:
			continue
		if h == null and (pressed & 8):
			var near = _free_hose_near(p)
			if near != null:
				_take_hose(p, near)
				continue
		if h == null and n > 0 and (pressed & 4) and _throw_cd[pid] <= 0.0:
			_throw(p)
		# Armed or hosing: the throw button is yours, so no accidental slaps.
		if h != null or int(ammo.get(pid, 0)) > 0:
			p.slap_cd = maxf(p.slap_cd, 0.15)


# World buttons: the MOLOTOVS crate (your team's only; scripts/world_buttons.gd checks reach, sight, team).
func button_enabled(pid: int, bid: String) -> bool:
	if bid.begins_with("crate"):
		return int(ammo.get(pid, AMMO_MAX)) < AMMO_MAX and held_hose.get(pid) == null
	return true


func button_refused(pid: int, bid: String, why: String) -> void:
	if why == "disabled" and int(ammo.get(pid, 0)) >= AMMO_MAX:
		buttons.flash(pid, "m", bid, "FULL %d/%d" % [AMMO_MAX, AMMO_MAX], 1.0, Color(0.5, 1, 0.5))


## A click takes a bottle at once; holding keeps filling, one every REFILL_T.
func on_button(pid: int, bid: String) -> void:
	if bid.begins_with("crate"):
		_give_bottle(pid)
		_refill[pid] = 0.0


func on_hold(pid: int, bid: String, dt: float) -> void:
	if not bid.begins_with("crate") or int(ammo.get(pid, 0)) >= AMMO_MAX:
		return
	_refill[pid] = float(_refill.get(pid, 0.0)) + dt
	if _refill[pid] >= REFILL_T:
		_refill[pid] = 0.0
		_give_bottle(pid)


func _give_bottle(pid: int) -> void:
	var n := int(ammo.get(pid, 0))
	if n >= AMMO_MAX:
		return
	ammo[pid] = n + 1
	stocked[pid] = int(stocked.get(pid, 0)) + 1


var stocked := {}           # peer -> bottles taken from the crate (labs)


func _flat_dist(a: Vector3, b: Vector3) -> float:
	return Vector2(a.x - b.x, a.z - b.z).length()


func _throw(p) -> void:
	var pid: int = p.peer_id
	ammo[pid] = int(ammo.get(pid, 0)) - 1
	_throw_cd[pid] = THROW_CD
	var aim: Vector3 = p.aim
	p.facing = Vector3(aim.x, 0, aim.z).normalized() if Vector2(aim.x, aim.z).length() > 0.01 else p.facing
	_molotov(p.team, hand_pos(p.global_position, aim), throw_vel(aim) + p.linear_velocity * 0.3, pid)
	game.sfx("whoosh", hand_pos(p.global_position, aim), 0.7, 1.15)
	thrown[pid] = thrown.get(pid, 0) + 1


func _free_hose_near(p):
	for h in hoses:
		if not is_instance_valid(h) or int(h.get_meta("team", -1)) != p.team or held_hose.values().has(h):
			continue
		if h.global_position.distance_to(p.global_position) < 2.0:
			return h
	return null


func _take_hose(p, h) -> void:
	held_hose[p.peer_id] = h
	h.freeze_mode = RigidBody3D.FREEZE_MODE_KINEMATIC
	h.freeze = true
	h.collision_layer = 0
	h.collision_mask = 0
	h.set_meta("holder", p.peer_id)
	_place_hose(p, h, 0.0)


func _drop_hose(pid: int) -> void:
	var h = held_hose.get(pid)
	held_hose.erase(pid)
	if h == null or not is_instance_valid(h):
		return
	h.remove_meta("holder")
	h.collision_layer = 1
	h.collision_mask = 1
	h.freeze = false
	h.linear_velocity = Vector3.ZERO
	h.state = 0


## The nozzle sits in front of the holder, pointing where they look (a little wobble while spraying).
func _place_hose(p, h, wobble: float) -> void:
	var flat: Vector3 = p.aim_flat if p.aim_flat.length() > 0.01 else p.facing
	flat = flat.rotated(Vector3.UP, wobble)
	h.global_transform = Transform3D(Basis.looking_at(flat, Vector3.UP), p.global_position + flat * 0.55 + Vector3.UP * 0.1)


func _hoses_tick(dt: float) -> void:
	var now := Time.get_ticks_msec() / 1000.0
	for h in hoses:
		if not is_instance_valid(h):
			continue
		var pid: int = h.get_meta("holder", 0)
		var p = game.players_by_peer.get(pid) if pid != 0 else null
		if pid != 0 and (p == null or not is_instance_valid(p)):
			_drop_hose(pid)
			pid = 0
		var anchor: Vector3 = h.data["anchor"]
		if pid == 0:
			var d: Vector3 = h.global_position - anchor
			d.y = 0.0
			if d.length() > TETHER:
				h.apply_central_force(-d.normalized() * (d.length() - TETHER) * 900.0)
			h.state = 0
			continue
		# Held: the hose line holds you back past the tether.
		var off: Vector3 = p.global_position - anchor
		off.y = 0.0
		if off.length() > TETHER:
			p.apply_central_force(-off.normalized() * (off.length() - TETHER) * 1800.0)
		var b: int = game.inputs.get(pid, {}).get("b", 0)
		var spraying: bool = (b & 4) != 0
		_place_hose(p, h, sin(_t * 5.0 + pid) * 0.12 if spraying else 0.0)
		if spraying:
			h.set_meta("spray_t", now)
			_spray(p, h, dt)
		h.state = (1 + int(float(h.get_meta("spray_up", h.SPRAY_UP)) * 40.0)) if spraying else 0


func _spray(p, tool, dt: float) -> void:
	var fwd: Vector3 = -tool.global_basis.z
	fwd.y = 0.0
	fwd = fwd.normalized()
	# Kickback: a gentle shove backwards.
	p.apply_central_force(-fwd * 120.0)
	# Aim up / down with the camera: from the lawn to the upstairs windows.
	var up := clampf(tool.SPRAY_UP + float(p.aim.y) * 1.6, 0.1, 1.8)
	tool.set_meta("spray_up", up)
	var pts: Array = tool.spray_points(tool.global_transform, 16, 0.07, up)
	var space: PhysicsDirectSpaceState3D = tool.get_world_3d().direct_space_state
	var prev: Vector3 = tool.global_position
	var used: Array = []
	for q in pts:
		var rq := PhysicsRayQueryParameters3D.create(prev, q)
		rq.exclude = [tool.get_rid(), p.get_rid()]
		rq.collision_mask = 1
		var hit: Dictionary = space.intersect_ray(rq)
		if not hit.is_empty() and not (hit["collider"] is RigidBody3D):
			used.append(hit["position"])
			break
		used.append(q)
		prev = q
	var rate := dt * SPRAY_RATE
	for t in 2:
		for i in 6:
			if fire[t][i] <= 0.0:
				continue
			for q in used:
				if (q as Vector3).distance_to(slot(t, i)) < SPRAY_R:
					fire[t][i] -= rate
					if fire[t][i] <= 0.0:
						_extinguish(t, i, p.peer_id)
					break
	for id in ground_fires:
		var g = game.entities.get(id)
		if g == null or not is_instance_valid(g):
			continue
		for q in used:
			if (q as Vector3).distance_to(g.global_position) < 1.5:
				ground_fires[id]["t"] -= dt * 4.0
				break
	# Water shoves whatever it hits. Enemies fall over fast, teammates only if you really mean it.
	var seen := {}
	for q in used:
		var sq := PhysicsShapeQueryParameters3D.new()
		var sh := SphereShape3D.new()
		sh.radius = 0.6
		sq.shape = sh
		sq.transform = Transform3D(Basis(), q)
		sq.exclude = [tool.get_rid(), p.get_rid()]
		for r in space.intersect_shape(sq, 8):
			var c = r["collider"]
			if not (c is RigidBody3D) or seen.has(c) or c.freeze:
				continue
			seen[c] = true
			if c.has_meta("is_player"):
				var enemy: bool = c.team != p.team
				c.apply_central_force(fwd * (2600.0 if enemy else 1600.0))
				var s: float = _soak.get(c.peer_id, 0.0) + dt
				_soak[c.peer_id] = s
				if s > (SOAK_ENEMY if enemy else SOAK_MATE) and c.knocked <= 0.0:
					c.knock(1.2)
					_soak[c.peer_id] = 0.0
					if enemy:
						hosed[p.peer_id] = hosed.get(p.peer_id, 0) + 1
						_smash_bottle(c, p.peer_id)
					else:
						hosed_mates[p.peer_id] = hosed_mates.get(p.peer_id, 0) + 1
			else:
				c.apply_central_force(fwd * minf(c.mass, 20.0) * 30.0)


## Hosed flat while carrying molotovs: one slips out and smashes at their feet.
func _smash_bottle(c, by: int) -> void:
	var n: int = ammo.get(c.peer_id, 0)
	if n <= 0:
		return
	ammo[c.peer_id] = n - 1
	_molotov(c.team, c.global_position + Vector3.UP * 0.9, Vector3(randf_range(-1, 1), -4.0, randf_range(-1, 1)), by)
	smashed[by] = smashed.get(by, 0) + 1


# ------------------------------------------------------------------ cats

func _cat_tick(dt: float) -> void:
	_cat_t -= dt
	if _cat_t <= 0.0:
		_cat_t = randf_range(14.0, 20.0)
		var cands: Array = []
		for t in 2:
			for i in 6:
				if fire[t][i] > 0.3:
					cands.append([t, i])
		if not cands.is_empty():
			var c: Array = cands[randi() % cands.size()]
			var t: int = c[0]
			var cat = game.spawn("prop", slot(t, c[1]) + Vector3(0, -0.5, _f(t) * 0.1), {"parts": [
				{"size": Vector3(0.45, 0.28, 0.25), "color": Color(1.0, 0.6, 0.2)},
				{"shape": "sphere", "radius": 0.16, "offset": Vector3(0, 0.15, 0.2), "color": Color(1.0, 0.65, 0.25)},
				{"size": Vector3(0.05, 0.05, 0.35), "offset": Vector3(0, 0.12, -0.25), "rot": Vector3(-40, 0, 0), "color": Color(1.0, 0.6, 0.2), "nocol": true},
			], "mass": 4.0, "fragility": 0.0, "frozen": true, "label_h": 0.6, "status": ["MEOW!!", "*zoomies*"], "name": "Cat"})
			cats[cat.eid] = {"t": 0.0, "team": t, "jumped": false, "landed": false}
			_say("CAT!", true)
	for id in cats.keys():
		var c = game.entities.get(id)
		if c == null or not is_instance_valid(c):
			cats.erase(id)
			continue
		var info: Dictionary = cats[id]
		info["t"] += dt
		if not info["jumped"] and info["t"] > 4.0:
			info["jumped"] = true
			c.freeze = false
			c.apply_central_impulse(Vector3(randf_range(-1.5, 1.5), 2.0, _f(info["team"]) * 3.0) * c.mass)
		elif info["jumped"] and not info["landed"]:
			if int(c.get_meta("grabbers", 0)) > 0:
				info["landed"] = true
				var who: int = c.get_meta("last_toucher", 0)
				caught[who] = caught.get(who, 0) + 1
			elif c.global_position.y < 0.5 and c.linear_velocity.y > -0.5:
				info["landed"] = true
				c.ai = "hop"
				c.state = 1
		# In the basket (carried in or thrown in): rescued, for the team of whoever touched it last.
		var cp: Vector3 = c.global_position
		if _flat_dist(cp, BASKET) < BASKET_R and cp.y > BASKET.y - 0.45 and cp.y < BASKET.y + 0.8:
			var who: int = c.get_meta("last_toucher", 0)
			var t: int = teams.get(who, 0 if cp.z < 0.0 else 1)
			hp[t] = minf(HP_MAX, hp[t] + CAT_REPAIR)
			if who != 0:
				rescued_by[who] = rescued_by.get(who, 0) + 1
			_say("CAT SAVED +%d%% %s" % [int(CAT_REPAIR), TEAM_NAMES[t]], true)
			game.fx("poof", c.global_position, 1.0)
			cats.erase(id)
			game.despawn(id)
		elif info["t"] > 50.0:
			cats.erase(id)
			game.despawn(id)


func on_prop_fell(prop) -> void:
	if hoses.has(prop):
		var h: int = prop.get_meta("holder", 0)
		if h != 0:
			_drop_hose(h)
		reset_prop(prop, _hose_home(prop.data["anchor"] - Vector3(0, 0.8, 0), int(prop.get_meta("team", 0))))
		return
	cats.erase(prop.eid)
	super.on_prop_fell(prop)


## Nobody on a team (solo practice)? Their neighbour throws for them.
func _neighbor_tick(dt: float) -> void:
	if Net.lab != "" and not Net.lab.begins_with("fire_"):
		return
	if Net.lab == "fire_wall":
		return
	if _t < 6.0:
		return   # give everyone time to spawn
	var counts := [team_players(0).size(), team_players(1).size()]
	if counts[0] + counts[1] == 0 or (counts[0] > 0 and counts[1] > 0):
		return
	var empty := 0 if counts[0] == 0 else 1
	var target := 1 - empty
	if not _neighbor_told:
		_neighbor_told = true
	_neighbor_t -= dt
	if _neighbor_t > 0.0:
		return
	_neighbor_t = randf_range(7.0, 10.0)
	var from := Vector3(randf_range(-5, 5), 3.0, -_f(empty) * 3.0)
	var to := slot(target, randi() % 6) + Vector3(randf_range(-0.6, 0.6), randf_range(-0.3, 0.3), 0)
	var tt := 1.3
	var v := (to - from) / tt + Vector3.UP * 4.9 * tt
	_molotov(empty, from, v)


# ------------------------------------------------------------------ client side

## Run a client method here (if we draw anything) and on every client.
func _fx_all(method: String, args: Array) -> void:
	if not Net.dedicated:
		callv(method, args)
	for pid in Net.players.keys():
		if pid != 1:
			callv("rpc_id", [pid, method] + args)


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_state(st: Dictionary) -> void:
	_st = st


## Prompts (run on every client from synced state). A leading "=" replaces the default prompt.
func prompt_for(p) -> String:
	var st: Array = _st.get(p.peer_id, [])
	if st.is_empty() or p.team < 0:
		return ""
	if int(st[1]) != 0:
		return "={slap} spray    {use} drop hose"
	var parts: Array = []
	var near_hose := false
	for e in game.entities.values():
		if is_instance_valid(e) and "data" in e and e.data.get("tool", "") == "hose" and int(e.get_meta("team", -1)) in [-1, p.team] \
				and e.global_position.distance_to(p.global_position) < 2.0:
			near_hose = true
	var n: int = st[0]
	if n > 0:
		parts.append("{slap} molotov %d/%d" % [n, AMMO_MAX])
	else:
		parts.append("molotovs 0/%d" % AMMO_MAX)
	if near_hose:
		parts.push_front("{use} take HOSE")
	return ("=" if n > 0 else "") + "    ".join(PackedStringArray(parts))


## Turn each player's camera toward the enemy house once they appear (RED looks +z), tell them
## their team, draw the bottles in hand and the landing marker.
func _process(dt: float) -> void:
	if game == null or not multiplayer.has_multiplayer_peer():
		return
	var me = game.players_by_peer.get(Net.my_id())
	if not _cam_set and game.rig != null and me != null and is_instance_valid(me):
		_cam_set = true
		game.rig.yaw = PI if me.global_position.z < 0.0 else 0.0
	if Net.dedicated:
		return
	_bottles_tick()
	_reticle_tick(me)
	_spray_sounds()
	# A hose in someone's hands hides its "RED HOSE" sign (it would sit right in front of the camera).
	var held := {}
	for k in _st:
		held[int(_st[k][1])] = true
	for h in game.entities.values():
		if is_instance_valid(h) and "data" in h and h.data.get("tool", "") == "hose":
			var sl = h.get("_status")
			if sl != null:
				sl.visible = not held.has(h.eid)


## Client: a hiss loop on each hose while it sprays (its synced state is above 0 while it does).
var _spray_snd := {}


func _spray_sounds() -> void:
	if Audio.i == null:
		return
	for h in game.entities.values():
		if not is_instance_valid(h) or not ("data" in h) or h.data.get("tool", "") != "hose":
			continue
		var on: bool = ((int(h.net_flags) >> 8) if h.puppet else int(h.state)) >= 1
		var pl = _spray_snd.get(h.eid)
		if pl == null or not is_instance_valid(pl):
			if not on:
				continue
			pl = Audio.loop_player(h, "hose_spray", -30.0)
			if pl == null:
				return
			_spray_snd[h.eid] = pl
		pl.volume_db = lerpf(pl.volume_db, -11.0 if on else -60.0, 0.2)
		pl.stream_paused = pl.volume_db < -50.0


func _bottles_tick() -> void:
	for p in game.players_by_peer.values():
		if not is_instance_valid(p):
			continue
		var st: Array = _st.get(p.peer_id, [])
		var show: bool = not st.is_empty() and int(st[0]) > 0 and int(st[1]) == 0 and not (int(p.net_flags) & 1)
		var b = _bottles.get(p.eid)
		if b == null or not is_instance_valid(b):
			if not show:
				continue
			b = MeshInstance3D.new()
			var cm := CylinderMesh.new()
			cm.top_radius = 0.05
			cm.bottom_radius = 0.09
			cm.height = 0.3
			b.mesh = cm
			var mt := StandardMaterial3D.new()
			mt.albedo_color = Color(0.3, 0.6, 0.32)
			mt.emission_enabled = true
			mt.emission = Color(1.0, 0.5, 0.1)
			mt.emission_energy_multiplier = 0.25
			b.material_override = mt
			b.position = Vector3(0.3, 0.25, -0.4)
			b.rotation_degrees = Vector3(-20, 0, 0)
			var vis = p.get("_visual")
			(vis if vis != null else p).add_child(b)
			_bottles[p.eid] = b
		b.visible = show


func _reticle_tick(me) -> void:
	if _reticle == null:
		_reticle = MeshInstance3D.new()
		var tm := TorusMesh.new()
		tm.inner_radius = 0.7
		tm.outer_radius = 0.95
		_reticle.mesh = tm
		var mt := StandardMaterial3D.new()
		mt.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		mt.albedo_color = Color(1.0, 0.55, 0.1, 0.85)
		mt.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		mt.no_depth_test = true
		_reticle.material_override = mt
		_reticle.visible = false
		add_child(_reticle)
	var st: Array = _st.get(Net.my_id(), [])
	if me == null or not is_instance_valid(me) or st.is_empty() or int(st[0]) <= 0 or int(st[1]) != 0 or game.rig == null or me.knocked > 0.0:
		_reticle.visible = false
		return
	var aim: Vector3 = game.rig.aim()
	var pos := hand_pos(Interp.drawn_pos(me), aim)
	var v := throw_vel(aim)
	var space := get_world_3d().direct_space_state
	var step := 1.0 / 30.0
	var land := Vector3.INF
	for i in 120:
		v += Vector3.DOWN * 9.8 * step
		var nxt := pos + v * step
		var rq := PhysicsRayQueryParameters3D.create(pos, nxt)
		rq.exclude = [me.get_rid()]
		rq.collision_mask = 1
		var hit := space.intersect_ray(rq)
		if not hit.is_empty():
			land = hit["position"]
			var nrm: Vector3 = hit["normal"]
			_reticle.global_transform = Transform3D(Basis(Quaternion(Vector3.UP, nrm)), land + nrm * 0.08)
			break
		pos = nxt
	_reticle.visible = land != Vector3.INF


# ------------------------------------------------------------------ round

func is_over() -> bool:
	return time_left == 0.0 or _burned >= 0


func winner() -> int:
	if _burned == 2:
		return -1
	if _burned >= 0:
		return 1 - _burned
	# unrounded (review 3.3 S4: 50.1 vs 50.9 used to be a draw)
	if absf(hp[0] - hp[1]) < 0.001:
		return -1
	return 0 if hp[0] > hp[1] else 1


func hud() -> Dictionary:
	var bars := []
	for t in 2:
		bars.append({"text": "%s HOUSE %d%%" % [TEAM_NAMES[t], hp_pct(t)], "v": hp[t] / HP_MAX, "c": TEAM_COLORS[t]})
	var on_fire: Array = []
	for t in 2:
		var n := burning(t)
		on_fire.append("%s %d" % [TEAM_NAMES[t], n])
	return {"title": title, "timer": time_left, "lines": [], "bars": bars}


func results_text() -> String:
	var lines: Array = ["FIRE WARS", ""]
	var w := winner()
	if _burned == 2:
		lines.append("BOTH HOUSES BURNED DOWN AT ONCE.")
	elif _burned >= 0:
		lines.append("THE %s HOUSE BURNED DOWN." % TEAM_NAMES[_burned])
	if w >= 0:
		var names: Array = []
		for pid in team_ids(w):
			names.append(_name(pid))
		lines.append("%s WINS  (%d%% of the house left vs %d%%)" % [TEAM_NAMES[w], hp_pct(w), hp_pct(1 - w)])
		lines.append(", ".join(PackedStringArray(names)))
		note_all(team_ids(w), "Won Fire Wars")
	else:
		lines.append("A DRAW (%d%% vs %d%%). Two houses, equally crispy." % [hp_pct(0), hp_pct(1)])
	lines.append("")
	award(lines, arson, "Arsonist: %s (burned %d%% of their house)")
	award(lines, put_out, "Fire chief: %s (%d fires out)")
	award(lines, hosed, "Water cannon: %s (hosed %d enemies flat)")
	award(lines, torched, "Human torch maker: %s (%d)")
	award(lines, rescued_by, "Cat rescuer: %s (%d)")
	award(lines, own_goals, "OWN GOAL: %s (set their own house on fire %d times)", "shame")
	award(lines, hosed_mates, "Friendly fire hose: %s (%d teammates)", "shame")
	return "\n".join(PackedStringArray(lines))


# ------------------------------------------------------------------ headless labs
## --lab=hose      RED host takes a hose (Use) and sprays a burning ground-floor window
## --lab=hose_up   same, stepped back for an upstairs window
## --lab=molotov   RED host throws a molotov over the fence at the BLUE house; a BLUE dummy hoses it out
## --lab=fire_wall RED host runs at the fence (must not cross), then restocks at the crate
## --lab=fire_1v1 / fire_3v3   bots play a whole round (stock up, throw, hose, fight)
## --lab=fire_demo  3v3 bots with both houses kept burning, never ends (for screenshots)

var _lab_dummies: Array = []
var _bots := {}
var _hose_s := [0.0, 0.0]


func on_player_spawned(p) -> void:
	if p.peer_id != 1 or not (Net.lab == "hose" or Net.lab == "hose_up"):
		return
	var upstairs := Net.lab == "hose_up"
	teams[1] = 0
	p.team = 0
	var room := 4 if upstairs else 1
	_ignite(0, room, 0.8, 0)
	var stand := Vector3(0, 1.3, front_z(0) + (7.0 if upstairs else 2.2))
	respawn(p, stand)
	p.facing = Vector3(0, 0, -1)
	reset_prop(hoses_of(0)[0], stand + Vector3(0, -0.3, -0.8))
	lab_m["fire_before"] = fire[0][room]
	lab_m["_start"] = stand
	var z := Vector2.ZERO
	var fw := Vector2(0, -1)
	lab_run([[0.4, z, 0, "idle"], [0.3, fw * 0.05, 8, "take"], [0.2, z, 0, "took"], [5.0, fw * 0.05, 4, "spray"], [0.3, z, 8, "drop"], [0.3, z, 0, "dropped"]])


func _lab_tick(dt: float) -> void:
	if Net.lab == "hose" or Net.lab == "hose_up":
		var ph := lab_tick(dt)
		if ph != "":
			var me = game.players_by_peer.get(1)
			var room := 4 if Net.lab == "hose_up" else 1
			lab_m["fire_now"] = fire[0][room]
			if ph == "spray":
				lab_m["held"] = held_hose.get(1) == hoses_of(0)[0]
			if ph == "dropped":
				lab_m["held_after_drop"] = held_hose.has(1)
			if me != null and ph == "spray":
				lab_m["holder_pushed_m"] = me.global_position.distance_to(lab_m["_start"])
				lab_m["spraying"] = hoses_of(0)[0].state >= 1
			if fire[0][room] <= 0.0 and not lab_m.has("out_after_s"):
				lab_m["out_after_s"] = _t
	elif Net.lab == "molotov":
		_lab_molotov(dt)
	elif Net.lab == "fire_wall":
		_lab_wall(dt)
	elif Net.lab == "fire_cat":
		_lab_cat()
	elif Net.lab in ["fire_1v1", "fire_3v3", "fire_8v8", "fire_demo", "fire_bots"]:
		_lab_war(dt)


func _dummy(pid: int, t: int, pos: Vector3):
	teams[pid] = t
	var d = game.spawn("player", pos, {"peer": pid, "name": "D%d" % (pid - 900), "color": TEAM_COLORS[t], "team": t, "hat": TEAM_COLORS[t]})
	_lab_dummies.append(d)
	return d


var _lab_phase := ""


func _lab_wall(_dt: float) -> void:
	var me = game.players_by_peer.get(1)
	if me == null or _t < 0.3:
		return
	if _lab_phase == "":
		_lab_phase = "run"
		teams[1] = 0
		me.team = 0
		respawn(me, Vector3(4, 1.3, -3.0))
		lab_m["max_z"] = -99.0
		lab_m["crossed"] = false
	match _lab_phase:
		"run":
			# Sprint + jump at the fence for 4 s.
			game.inputs[1] = {"m": Vector2(0, 1), "a": Vector3(0, 0, 1), "b": 16 | (1 if int(_t * 2.0) % 2 == 0 else 0)}
			lab_m["max_z"] = maxf(float(lab_m["max_z"]), me.global_position.z)
			lab_m["crossed"] = lab_m["crossed"] or me.global_position.z > 0.3
			if _t > 4.3:
				_lab_phase = "stock"
				# (a dummy RED player does the stocking: the host's own input is rewritten every frame by its
				# local client, so it can't hold a button in a lab)
				_dummy(950, 0, crate_pos(0) + Vector3(0, 1.3, 1.6))
				ammo[950] = 0
				_dummy(951, 0, crate_pos(0) + Vector3(1.0, 1.3, 1.6))
				respawn(me, Vector3(4, 1.3, -3.0))
				lab_m["_stock_t"] = _t
				# standing by the crate does nothing any more (no pads): the ammo must stay 0 for a second
				lab_m["_idle_until"] = _t + 1.0
		"stock":
			game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
			if _t < float(lab_m["_idle_until"]):
				game.inputs[950] = {"m": Vector2.ZERO, "b": 0}
				lab_m["idle_ammo"] = int(ammo.get(950, 0))
				lab_m["_stock_t"] = _t
				# a BLUE player at RED's crate: refused (team)
				if not lab_m.has("enemy_crate"):
					buttons.aim_at(951, "m|crate0")
					teams[951] = 1   # (as a BLUE player: one can't get to RED's side of the fence)
					lab_m["enemy_crate"] = buttons.press(951, "m", "crate0")
					teams[951] = 0
				return
			# aim at our crate and hold the button: a click takes one, holding fills up
			buttons.aim_at(950, "m|crate0")
			if not lab_m.has("press"):
				lab_m["press"] = buttons.press(950, "m", "crate0")
				lab_m["after_click"] = int(ammo.get(950, 0))
			game.inputs[950] = {"m": Vector2.ZERO, "b": 2}
			if int(ammo.get(950, 0)) >= AMMO_MAX:
				lab_m["stock_full_s"] = snappedf(_t - float(lab_m["_stock_t"]), 0.01)
				lab_m["ammo"] = ammo[950]
				lab_m["full_press"] = buttons.press(950, "m", "crate0")
				lab_m["ok"] = not bool(lab_m["crossed"]) and int(lab_m["idle_ammo"]) == 0 and str(lab_m["press"]) == "" and int(lab_m["after_click"]) == 1 and str(lab_m["enemy_crate"]) == "team" and str(lab_m["full_press"]) == "disabled"
				lab_report()
			elif _t > 12.0:
				lab_m["ammo"] = ammo.get(950, 0)
				lab_m["ok"] = false
				lab_report()


## fire_cat: a cat lying on the ground where the old pad was does nothing; one thrown into the basket from
## RED's side is rescued (+CAT_REPAIR % for RED, Cat rescuer credited).
func _lab_cat() -> void:
	var me = game.players_by_peer.get(1)
	if me == null or _t < 0.3:
		return
	if _lab_phase == "":
		_lab_phase = "ground"
		teams[1] = 0
		me.team = 0
		hp = [80.0, 80.0]
		_cat_t = 1e9
		respawn(me, Vector3(BASKET.x + 1.5, 1.3, -2.0))
		lab_m["_c"] = _lab_spawn_cat(Vector3(BASKET.x, 0.3, -2.2))
		lab_m["_t0"] = _t
	var c = lab_m.get("_c")
	match _lab_phase:
		"ground":
			if _t - float(lab_m["_t0"]) > 1.5:
				lab_m["hp_after_ground"] = snappedf(hp[0], 0.01)
				game.despawn(c.eid)
				cats.erase(c.eid)
				# thrown in from RED's side
				var k = _lab_spawn_cat(Vector3(BASKET.x + 0.8, BASKET.y + 1.2, -0.9))
				k.linear_velocity = Vector3(-1.6, 0.5, 1.8)
				lab_m["_c"] = k
				lab_m["_t0"] = _t
				_lab_phase = "throw"
		"throw":
			if not is_instance_valid(c) or not cats.has(c.eid) or _t - float(lab_m["_t0"]) > 3.0:
				_lab_phase = "done"
				lab_m["hp_after_basket"] = snappedf(hp[0], 0.01)
				lab_m["rescued"] = int(rescued_by.get(1, 0))
				lab_m["ok"] = absf(float(lab_m["hp_after_ground"]) - 80.0) < 0.01 and absf(hp[0] - (80.0 + CAT_REPAIR)) < 0.01 and int(lab_m["rescued"]) == 1
				lab_report()


func _lab_spawn_cat(at: Vector3):
	var cat = game.spawn("prop", at, {"parts": [{"size": Vector3(0.45, 0.28, 0.25), "color": Color(1.0, 0.6, 0.2)}],
		"mass": 4.0, "fragility": 0.0, "name": "Cat"})
	cat.set_meta("last_toucher", 1)
	cats[cat.eid] = {"t": 5.0, "team": 0, "jumped": true, "landed": true}
	return cat


func _lab_molotov(_dt: float) -> void:
	var me = game.players_by_peer.get(1)
	if me == null or _t < 0.3:
		return
	if _lab_phase == "":
		_lab_phase = "throw"
		teams[1] = 0
		me.team = 0
		respawn(me, Vector3(0, 1.3, -1.5))
		ammo[1] = 1
		_dummy(900, 1, Vector3(0, 1.3, front_z(1) - 2.2))
		lab_m["target_room"] = 1
	var dummy = _lab_dummies[0]
	var a := _throw_aim(me.global_position, slot(1, 1))
	match _lab_phase:
		"throw":
			var b := 4 if _t > 1.0 else 0
			if int(ammo.get(1, 0)) == 0:
				_lab_phase = "fly"
				lab_m["thrown_at_s"] = snappedf(_t, 0.01)
			game.inputs[1] = {"m": Vector2.ZERO, "a": a, "b": b}
			game.inputs[900] = {"m": Vector2.ZERO, "a": Vector3(0, 0, 1), "b": 0}
		"fly":
			game.inputs[1] = {"m": Vector2.ZERO, "a": a, "b": 0}
			if fire[1][1] > 0.0:
				lab_m["lit_room"] = 1
				lab_m["lit_after_s"] = snappedf(_t - float(lab_m["thrown_at_s"]), 0.01)
				lab_m["over_fence"] = true
				_lab_phase = "hose"
				# The BLUE dummy takes a hose (Use) and puts it out.
				reset_prop(hoses_of(1)[0], dummy.global_position + Vector3(0, -0.3, 0.8))
			elif _t > 6.0:
				lab_m["lit_room"] = -1
				for t in 2:
					for i in 6:
						if fire[t][i] > 0.0:
							lab_m["lit_room"] = t * 10 + i
				lab_report()
		"hose":
			var since: float = _t - float(lab_m["thrown_at_s"]) - float(lab_m["lit_after_s"])
			var b := 0
			if since < 0.3:
				b = 8
			elif since > 0.6:
				b = 4
			var h = held_hose.get(900)
			var aim: Vector3 = _hose_aim(dummy, slot(1, 1)) if h != null else Vector3(0, 0, 1)
			game.inputs[900] = {"m": Vector2.ZERO, "a": aim, "b": b}
			lab_m["peak_fire"] = maxf(lab_m.get("peak_fire", 0.0), fire[1][1])
			if fire[1][1] <= 0.0:
				lab_m["out_after_s"] = snappedf(since, 0.01)
				lab_m["blue_hp"] = hp_pct(1)
				lab_m["put_out_by_dummy"] = put_out.get(900, 0)
				_lab_sfx()
				lab_report()
			elif _t > 20.0:
				lab_m["blue_hp"] = hp_pct(1)
				_lab_sfx()
				lab_report()


## The molotov lab also checks the sounds: the throw whoosh and the bottle breaking (glass + whoomph).
func _lab_sfx() -> void:
	lab_m["sfx"] = {"whoosh": int(Audio.tally.get("whoosh", 0)), "molotov": int(Audio.tally.get("molotov", 0))}
	lab_m["ok"] = lab_m.sfx.whoosh >= 1 and lab_m.sfx.molotov >= 1


## Aim (camera direction) that lobs a molotov from a player at `from` onto `to` (inverse of throw_vel).
func _throw_aim(from: Vector3, to: Vector3) -> Vector3:
	var flat := Vector3(to.x - from.x, 0, to.z - from.z)
	flat = flat / maxf(flat.length(), 0.01)
	var hand := hand_pos(from, flat)
	var dist := Vector2(to.x - hand.x, to.z - hand.z).length()
	var tt := dist / THROW_FLAT
	var vy := (to.y - hand.y + 4.9 * tt * tt) / maxf(tt, 0.05)
	var ay := clampf((vy - THROW_UP) / THROW_AIM, -0.95, 0.95)
	var k := sqrt(1.0 - ay * ay)
	return Vector3(flat.x * k, ay, flat.z * k)


# ---- bots for the round labs

func _lab_war(dt: float) -> void:
	var me = game.players_by_peer.get(1)
	if me == null or _t < 0.3:
		return
	if _bots.is_empty():
		teams[1] = 0
		me.team = 0
		var per := 1 if Net.lab == "fire_1v1" else (8 if Net.lab == "fire_8v8" else 3)
		if Net.lab == "fire_demo":
			time_left = 1e6
		var all: Array = [me]
		for k in per * 2 - 1:
			var pid := 901 + k
			var t := 1 if k % 2 == 0 else 0
			all.append(_dummy(pid, t, spawn_point(pid, k) + Vector3.UP * 0.3))
		var n := [0, 0]
		for p in all:
			_bots[p.peer_id] = {"p": p, "k": n[p.team], "state": "", "t": 0.0, "target": [-1, -1], "aim_err": randf_range(-0.04, 0.04), "lb": 0}
			n[p.team] += 1
		lab_m["players"] = all.size()
	for pid in _bots:
		var bot: Dictionary = _bots[pid]
		if is_instance_valid(bot.p) and not (Net.lab == "fire_demo" and pid == 1):
			if Net.lab == "fire_bots":   # the networked-bot brain (bot_input, docs/designs/bots.md)
				game.inputs[pid] = bot_input(pid, _t)
				continue
			var inp := _bot_input(bot, dt)
			bot.lb = int(inp.get("b", 0))
			game.inputs[pid] = inp
	if Net.lab == "fire_demo":
		# The host stands in the yard and hoses the upstairs middle window (screenshots of the stream).
		if not lab_m.has("_demo"):
			lab_m["_demo"] = true
			respawn(me, Vector3(-1.5, 1.3, front_z(0) + 5.0))
			me.facing = Vector3(0, 0, -1)
			_take_hose(me, hoses_of(0).back())
		game.inputs[1] = {"m": Vector2.ZERO, "a": _hose_aim(me, slot(0, 4)), "b": 4 if _t > 1.0 else 0}
	lab_m["red_hp"] = hp_pct(0)
	lab_m["blue_hp"] = hp_pct(1)
	if Net.lab == "fire_demo":
		for r in [[0, 0], [0, 1], [0, 4], [1, 2], [1, 3], [1, 5]]:
			fire[r[0]][r[1]] = maxf(fire[r[0]][r[1]], 0.75)
			soot[r[0]][r[1]] = maxf(soot[r[0]][r[1]], 0.6)
		hp = [HP_MAX, HP_MAX]
		return


## End of a round lab: runs after the whole tick, so a house burning down this tick is counted.
func _lab_war_end() -> void:
	if _bots.is_empty() or Net.lab == "fire_demo":
		return
	if is_over() or _t > ROUND_TIME + 2.0:
		lab_m["red_hp"] = hp_pct(0)
		lab_m["blue_hp"] = hp_pct(1)
		lab_m["t"] = snappedf(_t, 0.1)
		lab_m["winner"] = TEAM_NAMES[winner()] if winner() >= 0 else "DRAW"
		lab_m["burned"] = "BOTH" if _burned == 2 else (TEAM_NAMES[_burned] if _burned >= 0 else "none")
		lab_m["hoses"] = [hoses_of(0).size(), hoses_of(1).size()]
		lab_m["stocked"] = stocked.values().reduce(func(a, c): return a + c, 0)
		var per_team := func(d: Dictionary, t: int) -> int:
			var n := 0
			for k in d:
				if teams.get(k, -1) == t:
					n += int(d[k])
			return n
		lab_m["thrown_red"] = per_team.call(thrown, 0)
		lab_m["thrown_blue"] = per_team.call(thrown, 1)
		lab_m["out_red"] = per_team.call(put_out, 0)
		lab_m["out_blue"] = per_team.call(put_out, 1)
		lab_m["hose_s_red"] = snappedf(_hose_s[0], 0.1)
		lab_m["hose_s_blue"] = snappedf(_hose_s[1], 0.1)
		lab_m["hits_red"] = hits[0]
		lab_m["hits_blue"] = hits[1]
		lab_m["hosed_flat"] = hosed.values().reduce(func(a, c): return a + c, 0)
		lab_m["smashed"] = smashed.values().reduce(func(a, c): return a + c, 0)
		lab_m["torched"] = torched.values().reduce(func(a, c): return a + c, 0)
		lab_m["cats_saved"] = rescued_by.values().reduce(func(a, c): return a + c, 0)
		var crossed := false
		for p in players():
			crossed = crossed or (p.team >= 0 and p.global_position.z * _f(p.team) > 0.4)
		lab_m["crossed"] = crossed
		var per := 1 if Net.lab == "fire_1v1" else (8 if Net.lab == "fire_8v8" else 3)
		lab_m["ok"] = not crossed and int(lab_m["stocked"]) > 0 and lab_m["hoses"] == [hose_count(per), hose_count(per)]
		if Net.lab == "fire_bots":
			# both teams throw, both put fires out, both hose; the cat run is tried when cats land
			lab_m["cat_throws"] = _lab_cat_tries
			lab_m["ok"] = not crossed and int(lab_m.thrown_red) >= 4 and int(lab_m.thrown_blue) >= 4 and int(lab_m.out_red) + int(lab_m.out_blue) >= 2 and float(lab_m.hose_s_red) > 3.0 and float(lab_m.hose_s_blue) > 3.0
		lab_report()


## Press a button once (an edge) from a bot: on if it wasn't held last frame.
func _tap(bot: Dictionary, bit: int) -> int:
	return 0 if int(bot.lb) & bit else bit


func _bot_input(bot: Dictionary, dt: float) -> Dictionary:
	var p = bot.p
	var t: int = p.team
	var f := _f(t)
	var pid: int = p.peer_id
	bot.t += dt
	buttons.aim_at(pid, "")   # (set again below while it stocks up at the crate)
	if p.grab_target != null:
		return {"m": Vector2.ZERO, "b": 0}   # grabbed something: let go
	if p.knocked > 0.0:
		return {"m": Vector2.ZERO, "b": 0}
	var worst := -1
	var wf := 0.0
	for i in 6:
		if fire[t][i] > wf:
			wf = fire[t][i]
			worst = i
	var h = held_hose.get(pid)
	var n: int = ammo.get(pid, 0)
	# Bot k hoses once more than k rooms burn (if a hose is free: otherwise it keeps throwing rather than
	# standing about waiting for one).
	var want_hose: bool = worst >= 0 and burning(t) > bot.k and (h != null or _nearest_hose(p, t) != null)
	# Holding a hose and an enemy is across the fence in range: hose them.
	if h != null and wf < 0.3:
		for q in players():
			if q.team != t and q.knocked <= 0.0 and q.global_position.distance_to(p.global_position) < 7.0 and (q.global_position.z - p.global_position.z) * f > 1.0:
				return {"m": Vector2.ZERO, "a": _hose_aim(p, q.global_position), "b": 4}
	if want_hose:
		# Stick with one room until it's out (no running back and forth between fires).
		var fr: int = bot.get("fire_room", -1)
		if fr < 0 or fire[t][fr] <= 0.0:
			fr = worst
			bot["fire_room"] = fr
		worst = fr
		var target := slot(t, worst)
		if h == null:
			var hn = _nearest_hose(p, t)
			if hn == null:
				return {"m": Vector2.ZERO, "b": 0}
			var w := _walk_to(p, hn.global_position, 0, 1.4)
			if _flat_dist(p.global_position, hn.global_position) < 1.6:
				w["b"] = _tap(bot, 8)
			return w
		var spot := Vector3(clampf(target.x, -2.5, 2.5), float(p.global_position.y), front_z(t) + f * (3.2 if worst < 3 else 5.0))
		var to: Vector3 = spot - p.global_position
		to.y = 0.0
		if to.length() > 0.8:
			return {"m": _steer(p.global_position, to), "a": Vector3(0, 0, -f), "b": 0}
		_hose_s[t] += dt
		return {"m": Vector2.ZERO, "a": _hose_aim(p, target), "b": 4}
	if h != null:
		return {"m": Vector2.ZERO, "b": _tap(bot, 8)}   # fires out: put the hose down
	# Throwing. Out of bottles: restock at the crate (fill up): walk up, aim at it, hold the button.
	if n <= 0 or (bot.state == "stock" and n < AMMO_MAX):
		bot.state = "stock"
		var key := "m|crate%d" % t
		var w := _walk_to(p, crate_pos(t) + Vector3(0, 0, f * 1.4), 0, 0.8)
		if buttons.pos_of(key).distance_to(p.global_position) < WorldButtons.REACH - 0.3:
			buttons.aim_at(pid, key)
			if int(bot.lb) & 2 == 0:
				buttons.press(pid, "m", "crate%d" % t)
			w["b"] = 2
		return w
	if bot.state != "aim":
		bot.state = "aim"
		bot.t = 0.0
		var cands: Array = []
		for i in 6:
			if fire[1 - t][i] <= 0.0:
				cands.append(i)
		bot.target = [1 - t, cands[randi() % cands.size()] if not cands.is_empty() else randi() % 6]
		bot.aim_err = randf_range(-0.06, 0.06) * float(bot.get("err_k", 1.0))
		bot["yaw_err"] = randf_range(-0.08, 0.08) * float(bot.get("err_k", 1.0))
	var tgt := slot(bot.target[0], bot.target[1])
	var stand := Vector3(clampf(tgt.x, -3.0, 3.0), float(p.global_position.y), -f * (1.2 if bot.target[1] < 3 else 2.5))
	var go: Vector3 = stand - p.global_position
	go.y = 0.0
	var a := _throw_aim(p.global_position, tgt).rotated(Vector3.UP, bot.get("yaw_err", 0.0))
	a.y += bot.aim_err
	a = a.normalized()
	if go.length() > 0.7 and bot.t < 6.0:
		return {"m": _steer(p.global_position, go), "a": a, "b": 0}
	bot["still"] = bot.get("still", 0.0) + dt if p.linear_velocity.length() < 0.8 else 0.0
	if bot["still"] > 0.4 and float(_throw_cd.get(pid, 0.0)) <= 0.0:
		bot["still"] = 0.0
		bot.state = "thrown"
		return {"m": Vector2.ZERO, "a": a, "b": _tap(bot, 4)}
	return {"m": Vector2.ZERO, "a": a, "b": 0}


func _walk_to(p, pos: Vector3, b_near: int, r: float) -> Dictionary:
	var to: Vector3 = pos - p.global_position
	to.y = 0.0
	var a: Vector3 = to.normalized() if to.length() > 0.05 else p.facing
	if to.length() < r:
		return {"m": Vector2(to.x, to.z) * 0.3, "a": a, "b": b_near}
	return {"m": _steer(p.global_position, to), "a": a, "b": 0}


## Walk direction that slides around the crates and hydrants.
func _steer(pos: Vector3, dir: Vector3) -> Vector2:
	dir.y = 0.0
	var want := dir.normalized()
	var out := want
	var obstacles: Array = []
	for t in 2:
		obstacles.append([crate_pos(t), 0.9])
		for hx in HYDRANT_X:
			obstacles.append([Vector3(hx, 0, -_f(t) * HYDRANT_Z), 0.45])
	for o in obstacles:
		var off: Vector3 = pos - (o[0] as Vector3)
		off.y = 0.0
		var d := off.length()
		var r: float = o[1] + 0.7
		if d < r and d > 0.01 and want.dot(-off / d) > -0.2 and dir.length() > d - 0.3:
			var tang := Vector3(-off.z, 0, off.x) / d
			if tang.dot(want) < 0.0:
				tang = -tang
			out = (tang * 1.5 + off / d * (r - d) * 2.0 + want * 0.3).normalized()
	return Vector2(out.x, out.z)


func _nearest_hose(p, t: int):
	var best = null
	var bd := 1e9
	for h in hoses:
		if not is_instance_valid(h) or int(h.get_meta("team", -1)) != t or held_hose.values().has(h):
			continue
		var d: float = h.global_position.distance_to(p.global_position)
		if d < bd:
			bd = d
			best = h
	return best


## Camera pitch that brings the spray arc (from where the nozzle sits for this player) closest to the target.
func _hose_aim(p, target: Vector3) -> Vector3:
	var flat := Vector3(target.x - p.global_position.x, 0, target.z - p.global_position.z).normalized()
	var xf := Transform3D(Basis.looking_at(flat, Vector3.UP), p.global_position + flat * 0.55 + Vector3.UP * 0.1)
	var best_y := 0.0
	var bd := 1e9
	for k in 22:
		var ay := -0.4 + k * 0.05
		var up := clampf(0.75 + ay * 1.6, 0.1, 1.8)
		for q in hoses[0].spray_points(xf, 16, 0.07, up):
			var d: float = (q as Vector3).distance_to(target)
			if d < bd:
				bd = d
				best_y = ay
	var k := sqrt(1.0 - best_y * best_y)
	return Vector3(flat.x * k, best_y, flat.z * k)


func _name(pid: int) -> String:
	var p = game.players_by_peer.get(pid)
	return p.pname if p != null and is_instance_valid(p) else pname_of(pid)


func _say(text: String, big := false) -> void:
	if OS.has_environment("FW_DEBUG"):
		print("t=%d SAY %s" % [_t, text])
	game.announce(text, big)


# ------------------------------------------------------------------ bots (docs/designs/bots.md)
## Networked / filler bots play the lab brain above (_bot_input: hose your own fires, one more hose for every
## room that burns, stock up at the crate, lob at rooms that aren't burning yet, hose enemies at the fence),
## with skill (aim spread from 0.5x to 2.5x the lab's, slower throws) and cat duty: when a cat lands on our
## side, the nearest free bot picks it up and lobs it into the basket.
const BotBrain = preload("res://scripts/bot_brain.gd")
var _lab_cat_tries := 0


func bot_input(pid: int, _t2: float) -> Dictionary:
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p) or p.team < 0 or is_over():
		return {}
	var bot := BotBrain.mem(self, pid)
	var sk: float = bot._sk
	if not bot.has("p"):
		bot.merge({"state": "", "t": 0.0, "target": [-1, -1], "aim_err": 0.0, "lb": 0, "err_k": lerpf(1.7, 0.6, sk)})
	bot["p"] = p
	bot["k"] = maxi(0, team_players(p.team).find(p))
	var dt := 1.0 / float(Engine.physics_ticks_per_second)
	var inp := _bot_cat(p, bot)
	if inp.is_empty():
		inp = _bot_input(bot, dt)
	bot.lb = int(inp.get("b", 0))
	return inp


func _bot_cat(p, bot: Dictionary) -> Dictionary:
	var t: int = p.team
	var f := _f(t)
	var held = p.grab_target
	if held != null and cats.has(held.eid):
		var stand := Vector3(BASKET.x + 1.2, 0, -f * 1.2)
		if _flat_dist(p.global_position, stand) > 0.8:
			var st := BotBrain.steer(self, p, stand, 0.6)
			return {"m": st.m, "b": 2 | int(st.b)}
		p.throw_at(BASKET + Vector3(0, 0.2, 0))
		_lab_cat_tries += 1
		bot["cat_cd"] = _t + 20.0
		return {"m": Vector2.ZERO, "b": 0}
	if held_hose.get(p.peer_id) != null or held != null:
		return {}
	# One cat runner a team (its last bot, a sharp-ish one), and a breather between runs.
	var mine := BotBrain.driven(self, team_players(t))
	if mine.is_empty() or mine.back() != p or float(bot._sk) < 0.45 or _t < float(bot.get("cat_cd", 0.0)):
		return {}
	# A landed cat on our side that nobody holds; only the nearest bot of the team goes for it.
	var best = null
	var bd := 1e9
	for id in cats:
		var c = game.entities.get(id)
		if c == null or not is_instance_valid(c) or not bool(cats[id].get("landed", false)) or int(c.get_meta("grabbers", 0)) > 0:
			continue
		if c.global_position.z * f > -0.5:
			continue
		var d: float = _flat_dist(c.global_position, p.global_position)
		if d < bd:
			bd = d
			best = c
	if best == null:
		return {}
	var to: Vector3 = best.global_position - p.global_position
	to.y = 0.0
	if to.length() < 1.2:
		return {"m": Vector2(to.x, to.z).normalized() * 0.3, "a": (to.normalized() + Vector3(0, -0.4, 0)).normalized(), "b": 2}
	var st2 := BotBrain.steer(self, p, best.global_position, 0.9)
	return {"m": st2.m, "b": int(st2.b)}


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## Your own side of the street (the spawn). The hose stays behind (it's tethered to your house).
func unstuck(p, at: Vector3) -> void:
	if held_hose.has(p.peer_id):
		_drop_hose(p.peer_id)
	respawn(p, at)
