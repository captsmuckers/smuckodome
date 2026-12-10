extends RefCounted
## Golden cases (area critter_court_rules; "critter_court" is the cover generator): the pure core of
## games/critter_court/game.gd (C#: port/core/Modes/CritterCourt/CourtRules.cs,
## tests: port/tests/Modes/CritterCourt/CourtRulesTests.cs).
##   consts:  the tunables (court sizes, rockets, blasts, the Pen, animals), BOT_NAMES, _fresh_state.
##   geom:    size_of, court_cz, side, _size_for, tube_point, home_dir, _hdist, lob_dir, aim_dir (with the aim assist
##            over random candidates), _team_goal (labs).
##   pack:    _pack / _unpack over random player states, _refill_q.
##   pen:     _pen_r / _pen_warn over Pen clocks and court sizes (and the balance lab).
##   rockets: _give_rocket sequences.
##   teams:   humans_of / timeout_winners / _check_win over random rosters and forms, round_spawn (global RNG).
## Built from the real source with tools/port_export/_cut.gd (game.gd does not compile under --script).

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://games/critter_court/game.gd"
const SRC := "games/critter_court/game.gd"

const CONSTS := ["SIZES", "EDGE_Z", "R_SPEED", "R_G", "R_LIFE", "R_RAD", "ELEV_BIAS", "ASSIST_DEG", "ASSIST_RANGE", "RELOAD",
	"CARRY_MAX", "MAG", "REFILL_T", "START_AMMO", "BEHIND_K", "INNER", "OUTER", "SPLASH_V", "JUMP_V", "GOLD_K", "GOLD_X",
	"CATCH_WIN", "CATCH_ANG", "DIVE_CD", "DIVE_LOW", "PROTECT", "START_PROT", "BEAT", "PEN", "PEN_Y", "MUD_R", "ROUND_TIME",
	"OT_T", "SHRINK_AT", "SHRINK_EVERY", "PEN_MIN", "MUD_T", "CREDIT_T", "DENY_T", "TUBE_T", "FLY_T", "ALONE_T", "PETE_ID",
	"PETE_SHOVE", "BAL_R", "STALE_T", "STALE_RATE", "OUT_T", "SHOVE_K", "BASE_SPEED", "ANIMAL_R", "ANIMAL_H", "DASH_V",
	"DASH_T", "BEE_V", "HOVER_T", "CLOUD_T", "CLOUD_R", "DIZZY_T", "PECK_GAP", "PECK_R", "PECK_V", "PECK_LAST", "FLAP_V",
	"FLAPS", "CHARGE_T", "GOAT_V", "SHELL_MAX", "SHELL_POP", "SHELL_BOUNCE", "SLIME_T", "WEB_V", "WEB_RANGE", "WEB_ROOT",
	"YANK_V", "CLING_T", "FLOP_DROP", "PIG_SHOVE", "WAVE_R", "WAVE_V", "BALL_R", "BALL_MASS", "BALL_KICK", "BALL_BACK",
	"BALL_HIT_MAX", "HORN_V", "SKUNK_PUSH", "BOT_NAMES"]
const VARS := ["size_i", "ps", "turned", "_last_human_called", "_dirty", "_pen_t"]
const FUNCS := ["size_of", "court_cz", "side", "_size_for", "tube_point", "_team_goal", "round_spawn", "home_dir",
	"_fresh_state", "_ensure", "humans_of", "_check_win", "timeout_winners", "_refill_q", "_give_rocket", "aim_dir", "lob_dir",
	"_pen_r", "_pen_warn", "_pack", "_unpack", "_hdist"]

const SHIMS := """
class FakeP:
	var peer_id := 0
	var pname := ""


class FakeNet:
	var players := {}
	var lab := ""


class FakeGame:
	var players_by_peer := {}
	var said: Array = []
	func announce(text: String, big := false) -> void:
		said.append([text, big])


var Net: FakeNet = FakeNet.new()
var game = FakeGame.new()
var teams := {}
var team_plan := {}
var _x_log: Array = []


func end_round(winners: Array) -> void:
	_x_log.append(["end", winners.duplicate()])


func team_ids(t: int) -> Array:
	var out: Array = []
	for pid in teams:
		if teams[pid] == t and game.players_by_peer.has(pid):
			out.append(pid)
	return out


func team_of(pid: int) -> int:
	if not teams.has(pid) and team_plan.has(pid):
		teams[pid] = int(team_plan[pid])
	if not teams.has(pid):
		var n := [0, 0]
		for k in teams:
			n[teams[k]] += 1
		teams[pid] = 0 if n[0] <= n[1] else 1
	return teams[pid]


func team_players(t: int) -> Array:
	var out: Array = []
	for p in players():
		if teams.get(p.peer_id, -1) == t:
			out.append(p)
	return out
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS})
	var mode_src := c.cut("res://scripts/modes/mode.gd", {"funcs": ["players"]})
	S = c.build("critter_court_rules", ["extends RefCounted", SHIMS, body, mode_src])
	return S != null


static func _vv(v) -> Array:
	return Cut.v3(v)


static func _q(v: Vector3) -> Vector3:
	return (v * 32.0).round() / 32.0


static func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out


static func _st(st: Dictionary) -> Array:
	var out: Array = []
	for k in st:
		var v = st[k]
		out.append([k, _vv(v) if v is Vector3 else v])
	return out


func run(w) -> void:
	if not _build():
		return
	var m = S.new()
	var out := {}
	for c in CONSTS:
		var v = m.get(c)
		out[c.to_lower()] = _vv(v) if v is Vector3 else v
	out["fresh"] = _st(m._fresh_state())
	w.write_case("consts", SRC, [{"id": "consts", "in": {}, "out": out}])

	var g := RandomNumberGenerator.new()
	g.seed = 4422
	var items: Array = []
	for i in range(-1, 5):
		items.append({"id": "size %d" % i, "in": {"kind": "size", "i": i}, "out": {"size": m.size_of(i), "cz": m.court_cz(i)}})
	for t in 2:
		items.append({"id": "side %d" % t, "in": {"kind": "side", "t": t}, "out": {"side": m.side(t), "tube": _vv(m.tube_point(t)),
			"home": _vv(m.home_dir(t, Vector3.ZERO))}})
	for n in 20:
		items.append({"id": "size_for %d" % n, "in": {"kind": "size_for", "n": n}, "out": {"i": m._size_for(n)}})
	for lab in ["", "critter_match", "critter_match_3", "critter_match_16", "critter_pen"]:
		m.Net.lab = lab
		items.append({"id": "goal %s" % lab, "in": {"kind": "goal", "lab": lab}, "out": {"goal": m._team_goal()}})
	m.Net.lab = ""
	for k in 300:
		var a := _q(Vector3(g.randf_range(-15, 15), g.randf_range(0, 3), g.randf_range(-12, 12)))
		var b := _q(Vector3(g.randf_range(-15, 15), g.randf_range(0, 3), g.randf_range(-12, 12)))
		var to := _q(Vector3(g.randf_range(-30, 30), g.randf_range(-3, 6), g.randf_range(-20, 20)))
		if k % 25 == 0:
			to = Vector3(0.001, 2, 0.0)
		var lob = m.lob_dir(to)
		items.append({"id": "lob#%d" % k, "in": {"kind": "lob", "a": _vv(a), "b": _vv(b), "to": _vv(to)},
			"out": {"hdist": m._hdist(a, b), "lob": _vv(lob) if lob != null else null}})
	for k in 400:
		var origin := _q(Vector3(g.randf_range(-12, 12), g.randf_range(1.0, 2.0), g.randf_range(-12, 12)))
		var aim := _q(Vector3(g.randf_range(-1, 1), g.randf_range(-0.8, 0.6), g.randf_range(-1, 1)))
		if k % 40 == 0:
			aim = Vector3(0.01, -0.3, 0.02)
		var team := g.randi_range(0, 1)
		var cands: Array = []
		var cj: Array = []
		for j in g.randi_range(0, 8):
			var cp: Vector3
			if g.randf() < 0.5:
				var dir := Vector3(aim.x, 0, aim.z).normalized() if Vector3(aim.x, 0, aim.z).length() > 0.05 else Vector3(0, 0, -1)
				cp = _q(origin + dir.rotated(Vector3.UP, g.randf_range(-0.12, 0.12)) * g.randf_range(0.5, 30.0) + Vector3(0, g.randf_range(-1.5, 1.5), 0))
			else:
				cp = _q(Vector3(g.randf_range(-15, 15), g.randf_range(0.5, 2.5), g.randf_range(-12, 12)))
			var ct := g.randi_range(0, 1)
			cands.append([cp, ct])
			cj.append([_vv(cp), ct])
		items.append({"id": "aim#%d" % k, "in": {"kind": "aim", "origin": _vv(origin), "aim": _vv(aim), "team": team, "cands": cj},
			"out": {"dir": _vv(m.aim_dir(origin, aim, team, cands))}})
	w.write_case("geom", SRC, items)

	items = []
	for k in 400:
		var a: Array = [g.randi_range(0, 1), g.randi_range(-1, 16), g.randf() < 0.5, g.randf() < 0.5, g.randi_range(0, 2),
			g.randi_range(-1, 5), g.randf() < 0.5, g.randf() < 0.5, g.randi_range(0, 9), g.randf() < 0.5, g.randf() < 0.5,
			g.randi_range(0, 70), g.randf() < 0.5, g.randf() < 0.5, g.randi_range(-2, 18)]
		var st: Dictionary = m._fresh_state()
		st["refill"] = g.randf_range(-1.0, 3.0)
		var v: int = m._pack(a)
		items.append({"id": "pack#%d" % k, "in": {"a": a, "refill": st["refill"]}, "out": {"v": v, "back": m._unpack(v), "q": m._refill_q(st)}})
	w.write_case("pack", SRC, items)

	items = []
	for lab in ["", "critter_balance"]:
		for si in 3:
			for k in 60:
				m = S.new()
				m.Net.lab = lab
				m.size_i = si
				m._pen_t = snappedf(k * 1.0 + g.randf_range(0.0, 1.0), 1.0 / 64.0) if k < 59 else 200.0
				items.append({"id": "pen %s s=%d #%d" % [lab, si, k], "in": {"lab": lab, "size_i": si, "pen_t": m._pen_t},
					"out": {"r": m._pen_r(), "warn": m._pen_warn()}})
	w.write_case("pen", SRC, items)

	items = []
	for k in 200:
		var st: Dictionary = m._fresh_state()
		st["tube"] = g.randi_range(0, 1)
		st["spare"] = g.randi_range(0, 3)
		st["reload"] = g.randf_range(-0.5, 0.9) if g.randf() < 0.5 else 0.0
		var st0 := [st["tube"], st["spare"], st["reload"]]
		var seq: Array = []
		for j in 6:
			var r: bool = m._give_rocket(st)
			seq.append([r, st["tube"], st["spare"]])
		items.append({"id": "give#%d" % k, "in": {"st": st0}, "out": {"seq": seq}})
	w.write_case("rockets", SRC, items)

	items = []
	for k in 120:
		m = S.new()
		var s := 7700 + k
		seed(s)
		var roster: Array = []
		for j in g.randi_range(0, 12):
			var pid := 30 + j
			var team := g.randi_range(0, 1) if g.randf() < 0.9 else -1
			var body := g.randf() < 0.9
			var nm := "Kid%d" % j
			if body:
				var p = m.FakeP.new()
				p.peer_id = pid
				p.pname = nm
				m.game.players_by_peer[pid] = p
			if team >= 0:
				m.teams[pid] = team
			var form := 0 if g.randf() < 0.6 else 1
			var ens: bool = body or g.randf() < 0.5
			if ens:
				m._ensure(pid)["form"] = form
			roster.append([pid, team, body, form, ens])
		m.size_i = g.randi_range(0, 2)
		m.turned = [g.randi_range(0, 3), g.randi_range(0, 3)]
		m._last_human_called = [g.randf() < 0.3, g.randf() < 0.3]
		var called0: Array = m._last_human_called.duplicate()
		var spawns: Array = []
		for j in 3:
			var pid := 30 + g.randi_range(0, 13)
			var i := g.randi_range(0, 9)
			spawns.append([pid, i, _vv(m.round_spawn(pid, i))])
		var hum := [m.humans_of(0), m.humans_of(1)]
		var tw: Array = m.timeout_winners()
		m._check_win()
		var calls: Array = m._x_log.duplicate()
		for x in m.game.said:
			calls.append(["say", x[0], x[1]])
		items.append({"id": "teams#%d seed=%d" % [k, s], "in": {"seed": s, "roster": roster, "size_i": m.size_i, "turned": m.turned,
			"called": called0, "spawns": spawns.map(func(x): return [x[0], x[1]])},
			"out": {"spawns": spawns.map(func(x): return x[2]), "humans": hum, "timeout": tw, "calls": calls,
				"called": m._last_human_called, "teams": _pairs(m.teams), "ps": m.ps.keys()}})
	w.write_case("teams", SRC, items)
