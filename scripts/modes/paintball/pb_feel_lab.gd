extends Node
## BACKYARD PAINTBALL gun-feel lab (./lab.sh paintball_gunfeel; game_feel_guide.md steps 2-3): a real
## --join client with --fake-lag=60,10,0 aims and clicks like a person; the host (held to real time) sets the
## scene and reads the client's reports. On both peers (paintball.gd _init adds it), so its RPCs line up.
## Steps (the client aims, settles, presses, reports ~1.4 s later):
##   fire     a MARKER ball at an enemy's body: the paint puff + the pop play on the physics frame the press is
##            read (<= 1 frame), one local shot = one server shot, my ball isn't drawn twice (the server's copy
##            only splats), a predicted hit marker, confirmed
##   miss     into the sky: a shot, no prediction
##   head     at the enemy's head: confirmed as a headshot
##   refuse   the server empties the marker just before the press (the client can't know): it draws its
##            shot, the server refuses, the client cuts it (gone at once) and cancels the marker
##   known    empty and the client knows it: no shot (the empty click only), nothing cut
##   hold     1 s of held trigger: the client's shots = the server's
##   reload   R: the hopper rattle on the press (local), not echoed
##   hurt     the enemy paints the client: its splat arrow + a camera nudge
##   spread   0.6 s of hip fire: every ball's deviation from the crosshair is the same on the client (the ball
##            it draws) and on the server (the real one): the spread is seeded per shot (review 3)
##   wrong    the client's ball hits an enemy the server has already counted out (the client isn't told yet):
##            the thin predicted marker is cancelled within the round trip + margin, well before 0.28 s
## Plus the time-to-kill table from guns.gd's live numbers.

const Guns = preload("res://scripts/modes/paintball/guns.gd")
const AudioS = preload("res://scripts/audio.gd")
const LAG := "60,10,0"
const STEPS := ["fire", "miss", "head", "refuse", "known", "hold", "reload", "hurt", "spread", "wrong"]
const WF = preload("res://scripts/feel/weapon_feel.gd")
const ME := Vector3(-4, 1.0, 6)
const ENEMY := Vector3(4, 1.0, 6)

var m                       # paintball.gd
var L := {"si": 0, "phase": "", "wait": 0.0, "rep": {}, "res": {}, "fails": [], "kid": 0, "join_ms": 0, "t": 0.0}
var _cl := {}


func tick(mm, PL: Dictionary, host, dt: float) -> void:
	m = mm
	_pace()
	L.t = float(L.t) + dt
	var f: Array = L.fails
	var ds: Array = PL["_d"]
	var e1 = ds[0]
	host.global_position = Vector3(-12, 1.0, -11)
	host.linear_velocity = Vector3.ZERO
	for i in ds.size():
		if is_instance_valid(ds[i]):
			ds[i].global_position = [ENEMY, Vector3(12, 1.0, -10), Vector3(-14, 1.0, -9)][i]
			ds[i].linear_velocity = Vector3.ZERO
			ds[i].global_basis = Basis()
			m.game.inputs[ds[i].peer_id] = {}
			m._ps(ds[i].peer_id).hp = 100.0
			if not (i == 0 and bool(L.get("ghost", false))):
				m.out.erase(ds[i].peer_id)
	if int(L.kid) == 0 and float(L.t) > 1.0:
		var path := ProjectSettings.globalize_path("user://lab_pbgunfeel%s.log" % Net.Wallet.lab_tag())
		DirAccess.remove_absolute(path)
		L.log = path
		var args := PackedStringArray(["--headless", "--log-file", path])
		if OS.has_feature("editor"):
			args.append_array(["--path", ProjectSettings.globalize_path("res://")])
		args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=Gunner", "--lab=paintball_gunfeel_client", "--fake-lag=%s" % LAG])
		L.kid = OS.create_process(OS.get_executable_path(), args)
		L.join_ms = Time.get_ticks_msec()
	var cp = null
	for pid in m.game.players_by_peer:
		if int(pid) != 1 and Net.is_peer(int(pid)):
			cp = m.game.players_by_peer[pid]
	if cp == null:
		if int(L.kid) != 0 and Time.get_ticks_msec() - int(L.join_ms) > 90000:   # (wall clock: the client loads in real time)
			f.append("the client never joined")
			_end()
		return
	if not L.has("revived"):
		L.revived = true
		m.out.erase(cp.peer_id)
		m._out_t.erase(cp.peer_id)
		cp.eliminated = false
		cp.knocked = 0.0
		cp.team = 0
		m.teams[cp.peer_id] = 0
		m._fresh(cp.peer_id)
		L.wait = 2.0
	var s: Dictionary = m._ps(cp.peer_id)
	if str(L.phase) != "wait" or STEPS[mini(int(L.si), STEPS.size() - 1)] != "hurt":
		s.hp = 100.0
	cp.global_position = Vector3(ME.x, cp.global_position.y, ME.z) if cp.global_position.distance_to(ME) < 1.5 else ME
	if float(L.t) > 220.0:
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
	var pid: int = cp.peer_id
	match str(L.phase):
		"":
			s.w = "marker"
			s.mag = 20
			s.res = 60
			s.rl = 0.0
			s.cd = 0.0
			s.bloom = 0.0
			if step == "known":
				s.mag = 0
				s.res = 0
			if step == "reload":
				s.mag = 5
			m._sync_t = 0.0
			L.wait = 1.0 if step == "known" else 0.6
			L.phase = "go"
		"go":
			L.f0 = int(s.get("fired", 0))
			L.phase = "wait"
			L.st = float(L.t)
			L.rep = {}
			if step == "refuse":
				s.mag = 0   # (no state goes out until the client has pressed)
				s.res = 0
				m._sync_t = 1.6
			if step == "wrong":
				L.ghost = true
				m.out[e1.peer_id] = true   # (out on the server; no state goes out until the client has pressed)
				m._sync_t = 1.6
			if step == "spread":
				m.dev_log.clear()
			var tgt: Vector3 = e1.global_position
			match step:
				"miss":
					tgt = cp.global_position + Vector3(2, 30, 0)
				"head":
					tgt = e1.global_position + Vector3.UP * 0.68
				"spread":
					tgt = Vector3(ENEMY.x, 1.0, ENEMY.z + 8.0)   # (level, away from everyone)
			var how := "lmb"
			if step == "head":
				how = "ads"   # (aimed down sights: the cone is 0.4 degrees, the head is small at 8 m)
			if step == "reload":
				how = "r"
			elif step == "hurt":
				how = "none"
			rpc_id(pid, "_go", si, step, tgt, 1.0 if step == "hold" else (0.6 if step == "spread" else 0.08), how)
		"wait":
			if step == "hurt" and not L.has("hurt_done") and float(L.t) - float(L.st) > 1.0:
				L.hurt_done = true
				m._damage(cp, e1, 10.0, Vector3.LEFT, false, Guns.w("marker"))
			if (L.rep as Dictionary).is_empty():
				if float(L.t) - float(L.st) > 25.0:
					f.append("%s: the client never answered" % step)
					_next()
				return
			_check(step, s, L.rep)
			_next()


func _check(step: String, s: Dictionary, rep: Dictionary) -> void:
	var f: Array = L.fails
	var srv := int(s.get("fired", 0)) - int(L.f0)
	var line := rep.duplicate()
	line["server_shots"] = srv
	(L.res as Dictionary)[step] = line
	var shots := int(rep.get("shots", 0))
	var hm: Dictionary = rep.get("hm", {})
	if int(rep.get("echo_balls", 0)) != 0:
		f.append("%s: my own ball was drawn again from the server (%d)" % [step, int(rep.echo_balls)])
	if int(rep.get("echo_snd", 0)) != 0:
		f.append("%s: my own shot's sound came back from the server" % step)
	match step:
		"fire", "miss", "head":
			if shots != 1 or srv != 1:
				f.append("%s: local shots %d, server shots %d (want 1 / 1)" % [step, shots, srv])
			var dl: Array = rep.get("delays", [])
			if dl.is_empty():
				f.append("%s: no press -> effect timing" % step)
			elif int(dl[0][1]) > 1:
				f.append("%s: the shot came %d physics frames after the press (want the same frame)" % [step, int(dl[0][1])])
			if int(rep.get("late", 0)) != 0:
				f.append("%s: the server fired a ball the client hadn't drawn" % step)
			if step == "miss":
				if int(hm.get("pred", 0)) != 0:
					f.append("miss: predicted a hit on the sky")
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
				f.append("known: local shots %d, server shots %d (want none)" % [shots, srv])
			if int(rep.get("empty", 0)) < 1:
				f.append("known: no empty click")
			if int(rep.get("cut_shots", 0)) != 0:
				f.append("known: something was cut")
		"hold":
			# (a held trigger can end a tick apart on the two sides: the trigger-up count then cuts the drawn
			# shot the server never fired, so what stays drawn must equal what was fired)
			var kept := shots - int(rep.get("cut_shots", 0))
			if srv < 5 or kept != srv or int(rep.get("cut_shots", 0)) > 1:
				f.append("hold: local shots %d (%d cut), server shots %d (want drawn - cut = fired, >= 5)" % [shots, int(rep.get("cut_shots", 0)), srv])
		"reload":
			if int(rep.get("reload_sounds", 0)) != 1:
				f.append("reload: hopper sounds on the press %d (want 1: local, no echo)" % int(rep.get("reload_sounds", 0)))
			if int(s.mag) <= 5:
				f.append("reload: the server never reloaded")
		"hurt":
			if int(hm.get("hurt", 0)) != 1:
				f.append("hurt: hits felt %d (want 1)" % int(hm.get("hurt", 0)))
		"spread":
			var dv := WF.dev_match(m.dev_log, int(rep.get("pid", 0)), rep.get("dev", []))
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


func _next() -> void:
	if bool(L.get("ghost", false)):
		L.ghost = false
		m._sync_t = 0.0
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
		for d in ((L.res as Dictionary).get(k, {}) as Dictionary).get("delays", []):
			delays.append("%.1f ms / %d frames" % [float(d[0]) / 1000.0, int(d[1])])
	var out := {"press_to_flash": delays, "steps": L.res, "ttk": ttk(), "refusals_sent": m.refusals, "ok": f.is_empty()}
	if not f.is_empty():
		out["FAIL"] = "; ".join(PackedStringArray(f.slice(0, 12)))
	print("LAB %s %s" % [Net.lab, JSON.stringify(out)])
	m.game.get_tree().quit()


## Body hits / headshots to paint someone out (100 HP) at close range, per gun (SPLATTER: shots with every pellet).
func ttk() -> Dictionary:
	var out := {}
	for id in Guns.IDS:
		var w := Guns.w(id)
		var body := Guns.damage(id, 1.0, false) * float(w.pellets)
		var head := Guns.damage(id, 1.0, true) * float(w.pellets)
		out[id] = "%d/%d (cd %.2f s)" % [ceili(Guns.HP / body), ceili(Guns.HP / head), float(w.cd)]
	return out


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
	m = get_parent()
	m._gf_ready()
	_cl = {"si": si, "step": step, "tgt": tgt, "t": 0.0, "hold": hold, "how": how, "down": false, "up": false}
	var g = m._gls
	_cl.base = {"shots": int(g.stats.shots), "cut": int(g.stats.cut_shots), "late": m.gf_late, "refused": m.gf_refused,
		"hm": (m._ghm.stats as Dictionary).duplicate(), "balls": _own_balls(), "snd": _tal(Guns.IDS),
		"empty": int(AudioS.tally.get("pnt_empty", 0)), "rl": int(AudioS.tally.get("pnt_reload", 0)), "delays": m.gf_delays.size()}
	_cl.watch = step == "refuse"
	m.gf_dev.clear()


## (my own balls the server's copies drew visibly: _flying entries of look 0 from my muzzle are late shows,
## counted in gf_late; this counts every visible ball launched near me that isn't one of mine)
func _own_balls() -> int:
	return int(m.get_meta("own_echo_balls", 0))


static func _tal(ids: Array) -> int:
	var n := 0
	for id in ["pnt_marker", "pnt_slugger", "pnt_splatter"]:
		n += int(AudioS.tally.get(id, 0))
	return n


func _process(dt: float) -> void:
	if _cl.is_empty() or m == null or bool(_cl.get("sent", false)):
		return
	_cl.t = float(_cl.t) + dt
	var rig = m.game.rig
	var cam := get_viewport().get_camera_3d()
	if rig == null or cam == null:
		return
	if not bool(_cl.down) or str(_cl.step) == "hold":
		var d: Vector3 = (_cl.tgt as Vector3) - cam.global_position
		if d.length() > 0.01 and not bool(_cl.down):
			d = d.normalized()
			rig.yaw = atan2(-d.x, -d.z)
			rig.pitch = clampf(rad_to_deg(asin(clampf(d.y, -1.0, 1.0))), rig.PITCH_MIN, rig.PITCH_MAX)
	var t: float = _cl.t
	if str(_cl.how) == "ads" and not _cl.has("rmb"):
		_cl.rmb = true
		var rb := InputEventMouseButton.new()
		rb.button_index = MOUSE_BUTTON_RIGHT
		rb.pressed = true
		Input.parse_input_event(rb)
	if t >= 1.0 and not bool(_cl.down):
		_cl.down = true
		m.gf_press = {"us": Time.get_ticks_usec(), "f": -1}
		_btn(str(_cl.how), true)
	if bool(_cl.down) and not bool(_cl.up) and t >= 1.0 + float(_cl.hold):
		_cl.up = true
		_btn(str(_cl.how), false)
		if _cl.has("rmb"):
			var ru := InputEventMouseButton.new()
			ru.button_index = MOUSE_BUTTON_RIGHT
			ru.pressed = false
			Input.parse_input_event(ru)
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
		for k in m._ghm.stats:
			hm[k] = int(m._ghm.stats[k]) - int((b.hm as Dictionary).get(k, 0))
		var shots := int(g.stats.shots) - int(b.shots)
		var rep := {"shots": shots, "cut_shots": int(g.stats.cut_shots) - int(b.cut), "late": m.gf_late - int(b.late),
			"refused": m.gf_refused - int(b.refused), "hm": hm, "echo_balls": _own_balls() - int(b.balls),
			"echo_snd": (_tal(Guns.IDS) - int(b.snd)) - shots,
			"empty": int(AudioS.tally.get("pnt_empty", 0)) - int(b.empty), "reload_sounds": int(AudioS.tally.get("pnt_reload", 0)) - int(b.rl),
			"delays": m.gf_delays.slice(int(b.delays)), "rtt_ms": int(m._gf_rtt() * 1000.0)}
		if _cl.has("alive_before"):
			rep["alive_before"] = int(_cl.alive_before)
			rep["alive_after"] = int(_cl.get("alive_after", -1))
		match str(_cl.step):
			"spread":
				rep["dev"] = m.gf_dev.duplicate()
				rep["pid"] = Net.my_id()
			"wrong":
				rep["cancel_ms"] = int(m._ghm.last_cancel_ms)
				rep["showing"] = str(m._ghm.showing())
		m.gf_press = {}
		rpc_id(1, "_rep", int(_cl.si), rep)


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
