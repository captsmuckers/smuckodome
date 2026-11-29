extends "res://scripts/modes/round_mode.gd"
## CRITTER COURT: rocket dodgeball where getting hit turns you into an animal (Teams, best of 3).
## Design: docs/designs/animal_dodgeball.md. Made with the mini-game kit: docs/MINIGAMES.md.
##
## The court: RED (x < 0) and BLUE (x > 0) halves split by a net at x = 0 (a player-only barrier that
## rockets fly over). Everyone carries a foam rocket launcher that belongs to the mode (not a prop):
## {slap} fires where you look, reload at your team's ROCKET RACK, {use} dives. A direct hit (or the 1 m
## inner blast) of an ENEMY rocket turns you into a random animal; the outer splash (1-3 m) only shoves
## and knocks you down. Your own rocket never turns you: its splash is a rocket jump. A catch ({grab}
## pressed in the last 0.3 s before a rocket hits you, facing it) turns the SHOOTER instead. Hold a
## teammate up and they take the hit (human shield).
## Animals go to THE PEN, a raised show ring beside the court: ring out an enemy animal and you come
## back human (once a round, then you wear the cone of shame). A team with nobody human on the court
## loses the round; at the buzzer more humans wins, then more animals made, then it's a draw.
##
## How it's built (networking, see docs/briefs/fable_network_review_answer.md):
## - Rockets are not entities: the server sends a launch event (_c_rocket) and an impact event
##   (_c_boom); clients fly the same arc themselves and draw the landing ring.
## - Animals are the player's own body: the server swaps the capsule for a short one, sets the mass
##   (60 kg x weight) and filters the player's input (speed, no grabbing/slapping); clients hide the
##   body and build the animal look under the puppet from the 10 Hz mode state (_c_state). No extra
##   entities per animal.
## - Golden rockets, racks, stink clouds and webs are mode state / events, not entities.
##
## Tuning knobs: the constants below. Labs (META.labs): critter_rocket (the rules of a hit),
## critter_match (bot matches, court only in M1).

const META := {
	"id": "critter_court",
	"name": "CRITTER COURT",
	"type": "Teams",
	"quick": true,
	"players": [2, 12],
	"author": "Claude",
	"card": {
		"goal": "Hit the other team with rockets. Turn all of them into animals before they do it to you.",
		"how": [
			"{slap} fires a rocket where you look. Reload at your rack. {use} dives out of the way.",
			"Hit? You're an animal in the Pen. Knock an enemy animal off the ring to come back, once.",
			"{grab} right before a rocket hits you to CATCH it: the shooter becomes an animal.",
		],
		"tip": "Hold your teammate up as a shield. They'll understand.",
		"team": "Teams",
	},
	"shot_cam": "-22,15,14,0,0,-6",
	"labs": ["critter_rocket", "critter_match"],
}

const Animals = preload("res://games/critter_court/animals.gd")
const Fx = preload("res://scripts/fx.gd")
const Audio = preload("res://scripts/audio.gd")

# ---------------------------------------------------------------- the court
const SIZES := [
	{"hx": 9.0, "hz": 7.0, "racks": 1, "gold": 2, "pen_r": 4.0},
	{"hx": 12.0, "hz": 9.0, "racks": 2, "gold": 4, "pen_r": 5.0},
	{"hx": 15.0, "hz": 11.0, "racks": 2, "gold": 6, "pen_r": 6.0},
]
const EDGE_Z := -11.0         # the court's sideline next to the Pen (the same for every size)
const COURT_COLORS := [Color(0.78, 0.42, 0.36), Color(0.38, 0.52, 0.78)]
const LINE := Color(0.96, 0.96, 0.92)

# ---------------------------------------------------------------- the launcher
const R_SPEED := 17.0         # rocket speed (m/s)
const R_G := 3.0              # light gravity on rockets
const R_LIFE := 4.0           # a rocket fizzles after this long
const R_RAD := 0.5            # rocket-body hit radius against a player's capsule axis
const ELEV_BIAS := 20.0       # the default camera pitch (-24) fires almost level; look up to lob
const ASSIST_DEG := 5.0       # soft aim assist cone...
const ASSIST_RANGE := 25.0    # ...and range
const RELOAD := 0.9           # after each shot
const CARRY_MAX := 3          # rockets carried besides the one in the tube
const RACK_R := 2.0           # stand this close to your rack...
const RACK_T := 0.6           # ...for +1 rocket every this many seconds
const INNER := 1.0            # inner blast: turns you into an animal
const OUTER := 3.0            # outer splash: shove + knockdown
const SPLASH_V := 9.0         # max splash shove (m/s)
const JUMP_V := 7.5           # your own rocket's push (rocket jump)
const GOLD_K := 1.6           # golden rockets: splash x this
const CATCH_WIN := 0.3        # press {grab} this close before impact to catch
const CATCH_ANG := 60.0       # ...with the rocket coming from within this angle of where you face
const DIVE_CD := 1.4
const DIVE_LOW := 0.55        # divers lie low this long
const PROTECT := 1.5          # landing protection after a comeback
const BEAT := 1.2             # the transformation beat (poof, roulette, carrier)

# ---------------------------------------------------------------- the Pen
const PEN := Vector3(0, 0, -20.0)
const PEN_Y := 1.4            # platform top
const MUD_R := 9.5
const ROUND_TIME := 75.0

# ---------------------------------------------------------------- state (server)
var size_i := 2
var ps := {}                  # pid -> player state (see _fresh_state)
var rockets: Array = []       # {id, pos, vel, team, by, t, gold, rid}
var _rid := 1
var golds: Array = []         # [Vector3 pos, team] golden rockets lying on the court
var covers: Array = []        # cover prop entities
var _clock := 0.0
var _round_t := 0.0
var _raw := {}                # pid -> the player's real input (before this mode filters it)
var _rprev := {}              # pid -> raw buttons last tick
var _press := {}              # pid -> raw buttons pressed this tick
var _sync_t := 0.0
var _dirty := false
var feed: Array = []          # [text, time]
var turned := [0, 0]          # animals made by each team this round
var my_bots: Array = []
var _bt := 0.0
var _round_start_t := 0.0
var _last_human_called := [false, false]
# whole-match stats (awards)
var zookeeper := {}
var butterfingers := {}
var shield_holder := {}
var shield_taken := {}
var friendly_fire := {}
var catches := {}
var rocket_jumps := {}
var shots := 0
var round_lengths: Array = []
var catches_total := 0
var comebacks_total := 0
var repeat_rolls := 0

# ---------------------------------------------------------------- state (client)
var _cl := {}                 # pid -> [form, kind, cone, ticket, tube, spare, reloading, prot, gold, beat, in_pen]
var _cl_size := -1
var _cl_golds: Array = []
var _cl_pen_r := 6.0
var _cl_warn := false
var _fly := {}                # rocket id -> {node, vel, t, ring, trail}
var _looks := {}              # pid -> {"key", "look", "extra": [...]}
var _launchers := {}          # pid -> node
var _size_nodes: Array = [[], [], []]   # per court size: [node, ...] (visuals and barriers)
var _size_bars: Array = [[], [], []]    # per court size: barrier bodies
var _gold_nodes: Array = []
var _reticle: MeshInstance3D = null
var _platform: StaticBody3D = null
var _plat_mesh: CylinderMesh = null
var _plat_shape: CylinderShape3D = null
var _warn_ring: MeshInstance3D = null
var _rail: Node3D = null
var _rail_r := -1.0
var _my_ammo := -1
var _told := {}
var _yaw_key := ""


func _init() -> void:
	super()
	round_time = ROUND_TIME
	cam_dist = 8.5
	cam_pitch = -24.0
	kill_y = -8.0
	spawn_center = Vector3(-6, 1, 0)


# ================================================================ geometry helpers (all peers)

static func size_of(i: int) -> Dictionary:
	return SIZES[clampi(i, 0, SIZES.size() - 1)]


static func court_cz(i: int) -> float:
	return EDGE_Z + float(size_of(i)["hz"])


static func side(t: int) -> float:
	return -1.0 if t == 0 else 1.0


static func rack_points(i: int, t: int) -> Array:
	var s := size_of(i)
	var cz := court_cz(i)
	var x: float = side(t) * (float(s["hx"]) - 1.6)
	if int(s["racks"]) == 1:
		return [Vector3(x, 0, cz)]
	return [Vector3(x, 0, cz - float(s["hz"]) * 0.5), Vector3(x, 0, cz + float(s["hz"]) * 0.5)]


func _size_for(n: int) -> int:
	if n <= 4:
		return 0
	return 1 if n <= 8 else 2


# ================================================================ the level (every peer, deterministic)

func build_static() -> void:
	Build.box(self, Vector3(80, 1, 80), Vector3(0, -0.5, -8), GRASS)
	Build.surround(self, Vector3(0, 0, -6), Vector2(24, 24), 7)
	var big := size_of(2)
	var hx: float = big["hx"]
	var hz: float = big["hz"]
	var cz := court_cz(2)
	# the sport court: team-tinted halves, white lines
	for t in 2:
		Build.box(self, Vector3(hx, 0.06, hz * 2.0), Vector3(side(t) * hx * 0.5, 0.03, cz), COURT_COLORS[t])
	Build.box(self, Vector3(0.12, 0.07, hz * 2.0), Vector3(0, 0.04, cz), LINE, Vector3.ZERO, false)
	for i in 2:
		var s := size_of(i)
		var z0 := court_cz(i)
		for t in 2:
			# smaller courts: painted lines where their hedges stand
			Build.box(self, Vector3(0.08, 0.065, float(s["hz"]) * 2.0), Vector3(side(t) * float(s["hx"]), 0.035, z0), LINE.darkened(0.15), Vector3.ZERO, false)
		Build.box(self, Vector3(float(s["hx"]) * 2.0, 0.065, 0.08), Vector3(0, 0.035, EDGE_Z + float(s["hz"]) * 2.0), LINE.darkened(0.15), Vector3.ZERO, false)
	# the net: low posts and a see-through mesh. Players can't cross (barrier); rockets fly over it.
	for z in [EDGE_Z, EDGE_Z + hz * 2.0]:
		Build.cyl(self, 0.07, 1.3, Vector3(0, 0.65, z), Color(0.3, 0.3, 0.32))
	Build.box(self, Vector3(0.05, 0.55, hz * 2.0), Vector3(0, 0.95, cz), Color(0.95, 0.95, 0.95, 0.45), Vector3.ZERO, false)
	Build.box(self, Vector3(0.07, 0.07, hz * 2.0), Vector3(0, 1.24, cz), WHITE, Vector3.ZERO, false)
	Build.barrier(self, Vector3(1.0, 10.0, hz * 2.0 + 2.0), Vector3(0, 5.0, cz))
	Build.paint(self, "CRITTER COURT", Vector3(0, 0.08, cz + hz - 1.6), 110, Color(1, 1, 1, 0.8))
	# hedges around each court size (only the active one shows and blocks)
	for i in 3:
		_build_hedges(i)
	# racks (per size; only the active size's racks show)
	for i in 3:
		for t in 2:
			for rp in rack_points(i, t):
				_size_nodes[i].append(_build_rack(rp, t))
	_build_pen()
	if not Net.dedicated:
		_build_client_fx()
	_apply_size(2)


func _build_hedges(i: int) -> void:
	var s := size_of(i)
	var hx: float = s["hx"]
	var hz: float = s["hz"]
	var cz := court_cz(i)
	var h := 1.1
	var hedge := Color(0.22, 0.48, 0.2)
	var walls := [
		[Vector3(0.7, h, hz * 2.0 + 0.7), Vector3(-hx - 0.35, h * 0.5, cz)],
		[Vector3(0.7, h, hz * 2.0 + 0.7), Vector3(hx + 0.35, h * 0.5, cz)],
		[Vector3(hx * 2.0 + 1.4, h, 0.7), Vector3(0, h * 0.5, EDGE_Z - 0.35)],
		[Vector3(hx * 2.0 + 1.4, h, 0.7), Vector3(0, h * 0.5, EDGE_Z + hz * 2.0 + 0.35)],
	]
	for w in walls:
		var size: Vector3 = w[0]
		var pos: Vector3 = w[1]
		var n := Build.box(self, size, pos, hedge, Vector3.ZERO, false)
		_size_nodes[i].append(n)
		# tall invisible player-only wall: nobody rocket-jumps off the court (rockets pass through)
		var bar := Build.barrier(self, Vector3(size.x, 7.0, size.z), Vector3(pos.x, 3.5, pos.z))
		_size_bars[i].append(bar)


func _build_rack(at: Vector3, t: int) -> Node3D:
	var root := Node3D.new()
	root.position = at
	add_child(root)
	if Net.dedicated:
		return root
	var ring := MeshInstance3D.new()
	var tm := TorusMesh.new()
	tm.inner_radius = RACK_R - 0.15
	tm.outer_radius = RACK_R
	ring.mesh = tm
	ring.scale = Vector3(1, 0.15, 1)
	ring.position = Vector3(0, 0.07, 0)
	ring.material_override = Build.mat(Color(TEAM_COLORS[t], 0.9))
	root.add_child(ring)
	Build.box(root, Vector3(0.3, 0.9, 1.4), Vector3(side(t) * 0.5, 0.45, 0), WOOD, Vector3.ZERO, false)
	for k in 3:
		var r := Build.cyl(root, 0.13, 0.9, Vector3(side(t) * 0.25, 0.25 + k * 0.28, -0.4 + k * 0.4), TEAM_COLORS[t].lightened(0.3), Vector3(0, 0, 90), false)
		r.rotation_degrees = Vector3(0, 0, 90)
	Build.paint(root, "ROCKET RACK", Vector3(-side(t) * 0.0, 0.09, RACK_R + 0.5), 54, Color(TEAM_COLORS[t].lightened(0.4), 0.9))
	return root


func _build_pen() -> void:
	# mud moat
	Build.box(self, Vector3(MUD_R * 2.0, 0.08, MUD_R * 2.0), PEN + Vector3(0, 0.04, 0), Color(0.36, 0.24, 0.13), Vector3.ZERO, false)
	# a fence around the mud so nobody wanders off (player-only)
	for a in 12:
		var ang := TAU * a / 12.0
		var p := PEN + Vector3(cos(ang), 0, sin(ang)) * (MUD_R + 0.3)
		var bar := Build.barrier(self, Vector3(5.2, 8.0, 0.6), p + Vector3.UP * 4.0)
		bar.rotation.y = -ang + PI * 0.5
	Build.fence_line(self, PEN + Vector3(-MUD_R - 0.3, 0, -MUD_R - 0.3), PEN + Vector3(MUD_R + 0.3, 0, -MUD_R - 0.3))
	Build.fence_line(self, PEN + Vector3(-MUD_R - 0.3, 0, -MUD_R - 0.3), PEN + Vector3(-MUD_R - 0.3, 0, MUD_R + 0.3))
	Build.fence_line(self, PEN + Vector3(MUD_R + 0.3, 0, -MUD_R - 0.3), PEN + Vector3(MUD_R + 0.3, 0, MUD_R + 0.3))
	# the platform: one cylinder whose radius shrinks during the round
	_platform = StaticBody3D.new()
	var cs := CollisionShape3D.new()
	_plat_shape = CylinderShape3D.new()
	_plat_shape.radius = 6.0
	_plat_shape.height = PEN_Y
	cs.shape = _plat_shape
	_platform.add_child(cs)
	_platform.position = PEN + Vector3(0, PEN_Y * 0.5, 0)
	add_child(_platform)
	_platform.set_meta("pen", true)
	if not Net.dedicated:
		var mi := MeshInstance3D.new()
		_plat_mesh = CylinderMesh.new()
		_plat_mesh.top_radius = 6.0
		_plat_mesh.bottom_radius = 6.0
		_plat_mesh.height = PEN_Y
		mi.mesh = _plat_mesh
		mi.material_override = Build.mat(Color(0.66, 0.5, 0.32))
		_platform.add_child(mi)
		_warn_ring = MeshInstance3D.new()
		var tm := TorusMesh.new()
		tm.inner_radius = 5.0
		tm.outer_radius = 6.0
		_warn_ring.mesh = tm
		_warn_ring.scale = Vector3(1, 0.06, 1)
		_warn_ring.position = Vector3(0, PEN_Y * 0.5 + 0.01, 0)
		var wm := StandardMaterial3D.new()
		wm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		wm.albedo_color = Color(1, 0.85, 0.1)
		_warn_ring.material_override = wm
		_warn_ring.visible = false
		_platform.add_child(_warn_ring)
		_rail = Node3D.new()
		add_child(_rail)
	# launch tubes (one per team) and the sign
	for t in 2:
		var tp := tube_point(t)
		var tube := Build.cyl(self, 0.6, 2.2, tp + Vector3(0, 1.0, 0), Color(0.7, 0.55, 0.35), Vector3(0, 0, -side(t) * 35.0), false)
		tube.rotation_degrees = Vector3(-30, 0, -side(t) * 25.0)
		Build.cyl(self, 0.66, 0.12, tp + Vector3(0, 0.06, 0), TEAM_COLORS[t])
	Build.board(self, "THE PEN", PEN + Vector3(0, 0, MUD_R + 0.9), 0.0, 60)


## Where a team's launch tube stands (just outside the mud fence on that team's side of the court).
static func tube_point(t: int) -> Vector3:
	return PEN + Vector3(side(t) * 7.4, 0, 4.0)


func _apply_size(i: int) -> void:
	for k in 3:
		for n in _size_nodes[k]:
			if is_instance_valid(n):
				n.visible = k == i
		for b in _size_bars[k]:
			if is_instance_valid(b):
				(b as StaticBody3D).collision_layer = 2 if k == i else 0


# ================================================================ teams and filler bots (server)

const BOT_NAMES := ["Biff", "Moxie", "Tater", "Pickles", "Noodle", "Waffles", "Gizmo", "Pudding", "Sprout", "Bean", "Clover", "Dumpling"]


func _team_goal() -> int:
	match Net.lab:
		"critter_match":
			return 6
		"critter_match_3":
			return 3
	return 2


func _balance() -> void:
	if Net.lab in ["critter_rocket", "critter_pen", "critter_balance"]:
		return
	var per_team := _team_goal()
	for _k in 14:
		var a := [team_ids(0).size(), team_ids(1).size()]
		var big := 0 if a[0] > a[1] else 1
		var small := 1 - big
		if a[0] == a[1] and a[0] >= per_team:
			return
		if a[big] > a[small] and a[big] > per_team:
			var bot := _filler_on(big)
			if bot != 0:
				_remove_bot(bot)
				continue
		if a[0] + a[1] >= 12:
			return
		_add_bot(small if a[small] < a[big] else 0)


func _filler_on(t: int) -> int:
	for pid in my_bots:
		if teams.get(pid, -1) == t and game.players_by_peer.has(pid):
			return pid
	return 0


func _add_bot(t: int) -> int:
	var pid := 940
	while game.players_by_peer.has(pid) or my_bots.has(pid):
		pid += 1
	var k := pid - 940
	teams[pid] = t
	var d := spawn_data(pid)
	d.merge({"peer": pid, "name": "Bot " + BOT_NAMES[k % BOT_NAMES.size()], "color": Color.from_hsv(fmod(k * 0.17 + 0.1, 1.0), 0.55, 0.9)})
	game.spawn("player", round_spawn(pid, k) + Vector3.UP, d)
	my_bots.append(pid)
	game.inputs[pid] = {"b": 1}   # bots are "ready" on the how-to-play card
	return pid


func _remove_bot(pid: int) -> void:
	var b = game.players_by_peer.get(pid)
	my_bots.erase(pid)
	teams.erase(pid)
	game.inputs.erase(pid)
	ps.erase(pid)
	if b != null and is_instance_valid(b):
		game.despawn(b.eid)


## A human who joins while filler bots play takes a bot's team (the bot then leaves).
func spawn_data(pid: int) -> Dictionary:
	if not teams.has(pid) and not my_bots.has(pid) and pid < 900:
		for b in my_bots:
			if game.players_by_peer.has(b):
				teams[pid] = teams[b]
				break
	return team_spawn_data(pid)


func on_player_spawned(p) -> void:
	_ensure(p.peer_id)
	if my_bots.has(p.peer_id) or round_n == 0:
		return
	_balance()
	respawn(p, round_spawn(p.peer_id, 0) + Vector3.UP * 0.5)


func spawn_point(pid: int, idx: int) -> Vector3:
	return round_spawn(pid, idx)


func round_spawn(pid: int, i: int) -> Vector3:
	var t := team_of(pid)
	var s := size_of(size_i)
	var hz: float = s["hz"]
	var k := i % 6
	var z := court_cz(size_i) + (float(k) - 2.5) / 2.5 * (hz - 1.5)
	return Vector3(side(t) * (float(s["hx"]) * 0.55 + randf_range(-1.0, 1.0)), 1.0, z)


# ================================================================ rounds (server)

func _fresh_state() -> Dictionary:
	return {"form": 0, "kind": -1, "cone": false, "tube": 1, "spare": 2, "gold": 0, "reload": 0.0, "prot": 0.0,
		"beat": 0.0, "grab_t": -9.0, "dive_cd": 0.0, "dive_t": 0.0, "rack_t": 0.0, "last_kind": -1, "in_pen": false,
		"last_shove": 0, "last_shove_t": -99.0, "mud_t": 0.0, "out_t": 0.0}


func _ensure(pid: int) -> Dictionary:
	if not ps.has(pid):
		ps[pid] = _fresh_state()
	return ps[pid]


func server_start() -> void:
	if Net.lab in ["critter_rocket"]:
		round_time = 999.0
	super()


func _next_round() -> void:
	# pick the court size from the head count before anyone is placed
	_balance()
	size_i = _size_for(players().size())
	_apply_size(size_i)
	super()


func setup_round(_n: int) -> void:
	_round_t = 0.0
	turned = [0, 0]
	_last_human_called = [false, false]
	feed.clear()
	for r in rockets:
		_fx_all("_c_boom", [r["id"], Vector3.ZERO, 3])
	rockets.clear()
	for p in players():
		var pid: int = p.peer_id
		var keep_last: int = int(_ensure(pid)["last_kind"])
		_make_human(p)
		ps[pid] = _fresh_state()
		ps[pid]["last_kind"] = keep_last
		p.eliminated = false
	if Net.lab != "critter_rocket":
		_lay_cover()
	golds.clear()
	var s := size_of(size_i)
	var n: int = s["gold"]
	for t in 2:
		for k in n / 2:
			var z := court_cz(size_i) + (float(k) + 0.5 - n / 4.0) * (float(s["hz"]) * 1.6 / maxf(n / 2.0, 1.0))
			golds.append([Vector3(side(t) * 1.3, 0.35, z), t])
	_dirty = true


func _lay_cover() -> void:
	for e in covers:
		if is_instance_valid(e):
			game.despawn(e.eid)
	covers.clear()
	var s := size_of(size_i)
	var hx: float = s["hx"]
	var hz: float = s["hz"]
	var cz := court_cz(size_i)
	for t in 2:
		for k in [-1.0, 1.0]:
			var hp := Vector3(side(t) * hx * 0.45, 0.55, cz + k * hz * 0.45)
			covers.append(game.spawn("prop", Transform3D(Basis(Vector3.UP, PI * 0.5), hp), {"name": "", "parts": [
				{"size": Vector3(2.0, 1.0, 0.6), "color": Color(0.25, 0.52, 0.22)}],
				"mass": 45.0, "fragility": 0.0, "model": "nature/plant_bushLarge"}))
		var cp := Vector3(side(t) * hx * 0.72, 0.45, cz)
		covers.append(game.spawn("prop", Transform3D(Basis(Vector3.UP, side(t) * PI * 0.5), cp), {"name": "", "parts": [
			{"size": Vector3(0.75, 0.85, 1.4), "color": Color(0.9, 0.85, 0.6)}],
			"mass": 14.0, "fragility": 0.0, "model": "furniture/loungeChair"}))


func server_tick(dt: float) -> void:
	_clock += dt
	_bt += dt
	if fmod(_bt, 0.5) < dt:
		_balance()
	for pid in my_bots:
		if game.players_by_peer.has(pid):
			game.inputs[pid] = bot_input(pid, _bt)
	if Net.lab.begins_with("critter_match"):
		game.inputs[1] = bot_input(1, _bt)
	super(dt)
	if phase != "play":
		_filter_inputs(true)
	_sync_t -= dt
	if _sync_t <= 0.0 or _dirty:
		_sync_t = 0.1
		_dirty = false
		_sync()
	if Net.lab.begins_with("critter_match"):
		_lab_match_tick()


func round_tick(dt: float) -> void:
	_round_t += dt
	if Net.lab == "critter_rocket":
		_lab_rocket_tick(dt)   # (scripts the host's input: before the filter reads it)
	_filter_inputs(false)
	_tick_players(dt)
	_tick_rockets(dt)
	_tick_golds()
	if Net.lab != "critter_rocket":
		_check_win()


func end_round(winners: Array) -> void:
	if OS.get_environment("CC_LOG") != "" and phase == "play":
		print("[%.1f r%d] END winners %s humans %d/%d players %d/%d" % [_round_t, round_n, winners, humans_of(0), humans_of(1), team_players(0).size(), team_players(1).size()])
	if phase == "play":
		round_lengths.append(snappedf(_round_t, 0.1))
	super(winners)


func humans_of(t: int) -> int:
	var n := 0
	for p in team_players(t):
		var st: Dictionary = _ensure(p.peer_id)
		if int(st["form"]) == 0:
			n += 1
	return n


func _check_win() -> void:
	var h := [humans_of(0), humans_of(1)]
	var n := [team_players(0).size(), team_players(1).size()]
	if n[0] == 0 or n[1] == 0:
		return
	for t in 2:
		if h[t] == 1 and not _last_human_called[t] and n[t] > 1:
			_last_human_called[t] = true
			for p in team_players(t):
				if int(_ensure(p.peer_id)["form"]) == 0:
					game.announce("LAST ONE ON %s: %s" % [TEAM_NAMES[t], p.pname], true)
		elif h[t] > 1:
			_last_human_called[t] = false
	if h[0] == 0 and h[1] == 0:
		end_round([])
	elif h[0] == 0:
		end_round(team_ids(1))
	elif h[1] == 0:
		end_round(team_ids(0))


func timeout_winners() -> Array:
	var h := [humans_of(0), humans_of(1)]
	if h[0] != h[1]:
		return team_ids(0 if h[0] > h[1] else 1)
	if turned[0] != turned[1]:
		return team_ids(0 if turned[0] > turned[1] else 1)
	return []


# ================================================================ input filter (server)
## The mode owns {slap} (fire), {use} (dive) and, for animals, everything: it keeps each player's real
## input in _raw and hands player.gd a filtered copy (marked "_f" so a stale copy isn't re-filtered).

func _filter_inputs(frozen: bool) -> void:
	for p in players():
		var pid: int = p.peer_id
		var inp: Dictionary = game.inputs.get(pid, {})
		if not inp.has("_f"):
			_raw[pid] = inp
		var raw: Dictionary = _raw.get(pid, {})
		var b: int = int(raw.get("b", 0))
		_press[pid] = b & ~int(_rprev.get(pid, 0))
		_rprev[pid] = b
		var st: Dictionary = _ensure(pid)
		var out := raw.duplicate()
		out["_f"] = true
		var m: Vector2 = raw.get("m", Vector2.ZERO)
		if frozen and phase == "countdown":
			m = Vector2.ZERO
			b = b & 1
		if int(st["form"]) == 0:
			b &= ~8                       # {use} is the dive, not "get in"
			if p.grab_target == null:
				b &= ~4                   # {slap} is the launcher (holding a teammate: it throws them)
			if float(st["beat"]) > 0.0:
				m = Vector2.ZERO
				b = 0
		else:
			b &= ~(2 | 4 | 8 | 16)
			m = _animal_move(p, st, m)
			b = _animal_buttons(p, st, b)
		out["m"] = m
		out["b"] = b
		game.inputs[pid] = out


## (M1: animals sit out on the bench; M2 gives them legs.)
func _animal_move(_p, _st: Dictionary, _m: Vector2) -> Vector2:
	return Vector2.ZERO


func _animal_buttons(_p, _st: Dictionary, _b: int) -> int:
	return 0


# ================================================================ players on the court (server)

func _tick_players(dt: float) -> void:
	for p in players():
		var pid: int = p.peer_id
		var st: Dictionary = _ensure(pid)
		var pr: int = int(_press.get(pid, 0))
		var raw_b: int = int(_raw.get(pid, {}).get("b", 0))
		st["dive_cd"] = maxf(0.0, float(st["dive_cd"]) - dt)
		st["dive_t"] = maxf(0.0, float(st["dive_t"]) - dt)
		if float(st["prot"]) > 0.0:
			st["prot"] = maxf(0.0, float(st["prot"]) - dt)
		if pr & 2:
			st["grab_t"] = _clock
		if float(st["beat"]) > 0.0:
			st["beat"] = float(st["beat"]) - dt
			if float(st["beat"]) <= 0.0:
				_to_pen(p)
			continue
		if int(st["form"]) != 0:
			_tick_animal(p, st, dt)
			continue
		# reload
		if float(st["reload"]) > 0.0:
			st["reload"] = float(st["reload"]) - dt
			if float(st["reload"]) <= 0.0 and int(st["spare"]) > 0 and int(st["tube"]) == 0:
				st["spare"] = int(st["spare"]) - 1
				st["tube"] = 1
				_dirty = true
		# the rack
		var near_rack := false
		for rp in rack_points(size_i, p.team):
			if Vector2(p.global_position.x - rp.x, p.global_position.z - rp.z).length() < RACK_R:
				near_rack = true
		if near_rack and int(st["tube"]) + int(st["spare"]) < 1 + CARRY_MAX:
			st["rack_t"] = float(st["rack_t"]) + dt * (1.5 if humans_of(p.team) < humans_of(1 - p.team) else 1.0)
			if float(st["rack_t"]) >= RACK_T:
				st["rack_t"] = 0.0
				_give_rocket(st)
				Audio_at_all("click", p.global_position, 0.6)
		else:
			st["rack_t"] = 0.0
		# dive
		if (pr & 8) and p.grab_target == null and p.knocked <= 0.0 and float(st["dive_cd"]) <= 0.0:
			var mv: Vector2 = _raw.get(pid, {}).get("m", Vector2.ZERO)
			var d3: Vector3 = Vector3(mv.x, 0, mv.y).normalized() if mv.length() > 0.2 else p.aim_flat
			p.apply_central_impulse((d3 * 7.0 + Vector3.UP * 2.5) * p.mass)
			p.angular_velocity += d3.cross(Vector3.DOWN) * 4.0
			p.knock(DIVE_LOW)
			st["dive_cd"] = DIVE_CD
			st["dive_t"] = DIVE_LOW
		# fire
		if (pr & 4) and p.grab_target == null and p.knocked <= 0.0 and p.vehicle == null:
			if int(st["tube"]) > 0 and float(st["reload"]) <= 0.0:
				_fire(p, st)
			elif int(st["tube"]) + int(st["spare"]) == 0:
				_tell(pid, "OUT OF ROCKETS: back to your rack")
		# fell off somehow
		if p.global_position.y < -2.0:
			respawn(p, round_spawn(pid, 0) + Vector3.UP)


func _give_rocket(st: Dictionary) -> bool:
	if int(st["tube"]) == 0 and float(st["reload"]) <= 0.0:
		st["tube"] = 1
	elif int(st["spare"]) < CARRY_MAX:
		st["spare"] = int(st["spare"]) + 1
	elif int(st["tube"]) == 0:
		st["spare"] = int(st["spare"]) - 1
		st["tube"] = 1
		st["spare"] = int(st["spare"]) + 1
	else:
		return false
	_dirty = true
	return true


func _tick_golds() -> void:
	if golds.is_empty():
		return
	var keep: Array = []
	for g in golds:
		var gp: Vector3 = g[0]
		var taken := false
		for p in players():
			var st: Dictionary = _ensure(p.peer_id)
			if int(st["form"]) != 0 or float(st["beat"]) > 0.0:
				continue
			if p.global_position.distance_to(gp + Vector3.UP * 0.5) < 1.1 and _give_rocket(st):
				st["gold"] = int(st["gold"]) + 1
				taken = true
				Audio_at_all("jingle", gp, 0.5)
				break
		if not taken:
			keep.append(g)
	if keep.size() != golds.size():
		golds = keep
		_dirty = true


# ================================================================ the launcher (server + client aim)

## Where a shot goes: yaw from the camera, elevation from the camera pitch (+ELEV_BIAS, look up to lob,
## down to rocket-jump), softly snapped onto an enemy human in front of you. cands: [[pos, team], ...].
static func aim_dir(origin: Vector3, aim: Vector3, my_team: int, cands: Array) -> Vector3:
	var flat := Vector3(aim.x, 0, aim.z)
	if flat.length() < 0.05:
		flat = Vector3(0, 0, -1)
	flat = flat.normalized()
	var pitch := asin(clampf(aim.y, -1.0, 1.0))
	var elev := clampf(pitch + deg_to_rad(ELEV_BIAS), deg_to_rad(-85.0), deg_to_rad(55.0))
	if elev > deg_to_rad(-10.0) and elev < deg_to_rad(22.0):
		var best = null
		var ba := deg_to_rad(ASSIST_DEG)
		for c in cands:
			if int(c[1]) == my_team:
				continue
			var to: Vector3 = (c[0] as Vector3) + Vector3.UP * 0.1 - origin
			var tf := Vector3(to.x, 0, to.z)
			var d := tf.length()
			if d < 1.0 or d > ASSIST_RANGE:
				continue
			var ang := flat.angle_to(tf / d)
			if ang < ba:
				ba = ang
				best = to
		if best != null:
			var lob = lob_dir(best)
			if lob != null:
				return lob
	return (flat * cos(elev) + Vector3.UP * sin(elev)).normalized()


## The low launch direction that reaches `to` (relative) at R_SPEED under R_G (null if out of reach).
static func lob_dir(to: Vector3):
	var tf := Vector3(to.x, 0, to.z)
	var dx := tf.length()
	if dx < 0.01:
		return null
	var v2 := R_SPEED * R_SPEED
	var disc := v2 * v2 - R_G * (R_G * dx * dx + 2.0 * to.y * v2)
	if disc < 0.0:
		return null
	var a := atan((v2 - sqrt(disc)) / (R_G * dx))
	var f: Vector3 = tf / dx
	return (f * cos(a) + Vector3.UP * sin(a)).normalized()


func _muzzle(p) -> Vector3:
	return p.global_position + Vector3.UP * 0.5 + p.aim_flat * 0.55


func _cands() -> Array:
	var out: Array = []
	for p in players():
		var st: Dictionary = _ensure(p.peer_id)
		if int(st["form"]) == 0 and float(st["beat"]) <= 0.0:
			out.append([p.global_position, p.team])
	return out


func _fire(p, st: Dictionary) -> void:
	var dir := aim_dir(_muzzle(p), p.aim, p.team, _cands())
	var gold := int(st["gold"]) > 0
	if gold:
		st["gold"] = int(st["gold"]) - 1
	st["tube"] = 0
	st["reload"] = RELOAD
	_dirty = true
	shots += 1
	p.facing = Vector3(dir.x, 0, dir.z).normalized() if Vector3(dir.x, 0, dir.z).length() > 0.1 else p.facing
	launch(p.peer_id, _muzzle(p), dir * R_SPEED, p.team, gold)
	p.apply_central_impulse(-dir * 30.0)


## A rocket starts flying (server). Returns its id.
func launch(by: int, pos: Vector3, vel: Vector3, team: int, gold := false) -> int:
	var p = game.players_by_peer.get(by)
	var r := {"id": _rid, "pos": pos, "vel": vel, "team": team, "by": by, "t": 0.0, "gold": gold,
		"rid": p.get_rid() if p != null and is_instance_valid(p) else RID()}
	_rid += 1
	rockets.append(r)
	_fx_all("_c_rocket", [r["id"], pos, vel, team, gold])
	return int(r["id"])


func _tick_rockets(dt: float) -> void:
	if rockets.is_empty():
		return
	var space := get_world_3d().direct_space_state
	var gone := {}
	# rocket on rocket: both pop
	for i in rockets.size():
		for j in range(i + 1, rockets.size()):
			var a: Dictionary = rockets[i]
			var b: Dictionary = rockets[j]
			if (a["pos"] as Vector3).distance_to(b["pos"]) < 0.7:
				gone[a["id"]] = true
				gone[b["id"]] = true
				var mid: Vector3 = ((a["pos"] as Vector3) + (b["pos"] as Vector3)) * 0.5
				_fx_all("_c_boom", [a["id"], mid, 2])
				_fx_all("_c_boom", [b["id"], mid, 2])
				_announce_feed("ROCKET ON ROCKET!")
	var keep: Array = []
	for r in rockets:
		if gone.has(r["id"]):
			continue
		r["t"] = float(r["t"]) + dt
		var pos: Vector3 = r["pos"]
		var vel: Vector3 = r["vel"]
		vel += Vector3.DOWN * R_G * dt
		var nxt := pos + vel * dt
		r["vel"] = vel
		var done := false
		# people first (forgiving radius against the capsule's axis, so a diver lying flat is low)
		var best = null
		var bd := 1e9
		for p in players():
			if p.peer_id == int(r["by"]) and float(r["t"]) < 0.25:
				continue
			var st: Dictionary = _ensure(p.peer_id)
			if float(st["beat"]) > 0.0:
				continue
			var ax := _axis(p, st)
			var dd := _seg_seg_dist(pos, nxt, ax[0], ax[1])
			if dd < R_RAD:
				var along := pos.distance_to(p.global_position)
				if along < bd:
					bd = along
					best = p
		if best != null:
			done = true
			_hit_body(r, best, nxt)
		else:
			var rq := PhysicsRayQueryParameters3D.create(pos, nxt)
			if r["rid"] is RID and (r["rid"] as RID).is_valid():
				rq.exclude = [r["rid"]]
			rq.collision_mask = 1
			var hit := space.intersect_ray(rq)
			if not hit.is_empty():
				done = true
				var c = hit["collider"]
				if c != null and c.has_meta("is_player"):
					_hit_body(r, c, hit["position"])
				else:
					if c is RigidBody3D and not c.freeze:
						c.apply_impulse(vel.normalized() * 30.0, hit["position"] - c.global_position)
					explode(r, hit["position"], null)
		if not done and (float(r["t"]) > R_LIFE or nxt.y < -3.0):
			done = true
			_fx_all("_c_boom", [r["id"], nxt, 3])
		r["pos"] = nxt
		if not done:
			keep.append(r)
	rockets = keep


## The capsule axis of a body (low when it's lying flat: dives go under rockets).
func _axis(p, st: Dictionary) -> Array:
	var up: Vector3 = p.global_basis.y
	var lo := 0.5 if int(st["form"]) == 0 else 0.15
	var hi := 0.6 if int(st["form"]) == 0 else 0.2
	return [p.global_position - up * lo, p.global_position + up * hi]


static func _seg_seg_dist(p1: Vector3, q1: Vector3, p2: Vector3, q2: Vector3) -> float:
	var pts := Geometry3D.get_closest_points_between_segments(p1, q1, p2, q2)
	return (pts[0] as Vector3).distance_to(pts[1])


## A rocket's body touched a player: maybe a catch, otherwise it goes off on them.
func _hit_body(r: Dictionary, p, at: Vector3) -> void:
	var st: Dictionary = _ensure(p.peer_id)
	var raw_b: int = int(_raw.get(p.peer_id, {}).get("b", 0))
	if int(st["form"]) == 0 and int(r["team"]) != p.team and p.grab_target == null:
		var since: float = _clock - float(st["grab_t"])
		var vflat := Vector3(-(r["vel"] as Vector3).x, 0, -(r["vel"] as Vector3).z)
		var facing_it: bool = vflat.length() > 0.1 and p.aim_flat.angle_to(vflat.normalized()) < deg_to_rad(CATCH_ANG)
		if (raw_b & 2) and since <= CATCH_WIN and facing_it:
			_catch(r, p, st)
			return
		if (raw_b & 2) and since <= 1.2:
			butterfingers[p.peer_id] = butterfingers.get(p.peer_id, 0) + 1
			_announce_feed("BUTTERFINGERS: %s" % p.pname)
	explode(r, at, p)


func _catch(r: Dictionary, p, st: Dictionary) -> void:
	_fx_all("_c_boom", [r["id"], p.global_position + Vector3.UP * 0.4, 1])
	_give_rocket(st)
	catches[p.peer_id] = catches.get(p.peer_id, 0) + 1
	catches_total += 1
	var shooter = game.players_by_peer.get(int(r["by"]))
	var sname := pname_of(int(r["by"]))
	Audio_at_all("grab", p.global_position, 1.0)
	if shooter != null and is_instance_valid(shooter) and int(_ensure(shooter.peer_id)["form"]) == 0 and float(_ensure(shooter.peer_id)["beat"]) <= 0.0:
		var k := _turn(shooter, p.peer_id, "caught")
		game.announce("CATCH! %s caught %s's rocket. %s is now a %s" % [p.pname, sname, sname, Animals.label(k)], true)
	else:
		game.announce("CATCH! %s caught %s's rocket" % [p.pname, sname], true)


## Boom: transform whoever's in the inner blast (enemy rockets only), shove everyone in the splash.
func explode(r: Dictionary, at: Vector3, direct) -> void:
	_fx_all("_c_boom", [r["id"], at, 0])
	var k := GOLD_K if r["gold"] else 1.0
	var by: int = r["by"]
	var team: int = r["team"]
	var victims: Array = []
	for p in players():
		var st: Dictionary = _ensure(p.peer_id)
		if float(st["beat"]) > 0.0:
			continue
		var ax := _axis(p, st)
		var cp := Geometry3D.get_closest_point_to_segment(at, ax[0], ax[1])
		var d := 0.0 if p == direct else cp.distance_to(at)
		if d > OUTER * k:
			continue
		var own: bool = p.peer_id == by
		var mate: bool = p.team == team and not own
		if int(st["form"]) == 0 and d <= INNER * k and not own and not mate and float(st["prot"]) <= 0.0:
			var v = p
			var held = p.grab_target
			if held != null and is_instance_valid(held) and held.has_meta("is_player") and held.team == p.team and int(_ensure(held.peer_id)["form"]) == 0:
				v = held   # human shield!
				shield_holder[p.peer_id] = shield_holder.get(p.peer_id, 0) + 1
				shield_taken[held.peer_id] = shield_taken.get(held.peer_id, 0) + 1
				game.announce("HUMAN SHIELD! %s held up %s" % [p.pname, held.pname], false)
			if not victims.has(v):
				victims.append(v)
			continue
		_shove_splash(p, st, at, d, k, own, mate, by)
	for e in covers:
		if is_instance_valid(e) and e.global_position.distance_to(at) < OUTER * k:
			var dir: Vector3 = (e.global_position - at).normalized()
			e.apply_central_impulse((dir * 5.0 + Vector3.UP * 2.0) * e.mass * k)
	for v in victims:
		_turn(v, by, "hit")


func _shove_splash(p, st: Dictionary, at: Vector3, d: float, k: float, own: bool, mate: bool, by: int) -> void:
	var f := clampf(1.0 - pow(clampf((d - INNER) / (OUTER - INNER), 0.0, 1.0), 1.5), 0.25, 1.0)
	var to: Vector3 = p.global_position - at
	var w := 1.0
	if int(st["form"]) != 0:
		w = float(_stats_of(st)["weight"])
	if own:
		var dir := to.normalized() if to.length() > 0.05 else Vector3.UP
		var add := (dir * JUMP_V * f * k + Vector3.UP * 1.0) / w
		var v: Vector3 = p.linear_velocity
		p.linear_velocity = Vector3(v.x + add.x, maxf(v.y, 0.0) + add.y, v.z + add.z)
		if add.y > 5.0:
			rocket_jumps[by] = rocket_jumps.get(by, 0) + 1
		p.knock(0.35)
		return
	var flat := Vector3(to.x, 0, to.z)
	flat = flat.normalized() if flat.length() > 0.05 else Vector3(randf_range(-1, 1), 0, randf_range(-1, 1)).normalized()
	var add2 := (flat * SPLASH_V * f * k + Vector3.UP * (2.0 + 1.5 * f)) / w
	p.linear_velocity += add2
	p.knock(0.8)
	if mate and int(st["form"]) == 0:
		st["ff_by"] = by
		st["ff_t"] = _clock
	if int(st["form"]) != 0 and by != 0:
		pass   # rockets in the Pen never give ring-out credit


# ================================================================ turning into an animal (server)

## Turns a human into an animal (M1: they sit out on the bench by the Pen). Returns the animal index.
func _turn(p, by: int, why: String) -> int:
	var pid: int = p.peer_id
	var st: Dictionary = _ensure(pid)
	var kind := _roll(p)
	st["form"] = 1
	st["kind"] = kind
	st["ticket"] = not bool(st["cone"])
	st["beat"] = BEAT
	st["tube"] = 0
	st["spare"] = 0
	st["gold"] = 0
	if p.grab_target != null:
		p._release()
	var bp = game.players_by_peer.get(by)
	if bp != null and is_instance_valid(bp) and bp.team != p.team:
		turned[bp.team] += 1
		zookeeper[by] = zookeeper.get(by, 0) + 1
	# friendly fire: a teammate's splash shoved you into this
	if st.has("ff_by") and _clock - float(st.get("ff_t", -99.0)) < 2.0 and int(st["ff_by"]) != by:
		friendly_fire[int(st["ff_by"])] = friendly_fire.get(int(st["ff_by"]), 0) + 1
	_feed("%s → %s (by %s)" % [p.pname.to_upper(), Animals.label(kind), pname_of(by)])
	if OS.get_environment("CC_LOG") != "":
		print("[%.1f r%d] %s team %d turned by %s (%s) humans %d/%d" % [_round_t, round_n, p.pname, p.team, pname_of(by), why, humans_of(0), humans_of(1)])
	_fx_all("_c_turn", [pid, kind, bp.team if bp != null and is_instance_valid(bp) else p.team, why])
	_dirty = true
	return kind


## Random but not mean: never the same animal twice in a row, never 3 of a kind on one team.
func _roll(p) -> int:
	var st: Dictionary = _ensure(p.peer_id)
	var pool := _animal_pool()
	var count := {}
	for q in team_players(p.team):
		var qs: Dictionary = _ensure(q.peer_id)
		if int(qs["form"]) != 0 and q != p:
			count[int(qs["kind"])] = int(count.get(int(qs["kind"]), 0)) + 1
	var ok: Array = []
	for k in pool:
		if k != int(st["last_kind"]) and int(count.get(k, 0)) < 2:
			ok.append(k)
	if ok.is_empty():
		for k in pool:
			if k != int(st["last_kind"]):
				ok.append(k)
	var pick: int = ok[randi() % ok.size()]
	if pick == int(st["last_kind"]):
		repeat_rolls += 1
	st["last_kind"] = pick
	return pick


## Which animals the roulette can land on.
func _animal_pool() -> Array:
	return [2, 3, 4]   # M1/M2: chicken, goat, snail


func _stats_of(st: Dictionary) -> Dictionary:
	return Animals.stats(int(st["kind"]))


## After the beat: off to the Pen (M1: to the bench beside it).
func _to_pen(p) -> void:
	var st: Dictionary = _ensure(p.peer_id)
	st["in_pen"] = true
	p.eliminated = true
	respawn(p, PEN + Vector3(side(p.team) * 2.0, PEN_Y + 1.5, randf_range(-1.5, 1.5)))
	game.fx("poof", p.global_position, 1.0)
	_dirty = true


func _tick_animal(_p, _st: Dictionary, _dt: float) -> void:
	pass


func _make_human(p) -> void:
	p.eliminated = false


func on_player_fell(p) -> void:
	var st: Dictionary = _ensure(p.peer_id)
	if int(st["form"]) != 0 and bool(st["in_pen"]):
		respawn(p, PEN + Vector3(side(p.team) * 2.0, PEN_Y + 1.5, 0))
	else:
		respawn(p, round_spawn(p.peer_id, 0) + Vector3.UP)


# ================================================================ HUD and feed (server)

func _feed(text: String) -> void:
	feed.append([text, _clock])
	if feed.size() > 4:
		feed.pop_front()


func _announce_feed(text: String) -> void:
	_feed(text)


func round_lines() -> Array:
	var out: Array = []
	for t in 2:
		var parts: Array = []
		var pen: Array = []
		for p in team_players(t):
			var st: Dictionary = _ensure(p.peer_id)
			if int(st["form"]) == 0:
				parts.append("C" if bool(st["cone"]) else "O")
			else:
				var nm: String = Animals.label(int(st["kind"])).substr(0, 4)
				pen.append(nm if bool(st.get("ticket", false)) else nm.to_lower())
		out.append("%s  %s%s" % [TEAM_NAMES[t], " ".join(PackedStringArray(parts)) if not parts.is_empty() else "-",
			("   |  Pen: " + " ".join(PackedStringArray(pen))) if not pen.is_empty() else ""])
	if _round_t < 20.0 and phase == "play":
		out.append("O human   C cone (no comeback left)   GOAT animal (can come back)   goat (can't)")
	for f in feed:
		if _clock - float(f[1]) < 7.0:
			out.append(str(f[0]))
	return out


func hud() -> Dictionary:
	var h := super()
	if round_n > 0:
		var bars: Array = []
		for t in 2:
			var n := team_players(t).size()
			var hu := humans_of(t)
			bars.append({"text": "%s  %d/%d ON COURT" % [TEAM_NAMES[t], hu, n], "v": float(hu) / maxf(n, 1.0), "c": TEAM_COLORS[t]})
		h["bars"] = bars
	return h


# ================================================================ results

func extra_results() -> Array:
	var lines: Array = []
	award(lines, zookeeper, "Zookeeper: %s (%d players turned into animals)")
	award(lines, catches, "Safe hands: %s (%d catches)")
	award(lines, rocket_jumps, "Rocket jumper: %s (%d jumps)")
	award(lines, butterfingers, "Butterfingers: %s (%d failed catches)", "shame")
	award(lines, shield_holder, "Human shield: %s (held up a teammate %d times)", "shame")
	award(lines, shield_taken, "Took one for the team: %s (%d times)")
	award(lines, friendly_fire, "Friendly fire: %s (shoved %d teammates into rockets)", "shame")
	return lines


# ================================================================ sync (server -> clients)

func _sync() -> void:
	var st := {}
	for p in players():
		var s: Dictionary = _ensure(p.peer_id)
		st[p.peer_id] = [int(s["form"]), int(s["kind"]), bool(s["cone"]), bool(s.get("ticket", false)), int(s["tube"]),
			int(s["spare"]), float(s["reload"]) > 0.0, float(s["prot"]) > 0.0, int(s["gold"]), float(s["beat"]) > 0.0, bool(s["in_pen"])]
	var gl: Array = []
	for g in golds:
		gl.append(g[0])
	_fx_all("_c_state", [{"p": st, "s": size_i, "g": gl, "r": _pen_r(), "w": _pen_warn(), "n": round_n}])


func _pen_r() -> float:
	return float(size_of(size_i)["pen_r"])


func _pen_warn() -> bool:
	return false


func _tell(pid: int, text: String) -> void:
	if pid == multiplayer.get_unique_id() or (pid == 1 and not Net.dedicated):
		if game.hud != null:
			game.hud.announce(text, false)
	elif Net.players.has(pid) and pid < 900 and multiplayer.get_peers().has(pid):
		rpc_id(pid, "_c_tell", text)


@rpc("authority", "call_remote", "reliable")
func _c_tell(text: String) -> void:
	if game != null and game.hud != null:
		game.hud.announce(text, false)


## Run a client-visual method here (if we draw anything) and on every client.
func _fx_all(method: String, args: Array) -> void:
	if not Net.dedicated:
		callv(method, args)
	var peers := multiplayer.get_peers()
	for pid in Net.players.keys():
		if pid != 1 and peers.has(pid):
			callv("rpc_id", [pid, method] + args)


func Audio_at_all(event: String, pos: Vector3, size := 1.0) -> void:
	_fx_all("_c_sound", [event, pos, size])


@rpc("authority", "call_remote", "unreliable")
func _c_sound(event: String, pos: Vector3, size: float) -> void:
	Audio.at(event, pos, size)


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_state(d: Dictionary) -> void:
	_cl = d.get("p", {})
	_cl_golds = d.get("g", [])
	_cl_pen_r = float(d.get("r", 6.0))
	_cl_warn = bool(d.get("w", false))
	_cl_round = int(d.get("n", 0))
	var s := int(d.get("s", 2))
	if s != _cl_size:
		_cl_size = s
		if not multiplayer.is_server():
			_apply_size(s)
	if not multiplayer.is_server() and _plat_shape != null:
		_plat_shape.radius = _cl_pen_r
	_ammo_alert()


@rpc("authority", "call_remote", "unreliable")
func _c_rocket(id: int, pos: Vector3, vel: Vector3, team: int, gold: bool) -> void:
	var root := Node3D.new()
	add_child(root)
	root.global_position = pos
	var col: Color = Color(1.0, 0.8, 0.15) if gold else TEAM_COLORS[clampi(team, 0, 1)].lightened(0.25)
	var ball := MeshInstance3D.new()
	var sm := SphereMesh.new()
	sm.radius = 0.24
	sm.height = 0.48
	sm.radial_segments = 12
	sm.rings = 6
	ball.mesh = sm
	ball.scale = Vector3(0.85, 0.85, 1.3)
	ball.material_override = Build.mat(col)
	root.add_child(ball)
	for k in 4:
		var fin := MeshInstance3D.new()
		var bm := BoxMesh.new()
		bm.size = Vector3(0.02, 0.18, 0.18)
		fin.mesh = bm
		fin.position = Vector3(0, 0, 0.3)
		fin.rotation = Vector3(0, 0, k * PI * 0.5)
		fin.material_override = Build.mat(Color(0.95, 0.95, 0.95))
		var holder := Node3D.new()
		holder.rotation = Vector3(0, 0, k * PI * 0.5)
		root.add_child(holder)
		fin.position = Vector3(0, 0.13, 0.28)
		fin.rotation = Vector3.ZERO
		holder.add_child(fin)
	var trail := Fx.emitter({"amount": 24, "life": 0.6, "vel": [0.2, 0.6], "spread": 180.0, "grav": Vector3(0, 0.6, 0),
		"scale": [0.25, 0.45], "scale_curve": Fx.curve(0.6, 1.6),
		"colors": [[0.0, Color(0.95, 0.95, 0.95, 0.7)], [1.0, Color(0.8, 0.8, 0.8, 0.0)]]})
	add_child(trail)
	trail.global_position = pos
	trail.emitting = true
	# the landing ring: fly the same arc ahead of time
	var land := _predict(pos, vel)
	var ring: MeshInstance3D = null
	if land != Vector3.INF:
		ring = _ring_mesh(0.9, Color(1, 0.15, 0.1, 0.85))
		add_child(ring)
		ring.global_position = land + Vector3.UP * 0.06
	_fly[id] = {"node": root, "vel": vel, "t": 0.0, "ring": ring, "trail": trail}
	Audio.at("kart_boost", pos, 0.5)


func _predict(pos: Vector3, vel: Vector3) -> Vector3:
	var space := get_world_3d().direct_space_state
	var p := pos
	var v := vel
	for i in 140:
		var step := 1.0 / 30.0
		v += Vector3.DOWN * R_G * step
		var nxt := p + v * step
		var rq := PhysicsRayQueryParameters3D.create(p, nxt)
		rq.collision_mask = 1
		var hit := space.intersect_ray(rq)
		if not hit.is_empty():
			var c = hit["collider"]
			if c == null or not c.has_meta("is_player"):
				return hit["position"]
		p = nxt
	return Vector3.INF


func _ring_mesh(r: float, c: Color) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	var tm := TorusMesh.new()
	tm.inner_radius = r - 0.12
	tm.outer_radius = r
	tm.rings = 24
	tm.ring_segments = 6
	mi.mesh = tm
	mi.scale = Vector3(1, 0.12, 1)
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.albedo_color = c
	m.no_depth_test = false
	mi.material_override = m
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	return mi


## kind: 0 explosion, 1 caught (no boom), 2 rocket-on-rocket pop, 3 fizzle (no fx)
@rpc("authority", "call_remote", "unreliable")
func _c_boom(id: int, pos: Vector3, kind: int) -> void:
	var f = _fly.get(id)
	if f != null:
		_drop_fly(id)
	if kind == 0:
		Fx.spawn(self, "boom", pos, 0.8)
		Audio.at("boom", pos, 0.7)
		_confetti(pos, Color(1, 0.9, 0.4), 20)
	elif kind == 1:
		Fx.spawn(self, "poof", pos, 0.6)
		Audio.at("grab", pos, 1.0)
	elif kind == 2:
		_confetti(pos, Color(1, 0.4, 0.8), 60)
		Audio.at("poof", pos, 1.2)


func _drop_fly(id: int) -> void:
	var f = _fly.get(id)
	_fly.erase(id)
	if f == null:
		return
	if is_instance_valid(f["node"]):
		f["node"].queue_free()
	if f["ring"] != null and is_instance_valid(f["ring"]):
		f["ring"].queue_free()
	var tr = f["trail"]
	if tr != null and is_instance_valid(tr):
		tr.emitting = false
		get_tree().create_timer(1.0).timeout.connect(tr.queue_free)


func _confetti(pos: Vector3, c: Color, n: int) -> void:
	var e := Fx.emitter({"amount": n, "life": 1.1, "vel": [3.0, 6.5], "spread": 180.0, "grav": Vector3(0, -6, 0), "one_shot": true,
		"burst": 1.0, "scale": [0.12, 0.22], "colors": [[0.0, c], [0.5, c.lightened(0.3)], [1.0, Color(c, 0.0)]]})
	add_child(e)
	e.global_position = pos
	e.emitting = true
	get_tree().create_timer(1.6).timeout.connect(e.queue_free)


## Someone got turned: POOF in the shooter's colour, and the roulette over their head (client).
@rpc("authority", "call_remote", "reliable")
func _c_turn(pid: int, kind: int, team: int, _why: String) -> void:
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p):
		return
	_confetti(p.global_position + Vector3.UP * 0.5, TEAM_COLORS[clampi(team, 0, 1)], 50)
	Fx.spawn(self, "poof", p.global_position, 1.2)
	Audio.at("poof", p.global_position, 1.2)
	var l := Build.label(self, "?", p.global_position + Vector3.UP * 1.6, 72, Color(1, 0.95, 0.4))
	l.no_depth_test = true
	l.outline_size = 16
	var spin := {"label": l, "pid": pid, "kind": kind, "t": 0.0, "last": -1}
	_spins.append(spin)


var _spins: Array = []


func _tick_spins(dt: float) -> void:
	var keep: Array = []
	for s in _spins:
		var l: Label3D = s["label"]
		if not is_instance_valid(l):
			continue
		s["t"] = float(s["t"]) + dt
		var p = game.players_by_peer.get(int(s["pid"]))
		if p != null and is_instance_valid(p):
			l.global_position = p.global_position + Vector3.UP * 1.5
		var t: float = s["t"]
		if t < 0.9:
			var step := int(t * 14.0)
			if step != int(s["last"]):
				s["last"] = step
				var pool := Animals.KINDS.size()
				l.text = Animals.label((step * 3 + int(s["pid"])) % pool) + "?"
				Audio.at("click", l.global_position, 0.4)
		elif t < 2.2:
			if l.text.ends_with("?"):
				l.text = Animals.label(int(s["kind"])) + "!"
				l.modulate = Color(1, 1, 1)
				Audio.at("jingle", l.global_position, 0.6)
		else:
			l.queue_free()
			continue
		keep.append(s)
	_spins = keep


# ================================================================ client visuals

func _build_client_fx() -> void:
	_reticle = _ring_mesh(0.55, Color(1, 0.95, 0.3, 0.8))
	add_child(_reticle)
	_reticle.visible = false


func _process(dt: float) -> void:
	if Net.dedicated or game == null:
		return
	for id in _fly.keys():
		var f: Dictionary = _fly[id]
		f["t"] = float(f["t"]) + dt
		if float(f["t"]) > R_LIFE + 0.5 or not is_instance_valid(f["node"]):
			_drop_fly(id)
			continue
		var v: Vector3 = f["vel"]
		v += Vector3.DOWN * R_G * dt
		f["vel"] = v
		var n: Node3D = f["node"]
		n.global_position += v * dt
		if v.length() > 0.1:
			n.look_at(n.global_position - v, Vector3.UP if absf(v.normalized().y) < 0.98 else Vector3.RIGHT)
		var tr = f["trail"]
		if is_instance_valid(tr):
			tr.global_position = n.global_position
		if f["ring"] != null and is_instance_valid(f["ring"]):
			var ring: MeshInstance3D = f["ring"]
			ring.scale = Vector3(1, 0.12, 1) * (1.0 + 0.15 * sin(float(f["t"]) * 18.0))
	_tick_spins(dt)
	_update_golds()
	_update_people(dt)
	_update_pen_visual()
	_update_reticle()
	_aim_camera()


func _update_golds() -> void:
	while _gold_nodes.size() < _cl_golds.size():
		var n := Node3D.new()
		add_child(n)
		var mi := MeshInstance3D.new()
		var sm := SphereMesh.new()
		sm.radius = 0.24
		sm.height = 0.48
		mi.mesh = sm
		mi.scale = Vector3(0.85, 0.85, 1.3)
		var m := Build.mat(Color(1.0, 0.8, 0.15))
		m.emission_enabled = true
		m.emission = Color(1.0, 0.7, 0.1)
		m.emission_energy_multiplier = 0.6
		mi.material_override = m
		n.add_child(mi)
		_gold_nodes.append(n)
	for i in _gold_nodes.size():
		var n: Node3D = _gold_nodes[i]
		n.visible = i < _cl_golds.size()
		if n.visible:
			n.global_position = (_cl_golds[i] as Vector3) + Vector3.UP * (0.15 + 0.1 * sin(Time.get_ticks_msec() * 0.004 + i))
			n.rotation.y = Time.get_ticks_msec() * 0.002 + i


func _st_of(pid: int) -> Array:
	return _cl.get(pid, [])


## Launchers on humans, cones, protection flash; animal looks instead of bodies.
func _update_people(_dt: float) -> void:
	var now := Time.get_ticks_msec() * 0.001
	for pid in game.players_by_peer:
		var p = game.players_by_peer[pid]
		if not is_instance_valid(p):
			continue
		var st := _st_of(pid)
		if st.is_empty():
			continue
		var animal: bool = _hides_body(st)
		var vis = p.get("_visual")
		# launcher
		var gun = _launchers.get(pid)
		if gun == null or not is_instance_valid(gun):
			gun = _make_launcher(p)
			_launchers[pid] = gun
		gun.visible = int(st[0]) == 0 and not (int(p.net_flags) & 1)
		# cone of shame
		var cone = p.get_meta("cc_cone") if p.has_meta("cc_cone") else null
		if bool(st[2]) and int(st[0]) == 0:
			if cone == null or not is_instance_valid(cone):
				cone = _make_cone(p)
				p.set_meta("cc_cone", cone)
			cone.visible = true
		elif cone != null and is_instance_valid(cone):
			cone.visible = false
		if vis is Node3D:
			vis.visible = not animal and not (bool(st[7]) and fmod(now, 0.2) < 0.1)


## (M1: benched players keep their body.)
func _hides_body(_st: Array) -> bool:
	return false


func _make_launcher(p) -> Node3D:
	var g := Node3D.new()
	p.add_child(g)
	g.position = Vector3(0.3, 0.25, -0.2)
	var tube := MeshInstance3D.new()
	var cm := CylinderMesh.new()
	cm.top_radius = 0.11
	cm.bottom_radius = 0.11
	cm.height = 0.9
	tube.mesh = cm
	tube.rotation_degrees = Vector3(90, 0, 0)
	tube.material_override = Build.mat(Color(0.72, 0.58, 0.38))
	g.add_child(tube)
	var tape := MeshInstance3D.new()
	var tc := CylinderMesh.new()
	tc.top_radius = 0.115
	tc.bottom_radius = 0.115
	tc.height = 0.1
	tape.mesh = tc
	tape.rotation_degrees = Vector3(90, 0, 0)
	tape.position = Vector3(0, 0, 0.15)
	tape.material_override = Build.mat(Color(0.75, 0.75, 0.78))
	g.add_child(tape)
	var mark := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = Vector3(0.02, 0.12, 0.12)
	mark.mesh = bm
	mark.position = Vector3(0.11, 0.0, -0.15)
	mark.material_override = Build.mat(Color(0.1, 0.1, 0.1))
	g.add_child(mark)
	return g


func _make_cone(p) -> Node3D:
	var mi := MeshInstance3D.new()
	var cm := CylinderMesh.new()
	cm.top_radius = 0.5
	cm.bottom_radius = 0.17
	cm.height = 0.4
	cm.cap_top = false
	cm.cap_bottom = false
	mi.mesh = cm
	var m := StandardMaterial3D.new()
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	var t: int = clampi(p.team, 0, 1)
	m.albedo_color = Color(TEAM_COLORS[t].lightened(0.4), 0.55)
	mi.material_override = m
	mi.position = Vector3(0, 0.72, 0)
	p.add_child(mi)
	return mi


func _update_pen_visual() -> void:
	if _plat_mesh == null:
		return
	var r := _cl_pen_r if _cl_size >= 0 else 6.0
	if multiplayer.is_server():
		r = _pen_r()
	_plat_mesh.top_radius = r
	_plat_mesh.bottom_radius = r
	if _warn_ring != null:
		var tm: TorusMesh = _warn_ring.mesh
		tm.outer_radius = r
		tm.inner_radius = maxf(r - 1.0, 0.2)
		_warn_ring.visible = _cl_warn and fmod(Time.get_ticks_msec() * 0.001, 0.3) < 0.18
	if absf(r - _rail_r) > 0.01 and _rail != null:
		_rail_r = r
		for c in _rail.get_children():
			c.queue_free()
		var n := int(TAU * r / 1.1)
		for i in n:
			if i % 7 == 3:
				continue   # gaps in the rail
			var a := TAU * i / n
			var post := MeshInstance3D.new()
			var bm := BoxMesh.new()
			bm.size = Vector3(0.08, 0.45, 0.08)
			post.mesh = bm
			post.material_override = Build.mat(WHITE)
			_rail.add_child(post)
			post.position = PEN + Vector3(cos(a) * (r - 0.1), PEN_Y + 0.22, sin(a) * (r - 0.1))
			if i % 7 != 2:
				var rail := MeshInstance3D.new()
				var rb := BoxMesh.new()
				rb.size = Vector3(0.05, 0.06, TAU * r / n)
				rail.mesh = rb
				rail.material_override = Build.mat(WHITE)
				_rail.add_child(rail)
				var a2 := a + PI / n
				rail.position = PEN + Vector3(cos(a2) * (r - 0.1), PEN_Y + 0.4, sin(a2) * (r - 0.1))
				rail.rotation.y = -a2


func _me():
	if game == null or not multiplayer.has_multiplayer_peer():
		return null
	return game.players_by_peer.get(multiplayer.get_unique_id())


func _update_reticle() -> void:
	if _reticle == null:
		return
	var me = _me()
	var st: Array = _st_of(multiplayer.get_unique_id()) if me != null else []
	if me == null or not is_instance_valid(me) or st.is_empty() or int(st[0]) != 0 or game.rig == null or (int(me.net_flags) & 1) or int(st[4]) + int(st[5]) == 0:
		_reticle.visible = false
		return
	var aim: Vector3 = game.rig.aim()
	var flat := Vector3(aim.x, 0, aim.z).normalized()
	var origin: Vector3 = me.global_position + Vector3.UP * 0.5 + flat * 0.55
	var cands: Array = []
	for pid in game.players_by_peer:
		var q = game.players_by_peer[pid]
		var qs := _st_of(pid)
		if is_instance_valid(q) and not qs.is_empty() and int(qs[0]) == 0:
			cands.append([q.global_position, q.team])
	var dir := aim_dir(origin, aim, me.team, cands)
	var land := _predict(origin, dir * R_SPEED)
	_reticle.visible = land != Vector3.INF
	if _reticle.visible:
		_reticle.global_position = land + Vector3.UP * 0.07


## Point the camera across the court at the round start (and at the Pen while you're an animal).
func _aim_camera() -> void:
	var me = _me()
	if me == null or not is_instance_valid(me) or game.rig == null:
		return
	var st := _st_of(me.peer_id)
	if st.is_empty():
		return
	var animal := int(st[0]) != 0 and bool(st[10])
	var key := "%d:%d:%s:%d" % [round_n_client(), me.team, animal, _cl_size]
	if key == _yaw_key:
		return
	_yaw_key = key
	if animal:
		game.rig.yaw = atan2(-(PEN.x - me.global_position.x), -(PEN.z - me.global_position.z)) if me.global_position.distance_to(PEN) > 3.0 else (-PI * 0.5 * side(me.team))
	else:
		game.rig.yaw = -PI * 0.5 if me.team == 0 else PI * 0.5


var _cl_round := 0


func round_n_client() -> int:
	return _cl_round


## Client: a big OUT OF ROCKETS once when you run dry (not every second).
func _ammo_alert() -> void:
	if game == null or game.hud == null:
		return
	var st := _st_of(multiplayer.get_unique_id())
	if st.is_empty() or int(st[0]) != 0:
		_my_ammo = -1
		return
	var a := int(st[4]) + int(st[5])
	if a == 0 and _my_ammo > 0 and not bool(st[6]):
		game.hud.announce("OUT OF ROCKETS: back to your rack", true)
	_my_ammo = a


# ================================================================ prompts (client)

func prompt_for(p) -> String:
	var st := _st_of(p.peer_id)
	if st.is_empty():
		return ""
	if int(st[0]) != 0:
		if bool(st[9]):
			return "=POOF! You're turning into an animal..."
		return "=You're out: watch from the bench (the Pen opens in the next update)"
	var parts: Array = []
	var ammo := "Rockets: %s + %d%s" % ["[LOADED]" if int(st[4]) > 0 and not bool(st[6]) else ("[reloading]" if bool(st[6]) else "[empty]"), int(st[5]),
		("  (%d golden)" % int(st[8])) if int(st[8]) > 0 else ""]
	if int(st[4]) + int(st[5]) == 0:
		parts.append("OUT OF ROCKETS: back to your rack")
	else:
		parts.append("{slap} Fire   {use} Dive   " + ammo)
	if int(p.net_flags) & 1:
		parts.append("{slap} throw · they'll take the next hit")
	var near := false
	for rp in rack_points(maxi(_cl_size, 0), clampi(p.team, 0, 1)):
		if Vector2(p.global_position.x - rp.x, p.global_position.z - rp.z).length() < RACK_R + 0.3:
			near = true
	if near:
		parts.append("Stand here to reload rockets")
	if bool(st[2]) and not _told.has("cone"):
		parts.append("Second life! One more hit and you're a critter for good")
	return "    ".join(PackedStringArray(parts))


# ================================================================ bots

var _bot := {}   # pid -> {"dodge_t", "react", "catch", "strafe", "target"}


func bot_input(pid: int, t: float) -> Dictionary:
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p):
		return {}
	var st: Dictionary = _ensure(pid)
	var bs: Dictionary = _bot.get(pid, {})
	if bs.is_empty():
		bs = {"dodge_t": -1.0, "catch_t": -1.0, "strafe": randf_range(-1.0, 1.0), "next_fire": 0.0, "seen": {}}
		_bot[pid] = bs
	if int(st["form"]) != 0:
		return _pen_bot(p, st, bs, t)
	return _court_bot(p, st, bs, t)


func _court_bot(p, st: Dictionary, bs: Dictionary, t: float) -> Dictionary:
	var pos: Vector3 = p.global_position
	var s := size_of(size_i)
	var hx: float = s["hx"]
	var hz: float = s["hz"]
	var cz := court_cz(size_i)
	var my_side := side(p.team)
	var b := 0
	var goal := Vector3.ZERO
	var ammo: int = int(st["tube"]) + int(st["spare"])
	# 1) ammo: golden rockets in the opening rush, otherwise the rack when empty
	var best_g = null
	var gd := 1e9
	for g in golds:
		if int(g[1]) == p.team:
			var d: float = (g[0] as Vector3).distance_to(pos)
			if d < gd:
				gd = d
				best_g = g[0]
	if best_g != null and ammo < 4 and gd < 14.0:
		goal = best_g
	elif ammo == 0:
		var racks := rack_points(size_i, p.team)
		goal = racks[0]
		for rp in racks:
			if (rp as Vector3).distance_to(pos) < goal.distance_to(pos):
				goal = rp
	else:
		# strafe along a line 3-5 m back from the net
		if randf() < 0.01:
			bs["strafe"] = randf_range(-1.0, 1.0)
		goal = Vector3(my_side * (3.5 + 1.5 * sin(t * 0.3 + p.peer_id)), 0, cz + float(bs["strafe"]) * (hz - 1.5))
	var to := goal - pos
	to.y = 0.0
	var m := Vector2(to.x, to.z)
	m = m.normalized() if m.length() > 0.6 else Vector2.ZERO
	# 2) pick a target and aim (lead the shot)
	var target = null
	var td := 1e9
	for q in players():
		if q.team == p.team:
			continue
		var qs: Dictionary = _ensure(q.peer_id)
		if int(qs["form"]) != 0 or float(qs["beat"]) > 0.0:
			continue
		var d: float = q.global_position.distance_to(pos)
		var still: float = 0.7 if q.linear_velocity.length() < 1.0 else 1.0
		if d * still < td:
			td = d * still
			target = q
	var aim := Vector3(-my_side, 0, 0)
	if target != null:
		var flight: float = target.global_position.distance_to(pos) / R_SPEED
		var lead: Vector3 = target.global_position + Vector3(target.linear_velocity.x, 0, target.linear_velocity.z) * flight * 0.8
		var err := 0.6 + 0.12 * td
		lead += Vector3(randf_range(-err, err), 0, randf_range(-err, err))
		var muzzle: Vector3 = pos + Vector3.UP * 0.5
		var dir = lob_dir(lead - muzzle)
		if dir != null:
			var dd: Vector3 = dir
			var pitch := asin(clampf(dd.y, -1.0, 1.0)) - deg_to_rad(ELEV_BIAS)
			var fl := Vector3(dd.x, 0, dd.z).normalized()
			aim = fl * cos(pitch) + Vector3.UP * sin(pitch)
			if int(st["tube"]) > 0 and float(st["reload"]) <= 0.0 and t >= float(bs["next_fire"]) and td < 26.0:
				b |= 4
				bs["next_fire"] = t + randf_range(0.6, 2.4)
	# 3) dodge / catch incoming rockets
	for r in rockets:
		if int(r["team"]) == p.team:
			continue
		var rp: Vector3 = r["pos"]
		var rv: Vector3 = r["vel"]
		var rel := pos - rp
		var tca := rel.dot(rv) / maxf(rv.length_squared(), 0.01)
		if tca < 0.0 or tca > 0.7:
			continue
		var miss := (rp + rv * tca - pos).length()
		if miss > 1.4:
			continue
		var seen: Dictionary = bs["seen"]
		if not seen.has(r["id"]):
			seen[r["id"]] = {"react": t + randf_range(0.15, 0.45), "catch": randf() < 0.15, "err": randf_range(-0.12, 0.12)}
		var plan: Dictionary = seen[r["id"]]
		if bool(plan["catch"]):
			aim = Vector3(-rv.x, 0, -rv.z).normalized()
			m = Vector2.ZERO
			if tca < 0.22 + float(plan["err"]):
				b |= 2
		elif t >= float(plan["react"]):
			var away := Vector3(rv.z, 0, -rv.x).normalized()
			if away.dot(pos - (rp + rv * tca)) < 0.0:
				away = -away
			m = Vector2(away.x, away.z)
			if float(st["dive_cd"]) <= 0.0 and miss < 1.0:
				b |= 8
	if (b & 2) == 0 and (b & 4) and p.grab_target != null:
		b &= ~4
	return {"m": m, "a": aim, "b": b}


func _pen_bot(_p, _st: Dictionary, _bs: Dictionary, _t: float) -> Dictionary:
	return {}


# ================================================================ labs

var _lab := {}


## critter_rocket: the rules of a hit, one scripted scene after another.
func _lab_rocket_tick(dt: float) -> void:
	if _lab.is_empty():
		_lab = {"step": 0, "t": 0.0, "bodies": []}
		for k in 3:
			var pid := 960 + k
			teams[pid] = 0 if k < 2 else 1   # 960, 961 RED (host's team...), 962 BLUE
			var d := spawn_data(pid)
			d.merge({"peer": pid, "name": ["Mate", "Mate2", "Enemy"][k], "color": Color.from_hsv(k * 0.3, 0.6, 0.9)})
			var q = game.spawn("player", Vector3(0, -50, 0), d)
			_lab["bodies"].append(q)
			_ensure(pid)
	var host = game.players_by_peer.get(1)
	if host == null:
		return
	var mate = _lab["bodies"][0]
	var enemy = _lab["bodies"][2]
	_lab["t"] = float(_lab["t"]) + dt
	var t: float = _lab["t"]
	var step: int = _lab["step"]
	var hs: Dictionary = _ensure(1)
	game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
	if host.team != 0:
		# the lab assumes the host is RED
		host.team = 0
		teams[1] = 0
	match step:
		0:   # direct hit: the enemy rocket hits the host square on
			if t < dt * 1.5:
				_lab_reset([host, mate, enemy])
				respawn(host, Vector3(-6, 1.0, 0))
				respawn(enemy, Vector3(6, 1.0, 0))
			if t > 0.5 and not _lab.has("f0"):
				_lab["f0"] = true
				launch(enemy.peer_id, Vector3(5, 1.0, 0), Vector3(-R_SPEED, 0, 0), 1)
			if t > 1.6:
				lab_m["direct_transforms"] = int(hs["form"]) == 1
				_lab_next()
		1:   # outer splash: a rocket hits the ground 2 m from the host: shoved 3-6 m, still human
			if t < dt * 1.5:
				_lab_reset([host, mate, enemy])
				respawn(host, Vector3(-6, 1.0, 0))
				respawn(enemy, Vector3(6, 1.0, 0))
			if t > 0.6 and not _lab.has("f1"):
				_lab["f1"] = true
				_lab["x0"] = host.global_position
				var r := {"id": _rid, "pos": Vector3(-8, 0.2, 0), "vel": Vector3(-1, -1, 0), "team": 1, "by": enemy.peer_id, "t": 0.0, "gold": false, "rid": RID()}
				_rid += 1
				explode(r, Vector3(-8.0, 0.1, 0), null)
			if t > 2.6:
				var moved: float = Vector2(host.global_position.x - (_lab["x0"] as Vector3).x, host.global_position.z - (_lab["x0"] as Vector3).z).length()
				lab_m["splash_m"] = moved
				lab_m["splash_human"] = int(hs["form"]) == 0
				_lab_next()
		2:   # rocket jump: jump, fire at your own feet: 3.5 m or more, no transform
			if t < dt * 1.5:
				_lab_reset([host, mate, enemy])
				respawn(host, Vector3(-6, 1.0, 0))
				_lab["y0"] = 0.0
				_lab["ymax"] = 0.0
			if t > 0.5 and t < 0.6:
				game.inputs[1] = {"m": Vector2.ZERO, "b": 1}
			if t > 0.5 and _lab["y0"] == 0.0:
				_lab["y0"] = host.global_position.y
			if t > 0.75 and not _lab.has("f2"):
				_lab["f2"] = true
				host.aim = Vector3(0.05, -1, 0).normalized()
				var dir := aim_dir(_muzzle(host), host.aim, 0, [])
				launch(1, host.global_position + Vector3.DOWN * 0.2, dir * R_SPEED, 0)
			_lab["ymax"] = maxf(float(_lab["ymax"]), host.global_position.y)
			if t > 2.8:
				lab_m["rocket_jump_m"] = float(_lab["ymax"]) - float(_lab["y0"])
				lab_m["rocket_jump_human"] = int(hs["form"]) == 0
				_lab_next()
		3:   # a teammate's rocket never transforms you
			if t < dt * 1.5:
				_lab_reset([host, mate, enemy])
				respawn(host, Vector3(-3, 1.0, 0))
				respawn(mate, Vector3(-9, 1.0, 0))
			if t > 0.5 and not _lab.has("f3"):
				_lab["f3"] = true
				launch(mate.peer_id, Vector3(-8.2, 1.0, 0), Vector3(R_SPEED, 0, 0), 0)
			if t > 1.6:
				lab_m["teammate_safe"] = int(hs["form"]) == 0
				_lab_next()
		4, 5:   # a timed catch (0.15 s before) turns the shooter; a catch 0.5 s early explodes on you
			var early := step == 5
			if t < dt * 1.5:
				_lab_reset([host, mate, enemy])
				respawn(host, Vector3(-4, 1.0, 0))
				respawn(enemy, Vector3(6, 1.0, 0))
				host.facing = Vector3(1, 0, 0)
				_lab["spare0"] = int(hs["spare"])
			if t > 0.4 and not _lab.has("f%d" % step):
				_lab["f%d" % step] = true
				_lab["fire_t"] = t
				launch(enemy.peer_id, Vector3(5.2, 1.0, 0), Vector3(-R_SPEED, 0, 0), 1)
			var eta := 9.0
			if not rockets.is_empty():
				eta = ((rockets[0]["pos"] as Vector3).x - (host.global_position.x + R_RAD + 0.2)) / R_SPEED
			var press_at := 0.5 if early else 0.15
			if _lab.has("fire_t") and eta < press_at:
				_lab["holding"] = true
			var holding: bool = _lab.get("holding", false)
			game.inputs[1] = {"m": Vector2.ZERO, "b": 2 if holding else 0, "a": Vector3(1, 0, 0)}
			if t > 1.8:
				if early:
					lab_m["early_catch_explodes"] = int(hs["form"]) == 1 and int(_ensure(enemy.peer_id)["form"]) == 0
				else:
					lab_m["catch_turns_shooter"] = int(_ensure(enemy.peer_id)["form"]) == 1 and int(hs["form"]) == 0
					lab_m["catch_adds_rocket"] = int(hs["spare"]) + int(hs["tube"]) > int(_lab["spare0"]) + 1 - 1
				_lab_erase_fire()
				_lab.erase("holding")
				_lab_next()
		6:   # human shield: the host holds a teammate up; the teammate takes the hit
			if t < dt * 1.5:
				_lab_reset([host, mate, enemy])
				respawn(host, Vector3(-5, 1.0, 0))
				respawn(mate, Vector3(-3.9, 1.0, 0))
				host.facing = Vector3(1, 0, 0)
			game.inputs[1] = {"m": Vector2.ZERO, "b": 2 if t > 0.2 else 0, "a": Vector3(1, 0, 0)}
			if t > 1.0 and not _lab.has("f6"):
				_lab["f6"] = true
				lab_m["shield_held"] = host.grab_target == mate
				launch(enemy.peer_id, Vector3(5, 1.0, 0), Vector3(-R_SPEED, 0, 0), 1)
			if t > 2.2:
				lab_m["shield_mate_turned"] = int(_ensure(mate.peer_id)["form"]) == 1
				lab_m["shield_holder_safe"] = int(hs["form"]) == 0
				_lab_next()
		7:   # the net wall: a big splash next to the net never pushes you across
			if t < dt * 1.5:
				_lab_reset([host, mate, enemy])
				respawn(host, Vector3(-1.4, 1.0, 0))
				_lab["maxx"] = -99.0
			if t > 0.4 and not _lab.has("f7"):
				_lab["f7"] = true
				var r := {"id": _rid, "pos": Vector3(-3, 0.2, 0), "vel": Vector3(1, -1, 0), "team": 1, "by": enemy.peer_id, "t": 0.0, "gold": false, "rid": RID()}
				_rid += 1
				explode(r, Vector3(-2.9, 0.3, 0), null)
			_lab["maxx"] = maxf(float(_lab["maxx"]), host.global_position.x)
			if t > 2.4:
				lab_m["net_max_x"] = float(_lab["maxx"])
				lab_m["net_holds"] = float(_lab["maxx"]) < 0.0
				_lab_next()
		_:
			_lab_finish_rocket()


func _lab_erase_fire() -> void:
	_lab.erase("fire_t")


func _lab_next() -> void:
	_lab["step"] = int(_lab["step"]) + 1
	_lab["t"] = 0.0


func _lab_reset(bodies: Array) -> void:
	for r in rockets:
		_fx_all("_c_boom", [r["id"], Vector3.ZERO, 3])
	rockets.clear()
	for q in bodies:
		if q == null or not is_instance_valid(q):
			continue
		if q.grab_target != null:
			q._release()
		var keep := int(_ensure(q.peer_id)["last_kind"])
		_make_human(q)
		ps[q.peer_id] = _fresh_state()
		ps[q.peer_id]["last_kind"] = keep
		respawn(q, Vector3(randf_range(-8, -6), 1.0, randf_range(8, 9)) if q.team == 0 else Vector3(randf_range(6, 8), 1.0, randf_range(8, 9)))
		q.knocked = 0.0


func _lab_finish_rocket() -> void:
	var fails: Array = []
	if not lab_m.get("direct_transforms", false):
		fails.append("direct hit didn't transform")
	if not (float(lab_m.get("splash_m", 0.0)) >= 3.0 and float(lab_m.get("splash_m", 0.0)) <= 6.5) or not lab_m.get("splash_human", false):
		fails.append("splash should shove 3-6 m and not transform")
	if float(lab_m.get("rocket_jump_m", 0.0)) < 3.5 or not lab_m.get("rocket_jump_human", false):
		fails.append("rocket jump under 3.5 m or transformed")
	if not lab_m.get("teammate_safe", false):
		fails.append("teammate rocket transformed")
	if not lab_m.get("catch_turns_shooter", false) or not lab_m.get("catch_adds_rocket", false):
		fails.append("timed catch didn't turn the shooter / add a rocket")
	if not lab_m.get("early_catch_explodes", false):
		fails.append("early catch didn't explode on the catcher")
	if not lab_m.get("shield_mate_turned", false) or not lab_m.get("shield_holder_safe", false):
		fails.append("human shield")
	if not lab_m.get("net_holds", false):
		fails.append("splash pushed someone across the net")
	if not fails.is_empty():
		lab_m["result"] = "FAIL: " + "; ".join(PackedStringArray(fails))
	else:
		lab_m["result"] = "ok"
	lab_report()


## critter_match: a whole bot match; every round 40-75 s.
var _lab_done := false
const MATCH_MIN_ROUND := 3.0   # M1 (court only): rounds just have to be real rounds; 40 s once the Pen is in


func _lab_match_tick() -> void:
	if phase != "done" or _lab_done:
		return
	_lab_done = true
	var w := match_winners()
	lab_m = {"players": players().size(), "rounds": round_n, "team_wins": team_wins, "round_s": round_lengths, "shots": shots,
		"catches": catches_total, "comebacks": comebacks_total, "repeat_rolls": repeat_rolls,
		"winner": TEAM_NAMES[team_of(w[0])] if not w.is_empty() else "draw"}
	var fails: Array = []
	for rl in round_lengths:
		if (float(rl) < MATCH_MIN_ROUND or float(rl) > 75.5) and not Net.short_rounds:
			fails.append("a round took %.1f s (want 40-75)" % float(rl))
			break
	if repeat_rolls > 0:
		fails.append("the roulette repeated a player's last animal")
	if not fails.is_empty():
		lab_m["result"] = "FAIL: " + "; ".join(PackedStringArray(fails))
	lab_report()
