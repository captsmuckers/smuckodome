extends RefCounted
## Golden cases: the pure parts of games/patio_panic/game.gd (C#: port/core/Modes/PatioPanic/PatioRules.cs,
## tests: port/tests/Modes/PatioPanic/PatioRules*Tests.cs).
##   consts:   tunables, COLS names, SHAPES, BOT_NAMES.
##   grid:     _grid_for, _headcount, _tile_pos, _tile_at (every boundary), round_spawn, colours_now / warn_time /
##             calm_time, _hash01, overtime_center, voice_fx's "muffled" test.
##   pick:     _pick_call over random decks (global randi: seeded per item).
##   squeeze:  _squeeze(keep) over random decks (global randi), with _reskin recorded.
##   bots:     bot_input(pid, t) (BotBrain.skill is an input).
##   bump:     on_slap -> _light_bump, then _bump_tick for a few ticks (velocities as inputs).
##   sessions: 24 seeded rounds: setup_round (the deck deal: bag.shuffle), then server ticks (round_tick in "play":
##             the call cycle, the judgement, falls, splash-outs, the round end; then _tiles_tick, _bump_tick,
##             _pending_tick), with slaps, falls, joins, phase changes and the buzzer's overtime_begin. After every
##             op the whole rules state and the calls made (announce, respawn, reskin, flags, creak pitch, impulses,
##             end_round) in order.
## Built from the real source with tools/port_export/_cut.gd. Engine-only pieces are shims: _board_parts (visual
## parts), _set_flags (logs the colour shown), _reskin (logs [i, colour, position] and sets tcol), the lab hooks.

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://games/patio_panic/game.gd"
const SRC := "games/patio_panic/game.gd"

const CONSTS := ["T", "BOARD_H", "POOL_H", "WATER_Y", "FLOOR_Y", "DOWN_Y", "OUT_Y", "DOWN_HOLD", "RISE", "FALL_G",
	"OUT_DELAY", "LOUNGE", "COLS", "SLAP_V", "SLAP_UP", "BUMP_V", "BUMP_T", "BUMP_UP", "EDGE_KEEP", "IDLE_FLAG",
	"JUDGE_T", "SQUEEZE_AT", "SQUEEZE_SAFE", "OT_WARN", "OT_CALM", "SHAPES", "BOT_NAMES"]
const VARS := ["grid", "tiles", "tcol", "tstate", "tt", "flags", "call_col", "cyc", "cyc_t", "calls", "_clock", "out",
	"_pending", "_fell_now", "last_shove", "shoves_in", "survived", "first_in", "my_bots", "_bt", "_timeouts",
	"_calls_total", "_outs_total", "_lab_a", "_lab_b", "_bumps", "_prev_call", "_judge_t", "_repeats", "_squeeze_max",
	"_ot_rounds", "_ot_board", "_judged"]
const FUNCS := ["_init", "_grid_for", "_headcount", "_tile_pos", "_tile_at", "round_spawn", "setup_round", "colours_now",
	"warn_time", "calm_time", "_pick_call", "round_tick", "_cycle_tick", "_squeeze", "_judge_tick", "_tiles_tick",
	"_reset_boards", "_flag", "_pending_tick", "_to_lounge", "_out_tick", "_splash_out", "pname_of", "alive_ids",
	"voice_fx", "timeout_winners", "overtime_begin", "overtime_center", "bench_spot", "on_player_fell",
	"on_player_spawned", "on_slap", "_light_bump", "_bump_tick", "_hash01", "bot_input"]

const SHIMS := """
class FakeP:
	var peer_id := 0
	var pname := ""
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var facing := Vector3.ZERO
	var knocked := 0.0
	var eliminated := false
	var slap_cd := 0.0
	var mass := 1.0
	var _x_log: Array = []
	func apply_central_impulse(v: Vector3) -> void:
		_x_log.append(["imp", peer_id, [v.x, v.y, v.z]])


class FakeEnt:
	var eid := 0
	var net_flags := 0
	var global_transform := Transform3D()


class FakeNet:
	var players := {}
	var lab := ""
	var dedicated := true


class FakeGame:
	var players_by_peer := {}
	var inputs := {}
	var _x_log: Array = []
	func announce(text: String, big := false) -> void:
		_x_log.append(["say", text, big])
	func fx(_k: String, _p: Vector3, _s := 1.0) -> void:
		pass
	func sfx(_k: String, _p: Vector3, _v := 1.0, pitch := 1.0) -> void:
		_x_log.append(["sfx", pitch])
	func despawn(_eid: int) -> void:
		pass
	func spawn(_kind: String, _xf, _data: Dictionary):
		return FakeEnt.new()


var Net: FakeNet = FakeNet.new()
var game: FakeGame = FakeGame.new()
var round_time := 0.0
var cam_dist := 0.0
var cam_pitch := 0.0
var spawn_center := Vector3.ZERO
var kill_y := 0.0
var phase := "play"
var overtime := false
var sudden_death := false
var round_n := 1
var _x_every: Array = []
var _x_skill := {}


func everyone() -> Array:
	return _x_every.duplicate()


func respawn(p, where = null) -> void:
	game._x_log.append(["respawn", p.peer_id, [where.x, where.y, where.z]])


func end_round(winners: Array) -> void:
	game._x_log.append(["end", winners.duplicate()])


func _board_parts(_ci: int) -> Array:
	return []


func _set_flags(ci: int) -> void:
	game._x_log.append(["flags", ci])


func _reskin(i: int, ci: int, pos: Vector3) -> void:
	game._x_log.append(["reskin", i, ci, [pos.x, pos.y, pos.z]])
	tcol[i] = ci
	tiles[i] = FakeEnt.new()


func _spawn_my_bots(_n: int) -> void:
	pass


func _lab_call_tick() -> void:
	pass


func _lab_shove_tick(_dt: float) -> void:
	pass


func _lab_judge_tick() -> void:
	pass


func _skill_of(pid: int) -> float:
	return float(_x_skill.get(pid, 0.5))


func _m_voice_fx(_pid: int) -> String:
	return "base"
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS, "swaps": {
		"bot_input": [["BotBrain.skill(pid)", "_skill_of(pid)"]],
		"voice_fx": [["super(pid)", "_m_voice_fx(pid)"]]}})
	var mode_src := c.cut("res://scripts/modes/mode.gd", {"funcs": ["players", "bump"]})
	var round_src := c.cut("res://scripts/modes/round_mode.gd", {"funcs": ["overtime_pick"]})
	S = c.build("patio_panic", ["extends RefCounted", SHIMS, body, mode_src, round_src])
	return S != null


static func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out


func _add_body(m, pid: int, pos: Vector3, nm: String):
	var p = m.FakeP.new()
	p.peer_id = pid
	p.pname = nm
	p.global_position = pos
	p._x_log = m.game._x_log
	m.game.players_by_peer[pid] = p
	return p


func _drain(m) -> Array:
	var calls: Array = m.game._x_log.duplicate()
	m.game._x_log.clear()
	return calls


## A random deck (grid g): colours, states, times. Every board needs an entity for _flag / _tiles_tick.
func _deck(m, g: RandomNumberGenerator, gr: int, ncol: int, states := true) -> Dictionary:
	m.grid = gr
	m.tiles = []
	m.tcol = []
	m.tstate = []
	m.tt = []
	for i in gr * gr:
		m.tiles.append(m.FakeEnt.new())
		m.tcol.append(g.randi_range(0, ncol - 1))
		m.tstate.append(0 if not states or g.randf() < 0.7 else g.randi_range(0, 4))
		m.tt.append(0.0)
	return {"grid": gr, "tcol": m.tcol.duplicate(), "tstate": m.tstate.duplicate()}


func _q(v: Vector3) -> Vector3:
	return (v * 32.0).round() / 32.0


func run(w) -> void:
	if not _build():
		return
	var m = S.new()
	var cols: Array = []
	for c in m.COLS:
		cols.append(c[0])
	w.write_case("consts", SRC, [{"id": "consts", "in": {}, "out": {"t": m.T, "board_h": m.BOARD_H, "pool_h": m.POOL_H,
		"water_y": m.WATER_Y, "floor_y": m.FLOOR_Y, "down_y": m.DOWN_Y, "out_y": m.OUT_Y, "down_hold": m.DOWN_HOLD,
		"rise": m.RISE, "fall_g": m.FALL_G, "out_delay": m.OUT_DELAY, "lounge": Cut.v3(m.LOUNGE), "cols": cols,
		"slap_v": m.SLAP_V, "slap_up": m.SLAP_UP, "bump_v": m.BUMP_V, "bump_t": m.BUMP_T, "bump_up": m.BUMP_UP,
		"edge_keep": m.EDGE_KEEP, "judge_t": m.JUDGE_T, "squeeze_at": m.SQUEEZE_AT, "squeeze_safe": m.SQUEEZE_SAFE,
		"ot_warn": m.OT_WARN, "ot_calm": m.OT_CALM, "shapes": m.SHAPES, "bot_names": m.BOT_NAMES,
		"round_time": m.round_time, "kill_y": m.kill_y}}])

	var g := RandomNumberGenerator.new()
	g.seed = 6061
	var items: Array = []
	for n in range(0, 17):
		items.append({"id": "grid_for %d" % n, "in": {"op": "grid_for", "n": n}, "out": {"v": m._grid_for(n)}})
	for k in 30:
		m = S.new()
		m.sudden_death = g.randf() < 0.2
		m.round_n = g.randi_range(1, 3)
		var ev := g.randi_range(0, 10)
		var np := g.randi_range(0, 10)
		for j in ev:
			m._x_every.append(j + 1)
		for j in np:
			m.Net.players[j + 1] = {"name": "x"}
		items.append({"id": "headcount#%d" % k, "in": {"op": "headcount", "sd": m.sudden_death, "round_n": m.round_n,
			"every": ev, "roster": np}, "out": {"v": m._headcount()}})
	for gr in [5, 6, 7, 8]:
		m = S.new()
		m.grid = gr
		for i in gr * gr:
			items.append({"id": "tile_pos g=%d i=%d" % [gr, i], "in": {"op": "tile_pos", "grid": gr, "i": i}, "out": {"v": Cut.v3(m._tile_pos(i))}})
		var edges: Array = []
		var o: float = gr * m.T * 0.5
		for x in [-o - 0.01, -o, -o + 0.01, -1.0, -0.001, 0.0, 0.001, 1.0, o - 0.01, o, o + 0.01]:
			for z in [-o, -0.5, 0.0, 2.0, o - 0.001, o]:
				edges.append(Vector3(x, 0.5, z))
		for k in 60:
			edges.append(Vector3(g.randf_range(-o - 1, o + 1), 0.5, g.randf_range(-o - 1, o + 1)))
		for p in edges:
			items.append({"id": "tile_at g=%d %s" % [gr, p], "in": {"op": "tile_at", "grid": gr, "p": Cut.v3(p)}, "out": {"v": m._tile_at(p)}})
	for n in range(0, 17):
		for i in range(0, maxi(n, 1)):
			m = S.new()
			for j in n:
				m._x_every.append(j + 1)
			m.round_n = 2
			items.append({"id": "spawn n=%d i=%d" % [n, i], "in": {"op": "spawn", "n": n, "i": i}, "out": {"v": Cut.v3(m.round_spawn(1, i))}})
	for k in 25:
		items.append({"id": "times k=%d" % k, "in": {"op": "times", "k": k}, "out": {"v": [m.colours_now(k), m.warn_time(k), m.calm_time(k)]}})
	for k in 200:
		var a := g.randf_range(-500.0, 500.0) if k > 0 else 0.0
		items.append({"id": "hash01#%d" % k, "in": {"op": "hash01", "a": a}, "out": {"v": m._hash01(a)}})
	for k in 40:
		m = S.new()
		m.grid = [5, 6, 7, 8][k % 4]
		m._ot_board = g.randi_range(-1, m.grid * m.grid - 1)
		items.append({"id": "ot_center#%d" % k, "in": {"op": "ot_center", "grid": m.grid, "board": m._ot_board}, "out": {"v": Cut.v3(m.overtime_center())}})
	for k in 80:
		m = S.new()
		var pos := _q(Vector3(g.randf_range(-11, 11), g.randf_range(-2, 1.5), g.randf_range(-11, 11)))
		var has := g.randf() < 0.9
		if has:
			_add_body(m, 5, pos, "")
		items.append({"id": "voice#%d" % k, "in": {"op": "voice", "has": has, "p": Cut.v3(pos)}, "out": {"v": m.voice_fx(5)}})
	w.write_case("grid", SRC, items)

	items = []
	for k in 300:
		m = S.new()
		var s := 400 + k
		seed(s)
		var deck := _deck(m, g, [5, 6, 7, 8][g.randi_range(0, 3)], 6)
		if k % 25 == 0:
			for i in m.tcol.size():
				m.tcol[i] = 5   # nothing in play
			deck.tcol = m.tcol.duplicate()
		m.calls = g.randi_range(0, 12)
		m._prev_call = g.randi_range(-1, 5)
		items.append({"id": "pick#%d" % k, "in": {"seed": s, "deck": deck, "calls": m.calls, "prev": m._prev_call},
			"out": {"call": m._pick_call()}})
	w.write_case("pick", SRC, items)

	items = []
	for k in 200:
		m = S.new()
		var s := 900 + k
		seed(s)
		var deck := _deck(m, g, [5, 6, 7, 8][g.randi_range(0, 3)], 6)
		m.calls = g.randi_range(0, 12)
		m.call_col = g.randi_range(0, 5)
		m._squeeze_max = g.randi_range(0, 2)
		var keep := g.randi_range(1, 3)
		var sm0: int = m._squeeze_max
		m._squeeze(keep)
		items.append({"id": "squeeze#%d" % k, "in": {"seed": s, "deck": deck, "calls": m.calls, "call": m.call_col,
			"keep": keep, "squeeze_max": sm0},
			"out": {"tcol": m.tcol.duplicate(), "squeeze_max": m._squeeze_max, "ot_board": m._ot_board, "calls": _drain(m)}})
	w.write_case("squeeze", SRC, items)

	items = []
	for k in 400:
		items.append(_bot_item(g, k))
	w.write_case("bots", SRC, items)

	items = []
	for k in 60:
		m = S.new()
		m.grid = [5, 6, 7, 8][g.randi_range(0, 3)]
		var rows: Array = []
		for j in g.randi_range(2, 4):
			var pid := 10 + j
			var lim: float = m.grid * m.T * 0.5
			var pos := _q(Vector3(g.randf_range(-lim, lim), 1.0, g.randf_range(-lim, lim)))
			var p = _add_body(m, pid, pos, "")
			p.facing = _q(Vector3(g.randf_range(-1, 1), g.randf_range(-0.2, 0.2), g.randf_range(-1, 1))) if g.randf() < 0.9 else Vector3.ZERO
			p.knocked = 0.8
			rows.append([pid, Cut.v3(pos), Cut.v3(p.facing)])
		var a: int = rows[0][0]
		var b: int = rows[1][0]
		m._clock = g.randf_range(0, 30)
		var ops: Array = []
		var steps: Array = []
		m.on_slap(m.game.players_by_peer[a], m.game.players_by_peer[b])
		steps.append({"calls": _drain(m), "bumps": _bumps(m), "knocked": m.game.players_by_peer[b].knocked})
		for t in g.randi_range(3, 50):
			var dt := g.randf_range(0.01, 0.1)
			var vels: Array = []
			for r in rows:
				var p = m.game.players_by_peer[r[0]]
				p.linear_velocity = _q(Vector3(g.randf_range(-6, 6), g.randf_range(-1, 1), g.randf_range(-6, 6)))
				if g.randf() < 0.3:
					var lim: float = m.grid * m.T * 0.5
					p.global_position = _q(Vector3(g.randf_range(-lim, lim), 1.0, g.randf_range(-lim, lim)))
				vels.append([Cut.v3(p.global_position), Cut.v3(p.linear_velocity)])
			if g.randf() < 0.05:
				m.out[b] = true
				vels.append("out")
			ops.append([dt, vels])
			m._bump_tick(dt)
			var after: Array = []
			for r in rows:
				after.append(Cut.v3(m.game.players_by_peer[r[0]].linear_velocity))
			steps.append({"bumps": _bumps(m), "vels": after})
		items.append({"id": "bump#%d" % k, "in": {"grid": m.grid, "rows": rows, "a": a, "b": b, "clock": m._clock, "ops": ops},
			"out": {"steps": steps, "shove": [m.last_shove[b][0], m.last_shove[b][1]]}})
	w.write_case("bump", SRC, items)

	items = []
	for sc in 12:
		items.append(_session(g, sc))
	w.write_case("sessions", SRC, items)

	items = []
	for sc in 6:
		items.append(_cycle_run(g, sc))
	w.write_case("cycle", SRC, items)


## The call cycle alone over a long round (nobody on the deck, so it never ends): calls, squeezes from SQUEEZE_AT,
## the buzzer's one-board calls, board falls / rises / reskins.
func _cycle_run(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var s := 9500 + sc
	seed(s)
	var extra := g.randi_range(0, 12)
	for k in extra:
		m.Net.players[200 + k] = {"name": "R%d" % k}
	m.setup_round(1)
	var ot_at := g.randf_range(20.0, 90.0) if sc % 2 == 1 else 999.0
	var ops: Array = []
	var steps: Array = [{"calls": _drain(m), "state": _state(m)}]
	for t in 550:
		var dt := g.randf_range(0.05, 0.2)
		var ot := false
		if not m.overtime and m._clock >= ot_at:
			m.overtime = true
			m.overtime_begin([])
			ot = true
		ops.append([dt, ot])
		m._bt += dt
		m.round_tick(dt)
		m._tiles_tick(dt)
		var st := {"calls": _drain(m)}
		if t % 20 == 0:
			st["state"] = _state(m)
		steps.append(st)
	return {"id": "cycle#%d seed=%d" % [sc, s], "in": {"seed": s, "extra": extra, "ops": ops}, "out": {"steps": steps}}




func _bumps(m) -> Array:
	var out: Array = []
	for pid in m._bumps:
		out.append([pid, Cut.v3(m._bumps[pid][0]), m._bumps[pid][1]])
	return out


func _bot_item(g: RandomNumberGenerator, k: int) -> Dictionary:
	var m = S.new()
	var deck := {}
	if g.randf() < 0.95:
		deck = _deck(m, g, [5, 6, 7, 8][g.randi_range(0, 3)], 6)
	m.call_col = g.randi_range(-1, 5)
	m.cyc = ["calm", "warn", "drop", "rise"][g.randi_range(0, 3)]
	m.cyc_t = g.randf_range(0.0, 3.0)
	m.calls = g.randi_range(0, 12)
	m.phase = ["play", "play", "play", "post"][g.randi_range(0, 3)]
	var rows: Array = []
	var lim: float = m.grid * m.T * 0.5
	for j in g.randi_range(1, 5):
		var pid := 40 + j
		var pos := _q(Vector3(g.randf_range(-lim, lim), 1.0, g.randf_range(-lim, lim)))
		if j > 0 and g.randf() < 0.5:
			pos = m.game.players_by_peer[40].global_position + _q(Vector3(g.randf_range(-1.2, 1.2), 0, g.randf_range(-1.2, 1.2)))
		var p = _add_body(m, pid, pos, "")
		p.slap_cd = 0.0 if g.randf() < 0.7 else 0.3
		var o := g.randf() < 0.15
		if o:
			m.out[pid] = true
		rows.append([pid, Cut.v3(pos), p.slap_cd, o])
	var pid := 40 if g.randf() < 0.95 else 99
	var skill := g.randf_range(0.35, 1.0)
	m._x_skill[pid] = skill
	var t := g.randf_range(0.0, 120.0)
	var d: Dictionary = m.bot_input(pid, t)
	var fr = null
	if not d.is_empty():
		fr = {"m": Cut.v2(d.get("m", Vector2.ZERO)), "r": Cut.v2(d.get("r", Vector2.ZERO)),
			"a": Cut.v3(d.get("a", Vector3(0, 0, -1))), "b": int(d.get("b", 0))}
	return {"id": "bot#%d" % k, "in": {"deck": deck, "call": m.call_col, "cyc": m.cyc, "cyc_t": m.cyc_t, "calls": m.calls,
		"phase": m.phase, "rows": rows, "pid": pid, "skill": skill, "t": t}, "out": {"frame": fr}}


func _state(m) -> Dictionary:
	var lit: Array = []
	for e in m.tiles:
		lit.append(e.net_flags)
	var shove: Array = []
	for k in m.last_shove:
		shove.append([k, int(m.last_shove[k][0]), float(m.last_shove[k][1])])
	var bodies: Array = []
	for pid in m.game.players_by_peer:
		var p = m.game.players_by_peer[pid]
		bodies.append([pid, Cut.v3(p.linear_velocity), p.knocked, p.eliminated])
	return {"grid": m.grid, "tcol": m.tcol.duplicate(), "tstate": m.tstate.duplicate(), "tt": m.tt.duplicate(), "lit": lit,
		"call": m.call_col, "cyc": m.cyc, "cyc_t": m.cyc_t, "calls": m.calls, "clock": m._clock, "out": m.out.keys(),
		"pending": _pairs(m._pending), "fell": m._fell_now.duplicate(), "shove": shove, "shoves_in": _pairs(m.shoves_in),
		"survived": _pairs(m.survived), "first_in": _pairs(m.first_in), "bumps": _bumps(m), "prev_call": m._prev_call,
		"judge_t": m._judge_t, "repeats": m._repeats, "squeeze_max": m._squeeze_max, "ot_rounds": m._ot_rounds,
		"ot_board": m._ot_board, "judged": m._judged, "calls_total": m._calls_total, "outs_total": m._outs_total,
		"bodies": bodies}


func _session(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var s := 9100 + sc
	seed(s)
	var n_pl := g.randi_range(1, 12)
	var roster: Array = []
	m.round_n = g.randi_range(1, 2)
	var extra := g.randi_range(0, 3)   # roster-only names (round 1 headcount)
	for k in n_pl:
		var pid := 30 + k
		var kind := g.randi_range(0, 3)   # 0 roster name, 1 body name, 2 nameless body, 3 no body
		var nm := "Pl%d" % g.randi_range(0, 99)
		var pos := _q(Vector3(g.randf_range(-6, 6), 1.0, g.randf_range(-6, 6)))
		roster.append([pid, kind, nm, Cut.v3(pos)])
		m._x_every.append(pid)
		if kind == 0:
			m.Net.players[pid] = {"name": nm}
		if kind != 3:
			_add_body(m, pid, pos, nm if kind == 1 else "")
	for k in extra:
		m.Net.players[200 + k] = {"name": "R%d" % k}
	m.setup_round(m.round_n)
	var steps: Array = [{"calls": _drain(m), "state": _state(m)}]
	var ops: Array = []
	var nt := g.randi_range(100, 260)
	for t in nt:
		var op: Array
		var roll := g.randf()
		var pids: Array = m.game.players_by_peer.keys()
		if roll < 0.03 and pids.size() >= 2:
			var a: int = pids[g.randi_range(0, pids.size() - 1)]
			var b: int = pids[g.randi_range(0, pids.size() - 1)]
			var fac := _q(Vector3(g.randf_range(-1, 1), 0, g.randf_range(-1, 1)))
			m.game.players_by_peer[a].facing = fac
			op = ["slap", a, b, Cut.v3(fac)]
			m.on_slap(m.game.players_by_peer[a], m.game.players_by_peer[b])
		elif roll < 0.035 and pids.size() >= 1:
			var a: int = pids[g.randi_range(0, pids.size() - 1)]
			op = ["fell", a]
			m.on_player_fell(m.game.players_by_peer[a])
		elif roll < 0.04:
			var pid: int = 100 + t
			var pos := _q(Vector3(g.randf_range(-5, 5), 1.0, g.randf_range(-5, 5)))
			op = ["join", pid, Cut.v3(pos)]
			m._x_every.append(pid)
			_add_body(m, pid, pos, "J%d" % t)
			m.on_player_spawned(m.game.players_by_peer[pid])
		elif roll < 0.043 and not m.overtime:
			op = ["ot"]
			m.overtime = true
			m.overtime_begin([])
		elif roll < 0.05:
			op = ["phase", ["play", "play", "post", "countdown"][g.randi_range(0, 3)]]
			m.phase = op[1]
		else:
			var dt := 1.0 / 60.0 if g.randf() < 0.3 else g.randf_range(0.05, 0.25)
			var moves: Array = []
			var lim: float = m.grid * m.T * 0.5
			for pid in pids:
				var p = m.game.players_by_peer[pid]
				var np: Vector3 = p.global_position
				if g.randf() < 0.15:
					np = _q(Vector3(g.randf_range(-lim, lim), 1.0, g.randf_range(-lim, lim)))
				if g.randf() < 0.02:
					np.y = -1.0   # in the water
				if g.randf() < 0.01:
					np.x = lim + 2.0   # off the deck
				p.global_position = np
				p.linear_velocity = _q(Vector3(g.randf_range(-4, 4), 0, g.randf_range(-4, 4)))
				moves.append([pid, Cut.v3(np), Cut.v3(p.linear_velocity)])
			op = ["tick", dt, moves]
			m._bt += dt
			if m.phase == "play":
				m.round_tick(dt)
			m._tiles_tick(dt)
			m._bump_tick(dt)
			m._pending_tick(dt)
		ops.append(op)
		var calls := _drain(m)
		for c in calls:
			if c[0] == "end":
				m.phase = "post"
		var st := {"calls": calls}
		if op[0] != "tick" or t % 10 == 0 or not calls.is_empty() or t == nt - 1:
			st["state"] = _state(m)
		steps.append(st)
	return {"id": "session#%d seed=%d players=%d" % [sc, s, n_pl], "in": {"seed": s, "round_n": m.round_n,
		"roster": roster, "extra": extra, "ops": ops}, "out": {"steps": steps}}
