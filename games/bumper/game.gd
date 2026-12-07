extends "res://scripts/modes/round_mode.gd"
## YOGA BALL SUMO: everyone rides a big exercise ball and tries to knock everyone else off.
## Last one on wins the round, best of 3. Replaced Cart Derby ("we've already got 2 driving games").
##
## Best of 3, so the match plays the three arenas in a random order, one per round (no arena vote):
## POOL COVER (the cover sags toward the crowd, off = splash), TRAMPOLINE (bouncy, high hops, the safety
## net comes down first) and PATIO DECK (square, on stilts, junk rolls out of the house). On every arena the edge crumbles away ring by ring, the floor tilts toward
## wherever the crowd is, junk rolls across, and a pop-up sprinkler arm starts sweeping the middle.
##
## Ball controls (no new buttons): move rolls (camera-relative, real momentum), {jump} hops,
## {slap} dashes (a bump that hits much harder), hold {grab} to brace (heavy and hard to push, but
## slow; a dash into a braced ball bounces off). Knocked-out players land on the lawn and throw pies
## from the pie tables: a pie gives a ball a real shove, and an assist counts.
##
## The ball is a "ball" vehicle (scripts/entities/vehicle.gd preset); its handling lives here in
## vehicle_step(), which vehicle.gd calls on the server.
## Labs: bumper_knock (knock physics), bumper_pies, bumper_stages (a whole match: each round on its own
## arena, random order, the arena named in the round banner), bumper_pool / bumper_tramp / bumper_deck
## (8 bots play a whole match on that arena), bumper_big (16), bumper_overtime (the floor drops at the buzzer).
## --bumper-map=pool|tramp|deck plays every round there.
##
## Seeded arena variants (docs/designs/procgen.md, "Yoga Ball Sumo"): one match seed (LevelSeed prefix "bumper":
## --bumper-seed=N / --level-seed=N; 0 = the classic floors, and labs default to 0) gives every round its own
## floor: outer tiles / deck boards missing from the start, bollards or pool noodles on the ring seams, and the
## crumble pattern. Fair by construction: the floor has d-fold symmetry with d the seat count or a divisor of it
## (Seeded.rotate_n), and every seat sits on solid floor 2 m from any hole or bump. The tiles are server
## entities, so no seed handshake. Lab bumper_procgen: 200 seeds through the generator + validator.

const META := {
	"id": "bumper",
	"name": "YOGA BALL SUMO",
	"type": "Free-for-all",
	"quick": true,
	"players": [2, 16],
	"author": "SmuckoDome",
	"card": {
		"goal": "Ride your yoga ball and knock everyone else off. Last one on wins the round.",
		"how": [
			"Move to roll (it keeps its momentum). {jump} hops, {slap} dashes into people.",
			"Hold {grab} to brace: heavy and hard to shove, but slow.",
			"Knocked off? Grab pies from the tables and throw them ({slap}) at the survivors.",
			"Best of 3, one arena each. The edge crumbles as it goes; at the buzzer the whole floor drops.",
		],
		"tip": "Bracing on the edge is a great plan until the edge falls off.",
		"score": "Last one on takes the round. {rounds}. The edge crumbles; at the buzzer the floor drops.",
		"controls": [["{move}", "Roll"], ["{jump}", "Hop"], ["{slap}", "Dash into people"], ["{grab}", "Hold: brace (heavy, slow)"], ["{slap}", "Knocked off: throw a pie"]],
		"team": "Free-for-all",
	},
	"settings": [
		{"use": "level"},
		{"use": "rounds"},
		{"use": "bots"},
	],
	"shot_cam": "0,15,19,0,0,0",
	"labs": ["bumper_knock", "bumper_pies", "bumper_stages", "bumper_pool", "bumper_tramp", "bumper_deck", "bumper_overtime",
		"bumper_big", "bumper_procgen"],
}

## The arenas. c = center on the lawn, y = height of the playing surface.
const MAPS := {
	"pool": {"name": "POOL COVER", "c": Vector3(0, 0, 0), "y": 1.6, "shape": "round", "tilt": 9.0,
		"bounce": 0.3, "jump": 6.5, "cols": [Color(0.2, 0.45, 0.85), Color(0.25, 0.55, 0.95)], "center": Color(0.12, 0.3, 0.65)},
	"tramp": {"name": "TRAMPOLINE", "c": Vector3(160, 0, 0), "y": 1.2, "shape": "round", "tilt": 5.0,
		"bounce": 0.8, "jump": 9.5, "cols": [Color(0.13, 0.13, 0.15), Color(0.2, 0.2, 0.23)], "center": Color(0.9, 0.3, 0.2)},
	"deck": {"name": "PATIO DECK", "c": Vector3(-160, 0, 0), "y": 3.0, "shape": "square", "tilt": 6.0,
		"bounce": 0.2, "jump": 6.5, "cols": [Color(0.62, 0.43, 0.26), Color(0.55, 0.37, 0.22)], "center": Color(0.68, 0.5, 0.32)},
}
const MAP_IDS := ["pool", "tramp", "deck"]

const RINGS := [3.0, 5.5, 8.0, 10.5]   # center disc radius, then the outer edge of each ring
const SEGS := [10, 14, 18]             # tiles per ring (round arenas)
const R_MAX := 10.5
const BALL_R := 0.8
const SEAT_H := 1.45
const WARN := 1.8
const SPR_R := 5.0                     # sprinkler arm reach

# Ball handling
const TOP := 8.0          # top rolling speed (m/s)
const ACCEL := 16.0
const AIR := 0.35
const DASH := 7.5         # added speed
const DASH_CD := 1.6
const DASH_T := 0.45
const JUMP_CD := 0.55
const BRACE_MASS := 2.6
const MAX_SPEED := 16.0
# Ball-on-ball hits
const PUNCH := 0.55       # extra speed for the victim per m/s of closing speed
const RECOIL := 0.3
const DASH_HIT := 1.5
const BRACED := 0.35

const BOT_NAMES := ["Bouncy", "Pilates", "Sumo", "Rolly", "Squish", "Wobbles", "Boing", "Doughnut", "Zumba", "Plank",
	"Lunge", "Crunch", "Stretch", "Bloop", "Wiggle"]
const OT_FLOOR := 2.0      # overtime: every ring still up starts dropping within this many seconds
const OT_DISC := 5.0       # ...and the centre disc this long after the buzzer (review 3.14 S1)
const PIE := {"parts": [
	{"shape": "cyl", "radius": 0.28, "height": 0.1, "color": Color(0.8, 0.6, 0.3)},
	{"shape": "cyl", "radius": 0.24, "height": 0.1, "offset": Vector3(0, 0.08, 0), "color": Color(1, 0.97, 0.9), "nocol": true},
], "mass": 1.5, "fragility": 0.0, "splat": true, "name": "", "bounce": 0.0}

const Seeded = preload("res://scripts/procgen/seeded.gd")
const LevelSeed = preload("res://scripts/procgen/level_seed.gd")
const PREFIX := "bumper"
const SEAT_CLEAR := 2.0      # m from a seat to any hole or bump (validator)
const MIN_SOLID := 0.8       # share of the classic floor area there at the start (validator)
const MAX_ORBIT := 8         # copies of one hole / bump at most (an orbit of 16 bollards is a fence)
const VARIANT_TRIES := 6

var level_seed := 0           # 0 = the classic floors (server only: the tiles are entities)
var variant := {}             # this round's floor variant ({} = classic), see _variant()
var map_id := "pool"
var M: Dictionary = MAPS["pool"]
var stage_order: Array = []   # map ids, one per round (a shuffle of MAP_IDS; --bumper-map: that one x3)
var stages_played: Array = []
var _banners: Array = []      # round banners (bumper_stages checks they name the arena)

var balls := {}            # ball eid -> {pid, node, mass, jump_cd, dash_cd, dash_t, prev_b, yaw}
var ball_of := {}          # pid -> ball node
var _prev_v := {}          # ball eid -> velocity last tick
var _pair_cd := {}         # "a:b" -> clock until they can punch again
var last_hit := {}         # victim pid -> [attacker pid, clock, "ball"/"pie"]
var out_order: Array = []  # pids knocked out this round, in order

var tiles: Array = []      # {node, ring, state, t, xf (local), fall_xf}
var _rings_left: Array = []  # per ring: crumble order (tile indexes)
var _ring_at: Array = []     # per ring: clock when it starts crumbling
var _ring_on := -1
var _next_tile := 0.0
var _tile_every := 1.0
var nets: Array = []       # trampoline net panels {node, xf, state, t}
var _net_at := 8.0
var arena_basis := Basis()
var tilt_deg := 0.0
var max_tilt_seen := 0.0
var sprinkler = null
var _spr_h := -0.7
var _spr_ang := 0.0
var _spr_dir := 1.0
var _spr_on := false
var _spr_flip := 0.0
var _spr_fx := 0.0
var junk: Array = []
var _junk_t := 0.0
var _pie_t := 0.0
var _tables: Array = []    # pie table positions (world)
var _piles: Array = []     # per table: pie eids
var _clock := 0.0          # seconds of play this round
var _outer := 2            # outermost ring used this round (index into RINGS, 1..3)

# Stats
var knockoffs := {}        # pid -> balls knocked off
var assists := {}          # pid -> pie assists
var pie_ball_hits := {}    # pid -> pies that hit a ball
var self_falls := {}       # pid -> fell off with no help
var dashes := {}           # pid -> dashes
var tiles_fallen := 0
var junk_rolled := 0
var _stats_round_winners: Array = []
var _all_pies: Array = []   # every pie eid we made (despawned each round: review 3.14 S3)
var _ot_rounds := 0
var _ended_in_ot := false
var _ot_len := 0.0
var _pies_left_over := 0    # labs: pies still around right after setup_round (must stay 0)
var _respawned_in_countdown := 0

# Bots (labs / --bumper-bots)
var my_bots: Array = []
var _bt := 0.0
var _lab_done := false
var _lab := {}


func _init() -> void:
	title = str(META.name)
	round_time = 75.0
	cam_dist = 11.0
	cam_pitch = -30.0
	kill_y = -12.0
	spawn_center = M.c + Vector3(0, 1.5, R_MAX + 6.0)


func _set_map(id: String) -> void:
	map_id = id
	M = MAPS[id]


func _center() -> Vector3:
	return M.c + Vector3(0, M.y, 0)


func _arena_xf() -> Transform3D:
	return Transform3D(arena_basis, _center())


func _local(pos: Vector3) -> Vector3:
	return _arena_xf().affine_inverse() * pos


func pname_of(pid: int) -> String:
	if Net.players.has(pid):
		return Net.players[pid].name
	var p = game.players_by_peer.get(pid) if game else null
	if p != null and is_instance_valid(p):
		return p.pname
	return "someone"


func end_round(winners: Array) -> void:
	if phase == "play":
		_ended_in_ot = overtime
		_ot_len = overtime_t if overtime else 0.0
		_stats_round_winners.append(", ".join(PackedStringArray(winners.map(func(w): return pname_of(w)))) if not winners.is_empty() else "-")
	super.end_round(winners)


## On the lawn beside the current arena (the round start seats everyone on a ball on the arena).
func spawn_point(_pid: int, idx: int) -> Vector3:
	return M.c + Vector3(-7.0 + (idx % 8) * 2.0, 1.2, R_MAX + 6.0 + (idx / 8) * 2.0)


# ------------------------------------------------------------------ the world (every peer)

func build_static() -> void:
	if game == null or game.is_server:
		level_seed = level_seed_for(PREFIX)   # (the pre-match LEVEL row, round_mode.gd; here, not in server_start: a practice round's replay_level is still set)
	for id in MAP_IDS:
		var m: Dictionary = MAPS[id]
		var c: Vector3 = m.c
		Build.box(self, Vector3(64, 1, 64), c + Vector3(0, -0.5, 0), GRASS)
		wall_in(c + Vector3(-32, -3, -32), c + Vector3(32, 0, 32))   # hard walls (playtest 2026-11-28): off the ball = onto the lawn, never off the map
		Build.surround(self, c, Vector2(24, 24), 21 + MAP_IDS.find(id), "nswe", 6.0)
		# Spectators stay on the lawn (player-only wall: balls, pies and junk go straight through)
		for i in 24:
			var a := i * TAU / 24.0
			var bp := c + Vector3(cos(a), 0, sin(a)) * (R_MAX + 2.2) + Vector3(0, 4, 0)
			var bar := Build.barrier(self, Vector3(3.2, 8, 0.3), bp)
			bar.rotation.y = PI * 0.5 - a
		# Pie tables
		for i in 4:
			var a := (i + 0.5) * TAU / 4.0
			var tp := c + Vector3(cos(a), 0, sin(a)) * (R_MAX + 4.0)
			Build.box(self, Vector3(1.6, 0.8, 0.9), tp + Vector3(0, 0.4, 0), WOOD, Vector3(0, rad_to_deg(PI * 0.5 - a), 0))
			Build.hint(self, "PIES", tp + Vector3(0, 1.5, 0), 32, Color(1, 0.85, 0.6))
		match id:
			"pool":
				_build_pool(m)
			"tramp":
				_build_tramp(m)
			"deck":
				_build_deck(m)


func _build_pool(m: Dictionary) -> void:
	var c: Vector3 = m.c
	var wall_r := R_MAX + 0.35
	# Above-ground pool: the wall (looks only, so balls fall in), low water, a ladder and loungers
	for i in 36:
		var a := i * TAU / 36.0
		var p := c + Vector3(cos(a), 0, sin(a)) * wall_r + Vector3(0, (m.y - 0.15) * 0.5, 0)
		Build.box(self, Vector3(1.9, m.y - 0.15, 0.15), p, Color(0.85, 0.88, 0.92), Vector3(0, rad_to_deg(PI * 0.5 - a), 0), false)
		var rim := c + Vector3(cos(a), 0, sin(a)) * wall_r + Vector3(0, m.y - 0.12, 0)
		Build.box(self, Vector3(1.95, 0.08, 0.4), rim, Color(0.3, 0.5, 0.8), Vector3(0, rad_to_deg(PI * 0.5 - a), 0), false)
	Build.cyl(self, wall_r - 0.1, 0.05, c + Vector3(0, 0.6, 0), Color(0.35, 0.7, 0.95, 0.85), Vector3.ZERO, false)
	for k in 2:
		var lx := (R_MAX + 0.9) * (1 if k == 0 else -1)
		Build.box(self, Vector3(0.08, m.y + 0.6, 0.08), c + Vector3(lx, (m.y + 0.6) * 0.5, -0.4), WHITE, Vector3.ZERO, false)
		Build.box(self, Vector3(0.08, m.y + 0.6, 0.08), c + Vector3(lx, (m.y + 0.6) * 0.5, 0.4), WHITE, Vector3.ZERO, false)
	for i in 4:
		var a := i * TAU / 4.0
		Build.model(self, "furniture/loungeChair", c + Vector3(cos(a), 0, sin(a)) * (R_MAX + 6.5), Vector3(0.8, 0, 0), rad_to_deg(-a) + 90.0)


func _build_tramp(m: Dictionary) -> void:
	var c: Vector3 = m.c
	# Padding ring and legs (looks only), and the net poles
	for i in 30:
		var a := i * TAU / 30.0
		var p := c + Vector3(cos(a), 0, sin(a)) * (R_MAX + 0.25) + Vector3(0, m.y - 0.05, 0)
		Build.box(self, Vector3(2.3, 0.2, 0.6), p, Color(0.15, 0.45, 0.9), Vector3(0, rad_to_deg(PI * 0.5 - a), 0), false)
	for i in 8:
		var a := i * TAU / 8.0
		var lp := c + Vector3(cos(a), 0, sin(a)) * (R_MAX + 0.3)
		Build.box(self, Vector3(0.12, m.y, 0.12), lp + Vector3(0, m.y * 0.5, 0), Color(0.55, 0.55, 0.6), Vector3.ZERO, false)
		Build.box(self, Vector3(0.1, 2.4, 0.1), lp + Vector3(0, m.y + 1.2, 0), Color(0.55, 0.55, 0.6), Vector3.ZERO, false)
	for i in 3:
		Build.model(self, "nature/tree_oak", c + Vector3(-18 + i * 18, 0, -17), Vector3(0, 7, 0), i * 70.0)


func _build_deck(m: Dictionary) -> void:
	var c: Vector3 = m.c
	# Stilts, a hillside falling away to the south, the house wall and sliding door to the north
	for x in [-9.0, -3.0, 3.0, 9.0]:
		for z in [-9.0, -3.0, 3.0, 9.0]:
			Build.box(self, Vector3(0.3, m.y, 0.3), c + Vector3(x, m.y * 0.5, z), DARK_WOOD, Vector3.ZERO, false)
	Build.box(self, Vector3(30, 8, 0.5), c + Vector3(0, 4.0, -R_MAX - 3.2), Color(0.85, 0.8, 0.7), Vector3.ZERO, false)
	Build.box(self, Vector3(4, 2.4, 0.1), c + Vector3(0, m.y + 1.2, -R_MAX - 2.9), Color(0.6, 0.8, 0.95, 0.6), Vector3.ZERO, false)
	Build.label(self, "THE HOUSE", c + Vector3(0, m.y + 3.0, -R_MAX - 2.8), 70, Color(0.3, 0.2, 0.15), false)
	Build.model(self, "survival/barrel", c + Vector3(6, 0, -R_MAX - 1.5), Vector3(0, 1.0, 0))
	Build.model(self, "nature/rock_largeA", c + Vector3(-12, 0, 9), Vector3(0, 2.0, 0))
	Build.model(self, "nature/tree_fat", c + Vector3(14, 0, 12), Vector3(0, 6.0, 0))


# ------------------------------------------------------------------ the arena floor (server)

## Tiles for one round: [ring, local transform, parts]. ring 0 = the center (never falls).
func _layout() -> Array:
	return _layout_of(M, _outer)


func _layout_of(mp: Dictionary, outer: int) -> Array:
	var out: Array = []
	var cols: Array = mp.cols
	if mp.shape == "round":
		out.append([0, Transform3D(Basis(), Vector3(0, -0.25, 0)), [{"shape": "cyl", "radius": RINGS[0], "height": 0.5, "color": mp.center}]])
		for k in range(1, outer + 1):
			var r0: float = RINGS[k - 1]
			var r1: float = RINGS[k]
			var n: int = SEGS[k - 1]
			var mid := (r0 + r1) * 0.5
			var w := TAU * (r0 + (r1 - r0) * 0.8) / n
			for i in n:
				var ang := (i + 0.5) * TAU / n
				var pos := Vector3(cos(ang), 0, sin(ang)) * mid + Vector3(0, -0.25 + (i % 2) * 0.004, 0)
				var col: Color = cols[(i + k) % 2]
				out.append([k, Transform3D(Basis(Vector3.UP, PI * 0.5 - ang), pos), [{"size": Vector3(w, 0.5, r1 - r0), "color": col}]])
	else:
		var h0: float = RINGS[0]
		var parts := [{"size": Vector3(h0 * 2, 0.5, h0 * 2), "color": mp.center}]
		for i in 6:
			parts.append({"size": Vector3(0.05, 0.02, h0 * 2), "offset": Vector3(-h0 + (i + 0.5) * h0 / 3.0, 0.26, 0), "color": DARK_WOOD, "nocol": true})
		out.append([0, Transform3D(Basis(), Vector3(0, -0.25, 0)), parts])
		for k in range(1, outer + 1):
			var r0: float = RINGS[k - 1]
			var r1: float = RINGS[k]
			var mid := (r0 + r1) * 0.5
			var dep := r1 - r0
			var idx := 0
			for s in [-1.0, 1.0]:
				var n_ns := ceili(r1 * 2.0 / 3.0)
				for i in n_ns:
					var w := r1 * 2.0 / n_ns
					out.append([k, Transform3D(Basis(), Vector3(-r1 + (i + 0.5) * w, -0.25 + (idx % 2) * 0.004, s * mid)), _boards(Vector3(w, 0.5, dep), true, cols[idx % 2])])
					idx += 1
				var n_ew := ceili(r0 * 2.0 / 3.0)
				for i in n_ew:
					var w := r0 * 2.0 / n_ew
					out.append([k, Transform3D(Basis(), Vector3(s * mid, -0.25 + (idx % 2) * 0.004, -r0 + (i + 0.5) * w)), _boards(Vector3(dep, 0.5, w), false, cols[idx % 2])])
					idx += 1
	return out


func _boards(sz: Vector3, along_x: bool, col: Color) -> Array:
	var parts: Array = [{"size": sz, "color": col}]
	var across: float = sz.z if along_x else sz.x
	var nb := int(across / 0.5)
	for i in range(1, nb):
		var o := -across * 0.5 + i * across / nb
		parts.append({"size": Vector3(sz.x, 0.02, 0.04) if along_x else Vector3(0.04, 0.02, sz.z),
			"offset": Vector3(0, 0.26, o) if along_x else Vector3(o, 0.26, 0), "color": DARK_WOOD, "nocol": true})
	return parts


func _build_floor() -> void:
	for tl in tiles:
		if is_instance_valid(tl.node):
			game.despawn(tl.node.eid)
	for nt in nets:
		if is_instance_valid(nt.node):
			game.despawn(nt.node.eid)
	tiles.clear()
	nets.clear()
	arena_basis = Basis()
	tilt_deg = 0.0
	var by_ring: Array = []
	for k in 4:
		by_ring.append([])
	var xf := _arena_xf()
	var lay := _layout()
	variant = _round_variant(lay)
	var holes: Array = variant.get("holes", [])
	var extra: Dictionary = variant.get("parts", {})
	var tile_of := {}   # layout index -> tiles index
	for li in lay.size():
		var t: Array = lay[li]
		if holes.has(li):
			continue
		var parts: Array = t[2]
		if extra.has(li):
			parts = parts + extra[li]
		var node = game.spawn("kinematic", xf * t[1], {"parts": parts, "friction": 0.9})
		node.physics_material_override.bounce = M.bounce
		tiles.append({"node": node, "ring": t[0], "state": "solid", "t": 0.0, "xf": t[1]})
		by_ring[t[0]].append(tiles.size() - 1)
		tile_of[li] = tiles.size() - 1
	# Crumble order: a bite that grows both ways from a random spot (a seeded floor: its own pattern)
	_rings_left = [[], [], [], []]
	for k in range(1, _outer + 1):
		if not variant.is_empty():
			_rings_left[k] = (variant.order[k] as Array).map(func(li): return tile_of[li])
			continue
		var ids: Array = by_ring[k]
		var n := ids.size()
		var s := randi() % n
		var order: Array = [ids[s]]
		for j in range(1, n):
			var step := (j + 1) / 2 * (1 if j % 2 == 1 else -1)
			order.append(ids[posmod(s + step, n)])
		_rings_left[k] = order
	_ring_at = [1e9, 58.0, 36.0, 13.0]
	if _outer == 2:
		_ring_at = [1e9, 50.0, 13.0, 1e9]
	_ring_on = -1
	if Net.lab in ["bumper_knock", "bumper_pies"]:
		_ring_at = [1e9, 1e9, 1e9, 1e9]
	# Trampoline safety net: comes down panel by panel before the edge goes
	if map_id == "tramp":
		var edge: float = RINGS[_outer]
		var n := 20 if _outer == 3 else 16
		for i in n:
			var a := (i + 0.5) * TAU / n
			var w := TAU * edge / n + 0.1
			var lx := Transform3D(Basis(Vector3.UP, PI * 0.5 - a), Vector3(cos(a), 0, sin(a)) * (edge + 0.15) + Vector3(0, 1.1, 0))
			var node = game.spawn("kinematic", xf * lx, {"parts": [{"size": Vector3(w, 2.2, 0.1), "color": Color(0.05, 0.05, 0.08, 0.45)}], "friction": 0.3})
			node.physics_material_override.bounce = 0.6
			nets.append({"node": node, "xf": lx, "state": "up", "t": 0.0})
		nets.shuffle()
		_net_at = 7.0 if not Net.lab in ["bumper_knock", "bumper_pies"] else 1e9


func _edge() -> float:
	for k in range(_outer, 0, -1):
		var any := false
		for tl in tiles:
			if tl.ring == k and tl.state in ["solid", "warn"]:
				any = true
				break
		if any:
			return RINGS[k]
	return RINGS[0]


## How far a local position is inside the current edge (negative = outside).
func _inside(lp: Vector3) -> float:
	var e := _edge()
	if M.shape == "square":
		return e - maxf(absf(lp.x), absf(lp.z))
	return e - Vector2(lp.x, lp.z).length()


func _floor_tick(dt: float) -> void:
	var playing := phase == "play"
	if playing:
		# Start the next ring (outermost first); sooner when few are left
		var alive := _alive().size()
		if _ring_on < 0 or _rings_left[_ring_on].is_empty():
			for k in range(_outer, 0, -1):
				if _rings_left[k].is_empty():
					continue
				var at: float = _ring_at[k]
				if alive <= 3 and _ring_on > 0 and _rings_left[_ring_on].is_empty():
					at = minf(at, _next_tile + 3.0)
				if _clock >= at:
					_ring_on = k
					_tile_every = (20.0 if k > 1 else 16.0) / _rings_left[k].size()
					_next_tile = _clock
					game.announce("THE EDGE IS GOING!", true)
				break
		if _ring_on > 0 and not _rings_left[_ring_on].is_empty() and _clock >= _next_tile:
			var ti: int = _rings_left[_ring_on].pop_front()
			tiles[ti].state = "warn"
			tiles[ti].t = WARN
			_tint(tiles[ti].node, true)
			var every := _tile_every * (0.5 if alive <= 2 else 0.7 if alive <= 3 else 1.0)
			_next_tile = _clock + every
		# Trampoline net
		if not nets.is_empty() and _clock >= _net_at:
			for nt in nets:
				if nt.state == "up":
					nt.state = "fall"
					if nt == nets[0]:
						game.announce("NET DOWN!", true)
					break
			_net_at = _clock + 0.7
		# Tilt toward the crowd (the pool cover sags, the deck creaks, the trampoline dips)
		var sum := Vector3.ZERO
		var n := 0
		for b in _alive_balls():
			var lp := _local(b.global_position)
			sum += Vector3(lp.x, 0, lp.z)
			n += 1
		var cm := sum / maxf(n, 2.0) / R_MAX
		var max_now := lerpf(2.5, float(M.tilt), clampf(_clock / 55.0, 0.0, 1.0))
		var want_deg := minf(cm.length() * 2.2 * max_now, max_now)
		var want := Basis()
		if cm.length() > 0.01 and want_deg > 0.05:
			want = Basis(Vector3.UP.cross(cm.normalized()).normalized(), deg_to_rad(want_deg))
		arena_basis = Basis(arena_basis.get_rotation_quaternion().slerp(want.get_rotation_quaternion(), clampf(dt * 0.9, 0.0, 1.0)))
		tilt_deg = rad_to_deg(arena_basis.get_rotation_quaternion().get_angle())
		max_tilt_seen = maxf(max_tilt_seen, tilt_deg)
	var xf := _arena_xf()
	for tl in tiles:
		var nd = tl.node
		if tl.state == "gone" or not is_instance_valid(nd):
			continue
		match tl.state:
			"solid":
				nd.global_transform = xf * tl.xf
			"warn":
				tl.t -= dt
				var j := 0.05 if int(_clock * 20.0) % 2 == 0 else -0.05
				nd.global_transform = xf * Transform3D(tl.xf.basis, tl.xf.origin + Vector3(j, 0, -j))
				if tl.t <= 0.0:
					tl.state = "fall"
					tl.t = 0.0
					tl["fall_xf"] = nd.global_transform
					tiles_fallen += 1
					game.fx("poof", nd.global_position, 1.4)
			"fall":
				tl.t += dt
				var drop: float = 0.5 * 14.0 * tl.t * tl.t
				var f: Transform3D = tl.fall_xf
				var out := Vector3(f.origin.x - xf.origin.x, 0, f.origin.z - xf.origin.z).normalized()
				nd.global_transform = Transform3D(Basis(out.cross(Vector3.UP).normalized(), -tl.t * 0.8) * f.basis, f.origin + Vector3.DOWN * drop)
				if drop > 14.0:
					tl.state = "gone"
					game.despawn(nd.eid)
	for nt in nets:
		var nd = nt.node
		if nt.state == "gone" or not is_instance_valid(nd):
			continue
		if nt.state == "fall":
			nt.t += dt
			if nt.t > 1.2:
				nt.state = "gone"
				game.despawn(nd.eid)
				continue
		nd.global_transform = xf * Transform3D(nt.xf.basis, nt.xf.origin + Vector3.DOWN * nt.t * nt.t * 4.0)


func _tint(n, on: bool) -> void:
	if n == null or not is_instance_valid(n):
		return
	n.net_flags = 1 if on else 0
	if n.has_method("_tint"):
		n._tint()


# ------------------------------------------------------------------ hazards (server)

func _sprinkler_tick(dt: float) -> void:
	if sprinkler == null or not is_instance_valid(sprinkler):
		return
	if phase == "play" and not _spr_on and _clock >= (32.0 if Net.lab != "bumper_spr" else 0.0) and not Net.lab in ["bumper_knock", "bumper_pies"]:
		_spr_on = true
		_spr_flip = _clock + 12.0
		game.announce("SPRINKLER!", true)
	var want_h := 0.25 if _spr_on else -0.7
	_spr_h = move_toward(_spr_h, want_h, dt * 0.8)
	if _spr_on:
		if _clock >= _spr_flip:
			_spr_flip = _clock + randf_range(9.0, 14.0)
			_spr_dir = -_spr_dir
			game.announce("REVERSE!")
		var spd := lerpf(1.1, 2.2, clampf((_clock - 32.0) / 40.0, 0.0, 1.0))
		_spr_ang += _spr_dir * spd * dt
		_spr_fx -= dt
		if _spr_fx <= 0.0:
			_spr_fx = 0.35
			var tip := _arena_xf() * (Basis(Vector3.UP, _spr_ang) * Vector3(SPR_R, 0.6, 0))
			game.fx("splash", tip, 0.35)
	sprinkler.global_transform = _arena_xf() * Transform3D(Basis(Vector3.UP, _spr_ang), Vector3(0, _spr_h, 0))


func _junk_tick(dt: float) -> void:
	for j in junk.duplicate():
		if not is_instance_valid(j):
			junk.erase(j)
		elif j.global_position.y < M.y - 6.0:
			junk.erase(j)
			game.despawn(j.eid)
	if phase != "play" or _clock < 17.0 or Net.lab in ["bumper_knock", "bumper_pies"]:
		return
	_junk_t -= dt
	if _junk_t > 0.0 or junk.size() >= 2:
		return
	_junk_t = randf_range(5.5, 9.0)
	var a := randf() * TAU
	var e := _edge()
	var from := Vector3(cos(a), 0, sin(a)) * (e + 1.2) + Vector3(0, 1.0, 0)
	if map_id == "deck":
		from = Vector3(randf_range(-6, 6), 1.0, -e - 1.2)   # out of the sliding door
	var to := Vector3(randf_range(-2.5, 2.5), 0.5, randf_range(-2.5, 2.5))
	var xf := _arena_xf()
	var wp := xf * from
	var dir := (xf.basis * (to - from)).normalized()
	var d: Dictionary
	var kinds := {"pool": ["beachball", "beachball", "tire"], "tramp": ["ball", "tire", "beachball"], "deck": ["grill", "cooler", "tire", "barrel"]}
	match (kinds[map_id] as Array).pick_random():
		"beachball":
			d = {"parts": [{"shape": "sphere", "radius": 0.75, "color": Color(1, 0.9, 0.3)},
				{"shape": "cyl", "radius": 0.76, "height": 0.3, "color": Color(0.95, 0.25, 0.25), "nocol": true}],
				"mass": 7.0, "bounce": 0.7, "name": "BEACH BALL"}
		"ball":
			d = {"shape": "sphere", "radius": 0.45, "mass": 6.0, "bounce": 0.8, "color": Color(0.95, 0.95, 0.95)}
		"tire":
			d = {"shape": "cyl", "radius": 0.45, "height": 0.3, "mass": 22.0, "color": Color(0.1, 0.1, 0.1), "rot": Vector3(90, 0, 0), "name": "TIRE"}
		"grill":
			d = {"size": Vector3(0.8, 1.0, 0.6), "mass": 45.0, "color": Color(0.15, 0.15, 0.17), "name": "GRILL"}
		"cooler":
			d = {"size": Vector3(0.9, 0.55, 0.55), "mass": 30.0, "color": Color(0.2, 0.5, 0.9), "name": "COOLER"}
		_:
			d = {"shape": "cyl", "radius": 0.35, "height": 0.9, "mass": 18.0, "color": Color(0.3, 0.45, 0.7), "rot": Vector3(90, 0, 0), "model": "survival/barrel", "name": "BARREL"}
	d.merge({"fragility": 0.0, "nograb": true, "life": 10.0, "vel": dir * randf_range(7.0, 9.0)})
	var yaw := atan2(dir.x, dir.z)
	var j = game.spawn("prop", Transform3D(Basis(Vector3.UP, yaw), wp), d)
	junk.append(j)
	junk_rolled += 1
	if junk_rolled == 1 or randf() < 0.3:
		game.announce("INCOMING: %s!" % (str(d.get("name", "JUNK")) if str(d.get("name", "")) != "" else "JUNK"))


# ------------------------------------------------------------------ balls

func _give_ball(p, pos: Vector3) -> void:
	_drop_ball(p.peer_id)
	var v = game.spawn("vehicle", Transform3D(Basis(), pos), {"kind": "ball", "color": p.color, "no_exit": true, "plain": true})
	balls[v.eid] = {"pid": p.peer_id, "node": v, "mass": v.mass, "jump_cd": 0.0, "dash_cd": 0.0, "dash_t": 0.0,
		"prev_b": int(game.inputs.get(p.peer_id, {}).get("b", 0)), "yaw": atan2(pos.x - _center().x, pos.z - _center().z)}
	ball_of[p.peer_id] = v
	v.angular_damp = 0.3   # (vehicles default to 1.5, which fights the roll)
	v.enter(p)
	p.eliminated = false


func _drop_ball(pid: int) -> void:
	var v = ball_of.get(pid)
	ball_of.erase(pid)
	if v != null and is_instance_valid(v):
		balls.erase(v.eid)
		_prev_v.erase(v.eid)
		game.despawn(v.eid)


func _alive_balls() -> Array:
	var out: Array = []
	for pid in ball_of:
		var v = ball_of[pid]
		if is_instance_valid(v):
			out.append(v)
	return out


func _alive() -> Array:
	var out: Array = []
	for pid in ball_of:
		if is_instance_valid(ball_of[pid]) and game.players_by_peer.has(pid):
			out.append(pid)
	return out


var _probe: SphereShape3D = null


## Touching anything that isn't another ball, below the middle (a ray alone falls through tile seams).
func _on_ground(v) -> bool:
	if _probe == null:
		_probe = SphereShape3D.new()
		_probe.radius = BALL_R * 0.7
	var q := PhysicsShapeQueryParameters3D.new()
	q.shape = _probe
	q.transform = Transform3D(Basis(), v.global_position + Vector3.DOWN * (BALL_R * 0.3 + 0.15))
	q.exclude = [v.get_rid()]
	for hit in v.get_world_3d().direct_space_state.intersect_shape(q, 4):
		var c = hit.get("collider")
		if c != null and not (c.has_meta("is_vehicle") or c.has_meta("is_player")):
			return true
	return false


## Called by vehicle.gd on the server for every vehicle. Returns true for our balls (handled here).
func vehicle_step(v, dt: float) -> bool:
	var st = balls.get(v.eid)
	if st == null:
		return false
	v.action_cd = 1.0   # vehicle.action() (the cart ram) never fires; Slap is our dash
	var d = v.driver
	v.net_flags = 1 if d != null else 0
	if d == null or not is_instance_valid(d):
		return true
	var inp: Dictionary = game.inputs.get(st.pid, {})
	var m: Vector2 = inp.get("m", Vector2.ZERO)
	var b: int = int(inp.get("b", 0))
	if phase == "countdown":
		m = Vector2.ZERO
		b = 0
	var pressed: int = b & ~int(st.prev_b)
	st.prev_b = b
	st.jump_cd = maxf(st.jump_cd - dt, 0.0)
	st.dash_cd = maxf(st.dash_cd - dt, 0.0)
	st.dash_t = maxf(st.dash_t - dt, 0.0)
	var ground := _on_ground(v)
	var brace := (b & 2) != 0
	st["brace"] = brace
	v.mass = st.mass * (BRACE_MASS if brace else 1.0)
	v.linear_damp = 1.4 if brace and ground else 0.12
	var mv := Vector3(m.x, 0, m.y).limit_length(1.0)
	var vel: Vector3 = v.linear_velocity
	var flat := Vector3(vel.x, 0, vel.z)
	if mv.length() > 0.05:
		var dir := mv.normalized()
		var along := flat.dot(dir)
		var k := ACCEL * (1.0 if ground else AIR) * (0.3 if brace else 1.0)
		if along < 0.0:
			k *= 1.6   # turning around is quick
		var room := clampf((TOP - along) / (TOP * 0.35), 0.0, 1.6)
		v.apply_central_force(dir * mv.length() * k * room * v.mass)
		# a little sideways grip so steering feels responsive (still slidey)
		var side := flat - dir * along
		v.apply_central_force(-side * (1.2 if ground else 0.3) * v.mass)
	if (pressed & 1) and ground and st.jump_cd <= 0.0:
		st.jump_cd = JUMP_CD
		v.linear_velocity = Vector3(vel.x, maxf(vel.y, 0.0) + float(M.jump), vel.z)
		game.fx("poof", v.global_position + Vector3.DOWN * BALL_R, 0.5)
	if (pressed & 4) and st.dash_cd <= 0.0 and not brace:
		var dd := mv.normalized() if mv.length() > 0.2 else (flat.normalized() if flat.length() > 1.0 else Vector3(sin(st.yaw), 0, cos(st.yaw)) * -1.0)
		st.dash_cd = DASH_CD
		st.dash_t = DASH_T
		v.linear_velocity += dd * DASH + Vector3.UP * (0.8 if ground else 0.0)
		dashes[st.pid] = dashes.get(st.pid, 0) + 1
		game.fx("poof", v.global_position - dd * 0.9, 0.8)
	flat = Vector3(v.linear_velocity.x, 0, v.linear_velocity.z)
	var cap := MAX_SPEED
	if float(st.get("soak_t", 0.0)) > 0.0:
		st.soak_t -= dt
		cap = float(st.soak_cap)
	if flat.length() > cap:
		var f2 := flat.normalized() * cap
		v.linear_velocity = Vector3(f2.x, v.linear_velocity.y, f2.z)
	if flat.length() > 0.8:
		st.yaw = lerp_angle(st.yaw, atan2(-flat.x, -flat.z), clampf(dt * 6.0, 0.0, 1.0))
	elif mv.length() > 0.2:
		st.yaw = lerp_angle(st.yaw, atan2(-mv.x, -mv.z), clampf(dt * 6.0, 0.0, 1.0))
	var bob := sin(_bt * 9.0 + st.pid) * 0.03 if ground else 0.0
	d.global_transform = Transform3D(Basis(Vector3.UP, st.yaw), v.global_position + Vector3.UP * (SEAT_H - (0.12 if brace else 0.0) + bob))
	return true


## Ball-on-ball: make hits punchy. Uses last tick's velocities (before the physics resolved the contact).
func _contacts_tick() -> void:
	var list := _alive_balls()
	for i in list.size():
		for j in range(i + 1, list.size()):
			var a = list[i]
			var b = list[j]
			var dpos: Vector3 = b.global_position - a.global_position
			var dist := dpos.length()
			if dist > BALL_R * 2.0 + 0.15 or dist < 0.01:
				continue
			var key := "%d:%d" % [mini(a.eid, b.eid), maxi(a.eid, b.eid)]
			if _clock < float(_pair_cd.get(key, -1.0)):
				continue
			var n := dpos / dist
			var va: Vector3 = _prev_v.get(a.eid, a.linear_velocity)
			var vb: Vector3 = _prev_v.get(b.eid, b.linear_velocity)
			var rel := (va - vb).dot(n)
			if rel < 1.2:
				continue
			_pair_cd[key] = _clock + 0.3
			var sa = balls.get(a.eid)
			var sb = balls.get(b.eid)
			if sa == null or sb == null:
				continue
			var ca := maxf(va.dot(n), 0.0)
			var cb := maxf(-vb.dot(n), 0.0)
			_punch(a, sa, b, sb, n, rel, ca, cb)


func _punch(a, sa: Dictionary, b, sb: Dictionary, n: Vector3, rel: float, ca: float, cb: float) -> void:
	var flat_n := Vector3(n.x, 0, n.z).normalized() if Vector3(n.x, 0, n.z).length() > 0.1 else n
	var head_on := minf(ca, cb) > 0.4 * maxf(ca, cb)
	var att = a if ca >= cb else b
	var vic = b if ca >= cb else a
	var s_att: Dictionary = sa if ca >= cb else sb
	var s_vic: Dictionary = sb if ca >= cb else sa
	var away := flat_n if att == a else -flat_n   # from attacker to victim
	var kv := PUNCH
	var ka := RECOIL
	if head_on:
		kv = PUNCH * 0.7
		ka = PUNCH * 0.7
	if float(s_att.dash_t) > 0.0:
		kv *= DASH_HIT
		ka *= 0.5
	if s_vic.get("brace", false):
		kv *= BRACED
		ka *= 1.6
	if s_att.get("brace", false):
		ka *= BRACED
	var dv_v := rel * kv
	var dv_a := rel * ka
	vic.linear_velocity += away * dv_v + Vector3.UP * minf(dv_v * 0.22, 2.5)
	if s_vic.get("brace", false):
		# planted: for a moment it can't be knocked faster than this (the physics hit included)
		s_vic["soak_t"] = 0.15
		s_vic["soak_cap"] = dv_v + 1.5
		var lv: Vector3 = vic.linear_velocity
		var fl := Vector3(lv.x, 0, lv.z).limit_length(dv_v + 1.5)
		vic.linear_velocity = Vector3(fl.x, lv.y, fl.z)
	att.linear_velocity += -away * dv_a + Vector3.UP * minf(dv_a * 0.15, 1.5)
	last_hit[s_vic.pid] = [s_att.pid, _clock, "ball"]
	if head_on:
		last_hit[s_att.pid] = [s_vic.pid, _clock, "ball"]
	var mid: Vector3 = (a.global_position + b.global_position) * 0.5
	game.fx("poof", mid, clampf(rel / 6.0, 0.4, 1.6))
	if Net.lab == "bumper_knock":
		_lab["_last_rel"] = rel


# ------------------------------------------------------------------ the round (server)

func level_key() -> String:
	return LevelSeed.level_key(PREFIX, level_seed)


func server_start() -> void:
	if Net.lab == "bumper_procgen":
		_lab_procgen()   # (reports and quits; the match below never gets going)
	var fixed := ""
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--bumper-map=") and MAPS.has(a.get_slice("=", 1)):
			fixed = a.get_slice("=", 1)
	if Net.lab in ["bumper_pool", "bumper_tramp", "bumper_deck"]:
		fixed = Net.lab.trim_prefix("bumper_")
	stage_order = MAP_IDS.duplicate()
	stage_order.shuffle()
	if fixed != "":
		stage_order = [fixed, fixed, fixed]
	sprinkler = null
	if Net.lab == "smoke":
		_spawn_bots()
	_spawn_my_bots()
	_begin_match()


func _spawn_my_bots() -> void:
	var n := 0
	if Net.lab in ["bumper_pool", "bumper_tramp", "bumper_deck"]:
		n = 7
	elif Net.lab == "bumper_stages":
		n = 3
	elif Net.lab == "bumper_overtime":
		n = 2
	elif Net.lab == "bumper_big":
		n = 15   # 16 players: the lobby cap
	elif Net.lab in ["bumper_knock", "bumper_pies"]:
		n = 1
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--bumper-bots="):
			n = clampi(int(a.get_slice("=", 1)), 0, BOT_NAMES.size())
	for k in n:
		var pid := 920 + k
		var d := spawn_data(pid)
		d.merge({"peer": pid, "name": BOT_NAMES[k], "color": Color.from_hsv(fmod(k * 0.13 + 0.05, 1.0), 0.65, 0.95)})
		game.spawn("player", spawn_point(pid, k + 1), d)
		my_bots.append(pid)


func _begin_match() -> void:
	if Net.short_rounds:
		round_time = minf(round_time, 12.0)
	if Net.lab in ["bumper_knock", "bumper_pies"]:
		round_time = 999.0
	if Net.lab == "bumper_stages":
		round_time = 20.0
	if Net.lab == "bumper_overtime":
		round_time = 8.0   # three balls sit still: the buzzer goes with all three on, nobody ahead
	_next_round()


## Each round on the next arena of the shuffled order (set before round_mode seats everyone on it).
func _next_round() -> void:
	_set_map(stage_order[mini(round_n, stage_order.size() - 1)])
	stages_played.append(map_id)
	super._next_round()


func round_banner() -> String:
	var b := "ROUND %d  ·  %s" % [round_n, M.name]
	_banners.append(b)
	return b


func on_player_spawned(p) -> void:
	if phase == "countdown" and round_n > 0:
		var pos := round_spawn(p.peer_id, players().size())
		respawn(p, pos)
		_give_ball(p, pos)
	elif round_n > 0:
		_to_lawn(p)


func round_spawn(_pid: int, i: int) -> Vector3:
	var n := maxf(everyone().size(), 2.0)
	var r := clampf(2.5 + n * 0.55, 4.0, RINGS[_outer] - 1.6)
	var a := TAU * i / n + PI * 0.5
	return _arena_xf() * Vector3(cos(a) * r, BALL_R + 0.25, sin(a) * r)


func setup_round(_n: int) -> void:
	_clock = 0.0
	out_order.clear()
	last_hit.clear()
	_pair_cd.clear()
	_outer = 3 if everyone().size() >= 5 else 2
	_build_floor()
	if sprinkler != null and is_instance_valid(sprinkler):
		game.despawn(sprinkler.eid)   # a new arena every round: a fresh sprinkler in its middle
	sprinkler = game.spawn("kinematic", _arena_xf() * Transform3D(Basis(), Vector3(0, -0.7, 0)), {"parts": [
		{"size": Vector3(SPR_R * 2.0, 0.3, 0.3), "color": Color(0.95, 0.85, 0.2)},
		{"shape": "cyl", "radius": 0.35, "height": 0.5, "color": Color(0.2, 0.6, 0.3), "nocol": true},
		{"shape": "sphere", "radius": 0.22, "offset": Vector3(SPR_R, 0, 0), "color": Color(0.2, 0.6, 0.3)},
		{"shape": "sphere", "radius": 0.22, "offset": Vector3(-SPR_R, 0, 0), "color": Color(0.2, 0.6, 0.3)}], "friction": 0.2})
	_spr_on = false
	_spr_h = -0.7
	_spr_ang = randf() * TAU
	for j in junk:
		if is_instance_valid(j):
			game.despawn(j.eid)
	junk.clear()
	_junk_t = 3.0
	for id in _all_pies:
		var pe = game.entities.get(id)
		if pe != null and is_instance_valid(pe):
			game.despawn(id)
	_all_pies.clear()
	_tables.clear()
	_piles.clear()
	for i in 4:
		var a := (i + 0.5) * TAU / 4.0
		_tables.append(M.c + Vector3(cos(a), 0, sin(a)) * (R_MAX + 4.0) + Vector3(0, 1.0, 0))
		_piles.append([])
	for pid in ball_of.keys():
		_drop_ball(pid)   # (benched players don't keep last round's ball)
	var i := 0
	for pid in everyone():
		var p = game.players_by_peer.get(pid)
		if p != null and is_instance_valid(p):
			_give_ball(p, round_spawn(pid, i))
			i += 1
	_pies_left_over = 0
	for e in game.entities.values():
		if is_instance_valid(e) and e.has_meta("bumper_pie"):
			_pies_left_over += 1
	_lab_setup()


func server_tick(dt: float) -> void:
	_bt += dt
	_bots_tick(dt)
	super.server_tick(dt)
	if phase == "play":
		_clock += dt
	_floor_tick(dt)
	_sprinkler_tick(dt)
	_junk_tick(dt)
	_contacts_tick()
	_outs_tick()
	_pies_tick(dt)
	_record_v()
	_lab_tick(dt)


func _record_v() -> void:
	for v in _alive_balls():
		_prev_v[v.eid] = v.linear_velocity


func round_tick(_dt: float) -> void:
	var alive := _alive()
	var n := everyone().size()
	if n >= 2 and alive.size() <= 1 and not Net.lab in ["bumper_knock", "bumper_pies"]:
		end_round(alive)
	elif n == 1 and alive.is_empty():
		end_round([])


## Fell off (below the floor plane) -> out, onto the lawn with the pie throwers.
func _outs_tick() -> void:
	var outs: Array = []
	for pid in ball_of.keys():
		var v = ball_of[pid]
		if not is_instance_valid(v):
			ball_of.erase(pid)
			continue
		var lp := _local(v.global_position)
		# out = sunk below the floor plane, or past the edge and not up in the air
		var past := _inside(lp) < -0.3 and lp.y < BALL_R * 0.6
		if lp.y > -0.35 and not past and v.global_position.y > kill_y + 2.0:
			continue
		outs.append([pid, lp.y + _inside(lp), v.global_position])
	if outs.is_empty():
		return
	if phase == "countdown":
		# (rolled off before GO, e.g. a seat on a tile that shifted: back on, nobody's out yet; review 3.14 S4)
		var i := 0
		for o in outs:
			var p = game.players_by_peer.get(int(o[0]))
			if p != null and is_instance_valid(p):
				var at := round_spawn(int(o[0]), everyone().find(int(o[0])) if everyone().has(int(o[0])) else i)
				respawn(p, at)
				_give_ball(p, at)
				_respawned_in_countdown += 1
			i += 1
		return
	# The last ones on all went off in the same moment: whoever hung on best still wins it (and isn't
	# counted as rolling off by themself: review 3.14 S2).
	var survivor := -1
	if phase == "play" and everyone().size() >= 2 and outs.size() >= _alive().size() and not Net.lab in ["bumper_knock", "bumper_pies"]:
		var best := -1e9
		for o in outs:
			if float(o[1]) > best:
				best = o[1]
				survivor = o[0]
	for o in outs:
		var pid: int = o[0]
		var p = game.players_by_peer.get(pid)
		_knocked_out(pid, o[2], pid != survivor)
		if p != null and is_instance_valid(p):
			_to_lawn(p)
	if survivor >= 0:
		game.announce("%s HUNG ON!" % pname_of(survivor).to_upper(), true)
		end_round([survivor])


func _knocked_out(pid: int, where: Vector3, counted := true) -> void:
	_drop_ball(pid)
	game.fx("splash" if map_id == "pool" else "poof", where, 1.6)
	if phase != "play" or not counted:
		return
	out_order.append(pid)
	var hit: Array = last_hit.get(pid, [0, -100.0, ""])
	if _clock - float(hit[1]) < 4.0 and int(hit[0]) != pid and int(hit[0]) != 0:
		var who: int = hit[0]
		if str(hit[2]) == "pie":
			bump(assists, who)
		else:
			bump(knockoffs, who)
			add_points(who, 1.0)
	else:
		bump(self_falls, pid)
	var left := _alive().size()
	game.announce("%s: OFF%s" % [pname_of(pid).to_upper(), ("  ·  %d LEFT" % left) if left > 1 else ""], left <= 2)


func _to_lawn(p) -> void:
	var a := randf() * TAU
	respawn(p, M.c + Vector3(cos(a), 0, sin(a)) * (R_MAX + 5.0) + Vector3(0, 1.2, 0))
	p.eliminated = true


func on_player_fell(p) -> void:
	if ball_of.has(p.peer_id):
		return   # _outs_tick handles riders
	_to_lawn(p)


## The buzzer with 2+ on and tied on knock-offs: the whole floor goes. Every ring still up starts dropping
## within OT_FLOOR s and the centre disc OT_DISC s after the buzzer, so somebody is left (the same-moment
## rule picks whoever hung on best). Well inside the machine's 20 s.
func overtime_begin(_tied: Array) -> bool:
	_ot_rounds += 1
	for k in _rings_left.size():
		_rings_left[k] = []
	for tl in tiles:
		if tl.state == "solid":
			tl.state = "warn"
			tl.t = OT_DISC if int(tl.ring) == 0 else WARN + randf() * OT_FLOOR
			_tint(tl.node, true)
	for nt in nets:
		if nt.state == "up":
			nt.state = "fall"
	game.announce("THE FLOOR IS GOING!", true)
	return true


func overtime_center() -> Vector3:
	return _center()


## Benched players (joined mid-round / not in the sudden-death round) wait on the lawn with the pie throwers.
func bench_spot(_p):
	var a := randf() * TAU
	return M.c + Vector3(cos(a), 0, sin(a)) * (R_MAX + 5.0) + Vector3(0, 1.2, 0)


func timeout_winners() -> Array:
	var alive := _alive()
	if alive.size() <= 1:
		return alive
	var best := -1.0
	for pid in alive:
		best = maxf(best, float(round_points.get(pid, 0.0)))
	var out: Array = []
	for pid in alive:
		if float(round_points.get(pid, 0.0)) == best:
			out.append(pid)
	return out


# ------------------------------------------------------------------ pies (knocked-out players)

func _pies_tick(dt: float) -> void:
	_pie_t -= dt
	if _pie_t > 0.0 or _tables.is_empty():
		return
	_pie_t = 2.0
	if out_order.is_empty() and Net.lab != "bumper_pies":
		return
	for i in _tables.size():
		var live: Array = []
		for id in _piles[i]:
			var e = game.entities.get(id)
			if e != null and is_instance_valid(e) and e.global_position.distance_to(_tables[i]) < 2.5:
				live.append(id)
		_piles[i] = live
		while _piles[i].size() < 3:
			var pie = game.spawn("prop", _tables[i] + Vector3(randf_range(-0.5, 0.5), 0.1 + _piles[i].size() * 0.12, randf_range(-0.2, 0.2)), PIE)
			_piles[i].append(pie.eid)
			_all_pies.append(pie.eid)
			pie.set_meta("bumper_pie", true)


func on_splat(prop, body) -> void:
	count_pie_hit(prop, body)
	if not body.has_meta("is_vehicle"):
		return
	var st = balls.get(body.eid)
	if st == null:
		return
	var v: Vector3 = prop.last_v
	var flat := Vector3(v.x, 0, v.z)
	if flat.length() < 0.5:
		flat = body.global_position - prop.global_position
		flat.y = 0
	body.linear_velocity += flat.normalized() * 4.5 + Vector3.UP * 1.0   # on top of the prop's own shove
	var who: int = prop.get_meta("last_toucher", 0)
	if who != 0 and who != st.pid:
		last_hit[st.pid] = [who, _clock, "pie"]
		bump(pie_ball_hits, who)


# ------------------------------------------------------------------ HUD, prompts, results

## No extra HUD lines (the banner names the arena; the OFF calls count who's left).
func round_lines() -> Array:
	return []


func drive_prompt_for(_p) -> String:
	return "{jump} hop    {slap} dash    {grab} brace"


func prompt_for(p) -> String:
	if p.eliminated:
		return ""
	return ""


func extra_results() -> Array:
	var names: Array = stages_played.map(func(id): return MAPS[id].name)
	var lines: Array = [("Arenas: %s" if names.size() > 1 else "Arena: %s") % ", ".join(PackedStringArray(names))]
	lines.append(LevelSeed.label(level_seed, "Floors", "Classic floors"))
	award(lines, knockoffs, "Sumo champion: %s (%d knock-offs)")
	award(lines, assists, "Heckler of the year: %s (%d pie knock-offs)")
	award(lines, pie_ball_hits, "Pie artillery: %s (%d balls hit)")
	award(lines, self_falls, "Rolled off by themself: %s (%d)", "shame")
	return lines


# ------------------------------------------------------------------ bots

func bot_input(pid: int, t: float) -> Dictionary:
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p):
		return {}
	var v = ball_of.get(pid)
	if v == null or not is_instance_valid(v):
		return _bot_spectator(p, t)
	var me: Vector3 = v.global_position
	var lp := _local(me)
	var inside := _inside(lp)
	var target = null
	var bd := 1e9
	for o in _alive_balls():
		if o == v:
			continue
		var d: float = o.global_position.distance_to(me)
		if d < bd:
			bd = d
			target = o
	var want := Vector3.ZERO
	if target != null:
		want = target.global_position - me
		# aim a bit behind them (relative to the center) to push them outward
		var tc: Vector3 = target.global_position - _center()
		want += Vector3(tc.x, 0, tc.z).normalized() * 0.6
	var to_c := _center() - me
	to_c.y = 0
	var danger := clampf((2.2 - inside) / 2.2, 0.0, 1.0)
	var dirv := Vector3(want.x, 0, want.z).normalized() * (1.0 - danger) + to_c.normalized() * danger * 1.6
	# wander a bit so they don't all clump
	dirv += Vector3(sin(t * 0.7 + pid), 0, cos(t * 0.9 + pid * 1.3)) * 0.25
	var m := Vector2(dirv.x, dirv.z).limit_length(1.0)
	var b := 0
	var r := fmod(t * 1.37 + pid * 0.31, 1.0)
	if target != null and bd < 3.4 and danger < 0.5 and r < 0.12:
		b |= 4
	if danger > 0.6 and r > 0.8:
		b |= 2   # brace at the edge
	# hop the sprinkler
	if _spr_on and sprinkler != null and is_instance_valid(sprinkler):
		var rr := Vector2(lp.x, lp.z).length()
		if rr < SPR_R + 0.6:
			var my_a := atan2(-lp.z, lp.x)
			var diff := wrapf(my_a - _spr_ang * 1.0, -PI, PI)
			var ahead := absf(wrapf(diff, -PI * 0.5, PI * 0.5))
			if ahead < 0.45:
				b |= 1
	if fmod(t + pid * 0.7, 6.0) < 0.05:
		b |= 1
	return {"m": m, "r": m, "a": Vector3(m.x, 0, m.y), "b": b}


func _bot_spectator(p, t: float) -> Dictionary:
	if _tables.is_empty():
		return {}
	var holding = p.grab_target if is_instance_valid(p.grab_target) else null
	if holding == null:
		var best: Vector3 = _tables[0]
		for tp in _tables:
			if tp.distance_to(p.global_position) < best.distance_to(p.global_position):
				best = tp
		var to: Vector3 = best - p.global_position
		var m := Vector2(to.x, to.z).limit_length(1.0)
		return {"m": m, "r": m, "a": Vector3(m.x, 0, m.y), "b": 2 if Vector2(to.x, to.z).length() < 1.6 and fmod(t, 1.0) < 0.6 else 0}
	var balls_now := _alive_balls()
	if balls_now.is_empty():
		return {"b": 2}
	var tgt: Vector3 = balls_now[p.peer_id % balls_now.size()].global_position
	var to2: Vector3 = tgt - p.global_position
	var aim := Vector3(to2.x, 0, to2.z).normalized() + Vector3.UP * 0.35
	var b := 2 | (4 if fmod(t + p.peer_id, 1.5) < 0.1 else 0)
	return {"m": Vector2.ZERO, "r": Vector2.ZERO, "a": aim.normalized(), "b": b}


func _bots_tick(_dt: float) -> void:
	for pid in my_bots:
		if Net.lab in ["bumper_knock", "bumper_pies"]:
			continue
		game.inputs[pid] = bot_input(pid, _bt) if Net.lab != "bumper_overtime" else {"m": Vector2.ZERO, "b": 0}
	if Net.lab in ["bumper_pool", "bumper_tramp", "bumper_deck", "bumper_stages", "bumper_big"]:
		game.inputs[1] = bot_input(1, _bt)
	elif Net.lab == "bumper_overtime":
		game.inputs[1] = {"m": Vector2.ZERO, "b": 0}


# ------------------------------------------------------------------ labs

func _lab_setup() -> void:
	if not Net.lab in ["bumper_knock", "bumper_pies"]:
		return
	_lab = {"step": 0, "t": 0.0}
	lab_m = {}


func _place(v, local: Vector3) -> void:
	v.global_transform = Transform3D(Basis(), _arena_xf() * local)
	v.linear_velocity = Vector3.ZERO
	v.angular_velocity = Vector3.ZERO
	_prev_v[v.eid] = Vector3.ZERO


func _hspeed(v) -> float:
	return Vector2(v.linear_velocity.x, v.linear_velocity.z).length()


func _lab_tick(dt: float) -> void:
	if _lab_done:
		return
	if Net.lab == "bumper_stages":
		if phase == "done" or (phase == "post" and _phase_t <= dt and _match_decided()):
			_lab_done = true
			lab_m = {"order": stage_order, "played": stages_played, "rounds": round_n, "banners": _banners}
			var seen := {}
			for k in stages_played.size():
				var id: String = stages_played[k]
				if seen.has(id):
					lab_m["FAIL"] = "%s played twice" % id
				seen[id] = true
				if k >= _banners.size() or not str(_banners[k]).contains(MAPS[id].name):
					lab_m["FAIL"] = "round %d banner doesn't name %s" % [k + 1, MAPS[id].name]
			var srt := stage_order.duplicate()
			srt.sort()
			var want := MAP_IDS.duplicate()
			want.sort()
			if srt != want:
				lab_m["FAIL"] = "the order isn't the three arenas"
			if stages_played.size() != round_n:
				lab_m["FAIL"] = "rounds and arenas don't match"
			if round_n < 2:
				lab_m["FAIL"] = "the match ended after one round"
			lab_report()
		elif _bt > 300.0:
			_lab_done = true
			print("LAB %s FAIL: the match never ended" % Net.lab)
			game.get_tree().quit()
		return
	if Net.lab == "bumper_overtime":
		if phase == "post":
			_lab_done = true
			lab_m = {"winners": _last_winners.size(), "overtimes": _ot_rounds, "ended_in_overtime": _ended_in_ot,
				"overtime_s": snappedf(_ot_len, 0.1), "self_falls": _sum(self_falls),
				"tiles_fell": tiles_fallen}
			var w: int = _last_winners[0] if not _last_winners.is_empty() else 0
			lab_m["winner_self_falls"] = int(self_falls.get(w, 0))
			if _ot_rounds < 1 or not _ended_in_ot or _last_winners.size() != 1 or _ot_len >= OVERTIME_MAX - 0.5:
				lab_m["FAIL"] = "a buzzer with three on didn't end in overtime with one winner (before the 20 s cap)"
			elif int(lab_m.winner_self_falls) != 0:
				lab_m["FAIL"] = "the winner was shamed for rolling off"
			lab_report()
		elif _bt > 120.0:
			_lab_done = true
			print("LAB %s FAIL: the round never ended" % Net.lab)
			game.get_tree().quit()
		return
	if Net.lab in ["bumper_pool", "bumper_tramp", "bumper_deck", "bumper_big"]:
		if phase == "countdown" and _pies_left_over > 0:
			_lab["pies_left"] = int(_lab.get("pies_left", 0)) + _pies_left_over
			_pies_left_over = 0
		if phase == "done" or (phase == "post" and _phase_t <= dt and _match_decided() and not _wants_tie_round()):
			_lab_done = true
			var w := match_winners()
			lab_m = {"map": map_id, "rounds": round_n, "winners": w.size(), "round_winners": _stats_round_winners,
				"knockoffs": _sum(knockoffs), "self_falls": _sum(self_falls), "dashes": _sum(dashes), "tiles_fell": tiles_fallen,
				"junk": junk_rolled, "max_tilt": max_tilt_seen, "sprinkler": _spr_on, "t": _bt, "results_chars": results_text().length()}
			lab_m["players"] = players().size()
			lab_m["overtimes"] = _ot_rounds
			lab_m["pies_left_at_round_start"] = int(_lab.get("pies_left", 0))
			if w.size() != 1:
				lab_m["FAIL"] = "the match should end with one winner"
			elif _sum(knockoffs) == 0:
				lab_m["FAIL"] = "nobody knocked anybody off"
			elif int(lab_m.pies_left_at_round_start) != 0:
				lab_m["FAIL"] = "last round's pies were still around"
			lab_report()
		elif _bt > 400.0:
			_lab_done = true
			print("LAB %s FAIL: the match never ended" % Net.lab)
			game.get_tree().quit()
		return
	if phase != "play" or _lab.is_empty():
		return
	var host = ball_of.get(1)
	var dummy = ball_of.get(920)
	if Net.lab == "bumper_knock":
		_lab_knock(dt, host, dummy)
	elif Net.lab == "bumper_pies":
		_lab_pies(dt, dummy)


## Host rolls into a still ball: plain roll, dash, dash into a braced ball, and a head-on dash.
## Each number is how far the hit ball goes in the half second after the hit (m).
func _lab_knock(dt: float, host, dummy) -> void:
	if host == null or dummy == null or not is_instance_valid(host) or not is_instance_valid(dummy):
		lab_m["FAIL"] = "missing balls"
		lab_report()
		return
	var tries := ["plain", "dash", "braced", "headon"]
	var step: int = _lab.step
	if step >= tries.size():
		var plain: float = lab_m.plain
		var dash: float = lab_m.dash
		var braced: float = lab_m.braced
		if dash < 3.5:
			lab_m["FAIL"] = "dash hit too weak"
		elif dash < plain * 1.25:
			lab_m["FAIL"] = "dash isn't stronger than a plain bump"
		elif braced > dash * 0.6:
			lab_m["FAIL"] = "bracing doesn't help"
		lab_report()
		return
	var kind: String = tries[step]
	_lab.t += dt
	if _lab.t < 0.05:
		_place(host, Vector3(-5.5, BALL_R + 0.05, 0))
		_place(dummy, Vector3(0.5 if kind != "headon" else 4.5, BALL_R + 0.05, 0))
		_lab["max"] = 0.0
		_lab["hit_at"] = -1.0
		_lab["dashed"] = false
		balls[host.eid].dash_cd = 0.0
		balls[dummy.eid].dash_cd = 0.0
		return
	var hb := 0
	var hm := Vector2(1, 0)
	if kind != "plain" and not _lab.dashed and dummy.global_position.distance_to(host.global_position) < 3.2:
		hb = 4
		_lab.dashed = true
	game.inputs[1] = {"m": hm, "b": hb}
	var db := 2 if kind == "braced" else 0
	game.inputs[920] = {"m": Vector2(-1, 0) if kind == "headon" else Vector2.ZERO, "b": db}
	if _lab.hit_at < 0.0 and dummy.global_position.distance_to(host.global_position) < BALL_R * 2.0 + 0.1:
		_lab.hit_at = _lab.t
		lab_m["%s_closing" % kind] = host.linear_velocity.length()
		_lab["from"] = dummy.global_position if kind != "headon" else host.global_position
	if _lab.hit_at >= 0.0:
		if _lab.t - _lab.hit_at > 0.5:
			# how far the hit ball travelled in the half second after the hit (head-on: the host)
			var moved: Vector3 = (dummy.global_position if kind != "headon" else host.global_position) - _lab.from
			lab_m[kind] = Vector2(moved.x, moved.z).length()
			_lab.step += 1
			_lab.t = 0.0
	elif _lab.t > 4.0:
		lab_m[kind] = 0.0
		_lab.step += 1
		_lab.t = 0.0


## A pie thrown by the (knocked-out) host hits a still ball: it should shove it, and count as a hit.
func _lab_pies(dt: float, dummy) -> void:
	if dummy == null or not is_instance_valid(dummy):
		lab_m["FAIL"] = "no ball"
		lab_report()
		return
	_lab.t += dt
	var host = game.players_by_peer.get(1)
	if _lab.step == 0:
		if ball_of.has(1):
			_drop_ball(1)
			_to_lawn(host)
		_place(dummy, Vector3(0, BALL_R + 0.05, 0))
		var from := _arena_xf() * Vector3(-4.0, BALL_R + 0.6, 0)
		var aim: Vector3 = (dummy.global_position - from).normalized()
		var pie = game.spawn("prop", from, PIE.merged({"vel": aim * 13.0}))
		pie.set_meta("last_toucher", 1)
		_lab.step = 1
		_lab.t = 0.0
		_lab["max"] = 0.0
		return
	game.inputs[920] = {}
	_lab.max = maxf(_lab.max, _hspeed(dummy))
	if _lab.t > 1.2:
		lab_m = {"ball_speed": _lab.max, "credited": int(pie_ball_hits.get(1, 0)), "lawn_pies": _count_pies()}
		if _lab.max < 4.0:
			lab_m["FAIL"] = "a pie barely moves a ball"
		elif int(pie_ball_hits.get(1, 0)) != 1:
			lab_m["FAIL"] = "the pie hit wasn't credited"
		lab_report()


func _count_pies() -> int:
	var n := 0
	for pile in _piles:
		n += pile.size()
	return n


func _sum(d: Dictionary) -> int:
	var s := 0
	for k in d:
		s += int(d[k])
	return s


# ------------------------------------------------------------------ seeded floors (server; pure data first)
# A round's variant is data from (seed, arena, round, seats, rings): which layout tiles are missing, the bumps on
# the ring seams and the crumble order of each ring. _variant() generates, _check() validates (reroll up to
# VARIANT_TRIES, then the classic floor). The lab bumper_procgen runs both on 200 seeds without building anything.

## This round's floor variant ({} = the classic floor).
func _round_variant(lay: Array) -> Dictionary:
	if level_seed <= 0:
		return {}
	return _variant(level_seed, map_id, round_n, maxi(everyone().size(), 2), _outer, lay).v


## {"v": variant ({} = fell back to classic), "tries", "fallback", "why" (the last rejection)}.
func _variant(s: int, map: String, rnd: int, n: int, outer: int, lay: Array) -> Dictionary:
	var mp: Dictionary = MAPS[map]
	var feet := _feet(mp, lay)
	var seats := _seats(n, outer)
	var why := ""
	for attempt in VARIANT_TRIES:
		var r := Seeded.new(s, ["bumper", map, rnd, n, outer, attempt])
		var v := _gen(r, mp, feet, seats, n, outer)
		why = _check(v, feet, seats, n, outer)
		if why == "":
			v["parts"] = _bump_parts(v, map, lay)
			return {"v": v, "tries": attempt + 1, "fallback": false, "why": ""}
	return {"v": {}, "tries": VARIANT_TRIES, "fallback": true, "why": why}


## Where the seats are (round_spawn() in the arena's frame, x / z).
static func _seats(n: int, outer: int) -> Array:
	var r := clampf(2.5 + n * 0.55, 4.0, RINGS[outer] - 1.6)
	var out: Array = []
	for i in n:
		var a := TAU * i / n + PI * 0.5
		out.append(Vector2(cos(a) * r, sin(a) * r))
	return out


## Each layout tile as floor-plan data: {"ring", "o" (x, z), "kind": disc / sector / rect, ..., "area"}.
func _feet(mp: Dictionary, lay: Array) -> Array:
	var out: Array = []
	for t in lay:
		var k: int = t[0]
		var o3: Vector3 = (t[1] as Transform3D).origin
		var o := Vector2(o3.x, o3.z)
		var f := {"ring": k, "o": o}
		if mp.shape == "round" and k == 0:
			f.merge({"kind": "disc", "r1": RINGS[0], "area": PI * RINGS[0] * RINGS[0]})
		elif mp.shape == "round":
			var segs: int = SEGS[k - 1]
			var ang := atan2(o.y, o.x)
			var r0: float = RINGS[k - 1]
			var r1: float = RINGS[k]
			f.merge({"kind": "sector", "r0": r0, "r1": r1, "a0": ang - PI / segs, "a1": ang + PI / segs,
				"area": PI * (r1 * r1 - r0 * r0) / segs})
		else:
			var sz: Vector3 = t[2][0].size
			f.merge({"kind": "rect", "rect": Rect2(o - Vector2(sz.x, sz.z) * 0.5, Vector2(sz.x, sz.z)), "area": sz.x * sz.z})
		out.append(f)
	return out


## Distance from a floor-plan point to a tile (0 inside it).
static func _foot_dist(f: Dictionary, p: Vector2) -> float:
	match str(f.kind):
		"disc":
			return maxf(p.length() - float(f.r1), 0.0)
		"rect":
			var rc: Rect2 = f.rect
			return Vector2(maxf(maxf(rc.position.x - p.x, p.x - rc.end.x), 0.0), maxf(maxf(rc.position.y - p.y, p.y - rc.end.y), 0.0)).length()
	var rr := p.length()
	var a0: float = f.a0
	var a1: float = f.a1
	if wrapf(atan2(p.y, p.x) - a0, 0.0, TAU) <= a1 - a0:
		return maxf(maxf(float(f.r0) - rr, rr - float(f.r1)), 0.0)
	var best := 1e9
	for e in [a0, a1]:
		var d := Vector2(cos(e), sin(e))
		best = minf(best, p.distance_to(d * clampf(p.dot(d), float(f.r0), float(f.r1))))
	return best


static func _bump_dist(b: Dictionary, p: Vector2) -> float:
	if str(b.kind) == "noodle":
		var tn: Vector2 = b.tan
		var a: Vector2 = b.p - tn * 0.9
		var ab: Vector2 = tn * 1.8
		var t := clampf((p - a).dot(ab) / ab.length_squared(), 0.0, 1.0)
		return p.distance_to(a + ab * t) - 0.18
	return p.distance_to(b.p) - 0.3


static func _area(feet: Array, holes: Array) -> float:
	var a := 0.0
	for li in feet.size():
		if not holes.has(li):
			a += float(feet[li].area)
	return a


## The largest d (a divisor of the seat count, 2..MAX_ORBIT) for which ring k's tiles map onto each other under
## a 1/d turn: {"d", "next": layout index -> the tile one 1/d turn on}. d = 1 (nothing seeded there) if none.
static func _ring_sym(feet: Array, k: int, n: int) -> Dictionary:
	var ids := _ring_ids(feet, k)
	for d in range(mini(n, MAX_ORBIT), 1, -1):
		if n % d != 0:
			continue
		var nxt := {}
		for li in ids:
			var q: Vector2 = Seeded.rotate_n(feet[li].o as Vector2, 1, d)
			for lj in ids:
				if (feet[lj].o as Vector2).distance_to(q) < 0.05:
					nxt[li] = lj
					break
			if not nxt.has(li):
				break
		if nxt.size() == ids.size():
			return {"d": d, "next": nxt}
	return {"d": 1, "next": {}}


static func _ring_ids(feet: Array, k: int) -> Array:
	var ids: Array = []
	for li in feet.size():
		if int(feet[li].ring) == k:
			ids.append(li)
	return ids


static func _orbit(li: int, sym: Dictionary) -> Array:
	var out: Array = [li]
	for _j in int(sym.d) - 1:
		out.append(sym.next[out[-1]])
	return out


func _gen(r, mp: Dictionary, feet: Array, seats: Array, n: int, outer: int) -> Dictionary:
	var syms := {}
	for k in range(1, outer + 1):
		syms[k] = _ring_sym(feet, k, n)
	var full := _area(feet, [])
	# Holes: whole orbits of tiles, outer rings more often; none near a seat, 80 % of the floor stays
	var holes: Array = []
	var want: int = r.i(0, 3)
	for _t in 24:
		if want <= 0:
			break
		var k: int = outer if r.chance(0.6) else r.i(1, outer)
		var sym: Dictionary = syms[k]
		if int(sym.d) < 2:
			continue
		var orbit := _orbit(r.pick(_ring_ids(feet, k)), sym)
		if orbit.any(func(li): return holes.has(li)) or _near_seat(orbit.map(func(li): return feet[li]), seats) \
				or _area(feet, holes + orbit) < MIN_SOLID * full:
			continue
		holes += orbit
		want -= 1
	# Bumps on the seams between rings (on the outer ring's tile, so they go when it goes): bollards or noodles
	var bumps: Array = []
	var nb: int = r.i(0, 2) if outer >= 2 else 0
	for _t in 16:
		if nb <= 0:
			break
		var k: int = r.i(2, outer)        # the ring outside the seam RINGS[k - 1]
		var sym: Dictionary = syms[k]
		if int(sym.d) < 2:
			continue
		var r0: float = RINGS[k - 1]
		var cands: Array = _ring_ids(feet, k).filter(func(li): return mp.shape == "round" or absf((feet[li].o as Vector2).x) < r0 or absf((feet[li].o as Vector2).y) < r0)
		var li: int = r.pick(cands)
		var kind: String = r.pick(["bollard", "noodle"])
		var o: Vector2 = feet[li].o
		var p: Vector2
		var tn: Vector2
		if mp.shape == "round":
			var a := atan2(o.y, o.x)
			if kind == "bollard":
				a += r.f(-0.4, 0.4) * PI / float(SEGS[k - 1])
			p = Vector2(cos(a), sin(a)) * (r0 + 0.45)
			tn = Vector2(-sin(a), cos(a))
		elif absf(o.y) > absf(o.x):
			p = Vector2(o.x + (r.f(-0.6, 0.6) if kind == "bollard" else 0.0), signf(o.y) * (r0 + 0.45))
			tn = Vector2(1, 0)
		else:
			p = Vector2(signf(o.x) * (r0 + 0.45), o.y + (r.f(-0.6, 0.6) if kind == "bollard" else 0.0))
			tn = Vector2(0, 1)
		var orbit := _orbit(li, sym)
		var copies: Array = []
		for j in orbit.size():
			copies.append({"kind": kind, "tile": orbit[j], "p": Seeded.rotate_n(p, j, orbit.size()), "tan": Seeded.rotate_n(tn, j, orbit.size()), "d": orbit.size()})
		var bad := false
		for c in copies:
			if holes.has(c.tile) or _foot_dist(feet[c.tile], c.p) > 0.01:
				bad = true
			for st in seats:
				if _bump_dist(c, st) < SEAT_CLEAR:
					bad = true
			for b in bumps:
				if (b.p as Vector2).distance_to(c.p) < 2.5:
					bad = true
		if bad:
			continue
		bumps += copies
		nb -= 1
	# Crumble order per ring: one bite growing both ways (the classic), d bites at once, or orbits at random
	var order := {}
	var pats := {}
	for k in range(1, outer + 1):
		var ids := _ring_ids(feet, k)
		var sym: Dictionary = syms[k]
		var pat: String = "bite" if int(sym.d) < 2 else r.pick(["bite", "bites", "scatter"])
		var s0: int = r.i(0, ids.size() - 1)
		var seq: Array = [ids[s0]]
		for j in range(1, ids.size()):
			seq.append(ids[posmod(s0 + (j + 1) / 2 * (1 if j % 2 == 1 else -1), ids.size())])
		if pat == "scatter":
			seq = r.shuffled(ids)
		var o: Array = []
		for li in seq:
			for m in ([li] if pat == "bite" else _orbit(li, sym)):
				if not o.has(m):
					o.append(m)
		order[k] = o.filter(func(li): return not holes.has(li))
		pats[k] = pat
	var dd := {}
	for k in syms:
		dd[k] = int(syms[k].d)
	return {"holes": holes, "bumps": bumps, "order": order, "pattern": pats, "d": dd}


## Is any of these tiles within SEAT_CLEAR of a seat?
static func _near_seat(fs: Array, seats: Array) -> bool:
	for f in fs:
		for st in seats:
			if _foot_dist(f, st) < SEAT_CLEAR:
				return true
	return false


## The validator: "" = fine, else why not. Every seat on solid floor and SEAT_CLEAR from any hole / bump; the
## centre disc whole; MIN_SOLID of the classic floor area; holes and bumps symmetric under a 1/d turn with d
## dividing the seat count; each ring's crumble order = exactly its solid tiles.
func _check(v: Dictionary, feet: Array, seats: Array, n: int, outer: int) -> String:
	var holes: Array = v.holes
	for li in holes:
		if int(feet[li].ring) == 0:
			return "the centre disc has a hole"
	for b in v.bumps:
		if int(feet[b.tile].ring) == 0 or holes.has(b.tile) or _foot_dist(feet[b.tile], b.p) > 0.01:
			return "a bump isn't on a solid ring tile"
	for st in seats:
		var on := false
		for li in feet.size():
			if not holes.has(li) and _foot_dist(feet[li], st) < 0.001:
				on = true
				break
		if not on:
			return "a seat isn't on solid floor"
		for li in holes:
			if _foot_dist(feet[li], st) < SEAT_CLEAR:
				return "a seat is %.1f m from a hole" % _foot_dist(feet[li], st)
		for b in v.bumps:
			if _bump_dist(b, st) < SEAT_CLEAR:
				return "a seat is %.1f m from a %s" % [_bump_dist(b, st), b.kind]
	if _area(feet, holes) < MIN_SOLID * _area(feet, []) - 0.01:
		return "under %d %% of the floor" % int(MIN_SOLID * 100.0)
	for li in holes:
		var d: int = v.d[int(feet[li].ring)]
		if d < 2 or n % d != 0:
			return "a hole in a ring with no seat symmetry"
		var q: Vector2 = Seeded.rotate_n(feet[li].o as Vector2, 1, d)
		if not holes.any(func(lj): return (feet[lj].o as Vector2).distance_to(q) < 0.05):
			return "the holes aren't %d-fold symmetric" % d
	for b in v.bumps:
		var d: int = b.d
		if d < 2 or n % d != 0:
			return "a bump orbit doesn't divide the seats"
		var q: Vector2 = Seeded.rotate_n(b.p as Vector2, 1, d)
		if not v.bumps.any(func(c): return c.kind == b.kind and (c.p as Vector2).distance_to(q) < 0.05):
			return "the bumps aren't %d-fold symmetric" % d
	for k in range(1, outer + 1):
		var want: Array = _ring_ids(feet, k).filter(func(li): return not holes.has(li))
		var got: Array = (v.order[k] as Array).duplicate()
		want.sort()
		got.sort()
		if got != want:
			return "ring %d's crumble order isn't its tiles" % k
	return ""


## The bumps as extra parts of the tile they sit on (layout index -> parts), in that tile's frame.
func _bump_parts(v: Dictionary, map: String, lay: Array) -> Dictionary:
	var out := {}
	var cols := {"pool": [Color(1.0, 0.35, 0.65), Color(0.3, 0.9, 0.4)], "tramp": [Color(0.15, 0.45, 0.9), Color(0.95, 0.95, 0.95)],
		"deck": [Color(0.85, 0.45, 0.2), Color(0.45, 0.3, 0.18)]}
	var cl: Array = cols[map]
	for b in v.bumps:
		var xf: Transform3D = lay[b.tile][1]
		var inv := xf.basis.inverse()
		var p: Vector2 = b.p
		var local := inv * (Vector3(p.x, 0, p.y) - xf.origin)
		var parts: Array = out.get(b.tile, [])
		if str(b.kind) == "noodle":
			var tn: Vector2 = b.tan
			var dl := inv * Vector3(tn.x, 0, tn.y)
			var yaw := rad_to_deg(atan2(-dl.z, dl.x))
			parts.append({"shape": "cyl", "radius": 0.18, "height": 1.8, "offset": Vector3(local.x, 0.25 + 0.18, local.z),
				"rot": Vector3(0, yaw, 90), "color": cl[0]})
		else:
			parts.append({"shape": "cyl", "radius": 0.3, "height": 0.9, "offset": Vector3(local.x, 0.25 + 0.45, local.z), "color": cl[0]})
			parts.append({"shape": "cyl", "radius": 0.32, "height": 0.12, "offset": Vector3(local.x, 0.25 + 0.75, local.z), "color": cl[1], "nocol": true})
		out[b.tile] = parts
	return out


## lab bumper_procgen: 200 seeds x the three arenas (seat counts 2..16, rounds 1..3) through the generator and
## validator, each twice (determinism). Nothing is built. Fails on non-determinism, a seeded floor that fails the
## validator, seed 0 not being the classic floor, or fallbacks over 10 %.
func _lab_procgen() -> void:
	var n_seeds := 200
	for a in OS.get_cmdline_user_args():
		if str(a).begins_with("--seeds="):
			n_seeds = int(str(a).substr(8))
		if str(a).begins_with("--show-seats="):   # (finding a seed to look at: round 1 of seeds 1..40 with that many seats)
			var ns := int(str(a).substr(13))
			for s in range(1, 41):
				for map in MAP_IDS:
					var g := _variant(s, map, 1, ns, 3 if ns >= 5 else 2, _layout_of(MAPS[map], 3 if ns >= 5 else 2))
					if not bool(g.fallback):
						print("SHOW seed %d %s: %d holes, %d bumps %s, crumble %s" % [s, map, g.v.holes.size(), g.v.bumps.size(),
							str(g.v.bumps.map(func(b): return b.kind).slice(0, 1)), str(g.v.pattern.values())])
	var t0 := Time.get_ticks_usec()
	var runs := 0
	var rerolls := 0
	var falls := 0
	var nondet := 0
	var bad := 0
	var seen := {}
	var holes := 0
	var bumps := 0
	var plain := 0
	var min_solid := 1.0
	var min_clear := 99.0
	var pats := {}
	var slow := 0.0
	var why := {}
	for s in range(1, n_seeds + 1):
		var ts := Time.get_ticks_usec()
		for mi in MAP_IDS.size():
			var map: String = MAP_IDS[mi]
			var n := 2 + (s * 7 + mi * 5) % 15
			var outer := 3 if n >= 5 else 2
			var rnd := 1 + (s + mi) % 3
			var lay := _layout_of(MAPS[map], outer)
			var g1 := _variant(s, map, rnd, n, outer, lay)
			var g2 := _variant(s, map, rnd, n, outer, lay)
			runs += 1
			rerolls += int(g1.tries) - 1
			var v: Dictionary = g1.v
			if bool(g1.fallback):
				falls += 1
				why[str(g1.why)] = int(why.get(str(g1.why), 0)) + 1
				continue
			var h1 := Seeded.layout_hash([v.holes, v.bumps, v.order])
			var h2 := Seeded.layout_hash([g2.v.holes, g2.v.bumps, g2.v.order])
			if h1 != h2:
				nondet += 1
			seen[map + h1] = true
			var feet := _feet(MAPS[map], lay)
			var seats := _seats(n, outer)
			if _check(v, feet, seats, n, outer) != "":
				bad += 1
			holes += (v.holes as Array).size()
			bumps += (v.bumps as Array).size()
			if (v.holes as Array).is_empty() and (v.bumps as Array).is_empty():
				plain += 1
			min_solid = minf(min_solid, _area(feet, v.holes) / _area(feet, []))
			for st in seats:
				for li in v.holes:
					min_clear = minf(min_clear, _foot_dist(feet[li], st))
				for b in v.bumps:
					min_clear = minf(min_clear, _bump_dist(b, st))
			for k in v.pattern:
				pats[v.pattern[k]] = int(pats.get(v.pattern[k], 0)) + 1
		slow = maxf(slow, (Time.get_ticks_usec() - ts) / 1000.0)
	var ms := (Time.get_ticks_usec() - t0) / 1000.0
	level_seed = 0
	lab_m = {"seeds": n_seeds, "variants": runs, "rerolls": rerolls, "fallbacks": falls, "fallback_why": why, "nondeterministic": nondet,
		"failed_validator": bad, "distinct": seen.size(), "plain_floors": plain, "holes_per_floor": float(holes) / maxf(runs - falls, 1),
		"bumps_per_floor": float(bumps) / maxf(runs - falls, 1), "min_solid_share": min_solid, "min_seat_clearance_m": min_clear,
		"crumble_patterns": pats, "ms_per_seed": ms / n_seeds, "slowest_seed_ms": slow, "seed0_classic": _round_variant([]).is_empty()}
	var f: Array = []
	if nondet > 0:
		f.append("%d variants differ between two runs of the same seed" % nondet)
	if bad > 0:
		f.append("%d accepted floors fail the validator" % bad)
	if falls > runs / 10:
		f.append("%d of %d floors fell back to classic" % [falls, runs])
	if not bool(lab_m.seed0_classic):
		f.append("seed 0 isn't the classic floor")
	if min_clear < SEAT_CLEAR - 0.001 or min_solid < MIN_SOLID - 0.001:
		f.append("a seat clearance or the solid share is under its limit")
	if not f.is_empty():
		lab_m["FAIL"] = "; ".join(PackedStringArray(f))
	lab_report()


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## Off your ball: the lawn around the arena (where falling puts you). On a ball: no (rolling out of
## trouble is the game).
func unstuck_point(p) -> Vector3:
	var cands: Array = []
	for k in 6:
		var a := TAU * k / 6.0
		cands.append(M.c + Vector3(cos(a), 0, sin(a)) * (R_MAX + 5.0) + Vector3(0, 1.2, 0))
	return safe_spot(p, cands + [spawn_point(p.peer_id, 0)])


func unstuck_allowed(p) -> String:
	if ball_of.has(p.peer_id):
		return "You're on a ball: roll your way out!"
	return ""
