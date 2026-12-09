extends RefCounted
## Golden cases: the pure parts of games/fuse_box/game.gd (C#: port/core/Modes/FuseBox/FuseRules.cs,
## tests: port/tests/Modes/FuseBox/FuseRules*Tests.cs).
##   consts:   tunables and the PANELS table.
##   geo:      p_n, p_r, p_yaw, lever_pos, bleacher_spot, stand_spot, in_pit, panels_needed, _sw_of.
##   sessions: 24 seeded rounds: setup_round (queue shuffle, panels, switch counts, the bad switch draws), then ticks:
##             switch presses through on_button / button_enabled (right and wrong players, flipped and bogus
##             switches), round_tick (panels: waiting, turns, too slow, resolve, zaps, resets; waking panels; the round
##             end and the shared double zap), _fence_tick (bleachers vs the pit, zap flights), the buzzer's
##             overtime_begin, falls and late joiners, timeout_winners / overtime_pick / unstuck_allowed at the end.
##             After every op the panels and the rest of the state, and every engine call in order.
## Built from the real source with tools/port_export/_cut.gd (game.gd does not compile under --script). Shims:
## _send_state / _broadcast_zap / _place_slots (network and lever nodes), labs, everyone() and the round machine's
## phase / round_left / overtime come from the scenario.

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://games/fuse_box/game.gd"
const SRC := "games/fuse_box/game.gd"

const CONSTS := ["HALF_X", "HALF_Z", "WALL_H", "MAX_SW", "SPACING", "LEVER_Y", "FACE", "PANEL_W", "KNOB_OUT", "WALL_Z",
	"TURN_T", "BIG_TURN_T", "BIG_AT", "OT_SW", "OT_TURN_T", "SURGE_T", "SURGE_AT", "RESOLVE_T", "SAFE_T", "ZAP_T", "ZAP_HOLD",
	"LAB_SOLO", "LAB_ENDLESS", "PANELS", "BOT_NAMES"]
const VARS := ["panels", "queue", "out", "prev_b", "_last_turn", "hold", "bot_target", "bot_think", "_clock", "_send_t",
	"_zap_n", "_first_zap_done", "safe_flips", "fried", "first_out", "too_slow", "_round_lens", "_turns", "_fenced", "_zaps",
	"round_safe", "_zapped_tick", "_doubles", "_ot_rounds", "_presses", "_refused", "my_bots", "_lab_free"]
const FUNCS := ["_init", "p_n", "p_r", "p_yaw", "lever_pos", "_flat", "round_spawn", "bleacher_spot", "stand_spot",
	"in_pit", "panels_needed", "sw_count", "setup_round", "_reset_panel", "alive_ids", "timeout_winners", "turn_len",
	"overtime_begin", "overtime_pick", "round_tick", "_panel_tick", "_wake_panels", "_next_player", "_unflipped", "_flip",
	"_sw_of", "button_enabled", "on_button", "_send_to_panel", "_fence_tick", "_bleacher_for", "_turn_panel", "_zap", "_nm",
	"on_player_fell", "on_player_spawned", "unstuck_allowed"]

const SHIMS := """
class FakeP:
	var peer_id := 0
	var pname := ""
	var global_position := Vector3.ZERO
	var eliminated := false
	var facing := Vector3.ZERO
	var mass := 1.0
	var eid := 0
	var _x_log: Array = []
	func knock(t: float) -> void:
		_x_log.append(["knock", peer_id, t])
	func apply_central_impulse(v: Vector3) -> void:
		_x_log.append(["imp", peer_id, [v.x, v.y, v.z]])


class FakeNet:
	var players := {}
	var lab := ""


class FakeGame:
	var players_by_peer := {}
	var inputs := {}
	var _x_log: Array = []
	func announce(text: String, big := false) -> void:
		_x_log.append(["say", text, big])
	func fx(_k: String, _p: Vector3, _s := 1.0) -> void:
		pass


var Net: FakeNet = FakeNet.new()
var game: FakeGame = FakeGame.new()
var round_time := 0.0
var cam_dist := 0.0
var cam_pitch := 0.0
var spawn_center := Vector3.ZERO
var kill_y := 0.0
var phase := "play"
var overtime := false
var round_left := 75.0
var round_n := 1
var _x_every: Array = []


func _init_super() -> void:
	pass


func everyone() -> Array:
	return _x_every.duplicate()


func respawn(p, where = null) -> void:
	game._x_log.append(["respawn", p.peer_id, [where.x, where.y, where.z]])
	p.global_position = where   # (the body is moved: the next fence check sees it there)


func end_round(winners: Array) -> void:
	game._x_log.append(["end", winners.duplicate()])
	phase = "post"   # (round_mode end_round)


func _send_state() -> void:
	pass


func _place_slots() -> void:
	pass


func _broadcast_zap(_k: int, _i: int, _eid: int) -> void:
	pass


func _lab_tick(_dt: float) -> void:
	pass


func _double_lab() -> void:
	pass


func _spawn_my_bots(_n: int) -> void:
	pass


func _arg(_name: String) -> String:
	return ""
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS, "swaps": {
		"_init": [["super._init()", "_init_super()"]]}})
	var enum_src := c.need(Cut.decl(FileAccess.get_file_as_string(PATH), "enum", "St"), "enum St")
	var mode_src := c.cut("res://scripts/modes/mode.gd", {"funcs": ["players", "bump", "pname_of"]})
	S = c.build("fuse_box", ["extends RefCounted", SHIMS, enum_src, body, mode_src])
	return S != null


static func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out


func _drain(m) -> Array:
	var calls: Array = m.game._x_log.duplicate()
	m.game._x_log.clear()
	return calls


func _qv(v: Vector3) -> Vector3:
	return (v * 32.0).round() / 32.0


func run(w) -> void:
	if not _build():
		return
	var m = S.new()
	var out := {}
	for c in CONSTS:
		var v = m.get(c)
		if c == "PANELS":
			v = v.map(func(p): return [Cut.v3(p.o), Cut.v3(p.n), p.name])
		out[c.to_lower()] = v
	out["round_time"] = m.round_time
	w.write_case("consts", SRC, [{"id": "consts", "in": {}, "out": out}])

	var items: Array = []
	for k in 3:
		items.append({"id": "panel %d" % k, "in": {"op": "panel", "k": k}, "out": {"v": [Cut.v3(m.p_n(k)), Cut.v3(m.p_r(k)), m.p_yaw(k),
			Cut.v3(m.stand_spot(k))]}})
		for n in range(1, 8):
			for i in n:
				items.append({"id": "lever %d %d/%d" % [k, i, n], "in": {"op": "lever", "k": k, "i": i, "n": n}, "out": {"v": Cut.v3(m.lever_pos(k, i, n))}})
	for i in 20:
		items.append({"id": "bleacher %d" % i, "in": {"op": "bleacher", "i": i}, "out": {"v": Cut.v3(m.bleacher_spot(i))}})
	for a in range(0, 17):
		items.append({"id": "need %d" % a, "in": {"op": "need", "n": a}, "out": {"v": m.panels_needed(a)}})
	for z in [2.0, 2.39, 2.4, 2.41, 5.0]:
		items.append({"id": "pit %s" % z, "in": {"op": "pit", "z": z}, "out": {"v": m.in_pit(Vector3(0, 1, z))}})
	for bid in ["sw.0.1", "sw.2.6", "sw.1", "xx.0.1", "sw.a.b", "sw.1.2.3", "", "sw.-1.0", "sw.3.0"]:
		var v: Vector2i = m._sw_of(bid)
		items.append({"id": "swof %s" % bid, "in": {"op": "swof", "bid": bid}, "out": {"v": [v.x, v.y]}})
	w.write_case("geo", SRC, items)

	var g := RandomNumberGenerator.new()
	g.seed = 1635
	items = []
	for sc in 20:
		items.append(_session(g, sc))
	w.write_case("sessions", SRC, items)


func _state(m) -> Dictionary:
	var ps: Array = []
	for P in m.panels:
		ps.append([P.on, P.n, P.bad, P.flipped.duplicate(), P.pid, P.t, P.get("tt", -1.0), P.stage, P.st, P.lever, P.by, P.get("msg", "")])
	var bodies: Array = []
	for pid in m.game.players_by_peer:
		var p = m.game.players_by_peer[pid]
		bodies.append([pid, p.eliminated, Cut.v3(p.facing)])
	return {"panels": ps, "queue": m.queue.duplicate(), "out": m.out.keys(), "hold": _pairs(m.hold), "last_turn": _pairs(m._last_turn),
		"think": _pairs(m.bot_think), "clock": m._clock, "first_zap": m._first_zap_done, "safe": _pairs(m.safe_flips),
		"fried": _pairs(m.fried), "first_out": _pairs(m.first_out), "slow": _pairs(m.too_slow), "turns": m._turns,
		"fenced": m._fenced, "zaps": m._zaps, "round_safe": _pairs(m.round_safe), "doubles": m._doubles, "ot": m._ot_rounds,
		"presses": m._presses, "lens": m._round_lens.duplicate(), "phase": m.phase, "bodies": bodies}


func _session(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var s := 1600 + sc
	seed(s)
	var rows: Array = []
	var n := g.randi_range(1, 12)
	for j in n:
		var p = m.FakeP.new()
		p.peer_id = 40 + j
		var kind := g.randi_range(0, 2)
		var nm := "F%d" % j
		p.pname = nm if kind == 1 else ""
		p.global_position = m.bleacher_spot(j)
		p._x_log = m.game._x_log
		m.game.players_by_peer[p.peer_id] = p
		if kind == 0:
			m.Net.players[p.peer_id] = {"name": nm}
		if g.randf() < 0.95:
			m._x_every.append(p.peer_id)
		rows.append([p.peer_id, kind, nm, m._x_every.has(p.peer_id)])
	var rt: float = [75.0, 20.0, 8.0][sc % 3]
	m.round_left = rt
	m.setup_round(1)
	var steps: Array = [{"calls": _drain(m), "state": _state(m)}]
	var ops: Array = []
	for k in g.randi_range(200, 450):
		var dt := 1.0 / 60.0 if g.randf() < 0.4 else g.randf_range(0.05, 0.3)
		var op := {"dt": dt}
		m.round_left = maxf(0.0, m.round_left - dt)
		op["rl"] = m.round_left
		if m.round_left <= 0.0 and not m.overtime and m.phase == "play" and m.alive_ids().size() >= 2 and g.randf() < 0.5:
			m.overtime = true
			op["ot"] = true
			m.overtime_begin([])
		var presses: Array = []
		for kk in m.panels.size():
			var P: Dictionary = m.panels[kk]
			if P.on and P.stage == m.St.TURN and g.randf() < 0.25:
				var who: int = P.pid if g.randf() < 0.85 else m._x_every[g.randi_range(0, m._x_every.size() - 1)] if not m._x_every.is_empty() else 0
				var bid := "sw.%d.%d" % [kk, g.randi_range(0, int(P.n))]
				presses.append([who, bid])
				m.on_button(who, bid)
		if g.randf() < 0.02:
			var bid: String = ["sw.9.0", "nope", "sw.0.x"][g.randi_range(0, 2)]
			presses.append([40, bid])
			m.on_button(40, bid)
		op["presses"] = presses
		var pos: Array = []
		for pid in m.game.players_by_peer:
			var p = m.game.players_by_peer[pid]
			var r := g.randf()
			if r < 0.05:
				p.global_position = _qv(Vector3(g.randf_range(-7, 7), 1.0, g.randf_range(-6, 2)))   # in the pit
			elif r < 0.08:
				p.global_position = _qv(Vector3(g.randf_range(-7, 7), -2.0, g.randf_range(-6, 6)))   # fell
			elif r < 0.3:
				p.global_position = _qv(Vector3(g.randf_range(-7, 7), 1.0, g.randf_range(2.6, 6)))   # bleachers
			pos.append(Cut.v3(p.global_position))
		op["pos"] = pos
		var ev := g.randf()
		if ev < 0.005:
			var pid: int = rows[g.randi_range(0, rows.size() - 1)][0]
			op["fell"] = pid
			m.on_player_fell(m.game.players_by_peer[pid])
		elif ev < 0.008:
			var pid: int = rows[g.randi_range(0, rows.size() - 1)][0]
			op["spawned"] = pid
			m.on_player_spawned(m.game.players_by_peer[pid])
		if m.phase == "play":
			m.round_tick(dt)
		m._fence_tick(dt)
		ops.append(op)
		var calls := _drain(m)
		var st := {"calls": calls}
		var big := not presses.is_empty()
		for c in calls:
			if c[0] != "respawn":
				big = true
		if k % 10 == 0 or big:
			st["state"] = _state(m)
		steps.append(st)
		if m.phase != "play" and g.randf() < 0.2:
			break
	var un: Array = []
	for pid in m.game.players_by_peer:
		un.append(m.unstuck_allowed(m.game.players_by_peer[pid]))
	return {"id": "session#%d seed=%d players=%d" % [sc, s, n], "in": {"seed": s, "rows": rows, "round_time": rt, "ops": ops},
		"out": {"steps": steps, "end": {"timeout": m.timeout_winners(), "pick": m.overtime_pick(m._x_every), "unstuck": un,
			"lens": m._round_lens.duplicate()}}}
