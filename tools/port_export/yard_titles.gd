extends RefCounted
## Golden cases: the yard's champion crown and dunce cap, scripts/lobby/titles.gd:28-57 pick (C#:
## port/core/Yard/Titles.cs, tests: port/tests/Yard/TitlesTests.cs). titles.gd extends part.gd (a Node with RPCs),
## so the real `pick` is cut out (tools/port_export/_cut.gd) into a script of its own.
## Ledger rows are {"pts", "wins", "shame": {title: n}} per NAME, sometimes missing keys; names can be missing,
## shared by two peers or non-ASCII (the loser's last tie-break compares names).

const Cut = preload("res://tools/port_export/_cut.gd")
const SRC := "scripts/lobby/titles.gd"

const NAMES := ["Ann", "Bob", "bob", "Cy", "Dee", "Zoë", "émile", "日本", "a", "B", "", "ｚ", "🎲 dice"]   # (ｚ U+FF5A vs 🎲: code point order differs from UTF-16)

var S = null


func _build() -> bool:
	var c = Cut.new()
	S = c.build("yard_titles", ["extends RefCounted", c.cut("res://scripts/lobby/titles.gd", {"funcs": ["pick"]})])
	return S != null


func run(w) -> void:
	if not _build():
		return
	var g := RandomNumberGenerator.new()
	g.seed = 2828
	var items: Array = []
	for k in 400:
		var n := g.randi_range(0, 8)
		var pids: Array = []
		var names := {}
		for i in n:
			var pid := g.randi_range(1, 12) if g.randf() < 0.3 else i + 1
			if pids.has(pid):
				continue
			pids.append(pid)
			if g.randf() < 0.92:
				names[pid] = NAMES[g.randi_range(0, NAMES.size() - 1)]
		var ledger := {}
		var played := {}
		for nm in NAMES:
			if g.randf() < 0.75:
				var row := {}
				if g.randf() < 0.9:
					row["pts"] = g.randi_range(0, 4) if k % 3 == 0 else g.randi_range(0, 30)
				if g.randf() < 0.8:
					row["wins"] = g.randi_range(0, 3)
				if g.randf() < 0.6:
					var sh := {}
					for t in g.randi_range(0, 3):
						sh["shame_%d" % t] = g.randi_range(0, 3)
					row["shame"] = sh
				ledger[nm] = row
			if g.randf() < 0.8:
				played[nm] = g.randi_range(0, 5)
		items.append({"id": "pick_%d" % k, "in": {"pids": pids, "names": _pairs(names), "ledger": ledger, "played": played},
			"out": S.pick(pids, names, ledger, played)})
	w.write_case("pick", SRC, items)


static func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out
