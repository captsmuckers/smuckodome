extends RefCounted
## Golden cases: scripts/lobby/casino/bar.gd rules (C#: port/core/Casino/BarRules.cs,
## tests: port/tests/Casino/BarRulesTests.cs). Card L1-39 bar (EARL'S).
##   consts:  DRINKS (id, name, price, buzz, sober, over, flags), LEVELS, SCRATCH_SYMS/PAY/WEIGHTS, the timers.
##   buzz:    level_for over the buzz range; add_buzz (clamp, asleep); voice_fx per level and flag.
##   ids:     drink_of(bid).
##   scratch: scratch_rtp, _win_chance, _pick_win and scratch_sim with seeded _rng (+ state); a whole scratcher
##            card from _spawn_card (the symbols, rng state) and its scratch-off text and pay (_scratch).
##   order:   order(pid, i, shout) decisions on random states (cut off, cheats, queued, chips) with a fake casino:
##            the result, the queue, the tab and the chips spent; buy_round's price.
## Instance methods run on Bar.new() off the scene tree with fakes (bcast/sfx do nothing off-tree).

const Bar = preload("res://scripts/lobby/casino/bar.gd")
const SRC := "scripts/lobby/casino/bar.gd"


class FakeLed:
	extends RefCounted
	func flash(_pid, _t = "", _c = Color.WHITE, _s = 0.0) -> void:
		pass


class FakeProp:
	extends RefCounted
	var eid := 0
	var linear_velocity := Vector3.ZERO


class FakeCasino:
	extends RefCounted
	var chips := {}
	var spent: Array = []
	var next_eid := 100
	var night := {}
	func spend(pid, n) -> bool:
		if int(chips.get(pid, 0)) < n:
			return false
		chips[pid] = int(chips[pid]) - n
		spent.append([pid, n])
		return true
	func night_row(pid) -> Dictionary:
		return night.get(pid, {})
	func spawn_prop(_from, _data):
		var e := FakeProp.new()
		next_eid += 1
		e.eid = next_eid
		return e


func _table():
	var t = Bar.new()
	t.casino = FakeCasino.new()
	t.leds = [FakeLed.new()]
	return t


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 4242
	var items: Array

	var drinks: Array = []
	for d in Bar.DRINKS:
		drinks.append([d.id, d.name, int(d.price), float(d.get("buzz", 0)), float(d.get("sober", 0.0)), float(d.get("over", 0.0)),
			bool(d.get("card", false)), bool(d.get("cure", false))])
	var weights: Array = []
	for k in Bar.SCRATCH_WEIGHTS:
		weights.append([k, Bar.SCRATCH_WEIGHTS[k], Bar.SCRATCH_PAY[k]])
	items = [{"id": "consts", "in": {}, "out": {"drinks": drinks, "levels": Bar.LEVELS, "decay": Bar.DECAY, "scratch": Bar.SCRATCH,
		"sips": Bar.SIPS, "nap": Bar.NAP, "wake_at": Bar.WAKE_AT, "cut_off": Bar.CUT_OFF, "toast_chips": Bar.TOAST_CHIPS,
		"syms": Bar.SCRATCH_SYMS, "weights": weights}}]
	w.write_case("consts", SRC, items)

	items = []
	var t = _table()
	var bs: Array = [-5.0, 0.0, 19.999, 20.0, 44.9, 45.0, 69.99, 70.0, 89.99, 90.0, 100.0, 150.0]
	for k in 40:
		bs.append(g.randf_range(0.0, 100.0))
	for b in bs:
		items.append({"id": "level_for %s" % str(b), "in": {"b": b}, "out": {"level": Bar.level_for(b)}})
	for k in 80:
		var b0 := snappedf(g.randf_range(0.0, 100.0), 0.5) if k % 4 else 0.0
		var n := g.randf_range(-40.0, 60.0)
		var sleeping := k % 7 == 3
		var jit := k % 5 == 2
		t.buzz = {} if k % 4 == 0 else {7: b0}
		t.asleep = {7: 5.0} if sleeping else {}
		t.jitters = {7: 3.0} if jit else {}
		var before: String = t.voice_fx(7)
		var lv0: int = t.level_of(7)
		t.add_buzz(7, n)
		items.append({"id": "add_buzz#%d" % k, "in": {"has": k % 4 != 0, "b0": b0, "n": n, "asleep": sleeping, "jitters": jit},
			"out": {"voice": before, "level": lv0, "buzz": t.buzz_of(7), "level_after": t.level_of(7), "voice_after": t.voice_fx(7)}})
	w.write_case("buzz", SRC, items)

	items = []
	for bid in ["d0", "d3", "d10", "d11", "d-1", "k0.r4", "k0.r", "k0.rx", "k1.r2", "bell", "", "dx", "d07", "k0.r10"]:
		items.append({"id": "drink_of %s" % JSON.stringify(bid), "in": {"bid": bid}, "out": {"drink": Bar.drink_of(bid)}})
	w.write_case("ids", SRC, items)

	items = []
	items.append({"id": "rtp", "in": {}, "out": {"scratch_rtp": Bar.scratch_rtp(), "win_chance": t._win_chance()}})
	for k in 40:
		var s: int = g.randi_range(-1000, 100000000)
		t._rng.seed = s
		var picks: Array = []
		for m in 50:
			picks.append(t._pick_win())
		var sims: Array = []
		for m in 100:
			sims.append(t.scratch_sim())
		items.append({"id": "sim#%d" % k, "in": {"seed": s}, "out": {"picks": picks, "sims": sims, "state": t._rng.state}})
	for k in 150:
		var s: int = g.randi_range(1, 100000000)
		t._rng.seed = s
		t.cards = {}
		t.mugs = {}
		t._spawn_card(3, Vector3.ZERO, 1.0, 1.0)
		var eid: int = t.cards.keys()[0]
		var c: Dictionary = t.cards[eid]
		var syms: Array = c.syms.duplicate()
		var texts: Array = []
		var pays: Array = []
		for shown in [1, 2, 3]:
			var txt := ""
			for i in 3:
				txt += (str(syms[i]) if i < shown else "?") + ("  " if i < 2 else "")
			texts.append(txt)
		var win := 0
		if syms[0] == syms[1] and syms[1] == syms[2]:
			win = int(c.price) * int(Bar.SCRATCH_PAY[syms[0]])
		items.append({"id": "card#%d" % k, "in": {"seed": s}, "out": {"syms": syms, "price": c.price, "win": win, "texts": texts,
			"state": t._rng.state}})
	w.write_case("scratch", SRC, items)

	items = []
	for k in 200:
		t.free()
		t = _table()
		var pid := g.randi_range(1, 3)
		var i: int = g.randi_range(-1, Bar.DRINKS.size())
		var shout := g.randf() < 0.3
		var chips := g.randi_range(0, 60)
		var cutoff := g.randf() < 0.2
		var cheat := g.randf() < 0.2
		var q: Array = []
		for m in g.randi_range(0, 3):
			q.append([g.randi_range(1, 4), g.randi_range(0, 10)])
		var tab0 := g.randi_range(0, 3) * 10
		t.casino.chips = {pid: chips}
		if cutoff:
			t.cut = {pid: 30.0}
		if cheat:
			t.cheats = {pid: true}
		t._queue = q.duplicate(true)
		if tab0 > 0:
			t.tab = {pid: tab0}
		var row := {"drinks": 2}
		t.casino.night = {pid: row} if k % 2 == 0 else {}
		var r: String = t.order(pid, i, shout)
		items.append({"id": "order#%d" % k, "in": {"pid": pid, "i": i, "shout": shout, "chips": chips, "cut": cutoff, "cheat": cheat,
			"queue": q, "tab": tab0, "night": k % 2 == 0},
			"out": {"r": r, "queue": t._queue, "tab": int(t.tab.get(pid, 0)), "spent": t.casino.spent, "night_drinks": int(row.drinks)}})
	for n in [0, 1, 2, 5, 12]:
		items.append({"id": "round of %d" % n, "in": {"at": n}, "out": {"price": 10 * n}})
	t.free()
	w.write_case("order", SRC, items)
