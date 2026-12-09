extends RefCounted
## Golden cases: the statistics of scripts/feel/profile_lab.gd `_trial` / `_reverse` (and `_hs`)
## (C#: port/core/Feel/ProfileTrial.cs, tests: port/tests/Feel/ProfileTrialTests.cs).
##   hs:      _hs(p) on random velocities.
##   trial:   _trial(p, st, aim, on, off, spr) with the body fed a fixed seeded velocity / basis per tick.
##   reverse: _reverse(p, spr) the same way.
## profile_lab.gd is a Node that awaits the physics tick, so it does not run under --script. Like the mode exporters,
## this builds ONE flat script out of the REAL source text (tools/port_export/_cut.gd): `await _wait(0.5)` becomes a
## no-op (the statistics never read the settle time) and `await ticked` becomes _x_tick(p), which moves the fake body
## to the next scripted sample. Every sample the code consumed is written into "in", in tick order.

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://scripts/feel/profile_lab.gd"
const SRC := "scripts/feel/profile_lab.gd"

const SHIMS := """
class FakeP:
	var linear_velocity := Vector3.ZERO
	var global_basis := Basis()
	var global_position := Vector3.ZERO
	var knocked := 0.0
	func _ground():
		return null


var _x_seq: Array = []   # [velocity, basis, knocked] per tick
var _x_i := 0


func _place(_p, _at: Vector3) -> void:
	pass


func _x_wait() -> void:
	pass


func _x_tick(p) -> void:
	var s: Array = _x_seq[_x_i]
	_x_i += 1
	p.linear_velocity = s[0]
	p.global_basis = s[1]
	p.knocked = s[2]
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var sw := [["await _wait(0.5)", "_x_wait()"], ["await ticked", "_x_tick(p)"]]
	var body := c.cut(PATH, {"consts": ["A", "DT"], "vars": ["inp", "_spot"], "funcs": ["_hs", "_trial", "_reverse"],
		"swaps": {"_trial": sw, "_reverse": sw}})
	S = c.build("profile_trial", ["extends RefCounted", SHIMS, body])
	return S != null


static func _q(x: float, k := 256.0) -> float:
	return round(x * k) / k


static func _qv(v: Vector3, k := 256.0) -> Vector3:
	return (v * k).round() / k


func run(w) -> void:
	if not _build():
		return
	var g := RandomNumberGenerator.new()
	g.seed = 29203

	var items: Array = []
	for k in 60:
		var m = S.new()
		var p = m.FakeP.new()
		var v := _qv(Vector3(g.randf_range(-9, 9), g.randf_range(-3, 3), g.randf_range(-9, 9)), 64.0)
		if k == 0:
			v = Vector3.ZERO
		p.linear_velocity = v
		items.append({"id": "hs#%d" % k, "in": {"v": Cut.v3(v)}, "out": {"hs": m._hs(p)}})
	w.write_case("hs", SRC, items)

	var ons: Array = [0.1, 0.2, 0.25, 0.3, 0.32, 0.5, 1.0, 1.2, 1.5, 2.0]
	var offs: Array = [0.3, 0.5, 1.0, 1.2]
	items = []
	for k in 110:
		var on: float = ons[k % ons.size()]
		var off: float = offs[g.randi_range(0, offs.size() - 1)]
		var spr := g.randf() < 0.3
		var st := Vector2(1, 0).rotated(g.randf_range(-PI, PI)) if k % 7 != 3 else Vector2(0, -1)
		var aim := Vector3(st.x, 0, st.y)
		var mode := k % 5   # 0 forward, 1 strafe (aim sideways), 2 backpedal, 3 random, 4 aim with a y component
		if mode == 1:
			aim = Vector3(-st.y, 0, st.x)
		elif mode == 2:
			aim = Vector3(-st.x, 0, -st.y)
		elif mode == 3:
			aim = Vector3(g.randf_range(-1, 1), 0, g.randf_range(-1, 1)).normalized()
		elif mode == 4:
			aim = Vector3(st.x, g.randf_range(-0.6, 0.6), st.y).normalized()
		var top := g.randf_range(3.0, 8.0)
		var tau := g.randf_range(0.03, 0.4)
		var tau2 := g.randf_range(0.02, 0.3)
		var floor_v := 0.0 if g.randf() < 0.85 else g.randf_range(0.26, 1.0)   # (never stops: t_stop -1)
		var noise := g.randf_range(0.0, 0.25)
		var yaw := atan2(-aim.x, -aim.z) + g.randf_range(-0.5, 0.5) * (0.0 if mode == 0 else 1.0)
		var seq: Array = []
		var n_on := int(on / (1.0 / 60.0)) + 3
		var n_off := int(off / (1.0 / 60.0)) + 3
		for i in n_on:
			var s := top * (1.0 - exp(-(i + 1) / 60.0 / tau)) + g.randf_range(-noise, noise)
			var vel := _qv(Vector3(st.x * s, g.randf_range(-0.2, 0.2), st.y * s))
			var z := _qv(Vector3(sin(yaw), g.randf_range(-0.3, 0.3), cos(yaw)), 64.0)
			if k == 13 and i == n_on - 4:
				z = Vector3(0, 1, 0)   # (forward straight up: the flat forward is zero)
			seq.append([vel, Basis(Vector3.RIGHT, Vector3.UP, z), 0.0])
		var last := top
		for i in n_off:
			var s := maxf(top * exp(-(i + 1) / 60.0 / tau2), floor_v) + g.randf_range(-noise, noise) * 0.2
			var vel := _qv(Vector3(st.x * s, 0.0, st.y * s))
			seq.append([vel, Basis(), 0.0])
		var m = S.new()
		m._x_seq = seq
		var p = m.FakeP.new()
		var r: Dictionary = m._trial(p, st, aim, on, off, spr)
		var held: Array = []
		var rel: Array = []
		var used: int = m._x_i
		var n_held := 0
		var t := 0.0
		while t < on:
			t += 1.0 / 60.0
			n_held += 1
		var fwd := Vector3.ZERO
		for i in used:
			var s: Array = seq[i]
			if i < n_held:
				held.append(Cut.v3(s[0]))
				fwd = s[1].z
			else:
				rel.append(Cut.v3(s[0]))
		items.append({"id": "trial#%d on=%s off=%s mode=%d" % [k, on, off, mode],
			"in": {"on": on, "off": off, "aim": Cut.v3(aim), "fwd_z": Cut.v3(fwd), "held": held, "released": rel},
			"out": r})
	w.write_case("trial", SRC, items)

	items = []
	for k in 40:
		var spr := k % 2 == 1
		var top := g.randf_range(3.0, 8.0) if k % 13 != 5 else 0.0
		var rate := g.randf_range(10.0, 60.0) if k % 9 != 4 else g.randf_range(1.0, 4.0)   # (slow: t_rev -1)
		var seq: Array = []
		var x := 0.0
		for i in 72:
			x = minf(x + top * 0.2, top) + g.randf_range(-0.05, 0.05) * (0.0 if i == 71 else 1.0)
			seq.append([_qv(Vector3(x, 0, 0)), Basis(), 0.0])
		x = top
		var kn := 0.0
		for i in 72:
			x -= rate / 60.0 * (1.0 + g.randf_range(-0.3, 0.3))
			var up := _qv(Vector3(g.randf_range(-0.2, 0.2), 1.0, g.randf_range(-0.2, 0.2)), 64.0)
			if g.randf() < 0.05:
				up = _qv(Vector3(g.randf_range(-1, 1), g.randf_range(-1, 1), g.randf_range(-1, 1)), 64.0)
			if g.randf() < 0.03:
				kn = g.randf_range(0.5, 3.0)
			elif kn > 0.0:
				kn = maxf(kn - 1.0 / 60.0, 0.0)
			seq.append([_qv(Vector3(x, 0, 0)), Basis(Vector3.RIGHT, up, Vector3.BACK), _q(kn)])
		var m = S.new()
		m._x_seq = seq
		var p = m.FakeP.new()
		var r: Dictionary = m._reverse(p, spr)
		var used: int = m._x_i
		var hold: Array = []
		var back: Array = []
		var n_hold := 0
		var t := 0.0
		while t < 1.2:
			t += 1.0 / 60.0
			n_hold += 1
		for i in used:
			var s: Array = seq[i]
			if i < n_hold:
				hold.append(s[0].x)
			else:
				back.append([s[0].x, Cut.v3(s[1].y), s[2]])
		items.append({"id": "reverse#%d" % k, "in": {"hold_vx": hold, "back": back}, "out": r})
	w.write_case("reverse", SRC, items)
