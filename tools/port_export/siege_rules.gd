extends RefCounted
## Golden cases: the pure parts of scripts/modes/neighbor_siege.gd (card P4-NS-01; C#: port/core/Modes/NeighborSiege/
## SiegeRules.cs, SiegeRules.Economy.cs, SiegeFlags.cs, SiegeBots.cs; tests: port/tests/Modes/NeighborSiege/*Tests.cs).
##   consts:   the tunables, SLOTS, SHOP, UPGRADES, AMMO_JUNK and the project gravity _g().            (NS-02)
##   geometry: per team: _f, _pivot, _base_yaw, _tower_pos, _seat_pos, _upg_pos, _shop_pos, _slot_pos, spawn_point,
##             home_dir; random: _dir, _arm_xf_y, _rest_bucket, _clamp_tgt, _near2, _at_tower.          (NS-02)
##   arcs:     _shot(t, yaw, dist) for 200 aims; _vel_to for random from/target pairs (case vel_to).       (NS-02)
##   slots:    _dims, _slot_xf for random piece data, _free_slot / _free_slot_count over slot fills.      (NS-02)
##   bucket:   _bucket(t, yaw) over a scripted shape query (the query origin + radius, the bodies kept) and
##             _reach(b) of random bodies.                                                              (NS-02)
##   economy:  30 seeded sessions of ops through the real on_button (shop / upg / gun / brace, wrong teams),
##             button_enabled, button_refused, _money_tick (junk refills: global randi), _damage (spiked,
##             tower down + unslot), _brace; after every op the state, both synced flags and every engine call
##             (fx, announce, say, flash, led_tick, ammo spawn, unslot) in order.                        (NS-03)
##   flags:    _sync_flags of random states, then the client side from those flags: _cl_flags, _cl_yaw, _cl_dist,
##             _cl_loaded, button_lit / button_label / led_text for every id, _cl_role, prompt_for.     (NS-04)
##   hud:      hud() and results_text() (awards, notes) of random end states.                           (NS-04)
##   bots:     bot_input(pid) over random scenes, 1-3 ticks each, with BotBrain as a recorded shim (mem, driven,
##             steer, press, aim_error, reaction from the given skill) and scripted world buttons; the result,
##             the bot memory and the calls.                                                            (NS-05)
## Global randf/randi (junk refills, bot shop timers and catch picks, aim error) are seeded with seed(n) per item.
## Built from the real source with tools/port_export/_cut.gd (neighbor_siege.gd does not compile under --script).

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://scripts/modes/neighbor_siege.gd"
const SRC := "scripts/modes/neighbor_siege.gd"

const CONSTS := ["BUILD_TIME", "ROUND_TIME", "CATCH_R", "CATCH_FACE", "PIVOT_X", "PIVOT_Y", "ARM_PAD", "ARM_BUCKET",
	"REST_R", "FIRE_R", "LAUNCH_ANGLE", "RELOAD", "FENCE_H", "BARRIER_H", "HOME_X", "TARGET_Y", "AIM_SPEED",
	"TURN_SPEED", "AIM_NEAR", "AIM_FAR", "AIM_SIDE", "TOWER", "TOWER_W", "TOWER_H", "TOWER_HP", "DMG_K", "MIN_HIT_V",
	"MIN_DMG", "MAX_DMG", "ROBOT_DMG", "TOILET_DMG", "HUT_BLEED", "PAY_PER_HP", "PITY_PER_HP", "BRACE_CD", "SEAT_SPOT",
	"INCOME", "BUILD_INCOME", "DELIVERY", "AMMO_CAP", "JUNK_EVERY", "LOAD_R", "SNAP_R", "ROOF_Y", "WALL_Y", "SLOTS",
	"SHOP", "UPGRADES", "PATCH_HP", "PATCH_MAX", "PATCH_STEP", "QUICK_RELOAD", "SPIKED_MUL", "AMMO_JUNK"]
const NUM_CONSTS := ["BUILD_TIME", "ROUND_TIME", "CATCH_R", "CATCH_FACE", "PIVOT_X", "PIVOT_Y", "ARM_PAD", "ARM_BUCKET",
	"REST_R", "FIRE_R", "LAUNCH_ANGLE", "RELOAD", "FENCE_H", "BARRIER_H", "HOME_X", "TARGET_Y", "AIM_SPEED",
	"TURN_SPEED", "AIM_NEAR", "AIM_FAR", "AIM_SIDE", "TOWER_W", "TOWER_H", "TOWER_HP", "DMG_K", "MIN_HIT_V",
	"MIN_DMG", "MAX_DMG", "ROBOT_DMG", "TOILET_DMG", "HUT_BLEED", "PAY_PER_HP", "PITY_PER_HP", "BRACE_CD",
	"INCOME", "BUILD_INCOME", "DELIVERY", "AMMO_CAP", "JUNK_EVERY", "LOAD_R", "SNAP_R", "ROOF_Y", "WALL_Y",
	"PATCH_HP", "PATCH_MAX", "PATCH_STEP", "QUICK_RELOAD", "SPIKED_MUL"]
const VARS := ["cats", "hp", "slots", "owned", "brace_cd", "_tower_col", "money", "_build_t", "_clock", "_junk_t",
	"_winner", "_flying", "damage", "braces", "snaps", "wrecks", "rips", "shots", "catches", "blocks", "spenders",
	"sent_home", "_cl_base", "_cl_arm"]
const FUNCS := ["_init", "_f", "_yard", "_pivot", "_base_yaw", "_tower_pos", "_upg_pos", "_seat_pos", "_dir", "_arm_xf_y",
	"_rest_bucket", "_clamp_tgt", "_shot", "_vel_to", "_g", "_near2", "_slot_pos", "_shop_pos", "spawn_data", "home_dir",
	"spawn_point", "settings", "_bkey", "on_button", "button_enabled", "button_refused", "button_lit", "button_label",
	"led_text", "_count", "_dims", "_slot_xf", "_free_slot", "_at_tower", "_piece_hp", "_yaw", "_aim_settled", "_bucket",
	"_reach", "_buy", "_upg_cost", "_upgrade", "_money_tick", "_sync_flags", "_damage", "_tower_down", "_brace",
	"_cl_flags", "_cl_yaw", "_cl_dist", "_cl_team", "_cl_loaded", "prompt_for", "is_over", "hud", "results_text",
	"_free_slot_count", "_cl_role", "bot_input", "_bot_press", "_bot_shop_pick", "_bot_gun", "_bot_catch", "_bot_build",
	"unstuck_allowed"]

const SHIMS := """
class FakeBasis:
	var x := Vector3.RIGHT


class FakeKin:
	var net_flags := 0
	var global_position := Vector3.ZERO
	var global_basis = FakeBasis.new()


class FakeBody:
	var eid := 0
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var freeze := false
	var is_rigid := true
	var data = {}


class FakeP:
	var peer_id := 0
	var pname := ""
	var team := 0
	var global_position := Vector3.ZERO
	var net_flags := 0
	var knocked := 0.0
	var grab_target = null
	var aim_flat := Vector3(0, 0, -1)


class FakeCol:
	var collision_layer := 1


class FakeButtons:
	var _x_log: Array = []
	var spots := {}
	var why := ""
	func flash(pid: int, tid: String, lid: String, text: String, secs := 1.4, col := Color(1, 0.3, 0.25)) -> void:
		_x_log.append(["flash", pid, tid, lid, text, secs, [col.r, col.g, col.b]])
	func set_led(tid: String, lid: String, text: String, col := Color.WHITE) -> void:
		_x_log.append(["led", tid, lid, text, [col.r, col.g, col.b]])
	func spot_for(key: String) -> Vector3:
		return spots.get(key, Vector3(INF, INF, INF))
	func aim_at(pid: int, key: String) -> void:
		_x_log.append(["aim_at", pid, key])
	func press(pid: int, tid: String, bid: String) -> String:
		_x_log.append(["press", pid, tid, bid])
		return why


class FakeBrain:
	var _x_log: Array = []
	var memo := {}
	var skills := {}
	var driven_ids: Array = []
	func mem(_mode, pid: int) -> Dictionary:
		if not memo.has(pid):
			memo[pid] = {"_sk": skills.get(pid, 0.5)}
		return memo[pid]
	func driven(_mode, bodies: Array) -> Array:
		return bodies.filter(func(b): return driven_ids.has(b.peer_id))
	func steer(_mode, p, to: Vector3, arrive := 0.6, _speed := 1.0) -> Dictionary:
		_x_log.append(["steer", p.peer_id, [to.x, to.y, to.z], arrive])
		var d := Vector2(to.x - p.global_position.x, to.z - p.global_position.z)
		return {"m": d.limit_length(1.0), "b": 1 if d.length() > 20.0 else 0}
	func press(m: Dictionary, bit: int, want: bool) -> int:
		var key := "_pr%d" % bit
		if not want:
			m[key] = false
			return 0
		if bool(m.get(key, false)):
			m[key] = false
			return 0
		m[key] = true
		return bit
	func reaction(pid: int) -> float:
		return lerpf(0.75, 0.18, skills.get(pid, 0.5))
	func aim_error(pid: int, worst := 2.0) -> Vector3:
		var e: float = (1.0 - skills.get(pid, 0.5)) * worst
		return Vector3(randf_range(-e, e), 0.0, randf_range(-e, e))


class FakeNet:
	var players := {}
	var bots := {}
	var lab := ""
	func is_bot(pid: int) -> bool:
		return bots.has(pid)


class FakeGame:
	var players_by_peer := {}
	var entities := {}
	var _x_log: Array = []
	func announce(text: String, big := false) -> void:
		_x_log.append(["say", text, big])
	func fx(k: String, p: Vector3, s := 1.0) -> void:
		_x_log.append(["fx", k, [p.x, p.y, p.z], s])


var Net = FakeNet.new()
var game = FakeGame.new()
var buttons = FakeButtons.new()
var BotBrain = FakeBrain.new()
var teams := {}
var team_plan := {}
var awarded: Array = []
var award_detail := {}
var title := "MODE"
var blurb := ""
var kill_y := -12.0
var cam_offset := Vector3(0, 11, 10)
var cam_dist := 7.5
var cam_pitch := -22.0
var cam_focus := Vector3.ZERO
var time_left := -1.0
var allow_tape := false
var lab_m := {}
var _x_me = null
var _x_hits: Array = []
var _x_eid := 5000


func _say(pid: int, lid: String, text: String, team := false, col := Color(1, 0.3, 0.25)) -> void:
	game._x_log.append(["say_btn", pid, lid, text, team, [col.r, col.g, col.b]])


func _led_tick() -> void:
	game._x_log.append(["led_tick"])


func _ammo(t: int, kind: String, from_sky := false, at = null):
	_x_eid += 1
	game._x_log.append(["ammo", t, kind, from_sky, null if at == null else [at.x, at.y, at.z], _x_eid])
	var b = FakeBody.new()
	b.eid = _x_eid
	b.set_meta("ammo", t)
	game.entities[_x_eid] = b
	return b


func _unslot(piece, push := Vector3.ZERO) -> void:
	game._x_log.append(["unslot", piece.eid, [push.x, push.y, push.z]])
	var s: Array = piece.get_meta("slot")
	slots[s[0]][s[1]] = null
	piece.remove_meta("slot")


func _cl_find(_t: int) -> void:
	pass


func _cl_me():
	return _x_me


func _x_shape(q) -> Array:
	game._x_log.append(["shape", [q.transform.origin.x, q.transform.origin.y, q.transform.origin.z], q.shape.radius])
	return _x_hits
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS, "swaps": {
		"_bucket": [["get_world_3d().direct_space_state.intersect_shape(q, 32)", "_x_shape(q)"],
			["not (body is RigidBody3D)", "not body.is_rigid"]],
		"_cl_loaded": [["e is RigidBody3D", "e.is_rigid"]],
		"_tower_down": [["_tower_col[t].collision_layer = 0", "_tower_col[t].collision_layer = 0\n\tgame._x_log.append([\"tower_col_off\", t])"]]}})
	var mode_src := c.cut("res://scripts/modes/mode.gd", {"consts": ["TEAM_NAMES", "TEAM_COLORS"],
		"funcs": ["pname_of", "players", "top_of", "is_bot_id", "award", "note", "note_all", "team_ids", "team_of",
			"team_spawn_data", "team_players"]})
	S = c.build("siege_rules", ["extends RefCounted", SHIMS, body, mode_src])
	return S != null


# ------------------------------------------------------------------ helpers

static func _j(v):
	if v is Vector3:
		return [v.x, v.y, v.z]
	if v is Vector2:
		return [v.x, v.y]
	if v is Color:
		return [v.r, v.g, v.b, v.a]
	if v is Transform3D:
		return [_j(v.basis.x), _j(v.basis.y), _j(v.basis.z), _j(v.origin)]
	if v is Array:
		var out: Array = []
		for x in v:
			out.append(_j(x))
		return out
	if v is Dictionary:
		var out: Array = []   # [key, value] pairs: keys may be ints, order is data
		for k in v:
			out.append([k, _j(v[k])])
		return out
	if v is Object:
		return "obj:%d" % int(v.get("eid")) if v.get("eid") != null else ("peer:%d" % int(v.get("peer_id")) if v.get("peer_id") != null else "obj")
	return v


func _q(g: RandomNumberGenerator, lo: float, hi: float, k := 32.0) -> float:
	return roundf(g.randf_range(lo, hi) * k) / k


func _qv(g: RandomNumberGenerator, lo: Vector3, hi: Vector3) -> Vector3:
	return Vector3(_q(g, lo.x, hi.x), _q(g, lo.y, hi.y), _q(g, lo.z, hi.z))


func _drain(m) -> Array:
	var calls: Array = _j(m.game._x_log)
	m.game._x_log.clear()
	return calls


## A fresh mode with both catapults, two FakeKin per team at the pivots, towers and empty slots.
func _fresh():
	var m = S.new()
	m.buttons._x_log = m.game._x_log
	m.BotBrain._x_log = m.game._x_log
	m.cats = []
	m.slots = [[], []]
	for t in 2:
		var base = m.FakeKin.new()
		var arm = m.FakeKin.new()
		m.cats.append({"arm": arm, "base": base, "r": m.REST_R, "swing": 0.0, "cd": 0.0, "aim": 0.0, "aim_want": 0.0,
			"dist": m.PIVOT_X + 12.0, "tgt": m._tower_pos(1 - t), "gunner": 0, "yaw_prev": 0.0, "load_t": 0.0})
		m._cl_base[t] = base
		m._cl_arm[t] = arm
		m._tower_col[t] = m.FakeCol.new()
		for k in m.SLOTS.size():
			m.slots[t].append(null)
	return m


func _player(m, pid: int, team: int, pos: Vector3, nm: String):
	var p = m.FakeP.new()
	p.peer_id = pid
	p.pname = nm
	p.team = team
	p.global_position = pos
	m.game.players_by_peer[pid] = p
	m.teams[pid] = team
	m.Net.players[pid] = {"name": nm}
	return p


func _piece(m, eid: int, pos: Vector3, data: Dictionary):
	var b = m.FakeBody.new()
	b.eid = eid
	b.global_position = pos
	b.data = data
	m.game.entities[eid] = b
	return b


## Random team state: money, hp, owned, brace, build, cats.
func _rand_state(m, g: RandomNumberGenerator) -> Dictionary:
	var st := {}
	m._build_t = 0.0 if g.randf() < 0.6 else _q(g, 0.0, 20.0, 4.0)
	m._clock = _q(g, 0.0, 200.0, 4.0)
	for t in 2:
		m.money[t] = _q(g, 0.0, 120.0, 4.0) if g.randf() < 0.9 else _q(g, 900.0, 1200.0, 4.0)
		m.hp[t] = [100.0, 0.0, _q(g, 0.0, 100.0, 4.0), 0.5, 99.75][g.randi_range(0, 4)] if g.randf() < 0.8 else _q(g, 1.0, 100.0, 4.0)
		m.brace_cd[t] = 0.0 if g.randf() < 0.5 else _q(g, 0.0, 40.0, 4.0)
		m.owned[t] = {}
		if g.randf() < 0.4:
			m.owned[t]["reload"] = true
		if g.randf() < 0.4:
			m.owned[t]["spiked"] = true
		if g.randf() < 0.5:
			m.owned[t]["patch"] = g.randi_range(0, 3)
		var c: Dictionary = m.cats[t]
		c.cd = 0.0 if g.randf() < 0.6 else _q(g, 0.0, 4.0, 8.0)
		c.swing = 0.0 if g.randf() < 0.7 else _q(g, 0.0, 1.0, 8.0)
		c.aim = _q(g, -60.0, 60.0, 8.0)
		c.aim_want = c.aim if g.randf() < 0.5 else _q(g, -60.0, 60.0, 8.0)
		c.dist = _q(g, 0.0, 40.0, 16.0) if g.randf() < 0.9 else 5000.0
		c.tgt = m._clamp_tgt(t, Vector3(-m._f(t) * _q(g, -25, 25), 0, _q(g, -12, 12)))
	return st


func _state_in(m) -> Dictionary:
	var cs: Array = []
	for t in 2:
		var c: Dictionary = m.cats[t]
		cs.append({"cd": c.cd, "swing": c.swing, "aim": c.aim, "aim_want": c.aim_want, "dist": c.dist, "tgt": _j(c.tgt), "gunner": c.gunner})
	return {"build_t": m._build_t, "clock": m._clock, "money": m.money.duplicate(), "hp": m.hp.duplicate(),
		"brace_cd": m.brace_cd.duplicate(), "owned": [_j(m.owned[0]), _j(m.owned[1])], "cats": cs, "winner": m._winner,
		"junk_t": m._junk_t.duplicate(), "time_left": m.time_left}


# ------------------------------------------------------------------ run

func run(w) -> void:
	if not _build():
		return
	var m = _fresh()
	var g := RandomNumberGenerator.new()
	g.seed = 3200

	# consts
	var co := {}
	var cmap: Dictionary = m.get_script().get_script_constant_map()
	for k in NUM_CONSTS:
		co[k] = m.get(k)
	co["TOWER"] = _j(m.TOWER)
	co["SEAT_SPOT"] = _j(m.SEAT_SPOT)
	co["SLOTS"] = m.SLOTS
	co["SHOP"] = _j(m.SHOP)
	co["UPGRADES"] = _j(m.UPGRADES)
	co["AMMO_JUNK"] = m.AMMO_JUNK
	co["g"] = m._g()
	co["settings"] = _j(m.settings())
	co["init"] = {"cam_dist": m.cam_dist, "cam_pitch": m.cam_pitch, "title": m.title, "blurb": m.blurb, "time_left": m.time_left,
		"kill_y": m.kill_y, "allow_tape": m.allow_tape, "cam_focus": _j(m.cam_focus), "cam_offset": _j(m.cam_offset)}
	w.write_case("consts", SRC, [{"id": "consts", "in": {}, "out": co}])

	# geometry
	var items: Array = []
	for t in 2:
		var o := {"f": m._f(t), "pivot": _j(m._pivot(t)), "base_yaw": m._base_yaw(t), "tower": _j(m._tower_pos(t)),
			"seat": _j(m._seat_pos(t)), "upg": [], "shop": [], "slot": [], "spawn": [], "home": []}
		for i in m.UPGRADES.size():
			o.upg.append(_j(m._upg_pos(t, i)))
		for i in m.SHOP.size():
			o.shop.append(_j(m._shop_pos(t, i)))
		for k in m.SLOTS.size():
			o.slot.append(_j(m._slot_pos(t, k)))
		m.teams[100 + t] = t
		for idx in 12:
			o.spawn.append(_j(m.spawn_point(100 + t, idx)))
		var froms: Array = []
		for k in 4:
			var fr := _qv(g, Vector3(-20, 0, -12), Vector3(20, 2, 12))
			froms.append(_j(fr))
			o.home.append(_j(m.home_dir(t, fr)))
		items.append({"id": "team %d" % t, "in": {"t": t, "pid": 100 + t, "from": froms}, "out": o})
	for k in 80:
		var t := k % 2
		var yaw: float = m._base_yaw(t) + deg_to_rad(_q(g, -80, 80, 8.0))
		var r := _q(g, -40, 30, 4.0)
		var v := _qv(g, Vector3(-30, -2, -15), Vector3(30, 3, 15))
		var a := _qv(g, Vector3(-20, 0, -12), Vector3(20, 2, 12))
		var b := a + _qv(g, Vector3(-3, -1, -3), Vector3(3, 1, 3))
		var rr := _q(g, 0.5, 4.0, 8.0)
		m.hp[t] = 0.0 if g.randf() < 0.2 else 50.0
		var pos: Vector3 = m._tower_pos(t) + _qv(g, Vector3(-4, 0, -4), Vector3(4, 1, 4))
		items.append({"id": "geo#%d t=%d" % [k, t], "in": {"t": t, "yaw": yaw, "r_deg": r, "v": _j(v), "a": _j(a), "b": _j(b), "r": rr,
			"hp": m.hp[t], "pos": _j(pos)}, "out": {"dir": _j(m._dir(yaw)), "arm_xf": _j(m._arm_xf_y(t, yaw, r)),
			"rest_bucket": _j(m._rest_bucket(t, yaw)), "clamp": _j(m._clamp_tgt(t, v)), "near2": m._near2(a, b, rr),
			"at_tower": m._at_tower(t, pos), "at_tower_r": m._at_tower(t, pos, rr)}})
	m.hp = [100.0, 100.0]
	w.write_case("geometry", SRC, items)

	# arcs
	items = []
	for k in 200:
		var t := k % 2
		var yaw: float = m._base_yaw(t) + deg_to_rad(_q(g, -70, 70, 8.0))
		var dist: float = _q(g, 0.0, 34.0, 16.0) if k % 25 != 0 else [0.0, 0.05, 1.0, 2.5][(k / 25) % 4]
		var s: Array = m._shot(t, yaw, dist)
		items.append({"id": "shot#%d t=%d" % [k, t], "in": {"t": t, "yaw": yaw, "dist": dist}, "out": {"from": _j(s[0]), "vel": _j(s[1]), "target": _j(s[2]), "time": s[3]}})
	w.write_case("arcs", SRC, items)
	items = []
	for k in 60:
		var fr := _qv(g, Vector3(-20, 0, -12), Vector3(20, 4, 12))
		var to := _qv(g, Vector3(-30, -1, -15), Vector3(30, 6, 15)) if k % 15 != 0 else fr + Vector3(0, 0.5 * (k / 15), 0)
		items.append({"id": "vel_to#%d" % k, "in": {"from": _j(fr), "target": _j(to)}, "out": {"v": _j(m._vel_to(fr, to))}})
	w.write_case("vel_to", SRC, items)

	# slots
	items = []
	for k in 60:
		var t := k % 2
		var slot: int = g.randi_range(0, m.SLOTS.size() - 1)
		var d := {}
		match g.randi_range(0, 3):
			0:
				d = {"size": _qv(g, Vector3(0.2, 0.2, 0.2), Vector3(2.5, 2.5, 2.5))}
			1:
				d = {"shape": "cyl", "radius": _q(g, 0.2, 0.8, 16.0), "height": _q(g, 0.4, 1.4, 16.0)}
			2:
				d = {"shape": "cyl"}
			3:
				d = {"radius": _q(g, 0.2, 0.8, 16.0)}
		var pc = m.FakeBody.new()
		pc.data = d
		items.append({"id": "slot_xf#%d t=%d k=%d" % [k, t, slot], "in": {"t": t, "k": slot, "data": _j(d)},
			"out": {"dims": _j(m._dims(d)), "xf": _j(m._slot_xf(t, slot, pc))}})
	for k in 30:
		var mm = _fresh()
		var fill: Array = []
		for t in 2:
			var row: Array = []
			for s in mm.SLOTS.size():
				var st := g.randi_range(0, 2)   # 0 empty, 1 snapped, 2 a piece without the slot meta (knocked loose)
				row.append(st)
				if st > 0:
					var pc = _piece(mm, 100 + t * 10 + s, Vector3.ZERO, {})
					if st == 1:
						pc.set_meta("slot", [t, s])
					mm.slots[t][s] = pc
			fill.append(row)
		items.append({"id": "free#%d" % k, "in": {"fill": fill}, "out": {"free": [mm._free_slot(0), mm._free_slot(1)],
			"count": [mm._free_slot_count(0), mm._free_slot_count(1)]}})
	w.write_case("slots", SRC, items)

	# bucket + reach
	items = []
	for k in 60:
		var mm = _fresh()
		var t := k % 2
		var yaw: float = mm._base_yaw(t) + deg_to_rad(_q(g, -60, 60, 8.0))
		var hits: Array = []
		var hin: Array = []
		for j in g.randi_range(0, 6):
			var eid := 200 + g.randi_range(0, 5)
			var b = mm.game.entities.get(eid)
			if b == null:
				b = _piece(mm, eid, Vector3.ZERO, {})
				b.is_rigid = g.randf() < 0.85
				b.freeze = g.randf() < 0.15
				if g.randf() < 0.15:
					b.set_meta("is_player", true)
				if g.randf() < 0.2:
					b.set_meta("grabbers", g.randi_range(0, 2))
			hits.append({"collider": b})
			hin.append({"eid": eid, "rigid": b.is_rigid, "freeze": b.freeze, "player": b.has_meta("is_player"), "grabbers": int(b.get_meta("grabbers", 0))})
		mm._x_hits = hits
		var res: Array = mm._bucket(t, yaw)
		var ids: Array = []
		for b in res:
			ids.append(b.eid)
		items.append({"id": "bucket#%d t=%d" % [k, t], "in": {"t": t, "yaw": yaw, "hits": hin}, "out": {"ids": ids, "calls": _drain(mm)}})
	w.write_case("bucket", SRC, items)
	items = []
	for k in 50:
		var b = m.FakeBody.new()
		var kind := g.randi_range(0, 4)
		var din = null
		if kind == 0:
			b.set_meta("is_player", true)
		elif kind == 1:
			b.data = {"size": _qv(g, Vector3(0.1, 0.1, 0.1), Vector3(2, 2, 2))}
			din = _j(b.data)
		elif kind == 2:
			b.data = {"radius": _q(g, 0.05, 0.9, 32.0)}
			din = _j(b.data)
		elif kind == 3:
			b.data = {}
			din = []
		else:
			b.data = null
		items.append({"id": "reach#%d kind=%d" % [k, kind], "in": {"player": kind == 0, "data": din, "has_data": kind != 4}, "out": {"r": m._reach(b)}})
	w.write_case("reach", SRC, items)

	_economy(w, g)
	_flags(w, g)
	_hud(w, g)
	_bots(w, g)


# ------------------------------------------------------------------ economy sessions (NS-03)

func _econ_out(mm) -> Dictionary:
	var sl: Array = []
	for t in 2:
		var row: Array = []
		for s in mm.SLOTS.size():
			var pc = mm.slots[t][s]
			row.append(0 if pc == null else (int(pc.get_meta("hp", 0)) if pc.has_meta("slot") else -1))
		sl.append(row)
	return {"money": mm.money.duplicate(), "hp": mm.hp.duplicate(), "owned": [_j(mm.owned[0]), _j(mm.owned[1])],
		"brace_cd": mm.brace_cd.duplicate(), "winner": mm._winner, "gunner": [mm.cats[0].gunner, mm.cats[1].gunner],
		"pull": [mm.cats[0].get("pull", 0.0), mm.cats[1].get("pull", 0.0)], "junk_t": mm._junk_t.duplicate(),
		"flags": [mm.cats[0].base.net_flags, mm.cats[0].arm.net_flags, mm.cats[1].base.net_flags, mm.cats[1].arm.net_flags],
		"spenders": _j(mm.spenders), "damage": _j(mm.damage), "braces": _j(mm.braces), "slots": sl,
		"tower_col": [mm._tower_col[0].collision_layer, mm._tower_col[1].collision_layer], "lab_m": _j(mm.lab_m), "calls": _drain(mm)}


func _economy(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	for n in 30:
		var mm = _fresh()
		var sd := 7000 + n
		seed(sd)
		var pids: Array = []
		for k in 6:
			var pid := 2 + k
			_player(mm, pid, k % 2, Vector3.ZERO, "P%d" % pid)
			pids.append(pid)
		mm.Net.bots[7] = true
		_rand_state(mm, g)
		mm._winner = -1
		for t in 2:
			mm.hp[t] = maxf(mm.hp[t], 1.0)
			mm._junk_t[t] = _q(g, 0.0, 6.0, 8.0)
		# snapped hut pieces (BRACE restores them, a falling tower knocks them loose)
		var pin: Array = []
		for t in 2:
			for s in mm.SLOTS.size():
				if g.randf() < 0.5:
					var bnc := 1.0 if g.randf() < 0.3 else 0.0
					var pc = _piece(mm, 300 + t * 10 + s, mm._slot_pos(t, s), {"bounce": bnc})
					pc.set_meta("slot", [t, s])
					var h := g.randi_range(0, 3)
					pc.set_meta("hp", h)
					mm.slots[t][s] = pc
					pin.append([t, s, bnc, h])
		# junk already lying about (the pile cap)
		var junk: Array = []
		for t in 2:
			var nj := g.randi_range(6, 11)
			junk.append(nj)
			for j in nj:
				var b = _piece(mm, 400 + t * 20 + j, Vector3.ZERO, {})
				b.set_meta("ammo", t)
		var sin := _state_in(mm)
		var ops: Array = []
		var outs: Array = []
		for step in 14:
			var op: Array
			var r := g.randi_range(0, 9)
			var pid: int = pids[g.randi_range(0, 5)]
			var tt := g.randi_range(0, 1)
			if r <= 2:
				var bid := "shop.%d.%d" % [tt, g.randi_range(0, 3)] if r == 0 else ("upg.%d.%d" % [tt, g.randi_range(0, 2)] if r == 1 else ("gun.%d" % tt if g.randf() < 0.5 else "brace.%d" % tt))
				op = ["press", pid, bid]
				mm.on_button(pid, bid)
			elif r == 3:
				var bid: String = ["gun.%d", "brace.%d", "shop.%d.1", "upg.%d.0"][g.randi_range(0, 3)] % tt
				op = ["enabled", pid, bid]
				outs.append(mm.button_enabled(pid, bid))
				ops.append(op)
				continue
			elif r == 4:
				var bid: String = ["gun.%d", "brace.%d", "shop.%d.1"][g.randi_range(0, 2)] % tt
				var why: String = ["disabled", "range", "sight"][g.randi_range(0, 2)]
				op = ["refused", pid, bid, why]
				mm.button_refused(pid, bid, why)
			elif r <= 6:
				var dt: float = [1.0 / 60.0, 0.5, 2.0, 6.5][g.randi_range(0, 3)]
				op = ["money", dt]
				mm._money_tick(dt)
			elif r <= 8:
				var dmg := _q(g, 0.0, 40.0, 4.0)
				var by: int = [0, pid, 99][g.randi_range(0, 2)]
				var quiet := g.randf() < 0.3
				op = ["damage", tt, dmg, by, quiet]
				mm._damage(tt, dmg, by, quiet)
			else:
				var bt := 0.0 if g.randf() < 0.5 else _q(g, 0.0, 20.0, 4.0)
				var bc := 0.0 if g.randf() < 0.5 else _q(g, 0.0, 40.0, 4.0)
				op = ["set", bt, tt, bc]
				mm._build_t = bt
				mm.brace_cd[tt] = bc
				mm._sync_flags()
			ops.append(op)
			outs.append(_econ_out(mm))
		items.append({"id": "econ#%d seed=%d" % [n, sd], "in": {"seed": sd, "state": sin, "pieces": pin, "junk": junk, "ops": ops},
			"out": {"steps": outs}})
	w.write_case("economy", SRC, items)


# ------------------------------------------------------------------ flags, client decode (NS-04)

func _flags(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	var bids: Array = []
	for t in 2:
		for i in 4:
			bids.append("shop.%d.%d" % [t, i])
		for i in 3:
			bids.append("upg.%d.%d" % [t, i])
		bids.append("gun.%d" % t)
		bids.append("brace.%d" % t)
	for k in 110:
		var mm = _fresh()
		_rand_state(mm, g)
		for t in 2:
			mm.cats[t].gunner = 0 if g.randf() < 0.5 else g.randi_range(2, 7)
		var sin := _state_in(mm)
		mm._sync_flags()
		var fl := [mm.cats[0].base.net_flags, mm.cats[0].arm.net_flags, mm.cats[1].base.net_flags, mm.cats[1].arm.net_flags]
		# the client: its view of the bases' turn, me, held things, junk by the bucket
		var yaws: Array = []
		for t in 2:
			var y: float = mm._base_yaw(t) + deg_to_rad(_q(g, -60, 60, 8.0))
			yaws.append(y)
			mm.cats[t].base.global_basis.x = Vector3(cos(y), 0, -sin(y))
		var no_arm := g.randf() < 0.1
		if no_arm:
			mm._cl_arm[1] = null
			mm._cl_base[1] = null
		var my_t := g.randi_range(0, 1)
		var me = mm.FakeP.new()
		me.peer_id = 2
		me.team = my_t if g.randf() < 0.9 else -1
		var spot := g.randi_range(0, 5)
		match spot:
			0:
				me.global_position = mm._seat_pos(my_t) + _qv(g, Vector3(-0.6, 0, -0.6), Vector3(0.6, 0, 0.6))
			1:
				me.global_position = mm._seat_pos(1 - my_t) + _qv(g, Vector3(-1, 0, -1), Vector3(1, 0, 1))
			2:
				me.global_position = mm._rest_bucket(my_t, yaws[my_t]) + _qv(g, Vector3(-2.5, 0, -2.5), Vector3(2.5, 0, 2.5))
			3:
				me.global_position = mm._tower_pos(my_t) + _qv(g, Vector3(-3, 0, -3), Vector3(3, 0, 3))
			_:
				me.global_position = _qv(g, Vector3(-20, 0, -12), Vector3(20, 1, 12))
		var held := g.randi_range(0, 5)
		var hin = {}
		if held > 0:
			var d := {}
			match held:
				1:
					d = {"shield": true}
				2:
					d = {"fort": true}
				3:
					d = {"ammo": true}
				4:
					d = {"name": "x"}
				5:
					d = {"fort": false, "ammo": false}
			_piece(mm, 77, Vector3.ZERO, d)
			me.net_flags = 1 | (77 << 8)
			hin = _j(d)
		elif g.randf() < 0.15:
			me.net_flags = 1 | (78 << 8)   # holding something the client does not know
		mm._x_me = me if g.randf() < 0.9 else null
		var loaded: Array = []
		var ents: Array = []
		for j in g.randi_range(0, 3):
			var t := g.randi_range(0, 1)
			var b = _piece(mm, 500 + j, mm._rest_bucket(t, yaws[t]) + Vector3.UP * 0.35 + _qv(g, Vector3(-1.2, -1.2, -1.2), Vector3(1.2, 1.2, 1.2)), {})
			b.is_rigid = g.randf() < 0.8
			ents.append([b.eid, _j(b.global_position), b.is_rigid])
		for t in 2:
			loaded.append(mm._cl_loaded(t, yaws[t]))
		var lit := {}
		var lbl := {}
		var led := {}
		for bid in bids:
			lit[bid] = mm.button_lit(bid)
			lbl[bid] = mm.button_label(bid)
			led[bid] = _j(mm.led_text(bid))
		var role: Array = []
		if mm._x_me != null:
			for t in 2:
				role.append(mm._cl_role(me, t, mm._cl_flags(t)))
		items.append({"id": "flags#%d" % k, "in": {"state": sin, "yaws": yaws, "no_arm1": no_arm, "me_known": mm._x_me != null,
				"me": {"team": me.team, "pos": _j(me.global_position), "net_flags": me.net_flags}, "held": hin, "ents": ents},
			"out": {"flags": fl, "cl_flags": [mm._cl_flags(0), mm._cl_flags(1)], "cl_yaw": [mm._cl_yaw(0), mm._cl_yaw(1)],
				"cl_dist": [mm._cl_dist(0), mm._cl_dist(1)], "loaded": loaded, "lit": _j(lit), "label": _j(lbl), "led": _j(led),
				"role": role, "prompt": mm.prompt_for(me), "cl_team": mm._cl_team(me)}})
	w.write_case("flags", SRC, items)


func _hud(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	for k in 60:
		var mm = _fresh()
		var pids: Array = []
		var names: Array = []
		for j in g.randi_range(2, 8):
			var pid := 2 + j
			var nm := "P%d" % pid
			_player(mm, pid, j % 2, Vector3.ZERO, nm)
			pids.append(pid)
		var bots: Array = []
		if g.randf() < 0.3:
			mm.Net.bots[pids[pids.size() - 1]] = true
			bots.append(pids[pids.size() - 1])
		var gone: Array = []
		if g.randf() < 0.2:
			var pid: int = pids[0]
			mm.game.players_by_peer.erase(pid)   # left the match: no longer in the winners' names
			gone.append(pid)
		mm.hp = [[100.0, 0.0, 50.0, 37.25, 0.5][g.randi_range(0, 4)], [100.0, 0.0, 50.0, 37.5, 0.25][g.randi_range(0, 4)]]
		mm._winner = [-1, -1, 0, 1][g.randi_range(0, 3)]
		mm.time_left = [-1.0, 0.0, 12.5, 180.0][g.randi_range(0, 3)]
		var stats := {}
		for nm in ["damage", "wrecks", "catches", "blocks", "shots", "snaps", "spenders", "braces", "sent_home"]:
			var d := {}
			for pid in pids:
				if g.randf() < 0.4:
					d[pid] = _q(g, 0.0, 40.0, 4.0) if nm == "damage" else g.randi_range(0, 9)
			mm.set(nm, d)
			stats[nm] = _j(d)
		var hud: Dictionary = mm.hud()
		items.append({"id": "hud#%d" % k, "in": {"pids": pids, "bots": bots, "gone": gone, "hp": mm.hp.duplicate(), "winner": mm._winner,
				"time_left": mm.time_left, "stats": stats},
			"out": {"hud": _j(hud), "over": mm.is_over(), "results": mm.results_text(), "awarded": _j(mm.awarded), "detail": _j(mm.award_detail)}})
	w.write_case("hud", SRC, items)


# ------------------------------------------------------------------ bots (NS-05)

func _bots(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	for n in 120:
		var mm = _fresh()
		var sd := 9000 + n
		seed(sd)
		_rand_state(mm, g)
		mm._winner = -1 if g.randf() < 0.95 else 0
		var pin: Array = []
		var crew: Array = []
		for k in 6:
			var pid := 2 + k
			var t := k % 2
			var pos := Vector3(-mm._f(t) * _q(g, 1.0, 20.0), 1.0, _q(g, -10, 10))
			var p = _player(mm, pid, t, pos, "B%d" % pid)
			p.knocked = 0.0 if g.randf() < 0.9 else 0.5
			mm.BotBrain.skills[pid] = _q(g, 0.35, 1.0, 64.0)
			var drv := g.randf() < 0.85
			if drv:
				mm.BotBrain.driven_ids.append(pid)
			crew.append(p)
			pin.append({"pid": pid, "t": t, "pos": _j(pos), "knocked": p.knocked, "skill": mm.BotBrain.skills[pid], "driven": drv})
		var pid := 2 + g.randi_range(0, 5)
		var me = mm.game.players_by_peer[pid]
		var t: int = mm.teams[pid]
		for tt in 2:
			var gch := g.randi_range(0, 4)
			mm.cats[tt].gunner = [0, 0, pid, 2 + tt, 99][gch]
		# hut slots, fort pieces lying about, flying enemy shots
		var pieces: Array = []
		var snapped: Array = []
		for tt in 2:
			for s in mm.SLOTS.size():
				if g.randf() < 0.5:
					snapped.append([tt, s])
					var pc = _piece(mm, 300 + tt * 10 + s, mm._slot_pos(tt, s), {})
					pc.set_meta("slot", [tt, s])
					pc.set_meta("fort", tt)
					mm.slots[tt][s] = pc
		for j in g.randi_range(0, 5):
			var tt := g.randi_range(0, 1)
			var pos := Vector3(-mm._f(tt) * _q(g, 0.0, 20.0), _q(g, -3.0, 1.0, 4.0) if g.randf() < 0.1 else 0.3, _q(g, -10, 10))
			var pc = _piece(mm, 600 + j, pos, {"fort": true})
			pc.set_meta("fort", tt)
			var fz := g.randf() < 0.1
			pc.freeze = fz
			var gr := g.randi_range(0, 1) if g.randf() < 0.2 else 0
			pc.set_meta("grabbers", gr)
			var sh := g.randf() < 0.1
			if sh:
				pc.set_meta("shield", true)
			pieces.append({"eid": 600 + j, "t": tt, "pos": _j(pos), "freeze": fz, "grabbers": gr, "shield": sh})
		var flying: Array = []
		for j in g.randi_range(0, 2):
			var tt := g.randi_range(0, 1)
			var bpos: Vector3 = me.global_position + _qv(g, Vector3(-3, 0.5, -3), Vector3(3, 4, 3))
			var vel := _qv(g, Vector3(-4, -4, -4), Vector3(4, 2, 4))
			var b = _piece(mm, 700 + j, bpos, {})
			b.linear_velocity = vel
			var boom := g.randf() < 0.3
			if boom:
				b.set_meta("boom", true)
			mm._flying.append([b, 0.0, tt])
			flying.append({"eid": 700 + j, "t": tt, "pos": _j(bpos), "vel": _j(vel), "boom": boom})
		var held := g.randi_range(0, 3)
		var hin = null
		if held == 1:
			var hp_ = _piece(mm, 800, me.global_position, {"fort": true})
			hp_.set_meta("fort", t if g.randf() < 0.8 else 1 - t)
			me.grab_target = hp_
			hin = {"fort": int(hp_.get_meta("fort"))}
		elif held == 2:
			me.grab_target = _piece(mm, 801, me.global_position, {})
			hin = {"other": true}
		# buttons: spots in front of each, and what a press answers
		for tt in 2:
			for key in ["gun.%d", "brace.%d", "shop.%d.0", "shop.%d.1", "shop.%d.2", "shop.%d.3", "upg.%d.0", "upg.%d.1", "upg.%d.2"]:
				var bid: String = key % tt
				if g.randf() < 0.95:
					mm.buttons.spots["m|" + bid] = me.global_position + _qv(g, Vector3(-0.5, 0, -0.5), Vector3(0.5, 0, 0.5)) if g.randf() < 0.3 else _qv(g, Vector3(-20, 0, -12), Vector3(20, 0, 12))
		var spots := {}
		for k in mm.buttons.spots:
			spots[k] = _j(mm.buttons.spots[k])
		var whys := ["", "sight", "range", "rate", "disabled"]
		var bm_in := {}
		if g.randf() < 0.4:
			bm_in["job"] = ["", "gun.%d" % t, "brace.%d" % t, "shop.%d.1" % t, "upg.%d.1" % t][g.randi_range(0, 4)]
			bm_in["job_since"] = [-1.0, mm._clock - 2.0, mm._clock - 13.0][g.randi_range(0, 2)]
		if g.randf() < 0.3:
			bm_in["shop_t"] = mm._clock + [-1.0, 3.0][g.randi_range(0, 1)]
		if g.randf() < 0.2:
			bm_in["press_t"] = mm._clock + [-1.0, 0.3][g.randi_range(0, 1)]
		var mem := {"_sk": mm.BotBrain.skills[pid]}
		mem.merge(bm_in)
		mm.BotBrain.memo[pid] = mem
		var sin := _state_in(mm)
		var shots_in := 0 if g.randf() < 0.5 else g.randi_range(1, 3)
		if shots_in > 0:
			mm.shots[pid] = shots_in
		var hits_in: Array = []
		if g.randf() < 0.7:
			var b = _piece(mm, 900, Vector3.ZERO, {})
			mm._x_hits = [{"collider": b}]
			hits_in.append(900)
		var ticks: Array = []
		for tick in g.randi_range(1, 3):
			mm.buttons.why = whys[g.randi_range(0, whys.size() - 1)]
			var r: Dictionary = mm.bot_input(pid, mm._clock)
			ticks.append({"why": mm.buttons.why, "out": _j(r), "mem": _j(mm.BotBrain.memo.get(pid, {})), "calls": _drain(mm),
				"unstuck": mm.unstuck_allowed(me)})
			mm._clock += 1.0 / 60.0
		items.append({"id": "bot#%d seed=%d pid=%d" % [n, sd, pid], "in": {"seed": sd, "pid": pid, "state": sin, "players": pin,
				"snapped": snapped, "pieces": pieces, "flying": flying, "held": hin, "spots": spots, "mem": _j(bm_in), "shots": shots_in, "bucket": hits_in},
			"out": {"ticks": ticks}})
	w.write_case("bots", SRC, items)
