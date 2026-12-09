extends RefCounted
## Golden cases: scripts/modes/lunch_items.gd, the pure part (tables, idx, total, chips, stat, count, has, price,
## bot_plan, bot_next, bot_step). buy / sell / use / tick drive the hero module and stay with the mode.
## C#: port/core/LunchWars/Items.cs, tests: port/tests/LunchWars/LunchItemsTests.cs.

const Items = preload("res://scripts/modes/lunch_items.gd")
const SRC := "scripts/modes/lunch_items.gd"


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 5150
	var items: Array

	var rows: Array = []
	for key in Items.ITEMS:
		var it: Dictionary = Items.ITEMS[key]
		var st: Array = []
		for s in it.stats:
			st.append([s, it.stats[s]])
		var row := {"key": key, "name": it.name, "fee": it.fee, "parts": it.parts, "stats": st,
			"c": [it.c.r, it.c.g, it.c.b, it.c.a], "stack": it.get("stack", 0), "active": it.get("active", null)}
		rows.append(row)
	var names: Array = []
	for s in Items.STAT_NAMES:
		names.append([s, Items.STAT_NAMES[s]])
	var builds: Array = []
	for h in Items.BOT_BUILDS:
		builds.append([h, Items.BOT_BUILDS[h]])
	items = [{"id": "tables", "in": {}, "out": {"SLOTS": Items.SLOTS, "SELL_BACK": Items.SELL_BACK, "BANDAID_MAX": Items.BANDAID_MAX,
		"items": rows, "ORDER": Items.ORDER, "SHOP_ROWS": Items.SHOP_ROWS, "STAT_NAMES": names, "BOT_BUILDS": builds,
		"BOT_BANDAIDS_UNTIL": Items.BOT_BANDAIDS_UNTIL}}]
	w.write_case("tables", SRC, items)

	# Per item: idx, total, chips.
	items = []
	for key in Items.ITEMS:
		items.append({"id": "item %s" % key, "in": {"key": key},
			"out": {"idx": Items.idx(key), "total": Items.total(key), "chips": Items.chips(key)}})
	for key in ["", "nope", "CANDY", "candy "]:
		items.append({"id": "idx(%s)" % key, "in": {"key": key}, "out": {"idx": Items.idx(key)}})
	w.write_case("items", SRC, items)

	# Kids with random slots: stat for every stat key (and unknown ones), count, has / price for every item.
	var keys: Array = Items.ITEMS.keys()
	var stat_keys: Array = Items.STAT_NAMES.keys()
	stat_keys.append_array(["", "nope", "fee"])
	var kids: Array = [_kid([]), _kid(["candy", "candy"]), _kid(["sneakers", "candy", "candy", "helmet", "helmet", "juice"]),
		_kid(["bat", "noodle", "squirt", "pads", "skates", "walkie"]), _kid(["bandaids"])]
	for k in 200:
		var picks: Array = []
		var nfill := g.randi_range(0, 6)
		for i in 6:
			picks.append(keys[g.randi_range(0, keys.size() - 1)] if i < nfill else "")
		var d := _kid(picks)
		for i in 6:
			if not d.items[i].is_empty():
				d.items[i].n = g.randi_range(1, 9)
				d.items[i].cd = snappedf(g.randf_range(0.0, 99.0), 0.25)
		# shuffle the empties in between
		for i in range(5, 0, -1):
			var j := g.randi_range(0, i)
			var tmp = d.items[i]
			d.items[i] = d.items[j]
			d.items[j] = tmp
		kids.append(d)
	items = []
	for k in kids.size():
		var d: Dictionary = kids[k]
		var stats := {}
		for s in stat_keys:
			stats[s] = Items.stat(d, s)
		var has := {}
		var price := {}
		for key in keys:
			has[key] = Items.has(d, key)
			price[key] = Items.price(d, key)
		items.append({"id": "kid#%d" % k, "in": {"items": d.items},
			"out": {"count": Items.count(d), "stat": stats, "has": has, "price": price}})
	w.write_case("slots", SRC, items)

	# Bot builds: plan per hero (and an unknown one) with and without fed; next and step on the kids above.
	items = []
	var heroes: Array = Items.BOT_BUILDS.keys()
	heroes.append_array(["", "zed"])
	for h in heroes:
		for fed in [false, true]:
			items.append({"id": "bot_plan(%s,%s)" % [h, fed], "in": {"hero": h, "fed": fed}, "out": Items.bot_plan(h, fed)})
	w.write_case("bot_plan", SRC, items)

	items = []
	# Build-ups: a kid that follows its own bot_step from empty, for every hero, fed or not, with growing money.
	for h in heroes:
		for fed in [false, true]:
			var d := _kid([])
			var wallet := 0.0
			for step in 40:
				wallet += [0.0, 25.0, 60.0, 130.0][step % 4]
				var st: Array = Items.bot_step(d, h, wallet, fed)
				items.append({"id": "build %s fed=%s step %d" % [h, fed, step], "in": {"items": d.items.duplicate(true), "hero": h, "wallet": wallet, "fed": fed},
					"out": {"step": st, "next": Items.bot_next(d, h, fed)}})
				if st.size() > 0 and st[0] == "buy":
					wallet -= float(Items.price(d, st[1])[0])
				elif st.size() > 0 and st[0] == "sell":
					wallet += 20.0
				_apply(d, st)
	for k in kids.size():
		for t in 3:
			var h: String = heroes[g.randi_range(0, heroes.size() - 1)]
			var fed := g.randf() < 0.4
			var wallet: float = [0.0, 25.0, 49.0, 50.0, 140.0, 1000.0, snappedf(g.randf_range(0.0, 600.0), 1.0)][g.randi_range(0, 6)]
			var d: Dictionary = kids[k]
			items.append({"id": "kid#%d %s fed=%s $%s" % [k, h, fed, wallet], "in": {"items": d.items, "hero": h, "wallet": wallet, "fed": fed},
				"out": {"step": Items.bot_step(d, h, wallet, fed), "next": Items.bot_next(d, h, fed)}})
	w.write_case("bot_step", SRC, items)


func _kid(picks: Array) -> Dictionary:
	var it: Array = []
	for i in 6:
		var k: String = picks[i] if i < picks.size() else ""
		it.append({} if k == "" else {"k": k, "n": int(Items.ITEMS[k].get("stack", 1)), "cd": 0.0})
	return {"items": it}


## A bot step applied the simple way (no money): enough to walk a build through its stages.
func _apply(d: Dictionary, st: Array) -> void:
	if st.is_empty():
		return
	if st[0] == "sell":
		d.items[st[1]] = {}
		return
	var key: String = st[1]
	var it: Dictionary = Items.ITEMS[key]
	if it.has("stack"):
		var j := Items.has(d, key)
		if j >= 0:
			d.items[j].n = int(d.items[j].n) + int(it.stack)
			return
	var used: Array = Items.price(d, key)[1]
	for i in used:
		d.items[i] = {}
	for i in Items.SLOTS:
		if (d.items[i] as Dictionary).is_empty():
			d.items[i] = {"k": key, "n": int(it.get("stack", 1)), "cd": 0.0}
			return
