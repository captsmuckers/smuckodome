extends RefCounted
## Shared by the Critter Court rules exporters (cc_rules.gd: groups A1-A4, cc_animals.gd: groups B1-B6; port/PHASE4.md
## P4-CC-01 / P4-CC-06). Not an area (the leading "_").
##
## Builds ONE flat script from the real games/critter_court/game.gd (+ the mode.gd helpers it calls) with fakes for the
## engine side: player bodies (FakeP), props (FakeP is also used for nothing else; balls, Pete, cows are FakeProp),
## `game`, `Net`, the round_mode bits, a scripted ray (the rocket ray at game.gd:1110: the fake intersects the floor
## and the cover spheres; every query and its answer is logged, the C# test replays the answers) and a tiny driver
## physics (_x_step) that moves bodies between ticks. Engine calls are logged in order (m._x_log).
## snap(m) is the full rules state the C# side rebuilds (CcSnap in the tests); diff(a, b) keeps what changed.

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://games/critter_court/game.gd"
const SRC := "games/critter_court/game.gd"

const CONSTS := ["SIZES", "EDGE_Z", "R_SPEED", "R_G", "R_LIFE", "R_RAD", "ELEV_BIAS", "ASSIST_DEG", "ASSIST_RANGE", "RELOAD",
	"CARRY_MAX", "MAG", "REFILL_T", "START_AMMO", "BEHIND_K", "INNER", "OUTER", "SPLASH_V", "JUMP_V", "GOLD_K", "GOLD_X",
	"CATCH_WIN", "CATCH_ANG", "DIVE_CD", "DIVE_LOW", "PROTECT", "START_PROT", "BEAT", "PEN", "PEN_Y", "MUD_R", "ROUND_TIME",
	"OT_T", "SHRINK_AT", "SHRINK_EVERY", "PEN_MIN", "MUD_T", "CREDIT_T", "DENY_T", "TUBE_T", "FLY_T", "ALONE_T", "PETE_ID",
	"PETE_SHOVE", "BAL_R", "STALE_T", "STALE_RATE", "OUT_T", "SHOVE_K", "BASE_SPEED", "ANIMAL_R", "ANIMAL_H", "DASH_V",
	"DASH_T", "BEE_V", "HOVER_T", "CLOUD_T", "CLOUD_R", "DIZZY_T", "PECK_GAP", "PECK_R", "PECK_V", "PECK_LAST", "FLAP_V",
	"FLAPS", "CHARGE_T", "GOAT_V", "SHELL_MAX", "SHELL_POP", "SHELL_BOUNCE", "SLIME_T", "WEB_V", "WEB_RANGE", "WEB_ROOT",
	"YANK_V", "CLING_T", "FLOP_DROP", "PIG_SHOVE", "WAVE_R", "WAVE_V", "BALL_R", "BALL_MASS", "BALL_KICK", "BALL_BACK",
	"BALL_HIT_MAX", "HORN_V", "SKUNK_PUSH", "BOT_NAMES", "BOT_ERR", "BOT_ERR_M", "BOT_GAP", "BOT_LINE", "BOT_MIN_D", "EVENTS",
	"EVENT_NAMES", "EVENT_AT", "EVENT_T", "JET_LEN", "VOICES", "Animals"]
const VARS := ["size_i", "ps", "rockets", "_rid", "golds", "covers", "level_seed", "_clock", "_round_t", "_raw", "_rprev",
	"_press", "_dirty", "feed", "turned", "my_bots", "_bt", "_last_human_called", "zookeeper", "butterfingers",
	"shield_holder", "shield_taken", "friendly_fire", "catches", "rocket_jumps", "shots", "round_lengths", "catches_total",
	"comebacks_total", "repeat_rolls", "comeback_kid", "cc_ot", "_ot_turned", "ot_rounds", "clouds", "webs", "slime", "pete",
	"pete_st", "_alone_t", "_last_out", "_pen_t", "apex", "denied", "self_falls", "came_back", "pen_outs", "petes", "balls",
	"_ball_hit", "_bot", "event", "_event_t", "_event_done", "_rain_left", "_rain_cd", "cows", "_cow_hit", "events_seen",
	"soaked", "trampled", "_plat_shape"]
const FUNCS := [
	# A1 court
	"size_of", "court_cz", "side", "_size_for", "tube_point", "_team_goal", "spawn_data", "spawn_point", "round_spawn",
	"home_dir", "_fresh_state", "_ensure", "_solo_lab", "humans_of", "_check_win", "timeout_winners", "_pen_r", "_pen_warn",
	"_drop_point", "_ladder_point", "pname_of", "round_lines", "hud",
	# A2 fire
	"_refill_q", "_give_rocket", "_tick_golds", "aim_dir", "lob_dir", "_muzzle", "_cands", "_fire", "launch", "_axis",
	"_seg_seg_dist", "_hit_body",
	# A3 hit side
	"_tick_rockets", "_catch", "explode", "_shove_splash", "_turn", "_roll", "_animal_pool", "_stats_of",
	# A4 round flow
	"setup_round", "round_tick", "end_round", "_filter_inputs", "_tick_players", "_to_pen", "_make_animal", "_make_human",
	# B1 animal kit
	"_animal_move", "_animal_buttons", "_attacks_allowed", "_home_pull", "_fighters", "_team_of_body", "_bpos", "_enemies",
	"_nearest_enemy", "_contact", "_in_front", "_near",
	# B2
	"_tick_animal",
	# B3
	"_shove", "_fell_in_mud", "_ringout", "_comeback", "_fire_back", "_tick_landing", "_give_ball", "_drop_ball", "_tick_balls",
	# B4
	"_tick_pen", "_tick_pete", "_spawn_pete", "_drive_pete", "on_player_fell",
	# B5
	"_event_reset", "_tick_event", "_jet_origin", "_jet_angle", "_spawn_cows", "_cow_parts", "_tick_cows", "voice_fx", "_feed",
	"_announce_feed", "extra_results", "_pack", "_unpack", "_sync", "unstuck_point", "unstuck_allowed", "Audio_at_all",
	# B6
	"bot_input", "_court_bot", "_pen_bot"]

const SHIMS := """
class FakeShape:
	var shape = "capsule"   # (a real shape: set_meta("cc_shape", null) would remove the meta)


class FakeP:
	var peer_id := 0
	var pname := ""
	var team := 0
	var global_position := Vector3.ZERO
	var global_basis := Basis()
	var global_rotation := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var angular_velocity := Vector3.ZERO
	var aim := Vector3(0, 0, -1)
	var aim_flat := Vector3(0, 0, -1)
	var facing := Vector3(0, 0, -1)
	var knocked := 0.0
	var mass := 60.0
	var vehicle = null
	var grab_target = null
	var grounded := true
	var collision_mask := 3
	var eliminated := false
	var axis_lock_angular_x := false
	var axis_lock_angular_z := false
	var shape_node := FakeShape.new()
	var _x_log: Array = []
	var global_transform: Transform3D:
		get:
			return Transform3D(global_basis, global_position)
		set(v):
			global_basis = v.basis
			global_position = v.origin
	func get_rid() -> RID:
		return RID()
	func knock(t: float) -> void:
		knocked = maxf(knocked, t)
		_x_log.append(["knock", peer_id, t])
		_release()
	func _release() -> void:
		if grab_target != null:
			_x_log.append(["release", peer_id])
		grab_target = null
	func apply_central_impulse(v: Vector3) -> void:
		_x_log.append(["imp", peer_id, [v.x, v.y, v.z]])


class FakeProp:
	var eid := 0
	var kind := ""
	var global_position := Vector3.ZERO
	var global_rotation := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var angular_velocity := Vector3.ZERO
	var mass := 1.0
	var _x_dyn := true
	var _x_log: Array = []
	func apply_central_impulse(v: Vector3) -> void:
		_x_log.append(["pimp", eid, [v.x, v.y, v.z]])
	func apply_central_force(f: Vector3) -> void:
		_x_log.append(["force", eid, [f.x, f.y, f.z]])
	func apply_impulse(v: Vector3, at: Vector3) -> void:
		_x_log.append(["pimp_at", eid, [v.x, v.y, v.z], [at.x, at.y, at.z]])


class FakeNet:
	var players := {}
	var lab := ""
	var dedicated := true
	var peers := {}
	func is_peer(pid: int) -> bool:
		return peers.has(pid)
	func is_bot(pid: int) -> bool:
		return bool(players.get(pid, {}).get("bot", false))


class FakeGame:
	var players_by_peer := {}
	var inputs := {}
	var entities := {}
	var _eid := 1000
	var _x_log: Array = []
	func announce(text: String, big := false) -> void:
		_x_log.append(["say", text, big])
	func fx(k: String, p: Vector3, s := 1.0) -> void:
		_x_log.append(["gfx", k, [p.x, p.y, p.z], s])
	func spawn(kind: String, at, data: Dictionary):
		var pr := FakeProp.new()
		_eid += 1
		pr.eid = _eid
		pr._x_log = _x_log
		var pos: Vector3 = at.origin if at is Transform3D else at
		pr.global_position = pos
		var yaw: float = at.basis.get_euler().y if at is Transform3D else 0.0
		pr.global_rotation = Vector3.ZERO   # (engine-owned: the engine writes the real yaw into the next tick's world rows)
		pr.mass = float(data.get("mass", 1.0))
		pr.kind = "pete" if data.has("status") else ("cow" if pr.mass == 300.0 else "ball")
		entities[pr.eid] = pr
		# (the yaw logged to 1/1000 in (-pi, pi]: get_euler gives -pi for a half turn, the C# side passes +pi)
		_x_log.append(["spawn", pr.kind, pr.eid, [pos.x, pos.y, pos.z], snappedf(wrapf(yaw, -PI + 0.001, PI + 0.001), 0.001)])
		return pr
	func despawn(id) -> void:
		entities.erase(id)
		_x_log.append(["despawn", id])


var Net: FakeNet = FakeNet.new()
var game = FakeGame.new()
var phase := "play"
var round_left := 75.0
var round_n := 1
var round_time := 75.0
var teams := {}
var team_plan := {}
var _x_end_log: Array = []
var _x_rays: Array = []      # [pos, radius, collider] spheres the scripted ray can hit (cover props, players)
var _x_floor := 0.0


func _x_log_add(e: Array) -> void:
	game._x_log.append(e)


static func _x_j(v):
	if v is Vector3:
		return [v.x, v.y, v.z]
	if v is Vector2:
		return [v.x, v.y]
	if v is Color:
		return [v.r, v.g, v.b, v.a]
	if v is Array:
		var o: Array = []
		for x in v:
			o.append(_x_j(x))
		return o
	if v is Dictionary:
		var d := {}
		for k in v:
			d[k] = _x_j(v[k])
		return d
	return v


func _fx_all(method: String, args: Array) -> void:
	_x_log_add(["fx", method, _x_j(args)])


func respawn(p, where = null) -> void:
	p.global_transform = Transform3D(Basis(), where)
	p.linear_velocity = Vector3.ZERO
	p.angular_velocity = Vector3.ZERO
	_x_log_add(["respawn", p.peer_id, [where.x, where.y, where.z]])


func reset_prop(prop, pos: Vector3) -> void:
	prop.global_position = pos
	prop.global_rotation = Vector3.ZERO
	prop.linear_velocity = Vector3.ZERO
	prop.angular_velocity = Vector3.ZERO
	_x_log_add(["reset_prop", prop.eid, [pos.x, pos.y, pos.z]])


func _x_end(winners: Array) -> void:
	_x_log_add(["end", winners.duplicate()])


func _lay_cover() -> void:
	_x_log_add(["lay_cover"])


func _grounded(p) -> bool:
	return p.grounded


func _shape_node(p) -> FakeShape:
	return p.shape_node


func _x_iid(b) -> int:
	return b.peer_id if b.has_meta("is_player") else 1000000 + int(b.eid)


func court_name() -> String:
	return "COURT %d" % level_seed


func _x_base_unstuck(_p) -> Vector3:
	return Vector3(0, -99, 0)


func _lab_rocket_tick(_dt: float) -> void:
	pass


func _lab_pen_tick(_dt: float) -> void:
	pass


func _lab_balance_tick(_dt: float) -> void:
	pass


func _lab_reload_tick(_dt: float) -> void:
	pass


func _lab_ui_tick(_dt: float) -> void:
	pass


## The rocket ray (game.gd:1110, collision mask 1, the shooter excluded): the first of the floor plane (y = _x_floor)
## and the scripted spheres along from -> to. {} = no hit; else {"position", "collider"} (collider null = static).
func _x_ray(from: Vector3, to: Vector3, by: int) -> Dictionary:
	var best := 2.0
	var hit := {}
	var d := to - from
	if from.y >= _x_floor and to.y < _x_floor and absf(d.y) > 1e-6:
		var t := (from.y - _x_floor) / (from.y - to.y)
		best = t
		hit = {"position": from + d * t, "collider": null}
	for s in _x_rays:
		var c = s[2]
		if c != null and c.has_meta("is_player") and c.peer_id == by:
			continue
		var cp := Geometry3D.get_closest_point_to_segment(s[0], from, to)
		if cp.distance_to(s[0]) < float(s[1]):
			var t2 := 0.0 if d.length() < 1e-6 else (cp - from).length() / d.length()
			if t2 < best:
				best = t2
				hit = {"position": cp, "collider": c}
	var res = null
	if not hit.is_empty():
		var c = hit["collider"]
		var hp: Vector3 = hit["position"]
		if c == null:
			res = ["static", 0, [hp.x, hp.y, hp.z], null, false]
		elif c.has_meta("is_player"):
			res = ["player", c.peer_id, [hp.x, hp.y, hp.z], null, false]
		else:
			res = ["prop", c.eid, [hp.x, hp.y, hp.z], [c.global_position.x, c.global_position.y, c.global_position.z], bool(c._x_dyn)]
	_x_log_add(["ray", [from.x, from.y, from.z], [to.x, to.y, to.z], by, res])
	return hit
"""

const SWAPS := {
	"_tick_rockets": [
		["var space := get_world_3d().direct_space_state", "var space = null"],
		["var rq := PhysicsRayQueryParameters3D.create(pos, nxt)", "var hit := _x_ray(pos, nxt, int(r[\"by\"]))"],
		["if r[\"rid\"] is RID and (r[\"rid\"] as RID).is_valid():", "if false:"],
		["rq.exclude = [r[\"rid\"]]", "pass"],
		["rq.collision_mask = 1", "pass"],
		["var hit := space.intersect_ray(rq)", "pass"],
		["if c is RigidBody3D and not c.freeze:", "if c != null and c.get(\"_x_dyn\") == true:"]],
	"_tick_balls": [["e.get_instance_id()", "_x_iid(e)"]],
	"_solo_lab": [["static func _solo_lab()", "func _solo_lab()"]],
	"end_round": [["super(winners)", "_x_end(winners)"]],
	"pname_of": [["return super(pid)", "return _mode_pname_of(pid)"]],
	"hud": [["var h := super()", "var h := {}"]],
	"unstuck_point": [["return super(p)", "return _x_base_unstuck(p)"]],
}


static func build():
	var c = Cut.new()
	var body: String = c.cut(PATH, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS, "swaps": SWAPS})
	var mode_src: String = c.cut("res://scripts/modes/mode.gd", {"consts": ["TEAM_NAMES", "TEAM_COLORS"],
		"vars": ["awarded", "award_detail"],
		"funcs": ["players", "pname_of", "team_of", "team_ids", "team_players", "team_spawn_data", "award", "top_of", "note",
			"is_bot_id"], "rename": {"pname_of": "_mode_pname_of"}})
	return c.build("_cc_src", ["extends RefCounted", SHIMS, body, mode_src])


# ------------------------------------------------------------------ the driver

## A fresh rules instance (lab "" unless given).
static func make(S, lab := ""):
	var m = S.new()
	m.Net.lab = lab
	return m


static func add_body(m, pid: int, team: int, pos: Vector3, nm := ""):
	var p = m.FakeP.new()
	p.peer_id = pid
	p.pname = nm if nm != "" else "Kid%d" % pid
	p.team = team
	p.global_position = pos
	p._x_log = m.game._x_log
	p.set_meta("is_player", true)
	m.game.players_by_peer[pid] = p
	m.teams[pid] = team
	return p


## Driver physics between ticks (NOT the engine's: just enough to keep bodies moving plausibly). Its results go into
## the next op's input, so the C# side never runs it.
static func step(m, dt: float, g: RandomNumberGenerator) -> void:
	for pid in m.game.players_by_peer:
		var p = m.game.players_by_peer[pid]
		var inp: Dictionary = m.game.inputs.get(pid, {})
		var mv: Vector2 = inp.get("m", Vector2.ZERO)
		var a = inp.get("a")
		if a is Vector3 and (a as Vector3).length() > 0.1:
			p.aim = (a as Vector3).normalized()
			var fl := Vector3(p.aim.x, 0, p.aim.z)
			if fl.length() > 0.05:
				p.aim_flat = fl.normalized()
		if p.knocked <= 0.0 and mv.length() > 0.05:
			var want := Vector3(mv.x, 0, mv.y) * 5.5
			p.linear_velocity.x = lerpf(p.linear_velocity.x, want.x, 0.3)
			p.linear_velocity.z = lerpf(p.linear_velocity.z, want.z, 0.3)
			p.facing = Vector3(mv.x, 0, mv.y).normalized()
		else:
			p.linear_velocity.x *= 0.9
			p.linear_velocity.z *= 0.9
		if (int(inp.get("b", 0)) & 1) and p.grounded:
			p.linear_velocity.y = 5.0
		p.linear_velocity.y -= 9.8 * dt
		p.global_position += p.linear_velocity * dt
		var floor_y := 1.0
		var pr := Vector2(p.global_position.x - m.PEN.x, p.global_position.z - m.PEN.z).length()
		if p.global_position.z < m.EDGE_Z - 1.0:
			floor_y = m.PEN_Y + 0.5 if pr < m._pen_r() else 0.5
			if pr < m._pen_r() and p.global_position.y < m.PEN_Y - 0.2:
				floor_y = 0.5   # (fell off the side: stays in the mud)
		if p.global_position.y <= floor_y:
			p.global_position.y = floor_y
			p.linear_velocity.y = maxf(p.linear_velocity.y, 0.0)
			p.grounded = true
		else:
			p.grounded = p.global_position.y < floor_y + 0.05
		p.knocked = maxf(0.0, p.knocked - dt)
		p.global_position = (p.global_position * 64.0).round() / 64.0
		p.linear_velocity = (p.linear_velocity * 64.0).round() / 64.0
		if g.randf() < 0.01:
			p.grab_target = null
	for eid in m.game.entities:
		var e = m.game.entities[eid]
		e.linear_velocity.y -= 9.8 * dt
		e.global_position += e.linear_velocity * dt
		var fy: float = (m.PEN_Y + 0.4) if Vector2(e.global_position.x - m.PEN.x, e.global_position.z - m.PEN.z).length() < m._pen_r() + 0.3 and e.global_position.z < m.EDGE_Z else 0.5
		if e.global_position.y < fy and e.global_position.y > fy - 0.6:
			e.global_position.y = fy
			e.linear_velocity.y = 0.0
		e.linear_velocity.x *= 0.95
		e.linear_velocity.z *= 0.95
		e.global_position = (e.global_position * 64.0).round() / 64.0
		e.linear_velocity = (e.linear_velocity * 64.0).round() / 64.0


## One body as an op input row (everything the engine owns): [pos, vel, aim, aim_flat, facing, knocked, grounded,
## grab (0 none, pid, -1 a prop), basis y, rotation y, in a vehicle].
static func body_row(p) -> Array:
	var g = p.grab_target
	var gd := 0
	if g != null:
		gd = g.peer_id if g.has_meta("is_player") else -1
	return [Cut.v3(p.global_position), Cut.v3(p.linear_velocity), Cut.v3(p.aim), Cut.v3(p.aim_flat), Cut.v3(p.facing),
		p.knocked, p.grounded, gd, Cut.v3(p.global_basis.y), p.global_rotation.y, p.vehicle != null]


## A prop (ball, Pete, cow) as an op input row: [pos, vel, rotation y].
static func prop_row(e) -> Array:
	return [Cut.v3(e.global_position), Cut.v3(e.linear_velocity), e.global_rotation.y]


## The engine-owned world before a tick: {"b": {pid: body_row}, "p": {eid: prop_row}}.
static func world(m) -> Dictionary:
	var bs := {}
	for pid in m.game.players_by_peer:
		bs[str(pid)] = body_row(m.game.players_by_peer[pid])
	var es := {}
	for eid in m.game.entities:
		es[str(eid)] = prop_row(m.game.entities[eid])
	return {"b": bs, "p": es}


## What the rules may change on bodies and props: {"b": {pid: row}, "p": {eid: row}}.
static func bsnap(m) -> Dictionary:
	var bodies := {}
	for pid in m.game.players_by_peer:
		var p = m.game.players_by_peer[pid]
		var g = p.grab_target
		bodies[str(pid)] = [Cut.v3(p.global_position), Cut.v3(p.linear_velocity), Cut.v3(p.angular_velocity), p.knocked, p.mass,
			p.collision_mask, p.eliminated, 0 if g == null else (g.peer_id if g.has_meta("is_player") else -1), Cut.v3(p.global_basis.y),
			p.axis_lock_angular_x, p.axis_lock_angular_z, p.has_meta("cc_shape"), p.has_meta("feel_off"), Cut.v3(p.facing)]
	var props := {}
	for eid in m.game.entities:
		var e = m.game.entities[eid]
		props[str(eid)] = [Cut.v3(e.global_position), Cut.v3(e.linear_velocity), Cut.v3(e.angular_velocity), e.global_rotation.y]
	return {"b": bodies, "p": props}


static func inp_row(pid: int, d: Dictionary) -> Array:
	var a = d.get("a")
	return [pid, Cut.v2(d.get("m", Vector2.ZERO)), int(d.get("b", 0)), Cut.v3(a) if a is Vector3 else null, d.has("_f")]


static func _st_row(st: Dictionary) -> Array:
	var b = st.get("ball")
	return [st.form, st.kind, st.cone, st.tube, st.spare, st.gold, st.reload, st.prot, st.beat, st.grab_t, st.dive_cd, st.dive_t,
		st.refill, st.last_kind, st.in_pen, st.last_shove, st.last_shove_t, st.mud_t, st.out_t, st.ticket, st.launch_t, st.land_t,
		st.flying, st.root_t, st.dizzy_t, st.charge_t, Cut.v3(st.charge_dir), st.charge_v, st.charge_k, st.wind, st.dash_t,
		Cut.v3(st.dash_dir), st.shell, st.shell_t, st.atk_cd, st.flaps, st.hover, st.cling, st.flop, st.peck_n, st.peck_t,
		st.denied_t, st.yank_by, st.slime_t, b.eid if b != null else null, st.ball_t, st.get("refill_q"), st.get("ff_by"),
		st.get("ff_t"), st.get("slime_drop")]


static func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out


static func _bid(b):
	if b == null:
		return null
	return b.peer_id if b.has_meta("is_player") else 1000000 + int(b.eid)


## Everything the rules own, as the C# CcSnap builds it.
static func snap(m) -> Dictionary:
	var ps := {}
	for pid in m.ps:
		ps[str(pid)] = _st_row(m.ps[pid])
	var rk := {}
	for r in m.rockets:
		rk[str(r.id)] = [Cut.v3(r.pos), Cut.v3(r.vel), r.team, r.by, r.t, r.gold, r.get("soft", false)]
	var gl: Array = []
	for g in m.golds:
		gl.append([Cut.v3(g[0]), g[1]])
	var cl: Array = []
	for c in m.clouds:
		cl.append([Cut.v3(c.pos), c.t, c.team, c.by])
	var wb: Array = []
	for w in m.webs:
		wb.append([w.id, Cut.v3(w.pos), Cut.v3(w.vel), w.t, w.by, w.team])
	var sl: Array = []
	for s in m.slime:
		sl.append([Cut.v3(s[0]), s[1], s[2]])
	var inputs := {}
	for pid in m.game.inputs:
		var d: Dictionary = m.game.inputs[pid]
		inputs[str(pid)] = [Cut.v2(d.get("m", Vector2.ZERO)), int(d.get("b", 0)), d.has("_f")]
	var press := {}
	for pid in m._press:
		press[str(pid)] = [m._press[pid], m._rprev.get(pid)]
	var bots := {}
	for pid in m._bot:
		var bs: Dictionary = m._bot[pid]
		var seen: Array = []
		for rid in bs.seen:
			var pl: Dictionary = bs.seen[rid]
			seen.append([rid, pl.react, pl.catch, pl.err])
		bots[str(pid)] = [bs.dodge_t, bs.catch_t, bs.strafe, bs.next_fire, seen, bs.get("last_b"), bs.get("wind_goal")]
	var pst = null
	if not m.pete_st.is_empty():
		var q: Dictionary = m.pete_st
		pst = [q.last_shove, q.last_shove_t, q.mud_t, q.cd, q.dead_t, q.dead_cd, q.root_t, q.yank_by]
	return {
		"ps": ps, "rockets": rk, "golds": gl, "feed": m.feed.duplicate(true),
		"clouds": cl, "webs": wb, "slime": sl, "inputs": inputs, "press": press, "bots": bots,
		"pete": m.pete.eid if m.pete != null else null, "pete_st": pst, "balls": _pairs(m.balls), "ball_hit": _pairs(m._ball_hit),
		"cows": m.cows.map(func(c): return c.eid), "cow_hit": _pairs(m._cow_hit),
		"event": [m.event, m._event_t, m._event_done, m._rain_left, m._rain_cd, m.events_seen.duplicate()],
		"misc": [m._clock, m._round_t, m._pen_t, m._alone_t, m._last_out, m._rid, m._dirty, m.cc_ot, m._ot_turned.duplicate(),
			m.ot_rounds, m._last_human_called.duplicate(), m.phase, m.round_left, m.turned.duplicate(), m.size_i, m.round_n],
		"stats": [_pairs(m.zookeeper), _pairs(m.butterfingers), _pairs(m.shield_holder), _pairs(m.shield_taken),
			_pairs(m.friendly_fire), _pairs(m.catches), _pairs(m.rocket_jumps), m.shots, m.round_lengths.duplicate(), m.catches_total,
			m.comebacks_total, m.repeat_rolls, _pairs(m.comeback_kid), _pairs(m.apex), _pairs(m.denied), _pairs(m.self_falls),
			_pairs(m.came_back), m.pen_outs, m.petes, _pairs(m.soaked), _pairs(m.trampled)],
		"teams": _pairs(m.teams),
	}


static func _js(v) -> String:
	return JSON.stringify(v, "", false, true)


## One row against its last value: the new row (no last one / another length), null (no change) or
## ["~", index, value, index, value, ...] (the fields that changed).
static func rdiff(a, b):
	if a == null or not (a is Array) or not (b is Array) or a.size() != b.size():
		return b
	var o: Array = ["~"]
	for i in b.size():
		if _js(a[i]) != _js(b[i]):
			o.append(i)
			o.append(b[i])
	return o if o.size() > 1 else null


## A dictionary of rows against its last value: {key: rdiff} for the changed keys, "gone" for removed ones.
static func ddiff(pa: Dictionary, pb: Dictionary) -> Dictionary:
	var sub := {}
	for kk in pb:
		if not pa.has(kk):
			sub[kk] = pb[kk]
		else:
			var r = rdiff(pa[kk], pb[kk])
			if r != null:
				sub[kk] = r
	for kk in pa:
		if not pb.has(kk):
			sub[kk] = "gone"
	return sub


const ROWS := ["ps", "inputs", "bots", "b", "p", "rockets", "press"]
const FLAT := ["misc", "event", "stats"]


## The keys of b that differ from a (top level; the row dictionaries in ROWS per entry and field).
static func diff(a: Dictionary, b: Dictionary) -> Dictionary:
	var out := {}
	for k in b:
		if k in ROWS:
			var sub := ddiff(a.get(k, {}), b[k])
			if not sub.is_empty():
				out[k] = sub
		elif k in FLAT and a.has(k):
			var r = rdiff(a[k], b[k])
			if r != null:
				out[k] = r
		elif not a.has(k) or _js(a[k]) != _js(b[k]):
			out[k] = b[k]
	return out


## Breaks the reference cycles (bodies holding each other) so nothing leaks at exit.
static func cleanup(m) -> void:
	for pid in m.game.players_by_peer:
		m.game.players_by_peer[pid].grab_target = null


## Takes the calls logged since the last take.
static func take(m) -> Array:
	var out: Array = m.game._x_log.duplicate(true)
	m.game._x_log.clear()
	return out


# ------------------------------------------------------------------ session recorder
## rec_new(m, g) after the set-up; rec_op(rec, op, f, move_dt) per op: the driver moves the world (move_dt > 0), the
## op gets the world rows that changed since the last op ended ("w"), f runs the rules, the step records the engine
## calls and what changed in snap(m).

static func rec_new(m, g) -> Dictionary:
	take(m)
	var s := snap(m)
	return {"m": m, "g": g, "ops": [], "steps": [], "prev": s, "s0": s, "w0": world(m), "b0": bsnap(m), "wpost": world(m)}


## A step: {"calls": the engine calls, "d": diff(snap before, snap after), "bd": diff(bsnap before, bsnap after) (only
## what the rules did to bodies and props this op)}. The op's "w": diff(world after the last op, world now).
static func rec_op(rec: Dictionary, o: Dictionary, f: Callable, move_dt := 0.0) -> void:
	var m = rec.m
	if move_dt > 0.0:
		step(m, move_dt, rec.g)
	var wd := diff(rec.wpost, world(m))
	if not wd.is_empty():
		o["w"] = wd
	var b0 := bsnap(m)
	f.call()
	var s := snap(m)
	var st := {"calls": take(m), "d": diff(rec.prev, s)}
	var bd := diff(b0, bsnap(m))
	if not bd.is_empty():
		st["bd"] = bd
	rec.steps.append(st)
	rec.prev = s
	rec.wpost = world(m)
	rec.ops.append(o)


## Sets raw inputs for this op (game.inputs, as the network would) and returns the op's "in" rows.
static func set_inputs(m, rows: Array) -> Array:
	for r in rows:
		var d := {"m": Vector2(r[1][0], r[1][1]), "b": int(r[2])}
		if r[3] != null:
			d["a"] = Vector3(r[3][0], r[3][1], r[3][2])
		m.game.inputs[r[0]] = d
	return rows
