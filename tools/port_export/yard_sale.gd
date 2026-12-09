extends RefCounted
## Golden cases: the pure parts of games/yard_sale/game.gd (C#: port/core/Modes/YardSale/YardRules.cs,
## tests: port/tests/Modes/YardSale/YardRules*Tests.cs).
##   consts:   tunables and the KINDS table.
##   misc:     _ring_pos, round_spawn, free_blanket_spot, _slots, _pick_kind (global randi), _blanket_at, _steer.
##   sessions: 18 seeded rounds: setup_round (events schedule, blankets, the first restock), then server ticks
##             (_cleanup_items + round_tick: snatches, carry drag, live banking and steals, bounds, the twists:
##             Barb, HALF PRICE, the Golden Flamingo, rain and SOGGY, Barb shopping, restocks) with fixed random
##             players, items and Barb every tick, plus the buzzer's overtime (overtime_begin, _overtime_check),
##             timeout_winners and overtime_pick at the end. After every tick the rules state and every engine call
##             (spawn / despawn with the item's kind, name and value, release / grab, forces, respawns, sounds,
##             announcements, end_round) in order.
## Built from the real source with tools/port_export/_cut.gd (game.gd does not compile under --script).
## Shims: the round machine's everyone() / in_round() / format() come from the scenario (free-for-all).

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://games/yard_sale/game.gd"
const SRC := "games/yard_sale/game.gd"

const CONSTS := ["ROUND_T", "HALF", "RING_R", "RING_IN", "BL_GAP", "BL_R", "GUARD_R", "TABLE_SIZE", "TABLES", "SLOT_X",
	"PEDESTAL", "PED_H", "CORNER", "SNATCH_CD", "SETTLE_V", "DRAG_PER_KG", "DRAG_MAX", "RESTOCK_EVERY", "EV_BARB", "EV_HALF",
	"EV_FLAMINGO", "EV_RAIN", "RAIN_WARN", "RAIN_LEN", "SOAK", "BARB_SPEED", "BARB_BUY_T", "BARB_REST", "GOLD", "BOT_NAMES",
	"KINDS"]
const VARS := ["items", "blankets", "_blanket_props", "stash", "_clock", "_restock_t", "_ev", "_ev_done", "half_kind",
	"rain_t", "_rain_warn", "_rain_fx", "barb", "_barb_tgt", "_barb_buy", "_barb_rest", "_barb_state", "_barb_last",
	"_barb_moved", "_barb_skip", "stolen", "snatches", "best_haul", "broken", "barb_bought", "_halved", "_soaked", "_rains",
	"match_banked", "_bot", "my_bots", "_bt", "_round_winners", "_banked_total", "_blanket_of", "_ot_rounds"]
const FUNCS := ["_init", "round_spawn", "_ring_pos", "setup_round", "_give_blanket", "on_player_spawned",
	"free_blanket_spot", "_is_unit_lab", "_nm", "_item_data", "_half_height", "spawn_item", "_pick_kind", "_slots",
	"_slot_free", "_restock", "_cleanup_items", "worth", "_reprice", "_holders", "_blanket_at", "_guarded", "round_tick",
	"_snatch_tick", "_drag_tick", "_bank_tick", "_bounds_tick", "on_player_fell", "overtime_begin", "_overtime_check",
	"overtime_pick", "overtime_center", "timeout_winners", "_events_tick", "_half_price", "_soak", "_spawn_barb",
	"_barb_tick", "_on_table", "round_lines", "_steer"]

const SHIMS := """
class FakeP:
	var peer_id := 0
	var pname := ""
	var color := Color.WHITE
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var knocked := 0.0
	var mass := 1.0
	var grab_target = null
	var grab_time := 0.0
	var grab_lock := false
	var _x_log: Array = []
	func _release() -> void:
		_x_log.append(["release", peer_id])
		grab_target = null
	func _grab(n) -> void:
		_x_log.append(["grab", peer_id, n.eid])
		grab_target = n
	func apply_central_force(v: Vector3) -> void:
		_x_log.append(["force", peer_id, [v.x, v.y, v.z]])


class FakeItem:
	var eid := 0
	var dead := false
	var data := {}
	var value := 0
	var health := 1.0
	var mass := 1.0
	var pname := ""
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var global_transform: Transform3D:
		get:
			return Transform3D(Basis(), global_position)


class FakeBarb:
	var eid := 0
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var angular_velocity := Vector3.ZERO
	var mass := 45.0
	var yaw := 0.0
	var state := 0
	var _x_log: Array = []
	var global_basis: Basis:
		get:
			return Basis(Vector3.UP, yaw)
	func apply_central_force(v: Vector3) -> void:
		_x_log.append(["barb_force", [v.x, v.y, v.z]])


class FakeNet:
	var players := {}
	var lab := ""


class FakeGame:
	var players_by_peer := {}
	var inputs := {}
	var entities := {}
	var next_eid := 2000
	var _x_log: Array = []
	func announce(text: String, big := false) -> void:
		_x_log.append(["say", text, big])
	func fx(_k: String, _p: Vector3, _s := 1.0) -> void:
		pass
	func sfx(k: String, _p: Vector3, vol := 1.0, _pitch := 1.0) -> void:
		_x_log.append(["sfx", k, vol])
	func despawn(eid: int) -> void:
		_x_log.append(["despawn", eid])
		var e = entities.get(eid)
		if e != null and e is FakeItem:
			e.dead = true
		entities.erase(eid)
	func spawn(_kind: String, xf, d: Dictionary):
		var o
		var pos: Vector3 = xf if xf is Vector3 else xf.origin
		if d.has("kind"):
			o = FakeItem.new()
			o.data = d
			o.value = int(d.value)
			o.mass = float(d.mass)
			o.pname = str(d.name)
			_x_log.append(["spawn", next_eid, d.kind, d.name, int(d.value), [pos.x, pos.y, pos.z]])
		elif str(d.get("name", "")) == "Bargain Barb":
			o = FakeBarb.new()
			o._x_log = _x_log
			_x_log.append(["barb", next_eid, [pos.x, pos.y, pos.z]])
		else:
			o = FakeItem.new()   # a blanket
			_x_log.append(["blanket", next_eid, [pos.x, pos.y, pos.z]])
		o.eid = next_eid
		o.global_position = pos
		entities[o.eid] = o
		next_eid += 1
		return o


var Net: FakeNet = FakeNet.new()
var game: FakeGame = FakeGame.new()
var round_time := 0.0
var cam_dist := 0.0
var cam_pitch := 0.0
var spawn_center := Vector3.ZERO
var kill_y := 0.0
var phase := "play"
var overtime := false
var round_n := 1
var round_points := {}
var _ot_tied: Array = []
var _x_every: Array = []


func _init_super() -> void:
	pass


func everyone() -> Array:
	return _x_every.duplicate()


func in_round(_pid: int) -> bool:
	return true


func _live(pid: int) -> bool:
	return game.players_by_peer.has(pid)


func format() -> String:
	return "Free-for-all"


func crowd_ids() -> Array:   # (1 vs All / Teams branches of timeout_winners: never taken here)
	return []


func team_of(_pid: int) -> int:
	return 0


func team_ids(_t: int) -> Array:
	return []


func respawn(p, where = null) -> void:
	game._x_log.append(["respawn", p.peer_id, [where.x, where.y, where.z]])


func end_round(winners: Array) -> void:
	game._x_log.append(["end", winners.duplicate()])


func _spawn_my_bots(_n: int) -> void:
	pass


func _lab_tick(_dt: float) -> void:
	pass
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS, "swaps": {
		"timeout_winners": [["super.timeout_winners()", "_r_timeout_winners()"]],
		# (the fake props are RefCounted, not Node3D: only the static return types change)
		"spawn_item": [[") -> Node3D:", "):"]],
		"_reprice": [[") -> Node3D:", "):"]],
		"overtime_begin": [["var f := spawn_item", "var f = spawn_item"]],
		"_events_tick": [["var f := spawn_item", "var f = spawn_item"]],
		"overtime_pick": [["super.overtime_pick(", "_r_overtime_pick("]]}})
	var mode_src := c.cut("res://scripts/modes/mode.gd", {"funcs": ["players", "bump", "pname_of"]})
	var round_src := c.cut("res://scripts/modes/round_mode.gd", {"funcs": ["timeout_winners", "overtime_pick"],
		"rename": {"timeout_winners": "_r_timeout_winners", "overtime_pick": "_r_overtime_pick"}})
	S = c.build("yard_sale", ["extends RefCounted", SHIMS, body, mode_src, round_src])
	return S != null


static func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out


func _drain(m) -> Array:
	var calls: Array = m.game._x_log.duplicate()
	m.game._x_log.clear()
	return calls


func _q(x: float) -> float:
	return roundf(x * 32.0) / 32.0


func _qv(v: Vector3) -> Vector3:
	return (v * 32.0).round() / 32.0


func _body(m, pid: int, pos: Vector3, nm := ""):
	var p = m.FakeP.new()
	p.peer_id = pid
	p.pname = nm
	p.global_position = pos
	p._x_log = m.game._x_log
	m.game.players_by_peer[pid] = p
	return p


func run(w) -> void:
	if not _build():
		return
	var m = S.new()
	var out := {}
	for c in CONSTS:
		var v = m.get(c)
		if v is Vector3:
			v = Cut.v3(v)
		elif v is Color:
			v = [v.r, v.g, v.b]
		elif v is Array and not v.is_empty() and v[0] is Vector3:
			v = v.map(func(x): return Cut.v3(x))
		out[c.to_lower()] = v
	out["round_time"] = m.round_time
	var hh := {}
	for k in m.KINDS:
		hh[k] = m._half_height(m._item_data(k))
	out["half_h"] = hh
	w.write_case("consts", SRC, [{"id": "consts", "in": {}, "out": out}])

	var g := RandomNumberGenerator.new()
	g.seed = 1324
	var items: Array = []
	for n in range(1, 17):
		for i in n + 1:
			m = S.new()
			for k in n:
				m._x_every.append(k + 1)
			items.append({"id": "ring %d/%d" % [i, n], "in": {"op": "ring", "i": i, "n": n},
				"out": {"v": [Cut.v3(m._ring_pos(i, n)), Cut.v3(m.round_spawn(1, i))]}})
	items.append({"id": "slots", "in": {"op": "slots"}, "out": {"v": m._slots().map(func(x): return Cut.v3(x))}})
	for k in 60:
		m = S.new()
		var bl: Array = []
		for j in g.randi_range(0, 18):
			var c: Vector3 = m._ring_pos(g.randi_range(0, 31), 32) if g.randf() < 0.7 else _qv(Vector3(g.randf_range(-9, 9), 0, g.randf_range(-9, 9)))
			m.blankets[10 + j] = c
			bl.append(Cut.v3(c))
		items.append({"id": "free#%d" % k, "in": {"op": "free", "blankets": bl}, "out": {"v": Cut.v3(m.free_blanket_spot())}})
	for k in 40:
		m = S.new()
		var s := 50 + k
		seed(s)
		var picks: Array = []
		for j in 10:
			picks.append(m._pick_kind())
		items.append({"id": "pick#%d" % k, "in": {"op": "pick", "seed": s}, "out": {"v": picks}})
	for k in 120:
		m = S.new()
		var bl: Array = []
		for j in g.randi_range(0, 6):
			var c: Vector3 = m._ring_pos(j, 6)
			m.blankets[10 + j] = c
			bl.append(Cut.v3(c))
		var pos := _qv(Vector3(g.randf_range(-10, 10), g.randf_range(0, 1.5), g.randf_range(-10, 10)))
		if k % 3 == 0 and not bl.is_empty():
			pos = m.blankets[10] + _qv(Vector3(g.randf_range(-1.4, 1.4), g.randf_range(0, 1.3), g.randf_range(-1.4, 1.4)))
		items.append({"id": "at#%d" % k, "in": {"op": "at", "blankets": bl, "pos": Cut.v3(pos)}, "out": {"v": m._blanket_at(pos)}})
	for k in 200:
		var pos := _qv(Vector3(g.randf_range(-5, 5), 0, g.randf_range(-4, 4)))
		var a := g.randf_range(-PI, PI)
		var dir := Vector3(cos(a), 0, sin(a))
		var tgt := _qv(Vector3(g.randf_range(-6, 6), 0, g.randf_range(-5, 5)))
		items.append({"id": "steer#%d" % k, "in": {"op": "steer", "pos": Cut.v3(pos), "dir": Cut.v3(dir), "tgt": Cut.v3(tgt)},
			"out": {"v": Cut.v3(m._steer(pos, dir, tgt))}})
	w.write_case("misc", SRC, items)

	items = []
	for sc in 12:
		items.append(_session(g, sc))
	w.write_case("sessions", SRC, items)


func _state(m) -> Dictionary:
	var its: Array = []
	for it in m.items:
		its.append([it.eid, it.value, it.pname, it.get_meta("bank", 0), it.get_meta("raided_from", 0),
			it.get_meta("snatch_until", -1.0), it.get_meta("nograb", false), Cut.v3(it.linear_velocity)])
	var grab: Array = []
	for pid in m.game.players_by_peer:
		var p = m.game.players_by_peer[pid]
		grab.append([pid, p.grab_target.eid if p.grab_target != null else 0, p.grab_lock])
	var barb = null
	if m.barb != null:
		barb = [m.barb.eid, Cut.v3(m.barb.angular_velocity), m.barb.state]
	return {"items": its, "blankets": m.blankets.keys(), "stash": _pairs(m.stash), "points": _pairs(m.round_points),
		"clock": m._clock, "restock_t": m._restock_t, "ev_done": m._ev_done.keys(), "half": m.half_kind, "rain_t": m.rain_t,
		"rain_warn": m._rain_warn, "rain_fx": m._rain_fx, "barb": barb, "barb_tgt": m._barb_tgt.eid if m._barb_tgt != null else 0,
		"barb_buy": m._barb_buy, "barb_rest": m._barb_rest, "barb_state": m._barb_state, "barb_last": Cut.v3(m._barb_last),
		"barb_moved": m._barb_moved, "barb_skip": m._barb_skip, "stolen": _pairs(m.stolen), "snatches": _pairs(m.snatches),
		"bought": m.barb_bought, "halved": m._halved, "soaked": m._soaked, "rains": m._rains, "ot_rounds": m._ot_rounds,
		"grab": grab, "lines": m.round_lines()}


func _session(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var s := 4400 + sc
	seed(s)
	m.round_time = [20.0, 30.0, 60.0][sc % 3]
	var rows: Array = []
	var n := g.randi_range(1, 7)
	for j in n:
		var pid := 20 + j
		var kind := g.randi_range(0, 2)   # 0 roster name, 1 body name, 2 nameless body
		var nm := "Y%d" % j
		_body(m, pid, Vector3(0, 1, 0), nm if kind == 1 else "")
		m.game.players_by_peer[pid].mass = 70.0
		if kind == 0:
			m.Net.players[pid] = {"name": nm}
		m._x_every.append(pid)
		rows.append([pid, kind, nm])
	m.setup_round(1)
	var steps: Array = [{"calls": _drain(m), "state": _state(m)}]
	var ops: Array = []
	var ot_at := g.randi_range(100, 200) if sc % 2 == 1 else 9999
	for k in g.randi_range(150, 300):
		var dt := 1.0 / 60.0 if g.randf() < 0.3 else g.randf_range(0.08, 0.25)
		var op := {"dt": dt}
		if k == ot_at:
			m.overtime = true
			m._ot_tied = m._x_every.slice(0, mini(2, m._x_every.size()))
			op["ot"] = m._ot_tied.duplicate()
			m.overtime_begin(m._ot_tied)
		var its_in: Array = []
		var live: Array = m.items.duplicate()
		for it in live:
			var r := g.randf()
			if r < 0.9:
				pass   # where physics left it (still)
			elif r < 0.94:
				var bl: Array = m.blankets.values()
				if not bl.is_empty():
					it.global_position = bl[g.randi_range(0, bl.size() - 1)] + _qv(Vector3(g.randf_range(-1.2, 1.2), 0.3, g.randf_range(-1.2, 1.2)))
			elif r < 0.97:
				it.global_position = _qv(Vector3(g.randf_range(-12, 12), g.randf_range(0.2, 1.2), g.randf_range(-12, 12)))
			else:
				it.global_position = _qv(Vector3(g.randf_range(-15, 15), g.randf_range(-4, 1), g.randf_range(-15, 15)))
			it.linear_velocity = _qv(Vector3(g.randf_range(-1, 1), 0, g.randf_range(-1, 1))) if g.randf() < 0.8 else _qv(Vector3(g.randf_range(-6, 6), g.randf_range(-2, 2), g.randf_range(-6, 6)))
			if g.randf() < 0.01:
				it.health = _q(g.randf_range(0.2, 1.0))
			if g.randf() < 0.004:
				it.dead = true
			its_in.append([it.eid, Cut.v3(it.global_position), Cut.v3(it.linear_velocity), it.health, it.dead])
		op["items"] = its_in
		var pl: Array = []
		for r in rows:
			var p = m.game.players_by_peer[r[0]]
			if g.randf() < 0.3:
				p.global_position = _qv(Vector3(g.randf_range(-12, 12), 1, g.randf_range(-12, 12)))
				if g.randf() < 0.4 and m.blankets.has(r[0]):
					p.global_position = m.blankets[r[0]] + _qv(Vector3(g.randf_range(-1.6, 1.6), 1, g.randf_range(-1.6, 1.6)))
				if g.randf() < 0.03:
					p.global_position.x = 14.0
			p.linear_velocity = _qv(Vector3(g.randf_range(-4, 4), 0, g.randf_range(-4, 4)))
			p.knocked = 0.0 if g.randf() < 0.9 else 0.5
			if g.randf() < 0.15:
				var choices: Array = m.items.filter(func(x): return not x.dead)
				p.grab_target = choices[g.randi_range(0, choices.size() - 1)] if not choices.is_empty() and g.randf() < 0.7 else null
				p.grab_time = _q(g.randf_range(0, 3))
			pl.append([r[0], Cut.v3(p.global_position), Cut.v3(p.linear_velocity), p.knocked,
				p.grab_target.eid if p.grab_target != null else 0, p.grab_time])
		op["players"] = pl
		if m.barb != null:
			m.barb.global_position = _qv(m.barb.global_position + Vector3(g.randf_range(-0.6, 0.6), 0, g.randf_range(-0.6, 0.6)))
			if g.randf() < 0.1 and m._barb_tgt != null and is_instance_valid(m._barb_tgt):
				m.barb.global_position = _qv(m._barb_tgt.global_position + Vector3(0.5, 0.25, 0))
			m.barb.linear_velocity = _qv(Vector3(g.randf_range(-2, 2), 0, g.randf_range(-2, 2)))
			m.barb.yaw = _q(g.randf_range(-PI, PI))
			if g.randf() < 0.05:
				m.barb.set_meta("grabbers", g.randi_range(0, 1))
			op["barb"] = [Cut.v3(m.barb.global_position), Cut.v3(m.barb.linear_velocity), m.barb.global_basis.get_euler().y, m.barb.get_meta("grabbers", 0) if m.barb.has_meta("grabbers") else -1]
		ops.append(op)
		m._bt += dt
		m._cleanup_items()
		m.round_tick(dt)
		var st := {"calls": _drain(m)}
		var big := false
		for c in st.calls:
			if not c[0] in ["force", "barb_force", "sfx", "respawn"]:
				big = true
		if k % 15 == 0 or big:
			st["state"] = _state(m)
		steps.append(st)
		var ended := false
		for c in st.calls:
			if c[0] == "end":
				ended = true
		if ended:
			break   # (the round machine ends the round)
	var tw: Array = m.timeout_winners()
	var pick: Array = m.overtime_pick(m._x_every)
	return {"id": "session#%d seed=%d" % [sc, s], "in": {"seed": s, "round_time": m.round_time, "rows": rows, "ops": ops},
		"out": {"steps": steps, "end": {"timeout": tw, "pick": pick, "best": _pairs(m.best_haul), "banked": _pairs(m.match_banked),
			"total": m._banked_total, "round_winners": m._round_winners, "calls": _drain(m)}}}
