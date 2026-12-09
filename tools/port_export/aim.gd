extends RefCounted
## Golden cases: scripts/aim.gd launch_dir / height_at / rising_at / _bisect (C#: port/core/Physics/Aim.cs,
## tests: port/tests/Physics/AimTests.cs). Vectors are inputs snapped to 1/8 so they are exact in float32.

const Aim = preload("res://scripts/aim.gd")
const SRC := "scripts/aim.gd"


func _v(v: Vector3) -> Array:
	return [v.x, v.y, v.z]


func _rv(g: RandomNumberGenerator, r: float) -> Vector3:
	return Vector3(snappedf(g.randf_range(-r, r), 0.125), snappedf(g.randf_range(-r * 0.5, r * 0.5), 0.125),
		snappedf(g.randf_range(-r, r), 0.125))


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 5150
	var items: Array

	# launch_dir: hand-picked edges, then a grid of targets/speeds/gravity/drag, then random ones.
	items = []
	var cases: Array = []   # [p0, target, speed, g, k, lob, flat_dir]
	var Z := Vector3.ZERO
	var F := Vector3(0, 0, -1)
	cases.append([Z, Vector3(0, 0, -10), 15.0, 9.8, 0.0, false, F])
	cases.append([Z, Vector3(0, 10, 0), 15.0, 9.8, 0.0, false, F])          # straight up: flat_dir
	cases.append([Z, Vector3(0, -10, 0), 15.0, 9.8, 0.0, false, Vector3(1, 0, 0)])
	cases.append([Z, Vector3(0.01, 3, 0.02), 10.0, 9.8, 0.1, true, Vector3(0, 5, 0)])   # flat_dir straight up too
	cases.append([Z, Vector3(0, 0, -500), 10.0, 9.8, 0.0, false, F])        # out of reach
	cases.append([Z, Vector3(0, 50, -5), 10.0, 9.8, 0.0, false, F])         # too high
	cases.append([Z, Vector3(0, 0, -5), 0.0, 9.8, 0.0, false, F])           # speed clamps to 0.1
	cases.append([Z, Vector3(0, 0, -5), -3.0, 9.8, 0.1, true, F])
	cases.append([Z, Vector3(3, 3, -3), 12.0, 9.8, 0.1, true, F])           # a hoop
	cases.append([Z, Vector3(0, 0, -20), 20.0, 9.8, 5.0, false, F])         # heavy drag: u >= 0.999 paths
	cases.append([Z, Vector3(0, 0, -0.2), 8.0, 0.0, 0.0, false, F])         # no gravity, d clamps to 0.3
	cases.append([Vector3(1, 2, 3), Vector3(1, 2, 3), 8.0, 9.8, 0.1, false, F])   # target = p0
	for c in cases:
		_ld(items, c)
	for tx in [-30.0, -8.0, 0.0, 2.5, 12.0, 40.0]:
		for ty in [-10.0, -1.0, 0.0, 1.5, 6.0, 20.0]:
			for sp in [5.0, 12.0, 25.0]:
				for k in [0.0, 0.1, 0.6]:
					for lob in [false, true]:
						_ld(items, [Vector3(0, 1.5, 0), Vector3(tx, ty, -tx * 0.5 - 4.0), sp, 9.8, k, lob, F])
	for n in 600:
		var p0 := _rv(g, 20.0)
		var tg := p0 + _rv(g, 40.0)
		var sp := snappedf(g.randf_range(1.0, 40.0), 0.25)
		var gr: float = [9.8, 9.8, 9.8, 4.9, 19.6, 0.0][n % 6]
		var k: float = [0.0, 0.1, 0.1, 0.35, 1.0][n % 5]
		_ld(items, [p0, tg, sp, gr, k, g.randf() < 0.3, F])
	w.write_case("launch_dir", SRC, items)

	# height_at / rising_at / _bisect on doubles.
	items = []
	for n in 800:
		var th := snappedf(g.randf_range(-1.6, 1.6), 0.001)
		if n < 6:
			th = [PI * 0.5, -PI * 0.5, 0.0, 1.5707, 1.5708, -1.0472][n]
		var sp := snappedf(g.randf_range(0.0, 40.0), 0.05)
		var d := snappedf(g.randf_range(0.0, 80.0), 0.05)
		var gr: float = [9.8, 0.0, 4.9, 30.0][n % 4]
		var k: float = [0.0, 0.00005, 0.1, 0.5, 2.0][n % 5]
		var h := snappedf(g.randf_range(-10.0, 10.0), 0.05)
		var i0 := g.randi_range(0, 57)
		items.append({"id": "arc#%d" % n, "in": {"th": th, "speed": sp, "d": d, "g": gr, "k": k, "h": h, "i0": i0},
			"out": {"height_at": _num(Aim.height_at(th, sp, d, gr, k)), "rising_at": Aim.rising_at(th, sp, d, gr, k),
				"bisect_up": Aim._bisect(i0, i0 + 1, h, sp, d, gr, k, true),
				"bisect_down": Aim._bisect(i0, i0 + 1, h, sp, d, gr, k, false)}})
	w.write_case("arc", SRC, items)


## -INF does not survive JSON: write it as the string "-inf".
func _num(x: float):
	return "-inf" if x == -INF else x


func _ld(items: Array, c: Array) -> void:
	var out: Vector3 = Aim.launch_dir(c[0], c[1], c[2], c[3], c[4], c[5], c[6])
	items.append({"id": "launch#%d" % items.size(),
		"in": {"p0": _v(c[0]), "target": _v(c[1]), "speed": c[2], "g": c[3], "k": c[4], "lob": c[5], "flat_dir": _v(c[6])},
		"out": _v(out)})
