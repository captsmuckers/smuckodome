extends RefCounted
## Shared by the Big Rick exporters (tools/port_export/big_rick.gd, big_rick_boss.gd). Not an area (leading "_").
##
## Builds ONE flat script out of the real games/big_rick/game.gd text (tools/port_export/_cut.gd) plus fakes for
## the engine side:
##   FakeRick  Rick's body. Not bones: the pose -> mouth / head / hand / lap table recorded from the real rig on the
##             PC (tools/port_export/big_rick_poses.json, tools/port_export/record_rick_poses.gd). Each socket is the
##             pose's MEAN offset over the held pose (game.gd samples mouth_pos() every tick while a pose plays, so
##             the time average is the honest stand-in; the "settled" sample is one arbitrary sway phase), turned by
##             the drawn yaw (rick.rotation.y, written by _push_rick) about +Y and added to his position.
##             C#: RickRig (port/core/Modes/BigRick/RickTypes.cs).
##   FakeP     a player body: position, velocity, knocked, freeze, what it holds, its aim. knock() and
##             apply_central_force() are logged.
##   FakeE     a prop (food, hose, cake): position / transform, velocity, state, metas. spray_points is prop.gd's.
##   FakeGame  spawn / despawn / announce / fx, logged in call order into the same log as the mode's calls.
## The log (m._x_log) holds every engine call in order: ["fx", method, args] (_fx_all: decals, voice, sounds,
## jiggle, shake...), ["gfx", kind, pos, size] (game.fx), ["say", text, big], ["spawn", eid, name, origin, vel,
## basis_x], ["despawn", eid], ["knock", pid, t], ["points", pid, n], ["respawn", pid, pos], ["end_round", ids],
## ["force", pid, f], ["boost", pid, r], ["throw", pid, c, v], ["aim_at", pid, key].

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://games/big_rick/game.gd"
const SRC := "games/big_rick/game.gd"
const POSES_JSON := "res://tools/port_export/big_rick_poses.json"

## Every tunable game.gd has (consts 56-154 + VOICE).
const CONSTS := ["COURSES", "COURSE_TIME", "NOTCH", "MOUTH_R", "WIDE_R", "HEAD_R", "BOOP", "HP_SCALE", "DIFFICULTY_HP",
	"ASSIST_R", "ASSIST_K", "FLIP_EVERY", "TABLE_EVERY", "TABLE_STOCK", "OOB_T", "TELL", "CALLOUT", "SWAT_R", "SWAT_HALF",
	"BURP_R", "BURP_HALF", "LAUGH_T", "DOWN_T", "WIPE_HEAL", "REVIVE_SLAPS", "UP_GRACE", "AGGRO_BOOP", "AGGRO_ANKLE",
	"WALK_SPEED", "STOMP_R", "GRAB_R", "LIFT_T", "RESCUE_HITS", "CHEW_T", "SNACK_DMG", "SNACK_CAP", "HOSE_TETHER",
	"WOBBLE_RATE", "SELF_PUMP", "PSI_UP", "PSI_DOWN", "TRICKLE", "WOBBLE_DECAY", "TIPPED_T", "FACE_SLAP", "CHUG_HEAL",
	"CHUG_MAX", "FLOP_W", "FLOP_L", "FLOP_LIE", "CANNON_AT", "CANNON_AIR", "POOL_SIT", "WAVE_SPEED", "WAVE_MAX", "WAVE_H",
	"FINISH_AT", "CAKE_SPOT", "FINALE_SPOT", "CAKE_R", "CAKE_BURP", "HALF", "GRILL", "GRILL_SIZE", "RICK_HOME", "DECK_LO",
	"DECK_HI", "DECK_Y", "TABLES", "KEGS", "TRAMP", "TRAMP_R", "POOL", "POOL_R", "COOLER", "FOOD", "GRILL_FOOD",
	"TABLE_FOOD", "VOICE"]

## Every server var (game.gd 160-222, 697-698, 1894, 2024-2043, 3741-3744); client state and labs left out.
const VARS := ["total", "awake", "_now", "_flip_t", "_table_t", "_food", "_food_order", "_oob", "_won", "_finish", "_yaw",
	"_pose", "_restart", "_rent", "_decals", "_target", "_assist_on", "_notch_hit", "_match_t", "dealt", "mouth_hits",
	"long_shot", "hero", "friendly", "_tramp_t", "medic", "downs", "mad_s", "burped", "wipes", "_st", "_st_t", "_atk",
	"_cool", "_laugh_cd", "_laugh_pending", "_seen", "_last_atk", "_last_atk2", "_attacks_on", "_down", "_aggro",
	"_held_pid", "_eaten_pid", "_prev_b", "_ankle_t", "_rescuers", "rescues", "_hic_t", "_snack_cd", "_hold", "_up_t",
	"_snack_t", "_spat", "_pprev", "_carried", "_hoses", "_hose_by", "_pumping", "_pump_t", "_psi", "_unmanned_t",
	"_chug_cd", "_wobble", "grabbed", "eaten", "fed_friend", "pumped", "poured", "face_slaps", "tips", "chugged",
	"_cannon_done", "_wave", "_finale", "_cake", "_cake_bad_t", "_burp_t", "_finale_burp", "cake_boss", "_food_max",
	"_snore_t", "_boosted", "_won_t", "_bs", "_bot_seen", "_crew", "_crew_t", "_jobs", "_jobs_t", "_cake_best"]

## Every server function (labs, client, build, wiring left out).
const FUNCS := ["_init", "_player", "_in_play", "_crew_n", "_flat", "_flat3", "_seg_dist", "_sound", "_voice", "_course_i",
	"_wide", "_mouth_r", "mouth_pos", "_match_decided", "timeout_winners", "_round_result_text", "round_spawn",
	"spawn_point", "setup_round", "round_tick", "voice_fx", "_voice_range", "pname_of", "_hp_for", "_rescale_hp",
	"_resize_hp", "recompute_target", "bench_spot", "_win", "_tick_idle", "_set_pose", "_tick_rick", "_tick_state",
	"_to_idle", "_set_state", "_face", "_idle", "_choose_attack", "_attack_options", "_tell_len", "_start", "_tell",
	"_hit", "_hittable", "_in_wedge", "_grill_cover", "_hit_player", "_maybe_laugh", "_start_laugh", "down_player",
	"_tick_downs", "_back_up", "on_slap", "_aggro_add", "_pick_target", "_push_rick", "_spawn_food", "_food_cap",
	"_cap_food", "_drop_food", "_stock_table", "_grill_flip", "_tick_supply", "_tick_food", "_hits_friend",
	"_near_body", "_airborne", "_assist", "_flip_bonk", "_eat", "_boop", "_damage", "_tick_players", "on_player_fell",
	"on_prop_fell", "_bar", "hud", "results_text", "extra_results", "_add_decal", "bot_input", "_bot_pump",
	"_cake_crew", "_bot_job", "_in_decal", "_go", "_bot_throw", "_human_aims", "_fly", "_closest", "_height_at",
	"_idle_move", "_walk_to", "_attack_options_more", "_start_more", "_tell_more", "_hit_more", "_stomp_at",
	"_grab_player", "_freeze", "_tick_lift", "_drop_held", "_swallow", "_tick_chew", "_spit", "_tick_spat",
	"_check_snacks", "_spawn_hoses", "_despawn_hoses", "_hose_home", "_pump_pos", "_nearest_keg", "_kegs_manned",
	"_chug_wanted", "_tick_kegs", "on_button", "on_hold", "button_enabled", "_take_hose", "_drop_hose", "_place_hose",
	"_spray", "_tip_over", "_tick_tipped", "_tick_face_slaps", "_tick_chug", "_end_chug", "_clear_decals", "_shake",
	"_attack_options_m4", "_start_m4", "_hit_m4", "_tick_state_m4", "_walk_free", "_splashdown", "_wave_tick",
	"_cake_needed", "_start_finale", "_spawn_cake", "_cake_status", "_tick_finale", "_tick_finale_walk",
	"_burp_blast", "_spawns_ok", "_sumf", "_sum", "unstuck_allowed"]

const SWAPS := {
	"pname_of": [["return super(pid)", "return _mode_pname_of(pid)"]],
	"voice_fx": [["return super(pid)", "return \"\""]],
	"_init": [["super._init()", "pass"]],
}

const FAKES := """
const Rick = preload("res://games/big_rick/rick.gd")
const CamRig = preload("res://scripts/camera_rig.gd")
const PropScr = preload("res://scripts/entities/prop.gd")
const ROUNDS := 3


class FakeP:
	var peer_id := 0
	var pname := ""
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var last_v := Vector3.ZERO
	var knocked := 0.0
	var freeze := false
	var freeze_mode := 0
	var grab_target = null
	var aim := Vector3(0, 0, -1)
	var aim_flat := Vector3(0, 0, -1)
	var facing := Vector3(0, 0, -1)
	var vehicle = null
	var slap_cd := 0.0
	var net_flags := 0
	var mass := 5.0
	var _x_log: Array = []
	func knock(t: float) -> void:
		knocked = maxf(knocked, t)
		_x_log.append(["knock", peer_id, t])
	func apply_central_force(f: Vector3) -> void:
		_x_log.append(["force", peer_id, [f.x, f.y, f.z]])
	# player.gd:1677-1698 throw_velocity, the no-camera path (bots, labs: crosshair() is {}).
	func throw_velocity(c: float, t = null) -> Vector3:
		if t == null:
			t = grab_target
		var m: float = t.mass if t != null else 5.0
		var k := 0.75 if t != null and t.has_meta("is_player") else clampf(sqrt(10.0 / maxf(m, 0.1)), 0.35, 1.0)
		var speed := lerpf(3.5, 15.0, c) * k
		var inherit := Vector3(linear_velocity.x, 0, linear_velocity.z) * 0.5
		var pitch := clampf(asin(clampf(aim.y, -1.0, 1.0)) + 0.35, -0.35, 1.15)
		var dir := aim_flat * cos(pitch) + Vector3.UP * sin(pitch)
		return dir * speed + inherit
	func throw(c: float) -> void:
		var t = grab_target
		var v := throw_velocity(c, t)
		grab_target = null
		t.linear_velocity = v
		t.last_v = v
		_x_log.append(["throw", peer_id, c, [v.x, v.y, v.z]])
	func throw_at(_target: Vector3) -> void:
		pass


class FakeRick:
	var table := {}
	var global_position := Vector3.ZERO
	var rotation := Vector3.ZERO
	var pose := "idle"
	var restart := 0
	func _at(key: String) -> Vector3:
		var e: Dictionary = table.get(pose, table["idle"])
		return global_position + (e[key] as Vector3).rotated(Vector3.UP, rotation.y)
	func mouth_world() -> Vector3:
		return _at("mouth")
	func head_world() -> Vector3:
		return _at("head")
	func hand_world() -> Vector3:
		return _at("hand")
	func lap_world() -> Vector3:
		return _at("lap")
	func forward() -> Vector3:
		var f := Vector3.BACK.rotated(Vector3.UP, rotation.y)
		f.y = 0.0
		return f.normalized() if f.length() > 0.01 else Vector3.BACK


class FakeNet:
	var players := {}
	var lab := ""
	var short_rounds := false
	var dedicated := true
	func is_bot(_pid: int) -> bool:
		return false


class FakeE:
	var eid := 0
	var global_transform := Transform3D()
	var global_position: Vector3:
		get:
			return global_transform.origin
		set(v):
			global_transform.origin = v
	var global_basis: Basis:
		get:
			return global_transform.basis
	var linear_velocity := Vector3.ZERO
	var last_v := Vector3.ZERO
	var state := 0
	var mass := 1.0
	var data := {}
	var freeze := false
	var freeze_mode := 0
	var collision_layer := 1
	var collision_mask := 1
	func spray_points(xf: Transform3D, n: int, dt: float, up: float) -> Array:
		return PropScr.spray_points(xf, n, dt, up)


class FakeButtons:
	var hover := {}
	var _x_log: Array = []
	func hover_of(pid: int) -> String:
		return str(hover.get(pid, ""))
	func aim_at(pid: int, key: String) -> void:
		hover[pid] = key
		_x_log.append(["aim_at", pid, key])
	# keg i's PUMP button (game.gd:368: the face at KEGS[i] + (0, 0.95, 0.56), facing +Z, 0.1 thick).
	func pos_of(key: String) -> Vector3:
		var i := int(key.substr(key.length() - 1))
		var k: Vector3 = [Vector3(-18.5, 0, -12.5), Vector3(18.5, 0, -12.5)][i]
		return k + Vector3(0, 0.95, 0.61)
	func spot_for(key: String, back := 1.3, ground_y := 0.0) -> Vector3:
		var p := pos_of(key) + Vector3.BACK * back
		return Vector3(p.x, ground_y + 0.95, p.z)


class FakeGame:
	var players_by_peer := {}
	var inputs := {}
	var entities := {}
	var _eid := 6000
	var _x_log: Array = []
	func spawn(_kind: String, xf: Transform3D, data: Dictionary):
		_eid += 1
		var e := FakeE.new()
		e.eid = _eid
		e.global_transform = xf
		e.data = data
		e.mass = float(data.get("mass", 1.0))
		entities[e.eid] = e
		var v = data.get("vel", null)
		if v != null:
			e.linear_velocity = v
		_x_log.append(["spawn", e.eid, str(data.get("name", "")), [xf.origin.x, xf.origin.y, xf.origin.z], [v.x, v.y, v.z] if v != null else null,
			[xf.basis.x.x, xf.basis.x.y, xf.basis.x.z]])
		return e
	func despawn(id) -> void:
		entities.erase(id)
		_x_log.append(["despawn", id])
	func announce(text: String, big := false) -> void:
		_x_log.append(["say", text, big])
	func fx(k: String, p: Vector3, s := 1.0) -> void:
		_x_log.append(["gfx", k, [p.x, p.y, p.z], s])


var Net: FakeNet = FakeNet.new()
var game = FakeGame.new()
var rick: FakeRick = FakeRick.new()
var buttons = FakeButtons.new()
var round_time := 60.0
var round_left := 60.0
var round_n := 1
var phase := "play"
var _phase_t := 0.0
var title := "Big Rick"
var cam_dist := 0.0
var cam_pitch := 0.0
var spawn_center := Vector3.ZERO
var kill_y := 0.0
var lab_m := {}
var awarded: Array = []
var award_detail := {}
var _lt_in := {}
var _x_every: Array = []
var _x_bench := {}
var _x_difficulty = "normal"
var _x_log: Array = []


func _x_init(table: Dictionary) -> void:
	rick.table = table
	game._x_log = _x_log
	buttons._x_log = _x_log


func everyone() -> Array:
	return _x_every.duplicate()


func in_round(pid: int) -> bool:
	return not _x_bench.has(pid)


func setting(_id: String):
	return _x_difficulty


func add_points(pid: int, n: float) -> void:
	_x_log.append(["points", pid, n])


func respawn(p, pos: Vector3) -> void:
	p.global_position = pos
	p.linear_velocity = Vector3.ZERO
	_x_log.append(["respawn", p.peer_id, [pos.x, pos.y, pos.z]])


func end_round(w: Array) -> void:
	_x_log.append(["end_round", w])


func voice_range_boost(pid: int, r: float) -> void:
	_x_log.append(["boost", pid, r])


func _fx_all(method: String, args: Array) -> void:
	var a: Array = []
	for x in args:
		a.append([x.x, x.y, x.z] if x is Vector3 else x)
	_x_log.append(["fx", method, a])


func _lab_t_hit(_pid: int, _by: String) -> void:
	pass


func _lab_m_hit(_k: String) -> void:
	pass


func _ls_event(_k: String, _pid: int) -> void:
	pass


func _lab_mouth(_dt: float) -> void:
	pass


func _lab_reach(_dt: float) -> void:
	pass


func _lab_keg(_dt: float) -> void:
	pass


func _lab_tells(_dt: float) -> void:
	pass


func _lab_snack(_dt: float) -> void:
	pass


func _debug_tick(_dt: float) -> void:
	pass
"""

var S = null
var table := {}


static func load_table() -> Dictionary:
	var raw = JSON.parse_string(FileAccess.get_file_as_string(POSES_JSON))
	var out := {}
	for n in raw["pose_names"]:
		var e: Dictionary = raw["poses"][n]
		var row := {}
		for key in ["mouth", "head", "hand", "lap"]:
			var a: Array = e[key]["mean"]
			row[key] = Vector3(a[0], a[1], a[2])
		out[n] = row
	return out


## The full composite (every server function real). extra: more shim text (it may replace nothing: the cut has
## every function in FUNCS, so a shim must not repeat one of those names).
func build(who: String, funcs: Array = FUNCS, extra := "") -> bool:
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": CONSTS, "vars": VARS, "funcs": funcs, "swaps": SWAPS})
	var mode_src := c.cut("res://scripts/modes/mode.gd", {"funcs": ["players", "pname_of", "award", "note", "note_all",
		"ranking", "top_of", "is_bot_id"], "rename": {"pname_of": "_mode_pname_of"}})
	S = c.build(who, ["extends RefCounted", FAKES, extra, body, mode_src])
	table = load_table()
	return S != null


func make():
	var m = S.new()
	m._x_init(table)
	return m


static func vv(v) -> Array:
	return Cut.v3(v)


static func q(v: Vector3) -> Vector3:
	return (v * 32.0).round() / 32.0


static func pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out


static func vpairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, vv(d[k])])
	return out


## A body for the session (also its roster name when named).
func add_player(m, pid: int, pname: String, pos: Vector3, named := true):
	var p = m.FakeP.new()
	p.peer_id = pid
	p.pname = pname
	p.global_position = pos
	p._x_log = m._x_log
	p.set_meta("is_player", true)
	m.game.players_by_peer[pid] = p
	m._x_every.append(pid)
	if named:
		m.Net.players[pid] = {"name": pname}
	return p


## Apply one session op (C#: BrSession.Apply in port/tests/Modes/BigRick/BrSession.cs). Ops change the
## engine-side world (bodies, props, Rick, inputs) or call one real function.
func apply(m, op: Array) -> void:
	match str(op[0]):
		"now":
			m._now += float(op[1])
		"clock":
			m.round_left -= float(op[1])
		"body":   # pid, pos, vel, knocked, grab eid (0 none, -1 a non-food thing), freeze
			var p = m.game.players_by_peer[int(op[1])]
			p.global_position = Vector3(op[2][0], op[2][1], op[2][2])
			p.linear_velocity = Vector3(op[3][0], op[3][1], op[3][2])
			p.knocked = float(op[4])
			var g := int(op[5])
			p.grab_target = null if g == 0 else (m.game.entities.get(g, m.game.entities.get(-1)) if g > 0 else m.FakeE.new())
			p.freeze = bool(op[6])
		"meta":   # pid, grabbers, last_toucher (a carried player)
			var p = m.game.players_by_peer[int(op[1])]
			p.set_meta("grabbers", int(op[2]))
			p.set_meta("last_toucher", int(op[3]))
		"aim":   # pid, aim, aim_flat, facing
			var p = m.game.players_by_peer[int(op[1])]
			p.aim = Vector3(op[2][0], op[2][1], op[2][2])
			p.aim_flat = Vector3(op[3][0], op[3][1], op[3][2])
			p.facing = Vector3(op[4][0], op[4][1], op[4][2])
		"flags":   # pid, net_flags, slap_cd, vehicle
			var p = m.game.players_by_peer[int(op[1])]
			p.net_flags = int(op[2])
			p.slap_cd = float(op[3])
			p.vehicle = RefCounted.new() if bool(op[4]) else null
		"leave":
			m.game.players_by_peer.erase(int(op[1]))
			m._x_every.erase(int(op[1]))
			m.Net.players.erase(int(op[1]))
		"bench":
			if bool(op[2]):
				m._x_bench[int(op[1])] = true
			else:
				m._x_bench.erase(int(op[1]))
		"in":   # pid, buttons this tick
			m.game.inputs[int(op[1])] = {"b": int(op[2])}
		"prev":
			m._prev_b[int(op[1])] = int(op[2])
		"ent":   # eid, pos, vel, grabbers, last_toucher
			var e = m.game.entities.get(int(op[1]))
			if e != null:
				e.global_position = Vector3(op[2][0], op[2][1], op[2][2])
				e.linear_velocity = Vector3(op[3][0], op[3][1], op[3][2])
				e.set_meta("grabbers", int(op[4]))
				e.set_meta("last_toucher", int(op[5]))
		"gone":
			m.game.entities.erase(int(op[1]))
		"join":   # a late joiner (a body, in the roster, standing on the lawn)
			add_player(m, int(op[1]), "Late%d" % int(op[1]), Vector3(0, 1, 9))
		"hold":   # a fresh lift (what _grab_player sets)
			m._hold = {"t": 0.0, "T": m.LIFT_T, "hits": 0, "wr": 0}
		"tramp":   # pid just bounced off the trampoline
			m._tramp_t[int(op[1])] = m._now
		"rick":   # Rick's position
			m.rick.global_position = Vector3(op[1][0], op[1][1], op[1][2])
		"set":
			_setv(m, str(op[1]), op[2])
		"call":
			_call(m, op)
		_:
			push_error("big_rick session: unknown op %s" % str(op))


func _setv(m, k: String, v) -> void:
	match k:
		"awake", "total", "_wobble", "_yaw", "_cool", "_snack_cd", "_chug_cd", "_unmanned_t", "_laugh_cd", "_st_t", \
				"round_time", "round_left", "_hic_t", "_burp_t", "_flip_t", "_table_t":
			m.set(k, float(v))
		"round_n", "_target", "_held_pid", "_eaten_pid", "wipes":
			m.set(k, int(v))
		"_st", "_pose", "phase", "_x_difficulty":
			m.set(k, str(v))
		"_won", "_finale", "_attacks_on", "_cannon_done", "_assist_on":
			m.set(k, bool(v))
		"lab":
			m.Net.lab = str(v)
		"short":
			m.Net.short_rounds = bool(v)
		_:
			push_error("big_rick session: unknown set %s" % k)


func _call(m, op: Array) -> void:
	var f := str(op[1])
	match f:
		"setup_round":
			m.setup_round(int(op[2]))
		"_win":
			m._win(str(op[2]))
		"_push_rick":
			m._push_rick()
		"_spawn_food":   # kind, pos, vel, flip
			m._spawn_food(str(op[2]), Vector3(op[3][0], op[3][1], op[3][2]), Vector3(op[4][0], op[4][1], op[4][2]), bool(op[5]))
		"_damage":
			m._damage(int(op[2]), float(op[3]))
		"down_player":
			m.down_player(m.game.players_by_peer[int(op[2])], str(op[3]))
		"on_slap":
			m.on_slap(m.game.players_by_peer[int(op[2])], m.game.players_by_peer.get(int(op[3])))
		"on_player_fell":
			m.on_player_fell(m.game.players_by_peer[int(op[2])])
		"on_prop_fell":
			var e = m.game.entities.get(int(op[2]))
			if e != null:
				m.on_prop_fell(e)
		"recompute_target":
			m.recompute_target()
		"_voice_range":
			m._voice_range()
		"_start":
			m._start(str(op[2]), m.game.players_by_peer.get(int(op[3])))
		"_start_finale":
			m._start_finale()
		"_tip_over":
			m._tip_over()
		"_grab_player":
			m._grab_player(m.game.players_by_peer[int(op[2])])
		"_swallow":
			m._swallow(m.game.players_by_peer[int(op[2])], int(op[3]))
		"_drop_held":
			m._drop_held(bool(op[2]))
		"on_hold":
			m.on_hold(int(op[2]), str(op[3]), float(op[4]))
		"on_button":
			m.on_button(int(op[2]), str(op[3]))
		"_take_hose":
			m._take_hose(int(op[2]), m.game.players_by_peer[int(op[3])])
		"_drop_hose":
			m._drop_hose(int(op[2]))
		"_spawn_hoses":
			m._spawn_hoses()
		"_spawn_cake":
			m._spawn_cake()
		"_end_chug":
			m._end_chug(bool(op[2]))
		"bot_input":
			m._x_log.append(["bot", int(op[2]), _in_json(m.bot_input(int(op[2]), float(op[3])))])
		_:
			if op.size() > 2:   # a tick: f(dt)
				m.call(f, float(op[2]))
			else:
				m.call(f)


static func _in_json(d: Dictionary) -> Dictionary:
	var out := {}
	for k in d:
		var v = d[k]
		if v is Vector3:
			v = [v.x, v.y, v.z]
		elif v is Vector2:
			v = [v.x, v.y]
		out[k] = v
	return out


## What a step records (C#: BrSession.Dump). keys picks the parts; "calls" drains the log.
func dump(m, keys: Array) -> Dictionary:
	var o := {}
	for k in keys:
		match str(k):
			"calls":
				o["calls"] = m._x_log.duplicate(true)
				m._x_log.clear()
			"hp":
				o["hp"] = [m.total, m.awake]
			"rick":
				o["rick"] = {"st": m._st, "st_t": m._st_t, "pose": m._pose, "restart": m._restart, "yaw": m._yaw,
					"pos": vv(m.rick.global_position), "rig": [m.rick.rotation.y, m.rick.pose, m.rick.restart],
					"target": m._target, "cool": m._cool, "atk": _atk(m._atk), "last": [m._last_atk, m._last_atk2],
					"laugh": [m._laugh_cd, m._laugh_pending], "seen": m._seen.keys(), "hic": m._hic_t}
			"crew":
				o["crew"] = {"down": _downs(m._down), "up_t": pairs(m._up_t), "held": m._held_pid, "eaten": m._eaten_pid,
					"spat": pairs(m._spat), "snack_t": pairs(m._snack_t), "snack_cd": m._snack_cd,
					"hold": {} if m._hold.is_empty() else {"t": m._hold["t"], "T": m._hold["T"], "hits": m._hold["hits"], "wr": m._hold["wr"]},
					"rescuers": m._rescuers.keys(), "carried": m._carried.keys(), "oob": pairs(m._oob), "tramp": pairs(m._tramp_t),
					"ankle": pairs(m._ankle_t), "boosted": m._boosted.keys(), "aggro": m._aggro.duplicate(true)}
			"bodies":
				var bs: Array = []
				for pid in m.game.players_by_peer:
					var p = m.game.players_by_peer[pid]
					bs.append([pid, vv(p.global_position), vv(p.linear_velocity), p.knocked, p.freeze, vv(p.last_v), vv(p.aim),
						vv(p.aim_flat), vv(p.facing), p.slap_cd])
				o["bodies"] = bs
			"food":
				var fs: Array = []
				for id in m._food:
					var f: Dictionary = m._food[id]
					var e = m.game.entities.get(id)
					fs.append([id, f.k, f.fly, f.held, f.by, f.flip, vv(f.prev), f.t, f.boop, f.get("ff", false),
						vv(f.get("p0", Vector3.ZERO)), f.get("t0", -1.0), f.get("air", false),
						vv(e.linear_velocity) if e != null else null, vv(e.last_v) if e != null else null])
				o["food"] = fs
				o["order"] = m._food_order.duplicate()
				o["food_max"] = m._food_max
			"decals":
				var dec: Array = []
				for d in m._decals:
					dec.append([d.k, vv(d.p), d.yaw, d.a, d.b, d.t, d.T])
				o["decals"] = dec
			"tally":
				o["tally"] = {"dealt": pairs(m.dealt), "mouth_hits": pairs(m.mouth_hits), "long_shot": pairs(m.long_shot),
					"hero": pairs(m.hero), "friendly": pairs(m.friendly), "medic": pairs(m.medic), "downs": pairs(m.downs),
					"mad_s": pairs(m.mad_s), "burped": pairs(m.burped), "wipes": m.wipes, "rescues": pairs(m.rescues),
					"grabbed": pairs(m.grabbed), "eaten": pairs(m.eaten), "fed_friend": pairs(m.fed_friend),
					"pumped": pairs(m.pumped), "poured": pairs(m.poured), "face_slaps": pairs(m.face_slaps), "tips": m.tips,
					"chugged": m.chugged, "cake_boss": pairs(m.cake_boss)}
			"kegs":
				var hs: Array = []
				for h in m._hoses:
					hs.append([h.eid, vv(h.global_position), vv(-h.global_basis.z), h.state, h.freeze, h.get_meta("keg", -1),
						h.get_meta("spray_up", -1.0)])
				o["kegs"] = {"hoses": hs, "by": m._hose_by.duplicate(), "pumping": m._pumping.duplicate(), "pump_t": m._pump_t.duplicate(),
					"psi": m._psi.duplicate(), "unmanned": m._unmanned_t, "chug_cd": m._chug_cd, "wobble": m._wobble, "jobs": pairs(m._jobs),
					"jobs_t": m._jobs_t}
			"m4":
				o["m4"] = {"cannon_done": m._cannon_done, "wave": {} if m._wave.is_empty() else {"r": m._wave["r"], "hit": m._wave["hit"].keys()},
					"finale": m._finale, "cake": [m._cake.eid, vv(m._cake.global_position), m._cake.state] if m._cake != null else null,
					"cake_bad_t": m._cake_bad_t, "burp_t": m._burp_t, "finale_burp": m._finale_burp, "won": m._won, "finish": m._finish,
					"won_t": m._won_t, "cake_best": m._cake_best, "snore": m._snore_t}
			"round":
				o["round"] = {"round_n": m.round_n, "round_time": m.round_time, "round_left": m.round_left, "match_t": m._match_t,
					"notch": pairs(m._notch_hit), "attacks_on": m._attacks_on, "flip_t": m._flip_t, "table_t": m._table_t}
			"bots":
				var bs := {}
				for pid in m._bs:
					var b: Dictionary = m._bs[pid]
					bs[str(pid)] = [b["food"], vv(b["spot"]), b["re"], b["hold"], b["react"]]
				o["bots"] = {"bs": bs, "seen": pairs(m._bot_seen), "crew": m._crew.duplicate(), "crew_t": m._crew_t, "hover": pairs(m.buttons.hover)}
			"vfx":
				var vs: Array = []
				for pid in m.game.players_by_peer:
					vs.append([pid, m.voice_fx(pid), m.unstuck_allowed(m.game.players_by_peer[pid])])
				o["vfx"] = vs
			"hud":
				var h: Dictionary = m.hud()
				o["hud"] = [h.title, h.timer, h.lines, h.center]
			_:
				push_error("big_rick dump: unknown key %s" % k)
	return o


static func _atk(a: Dictionary) -> Dictionary:
	var o := {}
	for k in a:
		var v = a[k]
		o[k] = vv(v) if v is Vector3 else v
	return o


static func _downs(d: Dictionary) -> Array:
	var out: Array = []
	for pid in d:
		out.append([pid, d[pid]["t"], d[pid]["slaps"]])
	return out


## A session: apply each op, dump `keys` after each "|" op (a step marker), so one step may hold several ops.
func session(m, ops: Array, keys: Array) -> Array:
	var steps: Array = []
	for op in ops:
		if str(op[0]) == "|":
			steps.append(dump(m, keys))
		else:
			apply(m, op)
	return steps
