extends RefCounted
## Golden cases (area prop_hunt_rules; "prop_hunt" is the house generator): the pure game rules of
## games/prop_hunt/game.gd (C#: port/core/Modes/PropHunt/PhRules.cs, tests: port/tests/Modes/PropHunt/PhRulesTests.cs).
##   consts:   the tunables, KINDS (id, label, size, mass, speed), DOORS, WANDER, COUNT_X, TAUNTS, the house lines,
##             round_time / camera.
##   geom:     room_of, _count_spot, _prop_spot, round_spawn, walk_points, round_seed, disguise_shape (its points),
##             use_target over random scenery, _taunt_gap.
##   bots_props: 12 seeded runs of the prop bots (_bot_prop, find_slot with its shape query scripted, _steer, _route,
##             _brain), each frame fed through the real _filter_inputs (disguise / lock), card P4-PH-05.
##   bots_hunt: 12 seeded runs of the hunter bots (_bot_hunter, _bot_hunt, _bot_listen, _bot_look with the sight ray
##             scripted (`_x_los`), _bot_suspect, _bot_ball_near, _bot_sweep, _off_spot over LAYOUT), card P4-PH-06;
##             BotBrain.aim_error is scripted too. Frames, calls (throw_at) and brains after every call.
##   sessions: 12 seeded rounds. setup_round's rules state (the layout and scenery entities are engine side), then
##             ops: a server tick (bodies, scenery and balls move on fixed random paths; inputs; _hold_hunters;
##             _filter_inputs: disguise with {use}, lock with {grab}, taunt with {slap}, speed scaling; round_tick: the
##             head start, grabs that tag or buzz, forced taunts, scrapes, ball hits and misses, everyone found),
##             on_player_fell, phase changes. After every op: the calls made (announce / respawn / knock / impulse /
##             release / fx / tell / shape / turn / lock / end_round) and the rules state.
## Built from the real source with tools/port_export/_cut.gd (game.gd does not compile under --script). The body's
## collider (_shape_of), its rotation (global_basis / global_rotation) and axis locks are engine side: the fakes
## record them. The global generator is seeded with seed(s) per session (C#: new GodotGlobalRandom(s)).

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://games/prop_hunt/game.gd"
const SRC := "games/prop_hunt/game.gd"

const CONSTS := ["ROUND_TIME", "HEADSTART", "TAUNT_T", "TAUNT_FAST", "LATE_T", "TAUNT_MIN_GAP", "STUN_BASE", "STUN_STEP",
	"STUN_MAX", "SCRAPE_SPEED", "SCRAPE_R", "SCRAPE_CD", "USE_R", "USE_ANG", "USE_CD", "BALL_HIT_V", "BALL_MISS_STUN",
	"TALK_LEVEL", "N_BALLS", "GNOME_PARTS", "GRILL_PARTS", "KINDS", "H", "X0", "X1", "ZB", "ZF", "ZY", "COUNTER_TOP",
	"CAB_TOP", "KITCHEN_TABLE", "PATIO_TABLE", "BALLS_AT", "COUNT_Z", "COUNT_X", "TAUNTS", "DOORS", "BATH_DOOR", "WANDER",
	"CHAMFER", "LAYOUT", "SWEEP", "HOT", "WARM"]
const VARS := ["found", "_disg", "_locked", "_orig_shape", "_taunt_t", "_last_taunt", "_use_cd", "_scrape_cd", "_miss",
	"_raw_b", "_decoys", "_balls", "_noises", "_bs", "_slots", "_play_t", "_released", "_now", "_headstart", "_raw_m",
	"_orig_mass", "_lab_talk", "tags_by", "survived", "wrong_by", "taunts_by", "hit_by", "_side", "layout", "round_seeds"]
const FUNCS := ["_init", "_flat", "room_of", "_player", "pname_of", "_nm", "_names", "_present_its", "is_hunter", "_props",
	"_hunters", "bench_spot", "hiding", "freeze_in_countdown", "kind_of", "_count_spot", "_prop_spot",
	"use_target", "timeout_winners", "round_spawn", "spawn_point", "on_player_spawned", "on_player_fell", "walk_points",
	"round_seed", "_hold_hunters", "_filter_inputs", "_try_disguise", "_disguise", "disguise_shape", "_undisguise",
	"_set_lock", "end_round", "round_tick", "_tick_checks", "_wrong", "_tag", "_taunt_gap", "_tick_taunts", "_taunt",
	"_tick_scrapes", "_tick_balls", "round_lines", "_sound", "_play_sfx", "unstuck_allowed", "_brain", "_route", "_steer",
	"_decoy_nodes", "find_slot", "_bot_prop", "_bot_hunter", "_bot_hunt", "_bot_listen", "_bot_look", "_bot_suspect",
	"_bot_ball_near", "_bot_sweep", "_off_spot"]

const SHIMS := """
class BotBrain:
	static var sk := {}
	static func skill(pid: int) -> float:
		return float(sk.get(pid, 0.5))
	## (scripted: the real one draws from the global generator; the C# test passes the same function)
	static func aim_error(pid: int, w: float) -> Vector3:
		return Vector3(0.1 * (pid % 3), 0, -0.05 * (pid % 2)) * w


## (the hunter's sight ray: scripted, the same formula as the C# test's)
func _x_los(p, q) -> bool:
	return fposmod(q.global_position.x * 1.3 + p.global_position.z * 0.7, 1.0) < 0.6


## (find_slot's shape query: scripted, the same formula as the C# test's)
func _x_blocked_at(pos: Vector3) -> Array:
	return [1] if fposmod(pos.x * 3.1 + pos.z * 1.7, 1.0) < 0.25 else []


const Seeded = preload("res://scripts/procgen/seeded.gd")


class FakeShape:
	var pid := 0
	var shape = null
	var _x_log: Array = []
	var position := Vector3.ZERO:
		set(v):
			position = v
			_x_log.append(["shape", pid, [v.x, v.y, v.z]])


class FakeP:
	var eid := 0
	var peer_id := 0
	var pname := ""
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var angular_velocity := Vector3.ZERO
	var aim := Vector3(0, 0, -1)
	var facing := Vector3(0, 0, -1)
	var knocked := 0.0
	var mass := 60.0
	var yaw := 0.0
	var grab_target = null
	var cs = null
	var axis_lock_angular_x := false
	var axis_lock_angular_y := false
	var axis_lock_angular_z: bool = false:
		set(v):
			axis_lock_angular_z = v
			_x_log.append(["lock", peer_id, v])
	var _x_log: Array = []
	var global_rotation: Vector3:
		get:
			return Vector3(0, yaw, 0)
	var global_transform: Transform3D:
		get:
			return Transform3D(Basis(Vector3.UP, yaw), global_position)
	func throw_at(at: Vector3) -> void:
		_x_log.append(["throw_at", peer_id, [at.x, at.y, at.z]])
	func _x_turn(a: float) -> void:
		_x_log.append(["turn", peer_id, a])
	func knock(t: float) -> void:
		knocked = maxf(knocked, t)
		_x_log.append(["knock", peer_id, t])
	func apply_central_impulse(v: Vector3) -> void:
		_x_log.append(["imp", peer_id, [v.x, v.y, v.z]])
	func _release() -> void:
		grab_target = null
		_x_log.append(["release", peer_id])


class FakeEnt:
	var eid := 0
	var data := {}
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var yaw := 0.0
	var global_basis: Basis:
		get:
			return Basis(Vector3.UP, yaw)
	var global_transform: Transform3D:
		get:
			return Transform3D(Basis(Vector3.UP, yaw), global_position)


class FakeNet:
	var players := {}
	var lab := ""
	var dedicated := true


class FakeGame:
	var players_by_peer := {}
	var inputs := {}
	var entities := {}
	var said: Array = []
	func announce(text: String, big := false) -> void:
		said.append([text, big])


var Net: FakeNet = FakeNet.new()
var game = FakeGame.new()
var round_time := 0.0
var round_left := 0.0
var cam_dist := 0.0
var cam_pitch := 0.0
var spawn_center := Vector3.ZERO
var kill_y := 0.0
var process_physics_priority := 0
var phase := "play"
var round_n := 1
var _its: Array = []
var lab_m := {}
var _x_every: Array = []
var _x_log: Array = []
var _x_voice := {}


func everyone() -> Array:
	return _x_every.duplicate()


func is_it(pid: int) -> bool:
	return _its.has(pid)


func in_round(_pid: int) -> bool:
	return true


func respawn(p, where = null) -> void:
	_x_log.append(["respawn", p.peer_id, [where.x, where.y, where.z]])


func _x_end(winners: Array) -> void:
	_x_log.append(["end", winners.duplicate()])


func credit_helper(pid: int) -> void:
	_x_log.append(["helper", pid])


func _lab_round_end(_w: Array, _it_won: bool) -> void:
	pass


func _lab_measure(_dt: float) -> void:
	pass


func _broadcast_state() -> void:
	pass


func voice_level(pid: int) -> float:
	return float(_x_voice.get(pid, 0.0))


func _shape_of(p) -> FakeShape:
	return p.cs


func _tell(pid: int, text: String) -> void:
	_x_log.append(["tell", pid, text])


func _fx_all(method: String, args: Array) -> void:
	var a: Array = []
	for x in args:
		a.append([x.x, x.y, x.z] if x is Vector3 else x)
	_x_log.append(["fx", method, a])
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS,
		"swaps": {
			"_bot_look": [
				["var space := get_world_3d().direct_space_state", "var space = null"],
				["var rq := PhysicsRayQueryParameters3D.create(eye, q.global_position + Vector3.UP * 0.2)", "pass"],
				["rq.exclude = [p.get_rid(), q.get_rid()]", "pass"],
				["rq.collision_mask = 1", "pass"],
				["if space.intersect_ray(rq).is_empty():", "if _x_los(p, q):"]],
			"find_slot": [
				["var space: PhysicsDirectSpaceState3D = get_world_3d().direct_space_state", "var space = null"],
				["for h in space.intersect_shape(qp, 8):", "for h in _x_blocked_at(pos):"],
				["if not (h[\"collider\"] as Node).has_meta(\"is_player\"):", "if true:"]],
			"_disguise": [["p.global_basis = Basis(Vector3.UP, atan2(-f.x, -f.z))", "p._x_turn(atan2(-f.x, -f.z))"]],
			"_set_lock": [["p.global_basis = Basis(Vector3.UP, p.global_rotation.y)", "p._x_turn(p.global_rotation.y)"]],
			"end_round": [["super.end_round(winners)", "_x_end(winners)"]],
			"pname_of": [["super(pid)", "_mode_pname_of(pid)"]],
			"_init": [["super._init()", "pass"]]}})
	var mode_src := c.cut("res://scripts/modes/mode.gd", {"funcs": ["players", "pname_of"], "rename": {"pname_of": "_mode_pname_of"}})
	var enum_line := ""
	for l in FileAccess.get_file_as_string(PATH).split("\n"):
		if l.begins_with("enum { CHAIR"):
			enum_line = l
	S = c.build("prop_hunt_rules", ["extends RefCounted", SHIMS, enum_line, body, mode_src])
	return S != null


static func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out


static func _vv(v) -> Array:
	return Cut.v3(v)


static func _q(v: Vector3) -> Vector3:
	return (v * 32.0).round() / 32.0


func _gdesc(m, t) -> int:
	if t == null:
		return -2
	if t.has_meta("is_player"):
		return t.peer_id
	return t.eid


func _state(m) -> Dictionary:
	var noises: Array = []
	for n in m._noises:
		noises.append([_vv(n.pos), n.t])
	var raw_m: Array = []
	for k in m._raw_m:
		raw_m.append([k, Cut.v2(m._raw_m[k])])
	var bodies: Array = []
	for pid in m.game.players_by_peer:
		var p = m.game.players_by_peer[pid]
		var inp: Dictionary = m.game.inputs.get(pid, {})
		bodies.append([pid, p.mass, p.knocked, _vv(p.facing), p.axis_lock_angular_x, _gdesc(m, p.grab_target),
			int(inp.get("b", -1)), Cut.v2(inp.get("m", Vector2(9, 9))), inp.has("_f")])
	var balls: Array = []
	for id in m._balls:
		var b = m.game.entities[id]
		balls.append([id, float(b.get_meta("hit_cd", 0.0))])
	var lab: Array = []
	for k in m.lab_m:
		lab.append([k, m.lab_m[k].duplicate(true) if m.lab_m[k] is Array else m.lab_m[k]])   # (a snapshot, not the live list)
	return {"found": m.found.duplicate(), "disg": _pairs(m._disg), "locked": m._locked.keys(), "orig_mass": _pairs(m._orig_mass),
		"taunt_t": _pairs(m._taunt_t), "last_taunt": _pairs(m._last_taunt), "use_cd": _pairs(m._use_cd),
		"scrape_cd": _pairs(m._scrape_cd), "miss": _pairs(m._miss), "raw_b": _pairs(m._raw_b), "raw_m": raw_m,
		"noises": noises, "play_t": m._play_t, "released": m._released, "now": m._now, "tags_by": _pairs(m.tags_by),
		"survived": _pairs(m.survived), "wrong_by": _pairs(m.wrong_by), "taunts_by": _pairs(m.taunts_by),
		"hit_by": _pairs(m.hit_by), "side": [m._side.it, m._side.crowd], "lab_m": lab, "bodies": bodies, "balls": balls,
		"lines": m.round_lines(), "phase": m.phase}


func _add_body(m, pid: int, pos: Vector3, nm: String):
	var p = m.FakeP.new()
	p.peer_id = pid
	p.pname = nm
	p.global_position = pos
	p._x_log = m._x_log
	var cs = m.FakeShape.new()
	cs.pid = pid
	cs._x_log = m._x_log
	p.cs = cs
	p.set_meta("is_player", true)
	m.game.players_by_peer[pid] = p
	return p


func _drain(m) -> Array:
	var calls: Array = m._x_log.duplicate()
	m._x_log.clear()
	for s in m.game.said:
		calls.append(["say", s[0], s[1]])
	m.game.said.clear()
	return calls


func _rand_pos(g: RandomNumberGenerator) -> Vector3:
	return _q(Vector3(g.randf_range(-16.5, 16.5), 1.0 if g.randf() < 0.85 else g.randf_range(0.9, 2.2), g.randf_range(-12.5, 12.5)))


func _ent(m, eid: int, kind: int, pos: Vector3, yaw: float):
	var e = m.FakeEnt.new()
	e.eid = eid
	if kind >= 0:
		e.data = {"kind": kind}
		e.set_meta("decoy", true)
	e.global_position = pos
	e.yaw = yaw
	m.game.entities[eid] = e
	return e


func run(w) -> void:
	if not _build():
		return
	var m = S.new()
	var kinds: Array = []
	for k in m.KINDS:
		kinds.append([k.id, k.label, _vv(k.size), k.mass, k.speed])
	w.write_case("consts", SRC, [{"id": "consts", "in": {}, "out": {"round_time": m.ROUND_TIME, "headstart": m.HEADSTART,
		"taunt_t": m.TAUNT_T, "taunt_fast": m.TAUNT_FAST, "late_t": m.LATE_T, "taunt_min_gap": m.TAUNT_MIN_GAP,
		"stun_base": m.STUN_BASE, "stun_step": m.STUN_STEP, "stun_max": m.STUN_MAX, "scrape_speed": m.SCRAPE_SPEED,
		"scrape_r": m.SCRAPE_R, "scrape_cd": m.SCRAPE_CD, "use_r": m.USE_R, "use_ang": m.USE_ANG, "use_cd": m.USE_CD,
		"ball_hit_v": m.BALL_HIT_V, "ball_miss_stun": m.BALL_MISS_STUN, "talk_level": m.TALK_LEVEL, "n_balls": m.N_BALLS,
		"kinds": kinds, "h": m.H, "x0": m.X0, "x1": m.X1, "zb": m.ZB, "zf": m.ZF, "zy": m.ZY, "counter_top": m.COUNTER_TOP,
		"cab_top": m.CAB_TOP, "kitchen_table": _vv(m.KITCHEN_TABLE), "patio_table": _vv(m.PATIO_TABLE),
		"balls_at": _vv(m.BALLS_AT), "count_z": m.COUNT_Z, "count_x": m.COUNT_X, "taunts": m.TAUNTS, "doors": m.DOORS,
		"bath_door": _vv(m.BATH_DOOR), "wander": m.WANDER.map(func(v): return _vv(v)), "chamfer": m.CHAMFER,
		"round_time_init": m.round_time, "cam_dist": m.cam_dist, "cam_pitch": m.cam_pitch,
		"spawn_center": _vv(m.spawn_center), "kill_y": m.kill_y}}])

	var g := RandomNumberGenerator.new()
	g.seed = 5309
	var items: Array = []
	for k in 300:
		var p := Vector3(g.randf_range(-18, 18), g.randf_range(0, 2), g.randf_range(-14, 14))
		if k < 8:
			p = [Vector3(-7, 0, -5), Vector3(-13, 0, -9), Vector3(3, 0, -5), Vector3(0, 0, -1), Vector3(-13.01, 0, -9.01),
				Vector3(-6.99, 0, -2), Vector3(2.99, 0, -2), Vector3(5, 0, -0.99)][k]
		items.append({"id": "room#%d" % k, "in": {"kind": "room", "pos": _vv(p)}, "out": {"room": m.room_of(p)}})
	for nits in [0, 1, 2, 3]:
		m = S.new()
		for k in nits:
			m._its.append(10 + k)
		for pid in [10, 11, 12, 30]:
			for i in [0, 5, 7, 17, 20]:
				items.append({"id": "spawn its=%d pid=%d i=%d" % [nits, pid, i], "in": {"kind": "spawn", "its": m._its.duplicate(),
					"pid": pid, "i": i}, "out": {"pos": _vv(m.round_spawn(pid, i))}})
	items.append({"id": "walk_points", "in": {"kind": "walk"}, "out": {"pts": m.walk_points().map(func(v): return _vv(v))}})
	for ms in [-5, 0, 1, 7, 42, 123456, 999999, 2147483647]:
		for n in [0, 1, 2, 3, 5]:
			items.append({"id": "seed %d n=%d" % [ms, n], "in": {"kind": "seed", "ms": ms, "n": n}, "out": {"seed": m.round_seed(ms, n)}})
	for k in m.KINDS.size():
		var sh = m.disguise_shape(m.KINDS[k].size)
		var pts: Array = []
		for q in sh.points:
			pts.append(_vv(q))
		items.append({"id": "shape %s" % m.KINDS[k].id, "in": {"kind": "shape", "k": k}, "out": {"pts": pts}})
	for k in 250:
		m = S.new()
		var ents: Array = []
		for j in g.randi_range(0, 14):
			var kind := g.randi_range(-1, 18)
			var pos := _q(Vector3(g.randf_range(-5, 5), g.randf_range(-0.5, 3.5), g.randf_range(-5, 5)))
			var yaw := g.randf_range(-PI, PI)
			_ent(m, 100 + j, kind, pos, yaw)
			ents.append([100 + j, kind, _vv(pos), yaw])
		var pos := _q(Vector3(g.randf_range(-1, 1), 1.0, g.randf_range(-1, 1)))
		var aim := _q(Vector3(g.randf_range(-1, 1), g.randf_range(-1, 0.3), g.randf_range(-1, 1)))
		if k % 40 == 0:
			aim = Vector3(0.01, -1, 0.02)
		var t = m.use_target(pos, aim)
		items.append({"id": "use#%d" % k, "in": {"kind": "use", "ents": ents, "pos": _vv(pos), "aim": _vv(aim)},
			"out": {"eid": t.eid if t != null else -1}})
	for k in 200:
		m = S.new()
		var alive := g.randi_range(0, 10)
		var nf := g.randi_range(0, 6)
		for j in alive:
			_add_body(m, 30 + j, Vector3.ZERO, "")
		for j in nf:
			m.found.append(60 + j)
		m.round_left = snappedf(g.randf_range(0.0, 60.0), 0.25)
		items.append({"id": "gap#%d" % k, "in": {"kind": "gap", "alive": alive, "found": nf, "round_left": m.round_left},
			"out": {"gap": m._taunt_gap()}})
	w.write_case("geom", SRC, items)

	items = []
	for sc in 12:
		items.append(_session(g, sc))
	w.write_case("sessions", SRC, items)

	items = []
	for sc in 12:
		items.append(_prop_bots(g, sc))
	w.write_case("bots_props", SRC, items)

	items = []
	for sc in 12:
		items.append(_hunt_bots(g, sc))
	w.write_case("bots_hunt", SRC, items)


func _hbrains(m) -> Array:
	var out: Array = []
	for pid in m._bs:
		var b: Dictionary = m._bs[pid]
		var heard: Array = []
		for n in b.get("heard", []):
			heard.append([_vv(n.pos), n.t])
		var pr: Dictionary = b.get("probe", {})
		out.append([pid, b.tgt, float(b.get("tgt_score", 0.0)), b.re, b.since, b.stuck, b.tick, b.noise_t, _vv(b.goal),
			b.checked.keys(), _pairs(b.get("hot", {})), _pairs(b.get("moving", {})), heard, float(b.get("seen_t", -1.0)),
			bool(b.get("no_ball", false)), [] if pr.is_empty() else [pr.eid, pr.t], _pairs(b.get("visited", {})),
			int(b.get("sweep_i", -1))])
	return out


func _hunt_bots(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var s := 5700 + sc
	seed(s)
	m.BotBrain.sk = {}
	m.Net.lab = ["", "", "ph_bots", "ph_tag"][g.randi_range(0, 3)]
	var lab: String = m.Net.lab
	m.round_seeds = [0] if g.randf() < 0.6 else [77]
	var roster: Array = []
	var n_h := 1 if g.randf() < 0.7 else 2
	var n_p := g.randi_range(1, 5)
	for k in n_h + n_p:
		var pid := (10 + k) if k < n_h else (30 + k)
		var pos := _rand_pos(g)
		m._x_every.append(pid)
		var p = _add_body(m, pid, pos, "P%d" % k)
		p.eid = 100 + pid
		m.game.entities[p.eid] = p
		if k < n_h:
			m._its.append(pid)
		var sk := snappedf(g.randf_range(0.2, 1.0), 0.01)
		m.BotBrain.sk[pid] = sk
		var dk := -1
		if k >= n_h and g.randf() < 0.7:
			dk = g.randi_range(0, 18)
			m._disg[pid] = dk
		roster.append([pid, _vv(pos), sk, k < n_h, dk])
	var ents: Array = []
	for j in g.randi_range(6, 14):
		var kind := g.randi_range(0, 18)
		var row: Array = m.LAYOUT[g.randi_range(0, m.LAYOUT.size() - 1)]
		var pos := _q(Vector3(row[1], 0.5, row[2]) if g.randf() < 0.6 else _rand_pos(g))
		if g.randf() < 0.6:
			kind = int(row[0])
		_ent(m, 200 + j, kind, pos, 0.0)
		m._decoys.append(200 + j)
		ents.append([200 + j, kind, _vv(pos), 0.0])
	for j in 3:
		var pos := _q(m.BALLS_AT + Vector3(-0.9 + j * 0.45, 0.2, 0))
		_ent(m, 300 + j, -1, pos, 0.0)
		m._balls.append(300 + j)
		ents.append([300 + j, -1, _vv(pos), 0.0])
	m.phase = "play"
	m._released = true
	var ops: Array = []
	var steps: Array = []
	var pids: Array = m.game.players_by_peer.keys()
	for k in 160:
		m._now += 1.0 / 60.0
		var roll := g.randf()
		if roll < 0.12:
			var moves: Array = []
			for pid in pids:
				var p = m.game.players_by_peer[pid]
				if g.randf() < 0.4:
					p.global_position = _rand_pos(g)
				p.linear_velocity = _q(Vector3(g.randf_range(-3, 3), 0, g.randf_range(-3, 3)) * (1.0 if g.randf() < 0.5 else 0.1))
				p.knocked = 0.0 if g.randf() < 0.9 else 0.5
				var gt := 0
				if m._its.has(pid) and g.randf() < 0.3:
					var opts: Array = m._balls + m._decoys
					gt = opts[g.randi_range(0, opts.size() - 1)]
				p.grab_target = m.game.entities[gt] if gt != 0 else null
				moves.append([pid, _vv(p.global_position), _vv(p.linear_velocity), p.knocked, gt])
			var bvs: Array = []
			for id in m._balls:
				var b = m.game.entities[id]
				b.linear_velocity = Vector3.ZERO if g.randf() < 0.8 else Vector3(3, 0, 0)
				b.set_meta("grabbers", 0)
				bvs.append(_vv(b.linear_velocity))
			var noises: Array = []
			for j in g.randi_range(0, 2):
				var np := _rand_pos(g)
				m._noises.append({"pos": np, "t": m._now})
				noises.append(_vv(np))
			m.phase = "play" if g.randf() < 0.95 else "countdown"
			ops.append(["world", moves, noises, m.phase, bvs])
			steps.append({"frame": null, "brains": _hbrains(m)})
			_drain(m)
			continue
		var pid: int = m._its[g.randi_range(0, m._its.size() - 1)]
		var p = m.game.players_by_peer[pid]
		var d: Dictionary = m._bot_hunter(pid, p, m._now)
		var fr = null
		if not d.is_empty():
			fr = {"m": Cut.v2(d.get("m", Vector2.ZERO)), "r": Cut.v2(d.get("r", Vector2.ZERO)),
				"a": Cut.v3(d.get("a", Vector3(0, 0, -1))), "b": int(d.get("b", 0))}
			var mv: Vector2 = d.get("m", Vector2.ZERO)
			p.global_position = _q(p.global_position + Vector3(mv.x, 0, mv.y) * 0.25)
		ops.append(["bot", pid, _vv(p.global_position)])
		steps.append({"frame": fr, "calls": _drain(m), "brains": _hbrains(m)})
	for q in m.game.players_by_peer:
		m.game.players_by_peer[q].grab_target = null
	return {"id": "hunt_bots#%d seed=%d lab=%s" % [sc, s, lab], "in": {"seed": s, "lab": lab, "round_seed": m.round_seeds[0],
		"roster": roster, "ents": ents, "layout": m.layout, "ops": ops}, "out": {"steps": steps}}


func _pbrains(m) -> Array:
	var out: Array = []
	for pid in m._bs:
		var b: Dictionary = m._bs[pid]
		var sl: Dictionary = b.slot
		var slot: Array = [] if sl.is_empty() else [sl.src.eid, sl.kind, _vv(sl.pos)]
		out.append([pid, slot, b.since, b.tick, b.stuck, b.has("away_from"), _vv(b.get("away_from", Vector3.ZERO)),
			bool(b.get("moved_on", false)), float(b.get("bolt_until", -1.0))])
	return out


func _prop_bots(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var s := 5600 + sc
	seed(s)
	m.BotBrain.sk = {}
	m.Net.lab = ["", "", "ph_bots", "ph_tag"][g.randi_range(0, 3)]
	var lab: String = m.Net.lab
	m._its.append(10)
	m._x_every.append(10)
	var hpos := _rand_pos(g)
	_add_body(m, 10, hpos, "Hunter")
	var roster: Array = []
	for k in g.randi_range(1, 4):
		var pid := 30 + k
		var pos := _rand_pos(g)
		m._x_every.append(pid)
		_add_body(m, pid, pos, "Kid%d" % k)
		var sk := snappedf(g.randf_range(0.2, 1.0), 0.01)
		m.BotBrain.sk[pid] = sk
		roster.append([pid, _vv(pos), sk])
	var ents: Array = []
	var eid := 200
	for c in g.randi_range(3, 6):
		var kind := g.randi_range(0, 18)
		var cx := g.randf_range(-14.0, 14.0)
		var cz := g.randf_range(-11.0, 11.0)
		for j in g.randi_range(2, 4):
			eid += 1
			var pos := _q(Vector3(cx + g.randf_range(-1.5, 1.5), 0.5, cz + g.randf_range(-1.5, 1.5)))
			var yaw := snappedf(g.randf_range(-PI, PI), 1.0 / 64.0)
			_ent(m, eid, kind, pos, yaw)
			m._decoys.append(eid)
			ents.append([eid, kind, _vv(pos), yaw])
	m._released = g.randf() < 0.5
	var released0: bool = m._released
	m.phase = "play"
	var ops: Array = []
	var steps: Array = []
	var pids: Array = m.game.players_by_peer.keys()
	for k in 160:
		var dt := 1.0 / 60.0
		m._now += dt
		var roll := g.randf()
		if roll < 0.08:
			var moves: Array = []
			for pid in pids:
				var p = m.game.players_by_peer[pid]
				if g.randf() < 0.4:
					p.global_position = _rand_pos(g)
				p.linear_velocity = _q(Vector3(g.randf_range(-3, 3), 0, g.randf_range(-3, 3)))
				moves.append([pid, _vv(p.global_position), _vv(p.linear_velocity)])
			m._released = g.randf() < 0.7
			var taunt: int = pids[g.randi_range(0, pids.size() - 1)]
			m._last_taunt[taunt] = m._now
			ops.append(["world", moves, m._released, taunt])
			steps.append({"frame": null, "brains": _pbrains(m), "slots": _pairs_v(m._slots), "disg": _pairs(m._disg), "locked": m._locked.keys()})
			_drain(m)
			continue
		var pid: int = pids[g.randi_range(1, pids.size() - 1)]
		var p = m.game.players_by_peer[pid]
		var has_a := false
		var d: Dictionary = m._bot_prop(pid, p, m._now)   # (bot_input for a prop: the hunters are card PH-06)
		var fr = null
		if not d.is_empty():
			fr = {"m": Cut.v2(d.get("m", Vector2.ZERO)), "r": Cut.v2(d.get("r", Vector2.ZERO)),
				"a": Cut.v3(d.get("a", Vector3(0, 0, -1))), "b": int(d.get("b", 0))}
			# the engine: the frame goes through the mode's input filter (disguise on {use}, lock on {grab})
			has_a = d.has("a")
			if has_a:
				p.aim = d["a"]
			m.game.inputs[pid] = {"b": int(d.get("b", 0)), "m": d.get("m", Vector2.ZERO)}
			m._filter_inputs(dt)
			# and the body walks a little along m
			var mv: Vector2 = d.get("m", Vector2.ZERO)
			p.global_position = _q(p.global_position + Vector3(mv.x, 0, mv.y) * 0.25)
		ops.append(["bot", pid, _vv(p.global_position), has_a])
		steps.append({"frame": fr, "calls": _drain(m), "brains": _pbrains(m), "slots": _pairs_v(m._slots), "disg": _pairs(m._disg),
			"locked": m._locked.keys()})
	for q in m.game.players_by_peer:
		m.game.players_by_peer[q].grab_target = null
	return {"id": "prop_bots#%d seed=%d lab=%s" % [sc, s, lab], "in": {"seed": s, "lab": lab, "roster": roster, "ents": ents,
		"hunter": _vv(hpos), "released0": released0, "ops": ops}, "out": {"steps": steps}}


static func _pairs_v(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, _vv(d[k])])
	return out


func _session(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var s := 5500 + sc
	seed(s)
	var n_pr := g.randi_range(1, 8)
	var n_it := 2 if (n_pr >= 4 and g.randf() < 0.5) else 1
	var roster: Array = []
	for k in n_it:
		var pid := 10 + k
		var pos: Vector3 = _q(m._count_spot(k) if k == 0 else Vector3(10, 0.95, 11.6))
		m._x_every.append(pid)
		m._its.append(pid)
		_add_body(m, pid, pos, "Hunter%d" % k)
		roster.append([pid, "Hunter%d" % k, _vv(pos)])
	for k in n_pr:
		var pid := 30 + k
		var pos := _rand_pos(g)
		m._x_every.append(pid)
		_add_body(m, pid, pos, "Kid%d" % g.randi_range(0, 99))
		roster.append([pid, m.game.players_by_peer[pid].pname, _vv(pos)])
	var ents: Array = []
	for j in g.randi_range(6, 16):
		var kind := g.randi_range(0, 18)
		var pos := _rand_pos(g)
		var yaw := snappedf(g.randf_range(-PI, PI), 1.0 / 64.0)
		_ent(m, 200 + j, kind, pos, yaw)
		m._decoys.append(200 + j)
		ents.append([200 + j, kind, _vv(pos), yaw])
	for j in 3:
		var pos := _rand_pos(g)
		_ent(m, 300 + j, -1, pos, 0.0)
		m._balls.append(300 + j)
		ents.append([300 + j, -1, _vv(pos), 0.0])
	m.round_left = snappedf(g.randf_range(20.0, 90.0), 1.0 / 64.0)
	var left0: float = m.round_left
	m.phase = "countdown" if g.randf() < 0.3 else "play"
	var ph0: String = m.phase
	m._headstart = [16.0, 3.0, 0.5][g.randi_range(0, 2)]
	var hs0: float = m._headstart
	var ops: Array = []
	var steps: Array = []
	steps.append({"calls": _drain(m), "state": _state(m)})
	var nticks := g.randi_range(90, 160)
	for t in nticks:
		var op: Array
		var roll := g.randf()
		var pids: Array = m.game.players_by_peer.keys()
		if roll < 0.01:
			var a: int = pids[g.randi_range(0, pids.size() - 1)]
			op = ["fell", a]
			m.on_player_fell(m.game.players_by_peer[a])
		elif roll < 0.015:
			op = ["phase", ["play", "play", "countdown", "post"][g.randi_range(0, 3)]]
			m.phase = op[1]
		else:
			var dt := 1.0 / 60.0 if g.randf() < 0.5 else g.randf_range(0.05, 0.4)
			var moves: Array = []
			for pid in pids:
				var p = m.game.players_by_peer[pid]
				var np: Vector3 = p.global_position
				if g.randf() < 0.05:
					np = _rand_pos(g)
				else:
					np = _q(np + Vector3(g.randf_range(-0.3, 0.3), 0, g.randf_range(-0.3, 0.3)))
				p.global_position = np
				var sp := 0.0 if g.randf() < 0.4 else g.randf_range(0.0, 5.0)
				var ang := g.randf_range(-PI, PI)
				p.linear_velocity = _q(Vector3(cos(ang) * sp, 0.0, sin(ang) * sp))
				p.knocked = snappedf(maxf(0.0, p.knocked - dt) if g.randf() < 0.95 else 0.0, 1.0 / 64.0)
				p.aim = _q(Vector3(g.randf_range(-1, 1), g.randf_range(-0.6, 0.2), g.randf_range(-1, 1))) if g.randf() < 0.9 else Vector3.ZERO
				p.facing = _q(Vector3(g.randf_range(-1, 1), 0, g.randf_range(-1, 1)))
				p.yaw = snappedf(g.randf_range(-PI, PI), 1.0 / 64.0)
				var voice := 0.0 if g.randf() < 0.85 else snappedf(g.randf_range(0.0, 0.1), 1.0 / 256.0)
				m._x_voice[pid] = voice
				var gt = null
				var gd := -2
				if m.is_hunter(pid):
					var gr := g.randf()
					if gr < 0.06:
						gd = pids[g.randi_range(0, pids.size() - 1)]
						gt = m.game.players_by_peer[gd]
					elif gr < 0.1:
						gd = m._decoys[g.randi_range(0, m._decoys.size() - 1)]
						gt = m.game.entities[gd]
					elif gr < 0.12:
						gd = m._balls[g.randi_range(0, m._balls.size() - 1)]
						gt = m.game.entities[gd]
				elif g.randf() < 0.05:
					gd = m._balls[g.randi_range(0, m._balls.size() - 1)]
					gt = m.game.entities[gd]
				p.grab_target = gt
				var fresh: bool = g.randf() < 0.85 or not m.game.inputs.has(pid)
				var b := -1
				var mv := Vector3.ZERO
				if fresh:
					b = int([0, 0, 0, 8, 2, 4, 16, 1, 8, 10][g.randi_range(0, 9)])
					mv = _q(Vector3(g.randf_range(-1, 1), 0, g.randf_range(-1, 1)))
					m.game.inputs[pid] = {"b": b, "m": Vector2(mv.x, mv.z)}
				moves.append([pid, _vv(np), _vv(p.linear_velocity), p.knocked, _vv(p.aim), _vv(p.facing), p.yaw, voice, gd,
					fresh, b, [mv.x, mv.z]])
			var bmv: Array = []
			for id in m._balls:
				var b = m.game.entities[id]
				var near := false
				if g.randf() < 0.4:
					var tgt: int = pids[g.randi_range(0, pids.size() - 1)] if g.randf() < 0.6 else -1
					var at: Vector3 = m.game.players_by_peer[tgt].global_position if tgt >= 0 else m.game.entities[m._decoys[g.randi_range(0, m._decoys.size() - 1)]].global_position
					b.global_position = _q(at + Vector3(g.randf_range(-0.6, 0.6), g.randf_range(-0.5, 0.8), g.randf_range(-0.6, 0.6)))
					near = true
				else:
					b.global_position = _rand_pos(g)
				b.linear_velocity = _q(Vector3(g.randf_range(-9, 9), g.randf_range(-3, 3), g.randf_range(-9, 9)) * (1.0 if near or g.randf() < 0.5 else 0.2))
				b.set_meta("grabbers", 1 if g.randf() < 0.1 else 0)
				b.set_meta("last_toucher", pids[g.randi_range(0, pids.size() - 1)] if g.randf() < 0.9 else 0)
				bmv.append([id, _vv(b.global_position), _vv(b.linear_velocity), b.get_meta("grabbers"), b.get_meta("last_toucher")])
			op = ["tick", dt, moves, bmv]
			m._now += dt
			m.round_left -= dt
			m._hold_hunters()
			m._filter_inputs(dt)
			if m.phase == "play":
				m.round_tick(dt)
		ops.append(op)
		var st := {"calls": _drain(m)}
		for c in st.calls:
			if c[0] == "end":
				m.phase = "post"
		if op[0] != "tick" or t % 10 == 0 or t == nticks - 1:
			st["state"] = _state(m)
		steps.append(st)
	for pid in m.game.players_by_peer:
		m.game.players_by_peer[pid].grab_target = null   # (break reference cycles: no leaks at exit)
	return {"id": "session#%d seed=%d its=%d props=%d" % [sc, s, n_it, n_pr],
		"in": {"seed": s, "round_left": left0, "phase": ph0, "headstart": hs0, "roster": roster, "ents": ents, "ops": ops},
		"out": {"steps": steps}}
