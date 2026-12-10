extends RefCounted
## Golden cases: the yoga-ball handling of games/bumper/game.gd (C#: port/core/Modes/Bumper/BumperBall.cs, tests:
## port/tests/Modes/Bumper/BumperBallTests.cs). Card P4-BUM-03: vehicle_step and _punch as pure maths.
##   step:  sessions of vehicle_step calls on a fake ball (state carried between steps; each step's velocity, ground,
##          inputs and phase are scripted): the forces it applied, the velocity / mass / damp it set, the state after,
##          fx, the rider's seat (yaw + origin) and the dash count.
##   punch: _punch on random ball pairs (dash / brace / head-on): both velocities after, the braced victim's soak,
##          last_hit and the fx.
## Built from the real source with tools/port_export/_cut.gd (game.gd does not compile under --script). _on_ground
## (a shape query) is swapped for a scripted answer.

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://games/bumper/game.gd"
const SRC := "games/bumper/game.gd"

const CONSTS := ["BALL_R", "SEAT_H", "TOP", "ACCEL", "AIR", "DASH", "DASH_CD", "DASH_T", "JUMP_CD", "BRACE_MASS",
	"MAX_SPEED", "PUNCH", "RECOIL", "DASH_HIT", "BRACED"]
const FUNCS := ["vehicle_step", "_punch"]

const SHIMS := """
class FakeD:
	extends RefCounted
	var global_transform := Transform3D()


class FakeV:
	extends RefCounted
	var eid := 1
	var mass := 1.0
	var linear_damp := 0.0
	var linear_velocity := Vector3.ZERO
	var global_position := Vector3.ZERO
	var driver = null
	var net_flags := 0
	var action_cd := 0.0
	var forces: Array = []
	func apply_central_force(f: Vector3) -> void:
		forces.append(f)


class FakeGame:
	extends RefCounted
	var inputs := {}
	var fxs: Array = []
	func fx(kind: String, pos: Vector3, s: float = 1.0) -> void:
		fxs.append([kind, [pos.x, pos.y, pos.z], s])


var game = FakeGame.new()
var Net := {"lab": ""}
var M := {"jump": 6.5}
var phase := "play"
var balls := {}
var dashes := {}
var last_hit := {}
var _clock := 0.0
var _bt := 0.0
var ground_answer := true
var _lab := {}


func _ground_stub() -> bool:
	return ground_answer
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": CONSTS, "funcs": FUNCS,
		"swaps": {"vehicle_step": [["var ground := _on_ground(v)", "var ground := _ground_stub()"]]}})
	S = c.build("bumper_ball", ["extends RefCounted", SHIMS, body])
	return S != null


static func _r(g: RandomNumberGenerator, a: float, b: float) -> float:
	return roundf(g.randf_range(a, b) * 64.0) / 64.0


static func _vec(g: RandomNumberGenerator, s: float) -> Vector3:
	return Vector3(_r(g, -s, s), _r(g, -s * 0.4, s * 0.4), _r(g, -s, s))


static func _st(st: Dictionary) -> Dictionary:
	return {"mass": st.mass, "jump_cd": st.jump_cd, "dash_cd": st.dash_cd, "dash_t": st.dash_t, "prev_b": st.prev_b,
		"yaw": st.yaw, "brace": st.get("brace", false), "soak_t": st.get("soak_t", 0.0), "soak_cap": st.get("soak_cap", 0.0)}


func run(w) -> void:
	if not _build():
		return
	var g := RandomNumberGenerator.new()
	g.seed = 683749
	var items: Array = []
	for sess in 26:
		var m = S.new()
		m.M = {"jump": [6.5, 9.5, 6.5][sess % 3]}
		var pid := 2 + sess
		var st := {"pid": pid, "mass": _r(g, 5.0, 40.0), "jump_cd": 0.0, "dash_cd": 0.0, "dash_t": 0.0,
			"prev_b": g.randi_range(0, 7), "yaw": _r(g, -PI, PI)}
		if sess % 5 == 4:
			st["soak_t"] = 0.15
			st["soak_cap"] = _r(g, 2.0, 9.0)
		var init := _st(st)
		m.balls[7] = st
		var v = m.FakeV.new()
		v.eid = 7
		v.mass = st.mass
		v.global_position = Vector3(_r(g, -8, 8), _r(g, 1, 3), _r(g, -8, 8))
		var has_driver := sess % 13 != 6
		if has_driver:
			v.driver = m.FakeD.new()
		var vel := _vec(g, 6.0)
		var steps: Array = []
		for k in 40:
			var mv := Vector2.ZERO
			var r := g.randf()
			if r < 0.6:
				mv = Vector2(_r(g, -1.2, 1.2), _r(g, -1.2, 1.2))
			elif r < 0.7:
				mv = Vector2(_r(g, -0.15, 0.15), _r(g, -0.15, 0.15))
			var b := 0
			for bit in [1, 2, 4, 32]:
				if g.randf() < 0.25:
					b |= bit
			if g.randf() < 0.1:
				vel = _vec(g, 20.0)
			elif g.randf() < 0.15:
				vel = Vector3(_r(g, -0.5, 0.5), vel.y, _r(g, -0.5, 0.5))
			var ground := g.randf() < 0.75
			var ph := "countdown" if g.randf() < 0.08 else "play"
			var dt := 1.0 / 60.0 if g.randf() < 0.8 else _r(g, 0.005, 0.1)
			var bt := _r(g, 0.0, 50.0)
			v.linear_velocity = vel
			v.forces = []
			m.game.fxs = []
			m.game.inputs = {pid: {"m": mv, "b": b}} if g.randf() < 0.95 else {}
			m.ground_answer = ground
			m.phase = ph
			m._bt = bt
			var ret: bool = m.vehicle_step(v, dt)
			var forces: Array = []
			for f in v.forces:
				forces.append(Cut.v3(f))
			var seat := []
			if v.driver != null:
				var xf: Transform3D = v.driver.global_transform
				seat = [Cut.v3(xf.origin), Cut.v3(xf.basis.x), Cut.v3(xf.basis.z)]
			steps.append({"in": {"vel": Cut.v3(vel), "m": Cut.v2(mv), "b": b, "has_input": m.game.inputs.has(pid),
					"ground": ground, "phase": ph, "dt": dt, "bt": bt},
				"out": {"ret": ret, "forces": forces, "vel": Cut.v3(v.linear_velocity), "mass": v.mass,
					"damp": v.linear_damp, "net_flags": v.net_flags, "action_cd": v.action_cd, "st": _st(st),
					"fx": m.game.fxs, "seat": seat, "dashes": int(m.dashes.get(pid, 0))}})
			vel = v.linear_velocity + Vector3(0, -0.3, 0)
		items.append({"id": "step session#%d" % sess,
			"in": {"pid": pid, "jump": m.M.jump, "st": init, "pos": Cut.v3(v.global_position), "driver": has_driver,
				"steps": steps.map(func(s): return s["in"])},
			"out": {"steps": steps.map(func(s): return s["out"])}})
	w.write_case("ball_step", SRC, items)

	items = []
	for c in 300:
		var m = S.new()
		m._clock = _r(g, 0.0, 70.0)
		var a = m.FakeV.new()
		var b = m.FakeV.new()
		a.eid = 3
		b.eid = 4
		a.global_position = Vector3(_r(g, -5, 5), _r(g, 1, 2), _r(g, -5, 5))
		var ang := g.randf_range(0.0, TAU)
		var up := 0.0 if g.randf() < 0.7 else _r(g, -1.5, 1.5)
		if c % 37 == 5:
			b.global_position = a.global_position + Vector3(0, 1.6, 0)
		else:
			b.global_position = a.global_position + Vector3(cos(ang) * 1.6, up, sin(ang) * 1.6)
		var dpos: Vector3 = b.global_position - a.global_position
		var n := dpos / dpos.length()
		a.linear_velocity = _vec(g, 10.0)
		b.linear_velocity = _vec(g, 10.0)
		var va: Vector3 = a.linear_velocity
		var vb: Vector3 = b.linear_velocity
		var rel := (va - vb).dot(n)
		if rel < 1.2:
			rel = _r(g, 1.2, 14.0)
		var ca := maxf(va.dot(n), 0.0)
		var cb := maxf(-vb.dot(n), 0.0)
		var sa := {"pid": 10, "dash_t": _r(g, 0, 0.45) if g.randf() < 0.3 else 0.0, "brace": g.randf() < 0.3}
		var sb := {"pid": 11, "dash_t": _r(g, 0, 0.45) if g.randf() < 0.3 else 0.0, "brace": g.randf() < 0.3}
		if g.randf() < 0.2:
			sa.erase("brace")
		if c % 3 == 0:
			m.last_hit[10] = [11, 1.0, "pie"]
		var ins := {"pa": Cut.v3(a.global_position), "pb": Cut.v3(b.global_position), "va": Cut.v3(va), "vb": Cut.v3(vb),
			"n": Cut.v3(n), "rel": rel, "ca": ca, "cb": cb, "clock": m._clock,
			"sa": {"dash_t": sa.dash_t, "brace": sa.get("brace", false)}, "sb": {"dash_t": sb.dash_t, "brace": sb.get("brace", false)},
			"prior_hit": c % 3 == 0}
		m._punch(a, sa, b, sb, n, rel, ca, cb)
		var lh: Array = []
		for k in m.last_hit:
			lh.append([k, m.last_hit[k][0], m.last_hit[k][1], m.last_hit[k][2]])
		items.append({"id": "punch#%d" % c, "in": ins,
			"out": {"va": Cut.v3(a.linear_velocity), "vb": Cut.v3(b.linear_velocity),
				"soak_a": [sa.get("soak_t", 0.0), sa.get("soak_cap", 0.0)], "soak_b": [sb.get("soak_t", 0.0), sb.get("soak_cap", 0.0)],
				"last_hit": lh, "fx": m.game.fxs}})
	w.write_case("punch", SRC, items)
