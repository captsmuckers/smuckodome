extends RefCounted
## Golden cases: scripts/lobby/casino/hilo.gd rules (+ the wing_machine.gd payout helpers it uses)
## -> port/core/Casino/HiloRules.cs, tests port/tests/Casino/HiloRulesTests.cs.
##   math:   rank, factor, chance, next_mult for every card / rank and both guesses.
##   pay:    wing_machine snapped_mult, pay_of, mult_s (exhaustive small bets + seeded random + edges).
##   rounds: whole rounds on a real HiLo instance (on_bet, can, act) with a recording fake casino; the machine's
##           _rng is seeded and its state checked after every step.
##   lab_rtp: hilo.lab_rtp(n, seed).

const Hilo = preload("res://scripts/lobby/casino/hilo.gd")
const WM = preload("res://scripts/lobby/casino/wing_machine.gd")
const SRC := "scripts/lobby/casino/hilo.gd"


class FakeCasino:
	extends RefCounted
	var settled: Array = []
	func settle(tid: String, pid: int, bet: int, pay: int, solo: bool) -> void:
		settled.append({"tid": tid, "pid": pid, "bet": bet, "pay": pay, "solo": solo})
	func pity_check(_pid: int) -> void:
		pass
	func chips_of(_pid: int) -> int:
		return 1000
	func callout(_text: String) -> void:
		pass


class FakeMode:
	extends RefCounted
	func pname_of(pid: int) -> String:
		return "P%d" % pid


func run(w) -> void:
	var items: Array = []
	for c in 52:
		items.append({"id": "rank(%d)" % c, "in": {"c": c}, "out": {"rank": Hilo.rank(c)}})
	var prods := [1.0, 1.0909090909090908, 2.5, 12.0, 0.95, 400.0]
	for r in range(0, 15):
		for hi in [true, false]:
			var nm: Array = []
			for p in prods:
				nm.append(Hilo.next_mult(p, r, hi))
			items.append({"id": "r=%d hi=%s" % [r, hi], "in": {"r": r, "hi": hi, "prods": prods},
				"out": {"factor": Hilo.factor(r, hi), "chance": Hilo.chance(r, hi), "next_mult": nm}})
	w.write_case("math", SRC, items)

	items = []
	var g := RandomNumberGenerator.new()
	g.seed = 3311
	var mults: Array = [0.0, 1.0, 0.95, 1.14, 1.15, 1.005, 1.0049999, 2.675, 99.99, 100.0, 100.5, 499.999, 500.0, 0.0099, 7.77777, 1.29, 4.35, 0.57, 1.1399999999]
	for k in 300:
		mults.append(g.randf_range(0.0, 3.0) if k % 3 else g.randf_range(0.0, 600.0))
	var bets: Array = [0, 1, 7, 10, 11, 25, 33, 99, 100, -10, 1000, 123457]
	for k in mults.size():
		var m: float = mults[k]
		var bet: int = bets[k % bets.size()] if k < 60 else g.randi_range(10, 100)
		items.append({"id": "pay#%d" % k, "in": {"bet": bet, "mult": m},
			"out": {"snapped": WM.snapped_mult(m), "pay": WM.pay_of(bet, m), "mult_s": WM.mult_s(m)}})
	for bet in range(10, 101):
		for m in [0.95, 1.14, 1.3, 2.28, 4.75]:
			items.append({"id": "pay bet=%d m=%s" % [bet, m], "in": {"bet": bet, "mult": m},
				"out": {"snapped": WM.snapped_mult(m), "pay": WM.pay_of(bet, m), "mult_s": WM.mult_s(m)}})
	w.write_case("pay", "scripts/lobby/casino/wing_machine.gd", items)

	items = []
	for k in 400:
		var seed_v := 1000 + k * 7919
		var bet := g.randi_range(10, 100)
		var h = Hilo.new()
		var fc := FakeCasino.new()
		h.casino = fc
		h.mode = FakeMode.new()
		h._rng.seed = seed_v
		var pid := 2 + k % 5
		h.on_bet(pid, "play", bet)
		var plan: Array = []
		var steps: Array = []
		steps.append(_snap(h, fc, "bet"))
		var cash_at := g.randi_range(1, 9)
		var t := 0
		while not h.rnd.is_empty() and t < 40:
			t += 1
			var bid := ""
			var rk := Hilo.rank(int(h.rnd.card))
			var roll := g.randf()
			if int(h.rnd.step) >= cash_at:
				bid = "cash"
			elif roll < 0.08:
				bid = "cash"   # (often refused at step 0)
			elif roll < 0.18:
				bid = "hi" if rk >= 7 else "lo"   # the long shot (or a can't-lose / refused guess)
			else:
				bid = "hi" if rk < 7 else ("lo" if rk > 7 else ("hi" if g.randf() < 0.5 else "lo"))
			plan.append(bid)
			if h.can(pid, bid):
				h.act(pid, bid)
			steps.append(_snap(h, fc, bid))
		items.append({"id": "round#%d seed=%d" % [k, seed_v], "in": {"seed": seed_v, "pid": pid, "bet": bet, "plan": plan},
			"out": {"steps": steps}})
		h.free()
	w.write_case("rounds", SRC, items)

	items = []
	for s in [31, 1, 77, 2024]:
		for n in [1, 10, 500]:
			items.append({"id": "lab_rtp(%d, %d)" % [n, s], "in": {"n": n, "seed": s}, "out": Hilo.lab_rtp(n, s)})
	w.write_case("lab_rtp", SRC, items)


## The machine after one press: what can be pressed, the round (or null), what was settled, the rng state.
func _snap(h, fc, bid: String) -> Dictionary:
	var r = null
	if not h.rnd.is_empty():
		r = {"bet": int(h.rnd.bet), "mult": float(h.rnd.mult), "step": int(h.rnd.step), "card": int(h.rnd.card),
			"prod": float(h.rnd.prod), "hist": (h.rnd.hist as Array).duplicate(), "last": str(h.rnd.last)}
	var settled = null
	if not fc.settled.is_empty():
		settled = fc.settled.pop_back()
		fc.settled.clear()
	var pid := int(h.player) if h.player != 0 else 0
	return {"bid": bid, "can": [h.can(pid, "play"), h.can(pid, "hi"), h.can(pid, "lo"), h.can(pid, "cash")],
		"rnd": r, "settled": settled, "state": h._rng.state}
