extends RefCounted
## Golden cases: the server's weapon rules of games/deadline/game.gd (C#: port/core/Deadline/DeadlineRules.Weapons.cs,
## DeadlineRules.Fire.cs; test: port/tests/Deadline/DeadlineWeaponTests.cs, cards P4-DL-22 / 23). Card P4-DL-21, part
## `deadline_weapons`.
##   sessions: 60 seeded squads (global seed(s) first) and a run of input frames per player: buttons b (fire 4, reload
##             128, swap 64, use 8, sprint 16, melee 512, ADS 1024, nade 2048), pressed = b & ~prev as _players_tick
##             computes it; every frame runs _players_tick(1/60) on the real players' tick (so _ads_tick, _sprint_tick,
##             _reload_tick, _fire_tick, _fire, _fire_kind, _nade_press, _throw_nade, _nade_tick, _boom, _knock_players,
##             _down_tick, _use_tick run for real). The ray-cast half of shooting (_shoot_line, _cone, _club, _melee_target,
##             _melee, _laser, _shred, _fax: game.gd:1554-1576, 1683-1722, 1834-1994, 2209-2440, cards 39 / 40, engine)
##             and the window / board helpers are logged shims that return scripted values. After each 10 frames: every
##             player's weapon state and the call log.
## Built on tools/port_export/_deadline_game.gd.

const G = preload("res://tools/port_export/_deadline_game.gd")
const SRC := "games/deadline/game.gd"

const CONSTS := ["START_MONEY", "FIRST_BREAK", "HITS", "WEAPONS", "NADE_START", "NADE_MAX", "NADE_CD", "SLOTS", "BLEED_T",
	"DOWN_RES", "DOWN_DMG", "HIP_SPREAD", "REGEN_T", "REVIVE_R", "REVIVE_T", "ADRENAL_K", "STINK_K", "MELEE_BIT", "ADS_BIT",
	"NADE_BIT", "LOCAL_KINDS", "GUN_SFX", "KILL_PAY", "HIT_PAY", "MARK_RANK", "PERK_INFO", "COPY_NAMES", "HEAD_X", "ADS_SPEED"]
const VARS := ["pl", "stage", "round_no", "_now", "double_t", "pink_t", "stats", "_last_down", "_hurt_kind", "down_log",
	"_marks_out", "hit_marks", "_nades", "_shot_n", "_echo_skip", "_fired_note", "refusals", "shots_by", "_sroll", "snd_log", "shot_void"]
const FUNCS := ["_players_tick", "_speed_fx", "_ads_tick", "_sprint_tick", "_spread", "_nade_press", "_reload_tick",
	"_start_reload", "_fire_tick", "_predicts", "_fx_skip", "_tell_count", "_refuse", "_melee_press", "_fire", "_fire_kind",
	"_gun_sound", "_throw_nade", "_boom", "_knock_players", "_down_tick", "_use_tick",
	"_downed_near", "_revive_tick", "_revive", "_bench", "_to_balcony", "_swap", "_cancel_reload", "_cur_weapon", "_held",
	"_can_reload", "_hurt", "_go_down", "_shift_n", "_pstate", "_weapon", "mag_of", "res_of", "_fill", "_earn", "_mark",
	"_hit", "_wname", "_is_bot", "_say"]

const EXTRA := """
const Profiles = preload("res://scripts/feel/profiles.gd")
var _headless := true


func players() -> Array:
	return game.players_by_peer.values()


func _oob_tick(_dt: float) -> void:
	pass   # (out-of-bounds rescue: engine, card 36)


func _melee_target(p) -> int:
	log.append(["melee_target", p.peer_id])
	return 0


func _melee(p, s: Dictionary, id: int) -> void:
	log.append(["melee", p.peer_id, id])


func _muzzle(p) -> Vector3:
	return p.global_position + Vector3(0, 1.4, 0)


func _shoot_line(p, dmg: float, push: float, pierce: int, vis: int, rng := 26.0, spread := 0.0) -> Vector3:
	log.append(["shoot_line", p.peer_id, dmg, push, pierce, vis, rng, spread])
	return p.global_position + Vector3(0, 1.4, -10)


func _shot_blast(p, end: Vector3, r: float, dmg: float, push: float, how: String, stun: float) -> void:
	log.append(["shot_blast", p.peer_id, [end.x, end.y, end.z], r, dmg, push, how, stun])


func _cone(p, rng: float, deg: float, dmg: float, push: float, stun: float, how: String, vis: int) -> void:
	log.append(["cone", p.peer_id, rng, deg, dmg, push, stun, how, vis])


func _club(p, dmg: float, push: float) -> void:
	log.append(["club", p.peer_id, dmg, push])


func _laser(p) -> void:
	log.append(["laser", p.peer_id])


func _shred(p, s: Dictionary, dmg: float, push: float) -> void:
	log.append(["shred", p.peer_id, dmg, push])


func _throw_fax(p, dmg: float, up: bool) -> void:
	log.append(["throw_fax", p.peer_id, dmg, up])


func _board_tick(pid: int, s: Dictionary, w: int, dt: float) -> void:
	log.append(["board_tick", pid, w])


func _window_near(pos: Vector3) -> int:
	return -1


func _snd_to(pid: int, event: String, vol: float) -> void:
	log.append(["snd_to", pid, event, vol])


func _c_fired(n: int, to: Vector3, vis: int) -> void:
	log.append(["c_fired", n, [to.x, to.y, to.z], vis])


func _c_refuse(why: int, mag: int, fired: int) -> void:
	log.append(["c_refuse", why, mag, fired])


func _c_hurt(from: Vector3) -> void:
	log.append(["c_hurt", [from.x, from.y, from.z]])


func respawn(p, pos: Vector3) -> void:
	log.append(["respawn", p.peer_id, [pos.x, pos.y, pos.z]])
"""


func run(w) -> void:
	var scr: GDScript = G.new().build("deadline_weapons", {"consts": CONSTS, "vars": VARS, "funcs": FUNCS}, EXTRA)
	if scr == null:
		return
	var W: Array = scr.get_script_constant_map()["WEAPONS"].keys()
	var PK: Array = scr.get_script_constant_map()["PERK_INFO"].keys()
	var g := RandomNumberGenerator.new()
	g.seed = 1397
	var items: Array = []
	for k in 40:
		var m = scr.new()
		m.Net.lab = ""
		m.Net.dedicated = k % 2 == 0
		var players: Array = []
		for j in g.randi_range(1, 3):
			var pid: int = [1, 2, 940][j - 1]
			var pos := Vector3(snappedf(g.randf_range(-5.0, 5.0), 0.1), 1.0, snappedf(g.randf_range(-5.0, 3.0), 0.1))
			var p = G.add_player(m, pid, pos)
			p.has_cam = pid != 940
			p.aim = Vector3(snappedf(g.randf_range(-1.0, 1.0), 0.01), 0.0, -1.0).normalized()
			p.aim_flat = p.aim
			if pid != 940:
				m.Net.peers.append(pid)
			var s: Dictionary = m._pstate(pid)
			s.st = [0, 0, 0, 1][g.randi_range(0, 3)]
			for i in g.randi_range(0, 2):
				s.slots.append(m._weapon(W[g.randi_range(1, W.size() - 1)], g.randf() < 0.25))
			if g.randf() < 0.4:
				s.perks = [PK[g.randi_range(0, PK.size() - 1)]]
			if int(s.st) == 1:
				s.loaner = m._weapon("P9 PISTOL")
				s.loaner.res = 12
				s.bleed = 30.0
			players.append({"pid": pid, "pos": G.v3(pos), "aim": G.v3(p.aim), "st": s.st, "perks": s.perks.duplicate(),
				"slots": (s.slots as Array).map(func(x): return [x.w, x.up])})
		var frames: Array = []   # per frame: {pid: b}
		var cur := {}
		for f in 120:
			var row := {}
			for pr in players:
				var pid: int = pr.pid
				if f % 6 == 0:
					cur[pid] = [0, 4, 4, 4, 128, 64, 1024 | 4, 2048, 512, 16, 8][g.randi_range(0, 10)]
				row[str(pid)] = cur[pid]
			frames.append(row)
		var sd := 13970 + k
		seed(sd)
		var steps: Array = []
		for f in frames.size():
			m._now += 1.0 / 60.0
			for pid in m.pl:
				m.game.inputs[pid] = {"b": int(frames[f][str(pid)]), "m": Vector2.ZERO}
			m._players_tick(1.0 / 60.0)
			if f % 10 == 9:
				var ps: Array = []
				for pid in m.pl:
					var s2: Dictionary = m.pl[pid]
					var hw: Dictionary = m._held(s2)
					ps.append([pid, s2.st, s2.cur, [hw.w, hw.ammo, hw.res, hw.up], s2.cd, s2.get("rl", 0.0), s2.get("fired", 0), s2.get("nades", 0),
						s2.get("ads_k", null), s2.get("bloom", 0.0), s2.bleed, s2.get("swaps", 0), s2.get("reloads", 0)])
				steps.append({"frame": f, "players": ps, "nades": m._nades.size(), "shots": m.stats.shots, "log": _j(m.log)})
				m.log.clear()
		items.append({"id": "weapons#%d" % k, "in": {"seed": sd, "dedicated": m.Net.dedicated, "players": players, "frames": frames},
			"out": {"steps": steps, "after": randi()}})
	w.write_case("sessions", SRC, items)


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
