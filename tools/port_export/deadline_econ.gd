extends RefCounted
## Golden cases: the gamble and drop / trap rules of games/deadline/game.gd (C#: port/core/Deadline/DeadlineRules.Gamble.cs,
## DeadlineRules.Drops.cs; test: port/tests/Deadline/DeadlineEconTests.cs, cards P4-DL-24 / 25). Card P4-DL-21, part
## `deadline_econ` (the buttons / buys / text halves, cards 26-28, are still to do).
##   sessions: 60 seeded squads (global seed(s) first: box rolls, moves, jams, drops) with money, perks, slots; a script of
##             ["box", pid, spot] (_use_box), ["copier", pid] (_use_copier), ["slap", pid] (the body's slap_anim set
##             for one tick), ["tick", seconds] (_gamble_tick at 1/60 s: box / sale / copier / drops / traps / egg /
##             voice), ["drop", k, by] (_drop_effect), ["maybe_drop", x, z] (_maybe_drop of a coworker there), ["trap",
##             pid, i] (_use_trap), ["surplus"] (surplus_t = 30 and _sale_open), ["card", x, z] (a keycard drop there).
##             After each: money / spins / free_spin / slots of every player, box, sale, copier, traps, drops, egg, the
##             timers, wet, and the call log. Other cards' helpers are logged shims: _nope, _give_weapon (27), _back_to_work
##             (18); _box_step (card 26) runs for real. _voice_tick (PA routing) and _set_wet's floor slabs are engine.
## Built on tools/port_export/_deadline_game.gd.

const G = preload("res://tools/port_export/_deadline_game.gd")
const SRC := "games/deadline/game.gd"

const CONSTS := ["START_MONEY", "FIRST_BREAK", "HITS", "WEAPONS", "NADE_START", "ROLLS", "BOX_PRICE", "SURPLUS_PRICE",
	"COPIER_PRICE", "TRAP_PRICE", "TRAP_ON", "TRAP_COOL", "DROPS", "DROP_CHANCE", "DROPS_PER_ROUND", "DROP_LIFE", "TRAY_T",
	"SAFE", "UPLOAD", "UPLOAD_T", "RADIOS", "COPY_NAMES", "SLOTS", "BLEED_T", "DOWN_RES", "KILL_PAY", "MARK_RANK", "PERK_INFO", "NADE_MAX"]
const VARS := ["pl", "stage", "round_no", "box", "sale", "copier", "traps", "drops", "_drop_t", "double_t", "pink_t",
	"surplus_t", "_drops_round", "fire_drill", "egg", "power", "boards", "wet", "_now", "stats", "_last_down", "_hurt_kind",
	"down_log", "_marks_out", "hit_marks"]
const FUNCS := ["_use_box", "_use_copier", "_unjam_hit", "_copier_done", "_gamble_tick", "_egg_tick", "_open_safe", "_promotion",
	"_drop_effect", "_maybe_drop", "_use_trap", "_set_wet", "_trap_tick", "_trap_effect", "_in_rect", "_hit_trap",
	"_shafted", "_spend", "_earn", "_mark", "_roll", "box_price", "_box_pos", "_box_at", "_sale_open", "_hurt", "_go_down",
	"_box_step", "_shift_n", "_pstate", "_weapon", "mag_of", "res_of", "_fill", "_cur_weapon", "_held", "_wname"]

const EXTRA := """
func players() -> Array:
	return game.players_by_peer.values()


func _voice_tick(_dt: float) -> void:
	pass   # (the PA / radio voice routing: engine)


func note(pid: int, title: String, kind: String) -> void:
	log.append(["note", pid, title, kind])


func _nope(pid: int, text: String) -> void:
	log.append(["nope", pid, text])


func _give_weapon(s: Dictionary, wname: String, up := false) -> void:
	log.append(["give_weapon", s.name, wname, up])


var _lab := {}
var nodes := {}


func _back_to_work(pid: int) -> void:
	log.append(["back_to_work", pid])


func _c_hurt(from: Vector3) -> void:
	log.append(["c_hurt", [from.x, from.y, from.z]])


func respawn(p, pos: Vector3) -> void:
	log.append(["respawn", p.peer_id, [pos.x, pos.y, pos.z]])
"""


static func _j(v):
	if v is Vector2:
		return [v.x, v.y]
	if v is Vector3:
		return [_j(v.x), _j(v.y), _j(v.z)]
	if v is Array:
		return v.map(func(x): return _j(x))
	if v is Dictionary:
		var d := {}
		for k in v:
			d[str(k)] = _j(v[k])
		return d
	if v is float and is_inf(v):
		return "INF" if v > 0 else "-INF"
	return v


func run(w) -> void:
	var scr: GDScript = G.new().build("deadline_econ", {"consts": CONSTS, "vars": VARS, "funcs": FUNCS}, EXTRA)
	if scr == null:
		return
	var W: Array = scr.get_script_constant_map()["WEAPONS"].keys()
	var PK: Array = scr.get_script_constant_map()["PERK_INFO"].keys()
	var Floor = preload("res://games/deadline/floor.gd")
	var g := RandomNumberGenerator.new()
	g.seed = 2495
	var items: Array = []
	for k in 60:
		var m = scr.new()
		m.Net.lab = ""
		m.Net.dedicated = true
		m.round_no = g.randi_range(1, 12)
		m.power = g.randf() < 0.7
		m.box.spot = g.randi_range(0, 7)
		m.boards.resize(Floor.WINDOWS.size())
		m.boards.fill(g.randi_range(0, 5))
		var spot0: int = m.box.spot
		var boards0: int = m.boards[0]
		var players: Array = []
		for j in g.randi_range(1, 4):
			var pid: int = [1, 2, 3, 940][j - 1]
			var pos := Vector3(snappedf(g.randf_range(-10.0, 10.0), 0.1), 1.0, snappedf(g.randf_range(-16.0, 4.0), 0.1))
			G.add_player(m, pid, pos)
			m.Net.peers.append(pid)
			var s: Dictionary = m._pstate(pid)
			s["$"] = g.randi_range(0, 6000)
			if g.randf() < 0.5:
				s.slots.append(m._weapon(W[g.randi_range(1, W.size() - 1)], g.randf() < 0.2))
			if g.randf() < 0.3:
				s.free_spin = 1
			if g.randf() < 0.3:
				s.perks = [PK[g.randi_range(0, PK.size() - 1)]]
			players.append({"pid": pid, "pos": G.v3(pos), "money": s["$"], "slots": (s.slots as Array).map(func(x): return [x.w, x.up]),
				"free_spin": s.get("free_spin", 0), "perks": s.perks.duplicate()})
		var pids: Array = m.pl.keys()
		var ops: Array = []
		for j in g.randi_range(4, 12):
			var pid: int = pids[g.randi_range(0, pids.size() - 1)]
			match g.randi_range(0, 9):
				0, 1:
					ops.append(["box", pid, -1])
				2:
					ops.append(["copier", pid])
				3:
					ops.append(["slap", pid])
				4, 5:
					ops.append(["tick", [1.0, 5.0, 16.0][g.randi_range(0, 2)]])
				6:
					ops.append(["drop", g.randi_range(0, 5), pid])
				7:
					ops.append(["maybe_drop", snappedf(g.randf_range(-10.0, 10.0), 0.1), snappedf(g.randf_range(-10.0, 4.0), 0.1)])
				8:
					ops.append(["trap", pid, g.randi_range(0, 2)])
				_:
					ops.append(["surplus"] if g.randf() < 0.5 else ["card", snappedf(g.randf_range(-3.0, 3.0), 0.1), snappedf(g.randf_range(-3.0, 3.0), 0.1)])
		var sd := 24950 + k
		seed(sd)
		var steps: Array = []
		for op in ops:
			match str(op[0]):
				"box":
					m._use_box(m.game.players_by_peer[op[1]], m.pl[op[1]], op[2])
				"copier":
					m._use_copier(m.game.players_by_peer[op[1]], m.pl[op[1]])
				"slap":
					if str(m.copier.state) == "jam":
						m._unjam_hit()
				"tick":
					var t := 0.0
					while t < float(op[1]):
						m._now += 1.0 / 60.0
						t += 1.0 / 60.0
						m._gamble_tick(1.0 / 60.0)
				"drop":
					m._drop_effect(op[1], op[2])
				"maybe_drop":
					m._maybe_drop({"id": 99, "k": 0, "x": op[1], "z": op[2]})
				"trap":
					m._use_trap(m.game.players_by_peer[op[1]], m.pl[op[1]], op[2])
				"surplus":
					m.surplus_t = 30.0
					m._sale_open()
				"card":
					m.drops.append({"k": 6, "pos": Vector2(op[1], op[2]), "t": 60.0})
			var ps: Array = []
			for pid in m.pl:
				var s2: Dictionary = m.pl[pid]
				ps.append([pid, s2["$"], s2.spins, s2.get("free_spin", 0), (s2.slots as Array).map(func(x): return [x.w, x.ammo, x.res, x.up]), s2.st, s2.hp])
			var copier := {}
			for key in m.copier:
				copier[key] = m.copier[key]
			steps.append({"players": ps, "box": _j(m.box), "sale": _j(m.sale.values()), "copier": _j(copier), "traps": _j(m.traps),
				"drops": _j(m.drops), "egg": _j(m.egg), "double_t": m.double_t, "pink_t": m.pink_t, "surplus_t": m.surplus_t,
				"drops_round": m._drops_round, "boards": m.boards.duplicate(), "wet": m.wet, "log": _j(m.log)})
			m.log.clear()
		items.append({"id": "econ#%d" % k, "in": {"seed": sd, "round": m.round_no, "power": m.power, "box_spot": spot0, "boards": boards0,
			"players": players, "ops": ops}, "out": {"steps": steps, "after": randi()}})
	w.write_case("sessions", SRC, items)
