extends "res://scripts/modes/round_mode.gd"
## HOSE DOWN: a SmuckoDome mini-game (1 vs All, best of 3). Made with the mini-game kit: docs/MINIGAMES.md.
## Brief: jobs/hose_down.md.
##
## The IT (7+ players: two ITs) stands on the flat roof of the house with a garden hose and a bucket of
## water balloons. Everyone else starts at the front gate and has to cross the yard and ring the
## DOORBELL on the porch. Water shoves you back toward the gate, keeps you flat if it catches you, and a
## full soaking sends you all the way back to the gate. The crowd wins the round when enough different
## people have rung the bell (2 with up to 5 runners, more with more); the IT wins if the clock runs out.
##
## Aiming: the stream lands wherever the IT's camera looks (the aim ray from the head, plus a gentle
## snap onto a runner within ASSIST_R), so aiming is "point the camera", like Fire Wars. The water itself
## is the Fire Wars look (Fx.Water) drawn by this mode, because the stock hose prop can't aim downwards.
## Cover blocks the stream (hedge, shed, laundry, the tipped picnic table, the patio umbrella from above,
## and any chair you carry). Balloons are lobbed and splash over cover. The trampoline launches you over
## the hedge, in plain sight of the hose.
##
## NOTE FOR THE MAINTAINER: timeout_winners() is overridden on purpose. The kit's 1-vs-All default gives the
## timeout to the crowd; here the crowd must *do* something (ring the bell) and the IT wins by holding out.
##
## What to tune: the constants below (TANK/REFILL = how long the IT can spray, HOSE_FORCE/KO_AFTER/SOAK_MAX =
## how hard water hits, BAL_* = balloons, TRAMP_VY = trampoline) and _calc_target() (rings needed).
## Labs: hd_hose (spray pushes a sprinting runner back and soaks him), hd_cover (the hedge blocks the hose, a
## balloon splashes over it), hd_ring (two rings win the round for the crowd), hd_match (a whole bot match
## ends with a winner), hd_scale (12 players: two ITs, scaled target).
## Debug (screenshots): --hd-host-it (host is IT), --hd-bots=N (N bot runners, for pictures), --hd-bot-host (a bot
## plays the host too).
## Not done / ideas: no hose hiss sound (audio.gd only reads res://audio/; "splash" stands in). Client water
## follows the server's aim at 20 Hz, so your own stream trails your camera by a ping.

const META := {
	"id": "hose_down",
	"name": "HOSE DOWN",
	"type": "1 vs All",
	"quick": true,
	"players": [2, 12],
	"author": "Claude",
	"card": {
		"goal": "Runners: cross the yard and ring the DOORBELL (enough of you, before time runs out). IT: hose them back to the gate.",
		"how": [
			"Runners: get to the porch and press {use} at the DOORBELL. Each of you only counts once; rang it already? Be a decoy.",
			"Water shoves you back and knocks you flat. Soaked through = back to the gate. Hide behind the hedge, shed and laundry, or carry a chair as a shield.",
			"IT (on the roof): hold {slap} to HOSE where you look, {grab} lobs a WATER BALLOON over cover. Watch the pressure: empty = let go to refill.",
		],
		"tip": "The trampoline is the fastest way to the porch. It is also the most visible.",
		"team": "1 vs All",
	},
	"shot_cam": "0,15,23,0,1,-5",
	"labs": ["hd_hose", "hd_cover", "hd_ring", "hd_match", "hd_scale"],
}

const Audio = preload("res://scripts/audio.gd")
const Fx = preload("res://scripts/fx.gd")
const Interp = preload("res://scripts/interp.gd")   # where bodies are drawn (physics interpolation)

# ---------------------------------------------------------------- tuning knobs
const ROUND_TIME := 50.0
const TANK := 5.0            # seconds of spray in a full tank
const REFILL := 0.8          # tank seconds back per second while not spraying
const DRY_RESUME := 0.35     # an empty tank sputters until it's back to this fraction
const STREAM_SPEED := 17.0   # horizontal speed of the water (m/s): flight time to the target
const RANGE := 30.0          # aim ray length
const ASSIST_R := 1.3        # the stream snaps onto a runner this close to where you look
const HOSE_FORCE := 2400.0   # N on a runner in the stream (toward the gate)
const HOSE_LIFT := 250.0
const SPLASH_R := 1.0        # the landing spot wets people around it too
const KO_AFTER := 0.25       # seconds in the stream before you fall over
const KO_T := 1.0
const SOAK_MAX := 1.6        # seconds of water (balloons count BAL_SOAK) before you're sent to the gate
const SOAK_DECAY := 0.2      # per second while dry
const BAL_MAX := 2
const BAL_REGEN := 5.0       # one balloon back every this many seconds
const BAL_CD := 0.6
const BAL_R := 2.2           # splash radius
const BAL_SOAK := 0.6
const BAL_KO := 0.8
const TRAMP_VY := 7.5
const RING_R := 1.6

# ---------------------------------------------------------------- the yard (x: -10..10, house at -z, gate at +z)
const HALF_X := 10.5
const GATE_Z := 14.0
const PEN_Z := 10.6          # start pen line (closed during the countdown)
const HOUSE_Z := -12.0       # front wall
const HOUSE_BACK := -20.0
const HOUSE_HALF := 8.0
const ROOF_Y := 3.6          # roof deck top
const ROOF_FRONT := -11.75   # player barrier along the roof's front edge
const BELL := Vector3(0, 0, -9.6)
const TRAMP := Vector3(0, 0, 5.5)
const TRAMP_R := 1.5
const TRAMP_TOP := 0.3
const IT_SLOTS := [[0.0], [-4.0, 4.0]]
const HEDGES := [Vector3(-7.75, 0, 1.0), Vector3(0, 0, 1.0), Vector3(7.75, 0, 1.0)]   # gaps at x = +-3.75
const HEDGE_SIZE := [Vector3(5.5, 1.9, 1.0), Vector3(5.0, 1.9, 1.0), Vector3(5.5, 1.9, 1.0)]
const SHED := Vector3(-6.5, 0, 6.0)
const UMBRELLA := Vector3(5.5, 0, 7.0)
const PICNIC := Vector3(-5.0, 0, -5.0)
const SHEETS := [Vector3(3.0, 0, -4.0), Vector3(5.1, 0, -4.0), Vector3(7.2, 0, -4.0)]
const GRILL := Vector3(4.6, 0, -8.6)
const SKY_BLUE := Color(0.55, 0.75, 0.95)
const SIDING := Color(0.78, 0.86, 0.92)
const TRIM := Color(0.95, 0.95, 0.92)
const HEDGE_GREEN := Color(0.2, 0.45, 0.2)
const BALLOON_COLS := [Color(1.0, 0.35, 0.55), Color(0.35, 0.6, 1.0), Color(1.0, 0.85, 0.25), Color(0.5, 0.9, 0.4)]

# Bot routes: [x, z, cover?] from the gate to the bell. Cover stops wait while the hose looks their way.
const LANES := [
	[[-6.5, 7.7, true], [-6.8, 2.3, true], [-3.75, 1.0, false], [-4.6, -4.2, true], [-0.7, -9.4, false]],
	[[5.5, 7.0, true], [7.6, 2.3, true], [3.75, 1.0, false], [5.0, -3.3, true], [0.7, -9.4, false]],
	[[0.0, 9.0, false], [0.0, 5.5, false], [0.0, -3.0, false], [0.0, -9.3, false]],
]

# ---------------------------------------------------------------- server state
var _hs := {}             # IT pid -> hose state (see _new_hose)
var _nozzles: Array = []  # eids
var _props: Array = []    # chairs etc. (eids)
var _pen = null           # start-pen barrier (server only)
var _soak := {}           # runner pid -> seconds of water
var _cont := {}           # runner pid -> seconds in the stream right now
var _wet_now := {}
var _prev_b := {}
var _tramp_cd := {}
var _bs := {}             # bot brains
var rang: Array = []      # who rang this round
var target := 2
var _st_t := 0.0
var _snd_t := {}
var _shot_bots: Array = []
var _bot_t_shot := 0.0
# results
var rings_by := {}
var hosed := {}
var balloon_hits := {}
var soaked_n := {}
var bounces := {}
var _tot_rings := 0
var _tot_soaks := 0
var _side_wins := {"crowd": 0, "it": 0}

# ---------------------------------------------------------------- client state
var _cl := {}
var _waters := {}         # IT pid -> Fx.Water
var _reticle: MeshInstance3D = null
var _cam_round := -1
var _cl_tgt := {}         # IT pid -> smoothed target


func _init() -> void:
	super._init()
	round_time = ROUND_TIME
	cam_dist = 9.0
	cam_pitch = -26.0
	spawn_center = Vector3(0, 1.0, 12.0)
	kill_y = -6.0


# ================================================================== the level (every peer)

func build_static() -> void:
	wall_in(Vector3(-HALF_X, -3, HOUSE_BACK - 1), Vector3(HALF_X, 0, GATE_Z + 1))   # hard walls: nobody leaves the map (playtest 2026-11-28)
	Build.box(self, Vector3(HALF_X * 2, 1, GATE_Z - HOUSE_BACK + 2), Vector3(0, -0.5, (GATE_Z + HOUSE_BACK) * 0.5), GRASS)
	Build.surround(self, Vector3(0, 0, -3.0), Vector2(HALF_X, 17.0), 11, "swe")
	_build_house()
	_build_fences()
	_build_cover()
	# The bell, its mat and the start pen.
	Build.box(self, Vector3(2.6, 0.04, 1.6), BELL + Vector3(0, 0.02, 0.3), Color(0.75, 0.2, 0.18), Vector3.ZERO, false)
	Build.cyl(self, 0.08, 1.2, BELL + Vector3(0, 0.6, 0), TRIM)
	Build.box(self, Vector3(0.3, 0.32, 0.18), BELL + Vector3(0, 1.3, 0), Color(0.95, 0.8, 0.2), Vector3.ZERO, false)
	Build.cyl(self, 0.07, 0.06, BELL + Vector3(0, 1.3, 0.1), Color(1.0, 0.95, 0.6), Vector3(90, 0, 0), false)
	Build.label(self, "DOORBELL", BELL + Vector3(0, 2.3, 0), 80, Color(1.0, 0.9, 0.3))
	Build.paint(self, "RING ME", BELL + Vector3(0, 0.05, 0.6), 64, WHITE)
	Build.paint(self, "START", Vector3(0, 0.0, 12.3), 110, WHITE)
	Build.board(self, "FRONT GATE", Vector3(-3.0, 0, GATE_Z - 0.4), 0.0, 40)
	Build.hint(self, "TRAMPOLINE", TRAMP + Vector3(0, 1.4, 0), 34)
	Build.hint(self, "HOSE REEL", Vector3(0, ROOF_Y + 1.4, -15.5), 30)


func _build_house() -> void:
	var cz := (HOUSE_Z + HOUSE_BACK) * 0.5
	var depth := HOUSE_Z - HOUSE_BACK
	Build.box(self, Vector3(HOUSE_HALF * 2, ROOF_Y - 0.2, depth), Vector3(0, (ROOF_Y - 0.2) * 0.5, cz), SIDING)
	Build.box(self, Vector3(HOUSE_HALF * 2 + 0.4, 0.2, depth + 0.4), Vector3(0, ROOF_Y - 0.1, cz), Color(0.55, 0.55, 0.58))
	# Front: door, windows, trim, porch.
	Build.box(self, Vector3(1.3, 2.3, 0.1), Vector3(0, 1.15 + 0.2, HOUSE_Z + 0.03), DARK_WOOD, Vector3.ZERO, false)
	Build.cyl(self, 0.06, 0.05, Vector3(0.45, 1.3, HOUSE_Z + 0.1), Color(0.95, 0.8, 0.3), Vector3(90, 0, 0), false)
	for wx in [-5.5, -2.8, 2.8, 5.5]:
		Build.box(self, Vector3(1.4, 1.1, 0.08), Vector3(wx, 1.8, HOUSE_Z + 0.03), SKY_BLUE, Vector3.ZERO, false)
		Build.box(self, Vector3(1.6, 0.12, 0.14), Vector3(wx, 1.2, HOUSE_Z + 0.06), TRIM, Vector3.ZERO, false)
	Build.box(self, Vector3(6.0, 0.2, 2.2), Vector3(0, 0.1, HOUSE_Z + 1.1), Color(0.62, 0.6, 0.58))
	for sx in [-2.2, 2.2]:
		var pl := Vector3(sx * 1.2, 0.2, HOUSE_Z + 1.6)
		if Build.model(self, "suburban/planter", pl, Vector3(1.0, 0, 0)) == null and not Net.dedicated:
			Build.box(self, Vector3(1.0, 0.5, 0.5), pl + Vector3(0, 0.25, 0), DARK_WOOD, Vector3.ZERO, false)
		Build.collider(self, Vector3(1.0, 0.6, 0.5), pl + Vector3(0, 0.3, 0))
	# Roof: railing (looks only), the reel, a chimney, and player-only walls so the IT stays up and runners stay down.
	for i in 17:
		Build.box(self, Vector3(0.08, 0.9, 0.08), Vector3(-HOUSE_HALF + i, ROOF_Y + 0.45, HOUSE_Z + 0.05), TRIM, Vector3.ZERO, false)
	Build.box(self, Vector3(HOUSE_HALF * 2, 0.08, 0.12), Vector3(0, ROOF_Y + 0.9, HOUSE_Z + 0.05), TRIM, Vector3.ZERO, false)
	Build.cyl(self, 0.45, 0.25, Vector3(0, ROOF_Y + 0.5, -15.5), Color(0.75, 0.2, 0.15), Vector3(0, 0, 90), false)
	Build.box(self, Vector3(0.8, 0.7, 0.2), Vector3(0, ROOF_Y + 0.35, -15.5), Color(0.4, 0.4, 0.42), Vector3.ZERO, false)
	Build.box(self, Vector3(1.0, 1.6, 1.0), Vector3(5.5, ROOF_Y + 0.8, -18.0), Color(0.62, 0.3, 0.25))
	Build.barrier(self, Vector3(HOUSE_HALF * 2 + 0.6, 4.0, 0.3), Vector3(0, ROOF_Y + 1.5, ROOF_FRONT))
	Build.barrier(self, Vector3(HOUSE_HALF * 2 + 0.6, 4.0, 0.3), Vector3(0, ROOF_Y + 1.5, HOUSE_BACK - 0.1))
	for sx in [-1.0, 1.0]:
		Build.barrier(self, Vector3(0.3, 4.0, -(HOUSE_BACK - ROOF_FRONT)), Vector3(sx * (HOUSE_HALF + 0.15), ROOF_Y + 1.5, (HOUSE_BACK + ROOF_FRONT) * 0.5))


func _build_fences() -> void:
	var zl := GATE_Z - HOUSE_Z
	for sx in [-1.0, 1.0]:
		Build.fence_wall(self, Vector3(0.2, 1.2, zl), Vector3(sx * HALF_X, 0.6, (GATE_Z + HOUSE_Z) * 0.5))
		Build.fence_wall(self, Vector3(HALF_X - HOUSE_HALF, 1.2, 0.2), Vector3(sx * (HALF_X + HOUSE_HALF) * 0.5, 0.6, HOUSE_Z))
	Build.fence_wall(self, Vector3(HALF_X * 2, 1.2, 0.2), Vector3(0, 0.6, GATE_Z))
	# Nobody climbs out (player-only walls above the fences).
	for sx in [-1.0, 1.0]:
		Build.barrier(self, Vector3(0.3, 4.0, zl), Vector3(sx * HALF_X, 2.6, (GATE_Z + HOUSE_Z) * 0.5))
	Build.barrier(self, Vector3(HALF_X * 2, 4.0, 0.3), Vector3(0, 2.6, GATE_Z))


func _deco(name: String, pos: Vector3, fit: Vector3, yaw := 0.0, fallback := Color(0, 0, 0, 0), stretch := false) -> void:
	if Build.model(self, name, pos, fit, yaw, stretch) == null and not Net.dedicated and fallback.a > 0.0:
		Build.box(self, fit, pos + Vector3(0, fit.y * 0.5, 0), fallback, Vector3.ZERO, false)


func _build_cover() -> void:
	# Tall privacy hedge with two gaps.
	for i in HEDGES.size():
		var s: Vector3 = HEDGE_SIZE[i]
		var c: Vector3 = HEDGES[i]
		Build.collider(self, s, c + Vector3(0, s.y * 0.5, 0))
		_deco("platformer/hedge", c, s, 0.0, HEDGE_GREEN, true)
	# Garden shed.
	Build.box(self, Vector3(2.6, 2.3, 2.2), SHED + Vector3(0, 1.15, 0), WOOD)
	Build.box(self, Vector3(2.9, 0.15, 2.5), SHED + Vector3(0, 2.38, 0), DARK_WOOD)
	Build.box(self, Vector3(0.9, 1.8, 0.06), SHED + Vector3(0.5, 0.9, 1.12), DARK_WOOD, Vector3.ZERO, false)
	# Patio umbrella over a table: shade from above.
	Build.cyl(self, 0.05, 2.3, UMBRELLA + Vector3(0, 1.15, 0), TRIM, Vector3.ZERO, false)
	Build.cyl(self, 1.7, 0.12, UMBRELLA + Vector3(0, 2.35, 0), Color(0.9, 0.3, 0.25))
	Build.cyl(self, 0.6, 0.06, UMBRELLA + Vector3(0, 0.75, 0), WHITE)
	Build.collider(self, Vector3(1.0, 0.75, 1.0), UMBRELLA + Vector3(0, 0.375, 0))
	for k in 3:
		var a := TAU * k / 3.0
		_deco("furniture/chair", UMBRELLA + Vector3(cos(a), 0, sin(a)) * 1.1, Vector3(0.5, 0, 0), rad_to_deg(-a) - 90.0)
	# Picnic table tipped on its side (a wooden wall), benches lying around.
	Build.box(self, Vector3(2.2, 1.4, 0.15), PICNIC + Vector3(0, 0.75, 0), WOOD, Vector3(0, 0, 0))
	Build.box(self, Vector3(0.1, 0.12, 0.8), PICNIC + Vector3(-0.8, 1.2, -0.45), DARK_WOOD, Vector3.ZERO, false)
	Build.box(self, Vector3(0.1, 0.12, 0.8), PICNIC + Vector3(0.8, 1.2, -0.45), DARK_WOOD, Vector3.ZERO, false)
	Build.box(self, Vector3(2.0, 0.4, 0.35), PICNIC + Vector3(0.3, 0.2, -1.2), WOOD, Vector3(0, 15, 0))
	# Laundry line with sheets.
	for px in [1.8, 8.4]:
		Build.cyl(self, 0.06, 2.2, Vector3(px, 1.1, -4.0), TRIM)
	Build.box(self, Vector3(6.6, 0.03, 0.03), Vector3(5.1, 2.15, -4.0), WHITE, Vector3.ZERO, false)
	var sheet_cols := [WHITE, Color(0.7, 0.85, 1.0), Color(1.0, 0.75, 0.8)]
	for i in SHEETS.size():
		Build.box(self, Vector3(1.8, 1.55, 0.05), SHEETS[i] + Vector3(0, 1.35, 0), sheet_cols[i])
	# Grill near the porch (small last-second cover), kiddie stuff.
	Build.box(self, Vector3(0.9, 1.1, 0.6), GRILL + Vector3(0, 0.55, 0), Color(0.15, 0.15, 0.17))
	Build.cyl(self, 0.5, 0.1, GRILL + Vector3(0, 1.15, 0), Color(0.25, 0.25, 0.27), Vector3.ZERO, false)
	_deco("furniture/loungeChair", Vector3(-7.5, 0, -8.0), Vector3(0.8, 0, 0), 160.0)
	_deco("nature/plant_bushLarge", Vector3(-8.8, 0, -1.5), Vector3(0, 1.2, 0))
	_deco("nature/flower_redA", Vector3(-2.0, 0, -10.6), Vector3(0, 0.5, 0))
	_deco("nature/flower_yellowA", Vector3(2.0, 0, -10.6), Vector3(0, 0.5, 0))
	_deco("suburban/path-stones-long", Vector3(0, 0.01, 7.5), Vector3(1.2, 0, 0))
	# Trampoline (low, so you can run straight onto it).
	Build.cyl(self, TRAMP_R, TRAMP_TOP, TRAMP + Vector3(0, TRAMP_TOP * 0.5, 0), Color(0.3, 0.32, 0.36))
	Build.cyl(self, TRAMP_R - 0.15, 0.03, TRAMP + Vector3(0, TRAMP_TOP + 0.01, 0), Color(0.12, 0.14, 0.2), Vector3.ZERO, false)


# ================================================================== helpers

func _player(pid: int):
	var p = game.players_by_peer.get(pid)
	return p if p != null and is_instance_valid(p) else null


func _nm(pid: int) -> String:
	var p = _player(pid)
	return str(p.pname) if p != null else pname_of(pid)


func _present_its() -> Array:
	return _its.filter(func(x): return _player(x) != null)


func _runners() -> Array:
	var out: Array = []
	for p in players():
		if not is_it(p.peer_id):
			out.append(p)
	return out


func _flat(a: Vector3, b: Vector3) -> float:
	return Vector2(a.x - b.x, a.z - b.z).length()


func _fx_all(method: String, args: Array) -> void:
	if not Net.dedicated:
		callv(method, args)
	for pid in Net.players.keys():
		if pid != 1:
			callv("rpc_id", [pid, method] + args)


func _sound(event: String, pos: Vector3, size := 1.0, pitch := 1.0) -> void:
	_fx_all("_c_sound", [event, pos, size, pitch])


func _arg(name: String) -> String:
	for a in OS.get_cmdline_user_args():
		if a == "--" + name:
			return "1"
		if a.begins_with("--" + name + "="):
			return a.substr(name.length() + 3)
	return ""


func _gate_spot(i: int) -> Vector3:
	return Vector3(-7.0 + (i % 8) * 2.0, 1.0, 12.0 + float(i / 8 % 2) * 1.1)


## The water's path from nozzle n to target t: lands on t after a flight time set by STREAM_SPEED, then
## keeps going a little (so a dodged stream still reaches the ground). Same on server and clients.
static func arc_points(n: Vector3, t: Vector3) -> Array:
	var d := t - n
	var tt := clampf(Vector2(d.x, d.z).length() / STREAM_SPEED + 0.05, 0.12, 1.8)
	var v := d / tt + Vector3.UP * 4.9 * tt
	var out: Array = []
	for i in range(1, 21):
		var s := tt * i / 16.0
		out.append(n + v * s + Vector3.DOWN * 4.9 * s * s)
	return out


static func arc_vel(n: Vector3, t: Vector3) -> Vector3:
	var d := t - n
	var tt := clampf(Vector2(d.x, d.z).length() / STREAM_SPEED + 0.05, 0.12, 1.8)
	return d / tt + Vector3.UP * 4.9 * tt


## Where the IT's camera looks: the aim ray from the head (the orbit camera looks through it).
func _aim_target(p, a: Vector3, assist := true) -> Vector3:
	var head: Vector3 = p.global_position + Vector3.UP * 0.9
	if a.length() < 0.1:
		a = Vector3(0, -0.4, 1)
	var rq := PhysicsRayQueryParameters3D.create(head, head + a.normalized() * RANGE)
	rq.collision_mask = 1
	var ex: Array = []
	for pid in _its:
		var q = _player(pid)
		if q != null:
			ex.append(q.get_rid())
	rq.exclude = ex
	var hit: Dictionary = p.get_world_3d().direct_space_state.intersect_ray(rq)
	var t: Vector3 = hit["position"] if not hit.is_empty() else head + a.normalized() * RANGE
	if assist:
		var best = null
		var bd := ASSIST_R
		for r in _runners():
			var d: float = (r.global_position - t).length()
			if d < bd:
				bd = d
				best = r
		if best != null:
			t = best.global_position
	return t


## Names for announcements and results (bots aren't in Net.players).
func _names(ids: Array) -> String:
	var n: Array = []
	for pid in ids:
		n.append(_nm(pid))
	return ", ".join(PackedStringArray(n))


func _push_dir(v: Vector3) -> Vector3:
	var f := Vector3(v.x, 0, v.z)
	f = f.normalized() if f.length() > 0.01 else Vector3.BACK
	return (f * 0.5 + Vector3.BACK).normalized()   # mostly toward the gate (+z)


# ================================================================== round machine hooks

func server_start() -> void:
	match Net.lab:
		"hd_hose", "hd_cover": _lab_bots(1)
		"hd_ring": _lab_bots(2)
		"hd_match": _lab_bots(3)
		"hd_scale": _lab_bots(11)
	_pen = Build.barrier(self, Vector3(HALF_X * 2, 4.0, 0.3), Vector3(0, 2.0, PEN_Z))
	super.server_start()
	var n := int(_arg("hd-bots"))
	for k in n:
		var pid := 950 + k
		game.spawn("player", _gate_spot(k + 1), {"peer": pid, "name": "Kid%d" % (k + 1), "color": Color.from_hsv(k * 0.27, 0.6, 0.9)})
		_shot_bots.append(pid)


func _lab_bots(n: int) -> void:
	for k in n:
		var pid := 900 + k
		game.spawn("player", _gate_spot(k + 1), {"peer": pid, "name": "Bot" + "ABCDEFGHIJK"[k], "color": Color.from_hsv(k * 0.27, 0.6, 0.9)})
		_bots.append(pid)


func _pick_its() -> void:
	if Net.lab in ["hd_hose", "hd_cover", "hd_ring"]:
		_its = [900]
		return
	super._pick_its()
	if _arg("hd-host-it") != "" and _player(1) != null:
		_its = [1] if _its.size() < 2 else [1, _its.filter(func(x): return x != 1)[0]]


func timeout_winners() -> Array:
	return _present_its()   # deliberate: the IT wins on the clock (see the header)


func round_spawn(pid: int, i: int) -> Vector3:
	var k := _its.find(pid)
	if k >= 0:
		var slots: Array = IT_SLOTS[mini(_its.size(), 2) - 1]
		return Vector3(slots[mini(k, slots.size() - 1)], ROOF_Y + 1.0, -13.0)
	return _gate_spot(i)


func spawn_point(pid: int, idx: int) -> Vector3:
	return round_spawn(pid, idx)


func on_player_spawned(p) -> void:
	respawn(p, round_spawn(p.peer_id, players().size()))


func on_player_fell(p) -> void:
	respawn(p, round_spawn(p.peer_id, randi() % 8))


func setup_round(_n: int) -> void:
	for id in _props:
		game.despawn(id)
	_props.clear()
	_soak.clear()
	_cont.clear()
	_bs.clear()
	_tramp_cd.clear()
	rang.clear()
	_setup_its()
	# Shields: patio chairs and a big box by the gate.
	for k in 3:
		var pr = game.spawn("prop", Vector3(-4.0 + k * 4.0, 0.6, 9.6), {"name": "Patio chair", "parts": [
			{"shape": "box", "size": Vector3(0.6, 0.9, 0.6), "color": WHITE}],
			"mass": 5.0, "fragility": 0.0, "model": "furniture/chair"})
		_props.append(pr.eid)
	var bx = game.spawn("prop", Vector3(8.5, 0.5, 10.5), {"name": "Big box", "parts": [
		{"shape": "box", "size": Vector3(1.0, 1.0, 1.0), "color": Color(0.75, 0.6, 0.4)}],
		"mass": 4.0, "fragility": 0.0, "model": "furniture/cardboardBoxClosed"})
	_props.append(bx.eid)


func _setup_its() -> void:
	for id in _nozzles:
		game.despawn(id)
	_nozzles.clear()
	_hs.clear()
	var slots: Array = IT_SLOTS[clampi(_its.size(), 1, 2) - 1]
	for k in _its.size():
		var pid: int = _its[k]
		var sx: float = slots[mini(k, slots.size() - 1)]
		var anchor := Vector3(sx, ROOF_Y + 0.5, -15.5)
		var noz = game.spawn("prop", Vector3(sx, ROOF_Y + 1.0, -12.5), {"name": "", "parts": [
			{"shape": "cyl", "radius": 0.07, "height": 0.5, "rot": Vector3(90, 0, 0), "color": Color(0.2, 0.55, 0.25)},
			{"shape": "cyl", "radius": 0.05, "height": 0.18, "rot": Vector3(90, 0, 0), "offset": Vector3(0, 0, -0.32), "color": Color(0.85, 0.7, 0.3)}],
			"mass": 2.0, "fragility": 0.0, "nograb": true, "anchor": anchor})
		noz.freeze_mode = RigidBody3D.FREEZE_MODE_KINEMATIC
		noz.freeze = true
		noz.collision_layer = 0
		noz.collision_mask = 0
		_nozzles.append(noz.eid)
		_hs[pid] = {"noz": noz, "tank": TANK, "dry": false, "bal": BAL_MAX, "bal_t": 0.0, "cd": 0.0, "prev": 0,
			"pressed": 0, "on": false, "tgt": Vector3(sx, 0, 0), "end": Vector3(sx, 0, 0), "raw": {}, "slot": sx}
	_calc_target()


## round_mode: someone left mid-round; the target was sized for the old head count.
func recompute_target() -> void:
	_calc_target()


func _calc_target() -> void:
	var crowd := everyone().size() - _present_its().size()
	target = 1 if crowd <= 1 else maxi(2, ceili(crowd * 0.4))


## Round 1 is set up before anyone has spawned (outside labs): pick the IT once people are here.
func _ensure_its() -> void:
	if phase == "done" or phase == "post":
		return
	if _its.is_empty() and everyone().size() >= 2:
		_pick_its()
		_setup_its()
		var i := 0
		for p in players():
			respawn(p, round_spawn(p.peer_id, i) + Vector3.UP * 0.3)
			i += 1
		game.announce("ON THE ROOF: " + _names(_its), true)
	elif phase == "play" and not _its.is_empty() and _present_its().is_empty() and not Net.lab.begins_with("hd_"):
		end_round(crowd_ids())   # the IT left


func server_tick(dt: float) -> void:
	_ensure_its()
	if phase == "countdown":
		_calc_target()
	if _pen != null:
		_pen.collision_layer = 2 if phase == "countdown" else 0
	super.server_tick(dt)
	_st_t -= dt
	if _st_t <= 0.0:
		_st_t = 0.05
		_broadcast_state()


func _drive_bots(dt: float) -> void:
	super._drive_bots(dt)
	if phase == "done":
		return
	_bot_t_shot += dt
	for pid in _shot_bots:
		game.inputs[pid] = bot_input(pid, _bot_t_shot)
	if not _shot_bots.is_empty() and _arg("hd-bot-host") != "":
		game.inputs[1] = bot_input(1, _bot_t_shot)
	_lab_drive(dt)
	_it_inputs()


## The IT's buttons belong to the hose: remember them, then hand the engine an input without grab, slap
## or use (no grabbing the other IT, no slaps). Moving and aiming stay.
func _it_inputs() -> void:
	for pid in _hs:
		var s: Dictionary = _hs[pid]
		var p = _player(pid)
		if p == null:
			continue
		var inp: Dictionary = game.inputs.get(pid, {})
		if not inp.get("hd", false):
			s["raw"] = inp
		var raw: Dictionary = s["raw"]
		var b: int = int(raw.get("b", 0))
		s["pressed"] = int(s["pressed"]) | (b & ~int(s["prev"]))
		s["prev"] = b
		var out := raw.duplicate()
		out["b"] = b & ~(2 | 4 | 8)
		out["hd"] = true
		game.inputs[pid] = out
		p.slap_cd = maxf(p.slap_cd, 0.2)


func end_round(winners: Array) -> void:
	if phase != "play":
		return
	var it_won := not winners.is_empty() and is_it(winners[0])
	_side_wins["it" if it_won else "crowd"] += 1
	if Net.lab == "smoke":
		_smoke["rings"] = _tot_rings
		_smoke["soaks"] = _tot_soaks
	super.end_round(winners)
	_lab_round_end(winners, it_won)


# ================================================================== the game (server)

func round_tick(dt: float) -> void:
	_wet_now.clear()
	for pid in _hs:
		_tick_it(pid, dt)
	# Dry off.
	for r in _runners():
		var pid: int = r.peer_id
		if not _wet_now.has(pid):
			_cont[pid] = 0.0
			_soak[pid] = maxf(0.0, float(_soak.get(pid, 0.0)) - SOAK_DECAY * dt)
	for r in _runners():
		_tick_runner(r, dt)
	_lab_measure(dt)


func _tick_it(pid: int, dt: float) -> void:
	var s: Dictionary = _hs[pid]
	var p = _player(pid)
	var noz = s["noz"]
	if p == null or noz == null or not is_instance_valid(noz):
		return
	var raw: Dictionary = s["raw"]
	var b: int = int(raw.get("b", 0))
	var pressed: int = int(s["pressed"])
	s["pressed"] = 0
	var a: Vector3 = raw.get("a", p.aim)
	var tgt := _aim_target(p, a)
	s["tgt"] = tgt
	# Nozzle in front of the IT, pointing at the target.
	var flat := Vector3(tgt.x - p.global_position.x, 0, tgt.z - p.global_position.z)
	flat = flat.normalized() if flat.length() > 0.1 else Vector3.BACK
	p.facing = flat
	var npos: Vector3 = p.global_position + flat * 0.55 + Vector3.UP * 0.15
	noz.global_transform = Transform3D(Basis.looking_at(flat, Vector3.UP), npos)
	# Pressure.
	var want: bool = (b & 4) != 0
	if want and not s["dry"] and s["tank"] > 0.0:
		s["on"] = true
		s["tank"] = float(s["tank"]) - dt
		if s["tank"] <= 0.0:
			s["tank"] = 0.0
			s["dry"] = true
			_sound("steam", npos, 0.5, 1.6)
	else:
		s["on"] = false
		s["tank"] = minf(TANK, float(s["tank"]) + REFILL * dt)
		if s["dry"] and s["tank"] >= TANK * DRY_RESUME:
			s["dry"] = false
	s["end"] = tgt
	if s["on"]:
		_spray(pid, p, noz, npos, tgt, dt)
	# Balloons.
	s["cd"] = maxf(0.0, float(s["cd"]) - dt)
	if int(s["bal"]) < BAL_MAX:
		s["bal_t"] = float(s["bal_t"]) + dt
		if s["bal_t"] >= BAL_REGEN:
			s["bal_t"] = 0.0
			s["bal"] = int(s["bal"]) + 1
	if (pressed & 2) and int(s["bal"]) > 0 and s["cd"] <= 0.0:
		s["bal"] = int(s["bal"]) - 1
		s["cd"] = BAL_CD
		_throw_balloon(pid, p, npos + Vector3.UP * 0.3, _aim_target(p, a, false))


func _spray(pid: int, p, noz, npos: Vector3, tgt: Vector3, dt: float) -> void:
	var pts := arc_points(npos, tgt)
	var v := arc_vel(npos, tgt)
	var space: PhysicsDirectSpaceState3D = p.get_world_3d().direct_space_state
	var ex: Array = []
	for q in _its:
		var qp = _player(q)
		if qp != null:
			ex.append(qp.get_rid())
	var prev := npos
	var hit_pos: Vector3 = pts[pts.size() - 1]
	var hit_c = null
	for q in pts:
		var rq := PhysicsRayQueryParameters3D.create(prev, q)
		rq.collision_mask = 1
		rq.exclude = ex
		var hit: Dictionary = space.intersect_ray(rq)
		if not hit.is_empty():
			hit_pos = hit["position"]
			hit_c = hit["collider"]
			break
		prev = q
	_hs[pid]["end"] = hit_pos
	var seen := {}
	if hit_c != null and hit_c is RigidBody3D:
		seen[hit_c] = true
		if hit_c.has_meta("is_player"):
			_wet(hit_c, v, dt, 1.0, pid)
		elif not hit_c.freeze:
			hit_c.apply_central_force(_push_dir(v) * minf(hit_c.mass, 20.0) * 30.0)
	# Splash around the landing spot (not through walls: only people out in the open near it).
	var sq := PhysicsShapeQueryParameters3D.new()
	var sh := SphereShape3D.new()
	sh.radius = SPLASH_R
	sq.shape = sh
	sq.transform = Transform3D(Basis(), hit_pos)
	sq.exclude = ex
	for r in space.intersect_shape(sq, 8):
		var c = r["collider"]
		if seen.has(c) or not (c is RigidBody3D) or not c.has_meta("is_player"):
			continue
		seen[c] = true
		var lq := PhysicsRayQueryParameters3D.create(hit_pos - v.normalized() * 0.25, c.global_position)
		lq.collision_mask = 1
		lq.exclude = ex + [c.get_rid()]
		if not space.intersect_ray(lq).is_empty():
			continue   # the splash doesn't go through the hedge
		_wet(c, v, dt, 0.6, pid)
	var now := Time.get_ticks_msec() / 1000.0
	if now - float(_snd_t.get(pid, 0.0)) > 0.45:
		_snd_t[pid] = now
		_sound("splash", hit_pos, 0.5, randf_range(1.1, 1.4))


func _wet(c, v: Vector3, dt: float, f: float, by: int) -> void:
	var pid: int = c.peer_id
	if is_it(pid) or c.vehicle != null or c.global_position.z > PEN_Z:
		return   # (the start pen behind the gate line is safe)
	var push := _push_dir(v)
	var hv: Vector3 = c.linear_velocity
	if hv.dot(push) < 9.0:
		c.apply_central_force(push * HOSE_FORCE * f + Vector3.UP * HOSE_LIFT * f)
	_wet_now[pid] = true
	_cont[pid] = float(_cont.get(pid, 0.0)) + dt * f
	_soak[pid] = float(_soak.get(pid, 0.0)) + dt * f
	if _cont[pid] >= KO_AFTER and c.knocked <= 0.0:
		c.knock(KO_T)
		_cont[pid] = 0.0
		hosed[by] = hosed.get(by, 0) + 1
	if _soak[pid] >= SOAK_MAX:
		_to_gate(c, by)


func _to_gate(c, by: int) -> void:
	var pid: int = c.peer_id
	_soak[pid] = 0.0
	_cont[pid] = 0.0
	soaked_n[pid] = soaked_n.get(pid, 0) + 1
	_tot_soaks += 1
	game.fx("splash", c.global_position + Vector3.UP * 0.5, 1.4)
	_sound("oof", c.global_position, 1.0, 1.0)
	c.knock(0.05)
	respawn(c, _gate_spot(randi() % 16) + Vector3.UP * 0.3)
	game.announce("%s got SOAKED by %s! Back to the gate." % [_nm(pid), _nm(by)], false)
	if _bs.has(pid):
		_bs[pid]["wp"] = 0
	lab_m["soaked"] = int(lab_m.get("soaked", 0)) + 1


func _throw_balloon(pid: int, p, from: Vector3, tgt: Vector3) -> void:
	var d := tgt - from
	var fl := Vector2(d.x, d.z).length()
	var tt := 0.9 + fl / 22.0
	var vel := d / tt + Vector3.UP * 4.9 * tt
	var b = game.spawn("prop", from, {"name": "", "parts": [
		{"shape": "sphere", "radius": 0.2, "color": BALLOON_COLS[randi() % BALLOON_COLS.size()]}],
		"mass": 0.8, "fragility": 0.0, "splat": true, "splat_fx": "splash", "nograb": true, "life": 6.0, "vel": vel})
	b.set_meta("balloon", pid)
	b.add_collision_exception_with(p)
	_sound("grab", from, 0.6, 1.4)
	lab_m["balloons"] = int(lab_m.get("balloons", 0)) + 1


func on_splat(prop, _body) -> void:
	if not prop.has_meta("balloon"):
		return
	var by: int = prop.get_meta("balloon")
	var pos: Vector3 = prop.global_position
	game.fx("splash", pos, 1.3)
	var hit := false
	for r in _runners():
		var d: float = (r.global_position - pos).length()
		if d > BAL_R or r.vehicle != null or r.global_position.z > PEN_Z:
			continue
		var away: Vector3 = r.global_position - pos
		away.y = 0.0
		var push: Vector3 = (away.normalized() * 0.4 + Vector3.BACK).normalized() if away.length() > 0.05 else Vector3.BACK
		r.apply_central_impulse((push * 4.5 + Vector3.UP * 2.5) * r.mass)
		r.knock(BAL_KO)
		var pid: int = r.peer_id
		_soak[pid] = float(_soak.get(pid, 0.0)) + BAL_SOAK
		_wet_now[pid] = true
		hit = true
		lab_m["balloon_knocked"] = true
		if _soak[pid] >= SOAK_MAX:
			_to_gate(r, by)
	if hit:
		balloon_hits[by] = balloon_hits.get(by, 0) + 1


func _tick_runner(r, dt: float) -> void:
	var pid: int = r.peer_id
	var b: int = int(game.inputs.get(pid, {}).get("b", 0))
	var pressed: int = b & ~int(_prev_b.get(pid, 0))
	_prev_b[pid] = b
	var pos: Vector3 = r.global_position
	# Trampoline.
	_tramp_cd[pid] = maxf(0.0, float(_tramp_cd.get(pid, 0.0)) - dt)
	var feet := pos.y - 0.85
	if _flat(pos, TRAMP) < TRAMP_R - 0.1 and feet > TRAMP_TOP - 0.2 and feet < TRAMP_TOP + 0.35 \
			and r.linear_velocity.y < 1.5 and _tramp_cd[pid] <= 0.0 and r.vehicle == null:
		r.linear_velocity = Vector3(r.linear_velocity.x * 1.1, TRAMP_VY, r.linear_velocity.z * 1.1)
		_tramp_cd[pid] = 0.6
		bounces[pid] = bounces.get(pid, 0) + 1
		_sound("jump", pos, 1.0, 0.7)
	# Doorbell.
	if (pressed & 8) and _flat(pos, BELL) < RING_R and pos.y < 2.6 and r.knocked <= 0.0:
		if rang.has(pid):
			return
		rang.append(pid)
		rings_by[pid] = rings_by.get(pid, 0) + 1
		_tot_rings += 1
		add_points(pid, 1)
		_sound("jingle", BELL + Vector3.UP * 1.3, 1.5, 1.0)
		game.announce("DING DONG! %s rang the doorbell (%d/%d)" % [_nm(pid), rang.size(), target], true)
		respawn(r, _gate_spot(randi() % 16) + Vector3.UP * 0.3)
		if _bs.has(pid):
			_bs[pid]["wp"] = 0
		if rang.size() >= target:
			end_round(crowd_ids())


func round_lines() -> Array:
	var out: Array = ["DOORBELL: %d / %d rings" % [rang.size(), target]]
	if not rang.is_empty():
		var n: Array = []
		for pid in rang:
			n.append(_nm(pid))
		out.append("Rang: " + ", ".join(PackedStringArray(n)))
	return out


func extra_results() -> Array:
	var lines: Array = []
	lines.append("Rounds: runners %d, roof %d" % [_side_wins["crowd"], _side_wins["it"]])
	award(lines, rings_by, "Ding dong: %s (rang the bell %d times)")
	award(lines, hosed, "Fire hydrant: %s (hosed %d runners flat)")
	award(lines, balloon_hits, "Water balloon ace: %s (%d splashes)")
	award(lines, bounces, "Air time: %s (%d trampoline bounces)")
	award(lines, soaked_n, "Drowned rat: %s (soaked %d times)", "shame")
	return lines


# ================================================================== sync + client side

func _broadcast_state() -> void:
	var h := {}
	for pid in _hs:
		var s: Dictionary = _hs[pid]
		var noz = s["noz"]
		h[pid] = [noz.eid if noz != null and is_instance_valid(noz) else 0, bool(s["on"]) and phase == "play", s["tgt"], s["end"],
			snappedf(float(s["tank"]) / TANK, 0.01), int(s["bal"]), bool(s["dry"])]
	var sk := {}
	for pid in _soak:
		if _soak[pid] > 0.02:
			sk[pid] = snappedf(_soak[pid] / SOAK_MAX, 0.01)
	_fx_all("_c_state", [{"its": _its, "h": h, "s": sk, "r": rang, "n": round_n, "t": target, "ph": phase}])


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_state(d: Dictionary) -> void:
	_cl = d


@rpc("authority", "call_remote", "unreliable")
func _c_sound(event: String, pos: Vector3, size: float, pitch: float) -> void:
	Audio.at(event, pos, size, pitch)


func prompt_for(p) -> String:
	if _cl.is_empty():
		return ""
	var pid: int = p.peer_id
	var its: Array = _cl.get("its", [])
	if its.has(pid):
		var h: Array = _cl.get("h", {}).get(pid, [])
		if h.is_empty():
			return ""
		var hose: String = "{slap} let go: refill" if h[6] else "{slap} hose %d%%" % int(float(h[4]) * 100.0)
		return "=%s    {grab} balloon %d/%d" % [hose, h[5], BAL_MAX]
	if its.is_empty():
		return ""
	var soak: float = float(_cl.get("s", {}).get(pid, 0.0))
	var wet: String = ("    soaked %d%%" % int(soak * 100.0)) if soak > 0.05 else ""
	if _cl.get("r", []).has(pid):
		return wet.strip_edges()
	if _flat(p.global_position, BELL) < RING_R + 0.3:
		return "{use} RING" + wet
	return wet.strip_edges()   # the rings count is in the corner HUD


func _process(dt: float) -> void:
	if game == null or Net.dedicated or not multiplayer.has_multiplayer_peer() or _cl.is_empty():
		return
	var my_id := multiplayer.get_unique_id()
	var me = game.players_by_peer.get(my_id)
	var its: Array = _cl.get("its", [])
	# Turn the camera the right way once per round: ITs look out over the yard, runners look at the house.
	var rn: int = int(_cl.get("n", 0))
	if rn != _cam_round and game.rig != null and me != null and is_instance_valid(me) and not its.is_empty():
		_cam_round = rn
		if its.has(my_id):
			game.rig.yaw = PI
			game.rig.pitch = -24.0
			if game.hud != null:
				game.hud.announce("You're on the ROOF. Hold %s to hose them!" % game.hud.key_of("slap"), true)
		else:
			game.rig.yaw = 0.0
			game.rig.pitch = cam_pitch
	# Water streams.
	var h: Dictionary = _cl.get("h", {})
	for pid in _waters.keys():
		if not h.has(pid):
			_waters[pid].queue_free()
			_waters.erase(pid)
	for pid in h:
		var st: Array = h[pid]
		var w = _waters.get(pid)
		if w == null:
			w = Fx.Water.new()
			add_child(w)
			_waters[pid] = w
		var on: bool = st[1]
		var noz = game.entities.get(int(st[0]))
		if noz == null or not is_instance_valid(noz):
			on = false
		if on != w._on:
			w.set_on(on)
		var tgt: Vector3 = st[2]
		var sm: Vector3 = _cl_tgt.get(pid, tgt)
		sm = sm.lerp(tgt, 1.0 - exp(-20.0 * dt)) if sm.distance_to(tgt) < 6.0 else tgt
		_cl_tgt[pid] = sm
		if not on:
			continue
		var nxf: Transform3D = Interp.drawn(noz)   # the stream leaves the nozzle where it's drawn
		var n: Vector3 = nxf.origin
		var pts := arc_points(n, sm)
		var end: Vector3 = st[3]
		var hit_i := pts.size()
		var bd := INF
		for i in pts.size():
			var d: float = (pts[i] as Vector3).distance_to(end)
			if d < bd:
				bd = d
				hit_i = i
		var v := arc_vel(n, sm)
		var up := v.y / maxf(Vector2(v.x, v.z).length(), 0.1)
		w.show_arc(nxf, pts, hit_i, end, up)
	_reticle_tick(me, its.has(my_id))


func _reticle_tick(me, is_me_it: bool) -> void:
	if _reticle == null:
		_reticle = MeshInstance3D.new()
		var tm := TorusMesh.new()
		tm.inner_radius = 0.55
		tm.outer_radius = 0.75
		_reticle.mesh = tm
		var mt := StandardMaterial3D.new()
		mt.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		mt.albedo_color = Color(0.4, 0.8, 1.0, 0.85)
		mt.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		mt.no_depth_test = true
		_reticle.material_override = mt
		_reticle.top_level = true
		add_child(_reticle)
	if not is_me_it or me == null or not is_instance_valid(me) or game.rig == null:
		_reticle.visible = false
		return
	var head: Vector3 = Interp.drawn_pos(me) + Vector3.UP * 0.9
	var rq := PhysicsRayQueryParameters3D.create(head, head + game.rig.aim() * RANGE)
	rq.collision_mask = 1
	rq.exclude = [me.get_rid()]
	var hit: Dictionary = me.get_world_3d().direct_space_state.intersect_ray(rq)
	_reticle.visible = not hit.is_empty()
	if not hit.is_empty():
		var nrm: Vector3 = hit["normal"]
		var bx := nrm.cross(Vector3.FORWARD if absf(nrm.z) < 0.9 else Vector3.RIGHT).normalized()
		_reticle.global_transform = Transform3D(Basis(bx, nrm, bx.cross(nrm)), hit["position"] + nrm * 0.05)


# ================================================================== bots

func bot_input(pid: int, t: float) -> Dictionary:
	var p = _player(pid)
	if p == null:
		return {}
	if is_it(pid):
		return _bot_it(pid, p, t)
	return _bot_runner(pid, p, t)


## IT bot: picks the runner nearest the house, leads him a little, sprays while the tank lasts, lobs a
## balloon at anyone hiding behind cover. Shuffles along the roof toward its target.
func _bot_it(pid: int, p, t: float) -> Dictionary:
	var br: Dictionary = _bs.get(pid, {})
	if not br.has("re"):   # (a runner last round has a runner brain)
		br = {"tgt": 0, "re": 0.0, "jit": Vector3.ZERO}
		_bs[pid] = br
	br["re"] = float(br["re"]) - 0.0167
	var cur = _player(int(br["tgt"]))
	if br["re"] <= 0.0 or cur == null or is_it(int(br["tgt"])):
		br["re"] = 1.4
		br["jit"] = Vector3(randf_range(-1, 1), 0, randf_range(-1, 1)) * 1.2
		var best = null
		var bd := INF
		for r in _runners():
			var d: float = r.global_position.distance_to(p.global_position) + (6.0 if r.knocked > 0.0 else 0.0) + (40.0 if r.global_position.z > PEN_Z else 0.0)
			if d < bd:
				bd = d
				best = r
		br["tgt"] = best.peer_id if best != null else 0
		cur = best
	var s: Dictionary = _hs.get(pid, {})
	if cur == null or s.is_empty():
		return {"m": Vector2.ZERO, "a": Vector3(0, -0.4, 1).normalized(), "b": 0}
	var aim_at: Vector3 = cur.global_position + cur.linear_velocity * 0.25 + (br["jit"] as Vector3)
	var head: Vector3 = p.global_position + Vector3.UP * 0.9
	var a := (aim_at - head).normalized()
	# Can the stream see him?
	var rq := PhysicsRayQueryParameters3D.create(head, cur.global_position)
	rq.collision_mask = 1
	rq.exclude = [p.get_rid(), cur.get_rid()]
	var blocked: bool = not p.get_world_3d().direct_space_state.intersect_ray(rq).is_empty()
	var b := 0
	if cur.global_position.z > PEN_Z:
		pass   # nobody out yet: save the water
	elif blocked or s["dry"]:
		if int(s["bal"]) > 0 and fmod(t + pid * 0.37, 0.5) < 0.1:
			b |= 2
	else:
		b |= 4
	var slot: float = s.get("slot", 0.0)
	var span := 7.5 if _its.size() < 2 else 3.8
	var want_x := clampf(cur.global_position.x, slot - span, slot + span)
	var mx := clampf((want_x - p.global_position.x) * 0.5, -1.0, 1.0)
	var mz := clampf((-12.6 - p.global_position.z) * 0.8, -1.0, 1.0)
	return {"m": Vector2(mx, mz), "a": a, "b": b}


## Runner bot: follows a lane of cover spots to the bell, waits behind cover while the hose looks its way,
## sidesteps when it's getting wet, mashes {use} at the bell. After ringing it keeps running as a decoy.
func _bot_runner(pid: int, p, t: float) -> Dictionary:
	var br: Dictionary = _bs.get(pid, {})
	if not br.has("lane"):   # (or an IT brain from last round)
		br = {"lane": (pid * 7 + round_n) % LANES.size(), "wp": 0, "wait": 0.0, "last": p.global_position, "stuck": 0.0, "side": 1.0 if pid % 2 == 0 else -1.0}
		_bs[pid] = br
	if phase != "play":
		return {"m": Vector2.ZERO, "a": Vector3.FORWARD, "b": 0}
	var lane: Array = LANES[int(br["lane"])]
	var wi: int = mini(int(br["wp"]), lane.size() - 1)
	var wp: Array = lane[wi]
	var goal := Vector3(wp[0], p.global_position.y, wp[1])
	var to: Vector3 = goal - p.global_position
	to.y = 0.0
	var dt := 0.0167
	var threatened := false
	for ip in _hs:
		var hs: Dictionary = _hs[ip]
		if hs["on"] and _flat(hs["tgt"], p.global_position) < 4.0:
			threatened = true
	var b := 16
	var m := Vector2.ZERO
	if to.length() < 0.8 and wi < lane.size() - 1:
		# At a waypoint: at cover, hold while the hose is pointed this way (but never forever).
		if wp[2] and threatened and float(br["wait"]) < 2.5:
			br["wait"] = float(br["wait"]) + dt
		else:
			br["wait"] = 0.0
			br["wp"] = wi + 1
	else:
		m = Vector2(to.x, to.z).normalized()
		if bool(_wet_now.get(pid, false)) or (threatened and wi > 0):
			var side := Vector2(-m.y, m.x) * float(br["side"])
			m = (m * 0.6 + side).normalized()
			if fmod(t + pid, 3.0) < 0.05:
				br["side"] = -float(br["side"])
	# Stuck on something: wiggle.
	br["stuck"] = float(br["stuck"]) + dt
	if br["stuck"] > 1.5:
		if p.global_position.distance_to(br["last"]) < 0.6 and m.length() > 0.1:
			m = Vector2(-m.y, m.x) * float(br["side"])
			b |= 1
		br["stuck"] = 0.0
		br["last"] = p.global_position
	if _flat(p.global_position, BELL) < RING_R - 0.2 and not rang.has(pid):
		b |= 8 if int(t * 6.0) % 2 == 0 else 0
		m = Vector2.ZERO
	elif rang.has(pid) and wi >= lane.size() - 1:
		br["wp"] = 0   # decoy laps
	return {"m": m, "a": Vector3(m.x, -0.2, m.y if m.length() > 0.1 else -1.0).normalized(), "b": b}


# ================================================================== labs
## --lab=hd_hose   BotA on the roof hoses the host, who sprints at the house from mid-yard. Measures how far he's
##                 shoved back, that he's knocked flat and that he's soaked back to the gate.
## --lab=hd_cover  the host stands right behind the middle hedge: the hose hits the hedge (no push), then a
##                 balloon lobbed onto the hedge splashes him anyway.
## --lab=hd_ring   the host and BotB are put on the porch and press {use}: two rings, round to the crowd.
## --lab=hd_match  4 bots (host included) play the whole match; it must end with a winner.
## --lab=hd_scale  12 players: two ITs on the roof, target scaled; bots play round 1.

var _hl_t := 0.0
var _lab_z0 := 0.0


func _lab_drive(dt: float) -> void:
	if not Net.lab.begins_with("hd_") or phase != "play":
		if Net.lab in ["hd_hose", "hd_cover", "hd_ring"]:
			game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
			for pid in _bots:
				game.inputs[pid] = {"m": Vector2.ZERO, "b": 0}
		return
	var host = _player(1)
	if host == null:
		return
	var first := _hl_t == 0.0
	_hl_t += dt
	match Net.lab:
		"hd_hose":
			if first:
				respawn(host, Vector3(0, 1.0, -4.0))
				_lab_z0 = -4.0
			game.inputs[1] = {"m": Vector2(0, -1), "b": 16}   # sprinting at the house
			game.inputs[900] = {"m": Vector2.ZERO, "a": _lab_aim(900, host.global_position), "b": 4}
		"hd_cover":
			if first:
				respawn(host, Vector3(0, 1.0, 2.0))
				_lab_z0 = 2.0
			game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
			var bb := 4 if _hl_t < 1.5 else (2 if _hl_t > 1.6 and _hl_t < 1.7 else 0)
			game.inputs[900] = {"m": Vector2.ZERO, "a": _lab_aim(900, host.global_position), "b": bb}
			if _hl_t < 1.5:
				lab_m["hose_push_m"] = host.global_position.z - _lab_z0
				lab_m["hose_soak"] = float(_soak.get(1, 0.0))
				lab_m["hose_knocked"] = bool(lab_m.get("hose_knocked", false)) or host.knocked > 0.0
		"hd_ring":
			game.inputs[900] = {"m": Vector2.ZERO, "a": Vector3(0, -0.3, 1).normalized(), "b": 0}
			if first:
				respawn(host, BELL + Vector3(0, 1.0, 1.0))
			if _hl_t > 0.5 and _hl_t < 0.6:
				game.inputs[1] = {"m": Vector2.ZERO, "b": 8}
			else:
				game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
			var bot = _player(901)
			if _hl_t > 0.8 and _hl_t < 0.85 and bot != null:
				lab_m["host_back_at_gate"] = host.global_position.z > PEN_Z - 1.0
				lab_m["rings_after_host"] = rang.size()
				respawn(bot, BELL + Vector3(0.5, 1.0, 0.8))
			game.inputs[901] = {"m": Vector2.ZERO, "b": 8 if _hl_t > 1.2 and _hl_t < 1.3 else 0}
			if _hl_t > 4.0:
				lab_m["FAIL"] = "the round never ended (rings %d)" % rang.size()
				lab_report()


func _lab_aim(pid: int, at: Vector3) -> Vector3:
	var p = _player(pid)
	if p == null:
		return Vector3.FORWARD
	return (at - (p.global_position + Vector3.UP * 0.9)).normalized()


func _lab_measure(_dt: float) -> void:
	var host = _player(1)
	match Net.lab:
		"hd_hose":
			if host == null:
				return
			if not lab_m.has("soaked"):
				lab_m["pushed_back_m"] = maxf(float(lab_m.get("pushed_back_m", 0.0)), host.global_position.z - _lab_z0)
			lab_m["knocked"] = bool(lab_m.get("knocked", false)) or host.knocked > 0.0
			if lab_m.has("soaked") and not lab_m.has("soaked_at_s"):
				lab_m["soaked_at_s"] = _hl_t
				lab_m["back_at_gate"] = host.global_position.z > PEN_Z - 1.0
			if _hl_t > 4.0:
				if float(lab_m.get("pushed_back_m", 0.0)) < 2.0 or not lab_m["knocked"] or not lab_m.has("soaked"):
					lab_m["FAIL"] = "water didn't push / knock / soak the runner"
				lab_report()
		"hd_cover":
			if _hl_t > 4.5:
				if float(lab_m.get("hose_push_m", 0.0)) > 0.8 or bool(lab_m.get("hose_knocked", false)):
					lab_m["FAIL"] = "the hedge didn't block the hose"
				elif not lab_m.get("balloon_knocked", false):
					lab_m["FAIL"] = "the balloon didn't splash over the hedge"
				lab_report()


func _lab_round_end(winners: Array, it_won: bool) -> void:
	match Net.lab:
		"hd_ring":
			lab_m["rings"] = _tot_rings
			lab_m["target"] = target
			lab_m["winner"] = "IT" if it_won else "crowd"
			lab_m["winners"] = winners.size()
			lab_m["t"] = snappedf(_hl_t, 0.01)
			if it_won or _tot_rings != 2 or int(lab_m.get("rings_after_host", 0)) != 1 or not lab_m.get("host_back_at_gate", false):
				lab_m["FAIL"] = "rings didn't count / win the round"
			lab_report()
		"hd_match":
			lab_m["r%d" % round_n] = ("IT %s" % _names(_its) if it_won else "crowd") + " (%d rings, %d soaks)" % [rang.size(), _tot_soaks]
			if round_n >= ROUNDS:
				var w := match_winners()
				lab_m["match_winners"] = _names(w)
				lab_m["runner_rounds"] = _side_wins["crowd"]
				lab_m["roof_rounds"] = _side_wins["it"]
				lab_m["rings"] = _tot_rings
				lab_m["soaks"] = _tot_soaks
				lab_m["balloons"] = int(lab_m.get("balloons", 0))
				if w.is_empty():
					lab_m["FAIL"] = "no match winner"
				lab_report()
		"hd_scale":
			lab_m["players"] = everyone().size()
			lab_m["its"] = _its.size()
			lab_m["target"] = target
			lab_m["rings"] = rang.size()
			lab_m["winner"] = "IT" if it_won else "crowd"
			lab_m["soaks"] = _tot_soaks
			if _its.size() != 2 or target < 3:
				lab_m["FAIL"] = "12 players should mean two ITs and a bigger target"
			lab_report()
