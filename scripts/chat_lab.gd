extends Node
## Chat + voice labs (./lab.sh chat_relay chat_block voice_codec voice_relay). Run in the lobby by the
## host; the network ones start their own headless clients (this process's children) that join over
## real ENet, take orders through Chat._c_lab and answer through Chat._s_lab.
##   chat_relay   All reaches everyone, Team only teammates, long / control-character / BBCode text
##                is cleaned up, a spammer gets rate-limited, join lines arrive
##   chat_block   while the chat box is open, typed keys don't move the player or fire binds
##   voice_codec  ADPCM round trip of a test tone (SNR), resampler, frame size
##   voice_relay  a --voice-test-tone client talks: proximity reaches the near client and is culled
##                for the far one; Team mode reaches teammates anywhere (flat) and not the enemy;
##                Both = team flat + nearby enemies in 3D; on-the-wire bandwidth per speaker
##   voice_fx     a server-side voice_effect() puts the speaker's player on that effect bus on the
##                listeners (3D and flat), a late joiner gets it too, clearing restores, the "Voice
##                effects" toggle bypasses, the voice_fx hook (eliminated = ghost) works, every effect
##                bus is built, an echo zone is found by the voice players' area mask, speaking bob
##   voice_level  the server's voice_level() is 0 in silence and ~the tone's RMS while it plays;
##                voice_range_boost() lets a far listener hear (and fade in) the speaker
##   voice_ron    (Ready or Not) a hider talking near the seeker makes rustle noises; silent or far: none

const VoiceCodec = preload("res://scripts/voice_codec.gd")
const Mode = preload("res://scripts/modes/mode.gd")
const VoicePrefs = preload("res://scripts/voice.gd")

var game
var chat
var _t0 := 0
var _kids: Array = []        # OS pids of the clients we started
var _pids := {}              # client name -> peer id
var _reports := {}           # peer -> latest report
var _step := 0
var _wait_until := 0
var _out := {}
var _ok := true
var _done := false
var _bw := {}                # client: ENet bandwidth sampling


func _ready() -> void:
	_t0 = Time.get_ticks_msec()
	if not multiplayer.is_server():
		return
	match Net.lab:
		"chat_relay":
			for nm in ["Ann", "Bob", "Cat"]:
				_spawn_client(nm, [])
		"voice_relay":
			for nm in ["Talker", "Near", "Far", "Foe"]:
				_spawn_client(nm, ["--voice-test-tone"] if nm == "Talker" else [])
		"voice_fx":
			for nm in ["Talker", "Near"]:
				_spawn_client(nm, ["--voice-test-tone"] if nm == "Talker" else [])
		"voice_level":
			for nm in ["Talker", "Far"]:
				_spawn_client(nm, ["--voice-test-tone"] if nm == "Talker" else [])
		"voice_ron":
			_spawn_client("Talker", ["--voice-test-tone"])
		"voice_codec":
			_codec.call_deferred()


func _exit_tree() -> void:
	for k in _kids:
		OS.kill(k)   # (only our own children; they also quit when the server goes away)


func _ms() -> int:
	return Time.get_ticks_msec() - _t0


func _spawn_client(nm: String, extra: Array) -> void:
	var args := PackedStringArray(["--headless"])
	if OS.has_feature("editor"):
		args.append_array(["--path", ProjectSettings.globalize_path("res://")])
	args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=" + nm, "--lab=chat_client"])
	args.append_array(extra)
	var pid := OS.create_process(OS.get_executable_path(), args)
	if pid > 0:
		_kids.append(pid)


func _finish(scenario: String) -> void:
	if _done:
		return
	_done = true
	_out["ok"] = _ok
	print("LAB %s %s" % [scenario, JSON.stringify(_out)])
	for k in _kids:
		OS.kill(k)
	_kids.clear()
	get_tree().quit()


func _check(key: String, cond: bool) -> void:
	_out[key] = cond
	if not cond:
		_ok = false


func _cmd(nm: String, cmd: String, arg: Variant = null) -> void:
	if _pids.has(nm):
		chat._c_lab.rpc_id(_pids[nm], cmd, arg)


func _all_cmd(cmd: String, arg: Variant = null) -> void:
	for nm in _pids:
		_cmd(nm, cmd, arg)


func _joined(names: Array) -> bool:
	for pid in Net.players:
		var nm := str(Net.players[pid].name)
		if nm in names:
			_pids[nm] = pid
	for nm in names:
		if not _pids.has(nm) or not game.players_by_peer.has(_pids[nm]):
			return false
	return game.players_by_peer.has(1)


func _body(nm: String):
	return game.players_by_peer.get(1 if nm == "Lab" else _pids.get(nm, -1))


func _place(nm: String, at: Vector3, team: int) -> void:
	var p = _body(nm)
	if p == null:
		return
	p.freeze = true
	p.global_position = at
	p.team = team
	if team >= 0:
		game.mode.teams[p.peer_id] = team
	else:
		game.mode.teams.erase(p.peer_id)


# ------------------------------------------------------------------ server side

func _process(_dt: float) -> void:
	if not multiplayer.is_server() or _done:
		return
	if _ms() > 90000:
		_out["timeout_step"] = _step
		_out["mode_phase"] = [game.mode_id, str(game.mode.get("phase")) if game.mode != null else "-", str(game.mode.get("_released")) if game.mode != null else "-"]
		_out["joined"] = _pids.keys()
		_ok = false
		_finish(Net.lab)
		return
	match Net.lab:
		"chat_relay":
			_chat_relay()
		"voice_relay":
			_voice_relay()
		"chat_block":
			_chat_block()
		"voice_fx":
			_voice_fx()
		"voice_level":
			_voice_level()
		"voice_ron":
			_voice_ron()


func server_report(pid: int, d: Dictionary) -> void:
	_reports[pid] = d


func _lines_of(nm: String) -> Array:
	if nm == "Lab":
		return chat.log_lines.map(func(l): return [l[0], l[2], l[4]])
	return _reports.get(_pids.get(nm, -1), {}).get("lines", [])


func _has(nm: String, text: String, kind := -1) -> bool:
	for l in _lines_of(nm):
		if str(l[2]) == text and (kind < 0 or int(l[0]) == kind):
			return true
	return false


func _chat_relay() -> void:
	var now := _ms()
	if now < _wait_until:
		return
	match _step:
		0:
			if not _joined(["Ann", "Bob", "Cat"]):
				return
			_place("Ann", Vector3(2, 1.3, 6), 0)
			_place("Bob", Vector3(4, 1.3, 6), 0)
			_place("Cat", Vector3(6, 1.3, 6), 1)
			_place("Lab", Vector3(8, 1.3, 6), 1)
			_step = 1
			_wait_until = now + 500
		1:
			_cmd("Ann", "say", ["hello everyone", false])
			_cmd("Ann", "say", ["team secret", true])
			_cmd("Bob", "say", ["[color=red]sneaky[/color]\n\tline two " + "x".repeat(300), false])
			for k in 8:
				_cmd("Cat", "say", ["spam %d" % k, false])
			_step = 2
			_wait_until = now + 2000
		2:
			_all_cmd("report")
			_step = 3
			_wait_until = now + 1500
		3:
			var ck := Mode.TEAM_COLORS
			_check("ann_all", _has("Ann", "hello everyone", 1))
			_check("ann_team_echo", _has("Ann", "team secret", 2))
			_check("bob_team", _has("Bob", "team secret", 2))
			_check("cat_no_team", not _has("Cat", "team secret") and _has("Cat", "hello everyone", 1))
			_check("host_no_team", not _has("Lab", "team secret") and _has("Lab", "hello everyone", 1))
			var long := ""
			for l in _lines_of("Ann"):
				if str(l[1]) == "Bob":
					long = str(l[2])
			_out["bob_len"] = long.length()
			_check("cleaned", long.length() == 120 and not long.contains("\n") and not long.contains("\t") and long.begins_with("[color=red]sneaky"))
			var spam := 0
			for l in _lines_of("Ann"):
				if str(l[1]) == "Cat":
					spam += 1
			_out["spam_relayed"] = spam
			_check("rate_limit", spam == 5 and _has("Cat", "Slow down: too many messages."))
			_check("join_lines", _has("Lab", "Ann joined", 0) and _has("Lab", "Cat joined", 0))
			var team_col := false
			for l in chat.log_lines:
				if l[2] == "Ann" and l[0] == 1:
					team_col = (l[3] as Color).is_equal_approx(ck[0])
			_check("team_colour", team_col)
			_finish("chat_relay")


## Talker at A; Near 5 m away (team 0), Foe 8 m away (team 1), the host 14 m away (team 1),
## Far 60 m away (team 0). Phases: idle, proximity, team, both.
const PHASES := [["idle", -1], ["prox", 0], ["team", 1], ["both", 2]]


func _voice_relay() -> void:
	var now := _ms()
	if now < _wait_until:
		return
	var v = game.get_node("Voice")
	if _step == 0:
		if not _joined(["Talker", "Near", "Far", "Foe"]):
			return
		var a := Vector3(2, 1.3, 6)
		_place("Talker", a, -1)
		_place("Near", a + Vector3(5, 0, 0), -1)
		_place("Foe", a + Vector3(0, 0, 8), -1)
		_place("Lab", Vector3(-6, 1.3, -6), -1)
		_place("Far", a + Vector3(60, 0, 0), -1)
		_step = 1
		_wait_until = now + 500
		return
	# Each phase: set it up, settle 0.6 s, reset counters, measure 2 s, collect reports.
	var ph := (_step - 1) / 3
	var sub := (_step - 1) % 3
	if ph >= PHASES.size():
		_voice_judge()
		return
	var phase: String = PHASES[ph][0]
	match sub:
		0:
			if phase == "team":
				for nm in ["Talker", "Near", "Far"]:
					_body(nm).team = 0
					game.mode.teams[_body(nm).peer_id] = 0
				for nm in ["Foe", "Lab"]:
					_body(nm).team = 1
					game.mode.teams[_body(nm).peer_id] = 1
			_cmd("Talker", "tone", PHASES[ph][1] >= 0)
			_cmd("Talker", "mode", maxi(0, PHASES[ph][1]))
			_wait_until = now + 600
		1:
			# idle: a fresh talker still loading can flush tone it generated before "tone off" arrived
			# (1 frame in the idle window, a flaky idle_silent): wait for 500 ms of silence at the server
			# after hearing it (cap 4 s), as voice_level does.
			if phase == "idle":
				var t: int = _pids.get("Talker", -1)
				if not _out.has("_quiet_cap"):
					_out["_quiet_cap"] = now + 4000
				if game.mode.voice_level(t) > 0.0:
					_out["_quiet_at"] = now
				if (not _out.has("_quiet_at") or now - int(_out["_quiet_at"]) < 500) and now < int(_out["_quiet_cap"]):
					return
				_out.erase("_quiet_at")
				_out.erase("_quiet_cap")
			_all_cmd("reset")
			v.stats.relayed = {}
			v.stats.rx = {}
			v.stats.rx_pos = 0
			v.stats.rx_flat = 0
			_wait_until = now + 2000
		2:
			_all_cmd("report")
			_out["_relayed_" + phase] = v.stats.relayed.duplicate()
			_out["_host_" + phase] = [v.stats.rx_pos, v.stats.rx_flat]
			_wait_until = now + 800
			_step += 1
			_snap(phase)
			return
	_step += 1


var _phase_reports := {}


func _snap(phase: String) -> void:
	# the reports for this phase arrive while we wait; store them on the next step
	await get_tree().create_timer(0.7).timeout
	var d := {}
	for nm in _pids:
		d[nm] = _reports.get(_pids[nm], {}).duplicate()
	var hv: Array = _out["_host_" + phase]
	d["Lab"] = {"pos": hv[0], "flat": hv[1]}
	_phase_reports[phase] = d


func _voice_judge() -> void:
	if _phase_reports.size() < PHASES.size():
		return
	var r := _phase_reports
	var pos := func(ph, nm): return int(r[ph].get(nm, {}).get("pos", 0))
	var flat := func(ph, nm): return int(r[ph].get(nm, {}).get("flat", 0))
	var heard := func(ph, nm): return pos.call(ph, nm) + flat.call(ph, nm)
	var summary := {}
	for ph in r:
		var row := {}
		for nm in ["Near", "Far", "Foe", "Lab", "Talker"]:
			row[nm] = "%dp/%df" % [pos.call(ph, nm), flat.call(ph, nm)]
		summary[ph] = row
	_out["heard"] = summary
	# ~2 s of speech = ~50 frames; allow for start/stop edges
	_check("idle_silent", heard.call("idle", "Near") == 0 and heard.call("idle", "Lab") == 0)
	_check("prox_near", pos.call("prox", "Near") >= 35 and flat.call("prox", "Near") == 0)
	_check("prox_foe_near_ffa", pos.call("prox", "Foe") >= 35)
	_check("prox_host_local", pos.call("prox", "Lab") >= 35)
	_check("prox_far_culled", heard.call("prox", "Far") == 0)
	_check("no_echo", heard.call("prox", "Talker") == 0 and heard.call("team", "Talker") == 0)
	_check("team_mate_flat", flat.call("team", "Near") >= 35 and pos.call("team", "Near") == 0)
	_check("team_far_mate", flat.call("team", "Far") >= 35)
	_check("team_enemy_filtered", heard.call("team", "Foe") == 0 and heard.call("team", "Lab") == 0)
	_check("both_mates_flat", flat.call("both", "Near") >= 35 and flat.call("both", "Far") >= 35)
	_check("both_enemy_near_3d", pos.call("both", "Foe") >= 35 and pos.call("both", "Lab") >= 35)
	var near_rms := float(r["prox"].get("Near", {}).get("rms", 0.0))
	_out["near_rms"] = snappedf(near_rms, 0.001)
	_check("decoded_tone", near_rms > 0.1 and near_rms < 0.5)
	# Bandwidth: the talker's ENet upload while talking minus while idle (inputs etc.)
	var t_idle: Dictionary = r["idle"].get("Talker", {})
	var t_on: Dictionary = r["prox"].get("Talker", {})
	var bps_idle := float(t_idle.get("enet_bps", 0))
	var bps_on := float(t_on.get("enet_bps", 0))
	_out["talker_fps"] = snappedf(float(t_on.get("sent", 0)) / 2.0, 0.1)
	_out["payload_Bps"] = int(float(t_on.get("sent_bytes", 0)) / 2.0)
	_out["talker_up_Bps_idle_talking"] = [int(bps_idle), int(bps_on)]
	_out["wire_Bps_per_speaker"] = int(bps_on - bps_idle)
	_out["wire_kbps_per_speaker"] = snappedf((bps_on - bps_idle) * 8.0 / 1000.0, 0.1)
	# (the ENet byte counter is informational: now and then it under-reads on a busy machine)
	_check("bandwidth_sane", int(_out["payload_Bps"]) > 7500 and int(_out["payload_Bps"]) < 8500)
	for k in _out.keys():
		if str(k).begins_with("_"):
			_out.erase(k)
	_finish("voice_relay")


# ------------------------------------------------------------------ voice_fx

func _rep(nm: String) -> Dictionary:
	return _reports.get(_pids.get(nm, -1), {})


## The bus a client plays the Talker on (flag 1 = 3D, 0 = flat), from its last report.
func _bus(nm: String, flag := 1) -> String:
	var b: Dictionary = _rep(nm).get("bus", {}).get(_pids.get("Talker", -1), {})
	return str(b.get(flag, "-"))


func _mask(nm: String) -> int:
	return int(_rep(nm).get("mask", {}).get(_pids.get("Talker", -1), -1))


func _voice_fx() -> void:
	var now := _ms()
	if now < _wait_until:
		return
	var v = game.get_node("Voice")
	var m = game.mode
	var t: int = _pids.get("Talker", -1)
	match _step:
		0:
			if not _joined(["Talker", "Near"]):
				return
			t = _pids["Talker"]
			_place("Talker", Vector3(2, 1.3, 6), -1)
			_place("Near", Vector3(6, 1.3, 6), -1)
			_place("Lab", Vector3(2, 1.3, 9), -1)
			_cmd("Talker", "tone", true)
			_step = 1
			_wait_until = now + 1200
		1:
			_check("normal_before", v.bus_of(t) == "Voice")
			m.voice_effect(t, "helium")
			_step = 2
			_wait_until = now + 700
		2:
			_all_cmd("report")
			_step = 3
			_wait_until = now + 700
		3:
			_out["near_bus"] = _bus("Near")
			_check("near_helium", _bus("Near") == "Voice_helium")
			_check("host_helium", v._outs.has(t) and str(v._outs[t][1].player.bus) == "Voice_helium")
			_check("bob", float(_rep("Near").get("bob_max", 0.0)) > 0.01)
			_out["bob_max"] = snappedf(float(_rep("Near").get("bob_max", 0.0)), 0.001)
			_spawn_client("Late", [])
			_step = 4
		4:
			if not _joined(["Talker", "Near", "Late"]):
				return
			_place("Late", Vector3(4, 1.3, 8), -1)
			_step = 5
			_wait_until = now + 1500
		5:
			_all_cmd("report")
			_step = 6
			_wait_until = now + 700
		6:
			_out["late_bus"] = _bus("Late")
			_check("late_joiner_helium", _bus("Late") == "Voice_helium")
			m.clear_voice_effect(t)
			_step = 7
			_wait_until = now + 700
		7:
			_all_cmd("report")
			_step = 8
			_wait_until = now + 700
		8:
			_check("cleared", _bus("Near") == "Voice" and _bus("Late") == "Voice" and v.bus_of(t) == "Voice")
			m.voice_effect(t, "radio")
			_cmd("Near", "fx_on", false)
			_step = 9
			_wait_until = now + 700
		9:
			_all_cmd("report")
			_step = 10
			_wait_until = now + 700
		10:
			_out["toggle_off_bus"] = _bus("Near")
			_check("toggle_bypasses", _bus("Near") == "Voice" and _mask("Near") == 0)
			_check("others_radio", _bus("Late") == "Voice_radio" and _mask("Late") == v.ECHO_LAYER)
			# Team voice: Late is the Talker's teammate, so the Talker is flat for Late.
			_place("Talker", Vector3(2, 1.3, 6), 0)
			_place("Late", Vector3(4, 1.3, 8), 0)
			_place("Near", Vector3(6, 1.3, 6), 1)
			_place("Lab", Vector3(2, 1.3, 9), 1)
			_cmd("Talker", "mode", 1)
			_step = 11
			_wait_until = now + 1200
		11:
			_all_cmd("report")
			_step = 12
			_wait_until = now + 700
		12:
			_out["late_flat_bus"] = _bus("Late", 0)
			_check("flat_radio", _bus("Late", 0) == "Voice_radio")
			# The hook: no explicit effect, eliminated = ghost (mode.gd voice_fx)
			m.clear_voice_effect(t)
			_body("Talker").eliminated = true
			_step = 13
			_wait_until = now + 900
		13:
			_all_cmd("report")
			_step = 14
			_wait_until = now + 700
		14:
			_out["hook_bus"] = _bus("Late", 0)
			_check("hook_ghost", _bus("Late", 0) == "Voice_ghost")
			_body("Talker").eliminated = false
			var buses_ok := true
			for e in v.EFFECTS:
				var idx: int = v.fx_bus(e)
				buses_ok = buses_ok and AudioServer.get_bus_effect_count(idx) > 0 and AudioServer.get_bus_send(idx) == &"Voice"
			_check("effect_buses", buses_ok)
			var z: Area3D = m.echo_zone(Vector3(40, 2, 40), Vector3(6, 4, 6))
			_step = 15
			_wait_until = now + 300
			_out["_zone"] = z
		15:
			var q := PhysicsPointQueryParameters3D.new()
			q.position = Vector3(40, 2, 40)
			q.collide_with_areas = true
			q.collide_with_bodies = false
			q.collision_mask = v.ECHO_LAYER
			var hits: Array = game.world.get_world_3d().direct_space_state.intersect_point(q)
			_check("echo_zone_found", hits.any(func(h): return h.collider == _out["_zone"] and h.collider.reverb_bus_name == &"VoiceEcho"))
			_out.erase("_zone")
			_finish("voice_fx")


# ------------------------------------------------------------------ voice_level

var _lv := {}


func _voice_level() -> void:
	var now := _ms()
	var t: int = _pids.get("Talker", -1)
	# Phases: off (tone off), on, boost (on + a 40 m range boost), after (tone off again). Each:
	# step A sets it up and settles, step B measures (the "after" one skips the first 600 ms).
	var key: String = ["", "", "off", "", "on", "", "boost", "", "after", ""][mini(_step, 9)]
	if key != "" and (key != "after" or now > _wait_until - 400):
		var l: float = game.mode.voice_level(t)
		var a: Array = _lv.get(key, [1e9, 0.0, 0.0, 0])
		_lv[key] = [minf(a[0], l), maxf(a[1], l), a[2] + l, a[3] + 1]
	if now < _wait_until:
		return
	match _step:
		0:
			if not _joined(["Talker", "Far"]):
				return
			_place("Talker", Vector3(2, 1.3, 6), -1)
			_place("Far", Vector3(2, 1.3, 58), -1)
			_place("Lab", Vector3(2, 1.3, 9), -1)
			_cmd("Talker", "tone", false)
			_step = 1
			_wait_until = now + 800
		1:
			# A fresh client can still be loading when "tone off" is sent, then flush the tone it
			# generated meanwhile: start the "off" window only once the server has heard nothing for a
			# while after hearing it (or 4 s), so it measures the meter, not the talker's start-up.
			if not _out.has("_quiet_cap"):
				_out["_quiet_cap"] = now + 4000
			if game.mode.voice_level(t) > 0.0:
				_out["_quiet_at"] = now
			if (not _out.has("_quiet_at") or now - int(_out["_quiet_at"]) < 500) and now < int(_out["_quiet_cap"]):
				return
			_out.erase("_quiet_at")
			_out.erase("_quiet_cap")
			_step = 2
			_wait_until = now + 1500
		2:
			_cmd("Far", "reset")   # count only frames heard after Far is in place (it spawned near the talker)
			_cmd("Talker", "tone", true)
			_step = 3
			_wait_until = now + 600
		3:
			_step = 4
			_wait_until = now + 1500
		4:
			_all_cmd("report")   # Far: heard nothing without the boost
			_step = 5
			_wait_until = now + 600
		5:
			# Read the unboosted count first, THEN reset + boost (doing both at once let boosted frames
			# slip into the "unboosted" count: a flaky far_culled).
			_out["far_on"] = int(_rep("Far").get("pos", 0)) + int(_rep("Far").get("flat", 0))
			_cmd("Far", "reset")
			game.mode.voice_range_boost(t, 40.0)
			_step = 6
			_wait_until = now + 1500
		6:
			_all_cmd("report")
			_cmd("Talker", "tone", false)
			_step = 8
			_wait_until = now + 1000
		8:
			_step = 9
			_wait_until = now + 300
		9:
			_out["far_boost"] = int(_rep("Far").get("pos", 0))
			var r: Dictionary = _rep("Far")
			_out["far_vol_db"] = snappedf(float(r.get("vol", {}).get(t, -99.0)), 0.1)
			for k in _lv:
				var a: Array = _lv[k]
				_out["lvl_" + k] = [snappedf(a[0], 0.001), snappedf(a[1], 0.001), snappedf(a[2] / maxi(a[3], 1), 0.001)]
			_check("silent_zero", float(_lv["off"][1]) == 0.0)
			_check("tone_level", float(_lv["on"][0]) > 0.15 and float(_lv["on"][1]) < 0.5)
			_check("after_zero", float(_lv["after"][1]) == 0.0)
			_check("far_culled", int(_out["far_on"]) == 0)
			_check("boost_reaches", int(_out["far_boost"]) >= 15 and float(r.get("boost", {}).get(t, 0.0)) == 40.0)
			_check("boost_fades_in", float(_out["far_vol_db"]) > -40.0)
			_finish("voice_level")


# ------------------------------------------------------------------ voice_ron (Ready or Not)

func _voice_ron() -> void:
	var now := _ms()
	if now < _wait_until:
		return
	var m = game.mode
	var talk := func(): return int(m.lab_m.get("talk_noises", 0))
	match _step:
		0:
			if game.mode_id == "lobby":
				if _joined(["Talker"]):
					game.server_load_mode("ready_or_not")   # (starts with both of us: host = seeker)
				return
			if m.get("_released") != true or not _joined(["Talker"]):
				return
			if not m._hiders().has(_body("Talker")):
				return
			var s: Vector3 = _body("Lab").global_position
			_place("Talker", Vector3(s.x + 5.0, 1.3, s.z + 3.0), -1)
			_body("Talker").team = -1
			_cmd("Talker", "tone", false)
			_step = 1
			_wait_until = now + 600
		1:
			_out["_n0"] = talk.call()
			_step = 2
			_wait_until = now + 2000
		2:
			_out["silent_noises"] = talk.call() - int(_out["_n0"])
			_cmd("Talker", "tone", true)
			_out["_n1"] = talk.call()
			_step = 3
			_wait_until = now + 2600
		3:
			_out["near_noises"] = talk.call() - int(_out["_n1"])
			var s: Vector3 = _body("Lab").global_position
			_place("Talker", Vector3(-2.0, 1.3, s.z + 18.0), -1)
			_step = 4
			_wait_until = now + 700
		4:
			_out["_n2"] = talk.call()
			_step = 5
			_wait_until = now + 2000
		5:
			_out["far_noises"] = talk.call() - int(_out["_n2"])
			_out["rustles"] = int(m.rustles.get(_pids["Talker"], 0))
			_check("silent_quiet", int(_out["silent_noises"]) == 0)
			_check("talking_rustles", int(_out["near_noises"]) >= 2)
			_check("far_quiet", int(_out["far_noises"]) == 0)
			for k in _out.keys():
				if str(k).begins_with("_"):
					_out.erase(k)
			_finish("voice_ron")


# ------------------------------------------------------------------ chat_block (host only)

var _cb := {}


func _key(code: Key, pressed: bool, uni := 0) -> void:
	var e := InputEventKey.new()
	e.physical_keycode = code
	e.keycode = code
	e.unicode = uni
	e.pressed = pressed
	Input.parse_input_event(e)


func _chat_block() -> void:
	var now := _ms()
	if now < _wait_until:
		return
	var box = game.hud.get_node_or_null("ChatBox") if game.hud != null else null
	var inp: Dictionary = game.inputs.get(1, {})
	match _step:
		0:
			if box == null or not game.players_by_peer.has(1):
				return
			Input.action_press("jump")
			Input.action_press("move_up")
			_step = 1
			_wait_until = now + 200
		1:
			_cb["free_moves"] = (int(inp.get("b", 0)) & 1) == 1 and (inp.get("m", Vector2.ZERO) as Vector2).length() > 0.5
			Input.action_release("jump")
			Input.action_release("move_up")
			_key(KEY_ENTER, true)
			_step = 2
			_wait_until = now + 200
		2:
			_key(KEY_ENTER, false)
			_cb["opened"] = box.typing
			# type "w v e" with real key events: the move/vote/use binds see them too
			for k in [[KEY_W, 119], [KEY_SPACE, 32], [KEY_V, 118], [KEY_SPACE, 32], [KEY_E, 101], [KEY_T, 116]]:
				_key(k[0], true, k[1])
			Input.action_press("jump")   # held keys while typing
			Input.action_press("move_up")
			Input.action_press("voice_ptt")
			_step = 3
			_wait_until = now + 300
		3:
			_cb["typed_blocked"] = int(inp.get("b", 0)) == 0 and (inp.get("m", Vector2.ZERO) as Vector2).length() < 0.01
			_cb["hud_blocking"] = game.hud.blocking()
			_cb["vote_menu_closed"] = not game.hud._vote.visible
			var v = game.get_node("Voice")
			_cb["ptt_blocked"] = not v._gate(PackedFloat32Array())
			_cb["text"] = box._edit.text
			for k in [KEY_W, KEY_SPACE, KEY_V, KEY_E, KEY_T]:
				_key(k, false)
			Input.action_release("jump")
			Input.action_release("move_up")
			Input.action_release("voice_ptt")
			_key(KEY_ENTER, true)
			_step = 4
			_wait_until = now + 300
		4:
			_key(KEY_ENTER, false)
			_cb["closed"] = not box.typing
			var got := false
			for l in chat.log_lines:
				if l[2] == "Lab" and str(l[4]) == "w v et":
					got = true
			_cb["sent"] = got
			Input.action_press("jump")
			_step = 5
			_wait_until = now + 200
		5:
			_cb["moves_again"] = (int(inp.get("b", 0)) & 1) == 1
			Input.action_release("jump")
			_out = _cb.duplicate()
			for k in ["free_moves", "opened", "typed_blocked", "hud_blocking", "vote_menu_closed", "ptt_blocked", "closed", "sent", "moves_again"]:
				_check(k, bool(_cb.get(k, false)))
			_finish("chat_block")


# ------------------------------------------------------------------ voice_codec (no network)

func _codec() -> void:
	var enc = VoiceCodec.new()
	var sig := 0.0
	var err := 0.0
	var n := 0
	var bytes := 0
	var t0 := Time.get_ticks_usec()
	for f in 50:   # 2 s
		var pcm := VoiceCodec.tone(f * VoiceCodec.FRAME, VoiceCodec.FRAME)
		var data: PackedByteArray = enc.encode(pcm)
		bytes += data.size()
		var back := VoiceCodec.decode(data)
		for k in pcm.size():
			sig += pcm[k] * pcm[k]
			err += (pcm[k] - back[k]) * (pcm[k] - back[k])
		n += pcm.size()
	var us := Time.get_ticks_usec() - t0
	var snr := 10.0 * log(sig / maxf(err, 1e-12)) / log(10.0)
	_out["snr_db"] = snappedf(snr, 0.1)
	_out["frame_bytes"] = VoiceCodec.BYTES
	_out["payload_Bps"] = bytes / 2
	_out["codec_ms_per_s"] = snappedf(us / 2000.0, 0.01)
	_check("snr", snr > 18.0)
	_check("frame_size", VoiceCodec.BYTES == 323 and bytes / 2 == 8075)
	# a lost frame doesn't break the next one: decode frame 30 on its own
	var enc2 = VoiceCodec.new()
	var last: PackedByteArray
	for f in 31:
		last = enc2.encode(VoiceCodec.tone(f * VoiceCodec.FRAME, VoiceCodec.FRAME))
	var alone := VoiceCodec.decode(last)
	var ref := VoiceCodec.tone(30 * VoiceCodec.FRAME, VoiceCodec.FRAME)
	var e2 := 0.0
	var s2 := 0.0
	for k in ref.size():
		e2 += (ref[k] - alone[k]) * (ref[k] - alone[k])
		s2 += ref[k] * ref[k]
	_check("frames_independent", 10.0 * log(s2 / maxf(e2, 1e-12)) / log(10.0) > 18.0)
	# resampler: 1 s of 48 kHz stereo -> 16000 mono samples, 44.1 kHz too
	for rate in [48000.0, 44100.0]:
		var rs = VoiceCodec.Resampler.new(rate)
		var src := PackedVector2Array()
		src.resize(int(rate))
		for k in src.size():
			var s := 0.5 * sin(TAU * 300.0 * k / rate)
			src[k] = Vector2(s, s)
		var out := PackedFloat32Array()
		rs.push(src, 1.0, out)
		_out["resample_%d" % int(rate)] = out.size()
		_check("resample_%d_ok" % int(rate), absi(out.size() - 16000) <= 1 and VoiceCodec.rms(out) > 0.3)
	_check("clean_text", chat.clean("  hi\n\tthere\u202e  ") == "hi there")
	# the Settings > Voice page and the pause menu's mute list build without errors
	var s = load("res://scripts/ui/settings.gd").open(game.hud)
	s._show("Voice")
	await get_tree().process_frame
	await get_tree().process_frame
	_check("settings_page", s.pages.has("Voice") and s.pages["Voice"].visible)
	s._close()
	game.hud._set_paused(true)
	await get_tree().process_frame
	_check("pause_mute_list", game.hud._pause.find_children("*", "VBoxContainer", true, false).any(func(c): return c.has_method("refresh")))
	game.hud._set_paused(false)
	_finish("voice_codec")


# ------------------------------------------------------------------ client side (the children)

func client_cmd(cmd: String, arg: Variant) -> void:
	var v = game.get_node("Voice")
	match cmd:
		"say":
			chat.send(str(arg[0]), bool(arg[1]))
		"tone":
			v.test_tone = bool(arg)
		"mode":
			v.test_mode = int(arg)
		"fx_on":
			VoicePrefs.pref("fx_on")
			VoicePrefs._cache["fx_on"] = bool(arg)   # (not saved: labs never write settings.cfg)
			v.apply_prefs()
		"reset":
			v.stats.bob_max = 0.0
			v.stats.sent = 0
			v.stats.sent_bytes = 0
			v.stats.rx = {}
			v.stats.rx_pos = 0
			v.stats.rx_flat = 0
			v.stats.rx_rms = 0.0
			_bw = {"t": Time.get_ticks_msec(), "b": _enet_sent()}
		"report":
			var lines: Array = []
			for l in chat.log_lines:
				lines.append([l[0], l[2], l[4]])
			var secs := maxf(0.001, (Time.get_ticks_msec() - int(_bw.get("t", 0))) / 1000.0)
			var bus := {}
			var mask := {}
			var vol := {}
			for pid in v._outs:
				bus[pid] = {}
				for f in v._outs[pid]:
					var pl: Node = v._outs[pid][f].player
					bus[pid][f] = str(pl.bus)
					if pl is AudioStreamPlayer3D:
						mask[pid] = pl.area_mask
						vol[pid] = pl.volume_db
			chat._s_lab.rpc_id(1, {"lines": lines, "pos": v.stats.rx_pos, "flat": v.stats.rx_flat, "rms": v.stats.rx_rms,
				"bus": bus, "mask": mask, "vol": vol, "boost": v.boost.duplicate(), "bob_max": float(v.stats.get("bob_max", 0.0)),
				"sent": v.stats.sent, "sent_bytes": v.stats.sent_bytes,
				"enet_bps": (_enet_sent() - int(_bw.get("b", 0))) / secs if not _bw.is_empty() else 0.0})


func _enet_sent() -> int:
	var p = multiplayer.multiplayer_peer
	if p is ENetMultiplayerPeer and p.host != null:
		_bw_total += p.host.pop_statistic(ENetConnection.HOST_TOTAL_SENT_DATA)
	return _bw_total


var _bw_total := 0
