extends RefCounted
## Golden cases (area grandmas_nap_rules; "grandmas_nap" is the house generator): the pure game rules of games/grandmas_nap/game.gd (C#: port/core/Modes/GrandmasNap/NapRules.cs,
## tests: port/tests/Modes/GrandmasNap/NapRulesTests.cs). The house generator (procgen.gd) is a separate area.
##   consts:   the tunables, SEATS / SEAT_YAW / BEDS / ROOMS / PATH_ROWS / ROUTES / NOISE, round_time / camera.
##   geom:     creak_rects / silent_path over random path rows and kitchen columns, kitchen_safe_x, room_of, in_fort,
##             _on_creak, _yaw_of / _fwd, _near_jar (one and two jars), round_spawn, target_for, _state_word.
##   sessions: 14 seeded rounds. setup_round (state: Grandma per IT, the second jar; the recliner / prop / cat
##             entities are engine side), then ops: a server tick (bodies move on fixed random paths; inputs;
##             _it_inputs: swivel; round_tick: restless, Grandma's state machine (deep / nap / stir / look / cool /
##             snort), what she sees (the eye-line ray is an input per raider), the spot meter and busts, the cane,
##             raiders' noise (thump / step / creak / voice), the jar, eating, cookie delivery, the win), a slap
##             (on_slap), a noise (_noise: pings, startles) and phase changes. After every op: the calls made
##             (announce / respawn / knock / impulse / release / grab / despawn / sounds / pings / end_round) and
##             the rules state.
##   props:    12 seeded rounds of the noisy props and cats: they tip, get thrown, get jolted and damaged, kids run past
##             cats (_tick_props, _crash, _hiss, on_prop_jolt, on_prop_damaged), with Grandma listening (startles).
##   bots:     14 seeded runs of 150 bot_input calls (raider and Grandma bots: routes, the jar queue, freezing when
##             watched, lapses, sprinting, stuck detours, Grandma's watch points / pings / snorts / cane), the old lab
##             bots too. BotBrain.skill / reaction are inputs per pid. Every call: the frame and the brains.
## Built from the real source with tools/port_export/_cut.gd (game.gd does not compile under --script). A despawned
## cookie is marked dead (the engine frees it; RefCounted fakes can't be), so _held_cookie gets one extra check.

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://games/grandmas_nap/game.gd"
const SRC := "games/grandmas_nap/game.gd"

const CONSTS := ["ROUND_TIME", "DEEP_SLEEP", "STIR", "LOOK_MAX", "COOL_BASE", "COOL_PER_S", "COOL_MAX", "SNORT_COOL",
	"RESTLESS_AT", "RESTLESS_MULT", "CONE_HALF", "SIGHT_RANGE", "SHOVE_GRACE", "JAR2_FROM", "TARGET_MAX", "MOVE_SPEED",
	"MOVE_VY", "SPOT_TIME", "GROUNDED", "SWIVEL_NAP", "SWIVEL_AWAKE", "SWIVEL_STARTLE", "CANE_REACH", "CANE_ARC", "CANE_CD",
	"STARTLE_STIR", "STARTLE_LOOK", "STARTLE_CD", "STARTLE_R", "STARTLE_SPIN", "CREAK_SPEED", "SPRINT_NOISE", "STEP_GAP",
	"HEAR_CREAK", "HEAR_STEP", "JAR_R", "JAR_HOLD", "TARGET_BONUS_1IT", "TARGET_BONUS_2IT", "MAX_COOKIES", "TALK_LOUD",
	"TALK_SHOUT", "TALK_HEAR", "TALK_FILL", "TALK_DRAIN", "H", "SEATS", "SEAT_YAW", "EYE_UP", "JAR", "JAR2", "FORT_LO",
	"FORT_HI", "FORT_C", "BEDS", "ROOMS", "KITCHEN_X", "PATH_ROWS", "HALL_X0", "HALL_Z0", "HALL_ROW", "ROUTES", "NOISE", "COOKIE", "WATCH"]
const VARS := ["_it", "_rs", "_cookies", "_slapped_by", "_shoved", "_jar2", "cookies", "target", "restless", "_now",
	"_bed_i", "_bs", "delivered", "catches", "hidden_s", "wrangler", "busted", "snitch", "eaten", "clumsy", "_tot_cookies",
	"_tot_busts", "path_rows", "kitchen_safe", "_creaks", "routes", "_recliners", "_cats", "_noisy", "_cat_st", "_jolt_t"]
const FUNCS := ["_init", "creak_rects", "silent_path", "kitchen_safe_x", "_yaw_of", "_fwd", "_flat", "room_of", "in_fort",
	"_on_creak", "_player", "_raiders", "bench_spot", "_present_its", "_rsd", "_hv", "_held_cookie", "timeout_winners",
	"round_spawn", "spawn_point", "setup_round", "_open_jar2", "_setup_its", "recompute_target", "target_for",
	"_calc_target", "_it_inputs", "end_round", "round_tick", "_mult", "_tick_it", "_stir", "_snort", "_close_eyes",
	"_startle", "_eye", "_see", "_bust", "pname_of", "_nm", "_cane", "on_slap", "_noise", "_tick_raiders", "_jars",
	"_near_jar", "_take_cookie", "_tick_cookies", "_deliver", "_state_word", "round_lines", "unstuck_allowed", "_tick_props",
	"_hiss", "_crash", "on_prop_jolt", "on_prop_damaged", "bot_input", "_any_awake", "_bot_raider", "_old_bot_lab",
	"_bot_watched", "_bot_far_from_its", "_bot_it"]

const SHIMS := """
class BotBrain:
	static var sk := {}
	static var rx := {}
	static func skill(pid: int) -> float:
		return float(sk.get(pid, 0.5))
	static func reaction(pid: int) -> float:
		return float(rx.get(pid, 0.3))


const WHITE := Color(0.95, 0.95, 0.95)
const WOOD := Color(0.6, 0.4, 0.25)


class FakeP:
	var peer_id := 0
	var pname := ""
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var aim_flat := Vector3(0, 0, -1)
	var knocked := 0.0
	var mass := 1.0
	var vehicle = null
	var grab_target = null
	var grounded := true
	var _x_log: Array = []
	func get_rid() -> RID:
		return RID()
	func knock(t: float) -> void:
		knocked = maxf(knocked, t)
		_x_log.append(["knock", peer_id, t])
	func apply_central_impulse(v: Vector3) -> void:
		_x_log.append(["imp", peer_id, [v.x, v.y, v.z]])
	func _release() -> void:
		grab_target = null
		_x_log.append(["release", peer_id])
	func _grab(c) -> void:
		grab_target = c
		_x_log.append(["grab", peer_id, c.eid])


class FakeProp:
	var eid := 0
	var global_position := Vector3.ZERO
	var global_transform := Transform3D()
	var linear_velocity := Vector3.ZERO
	var angular_velocity := Vector3.ZERO
	var freeze_mode := 0
	var freeze := false
	var driver = null
	var _x_dead := false
	var global_basis := Basis()
	func get_rid() -> RID:
		return RID()


class FakeNet:
	var players := {}
	var lab := ""
	var dedicated := true


class FakeGame:
	var players_by_peer := {}
	var inputs := {}
	var entities := {}
	var said: Array = []
	var _veh := 500
	var _eid := 1000
	var _x_log: Array = []
	func announce(text: String, big := false) -> void:
		said.append([text, big])
	func fx(_k: String, _p: Vector3, _s := 1.0) -> void:
		pass
	func spawn(kind: String, at, data: Dictionary):
		var pr := FakeProp.new()
		if kind == "vehicle":
			_veh += 1
			pr.eid = _veh
			return pr
		if not data.has("name") or data["name"] != "Cookie":
			pr.eid = 600   # the second jar
			return pr
		_eid += 1
		pr.eid = _eid
		pr.global_position = at
		entities[pr.eid] = pr
		_x_log.append(["spawn", pr.eid, [at.x, at.y, at.z]])
		return pr
	func despawn(id) -> void:
		if id < 1000:
			return
		var e = entities.get(id)
		if e != null:
			e._x_dead = true
		entities.erase(id)
		_x_log.append(["despawn", id])


var Net: FakeNet = FakeNet.new()
var game = FakeGame.new()
var round_time := 0.0
var round_left := 0.0
var cam_dist := 0.0
var cam_pitch := 0.0
var spawn_center := Vector3.ZERO
var kill_y := 0.0
var phase := "play"
var round_n := 1
var _its: Array = []
var lab_m := {}
var _smoke := {}
var _x_every: Array = []
var _x_log: Array = []
var _x_voice := {}
var _x_clear := {}


func everyone() -> Array:
	return _x_every.duplicate()


func is_it(pid: int) -> bool:
	return _its.has(pid)


func in_round(_pid: int) -> bool:
	return true


func crowd_ids() -> Array:
	var out: Array = []
	for pid in everyone():
		if not _its.has(pid):
			out.append(pid)
	return out


func respawn(p, where = null) -> void:
	_x_log.append(["respawn", p.peer_id, [where.x, where.y, where.z]])


func _x_end(winners: Array) -> void:
	_x_log.append(["end", winners.duplicate()])


func credit_helper(pid: int) -> void:
	_x_log.append(["helper", pid])


func add_points(pid: int, n: float) -> void:
	_x_log.append(["points", pid, n])


func _lab_round_end(_w: Array) -> void:
	pass


func _lab_measure(_dt: float) -> void:
	pass


func _seat(_pid: int) -> void:
	pass


func _spawn_props() -> void:
	pass


func _arg(_name: String) -> String:
	return ""


func _grounded(p) -> bool:
	return p.grounded


func voice_level(pid: int) -> float:
	return float(_x_voice.get(pid, 0.0))


func _sound(event: String, pos: Vector3, size := 1.0, pitch := 1.0) -> void:
	_x_log.append(["sound", event, [pos.x, pos.y, pos.z], size, pitch])


func _send_to(pid: int, method: String, args: Array) -> void:
	var a: Array = []
	for x in args:
		a.append([x.x, x.y, x.z] if x is Vector3 else x)
	_x_log.append(["send", pid, method, a])
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS,
		"swaps": {
			"_see": [
				["var space := get_world_3d().direct_space_state", "var space = null"],
				["for up in [0.7, 0.1]:", "for up in [0.7]:"],
				["var rq := PhysicsRayQueryParameters3D.create(eye, r.global_position + Vector3.UP * up)", "pass"],
				["rq.exclude = excl + [r.get_rid()]", "pass"],
				["rq.collision_mask = 1", "pass"],
				["if space.intersect_ray(rq).is_empty():", "if bool(_x_clear.get(r.peer_id, true)):"]],
			"_held_cookie": [["is_instance_valid(t) and t.has_meta", "is_instance_valid(t) and not t.get(\"_x_dead\") and t.has_meta"]],
			"end_round": [["super.end_round(winners)", "_x_end(winners)"]],
			"pname_of": [["super(pid)", "_mode_pname_of(pid)"]],
			"on_prop_damaged": [["super.on_prop_damaged(prop, dollars, who)", "pass"]],
			"_init": [["super._init()", "pass"]]}})
	var mode_src := c.cut("res://scripts/modes/mode.gd", {"funcs": ["players", "pname_of"], "rename": {"pname_of": "_mode_pname_of"}})
	S = c.build("grandmas_nap_rules", ["extends RefCounted", SHIMS, body, mode_src])
	return S != null


static func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out


static func _vv(v) -> Array:
	return Cut.v3(v)


static func _q(v: Vector3) -> Vector3:
	return (v * 32.0).round() / 32.0


static func _rect(r: Rect2) -> Array:
	return [r.position.x, r.position.y, r.size.x, r.size.y]


func _gdesc(t) -> int:
	if t == null:
		return -2
	if t is Object and t.get("_x_dead"):
		return -3
	if t.has_meta("is_player"):
		return t.peer_id
	return t.eid


func _state(m) -> Dictionary:
	var its: Array = []
	for pid in m._it:
		var s: Dictionary = m._it[pid]
		var heard: Array = []
		for h in s.heard:
			heard.append([h.t, _vv(h.pos), h.kind])
		var inp: Dictionary = m.game.inputs.get(pid, {})
		its.append([pid, s.idx, s.st, s.t, s.yaw, _vv(s.seat), s.look_t, s.cane, s.scd, s.startled, s.spin, s.spin_yaw,
			s.resume, s.prev, s.pressed, heard, s.pings, inp.get("gn", false), _vv(inp.get("a", Vector3.ZERO))])
	var rs: Array = []
	for pid in m._rs:
		var r: Dictionary = m._rs[pid]
		rs.append([pid, r.spot, r.jar, r.jcd, r.air, r.step, r.creak, r.hide, r.prev, float(r.get("bed_until", -1.0)),
			float(r.get("talk", 0.0)), float(r.get("talk_peak", 0.0))])
	var sl: Array = []
	for k in m._slapped_by:
		sl.append([k, m._slapped_by[k][0], m._slapped_by[k][1]])
	var bodies: Array = []
	for pid in m.game.players_by_peer:
		var p = m.game.players_by_peer[pid]
		bodies.append([pid, p.knocked, _gdesc(p.grab_target)])
	return {"its": its, "rs": rs, "cookie_ids": m._cookies.duplicate(), "jar2": m._jar2, "cookies": m.cookies,
		"target": m.target, "restless": m.restless, "now": m._now, "bed_i": m._bed_i, "delivered": _pairs(m.delivered),
		"catches": _pairs(m.catches), "hidden_s": _pairs(m.hidden_s), "busted": _pairs(m.busted), "snitch": _pairs(m.snitch),
		"eaten": _pairs(m.eaten), "tot_cookies": m._tot_cookies, "tot_busts": m._tot_busts, "slapped_by": sl,
		"shoved": _pairs(m._shoved), "bodies": bodies, "lines": m.round_lines()}


func _add_body(m, pid: int, pos: Vector3, nm: String):
	var p = m.FakeP.new()
	p.peer_id = pid
	p.pname = nm
	p.global_position = pos
	p._x_log = m._x_log
	p.set_meta("is_player", true)
	m.game.players_by_peer[pid] = p
	return p


func _drain(m) -> Array:
	var calls: Array = m._x_log.duplicate()
	m._x_log.clear()
	for b in m.game._x_log:
		calls.append(b)
	m.game._x_log.clear()
	for s in m.game.said:
		calls.append(["say", s[0], s[1]])
	m.game.said.clear()
	return calls


func _rand_pos(g: RandomNumberGenerator, m) -> Vector3:
	var roll := g.randf()
	var p: Vector3
	if roll < 0.2:
		p = m.JAR + Vector3(g.randf_range(-2.0, 2.0), 0, g.randf_range(-0.6, 2.5))
		p.y = 1.0
	elif roll < 0.35:
		p = Vector3(g.randf_range(-6.5, 6.5), 1.0, g.randf_range(1.0, 4.0))
	elif roll < 0.5:
		p = m.FORT_C + Vector3(g.randf_range(-2.0, 2.0), 1.0, g.randf_range(-2.0, 2.0))
	elif roll < 0.75:
		p = Vector3(g.randf_range(-6.0, 6.0), 1.0, g.randf_range(-10.0, -2.0))
	elif roll < 0.8:
		p = Vector3(g.randf_range(13.0, 20.0), 1.0, g.randf_range(0.0, 5.0))
	else:
		p = Vector3(g.randf_range(-19.0, 18.0), 1.0, g.randf_range(-8.0, 4.0))
	if g.randf() < 0.15:
		p.y = g.randf_range(1.0, 2.8)
	return _q(p)


func run(w) -> void:
	if not _build():
		return
	var m = S.new()
	w.write_case("consts", SRC, [{"id": "consts", "in": {}, "out": {"round_time": m.ROUND_TIME, "deep_sleep": m.DEEP_SLEEP,
		"stir": m.STIR, "look_max": m.LOOK_MAX, "cool_base": m.COOL_BASE, "cool_per_s": m.COOL_PER_S, "cool_max": m.COOL_MAX,
		"snort_cool": m.SNORT_COOL, "restless_at": m.RESTLESS_AT, "restless_mult": m.RESTLESS_MULT, "cone_half": m.CONE_HALF,
		"sight_range": m.SIGHT_RANGE, "shove_grace": m.SHOVE_GRACE, "jar2_from": m.JAR2_FROM, "target_max": m.TARGET_MAX,
		"move_speed": m.MOVE_SPEED, "move_vy": m.MOVE_VY, "spot_time": m.SPOT_TIME, "grounded": m.GROUNDED,
		"swivel_nap": m.SWIVEL_NAP, "swivel_awake": m.SWIVEL_AWAKE, "swivel_startle": m.SWIVEL_STARTLE,
		"cane_reach": m.CANE_REACH, "cane_arc": m.CANE_ARC, "cane_cd": m.CANE_CD, "startle_stir": m.STARTLE_STIR,
		"startle_look": m.STARTLE_LOOK, "startle_cd": m.STARTLE_CD, "startle_r": m.STARTLE_R, "startle_spin": m.STARTLE_SPIN,
		"creak_speed": m.CREAK_SPEED, "sprint_noise": m.SPRINT_NOISE, "step_gap": m.STEP_GAP, "hear_creak": m.HEAR_CREAK,
		"hear_step": m.HEAR_STEP, "jar_r": m.JAR_R, "jar_hold": m.JAR_HOLD, "target_bonus_1it": m.TARGET_BONUS_1IT,
		"target_bonus_2it": m.TARGET_BONUS_2IT, "max_cookies": m.MAX_COOKIES, "talk_loud": m.TALK_LOUD,
		"talk_shout": m.TALK_SHOUT, "talk_hear": m.TALK_HEAR, "talk_fill": m.TALK_FILL, "talk_drain": m.TALK_DRAIN, "h": m.H,
		"seats": m.SEATS.map(func(v): return _vv(v)), "seat_yaw": m.SEAT_YAW, "eye_up": m.EYE_UP, "jar": _vv(m.JAR),
		"jar2": _vv(m.JAR2), "fort_lo": Cut.v2(m.FORT_LO), "fort_hi": Cut.v2(m.FORT_HI), "fort_c": _vv(m.FORT_C),
		"beds": m.BEDS.map(func(v): return _vv(v)), "rooms": m.ROOMS, "kitchen_x": m.KITCHEN_X, "path_rows": m.PATH_ROWS,
		"hall_x0": m.HALL_X0, "hall_z0": m.HALL_Z0, "hall_row": m.HALL_ROW,
		"routes": m.ROUTES.map(func(r): return r.map(func(v): return _vv(v))), "noise": m.NOISE,
		"round_time_init": m.round_time, "cam_dist": m.cam_dist, "cam_pitch": m.cam_pitch,
		"spawn_center": _vv(m.spawn_center), "kill_y": m.kill_y}}])

	var g := RandomNumberGenerator.new()
	g.seed = 4711
	var items: Array = []
	for k in 40:
		var rows: Array = m.PATH_ROWS.duplicate() if k == 0 else []
		if k > 0:
			for c in g.randi_range(1, 14):
				rows.append(g.randi_range(0, 2))
		var kc := 1 if k == 0 else g.randi_range(0, 2)
		m.kitchen_safe = kc
		var rects: Array = []
		for r in m.creak_rects(rows, kc):
			rects.append(_rect(r))
		var sp: Array = []
		for v in m.silent_path(rows):
			sp.append(_vv(v))
		items.append({"id": "creaks#%d" % k, "in": {"kind": "creaks", "rows": rows, "kc": kc},
			"out": {"rects": rects, "path": sp, "safe_x": m.kitchen_safe_x()}})
	for k in 600:
		m = S.new()
		var p := Vector3(g.randf_range(-21, 20), g.randf_range(0.0, 3.0), g.randf_range(-10, 6))
		if k % 3 == 0:
			p = _rand_pos(g, m)
		var jar2 := g.randf() < 0.5
		m._jar2 = 600 if jar2 else -1
		var nj: Vector3 = m._near_jar(p)
		var v := Vector3(g.randf_range(-3, 3), g.randf_range(-1, 1), g.randf_range(-3, 3))
		if k % 50 == 0:
			v = Vector3.ZERO
		var yaw := g.randf_range(-7.0, 7.0)
		items.append({"id": "pos#%d" % k, "in": {"kind": "pos", "pos": _vv(p), "jar2": jar2, "v": _vv(v), "yaw": yaw},
			"out": {"room": m.room_of(p), "fort": m.in_fort(p), "creak": m._on_creak(p), "near_jar": _vv(nj),
				"yaw_of": m._yaw_of(v), "fwd": _vv(m._fwd(yaw))}})
	for nits in [0, 1, 2, 3]:
		m = S.new()
		for k in nits:
			m._its.append(10 + k)
		for pid in [10, 11, 12, 30]:
			for i in [0, 3, 7, 17, 40]:
				items.append({"id": "spawn its=%d pid=%d i=%d" % [nits, pid, i], "in": {"kind": "spawn", "its": m._its.duplicate(),
					"pid": pid, "i": i}, "out": {"pos": _vv(m.round_spawn(pid, i))}})
	for raiders in range(0, 16):
		for nits in [0, 1, 2, 3]:
			items.append({"id": "target r=%d its=%d" % [raiders, nits], "in": {"kind": "target", "raiders": raiders, "its": nits},
				"out": {"target": m.target_for(raiders, nits)}})
	for st in ["deep", "nap", "stir", "snort", "look", "cool", "bogus"]:
		for tl in [0.0, 0.2, 1.0, 3.99, 4.0]:
			items.append({"id": "word %s %s" % [st, tl], "in": {"kind": "word", "st": st, "tl": tl},
				"out": {"word": m._state_word(st, tl)}})
	w.write_case("geom", SRC, items)

	items = []
	for sc in 14:
		items.append(_session(g, sc))
	w.write_case("sessions", SRC, items)

	items = []
	for sc in 12:
		items.append(_props(g, sc))
	w.write_case("props", SRC, items)

	items = []
	for sc in 14:
		items.append(_bots(g, sc))
	w.write_case("bots", SRC, items)


func _brains(m) -> Array:
	var out: Array = []
	for pid in m._bs:
		var b: Dictionary = m._bs[pid]
		out.append([pid, b.has("route"), int(b.get("route", -1)), int(b.get("i", 0)), int(b.get("dir", 0)),
			_vv(b.get("last", Vector3.ZERO)), float(b.get("stk_t", 0.0)), float(b.get("detour_t", 0.0)),
			_vv(b.get("detour", Vector3.ZERO)), float(b.get("seen_t", -1.0)), float(b.get("lapse", 0.0)), b.has("next"),
			float(b.get("next", -1.0)), float(b.get("watch_t", -1.0)), int(b.get("watch_i", 0))])
	return out


func _bots(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var s := 4500 + sc
	seed(s)
	m.BotBrain.sk = {}
	m.BotBrain.rx = {}
	var n_it := 1 if g.randf() < 0.7 else 2
	var n_rd := g.randi_range(1, 7)
	var roster: Array = []
	for k in n_it:
		var pid := 10 + k
		m._x_every.append(pid)
		m._its.append(pid)
		_add_body(m, pid, _q(m.SEATS[k] + Vector3.UP), "Gran%d" % k)
	for k in n_rd:
		var pid := 30 + k
		var pos := _rand_pos(g, m)
		m._x_every.append(pid)
		_add_body(m, pid, pos, "Kid%d" % k)
		var sk := snappedf(g.randf_range(0.2, 1.0), 0.01)
		var rx := snappedf(g.randf_range(0.18, 0.75), 0.01)
		m.BotBrain.sk[pid] = sk
		m.BotBrain.rx[pid] = rx
		roster.append([pid, _vv(pos), sk, rx])
	for k in n_it:
		m.BotBrain.rx[10 + k] = 0.4
	m.round_left = 80.0
	m.setup_round(1)
	m.kitchen_safe = g.randi_range(0, 2)
	m.Net.lab = ["", "", "gn_catch", "gn_bots"][g.randi_range(0, 3)]
	var lab: String = m.Net.lab
	var ks: int = m.kitchen_safe
	_drain(m)
	var ops: Array = []
	var steps: Array = []
	var t := 0.0
	for k in 150:
		var op: Array
		var dt := 1.0 / 60.0
		t += dt
		m._now += dt
		var roll := g.randf()
		var pids: Array = m.game.players_by_peer.keys()
		if roll < 0.1:
			# the world changes: Grandma's state / yaw / a ping, kids move, cookies held
			var st: Array = []
			for ip in m._it:
				var it: Dictionary = m._it[ip]
				if g.randf() < 0.3:
					it.st = ["deep", "nap", "stir", "look", "cool", "snort"][g.randi_range(0, 5)]
				it.yaw = snappedf(g.randf_range(-PI, PI), 1.0 / 64.0)
				it.look_t = snappedf(g.randf_range(0.0, 2.5), 1.0 / 64.0)
				it.cane = snappedf(g.randf_range(-0.5, 1.0), 1.0 / 64.0)
				if g.randf() < 0.3:
					it.heard.append({"t": m._now - snappedf(g.randf_range(0.0, 3.5), 1.0 / 64.0), "pos": _rand_pos(g, m), "kind": "creak"})
				var hl: Array = []
				for h in it.heard:
					hl.append([h.t, _vv(h.pos), h.kind])
				st.append([ip, it.st, it.yaw, it.look_t, it.cane, hl])
			var mv: Array = []
			for pid in pids:
				if m._its.has(pid):
					continue
				var p = m.game.players_by_peer[pid]
				if g.randf() < 0.5:
					p.global_position = _rand_pos(g, m)
				p.knocked = 0.0 if g.randf() < 0.9 else 1.0
				var hold := g.randf() < 0.2
				if hold and p.grab_target == null:
					var c = m.game.spawn("prop", p.global_position + Vector3(0, 0.5, 0), {"name": "Cookie"})
					c.set_meta("cookie", true)
					c.set_meta("grabbers", 1)
					m._cookies.append(c.eid)
					p.grab_target = c
				elif not hold and p.grab_target != null and g.randf() < 0.5:
					p.grab_target = null
				mv.append([pid, _vv(p.global_position), p.knocked, p.grab_target.eid if p.grab_target != null else 0])
			m.phase = "play" if g.randf() < 0.9 else "countdown"
			op = ["world", st, mv, m.phase]
			_drain(m)
		else:
			var pid: int = pids[g.randi_range(0, pids.size() - 1)]
			if g.randf() < 0.5 and not m._its.has(pid):
				var p = m.game.players_by_peer[pid]
				p.global_position = _q(p.global_position + Vector3(g.randf_range(-0.05, 0.05), 0, g.randf_range(-0.05, 0.05)))
			var d: Dictionary = m.bot_input(pid, t)
			var fr = null
			if not d.is_empty():
				fr = {"m": Cut.v2(d.get("m", Vector2.ZERO)), "r": Cut.v2(d.get("r", Vector2.ZERO)),
					"a": Cut.v3(d.get("a", Vector3(0, 0, -1))), "b": int(d.get("b", 0))}
			op = ["bot", pid, t, _vv(m.game.players_by_peer[pid].global_position)]
			ops.append(op)
			steps.append({"frame": fr, "brains": _brains(m)})
			continue
		ops.append(op)
		steps.append({"frame": null, "brains": _brains(m)})
	for pid in m.game.players_by_peer:
		m.game.players_by_peer[pid].grab_target = null
	return {"id": "bots#%d seed=%d its=%d raiders=%d lab=%s" % [sc, s, n_it, n_rd, lab],
		"in": {"seed": s, "its": n_it, "roster": roster, "kitchen_safe": ks, "lab": lab, "ops": ops}, "out": {"steps": steps}}


func _pstate(m) -> Dictionary:
	var noisy: Array = []
	for id in m._noisy:
		noisy.append([id, m._noisy[id].tipped, m._noisy[id].crash_t])
	var cats: Array = []
	for id in m._cats:
		var cs: Dictionary = m._cat_st[id]
		cats.append([id, cs.held, cs.thrown, float(cs.get("thrown_t", -1.0)), cs.hiss_t, cs.creak_t])
	var its: Array = []
	for pid in m._it:
		var s: Dictionary = m._it[pid]
		its.append([pid, s.st, s.t, s.scd, s.spin_yaw, s.resume, s.pings, s.heard.size()])
	return {"noisy": noisy, "cats": cats, "jolt_t": _pairs(m._jolt_t), "wrangler": _pairs(m.wrangler), "clumsy": _pairs(m.clumsy),
		"its": its, "now": m._now}


func _props(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var n_rd := g.randi_range(1, 6)
	var roster: Array = []
	m._x_every.append(10)
	m._its.append(10)
	_add_body(m, 10, _q(m.SEATS[0] + Vector3.UP), "Gran")
	for k in n_rd:
		var pid := 30 + k
		var pos := _rand_pos(g, m)
		m._x_every.append(pid)
		_add_body(m, pid, pos, "Kid%d" % k)
		roster.append([pid, _vv(pos)])
	m.round_left = 80.0
	m.setup_round(1)
	m._it[10].st = "nap"   # (awake enough to be startled)
	_drain(m)
	var ents: Array = []
	for k in g.randi_range(2, 7):
		var e = m.FakeProp.new()
		e.eid = 2000 + k
		e.global_position = _rand_pos(g, m)
		m.game.entities[e.eid] = e
		m._noisy[e.eid] = {"tipped": false, "crash_t": -10.0}
		ents.append([e.eid, "noisy", _vv(e.global_position)])
	for k in g.randi_range(0, 2):
		var e = m.FakeProp.new()
		e.eid = 2100 + k
		e.global_position = _rand_pos(g, m)
		e.set_meta("cat", true)
		m.game.entities[e.eid] = e
		m._cats.append(e.eid)
		m._cat_st[e.eid] = {"held": false, "thrown": false, "hiss_t": -10.0, "creak_t": 0.0}
		ents.append([e.eid, "cat", _vv(e.global_position)])
	var ops: Array = []
	var steps: Array = []
	for k in 160:
		var op: Array
		var dt := snappedf(g.randf_range(0.0, 0.4), 1.0 / 64.0)
		m._now += dt
		var ids: Array = m.game.entities.keys()
		var roll := g.randf()
		if roll < 0.12 and not ids.is_empty():
			var id: int = ids[g.randi_range(0, ids.size() - 1)]
			var dv := g.randf_range(0.0, 8.0)
			m.phase = "play" if g.randf() < 0.9 else "post"
			op = ["jolt", dt, id, dv, m.phase]
			m.on_prop_jolt(m.game.entities[id], dv)
		elif roll < 0.18 and not ids.is_empty():
			var id: int = ids[g.randi_range(0, ids.size() - 1)]
			var dollars := g.randf_range(-5.0, 40.0)
			var who := 30 + g.randi_range(0, n_rd - 1)
			m.phase = "play" if g.randf() < 0.9 else "post"
			op = ["damaged", dt, id, dollars, who, m.phase]
			m.on_prop_damaged(m.game.entities[id], dollars, who)
		elif roll < 0.2 and not ids.is_empty():
			var id: int = ids[g.randi_range(0, ids.size() - 1)]
			op = ["gone", dt, id]
			m.game.entities.erase(id)
		else:
			var moves: Array = []
			for id in ids:
				var e = m.game.entities[id]
				if g.randf() < 0.3:
					e.global_position = _rand_pos(g, m) if g.randf() < 0.3 else _q(e.global_position + Vector3(g.randf_range(-0.5, 0.5), 0, g.randf_range(-0.5, 0.5)))
				e.linear_velocity = _q(Vector3(g.randf_range(-3, 3), 0, g.randf_range(-3, 3)) * (1.0 if g.randf() < 0.5 else 0.1))
				var tilt := 0.0 if g.randf() < 0.6 else g.randf_range(0.0, PI)
				e.global_basis = Basis(Vector3.RIGHT, tilt)
				var up: float = e.global_basis.y.dot(Vector3.UP)
				e.set_meta("grabbers", 1 if g.randf() < 0.15 else 0)
				e.set_meta("last_toucher", 30 + g.randi_range(0, n_rd - 1) if g.randf() < 0.7 else (10 if g.randf() < 0.3 else 0))
				moves.append([id, _vv(e.global_position), _vv(e.linear_velocity), up, e.get_meta("grabbers"), e.get_meta("last_toucher")])
			var bodies: Array = []
			for pid in m.game.players_by_peer:
				if pid == 10:
					continue
				var p = m.game.players_by_peer[pid]
				if g.randf() < 0.3:
					p.global_position = _rand_pos(g, m)
				p.linear_velocity = _q(Vector3(g.randf_range(-4, 4), 0, g.randf_range(-4, 4)))
				bodies.append([pid, _vv(p.global_position), _vv(p.linear_velocity)])
			op = ["tick", dt, moves, bodies]
			m._tick_props()
		ops.append(op)
		steps.append({"calls": _drain(m), "state": _pstate(m)})
	return {"id": "props#%d raiders=%d" % [sc, n_rd], "in": {"roster": roster, "ents": ents, "ops": ops}, "out": {"steps": steps}}


func _session(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var s := 4400 + sc
	seed(s)
	var n_rd := g.randi_range(1, 9)
	var n_it := 2 if (n_rd >= 4 and g.randf() < 0.5) else 1
	var roster: Array = []
	for k in n_it:
		var pid := 10 + k
		var pos: Vector3 = _q(m.SEATS[k] + Vector3.UP)
		m._x_every.append(pid)
		m._its.append(pid)
		m.Net.players[pid] = {"name": "Gran%d" % k}
		_add_body(m, pid, pos, "Gran%d" % k)
		roster.append([pid, 0, "Gran%d" % k, _vv(pos)])
	for k in n_rd:
		var pid := 30 + k
		var kind := g.randi_range(0, 2) if k > 0 else 0   # 0 roster name + body name, 1 body name only, 2 no body
		var nm := "Kid%d" % g.randi_range(0, 99)
		var pos := _rand_pos(g, m)
		m._x_every.append(pid)
		if kind == 0:
			m.Net.players[pid] = {"name": nm}
		if kind != 2:
			_add_body(m, pid, pos, nm)
		roster.append([pid, kind, nm, _vv(pos)])
	var left0 := g.randf_range(14.0, 90.0)
	m.round_left = snappedf(left0, 1.0 / 64.0)
	m.setup_round(1)
	var ops: Array = []
	var steps: Array = []
	steps.append({"calls": _drain(m), "state": _state(m)})
	var nticks := g.randi_range(100, 200)
	var kinds: Array = m.NOISE.keys()
	for t in nticks:
		var op: Array
		var roll := g.randf()
		var pids: Array = m.game.players_by_peer.keys()
		if roll < 0.03:
			var a: int = pids[g.randi_range(0, pids.size() - 1)]
			var b: int = pids[g.randi_range(0, pids.size() - 1)]
			op = ["slap", a, b]
			m.on_slap(m.game.players_by_peer[a], m.game.players_by_peer[b])
		elif roll < 0.07:
			var kind: String = kinds[g.randi_range(0, kinds.size() - 1)]
			var pos := _rand_pos(g, m)
			var src: int = pids[g.randi_range(0, pids.size() - 1)] if g.randf() < 0.5 else 0
			op = ["noise", kind, _vv(pos), src]
			op.append(m._noise(kind, pos, src))
		elif roll < 0.08 and sc % 3 == 0:
			op = ["target", 1]
			m.target = 1
		elif roll < 0.085:
			op = ["phase", ["play", "play", "post"][g.randi_range(0, 2)]]
			m.phase = op[1]
		else:
			var dt := 1.0 / 60.0 if g.randf() < 0.6 else g.randf_range(0.05, 0.3)
			var moves: Array = []
			for pid in pids:
				var p = m.game.players_by_peer[pid]
				var np: Vector3 = p.global_position
				var is_gran: bool = m._its.has(pid)
				if not is_gran:
					if g.randf() < 0.05:
						np = _rand_pos(g, m)
					else:
						np = _q(np + Vector3(g.randf_range(-0.3, 0.3), 0, g.randf_range(-0.3, 0.3)))
				p.global_position = np
				var sp := 0.0 if g.randf() < 0.4 else g.randf_range(0.0, 8.0)
				var ang := g.randf_range(-PI, PI)
				p.linear_velocity = _q(Vector3(cos(ang) * sp, g.randf_range(-0.5, 0.5) if g.randf() < 0.85 else g.randf_range(-4, 4), sin(ang) * sp))
				p.knocked = snappedf(maxf(0.0, p.knocked - dt) if g.randf() < 0.95 else 0.0, 1.0 / 64.0)
				p.grounded = g.randf() < 0.85
				p.aim_flat = _q(Vector3(g.randf_range(-1, 1), 0, g.randf_range(-1, 1)))
				var voice := 0.0 if g.randf() < 0.8 else snappedf(g.randf_range(0.0, 0.3), 1.0 / 256.0)
				m._x_voice[pid] = voice
				var clear := g.randf() < 0.7
				m._x_clear[pid] = clear
				# what it holds: keep a live cookie mostly; else nothing / a body / a loose cookie
				var gt = p.grab_target
				if gt != null and gt.get("_x_dead"):
					gt = null
				var keep: bool = gt != null and not gt.has_meta("is_player") and g.randf() < 0.9
				if not keep:
					gt = null
					var gr := g.randf()
					if gr < 0.1 and pids.size() > 1:
						gt = m.game.players_by_peer[pids[g.randi_range(0, pids.size() - 1)]]
					elif gr < 0.18 and not m.game.entities.is_empty():
						var ek: Array = m.game.entities.keys()
						gt = m.game.entities[ek[g.randi_range(0, ek.size() - 1)]]
				p.grab_target = gt
				var b := 0
				var inp := {}
				if is_gran:
					b = [0, 0, 0, 1, 8, 8, 4, 12][g.randi_range(0, 7)]
					inp["a"] = _q(Vector3(g.randf_range(-1, 1), g.randf_range(-0.3, 0.1), g.randf_range(-1, 1)))
				elif g.randf() < 0.7:
					b = int(m.game.inputs.get(pid, {}).get("b", 0))
				else:
					b = [0, 0, 2, 2, 16, 18, 8][g.randi_range(0, 6)]
				inp["b"] = b
				m.game.inputs[pid] = inp
				moves.append([pid, _vv(np), _vv(p.linear_velocity), p.knocked, p.grounded, _vv(p.aim_flat), voice, clear,
					_gdesc(gt), b, _vv(inp["a"]) if inp.has("a") else null])
			# loose cookies drift (some land in the fort); held ones ride along; grabbers = holders
			var cks: Array = []
			for eid in m.game.entities:
				var c = m.game.entities[eid]
				var holders := 0
				for pid in pids:
					if m.game.players_by_peer[pid].grab_target == c:
						holders += 1
						c.global_position = m.game.players_by_peer[pid].global_position + Vector3(0, 0.5, 0)
				if holders == 0:
					if g.randf() < 0.04:
						c.global_position = m.FORT_C + Vector3(g.randf_range(-1.0, 1.0), 0.3, g.randf_range(-1.0, 1.0))
					else:
						c.global_position += Vector3(g.randf_range(-0.1, 0.1), 0, g.randf_range(-0.1, 0.1))
				c.global_position = _q(c.global_position)
				c.set_meta("grabbers", holders)
				cks.append([eid, _vv(c.global_position), holders])
			op = ["tick", dt, moves, cks]
			m._now += dt
			m.round_left -= dt
			m._it_inputs(dt)
			if m.phase == "play":
				m.round_tick(dt)
		ops.append(op)
		var st := {"calls": _drain(m)}
		for c in st.calls:
			if c[0] == "end":
				m.phase = "post"
		if op[0] != "tick" or t % 10 == 0 or t == nticks - 1:
			st["state"] = _state(m)
		steps.append(st)
	return {"id": "session#%d seed=%d its=%d raiders=%d" % [sc, s, n_it, n_rd],
		"in": {"seed": s, "round_left": m.round_left if false else snappedf(left0, 1.0 / 64.0), "roster": roster, "ops": ops},
		"out": {"steps": steps}}
