extends RefCounted
## Golden cases: scripts/procgen/seeded.gd (C#: port/core/Procgen/Seeded.cs, tests: port/tests/Procgen).

const Seeded = preload("res://scripts/procgen/seeded.gd")
const SRC := "scripts/procgen/seeded.gd"


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 31337
	var items: Array

	# mix(h, v): the 31-bit hash step, including negative and huge inputs.
	items = []
	var corners := [0, 1, -1, 0x7FFFFFFF, 0x80000000, -2147483648, 9223372036854775807, -9223372036854775808, 0x1234567]
	for a in corners:
		for b in corners:
			items.append({"id": "mix(%d,%d)" % [a, b], "in": {"h": a, "v": b}, "out": Seeded.mix(a, b)})
	for k in 300:
		var a := (g.randi() << 32) | g.randi()
		var b := g.randi_range(-1000000, 1000000) if k % 2 == 0 else (g.randi() << 32) | g.randi()
		items.append({"id": "mix#%d" % k, "in": {"h": a, "v": b}, "out": Seeded.mix(a, b)})
	w.write_case("mix", SRC, items)

	# derive(base, salts) / Seeded.new(base, salts).seed_used. Salts: ints and strings (any Unicode).
	items = []
	var salt_sets := [[], ["floor"], ["floor", 0], ["floor", 1], ["floor", 1, 0], ["floor", 1, 1], [0], [1, 2, 3],
		["tower", "piece", 7], ["é"], ["日本語"], ["🎲 dice"], ["a", "b"], ["ab"], [-1], [2147483648], ["", 5],
		["Floor Is Lava"], ["x", -99999, "y"], [1234567890123]]
	var bases := [0, 1, 42, 999999, 123456, -1, -7, 2147483647, 2147483648, 4294967296, -9223372036854775808, 9223372036854775807]
	for b in bases:
		for s in salt_sets:
			items.append({"id": "derive(%d,%s)" % [b, JSON.stringify(s)], "in": {"base": b, "salts": s},
				"out": {"derive": Seeded.derive(b, s), "seed_used": Seeded.new(b, s).seed_used}})
	w.write_case("derive", SRC, items)

	# A stream: every helper, interleaved, so the number of draws per call must match exactly.
	items = []
	for n in 150:
		var b := g.randi_range(1, 999999) if n > 3 else n
		var salts: Array = [["floor", n % 10], ["lane", n % 3, "row"], [n], []][n % 4]
		var sd := Seeded.new(b, salts)
		var ops: Array = []
		var got: Array = []
		for k in 30:
			match g.randi_range(0, 7):
				0:
					var lo := snappedf(g.randf_range(-20.0, 20.0), 0.5)
					var hi := lo + snappedf(g.randf_range(0.0, 30.0), 0.5)
					ops.append(["f", lo, hi])
					got.append(sd.f(lo, hi))
				1:
					var lo := g.randi_range(-10, 10)
					var hi := lo + g.randi_range(-3, 40)
					ops.append(["i", lo, hi])
					got.append(sd.i(lo, hi))
				2:
					var p := snappedf(g.randf(), 0.05)
					ops.append(["chance", p])
					got.append(sd.chance(p))
				3:
					var lo := snappedf(g.randf_range(-10.0, 10.0), 0.25)
					var hi := lo + snappedf(g.randf_range(-1.0, 20.0), 0.25)
					var st: float = [0.5, 1.0, 2.0, 0.25, 3.0][g.randi_range(0, 4)]
					ops.append(["on_grid", lo, hi, st])
					got.append(sd.on_grid(lo, hi, st))
				4:
					var arr: Array = range(g.randi_range(0, 9))
					ops.append(["pick", arr.size()])
					got.append(sd.pick(arr))
				5:
					var ws: Array = []
					for m in g.randi_range(1, 6):
						ws.append([0.0, 1.0, 2.5, 0.25, 10.0, -1.0][g.randi_range(0, 5)])
					ops.append(["pick_weighted", ws])
					got.append(sd.pick_weighted(ws))
				6:
					var arr: Array = range(g.randi_range(0, 16))
					ops.append(["shuffled", arr.size()])
					got.append(sd.shuffled(arr))
				7:
					ops.append(["randf"])
					got.append(sd.rng.randf())
		items.append({"id": "stream%d" % n, "in": {"base": b, "salts": salts, "ops": ops},
			"out": {"seed_used": sd.seed_used, "results": got, "state": sd.rng.state}})
	w.write_case("streams", SRC, items)

	# layout_hash(v) and the canonical string behind it (ints, floats rounded to 1 mm, strings, bools, nested
	# arrays and dictionaries with sorted keys). Vectors are not in here yet (no C# vector type decided).
	items = []
	var samples: Array = [0, 1, -5, 2.0, 0.0005, 0.0015, -0.0005, -0.0015, 1.23456, true, false, "abc", "", [],
		{}, [1, 2.5, "x"], {"b": 1, "a": 2}, {"z": [1, {"y": 0.1}], "a": "s"}, [[[]]], {"10": 1, "9": 2, "a": 3},
		[1e-9, -1e-9, 123456.7895, 2.5e-4], {"k": null}]
	for k in 40:
		samples.append(_random_tree(g, 3))
	for k in samples.size():
		var v = samples[k]
		items.append({"id": "hash#%d" % k, "in": {"v": v}, "out": {"canon": Seeded._canon(v), "hash": Seeded.layout_hash(v)}})
	w.write_case("layout_hash", SRC, items)
	_symmetry(w)


# ------------------------------------------------------------------ symmetry helpers (card L1-16)
# Values are written as {"t": "v3"|"v2"|"rect"|"aabb"|"arr", "v": [...]}: v3 [x,y,z], v2 [x,y], rect [px,py,sx,sy],
# aabb [px,py,pz,sx,sy,sz], arr = a list of such tagged values.
static func _enc(v) -> Dictionary:
	match typeof(v):
		TYPE_VECTOR3:
			return {"t": "v3", "v": [v.x, v.y, v.z]}
		TYPE_VECTOR2:
			return {"t": "v2", "v": [v.x, v.y]}
		TYPE_RECT2:
			return {"t": "rect", "v": [v.position.x, v.position.y, v.size.x, v.size.y]}
		TYPE_AABB:
			return {"t": "aabb", "v": [v.position.x, v.position.y, v.position.z, v.size.x, v.size.y, v.size.z]}
		TYPE_ARRAY:
			var out: Array = []
			for e in v:
				out.append(_enc(e))
			return {"t": "arr", "v": out}
	return {"t": "?", "v": str(v)}


static func _rnd_val(g: RandomNumberGenerator, kind: int):
	var f := func() -> float:
		# grid-ish numbers (most layouts) and a few raw floats
		return snappedf(g.randf_range(-30.0, 30.0), 0.25) if g.randf() < 0.7 else g.randf_range(-30.0, 30.0)
	var s := func() -> float:
		return snappedf(g.randf_range(0.0, 12.0), 0.5) if g.randf() < 0.7 else g.randf_range(0.0, 12.0)
	match kind:
		0:
			return Vector3(f.call(), f.call(), f.call())
		1:
			return Vector2(f.call(), f.call())
		2:
			return Rect2(f.call(), f.call(), s.call(), s.call())
		3:
			return AABB(Vector3(f.call(), f.call(), f.call()), Vector3(s.call(), s.call(), s.call()))
	var arr: Array = []
	for k in g.randi_range(0, 4):
		arr.append(_rnd_val(g, g.randi_range(0, 3)))
	return arr


func _symmetry(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 1616
	var items: Array
	var fixed: Array = [Vector3.ZERO, Vector3(1, 2, 3), Vector3(-0.5, 0, 7.25), Vector2.ZERO, Vector2(3, -4),
		Rect2(0, 0, 1, 1), Rect2(-2, 3, 4, 0.5), Rect2(1.5, -1.5, 0, 0), AABB(Vector3(-1, 0, -1), Vector3(2, 3, 2)),
		AABB(Vector3(4, 1, -6), Vector3(0.5, 0.25, 8)), [], [Vector3(1, 0, 0), Vector2(0, 1), Rect2(0, 0, 2, 1)]]

	# mirror_x / mirror_z (v, at)
	items = []
	var ats := [0.0, 1.0, -2.5, 0.1, 15.0]
	var vals: Array = fixed.duplicate()
	for k in 200:
		vals.append(_rnd_val(g, g.randi_range(0, 4)))
	for k in vals.size():
		var at: float = ats[k % ats.size()] if k % 7 != 6 else g.randf_range(-20.0, 20.0)
		items.append({"id": "mirror#%d %s" % [k, _enc(vals[k]).t], "in": {"v": _enc(vals[k]), "at": at},
			"out": {"mirror_x": _enc(Seeded.mirror_x(vals[k], at)), "mirror_z": _enc(Seeded.mirror_z(vals[k], at)),
				"mirror_x0": _enc(Seeded.mirror_x(vals[k])), "mirror_z0": _enc(Seeded.mirror_z(vals[k]))}})
	w.write_case("mirror", SRC, items)

	# rotate_n (v, k, n, center) and ring (v, n, center)
	items = []
	var kns := [[0, 1], [1, 2], [1, 4], [2, 4], [3, 4], [-1, 4], [5, 4], [1, 3], [2, 3], [1, 6], [4, 6], [1, 5],
		[7, 8], [0, 0], [1, 0], [3, -2], [-5, 3], [1, 1], [2, 12]]
	var centers := [Vector3.ZERO, Vector3(10, 0, -5), Vector3(0.5, 3, 0.5), Vector3(-7.25, 1, 12)]
	vals = fixed.duplicate()
	for k in 260:
		vals.append(_rnd_val(g, g.randi_range(0, 4)))
	for k in vals.size():
		var kn: Array = kns[k % kns.size()]
		var c: Vector3 = centers[(k / kns.size()) % centers.size()]
		var out := {"rotate_n": _enc(Seeded.rotate_n(vals[k], kn[0], kn[1], c))}
		if c == Vector3.ZERO:
			out["rotate_n0"] = _enc(Seeded.rotate_n(vals[k], kn[0], kn[1]))
		if k % 3 == 0:
			out["ring"] = _enc(Seeded.ring(vals[k], kn[1], c))
		items.append({"id": "rot#%d %s k=%d n=%d" % [k, _enc(vals[k]).t, kn[0], kn[1]],
			"in": {"v": _enc(vals[k]), "k": kn[0], "n": kn[1], "center": [c.x, c.y, c.z]}, "out": out})
	w.write_case("rotate_n", SRC, items)

	# yaw_mirror_x / yaw_mirror_z / yaw_rotate_n
	items = []
	var yaws: Array = [0.0, PI, -PI, PI / 2.0, -PI / 2.0, TAU, 3.0, -3.0, 0.1, 100.0, -7.5]
	for k in 150:
		yaws.append(g.randf_range(-10.0, 10.0))
	for k in yaws.size():
		var kn: Array = kns[k % kns.size()]
		items.append({"id": "yaw#%d" % k, "in": {"yaw": yaws[k], "k": kn[0], "n": kn[1]},
			"out": {"yaw_mirror_x": Seeded.yaw_mirror_x(yaws[k]), "yaw_mirror_z": Seeded.yaw_mirror_z(yaws[k]),
				"yaw_rotate_n": Seeded.yaw_rotate_n(yaws[k], kn[0], kn[1])}})
	w.write_case("yaw", SRC, items)


static func _random_tree(g: RandomNumberGenerator, depth: int):
	var kind := g.randi_range(0, 5 if depth > 0 else 3)
	match kind:
		0:
			return g.randi_range(-1000, 1000)
		1:
			return snappedf(g.randf_range(-100.0, 100.0), 0.0001)
		2:
			return ["lava", "rock", "pad", "", "Ü"][g.randi_range(0, 4)]
		3:
			return g.randf() < 0.5
		4:
			var a: Array = []
			for k in g.randi_range(0, 4):
				a.append(_random_tree(g, depth - 1))
			return a
		_:
			var d := {}
			for k in g.randi_range(0, 4):
				d[["x", "y", "w", "h", "kind", "id", "B", "a"][g.randi_range(0, 7)]] = _random_tree(g, depth - 1)
			return d
