extends RefCounted
## Golden cases: the pure parts of games/mow_your_stripes/game.gd (C#: port/core/Modes/MowYourStripes/MowRules.cs,
## tests: port/tests/Modes/MowYourStripes/MowRules*Tests.cs).
##   consts:   tunables.
##   lawn:     side, cell_center, cell_at (every edge), _hash, bench_spot, home_dir, round_spawn, _spawn_yaw, _dog_park.
##   gnomes:   _gnome_spots(seed, round, want) (Seeded, mirrored).
##   spots:    _free_spot over random parked mowers and people.
##   sessions: 16 seeded rounds: _mowers_tick (stall / immune timers, locks) and round_tick (mowing under the deck,
##             paint_cell's counts and credit, rams and head-ons, gnome hits, the sprinkler: warn, spray, regrow, and
##             where it goes; the dog: warn, run, hits) with fixed random mowers every tick. After every tick the lawn
##             (non-grass cells), counts and the rest of the state, hud() bars, timeout_winners(), and the calls
##             (announce, sprinkler spawn / despawn) in order.
## Built from the real source with tools/port_export/_cut.gd (game.gd does not compile under --script).

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://games/mow_your_stripes/game.gd"
const SRC := "games/mow_your_stripes/game.gd"

const CONSTS := ["ROUND_T", "NX", "NZ", "CELL", "HX", "HZ", "N", "CUT_R", "DECK_FWD", "MOWER_SPEED", "RAM_R", "RAM_V",
	"HEADON_DV", "STALL_T", "STALL_IMMUNE", "RAM_KNOCK", "GNOME_HIT_R", "GNOME_V", "GNOME_STALL", "SPRINK_FIRST",
	"SPRINK_EVERY", "SPRINK_WARN", "SPRINK_T", "SPRINK_R", "DOG_FIRST", "DOG_EVERY", "DOG_WARN", "DOG_V", "DOG_HIT_R",
	"DOG_STALL", "SYNC_DT", "CREDIT_CD", "MAX_PLAYERS", "BOT_NAMES", "LAB_SOLO", "Seeded", "GNOME_GAP", "SPOT_GAP"]
const VARS := ["level_seed", "grid", "counts", "mowers", "stall", "immune", "gnomes", "sprinkler", "dog", "my_bots", "_clock",
	"_dirty", "_gnome_cd", "_sprink_state", "_sprink_t", "_sprink_pos", "_sprink_on_t", "_dog_state", "_dog_t", "_dog_from",
	"_dog_to", "_dog_s", "_dog_hit", "cells_by", "_credit_t", "rams", "stalled_n", "gnome_hits", "dog_hits", "sprinkles",
	"dog_runs", "regrown", "_lab"]
const FUNCS := ["_init", "side", "pname_of", "cell_center", "cell_at", "_hash", "bench_spot", "_free_spot", "_spot_free",
	"home_dir", "round_spawn", "_spawn_yaw", "_dog_park", "_gnome_spots", "_mowers_tick", "round_tick", "_mow", "paint_cell",
	"recount", "share", "timeout_winners", "_rams", "_stall_by", "stall_mower", "is_stalled", "_gnomes_tick", "_sprink_tick",
	"_sprink_spot", "start_sprinkler", "_sprink_stop", "_dog_tick", "hud"]

const SHIMS := """
class FakeP:
	var peer_id := 0
	var pname := ""
	var global_position := Vector3.ZERO
	var vehicle = null
	var benched := false


class FakeVeh:
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var angular_velocity := Vector3.ZERO
	var global_basis := Basis()
	var driver = null
	var locked := false
	var action_cd := 0.0


class FakeEnt:
	var eid := 0
	var state := 0
	var global_transform := Transform3D()
	var global_position: Vector3:
		get:
			return global_transform.origin
		set(v):
			global_transform.origin = v


class FakeNet:
	var players := {}
	var lab := ""


class FakeGame:
	var players_by_peer := {}
	var next_eid := 4000
	var _x_log: Array = []
	func announce(text: String, big := false) -> void:
		_x_log.append(["say", text, big])
	func fx(_k: String, _p: Vector3, _s := 1.0) -> void:
		pass
	func despawn(eid: int) -> void:
		_x_log.append(["despawn", eid])
	func spawn(_kind: String, at, _d: Dictionary):
		var o = FakeEnt.new()
		o.eid = next_eid
		next_eid += 1
		o.global_position = at
		_x_log.append(["spawn", o.eid, [at.x, at.y, at.z]])
		return o


var Net: FakeNet = FakeNet.new()
var game: FakeGame = FakeGame.new()
var round_time := 0.0
var cam_dist := 0.0
var cam_pitch := 0.0
var spawn_center := Vector3.ZERO
var phase := "play"
var round_n := 1
var round_points := {}
var teams := {}
var team_plan := {}


func _init_super() -> void:
	pass


func _x_super_hud() -> Dictionary:
	return {"lines": []}


func _log(_msg: String) -> void:
	pass
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS, "swaps": {
		"_init": [["super._init()", "_init_super()"]],
		"hud": [["super.hud()", "_x_super_hud()"]]}})
	var mode_src := c.cut("res://scripts/modes/mode.gd", {"consts": ["TEAM_COLORS"], "funcs": ["players", "team_of", "team_ids"]})
	S = c.build("mow_your_stripes", ["extends RefCounted", SHIMS, body, mode_src])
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


func run(w) -> void:
	if not _build():
		return
	var m = S.new()
	var out := {}
	for c in CONSTS:
		if c == "Seeded":
			continue
		var v = m.get(c)
		out[c.to_lower()] = Cut.v2(v) if v is Vector2 else v
	out["round_time"] = m.round_time
	w.write_case("consts", SRC, [{"id": "consts", "in": {}, "out": out}])

	var g := RandomNumberGenerator.new()
	g.seed = 1647
	var items: Array = []
	for i in [0, 1, 31, 32, 33, 319, 320, 639]:
		items.append({"id": "cell %d" % i, "in": {"op": "center", "i": i}, "out": {"v": Cut.v3(m.cell_center(i))}})
	var xs: Array = [-16.01, -16.0, -15.99, -0.5, 0.0, 0.5, 15.99, 16.0, 16.01]
	var zs: Array = [-10.01, -10.0, -9.99, 0.0, 9.99, 10.0, 10.01]
	for x in xs:
		for z in zs:
			items.append({"id": "at %s %s" % [x, z], "in": {"op": "at", "p": [x, 0.0, z]}, "out": {"v": m.cell_at(Vector3(x, 0, z))}})
	for k in 100:
		var p := Vector3(g.randf_range(-17, 17), 0, g.randf_range(-11, 11))
		items.append({"id": "at#%d" % k, "in": {"op": "at", "p": Cut.v3(p)}, "out": {"v": m.cell_at(p)}})
	for i in [0, 1, 2, 7, 100, 639, -3]:
		items.append({"id": "hash %d" % i, "in": {"op": "hash", "i": i}, "out": {"v": m._hash(i)}})
	items.append({"id": "misc", "in": {"op": "misc"}, "out": {"v": [m.side(0), m.side(1), Cut.v3(m.bench_spot(null)), m._spawn_yaw(0),
		m._spawn_yaw(1), Cut.v3(m._dog_park()), Cut.v3(m.home_dir(0, Vector3(3, 1, 2)))]}})
	for k in 40:
		m = S.new()
		var rows: Array = []
		for j in g.randi_range(1, 16):
			var pid := 10 + g.randi_range(0, 30)
			if m.teams.has(pid):
				continue
			var t := g.randi_range(0, 1)
			m.teams[pid] = t
			var hasb := g.randf() < 0.9
			if hasb:
				var p = m.FakeP.new()
				p.peer_id = pid
				m.game.players_by_peer[pid] = p
			rows.append([pid, t, hasb])
		var spots: Array = []
		for r in rows:
			spots.append(Cut.v3(m.round_spawn(r[0], 0)))
		items.append({"id": "spawn#%d" % k, "in": {"op": "spawn", "rows": rows}, "out": {"v": spots}})
	w.write_case("lawn", SRC, items)

	items = []
	for s in [0, 1, 42, 777, 123456]:
		for rnd in [1, 2, 3]:
			for want in [3, 4, 5, 6]:
				var spots: Array = m._gnome_spots(s, rnd, want)
				items.append({"id": "gnomes %d r%d w%d" % [s, rnd, want], "in": {"seed": s, "round": rnd, "want": want},
					"out": {"spots": spots.map(func(x): return [Cut.v3(x[0]), x[1]])}})
	w.write_case("gnomes", SRC, items)

	items = []
	for k in 120:
		m = S.new()
		var rows: Array = []
		for j in g.randi_range(1, 10):
			var pid := 20 + j
			var t := g.randi_range(0, 1)
			m.teams[pid] = t
			var p = m.FakeP.new()
			p.peer_id = pid
			p.global_position = _qv(Vector3(g.randf_range(-16, 16), 1, g.randf_range(-10, 10)))
			p.benched = g.randf() < 0.1
			m.game.players_by_peer[pid] = p
			var mower := g.randf() < 0.6
			if mower:
				var v = m.FakeVeh.new()
				v.global_position = m.round_spawn(pid, 0) + _qv(Vector3(g.randf_range(-1, 1), 0, g.randf_range(-3, 3))) if g.randf() < 0.7 else p.global_position
				m.mowers[pid] = v
				p.vehicle = v
			rows.append([pid, t, Cut.v3(p.global_position), p.benched, Cut.v3(m.mowers[pid].global_position) if mower else null])
		var who: int = rows[0][0]
		items.append({"id": "spot#%d" % k, "in": {"rows": rows, "pid": who}, "out": {"v": Cut.v3(m._free_spot(who))}})
	w.write_case("spots", SRC, items)

	items = []
	for sc in 10:
		items.append(_session(g, sc))
	w.write_case("sessions", SRC, items)


func _state(m) -> Dictionary:
	var cells := ""   # the lawn as one digit per cell (0 grass, 1/2 + 4 = team stripes), row by row
	for i in m.N:
		cells += str(m.grid[i])
	var credit: Array = []
	for i in m._credit_t.size():
		if m._credit_t[i] > -99.0:
			credit.append([i, m._credit_t[i]])
	var mw: Array = []
	for pid in m.mowers:
		var v = m.mowers[pid]
		mw.append([pid, Cut.v3(v.linear_velocity), Cut.v3(v.angular_velocity), v.locked, v.action_cd])
	var h: Dictionary = m.hud()
	return {"cells": cells, "counts": m.counts.duplicate(), "credit": credit, "stall": _pairs(m.stall), "immune": _pairs(m.immune),
		"gnome_cd": _pairs(m._gnome_cd), "sprink": [m._sprink_state, m._sprink_t, Cut.v3(m._sprink_pos), m._sprink_on_t],
		"dog": [m._dog_state, m._dog_t, Cut.v3(m._dog_from), Cut.v3(m._dog_to), m._dog_s, m._dog_hit.duplicate(),
			Cut.v3(m.dog.global_position)],
		"cells_by": _pairs(m.cells_by), "rams": _pairs(m.rams), "stalled_n": _pairs(m.stalled_n), "gnome_hits": _pairs(m.gnome_hits),
		"dog_hits": _pairs(m.dog_hits), "sprinkles": m.sprinkles, "dog_runs": m.dog_runs, "regrown": m.regrown, "mowers": mw,
		"clock": m._clock, "bars": h.bars.map(func(b): return [b.text, b.v]), "timeout": m.timeout_winners()}


func _session(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var s := 1700 + sc
	seed(s)
	var rows: Array = []
	var n := g.randi_range(2, 8)
	for j in n:
		var pid := 50 + j
		var t := j % 2
		m.teams[pid] = t
		var kind := g.randi_range(0, 1)
		var p = m.FakeP.new()
		p.peer_id = pid
		p.pname = "M%d" % j if kind == 1 else ""
		m.game.players_by_peer[pid] = p
		if kind == 0:
			m.Net.players[pid] = {"name": "M%d" % j}
		var v = m.FakeVeh.new()
		v.driver = p
		m.mowers[pid] = v
		rows.append([pid, t, kind, "M%d" % j])
	var gn: Array = m._gnome_spots(sc, 1, clampi(3 + n / 4, 3, 6))
	for gs in gn:
		var e = m.FakeEnt.new()
		e.global_position = gs[0] + Vector3(0, 0.35, 0)
		m.gnomes.append(e)
	m.dog = m.FakeEnt.new()
	m.dog.global_position = m._dog_park()
	m._sprink_t = [12.0, 3.0][sc % 2]
	m._dog_t = [22.0, 4.0][sc % 2]
	var t0 := [m._sprink_t, m._dog_t]
	var steps: Array = []
	var ops: Array = []
	var yaw := {}
	for k in g.randi_range(150, 300):
		var dt := 1.0 / 60.0 if g.randf() < 0.4 else g.randf_range(0.05, 0.25)
		var op := {"dt": dt}
		m.phase = "play" if g.randf() < 0.95 else ["post", "countdown"][g.randi_range(0, 1)]
		op["phase"] = m.phase
		var mw: Array = []
		for pid in m.mowers:
			var v = m.mowers[pid]
			var y: float = yaw.get(pid, g.randf_range(-PI, PI))
			y = wrapf(y + g.randf_range(-0.4, 0.4), -PI, PI)
			yaw[pid] = y
			var fwd := Vector3(-sin(y), 0, -cos(y))
			var pos: Vector3 = v.global_position + fwd * float(dt) * 5.5
			if g.randf() < 0.05:
				pos = _qv(Vector3(g.randf_range(-15, 15), 0.5, g.randf_range(-9, 9)))
			pos = Vector3(clampf(pos.x, -17, 17), 0.5, clampf(pos.z, -11, 11))
			pos = _qv(pos)
			var b := Basis(Vector3.UP, _q(y))
			v.global_position = pos
			v.global_basis = b
			var vel := -b.z * g.randf_range(0.0, 6.0)
			if g.randf() < 0.1:
				var others: Array = m.mowers.keys()
				var o: int = others[g.randi_range(0, others.size() - 1)]
				if o != pid:
					var to: Vector3 = m.mowers[o].global_position - pos
					v.global_position = _qv(m.mowers[o].global_position - Vector3(to.x, 0, to.z).normalized() * 1.5) if to.length() > 0.1 else pos
					vel = Vector3(to.x, 0, to.z).normalized() * g.randf_range(2.0, 6.0)
			if g.randf() < 0.05 and not m.gnomes.is_empty():
				var gp: Vector3 = m.gnomes[g.randi_range(0, m.gnomes.size() - 1)].global_position
				v.global_position = _qv(gp + Vector3(1.0, 0.15, 0.3))
				vel = (gp - v.global_position).normalized() * 3.0
			v.linear_velocity = _qv(vel)
			v.driver = m.game.players_by_peer[pid] if g.randf() < 0.95 else null
			v.action_cd = _q(g.randf_range(0, 0.3))
			mw.append([pid, Cut.v3(v.global_position), _basis(v.global_basis), Cut.v3(v.linear_velocity), v.driver != null, v.action_cd])
		op["mowers"] = mw
		m._mowers_tick(dt)
		if m.phase == "play":
			m.round_tick(dt)
		ops.append(op)
		var st := {"calls": _drain(m)}
		if k % 15 == 0 or not st.calls.is_empty():
			st["state"] = _state(m)
		steps.append(st)
	return {"id": "session#%d seed=%d" % [sc, s], "in": {"seed": s, "rows": rows, "gnomes": gn.map(func(x): return Cut.v3(x[0] + Vector3(0, 0.35, 0))),
		"t0": t0, "ops": ops}, "out": {"steps": steps}}


static func _basis(b: Basis) -> Array:
	return [Cut.v3(b.x), Cut.v3(b.y), Cut.v3(b.z)]
