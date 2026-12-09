extends RefCounted
## Golden cases: scripts/lobby/casino/derby.gd rules (C#: port/core/Casino/DerbyRules.cs,
## tests: port/tests/Casino/DerbyRulesTests.cs). Card L1-39 derby (the Snail Derby).
##   consts:  N, NAMES, bet limits, CYCLE_BETS, RACE, SHOW, RTP, RTP_MAX, PHOTO, limit.
##   card:    _new_card() with a seeded _rng (odds, strength, card_rtp, rng state), card_rtp on odd lists.
##   race:    a seeded card, then pick_winner() and _start_race(): the winner, every curve, the photo flag and the
##            first snail home; the rng state after.
##   curve:   at_time / resting along seeded curves (edges and inside).
##   resolve: on_bet rows, _resolve(first): every casino.settle, last_paid; my_state per player; legal(kind).
##   lab:     lab_rtp(races) with a seeded _rng.
## Instance methods run on Derby.new() off the scene tree with fakes (bcast/sfx do nothing off-tree).

const Derby = preload("res://scripts/lobby/casino/derby.gd")
const SRC := "scripts/lobby/casino/derby.gd"


class FakeCasino:
	extends RefCounted
	var settles: Array = []
	func settle(_tid, pid, amt, pay, flag) -> void:
		settles.append([pid, amt, pay, flag])
	func callout(_t) -> void:
		pass


class FakeKp:
	extends RefCounted
	func flash(_pid, _t = "", _c = Color.WHITE, _s = 0.0) -> void:
		pass


class FakeMode:
	extends RefCounted
	func pname_of(pid) -> String:
		return "P%d" % pid


class FakeP:
	extends RefCounted
	var peer_id := 0


func _table():
	var t = Derby.new()
	t.casino = FakeCasino.new()
	t.mode = FakeMode.new()
	t.kps = [FakeKp.new(), FakeKp.new(), FakeKp.new(), FakeKp.new()]
	return t


func _first(t) -> int:
	var first := 0
	for i in Derby.N:
		if t._finish_time(i) < t._finish_time(first):
			first = i
	return first


func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 6262
	var items: Array

	items = [{"id": "consts", "in": {}, "out": {"n": Derby.N, "names": Derby.NAMES, "min_bet": Derby.MIN_BET,
		"max_bet": Derby.MAX_BET, "start_bet": Derby.START_BET, "cycle_bets": Derby.CYCLE_BETS, "race": Derby.RACE,
		"show": Derby.SHOW, "rtp": Derby.RTP, "rtp_max": Derby.RTP_MAX, "photo": Derby.PHOTO, "limit": 500}}]
	w.write_case("consts", SRC, items)

	items = []
	var t = _table()
	for k in 400:
		var s: int = k if k < 20 else g.randi_range(-100000, 100000000)
		t._rng.seed = s
		t._new_card()
		items.append({"id": "card seed=%d" % s, "in": {"seed": s},
			"out": {"odds": t.odds.duplicate(), "strength": t.strength.duplicate(), "card_rtp": Derby.card_rtp(t.odds), "state": t._rng.state}})
	for o in [[2, 2, 2, 2, 2, 2], [8, 8, 8, 8, 8, 8], [2, 3, 4, 5, 6, 7], [1], [0, 0], [8, 2, 2, 8, 3, 3]]:
		items.append({"id": "card_rtp %s" % str(o), "in": {"odds": o}, "out": {"card_rtp": Derby.card_rtp(o)}})
	w.write_case("card", SRC, items)

	items = []
	for k in 200:
		var s := g.randi_range(1, 100000000)
		t._rng.seed = s
		t._new_card()
		var picks: Array = []
		for m in 5:
			picks.append(t.pick_winner())
		t._start_race()
		var ft: Array = []
		for i in Derby.N:
			ft.append(t._finish_time(i))
		var st: Dictionary = t._state()
		items.append({"id": "race seed=%d" % s, "in": {"seed": s},
			"out": {"picks": picks, "winner": t.winner, "curves": t.curves.duplicate(true), "finish": ft, "first": _first(t),
				"photo": st.photo, "state": t._rng.state}})
		t.phase = "bets"
	w.write_case("race", SRC, items)

	items = []
	for k in 60:
		t._rng.seed = g.randi_range(1, 100000)
		var c: Array = t._curve(Derby.RACE + g.randf_range(0.0, 5.0), k % 3)
		var ts: Array = [-1.0, 0.0, 30.0]
		for p in c:
			ts.append(float(p[0]))
			ts.append(float(p[0]) + 0.0001)
			ts.append(float(p[0]) - 0.0001)
		for m in 20:
			ts.append(g.randf_range(0.0, 26.0))
		var at: Array = []
		var rest: Array = []
		for tt in ts:
			at.append(Derby.at_time(c, tt))
			rest.append(Derby.resting(c, tt))
		items.append({"id": "curve#%d" % k, "in": {"curve": c, "ts": ts}, "out": {"at": at, "resting": rest}})
	items.append({"id": "curve empty", "in": {"curve": [], "ts": [0.0, 5.0]}, "out": {"at": [0.0, 0.0], "resting": [false, false]}})
	items.append({"id": "curve flat", "in": {"curve": [[0.0, 0.0], [0.0, 0.5], [3.0, 0.5], [3.0, 1.0]], "ts": [0.0, 1.0, 3.0, 4.0]},
		"out": {"at": [0.0, 0.5, 0.5, 1.0].map(func(x): return x) if false else [0.0, 1.0, 3.0, 4.0].map(func(tt): return Derby.at_time([[0.0, 0.0], [0.0, 0.5], [3.0, 0.5], [3.0, 1.0]], tt)),
			"resting": [0.0, 1.0, 3.0, 4.0].map(func(tt): return Derby.resting([[0.0, 0.0], [0.0, 0.5], [3.0, 0.5], [3.0, 1.0]], tt))}})
	w.write_case("curve", SRC, items)

	items = []
	for k in 150:
		t.free()
		t = _table()
		t.odds = []
		for i in Derby.N:
			t.odds.append(g.randi_range(2, 8))
		var ops: Array = []
		for m in g.randi_range(0, 10):
			var op := [g.randi_range(1, 4), str(g.randi_range(0, 5)), g.randi_range(10, 100)]
			ops.append(op)
			t.on_bet(op[0], op[1], op[2])
		var mine_before: Array = []
		for pid in range(1, 5):
			var p := FakeP.new()
			p.peer_id = pid
			mine_before.append(_pairs(t.my_state(p).derby_mine))
		var first := g.randi_range(0, 5)
		t._resolve(first)
		var paid: Array = []
		for pid in range(1, 5):
			var p := FakeP.new()
			p.peer_id = pid
			paid.append(int(t.my_state(p).get("derby_paid", -1)))
		items.append({"id": "resolve#%d" % k, "in": {"odds": t.odds, "ops": ops, "first": first},
			"out": {"mine": mine_before, "settles": t.casino.settles, "last_paid": _pairs(t._last_paid), "paid": paid,
				"bets_left": t.bets.size(), "timer": t.timer}})
	for kd in ["0", "5", "6", "-1", "", "x", "+2", "02", "2.0"]:
		items.append({"id": "legal %s" % JSON.stringify(kd), "in": {"kind": kd}, "out": {"legal": t.legal(kd)}})
	w.write_case("resolve", SRC, items)

	items = []
	for c in [[1, 1], [10, 2], [500, 3], [5000, 41]]:
		t._rng.seed = c[1]
		var r: Dictionary = t.lab_rtp(c[0])
		items.append({"id": "lab_rtp races=%d seed=%d" % c, "in": {"races": c[0], "seed": c[1]},
			"out": {"rtp": r.rtp, "ok": r.ok, "state": t._rng.state}})
	t.free()
	w.write_case("lab", SRC, items)
