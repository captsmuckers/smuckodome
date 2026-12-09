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
