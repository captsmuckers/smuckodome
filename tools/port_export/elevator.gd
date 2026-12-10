extends RefCounted
## Golden cases: the pure layer of scripts/modes/elevator.gd (C#: port/core/Modes/Elevator/ElevatorRules*.cs, tests:
## port/tests/Modes/Elevator/ElevatorRules{A,B,C}Tests.cs). PHASE4 cards P4-ELV-01..03.
##  A (ELV-01) consts:   the tunables.
##             geo:      grid_for, settings, _set_grid (half, cam_dist, rail_def), min_tiles, _spawn_spots,
##                       spawn_point, _cap_pos, _tile_local, _tile_at under a tilted platform_xf, _on_platform,
##                       _mid_d, events_for, floor_time, schedule_s.
##             gates:    doom_ready, doom_free, _active_events, comeback_open over random states.
##             draws:    _pick_tile and _next_event after seed(n) (the global generator).
##  B (ELV-02) winner:   _check_winner / _win over random end states.
##             tilt:     _move_platform over scripted rider positions (weight tilt, event tilt, the platform pose,
##                       dot, gauge, needle, rails, counterweight, slide forces, balance award).
##             tiles:    _tick_tiles (crack schedule, crack countdown -> drop, trap doors, lava) after seed(n).
##             overtime: _start_overtime + _tick_overtime (cracks, the "closest" win) after seed(n).
##             freefall: _start_freefall + _tick_freefall (drift tilts, the SLAM) after seed(n).
##  C (ELV-03) sessions: whole rides through the real _tick with scripted riders, falls, slaps, pies and DOOM
##                       presses; every engine call in order, the state every few ticks.
##             hazards:  _tick_hazards with grease / wind / bounce / beam / lava / uncles set up directly.
##             end:      hud, finish_order, results_text (+ awards) over random end states.
## _event's 19 hijink bodies are engine work (card P4-ELV-07): the exporter keeps its real head (the pick, the
## substitutions, the bookkeeping) and replaces the `match e:` with a recorded ["event", e]. The tile re-skin
## (_reskin) and tile flags (_flag) are recorded too, not run (engine).
## Built from the real source with tools/port_export/_cut.gd (elevator.gd does not compile under --script).

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://scripts/modes/elevator.gd"
const SRC := "scripts/modes/elevator.gd"

const CONSTS := ["EVENTS", "TILT_PER_M", "TILT_MAX", "TILT_ALL", "SAFE_DEG", "SLIDE", "BALCONY", "BALCONY_W", "FLOORS",
	"TILE", "CRACK_TIME", "START_DELAY", "DEMO_TIME", "FREEFALL_TIME", "SETTLE_TIME", "CW_POS", "TILE_COL", "CRACK_COL",
	"LAVA_COL", "GAUGE_POS", "DIAL_POS", "GAUGE_R", "DOOM_X", "DOOM_NAMES", "DOOM_POOLS", "DOOM_CD", "DOOM_SHARED_CD",
	"MAX_ACTIVE", "OT_MAX", "OT_CRACK", "SLAP_KEEP", "KO_CREDIT", "COMEBACK_HITS", "LAVA_WARN", "LAVA_ON", "TRAP_WARN",
	"TRAP_OPEN", "BEAM_TIME"]
const VARS := ["grid", "half", "floors", "floor_n", "floor_t", "platform_xf", "tiles", "tile_state", "tile_crack_t",
	"frame", "dot", "gauge_ball", "needle", "counterweight", "rails", "rail_def", "rail_drop", "rail_gone", "tilt",
	"tilt_target", "tilt_t", "grease_t", "norail_t", "wind_t", "wind_dir", "alive", "started_with", "_begun", "_t",
	"event_name", "weight_tilt", "overweight_t", "_pie_t", "_cracks_due", "_crack_at", "_bag", "freefall_t", "landed",
	"settle_t", "speed", "first_off", "balance_s", "tile_drops", "demo", "_demo_step", "_dummy", "seesaw_t",
	"seesaw_axis", "bounce_t", "_bounce_next", "beam", "beam_t", "beam_axis", "beam_dir", "trap_t", "trap_tiles",
	"lava_t", "lava_tiles", "_lava_cd", "_uncles", "doom_caps", "doom_cd", "doom_presses", "comeback_hits", "came_back",
	"doom_shared", "_ev_until", "winner", "overtime", "ot_t", "_ot_crack", "_starters", "_fell_t", "_last_on", "_last_hit",
	"knocked_off", "_end_why", "_lab_noevents", "_lab_events", "_lab_recent", "_lab_floor", "_last_pos", "_ot_d",
	"_fell_floor"]
const FUNCS := ["grid_for", "settings", "_set_grid", "min_tiles", "_spawn_spots", "spawn_point", "server_start",
	"_cap_pos", "_build_platform", "_tile_part", "_cracked_parts", "_tile_local", "_tile_at", "_on_platform",
	"_balcony_spot", "on_player_fell", "_riders", "_tick", "_check_winner", "_mid_d", "_win", "_start_overtime",
	"_tick_overtime", "on_slap", "events_for", "_tick_demo", "_send_dummy_to_balcony", "_move_platform", "_tick_tiles",
	"intact_tiles", "_pick_tile", "_crack", "_drop_tile", "_set_grease", "_tick_hazards", "_start_freefall",
	"_tick_freefall", "_next_event", "_standing", "_tick_hecklers", "_active_events", "doom_ready", "doom_free",
	"button_enabled", "on_button", "press_doom", "comeback_open", "heckler_hit", "hud", "finish_order", "results_text",
	"_floor_of", "schedule_s", "floor_time"]

const SHIMS := """
class FakeEnt:
	var eid := 0
	var tag := ""
	var global_transform := Transform3D()
	var global_position: Vector3:
		get:
			return global_transform.origin
		set(v):
			global_transform.origin = v
	var linear_velocity := Vector3.ZERO
	var mass := 60.0
	var freeze := false
	var rigid := false
	var net_flags := 0
	var is_player := false
	var peer_id := 0
	var pname := ""
	var eliminated := false
	var benched := false
	var vehicle = null
	var gravity_scale := 1.0
	var button_mask := -1
	var quiet := false
	var _log: Array = []
	func set_slippery(on: bool) -> void:
		_log.append(["slip", tag, on])
	func apply_central_force(v: Vector3) -> void:
		if not quiet:
			_log.append(["force", tag, [v.x, v.y, v.z]])
	func apply_central_impulse(v: Vector3) -> void:
		_log.append(["imp", tag, [v.x, v.y, v.z]])
	func knock(t: float) -> void:
		_log.append(["knock", tag, t])


class FakeNet:
	var lab := ""
	var players := {}
	var dedicated := true
	func is_bot(_pid: int) -> bool:
		return false
	func my_id() -> int:
		return 1


class FakeButtons:
	var _log: Array = []
	func set_led(_a: String, bid: String, text: String, _c: Color) -> void:
		_log.append(["led", bid, text])
	func flash(pid: int, _a: String, bid: String, text: String, _t: float) -> void:
		_log.append(["flash", pid, bid, text])


class FakeGame:
	var players_by_peer := {}
	var entities := {}
	var hud = null
	var mk = null
	var rec := false
	var _next := 100
	var _log: Array = []
	func spawn(kind: String, where, data := {}):
		var e = mk.new()
		_next += 1
		e.eid = _next
		e._log = _log
		e.tag = "prop" if kind == "prop" else "kin"
		e.global_transform = where if where is Transform3D else Transform3D(Basis(), where)
		e.rigid = kind == "prop"
		e.freeze = data.has("life") or data.get("frozen", false)
		e.mass = float(data.get("mass", 1.0))
		entities[e.eid] = e
		if rec:
			var o: Vector3 = e.global_transform.origin
			_log.append(["spawn", kind, [o.x, o.y, o.z], str(data.get("model", "")), e.mass])
		return e
	func despawn(eid: int) -> void:
		var e = entities.get(eid)
		if rec:
			_log.append(["despawn", e.tag if e != null else "?"])
		entities.erase(eid)
	func announce(text: String, big := false) -> void:
		_log.append(["say", text, big])
	func fx(k: String, p: Vector3, s := 1.0) -> void:
		_log.append(["fx", k, [p.x, p.y, p.z], s])
	func sfx(k: String, _p: Vector3, _v := 1.0, pitch := 1.0) -> void:
		_log.append(["sfx", k, pitch])


var Net: FakeNet = FakeNet.new()
var game: FakeGame = FakeGame.new()
var buttons: FakeButtons = FakeButtons.new()
var title := "MODE"
var blurb := ""
var kill_y := -12.0
var cam_offset := Vector3.ZERO
var cam_fixed := false
var cam_dist := 7.5
var cam_pitch := -22.0
var cam_focus := Vector3.ZERO
var spawn_center := Vector3.ZERO
var lab_tl: Array = []
var lab_m := {}
var pie_hits := {}
var awarded: Array = []
var award_detail := {}


func respawn(p, where = null) -> void:
	game._log.append(["respawn", p.tag, [where.x, where.y, where.z]])
	p.global_position = where   # (mode.gd respawn: the body is there at once, at rest)
	p.linear_velocity = Vector3.ZERO


func stock_pies(_at: Vector3, n := 4, _spread := 3.0) -> void:
	game._log.append(["pies", n])


func _reskin(i: int, parts: Array) -> void:
	var c: Color = parts[0].color
	game._log.append(["reskin", i, "crack" if c == CRACK_COL else ("lava" if c == LAVA_COL else "tile")])


func _flag(i: int, on: bool) -> void:
	game._log.append(["flag", i, on])


func _x_ev(e: String) -> void:
	game._log.append(["event", e])
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS, "swaps": {
		"_move_platform": [["not (n is RigidBody3D)", "not n.rigid"]]}})
	# _event: the real head; the 19 hijink bodies are engine work (recorded, not run)
	var ev := c.need(Cut.func_src(FileAccess.get_file_as_string(PATH), "_event"), "func _event")
	var cut_at := ev.find("\tmatch e:")
	if cut_at < 0:
		c.err += "no 'match e:' in _event; "
	ev = ev.substr(0, cut_at) + "\t_x_ev(e)\n\treturn e"
	var mode_src := c.cut("res://scripts/modes/mode.gd", {"funcs": ["players", "pname_of", "top_of", "bump", "is_bot_id",
		"award", "note", "note_all"]})
	S = c.build("elevator", ["extends RefCounted", SHIMS, body, ev, mode_src])
	return S != null


# ------------------------------------------------------------------ helpers

static func _v(v: Vector3) -> Array:
	return Cut.v3(v)


static func _xf(x: Transform3D) -> Array:
	return [_v(x.basis.x), _v(x.basis.y), _v(x.basis.z), _v(x.origin)]


static func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		var v = d[k]
		if v is Vector3:
			v = _v(v)
		elif v is Array:
			v = v.duplicate()
		out.append([k, v])
	return out


func _drain(m) -> Array:
	var calls: Array = m.game._log.duplicate(true)
	m.game._log.clear()
	return calls


func _q(g: RandomNumberGenerator, a: float, b: float) -> float:
	return roundf(g.randf_range(a, b) * 64.0) / 64.0


## A fresh mode with `n` riders (pids 2.., names) spawned on the platform. The log is on after set-up.
func _mode(n: int, floors_n := 10, demo := true):
	var m = S.new()
	m.title = "ELEVATOR OF DOOM"   # (_init, engine side)
	m.game.mk = m.FakeEnt
	m.buttons._log = m.game._log
	m._set_grid(m.grid_for(n))
	m.floors = floors_n
	m.floor_n = floors_n
	m.demo = demo
	m.server_start()
	for i in m.tiles.size():
		m.tiles[i].tag = "tile%d" % i
	for k in n:
		_player(m, 2 + k, true)
	m.game.rec = true
	m.game._log.clear()
	return m


func _player(m, pid: int, rider: bool):
	var p = m.FakeEnt.new()
	p.eid = pid
	p.tag = "p%d" % pid
	p.is_player = true
	p.set_meta("is_player", true)
	p.rigid = true
	p.peer_id = pid
	p.pname = "Rider%d" % pid
	p.mass = 60.0
	p._log = m.game._log
	m.game.players_by_peer[pid] = p
	m.game.entities[pid] = p
	if rider:
		var sp: Vector3 = m.spawn_point(pid, pid - 2)
		p.global_position = sp
		m.alive[pid] = true
	else:
		p.eliminated = true
		p.global_position = m.BALCONY + Vector3(0, 1.2, 0.3)
	return p


func _players_in(m) -> Array:
	var out: Array = []
	for pid in m.game.players_by_peer:
		var p = m.game.players_by_peer[pid]
		out.append([pid, _v(p.global_position), _v(p.linear_velocity), p.eliminated, p.mass])
	return out


func run(w) -> void:
	if not _build():
		return
	_case_consts(w)
	_case_geo(w)
	_case_gates(w)
	_case_draws(w)
	_case_winner(w)
	_case_tilt(w)
	_case_tiles(w)
	_case_overtime(w)
	_case_freefall(w)
	_case_sessions(w)
	_case_hazards(w)
	_case_end(w)


# ------------------------------------------------------------------ A

func _case_consts(w) -> void:
	var m = S.new()
	var out := {}
	for c in CONSTS:
		var v = m.get(c)
		if v is Vector3:
			v = _v(v)
		elif v is Color:
			v = [v.r, v.g, v.b, v.a]
		out[c] = v
	w.write_case("consts", SRC, [{"id": "consts", "in": {}, "out": out}])


func _case_geo(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 1806
	var items: Array = []
	var gf: Array = []
	for n in range(0, 18):
		gf.append(S.grid_for(n))
	var rows: Array = []
	for r in S.settings():
		rows.append(r)
	items.append({"id": "grid_for+settings", "in": {}, "out": {"grid_for": gf, "settings": rows,
		"events_for": range(0, 12).map(func(k): return [S.events_for(k, 1), S.events_for(k, 6), S.events_for(k, 7), S.events_for(k, 16)])}})
	for gr in [4, 5, 6, 7]:
		var m = S.new()
		m._set_grid(gr)
		var rd: Array = []
		for r in m.rail_def:
			rd.append([_v(r[0]), _v(r[1])])
		var spawns: Array = []
		for idx in 20:
			spawns.append(_v(m.spawn_point(idx + 2, idx)))
		var locs: Array = []
		for i in gr * gr:
			locs.append(_v(m._tile_local(i)))
		# _tile_at under tilted, shaken platforms
		var at: Array = []
		for k in 60:
			var e := Vector3(g.randf_range(-0.45, 0.45), 0, g.randf_range(-0.45, 0.45)) if k % 4 != 0 else Vector3.ZERO
			var sh := Vector3(g.randf_range(-0.05, 0.05), g.randf_range(-0.05, 0.05), g.randf_range(-0.05, 0.05))
			m.platform_xf = Transform3D(Basis.from_euler(e), sh)
			var p := Vector3(g.randf_range(-m.half - 1, m.half + 1), g.randf_range(-0.5, 2.0), g.randf_range(-m.half - 1, m.half + 1))
			at.append([_v(e), _v(sh), _v(p), m._tile_at(p), _xf(m.platform_xf)])
		var onp: Array = []
		for k in 40:
			var p := Vector3(g.randf_range(-m.half - 0.6, m.half + 0.6), g.randf_range(-1.0, 2.5), g.randf_range(-m.half - 0.6, m.half + 0.6))
			onp.append([_v(p), m._on_platform(p), m._on_platform(p, 1.3)])
		var mid: Array = []
		for k in 10:
			var pid := 2 + k
			if k % 3 != 0:
				m._last_pos[pid] = Vector3(g.randf_range(-4, 4), 1.0, g.randf_range(-4, 4))
			mid.append([pid, _v(m._last_pos.get(pid, Vector3.ZERO)) if m._last_pos.has(pid) else null, m._mid_d(pid)])
		items.append({"id": "grid %d" % gr, "in": {"grid": gr, "mid_pos": mid.map(func(r): return [r[0], r[1]])},
			"out": {"half": m.half, "cam_dist": m.cam_dist, "rail_def": rd, "min_tiles": m.min_tiles(),
				"spots": m._spawn_spots().map(func(v): return _v(v)), "spawn": spawns, "local": locs,
				"cap": [_v(m._cap_pos(0, false)), _v(m._cap_pos(1, true)), _v(m._cap_pos(2, false))],
				"tile_at": at, "on_platform": onp, "mid_d": mid.map(func(r): return r[2])}})
	for fl in [6, 10, 14]:
		for demo in [true, false]:
			var m = S.new()
			m.floors = fl
			m.demo = demo
			var ft: Array = []
			for k in range(0, fl + 1):
				ft.append(m.floor_time(k))
			items.append({"id": "schedule floors=%d demo=%s" % [fl, demo], "in": {"floors": fl, "demo": demo},
				"out": {"schedule_s": m.schedule_s(), "floor_time": ft}})
	w.write_case("geo", SRC, items)


func _case_gates(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 1174
	var items: Array = []
	for c in 300:
		var m = S.new()
		m.floors = [6, 10, 14][g.randi_range(0, 2)]
		m._begun = g.randf() < 0.85
		m.floor_n = g.randi_range(-1, m.floors)
		m.freefall_t = -1.0 if g.randf() < 0.7 else _q(g, -0.5, 3.0)
		m.landed = g.randf() < 0.15
		m.winner = 0 if g.randf() < 0.85 else 3
		m._t = _q(g, 0, 90)
		m.doom_cd = [0.0 if g.randf() < 0.6 else _q(g, 0, 12), 0.0 if g.randf() < 0.6 else _q(g, 0, 12), 0.0 if g.randf() < 0.6 else _q(g, 0, 12)]
		m.doom_shared = 0.0 if g.randf() < 0.6 else _q(g, 0, 8)
		for k in g.randi_range(0, 5):
			m._ev_until.append(_q(g, m._t - 6, m._t + 6))
		for k in g.randi_range(0, 4):
			m.alive[2 + k] = true
		var pids := [2, 3, 4, 5, 6]
		for pid in pids:
			if g.randf() < 0.6:
				m._starters[pid] = true
			if g.randf() < 0.2:
				m.came_back[pid] = true
		items.append({"id": "gates#%d" % c, "in": {"floors": m.floors, "begun": m._begun, "floor_n": m.floor_n,
			"freefall_t": m.freefall_t, "landed": m.landed, "winner": m.winner, "t": m._t, "doom_cd": m.doom_cd.duplicate(),
			"doom_shared": m.doom_shared, "ev_until": m._ev_until.duplicate(), "alive": m.alive.keys(),
			"starters": m._starters.keys(), "came_back": m.came_back.keys()},
			"out": {"ready": m.doom_ready(), "free": [m.doom_free(0), m.doom_free(1), m.doom_free(2)],
				"active": m._active_events(), "comeback": pids.map(func(p): return m.comeback_open(p))}})
	w.write_case("gates", SRC, items)


func _rand_tiles(m, g: RandomNumberGenerator, p_gone := 0.25) -> void:
	for i in m.tile_state.size():
		var r := g.randf()
		m.tile_state[i] = 0 if r > p_gone else (2 if r < p_gone * 0.6 else 1)


func _case_draws(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 841
	var items: Array = []
	for c in 200:
		var n := g.randi_range(1, 16)
		var m = _mode(n)
		_rand_tiles(m, g, [0.0, 0.3, 0.7, 0.95][c % 4])
		m.overtime = g.randf() < 0.3
		for pid in m.game.players_by_peer:
			var p = m.game.players_by_peer[pid]
			p.global_position = Vector3(_q(g, -m.half - 0.5, m.half + 0.5), 1.0, _q(g, -m.half - 0.5, m.half + 0.5))
		var s := 1000 + c
		seed(s)
		var picks: Array = []
		for k in 6:
			picks.append(m._pick_tile())
		items.append({"id": "pick#%d n=%d grid=%d" % [c, n, m.grid], "in": {"n": n, "seed": s, "tile_state": m.tile_state.duplicate(),
			"overtime": m.overtime, "players": _players_in(m)}, "out": {"intact": m.intact_tiles(), "picks": picks}})
	for c in 40:
		var m = S.new()
		var s := 5000 + c
		var pre := g.randi_range(0, 4)
		seed(s)
		var seq: Array = []
		for k in 45:
			var e: String = m._next_event()
			m.event_name = e if (k + pre) % 5 != 0 else m.event_name
			seq.append([e, m._bag.size()])
		items.append({"id": "bag#%d seed=%d" % [c, s], "in": {"seed": s, "pre": pre}, "out": {"seq": seq}})
	w.write_case("draws", SRC, items)


# ------------------------------------------------------------------ B

func _case_winner(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 569
	var items: Array = []
	for c in 300:
		var n := g.randi_range(1, 8)
		var m = _mode(n)
		m._begun = g.randf() < 0.9
		m.started_with = g.randi_range(1, n)
		m.landed = g.randf() < 0.3
		m.settle_t = -1.0 if g.randf() < 0.6 else _q(g, -0.5, 2.5)
		m._t = _q(g, 10, 90)
		m.floor_n = g.randi_range(0, 10)
		m.alive.clear()
		for pid in m.game.players_by_peer:
			var r := g.randf()
			if r < 0.35:
				m.alive[pid] = true
			elif r < 0.9:
				m._fell_t[pid] = m._t - [0.0, 0.005, 1.0, 3.0][g.randi_range(0, 3)]
			if g.randf() < 0.8:
				m._last_pos[pid] = Vector3(_q(g, -3, 3), 1.0, _q(g, -3, 3))
		if g.randf() < 0.15:
			m._fell_t[99] = m._t   # gone from the game
		var inp := {"n": n, "begun": m._begun, "started_with": m.started_with, "landed": m.landed, "settle_t": m.settle_t,
			"t": m._t, "floor_n": m.floor_n, "alive": m.alive.keys(), "fell_t": _pairs(m._fell_t), "last_pos": _pairs(m._last_pos)}
		m._check_winner()
		items.append({"id": "winner#%d" % c, "in": inp, "out": {"winner": m.winner, "why": m._end_why, "calls": _drain(m)}})
	w.write_case("winner", SRC, items)


## Ticks of _move_platform: rider positions/masses and the event state are set from the script before every tick.
func _case_tilt(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 692
	var items: Array = []
	for c in 30:
		var n := g.randi_range(1, 12)
		var m = _mode(n, [6, 10, 14][c % 3], c % 2 == 0)
		m._begun = g.randf() < 0.9
		m.floor_n = g.randi_range(0, m.floors)
		m.floor_t = _q(g, 0, 9)
		m.speed = _q(g, 0, 50)
		m._demo_step = g.randi_range(0, 4)
		m.rail_gone = g.randi_range(-1, 3)
		m.freefall_t = -1.0 if g.randf() < 0.8 else 1.5
		m.landed = g.randf() < 0.1
		m.overtime = g.randf() < 0.15
		m._t = _q(g, 0, 60)
		if g.randf() < 0.3:
			m.seesaw_t = _q(g, 0.2, 3.0)
			m.seesaw_axis = Vector3.RIGHT if g.randf() < 0.5 else Vector3.BACK
		if g.randf() < 0.3:
			m.tilt_target = Vector3(_q(g, -0.3, 0.3), 0, _q(g, -0.3, 0.3))
			m.tilt_t = _q(g, 0.0, 2.0)
		if g.randf() < 0.2:
			m.grease_t = _q(g, 0.2, 3)
		if g.randf() < 0.2:
			m.overweight_t = _q(g, 0.2, 3)
		if g.randf() < 0.2:
			m.settle_t = _q(g, 0.2, 2.5)
		if g.randf() < 0.2:
			m.norail_t = _q(g, 0.2, 3)
		var dummy := g.randf() < 0.2
		if dummy:
			m._dummy = m.game.spawn("prop", Vector3(m.half - 0.55, 1.0, 0), {"mass": 110.0})
		var inp := {"n": n, "floors": m.floors, "demo": m.demo, "begun": m._begun, "floor_n": m.floor_n, "floor_t": m.floor_t,
			"speed": m.speed, "demo_step": m._demo_step, "rail_gone": m.rail_gone, "freefall_t": m.freefall_t, "landed": m.landed,
			"overtime": m.overtime, "t": m._t, "seesaw_t": m.seesaw_t, "seesaw_axis": _v(m.seesaw_axis), "tilt_target": _v(m.tilt_target),
			"tilt_t": m.tilt_t, "grease_t": m.grease_t, "overweight_t": m.overweight_t, "settle_t": m.settle_t, "norail_t": m.norail_t,
			"dummy": dummy}
		m.game._log.clear()
		var ticks: Array = []
		var steps: Array = []
		for k in 25:
			var dt: float = [1.0 / 60.0, 0.1, 0.25][g.randi_range(0, 2)]
			for pid in m.game.players_by_peer:
				var p = m.game.players_by_peer[pid]
				p.global_position = Vector3(_q(g, -m.half - 0.4, m.half + 0.4), _q(g, -0.7, 1.4) if g.randf() < 0.2 else 1.0, _q(g, -m.half - 0.4, m.half + 0.4))
				p.mass = [60.0, 60.0, 90.0][g.randi_range(0, 2)]
				p.eliminated = g.randf() < 0.1
				p.vehicle = null if g.randf() < 0.95 else 1
			if dummy:
				m._dummy.global_position = Vector3(_q(g, 0, m.half + 0.3), 1.0, _q(g, -1, 1))
			ticks.append({"dt": dt, "players": _players_in(m).map(func(r): return r + [m.game.players_by_peer[r[0]].vehicle != null]),
				"dummy": _v(m._dummy.global_position) if dummy else null})
			m._t += dt
			m._move_platform(dt)
			steps.append({"calls": _drain(m), "weight_tilt": _v(m.weight_tilt), "tilt": _v(m.tilt), "tilt_target": _v(m.tilt_target),
				"tilt_t": m.tilt_t, "seesaw_t": m.seesaw_t, "overweight_t": m.overweight_t, "norail_t": m.norail_t,
				"platform": _xf(m.platform_xf), "dot": _xf(m.dot.global_transform), "gauge": _v(m.gauge_ball.global_position),
				"needle": _xf(m.needle.global_transform), "rail_drop": m.rail_drop.duplicate(),
				"rails": m.rails.map(func(r): return _v(r.global_transform.origin)), "cw": _xf(m.counterweight.global_transform),
				"balance": _pairs(m.balance_s)})
		inp["ticks"] = ticks
		items.append({"id": "tilt#%d n=%d" % [c, n], "in": inp, "out": {"steps": steps}})
	w.write_case("tilt", SRC, items)


func _case_tiles(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 761
	var items: Array = []
	for c in 30:
		var n := g.randi_range(1, 12)
		var m = _mode(n)
		var e := Vector3(_q(g, -0.3, 0.3), 0, _q(g, -0.3, 0.3))
		m.platform_xf = Transform3D(Basis.from_euler(e), Vector3(_q(g, -0.05, 0.05), 0, 0))
		_rand_tiles(m, g, 0.2)
		for i in m.tile_state.size():
			if m.tile_state[i] == 1:
				m.tile_crack_t[i] = _q(g, 0.05, 1.8)
			if m.tile_state[i] == 2:
				m.tiles[i] = null
		m.overtime = g.randf() < 0.2
		m._t = _q(g, 0, 60)
		m._cracks_due = g.randi_range(0, 3)
		m._crack_at = -1.0 if g.randf() < 0.2 else m._t + _q(g, -0.5, 1.5)
		if g.randf() < 0.4:
			m.trap_t = _q(g, 0, 3.5)
			for i in m.tile_state.size():
				if m.tile_state[i] == 0 and g.randf() < 0.2:
					m.tile_state[i] = 3
					m.trap_tiles.append(i)
		if g.randf() < 0.4:
			m.lava_t = _q(g, 0, 4.4)
			for i in m.tile_state.size():
				if m.tile_state[i] == 0 and g.randf() < 0.2:
					m.tile_state[i] = 4
					m.lava_tiles.append(i)
		for pid in m.game.players_by_peer:
			var p = m.game.players_by_peer[pid]
			p.global_position = Vector3(_q(g, -m.half, m.half), 1.0, _q(g, -m.half, m.half))
		var s := 2000 + c
		var inp := {"n": n, "euler": _v(e), "origin": _v(m.platform_xf.origin), "tile_state": m.tile_state.duplicate(),
			"crack_t": m.tile_crack_t.duplicate(), "overtime": m.overtime, "t": m._t, "cracks_due": m._cracks_due,
			"crack_at": m._crack_at, "trap_t": m.trap_t, "trap_tiles": m.trap_tiles.duplicate(), "lava_t": m.lava_t,
			"lava_tiles": m.lava_tiles.duplicate(), "players": _players_in(m), "seed": s}
		seed(s)
		var steps: Array = []
		for k in 40:
			var dt := 0.1
			m._t += dt
			m._tick_tiles(dt)
			steps.append({"calls": _drain(m), "tile_state": m.tile_state.duplicate(), "crack_t": m.tile_crack_t.duplicate(),
				"cracks_due": m._cracks_due, "crack_at": m._crack_at, "trap_t": m.trap_t, "trap_tiles": m.trap_tiles.duplicate(),
				"lava_t": m.lava_t, "lava_tiles": m.lava_tiles.duplicate(), "drops": _pairs(m.tile_drops),
				"xf": _tile_xfs(m)})
		items.append({"id": "tiles#%d n=%d" % [c, n], "in": inp, "out": {"steps": steps}})
	w.write_case("tiles", SRC, items)


## The transforms of the tiles that are not plain floor (cracked, trap, lava) and of tile 0.
static func _tile_xfs(m) -> Array:
	var out: Array = []
	for i in m.tiles.size():
		if m.tiles[i] != null and (i == 0 or m.tile_state[i] != 0):
			out.append([i, _xf(m.tiles[i].global_transform)])
	return out


func _case_overtime(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 604
	var items: Array = []
	for c in 40:
		var n := g.randi_range(2, 12)
		var m = _mode(n)
		var e := Vector3(_q(g, -0.2, 0.2), 0, _q(g, -0.2, 0.2))
		m.platform_xf = Transform3D(Basis.from_euler(e), Vector3(0, _q(g, -0.03, 0.03), 0))
		m._begun = true
		m.started_with = n
		m._t = _q(g, 60, 90)
		_rand_tiles(m, g, 0.3)
		for pid in m.game.players_by_peer:
			var p = m.game.players_by_peer[pid]
			p.global_position = Vector3(_q(g, -m.half, m.half), 1.0, _q(g, -m.half, m.half))
		var s := 3000 + c
		var inp := {"n": n, "euler": _v(e), "origin": _v(m.platform_xf.origin), "tile_state": m.tile_state.duplicate(),
			"t": m._t, "players": _players_in(m), "seed": s}
		seed(s)
		m._start_overtime()
		var start := {"calls": _drain(m), "overtime": m.overtime, "ot_t": m.ot_t, "ot_crack": m._ot_crack, "norail_t": m.norail_t}
		var steps: Array = []
		var k := 0
		while k < 90 and m.winner == 0:
			var dt := 0.25
			m._t += dt
			m._tick_overtime(dt)
			steps.append({"calls": _drain(m), "ot_t": m.ot_t, "ot_crack": m._ot_crack, "norail_t": m.norail_t,
				"tile_state": m.tile_state.duplicate(), "winner": m.winner, "why": m._end_why})
			k += 1
		items.append({"id": "overtime#%d n=%d" % [c, n], "in": inp, "out": {"start": start, "steps": steps}})
	w.write_case("overtime", SRC, items)


func _case_freefall(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 947
	var items: Array = []
	for c in 30:
		var n := g.randi_range(1, 8)
		var m = _mode(n)
		var s := 4000 + c
		seed(s)
		m._start_freefall()
		var start := {"calls": _drain(m), "freefall_t": m.freefall_t, "speed": m.speed,
			"gs": m._riders().map(func(p): return p.gravity_scale)}
		var steps: Array = []
		var k := 0
		var dt: float = [1.0 / 60.0, 0.1][c % 2]
		while k < 400 and m.freefall_t > 0.0:
			m._tick_freefall(dt)
			steps.append({"calls": _drain(m), "freefall_t": m.freefall_t, "landed": m.landed, "settle_t": m.settle_t,
				"speed": m.speed, "tilt_target": _v(m.tilt_target), "tilt_t": m.tilt_t})
			k += 1
		items.append({"id": "freefall#%d n=%d" % [c, n], "in": {"n": n, "seed": s, "dt": dt}, "out": {"start": start, "steps": steps,
			"gs": m._riders().map(func(p): return p.gravity_scale)}})
	w.write_case("freefall", SRC, items)


# ------------------------------------------------------------------ C

func _state(m) -> Dictionary:
	return {"floor_n": m.floor_n, "floor_t": m.floor_t, "speed": m.speed, "begun": m._begun, "started_with": m.started_with,
		"alive": m.alive.keys(), "winner": m.winner, "why": m._end_why, "overtime": m.overtime, "ot_t": m.ot_t,
		"freefall_t": m.freefall_t, "landed": m.landed, "settle_t": m.settle_t, "tile_state": m.tile_state.duplicate(),
		"cracks_due": m._cracks_due, "crack_at": m._crack_at, "rail_gone": m.rail_gone, "weight_tilt": _v(m.weight_tilt),
		"tilt": _v(m.tilt), "demo_step": m._demo_step, "doom_cd": m.doom_cd.duplicate(), "doom_shared": m.doom_shared,
		"pie_t": m._pie_t, "balance": _pairs(m.balance_s), "drops": _pairs(m.tile_drops), "first_off": m.first_off,
		"knocked_off": _pairs(m.knocked_off), "comeback_hits": _pairs(m.comeback_hits), "came_back": m.came_back.keys(),
		"event_name": m.event_name, "bag": m._bag.duplicate(), "norail_t": m.norail_t, "rail_drop": m.rail_drop.duplicate(),
		"ev_until": m._ev_until.duplicate(), "doom_presses": _pairs(m.doom_presses), "fell_t": _pairs(m._fell_t),
		"fell_floor": _pairs(m._fell_floor), "last_pos": _pairs(m._last_pos), "lab_recent": m._lab_recent,
		"masks": m.players().map(func(p): return p.button_mask), "platform": _xf(m.platform_xf)}


func _case_sessions(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 479
	var items: Array = []
	for c in 12:
		var n: int = [2, 3, 4, 6, 8, 12, 16, 1, 5, 3, 7, 4][c]
		var fl: int = [6, 10, 14][c % 3]
		var demo := c % 4 != 1
		var m = _mode(n, fl, demo)
		var hecklers: Array = []
		if c % 3 == 0:
			hecklers.append(_player(m, 40, false).peer_id)   # joined out (a heckler from the start)
			m.game._log.clear()
		var s := 6000 + c
		var p_fall: float = [0.0007, 0.0015, 0.003][c % 3]
		var dt := 0.1
		var ticks: Array = []
		var steps: Array = []
		var rider_ids: Array = m.game.players_by_peer.keys()
		seed(s)
		var k := 0
		while k < 1500 and m.winner == 0 and not (m._begun and m.alive.is_empty()):
			var op := {"dt": dt}
			# scripted riders: random spots on the floor (the server reads them), some fall, slaps, pies, DOOM presses
			var fell: Array = []
			var moved: Array = []   # only the bodies that moved this tick are written
			for pid in rider_ids:
				var p = m.game.players_by_peer[pid]
				p.quiet = true
				var was_on: bool = p.global_position.y > 0.0 and p.global_position.y < 1.5
				if m.alive.has(pid):
					if k > 5 and g.randf() < p_fall * (3.0 if m.overtime else 1.0):
						fell.append(pid)
						p.global_position = Vector3(_q(g, -m.half, m.half), -3.5, _q(g, -m.half, m.half))
						moved.append(pid)
					elif k == 0 or not was_on or g.randf() < 0.25:
						p.global_position = Vector3(_q(g, -m.half + 0.2, m.half - 0.2), 1.0, _q(g, -m.half + 0.2, m.half - 0.2))
						p.linear_velocity = Vector3(_q(g, -2, 2), _q(g, -1, 1), _q(g, -2, 2))
						moved.append(pid)
				elif was_on or p.global_position.y < 0.0 or k == 0:
					p.global_position = m.BALCONY + Vector3(_q(g, -4, 4), 1.2, 0.3)
					p.linear_velocity = Vector3.ZERO
					moved.append(pid)
			if m._dummy != null:
				m._dummy.global_position += Vector3(0.6, -0.5, 0) * dt
			op["players"] = moved.map(func(pid): return [pid, _v(m.game.players_by_peer[pid].global_position), _v(m.game.players_by_peer[pid].linear_velocity)])
			op["dummy"] = _v(m._dummy.global_position) if m._dummy != null else null
			var pre: Array = []
			for pid in fell:
				m.on_player_fell(m.game.players_by_peer[pid])
			if not fell.is_empty():
				op["fell"] = fell
			if m.alive.size() >= 2 and g.randf() < 0.05:
				var ks: Array = m.alive.keys()
				var a: int = ks[g.randi_range(0, ks.size() - 1)]
				var b: int = ks[g.randi_range(0, ks.size() - 1)]
				op["slap"] = [a, b]
				var bp = m.game.players_by_peer[b]
				m.on_slap(m.game.players_by_peer[a], bp)
				pre.append(["vel", b, _v(bp.linear_velocity)])
			var outs: Array = []
			for pid in rider_ids:
				if not m.alive.has(pid):
					outs.append(pid)
			if not outs.is_empty() and g.randf() < 0.06:
				var h: int = outs[g.randi_range(0, outs.size() - 1)]
				op["pie"] = h
				m.heckler_hit(h)
			if not outs.is_empty() and g.randf() < 0.05:
				var h: int = outs[g.randi_range(0, outs.size() - 1)]
				var bi := g.randi_range(0, 2)
				var ok: bool = m.button_enabled(h, "doom%d" % bi)
				op["doom"] = [h, bi, ok]
				if ok:
					m.on_button(h, "doom%d" % bi)
			pre.append_array(_drain(m))
			m._tick(dt)
			ticks.append(op)
			var st := {"pre": pre, "calls": _drain(m)}
			if k % 25 == 0 or not st.calls.filter(func(cl): return cl[0] in ["say", "event", "respawn", "reskin"]).is_empty() or not pre.is_empty():
				st["state"] = _state(m)
			steps.append(st)
			k += 1
		items.append({"id": "session#%d n=%d floors=%d demo=%s" % [c, n, fl, demo],
			"in": {"n": n, "floors": fl, "demo": demo, "hecklers": hecklers, "seed": s, "ticks": ticks},
			"out": {"steps": steps, "final": _state(m)}})
	w.write_case("sessions", SRC, items)


func _case_hazards(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 894
	var items: Array = []
	for c in 30:
		var n := g.randi_range(1, 10)
		var m = _mode(n)
		var e := Vector3(_q(g, -0.3, 0.3), 0, _q(g, -0.3, 0.3))
		m.platform_xf = Transform3D(Basis.from_euler(e), Vector3(0, 0, _q(g, -0.03, 0.03)))
		m._t = _q(g, 0, 60)
		var inp := {"n": n, "euler": _v(e), "origin": _v(m.platform_xf.origin), "t": m._t}
		if g.randf() < 0.4:
			m.grease_t = _q(g, 0.1, 3)
		if g.randf() < 0.4:
			m.wind_t = _q(g, 0.1, 3)
			var a := g.randf_range(0, TAU)
			m.wind_dir = Vector3(cos(a), 0, sin(a))
		if g.randf() < 0.4:
			m.bounce_t = _q(g, 0.1, 3)
			m._bounce_next = _q(g, 0, 1.1)
		if g.randf() < 0.4:
			m.beam_t = _q(g, 0, 4)
			m.beam_axis = g.randi_range(0, 1)
			m.beam_dir = 1.0 if g.randf() < 0.5 else -1.0
			m.beam = m.game.spawn("kinematic", Vector3.ZERO, {})
			m.beam.tag = "beam"
		if g.randf() < 0.5:
			m.lava_t = _q(g, 0, 4.4)
			for i in m.tile_state.size():
				if g.randf() < 0.3:
					m.tile_state[i] = 4
					m.lava_tiles.append(i)
		var uncles := g.randi_range(0, 2) if g.randf() < 0.4 else 0
		for k in uncles:
			var u = m.game.spawn("prop", Vector3(_q(g, -2, 2), 1.0, _q(g, -2, 2)), {"mass": 150.0})
			u.tag = "uncle%d" % k
			m._uncles.append(u)
		inp.merge({"grease_t": m.grease_t, "wind_t": m.wind_t, "wind_dir": _v(m.wind_dir), "bounce_t": m.bounce_t,
			"bounce_next": m._bounce_next, "beam_t": m.beam_t, "beam_axis": m.beam_axis, "beam_dir": m.beam_dir,
			"beam": m.beam != null, "lava_t": m.lava_t, "lava_tiles": m.lava_tiles.duplicate(), "tile_state": m.tile_state.duplicate()})
		var s := 7000 + c
		inp["seed"] = s
		seed(s)
		m.game._log.clear()
		var ticks: Array = []
		var steps: Array = []
		for k in 30:
			var dt := 0.1
			for pid in m.game.players_by_peer:
				var p = m.game.players_by_peer[pid]
				p.global_position = Vector3(_q(g, -m.half, m.half), _q(g, 0.2, 1.6), _q(g, -m.half, m.half))
				p.linear_velocity = Vector3(_q(g, -1, 1), _q(g, -3, 2), _q(g, -1, 1))
			var us: Array = []
			for u in m._uncles:
				u.global_position = Vector3(_q(g, -3, 3), _q(g, 0.5, 2.0), _q(g, -3, 3))
				u.linear_velocity = Vector3(_q(g, -1, 1), 0, _q(g, -1, 1))
				us.append([_v(u.global_position), _v(u.linear_velocity)])
			ticks.append({"dt": dt, "players": _players_in(m), "uncles": us})
			m._t += dt
			m._tick_hazards(dt)
			steps.append({"calls": _drain(m), "grease_t": m.grease_t, "wind_t": m.wind_t, "bounce_t": m.bounce_t,
				"bounce_next": m._bounce_next, "beam_t": m.beam_t, "beam": _xf(m.beam.global_transform) if m.beam != null else null,
				"lava_cd": _pairs(m._lava_cd)})
		inp["ticks"] = ticks
		items.append({"id": "hazards#%d n=%d" % [c, n], "in": inp, "out": {"steps": steps}})
	w.write_case("hazards", SRC, items)


func _case_end(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 1344
	var items: Array = []
	for c in 150:
		var n := g.randi_range(1, 8)
		var m = _mode(n)
		var pids: Array = m.game.players_by_peer.keys()
		for pid in pids:
			if g.randf() < 0.5:
				m.Net.players[pid] = {"name": "Net%d" % pid}
		m._begun = true
		m.started_with = n
		m.floor_n = g.randi_range(-1, 10)
		m.freefall_t = -1.0 if g.randf() < 0.8 else 1.0
		m.overtime = g.randf() < 0.2
		m.ot_t = _q(g, 0, 20)
		m.landed = g.randf() < 0.3
		m.alive.clear()
		for pid in pids:
			var r := g.randf()
			if r < 0.3:
				m.alive[pid] = true
			if g.randf() < 0.9:
				m._starters[pid] = true
			if not m.alive.has(pid) and g.randf() < 0.8:
				m._fell_t[pid] = _q(g, 5, 80)
				m._fell_floor[pid] = g.randi_range(-1, 10) if g.randf() < 0.9 else -1
			if g.randf() < 0.3:
				m.comeback_hits[pid] = g.randi_range(0, 1)
			if g.randf() < 0.15:
				m.came_back[pid] = true
			if g.randf() < 0.3:
				m.knocked_off[pid] = float(g.randi_range(1, 4))
			if g.randf() < 0.3:
				m.pie_hits[pid] = float(g.randi_range(1, 6))
			if g.randf() < 0.3:
				m.doom_presses[pid] = g.randi_range(1, 5)
		if g.randf() < 0.15:
			m._starters[77] = true   # left the game
		if g.randf() < 0.7 and not pids.is_empty():
			m.winner = pids[g.randi_range(0, pids.size() - 1)]
			m._end_why = ["last", "closest", "wipe", "solo", "odd"][g.randi_range(0, 4)]
		m.first_off = 0 if g.randf() < 0.3 else pids[g.randi_range(0, pids.size() - 1)]
		var inp := {"n": n, "net_names": _pairs(m.Net.players).map(func(r): return [r[0], r[1].name]), "floor_n": m.floor_n,
			"freefall_t": m.freefall_t, "overtime": m.overtime, "ot_t": m.ot_t, "landed": m.landed, "alive": m.alive.keys(),
			"starters": m._starters.keys(), "fell_t": _pairs(m._fell_t), "fell_floor": _pairs(m._fell_floor),
			"comeback_hits": _pairs(m.comeback_hits), "came_back": m.came_back.keys(), "knocked_off": _pairs(m.knocked_off),
			"pie_hits": _pairs(m.pie_hits), "doom_presses": _pairs(m.doom_presses), "winner": m.winner, "why": m._end_why,
			"first_off": m.first_off}
		var h: Dictionary = m.hud()
		var hud := {"title": h.title, "timer": h.timer, "center": h.center, "chips": h.chips, "back": _pairs(h.elev_back), "fl": h.elev_fl}
		var order: Array = m.finish_order()
		var txt: String = m.results_text()
		items.append({"id": "end#%d n=%d" % [c, n], "in": inp, "out": {"hud": hud, "order": order, "text": txt,
			"awarded": m.awarded.duplicate(true), "detail": _pairs(m.award_detail),
			"masks": m.players().map(func(p): return [p.button_mask, p.gravity_scale])}})
	w.write_case("end", SRC, items)
