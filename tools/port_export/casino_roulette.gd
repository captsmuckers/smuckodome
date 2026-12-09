extends RefCounted
## Golden cases: scripts/lobby/casino/roulette.gd rules (C#: port/core/Casino/RouletteRules.cs,
## tests: port/tests/Casino/RouletteRulesTests.cs). Card L1-39 roulette.
##   consts:   the rule constants and tables.
##   payout:   payout(sq, n, amt) for every square x every pocket x several amounts (exhaustive), + is_red.
##   squares:  is_square / label_of on every legal square and many illegal strings; square_of(code).
##   pick:     pick_pocket() (_rng.randi() % N) for seeded RNGs: 200 picks each + the final rng state.
##   bets:     on_bet merging (one row per player per square) + the bet clock start, packed_bets, all_ready.
##   resolve:  _resolve() settlement (every casino.settle call, in order) and the "last" list.
## Instance methods run on Roulette.new() off the scene tree with a fake casino/mode/game (no RPC is sent:
## table.bcast returns early off-tree).

const Roulette = preload("res://scripts/lobby/casino/roulette.gd")
const SRC := "scripts/lobby/casino/roulette.gd"
const SQUARES := ["red", "black", "odd", "even", "low", "high"]


class FakeCasino:
	extends RefCounted
	var settles: Array = []
	var escrow := {}
	var bar = null
	func settle(tid, pid, amt, pay, flag) -> void:
		settles.append([pid, amt, pay, flag])
	func _flush(_pid) -> void:
		pass
	func callout(_t) -> void:
		pass
	func pity_check(_pid) -> void:
		pass
	func chips_of(_pid) -> int:
		return 100000
	func held_on(_tid, _pid) -> int:
		return 0


class FakeKp:
	extends RefCounted
	func flash(_pid, _t = "", _c = Color.WHITE, _s = 0.0) -> void:
		pass
	func handles(_bid) -> bool:
		return false


class FakeMode:
	extends RefCounted
	func pname_of(pid) -> String:
		return "P%d" % pid


class FakeGame:
	extends RefCounted
	var players_by_peer := {}


func _table():
	var t = Roulette.new()
	t.casino = FakeCasino.new()
	t.mode = FakeMode.new()
	t.game = FakeGame.new()
	t.kps = [FakeKp.new(), FakeKp.new(), FakeKp.new(), FakeKp.new()]
	return t


func _all_squares() -> Array:
	var out: Array = []
	for n in Roulette.N:
		out.append("n%d" % n)
	out.append_array(SQUARES)
	return out


func _rows(bets: Array) -> Array:
	var out: Array = []
	for b in bets:
		out.append([int(b.pid), str(b.sq), int(b.amt)])
	return out


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 3919
	var items: Array

	items = [{"id": "consts", "in": {}, "out": {"n": Roulette.N, "order": Roulette.ORDER, "reds": Roulette.REDS,
		"min_bet": Roulette.MIN_BET, "max_bet": Roulette.MAX_BET, "start_bet": Roulette.START_BET,
		"bet_time": Roulette.BET_TIME, "hurry": Roulette.HURRY, "spin_time": Roulette.SPIN_TIME,
		"show_time": Roulette.SHOW_TIME, "outside": Roulette.OUTSIDE.map(func(o): return [o[0], o[1]])}}]
	w.write_case("consts", SRC, items)

	# Every square x every pocket x amounts (edges, odd amounts, the limits), and a few random amounts.
	items = []
	var amts := [0, 1, 7, 10, 25, 99, 100, 1000, -5]
	for sq in _all_squares():
		for n in range(-1, Roulette.N + 1):
			var row: Array = []
			for a in amts:
				row.append(Roulette.payout(sq, n, a))
			var ra := g.randi_range(1, 1000)
			items.append({"id": "payout %s on %d" % [sq, n], "in": {"sq": sq, "n": n, "amts": amts, "ra": ra},
				"out": {"pays": row, "pay_ra": Roulette.payout(sq, n, ra), "red": Roulette.is_red(n)}})
	for sq in ["", "n", "nope", "RED", "n19"]:
		for n in [0, 5, 12]:
			items.append({"id": "payout %s on %d" % [JSON.stringify(sq), n], "in": {"sq": sq, "n": n, "amts": amts, "ra": 50},
				"out": {"pays": amts.map(func(a): return Roulette.payout(sq, n, a)), "pay_ra": Roulette.payout(sq, n, 50),
					"red": Roulette.is_red(n)}})
	w.write_case("payout", SRC, items)

	items = []
	var strs: Array = _all_squares()
	strs.append_array(["", "n", "n19", "n-1", "n+5", "n05", "n00", "n 5", "n5 ", "nx", "N5", "RED", "Red", "red ", "zero",
		"5", "n18", "n1.0", "-", "n-0", "n+0", "nn1", "low", "high"])
	for s in strs:
		items.append({"id": "sq %s" % JSON.stringify(s), "in": {"sq": s},
			"out": {"is_square": Roulette.is_square(s), "label": Roulette.label_of(s)}})
	for code in [0, 1, 9, 18, 99, 100, 101, 102, 103, 104, 105, 106, 200, -3]:
		items.append({"id": "code %d" % code, "in": {"code": code}, "out": {"square_of": Roulette.square_of(code)}})
	w.write_case("squares", SRC, items)

	items = []
	var t = _table()
	for s in [0, 1, 2, 7, 42, 1234567, -9, 9007199254740991]:
		t._rng.seed = s
		var picks: Array = []
		for i in 200:
			picks.append(t.pick_pocket())
		items.append({"id": "pick seed=%d" % s, "in": {"seed": s}, "out": {"picks": picks, "state": t._rng.state}})
	t.free()
	w.write_case("pick", SRC, items)

	# on_bet merging + clock, packed_bets, all_ready.
	items = []
	for k in 120:
		t = _table()
		var ops: Array = []
		var tm0 := -1.0 if g.randf() < 0.7 else snappedf(g.randf_range(0.5, 19.0), 0.25)
		t.timer = tm0
		for m in g.randi_range(1, 12):
			var pid := g.randi_range(1, 4)
			var sq: String = _all_squares()[g.randi_range(0, Roulette.N + 5)]
			var a := g.randi_range(10, 100)
			ops.append([pid, sq, a])
			t.on_bet(pid, sq, a)
		var esc := {}
		var ready: Array = []
		for pid in range(1, 5):
			if g.randf() < 0.6:
				esc[pid] = g.randi_range(0, 3) * 25
			if g.randf() < 0.5:
				ready.append(pid)
		t.casino.escrow = {"roulette": esc}
		for pid in ready:
			t.ready_to_spin[pid] = true
		var esc_rows: Array = []
		for pid in esc:
			esc_rows.append([pid, esc[pid]])
		items.append({"id": "bets#%d" % k, "in": {"timer": tm0, "ops": ops, "escrow": esc_rows, "ready": ready},
			"out": {"bets": _rows(t.bets), "timer": t.timer, "packed": Array(t.packed_bets()), "all_ready": t.all_ready()}})
		t.free()
	w.write_case("bets", SRC, items)

	# _resolve: settle every row in order; "last" keeps the 10 newest pockets.
	items = []
	for k in 150:
		t = _table()
		var rows: Array = []
		for m in g.randi_range(0, 10):
			var b := {"pid": g.randi_range(1, 5), "sq": _all_squares()[g.randi_range(0, Roulette.N + 5)],
				"amt": g.randi_range(10, 1000), "col": Color.WHITE}
			rows.append([b.pid, b.sq, b.amt])
			t.bets.append(b)
		var last: Array = []
		for m in g.randi_range(0, 12):
			last.append(g.randi_range(0, Roulette.N - 1))
		t.last = last.duplicate()
		t.pocket = k % Roulette.N if k < 2 * Roulette.N else g.randi_range(0, Roulette.N - 1)
		var pk: int = t.pocket
		t._resolve()
		items.append({"id": "resolve#%d pocket=%d" % [k, pk], "in": {"bets": rows, "pocket": pk, "last": last},
			"out": {"settles": t.casino.settles, "last": t.last, "phase": t.phase, "timer": t.timer, "bets_left": t.bets.size()}})
		t.free()
	w.write_case("resolve", SRC, items)
