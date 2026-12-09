extends RefCounted
## Golden cases: the pure parts of scripts/modes/tape_bridge.gd (C#: port/core/Modes/TapeBridge/BridgeRules.cs,
## tests: port/tests/Modes/TapeBridge/BridgeRules*Tests.cs).
##   consts:   tunables.
##   misc:     spawn_point, _home (global randf_range), _zone, _pile_x, side_of, grill_kg, _bbq_home, _taken.
##   plan:     sockets() + plan(pos, aim, piece) over random scenes of stakes, posts and taped junk (the snap ghost).
##   sessions: 16 seeded rounds through server_tick (minus super.server_tick, labs and _mode_rules: raycasts, engine
##             side): the wall cycle (open, warn, close: sent home, junk and BBQ pushed off the line), the flood,
##             the neighbour's junk, soggy and swept-away junk, falls, BBQ props in the water, who's across, the
##             winner, hud(); with fixed random bodies and entities every tick. After every tick the state and the
##             engine calls (announce, respawn, release, untape, despawn, junk spawns, reset_prop) in order.
## Built from the real source with tools/port_export/_cut.gd (the mode does not compile under --script).

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://scripts/modes/tape_bridge.gd"
const SRC := "scripts/modes/tape_bridge.gd"

const CONSTS := ["CANAL", "LANES", "STAKE_DX", "PIER_DEPTH", "ROUND", "FLOOD_AT", "OPEN_MAX_V", "GRILL_BIG", "GRILL_SMALL",
	"WATER_START", "ZONE_HALF", "WALL_CLOSED", "WALL_OPEN", "WALL_WARN", "WALL_H", "WALL_THICK", "WALL_DOWN_Y", "WALL_CLEAR"]
const VARS := ["water", "water_y", "grills", "coolers", "junk", "placed_by", "rips", "self_rips", "dunks", "snaps", "lost",
	"across", "winner", "_junk_t", "_t", "_sog", "_wet", "_flood_said", "wall", "wall_open", "_wall_t", "_wall_warned",
	"wall_opens", "sent_home"]
const FUNCS := ["_init", "spawn_point", "_home", "_zone", "_pile_x", "side_of", "wall_left", "_wall_tick", "_open_wall",
	"_close_wall", "_bbq_home", "grill_kg", "_junk", "_st", "sockets", "plan", "_taken", "server_tick", "_is_across",
	"_in_zone", "_points", "on_player_fell", "on_prop_fell", "on_untape", "hud"]

const SHIMS := """
class FakeP:
	var peer_id := 0
	var pname := ""
	var team := 0
	var global_position := Vector3.ZERO
	var grab_target = null
	var _x_log: Array = []
	func _release() -> void:
		_x_log.append(["release", peer_id])
		grab_target = null


class FakeEnt:
	var eid := 0
	var data = null
	var state := 0
	var puppet := false
	var net_flags := 0
	var mass := 1.0
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var global_basis := Basis()
	func to_global(v: Vector3) -> Vector3:
		return Transform3D(global_basis, global_position) * v


class FakeNet:
	var players := {}
	var lab := ""


class FakeGame:
	var players_by_peer := {}
	var entities := {}
	var next_eid := 3000
	var _x_log: Array = []
	func announce(text: String, big := false) -> void:
		_x_log.append(["say", text, big])
	func fx(_k: String, _p: Vector3, _s := 1.0) -> void:
		pass
	func untape(a, by := 0) -> void:
		_x_log.append(["untape", a.eid, by])
	func despawn(eid: int) -> void:
		_x_log.append(["despawn", eid])
		entities.erase(eid)
	func spawn(_kind: String, xf, d: Dictionary):
		var o = FakeEnt.new()
		o.eid = next_eid
		next_eid += 1
		o.data = d
		o.mass = float(d.get("mass", 1.0))
		if xf is Transform3D:
			o.global_position = xf.origin
			o.global_basis = xf.basis
		else:
			o.global_position = xf
		entities[o.eid] = o
		_x_log.append(["spawn", o.eid, str(d.get("name", "")), [o.global_position.x, o.global_position.y, o.global_position.z]])
		return o


var Net: FakeNet = FakeNet.new()
var game: FakeGame = FakeGame.new()
var cam_dist := 0.0
var cam_pitch := 0.0
var title := ""
var blurb := ""
var kill_y := 0.0
var time_left := 0.0
var allow_tape := false
var tape_flex_deg := 0.0
var tape_snap_load := 0.0
var tape_snap_time := 0.0
var spawn_center := Vector3.ZERO
var cam_offset := Vector3.ZERO
var teams := {}
var team_plan := {}


func respawn(p, where = null) -> void:
	game._x_log.append(["respawn", p.peer_id, [where.x, where.y, where.z]])


func reset_prop(prop, pos: Vector3) -> void:
	game._x_log.append(["reset", prop.eid, [pos.x, pos.y, pos.z]])
	prop.global_position = pos
	prop.linear_velocity = Vector3.ZERO


func _m_on_prop_fell(prop) -> void:
	game._x_log.append(["prop_fell", prop.eid])


func _x_super_tick(_dt: float) -> void:
	pass


func _lab_tick(_dt: float) -> void:
	pass


func _mode_rules() -> void:
	pass


func _wall_flags() -> void:
	pass
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS, "swaps": {
		"server_tick": [["super.server_tick(dt)", "_x_super_tick(dt)"]],
		"on_prop_fell": [["super.on_prop_fell(prop)", "_m_on_prop_fell(prop)"]]}})
	var mode_src := c.cut("res://scripts/modes/mode.gd", {"consts": ["TEAM_NAMES", "TEAM_COLORS", "WOOD"],
		"funcs": ["players", "team_of", "team_players"]})
	S = c.build("tape_bridge", ["extends RefCounted", SHIMS, body, mode_src])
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


func _ent(m, eid: int, d: Dictionary, pos: Vector3, yaw := 0.0, state := 0):
	var e = m.FakeEnt.new()
	e.eid = eid
	e.data = d
	e.global_position = pos
	e.global_basis = Basis(Vector3.UP, yaw)
	e.state = state
	m.game.entities[eid] = e
	return e


static func _basis(b: Basis) -> Array:
	return [Cut.v3(b.x), Cut.v3(b.y), Cut.v3(b.z)]


func run(w) -> void:
	if not _build():
		return
	var m = S.new()
	var out := {}
	for c in CONSTS:
		var v = m.get(c)
		out[c.to_lower()] = Cut.v3(v) if v is Vector3 else v
	w.write_case("consts", SRC, [{"id": "consts", "in": {}, "out": out}])

	var g := RandomNumberGenerator.new()
	g.seed = 1506
	var items: Array = []
	for t in 2:
		for idx in 14:
			m = S.new()
			m.teams[5] = t
			items.append({"id": "spawn %d %d" % [t, idx], "in": {"op": "spawn", "t": t, "idx": idx}, "out": {"v": Cut.v3(m.spawn_point(5, idx))}})
		items.append({"id": "zone %d" % t, "in": {"op": "zone", "t": t}, "out": {"v": [Cut.v3(m._zone(t)), m._pile_x(t),
			Cut.v3(m._bbq_home(t, false)), Cut.v3(m._bbq_home(t, true))]}})
	for k in 30:
		m = S.new()
		var s := 70 + k
		seed(s)
		var t := k % 2
		items.append({"id": "home#%d" % k, "in": {"op": "home", "seed": s, "t": t}, "out": {"v": Cut.v3(m._home(t))}})
	for n in 8:
		items.append({"id": "kg %d" % n, "in": {"op": "kg", "n": n}, "out": {"v": m.grill_kg(n)}})
	for k in 40:
		var p := _qv(Vector3(g.randf_range(-2, 2), 0, 0)) if k > 1 else Vector3([-0.0, 0.0][k], 0, 0)
		items.append({"id": "side#%d" % k, "in": {"op": "side", "p": Cut.v3(p)}, "out": {"v": m.side_of(p)}})
	for k in 150:
		var taken: Array = []
		for j in g.randi_range(0, 5):
			taken.append(_qv(Vector3(g.randf_range(-3, 3), g.randf_range(-1, 1), g.randf_range(-3, 3))))
		var c := _qv(Vector3(g.randf_range(-3, 3), g.randf_range(-1, 1), g.randf_range(-3, 3)))
		if k % 3 == 0 and not taken.is_empty():
			c = taken[0] + _qv(Vector3(g.randf_range(-0.5, 0.5), g.randf_range(-0.6, 0.6), g.randf_range(-0.5, 0.5)))
		items.append({"id": "taken#%d" % k, "in": {"op": "taken", "taken": taken.map(func(x): return Cut.v3(x)), "c": Cut.v3(c)},
			"out": {"v": m._taken(taken, c)}})
	w.write_case("misc", SRC, items)

	items = []
	for k in 300:
		items.append(_plan_item(g, k))
	w.write_case("plan", SRC, items)

	items = []
	for sc in 8:
		items.append(_session(g, sc))
	w.write_case("sessions", SRC, items)


## A scene: the stakes and posts of one or both lanes (socket entities), some taped junk, a held piece.
func _scene(m, g: RandomNumberGenerator) -> Array:
	var ents: Array = []
	var eid := 100
	for t in 2:
		if g.randf() < 0.3:
			continue
		for dx in m.STAKE_DX:
			for s in [1.0, -1.0]:
				var e = _ent(m, eid, {"sock": [Vector3(0, 0.15, -0.3 * s)], "team": t}, Vector3(m.LANES[t] + dx, -0.1, s * (m.CANAL + 0.25)))
				ents.append(["sock", eid, Cut.v3(e.global_position), e.data.sock.map(func(x): return Cut.v3(x))])
				eid += 1
		var socks: Array = []
		for dx in m.STAKE_DX:
			for s in [1.0, -1.0]:
				socks.append(Vector3(dx, 2.5, s * 0.42))
		var e2 = _ent(m, eid, {"sock": socks, "team": t}, Vector3(m.LANES[t], -2.45, 0))
		ents.append(["sock", eid, Cut.v3(e2.global_position), socks.map(func(x): return Cut.v3(x))])
		eid += 1
	for j in g.randi_range(0, 4):
		var span: Vector3 = [Vector3(3.4, 0.12, 0.5), Vector3(3.0, 0.1, 1.0), Vector3(3.8, 0.1, 0.58)][g.randi_range(0, 2)]
		var t := g.randi_range(0, 1)
		var yaw := _q(g.randf_range(-PI, PI)) if g.randf() < 0.5 else PI * 0.5
		var pos := _qv(Vector3(m.LANES[t] + g.randf_range(-1.5, 1.5), g.randf_range(-0.2, 0.3), g.randf_range(-3.5, 3.5)))
		var st := g.randi_range(0, 2)
		var e = _ent(m, eid, {"span": span}, pos, yaw, st)
		ents.append(["junk", eid, Cut.v3(pos), Cut.v3(span), _basis(e.global_basis), st])
		eid += 1
	return ents


func _plan_item(g: RandomNumberGenerator, k: int) -> Dictionary:
	var m = S.new()
	var ents := _scene(m, g)
	var span: Vector3 = [Vector3(3.4, 0.12, 0.5), Vector3(3.0, 0.1, 1.0), Vector3(3.8, 0.1, 0.58)][g.randi_range(0, 2)]
	var piece = _ent(m, 999, {"span": span}, Vector3(0, 1, 5))
	var t := g.randi_range(0, 1)
	var z: float = [m.CANAL + 0.8, m.CANAL + 1.2, -m.CANAL - 0.8, 1.0, -1.0][g.randi_range(0, 4)]
	var pos := _qv(Vector3(m.LANES[t] + g.randf_range(-2, 2), g.randf_range(0.8, 1.6), z + g.randf_range(-0.5, 0.5)))
	var aim := _qv(Vector3(g.randf_range(-0.4, 0.4), g.randf_range(-0.3, 0.3), -signf(pos.z) * g.randf_range(0.3, 1.0)))
	if k % 25 == 0:
		aim = Vector3(0.01, 1, 0.01)
	var pl: Dictionary = m.plan(pos, aim, piece if k % 40 != 1 else null)
	var outp = null
	if not pl.is_empty():
		var xf: Transform3D = pl.xf
		outp = {"a": [Cut.v3(pl.a.p), pl.a.b.eid, pl.a.junk], "b": [Cut.v3(pl.b.p), pl.b.b.eid, pl.b.junk] if pl.b != null else null,
			"basis": _basis(xf.basis), "origin": Cut.v3(xf.origin), "solid": pl.solid}
	var socks: Array = []
	for s in m.sockets(piece):
		socks.append([Cut.v3(s.p), s.b.eid, s.junk])
	return {"id": "plan#%d" % k, "in": {"ents": ents, "span": Cut.v3(span), "pos": Cut.v3(pos), "aim": Cut.v3(aim), "piece": k % 40 != 1},
		"out": {"plan": outp, "sockets": socks}}


func _state(m) -> Dictionary:
	var ents: Array = []
	for eid in m.game.entities:
		var e = m.game.entities[eid]
		if e.data != null and (e.data.has("span") or e.data.has("bbq")):
			ents.append([eid, Cut.v3(e.global_position), Cut.v3(e.linear_velocity), e.state, e.mass])
	var bodies: Array = []
	for pid in m.game.players_by_peer:
		var p = m.game.players_by_peer[pid]
		bodies.append([pid, p.grab_target.eid if p.grab_target != null else 0])
	return {"water_y": m.water_y, "junk": m.junk.duplicate(), "dunks": _pairs(m.dunks), "rips": _pairs(m.rips), "lost": m.lost,
		"across": m.across.duplicate(), "winner": m.winner, "junk_t": m._junk_t, "t": m._t, "sog": _pairs(m._sog),
		"wet": _pairs(m._wet), "flood_said": m._flood_said, "wall_y": m.wall.global_position.y, "wall_open": m.wall_open,
		"wall_t": m._wall_t, "wall_warned": m._wall_warned, "wall_opens": m.wall_opens, "sent_home": _pairs(m.sent_home),
		"points": [m._points(0), m._points(1)], "hud": [m.hud().center, m.hud().chips], "ents": ents, "bodies": bodies}


func _session(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var s := 5100 + sc
	seed(s)
	var rows: Array = []
	var n := g.randi_range(1, 6)
	for j in n:
		var p = m.FakeP.new()
		p.peer_id = 30 + j
		p.team = j % 2 if g.randf() < 0.85 else g.randi_range(0, 1)
		p.pname = "B%d" % j
		p._x_log = m.game._x_log
		m.game.players_by_peer[p.peer_id] = p
		m.teams[p.peer_id] = p.team
		rows.append([p.peer_id, p.team])
	m.wall = _ent(m, 10, {"wall": true}, Vector3.ZERO)
	m.water = _ent(m, 11, {"water": true}, Vector3(0, m.WATER_START, 0))
	var bbq: Array = []
	for t in 2:
		var gr = _ent(m, 20 + t, {"bbq": true}, m._bbq_home(t, false))
		gr.mass = 55.0
		m.grills[t] = gr.eid
		var co = _ent(m, 22 + t, {"bbq": true}, m._bbq_home(t, true))
		co.mass = 20.0
		m.coolers[t] = co.eid
	var spans: Array = []
	for j in 6:
		var span: Vector3 = [Vector3(3.4, 0.12, 0.5), Vector3(3.0, 0.1, 1.0), Vector3(3.8, 0.1, 0.58)][j % 3]
		var e = _ent(m, 40 + j, {"span": span, "junk": "Plank"}, _qv(Vector3(g.randf_range(-8, 8), 0.1, g.randf_range(-3, 8))), _q(g.randf_range(-PI, PI)))
		m.junk.append(e.eid)
		spans.append([e.eid, Cut.v3(span)])
	var init: Array = []
	for eid in m.game.entities:
		var e = m.game.entities[eid]
		if e.data.has("span") or e.data.has("bbq"):
			init.append([eid, Cut.v3(e.global_position), _basis(e.global_basis), e.mass, Cut.v3(e.data.span) if e.data.has("span") else null])
	m._t = [0.0, 100.0, 140.0, 200.0][sc % 4]
	var t0: float = m._t
	var steps: Array = [{"calls": [], "state": _state(m)}]
	var ops: Array = []
	for k in g.randi_range(120, 260):
		var dt := 1.0 / 60.0 if g.randf() < 0.3 else g.randf_range(0.1, 0.4)
		var op := {"dt": dt}
		var pl: Array = []
		for r in rows:
			var p = m.game.players_by_peer[r[0]]
			if g.randf() < 0.3:
				p.global_position = _qv(Vector3(g.randf_range(-9, 9), g.randf_range(0.5, 1.5) if g.randf() < 0.95 else -1.5, g.randf_range(-9, 9)))
				if g.randf() < 0.3:
					p.global_position = _qv(Vector3(g.randf_range(-1, 1), 1.0, g.randf_range(-6, 6)))
			if g.randf() < 0.1:
				var cands: Array = m.junk + [m.grills[0], m.grills[1], m.coolers[0], m.coolers[1]]
				var pick: int = cands[g.randi_range(0, cands.size() - 1)]
				p.grab_target = m.game.entities.get(pick) if g.randf() < 0.6 else null
			pl.append([r[0], Cut.v3(p.global_position), p.grab_target.eid if p.grab_target != null else 0])
		op["players"] = pl
		var el: Array = []
		for eid in m.game.entities:
			var e = m.game.entities[eid]
			if e.data == null or not (e.data.has("span") or e.data.has("bbq")):
				continue
			if g.randf() < 0.2:
				e.global_position = _qv(Vector3(g.randf_range(-9, 9), g.randf_range(-1.5, 1.0) if g.randf() < 0.3 else 0.2, g.randf_range(-9, 9)))
				if g.randf() < 0.3:
					e.global_position = _qv(Vector3(g.randf_range(-1.5, 1.5), 0.2, g.randf_range(-6, 6)))
				e.global_basis = Basis(Vector3.UP, _q(g.randf_range(-PI, PI)))
			if e.data.has("span"):
				if g.randf() < 0.05:
					e.state = g.randi_range(0, 2)
				if g.randf() < 0.1:
					e.set_meta("taped", g.randi_range(0, 2))
			e.linear_velocity = _qv(Vector3(g.randf_range(-2, 2), g.randf_range(-1, 1), g.randf_range(-2, 2)))
			el.append([eid, Cut.v3(e.global_position), _basis(e.global_basis), e.state, e.get_meta("taped", 0),
				Cut.v3(e.linear_velocity)])
		op["ents"] = el
		ops.append(op)
		m.server_tick(dt)
		var st := {"calls": _drain(m)}
		var big := false
		for c in st.calls:
			if c[0] != "respawn":
				big = true
		if k % 12 == 0 or big:
			st["state"] = _state(m)
		steps.append(st)
		if m.winner >= 0:
			break
	return {"id": "session#%d seed=%d" % [sc, s], "in": {"seed": s, "rows": rows, "t0": t0, "init": init, "ops": ops},
		"out": {"steps": steps}}
