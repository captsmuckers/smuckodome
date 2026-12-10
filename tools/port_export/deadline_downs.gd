extends RefCounted
## Golden cases: hurting, going down, reviving and benching in games/deadline/game.gd (C#: port/core/Deadline/
## DeadlineRules.Downs.cs; test: port/tests/Deadline/DeadlineDownsTests.cs, card P4-DL-17). Card P4-DL-11, part
## `deadline_downs`. _down_tick (3832-3887) fires the loaner through the weapon code: it gets its golden with the
## weapons area (card P4-DL-21), not here.
##   sessions: 40 seeded squads (global seed(s) first: _to_balcony's randf_range). A script of ops on them:
##             ["hurt", pid, n, from, knock, push] (_hurt), ["down", pid] (_go_down), ["revive", pid, by] (_revive),
##             ["bench", pid] (_bench), ["time", dt] (hit_t of everyone += dt: the grace window). After each op: every
##             player's state and the call log (sounds, announce, body impulses / knocks / releases, respawn, the
##             crowd blast of SHOCKWAVE SCHNAPPS, _c_hurt to the local host or rpc_id to a peer).
## Built on tools/port_export/_deadline_game.gd.

const G = preload("res://tools/port_export/_deadline_game.gd")
const SRC := "games/deadline/game.gd"

const CONSTS := ["START_MONEY", "FIRST_BREAK", "HITS", "WEAPONS", "SLOTS", "BLEED_T", "DOWN_RES", "NADE_START"]
const VARS := ["pl", "stage", "round_no", "_last_down", "stats", "_hurt_kind", "down_log", "double_t", "_now"]
const FUNCS := ["_hurt", "_go_down", "_revive", "_bench", "_to_balcony", "_shift_n", "_pstate", "_weapon", "mag_of", "res_of",
	"_fill", "_earn"]
const PERKS := ["BULWARK BITTERS", "TRIGGER TONIC", "LAZARUS PILLS", "SHOCKWAVE SCHNAPPS", "PACKHORSE PORTER",
	"QUICKDRAW RYE", "ADRENAL SHOT"]

const EXTRA := """
func respawn(p, pos: Vector3) -> void:
	log.append(["respawn", p.peer_id, [pos.x, pos.y, pos.z]])


func _c_hurt(from: Vector3) -> void:
	log.append(["c_hurt", [from.x, from.y, from.z]])
"""


static func _j(v):
	if v is Vector2:
		return [v.x, v.y]
	if v is Vector3:
		return [v.x, v.y, v.z]
	if v is Array:
		return v.map(func(x): return _j(x))
	return v


static func _state(s: Dictionary) -> Dictionary:
	var o := {}
	for k in ["$", "hp", "st", "bleed", "hit_t", "rev", "rev_by", "downs", "revives", "perks", "cur", "self_rev", "earn"]:
		o[k] = s[k]
	o["slots"] = (s.slots as Array).map(func(x): return [x.w, x.ammo, x.res, x.up])
	o["loaner"] = [s.loaner.w, s.loaner.ammo, s.loaner.res, s.loaner.up] if s.has("loaner") else null
	o["up_cur"] = s.get("up_cur", null)
	o["hb"] = s.get("hb", null)
	o["down_t"] = s.get("down_t", null)
	o["rl"] = s.get("rl", null)
	o["ads"] = s.ads
	return o


func run(w) -> void:
	var scr: GDScript = G.new().build("deadline_downs", {"consts": CONSTS, "vars": VARS, "funcs": FUNCS}, EXTRA)
	if scr == null:
		return
	var W: Array = scr.get_script_constant_map()["WEAPONS"].keys()
	var g := RandomNumberGenerator.new()
	g.seed = 3749
	var items: Array = []
	for k in 40:
		var m = scr.new()
		m.Net.lab = "" if k % 7 != 3 else "deadline_shift"
		m.Net.dedicated = k % 2 == 0
		var players: Array = []
		var pids: Array = []
		for j in g.randi_range(1, 4):
			var pid: int = [1, 2, 3, 940][j]
			var body := g.randf() < 0.9
			if body:
				G.add_player(m, pid, Vector3(snappedf(g.randf_range(-10.0, 10.0), 0.1), 1.0, snappedf(g.randf_range(-6.0, 4.0), 0.1)))
				if g.randf() < 0.2:
					m.game.players_by_peer[pid].grab_target = 5
			if pid < 940:
				m.Net.peers.append(pid)
			var s: Dictionary = m._pstate(pid)
			for i in g.randi_range(0, 2):
				s.slots.append(m._weapon(W[g.randi_range(1, W.size() - 1)], g.randf() < 0.2))
			s.cur = g.randi_range(0, (s.slots as Array).size() - 1)
			for p in PERKS:
				if g.randf() < 0.3:
					s.perks.append(p)
			s["$"] = g.randi_range(0, 5000)
			s.self_rev = g.randi_range(0, 3)
			pids.append(pid)
			players.append({"pid": pid, "body": body, "pos": G.v3(m.game.players_by_peer[pid].global_position) if body else null,
				"grabbing": body and m.game.players_by_peer[pid].grab_target != null, "slots": (s.slots as Array).map(func(x): return [x.w, x.ammo, x.res, x.up]),
				"cur": s.cur, "perks": s.perks.duplicate(), "money": s["$"], "self_rev": s.self_rev})
		var ops: Array = []
		for j in 12:
			var pid: int = pids[g.randi_range(0, pids.size() - 1)]
			match g.randi_range(0, 5):
				0, 1:
					ops.append(["hurt", pid, [1, 1, 2, 3, 9][g.randi_range(0, 4)], [snappedf(g.randf_range(-10.0, 10.0), 0.1), snappedf(g.randf_range(-6.0, 4.0), 0.1)],
						[0.35, 0.5][g.randi_range(0, 1)], [4.0, 6.0][g.randi_range(0, 1)]])
				2:
					ops.append(["down", pid])
				3:
					ops.append(["revive", pid, pids[g.randi_range(0, pids.size() - 1)] if g.randf() < 0.7 else 0])
				4:
					ops.append(["bench", pid])
				_:
					ops.append(["time", [0.3, 0.6][g.randi_range(0, 1)]])
		var sd := 37490 + k
		seed(sd)
		var outs: Array = []
		for op in ops:
			match str(op[0]):
				"hurt":
					m._hurt(op[1], op[2], Vector2(op[3][0], op[3][1]), op[4], op[5])
				"down":
					m._go_down(op[1])
				"revive":
					m._revive(op[1], op[2])
				"bench":
					m._bench(op[1])
				"time":
					for pid in m.pl:
						m.pl[pid].hit_t = float(m.pl[pid].hit_t) + float(op[1])
			var st: Array = []
			for pid in m.pl:
				st.append([pid, _state(m.pl[pid])])
			outs.append({"players": st, "log": _j(m.log), "last_down": m._last_down, "downs": m.stats.downs})
			m.log.clear()
		items.append({"id": "downs#%d" % k, "in": {"seed": sd, "lab": m.Net.lab, "dedicated": m.Net.dedicated, "players": players, "ops": ops},
			"out": {"steps": outs, "after": randi()}})
	w.write_case("sessions", SRC, items)
