extends RefCounted
## Labs for the PRACTICE WARM-UP (scripts/prematch.gd; lab.sh: prematch_practice*, prematch_replay). (The
## screen's own practice labs, prematch_practice_host / _vote / _return, are scripts/prematch_lab.gd.)
##   prematch_practice (bombs): 3 stand-ins + a bot. A majority votes practice; the mode's own end (its clock)
##     fires during practice: the level reloads and practice goes on (no results, no round). The start-the-match
##     vote (3 of 4): MATCH IN 5, then the real match straight away on the same level with the same teams; its
##     end records 1 round.
##   prematch_practice_rounds (lawn_chairs, a best-of-3): practice outlives a round end AND the match win: the
##     rounds start over at 1 in place (no reload); the host's Back to the pre-match, then START: the real match
##     starts at round 1 with clean scores.
##   prematch_practice_cap (bombs): the cap is 5 min; near the end: the 1:00 and 0:10 warnings, then MATCH IN 5
##     (why "time") and the real match straight away.
##   prematch_practice_yard (bombs): practice, then the host's pause menu Back to the yard: practice stops (no
##     screen, no real match), the PRACTICE ENDED card, then the yard; no round recorded, no pay.
##   prematch_practice_yardvote (bombs): the same by the >half vote: host + 2 stand-ins, one stand-in's Back to the
##     yard starts the vote (1 of 3 doesn't pass), the second passes it: practice stops, then the yard.
##   prematch_replay (kart): practice, the host's Back to the pre-match, START: the real match is on the same
##     track (game.replay_level) with the same teams plan.
##   prematch_practice_soak (any --mode, not in lab.sh: the per-mode survey): practice, then the lab forces the
##     game's end (round_mode: wins rounds until the match starts over; a clock: runs it out once), then lets it
##     play by itself for 30 s, counting its own restarts / loops; practice must survive, never show results,
##     then back to the screen and the host's start must reach the real match.
##   prematch_practice_keys (deadline, whose own V / Y are toner / swap): in practice a real V press votes to
##     start the match (and throws no toner), a real pad Y doesn't swap, D-pad right still swaps; the
##     badge's key chip names V on the keyboard and Y on the pad.
##   prematch_practice_shot: not a test (screenshots, not in lab.sh): practice with the end vote running.

var pg   # scripts/prematch.gd
var game
var clock := 0.0
var phase := 0
var log := {}
var events: Array = []


static func handles(lab: String) -> bool:
	return (lab.begins_with("prematch_practice") and not lab in ["prematch_practice_host", "prematch_practice_vote", "prematch_practice_return"]) \
		or lab == "prematch_replay"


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
		"prematch_practice":
			_practice_lab()
		"prematch_practice_rounds":
			_rounds_lab()
		"prematch_practice_cap":
			_cap_lab()
		"prematch_replay":
			_replay_lab()
		"prematch_practice_shot":
			_shot_lab()
		"prematch_practice_soak":
			_soak_lab()
		"prematch_practice_keys":
			_keys_lab()
		"prematch_practice_yard", "prematch_practice_yardvote":
			_yard_lab()
	if clock > 200.0 and phase != 99:
		finish(false)


## A prematch.gd moment: "go" (practice or the real match started), "back" (the screen again after practice),
## "restart", "back_in", "ep_vote", "warn60", "warn10", "yard"...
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
	if what == "go_practice" and not log.has("plan"):
		log["plan"] = game.mode.team_plan.duplicate()
		log["practice_level"] = pg.cur_map()
		log["cap"] = snappedf(pg.practice_t, 1.0)
	if what == "back_in":
		log["back_why"] = pg.back_why


func _screen_again() -> bool:
	return game._state == "intro" and not pg.practicing and pg.post_practice


# ------------------------------------------------------------------ prematch_practice (bombs)
func _practice_lab() -> void:
	if phase == 0:
		phase = 1
		_stand_ins(3)
		Net.players[950] = {"name": "Bot", "color": Color.GRAY, "seq": 150, "bot": true}
	if phase == 1 and game._state == "intro":
		phase = 2
		pg.ask(901, "practice")
		log["one_vote"] = pg.prac_in_t > 0.0
		pg.ask(902, "practice_yes")
		pg.ask(903, "practice_yes")
		log["three_votes"] = pg.prac_in_t > 0.0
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
		for pid in [1, 901, 950]:
			pg.ask(pid, "practice_end")   # (the bot doesn't vote: 2 of 4)
		log["two_of_four"] = pg.back_t < 0.0 and pg.ep_t > 0.0
		pg.ask(902, "practice_end")   # 3 of 4: MATCH IN 5, then the match straight away
		log["vote_starts"] = pg.go_t > 0.0 and pg.go_why == "vote"
		log["_t6"] = clock
		phase = 6
	elif phase == 6 and events.has("go_match"):
		phase = 7
		log["countdown_s"] = snappedf(clock - log._t6, 0.1)
		game.mode.time_left = 0.5   # the real match ends: it records 1 round
	elif phase == 7 and game._state == "results":
		log["rounds_after_match"] = Net.rounds_played
		finish(log.three_votes and not log.one_vote and log.after_restart and log.rounds_in_practice == 0
			and not log.get("results_in_practice", false) and log.two_of_four and log.vote_starts
			and log.countdown_s >= 4.5 and log.countdown_s <= 6.0 and log.match_state == "play" and not events.has("back")
			and log.match_how == "vote" and log.match_plan_same and log.rounds_at_match == 0
			and log.rounds_after_match == 1 and log.cap == 300.0 and not pg.practicing)


# ------------------------------------------------------------------ prematch_practice_rounds (lawn_chairs)
func _rounds_lab() -> void:
	var m = game.mode
	if phase == 0:
		phase = 1
		_stand_ins(1)
	if phase == 1 and game._state == "intro":
		phase = 2
		pg.ask(1, "practice")   # the host: everyone goes in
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
			pg.ask(1, "back")   # the host's pause menu: Back to the pre-match
	elif phase == 4 and _screen_again():
		phase = 5
		pg.ask(1, "start")
	elif phase == 5 and events.has("go_match"):
		phase = 6
		log["real_round"] = game.mode.round_n
		log["real_wins"] = game.mode.round_wins.size()
		finish(log.still and log.restarts == 0 and log.wins_seen >= 2 and log.wins_after == 0 and log.get("back_why", "") == "host"
			and log.match_state == "play" and log.match_how == "host" and log.real_round == 1 and log.real_wins == 0
			and log.rounds_at_match == 0 and not log.get("results_in_practice", false) and not game.mode.practicing)


# ------------------------------------------------------------------ prematch_practice_cap (bombs)
func _cap_lab() -> void:
	if phase == 0:
		phase = 1
		_stand_ins(1)
	if phase == 1 and game._state == "intro":
		phase = 2
		pg.ask(1, "practice")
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
		finish(log.cap == 300.0 and log.warn60_t == 60 and log.warn10_t == 10 and log.cd_t >= 4.5 and log.cd_t <= 5.5
			and log.hud_go == 5 and log.match_state == "play" and log.match_how == "time" and not events.has("back")
			and events.find("warn60") < events.find("warn10") and events.find("warn10") < events.find("countdown"))


# ------------------------------------------------------------------ prematch_practice_yard / _yardvote (bombs)
func _yard_lab() -> void:
	var by_vote := Net.lab == "prematch_practice_yardvote"
	if phase == 0:
		phase = 1
		_stand_ins(2)
	if phase == 1 and game._state == "intro":
		phase = 2
		pg.ask(1, "practice")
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
		log["practice_off"] = not pg.practicing and pg.back_t < 0.0 and not game.mode.practicing
		log["state_after"] = game._state
	elif phase == 4 and game.mode_id == "lobby" and game._state != "results":
		phase = 5
		log["rounds"] = Net.rounds_played
		finish(log.practice_off and log.state_after == "results" and log.rounds == 0 and not events.has("go_match")
			and not events.has("back") and events.has("yard") and not pg.practicing
			and (not by_vote or (log.one_of_three_stays and str(log.vote_how).contains("Back to the yard"))))


# ------------------------------------------------------------------ prematch_replay (kart)
func _replay_lab() -> void:
	if phase == 0:
		phase = 1
	if phase == 1 and game._state == "intro":
		phase = 2
		pg.ask(1, "practice")
	elif phase == 2 and pg.practicing and game._state == "play":
		phase = 3
		log["_t3"] = clock
	elif phase == 3 and clock > log._t3 + 1.0:
		phase = 4
		pg.ask(1, "back")
	elif phase == 4 and _screen_again():
		phase = 5
		log["screen_level"] = pg.cur_map()
		pg.ask(1, "start")
	elif phase == 5 and events.has("go_match"):
		phase = 6
		finish(log.get("back_why", "") == "host" and log.match_level != "" and log.match_level == log.practice_level
			and log.screen_level == log.practice_level and log.match_plan_same and log.match_state == "play"
			and Net.rounds_played == 0)


# ------------------------------------------------------------------ prematch_practice_soak (any mode)
func _soak_lab() -> void:
	var m = game.mode
	if phase == 0:
		phase = 1
		log["mode"] = game.mode_id
	if phase == 1 and game._state == "intro":
		phase = 2
		pg.ask(1, "practice")
	elif phase == 1 and clock > 20.0:
		finish(false)   # (no screen in this mode)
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
			pg.back_to_screen("host")
	elif phase == 4 and _screen_again():
		phase = 5
		pg.ask(1, "start")
	elif phase == 5 and events.has("go_match"):
		phase = 6
		log["_t6"] = clock
	elif phase == 6 and clock > log._t6 + 2.0:
		finish(log.match_state == "play" and not log.get("results_in_practice", false) and not pg.practicing)


# ------------------------------------------------------------------ prematch_practice_keys (deadline)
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
	var ph = game.hud.prematch_hud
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
		_stand_ins(1)   # (someone else: the host's vote alone doesn't pass, so practice goes on)
	if phase == 1 and game._state == "intro":
		phase = 2
		pg.ask(1, "practice")
	elif phase == 2 and pg.practicing and game._state == "play" and clock > 5.0:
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
		log["voted_after_v"] = pg.ep_yes.has(1) and pg.ep_t > 0.0
		log["nade_on_v"] = (int(log.v_bits) & 2048) != 0
		_Controls.using_pad = true
		_ev_pad(JOY_BUTTON_Y, true)
	elif phase == 5 and clock > log._t + 0.5:
		phase = 6
		log["y_bits"] = m.local_input_bits(0)
		_ev_pad(JOY_BUTTON_Y, false)
	elif phase == 6 and clock > log._t + 0.8:
		phase = 7
		log["still_practice_after_y"] = pg.practicing and pg.go_t < 0.0
		log["swap_on_y"] = (int(log.y_bits) & 64) != 0
		_ev_pad(JOY_BUTTON_DPAD_RIGHT, true)
	elif phase == 7 and clock > log._t + 0.9:
		phase = 8
		log["swap_on_dright"] = (m.local_input_bits(0) & 64) != 0
		_ev_pad(JOY_BUTTON_DPAD_RIGHT, false)
	elif phase == 8 and clock > log._t + 1.5:
		log["chips_pad"] = _chip_text()
		_Controls.using_pad = false
		finish(log.voted_after_v and not log.nade_on_v and log.still_practice_after_y and not log.swap_on_y and log.swap_on_dright
			and str(log.chips_kb).begins_with("[V] Vote: start the match") and str(log.chips_pad).begins_with("[Y]")
			and pg.practicing)


# ------------------------------------------------------------------ prematch_practice_shot (screenshots)
func _shot_lab() -> void:
	if phase == 0:
		phase = 1
		_stand_ins(2)
	if phase == 1 and game._state == "intro":
		phase = 2
		pg.ask(1, "practice")
	elif phase == 2 and pg.practicing:
		phase = 3
		pg.ask(901, "practice_end")
		pg.practice_t = 245.0
		if OS.get_cmdline_user_args().has("--shot-pad"):
			preload("res://scripts/controls.gd").using_pad = true
		log["_t3"] = clock
	elif phase == 3 and not log.has("_paused") and clock > log._t3 + 1.0 and OS.get_cmdline_user_args().has("--shot-pause"):
		log["_paused"] = true
		game.hud._set_paused(true)   # the practice pause menu: Back to the pre-match + Back to the yard
	elif phase == 3:
		pg.ep_t = maxf(pg.ep_t, 20.0)
		pg.practice_t = 48.0 if OS.get_cmdline_user_args().has("--shot-warn") else maxf(pg.practice_t, 200.0)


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
