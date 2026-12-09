extends RefCounted
## Golden cases: the pure parts of games/lawn_chairs/game.gd (musical chairs; C#: port/core/Modes/LawnChairs/ChairRules.cs,
## tests: port/tests/Modes/LawnChairs/ChairRules*Tests.cs).
##   consts:   tunables.
##   ring:     out_per_stop, _wanted_for, ring_radius, round_spawn (roster sizes), _flat, _outside.
##   sessions: 24 seeded rounds: setup_round (the chair ring, the dog plan), then ticks of the stage machine
##             (_begin_round, _prune, _stage_tick: music / fake / hush / SIT! / check / reveal, lobbed chairs, the dog's
##             start, upright chairs), with fixed random sitting (_seat), drag-offs (_unseat with credit), lost chairs,
##             chair moves and the buzzer's overtime_begin; timeout_winners at the end. After every op the stage, the
##             seats, the chairs and every engine call in order.
## Built from the real source with tools/port_export/_cut.gd (game.gd does not compile under --script). The chairs and
## the dog are Objects (freed = a lost chair: is_instance_valid false). Shims: the radio (_set_radio logs its
## state), collision exceptions (_drop_all_exceptions), the round machine's everyone() / add_points / end_round.

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://games/lawn_chairs/game.gd"
const SRC := "games/lawn_chairs/game.gd"

const CONSTS := ["YARD", "MUSIC_FIRST", "MUSIC_NEXT", "MUSIC_R3", "MUSIC_AFTER_FAKE", "HUSH", "FAKE_LEN", "SIT_WINDOW", "REVEAL",
	"OT_REVEAL", "OT_MUSIC", "SIT_R", "UNSEAT_DIST", "FAKE_P", "FAKE_MAX", "DOG_DELAY", "REFILL_MAX", "LOB_LATE",
	"POINTS_TO_WIN", "SMALL_BELOW", "DOGHOUSE", "DOG_HOME", "SEAT_LOCAL", "CHAIR", "DOG"]
const VARS := ["radio", "chairs", "alive", "small_mode", "_chairs_at_stop", "_ot_rounds", "seat_of", "sitter_of", "stage",
	"stage_t", "stop_i", "fakes", "next_fake", "cfg_round", "pending_win", "reveal_text", "held_since", "holder_of", "slap_log",
	"_sep", "_now", "_hands_off_said", "_first_out_done", "_music_id", "outs_log", "sit_time", "_nobody", "_drag_replays",
	"_spared", "_lobs", "_lob_cd", "dog", "dog_state", "dog_chair", "dog_t", "dog_life", "dog_plan", "dog_runs",
	"seated_total", "steals", "heckle_steals", "first_out", "_lab_hold", "_li"]
const FUNCS := ["out_per_stop", "_wanted_for", "_wanted", "_roster", "ring_radius", "_ring_offset", "round_spawn",
	"_spawn_ring", "_spawn_chair", "_seat_pt", "_flat", "_upright", "_outside", "setup_round", "_begin_round", "_stage_tick",
	"_start_music", "_count_sits", "_check", "_live_chairs", "pname_of", "_longest_sitter", "_score", "_knock_out",
	"_reveal_end", "_finish", "overtime_begin", "overtime_center", "timeout_winners", "_prune_chairs", "_manage_chairs",
	"_lob_chair", "_upright_all", "_prune", "_seat", "_unseat", "_dog_start", "_dog_gone", "hud"]

const SHIMS := """
class FakeP:
	var peer_id := 0
	var pname := ""
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var angular_velocity := Vector3.ZERO
	var eliminated := false
	var mass := 1.0
	var _x_log: Array = []
	func add_collision_exception_with(_o) -> void:
		pass
	func apply_central_impulse(v: Vector3) -> void:
		_x_log.append(["imp", peer_id, [v.x, v.y, v.z]])


class FakeChair extends Object:
	var eid := 0
	var state := 0
	var global_transform := Transform3D()
	var linear_velocity := Vector3.ZERO
	var angular_velocity := Vector3.ZERO
	var last_v := Vector3.ZERO
	var global_position: Vector3:
		get:
			return global_transform.origin
		set(v):
			global_transform.origin = v
	var global_basis: Basis:
		get:
			return global_transform.basis
		set(b):
			global_transform.basis = b
	func to_global(v: Vector3) -> Vector3:
		return global_transform * v
	func add_collision_exception_with(_o) -> void:
		pass


class FakeNet:
	var players := {}
	var lab := ""


class FakeGame:
	var players_by_peer := {}
	var inputs := {}
	var next_eid := 7000
	var made: Array = []
	var _x_log: Array = []
	func announce(text: String, big := false) -> void:
		_x_log.append(["say", text, big])
	func fx(_k: String, _p: Vector3, _s := 1.0) -> void:
		pass
	func despawn(eid: int) -> void:
		_x_log.append(["despawn", eid])
		for o in made:
			if is_instance_valid(o) and o.eid == eid:
				made.erase(o)
				o.free()
				break
	func spawn(_kind: String, at, d: Dictionary):
		var o = FakeChair.new()
		o.eid = next_eid
		next_eid += 1
		if at is Transform3D:
			o.global_transform = at
		else:
			o.global_position = at
		o.linear_velocity = d.get("vel", Vector3.ZERO)
		made.append(o)
		var p: Vector3 = o.global_position
		var v: Vector3 = o.linear_velocity
		_x_log.append(["spawn", o.eid, str(d.get("name", "")), [p.x, p.y, p.z], [v.x, v.y, v.z]])
		return o


var Net: FakeNet = FakeNet.new()
var game: FakeGame = FakeGame.new()
var title := ""
var round_time := 0.0
var cam_dist := 0.0
var cam_pitch := 0.0
var spawn_center := Vector3.ZERO
var phase := "play"
var overtime := false
var round_n := 1
var round_points := {}
var _shot := false
var lab_m := {}
var _x_every: Array = []


func everyone() -> Array:
	return _x_every.duplicate()


func add_points(pid: int, n: float) -> void:
	round_points[pid] = round_points.get(pid, 0.0) + n


func end_round(winners: Array) -> void:
	game._x_log.append(["end", winners.duplicate()])


func _set_radio(st: int) -> void:
	game._x_log.append(["radio", st])


func _drop_all_exceptions() -> void:
	pass


func _dog_flee() -> void:
	pass


func _lab_setup() -> void:
	pass


func _lab_round_over(_ids: Array) -> void:
	pass


func lab_report() -> void:
	pass


func _x_super_hud() -> Dictionary:
	return {"center": ""}
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS, "swaps": {
		"hud": [["super.hud()", "_x_super_hud()"]],
		"_spawn_chair": [[") -> Node3D:", "):"]]}})
	var round_src := c.cut("res://scripts/modes/round_mode.gd", {"funcs": ["_names"]})
	S = c.build("lawn_chairs", ["extends RefCounted", SHIMS, body, round_src])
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


func _free_all(m) -> void:
	for o in m.game.made:
		if is_instance_valid(o):
			o.free()
	m.game.made.clear()


func run(w) -> void:
	if not _build():
		return
	var m = S.new()
	var out := {}
	for c in CONSTS:
		if c in ["CHAIR", "DOG"]:
			continue
		var v = m.get(c)
		out[c.to_lower()] = Cut.v3(v) if v is Vector3 else (Cut.v2(v) if v is Vector2 else v)
	w.write_case("consts", SRC, [{"id": "consts", "in": {}, "out": out}])

	var g := RandomNumberGenerator.new()
	g.seed = 1848
	var items: Array = []
	for n in range(0, 17):
		items.append({"id": "n %d" % n, "in": {"op": "n", "n": n}, "out": {"v": [m.out_per_stop(n), m._wanted_for(n, false), m._wanted_for(n, true),
			m.ring_radius(n)]}})
	for rn in [1, 2, 3]:
		for n in [1, 2, 3, 5, 8, 12, 16]:
			for i in n:
				m = S.new()
				m.round_n = rn
				for j in n:
					m._x_every.append(j + 1)
				items.append({"id": "spawn r%d n%d i%d" % [rn, n, i], "in": {"op": "spawn", "round": rn, "n": n, "i": i}, "out": {"v": Cut.v3(m.round_spawn(1, i))}})
	for k in 60:
		var a := _qv(Vector3(g.randf_range(-10, 10), g.randf_range(-4, 2), g.randf_range(-10, 10)))
		var b := _qv(Vector3(g.randf_range(-10, 10), 0, g.randf_range(-10, 10)))
		items.append({"id": "flat#%d" % k, "in": {"op": "flat", "a": Cut.v3(a), "b": Cut.v3(b)}, "out": {"v": [m._flat(a, b), m._outside(a)]}})
	w.write_case("ring", SRC, items)

	items = []
	for sc in 24:
		items.append(_session(g, sc))
	w.write_case("sessions", SRC, items)


func _state(m) -> Dictionary:
	var ch: Array = []
	for c in m.chairs:
		if is_instance_valid(c):
			ch.append([c.eid, Cut.v3(c.global_position), Cut.v3(c.global_basis.z), c.state, Cut.v3(c.linear_velocity)])
	var seats: Array = []
	for pid in m.seat_of:
		seats.append([pid, m.seat_of[pid].eid if is_instance_valid(m.seat_of[pid]) else 0])
	var bodies: Array = []
	for pid in m.game.players_by_peer:
		var p = m.game.players_by_peer[pid]
		bodies.append([pid, Cut.v3(p.global_position), Cut.v3(p.linear_velocity), p.eliminated])
	return {"stage": m.stage, "stage_t": m.stage_t, "stop_i": m.stop_i, "fakes": m.fakes, "next_fake": m.next_fake,
		"pending": m.pending_win, "reveal": m.reveal_text, "alive": m.alive.duplicate(), "small": m.small_mode,
		"at_stop": m._chairs_at_stop, "chairs": ch, "seats": seats, "sitter": _pairs(m.sitter_of), "sep": m._sep.map(func(s): return [s[0].peer_id, s[1].eid if is_instance_valid(s[1]) else 0]),
		"outs": m.outs_log.duplicate(), "sit_time": _pairs(m.sit_time), "nobody": m._nobody, "drag": m._drag_replays,
		"spared": m._spared, "lobs": m._lobs, "lob_cd": m._lob_cd, "dog": [m.dog != null, m.dog_state, m.dog_t, m.dog_plan.duplicate(), m.dog_runs],
		"seated_total": _pairs(m.seated_total), "steals": _pairs(m.steals), "heckle": _pairs(m.heckle_steals),
		"first_out": _pairs(m.first_out), "points": _pairs(m.round_points), "music_id": m._music_id, "now": m._now,
		"ot": m._ot_rounds, "center": m.hud().center, "bodies": bodies}


func _session(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var s := 1840 + sc
	seed(s)
	var rows: Array = []
	var n := g.randi_range(2, 9)
	var extra := g.randi_range(0, 2)
	for j in n:
		var p = m.FakeP.new()
		p.peer_id = 30 + j
		var kind := g.randi_range(0, 2)
		p.pname = "L%d" % j if kind == 1 else ""
		p.mass = 70.0
		p._x_log = m.game._x_log
		m.game.players_by_peer[p.peer_id] = p
		if kind == 0:
			m.Net.players[p.peer_id] = {"name": "L%d" % j}
		m._x_every.append(p.peer_id)
		rows.append([p.peer_id, kind, "L%d" % j])
	for k in extra:
		m.Net.players[200 + k] = {"name": "X%d" % k}
	var rn: int = [1, 2, 3][sc % 3]
	m.round_n = rn
	m.setup_round(rn)
	var steps: Array = [{"calls": _drain(m), "state": _state(m)}]
	var ops: Array = []
	for k in g.randi_range(150, 380):
		var dt := 1.0 / 60.0 if g.randf() < 0.3 else g.randf_range(0.05, 0.3)
		var op := {"dt": dt}
		var r := g.randf()
		var live: Array = m.chairs.filter(func(c): return is_instance_valid(c))
		if r < 0.25 and not m.alive.is_empty() and not live.is_empty():
			var pid: int = m.alive[g.randi_range(0, m.alive.size() - 1)]
			var free: Array = live.filter(func(c): return not m.sitter_of.has(c.eid))
			if not m.seat_of.has(pid) and not free.is_empty():
				var c = free[g.randi_range(0, free.size() - 1)]
				op["sit"] = [pid, c.eid]
				m._seat(m.game.players_by_peer[pid], c)
		elif r < 0.3 and not m.seat_of.is_empty():
			var pid: int = m.seat_of.keys()[g.randi_range(0, m.seat_of.size() - 1)]
			var credit: int = rows[g.randi_range(0, rows.size() - 1)][0] if g.randf() < 0.7 else 0
			var hop := g.randf() < 0.3
			op["unseat"] = [pid, credit, hop]
			m._unseat(pid, credit, hop)
		elif r < 0.31 and not live.is_empty():
			var c = live[g.randi_range(0, live.size() - 1)]
			op["lost"] = c.eid
			m.game.made.erase(c)
			c.free()
		elif r < 0.313 and m.alive.size() >= 2 and not m.overtime:
			m.overtime = true
			var tied: Array = m.alive.slice(0, 2)
			op["ot"] = tied
			m.overtime_begin(tied)
		var mv: Array = []
		for c in m.chairs:
			if not is_instance_valid(c) or m.sitter_of.has(c.eid):
				continue
			if g.randf() < 0.1:
				c.global_position = _qv(c.global_position + Vector3(g.randf_range(-0.5, 0.5), 0, g.randf_range(-0.5, 0.5)))
				if g.randf() < 0.15:
					c.global_basis = Basis(Vector3(1, 0, 0), _q(g.randf_range(1.0, 2.0)))   # knocked over
				mv.append([c.eid, Cut.v3(c.global_position), _basis(c.global_basis)])
		op["moves"] = mv
		m._now += dt
		if m.stage == "pre":
			m._begin_round()
		if m.stage != "done":
			m._prune()
		if m.stage != "done":
			m._stage_tick(dt)
		ops.append(op)
		var calls := _drain(m)
		var st := {"calls": calls}
		if k % 8 == 0 or not calls.is_empty() or op.size() > 2:
			st["state"] = _state(m)
		steps.append(st)
		if m.stage == "done":
			break
	var tw: Array = m.timeout_winners()
	var res := {"id": "session#%d seed=%d players=%d" % [sc, s, n], "in": {"seed": s, "rows": rows, "extra": extra, "round": rn, "ops": ops},
		"out": {"steps": steps, "timeout": tw}}
	_free_all(m)
	return res


static func _basis(b: Basis) -> Array:
	return [Cut.v3(b.x), Cut.v3(b.y), Cut.v3(b.z)]
