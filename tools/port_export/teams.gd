extends RefCounted
## Golden cases: scripts/teams.gd (C#: port/core/Teams/TeamPlanner.cs, tests: port/tests/Teams/TeamPlannerTests.cs).
## plan() uses Array.shuffle() (the GLOBAL generator): every plan op seeds it with seed(n) first (n is in the op),
## and records one randi() drawn right after, which proves the number of draws matched.
## Teams.history is a static var: it is reset before every scenario (C#: a fresh TeamPlanner).

const Teams = preload("res://scripts/teams.gd")
const SRC := "scripts/teams.gd"

const NAMES := ["Ann", "Bob", "Cy", "Dee", "Ed", "Flo", "Gus", "Hal", "Ivy", "Jo", "Kat", "Lu", "Mo", "Ned",
	"Ola", "Pip", "Zoë", "émile", "日本", "🎲 dice", "a", "B", "bob", "Smucko"]


func _names(g: RandomNumberGenerator, n: int) -> Array:
	var pool := NAMES.duplicate()
	var out: Array = []
	for i in n:
		out.append(pool.pop_at(g.randi_range(0, pool.size() - 1)))
	return out


func _groups(g: RandomNumberGenerator, names: Array, n: int) -> Array:
	var gs: Array = []
	for k in n:
		gs.append([])
	for nm in names:
		gs[g.randi_range(0, n - 1)].append(nm)
	return gs


func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 1313
	var items: Array

	# pair_key
	items = []
	var keys := ["", "a", "b", "A", "Ann", "Anna", "ann", "Zoë", "Zoe", "émile", "日本", "🎲 dice", "x y", "Bob"]
	for a in keys:
		for b in keys:
			items.append({"id": "pair_key(%s,%s)" % [a, b], "in": {"a": a, "b": b}, "out": Teams.pair_key(a, b)})
	w.write_case("pair_key", SRC, items)

	# Scenarios: remember / remember_teams / penalty / plan / plan_peers on one history.
	items = []
	for sc in 220:
		Teams.history = []
		var ops: Array = []
		var got: Array = []
		var nops := g.randi_range(1, 14)
		for k in nops:
			var kind := g.randi_range(0, 9)
			if kind <= 2:
				var names := _names(g, g.randi_range(0, 10))
				var gs := _groups(g, names, g.randi_range(1, 3))
				Teams.remember(gs)
				ops.append(["remember", gs])
				got.append(Teams.history.size())
			elif kind == 3:
				var names := _names(g, g.randi_range(0, 10))
				var gs := _groups(g, names, g.randi_range(1, 3))
				ops.append(["penalty", gs])
				got.append(Teams.penalty(gs))
			elif kind <= 6:
				var names := _names(g, g.randi_range(0, 12) if sc > 4 else sc)
				var n := 2 if g.randf() < 0.8 else g.randi_range(1, 4)
				var s := g.randi_range(-5, 999999)
				seed(s)
				var plan := Teams.plan(names, n)
				var after := randi()
				ops.append(["plan", names, n, s])
				got.append({"plan": plan, "penalty": Teams.penalty(plan), "next_randi": after})
			elif kind <= 8:
				# remember_teams: {peer: team} (some peers not in the roster = made-up bots), roster {peer: {name}}
				var names := _names(g, g.randi_range(0, 10))
				var teams := {}
				var roster := {}
				for i in names.size():
					var pid := g.randi_range(1, 99999)
					teams[pid] = g.randi_range(0, 2) if g.randf() < 0.9 else -1
					if g.randf() < 0.85:
						roster[pid] = {"name": names[i]}
				if g.randf() < 0.2:
					roster[g.randi_range(100000, 200000)] = {"name": "ghost"}
				Teams.remember_teams(teams, roster)
				var rl: Array = []
				for pid in roster:
					rl.append([pid, roster[pid].name])
				ops.append(["remember_teams", _pairs(teams), rl])
				got.append(Teams.history.size())
			else:
				var names := _names(g, g.randi_range(0, 10))
				var roster := {}
				var rl: Array = []
				for nm in names:
					var pid := g.randi_range(1, 99999)
					roster[pid] = {"name": nm}
				if names.size() > 2 and g.randf() < 0.3:   # two peers with the same name: the later one wins
					var pid2 := g.randi_range(100000, 200000)
					roster[pid2] = {"name": names[0]}
				for pid in roster:
					rl.append([pid, roster[pid].name])
				var s := g.randi_range(0, 999999)
				seed(s)
				var pp := Teams.plan_peers(roster)
				var after := randi()
				ops.append(["plan_peers", rl, s])
				got.append({"plan": _pairs(pp), "next_randi": after})
		items.append({"id": "scenario#%d (%d ops)" % [sc, nops], "in": {"ops": ops}, "out": {"results": got}})
	w.write_case("scenarios", SRC, items)

	# spawn_order({peer: team}) and color_of(t, hat)
	items = []
	for k in 200:
		var plan := {}
		for i in g.randi_range(0, 12):
			plan[g.randi_range(1, 99999)] = g.randi_range(-2, 3)
		items.append({"id": "spawn_order#%d" % k, "in": {"plan": _pairs(plan)}, "out": Teams.spawn_order(plan)})
	w.write_case("spawn_order", SRC, items)

	items = []
	var hats := [Color(0, 0, 0, 0), Color(0.2, 0.4, 0.6, 0.0), Color(0.2, 0.4, 0.6, 0.5), Color(1, 0, 0, 1),
		Color(0.123, 0.456, 0.789, 0.01)]
	for t in [-1, 0, 1, 2, 5]:
		for h in hats:
			var c := Teams.color_of(t, h)
			items.append({"id": "color_of(%d,%s)" % [t, h], "in": {"t": t, "hat": [h.r, h.g, h.b, h.a]},
				"out": [c.r, c.g, c.b, c.a]})
	w.write_case("color_of", SRC, items)
