extends RefCounted
## Golden cases: where the casino is (P4-CAS-07). C#: port/core/Casino/CasinoLayout.cs; test:
## port/tests/Casino/CasinoLayoutTests.cs.
##   zones:  layout.gd inside / in_wing / in_back / on_door / at_exit over seeded points, many of them on (or one float
##           step either side of) a zone's edge. Points are Vector3s (32-bit floats), written widened to double.
##   places: at(v), slot_pos(i), stool_pos(i) for i -2..6, wall_box().

const L = preload("res://scripts/lobby/casino/layout.gd")
const SRC := "scripts/lobby/casino/layout.gd"


static func _v(v: Vector3) -> Array:
	return [v.x, v.y, v.z]


func _zone_out(p: Vector3) -> Dictionary:
	return {"inside": L.inside(p), "wing": L.in_wing(p), "back": L.in_back(p), "door": L.on_door(p), "exit": L.at_exit(p)}


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 3030
	var items: Array = []
	var C: Vector3 = L.C
	# Edges in room space (relative to C) per axis, and for the door / exit relative to their own origins.
	var ex: Array = [-L.HALF.x - 0.5, L.HALF.x + 0.5, L.WING_LO.x - 0.5, L.WING_HI.x + 0.5, L.BACK_LO.x - 0.5, L.BACK_HI.x + 0.5, 0.0]
	var ez: Array = [-L.HALF.y - 0.5, L.HALF.y + 0.5, L.WING_LO.y - 0.6, L.WING_HI.y + 0.5, L.BACK_LO.y - 0.6, L.BACK_HI.y + 0.5, 0.0, 20.0]
	var ey: Array = [-3.0, 14.0, 1.0]
	var nudge: Array = [0.0, 1e-6, -1e-6, 3e-5, -3e-5, 0.01, -0.01]
	for k in 900:
		var x: float = ex[g.randi_range(0, ex.size() - 1)] + nudge[g.randi_range(0, nudge.size() - 1)]
		var z: float = ez[g.randi_range(0, ez.size() - 1)] + nudge[g.randi_range(0, nudge.size() - 1)]
		var y: float = ey[g.randi_range(0, ey.size() - 1)] + nudge[g.randi_range(0, nudge.size() - 1)]
		if k % 3 == 0:
			x = g.randf_range(-17.0, 17.0)
		if k % 3 == 1:
			z = g.randf_range(-14.0, 32.0)
		if k % 5 == 0:
			y = g.randf_range(-4.0, 15.0)
		var p := C + Vector3(x, y, z)
		items.append({"id": "zone %d" % k, "in": {"p": _v(p)}, "out": _zone_out(p)})
	var D: Vector3 = L.DOOR
	var X: Vector3 = L.at(L.EXIT)
	for k in 500:
		var o: Vector3 = D if k % 2 == 0 else X
		var ddx: Array = [L.DOOR_SIZE.x * 0.5 + 0.5, -(L.DOOR_SIZE.x * 0.5 + 0.5), 1.6, -1.6, 0.0] if k % 2 == 0 else [1.6, -1.6, 0.0]
		var ddz: Array = [-1.6, 2.0, 0.0] if k % 2 == 0 else [1.3, -1.3, 0.0]
		var ddy: Array = [2.5, 0.0, -0.5] if k % 2 == 0 else [-0.5, 2.0, 0.5]
		var d := Vector3(ddx[g.randi_range(0, ddx.size() - 1)] + nudge[g.randi_range(0, nudge.size() - 1)],
			ddy[g.randi_range(0, ddy.size() - 1)] + nudge[g.randi_range(0, nudge.size() - 1)],
			ddz[g.randi_range(0, ddz.size() - 1)] + nudge[g.randi_range(0, nudge.size() - 1)])
		if k % 4 == 1:
			d = Vector3(g.randf_range(-3.0, 3.0), g.randf_range(-1.0, 3.0), g.randf_range(-3.0, 3.0))
		var p := o + d
		items.append({"id": "door/exit %d" % k, "in": {"p": _v(p)}, "out": _zone_out(p)})
	w.write_case("zones", SRC, items)

	items = []
	for i in range(-2, 7):
		items.append({"id": "slot %d" % i, "in": {"op": "slot", "i": i}, "out": {"slot": _v(L.slot_pos(i)), "stool": _v(L.stool_pos(i))}})
	for k in 60:
		var v := Vector3(g.randf_range(-20.0, 20.0), g.randf_range(-3.0, 12.0), g.randf_range(-20.0, 30.0))
		items.append({"id": "at %d" % k, "in": {"op": "at", "v": _v(v)}, "out": _v(L.at(v))})
	var b: AABB = L.wall_box()
	items.append({"id": "wall_box", "in": {"op": "wall_box"}, "out": {"position": _v(b.position), "size": _v(b.size)}})
	w.write_case("places", SRC, items)
