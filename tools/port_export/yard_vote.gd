extends RefCounted
## Golden cases: the yard's vote (scripts/modes/lobby.gd:6-35 consts, :660-938 cast / names / tags / ranges / pools /
## random picks / Start now / the tally / the winner). C#: port/core/Yard/YardVote.cs, tests:
## port/tests/Yard/YardVoteTests.cs.
##
## lobby.gd extends mode.gd and preloads the registry, so it does not compile under --script: the real functions are
## cut out (tools/port_export/_cut.gd) into one script with shims for Registry (add-on game rows + META), Bots (the
## real vote_ok, cut from scripts/bots.gd; on() is a flag), Net (roster, host, log) and game (bodies, announce,
## request_mode). Add-on catalogs are synthetic (case "catalogs"): the real games/*/game.gd don't load here, and
## the C# side gets its rows from the Unity mode registry anyway.
## Random: random_pick / _winner draw the GLOBAL randi(): every item seeds it with seed(s) first and records one
## randi() drawn at the end, which proves the number of draws matched.

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://scripts/modes/lobby.gd"
const SRC := "scripts/modes/lobby.gd"

const CONSTS := ["GAMES", "TOWER_TYPES", "LENGTH", "PLAYERS", "DEFAULT_PLAYERS", "QUICK", "FILTERS", "VOTE_TIME",
	"VOTE_WINDOW", "PARKED"]
const VARS := ["votes", "countdown", "voted", "total", "window", "_forced", "_forced_by", "_leader_id", "_leader_random"]
const FUNCS := ["cast", "_name_of", "all_games", "filter_of", "random_name", "is_quick", "length_of", "players_of", "fits",
	"range_note", "entry_of", "default_tower_vote", "mode_for", "pool", "random_pick", "start_now_by", "_tally",
	"type_of", "_winner", "_host_pick"]

const SHIMS := """
class Registry:
	static var rows: Array = []
	static var metas: Dictionary = {}
	static func game_rows() -> Array:
		return rows.duplicate(true)
	static func meta(id: String) -> Dictionary:
		return metas.get(id, {})
	static func is_quick(id: String) -> bool:
		return bool(meta(id).get("quick", false))


class Bots:
	static var bots_on := false
	static func on() -> bool:
		return bots_on
%s


class FakeP:
	var peer_id := 0
	var pname := ""


class FakeNet:
	var players := {}
	var lab := ""
	var host_id := 1
	var _x_log: Array = []
	func is_host(pid: int) -> bool:
		return pid != 0 and pid == host_id
	func log_line(s: String) -> void:
		_x_log.append(["log", s])


class FakeGame:
	var players_by_peer := {}
	var _x_log: Array = []
	func announce(text: String, big := false) -> void:
		_x_log.append(["say", text, big])
	func request_mode(id: String) -> void:
		_x_log.append(["mode", id])


var Net: FakeNet = FakeNet.new()
var game: FakeGame = FakeGame.new()
var _x_how := {}


func get_tree() -> SceneTree:
	return null   # (only under Net.lab "vote*", which the cases never set)
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var bots_src := c.cut("res://scripts/bots.gd", {"funcs": ["vote_ok"]})
	var body := c.cut(PATH, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS, "swaps": {
		"_tally": [["\t\t\tif Net.lab.begins_with(\"vote\"):", "\t\t\t_x_how = {\"picked\": pick, \"random\": _leader_random, \"type\": type_of(pick)}.merged(how)\n\t\t\tif false:"]]}})
	var last := c.need(Cut.decl(FileAccess.get_file_as_string(PATH), "static var", "last_played"), "lobby.gd static var last_played")
	var mode_src := c.cut("res://scripts/modes/mode.gd", {"funcs": ["pname_of", "players"]})
	var shims := SHIMS % ("\t" + bots_src.replace("\n", "\n\t"))
	S = c.build("yard_vote", ["extends RefCounted", shims, last, body, mode_src])
	if S == null and OS.get_environment("PORT_EXPORT_DUMP") != "":
		var f := FileAccess.open(OS.get_environment("PORT_EXPORT_DUMP"), FileAccess.WRITE)
		f.store_string("\n\n\n".join(PackedStringArray(["extends RefCounted", shims, last, body, mode_src])))
	return S != null


static func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out


## Synthetic add-on catalogs: [id, NAME, type] rows and their META extras (length / players / quick).
func _catalogs() -> Array:
	var g := RandomNumberGenerator.new()
	g.seed = 4242
	var types := ["Free-for-all", "Teams", "1 vs All", "Co-op", "Crews"]
	var cats: Array = [{"rows": [], "metas": {}}]
	# the shape of today's add-ons (a few of each kind of META)
	cats.append({"rows": [["sprinkler_jump", "SPRINKLER JUMP", "Free-for-all"], ["fuse_box", "FUSE BOX", "Free-for-all"],
		["prop_hunt", "JUST A LAMP", "1 vs All"], ["deadline", "DEADLINE", "Co-op"], ["cookout_line", "COOKOUT LINE", "Crews"],
		["artillery", "ARTILLERY", "Free-for-all"], ["poker", "POKER", "Free-for-all"], ["duck_duck_goose", "DUCK DUCK GOOSE", "Free-for-all"]],
		"metas": {"sprinkler_jump": {"quick": true, "players": [1, 16]}, "fuse_box": {"quick": true, "players": [3, 12]},
			"prop_hunt": {"players": [3, 16], "length": "medium"}, "deadline": {"length": "long", "players": [1, 8]},
			"cookout_line": {"players": [2, 12]}, "artillery": {"players": [2, 12], "length": "Long"},
			"poker": {"players": [2, 6]}, "duck_duck_goose": {"quick": true}}})
	for k in 4:
		var rows: Array = []
		var metas := {}
		for i in g.randi_range(1, 9):
			var id := "game_%d_%d" % [k, i]
			rows.append([id, "GAME %d-%d" % [k, i], types[g.randi_range(0, types.size() - 1)]])
			var m := {}
			if g.randf() < 0.4:
				m["quick"] = g.randf() < 0.7
			if g.randf() < 0.5:
				m["length"] = ["quick", "medium", "long", "LONG", "Medium"][g.randi_range(0, 4)]
			var pr := g.randf()
			if pr < 0.5:
				var lo := g.randi_range(1, 4)
				m["players"] = [lo, g.randi_range(lo, 16)]
			elif pr < 0.6:
				m["players"] = [3]   # malformed: players_of falls back to the default
			metas[id] = m
		cats.append({"rows": rows, "metas": metas})
	return cats


func _use(cat: Dictionary, bots_on: bool, last: String) -> void:
	S.Registry.rows = cat.rows
	S.Registry.metas = cat.metas
	S.Bots.bots_on = bots_on
	S.last_played = last


func _ids(m, cat: Dictionary) -> Array:
	var ids: Array = []
	for gr in m.GAMES:
		ids.append(gr[0])
	for r in cat.rows:
		ids.append(r[0])
	ids += ["towers:ltw", "towers:tltw", "ltw", "tltw", "random", "random:Teams", "random:quick", "random:Co-op",
		"random:all", "random:", "random:Nope", "nope", "", "lobby"]
	return ids


func run(w) -> void:
	if not _build():
		return
	var cats := _catalogs()
	w.write_case("catalogs", SRC, [{"id": "catalogs", "in": {}, "out": cats}])
	var m = S.new()

	# names, tags, ranges, types: everything static or roster-free, per catalog and BOTS ON / OFF
	var items: Array = []
	for ci in cats.size():
		for bots_on in [false, true]:
			_use(cats[ci], bots_on, "")
			for id in _ids(m, cats[ci]):
				var fit: Array = []
				var note: Array = []
				for n in 18:
					fit.append(m.fits(id, n))
					note.append(m.range_note(id, n))
				items.append({"id": "%d/%s/%s" % [ci, bots_on, id], "in": {"cat": ci, "bots": bots_on, "id": id},
					"out": {"name": m._name_of(id), "filter": m.filter_of(id), "random_name": m.random_name(id),
						"quick": m.is_quick(id), "length": m.length_of(id), "players": m.players_of(id), "fits": fit,
						"note": note, "entry": m.entry_of(id), "type": m.type_of(id)}})
			items.append({"id": "%d/%s/all_games" % [ci, bots_on], "in": {"cat": ci, "bots": bots_on, "id": "*all_games"},
				"out": {"all": m.all_games()}})
	w.write_case("names", SRC, items)

	# pool and random_pick
	items = []
	var filters := ["all", "", "quick", "Teams", "Free-for-all", "Co-op", "Crews", "1 vs All", "Nope"]
	var g := RandomNumberGenerator.new()
	g.seed = 777
	for ci in cats.size():
		for bots_on in [false, true]:
			for f in filters:
				for n in [-1, 0, 1, 2, 3, 4, 8, 12, 13, 16, 17]:
					var last: String = ["", "tug", "towers", "elevator", "nope"][g.randi_range(0, 4)]
					_use(cats[ci], bots_on, last)
					var s := g.randi_range(0, 99999)
					seed(s)
					var pick: String = m.random_pick(f, n)
					items.append({"id": "%d/%s/%s/%d" % [ci, bots_on, f, n], "in": {"cat": ci, "bots": bots_on, "filter": f,
						"n": n, "last": last, "seed": s},
						"out": {"pool": m.pool(f, n), "pool_random": m.pool(f, n, true), "pick": pick, "next_randi": randi()}})
	w.write_case("pools", SRC, items)

	# whole votes: players come and go, cast / Start now / ticks, in random orders
	items = []
	var vote_ids := ["elevator", "tug", "bridge", "fire", "siege", "kart", "paintball", "lunch", "towers", "towers:ltw",
		"towers:tltw", "random", "random:Teams", "random:quick", "random:Nope", "moving", "hottub", "nope", ""]
	var dts := [1.0 / 60.0, 0.25, 0.5, 1.0, 3.0, 7.5]
	for sc in 260:
		var ci := g.randi_range(0, cats.size() - 1)
		var bots_on := g.randf() < 0.5
		var last: String = ["", "tug", "towers", "lunch"][g.randi_range(0, 3)]
		_use(cats[ci], bots_on, last)
		var cat_ids: Array = []
		for r in cats[ci].rows:
			cat_ids.append(r[0])
		m = S.new()
		var s := g.randi_range(0, 99999)
		seed(s)
		var ops: Array = []
		var got: Array = []
		var next_pid := 2
		var join_n := g.randi_range(1, 6)
		for k in join_n:
			var pid := 1 if k == 0 else (next_pid if g.randf() < 0.8 else 800 + k)
			if pid == next_pid:
				next_pid += 1
			ops.append(["join", pid, pid < 800])
			_apply(m, ops[ops.size() - 1])
			got.append(_state(m))
		for k in g.randi_range(2, 30):
			var r := g.randf()
			var op: Array
			var pids: Array = m.game.players_by_peer.keys()
			var anyone: int = pids[g.randi_range(0, pids.size() - 1)] if not pids.is_empty() else 1
			if r < 0.4:
				var pool_ids: Array = vote_ids + cat_ids
				op = ["cast", anyone if g.randf() < 0.85 else 999, pool_ids[g.randi_range(0, pool_ids.size() - 1)]]
			elif r < 0.5:
				var picks: Array = ["", "", "tug", "bridge", "towers", "random"] + cat_ids
				op = ["start", 1 if g.randf() < 0.7 else anyone, picks[g.randi_range(0, picks.size() - 1)]]
			elif r < 0.85:
				op = ["tick", dts[g.randi_range(0, dts.size() - 1)]]
			elif r < 0.93:
				op = ["leave", anyone]
			else:
				op = ["join", next_pid, true]
				next_pid += 1
			ops.append(op)
			_apply(m, op)
			got.append(_state(m))
		items.append({"id": "vote_%d" % sc, "in": {"cat": ci, "bots": bots_on, "last": last, "seed": s, "ops": ops},
			"out": {"steps": got, "next_randi": randi()}})
	w.write_case("votes", SRC, items)


func _apply(m, op: Array) -> void:
	match op[0]:
		"join":
			var p = S.FakeP.new()
			p.peer_id = op[1]
			p.pname = "Bot%d" % op[1]
			m.game.players_by_peer[op[1]] = p
			if op[2]:
				m.Net.players[op[1]] = {"name": "P%d" % op[1]}
		"leave":
			m.game.players_by_peer.erase(op[1])
			m.Net.players.erase(op[1])
		"cast":
			m.cast(op[1], op[2])
		"start":
			m.start_now_by(op[1], op[2])
		"tick":
			m._tally(op[1])


func _state(m) -> Dictionary:
	var calls: Array = m.Net._x_log + m.game._x_log
	m.Net._x_log = []
	m.game._x_log = []
	var how: Dictionary = m._x_how
	m._x_how = {}
	return {"votes": _pairs(m.votes), "countdown": m.countdown, "window": m.window, "voted": m.voted, "total": m.total,
		"forced": m._forced, "forced_by": m._forced_by, "leader": m._leader_id, "leader_random": m._leader_random,
		"last": S.last_played, "calls": calls, "how": how}
