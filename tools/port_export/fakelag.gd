extends RefCounted
## Golden cases: scripts/fake_lag.gd parse / label / one_way / lost / Line (C#: port/core/Net/FakeLagSpec.cs,
## tests: port/tests/Net/FakeLagSpecTests.cs). parse() randomizes the rng; the export re-seeds it right after
## (the C# Parse takes the GodotRng instead), so the draws are reproducible. Proxy is engine code (not ported).

const FakeLag = preload("res://scripts/fake_lag.gd")
const SRC := "scripts/fake_lag.gd"


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 4242
	var items: Array

	var specs := ["", "0", "0,0,0", "0,0,0.0", "120,25,2", "60,10,1", "120", "120,25", "-5,10,1", "-5,-5,-5",
		"0,0,1", "0,7", "abc", "abc,5", "5abc,2x,3.5y", " 40, 8 , 2", "1e2,1e1,5e-1", "100,20,150", "100,20,-3",
		"33.3,7.77,0.04", "33.3,7.77,0.05", "33.3,7.77,0.15", "33.3,7.77,0.25", "1,2,3,4,5", ",,5", "80,,", "999999,1,99.99",
		"0.4,0.4,0", "0.9,0,0", "12.75,3.5,1.25", ".5,.5,.5", "+7,+3,+1", "--5", "0x10,1,1", "7;3;1", "50,10,2.349", "50,10,2.351"]
	items = []
	for s in specs:
		var l = FakeLag.parse(s)
		var out = null
		if l != null:
			out = {"ms": l.ms, "jitter": l.jitter, "loss": l.loss, "label": l.label()}
		items.append({"id": "parse(%s)" % s, "in": {"spec": s}, "out": out})
	w.write_case("parse", SRC, items)

	# one_way / lost draws from a re-seeded rng.
	items = []
	for k in 120:
		var spec := "%d,%d,%s" % [g.randi_range(0, 300), g.randi_range(0, 80), str(snappedf(g.randf_range(0.0, 30.0), 0.5))]
		if k < 4:
			spec = ["0,0,5", "100,0,0", "0,50,0", "200,400,100"][k]
		var l = FakeLag.parse(spec)
		var s := g.randi_range(0, 1 << 30)
		l.rng.seed = s
		var ops: Array = []
		var got: Array = []
		for i in 40:
			if g.randf() < 0.5:
				ops.append("one_way")
				got.append(l.one_way())
			else:
				ops.append("lost")
				got.append(l.lost())
		items.append({"id": "draws#%d %s" % [k, spec], "in": {"spec": spec, "seed": s, "ops": ops},
			"out": {"got": got, "state": l.rng.state}})
	w.write_case("draws", SRC, items)

	# Line: pushes and pops at increasing times; items are strings.
	items = []
	for k in 80:
		var spec := "%d,%d,%s" % [g.randi_range(0, 250), g.randi_range(0, 120), str(snappedf(g.randf_range(0.0, 25.0), 0.5))]
		var l = FakeLag.parse(spec)
		var s := g.randi_range(0, 1 << 30)
		l.rng.seed = s
		var legs := 1 + k % 2
		var line = FakeLag.Line.new(l, legs)
		var ops: Array = []
		var got: Array = []
		var now := 0.0
		for i in 60:
			now += snappedf(g.randf_range(0.0, 0.05), 0.001)
			if g.randf() < 0.6:
				var item := "i%d" % i
				ops.append(["push", item, now])
				line.push(item, now)
				got.append(line.q.size())
			else:
				ops.append(["pop", "", now])
				got.append(line.pop(now))
		items.append({"id": "line#%d %s legs=%d" % [k, spec, legs], "in": {"spec": spec, "seed": s, "legs": legs, "ops": ops},
			"out": {"got": got, "state": l.rng.state}})
	w.write_case("line", SRC, items)
