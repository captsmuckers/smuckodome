extends RefCounted
## Golden cases: the server side of the world buttons in games/deadline/game.gd (C#: port/core/Deadline/DeadlineRules.Buttons.cs;
## test: port/tests/Deadline/DeadlineButtonsTests.cs, card P4-DL-26). Area `deadline_buttons`.
##   sessions: 60 seeded squads (stage, elevator clock, power, boards, doors, the box / a BUDGET SURPLUS box, THE AUGMENTOR)
##             and a script of ["press", pid, bid] (on_button), ["enabled", pid, bid] (button_enabled), ["refused", pid, bid, why]
##             (button_refused), ["hold", pid, bid, dt, n] (on_hold n times), ["step", dt, n] (_box_step on the box n times),
##             ["take", pid, bid] (take_box: on = a non-empty AABB; every taker volume is in the tree), ["near", x, z]
##             (_window_near), ["yaw", deg] (_yaw_n, _face_off). After each: what the op returned, every player's money /
##             earn / board_t / board_w / board_at / board_cash / pa_t, boards, stats.boards, the elevator clock and its
##             warning, the box, and the call log (buttons.flash / aim_at logged as ["flash", pid, zone, bid, text, t, rgba]).
##             What a press does elsewhere is a logged shim: _pay_door, _buy_wall, _buy_perk, _power_on (card 27), _use_box,
##             _use_copier, _open_safe (24), _use_trap (25). _earn (card 06) and in_cab (05) run for real.
## Text swap: take_box's `var cs: CollisionShape3D` -> untyped (the taker volumes are fakes that are always in the tree).
## Built on tools/port_export/_deadline_game.gd.

const G = preload("res://tools/port_export/_deadline_game.gd")
const SRC := "games/deadline/game.gd"

const CONSTS := ["START_MONEY", "FIRST_BREAK", "HITS", "WEAPONS", "NADE_START", "BOX_PRICE", "BOARD_T", "BOARD_CAP", "EL_CLOCKOUT",
	"BTN_OK", "BTN_CHIP", "BTN_SHORT", "BTN_DIM", "REBUILD_R"]
const VARS := ["pl", "stage", "round_no", "box", "sale", "copier", "boards", "door_paid", "power", "stats", "double_t", "_now",
	"elevator_t", "_el_warned", "_cur_lid", "_takers"]
const FUNCS := ["on_button", "take_box", "button_enabled", "_clock_out_press", "button_refused", "on_hold", "_board_tick",
	"_window_near", "_nope", "_box_step", "_yaw_n", "_face_off", "_bkey", "in_cab", "_box_at", "_earn", "_pstate", "_weapon",
	"mag_of", "res_of", "_fill"]

const EXTRA := """
class FakeButtons:
	var calls: Array = []
	func flash(pid: int, zone: String, bid: String, text: String, t: float, col := Color.WHITE) -> void:
		calls.append(["flash", pid, zone, bid, text, t, [col.r, col.g, col.b, col.a]])
	func aim_at(pid: int, key: String) -> void:
		calls.append(["aim_at", pid, key])


class FakeCS:
	var shape := BoxShape3D.new()
	var global_position := Vector3.ZERO
	func is_inside_tree() -> bool:
		return true


var buttons := FakeButtons.new()


func _x_init() -> void:
	buttons.calls = log


func _pay_door(p, _s: Dictionary, d: int) -> void:
	log.append(["pay_door", p.peer_id, d])


func _buy_wall(p, _s: Dictionary, i: int) -> void:
	log.append(["buy_wall", p.peer_id, i])


func _buy_perk(p, _s: Dictionary, i: int) -> void:
	log.append(["buy_perk", p.peer_id, i])


func _power_on(by: int) -> void:
	log.append(["power_on", by])


func _use_box(p, _s: Dictionary, spot := -1) -> void:
	log.append(["use_box", p.peer_id, spot])


func _use_copier(p, _s: Dictionary) -> void:
	log.append(["use_copier", p.peer_id])


func _open_safe(p) -> void:
	log.append(["open_safe", p.peer_id])


func _use_trap(p, _s: Dictionary, i: int) -> void:
	log.append(["use_trap", p.peer_id, i])
"""


static func _j(v):
	if v is Vector2:
		return [v.x, v.y]
	if v is Vector3:
		return [v.x, v.y, v.z]
	if v is Array:
		return v.map(func(x): return _j(x))
	if v is Dictionary:
		var d := {}
		for k in v:
			d[str(k)] = _j(v[k])
		return d
	return v


const BIDS := ["door.%d.%d", "wall.%d", "perk.%d", "breaker", "box.%d", "copier", "pa", "safe", "trap.%d", "clockout", "win.%d",
	"led", "door.%d.%d", "box.%d", "win.%d", "win.%d"]


func _bid(g: RandomNumberGenerator, Floor) -> String:
	var f: String = BIDS[g.randi_range(0, BIDS.size() - 1)]
	if f.begins_with("door"):
		return f % [g.randi_range(0, Floor.DOORS.size() - 1), g.randi_range(0, 1)]
	if f.begins_with("wall"):
		return f % g.randi_range(0, Floor.WALLBUYS.size() - 1)
	if f.begins_with("perk"):
		return f % g.randi_range(0, Floor.PERKS.size() - 1)
	if f.begins_with("box"):
		return f % g.randi_range(0, Floor.BOX_SPOTS.size() - 1)
	if f.begins_with("trap"):
		return f % g.randi_range(0, 2)
	if f.begins_with("win"):
		return f % g.randi_range(0, Floor.WINDOWS.size() - 1)
	return f


func run(w) -> void:
	var scr: GDScript = G.new().build("deadline_buttons", {"consts": CONSTS, "vars": VARS, "funcs": FUNCS,
		"swaps": {"take_box": [["var cs: CollisionShape3D = _takers.get(bid)", "var cs = _takers.get(bid)"]]}}, EXTRA)
	if scr == null:
		return
	var Floor = preload("res://games/deadline/floor.gd")
	var FakeCS = scr.get_script_constant_map()["FakeCS"]
	var g := RandomNumberGenerator.new()
	g.seed = 3193
	var items: Array = []
	for k in 60:
		var m = scr.new()
		m._x_init()
		m.Net.lab = ""
		m.stage = ["break", "wave", "elevator", "elevator", "wait"][g.randi_range(0, 4)]
		m.elevator_t = snappedf(g.randf_range(0.0, 20.0), 0.25)
		m.power = g.randf() < 0.5
		m.double_t = 10.0 if g.randf() < 0.2 else 0.0
		m.boards.resize(Floor.WINDOWS.size())
		for i in Floor.WINDOWS.size():
			m.boards[i] = g.randi_range(0, Floor.BOARDS) if g.randf() < 0.6 else Floor.BOARDS
		m.door_paid.resize(Floor.DOORS.size())
		for i in Floor.DOORS.size():
			m.door_paid[i] = [0, 0, -1, 250][g.randi_range(0, 3)]
		m.box.spot = g.randi_range(0, Floor.BOX_SPOTS.size() - 1)
		m.box.state = ["idle", "spin", "offer", "moving"][g.randi_range(0, 3)]
		m.box.t = snappedf(g.randf_range(0.0, 16.0), 0.25)
		m.box.item = ["KR-45 SMG", "REDACTED", "M1 CARBINE"][g.randi_range(0, 2)]
		m.box.owner = [1, 2, 3][g.randi_range(0, 2)]
		var paid := -1
		if g.randf() < 0.3:
			paid = [10, 950][g.randi_range(0, 1)]
			m.box["paid"] = paid
		var sale_spot := -1
		if g.randf() < 0.3:
			sale_spot = (int(m.box.spot) + 1) % Floor.BOX_SPOTS.size()
			m.sale[sale_spot] = {"spot": sale_spot, "state": "offer", "t": snappedf(g.randf_range(0.0, 12.0), 0.25), "owner": 2, "item": "M1 CARBINE",
				"uses": 0, "limit": 99, "paid": 10}
		m.copier.state = ["idle", "copy", "ready", "jam"][g.randi_range(0, 3)]
		m.copier.owner = [1, 2, 3][g.randi_range(0, 2)]
		for bid in ["copier"] + range(Floor.BOX_SPOTS.size()).map(func(i): return "box.%d" % i):
			var cs = FakeCS.new()
			cs.shape.size = Vector3(1, 2, 1)
			m._takers[bid] = cs
		var players: Array = []
		for j in g.randi_range(1, 3):
			var pid: int = [1, 2, 3][j - 1]
			var pos := Vector3(snappedf(g.randf_range(-12.0, 12.0), 0.1), 1.0, snappedf(g.randf_range(-14.0, 16.0), 0.1))
			if g.randf() < 0.3:
				pos = Vector3(snappedf(g.randf_range(-1.6, 1.6), 0.1), [1.0, 1.0, 3.5][g.randi_range(0, 2)], snappedf(g.randf_range(17.4, 20.6), 0.1))
			G.add_player(m, pid, pos)
			var s: Dictionary = m._pstate(pid)
			s["$"] = g.randi_range(0, 3000)
			s.st = [m.UP, m.UP, m.UP, m.DOWN, m.BENCH][g.randi_range(0, 4)]
			s.board_cash = [0, 0, 190, 200][g.randi_range(0, 3)]
			players.append({"pid": pid, "pos": G.v3(pos), "money": s["$"], "st": s.st, "board_cash": s.board_cash})
		var init := {"stage": m.stage, "elevator_t": m.elevator_t, "power": m.power, "double_t": m.double_t, "boards": m.boards.duplicate(),
			"door_paid": m.door_paid.duplicate(), "box": _j(m.box), "sale": _j(m.sale.values()), "copier": [m.copier.state, m.copier.owner],
			"players": players}
		var pids: Array = m.pl.keys()
		var ops: Array = []
		for j in g.randi_range(6, 16):
			var pid: int = pids[g.randi_range(0, pids.size() - 1)] if g.randf() < 0.95 else 7
			match g.randi_range(0, 9):
				0, 1, 2:
					ops.append(["press", pid, _bid(g, Floor)])
				3:
					ops.append(["enabled", pid, _bid(g, Floor)])
				4:
					ops.append(["refused", pid, _bid(g, Floor), ["disabled", "reach", "disabled"][g.randi_range(0, 2)]])
				5, 6:
					var wb: String = "win.%d" % g.randi_range(0, Floor.WINDOWS.size() - 1) if g.randf() < 0.85 else _bid(g, Floor)
					ops.append(["hold", pid, wb, [1.0 / 60.0, 0.1, 0.25][g.randi_range(0, 2)], g.randi_range(1, 40)])
				7:
					ops.append(["step", [1.0 / 60.0, 0.5, 2.0][g.randi_range(0, 2)], g.randi_range(1, 12)])
				8:
					ops.append(["take", pid, "copier" if g.randf() < 0.3 else ("box.%d" % g.randi_range(0, Floor.BOX_SPOTS.size() - 1) if g.randf() < 0.9 else "pa")])
				_:
					if g.randf() < 0.6:
						var ww := g.randi_range(0, Floor.WINDOWS.size() - 1)
						var geo: Array = Floor.window_geo(ww)
						var at: Vector2 = (geo[0] as Vector2) - (geo[1] as Vector2) * g.randf_range(-1.0, 2.5) + (geo[2] as Vector2) * g.randf_range(-1.5, 1.5)
						ops.append(["near", snappedf(at.x, 0.05), snappedf(at.y, 0.05)])
					else:
						ops.append(["yaw", [0.0, 90.0, -90.0, 180.0, 45.0, 270.0, 12.5][g.randi_range(0, 6)]])
		var steps: Array = []
		for op in ops:
			var ret = null
			m._now += 0.5
			match str(op[0]):
				"press":
					m.on_button(op[1], op[2])
				"enabled":
					ret = m.button_enabled(op[1], op[2])
				"refused":
					m.button_refused(op[1], op[2], op[3])
				"hold":
					for n in int(op[4]):
						m._now += float(op[3])
						m.on_hold(op[1], op[2], op[3])
				"step":
					for n in int(op[2]):
						m._box_step(m.box, op[1])
				"take":
					var bb: AABB = m.take_box(op[1], op[2])
					ret = bb.size != Vector3.ZERO
				"near":
					ret = m._window_near(Vector3(op[1], 1.0, op[2]))
				"yaw":
					ret = [_j(m._yaw_n(op[1])), _j(m._face_off(op[1]))]
			var ps: Array = []
			for pid in m.pl:
				var s2: Dictionary = m.pl[pid]
				ps.append([pid, s2["$"], s2.earn, s2.board_t, s2.get("board_w", 0), s2.get("board_at", 0.0), s2.board_cash, s2.get("pa_t", -9.0)])
			steps.append({"ret": ret, "players": ps, "boards": m.boards.duplicate(), "stat_boards": m.stats.get("boards", 0),
				"elevator_t": m.elevator_t, "el_warned": m._el_warned, "now": m._now, "box": _j(m.box), "log": _j(m.log)})
			m.log.clear()
		items.append({"id": "buttons#%d" % k, "in": {"init": init, "ops": ops},
			"out": {"steps": steps}})
	w.write_case("sessions", SRC, items)
