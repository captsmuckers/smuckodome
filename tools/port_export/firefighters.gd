extends RefCounted
## Golden cases: the pure parts of scripts/modes/firefighters.gd (FIRE WARS; C#: port/core/Modes/Firefighters/FireRules.cs,
## tests: port/tests/Modes/Firefighters/FireRules*Tests.cs).
##   consts:   tunables.
##   geo:      _f, front_z, slot, crate_pos, hose_count, home_dir, spawn_point, _hose_home, throw_vel, hand_pos.
##   sessions: 20 seeded matches: the callouts, the fire (growth, damage, soot, arson credit, spreading upstairs or
##             sideways: randf / randi), molotov splats (windows, walls, a puddle of fire, people caught in it, own
##             goals), ground fires, extinguishing, the neighbour's molotovs when a team is empty, soak decay, the
##             winner and hud() bars, with fixed random players, splats and hose hits. After every op the state and
##             every engine call (announce, spawns of ground fires and molotovs, despawns, impulses, knocks) in order.
## Built from the real source with tools/port_export/_cut.gd (the mode does not compile under --script).

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://scripts/modes/firefighters.gd"
const SRC := "scripts/modes/firefighters.gd"

const CONSTS := ["ROUND_TIME", "HP_MAX", "DRAIN_MIN", "DRAIN_MAX", "FRONT_Z", "DEPTH", "WIDTH", "WALL_H", "FENCE_H", "ROOM_X",
	"ROOM_Y", "NEIGHBORS", "HYDRANT_X", "HYDRANT_Z", "CRATE_X", "CRATE_Z", "TETHER", "SPRAY_R", "CAT_LADY_X", "BASKET",
	"BASKET_R", "CAT_REPAIR", "SPRAY_RATE", "SOAK_ENEMY", "SOAK_MATE", "AMMO_MAX", "REFILL_T", "THROW_CD", "THROW_FLAT",
	"THROW_UP", "THROW_AIM", "GROW", "SPREAD_T"]
const VARS := ["fire", "soot", "igniter", "rooms", "_spread_t", "hp", "ground_fires", "_burned", "_t", "_soak", "_burn_cd",
	"_neighbor_t", "_neighbor_told", "_told", "arson", "put_out", "torched", "own_goals", "hits"]
const FUNCS := ["_init", "_f", "front_z", "slot", "crate_pos", "hose_count", "hp_pct", "home_dir", "spawn_point",
	"_hose_home", "_molotov", "throw_vel", "hand_pos", "_ignite", "_extinguish", "_fires_tick", "burning", "on_splat",
	"_torch", "_ground_fires_tick", "_callouts", "_neighbor_tick", "winner", "hud", "_say"]

const SHIMS := """
class FakeP:
	var peer_id := 0
	var pname := ""
	var team := 0
	var global_position := Vector3.ZERO
	var mass := 1.0
	var knocked := 0.0
	var _x_log: Array = []
	func apply_central_impulse(v: Vector3) -> void:
		_x_log.append(["imp", peer_id, [v.x, v.y, v.z]])
	func knock(t: float) -> void:
		_x_log.append(["knock", peer_id, t])
	func has_meta2(_k) -> bool:
		return true


class FakeEnt:
	var eid := 0
	var health := 0.0
	var state := 0
	var global_position := Vector3.ZERO


class FakeNet:
	var players := {}
	var lab := ""


class FakeGame:
	var players_by_peer := {}
	var entities := {}
	var next_eid := 6000
	var _x_log: Array = []
	func announce(text: String, big := false) -> void:
		_x_log.append(["say", text, big])
	func fx(_k: String, _p: Vector3, _s := 1.0) -> void:
		pass
	func despawn(eid: int) -> void:
		_x_log.append(["despawn", eid])
		entities.erase(eid)
	func spawn(_kind: String, at, d: Dictionary):
		var o = FakeEnt.new()
		o.eid = next_eid
		next_eid += 1
		var pos: Vector3 = at if at is Vector3 else at.origin
		o.global_position = pos
		entities[o.eid] = o
		var v: Vector3 = d.get("vel", Vector3.ZERO)
		_x_log.append(["spawn", o.eid, str(d.get("name", "")), [pos.x, pos.y, pos.z], [v.x, v.y, v.z]])
		return o


var Net: FakeNet = FakeNet.new()
var game: FakeGame = FakeGame.new()
var cam_dist := 0.0
var cam_pitch := 0.0
var title := ""
var blurb := ""
var time_left := 0.0
var cam_focus := Vector3.ZERO
var cam_offset := Vector3.ZERO
var teams := {}
var team_plan := {}
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS, "swaps": {
		"on_splat": [["body.has_meta(\"is_player\")", "body.has_meta2(\"is_player\")"]],
		"_molotov": [["m.set_meta(\"molotov\", t)", "m.state = t"]]}})
	var mode_src := c.cut("res://scripts/modes/mode.gd", {"consts": ["TEAM_NAMES", "TEAM_COLORS"],
		"funcs": ["players", "team_of", "team_players"]})
	S = c.build("firefighters", ["extends RefCounted", SHIMS, body, mode_src])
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
		out[c.to_lower()] = Cut.v3(v) if v is Vector3 else v
	out["time_left"] = m.time_left
	w.write_case("consts", SRC, [{"id": "consts", "in": {}, "out": out}])

	var g := RandomNumberGenerator.new()
	g.seed = 1695
	var items: Array = []
	for t in 2:
		var slots: Array = []
		for i in 6:
			slots.append(Cut.v3(m.slot(t, i)))
		items.append({"id": "team %d" % t, "in": {"op": "team", "t": t}, "out": {"v": [m._f(t), m.front_z(t), slots, Cut.v3(m.crate_pos(t)),
			Cut.v3(m._hose_home(Vector3(m.HYDRANT_X[t], 0, -m._f(t) * m.HYDRANT_Z), t)), Cut.v3(m.home_dir(t, Vector3(1, 1, 2)))]}})
		for idx in 9:
			m.teams[5] = t
			items.append({"id": "spawn %d %d" % [t, idx], "in": {"op": "spawn", "t": t, "idx": idx}, "out": {"v": Cut.v3(m.spawn_point(5, idx))}})
	for n in 10:
		items.append({"id": "hoses %d" % n, "in": {"op": "hoses", "n": n}, "out": {"v": m.hose_count(n)}})
	for k in 80:
		var aim := Vector3(g.randf_range(-1, 1), g.randf_range(-1.5, 1.5), g.randf_range(-1, 1))
		if k % 20 == 0:
			aim = Vector3(0.001, g.randf_range(-1, 1), 0)
		var pos := _qv(Vector3(g.randf_range(-10, 10), 1, g.randf_range(-10, 10)))
		items.append({"id": "throw#%d" % k, "in": {"op": "throw", "aim": Cut.v3(aim), "pos": Cut.v3(pos)},
			"out": {"v": [Cut.v3(m.throw_vel(aim)), Cut.v3(m.hand_pos(pos, aim))]}})
	w.write_case("geo", SRC, items)

	items = []
	for sc in 20:
		items.append(_session(g, sc))
	w.write_case("sessions", SRC, items)


func _state(m) -> Dictionary:
	var gf: Array = []
	for id in m.ground_fires:
		gf.append([id, m.ground_fires[id].t, m.ground_fires[id].by])
	var h: Dictionary = m.hud()
	return {"fire": m.fire.duplicate(true), "soot": m.soot.duplicate(true), "igniter": m.igniter.duplicate(true),
		"spread": m._spread_t.duplicate(true), "hp": m.hp.duplicate(), "ground": gf, "burned": m._burned, "t": m._t,
		"soak": _pairs(m._soak), "burn_cd": _pairs(m._burn_cd), "neighbor_t": m._neighbor_t, "told": m._told.keys(),
		"arson": _pairs(m.arson), "put_out": _pairs(m.put_out), "torched": _pairs(m.torched), "own_goals": _pairs(m.own_goals),
		"hits": m.hits.duplicate(), "winner": m.winner(), "burning": [m.burning(0), m.burning(1)],
		"bars": h.bars.map(func(b): return [b.text, b.v])}


func _session(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var s := 1900 + sc
	seed(s)
	for t in 2:
		for i in 6:
			m.fire[t].append(0.0)
			m.soot[t].append(0.0)
			m.igniter[t].append(0)
			m._spread_t[t].append(m.SPREAD_T)
			m.rooms[t].append(m.FakeEnt.new())   # (the window entities: visual)
	var rows: Array = []
	var n := g.randi_range(1, 6)
	var one_side := sc % 4 == 3
	for j in n:
		var p = m.FakeP.new()
		p.peer_id = 70 + j
		p.team = 0 if one_side else j % 2
		p.pname = "W%d" % j
		p.mass = 70.0
		p._x_log = m.game._x_log
		m.game.players_by_peer[p.peer_id] = p
		m.teams[p.peer_id] = p.team
		rows.append([p.peer_id, p.team])
	m.time_left = m.ROUND_TIME
	var steps: Array = []
	var ops: Array = []
	for k in g.randi_range(200, 450):
		var dt := 1.0 / 60.0 if g.randf() < 0.3 else g.randf_range(0.1, 0.4)
		var op := {"dt": dt}
		m.time_left = maxf(0.0, m.time_left - dt)
		op["tl"] = m.time_left
		var pos: Array = []
		for pid in m.game.players_by_peer:
			var p = m.game.players_by_peer[pid]
			if g.randf() < 0.3:
				p.global_position = _qv(Vector3(g.randf_range(-8, 8), 1.0, g.randf_range(-12, 12)))
			pos.append(Cut.v3(p.global_position))
		op["pos"] = pos
		var r := g.randf()
		if r < 0.12:
			var t := g.randi_range(0, 1)
			var at: Vector3
			var rr := g.randf()
			if rr < 0.4:
				at = m.slot(t, g.randi_range(0, 5)) + _qv(Vector3(g.randf_range(-2, 2), g.randf_range(-1, 1), g.randf_range(-1, 1)))
			elif rr < 0.7:
				at = _qv(Vector3(g.randf_range(-8, 8), g.randf_range(0, 8), m.front_z(t) - m._f(t) * g.randf_range(0, 8)))
			else:
				at = _qv(Vector3(g.randf_range(-8, 8), g.randf_range(0, 3), g.randf_range(-6, 6)))
			var by: int = rows[g.randi_range(0, rows.size() - 1)][0] if g.randf() < 0.85 else 0
			var body: int = rows[g.randi_range(0, rows.size() - 1)][0] if g.randf() < 0.2 else 0
			op["splat"] = [Cut.v3(at), by, body]
			var prop = m.FakeEnt.new()
			prop.global_position = at
			prop.set_meta("molotov", 0)
			if by != 0:
				prop.set_meta("last_toucher", by)
			m.on_splat(prop, m.game.players_by_peer[body] if body != 0 else null)
		elif r < 0.2:
			var t := g.randi_range(0, 1)
			var i := g.randi_range(0, 5)
			if m.fire[t][i] > 0.0:
				var by: int = rows[g.randi_range(0, rows.size() - 1)][0] if g.randf() < 0.8 else 0
				op["ext"] = [t, i, by]
				m._extinguish(t, i, by)
		elif r < 0.23 and not m.ground_fires.is_empty():
			var id: int = m.ground_fires.keys()[0]
			m.game.entities.erase(id)   # (the puddle's entity went away)
			op["gone"] = id
		m._t += dt
		m._callouts()
		m._fires_tick(dt)
		m._ground_fires_tick(dt)
		m._neighbor_tick(dt)
		for pid in m._soak.keys():
			m._soak[pid] = maxf(0.0, m._soak[pid] - dt * 0.5)
		if g.randf() < 0.05:
			var pid: int = rows[g.randi_range(0, rows.size() - 1)][0]
			m._soak[pid] = g.randf_range(0.0, 1.0)
			op["soak"] = [pid, m._soak[pid]]
		ops.append(op)
		var st := {"calls": _drain(m)}
		if k % 10 == 0 or not st.calls.is_empty() or op.size() > 3:
			st["state"] = _state(m)
		steps.append(st)
		if m._burned >= 0:
			break
	return {"id": "session#%d seed=%d" % [sc, s], "in": {"seed": s, "rows": rows, "ops": ops}, "out": {"steps": steps}}
