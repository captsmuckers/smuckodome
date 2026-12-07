extends RefCounted
## Labs for the pre-game MAP VOTE (scripts/map_vote.gd), run in Backyard Paintball (lab.sh: prematch_map_*).
## The lab loads the rotation's first pick for 1 player (THE BACKYARD); stand-ins 901-903
## join the roster after the load (cards are greyed for 4 players: PINECONE PARK and the MALL don't suit).
##   prematch_map_keys: the host's vote moves with real input events on the SETTINGS tab's MAP row: the Right
##     arrow (keyboard), then the D-pad right and left (pad); stand-ins vote by request, an unfit map (PARK) is
##     refused; the most votes win; the host's start reloads on that map (same teams) and the match starts.
##   prematch_map_host: three stand-ins vote one map, the host another and LOCKS it with the row's LOCK button,
##     unlocks (lock:map), locks again; a practice vote passes: the practice warm-up runs on the host's map, then
##     (back to the screen, host start) the real match is on the same map.
##   prematch_map_random: everyone votes RANDOM: it only ever rolls maps that suit, more than one of them, and the
##     roll is what loads.
##   prematch_map_default: the host's DEFAULT map (a guest's request is ignored; an unfit default is ignored); a
##     reload loads the default; no votes keeps it.
##   prematch_map_6v6: 12 in the roster: the small map is greyed, the big ones open; the vote picks the MALL;
##     12 bodies on the MALL after the switch.
##   prematch_map_kart (in kart): Cul-de-sac Cup's cups are cards; votes, RANDOM rolls, the host's lock wins.
##   prematch_map_nopreview: no fly-over, so no preview reloads: SITE leads, a tie flips the lead, SITE leads
##     again for seconds and nothing reloads during the screen (ready-ups and votes stay); the host's start then
##     loads SITE once (same teams).
##   prematch_map_shot: not a test: votes for a screenshot of the cards (--screenshot, not in lab.sh).
##   prematch_map_net: a real --join client votes with two Right presses on its MAP row over ENet, the host
##     starts; the client builds the winner; a client joining AFTER the switch builds the winner too.

var pg   # scripts/prematch.gd
var game
var clock := 0.0
var phase := 0
var log := {}
var _kids: Array = []
var _logs := {}


func _init(p) -> void:
	pg = p
	game = p.game


func _at(when: float, f: Callable) -> void:
	var dt := 1.0 / float(Engine.physics_ticks_per_second)
	if clock - dt < when and clock >= when:
		f.call()


func _stand_ins(n: int) -> void:
	for k in n:
		Net.players[901 + k] = {"name": "Stand%d" % k, "color": Color.GRAY, "seq": 100 + k}


func _key(code: int, down: bool) -> void:
	var e := InputEventKey.new()
	e.physical_keycode = code
	e.keycode = code
	e.pressed = down
	Input.parse_input_event(e)


func _axis(v: float) -> void:
	var e := InputEventJoypadMotion.new()
	e.device = 0
	e.axis = JOY_AXIS_LEFT_X
	e.axis_value = v
	Input.parse_input_event(e)


func _btn(b: int, down: bool) -> void:
	var e := InputEventJoypadButton.new()
	e.device = 0
	e.button_index = b
	e.pressed = down
	Input.parse_input_event(e)


## The host's START with everyone READY (nobody AWAY: an AWAY re-plan would reload and re-team on its own).
func _start() -> void:
	for pid in pg.humans():
		pg.ask(pid, "ready_on")
	pg.ask(1, "start")


func my_vote(pid := 1) -> String:
	return str(pg.maps.votes.get(pid, ""))


func lead() -> String:
	return pg.maps.leader(pg.humans(), pg.cur_map())


func tick(dt: float) -> void:
	clock += dt
	if phase == 99:
		return
	if clock > 150.0 and Net.lab != "prematch_map_net":
		finish(false)
		return
	if phase == 0:
		phase = 1
		log["start_map"] = pg.cur_map()
		log["start_state"] = game._state
		match Net.lab:
			"prematch_map_6v6":
				_stand_ins(11)
			"prematch_map_net":
				pass
			_:
				_stand_ins(3)
	match Net.lab:
		"prematch_map_keys":
			_keys_lab()
		"prematch_map_host":
			_host_lab()
		"prematch_map_random":
			_random_lab()
		"prematch_map_default":
			_default_lab()
		"prematch_map_6v6":
			_six_lab()
		"prematch_map_net":
			_net_lab()
		"prematch_map_kart":
			_kart_lab()
		"prematch_map_nopreview":
			_preview_lab()
		"prematch_map_shot":   # (not a test: a screenshot run's votes, --screenshot)
			pg.t = 24.0
			pg.open_t = 0.0
			if clock < 0.1:
				var kart: bool = game.mode_id == "kart"   # (kart: the cup cards and the cup's preview)
				pg.ask(901, "map:" + ("cup_inferno" if kart else "site"))
				pg.ask(902, "map:" + ("cup_inferno" if kart else "site"))
				pg.ask(903, "map:random")
				pg.ask(1, "map:" + ("cup_thunder" if kart else "culdesac"))
				pg.ask(902, "ready")


func _keys_lab() -> void:
	_at(1.5, func():
		var h: Dictionary = pg.hud()
		log["hud_maps"] = h.has("maps")
		var cs: Array = h.get("maps", {}).get("c", [])
		log["cards"] = cs.size()
		log["unfit"] = cs.filter(func(c): return not c.ok).map(func(c): return c.id)
		var ph = game.hud.prematch_hud
		ph._set_tab("settings")
		ph._rows["map"].btn.grab_focus()
		_key(KEY_RIGHT, true))
	_at(1.7, func(): _key(KEY_RIGHT, false))
	_at(2.0, func():
		log["after_right"] = my_vote()
		_btn(JOY_BUTTON_DPAD_RIGHT, true))
	_at(2.2, func(): _btn(JOY_BUTTON_DPAD_RIGHT, false))
	_at(2.5, func():
		log["after_pad_r"] = my_vote()
		_btn(JOY_BUTTON_DPAD_LEFT, true))
	_at(2.7, func(): _btn(JOY_BUTTON_DPAD_LEFT, false))
	_at(3.0, func():
		log["after_pad_l"] = my_vote()
		pg.ask(901, "map:site")
		pg.ask(902, "map:site")
		pg.ask(903, "map:park")   # doesn't suit 4: refused
		log["unfit_vote"] = my_vote(903)
		pg.ask(903, "map_step:-1")   # backyard -> (wraps) RANDOM
		log["step_wrap"] = my_vote(903)
		pg.ask(901, "map_lock")   # not the host: nothing
		log["guest_lock"] = pg.maps.lock
		log["lead"] = lead()
		log["plan"] = game.mode.team_plan.duplicate()
		_start())


func _host_lab() -> void:
	_at(1.5, func():
		for pid in [901, 902, 903]:
			pg.ask(pid, "map:site")
		pg.ask(1, "map:culdesac")
		log["lead_votes"] = lead()
		var ph = game.hud.prematch_hud
		ph._set_tab("settings")
		ph._rows["map"].lock.pressed.emit())   # the host's LOCK button
	_at(2.0, func():
		log["locked"] = pg.maps.lock
		log["lead_locked"] = lead()
		pg.ask(1, "lock:map"))   # again: unlock
	_at(2.5, func():
		log["unlocked"] = pg.maps.lock
		log["lead_unlocked"] = lead()
		game.hud.prematch_hud._rows["map"].lock.pressed.emit())
	_at(3.0, func():
		log["relocked"] = pg.maps.lock
		pg.ask(901, "practice")
		pg.ask(902, "practice_yes")
		pg.ask(903, "practice_yes")
		log["practice_yes"] = pg.prac_in_t > 0.0)
	if phase == 2 and pg.practicing and clock > log.get("switch_t", 0.0) + 1.0:
		phase = 3
		log["practice_map"] = pg.cur_map()
		pg.ask(1, "back")   # back to the screen (BACK IN 3)
	elif phase == 3 and game._state == "intro" and pg.post_practice and not pg.practicing:
		phase = 4
		log["screen_map"] = pg.cur_map()
		_start()
	elif phase == 4 and game._state == "play" and not pg.practicing and pg.post_practice:
		phase = 5
		log["real_map"] = pg.cur_map()
		finish(log.lead_votes == "site" and log.locked == "culdesac" and log.lead_locked == "culdesac"
			and log.unlocked == "" and log.lead_unlocked == "site" and log.relocked == "culdesac" and log.practice_yes
			and log.get("switched_to", "") == "culdesac" and log.get("practice", false) and log.practice_map == "culdesac"
			and log.screen_map == "culdesac" and log.real_map == "culdesac")


func _random_lab() -> void:
	_at(1.5, func():
		pg.ask(1, "map:random")
		for pid in [901, 902, 903]:
			pg.ask(pid, "map_step:-1")
		log["lead"] = lead()
		var seen := {}
		for i in 300:
			seen[pg.maps.winner(pg.humans(), pg.cur_map())] = true
		log["rolls"] = seen.keys()
		_start())
	if phase == 2 and game._state == "play" and clock > 2.0:
		phase = 3
		var ok_ids: Array = pg.MapVote.choices_for("paintball", 4).filter(func(c): return c.ok).map(func(c): return c.id)
		var loaded: String = pg.cur_map()
		finish(log.lead == "random" and log.rolls.size() >= 2 and log.rolls.all(func(r): return ok_ids.has(r))
			and loaded == str(log.get("rolled", "")) and ok_ids.has(loaded))


func _default_lab() -> void:
	_at(1.5, func():
		pg.ask(901, "map_default:paintball:site")   # a guest: ignored
		log["guest_default"] = pg.MapVote.default_for("paintball")
		pg.ask(1, "map_default:paintball:park")     # doesn't suit 4: stored, but the load skips it
		game.replay_level = ""
		pg.before_load("paintball")
		log["unfit_default_level"] = game.replay_level
		game.replay_level = ""
		pg.ask(1, "map_default:paintball:site")
		log["default"] = pg.MapVote.default_for("paintball")
		phase = 2
		game.request_mode("paintball"))   # reload: the default loads
	if phase == 2 and game._state == "intro" and clock > 2.0:
		phase = 3
		log["reload_map"] = pg.cur_map()
		log["cards_cur"] = pg.hud().get("maps", {}).get("cur", "")
		_start()   # no votes: stays
	elif phase == 3 and game._state == "play":
		phase = 4
		log["play_map"] = pg.cur_map()
		pg.ask(1, "map_default:paintball:")
		finish(log.guest_default == "" and log.unfit_default_level == "" and log.default == "site"
			and log.reload_map == "site" and log.cards_cur == "site" and log.play_map == "site"
			and pg.MapVote.default_for("paintball") == "" and not log.has("switched_to"))


func _six_lab() -> void:
	_at(1.5, func():
		var cs: Array = pg.hud().get("maps", {}).get("c", [])
		log["unfit"] = cs.filter(func(c): return not c.ok).map(func(c): return c.id)
		log["fit"] = cs.filter(func(c): return c.ok).map(func(c): return c.id)
		for k in 7:
			pg.ask(901 + k, "map:mall")
		for k in 4:
			pg.ask(908 + k, "map:park")
		pg.ask(1, "map:culdesac")   # greyed: refused
		log["host_unfit"] = my_vote()
		log["lead"] = lead()
		_start())
	if phase == 2 and game._state == "play" and clock > 3.0:
		phase = 3
		var teams := [0, 0]
		for pid in game.players_by_peer:
			teams[game.mode.team_of(pid)] += 1
		log["bodies"] = game.players_by_peer.size()
		log["teams"] = teams
		finish(log.unfit == ["culdesac"] and log.fit.size() == 4 and log.host_unfit == "" and log.lead == "mall"
			and pg.cur_map() == "mall" and log.bodies == 12 and teams == [6, 6])


func _preview_lab() -> void:
	_at(1.5, func():
		pg.ask(901, "map:site")
		pg.ask(902, "map:site")
		pg.ask(902, "ready")
		log["plan"] = game.mode.team_plan.duplicate()
		log["lead1"] = lead())
	_at(2.5, func():
		pg.ask(903, "map:culdesac")
		pg.ask(1, "map:culdesac")
		log["lead2"] = lead())   # (2-2: the earlier card)
	_at(3.0, func():
		pg.ask(1, "map:site")
		log["lead3"] = lead())
	if phase == 1 and clock > 8.0 and game._state == "intro":
		phase = 2
		log["map_during"] = pg.cur_map()   # (no preview reload: still the loaded map)
		log["ready_kept"] = pg.ready.has(902)
		log["votes_kept"] = my_vote(901) == "site" and my_vote(1) == "site"
		log["same_plan"] = game.mode.team_plan == log.get("plan", {})
		_start()
	elif phase == 3 and game._state == "play":
		phase = 4
		finish(log.lead1 == "site" and log.lead2 == "culdesac" and log.lead3 == "site" and log.map_during == "backyard"
			and log.ready_kept and log.votes_kept and log.same_plan and log.get("switched_to", "") == "site"
			and log.get("went_map", "") == "site" and pg.cur_map() == "site" and game.mode.team_plan == log.plan)


## Cul-de-sac Cup: its tracks are the cards (names, pictures). Two stand-ins vote one other track; the third
## stand-in steps to RANDOM (it rolls only real tracks, more than one); the host votes the remaining track and
## LOCKS it (host override beats the 2 votes); that track is raced.
func _kart_lab() -> void:
	_at(1.5, func():
		var cs: Array = pg.hud().get("maps", {}).get("c", [])
		log["cards"] = cs.map(func(c): return c.id)
		log["names"] = cs.map(func(c): return c.name)
		log["pics"] = cs.all(func(c): return ResourceLoader.exists(str(c.pic)))
		var others: Array = cs.filter(func(c): return c.id != pg.cur_map()).map(func(c): return str(c.id))
		pg.ask(901, "map:" + others[0])
		pg.ask(902, "map:" + others[0])
		pg.ask(903, "map:random")
		log["lead_votes"] = lead()
		log["vote_lead_ok"] = lead() == others[0]
		var seen := {}
		for i in 200:
			seen[pg.maps.winner([903], pg.cur_map())] = true   # (903 alone: RANDOM wins and rolls)
		log["rolls"] = seen.keys()
		pg.ask(1, "map:" + others[1])
		pg.ask(1, "map_lock")
		log["target"] = others[1]
		log["locked"] = pg.maps.lock
		_start())
	if phase == 2 and game._state == "play" and clock > 2.0:
		phase = 3
		var ids: Array = preload("res://scripts/modes/kart_race.gd").CUPS.map(func(c): return c.id)   # (the cups are the cards)
		finish(log.cards == ids and not log.names.has("") and log.pics and log.vote_lead_ok
			and log.rolls.size() >= 2 and log.rolls.all(func(r): return ids.has(r))
			and log.locked == log.target and pg.cur_map() == log.target and log.get("switched_to", "") == log.target)


# ------------------------------------------------------------------ over the network
## (Headless labs run faster than real time, the clients take seconds to start: wall-clock waits, and the
## pre-game clock is held until the client has voted.)
func _net_lab() -> void:
	var wall := Time.get_ticks_msec() / 1000.0
	if phase == 1 and game._state == "intro":
		phase = 2
		log["_w0"] = wall
		_spawn("Early")
	if phase == 2:
		pg.t = 20.0   # (hold the screen)
		pg.open_t = 0.0
		var pid := _pid("Early")
		if pid != 0 and my_vote(pid) == "site":
			phase = 3
			log["client_vote"] = "site"
			log["switch_from"] = pg.cur_map()
			_start()
	if phase == 4 and game._state == "play":
		phase = 5
		_spawn("Late")
	if phase == 5 and _pid("Late") != 0 and _maps_in(_read("Late")).size() > 0:
		phase = 6
		log["_w6"] = wall
	if phase == 6 and wall > float(log._w6) + 2.0:
		phase = 7
		var early := _read("Early")
		var late := _read("Late")
		log["early_maps"] = _maps_in(early)
		log["late_maps"] = _maps_in(late)
		log["errors"] = (early + late).count("SCRIPT ERROR")
		_kill()
		finish(log.early_maps.size() >= 2 and log.early_maps[-1] == "site" and log.late_maps == ["site"]
			and log.errors == 0 and pg.cur_map() == "site")
	if phase >= 2 and phase < 7 and wall > float(log._w0) + 120.0:
		log["early_maps"] = _maps_in(_read("Early"))
		log["late_maps"] = _maps_in(_read("Late"))
		_kill()
		finish(false)


func _maps_in(text: String) -> Array:
	var out: Array = []
	for line in text.split("\n"):
		var i := line.find("Paintball map: ")
		if i >= 0:
			out.append(line.substr(i + 15).strip_edges())
	return out


func _spawn(nm: String) -> void:
	var path := ProjectSettings.globalize_path("user://lab_mapvote%s_%s.log" % [Net.Wallet.lab_tag(), nm])
	DirAccess.remove_absolute(path)
	_logs[nm] = path
	var args := PackedStringArray(["--headless", "--fixed-fps", "60", "--log-file", path])
	if OS.has_feature("editor"):
		args.append_array(["--path", ProjectSettings.globalize_path("res://")])
	args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=" + nm, "--lab=prematch_map_client"])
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


## Client side (--lab=prematch_map_client, scripts/ui/prematch_hud.gd _process): once the screen shows, the
## SETTINGS tab, focus on the MAP row and press Right twice.
static var _c_t := 0.0


static func client_tick(h, dt: float) -> void:
	if not h.screen.visible or not h._rows.has("map"):
		return
	var was := _c_t
	_c_t += dt
	if was == 0.0:
		h._set_tab("settings")
		h._rows["map"].btn.grab_focus()
	var steps := [[0.5, true], [0.7, false], [1.0, true], [1.2, false]]
	for st in steps:
		if was < st[0] and _c_t >= st[0]:
			var e := InputEventKey.new()
			e.physical_keycode = KEY_RIGHT
			e.keycode = KEY_RIGHT
			e.pressed = st[1]
			Input.parse_input_event(e)


# ------------------------------------------------------------------ prematch.gd hooks
## The pre-match screen just ended (prematch._go): either a switch is on the way or the match started.
func went() -> void:
	if phase == 99:
		return
	if pg.switching:
		log["switch_t"] = clock
		log["rolled"] = pg.maps.rolled
		return
	log["went_map"] = pg.cur_map()
	if pg.maps.rolled != "":
		log["rolled"] = pg.maps.rolled
	log["practice"] = log.get("practice", false) or pg.practicing
	if pg.switched_from != "":
		log["switched_to"] = pg.cur_map()
	match Net.lab:
		"prematch_map_keys":
			var same_plan: bool = game.mode.team_plan == log.get("plan", {})
			log["same_plan"] = same_plan
			finish(log.hud_maps and log.cards == 5 and log.unfit == ["park", "mall"] and log.after_right == "culdesac"
				and log.after_pad_r == "site" and log.after_pad_l == "culdesac" and log.unfit_vote == ""
				and log.step_wrap == "random" and log.guest_lock == "" and log.lead == "site"
				and log.get("switched_to", "") == "site" and pg.switched_from == "backyard" and same_plan
				and not pg.practicing and game._state == "play")
		"prematch_map_net":
			phase = 4
		"prematch_map_nopreview":
			if phase == 2 and not pg.switching:
				phase = 3
		_:
			if phase == 1:
				phase = 2


func finish(ok: bool) -> void:
	if phase == 99:
		return
	phase = 99
	_kill()
	log["ok"] = ok
	print("LAB %s %s %s" % [Net.lab, "PASS" if ok else "FAIL", JSON.stringify(log)])
	game.get_tree().quit()
