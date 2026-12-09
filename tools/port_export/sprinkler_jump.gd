extends RefCounted
## Golden cases: the pure parts of games/sprinkler_jump/game.gd (C#: port/core/Modes/SprinklerJump/SprinklerJumpRules.cs,
## tests: port/tests/Modes/SprinklerJump/SprinklerJumpRulesTests.cs).
##   consts:   the tunables and ROUNDS_CFG / PUDDLES / BOT_NAMES.
##   spawn:    round_spawn(pid, i) for 1..16 players.
##   arms:     _arms() per arm layout; round_banner().
##   eta:      _eta(phi, arm) for random arm angles and speeds.
##   sessions: 40 seeded rounds. setup_round(n) (minus the arm entity and the labs), then a few hundred ticks of
##             round_tick (clock, speed schedule, hits, knock-outs, escapes, round end) + _spin_tick + _pending_tick,
##             with slaps, players falling, joining mid-round and the buzzer's overtime_begin. Bodies move on fixed
##             random paths (written into "in"). After every op: the whole rules state, the calls made
##             (announce / respawn / end_round / impulses) and the global RNG draws (via the porch spots).
##   bots:     bot_input(pid, t) over random states (BotBrain.skill is an input).
##   unstuck:  unstuck_allowed() over its inputs.
## Built from the real source with tools/port_export/_cut.gd (game.gd does not compile under --script). The global
## generator is seeded with seed(s) per session (C#: new GodotGlobalRandom(s)).

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://games/sprinkler_jump/game.gd"
const SRC := "games/sprinkler_jump/game.gd"

const CONSTS := ["ARM_R", "YARD_R", "HUB_R", "HUB_H", "LOW_Y", "PIPE_R", "LOW_TOP", "HIGH_Y", "HIGH_BOT", "BODY_R", "HALF_H",
	"STEP", "OVERTIME", "OT_STEP", "OT_ADD", "OT_CAP", "GRACE", "BUZZER_STEP", "BUZZER_ADD", "BUZZER_CAP", "WARN",
	"SPIN_ACCEL", "OUT_DELAY", "PORCH", "ROUNDS_CFG", "PUDDLES", "BOT_NAMES"]
const VARS := ["cfg", "ang", "prev_ang", "omega", "target_w", "spin_dir", "_clock", "_events", "_next_t", "_ot_first",
	"_warned", "_next_kind", "_spray_t", "out", "_pending", "_hit_this_tick", "last_shove", "cleared", "shoves_in",
	"first_out", "my_bots", "_timeouts", "_hits_total", "_ducked", "_tick_dt", "_travel", "_buzz_t", "_start_clear",
	"_ot_rounds"]
const FUNCS := ["_init", "round_spawn", "setup_round", "round_banner", "_gap_angle", "_arms", "_spin_tick", "_pending_tick",
	"_to_porch", "round_tick", "pname_of", "alive_ids", "timeout_winners", "overtime_begin", "bench_spot",
	"_schedule_tick", "_hits_tick", "_knock_out", "_escape_tick", "on_player_fell", "on_player_spawned", "on_slap",
	"_eta", "bot_input", "unstuck_allowed"]

const SHIMS := """
class FakeP:
	var peer_id := 0
	var pname := ""
	var global_position := Vector3.ZERO
	var eliminated := false
	var slap_cd := 0.0
	var mass := 1.0
	var _x_log: Array = []
	func apply_central_impulse(v: Vector3) -> void:
		_x_log.append(["imp", peer_id, [v.x, v.y, v.z]])
	func knock(t: float) -> void:
		_x_log.append(["knock", peer_id, t])


class FakeNet:
	var players := {}
	var lab := ""


class FakeGame:
	var players_by_peer := {}
	var said: Array = []
	func announce(text: String, big := false) -> void:
		said.append([text, big])
	func fx(_k: String, _p: Vector3, _s := 1.0) -> void:
		pass
	func sfx(_k: String, _p: Vector3, _v := 1.0, _pi := 1.0) -> void:
		pass


var Net: FakeNet = FakeNet.new()
var game = FakeGame.new()
var round_time := 0.0
var cam_dist := 0.0
var cam_pitch := 0.0
var spawn_center := Vector3.ZERO
var kill_y := 0.0
var phase := "play"
var overtime := false
var round_n := 1
var arm = null
var _x_every: Array = []
var _x_skill := {}
var _x_log: Array = []
var _x_arms := 0


func everyone() -> Array:
	return _x_every.duplicate()


func respawn(p, where = null) -> void:
	_x_log.append(["respawn", p.peer_id, [where.x, where.y, where.z]])


func end_round(winners: Array) -> void:
	_x_log.append(["end", winners.duplicate()])


func _spawn_arm() -> void:
	_x_arms += 1


func _spawn_my_bots(_n: int) -> void:
	pass


func _sj_tick(_dt: float) -> void:
	pass


func _skill_of(pid: int) -> float:
	return float(_x_skill.get(pid, 0.5))
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS,
		"swaps": {"bot_input": [["BotBrain.skill(pid)", "_skill_of(pid)"]]}})
	var mode_src := c.cut("res://scripts/modes/mode.gd", {"funcs": ["players", "bump"]})
	S = c.build("sprinkler_jump", ["extends RefCounted", SHIMS, body, mode_src])
	return S != null


static func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out


func _state(m) -> Dictionary:
	var shove: Array = []
	for k in m.last_shove:
		shove.append([k, int(m.last_shove[k][0]), float(m.last_shove[k][1])])
	var bodies: Array = []
	for pid in m.game.players_by_peer:
		var p = m.game.players_by_peer[pid]
		bodies.append([pid, p.eliminated])
	return {"cfg": m.cfg.get("name", ""), "arms_cfg": m.cfg.get("arms", ""), "rev": m.cfg.get("rev", false),
		"ang": m.ang, "prev_ang": m.prev_ang, "omega": m.omega, "target_w": m.target_w, "spin_dir": m.spin_dir,
		"clock": m._clock, "events": m._events, "next_t": m._next_t, "ot_first": m._ot_first, "warned": m._warned,
		"next_kind": m._next_kind, "spray_t": m._spray_t, "travel": m._travel, "buzz_t": m._buzz_t,
		"tick_dt": m._tick_dt, "out": m.out.keys(), "pending": _pairs(m._pending), "hit": m._hit_this_tick.duplicate(),
		"shove": shove, "cleared": _pairs(m.cleared), "shoves_in": _pairs(m.shoves_in), "first_out": _pairs(m.first_out),
		"hits": m._hits_total, "ducked": m._ducked, "ot_rounds": m._ot_rounds, "start_clear": m._start_clear.duplicate(),
		"arms_spawned": m._x_arms, "eliminated": bodies}


func _new_mode():
	var m = S.new()
	return m


func _add_body(m, pid: int, pos: Vector3, nm: String) -> void:
	var p = m.FakeP.new()
	p.peer_id = pid
	p.pname = nm
	p.global_position = pos
	p._x_log = m._x_log
	m.game.players_by_peer[pid] = p


func _drain(m) -> Array:
	var calls: Array = m._x_log.duplicate()
	m._x_log.clear()
	for s in m.game.said:
		calls.append(["say", s[0], s[1]])
	m.game.said.clear()
	return calls


func run(w) -> void:
	if not _build():
		return
	var m = _new_mode()
	var cfgs: Array = []
	for c in m.ROUNDS_CFG:
		cfgs.append([c.arms, c.w0, c.step, c.cap, c.rev, c.name])
	w.write_case("consts", SRC, [{"id": "consts", "in": {}, "out": {"arm_r": m.ARM_R, "yard_r": m.YARD_R, "hub_r": m.HUB_R,
		"hub_h": m.HUB_H, "low_y": m.LOW_Y, "pipe_r": m.PIPE_R, "low_top": m.LOW_TOP, "high_y": m.HIGH_Y,
		"high_bot": m.HIGH_BOT, "body_r": m.BODY_R, "half_h": m.HALF_H, "step": m.STEP, "overtime": m.OVERTIME,
		"ot_step": m.OT_STEP, "ot_add": m.OT_ADD, "ot_cap": m.OT_CAP, "grace": m.GRACE, "buzzer_step": m.BUZZER_STEP,
		"buzzer_add": m.BUZZER_ADD, "buzzer_cap": m.BUZZER_CAP, "warn": m.WARN, "spin_accel": m.SPIN_ACCEL,
		"out_delay": m.OUT_DELAY, "porch": Cut.v3(m.PORCH), "rounds_cfg": cfgs, "puddles": m.PUDDLES,
		"bot_names": m.BOT_NAMES, "round_time": m.round_time, "kill_y": m.kill_y}}])

	var items: Array = []
	for n in range(1, 17):
		m = _new_mode()
		for k in n:
			m._x_every.append(100 + k)
		for i in n:
			items.append({"id": "n=%d i=%d" % [n, i], "in": {"n": n, "i": i}, "out": {"pos": Cut.v3(m.round_spawn(100 + i, i))}})
	w.write_case("spawn", SRC, items)

	items = []
	for arms in ["low", "low2", "lowhigh", "high", "", "bogus"]:
		m = _new_mode()
		m.cfg = {"arms": arms, "name": "N" + arms} if arms != "" else {}
		m.round_n = arms.length() + 1
		items.append({"id": "arms " + arms, "in": {"arms": arms, "has": arms != "", "round_n": m.round_n},
			"out": {"arms": m._arms(), "banner": m.round_banner()}})
	w.write_case("arms", SRC, items)

	var g := RandomNumberGenerator.new()
	g.seed = 5150
	items = []
	for k in 400:
		m = _new_mode()
		m.ang = g.randf_range(-PI, PI)
		m.omega = g.randf_range(-5.0, 5.0) if k % 10 != 0 else g.randf_range(-0.3, 0.3)
		var phi := g.randf_range(-PI, PI)
		var a: Array = [[0.0, false], [PI, true]][g.randi_range(0, 1)]
		items.append({"id": "eta#%d" % k, "in": {"ang": m.ang, "omega": m.omega, "phi": phi, "a": a},
			"out": {"eta": m._eta(phi, a)}})
	w.write_case("eta", SRC, items)

	items = []
	for sc in 22:
		items.append(_session(g, sc))
	w.write_case("sessions", SRC, items)

	items = []
	for ci in 3:
		for variant in 4:
			m = _new_mode()
			m.cfg = m.ROUNDS_CFG[ci]
			m.target_w = float(m.cfg.w0)
			m._clock = 0.0
			var ot_at: float = [999.0, 30.0, 47.0, 70.0][variant]
			var dts: Array = []
			var steps: Array = []
			while m._clock < 90.0:
				var dt: float = [0.25, 0.2, 0.5, 0.15][variant] + g.randf_range(0.0, 0.05)
				if not m.overtime and m._clock >= ot_at:
					m.overtime = true
					m.overtime_begin([])
					dts.append(-1.0)
				dts.append(dt)
				m._clock += dt
				m._tick_dt = dt
				m._schedule_tick()
				steps.append([m.target_w, m.spin_dir, m._events, m._next_t, m._ot_first, m._warned, m._next_kind, m._buzz_t,
					m.game.said.duplicate(), m.cfg.arms, m.cfg.rev, m._x_arms])
				m.game.said.clear()
			items.append({"id": "schedule %s ot=%s" % [m.ROUNDS_CFG[ci].name, ot_at], "in": {"round": ci + 1, "dts": dts},
				"out": {"steps": steps}})
	w.write_case("schedule", SRC, items)

	items = []
	for k in 400:
		items.append(_bot_item(g, k))
	w.write_case("bots", SRC, items)

	items = []
	for o in [false, true]:
		for el in [false, true]:
			for pend in [false, true]:
				for ph in ["play", "post", "countdown"]:
					m = _new_mode()
					var p = m.FakeP.new()
					p.peer_id = 5
					p.eliminated = el
					if o:
						m.out[5] = true
					if pend:
						m._pending[5] = 1.0
					m.phase = ph
					items.append({"id": "out=%s el=%s pend=%s %s" % [o, el, pend, ph],
						"in": {"out": o, "eliminated": el, "pending": pend, "phase": ph}, "out": {"msg": m.unstuck_allowed(p)}})
	w.write_case("unstuck", SRC, items)


func _rand_pos(g: RandomNumberGenerator) -> Vector3:
	var r := g.randf_range(0.0, 8.6) if g.randf() < 0.95 else g.randf_range(0.0, 0.5)
	var a := g.randf_range(-PI, PI)
	var y := 1.0 if g.randf() < 0.55 else g.randf_range(0.9, 2.4)
	if g.randf() < 0.02:
		y = -2.5
	return (Vector3(cos(a) * r, y, sin(a) * r) * 32.0).round() / 32.0


func _session(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = _new_mode()
	var s := 7000 + sc
	seed(s)
	var n_pl := g.randi_range(0, 10) if sc > 0 else 0
	var round_n := g.randi_range(1, 4)
	var roster: Array = []
	for k in n_pl:
		var pid := 30 + k
		var kind := g.randi_range(0, 3)   # 0 roster name, 1 body name only, 2 body without a name, 3 in everyone() but no body
		var nm := "Pl%d" % g.randi_range(0, 99)
		var pos := _rand_pos(g)
		roster.append([pid, kind, nm, Cut.v3(pos)])
		m._x_every.append(pid)
		if kind == 0:
			m.Net.players[pid] = {"name": nm}
		if kind != 3:
			_add_body(m, pid, pos, nm if kind == 1 else "")
		m._x_skill[pid] = 0.5
	m.round_n = round_n
	m.setup_round(round_n)
	var ops: Array = []
	var steps: Array = []
	steps.append({"calls": _drain(m), "state": _state(m)})
	var nticks := g.randi_range(100, 300)
	var vel := {}
	for t in nticks:
		var op: Array
		var roll := g.randf()
		var pids: Array = m.game.players_by_peer.keys()
		if roll < 0.02 and pids.size() >= 2:
			var a: int = pids[g.randi_range(0, pids.size() - 1)]
			var b: int = pids[g.randi_range(0, pids.size() - 1)]
			op = ["slap", a, b]
			m.on_slap(m.game.players_by_peer[a], m.game.players_by_peer[b])
		elif roll < 0.025 and pids.size() >= 1:
			var a: int = pids[g.randi_range(0, pids.size() - 1)]
			op = ["fell", a]
			m.on_player_fell(m.game.players_by_peer[a])
		elif roll < 0.03:
			var pid: int = 60 + t
			var pos := _rand_pos(g)
			op = ["join", pid, Cut.v3(pos)]
			m._x_every.append(pid)
			_add_body(m, pid, pos, "J%d" % t)
			m.on_player_spawned(m.game.players_by_peer[pid])
		elif roll < 0.033 and not m.overtime:
			op = ["ot"]
			m.overtime = true
			op.append(m.overtime_begin([]))
		elif roll < 0.04:
			op = ["phase", ["play", "post", "countdown"][g.randi_range(0, 2)]]
			m.phase = op[1]
		else:
			# one server tick: bodies move first (physics), then round_tick (only in "play"), _spin_tick, _pending_tick
			var dt := 1.0 / 60.0 if g.randf() < 0.6 else g.randf_range(0.05, 0.2)
			var moves: Array = []
			for pid in pids:
				var p = m.game.players_by_peer[pid]
				var v: Vector3 = vel.get(pid, Vector3.ZERO)
				v = (v + Vector3(g.randf_range(-1, 1), 0, g.randf_range(-1, 1)) * 0.5).limit_length(4.0)
				vel[pid] = v
				var np: Vector3 = p.global_position + v * float(dt)
				if g.randf() < 0.05:
					np.y = g.randf_range(0.9, 2.4)
				elif g.randf() < 0.1:
					np.y = 1.0
				np = (np * 32.0).round() / 32.0   # short numbers in the JSON (exact in binary)
				p.global_position = np
				moves.append([pid, Cut.v3(np)])
			op = ["tick", dt, moves]
			if m.phase == "play":
				m.round_tick(dt)
			m._spin_tick(dt)
			m._pending_tick(dt)
		ops.append(op)
		var st := {"calls": _drain(m)}
		for c in st.calls:
			if c[0] == "end":
				m.phase = "post"   # (the round machine ends the round; the export continues in "post")
		if op[0] != "tick" or t % 10 == 0 or not st.calls.is_empty() or t == nticks - 1:
			st["state"] = _state(m)
		steps.append(st)
	return {"id": "session#%d seed=%d players=%d round=%d" % [sc, s, n_pl, round_n],
		"in": {"seed": s, "round_n": round_n, "roster": roster, "ops": ops}, "out": {"steps": steps}}


func _bot_item(g: RandomNumberGenerator, k: int) -> Dictionary:
	var m = _new_mode()
	m.cfg = m.ROUNDS_CFG[g.randi_range(0, 2)]
	m.ang = g.randf_range(-PI, PI)
	m.omega = g.randf_range(-5.0, 5.0) if g.randf() < 0.9 else 0.1
	m.phase = ["play", "play", "play", "post", "countdown"][g.randi_range(0, 4)]
	m.overtime = g.randf() < 0.2
	var bodies: Array = []
	var n := g.randi_range(1, 6)
	for j in n:
		var pid := 40 + j
		var pos := Vector3(g.randf_range(-7.0, 7.0), 1.0 if g.randf() < 0.8 else g.randf_range(1.0, 2.0), g.randf_range(-7.0, 7.0))
		if j > 0 and g.randf() < 0.5:
			var b0: Vector3 = m.game.players_by_peer[40].global_position
			pos = b0 + Vector3(g.randf_range(-1.3, 1.3), 0, g.randf_range(-1.3, 1.3))
		if k % 37 == 0 and j == 0:
			pos = Vector3(0.05, 1.0, 0.0)
		_add_body(m, pid, pos, "")
		var p = m.game.players_by_peer[pid]
		p.slap_cd = 0.0 if g.randf() < 0.7 else 0.3
		var out := g.randf() < 0.15
		if out:
			m.out[pid] = true
		bodies.append([pid, Cut.v3(pos), p.slap_cd, out])
	var pid := 40 if g.randf() < 0.95 else 99
	var skill := g.randf_range(0.35, 1.0)
	m._x_skill[pid] = skill
	var t := g.randf_range(0.0, 120.0)
	var d: Dictionary = m.bot_input(pid, t)
	var fr = null
	if not d.is_empty():
		fr = {"m": Cut.v2(d.get("m", Vector2.ZERO)), "r": Cut.v2(d.get("r", Vector2.ZERO)),
			"a": Cut.v3(d.get("a", Vector3(0, 0, -1))), "b": int(d.get("b", 0))}
	return {"id": "bot#%d" % k, "in": {"cfg": m.cfg.name, "ang": m.ang, "omega": m.omega, "phase": m.phase,
		"overtime": m.overtime, "bodies": bodies, "pid": pid, "skill": skill, "t": t}, "out": {"frame": fr}}
