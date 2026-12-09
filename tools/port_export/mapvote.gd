extends RefCounted
## Golden cases: scripts/map_vote.gd (C#: port/core/Settings/MapVote.cs, tests: port/tests/Settings/MapVoteTests.cs).
## Sessions call seed(s) first: winner()'s RANDOM uses the global pick_random (C#: a GodotGlobalRandom with
## Seed(s)); nothing else draws.

const MapVote = preload("res://scripts/map_vote.gd")
const Settings = preload("res://tools/port_export/settings.gd")
const SRC := "scripts/map_vote.gd"
const MODES := ["paintball", "kart", "tug", "nosuch"]
const IDS := ["backyard", "culdesac", "park", "site", "mall", "cup_picnic", "cup_thunder", "cup_inferno", "court", "space",
	"random", "nope", ""]


static func _keyed(d: Dictionary) -> Dictionary:
	return {"keys": d.keys(), "values": d.duplicate(true)}


func run(w) -> void:
	var items: Array = []
	for m in MODES:
		for n in range(-1, 19):
			var ok := {}
			for c in MapVote.default_choices(m):
				ok[str(c.id)] = MapVote.default_ok(m, str(c.id), n)
			for id in ["nope", "random", ""]:
				ok[id] = MapVote.default_ok(m, id, n)
			items.append({"id": "%s n=%d" % [m, n], "in": {"mode": m, "players": n},
				"out": {"choices_for": Settings.norm_cards(MapVote.choices_for(m, n)), "default_ok": ok, "has_maps": MapVote.has_maps(m),
					"default_choices": Settings.norm_cards(MapVote.default_choices(m))}})
	w.write_case("statics", SRC, items)

	var g := RandomNumberGenerator.new()
	g.seed = 7331
	items = []
	for k in 110:
		var s := 1000 + k * 37
		seed(s)
		var mv = MapVote.new()
		var mode: String = ["paintball", "kart", "paintball", "kart", "tug"][k % 5]
		var ops: Array = []
		var out: Array = []
		var players := g.randi_range(0, 17)
		var begin := ["begin", mode, players]
		mv.begin(mode, players)
		ops.append(begin)
		out.append({"r": null, "s": _state(mv)})
		for j in 22:
			var op: Array
			var r = null
			var voters: Array = []
			for pid in range(1, 7):
				if g.randf() < 0.7:
					voters.append(pid)
			var cur: String = IDS[g.randi_range(0, IDS.size() - 1)] if g.randf() < 0.8 else "rotation"
			match g.randi_range(0, 11):
				0, 1, 2:
					var what := "map:" + str(IDS[g.randi_range(0, IDS.size() - 1)])
					op = ["ask", g.randi_range(1, 6), what, g.randf() < 0.5, cur]
				3, 4:
					var what: String = ["map_step:+1", "map_step:-1", "map_step:1", "map_step:2", "map_step:-3", "map_step:0"][g.randi_range(0, 5)]
					op = ["ask", g.randi_range(1, 6), what, false, cur]
				5:
					op = ["ask", g.randi_range(1, 6), ["map_lock", "map_lock", "other"][g.randi_range(0, 2)], g.randf() < 0.7, cur]
				6:
					op = ["refit", g.randi_range(0, 17) if g.randf() < 0.8 else mv.n_fit]
				7:
					op = ["leader", voters, cur]
				8:
					op = ["tally", voters]
				9:
					op = ["winner", voters, cur]
				10:
					op = ["hud", voters, cur]
				11:
					op = [["steps", "active", "ok"][g.randi_range(0, 2)], IDS[g.randi_range(0, IDS.size() - 1)]]
			match op[0]:
				"ask":
					mv.ask(op[1], op[2], op[3], op[4])
				"refit":
					mv.refit(op[1])
				"leader":
					r = mv.leader(op[1], op[2])
				"tally":
					r = _keyed(mv.tally(op[1]))
				"winner":
					r = mv.winner(op[1], op[2])
				"hud":
					var h: Dictionary = mv.hud(op[1], op[2])
					r = {"c": Settings.norm_cards(h.c), "v": _keyed(h.v), "lock": h.lock, "cur": h.cur, "lead": h.lead, "n": _keyed(h.n)}
				"steps":
					r = mv.steps()
				"active":
					r = mv.active()
				"ok":
					r = mv._ok(op[1])
			ops.append(op)
			out.append({"r": r, "s": _state(mv)})
		items.append({"id": "session#%d %s" % [k, mode], "in": {"seed": s, "ops": ops}, "out": out})
	w.write_case("sessions", SRC, items)


static func _state(mv) -> Dictionary:
	return {"votes": _keyed(mv.votes), "lock": mv.lock, "rolled": mv.rolled, "mode": mv.mode, "n_fit": mv.n_fit,
		"choices": mv.choices.map(func(c): return [str(c.id), bool(c.ok)])}
