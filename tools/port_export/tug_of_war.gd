extends RefCounted
## Golden cases: the pure parts of scripts/modes/tug_of_war.gd (C#: port/core/Modes/TugOfWar/TugRules.cs,
## tests: port/tests/Modes/TugOfWar/TugRules*Tests.cs).
##   consts:   tunables.
##   misc:     _side, win_x(round_left), mallet_angle, _pile_spot, spawn_point (global randf_range: seeded),
##             _slot_of, _anchor_near.
##   yanks:    _yank + _apply_yanks over random rope / holder masses and steps (impulses recorded).
##   crews:    _resolve_crews over random beat crews (yanks, tape tearing, full-crew credits, announcements).
##   use:      _use(p, seg) over random tapes, segments and positions (tape / untape calls).
##   sessions: 24 seeded matches through the real server_tick (minus super.server_tick, the mallet, labs, _leash,
##             balloon stocking): round clock, countdown, heaves on and off the beat, Use, crews, yanks, scoring by
##             the flag (fixed random rope shifts), the clock's tie-breaks, _start_round. After every tick the state
##             and the calls (announce, respawn, freeze, rope rebuild, impulses, tape / untape) in order.
## Built from the real source with tools/port_export/_cut.gd (the mode does not compile under --script). Shims:
## _make_rope logs ["rope"] and does its one state line (`_tape = [{}, {}]`, tug_of_war.gd:212); _freeze_round logs
## ["freeze", on]; _held_rope returns the body's grab_target (a fake rope segment) or null.

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://scripts/modes/tug_of_war.gd"
const SRC := "scripts/modes/tug_of_war.gd"

const CONSTS := ["SEGS", "SEG_LEN", "WIN_X", "SD_WIN_X", "SD_FROM", "ROUND_TIME", "COUNTDOWN", "TAPE_REACH", "MUD_HALF",
	"STUMPS", "DRUM", "BEAT", "EARLY", "LATE", "HEAVE_NOW", "OFF_BEAT", "FULL_CREW", "YANK", "YANK_TIME", "LEG_DAMP",
	"LEASH_K", "LEASH_SLACK", "GRIP", "BIG_CREW", "TAPE_HP", "BALLOONS", "SPLASH", "MALLET_UP"]
const VARS := ["rope", "flag_idx", "points", "round_n", "_pause", "_prev_b", "_heaved", "_crew", "_crew_last", "_crew_ann",
	"beats", "crews", "soaks", "tapes", "rips", "stumps", "_tape", "round_left", "round_time", "wins_needed", "_countdown",
	"_round_beats", "win_lines", "_yanks", "_on_rope_t", "_clock", "_winner"]
const FUNCS := ["spawn_point", "_side", "win_x", "mallet_angle", "_pile_spot", "_start_round", "_slot_of", "_heave",
	"_yank", "_apply_yanks", "_resolve_crews", "_tear_tape", "_use", "_anchor_near", "server_tick", "hud"]

const SHIMS := """
class FakeP:
	var peer_id := 0
	var pname := ""
	var team := 0
	var global_position := Vector3.ZERO
	var mass := 1.0
	var grab_target = null
	var _x_log: Array = []
	func apply_central_impulse(v: Vector3) -> void:
		_x_log.append(["imp", "p", peer_id, v.x, v.y, v.z])


class FakeSeg:
	var idx := 0
	var eid := 0
	var global_position := Vector3.ZERO
	var mass := 4.0
	var _x_log: Array = []
	func apply_central_impulse(v: Vector3) -> void:
		_x_log.append(["imp", "seg", idx, v.x, v.y, v.z])


class FakeStump:
	var team := 0
	var global_position := Vector3.ZERO


class FakeNet:
	var players := {}
	var lab := ""


class FakeGame:
	var players_by_peer := {}
	var inputs := {}
	var entities := {}
	var _x_log: Array = []
	func announce(text: String, big := false) -> void:
		_x_log.append(["say", text, big])
	func fx(_k: String, _p: Vector3, _s := 1.0) -> void:
		pass
	func tape(a, b, by := 0) -> void:
		_x_log.append(["tape", a.idx, b.team, by])
	func untape(a, by := 0) -> void:
		_x_log.append(["untape", a.idx, by])


var Net: FakeNet = FakeNet.new()
var game: FakeGame = FakeGame.new()
var cam_dist := 0.0
var cam_pitch := 0.0
var title := "TUG OF WAR"
var blurb := ""
var time_left := 0.0
var allow_tape := false
var cam_focus := Vector3.ZERO
var teams := {}
var team_plan := {}


func _make_rope() -> void:
	game._x_log.append(["rope"])
	_tape = [{}, {}]


func _freeze_round(on: bool) -> void:
	game._x_log.append(["freeze", on])


func _held_rope(p):
	return p.grab_target


func respawn(p, where = null) -> void:
	game._x_log.append(["respawn", p.peer_id, [where.x, where.y, where.z]])


func _swing_mallet() -> void:
	pass


func _lab(_dt: float) -> void:
	pass


func _leash(_dt: float) -> void:
	pass


func _stock_balloons(_t: int) -> void:
	pass


func _super_tick(_dt: float) -> void:
	pass
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS, "swaps": {
		"server_tick": [["super.server_tick(dt)", "_super_tick(dt)"]]}})
	var mode_src := c.cut("res://scripts/modes/mode.gd", {"consts": ["TEAM_NAMES"],
		"funcs": ["players", "team_of", "team_players"]})
	S = c.build("tug_of_war", ["extends RefCounted", SHIMS, body, mode_src])
	return S != null


static func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out


## Calls in order. A run of rope impulses (_apply_yanks: every segment, then every holder, all along x) is written
## compactly as ["imps", segments, segment x, [[pid, x], ...]] once checked that every segment got the same push.
func _drain(m) -> Array:
	var calls: Array = []
	var run: Array = []
	for c in m.game._x_log + [["end_of_log"]]:
		if c[0] == "imp":
			run.append(c)
			continue
		if not run.is_empty():
			var segs := 0
			var sx = null
			var ps: Array = []
			var same := true
			for r in run:
				if r[4] != 0.0 or r[5] != 0.0:
					same = false
				if r[1] == "seg":
					segs += 1
					if sx == null:
						sx = r[3]
					elif r[3] != sx:
						same = false
				else:
					ps.append([r[2], r[3]])
			if same:
				calls.append(["imps", segs, sx, ps])
			else:
				calls.append_array(run)
			run = []
		if c[0] != "end_of_log":
			calls.append(c)
	m.game._x_log.clear()
	return calls


func _body(m, pid: int, team: int, pos: Vector3, mass := 1.0):
	var p = m.FakeP.new()
	p.peer_id = pid
	p.team = team
	p.global_position = pos
	p.mass = mass
	p._x_log = m.game._x_log
	m.game.players_by_peer[pid] = p
	m.teams[pid] = team
	return p


func _rope(m, shift: float) -> void:
	m.rope = []
	var x0: float = -(m.SEGS - 1) * m.SEG_LEN * 0.5
	for i in m.SEGS:
		var s = m.FakeSeg.new()
		s.idx = i
		s.global_position = Vector3(x0 + i * m.SEG_LEN + shift, 0.15, 0)
		s._x_log = m.game._x_log
		m.rope.append(s)


func _move_rope(m, shift: float) -> void:
	var x0: float = -(m.SEGS - 1) * m.SEG_LEN * 0.5
	for i in m.rope.size():
		m.rope[i].global_position = Vector3(x0 + i * m.SEG_LEN + shift, 0.15, 0)


func _stumps(m) -> void:
	for t in 2:
		var st = m.FakeStump.new()
		st.team = t
		st.global_position = m.STUMPS[t]
		m.stumps.append(st)


func _q(x: float) -> float:
	return roundf(x * 32.0) / 32.0


func run(w) -> void:
	if not _build():
		return
	var m = S.new()
	var out := {}
	for c in CONSTS:
		var v = m.get(c)
		if v is Vector3:
			v = Cut.v3(v)
		elif v is Array:
			v = v.map(func(x): return Cut.v3(x))
		out[c.to_lower()] = v
	out["flag_idx"] = m.flag_idx
	w.write_case("consts", SRC, [{"id": "consts", "in": {}, "out": out}])

	var g := RandomNumberGenerator.new()
	g.seed = 7117
	var items: Array = []
	for k in 80:
		var rl: float = g.randf_range(-2.0, 60.0) if k > 3 else [0.0, 15.0, 7.5, 60.0][k]
		m.round_left = rl
		items.append({"id": "win_x#%d" % k, "in": {"op": "win_x", "x": rl}, "out": {"v": m.win_x()}})
	for k in 60:
		var ph: float = g.randf_range(0.0, 1.0) if k > 2 else [0.0, 0.7, 1.0][k]
		items.append({"id": "mallet#%d" % k, "in": {"op": "mallet", "x": ph}, "out": {"v": m.mallet_angle(ph)}})
	for t in 2:
		items.append({"id": "side %d" % t, "in": {"op": "side", "t": t}, "out": {"v": m._side(t)}})
		for n in 4:
			items.append({"id": "pile %d %d" % [t, n], "in": {"op": "pile", "t": t, "n": n}, "out": {"v": Cut.v3(m._pile_spot(t, n))}})
	for k in 60:
		m = S.new()
		var s := 300 + k
		seed(s)
		var t := g.randi_range(0, 1)
		var idx := g.randi_range(0, 20)
		m.teams[5] = t
		items.append({"id": "spawn#%d" % k, "in": {"op": "spawn", "seed": s, "t": t, "idx": idx}, "out": {"v": Cut.v3(m.spawn_point(5, idx))}})
	for k in 40:
		m = S.new()
		var rows: Array = []
		for j in g.randi_range(1, 8):
			_body(m, 10 + j, g.randi_range(0, 1), Vector3.ZERO)
			rows.append([10 + j, m.teams[10 + j]])
		var pick: int = rows[g.randi_range(0, rows.size() - 1)][0]
		items.append({"id": "slot#%d" % k, "in": {"op": "slot", "rows": rows, "pid": pick}, "out": {"v": m._slot_of(m.game.players_by_peer[pick])}})
	for k in 80:
		m = S.new()
		if g.randf() < 0.9:
			_stumps(m)
		var t := g.randi_range(0, 1)
		var at := Vector3(_q(g.randf_range(-14, 14)), 0.15, _q(g.randf_range(-3, 1)))
		var a = m._anchor_near(t, at)
		items.append({"id": "anchor#%d" % k, "in": {"op": "anchor", "stumps": m.stumps.size(), "t": t, "at": Cut.v3(at)},
			"out": {"v": a.team if a != null else -1}})
	w.write_case("misc", SRC, items)

	items = []
	for k in 150:
		m = S.new()
		_rope(m, 0.0)
		var masses: Array = []
		for s in m.rope:
			s.mass = [4.0, 4.0, 3.5][g.randi_range(0, 2)]
			masses.append(s.mass)
		var holders: Array = []
		for j in g.randi_range(0, 6):
			var p = _body(m, 20 + j, j % 2, Vector3.ZERO, g.randf_range(60.0, 90.0))
			if g.randf() < 0.7:
				p.grab_target = m.rope[g.randi_range(0, m.SEGS - 1)]
			holders.append([20 + j, p.mass, p.grab_target != null])
		var ys: Array = []
		for j in g.randi_range(0, 4):
			var tt := g.randi_range(0, 1)
			var pw := g.randf_range(-0.2, 1.5)
			ys.append([tt, pw])
			m._yank(tt, pw)
		var dts: Array = []
		var steps: Array = []
		for j in g.randi_range(1, 4):
			var dt := g.randf_range(0.01, 0.2)
			dts.append(dt)
			m._apply_yanks(dt)
			var yk: Array = []
			for y in m._yanks:
				yk.append([y[0], y[1]])
			steps.append({"calls": _drain(m), "yanks": yk})
		items.append({"id": "yanks#%d" % k, "in": {"masses": masses, "holders": holders, "yanks": ys, "dts": dts}, "out": {"steps": steps}})
	w.write_case("yanks", SRC, items)

	items = []
	for k in 200:
		m = S.new()
		_rope(m, 0.0)
		var flag_ok := g.randf() < 0.9
		if not flag_ok:
			m.rope = []
		var rows: Array = []
		for j in g.randi_range(0, 8):
			_body(m, 30 + j, g.randi_range(0, 1), Vector3.ZERO)
			rows.append([30 + j, m.teams[30 + j]])
		m._clock = g.randf_range(0.0, 40.0)
		m._crew_ann = [g.randf_range(-5.0, 40.0), g.randf_range(-5.0, 40.0)]
		var ann0: Array = m._crew_ann.duplicate()
		var crew_in: Array = []
		for t in 2:
			var c := {}
			var ci: Array = []
			for j in g.randi_range(0, 3):
				var beat := g.randi_range(int(m._clock / m.BEAT) - 3, int(m._clock / m.BEAT) + 1)
				var on := {}
				var oi: Array = []
				for r in rows:
					if r[1] == t and g.randf() < 0.6:
						var wgt: float = [0.5, 1.0][g.randi_range(0, 1)]
						on[r[0]] = wgt
						oi.append([r[0], wgt])
				if oi.is_empty() and not rows.is_empty():
					on[rows[0][0]] = 1.0
					oi.append([rows[0][0], 1.0])
				if not oi.is_empty():
					c[beat] = on
					ci.append([beat, oi])
			m._crew[t] = c
			crew_in.append(ci)
		var tapes: Array = []
		for t in 2:
			if g.randf() < 0.4:
				var seg = m.rope[g.randi_range(0, m.rope.size() - 1)] if not m.rope.is_empty() else m.FakeSeg.new()
				var hp := g.randi_range(1, 6)
				m._tape[t] = {"seg": seg, "anchor": null, "hp": hp}
				tapes.append([seg.idx, hp])
			else:
				tapes.append(null)
		m._resolve_crews()
		var crew_out: Array = []
		for t in 2:
			var co: Array = []
			for b in m._crew[t]:
				co.append(b)
			crew_out.append(co)
		var yk: Array = []
		for y in m._yanks:
			yk.append([y[0], y[1]])
		var tp_out: Array = []
		for t in 2:
			tp_out.append(m._tape[t].get("hp", -1) if not m._tape[t].is_empty() else -1)
		items.append({"id": "crews#%d" % k, "in": {"flag": flag_ok, "rows": rows, "clock": m._clock,
			"crew_ann": ann0, "crew": crew_in, "tapes": tapes},
			"out": {"calls": _drain(m), "crew_left": crew_out, "crew_last": m._crew_last.duplicate(), "crew_ann": m._crew_ann.duplicate(),
				"yanks": yk, "tape_hp": tp_out, "crews": _pairs(m.crews), "rips": _pairs(m.rips)}})
	w.write_case("crews", SRC, items)

	items = []
	for k in 200:
		m = S.new()
		_rope(m, _q(g.randf_range(-3.0, 3.0)))
		_stumps(m)
		var rows: Array = []
		for j in g.randi_range(1, 6):
			_body(m, 40 + j, g.randi_range(0, 1), Vector3.ZERO)
			rows.append([40 + j, m.teams[40 + j]])
		var p = m.game.players_by_peer[40]
		p.global_position = Vector3(_q(g.randf_range(-13, 13)), 1.0, _q(g.randf_range(-3, 1)))
		var tin: Array = []
		for t in 2:
			if g.randf() < 0.5:
				var si := g.randi_range(0, m.SEGS - 1)
				var hp := g.randi_range(1, 9)
				m._tape[t] = {"seg": m.rope[si], "anchor": m.stumps[t], "hp": hp}
				tin.append([si, hp])
			else:
				tin.append(null)
		var seg_i := g.randi_range(0, m.SEGS - 1)
		if g.randf() < 0.2:
			for t in 2:
				if tin[t] != null:
					seg_i = tin[t][0]
		m._use(p, m.rope[seg_i])
		var tout: Array = []
		for t in 2:
			tout.append([m._tape[t].seg.idx, m._tape[t].anchor.team, m._tape[t].hp] if not m._tape[t].is_empty() else null)
		items.append({"id": "use#%d" % k, "in": {"shift": m.rope[0].global_position.x - (-(m.SEGS - 1) * m.SEG_LEN * 0.5),
			"rows": rows, "pos": Cut.v3(p.global_position), "tapes": tin, "seg": seg_i},
			"out": {"calls": _drain(m), "tapes": tout}})
	w.write_case("use", SRC, items)

	items = []
	for sc in 12:
		items.append(_session(g, sc))
	w.write_case("sessions", SRC, items)


func _state(m) -> Dictionary:
	var crew: Array = []
	for t in 2:
		var co: Array = []
		for b in m._crew[t]:
			var on: Array = []
			for pid in m._crew[t][b]:
				on.append([pid, m._crew[t][b][pid]])
			co.append([b, on])
		crew.append(co)
	var yk: Array = []
	for y in m._yanks:
		yk.append([y[0], y[1]])
	var tp: Array = []
	for t in 2:
		tp.append([m._tape[t].seg.idx, m._tape[t].anchor.team, m._tape[t].hp] if not m._tape[t].is_empty() else null)
	return {"points": m.points.duplicate(), "round_n": m.round_n, "pause": m._pause, "prev_b": _pairs(m._prev_b),
		"heaved": _pairs(m._heaved), "crew": crew, "crew_last": m._crew_last.duplicate(), "crew_ann": m._crew_ann.duplicate(),
		"beats": _pairs(m.beats), "crews": _pairs(m.crews), "rips": _pairs(m.rips), "tapes": tp, "round_left": m.round_left,
		"countdown": m._countdown, "round_beats": m._round_beats.duplicate(), "yanks": yk, "clock": m._clock,
		"winner": m._winner, "hud": m.hud()}


func _session(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var s := 7700 + sc
	seed(s)
	m.round_time = [12.0, 20.0, 50.0][g.randi_range(0, 2)]
	m.round_left = m.round_time
	m.wins_needed = g.randi_range(1, 3)
	if g.randf() < 0.3:
		m._countdown = 0.0
	_stumps(m)
	var shift := 0.0
	_rope(m, shift)
	var rows: Array = []
	var n := g.randi_range(1, 8)
	for j in n:
		var t := j % 2 if g.randf() < 0.85 else g.randi_range(0, 1)
		var p = _body(m, 50 + j, t, Vector3(_q(g.randf_range(-9, 9)), 1.0, _q(g.randf_range(-1, 1))), [70.0, 80.0][j % 2])
		rows.append([50 + j, t, p.mass])
	var ops: Array = []
	var steps: Array = [{"calls": _drain(m), "state": _state(m)}]
	var drift := g.randf_range(-0.04, 0.04)
	for k in g.randi_range(250, 500):
		var dt := 1.0 / 60.0 if g.randf() < 0.5 else g.randf_range(0.03, 0.12)
		shift = clampf(shift + drift + g.randf_range(-0.03, 0.03), -7.0, 7.0)
		if g.randf() < 0.004:
			drift = g.randf_range(-0.06, 0.06)
		if g.randf() < 0.01:
			shift = 0.0
		shift = _q(shift)
		_move_rope(m, shift)   # the same segment objects (a tape remembers its segment)
		var bod: Array = []
		var ph: float = fmod(m._clock + dt, m.BEAT)
		for pid in m.game.players_by_peer:
			var p = m.game.players_by_peer[pid]
			var hold := g.randi_range(0, m.SEGS - 1) if g.randf() < 0.75 else -1
			if g.randf() < 0.3:
				hold = 0 if p.team == 0 else m.SEGS - 1
			p.grab_target = m.rope[hold] if hold >= 0 else null
			p.global_position = Vector3(_q(g.randf_range(-12, 12)), 1.0, _q(g.randf_range(-2.5, 1)))
			var b := 0
			if (ph < 0.1 or ph > 0.7) and g.randf() < 0.5:
				b |= 4
			elif g.randf() < 0.03:
				b |= 4
			if g.randf() < 0.01:
				b |= 8
			m.game.inputs[pid] = {"b": b}
			bod.append([pid, hold, Cut.v3(p.global_position), b])
		ops.append([dt, shift, bod])
		m.server_tick(dt)
		var st := {"calls": _drain(m)}
		var big := false
		for c in st.calls:
			if not c[0] in ["imps", "freeze"]:
				big = true
		if k % 15 == 0 or big:
			st["state"] = _state(m)
		steps.append(st)
		if m._winner >= 0:
			break
	return {"id": "session#%d seed=%d players=%d" % [sc, s, n], "in": {"seed": s, "round_time": m.round_time,
		"wins_needed": m.wins_needed, "countdown0": steps[0].state.countdown, "rows": rows, "ops": ops}, "out": {"steps": steps}}
