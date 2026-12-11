extends RefCounted
## Golden cases: Grandma's casino blackjack table, the parts with no engine (P4-CAS-02). C#: port/core/Casino/
## BjSeats.cs, BjTable.cs, BjTable.Deal.cs; tests: port/tests/Casino/BjSeatsTests.cs, BjTableTests.cs, BjDealTests.cs.
##   seats:  blackjack.gd seat_pos / spot / con_frame / on_con / total_pos (32-bit vectors, written widened).
##   rules:  seeded tables (phase, claims, hands set directly) queried and changed through _split, _seat_of, owner_of,
##           button_enabled, legal, betting_open, _claim, _unclaim, _check_all_locked; a snapshot after every op.
##   deal:   seeded tables (the table's own RNG seeded, the shoe part-used) through _claim, on_bet (bet / double),
##           _deal, _pay, on_gone, _state; after every op the full state, every casino.settle call and the RNG state.
## The REAL blackjack.gd instance runs off the scene tree (bcast / sfx do nothing there) with a fake casino and game.

const BJ = preload("res://scripts/lobby/casino/blackjack.gd")
const Rules = preload("res://games/blackjack/rules.gd")
const SRC := "scripts/lobby/casino/blackjack.gd"
const PHASES := ["bets", "play", "dealer", "show"]


class FakePlayer:
	var pname := ""
	var peer_id := 0


class FakeCasino:
	var settles: Array = []
	func settle(tid: String, pid: int, bet: int, pay: int, led := false) -> void:
		settles.append([tid, pid, bet, pay, led])


class FakeGame:
	var players_by_peer := {}


static func _v(v: Vector3) -> Array:
	return [v.x, v.y, v.z]


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 2121
	_seats(w, g)
	_rules(w, g)
	_deal(w, g)


func _seats(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	for i in range(-1, 8):
		var f: Dictionary = BJ.con_frame(i)
		var on: Array = []
		var uz: Array = []
		for k in 4:
			var u := g.randf_range(-0.3, 0.3)
			var z := g.randf_range(-0.3, 0.3)
			uz.append([u, z])
			on.append(_v(BJ.on_con(f, u, z)))
		items.append({"id": "seat %d" % i, "in": {"i": i, "uz": uz}, "out": {"seat": _v(BJ.seat_pos(i)), "spot": _v(BJ.spot(i)),
			"frame": {"c": _v(f.c), "n": _v(f.n), "d": _v(f.d), "right": _v(f.right), "out": _v(f.out)}, "on_con": on,
			"total": _v(BJ.total_pos(i))}})
	w.write_case("seats", SRC, items)


static func _hand_rows(t) -> Array:
	var out: Array = []
	for i in t.hands:
		var h: Dictionary = t.hands[i]
		out.append([i, h.pid, h.cards.duplicate(), h.bet, h.done, h.dbl, float(h.t)])
	return out


static func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out


func _random_hand(g: RandomNumberGenerator, pid: int) -> Dictionary:
	var cards: Array = []
	for c in g.randi_range(0, 4):
		cards.append(g.randi_range(0, 51))
	return {"pid": pid, "cards": cards, "bet": g.randi_range(10, 250), "done": g.randf() < 0.4, "dbl": g.randf() < 0.2,
		"t": g.randf_range(0.0, 20.0)}


func _rules(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	var bids := ["s0.play", "s1.hit", "s2.stand", "s3.double", "s5.k5", "s6.play", "s-1.play", "s.hit", "x1.hit", "s12.play",
		"s01.hit", "s4.", "s4.pALL", "spin", "s2.hit.x", "s+1.hit", "s 1.hit", "s3.HIT"]
	for sess in 60:
		var t = BJ.new()
		t.phase = PHASES[g.randi_range(0, 3)]
		t.timer = [-1.0, 5.0, 0.01][g.randi_range(0, 2)]
		var timer0: float = t.timer
		var pids := [11, 12, 13, 14, 15, 16, 17]
		var start_claims: Array = []
		var start_hands: Array = []
		for i in 6:
			if g.randf() < 0.5:
				var pid: int = pids[g.randi_range(0, pids.size() - 1)]
				if not t.claims.values().has(pid):
					t.claims[i] = pid
					start_claims.append([i, pid])
			if g.randf() < 0.45:
				var pid: int = int(t.claims.get(i, pids[g.randi_range(0, pids.size() - 1)])) if g.randf() < 0.8 else pids[g.randi_range(0, 6)]
				var h := _random_hand(g, pid)
				t.hands[i] = h
				start_hands.append([i, h.pid, h.cards.duplicate(), h.bet, h.done, h.dbl, h.t])
		var ops: Array = []
		for step in 25:
			var r := g.randf()
			var op: Array
			var res = null
			var pid: int = pids[g.randi_range(0, pids.size() - 1)]
			if r < 0.12:
				var bid: String = bids[g.randi_range(0, bids.size() - 1)]
				op = ["split", bid]
				res = BJ._split(bid)
			elif r < 0.22:
				op = ["seat_of", pid]
				res = t._seat_of(pid)
			elif r < 0.32:
				var place: String = ["s0", "s3", "s5", "s6", "s", "x2", "", "s-1"][g.randi_range(0, 7)]
				op = ["owner_of", place]
				res = t.owner_of(place)
			elif r < 0.62:
				var bid: String = bids[g.randi_range(0, bids.size() - 1)]
				if g.randf() < 0.6:   # (mostly real buttons of a real seat)
					bid = "s%d.%s" % [g.randi_range(0, 5), ["play", "hit", "stand", "double", "k5", "pMIN"][g.randi_range(0, 5)]]
				op = ["enabled", pid, bid]
				res = t.button_enabled(pid, bid)
			elif r < 0.7:
				var kind: String = ["bet", "double", "split", ""][g.randi_range(0, 3)]
				op = ["legal", kind]
				res = [t.legal(kind), t.betting_open()]
			elif r < 0.82:
				var i := g.randi_range(0, 5)
				op = ["claim", i, pid]
				t._claim(i, pid)
			elif r < 0.92:
				var i := g.randi_range(0, 5)
				op = ["unclaim", i]
				t._unclaim(i)
			else:
				op = ["locked"]
				t._check_all_locked()
			ops.append({"op": op, "res": res, "claims": _pairs(t.claims), "hands": _hand_rows(t), "timer": t.timer})
		items.append({"id": "rules %d" % sess, "in": {"phase": t.phase, "timer": timer0, "claims": start_claims,
			"hands": start_hands, "ops": ops.map(func(x): return x.op)},
			"out": ops.map(func(x): return {"res": x.res, "claims": x.claims, "hands": x.hands, "timer": x.timer})})
		t.free()
	w.write_case("rules", SRC, items)


func _deal(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	for sess in 30:
		var t = BJ.new()
		var cas := FakeCasino.new()
		var game := FakeGame.new()
		t.casino = cas
		t.game = game
		var seed := 5000 + sess
		t._rng.seed = seed
		var pre_used: int = [0, 0, 100, 160, 200, 300][sess % 6]
		if sess % 6 != 0:
			t.shoe = Rules.new_shoe(t._rng)
			for k in pre_used:
				t.shoe.pop_back()
		var names := {}
		for pid in [11, 12, 13, 14, 15, 16, 17]:
			if g.randf() < 0.85:
				var p := FakePlayer.new()
				p.pname = ["Ann", "Bob", "Zoë", "", "Cy", "日本", "Earl"][pid - 11]
				p.peer_id = pid
				game.players_by_peer[pid] = p
				names[pid] = p.pname
		var ops: Array = []
		var pids := [11, 12, 13, 14, 15, 16, 17]
		for step in 30:
			var r := g.randf()
			var op: Array
			var pid: int = pids[g.randi_range(0, pids.size() - 1)]
			var res = null
			var open_seats: Array = []   # claimed seats without a hand (bets) / with a live hand (play)
			for i in t.claims:
				if (t.phase == "bets" and not t.hands.has(i)) or (t.phase == "play" and t.hands.has(i) and not t.hands[i].done):
					open_seats.append(i)
			if t.phase == "bets" and r < 0.3:
				var i := g.randi_range(0, 5)
				op = ["claim", i, pid]
				t._claim(i, pid)
			elif t.phase == "bets" and r < 0.7 and not open_seats.is_empty():
				var bp: int = t.claims[open_seats[g.randi_range(0, open_seats.size() - 1)]]
				var amt := g.randi_range(10, 250)
				op = ["bet", bp, amt]
				t.on_bet(bp, "bet", amt)
			elif t.phase == "bets" and r < 0.85:
				op = ["deal"]
				t._deal()
			elif t.phase == "play" and r < 0.45 and not open_seats.is_empty():
				var bp: int = t.claims[open_seats[g.randi_range(0, open_seats.size() - 1)]]
				var amt: int = int(t.hands[t._seat_of(bp)].bet)
				op = ["double", bp, amt]
				t.on_bet(bp, "double", amt)
			elif (t.phase == "play" and r < 0.8) or t.phase == "dealer":
				op = ["pay"]
				t._pay()
			elif t.phase == "show" and r < 0.6:
				op = ["reset"]   # (tick's "show" timeout: back to bets)
				t.phase = "bets"
				t.timer = -1.0
				t.hands.clear()
				t.dealer.clear()
			elif r < 0.93:
				op = ["gone", pid]
				res = t.on_gone(pid)
			else:
				op = ["state"]
			ops.append({"op": op, "res": res, "phase": t.phase, "timer": t.timer, "dealer": t.dealer.duplicate(), "hands": _hand_rows(t),
				"claims": _pairs(t.claims), "shoe": t.shoe.size(), "rng": t._rng.state, "st": t.st.duplicate(),
				"settles": cas.settles.duplicate(true), "anyone_live": t._anyone_live(), "state": t._state().duplicate(true)})
			cas.settles.clear()
		items.append({"id": "deal %d" % sess, "in": {"seed": seed, "fill": sess % 6 != 0, "pre_used": pre_used, "names": _pairs(names),
			"ops": ops.map(func(x): return x.op)}, "out": ops.map(func(x): x.erase("op"); return x)})
		t.free()
	w.write_case("deal", SRC, items)
