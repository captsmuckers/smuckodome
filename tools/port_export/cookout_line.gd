extends RefCounted
## Golden cases: the orders, judging and serving rules of games/cookout_line/game.gd (C#:
## port/core/Modes/CookoutLine/CookRules.cs, tests: port/tests/Modes/CookoutLine/CookRulesTests.cs).
##   consts:   the tunables, ING, TIERS, SHORT, PATTY_NAME, the station layout, round_time / camera.
##   geom:     side, _slot_pos, _hatch, _belt_box, round_spawn (teams), home_dir, _seg_hits, _inside.
##   judge:    judge_kinds / _fit_order / _board_text / full_of over random boards and towers.
##   orders:   20 seeded matches: setup_round (state: the boards, belts, tray slots; the tray entities are engine
##             side) for 1..16 players and rounds 1..3, then _refill_deck and _fill_slot ops (a slot is refilled once served,
##             so the op marks it waiting first) (global RNG: seed(s)).
##   kitchen:  8 seeded rounds of belts, grill and cleanup: ingredients (fake entities) move on fixed random paths
##             (onto belts, the grill, its edge, the grass, held or not), then _tick_belts / _tick_grill /
##             _tick_cleanup per tick, with flare-ups, last call and props falling off the world.
##   serve:    16 seeded kitchens: towers (fake ingredient entities, some off the tray) on each team's trays,
##             served at either window (serve: judge, points, awards, the tray goes, or a rejection topples it),
##             tray-respawn queue, slot refills (_fill_slot when a slot's wait is over), timeout_winners and
##             round_lines after every op.
## Built from the real source with tools/port_export/_cut.gd (game.gd does not compile under --script).
##   bots_nav: the bots' pure helpers (card P4-CL-05, part): _nav (around OBST), _aim_at, _walk sequences (stuck
##             sidestep: global randf; the brain's pos / pos_t / side_t / side_dir), _grill_spot, _nearest_ing.
##   bots_crew: _bot_tray, _crew / _crew_any / _crew_role / _crew_size and _fit_order with a bot over random teams,
##             trays, bot brains, orders and ingredients (card P4-CL-05, rest).
##   trays:    6 seeded rounds of trays moving about (to the windows, the grass, away from their table, gone), towers
##             on them: _tick_trays (home after TRAY_HOME_T, respawns) and _tick_windows (serve at a hatch).
## Not here: the towers' physics (_tick_towers, snaps, leans, swipes), bots.

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://games/cookout_line/game.gd"
const SRC := "games/cookout_line/game.gd"

const CONSTS := ["COOK_T", "BURN_T", "BELT_V", "JOLT_TOPPLE", "TRAY_JOLT", "LEAN_MAX", "LEAN_TIME", "TIP_MAX_DEG", "SNAP_R",
	"SNAP_LO", "SNAP_HI", "MAX_LAYERS", "SWIPE_R", "SWIPE_CD", "LOOSE_LIFE", "BELT_STALE", "MAX_ING", "PTS_PERFECT",
	"PTS_SLOPPY", "LAST_CALL", "BURNT_LIFE", "REFILL_T", "TRAY_RESPAWN", "TRAY_HOME_T", "FLEX_DEG", "TRAY_MASS", "STEADY_P",
	"STEADY_V", "GRAB_GRACE", "SNAP_GRACE", "RELEASE_GRACE", "THROW_K", "TRAY_JOLT_HELD", "STEADY_K", "STEADY_D", "BELT_X",
	"TABLE_X", "TABLE_Z", "WIN_X", "WIN_Z", "GRATE_LO", "GRATE_HI", "BOARD_DX", "ING", "PATTY_NAME", "SHORT", "TIERS",
	"BUN", "PATTY_COL", "OBST", "BOT_TURN"]
const VARS := ["clock", "stacks", "trays", "_tray_queue", "cook", "_steam_t", "ings", "boards", "board", "decks", "belt_t",
	"belt_dt", "belt_cap", "team_pts", "burgers", "perfect_n", "t_reached", "last_call", "_flare_t", "_lean", "topples",
	"rejects", "served", "cooked", "thefts", "wrecks", "alleyoops", "drops", "burnt", "poisoned", "_board_dirty",
	"_clean_t"]
const FUNCS := ["_init", "side", "round_spawn", "home_dir", "bench_spot", "_slot_pos", "_kind", "_ent", "_stage", "_jkind",
	"_unjoin", "_free_layer", "topple", "_draw_order", "_use_board", "_fill_slot", "full_of", "_sorted", "judge_kinds",
	"tower_kinds", "_hatch", "serve", "_despawn_tray", "_belt_box", "_refill_deck", "setup_round", "_board_text",
	"timeout_winners", "round_lines", "_seg_hits", "_inside", "_fit_order", "_ing_data", "spawn_ing", "_tick_belts",
	"_clear_stale_belt", "_on_grill", "_over_grill", "_tick_grill", "_swap_patty", "_flare_up", "_tick_cleanup", "_poof_ing",
	"on_prop_fell", "_tick_trays", "_tick_windows", "_flat", "_nav", "_grill_spot", "_nearest_ing", "_aim_at", "_walk", "_bot_tray", "_crew",
	"_crew_any", "_crew_role", "_crew_size"]

const SHIMS := """
const TEAM_NAMES := ["RED", "BLUE"]


class FakeP:
	var global_position := Vector3.ZERO
	var aim_flat := Vector3(0, 0, -1)
	var peer_id := 0
	var pname := ""
	var grab_target = null
	var grab_lock := false
	var _x_log: Array = []
	func _release() -> void:
		grab_target = null
		_x_log.append(["release", peer_id])


class FakeE:
	var eid := 0
	var data := {}
	var state := 0
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var angular_velocity := Vector3.ZERO
	var global_transform: Transform3D:
		get:
			return Transform3D(Basis(), global_position)


class FakeNet:
	var players := {}
	var lab := ""


class FakeGame:
	var players_by_peer := {}
	var entities := {}
	var said: Array = []
	var _x_log: Array = []
	func announce(text: String, big := false) -> void:
		said.append([text, big])
	func fx(_k: String, _p: Vector3, _s := 1.0) -> void:
		pass
	func tape_joints() -> Array:
		return []
	func despawn(id) -> void:
		entities.erase(id)
		_x_log.append(["despawn", id])
	var _eid := 3000
	func spawn(_kind: String, where, data: Dictionary):
		_eid += 1
		var e := FakeE.new()
		e.eid = _eid
		e.data = data
		var xf: Transform3D = where if where is Transform3D else Transform3D(Basis(), where)
		e.global_position = xf.origin
		entities[e.eid] = e
		_x_log.append(["spawn", e.eid, data.kind, data.stage, [xf.origin.x, xf.origin.y, xf.origin.z],
			[xf.basis.x.x, xf.basis.x.y, xf.basis.x.z]])
		return e


var Net: FakeNet = FakeNet.new()
var game = FakeGame.new()
var round_time := 0.0
var round_left := 0.0
var cam_dist := 0.0
var cam_pitch := 0.0
var spawn_center := Vector3.ZERO
var allow_tape := false
var tape_flex_deg := 0.0
var tape_snap_load := 0.0
var phase := "play"
var round_n := 1
var teams := {}
var team_plan := {}
var _bots: Array = []
var _x_log: Array = []
var _x_tray := 700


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


func add_points(pid: int, n: float) -> void:
	_x_log.append(["points", pid, n])


func spawn_tray(t: int, slot: int):
	_x_tray += 1
	var e := FakeE.new()
	e.eid = _x_tray
	e.data = {"kind": "tray", "team": t, "slot": slot}
	e.global_position = _slot_pos(t, slot, trays[t].size())
	game.entities[e.eid] = e
	stacks[e.eid] = []
	trays[t][slot] = e.eid
	_x_log.append(["tray", t, slot, e.eid])
	return e


func _update_board_prop() -> void:
	pass


func reset_prop(prop, pos: Vector3) -> void:
	prop.global_position = pos
	prop.linear_velocity = Vector3.ZERO
	_x_log.append(["reset", prop.eid, [pos.x, pos.y, pos.z]])


func _lab_log(_txt: String) -> void:
	pass


var _tray_order := {}   # (bots: _fit_order is only exported with p = null)
var _bm := {}


"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS,
		"swaps": {"_init": [["super._init()", "pass"]],
			"spawn_ing": [[") -> Node3D:", "):"]],   # (the fakes are not nodes)
			"_swap_patty": [[") -> Node3D:", "):"], ["var n := spawn_ing", "var n = spawn_ing"]]}})
	var mode_src := c.cut("res://scripts/modes/mode.gd", {"funcs": ["players", "pname_of", "in_box"]})
	S = c.build("cookout_line", ["extends RefCounted", SHIMS, body, mode_src])
	return S != null


static func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out


static func _vv(v) -> Array:
	return Cut.v3(v)


static func _q(v: Vector3) -> Vector3:
	return (v * 32.0).round() / 32.0


static func _boards(m) -> Array:
	var out: Array = []
	for t in 2:
		var b: Array = []
		for o in m.boards[t]:
			if o.has("name"):
				b.append([o.name, o.mid, o.born])
			elif o.has("wait"):
				b.append(["wait", o.wait])
			else:
				b.append([])
		out.append(b)
	return out


func _add_body(m, pid: int, team: int, nm: String, named: bool):
	var p = m.FakeP.new()
	p.peer_id = pid
	p.pname = nm
	p._x_log = m._x_log
	m.game.players_by_peer[pid] = p
	if team >= 0:
		m.teams[pid] = team
	if named:
		m.Net.players[pid] = {"name": nm}
	return p


func _drain(m) -> Array:
	var calls: Array = m._x_log.duplicate()
	m._x_log.clear()
	for b in m.game._x_log:
		calls.append(b)
	m.game._x_log.clear()
	for s in m.game.said:
		calls.append(["say", s[0], s[1]])
	m.game.said.clear()
	return calls


func run(w) -> void:
	if not _build():
		return
	var m = S.new()
	var ing: Array = []
	for k in m.ING:
		ing.append([k, m.ING[k].name, m.ING[k].h, m.ING[k].mass])
	w.write_case("consts", SRC, [{"id": "consts", "in": {}, "out": {"cook_t": m.COOK_T, "burn_t": m.BURN_T, "belt_v": m.BELT_V,
		"jolt_topple": m.JOLT_TOPPLE, "tray_jolt": m.TRAY_JOLT, "lean_max": m.LEAN_MAX, "lean_time": m.LEAN_TIME,
		"tip_max_deg": m.TIP_MAX_DEG, "snap_r": m.SNAP_R, "snap_lo": m.SNAP_LO, "snap_hi": m.SNAP_HI, "max_layers": m.MAX_LAYERS,
		"swipe_r": m.SWIPE_R, "swipe_cd": m.SWIPE_CD, "loose_life": m.LOOSE_LIFE, "belt_stale": m.BELT_STALE,
		"max_ing": m.MAX_ING, "pts_perfect": m.PTS_PERFECT, "pts_sloppy": m.PTS_SLOPPY, "last_call": m.LAST_CALL,
		"burnt_life": m.BURNT_LIFE, "refill_t": m.REFILL_T, "tray_respawn": m.TRAY_RESPAWN, "tray_home_t": m.TRAY_HOME_T,
		"flex_deg": m.FLEX_DEG, "tray_mass": m.TRAY_MASS, "steady_p": m.STEADY_P, "steady_v": m.STEADY_V,
		"grab_grace": m.GRAB_GRACE, "snap_grace": m.SNAP_GRACE, "release_grace": m.RELEASE_GRACE, "throw_k": m.THROW_K,
		"tray_jolt_held": m.TRAY_JOLT_HELD, "steady_k": m.STEADY_K, "steady_d": m.STEADY_D, "belt_x": m.BELT_X,
		"table_x": m.TABLE_X, "table_z": m.TABLE_Z, "win_x": m.WIN_X, "win_z": m.WIN_Z, "grate_lo": _vv(m.GRATE_LO),
		"grate_hi": _vv(m.GRATE_HI), "board_dx": m.BOARD_DX, "ing": ing, "patty_name": m.PATTY_NAME, "short": m.SHORT,
		"tiers": m.TIERS, "round_time": m.round_time, "cam_dist": m.cam_dist, "cam_pitch": m.cam_pitch,
		"spawn_center": _vv(m.spawn_center), "allow_tape": m.allow_tape, "tape_flex_deg": m.tape_flex_deg,
		"tape_snap_load": m.tape_snap_load}}])

	var g := RandomNumberGenerator.new()
	g.seed = 8086
	var items: Array = []
	for t in 2:
		items.append({"id": "side %d" % t, "in": {"kind": "side", "t": t}, "out": {"side": m.side(t), "hatch": m._hatch(t).map(func(v): return _vv(v)),
			"belt": m._belt_box(t).map(func(v): return _vv(v)), "bench": _vv(m.bench_spot(null))}})
		for n in range(1, 5):
			for slot in n:
				items.append({"id": "slot t=%d n=%d s=%d" % [t, n, slot], "in": {"kind": "slot", "t": t, "n": n, "slot": slot},
					"out": {"pos": _vv(m._slot_pos(t, slot, n))}})
	for k in 60:
		m = S.new()
		var roster: Array = []
		for j in g.randi_range(0, 10):
			var pid := 20 + j
			var team := g.randi_range(0, 1) if g.randf() < 0.9 else -1
			var body := g.randf() < 0.85
			if body:
				_add_body(m, pid, team, "", false)
			elif team >= 0:
				m.teams[pid] = team
			roster.append([pid, team, body])
		var pid := 20 + g.randi_range(0, 12)
		var i := g.randi_range(0, 9)
		var from := _q(Vector3(g.randf_range(-12, 12), 1, g.randf_range(-6, 8)))
		var pos: Vector3 = m.round_spawn(pid, i)
		items.append({"id": "spawn#%d" % k, "in": {"kind": "spawn", "roster": roster, "pid": pid, "i": i, "from": _vv(from)},
			"out": {"pos": _vv(pos), "teams": _pairs(m.teams), "home": _vv(m.home_dir(int(m.teams[pid]), from))}})
	for k in 300:
		var a := Vector2(g.randf_range(-3, 3), g.randf_range(-3, 3))
		var b := Vector2(g.randf_range(-3, 3), g.randf_range(-3, 3))
		if k % 20 == 0:
			b = Vector2(a.x, b.y)   # vertical segment
		if k % 20 == 1:
			b = Vector2(b.x, a.y)
		var c := Vector2(g.randf_range(-1, 1), g.randf_range(-1, 1))
		var h := Vector2(g.randf_range(0.1, 1.5), g.randf_range(0.1, 1.5))
		items.append({"id": "seg#%d" % k, "in": {"kind": "seg", "a": Cut.v2(a), "b": Cut.v2(b), "c": Cut.v2(c), "h": Cut.v2(h)},
			"out": {"hits": m._seg_hits(a, b, c, h), "inside": m._inside(a, c, h)}})
	w.write_case("geom", SRC, items)

	items = []
	var all_kinds := ["bun_b", "bun_t", "patty", "cheese", "lettuce", "tomato", "pickle", "raw", "burnt"]
	for k in 400:
		m = S.new()
		var bd: Array = []
		for i in g.randi_range(0, 4):
			var r := g.randf()
			if r < 0.75:
				var tier: Array = m.TIERS[g.randi_range(0, 2)]
				var o: Array = tier[g.randi_range(0, tier.size() - 1)]
				bd.append({"name": o[0], "mid": o[1], "born": snappedf(g.randf_range(0.0, 60.0), 0.001) if g.randf() < 0.8 else 5.0})
			elif r < 0.9:
				bd.append({"wait": snappedf(g.randf_range(0.0, 60.0), 0.01)})
			else:
				bd.append({})
		m.boards[0] = bd
		m._use_board(0)
		var tower: Array = []
		var named: Array = bd.filter(func(o): return o.has("name"))
		var roll := g.randf()
		if roll < 0.4 and not named.is_empty():
			tower = m.full_of(named[g.randi_range(0, named.size() - 1)]).duplicate()
			if g.randf() < 0.4 and tower.size() > 3:
				var i := g.randi_range(1, tower.size() - 3)
				var tmp = tower[i]
				tower[i] = tower[i + 1]
				tower[i + 1] = tmp
			if g.randf() < 0.15:
				tower[g.randi_range(0, tower.size() - 1)] = ["raw", "burnt"][g.randi_range(0, 1)]
			if g.randf() < 0.3:
				tower = tower.slice(0, g.randi_range(0, tower.size()))
		else:
			for j in g.randi_range(0, 6):
				tower.append(all_kinds[g.randi_range(0, all_kinds.size() - 1)])
		var bt: Array = []
		for o in bd:
			if o.has("name"):
				bt.append([o.name, o.mid, o.born])
			elif o.has("wait"):
				bt.append(["wait", o.wait])
			else:
				bt.append([])
		var r: Dictionary = m.judge_kinds(tower)
		items.append({"id": "judge#%d" % k, "in": {"board": bt, "tower": tower},
			"out": {"res": r.res, "pts": r.pts, "slot": r.slot, "fit": m._fit_order(tower), "text": m._board_text(0)}})
	w.write_case("judge", SRC, items)

	items = []
	for sc in 20:
		items.append(_orders(g, sc))
	w.write_case("orders", SRC, items)

	items = []
	for sc in 16:
		items.append(_serve(g, sc))
	w.write_case("serve", SRC, items)

	items = []
	for sc in 8:
		items.append(_kitchen(g, sc))
	w.write_case("kitchen", SRC, items)

	items = []
	for sc in 6:
		items.append(_trays(g, sc))
	w.write_case("trays", SRC, items)

	w.write_case("bots_nav", SRC, _bots_nav(g))
	w.write_case("bots_crew", SRC, _bots_crew(g))


func _bots_crew(g: RandomNumberGenerator) -> Array:
	var items: Array = []
	var kinds := ["patty", "bun_b", "bun_t", "cheese", "lettuce", "tomato", "pickle"]
	for k in 150:
		var m = S.new()
		var roster: Array = []
		for j in g.randi_range(1, 10):
			var pid := 30 + g.randi_range(0, 30)
			if m.game.players_by_peer.has(pid):
				continue
			var team := g.randi_range(0, 1)
			var p = _add_body(m, pid, team, "C%d" % pid, false)
			p.global_position = _q(Vector3(g.randf_range(-14, 14), 1.0, g.randf_range(-9, 9)))
			var bot := g.randf() < 0.7
			if bot:
				m._bm[pid] = {"ban": {}}
			roster.append([pid, team, _vv(p.global_position), bot])
		var eid := 700
		var trs: Array = [[], []]
		for t in 2:
			for j in g.randi_range(0, 3):
				eid += 1
				if g.randf() < 0.15:
					m.trays[t].append(-1)
					trs[t].append(-1)
					continue
				var e = m.FakeE.new()
				e.eid = eid
				e.data = {"kind": "tray", "team": t, "slot": j}
				m.game.entities[eid] = e
				m.trays[t].append(eid)
				trs[t].append(eid)
		m.round_n = g.randi_range(1, 3)
		m.boards = [[], []]
		var bd: Array = [[], []]
		for t in 2:
			for i in 3:
				var tier: Array = m.TIERS[g.randi_range(0, 2)]
				var o: Array = tier[g.randi_range(0, tier.size() - 1)]
				var born := snappedf(g.randf_range(0.0, 30.0), 0.25)
				m.boards[t].append({"name": o[0], "mid": o[1], "born": born})
				bd[t].append([o[0], o[1], born])
		var orders: Array = []
		for t in 2:
			for id in m.trays[t]:
				if id >= 0 and g.randf() < 0.4:
					var o: Dictionary = m.boards[t][g.randi_range(0, 2)]
					m._tray_order[id] = o.name
					orders.append([id, o.name])
		var ents: Array = []
		for j in g.randi_range(0, 8):
			var e = m.FakeE.new()
			e.eid = 3000 + j
			var kd: String = kinds[g.randi_range(0, kinds.size() - 1)]
			e.data = {"kind": kd}
			e.state = 1 if kd == "patty" else 0
			e.global_position = _q(Vector3(g.randf_range(-14, 14), g.randf_range(0.2, 1.5), g.randf_range(-9, 9)))
			e.set_meta("grabbers", 0)
			m.game.entities[e.eid] = e
			m.ings[e.eid] = 0.0
			ents.append([e.eid, kd, e.state, _vv(e.global_position)])
		var out: Array = []
		for r in roster:
			var pid: int = r[0]
			var tray = m._bot_tray(pid)
			var tower: Array = []
			var named: Array = m.boards[m.team_of(pid)]
			var full: Array = m.full_of(named[g.randi_range(0, 2)])
			tower = full.slice(0, g.randi_range(0, full.size()))
			if g.randf() < 0.2:
				tower.append(kinds[g.randi_range(0, kinds.size() - 1)])
			var fit: Array = m._fit_order(tower, m.game.players_by_peer[pid])
			out.append([pid, tray.eid if tray != null else -1, m._crew(pid, tray), m._crew_role(pid, tray), m._crew_size(pid, tray),
				tower, fit])
		var any: Array = []
		for t in 2:
			for id in m.trays[t]:
				var tr = m._ent(id)
				any.append([id, m._crew_any(tr) if tr != null else -9])
		items.append({"id": "crew#%d" % k, "in": {"roster": roster, "trays": trs, "round_n": m.round_n, "boards": bd, "orders": orders,
			"ents": ents, "towers": out.map(func(x): return x[5])}, "out": {"per": out.map(func(x): return [x[0], x[1], x[2], x[3], x[4], x[6]]),
			"any": any}})
	return items


func _bots_nav(g: RandomNumberGenerator) -> Array:
	var m = S.new()
	var items: Array = []
	for k in 400:
		var a := _q(Vector3(g.randf_range(-15, 15), 1.0, g.randf_range(-9, 9)))
		var b := _q(Vector3(g.randf_range(-15, 15), g.randf_range(0.5, 1.5), g.randf_range(-9, 9)))
		items.append({"id": "nav#%d" % k, "in": {"kind": "nav", "a": _vv(a), "b": _vv(b)}, "out": {"way": _vv(m._nav(a, b))}})
	for k in 200:
		var p = m.FakeP.new()
		p.global_position = _q(Vector3(g.randf_range(-15, 15), 1.0, g.randf_range(-9, 9)))
		var at := _q(Vector3(g.randf_range(-15, 15), g.randf_range(0, 3), g.randf_range(-9, 9)))
		var b: int = [0, 2, 4, 8, 6, 12][g.randi_range(0, 5)]
		var d: Dictionary = m._aim_at(p, at, b)
		items.append({"id": "aim#%d" % k, "in": {"kind": "aim", "p": _vv(p.global_position), "at": _vv(at), "b": b},
			"out": {"m": Cut.v2(d.m), "a": _vv(d.a), "b": d.b}})
	for k in 12:
		var s := 6500 + k
		seed(s)
		var p = m.FakeP.new()
		p.global_position = _q(Vector3(g.randf_range(-12, 12), 1.0, g.randf_range(-8, 8)))
		p.aim_flat = _q(Vector3(g.randf_range(-1, 1), 0, g.randf_range(-1, 1)))
		var t0 := snappedf(g.randf_range(0.0, 50.0), 1.0 / 64.0)
		var bm := {"pos": p.global_position, "pos_t": t0, "side_t": 0.0}
		var start := _vv(p.global_position)
		var ops: Array = []
		var outs: Array = []
		var t := t0
		for j in 90:
			t += 1.0 / 60.0
			if g.randf() < 0.7:
				p.global_position = _q(p.global_position + Vector3(g.randf_range(-0.03, 0.03), 0, g.randf_range(-0.03, 0.03)))
			var to = _q(Vector3(g.randf_range(-14, 14), 1.0, g.randf_range(-9, 9))) if j % 30 == 0 or ops.is_empty() else ops[-1][2]
			if to is Array:
				to = Vector3(to[0], to[1], to[2])
			var stop: float = [0.0, 0.1, 0.3][j % 3]
			var face := Vector3.ZERO if g.randf() < 0.7 else Vector3(1, 0, 0)
			p.grab_target = null if g.randf() < 0.8 else RefCounted.new()
			var d: Dictionary = m._walk(p, bm, t, to, stop, face)
			ops.append([t, _vv(p.global_position), _vv(to), stop, _vv(face), p.grab_target != null])
			outs.append({"m": Cut.v2(d.m), "a": _vv(d.a), "b": d.b, "bm": [_vv(bm.pos), bm.pos_t, bm.side_t, float(bm.get("side_dir", 1.0))]})
		p.grab_target = null
		items.append({"id": "walk#%d seed=%d" % [k, s], "in": {"kind": "walk", "seed": s, "start": start, "aim_flat": _vv(p.aim_flat), "t0": t0,
			"ops": ops}, "out": {"steps": outs}})
	for k in 200:
		m = S.new()
		m.clock = snappedf(g.randf_range(0.0, 60.0), 0.25)
		var ents: Array = []
		var kinds := ["patty", "bun_b", "bun_t", "cheese", "lettuce", "tomato", "pickle"]
		for j in g.randi_range(0, 10):
			var e = m.FakeE.new()
			e.eid = 3000 + j
			var kd: String = kinds[g.randi_range(0, kinds.size() - 1)]
			e.data = {"kind": kd}
			e.state = g.randi_range(0, 2) if kd == "patty" else 0
			var r := g.randf()
			if r < 0.3:
				e.global_position = _q(Vector3(g.randf_range(-1.8, 1.8), g.randf_range(0.9, 1.4), g.randf_range(-0.9, 0.9)))
			elif r < 0.5:
				e.global_position = _q(Vector3(m.side(g.randi_range(0, 1)) * m.BELT_X + g.randf_range(-0.5, 0.5), 1.2, g.randf_range(-9, -2)))
			else:
				e.global_position = _q(Vector3(g.randf_range(-16, 16), g.randf_range(-1, 2), g.randf_range(-10, 10)))
			if g.randf() < 0.1:
				e.set_meta("on_tray", 1)
			e.set_meta("grabbers", 1 if g.randf() < 0.1 else 0)
			e.set_meta("from", g.randi_range(-1, 1))
			if g.randf() < 0.3:
				e.set_meta("placed_by", 30 + g.randi_range(0, 3))
			if g.randf() < 0.5:
				e.set_meta("last_toucher", 30 + g.randi_range(0, 3))
			m.game.entities[e.eid] = e
			m.ings[e.eid] = 0.0
			ents.append([e.eid, kd, e.state, _vv(e.global_position), e.has_meta("on_tray"), e.get_meta("grabbers"), e.get_meta("from"),
				int(e.get_meta("placed_by", 0)), int(e.get_meta("last_toucher", 0))])
		var p = m.FakeP.new()
		p.peer_id = 30 + g.randi_range(0, 3)
		var team := g.randi_range(0, 1)
		m.teams[p.peer_id] = team
		p.global_position = _q(Vector3(g.randf_range(-14, 14), 1.0, g.randf_range(-9, 9)))
		var ban := {}
		for id in m.ings:
			if g.randf() < 0.1:
				ban[id] = m.clock + g.randf_range(-3.0, 3.0)
		var kind: String = kinds[g.randi_range(0, kinds.size() - 1)]
		var stage := g.randi_range(-1, 2)
		var own := g.randf() < 0.3
		var mine: int = 0 if g.randf() < 0.7 else p.peer_id
		var best = m._nearest_ing(p, kind, stage, {"ban": ban}, own, mine)
		items.append({"id": "ing#%d" % k, "in": {"kind": "ing", "clock": m.clock, "ents": ents, "pid": p.peer_id, "team": team,
			"p": _vv(p.global_position), "ban": _pairs(ban), "want": kind, "stage": stage, "own": own, "mine": mine},
			"out": {"eid": best.eid if best != null else -1, "spots": [_vv(m._grill_spot(0)), _vv(m._grill_spot(1))]}})
	return items


func _tstate(m) -> Dictionary:
	var trs: Array = []
	for t in 2:
		for id in m.trays[t]:
			var tr = m.game.entities.get(id)
			if tr != null:
				trs.append([id, _vv(tr.global_position), float(tr.get_meta("away_t", 0.0)), float(tr.get_meta("nojudge", 0.0)), tr.state])
	var st: Array = []
	for k in m.stacks:
		st.append([k, m.stacks[k].duplicate()])
	return {"trays": m.trays.duplicate(true), "tray_ents": trs, "stacks": st, "queue": m._tray_queue.duplicate(true),
		"topples": m.topples.duplicate(), "team_pts": m.team_pts.duplicate(), "rejects": m.rejects.duplicate(), "boards": _boards(m)}


func _trays(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var s := 6400 + sc
	seed(s)
	var n := g.randi_range(2, 12)
	var roster := _roster(m, g, n)
	m.round_n = g.randi_range(1, 3)
	var r0: int = m.round_n
	m.setup_round(m.round_n)
	var steps: Array = [{"calls": _drain(m), "state": _tstate(m)}]
	var ops: Array = []
	var next_eid := 5000
	var kinds := ["bun_b", "bun_t", "patty", "cheese", "lettuce", "tomato", "pickle"]
	var nops := 600
	for k in nops:
		var op: Array
		var roll := g.randf()
		var live: Array = []
		for t in 2:
			for id in m.trays[t]:
				if m.game.entities.has(id):
					live.append(id)
		if roll < 0.005 and not live.is_empty():
			var id: int = live[g.randi_range(0, live.size() - 1)]
			op = ["gone", id]
			m.game.entities.erase(id)
		elif roll < 0.02 and not live.is_empty():
			var id: int = live[g.randi_range(0, live.size() - 1)]
			var tr = m.game.entities[id]
			var named: Array = []
			m._use_board(g.randi_range(0, 1))
			for o in m.board:
				if o.has("name"):
					named.append(o)
			var tower: Array = []
			if not named.is_empty() and g.randf() < 0.6:
				tower = m.full_of(named[g.randi_range(0, named.size() - 1)]).duplicate()
			else:
				for j in g.randi_range(1, 5):
					tower.append(kinds[g.randi_range(0, kinds.size() - 1)])
			var layers: Array = []
			var list: Array = []
			for j in tower.size():
				next_eid += 1
				var e = m.FakeE.new()
				e.eid = next_eid
				e.data = {"kind": tower[j]}
				e.state = 1 if tower[j] == "patty" else 0
				e.global_position = _q(tr.global_position + Vector3(0, 0.1 * (j + 1), 0))
				e.set_meta("on_tray", id)
				m.game.entities[e.eid] = e
				m.ings[e.eid] = m.clock
				list.append(e.eid)
				layers.append([e.eid, tower[j], e.state, _vv(e.global_position)])
			m.stacks[id] = list
			tr.state = list.size()
			op = ["tower", id, layers]
		else:
			var dt := 1.0 / 60.0 if g.randf() < 0.8 else g.randf_range(0.05, 0.5)
			var moves: Array = []
			for id in live:
				var tr = m.game.entities[id]
				var r := g.randf()
				if r < 0.004:
					var w := g.randi_range(0, 1)
					var hb: Array = m._hatch(w)
					tr.global_position = _q(Vector3(g.randf_range(hb[0].x, hb[1].x), g.randf_range(hb[0].y, hb[1].y), g.randf_range(hb[0].z, hb[1].z)))
				elif r < 0.03:
					tr.global_position = _q(Vector3(g.randf_range(-14, 14), g.randf_range(0.1, 0.6), g.randf_range(-9, 9)))
				elif r < 0.04:
					tr.global_position = _q(tr.global_position + Vector3(g.randf_range(-3, 3), 0, g.randf_range(-3, 3)))
				tr.set_meta("grabbers", 1 if g.randf() < 0.002 else 0)
				tr.set_meta("last_toucher", 30 + g.randi_range(0, n - 1))
				tr.linear_velocity = _q(Vector3(g.randf_range(-4, 4), 0, g.randf_range(-4, 4)))
				for lid in m.stacks.get(id, []):
					var le = m.game.entities.get(lid)
					if le != null:
						le.global_position = tr.global_position + Vector3(0, 0.1, 0)
				moves.append([id, _vv(tr.global_position), tr.get_meta("grabbers"), tr.get_meta("last_toucher"), _vv(tr.linear_velocity)])
			op = ["tick", dt, moves]
			m.clock += dt
			for t in 2:
				for i in m.boards[t].size():
					if m.boards[t][i].has("wait") and m.clock >= float(m.boards[t][i].wait):
						m._fill_slot(t, i)
			m._tick_trays()
			m._tick_windows()
		ops.append(op)
		var st := {"calls": _drain(m)}
		if op[0] != "tick" or k % 40 == 0 or k == nops - 1:
			st["state"] = _tstate(m)
		steps.append(st)
	return {"id": "trays#%d seed=%d players=%d round=%d" % [sc, s, n, r0], "in": {"seed": s, "roster": roster, "round_n": r0, "ops": ops},
		"out": {"steps": steps}}


func _kstate(m) -> Dictionary:
	var ents: Array = []
	for eid in m.game.entities:
		var e = m.game.entities[eid]
		if e.data.get("kind", "") == "tray":
			continue
		ents.append([eid, e.data.kind, e.state, _vv(e.global_position), _vv(e.linear_velocity), e.has_meta("held_now"),
			int(e.get_meta("placed_by", 0)), int(e.get_meta("last_toucher", 0)), int(e.get_meta("from", -9)),
			float(e.get_meta("born", -1.0))])
	return {"ents": ents, "ings": _pairs(m.ings), "cook": _pairs(m.cook), "steam": _pairs(m._steam_t),
		"decks": m.decks.duplicate(true), "belt_t": m.belt_t.duplicate(), "cooked": _pairs(m.cooked), "burnt": _pairs(m.burnt),
		"clean_t": m._clean_t, "clock": m.clock}


func _kitchen(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var s := 6300 + sc
	seed(s)
	var n := g.randi_range(2, 12)
	var roster := _roster(m, g, n)
	m.round_n = g.randi_range(1, 3)
	var r0: int = m.round_n
	m.setup_round(m.round_n)
	var steps: Array = [{"calls": _drain(m), "state": _kstate(m)}]
	var ops: Array = []
	var nops := g.randi_range(120, 200)
	for k in nops:
		var op: Array
		var roll := g.randf()
		var ids: Array = []
		for eid in m.game.entities:
			if m.game.entities[eid].data.get("kind", "") != "tray":
				ids.append(eid)
		if roll < 0.01:
			op = ["flare"]
			m._flare_up()
		elif roll < 0.015:
			op = ["last_call"]
			m.last_call = not m.last_call
		elif roll < 0.025 and not ids.is_empty():
			op = ["fell", ids[g.randi_range(0, ids.size() - 1)]]
			m.on_prop_fell(m.game.entities[op[1]])
		else:
			var dt := 1.0 / 60.0 if g.randf() < 0.4 else g.randf_range(0.05, 0.6)
			var moves: Array = []
			for eid in ids:
				if g.randf() < 0.75:
					continue   # (most things just sit there this tick)
				var e = m.game.entities[eid]
				var r := g.randf()
				if r < 0.08:
					var bt := g.randi_range(0, 1)
					e.global_position = _q(Vector3(m.side(bt) * m.BELT_X + g.randf_range(-0.6, 0.6), g.randf_range(0.8, 1.8), g.randf_range(-9.3, -2.6)))
				elif r < 0.2:
					e.global_position = _q(Vector3(g.randf_range(-1.7, 1.7), g.randf_range(0.9, 1.4), g.randf_range(-0.9, 0.9)))
				elif r < 0.25:
					e.global_position = _q(Vector3(g.randf_range(-2.4, 2.4), g.randf_range(0.8, 2.7), g.randf_range(-1.6, 1.6)))
				elif r < 0.3:
					e.global_position = _q(Vector3(g.randf_range(-14, 14), g.randf_range(0.1, 2.0), g.randf_range(-9, 9)))
				e.linear_velocity = _q(Vector3(g.randf_range(-2, 2), g.randf_range(-2, 2), g.randf_range(-2, 2)))
				var held := 1 if g.randf() < 0.1 else 0
				e.set_meta("grabbers", held)
				if g.randf() < 0.05:
					e.set_meta("last_toucher", 30 + g.randi_range(0, n - 1))
				if g.randf() < 0.01:
					e.set_meta("on_tray", 1)
				elif e.has_meta("on_tray") and g.randf() < 0.3:
					e.remove_meta("on_tray")
				moves.append([eid, _vv(e.global_position), _vv(e.linear_velocity), held, int(e.get_meta("last_toucher", 0)),
					e.has_meta("on_tray")])
			op = ["tick", dt, moves]
			m.clock += dt
			m._tick_belts(dt)
			m._tick_grill(dt)
			m._tick_cleanup(dt)
		ops.append(op)
		var st := {"calls": _drain(m)}
		if op[0] != "tick" or k % 25 == 0 or k == nops - 1:
			st["state"] = _kstate(m)
		steps.append(st)
	return {"id": "kitchen#%d seed=%d players=%d round=%d" % [sc, s, n, r0], "in": {"seed": s, "roster": roster, "round_n": r0, "ops": ops},
		"out": {"steps": steps}}


func _roster(m, g: RandomNumberGenerator, n: int) -> Array:
	var roster: Array = []
	for j in n:
		var pid := 30 + j
		var team := j % 2 if g.randf() < 0.9 else g.randi_range(0, 1)
		var named := g.randf() < 0.7
		var nm := "Cook%d" % g.randi_range(0, 99)
		_add_body(m, pid, team, nm, named)
		roster.append([pid, team, nm, named])
	return roster


func _state(m) -> Dictionary:
	var st: Array = []
	for k in m.stacks:
		st.append([k, m.stacks[k].duplicate()])
	return {"boards": _boards(m), "decks": m.decks.duplicate(true), "belt_t": m.belt_t.duplicate(), "belt_dt": m.belt_dt.duplicate(),
		"belt_cap": m.belt_cap.duplicate(), "trays": m.trays.duplicate(true), "stacks": st, "queue": m._tray_queue.duplicate(true),
		"team_pts": m.team_pts.duplicate(), "burgers": m.burgers.duplicate(), "perfect_n": m.perfect_n.duplicate(),
		"t_reached": m.t_reached.duplicate(), "topples": m.topples.duplicate(), "rejects": m.rejects.duplicate(),
		"served": _pairs(m.served), "thefts": _pairs(m.thefts), "alleyoops": _pairs(m.alleyoops), "poisoned": _pairs(m.poisoned),
		"wrecks": _pairs(m.wrecks), "drops": _pairs(m.drops), "ings": _pairs(m.ings), "cook": _pairs(m.cook),
		"flare_t": m._flare_t, "dirty": m._board_dirty, "timeout": m.timeout_winners(), "lines": m.round_lines()}


func _orders(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var s := 6100 + sc
	seed(s)
	var n := g.randi_range(0, 16)
	var extra := g.randi_range(0, 4)
	var roster := _roster(m, g, n)
	for j in extra:
		m._bots.append(900 + j)
	m.round_n = g.randi_range(1, 3)
	var r0: int = m.round_n
	m.clock = 0.0
	m.setup_round(m.round_n)
	var steps: Array = [{"calls": _drain(m), "state": _state(m)}]
	var ops: Array = []
	for k in 30:
		var op: Array
		m.clock = snappedf(m.clock + g.randf_range(0.0, 5.0), 1.0 / 64.0)
		var t := g.randi_range(0, 1)
		if g.randf() < 0.5:
			op = ["deck", t, m.clock]
			m._refill_deck(t)
		else:
			var i := g.randi_range(0, m.boards[t].size() - 1)
			op = ["fill", t, i, m.clock]
			m.boards[t][i] = {"wait": m.clock}   # (as after a serve: the game only refills a served slot)
			m._fill_slot(t, i)
		if g.randf() < 0.1:
			m.round_n = g.randi_range(1, 3)
			op.append(m.round_n)
		ops.append(op)
		steps.append({"calls": _drain(m), "state": _state(m)})
	return {"id": "orders#%d seed=%d players=%d bots=%d" % [sc, s, n, extra],
		"in": {"seed": s, "roster": roster, "bots": extra, "round_n": r0, "ops": ops},
		"out": {"steps": steps}}


func _serve(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var s := 6200 + sc
	seed(s)
	var n := g.randi_range(2, 12)
	var roster := _roster(m, g, n)
	m.round_n = g.randi_range(1, 3)
	m.setup_round(m.round_n)
	var r0: int = m.round_n
	var steps: Array = [{"calls": _drain(m), "state": _state(m)}]
	var ops: Array = []
	var next_eid := 2000
	var kinds := ["bun_b", "bun_t", "patty", "cheese", "lettuce", "tomato", "pickle"]
	for k in 40:
		var op: Array
		m.clock = snappedf(m.clock + g.randf_range(0.0, 2.0), 1.0 / 64.0)
		var roll := g.randf()
		# refill boards whose wait is over, and respawn queued trays (what round_tick / _tick_trays do)
		var fills: Array = []
		for t in 2:
			for i in m.boards[t].size():
				if m.boards[t][i].has("wait") and m.clock >= float(m.boards[t][i].wait):
					fills.append([t, i])
					m._fill_slot(t, i)
		for q in m._tray_queue.duplicate():
			if m.clock >= float(q[0]):
				m._tray_queue.erase(q)
				if m.trays[q[1]][q[2]] < 0:
					m.spawn_tray(q[1], q[2])
		# build a tower on a random tray
		var t := g.randi_range(0, 1)
		var slot := g.randi_range(0, m.trays[t].size() - 1)
		var tid: int = m.trays[t][slot]
		if tid < 0:
			op = ["none", m.clock, fills]
			ops.append(op)
			steps.append({"calls": _drain(m), "state": _state(m)})
			continue
		var tray = m.game.entities[tid]
		var tower: Array = []
		if roll < 0.6:
			m._use_board(g.randi_range(0, 1))
			var named: Array = m.board.filter(func(o): return o.has("name"))
			if not named.is_empty():
				tower = m.full_of(named[g.randi_range(0, named.size() - 1)]).duplicate()
			if g.randf() < 0.3 and tower.size() > 3:
				var i := g.randi_range(1, tower.size() - 3)
				var tmp = tower[i]
				tower[i] = tower[i + 1]
				tower[i + 1] = tmp
		else:
			for j in g.randi_range(0, 6):
				tower.append(kinds[g.randi_range(0, kinds.size() - 1)])
		var layers: Array = []
		var list: Array = []
		for j in tower.size():
			next_eid += 1
			var e = m.FakeE.new()
			e.eid = next_eid
			var kd: String = tower[j]
			var stage := 0
			if kd == "patty":
				stage = 1 if g.randf() < 0.8 else g.randi_range(0, 2)
			e.data = {"kind": kd}
			e.state = stage | (4 if g.randf() < 0.3 else 0)
			var off := Vector3(0, 0.1 * (j + 1), 0)
			if g.randf() < 0.08:
				off.x = 0.7
			e.global_position = _q(tray.global_position + off)
			e.linear_velocity = _q(Vector3(g.randf_range(-1, 1), g.randf_range(-1, 1), g.randf_range(-1, 1)))
			e.set_meta("on_tray", tid)
			e.set_meta("nograb", true)
			e.set_meta("taped", 1)
			m.game.entities[e.eid] = e
			m.ings[e.eid] = m.clock
			if stage > 0:
				m.cook[e.eid] = snappedf(g.randf_range(0.0, 14.0), 0.25)
			list.append(e.eid)
			layers.append([e.eid, kd, e.state, _vv(e.global_position), _vv(e.linear_velocity), m.cook.get(e.eid, -1.0)])
		m.stacks[tid] = list
		tray.state = list.size()
		var holder := -1
		if g.randf() < 0.3:
			holder = 30 + g.randi_range(0, n - 1)
			m.game.players_by_peer[holder].grab_target = tray
		tray.set_meta("grabbers", 1 if holder >= 0 else 0)
		var who := 0 if g.randf() < 0.15 else 30 + g.randi_range(0, n - 1)
		tray.set_meta("last_toucher", who)
		tray.linear_velocity = _q(Vector3(g.randf_range(-5, 5), g.randf_range(-1, 1), g.randf_range(-5, 5)))
		var w := g.randi_range(0, 1)
		op = ["serve", m.clock, fills, t, slot, layers, holder, who, _vv(tray.linear_velocity), w]
		var r: Dictionary = m.serve(tray, w)
		for pid in m.game.players_by_peer:
			m.game.players_by_peer[pid].grab_target = null
		var ents: Array = []
		for eid in list:
			var e = m.game.entities.get(eid)
			if e != null:
				ents.append([eid, e.state, _vv(e.linear_velocity), _vv(e.angular_velocity), e.has_meta("on_tray"),
					e.has_meta("nograb"), int(e.get_meta("taped", -1))])
			else:
				ents.append([eid])
		var tr = m.game.entities.get(tid)
		var trs: Array = [tid] if tr == null else [tid, tr.state, _vv(tr.linear_velocity), float(tr.get_meta("nojudge", 0.0))]
		# leftover layers (a rejection drops them off the tray): clean them up so the next ops stay simple
		for eid in list:
			if m.game.entities.has(eid):
				m.game.entities.erase(eid)
				m.ings.erase(eid)
				m.cook.erase(eid)
		ops.append(op)
		steps.append({"calls": _drain(m), "res": [r.res, r.pts, r.slot], "ents": ents, "tray": trs, "state": _state(m)})
	return {"id": "serve#%d seed=%d players=%d" % [sc, s, n], "in": {"seed": s, "roster": roster, "round_n": r0, "ops": ops},
		"out": {"steps": steps}}
