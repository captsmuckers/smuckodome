extends RefCounted
## Golden cases for card L2-04 (port/PHASE2.md 4.4): scripts/results.gd, the end-of-match results card's data
## (C#: port/core/Modes/Results.cs; test: port/tests/Modes/ResultsTests.cs).
##   build: Results.build(game, mode, details, pay, seconds) over random fixed matches: roster players and lab bodies,
##          awards (win / fame / shame / pay:N MVP), the mode's results_rank (with ties), teams and hats, the four
##          ways format_of finds the format, team scores from team_score() or the results text, Co-op chips.
##   early: Results.early(...) for host / vote ends.
##   score_from, short_line: the two text helpers alone.
## results.gd is all static functions but names the Net autoload and loads lobby.gd / registry.gd, so it does not
## compile under --script: the real functions are cut out with _cut.gd (static dropped where they reach the shims).

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://scripts/results.gd"
const SRC := "scripts/results.gd"

const SHIMS := """
class FakeBody:
	var pname := ""
	var color := Color.GRAY
	var hat := Color(0, 0, 0, 0)
	var team := -1
	var look := ""
	var outfit := {}


class FakeMode:
	const TEAM_COLORS := [Color(0.95, 0.25, 0.2), Color(0.25, 0.5, 1.0)]
	var results_format := ""
	var title := ""
	var teams := {}
	var play_time := {}
	var awarded: Array = []
	var award_detail := {}
	var rank := {}
	var unit := ""
	var tscore: Array = []
	var tnames: Array = []
	var bots: Array = []
	var pnames := {}
	func results_rank() -> Dictionary:
		return rank
	func results_unit() -> String:
		return unit
	func team_score() -> Array:
		return tscore
	func team_name(t: int) -> String:
		return tnames[t] if t >= 0 and t < tnames.size() else "TEAM %d" % (t + 1)
	func is_bot_id(pid: int) -> bool:
		return pid in bots
	func pname_of(pid: int) -> String:
		return pnames.get(pid, "someone")


class FakeGame:
	var mode_id := ""
	var players_by_peer := {}


class FakeNet:
	const POINTS := {"win": 3, "fame": 1, "shame": 0}
	var players := {}
	var ledger := {}


class FakeLobby:
	var types := {}
	func type_of(id: String) -> String:
		return types.get(id, "")


class FakeRegistry:
	var metas := {}
	func has(id: String) -> bool:
		return metas.has(id)
	func meta(id: String) -> Dictionary:
		return metas[id]


var Net = FakeNet.new()
var _x_lobby = FakeLobby.new()
var _x_reg = FakeRegistry.new()
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var unstatic := ["static func ", "func "]
	var body := c.cut(PATH, {"consts": ["Looks"], "funcs": ["format_of", "_ids", "build", "early", "_better", "_score_from", "_short_line"],
		"swaps": {
			"format_of": [unstatic, ["load(\"res://scripts/modes/lobby.gd\")", "_x_lobby"], ["Registry.has(", "_x_reg.has("],
				["Registry.meta(", "_x_reg.meta("]],
			"_ids": [unstatic], "build": [unstatic], "early": [unstatic]}})
	S = c.build("results", ["extends RefCounted", SHIMS, body])
	return S != null


static func _col(c: Color) -> Array:
	return [c.r, c.g, c.b, c.a]


const NAMES := ["Gary", "Linda", "Todd", "Barb", "Ron", "Denise", "Kev", "Tiff", "Dwayne", "Brenda", "Rick", "Pam", "Al", "Bo"]
const LOOKS := ["", "", "character-male-a", "character-female-c", "bogus-look"]
const TITLES := ["Most Soaked", "Clutch", "Butterfingers", "Sniper", "Last One Dry", "MVP"]


func _rcol(g: RandomNumberGenerator) -> Color:
	return Color(snappedf(g.randf(), 0.125), snappedf(g.randf(), 0.125), snappedf(g.randf(), 0.125), [1.0, 1.0, 0.0, 0.5][g.randi_range(0, 3)])


func _match(g: RandomNumberGenerator, k: int) -> Dictionary:
	var s = S.new()
	var game = s.FakeGame.new()
	var mode = s.FakeMode.new()
	var inp := {}
	# format: the mode's own, lobby.gd's type_of, the registry META, or from the teams
	var route := k % 5
	var fmts := ["Free-for-all", "Teams", "1 vs All", "Co-op", "Crews"]
	var fmt: String = fmts[g.randi_range(0, 4)]
	game.mode_id = "m%d" % g.randi_range(0, 3)
	if route == 0:
		mode.results_format = fmt
	elif route == 1:
		s._x_lobby.types[game.mode_id] = fmt
	elif route == 2:
		s._x_reg.metas[game.mode_id] = {"type": fmt}
	elif route == 3:
		s._x_reg.metas[game.mode_id] = {"name": "no type"}
	mode.title = ["SPRINKLER JUMP", "LUNCH WARS", "DEADLINE", ""][g.randi_range(0, 3)]
	var teamed := route == 4 or fmt == "Teams" or g.randf() < 0.3
	mode.tnames = [["RED", "BLUE"], ["COPS", "ROBBERS"], ["RED"]][g.randi_range(0, 2)]
	# players: roster (Net.players) and bodies
	var n := g.randi_range(0, 9) if k % 13 != 0 else 0
	var roster: Array = []
	for j in n:
		var pid := 10 + j * 3
		var in_net := g.randf() < 0.8
		var has_body := g.randf() < 0.8 or not in_net
		var nm: String = NAMES[g.randi_range(0, NAMES.size() - 1)] + ("" if g.randf() < 0.8 else str(j))
		var np := {}
		if in_net:
			if g.randf() < 0.9:
				np["name"] = nm
			if g.randf() < 0.7:
				np["color"] = _rcol(g)
			if g.randf() < 0.6:
				np["look"] = LOOKS[g.randi_range(0, LOOKS.size() - 1)]
			if g.randf() < 0.5:
				np["outfit"] = {"hat": "cap%d" % g.randi_range(0, 3)}
			s.Net.players[pid] = np
		var t := -1
		if teamed and g.randf() < 0.9:
			t = g.randi_range(0, 1) if g.randf() < 0.95 else g.randi_range(2, 3)
			mode.teams[pid] = t
		var b := {}
		if has_body:
			var body = s.FakeBody.new()
			body.pname = nm if g.randf() < 0.8 else ""
			body.color = _rcol(g)
			if g.randf() < 0.5:
				body.hat = _rcol(g)
			body.team = t if g.randf() < 0.85 else (1 - t if t >= 0 else -1)
			body.look = LOOKS[g.randi_range(0, LOOKS.size() - 1)]
			if g.randf() < 0.5:
				body.outfit = {"shirt": "s%d" % g.randi_range(0, 3)}
			game.players_by_peer[pid] = body
			b = {"pname": body.pname, "color": _col(body.color), "hat": _col(body.hat), "team": body.team, "look": body.look,
				"outfit": body.outfit}
		if g.randf() < 0.7:
			mode.play_time[pid] = snappedf(g.randf_range(0.0, 200.0), 0.25)
		if g.randf() < 0.3:
			mode.pnames[pid] = "PN" + nm
		if g.randf() < 0.15:
			mode.bots.append(pid)
		if in_net and g.randf() < 0.6:
			s.Net.ledger[np.get("name", "?")] = {"pts": g.randi_range(0, 40)}
		var npj := np.duplicate()
		if npj.has("color"):
			npj["color"] = _col(npj["color"])
		roster.append({"pid": pid, "net": npj if in_net else null, "body": b if has_body else null})
	# extra entries: play time / awards for peers without a body (not listed) or for bodies only
	if g.randf() < 0.3:
		mode.play_time[99] = 5.0
	# results_rank: values with ties and near-ties
	var ids: Array = roster.map(func(r): return r.pid)
	for pid in ids:
		if g.randf() < 0.7:
			var v := float(g.randi_range(0, 5))
			if g.randf() < 0.2:
				v += 1e-7
			mode.rank[pid] = v
	# awards
	var na := g.randi_range(0, 8)
	for a in na:
		if ids.is_empty():
			break
		var pid: int = ids[g.randi_range(0, ids.size() - 1)] if g.randf() < 0.95 else 77
		var kind: String = ["win", "fame", "shame", "pay:%d" % g.randi_range(1, 30), "pay:5", "odd"][g.randi_range(0, 5)]
		var title: String = TITLES[g.randi_range(0, TITLES.size() - 1)]
		mode.awarded.append([pid, title, kind])
		if g.randf() < 0.5:
			mode.award_detail["%d|%s" % [pid, title]] = "%d soaks" % g.randi_range(1, 9)
	mode.unit = ["", "PTS", "ROUNDS", "$"][g.randi_range(0, 3)]
	if g.randf() < 0.5:
		mode.tscore = [g.randi_range(0, 5), g.randi_range(0, 5)]
	var details: String = ["", "RED WINS 3-1\nMVP: Gary", "BLUE WINS 3-1\nstuff", "DRAW  2 - 2", "line\nline2\nline3\nRED 4-0",
		"SPRINKLER JUMP\nEVERYONE GOT LAID OFF\nMVP x", "Gary +5 Smuckbucks", "A VERY LONG HEADLINE THAT IS FAR TOO LONG TO FIT",
		"\n\n  everyone dry  \n", "green 1-2"][g.randi_range(0, 9)]
	var pay := {}
	for pid in ids:
		if g.randf() < 0.6:
			pay[pid] = g.randi_range(0, 60)
	var secs: float = [8.0, 12.5][g.randi_range(0, 1)]
	var d: Dictionary = s.build(game, mode, details, pay, secs)
	inp = {"mode_id": game.mode_id, "results_format": mode.results_format, "lobby": s._x_lobby.types, "registry": s._x_reg.metas,
		"title": mode.title, "teams": _pairs(mode.teams), "tnames": mode.tnames, "roster": roster, "play_time": _pairs(mode.play_time),
		"pnames": _pairs(mode.pnames), "bots": mode.bots, "ledger": s.Net.ledger, "rank": _pairs(mode.rank), "awarded": mode.awarded,
		"award_detail": mode.award_detail, "unit": mode.unit, "team_score": mode.tscore, "details": details, "pay": _pairs(pay),
		"seconds": secs}
	return {"id": "build#%d" % k, "in": inp, "out": _card(d)}


static func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out


static func _card(d: Dictionary) -> Dictionary:
	var rows: Array = []
	for r in d.rows:
		rows.append({"pid": r.pid, "name": r.name, "color": _col(r.color), "look": r.look, "outfit": r.outfit, "team": r.team,
			"tcol": _col(r.tcol), "bot": r.bot, "rank": r.rank, "win": r.win, "mvp": r.mvp, "mvp_pay": r.mvp_pay, "val": r.val,
			"awards": r.awards, "pts": r.pts, "total": r.total, "pay": r.pay, "secs": r.secs})
	var teams: Array = []
	for t in d.teams:
		teams.append({"t": t.t, "name": t.name, "color": _col(t.color), "score": t.score, "won": t.won})
	return {"kind": d.kind, "mode": d.mode, "title": d.title, "fmt": d.fmt, "layout": d.layout, "head": d.head, "sub": d.sub,
		"teams": teams, "unit": d.unit, "rows": rows, "details": d.details, "time": d.time}


func run(w) -> void:
	if not _build():
		return
	var g := RandomNumberGenerator.new()
	g.seed = 4404
	var items: Array = []
	for k in 320:
		items.append(_match(g, k))
	w.write_case("build", SRC, items)

	items = []
	for k in 12:
		var s = S.new()
		var game = s.FakeGame.new()
		game.mode_id = "m%d" % (k % 3)
		var mode = s.FakeMode.new() if k % 4 != 3 else null
		if mode != null:
			mode.title = "T%d" % k
			mode.results_format = ["", "Teams", ""][k % 3]
			if k % 3 == 2:
				mode.teams = {1: 0, 2: 1}
		var by_host := k % 2 == 0
		var d: Dictionary = s.early(game, mode, by_host, k, 12 - k, 6.0)
		items.append({"id": "early#%d" % k, "in": {"mode_id": game.mode_id, "has_mode": mode != null,
			"title": mode.title if mode != null else "", "results_format": mode.results_format if mode != null else "",
			"teams": _pairs(mode.teams) if mode != null else [], "by_host": by_host, "yes": k, "of": 12 - k, "seconds": 6.0},
			"out": _card(d)})
	w.write_case("early", SRC, items)

	var s = S.new()
	var texts := ["RED WINS 3-1", "BLUE WINS 3-1", "blue wins 2 - 0", "DRAW  2 - 2", "x\ny\nRED 4-0", "x\ny\nz\nRED 4-0",
		"GREEN 1-2", "", "\n\nRED 1-0", "Red team 10 -  9 and 3-3", "drawn 1-1", "RED WINS 99999-1"]
	items = []
	for t in texts:
		items.append({"id": "score_from %s" % t.c_escape(), "in": {"txt": t}, "out": {"score": s._score_from(t)}})
	w.write_case("score_from", SRC, items)

	items = []
	var lines := [["NAILED IT", "X"], ["X\nNAILED IT", "x"], ["  \nhello there", "T"], ["MVP: a\nb", "T"],
		["got 5 Smuckbucks", "T"], ["%s" % "a".repeat(34), "T"], ["%s" % "a".repeat(35), "T"], ["", "T"], ["T\nt\nok", "t"],
		["héllo wörld ünïcode", "T"]]
	for p in lines:
		items.append({"id": "short_line %s" % str(p[0]).c_escape(), "in": {"txt": p[0], "title": p[1]},
			"out": {"chip": s._short_line(p[0], p[1])}})
	w.write_case("short_line", SRC, items)
