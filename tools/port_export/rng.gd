extends RefCounted
## Golden cases: Godot's RandomNumberGenerator and the global random functions (C#: port/core/Rng).
## Test side: port/tests/Rng/*.cs.

const SRC := "godot:core/math/random_pcg (RandomNumberGenerator, @GlobalScope rand*, Array.shuffle/pick_random)"


## Seeds people and the game actually use, plus 64-bit corners and 40 full-width ones.
static func seeds() -> Array:
	var s: Array = [0, 1, 2, 3, 5, 7, 13, 42, 99, 12345, 999999, -1, -2, -12345,
		2147483647, 2147483648, -2147483648, -2147483649, 4294967295, 4294967296,
		9223372036854775807, -9223372036854775808, 0x123456789ABCDEF0, 0x0F0F0F0F0F0F0F0F]
	var g := RandomNumberGenerator.new()
	g.seed = 20261208
	for k in 40:
		s.append((g.randi() << 32) | g.randi())   # full 64 bits, about half negative
	return s


func run(w) -> void:
	var S := seeds()
	var items: Array

	# randi: 64 raw draws per seed, then the state and the seed read back.
	items = []
	for sd in S:
		var r := RandomNumberGenerator.new()
		r.seed = sd
		var got: Array = []
		for k in 64:
			got.append(r.randi())
		items.append({"id": "seed=%d" % sd, "in": {"seed": sd, "n": 64}, "out": {"draws": got, "state": r.state, "seed": r.seed}})
	w.write_case("randi", SRC, items)

	# randf: 64 per seed (2 draws each).
	items = []
	for sd in S:
		var r := RandomNumberGenerator.new()
		r.seed = sd
		var got: Array = []
		for k in 64:
			got.append(r.randf())
		items.append({"id": "seed=%d" % sd, "in": {"seed": sd, "n": 64}, "out": {"draws": got, "state": r.state}})
	w.write_case("randf", SRC, items)

	# randf_range: the arguments are rounded to 32-bit floats by Godot before the math.
	var franges := [[0.0, 1.0], [-1.0, 1.0], [0.1, 0.3], [5.0, -5.0], [-3.5, -0.25], [0.0, 360.0], [1e-3, 2e-3],
		[2.0, 2.0], [-100.0, 1000.0], [0.0, TAU], [0.75, 1.25], [1e6, 1e6 + 1.0], [-0.5, 0.5], [3.0, 4.0]]
	items = []
	for sd in S:
		var r := RandomNumberGenerator.new()
		r.seed = sd
		var calls: Array = []
		var got: Array = []
		for k in 48:
			var ab: Array = franges[k % franges.size()]
			calls.append(ab)
			got.append(r.randf_range(ab[0], ab[1]))
		items.append({"id": "seed=%d" % sd, "in": {"seed": sd, "calls": calls}, "out": {"draws": got, "state": r.state}})
	w.write_case("randf_range", SRC, items)

	# randi_range: either order, equal ends, big spans (rejection sampling), the full 32-bit span, and
	# arguments outside 32 bits (Godot truncates them: C# callers pass unchecked((int)x)).
	var iranges := [[0, 1], [1, 6], [6, 1], [0, 9], [-5, 5], [3, 3], [0, 99], [1, 999999], [-1000000, 1000000],
		[0, 2147483647], [-2147483648, 2147483647], [-2147483648, 0], [0, 3000000000], [0, 2], [10, 13],
		[0, 51], [0, 311], [-7, -3], [0, 1073741824], [5000000000, 5000000005], [0, -1]]
	items = []
	for sd in S:
		var r := RandomNumberGenerator.new()
		r.seed = sd
		var calls: Array = []
		var got: Array = []
		for k in 63:
			var ab: Array = iranges[k % iranges.size()]
			calls.append(ab)
			got.append(r.randi_range(ab[0], ab[1]))
		items.append({"id": "seed=%d" % sd, "in": {"seed": sd, "calls": calls}, "out": {"draws": got, "state": r.state}})
	w.write_case("randi_range", SRC, items)

	# Mixed sequences: the order and the number of draws each call uses must match exactly.
	items = []
	var plan := RandomNumberGenerator.new()
	plan.seed = 777
	for n in 120:
		var sd: int = S[n % S.size()] if n < S.size() else plan.randi_range(1, 999999)
		var r := RandomNumberGenerator.new()
		r.seed = sd
		var ops: Array = []
		var got: Array = []
		for k in 40:
			var op: Array
			match plan.randi_range(0, 5):
				0:
					op = ["randi"]
					got.append(r.randi())
				1:
					op = ["randf"]
					got.append(r.randf())
				2:
					var a := snappedf(plan.randf_range(-50.0, 50.0), 0.25)
					var b := a + snappedf(plan.randf_range(-20.0, 80.0), 0.25)
					op = ["randf_range", a, b]
					got.append(r.randf_range(a, b))
				3:
					var a := plan.randi_range(-100, 100)
					var b := a + plan.randi_range(-10, 5000)
					op = ["randi_range", a, b]
					got.append(r.randi_range(a, b))
				4:
					var st := (plan.randi() << 32) | plan.randi()
					op = ["set_state", st]
					r.state = st
					got.append(r.state)
				5:
					op = ["get_state"]
					got.append(r.state)
			ops.append(op)
		items.append({"id": "seq%d seed=%d" % [n, sd], "in": {"seed": sd, "ops": ops}, "out": {"results": got, "state": r.state}})
	w.write_case("mixed", SRC, items)

	# rand_weighted (float weights; -1 for all-zero).
	var wsets := [[1.0], [1.0, 1.0], [1.0, 2.0, 3.0], [0.0, 0.0, 5.0], [0.5, 0.0, 0.25, 0.25], [10.0, 0.1],
		[0.0, 0.0], [3.0, 0.0, 0.0, 1.0, 0.0], [0.2, 0.2, 0.2, 0.2, 0.2], [100.0, 1.0, 1.0, 1.0]]
	items = []
	for sd in S.slice(0, 30):
		var r := RandomNumberGenerator.new()
		r.seed = sd
		var calls: Array = []
		var got: Array = []
		for k in 40:
			var ws: Array = wsets[k % wsets.size()]
			calls.append(ws)
			got.append(r.rand_weighted(PackedFloat32Array(ws)))
		items.append({"id": "seed=%d" % sd, "in": {"seed": sd, "calls": calls}, "out": {"draws": got, "state": r.state}})
	w.write_case("rand_weighted", SRC, items)

	# randfn (not used by the game today): cos/log differ between C libraries, so the test allows 1e-5.
	items = []
	for sd in S.slice(0, 30):
		var r := RandomNumberGenerator.new()
		r.seed = sd
		var got: Array = []
		for k in 24:
			got.append(r.randfn(float(k % 3), 1.0 + float(k % 4)))
		items.append({"id": "seed=%d" % sd, "in": {"seed": sd, "n": 24, "mean": "k % 3", "dev": "1 + k % 4"},
			"out": {"draws": got, "state": r.state}})
	w.write_case("randfn", SRC, items)

	# The global generator after seed(): randi, randf, randf_range (64-bit path), randi_range,
	# Array.shuffle(), Array.pick_random(), randfn. Nothing else may draw from it between these calls.
	items = []
	var gplan := RandomNumberGenerator.new()
	gplan.seed = 4242
	for n in 80:
		var sd: int = S[n % S.size()] if n < S.size() else gplan.randi_range(1, 999999)
		seed(sd)
		var ops: Array = []
		var got: Array = []
		for k in 30:
			var op: Array
			match gplan.randi_range(0, 6):
				0:
					op = ["randi"]
					got.append(randi())
				1:
					op = ["randf"]
					got.append(randf())
				2:
					var a := snappedf(gplan.randf_range(-50.0, 50.0), 0.125)
					var b := a + snappedf(gplan.randf_range(-20.0, 80.0), 0.125)
					op = ["randf_range", a, b]
					got.append(randf_range(a, b))
				3:
					var a := gplan.randi_range(-100, 100)
					var b := a + gplan.randi_range(-10, 5000)
					op = ["randi_range", a, b]
					got.append(randi_range(a, b))
				4:
					var size := gplan.randi_range(0, 20)
					var arr: Array = range(size)
					arr.shuffle()
					op = ["shuffle", size]
					got.append(arr)
				5:
					var size := gplan.randi_range(1, 12)
					var arr: Array = range(size)
					op = ["pick_random", size]
					got.append(arr.pick_random())
				6:
					op = ["randfn", 0.0, 1.0]
					got.append(randfn(0.0, 1.0))
			ops.append(op)
		items.append({"id": "global%d seed=%d" % [n, sd], "in": {"seed": sd, "ops": ops}, "out": {"results": got}})
	w.write_case("global", SRC, items)
