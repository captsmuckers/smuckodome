extends RefCounted
## Golden cases: scripts/lobby/casino/wing_machine.gd rules (C#: port/core/Casino/WingMachineRules.cs,
## tests: port/tests/Casino/WingMachineRulesTests.cs). Card L1-39 wing_machine.
##   mult:   snapped_mult, pay_of, mult_s over edges, exact cent steps and seeded random multipliers/bets
##   settle: a real wing_machine.gd instance (no tree, a fake casino): on_bet starts a round, then cash_out /
##           bust / walk_away; what casino.settle was called with, the round and the stats after.
##   consts: MIN_BET / MAX_BET / START_BET, and the base table settings from _init (steps, bet_min, bet_max, limit).

const WM = preload("res://scripts/lobby/casino/wing_machine.gd")
const SRC := "scripts/lobby/casino/wing_machine.gd"


class FakeCasino extends RefCounted:
	var settled: Array = []
	var calls: Array = []
	var chips := 0
	func settle(tid, pid, stake, pay, flush) -> void:
		settled.append([str(tid), int(pid), int(stake), int(pay), bool(flush)])
	func chips_of(_pid) -> int:
		return chips
	func pity_check(pid) -> void:
		calls.append("pity %d" % int(pid))
	func callout(text) -> void:
		calls.append("callout " + str(text))


class FakeMode extends RefCounted:
	func pname_of(pid) -> String:
		return "P%d" % int(pid)


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 3931
	var items: Array = []
	var ms: Array = [0.0, 0.5, 0.99, 0.999, 1.0, 1.005, 1.01, 1.0099999, 1.1, 1.15, 1.2, 1.25, 1.3, 1.45, 1.5, 1.7, 2.0, 2.3,
		2.675, 3.33, 4.35, 9.999, 10.0, 19.99, 20.0, 57.29, 99.99, 99.995, 100.0, 100.5, 250.75, 1000.0, 1.0 / 3.0, 2.0 / 3.0, 0.95 / 0.9,
		0.95 / (0.9 * 0.88), 0.07, 0.29, 0.57, 1.13, 4.1, 8.2, 16.4, 32.8]
	for c in range(100, 1001, 7):
		ms.append(c / 100.0)
	for k in 300:
		ms.append(snappedf(g.randf_range(0.0, 60.0), 0.0) if k % 3 else g.randf_range(0.0, 200.0))
	var bets: Array = [0, 1, 7, 10, 25, 33, 50, 99, 100]
	var k := 0
	for m in ms:
		var bet: int = bets[k % bets.size()] if k < 90 else g.randi_range(10, 100)
		items.append({"id": "mult#%d m=%s bet=%d" % [k, str(m), bet], "in": {"m": m, "bet": bet},
			"out": {"snapped": WM.snapped_mult(m), "pay": WM.pay_of(bet, m), "s": WM.mult_s(m)}})
		k += 1
	w.write_case("mult", SRC, items)

	items = []
	var seq: Array = []
	for bet in [10, 25, 37, 100]:
		for m in [1.0, 1.15, 1.5, 2.3, 4.35, 19.99, 20.0, 57.29, 100.0, 123.456]:
			for st in [0, 1, 3]:
				for how in ["cash", "bust", "away"]:
					seq.append([bet, m, st, how])
	for i in 60:
		seq.append([g.randi_range(10, 100), g.randf_range(0.5, 40.0), g.randi_range(0, 8), ["cash", "bust", "away"][g.randi_range(0, 2)]])
	seq.append([25, 2.0, 1, "none"])
	var n := 0
	for s in seq:
		var fc := FakeCasino.new()
		fc.chips = [0, 9, 10, 500][n % 4]
		var m = WM.new()
		m.casino = fc
		m.mode = FakeMode.new()
		var pid := 2 + n % 3
		var res := {"betting_open_before": m.betting_open(), "legal_play": m.legal("play"), "legal_x": m.legal("x")}
		m.on_bet(pid, "play", int(s[0]))
		res["rnd_after_bet"] = m.rnd.duplicate()
		res["betting_open_during"] = m.betting_open()
		m.rnd.mult = float(s[1])
		m.rnd.step = int(s[2])
		var ret = null
		match str(s[3]):
			"cash": ret = m.cash_out()
			"bust": m.bust()
			"away": m.walk_away()
			"none": m.cash_up()
		res["ret"] = ret
		res["settled"] = fc.settled
		res["calls"] = fc.calls
		res["rnd"] = m.rnd.duplicate()
		res["st"] = m.st.duplicate()
		res["cash_empty"] = m.cash_out()
		items.append({"id": "settle#%d %s" % [n, str(s)], "in": {"bet": s[0], "mult": s[1], "step": s[2], "how": s[3], "pid": pid, "chips": fc.chips},
			"out": res})
		m.free()
		n += 1
	w.write_case("settle", SRC, items)

	var m0 = WM.new()
	items = [{"id": "consts", "in": {}, "out": {"min_bet": WM.MIN_BET, "max_bet": WM.MAX_BET, "start_bet": WM.START_BET,
		"steps": m0.steps, "bet_min": m0.bet_min, "bet_max": m0.bet_max, "limit": m0.limit, "st": m0.st}}]
	m0.free()
	w.write_case("consts", SRC, items)
