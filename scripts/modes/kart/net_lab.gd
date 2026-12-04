extends RefCounted
## Input-to-turn latency over a laggy network (./lab.sh kart_net). The host starts one headless client
## (--lab=kart_net_client, --fake-lag=120,10,1: 120 ms round trip, +-5 ms jitter, 1 % loss) and paces its
## own frames to the wall clock. The client holds the gas for 2.5 s, then full right, and times (wall
## clock) how long until its own kart, as drawn on its screen, visibly turns (0.5 degrees: lat_ms) and is
## well into the turn (5 degrees: turn5_ms). It also measures
## how far its kart is drawn from where the server has it once the server's view catches up (pred_err,
## the prediction error: 0 without prediction), and how many times it snapped back (> 1.5 m correction).
## Pass: lat_ms < 100 with prediction (a few ticks; 260 without it at this lag), the kart drives on, no snaps.

const LAG := "120,10,1"

var m
var kid := 0
var t0 := 0
var _pace_us := 0
var _pace_n := 0
# client
var phase := "wait"
var t := 0.0
var yaw0 := 0.0
var press_us := 0
var res := {}
var kart = null
var _snaps := 0


func _init(mode) -> void:
	m = mode


# ------------------------------------------------------------------ host

func host_tick() -> void:
	if t0 == 0:
		t0 = Time.get_ticks_msec()
	if kid == 0 and Net._port != 0:
		var args := PackedStringArray(["--headless"])
		if OS.has_feature("editor"):
			args.append_array(["--path", ProjectSettings.globalize_path("res://")])
		args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=Driver", "--lab=kart_net_client",
			"--fake-lag=" + LAG])
		kid = OS.create_process(OS.get_executable_path(), args)
	var me = m.by_pid.get(1)
	if me != null:
		me["lab_hold_h"] = true
	if Time.get_ticks_msec() - t0 > 90000:
		finish({"timeout": true, "ok": false})


## --fixed-fps runs frames flat out: hold each to its 60 Hz slot so the race runs in real time.
func pace() -> void:
	if _pace_us == 0:
		_pace_us = Time.get_ticks_usec()
	_pace_n += 1
	var due := _pace_us + _pace_n * 1000000 / 60
	var now := Time.get_ticks_usec()
	if due > now:
		OS.delay_usec(due - now)
	elif now - due > 200000:
		_pace_us = now
		_pace_n = 0


func finish(d: Dictionary) -> void:
	if kid > 0:
		OS.kill(kid)
		kid = 0
	m.lab_m.merge(d, true)
	m.lab_report()


# ------------------------------------------------------------------ client

func _my_kart():
	var me = m.game.players_by_peer.get(Net.my_id())
	if me == null or not is_instance_valid(me):
		return null
	if m.has_method("own_kart") and m.own_kart() != null:
		return m.own_kart()
	var best = null
	var bd := 3.0
	for e in m.game.entities.values():
		if is_instance_valid(e) and e.has_meta("is_vehicle"):
			var d: float = e.global_position.distance_to(me.global_position)
			if d < bd:
				bd = d
				best = e
	return best


static func _yaw(b: Basis) -> float:
	var f := -b.z
	return atan2(-f.x, -f.z)


## Every frame on the client (what's drawn).
func client_frame(dt: float) -> void:
	if phase == "sent":
		return
	t += dt
	if t > 60.0:
		_send({"timeout": true, "phase": phase})
		return
	if m._me.is_empty() or str(m._me.get("state", "")) != "race":
		return
	if kart == null or not is_instance_valid(kart):
		kart = _my_kart()
		if kart == null:
			return
		t = 0.0
		phase = "gas"
	var xf: Transform3D = kart.get_global_transform_interpolated()
	match phase:
		"gas":
			Input.action_press("move_up")
			if t > 2.5:
				phase = "steer"
				yaw0 = _yaw(xf.basis)
				press_us = Time.get_ticks_usec()
				Input.action_press("move_right")
		"steer":
			var d := absf(angle_difference(yaw0, _yaw(xf.basis)))
			if d > deg_to_rad(0.5) and not res.has("lat_ms"):
				res["lat_ms"] = int((Time.get_ticks_usec() - press_us) / 1000)   # the first visible turn
			if d > deg_to_rad(5.0):
				res["turn5_ms"] = int((Time.get_ticks_usec() - press_us) / 1000)   # well into the turn
				phase = "drive"
				t = 0.0
				Input.action_release("move_right")
			elif Time.get_ticks_usec() - press_us > 2000000:
				res["lat_ms"] = int(res.get("lat_ms", 9999))
				res["turn5_ms"] = 9999
				phase = "drive"
				t = 0.0
				Input.action_release("move_right")
		"drive":
			# straight on for a bit, then weave: compare where we draw our kart with the server's view
			var s := 0.0 if t < 1.5 else (1.0 if fmod(t, 1.2) < 0.6 else -1.0)
			Input.action_release("move_left")
			Input.action_release("move_right")
			if s > 0.0:
				Input.action_press("move_right")
			elif s < 0.0:
				Input.action_press("move_left")
			if m.has_method("lab_pred_stats"):
				var st: Dictionary = m.lab_pred_stats()
				res.merge(st, true)
			res["speed"] = snappedf(maxf(float(res.get("speed", 0.0)), kart.linear_velocity.length() if not kart.freeze else 0.0), 0.1)
			if t > 4.0:
				for a in ["move_up", "move_left", "move_right"]:
					Input.action_release(a)
				var p = m.game.players_by_peer.get(Net.my_id())
				res["seat_gap"] = snappedf(p.global_position.distance_to(kart.global_position), 0.01) if p != null else -1.0
				_send(res)


func _send(d: Dictionary) -> void:
	phase = "sent"
	m.rpc_id(1, "_s_lab_net", d)
