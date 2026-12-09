extends RefCounted
## Golden cases: the party ledger in scripts/net.gd:504-585 (C#: port/core/Economy/Economy.cs PartyLedger,
## tests: port/tests/Economy/PartyLedgerTests.cs). A fresh net.gd instance per scenario (never added to the tree,
## no wallets, so record_round's _pay_round does nothing).

const NetScript = preload("res://scripts/net.gd")
const SRC := "scripts/net.gd"

const NAMES := ["Smucko", "Barb", "Chet", "Dot", "Earl", "Fran", "Gus", "Hank", "Ida", "Zoë"]
const TITLES := ["MVP", "Own goal", "Butterfingers", "Sniper", "Road Kill", "Clutch", "Hat trick", "Last Place"]
const KINDS := ["win", "win", "fame", "fame", "fame", "shame", "shame", "pay:12", "pay:0", "other"]


static func _dump(n) -> Dictionary:
	var led := {}
	for nm in n.ledger:
		var e: Dictionary = n.ledger[nm]
		led[nm] = {"pts": e.pts, "wins": e.wins, "titles": e.titles, "titles_order": e.titles.keys(),
			"shame": e.shame, "shame_order": e.shame.keys()}
	return {"rounds_played": n.rounds_played, "ledger": led, "names": n.ledger.keys(), "played": n.played,
		"played_order": n.played.keys(), "standings": n.standings(), "standings_line": n.standings_line(),
		"board_text": n.board_text()}


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 5060
	var items: Array = []
	var n0 = NetScript.new()
	items.append({"id": "empty", "in": {"rounds": []}, "out": {"initial": _dump(n0), "after": []}})
	n0.free()
	for s in 300:
		var n = NetScript.new()
		var rounds: Array = []
		var after: Array = []
		var pool: int = g.randi_range(1, NAMES.size())
		var tpool: int = g.randi_range(1, TITLES.size())
		for r in g.randi_range(1, 8):
			var roster := {}
			for m in g.randi_range(1, 6):
				var pid := g.randi_range(1, 8)
				roster[pid] = NAMES[g.randi_range(0, pool - 1)]   # two peers may share a name
			var aw: Array = []
			for m in g.randi_range(0, 7):
				aw.append([g.randi_range(1, 9), TITLES[g.randi_range(0, tpool - 1)], KINDS[g.randi_range(0, KINDS.size() - 1)]])
			var players := {}
			var roster_list: Array = []
			for pid in roster:
				players[pid] = {"name": roster[pid]}
				roster_list.append([pid, roster[pid]])
			n.players = players
			n.record_round(aw)
			rounds.append({"roster": roster_list, "awarded": aw})
			after.append(_dump(n))
		items.append({"id": "ledger#%d" % s, "in": {"rounds": rounds}, "out": {"initial": null, "after": after}})
		n.free()
	w.write_case("rounds", SRC, items)
