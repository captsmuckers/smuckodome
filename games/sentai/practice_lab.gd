extends RefCounted
## SENTAI: practice, then the pre-match screen again, then the real match, with real --join clients (lab.sh
## prematch_sentai_*; scripts/prematch.gd lab_tick hands these labs here). Owner playtest 2026-12-06 on the dedicated server: "We tried to play and the
## game ended immediately. Practice works." The round machine picked the kaiju in server_start, before game.gd
## spawned the people's bodies: with BOTS OFF there was nobody to pick (no kaiju = the squad wins at once), with
## BOTS ON it was always a filler bot. Practice "worked" because its restart picked again with everyone there.
##
##   prematch_sentai_2      2 people (the host + 1 client), BOTS ON;  the host's Back to the pre-match, then START
##   prematch_sentai_4      4 people (the host + 3 clients), BOTS ON;  everyone votes: MATCH IN 5, the match
##   prematch_sentai_2_off  2 people, BOTS OFF; everyone votes: MATCH IN 5, the match
##   prematch_sentai_4_off  4 people, BOTS OFF; the host's Back to the pre-match, then START
## Each: the yard, the clients join (real ENet peers, not --bot), the yard loads SENTAI (as a vote would), the
## host calls practice; practice must run (a kaiju, heroes, no restart loop); then the real match must
## have a kaiju (a person when BOTS are off), every person in a role, last 30 s, and end on a real win condition
## (the city falls: _check_end), then the results.

const Bots = preload("res://scripts/bots.gd")

var pg    # scripts/prematch.gd
var game
var clock := 0.0
var wall0 := 0
var step := 0
var log := {}
var _kids: Array = []
var _pace_us := 0
var _pace_n := 0
var _t := 0.0
var people := 2
var bots_on := true
var by_host := true


func _init(p) -> void:
	pg = p
	game = p.game
	people = 4 if Net.lab.begins_with("prematch_sentai_4") else 2
	bots_on = not Net.lab.ends_with("_off")
	by_host = Net.lab in ["prematch_sentai_2", "prematch_sentai_4_off"]
	wall0 = Time.get_ticks_msec()
	log["people"] = people
	log["bots"] = "on" if bots_on else "off"
	log["practice_ends_by"] = "host" if by_host else "ready"


func tick(dt: float) -> void:
	if step == 99:
		return
	_pace()
	clock += dt
	_t += dt
	var m = game.mode
	match step:
		0:   # the yard: the clients join
			Bots.set_on(bots_on)
			for k in people - 1:
				_spawn("Human%d" % (k + 1))
			step = 1
			_t = 0.0
		1:
			if Net.players.size() >= people and _bodies_in() and _t > 1.0:
				game.request_mode("sentai")   # (what the yard's vote does)
				step = 2
				_t = 0.0
		2:   # the pre-match screen: the host calls practice (everyone goes in)
			if game.mode_id == "sentai" and game._state == "intro" and _t > 1.0:
				pg.ask(1, "practice")
				step = 3
				_t = 0.0
		3:   # practice runs
			if pg.practicing and game._state == "play":
				if _t > 12.0:
					log["practice_kaiju"] = m.K.size()
					log["practice_heroes"] = m.HR.size()
					log["practice_restarts"] = pg.restarts
					log["practice_phase"] = m.phase
					if by_host:
						pg.ask(1, "back")   # the pause menu's Back to settings
						step = 35
					else:
						for pid in Net.players:
							pg.ask(pid, "practice_end")   # V / Y, everyone: MATCH IN 5, then the match
						step = 4
					_t = 0.0
			elif _t > 20.0:
				_fail("practice never started")
		35:   # BACK IN 3..1, the screen again: start
			if game._state == "intro" and not pg.practicing and pg.post_practice and _t > 0.5:
				if by_host:
					pg.ask(1, "start")
				else:
					for pid in Net.players:
						pg.ask(pid, "ready")   # V / Y, everyone
				step = 4
				_t = 0.0
			elif _t > 20.0:
				_fail("never back on the screen")
		4:   # MATCH IN 5..1, then the same city again for real
			if pg.post_practice and not pg.practicing and game.mode_id == "sentai" and game._state == "play" and m.phase == "play":
				log["real_kaiju"] = m.K.size()
				log["real_heroes"] = m.HR.size()
				var people_in := 0
				var kaiju_person := false
				for pid in Net.players:
					if m.K.has(pid) or m.HR.has(pid):
						people_in += 1
					if m.K.has(pid):
						kaiju_person = true
				log["people_in_roles"] = people_in
				log["kaiju_is_person"] = kaiju_person
				log["kaiju_hp"] = roundi(float(m.K[m.K.keys()[0]].hp)) if not m.K.is_empty() else 0
				step = 5
				_t = 0.0
			elif game._state == "results":
				_fail("results before the real match played")
			elif _t > 30.0:
				_fail("the real match never started")
		5:   # it must last
			if game._state != "play" or m.phase != "play" or m._ending > 0.0:
				log["ended_early_at"] = snappedf(m._now, 0.1)
				_fail("the real match ended after %.1f s" % m._now)
			elif m._now > 30.0:
				log["lasted"] = snappedf(m._now, 0.1)
				for i in m.city.size():   # the city falls: the kaiju's win condition (_check_end) ends it
					if m.city[i].up and m._flat / m.city_total < m.CITY_TARGET + 0.01:
						m._flatten(i, 0)
				step = 6
				_t = 0.0
		6:
			if game._state == "results":
				log["winner_kaiju"] = not m._last_winners.is_empty() and m.is_it(m._last_winners[0])
				log["ended_at"] = snappedf(m._now, 0.1)
				var ok: bool = int(log.practice_kaiju) >= 1 and int(log.practice_heroes) >= 1 and int(log.practice_restarts) == 0 \
					and int(log.real_kaiju) == 1 and int(log.real_heroes) >= 1 and int(log.people_in_roles) == people \
					and (bots_on or bool(log.kaiju_is_person)) and (not bots_on or int(log.real_kaiju) + int(log.real_heroes) == m.FILL_TO) \
					and bool(log.winner_kaiju) and float(log.ended_at) >= 30.0
				_finish(ok)
			elif _t > 15.0:
				_fail("the city fell but the match didn't end")
	if Time.get_ticks_msec() - wall0 > 170000 and step != 99:
		_fail("timeout at step %d" % step)


## (prematch.gd's lab hooks: "go", "countdown", "over", "restart"...)
func event(what: String) -> void:
	var ev: Array = log.get("events", [])
	ev.append(what)
	log["events"] = ev


## Every person has a body (the yard).
func _bodies_in() -> bool:
	for pid in Net.players:
		if not game.players_by_peer.has(pid):
			return false
	return true


## --fixed-fps runs frames flat out: hold each to its 60 Hz slot so the --join clients see a real-time game.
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


## A real client: an ENet peer that isn't a --bot (it counts as a person for the vote, READY and roles).
func _spawn(nm: String) -> void:
	var args := PackedStringArray(["--headless", "--fixed-fps", "60"])
	if OS.has_feature("editor"):
		args.append_array(["--path", ProjectSettings.globalize_path("res://")])
	args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=" + nm, "--mute"])
	var pid := OS.create_process(OS.get_executable_path(), args)
	if pid > 0:
		_kids.append(pid)


func _fail(why: String) -> void:
	log["FAIL"] = why
	_finish(false)


func _finish(ok: bool) -> void:
	if step == 99:
		return
	step = 99
	for k in _kids:
		OS.kill(k)
	_kids.clear()
	print("LAB %s %s %s" % [Net.lab, "PASS" if ok else "FAIL", JSON.stringify(log)])
	game.get_tree().quit()
