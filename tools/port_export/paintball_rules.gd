extends RefCounted
## Golden cases: the pure rules of scripts/modes/paintball.gd (card P4-PB-01; C#: port/core/Paintball/PaintballRules*.cs,
## PaintballProblems.cs; tests: port/tests/Paintball/PaintballRules{A,B,C}Tests.cs, PaintballProblemsTests.cs).
##   consts:   the tunables (42-88).
##   maps:     every map's data the rules and bots read (pb_map.gd fields after _init: bases, buckets, decks, jugs,
##             weapons, cover, hedges, pool, tramps, sprinklers, mower lanes, crate box, nav...) and
##             map.spawn_point / deck_point under seed(n) (they draw from the global generator).
##   misc:     spawn_point / home_dir / _deck_point / wins_needed / round_time (setting x lab) / button_enabled /
##             on_hold refills / alive_of / _wname / unstuck_point / unstuck_allowed / jet_angle (A, PB-02).
##   hud:      hud(), prompt_for(p) (client _st, pred_mag, _cl_t, pad), records_stats(), results_text() with the
##             award / note lines, over random match states (A, PB-02).
##   spread:   my_spread() over random client states (A, PB-02).
##   rounds:   16 seeded matches through the real server_tick round machine (_start_round, _end_round, overtime,
##             problem order, alive_of, _eliminate) at dt 0.1; the per-player tick, problems, pickups, balloons,
##             tracers and sync are shims that only log their call. Ops inject outs, round damage, hp and joins.
##             (B, PB-03; note: it runs the real _eliminate 1047-1077 too, which PB-04 ports.)
##   players:  12 seeded sessions through the real _tick_players at 60 Hz with scripted inputs (fire / ADS /
##             crouch / sprint / slide / dive / reload buttons, sticks, velocities), plus _damage, _eliminate,
##             _take, _heal and on_hold ops; _fire is a logging shim (PC PB-12). The PbBody fields read/written
##             are listed in PHASE4.md PB-01's decision. (C, PB-04)
##   problems: seeded sessions of _begin_problem / _tick_problem / _stop_problems for sprinklers, storm (with
##             _bolt_spot), supply (crates, _take, big heads); dog / blower / mower are logging shims (PC). (PB-06)
## Every engine call (impulse, knock, spawn, despawn, fx, announce, respawn, sends) is logged in order.
## Built from the real source with tools/port_export/_cut.gd (paintball.gd does not compile under --script).
## Text swaps (the composite only): `is_instance_valid(` -> `_x_valid(` (despawned fakes stay objects),
## `(e is RigidBody3D)` -> `e._x_rb`, `multiplayer.has_multiplayer_peer()` -> `_x_mp`, `Controls.using_pad` -> `_x_pad`,
## `super.server_tick(dt)` -> `_x_super_tick(dt)`, `super(p)` (unstuck_point) -> `_x_super_unstuck(p)`,
## `PbLab.tick(self, dt)` -> `pass`, `PbLab.quiet()` -> `false`, `PbBots.think(self, b, dt)` -> `{}`.

const Cut = preload("res://tools/port_export/_cut.gd")
const Maps = preload("res://scripts/modes/paintball/maps.gd")
const Guns = preload("res://scripts/modes/paintball/guns.gd")
const PATH := "res://scripts/modes/paintball.gd"
const SRC := "scripts/modes/paintball.gd"
const MAP_IDS := ["backyard", "culdesac", "park", "site", "mall"]

const CONSTS := ["SHOT_SPEED", "SHOT_G", "ELEV_BIAS", "ASSIST_DEG", "ASSIST_RANGE", "ROUND_TIME", "PAUSE_TIME",
	"OUT_TO_DECK", "REGEN_DELAY", "REGEN_RATE", "POOL_HEAL", "WASH_HEAL", "ADS_SPEED", "CROUCH_SPEED", "SLIDE_TIME",
	"SLIDE_CD", "DIVE_CD", "JUG_RESPAWN", "WEAPON_RESPAWN", "BIG_HEAD_TIME", "BUTTONS_MINE", "PROBLEMS",
	"PROBLEM_NAMES", "CRATE_NAMES", "CRATE_COLORS", "TRAMP_V", "BOLT_EVERY", "BOLT_AIMED", "BOLT_WARN", "BOLT_R",
	"BOLT_PLAYER_CD", "BOLT_SHOVE", "OT_DRIP", "OT_MAX", "BALLOON_CD", "BALLOON_REFILL", "BUCKET_RATE", "DOG_HITS",
	"DOG_IMMUNE", "DOG_CHASE_MAX", "WF"]
const VARS := ["map", "map_id", "points", "round_n", "round_t", "_pause", "_winner", "_round_winner", "contested", "pl",
	"out", "_out_t", "_prev_b", "_hist", "problem_order", "active", "_clock", "_sprk_on", "_sprk_t", "_sprk_phase",
	"_soak", "dog", "mower", "_dog_carry", "_dog_victim", "wind", "_wind_t", "_wind_warn", "_bolt_t", "_bolts",
	"_bolt_last", "_bolt_hit", "bolt_log", "overtime", "_ot_t", "_round_dmg", "bucket_fills", "_crate_t", "_crates",
	"head_t", "tags", "outs_by", "deaths", "dmg_by", "heads", "painted", "ff", "balloon_hits", "dog_victims",
	"survived", "dives", "dog_catchers", "shots_fired", "hits_landed", "reloads", "big_heads", "big_head_hits", "_st", "board",
	"pred_mag", "_g", "_cl_t", "_board_dirty", "_sync_t", "_fill_bots", "_hedges", "pose", "pose_b", "refusals",
	"net_bytes"]
const FUNCS_COMMON := ["spawn_data", "spawn_point", "home_dir", "_deck_point", "settings", "wins_needed",
	"button_enabled", "on_hold", "_fresh", "_ps", "alive_of", "round_time", "_wname", "_heal", "_damage", "_eliminate",
	"_take", "jet_angle", "prompt_for", "hud", "records_stats", "results_text", "_nm", "my_spread", "unstuck_point",
	"unstuck_allowed", "_tell_count", "_hit_mark", "_hurt_note"]
const FUNCS_ROUND := ["_start_round", "_end_round", "server_tick", "_record_history", "is_over"]
const FUNCS_PLAYERS := ["_tick_players"]
const FUNCS_PROBLEMS := ["_begin_problem", "_stop_problems", "_tick_problem", "_tick_sprinklers", "_tick_storm",
	"_bolt_spot", "_tick_supply"]
const MODE_FUNCS := ["players", "team_of", "team_ids", "team_players", "team_spawn_data", "pname_of", "top_of",
	"is_bot_id", "award", "note", "note_all", "bump"]

const SHIMS := """
const Guns = preload("res://scripts/modes/paintball/guns.gd")
const Profiles = preload("res://scripts/feel/profiles.gd")


class FakeBasis:
	var y := Vector3.UP


class FakeP:
	var peer_id := 0
	var eid := 0
	var pname := ""
	var team := 0
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var angular_velocity := Vector3.ZERO
	var global_basis = FakeBasis.new()
	var aim := Vector3(0, 0, -1)
	var aim_flat := Vector3(0, 0, -1)
	var facing := Vector3(0, 0, -1)
	var knocked := 0.0
	var eliminated := false
	var mods := {}
	var button_mask := -1
	var face_aim := true
	var vehicle = null
	var mass := 60.0
	var has_cam := true
	var last_v := Vector3.ZERO
	var net_flags := 0
	var puppet := false
	var _snd_v = null
	var freeze := false
	var _x_rb := true
	var _x_dead := false
	var _x_log: Array = []
	func _init() -> void:
		set_meta("is_player", true)
	func apply_central_impulse(v: Vector3) -> void:
		_x_log.append(["imp", peer_id, [v.x, v.y, v.z]])
	func apply_central_force(v: Vector3) -> void:
		_x_log.append(["force", peer_id, [v.x, v.y, v.z]])
	func knock(t: float) -> void:
		_x_log.append(["knock", peer_id, t])
	func prof() -> Dictionary:
		return Profiles.MOVE.shooter


class FakeE:
	var eid := 0
	var kind := ""
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var mass := 10.0
	var freeze := false
	var last_v := Vector3.ZERO
	var _x_rb := true
	var _x_dead := false
	var _x_log: Array = []
	func apply_central_impulse(v: Vector3) -> void:
		_x_log.append(["eimp", eid, [v.x, v.y, v.z]])
	func apply_central_force(v: Vector3) -> void:
		_x_log.append(["eforce", eid, [v.x, v.y, v.z]])


class FakeNet:
	var players := {}
	var lab := ""
	var dedicated := true
	var peers := {}
	var bots := {}
	var me := 1
	func is_peer(pid: int) -> bool:
		return peers.has(pid)
	func is_bot(pid: int) -> bool:
		return bots.has(pid)
	func my_id() -> int:
		return me
	func log_line(_s: String) -> void:
		pass


class FakeButtons:
	var _x_log: Array = []
	func flash(pid: int, zone: String, bid: String, text: String, t: float, _c := Color.WHITE) -> void:
		_x_log.append(["flash", pid, zone, bid, text, t])


class FakeGame:
	var players_by_peer := {}
	var inputs := {}
	var entities := {}
	var hud = null
	var _x_log: Array = []
	var _x_eid := 1000
	func announce(text: String, big := false) -> void:
		_x_log.append(["say", text, big])
	func fx(k: String, p: Vector3, s := 1.0) -> void:
		_x_log.append(["fx", k, [p.x, p.y, p.z], s])
	func spawn(kind: String, at, d: Dictionary):
		var e = FakeE.new()
		_x_eid += 1
		e.eid = _x_eid
		e.kind = kind
		e.global_position = at if at is Vector3 else at.origin
		e.mass = float(d.get("mass", 10.0))
		e.freeze = bool(d.get("frozen", false))
		e._x_log = _x_log
		entities[e.eid] = e
		_x_log.append(["spawn", kind, [e.global_position.x, e.global_position.y, e.global_position.z], e.eid])
		return e
	func despawn(eid: int) -> void:
		var e = entities.get(eid)
		if e != null:
			e._x_dead = true
			entities.erase(eid)
		_x_log.append(["despawn", eid])


var Net: FakeNet = FakeNet.new()
var game: FakeGame = FakeGame.new()
var buttons: FakeButtons = FakeButtons.new()
var teams := {}
var team_plan := {}
var title := "BACKYARD PAINTBALL"
var awarded: Array = []
var award_detail := {}
var lab_m := {}
var time_left := -1.0
var _wbtn = null
var _x_mp := true
var _x_pad := false
var _x_set := {"rounds": 3, "round_time": 0}
var _x_lb := 0
var _x_syncs := 0
var _x_ticks := {}


func setting(id: String):
	return _x_set.get(id)


func _x_valid(e) -> bool:
	return e != null and not e._x_dead


func _x_super_tick(dt: float) -> void:
	if time_left > 0.0:
		time_left = maxf(0.0, time_left - dt)


func _x_super_unstuck(p) -> Vector3:
	return Vector3(0, -100, p.peer_id)


func respawn(p, where = null) -> void:
	game._x_log.append(["respawn", p.peer_id, [where.x, where.y, where.z]])
	p.global_position = where


func _me():
	if game == null or not _x_mp:
		return null
	var p = game.players_by_peer.get(Net.my_id())
	return p if p != null and _x_valid(p) else null


func local_buttons() -> int:
	return _x_lb


func _send_all(method: String, args: Array) -> void:
	game._x_log.append(["all", method, _x_args(args)])


func _send_to(pid: int, method: String, args: Array) -> void:
	game._x_log.append(["to", pid, method, _x_args(args)])


func _x_args(args: Array) -> Array:
	var out: Array = []
	for a in args:
		out.append([a.x, a.y, a.z] if a is Vector3 else (Array(a) if a is PackedByteArray else a))
	return out


func _fire(p, _s: Dictionary, _wd: Dictionary) -> void:
	game._x_log.append(["fire", p.peer_id])


func _fill_teams() -> void:
	game._x_log.append(["fill_teams"])


func _respawn_hedges() -> void:
	game._x_log.append(["hedges"])


func _tick_balloons(_dt: float) -> void:
	pass


func _tick_pickups(_dt: float) -> void:
	pass


func _tick_tramps() -> void:
	pass


func _flush_tracers() -> void:
	pass


func _sync() -> void:
	_x_syncs += 1


func _spawn_dog() -> void:
	game._x_log.append(["spawn_dog"])


func _tick_dog(_dt: float) -> void:
	_x_ticks["dog"] = int(_x_ticks.get("dog", 0)) + 1


func _tick_blower(_dt: float) -> void:
	_x_ticks["blower"] = int(_x_ticks.get("blower", 0)) + 1


func _spawn_mower() -> void:
	game._x_log.append(["spawn_mower"])


func _tick_mower(_dt: float) -> void:
	_x_ticks["mower"] = int(_x_ticks.get("mower", 0)) + 1
"""

const SHIM_ROUND := """
func _tick_players(_dt: float) -> void:
	pass


func _begin_problem(pr: String) -> void:
	game._x_log.append(["begin", pr])


func _stop_problems() -> void:
	game._x_log.append(["stop"])
	active = []


var _x_pticks := {}


func _tick_problem(pr: String, _dt: float) -> void:
	_x_pticks[pr] = int(_x_pticks.get(pr, 0)) + 1
"""

const SHIM_PLAYERS := """
func _record_history() -> void:
	pass
"""

var R = null    # round machine composite
var P = null    # players composite
var Q = null    # problems composite


func _compose(c, funcs: Array) -> String:
	var body: String = c.cut(PATH, {"consts": CONSTS, "vars": VARS, "funcs": funcs, "swaps": {
		"server_tick": [["super.server_tick(dt)", "_x_super_tick(dt)"], ["PbLab.tick(self, dt)", "pass"],
			["PbLab.quiet()", "false"], ["PbBots.think(self, b, dt)", "{}"]],
		"unstuck_point": [["super(p)", "_x_super_unstuck(p)"]],
		"my_spread": [["multiplayer.has_multiplayer_peer()", "_x_mp"]],
		"prompt_for": [["Controls.using_pad", "_x_pad"]],
		"_tick_sprinklers": [["(e is RigidBody3D)", "e._x_rb"]],
		"_tick_storm": [["(e is RigidBody3D)", "e._x_rb"]]}})
	body = body.replace("is_instance_valid(", "_x_valid(")
	var mode_src: String = c.cut("res://scripts/modes/mode.gd", {"consts": ["TEAM_NAMES", "TEAM_COLORS"], "funcs": MODE_FUNCS})
	return body + "\n\n\n" + mode_src


func _build() -> bool:
	var c = Cut.new()
	var common: Array = FUNCS_COMMON
	R = c.build("paintball_rules", ["extends RefCounted", SHIMS, SHIM_ROUND, _compose(c, common + FUNCS_ROUND)])
	if R == null:
		return false
	P = c.build("paintball_rules", ["extends RefCounted", SHIMS, SHIM_PLAYERS, _compose(c, common + FUNCS_PLAYERS)])
	if P == null:
		return false
	Q = c.build("paintball_rules", ["extends RefCounted", SHIMS, _compose(c, common + FUNCS_PROBLEMS)])
	return Q != null


static func _v(v: Vector3) -> Array:
	return [v.x, v.y, v.z]


static func _vs(a: Array) -> Array:
	var out: Array = []
	for v in a:
		out.append(_v(v))
	return out


static func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out


static func _j(x):
	## Plain JSON shapes: vectors -> arrays, dicts keep their order as [[k, v], ...] when keys are not strings.
	if x is Vector3:
		return _v(x)
	if x is Vector2:
		return [x.x, x.y]
	if x is Dictionary:
		var str_keys := true
		for k in x:
			if not k is String:
				str_keys = false
		if str_keys:
			var o := {}
			for k in x:
				o[k] = _j(x[k])
			return o
		var arr: Array = []
		for k in x:
			arr.append([k, _j(x[k])])
		return arr
	if x is Array or x is PackedInt32Array or x is PackedByteArray:
		var arr: Array = []
		for e in x:
			arr.append(_j(e))
		return arr
	if x is Color:
		return [x.r, x.g, x.b, x.a]
	if x is Rect2:
		return [x.position.x, x.position.y, x.size.x, x.size.y]
	return x


func _drain(m) -> Array:
	var calls: Array = m.game._x_log.duplicate(true)
	m.game._x_log.clear()
	calls.append_array(m.buttons._x_log)
	m.buttons._x_log.clear()
	return calls


func _q(g: RandomNumberGenerator, a: float, b: float) -> float:
	return roundf(g.randf_range(a, b) * 32.0) / 32.0


func _qv(g: RandomNumberGenerator, s: float, y := 0.0) -> Vector3:
	return Vector3(_q(g, -s, s), y, _q(g, -s, s))


func _fresh_mode(S, map_id: String):
	var m = S.new()
	m.map_id = map_id
	m.map = Maps.make(map_id)
	return m


func _body(m, pid: int, team: int, pos: Vector3, nm := ""):
	var p = m.FakeP.new()
	p.peer_id = pid
	p.eid = pid + 100
	p.pname = nm if nm != "" else "P%d" % pid
	p.team = team
	p.global_position = pos
	p._x_log = m.game._x_log
	m.game.players_by_peer[pid] = p
	m.game.entities[p.eid] = p
	m.teams[pid] = team
	return p


func run(w) -> void:
	if not _build():
		return
	_consts(w)
	_maps(w)
	_misc(w)
	_hud(w)
	_spread(w)
	_rounds(w)
	_players(w)
	_problems(w)


func _consts(w) -> void:
	var m = R.new()
	var out := {}
	for c in CONSTS:
		if c == "WF":
			continue
		out[c] = _j(m.get(c))
	w.write_case("consts", SRC, [{"id": "consts", "in": {}, "out": out}])


func _maps(w) -> void:
	var items: Array = []
	for id in MAP_IDS:
		var mp = Maps.make(id)
		var sp: Array = []
		seed(4100 + MAP_IDS.find(id))
		for t in 2:
			for k in 14:
				sp.append([t, k, _v(mp.spawn_point(t, k))])
		var dk: Array = []
		for s in [-1.0, 1.0, -1.0, 1.0]:
			dk.append([s, _v(mp.deck_point(s))])
		var cover: Array = []
		for c in mp.cover:
			cover.append([_v(c[0]), _v(c[1])])
		var hedges: Array = []
		for h in mp.hedges:
			hedges.append([_v(h[0]), _v(h[1])])
		var weapons: Array = []
		for wp in mp.weapons:
			weapons.append([_v(wp[0]), wp[1]])
		var sup: Array = []
		for pr in ["sprinklers", "dog", "blower", "mower", "storm", "supply"]:
			sup.append(mp.supports(pr))
		items.append({"id": "map %s" % id, "in": {"id": id, "seed": 4100 + MAP_IDS.find(id)}, "out": {
			"name": mp.name, "half": [mp.half.x, mp.half.y], "bases": _vs(mp.bases), "base_r": mp.base_r,
			"buckets": _vs(mp.buckets), "deck_z": mp.deck_z, "deck_x": mp.deck_x, "deck_y": mp.deck_y,
			"jugs": _vs(mp.jugs), "weapons": weapons, "cover": cover, "hedges": hedges,
			"pool": null if mp.pool == Vector3.INF else _v(mp.pool), "pool_r": mp.pool_r, "tramps": _vs(mp.tramps),
			"tramp_r": mp.tramp_r, "tramp_top": mp.tramp_top, "sprinklers": _vs(mp.sprinklers), "jet_len": mp.jet_len,
			"mower_lanes": mp.mower_lanes, "crate_box": _j(mp.crate_box), "dog_start": _v(mp.dog_start),
			"kill_y": mp.kill_y, "size": mp.size, "round_time": mp.round_time, "max_team": mp.max_team,
			"nav": _vs(mp.nav), "supports": sup, "spawn_points": sp, "deck_points": dk}})
	w.write_case("maps", "scripts/modes/paintball/pb_map.gd + maps/*.gd", items)


## A random mode state for the A cases: 1-8 players on a map, a few out, random loadouts.
func _rand_state(S, g: RandomNumberGenerator, k: int) -> Array:
	var id: String = MAP_IDS[k % MAP_IDS.size()]
	var m = _fresh_mode(S, id)
	var pids: Array = []
	var desc: Array = []
	var n := g.randi_range(0, 8)
	for i in n:
		var pid: int = [1, 2, 3, 4, 5, 6, 950, 951][i]
		var t := g.randi_range(0, 1) if g.randf() < 0.85 else (i % 2)
		var p = _body(m, pid, t, _qv(g, 14.0, _q(g, 0.0, 3.0)))
		if pid < 950:
			m.Net.players[pid] = {"name": "Peer%d" % pid}
		var s: Dictionary = m._fresh(pid)
		s.w = Guns.IDS[g.randi_range(0, Guns.IDS.size() - 1)]
		s.mag = g.randi_range(0, int(Guns.w(s.w).mag))
		s.res = g.randi_range(0, int(Guns.w(s.w).reserve))
		s.hp = _q(g, 0.0, 100.0)
		s.rl = _q(g, 0.0, 1.5) if g.randf() < 0.3 else 0.0
		s.crouch = g.randf() < 0.3
		s.ads = g.randf() < 0.3
		s.slide = _q(g, 0.0, 0.6) if g.randf() < 0.2 else 0.0
		s.regen = g.randf() < 0.3
		var o := g.randf() < 0.25
		if o:
			m.out[pid] = true
		if g.randf() < 0.15:
			m._out_t[pid] = _q(g, 0.0, 2.2)
		pids.append(pid)
		desc.append({"pid": pid, "team": t, "pos": _v(p.global_position), "w": s.w, "mag": s.mag, "res": s.res,
			"hp": s.hp, "rl": s.rl, "crouch": s.crouch, "ads": s.ads, "slide": s.slide, "regen": s.regen, "out": o,
			"out_t": m._out_t.get(pid, -1.0), "human": pid < 950})
	return [m, id, desc]


func _misc(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 2601
	var items: Array = []
	for k in 80:
		var st: Array = _rand_state(R, g, k)
		var m = st[0]
		var rounds: int = [1, 3, 5][g.randi_range(0, 2)]
		var rts: int = [0, 0, 60, 90, 120][g.randi_range(0, 4)]
		var lab: String = ["", "", "", "paintball", "paintball_map_park", "paintball_spread", "elev_run"][g.randi_range(0, 6)]
		m._x_set = {"rounds": rounds, "round_time": rts}
		m.Net.lab = lab
		var sd := 6100 + k
		seed(sd)
		var spawns: Array = []
		var homes: Array = []
		var bens: Array = []
		var unst: Array = []
		for d in st[2]:
			var pid: int = d.pid
			var p = m.game.players_by_peer[pid]
			var idx := g.randi_range(0, 9)
			spawns.append([idx, _v(m.spawn_point(pid, idx))])
			homes.append(_v(m.home_dir(d.team, p.global_position)))
			bens.append([m.button_enabled(pid, "bucket%d" % d.team), m.button_enabled(pid, "doom0")])
			unst.append([_v(m.unstuck_point(p)), m.unstuck_allowed(p), m._wname(p)])
		var homes_bad: Array = [_v(m.home_dir(-1, Vector3.ZERO)), _v(m.home_dir(2, Vector3.ZERO))]
		var holds: Array = []
		if not st[2].is_empty():
			var d0: Dictionary = st[2][g.randi_range(0, st[2].size() - 1)]
			var bid: String = ["bucket0", "bucket1", "led"][g.randi_range(0, 2)]
			for i in g.randi_range(1, 20):
				var dt: float = [1.0 / 60.0, 0.1, 0.0125][g.randi_range(0, 2)]
				m.on_hold(d0.pid, bid, dt)
				var s: Dictionary = m.pl[d0.pid]
				holds.append([d0.pid, bid, dt, s.res, s.rf])
		var decks: Array = [_v(m._deck_point(-1.0)), _v(m._deck_point(1.0))]
		items.append({"id": "misc#%d %s" % [k, st[1]], "in": {"map": st[1], "players": st[2], "rounds": rounds,
			"round_time_setting": rts, "lab": lab, "seed": sd}, "out": {"spawn_points": spawns, "home_dirs": homes,
			"home_bad": homes_bad, "button_enabled": bens, "unstuck": unst, "holds": holds, "decks": decks,
			"wins_needed": m.wins_needed(), "round_time": m.round_time(), "alive": [m.alive_of(0), m.alive_of(1)],
			"bucket_fills": m.bucket_fills, "spawn_data": _j(m.spawn_data(77))}})
	# round_time without a map
	var m0 = R.new()
	for lab in ["", "paintball", "paintball_map_mall"]:
		m0.Net.lab = lab
		items.append({"id": "round_time no map lab=%s" % lab, "in": {"map": "", "players": [], "rounds": 3,
			"round_time_setting": 0, "lab": lab, "seed": 0}, "out": {"round_time": m0.round_time()}})
	items.append({"id": "settings", "in": {"map": "", "players": [], "rounds": 3, "round_time_setting": 0, "lab": "",
		"seed": 0}, "out": {"settings": _j(m0.settings())}})
	w.write_case("misc", SRC, items)

	items = []
	for i in 6:
		for ph in [0.0, 0.5, 1.0, 3.14159, 6.2, -1.0]:
			items.append({"id": "jet %d %s" % [i, ph], "in": {"i": i, "phase": ph}, "out": R.jet_angle(i, ph)})
	w.write_case("jet", SRC, items)


func _hud(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 2602
	var items: Array = []
	for k in 90:
		var st: Array = _rand_state(R, g, k)
		var m = st[0]
		m.round_n = g.randi_range(0, 5)
		m.round_t = _q(g, 0.0, 130.0)
		m._pause = _q(g, -0.2, 4.0) if g.randf() < 0.5 else 0.0
		m._winner = [-1, -1, -1, 0, 1, 2][g.randi_range(0, 5)]
		m._round_winner = [-1, 0, 1][g.randi_range(0, 2)]
		m.points = [g.randi_range(0, 3), g.randi_range(0, 3)]
		m.overtime = g.randf() < 0.25
		m._ot_t = _q(g, 0.0, 25.0)
		m._x_set = {"rounds": [1, 3, 5][g.randi_range(0, 2)], "round_time": [0, 60, 90][g.randi_range(0, 2)]}
		m.active = []
		for i in g.randi_range(0, 2):
			m.active.append(m.PROBLEMS[g.randi_range(0, 5)])
		var stats := {}
		for dname in ["outs_by", "tags", "heads", "balloon_hits", "dives", "survived", "painted", "ff", "dog_victims", "dog_catchers"]:
			var d: Dictionary = m.get(dname)
			var rows: Array = []
			for dd in st[2]:
				if g.randf() < 0.5:
					var v = g.randi_range(0, 6) if g.randf() < 0.8 else float(g.randi_range(0, 6))
					d[dd.pid] = v
					rows.append([dd.pid, v])
			if g.randf() < 0.1:
				d[42] = 3   # a peer that left
				rows.append([42, 3])
			stats[dname] = rows
		# client side for prompt_for
		m._st = {}
		var sts: Array = []
		for dd in st[2]:
			if g.randf() < 0.85:
				var fl := g.randi_range(0, 63)
				var e := {"hp": g.randi_range(0, 100), "mag": g.randi_range(0, 30), "res": g.randi_range(0, 120), "fl": fl,
					"w": g.randi_range(0, 2), "rl": 0.0, "ay": 0.0}
				m._st[dd.pid] = e
				sts.append([dd.pid, e.mag, e.res, e.fl, e.w])
		m.pred_mag = [-1, -1, 0, 3, 12][g.randi_range(0, 4)]
		m._cl_t = _q(g, 0.0, 20.0)
		m._x_pad = g.randf() < 0.3
		m.Net.me = [1, 2, 3][g.randi_range(0, 2)]
		var prompts: Array = []
		for dd in st[2]:
			prompts.append(m.prompt_for(m.game.players_by_peer[dd.pid]))
		var h: Dictionary = m.hud()
		var res: String = m.results_text()
		var rs: Dictionary = m.records_stats()
		items.append({"id": "hud#%d" % k, "in": {"map": st[1], "players": st[2], "round_n": m.round_n,
			"round_t": m.round_t, "pause": m._pause, "winner": m._winner, "round_winner": m._round_winner,
			"points": m.points, "overtime": m.overtime, "ot_t": m._ot_t, "rounds": m._x_set.rounds,
			"round_time_setting": m._x_set.round_time, "active": m.active, "stats": stats, "st": sts,
			"pred_mag": m.pred_mag, "cl_t": m._cl_t, "pad": m._x_pad, "me": m.Net.me},
			"out": {"hud": _j(h), "prompts": prompts, "results": res, "awarded": m.awarded,
				"award_detail": _j(m.award_detail), "records": [rs.outs.label, rs.hits.label]}})
	w.write_case("hud", SRC, items)


func _spread(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 2603
	var items: Array = []
	for k in 300:
		var m = _fresh_mode(R, "backyard")
		var has_me := k % 17 != 0
		var p = null
		if has_me:
			p = _body(m, 1, 0, Vector3.ZERO)
			p.puppet = g.randf() < 0.5
			p.linear_velocity = Vector3(_q(g, -9, 9), _q(g, -5, 5), _q(g, -9, 9))
			if g.randf() < 0.6:
				p._snd_v = Vector3(_q(g, -9, 9), _q(g, -5, 5), _q(g, -9, 9))
		m._x_mp = k % 23 != 0
		var has_st := k % 13 != 0
		var fl := g.randi_range(0, 63)
		var wi := g.randi_range(0, 2)
		if has_st:
			m._st = {1: {"fl": fl, "w": wi}}
		m._x_lb = g.randi_range(0, 511)
		m._g = {}
		if g.randf() < 0.6:
			m._g["ads"] = _q(g, 0.0, 1.0)
		if g.randf() < 0.6:
			m._g["bloom"] = _q(g, 0.0, 2.0)
		items.append({"id": "spread#%d" % k, "in": {"me": has_me, "puppet": p.puppet if p else false,
			"vel": _v(p.linear_velocity) if p else null, "snd_v": _v(p._snd_v) if p and p._snd_v != null else null,
			"mp": m._x_mp, "st": has_st, "fl": fl, "w": wi, "buttons": m._x_lb, "g": m._g.duplicate()},
			"out": m.my_spread()})
	w.write_case("spread", SRC, items)


func _st_b(m) -> Array:
	var outs: Array = []
	for pid in m.out:
		outs.append([pid, m.out[pid]])
	return [m.round_n, m.round_t, m._pause, m._winner, m._round_winner, m.points.duplicate(), m.overtime, m._ot_t,
		m.contested, m.active.duplicate(), outs, m.head_t.duplicate(), m._round_dmg.duplicate(), m._clock,
		_pairs(m.survived), m._x_syncs, _pairs(m._x_pticks) if "_x_pticks" in m else []]


## B: whole matches through server_tick. Ops (applied before the tick they name):
##   ["elim", pid, by, head]  _eliminate(p, by, head);  ["rdmg", team, x]  _round_dmg[team] += x;
##   ["hp", pid, x]  pl[pid].hp = x;  ["join", pid, team, x, z]  a body joins;  ["head", team, t]  head_t[team] = t.
func _rounds(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 2604
	var items: Array = []
	for k in 16:
		var id: String = MAP_IDS[k % MAP_IDS.size()]
		var m = _fresh_mode(R, id)
		var sd := 8800 + k
		seed(sd)
		m._x_set = {"rounds": [1, 3, 5, 3][k % 4], "round_time": [0, 60, 0, 90][(k / 4) % 4]}
		m.problem_order = m.PROBLEMS.duplicate()
		for i in g.randi_range(0, 3):
			m.problem_order.remove_at(g.randi_range(0, m.problem_order.size() - 1))
		var solo := k % 7 == 3
		var players: Array = []
		var n := g.randi_range(2, 6) if not solo else 1
		for i in n:
			var pid := i + 1
			var t := i % 2 if not solo else 0
			_body(m, pid, t, _qv(g, 12.0, 1.3))
			players.append([pid, t])
		var dt := 0.1
		var ops: Array = []
		var ticks: Array = []
		var tick := 0
		var max_ticks := 9000
		while tick < max_ticks and not m.is_over():
			var mine: Array = []
			if m._pause <= 0.0 and m._winner < 0:
				var alive: Array = []
				for p in m.players():
					if not m.out.get(p.peer_id, false):
						alive.append(p.peer_id)
				if not alive.is_empty() and g.randf() < 0.0035:
					var pid: int = alive[g.randi_range(0, alive.size() - 1)]
					mine.append(["elim", pid, [0, 1, 2, 3][g.randi_range(0, 3)], g.randf() < 0.3])
				if g.randf() < 0.02:
					mine.append(["rdmg", g.randi_range(0, 1), _q(g, 0.0, 60.0)])
				if not alive.is_empty() and m.overtime and g.randf() < 0.05:
					mine.append(["hp", alive[g.randi_range(0, alive.size() - 1)], _q(g, 1.0, 40.0)])
				if g.randf() < 0.003:
					mine.append(["head", g.randi_range(0, 1), _q(g, 0.5, 15.0)])
			if solo and tick == 400:
				mine.append(["join", 9, 1, _q(g, -5, 5), _q(g, -5, 5)])
			for op in mine:
				_apply_b(m, op)
				ops.append([tick] + op)
			m.server_tick(dt)
			var calls := _drain(m)
			if not calls.is_empty() or not mine.is_empty() or tick % 200 == 0:
				ticks.append([tick, calls, _st_b(m)])
			tick += 1
		items.append({"id": "match#%d %s" % [k, id], "in": {"map": id, "seed": sd, "rounds": m._x_set.rounds,
			"round_time_setting": m._x_set.round_time, "problem_order": m.problem_order, "players": players, "dt": dt,
			"ops": ops}, "out": {"ticks": ticks, "end": _st_b(m), "over": m.is_over(), "n_ticks": tick}})
	w.write_case("rounds", SRC, items)


func _apply_b(m, op: Array) -> void:
	match op[0]:
		"elim":
			m._eliminate(m.game.players_by_peer[op[1]], op[2], op[3])
		"rdmg":
			m._round_dmg[op[1]] += op[2]
		"hp":
			m._ps(op[1]).hp = op[2]
		"head":
			m.head_t[op[1]] = op[2]
		"join":
			_body(m, op[1], op[2], Vector3(op[3], 1.3, op[4]))


static func _ps_out(s: Dictionary) -> Dictionary:
	var o := {}
	for k in s:
		o[k] = _j(s[k])
	return o


func _st_c(m) -> Array:
	var ps: Array = []
	for p in m.players():
		var pid: int = p.peer_id
		ps.append([pid, _ps_out(m.pl.get(pid, {})), _j(p.mods), p.button_mask, p.face_aim, m.out.get(pid, false),
			m._out_t.get(pid, -1.0), _v(p.global_position)])
	return [ps, _pairs(m.dives), m.reloads, m.bucket_fills, m.refusals, m._clock]


## C: _tick_players at 60 Hz. Each tick's inputs are in "in" (pid -> [b, mx, my]); body pokes (vel, knocked,
## position) and ops (damage, eliminate, take, heal, hold, mag) are listed with their tick.
func _players(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 2605
	var items: Array = []
	var dt := 1.0 / 60.0
	for k in 6:
		var id: String = MAP_IDS[k % MAP_IDS.size()]
		var m = _fresh_mode(P, id)
		var sd := 9900 + k
		seed(sd)
		var players: Array = []
		for i in 4:
			var pid := i + 1
			var p = _body(m, pid, i % 2, _qv(g, 10.0, 1.0))
			p.mass = [60.0, 75.0, 90.0][g.randi_range(0, 2)]
			m._fresh(pid)
			players.append([pid, i % 2, _v(p.global_position), p.mass])
			if i < 3:
				m.Net.peers[pid] = true
			if i == 2:
				m.Net.bots[pid] = true
		var inputs: Array = []
		var pokes: Array = []
		var all_ops: Array = []
		var ticks: Array = []
		var held := {}
		for tick in 360:
			m._clock += dt
			for i in 4:
				var pid := i + 1
				var p = m.game.players_by_peer[pid]
				if g.randf() < 0.08 or not held.has(pid):
					var b := 0
					for bit in [1, 2, 4, 16, 64, 128, 256]:
						if g.randf() < (0.35 if bit == 2 or bit == 16 else 0.15):
							b |= bit
					held[pid] = [b, _q(g, -1, 1), _q(g, -1, 1)]
					inputs.append([tick, pid] + held[pid])
				var hb: Array = held[pid]
				m.game.inputs[pid] = {"b": hb[0], "m": Vector2(hb[1], hb[2])}
				var poke: Array = []
				if g.randf() < 0.05:
					p.linear_velocity = Vector3(_q(g, -8, 8), _q(g, -3, 3), _q(g, -8, 8))
					poke.append(["vel", _v(p.linear_velocity)])
				if g.randf() < 0.02:
					p.knocked = _q(g, 0.0, 1.0) if g.randf() < 0.5 else 0.0
					poke.append(["knocked", p.knocked])
				if g.randf() < 0.02:
					p.global_position = _qv(g, 12.0, _q(g, 0.5, 2.0))
					poke.append(["pos", _v(p.global_position)])
				if g.randf() < 0.01:
					p.vehicle = null if p.vehicle != null else "car"
					poke.append(["vehicle", p.vehicle != null])
				if p.knocked > 0.0:
					p.knocked = maxf(0.0, p.knocked - dt)
				for pk in poke:
					pokes.append([tick, pid] + pk)
			var ops: Array = []
			if g.randf() < 0.04:
				var q := g.randi_range(1, 4)
				var by: int = [0, 1, 2, 3, 4][g.randi_range(0, 4)]
				ops.append(["dmg", q, by, _q(g, 5.0, 45.0), _v(_qv(g, 1.0)), g.randf() < 0.3, Guns.IDS[g.randi_range(0, 2)]])
			if g.randf() < 0.005:
				ops.append(["elim", g.randi_range(1, 4), g.randi_range(0, 4), g.randf() < 0.5])
			if g.randf() < 0.01:
				ops.append(["take", g.randi_range(1, 4), ["jug", "slugger", "splatter", "marker", "nope"][g.randi_range(0, 4)]])
			if g.randf() < 0.01:
				ops.append(["heal", g.randi_range(1, 4), _q(g, 1.0, 40.0), g.randf() < 0.5])
			if g.randf() < 0.03:
				ops.append(["hold", g.randi_range(1, 4), ["bucket0", "bucket1"][g.randi_range(0, 1)]])
			if g.randf() < 0.02:
				ops.append(["mag", g.randi_range(1, 4), g.randi_range(0, 3)])
			if g.randf() < 0.004:
				m.overtime = not m.overtime
				ops.append(["ot", m.overtime])
			var opres: Array = []
			for op in ops:
				opres.append(_apply_c(m, op, dt))
			m._tick_players(dt)
			for op in ops:
				all_ops.append([tick] + op)
			var calls := _drain(m)
			if not calls.is_empty() or not ops.is_empty():
				ticks.append([tick, calls, opres] + ([_st_c(m)] if tick % 60 == 0 or not ops.is_empty() else []))
			elif tick % 60 == 0:
				ticks.append([tick, [], [], _st_c(m)])
		items.append({"id": "players#%d %s" % [k, id], "in": {"map": id, "seed": sd, "players": players, "dt": dt,
			"ticks": 360, "inputs": inputs, "pokes": pokes, "ops": all_ops}, "out": {"ticks": ticks}})
	w.write_case("players", SRC, items)


func _apply_c(m, op: Array, dt: float):
	var p = m.game.players_by_peer.get(op[1]) if op.size() > 1 else null
	match op[0]:
		"dmg":
			var by = m.game.players_by_peer.get(op[2])
			var d: Array = op[4]
			m._damage(p, by, op[3], Vector3(d[0], d[1], d[2]), op[5], Guns.w(op[6]))
		"elim":
			m._eliminate(p, op[2], op[3])
		"take":
			return m._take(p, op[2])
		"heal":
			m._heal(p, op[2], op[3])
		"hold":
			m.on_hold(op[1], op[2], dt)
		"mag":
			m._ps(op[1]).mag = op[2]
	return null


func _st_q(m) -> Array:
	var bolts: Array = []
	for b in m._bolts:
		bolts.append([b[0].eid, _v(b[1]), b[2], b[3]])
	var crates: Array = []
	for c in m._crates:
		crates.append([c.eid, c.get_meta("crate"), m._x_valid(c)])
	var ps: Array = []
	for p in m.players():
		var s: Dictionary = m._ps(p.peer_id)
		ps.append([p.peer_id, s.hp, s.w, s.mag, s.res, m._soak.get(p.peer_id, -1.0), m._bolt_hit.get(p.peer_id, -99.0)])
	return [m._sprk_on, m._sprk_t, m._sprk_phase, m._bolt_t, bolts, m._bolt_last, m._crate_t, crates, m.head_t.duplicate(),
		m.big_heads, m.active.duplicate(), _j(m.wind), m._wind_t, ps, _pairs(m._x_ticks)]


## Problems: each session begins one or two problems and ticks them at 60 Hz; players and loose props walk around
## (positions given per tick), some players are out. Global rand seeded per session.
func _problems(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 2606
	var items: Array = []
	var dt := 1.0 / 60.0
	var kinds := [["sprinklers"], ["storm"], ["supply"], ["storm", "supply"], ["sprinklers", "storm"], ["dog"], ["blower"],
		["mower"], ["supply"], ["storm"], ["sprinklers"], ["supply", "sprinklers"]]
	for k in kinds.size():
		var id: String = MAP_IDS[k % MAP_IDS.size()]
		var m = _fresh_mode(Q, id)
		var sd := 7700 + k
		seed(sd)
		var players: Array = []
		for i in 5:
			var pid := i + 1
			var p = _body(m, pid, i % 2, _qv(g, 8.0, 1.0))
			m._fresh(pid)
			if g.randf() < 0.2:
				m.out[pid] = true
			players.append([pid, i % 2, _v(p.global_position), m.out.get(pid, false)])
		var props: Array = []
		for i in 3:
			var e = m.game.spawn("prop", _qv(g, 8.0, 0.4), {"mass": [5.0, 30.0, 80.0][i], "frozen": i == 2})
			props.append([e.eid, _v(e.global_position), e.mass, e.freeze])
		m.game._x_log.clear()
		var ticks: Array = []
		var moves: Array = []
		var pr0: Array = kinds[k]
		m.active = []
		for pr in pr0:
			m.active.append(pr)
			m._begin_problem(pr)
		ticks.append([-1, _drain(m), _st_q(m)])
		for tick in 900:
			m._clock += dt
			m.round_t += dt
			var mv: Array = []
			for pid in [1, 2, 3, 4, 5]:
				var p = m.game.players_by_peer[pid]
				if g.randf() < 0.1:
					p.global_position = _qv(g, 8.0, 1.0)
					mv.append([tick, pid, _v(p.global_position)])
				elif not m._crates.is_empty() and g.randf() < 0.02:
					var c = m._crates[g.randi_range(0, m._crates.size() - 1)]
					p.global_position = c.global_position + Vector3(_q(g, -1, 1), 0.5, _q(g, -1, 1))
					mv.append([tick, pid, _v(p.global_position)])
			moves.append_array(mv)
			# crates parachute down 0.2 m a tick to y 0.4 (no physics here; the C# test does the same)
			for c in m._crates:
				if c.global_position.y > 0.4:
					c.global_position.y = maxf(0.4, c.global_position.y - 0.2)
			for pr in m.active.duplicate():
				m._tick_problem(pr, dt)
			var calls := _drain(m)
			if not calls.is_empty() or tick % 60 == 0:
				ticks.append([tick, calls, _st_q(m)])
		m._stop_problems()
		ticks.append([900, _drain(m), _st_q(m)])
		items.append({"id": "problems#%d %s %s" % [k, id, ",".join(PackedStringArray(pr0))], "in": {"map": id, "seed": sd,
			"problems": pr0, "players": players, "props": props, "dt": dt, "ticks": 900, "crate_fall": 0.2, "moves": moves}, "out": {"ticks": ticks}})
	w.write_case("problems", SRC, items)
