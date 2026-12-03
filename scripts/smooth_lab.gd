extends Node
## Smooth-motion lab (./lab.sh smooth_motion), run by the host in the lab mode. It starts one headless
## client (this process's child, --lab=smooth_client) that draws 120 frames a second (--fixed-fps 120,
## each frame held to the wall clock by _pace) against 60 Hz physics, like the owner's 120 Hz monitor.
## The client runs (sprint, straight ahead) and logs every frame: its body's drawn position
## (get_global_transform_interpolated) and the camera's. Then the host respawns it 30 m away, and the
## client moves a prop by a bare `global_position =` inside a physics tick (no reset: game.gd's guard).
## Checks (all on the client):
##   run_repeats    frames where the running body didn't move (the doubled look: each 60 Hz position
##                  shown for 2 frames at 120 fps) < 3 %
##   run_even       frame-to-frame body steps are even (coefficient of variation < 0.25)
##   cam_repeats / cam_even   the same for the camera
##   screen_steady  the body holds still on screen while the camera follows (mean frame-to-frame
##                  wobble in camera space < 6 mm; master was 57 mm)
##   no_smear       no frame of the respawn is drawn in between the old and the new place
##   cam_snap       the camera pivot is on the body within 2 frames of the respawn
##   guard_clean    the bare-teleported prop is never drawn part-way either

var game
var _t0 := 0
var _kids: Array = []
var _out := {}
var _ok := true
var _done := false
var _runner = null          # server: the client's body
var _prop = null            # server: the prop the client teleports

const RUN_FROM := Vector3(0, 1.3, 26)
const TELEPORT_TO := Vector3(-20, 1.3, 22)


func _ready() -> void:
	_t0 = Time.get_ticks_msec()
	process_priority = 1000   # after the camera rig and game.gd: we read what gets drawn this frame
	if Net.lab == "smooth_client":
		return
	_start.call_deferred()


func _start() -> void:
	if Net._port == 0:
		get_tree().create_timer(0.2).timeout.connect(_start)
		return
	var args := PackedStringArray(["--headless", "--fixed-fps", "120"])
	if OS.has_feature("editor"):
		args.append_array(["--path", ProjectSettings.globalize_path("res://")])
	args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=Runner", "--lab=smooth_client"])
	var pid := OS.create_process(OS.get_executable_path(), args)
	if pid > 0:
		_kids.append(pid)


func _exit_tree() -> void:
	for k in _kids:
		OS.kill(k)   # only our own child


func _ms() -> int:
	return Time.get_ticks_msec() - _t0


func _check(key: String, cond: bool) -> void:
	_out[key] = cond
	if not cond:
		_ok = false


func _finish() -> void:
	if _done:
		return
	_done = true
	_out["ok"] = _ok
	print("LAB smooth_motion %s" % JSON.stringify(_out))
	for k in _kids:
		OS.kill(k)
	_kids.clear()
	get_tree().quit()


# ------------------------------------------------------------------ server

## --fixed-fps runs frames flat out (faster than the wall clock) and ignores Engine.max_fps: hold each
## frame to its slot so the client really draws 120 frames a second and the host ticks 60 times a second.
var _pace_us := 0
var _pace_n := 0
func _pace() -> void:
	var fps := 120 if Net.lab == "smooth_client" else 60
	if _pace_us == 0:
		_pace_us = Time.get_ticks_usec()
	_pace_n += 1
	var due := _pace_us + _pace_n * 1000000 / fps
	var now := Time.get_ticks_usec()
	if due > now:
		OS.delay_usec(due - now)
	elif now - due > 200000:   # fell far behind (busy machine): don't race to catch up
		_pace_us = now
		_pace_n = 0


func _process(_dt: float) -> void:
	_pace()
	if Net.lab == "smooth_client":
		_client_frame()
		return
	if _done:
		return
	if _ms() > 60000:
		_out["timeout"] = true
		_ok = false
		_finish()
		return
	if _runner == null:
		for pid in Net.players:
			if str(Net.players[pid].name) == "Runner" and game.players_by_peer.has(pid):
				_runner = game.players_by_peer[pid]
				_runner.global_transform = Transform3D(Basis(), RUN_FROM)
				_runner.linear_velocity = Vector3.ZERO
				var host = game.players_by_peer.get(1)
				if host != null:
					host.global_position = Vector3(20, 1.3, -20)
				_prop = game.spawn("prop", Vector3(10, 0.3, 10), {"size": Vector3(0.5, 0.5, 0.5), "mass": 8.0})
				_c_go.rpc_id(pid, int(_prop.eid))


@rpc("authority", "call_remote", "reliable")
func _c_go(prop_eid: int) -> void:
	_go = true
	_prop_eid = prop_eid


@rpc("any_peer", "call_remote", "reliable")
func _s_teleport() -> void:
	if not multiplayer.is_server() or _runner == null:
		return
	game.mode.respawn(_runner, TELEPORT_TO)


@rpc("any_peer", "call_remote", "reliable")
func _s_result(d: Dictionary) -> void:
	if not multiplayer.is_server():
		return
	for k in d:
		_out[k] = d[k]
	if not bool(d.get("client_ok", false)):
		_ok = false
	_finish.call_deferred()


# ------------------------------------------------------------------ client

var _go := false
var _run_t := 0.0
var _frames: Array = []     # [phase, body, cam, pivot, target, cam_xf]
var _teleported := false
var _sent := false
var _wall0 := 0
var _prop_eid := -1
var _guard := 0             # 1: move the prop next tick, 2..: watching it
var _guard_from := Vector3.ZERO
var _guard_to := Vector3.ZERO
var _guard_bad := 0


func _physics_process(_dt: float) -> void:
	if _guard != 1:
		return
	var pr = game.entities.get(_prop_eid)
	if pr == null:
		return
	_guard_from = pr.global_position
	_guard_to = _guard_from + Vector3(0, 0, -20)
	pr.global_position = _guard_to   # a bare move, like a mode's teleport (no reset_physics_interpolation)
	pr._tgt_pos = _guard_to          # (its puppet target too, so it stays there)
	_guard = 2


func _client_frame() -> void:
	if not _go or _sent:
		return
	var me = game.players_by_peer.get(multiplayer.get_unique_id())
	if me == null or not is_instance_valid(me) or game.rig == null:
		return
	Input.action_press("move_up")
	Input.action_press("sprint")
	_run_t += 1.0 / 120.0
	if _run_t < 1.0:
		_wall0 = Time.get_ticks_msec()
		return
	var phase := "run" if not _teleported else "tp"
	var cxf: Transform3D = game.rig.cam.get_global_transform_interpolated()
	_frames.append([phase, me.get_global_transform_interpolated().origin, cxf.origin, game.rig.global_position, me._tgt_pos, cxf])
	if not _teleported and _run_t >= 2.5:
		_teleported = true
		_s_teleport.rpc_id(1)
	if _run_t >= 3.6 and _guard == 0:
		_guard = 1
	if _guard >= 2 and _guard < 14:
		_guard += 1
		var g: Vector3 = game.entities[_prop_eid].get_global_transform_interpolated().origin
		if g.distance_to(_guard_from) > 0.3 and g.distance_to(_guard_to) > 0.3:
			_guard_bad += 1
	if _run_t >= 4.0:
		_sent = true
		Input.action_release("move_up")
		Input.action_release("sprint")
		_s_result.rpc_id(1, _analyse())


func _steps(pts: Array) -> Array:
	var s: Array = []
	for i in range(1, pts.size()):
		s.append((pts[i] as Vector3).distance_to(pts[i - 1]))
	return s


func _stats(s: Array) -> Array:
	# [repeat fraction, coefficient of variation, mean]
	if s.is_empty():
		return [1.0, 9.0, 0.0]
	var mean := 0.0
	var rep := 0
	for v in s:
		mean += v
		if v < 0.001:
			rep += 1
	mean /= s.size()
	var vr := 0.0
	for v in s:
		vr += (v - mean) * (v - mean)
	var cv := sqrt(vr / s.size()) / maxf(mean, 1e-6)
	return [float(rep) / s.size(), cv, mean]


func _analyse() -> Dictionary:
	var r := {}
	var ok := true
	var body: Array = []
	var cam: Array = []
	var scr: Array = []
	for f in _frames:
		if f[0] == "run":
			body.append(f[1])
			cam.append(f[2])
			scr.append((f[5] as Transform3D).affine_inverse() * (f[1] as Vector3))
	var bs := _stats(_steps(body))
	var cs := _stats(_steps(cam))
	var ss := _stats(_steps(scr))
	r["frames"] = body.size()
	r["client_fps_wall"] = snappedf(_frames.size() / maxf(0.001, (Time.get_ticks_msec() - _wall0) / 1000.0), 0.1)
	r["run_speed"] = snappedf(bs[2] * 120.0, 0.01)
	r["run_repeat_pct"] = snappedf(bs[0] * 100.0, 0.1)
	r["run_cv"] = snappedf(bs[1], 0.001)
	r["cam_repeat_pct"] = snappedf(cs[0] * 100.0, 0.1)
	r["cam_cv"] = snappedf(cs[1], 0.001)
	r["screen_wobble_mm"] = snappedf(ss[2] * 1000.0, 0.01)
	var checks := {
		"moving": body.size() > 120 and float(bs[2]) * 120.0 > 5.0,
		"run_repeats": float(bs[0]) < 0.03,
		"run_even": float(bs[1]) < 0.25,
		"cam_repeats": float(cs[0]) < 0.03,
		"cam_even": float(cs[1]) < 0.25,
		"screen_steady": float(ss[2]) < 0.006,
	}
	# The respawn: the first frame whose target jumped far.
	var k := -1
	for i in range(1, _frames.size()):
		if _frames[i][0] == "tp" and (_frames[i][4] as Vector3).distance_to(_frames[i - 1][4]) > 8.0:
			k = i
			break
	var smear := 0
	var cam_late := 99
	if k > 0:
		var old: Vector3 = _frames[k - 1][1]
		for i in range(k, mini(k + 60, _frames.size())):
			var b: Vector3 = _frames[i][1]
			if b.distance_to(old) > 2.0 and b.distance_to(_frames[i][4]) > 3.0:
				smear += 1
			if cam_late == 99 and (_frames[i][3] as Vector3).distance_to(b) < 2.0 and b.distance_to(old) > 2.0:
				cam_late = i - k
	r["tp_seen"] = k > 0
	if OS.get_environment("PI_DEBUG") != "":
		var dump: Array = []
		for i in range(maxi(k - 3, 0), mini(k + 14, _frames.size())):
			dump.append("%d b=%s t=%s" % [i - k, str(_frames[i][1]), str(_frames[i][4])])
		r["dump"] = dump
	r["smear_frames"] = smear
	r["cam_snap_frames"] = cam_late
	checks["tp_seen"] = k > 0
	checks["no_smear"] = smear == 0
	checks["cam_snap"] = cam_late <= 2
	r["guard_bad_frames"] = _guard_bad
	checks["guard_clean"] = _guard >= 14 and _guard_bad == 0
	for c in checks:
		r[c] = checks[c]
		ok = ok and checks[c]
	r["client_ok"] = ok
	return r
