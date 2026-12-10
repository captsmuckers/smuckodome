extends RefCounted
## Golden cases: the Yoga Ball Sumo match rules of games/bumper/game.gd (C#: port/core/Modes/Bumper/BumperMatch.cs,
## tests: port/tests/Modes/Bumper/BumperMatchBTests.cs). Card P4-BUM-02.
##   stages:  server_start's stage order (seeded global shuffle, --bumper-map / lab fixed maps), _begin_match's round
##            time, _next_round's arena per round and round_banner.
##   spawn:   round_spawn on each arena under random tilts.
##   setup:   setup_round's pure part (outer ring, tables, sprinkler angle, seating everyone on a ball). _build_floor,
##            the sprinkler / junk / pie entities are the engine's (stubbed: they draw no random numbers here).
##   outs:    _outs_tick (+ _knocked_out, _to_lawn, _give_ball, _drop_ball, _local, _edge, _inside) on random rounds.
##   tick:    round_tick's end decision.        overtime: overtime_begin over random tiles and nets.
##   timeout: timeout_winners.                  pies: _pies_tick sessions.       splat: on_splat on a ball.
##   results: extra_results' arena line.
## Built from the real source with tools/port_export/_cut.gd (game.gd does not compile under --script). Every engine
## call is recorded in order by the fake game.

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://games/bumper/game.gd"
const SRC := "games/bumper/game.gd"

const CONSTS := ["MAPS", "MAP_IDS", "RINGS", "R_MAX", "BALL_R", "WARN", "SPR_R", "OT_FLOOR", "OT_DISC", "PIE"]
const FUNCS := ["_set_map", "_center", "_arena_xf", "_local", "pname_of", "_begin_match", "_next_round", "round_banner",
	"round_spawn", "setup_round", "round_tick", "_outs_tick", "_knocked_out", "_to_lawn", "_give_ball", "_drop_ball",
	"_alive_balls", "_alive", "_edge", "_inside", "overtime_begin", "timeout_winners", "_pies_tick", "on_splat",
	"extra_results"]

const SHIMS := """
class FakeEnt:
	extends Object
	var eid := 0
	var kind := ""
	var mass := 30.0
	var angular_damp := 0.0
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var last_v := Vector3.ZERO
	func enter(_p) -> void:
		pass


class FakeP:
	extends Object
	var peer_id := 0
	var pname := ""
	var eliminated := false
	var color := Color.WHITE


class FakeGame:
	extends RefCounted
	var calls: Array = []
	var players_by_peer := {}
	var entities := {}
	var inputs := {}
	var next_eid := 100
	func spawn(kind: String, at, d: Dictionary):
		var e := FakeEnt.new()
		e.eid = next_eid
		next_eid += 1
		e.kind = kind
		var pos: Vector3 = at.origin if at is Transform3D else at
		e.global_position = pos
		entities[e.eid] = e
		calls.append(["spawn", kind, e.eid, [pos.x, pos.y, pos.z]])
		return e
	func despawn(eid: int) -> void:
		calls.append(["despawn", eid])
		var e = entities.get(eid)
		entities.erase(eid)
		if e != null and is_instance_valid(e):
			e.free()
	func fx(kind: String, pos: Vector3, s: float = 1.0) -> void:
		calls.append(["fx", kind, [pos.x, pos.y, pos.z], s])
	func announce(text: String, big := false) -> void:
		calls.append(["say", text, big])


var game = FakeGame.new()
var Net := {"lab": "", "short_rounds": false, "players": {}}
var map_id := "pool"
var M: Dictionary = MAPS["pool"]
var stage_order: Array = []
var stages_played: Array = []
var _banners: Array = []
var balls := {}
var ball_of := {}
var _prev_v := {}
var _pair_cd := {}
var last_hit := {}
var out_order: Array = []
var tiles: Array = []
var _rings_left: Array = []
var nets: Array = []
var arena_basis := Basis()
var sprinkler = null
var _spr_h := -0.7
var _spr_ang := 0.0
var _spr_on := false
var junk: Array = []
var _junk_t := 0.0
var _pie_t := 0.0
var _tables: Array = []
var _piles: Array = []
var _clock := 0.0
var _outer := 2
var knockoffs := {}
var assists := {}
var pie_ball_hits := {}
var self_falls := {}
var _all_pies: Array = []
var _ot_rounds := 0
var _pies_left_over := 0
var _respawned_in_countdown := 0
var level_seed := 0
var phase := "play"
var round_n := 1
var round_time := 75.0
var kill_y := -12.0
var round_points := {}
var x_every: Array = []


func everyone() -> Array:
	return x_every.duplicate()


func respawn(p, pos: Vector3) -> void:
	game.calls.append(["respawn", p.peer_id, [pos.x, pos.y, pos.z]])


func end_round(w: Array) -> void:
	game.calls.append(["end", w.duplicate()])


func add_points(pid: int, n: float) -> void:
	round_points[pid] = round_points.get(pid, 0.0) + n
	game.calls.append(["points", pid, n])


func bump(d: Dictionary, pid: int, n := 1.0) -> void:
	var v = d.get(pid, 0.0) + n
	d.erase(pid)
	d[pid] = v


func count_pie_hit(_prop, _body) -> void:
	pass


func award(_lines: Array, _d: Dictionary, _fmt: String, _kind := "fame") -> int:
	return 0


func _tint(node, on: bool) -> void:
	game.calls.append(["tint", node.eid, on])


func _build_floor() -> void:
	pass


func _lab_setup() -> void:
	pass
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": CONSTS, "funcs": FUNCS, "swaps": {
		"_next_round": [["super._next_round()", "pass"]],
		"_begin_match": [["\t_next_round()", "\tpass"]],
		"extra_results": [["LevelSeed.label(level_seed, \"Floors\", \"Classic floors\")", "\"(floors)\""]],
	}})
	S = c.build("bumper_match", ["extends RefCounted", SHIMS, body])
	return S != null


static func _r(g: RandomNumberGenerator, a: float, b: float) -> float:
	return roundf(g.randf_range(a, b) * 64.0) / 64.0


static func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out


static func _basis(g: RandomNumberGenerator) -> Basis:
	if g.randf() < 0.3:
		return Basis()
	var a := g.randf_range(0.0, TAU)
	return Basis(Vector3(cos(a), 0, sin(a)), deg_to_rad(_r(g, -9.0, 9.0)))


static func _bas(b: Basis) -> Array:
	return [Cut.v3(b.x), Cut.v3(b.y), Cut.v3(b.z)]


func _drain(m) -> Array:
	var c: Array = m.game.calls
	m.game.calls = []
	return c


## n players (some with only a body, some named in Net.players), all in everyone().
func _people(m, g: RandomNumberGenerator, n: int) -> Array:
	var rows: Array = []
	for j in n:
		var p = m.FakeP.new()
		p.peer_id = 40 + j
		p.pname = "Ball%d" % j
		var kind := g.randi_range(0, 3)
		if kind != 3:
			m.game.players_by_peer[p.peer_id] = p
		else:
			p.free()
		if kind == 1:
			m.Net.players[40 + j] = {"name": "Net%d" % j}
		m.x_every.append(40 + j)
		rows.append([40 + j, kind])
	return rows


func _state(m) -> Dictionary:
	var bo: Array = []
	for pid in m.ball_of:
		var v = m.ball_of[pid]
		bo.append([pid, v.eid if is_instance_valid(v) else -1])
	var bs: Array = []
	for eid in m.balls:
		bs.append([eid, m.balls[eid].pid, m.balls[eid].yaw])
	var el: Array = []
	for pid in m.game.players_by_peer:
		el.append([pid, m.game.players_by_peer[pid].eliminated])
	var lh: Array = []
	for k in m.last_hit:
		lh.append([k, m.last_hit[k][0], m.last_hit[k][1], m.last_hit[k][2]])
	return {"ball_of": bo, "balls": bs, "out_order": m.out_order.duplicate(), "knockoffs": _pairs(m.knockoffs),
		"assists": _pairs(m.assists), "self_falls": _pairs(m.self_falls), "pie_ball_hits": _pairs(m.pie_ball_hits),
		"points": _pairs(m.round_points), "respawned": m._respawned_in_countdown, "eliminated": el, "last_hit": lh}


func run(w) -> void:
	if not _build():
		return
	var g := RandomNumberGenerator.new()
	g.seed = 827910
	_stages(w, g)
	_spawn(w, g)
	_setup(w, g)
	_outs(w, g)
	_tick(w, g)
	_overtime(w, g)
	_timeout(w, g)
	_pies(w, g)
	_splat(w, g)
	_results(w, g)


func _stages(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	var k := 0
	for fixed in ["", "pool", "tramp", "deck"]:
		for rep in 6:
			var m = S.new()
			var s := 3300 + k
			k += 1
			seed(s)
			m.stage_order = m.MAP_IDS.duplicate()
			m.stage_order.shuffle()
			if fixed != "":
				m.stage_order = [fixed, fixed, fixed]
			var lab: String = ["", "bumper_knock", "bumper_pies", "bumper_stages", "bumper_overtime", "smoke"][rep]
			m.Net.lab = lab
			m.Net.short_rounds = rep % 2 == 1
			m.round_time = 75.0
			m._begin_match()
			var maps: Array = []
			for rn in range(0, 6):
				m.round_n = rn
				m._next_round()
				maps.append([m.map_id, m.round_banner()])
			items.append({"id": "stages#%d fixed=%s lab=%s" % [k, fixed, lab], "in": {"seed": s, "fixed": fixed, "lab": lab,
				"short": m.Net.short_rounds}, "out": {"order": m.stage_order, "round_time": m.round_time, "maps": maps,
				"played": m.stages_played, "banners": m._banners}})
	w.write_case("stages", SRC, items)


func _spawn(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	for c in 120:
		var m = S.new()
		var map: String = m.MAP_IDS[c % 3]
		m._set_map(map)
		var b := _basis(g)
		m.arena_basis = b
		m._outer = g.randi_range(1, 3)
		var n := g.randi_range(0, 16)
		for j in n:
			m.x_every.append(j + 1)
		var pts: Array = []
		for i in range(0, n + 2):
			pts.append(Cut.v3(m.round_spawn(0, i)))
		var lp := Vector3(_r(g, -12, 12), _r(g, -3, 3), _r(g, -12, 12))
		items.append({"id": "spawn#%d %s n=%d" % [c, map, n], "in": {"map": map, "basis": _bas(b), "outer": m._outer, "n": n,
			"world": Cut.v3(lp)}, "out": {"pts": pts, "local": Cut.v3(m._local(lp))}})
	w.write_case("spawn", SRC, items)


func _setup(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	for c in 40:
		var m = S.new()
		var s := 5100 + c
		seed(s)
		var map: String = m.MAP_IDS[c % 3]
		m._set_map(map)
		var b := _basis(g)
		m.arena_basis = b
		var n := g.randi_range(1, 9)
		var rows := _people(m, g, n)
		m._clock = 33.0
		m.last_hit[40] = [41, 2.0, "ball"]
		m.out_order = [40]
		# last round's balls: some players still on one, plus a stale pid
		var stale: Array = []
		for pid in m.x_every:
			if g.randf() < 0.5 and m.game.players_by_peer.has(pid):
				m._give_ball(m.game.players_by_peer[pid], Vector3(1, 2, 3))
				stale.append(pid)
		_drain(m)
		m.setup_round(1)
		var tables: Array = []
		for t in m._tables:
			tables.append(Cut.v3(t))
		items.append({"id": "setup#%d %s n=%d" % [c, map, n], "in": {"seed": s, "map": map, "basis": _bas(b), "people": rows,
			"stale": stale}, "out": {"outer": m._outer, "spr_ang": m._spr_ang, "tables": tables, "calls": _drain(m),
			"state": _state(m), "clock": m._clock, "junk_t": m._junk_t}})
	w.write_case("setup", SRC, items)


## Random tiles for _edge: [ring, state] over the layout of `outer`.
func _tiles(m, g: RandomNumberGenerator, outer: int) -> Array:
	var rows: Array = []
	m.tiles = []
	for k in range(0, outer + 1):
		var cnt: int = 1 if k == 0 else [10, 14, 18][k - 1]
		var gone := g.randf() < 0.3
		for t in cnt:
			var st := "solid"
			var r := g.randf()
			if gone or r < 0.15:
				st = ["fall", "gone"][g.randi_range(0, 1)]
			elif r < 0.3:
				st = "warn"
			var node = m.game.spawn("kinematic", Vector3.ZERO, {})
			m.tiles.append({"node": node, "ring": k, "state": st, "t": 0.0})
			rows.append([k, st, node.eid])
	return rows


func _outs(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	for c in 180:
		var m = S.new()
		var s := 7700 + c
		var map: String = m.MAP_IDS[c % 3]
		m._set_map(map)
		var b := _basis(g)
		m.arena_basis = b
		m._outer = g.randi_range(2, 3)
		var tl := _tiles(m, g, m._outer)
		m.phase = ["play", "play", "play", "countdown", "post"][g.randi_range(0, 4)]
		m.Net.lab = "" if g.randf() < 0.85 else ["bumper_knock", "bumper_pies"][g.randi_range(0, 1)]
		m._clock = _r(g, 0.0, 60.0)
		var n := g.randi_range(1, 7)
		var rows := _people(m, g, n)
		var bl: Array = []
		for pid in m.x_every:
			var r := g.randf()
			if r < 0.15:
				continue
			var p = m.game.players_by_peer.get(pid)
			var pos := Vector3.ZERO
			var u := g.randf()
			var rad := _r(g, 0.0, 13.0)
			var a := g.randf_range(0.0, TAU)
			var y := 0.8
			if u < 0.3:
				y = _r(g, -2.0, 0.5)
			elif u < 0.4:
				y = _r(g, -16.0, -9.0)
			elif u < 0.6:
				y = _r(g, 0.0, 3.0)
			var lp := Vector3(cos(a) * rad, y, sin(a) * rad)
			pos = m._arena_xf() * lp
			var e = m.game.spawn("vehicle", pos, {})
			m.ball_of[pid] = e
			m.balls[e.eid] = {"pid": pid, "yaw": 0.0}
			var valid := r > 0.22
			bl.append([pid, e.eid, Cut.v3(pos), valid])
			if not valid:
				m.balls.erase(e.eid)
				m.game.entities.erase(e.eid)
				e.free()
		var hits: Array = []
		for pid in m.x_every:
			if g.randf() < 0.5:
				var by: int = [0, pid, 40 + g.randi_range(0, 7)][g.randi_range(0, 2)]
				var at := _r(g, m._clock - 6.0, m._clock)
				var kind: String = "pie" if g.randf() < 0.3 else "ball"
				m.last_hit[pid] = [by, at, kind]
				hits.append([pid, by, at, kind])
		var ko41 := g.randf() < 0.3
		if ko41:
			m.knockoffs[41] = 2.0
		_drain(m)
		var next_eid: int = m.game.next_eid
		seed(s)
		m._outs_tick()
		items.append({"id": "outs#%d %s %s n=%d" % [c, map, m.phase, n], "in": {"seed": s, "map": map, "basis": _bas(b),
			"outer": m._outer, "tiles": tl, "phase": m.phase, "lab": m.Net.lab, "clock": m._clock, "people": rows, "balls": bl,
			"hits": hits, "ko41": ko41,
			"next_eid": next_eid},
			"out": {"calls": _drain(m), "state": _state(m)}})
	w.write_case("outs", SRC, items)


func _tick(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	for c in 80:
		var m = S.new()
		var n := g.randi_range(0, 4)
		var rows := _people(m, g, n)
		var bl: Array = []
		for pid in m.x_every:
			if g.randf() < 0.6:
				var e = m.game.spawn("vehicle", Vector3.ZERO, {})
				m.ball_of[pid] = e
				bl.append(pid)
		m.Net.lab = "" if g.randf() < 0.8 else "bumper_pies"
		_drain(m)
		m.round_tick(0.016)
		items.append({"id": "tick#%d n=%d" % [c, n], "in": {"people": rows, "balls": bl, "lab": m.Net.lab},
			"out": {"calls": _drain(m), "alive": m._alive()}})
	w.write_case("tick", SRC, items)


func _overtime(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	for c in 40:
		var m = S.new()
		var s := 9100 + c
		m._outer = g.randi_range(1, 3)
		var tl := _tiles(m, g, m._outer)
		m._rings_left = [[], [1, 2], [3], []]
		var nt: Array = []
		for k in g.randi_range(0, 4):
			var st: String = ["up", "fall", "gone"][g.randi_range(0, 2)]
			m.nets.append({"state": st, "t": 0.0})
			nt.append(st)
		m._ot_rounds = c % 2
		_drain(m)
		seed(s)
		var ret: bool = m.overtime_begin([])
		var tout: Array = []
		for t in m.tiles:
			tout.append([t.state, t.t])
		items.append({"id": "overtime#%d" % c, "in": {"seed": s, "tiles": tl, "nets": nt, "ot": m._ot_rounds - 1},
			"out": {"ret": ret, "tiles": tout, "nets": m.nets.map(func(x): return x.state), "rings_left": m._rings_left,
				"ot": m._ot_rounds, "calls": _drain(m)}})
	w.write_case("overtime", SRC, items)


func _timeout(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	for c in 80:
		var m = S.new()
		var n := g.randi_range(0, 6)
		var rows := _people(m, g, n)
		var bl: Array = []
		var pts: Array = []
		for pid in m.x_every:
			if g.randf() < 0.7:
				m.ball_of[pid] = m.game.spawn("vehicle", Vector3.ZERO, {})
				bl.append(pid)
			if g.randf() < 0.6:
				var v := float(g.randi_range(0, 2))
				m.round_points[pid] = v
				pts.append([pid, v])
		items.append({"id": "timeout#%d" % c, "in": {"people": rows, "balls": bl, "points": pts},
			"out": {"w": m.timeout_winners()}})
	w.write_case("timeout", SRC, items)


func _pies(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	for c in 30:
		var m = S.new()
		var s := 4400 + c
		seed(s)
		var map: String = m.MAP_IDS[c % 3]
		m._set_map(map)
		var has_tables := c % 7 != 3
		if has_tables:
			for i in 4:
				var a := (i + 0.5) * TAU / 4.0
				m._tables.append(m.M.c + Vector3(cos(a), 0, sin(a)) * (m.R_MAX + 4.0) + Vector3(0, 1.0, 0))
				m._piles.append([])
		m.Net.lab = "bumper_pies" if c % 5 == 0 else ""
		m._pie_t = _r(g, -1.0, 3.0)
		var pie_t0: float = m._pie_t
		var steps: Array = []
		for k in 30:
			var dt := _r(g, 0.1, 1.2)
			var ops: Array = []
			if g.randf() < 0.2:
				m.out_order.append(50 + k)
				ops.append(["out"])
			# some pies get thrown (moved away) or used up (freed)
			for i in m._piles.size():
				for id in m._piles[i]:
					var e = m.game.entities.get(id)
					if e == null:
						continue
					var r := g.randf()
					if r < 0.1:
						e.global_position += Vector3(_r(g, -4, 4), 0, _r(g, -4, 4))
						ops.append(["move", id, Cut.v3(e.global_position)])
					elif r < 0.15:
						m.game.entities.erase(id)
						e.free()
						ops.append(["free", id])
			_drain(m)
			m._pies_tick(dt)
			steps.append({"in": {"dt": dt, "ops": ops}, "out": {"calls": _drain(m), "pie_t": m._pie_t, "piles": m._piles.duplicate(true),
				"all": m._all_pies.duplicate()}})
		items.append({"id": "pies#%d %s" % [c, map], "in": {"seed": s, "map": map, "tables": has_tables, "lab": m.Net.lab,
			"pie_t": pie_t0, "steps": steps.map(func(x): return x["in"])},
			"out": {"steps": steps.map(func(x): return x["out"])}})
	w.write_case("pies", SRC, items)


func _splat(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	for c in 150:
		var m = S.new()
		m._clock = _r(g, 0.0, 50.0)
		var prop = m.FakeEnt.new()
		prop.last_v = Vector3(_r(g, -8, 8), _r(g, -3, 3), _r(g, -8, 8)) if g.randf() < 0.7 else Vector3(_r(g, -0.3, 0.3), 1.0, _r(g, -0.3, 0.3))
		prop.global_position = Vector3(_r(g, -5, 5), _r(g, 0, 3), _r(g, -5, 5))
		var who: int = [0, 7, 8, 9][g.randi_range(0, 3)]
		if who != 0 or g.randf() < 0.5:
			prop.set_meta("last_toucher", who)
		var body = m.FakeEnt.new()
		body.eid = 33
		body.global_position = Vector3(_r(g, -5, 5), _r(g, 0, 3), _r(g, -5, 5))
		if c % 9 == 4:
			body.global_position = Vector3(prop.global_position.x, body.global_position.y, prop.global_position.z)
		body.linear_velocity = Vector3(_r(g, -5, 5), _r(g, -2, 2), _r(g, -5, 5))
		var veh := c % 6 != 0
		if veh:
			body.set_meta("is_vehicle", true)
		var ours := c % 8 != 1
		var pid: int = [7, 8, 9][g.randi_range(0, 2)]
		if ours:
			m.balls[33] = {"pid": pid, "yaw": 0.0}
		if g.randf() < 0.3:
			m.pie_ball_hits[who] = 1.0
		var ins := {"clock": m._clock, "last_v": Cut.v3(prop.last_v), "prop_pos": Cut.v3(prop.global_position), "who": who,
			"pos": Cut.v3(body.global_position), "vel": Cut.v3(body.linear_velocity), "vehicle": veh, "ours": ours, "pid": pid,
			"prior": m.pie_ball_hits.has(who)}
		m.on_splat(prop, body)
		items.append({"id": "splat#%d" % c, "in": ins, "out": {"vel": Cut.v3(body.linear_velocity), "state": _state(m)}})
		prop.free()
		body.free()
	w.write_case("splat", SRC, items)


func _results(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	for c in 20:
		var m = S.new()
		var played: Array = []
		for k in g.randi_range(0, 4):
			played.append(m.MAP_IDS[g.randi_range(0, 2)])
		m.stages_played = played
		items.append({"id": "results#%d" % c, "in": {"played": played}, "out": {"line": m.extra_results()[0]}})
	w.write_case("results", SRC, items)
