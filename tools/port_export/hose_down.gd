extends RefCounted
## Golden cases: the pure parts of games/hose_down/game.gd (C#: port/core/Modes/HoseDown/HoseRules.cs,
## tests: port/tests/Modes/HoseDown/HoseRulesTests.cs).
##   consts:   the tunables, the yard layout, IT_SLOTS, LANES, BALLOON_COLS, round_time / kill_y.
##   geom:     _gate_spot(i), arc_points / arc_vel, _push_dir, round_spawn (with 0, 1, 2 ITs).
##   target:   _calc_target over head counts, round_lines over rang / target / names, timeout_winners.
##   sessions: 14 seeded rounds. setup_round (state + hoses; the prop / nozzle entities are engine side), then ops:
##             a server tick (bodies move on fixed random paths, inputs, _it_inputs, round_tick: the pressure tank,
##             balloons, drying off, trampoline, doorbell), a stream hit (_wet: the engine's _spray decides who),
##             a balloon splat (on_splat), on_player_fell, bot_input (the hose bot's line-of-sight ray is an input)
##             and phase changes. After every op: the calls made (announce / respawn / knock / forces / sounds /
##             balloons / spray / points / end_round) and the rules state. The aim ray (_aim_target) is engine side:
##             here it is head-free and fixed (pos + a * 8, +0.5 x with the runner snap) and the C# test passes
##             the same function in.
## Built from the real source with tools/port_export/_cut.gd (game.gd does not compile under --script). The global
## generator is seeded with seed(s) per session (C#: new GodotGlobalRandom(s)).

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://games/hose_down/game.gd"
const SRC := "games/hose_down/game.gd"

const CONSTS := ["ROUND_TIME", "TANK", "REFILL", "DRY_RESUME", "STREAM_SPEED", "RANGE", "ASSIST_R", "HOSE_FORCE",
	"HOSE_LIFT", "SPLASH_R", "KO_AFTER", "KO_T", "SOAK_MAX", "SOAK_DECAY", "BAL_MAX", "BAL_REGEN", "BAL_CD", "BAL_R",
	"BAL_SOAK", "BAL_KO", "TRAMP_VY", "RING_R", "HALF_X", "GATE_Z", "PEN_Z", "HOUSE_Z", "HOUSE_BACK", "HOUSE_HALF",
	"ROOF_Y", "ROOF_FRONT", "BELL", "TRAMP", "TRAMP_R", "TRAMP_TOP", "IT_SLOTS", "BALLOON_COLS", "LANES"]
const VARS := ["_hs", "_nozzles", "_props", "_soak", "_cont", "_wet_now", "_prev_b", "_tramp_cd", "_bs", "rang",
	"target", "rings_by", "hosed", "balloon_hits", "soaked_n", "bounces", "_tot_rings", "_tot_soaks"]
const FUNCS := ["_init", "_player", "_nm", "_present_its", "_runners", "_flat", "_gate_spot", "arc_points", "arc_vel",
	"_names", "_push_dir", "timeout_winners", "round_spawn", "spawn_point", "on_player_spawned", "on_player_fell",
	"setup_round", "_setup_its", "recompute_target", "_calc_target", "_it_inputs", "round_tick", "_tick_it", "_wet",
	"_to_gate", "_throw_balloon", "on_splat", "_tick_runner", "round_lines", "bot_input", "_bot_it", "_bot_runner"]

const SHIMS := """
const WHITE := Color(0.95, 0.95, 0.95)


class FakeP:
	var peer_id := 0
	var pname := ""
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var aim := Vector3(0, 0, -1)
	var facing := Vector3(0, 0, -1)
	var knocked := 0.0
	var vehicle = null
	var mass := 1.0
	var slap_cd := 0.0
	var _x_log: Array = []
	func apply_central_force(v: Vector3) -> void:
		_x_log.append(["force", peer_id, [v.x, v.y, v.z]])
	func apply_central_impulse(v: Vector3) -> void:
		_x_log.append(["imp", peer_id, [v.x, v.y, v.z]])
	func knock(t: float) -> void:
		knocked = maxf(knocked, t)
		_x_log.append(["knock", peer_id, t])


class FakeProp:
	var eid := 0
	var global_position := Vector3.ZERO
	var global_transform := Transform3D()
	var freeze_mode := 0
	var freeze := false
	var collision_layer := 1
	var collision_mask := 1
	func add_collision_exception_with(_p) -> void:
		pass


class FakeNet:
	var players := {}
	var lab := ""
	var dedicated := true


class FakeGame:
	var players_by_peer := {}
	var inputs := {}
	var said: Array = []
	var _eid := 100
	var _x_log: Array = []
	func announce(text: String, big := false) -> void:
		said.append([text, big])
	func fx(_k: String, _p: Vector3, _s := 1.0) -> void:
		pass
	func spawn(_kind: String, pos: Vector3, data: Dictionary):
		_eid += 1
		var pr := FakeProp.new()
		pr.eid = _eid
		pr.global_position = pos
		if data.has("vel"):
			var c: Color = data["parts"][0]["color"]
			_x_log.append(["balloon", [pos.x, pos.y, pos.z], [data.vel.x, data.vel.y, data.vel.z], [c.r, c.g, c.b]])
		return pr
	func despawn(_id) -> void:
		pass


var Net: FakeNet = FakeNet.new()
var game = FakeGame.new()
var round_time := 0.0
var cam_dist := 0.0
var cam_pitch := 0.0
var spawn_center := Vector3.ZERO
var kill_y := 0.0
var phase := "play"
var round_n := 1
var _its: Array = []
var lab_m := {}
var _x_every: Array = []
var _x_log: Array = []


func everyone() -> Array:
	return _x_every.duplicate()


func is_it(pid: int) -> bool:
	return _its.has(pid)


func crowd_ids() -> Array:
	var out: Array = []
	for pid in everyone():
		if not _its.has(pid):
			out.append(pid)
	return out


func respawn(p, where = null) -> void:
	_x_log.append(["respawn", p.peer_id, [where.x, where.y, where.z]])


func end_round(winners: Array) -> void:
	_x_log.append(["end", winners.duplicate()])


func add_points(pid: int, n: float) -> void:
	_x_log.append(["points", pid, n])


func _sound(event: String, pos: Vector3, size := 1.0, pitch := 1.0) -> void:
	_x_log.append(["sound", event, [pos.x, pos.y, pos.z], size, pitch])


func _spray(pid: int, _p, _noz, npos: Vector3, tgt: Vector3, dt: float) -> void:
	_x_log.append(["spray", pid, [npos.x, npos.y, npos.z], [tgt.x, tgt.y, tgt.z], dt])


func _aim_target(p, a: Vector3, assist := true) -> Vector3:
	return p.global_position + a * 8.0 + (Vector3(0.5, 0, 0) if assist else Vector3.ZERO)


func _lab_measure(_dt: float) -> void:
	pass


var _x_blocked := false
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS,
		"swaps": {"_bot_it": [
			["var rq := PhysicsRayQueryParameters3D.create(head, cur.global_position)", "pass"],
			["rq.collision_mask = 1", "pass"],
			["rq.exclude = [p.get_rid(), cur.get_rid()]", "pass"],
			["not p.get_world_3d().direct_space_state.intersect_ray(rq).is_empty()", "_x_blocked"]],
			"_init": [["super._init()", "pass"]]}})
	var mode_src := c.cut("res://scripts/modes/mode.gd", {"funcs": ["players", "pname_of"]})
	S = c.build("hose_down", ["extends RefCounted", SHIMS, body, mode_src])
	return S != null


static func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out


static func _vv(v) -> Array:
	return Cut.v3(v)


func _state(m) -> Dictionary:
	var hs: Array = []
	for pid in m._hs:
		var s: Dictionary = m._hs[pid]
		hs.append([pid, s.tank, s.dry, s.bal, s.bal_t, s.cd, s.prev, s.pressed, s.on, _vv(s.tgt), _vv(s.end), s.slot])
	var bs: Array = []
	for pid in m._bs:
		var br: Dictionary = m._bs[pid]
		if br.has("re"):
			bs.append([pid, "it", br.tgt, br.re, _vv(br.jit)])
		else:
			bs.append([pid, "run", br.lane, br.wp, br.wait, _vv(br.last), br.stuck, br.side])
	var bodies: Array = []
	for pid in m.game.players_by_peer:
		var p = m.game.players_by_peer[pid]
		bodies.append([pid, _vv(p.linear_velocity), p.knocked, _vv(p.facing), p.slap_cd])
	return {"hs": hs, "soak": _pairs(m._soak), "cont": _pairs(m._cont), "wet_now": m._wet_now.keys(),
		"prev_b": _pairs(m._prev_b), "tramp_cd": _pairs(m._tramp_cd), "bs": bs, "rang": m.rang.duplicate(),
		"target": m.target, "rings_by": _pairs(m.rings_by), "hosed": _pairs(m.hosed),
		"balloon_hits": _pairs(m.balloon_hits), "soaked_n": _pairs(m.soaked_n), "bounces": _pairs(m.bounces),
		"tot_rings": m._tot_rings, "tot_soaks": m._tot_soaks, "lab_m": _pairs(m.lab_m), "bodies": bodies}


func _add_body(m, pid: int, pos: Vector3, nm: String):
	var p = m.FakeP.new()
	p.peer_id = pid
	p.pname = nm
	p.global_position = pos
	p._x_log = m._x_log
	m.game.players_by_peer[pid] = p
	return p


func _drain(m) -> Array:
	var calls: Array = m._x_log.duplicate()
	m._x_log.clear()
	for b in m.game._x_log:
		calls.append(b)
	m.game._x_log.clear()
	for s in m.game.said:
		calls.append(["say", s[0], s[1]])
	m.game.said.clear()
	return calls


static func _q(v: Vector3) -> Vector3:
	return (v * 32.0).round() / 32.0


func run(w) -> void:
	if not _build():
		return
	var m = S.new()
	w.write_case("consts", SRC, [{"id": "consts", "in": {}, "out": {"round_time": m.ROUND_TIME, "tank": m.TANK,
		"refill": m.REFILL, "dry_resume": m.DRY_RESUME, "stream_speed": m.STREAM_SPEED, "range": m.RANGE,
		"assist_r": m.ASSIST_R, "hose_force": m.HOSE_FORCE, "hose_lift": m.HOSE_LIFT, "splash_r": m.SPLASH_R,
		"ko_after": m.KO_AFTER, "ko_t": m.KO_T, "soak_max": m.SOAK_MAX, "soak_decay": m.SOAK_DECAY, "bal_max": m.BAL_MAX,
		"bal_regen": m.BAL_REGEN, "bal_cd": m.BAL_CD, "bal_r": m.BAL_R, "bal_soak": m.BAL_SOAK, "bal_ko": m.BAL_KO,
		"tramp_vy": m.TRAMP_VY, "ring_r": m.RING_R, "half_x": m.HALF_X, "gate_z": m.GATE_Z, "pen_z": m.PEN_Z,
		"house_z": m.HOUSE_Z, "house_back": m.HOUSE_BACK, "house_half": m.HOUSE_HALF, "roof_y": m.ROOF_Y,
		"roof_front": m.ROOF_FRONT, "bell": _vv(m.BELL), "tramp": _vv(m.TRAMP), "tramp_r": m.TRAMP_R,
		"tramp_top": m.TRAMP_TOP, "it_slots": m.IT_SLOTS, "lanes": m.LANES,
		"balloon_cols": m.BALLOON_COLS.map(func(c): return [c.r, c.g, c.b]),
		"round_time_init": m.round_time, "kill_y": m.kill_y, "cam_dist": m.cam_dist, "cam_pitch": m.cam_pitch,
		"spawn_center": _vv(m.spawn_center)}}])

	var g := RandomNumberGenerator.new()
	g.seed = 7311
	var items: Array = []
	for i in 40:
		items.append({"id": "gate %d" % i, "in": {"kind": "gate", "i": i}, "out": {"pos": _vv(m._gate_spot(i))}})
	for k in 200:
		var n := Vector3(g.randf_range(-5, 5), g.randf_range(3.5, 5.0), g.randf_range(-14, -11))
		var t := Vector3(g.randf_range(-12, 12), g.randf_range(-0.5, 2.0), g.randf_range(-12, 15))
		if k % 40 == 0:
			t = n + Vector3(0, -0.5, 0)   # straight down: the 0.12 s floor
		if k % 40 == 1:
			t = n + Vector3(0, 0, 60)     # far: the 1.8 s cap
		var pts: Array = []
		for q in m.arc_points(n, t):
			pts.append(_vv(q))
		items.append({"id": "arc#%d" % k, "in": {"kind": "arc", "n": _vv(n), "t": _vv(t)},
			"out": {"pts": pts, "vel": _vv(m.arc_vel(n, t))}})
	for k in 120:
		var v := Vector3(g.randf_range(-20, 20), g.randf_range(-5, 5), g.randf_range(-20, 20))
		if k % 20 == 0:
			v = Vector3(0.001, 3, -0.004)
		items.append({"id": "push#%d" % k, "in": {"kind": "push", "v": _vv(v)}, "out": {"dir": _vv(m._push_dir(v))}})
	for nits in [0, 1, 2, 3]:
		m = S.new()
		for k in nits:
			m._its.append(10 + k)
		for pid in [10, 11, 12, 30]:
			for i in [0, 3, 9, 17]:
				items.append({"id": "spawn its=%d pid=%d i=%d" % [nits, pid, i], "in": {"kind": "spawn", "its": m._its.duplicate(),
					"pid": pid, "i": i}, "out": {"pos": _vv(m.round_spawn(pid, i))}})
	w.write_case("geom", SRC, items)

	items = []
	for k in 160:
		m = S.new()
		var n_ev := g.randi_range(0, 14)
		var its: Array = []
		var bodies: Array = []
		for j in n_ev:
			var pid := 20 + j
			m._x_every.append(pid)
			if j < 2 and g.randf() < 0.6:
				its.append(pid)
			var kind := g.randi_range(0, 2)   # 0 roster name, 1 body name, 2 in everyone() without a body
			var nm := "P%d" % g.randi_range(0, 99)
			if kind == 0:
				m.Net.players[pid] = {"name": nm}
			if kind == 0 or kind == 1:
				_add_body(m, pid, Vector3.ZERO, nm if kind == 1 else "")
			bodies.append([pid, kind, nm])
		if g.randf() < 0.1:
			its.append(99)   # an IT who left (no body, not in everyone())
		m._its = its
		m._calc_target()
		var rang: Array = []
		for pid in m._x_every:
			if not its.has(pid) and g.randf() < 0.3:
				rang.append(pid)
		m.rang = rang
		items.append({"id": "target#%d" % k, "in": {"roster": bodies, "its": its, "rang": rang},
			"out": {"target": m.target, "lines": m.round_lines(), "timeout": m.timeout_winners(), "crowd": m.crowd_ids()}})
	w.write_case("target", SRC, items)

	items = []
	for sc in 14:
		items.append(_session(g, sc))
	w.write_case("sessions", SRC, items)


func _rand_pos(g: RandomNumberGenerator, m) -> Vector3:
	var roll := g.randf()
	var p: Vector3
	if roll < 0.15:
		p = m.BELL + Vector3(g.randf_range(-1.8, 1.8), 1.0, g.randf_range(-1.8, 1.8))
	elif roll < 0.3:
		p = m.TRAMP + Vector3(g.randf_range(-1.6, 1.6), g.randf_range(1.0, 1.35), g.randf_range(-1.6, 1.6))
	elif roll < 0.4:
		p = Vector3(g.randf_range(-9, 9), 1.0, g.randf_range(10.0, 13.0))
	else:
		p = Vector3(g.randf_range(-10, 10), 1.0 if g.randf() < 0.7 else g.randf_range(0.9, 3.0), g.randf_range(-11, 12))
	return _q(p)


func _rand_aim(g: RandomNumberGenerator) -> Vector3:
	return _q(Vector3(g.randf_range(-1, 1), g.randf_range(-1, -0.1), g.randf_range(0.1, 1.5)))


func _session(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var s := 8100 + sc
	seed(s)
	var n_run := g.randi_range(1, 9)
	var n_it := 2 if (n_run >= 5 and g.randf() < 0.6) else 1
	var round_n := g.randi_range(1, 3)
	var roster: Array = []
	for k in n_it:
		var pid := 10 + k
		var pos := _q(Vector3(-4.0 * k, 4.6, -13.0))
		m._x_every.append(pid)
		m._its.append(pid)
		m.Net.players[pid] = {"name": "It%d" % k}
		_add_body(m, pid, pos, "")
		roster.append([pid, 0, "It%d" % k, _vv(pos)])
	for k in n_run:
		var pid := 30 + k
		var kind := g.randi_range(0, 3) if k > 0 else 0   # 0 roster name, 1 body name only, 2 no name, 3 no body
		var nm := "Pl%d" % g.randi_range(0, 99)
		var pos := _rand_pos(g, m)
		m._x_every.append(pid)
		if kind == 0:
			m.Net.players[pid] = {"name": nm}
		if kind != 3:
			_add_body(m, pid, pos, nm if kind == 1 else "")
		roster.append([pid, kind, nm, _vv(pos)])
	m.round_n = round_n
	m.setup_round(round_n)
	var ops: Array = []
	var steps: Array = []
	steps.append({"calls": _drain(m), "state": _state(m)})
	var nticks := g.randi_range(80, 170)
	for t in nticks:
		var op: Array
		var extra := {}
		var roll := g.randf()
		var pids: Array = m.game.players_by_peer.keys()
		var runners: Array = pids.filter(func(x): return not m._its.has(x))
		if roll < 0.05 and not runners.is_empty():
			var c: int = runners[g.randi_range(0, runners.size() - 1)]
			var by: int = m._its[g.randi_range(0, m._its.size() - 1)]
			var v := _q(Vector3(g.randf_range(-8, 8), g.randf_range(-6, 1), g.randf_range(2, 17)))
			var dt := 1.0 / 60.0
			var f := 1.0 if g.randf() < 0.6 else 0.6
			op = ["wet", c, _vv(v), dt, f, by]
			m._wet(m.game.players_by_peer[c], v, dt, f, by)
		elif roll < 0.07:
			var by: int = m._its[g.randi_range(0, m._its.size() - 1)]
			var pos := _rand_pos(g, m)
			var bal := g.randf() < 0.85
			op = ["splat", by, _vv(pos), bal]
			var pr = m.FakeProp.new()
			pr.global_position = pos
			if bal:
				pr.set_meta("balloon", by)
			m.on_splat(pr, null)
		elif roll < 0.08:
			var a: int = pids[g.randi_range(0, pids.size() - 1)]
			op = ["fell", a]
			m.on_player_fell(m.game.players_by_peer[a])
		elif roll < 0.15:
			var a: int = pids[g.randi_range(0, pids.size() - 1)] if g.randf() < 0.95 else 77
			var tt := g.randf_range(0.0, 60.0)
			var bl := g.randf() < 0.4
			m._x_blocked = bl
			op = ["bot", a, tt, bl]
			var d: Dictionary = m.bot_input(a, tt)
			var fr = null
			if not d.is_empty():
				fr = {"m": Cut.v2(d.get("m", Vector2.ZERO)), "r": Cut.v2(d.get("r", Vector2.ZERO)),
					"a": Cut.v3(d.get("a", Vector3(0, 0, -1))), "b": int(d.get("b", 0))}
			extra = {"frame": fr}
		elif roll < 0.16:
			op = ["phase", ["play", "play", "countdown", "post"][g.randi_range(0, 3)]]
			m.phase = op[1]
		elif roll < 0.165:
			var pid := 60 + t
			var pos := _rand_pos(g, m)
			op = ["join", pid, _vv(pos)]
			m._x_every.append(pid)
			_add_body(m, pid, pos, "J%d" % t)
			m.on_player_spawned(m.game.players_by_peer[pid])
		else:
			var dt := 1.0 / 60.0 if g.randf() < 0.7 else g.randf_range(0.05, 0.4)
			var moves: Array = []
			for pid in pids:
				var p = m.game.players_by_peer[pid]
				var np: Vector3 = p.global_position
				if not m._its.has(pid):
					if g.randf() < 0.04:
						np = _rand_pos(g, m)
					else:
						np = _q(np + Vector3(g.randf_range(-0.2, 0.2), 0, g.randf_range(-0.2, 0.2)))
				else:
					np = _q(np + Vector3(g.randf_range(-0.1, 0.1), 0, g.randf_range(-0.1, 0.1)))
				p.global_position = np
				p.linear_velocity = _q(Vector3(g.randf_range(-6, 6), g.randf_range(-3, 3) if g.randf() < 0.7 else g.randf_range(0.5, 2.5), g.randf_range(-6, 6)))
				p.knocked = maxf(0.0, p.knocked - dt) if g.randf() < 0.9 else 0.0
				p.knocked = snappedf(p.knocked, 1.0 / 64.0)
				p.vehicle = null if g.randf() < 0.97 else RefCounted.new()
				p.aim = _rand_aim(g)
				p.slap_cd = snappedf(g.randf_range(0.0, 0.5), 1.0 / 64.0)
				var b := 0
				if m._its.has(pid):
					b = [0, 4, 4, 4, 2, 6, 0, 8, 12][g.randi_range(0, 8)]
				else:
					b = [0, 0, 16, 8, 8, 9, 24][g.randi_range(0, 6)]
				var inp := {"b": b}
				var has_a := g.randf() < 0.8
				var a := _rand_aim(g)
				if has_a:
					inp["a"] = a
				m.game.inputs[pid] = inp
				moves.append([pid, _vv(np), _vv(p.linear_velocity), p.knocked, p.vehicle != null, _vv(p.aim), p.slap_cd, b,
					_vv(a) if has_a else null])
			op = ["tick", dt, moves]
			m._it_inputs()
			var it_b: Array = []
			for pid in m._hs:
				it_b.append([pid, int(m.game.inputs.get(pid, {}).get("b", -1))])
			extra = {"it_b": it_b}
			if m.phase == "play":
				m.round_tick(dt)
		ops.append(op)
		var st := {"calls": _drain(m)}
		st.merge(extra)
		if op[0] != "tick" or t % 10 == 0 or t == nticks - 1:
			st["state"] = _state(m)
		steps.append(st)
	return {"id": "session#%d seed=%d its=%d runners=%d round=%d" % [sc, s, n_it, n_run, round_n],
		"in": {"seed": s, "round_n": round_n, "roster": roster, "ops": ops}, "out": {"steps": steps}}
