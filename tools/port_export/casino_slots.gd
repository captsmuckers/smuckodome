extends RefCounted
## Golden cases: scripts/lobby/casino/slots.gd rules (C#: port/core/Casino/SlotsRules.cs,
## tests: port/tests/Casino/SlotsRulesTests.cs). Card L1-39 slots.
##   consts:  SYMS, STRIPS, N, THREE, DOGS, TEASE, BETS, bet limits, jackpot seed/cut, SPRAY, STOP, TEASE_STOP.
##   lines:   every one of the 8,000 stop combinations: sym names, pays, teases, near_miss, stop_at, pack/unpack.
##   stops:   sym(r, stop) off the ends (posmod), unpack of odd codes.
##   roll:    roll_stops(rng) with seeded rngs (+ rng state).
##   exact:   exact() and lab_rtp(n, seed) (seeded odds lab, an instance method that only uses its own RNG).
##   spins:   on_bet's jackpot cut and roll (seeded _rng), then _resolve(): the settle, the new pot, the spray split.
## Instance methods run on Slots.new() off the scene tree with fakes (bcast does nothing off-tree).

const Slots = preload("res://scripts/lobby/casino/slots.gd")
const Store = preload("res://scripts/lobby/casino/store.gd")
const SRC := "scripts/lobby/casino/slots.gd"


class FakeCasino:
	extends RefCounted
	var settles: Array = []
	var bar = null
	var _callout_t := 0.0
	var POP_GOLD := Color.GOLD
	func settle(_tid, pid, amt, pay, flag) -> void:
		settles.append([pid, amt, pay, flag])
	func callout(_t) -> void:
		pass
	func pop(_a, _b, _c, _d, _e) -> void:
		pass
	func chips_of(_pid) -> int:
		return 1000
	func pity_check(_pid) -> void:
		pass


class FakeMode:
	extends RefCounted
	func pname_of(pid) -> String:
		return "P%d" % pid


class FakeGame:
	extends RefCounted
	var players_by_peer := {}


func _table():
	var t = Slots.new()
	t.casino = FakeCasino.new()
	t.mode = FakeMode.new()
	t.game = FakeGame.new()
	t.machines = [{"pid": 0, "spin": false, "t": 0.0, "stops": [0, 0, 0], "syms": [], "bet": 0, "bump": 0, "spinner": 0}]
	return t


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 7777
	var items: Array

	items = [{"id": "consts", "in": {}, "out": {"syms": Slots.SYMS, "strips": Slots.STRIPS, "n": Slots.N, "three": Slots.THREE,
		"dogs": Slots.DOGS, "tease": Slots.TEASE, "bets": Slots.BETS, "min_bet": Slots.MIN_BET, "max_bet": Slots.MAX_BET,
		"start_bet": Slots.START_BET, "jackpot_seed": Slots.JACKPOT_SEED, "jackpot_cut": Slots.JACKPOT_CUT, "spray": Slots.SPRAY,
		"spray_n": Slots.SPRAY_N, "stop": Slots.STOP, "tease_stop": Slots.TEASE_STOP}}]
	w.write_case("consts", SRC, items)

	items = []
	for a in Slots.N:
		for b in Slots.N:
			for c in Slots.N:
				var stops := [a, b, c]
				var s: Array = Slots.names_of(stops)
				var code: int = Slots.pack(stops)
				items.append({"id": "%d,%d,%d" % stops, "in": {"stops": stops},
					"out": {"names": s, "pays": Slots.pays(s), "teases": Slots.teases(s), "near": Slots.near_miss(stops),
						"stop2": Slots.stop_at(2, s), "code": code, "unpack": Slots.unpack(code)}})
	w.write_case("lines", SRC, items)

	items = []
	for r in 3:
		for stop in [-41, -21, -20, -19, -1, 0, 19, 20, 21, 39, 40, 100]:
			items.append({"id": "sym r=%d stop=%d" % [r, stop], "in": {"r": r, "stop": stop}, "out": {"sym": Slots.sym(r, stop)}})
	for r in 2:
		items.append({"id": "stop_at r=%d" % r, "in": {"r": r, "names": ["PIE", "PIE", "PIE"]}, "out": {"stop_at": Slots.stop_at(r, ["PIE", "PIE", "PIE"])}})
	for code in [0, 31, 32, 1023, 1024, 32767, 32768, 99999, -1]:
		items.append({"id": "unpack %d" % code, "in": {"code": code}, "out": {"unpack": Slots.unpack(code)}})
	for lst in [[19, 19, 19], [21, 0, 0], [-1, 0, 0], [0, 33, 0]]:
		items.append({"id": "pack %s" % str(lst), "in": {"stops": lst}, "out": {"pack": Slots.pack(lst)}})
	w.write_case("stops", SRC, items)

	items = []
	for s in [0, 1, 2, 777, 31337, -8, 9007199254740991]:
		var rng := RandomNumberGenerator.new()
		rng.seed = s
		var rolls: Array = []
		for k in 50:
			rolls.append(Slots.roll_stops(rng))
		items.append({"id": "roll seed=%d" % s, "in": {"seed": s, "n": 50}, "out": {"rolls": rolls, "state": rng.state}})
	w.write_case("roll", SRC, items)

	items = []
	items.append({"id": "exact", "in": {}, "out": Slots.exact()})
	var t = _table()
	for c in [[1, 777], [40, 777], [1000, 777], [20000, 777], [5000, 3], [3000, -1]]:
		var lr: Dictionary = t.lab_rtp(c[0], c[1])
		var top: Array = []
		for m in lr.wins_by_mult:
			top.append([m, lr.wins_by_mult[m]])
		lr.wins_by_mult = top
		items.append({"id": "lab_rtp n=%d seed=%d" % c, "in": {"n": c[0], "seed": c[1]}, "out": lr})
	t.free()
	w.write_case("exact", SRC, items)

	# on_bet then _resolve, with seeded _rng; every 4th spin forced onto the jackpot (three toilets: 8,1,10).
	items = []
	for k in 200:
		t = _table()
		var s := g.randi_range(1, 1000000)
		t._rng.seed = s
		var pot: int = [5000, 5000, 5003, 12345, 250000, 7][k % 6] if k < 30 else g.randi_range(5000, 60000)
		t.jackpot = pot
		var bet := g.randi_range(10, 100)
		t.machines[0].pid = 4
		t.on_bet(4, "pull", bet)
		var rolled: Array = t.machines[0].stops.duplicate()
		var pot_after_bet: int = t.jackpot
		var forced := k % 4 == 0
		if forced:
			t.machines[0].stops = [8, 1, 10]
			t.machines[0].syms = Slots.names_of([8, 1, 10])
		t._resolve(0)
		var spray: Array = []
		for c in t.spray:
			spray.append([int(c[2]), int(c[3])])
		items.append({"id": "spin#%d" % k, "in": {"seed": s, "jackpot": pot, "bet": bet, "force_jackpot": forced},
			"out": {"rolled": rolled, "pot_after_bet": pot_after_bet, "settles": t.casino.settles, "jackpot": t.jackpot,
				"spray": spray, "state": t._rng.state, "store": Store.jackpot}})
		t.free()
	w.write_case("spins", SRC, items)
