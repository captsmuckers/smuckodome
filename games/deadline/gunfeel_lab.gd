extends Node
## DEADLINE gun-feel lab (./lab.sh deadline_gunfeel; game_feel_guide.md steps 2-3, "Feel is measured as a
## client"): a real --join client with --fake-lag=60,10,0 (a 60 ms round trip, +-10 ms jitter) aims and
## clicks like a person; the host (held to real time) moves the pieces and reads the client's reports.
## This node exists on both peers (game.gd build_static adds it for deadline_gunfeel*), so its RPCs line up.
## Steps (each: the client aims, settles, presses LMB, reports ~1 s later):
##   fire       a P9 round at a coworker's body: the flash + sound play on the physics frame the press is read
##              (delay: wall-clock us from the press to the effect, and physics frames: must be <= 1), one local
##              shot = one server shot, no echo of it reached the client, a predicted hit marker, confirmed
##   miss       at the wall beside him: a shot, no prediction, nothing cancelled
##   head       at his head, aimed down sights: confirmed as a headshot (its own mark and sound on top of the predicted tick)
##   refuse     the server empties the gun just before the press (the client can't know): the client plays
##              its shot, the server refuses, the client cuts it (its effects gone at once, the marker cancelled)
##   known      empty, and the client knows it: no shot at all (the dry click only), nothing to cut
##   hold       1.2 s of held trigger: the client's shots = the server's, no echo
##   reload     R: the reload starts locally on the press (its sound), the server's echo of it stays away
##   hurt       a coworker hits the client: one damage arc
##   spread     0.5 s of hip fire with the SMG: every round's deviation from the crosshair is the same on the client
##              (its own tracer / ray) and on the server (the real shot): the spread is seeded per shot (review 3)
##   wrong      the client's ray hits a coworker the server doesn't have (one drawn only on the client): the thin
##              predicted marker is cancelled within the round trip + margin, well before a marker's 0.28 s
##   down       last stand while holding the LMG: the client predicts the loaner P9 (its sound and cadence), the
##              drawn shots = the server's, no rifle sound
## Also prints the time-to-kill table from the live numbers (weapon_feel.gd's comment must match it).

const WF = preload("res://scripts/feel/weapon_feel.gd")
const Crowd = preload("res://games/deadline/crowd.gd")
const Audio = preload("res://scripts/audio.gd")
const DL = preload("res://games/deadline/game.gd")
const LAG := "60,10,0"
const STEPS := ["fire", "miss", "head", "refuse", "known", "hold", "reload", "hurt", "spread", "wrong", "down"]

var m                       # the mode (games/deadline/game.gd)
var L := {"t": 0.0, "kid": 0, "si": 0, "phase": "", "wait": 0.0, "rep": {}, "res": {}, "fails": [], "join_ms": 0}
var _cl := {}               # client: the step it's doing
const PHANTOM := 65000      # (wrong) the id of the coworker only the client draws


func tick(dt: float) -> void:
	_pace()
	L.t = float(L.t) + dt
	var f: Array = L.fails
	if int(L.kid) == 0 and float(L.t) > 1.0:
		var path := ProjectSettings.globalize_path("user://lab_dlgunfeel%s.log" % Net.Wallet.lab_tag())
		DirAccess.remove_absolute(path)
		L.log = path
		var args := PackedStringArray(["--headless", "--log-file", path])
		if OS.has_feature("editor"):
			args.append_array(["--path", ProjectSettings.globalize_path("res://")])
		args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=Gunner", "--lab=deadline_gunfeel_client", "--fake-lag=%s" % LAG])
		L.kid = OS.create_process(OS.get_executable_path(), args)
		L.join_ms = Time.get_ticks_msec()
	var pid := 0
	for k in m.game.players_by_peer:
		if int(k) != 1:
			pid = int(k)
	if pid == 0 or not m.pl.has(pid):
		if int(L.kid) != 0 and Time.get_ticks_msec() - int(L.join_ms) > 90000:   # (wall clock: the client loads in real time)
			f.append("the client never joined")
			_end()
		return
	var p = m.game.players_by_peer[pid]
	var s: Dictionary = m.pl[pid]
	if not bool(L.get("downed", false)):
		s.st = DL.UP
	s.hp = 99
	if bool(L.get("downed", false)):
		s.bleed = 30.0   # (last stand lasts the step)
	m.crowd.targets = []
	var zid := int(L.get("zid", -1))
	if m.crowd.z.has(zid):   # (he stands still, facing the gunner)
		var d: Dictionary = m.crowd.z[zid]
		d.x = 0.0
		d.z = -0.5
		d.yaw = atan2(0.0 - p.global_position.x, -0.5 - p.global_position.z)
		d.st = Crowd.S_WALK
	if float(L.t) > 200.0:
		f.append("timed out at step %d" % int(L.si))
		_end()
		return
	if float(L.wait) > 0.0:
		L.wait = float(L.wait) - dt
		return
	var si := int(L.si)
	if si >= STEPS.size():
		_end()
		return
	var step: String = STEPS[si]
	match str(L.phase):
		"":
			_setup(p, s, step)
			L.phase = "go"
		"go":
			var tgt := _target(step)
			L.shots0 = int(m.shots_by.get(pid, 0))
			L.phase = "wait"
			L.st = float(L.t)
			L.rep = {}
			match step:
				"refuse":
					var w: Dictionary = m._cur_weapon(s)
					w.ammo = 0   # (the client still thinks it has 12: no state goes out until it has pressed)
					w.res = 0
					m._st_t = 1.5
			var how := "lmb"
			match step:
				"head":
					how = "ads"   # (aimed down sights: no cone, so the head (small at 6 m) can't be grazed by a hair
					              # of spread that each side sizes from its own velocity)
				"reload":
					how = "r"
				"hurt":
					how = "none"
				"spread":
					m.dev_log.clear()
			var hold := 0.08
			match step:
				"hold":
					hold = 1.2
				"spread":
					hold = 0.5
				"down":
					hold = 0.8
			rpc_id(pid, "_go", si, step, tgt, hold, how)
		"wait":
			if step == "hurt" and not L.has("hurt_done") and float(L.t) - float(L.st) > 1.0:
				L.hurt_done = true
				s.hit_t = 99.0
				m._hurt(pid, 1, Vector2(0.0, -0.5))   # (after the client's step started: its counts are taken)
			if (L.rep as Dictionary).is_empty():
				if float(L.t) - float(L.st) > 25.0:
					f.append("%s: the client never answered" % step)
					_next()
				return
			_check(step, pid, s, L.rep)
			_next()


func _setup(p, s: Dictionary, step: String) -> void:
	for id in m.crowd.z.keys():
		if id != int(L.get("zid", -1)):
			m.crowd.kill(id, Vector2.ZERO, 0, "", true)
	if not m.crowd.z.has(int(L.get("zid", -1))):
		L.zid = m.crowd.spawn(Crowd.INTERN, {"kind": "stairs", "pos": Vector2(0.0, -0.5)}, 1e7, 0.0)
	m.respawn(p, Vector3(-6.0, 1.0, -0.5))
	s.slots = [m._weapon("P9 PISTOL")]
	match step:
		"spread":
			s.slots = [m._weapon("KR-45 SMG")]
		"down":
			s.slots = [m._weapon("MK-40 LMG")]
	s.cur = 0
	s.cd = 0.0
	s.rl = 0.0
	s.ads = false
	s.bloom = 0.0
	var w: Dictionary = m._cur_weapon(s)
	w.ammo = m.mag_of(w)
	if step == "known":
		w.ammo = 0
		w.res = 0
	if step == "reload":
		w.ammo = 3
	if step == "down":
		L.downed = true
		m._go_down(p.peer_id)   # (last stand: the loaner P9, whatever you held)
		s.bleed = 30.0
	m._st_t = 0.0   # (a fresh state goes out now)
	L.wait = 1.0 if step == "known" else 0.6


func _target(step: String) -> Vector3:
	var d: Dictionary = m.crowd.z.get(int(L.get("zid", -1)), {})
	if d.is_empty():
		return Vector3(0, 1, -0.5)
	match step:
		"miss", "spread":
			return Vector3(d.x, 1.0, d.z + 3.5)
		"head":
			return m._head_pos(d)
		"wrong":
			return Vector3(d.x - 2.0, 0.75, d.z + 2.0)   # (open floor: only the client's phantom stands there)
	return Vector3(d.x, 0.75, d.z)


func _check(step: String, pid: int, s: Dictionary, rep: Dictionary) -> void:
	var f: Array = L.fails
	var srv := int(m.shots_by.get(pid, 0)) - int(L.shots0)
	var line := rep.duplicate()
	line["server_shots"] = srv
	line["fired"] = int(s.get("fired", 0))
	(L.res as Dictionary)[step] = line
	var echo := int(rep.get("echo", 0))
	if echo != 0:
		f.append("%s: %d echoes of the client's own shot reached it (doubled flash / sound)" % [step, echo])
	var shots := int(rep.get("shots", 0))
	var hm: Dictionary = rep.get("hm", {})
	match step:
		"fire", "miss", "head":
			if shots != 1 or srv != 1:
				f.append("%s: local shots %d, server shots %d (want 1 / 1)" % [step, shots, srv])
			var dl: Array = rep.get("delays", [])
			if dl.is_empty():
				f.append("%s: no press -> effect timing" % step)
			elif int(dl[0][1]) > 1:
				f.append("%s: the flash came %d physics frames after the press (want the same frame)" % [step, int(dl[0][1])])
			if int(rep.get("late", 0)) != 0:
				f.append("%s: the server fired a shot the client hadn't drawn" % step)
			if step == "miss":
				if int(hm.get("pred", 0)) != 0:
					f.append("miss: predicted a hit on a wall")
			else:
				if int(hm.get("pred", 0)) != 1 or int(hm.get("confirmed", 0)) != 1 or int(hm.get("cancelled", 0)) != 0:
					f.append("%s: hit marker pred / confirmed / cancelled %s" % [step, str(hm)])
				if step == "head" and int(hm.get("upgraded", 0)) != 1:
					f.append("head: the headshot wasn't marked as one (%s)" % str(hm))
		"refuse":
			if shots != 1 or srv != 0:
				f.append("refuse: local shots %d, server shots %d (want 1 drawn, 0 fired)" % [shots, srv])
			if int(rep.get("refused", 0)) < 1 or int(rep.get("cut_shots", 0)) != 1:
				f.append("refuse: refusals %d, shots cut %d (want 1 / 1)" % [int(rep.get("refused", 0)), int(rep.get("cut_shots", 0))])
			if int(rep.get("alive_before", 0)) < 1 or int(rep.get("alive_after", -1)) != 0:
				f.append("refuse: effects alive before / after the cut %d / %d (want >0 / 0)" % [int(rep.get("alive_before", 0)), int(rep.get("alive_after", -1))])
			if int(hm.get("pred", 0)) == 1 and int(hm.get("cancelled", 0)) != 1:
				f.append("refuse: the predicted marker wasn't cancelled (%s)" % str(hm))
		"known":
			if shots != 0 or srv != 0:
				f.append("known: local shots %d, server shots %d (want none: the client knew it was empty)" % [shots, srv])
			if int(rep.get("dry", 0)) != 1:
				f.append("known: dry clicks %d (want 1)" % int(rep.get("dry", 0)))
			if int(rep.get("cut_shots", 0)) != 0:
				f.append("known: something was cut")
		"hold":
			# (a held trigger can end a tick apart on the two sides: the trigger-up count then cuts the drawn
			# shot the server never fired, so what stays drawn must equal what was fired)
			var kept := shots - int(rep.get("cut_shots", 0))
			if srv < 4 or kept != srv or int(rep.get("cut_shots", 0)) > 1:
				f.append("hold: local shots %d (%d cut), server shots %d (want drawn - cut = fired, >= 4)" % [shots, int(rep.get("cut_shots", 0)), srv])
		"reload":
			if int(rep.get("reload_sounds", 0)) < 1:
				f.append("reload: no local reload sound on the press")
			if float(s.get("rl", 0.0)) <= 0.0 and int(m._cur_weapon(s).ammo) <= 3:
				f.append("reload: the server never reloaded")
		"hurt":
			if int(hm.get("hurt", 0)) != 1:
				f.append("hurt: damage arcs %d (want 1)" % int(hm.get("hurt", 0)))
		"spread":
			var dv := WF.dev_match(m.dev_log, pid, rep.get("dev", []))
			line["dev"] = dv
			if int(dv.matched) < 3 or int(dv.wide) < 1 or int(dv.bad) != 0:
				f.append("spread: client vs server deviations %s (want >= 3 matched, some wide, none off)" % str(dv))
		"wrong":
			if int(hm.get("pred", 0)) != 1 or int(hm.get("confirmed", 0)) != 0 or int(hm.get("cancelled", 0)) != 1 or int(hm.get("late", 0)) != 0:
				f.append("wrong: hit marker %s (want 1 predicted, cancelled, never confirmed)" % str(hm))
			var cms := int(rep.get("cancel_ms", -1))
			if cms < 0 or cms >= 280:
				f.append("wrong: the wrong marker went after %d ms (want under a marker's 280 ms)" % cms)
			if str(rep.get("showing", "x")) != "":
				f.append("wrong: a marker still showing after the cancel (%s)" % str(rep.get("showing", "")))
			if shots != 1 or srv != 1:
				f.append("wrong: local shots %d, server shots %d (want 1 / 1)" % [shots, srv])
		"down":
			var kept := shots - int(rep.get("cut_shots", 0))
			if int(s.st) != DL.DOWN:
				f.append("down: the client wasn't down on the server (state %d)" % int(s.st))
			if srv < 2 or kept != srv:
				f.append("down: local shots %d (%d cut), server shots %d (want drawn - cut = fired, >= 2)" % [shots, int(rep.get("cut_shots", 0)), srv])
			if int(rep.get("p9_snd", 0)) != shots or int(rep.get("lmg_snd", 0)) != 0:
				f.append("down: local P9 sounds %d / LMG sounds %d for %d shots (want the P9 for every one)" % [int(rep.get("p9_snd", 0)), int(rep.get("lmg_snd", 0)), shots])


func _next() -> void:
	L.downed = false
	L.si = int(L.si) + 1
	L.phase = ""
	L.wait = 0.3


func _end() -> void:
	if int(L.kid) > 0:
		OS.kill(int(L.kid))
	var f: Array = L.fails
	var lp := str(L.get("log", ""))
	if lp != "":
		var fa := FileAccess.open(lp, FileAccess.READ)
		if fa != null and fa.get_as_text().count("SCRIPT ERROR") > 0:
			f.append("client script errors (%s)" % lp.get_file())
	var delays: Array = []
	for k in ["fire", "miss", "head"]:
		var r: Dictionary = (L.res as Dictionary).get(k, {})
		for d in r.get("delays", []):
			delays.append("%.1f ms / %d frames" % [float(d[0]) / 1000.0, int(d[1])])
	m.lab_m["press_to_flash"] = delays
	m.lab_m["steps"] = L.res
	m.lab_m["ttk"] = ttk()
	m.lab_m["refusals_sent"] = m.refusals
	m.lab_m["result"] = "ok" if f.is_empty() else "FAIL"
	if not f.is_empty():
		m.lab_m["problems"] = f.slice(0, 14)
	m.lab_report()


## Hits to kill a coworker at rounds 1, 3 and 8 with the guns, body and head (the design table).
func ttk() -> Dictionary:
	var out := {}
	for r in [1, 3, 8]:
		var hp: float = m.hp_for(r)
		var row := {}
		for g in ["P9 PISTOL", "KR-45 SMG", "AR-7 RIFLE", "MK-40 LMG", "DMR-14 MARKSMAN"]:
			var dmg := float(DL.WEAPONS[g].dmg)
			row[g] = "%d/%d" % [ceili(hp / dmg), ceili(hp / (dmg * DL.HEAD_X))]
		out["r%d" % r] = row
	return out


## The host keeps to real time (the client does): one tick per 1/60 s.
func _pace() -> void:
	var us := Time.get_ticks_usec()
	if int(L.get("pace_us", 0)) == 0:
		L.pace_us = us
		L.pace_n = 0
	L.pace_n = int(L.pace_n) + 1
	var due: int = int(L.pace_us) + int(L.pace_n) * 1000000 / 60
	if due > us:
		OS.delay_usec(due - us)
	elif us - due > 200000:
		L.pace_us = us
		L.pace_n = 0


@rpc("any_peer", "call_remote", "reliable")
func _rep(si: int, v: Dictionary) -> void:
	if multiplayer.is_server() and int(L.si) == si:
		L.rep = v


# ------------------------------------------------------------------ the client side

@rpc("authority", "call_remote", "reliable")
func _go(si: int, step: String, tgt: Vector3, hold: float, how: String) -> void:
	_cl = {"si": si, "step": step, "tgt": tgt, "t": 0.0, "hold": hold, "how": how, "down": false, "up": false}
	var g = m._gls
	_cl.base = {"shots": int(g.stats.shots) if g != null else 0, "cut": int(g.stats.cut_shots) if g != null else 0,
		"echo": m.gf_echo, "late": m.gf_late, "refused": m.gf_refused, "hm": (m._ghm.stats as Dictionary).duplicate() if m._ghm != null else {},
		"dry": int(Audio.tally.get("dl_dryfire", 0)), "rl": int(Audio.tally.get("dl_reload_start", 0)), "delays": m.gf_delays.size()}
	if step == "refuse":
		_cl.watch = true
	_cl.base.p9 = int(Audio.tally.get(str(DL.GUN_SFX["P9 PISTOL"][0]), 0))
	_cl.base.lmg = int(Audio.tally.get(str(DL.GUN_SFX["MK-40 LMG"][0]), 0))
	m.gf_dev.clear()


func _process(dt: float) -> void:
	if _cl.is_empty() or m == null or bool(_cl.get("sent", false)):
		return
	_cl.t = float(_cl.t) + dt
	var rig = m.game.rig
	var cam := get_viewport().get_camera_3d()
	if rig == null or cam == null:
		return
	if not bool(_cl.down):
		var d: Vector3 = (_cl.tgt as Vector3) - cam.global_position
		if d.length() > 0.01:
			d = d.normalized()
			rig.yaw = atan2(-d.x, -d.z)
			rig.pitch = clampf(rad_to_deg(asin(clampf(d.y, -1.0, 1.0))), rig.PITCH_MIN, rig.PITCH_MAX)
	var t: float = _cl.t
	if str(_cl.how) == "ads" and not _cl.has("rmb"):
		_cl.rmb = true
		_mouse(MOUSE_BUTTON_RIGHT, true)
	if str(_cl.step) == "wrong" and t >= 0.5 and t < 1.6:
		_phantom()
	if t >= 1.0 and not bool(_cl.down):
		_cl.down = true
		m.gf_press = {"us": Time.get_ticks_usec(), "f": -1}
		_btn(str(_cl.how), true)
	if bool(_cl.down) and not bool(_cl.up) and t >= 1.0 + float(_cl.hold):
		_cl.up = true
		_btn(str(_cl.how), false)
		if _cl.has("rmb"):
			_mouse(MOUSE_BUTTON_RIGHT, false)
	# refuse: watch the predicted shot's effects until the refusal cuts them
	if bool(_cl.get("watch", false)) and m._gls != null:
		var a: int = m._gls.alive()
		if int(m.gf_refused) == int((_cl.base as Dictionary).refused):
			_cl.alive_before = maxi(int(_cl.get("alive_before", 0)), a)
		elif not _cl.has("alive_after"):
			_cl.alive_after = a
	if t >= 2.4 + float(_cl.hold):
		_cl.sent = true
		var b: Dictionary = _cl.base
		var g = m._gls
		var hm := {}
		if m._ghm != null:
			for k in m._ghm.stats:
				hm[k] = int(m._ghm.stats[k]) - int((b.hm as Dictionary).get(k, 0))
		var rep := {"shots": int(g.stats.shots) - int(b.shots), "cut_shots": int(g.stats.cut_shots) - int(b.cut),
			"echo": m.gf_echo - int(b.echo), "late": m.gf_late - int(b.late), "refused": m.gf_refused - int(b.refused), "hm": hm,
			"dry": int(Audio.tally.get("dl_dryfire", 0)) - int(b.dry), "reload_sounds": int(Audio.tally.get("dl_reload_start", 0)) - int(b.rl),
			"delays": m.gf_delays.slice(int(b.delays)), "rtt_ms": int(m._gf_rtt() * 1000.0), "n": int(g.n)}
		if _cl.has("alive_before"):
			rep["alive_before"] = int(_cl.alive_before)
			rep["alive_after"] = int(_cl.get("alive_after", -1))
		match str(_cl.step):
			"spread":
				rep["dev"] = m.gf_dev.duplicate()
			"wrong":
				rep["cancel_ms"] = int(m._ghm.last_cancel_ms) if m._ghm != null else -1
				rep["showing"] = str(m._ghm.showing()) if m._ghm != null else "x"
			"down":
				rep["p9_snd"] = int(Audio.tally.get(str(DL.GUN_SFX["P9 PISTOL"][0]), 0)) - int(b.p9)
				rep["lmg_snd"] = int(Audio.tally.get(str(DL.GUN_SFX["MK-40 LMG"][0]), 0)) - int(b.lmg)
		m.gf_press = {}
		rpc_id(1, "_rep", int(_cl.si), rep)


## (wrong) A coworker only this client draws, where it aims (the headless client's drawn crowd is lab_pos):
## its ray hits him, the server's finds nobody. Put back every frame (a crowd packet drops unknown ids).
func _phantom() -> void:
	var y0 := 0.0
	for id in m.crowd.lab_pos:
		if int(id) != PHANTOM:
			y0 = (m.crowd.lab_pos[id][1] as Vector3).y
			break
	var at := Vector3((_cl.tgt as Vector3).x, y0, (_cl.tgt as Vector3).z)
	m.crowd.lab_pos[PHANTOM] = [at, at, Time.get_ticks_msec() * 0.001]


func _btn(how: String, down: bool) -> void:
	if how == "none":
		return
	if how == "r":
		var e := InputEventKey.new()
		e.physical_keycode = KEY_R
		e.keycode = KEY_R
		e.pressed = down
		Input.parse_input_event(e)
		return
	var mb := InputEventMouseButton.new()
	mb.button_index = MOUSE_BUTTON_LEFT
	mb.pressed = down
	Input.parse_input_event(mb)


func _mouse(button: MouseButton, down: bool) -> void:
	var mb := InputEventMouseButton.new()
	mb.button_index = button
	mb.pressed = down
	Input.parse_input_event(mb)
