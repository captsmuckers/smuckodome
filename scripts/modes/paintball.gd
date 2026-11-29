extends "res://scripts/modes/mode.gd"
## Teams. BACKYARD PAINTBALL: Red vs Blue, best of 3 rounds.
## Everyone has a paintball marker (mode-side, no prop to hold): HOLD SLAP to fire where the camera aims.
## Shots are real arcing blobs; a soft aim assist locks onto enemies in front of you (great on a pad).
## Look up to lob over hedges. 3 hits = out: you go up on the neighbours' deck and lob water balloons
## (they wash paint off teammates and knock enemies over). Paint runs out: refill at your base bucket.
## Every round brings a different PROBLEM (sprinklers, the dog, the leaf blower, the robo-mower,
## a storm, supply drops), and halfway through a second one joins in.

const Aim = preload("res://scripts/aim.gd")
const HITS_OUT := 3
const AMMO_MAX := 30
const SHOT_SPEED := 30.0
const SHOT_G := 6.0
const FIRE_CD := 0.2
const RAPID_CD := 0.07
const ELEV_BIAS := 22.0       # camera pitch -22 (the default view) fires level
const ASSIST_DEG := 9.0
const ASSIST_RANGE := 30.0
const ROUND_TIME := 90.0
const PAUSE_TIME := 4.0
const HALF_X := 17.0
const HALF_Z := 13.0
const BASES := [Vector3(-15, 0, 0), Vector3(15, 0, 0)]
const DECK_Z := 16.0
const POOL := Vector3(0, 0, 0)
const POOL_R := 2.1
const TRAMPS := [Vector3(-5, 0, 8.5), Vector3(5, 0, 8.5)]
const TRAMP_R := 1.5
const TRAMP_TOP := 0.7
const SPRINKLERS := [Vector3(-6.5, 0, -4.5), Vector3(6.5, 0, -4.5), Vector3(-6.5, 0, 4.0), Vector3(6.5, 0, 4.0)]
const JET_LEN := 7.0
const BIG_HEAD_TIME := 15.0
const CRATE_NAMES := {"rapid": "RAPID FIRE", "mega": "MEGA BALLS", "bighead": "BIG HEAD"}
const CRATE_COLORS := {"rapid": Color(1.0, 0.8, 0.15), "mega": Color(1.0, 0.35, 0.75), "bighead": Color(0.55, 0.95, 0.4)}
const PROBLEMS := ["sprinklers", "dog", "blower", "mower", "storm", "supply"]
const PROBLEM_NAMES := {
	"sprinklers": "THE SPRINKLERS CAME ON",
	"dog": "BISCUIT THE DOG GOT OUT",
	"blower": "GARY NEXT DOOR HAS A LEAF BLOWER",
	"mower": "THE ROBO-MOWER IS ON A SCHEDULE",
	"storm": "THUNDERSTORM",
	"supply": "SUPPLY DROPS",
}
const PROBLEM_TIPS := {
	"sprinklers": "Water knocks you over and washes paint off.",
	"dog": "He steals markers. Grab him to get it back. 4 paint hits (or slaps) and he goes inside.",
	"blower": "Get behind cover when he revs up. Paint drifts too.",
	"mower": "It eats hedges. And people.",
	"storm": "Slippery grass. Stay away from the glowing rings.",
	"supply": "Crates fall from the sky. Touch one: RAPID FIRE, MEGA BALLS, or BIG HEAD (for the other team).",
}
# Cuttable hedges (props, so the mower can eat them): [center, size]
const HEDGES := [
	[Vector3(-3.2, 0, -3.5), Vector3(3.2, 1.3, 0.8)], [Vector3(3.2, 0, -3.5), Vector3(3.2, 1.3, 0.8)],
	[Vector3(-8.5, 0, 0.5), Vector3(0.8, 1.3, 3.6)], [Vector3(8.5, 0, 0.5), Vector3(0.8, 1.3, 3.6)],
	[Vector3(-11.5, 0, -6.5), Vector3(2.6, 1.2, 0.8)], [Vector3(11.5, 0, -6.5), Vector3(2.6, 1.2, 0.8)],
	[Vector3(-11.5, 0, 6.5), Vector3(2.6, 1.2, 0.8)], [Vector3(11.5, 0, 6.5), Vector3(2.6, 1.2, 0.8)],
	[Vector3(-2.5, 0, 4.5), Vector3(2.0, 1.2, 0.8)], [Vector3(2.5, 0, 4.5), Vector3(2.0, 1.2, 0.8)],
]

# ------------------------------------------------------------------ server state
var points := [0, 0]
var round_n := 0
var round_t := 0.0
var _pause := 0.5            # seconds until the next round starts (>0 = between rounds)
var _winner := -1            # match winner (-1 none yet, 2 = draw)
var _round_winner := -1
var contested := false       # both teams had players when the round started
var hits := {}               # peer -> hits taken this round
var out := {}                # peer -> true when out this round
var ammo := {}
var armed := {}              # peer -> has a marker
var power := {}              # peer -> {"kind": "rapid"|"mega", "t": secs, "n": shots}
var _cd := {}
var _wash_t := {}
var _refill := {}
var _prev_b := {}
var _dive_cd := {}
var dives := {}
var _out_t := {}             # peer -> seconds until moved to the deck
var problem_order: Array = []
var active: Array = []       # problems running this round
var _shots: Array = []       # {id, pos, vel, team, by, t, big}
var _shot_id := 1
var _hedges: Array = []      # entity per HEDGES slot (or null)
var _balloons: Array = []
var _sync_t := 0.0
var _clock := 0.0
# problem state
var _sprk_on := false
var _sprk_t := 0.0
var _sprk_phase := 0.0
var _soak := {}
var dog = null
var _dog_t := 0.0
var _dog_carry = null        # frozen marker prop riding in the dog's mouth
var _dog_victim := 0
var _dog_target := Vector3.ZERO
## Biscuit plays fair: he leaves a player he robbed alone for a while, gives up long chases, and
## 4 paint hits or slaps send him inside for the rest of the round.
const DOG_HITS := 4
const DOG_IMMUNE := 20.0      # seconds a robbed player is left alone (after they get it back)
const DOG_CHASE_MAX := 6.0    # seconds he chases one player before he loses interest
var dog_hits := 0
var _dog_immune := {}         # peer -> _clock until which Biscuit ignores them
var _dog_chase := 0           # peer he's chasing
var _dog_chase_t := 0.0
var dog_catchers := {}        # peer -> times they sent Biscuit inside (award)
var wind := Vector3.ZERO
var _wind_t := 6.0
var _wind_dir := 1.0
var _wind_warn := false
var mower = null
var _mow_lane := 0
var _mow_dir := 1.0
var _bolt_t := 4.0
var _bolts: Array = []       # [ring entity, pos, t]
var _ground: StaticBody3D = null
var _crate_t := 3.0
var _crates: Array = []
# awards
var tags := {}               # peer -> enemies hit
var outs_by := {}            # peer -> enemies knocked out
var painted := {}            # peer -> times hit (whole match)
var ff := {}                 # peer -> teammates painted
var balloon_hits := {}
var dog_victims := {}
var survived := {}           # peer -> rounds survived
var shots_fired := 0
var head_t := [0.0, 0.0]      # seconds of BIG HEAD left per team
var big_heads := 0
var big_head_hits := 0
var balloon_splats := 0
var hits_landed := 0

# ------------------------------------------------------------------ client state (every peer)
var _st := {}                # pid -> [hits, ammo, armed, power kind, out]
var _cl_wind := Vector3.ZERO
var _cl_rain := false
var _cl_sprk := -1.0
var _cl_heads := [false, false]
var _head_s := {}             # eid -> current head scale (eases in/out)
var _blobs := {}             # shot id -> [node, vel, t]
var _splats: Array = []
var _paint := {}             # eid -> [blob nodes]
var _guns := {}              # eid -> gun node
var _reticle: Label3D = null
var _lock_ring: Label3D = null
var _jets: Array = []        # per sprinkler: [MeshInstance3D...]
var _rain: CPUParticles3D = null
var _leaves: CPUParticles3D = null
var _cross: Label = null


func _init() -> void:
	title = "BACKYARD PAINTBALL"
	blurb = "Hold SLAP to fire where you aim. 3 hits = out.\nBest of 3. Every round, something goes wrong."
	cam_dist = 7.0
	cam_pitch = -22.0
	kill_y = -8.0


func spawn_data(pid: int) -> Dictionary:
	return team_spawn_data(pid)


func spawn_point(pid: int, idx: int) -> Vector3:
	var t := team_of(pid)
	var b: Vector3 = BASES[t]
	var k := idx % 6
	return b + Vector3((-1.0 if t == 0 else 1.0) * (k / 3) * 1.2, 1.3, (k % 3 - 1) * 1.8 + randf_range(-0.2, 0.2))


func _deck_point(z_sign: float) -> Vector3:
	return Vector3(randf_range(-11, 11), 3.2, z_sign * (DECK_Z + 0.3))


# ------------------------------------------------------------------ the yard (every peer)

func build_static() -> void:
	wall_in(Vector3(-HALF_X - 3, -3, -HALF_Z - 5), Vector3(HALF_X + 3, 0, HALF_Z + 5))   # hard walls: nobody leaves the map (playtest 2026-11-28)
	_ground = Build.box(self, Vector3(HALF_X * 2 + 6, 1, HALF_Z * 2 + 10), Vector3(0, -0.5, 0), GRASS) as StaticBody3D
	_ground.physics_material_override = PhysicsMaterial.new()
	# Mowed stripes (visual)
	for i in 9:
		Build.box(self, Vector3(HALF_X * 2, 0.01, 1.6), Vector3(0, 0.006, -HALF_Z + 1.5 + i * 3.0), GRASS.lightened(0.08), Vector3.ZERO, false)
	# Fences (left/right behind the bases), decks north and south for the eliminated
	Build.fence_wall(self, Vector3(0.2, 1.4, HALF_Z * 2), Vector3(-HALF_X - 1.2, 0.7, 0))
	Build.fence_wall(self, Vector3(0.2, 1.4, HALF_Z * 2), Vector3(HALF_X + 1.2, 0.7, 0))
	for s in [-1.0, 1.0]:
		var dz: float = s * DECK_Z
		Build.box(self, Vector3(28, 2.2, 3.2), Vector3(0, 1.1, dz + s * 0.6), WOOD)
		Build.box(self, Vector3(28.4, 0.12, 3.4), Vector3(0, 2.26, dz + s * 0.6), DARK_WOOD, Vector3.ZERO, false)
		Build.box(self, Vector3(HALF_X * 2 + 2.6, 1.2, 0.2), Vector3(0, 0.6, s * (HALF_Z + 1.2)), WHITE)   # low wall under the deck rail
		Build.fence_line(self, Vector3(-14, 2.3, dz - s * 0.9), Vector3(14, 2.3, dz - s * 0.9), "suburban/fence", 1.75, 0.9)
		Build.barrier(self, Vector3(30, 3.0, 0.3), Vector3(0, 3.6, dz - s * 1.0))     # hecklers stay on the deck
		Build.barrier(self, Vector3(0.3, 3.0, 4), Vector3(-14.2, 3.6, dz + s * 0.6))
		Build.barrier(self, Vector3(0.3, 3.0, 4), Vector3(14.2, 3.6, dz + s * 0.6))
		Build.barrier(self, Vector3(30, 3.0, 0.3), Vector3(0, 3.6, dz + s * 2.3))
		Build.hint(self, "HECKLER DECK\nthrow water balloons", Vector3(0, 4.0, dz + s * 1.5), 30, Color(0.7, 0.9, 1.0))
	# Bases: tarp, paint bucket
	for t in 2:
		var b: Vector3 = BASES[t]
		Build.box(self, Vector3(4.0, 0.02, 7.0), b + Vector3(0, 0.012, 0), Color(TEAM_COLORS[t], 0.8), Vector3.ZERO, false)
		var bucket := b + Vector3((1.0 if t == 0 else -1.0) * -1.3, 0, -3.0)
		if Build.model(self, "survival/bucket", bucket, Vector3(0, 0.7, 0)) == null:
			Build.cyl(self, 0.35, 0.6, bucket + Vector3(0, 0.3, 0), TEAM_COLORS[t], Vector3.ZERO, false)
		Build.cyl(self, 0.3, 0.05, bucket + Vector3(0, 0.62, 0), TEAM_COLORS[t], Vector3.ZERO, false)
		Build.paint(self, TEAM_NAMES[t] + "\nBASE", b + Vector3(0, 0.012, 0), 110, TEAM_COLORS[t].lightened(0.55), 90.0 if t == 0 else -90.0)
	# Kiddie pool in the middle: slippery, but it washes paint off you
	var pool_floor := Build.box(self, Vector3(POOL_R * 2, 0.06, POOL_R * 2), POOL + Vector3(0, 0.03, 0), Color(0.3, 0.6, 0.95))
	pool_floor.set_meta("slippery", true)
	Build.cyl(self, POOL_R - 0.05, 0.3, POOL + Vector3(0, 0.15, 0), Color(0.45, 0.75, 1.0, 0.6), Vector3.ZERO, false)
	for i in 10:
		var a := TAU * i / 10.0
		var seg := Build.box(self, Vector3(1.4, 0.45, 0.22), POOL + Vector3(cos(a) * POOL_R, 0.22, sin(a) * POOL_R), Color(0.95, 0.5, 0.75))
		seg.rotation.y = -a + PI * 0.5
	# Garden shed, north middle
	Build.box(self, Vector3(4.0, 2.4, 2.6), Vector3(0, 1.2, -8.8), Color(0.62, 0.45, 0.3))
	Build.box(self, Vector3(4.6, 0.25, 3.2), Vector3(0, 2.5, -8.8), Color(0.35, 0.22, 0.15), Vector3(0, 0, 0), true)
	Build.box(self, Vector3(1.0, 1.8, 0.05), Vector3(0, 0.9, -7.47), DARK_WOOD, Vector3.ZERO, false)
	# Trampolines
	for tp in TRAMPS:
		Build.cyl(self, TRAMP_R, TRAMP_TOP, tp + Vector3(0, TRAMP_TOP * 0.5, 0), Color(0.15, 0.15, 0.18))
		Build.cyl(self, TRAMP_R + 0.12, 0.06, tp + Vector3(0, TRAMP_TOP + 0.02, 0), Color(0.2, 0.55, 0.95), Vector3.ZERO, false)
		Build.paint(self, "BOING", tp + Vector3(0, TRAMP_TOP + 0.06, 0), 46, Color(1, 1, 1, 0.8))
	# Sprinkler heads (flush with the lawn until they come on)
	for s in SPRINKLERS:
		Build.cyl(self, 0.12, 0.1, s + Vector3(0, 0.05, 0), Color(0.3, 0.3, 0.3), Vector3.ZERO, false)
	# Trees in the corners (trunk collider, model on top)
	for c in [Vector3(-14.5, 0, -10.5), Vector3(14.5, 0, 10.5)]:
		Build.collider(self, Vector3(0.7, 4, 0.7), c + Vector3(0, 2, 0))
		if Build.model(self, "nature/tree_oak", c, Vector3(0, 6.5, 0)) == null:
			Build.cyl(self, 0.35, 4, c + Vector3(0, 2, 0), DARK_WOOD, Vector3.ZERO, false)
	# Gary and Linda, the neighbours (blower round)
	for g in [[Vector3(12.5, 2.3, -DECK_Z - 1.6), 0.0], [Vector3(-12.5, 2.3, DECK_Z + 1.6), 180.0]]:
		var n := Build.model(self, "characters/character-male-d" if g[1] == 0.0 else "characters/character-female-c", g[0], Vector3(0, 1.7, 0), g[1])
		if n != null:
			Build.Models.play(n, "idle")
	Build.surround(self, Vector3(0, 0, 0), Vector2(HALF_X + 2, DECK_Z + 3), 27, "nswe")
	if not Net.dedicated:
		_build_client_fx()


# ------------------------------------------------------------------ rounds (server)

func server_start() -> void:
	problem_order = PROBLEMS.duplicate()
	problem_order.shuffle()
	if Net.lab.begins_with("paintball"):
		problem_order = PROBLEMS.duplicate()   # lab runs every problem in a fixed order
		if Net.lab == "paintball_bighead":
			problem_order = ["supply", "sprinklers", "dog", "storm"]
		if Net.lab == "paintball_dog":
			problem_order = ["dog", "dog", "dog", "dog"]
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--pb-problems="):   # testing: force the rotation, e.g. --pb-problems=mower,storm
			problem_order = Array(arg.substr(14).split(","))
	_respawn_hedges()
	_lay_furniture()


func _lay_furniture() -> void:
	for s in [-1.0, 1.0]:
		furniture("", {"size": Vector3(0.7, 0.8, 1.6), "color": Color(0.95, 0.95, 0.95), "model": "furniture/loungeChair", "model_yaw": 90.0, "mass": 18.0, "fragility": 0.0}, Vector3(s * 4.5, 0.5, -0.8))
		furniture("", {"shape": "cyl", "radius": 0.35, "height": 0.9, "color": Color(0.35, 0.4, 0.38), "model": "furniture/trashcan", "mass": 12.0, "fragility": 0.0}, Vector3(s * 12.5, 0.5, 9.5))
		furniture("", {"size": Vector3(0.8, 1.0, 0.8), "color": BLACK, "mass": 30.0, "fragility": 0.0, "parts": [
			{"size": Vector3(0.9, 0.5, 0.6), "offset": Vector3(0, 0.35, 0), "color": Color(0.15, 0.15, 0.15)},
			{"size": Vector3(0.1, 0.6, 0.1), "offset": Vector3(-0.35, -0.2, 0), "color": Color(0.3, 0.3, 0.3)},
			{"size": Vector3(0.1, 0.6, 0.1), "offset": Vector3(0.35, -0.2, 0), "color": Color(0.3, 0.3, 0.3)}]}, Vector3(s * 12.0, 0.6, -10.0))
		furniture("", {"size": Vector3(1.0, 1.0, 1.0), "color": Color(0.7, 0.55, 0.35), "model": "survival/box-large", "mass": 15.0, "fragility": 0.0}, Vector3(s * 6.0, 0.6, 10.5))
	furniture("", {"size": Vector3(2.4, 0.8, 1.0), "color": WOOD, "model": "furniture/table", "mass": 45.0, "fragility": 0.0}, Vector3(0, 0.5, 9.0))


func _respawn_hedges() -> void:
	if _hedges.is_empty():
		_hedges.resize(HEDGES.size())
	for i in HEDGES.size():
		var h = _hedges[i]
		if h != null and is_instance_valid(h):
			continue
		var c: Vector3 = HEDGES[i][0]
		var sz: Vector3 = HEDGES[i][1]
		var top := Vector3(sz.x + 0.1, 0.25, sz.z + 0.1)
		_hedges[i] = game.spawn("prop", c + Vector3(0, sz.y * 0.5, 0), {"parts": [
			{"size": sz, "color": Color(0.16, 0.4, 0.17)},
			{"size": top, "offset": Vector3(0, sz.y * 0.5 - 0.05, 0), "color": Color(0.24, 0.52, 0.22), "nocol": true},
			{"size": Vector3(sz.x * 0.6, 0.2, sz.z + 0.12), "offset": Vector3(sz.x * 0.1, -0.1, 0), "color": Color(0.2, 0.47, 0.2), "nocol": true},
		], "frozen": true, "nograb": true, "fragility": 0.0, "mass": 200.0})


func _start_round() -> void:
	round_n += 1
	round_t = 0.0
	_round_winner = -1
	_stop_problems()
	active = [problem_order[(round_n - 1) % problem_order.size()]]
	hits.clear()
	out.clear()
	power.clear()
	head_t = [0.0, 0.0]
	_out_t.clear()
	_soak.clear()
	_shots.clear()
	_respawn_hedges()
	_fx_all("_c_clear", [])
	var n := [0, 0]
	for p in players():
		var t := team_of(p.peer_id)
		p.team = t
		n[t] += 1
		p.eliminated = false
		ammo[p.peer_id] = AMMO_MAX
		armed[p.peer_id] = true
		respawn(p, spawn_point(p.peer_id, n[t] - 1))
		p.facing = Vector3(1 if t == 0 else -1, 0, 0)
	contested = n[0] > 0 and n[1] > 0
	game.announce("ROUND %d   %s %d - %d %s" % [round_n, TEAM_NAMES[0], points[0], points[1], TEAM_NAMES[1]], true)


func _end_round(t: int, why: String) -> void:
	_round_winner = t
	_pause = PAUSE_TIME
	_stop_problems()
	for p in players():
		if not out.get(p.peer_id, false):
			survived[p.peer_id] = survived.get(p.peer_id, 0) + 1
	if t >= 0:
		points[t] += 1
		game.announce("%s TAKES ROUND %d (%s)" % [TEAM_NAMES[t], round_n, why], true)
	else:
		game.announce("ROUND %d IS A DRAW (%s)" % [round_n, why], true)
	if points[0] >= 2 or points[1] >= 2:
		_winner = 0 if points[0] > points[1] else 1
	elif round_n >= 5:
		_winner = 2 if points[0] == points[1] else (0 if points[0] > points[1] else 1)
	if Net.lab.begins_with("paintball"):
		lab_m["rounds"] = lab_m.get("rounds", []) + [t]


func alive_of(t: int) -> int:
	var n := 0
	for p in team_players(t):
		if not out.get(p.peer_id, false):
			n += 1
	return n


func server_tick(dt: float) -> void:
	super.server_tick(dt)
	_clock += dt
	_lab_tick_bots(dt)
	_tick_shots(dt)
	_tick_balloons()
	_sync_t -= dt
	if _sync_t <= 0.0:
		_sync_t = 0.1
		_sync()
	if _pause > 0.0:
		_pause -= dt
		if _pause <= 0.0 and _winner < 0:
			_start_round()
		return
	if _winner >= 0:
		return
	round_t += dt
	for t in 2:
		if head_t[t] > 0.0:
			head_t[t] = maxf(0.0, head_t[t] - dt)
			if head_t[t] == 0.0:
				game.announce("%s's heads shrank back to normal" % TEAM_NAMES[t])
	var rt := ROUND_TIME if not Net.lab.begins_with("paintball") else 35.0
	# Problems: the round's own one at 8 s, a second one joins at 45 s.
	var first_at := 8.0 if not Net.lab.begins_with("paintball") else 2.0
	var second_at := 45.0 if not Net.lab.begins_with("paintball") else 10.0
	if round_t - dt < first_at and round_t >= first_at:
		_begin_problem(active[0])
	if round_t - dt < second_at and round_t >= second_at:
		var nxt: String = problem_order[(round_n + 2) % problem_order.size()]
		if nxt == active[0]:
			nxt = problem_order[(round_n + 3) % problem_order.size()]
		active.append(nxt)
		game.announce("IT GETS WORSE: " + PROBLEM_NAMES[nxt], true)
		_begin_problem(nxt, false)
	for pr in active:
		if round_t >= first_at and (pr == active[0] or round_t >= second_at):
			_tick_problem(pr, dt)
	_tick_players(dt)
	# Round over?
	if contested:
		var a0 := alive_of(0)
		var a1 := alive_of(1)
		if a0 == 0 and a1 == 0:
			_end_round(-1, "everyone got painted")
		elif a0 == 0:
			_end_round(1, "RED wiped out")
		elif a1 == 0:
			_end_round(0, "BLUE wiped out")
		elif round_t >= rt:
			if a0 != a1:
				_end_round(0 if a0 > a1 else 1, "more players standing")
			else:
				var h := [0, 0]
				for p in players():
					if not out.get(p.peer_id, false):
						h[p.team] += hits.get(p.peer_id, 0)
				_end_round(-1 if h[0] == h[1] else (0 if h[0] < h[1] else 1), "time" if h[0] == h[1] else "less paint on them")
	elif round_t >= rt:
		_end_round(-1, "nobody to fight")
		_winner = 2   # nobody on the other team: one practice round is enough


func _tick_players(dt: float) -> void:
	for p in players():
		var pid: int = p.peer_id
		var b: int = game.inputs.get(pid, {}).get("b", 0)
		_cd[pid] = maxf(0.0, float(_cd.get(pid, 0.0)) - dt)
		if out.get(pid, false):
			if _out_t.has(pid):
				_out_t[pid] -= dt
				if _out_t[pid] <= 0.0:
					_out_t.erase(pid)
					respawn(p, _deck_point(-1.0 if p.global_position.z < 0 else 1.0))
			continue
		# Power-ups wear off
		if power.has(pid):
			var pw: Dictionary = power[pid]
			pw["t"] = float(pw["t"]) - dt
			if pw["t"] <= 0.0 or int(pw.get("n", 1)) <= 0:
				power.erase(pid)
		# Refill at base
		if p.global_position.distance_to(BASES[p.team] + Vector3(0, 1, 0)) < 3.6:
			_refill[pid] = float(_refill.get(pid, 0.0)) + dt * 12.0
			if _refill[pid] >= 1.0:
				_refill[pid] -= 1.0
				ammo[pid] = mini(AMMO_MAX, int(ammo.get(pid, 0)) + 1)
		# Dive: E throws you flat in the direction you're moving (dodge!)
		var pressed: int = b & ~int(_prev_b.get(pid, 0))
		_prev_b[pid] = b
		_dive_cd[pid] = maxf(0.0, float(_dive_cd.get(pid, 0.0)) - dt)
		if (pressed & 8) and p.grab_target == null and p.knocked <= 0.0 and _dive_cd[pid] <= 0.0:
			var mv: Vector2 = game.inputs.get(pid, {}).get("m", Vector2.ZERO)
			var d3: Vector3 = Vector3(mv.x, 0, mv.y).normalized() if mv.length() > 0.2 else p.aim_flat
			p.apply_central_impulse((d3 * 7.0 + Vector3.UP * 2.5) * p.mass)
			p.angular_velocity += d3.cross(Vector3.DOWN) * 4.0
			p.knock(0.55)
			_dive_cd[pid] = 1.4
			dives[pid] = dives.get(pid, 0) + 1
		# Fire: hold slap with empty hands
		if (b & 4) and p.grab_target == null and p.knocked <= 0.0 and armed.get(pid, true) and p.vehicle == null:
			if _cd[pid] <= 0.0:
				_fire(p)
		# Re-arm by grabbing a dropped marker
		var g = p.grab_target
		if g != null and is_instance_valid(g) and g.has_meta("marker") and not armed.get(pid, true):
			armed[pid] = true
			game.despawn(g.eid)
			p.grab_target = null
			p.grab_lock = true
			game.announce("%s got a marker back" % p.pname)
		# Kiddie pool: washes paint off (slowly)
		var in_pool: bool = Vector2(p.global_position.x - POOL.x, p.global_position.z - POOL.z).length() < POOL_R - 0.2 and p.global_position.y < 1.6
		if in_pool and hits.get(pid, 0) > 0:
			_wash_t[pid] = float(_wash_t.get(pid, 0.0)) + dt
			if _wash_t[pid] > 2.0:
				_wash(p, "the kiddie pool")
		else:
			_wash_t[pid] = 0.0
	# Trampolines: everything bounces
	for e in game.entities.values():
		if not is_instance_valid(e) or not (e is RigidBody3D) or e.freeze:
			continue
		for tp in TRAMPS:
			var d := Vector2(e.global_position.x - tp.x, e.global_position.z - tp.z).length()
			var feet: float = e.global_position.y - (0.85 if e.has_meta("is_player") else 0.3)
			if d < TRAMP_R and feet > TRAMP_TOP - 0.15 and feet < TRAMP_TOP + 0.35 and e.linear_velocity.y < 1.0:
				e.linear_velocity.y = 10.5
				if e.has_meta("is_player"):
					game.fx("poof", e.global_position + Vector3.DOWN * 0.8, 0.4)


# ------------------------------------------------------------------ shooting

## Where a shot from this player goes: yaw from the camera, elevation from the camera pitch
## (+22 deg so the default view fires level, look up to lob), snapped onto an enemy in front of you.
## Shared by the server (real shot) and the client (reticle). Returns [dir, locked player or null].
## target (Vector3, the crosshair point: player.gd crosshair / scripts/aim.gd cam_point): the shot arcs
## to it instead (at `speed`, gravity `g`), so you hit what's under the dot, high up too. The snap still applies.
static func aim_shot(origin: Vector3, aim: Vector3, my_team: int, cands: Array, space: PhysicsDirectSpaceState3D, exclude: Array, target = null, speed := SHOT_SPEED, g := SHOT_G) -> Array:
	var flat := Vector3(aim.x, 0, aim.z)
	if flat.length() < 0.05:
		flat = Vector3(0, 0, -1)
	flat = flat.normalized()
	var pitch := asin(clampf(aim.y, -1.0, 1.0))
	var elev := clampf(pitch + deg_to_rad(ELEV_BIAS), deg_to_rad(-14.0), deg_to_rad(40.0))
	var aimed := Vector3.ZERO
	if target is Vector3:
		aimed = Aim.launch_dir(origin, target, speed, g, 0.0, false, flat)
		elev = asin(clampf(aimed.y, -1.0, 1.0))
	var best = null
	var ba := deg_to_rad(ASSIST_DEG)
	for c in cands:
		if not is_instance_valid(c):
			continue
		# Players of the other team, plus anything marked as a fair target (Biscuit).
		if not c.has_meta("assist_target") and (c.team == my_team or c.team < 0 or (int(c.net_flags) & 8)):
			continue
		var to: Vector3 = c.global_position + Vector3.UP * 0.2 - origin
		var tf := Vector3(to.x, 0, to.z)
		var d := tf.length()
		if d < 0.5 or d > ASSIST_RANGE:
			continue
		var ang := flat.angle_to(tf / d)
		if ang >= ba or elev > deg_to_rad(18.0):   # lobbing on purpose: no snap
			continue
		var rq := PhysicsRayQueryParameters3D.create(origin, origin + to)
		rq.exclude = exclude + [c.get_rid()]
		rq.collision_mask = 1
		var hit := space.intersect_ray(rq)
		if not hit.is_empty() and not (hit["collider"] is RigidBody3D and not hit["collider"].freeze):
			continue
		ba = ang
		best = c
	if best != null:
		var to: Vector3 = best.global_position + Vector3.UP * 0.2 - origin
		var tf := Vector3(to.x, 0, to.z)
		var dx := tf.length()
		var v2 := SHOT_SPEED * SHOT_SPEED
		var disc := v2 * v2 - SHOT_G * (SHOT_G * dx * dx + 2.0 * to.y * v2)
		var a := atan2(to.y, dx)
		if disc > 0.0:
			a = atan((v2 - sqrt(disc)) / (SHOT_G * dx))
		var f: Vector3 = tf / dx
		return [(f * cos(a) + Vector3.UP * sin(a)).normalized(), best]
	if target is Vector3:
		return [aimed, null]
	return [(flat * cos(elev) + Vector3.UP * sin(elev)).normalized(), null]


func _muzzle(p) -> Vector3:
	return p.global_position + Vector3.UP * 0.45 + p.aim_flat * 0.5


func _fire(p) -> void:
	var pid: int = p.peer_id
	var pw: Dictionary = power.get(pid, {})
	var rapid: bool = pw.get("kind", "") == "rapid"
	var mega: bool = pw.get("kind", "") == "mega"
	if not rapid and int(ammo.get(pid, 0)) <= 0:
		_cd[pid] = 0.5
		return
	_cd[pid] = RAPID_CD if rapid else (FIRE_CD * 1.6 if mega else FIRE_CD)
	if not rapid:
		ammo[pid] = int(ammo.get(pid, 0)) - 1
	if mega:
		pw["n"] = int(pw.get("n", 1)) - 1
	var origin := _muzzle(p)
	var cands := players()
	if dog != null and is_instance_valid(dog):
		cands.append(dog)
	var xh: Dictionary = p.crosshair() if p.has_method("crosshair") else {}
	var res := aim_shot(origin, p.aim, p.team, cands, p.get_world_3d().direct_space_state, [p.get_rid()], xh.get("p"))
	var dir: Vector3 = res[0]
	dir = dir.rotated(Vector3.UP, randf_range(-0.015, 0.015) * (2.5 if rapid else 1.0))
	p.facing = Vector3(dir.x, 0, dir.z).normalized()
	var s := {"id": _shot_id, "pos": origin, "vel": dir * SHOT_SPEED + p.linear_velocity * 0.3, "team": p.team, "by": pid, "t": 0.0, "big": mega, "rid": p.get_rid()}
	_shot_id += 1
	_shots.append(s)
	shots_fired += 1
	_fx_all("_c_shot", [s["id"], origin, s["vel"], p.team, mega])
	p.apply_central_impulse(-dir * (40.0 if mega else 8.0))


func _tick_shots(dt: float) -> void:
	if _shots.is_empty():
		return
	var space := get_world_3d().direct_space_state
	var keep: Array = []
	var ps := players()
	for s in _shots:
		s["t"] += dt
		var pos: Vector3 = s["pos"]
		var vel: Vector3 = s["vel"]
		vel += (Vector3.DOWN * SHOT_G + wind * 0.6) * dt
		var nxt := pos + vel * dt
		s["vel"] = vel
		var done := false
		# People first, with a forgiving radius
		var rad := 0.95 if s["big"] else 0.55
		for p in ps:
			if p.peer_id == s["by"] or out.get(p.peer_id, false):
				continue
			var a: Vector3 = p.global_position + Vector3.DOWN * 0.5
			var b: Vector3 = p.global_position + Vector3.UP * 0.6
			var r := rad
			if p.team >= 0 and head_t[p.team] > 0.0:
				b = p.global_position + Vector3.UP * 1.3   # that giant head sticks out
				r += 0.35
				if _seg_seg_dist(pos, nxt, a, b) < r:
					big_head_hits += 1
			if _seg_seg_dist(pos, nxt, a, b) < r:
				_shot_hits_player(s, p, nxt)
				done = true
				break
		if not done:
			var rq := PhysicsRayQueryParameters3D.create(pos, nxt)
			rq.exclude = [s["rid"]]
			rq.collision_mask = 1
			var hit := space.intersect_ray(rq)
			if not hit.is_empty():
				done = true
				var c = hit["collider"]
				var hp: Vector3 = hit["position"]
				var eid := 0
				var local := hp
				if c is RigidBody3D and c.get("eid") != null:
					if c == dog and is_instance_valid(dog):
						_dog_hit(int(s["by"]), "a paintball")
					if not c.freeze:
						c.apply_impulse(vel.normalized() * (8.0 if s["big"] else 2.5), hp - c.global_position)
					eid = c.eid
					local = c.to_local(hp)
				_fx_all("_c_hit", [s["id"], hp, hit["normal"], s["team"], eid, local, s["big"]])
				if s["big"]:
					for p in ps:
						if p.peer_id != s["by"] and not out.get(p.peer_id, false) and p.global_position.distance_to(hp) < 1.6:
							_shot_hits_player(s, p, hp, false)
		if not done and (s["t"] > 2.5 or nxt.y < -2.0):
			done = true
			_fx_all("_c_hit", [s["id"], Vector3.ZERO, Vector3.ZERO, -1, 0, Vector3.ZERO, false])
		s["pos"] = nxt
		if not done:
			keep.append(s)
	_shots = keep


static func _seg_seg_dist(p1: Vector3, q1: Vector3, p2: Vector3, q2: Vector3) -> float:
	var pts := Geometry3D.get_closest_points_between_segments(p1, q1, p2, q2)
	return (pts[0] as Vector3).distance_to(pts[1])


func _shot_hits_player(s: Dictionary, p, at: Vector3, fx := true) -> void:
	var by: int = s["by"]
	var vel: Vector3 = s["vel"]
	var push := Vector3(vel.x, 0, vel.z).normalized()
	if fx:
		_fx_all("_c_hit", [s["id"], at, -push, s["team"], p.eid, p.to_local(at), s["big"]])
	if p.team == s["team"]:
		p.apply_central_impulse(push * 60.0)
		ff[by] = ff.get(by, 0) + 1
		return
	var k := 1.0
	if s["big"]:
		k = 2.2
	hits[p.peer_id] = int(hits.get(p.peer_id, 0)) + 1
	painted[p.peer_id] = painted.get(p.peer_id, 0) + 1
	tags[by] = tags.get(by, 0) + 1
	hits_landed += 1
	if hits[p.peer_id] >= HITS_OUT:
		out[p.peer_id] = true
		p.eliminated = true
		_out_t[p.peer_id] = 2.2
		p.apply_central_impulse((push * 6.0 + Vector3.UP * 5.0) * p.mass)
		p.angular_velocity += Vector3(randf_range(-6, 6), 0, randf_range(-6, 6))
		p.knock(2.0)
		outs_by[by] = outs_by.get(by, 0) + 1
		_drop_power(p)
		game.announce("%s PAINTED %s. OUT!" % [_nm(by), p.pname], false)
	else:
		p.apply_central_impulse((push * 3.2 * k + Vector3.UP * 1.4 * k) * p.mass)
		p.knock(0.35 * k)


func _drop_power(p) -> void:
	power.erase(p.peer_id)


func _wash(p, by: String) -> void:
	var pid: int = p.peer_id
	if hits.get(pid, 0) <= 0:
		return
	hits[pid] -= 1
	_wash_t[pid] = 0.0
	_fx_all("_c_wash", [p.eid])
	game.fx("splash", p.global_position + Vector3.UP * 0.3, 0.6)
	game.announce("%s got washed by %s (%d/%d)" % [p.pname, by, hits[pid], HITS_OUT])


func _nm(pid: int) -> String:
	var p = game.players_by_peer.get(pid)
	if p != null and is_instance_valid(p):
		return p.pname
	return pname_of(pid)


# ------------------------------------------------------------------ hecklers: water balloons

func _tick_balloons() -> void:
	var live: Array = []
	for b in _balloons:
		if is_instance_valid(b) and not b.dead:
			live.append(b)
	_balloons = live
	var per_deck := {-1.0: 0, 1.0: 0}
	for b in _balloons:
		per_deck[-1.0 if b.global_position.z < 0 else 1.0] += 1
	for s in [-1.0, 1.0]:
		if per_deck[s] < 5:
			var x := randf_range(-12, 12)
			var c: Color = [Color(0.4, 0.7, 1.0), Color(1.0, 0.5, 0.8), Color(1.0, 0.85, 0.3)][randi() % 3]
			var bal = game.spawn("prop", Vector3(x, 2.7, s * (DECK_Z + 1.2)), {"shape": "sphere", "radius": 0.22, "color": c,
				"mass": 1.0, "fragility": 0.0, "splat": true, "bounce": 0.0})
			bal.set_meta("balloon", true)
			_balloons.append(bal)


func on_splat(prop, _body) -> void:
	if not prop.has_meta("balloon"):
		return
	var who: int = prop.get_meta("last_toucher", 0)
	var t: int = teams.get(who, -1)
	balloon_splats += 1
	game.fx("splash", prop.global_position, 1.4)
	for p in players():
		if out.get(p.peer_id, false) or p.global_position.distance_to(prop.global_position) > 2.4:
			continue
		if p.team == t:
			_wash(p, "a water balloon from %s" % _nm(who))
		else:
			p.apply_central_impulse((Vector3.UP * 3.0 + (p.global_position - prop.global_position).normalized() * 3.0) * p.mass)
			p.knock(1.2)
			balloon_hits[who] = balloon_hits.get(who, 0) + 1


# ------------------------------------------------------------------ problems

func _begin_problem(pr: String, big := true) -> void:
	if big:
		game.announce("PROBLEM: " + PROBLEM_NAMES[pr], true)
	match pr:
		"sprinklers":
			_sprk_on = true
			_sprk_t = 10.0
		"dog":
			_spawn_dog()
		"blower":
			_wind_t = 2.0
			_wind_warn = false
		"mower":
			_spawn_mower()
		"storm":
			_ground.set_meta("slippery", true)
			_ground.physics_material_override.friction = 0.15
			_bolt_t = 3.0
		"supply":
			_crate_t = 1.0
	Net.log_line("Paintball problem: " + pr)
	if Net.lab.begins_with("paintball"):
		lab_m["problems"] = lab_m.get("problems", []) + [pr]


func _stop_problems() -> void:
	_sprk_on = false
	wind = Vector3.ZERO
	_wind_warn = false
	if _ground:
		_ground.set_meta("slippery", false)
		_ground.physics_material_override.friction = 1.0
	for e in [dog, mower, _dog_carry]:
		if e != null and is_instance_valid(e):
			game.despawn(e.eid)
	dog = null
	mower = null
	_dog_carry = null
	for b in _bolts:
		if is_instance_valid(b[0]):
			game.despawn(b[0].eid)
	_bolts.clear()
	for c in _crates:
		if is_instance_valid(c):
			game.despawn(c.eid)
	_crates.clear()
	# Markers on the lawn go back to their owners
	for e in game.entities.values():
		if is_instance_valid(e) and e.has_meta("marker"):
			game.despawn(e.eid)
	active = []


func _tick_problem(pr: String, dt: float) -> void:
	match pr:
		"sprinklers":
			_tick_sprinklers(dt)
		"dog":
			_tick_dog(dt)
		"blower":
			_tick_blower(dt)
		"mower":
			_tick_mower(dt)
		"storm":
			_tick_storm(dt)
		"supply":
			_tick_supply(dt)


## Four rotating sprinklers: on for 10 s, off for 6. The jets shove people over and wash paint off.
func _tick_sprinklers(dt: float) -> void:
	_sprk_t -= dt
	if _sprk_t <= 0.0:
		_sprk_on = not _sprk_on
		_sprk_t = 10.0 if _sprk_on else 6.0
		if _sprk_on:
			game.announce("Sprinklers back on!")
	if not _sprk_on:
		return
	_sprk_phase = fmod(_sprk_phase + dt * 1.3, TAU)
	for i in SPRINKLERS.size():
		var s: Vector3 = SPRINKLERS[i]
		var a := jet_angle(i, _sprk_phase)
		var dir := Vector3(cos(a), 0, sin(a))
		for e in game.entities.values():
			if not is_instance_valid(e) or not (e is RigidBody3D) or e.freeze:
				continue
			var to: Vector3 = e.global_position - s
			to.y = 0.0
			var d := to.length()
			if d > JET_LEN or d < 0.2 or dir.angle_to(to / d) > 0.22:
				continue
			if e.has_meta("is_player"):
				if out.get(e.peer_id, false):
					continue
				e.apply_central_force(dir * 2400.0)
				var sk: float = _soak.get(e.peer_id, 0.0) + dt
				_soak[e.peer_id] = sk
				if sk > 0.5:
					_soak[e.peer_id] = 0.0
					e.knock(0.9)
					e.apply_central_impulse(Vector3.UP * 2.5 * e.mass)
					_wash(e, "the sprinklers")
			else:
				e.apply_central_force(dir * minf(e.mass, 25.0) * 25.0)


static func jet_angle(i: int, phase: float) -> float:
	return phase * (1.0 if i % 2 == 0 else -1.0) + i * PI * 0.5


func _spawn_dog() -> void:
	dog = game.spawn("prop", Vector3(0, 0.6, -6.5), {"name": "Biscuit", "parts": [
		{"size": Vector3(0.32, 0.32, 0.75), "color": Color(0.75, 0.5, 0.25)},
		{"shape": "sphere", "radius": 0.2, "offset": Vector3(0, 0.22, -0.45), "color": Color(0.8, 0.55, 0.3)},
		{"size": Vector3(0.12, 0.2, 0.06), "offset": Vector3(-0.13, 0.38, -0.42), "color": Color(0.45, 0.28, 0.15), "nocol": true},
		{"size": Vector3(0.12, 0.2, 0.06), "offset": Vector3(0.13, 0.38, -0.42), "color": Color(0.45, 0.28, 0.15), "nocol": true},
		{"shape": "sphere", "radius": 0.06, "offset": Vector3(0, 0.22, -0.66), "color": BLACK, "nocol": true},
		{"size": Vector3(0.06, 0.06, 0.35), "offset": Vector3(0, 0.22, 0.48), "rot": Vector3(-35, 0, 0), "color": Color(0.75, 0.5, 0.25), "nocol": true},
		{"size": Vector3(0.08, 0.25, 0.08), "offset": Vector3(-0.1, -0.24, -0.28), "color": Color(0.7, 0.45, 0.22), "nocol": true},
		{"size": Vector3(0.08, 0.25, 0.08), "offset": Vector3(0.1, -0.24, -0.28), "color": Color(0.7, 0.45, 0.22), "nocol": true},
		{"size": Vector3(0.08, 0.25, 0.08), "offset": Vector3(-0.1, -0.24, 0.28), "color": Color(0.7, 0.45, 0.22), "nocol": true},
		{"size": Vector3(0.08, 0.25, 0.08), "offset": Vector3(0.1, -0.24, 0.28), "color": Color(0.7, 0.45, 0.22), "nocol": true},
	], "mass": 14.0, "fragility": 0.0, "lock_tilt": true, "damp": 0.5, "label_h": 0.7, "status": ["BISCUIT", "BISCUIT HAS A MARKER!\ngrab him!"]})
	_dog_t = 2.0
	_dog_victim = 0
	dog.set_meta("assist_target", true)   # aim assist helps you paint him (he's knee-high)
	dog_hits = 0
	_dog_immune.clear()
	_dog_chase = 0


## Biscuit runs at whoever is holding a marker, steals it, and does zoomies. Grab him or paint him to get it back.
func _tick_dog(dt: float) -> void:
	if dog == null or not is_instance_valid(dog):
		return
	_dog_t -= dt
	var target := Vector3.ZERO
	var speed := 7.0
	if _dog_victim != 0:
		if int(dog.get_meta("grabbers", 0)) > 0:
			_dog_drop("a hug")
			return
		if _dog_t <= 0.0 or dog.global_position.distance_to(_dog_target) < 1.5:
			_dog_target = Vector3(randf_range(-13, 13), 0, randf_range(-10, 10))
			_dog_t = 2.5
		target = _dog_target
		speed = 6.0
		if _dog_carry != null and is_instance_valid(_dog_carry):
			_dog_carry.global_transform = Transform3D(dog.global_basis, dog.global_position + dog.global_basis * Vector3(0.15, 0.2, -0.7))
		if _dog_t <= 0.0 and randf() < 0.02:
			pass
	else:
		var best = null
		var bd := 1e9
		for p in players():
			if out.get(p.peer_id, false) or not armed.get(p.peer_id, true):
				continue
			if float(_dog_immune.get(p.peer_id, -1.0)) > _clock:
				continue   # he robbed this one recently: leave them be
			# Prefer players he hasn't robbed yet (each robbery counts as 8 m further away).
			var d: float = p.global_position.distance_to(dog.global_position) + 8.0 * float(dog_victims.get(p.peer_id, 0))
			if d < bd:
				bd = d
				best = p
		if best != null and _dog_t <= 0.0:
			if best.peer_id != _dog_chase:
				_dog_chase = best.peer_id
				_dog_chase_t = 0.0
			_dog_chase_t += dt
			if _dog_chase_t > DOG_CHASE_MAX:
				_dog_immune[_dog_chase] = _clock + 8.0   # lost interest; sniffs elsewhere
				_dog_chase = 0
				best = null
		if best != null:
			bd = best.global_position.distance_to(dog.global_position)
		if best == null or _dog_t > 0.0:
			target = dog.global_position + Vector3(sin(_clock), 0, cos(_clock * 0.7)) * 2.0
			speed = 3.0
		else:
			target = best.global_position
			if bd < 1.1:
				_dog_steal(best)
	var to: Vector3 = target - dog.global_position
	to.y = 0.0
	var hv := Vector3(dog.linear_velocity.x, 0, dog.linear_velocity.z)
	if to.length() > 0.2:
		dog.apply_central_force((to.normalized() * speed - hv) * 8.0 * dog.mass)
		var want := atan2(-to.x, -to.z)
		dog.angular_velocity.y = clampf(wrapf(want - dog.global_rotation.y, -PI, PI) * 8.0, -10.0, 10.0)
	if dog.global_position.y < 0.5 and randf() < dt * 1.5:
		dog.apply_central_impulse(Vector3.UP * 2.5 * dog.mass)   # happy hops


var _steal_times := {}   # lab: peer -> [clock of each robbery]
func _dog_steal(p) -> void:
	if Net.lab == "paintball_dog":
		var ts: Array = _steal_times.get(p.peer_id, [])
		if not ts.is_empty():
			lab_m["min_gap_same_player"] = minf(float(lab_m.get("min_gap_same_player", 999.0)), _clock - float(ts[-1]))
		ts.append(_clock)
		_steal_times[p.peer_id] = ts
	armed[p.peer_id] = false
	_dog_victim = p.peer_id
	dog_victims[p.peer_id] = dog_victims.get(p.peer_id, 0) + 1
	dog.state = 1
	_dog_t = 0.0
	_dog_carry = game.spawn("prop", dog.global_position, {"parts": _marker_parts(TEAM_COLORS[p.team], true), "frozen": true, "nograb": true, "fragility": 0.0})
	game.announce("BISCUIT STOLE %s'S MARKER!" % p.pname.to_upper(), true)
	game.fx("poof", p.global_position, 0.6)


## A paint hit or slap: he drops whatever he has, and enough of them send him inside.
func _dog_hit(by: int, why: String) -> void:
	if dog == null or not is_instance_valid(dog):
		return
	_dog_drop(why)
	dog_hits += 1
	lab_m["dog_hits_total"] = int(lab_m.get("dog_hits_total", 0)) + 1
	if dog_hits >= DOG_HITS:
		if by != 0:
			dog_catchers[by] = dog_catchers.get(by, 0) + 1
		game.fx("poof", dog.global_position, 1.0)
		game.announce("%sBiscuit went inside. Good boy." % (("%s sent him in! " % pname_of(by)) if by != 0 else ""), true)
		if _dog_carry != null and is_instance_valid(_dog_carry):
			game.despawn(_dog_carry.eid)
		_dog_carry = null
		game.despawn(dog.eid)
		dog = null
	else:
		game.announce("Biscuit: %d more hit%s and he goes inside" % [DOG_HITS - dog_hits, "" if DOG_HITS - dog_hits == 1 else "s"])


func _dog_drop(why: String) -> void:
	if _dog_victim == 0 or dog == null or not is_instance_valid(dog):
		return
	var t: int = teams.get(_dog_victim, 0)
	if _dog_carry != null and is_instance_valid(_dog_carry):
		game.despawn(_dog_carry.eid)
	_dog_carry = null
	var m = game.spawn("prop", dog.global_position + Vector3(0, 0.6, 0), {"name": "marker", "parts": _marker_parts(TEAM_COLORS[t], false),
		"mass": 2.0, "fragility": 0.0, "vel": Vector3(randf_range(-2, 2), 4, randf_range(-2, 2))})
	m.set_meta("marker", true)
	dog.state = 0
	_dog_immune[_dog_victim] = _clock + DOG_IMMUNE
	_dog_victim = 0
	_dog_chase = 0
	_dog_t = 5.0   # catches his breath
	game.announce("Biscuit dropped the marker (%s)! Grab it to re-arm." % why)


static func _marker_parts(c: Color, nocol: bool) -> Array:
	return [
		{"size": Vector3(0.12, 0.16, 0.6), "color": Color(0.15, 0.15, 0.17), "nocol": nocol},
		{"shape": "sphere", "radius": 0.13, "offset": Vector3(0, 0.17, 0.05), "color": c, "nocol": true},
		{"size": Vector3(0.08, 0.2, 0.08), "offset": Vector3(0, -0.15, 0.12), "color": Color(0.2, 0.2, 0.2), "nocol": true},
	]


## Gary revs up (warning), then a 4 s gust blows across the yard. Hide behind something.
func _tick_blower(dt: float) -> void:
	_wind_t -= dt
	if _wind_t <= 0.0:
		if wind != Vector3.ZERO:
			wind = Vector3.ZERO
			_wind_t = 7.0
			_wind_warn = false
		elif not _wind_warn:
			_wind_warn = true
			_wind_dir = -_wind_dir
			_wind_t = 2.5
			game.announce("%s is revving the leaf blower... (%s)" % ["Gary" if _wind_dir > 0 else "Linda", "from the NORTH" if _wind_dir > 0 else "from the SOUTH"], true)
		else:
			wind = Vector3(0, 0, 14.0 * _wind_dir)
			_wind_t = 4.0
			game.announce("GUST!")
	if wind == Vector3.ZERO:
		return
	var space := get_world_3d().direct_space_state
	var wd := wind.normalized()
	for e in game.entities.values():
		if not is_instance_valid(e) or not (e is RigidBody3D) or e.freeze:
			continue
		var pl: bool = e.has_meta("is_player")
		if pl and out.get(e.peer_id, false):
			continue
		var rq := PhysicsRayQueryParameters3D.create(e.global_position, e.global_position - wd * 5.0)
		rq.exclude = [e.get_rid()]
		var hit := space.intersect_ray(rq)
		if not hit.is_empty() and (not (hit["collider"] is RigidBody3D) or hit["collider"].freeze or hit["collider"].mass > 25.0):
			continue   # sheltered
		if pl:
			e.apply_central_force(wd * (2200.0 if e.knocked <= 0.0 else 900.0))
			if randf() < dt * 0.35 and e.knocked <= 0.0:
				e.knock(0.8)
		else:
			e.apply_central_force(wd * minf(e.mass, 30.0) * 14.0)


func _spawn_mower() -> void:
	_mow_lane = 0
	_mow_dir = 1.0
	mower = game.spawn("prop", Vector3(-HALF_X - 1, 0.45, -1.5), {"name": "ROBO-MOWER", "parts": [
		{"size": Vector3(1.3, 0.55, 1.0), "color": Color(0.9, 0.35, 0.1)},
		{"size": Vector3(0.4, 0.15, 0.4), "offset": Vector3(0, 0.35, 0), "color": Color(0.2, 0.9, 0.3), "nocol": true},
	], "model": "car/tractor", "model_yaw": -90.0, "frozen": true, "nograb": true, "fragility": 0.0, "mass": 200.0,
		"label_h": 1.1, "status": ["ROBO-MOWER"]})
	mower.freeze_mode = RigidBody3D.FREEZE_MODE_KINEMATIC


## Drives lanes across the yard, eating hedges and launching anyone in its way.
func _tick_mower(dt: float) -> void:
	if mower == null or not is_instance_valid(mower):
		return
	const LANES := [-1.5, 4.5, -6.0, 0.5, 6.5, -3.5]
	var z: float = LANES[_mow_lane % LANES.size()]
	var p: Vector3 = mower.global_position
	p.x += _mow_dir * 4.0 * dt
	p.z = move_toward(p.z, z, 3.0 * dt)
	if absf(p.x) > HALF_X + 1.0:
		_mow_dir = -_mow_dir
		_mow_lane += 1
		p.x = signf(p.x) * (HALF_X + 0.99)
	mower.global_transform = Transform3D(Basis(Vector3.UP, -PI * 0.5 * _mow_dir), Vector3(p.x, 0.45, p.z))
	for i in _hedges.size():
		var h = _hedges[i]
		if h == null or not is_instance_valid(h):
			continue
		var c: Vector3 = HEDGES[i][0]
		var sz: Vector3 = HEDGES[i][1]
		if absf(p.x - c.x) < sz.x * 0.5 + 0.7 and absf(p.z - c.z) < sz.z * 0.5 + 0.6:
			game.fx("poof", h.global_position, 1.5)
			game.despawn(h.eid)
			_hedges[i] = null
			game.announce("The robo-mower ate a hedge!")
	for e in players():
		if out.get(e.peer_id, false):
			continue
		var d: Vector3 = e.global_position - p
		d.y = 0.0
		if d.length() < 1.2 and e.knocked <= 0.0:
			e.apply_central_impulse((d.normalized() * 5.0 + Vector3(_mow_dir * 3.0, 6.0, 0)) * e.mass)
			e.knock(1.4)
			game.announce("%s got mowed" % e.pname)


## Slippery grass, and lightning: a glowing ring appears, 1.6 s later, BOOM.
func _tick_storm(dt: float) -> void:
	_bolt_t -= dt
	if _bolt_t <= 0.0:
		_bolt_t = randf_range(3.0, 5.0)
		var ps: Array = players().filter(func(q): return not out.get(q.peer_id, false))
		var at := Vector3(randf_range(-12, 12), 0, randf_range(-9, 9))
		if not ps.is_empty() and randf() < 0.7:
			var q = ps[randi() % ps.size()]
			at = q.global_position + Vector3(randf_range(-1.5, 1.5), 0, randf_range(-1.5, 1.5))
		at.y = 0.05
		var ring = game.spawn("prop", at, {"shape": "cyl", "radius": 2.6, "height": 0.04, "color": Color(1, 0.95, 0.3, 0.45), "nocol": true,
			"frozen": true, "nograb": true, "fragility": 0.0})
		_bolts.append([ring, at, 1.6])
	var keep: Array = []
	for b in _bolts:
		b[2] -= dt
		if b[2] > 0.0:
			keep.append(b)
			continue
		if is_instance_valid(b[0]):
			game.despawn(b[0].eid)
		var at: Vector3 = b[1]
		game.fx("boom", at + Vector3.UP * 0.5, 0.7)
		for e in game.entities.values():
			if not is_instance_valid(e) or not (e is RigidBody3D) or e.freeze:
				continue
			var d: Vector3 = e.global_position - at
			if d.length() < 2.8:
				if e.has_meta("is_player"):
					if out.get(e.peer_id, false):
						continue
					e.knock(1.6)
					game.announce("%s got struck by lightning" % e.pname)
				e.apply_central_impulse((Vector3(d.x, 0, d.z).normalized() * 4.0 + Vector3.UP * 7.0) * minf(e.mass, 60.0))
	_bolts = keep


## Crates parachute into the middle. Touch one: RAPID FIRE (gold) or MEGA BALLS (pink).
func _tick_supply(dt: float) -> void:
	_crate_t -= dt
	var live: Array = []
	for c in _crates:
		if is_instance_valid(c):
			live.append(c)
	_crates = live
	if _crate_t <= 0.0 and _crates.size() < 2:
		_crate_t = randf_range(7.0, 10.0)
		var kinds := ["rapid", "mega", "bighead"]
		var kind: String = kinds[randi() % kinds.size()]
		if Net.lab.begins_with("paintball") and big_heads == 0:
			kind = "bighead"   # make sure the lab sees one
		var at := Vector3(randf_range(-6, 6), 12.0, randf_range(-7, 7))
		var c = game.spawn("prop", at, {"size": Vector3(0.8, 0.8, 0.8), "color": CRATE_COLORS[kind],
			"mass": 8.0, "fragility": 0.0, "nograb": true, "damp": 2.5, "label_h": 1.0,
			"status": [CRATE_NAMES[kind]]})
		c.set_meta("crate", kind)
		_crates.append(c)
		game.announce("SUPPLY DROP: %s" % CRATE_NAMES[kind])
	for c in _crates:
		for p in players():
			if out.get(p.peer_id, false):
				continue
			if p.global_position.distance_to(c.global_position) < 1.3:
				var kind: String = c.get_meta("crate")
				ammo[p.peer_id] = AMMO_MAX
				game.fx("poof", c.global_position, 1.0)
				if kind == "bighead":
					# The OTHER team's heads swell up: easy targets for 15 s.
					var t: int = 1 - p.team
					head_t[t] = BIG_HEAD_TIME
					big_heads += 1
					if Net.lab != "":
						lab_m["big_head_at"] = snappedf(round_t, 0.1)
					game.announce("%s gave %s BIG HEADS! (15 s)" % [p.pname, TEAM_NAMES[t]], true)
				else:
					power[p.peer_id] = {"kind": kind, "t": 10.0 if kind == "rapid" else 20.0, "n": 6 if kind == "mega" else 999}
					game.announce("%s grabbed %s!" % [p.pname, CRATE_NAMES[kind]], true)
				game.despawn(c.eid)
				break


# ------------------------------------------------------------------ events

func on_player_spawned(p) -> void:
	var pid: int = p.peer_id
	ammo[pid] = AMMO_MAX
	armed[pid] = true
	p.team = team_of(pid)
	if _pause <= 0.0 and round_t > 5.0:
		# Joined mid-round: heckle until the next one.
		out[pid] = true
		p.eliminated = true
		respawn(p, _deck_point(1.0))


func on_player_fell(p) -> void:
	if out.get(p.peer_id, false):
		respawn(p, _deck_point(1.0))
	else:
		respawn(p, spawn_point(p.peer_id, randi() % 6))


func on_prop_fell(prop) -> void:
	if prop.has_meta("marker"):
		reset_prop(prop, Vector3(0, 1.5, 0))
		return
	if prop == dog:
		reset_prop(prop, Vector3(0, 1.0, -6))
		return
	super.on_prop_fell(prop)


func on_slap(a, b) -> void:
	if b == dog and dog != null and is_instance_valid(dog):
		_dog_hit(a.peer_id if a != null and a.has_meta("is_player") else 0, "a slap")


func is_over() -> bool:
	return _winner >= 0 and _pause <= 1.0


func prompt_for(p) -> String:
	var st: Array = _st.get(p.peer_id, [])
	if st.is_empty():
		return ""
	if st[4]:
		return "You're OUT: {grab} a water balloon, {slap} to throw. Splash teammates = wash paint off, enemies = knock over"
	var parts: Array = []
	if not st[2]:
		parts.append("BISCUIT HAS YOUR MARKER: chase him and {grab} him (or grab a dropped marker)")
	elif int(p.net_flags) & 1:
		parts.append("let go to shoot again")
	else:
		var pk: String = st[3]
		var pw := "  RAPID FIRE!" if pk == "rapid" else ("  MEGA BALLS!" if pk == "mega" else "")
		var spr: String = ("[%s]" % game.hud.key_of("sprint")) if game.hud != null else "Sprint"
		parts.append("Hold {slap} FIRE   {use} Dive   %s Sprint   Paint %d/%d   Hits %d/%d%s" % [spr, st[1], AMMO_MAX, st[0], HITS_OUT, pw])
		if st[1] <= 0 and pk != "rapid":
			parts[0] = "OUT OF PAINT: run back to your base bucket!   Hits %d/%d" % [st[0], HITS_OUT]
	return "    ".join(PackedStringArray(parts))


func hud() -> Dictionary:
	var lines: Array = ["%s %d  -  %d %s   (first to 2)" % [TEAM_NAMES[0], points[0], points[1], TEAM_NAMES[1]]]
	if round_n > 0:
		var a0 := alive_of(0)
		var a1 := alive_of(1)
		lines.append("RED %s %d left     BLUE %s %d left" % ["O".repeat(a0) + "x".repeat(team_players(0).size() - a0), a0,
			"O".repeat(a1) + "x".repeat(team_players(1).size() - a1), a1])
		var names: Array = []
		for pr in active:
			names.append(PROBLEM_NAMES[pr])
		if not names.is_empty():
			lines.append("Round %d: %s" % [round_n, " + ".join(PackedStringArray(names))])
			lines.append(PROBLEM_TIPS[active[-1]])
		else:
			lines.append("Round %d" % round_n)
	var h := {"title": title, "timer": maxf(0.0, ROUND_TIME - round_t) if _pause <= 0.0 and round_n > 0 else -1.0, "lines": lines}
	if _pause > 0.0 and round_n > 0:
		if _winner >= 0:
			h["center"] = ("%s WINS THE MATCH" % TEAM_NAMES[_winner]) if _winner < 2 else "IT'S A DRAW"
		else:
			h["center"] = "%s\nRound %d in %d" % ["%s takes round %d" % [TEAM_NAMES[_round_winner], round_n] if _round_winner >= 0 else "Draw round", round_n + 1, ceili(_pause)]
	return h


func results_text() -> String:
	var lines: Array = ["BACKYARD PAINTBALL", ""]
	if _winner == 0 or _winner == 1:
		var names: Array = []
		for pid in team_ids(_winner):
			names.append(_nm(pid))
		lines.append("%s WINS %d-%d" % [TEAM_NAMES[_winner], points[_winner], points[1 - _winner]])
		lines.append(", ".join(PackedStringArray(names)))
		note_all(team_ids(_winner), "Won paintball")
	else:
		lines.append("A DRAW. Everyone is purple now.")
	lines.append("")
	award(lines, tags, "Sharpshooter: %s (%d hits)")
	award(lines, outs_by, "Eliminator: %s (%d outs)")
	award(lines, balloon_hits, "Heckler of the year: %s (%d balloon hits)")
	award(lines, dives, "Action hero: %s (%d dives)")
	award(lines, survived, "Untouchable: %s (survived %d rounds)")
	award(lines, painted, "Human canvas: %s (painted %d times)", "shame")
	award(lines, ff, "Friendly fire: %s (%d teammates painted)", "shame")
	award(lines, dog_victims, "Lost a marker to a dog: %s (%d times)", "shame")
	award(lines, dog_catchers, "Dog catcher: %s (sent Biscuit inside %d times)")
	return "\n".join(PackedStringArray(lines))


# ------------------------------------------------------------------ sync to clients

func _sync() -> void:
	var st := {}
	for p in players():
		var pid: int = p.peer_id
		st[pid] = [int(hits.get(pid, 0)), int(ammo.get(pid, 0)), bool(armed.get(pid, true)), str(power.get(pid, {}).get("kind", "")), bool(out.get(pid, false))]
	_fx_all("_c_state", [st, wind, _ground.get_meta("slippery", false) if _ground else false, _sprk_phase if _sprk_on else -1.0, [head_t[0] > 0.0, head_t[1] > 0.0]])


## Client: a big "OUT OF PAINT" when your marker runs dry (the small prompt was easy to miss), and
## again every couple of seconds while you keep pulling the trigger on an empty marker.
var _my_paint := -1
var _dry_t := 0.0
func _paint_alert(mine) -> void:
	if mine == null or game == null or game.hud == null:
		return
	var a := int(mine[1])
	var empty: bool = a <= 0 and str(mine[3]) != "rapid" and bool(mine[2]) and not bool(mine[4])
	var now := Time.get_ticks_msec() * 0.001
	if empty and (_my_paint > 0 or (Input.is_action_pressed("slap") and now > _dry_t)):
		game.hud.announce("OUT OF PAINT!  Run back to your base bucket to refill", true)
		AudioS.ui("click")
		_dry_t = now + 2.5
	elif not empty and _my_paint == 0 and a > 0:
		game.hud.announce("Paint refilled", false)
	_my_paint = a


## Run a client-visual method here (if we draw anything) and on every client.
func _fx_all(method: String, args: Array) -> void:
	if not Net.dedicated:
		callv(method, args)
	for pid in Net.players.keys():
		if pid != 1:
			callv("rpc_id", [pid, method] + args)


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_state(st: Dictionary, w: Vector3, rain: bool, sprk: float, heads: Array) -> void:
	_st = st
	_paint_alert(st.get(multiplayer.get_unique_id()))
	_cl_heads = heads
	_cl_wind = w
	_cl_rain = rain
	_cl_sprk = sprk
	if _rain:
		_rain.emitting = rain
		for l in get_tree().get_nodes_in_group("sun"):
			l.light_energy = float(l.get_meta("base_energy", 1.1)) * (0.4 if rain else 1.0)
	if _leaves:
		_leaves.emitting = w.length() > 0.1
		if w.length() > 0.1:
			_leaves.direction = w.normalized()
			_leaves.gravity = w * 1.5 + Vector3.DOWN * 1.0


@rpc("authority", "call_remote", "unreliable")
func _c_shot(id: int, pos: Vector3, vel: Vector3, team: int, big: bool) -> void:
	var mi := MeshInstance3D.new()
	var sm := SphereMesh.new()
	sm.radius = 0.2 if big else 0.09
	sm.height = sm.radius * 2.0
	sm.radial_segments = 8
	sm.rings = 4
	mi.mesh = sm
	mi.material_override = _paint_mat(TEAM_COLORS[team] if team >= 0 else Color.WHITE)
	add_child(mi)
	mi.global_position = pos
	_blobs[id] = [mi, vel, 0.0]
	Audio_at("impact_light", pos, 0.35, 2.4)


@rpc("authority", "call_remote", "unreliable")
func _c_hit(id: int, pos: Vector3, normal: Vector3, team: int, eid: int, local: Vector3, big: bool) -> void:
	var b = _blobs.get(id)
	if b != null:
		if is_instance_valid(b[0]):
			b[0].queue_free()
		_blobs.erase(id)
	if team < 0:
		return
	var col: Color = TEAM_COLORS[team]
	Audio_at("splat", pos, 0.5 if not big else 1.0, 1.4)
	var ent = game.entities.get(eid) if eid != 0 else null
	if ent != null and is_instance_valid(ent):
		var blob := MeshInstance3D.new()
		var sm := SphereMesh.new()
		sm.radius = 0.16 if not big else 0.3
		sm.height = sm.radius * 1.2
		blob.mesh = sm
		blob.material_override = _paint_mat(col)
		ent.add_child(blob)
		blob.position = local
		var list: Array = _paint.get(eid, [])
		list.append(blob)
		_paint[eid] = list
	else:
		_splat_at(pos, normal, col, 0.5 if big else randf_range(0.22, 0.38))
	Fx.spawn(self, "splat", pos, 0.35 if not big else 0.9)
	var fxm: MeshInstance3D = get_child(get_child_count() - 1)
	if fxm and fxm.material_override is StandardMaterial3D:
		(fxm.material_override as StandardMaterial3D).albedo_color = Color(col, 0.9)


@rpc("authority", "call_remote", "reliable")
func _c_wash(eid: int) -> void:
	var list: Array = _paint.get(eid, [])
	var n := maxi(1, int(ceil(list.size() / 2.0)))
	for i in mini(n, list.size()):
		var b = list.pop_front()
		if is_instance_valid(b):
			b.queue_free()
	_paint[eid] = list


@rpc("authority", "call_remote", "reliable")
func _c_clear() -> void:
	for eid in _paint:
		for b in _paint[eid]:
			if is_instance_valid(b):
				b.queue_free()
	_paint.clear()
	for s in _splats:
		if is_instance_valid(s):
			s.queue_free()
	_splats.clear()


# ------------------------------------------------------------------ client visuals

const Fx = preload("res://scripts/fx.gd")
const AudioS = preload("res://scripts/audio.gd")
static var _pmats := {}


static func Audio_at(ev: String, pos: Vector3, size: float, pitch: float) -> void:
	AudioS.at(ev, pos, size, pitch)


static func _paint_mat(c: Color) -> StandardMaterial3D:
	var k := c.to_html()
	if not _pmats.has(k):
		var m := StandardMaterial3D.new()
		m.albedo_color = c
		m.roughness = 0.3
		m.emission_enabled = true
		m.emission = c * 0.25
		_pmats[k] = m
	return _pmats[k]


func _splat_at(pos: Vector3, normal: Vector3, col: Color, r: float) -> void:
	var mi := MeshInstance3D.new()
	var cm := CylinderMesh.new()
	cm.top_radius = r
	cm.bottom_radius = r
	cm.height = 0.02
	cm.radial_segments = 10
	mi.mesh = cm
	mi.material_override = _paint_mat(col)
	add_child(mi)
	var n := normal.normalized() if normal.length() > 0.1 else Vector3.UP
	var x := n.cross(Vector3.FORWARD if absf(n.z) < 0.9 else Vector3.RIGHT).normalized()
	mi.global_transform = Transform3D(Basis(x, n, x.cross(n)).rotated(n, randf() * TAU), pos + n * 0.015)
	mi.scale = Vector3(randf_range(0.8, 1.3), 1, randf_range(0.8, 1.3))
	_splats.append(mi)
	if _splats.size() > 350:
		var old = _splats.pop_front()
		if is_instance_valid(old):
			old.queue_free()


func _build_client_fx() -> void:
	_reticle = Build.label(self, "+", Vector3.ZERO, 90, Color(1, 1, 1, 0.9))
	_reticle.no_depth_test = true
	_reticle.top_level = true
	_reticle.visible = false
	_lock_ring = Build.label(self, "[  ]", Vector3.ZERO, 80, Color(1, 0.95, 0.3))
	_lock_ring.no_depth_test = true
	_lock_ring.top_level = true
	_lock_ring.visible = false
	var sm := SphereMesh.new()
	sm.radius = 0.14
	sm.height = 0.28
	sm.radial_segments = 8
	sm.rings = 4
	var wm := Build.mat(Color(0.55, 0.8, 1.0, 0.65))
	for i in SPRINKLERS.size():
		var arr: Array = []
		for k in 12:
			var mi := MeshInstance3D.new()
			mi.mesh = sm
			mi.material_override = wm
			mi.visible = false
			add_child(mi)
			arr.append(mi)
		_jets.append(arr)
	_rain = CPUParticles3D.new()
	_rain.amount = 500
	_rain.lifetime = 0.8
	_rain.emission_shape = CPUParticles3D.EMISSION_SHAPE_BOX
	_rain.emission_box_extents = Vector3(22, 0.5, 18)
	_rain.direction = Vector3.DOWN
	_rain.spread = 3.0
	_rain.gravity = Vector3(0, -30, 0)
	_rain.initial_velocity_min = 10.0
	_rain.initial_velocity_max = 14.0
	var rm := BoxMesh.new()
	rm.size = Vector3(0.02, 0.5, 0.02)
	rm.material = Build.mat(Color(0.7, 0.8, 1.0, 0.5))
	_rain.mesh = rm
	_rain.position = Vector3(0, 14, 0)
	_rain.emitting = false
	add_child(_rain)
	_leaves = CPUParticles3D.new()
	_leaves.amount = 160
	_leaves.lifetime = 2.0
	_leaves.emission_shape = CPUParticles3D.EMISSION_SHAPE_BOX
	_leaves.emission_box_extents = Vector3(18, 1.5, 14)
	_leaves.spread = 25.0
	_leaves.initial_velocity_min = 10.0
	_leaves.initial_velocity_max = 16.0
	_leaves.angular_velocity_min = -300
	_leaves.angular_velocity_max = 300
	var lm := BoxMesh.new()
	lm.size = Vector3(0.18, 0.02, 0.12)
	lm.material = Build.mat(Color(0.85, 0.55, 0.15))
	_leaves.mesh = lm
	_leaves.position = Vector3(0, 1.5, 0)
	_leaves.emitting = false
	add_child(_leaves)


func _process(dt: float) -> void:
	if Net.dedicated or game == null:
		return
	# Blobs in flight (same arc as the server's)
	for id in _blobs.keys():
		var b: Array = _blobs[id]
		var mi: MeshInstance3D = b[0]
		b[2] += dt
		if not is_instance_valid(mi) or b[2] > 2.6:
			if is_instance_valid(mi):
				mi.queue_free()
			_blobs.erase(id)
			continue
		var v: Vector3 = b[1]
		v += (Vector3.DOWN * SHOT_G + _cl_wind * 0.6) * dt
		b[1] = v
		mi.global_position += v * dt
	# Sprinkler jets
	for i in _jets.size():
		var on := _cl_sprk >= 0.0
		var a := jet_angle(i, _cl_sprk) if on else 0.0
		var dir := Vector3(cos(a), 0, sin(a))
		var s: Vector3 = SPRINKLERS[i]
		for k in _jets[i].size():
			var mi: MeshInstance3D = _jets[i][k]
			mi.visible = on
			if on:
				var f: float = (k + 1) / 12.0
				mi.global_position = s + dir * JET_LEN * f + Vector3.UP * (0.3 + sin(f * PI) * 1.4)
				mi.scale = Vector3.ONE * (0.6 + f)
	# Markers in everyone's hands; the reticle for me
	for pid in game.players_by_peer:
		var p = game.players_by_peer[pid]
		if not is_instance_valid(p):
			continue
		var st: Array = _st.get(pid, [0, 0, true, "", false])
		var g = _guns.get(p.eid)
		if g == null or not is_instance_valid(g):
			g = Node3D.new()
			p.add_child(g)
			Build.add_parts(g, _marker_parts(TEAM_COLORS[maxi(0, p.team)], true), true)
			g.position = Vector3(0.28, 0.3, -0.45)
			_guns[p.eid] = g
		g.visible = st[2] and not st[4] and not (int(p.net_flags) & 1)
		_scale_head(p, 2.6 if p.team >= 0 and p.team < 2 and _cl_heads[p.team] else 1.0, dt)
	_update_reticle()


func _update_reticle() -> void:
	if _reticle == null:
		return
	var me = game.players_by_peer.get(multiplayer.get_unique_id()) if multiplayer.has_multiplayer_peer() else null
	var st: Array = _st.get(multiplayer.get_unique_id(), [])
	if me == null or not is_instance_valid(me) or st.is_empty() or st[4] or not st[2] or game.rig == null or (int(me.net_flags) & 1):
		_reticle.visible = false
		_lock_ring.visible = false
		return
	var aim: Vector3 = game.rig.aim()
	var flat := Vector3(aim.x, 0, aim.z).normalized()
	var origin: Vector3 = me.global_position + Vector3.UP * 0.45 + flat * 0.5
	var space := get_world_3d().direct_space_state
	var xh := Aim.cam_point(space, get_tree(), game.rig.cam.global_position, aim, [me.get_rid()])   # (as the server: player.gd crosshair)
	var res := aim_shot(origin, aim, me.team, game.players_by_peer.values(), space, [me.get_rid()], xh.p)
	var lock = res[1]
	_lock_ring.visible = lock != null
	if lock != null:
		_lock_ring.global_position = lock.global_position + Vector3.UP * 0.2
		_reticle.visible = false
		return
	# Follow the arc to where it lands
	var pos := origin
	var v: Vector3 = res[0] * SHOT_SPEED
	var land := Vector3.INF
	for i in 60:
		var step := 1.0 / 30.0
		v += (Vector3.DOWN * SHOT_G + _cl_wind * 0.6) * step
		var nxt := pos + v * step
		var rq := PhysicsRayQueryParameters3D.create(pos, nxt)
		rq.exclude = [me.get_rid()]
		var hit := space.intersect_ray(rq)
		if not hit.is_empty():
			land = hit["position"]
			break
		pos = nxt
	_reticle.visible = land != Vector3.INF
	if _reticle.visible:
		_reticle.global_position = land + Vector3.UP * 0.1


## BIG HEAD: scale the character's head bone (the Kenney rigs have one). Eases in and out.
func _scale_head(p, want: float, dt: float) -> void:
	var cur: float = _head_s.get(p.eid, 1.0)
	if is_equal_approx(cur, want) and is_equal_approx(want, 1.0):
		return
	cur = move_toward(cur, want, dt * 4.0)
	_head_s[p.eid] = cur
	var sk = p.get_meta("pb_skel") if p.has_meta("pb_skel") else null
	if sk == null or not is_instance_valid(sk):
		var found: Array = p.find_children("*", "Skeleton3D", true, false)
		if found.is_empty():
			return
		sk = found[0]
		p.set_meta("pb_skel", sk)
		p.set_meta("pb_head", sk.find_bone("head"))
	var bi: int = p.get_meta("pb_head", -1)
	if bi >= 0:
		sk.set_bone_pose_scale(bi, Vector3.ONE * cur)


# ------------------------------------------------------------------ lab: dummy teams (--lab=paintball, paintball_1v1)

var _dummies: Array = []


func _lab_tick_bots(_dt: float) -> void:
	if not Net.lab.begins_with("paintball"):
		return
	var per := 6 if Net.lab == "paintball" else (1 if Net.lab in ["paintball_1v1", "paintball_bighead"] else 3)
	if _dummies.is_empty():
		var me = game.players_by_peer.get(1)
		teams[1] = 0
		if me:
			me.team = 0
		for k in per * 2 - 1:
			var pid := 900 + k
			var t := 1 if k % 2 == 0 else 0
			teams[pid] = t
			_dummies.append(game.spawn("player", spawn_point(pid, k), {"peer": pid, "name": "D%d" % k, "color": Color.GRAY, "team": t, "hat": TEAM_COLORS[t]}))
		for d in _dummies:
			ammo[d.peer_id] = AMMO_MAX
			armed[d.peer_id] = true
		lab_m["players"] = per * 2
	var all: Array = _dummies.duplicate()
	if game.players_by_peer.has(1):
		all.append(game.players_by_peer[1])
	for p in all:
		if not is_instance_valid(p):
			continue
		var pid: int = p.peer_id
		# Bots: walk toward the nearest enemy, strafe a bit, fire when one is in view.
		var best = null
		var bd := 1e9
		for q in all:
			if is_instance_valid(q) and q.team != p.team and not out.get(q.peer_id, false):
				var d: float = q.global_position.distance_to(p.global_position)
				if d < bd:
					bd = d
					best = q
		var m := Vector2.ZERO
		var a := Vector3(0, -0.37, -1)
		var b := 0
		if out.get(pid, false):
			# Heckler bots: walk to a balloon, pick it up, lob it at the nearest enemy.
			if p.grab_target != null and is_instance_valid(p.grab_target):
				if best != null and fmod(_clock + pid * 0.5, 1.5) < 0.1:
					var tb: Vector3 = best.global_position - p.global_position
					a = (Vector3(tb.x, 0, tb.z).normalized() + Vector3.UP * 0.2).normalized()
					b = 2 | 4
				else:
					b = 2
			else:
				var nb = null
				var nd := 1e9
				for bl in _balloons:
					if not is_instance_valid(bl):
						continue
					var dd: float = bl.global_position.distance_to(p.global_position)
					if dd < nd:
						nd = dd
						nb = bl
				if nb != null:
					var tb: Vector3 = nb.global_position - p.global_position
					m = Vector2(tb.x, tb.z).normalized() * (1.0 if nd > 0.9 else 0.2)
					a = Vector3(tb.x, -0.5, tb.z).normalized()
					b = 2 if nd < 1.6 else 0
		elif best != null:
			var to: Vector3 = best.global_position - p.global_position
			to.y = 0.0
			var f: Vector3 = to.normalized()
			var side := Vector3(-f.z, 0, f.x) * sin(_clock * 1.3 + pid)
			var mv := (f * (1.0 if bd > 9.0 else 0.1) + side * 0.6).limit_length(1.0)
			if int(ammo.get(pid, 0)) <= 0:
				var home: Vector3 = BASES[p.team] - p.global_position
				mv = Vector3(home.x, 0, home.z).normalized()
			if not armed.get(pid, true) and dog != null and is_instance_valid(dog):
				var dd: Vector3 = dog.global_position - p.global_position
				mv = Vector3(dd.x, 0, dd.z).normalized()
				b |= 2
			m = Vector2(mv.x, mv.z)
			a = (f * 0.93 + Vector3.DOWN * 0.37).normalized()
			if bd < 22.0 and fmod(_clock + pid * 0.37, 2.0) < 1.4:
				b |= 4
		if Net.lab == "paintball_bighead" and pid == 1 and big_heads == 0 and not _crates.is_empty() and is_instance_valid(_crates[0]):
			var tc: Vector3 = _crates[0].global_position - p.global_position
			m = Vector2(tc.x, tc.z).normalized()   # host runs for the crate
			b = 16
		if Net.lab == "paintball_dog" and pid == 1 and dog != null and is_instance_valid(dog):
			lab_m["host_dog_dist_min"] = minf(float(lab_m.get("host_dog_dist_min", 99.0)), p.global_position.distance_to(dog.global_position))
		if Net.lab == "paintball_dog" and pid == 1 and dog != null and is_instance_valid(dog) and armed.get(1, true):
			var td: Vector3 = dog.global_position - p.global_position
			a = (Vector3(td.x, 0, td.z).normalized() * 0.93 + Vector3.DOWN * 0.37).normalized()   # host hunts Biscuit
			m = Vector2(td.x, td.z).normalized() * (0.0 if td.length() < 6.0 else 1.0)
			b = 4
		if Net.lab == "paintball_bighead" and big_heads == 0 and pid != 1:
			b = 0   # hold fire until the crate is grabbed
		game.inputs[pid] = {"m": m, "a": a, "b": b}
	lab_m["shots"] = shots_fired
	lab_m["hits"] = hits_landed
	lab_m["outs"] = outs_by.values().reduce(func(x, y): return x + y, 0)
	lab_m["points"] = points
	lab_m["t"] = snappedf(_clock, 0.1)
	if _winner >= 0 or _clock > 150.0:
		lab_m["winner"] = _winner
		lab_m["balloon_hits"] = balloon_hits.values().reduce(func(x, y): return x + y, 0)
		lab_m["balloon_splats"] = balloon_splats
		lab_m["big_heads"] = big_heads
		lab_m["big_head_hits"] = big_head_hits
		lab_m["dog_steals"] = dog_victims.values().reduce(func(x, y): return x + y, 0)
		lab_m["dog_hits_last"] = dog_hits
		lab_m["dog_sent_inside"] = dog_catchers.values().reduce(func(x, y): return x + y, 0)
		if Net.lab == "paintball_dog":
			lab_m["dog_ok"] = int(lab_m["dog_sent_inside"]) >= 1 and float(lab_m.get("min_gap_same_player", 999.0)) >= DOG_IMMUNE
		lab_m["ok"] = _winner in [0, 1] and hits_landed > 0 and (lab_m.get("rounds", []) as Array).size() >= 2
		lab_report()


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## Your base (spawn). Out this round: the deck. Not a free retreat to the ammo crate in a firefight.
func unstuck_point(p) -> Vector3:
	if out.get(p.peer_id, false) or _out_t.has(p.peer_id):
		return _deck_point(1.0)
	return super(p)


func unstuck_allowed(p) -> String:
	if out.get(p.peer_id, false):
		return ""
	for o in players():
		if o != p and o.team != p.team and not out.get(o.peer_id, false) and o.global_position.distance_to(p.global_position) < 10.0:
			return "Enemies nearby: no free trips back to base."
	return ""
