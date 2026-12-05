extends "res://scripts/modes/mode.gd"
## Control test lab. Not in the lobby. Run headless:
##   godot --headless --path . --fixed-fps 60 -- --host --mode=lab --lab=carry_cake
## Drives the host player with a scripted input timeline and prints feel metrics.
## Scenarios: turn, carry_box, carry_cake, carry_couch, slap, throw, drive, tape
## Grab overhaul (played like a real client: taps, wind-ups, camera aim):
##   grab_tap, place_stack, place_wall, throw_tap, throw_full, grab_pick, catch, grab_player, carry_party
## Grab overhaul phase A (human path through fake lag, one per bug row): scripts/modes/lab_hands.gd

const PlayerScript = preload("res://scripts/entities/player.gd")
const LabHands = preload("res://scripts/modes/lab_hands.gd")
var hands = null   # a phase A scenario (lab_hands.gd) runs instead of a timeline
const J := 1
const G := 2
const S := 4
const U := 8

var scenario := ""
var timeline: Array = []  # [seconds, Vector2 move, buttons, phase label]
var _t := 0.0
var _step := 0
var _step_t := 0.0
var me = null
var obj = null
var obj2 = null
var dummy = null
var m := {}  # metrics
var _start_pos := Vector3.ZERO
var _done := false
var me_party := false
var _picks: Array = []
var real := false        # send input like a real client ("r" stick + camera aim): hybrid grab, charged throws
var aim := Vector3(0, -0.35, -1).normalized()
var _was_held := false
var _pred := Vector3.INF
var _last_vy := 0.0


func _init() -> void:
	title = "LAB"
	spawn_center = Vector3(1.95, 1.3, 0)  # idx 0 lands at x=0
	allow_tape = true


func build_static() -> void:
	Build.box(self, Vector3(60, 1, 60), Vector3(0, -0.5, 0), GRASS)


func server_start() -> void:
	scenario = Net.lab
	if LabHands.has(scenario):
		hands = LabHands.new(self, scenario)
		return
	if scenario.begins_with("wbtn_") or scenario.begins_with("pad_"):
		return   # world-button labs (scripts/world_buttons_lab.gd) and pad_* (scripts/pad_lab.gd), run from mode.gd
	if scenario == "smooth_motion":
		return   # scripts/smooth_lab.gd drives it
	if scenario == "cam_block":   # scripts/cam_lab.gd: the camera stays out of collider-less scenery
		print("LAB cam_block %s" % JSON.stringify(load("res://scripts/cam_lab.gd").run(self)))
		_done = true
		get_tree().quit()
		return
	if scenario == "procgen_helpers":   # scripts/procgen/helpers_lab.gd: walk.gd, level_seed.gd, Seeded symmetry
		print("LAB procgen_helpers %s" % JSON.stringify(load("res://scripts/procgen/helpers_lab.gd").run(self)))
		_done = true
		get_tree().quit()
		return
	var up := Vector2(0, -1)
	var right := Vector2(1, 0)
	var left := Vector2(-1, 0)
	var down := Vector2(0, 1)
	var z := Vector2.ZERO
	match scenario:
		"turn":
			timeline = [[0.5, z, 0, "idle"], [1.0, right, 0, "right"], [1.0, left, 0, "left"], [1.0, down, 0, "down"], [1.5, up, 0, "up"], [1.5, z, 0, "stop"]]
		"carry_box", "carry_cake", "carry_couch":
			timeline = [[0.5, z, 0, "idle"], [0.5, z, G, "grab"], [2.5, up, G, "carry_up"], [1.5, right, G, "carry_right"], [2.5, down, G, "carry_down"], [1.5, z, 0, "drop"]]
		"slap":
			timeline = [[0.5, z, 0, "idle"], [0.1, z, S, "slap"], [1.5, z, 0, "after"]]
		"throw":
			timeline = [[0.5, z, 0, "idle"], [0.5, z, G, "grab"], [0.1, z, G | S, "throw"], [2.0, z, 0, "after"]]
		"drive":
			timeline = [[0.5, z, 0, "idle"], [0.1, z, U, "enter"], [0.3, z, 0, "seated"], [2.0, up, 0, "drive_up"], [1.5, right, 0, "drive_right"], [0.1, right, J, "boost"], [1.0, right, 0, "boosting"], [1.5, z, 0, "coast"], [0.1, z, U, "exit"], [1.0, z, 0, "out"]]
		"tape":
			timeline = [[0.5, z, 0, "idle"], [0.5, z, G, "grab"], [1.0, up, G, "push"], [0.1, z, G | U, "tape"], [0.5, z, G, "hold"], [2.0, down, G, "drag"], [1.0, z, 0, "drop"]]
		"grab_tap":
			real = true
			timeline = [[0.5, z, 0, "idle"], [0.12, z, G, "tap"], [1.5, up, 0, "carry_up"], [0.6, z, 0, "stop"], [0.12, z, G, "place"], [1.2, z, 0, "settle"]]
		"place_stack", "place_wall":
			real = true
			timeline = [[0.5, z, 0, "idle"], [0.12, z, G, "tap"], [0.8, z, 0, "aim"], [0.12, z, G, "place"], [1.2, z, 0, "settle"]]
		"throw_tap", "throw_full":
			real = true
			var wind := 0.05 if scenario == "throw_tap" else 0.8
			timeline = [[0.5, z, 0, "idle"], [0.12, z, G, "tap"], [0.5, z, 0, "hold"], [wind, z, S, "wind"], [2.5, z, 0, "fly"]]
		"grab_pick":
			real = true
			timeline = [[0.5, z, 0, "idle"], [0.4, z, 0, "pick_left"], [0.4, z, 0, "pick_mid"], [0.4, z, 0, "pick_top"], [0.4, z, 0, "pick_right"], [0.4, z, 0, "pick_far"]]
		"catch":
			real = true
			timeline = [[0.3, z, 0, "idle"], [1.2, z, G, "catch"], [0.3, z, 0, "after"]]
		"grab_player":
			real = true
			# People are hold-to-hang-on (a tap would let go): keep grab down, wind up with it held.
			timeline = [[0.5, z, 0, "idle"], [0.12, z, G, "tap"], [1.0, z, G, "hold"], [0.7, z, G | S, "wind"], [2.0, z, 0, "fly"]]
		"carry_party":
			real = true
			me_party = true
			timeline = [[0.5, z, 0, "idle"], [0.12, z, G, "tap"], [2.5, up, 0, "carry_up"], [1.5, right, 0, "carry_right"], [2.5, down, 0, "carry_down"], [0.5, z, 0, "stop"]]
		_:
			push_error("Unknown lab scenario '%s'" % scenario)


func on_player_spawned(p) -> void:
	if p.peer_id != 1:
		return
	if hands != null:
		me = p
		hands.spawned(p)
		return
	me = p
	match scenario:
		"carry_box", "throw":
			obj = game.spawn("prop", Vector3(0, 0.26, -1.1), {"size": Vector3(0.5, 0.5, 0.5), "mass": 8.0, "value": 40, "fragility": 1.0, "color": WOOD})
		"carry_cake":
			obj = game.spawn("prop", Vector3(0, 0.05, -1.25), {"parts": [
				{"size": Vector3(1.2, 0.08, 1.2), "color": WHITE},
				{"shape": "cyl", "radius": 0.5, "height": 0.35, "offset": Vector3(0, 0.215, 0), "color": WHITE},
				{"shape": "cyl", "radius": 0.38, "height": 0.3, "offset": Vector3(0, 0.54, 0), "color": WHITE},
				{"shape": "cyl", "radius": 0.25, "height": 0.28, "offset": Vector3(0, 0.83, 0), "color": WHITE},
			], "mass": 20.0, "value": 1500, "fragility": 2.5})
		"carry_couch":
			obj = game.spawn("prop", Vector3(0, 0.23, -1.0), {"parts": [
				{"size": Vector3(2.0, 0.45, 0.9), "color": Color.RED},
				{"size": Vector3(2.0, 0.5, 0.2), "offset": Vector3(0, 0.45, 0.35), "color": Color.RED},
			], "mass": 45.0, "value": 300, "fragility": 0.8})
		"slap":
			dummy = game.spawn("player", Vector3(0, 1.3, -1.0), {"peer": 999, "name": "Dummy", "color": Color.GRAY})
		"drive":
			obj = game.spawn("vehicle", Vector3(1.2, 0.7, 0), {"kind": "cart"})
		"tape":
			obj = game.spawn("prop", Vector3(0, 0.26, -1.1), {"size": Vector3(0.5, 0.5, 0.5), "mass": 8.0, "color": WOOD})
			obj2 = game.spawn("prop", Vector3(0, 0.26, -2.0), {"size": Vector3(0.5, 0.5, 0.5), "mass": 8.0, "color": WOOD})
		"grab_tap", "throw_tap", "throw_full":
			obj = game.spawn("prop", Vector3(0, 0.26, -1.1), {"size": Vector3(0.5, 0.5, 0.5), "mass": 8.0, "value": 40, "fragility": 1.0, "color": WOOD})
		"place_stack":
			obj = game.spawn("prop", Vector3(0, 0.26, -1.1), {"size": Vector3(0.5, 0.5, 0.5), "mass": 8.0, "color": WOOD})
			obj2 = game.spawn("prop", Vector3(0, 0.3, -2.6), {"size": Vector3(0.8, 0.6, 0.8), "mass": 30.0, "color": Color.SLATE_GRAY})
		"place_wall":
			obj = game.spawn("prop", Vector3(0, 0.26, -1.1), {"size": Vector3(0.5, 0.5, 0.5), "mass": 8.0, "color": WOOD})
			Build.box(self, Vector3(4, 2, 0.3), Vector3(0, 1, -3.0), Color.LIGHT_GRAY)
		"grab_pick":
			for x in [-1.0, 0.0, 1.0]:
				_picks.append(game.spawn("prop", Vector3(x, 0.26, -1.4), {"size": Vector3(0.5, 0.5, 0.5), "mass": 8.0, "color": WOOD}))
			_picks.append(game.spawn("prop", Vector3(0, 0.77, -1.4), {"size": Vector3(0.5, 0.5, 0.5), "mass": 8.0, "color": Color.RED}))
			_picks.append(game.spawn("prop", Vector3(0.3, 0.26, -2.7), {"size": Vector3(0.5, 0.5, 0.5), "mass": 8.0, "color": Color.BLUE}))
		"catch":
			obj = game.spawn("prop", Vector3(0, 1.2, -4.5), {"size": Vector3(0.4, 0.4, 0.4), "mass": 3.0, "color": WOOD, "gravity": 0.0, "vel": Vector3(0, 0, 8.0)})
		"grab_player":
			dummy = game.spawn("player", Vector3(0, 1.3, -1.7), {"peer": 999, "name": "Dummy", "color": Color.GRAY})
		"carry_party":
			obj = game.spawn("prop", Vector3(0, 0.17, -1.1), {"size": Vector3(0.75, 0.32, 0.45), "mass": 25.0, "friction": 1.0, "color": Color(0.72, 0.62, 0.42)})
	_start_pos = p.global_position
	PlayerScript.party_strength = me_party


func server_tick(dt: float) -> void:
	if hands != null:
		hands.tick(dt)
		return
	if me == null or _done or scenario.begins_with("wbtn_") or scenario.begins_with("pad_") or scenario == "smooth_motion":
		return
	if _step >= timeline.size():
		_report()
		return
	var st: Array = timeline[_step]
	if real:
		game.inputs[1] = {"m": st[1], "r": st[1], "a": _aim_for(st[3]), "b": st[2]}
	else:
		game.inputs[1] = {"m": st[1], "b": st[2]}
	_measure(st[3], dt)
	_t += dt
	_step_t += dt
	if _step_t >= st[0]:
		_step += 1
		_step_t = 0.0


## Camera aim for each phase of the grab-overhaul labs (eye = player centre + 0.5 m).
func _aim_for(phase: String) -> Vector3:
	var eye: Vector3 = me.global_position + Vector3.UP * 0.5
	var at = null
	match scenario:
		"grab_tap", "carry_party":
			if phase == "carry_right":
				return Vector3(1, -0.35, 0).normalized()
			if phase == "carry_down":
				return Vector3(0, -0.35, 1).normalized()
			if phase in ["stop", "place", "settle"]:
				return Vector3(0, -0.6, -1).normalized()
		"place_stack":
			if phase != "idle" and phase != "tap":
				at = obj2.global_position + Vector3.UP * 0.3
		"place_wall":
			if phase != "idle" and phase != "tap":
				at = Vector3(0, 0.8, -2.85)
		"throw_tap", "throw_full":
			return Vector3(0, -0.15, -1).normalized()
		"grab_pick":
			var i: int = ["pick_left", "pick_mid", "pick_top", "pick_right", "pick_far"].find(phase)
			if i >= 0:
				at = [_picks[0], _picks[1], _picks[3], _picks[2], _picks[4]][i].global_position
		"catch":
			at = obj.global_position if is_instance_valid(obj) else null
		"grab_player":
			at = dummy.global_position
	if at != null:
		return ((at as Vector3) - eye).normalized()
	return aim


func _facing_err(dir: Vector2) -> float:
	var fwd: Vector3 = -me.global_basis.z
	fwd.y = 0
	return rad_to_deg(fwd.normalized().angle_to(Vector3(dir.x, 0, dir.y)))


func _mx(k: String, v: float) -> void:
	m[k] = maxf(m.get(k, -1e9), v)


func _measure(phase: String, dt: float) -> void:
	var st: Array = timeline[_step]
	var hv: Vector3 = me.linear_velocity
	hv.y = 0
	if me.knocked > 0:
		m["knocked_s"] = m.get("knocked_s", 0.0) + dt
	_mx("max_tilt_player", rad_to_deg(me.global_basis.y.angle_to(Vector3.UP)))
	match scenario:
		"turn":
			_mx("max_speed", hv.length())
			if phase in ["right", "left", "down", "up"]:
				var key: String = "turn_ms_" + phase
				if not m.has(key) and _facing_err(st[1]) < 15.0:
					m[key] = int(_step_t * 1000)
			if phase == "stop":
				if _step_t < dt * 1.5:
					m["_stop_from"] = me.global_position
				m["slide_m"] = snappedf((me.global_position - m["_stop_from"]).length(), 0.01)
		"carry_box", "carry_cake", "carry_couch":
			if phase.begins_with("carry"):
				m["frames"] = m.get("frames", 0) + 1
				if me.grab_target == obj:
					m["held_frames"] = m.get("held_frames", 0) + 1
					_mx("obj_max_tilt", rad_to_deg(obj.global_basis.y.angle_to(Vector3.UP)))
					var hold: Vector3 = me._hold_point(obj, obj.to_global(me.grab_local))   # where the hands pull it (player.gd)
					m["lag_sum"] = m.get("lag_sum", 0.0) + obj.to_global(me.grab_local).distance_to(hold)
				_mx("speed_carrying", hv.length())
			if phase == "carry_right" and _step_t > 1.0:
				var rel: float = rad_to_deg(absf(wrapf(obj.global_basis.get_euler().y - me.global_basis.get_euler().y, -PI, PI)))
				m["obj_yaw_vs_player_deg"] = snappedf(rel, 1)
			m["obj_health"] = snappedf(obj.health, 0.01) if is_instance_valid(obj) else 0.0
			m["obj_dist_moved"] = snappedf(obj.global_position.distance_to(Vector3(0, 0, -1.1)), 0.1) if is_instance_valid(obj) else -1.0
		"slap":
			if dummy:
				_mx("dummy_knocked", 1.0 if dummy.knocked > 0 else 0.0)
				m["dummy_pushed_m"] = snappedf(dummy.global_position.distance_to(Vector3(0, 1.3, -1.0)), 0.01)
		"throw":
			if is_instance_valid(obj):
				_mx("obj_throw_dist", Vector2(obj.global_position.x, obj.global_position.z).distance_to(Vector2(0, -1.1)))
				m["was_held_before_throw"] = m.get("was_held_before_throw", false) or me.grab_target == obj
		"drive":
			if phase == "seated":
				m["seated"] = me.vehicle == obj
			if phase.begins_with("drive") or phase == "boosting":
				_mx("speed_" + ("boost" if phase == "boosting" else "drive"), Vector2(obj.linear_velocity.x, obj.linear_velocity.z).length())
				if phase == "drive_right" and not m.has("turn_ms_right"):
					var f: Vector3 = -obj.global_basis.z
					f.y = 0
					if rad_to_deg(f.normalized().angle_to(Vector3.RIGHT)) < 15.0:
						m["turn_ms_right"] = int(_step_t * 1000)
			if phase == "out":
				m["exited"] = me.vehicle == null
				m["player_upright_after_exit"] = rad_to_deg(me.global_basis.y.angle_to(Vector3.UP)) < 30.0
		"grab_tap", "carry_party":
			if phase.begins_with("carry"):
				m["frames"] = m.get("frames", 0) + 1
				if me.grab_target == obj:
					m["held_frames"] = m.get("held_frames", 0) + 1
					_mx("obj_max_tilt", rad_to_deg(obj.global_basis.y.angle_to(Vector3.UP)))
					var hold: Vector3 = me._hold_point(obj, obj.to_global(me.grab_local))   # where the hands pull it (player.gd)
					m["lag_sum"] = m.get("lag_sum", 0.0) + obj.to_global(me.grab_local).distance_to(hold)
					m["sag_sum"] = m.get("sag_sum", 0.0) + (hold.y - obj.to_global(me.grab_local).y)
				_mx("speed_carrying", hv.length())
			if phase == "stop" and _step_t + dt >= st[0]:
				var pl: Dictionary = me.place_plan()
				m["ghost_ok"] = pl.get("ok", false)
				if not pl.get("ok", false):
					m["ghost_why"] = pl.get("why", "")
				if me.grab_target == obj:
					var gp: Vector3 = obj.to_global(me.grab_local)
					m["grip_m"] = snappedf(gp.distance_to(me._hold_point(obj, gp)), 0.01)
				if not pl.is_empty():
					_pred = pl.xf.origin
			if phase == "place":
				m["kept_after_tap"] = m.get("kept_after_tap", true)
			if phase == "settle" and _step_t >= 0.1 and not m.has("placed"):
				m["placed"] = me.grab_target == null   # (a tap places when grab comes back up)
			if phase == "settle" and _step_t + dt >= st[0]:
				m["place_err_m"] = snappedf(obj.global_position.distance_to(_pred), 0.01) if _pred != Vector3.INF else -1.0
				m["obj_tilt_after"] = snappedf(rad_to_deg(obj.global_basis.y.angle_to(Vector3.UP)), 0.1)
				m["obj_health"] = snappedf(obj.health, 0.01)
			if phase == "stop" and scenario == "carry_party":
				m["kept_after_tap"] = me.grab_target == obj
		"place_stack", "place_wall":
			if phase == "aim":
				m["held"] = me.grab_target == obj
				var pl: Dictionary = me.place_plan()
				m["ghost_ok"] = pl.get("ok", false)
				if not pl.is_empty():
					_pred = pl.xf.origin
			if phase == "settle" and _step_t + dt >= st[0]:
				m["place_err_m"] = snappedf(obj.global_position.distance_to(_pred), 0.01)
				m["obj_tilt_after"] = snappedf(rad_to_deg(obj.global_basis.y.angle_to(Vector3.UP)), 0.1)
				if scenario == "place_stack":
					m["stacked"] = obj.global_position.y > obj2.global_position.y + 0.4
					m["stack_offset_m"] = snappedf(Vector2(obj.global_position.x - obj2.global_position.x, obj.global_position.z - obj2.global_position.z).length(), 0.01)
				else:
					m["in_front_of_wall"] = obj.global_position.z > -2.85 + 0.2 and obj.global_position.y < 0.4
					m["dist_from_player_m"] = snappedf(Vector2(obj.global_position.x - me.global_position.x, obj.global_position.z - me.global_position.z).length(), 0.01)
		"throw_tap", "throw_full":
			if phase == "hold":
				m["kept_after_tap"] = me.grab_target == obj
			if me.grab_target == obj:
				_was_held = true
			elif _was_held and _pred == Vector3.INF:
				_pred = me.throw_landing(obj.global_position, obj.linear_velocity, obj)
				m["thrown_at_s"] = snappedf(_t, 0.01)
			# First touch-down: its fall stops suddenly.
			var vy: float = obj.linear_velocity.y
			var hit_ground: bool = _pred != Vector3.INF and _t > float(m["thrown_at_s"]) + 0.1 and _last_vy < -1.0 and vy - _last_vy > 1.0
			_last_vy = vy
			if hit_ground and not m.has("land_err_m"):
				m["land_err_m"] = snappedf(Vector2(obj.global_position.x - _pred.x, obj.global_position.z - _pred.z).length(), 0.01)
				m["throw_dist_m"] = snappedf(Vector2(obj.global_position.x, obj.global_position.z).distance_to(Vector2(0, -1.1)), 0.01)
				m["obj_health"] = snappedf(obj.health, 0.01)
		"grab_pick":
			var want := {"pick_left": 0, "pick_mid": 1, "pick_top": 3, "pick_right": 2, "pick_far": 4}
			if want.has(phase) and _step_t + dt >= st[0]:
				var ok: bool = me.grab_cand == _picks[want[phase]]
				m["picked_" + phase.substr(5)] = ok
				m["picks_ok"] = m.get("picks_ok", 0) + (1 if ok else 0)
		"catch":
			if is_instance_valid(obj):
				m["caught"] = m.get("caught", false) or me.grab_target == obj
				if me.grab_target == obj and not m.has("caught_at_m"):
					m["caught_at_m"] = snappedf(obj.global_position.distance_to(me.global_position), 0.01)
		"grab_player":
			if phase == "hold":
				m["holding_dummy"] = me.grab_target == dummy
			if phase == "fly":
				_mx("dummy_thrown_m", Vector2(dummy.global_position.x, dummy.global_position.z).distance_to(Vector2(0, -1.7)))
				m["dummy_knocked"] = m.get("dummy_knocked", false) or dummy.knocked > 0
		"tape":
			if phase == "hold":
				m["joints"] = _count_joints()
			if phase == "drag" and _step_t > 1.5:
				m["box2_followed_m"] = snappedf(obj2.global_position.distance_to(Vector3(0, 0.26, -2.0)), 0.1)
				m["boxes_gap"] = snappedf(obj.global_position.distance_to(obj2.global_position), 0.01)


func _count_joints() -> int:
	var n := 0
	for c in get_children():
		if c is Generic6DOFJoint3D:
			n += 1
	return n


func _report() -> void:
	_done = true
	if m.has("frames"):
		m["held_pct"] = int(100.0 * m.get("held_frames", 0) / maxf(1.0, m["frames"]))
		m["avg_lag_m"] = snappedf(m.get("lag_sum", 0.0) / maxf(1.0, m.get("held_frames", 1)), 0.01)
		if m.has("sag_sum"):
			m["avg_sag_m"] = snappedf(m["sag_sum"] / maxf(1.0, m.get("held_frames", 1)), 0.01)
			m.erase("sag_sum")
		m.erase("lag_sum")
		m.erase("frames")
		m.erase("held_frames")
	m.erase("_stop_from")
	for k in m:
		if m[k] is float:
			m[k] = snappedf(m[k], 0.01)
	print("LAB %s %s" % [scenario, JSON.stringify(m)])
	get_tree().quit()


## Grab hooks (player.gd): counted for the phase A labs.
func on_grab(_p, _t) -> void:
	if hands != null:
		hands.hooks.grab += 1


func on_release(_p, _t, thrown: bool) -> void:
	if hands != null:
		hands.hooks.release += 1
		if thrown:
			hands.hooks.thrown += 1


func on_catch(_p, _t) -> void:
	if hands != null:
		hands.hooks.catch += 1


func is_over() -> bool:
	return false
