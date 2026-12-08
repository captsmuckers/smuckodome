extends Node
## Movement / camera profile lab (scripts/feel/profiles.gd; docs/designs/game_feel_guide.md step 1).
##   ./lab.sh profile_<mode>    (profile_lobby, profile_deadline, profile_paintball, profile_floor_is_lava)
##     Runs in the real mode on a private platform 150 m above the host, with one lab body (peer 960) driven by
##     human-style input (stick "r", aim "a"). Measures on the server: steady walk and sprint speed, time to
##     95 % of walk speed, time to stop, time for a full stick reversal, strafe and backpedal speed, and which
##     way the body faces while strafing. Checks them against the mode's profile; a party mode must match the
##     numbers measured on master before profiles existed (PARTY_BASE) to the tick.
##   ./lab.sh profile_net_deadline
##     The server starts a real headless --join client (--fake-lag=60,10,0, real time) in Deadline. The client
##     holds W (move_up) through Input like a person; it reports the speed of its own body as drawn on its
##     screen. Checks: the client and server agree on the profile, the client sees its body reach the shooter
##     walk speed, how long that took on screen (press to 90 %: lag + snapshot interpolation), and that its
##     camera runs the shooter camera row (sprinting widens the view by the row's speed_fov).

const Profiles = preload("res://scripts/feel/profiles.gd")

var game
var m := {}
var fails: Array = []
var inp := {}
var _done := false
var _plat: StaticBody3D = null
var _spot := Vector3.ZERO
signal ticked

const A := 960
const DT := 1.0 / 60.0
## Party numbers measured on master (725e996, before profiles) with this lab in the lobby: walk steady, sprint
## steady, time to 95 % walk, time to stop, reversal time (s / m/s). Party must still give these.
const PARTY_BASE := {"walk": 4.9, "sprint": 7.36, "t95": 0.217, "t_stop": 0.15, "t_rev": 0.2}   # (ground friction: 4.9 steady, not 5.5)
const TOL_T := 0.034     # two ticks (crisp rows: the measuring threshold and the step the force lands in)
const TOL_PARTY_T := 0.017   # party: one tick (it measured identical on master, run after run)
const TOL_V := 0.03


func _ready() -> void:
	process_physics_priority = -1000   # (the lab's input lands before the bodies step, like a real input does)
	if Net.lab == "profile_net_client":
		set_process(true)
		return
	if Net.lab.begins_with("profile_net_"):
		_net_start.call_deferred()
		return
	_run.call_deferred()


func _physics_process(_dt: float) -> void:
	if game == null or game.mode == null:
		return
	for pid in inp:
		game.inputs[pid] = inp[pid]
	ticked.emit()


func _wait(secs: float) -> void:
	var t := 0.0
	while t < secs:
		await ticked
		t += DT


func _until(cond: Callable, max_s := 40.0) -> bool:
	var t := 0.0
	while not cond.call():
		if t > max_s:
			return false
		await ticked
		t += DT
	return true


func _check(what: String, ok: bool, got = null) -> void:
	m[what] = ok if got == null else got
	if not ok:
		fails.append("%s (got %s)" % [what, str(got)])


func _finish() -> void:
	if _done:
		return
	_done = true
	if not fails.is_empty():
		m["FAIL"] = "; ".join(PackedStringArray(fails))
	print("LAB %s %s" % [Net.lab, JSON.stringify(m)])
	inp.clear()
	var p = game.players_by_peer.get(A)
	if p != null:
		game.despawn(p.eid)
	for k in _kids:
		OS.kill(k)   # (only our own child)
	get_tree().quit()


func _prof_name() -> String:
	return Profiles.name_of(game.mode)


# ------------------------------------------------------------------ server-side measurements

func _run() -> void:
	await _until(func(): return game.mode != null and game.players_by_peer.has(1) and game.get("_state") == "play", 120.0)
	await _wait(3.0)
	var pn := _prof_name()
	m["profile"] = pn
	var want := {"lobby": "party", "deadline": "shooter", "paintball": "shooter", "floor_is_lava": "platformer"}
	var wm := Net.lab.trim_prefix("profile_")
	if want.has(wm):
		_check("picks_" + str(want[wm]), pn == want[wm], pn)
	if game.mode.get("tower_seed") != null:
		# Floor is Lava keeps every body inside its tower (_bounds_tick), so no private platform: the pick is
		# checked here and the platformer row's numbers in profile_lobby (the same body, the same table row)
		_finish()
		return
	_spot = (game.players_by_peer[1] as Node3D).global_position + Vector3(0, 150, 0)
	_make_plat(_spot)
	var d: Dictionary = game.mode.spawn_data(A)
	d.merge({"peer": A, "name": "Prof", "color": Color(0.9, 0.6, 0.2)})
	var a = game.spawn("player", _spot + Vector3(0, 1.2, 0), d)
	game.mode.on_player_spawned(a)
	await _wait(1.0)
	# The lobby measures every row (its pick switched for the lab, then put back); a mode measures its own.
	var rows: Array = ["party", "shooter", "platformer"] if Net.lab == "profile_lobby" else [pn]
	var keep = game.mode.get("move_profile")
	for row in rows:
		if Net.lab == "profile_lobby":
			game.mode.set("move_profile", row)
		var r: Dictionary = await _measure(a)
		r.merge(await _pushes(a))
		m[row] = r
		if row == "party":
			_party_checks(Profiles.MOVE.party, r)
		else:
			_crisp_checks(row, Profiles.MOVE[row], r)
			_push_checks(row, r)
	game.mode.set("move_profile", keep)
	if Net.lab == "profile_deadline":
		await _deadline_speed_fx(a)
	_finish()


func _measure(a) -> Dictionary:
	var walk: Dictionary = await _trial(a, Vector2(1, 0), Vector3(1, 0, 0), 1.2, 0.8, false)
	var spr: Dictionary = await _trial(a, Vector2(1, 0), Vector3(1, 0, 0), 1.5, 0.8, true)
	var rev: Dictionary = await _reverse(a)
	var rev_spr: Dictionary = await _reverse(a, true)
	var side: Dictionary = await _trial(a, Vector2(0, 1), Vector3(1, 0, 0), 1.0, 0.6, false)
	var back: Dictionary = await _trial(a, Vector2(-1, 0), Vector3(1, 0, 0), 1.0, 0.6, false)
	return {"walk": walk.steady, "sprint": spr.steady, "t95": walk.t95, "t_stop": walk.t_stop, "t_rev": rev.t_rev,
		"rev_tilt": maxf(float(rev.tilt), float(rev_spr.tilt)),
		"strafe_x": snappedf(float(side.steady) / maxf(float(walk.steady), 0.01), 0.01),
		"back_x": snappedf(float(back.steady) / maxf(float(walk.steady), 0.01), 0.01), "strafe_face_deg": side.face_deg}


func _party_checks(pf: Dictionary, r: Dictionary) -> void:
	# the table is today's constants...
	var P = load("res://scripts/entities/player.gd")
	_check("table_walk", is_equal_approx(float(pf.walk), 5.5) and is_equal_approx(float(P.SPEED), 5.5), pf.walk)
	_check("table_sprint", is_equal_approx(float(pf.sprint), 1.45) and is_equal_approx(float(P.SPRINT), 1.45), pf.sprint)
	_check("table_accel", is_equal_approx(float(pf.accel), 14.0) and is_equal_approx(float(P.ACCEL), 14.0), pf.accel)
	_check("table_air", is_equal_approx(float(pf.air_steer), 18.0) and is_equal_approx(float(P.PK_AIR_STEER), 18.0), pf.air_steer)
	_check("table_turn", is_equal_approx(float(pf.turn_gain), 14.0) and is_equal_approx(float(pf.turn_max), 16.0) and str(pf.turn) == "move", [pf.turn, pf.turn_gain, pf.turn_max])
	_check("table_spring", float(pf.t_full) <= 0.0 and float(pf.t_stop) <= 0.0, [pf.t_full, pf.t_stop])
	# ...and the body moves exactly as it did on master
	for k in ["t95", "t_stop", "t_rev"]:
		_check("party_same_" + k, absf(float(r[k]) - float(PARTY_BASE[k])) <= TOL_PARTY_T, [r[k], PARTY_BASE[k]])
	for k in ["walk", "sprint"]:
		_check("party_same_" + k, absf(float(r[k]) - float(PARTY_BASE[k])) <= TOL_V, [r[k], PARTY_BASE[k]])
	_check("party_same_strafe", absf(float(r.strafe_x) - 1.0) <= 0.03 and absf(float(r.back_x) - 1.0) <= 0.03, [r.strafe_x, r.back_x])
	_check("party_faces_movement", float(r.strafe_face_deg) > 70.0, r.strafe_face_deg)   # (stick +z, aim +x: turns to +z)


func _crisp_checks(pn: String, pf: Dictionary, r: Dictionary) -> void:
	var w := float(pf.walk)
	_check(pn + "_walk_speed", absf(float(r.walk) - w) <= 0.25, [r.walk, w])
	_check(pn + "_sprint_speed", absf(float(r.sprint) - w * float(pf.sprint)) <= 0.35, [r.sprint, w * float(pf.sprint)])
	_check(pn + "_time_to_full", float(r.t95) > 0.0 and float(r.t95) <= float(pf.t_full) + TOL_T, [r.t95, pf.t_full])
	_check(pn + "_time_to_stop", float(r.t_stop) > 0.0 and float(r.t_stop) <= float(pf.t_stop) + TOL_T, [r.t_stop, pf.t_stop])
	_check(pn + "_instant_reverse", float(r.t_rev) > 0.0 and float(r.t_rev) <= 0.05, r.t_rev)   # (reversing doesn't coast through zero)
	_check(pn + "_reverse_stands", float(r.rev_tilt) < 3.0, r.rev_tilt)   # (a sprint reversal is no hit: never knocked down)
	_check(pn + "_strafe_x", absf(float(r.strafe_x) - float(pf.strafe)) <= 0.05, [r.strafe_x, pf.strafe])
	_check(pn + "_back_x", absf(float(r.back_x) - float(pf.back)) <= 0.05, [r.back_x, pf.back])
	if str(pf.turn) == "aim":
		_check(pn + "_faces_aim", float(r.strafe_face_deg) < 10.0, r.strafe_face_deg)
	else:
		_check(pn + "_faces_movement", float(r.strafe_face_deg) > 70.0, r.strafe_face_deg)
	# crisper than the party body, not the same
	_check(pn + "_crisper_than_party", float(r.t95) < float(PARTY_BASE.t95) and float(r.t_rev) < float(PARTY_BASE.t_rev), [r.t95, r.t_rev])
	if pn == "shooter":
		_check("shooter_ads_table", is_equal_approx(float(pf.ads), 0.55), pf.ads)


## Outside pushes on a walking / standing body (review 3, 1b): a blast backwards while running, a shove
## sideways while running, a shove while standing. Distance along the push in the 0.4 s after it (m).
func _pushes(a) -> Dictionary:
	var r := {}
	for k in ["back", "side", "stand"]:
		_place(a, _spot + Vector3(-12, 0.9, 0))
		var aim := Vector3(1, 0, 0)
		var st := Vector2.ZERO if k == "stand" else Vector2(1, 0)
		inp[A] = {"m": Vector2.ZERO, "r": Vector2.ZERO, "b": 0, "a": aim}
		await _wait(0.5)
		var t := 0.0
		while t < 0.9:
			inp[A] = {"m": st, "r": st, "b": 0, "a": aim}
			await ticked
			t += DT
		var dir: Vector3 = {"back": Vector3(-1, 0, 0), "side": Vector3(0, 0, 1), "stand": Vector3(0, 0, 1)}[k]
		var kick: float = {"back": 8.0, "side": 5.0, "stand": 3.0}[k]
		var p0: Vector3 = a.global_position
		var v0: float = a.linear_velocity.x   # (the run it had: where it would be without the blast)
		a.apply_central_impulse(dir * kick * a.mass)
		t = 0.0
		while t < 0.4:
			await ticked
			t += DT
		r["push_" + k] = snappedf((a.global_position - p0).dot(dir), 0.01)
		if k == "back":
			r["push_back_lost"] = snappedf(v0 * 0.4 + float(r.push_back), 0.01)   # (metres behind an unhit run)
	inp[A] = {"m": Vector2.ZERO, "r": Vector2.ZERO, "b": 0, "a": Vector3(1, 0, 0)}
	return r


func _push_checks(pn: String, r: Dictionary) -> void:
	# a blast backwards while running throws you back (it used to be turned to the stick: 0.07 m lost)
	_check(pn + "_push_back_keeps_dir", float(r.push_back_lost) >= 0.3, r.push_back_lost)
	# a shove from the side while running carries you sideways (it used to be turned to the stick at once)
	_check(pn + "_push_side_keeps_dir", float(r.push_side) >= 0.25, r.push_side)
	# a standing body can be shoved (the stop brake only brakes your own walking)
	_check(pn + "_push_stand_moves", float(r.push_stand) >= 0.15, r.push_stand)


## Deadline's speed effects, on the real mode code (review 3, 1b: they were forces the crisp controller
## cancelled): ADRENAL SHOT's sprint bonus (about the old +0.64 m/s) and the NERVE GAS cloud's slow (about x0.8).
func _deadline_speed_fx(a) -> void:
	var dm = game.mode
	var s: Dictionary = dm._pstate(A)
	s.st = dm.UP
	var aim := Vector3(1, 0, 0)
	var base: Dictionary = await _trial(a, Vector2(1, 0), aim, 1.5, 0.3, true)
	(s.perks as Array).append("ADRENAL SHOT")
	var adr: Dictionary = await _trial(a, Vector2(1, 0), aim, 1.5, 0.3, true)
	(s.perks as Array).erase("ADRENAL SHOT")
	var gain := float(adr.steady) - float(base.steady)
	m["adrenal_sprint"] = [base.steady, adr.steady]
	_check("adrenal_bonus", gain >= 0.5 and gain <= 0.85, snappedf(gain, 0.01))
	# the gas cloud: the platform moved over the cloud (its test is flat distance), the trap switched on
	var tr: Array = dm.Floor.TRAPS[1]
	var c := Vector3(float(tr[4]), _spot.y, float(tr[5]))
	_plat.global_position = c + Vector3(0, -0.25, 0)
	var from := c + Vector3(-2.4, 0.9, 0)
	var walk: Dictionary = await _trial(a, Vector2(1, 0), aim, 1.0, 0.3, false, from)
	var keep: Dictionary = dm.traps[1]
	dm.traps[1] = {"state": "on", "t": 99.0, "by": 1}
	var gas: Dictionary = await _trial(a, Vector2(1, 0), aim, 1.0, 0.3, false, from)
	dm.traps[1] = keep
	var k := float(gas.steady) / maxf(float(walk.steady), 0.01)
	m["gas_walk"] = [walk.steady, gas.steady]
	_check("gas_slows", k >= 0.75 and k <= 0.85, snappedf(k, 0.01))


func _make_plat(at: Vector3) -> void:
	_plat = StaticBody3D.new()
	var cs := CollisionShape3D.new()
	var bs := BoxShape3D.new()
	bs.size = Vector3(60, 0.5, 60)
	cs.shape = bs
	_plat.add_child(cs)
	game.mode.add_child(_plat)
	_plat.global_position = at + Vector3(0, -0.25, 0)


func _place(p, at: Vector3) -> void:
	# (straight there, not mode.respawn: a mode may respawn at its own spot, e.g. Floor is Lava's start)
	p.global_transform = Transform3D(Basis.looking_at(Vector3(1, 0, 0), Vector3.UP), at)
	p.reset_physics_interpolation()
	p.angular_velocity = Vector3.ZERO
	p.last_v = Vector3.ZERO
	p.knocked = 0.0
	p.eliminated = false
	p.frozen = false
	p.mods = {}
	p.facing = Vector3(1, 0, 0)
	p.aim_flat = p.facing
	p.linear_velocity = Vector3.ZERO


func _hs(p) -> float:
	return Vector2(p.linear_velocity.x, p.linear_velocity.z).length()


## Stick `st` (world x, z) for `on` s (aim `aim`, sprint if `spr`), then let go for `off` s.
## Returns steady speed (mean of the last 0.3 s held), time to 95 % of it, time from letting go to < 0.25 m/s,
## and the angle between the body's forward and the aim at the end of the held part (degrees).
func _trial(p, st: Vector2, aim: Vector3, on: float, off: float, spr: bool, at = null) -> Dictionary:
	_place(p, at if at != null else _spot + Vector3(-st.x, 0.0, -st.y) * 12.0 + Vector3(0, 0.9, 0))
	inp[A] = {"m": Vector2.ZERO, "r": Vector2.ZERO, "b": 0, "a": aim}
	await _wait(0.5)
	var hs: Array = []
	var t := 0.0
	var face := 0.0
	while t < on:
		inp[A] = {"m": st, "r": Vector2(st.x, st.y), "b": 16 if spr else 0, "a": aim}
		await ticked
		t += DT
		hs.append(_hs(p))
		if OS.has_environment("PROFILE_DEBUG"):
			print("t%.2f pos%s v%s g%s kn%.2f mods%s" % [t, str(p.global_position - _spot), str(p.linear_velocity), p._ground() != null, p.knocked, str(p.mods)])
	var f: Vector3 = -p.global_basis.z
	f.y = 0.0
	face = rad_to_deg(f.normalized().angle_to(aim))
	var tail: Array = hs.slice(hs.size() - 18)
	var steady := 0.0
	for v in tail:
		steady += float(v)
	steady /= tail.size()
	var t95 := -1.0
	for i in hs.size():
		if float(hs[i]) >= 0.95 * steady:
			t95 = (i + 1) * DT
			break
	var t_stop := -1.0
	t = 0.0
	while t < off:
		inp[A] = {"m": Vector2.ZERO, "r": Vector2.ZERO, "b": 0, "a": aim}
		await ticked
		t += DT
		if t_stop < 0.0 and _hs(p) < 0.25:
			t_stop = t
	return {"steady": snappedf(steady, 0.01), "t95": snappedf(t95, 0.001), "t_stop": snappedf(t_stop, 0.001), "face_deg": snappedf(face, 0.1)}


## Full speed +x, then the stick straight back (-x): seconds until the body moves -x at 90 % of walk speed.
func _reverse(p, spr := false) -> Dictionary:
	_place(p, _spot + Vector3(-14, 0.9, 0))
	var aim := Vector3(0, 0, -1)   # (aim to the side: a shooter's backpedal multiplier stays out of it)
	inp[A] = {"m": Vector2.ZERO, "r": Vector2.ZERO, "b": 0, "a": aim}
	await _wait(0.5)
	var t := 0.0
	var top := 0.0
	while t < 1.2:
		inp[A] = {"m": Vector2(1, 0), "r": Vector2(1, 0), "b": 16 if spr else 0, "a": aim}
		await ticked
		t += DT
		top = p.linear_velocity.x   # (the speed it runs at when the stick reverses)
	t = 0.0
	var t_rev := -1.0
	var tilt := 0.0
	while t < 1.2:
		inp[A] = {"m": Vector2(-1, 0), "r": Vector2(-1, 0), "b": 16 if spr else 0, "a": aim}
		await ticked
		t += DT
		if OS.has_environment("PROFILE_DEBUG"):
			print("rev t%.2f pos%s v%s g%s top%.2f" % [t, str(p.global_position - _spot), str(p.linear_velocity), p._ground() != null, top])
		tilt = maxf(tilt, rad_to_deg(p.global_basis.y.angle_to(Vector3.UP)) + (90.0 if p.knocked > 0.0 else 0.0))
		if t_rev < 0.0 and p.linear_velocity.x <= -0.9 * top:
			t_rev = t
	inp[A] = {"m": Vector2.ZERO, "r": Vector2.ZERO, "b": 0, "a": aim}
	return {"t_rev": snappedf(t_rev, 0.001), "tilt": snappedf(tilt, 0.1)}


# ------------------------------------------------------------------ profile_net_<mode>: a real lagged client

const LAG := "60,10,0"
var _kids: Array = []
var _t0 := 0
var _client_pid := 0
var _pace_us := 0
var _pace_n := 0


func _net_start() -> void:
	_t0 = Time.get_ticks_msec()
	if Net._port == 0:
		get_tree().create_timer(0.2).timeout.connect(_net_start)
		return
	var path := ProjectSettings.globalize_path("user://lab_profile_net%s.log" % Net.Wallet.lab_tag())
	DirAccess.remove_absolute(path)
	var args := PackedStringArray(["--headless", "--log-file", path])
	if OS.has_feature("editor"):
		args.append_array(["--path", ProjectSettings.globalize_path("res://")])
	args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=Runner", "--lab=profile_net_client", "--fake-lag=%s" % LAG])
	var k := OS.create_process(OS.get_executable_path(), args)
	if k > 0:
		_kids.append(k)
	set_process(true)


## --fixed-fps runs frames flat out: hold each to its 60 Hz slot, so the client (real time) sees a real server.
func _pace() -> void:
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


func _process(dt: float) -> void:
	if Net.lab == "profile_net_client":
		_client_frame(dt)
		return
	if not Net.lab.begins_with("profile_net_") or _done:
		return
	_pace()
	if Time.get_ticks_msec() - _t0 > 150000:   # (wall clock: the spawned client loads in real time)
		_check("finished", false, "timed out (client %s)" % ("joined" if _client_pid != 0 else "never joined"))
		_finish()
		return
	if _client_pid != 0 or game.mode == null:
		return
	for pid in Net.players:
		if str(Net.players[pid].name) == "Runner" and game.players_by_peer.has(pid) and game.get("_state") == "play":
			_client_pid = pid
			_net_server_go.call_deferred(pid)


func _net_server_go(pid: int) -> void:
	await get_tree().create_timer(2.0).timeout   # (the client builds the level and gets its body first)
	var host = game.players_by_peer.get(1)
	_spot = (host as Node3D).global_position + Vector3(0, 150, 0) if host != null else Vector3(0, 150, 0)
	_make_plat(_spot)
	var p = game.players_by_peer.get(pid)
	if p == null:
		_check("client_body", false, "gone")
		_finish()
		return
	_place(p, _spot + Vector3(-12, 0.9, 0))
	m["server_profile"] = _prof_name()
	await get_tree().create_timer(1.0).timeout
	_c_go.rpc_id(pid, _spot)
	# the server's own view of the same run (it sees the input a lag later)
	var top := 0.0
	var t0 := Time.get_ticks_msec()
	while Time.get_ticks_msec() - t0 < 2500 and is_instance_valid(p):
		await get_tree().physics_frame
		top = maxf(top, _hs(p))
	m["server_top"] = snappedf(top, 0.01)


@rpc("authority", "call_remote", "reliable")
func _c_go(_at: Vector3) -> void:
	_go = true


@rpc("any_peer", "call_remote", "reliable")
func _s_report(d: Dictionary) -> void:
	if not multiplayer.is_server():
		return
	for k in d:
		m["client_" + str(k)] = d[k]
	var pf: Dictionary = Profiles.move(game.mode)
	var w := float(pf.walk)
	_check("agree_profile", str(d.get("profile", "")) == str(m.get("server_profile", "?")) and str(d.profile) == "shooter", [d.get("profile"), m.get("server_profile")])
	_check("client_reaches_walk", float(d.get("steady", 0.0)) >= 0.9 * w and float(d.get("steady", 0.0)) <= w * 1.1, [d.get("steady"), w])
	_check("client_t90_ms", float(d.get("t90_ms", -1)) > 0.0 and float(d.get("t90_ms", -1)) < 600.0, d.get("t90_ms"))   # (lag + snapshot interpolation + the 0.1 s start: no prediction yet)
	_check("client_anim_speed", float(d.get("anim_speed", 0.0)) >= 0.8 * w, d.get("anim_speed"))
	var pc: Dictionary = Profiles.CAM.shooter
	_check("client_cam_profile", is_equal_approx(float(d.get("cam_follow", 0.0)), float(pc.follow)), d.get("cam_follow"))
	_check("client_sprint_fov", float(d.get("fov_sprint", 0.0)) - float(d.get("fov_walk", 0.0)) >= 0.75 * float(pc.speed_fov), [d.get("fov_walk"), d.get("fov_sprint")])
	await get_tree().create_timer(0.5).timeout   # (server_top finishes)
	_finish()


# client side
var _go := false
var _press_ms := 0
var _hist: Array = []        # [ms, drawn position] over the last 200 ms
var _mid := []               # [ms, drawn position] 1 s after the press (steady speed from there)
var _top := 0.0
var _t90 := -1
var _sent := false
var _anim := 0.0
var _fov_walk := -1.0
var _fov_top := 0.0


## Holds W (camera behind, looking -z: straight along the aim, so no strafe multiplier) for 2 s of wall clock,
## then W + sprint for 1.5 s (the camera's speed FOV).
## Steady speed = drawn distance from 1 s to 2 s after the press; the time to 90 % from a 200 ms window (a
## frame-to-frame speed jumps with each 30 Hz snapshot and the jitter).
func _client_frame(_dt: float) -> void:
	if not _go or _sent:
		return
	var me = game.players_by_peer.get(multiplayer.get_unique_id())
	if me == null or not is_instance_valid(me) or game.rig == null:
		return
	var now := Time.get_ticks_msec()
	if _press_ms == 0:
		game.rig.yaw = 0.0
		_press_ms = now
	Input.action_press("move_up")
	var pos: Vector3 = me.global_position   # (where the puppet is drawn)
	_hist.append([now, pos])
	while _hist.size() > 2 and now - int(_hist[1][0]) >= 200:
		_hist.pop_front()
	var span := now - int(_hist[0][0])
	if span >= 180:
		var d: Vector3 = pos - (_hist[0][1] as Vector3)
		var v := Vector2(d.x, d.z).length() / (span * 0.001)
		var w := float(Profiles.move(game.mode).walk)
		if _t90 < 0 and v >= 0.9 * w:
			_t90 = now - span / 2 - _press_ms   # (the window's middle)
	_anim = maxf(_anim, float(me.get("_speed")))
	if _mid.is_empty() and now - _press_ms >= 1000:
		_mid = [now, pos]
	if now - _press_ms > 2000 and _fov_walk < 0.0:
		var dd: Vector3 = pos - (_mid[1] as Vector3)
		_top = Vector2(dd.x, dd.z).length() / ((now - int(_mid[0])) * 0.001)
		_fov_walk = game.rig.cam.fov
	if _fov_walk >= 0.0:
		# then sprint 1.5 s: the camera profile widens the view at speed
		Input.action_press("sprint")
		_fov_top = maxf(_fov_top, game.rig.cam.fov)
	if now - _press_ms > 3500:
		Input.action_release("move_up")
		Input.action_release("sprint")
		_sent = true
		_s_report.rpc_id(1, {"profile": Profiles.name_of(game.mode), "steady": snappedf(_top, 0.01), "t90_ms": _t90, "anim_speed": snappedf(_anim, 0.01),
			"fov_walk": snappedf(_fov_walk, 0.1), "fov_sprint": snappedf(_fov_top, 0.1), "cam_follow": float(Profiles.cam(game.mode).follow)})
