extends RefCounted
## Golden cases: scripts/lobby/casino/balloon.gd rules (C#: port/core/Casino/BalloonRules.cs, tests:
## port/tests/Casino/BalloonRulesTests.cs). Card L1-39 balloon.
##   curve:   mult_at(t), pop_point(u), pay_of(bet, m) (the money maths: pinned exactly)
##   lab:     lab_rtp(n, seed)
##   start:   _start() on a table instance: the server's pop point from a seeded _rng (+ force_pop), rng state
##   buttons: _split, betting_open, button_enabled, owner_of on random table states
##   cash:    cash_out(pid) on random states (a fake casino records the settle call)

const Balloon = preload("res://scripts/lobby/casino/balloon.gd")
const SRC := "scripts/lobby/casino/balloon.gd"


class FakeCasino:
	var settles: Array = []
	var calls: Array = []
	func settle(tid, pid, bet, pay, flag) -> void:
		settles.append([str(tid), int(pid), int(bet), int(pay), bool(flag)])
	func chips_of(_pid) -> int:
		return 1000
	func pity_check(_pid) -> void:
		pass
	func callout(text) -> void:
		calls.append(str(text))


class FakeMode:
	func pname_of(pid) -> String:
		return "P%d" % int(pid)


class FakeKp:
	func flash(_a = null, _b = null, _c = null, _d = null) -> void:
		pass


func _table(g: RandomNumberGenerator) -> Dictionary:
	var phases := ["idle", "bets", "up", "pop"]
	var seat_of: Array = []
	for i in 4:
		seat_of.append([0, 0, 1, 2, 3, 4][g.randi_range(0, 5)])
	var bets: Array = []
	for pid in [1, 2, 3, 4]:
		if g.randf() < 0.45:
			var st := g.randi_range(0, 3)
			if seat_of.has(pid) and g.randf() < 0.8:
				st = seat_of.find(pid)
			var out := 0.0 if g.randf() < 0.6 else snappedf(g.randf_range(1.0, 5.0), 0.01)
			bets.append([pid, 10 + 5 * g.randi_range(0, 48), st, out])
	return {"phase": phases[g.randi_range(0, 3)], "seat_of": seat_of, "bets": bets}


func _apply(t, s: Dictionary) -> void:
	t.phase = s.phase
	t.seat_of = (s.seat_of as Array).duplicate()
	t.bets = {}
	for b in s.bets:
		t.bets[int(b[0])] = {"bet": int(b[1]), "st": int(b[2]), "out": float(b[3])}


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 3121
	var items: Array = []
	# curve: mult_at
	var ts: Array = [-5.0, -0.001, 0.0, 0.001, 5.776, 5.777, 5.78, 19.18, 19.19, 38.37, 38.376, 38.38, 40.0, 1000.0]
	for k in 801:
		ts.append(k * 0.05)
	for k in 200:
		ts.append(g.randf_range(0.0, 40.0))
	for t in ts:
		items.append({"id": "mult_at(%s)" % str(t), "in": {"f": "mult_at", "x": float(t)}, "out": Balloon.mult_at(t)})
	# pop_point
	var us: Array = [0.0, 1e-12, 1e-9, 0.0095, 0.0094999, 0.00950001, 0.5, 0.475, 0.95, 0.9500001, 0.94999, 0.96, 1.0, 0.1, 0.3, 0.19]
	for k in 300:
		us.append(1.0 - g.randf())
	for k in 100:
		us.append(0.95 / (1.0 + k * 0.37))
	for u in us:
		items.append({"id": "pop_point(%s)" % str(u), "in": {"f": "pop_point", "x": float(u)}, "out": Balloon.pop_point(u)})
	w.write_case("curve", SRC, items)

	items = []
	var ms: Array = [1.0, 1.01, 1.1, 1.15, 1.29, 2.01, 4.35, 9.99, 33.33, 57.07, 99.99, 100.0]
	for bet in [10, 25, 33, 99, 100, 250]:
		for m in ms:
			items.append({"id": "pay_of(%d, %s)" % [bet, str(m)], "in": {"bet": bet, "m": m}, "out": Balloon.pay_of(bet, m)})
	for k in 600:
		var bet := g.randi_range(10, 250)
		var m: float = Balloon.mult_at(g.randf_range(0.0, 39.0)) if k % 2 == 0 else g.randf_range(1.0, 100.0)
		items.append({"id": "pay#%d" % k, "in": {"bet": bet, "m": m}, "out": Balloon.pay_of(bet, m)})
	w.write_case("pay", SRC, items)

	items = []
	for sv in [71, 1, 2, 99]:
		for n in [1, 7, 100, 2000]:
			items.append({"id": "lab_rtp(%d, %d)" % [n, sv], "in": {"n": n, "seed": sv}, "out": Balloon.lab_rtp(n, sv)})
	w.write_case("lab", SRC, items)

	items = []
	var t = Balloon.new()
	t.casino = FakeCasino.new()
	t.mode = FakeMode.new()
	for k in 60:
		var sv := 1000 + k * 7919
		var fp := -1.0
		if k % 10 == 3:
			fp = 2.5
		elif k % 10 == 7:
			fp = 0.5
		elif k % 10 == 9:
			fp = 1.0
		t._rng.seed = sv
		t.force_pop = fp
		t.phase = "bets"
		t.t_up = 3.0
		t._start()
		items.append({"id": "start#%d" % k, "in": {"seed": sv, "force_pop": fp},
			"out": {"phase": t.phase, "t_up": t.t_up, "pop_at": t.pop_at, "force_pop": t.force_pop, "state": t._rng.state}})
	w.write_case("start", SRC, items)

	items = []
	var bids := ["s0.play", "s1.play", "s2.cash", "s3.cash", "s0.cash", "s1.5", "s2.ok", "s4.play", "s-1.play", "x0.play",
		"s.play", "sx.play", "s+1.play", "s01.play", "s3.", "s2", "play", ""]
	var places := ["s0", "s1", "s2", "s3", "s4", "s-1", "x", ""]
	for bid in bids:
		items.append({"id": "split(%s)" % bid, "in": {"f": "split", "bid": bid}, "out": Balloon._split(bid)})
	for k in 400:
		var s := _table(g)
		_apply(t, s)
		var en: Array = []
		for pid in [1, 2, 3, 4, 5]:
			var row: Array = []
			for bid in bids:
				row.append(t.button_enabled(pid, bid))
			en.append(row)
		var own: Array = []
		for pl in places:
			own.append(t.owner_of(pl))
		items.append({"id": "table#%d" % k, "in": {"f": "table", "state": s, "bids": bids, "places": places, "pids": [1, 2, 3, 4, 5]},
			"out": {"open": t.betting_open(), "enabled": en, "owner": own}})
	w.write_case("buttons", SRC, items)

	items = []
	var kps: Array = [FakeKp.new(), FakeKp.new(), FakeKp.new(), FakeKp.new()]
	t.kps = kps
	for k in 500:
		var s := _table(g)
		if k % 4 != 0:
			s.phase = "up"
		_apply(t, s)
		t.t_up = g.randf_range(0.0, 40.0) if k % 5 != 0 else [0.0, 5.776, 19.19, 38.376, 0.01][k / 5 % 5]
		t.pop_at = Balloon.pop_point(1.0 - g.randf())
		if k % 7 == 0:
			t.pop_at = Balloon.mult_at(t.t_up)
		var pid := g.randi_range(1, 5)
		var fc = FakeCasino.new()
		t.casino = fc
		var pay: int = t.cash_out(pid)
		var after: Array = []
		for b in s.bets:
			after.append(float(t.bets[int(b[0])].out))
		items.append({"id": "cash#%d" % k, "in": {"state": s, "t_up": t.t_up, "pop_at": t.pop_at, "pid": pid},
			"out": {"pay": pay, "outs": after, "settles": fc.settles, "callouts": fc.calls}})
	for k in 30:   # big cash-outs (x20 and up: the High Rollers callout)
		var s := {"phase": "up", "seat_of": [1, 2, 0, 0], "bets": [[1, 10 + 5 * g.randi_range(0, 48), 0, 0.0], [2, 50, 1, 0.0]]}
		_apply(t, s)
		t.t_up = g.randf_range(24.0, 38.4)
		t.pop_at = 100.0 if k % 5 else Balloon.mult_at(t.t_up)
		var fc = FakeCasino.new()
		t.casino = fc
		var pay: int = t.cash_out(1)
		items.append({"id": "bigcash#%d" % k, "in": {"state": s, "t_up": t.t_up, "pop_at": t.pop_at, "pid": 1},
			"out": {"pay": pay, "outs": [float(t.bets[1].out), float(t.bets[2].out)], "settles": fc.settles, "callouts": fc.calls}})
	w.write_case("cash", SRC, items)
	t.free()
