extends RefCounted
## Grab overhaul phase A labs (docs/briefs/fable_grab_review_answer.md, changes 1-6), run by lab.gd.
## They play the HUMAN path: input with "r" (so player.gd's `scripted` is false), the press counters
## and press lengths a real client sends (scripts/press_track.gd), the camera origin "o", and they go
## through the same fake-lag queue as --fake-lag (scripts/fake_lag.gd).
##   grab_lag_0 / grab_lag_60 / grab_lag_120   200 tap-grabs (80-250 ms) at each preset: all must be kept
##   red_tap        100 taps on a red ghost (behind a fence) at 120,25,2: zero releases
##   throw_lag      20 throws with a 0.4 s wind-up at 120,25,2: landing spread under 0.15 m
##   carry_size     walking speed with a 1 m box vs a 0.2 m box of the same mass: within 5 %
##   carry_class    carry by weight class (change 7, real multiplayer strength): walking speed light > medium >
##                  (sprint only speeds up a light one)
##                  heavy > too heavy; a 2 kg box back within 5 cm of the hands in under 0.4 s after a 90
##                  degree turn; a 35 kg box carried alone stays 0.3 m+ off the floor; a 60 kg one drags
##   aim_origin     100 random camera poses: the ghost sits under the screen centre (within 10 px)
##   bug_teleport bug_cocarry bug_fence bug_sprint bug_lob bug_windup bug_grip bug_player: one per bug row
##   shot_cand shot_red shot_drop   (never end) set up the crosshair screenshots
## Every scenario prints one "LAB <name> {...}" line with "pass": true/false.

const FakeLag = preload("res://scripts/fake_lag.gd")
const PressTrack = preload("res://scripts/press_track.gd")
const PlayerScript = preload("res://scripts/entities/player.gd")
const G := 2
const S := 4
const J := 1
const SPRINT := 16
const SCENARIOS := ["grab_lag_0", "grab_lag_60", "grab_lag_120", "red_tap", "throw_lag", "carry_size", "aim_origin",
	"bug_teleport", "bug_cocarry", "bug_fence", "bug_sprint", "bug_lob", "bug_windup", "bug_grip", "bug_player",
	"shot_cand", "shot_red", "shot_drop", "aim_reach", "shot_aim", "carry_class"]
const WOOD := Color(0.55, 0.38, 0.22)
const CamRig = preload("res://scripts/camera_rig.gd")
const Aim = preload("res://scripts/aim.gd")
## aim_reach (aim overhaul: look up, throws arc to the crosshair): real human throws of a basketball
## (input "r" + camera origin "o" + aim, from a camera pose camera_rig.gd can make: CamRig.view) at
## targets up high and far off, straight ahead (-Z). [name, distance m, height m, wind-up frames, hoop?]
## Hoops: the ball must drop through the rim plane within HOOP_OK of the centre (no rim collider).
## Others: a 0.5 m static box; the ball must come within BOX_OK of its centre.
const REACH := [
	["hoop_3.05m_at_5m", 5.0, 3.05, 40, true],
	["hoop_3.05m_at_5m_half_windup", 5.0, 3.05, 22, true],
	["hoop_3.05m_at_7m", 7.0, 3.05, 40, true],
	["box_5m_high_at_8m", 8.0, 5.0, 40, false],
	["box_7m_high_at_6m", 6.0, 7.0, 40, false],
	["box_2m_high_at_12m", 12.0, 2.0, 40, false],
	["box_3m_high_at_15m", 15.0, 3.0, 40, false],
	["ground_at_10m", 10.0, 0.0, 40, false],
]
const HOOP_OK := 0.3
const BOX_OK := 0.6
const BALL := {"name": "ball", "shape": "sphere", "radius": 0.19, "color": Color(0.95, 0.5, 0.15), "mass": 0.6,
	"bounce": 0.3, "friction": 0.8, "damp": 0.05, "fragility": 0.0}

var lab          # the lab mode (scripts/modes/lab.gd)
var game
var scenario := ""
var me = null
var obj = null
var obj2 = null
var dummy = null
var m := {}
var hooks := {"grab": 0, "release": 0, "thrown": 0, "catch": 0}
var line = null              # fake-lag queue for our input (null = no lag)
var press := PressTrack.new()
var legacy_client := false   # send like an old client: no press counters / lengths / camera origin
var rng := RandomNumberGenerator.new()
var _last_in := {}
var _t := 0.0
var _ph := "start"
var _ph_t := 0.0
var _ph_n := 0
var _trial := 0
var _set := 0
var _n := 0
var _want := 0
var _done := false
var _list: Array = []
var _v_last := 0.0
var _was := false
var _mark := 0.0


static func has(s: String) -> bool:
	return s in SCENARIOS


func _init(l, s: String) -> void:
	lab = l
	game = l.game
	scenario = s
	rng.seed = 7
	var preset := ""
	if s.ends_with("_60"):
		preset = "60,10,1"
	elif s.ends_with("_120") or s in ["red_tap", "throw_lag"]:
		preset = "120,25,2"
	var lag = FakeLag.parse(preset)
	if lag != null:
		lag.rng.seed = 11
		line = FakeLag.Line.new(lag, 2)   # a whole round trip of jitter on the way in: the harsh case
	m["preset"] = preset if preset != "" else "0,0,0"
	if s in ["bug_teleport", "carry_class"]:
		PlayerScript.party_strength = true   # real multiplayer strength: one player can't lift 100 kg


func _box(pos: Vector3, size: float, mass: float, extra := {}) -> Node3D:
	var d := {"size": Vector3.ONE * size, "mass": mass, "color": WOOD, "fragility": 0.0}
	d.merge(extra, true)
	return game.spawn("prop", pos, d)


func spawned(p) -> void:
	me = p
	match scenario:
		"grab_lag_0", "grab_lag_60", "grab_lag_120", "throw_lag", "aim_origin", "bug_windup", "bug_grip", "shot_drop", "shot_cand":
			obj = _box(Vector3(0, 0.26, -1.1), 0.5, 8.0)
		"red_tap", "bug_fence", "shot_red":
			obj = _box(Vector3(0, 0.21, -0.9), 0.4, 4.0)
			Build.box(lab, Vector3(4, 1.0, 0.1), Vector3(0, 0.5, -1.75), Color(0.75, 0.7, 0.6))   # a fence
		"carry_size":
			obj = _box(Vector3(0, 0.11, -0.8), 0.2, 6.0)
			obj2 = _box(Vector3(10, 0.5, 0), 1.0, 6.0)
		"bug_teleport":
			obj = game.spawn("prop", Vector3(0, 0.41, -1.5), {"size": Vector3(2.0, 0.8, 0.9), "mass": 100.0, "color": Color.RED, "fragility": 0.0})
		"bug_cocarry":
			obj = _box(Vector3(0, 0.31, -1.25), 0.6, 10.0)
			dummy = game.spawn("player", Vector3(0, 1.3, -2.1), {"peer": 999, "name": "Friend", "color": Color.GRAY})
		"bug_sprint":
			obj = _box(Vector3(0, 0.16, -7.0), 0.3, 3.0)
		"bug_lob":
			obj = _box(Vector3(0, 1.1, -3.0), 0.3, 1.0, {"gravity": 0.0, "vel": Vector3(0, 0, 3.5)})
		"bug_player":
			dummy = game.spawn("player", Vector3(0, 1.3, -1.5), {"peer": 999, "name": "Dummy", "color": Color.GRAY})
		"aim_reach", "shot_aim":
			obj = game.spawn("prop", Vector3(0, 1.0, -0.9), BALL)
			if scenario == "shot_aim":   # a hoop up ahead to look up at (--pitch=12 for the screenshot)
				Build.box(lab, Vector3(0.15, 3.9, 0.15), Vector3(0, 1.95, -6.2), Color(0.3, 0.3, 0.33))
				Build.box(lab, Vector3(1.8, 1.1, 0.08), Vector3(0, 3.5, -5.6), Color(0.97, 0.97, 0.97))
				var rim := MeshInstance3D.new()
				var tm := TorusMesh.new()
				tm.inner_radius = 0.47
				tm.outer_radius = 0.53
				rim.mesh = tm
				rim.material_override = Build.mat(Color(0.95, 0.45, 0.1))
				rim.position = Vector3(0, 3.05, -5.0)
				lab.add_child(rim)
				Aim.add_target(lab, Vector3(0, 3.25, -5.0), 0.8, true)


const Build = preload("res://scripts/build.gd")


# ------------------------------------------------------------------ input, the way a real client sends it

func _eye() -> Vector3:
	return me.global_position + Vector3.UP * 0.5


func _aim_at(p: Vector3) -> Vector3:
	return (p - _eye()).normalized()


func _send(mv: Vector2, a: Vector3, b: int, o = null) -> void:
	press.step(b)
	var d := {"m": mv, "r": mv, "a": a, "b": b}
	if not legacy_client:
		d["pc"] = press.packed_pc()
		d["gd"] = press.gd
		d["td"] = press.td
		if o != null:
			d["o"] = o
	if line != null:
		line.push(d, _t)
		var got = line.pop(_t)
		if got != null:
			_last_in = got
	else:
		_last_in = d
	game.inputs[1] = _last_in


func _idle_dummy() -> void:
	if dummy != null:
		game.inputs[999] = {"m": Vector2.ZERO, "r": Vector2.ZERO, "a": Vector3(0, -0.35, 1).normalized(), "b": 0}


func _reset_body(b, pos: Vector3) -> void:
	b.global_transform = Transform3D(Basis(), pos)
	b.linear_velocity = Vector3.ZERO
	b.angular_velocity = Vector3.ZERO
	if b.get("last_v") != null:
		b.last_v = Vector3.ZERO


func _reset_me() -> void:
	if me.grab_target != null:
		me._release()
	_reset_body(me, Vector3(0, 1.3, 0))
	me.facing = Vector3(0, 0, -1)


## A camera high behind you: its ray goes over the fence (your chest can't see past it).
func _over_fence_cam() -> Vector3:
	return me.global_position + Vector3(0, 3.7, 2.0)


func _at(t0: float, dt: float) -> bool:
	return _t >= t0 and _t - dt < t0


func _in(t0: float, t1: float) -> bool:
	return _t >= t0 and _t < t1


func _phase(p: String) -> void:
	_ph = p
	_ph_t = 0.0
	_ph_n = -1   # (tick() counts this tick: the first tick of the new phase is 0)


# ------------------------------------------------------------------ the scenarios

func tick(dt: float) -> void:
	if me == null or _done:
		return
	_idle_dummy()
	match scenario:
		"grab_lag_0", "grab_lag_60", "grab_lag_120":
			_grab_lag(dt)
		"red_tap":
			_red_tap(dt)
		"throw_lag":
			_throw_lag(dt)
		"carry_size":
			_carry_size(dt)
		"carry_class":
			_carry_class(dt)
		"aim_origin":
			_aim_origin(dt)
		"shot_cand", "shot_red", "shot_drop", "shot_aim":
			_shot(dt)
		"aim_reach":
			_aim_reach(dt)
		_:
			_bug(dt)
	_t += dt
	_ph_t += dt
	_ph_n += 1


func _report(ok: bool) -> void:
	_done = true
	m["pass"] = ok
	m["hooks"] = hooks
	for k in m:
		if m[k] is float:
			m[k] = snappedf(m[k], 0.001)
	print("LAB %s %s" % [scenario, JSON.stringify(m)])
	lab.get_tree().quit()


## 200 tap-grabs (80-250 ms), then 40 one-to-three-frame taps, then 40 of those from an "old client"
## (1-3 frame taps without press counters or lengths: what the server would do without them).
func _grab_lag(dt: float) -> void:
	var sets := [[200, false, false], [40, true, false], [40, true, true]]   # [trials, micro taps, old client]
	if _set >= sets.size():
		m["kept"] = "%d/200" % int(m.get("_k0", 0))
		m["micro_kept"] = "%d/40" % int(m.get("_k1", 0))
		m["old_client_micro_kept"] = "%d/40" % int(m.get("_k2", 0))
		var ok: bool = int(m.get("_k0", 0)) == 200 and int(m.get("_k1", 0)) == 40
		for k in ["_k0", "_k1", "_k2"]:
			m.erase(k)
		_report(ok)
		return
	var cur: Array = sets[_set]
	legacy_client = cur[2]
	var a := _aim_at(obj.global_position)
	match _ph:
		"start":
			_reset_me()
			_reset_body(obj, Vector3(0, 0.26, -1.1))
			_want = rng.randi_range(1, 3) if cur[1] else int(round(rng.randf_range(0.08, 0.25) * 60.0))
			_phase("settle")
			_send(Vector2.ZERO, a, 0)
		"settle":
			_send(Vector2.ZERO, a, 0)
			if _ph_t >= 0.15:
				_phase("press")
		"press":
			_send(Vector2.ZERO, a, G)
			if _ph_n + 1 >= _want:
				_phase("wait")
		"wait":
			_send(Vector2.ZERO, a, 0)
			if _ph_t >= 0.4:
				if me.grab_target == obj and me.grab_mode == 3:
					m["_k%d" % _set] = int(m.get("_k%d" % _set, 0)) + 1
				_trial += 1
				if _trial >= int(cur[0]):
					_trial = 0
					_set += 1
				_phase("start")


## Hold a box in front of a fence and tap grab 100 times while aiming past the fence: always red
## ("Blocked"), so nothing may ever leave your hands.
func _red_tap(dt: float) -> void:
	var o := _over_fence_cam()
	var a := (Vector3(0, 0, -2.9) - o).normalized()
	if _ph == "start":
		me._grab(obj)
		_phase("settle")
	if me.grab_target != obj:
		m["releases"] = int(m.get("releases", 0)) + 1
		me._grab(obj)   # (count it, then carry on)
	m["min_z"] = minf(float(m.get("min_z", 0.0)), obj.global_position.z)
	match _ph:
		"settle":
			_send(Vector2.ZERO, a, 0, o)
			if _ph_t >= 1.0:
				_mark = me.fb_n
				_phase("gap")
		"gap":
			_send(Vector2.ZERO, a, 0, o)
			if _ph_t >= 0.3:
				if _trial >= 100:
					m["bonks"] = me.fb_n - int(_mark)
					m["why"] = str(me._plan.get("why", ""))
					m["releases"] = int(m.get("releases", 0))
					_report(int(m["releases"]) == 0 and float(m["min_z"]) > -1.7 and int(m["bonks"]) >= 95)
					return
				_want = int(round(rng.randf_range(0.08, 0.25) * 60.0))
				_trial += 1
				_phase("press")
		"press":
			_send(Vector2.ZERO, a, G, o)
			if _ph_n + 1 >= _want:
				_phase("gap")


## 20 throws with exactly 24 frames (0.4 s) of wind-up, then 20 from an old client (no "td").
func _throw_lag(dt: float) -> void:
	var a := Vector3(0, -0.15, -1).normalized()
	match _ph:
		"start":
			legacy_client = _set == 1
			_reset_me()
			_reset_body(obj, Vector3(0, 1.0, -0.9))
			me._grab(obj)
			_phase("settle")
			_send(Vector2.ZERO, a, 0)
		"settle":
			_send(Vector2.ZERO, a, 0)
			if _ph_t >= 0.9:
				_phase("wind")
		"wind":
			_send(Vector2.ZERO, a, S)
			if _ph_n + 1 >= 24:
				_phase("fly")
				_was = false
				_v_last = 0.0
		"fly":
			_send(Vector2.ZERO, a, 0)
			var vy: float = obj.linear_velocity.y
			if me.grab_target == null:
				_was = true
			if _was and _ph_t > 0.2 and _v_last < -1.0 and vy - _v_last > 1.0 or _ph_t > 3.0:
				_list.append(Vector2(obj.global_position.x, obj.global_position.z).length())
				_trial += 1
				if _trial >= 20:
					var lo: float = _list.min()
					var hi: float = _list.max()
					m["spread_m" if _set == 0 else "old_client_spread_m"] = hi - lo
					m["dist_m" if _set == 0 else "old_client_dist_m"] = (lo + hi) * 0.5
					_list.clear()
					_trial = 0
					_set += 1
					if _set >= 2:
						_report(float(m["spread_m"]) < 0.15)
						return
				_phase("start")
			_v_last = vy


## Speed while carrying a 0.2 m and a 1 m box (both 6 kg), walking forwards and backwards.
func _carry_size(dt: float) -> void:
	var runs := [[obj, Vector2(0, -1), "small_fwd"], [obj2, Vector2(0, -1), "big_fwd"], [obj, Vector2(0, 1), "small_back"], [obj2, Vector2(0, 1), "big_back"]]
	var a := Vector3(0, -0.35, -1).normalized()
	if _set >= runs.size():
		var f := float(m["big_fwd"]) / maxf(0.01, float(m["small_fwd"]))
		var bk := float(m["big_back"]) / maxf(0.01, float(m["small_back"]))
		m["ratio_fwd"] = f
		m["ratio_back"] = bk
		_report(absf(f - 1.0) < 0.05 and absf(bk - 1.0) < 0.05)
		return
	var r: Array = runs[_set]
	var o = r[0]
	match _ph:
		"start":
			_reset_me()
			_reset_body(obj, Vector3(10, 0.5, 0))
			_reset_body(obj2, Vector3(-10, 0.5, 0))
			var sz: float = PlayerScript.local_box(o).size.z
			_reset_body(o, Vector3(0, 0.75, -(0.6 + sz * 0.5)))
			me._grab(o)
			_list.clear()
			_phase("settle")
			_send(Vector2.ZERO, a, 0)
		"settle":
			_send(Vector2.ZERO, a, 0)
			if _ph_t >= 0.8:
				_phase("walk")
		"walk":
			_send(r[1], a, 0)
			if _ph_t >= 1.5:
				var hv: Vector3 = me.linear_velocity
				_list.append(Vector2(hv.x, hv.z).length())
			if _ph_t >= 3.0:
				var s := 0.0
				for v in _list:
					s += v
				m[r[2]] = s / maxf(1.0, _list.size())
				m[r[2] + "_held"] = me.grab_target == o
				_set += 1
				_phase("start")


## Carry by weight class: one 0.5 m box at a time (2, 15, 35, 60 kg), real multiplayer strength (420 N).
## Each: grab, settle, turn 90 degrees (light box: time back to within 5 cm of the hold point), walk 2.5 s
## (mean speed of the last 1.5 s, lowest bottom of the box, how far it went).
const CLASS_RUNS := [["light", 2.0, 0], ["medium", 15.0, 0], ["heavy", 35.0, 0], ["over", 60.0, 0], ["light_sprint", 2.0, SPRINT], ["medium_sprint", 15.0, SPRINT]]

func _carry_class(dt: float) -> void:
	if _set >= CLASS_RUNS.size():
		var ok: bool = float(m["light_speed"]) > float(m["medium_speed"]) + 0.2 and float(m["medium_speed"]) > float(m["heavy_speed"]) + 0.2 \
			and float(m["heavy_speed"]) > float(m["over_speed"]) + 0.2
		ok = ok and float(m.get("light_settle_s", 9.0)) < 0.4
		# (the old shared cap: a 35 kg box sagged onto the floor and shoved its carrier up to 10.8 m/s)
		ok = ok and float(m["heavy_low_m"]) >= 0.3 and bool(m["heavy_held"]) and float(m["heavy_speed"]) < 3.6
		ok = ok and float(m["over_low_m"]) < 0.15 and float(m["over_moved_m"]) > 1.0 and bool(m["over_held"])
		ok = ok and bool(m["light_held"]) and bool(m["medium_held"])
		# sprint works with light things only (owner, 2026-12-03)
		ok = ok and float(m["light_sprint_speed"]) > float(m["light_speed"]) * 1.25 and absf(float(m["medium_sprint_speed"]) - float(m["medium_speed"])) < 0.2
		_report(ok)
		return
	var r: Array = CLASS_RUNS[_set]
	var key: String = r[0]
	var fwd := Vector3(0, -0.35, -1).normalized()
	var side := Vector3(1, -0.35, 0).normalized()
	match _ph:
		"start":
			_reset_me()
			if obj != null and is_instance_valid(obj):
				game.despawn(obj.eid)
			obj = _box(Vector3(0, 0.26, -1.05), 0.5, float(r[1]))
			_phase("grab")
			_send(Vector2.ZERO, fwd, 0)
		"grab":
			_send(Vector2.ZERO, fwd, 0)
			if _ph_n == 1:
				me._grab(obj)
			if _ph_t >= 1.0:
				_list.clear()
				_mark = 9.0
				_phase("turn")
		"turn":
			_send(Vector2.ZERO, side, 0)
			var gp: Vector3 = obj.to_global(me.grab_local)
			var err: float = gp.distance_to(me._hold_point(obj, gp))
			if err > 0.05:
				_mark = 9.0
			elif _mark > 8.0:
				_mark = _ph_t
			if _ph_t >= 1.0:
				m[key + "_settle_s"] = _mark
				_v_last = 1e9
				_phase("walk")
		"walk":
			_send(Vector2(1, 0), side, int(r[2]))
			if _ph_n == 0:
				obj2 = obj.global_position
			if _ph_t >= 0.3:
				_v_last = minf(_v_last, obj.global_position.y - 0.25)
			if _ph_t >= 1.0:
				var hv: Vector3 = me.linear_velocity
				_list.append(Vector2(hv.x, hv.z).length())
			if _ph_t >= 2.5:
				var s := 0.0
				for v in _list:
					s += v
				m[key + "_speed"] = s / maxf(1.0, _list.size())
				m[key + "_low_m"] = _v_last
				m[key + "_moved_m"] = Vector2(obj.global_position.x, obj.global_position.z).distance_to(Vector2(obj2.x, obj2.z))
				m[key + "_held"] = me.grab_target == obj
				m[key + "_fb"] = str(me.fb_log.back()) if not me.fb_log.is_empty() else ""
				_set += 1
				_phase("start")


## 100 random orbit-camera poses: where the ghost stands (its bottom centre) seen from the camera,
## in pixels from the screen centre (720 px tall, the game's 62 degree field of view). Also the old way
## (ray from the eye, no camera origin) for comparison. Only poses where the spot isn't clamped to reach.
func _aim_origin(dt: float) -> void:
	var focal := 360.0 / tan(deg_to_rad(31.0))
	match _ph:
		"start":
			me._grab(obj)
			_phase("settle")
		"settle":
			_send(Vector2.ZERO, Vector3(0, -0.35, -1).normalized(), 0)
			if _ph_t >= 0.8:
				_phase("pose")
		"pose":
			if _ph_n == 0:
				var yaw := rng.randf_range(-0.6, 0.6)   # (the body turns with the camera: keep the box in hand)
				var pitch := deg_to_rad(rng.randf_range(-70.0, -25.0))
				var dist := rng.randf_range(2.5, 6.5)
				var fwd := Vector3(-sin(yaw) * cos(pitch), sin(pitch), -cos(yaw) * cos(pitch))
				var pivot: Vector3 = me.global_position + Vector3.UP * 0.9
				m["_o"] = pivot - fwd * dist
				m["_a"] = fwd
			var o: Vector3 = m["_o"]
			var fa: Vector3 = m["_a"]
			_send(Vector2.ZERO, fa, 0, o)
			if _ph_n >= 6:
				var pl: Dictionary = me._plan
				var px := _px(pl, o, fa, focal)
				if px > 10.0 and OS.get_environment("LAB_DEBUG") != "":
					print("DBG px=%.1f o=%s a=%s me=%s xf=%s has_cam=%s cam_o=%s aim=%s" % [px, o, fa, me.global_position, pl.xf.origin, me.has_cam, me.cam_o, me.aim])
				me.has_cam = false
				var old := _px(me.place_plan(), o, fa, focal)
				me.has_cam = true
				if px >= 0.0:
					_list.append(px)
				if old >= 0.0:
					m["_old"] = (m.get("_old", []) as Array) + [old]
				_trial += 1
				if _trial >= 100:
					var olds: Array = m.get("_old", [])
					m.erase("_old")
					m.erase("_o")
					m.erase("_a")
					m["poses_used"] = _list.size()
					m["max_px"] = _list.max() if not _list.is_empty() else -1.0
					m["old_poses_used"] = olds.size()
					m["old_max_px"] = olds.max() if not olds.is_empty() else -1.0
					var avg := 0.0
					for v in olds:
						avg += v
					m["old_avg_px"] = avg / maxf(1.0, olds.size())
					_report(_list.size() >= 30 and float(m["max_px"]) <= 10.0)
					return
				_phase("pose")


func _px(pl: Dictionary, o: Vector3, fa: Vector3, focal: float) -> float:
	if pl.is_empty() or not pl.get("ok", false):
		return -1.0
	var box: AABB = pl.box
	var xf: Transform3D = pl.xf
	var c := box.get_center()
	var bc: Vector3 = xf * Vector3(c.x, box.position.y, c.z)
	var half := Vector2(box.size.x, box.size.z).length() * 0.5
	# Where the screen-centre ray meets the (flat) lawn: if that's out of placing range, the ghost is
	# clamped to reach (or there is no surface in reach) and can't be under the dot, by design.
	if fa.y > -0.05:
		return -1.0
	var hp := o + fa * (-o.y / fa.y)
	var flat := Vector2(hp.x - me.global_position.x, hp.z - me.global_position.z).length()
	if flat < 0.45 + half + 0.03 or flat > PlayerScript.PLACE_REACH - 0.03:
		return -1.0
	return tan(fa.angle_to((bc - o).normalized())) * focal


# ------------------------------------------------------------------ one case per bug row

func _bug(dt: float) -> void:
	var z := Vector2.ZERO
	match scenario:
		"bug_teleport":
			# A 100 kg couch: a tap can't keep it (too heavy: hold only), and if a mode hands it to you,
			# a tap aimed 3 m ahead must not teleport it there.
			var b := G if _in(0.5, 0.62) or _in(2.0, 2.12) else 0
			_send(z, _aim_at(obj.global_position) if _t < 1.9 else _aim_at(Vector3(0, 0, -3.5)), b)
			if _at(1.3, dt):
				m["kept_by_tap"] = me.grab_target == obj
				if me.grab_target != null:
					me._release()
				me._grab(obj)
			if _at(2.0, dt):
				m["_p0"] = obj.global_position
			if _at(2.9, dt):
				m["moved_m"] = obj.global_position.distance_to(m["_p0"])
				m.erase("_p0")
				m["held"] = me.grab_target == obj
				m["why"] = str(me._plan.get("why", ""))
				_report(not m["kept_by_tap"] and float(m["moved_m"]) < 0.5 and m["held"] and m["why"] == "Too heavy")
		"bug_cocarry":
			# You and a friend both hold a box; your tap lets go of your side only.
			var b := G if _in(0.6, 0.72) or _in(1.8, 1.92) else 0
			_send(z, _aim_at(obj.global_position) if _t < 1.7 else _aim_at(Vector3(0, 0, -2.0)), b)
			if _at(0.3, dt):
				dummy._grab(obj)
			if _at(1.6, dt):
				m["shared"] = int(obj.get_meta("grabbers", 0)) == 2 and me.grab_target == obj
			if _at(1.8, dt):
				m["_p0"] = obj.global_position
			if _at(2.6, dt):
				m["friend_still_holds"] = dummy.grab_target == obj
				m["me_let_go"] = me.grab_target == null
				m["moved_m"] = obj.global_position.distance_to(m["_p0"])
				m.erase("_p0")
				_report(m["shared"] and m["friend_still_holds"] and m["me_let_go"] and float(m["moved_m"]) < 0.8)
		"bug_fence":
			# Aim past a fence and tap: red ("Blocked"), still in your hands, still on your side.
			if _at(0.0, dt):
				me._grab(obj)
			var fo := _over_fence_cam()
			_send(z, (Vector3(0, 0, -2.9) - fo).normalized(), G if _in(1.2, 1.32) else 0, fo)
			if _at(2.0, dt):
				m["held"] = me.grab_target == obj
				m["why"] = str(me._plan.get("why", ""))
				m["box_z"] = obj.global_position.z
				_report(m["held"] and m["why"] == "Blocked" and float(m["box_z"]) > -1.6)
		"bug_sprint":
			# Sprinting into a box that sits still is a grab, not a catch.
			_send(Vector2(0, -1) if _in(0.3, 2.5) and me.grab_target == null else z, _aim_at(obj.global_position), (G | SPRINT) if _in(0.3, 2.5) else 0)
			_mark = maxf(_mark, Vector2(me.linear_velocity.x, me.linear_velocity.z).length())
			if me.grab_target == obj:
				m["grabbed"] = true
			if _at(2.6, dt):
				m["top_speed"] = _mark
				m["grabbed"] = m.get("grabbed", false)
				m["catches"] = hooks.catch
				_report(m["grabbed"] and hooks.catch == 0 and _mark > 6.0)
		"bug_lob":
			# A slow lob (3.5 m/s) is a catch now (was: under 5 m/s, just a grab).
			_send(z, _aim_at(obj.global_position), G if _in(0.1, 1.5) else 0)
			if me.grab_target == obj and not m.has("caught"):
				m["caught"] = true
				m["caught_at_m"] = obj.global_position.distance_to(me.global_position)
			if _at(1.4, dt):
				m["caught"] = m.get("caught", false)
				m["catches"] = hooks.catch
				_report(m["caught"] and hooks.catch == 1)
		"bug_windup":
			# Kept in your hands, winding up a throw, grab pressed: the throw is cancelled, nothing else.
			if _at(0.0, dt):
				me._grab(obj)
			var b := (S if _in(1.0, 1.6) else 0) | (G if _in(1.25, 1.37) else 0)
			_send(z, Vector3(0, -0.35, -1).normalized(), b)
			if _at(2.2, dt):
				m["held"] = me.grab_target == obj
				m["thrown"] = hooks.thrown
				m["box_speed"] = obj.linear_velocity.length()
				m["placed"] = obj.global_position.y < 0.3 and me.grab_target != obj
				_report(m["held"] and hooks.thrown == 0 and float(m["box_speed"]) < 1.5)
		"bug_grip":
			# The box gets yanked away (snagged): you hear and see "Lost grip".
			if _at(0.0, dt):
				me._grab(obj)
			_send(z, Vector3(0, -0.35, -1).normalized(), 0)
			if _at(1.0, dt):
				_reset_body(obj, Vector3(0, 0.3, -6.0))
			if _at(1.3, dt):
				m["held"] = me.grab_target == obj
				m["words"] = me.fb_log.duplicate()
				_report(not m["held"] and "Lost grip" in me.fb_log)
		"bug_player":
			# Hold a friend: they slip free after PLAYER_GRAB_LIMIT and can't be grabbed for PLAYER_GRAB_IMMUNE.
			_send(z, _aim_at(dummy.global_position), G if _in(0.3, 7.5) else 0)
			var held: bool = me.grab_target == dummy
			if held and not m.has("_g0"):
				m["_g0"] = _t
			if not held and m.has("_g0") and not m.has("_r0"):
				m["_r0"] = _t
			if held and m.has("_r0") and not m.has("_g1"):
				m["_g1"] = _t
			if held and dummy._held_frac > 0.0:
				m["mash_bar_max"] = maxf(float(m.get("mash_bar_max", 0.0)), dummy._held_frac)
			if _at(7.6, dt):
				m["held_s"] = float(m.get("_r0", -1.0)) - float(m.get("_g0", 0.0))
				m["immune_s"] = float(m.get("_g1", -1.0)) - float(m.get("_r0", 0.0))
				for k in ["_g0", "_r0", "_g1"]:
					m.erase(k)
				_report(absf(float(m["held_s"]) - PlayerScript.PLAYER_GRAB_LIMIT) < 0.15 and float(m["immune_s"]) >= PlayerScript.PLAYER_GRAB_IMMUNE - 0.05 \
					and float(m.get("mash_bar_max", 0.0)) > 0.9)


# ------------------------------------------------------------------ aim overhaul: reach

var _tgt = null
var _prev_p := Vector3.ZERO
var _rel := {}


## The crosshair on `tp`: the pitch (the camera's whole range, 0.25 degree steps; camera behind you looking
## along -Z) whose ray passes closest to it. [camera origin, aim, pitch, how far the ray passes from tp].
func _cam_on(tp: Vector3) -> Array:
	var best := [Vector3.ZERO, Vector3.FORWARD, 0.0, 1e9]
	var p := CamRig.PITCH_MIN
	while p <= CamRig.PITCH_MAX + 0.001:
		var v: Array = CamRig.view(me.global_position, 0.0, p)
		var w: Vector3 = tp - v[0]
		var along: float = w.dot(v[1])
		var off: float = (w - v[1] * along).length() if along > 0.0 else 1e9
		if off < best[3]:
			best = [v[0], v[1], p, off]
		p += 0.25
	return best


## For the report: the closest the old aim got (camera capped at level, throw = camera pitch + 0.35 rad,
## any wind-up), from the same release point.
static func _old_best(p0: Vector3, tp: Vector3) -> float:
	var best := 1e9
	for pd in range(-70, 1):
		var pitch := clampf(deg_to_rad(pd) + 0.35, -0.35, 1.15)
		for ci in 21:
			var v := Vector3(0, sin(pitch), -cos(pitch)) * lerpf(PlayerScript.THROW_MIN, PlayerScript.THROW_MAX, ci / 20.0)
			best = minf(best, _sim_miss(p0, v, tp))
	return best


static func _sim_miss(p0: Vector3, v0: Vector3, tp: Vector3) -> float:
	var p := p0
	var v := v0
	var best := p.distance_to(tp)
	for i in 300:
		v = (v + Vector3.DOWN * 9.8 / 60.0) * (1.0 - 0.15 / 60.0)
		p += v / 60.0
		best = minf(best, p.distance_to(tp))
		if p.y < -0.5:
			break
	return best


func _aim_reach(_dt: float) -> void:
	if _set >= REACH.size():
		var ok := true
		for r in REACH:
			ok = ok and bool(m[r[0]]["hit"])
		m["cam_pitch_range"] = [CamRig.PITCH_MIN, CamRig.PITCH_MAX]
		_report(ok)
		return
	var cfg: Array = REACH[_set]
	var tp := Vector3(0, float(cfg[2]), -float(cfg[1]))
	var hoop: bool = cfg[4]
	var cam := _cam_on(tp)
	var z := Vector2.ZERO
	match _ph:
		"start":
			_reset_me()
			_reset_body(obj, Vector3(0, 1.0, -0.9))
			me._grab(obj)
			if hoop:
				_tgt = Aim.add_target(lab, tp + Vector3(0, 0.2, 0), 0.8, true)   # like the lobby hoop (scripts/lobby/yard.gd)
			elif tp.y > 0.1:
				_tgt = Build.box(lab, Vector3(0.5, 0.5, 0.5), tp, Color(1.0, 0.45, 0.2))
			_rel = {"pitch": cam[2], "ray_off": cam[3], "miss": 1e9, "rim_off": -1.0, "apex": 0.0}
			_phase("settle")
			_send(z, cam[1], 0, cam[0])
		"settle":
			_send(z, cam[1], 0, cam[0])
			if _ph_t >= 0.9:
				_phase("wind")
		"wind":
			_send(z, cam[1], S, cam[0])
			if _ph_n + 1 >= int(cfg[3]):
				_phase("fly")
				_was = false
		"fly":
			_send(z, cam[1], 0, cam[0])
			var p: Vector3 = obj.global_position
			if me.grab_target == null and not _was:
				_was = true
				var v0: Vector3 = obj.linear_velocity
				_rel["speed"] = v0.length()
				_rel["launch_deg"] = rad_to_deg(asin(clampf(v0.y / maxf(v0.length(), 0.01), -1.0, 1.0)))
				_rel["old_best_miss"] = _old_best(p, tp)
				_prev_p = p
			if _was:
				_rel["miss"] = minf(float(_rel["miss"]), p.distance_to(tp))
				_rel["apex"] = maxf(float(_rel["apex"]), p.y)
				if hoop and float(_rel["rim_off"]) < 0.0 and _prev_p.y >= tp.y and p.y < tp.y and obj.linear_velocity.y < 0.0:
					_rel["rim_off"] = Vector2(p.x - tp.x, p.z - tp.z).length()
				_prev_p = p
			if (_was and _ph_t > 0.4 and p.y < 0.3) or _ph_t > 5.0:
				if hoop:
					_rel["hit"] = float(_rel["rim_off"]) >= 0.0 and float(_rel["rim_off"]) <= HOOP_OK
				else:
					_rel["hit"] = float(_rel["miss"]) <= BOX_OK
				for k in _rel:
					if _rel[k] is float:
						_rel[k] = snappedf(_rel[k], 0.01)
				m[cfg[0]] = _rel
				if _tgt != null and is_instance_valid(_tgt):
					_tgt.queue_free()
				_tgt = null
				_set += 1
				_phase("start")


# ------------------------------------------------------------------ screenshot set-ups (never end)

## The real camera drives the aim, exactly like a client: o = camera position, a = camera forward.
func _shot(_dt: float) -> void:
	var rig = game.rig
	var a := Vector3(0, -0.35, -1).normalized()
	var o = null
	if rig != null:
		a = rig.aim()
		o = rig.cam.global_position
	match scenario:
		"shot_cand":
			_send(Vector2.ZERO, a, 0, o)
		"shot_aim":
			if me.grab_target == null and _t > 0.3 and _t < 0.5:
				me._grab(obj)
			_send(Vector2.ZERO, a, S if _t > 1.0 else 0, o)   # winding up: the arc to the crosshair shows
		"shot_red", "shot_drop":
			if me.grab_target == null and _t > 0.3:
				me._grab(obj)
			var b := 0
			if scenario == "shot_red" and fmod(_t, 1.0) < 0.1 and _t > 1.0:
				b = G   # keep tapping: bonk + the reason word
			_send(Vector2.ZERO, a, b, o)
			if scenario == "shot_drop" and game.hud != null and game.hud.crosshair != null:
				game.hud.crosshair.debug_drop = 0.6
