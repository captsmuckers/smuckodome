extends RefCounted
## Golden cases: scripts/lobby/casino/pachinko.gd rules (C#: port/core/Casino/PachinkoRules.cs,
## tests: port/tests/Casino/PachinkoRulesTests.cs). Card L1-39 pachinko.
##   consts: the odds, pays, timers and board constants; POCKET_CODE.
##   knob:   knob(power) and the power buttons' step (pm/pp) over the whole range.
##   drop:   drop(power, fever) with seeded _rng (the pocket each ball is dealt) + rng state; the pay per pocket.
##   pins:   pins() (the board's pins, float32 Vector2) and _lcg.
##   sim:    sim(lu, lv, seed) for edge and seeded launches: pocket, t, end, path (float32 points).
##   pack:   pack / unpack of a ball.
##   nudge:  nudge's tilt rule (3 slaps within 10 s) on seeded slap times.
## Left out: the launch cache (_warm_one, _launch_for: which drawn path shows the dealt pocket), ball_at (client
## drawing), geometry, cabinets, networking.

const Pach = preload("res://scripts/lobby/casino/pachinko.gd")
const SRC := "scripts/lobby/casino/pachinko.gd"


class FakeKp:
	extends RefCounted
	func flash(_pid, _t = "", _c = Color.WHITE, _s = 0.0) -> void:
		pass


func _v2(v: Vector2) -> Array:
	return [v.x, v.y]


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 8080
	var items: Array

	items = [{"id": "consts", "in": {}, "out": {"n": Pach.N, "p_tulip": Pach.P_TULIP, "p_start": Pach.P_START,
		"p_fever": Pach.P_FEVER, "tulip_pay": Pach.TULIP_PAY, "fever_pay": Pach.FEVER_PAY, "fever_time": Pach.FEVER_TIME,
		"sweet": Pach.SWEET, "tilt_slaps": Pach.TILT_SLAPS, "tilt_time": Pach.TILT_TIME, "balls_max": Pach.BALLS_MAX,
		"balls_start": Pach.BALLS_START, "power_step": Pach.POWER_STEP, "launch_t": Pach.LAUNCH_T, "bins": Pach.BINS,
		"pocket_code": [Pach.POCKET_CODE.out, Pach.POCKET_CODE.tulip, Pach.POCKET_CODE.start, Pach.POCKET_CODE.fever]}}]
	w.write_case("consts", SRC, items)

	items = []
	var powers: Array = [0.0, 0.05, 0.5, 0.68, 0.6799999, 1.0, -0.2, 1.3, 0.25, 0.95]
	for k in 60:
		powers.append(g.randf())
	for p in powers:
		var steps: Array = []
		for up in [true, false]:
			steps.append(clampf(snappedf(p + (Pach.POWER_STEP if up else -Pach.POWER_STEP), 0.01), 0.0, 1.0))
		items.append({"id": "knob %s" % str(p), "in": {"power": p}, "out": {"knob": Pach.knob(p), "pp": steps[0], "pm": steps[1]}})
	w.write_case("knob", SRC, items)

	items = []
	var t = Pach.new()
	for k in 60:
		var s: int = g.randi_range(-1000, 100000000)
		t._rng.seed = s
		var p: float = [0.0, 0.68, 1.0, 0.5][k % 4] if k < 8 else g.randf()
		var fever := k % 3 == 0
		var outs: Array = []
		for m in 300:
			outs.append(t.drop(p, fever))
		items.append({"id": "drop#%d" % k, "in": {"seed": s, "power": p, "fever": fever, "n": 300}, "out": {"pockets": outs, "state": t._rng.state}})
	w.write_case("drop", SRC, items)

	items = []
	var pl: Array = Pach.pins()
	items.append({"id": "pins", "in": {}, "out": {"pins": pl.map(func(v): return _v2(v)), "rows": Pach._rows_c.map(func(r): return [r[0], r[1]]),
		"guards": Pach._guards_c}})
	for s in [0, 1, 7, 12345, 65535, 2147483647, 99999999999]:
		var seq: Array = []
		var x: int = s
		for m in 20:
			x = Pach._lcg(x)
			seq.append(x)
		items.append({"id": "lcg %d" % s, "in": {"s": s}, "out": {"seq": seq}})
	w.write_case("pins", SRC, items)

	items = []
	var launches: Array = [[0, 0, 0], [1023, 255, 65535], [512, 128, 0], [0, 255, 1], [1023, 0, 2], [300, 64, 77]]
	for k in 150:
		launches.append([g.randi_range(0, 1023), g.randi_range(0, 255), g.randi_range(0, 65535)])
	for ln in launches:
		var r: Dictionary = Pach.sim(ln[0], ln[1], ln[2], true)
		var r2: Dictionary = Pach.sim(ln[0], ln[1], ln[2], false)
		items.append({"id": "sim %d,%d,%d" % ln, "in": {"lu": ln[0], "lv": ln[1], "seed": ln[2]},
			"out": {"pocket": r.pocket, "t": r.t, "end": _v2(r.end), "path": Array(r.path).map(func(v): return _v2(v)),
				"nopath_pocket": r2.pocket, "nopath_t": r2.t, "nopath_len": r2.path.size()}})
	w.write_case("sim", SRC, items)

	items = []
	for k in 200:
		var a := [g.randi_range(0, 3), g.randi_range(0, 3), g.randi_range(0, 1023), g.randi_range(0, 255), g.randi_range(0, 65535),
			[0.0, 0.05, 1.55, 1.6, 2.0, 100.0, -1.0, 0.049999][k % 8] if k < 16 else g.randf_range(0.0, 3.0)]
		var code: int = Pach.pack(a[0], a[1], a[2], a[3], a[4], a[5])
		items.append({"id": "pack#%d" % k, "in": {"a": a}, "out": {"code": code, "unpack": Pach.unpack(code)}})
	w.write_case("pack", SRC, items)

	# nudge: one cabinet owned by pid 1, seeded slap times; tilt when 3 slaps land within 10 s.
	items = []
	t.leds = [FakeKp.new(), FakeKp.new(), FakeKp.new()]
	for k in 100:
		t.cabs = [{"pid": 1, "power": 0.5, "fire": 0.0, "fever": 9.0, "tilt": 0.0, "slaps": [], "scatter": 0, "queue": 7}]
		var now := 0.0
		var times: Array = []
		var outs: Array = []
		for m in g.randi_range(1, 8):
			now += snappedf(g.randf_range(0.0, 8.0), 0.25)
			times.append(now)
			t._now = now
			t.nudge(1, 0)
			var c: Dictionary = t.cabs[0]
			outs.append([c.slaps.duplicate(), c.tilt, c.fever, c.queue])
		items.append({"id": "nudge#%d" % k, "in": {"times": times}, "out": {"steps": outs}})
	t.free()
	w.write_case("nudge", SRC, items)
