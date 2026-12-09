extends RefCounted
## Golden cases: scripts/lobby/casino/chips.gd (C#: ChipsRules in port/core/Economy/Economy.cs,
## tests: port/tests/Economy/ChipsRulesTests.cs). Wallets are shaped like wallet.gd _from (every chips key present).

const Chips = preload("res://scripts/lobby/casino/chips.gd")
const SRC := "scripts/lobby/casino/chips.gd"

const WKEYS := ["chips", "chips_day", "pity_t", "chips_gift", "earned"]


func _wallet(g: RandomNumberGenerator) -> Dictionary:
	var chips_opts := [0, 5, 9, 10, 11, 100, 999, 1000, 1001, 1500, 2500, 10000, 123456]
	var w := {"coins": 150, "owned": [], "outfit": {}, "earned": 0, "name": "", "rev": 0, "chips": 0, "chips_day": "",
		"pity_t": 0, "chips_bought": 0, "chips_bought_day": "", "chips_cashed": 0, "chips_cashed_day": "", "chips_gift": 0}
	w.chips = chips_opts[g.randi_range(0, chips_opts.size() - 1)] if g.randf() < 0.5 else g.randi_range(0, 5000)
	w.chips_day = ["", "2026-12-01", "2026-12-02"][g.randi_range(0, 2)]
	w.pity_t = [0, 1000, 1764000000, 1764000500][g.randi_range(0, 3)]
	w.chips_gift = 0 if g.randf() < 0.4 else (g.randi_range(0, 3000) if g.randf() < 0.9 else -g.randi_range(1, 50))
	w.earned = 0 if g.randf() < 0.3 else g.randi_range(-5, 500)
	return w


func _dump(w: Dictionary) -> Dictionary:
	var d := {}
	for k in WKEYS:
		d[k] = w[k]
	return d


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 1414
	var items: Array

	# Wallet functions: a wallet, then a sequence of ops; results after each op and the wallet at the end.
	items = []
	for k in 500:
		var wl := _wallet(g)
		var start := _dump(wl)
		var ops: Array = []
		var got: Array = []
		for i in g.randi_range(1, 10):
			var held := 0 if g.randf() < 0.6 else g.randi_range(-100, 2000)
			match g.randi_range(0, 9):
				0:
					var day: String = ["2026-12-01", "2026-12-02", "2026-12-03"][g.randi_range(0, 2)]
					ops.append(["top_up", day, held])
					got.append(Chips.top_up(wl, day, held))
				1:
					var now: int = [0, 599, 600, 1600, 1764000599, 1764000600, 1764001200][g.randi_range(0, 6)]
					ops.append(["pity", now])
					got.append(Chips.pity(wl, now))
				2:
					ops.append(["gift_of", held])
					got.append(Chips.gift_of(wl, held))
				3:
					ops.append(["norm", held])
					Chips.norm(wl, held)
					got.append(wl.chips_gift)
				4:
					ops.append(["cashable"])
					got.append(Chips.cashable(wl))
				5:
					ops.append(["free_in"])
					got.append(Chips.free_in(wl))
				6:
					# take_free: chips already left the wallet (w.chips is down by amount)
					var amount := g.randi_range(0, int(wl.chips))
					wl.chips = int(wl.chips) - amount
					ops.append(["take_free", amount, held])
					got.append(Chips.take_free(wl, amount, held))
				7:
					var n := g.randi_range(0, 3000)
					var free := g.randi_range(-10, n + 50) if g.randf() < 0.7 else 0
					ops.append(["receive", n, free])
					Chips.receive(wl, n, free)
					got.append(wl.chips)
				8:
					ops.append(["board_stack"])
					got.append(Chips.board_stack(wl))
				9:
					var delta := g.randi_range(-int(wl.chips), 500)   # a bet lost / won elsewhere
					wl.chips = int(wl.chips) + delta
					ops.append(["add", delta])
					got.append(wl.chips)
		items.append({"id": "wallet#%d" % k, "in": {"wallet": start, "ops": ops}, "out": {"results": got, "wallet": _dump(wl)}})
	w.write_case("wallet_ops", SRC, items)

	# day_id: the real function with this machine's bias, and the same formula for other biases (the C# takes the
	# bias as a parameter; Godot read it from the system clock).
	items = []
	var sys_bias := int(Time.get_time_zone_from_system().get("bias", 0))
	var unixes: Array = [0.0, 1.0, 21599.0, 21600.0, 21600.9, 86399.0, 86400.0, 1764000000.0, 1764043199.0, 1764043200.0,
		1764043200.5, 1764064800.0, 1709208000.0, 1709251199.0, 951782400.0, 4102444800.0, 253402300799.0]
	for k in 120:
		unixes.append(float(g.randi_range(0, 2000000000)) + snappedf(g.randf(), 0.25))
	for u in unixes:
		items.append({"id": "day_id(%s) sys bias %d" % [u, sys_bias], "in": {"unix": u, "bias": sys_bias},
			"out": Chips.day_id(u)})
		for b in [-720, -480, -300, -60, 0, 60, 330, 345, 540, 720, 840]:
			if b == sys_bias:
				continue
			items.append({"id": "day_id(%s) bias %d" % [u, b], "in": {"unix": u, "bias": b},
				"out": Time.get_date_string_from_unix_time(int(u) + b * 60 - Chips.DAY_START_H * 3600)})
	w.write_case("day_id", SRC, items)

	# fmt
	items = []
	var ns: Array = [0, 1, -1, 9, 10, 99, 100, 999, 1000, -1000, 1001, 9999, 10000, 12345, -12345, 100000, 999999,
		1000000, -1000000, 1234567890, 9223372036854775807, -9223372036854775807]
	for k in 200:
		ns.append(g.randi_range(-2000000, 2000000) * (1 if k % 3 else 1000))
	for n in ns:
		items.append({"id": "fmt(%d)" % n, "in": {"n": n}, "out": Chips.fmt(n)})
	w.write_case("fmt", SRC, items)

	# The night board: row() ops (make / rename) and field sets, then night_payout and board_text.
	items = []
	var names := ["Ann", "Bob", "Cy", "Dee", "", "Smucko", "Zoë"]
	var fields := ["stack", "lost", "won", "best", "drinks", "played"]
	for k in 300:
		var night := {"night": "2026-12-02"}
		var ops: Array = []
		var nrows := g.randi_range(0, 12) if k > 5 else k
		for i in g.randi_range(0, nrows * 4):
			var key := "k%d" % g.randi_range(0, max(nrows - 1, 0))
			if g.randf() < 0.35 or not night.has("rows") or not night.rows.has(key):
				var pn: String = names[g.randi_range(0, names.size() - 1)]
				Chips.row(night, key, pn)
				ops.append(["row", key, pn])
			else:
				var f: String = fields[g.randi_range(0, fields.size() - 1)]
				var v = (g.randf() < 0.8) if f == "played" else ([0, 0, 5, 100, 1000][g.randi_range(0, 4)] if g.randf() < 0.4 else g.randi_range(0, 5000))
				night.rows[key][f] = v
				ops.append(["set", key, f, v])
		var rows_out: Array = []
		if night.has("rows"):
			for key in night.rows:
				var r: Dictionary = night.rows[key]
				rows_out.append([key, r.name, r.stack, r.lost, r.won, r.best, r.drinks, r.played])
		items.append({"id": "night#%d" % k, "in": {"ops": ops},
			"out": {"rows": rows_out, "payout": Chips.night_payout(night), "board_text": Chips.board_text(night)}})
	w.write_case("night", SRC, items)
