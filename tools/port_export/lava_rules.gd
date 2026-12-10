extends RefCounted
## Golden cases: THE FLOOR IS LAVA match rules, games/floor_is_lava/game.gd (card P4-FIL-02; C#: port/core/FloorIsLava/
## LavaRules*.cs + LavaFurniture.cs, tests: port/tests/FloorIsLava/LavaRules*Tests.cs, LavaFurnitureTests.cs, LavaPaceTests.cs).
##   schedule   the lava machine's pure parts: lava_rate (y, below, speed, surge_k of 5 towers), surge_of, deadline,
##              next_open, surge_for, _tier, round_spawn, floor_of                                              (FIL-09)
##   furniture  _spawn_floor per tower x floor x head-count tier (which piece where, _furn_blocked), top_of_piece /
##              perches on turned pieces, _float_tick / _sink_tick / _burn_tick on seeded piece states (the forces
##              in order), lava_amb_db                                                                        (FIL-12)
##   sessions   20 seeded rounds (seed 0 + 4 generated towers, 2..8 players): setup_round, then per 1/60 s tick
##              round_tick (lava machine, lurk, touch, floors, bounds, the end), _parkour_sfx, _pieces_tick, with
##              scripted players (every 1 s: where they stand, on what, climbing / air / mantles) and scripted
##              slaps, falls and splats; lurkers drive with _lurker_bot. Every engine call in order (tick-stamped),
##              a snapshot every 120 ticks (with that tick's forces), the round's end (winners, results, awards,
##              hud lines, voice_fx, unstuck)                                                                (FIL-09/10/11)
## Engine calls (one JSON array each, "calls"): ["sfx", kind, pos, vol, pitch] ["fx", kind, pos, s] ["say", text, big]
##   ["despawn", eid] ["spawn", eid, name, pos, yaw | null, vel] ["respawn", pid, pos] ["pk_off", pid] ["release", pid]
##   ["imp", pid, v] ["shatter", eid] ["torque", eid, v] ["state"] (_send_state) ["lids", lk] (_apply_lids)
##   ["en_open", f] (enemies.floor_opened) ["end", winners]; forces (snapshot ticks only): ["force", eid, f, r]
##   ["cforce", eid, f].
## Fakes: players (FakeP: pos, vel, ground, climbing, air time, mantles, layers, metas), pieces (FakeE: transform, vel,
## damp, health, state; despawn / shatter = dead), the layout from tools/port_export/lava_build.gd's builders (dedicated).
## Global randf/randi (game.gd _float_tick's push, on_player_fell's spawn slot) are seeded per session: seed(1000 + i).

const Cut = preload("res://tools/port_export/_cut.gd")
const LB = preload("res://tools/port_export/lava_build.gd")
const FilLoad = preload("res://tools/port_export/_fil_load.gd")
const PATH := "res://games/floor_is_lava/game.gd"
const SRC := "games/floor_is_lava/game.gd"
const DT := 1.0 / 60.0

const CONSTS := ["LAVA0", "GRACE", "START_RISE", "CREEP_ZONE", "CREEP", "FAST", "ROOF_RISE", "LAVA_TOP", "ROUND_SECS",
	"TOUCH_T", "IMMUNE", "RAMP", "SINK_K", "CURRENT", "FURN_LAYER", "LURK_LAYER", "LURK_DEPTH", "LURK_SPEED", "DRAG_F",
	"DRAG_T", "DRAG_CD", "SPLASH_CD", "SWAP_WINDOW", "SQUEEZE", "BENCH", "KINDS", "RAFT_LOOK", "RAFT_MODEL", "FURN"]
const VARS := ["lava_y", "speed", "_clock", "lk", "_pause", "_furn_done", "pieces", "fire", "toast", "_touch", "_immune",
	"_fell_now", "_fell_y", "_said", "last_shove", "my_bots", "last_hit", "swap_used", "_drag", "_splash_cd", "_lprev_b",
	"_last_perch", "swaps", "lurker_toasts", "splashes", "splash_hits", "best", "best_t", "rec_hi", "rec_roof", "firsts",
	"_first_on", "_bt", "_send_t", "hotfoots", "first_in", "pushed_in", "_round_len", "_toasts_total", "_wall_bad", "_open_t",
	"_peak_pieces", "_arr", "_toast_on", "_rising", "_pk_snd", "_lab", "_lab_safe", "_cl", "_bot_plan"]
const FUNCS := ["_headcount", "_tier", "round_spawn", "_shot_floor", "_match_decided", "respawn", "setup_round",
	"_reset_player", "_spawn_floor", "_furn_blocked", "_clear_pieces", "_spawn_piece", "lava_rate", "surge_of", "deadline",
	"next_open", "_lava_tick", "_surge", "_open", "round_tick", "_last_in", "_floor_tick", "_parkour_sfx", "_pieces_tick",
	"_float_tick", "_sink_tick", "_burn_tick", "_piece_of", "top_of_piece", "perches", "alive_ids", "_touch_tick",
	"_dbg_touch", "_hotfoot", "_toast", "_to_bench", "_to_lurker", "_unlurk", "_cd_scale", "_lurk_tick", "_drag_target",
	"_drag_piece", "lurker_splash", "on_splat", "_last_perch_tick", "_try_swap", "_dry_spot_near", "_lurker_bot", "_hash01",
	"_bounds_tick", "timeout_winners", "on_player_fell", "on_slap", "voice_fx", "round_lines", "prompt_for", "results_rank",
	"results_unit", "records_stats", "extra_results", "clip_skip", "tower_name", "unstuck_point", "unstuck_allowed", "lava_amb_db"]
const MODE_FUNCS := ["pname_of", "players", "furniture", "award", "note", "top_of"]

const SHIMS := """
class FakeBody:
	var name := "floor"


class FakeP:
	var peer_id := 0
	var pname := ""
	var global_transform := Transform3D()
	var linear_velocity := Vector3.ZERO
	var angular_velocity := Vector3.ZERO
	var last_v := Vector3.ZERO
	var eliminated := false
	var gravity_scale := 1.0
	var parkour := true
	var collision_layer := 1
	var collision_mask := 3
	var grab_target = null
	var grab_lock := false
	var slap_cd := 0.0
	var aim_flat := Vector3(0, 0, -1)
	var mass := 1.0
	var knocked := 0.0
	var _air_t := 0.0
	var _mantle := {}
	var climbing = null
	var pk_stats := {"mantles": 0}
	var vehicle = null
	var ground = null
	var log: Array = []
	var global_position: Vector3:
		get:
			return global_transform.origin
		set(v):
			global_transform.origin = v
	func _ground():
		return ground
	func _parkour_off() -> void:
		log.append(["pk_off", peer_id])
	func _release() -> void:
		log.append(["release", peer_id])
	func reset_physics_interpolation() -> void:
		pass
	func apply_central_impulse(v: Vector3) -> void:
		log.append(["imp", peer_id, v])


class FakeE:
	var eid := 0
	var dead := false
	var global_transform := Transform3D()
	var linear_velocity := Vector3.ZERO
	var angular_velocity := Vector3.ZERO
	var last_v := Vector3.ZERO
	var mass := 1.0
	var health := 1.0
	var state := 0
	var collision_layer := 1
	var freeze_mode := 0
	var freeze := false
	var can_sleep := true
	var linear_damp := 0.0
	var angular_damp := 0.0
	var log: Array = []
	var g = null   # (the FakeGame: forces are logged on snapshot ticks only)
	var global_position: Vector3:
		get:
			return global_transform.origin
		set(v):
			global_transform.origin = v
	var global_basis: Basis:
		get:
			return global_transform.basis
	func apply_force(f: Vector3, r: Vector3) -> void:
		if g == null or g.snap:
			log.append(["force", eid, f, r])
	func apply_central_force(f: Vector3) -> void:
		if g == null or g.snap:
			log.append(["cforce", eid, f])
	func apply_torque_impulse(v: Vector3) -> void:
		log.append(["torque", eid, v])
	func _shatter() -> void:
		dead = true
		log.append(["shatter", eid])


class FakeGame:
	var players_by_peer := {}
	var inputs := {}
	var next_eid := 5000
	var made: Array = []
	var log: Array = []
	var _shot_cam: Array = []
	var is_server := true
	var snap := true
	func sfx(kind: String, pos: Vector3, vol := 1.0, pitch := 1.0) -> void:
		log.append(["sfx", kind, pos, vol, pitch])
	func fx(kind: String, pos: Vector3, s := 1.0) -> void:
		log.append(["fx", kind, pos, s])
	func announce(text: String, big := false) -> void:
		log.append(["say", text, big])
	func despawn(eid: int) -> void:
		log.append(["despawn", eid])
		for o in made:
			if o.eid == eid:
				o.dead = true
	func spawn(_kind: String, at, d: Dictionary):
		var o = FakeE.new()
		o.g = self
		o.eid = next_eid
		next_eid += 1
		var yaw = null
		if at is Transform3D:
			o.global_transform = at
			yaw = (at as Transform3D).basis.get_euler().y
		else:
			o.global_position = at
		o.mass = float(d.get("mass", 1.0))
		o.linear_velocity = d.get("vel", Vector3.ZERO)
		o.last_v = o.linear_velocity
		made.append(o)
		log.append(["spawn", o.eid, str(d.get("name", "")), o.global_position, yaw, o.linear_velocity])
		return o


class FakeEnemies:
	var log: Array = []
	func tick(_dt: float) -> void:
		pass
	func floor_opened(f: int) -> void:
		log.append(["en_open", f])


class PkLab:
	static func wants(_lab: String) -> bool:
		return false


class EnLab:
	static func wants(_lab: String) -> bool:
		return false


class LevelSeed:
	static func label(s: int, what: String) -> String:
		return "Classic tower" if s == 0 else "%s %d" % [what, s]


var round_time := 0.0
var phase := "play"
var round_n := 1
var title := ""
var lab_m := {}
var awarded: Array = []
var award_detail := {}
var enemies = FakeEnemies.new()
var _x_ended = null


func _x_setup_game() -> void:
	game = FakeGame.new()
	lk = []
	for k in NF:
		lk.append(0)


static var _x_cache := {}


## procgen.gd generate(s), once per seed (the sessions build the same 5 towers again and again).
func _x_gen(s: int) -> Dictionary:
	if not _x_cache.has(s):
		_x_cache[s] = Procgen.new(HOLES).generate(s)
	return (_x_cache[s] as Dictionary).duplicate(true)


func is_bot_id(_pid: int) -> bool:
	return false


func _mode_respawn(p, where = null) -> void:
	var pos: Vector3 = where
	p.global_transform = Transform3D(Basis(), pos)
	p.linear_velocity = Vector3.ZERO
	p.angular_velocity = Vector3.ZERO
	p.last_v = Vector3.ZERO
	game.log.append(["respawn", p.peer_id, pos])


func end_round(winners: Array) -> void:
	game.log.append(["end", winners.duplicate()])
	_x_ended = winners.duplicate()
	phase = "post"


func _send_state() -> void:
	_send_t = 0.1
	game.log.append(["state"])


func _apply_lids() -> void:
	game.log.append(["lids", lk.duplicate()])


func _spawn_my_bots(_n: int) -> void:
	pass


func _lab_float_setup() -> void:
	pass


func _lab_pace() -> void:
	pass


func _lab_decoys() -> void:
	pass


func _lab_routes_setup() -> void:
	pass


func _en_lab():
	return null


func _pk_lab():
	return null


func _lab_float_tick() -> void:
	pass


func _lab_moves_tick(_dt: float) -> void:
	pass


func _lab_climbshot_tick(_dt: float) -> void:
	pass


func _lab_feel_tick(_dt: float) -> void:
	pass


func _lab_jnet_tick(_dt: float) -> void:
	pass


func _lab_routes_tick(_dt: float) -> void:
	pass


func _lab_unstuck() -> void:
	pass


func _lab_seed_tick(_dt: float) -> void:
	pass


func _lab_cam_tick() -> void:
	pass


func _lab_sfx_tick(_dt: float) -> void:
	pass


func _lab_touch_tick(_dt: float) -> void:
	pass


func _x_super_voice(_pid: int) -> String:
	return ""


func _x_super_unstuck(p) -> Vector3:
	return p.global_position
"""

var S = null
var P = null
## tools/port_export/lava_bots.gd builds on this composite: more of game.gd and more shims.
var extra := {"consts": [], "vars": [], "funcs": [], "shims": "", "who": "lava_rules"}


func _build() -> bool:
	var L = FilLoad.new()
	P = L.load_procgen()
	if P == null or L.err != "":
		printerr("port_export lava_rules: %s: fix tools/port_export/_fil_load.gd" % L.err)
		return false
	var f := FileAccess.open(FilLoad.DIR.path_join("procgen.gd"), FileAccess.WRITE)
	f.store_string(P.source_code)
	f.close()
	P = load(FilLoad.DIR.path_join("procgen.gd"))
	var c = Cut.new()
	var builders := c.cut(PATH, {"consts": LB.CONSTS, "vars": LB.VARS, "funcs": LB.FUNCS, "swaps": {
		"_climb_vol": [["func _climb_vol(c: Vector3, size: Vector3, n: Vector3, top: float) -> void:\n",
			"func _climb_vol(c: Vector3, size: Vector3, n: Vector3, top: float) -> void:\n\t_x_op([\"climb\", c, size, n, top])\n"]],
		"_lids": [["\t\tvar sb := StaticBody3D.new()", "\t\t_x_op([\"lid\", k, c, w, d])\n\t\tvar sb := StaticBody3D.new()"]],
		"_build_layout": [["Procgen.new(HOLES).generate(s)", "_x_gen(s)"]]}})
	var rules := c.cut(PATH, {"consts": CONSTS + extra.consts, "vars": VARS + extra.vars, "funcs": FUNCS + extra.funcs, "swaps": {
		"respawn": [["super(p, where)", "_mode_respawn(p, where)"]],
		"setup_round": [["enemies.reset(EnLab.level_for(Net.lab, setting(\"enemies\")))", "pass   # (enemies.reset: the critters, FIL-19)"]],
		"voice_fx": [["return super(pid)", "return _x_super_voice(pid)"]],
		"unstuck_point": [["return super(p)", "return _x_super_unstuck(p)"]]}})
	var mode := c.cut("res://scripts/modes/mode.gd", {"consts": LB.MODE_CONSTS, "funcs": MODE_FUNCS, "swaps": {
		"furniture": [[") -> Node3D:", "):"]]}})
	var pl := c.need(Cut.decl(FileAccess.get_file_as_string("res://scripts/entities/player.gd"), "const", "CLIMB_LAYER"), "player.gd CLIMB_LAYER")
	var shims: String = LB.SHIMS.replace("var game = null\n", "var game = null   # (a FakeGame: _x_setup_game)\n")
	shims = c.swap(shims, "\tvar lab := \"\"\n", "\tvar lab := \"\"\n\tvar players := {}\n", "lava_build.gd SHIMS")
	shims = c.swap(shims, "func _apply_lids() -> void:   # (a client's lids; never reached: game is null)\n\tpass\n", "", "lava_build.gd SHIMS")
	var player := "class PlayerScript:\n\t" + pl + "\n\tconst STEP_MAX: float = preload(\"res://scripts/feel/climb.gd\").T.step_max"
	S = c.build(extra.who, ["extends Node3D", shims, player, SHIMS, extra.shims, mode, builders, rules])
	return S != null


static func j(v):
	return LB.j(v)


func _towers() -> Array:
	var g := RandomNumberGenerator.new()
	g.seed = 2609
	var seeds: Array = [1, 2, 3, 7, 42, 77, 1234, 99991, -5, 2147483648]
	for k in 10:
		seeds.append(g.randi_range(1, 999999))
	return [0, seeds[0], seeds[4], seeds[10], seeds[12]]


## A mode with tower s built (dedicated: colliders and records only) and a fake game.
func _mk(s: int):
	var m = S.new()
	m._x_setup(P, true)
	m._x_reset()
	m._x_setup_game()
	m._build_layout(s)
	m._x_ops.clear()
	return m


## Break the fakes' reference cycles (piece -> game -> pieces), then free the mode.
func _dispose(m) -> void:
	for e in m.game.made:
		e.g = null
	m.game.made.clear()
	m.game.players_by_peer.clear()
	m.game.inputs.clear()
	m.pieces.clear()
	m.free()


func _drain(m) -> Array:
	var out: Array = []
	out.append_array(m.game.log)
	m.game.log.clear()
	out.append_array(m.enemies.log)
	m.enemies.log.clear()
	for p in m.game.players_by_peer.values():
		out.append_array(p.log)
		p.log.clear()
	for e in m.game.made:
		out.append_array(e.log)
		e.log.clear()
	return out


func run(w) -> void:
	if not _build():
		return
	var towers := _towers()
	_schedule(w, towers)
	_furniture(w, towers)
	_sessions(w, towers)


# ------------------------------------------------------------------ schedule (FIL-09)

func _schedule(w, towers: Array) -> void:
	var items: Array = []
	for s in towers:
		var m = _mk(s)
		var rates: Array = []
		for sp in [1.0, 1.04, 1.12]:
			m.speed = sp
			var y := -2.0
			while y < 75.0:
				rates.append([sp, y, m.lava_rate(y, true), m.lava_rate(y, false), m.next_open(y), m.floor_of(y)])
				y += 0.37
		var per: Array = []
		for k in range(-1, 9):
			per.append([k, m.surge_of(k), m.deadline(clampi(k, 0, 6), 3.3), m.deadline(clampi(k, 0, 6), 6.9)])
		items.append({"id": "rates s=%d" % s, "in": {"s": s}, "out": {"surge_k": j(m.surge_k), "rates": rates, "per": per}})
		_dispose(m)
	var g := RandomNumberGenerator.new()
	g.seed = 4201
	var sf: Array = []
	for i in 60:
		var t := snappedf(g.randf_range(2.0, 40.0), 0.01)
		var h := snappedf(g.randf_range(1.0, 9.0), 0.01)
		var pause: float = [5.0, 9.0, 0.0][i % 3]
		sf.append([t, h, pause, S.surge_for(t, h, pause)])
	var m = _mk(0)
	var tiers: Array = []
	for n in 18:
		tiers.append([n, m._tier(n)])
	var spawns: Array = []
	for i in 20:
		spawns.append([i, j(m.round_spawn(1, i))])
	_dispose(m)
	items.append({"id": "pure", "in": {}, "out": {"surge_for": sf, "tier": tiers, "round_spawn": spawns}})
	w.write_case("schedule", SRC, items)


# ------------------------------------------------------------------ furniture (FIL-12)

func _add_players(m, n: int) -> void:
	for i in n:
		var p = S.FakeP.new()
		p.peer_id = i + 2
		p.pname = "P%d" % (i + 2)
		p.set_meta("is_player", true)
		p.global_position = m.round_spawn(p.peer_id, i)
		m.game.players_by_peer[p.peer_id] = p


func _piece_out(m, pc: Dictionary) -> Array:
	var e = pc.e
	return [e.eid, pc.k, pc.wet, pc.b, pc.tipped, pc.wet_t, pc.get("pushed", false), e.global_position, e.linear_damp,
		e.angular_damp, e.health, e.state, e.dead]


func _furniture(w, towers: Array) -> void:
	var items: Array = []
	for s in towers:
		for tier_n in [1, 5, 9, 13]:
			var m = _mk(s)
			_add_players(m, tier_n)
			var flo: Array = []
			for k in 8:
				m._spawn_floor(k)
				var bl: Array = []
				for L in m.FURN[int(m.order[k])] if k < 7 else []:
					bl.append(m._furn_blocked(k, L))
				flo.append({"k": k, "blocked": bl, "calls": j(_drain(m))})
			var pcs: Array = []
			for pc in m.pieces:
				pcs.append(j(_piece_out(m, pc)) + [pc.lift, pc.sink, pc.burn, pc.f, j(pc.s)])
			items.append({"id": "spawn s=%d n=%d" % [s, tier_n], "in": {"s": s, "n": tier_n}, "out": {"floors": flo, "pieces": pcs, "peak": m._peak_pieces}})
			_dispose(m)
	# the float / sink / burn maths on seeded piece states (tower 0, every KINDS kind, turned and moving)
	var g := RandomNumberGenerator.new()
	g.seed = 4202
	var m = _mk(0)
	_add_players(m, 3)
	var kinds: Array = m.KINDS.keys()
	for i in 120:
		var kind: String = kinds[i % kinds.size()]
		m.pieces.clear()
		m._clock = snappedf(g.randf_range(0.0, 40.0), 0.01)
		var k := g.randi_range(0, 6)
		var pc: Dictionary = m._spawn_piece(kind, Vector3(snappedf(g.randf_range(-10, 10), 0.01), m._B(k), snappedf(g.randf_range(-6, 6), 0.01)), snappedf(g.randf_range(-180, 180), 1.0), k)
		var e = pc.e
		var basis := Basis.from_euler(Vector3(snappedf(g.randf_range(-1.2, 1.2), 0.01), snappedf(g.randf_range(-3, 3), 0.01), snappedf(g.randf_range(-1.2, 1.2), 0.01)))
		e.global_transform = Transform3D(basis, e.global_position)
		e.linear_velocity = Vector3(snappedf(g.randf_range(-2, 2), 0.01), snappedf(g.randf_range(-2, 2), 0.01), snappedf(g.randf_range(-2, 2), 0.01))
		e.angular_velocity = Vector3(snappedf(g.randf_range(-2, 2), 0.01), snappedf(g.randf_range(-2, 2), 0.01), snappedf(g.randf_range(-2, 2), 0.01))
		pc.wet = g.randf() < 0.5
		pc.b = snappedf(g.randf_range(0.0, 1.0), 0.01) if g.randf() < 0.5 else 0.0
		m.lava_y = e.global_position.y + snappedf(g.randf_range(-1.5, 1.5), 0.01)
		_drain(m)
		var st0: Array = j(_piece_out(m, pc))
		var tr: Array = [j(e.global_transform.basis.x), j(e.global_transform.basis.y), j(e.global_transform.basis.z)]
		var top: float = m.top_of_piece(pc)
		var per: Array = []
		for q in m.perches():
			if q.pc != null:
				per.append([j(q.p), q.r])
		seed(7000 + i)
		var dt := 0.05 if i % 4 == 0 else DT
		if pc.sink:
			m._sink_tick(pc, dt)
		else:
			m._float_tick(pc, dt)
		if pc.burn > 0.0:
			m._burn_tick(pc, dt)
		items.append({"id": "piece %d %s" % [i, kind], "in": {"kind": kind, "k": k, "start": st0, "basis": tr, "lin": j(e.linear_velocity),
				"ang": j(e.angular_velocity), "lava_y": m.lava_y, "clock": m._clock, "dt": dt, "rseed": 7000 + i},
			"out": {"top": top, "perches": per, "after": j(_piece_out(m, pc)), "calls": j(_drain(m))}})
	var amb: Array = []
	for i in 60:
		var d := -3.0 + i * 0.25
		amb.append([d, S.lava_amb_db(d)])
	items.append({"id": "amb", "in": {}, "out": {"amb": amb}})
	_dispose(m)
	w.write_case("furniture", SRC, items)


# ------------------------------------------------------------------ sessions (FIL-09/10/11)

func _sessions(w, towers: Array) -> void:
	var items: Array = []
	for si in 20:
		var s: int = towers[si % towers.size()]
		var n: int = 2 + si % 7
		items.append(_session(si, s, n))
	w.write_case("sessions", SRC, items)


func _ground_tag(m, p):
	var gr = p.ground
	if gr == null:
		return "n"
	if gr is FakeBodyRef:
		return "s"
	return ["pc", m.pieces.find(m._piece_of(gr))]


class FakeBodyRef:
	pass


func _session(si: int, s: int, n: int) -> Dictionary:
	var m = _mk(s)
	_add_players(m, n)
	var ground := FakeBodyRef.new()
	var g := RandomNumberGenerator.new()
	g.seed = 9100 + si
	var skill: Dictionary = {}
	for pid in m.game.players_by_peer:
		var p = m.game.players_by_peer[pid]
		p.ground = ground
		skill[pid] = snappedf(g.randf_range(0.3, 0.95), 0.01)
	m.phase = "play"
	m.round_n = 1
	seed(1000 + si)
	m.setup_round(1)
	var calls: Array = [[0, j(_drain(m))]]
	var events: Array = []
	var snaps: Array = []
	var ticks := 60 * (80 + 10 * (si % 4))
	var blobs: Array = []
	for t in range(1, ticks + 1):
		var snap := t % 120 == 0
		m.game.snap = snap
		if t % 60 == 1:
			_decide(m, g, t, skill, ground, events, blobs)
		for pid in m.game.players_by_peer:
			var p = m.game.players_by_peer[pid]
			if m.toast.has(pid):
				m.game.inputs[pid] = m._lurker_bot(p, pid, m._clock)
				p.global_position += p.linear_velocity * DT
		if m.phase == "play":
			m.round_tick(DT)
		m._parkour_sfx(DT)
		if m.phase == "post":
			m._lurk_tick(DT)
		m._pieces_tick(DT)
		var c := _drain(m)
		if not c.is_empty():
			calls.append([t, j(c)])
		if snap or m.phase != "play":
			snaps.append(_snap(m, t))
		if m.phase != "play":
			break
	var winners = m._x_ended
	if winners == null:
		winners = m.timeout_winners()
	var end := {"winners": j(winners), "round_len": m._round_len, "clock": m._clock, "rank": _pairs(m.results_rank()),
		"unit": m.results_unit(), "lines": m.round_lines(), "records": [_pairs(m.rec_hi), _pairs(m.rec_roof)],
		"firsts": _pairs(m.firsts), "hotfoots": _pairs(m.hotfoots), "first_in": _pairs(m.first_in), "pushed_in": _pairs(m.pushed_in),
		"swaps": _pairs(m.swaps), "lurker_toasts": _pairs(m.lurker_toasts), "splashes": _pairs(m.splashes),
		"splash_hits": _pairs(m.splash_hits), "arr": _pairs(m._arr), "toast_on": _pairs(m._toast_on), "open_t": _pairs(m._open_t),
		"toasts_total": m._toasts_total, "wall_bad": m._wall_bad, "peak": m._peak_pieces}
	var per: Array = []
	for pid in m.game.players_by_peer:
		var p = m.game.players_by_peer[pid]
		for ph in ["play", "post"]:
			m.phase = ph
			per.append([pid, ph, m.voice_fx(pid), m.clip_skip(pid), j(m.unstuck_point(p)), m.unstuck_allowed(p)])
	m.phase = "play"
	end["per"] = per
	end["lines_play"] = m.round_lines()
	var lines: Array = m.extra_results()
	end["extra"] = lines
	end["awarded"] = m.awarded.duplicate()
	_dispose(m)
	return {"id": "session %d s=%d n=%d" % [si, s, n], "in": {"s": s, "n": n, "skill": _pairs(skill), "rseed": 1000 + si,
		"ticks": ticks, "events": events}, "out": {"calls": calls, "snaps": snaps, "end": end}}


static func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, j(d[k])])
	return out


func _snap(m, t: int) -> Dictionary:
	var pcs: Array = []
	for pc in m.pieces:
		pcs.append(j(_piece_out(m, pc)))
	var pls: Array = []
	for pid in m.game.players_by_peer:
		var p = m.game.players_by_peer[pid]
		pls.append([pid, j(p.global_position), j(p.linear_velocity), p.eliminated, p.parkour, p.collision_layer, p.gravity_scale, p.grab_lock])
	return {"t": t, "clock": m._clock, "lava_y": m.lava_y, "lk": m.lk.duplicate(), "pause": m._pause, "rising": m._rising,
		"fire": m.fire.keys(), "toast": m.toast.keys(), "touch": _pairs(m._touch), "immune": _pairs(m._immune), "best": _pairs(m.best),
		"last_perch": _pairs(m._last_perch), "drag": _pairs(m._drag), "splash_cd": _pairs(m._splash_cd), "pieces": pcs, "players": pls}


## Every 1 s: where each dry player stands (they climb when their floor's hatches are open, get onto a perch when the
## lava comes, or dawdle), on what, and how they move; now and then a slap, a fall or a lurker's splat landing.
func _decide(m, g: RandomNumberGenerator, t: int, skill: Dictionary, ground, events: Array, blobs: Array) -> void:
	for pid in m.game.players_by_peer:
		var p = m.game.players_by_peer[pid]
		if m.toast.has(pid):
			continue
		var feet: float = p.global_position.y - 0.85
		var f: int = m.floor_of(feet)
		var sk: float = skill[pid]
		var ev := {"t": t, "pid": pid}
		var to = null
		if f < 7 and m.lk[f] == 1 and g.randf() < sk:
			var opts: Array = []
			for fx in m.fixtures:
				if int(fx.k) == f + 1 and (fx.p as Vector3).y < m._B(f + 1) + 3.0:
					opts.append(fx.p)
			to = opts[g.randi_range(0, opts.size() - 1)] if not opts.is_empty() else Vector3(0, m._B(f + 1), 0)
		elif m.lava_y > feet - 0.8 and g.randf() < sk:
			var opts: Array = []
			for fx in m.fixtures:
				if int(fx.k) == f and (fx.p as Vector3).y > m.lava_y + 0.3:
					opts.append(fx.p)
			if not opts.is_empty():
				to = opts[g.randi_range(0, opts.size() - 1)]
		if to != null:
			p.global_position = (to as Vector3) + Vector3(0, 0.85, 0)
			ev["pos"] = j(p.global_position)
		var r := g.randf()
		var wetpc: Array = []
		for pc in m.pieces:
			if pc.wet and not pc.e.dead and int(pc.f) == f:
				wetpc.append(pc)
		if r < 0.1 and not wetpc.is_empty():
			var pc: Dictionary = wetpc[g.randi_range(0, wetpc.size() - 1)]
			p.ground = pc.e
			p.global_position = Vector3(pc.e.global_position.x, m.top_of_piece(pc) + 0.85, pc.e.global_position.z)
			ev["pos"] = j(p.global_position)
		elif r < 0.25:
			p.ground = null
		else:
			p.ground = ground
		ev["ground"] = _ground_tag(m, p)
		p.climbing = ground if g.randf() < 0.15 else null
		p._air_t = 0.3 if p.ground == null else 0.0
		p.linear_velocity = Vector3(snappedf(g.randf_range(-1.5, 1.5), 0.01), -6.0 if g.randf() < 0.3 else 0.0, snappedf(g.randf_range(-1.5, 1.5), 0.01))
		if g.randf() < 0.2:
			p.pk_stats.mantles = int(p.pk_stats.mantles) + 1
		ev["climb"] = p.climbing != null
		ev["air"] = p._air_t
		ev["vel"] = j(p.linear_velocity)
		ev["mantles"] = int(p.pk_stats.mantles)
		events.append(ev)
	var pids: Array = m.game.players_by_peer.keys()
	if g.randf() < 0.15 and pids.size() >= 2:
		var a: int = pids[g.randi_range(0, pids.size() - 1)]
		var b: int = pids[g.randi_range(0, pids.size() - 1)]
		events.append({"t": t, "slap": [a, b]})
		m.on_slap(m.game.players_by_peer[a], m.game.players_by_peer[b])
	if g.randf() < 0.02:
		var a: int = pids[g.randi_range(0, pids.size() - 1)]
		events.append({"t": t, "fell": a})
		m.on_player_fell(m.game.players_by_peer[a])
	for e in m.game.made:
		if e.has_meta("lurker") and not e.dead and not e in blobs:
			blobs.append(e)
			var alive: Array = m.alive_ids()
			if not alive.is_empty() and g.randf() < 0.6:
				var vpid: int = alive[g.randi_range(0, alive.size() - 1)]
				events.append({"t": t, "splat": [e.eid, vpid]})
				m.on_splat(e, m.game.players_by_peer[vpid])
