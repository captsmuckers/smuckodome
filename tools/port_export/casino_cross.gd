extends RefCounted
## Golden cases: scripts/lobby/casino/cross.gd rules (C#: port/core/Casino/CrossRules.cs, tests:
## port/tests/Casino/CrossRulesTests.cs). Card L1-39 cross (CROSS THE STREET).
##   mult:   mult_at(k) for k = 0..8, mult_s and pay_of on each (the lane labels and payouts)
##   rtp:    lab_rtp(n, seed) (the server's maths, its own seeded RNG)
##   rounds: a real cross.gd instance (no tree, a fake casino), _rng seeded: on_bet, then STEP / CASH OUT presses
##           (act) until the round ends; per press: can() for every button, the round, view(), casino.settle calls
##   force:  the labs' forced outcomes (force list) instead of the RNG
##   consts: LANES, EDGE, BONK, the table settings from _init

const Cross = preload("res://scripts/lobby/casino/cross.gd")
const SRC := "scripts/lobby/casino/cross.gd"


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


func _cans(m) -> Array:
	return [m.can(1, "play"), m.can(1, "step"), m.can(1, "cash"), m.can(1, "x")]


func run(w) -> void:
	var items: Array = []
	for k in Cross.LANES + 1:
		var mk: float = Cross.mult_at(k)
		var pays: Array = []
		for bet in [10, 25, 33, 50, 77, 100]:
			pays.append(Cross.pay_of(bet, mk))
		items.append({"id": "mult_at(%d)" % k, "in": {"k": k}, "out": {"mult": mk, "s": Cross.mult_s(mk), "pays": pays}})
	w.write_case("mult", SRC, items)

	items = []
	for nv in [[0, 61], [1, 61], [5, 61], [100, 61], [2000, 61], [500, 1], [500, 7], [1000, 12345]]:
		var nn: int = nv[0]
		var r: Dictionary = {}
		if nn > 0:
			r = Cross.lab_rtp(nn, nv[1])
		else:
			r = {"skip": true}   # (n = 0 divides by zero in GDScript: rtp = 0 / 0)
		items.append({"id": "lab_rtp(%d, %d)" % nv, "in": {"n": nn, "seed": nv[1]}, "out": r})
	w.write_case("rtp", SRC, items)

	items = []
	var g := RandomNumberGenerator.new()
	g.seed = 1515
	for n in 160:
		var fc := FakeCasino.new()
		fc.chips = [0, 9, 10, 500][n % 4]
		var m = Cross.new()
		m.casino = fc
		m.mode = FakeMode.new()
		var sd := 1000 + n * 17
		m._rng.seed = sd
		var pid := 2 + n % 3
		var bet := g.randi_range(10, 100)
		var target := g.randi_range(0, 9)   # cash out after this many lanes (9 = never: walk the whole street)
		var lg: Array = [{"cans": _cans(m)}]
		m.on_bet(pid, "play", bet)
		var presses: Array = []
		var guard := 0
		while not m.rnd.is_empty() and guard < 20:
			guard += 1
			var bid := "cash" if int(m.rnd.step) >= target and target < 9 and m.can(pid, "cash") else "step"
			presses.append(bid)
			m.act(pid, bid)
			lg.append({"bid": bid, "cans": _cans(m), "rnd": m.rnd.duplicate(), "view": m.view(), "st": m.st.duplicate()})
		items.append({"id": "round#%d seed=%d bet=%d target=%d" % [n, sd, bet, target],
			"in": {"seed": sd, "pid": pid, "bet": bet, "target": target, "chips": fc.chips, "presses": presses},
			"out": {"lg": lg, "settled": fc.settled, "calls": fc.calls, "rng_state": m._rng.state}})
		m.free()
	w.write_case("rounds", SRC, items)

	items = []
	var forces: Array = [[true], [false, true], [false, false, false, false, false, false, false, false], [false, false, false, true],
		[false, false, false, false, false, false, false, true]]
	for fi in forces.size():
		var fc := FakeCasino.new()
		fc.chips = 500
		var m = Cross.new()
		m.casino = fc
		m.mode = FakeMode.new()
		m._rng.seed = 99
		m.force = (forces[fi] as Array).duplicate()
		m.on_bet(5, "play", 40)
		var lg: Array = []
		while not m.rnd.is_empty():
			m.act(5, "step")
			lg.append({"rnd": m.rnd.duplicate(), "view": m.view()})
		items.append({"id": "force#%d" % fi, "in": {"force": forces[fi], "seed": 99, "bet": 40, "pid": 5},
			"out": {"lg": lg, "settled": fc.settled, "force_left": m.force, "rng_state": m._rng.state}})
		m.free()
	w.write_case("force", SRC, items)

	var m0 = Cross.new()
	items = [{"id": "consts", "in": {}, "out": {"lanes": Cross.LANES, "edge": Cross.EDGE, "bonk": Cross.BONK, "id": m0.id,
		"title": m0.title, "yaw": m0.yaw, "steps": m0.steps, "bet_min": m0.bet_min, "bet_max": m0.bet_max, "limit": m0.limit}}]
	m0.free()
	w.write_case("consts", SRC, items)
