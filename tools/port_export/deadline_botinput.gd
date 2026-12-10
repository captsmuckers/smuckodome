extends RefCounted
## Golden cases: the Deadline bots' input (games/deadline/game.gd:6948-7198 bot_input / _bot_vary / _bot_input_raw; C#:
## port/core/Deadline/DeadlineBots.Input.cs; test: port/tests/Deadline/DeadlineBotInputTests.cs, card P4-DL-29).
##   sessions: 80 seeded squads (players UP / DOWN / BENCH / OUT, some in the elevator car, money, slots, perks, nades,
##             reloads; coworkers of every kind and state; open doors, power, boards, the FIRE ALARM, the copier, the
##             box, power-ups; the stage, elevator or not; Net.lab "" (skills vary) or a lab). Then 8 ticks: _now and t
##             step on, and bot_input(pid, t) runs for every player. After each call: the input (m, a, b; {} = null),
##             _bwhy, the player's current slot and the call log.
## The engine half is logged shims: _bot_press (world buttons: reach, sight, buttons.press), _bot_heckle (the pie pile
## on the balcony: entities), buttons.aim_at, _bot_spot (buttons.spot_for); the bot brain's skill is 0.5
## (_deadline_game.gd's BotBrain) and its memory a plain dictionary per pid (BotBrain.mem keys a node's meta).
## _clear_line, _team_center and every rule helper run for real. Built on tools/port_export/_deadline_game.gd.

const G = preload("res://tools/port_export/_deadline_game.gd")
const Cut = preload("res://tools/port_export/_cut.gd")
const SRC := "games/deadline/game.gd"

const CONSTS := ["START_MONEY", "FIRST_BREAK", "HITS", "WEAPONS", "NADE_START", "SLOTS", "ROLLS", "PERK_INFO", "BOX_PRICE",
	"COPIER_PRICE", "MAX_PERKS", "COPY_REFILL", "SURPLUS_PRICE", "REVIVE_R", "TRAP_PRICE", "NADE_BIT"]
const VARS := ["pl", "stage", "round_no", "box", "sale", "copier", "power", "door_paid", "room_open", "grid", "perks", "_now",
	"surplus_t", "traps", "drops", "_bot_goals", "rides", "boards", "_train_dir", "workaholic_bot", "_bwhy"]
const FUNCS := ["bot_input", "_bot_vary", "_bot_input_raw", "_team_center", "_on_floor", "_clear_line", "_gun_score", "_dry",
	"_owns", "_bot_wants", "_perk_index", "_z_spot", "_nearest_z", "_bot_window", "_bot_train", "_bot_flee", "_bot_go",
	"_bot_nade_ok", "_bot_spend_goal", "_bot_door", "_bot_box_door", "_bot_pos", "_door_side", "_bot_rides", "_pstate",
	"_weapon", "mag_of", "res_of", "_fill", "_cur_weapon", "_held", "_can_reload", "box_price", "_box_pos", "_box_at",
	"_box_spots", "_shift_n", "_is_bot", "in_cab", "_nslots", "_full", "_bkey"]

const EXTRA := """
class FakeButtons:
	var log: Array = []
	func aim_at(pid: int, key: String) -> void:
		log.append(["aim_at", pid, key])


var buttons := FakeButtons.new()
var _bmem := {}


func players() -> Array:
	return game.players_by_peer.values()


func _lab_stays(_pid: int) -> bool:
	return false


func _bot_spot(bid: String) -> Vector2:
	log.append(["bot_spot", bid])
	return Vector2(float(bid.length()) - 10.0, -2.0)


func _bot_press(pid: int, _s: Dictionary, bid: String) -> void:
	log.append(["press", pid, bid])


func _bot_heckle(p, _t: float) -> Dictionary:
	log.append(["heckle", p.peer_id])
	_bwhy = "heckle"
	return {"m": Vector2(0.5, 0.0), "a": Vector3(0, 0, 1), "b": 2}


func _bb_mem(pid: int) -> Dictionary:
	if not _bmem.has(pid):
		_bmem[pid] = {}
	return _bmem[pid]


func _bb_reaction(pid: int) -> float:
	return lerpf(0.75, 0.18, BotBrain.skill(pid))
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


func run(w) -> void:
	var walk := Cut.func_src(FileAccess.get_file_as_string("res://games/deadline/crowd.gd"), "_walk_cell").replace("func _walk_cell(", "func _crowd_walk_cell(")
	var scr: GDScript = G.new().build("deadline_botinput", {"consts": CONSTS, "vars": VARS, "funcs": FUNCS,
		"swaps": {"_bot_go": [["crowd._walk_cell(to)", "_crowd_walk_cell(to)"]],
			"bot_input": [["BotBrain.mem(self, pid)", "_bb_mem(pid)"], ["BotBrain.reaction(pid)", "_bb_reaction(pid)"]]}},
		EXTRA + "\n\n" + walk)
	if scr == null:
		return
	var W: Array = scr.get_script_constant_map()["WEAPONS"].keys()
	var PK: Array = scr.get_script_constant_map()["PERK_INFO"].keys()
	var Floor = preload("res://games/deadline/floor.gd")
	var g := RandomNumberGenerator.new()
	g.seed = 6948
	var items: Array = []
	for k in 80:
		var m = scr.new()
		m.buttons.log = m.log
		m.Net.lab = "" if k % 4 != 3 else "deadline_shift"
		m.grid = m.Grid.new()
		m.round_no = g.randi_range(1, 14)
		m.power = g.randf() < 0.5
		m.box.spot = g.randi_range(0, 7)
		m.perks = Floor.classic_perks()
		m.stage = ["wave", "wave", "wave", "elevator", "break"][g.randi_range(0, 4)]
		m.workaholic_bot = [0, 940, 2][g.randi_range(0, 2)]
		m._now = snappedf(g.randf_range(0.0, 50.0), 0.01)
		m.door_paid.resize(Floor.DOORS.size())
		m.room_open.resize(Floor.ROOMS.size())
		var doors: Array = []
		for d in Floor.DOORS.size():
			var open := g.randf() < 0.45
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
		var trap0: String = ["ready", "ready", "on", "cool"][g.randi_range(0, 3)]
		m.traps[0].state = trap0
		var players: Array = []
		var n: int = g.randi_range(1, 4)
		for j in n:
			var pid: int = [1, 2, 940, 941][j]
			var pos: Vector3
			var where := g.randf()
			if where < 0.15:
				pos = Vector3(snappedf(g.randf_range(-1.5, 1.5), 0.1), 1.0, snappedf(g.randf_range(17.5, 20.5), 0.1))
			elif where < 0.35:
				pos = Vector3(snappedf(g.randf_range(-5.4, -2.6), 0.1), 1.0, snappedf(g.randf_range(-2.8, -1.2), 0.1))   # by the shimmed button spots
			elif g.randf() < 0.5:
				pos = Vector3(snappedf(g.randf_range(-14.0, 14.0), 0.1), 1.0, snappedf(g.randf_range(-6.0, 5.0), 0.1))   # the Cubicle Farm
			else:
				pos = Vector3(snappedf(g.randf_range(-30.0, 30.0), 0.1), 1.0, snappedf(g.randf_range(-25.0, 16.0), 0.1))
			var p = G.add_player(m, pid, pos)
			p.aim_flat = Vector3(snappedf(g.randf_range(-1.0, 1.0), 0.01), 0.0, -1.0).normalized()
			if pid < 940:
				m.Net.peers.append(pid)
			else:
				m.Net.bots.append(pid)
			var s: Dictionary = m._pstate(pid)
			s.st = [0, 0, 0, 0, 1, 2, 3][g.randi_range(0, 6)]
			s["$"] = g.randi_range(0, 8000) if g.randf() < 0.75 else 0
			for i in g.randi_range(0, 2):
				var wp: Dictionary = m._weapon(W[g.randi_range(1, W.size() - 1)], g.randf() < 0.2)
				var r := g.randf()
				if r < 0.25:
					wp.ammo = 0
					wp.res = 0
				elif r < 0.5:
					wp.ammo = g.randi_range(0, 3)
				s.slots.append(wp)
			if g.randf() < 0.3:
				(s.slots[0] as Dictionary).ammo = g.randi_range(0, 4)
				(s.slots[0] as Dictionary).res = [0, 0, 24][g.randi_range(0, 2)]
			if g.randf() < 0.12:
				for wd in s.slots:
					wd.ammo = 0
					wd.res = 0
			s.cur = g.randi_range(0, (s.slots as Array).size() - 1)
			for pk in PK:
				if g.randf() < 0.15:
					s.perks.append(pk)
			s.nades = g.randi_range(0, 3)
			s.nade_cd = 0.0 if g.randf() < 0.7 else m._now + 1.0
			s.rl = 0.0 if g.randf() < 0.8 else 0.5
			s.spins = g.randi_range(0, 2)
			s.free_spin = 1 if g.randf() < 0.15 else 0
			players.append({"pid": pid, "pos": G.v3(pos), "aim": G.v3(p.aim_flat), "st": s.st, "money": s["$"],
				"slots": (s.slots as Array).map(func(x): return [x.w, x.ammo, x.res, x.up]), "cur": s.cur, "perks": s.perks.duplicate(),
				"nades": s.nades, "nade_cd": s.nade_cd, "rl": s.rl, "spins": s.spins, "free_spin": s.free_spin})
		var pids: Array = m.pl.keys()
		var cst: String = ["idle", "idle", "jam", "ready"][g.randi_range(0, 3)]
		m.copier.state = cst
		m.copier.owner = pids[g.randi_range(0, pids.size() - 1)] if cst == "ready" else 0
		var bst: String = ["idle", "idle", "spin", "offer"][g.randi_range(0, 3)]
		m.box.state = bst
		m.box.owner = pids[g.randi_range(0, pids.size() - 1)] if bst != "idle" else 0
		m.box.item = W[g.randi_range(1, W.size() - 1)] if bst == "offer" else ""
		var drops: Array = []
		for j in g.randi_range(0, 2):
			var dr := {"k": g.randi_range(0, 5), "pos": Vector2(snappedf(g.randf_range(-15.0, 15.0), 0.1), snappedf(g.randf_range(-8.0, 8.0), 0.1)), "t": 20.0}
			m.drops.append(dr)
			drops.append({"k": dr.k, "pos": G.v2(dr.pos)})
		var zeds: Array = []
		var nz: int = [0, 1, 3, 6, 10][g.randi_range(0, 4)]
		var near: Vector3 = m.game.players_by_peer[pids[0]].global_position
		for j in nz:
			var zx: float
			var zz: float
			if g.randf() < 0.6:
				zx = snappedf(near.x + g.randf_range(-9.0, 9.0), 0.1)
				zz = snappedf(near.z + g.randf_range(-9.0, 9.0), 0.1)
			else:
				zx = snappedf(g.randf_range(-25.0, 25.0), 0.1)
				zz = snappedf(g.randf_range(-20.0, 15.0), 0.1)
			var d := {"id": j + 1, "k": [0, 0, 0, 1, 2, 3, 4, 5][g.randi_range(0, 7)], "x": zx, "z": zz, "y": 0.0,
				"st": [0, 1, 3, 3, 3, 3, 4, 6, 8][g.randi_range(0, 8)], "e": {"kind": "window", "w": g.randi_range(0, Floor.WINDOWS.size() - 1)}}
			m.crowd.z[d.id] = d
			zeds.append(d.duplicate(true))
		var now0: float = m._now
		var steps: Array = []
		for step in 8:
			m._now += 0.37
			var t: float = 3.0 + step * 0.37 + float(k % 5) * 0.11
			for pid in pids:
				var o: Dictionary = m.bot_input(pid, t)
				var row := []
				if o.is_empty():
					row = [pid, null]
				else:
					row = [pid, G.v2(o.m), G.v3(o.a), int(o.b)]
				steps.append({"step": step, "in": row, "why": m._bwhy, "cur": m.pl[pid].cur, "mem": _j(m._bmem.get(pid, {})),
					"log": _j(m.log)})
				m.log.clear()
		items.append({"id": "botinput#%d" % k, "in": {"lab": m.Net.lab, "round": m.round_no, "power": m.power, "box_spot": m.box.spot,
			"box": {"state": bst, "owner": m.box.owner, "item": m.box.item}, "copier": {"state": cst, "owner": m.copier.owner},
			"stage": m.stage, "workaholic": m.workaholic_bot, "now": now0, "doors": doors, "boards": m.boards[0],
			"trap0": trap0, "players": players, "zeds": zeds, "drops": drops}, "out": {"steps": steps}})
	w.write_case("sessions", SRC, items)
