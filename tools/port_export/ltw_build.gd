extends RefCounted
## Golden cases: Line Tower Wars server rules, batch 2 (P4-TW-06 build, P4-TW-07 pests, P4-TW-08 towers). C#:
## port/core/TowerWars/LtwRules.Build*.cs, LtwRules.Creeps*.cs, LtwRules.Towers.cs; tests: port/tests/TowerWars/Ltw*Tests.cs.
##   problem: build_problem(i, c) on seeded yards with pests about (_creep_near_cell, compute_dist).
##   build:   sessions of build(i, c, kind) / _work_tick(dt); every yard after every op.
##   upgrade: sessions of build / upgrade(i, c, b) / research(i, k) / _research_tick(dt) / _work_tick(dt).
##   sell:    sessions of build / upgrade / sell(i, c) / _work_tick(dt), plus _lvl_bytes.
##   queue:   sessions of _queue_tick(dt) (-> _spawn_creep, global randf_range: seed(s) per session).
##   knock:   _knock_out(L) (-> _catch_up, _alive_lanes, target_of) on seeded matches.
##   hurt:    sessions of _hurt(id, dmg, by) / _leak(id).
##   progress: _progress(d, L) queries.
##   move:    sessions of _creeps_tick(dt).
##   towers:  sessions of _towers_tick(dt) (-> _shot, _on_hit, _bounce, _hurt, _progress).
## line_tower_wars.gd extends mode.gd (Net autoload, engine scripts), so the real functions are cut out with _cut.gd.
## _grid_changed, _tell, _w and game.fx / game.announce are shims (they only talk to clients); _grid_changed keeps the
## server half (dist / nxt when the path changed, _auras) and logs [i, path].

const Cut = preload("res://tools/port_export/_cut.gd")
const LTW := "res://scripts/modes/line_tower_wars.gd"
const SRC := "scripts/modes/line_tower_wars.gd"

const SHIMS := """
const Races = preload("res://scripts/modes/ltw_races.gd")
class FakeNet:
	var lab := ""
	var me_id := 1
	func my_id() -> int:
		return me_id
	var bots := {}
	func is_bot(pid: int) -> bool:
		return bots.has(pid)
class FakeGame:
	var said: Array = []
	var players_by_peer := {}
	var inputs := {}
	func fx(_a, _b, _c := 0.0) -> void:
		pass
	func announce(t: String, _big := false) -> void:
		said.append(t)
class FakeCam:
	var sc := 10.0
	var off := Vector2(640, 360)
	var behind_z := 99.0
	func is_position_behind(p: Vector3) -> bool:
		return p.z > behind_z
	func unproject_position(p: Vector3) -> Vector2:
		return Vector2(p.x * sc, p.z * sc) + off
var fake_cam: FakeCam = FakeCam.new()
class FakeBody:
	var global_position := Vector3.ZERO
	var team := 0
var map_lanes := {}
func _map_lane_of(pid: int) -> int:
	return int(map_lanes.get(pid, -1))
var Net: FakeNet = FakeNet.new()
var game: FakeGame = FakeGame.new()
var lanes: Array = []
var creeps := {}
var n_lanes := 0
var _clock := 0.0
var _next_cid := 1
var _picking := false
var _build_now := false
var kills := {}
var leaks_caused := {}
var lives_lost := {}
var sent_gold := {}
var race_kills := {}
var _tier_sent := [0, 0, 0]
var _out_order: Array = []
var _shots := PackedByteArray()
var _nshots := 0
var _lab_x := {}
var tells: Array = []
var grid_log: Array = []
var _pick_t := 0.0
var _income_t := 12.0
var _rush_t := 0.0
var _rush_n := 0
var _winner := -1
var _over_why := ""
var _had_humans := false
var _autopilot := false
var _quiet := false
var time_left := -1.0
var title := "LINE TOWER WARS"
var _cl: Array = []
var _bots_on := true
var _instant := false
var last_buf := PackedByteArray()
var _cel := 0
var _sel := -1
var my_lane := -1
var _vis_kinds: Array = []
var _vis_lvls: Array = []
func _my_lane() -> int:
	return my_lane
var pad_on := false
class LtwHud:
	const CREAM := Color("fff6e0")
	const GOLD := Color("ffd23f")
	const GREEN := Color("7ee081")
	const RED := Color("ff6b6b")
	const MUTED := Color("a99fc0")
	const A_BUILD := 16
	const A_UPGRADE := 32
	const A_SELL := 33
	const A_SEND := 48
	const A_DESELECT := 34
	const A_ALL := 36
	const A_PAGE := 80
class FakeHud:
	var placing := -1
	var flashes: Array = []
	func flash(text: String) -> void:
		flashes.append(text)
var _hud = FakeHud.new()
var _cit := 0
var _cc: Array = []
var _crush := false
var _my_lives := -1
var _cv := {}
var _many: Array = []
var _page := 0
var _cur_view := -1
var _tier := 0
var _tier_seen := {0: true}
var _vis_busy: Array = []
var work_lefts := {}
func work_left(li: int, c: int) -> float:
	return float(work_lefts.get(li * 1000 + c, 0.0))
func _forced_race(_i: int, dflt: int) -> int:
	return dflt
func _w(i: int, v: Vector2, y := 0.0) -> Vector3:
	return Vector3(v.x, y, v.y)
func _tell(pid: int, text: String) -> void:
	tells.append([pid, text])
func _grid_changed(i: int, path := true) -> void:
	var L: Dictionary = lanes[i]
	if path:
		L.dist = compute_dist(L.kinds)
		L.nxt = compute_next(L.kinds, L.dist)
	_auras(L)
	grid_log.append([i, path])
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var src := FileAccess.get_file_as_string(LTW)
	var statics: Array = [c.need(Cut.decl(src, "static var", "TOWERS"), "static var TOWERS"),
		c.need(Cut.decl(src, "static var", "BRANCH"), "static var BRANCH"),
		c.need(Cut.decl(src, "static var", "RESEARCH_COST"), "static var RESEARCH_COST"),
		c.need(Cut.decl(src, "static var", "TOWER_COL"), "static var TOWER_COL"),
		c.need(Cut.decl(src, "static var", "ROLE"), "static var ROLE")]
	S = c.build("ltw_build", ["extends RefCounted", SHIMS, "\n".join(statics), c.cut(LTW, {
		"consts": ["COLS", "ROWS", "CELL", "HALF_W", "HALF_L", "ENTRY", "EXIT", "GATE_Z", "DOOR_Z", "SPAWN_GAP", "MAX_IN_LANE",
			"SELL_BACK", "MAX_LIVES", "BUILD_T", "UP_T", "TOWERS0", "BRANCH0", "RESEARCH0", "TOWER_COL0", "ROLE0", "RESEARCH_T",
			"CREEPS", "C_FLAMINGO", "MULT", "BOUNCE_IMMUNE", "INCOME_T", "BASE_INCOME", "RUSH_AT", "RUSH_T", "TIER_N", "C_GNOME",
			"C_RACCOON", "C_MOWER", "C_DRONE", "C_TRUCK", "DRIVE_X", "SEND_Z", "TIERS", "T_SPRINKLER", "T_LAUNCHER", "T_BBQ", "T_POOL",
			"T_TRAMP", "MAX_QUEUE", "CREEP_COL", "LANE_COLORS", "TIER_NAMES", "A_BRANCH_B", "A_RESEARCH", "OVERTIME_AT", "OVERTIME_T", "BOLD_T", "START_LIVES", "SPACING", "MANY_MAX"],
		"funcs": ["_race_table", "_cap1", "stat", "race_of_kind", "slot_of", "kind_for", "vis_of", "bold_at", "boldness",
			"cell_center", "cell_at", "compute_dist", "compute_next", "busy_of", "_auras", "_on_hit", "_bounce", "target_of",
			"_creep_near_cell", "build_problem", "build", "_start_work", "_finish_work", "_work_tick", "upgrade", "research",
			"_research_tick", "sell", "_lvl_bytes", "_spawn_creep", "_queue_tick", "_creeps_tick", "_progress", "_leak",
			"_knock_out", "_catch_up", "_alive_lanes", "_hurt", "_shot", "_towers_tick", "_lane_of_pid", "_bot_race", "_srv_pick",
			"_pick_tick", "_end_pick", "_income_tick", "_rush_tick", "_sim", "_check_end", "_last_out", "_best_of", "unlocked",
			"_stock_tick", "_bot_plan", "_bots_tick", "_bot", "_bot_decide", "_bot_launcher", "_bot_econ", "_bot_defend", "_bot_tech",
			"_bot_send", "_defence_vs", "_bot_do", "_send_creeps", "_res_left", "_race_shown", "_shared_state", "path_len", "send", "_tower_tip", "_armor_line", "_dmg_line",
			"pest_tip", "_mmss", "hud", "tower_tip", "spent_at", "_card_build", "_card_research", "_card_tower", "_card_group",
			"_n_of", "_tier_tabs", "_card_sends", "card_kind", "race_of", "work_time", "_view", "lane_x", "_would_block", "ghost_problem", "_ui_pick_box", "_map_data", "_ui_map_hover", "lane_of_pos"],
		"swaps": {"_map_data": [["var li := _lane_of_pid(my_pid)", "var li := _map_lane_of(my_pid)"], ["var pl := _lane_of_pid(pid)", "var pl := _map_lane_of(pid)"]],
			"_ui_pick_box": [["var cam := get_viewport().get_camera_3d()", "var cam = fake_cam"]],
			"_lane_of_pid": [["\tif is_server_side():\n", "\tif true:\n"]], "_sim": [["\t\t_bots_tick(dt)\n", "\t\tpass\n"]],
			"_send_creeps": [["\t_nb([buf])\n\tif not Net.dedicated:\n\t\t_c_creeps(buf)\n\tfor pid in _synced:\n\t\tif pid != 1 and multiplayer.get_peers().has(pid):\n\t\t\trpc_id(pid, \"_c_creeps\", buf)", "\tlast_buf = buf"],
				["\t_last_packet = buf.size()\n", ""]],
			"_end_pick": [["\tprint(", "\tpass  # print("]],
			"race_of": [["\tif is_server_side():\n", "\tif false:\n"]],
			"_card_sends": [["LtwHud.Controls.using_pad", "pad_on"]]}})])
	return S != null


func run(w) -> void:
	if not _build():
		return
	var g := RandomNumberGenerator.new()
	g.seed = 6060
	_problem(w, g)
	_sessions(w, g, "build", 16, ["build", "build", "build", "work"])
	_sessions(w, g, "upgrade", 16, ["build", "build", "up", "up", "up", "research", "rtick", "work"])
	_sessions(w, g, "sell", 16, ["build", "up", "up", "sell", "sell", "work"])
	_queue(w, g)
	_knock(w, g)
	_hurt(w, g)
	_progress(w, g)
	_move(w, g)
	_towers(w, g)
	_pick(w, g)
	_rush(w, g)
	_sim(w, g)


# ------------------------------------------------------------------ state

const NAMES := ["Doris", "Hank", "Zoë", "Earl", "", "Bev", "日本", "Walt"]
const PEST_KEYS := ["id", "lane", "k", "x", "z", "hp", "max", "slow", "slow_t", "from", "hop", "imm", "dot", "dot_t", "dot_by", "amp",
	"amp_t", "stun_t", "stun_imm"]


func _fresh(o) -> void:
	o.lanes = []
	o.creeps = {}
	o._next_cid = 1
	o._picking = false
	o._build_now = false
	o.kills = {}
	o.leaks_caused = {}
	o.lives_lost = {}
	o.race_kills = {}
	o._out_order = []
	o._shots = PackedByteArray()
	o._nshots = 0
	o.tells = []
	o.grid_log = []
	o.game.said = []


## A seeded yard. dens = share of cells with a gadget (never ENTRY / EXIT; the path may be blocked only if open_ok).
func _lane(g: RandomNumberGenerator, o, i: int, n: int, dens: float) -> Dictionary:
	var nc: int = S.COLS * S.ROWS
	var kinds := PackedByteArray()
	kinds.resize(nc)
	var lvls := PackedByteArray()
	lvls.resize(nc)
	var busy := PackedByteArray()
	busy.resize(nc)
	var race := g.randi_range(0, 4)
	var towers := {}
	for c in nc:
		if c == S.ENTRY or c == S.EXIT or g.randf() >= dens:
			continue
		var k: int = S.kind_for(race, g.randi_range(0, 4))
		var l := g.randi_range(1, 4)
		var tw := {"k": k, "l": l, "cd": g.randf_range(-0.5, 1.5), "spent": int(S.TOWERS[k].cost[0]) * l, "bt": 0.0, "to": l, "pay": 0,
			"btt": 0.0}
		var lv := l
		if l == 4:
			tw.b = g.randi_range(0, 1)
			lv = 4 + tw.b
		if g.randf() < 0.12:
			tw.bt = g.randf_range(0.1, 3.0)
			tw.btt = tw.bt + 0.5
			tw.pay = g.randi_range(10, 200)
			busy[c] = 1 if l == 1 else 2
			if l == 1:
				tw.to = 1
			else:
				tw.to = mini(l + 1, 4) if l < 3 else 4 + g.randi_range(0, 1)
		kinds[c] = k
		lvls[c] = lv
		towers[c] = tw
	var dist: PackedFloat32Array = S.compute_dist(kinds)
	var res: Array = []
	var res_t: Array = []
	for k in S.TOWERS.size():
		var r: int = 0 if S.race_of_kind(k) != race else [0, 0, 1, 2][g.randi_range(0, 3)]
		res.append(r)
		res_t.append(g.randf_range(0.1, 20.0) if r == 1 else 0.0)
	var L := {"i": i, "pid": -(i + 1) if g.randf() < 0.5 else 10 + i, "name": NAMES[(i + n) % NAMES.size()], "race": race,
		"gold": [0.0, 20.0, 60.0, 250.0, 1500.0, 20000.0][g.randi_range(0, 5)], "inc": float(g.randi_range(0, 40)),
		"lives": g.randi_range(1, 40), "alive": g.randf() < 0.9, "kinds": kinds, "lvls": lvls, "busy": busy, "towers": towers,
		"dist": dist, "nxt": S.compute_next(kinds, dist), "queue": [], "rq": [], "q_t": 0.0, "count": 0, "out_at": -1.0,
		"lost_at": -100.0, "stolen": g.randi_range(0, 3), "threat": 0.0, "worth": float(g.randi_range(0, 900)), "res": res,
		"res_t": res_t, "aura": {}, "tgold": 0}
	if g.randf() < 0.3:
		L.catchup = g.randf_range(1.0, 50.0)
	if g.randf() < 0.3:
		L.rush_turn = g.randf() < 0.5
	o._auras(L)
	return L


func _pest(g: RandomNumberGenerator, o, lane: int, near := -1) -> Dictionary:
	var id: int = o._next_cid
	o._next_cid += 1
	var k := g.randi_range(0, S.CREEPS.size() - 1)
	var x := g.randf_range(-7.4, 7.4)
	var z := g.randf_range(-13.5, 14.8)
	if near >= 0:
		var cc: Vector2 = S.cell_center(near)
		x = cc.x + g.randf_range(-1.4, 1.4)
		z = cc.y + g.randf_range(-1.4, 1.4)
	var hp := g.randf_range(1.0, 400.0)
	return {"id": id, "lane": lane, "k": k, "x": x, "z": z, "hp": hp, "max": hp + g.randf_range(0.0, 100.0),
		"slow": [0.0, 0.3, 0.6][g.randi_range(0, 2)], "slow_t": g.randf_range(-1.0, 1.0), "from": g.randi_range(-1, 3),
		"hop": [0.0, 0.0, g.randf_range(0.0, 0.6)][g.randi_range(0, 2)], "imm": [0.0, 0.0, 1.5][g.randi_range(0, 2)],
		"dot": g.randf_range(0.0, 30.0), "dot_t": [-0.5, 0.0, g.randf_range(0.0, 3.0)][g.randi_range(0, 2)],
		"dot_by": g.randi_range(0, 3), "amp": g.randf_range(0.0, 0.5), "amp_t": [-0.5, g.randf_range(0.0, 3.0)][g.randi_range(0, 1)],
		"stun_t": [0.0, 0.0, 0.0, 0.7][g.randi_range(0, 3)], "stun_imm": g.randf_range(-1.0, 2.0)}


static func _pest_out(d: Dictionary) -> Dictionary:
	var out := {}
	for key in PEST_KEYS:
		out[key] = d[key]
	return out


static func _towers_out(L: Dictionary) -> Array:
	var out: Array = []
	for c in L.towers:
		var tw: Dictionary = L.towers[c]
		out.append([c, tw.k, tw.l, float(tw.cd), int(tw.spent), float(tw.get("bt", 0.0)), int(tw.to), int(tw.pay),
			float(tw.get("btt", 0.0)), int(tw.get("b", -1))])
	return out


static func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out


## The input form of a yard (the test rebuilds dist / nxt / aura from kinds and towers).
static func _lane_in(L: Dictionary) -> Dictionary:
	var q: Array = []
	for e in L.queue:
		q.append([e[0], e[1]])
	var rq: Array = []
	for e in L.rq:
		rq.append([e[0], e[1]])
	var out := {"pid": L.pid, "name": L.name, "race": L.race, "gold": L.gold, "inc": L.inc, "lives": L.lives, "alive": L.alive,
		"kinds": Array(L.kinds), "lvls": Array(L.lvls), "busy": Array(L.busy), "towers": _towers_out(L), "res": L.res.duplicate(),
		"res_t": L.res_t.duplicate(), "queue": q, "rq": rq, "q_t": L.q_t, "count": L.count, "out_at": L.out_at, "lost_at": L.lost_at,
		"stolen": L.stolen, "worth": L.worth}
	if L.has("catchup"):
		out.catchup = L.catchup
	if L.has("rush_turn"):
		out.rush_turn = L.rush_turn
	return out


## What the build sessions check per yard.
func _lane_build(L: Dictionary, lvl_bytes := false) -> Dictionary:
	var cells: Array = []
	var lb: PackedByteArray = S._lvl_bytes(L) if lvl_bytes else PackedByteArray()
	for c in L.kinds.size():
		if L.kinds[c] != 0 or L.lvls[c] != 0 or L.busy[c] != 0:
			cells.append([c, L.kinds[c], L.lvls[c], L.busy[c]] + ([lb[c]] if lvl_bytes else []))
	var out := {"gold": float(L.gold), "worth": float(L.worth), "cells": cells, "towers": _towers_out(L),
		"entry": float(L.dist[S.ENTRY]) if L.dist[S.ENTRY] != INF else -1.0, "tgold": L.tgold, "aura": L.aura.size(),
		"res": L.res.duplicate(), "res_t": L.res_t.duplicate()}
	return out


## What the pest sessions check per yard.
func _lane_pests(L: Dictionary) -> Dictionary:
	var q: Array = [L.queue.size(), [L.queue[0][0], L.queue[0][1]] if not L.queue.is_empty() else []]
	var rq: Array = [L.rq.size(), [L.rq[0][0], L.rq[0][1]] if not L.rq.is_empty() else []]
	return {"gold": float(L.gold), "lives": int(L.lives), "alive": L.alive, "count": int(L.count), "stolen": int(L.stolen),
		"catchup": float(L.get("catchup", 0.0)), "lost_at": float(L.lost_at), "out_at": float(L.out_at), "queue": q, "rq": rq,
		"q_t": float(L.q_t), "rush_turn": bool(L.get("rush_turn", false))}


func _match_out(o) -> Dictionary:
	var ps: Array = []
	for id in o.creeps:
		ps.append(_pest_out(o.creeps[id]))
	var lanes: Array = []
	for L in o.lanes:
		lanes.append(_lane_pests(L))
	return {"lanes": lanes, "pests": ps, "kills": _pairs(o.kills), "leaks_caused": _pairs(o.leaks_caused),
		"lives_lost": _pairs(o.lives_lost), "race_kills": _pairs(o.race_kills), "out_order": o._out_order.duplicate(),
		"tells": o.tells.duplicate(true), "said": o.game.said.duplicate(), "next_cid": o._next_cid}


# ------------------------------------------------------------------ build (P4-TW-06)

func _problem(w, g: RandomNumberGenerator) -> void:
	var o = S.new()
	var items: Array = []
	for n in 60:
		_fresh(o)
		o.n_lanes = 2
		var dens: float = [0.0, 0.15, 0.3, 0.45][n % 4]
		for i in 2:
			o.lanes.append(_lane(g, o, i, n, dens))
		var cells: Array = [-1, S.ENTRY, S.EXIT]
		for j in 40:
			cells.append(g.randi_range(0, S.COLS * S.ROWS - 1))
		var pests: Array = []
		for j in g.randi_range(0, 10):
			var d: Dictionary = _pest(g, o, g.randi_range(0, 1), cells[g.randi_range(3, cells.size() - 1)] if g.randf() < 0.7 else -1)
			o.creeps[d.id] = d
			pests.append(_pest_out(d))
		var outs: Array = []
		for c in cells:
			outs.append(o.build_problem(0, c))
		items.append({"id": "problem %d" % n, "in": {"lanes": [_lane_in(o.lanes[0]), _lane_in(o.lanes[1])], "pests": pests, "cells": cells},
			"out": outs})
	w.write_case("problem", SRC, items)


func _sessions(w, g: RandomNumberGenerator, case: String, count: int, menu: Array) -> void:
	var o = S.new()
	var items: Array = []
	var nc: int = S.COLS * S.ROWS
	for n in count:
		_fresh(o)
		var nl := g.randi_range(1, 3)
		o.n_lanes = nl
		o._picking = n % 11 == 5
		o._build_now = n % 5 == 2
		var dens: float = [0.0, 0.1, 0.25][n % 3]
		for i in nl:
			o.lanes.append(_lane(g, o, i, n, dens))
		var pests: Array = []
		for j in (g.randi_range(0, 6) if n % 2 == 1 else 0):
			var d: Dictionary = _pest(g, o, g.randi_range(0, nl - 1))
			o.creeps[d.id] = d
			pests.append(_pest_out(d))
		var start: Array = []
		for L in o.lanes:
			start.append(_lane_in(L))
		var steps: Array = []
		var ops: Array = []
		for step in 30:
			var i := g.randi_range(0, nl - 1)
			var L: Dictionary = o.lanes[i]
			var what: String = menu[g.randi_range(0, menu.size() - 1)]
			var owned: Array = L.towers.keys()
			var c: int = owned[g.randi_range(0, owned.size() - 1)] if not owned.is_empty() and g.randf() < 0.8 else g.randi_range(-1, nc - 1)
			var op: Array
			var res = null
			match what:
				"build":
					var k: int = S.kind_for(L.race, g.randi_range(0, 4)) if g.randf() < 0.8 else g.randi_range(-1, S.TOWERS.size())
					var bc := g.randi_range(-1, nc - 1)
					op = ["build", i, bc, k]
					res = o.build(i, bc, k)
				"up":
					var b := g.randi_range(-1, 2)
					op = ["upgrade", i, c, b]
					res = o.upgrade(i, c, b)
				"research":
					var k: int = S.kind_for(L.race, g.randi_range(0, 4)) if g.randf() < 0.85 else g.randi_range(-1, S.TOWERS.size())
					op = ["research", i, k]
					res = o.research(i, k)
				"rtick":
					var dt: float = [0.1, 1.0, 5.0, 12.0][g.randi_range(0, 3)]
					op = ["research_tick", dt]
					o._research_tick(dt)
				"sell":
					op = ["sell", i, c]
					o.sell(i, c)
				_:
					var dt: float = [0.05, 0.5, 1.0, 2.5][g.randi_range(0, 3)]
					op = ["work_tick", dt]
					o._work_tick(dt)
			ops.append(op)
			var snap: Array = []
			for L2 in o.lanes:
				snap.append(_lane_build(L2, case == "sell"))
			steps.append({"res": res, "lanes": snap, "grid": o.grid_log.duplicate(true), "tells": o.tells.duplicate(true)})
			o.grid_log = []
			o.tells = []
		items.append({"id": "%s %d" % [case, n], "in": {"picking": o._picking, "build_now": o._build_now, "lanes": start, "pests": pests,
			"ops": ops}, "out": {"steps": steps}})
	w.write_case(case, SRC, items)


# ------------------------------------------------------------------ pests (P4-TW-07)

func _queue(w, g: RandomNumberGenerator) -> void:
	var o = S.new()
	var items: Array = []
	for n in 20:
		_fresh(o)
		var nl := g.randi_range(1, 4)
		o.n_lanes = nl
		o._clock = g.randf_range(0.0, 1800.0)
		o._next_cid = [1, 64990, 65000, 300][n % 4]
		for i in nl:
			var L: Dictionary = _lane(g, o, i, n, 0.0)
			for q in g.randi_range(0, 12):
				L.queue.append([g.randi_range(0, S.CREEPS.size() - 1), g.randi_range(-1, nl - 1)])
			for q in (g.randi_range(0, 8) if g.randf() < 0.5 else 0):
				L.rq.append([g.randi_range(0, S.CREEPS.size() - 1), -1])
			L.q_t = [0.0, -0.1, 0.3][g.randi_range(0, 2)]
			L.count = [0, 5, 69, 70][g.randi_range(0, 3)] if g.randf() < 0.4 else 0
			o.lanes.append(L)
		var start: Array = []
		for L in o.lanes:
			start.append(_lane_in(L))
		var seed_v := g.randi()
		seed(seed_v)
		var ops: Array = []
		var steps: Array = []
		for step in 25:
			var dt: float = [0.05, 0.1, 0.25, 0.5][g.randi_range(0, 3)]
			ops.append(dt)
			o._queue_tick(dt)
			steps.append(_match_out(o))
		items.append({"id": "queue %d" % n, "in": {"clock": o._clock, "next_cid": [1, 64990, 65000, 300][n % 4], "seed": seed_v, "lanes": start,
			"ops": ops}, "out": {"steps": steps}})
	w.write_case("queue", SRC, items)


func _setup_pests(g: RandomNumberGenerator, o, n: int, nl: int, np: int, dens := 0.0) -> Dictionary:
	_fresh(o)
	o.n_lanes = nl
	o._clock = g.randf_range(0.0, 1500.0)
	for i in nl:
		var L: Dictionary = _lane(g, o, i, n, dens)
		for q in (g.randi_range(0, 6) if g.randf() < 0.5 else 0):
			L.queue.append([g.randi_range(0, 17), g.randi_range(-1, nl - 1)])
		for q in (g.randi_range(0, 4) if g.randf() < 0.3 else 0):
			L.rq.append([g.randi_range(0, 17), -1])
		o.lanes.append(L)
	var pests: Array = []
	for j in np:
		var lane := g.randi_range(0, nl - 1)
		var d: Dictionary = _pest(g, o, lane, g.randi_range(0, S.COLS * S.ROWS - 1) if g.randf() < 0.5 else -1)
		d.from = g.randi_range(-1, nl - 1)
		d.dot_by = g.randi_range(0, nl - 1)
		o.creeps[d.id] = d
		o.lanes[lane].count += 1
		pests.append(_pest_out(d))
	if g.randf() < 0.5:
		o.kills = {o.lanes[0].pid: 3}
		o.race_kills = {int(o.lanes[0].race): 2}
	if g.randf() < 0.5:
		o.lives_lost = {o.lanes[nl - 1].pid: 1}
		o.leaks_caused = {o.lanes[0].pid: 2}
	var start: Array = []
	for L in o.lanes:
		start.append(_lane_in(L))
	return {"clock": o._clock, "lanes": start, "pests": pests, "kills": _pairs(o.kills), "race_kills": _pairs(o.race_kills),
		"lives_lost": _pairs(o.lives_lost), "leaks_caused": _pairs(o.leaks_caused)}


func _knock(w, g: RandomNumberGenerator) -> void:
	var o = S.new()
	var items: Array = []
	for n in 80:
		var nl := g.randi_range(2, 8)
		var inp: Dictionary = _setup_pests(g, o, n, nl, g.randi_range(0, 12))
		var i := g.randi_range(0, nl - 1)
		o.lanes[i].alive = true
		inp.lanes[i].alive = true
		inp["knock"] = i
		var alive_before: Array = o._alive_lanes()
		o._knock_out(o.lanes[i])
		var out: Dictionary = _match_out(o)
		out["alive_before"] = alive_before
		items.append({"id": "knock %d" % n, "in": inp, "out": out})
	w.write_case("knock", SRC, items)


func _hurt(w, g: RandomNumberGenerator) -> void:
	var o = S.new()
	var items: Array = []
	for n in 30:
		var nl := g.randi_range(2, 6)
		var inp: Dictionary = _setup_pests(g, o, n, nl, g.randi_range(4, 16))
		for L in o.lanes:
			if g.randf() < 0.4:
				L.lives = g.randi_range(1, 3)
		inp.lanes = o.lanes.map(func(L): return _lane_in(L))
		var ops: Array = []
		var steps: Array = []
		for step in 30:
			var ids: Array = o.creeps.keys()
			var id: int = ids[g.randi_range(0, ids.size() - 1)] if not ids.is_empty() and g.randf() < 0.9 else 999
			if not o.creeps.has(id):
				break
			if g.randf() < 0.6:
				var dmg: float = [g.randf_range(0.0, 50.0), g.randf_range(50.0, 500.0), 0.0][g.randi_range(0, 2)]
				var by := g.randi_range(0, nl - 1)
				ops.append(["hurt", id, dmg, by])
				o._hurt(id, dmg, by)
			else:
				ops.append(["leak", id])
				o._leak(id)
			steps.append(_match_out(o))
		inp["ops"] = ops
		items.append({"id": "hurt %d" % n, "in": inp, "out": {"steps": steps}})
	w.write_case("hurt", SRC, items)


func _progress(w, g: RandomNumberGenerator) -> void:
	var o = S.new()
	var items: Array = []
	for n in 40:
		_fresh(o)
		o.n_lanes = 1
		var L: Dictionary = _lane(g, o, 0, n, [0.0, 0.2, 0.4, 0.6][n % 4])
		o.lanes.append(L)
		var pests: Array = []
		var outs: Array = []
		for j in 12:
			var d: Dictionary = _pest(g, o, 0, g.randi_range(0, S.COLS * S.ROWS - 1) if g.randf() < 0.6 else -1)
			if j == 0:
				d.z = g.randf_range(-14.0, -11.8)
			elif j == 1:
				d.z = g.randf_range(11.8, 14.5)
			pests.append(_pest_out(d))
			outs.append(o._progress(d, L))
		items.append({"id": "progress %d" % n, "in": {"lane": _lane_in(L), "pests": pests}, "out": outs})
	w.write_case("progress", SRC, items)


func _move(w, g: RandomNumberGenerator) -> void:
	var o = S.new()
	var items: Array = []
	for n in 20:
		var nl := g.randi_range(1, 4)
		var inp: Dictionary = _setup_pests(g, o, n, nl, g.randi_range(3, 18), [0.0, 0.15, 0.3][n % 3])
		var ops: Array = []
		var steps: Array = []
		for step in 25:
			var dt: float = [0.05, 0.1, 0.25, 0.5][g.randi_range(0, 3)]
			ops.append(dt)
			o._creeps_tick(dt)
			steps.append(_match_out(o))
		inp["ops"] = ops
		items.append({"id": "move %d" % n, "in": inp, "out": {"steps": steps}})
	w.write_case("move", SRC, items)


func _towers(w, g: RandomNumberGenerator) -> void:
	var o = S.new()
	var items: Array = []
	for n in 30:
		var nl := g.randi_range(1, 3)
		var inp: Dictionary = _setup_pests(g, o, n, nl, g.randi_range(4, 24), [0.1, 0.2, 0.35][n % 3])
		var ops: Array = []
		var steps: Array = []
		for step in 15:
			var dt: float = [0.05, 0.1, 0.25, 0.5][g.randi_range(0, 3)]
			ops.append(dt)
			o._shots = PackedByteArray()
			o._nshots = 0 if step % 7 != 6 else 118
			o._towers_tick(dt)
			var out: Dictionary = _match_out(o)
			var cds: Array = []
			for L in o.lanes:
				var row: Array = []
				for c in L.towers:
					row.append(float(L.towers[c].cd))
				cds.append(row)
			out["cds"] = cds
			out["shots"] = Array(o._shots)
			out["nshots"] = o._nshots
			steps.append(out)
		inp["ops"] = ops
		items.append({"id": "towers %d" % n, "in": inp, "out": {"steps": steps}})
	w.write_case("towers", SRC, items)


# ------------------------------------------------------------------ race pick, rush hour, the match loop (P4-TW-09 / 10)

## _lane_in plus the keys the pick / match cases read.
static func _lane_in2(L: Dictionary) -> Dictionary:
	var d := _lane_in(L)
	d["inc"] = L.inc
	d["bot"] = bool(L.get("bot", false))
	d["rnd"] = bool(L.get("rnd", false))
	if L.has("pick_at"):
		d["pick_at"] = L.pick_at
	if L.has("stock"):
		d["stock"] = L.stock.duplicate()
		d["st_t"] = L.st_t.duplicate()
	return d


func _pick(w, g: RandomNumberGenerator) -> void:
	var o = S.new()
	var items: Array = []
	for n in 40:
		_fresh(o)
		o.Net.bots = {}
		var nl := g.randi_range(2, 8)
		o.n_lanes = nl
		for i in nl:
			var L: Dictionary = _lane(g, o, i, n, 0.0)
			L.bot = g.randf() < 0.5
			L.rnd = false
			if L.bot:
				L.pid = -(i + 1)
				if g.randf() < 0.3:
					o.Net.bots[L.pid] = true
			elif g.randf() < 0.2:
				o.Net.bots[L.pid] = true   # (a lab bot body in a player's yard)
			L.race = -1 if g.randf() < 0.75 else g.randi_range(0, 4)
			if L.bot and g.randf() < 0.3:
				L.pick_at = g.randf_range(1.0, 4.0)
			o.lanes.append(L)
		o._picking = n % 9 != 4
		o._pick_t = [20.0, 18.5, 3.0, 0.4][n % 4]
		var seed_v := g.randi()
		seed(seed_v)
		var inp := {"lanes": o.lanes.map(func(L): return _lane_in2(L)), "bots": o.Net.bots.keys(), "picking": o._picking,
			"pick_t": o._pick_t, "seed": seed_v}
		var ops: Array = []
		var steps: Array = []
		for step in 20:
			var r := g.randf()
			var res = null
			if r < 0.4:
				var pid: int = o.lanes[g.randi_range(0, nl - 1)].pid if g.randf() < 0.85 else 999
				var race := g.randi_range(-1, 6)
				ops.append(["pick", pid, race])
				res = o._srv_pick(pid, race)
			elif r < 0.55:
				ops.append(["bot_race"])
				res = o._bot_race()
			elif r < 0.65:
				var pid: int = o.lanes[g.randi_range(0, nl - 1)].pid if g.randf() < 0.85 else 999
				ops.append(["lane_of", pid])
				res = o._lane_of_pid(pid)
			else:
				var dt: float = [0.5, 1.0, 2.0, 7.0][g.randi_range(0, 3)]
				ops.append(["tick", dt])
				if o._picking:
					o._pick_tick(dt)
			var lanes: Array = []
			for L in o.lanes:
				lanes.append([int(L.race), bool(L.rnd), float(L.get("pick_at", -1.0))])
			steps.append({"res": res, "lanes": lanes, "picking": o._picking, "pick_t": o._pick_t})
		inp["ops"] = ops
		items.append({"id": "pick %d" % n, "in": inp, "out": {"steps": steps}})
	w.write_case("pick", SRC, items)


func _rush(w, g: RandomNumberGenerator) -> void:
	var o = S.new()
	var items: Array = []
	for n in 40:
		_fresh(o)
		var nl := g.randi_range(1, 5)
		o.n_lanes = nl
		for i in nl:
			var L: Dictionary = _lane(g, o, i, n, [0.0, 0.2][n % 2])
			o.lanes.append(L)
		o._clock = [700.0, 779.5, 900.0, 1500.0, 2600.0][n % 5] + g.randf_range(0.0, 30.0)
		o._rush_n = [0, 0, 3, 5, 21, 22, 30][n % 7]
		o._rush_t = [0.0, 2.0, 0.5][g.randi_range(0, 2)]
		o._income_t = [12.0, 0.3, 5.0][g.randi_range(0, 2)]
		var inp := {"lanes": o.lanes.map(func(L): return _lane_in2(L)), "clock": o._clock, "rush_n": o._rush_n, "rush_t": o._rush_t,
			"income_t": o._income_t}
		var ops: Array = []
		var steps: Array = []
		for step in 16:
			var dt: float = [0.25, 1.0, 3.0, 12.5][g.randi_range(0, 3)]
			var which: String = ["rush", "income"][g.randi_range(0, 1)]
			ops.append([which, dt])
			if which == "rush":
				o._rush_tick(dt)
			else:
				o._income_tick(dt)
			var lanes: Array = []
			for L in o.lanes:
				var rq: Array = []
				for e in L.rq:
					rq.append([e[0], e[1]])
				lanes.append([float(L.gold), rq])
			steps.append({"lanes": lanes, "rush_n": o._rush_n, "rush_t": o._rush_t, "income_t": o._income_t, "said": o.game.said.duplicate()})
			o.game.said = []
		inp["ops"] = ops
		items.append({"id": "rush %d" % n, "in": inp, "out": {"steps": steps}})
	w.write_case("rush", SRC, items)


func _sim(w, g: RandomNumberGenerator) -> void:
	var o = S.new()
	var items: Array = []
	var C: Array = S.CREEPS
	for n in 24:
		var nl := g.randi_range(2, 4)
		var inp: Dictionary = _setup_pests(g, o, n, nl, g.randi_range(0, 14), [0.1, 0.2, 0.3][n % 3])
		o.Net.bots = {}
		o._clock = [100.0, 770.0, 1250.0][n % 3] + g.randf_range(0.0, 10.0)
		o._rush_n = [0, 0, 22][n % 3]
		o._rush_t = 0.0
		o._income_t = g.randf_range(0.0, 12.0)
		o._winner = -1 if n % 8 != 7 else 0
		o._over_why = ""
		o._had_humans = n % 2 == 0
		o._autopilot = n % 6 == 4
		o._quiet = n % 10 == 9
		o.time_left = [-1.0, -1.0, -1.0, 3.0][n % 4]
		for L in o.lanes:
			L.bot = g.randf() < 0.6
			L.rnd = false
			L.lives = g.randi_range(1, 6)
			var stock: Array = []
			var st_t: Array = []
			for k in C.size():
				stock.append(g.randi_range(0, int(C[k].stock)))
				st_t.append(0.0)
			L.stock = stock
			L.st_t = st_t
		var seed_v := g.randi()
		seed(seed_v)
		inp.lanes = o.lanes.map(func(L): return _lane_in2(L))
		inp.clock = o._clock
		for key in ["rush_n", "rush_t", "income_t", "winner", "had_humans", "autopilot", "quiet", "time_left"]:
			inp[key] = o.get("_" + key) if key != "time_left" else o.time_left
		inp["seed"] = seed_v
		var ops: Array = []
		var steps: Array = []
		for step in 40:
			var dt: float = [0.1, 0.25, 0.5][g.randi_range(0, 2)]
			ops.append(dt)
			o._sim(dt)
			o._check_end()
			var out: Dictionary = _match_out(o)
			out["winner"] = o._winner
			out["over_why"] = o._over_why
			out["clock"] = o._clock
			out["time_left"] = o.time_left
			out["rush"] = [o._rush_n, o._rush_t, o._income_t]
			steps.append(out)
		inp["ops"] = ops
		items.append({"id": "sim %d" % n, "in": inp, "out": {"steps": steps}})
	w.write_case("sim", SRC, items)
