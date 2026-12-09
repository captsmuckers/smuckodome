extends RefCounted
## Golden cases: the pure parts of games/_template/game.gd, the mini-game kit's starter game (KING OF THE KIDDIE POOL)
## (C#: port/core/Modes/Template/TemplateRules.cs, tests: port/tests/Modes/Template/TemplateRulesTests.cs).
##   consts:  POOL, POOL_R, ARENA, round_time.
##   spawn:   round_spawn(pid, i) for 1..16 players (players().size()).
##   tick:    round_tick(dt): who scores (add_points calls, recorded) for random bodies around the pool.
##   lines:   round_lines() for random round_points (names: Net.players, then the body's pname, else "someone").
##   bots:    bot_input(pid, t) for random bodies and times ({} when the pid has no body).
## Built from the real source with tools/port_export/_cut.gd (game.gd does not compile under --script).

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://games/_template/game.gd"
const SRC := "games/_template/game.gd"

const SHIMS := """
class FakeP:
	var peer_id := 0
	var pname := ""
	var global_position := Vector3.ZERO


class FakeNet:
	var players := {}


class FakeGame:
	var players_by_peer := {}


var Net = FakeNet.new()
var game = FakeGame.new()
var round_time := 0.0
var cam_dist := 0.0
var cam_pitch := 0.0
var spawn_center := Vector3.ZERO
var round_points := {}
var _x_added: Array = []


func add_points(pid: int, n: float) -> void:
	_x_added.append([pid, n])
"""


func _frame(d: Dictionary):
	if d.is_empty():
		return null
	var m: Vector2 = d.get("m", Vector2.ZERO)
	var r: Vector2 = d.get("r", Vector2.ZERO)
	var a: Vector3 = d.get("a", Vector3(0, 0, -1))
	return {"m": Cut.v2(m), "r": Cut.v2(r), "a": Cut.v3(a), "b": int(d.get("b", 0))}


func run(w) -> void:
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": ["POOL", "POOL_R", "ARENA"],
		"funcs": ["_init", "round_spawn", "round_tick", "round_lines", "bot_input"]})
	var mode_src := c.cut("res://scripts/modes/mode.gd", {"funcs": ["pname_of", "players"]})
	var scr: GDScript = c.build("template", ["extends RefCounted", SHIMS, body, mode_src])
	if scr == null:
		return
	var m = scr.new()
	w.write_case("consts", SRC, [{"id": "consts", "in": {}, "out": {"pool": Cut.v3(m.POOL), "pool_r": m.POOL_R,
		"arena": m.ARENA, "round_time": m.round_time}}])

	var items: Array = []
	for n in range(1, 17):
		m = scr.new()
		for k in n:
			var p = m.FakeP.new()
			p.peer_id = 100 + k
			m.game.players_by_peer[p.peer_id] = p
		for i in n:
			items.append({"id": "n=%d i=%d" % [n, i], "in": {"n": n, "i": i}, "out": {"pos": Cut.v3(m.round_spawn(100 + i, i))}})
	w.write_case("spawn", SRC, items)

	var g := RandomNumberGenerator.new()
	g.seed = 9401
	items = []
	for k in 300:
		m = scr.new()
		var bodies: Array = []
		for j in g.randi_range(0, 6):
			var p = m.FakeP.new()
			p.peer_id = 10 + j
			var rr := g.randf_range(0.0, 3.0) if g.randf() < 0.7 else g.randf_range(2.1, 2.3)
			var aa := g.randf_range(-PI, PI)
			p.global_position = Vector3(cos(aa) * rr, g.randf_range(-0.5, 2.0), sin(aa) * rr)
			m.game.players_by_peer[p.peer_id] = p
			bodies.append([p.peer_id, Cut.v3(p.global_position)])
		var dt := g.randf_range(0.0, 0.05)
		m.round_tick(dt)
		items.append({"id": "tick#%d" % k, "in": {"bodies": bodies, "dt": dt}, "out": {"added": m._x_added}})
	w.write_case("tick", SRC, items)

	items = []
	for k in 120:
		m = scr.new()
		var pts: Array = []
		var names: Array = []
		for j in g.randi_range(0, 5):
			var pid := 20 + j
			var v := g.randf_range(0.0, 60.0) if g.randf() < 0.9 else float(g.randi_range(0, 3)) + 0.5
			m.round_points[pid] = v
			pts.append([pid, v])
			var kind := g.randi_range(0, 2)   # 0 roster name, 1 body pname, 2 nobody
			var nm := "P%d" % g.randi_range(0, 99)
			if kind == 0:
				m.Net.players[pid] = {"name": nm}
			elif kind == 1:
				var p = m.FakeP.new()
				p.peer_id = pid
				p.pname = nm
				m.game.players_by_peer[pid] = p
			names.append([pid, kind, nm])
		items.append({"id": "lines#%d" % k, "in": {"points": pts, "names": names}, "out": {"lines": m.round_lines()}})
	w.write_case("lines", SRC, items)

	items = []
	for k in 300:
		m = scr.new()
		var pid := g.randi_range(1, 40)
		var has := g.randf() < 0.9
		var pos := Vector3(g.randf_range(-9.0, 9.0), g.randf_range(0.0, 2.0), g.randf_range(-9.0, 9.0))
		if k % 50 == 0:
			pos = Vector3(0, 1, 0)   # on the pool centre: zero move
		if has:
			var p = m.FakeP.new()
			p.peer_id = pid
			p.global_position = pos
			m.game.players_by_peer[pid] = p
		var t := g.randf_range(0.0, 200.0)
		items.append({"id": "bot#%d" % k, "in": {"pid": pid, "has": has, "pos": Cut.v3(pos), "t": t}, "out": {"frame": _frame(m.bot_input(pid, t))}})
	w.write_case("bots", SRC, items)
