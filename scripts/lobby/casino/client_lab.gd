extends Node
## Casino labs with a REAL client (2026-12-03, the owner: "I wasn't able to drink anything I bought at the bar").
## The host (peer 1, out in the yard) starts one headless child, `--join --lab=<lab>_client`, with no --bot: a
## real ENet peer with a camera rig, the hover picker and press counters, driven only through Input actions and
## the camera (yaw / pitch), exactly what a person's keys and mouse do. Labs that run the host as the player
## missed client-only bugs (they call me._grab() and press(8) on the server).
##   casino_drinks  every bar item: aim at its rail button, click it, wait for Earl's slide, aim at the mug,
##                  click to pick it up, {use} to sip (3 sips) / scratch (the scratcher), throw it away. Per item:
##                  ordered, held, sips. The host paces its frames to the wall clock (lab.sh runs --fixed-fps).
##   casino_cigar_net  the cigar: buy one at the humidor, light it, puff it, everyone (the host too) sees it.
##   casino_derby_net  the Snail Derby: a late joiner sees the race where it is; a bet from console 3 by clicks;
##                  the race camera; the ticket paid at the posted odds.

const L = preload("res://scripts/lobby/casino/layout.gd")
const Bar = preload("res://scripts/lobby/casino/bar.gd")

var lab                      # the CasinoLab part
var game
var _kids: Array = []
var _t0 := 0
var _out := {}
var _ok := true
var _done := false

const CLIENT_NAME := "Drinker"


func is_client() -> bool:
	return Net.lab.ends_with("_client")


func base_lab() -> String:
	return Net.lab.trim_suffix("_client")


func _ready() -> void:
	_t0 = Time.get_ticks_msec()
	process_priority = -100   # (client: our key presses land before buttons.gd reads just_pressed this frame)
	process_physics_priority = -100
	if not is_client():
		_start.call_deferred()


func _start() -> void:
	if Net._port == 0:
		get_tree().create_timer(0.2).timeout.connect(_start)
		return
	var args := PackedStringArray(["--headless"])
	if OS.has_feature("editor"):
		args.append_array(["--path", ProjectSettings.globalize_path("res://")])
	args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=" + CLIENT_NAME, "--lab=" + Net.lab + "_client"])
	var pid := OS.create_process(OS.get_executable_path(), args)
	if pid > 0:
		_kids.append(pid)


func _exit_tree() -> void:
	for k in _kids:
		OS.kill(k)   # only our own child


func _ms() -> int:
	return Time.get_ticks_msec() - _t0


func _finish() -> void:
	if _done:
		return
	_done = true
	_out["ok"] = _ok
	print("LAB %s %s" % [Net.lab, JSON.stringify(_out)])
	for k in _kids:
		OS.kill(k)
	_kids.clear()
	Net.lab = "done"
	get_tree().quit()


## lab.sh runs --fixed-fps 60 (frames flat out): hold the host to the wall clock so the real client keeps up.
var _pace_us := 0
var _pace_n := 0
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
	if is_client():
		_client_frame(dt)
		return
	_pace()
	if _done:
		return
	if _ms() > 200000:
		_out["timeout"] = true
		_ok = false
		if not _notes.is_empty():
			_out["notes"] = _notes   # (what the client saw, for a timed-out run too)
		_finish()
		return
	if base_lab() == "casino_drinks":
		_srv_drinks(dt)
	elif base_lab() == "casino_cigar_net":
		_srv_cigar(dt)
	elif base_lab() == "casino_derby_net":
		_srv_derby(dt)
		_dn_tick_pay()


# ------------------------------------------------------------------ server helpers

var _cpid := 0
var _step := -1
var _step_t := 0.0
var _seen := {}
var _cur_eid := -1
var _held := false
var _notes: Array = []


func _casino():
	return game.mode.casino


func _client():
	if _cpid == 0:
		for pid in Net.players:
			if str(Net.players[pid].get("name", "")) == CLIENT_NAME and game.players_by_peer.has(pid):
				_cpid = pid
	return game.players_by_peer.get(_cpid) if _cpid != 0 else null


@rpc("any_peer", "call_remote", "reliable")
func _s_note(text: String) -> void:
	if multiplayer.is_server() and _notes.size() < 60:
		_notes.append(text)


var _chips0 := 0


@rpc("any_peer", "call_remote", "reliable")
func _s_chip(i: int, txt: String) -> void:
	if multiplayer.is_server() and _out.has("item%d" % i):
		_out["item%d" % i]["chip"] = txt.trim_prefix("=")


@rpc("any_peer", "call_remote", "reliable")
func _s_next() -> void:
	if multiplayer.is_server():
		_step_t = 999.0   # (the client says it's done with this step)


# ------------------------------------------------------------------ casino_drinks (server)

## Every bar item, one after the other: DRINKS index -> {"ordered", "held", "sips"}.
func _srv_drinks(dt: float) -> void:
	var p = _client()
	if p == null:
		return
	var cas = _casino()
	var bar = cas.tables.bar
	if _step < 0:
		_step = 0
		_begin_item(p)
		return
	_step_t += dt
	# the mug Earl slid for this order
	for eid in bar.mugs:
		if int(bar.mugs[eid].by) == _cpid and not _seen.has(eid):
			_seen[eid] = true
			if _cur_eid >= 0 and bool(bar.mugs.get(_cur_eid, {}).get("wild", false)):
				_out["item%d" % _step]["flew"] = true   # (Earl had a day: the free one he pours after it)
			elif _cur_eid >= 0:
				_out["item%d" % _step]["extra_order"] = true   # ({use} bought another one)
				continue
			_cur_eid = int(eid)
			_out["item%d" % _step]["ordered"] = true
			_chips0 = int(cas.wallet(_cpid).chips)
			_c_mug.rpc_id(_cpid, _cur_eid)
	var e = cas.alive(_cur_eid) if _cur_eid >= 0 else null
	if e != null and p.grab_target == e:
		_out["item%d" % _step]["held"] = true
	if _cur_eid >= 0 and bar.mugs.has(_cur_eid):
		var mg: Dictionary = bar.mugs[_cur_eid]
		var n := int(bar.cards[_cur_eid].shown) if bar.cards.has(_cur_eid) else Bar.SIPS - int(mg.sips)
		_out["item%d" % _step]["sips"] = n
	if _step_t > 30.0:
		_next_item(p)


func _begin_item(p) -> void:
	var cas = _casino()
	var bar = cas.tables.bar
	cas.wallet(_cpid).chips = 3000
	bar.buzz[_cpid] = 0.0
	bar.cut.erase(_cpid)
	bar.asleep.erase(_cpid)
	if p.grab_target != null:
		p._release()
	for eid in bar.mugs.keys():   # (Earl clears the counter: the last item's empties)
		if int(bar.mugs[eid].by) == _cpid:
			bar._drop_mug(eid)
	_cur_eid = -1
	_step_t = 0.0
	_out["item%d" % _step] = {"name": str(Bar.DRINKS[_step].name), "ordered": false, "held": false, "sips": 0}
	game.mode.respawn(p, Bar.drink_spot(_step) + Vector3(0, 1.0, 0))
	_c_item.rpc_id(_cpid, _step)


func _next_item(p) -> void:
	var r: Dictionary = _out["item%d" % _step]
	var spent := _chips0 - int(_casino().wallet(_cpid).chips)
	if spent > 0:
		r["spent_after"] = spent   # (chips gone after the drink came: {use} on the rail bought more)
	if not (bool(r.ordered) and bool(r.held) and int(r.sips) >= 3) or spent > 0 or r.has("extra_order") \
			or str(r.get("chip", "")) != ("{use} scratch" if _step == Bar.SCRATCH else "{use} sip"):
		_ok = false
	_step += 1
	if _step >= Bar.DRINKS.size():
		if not _notes.is_empty():
			_out["notes"] = _notes
		_finish()
		return
	_begin_item(p)


# ------------------------------------------------------------------ client

var _item := -1
var _mug := -1
var _phase := ""
var _ct := 0.0
var _taps := 0
var _tap_left := {}           # action -> frames until release
var _aim_at = null            # Vector3: where the camera looks (world)


@rpc("authority", "call_remote", "reliable")
func _c_item(i: int) -> void:
	_item = i
	_mug = -1
	_phase = "order"
	_ct = 0.0
	_taps = 0


@rpc("authority", "call_remote", "reliable")
func _c_mug(eid: int) -> void:
	_mug = eid
	if _phase in ["order", "wait", "grab"]:
		_phase = "wait"
		_ct = 0.0


func _tap(action: String) -> void:
	Input.action_press(action)
	_tap_left[action] = 4


func _note(t: String) -> void:
	_s_note.rpc_id(1, "%s: %s" % [_item, t])


func _client_frame(dt: float) -> void:
	for a in _tap_left.keys():
		_tap_left[a] = int(_tap_left[a]) - 1
		if int(_tap_left[a]) <= 0:
			Input.action_release(a)
			_tap_left.erase(a)
	if game == null or game.rig == null or game.mode == null or game.mode.get("casino") == null:
		return
	var me = game.players_by_peer.get(Net.my_id())
	if me == null:
		return
	_aim()
	if base_lab() == "casino_drinks":
		_cl_drinks(dt, me)
	elif base_lab() == "casino_cigar_net":
		_cl_cigar(dt, me)
	elif base_lab() == "casino_derby_net":
		_cl_derby(dt, me)


## Point the camera (the orbit rig, or a table's close camera that leaves you the look) at _aim_at.
func _aim() -> void:
	if _aim_at == null:
		return
	var cam := get_viewport().get_camera_3d()
	if cam == null:
		return
	var d: Vector3 = (_aim_at as Vector3) - cam.global_position
	if d.length() < 0.05:
		return
	d = d.normalized()
	game.rig.yaw = atan2(-d.x, -d.z)
	game.rig.pitch = clampf(rad_to_deg(asin(clampf(d.y, -1.0, 1.0))), game.rig.PITCH_MIN, game.rig.PITCH_MAX)


func _cl_drinks(dt: float, me) -> void:
	if _item < 0:
		return
	var cas = game.mode.casino
	_ct += dt
	match _phase:
		"order":   # aim at the drink's rail button, click it
			_aim_at = cas.btn.pos_of("bar|d%d" % _item)
			if _ct > 0.6 and fmod(_ct, 0.8) < dt:
				_taps += 1
				if _taps <= 6:
					_note("order click, hover=%s" % cas.btn.hover)
					_tap("grab")
		"wait":   # Earl slides it down the counter
			var e = game.entities.get(_mug)
			if e != null and is_instance_valid(e):
				_aim_at = e.global_position
			if _ct > 2.5:
				_phase = "grab"
				_ct = 0.0
				_taps = 0
		"grab":   # aim at the mug, click to pick it up
			var e = game.entities.get(_mug)
			if e == null or not is_instance_valid(e):
				_note("mug gone")
				_phase = "done"
				return
			_aim_at = e.global_position
			var holding := (int(me.net_flags) & 1) != 0
			if holding:
				_note("holding (hover=%s)" % cas.btn.hover)
				_phase = "sip"
				_ct = 0.0
				_taps = 0
			elif fmod(_ct, 0.8) < dt:
				_taps += 1
				if _taps > 6:
					_note("never got hold of it (hover=%s, dist %.2f)" % [cas.btn.hover, me.global_position.distance_to(e.global_position)])
					_phase = "done"
					return
				_note("grab click, hover=%s, dist %.2f" % [cas.btn.hover, me.global_position.distance_to(e.global_position)])
				_tap("grab")
		"sip":   # {use} three times (and a few more: one may be eaten)
			# (where the rail's camera looks after you order: the crosshair on the drink's button. That's how
			# the owner held it: {use} bought another drink instead of a sip, 2026-12-03)
			_aim_at = cas.btn.pos_of("bar|d%d" % _item)
			if fmod(_ct, 0.7) < dt and _ct > 0.4:
				_taps += 1
				if _taps > 5:
					_phase = "done"
					_s_next.rpc_id(1)
					return
				if _taps == 1:
					_note("sip, hover=%s" % cas.btn.hover)
					_s_chip.rpc_id(1, _item, game.mode.casino.prompt(me))
				_tap("use")
		"done":
			pass


# ------------------------------------------------------------------ casino_cigar_net (the humidor, as a real client)
## The client walks up to the humidor (teleported to its spot), aims at CIGAR 20 and clicks: lit, 20 chips gone.
## Then out on the Back Room floor it presses {use} with empty hands: a puff (the server's count goes up). The host
## (another peer) draws the client's cigar on the client's head, with its smoke on the smoke layer; the client draws
## its own and shows the "{use} puff" chip. Nothing else changes: no entity, nothing at any table.

var _cg_t := 0.0
var _cg_step := 0


func _srv_cigar(dt: float) -> void:
	var p = _client()
	if p == null:
		return
	var cas = _casino()
	var CG = cas.tables.cigar
	_cg_t += dt
	match _cg_step:
		0:
			cas.wallet(_cpid).chips = 300
			game.mode.respawn(p, CG.spot() + Vector3(0, 1.0, 0))
			_out["ents0"] = game.entities.size()
			_c_go.rpc_id(_cpid, "buy")
			_cg_step = 1
			_cg_t = 0.0
		1:
			if CG.lit.has(_cpid):
				_out["bought"] = true
				_out["chips_after"] = cas.chips_of(_cpid)
				CG.lit[_cpid].auto = 999.0   # (no idle puffs: the next puff is the client's {use})
				game.mode.respawn(p, L.at(Vector3(-9.0, 1.0, 21.2)))
				_cg_step = 2
				_cg_t = 0.0
			elif _cg_t > 12.0:
				_out["bought"] = false
				_ok = false
				if not _notes.is_empty():
					_out["notes"] = _notes
				_finish()
		2:
			if _cg_t > 1.5:
				_c_go.rpc_id(_cpid, "puff")
				_cg_step = 3
				_cg_t = 0.0
		3:
			if CG.lit.has(_cpid) and int(CG.lit[_cpid].seq) > 0:
				_out["puffed"] = true
				_cg_step = 4
				_cg_t = 0.0
			elif _cg_t > 8.0:
				_out["puffed"] = false
				_cg_step = 4
				_cg_t = 0.0
		4:
			if _cg_t > 1.5:
				var v: Dictionary = CG._vis.get(_cpid, {})
				_out["host_sees_it"] = not v.is_empty() and is_instance_valid(v.root) and v.anchor != null
				_out["host_smoke_layer"] = not v.is_empty() and (v.trail as CPUParticles3D).layers == CG.SMOKE_LAYER
				_out["ents"] = game.entities.size() - int(_out.ents0)
				_c_go.rpc_id(_cpid, "report")
				_cg_step = 5
				_cg_t = 0.0
		5:
			if _cg_t > 8.0:
				_out["client_report"] = "none"
				_ok = false
				_finish()


@rpc("any_peer", "call_remote", "reliable")
func _s_cigar_report(d: Dictionary) -> void:
	if not multiplayer.is_server():
		return
	for k in d:
		_out["client_" + str(k)] = d[k]
	var good := bool(_out.get("bought", false)) and int(_out.get("chips_after", 0)) == 280 and bool(_out.get("puffed", false))
	good = good and bool(_out.get("host_sees_it", false)) and bool(_out.get("host_smoke_layer", false)) and int(_out.get("ents", 1)) == 0
	good = good and bool(d.get("own", false)) and str(d.get("chip", "")) == "{use} puff"
	_ok = _ok and good
	if not _notes.is_empty():
		_out["notes"] = _notes
	_finish()


var _cg_cmd := ""


@rpc("authority", "call_remote", "reliable")
func _c_go(cmd: String) -> void:
	_cg_cmd = cmd
	_ct = 0.0
	_taps = 0


func _cl_cigar(dt: float, me) -> void:
	var cas = game.mode.casino
	_ct += dt
	match _cg_cmd:
		"buy":   # aim at CIGAR 20 and click (the first click enters the humidor, the next presses it)
			_aim_at = cas.btn.pos_of("cigar|buy")
			if _ct > 0.6 and fmod(_ct, 0.8) < dt and _taps < 8:
				_taps += 1
				_note("buy click, hover=%s" % cas.btn.hover)
				_tap("grab")
		"puff":   # look at the floor ahead (nothing to play there) and press {use}
			_aim_at = me.global_position + Vector3(0, -0.6, -3.0)
			if _ct > 0.5 and fmod(_ct, 1.0) < dt and _taps < 4:
				_taps += 1
				_note("puff, hover=%s, prompt=%s" % [cas.btn.hover, cas.prompt(me)])
				_tap("use")
		"report":
			_cg_cmd = ""
			var CG = cas.tables.cigar
			var v: Dictionary = CG._vis.get(Net.my_id(), {})
			_s_cigar_report.rpc_id(1, {"own": not v.is_empty() and is_instance_valid(v.root), "chip": CG.prompt(me),
				"left": snappedf(CG.my_left(), 1.0)})


# ------------------------------------------------------------------ casino_derby_net (the Snail Derby, as a real client)
## The race is already running when the client joins: it must see the snails where they are now, not replay the
## race from the gate (late joiners). Then, between races, it walks to DERBY 3 (console "c2."), aims at a snail's
## button and clicks (the first click enters the console, the next bets the keypad's 25 on that snail); the server
## starts the race: the client's camera is the race camera, and when it's over the ticket is paid at the posted odds.

var _dn_t := 0.0
var _dn_step := 0
var _dn_snail := 3


func _srv_derby(dt: float) -> void:
	var cas = _casino()
	var D = cas.tables.derby
	_dn_t += dt
	if _dn_step == 0:   # (before the client is in: start a race now)
		D.timer = 0.01
		_dn_step = 1
		return
	var p = _client()
	if p == null:
		if _dn_t > 60.0:
			_out["no_client"] = true
			_ok = false
			_finish()
		return
	match _dn_step:
		1:
			if D.phase == "race" and _dn_t > 1.0:
				_dn_step = 2
				_dn_t = 0.0
		2:
			if _dn_t > 3.0:   # the client has had the race for a while: what does it show?
				_out["server_race_t"] = snappedf(D.race_t, 0.1)
				_c_go_derby.rpc_id(_cpid, "late", D.race_t)
				_dn_step = 3
				_dn_t = 0.0
		3:
			if D.phase == "bets" or _dn_t > 40.0:
				D.timer = 60.0
				cas.wallet(_cpid).chips = 500
				game.mode.respawn(p, D.con_spot(2) + Vector3(0, 1.0, 0))
				_c_go_derby.rpc_id(_cpid, "bet", float(_dn_snail))
				_dn_step = 4
				_dn_t = 0.0
		4:
			var held: int = cas.held_on("derby", _cpid)
			if held > 0:
				_out["bet_held"] = held
				_out["bet_on"] = D.bets[0].snail if not D.bets.is_empty() else -1
				_out["console_of"] = int(D._con_of.get(_cpid, -1))
				_chips0 = cas.chips_of(_cpid)
				D.timer = 0.01
				_dn_step = 5
				_dn_t = 0.0
			elif _dn_t > 15.0:
				_out["bet_held"] = 0
				_ok = false
				_out["notes"] = _notes
				_finish()
		5:
			if D.phase == "race" and _dn_t > 6.0 and not _out.has("cam"):
				_c_go_derby.rpc_id(_cpid, "cam", 0.0)
				_out["cam"] = "asked"
			if D.phase == "show":
				var w: int = D.winner
				var want: int = _chips0 + (25 * (int(D.odds[w]) + 1) if w == _dn_snail else 0)
				_out["winner"] = w
				_out["paid_right"] = cas.chips_of(_cpid) == want
				_dn_step = 6
				_dn_t = 0.0
		6:
			if _dn_t > 6.0:
				_ok = false
				_out["report"] = "none"
				_finish()


@rpc("any_peer", "call_remote", "reliable")
func _s_derby_note(k: String, v) -> void:
	if not multiplayer.is_server():
		return
	_out[k] = v
	if k == "client_cam":
		var late := float(_out.get("client_late_t", -9.0))
		var good := absf(late - float(_out.get("server_race_t", 0.0))) < 1.0 and int(_out.get("bet_held", 0)) == 25
		good = good and int(_out.get("bet_on", -1)) == _dn_snail and int(_out.get("console_of", -1)) == 2 and str(v) == "derby"
		_ok = _ok and good
		if not good:
			_out["notes"] = _notes
		# (paid_right lands when the race is over: wait for it)
		_dn_wait_pay = true


var _dn_wait_pay := false


func _dn_tick_pay() -> void:
	if _dn_wait_pay and _out.has("paid_right"):
		_dn_wait_pay = false
		_ok = _ok and bool(_out.paid_right)
		_finish()


var _dn_cmd := ""
var _dn_arg := 0.0


@rpc("authority", "call_remote", "reliable")
func _c_go_derby(cmd: String, arg: float) -> void:
	_dn_cmd = cmd
	_dn_arg = arg
	_ct = 0.0
	_taps = 0


func _cl_derby(dt: float, me) -> void:
	var cas = game.mode.casino
	var D = cas.tables.derby
	_ct += dt
	match _dn_cmd:
		"late":   # how far into the race my snails are (the server sent its own race time with this)
			_dn_cmd = ""
			_s_derby_note.rpc_id(1, "client_late_t", snappedf(D._c_t, 0.1))
		"bet":
			_aim_at = cas.btn.pos_of("derby|c2.s%d" % int(_dn_arg))
			if _ct > 0.6 and fmod(_ct, 0.8) < dt and _taps < 8:
				_taps += 1
				_note("bet click, hover=%s" % cas.btn.hover)
				_tap("grab")
		"cam":
			_dn_cmd = ""
			_s_derby_note.rpc_id(1, "client_cam", str(cas.cam_by))
