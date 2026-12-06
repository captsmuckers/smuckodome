extends RefCounted
## Labs for the PRACTICE WARM-UP (scripts/pregame.gd; lab.sh: pregame_practice*, pregame_replay).
##   pregame_practice (bombs): 3 stand-ins + a bot. A majority votes practice; the mode's own end (its clock)
##     fires during practice: the level reloads and practice goes on (no results, no round). 3 of 4 people
##     ready: no countdown (the bot doesn't block, the 4th does); the 4th readies: MATCH IN 5; one un-readies:
##     it stops; ready again: the countdown runs out and the real match starts AT ONCE (no pre-game) on the same
##     level with the same teams; its end records 1 round.
##   pregame_practice_rounds (lawn_chairs, a best-of-3): practice outlives a round end AND the match win: the
##     rounds start over at 1 in place (no reload); the host's start (pause menu Start match) runs the
##     countdown, an un-ready doesn't stop it; the real match starts at round 1 with clean scores.
##   pregame_practice_cap (bombs): the cap is 5 min; near the end: the 1:00 and 0:10 warnings, then MATCH IN 5
##     (why "time"), then the real match.
##   pregame_practice_yard (bombs): practice, then the host's pause menu Back to the yard: practice stops (no
##     countdown, no real match), the PRACTICE ENDED card, then the yard; no round recorded, no pay.
##   pregame_practice_yardvote (bombs): the same by the >half vote: host + 2 stand-ins, one stand-in's Back to the
##     yard starts the vote (1 of 3 doesn't pass), the second passes it: practice stops, then the yard.
##   pregame_replay (kart): the host's Start match during practice starts the countdown; the real match is on the
##     same track (game.replay_level) with the same teams plan.
##   pregame_practice_net (bombs): a real --join client (no --bot) sees the PRACTICE badge and READY n/N, presses
##     V (a real key event), the server counts it ready, the client sees MATCH IN, then the real match starts.
##   pregame_practice_soak (any --mode, not in lab.sh: the per-mode survey): practice, then the lab forces the
##     game's end (round_mode: wins rounds until the match starts over; a clock: runs it out once), then lets it
##     play by itself for 30 s, counting its own restarts / loops (a solo warm-up shouldn't reload every few s);
##     practice must survive, never show results, then the host's start must reach the real match.
##   pregame_practice_keys (deadline, whose own V / Y are toner / swap): in practice a real V press readies (and
##     throws no toner), a real pad Y un-readies (and doesn't swap), D-pad right still swaps; the badge's key chip
##     names V on the keyboard and Y on the pad.
##   pregame_practice_shot: not a test (screenshots, not in lab.sh): practice with READY 1/3, then the countdown.

var pg   # scripts/pregame.gd
var game
var clock := 0.0
var phase := 0
var log := {}
var events: Array = []
var _kids: Array = []
var _logs := {}
var _w0 := 0.0


static func handles(lab: String) -> bool:
	return lab.begins_with("pregame_practice") or lab == "pregame_replay"


func _init(p) -> void:
	pg = p
	game = p.game


func _stand_ins(n: int) -> void:
	for k in n:
		Net.players[901 + k] = {"name": "Stand%d" % k, "color": Color.GRAY, "seq": 100 + k}


func tick(dt: float) -> void:
	if phase == 99:
		return
	clock += dt
	if game._state == "results" and not events.has("go_match"):
		log["results_in_practice"] = true
	match Net.lab:
		"pregame_practice":
			_practice_lab()
		"pregame_practice_rounds":
			_rounds_lab()
		"pregame_practice_cap":
			_cap_lab()
		"pregame_replay":
			_replay_lab()
		"pregame_practice_net":
			_net_lab()
		"pregame_practice_shot":
			_shot_lab()
		"pregame_practice_soak":
			_soak_lab()
		"pregame_practice_keys":
			_keys_lab()
		"pregame_practice_yard", "pregame_practice_yardvote":
			_yard_lab()
	if clock > 200.0 and phase != 99 and Net.lab != "pregame_practice_net":
		finish(false)


## A pregame.gd moment: "go" (the pre-game ended / the real match started), "restart", "countdown", "cancel",
## "warn60", "warn10", "over".
func event(what: String) -> void:
	if what == "go":
		what = "go_practice" if pg.practicing else "go_match"
	events.append(what)
	if what == "go_match":
		log["match_state"] = game._state
		log["match_how"] = pg.how
		log["match_level"] = pg.cur_map()
		log["match_plan_same"] = game.mode.team_plan == log.get("plan", {})
		log["rounds_at_match"] = Net.rounds_played
	if what == "go_practice":
		log["plan"] = game.mode.team_plan.duplicate()
		log["practice_level"] = pg.cur_map()
		log["cap"] = snappedf(pg.practice_t, 1.0)
	if what == "countdown":
		log["countdown_why"] = pg.go_why


# ------------------------------------------------------------------ pregame_practice (bombs)
func _practice_lab() -> void:
	if phase == 0:
		phase = 1
		_stand_ins(3)
		Net.players[950] = {"name": "Bot", "color": Color.GRAY, "seq": 150, "bot": true}
	if phase == 1 and game._state == "intro":
		phase = 2
		pg.ask(901, "practice")
		log["one_vote"] = pg.wants_practice()
		pg.ask(902, "practice")
		pg.ask(903, "practice")
		log["three_votes"] = pg.wants_practice()
		pg.ask(1, "start")
	elif phase == 2 and pg.practicing and game._state == "play":
		phase = 3
		game.mode.time_left = 0.5   # the practice "match" ends on its own clock: practice must go on
	elif phase == 3 and events.has("restart"):
		phase = 4
		log["_t4"] = clock
		log["after_restart"] = pg.practicing and game._state == "play" and game.mode.practicing
		log["rounds_in_practice"] = Net.rounds_played
	elif phase == 4 and clock > log._t4 + 1.0:
		phase = 5
		for pid in [1, 901, 902]:
			pg.ask(pid, "ready")
		log["_t5"] = clock
	elif phase == 5 and clock > log._t5 + 1.0:
		phase = 6
		log["three_ready_go"] = pg.go_t   # -1: Stand2 isn't ready (the bot is)
		log["bot_ready"] = pg.ready.has(950)
		log["hud_three"] = (pg.practice_hud().r as Array).size()
		log["hud_n"] = pg.practice_hud().n
		pg.ask(903, "ready")
		log["_t6"] = clock
	elif phase == 6 and clock > log._t6 + 1.0:
		phase = 7
		log["countdown_on"] = pg.go_t > 0.0 and pg.go_why == "ready"
		pg.ask(902, "ready")   # (a toggle: un-ready)
		log["_t7"] = clock
	elif phase == 7 and clock > log._t7 + 0.2:
		phase = 8
		log["cancelled"] = pg.go_t < 0.0 and events.has("cancel")
		pg.ask(902, "ready")
		log["_t8"] = clock
	elif phase == 8 and events.has("go_match"):
		phase = 9
		log["countdown_s"] = snappedf(clock - log._t8, 0.1)
		game.mode.time_left = 0.5   # the real match ends: it records 1 round
	elif phase == 9 and game._state == "results":
		log["rounds_after_match"] = Net.rounds_played
		finish(log.three_votes and not log.one_vote and log.after_restart and log.rounds_in_practice == 0
			and not log.get("results_in_practice", false) and log.three_ready_go < 0.0 and log.bot_ready
			and log.hud_three == 3 and log.hud_n == 4 and log.countdown_on and log.cancelled
			and log.countdown_s >= 4.5 and log.countdown_s <= 6.0 and log.match_state == "play"
			and log.match_how == "ready" and log.match_plan_same and log.rounds_at_match == 0
			and log.rounds_after_match == 1 and log.cap == 300.0 and not pg.practicing)


# ------------------------------------------------------------------ pregame_practice_rounds (lawn_chairs)
func _rounds_lab() -> void:
	var m = game.mode
	if phase == 0:
		phase = 1
		_stand_ins(1)
	if phase == 1 and game._state == "intro":
		phase = 2
		pg.ask(1, "practice")   # the host: YES
		pg.ask(1, "start")
	elif phase == 2 and pg.practicing and game._state == "play":
		phase = 3
		m.lab_quiet = true   # (the game's own round_tick is off: the lab ends the rounds)
		log["max_round"] = 0
		log["wins_seen"] = 0
	elif phase == 3:
		log.max_round = maxi(int(log.max_round), int(m.round_n))
		log.wins_seen = maxi(int(log.wins_seen), int(m.round_wins.get(1, 0)))
		if m.phase == "play":
			m.end_round([1])   # the host wins every round: 2-0 decides the match
		if int(log.max_round) >= 2 and m.round_n == 1 and m.phase == "countdown":
			phase = 4   # started over at round 1
			log["restarts"] = pg.restarts
			log["wins_after"] = m.round_wins.size()
			log["still"] = pg.practicing and game._state == "play" and m.phase != "done"
			log["_t4"] = clock
	elif phase == 4 and clock > log._t4 + 0.5:
		phase = 5
		pg.ask(1, "start")   # the host's pause menu: Start match
		log["host_go"] = pg.go_t > 0.0 and pg.go_why == "host"
		pg.ask(1, "ready")
		pg.ask(1, "ready")   # ready then un-ready: a host countdown keeps going
		log["_t5"] = clock
	elif phase == 5 and events.has("go_match"):
		phase = 6
		log["countdown_s"] = snappedf(clock - log._t5, 0.1)
		log["real_round"] = game.mode.round_n
		log["real_wins"] = game.mode.round_wins.size()
		finish(log.still and log.restarts == 0 and log.wins_seen >= 2 and log.wins_after == 0 and log.host_go
			and log.countdown_s >= 4.5 and log.countdown_s <= 6.0 and log.match_state == "play" and log.match_how == "host"
			and log.real_round == 1 and log.real_wins == 0 and log.rounds_at_match == 0
			and not log.get("results_in_practice", false) and not game.mode.practicing)


# ------------------------------------------------------------------ pregame_practice_cap (bombs)
func _cap_lab() -> void:
	if phase == 0:
		phase = 1
		_stand_ins(1)
	if phase == 1 and game._state == "intro":
		phase = 2
		pg.ask(1, "practice")
		pg.ask(1, "start")
	elif phase == 2 and pg.practicing and game._state == "play":
		phase = 3
		pg.practice_t = 62.0   # (skip ahead: 3:58 of practice gone)
	elif phase == 3 and events.has("warn60"):
		phase = 4
		log["warn60_t"] = pg.practice_hud().t
		pg.practice_t = 12.0
	elif phase == 4 and events.has("warn10"):
		phase = 5
		log["warn10_t"] = pg.practice_hud().t
		log["_t5"] = clock
	elif phase == 5 and events.has("countdown") and not log.has("cd_t"):
		log["cd_t"] = snappedf(clock - log._t5, 0.1)
		log["hud_go"] = pg.practice_hud().go
	elif phase == 5 and events.has("go_match"):
		phase = 6
		finish(log.cap == 300.0 and log.warn60_t == 60 and log.warn10_t == 10 and log.get("countdown_why", "") == "time"
			and log.cd_t >= 4.5 and log.cd_t <= 5.5 and log.hud_go == 5 and log.match_state == "play" and log.match_how == "time"
			and events.find("warn60") < events.find("warn10") and events.find("warn10") < events.find("countdown"))


# ------------------------------------------------------------------ pregame_practice_yard / _yardvote (bombs)
func _yard_lab() -> void:
	var by_vote := Net.lab == "pregame_practice_yardvote"
	if phase == 0:
		phase = 1
		_stand_ins(2)
	if phase == 1 and game._state == "intro":
		phase = 2
		pg.ask(1, "practice")   # the host: YES
		pg.ask(1, "start")
	elif phase == 2 and pg.practicing and game._state == "play":
		phase = 3
		log["_t3"] = clock
	elif phase == 3 and clock > log._t3 + 1.0:
		phase = 4
		if by_vote:
			game.end_request(901)   # Stand0: Back to the yard (starts the vote: 1 of 3)
			log["one_of_three_stays"] = pg.practicing and game._state == "play" and game._endvote_t > 0.0
			log["vote_how"] = game._endvote_how()
			game.end_request(902)   # Stand1 agrees: 2 of 3 passes
		else:
			game.end_request(1)   # the host's Back to the yard
		log["practice_off"] = not pg.practicing and pg.go_t < 0.0 and not game.mode.practicing
		log["state_after"] = game._state
	elif phase == 4 and game.mode_id == "lobby" and game._state != "results":
		phase = 5
		log["yard"] = true
		log["rounds"] = Net.rounds_played
		finish(log.practice_off and log.state_after == "results" and log.rounds == 0 and not events.has("go_match")
			and not events.has("countdown") and events.has("yard") and not pg.practicing
			and (not by_vote or (log.one_of_three_stays and str(log.vote_how).contains("Back to the yard"))))


# ------------------------------------------------------------------ pregame_replay (kart)
func _replay_lab() -> void:
	if phase == 0:
		phase = 1
	if phase == 1 and game._state == "intro":
		phase = 2
		pg.ask(1, "practice")   # the host: YES
		log["host_yes"] = pg.wants_practice()
		pg.ask(1, "start")
	elif phase == 2 and pg.practicing and game._state == "play":
		phase = 3
		log["_t3"] = clock
	elif phase == 3 and clock > log._t3 + 1.0:
		phase = 4
		pg.ask(1, "start")   # the host's Start match: MATCH IN 5, then the real match
		log["host_go"] = pg.go_why == "host" and pg.practicing
	elif phase == 4 and events.has("go_match"):
		phase = 5
		finish(log.host_yes and log.host_go and log.match_level != "" and log.match_level == log.practice_level
			and log.match_plan_same and log.match_state == "play" and Net.rounds_played == 0)


# ------------------------------------------------------------------ pregame_practice_net (bombs)
## (Headless labs run faster than real time and the client takes seconds to start: wall-clock waits; the
## pre-game and the practice cap are held until the client is in / ready.)
func _net_lab() -> void:
	var wall := Time.get_ticks_msec() / 1000.0
	if phase == 0:
		phase = 1
		_w0 = wall
		_spawn("Joe")
	if phase == 1:
		pg.t = 20.0   # (hold the pre-game)
		if _pid("Joe") != 0 and game._state == "intro":
			phase = 2
			log["joe_bot"] = Net.is_bot(_pid("Joe"))
			pg.ask(1, "practice")
			pg.ask(1, "start")
	elif phase == 2 and pg.practicing:
		phase = 3
		pg.ask(1, "ready")
	if phase == 3:
		pg.practice_t = 200.0   # (hold the cap)
		if pg.ready.has(_pid("Joe")):
			phase = 4
			log["joe_ready"] = true
			log["countdown_why"] = pg.go_why
	if phase == 4 and events.has("go_match"):
		phase = 5
		log["_w5"] = wall
	if phase == 5 and wall > float(log._w5) + 2.0:
		phase = 6
		var txt := _read("Joe")
		log["client_badge"] = txt.contains("PRACTICE_HUD PRACTICE")
		log["client_ready_count"] = txt.contains("READY 1/2")
		log["client_pressed"] = txt.contains("PRACTICE_KEY V")
		log["client_countdown"] = txt.contains("PRACTICE_GO")
		log["client_errors"] = txt.count("SCRIPT ERROR")
		_kill()
		finish(not log.joe_bot and log.joe_ready and log.countdown_why == "ready" and log.client_badge
			and log.client_ready_count and log.client_pressed and log.client_countdown and log.client_errors == 0
			and log.match_state == "play")
	if phase >= 1 and phase < 6 and wall > _w0 + 150.0:
		log["client_log_tail"] = _read("Joe").right(600)
		_kill()
		finish(false)


func _spawn(nm: String) -> void:
	var path := ProjectSettings.globalize_path("user://lab_practice%s_%s.log" % [Net.Wallet.lab_tag(), nm])
	DirAccess.remove_absolute(path)
	_logs[nm] = path
	var args := PackedStringArray(["--headless", "--fixed-fps", "60", "--log-file", path])
	if OS.has_feature("editor"):
		args.append_array(["--path", ProjectSettings.globalize_path("res://")])
	args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=" + nm, "--lab=pregame_practice_client"])
	var pid := OS.create_process(OS.get_executable_path(), args)
	if pid > 0:
		_kids.append(pid)


func _read(nm: String) -> String:
	var f := FileAccess.open(str(_logs.get(nm, "")), FileAccess.READ)
	return f.get_as_text() if f != null else ""


func _pid(nm: String) -> int:
	for pid in Net.players:
		if str(Net.players[pid].name) == nm:
			return pid
	return 0


func _kill() -> void:
	for k in _kids:
		OS.kill(k)
	_kids.clear()


static var _c_state := 0
static var _c_t := 0.0
static var _c_last := ""


## Client side (--lab=pregame_practice_client, scripts/ui/pregame_hud.gd _process): once the practice badge
## shows, print what it says, press V (a real key event), then report the MATCH IN countdown.
static func client_tick(h, dt: float) -> void:
	_c_t += dt
	var on: bool = h._prow.get_parent().visible and h._prow.get_child_count() >= 2
	if on:
		var texts: Array = []
		for c in h._prow.get_children():
			if c.get_child_count() > 0 and c.get_child(0) is Label:
				texts.append(c.get_child(0).text.get_slice(" ", 0) + " " + c.get_child(0).text.get_slice(" ", 1) if c.get_child(0).text.begins_with("READY") else c.get_child(0).text.get_slice(" ", 0))
		var line := " | ".join(PackedStringArray(texts))
		if line != _c_last:
			_c_last = line
			print("PRACTICE_HUD %s" % line)
	if _c_state == 0 and on:
		_c_state = 1
		_c_t = 0.0
	elif _c_state == 1 and _c_t > 1.0:
		_c_state = 2
		var e := InputEventKey.new()
		e.physical_keycode = KEY_V
		e.keycode = KEY_V
		e.pressed = true
		Input.parse_input_event(e)
		print("PRACTICE_KEY V")
	elif _c_state == 2 and _c_t > 0.6:
		_c_state = 3
		var e := InputEventKey.new()
		e.physical_keycode = KEY_V
		e.keycode = KEY_V
		e.pressed = false
		Input.parse_input_event(e)
	elif _c_state == 3 and h._go_box.visible:
		_c_state = 4
		print("PRACTICE_GO %s" % h._go_n.text)


# ------------------------------------------------------------------ pregame_practice_soak (any mode)
func _soak_lab() -> void:
	var m = game.mode
	if phase == 0:
		phase = 1
		log["mode"] = game.mode_id
	if phase == 1 and game._state == "intro":
		phase = 2
		pg.ask(1, "practice")
		pg.ask(1, "start")
	elif phase == 1 and clock > 20.0:
		finish(false)   # (no pre-game in this mode)
	elif phase == 2 and pg.practicing and game._state == "play":
		phase = 3
		log["_t3"] = clock
		log["loops"] = 0
		log["forced"] = 0
		log["_rn"] = 0
	elif phase == 3:
		if not pg.practicing:
			log["ended_early"] = true
			finish(false)
			return
		if pg.restarting:
			return
		var rm: bool = m.get("round_n") != null and m.has_method("end_round")
		if rm:
			if int(m.round_n) < int(log._rn):
				log.loops += 1
			log._rn = int(m.round_n)
		var forcing: bool = clock < log._t3 + (60.0 if rm else 15.0) and pg.restarts == 0 and log.loops == 0
		if forcing:
			if rm and m.phase == "play":
				m.end_round([1] if m.in_round(1) else [])
				log.forced += 1
			elif not rm and m.time_left > 1.0:
				m.time_left = 0.5
				log.forced += 1
			elif not rm and m.get("_winner") != null and int(m.get("_winner")) < 0:
				m.set("_winner", 0)   # (a mode with a winner instead of a clock: Paintball, Tug, Tower Wars)
				log.forced += 1
			elif not rm and m.get("ended") == false:
				m.set("ended", true)   # (Poker)
				log.forced += 1
			elif not rm and m.get("phase") is String and m.get("phase") != "done" and m.get("round_n") == null:
				m.set("phase", "done")   # (Blackjack)
				log.forced += 1
		elif not log.has("_nat0"):
			log["_nat0"] = clock   # from here on the game plays by itself: count its own ends
			log["_r0"] = pg.restarts
			log["_l0"] = log.loops
		if log.has("_nat0") and clock > float(log._nat0) + 30.0:
			phase = 4
			log["restarts_forced"] = log._r0
			log["loops_forced"] = log._l0
			log["restarts_natural_30s"] = pg.restarts - int(log._r0)
			log["loops_natural_30s"] = log.loops - int(log._l0)
			log["round_n"] = m.get("round_n")
			pg.start_now("host")
	elif phase == 4 and events.has("go_match"):
		phase = 5
		log["_t5"] = clock
	elif phase == 5 and clock > log._t5 + 2.0:
		finish(log.match_state == "play" and not log.get("results_in_practice", false) and not pg.practicing)


# ------------------------------------------------------------------ pregame_practice_keys (deadline)
const _Controls = preload("res://scripts/controls.gd")


func _ev_key(down: bool) -> void:
	var e := InputEventKey.new()
	e.physical_keycode = KEY_V
	e.keycode = KEY_V
	e.pressed = down
	Input.parse_input_event(e)


func _ev_pad(btn: int, down: bool) -> void:
	var e := InputEventJoypadButton.new()
	e.device = 0
	e.button_index = btn
	e.pressed = down
	Input.parse_input_event(e)


func _chip_text() -> String:
	var ph = game.hud.pregame_hud
	var out := ""
	for chip in ph._pkeys.get_children():
		for c in chip.get_children():
			if c is Label:
				out += c.text + " "
			elif c.get_child_count() > 0 and c.get_child(0) is Label:
				out += "[" + c.get_child(0).text + "] "
	return out.strip_edges()


func _keys_lab() -> void:
	var m = game.mode
	if phase == 0:
		phase = 1
		_stand_ins(1)   # (someone else not ready: no countdown while the lab presses keys)
	if phase == 1 and game._state == "intro":
		phase = 2
		pg.ask(1, "practice")
		pg.ask(1, "start")
	elif phase == 2 and pg.practicing and game._state == "play" and clock > 3.0:
		phase = 3
		log["_t"] = clock
		log["chips_kb"] = _chip_text()
		_ev_key(true)
	elif phase == 3 and clock > log._t + 0.1:
		phase = 4
		log["v_bits"] = m.local_input_bits(0)
		_ev_key(false)
	elif phase == 4 and clock > log._t + 0.4:
		phase = 5
		log["ready_after_v"] = pg.ready.has(1)
		log["nade_on_v"] = (int(log.v_bits) & 2048) != 0
		_Controls.using_pad = true
		_ev_pad(JOY_BUTTON_Y, true)
	elif phase == 5 and clock > log._t + 0.5:
		phase = 6
		log["y_bits"] = m.local_input_bits(0)
		_ev_pad(JOY_BUTTON_Y, false)
	elif phase == 6 and clock > log._t + 0.8:
		phase = 7
		log["ready_after_y"] = pg.ready.has(1)
		log["swap_on_y"] = (int(log.y_bits) & 64) != 0
		_ev_pad(JOY_BUTTON_DPAD_RIGHT, true)
	elif phase == 7 and clock > log._t + 0.9:
		phase = 8
		log["swap_on_dright"] = (m.local_input_bits(0) & 64) != 0
		_ev_pad(JOY_BUTTON_DPAD_RIGHT, false)
	elif phase == 8 and clock > log._t + 1.5:
		log["chips_pad"] = _chip_text()
		_Controls.using_pad = false
		finish(log.ready_after_v and not log.nade_on_v and not log.ready_after_y and not log.swap_on_y and log.swap_on_dright
			and str(log.chips_kb).begins_with("[V] Ready") and str(log.chips_pad).begins_with("[Y]")
			and pg.practicing)


# ------------------------------------------------------------------ pregame_practice_shot (screenshots)
func _shot_lab() -> void:
	if phase == 0:
		phase = 1
		_stand_ins(2)
	if phase == 1 and game._state == "intro":
		phase = 2
		pg.ask(1, "practice")
		pg.ask(1, "start")
	elif phase == 2 and pg.practicing:
		phase = 3
		pg.ask(901, "ready")
		pg.practice_t = 245.0
		if OS.get_cmdline_user_args().has("--shot-pad"):
			preload("res://scripts/controls.gd").using_pad = true
		log["_t3"] = clock
	elif phase == 3 and not log.has("_paused") and clock > log._t3 + 1.0 and OS.get_cmdline_user_args().has("--shot-pause"):
		log["_paused"] = true
		game.hud._set_paused(true)   # the practice pause menu: Start match + Back to the yard
	elif phase == 3:
		var args := OS.get_cmdline_user_args()
		if args.has("--shot-countdown") and clock > log._t3 + 1.0:
			phase = 4
			pg.start_now("host")
		pg.practice_t = 48.0 if args.has("--shot-warn") else maxf(pg.practice_t, 200.0)
	if phase == 4:
		pg.go_t = maxf(pg.go_t, 3.2)   # (hold MATCH IN 4 for the screenshot)


func finish(ok: bool) -> void:
	if phase == 99:
		return
	phase = 99
	log["ok"] = ok
	log["events"] = events
	for k in log.keys():
		if str(k).begins_with("_"):
			log.erase(k)
	print("LAB %s %s %s" % [Net.lab, "PASS" if ok else "FAIL", JSON.stringify(log)])
	game.get_tree().quit()
