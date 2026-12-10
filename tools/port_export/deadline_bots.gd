extends RefCounted
## Golden cases: the Deadline bots' decisions, games/deadline/game.gd:6948-7727 (C#: port/core/Deadline/DeadlineBots.*.cs;
## test: port/tests/Deadline/DeadlineBotTests.cs, cards P4-DL-29 / 30 / 31). Card P4-DL-21, part `deadline_bots`.
##   helpers: _gun_score, _dry, _owns, _bot_wants, _perk_index, _room_of_pos, _door_side, _z_spot, _nearest_z,
##            _bot_window, _bot_train, _bot_flee, _bot_go, _bot_nade_ok, _bot_spend_goal, _bot_free_hand on seeded
##            states (the walk grid with seeded doors; coworkers around).
## crowd._walk_cell is crowd.gd's own function, cut in. The walk to a button (buttons.spot_for, the world buttons: engine) and _clear_line (a physics ray) are shims: the
## spot is the button's object position from floor.gd's tables, the line is clear unless a coworker stands on it.
## bot_input / _bot_input_raw (6948-7198) and _drive_bots / _unwedge / _wedge_probe drive bodies: the engine labs
## (shift, buttons) gate them.

const G = preload("res://tools/port_export/_deadline_game.gd")
const Cut = preload("res://tools/port_export/_cut.gd")
const SRC := "games/deadline/game.gd"

const CONSTS := ["START_MONEY", "FIRST_BREAK", "HITS", "WEAPONS", "NADE_START", "SLOTS", "ROLLS", "PERK_INFO", "BOX_PRICE",
	"COPIER_PRICE", "MAX_PERKS", "COPY_REFILL", "SURPLUS_PRICE"]
const VARS := ["pl", "stage", "round_no", "box", "sale", "copier", "power", "door_paid", "room_open", "grid", "perks", "_now",
	"surplus_t", "traps", "stage_t", "_bot_goals", "rides", "shift_end", "elevator_t", "boards", "_train_dir", "workaholic_bot"]
const FUNCS := ["_gun_score", "_dry", "_owns", "_bot_wants", "_perk_index", "_room_of_pos", "_door_side", "_z_spot",
	"_nearest_z", "_bot_window", "_bot_train", "_bot_flee", "_bot_go", "_bot_nade_ok", "_bot_spend_goal", "_bot_free_hand",
	"_bot_door", "_bot_box_door", "_bot_pos", "_bot_rides", "_pstate", "_weapon", "mag_of", "res_of", "_fill", "_cur_weapon",
	"_held", "box_price", "_box_pos", "_box_at", "_box_spots", "_shift_n", "_is_bot", "in_cab", "_nslots", "_full"]

const EXTRA := """
func _clear_line(from: Vector2, to: Vector2) -> bool:
	return true


func players() -> Array:
	return game.players_by_peer.values()


func _lab_stays(_pid: int) -> bool:
	return false


## buttons.spot_for (the world buttons: engine): a stand-in spot so the goal maths is exercised
func _bot_spot(bid: String) -> Vector2:
	log.append(["bot_spot", bid])
	return Vector2(float(bid.length()) - 10.0, -2.0)


func _bkey(bid: String) -> String:
	return bid
"""


func run(w) -> void:
	var walk := Cut.func_src(FileAccess.get_file_as_string("res://games/deadline/crowd.gd"), "_walk_cell").replace("func _walk_cell(", "func _crowd_walk_cell(")
	var scr: GDScript = G.new().build("deadline_bots", {"consts": CONSTS, "vars": VARS, "funcs": FUNCS,
		"swaps": {"_bot_go": [["crowd._walk_cell(to)", "_crowd_walk_cell(to)"]]}}, EXTRA + "\n\n" + walk)
	if scr == null:
		return
	var W: Array = scr.get_script_constant_map()["WEAPONS"].keys()
	var PK: Array = scr.get_script_constant_map()["PERK_INFO"].keys()
	var Floor = preload("res://games/deadline/floor.gd")
	var g := RandomNumberGenerator.new()
	g.seed = 7202
	var items: Array = []
	for k in 60:
		var m = scr.new()
		m.Net.lab = ""
		m.grid = m.Grid.new()
		m.round_no = g.randi_range(1, 14)
		m.power = g.randf() < 0.5
		m.box.spot = g.randi_range(0, 7)
		m.perks = Floor.classic_perks()
		m.door_paid.resize(Floor.DOORS.size())
		m.room_open.resize(Floor.ROOMS.size())
		var doors: Array = []
		for d in Floor.DOORS.size():
			var open := g.randf() < 0.4
			m.door_paid[d] = -1 if open else 0
			if open:
				doors.append(d)
				m.grid.set_door(d, true)
		for r in Floor.ROOMS.size():
			m.room_open[r] = r == Floor.FARM
		for d in doors:
			m.room_open[Floor.DOORS[d][2]] = true
			m.room_open[Floor.DOORS[d][3]] = true
		m.boards.resize(Floor.WINDOWS.size())
		m.boards.fill(g.randi_range(0, 5))
		var players: Array = []
		for j in g.randi_range(1, 4):
			var pid: int = [1, 2, 940, 941][j - 1]
			var pos := Vector3(snappedf(g.randf_range(-20.0, 20.0), 0.1), 1.0, snappedf(g.randf_range(-15.0, 15.0), 0.1))
			G.add_player(m, pid, pos)
			if pid < 940:
				m.Net.peers.append(pid)
			var s: Dictionary = m._pstate(pid)
			s["$"] = g.randi_range(0, 8000)
			for i in g.randi_range(0, 2):
				var wp: Dictionary = m._weapon(W[g.randi_range(1, W.size() - 1)], g.randf() < 0.2)
				if g.randf() < 0.3:
					wp.ammo = 0
					wp.res = 0
				s.slots.append(wp)
			for pk in PK:
				if g.randf() < 0.2:
					s.perks.append(pk)
			players.append({"pid": pid, "pos": G.v3(pos), "money": s["$"], "slots": (s.slots as Array).map(func(x): return [x.w, x.ammo, x.res, x.up]),
				"perks": s.perks.duplicate()})
		var zeds: Array = []
		for j in g.randi_range(0, 6):
			var d := {"id": j + 1, "k": g.randi_range(0, 5), "x": snappedf(g.randf_range(-25.0, 25.0), 0.1), "z": snappedf(g.randf_range(-20.0, 15.0), 0.1),
				"y": 0.0, "st": [0, 3, 3, 3, 8, 1][g.randi_range(0, 5)], "e": {"kind": "window", "w": g.randi_range(0, Floor.WINDOWS.size() - 1)}}
			m.crowd.z[d.id] = d
			zeds.append(d.duplicate())
		var out := {}
		var pid0: int = m.pl.keys()[0]
		var s0: Dictionary = m.pl[pid0]
		out["gun_score"] = (s0.slots as Array).map(func(x): return scr._gun_score(x))
		out["dry"] = (s0.slots as Array).map(func(x): return scr._dry(x))
		out["owns"] = W.map(func(x): return scr._owns(s0, x))
		out["wants"] = (W + PK + ["BOX", "COPIER"]).map(func(x): return m._bot_wants(s0, x))
		out["perk_index"] = (PK + ["NOPE"]).map(func(x): return m._perk_index(x))
		var pts: Array = []
		for j in 12:
			pts.append(Vector2(snappedf(g.randf_range(-40.0, 40.0), 0.1), snappedf(g.randf_range(-31.0, 17.0), 0.1)))
		out["room_of_pos"] = pts.map(func(v): return m._room_of_pos(v))
		out["bot_window"] = pts.map(func(v): return m._bot_window(v))
		out["nearest_z"] = pts.map(func(v): return [m._nearest_z(v, 8.0), m._nearest_z(v, 30.0, true)])
		out["z_spot"] = zeds.map(func(d): return G.v2(m._z_spot(m.crowd.z[d.id])))
		var dsides: Array = []
		for d in Floor.DOORS.size():
			dsides.append([G.v2(m._door_side(d, Floor.DOORS[d][2])), G.v2(m._door_side(d, Floor.DOORS[d][3])), m._bot_door(d).map(func(x): return G.v2(x) if x is Vector2 else x)])
		out["door_side"] = dsides
		out["box_door"] = m._bot_box_door()
		var goes: Array = []
		for j in 8:
			goes.append(G.v2(m._bot_go(pts[j], pts[(j + 3) % 12])))
		out["go"] = goes
		out["flee"] = [G.v2(m._bot_flee(pts[0], pts[1])), G.v2(m._bot_flee(pts[2], pts[2]))]
		out["nade_ok"] = [m._bot_nade_ok(pts[0], pts[1]), m._bot_nade_ok(pts[3], pts[3] + Vector2(3, 0))]
		var goals: Array = []
		for pid in m.pl:
			var goal: Array = m._bot_spend_goal(pid, m.pl[pid])
			goals.append([pid, goal.map(func(x): return G.v2(x) if x is Vector2 else x)])
		out["spend_goal"] = goals
		var trains: Array = []
		for pid in m.pl:
			trains.append([pid, m._bot_rides(pid), G.v2(m._bot_train(pid, m._bot_pos(pid)))])
		out["train"] = trains
		out["log"] = m.log.duplicate(true)
		items.append({"id": "bots#%d" % k, "in": {"round": m.round_no, "power": m.power, "box_spot": m.box.spot, "doors": doors,
			"boards": m.boards[0], "players": players, "zeds": zeds, "points": pts.map(func(v): return G.v2(v))}, "out": out})
	w.write_case("helpers", SRC, items)
