extends RefCounted
## Golden cases: scripts/lobby/casino/keno.gd rules (+ the wing_machine.gd pay helpers it uses)
## (C#: port/core/Casino/KenoRules.cs, tests: port/tests/Casino/KenoRulesTests.cs). Card L1-39 keno.
##   consts:   N, DRAW, MAX_PICKS, BALL_T, DRAW_T, PAYS.
##   pay_mult: pay_mult(k, h) over every k and h (and out of range).
##   hits:     hits(picks, drawn) on seeded random picks/draws.
##   draw:     roll_draw() with seeded _rng: the numbers and the rng state.
##   exact:    lab_exact() and _choose(n, k).
##   rtp:      lab_rtp(n, seed) (seeded simulation).
##   pay:      wing_machine snapped_mult / pay_of / mult_s, and the cash-out pay (pay_of(bet, snapped_mult(m))).
##   picks:    can(bid) / act(bid) sequences on the pick board (toggle, clear, quick pick with seeded _rng).

const Keno = preload("res://scripts/lobby/casino/keno.gd")
const WM = preload("res://scripts/lobby/casino/wing_machine.gd")
const SRC := "scripts/lobby/casino/keno.gd"


func _pick(g: RandomNumberGenerator, k: int) -> Array:
	var pool: Array = range(1, Keno.N + 1)
	var out: Array = []
	for i in k:
		out.append(pool.pop_at(g.randi_range(0, pool.size() - 1)))
	return out


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 4040
	var items: Array

	items = [{"id": "consts", "in": {}, "out": {"n": Keno.N, "draw": Keno.DRAW, "max_picks": Keno.MAX_PICKS,
		"ball_t": Keno.BALL_T, "draw_t": Keno.DRAW_T, "pays": Keno.PAYS.map(func(r): return r.map(func(x): return float(x)))}}]
	w.write_case("consts", SRC, items)

	items = []
	for k in range(-1, 13):
		var row: Array = []
		for h in range(-1, 13):
			row.append(Keno.pay_mult(k, h))
		items.append({"id": "pay_mult k=%d" % k, "in": {"k": k, "h0": -1, "h1": 12}, "out": {"mults": row}})
	w.write_case("pay_mult", SRC, items)

	items = []
	for i in 300:
		var p := _pick(g, g.randi_range(0, 10))
		var d := _pick(g, g.randi_range(0, 12))
		if i % 10 == 0:
			p.append(p[0] if not p.is_empty() else 5)   # a repeated pick counts twice
		items.append({"id": "hits#%d" % i, "in": {"p": p, "d": d}, "out": {"hits": Keno.hits(p, d)}})
	w.write_case("hits", SRC, items)

	items = []
	var t = Keno.new()
	for s in [0, 1, 2, 3, 41, 99, 1234567, -5, 9007199254740991]:
		t._rng.seed = s
		var draws: Array = []
		for r in 20:
			draws.append(t.roll_draw())
		items.append({"id": "draw seed=%d" % s, "in": {"seed": s, "n": 20}, "out": {"draws": draws, "state": t._rng.state}})
	w.write_case("draw", SRC, items)

	items = []
	var ex: Dictionary = Keno.lab_exact()
	var ex_rows: Array = []
	for k in ex:
		ex_rows.append([k, ex[k]])
	items.append({"id": "lab_exact", "in": {}, "out": {"exact": ex_rows}})
	for n in [0, 1, 5, 10, 30, 39, 40, 41]:
		var row: Array = []
		for k in range(-1, 12):
			row.append(Keno._choose(n, k))
		items.append({"id": "choose n=%d" % n, "in": {"n": n, "k0": -1, "k1": 11}, "out": {"choose": row}})
	w.write_case("exact", SRC, items)

	items = []
	for c in [[1, 41], [10, 41], [100, 7], [2000, 41], [20000, 41], [5000, 1], [5000, -3]]:
		items.append({"id": "lab_rtp n=%d seed=%d" % c, "in": {"n": c[0], "seed": c[1]}, "out": Keno.lab_rtp(c[0], c[1])})
	w.write_case("rtp", SRC, items)

	items = []
	var mults: Array = [0.0, 0.5, 1.0, 1.6, 2.3, 3.8, 8.5, 30.0, 99.99, 100.0, 2500.0, 3000.0, 0.29, 1.005, 2.675, 0.0999999]
	for k in 60:
		mults.append(snappedf(g.randf_range(0.0, 50.0), 0.001))
	for k in 40:
		mults.append(g.randf_range(0.0, 200.0))
	for m in mults:
		var pays: Array = []
		for bet in [0, 1, 7, 10, 25, 33, 99, 100]:
			pays.append(WM.pay_of(bet, m))
		var cash: Array = []
		for bet in [10, 25, 99, 100]:
			cash.append(WM.pay_of(bet, WM.snapped_mult(m)))
		items.append({"id": "pay m=%s" % str(m), "in": {"m": m, "bets": [0, 1, 7, 10, 25, 33, 99, 100], "cash_bets": [10, 25, 99, 100]},
			"out": {"snapped": WM.snapped_mult(m), "pays": pays, "cash": cash, "mult_s": WM.mult_s(m)}})
	w.write_case("pay", SRC, items)

	items = []
	for k in 80:
		var s := g.randi_range(1, 100000)
		t._rng.seed = s
		t.picks = []
		t.rnd = {}
		var ops: Array = []
		var outs: Array = []
		for m in g.randi_range(1, 30):
			var r := g.randf()
			var bid: String
			if r < 0.7:
				bid = "n%d" % g.randi_range(1, 40)
			elif r < 0.8:
				bid = "clear"
			elif r < 0.92:
				bid = "quick"
			elif r < 0.97:
				bid = "play"
			else:
				bid = ["", "nope", "n"][g.randi_range(0, 2)]
			var live := g.randf() < 0.1
			t.rnd = {"pid": 1} if live else {}
			var ok: bool = t.can(1, bid)
			if ok and bid != "play":
				t.act(1, bid)
			ops.append([bid, live])
			outs.append([ok, t.picks.duplicate()])
		t.rnd = {}
		items.append({"id": "picks#%d" % k, "in": {"seed": s, "ops": ops}, "out": {"steps": outs, "state": t._rng.state}})
	t.free()
	w.write_case("picks", SRC, items)
