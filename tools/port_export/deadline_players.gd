extends RefCounted
## Golden cases: the per-player bits of games/deadline/game.gd that are not weapons (C#: port/core/Deadline/
## DeadlineRules.Players.cs; test: port/tests/Deadline/DeadlinePlayersTests.cs, card P4-DL-18). Card P4-DL-11, part
## `deadline_players`.
##   sessions: 60 seeded squads (global seed(s) first: _to_balcony / _back_to_work draw randf_range) and a script of
##             ["spawned", pid] (on_player_spawned, a body that may be new to pl), ["fell", pid] (on_player_fell),
##             ["revive_tick", by, pid, dt] (_revive_tick), ["near", pid] (_downed_near), ["back", pid] (_back_to_work),
##             ["speed", pid, b, now] (_speed_fx with _now set). After each: the op's result, every player's st / $ / hp /
##             rev / rev_by / revives / slots / perks / nades / eliminated / boost and the call log.
## _players_tick (1200-1259), _use_tick (2930-2936) and the ADS / sprint ticks call the weapon code: they get their
## golden with the weapons area (card P4-DL-21). _send_seed in on_player_spawned is a logged shim (engine).

const G = preload("res://tools/port_export/_deadline_game.gd")
const SRC := "games/deadline/game.gd"

const CONSTS := ["START_MONEY", "FIRST_BREAK", "HITS", "WEAPONS", "NADE_START", "REVIVE_R", "REVIVE_T", "ADRENAL_K", "STINK_K"]
const VARS := ["pl", "stage", "round_no", "_now", "double_t"]
const FUNCS := ["on_player_spawned", "on_player_fell", "_downed_near", "_revive_tick", "_revive", "_back_to_work", "_speed_fx",
	"_to_balcony", "_pstate", "_weapon", "mag_of", "res_of", "_fill", "_earn"]

const EXTRA := """
func _send_seed(pid: int) -> void:
	log.append(["send_seed", pid])


func respawn(p, pos: Vector3) -> void:
	log.append(["respawn", p.peer_id, [pos.x, pos.y, pos.z]])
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
	var scr: GDScript = G.new().build("deadline_players", {"consts": CONSTS, "vars": VARS, "funcs": FUNCS}, EXTRA)
	if scr == null:
		return
	var W: Array = scr.get_script_constant_map()["WEAPONS"].keys()
	var g := RandomNumberGenerator.new()
	g.seed = 494
	var items: Array = []
	for k in 60:
		var m = scr.new()
		m.Net.lab = ""
		m.stage = ["break", "wave", "elevator", "wait"][g.randi_range(0, 3)]
		m.round_no = g.randi_range(0, 12)
		var players: Array = []
		for j in g.randi_range(1, 4):
			var pid: int = [1, 2, 3, 940][j - 1]
			var pos := Vector3(snappedf(g.randf_range(-3.0, 3.0), 0.1), 1.0, snappedf(g.randf_range(-3.0, 3.0), 0.1))
			var p = G.add_player(m, pid, pos)
			p.button_mask = [0, 16, 16][g.randi_range(0, 2)]
			p.knocked = 0.0 if g.randf() < 0.8 else 0.5
			if pid < 940:
				m.Net.peers.append(pid)
				m.Net.players[pid] = {}
			var in_pl := g.randf() < 0.8
			if in_pl:
				var s: Dictionary = m._pstate(pid)
				s.st = [0, 0, 1, 1, 2, 4][g.randi_range(0, 5)]
				if g.randf() < 0.4:
					s.perks = ["ADRENAL SHOT"] if g.randf() < 0.6 else ["LAZARUS PILLS"]
				if g.randf() < 0.3:
					s.slots.append(m._weapon(W[g.randi_range(1, W.size() - 1)]))
				if g.randf() < 0.3:
					s.stink_t = 0.0
				s.ads = g.randf() < 0.2
			players.append({"pid": pid, "pos": G.v3(pos), "mask": p.button_mask, "knocked": p.knocked, "in_pl": in_pl,
				"st": m.pl[pid].st if in_pl else null, "perks": m.pl[pid].perks.duplicate() if in_pl else null,
				"slots": (m.pl[pid].slots as Array).map(func(x): return x.w) if in_pl else null,
				"stink": m.pl[pid].has("stink_t") if in_pl else null, "ads": m.pl[pid].ads if in_pl else null})
		var pids: Array = m.game.players_by_peer.keys()
		var ops: Array = []
		for j in g.randi_range(3, 9):
			var a: int = pids[g.randi_range(0, pids.size() - 1)]
			var b: int = pids[g.randi_range(0, pids.size() - 1)]
			match g.randi_range(0, 5):
				0:
					ops.append(["spawned", a])
				1:
					ops.append(["fell", a])
				2:
					ops.append(["revive_tick", a, b, [0.5, 1.5, 2.5][g.randi_range(0, 2)]])
				3:
					ops.append(["near", a])
				4:
					ops.append(["back", a])
				_:
					ops.append(["speed", a, [0, 16, 1040][g.randi_range(0, 2)], [0.05, 1.0][g.randi_range(0, 1)]])
		var sd := 4940 + k
		seed(sd)
		var steps: Array = []
		for op in ops:
			var ret = null
			var p = m.game.players_by_peer[op[1]]
			match str(op[0]):
				"spawned":
					m.on_player_spawned(p)
				"fell":
					m.on_player_fell(p)
				"revive_tick":
					if m.pl.has(op[1]) and m.pl.has(op[2]):
						m._revive_tick(op[1], op[2], op[3])
						ret = true
				"near":
					ret = m._downed_near(p)
				"back":
					if m.pl.has(op[1]):
						m._back_to_work(op[1])
						ret = true
				"speed":
					if m.pl.has(op[1]):
						m._now = op[3]
						m._speed_fx(p, m.pl[op[1]], op[2])
						ret = true
			var ps: Array = []
			for pid in m.pl:
				var s2: Dictionary = m.pl[pid]
				var q = m.game.players_by_peer.get(pid)
				ps.append([pid, s2.st, s2["$"], s2.hp, s2.rev, s2.rev_by, s2.revives, (s2.slots as Array).map(func(x): return x.w), s2.perks.duplicate(),
					s2.nades, q.eliminated if q != null else null, q.mods.get("boost", null) if q != null else null])
			steps.append({"ret": ret, "players": ps, "log": _j(m.log)})
			m.log.clear()
		items.append({"id": "players#%d" % k, "in": {"seed": sd, "stage": m.stage, "round": m.round_no, "players": players, "ops": ops},
			"out": {"steps": steps, "after": randi()}})
	w.write_case("sessions", SRC, items)
