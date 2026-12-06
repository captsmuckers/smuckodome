extends Node
## Platformer-feel lab (./lab.sh feel_lobby, feel_deadline, feel_tltw; any mode: feel_<mode id>, but a mode whose
## own bots shoot or shove (paintball) disturbs it): the Floor is
## Lava movement went to every mode on 2026-12-05. Runs in the real mode, on a private platform high above the
## level (so nothing of the level is in the way), with two lab bodies (peers 950, 951) the lab drives itself.
## Checks:
##   jumps (human input, has "r"): a held jump ~1.45 m and under 1 s in the air, a tapped one is a short hop, a
##     sprint jump keeps its speed to the landing, letting go of the stick keeps the momentum, the body never
##     tilts on runs and jumps
##   bot_tap: a bot's / lab script's one-tick jump (no "r") is still a full jump (bots weren't written to hold it)
##   launch: a trampoline-style launch (vy = 9.5) flies on plain gravity (~4.6 m), not the faster platformer arc
##   tramp: three bounces on a lab trampoline (lands, gets thrown back up at 9.5 m/s, like toys.gd's) and the
##     landing after: never knocked down (owner 2026-12-05: no falling over after the trampoline); in the lobby
##     also on the yard's real trampoline (tramp_yard)
##   long_drop / short_drop: a 6 m drop and a 1.5 m hop down don't knock you over (landing is never a hit)
##   slap: knocks the victim down and the body really falls over (tilt > 45 deg, like before: the upright lock
##     lets go), then the victim gets up and stands straight again (locked, tilt < 3 deg)
##   hit: a hard sideways hit (13 m/s at once, a car) knocks you down
##   held: someone holding you lets you dangle (unlocked); drunk (mods upright < 1) wobbles (unlocked)
##   shadow: the net flags carry the shadow + pose bits in this mode (64, 128)

var game
var m := {}
var fails: Array = []
var inp := {}
var _done := false
var _plat: StaticBody3D = null
var _spot := Vector3.ZERO
signal ticked
const Yard = preload("res://scripts/lobby/yard.gd")

const A := 950   # the jumper
const B := 951   # the victim


func _ready() -> void:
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
		t += 1.0 / 60.0


func _until(cond: Callable, max_s := 40.0) -> bool:
	var t := 0.0
	while not cond.call():
		if t > max_s:
			return false
		await ticked
		t += 1.0 / 60.0
	return true


func _check(what: String, ok: bool, got = null) -> void:
	m[what] = ok if got == null else got
	if not ok:
		fails.append("%s (got %s)" % [what, str(got)])


func _p(pid: int):
	return game.players_by_peer.get(pid)


func _spawn(pid: int):
	var d: Dictionary = game.mode.spawn_data(pid)
	d.merge({"peer": pid, "name": "Feel%d" % (pid - 949), "color": Color.from_hsv(fmod(pid * 0.27, 1.0), 0.6, 0.9)})
	var p = game.spawn("player", _spot + Vector3(0, 1.2, 0), d)
	if game.mode.has_method("on_player_spawned"):
		game.mode.on_player_spawned(p)
	return p


func _place(p, at: Vector3) -> void:
	game.mode.respawn(p, at)
	p.knocked = 0.0
	p.eliminated = false
	p.frozen = false
	p.mods = {}
	p.facing = Vector3(1, 0, 0)
	p.aim_flat = p.facing


func _tilt(p) -> float:
	return rad_to_deg(p.global_basis.y.angle_to(Vector3.UP))


func _run() -> void:
	await _until(func(): return game.mode != null and game.players_by_peer.has(1) and game.get("_state") == "play", 120.0)
	if Net.lab == "feel_show":
		await _show()
		return
	await _wait(3.0)   # (round starts, spawns and teleports settle first)
	# a private 40 x 40 m platform 60 m above the host's spawn
	_spot = (game.players_by_peer[1] as Node3D).global_position + Vector3(0, 60, 0)
	_plat = StaticBody3D.new()
	var cs := CollisionShape3D.new()
	var bs := BoxShape3D.new()
	bs.size = Vector3(40, 0.5, 40)
	cs.shape = bs
	_plat.add_child(cs)
	game.mode.add_child(_plat)
	_plat.global_position = _spot + Vector3(0, -0.25, 0)
	var a = _spawn(A)
	var b = _spawn(B)
	if a == null or b == null:
		_check("spawned", false, [a, b])
		_finish()
		return
	await _wait(1.0)   # (a mode may move a new body to its own spawn first: paintball's team spawns)
	_place(b, _spot + Vector3(-15, 0.9, 15))   # (out of the jumper's lane)
	await _jumps(a)
	await _launch(a)
	await _drops(a)
	await _knocks(a, b)
	_check("flags_shadow_pose", (int(a.net_flags) & (64 | 128)) == (64 | 128), int(a.net_flags) & 192)
	_finish()


## One jump: run-up `run` s with the stick +x (sprint if `spr`), jump held `hold` s, stick let go at take-off
## if `let_go`. Human input (with "r") unless `bot`. Returns rise, air time, speeds and the max tilt.
func _jump(a, run: float, spr: bool, hold: float, let_go := false, bot := false) -> Dictionary:
	_place(a, _spot + Vector3(-14, 0.9, 0))
	await _wait(0.4)
	var y0: float = a.global_position.y
	var r := {"rise": 0.0, "air": 0.0, "off_hs": 0.0, "land_hs": 0.0, "tilt": 0.0}
	var t := 0.0
	var j0: int = int(a.pk_stats.jumps)
	var off_t := -1.0
	var top := y0
	while t < run + 2.5:
		var mv := Vector2(1, 0) if (t < run or (not let_go and t < run + 1.0)) else Vector2.ZERO
		var btn := (16 if spr and t < run + 0.05 else 0) | (1 if t >= run and t < run + hold else 0)
		var d := {"m": mv, "b": btn, "a": Vector3(1, 0, 0)}
		if not bot:
			d["r"] = mv
		inp[A] = d
		await ticked
		t += 1.0 / 60.0
		var v: Vector3 = a.linear_velocity
		var hs := Vector2(v.x, v.z).length()
		if OS.has_environment("FEEL_DEBUG"):
			print("t%.2f pos%s v%s g%s kind%d kn%.2f fr%s" % [t, str(a.global_position - _spot), str(v), a._ground() != null, a._air_kind, a.knocked, a.frozen])
		r.tilt = maxf(float(r.tilt), _tilt(a))
		if int(a.pk_stats.jumps) == j0:
			r.off_hs = hs
			y0 = a.global_position.y
			continue
		if off_t < 0.0:
			off_t = t
		top = maxf(top, a.global_position.y)
		if t - off_t > 0.15 and a._ground() != null and v.y <= 0.1 and float(r.air) == 0.0:
			r.air = t - off_t
			r.land_hs = hs
			break
	r.rise = top - y0
	inp[A] = {"m": Vector2.ZERO, "b": 0, "r": Vector2.ZERO}
	for k in r:
		r[k] = snappedf(float(r[k]), 0.01)
	return r


func _jumps(a) -> void:
	var hold: Dictionary = await _jump(a, 0.3, false, 0.6)
	var tap: Dictionary = await _jump(a, 0.3, false, 0.05)
	var sprint: Dictionary = await _jump(a, 1.2, true, 0.6)
	var let_go: Dictionary = await _jump(a, 1.2, true, 0.6, true)
	var bot: Dictionary = await _jump(a, 0.3, false, 1.0 / 60.0, false, true)
	m["jump_hold"] = hold
	m["jump_tap"] = tap
	m["jump_sprint"] = sprint
	m["jump_let_go"] = let_go
	m["jump_bot_tap"] = bot
	var h := float(hold.rise)
	if h < 1.3 or h > 1.65:
		fails.append("held jump %.2f m (want 1.3-1.65)" % h)
	if float(hold.air) > 1.0 or float(hold.air) <= 0.0:
		fails.append("held jump %.2f s in the air (floaty, or never landed)" % float(hold.air))
	if float(tap.rise) > 0.6 * h:
		fails.append("a tap isn't a short hop (%.2f vs %.2f m)" % [float(tap.rise), h])
	if float(sprint.off_hs) < 6.5 or float(sprint.air) <= 0.0:
		fails.append("the sprint jump didn't run (%.2f m/s) or never landed" % float(sprint.off_hs))
	if float(sprint.land_hs) < 0.9 * float(sprint.off_hs):
		fails.append("sprint speed lost in the air (%.2f -> %.2f m/s)" % [float(sprint.off_hs), float(sprint.land_hs)])
	if float(let_go.land_hs) < 0.75 * float(let_go.off_hs):
		fails.append("no stick in the air brakes you hard (%.2f -> %.2f m/s)" % [float(let_go.off_hs), float(let_go.land_hs)])
	if float(bot.rise) < 1.3:
		fails.append("a bot's one-tick jump is a short hop (%.2f m): bots don't hold jump" % float(bot.rise))
	for r in [hold, tap, sprint, let_go]:
		if float(r.tilt) > 3.0:
			fails.append("the body tilts %.1f deg on runs and jumps" % float(r.tilt))
			break


func _launch(a) -> void:
	_place(a, _spot + Vector3(0, 0.9, 6))
	await _wait(0.4)
	var y0: float = a.global_position.y
	a.linear_velocity = Vector3(0, 9.5, 0)
	var top := y0
	var ko := 0.0
	await _wait(0.1)
	while a.linear_velocity.y > 0.0:
		top = maxf(top, a.global_position.y)
		ko = maxf(ko, a.knocked)
		await ticked
	_check("launch_rise", top - y0 > 4.0, snappedf(top - y0, 0.01))
	await _until(func(): return a._ground() != null, 4.0)
	_check("launch_no_knock", maxf(ko, a.knocked) <= 0.0, snappedf(maxf(ko, a.knocked), 0.01))
	await _wait(0.5)
	# a trampoline: every landing throws you straight back up (set like toys.gd / big_rick do it: the velocity
	# only, so the launch itself must not count as a hit either)
	_place(a, _spot + Vector3(0, 0.9, 6))
	await _wait(0.4)
	var worst := 0.0
	var bounces := 0
	var t := 0.0
	while t < 8.0 and bounces < 4:
		worst = maxf(worst, a.knocked)
		if bounces < 3 and a._ground() != null and a.linear_velocity.y < 1.0:
			a.linear_velocity.y = 9.5
			bounces += 1
			await _wait(0.3)
		elif bounces == 3 and a._ground() != null and a.linear_velocity.y > -0.5:
			bounces = 4   # (the last landing, no bounce)
		await ticked
		t += 1.0 / 60.0
	await _wait(0.5)
	worst = maxf(worst, a.knocked)
	_check("tramp_bounces", bounces == 4, bounces)
	_check("tramp_no_knock", worst <= 0.0, snappedf(worst, 0.01))
	if game.mode.get("toys") != null:   # (the lobby)
		await _tramp_yard(a)


## The yard's real trampoline (lobby): dropped onto it from 3 m, it bounces you a few times; never knocked.
func _tramp_yard(a) -> void:
	var tp := Vector3(Yard.TRAMP.x, Yard.TRAMP_TOP + 3.9, Yard.TRAMP.z)
	_place(a, tp)
	var worst := 0.0
	var ups := 0          # take-offs off the mat (upward speed > 5 m/s after falling)
	var was_down := true
	var t := 0.0
	while t < 5.0:
		worst = maxf(worst, a.knocked)
		var vy: float = a.linear_velocity.y
		if vy > 5.0 and was_down:
			ups += 1
			was_down = false
		elif vy < -1.0:
			was_down = true
		await ticked
		t += 1.0 / 60.0
	_check("tramp_yard_no_knock", worst <= 0.0, snappedf(worst, 0.01))
	_check("tramp_yard_bounces", ups >= 2, ups)
	_place(a, _spot + Vector3(0, 0.9, 6))
	await _wait(0.5)


func _drops(a) -> void:
	_place(a, _spot + Vector3(6, 6.9, 0))
	var knocked := await _until(func(): return a.knocked > 0.0, 2.5)
	_check("long_drop_no_knock", not knocked, snappedf(a.knocked, 0.01))
	await _until(func(): return a.knocked <= 0.0, 3.0)
	_place(a, _spot + Vector3(6, 2.4, 0))
	knocked = await _until(func(): return a.knocked > 0.0, 1.5)
	_check("short_drop_no_knock", not knocked, snappedf(a.knocked, 0.01))


func _knocks(a, b) -> void:
	var place := func():
		_place(a, _spot + Vector3(0, 0.9, -6))
		_place(b, _spot + Vector3(0.9, 0.9, -6))
	place.call()
	await _wait(0.6)
	_check("victim_locked_standing", b._up_own and b.axis_lock_angular_x, [b._up_own, b.axis_lock_angular_x])
	a.slap_cd = 0.0
	a._slap()
	_check("slap_knocks", b.knocked > 0.7, snappedf(b.knocked, 0.01))
	var tilt := 0.0
	var t := 0.0
	while t < 1.2:
		await ticked
		t += 1.0 / 60.0
		tilt = maxf(tilt, _tilt(b))
	_check("slap_falls_over_deg", tilt > 45.0, snappedf(tilt, 0.1))
	var up := await _until(func(): return b.knocked <= 0.0 and b._up_own and _tilt(b) < 3.0, 6.0)
	_check("gets_up_straight", up, [snappedf(b.knocked, 0.01), b._up_own, snappedf(_tilt(b), 0.1)])
	# a hard hit from the side (a car, a thrown fridge): dv > 9 knocks you down
	b.slap_immune = 0.0
	await _wait(1.2)
	b.linear_velocity = Vector3(0, 0, 13.0)
	await _wait(2.0 / 60.0)
	_check("hit_knocks", b.knocked > 0.0, snappedf(b.knocked, 0.01))
	await _until(func(): return b.knocked <= 0.0, 4.0)
	await _wait(1.0)
	# held by someone: no lock (you dangle); drunk: no lock (the wobble is the joke)
	b.set_meta("grabbers", 1)
	await _wait(0.1)
	_check("held_unlocked", not b.axis_lock_angular_x, b.axis_lock_angular_x)
	b.set_meta("grabbers", 0)
	b.mods = {"upright": 0.5}
	await ticked
	await ticked
	if b.mods.has("upright"):   # (the lobby's bar sets everyone's mods from their buzz each tick; lab drunk covers it there)
		_check("drunk_unlocked", not b.axis_lock_angular_x, b.axis_lock_angular_x)
	b.mods = {}
	await _wait(0.5)
	_check("relocked", b.axis_lock_angular_x, b.axis_lock_angular_x)


## --lab=feel_show (not in lab.sh; never quits, for screenshots in any --mode): a lab body (peer 950) stands
## 2 m to the host's right (+x) and jumps on the spot, jump held 0.5 s every 1.3 s (FEEL_SHOW_EVERY=s), so a
## --screenshot (aim it with --cam) catches it and its shadow mid-air. (A lab body, not the host: game.gd
## writes the host's own input every tick.) FEEL_DEBUG=1 prints where it is.
func _show() -> void:
	await _wait(1.0)
	var off := Vector3(2, 0, 0)
	if OS.has_environment("FEEL_SHOW_AT"):   # x,z from the host (default 2,0)
		var v := OS.get_environment("FEEL_SHOW_AT").split_floats(",")
		off = Vector3(v[0], 0, v[1])
	_spot = (game.players_by_peer[1] as Node3D).global_position + off
	var a = _spawn(A)
	await _wait(0.5)
	game.mode.respawn(a, _spot + Vector3(0, 0.3, 0))
	var every := float(OS.get_environment("FEEL_SHOW_EVERY")) if OS.has_environment("FEEL_SHOW_EVERY") else 1.3
	var t := 0.0
	while true:
		var held := fmod(t, every) < 0.5
		inp[A] = {"m": Vector2.ZERO, "r": Vector2.ZERO, "b": 1 if held else 0, "a": Vector3(0, 0, 1)}
		await ticked
		t += 1.0 / 60.0
		if OS.has_environment("FEEL_DEBUG") and fmod(t, 0.5) < 1.0 / 60.0:
			print("show t%.1f jumps %d at %s" % [t, int(a.pk_stats.jumps), str(a.global_position)])


func _finish() -> void:
	if _done:
		return
	_done = true
	if not fails.is_empty():
		m["FAIL"] = "; ".join(PackedStringArray(fails))
	print("LAB %s %s" % [Net.lab, JSON.stringify(m)])
	inp.clear()
	for pid in [A, B]:
		var p = _p(pid)
		if p != null:
			game.despawn(p.eid)
	get_tree().quit()
