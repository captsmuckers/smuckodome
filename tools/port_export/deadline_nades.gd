extends RefCounted
## Golden cases: grenades in flight in games/deadline/game.gd (C#: port/core/Deadline/DeadlineRules.Nades.cs + Boom /
## KnockPlayers in DeadlineRules.Fire.cs; test: port/tests/Deadline/DeadlineNadesTests.cs). Area `deadline_nades`: the part of
## card P4-DL-23 that was left to the engine labs because _nade_tick casts physics rays.
##   sessions: 50 seeded rooms. The physics world is a scripted box (the walls x = -4 / 6, z = -5 / 7, a ceiling at y = 3.2:
##             _x_ray below; the C# test's host answers Ray() with the same maths), 1-4 players (some eliminated, a few
##             masses) and 1-4 live grenades (TONER, the CAKE decoy, a FAX: thrown by a player or by nobody, some COPIES).
##             Then up to 16 s of _nade_tick at 1/60 s (_nade_done, _boom, _knock_players run for real). Every tick that
##             logged something, and every 20th: the tick, the nades [id, pos, vel, t, rest, lured, booms], crowd.lures and
##             the log. After: every player's blame. _fax_step is a logged shim (the FAX flies home with rays: engine, card 40).
## Text swaps (_nade_tick): `get_world_3d().direct_space_state` -> `_x_space`, `PhysicsRayQueryParameters3D.create(` -> `_x_rq(`.
## Built on tools/port_export/_deadline_game.gd.

const G = preload("res://tools/port_export/_deadline_game.gd")
const SRC := "games/deadline/game.gd"

const CONSTS := ["HIT_PAY"]
const VARS := ["pl", "_nades", "double_t", "_now"]
const FUNCS := ["_nade_tick", "_nade_done", "_boom", "_knock_players", "_earn"]

const EXTRA := """
## The scripted world: planes [axis, value, normal].
const _X_PLANES := [[0, -4.0, Vector3(1, 0, 0)], [0, 6.0, Vector3(-1, 0, 0)], [2, -5.0, Vector3(0, 0, 1)], [2, 7.0, Vector3(0, 0, -1)],
	[1, 3.2, Vector3(0, -1, 0)]]


class FakeRq:
	var from := Vector3.ZERO
	var to := Vector3.ZERO
	var collision_mask := 0


class FakeSpace:
	var m
	func intersect_ray(rq) -> Dictionary:
		return m._x_ray(rq.from, rq.to)


var _x_space := FakeSpace.new()


func _x_init() -> void:
	_x_space.m = self


func _x_rq(from: Vector3, to: Vector3) -> FakeRq:
	var rq := FakeRq.new()
	rq.from = from
	rq.to = to
	return rq


## The first plane the segment crosses (t in [0, 1]): {position, normal}, or {} (logged as ["ray", from, to, hit?]).
func _x_ray(from: Vector3, to: Vector3) -> Dictionary:
	var best := -1.0
	var bn := Vector3.ZERO
	for pl3 in _X_PLANES:
		var ax: int = pl3[0]
		var den: float = to[ax] - from[ax]
		if den == 0.0:
			continue
		var t: float = (float(pl3[1]) - from[ax]) / den
		if t >= 0.0 and t <= 1.0 and (best < 0.0 or t < best):
			best = t
			bn = pl3[2]
	if best < 0.0:
		return {}
	return {"position": from + (to - from) * best, "normal": bn}


func players() -> Array:
	return game.players_by_peer.values()


func _fax_step(nd: Dictionary) -> bool:
	log.append(["fax_step", nd.id, nd.t])
	return float(nd.t) >= 1.6
"""


static func _j(v):
	if v is Vector2:
		return [v.x, v.y]
	if v is Vector3:
		return [v.x, v.y, v.z]
	if v is Array:
		return v.map(func(x): return _j(x))
	if v is Dictionary:
		var d := {}
		for k in v:
			d[str(k)] = _j(v[k])
		return d
	return v


func _q(g: RandomNumberGenerator, a: float, b: float) -> float:
	return roundf(g.randf_range(a, b) * 32.0) / 32.0


func run(w) -> void:
	var scr: GDScript = G.new().build("deadline_nades", {"consts": CONSTS, "vars": VARS, "funcs": FUNCS,
		"swaps": {"_nade_tick": [["get_world_3d().direct_space_state", "_x_space"], ["PhysicsRayQueryParameters3D.create(", "_x_rq("]]}}, EXTRA)
	if scr == null:
		return
	var g := RandomNumberGenerator.new()
	g.seed = 1736
	var items: Array = []
	for k in 50:
		var m = scr.new()
		m._x_init()
		var players: Array = []
		for j in g.randi_range(1, 4):
			var pid: int = [1, 2, 3, 940][j - 1]
			var pos := Vector3(_q(g, -3.5, 5.5), 1.0, _q(g, -4.5, 6.5))
			var p = G.add_player(m, pid, pos)
			p.mass = [1.0, 1.0, 60.0, 2.5][g.randi_range(0, 3)]
			p.eliminated = g.randf() < 0.15
			m.pl[pid] = {"blame": 0}
			players.append({"pid": pid, "pos": G.v3(pos), "mass": p.mass, "eliminated": p.eliminated})
		var nades: Array = []
		for j in g.randi_range(1, 4):
			var kind: String = ["toner", "toner", "cake", "fax"][g.randi_range(0, 3)]
			var by: int = players[g.randi_range(0, players.size() - 1)].pid if g.randf() < 0.85 else 0
			var nd := {"id": j + 1, "pos": Vector3(_q(g, -3.0, 5.0), _q(g, 0.3, 2.5), _q(g, -4.0, 6.0)),
				"vel": Vector3(_q(g, -12.0, 12.0), _q(g, -2.0, 9.0), _q(g, -12.0, 12.0)), "t": 0.0, "kind": kind, "by": by,
				"up": g.randf() < 0.3, "rest": false}
			if kind == "fax":
				nd["dir"] = Vector2(1, 0)
				nd["dmg"] = 100.0
				nd["hit"] = {}
			m._nades.append(nd)
			nades.append({"id": nd.id, "pos": G.v3(nd.pos), "vel": G.v3(nd.vel), "kind": kind, "by": by, "up": nd.up})
		var steps: Array = []
		for tick in 960:
			if m._nades.is_empty():
				break
			m._now += 1.0 / 60.0
			m._nade_tick(1.0 / 60.0)
			if m.log.is_empty() and tick % 20 != 0:
				continue
			var ns: Array = []
			for nd in m._nades:
				ns.append([nd.id, G.v3(nd.pos), G.v3(nd.vel), nd.t, nd.rest, nd.get("lured", -1.0), nd.get("booms", 0)])
			steps.append({"tick": tick, "nades": ns, "lures": _j(m.crowd.lures), "log": _j(m.log)})
			m.log.clear()
		var blame: Array = []
		for pid in m.pl:
			blame.append([pid, m.pl[pid].blame])
		items.append({"id": "nades#%d" % k, "in": {"players": players, "nades": nades}, "out": {"steps": steps, "blame": blame}})
	w.write_case("sessions", SRC, items)
