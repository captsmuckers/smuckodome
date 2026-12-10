extends RefCounted
## Golden cases: buying in games/deadline/game.gd: doors, perks, power, wall guns (C#: port/core/Deadline/DeadlineRules.Buys.cs;
## test: port/tests/Deadline/DeadlineBuysTests.cs, card P4-DL-27). Card P4-DL-21 follow-up, area `deadline_buys`.
##   sessions: 80 seeded squads (each player's body pos in "in") and a script of ["door", pid, d] (_pay_door), ["perk", pid, i] (_buy_perk), ["power", pid]
##             (_power_on), ["wall", pid, i] (_buy_wall), ["give", pid, wname, up] (_give_weapon), ["open", d] (_open_door).
##             After each: every player's money / chipped / perks / max / hp / nades / slots / cur / rl, door_paid, room_open,
##             power, the sum of the walk grid's open bits (doors opened), stats.perks and the call log.
##             _nope (card 26) and _door_node (the door's collider and look: engine) are logged shims.
## Built on tools/port_export/_deadline_game.gd.

const G = preload("res://tools/port_export/_deadline_game.gd")
const SRC := "games/deadline/game.gd"

const CONSTS := ["START_MONEY", "FIRST_BREAK", "HITS", "WEAPONS", "NADE_START", "NADE_MAX", "SLOTS", "PERK_INFO", "MAX_PERKS",
	"COPY_REFILL"]
const VARS := ["pl", "stage", "round_no", "door_paid", "room_open", "grid", "perks", "power", "stats", "double_t", "_now"]
const FUNCS := ["_pay_door", "_open_door", "_buy_perk", "_perk_price", "_power_on", "_buy_wall", "_give_weapon", "_spend", "_earn",
	"_shift_n", "_pstate", "_weapon", "mag_of", "res_of", "_fill", "_full", "_nslots"]

const EXTRA := """
func _nope(pid: int, text: String) -> void:
	log.append(["nope", pid, text])


func _door_node(d: int, closed: bool) -> void:
	log.append(["door_node", d, closed])
"""


func run(w) -> void:
	var scr: GDScript = G.new().build("deadline_buys", {"consts": CONSTS, "vars": VARS, "funcs": FUNCS}, EXTRA)
	if scr == null:
		return
	var W: Array = scr.get_script_constant_map()["WEAPONS"].keys()
	var Floor = preload("res://games/deadline/floor.gd")
	var g := RandomNumberGenerator.new()
	g.seed = 3613
	var items: Array = []
	for k in 80:
		var m = scr.new()
		m.Net.lab = ""
		m.grid = m.Grid.new()
		m.power = g.randf() < 0.3
		var power0: bool = m.power
		m.perks = Floor.classic_perks()
		m.door_paid.resize(Floor.DOORS.size())
		m.door_paid.fill(0)
		m.room_open.resize(Floor.ROOMS.size())
		m.room_open.fill(false)
		m.room_open[Floor.FARM] = true
		var players: Array = []
		for j in g.randi_range(1, 3):
			var pid: int = [1, 2, 940][j - 1]
			var pos := Vector3(snappedf(g.randf_range(-5.0, 5.0), 0.1), 1.0, 0.0)
			G.add_player(m, pid, pos)
			var s: Dictionary = m._pstate(pid)
			s["$"] = [0, 200, 300, 900, 2500, 6000, 20000][g.randi_range(0, 6)]
			if g.randf() < 0.4:
				var wp: Dictionary = m._weapon(W[g.randi_range(1, W.size() - 1)], g.randf() < 0.2)
				if g.randf() < 0.5:
					wp.ammo = 0
				s.slots.append(wp)
			if g.randf() < 0.3:
				s.nades = g.randi_range(0, 4)
			players.append({"pid": pid, "pos": [pos.x, pos.y, pos.z], "money": s["$"], "slots": (s.slots as Array).map(func(x): return [x.w, x.ammo, x.res, x.up]),
				"nades": s.nades})
		var pids: Array = m.pl.keys()
		var ops: Array = []
		for j in g.randi_range(3, 10):
			var pid: int = pids[g.randi_range(0, pids.size() - 1)]
			match g.randi_range(0, 5):
				0, 1:
					ops.append(["door", pid, g.randi_range(0, Floor.DOORS.size() - 1)])
				2:
					ops.append(["perk", pid, g.randi_range(0, 6)])
				3:
					ops.append(["power", pid])
				4:
					ops.append(["wall", pid, g.randi_range(0, Floor.WALLBUYS.size() - 1)])
				_:
					ops.append(["give", pid, W[g.randi_range(0, W.size() - 1)], g.randf() < 0.3] if g.randf() < 0.7 else ["open", g.randi_range(0, Floor.DOORS.size() - 1)])
		var steps: Array = []
		for op in ops:
			match str(op[0]):
				"door":
					m._pay_door(m.game.players_by_peer[op[1]], m.pl[op[1]], op[2])
				"perk":
					m._buy_perk(m.game.players_by_peer[op[1]], m.pl[op[1]], op[2])
				"power":
					m._power_on(op[1])
				"wall":
					m._buy_wall(m.game.players_by_peer[op[1]], m.pl[op[1]], op[2])
				"give":
					m._give_weapon(m.pl[op[1]], op[2], op[3])
				"open":
					m._open_door(op[1], 0)
			var ps: Array = []
			for pid in m.pl:
				var s2: Dictionary = m.pl[pid]
				ps.append([pid, s2["$"], s2.get("chipped", 0), s2.perks.duplicate(), s2.max, s2.hp, s2.get("nades", 0),
					(s2.slots as Array).map(func(x): return [x.w, x.ammo, x.res, x.up]), s2.cur, s2.get("rl", 0.0), s2.get("power", false)])
			var walk: int = Array(m.grid.open).reduce(func(a, b): return a + b, 0)   # (the walk grid's open bits: doors opened)
			var log2: Array = []
			for l in m.log:
				log2.append(l.map(func(x): return [x.x, x.y, x.z] if x is Vector3 else (x.map(func(y): return [y.x, y.y, y.z] if y is Vector3 else y) if x is Array else x)))
			steps.append({"players": ps, "door_paid": m.door_paid.duplicate(), "room_open": m.room_open.duplicate(), "power": m.power,
				"walkable": walk, "perks_bought": m.stats.get("perks", 0), "log": log2})
			m.log.clear()
		items.append({"id": "buys#%d" % k, "in": {"power": power0, "players": players, "ops": ops},
			"out": {"steps": steps}})
	w.write_case("sessions", SRC, items)
