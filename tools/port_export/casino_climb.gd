extends RefCounted
## Golden cases: scripts/lobby/casino/climb.gd rules (+ the wing_machine.gd pay helpers it settles with)
## (C#: port/core/Casino/ClimbRules.cs, tests: port/tests/Casino/ClimbRulesTests.cs). Card L1-39 climb.
##   math:   boards, safe_p, mult_at for every difficulty and row count; the pay helpers on every multiplier.
##   rot:    _roll_rot(d) with seeded _rng (+ rng state).
##   lab:    lab_rtp(n, seed).
##   rounds: whole rounds on a real Climb instance (difficulty pick, on_bet, can, step, cash) with a recording fake
##           casino: the round, view(), settles and the rng state after every press.

const Climb = preload("res://scripts/lobby/casino/climb.gd")
const WM = preload("res://scripts/lobby/casino/wing_machine.gd")
const SRC := "scripts/lobby/casino/climb.gd"


class FakeCasino:
	extends RefCounted
	var settles: Array = []
	var bar = null
	func settle(_tid, pid, bet, pay, flag) -> void:
		settles.append([pid, bet, pay, flag])
	func pity_check(_pid) -> void:
		pass
	func chips_of(_pid) -> int:
		return 1000
	func callout(_t) -> void:
		pass


class FakeMode:
	extends RefCounted
	func pname_of(pid) -> String:
		return "P%d" % pid


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 5353
	var items: Array

	items = []
	for d in 3:
		var mults: Array = []
		for rows in range(-1, Climb.ROWS + 2):
			mults.append(Climb.mult_at(d, rows))
		var pays: Array = []
		for rows in range(0, Climb.ROWS + 1):
			var m: float = Climb.mult_at(d, rows)
			pays.append([WM.snapped_mult(m), WM.pay_of(10, m), WM.pay_of(25, m), WM.pay_of(99, m), WM.pay_of(100, m), WM.mult_s(m)])
		items.append({"id": "diff %d" % d, "in": {"d": d, "rows0": -1, "rows1": Climb.ROWS + 1},
			"out": {"name": Climb.DIFFS[d][0], "boards": Climb.boards(d), "rotten": Climb.DIFFS[d][2], "safe_p": Climb.safe_p(d),
				"mults": mults, "pays": pays}})
	items.append({"id": "consts", "in": {}, "out": {"rows": Climb.ROWS, "edge": Climb.EDGE}})
	w.write_case("math", SRC, items)

	items = []
	var t = Climb.new()
	for k in 90:
		var s: int = g.randi_range(-1000, 100000000)
		var d: int = k % 3
		t._rng.seed = s
		var rots: Array = []
		for m in 5:
			rots.append(t._roll_rot(d))
		items.append({"id": "rot#%d d=%d" % [k, d], "in": {"seed": s, "d": d, "n": 5}, "out": {"rots": rots, "state": t._rng.state}})
	w.write_case("rot", SRC, items)

	items = []
	for c in [[1, 51], [10, 51], [500, 3], [20000, 51], [5000, -7]]:
		items.append({"id": "lab_rtp n=%d seed=%d" % c, "in": {"n": c[0], "seed": c[1]}, "out": Climb.lab_rtp(c[0], c[1])})
	w.write_case("lab", SRC, items)

	items = []
	for k in 300:
		var s: int = g.randi_range(1, 100000000)
		t._rng.seed = s
		t.casino = FakeCasino.new()
		t.mode = FakeMode.new()
		t.rnd = {}
		t.diff = 0
		var pid := 1 + k % 4
		var plan: Array = []
		var steps: Array = []
		var dbid := "d%d" % [0, 1, 2, 2, 7, -1][k % 6]
		plan.append(dbid)
		if t.can(pid, dbid):
			t.act(pid, dbid)
		steps.append(_snap(t, pid))
		var bet := g.randi_range(10, 100)
		t.on_bet(pid, "play", bet)
		steps.append(_snap(t, pid))
		var cash_at := g.randi_range(1, 9)
		var guard := 0
		while not t.rnd.is_empty() and guard < 20:
			guard += 1
			var bid: String
			if int(t.rnd.step) >= cash_at or g.randf() < 0.05:
				bid = "cash"
			elif g.randf() < 0.05:
				bid = ["play", "d1", "b9", "x"][g.randi_range(0, 3)]
			else:
				bid = "b%d" % g.randi_range(0, 3)
			plan.append(bid)
			if t.can(pid, bid):
				t.act(pid, bid)
			steps.append(_snap(t, pid))
		items.append({"id": "round#%d" % k, "in": {"seed": s, "pid": pid, "bet": bet, "plan": plan}, "out": {"steps": steps}})
	t.free()
	w.write_case("rounds", SRC, items)


func _snap(t, pid: int) -> Dictionary:
	var r = null
	if not t.rnd.is_empty():
		r = {"bet": int(t.rnd.bet), "mult": float(t.rnd.mult), "step": int(t.rnd.step), "diff": int(t.rnd.diff), "rot": t.rnd.rot.duplicate(true)}
	var settles: Array = t.casino.settles.duplicate()
	t.casino.settles.clear()
	return {"rnd": r, "view": t.view(), "settles": settles, "diff": t.diff, "state": t._rng.state,
		"can": [t.can(pid, "play"), t.can(pid, "cash"), t.can(pid, "b0"), t.can(pid, "b3"), t.can(pid, "d1")]}
