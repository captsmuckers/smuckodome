extends RefCounted
## Golden cases: the seat decisions of games/lawn_chairs/game.gd (card P4-LC-03; C#: port/core/Modes/LawnChairs/ChairSeats.cs,
## tests: port/tests/Modes/LawnChairs/ChairSeatsTests.cs).
##   free_near: _free_chair_near over random chair sets (free / taken / tipped / lost).
##   seat_ticks: 20 seeded sessions of recorded seat ticks. Each tick: scripted changes (players moved, knocked, grabbing
##             a chair / a player / some prop, eliminated, strength, gone; chairs moved, tipped, grabbed, lost; slaps,
##             calm counters, the stage, the dog dragging a chair), then _try_sits for the {use} presses, then
##             _seat_tick (throw guard, tipped chair, pulled off, calm, grabbers, grip + hecklers, the spring force, the
##             facing, held_since / holder_of). After every tick every engine call in order and the state.
## Built from the real source with tools/port_export/_cut.gd. Shims: the players and chairs, game.announce / fx,
## _jump_gun (logged: it draws randf and knocks, engine side), players() (mode.gd), _dog_flee's fx and sound.

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://games/lawn_chairs/game.gd"
const SRC := "games/lawn_chairs/game.gd"

const CONSTS := ["SIT_R", "K_SEAT", "D_SEAT", "GRIP_N", "UNSEAT_DIST", "HECKLER_PULL", "TUG_MIN", "PLAYER_STRENGTH", "SEAT_LOCAL"]
const VARS := ["chairs", "alive", "seat_of", "sitter_of", "stage", "held_since", "holder_of", "slap_log", "last_slapper", "_calm",
	"_sep", "_now", "steals", "heckle_steals", "dog", "dog_state", "dog_chair", "dog_life"]
const FUNCS := ["_free_chair_near", "_try_sits", "_seat", "_unseat", "_culprit", "_seat_tick", "_seat_pt", "_flat", "_upright",
	"pname_of", "_dog_flee"]

const SHIMS := """
class FakeP:
	var peer_id := 0
	var pname := ""
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var angular_velocity := Vector3.ZERO
	var eliminated := false
	var mass := 70.0
	var knocked := 0.0
	var grab_target = null
	var facing := Vector3(0, 0, -1)
	var _str := 420.0
	var _x_log: Array = []
	func strength() -> float:
		return _str
	func add_collision_exception_with(_o) -> void:
		pass
	func remove_collision_exception_with(_o) -> void:
		pass
	func apply_central_impulse(v: Vector3) -> void:
		_x_log.append(["imp", peer_id, [v.x, v.y, v.z]])
	func apply_central_force(v: Vector3) -> void:
		_x_log.append(["force", peer_id, [v.x, v.y, v.z]])


class FakeChair extends Object:
	var eid := 0
	var state := 0
	var global_transform := Transform3D()
	var linear_velocity := Vector3.ZERO
	var angular_velocity := Vector3.ZERO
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
	func remove_collision_exception_with(_o) -> void:
		pass


class FakeNet:
	var players := {}
	var lab := ""
	var dedicated := true


class FakeGame:
	var players_by_peer := {}
	var _x_log: Array = []
	func announce(text: String, big := false) -> void:
		_x_log.append(["say", text, big])
	func fx(k: String, p: Vector3, s := 1.0) -> void:
		_x_log.append(["fx", k, [p.x, p.y, p.z], s])


var Net: FakeNet = FakeNet.new()
var game: FakeGame = FakeGame.new()
var lab_m := {}


func players() -> Array:
	var out: Array = []
	for p in game.players_by_peer.values():
		if is_instance_valid(p):
			out.append(p)
	return out


func _jump_gun(p) -> void:
	game._x_log.append(["jump_gun", p.peer_id])
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS, "swaps": {
		"_dog_flee": [["game.fx(\"poof\", dog.global_position + Vector3.UP * 0.4, 0.4)", "game._x_log.append([\"dog_flee\"])"],
			["Audio.at(\"oof\", dog.global_position, 0.6, 1.8)", "pass"]]}})
	S = c.build("lawn_chairs_seats", ["extends RefCounted", SHIMS, body])
	return S != null


static func _q(x: float) -> float:
	return roundf(x * 32.0) / 32.0


static func _qv(v: Vector3) -> Vector3:
	return (v * 32.0).round() / 32.0


static func _basis(b: Basis) -> Array:
	return [Cut.v3(b.x), Cut.v3(b.y), Cut.v3(b.z)]


static func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out


func _drain(m) -> Array:
	var calls: Array = m.game._x_log.duplicate()
	m.game._x_log.clear()
	return calls


func _new_chair(m, eid: int, pos: Vector3, yaw: float):
	var c = m.FakeChair.new()
	c.eid = eid
	c.global_transform = Transform3D(Basis(Vector3.UP, yaw), pos)
	m.chairs.append(c)
	return c


func _chair_row(c) -> Array:
	return [c.eid, Cut.v3(c.global_position), _basis(c.global_basis), Cut.v3(c.linear_velocity), Cut.v3(c.angular_velocity),
		int(c.get_meta("grabbers", 0))]


func _free_all(m) -> void:
	for c in m.chairs:
		if is_instance_valid(c):
			c.free()
	if m.dog != null and is_instance_valid(m.dog):
		m.dog.free()


func run(w) -> void:
	if not _build():
		return
	var g := RandomNumberGenerator.new()
	g.seed = 763
	var items: Array = []
	for k in 120:
		var m = S.new()
		var n := g.randi_range(0, 7)
		var rows: Array = []
		for i in n:
			var c = _new_chair(m, 100 + i, _qv(Vector3(g.randf_range(-4, 4), 0.1, g.randf_range(-4, 4))), _q(g.randf_range(-3.0, 3.0)))
			var r := g.randf()
			var how := 0
			if r < 0.2:
				how = 1
				m.sitter_of[c.eid] = 40 + i
			elif r < 0.3:
				how = 2
				c.global_basis = Basis(Vector3(1, 0, 0), _q(g.randf_range(0.5, 2.0)))
			elif r < 0.37:
				how = 3
			rows.append(_chair_row(c) + [how])
		for i in n:
			if rows[i][6] == 3:
				m.chairs[i].free()
		var pos := _qv(Vector3(g.randf_range(-4, 4), g.randf_range(0.5, 1.5), g.randf_range(-4, 4)))
		var rad: float = [0.5, 1.4, 3.0, 10.0][g.randi_range(0, 3)]
		var best = m._free_chair_near(pos, rad)
		items.append({"id": "free_near#%d" % k, "in": {"chairs": rows, "pos": Cut.v3(pos), "r": rad},
			"out": {"eid": best.eid if best != null else 0}})
		_free_all(m)
	w.write_case("free_near", SRC, items)

	items = []
	for sc in 20:
		items.append(_session(g, sc))
	w.write_case("seat_ticks", SRC, items)


func _state(m) -> Dictionary:
	var seats: Array = []
	for pid in m.seat_of:
		seats.append([pid, m.seat_of[pid].eid if is_instance_valid(m.seat_of[pid]) else 0])
	var bodies: Array = []
	for pid in m.game.players_by_peer:
		var p = m.game.players_by_peer[pid]
		bodies.append([pid, Cut.v3(p.global_position), Cut.v3(p.linear_velocity), p.knocked, Cut.v3(p.facing)])
	var ch: Array = []
	for c in m.chairs:
		if is_instance_valid(c):
			ch.append([c.eid, c.state, Cut.v3(c.linear_velocity), Cut.v3(c.angular_velocity)])
	return {"seats": seats, "sitter": _pairs(m.sitter_of), "held": _pairs(m.held_since), "holder": _pairs(m.holder_of),
		"slap_log": m.slap_log.keys(), "sep": m._sep.map(func(s): return [s[0].peer_id, s[1].eid if is_instance_valid(s[1]) else 0]),
		"steals": _pairs(m.steals), "heckle": _pairs(m.heckle_steals), "calm": _pairs(m._calm),
		"dog": [m.dog_state, m.dog_chair.eid if m.dog_chair != null and is_instance_valid(m.dog_chair) else 0, m.dog_life],
		"bodies": bodies, "chairs": ch}


## A grab target as [kind, id]: "" none, "chair" eid, "player" pid, "prop" (something else).
static func _grab_row(t) -> Array:
	if t == null:
		return ["", 0]
	if t.has_meta("is_player"):
		return ["player", t.peer_id]
	if t.has_meta("is_prop"):
		return ["prop", 0]
	return ["chair", t.eid]


func _session(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var prop := RefCounted.new()
	prop.set_meta("is_prop", true)
	var n := g.randi_range(2, 8)
	var nc := maxi(1, n - g.randi_range(0, 2))
	var init_chairs: Array = []
	for i in nc:
		var a := TAU * i / nc
		var c = _new_chair(m, 500 + i, _qv(Vector3(cos(a) * 2.6, 0.1, sin(a) * 2.6)), _q(a))
		init_chairs.append(_chair_row(c))
	var pl: Array = []
	var rows: Array = []
	for j in n:
		var p = m.FakeP.new()
		p.peer_id = 60 + j
		p.set_meta("is_player", true)
		p._x_log = m.game._x_log
		var kind := g.randi_range(0, 2)
		p.pname = "S%d" % j if kind == 1 else ""
		if kind == 0:
			m.Net.players[p.peer_id] = {"name": "S%d" % j}
		p.global_position = _qv(Vector3(g.randf_range(-3, 3), 1.0, g.randf_range(-3, 3)))
		m.game.players_by_peer[p.peer_id] = p
		m.alive.append(p.peer_id)
		pl.append(p)
		rows.append([p.peer_id, kind, "S%d" % j, Cut.v3(p.global_position)])
	var has_dog := g.randf() < 0.5
	if has_dog:
		m.dog = m.FakeChair.new()
		m.dog.eid = 900
	# opening seats (direct _seat)
	var opening: Array = []
	for j in n:
		if g.randf() < 0.6:
			var c = m._free_chair_near(pl[j].global_position, 10.0)
			if c != null:
				opening.append([pl[j].peer_id, c.eid])
				m._seat(pl[j], c)
	var steps: Array = [{"calls": _drain(m), "state": _state(m)}]
	var ops: Array = []
	for k in g.randi_range(50, 100):
		var dt := 1.0 / 60.0 if g.randf() < 0.6 else g.randf_range(0.05, 0.4)
		var op := {"dt": dt}
		var live_p: Array = m.game.players_by_peer.values()
		var live_c: Array = m.chairs.filter(func(c): return is_instance_valid(c))
		var ps: Array = []
		for p in live_p:
			if g.randf() >= 0.25:
				continue
			var r := g.randf()
			if r < 0.3:
				# near a chair (maybe its seat), or a nudge
				if not live_c.is_empty() and g.randf() < 0.6:
					var c = live_c[g.randi_range(0, live_c.size() - 1)]
					p.global_position = _qv(c.to_global(m.SEAT_LOCAL) + Vector3(g.randf_range(-1.2, 1.2), g.randf_range(-0.3, 0.3), g.randf_range(-1.2, 1.2)))
				else:
					p.global_position = _qv(p.global_position + Vector3(g.randf_range(-0.5, 0.5), 0, g.randf_range(-0.5, 0.5)))
				p.linear_velocity = _qv(Vector3(g.randf_range(-3, 3), g.randf_range(-1, 1), g.randf_range(-3, 3)))
			elif r < 0.5:
				p.knocked = [0.0, 0.0, 0.3, 1.2, 1.5, 2.0][g.randi_range(0, 5)]
			elif r < 0.8:
				var gr := g.randf()
				if gr < 0.3:
					p.grab_target = null
				elif gr < 0.6 and not live_c.is_empty():
					p.grab_target = live_c[g.randi_range(0, live_c.size() - 1)]
				elif gr < 0.92:
					var q = live_p[g.randi_range(0, live_p.size() - 1)]
					p.grab_target = q if q != p else null
				else:
					p.grab_target = prop
			elif r < 0.9:
				p.eliminated = not p.eliminated
				if p.eliminated:
					m.alive.erase(p.peer_id)
				elif not m.alive.has(p.peer_id):
					m.alive.append(p.peer_id)
			else:
				p._str = [420.0, 840.0, 210.0, 315.0][g.randi_range(0, 3)]
			var gt: Array = _grab_row(p.grab_target)
			ps.append([p.peer_id, Cut.v3(p.global_position), Cut.v3(p.linear_velocity), p.knocked, gt[0], gt[1], p._str, p.eliminated])
		op["p"] = ps
		var cs: Array = []
		for c in live_c:
			if g.randf() >= 0.08:
				continue
			var r := g.randf()
			if r < 0.4:
				c.global_position = _qv(c.global_position + Vector3(g.randf_range(-0.6, 0.6), 0, g.randf_range(-0.6, 0.6)))
				c.linear_velocity = _qv(Vector3(g.randf_range(-2, 2), 0, g.randf_range(-2, 2)))
				c.angular_velocity = _qv(Vector3(0, g.randf_range(-2, 2), 0))
			elif r < 0.6:
				c.global_basis = Basis(Vector3(1, 0, 0), _q(g.randf_range(0.3, 1.8)))
			elif r < 0.75:
				c.global_basis = Basis(Vector3.UP, _q(g.randf_range(-3, 3)))
			else:
				c.set_meta("grabbers", g.randi_range(0, 2))
			cs.append(_chair_row(c))
		op["c"] = cs
		var r2 := g.randf()
		if r2 < 0.04 and not live_c.is_empty():
			var c = live_c[g.randi_range(0, live_c.size() - 1)]
			op["lost"] = c.eid
			for p in live_p:
				if p.grab_target == c:
					p.grab_target = null
			if m.dog_chair == c:
				m.dog_chair = null
			c.free()
		elif r2 < 0.06 and live_p.size() > 2:
			var p = live_p[g.randi_range(0, live_p.size() - 1)]
			op["gone"] = p.peer_id
			m.game.players_by_peer.erase(p.peer_id)
			for q in live_p:
				if q.grab_target == p:
					q.grab_target = null
		elif r2 < 0.2 and live_p.size() > 1:
			var a = live_p[g.randi_range(0, live_p.size() - 1)]
			var b = live_p[g.randi_range(0, live_p.size() - 1)]
			var t := _q(m._now - g.randf_range(0.0, 1.6))
			op["slap"] = [b.peer_id, a.peer_id, t]
			m.last_slapper[b.peer_id] = [a.peer_id, t]
		elif r2 < 0.3:
			var live_c2: Array = m.chairs.filter(func(c): return is_instance_valid(c))
			if not live_c2.is_empty():
				var c = live_c2[g.randi_range(0, live_c2.size() - 1)]
				m._calm[c.eid] = g.randi_range(1, 2)
				op["calm"] = [c.eid, m._calm[c.eid]]
		if g.randf() < 0.1:
			m.stage = ["hush", "fake", "sit", "music"][g.randi_range(0, 3)]
			op["stage"] = m.stage
		if has_dog and g.randf() < 0.06:
			var live_c3: Array = m.chairs.filter(func(c): return is_instance_valid(c))
			m.dog_state = ["drag", "run", "flee", "drag"][g.randi_range(0, 3)]
			m.dog_chair = null if live_c3.is_empty() else live_c3[g.randi_range(0, live_c3.size() - 1)]
			m.dog_life = _q(g.randf_range(10.0, 60.0))
			op["dog"] = [m.dog_state, m.dog_chair.eid if m.dog_chair != null else 0, m.dog_life]
		var tries: Array = []
		for p in m.game.players_by_peer.values():
			if g.randf() < 0.2:
				tries.append(p.peer_id)
		if g.randf() < 0.05:
			tries.append(999)
		op["tries"] = tries
		ops.append(op)
		if not tries.is_empty():
			m._try_sits(tries)
		m._seat_tick()
		m._now += dt
		var calls := _drain(m)
		var st := {"calls": calls}
		if k % 6 == 0 or calls.any(func(x): return x[0] != "force") or op.size() > 4:
			st["state"] = _state(m)
		steps.append(st)
	var res := {"id": "seat_ticks#%d players=%d chairs=%d dog=%s" % [sc, n, nc, has_dog],
		"in": {"rows": rows, "chairs": init_chairs, "dog": has_dog, "opening": opening, "ops": ops},
		"out": {"steps": steps}}
	_free_all(m)
	return res
