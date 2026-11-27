extends "res://scripts/modes/mode.gd"
## Control test lab. Not in the lobby. Run headless:
##   godot --headless --path . --fixed-fps 60 -- --host --mode=lab --lab=carry_cake
## Drives the host player with a scripted input timeline and prints feel metrics.
## Scenarios: turn, carry_box, carry_cake, carry_couch, slap, throw, drive, tape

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


func _init() -> void:
	title = "LAB"
	spawn_center = Vector3(1.95, 1.3, 0)  # idx 0 lands at x=0
	allow_tape = true


func build_static() -> void:
	Build.box(self, Vector3(60, 1, 60), Vector3(0, -0.5, 0), GRASS)


func server_start() -> void:
	scenario = Net.lab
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
		_:
			push_error("Unknown lab scenario '%s'" % scenario)


func on_player_spawned(p) -> void:
	if p.peer_id != 1:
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
	_start_pos = p.global_position


func server_tick(dt: float) -> void:
	if me == null or _done:
		return
	if _step >= timeline.size():
		_report()
		return
	var st: Array = timeline[_step]
	game.inputs[1] = {"m": st[1], "b": st[2]}
	_measure(st[3], dt)
	_t += dt
	_step_t += dt
	if _step_t >= st[0]:
		_step += 1
		_step_t = 0.0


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
					var hold: Vector3 = me.global_position + me.facing * 0.9 + Vector3.UP * 0.45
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
		m.erase("lag_sum")
		m.erase("frames")
		m.erase("held_frames")
	m.erase("_stop_from")
	for k in m:
		if m[k] is float:
			m[k] = snappedf(m[k], 0.01)
	print("LAB %s %s" % [scenario, JSON.stringify(m)])
	get_tree().quit()


func is_over() -> bool:
	return false
