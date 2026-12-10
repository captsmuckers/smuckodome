extends RefCounted
## Golden cases (area sentai_rules; "sentai" is the city generator): the server rules of games/sentai/game.gd, groups
## A0-A4 of port/PHASE4.md (C#: port/core/Modes/Sentai/SentaiRules*.cs, tests:
## port/tests/Modes/Sentai/SentaiRulesATests.cs). Groups B1-B8 are area sentai_squad (it reuses this file's builder,
## fakes and dumps).
##   consts:  every tunable, the tables (SPECIALS, PAL, KAIJU, MV_ANIM, ...), a new hero / squad, the round machine
##            settings _init writes.
##   roles:   16 seeded rosters on a city (classic or generated): setup_round, then ops: a late body (_assign_late),
##            a leaver (on_player_left), round_spawn, the pre-game re-pick (_repick_kaiju), queries (kphase,
##            _pilot_sq, pname_of, timeout_winners, _round_result_text, hud, _bdist, _bhp), squad states, setup again.
##   flow:    10 seeded rounds of the match flow ops: _check_end (no fires: see hits), _end_in, end_round, _pend_tick
##            (ids that are not a kaiju), _wind, _snd_later / _later_tick, _send_state, _bench_tick, _release_all,
##            _park, unstuck_allowed, round_lines; "set" ops change the state in between.
##   kaiju:   12 seeded fights: _kaiju_tick for every kaiju (human size, growing, giant, final form, down, rising),
##            the bodies moved by a simple fake world between ticks (logged), state set to reach every phase.
##   hits:    12 seeded fights of the hit helpers: _land (sweep / claw / sneeze / slam / beam), _area, _fling,
##            _knock, _hit_building, _crush, _flatten, _damage_kaiju, _pend_tick with real wind-ups, the burning city.
## After every op: the calls made (every _fx_all message with its args, building shows, knocks, announcements,
## respawns, the end) and the rules state (K, HR, SQ, the bodies, the city's hit points, the clocks, the stats).
## Built from the real source with tools/port_export/_cut.gd (game.gd does not compile under --script).
## The robot is never up (SQ st 2) in this area: robot hits are B6 (sentai_squad).

const Cut = preload("res://tools/port_export/_cut.gd")
const P = preload("res://games/sentai/procgen.gd")
const PATH := "res://games/sentai/game.gd"
const SRC := "games/sentai/game.gd"

const CONSTS := ["MATCH_T", "BURN_EVERY", "HARD_CAP", "CITY_TARGET", "GROW_TIME", "GROW_PER_CITY", "GROW_ANIM", "RISE_T",
	"GIANT_Y", "GIANT_SCALE", "FINAL_SCALE", "FINAL_Y", "SMALL_HP", "GIANT_HP", "FINAL_HP", "PERSON_W", "TIRE", "PUNCH",
	"LAUNCH_DMG", "LAUNCH_UP", "JUGGLE_DMG", "CHAIN_T", "AIR_T", "PUNCH_CD", "POSE_CD", "POSE_FREEZE", "SPECIAL_ARM",
	"MAX_AFTER", "SP_DMG", "SP_MAX", "TEAM_T", "SP_TEAM_T", "TEAM_CD", "TEAM_DMG", "TEAM_POSE_DMG", "SWIPE_CD", "SWEEP_CD",
	"SWEEP_WIND", "SPECIALS", "HEAVY_T", "HEAVY_FULL", "HEAVY_DMG", "HEAVY_CD", "BLAST_CD", "BLAST_DMG", "BLAST_R", "ROLL_T",
	"ROLL_SPEED", "ROLL_CD", "ROLL_INV", "DIVE_T", "DIVE_DMG", "TECH_AFTER", "TECH_INV", "WAKE_INV", "FOOT_MASK", "MV_ANIM",
	"BEAT", "SYNC_WIN", "SYNC_WIN_LATE", "SYNC_LOOSEN", "SYNC_FORCE", "ASSEMBLE_T", "SUPER_T", "COMBINE_CD", "ROBOT_HP",
	"ROBOT_SPEED", "ROBOT_ACCEL", "ROBOT_TURN", "ROBOT_TURN_ACC", "TRIP_T", "TRIP_STAGGER", "ARM_CD", "ARM_WIND", "ARM_LAND",
	"ARM_LUNGE", "ARM_REACH", "ARM_DMG", "PARRY_T", "BLOCK_CUT", "GAUGE_PER_DMG", "BUST_WIND", "BUST_T", "BUST_DMG", "BUST_R",
	"DOUBLE_T", "DOUBLE_DMG", "BEAM_CD", "BEAM_DMG", "CANNON_CD", "CANNON_DMG", "SUPER_CANNON", "SUPER_POW", "BURST_T",
	"BURST_CD", "BURST_DMG", "GIANT_SPEED", "WADE_T", "CLAW_CD", "CLAW_WIND", "CLAW_DMG", "SNEEZE_CD", "SNEEZE_WIND",
	"SNEEZE_DMG", "SLAM_CD", "SLAM_WIND", "SLAM_DMG", "FINAL_POW", "BEAM_SWEEP_CD", "BEAM_SWEEP_WIND", "BEAM_SWEEP_T",
	"BEAM_SWEEP_ARC", "BEAM_SWEEP_R", "BEAM_SWEEP_DPS", "DOWN_T", "FINISH_MAJORITY_AT", "FINISH_ANIM", "FILL_TO",
	"FILLER_NAMES", "SLOTS", "SLOT_NAMES", "PAL", "COLOR_NAMES", "VOICE", "ROLL_CALL_P", "KAIJU", "FLOOR_HALF", "CITY_HALF",
	"BLOCK", "KAIJU_SPAWN", "ALLEY", "PLAZA", "SEED_PREFIX", "PROCGEN_LABS", "CRUSH", "STREETS", "ROUTE_R", "ROUTE_EVERY",
	"Procgen"]
const VARS := ["city", "city_total", "level_seed", "layout", "K", "SQ", "HR", "_prev", "_now", "_flat", "_flat_list",
	"_send_t", "_fill", "_lab_host_bot", "_ending", "_end_ids", "_burn_t", "_burning", "_pend", "dealt", "poses", "collateral",
	"smashed", "trips", "finishers", "combos", "specials", "flung", "_cl", "labs", "_repick", "repicks", "kept", "_picked_from",
	"_quiet_setup", "_lab_people", "_lab_dmg", "_later", "_cl_flat", "_routes"]
const FUNCS := ["_init", "pname_of", "_match_decided", "round_banner", "_round_result_text", "timeout_winners", "hud",
	"_repick_kaiju", "_bhp", "_bdist", "round_spawn", "setup_round", "_new_hero", "_assign_late", "_new_squad", "end_round",
	"on_player_left", "_release_all", "_park", "_bench_tick", "_pl", "_pilot_sq", "kphase", "round_tick", "_check_end",
	"_end_in", "_pend_tick", "_wind", "_kaiju_tick", "_giant_tick", "_land", "_beam_tick", "_start_grow", "_area",
	"_clamp_city", "_front", "_knock", "_invuln", "_fling", "_small_heroes", "_hit_building", "_crush", "_flatten",
	"_damage_kaiju", "_hit", "_hero_tick", "_hero_acts", "_mv", "_tech", "_roll", "_blast", "_heavy", "_dive", "_dive_tick",
	"_punch", "_launch", "_connect", "_team_attack", "_pose", "_special", "_hero_color", "_target_of", "tire",
	"_people_share", "_squad_w", "_person", "_present", "_sync_ok", "_final_out", "_squad_tick", "_combine", "_park_pilots",
	"_pilot_of", "_robot_tick", "_arm_lands", "_act", "_robot_hit", "_send_state", "_cap", "_snd", "_snd_ui", "_snd_later",
	"_later_tick", "_hero_vo", "_fx", "prompt_for", "_pulse", "_jit", "bot_input", "_bot_kaiju", "_bot_kaiju_fights",
	"_bot_hero", "_route", "_corners", "_clear_line", "_seg_box", "_steer", "_nearest_building", "_nearest_small_hero",
	"round_lines", "unstuck_allowed"]

const SHIMS := """
class BotBrain:
	static var sk := {}
	static func skill(pid: int) -> float:
		return float(sk.get(pid, 0.5))


class FakeP:
	var peer_id := 0
	var pname := ""
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var last_v := Vector3.ZERO
	var angular_velocity := Vector3.ZERO
	var aim_flat := Vector3(0, 0, -1)
	var facing := Vector3(0, 0, -1)
	var knocked := 0.0
	var freeze := false
	var freeze_mode := 0
	var button_mask := -1
	var face_aim := false
	var grab_immune := 0.0
	var frozen := false
	var _air_t := 0.0
	var _x_yaw := -99.0
	var _x_log: Array = []
	func knock(t: float) -> void:
		knocked = maxf(knocked, t)
		_x_log.append(["knock", peer_id, t])
	func is_inside_tree() -> bool:
		return true


class FakeNet:
	var players := {}
	var lab := ""
	var dedicated := true
	func is_bot(pid: int) -> bool:
		return bool(players.get(pid, {}).get("bot", false))
	func log_line(_s: String) -> void:
		pass


class FakeGame:
	var players_by_peer := {}
	var inputs := {}
	var is_server := true
	var said: Array = []
	func announce(text: String, big := false) -> void:
		said.append([text, big])


const TWO_ITS_FROM := 8
static var it_turns := {}
var Net: FakeNet = FakeNet.new()
var game = FakeGame.new()
var title := "SENTAI vs KAIJU"
var round_time := 0.0
var cam_dist := 0.0
var cam_pitch := 0.0
var spawn_center := Vector3.ZERO
var countdown_freeze := false
var quiet_go := false
var phase := "play"
var round_n := 1
var _phase_t := 0.0
var _its: Array = []
var _last_winners: Array = []
var _was_it: Array = []
var _x_log: Array = []
var _x_away := {}


func everyone() -> Array:
	var out: Array = []
	for p in players():
		out.append(p.peer_id)
	return out


func it_ids() -> Array:
	return _its


func is_it(pid: int) -> bool:
	return _its.has(pid)


func crowd_ids() -> Array:
	var out: Array = []
	for pid in everyone():
		if not _its.has(pid):
			out.append(pid)
	return out


func format() -> String:
	return "1 vs All"


func is_away(pid: int) -> bool:
	return _x_away.has(pid)


## round_mode _pick_its (engine side, RoundMachine.PickIts): here the last of the sorted ids (two from TWO_ITS_FROM).
func _pick_its() -> void:
	var here := everyone()
	here.sort()
	var n := 2 if here.size() >= TWO_ITS_FROM else 1
	_its = here.slice(maxi(0, here.size() - n))
	for pid in _its:
		var k := _it_key(pid)
		it_turns[k] = int(it_turns.get(k, 0)) + 1
	_x_log.append(["pick_its", _its.duplicate()])


func respawn(p, where = null) -> void:
	p.global_position = where
	p.linear_velocity = Vector3.ZERO
	_x_log.append(["respawn", p.peer_id, [where.x, where.y, where.z]])


func _x_end(winners: Array) -> void:
	_x_log.append(["end", winners.duplicate()])
	phase = "post"
	_last_winners = winners.duplicate()


func _x_left(pid: int) -> void:
	_x_log.append(["left", pid])


func _x_bench() -> void:
	for p in players():
		p.frozen = phase == "countdown"


func _x_hud() -> Dictionary:
	return {}


func _show_building(i: int, up: bool, anim := true) -> void:
	city[i].up = up
	_x_log.append(["show", i, up, anim])


var _x_last_st := {}


func _fx_all(method: String, args: Array) -> void:
	if method == "_c_st":
		_x_last_st = args[0]
	_x_log.append(["all", method, _x_j(args)])


static func _x_j(v):
	match typeof(v):
		TYPE_VECTOR2, TYPE_VECTOR2I:
			return [v.x, v.y]
		TYPE_VECTOR3:
			return [v.x, v.y, v.z]
		TYPE_COLOR:
			return [v.r, v.g, v.b, v.a]
		TYPE_ARRAY:
			var out: Array = []
			for x in v:
				out.append(_x_j(x))
			return out
		TYPE_DICTIONARY:
			var out: Array = []
			for k in v:
				out.append([_x_j(k), _x_j(v[k])])
			return out
	return v
"""

var S = null
var _layouts := {}


func _build() -> bool:
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS,
		"swaps": {
			"_init": [["countdown_freeze = true", "countdown_freeze = true"]],
			"pname_of": [["super(pid)", "_mode_pname_of(pid)"]],
			"hud": [["super.hud()", "_x_hud()"]],
			"end_round": [["super.end_round(winners)", "_x_end(winners)"]],
			"on_player_left": [["super.on_player_left(pid)", "_x_left(pid)"]],
			"_bench_tick": [["super._bench_tick()", "_x_bench()"]],
			"_hero_tick": [["p.global_basis = Basis(Vector3.UP, atan2(-f.x, -f.z))", "p._x_yaw = atan2(-f.x, -f.z)"]]}})
	var mode_src := c.cut("res://scripts/modes/mode.gd", {"funcs": ["players", "pname_of", "bump"], "rename": {"pname_of": "_mode_pname_of"}})
	var rm_src := c.cut("res://scripts/modes/round_mode.gd", {"funcs": ["_names", "_it_key"]})
	S = c.build("sentai_rules", ["extends RefCounted", SHIMS, body, mode_src, rm_src])
	return S != null


# ------------------------------------------------------------------ dumps (shared with sentai_squad.gd)

static func j(v):
	match typeof(v):
		TYPE_VECTOR2, TYPE_VECTOR2I:
			return [v.x, v.y]
		TYPE_VECTOR3:
			return [v.x, v.y, v.z]
		TYPE_COLOR:
			return [v.r, v.g, v.b, v.a]
		TYPE_ARRAY:
			var out: Array = []
			for x in v:
				out.append(j(x))
			return out
		TYPE_DICTIONARY:
			var out: Array = []
			for k in v:
				out.append([j(k), j(v[k])])
			return out
	return v


static func kd(pid: int, k: Dictionary) -> Array:
	return [pid, int(k.st), float(k.t), float(k.hp), float(k.hpmax), int(k.form), float(k.grow), j(k.pos), float(k.yaw), j(k.cd),
		int(k.sq), int(k.nm), int(k.n), int(k.sw), int(k.br), int(k.sl), bool(k.by_hp), int(k.fin), int(k.wind), float(k.wind_t),
		float(k.wind_len), float(k.beam_t), float(k.beam_a), int(k.beam_n), float(k.air), int(k.jn), float(k.launch_cd),
		float(k.mood), float(k.pt), float(k.get("wade", 0.0)), str(k.get("bmode", "")), float(k.get("bmode_t", -99.0))]


static func hd(pid: int, h: Dictionary) -> Array:
	return [pid, int(h.sq), int(h.ci), float(h.pose_cd), float(h.pose_t), float(h.cd), float(h.sp), bool(h.sp_max), int(h.chain),
		float(h.chain_t), float(h.combo_t), float(h.hit_t), float(h.sp_t), float(h.hold), int(h.mv), int(h.mv_n), float(h.inv),
		float(h.roll_t), float(h.roll_cd), j(h.roll_d), float(h.dive_t), float(h.blast_cd), float(h.ko_t), bool(h.flung),
		float(h.face_t), float(h.heavy_cd), float(h.get("ow_t", -9.0)), float(h.get("posed_at", -99.0)), h.has("called")]


static func sd(s: Dictionary) -> Array:
	return [j(s.ids), int(s.st), float(s.t), float(s.hp), j(s.pos), float(s.yaw), float(s.yoff), float(s.lean), j(s.slots),
		j(s.pc), j(s.block), j(s.cd), j(s.press), int(s.open), float(s.open_t), float(s.ccd), float(s.trip), float(s.stag),
		j(s.last_arm), j(s.aw), j(s.act), float(s.walk), float(s.down_t), bool(s.forced), bool(s.sup), float(s.sup_t),
		float(s.burst_t), float(s.team_t), float(s.team_pose), j(s.vel), float(s.yv), j(s.blk_t), float(s.gauge),
		float(s.bust_t), bool(s.bust_hit), float(s.parry_t), int(s.get("bust_by", 0)), int(s.get("fin_target", 0))]


static func bd(p) -> Array:
	return [p.peer_id, j(p.global_position), j(p.linear_velocity), j(p.last_v), j(p.angular_velocity), float(p.knocked),
		bool(p.freeze), int(p.button_mask), bool(p.face_aim), float(p.grab_immune), bool(p.frozen), j(p.facing), float(p._x_yaw),
		j(p.aim_flat)]


func state(m) -> Dictionary:
	var ks: Array = []
	for pid in m.K:
		ks.append(kd(pid, m.K[pid]))
	var hs: Array = []
	for pid in m.HR:
		hs.append(hd(pid, m.HR[pid]))
	var ss: Array = []
	for s in m.SQ:
		ss.append(sd(s))
	var bs: Array = []
	for pid in m.game.players_by_peer:
		bs.append(bd(m.game.players_by_peer[pid]))
	var hp: Array = []
	var down: Array = []
	var crush: Array = []
	for i in m.city.size():
		hp.append(int(m.city[i].hp))
		if not m.city[i].up:
			down.append(i)
		if m.city[i].has("crush_t"):
			crush.append([i, float(m.city[i].crush_t)])
	var pend: Array = []
	for e in m._pend:
		pend.append([float(e[0]), int(e[1]), str(e[2])])
	var later: Array = []
	for e in m._later:
		later.append([float(e[0]), str(e[1]), j(e[2]), float(e[3]), float(e[4])])
	var routes: Array = []
	for pid in m._routes:
		routes.append([pid, float(m._routes[pid][0]), j(m._routes[pid][1])])
	var stats: Array = []
	for d in [m.dealt, m.poses, m.collateral, m.smashed, m.trips, m.finishers, m.combos, m.specials, m.flung]:
		stats.append(j(d))
	return {"k": ks, "h": hs, "s": ss, "b": bs, "now": float(m._now), "flat": float(m._flat), "flat_list": m._flat_list.duplicate(),
		"send_t": float(m._send_t), "ending": float(m._ending), "end_ids": m._end_ids.duplicate(), "burn_t": float(m._burn_t),
		"burning": m._burning, "pend": pend, "later": later, "prev": j(m._prev), "stats": stats, "hp": hp, "down": down,
		"crush": crush, "routes": routes, "its": m._its.duplicate(), "phase": m.phase, "repicks": m.repicks, "kept": m.kept,
		"picked_from": m._picked_from.duplicate(), "it_turns": j(m.it_turns)}


func drain(m) -> Array:
	var calls: Array = m._x_log.duplicate()
	m._x_log.clear()
	for s in m.game.said:
		calls.append(["say", s[0], s[1]])
	m.game.said.clear()
	return calls


# ------------------------------------------------------------------ scenarios

static func q(x: float, step := 1.0 / 64.0) -> float:
	return snappedf(x, step)


static func qv(v: Vector3, step := 1.0 / 64.0) -> Vector3:
	return Vector3(snappedf(v.x, step), snappedf(v.y, step), snappedf(v.z, step))


func layout(s: int) -> Dictionary:
	if not _layouts.has(s):
		_layouts[s] = P.generate(s)
	return _layouts[s]


## The city as _building builds it (no nodes: the server's dedicated copy).
func city(m, L: Dictionary) -> void:
	m.layout = L
	m.level_seed = int(L.seed) if L.has("seed") else 0
	for e in L.bld:
		var s: Vector3 = e.s
		var v := s.y * (s.x * s.z) / 10.0
		m.city.append({"p": e.at, "s": s, "v": v, "hp": int(e.hp), "hp0": int(e.hp), "up": true})
		m.city_total += v


func add_body(m, pid: int, nm: String, pos: Vector3):
	var p = m.FakeP.new()
	p.peer_id = pid
	p.pname = nm
	p.global_position = pos
	p._x_log = m._x_log
	m.game.players_by_peer[pid] = p
	return p


## A random spot in the city: on a street, by a building, or near `near` (within r).
func spot(g: RandomNumberGenerator, m, near = null, r := 4.0) -> Vector3:
	if near != null and g.randf() < 0.7:
		var a := g.randf_range(-PI, PI)
		var d := g.randf_range(0.3, r)
		return qv(Vector3(near.x + cos(a) * d, 1.0, near.z + sin(a) * d))
	if g.randf() < 0.3 and not m.city.is_empty():
		var b: Dictionary = m.city[g.randi_range(0, m.city.size() - 1)]
		var p: Vector3 = b.p
		return qv(p + Vector3(g.randf_range(-4, 4), 1.0, g.randf_range(-4, 4)))
	var st: Array = m.STREETS
	if g.randf() < 0.5:
		return qv(Vector3(st[g.randi_range(0, 5)] + g.randf_range(-1, 1), 1.0, g.randf_range(-32, 32)))
	return qv(Vector3(g.randf_range(-32, 32), 1.0, st[g.randi_range(0, 5)] + g.randf_range(-1, 1)))


## A roster on a city: opt nk (kaiju), nh (heroes), people (how many are persons: pids 1..), bots (--bot clients: 50..),
## host_bot, lseed. Fillers are 940+ and spawn first (server_start fills before the people's bodies spawn).
## Returns the "in" record: {seed, lseed, roster [[pid, kind, name, pos, skill]], its, host_bot}.
func scenario(g: RandomNumberGenerator, m, s: int, opt := {}) -> Dictionary:
	seed(s)
	m.BotBrain.sk = {}
	m.it_turns.clear()
	var lseed: int = opt.get("lseed", [0, 0, 11, 523][g.randi_range(0, 3)])
	city(m, layout(lseed))
	var nk: int = opt.get("nk", 1 if g.randf() < 0.75 else 2)
	var nh: int = opt.get("nh", g.randi_range(0, 7) if nk == 1 else g.randi_range(2, 11))
	var total := nk + nh
	var people: int = opt.get("people", mini(g.randi_range(0, 3), total))
	var bots: int = opt.get("bots", 1 if total - people > 0 and g.randf() < 0.2 else 0)
	var nfill := total - people - bots
	var roster: Array = []
	var ids: Array = []
	for k in nfill:
		ids.append([940 + k, "filler", str(m.FILLER_NAMES[k % m.FILLER_NAMES.size()])])
	for k in people:
		ids.append([1 + k, "person", "Person%d" % (1 + k)])
	for k in bots:
		ids.append([50 + k, "bot", "Bot%d" % k])
	var centre: Vector3 = spot(g, m)
	for e in ids:
		var pid: int = e[0]
		var pos := spot(g, m, centre, 9.0)
		add_body(m, pid, e[2], pos)
		var sk := q(g.randf_range(0.0, 1.0), 1.0 / 16.0)
		m.BotBrain.sk[pid] = sk
		if e[1] == "filler":
			m._fill.append(pid)
		else:
			m.Net.players[pid] = {"name": e[2], "bot": e[1] == "bot"}
		roster.append([pid, e[1], e[2], j(pos), sk])
	var all: Array = ids.map(func(e): return e[0])
	var its: Array = opt.get("its", [])
	if its.is_empty():
		var pool: Array = all.duplicate()
		for k in nk:
			its.append(pool.pop_at(g.randi_range(0, pool.size() - 1)))
	m._its = its.duplicate()
	m._lab_host_bot = bool(opt.get("host_bot", g.randf() < 0.2))
	return {"seed": s, "lseed": lseed, "roster": roster, "its": its.duplicate(), "host_bot": m._lab_host_bot}


## A body's world step between ticks (a stand-in for the physics; logged as the op, so C# only reads it back):
## parked bodies stay; knocked ones fly and slow; others walk their input's m; gravity to the ground at y = 1.
func world(g: RandomNumberGenerator, m, dt: float) -> Array:
	var out: Array = []
	for pid in m.game.players_by_peer:
		var p = m.game.players_by_peer[pid]
		if p.freeze:
			continue
		var inp: Dictionary = m.game.inputs.get(pid, {})
		var v: Vector3 = p.linear_velocity
		if p.knocked > 0.0:
			p.knocked = maxf(0.0, p.knocked - dt)
			v = Vector3(v.x * 0.97, v.y, v.z * 0.97)
		else:
			var mv: Vector2 = inp.get("m", Vector2.ZERO)
			if not p.frozen:
				v = Vector3(lerpf(v.x, mv.x * 5.0, 0.5), v.y, lerpf(v.z, mv.y * 5.0, 0.5))
			else:
				v = Vector3(0, v.y, 0)
		var pos: Vector3 = p.global_position + v * dt
		v.y -= 15.0 * dt
		if pos.y <= 1.0:
			pos.y = 1.0
			v.y = maxf(v.y, 0.0)
			p._air_t = 0.0
		else:
			p._air_t = p._air_t + dt
		pos.x = clampf(pos.x, -38.0, 38.0)
		pos.z = clampf(pos.z, -38.0, 38.0)
		p.global_position = qv(pos)
		p.linear_velocity = qv(v)
		p._air_t = q(p._air_t)
		p.knocked = q(p.knocked)
		var a: Vector3 = inp.get("a", Vector3.ZERO)
		if Vector2(a.x, a.z).length() > 0.1:
			p.aim_flat = qv(Vector3(a.x, 0, a.z).normalized(), 1.0 / 256.0)
		elif g.randf() < 0.05:
			var r := g.randf_range(-PI, PI)
			p.aim_flat = qv(Vector3(cos(r), 0, sin(r)), 1.0 / 256.0)
		out.append([pid, j(p.global_position), j(p.linear_velocity), p.knocked, p._air_t, j(p.aim_flat)])
	return out


## A random input for a person (or a test's own kaiju / hero): held buttons from `bits`.
func rand_input(g: RandomNumberGenerator, m, pid: int, bits: Array) -> Array:
	var b := 0
	for bit in bits:
		if g.randf() < 0.25:
			b |= int(bit)
	var mv := Vector2.ZERO
	if g.randf() < 0.6:
		var r := g.randf_range(-PI, PI)
		mv = Vector2(q(cos(r), 1.0 / 128.0), q(sin(r), 1.0 / 128.0)) * (1.0 if g.randf() < 0.7 else 0.5)
	var a = null
	if g.randf() < 0.8:
		var r := g.randf_range(-PI, PI)
		a = Vector3(q(cos(r), 1.0 / 128.0), q(g.randf_range(-0.4, 0.6), 1.0 / 128.0), q(sin(r), 1.0 / 128.0))
	var d := {"m": mv, "r": mv, "b": b}
	if a != null:
		d["a"] = a
	m.game.inputs[pid] = d
	return [pid, j(mv), j(a), b]


## "set" ops: change one field of K[id] ("k"), HR[id] ("h"), SQ[id] ("s"), a body ("b"), a building ("c") or the rules
## ("g"). Vector values go as arrays and come back as Vector2 / Vector3 by their length.
func setf(m, what: String, id, field: String, val) -> Array:
	var v = val
	if val is Array and field != "cd" and field != "ids" and field != "_flat_list":
		v = Vector3(val[0], val[1], val[2]) if val.size() == 3 else Vector2(val[0], val[1])
	elif val is Array:
		v = val.duplicate()
	match what:
		"k":
			m.K[id][field] = v
		"h":
			m.HR[id][field] = v
		"s":
			m.SQ[id][field] = v
		"b":
			m.game.players_by_peer[id].set(field, v)
		"c":
			m.city[id][field] = v
		"g":
			m.set(field, v)
	return ["set", what, id, field, val]


func step(m, op: Array) -> Dictionary:
	return {"op": op, "calls": drain(m), "state": state(m)}


func run(w) -> void:
	if not _build():
		return
	var m = S.new()
	var nh = m._new_hero(1, 3)
	var ns = m._new_squad()
	w.write_case("consts", SRC, [{"id": "consts", "in": {}, "out": {
		"match_t": m.MATCH_T, "burn_every": m.BURN_EVERY, "hard_cap": m.HARD_CAP, "city_target": m.CITY_TARGET,
		"grow_time": m.GROW_TIME, "grow_per_city": m.GROW_PER_CITY, "grow_anim": m.GROW_ANIM, "rise_t": m.RISE_T,
		"giant_y": m.GIANT_Y, "giant_scale": m.GIANT_SCALE, "final_scale": m.FINAL_SCALE, "final_y": m.FINAL_Y,
		"small_hp": m.SMALL_HP, "giant_hp": m.GIANT_HP, "final_hp": m.FINAL_HP, "person_w": m.PERSON_W, "tire": m.TIRE,
		"punch": m.PUNCH, "launch_dmg": m.LAUNCH_DMG, "launch_up": m.LAUNCH_UP, "juggle_dmg": m.JUGGLE_DMG, "chain_t": m.CHAIN_T,
		"air_t": m.AIR_T, "punch_cd": m.PUNCH_CD, "pose_cd": m.POSE_CD, "pose_freeze": m.POSE_FREEZE,
		"special_arm": m.SPECIAL_ARM, "max_after": m.MAX_AFTER, "sp_dmg": m.SP_DMG, "sp_max": m.SP_MAX, "team_t": m.TEAM_T,
		"sp_team_t": m.SP_TEAM_T, "team_cd": m.TEAM_CD, "team_dmg": m.TEAM_DMG, "team_pose_dmg": m.TEAM_POSE_DMG,
		"swipe_cd": m.SWIPE_CD, "sweep_cd": m.SWEEP_CD, "sweep_wind": m.SWEEP_WIND, "specials": m.SPECIALS,
		"heavy_t": m.HEAVY_T, "heavy_full": m.HEAVY_FULL, "heavy_dmg": m.HEAVY_DMG, "heavy_cd": m.HEAVY_CD,
		"blast_cd": m.BLAST_CD, "blast_dmg": m.BLAST_DMG, "blast_r": m.BLAST_R, "roll_t": m.ROLL_T, "roll_speed": m.ROLL_SPEED,
		"roll_cd": m.ROLL_CD, "roll_inv": m.ROLL_INV, "dive_t": m.DIVE_T, "dive_dmg": m.DIVE_DMG, "tech_after": m.TECH_AFTER,
		"tech_inv": m.TECH_INV, "wake_inv": m.WAKE_INV, "foot_mask": m.FOOT_MASK, "mv_anim": j(m.MV_ANIM), "beat": m.BEAT,
		"sync_win": m.SYNC_WIN, "sync_win_late": m.SYNC_WIN_LATE, "sync_loosen": m.SYNC_LOOSEN, "sync_force": m.SYNC_FORCE,
		"assemble_t": m.ASSEMBLE_T, "super_t": m.SUPER_T, "combine_cd": m.COMBINE_CD, "robot_hp": m.ROBOT_HP,
		"robot_speed": m.ROBOT_SPEED, "robot_accel": m.ROBOT_ACCEL, "robot_turn": m.ROBOT_TURN,
		"robot_turn_acc": m.ROBOT_TURN_ACC, "trip_t": m.TRIP_T, "trip_stagger": m.TRIP_STAGGER, "arm_cd": m.ARM_CD,
		"arm_wind": m.ARM_WIND, "arm_land": m.ARM_LAND, "arm_lunge": m.ARM_LUNGE, "arm_reach": m.ARM_REACH,
		"arm_dmg": m.ARM_DMG, "parry_t": m.PARRY_T, "block_cut": m.BLOCK_CUT, "gauge_per_dmg": m.GAUGE_PER_DMG,
		"bust_wind": m.BUST_WIND, "bust_t": m.BUST_T, "bust_dmg": m.BUST_DMG, "bust_r": m.BUST_R, "double_t": m.DOUBLE_T,
		"double_dmg": m.DOUBLE_DMG, "beam_cd": m.BEAM_CD, "beam_dmg": m.BEAM_DMG, "cannon_cd": m.CANNON_CD,
		"cannon_dmg": m.CANNON_DMG, "super_cannon": m.SUPER_CANNON, "super_pow": m.SUPER_POW, "burst_t": m.BURST_T,
		"burst_cd": m.BURST_CD, "burst_dmg": m.BURST_DMG, "giant_speed": m.GIANT_SPEED, "wade_t": m.WADE_T,
		"claw_cd": m.CLAW_CD, "claw_wind": m.CLAW_WIND, "claw_dmg": m.CLAW_DMG, "sneeze_cd": m.SNEEZE_CD,
		"sneeze_wind": m.SNEEZE_WIND, "sneeze_dmg": m.SNEEZE_DMG, "slam_cd": m.SLAM_CD, "slam_wind": m.SLAM_WIND,
		"slam_dmg": m.SLAM_DMG, "final_pow": m.FINAL_POW, "beam_sweep_cd": m.BEAM_SWEEP_CD,
		"beam_sweep_wind": m.BEAM_SWEEP_WIND, "beam_sweep_t": m.BEAM_SWEEP_T, "beam_sweep_arc": m.BEAM_SWEEP_ARC,
		"beam_sweep_r": m.BEAM_SWEEP_R, "beam_sweep_dps": m.BEAM_SWEEP_DPS, "down_t": m.DOWN_T,
		"finish_majority_at": m.FINISH_MAJORITY_AT, "finish_anim": m.FINISH_ANIM, "fill_to": m.FILL_TO,
		"filler_names": m.FILLER_NAMES, "slots": m.SLOTS, "slot_names": j(m.SLOT_NAMES), "pal": j(m.PAL),
		"color_names": m.COLOR_NAMES, "voice": m.VOICE, "roll_call_p": m.ROLL_CALL_P, "kaiju": j(m.KAIJU),
		"floor_half": m.FLOOR_HALF, "city_half": m.CITY_HALF, "block": m.BLOCK, "kaiju_spawn": j(m.KAIJU_SPAWN),
		"alley": m.ALLEY, "plaza": j(m.PLAZA), "seed_prefix": m.SEED_PREFIX, "procgen_labs": m.PROCGEN_LABS,
		"crush": m.CRUSH, "streets": m.STREETS, "route_r": m.ROUTE_R, "route_every": m.ROUTE_EVERY,
		"round_time": m.round_time, "cam_dist": m.cam_dist, "cam_pitch": m.cam_pitch, "spawn_center": j(m.spawn_center),
		"countdown_freeze": m.countdown_freeze, "quiet_go": m.quiet_go, "match_decided": m._match_decided(),
		"banner": m.round_banner(), "new_hero": hd(0, nh), "new_squad": sd(ns)}}])

	var g := RandomNumberGenerator.new()
	g.seed = 77001
	var items: Array = []
	for sc in 16:
		items.append(_roles(g, sc))
	w.write_case("roles", SRC, items)

	items = []
	for sc in 10:
		items.append(_flow(g, sc))
	w.write_case("flow", SRC, items)

	items = []
	for sc in 12:
		items.append(_kaiju(g, sc))
	w.write_case("kaiju", SRC, items)

	items = []
	for sc in 12:
		items.append(_hits(g, sc))
	w.write_case("hits", SRC, items)


func _rand_k_pid(g: RandomNumberGenerator, m) -> int:
	var ks: Array = m.K.keys()
	return ks[g.randi_range(0, ks.size() - 1)] if not ks.is_empty() else 0


func _rand_pid(g: RandomNumberGenerator, m) -> int:
	var ps: Array = m.game.players_by_peer.keys()
	return ps[g.randi_range(0, ps.size() - 1)] if not ps.is_empty() else 0


# ------------------------------------------------------------------ roles (A1)

func _roles(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var inp := scenario(g, m, 81000 + sc)
	m.phase = "countdown" if g.randf() < 0.5 else "play"
	inp["phase"] = m.phase
	var steps: Array = []
	m.setup_round(1)
	steps.append(step(m, ["setup", 1]))
	var next_pid := 2000
	for t in 30:
		var roll := g.randf()
		var op: Array
		if roll < 0.12:
			var pos := spot(g, m)
			var person := g.randf() < 0.5
			add_body(m, next_pid, "Late%d" % next_pid, pos)
			if person:
				m.Net.players[next_pid] = {"name": "Late%d" % next_pid, "bot": false}
			op = ["late", next_pid, person, j(pos)]
			next_pid += 1
			m._assign_late()
		elif roll < 0.22:
			var pid := _rand_pid(g, m)
			if pid == 0:
				continue
			m.phase = ["countdown", "play"][g.randi_range(0, 1)]
			m.round_n = 1 if g.randf() < 0.8 else 2
			op = ["left", pid, m.phase, m.round_n]
			m.game.players_by_peer.erase(pid)
			m.game.inputs.erase(pid)
			m.Net.players.erase(pid)
			m.on_player_left(pid)
		elif roll < 0.32:
			var out: Array = []
			for pid in m.game.players_by_peer:
				var i := g.randi_range(0, 11)
				out.append([pid, i, j(m.round_spawn(pid, i))])
			op = ["spawn", out]
		elif roll < 0.42:
			m.phase = "countdown" if g.randf() < 0.85 else "play"
			m.round_n = 1 if g.randf() < 0.9 else 2
			var away: Array = []
			for pid in m.game.players_by_peer:
				if g.randf() < 0.15:
					away.append(pid)
			m._x_away.clear()
			for pid in away:
				m._x_away[pid] = true
			if g.randf() < 0.3:
				m._picked_from = []
			op = ["repick", m.phase, m.round_n, away, m._picked_from.duplicate()]
			m._repick_kaiju()
		elif roll < 0.55:
			var sets: Array = []
			for k in m.SQ.size():
				if g.randf() < 0.5:
					sets.append(setf(m, "s", k, "st", g.randi_range(0, 3)))
			op = ["multi", sets]
		elif roll < 0.62:
			var pid := _rand_k_pid(g, m)
			if pid == 0:
				continue
			op = setf(m, "k", pid, ["st", "form"][g.randi_range(0, 1)], g.randi_range(0, 5))
		elif roll < 0.7:
			m.phase = ["countdown", "play", "post"][g.randi_range(0, 2)]
			op = ["setup", 1, m.phase]
			m._quiet_setup = g.randf() < 0.3
			op.append(m._quiet_setup)
			m.setup_round(1)
			m._quiet_setup = false
		else:
			var lw: Array = []
			var ev: Array = m.everyone()
			if not ev.is_empty() and g.randf() < 0.8:
				lw.append(ev[g.randi_range(0, ev.size() - 1)])
			m._last_winners = lw
			m.phase = ["countdown", "play", "post"][g.randi_range(0, 2)]
			m._now = q(g.randf_range(0.0, 500.0))
			m._phase_t = q(g.randf_range(0.0, 3.0))
			var at := Vector3(q(g.randf_range(-35, 35)), 1.0, q(g.randf_range(-35, 35)))
			var bi := g.randi_range(0, m.city.size() - 1)
			var h := q(g.randf_range(0.0, 12.0))
			var names: Array = []
			var pilots: Array = []
			for pid in m.game.players_by_peer.keys() + [12345]:
				names.append([pid, m.pname_of(pid)])
				pilots.append([pid, m._pilot_sq(pid)])
			var kph: Array = []
			for pid in m.K:
				kph.append([pid, m.kphase(m.K[pid])])
			var hud: Dictionary = m.hud()
			op = ["query", lw, m.phase, m._now, m._phase_t, j(at), bi, h]
			steps.append({"op": op, "calls": drain(m), "out": {"names": names, "pilots": pilots, "kphase": kph,
				"timeout": m.timeout_winners().duplicate(), "result": m._round_result_text(), "hud": j(hud),
				"bdist": m._bdist(bi, at), "bhp": m._bhp(h)}})
			continue
		steps.append(step(m, op))
	return {"id": "roles#%d seed=%d k=%d" % [sc, inp.seed, inp.its.size()], "in": inp, "out": {"steps": steps}}


# ------------------------------------------------------------------ flow (A2)

func _flow(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var inp := scenario(g, m, 82000 + sc)
	m.setup_round(1)
	var steps: Array = [step(m, ["setup", 1])]
	m.phase = "play"
	var evs := ["st_punch", "st_roar", "st_vo_laugh", "st_vo_jikai", "st_swipe"]
	for t in 60:
		var roll := g.randf()
		var op: Array
		if roll < 0.2:
			op = _rand_set(g, m)
		elif roll < 0.32:
			var dt := q(g.randf_range(0.0, 1.2))
			m.phase = "play"
			op = ["check_end", dt]
			if g.randf() < 0.3:
				m._flat = q(m.city_total * g.randf_range(0.5, 0.8))
				op.append(m._flat)
			m._check_end(dt)
		elif roll < 0.38:
			var ids: Array = []
			for k in g.randi_range(0, 3):
				ids.append(_rand_pid(g, m))
			var tt := q(g.randf_range(0.0, 3.0))
			op = ["end_in", tt, ids]
			m._end_in(tt, ids)
		elif roll < 0.48:
			var dt := q(g.randf_range(0.0, 1.0))
			var add: Array = []
			for k in g.randi_range(0, 3):
				var e := [q(g.randf_range(-0.5, 2.0)), 7000 + g.randi_range(0, 5), ["claw", "sweep", "slam"][g.randi_range(0, 2)]]
				add.append(e.duplicate())
				m._pend.append(e)
			op = ["pend", add, dt]
			m._pend_tick(dt)
		elif roll < 0.54:
			var pid := _rand_k_pid(g, m)
			if pid == 0:
				continue
			var kind := g.randi_range(1, 5)
			var tt := q(g.randf_range(0.1, 2.0))
			op = ["wind", pid, kind, tt, "claw"]
			m._wind(pid, kind, tt, "claw")
			steps.append(step(m, op))
			m._pend.pop_back()
			continue
		elif roll < 0.64:
			var tt := q(g.randf_range(-0.5, 2.0))
			var at = null if g.randf() < 0.4 else Vector3(q(g.randf_range(-30, 30)), 1.0, q(g.randf_range(-30, 30)))
			var ev: String = evs[g.randi_range(0, evs.size() - 1)]
			var size := q(g.randf_range(0.5, 2.0))
			var pitch := q(g.randf_range(0.8, 1.2))
			op = ["later", tt, ev, j(at), size, pitch]
			m._snd_later(tt, ev, at, size, pitch)
		elif roll < 0.72:
			var dt := q(g.randf_range(0.0, 1.0))
			op = ["later_tick", dt]
			m._later_tick(dt)
		elif roll < 0.8:
			m._now = q(g.randf_range(0.0, 400.0))
			op = ["send", m._now]
			m._send_state()
		elif roll < 0.86:
			m.phase = ["countdown", "play", "post"][g.randi_range(0, 2)]
			op = ["bench", m.phase]
			m._bench_tick()
		elif roll < 0.9:
			var pid := _rand_pid(g, m)
			if pid == 0:
				continue
			var on := g.randf() < 0.6
			op = ["park", pid, on]
			m._park(m.game.players_by_peer[pid], on)
		elif roll < 0.93:
			op = ["release"]
			m._release_all()
		elif roll < 0.96:
			var pid := _rand_pid(g, m)
			if pid == 0:
				continue
			op = ["misc", pid, m.unstuck_allowed(m.game.players_by_peer[pid]), m.round_lines()]
		else:
			m.phase = "play" if g.randf() < 0.8 else "post"
			var ids: Array = [_rand_pid(g, m)]
			op = ["end", m.phase, ids]
			m.end_round(ids)
		steps.append(step(m, op))
	return {"id": "flow#%d seed=%d k=%d" % [sc, inp.seed, inp.its.size()], "in": inp, "out": {"steps": steps}}


## A random state change for the flow / dump coverage (K, HR, SQ or a body).
func _rand_set(g: RandomNumberGenerator, m) -> Array:
	var r := g.randf()
	if r < 0.35 and not m.K.is_empty():
		var pid := _rand_k_pid(g, m)
		var f: String = ["st", "hp", "grow", "wind", "wind_t", "beam_t", "beam_a", "air", "t", "form", "yaw"][g.randi_range(0, 10)]
		var v
		match f:
			"st":
				v = g.randi_range(0, 5)
			"form":
				v = g.randi_range(0, 2)
			"wind":
				v = g.randi_range(0, 5)
			"beam_t":
				v = q(g.randf_range(-1.0, 2.0))
			_:
				v = q(g.randf_range(0.0, 3.0)) if f != "hp" else q(g.randf_range(-10.0, 1500.0))
		return setf(m, "k", pid, f, v)
	if r < 0.6 and not m.HR.is_empty():
		var hs: Array = m.HR.keys()
		var pid: int = hs[g.randi_range(0, hs.size() - 1)]
		var f: String = ["sp", "sp_max", "mv", "hold", "inv", "roll_t", "pose_t"][g.randi_range(0, 6)]
		var v
		match f:
			"sp_max":
				v = g.randf() < 0.5
			"mv":
				v = g.randi_range(0, 12)
			"hold":
				v = q(g.randf_range(-1.0, 1.5))
			_:
				v = q(g.randf_range(0.0, 2.0))
		return setf(m, "h", pid, f, v)
	if r < 0.85 and not m.SQ.is_empty():
		var k := g.randi_range(0, m.SQ.size() - 1)
		var f: String = ["open", "open_t", "sup", "sup_t", "gauge", "bust_t", "hp", "st", "press"][g.randi_range(0, 8)]
		var v
		match f:
			"open":
				v = g.randi_range(0, 2)
			"st":
				v = g.randi_range(0, 1)
			"sup":
				v = g.randf() < 0.5
			"press":
				var ids: Array = m.SQ[k].ids
				var d := {}
				for pid in ids:
					if g.randf() < 0.6:
						d[pid] = q(m._now - g.randf_range(0.0, 2.0))
				m.SQ[k].press = d
				return ["set", "s", k, "press", j(d)]
			_:
				v = q(g.randf_range(-1.0, 3.0)) if f != "hp" else q(g.randf_range(0.0, 220.0))
		return setf(m, "s", k, f, v)
	var pid := _rand_pid(g, m)
	if pid == 0:
		return ["noop"]
	var f: String = ["global_position", "knocked", "freeze"][g.randi_range(0, 2)]
	var v
	match f:
		"global_position":
			v = [q(g.randf_range(-30, 30)), q(g.randf_range(0.5, 5.0)), q(g.randf_range(-30, 30))]
		"knocked":
			v = q(g.randf_range(0.0, 1.0))
		_:
			v = g.randf() < 0.3
	return setf(m, "b", pid, f, v)


# ------------------------------------------------------------------ kaiju (A3)

## Kaiju ticks. Each tick: the fake world moves the bodies (logged), the kaiju's input is drawn (logged), the pressed
## bits computed from it, and _kaiju_tick runs for every kaiju. Now and then a "set" op jumps the fight along.
func _kaiju(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var inp := scenario(g, m, 83000 + sc, {"nk": 1 if sc % 3 else 2, "nh": g.randi_range(1, 6)})
	m.setup_round(1)
	# the heroes start round the kaiju so swipes and sweeps reach them
	for pid in m.K:
		var kb = m.game.players_by_peer[pid]
		for h in m.HR:
			if g.randf() < 0.7:
				m.game.players_by_peer[h].global_position = spot(g, m, kb.global_position, 3.5)
	inp["moved"] = []
	for pid in m.game.players_by_peer:
		inp.moved.append([pid, j(m.game.players_by_peer[pid].global_position)])
	var steps: Array = [step(m, ["setup", 1])]
	var prev := {}
	for t in 220:
		var roll := g.randf()
		var op: Array
		if roll < 0.08:
			var pid := _rand_k_pid(g, m)
			var f: String = ["grow", "hp", "st", "form", "air", "beam_t", "t", "wind"][g.randi_range(0, 7)]
			var v
			match f:
				"grow":
					v = q(g.randf_range(0.9, 1.0))
				"hp":
					v = q(g.randf_range(-1.0, 30.0))
				"st":
					v = [0, 2, 2, 3, 4, 5][g.randi_range(0, 5)]
				"form":
					v = g.randi_range(1, 2)
				"air":
					v = q(g.randf_range(0.0, 1.0))
				"beam_t":
					v = q(g.randf_range(0.0, 2.0))
				"t":
					v = q(g.randf_range(0.0, 6.0))
				"wind":
					v = 0
			op = setf(m, "k", pid, f, v)
		elif roll < 0.1:
			op = ["drop_pend", m._pend.size()]
			m._pend.clear()
		else:
			var dt := 1.0 / 30.0 if g.randf() < 0.8 else q(g.randf_range(0.05, 0.3))
			var wd := world(g, m, dt)
			var ins: Array = []
			var prs: Array = []
			for pid in m.K:
				var e := rand_input(g, m, pid, [1, 4, 8])
				ins.append(e)
				var b: int = e[3]
				var pr: int = b & ~int(prev.get(pid, 0))
				prev[pid] = b
				prs.append(pr)
			m._now += dt
			op = ["tick", dt, wd, ins]
			var i := 0
			for pid in m.K.keys():
				m._kaiju_tick(pid, dt, prs[i])
				i += 1
			if t % 4 != 0:
				steps.append({"op": op, "calls": drain(m)})   # (the state every 4th tick)
				continue
		steps.append(step(m, op))
	return {"id": "kaiju#%d seed=%d k=%d" % [sc, inp.seed, inp.its.size()], "in": inp, "out": {"steps": steps}}


# ------------------------------------------------------------------ hits (A4)

func _hits(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var inp := scenario(g, m, 84000 + sc, {"nk": 1 if sc % 3 else 2, "nh": g.randi_range(1, 6)})
	m.setup_round(1)
	for pid in m.K:
		var kb = m.game.players_by_peer[pid]
		m.K[pid].pos = Vector3(kb.global_position.x, 0, kb.global_position.z)
		for h in m.HR:
			if g.randf() < 0.7:
				m.game.players_by_peer[h].global_position = spot(g, m, kb.global_position, 5.0)
	inp["moved"] = []
	for pid in m.game.players_by_peer:
		inp.moved.append([pid, j(m.game.players_by_peer[pid].global_position)])
	var steps: Array = [step(m, ["setup", 1])]
	m.phase = "play"
	for t in 90:
		var roll := g.randf()
		var op: Array
		m._now = q(m._now + g.randf_range(0.0, 0.6))
		var now0: float = m._now
		if roll < 0.12:
			var pid := _rand_k_pid(g, m)
			var f: String = ["st", "form", "yaw", "pos", "hp"][g.randi_range(0, 4)]
			var v
			match f:
				"st":
					v = [0, 2, 2, 3][g.randi_range(0, 3)]
				"form":
					v = g.randi_range(1, 2)
				"yaw":
					v = q(g.randf_range(-PI, PI))
				"pos":
					var at := spot(g, m)
					v = [at.x, 0.0, at.z]
				"hp":
					v = q(g.randf_range(0.0, 1500.0))
			op = setf(m, "k", pid, f, v)
		elif roll < 0.3:
			var pid := _rand_k_pid(g, m)
			var what: String = ["sweep", "claw", "sneeze", "slam", "beam", "bogus"][g.randi_range(0, 5)]
			op = ["land", m._now, pid if g.randf() < 0.9 else 4242, what]
			m._land(op[2], what)
		elif roll < 0.4:
			var pid := _rand_k_pid(g, m)
			var at := spot(g, m)
			var yaw := q(g.randf_range(-PI, PI))
			var fwd := Vector3(-sin(yaw), 0, -cos(yaw))
			var r := q(g.randf_range(2.0, 12.0))
			var half: float = [20.0, 70.0, 180.0][g.randi_range(0, 2)]
			var dmg := q(g.randf_range(1.0, 15.0))
			var kr: float = [0.0, 5.0, 10.0][g.randi_range(0, 2)]
			var most := g.randi_range(1, 3)
			var bdmg := g.randi_range(1, 2)
			op = ["area", m._now, pid, j(at), yaw, r, half, dmg, kr, most, bdmg]
			m._area(pid, at, fwd, r, half, dmg, kr, most, bdmg)
		elif roll < 0.5:
			var pid := _rand_pid(g, m)
			var dir := Vector3(q(g.randf_range(-1, 1)), 0, q(g.randf_range(-1, 1)))
			var spd := q(g.randf_range(4.0, 13.0))
			var by: int = [0, _rand_k_pid(g, m)][g.randi_range(0, 1)]
			var stg := q(g.randf_range(0.3, 1.2))
			var kn := g.randf() < 0.5
			op = ["fling" if not kn else "knock", m._now, pid, j(dir), spd, by, stg]
			if kn:
				m._knock(m.game.players_by_peer[pid], dir, spd, stg)
			else:
				m._fling(m.game.players_by_peer[pid], dir, spd, by, stg)
		elif roll < 0.62:
			var i := g.randi_range(0, m.city.size() - 1)
			var by: int = [0, -1, _rand_k_pid(g, m), _rand_pid(g, m)][g.randi_range(0, 3)]
			var kind: String = ["hit", "crush", "flatten"][g.randi_range(0, 2)]
			var dmg := g.randi_range(1, 3)
			op = [kind, m._now, i, by, dmg]
			match kind:
				"hit":
					m._hit_building(i, dmg, by)
				"crush":
					op.append(m._crush(i, by))
				"flatten":
					m._flatten(i, by)
		elif roll < 0.74:
			var pid := _rand_k_pid(g, m) if g.randf() < 0.9 else 4242
			var dmg := q(g.randf_range(0.0, 40.0))
			var by: int = [0, _rand_pid(g, m)][g.randi_range(0, 1)]
			op = ["damage", m._now, pid, dmg, by]
			m._damage_kaiju(pid, dmg, by)
		elif roll < 0.82:
			var dt := q(g.randf_range(0.0, 1.0))
			var add: Array = []
			for k in g.randi_range(0, 2):
				var e := [q(g.randf_range(-0.2, 1.0)), _rand_k_pid(g, m), ["claw", "sweep", "slam", "sneeze"][g.randi_range(0, 3)]]
				add.append(e.duplicate())
				m._pend.append(e)
			op = ["pend", m._now, add, dt]
			m._pend_tick(dt)
		elif roll < 0.9:
			var dt := q(g.randf_range(0.0, 1.0))
			m._now = q(g.randf_range(m.MATCH_T - 1.0, m.MATCH_T + 30.0))
			m._ending = -1.0
			op = ["burn", m._now, dt]
			m._check_end(dt)
			m.phase = "play"
		elif roll < 0.95:
			var tgt: Array = m._small_heroes()
			var pid := _rand_pid(g, m)
			var at := spot(g, m)
			var f := Vector3(q(g.randf_range(-1, 1)), 0, q(g.randf_range(-1, 1)))
			var md := q(g.randf_range(-0.5, 0.9))
			var cp := Vector3(q(g.randf_range(-30, 30)), 0, q(g.randf_range(-30, 30)))
			op = ["query", m._now, pid, j(at), j(f), md, j(cp)]
			steps.append({"now": now0, "op": op, "calls": drain(m), "out": {"small": tgt, "invuln": m._invuln(pid),
				"front": m._front(at, f, cp, md), "clamp": j(m._clamp_city(cp * 1.5, md + 2.0))}})
			continue
		else:
			op = _rand_set(g, m)
		var st := step(m, op)
		st["now"] = now0
		steps.append(st)
	return {"id": "hits#%d seed=%d k=%d" % [sc, inp.seed, inp.its.size()], "in": inp, "out": {"steps": steps}}
