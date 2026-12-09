extends RefCounted
## Golden cases: Core/Casino (C#: port/core/Casino, tests: port/tests/Casino).
##   store: scripts/lobby/casino/store.gd static state defaults (the process-wide casino state).
##   help_card: scripts/lobby/casino/help.gd card(tid) for every table id and unknown ids.
##   help_data: help.gd CASINO, FOOT, TABLES ids in source order.

const Store = preload("res://scripts/lobby/casino/store.gd")
const Help = preload("res://scripts/lobby/casino/help.gd")


func run(w) -> void:
	var items: Array = []
	items.append({"id": "store defaults", "in": {},
		"out": {"banned": Store.banned.size(), "keys": Store.keys.size(), "hot": Store.hot, "hot_until": Store.hot_until,
			"derby": Store.derby.size(), "night": Store.night.size(), "jackpot": Store.jackpot, "builds": Store.builds,
			"teardowns": Store.teardowns}})
	w.write_case("store", "scripts/lobby/casino/store.gd", items)

	items = []
	var ids: Array = Help.TABLES.keys()
	var tids: Array = ids.duplicate()
	tids.append_array(["", "casino", "nope", "ROULETTE", "roulette ", "casino:roulette", "pinballs"])
	for tid in tids:
		items.append({"id": "card(%s)" % JSON.stringify(tid), "in": {"tid": tid}, "out": Help.card(tid)})
	w.write_case("help_card", "scripts/lobby/casino/help.gd", items)

	items = [{"id": "data", "in": {}, "out": {"casino": Help.CASINO, "foot": Help.FOOT, "table_ids": ids}}]
	w.write_case("help_data", "scripts/lobby/casino/help.gd", items)
