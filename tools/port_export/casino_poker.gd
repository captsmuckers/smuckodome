extends RefCounted
## Golden cases: the casino's back poker table, the hand engine with no engine nodes (P4-CAS-03 / 04 / 05). C#:
## port/core/Casino/PokerTable*.cs; tests: port/tests/Casino/Pk*Tests.cs.
## The REAL poker.gd instance runs off the scene tree (bcast / to_peer do nothing there; its `audit` list records
## them) with a fake casino, buttons and keypads. tick() is the real one minus its first loop (the reach check on the
## claimers' bodies, which is Unity's): a subclass overrides it with the cut source.
## Every item's state is the full table (_dump): places, this hand, claims, stage, timers, deck, board, result, stats,
## the RNG state, this table's escrow / free_held, the keypads' pending raise, plus what happened during the op:
## hole cards sent (_c_hole), casino.credit / casino.settle calls and keypad flashes.
##   flags:  _eligible / _live / _can_act / _count / _next_where / _pot_total / table_chips on sampled states.
##   query:  _split, seat_of_pid, _claim_of, options_for, owner_of, button_enabled on sampled states.
##   money:  _put / _post / _esc ops.
##   pay:    _pay(won) / _win_uncontested(i) / _showdown() on sampled hands (showdown: the board filled to 5 first).
##   street: _round_done, then _end_street() or _deal_street().
##   act:    act(i, kind, to) / _timeout() sequences from sampled betting states.
##   hand:   whole seeded sessions: seat, tick(dt), act, _leave.
##   state:  _state(), pack(_state()) and unpack(pack(_state())).

const PK = preload("res://scripts/lobby/casino/poker.gd")
const Cut = preload("res://tools/port_export/_cut.gd")
const SRC := "scripts/lobby/casino/poker.gd"

const CLAIM_LOOP := """	for i in claims.keys():
		var p = player_at(int(i))
		if p == null or not casino.is_inside(p) or p.global_position.distance_to(con_frame(int(i)).c) > Buttons.REACH + 0.5:
			_unclaim(int(i))
"""


class FakeCasino:
	var escrow := {}
	var free_held := {}
	var wallets: Array = []
	var nights := {}
	var credits: Array = []
	var settles: Array = []
	func wallet(pid: int) -> Dictionary:
		return {"chips": 1} if wallets.has(pid) else {}
	func held_on(tid: String, pid: int) -> int:
		return int(escrow.get(tid, {}).get(pid, 0))
	func settle(tid: String, pid: int, stake: int, pay: int, save_now := true) -> void:
		settles.append([tid, pid, stake, pay, save_now])
	func credit(pid: int, n: int, free := 0) -> bool:
		credits.append([pid, n, free])
		return true
	func night_row(pid: int) -> Dictionary:
		return nights.get(pid, {})


class FakeBtn:
	func mirror(_pid, _kp) -> void:
		pass


class FakeKp:
	var pend := {}
	var typing := {}
	var flashes: Array = []
	func flash(pid: int, text: String, _col := Color(1, 0.35, 0.3), _secs := 1.8) -> void:
		flashes.append([pid, text])
	func used(pid: int) -> void:
		typing.erase(pid)


var Sub: GDScript = null
const NAMES := ["Ann", "Bob", "Zoë", "", "Cy", "日本", "Earl", "Dot", "Moe"]
const PIDS := [11, 12, 13, 14, 15, 16, 17, 18, 19]


func _build() -> bool:
	var c = Cut.new()
	var src := FileAccess.get_file_as_string("res://scripts/lobby/casino/poker.gd")
	var tick := c.swap(c.need(Cut.func_src(src, "tick"), "poker.gd func tick"), CLAIM_LOOP, "", "poker.gd tick")
	Sub = c.build("casino_poker", ["extends \"res://scripts/lobby/casino/poker.gd\"", tick])
	return Sub != null


func _table(g: RandomNumberGenerator, seed_v: int):
	var t = Sub.new()
	t.casino = FakeCasino.new()
	t.btn = FakeBtn.new()
	t.kps = []
	for i in PK.SEATS:
		t.kps.append(FakeKp.new())
	t.audit = []
	t._rng.seed = seed_v
	for pid in PIDS:
		if g.randf() < 0.6:
			t.casino.wallets.append(pid)
		if g.randf() < 0.4:
			t.casino.nights[pid] = {"won": g.randi_range(0, 500), "lost": g.randi_range(0, 500), "best": g.randi_range(0, 300)}
	return t


## Seat pid at place i with a stack (as on_bet does after casino.try_bet; written by the test, not a card).
static func _seat(t, i: int, pid: int, stack: int, free: int) -> void:
	t.occ[i] = {"pid": pid, "name": NAMES[PIDS.find(pid)], "stack": stack, "buy": stack, "out": false, "to": 0, "new": t._in_hand(),
		"free": free}
	t.claims[i] = pid
	t._esc(i)
	if t.stage == "wait":
		t._maybe_start()


static func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out


## The whole table (in and out), then the op's side effects (cleared).
static func _dump(t) -> Dictionary:
	var occ: Array = []
	for o in t.occ:
		occ.append([] if o.is_empty() else [o.pid, o.name, o.stack, o.buy, o.out, o.to, o.new, int(o.get("free", 0))])
	var hs: Array = []
	for h in t.hs:
		hs.append([h.pid, h.live, h.fold, h.allin, h.acted, h.lock, h.bet, h.tot, h.cards.duplicate(), h.last, h.shown, int(h.get("ftot", 0)),
			bool(h.get("away", false))])
	var pend: Array = []
	for kp in t.kps:
		pend.append([_pairs(kp.pend), kp.typing.keys()])
	var holes: Array = []
	for a in t.audit:
		if a[1] == "_c_hole":
			holes.append([a[0], a[2][0], a[2][1], a[2][2]])
	var flashes: Array = []
	for i in t.kps.size():
		for f in t.kps[i].flashes:
			flashes.append([i, f[0], f[1]])
		t.kps[i].flashes = []
	var st: Dictionary = t.st
	var d := {"occ": occ, "hs": hs, "claims": _pairs(t.claims), "stage": t.stage, "stage_t": t.stage_t, "dealer": t.dealer, "actor": t.actor,
		"act_t": t.act_t, "cur_bet": t.cur_bet, "min_raise": t.min_raise, "board": t.board.duplicate(), "deck": t.deck.duplicate(),
		"hand_no": t.hand_no, "order": t.order.duplicate(), "result": t.result.duplicate(true),
		"st": [st.hands, st.showdowns, st.side_pots, st.timeouts, st.buyins, st.cashouts, int(st.get("away_paid", 0))],
		"rng": t._rng.state, "escrow": _pairs(t.casino.escrow.get("poker", {})), "free_held": _pairs(t.casino.free_held.get("poker", {})),
		"pend": pend, "holes": holes, "credits": t.casino.credits.duplicate(true), "settles": t.casino.settles.duplicate(true),
		"flashes": flashes}
	t.audit.clear()
	t.casino.credits = []
	t.casino.settles = []
	return d


## The input form: the dump plus the fake casino's wallets and night rows (the logs are empty going in).
static func _state_in(t) -> Dictionary:
	var d: Dictionary = _dump(t)
	d.erase("holes")
	d.erase("credits")
	d.erase("settles")
	d.erase("flashes")
	var nights: Array = []
	for pid in t.casino.nights:
		var r: Dictionary = t.casino.nights[pid]
		nights.append([pid, r.won, r.lost, r.best])
	d["wallets"] = t.casino.wallets.duplicate()
	d["nights"] = nights
	return d


## The night rows after an op (_leave writes them).
static func _nights(t) -> Array:
	var out: Array = []
	for pid in t.casino.nights:
		var r: Dictionary = t.casino.nights[pid]
		out.append([pid, r.won, r.lost, r.best])
	return out


## One random step of play (also used to reach sampled states). Returns the op.
func _step(g: RandomNumberGenerator, t) -> Array:
	var r := g.randf()
	if t.stage == "bet" and t.actor >= 0 and r < 0.6:
		var i: int = t.actor
		var kind: String = ["fold", "check", "call", "call", "raise", "raise", "allin", "check"][g.randi_range(0, 7)]
		var op: Dictionary = t.options_for(i)
		var to := 0
		if kind == "raise":
			to = [int(op.min), int(op.max), g.randi_range(int(op.min), maxi(int(op.min), int(op.max))), g.randi_range(0, 60)][g.randi_range(0, 3)]
		if g.randf() < 0.05:
			i = g.randi_range(-1, 6) % 6
		t.act(i, kind, to)
		return ["act", i, kind, to]
	if r < 0.88:
		var dt: float = [0.3, 1.0, 1.5, 3.0, 6.0, 21.0][g.randi_range(0, 5)]
		t.tick(dt)
		return ["tick", dt]
	if r < 0.94:
		var i := g.randi_range(0, 5)
		var free_pids: Array = PIDS.filter(func(p): return t.seat_of_pid(p) < 0 and t._claim_of(p) < 0)
		if t.occ[i].is_empty() and not t.claims.has(i) and not free_pids.is_empty():
			var pid: int = free_pids[g.randi_range(0, free_pids.size() - 1)]
			var stack := g.randi_range(200, 2000)
			var free: int = [0, 0, g.randi_range(0, stack)][g.randi_range(0, 2)]
			_seat(t, i, pid, stack, free)
			return ["seat", i, pid, stack, free]
		t.tick(0.5)
		return ["tick", 0.5]
	var i := g.randi_range(0, 5)
	t._leave(i)
	t.claims.erase(i)
	return ["leave", i]


## A fresh seeded table with 2-6 players seated and n random steps played.
func _sample(g: RandomNumberGenerator, n: int):
	var t = _table(g, g.randi_range(1, 1 << 30))
	var places: Array = [0, 1, 2, 3, 4, 5]
	var who: Array = PIDS.duplicate()
	for k in g.randi_range(2, 6):
		var i: int = places.pop_at(g.randi_range(0, places.size() - 1))
		var pid: int = who.pop_at(g.randi_range(0, who.size() - 1))
		var stack: int = [g.randi_range(200, 2000), g.randi_range(10, 80), 2000][g.randi_range(0, 2)]
		_seat(t, i, pid, stack, [0, 0, g.randi_range(0, stack)][g.randi_range(0, 2)])
	for s in n:
		_step(g, t)
	_dump(t)   # (clears the logs)
	return t


func run(w) -> void:
	if not _build():
		return
	var g := RandomNumberGenerator.new()
	g.seed = 3131
	_flags_query(w, g)
	_money(w, g)
	_pay(w, g)
	_street(w, g)
	_act(w, g)
	_hand(w, g)
	_state(w, g)


func _flags_query(w, g: RandomNumberGenerator) -> void:
	var flags: Array = []
	var query: Array = []
	var bids := ["s0.buyin", "s1.cashout", "s2.fold", "s3.check", "s4.call", "s5.raise", "s0.allin", "s1.xhalf", "s2.xpot", "s3.xmin",
		"s4.k5", "s6.fold", "s-1.call", "s.call", "x1.call", "s01.raise", "s4.", "s+1.fold", "s2.call.x"]
	for n in 150:
		var t = _sample(g, g.randi_range(0, 40))
		var fl: Array = []
		for i in PK.SEATS:
			fl.append([t._eligible(i), t._live(i), t._can_act(i)])
		var nxt: Array = []
		for from in range(-1, 7):
			nxt.append([t._next_where(from, t._live), t._next_where(from, t._can_act), t._next_where(from, t._eligible)])
		flags.append({"id": "flags %d" % n, "in": _state_in(t), "out": {"per": fl, "count": [t._count(t._eligible), t._count(t._live),
			t._count(t._can_act)], "next": nxt, "pot": t._pot_total(), "chips": t.table_chips()}})
		var q := {}
		q["split"] = bids.map(func(b): return PK._split(b))
		var pids: Array = [0, 99] + PIDS
		q["seat_of"] = pids.map(func(p): return t.seat_of_pid(p))
		q["claim_of"] = pids.map(func(p): return t._claim_of(p))
		var ops: Array = []
		for i in PK.SEATS:
			var o: Dictionary = t.options_for(i)
			ops.append([o.call, o.min, o.max, o.raise])
		q["options"] = ops
		q["owner"] = ["s0", "s1", "s2", "s3", "s4", "s5", "s6", "s-1", "x", ""].map(func(p): return t.owner_of(p))
		var en: Array = []
		var asked: Array = []
		for k in 30:
			var pid: int = pids[g.randi_range(0, pids.size() - 1)]
			var bid: String = bids[g.randi_range(0, bids.size() - 1)]
			if g.randf() < 0.7:
				bid = "s%d.%s" % [g.randi_range(0, 5), ["buyin", "cashout", "fold", "check", "call", "raise", "allin", "xhalf", "xpot", "xmin", "k3"][g.randi_range(0, 10)]]
			asked.append([pid, bid])
			en.append(t.button_enabled(pid, bid))
		q["enabled"] = en
		var inp: Dictionary = _state_in(t)
		inp["bids"] = bids
		inp["asked"] = asked
		query.append({"id": "query %d" % n, "in": inp, "out": q})
		t.free()
	w.write_case("flags", SRC, flags)
	w.write_case("query", SRC, query)


func _money(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	for n in 120:
		var t = _sample(g, g.randi_range(0, 30))
		var inp: Dictionary = _state_in(t)
		var ops: Array = []
		var outs: Array = []
		for k in 6:
			var i := g.randi_range(0, 5)
			if t.occ[i].is_empty():
				ops.append(["esc", i])
				t._esc(i)
			else:
				var r := g.randf()
				var amt: int = [g.randi_range(0, 100), g.randi_range(0, int(t.occ[i].stack) + 50), int(t.occ[i].stack), -5][g.randi_range(0, 3)]
				if r < 0.5:
					ops.append(["put", i, amt])
					t._put(i, amt)
				elif r < 0.85:
					var tag: String = ["SB", "BB"][g.randi_range(0, 1)]
					ops.append(["post", i, amt, tag])
					t._post(i, amt, tag)
				else:
					t.occ[i].stack = g.randi_range(0, 3) * 50   # (a stack set from outside, as _pay does)
					ops.append(["stack", i, int(t.occ[i].stack)])
					t._esc(i)
			outs.append(_dump(t))
		inp["ops"] = ops
		items.append({"id": "money %d" % n, "in": inp, "out": outs})
		t.free()
	w.write_case("money", SRC, items)


## A state in a hand (bet / deal / runout), or null after a few tries.
func _in_hand_state(g: RandomNumberGenerator):
	for tries in 20:
		var t = _sample(g, g.randi_range(1, 40))
		if t._in_hand():
			return t
		t.free()
	return null


func _pay(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	var n := 0
	while items.size() < 150:
		var t = _in_hand_state(g)
		if t == null:
			continue
		n += 1
		var r := g.randf()
		var op: Array
		if r < 0.45:
			while t.board.size() < 5:
				t.board.append(t.deck.pop_back())
			op = ["showdown"]
		elif r < 0.7:
			var live: Array = []
			for i in PK.SEATS:
				if t._live(i):
					live.append(i)
			op = ["uncontested", live[g.randi_range(0, live.size() - 1)] if not live.is_empty() else 0]
		else:
			var won: Array = []
			var pot: int = t._pot_total()
			for k in g.randi_range(1, 3):
				var i := g.randi_range(0, 5)
				if t.hs[i].live:
					var amt := g.randi_range(0, pot)
					pot -= amt
					won.append([i, amt])
			op = ["pay", won]
		# a player who walked off all in (h.away), or whose place someone else took, gets paid by casino.credit
		if g.randf() < 0.2:
			for i in PK.SEATS:
				if t.hs[i].live and bool(t.hs[i].allin) and not t.occ[i].is_empty():
					t.occ[i] = {}
					t.hs[i]["away"] = true
					break
		var inp: Dictionary = _state_in(t)
		inp["op"] = op
		match op[0]:
			"showdown":
				t._showdown()
			"uncontested":
				t._win_uncontested(op[1])
			_:
				var d := {}
				for e in op[1]:
					d[e[0]] = e[1]
				t._pay(d)
		items.append({"id": "pay %d" % n, "in": inp, "out": _dump(t)})
		t.free()
	w.write_case("pay", SRC, items)


func _street(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	var n := 0
	while items.size() < 150:
		var t = _in_hand_state(g)
		if t == null:
			continue
		n += 1
		var inp: Dictionary = _state_in(t)
		var done: bool = t._round_done()
		var op: String = ["end_street", "deal_street", "deal_one", "set_actor"][g.randi_range(0, 3)]
		var arg := -1
		match op:
			"end_street":
				t._end_street()
			"deal_street":
				if t.board.size() >= 5:
					op = "end_street"
					t._end_street()
				else:
					t._deal_street()
			"deal_one":
				if t.board.size() >= 5:
					op = "end_street"
					t._end_street()
				else:
					t._deal_one_street()
			_:
				var who: Array = []
				for i in PK.SEATS:
					if t._live(i):
						who.append(i)
				arg = who[g.randi_range(0, who.size() - 1)] if not who.is_empty() else -1
				if arg < 0:
					op = "end_street"
					t._end_street()
				else:
					t._set_actor(arg)
		inp["op"] = [op, arg]
		var out: Dictionary = _dump(t)
		out["round_done"] = done
		items.append({"id": "street %d" % n, "in": inp, "out": out})
		t.free()
	w.write_case("street", SRC, items)


func _act(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	var n := 0
	while items.size() < 150:
		var t = _in_hand_state(g)
		if t == null:
			continue
		n += 1
		var inp: Dictionary = _state_in(t)
		var ops: Array = []
		var outs: Array = []
		for k in 8:
			if t.stage != "bet":
				break
			var r := g.randf()
			var res = null
			var op: Array
			if r < 0.15:
				op = ["timeout"]
				t._timeout()
			elif r < 0.25:
				op = ["advance", g.randi_range(0, 5)]
				t._advance(op[1])
			else:
				var i: int = t.actor if g.randf() < 0.9 else g.randi_range(-1, 5)
				var kind: String = ["fold", "check", "call", "raise", "allin", "bet", "raise"][g.randi_range(0, 6)]
				var to := 0
				if i >= 0:
					var o: Dictionary = t.options_for(i)
					to = [int(o.min), int(o.max), g.randi_range(0, int(o.max) + 40), int(t.cur_bet)][g.randi_range(0, 3)]
				op = ["act", i, kind, to]
				res = t.act(i, kind, to)
			ops.append(op)
			var out: Dictionary = _dump(t)
			out["res"] = res
			outs.append(out)
		inp["ops"] = ops
		items.append({"id": "act %d" % n, "in": inp, "out": outs})
		t.free()
	w.write_case("act", SRC, items)


func _hand(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	for n in 30:
		var t = _table(g, g.randi_range(1, 1 << 30))
		var inp: Dictionary = _state_in(t)
		var ops: Array = []
		var outs: Array = []
		for k in g.randi_range(2, 5):
			var i := k
			var pid: int = PIDS[k]
			var stack: int = [g.randi_range(200, 2000), g.randi_range(20, 80)][g.randi_range(0, 1)]
			var free: int = [0, g.randi_range(0, stack)][g.randi_range(0, 1)]
			ops.append(["seat", i, pid, stack, free])
			_seat(t, i, pid, stack, free)
			var out: Dictionary = _dump(t)
			out["nights"] = _nights(t)
			outs.append(out)
		for s in 60:
			ops.append(_step(g, t))
			var out: Dictionary = _dump(t)
			out["nights"] = _nights(t)
			outs.append(out)
		inp["ops"] = ops
		items.append({"id": "hand %d" % n, "in": inp, "out": outs})
		t.free()
	w.write_case("hand", SRC, items)


func _state(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	for n in 150:
		var t = _sample(g, g.randi_range(0, 50))
		if n % 10 == 3:
			t.result = {}
		var s: Dictionary = t._state()
		var p: Array = PK.pack(s)
		var pj: Array = [p[0], p[1], p[2], p[3], p[4], Array(p[5]), Array(p[6]), Array(p[7]), Array(p[8]), Array(p[9]), p[10], []]
		if not (p[11] as Array).is_empty():
			pj[11] = [p[11][0], Array(p[11][1])]
		items.append({"id": "state %d" % n, "in": _state_in(t), "out": {"state": s, "pack": pj, "unpack": PK.unpack(p)}})
		t.free()
	w.write_case("state", SRC, items)
