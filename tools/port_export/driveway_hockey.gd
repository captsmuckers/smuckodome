extends RefCounted
## Golden cases: the pure parts of games/driveway_hockey/game.gd (C#: port/core/Modes/DrivewayHockey/HockeyRules.cs,
## tests: port/tests/Modes/DrivewayHockey/HockeyRules*Tests.cs).
##   consts:   tunables.
##   spawn:    side / home_dir / round_spawn / bench_spot / _bin_home over random teams.
##   assist:   _goal_assist(t, from, dir) (many near-post shots).
##   pass:     _pass_target(p, dir) over random teammates.
##   team:     spawn_data's team pick for a joining human (team_plan, fewer humans, more fillers).
##   hud:      round_lines() and hud()'s line swap.
##   bots:     bot_input(pid, t).
##   sessions: 30 seeded rounds: setup_round, then round_tick (without _bins_tick: engine side) with fixed random
##             bodies, buttons, puck positions and clocks; after every tick the rules state, the puck and bodies,
##             and the calls (respawn, reset_prop, dribble force, knock, announce, end_round) in order.
## Built from the real source with tools/port_export/_cut.gd (game.gd does not compile under --script).
## Global randomness (setup_round's oil spot, Gary's next trip) is seeded per session with seed(s).

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://games/driveway_hockey/game.gd"
const SRC := "games/driveway_hockey/game.gd"

const CONSTS := ["WIN_GOALS", "ROUND_T", "OT_T", "GOAL_PAUSE", "SHOT_R", "SHOT_BACK_R", "SHOT_V", "SHOT_LIFT", "SHOT_CD",
	"ASSIST_GOAL", "ASSIST_RANGE", "ASSIST_PASS_DEG", "FACEOFF_FREEZE", "MAX_PLAYERS", "PASS_V", "DRIB_R", "DRIB_K",
	"DRIB_D", "BIN_Z", "BIN_W", "BIN_X", "CAR_V", "CAR_EVERY", "CAR_FIRST", "CAR_WARN", "OIL_R", "CAN_IDLE_T", "HX", "HZ",
	"GW", "GH", "GD", "LANE_W", "CAR_PARK", "CAR_BODY", "CAN_R", "CAN_H", "CAN_NAME", "BOT_NAMES"]
const VARS := ["goals", "puck", "bins", "car", "oils", "my_bots", "_clock", "_pause", "_freeze_t", "_ot", "_prev_b",
	"_shot_cd", "_last_touch", "_shot_v", "_idle_t", "_bin_down", "_oob", "_car_state", "_car_t", "_car_dir",
	"_car_hit_cd", "crossings", "goals_by", "own_goals", "shots", "car_hits", "total_goals", "_lab"]
const FUNCS := ["_init", "side", "pname_of", "spawn_data", "bench_spot", "home_dir", "round_spawn", "setup_round",
	"_bin_home", "round_tick", "timeout_winners", "_player_tick", "_touch", "_shoot", "_pass_target", "_goal_assist",
	"_check_goal", "_goal", "_faceoff", "_check_can", "_car_tick", "_car_hits", "hud", "round_lines", "bot_input"]

const SHIMS := """
class FakeP:
	var peer_id := 0
	var pname := ""
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var aim_flat := Vector3(0, 0, -1)
	var facing := Vector3.ZERO
	var benched := false
	var vehicle = null
	var knocked := 0.0
	var eliminated := false
	var frozen := false
	var grab_target = null
	var _x_log: Array = []
	func knock(t: float) -> void:
		_x_log.append(["knock", peer_id, t])


class FakeProp:
	var name := ""
	var eid := 0
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var angular_velocity := Vector3.ZERO
	var mass := 1.0
	var continuous_cd := false
	var _x_log: Array = []
	func apply_central_force(f: Vector3) -> void:
		_x_log.append(["force", name, [f.x, f.y, f.z]])
	func set_meta2(_k, _v) -> void:
		pass


class FakeNet:
	var players := {}
	var lab := ""
	var peers := {}
	func is_peer(pid: int) -> bool:
		return peers.has(pid)


class FakeGame:
	var players_by_peer := {}
	var inputs := {}
	var _x_log: Array = []
	func announce(text: String, big := false) -> void:
		_x_log.append(["say", text, big])
	func fx(_k: String, _p: Vector3, _s := 1.0) -> void:
		pass
	func despawn(_eid: int) -> void:
		pass
	func spawn(kind: String, at, data: Dictionary):
		var o = FakeProp.new()
		o._x_log = _x_log
		o.name = "puck" if str(data.get("name", "")) == "SOUP CAN" else kind
		o.mass = float(data.get("mass", 1.0))
		o.global_position = at if at is Vector3 else at.origin
		return o


var Net: FakeNet = FakeNet.new()
var game: FakeGame = FakeGame.new()
var round_time := 0.0
var cam_dist := 0.0
var cam_pitch := 0.0
var spawn_center := Vector3.ZERO
var phase := "play"
var round_left := 0.0
var round_n := 1
var team_wins := [0, 0]
var teams := {}
var team_plan := {}
var _x_hud_lines: Array = []


func _x_super_hud() -> Dictionary:
	return {"lines": _x_hud_lines.duplicate()}


func respawn(p, where = null) -> void:
	game._x_log.append(["respawn", p.peer_id, [where.x, where.y, where.z]])


func reset_prop(prop, pos: Vector3) -> void:
	game._x_log.append(["reset", prop.name, [pos.x, pos.y, pos.z]])
	prop.global_position = pos
	prop.linear_velocity = Vector3.ZERO
	prop.angular_velocity = Vector3.ZERO


func end_round(winners: Array) -> void:
	game._x_log.append(["end", winners.duplicate()])


func _bins_tick(_dt: float) -> void:
	pass


func _log(_msg: String) -> void:
	pass


func _init_super() -> void:
	pass
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS, "swaps": {
		"_init": [["super._init()", "_init_super()"]],
		"hud": [["super.hud()", "{\"lines\": _x_hud_lines.duplicate()}"]],
		"_touch": [["puck.set_meta(", "puck.set_meta2("]]}})
	var mode_src := c.cut("res://scripts/modes/mode.gd", {"consts": ["TEAM_NAMES", "TEAM_COLORS"],
		"funcs": ["players", "team_of", "team_ids", "team_players", "team_spawn_data"]})
	S = c.build("driveway_hockey", ["extends RefCounted", SHIMS, body, mode_src])
	return S != null


static func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out


func _body(m, pid: int, team: int, pos: Vector3, nm := "") -> Object:
	var p = m.FakeP.new()
	p.peer_id = pid
	p.pname = nm
	p.global_position = pos
	p._x_log = m.game._x_log
	m.game.players_by_peer[pid] = p
	m.teams[pid] = team
	return p


func _rv(g: RandomNumberGenerator, lo: Vector3, hi: Vector3) -> Vector3:
	return (Vector3(g.randf_range(lo.x, hi.x), g.randf_range(lo.y, hi.y), g.randf_range(lo.z, hi.z)) * 16.0).round() / 16.0


func _flat_dir(g: RandomNumberGenerator) -> Vector3:
	var a := g.randf_range(-PI, PI)
	return Vector3(cos(a), 0, sin(a))


func run(w) -> void:
	if not _build():
		return
	var m = S.new()
	var out := {}
	for c in CONSTS:
		var v = m.get(c)
		out[c.to_lower()] = Cut.v3(v) if v is Vector3 else (Cut.v2(v) if v is Vector2 else v)
	out["round_time"] = m.round_time
	w.write_case("consts", SRC, [{"id": "consts", "in": {}, "out": out}])

	var g := RandomNumberGenerator.new()
	g.seed = 31337
	var items: Array = []
	for k in 60:
		m = S.new()
		var rows: Array = []
		for j in g.randi_range(1, 12):
			var pid := 10 + g.randi_range(0, 40)
			if m.teams.has(pid):
				continue
			var t := g.randi_range(0, 1)
			var hasb := g.randf() < 0.85
			if hasb:
				_body(m, pid, t, Vector3.ZERO)
			else:
				m.teams[pid] = t
			rows.append([pid, t, hasb])
		var spots: Array = []
		var froms: Array = []
		for r in rows:
			var from := _rv(g, Vector3(-14, 0, -8), Vector3(14, 2, 8))
			froms.append(Cut.v3(from))
			spots.append({"pid": r[0], "spawn": Cut.v3(m.round_spawn(r[0], 0)), "home": Cut.v3(m.home_dir(r[1], from))})
		items.append({"id": "spawn#%d" % k, "in": {"rows": rows, "froms": froms}, "out": {"spots": spots, "side": [m.side(0), m.side(1)],
			"bench": Cut.v3(m.bench_spot(null)), "bin_home": [Cut.v3(m._bin_home(0)), Cut.v3(m._bin_home(1))]}})
	w.write_case("spawn", SRC, items)

	items = []
	for k in 800:
		m = S.new()
		var t := g.randi_range(0, 1)
		var gx: float = -m.side(t) * m.HX
		var from := Vector3(gx - m.side(t) * -1.0 * g.randf_range(0.5, 12.0), g.randf_range(0.0, 0.5), g.randf_range(-6.0, 6.0))
		if k % 7 == 0:
			from = _rv(g, Vector3(-13, 0, -7), Vector3(13, 0.5, 7))
		var tz := g.randf_range(-5.0, 5.0)
		var dir := Vector3(gx - from.x, 0, tz - from.z).normalized()
		if k % 11 == 0:
			dir = _flat_dir(g)
		if k == 5:
			dir = Vector3(0, 0, 1)
		items.append({"id": "assist#%d" % k, "in": {"t": t, "from": Cut.v3(from), "dir": Cut.v3(dir)},
			"out": {"dir": Cut.v3(m._goal_assist(t, from, dir))}})
	w.write_case("assist", SRC, items)

	items = []
	for k in 300:
		m = S.new()
		var rows: Array = []
		var n := g.randi_range(1, 8)
		for j in n:
			var pos := _rv(g, Vector3(-13, 0.9, -7), Vector3(13, 1.2, 7))
			_body(m, 20 + j, g.randi_range(0, 1) if j > 0 else 0, pos)
			rows.append([20 + j, m.teams[20 + j], Cut.v3(pos)])
		var p = m.game.players_by_peer[20]
		var dir := _flat_dir(g)
		if n > 1 and g.randf() < 0.6:
			var q = m.game.players_by_peer[20 + g.randi_range(1, n - 1)]
			var to: Vector3 = q.global_position - p.global_position
			dir = Vector3(to.x, 0, to.z).normalized().rotated(Vector3.UP, g.randf_range(-0.3, 0.3))
		var best = m._pass_target(p, dir)
		items.append({"id": "pass#%d" % k, "in": {"rows": rows, "dir": Cut.v3(dir)}, "out": {"mate": best.peer_id if best != null else 0}})
	w.write_case("pass", SRC, items)

	items = []
	for k in 200:
		m = S.new()
		var rows: Array = []
		for j in g.randi_range(0, 8):
			var pid := 30 + j
			var bot := g.randf() < 0.5
			var hasb := g.randf() < 0.85
			var t := g.randi_range(0, 1)
			m.teams[pid] = t
			if bot:
				m.my_bots.append(pid)
			if hasb:
				_body(m, pid, t, Vector3.ZERO)
			rows.append([pid, t, bot, hasb])
		var pid := 77
		var peer := g.randf() < 0.85
		if peer:
			m.Net.peers[pid] = true
		var planned := g.randf() < 0.3
		if planned:
			m.team_plan[pid] = g.randi_range(0, 1)
		var already := g.randf() < 0.1
		if already:
			m.teams[pid] = g.randi_range(0, 1)
		var d: Dictionary = m.spawn_data(pid)
		items.append({"id": "team#%d" % k, "in": {"rows": rows, "peer": peer, "plan": m.team_plan.get(pid, -1),
			"already": m.teams.get(pid, -1) if already else -1}, "out": {"team": d.team}})
	w.write_case("team", SRC, items)

	items = []
	for k in 40:
		m = S.new()
		m.goals = [g.randi_range(0, 3), g.randi_range(0, 3)]
		m._ot = g.randf() < 0.4
		m.team_wins = [g.randi_range(0, 2), g.randi_range(0, 2)]
		var lines: Array = []
		for j in g.randi_range(0, 5):
			lines.append("L%d" % j)
		m._x_hud_lines = lines
		items.append({"id": "hud#%d" % k, "in": {"goals": m.goals, "ot": m._ot, "team_wins": m.team_wins, "lines": lines},
			"out": {"round_lines": m.round_lines(), "hud_lines": m.hud().lines}})
	w.write_case("hud", SRC, items)

	items = []
	for k in 400:
		items.append(_bot_item(g, k))
	w.write_case("bots", SRC, items)

	items = []
	for sc in 10:
		items.append(_car_run(g, sc))
	w.write_case("car", SRC, items)

	items = []
	for sc in 14:
		items.append(_session(g, sc))
	w.write_case("sessions", SRC, items)


func _bot_item(g: RandomNumberGenerator, k: int) -> Dictionary:
	var m = S.new()
	var rows: Array = []
	var n := g.randi_range(1, 8)
	for j in n:
		var pos := _rv(g, Vector3(-13, 0.9, -7), Vector3(13, 1.2, 7))
		_body(m, 50 + j, g.randi_range(0, 1), pos)
		rows.append([50 + j, m.teams[50 + j], Cut.v3(pos)])
	var has_puck := g.randf() < 0.95
	var pp := _rv(g, Vector3(-13, 0.2, -7), Vector3(13, 0.4, 7))
	if g.randf() < 0.3:
		var b0: Vector3 = m.game.players_by_peer[50].global_position
		pp = b0 + _rv(g, Vector3(-2, -0.7, -2), Vector3(2, -0.6, 2))
	if has_puck:
		m.puck = m.FakeProp.new()
		m.puck.global_position = pp
	m._car_state = ["park_n", "warn", "go", "go"][g.randi_range(0, 3)]
	var car_z := g.randf_range(-13.5, 13.5)
	var has_car := g.randf() < 0.9
	if has_car:
		m.car = m.FakeProp.new()
		m.car.global_position = Vector3(0, 0, car_z)
	var pid := 50 if g.randf() < 0.95 else 99
	var t := g.randf_range(0.0, 100.0)
	var d: Dictionary = m.bot_input(pid, t)
	return {"id": "bot#%d" % k, "in": {"rows": rows, "has_puck": has_puck, "puck": Cut.v3(pp), "car_state": m._car_state,
		"has_car": has_car, "car_z": car_z, "pid": pid, "t": t},
		"out": {"m": Cut.v2(d.get("m", Vector2.ZERO)), "a": Cut.v3(d.get("a", Vector3(0, 0, -1))), "b": int(d.get("b", 0))}}


func _snap(m) -> Dictionary:
	var bodies: Array = []
	for pid in m.game.players_by_peer:
		var p = m.game.players_by_peer[pid]
		bodies.append([pid, Cut.v3(p.linear_velocity), Cut.v3(p.facing)])
	return {"goals": m.goals.duplicate(), "total": m.total_goals.duplicate(), "clock": m._clock, "pause": m._pause,
		"freeze": m._freeze_t, "ot": m._ot, "round_left": m.round_left, "prev_b": _pairs(m._prev_b),
		"shot_cd": _pairs(m._shot_cd), "last_touch": m._last_touch, "shot_v": Cut.v3(m._shot_v), "idle": m._idle_t,
		"oob": _pairs(m._oob), "car_state": m._car_state, "car_t": m._car_t, "car_dir": m._car_dir,
		"car_z": m.car.global_position.z if m.car != null else 0.0, "car_cd": _pairs(m._car_hit_cd),
		"crossings": m.crossings, "goals_by": _pairs(m.goals_by), "own_goals": _pairs(m.own_goals),
		"shots": _pairs(m.shots), "car_hits": _pairs(m.car_hits),
		"puck": [Cut.v3(m.puck.global_position), Cut.v3(m.puck.linear_velocity), Cut.v3(m.puck.angular_velocity)],
		"bodies": bodies}


func _session(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var s := 8100 + sc
	seed(s)
	var roster: Array = []
	var n := g.randi_range(2, 6)
	for j in n:
		var pid := 60 + j
		var t := j % 2 if g.randf() < 0.8 else g.randi_range(0, 1)
		var nm := "H%d" % j
		var kind := g.randi_range(0, 1)   # 0 roster name, 1 body name
		var p = _body(m, pid, t, _rv(g, Vector3(-13, 0.9, -7), Vector3(13, 1.2, 7)), nm if kind == 1 else "")
		if kind == 0:
			m.Net.players[pid] = {"name": nm}
		roster.append([pid, t, kind, nm, Cut.v3(p.global_position)])
	m._car_dir = [-1.0, 1.0][g.randi_range(0, 1)]
	var car_dir0: float = m._car_dir
	var had_car := g.randf() < 0.5
	if had_car:
		m.car = m.FakeProp.new()
		m.car.name = "kinematic"
		m.car._x_log = m.game._x_log
		m.car.global_position = Vector3(0, 0, 3.0)
	m.setup_round(1)
	var steps: Array = [{"calls": _drain(m), "state": _snap(m)}]
	var ops: Array = []
	var nt := g.randi_range(60, 140)
	var focus := g.randf() < 0.6   # players crowd the can (shots, goals, dribbles)
	for k in nt:
		var dt := 1.0 / 60.0 if g.randf() < 0.5 else g.randf_range(0.05, 0.25)
		var rl := g.randf_range(0.0, 0.02) if g.randf() < 0.05 else g.randf_range(1.0, 60.0)
		var pk := _rv(g, Vector3(-17, -1.5, -9), Vector3(17, 3.0, 9))
		if focus and g.randf() < 0.7:
			pk = _rv(g, Vector3(-14.5, 0.2, -2.6), Vector3(14.5, 0.4, 2.6))
		var pv := _rv(g, Vector3(-3, 0, -3), Vector3(3, 0, 3)) if g.randf() < 0.6 else Vector3.ZERO
		var bodies: Array = []
		for pid in m.game.players_by_peer:
			var p = m.game.players_by_peer[pid]
			var pos := _rv(g, Vector3(-17, -2.5, -9.5), Vector3(17, 1.2, 9.5)) if g.randf() < 0.1 else pk + _rv(g, Vector3(-2.5, 0.4, -2.5), Vector3(2.5, 0.8, 2.5))
			if g.randf() < 0.15:
				pos = Vector3(_rv(g, Vector3(-2, 1, -14), Vector3(2, 1, 14)))
			var aim := (_flat_dir(g) * 64.0).round() / 64.0
			var fac := (_flat_dir(g) * 64.0).round() / 64.0 if g.randf() < 0.7 else Vector3.ZERO
			var vel := _rv(g, Vector3(-4, 0, -4), Vector3(4, 0, 4))
			var b := g.randi_range(0, 31)
			var flags := 0 if g.randf() < 0.8 else g.randi_range(1, 31)   # 1 benched 2 vehicle 4 knocked 8 eliminated 16 frozen
			var grab := g.randf() < 0.05
			p.global_position = pos
			p.aim_flat = aim
			p.facing = fac
			p.linear_velocity = vel
			p.benched = flags & 1 != 0
			p.vehicle = true if flags & 2 else null
			p.knocked = 1.0 if flags & 4 else 0.0
			p.eliminated = flags & 8 != 0
			p.frozen = flags & 16 != 0
			p.grab_target = true if grab else null
			m.game.inputs[pid] = {"b": b}
			bodies.append([pid, Cut.v3(pos), Cut.v3(aim), Cut.v3(fac), Cut.v3(vel), b, flags, grab])
		m.puck.global_position = pk
		m.puck.linear_velocity = pv
		m.round_left = rl
		m.phase = "play" if g.randf() < 0.97 else "post"
		ops.append({"dt": dt, "round_left": rl, "puck": [Cut.v3(pk), Cut.v3(pv)], "bodies": bodies, "phase": m.phase})
		m.round_tick(dt)
		var calls := _drain(m)
		steps.append({"calls": calls, "state": _snap(m)})
	return {"id": "session#%d seed=%d players=%d" % [sc, s, n], "in": {"seed": s, "roster": roster, "car_dir": car_dir0,
		"had_car": had_car, "ops": ops}, "out": {"steps": steps}}


func _drain(m) -> Array:
	var calls: Array = m.game._x_log.duplicate()
	m.game._x_log.clear()
	return calls


## Gary alone: _car_tick (and _car_hits) over a long stretch with players standing around his lane.
func _car_run(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var s := 8300 + sc
	seed(s)
	m.car = m.FakeProp.new()
	m._car_dir = [-1.0, 1.0][sc % 2]
	m._car_state = "park_n" if m._car_dir < 0.0 else "park_s"
	m.car.global_position = Vector3(0, 0, m.CAR_PARK if m._car_state == "park_n" else -m.CAR_PARK)
	m._car_t = g.randf_range(0.0, 5.0)
	var t0: float = m._car_t
	var rows: Array = []
	for j in g.randi_range(0, 5):
		var pid := 70 + j
		var nm := "G%d" % j
		_body(m, pid, j % 2, Vector3.ZERO, nm)
		rows.append([pid, nm])
	var ops: Array = []
	var steps: Array = []
	for k in 200:
		var dt := g.randf_range(0.05, 0.25)
		var poss: Array = []
		for pid in m.game.players_by_peer:
			var pos := _rv(g, Vector3(-2.0, 0.5, -9.0), Vector3(2.0, 2.6, 9.0))
			if k % 3 == 0:
				pos.x = 0.0 if g.randf() < 0.2 else pos.x
			m.game.players_by_peer[pid].global_position = pos
			m.game.players_by_peer[pid].linear_velocity = Vector3.ZERO
			poss.append(Cut.v3(pos))
		m._clock += dt
		m._car_tick(dt)
		ops.append([dt, poss])
		var vels: Array = []
		for pid in m.game.players_by_peer:
			vels.append(Cut.v3(m.game.players_by_peer[pid].linear_velocity))
		steps.append([m._car_state, m._car_t, m._car_dir, m.car.global_position.z, m.crossings, _pairs(m._car_hit_cd),
			_pairs(m.car_hits), vels, _drain(m)])
	return {"id": "car#%d seed=%d" % [sc, s], "in": {"seed": s, "dir": [-1.0, 1.0][sc % 2],
		"car_t": t0, "rows": rows, "ops": ops}, "out": {"steps": steps}}
