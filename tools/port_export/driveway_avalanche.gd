extends RefCounted
## Golden cases: the pure parts of games/driveway_avalanche/game.gd (C#: port/core/Modes/DrivewayAvalanche/AvalancheRules.cs,
## tests: port/tests/Modes/DrivewayAvalanche/AvalancheRules*Tests.cs).
##   consts:   tunables and the JUNK table.
##   hill:     ang, surface_y, slope_pos, downhill, lz, rate_for, roll_dir, _street_spot, round_spawn, bench_spot.
##   shove:    _shove_target(p, a) over random climbers (grace, knocked, height, facing).
##   roll:     _roll(pid, p, kind, target) with a fake spawn: the junk's start, velocity (randf_range), colour draw
##             (_junk_data's randi for bins and balls), spin (grill: 3 randf_range), the MAX_JUNK cap.
##   sessions: 20 seeded rounds through the real round_tick and _it_inputs: the IT's buttons (menu, roll, fridge,
##             shove), cooldowns scaled by _rate(), junk hitting climbers (fixed random junk positions / velocities /
##             catches), _bowl (its randf_range draws), slides, the steep-slope brake, tags, end_round, strikes.
##             After every tick the rules state and every engine call in order.
## Built from the real source with tools/port_export/_cut.gd (game.gd does not compile under --script).
## Shims: _sound logs [event, pitch] (it only forwards to clients); _aim_point (a physics ray) returns the target
## the scenario gives; in_round comes from the scenario (everyone() = the roster filtered by it); _lab_measure / _lab_round_end do nothing.

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://games/driveway_avalanche/game.gd"
const SRC := "games/driveway_avalanche/game.gd"

const CONSTS := ["ROUND_TIME", "JUNK", "MENU", "HIT_SPEED", "SLIDE_F", "SLIDE_MAX", "IMMUNE", "SPREAD_DEG", "SHOVE_R",
	"SHOVE_CD", "SHOVE_KO", "UP_WALK", "UP_SPRINT", "TAG_R", "TAG_SLAP_R", "MAX_JUNK", "JUNK_LIFE", "HALF_X", "LEN", "RISE",
	"Z_BOT", "Z_TOP", "LAND_BACK", "STREET_Z", "PEN_Z", "DRIVE_HALF", "FENCE_X", "IT_SLOTS", "IT_Z", "BIN_COLS", "BALL_COLS"]
const VARS := ["_st", "_junk", "_imm", "_slide", "_prev_b", "_bs", "bowled", "strikes", "got_bowled", "fridged", "tags",
	"catches", "shoves", "_tot_rolls", "_tot_hits", "_side_wins"]
const FUNCS := ["_init", "ang", "surface_y", "slope_pos", "downhill", "lz", "_player", "pname_of", "_nm", "_present_its",
	"_climbers", "bench_spot", "_street_spot", "_rate", "rate_for", "roll_dir", "timeout_winners", "round_spawn",
	"on_player_fell", "_setup_its", "_it_inputs", "end_round", "round_tick", "_tick_it", "_shove_target", "_shove",
	"_roll", "_junk_data", "_tick_junk", "_bowl", "_tick_climber"]

const SHIMS := """
class FakeP:
	var peer_id := 0
	var pname := ""
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var angular_velocity := Vector3.ZERO
	var aim := Vector3(0, 0, -1)
	var knocked := 0.0
	var vehicle = null
	var mass := 1.0
	var slap_cd := 0.0
	var slap_anim := 0.0
	var facing := Vector3.ZERO
	var grab_target = null
	var _x_log: Array = []
	func knock(t: float) -> void:
		_x_log.append(["knock", peer_id, t])
	func apply_central_force(v: Vector3) -> void:
		_x_log.append(["force", peer_id, [v.x, v.y, v.z]])
	func apply_central_impulse(v: Vector3) -> void:
		_x_log.append(["imp", peer_id, [v.x, v.y, v.z]])


class FakeBasis:
	var x := Vector3.RIGHT


class FakeJunk:
	var eid := 0
	var dead := false
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var angular_velocity := Vector3.ZERO
	var global_basis = FakeBasis.new()
	func add_collision_exception_with(_p) -> void:
		pass


class FakeNet:
	var players := {}
	var lab := ""
	var dedicated := true


class FakeGame:
	var players_by_peer := {}
	var inputs := {}
	var entities := {}
	var next_eid := 1000
	var _x_log: Array = []
	func announce(text: String, big := false) -> void:
		_x_log.append(["say", text, big])
	func fx(_k: String, _p: Vector3, _s := 1.0) -> void:
		pass
	func despawn(eid: int) -> void:
		_x_log.append(["despawn", eid])
		entities.erase(eid)
	func spawn(_kind: String, xf, d: Dictionary):
		var o = FakeJunk.new()
		o.eid = next_eid
		next_eid += 1
		o.global_position = xf.origin
		o.linear_velocity = d.get("vel", Vector3.ZERO)
		entities[o.eid] = o
		_x_log.append(["spawn", o.eid, [xf.origin.x, xf.origin.y, xf.origin.z], [o.linear_velocity.x, o.linear_velocity.y, o.linear_velocity.z]])
		return o


var Net: FakeNet = FakeNet.new()
var game: FakeGame = FakeGame.new()
var round_time := 0.0
var cam_dist := 0.0
var cam_pitch := 0.0
var spawn_center := Vector3.ZERO
var kill_y := 0.0
var phase := "play"
var _its: Array = []
var lab_m := {}
var _smoke := {}
var _x_every: Array = []
var _x_bench := {}
var _x_aim := {}


func _init_super() -> void:
	pass


func everyone() -> Array:
	return _x_every.filter(func(pid): return in_round(pid))


func in_round(pid: int) -> bool:
	return not _x_bench.has(pid)


func is_it(pid: int) -> bool:
	return _its.has(pid)


func respawn(p, where = null) -> void:
	game._x_log.append(["respawn", p.peer_id, [where.x, where.y, where.z]])


func _sound(event: String, _pos: Vector3, _size := 1.0, pitch := 1.0) -> void:
	game._x_log.append(["sound", event, pitch])


func _aim_point(p, _a: Vector3) -> Vector3:
	return _x_aim.get(p.peer_id, Vector3(0, 0, 14))


func _x_end(winners: Array) -> void:
	game._x_log.append(["end", winners.duplicate()])
	phase = "post"   # (round_mode end_round: the round is over)


func _lab_measure(_dt: float) -> void:
	pass


func _lab_round_end(_w: Array, _it_won: bool) -> void:
	pass
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS, "swaps": {
		"_init": [["super._init()", "_init_super()"]],
		"pname_of": [["super(pid)", "_m_pname_of(pid)"]],
		"end_round": [["super.end_round(winners)", "_x_end(winners)"]]}})
	var mode_src := c.cut("res://scripts/modes/mode.gd", {"consts": ["WHITE"], "funcs": ["players", "pname_of"],
		"rename": {"pname_of": "_m_pname_of"}})
	var round_src := c.cut("res://scripts/modes/round_mode.gd", {"funcs": ["crowd_ids"]})
	S = c.build("driveway_avalanche", ["extends RefCounted", SHIMS, body, mode_src, round_src])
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


func _q(x: float) -> float:
	return roundf(x * 32.0) / 32.0


func _qv(v: Vector3) -> Vector3:
	return (v * 32.0).round() / 32.0


func _body(m, pid: int, pos: Vector3, nm := ""):
	var p = m.FakeP.new()
	p.peer_id = pid
	p.pname = nm
	p.global_position = pos
	p._x_log = m.game._x_log
	m.game.players_by_peer[pid] = p
	return p


func run(w) -> void:
	if not _build():
		return
	var m = S.new()
	var out := {}
	for c in CONSTS:
		var v = m.get(c)
		if v is Array and not v.is_empty() and v[0] is Color:
			v = v.size()
		out[c.to_lower()] = v
	out["round_time_var"] = m.round_time
	w.write_case("consts", SRC, [{"id": "consts", "in": {}, "out": out}])

	var g := RandomNumberGenerator.new()
	g.seed = 1313
	var items: Array = []
	items.append({"id": "ang", "in": {"op": "ang"}, "out": {"v": [m.ang(), Cut.v3(m.downhill()), Cut.v3(m.bench_spot(null))]}})
	for k in 120:
		var z: float = _q(g.randf_range(-20.0, 20.0)) if k > 4 else [-15.0, 15.0, 0.0, -15.03125, 15.03125][k]
		var x := _q(g.randf_range(-8.0, 8.0))
		items.append({"id": "z#%d" % k, "in": {"op": "z", "x": x, "z": z}, "out": {"v": [m.surface_y(z), Cut.v3(m.slope_pos(x, z)), m.lz(z)]}})
	for k in 60:
		var per: float = g.randf_range(0.0, 8.0) if k > 2 else [0.0, 0.5, 2.0][k]
		items.append({"id": "rate#%d" % k, "in": {"op": "rate", "x": per}, "out": {"v": m.rate_for(per)}})
	for k in 200:
		var from := _qv(Vector3(g.randf_range(-5, 5), 9.5, g.randf_range(-17, -15)))
		var to := _qv(Vector3(g.randf_range(-15, 15), 0, g.randf_range(-20, 20)))
		if k % 20 == 0:
			to = from + Vector3(0.1, 0, 0.1)
		items.append({"id": "roll_dir#%d" % k, "in": {"op": "roll_dir", "from": Cut.v3(from), "to": Cut.v3(to)}, "out": {"v": Cut.v3(m.roll_dir(from, to))}})
	for i in 25:
		items.append({"id": "street %d" % i, "in": {"op": "street", "i": i}, "out": {"v": Cut.v3(m._street_spot(i))}})
	for k in 40:
		m = S.new()
		var n_its := g.randi_range(0, 3)
		for j in n_its:
			m._its.append(10 + j)
		var pid := 10 + g.randi_range(0, 4)
		var i := g.randi_range(0, 30)
		items.append({"id": "spawn#%d" % k, "in": {"op": "spawn", "its": m._its, "pid": pid, "i": i}, "out": {"v": Cut.v3(m.round_spawn(pid, i))}})
	w.write_case("hill", SRC, items)

	items = []
	for k in 300:
		m = S.new()
		var it = _body(m, 1, _qv(Vector3(g.randf_range(-4, 4), 9.9, g.randf_range(-17, -15))))
		m._its = [1]
		var rows: Array = []
		for j in g.randi_range(0, 6):
			var pid := 20 + j
			var c = _body(m, pid, it.global_position + _qv(Vector3(g.randf_range(-3, 3), g.randf_range(-2, 2), g.randf_range(-1, 4))))
			c.knocked = 0.0 if g.randf() < 0.8 else 0.5
			var imm := 0.0 if g.randf() < 0.8 else 0.4
			if imm > 0.0:
				m._imm[pid] = imm
			var bench := g.randf() < 0.1
			if bench:
				m._x_bench[pid] = true
			rows.append([pid, Cut.v3(c.global_position), c.knocked, imm, bench])
		var a := _qv(Vector3(g.randf_range(-1, 1), g.randf_range(-0.5, 0.5), g.randf_range(-1, 1)))
		var best = m._shove_target(it, a)
		items.append({"id": "shove#%d" % k, "in": {"it": Cut.v3(it.global_position), "rows": rows, "a": Cut.v3(a)},
			"out": {"v": best.peer_id if best != null else 0}})
	w.write_case("shove", SRC, items)

	items = []
	for k in 200:
		m = S.new()
		var s := 2000 + k
		seed(s)
		var kind: String = (m.MENU + ["fridge"])[k % 5]
		var has_p := k % 9 != 0
		var it = null
		var from := _qv(Vector3(g.randf_range(-5, 5), 9.85, -16.6))
		if has_p:
			it = _body(m, 1, from)
		var target := _qv(Vector3(g.randf_range(-15, 15), 0, g.randf_range(-20, 20)))
		var pre := g.randi_range(0, m.MAX_JUNK + 1)
		for j in pre:
			m._junk.append(500 + j)
		m._roll(1 if has_p else 0, it, kind, target, from)
		var o = m.game.entities[m._junk[m._junk.size() - 1]]
		items.append({"id": "roll#%d %s" % [k, kind], "in": {"seed": s, "kind": kind, "has_p": has_p, "from": Cut.v3(from),
			"target": Cut.v3(target), "pre": pre}, "out": {"calls": _drain(m), "junk": m._junk.duplicate(),
			"spin": Cut.v3(o.angular_velocity), "meta": [o.get_meta("junk"), o.get_meta("by")],
			"it": [Cut.v3(it.facing), it.slap_anim] if it != null else null, "rolls": m._tot_rolls}})
	w.write_case("roll", SRC, items)

	items = []
	for sc in 20:
		items.append(_session(g, sc))
	w.write_case("sessions", SRC, items)


func _state(m) -> Dictionary:
	var st: Array = []
	for pid in m._st:
		var s: Dictionary = m._st[pid]
		st.append([pid, s.sel, _pairs(s.cd), s.shove, s.prev, s.pressed, int(s.raw.get("b", 0)),
			Cut.v3(s.raw.a) if s.raw.has("a") else null])
	var junk: Array = []
	for id in m._junk:
		var o = m.game.entities.get(id)
		junk.append([id, _pairs(o.get_meta("hits")) if o != null else null, o.get_meta("caught", false) if o != null else null])
	var bodies: Array = []
	for pid in m.game.players_by_peer:
		var p = m.game.players_by_peer[pid]
		bodies.append([pid, Cut.v3(p.global_position), Cut.v3(p.linear_velocity), Cut.v3(p.angular_velocity), p.slap_cd,
			p.slap_anim, Cut.v3(p.facing)])
	return {"st": st, "junk": junk, "imm": _pairs(m._imm), "slide": _pairs(m._slide), "prev_b": _pairs(m._prev_b),
		"bowled": _pairs(m.bowled), "strikes": _pairs(m.strikes), "got_bowled": _pairs(m.got_bowled),
		"fridged": _pairs(m.fridged), "tags": _pairs(m.tags), "catches": _pairs(m.catches), "shoves": _pairs(m.shoves),
		"rolls": m._tot_rolls, "hits": m._tot_hits, "side_wins": [m._side_wins.crowd, m._side_wins.it], "phase": m.phase,
		"bodies": bodies}


func _session(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var s := 3100 + sc
	seed(s)
	var n_its := 1 if g.randf() < 0.7 else 2
	var n := g.randi_range(n_its + 1, 9)
	var rows: Array = []
	for j in n:
		var pid := 40 + j
		var kind := g.randi_range(0, 2)   # 0 roster name, 1 body name, 2 nameless body
		var nm := "C%d" % j
		_body(m, pid, Vector3.ZERO, nm if kind == 1 else "")
		m.game.players_by_peer[pid].mass = 70.0
		if kind == 0:
			m.Net.players[pid] = {"name": nm}
		m._x_every.append(pid)
		if j < n_its:
			m._its.append(pid)
		elif g.randf() < 0.08:
			m._x_bench[pid] = true
		rows.append([pid, kind, nm, m._x_bench.has(pid)])
	m._setup_its()
	var ops: Array = []
	var steps: Array = []
	for k in g.randi_range(150, 320):
		if m.phase != "play":
			break
		var dt := 1.0 / 60.0 if g.randf() < 0.5 else g.randf_range(0.05, 0.2)
		var op := {"dt": dt}
		var pl: Array = []
		for pid in m.game.players_by_peer:
			var p = m.game.players_by_peer[pid]
			var it: bool = m._its.has(pid)
			var pos: Vector3
			if it:
				pos = _qv(Vector3(g.randf_range(-4, 4), g.randf_range(9.0, 10.0), g.randf_range(-17.5, -14.2)))
				if g.randf() < 0.03:
					pos.y = 6.0
			else:
				var z := g.randf_range(-15.0, 16.0)
				pos = _qv(Vector3(g.randf_range(-6, 6), m.surface_y(z) + 0.9, z))
				if g.randf() < 0.002 and not m._its.is_empty():
					pos = m.game.players_by_peer[m._its[0]].global_position + _qv(Vector3(g.randf_range(-1.5, 1.5), 0, g.randf_range(0.3, 2.0)))
			p.global_position = pos
			p.linear_velocity = _qv(Vector3(g.randf_range(-3, 3), g.randf_range(-1, 1), g.randf_range(-7, 7)))
			p.knocked = 0.0 if g.randf() < 0.85 else 0.6
			p.aim = _qv(Vector3(g.randf_range(-1, 1), -0.3, g.randf_range(0, 1)))
			var b := 0
			if it:
				var rb := g.randf()
				b = 4 if rb < 0.35 else (8 if rb < 0.45 else (2 if rb < 0.5 else 0))
			else:
				b = (16 if g.randf() < 0.4 else 0) | (4 if g.randf() < 0.1 else 0)
			var fresh := not it or g.randf() < 0.85
			if fresh:
				var inp := {"b": b}
				if g.randf() < 0.8:
					inp["a"] = p.aim + _qv(Vector3(g.randf_range(-0.2, 0.2), 0, 0))
				m.game.inputs[pid] = inp
			if it:
				m._x_aim[pid] = _qv(Vector3(g.randf_range(-8, 8), 0, g.randf_range(-10, 16)))
			pl.append([pid, Cut.v3(pos), Cut.v3(p.linear_velocity), p.knocked, Cut.v3(p.aim), fresh, b,
				Cut.v3(m.game.inputs[pid].a) if fresh and m.game.inputs[pid].has("a") else null,
				Cut.v3(m._x_aim[pid]) if it else null])
		op["players"] = pl
		var jl: Array = []
		for id in m._junk:
			var o = m.game.entities.get(id)
			if o == null:
				continue
			var z := g.randf_range(-15.0, 22.0)
			o.global_position = _qv(Vector3(g.randf_range(-6, 6), m.surface_y(minf(z, 15.0)) + 0.5, z))
			if g.randf() < 0.3:
				var cl := []
				for pid in m.game.players_by_peer:
					if not m._its.has(pid):
						cl.append(pid)
				if not cl.is_empty():
					var c = m.game.players_by_peer[cl[g.randi_range(0, cl.size() - 1)]]
					o.global_position = c.global_position + _qv(Vector3(g.randf_range(-1, 1), g.randf_range(-0.8, 0.8), g.randf_range(-1, 1)))
			if g.randf() < 0.02:
				o.global_position.y = -5.0
			o.linear_velocity = _qv(Vector3(g.randf_range(-3, 3), 0, g.randf_range(-1, 10)))
			var ax := _qv(Vector3(g.randf_range(-1, 1), 0, g.randf_range(-1, 1)))
			o.global_basis.x = ax
			o.dead = g.randf() < 0.01
			var grabbers := 1 if g.randf() < 0.04 else 0
			o.set_meta("grabbers", grabbers)
			var grabber := 0
			if grabbers > 0:
				for pid in m.game.players_by_peer:
					if not m._its.has(pid) and g.randf() < 0.5:
						m.game.players_by_peer[pid].grab_target = o
						grabber = pid
						break
			jl.append([id, Cut.v3(o.global_position), Cut.v3(o.linear_velocity), Cut.v3(ax), o.dead, grabbers, grabber])
		op["junk"] = jl
		m._it_inputs()
		m.round_tick(dt)
		for pid in m.game.players_by_peer:
			m.game.players_by_peer[pid].grab_target = null
		ops.append(op)
		var calls := _drain(m)
		var st := {"calls": calls}
		var big := false
		for c in calls:
			if not c[0] in ["force", "sound"]:
				big = true
		if k % 10 == 0 or big:
			st["state"] = _state(m)
		steps.append(st)
	return {"id": "session#%d seed=%d" % [sc, s], "in": {"seed": s, "rows": rows, "its": m._its, "ops": ops}, "out": {"steps": steps}}
