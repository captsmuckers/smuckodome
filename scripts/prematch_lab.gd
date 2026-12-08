extends RefCounted
## Labs for the PRE-MATCH SCREEN's flow (scripts/prematch.gd; lab.sh prematch_*; most run in bombs, the old
## pregame_* labs' mode). Stand-ins 901.. are people in the roster (Net.players) without a body.
##   prematch_timer: nobody readies: the soft clock (60 s) runs out -> MATCH IN 5 ("time") -> the match.
##   prematch_ready: 3 stand-ins + a --bot (always ready). 3 of 4 people ready: most ready (the clock drops to
##     20), no countdown; the 4th readies: MATCH IN 5; one un-readies: it stops; ready again: the match ("ready").
##   prematch_most_ready: 2 of 4 ready: no 20 s clock; 3 of 4: 20 s; down to 2 of 4 it keeps running; the host
##     touching a setting puts it back to 30 (nobody un-readied); down to 1 of 4 (a third) it stops; 3 again:
##     it starts again; then it runs out: the match ("time").
##   prematch_force: a guest's START does nothing; the host's START: MATCH IN 5 that an un-ready can't stop;
##     nobody is AWAY after a host START.
##   prematch_off: --no-practice: PRACTICE asks are ignored, the HUD offers none; the host starts.
##   prematch_practice_host: a guest calls a practice vote, the host's PRACTICE passes it at once: PRACTICE IN 3,
##     everyone in, every READY cleared, practice runs on the real level.
##   prematch_practice_vote: a vote that can't pass any more fails early; nobody can call a second one on this
##     visit (the host still can); on a new visit, 2 yes and nobody else voting passes when the 15 s run out
##     (a majority of the votes cast, at least 2 yes): practice.
##   prematch_practice_return: the host's Back to settings: BACK IN 3, the screen (nobody ready, the clock at 60,
##     the same level and teams); practice again; the start-the-match vote (1 of 3 doesn't, 2 of 3 does):
##     MATCH IN 5 and the match straight away, on the same level and teams (no screen in between).
##   prematch_repeat: a game played this session, same settings: the screen opens on STARTING IN 10 and starts
##     by itself; nobody readied, but a repeat's start means everyone is here (nobody AWAY); the next repeat:
##     everyone READY shortens it to MATCH IN 5; the one after: a changed setting: the normal READY flow again.
##   prematch_hold: a repeat; a stand-in's HOLD stops STARTING IN 10: the normal READY flow, then the match.
##   prematch_away (tug): 2 of 4 ready when the soft clock runs out: the other 2 are AWAY; the level reloads once
##     with the 2 who are here on different teams and the AWAY ones added last (2 v 2); an AWAY stand-in's first
##     input brings them back.
##   prematch_cap: the soft clock runs during MATCH IN 5; un-readying after it ran out can't hold the screen (the
##     clock's MATCH IN 5 follows, and toggling READY can't stop that one); next visit: the hard cap (180 s up)
##     starts MATCH IN 5 whatever the clock says, a host setting change doesn't restart it, no practice vote.
##   prematch_pv_settle: a practice vote is running when the clock's countdown starts: it's settled on the votes
##     cast (2 yes, 0 no: practice); Back to the yard from practice puts 1 vs All IT turns back.
##   prematch_restart: everyone READY, MATCH IN 5; the host changes BOTS: nobody is un-readied, the countdown
##     starts again at 10, the row flashes; the match starts ("ready").
##   prematch_join: a person joins during MATCH IN (it goes on); a person joins during practice (they come back
##     with everyone); a spectator is never counted.
##   prematch_afk: a guest's change is refused and becomes a suggestion; the host idle 45 s: the guest gets "take
##     over?", takes over, changes settings (the HUD names the acting host) but gets no 30 s top-up and no RESET;
##     the host touches anything: back; a READY host counts as here (no offer however long they're idle).
##   prematch_pad: the host's screen with pad events only: LB / RB switch the tabs, the D-pad reaches a settings
##     row and steps it, Y readies, A on the focused READY un-readies, Enter on it does nothing.
##   prematch_shot: not a test (screenshots, not in lab.sh): three people + a bot, one ready, the screen held open;
##     --shot-vote: Ann's practice vote is running; --shot-tab=settings|teams; --shot-more: the MORE panel;
##     --shot-sug: Ann suggests BOTS OFF (the host's panel shows it); --shot-repeat: a repeat (STARTING IN 10, HOLD);
##     --shot-map: THE MAP tab; --shot-set: the host set BOTS OFF (a title-bar tag, the SETTINGS badge).
##   prematch_net: a real --join client (no --bot) sees the host's change, votes practice (passes with the host),
##     votes to come back with V in practice (passes with the host), readies on the screen with V: the match.

const S = preload("res://scripts/prematch_settings.gd")

var pg   # scripts/prematch.gd
var game
var clock := 0.0
var phase := 0
var log := {}
var events: Array = []
var _kids: Array = []
var _logs := {}
var _w0 := 0.0
var _mark := 0.0


func _init(p) -> void:
	pg = p
	game = p.game


func _stand_ins(n: int, from := 0) -> void:
	for k in n:
		Net.players[901 + from + k] = {"name": "Stand%d" % (from + k), "color": Color.GRAY, "seq": 100 + from + k}


func event(what: String) -> void:
	events.append(what)
	if what == "go":
		log["went_practice" if pg.practicing else "went_match"] = snappedf(clock, 0.1)


func _since(t: float) -> bool:
	return clock - _mark >= t


func _next() -> void:
	phase += 1
	_mark = clock


func tick(dt: float) -> void:
	if phase == 99:
		return
	clock += dt
	match Net.lab:
		"prematch_timer":
			_timer_lab()
		"prematch_ready":
			_ready_lab()
		"prematch_most_ready":
			_most_lab()
		"prematch_force":
			_force_lab()
		"prematch_off":
			_off_lab()
		"prematch_practice_host":
			_practice_host_lab()
		"prematch_practice_vote":
			_practice_vote_lab()
		"prematch_practice_return":
			_return_lab()
		"prematch_join":
			_join_lab()
		"prematch_afk":
			_afk_lab()
		"prematch_pad":
			_pad_lab()
		"prematch_net":
			_net_lab()
		"prematch_repeat":
			_repeat_lab()
		"prematch_hold":
			_hold_lab()
		"prematch_away":
			_away_lab()
		"prematch_restart":
			_restart_lab()
		"prematch_cap":
			_cap_lab()
		"prematch_pv_settle":
			_pv_settle_lab()
		"prematch_shot":
			_shot_lab()
			return
	if clock > 300.0 and Net.lab != "prematch_net":
		log["stuck_phase"] = phase
		finish(false)


func _on_screen() -> bool:
	return game._state == "intro" and not pg.practicing


# ------------------------------------------------------------------ timer / ready / most / force / off
func _timer_lab() -> void:
	if phase == 0 and _on_screen():
		_next()
		log["start_t"] = pg.t
	elif phase == 1 and game._state == "play":
		finish(log.start_t == pg.CLOCK and pg.how == "time" and not pg.practicing and float(log.went_match) > pg.CLOCK
			and float(log.went_match) < pg.CLOCK + pg.COUNTDOWN + 1.5 and events.find("countdown") >= 0)


func _ready_lab() -> void:
	if phase == 0 and _on_screen():
		_stand_ins(3)
		Net.players[950] = {"name": "Bot", "color": Color.GRAY, "seq": 150, "bot": true}
		_next()
	elif phase == 1 and _since(1.0):
		for pid in [1, 901, 902]:
			pg.ask(pid, "ready")
		_next()
	elif phase == 2 and _since(0.5):
		log["most"] = pg.most
		log["t_most"] = snappedf(pg.clock_left(), 0.1)
		log["no_countdown"] = pg.go_t < 0.0
		log["bot_ready"] = pg.ready.has(950)
		pg.ask(903, "ready")
		_next()
	elif phase == 3 and _since(0.5):
		log["countdown"] = pg.go_t > 0.0 and pg.go_why == "ready"
		pg.ask(903, "ready")   # (a toggle: un-ready)
		log["cancelled"] = pg.go_t < 0.0
		pg.ask(903, "ready")
		_next()
	elif phase == 4 and game._state == "play":
		log["after"] = snappedf(clock - _mark, 0.1)
		finish(log.most and log.t_most <= pg.MOST and log.t_most > pg.MOST - 1.0 and log.no_countdown and log.bot_ready
			and log.countdown and log.cancelled and pg.how == "ready" and log.after >= 4.5 and log.after <= 5.6
			and not pg.practicing)


func _most_lab() -> void:
	if phase == 0 and _on_screen():
		_stand_ins(3)
		_next()
	elif phase == 1 and _since(1.0):
		pg.ask(901, "ready")
		pg.ask(902, "ready")
		_next()
	elif phase == 2 and _since(0.5):
		log["two_still"] = not pg.most and pg.clock_left() > 50.0
		pg.ask(903, "ready")
		_next()
	elif phase == 3 and _since(0.5):
		log["three"] = pg.most and pg.clock_left() <= pg.MOST
		pg.ask(903, "ready")   # back to 2 of 4: it keeps running
		_next()
	elif phase == 4 and _since(0.5):
		log["two_keeps"] = pg.most and pg.clock_left() < pg.MOST
		_next()
	elif phase == 5 and pg.clock_left() < 10.0:
		pg.ask(1, "set:bots:off")   # the host touches a setting: at least 30 s again, nobody un-readied
		log["host_keep"] = snappedf(pg.clock_left(), 1.0)
		log["ready_kept"] = pg.ready_people()
		pg.ask(902, "ready")   # 1 of 4: a quarter (<= a third): it stops
		_next()
	elif phase == 6 and _since(0.3):
		log["third_stops"] = not pg.most
		pg.ask(902, "ready")
		pg.ask(903, "ready")   # 3 of 4: a new 20 s clock
		_next()
	elif phase == 7 and _since(0.3):
		log["again"] = pg.most and pg.clock_left() <= pg.MOST
		_next()
	elif phase == 8 and game._state == "play":
		finish(log.two_still and log.three and log.two_keeps and log.host_keep == pg.HOST_KEEP and log.ready_kept == 2
			and log.third_stops and log.again and pg.how == "time" and events.has("most") and events.has("most_off"))


func _force_lab() -> void:
	if phase == 0 and _on_screen():
		_stand_ins(3)
		_next()
	elif phase == 1 and _since(1.0):
		pg.ask(901, "start")
		log["guest_start"] = pg.go_t
		pg.ask(901, "ready")
		pg.ask(1, "start")
		log["host_start"] = pg.go_why
		pg.ask(901, "ready")   # un-ready: a host countdown goes on
		log["kept"] = pg.go_t > 0.0
		_next()
	elif phase == 2 and game._state == "play":
		log["after"] = snappedf(clock - _mark, 0.1)
		log["away"] = pg.away.keys()
		finish(log.guest_start < 0.0 and log.host_start == "host" and log.kept and pg.how == "host"
			and log.after >= 4.5 and log.after <= 5.6 and not pg.practicing and pg.away.is_empty())


func _off_lab() -> void:
	if phase == 0 and _on_screen():
		_stand_ins(3)
		_next()
	elif phase == 1 and _since(1.0):
		for pid in [901, 902, 903]:
			pg.ask(pid, "practice")
		pg.ask(1, "practice")
		log["vote"] = pg.pv_t
		log["practice_in"] = pg.prac_in_t
		log["hud_offer"] = pg.hud().offer
		pg.ask(1, "start")
		_next()
	elif phase == 2 and game._state == "play":
		finish(log.vote < 0.0 and log.practice_in < 0.0 and not log.hud_offer and not pg.practicing and pg.how == "host")


# ------------------------------------------------------------------ practice
func _practice_host_lab() -> void:
	if phase == 0 and _on_screen():
		_stand_ins(3)
		_next()
	elif phase == 1 and _since(1.0):
		pg.ask(902, "ready")
		pg.ask(901, "practice")   # a guest: a vote
		log["vote_on"] = pg.pv_t > 0.0 and pg.pv_yes.has(901)
		log["hud_pv"] = pg.hud().has("pv")
		pg.ask(1, "practice")   # the host: passes it at once
		log["practice_in"] = pg.prac_in_t
		log["ready_cleared"] = pg.ready_people() == 0
		_next()
	elif phase == 2 and pg.practicing and game._state == "play":
		log["after"] = snappedf(clock - _mark, 0.1)
		log["mode_practicing"] = game.mode.practicing
		log["bodies"] = game.players_by_peer.has(1)
		log["hud"] = game.mode_id != "lobby" and pg.practice_hud().t > 200
		finish(log.vote_on and log.hud_pv and log.practice_in == pg.PRAC_IN and log.ready_cleared and log.after >= 2.5
			and log.after <= 3.6 and log.mode_practicing and log.bodies and log.hud)


func _practice_vote_lab() -> void:
	if phase == 0 and _on_screen():
		_stand_ins(3)
		_next()
	elif phase == 1 and _since(1.0):
		pg.ask(901, "practice")
		pg.ask(902, "practice_no")
		pg.ask(903, "practice_no")   # 1 yes, 2 no, the host left: it can't pass any more
		log["early_fail"] = pg.pv_t < 0.0 and pg.pv_last == "failed"
		pg.ask(902, "practice")   # one vote per visit: nothing
		log["one_per_visit"] = pg.pv_t < 0.0 and pg.hud().pv_used
		pg.ask(1, "practice_yes")   # (no vote running: nothing)
		log["no_vote"] = pg.prac_in_t < 0.0
		pg.ask(1, "practice")   # the host can always call it
		log["host_calls"] = pg.prac_in_t > 0.0
		_next()
	elif phase == 2 and pg.practicing and game._state == "play" and _since(0.5):
		pg.ask(1, "back")   # Back to settings: a new visit
		_next()
	elif phase == 3 and _on_screen() and pg.post_practice:
		log["new_visit"] = not pg.pv_used
		pg.ask(902, "practice")
		pg.ask(903, "practice_yes")   # 2 yes; the host and 901 don't vote
		log["two_waits"] = pg.pv_t > 0.0 and pg.prac_in_t < 0.0
		_next()
	elif phase == 4 and pg.pv_t < 0.0:
		log["time_pass"] = pg.pv_last == "passed" and snappedf(clock - _mark, 1.0) >= pg.PVOTE - 1.0
		_next()
	elif phase == 5 and pg.practicing and game._state == "play":
		finish(log.early_fail and log.one_per_visit and log.no_vote and log.host_calls and log.new_visit and log.two_waits
			and log.time_pass and events.count("pvote") == 2 and events.count("pvote_fail") == 1)


func _return_lab() -> void:
	if phase == 0 and _on_screen():
		_stand_ins(2)
		log["plan"] = game.mode.team_plan.duplicate()
		log["level"] = pg.cur_map()
		_next()
	elif phase == 1 and _since(0.5):
		pg.ask(1, "practice")
		_next()
	elif phase == 2 and pg.practicing and game._state == "play" and _since(1.0):
		pg.ask(901, "back")   # a guest's Back to settings: nothing (host only)
		log["guest_back_ignored"] = pg.back_t < 0.0 and pg.ep_t < 0.0
		pg.ask(1, "back")
		log["host_back"] = pg.back_t > 0.0 and pg.back_why == "host"
		_next()
	elif phase == 3 and _on_screen() and pg.post_practice:
		log["back1"] = _back_ok()
		pg.ask(1, "practice")
		_next()
	elif phase == 4 and pg.practicing and game._state == "play" and _since(1.0):
		events.clear()
		pg.ask(901, "practice_end")
		log["one_of_three"] = pg.ep_t > 0.0 and pg.go_t < 0.0
		pg.ask(902, "practice_end")
		log["vote_starts"] = pg.go_t > 0.0 and pg.go_why == "vote"
		_next()
	elif phase == 5 and game._state == "play" and not pg.practicing and events.has("go"):
		log["after"] = snappedf(clock - _mark, 0.1)
		finish(log.guest_back_ignored and log.host_back and log.back1 and log.one_of_three and log.vote_starts
			and not events.has("back") and pg.post_practice and pg.how == "vote" and log.after >= 4.5 and log.after <= 6.0
			and pg.cur_map() == log.level and game.mode.team_plan == log.plan and Net.rounds_played == 0
			and not log.get("results", false))
	if game._state == "results":
		log["results"] = true


## Back on the screen after practice: nobody ready (people), the clock at 90, the same level and teams.
func _back_ok() -> bool:
	return pg.ready_people() == 0 and pg.t > pg.CLOCK - 1.0 and pg.cur_map() == log.level \
		and game.mode.team_plan == log.plan and not game.mode.practicing and pg.go_t < 0.0


# ------------------------------------------------------------------ joiners, spectators
func _join_lab() -> void:
	if phase == 0 and _on_screen():
		_stand_ins(1)
		Net.spectators[960] = {"name": "Watcher"}
		_next()
	elif phase == 1 and _since(0.5):
		log["n"] = pg.hud().n
		log["spectator_not_counted"] = not (pg.hud().people as Array).has(960)
		pg.ask(960, "ready")   # (not a player: ignored)
		log["spectator_ready"] = pg.ready.has(960)
		pg.ask(1, "practice")
		_next()
	elif phase == 2 and pg.practicing and game._state == "play" and _since(1.0):
		_stand_ins(1, 1)   # joins during practice (a stand-in has no network peer: just the body a join makes)
		game.spawn_player(902)
		log["joined_practice"] = game.players_by_peer.has(902)
		pg.ask(1, "back")
		_next()
	elif phase == 3 and _on_screen() and pg.post_practice:
		log["back_with_us"] = pg.humans().has(902) and game.players_by_peer.has(902)
		for pid in [1, 901, 902]:
			pg.ask(pid, "ready")
		_next()
	elif phase == 4 and _since(0.2):
		log["countdown"] = pg.go_t > 0.0
		_stand_ins(1, 2)   # joins during MATCH IN: it goes on
		_next()
	elif phase == 5 and _since(0.3):
		log["countdown_kept"] = pg.go_t > 0.0 and pg.go_why == "ready"
		_next()
	elif phase == 6 and game._state == "play" and not pg.practicing:
		Net.spectators.erase(960)
		finish(log.n == 2 and log.spectator_not_counted and not log.spectator_ready and log.joined_practice and log.back_with_us
			and log.countdown and log.countdown_kept and pg.how == "ready")


# ------------------------------------------------------------------ the host is away
func _afk_lab() -> void:
	if phase == 0 and _on_screen():
		_stand_ins(1)
		_next()
	elif phase == 1 and _since(0.5):
		pg.ask(901, "take_over")   # no offer yet: nothing
		log["early_take"] = pg.acting_host
		pg.ask(901, "set:bots:off")
		log["guest_refused"] = str(pg.store.values.bots) == "yard"
		log["suggest"] = pg.hud().get("sug", []).size() == 1 and str(pg.hud().sug[0].row) == "bots"
		log["no_offer_yet"] = not pg.take.has(901)
		pg.ask(901, "suggest:bots:on")   # (10 s cooldown: dropped)
		log["cooldown"] = str(pg.hud().sug[0].value) == "off"
		pg.host_idle = pg.AFK + 1.0   # (the host has been away 46 s)
		pg.ask(901, "set:bots:off")
		log["offer"] = pg.take.has(901) and (pg.hud().take as Array).has(901)
		pg.ask(901, "take_over")
		log["acting"] = pg.acting_host == 901 and pg.hud().acting == 901 and pg.editor(901)
		pg.ask(901, "set:bots:off")
		log["acting_set"] = str(pg.store.values.bots) == "off"
		pg.t = 10.0
		pg.ask(901, "set:bots:on")   # the acting host's change: no 30 s top-up
		log["acting_no_topup"] = str(pg.store.values.bots) == "on" and pg.t < 11.0
		pg.ask(901, "set:bots:off")
		pg.ask(901, "reset")   # RESET (forgets the remembered settings): the host only
		log["acting_no_reset"] = str(pg.store.values.bots) == "off"
		pg.t = pg.CLOCK
		pg.ask(1, "ready")   # the host touches anything: takes it back
		log["host_back"] = pg.acting_host == 0 and not pg.editor(901)
		pg.ask(901, "set:bots:on")
		log["refused_again"] = str(pg.store.values.bots) == "off"
		_next()
	elif phase == 2 and _since(0.2):
		pg.host_idle = pg.AFK + 1.0   # (idle a long time, but READY: here)
		_next()
	elif phase == 3 and _since(0.2):
		log["ready_host_here"] = pg.host_idle < 1.0
		pg.ask(901, "set:bots:on")
		log["no_offer_ready_host"] = not pg.take.has(901)
		finish(log.early_take == 0 and log.guest_refused and log.suggest and log.no_offer_yet and log.cooldown and log.offer
			and log.acting and log.acting_set and log.acting_no_topup and log.acting_no_reset and log.host_back
			and log.refused_again and log.ready_host_here and log.no_offer_ready_host and events.has("acting"))


# ------------------------------------------------------------------ a pad only (the host's own screen)
func _pad_ev(btn: int, down: bool) -> void:
	var e := InputEventJoypadButton.new()
	e.device = 0
	e.button_index = btn
	e.pressed = down
	Input.parse_input_event(e)


func _key_ev(code: int, down: bool) -> void:
	var e := InputEventKey.new()
	e.keycode = code
	e.physical_keycode = code
	e.pressed = down
	Input.parse_input_event(e)


func _focus() -> String:
	var f = game.get_viewport().gui_get_focus_owner()
	return str(f.name) if f != null else ""


var _taps: Array = []   # [[time, button]]


func _pad_lab() -> void:
	var ph = game.hud.prematch_hud
	if phase == 0 and _on_screen() and game.hud.prematch_hud.screen.visible:
		_stand_ins(1)
		preload("res://scripts/controls.gd").using_pad = true
		_next()
	elif phase == 1 and _since(0.5):
		_tap(JOY_BUTTON_RIGHT_SHOULDER)
		_next()
	elif phase == 2 and _since(0.3):
		log["rb"] = ph._rtab
		_tap(JOY_BUTTON_DPAD_DOWN)   # nothing focused: READY first
		_next()
	elif phase == 3 and _since(0.3):
		log["first_focus"] = _focus()
		_next()
	elif phase == 4:   # walk the focus up to the BOTS row (at most 12 steps)
		if _focus() == "Row_bots":
			log["row_reached"] = true
			_tap(JOY_BUTTON_DPAD_RIGHT)
			_next()
		elif _since(0.25):
			_mark = clock
			log["steps"] = int(log.get("steps", 0)) + 1
			_tap(JOY_BUTTON_DPAD_UP if int(log.steps) <= 8 else JOY_BUTTON_DPAD_LEFT)
			if int(log.steps) > 14:
				log["focus_at"] = _focus()
				finish(false)
	elif phase == 5 and _since(0.4):
		log["stepped"] = str(pg.store.values.bots)
		_tap(JOY_BUTTON_LEFT_SHOULDER)
		_next()
	elif phase == 6 and _since(0.3):
		log["lb"] = ph._rtab
		_tap(JOY_BUTTON_Y)   # {vote}: READY
		_next()
	elif phase == 7 and _since(0.4):
		log["y_ready"] = pg.ready.has(1)
		ph._b_ready.grab_focus()
		_key_ev(KEY_ENTER, true)
		_next()
	elif phase == 8 and _since(0.2):
		_key_ev(KEY_ENTER, false)
		log["enter_kept"] = pg.ready.has(1)
		_tap(JOY_BUTTON_A)   # A on the focused READY: un-ready
		_next()
	elif phase == 9 and _since(0.4):
		log["a_unready"] = not pg.ready.has(1)
		preload("res://scripts/controls.gd").using_pad = false
		finish(log.rb == "settings" and log.first_focus == "Ready" and log.get("row_reached", false) and log.stepped == "on"
			and log.lb == "controls" and log.y_ready and log.enter_kept and log.a_unready)
	for tp in _taps.duplicate():
		if clock >= tp[0]:
			_pad_ev(tp[1], false)
			_taps.erase(tp)


func _tap(btn: int) -> void:
	_pad_ev(btn, true)
	_taps.append([clock + 0.08, btn])


# ------------------------------------------------------------------ repeats, HOLD, AWAY, the countdown restart
## Play the game once for real (the host's START), then load it again as the yard's vote would.
func _first_play() -> bool:
	if phase == 0 and _on_screen():
		_stand_ins(1)
		pg.ask(1, "start")
		_next()
	elif phase == 1 and game._state == "play" and not pg.practicing:
		log["first_auto"] = pg.how != "auto"
		game.request_mode(game.mode_id)
		_next()
	elif phase == 2 and _on_screen() and _since(0.3):
		return true
	return false


func _repeat_lab() -> void:
	if phase <= 2:
		if _first_play():
			log["auto"] = pg.auto and pg.go_why == "auto" and pg.go_t > pg.REPEAT - 1.0 and pg.hud().auto
			_next()
	elif phase == 3 and game._state == "play" and not pg.practicing:
		log["after"] = snappedf(clock - _mark, 0.1)
		log["away"] = pg.away.keys()   # (a repeat's start: everyone is here, nobody AWAY)
		log["host_ready_none"] = pg.how == "auto"
		game.request_mode(game.mode_id)   # a third play, same settings: a repeat again
		_next()
	elif phase == 4 and _on_screen() and _since(0.3):
		log["auto_3"] = pg.auto and pg.go_why == "auto" and pg.go_t > pg.COUNTDOWN + 1.0
		pg.ask(1, "ready")
		log["one_ready_waits"] = pg.go_why == "auto"
		pg.ask(901, "ready")   # everyone READY on a repeat: MATCH IN 5 now
		log["all_ready_5"] = pg.go_why == "ready" and pg.go_t <= pg.COUNTDOWN
		_next()
	elif phase == 5 and game._state == "play" and not pg.practicing:
		log["after_ready"] = snappedf(clock - _mark, 0.1)
		game.request_mode(game.mode_id)   # a fourth play, same settings: a repeat again
		_next()
	elif phase == 6 and _on_screen() and _since(0.3):
		log["auto_again"] = pg.auto
		pg.ask(1, "set:bots:off")   # a changed setting: the normal READY flow (nobody ready: no countdown)
		log["changed_no_auto"] = not pg.auto and pg.go_t < 0.0 and log.auto_again
		finish(log.first_auto and log.auto and log.after >= 9.0 and log.after <= 11.5 and log.away.is_empty()
			and log.host_ready_none and log.auto_3 and log.one_ready_waits and log.all_ready_5 and log.after_ready <= 5.6
			and log.changed_no_auto)


func _hold_lab() -> void:
	if phase <= 2:
		if _first_play():
			log["auto"] = pg.auto and pg.go_why == "auto"
			pg.ask(901, "hold")
			log["held"] = pg.go_t < 0.0 and not pg.auto and pg.t >= pg.CLOCK - 0.5
			_next()
	elif phase == 3 and _since(2.0):
		log["still_waiting"] = game._state == "intro" and pg.go_t < 0.0
		pg.ask(1, "ready")
		pg.ask(901, "ready")
		_next()
	elif phase == 4 and game._state == "play" and not pg.practicing:
		finish(log.auto and log.held and log.still_waiting and pg.how == "ready" and pg.away.is_empty() and events.has("hold"))


func _away_lab() -> void:
	if phase == 0 and _on_screen():
		_stand_ins(3)
		_next()
	elif phase == 1 and _since(0.5):
		pg.ask(1, "ready")
		pg.ask(901, "ready")
		log["plan_before"] = game.mode.team_plan.duplicate()
		pg.t = 0.2   # the soft clock runs out: the 2 who aren't READY are AWAY
		_next()
	elif phase == 2 and game._state == "play" and not pg.practicing and log.has("split") and clock - float(log._in_t) > 0.3:
		log["back"] = not pg.away.has(902) and pg.away.has(903) and not game.mode.is_away(902) and game.mode.is_away(903)
		finish(log.away.size() == 2 and log.away.has(902) and log.away.has(903) and log.split and log.even
			and pg.how == "time" and log.back and events.has("away_back"))
	elif phase == 2 and game._state == "play" and not pg.practicing and not log.has("split"):
		var plan: Dictionary = game.mode.team_plan
		var n := [0, 0]
		for pid in plan:
			n[clampi(int(plan[pid]), 0, 1)] += 1
		log["away"] = pg.away.keys()
		log["split"] = plan.has(1) and plan.has(901) and int(plan[1]) != int(plan[901])
		log["even"] = n == [2, 2]
		log["reloaded"] = pg.switched_from != "" or events.count("go") >= 1
		game.inputs[902] = {"m": Vector2(1, 0), "b": 0}   # Stand1's first input: back
		log["_in_t"] = clock


func _restart_lab() -> void:
	if phase == 0 and _on_screen():
		_stand_ins(1)
		_next()
	elif phase == 1 and _since(0.5):
		pg.ask(1, "ready")
		pg.ask(901, "ready")
		_next()
	elif phase == 2 and pg.go_t > 0.0 and _since(1.0):
		log["was"] = [pg.go_why, snappedf(pg.go_t, 1.0)]
		pg.ask(1, "set:bots:off")
		log["kept_ready"] = pg.ready_people() == 2
		log["restarted"] = pg.go_why == "ready" and pg.go_t > pg.RESTART - 0.5
		log["flash"] = pg.hud().set.flash.has("bots")
		_next()
	elif phase == 3 and game._state == "play" and not pg.practicing:
		log["after"] = snappedf(clock - _mark, 0.1)
		finish(log.was[0] == "ready" and log.kept_ready and log.restarted and log.flash and pg.how == "ready"
			and log.after >= 9.0 and log.after <= 11.5 and events.has("cd_restart"))


## The soft clock runs during a countdown; no hard-cap dodging by toggling READY (one player can't hold the screen).
func _cap_lab() -> void:
	if phase == 0 and _on_screen():
		_stand_ins(1)
		_next()
	elif phase == 1 and _since(0.5):
		pg.ask(1, "ready")
		pg.ask(901, "ready")   # everyone: MATCH IN 5
		log["t0"] = pg.t
		_next()
	elif phase == 2 and _since(1.0):
		log["clock_runs"] = pg.go_why == "ready" and pg.t < float(log.t0) - 0.8
		pg.t = 0.3
		_next()
	elif phase == 3 and _since(0.5):
		log["ran_out_in_cd"] = pg.t <= 0.0 and pg.go_why == "ready"
		pg.ask(901, "ready")   # un-ready: the ready countdown stops; the clock already ran out: its MATCH IN 5
		_next()
	elif phase == 4 and _since(0.2):
		log["time_took"] = pg.go_why == "time" and pg.go_t > 0.0
		pg.ask(901, "ready")
		pg.ask(901, "ready")   # toggling can't stop the clock's countdown
		log["toggle_kept"] = pg.go_why == "time" and pg.go_t > 0.0
		_next()
	elif phase == 5 and game._state == "play" and not pg.practicing:
		log["how1"] = pg.how
		pg.played.erase(game.mode_id)   # (not a repeat: the normal screen)
		game.request_mode(game.mode_id)
		_next()
	elif phase == 6 and _on_screen() and _since(0.3):
		pg.open_t = pg.HARD_CAP - 0.3   # (the screen has been up nearly 3 minutes)
		pg.t = 50.0
		_next()
	elif phase == 7 and _since(0.6):
		log["cap"] = pg.go_why == "time" and pg.go_t > 0.0 and pg.t > 40.0
		var was: float = pg.go_t
		pg.ask(1, "set:bots:off")   # a host change past the cap: the countdown goes on (no restart at 10)
		log["cap_kept"] = pg.go_why == "time" and pg.go_t <= was + 0.01
		pg.ask(901, "practice")   # no new practice vote past the cap
		log["no_vote"] = pg.pv_t < 0.0
		_next()
	elif phase == 8 and game._state == "play" and not pg.practicing:
		finish(log.clock_runs and log.ran_out_in_cd and log.time_took and log.toggle_kept and log.how1 == "time"
			and log.cap and log.cap_kept and log.no_vote and pg.how == "time")


## A practice vote running when a countdown starts is settled on the votes cast; Back to the yard from practice
## puts the 1 vs All IT turns back.
func _pv_settle_lab() -> void:
	if phase == 0 and _on_screen():
		_stand_ins(3)
		_next()
	elif phase == 1 and _since(0.5):
		pg.ask(901, "practice")
		pg.ask(902, "practice_yes")   # 2 yes of 4, 2 not voted: still open
		log["vote_open"] = pg.pv_t > 0.0 and pg.prac_in_t < 0.0
		pg.t = 0.2   # the clock runs out with the vote open
		_next()
	elif phase == 2 and _since(0.5):
		log["settled"] = pg.pv_last == "passed" and (pg.prac_in_t > 0.0 or pg.practicing) and pg.go_t < 0.0
		_next()
	elif phase == 3 and pg.practicing and game._state == "play" and _since(0.5):
		pg.RoundMode.it_turns[4242] = 3   # (an IT turn counted during practice)
		pg.abort_practice()
		log["it_restored"] = not pg.RoundMode.it_turns.has(4242)
		finish(log.vote_open and log.settled and log.it_restored)


# ------------------------------------------------------------------ screenshots
func _shot_lab() -> void:
	var args := OS.get_cmdline_user_args()
	if game._state == "intro":
		pg.t = maxf(pg.t, 72.0)
		pg.open_t = 0.0
		pg.host_idle = 0.0
	if phase == 0 and _on_screen() and args.has("--shot-repeat") and not pg.auto:
		pg.played[game.mode_id] = pg._sig()   # (as if it was played already: the repeat screen)
		game.request_mode(game.mode_id)
		return
	if pg.auto and pg.go_why == "auto":
		pg.go_t = maxf(pg.go_t, 7.2)
	if phase == 0 and _on_screen():
		var nm := ["Ann", "Bob", "Cat"]
		for k in 3:
			Net.players[901 + k] = {"name": nm[k], "color": Color.from_hsv(0.1 + k * 0.3, 0.6, 0.9), "seq": 100 + k,
				"look": "", "outfit": {}}
		Net.players[950] = {"name": "Bot Gus", "color": Color.GRAY, "seq": 150, "bot": true}
		pg.ask(902, "ready_on")
		if args.has("--shot-set"):
			pg.ask(1, "set:bots:off")
		if args.has("--shot-sug"):
			pg.ask(901, "suggest:bots:off")
		if args.has("--shot-vote"):
			pg.ask(901, "practice")
			pg.ask(903, "practice_yes")
		_next()
	elif phase == 1 and _since(1.0) and game.hud != null and game.hud.prematch_hud.screen.visible:   # (after the screen opened)
		for a in args:
			if str(a).begins_with("--shot-tab=") and game.hud != null:
				game.hud.prematch_hud._set_tab(str(a).substr(11))
		if args.has("--shot-map") and game.hud != null:
			game.hud.prematch_hud._set_left("map")
		if args.has("--shot-more") and game.hud != null:
			game.hud.prematch_hud._toggle_more()
		if args.has("--shot-records"):   # (screenshots only: a made-up summary in the store's shape, to show the layout)
			Net._c_records(game.mode_id, {"mode": game.mode_id, "level": "",
				"personal": [{"id": "best", "label": "Highest floor", "value": "FLOOR 6", "note": "", "rank": 2},
					{"id": "wins", "label": "Wins", "value": "4", "note": "", "rank": 3}],
				"server": [{"id": "best", "label": "Highest floor", "rows": [{"rank": 1, "name": "Ann", "value": "THE ROOF", "note": "", "you": false},
					{"rank": 2, "name": "Smucko", "value": "FLOOR 6", "note": "", "you": true}, {"rank": 3, "name": "Bob", "value": "FLOOR 5", "note": "", "you": false}]}],
				"last_mvp": {"label": "MVP", "name": "Cat", "value": "FLOOR 7", "when": 0, "ago": "2 h ago"}})
		_next()
	if pg.pv_t > 0.0:
		pg.pv_t = maxf(pg.pv_t, 11.0)
	for sg in pg.suggest:
		sg.t = 9.0


# ------------------------------------------------------------------ a real client
## (Headless labs run faster than real time and the client takes seconds to start: wall-clock waits; the
## screen's clock and the practice cap are held while the lab waits for the client.)
func _net_lab() -> void:
	var wall := Time.get_ticks_msec() / 1000.0
	if game._state == "intro":
		pg.t = maxf(pg.t, 50.0)
		pg.open_t = 0.0
	if pg.practicing:
		pg.practice_t = maxf(pg.practice_t, 200.0)
	if phase == 0 and _on_screen():
		_w0 = wall
		_spawn("Joe")
		_next()
	elif phase == 1 and _pid("Joe") != 0 and wall > _w0 + 2.0:
		log["joe_bot"] = Net.is_bot(_pid("Joe"))
		pg.ask(1, "set:bots:off")   # the client must see this
		_next()
	elif phase == 2 and pg.pv_t > 0.0:   # Joe readied (V), then asked for practice (the screen's button)
		log["joe_ready"] = pg.ready.has(_pid("Joe"))
		log["joe_called"] = pg.pv_by == _pid("Joe")
		pg.ask(1, "practice_yes")   # 2 yes of 2: practice
		_next()
	elif phase == 3 and pg.practicing and pg.ep_t > 0.0:   # Joe pressed V in practice: the start-the-match vote
		log["joe_ep"] = pg.ep_yes.has(_pid("Joe"))
		pg.ask(1, "practice_end")
		_next()
	elif phase == 4 and game._state == "play" and not pg.practicing and pg.post_practice:
		log["_w6"] = wall
		_next()
	elif phase == 5 and wall > float(log._w6) + 1.5:
		var txt := _read("Joe")
		log["client_saw_bots"] = txt.contains("PMN_SET off")
		log["client_practice"] = txt.contains("PMN_PRACTICE")
		log["client_errors"] = txt.count("SCRIPT ERROR")
		_kill()
		finish(not log.joe_bot and log.joe_ready and log.joe_called and log.joe_ep and log.client_saw_bots
			and log.client_practice and log.client_errors == 0 and pg.how == "vote")
	if phase >= 1 and phase < 5 and wall > _w0 + 150.0:
		log["stuck_phase"] = phase
		log["client_tail"] = _read("Joe").right(700)
		_kill()
		finish(false)


static var _c := 0
static var _c_t := 0.0


## Client side (--lab=prematch_net_client, scripts/ui/prematch_hud.gd _process): on the screen, once BOTS shows
## OFF, press V (READY) and then VOTE PRACTICE; in practice press V (a real key event: the start-the-match vote).
static func client_tick(h, dt: float) -> void:
	_c_t += dt
	var on: bool = h.screen.visible
	var pm: Dictionary = h._h
	var bots := str(pm.get("set", {}).get("v", {}).get("bots", ""))
	if _c == 0 and on and bots == "off" and _c_t > 0.5:
		_c = 1
		_c_t = 0.0
		print("PMN_SET off")
		_v(true)
	elif _c == 1 and _c_t > 0.3:
		_c = 2
		_c_t = 0.0
		_v(false)
	elif _c == 2 and _c_t > 0.5:
		_c = 3
		_c_t = 0.0
		h._b_practice.pressed.emit()
	elif _c == 3 and not on and h._prow.get_parent().visible and _c_t > 1.0:
		_c = 4
		_c_t = 0.0
		print("PMN_PRACTICE")
		_v(true)
	elif _c == 4 and _c_t > 0.3:
		_c = 5
		_v(false)


static func _v(down: bool) -> void:
	var e := InputEventKey.new()
	e.physical_keycode = KEY_V
	e.keycode = KEY_V
	e.pressed = down
	Input.parse_input_event(e)


func _spawn(nm: String) -> void:
	var path := ProjectSettings.globalize_path("user://lab_prematch%s_%s.log" % [Net.Wallet.lab_tag(), nm])
	DirAccess.remove_absolute(path)
	_logs[nm] = path
	var args := PackedStringArray(["--headless", "--fixed-fps", "60", "--log-file", path])
	if OS.has_feature("editor"):
		args.append_array(["--path", ProjectSettings.globalize_path("res://")])
	args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=" + nm, "--lab=prematch_net_client", "--mute"])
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


func finish(ok: bool) -> void:
	if phase == 99:
		return
	phase = 99
	_kill()
	for k in log.keys():
		if str(k).begins_with("_"):
			log.erase(k)
	log["ok"] = ok
	log["events"] = events
	print("LAB %s %s %s" % [Net.lab, "PASS" if ok else "FAIL", JSON.stringify(log)])
	game.get_tree().quit()
