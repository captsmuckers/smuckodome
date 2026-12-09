extends RefCounted
## Golden cases: scripts/lobby/casino/cashier.gd rules (C#: port/core/Casino/CashierRules.cs,
## tests: port/tests/Casino/CashierRulesTests.cs).
##   consts: the tunables and options() rows with bid_of / chips_for of each.
##   chips_for: chips_for(kind, coins) for many kinds and amounts.
##   left_today: left_today / cashout_left_today on seeded wallet dictionaries (missing keys, other days).
##   cashable: cashable(chips) around the floor.

const Cashier = preload("res://scripts/lobby/casino/cashier.gd")
const SRC := "scripts/lobby/casino/cashier.gd"


func run(w) -> void:
	var rows: Array = []
	for o in Cashier.options():
		rows.append({"kind": o[0], "coins": o[1], "bid": Cashier.bid_of(o), "chips": Cashier.chips_for(str(o[0]), int(o[1]))})
	w.write_case("consts", SRC, [{"id": "consts", "in": {}, "out": {
		"rate": Cashier.RATE, "daily_cap": Cashier.DAILY_CAP, "amounts": Cashier.AMOUNTS,
		"cashout_rate": Cashier.CASHOUT_RATE, "cashout_daily_cap": Cashier.CASHOUT_DAILY_CAP,
		"cashout_floor": Cashier.CASHOUT_FLOOR, "cashout_amounts": Cashier.CASHOUT_AMOUNTS,
		"buy_gap": Cashier.BUY_GAP, "options": rows}}])

	var g := RandomNumberGenerator.new()
	g.seed = 3939
	var items: Array = []
	var kinds := ["buy", "out", "", "BUY", "sell"]
	var fixed := [0, 1, -1, 10, 25, 50, 100, 5, 2147483647, -7, 999]
	for k in 200:
		var kind: String = kinds[g.randi_range(0, kinds.size() - 1)]
		var coins: int = fixed[k] if k < fixed.size() else g.randi_range(-50, 5000)
		items.append({"id": "cf#%d %s %d" % [k, kind, coins], "in": {"kind": kind, "coins": coins},
			"out": Cashier.chips_for(kind, coins)})
	w.write_case("chips_for", SRC, items)

	items = []
	var days := ["2026-12-08", "2026-12-07", "", "x"]
	for k in 300:
		var wd := {}
		var day: String = days[g.randi_range(0, 1)]
		if g.randf() < 0.8:
			wd["chips_bought"] = g.randi_range(0, 700)
		if g.randf() < 0.8:
			wd["chips_bought_day"] = days[g.randi_range(0, 3)]
		if g.randf() < 0.8:
			wd["chips_cashed"] = g.randi_range(0, 150)
		if g.randf() < 0.8:
			wd["chips_cashed_day"] = days[g.randi_range(0, 3)]
		items.append({"id": "lt#%d" % k, "in": {"w": wd, "day": day},
			"out": {"left": Cashier.left_today(wd, day), "cashout_left": Cashier.cashout_left_today(wd, day)}})
	w.write_case("left_today", SRC, items)

	items = []
	for c in [-5000, -1, 0, 1, 999, 1000, 1001, 1020, 5000, 2147483647]:
		items.append({"id": "cash %d" % c, "in": {"chips": c}, "out": Cashier.cashable(c)})
	for k in 100:
		var c := g.randi_range(0, 4000)
		items.append({"id": "cash#%d" % k, "in": {"chips": c}, "out": Cashier.cashable(c)})
	w.write_case("cashable", SRC, items)
