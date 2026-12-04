extends RefCounted
## The pre-game before every match (owner, 2026-12-03). Server side; game.gd owns one (game._pregame).
##
## Flow: a mode loads -> PRE-GAME (game._state "intro"): a 30 s clock while the camera flies over the level
## (scripts/flyover.gd via camera_rig.gd; the how-to-play card is on Tab). Everyone can READY UP ({jump});
## once everyone is ready the clock drops to 5 s. Players can vote for a PRACTICE round ({vote}); more than
## half of the people voting yes = practice. The host decides on top: {use} starts now, {vote} cycles their
## call on practice (the vote decides -> YES -> NO -> the vote decides). The lobby's host setting
## (vote menu: PRACTICE ON / OFF, saved in the host's settings.cfg) turns practice off completely.
##   practice: the match runs for mode.practice_time() s, or until mode.practice_done() / mode.is_over()
##   (round_mode: one round). It pays nothing and records nothing (no results, no ledger, no titles), then
##   the SAME level reloads (game.replay_level, mode.level_key()) with the same teams and a 15 s pre-game.
## Labs and --no-intro skip all of it (the round starts at once), except --lab=pregame_* (below).
## Bots (--bot clients) are always ready.
## MAP VOTE (modes with several maps, scripts/map_vote.gd): a row of map cards; the winner loads before the
## match (switching: the mode reloads on it, same teams, and the match or practice starts at once).
## FLY-OVER PREVIEW: when another map has led the vote for PREVIEW_HOLD s (a flicker doesn't count; RANDOM
## doesn't preview), the mode reloads on it mid-pre-game (preview: same teams; the clock, ready-ups, practice
## votes and map votes carry over), so the fly-over shows the map that's winning. Not in the last few seconds.

const Intros = preload("res://scripts/intros.gd")
const MapVote = preload("res://scripts/map_vote.gd")
const TIME := 30.0             # the pre-game clock
const ALL_READY := 5.0         # ...drops to this when everyone is ready
const AFTER_PRACTICE := 15.0   # the pre-game after a practice round (everyone has seen the level)
const CFG := "user://settings.cfg"

var game
var t := 0.0                   # seconds left
var ready := {}                # peer -> true
var votes := {}                # peer -> true: wants a practice round
var host_call := 0             # 1 = the host says practice, -1 = the host says no, 0 = the vote decides
var offer := false             # this pre-game offers a practice round
var allowed := true            # host setting: practice rounds at all
var practicing := false        # a practice round is running
var practice_t := 0.0          # its seconds left
var after_practice := false    # the next load is the real match after a practice round
var how := ""                  # how the last pre-game ended: "time", "ready", "host"
var post_practice := false     # this pre-game comes right after a practice round
var _prev := {}                # peer -> buttons last tick (presses, not holds)
var maps = MapVote.new()       # the map vote (only modes listed in map_vote.gd)
var switching := false         # the vote picked another map: the mode is reloading on it
var carry := -1                # ...and the practice call to start with (1 practice, 0 the match)
var switched_from := ""        # the map the vote replaced (labs)
const PREVIEW_HOLD := 2.0      # a map leads the vote this long -> the fly-over shows it (preview reload)
var preview := false           # reloading on the vote's leader mid-pre-game (begin() restores _kept)
var previews := 0              # preview reloads this pre-game (labs)
var _kept := {}
var _lead_id := ""
var _lead_t := 0.0


func _init(g) -> void:
	game = g
	var cfg := ConfigFile.new()
	cfg.load(CFG)
	allowed = bool(cfg.get_value("host", "practice", true))
	if OS.get_cmdline_user_args().has("--no-practice"):
		allowed = false
	if Net.lab.begins_with("pregame"):
		allowed = Net.lab != "pregame_off"


## Does this mode load get a pre-game? (Not the lobby, not labs, short rounds or --no-intro.)
func wanted(id: String) -> bool:
	if id == "lobby" or not Intros.has_card(id) or Net.short_rounds or OS.get_cmdline_user_args().has("--no-intro"):
		return false
	return Net.lab == "" or Net.lab.begins_with("pregame")


func begin() -> void:
	game._state = "intro"
	_lead_id = ""
	_lead_t = 0.0
	if preview:   # the vote's leader just loaded for the fly-over: the same pre-game goes on
		preview = false
		t = _kept.t
		ready = _kept.ready
		votes = _kept.votes
		host_call = _kept.host_call
		offer = _kept.offer
		post_practice = _kept.post_practice
		how = _kept.how
		_prev.clear()
		practicing = false
		maps.begin(game.mode_id, roster().size())
		maps.votes = _kept.map_votes
		maps.lock = _kept.lock
		return
	previews = 0
	if switching:   # the map vote's winner just loaded: straight on (no second pre-game)
		switching = false
		maps.begin("", 0)
		_prev.clear()
		practicing = false
		_go_now(carry == 1)
		return
	offer = allowed and not after_practice
	t = AFTER_PRACTICE if after_practice else TIME
	post_practice = after_practice
	after_practice = false
	practicing = false
	ready.clear()
	votes.clear()
	host_call = 0
	_prev.clear()
	how = ""
	maps.begin(game.mode_id if not post_practice else "", roster().size())   # (after practice: same map)


## People in the match (the roster: spectators and a mode's own CPU bodies don't count).
func roster() -> Array:
	return Net.players.keys()


func humans() -> Array:
	return roster().filter(func(pid): return not Net.is_bot(pid))


func all_ready() -> bool:
	var r := roster()
	if r.is_empty():
		return false
	for pid in r:
		if not ready.has(pid):
			return false
	return true


func practice_votes() -> int:
	var n := 0
	for pid in votes:
		if Net.players.has(pid) and not Net.is_bot(pid):
			n += 1
	return n


## Will the pre-game end in a practice round?
func wants_practice() -> bool:
	if not offer or not allowed:
		return false
	if host_call != 0:
		return host_call > 0
	var n := humans().size()
	return n > 0 and practice_votes() * 2 > n


func tick(dt: float) -> void:
	t -= dt
	for pid in roster():
		if Net.is_bot(pid):
			ready[pid] = true
	for pid in ready.keys():
		if not Net.players.has(pid):
			ready.erase(pid)
	for pid in votes.keys():
		if not Net.players.has(pid):
			votes.erase(pid)
	maps.refit(roster().size())
	for pid in game.players_by_peer:
		var b: int = int(game.inputs.get(pid, {}).get("b", 0))
		var pressed: int = b & ~int(_prev.get(pid, 0))
		_prev[pid] = b
		if pressed & 1:
			ask(pid, "ready")
		if pressed & 8 and Net.is_host(pid):
			ask(pid, "start")
		if pressed & 16 and Net.is_host(pid):
			ask(pid, "map_lock")   # (sprint: the host locks the map vote on their pick)
	_check_ready()
	if _preview_tick(dt):
		return
	if t <= 0.0:
		_go()


## The fly-over follows the vote: another map led for PREVIEW_HOLD s -> reload on it (the pre-game goes on).
func _preview_tick(dt: float) -> bool:
	if not maps.active() or switching or preview:
		return preview
	var l := maps.leader(humans(), cur_map())
	if l != _lead_id:
		_lead_id = l
		_lead_t = 0.0
		return false
	_lead_t += dt
	if l == MapVote.RANDOM or l == cur_map() or l == "" or _lead_t < PREVIEW_HOLD or t < PREVIEW_HOLD + 2.0:
		return false
	preview = true
	previews += 1
	_kept = {"t": t, "ready": ready.duplicate(), "votes": votes.duplicate(), "host_call": host_call, "offer": offer,
		"post_practice": post_practice, "how": how, "map_votes": maps.votes.duplicate(), "lock": maps.lock}
	game.replay_level = l
	Net.log_line("Map vote preview: %s" % l)
	game.request_mode(game.mode_id)
	return true


## A player's request: "ready", "practice" (vote toggle; the host cycles their call), "start" (host),
## "practice_on" / "practice_off" (host: the lobby setting).
func ask(pid: int, what: String) -> void:
	if not Net.players.has(pid):
		return
	var host := Net.is_host(pid)
	match what:
		"practice_on", "practice_off":
			if host:
				set_allowed(what == "practice_on")
			return
	if what.begins_with("map_default:"):   # host: "map_default:<mode>:<map id or empty>"
		var parts := what.split(":")
		if host and parts.size() == 3 and MapVote.has_maps(parts[1]):
			var mid := parts[2]
			if mid == "" or MapVote.choices_for(parts[1], 0).any(func(c): return c.id == mid):
				MapVote.set_default(parts[1], mid)
				Net.log_line("Default map (%s): %s" % [parts[1], mid if mid != "" else "rotation"])
		return
	if game._state != "intro" or game.mode_id == "lobby" or switching or preview:
		return
	if what.begins_with("map"):
		maps.ask(pid, what, host, cur_map())
		return
	match what:
		"ready":
			ready[pid] = true
			_check_ready()
		"practice":
			if not offer or not allowed:
				return
			if host:
				host_call = {0: 1, 1: -1, -1: 0}[host_call]
			elif votes.has(pid):
				votes.erase(pid)
			else:
				votes[pid] = true
		"start":
			if host:
				how = "host"
				t = 0.0
				_go()


## Everyone's ready: the clock drops to ALL_READY (it never goes back up).
func _check_ready() -> void:
	if all_ready() and t > ALL_READY:
		t = ALL_READY
		if how == "":
			how = "ready"


func set_allowed(on: bool) -> void:
	allowed = on
	if not on:
		offer = false
	if not Net.lab.begins_with("pregame"):
		var cfg := ConfigFile.new()
		cfg.load(CFG)
		cfg.set_value("host", "practice", on)
		cfg.save(CFG)
	Net.log_line("Practice rounds: %s" % ("on" if on else "off"))


func _go() -> void:
	if game._state != "intro" or switching or preview:
		return
	if how == "":
		how = "time"
	if maps.active():
		var w := maps.winner(humans(), cur_map())
		if w != cur_map() and w != "":
			# Another map won: reload the mode on it (same teams) and start there at once (begin()).
			switching = true
			carry = 1 if wants_practice() else 0
			switched_from = cur_map()
			game.replay_level = w
			Net.log_line("Map vote: %s" % w)
			game.request_mode(game.mode_id)
			_lab_go()
			return
	_go_now(wants_practice())


## The mode's loaded map ("" for a mode without one).
func cur_map() -> String:
	return str(game.mode.level_key()) if game.mode != null and game.mode.has_method("level_key") else ""


## Server, before a mode loads: the host's DEFAULT map, unless a level is already asked for.
func before_load(id: String) -> void:
	if game.replay_level == "" and id != "lobby" and MapVote.has_maps(id):
		var d := MapVote.default_for(id)
		var n := Net.players.size()
		if d != "" and MapVote.choices_for(id, n).any(func(c): return c.id == d and c.ok):
			game.replay_level = d


func _go_now(practice: bool) -> void:
	game._state = "play"
	if practice and allowed:
		practicing = true
		practice_t = float(game.mode.practice_time())
		game.announce("PRACTICE!", true)
		Net.log_line("Practice round starts (%s)" % how)
	else:
		game.announce("GO!", true)
		Net.log_line("Round starts (%s)" % how)
	_lab_go()


## Every play tick, after mode.server_tick. True when a practice round just ended (the caller stops there).
func practice_tick(dt: float) -> bool:
	if not practicing:
		return false
	practice_t -= dt
	if game.mode.is_over() or game.mode.practice_done() or practice_t <= 0.0:
		end_practice()
		return true
	return false


## Practice is over (or the host / the end-match vote cut it short): same level again, for real.
func end_practice() -> void:
	practicing = false
	after_practice = true
	game.replay_level = str(game.mode.level_key())
	game.announce("PRACTICE OVER", true)
	Net.log_line("Practice round over")
	_lab_practice_over()
	game.request_mode(game.mode_id)


## The HUD's "pregame" entry (clients draw scripts/ui/pregame_hud.gd from it).
func hud() -> Dictionary:
	var h := {"t": maxi(ceili(t), 0), "ready": ready.keys(), "n": roster().size(), "pv": votes.keys(),
		"voters": humans().size(), "offer": offer and allowed, "host": host_call, "yes": wants_practice(),
		"after": post_practice}
	if maps.active():
		h["maps"] = maps.hud(humans(), cur_map())
	return h


# ------------------------------------------------------------------ labs: --lab=pregame_* (lab.sh, in bombs)
## pregame_timer: nobody readies: the match starts when the 30 s run out.
## pregame_ready: 3 stand-ins + a --bot (auto-ready); readying one by one keeps 30, the last drops it to 5.
## pregame_force: the host starts at once; the host's NO beats a yes majority (no practice).
## pregame_practice: a majority votes practice: practice runs, its match end pays nothing and records no round,
##   the same level reloads with a 15 s pre-game offering no practice, then the real match records 1 round.
## pregame_replay (kart): the host's End match during practice ends the practice, and the real match is on the
##   same track (game.replay_level) with the same teams plan.
## pregame_off: the host setting is off: votes are ignored, no practice key, straight to the match.
const MapVoteLab = preload("res://scripts/map_vote_lab.gd")
var map_lab = null
var _lab_clock := 0.0
var _lab_log := {}
var _lab_phase := 0


func lab_tick(dt: float) -> void:
	if not Net.lab.begins_with("pregame"):
		return
	if Net.lab.begins_with("pregame_map"):
		if map_lab == null:
			map_lab = MapVoteLab.new(self)
		map_lab.tick(dt)   # the map vote's labs: scripts/map_vote_lab.gd
		return
	_lab_clock += dt
	var lab := Net.lab
	if _lab_phase == 0:
		_lab_phase = 1
		_lab_log["start_t"] = snappedf(t, 0.1)
		_lab_log["start_state"] = game._state
		if not lab in ["pregame_timer", "pregame_replay"]:
			for k in 3:
				Net.players[901 + k] = {"name": "Stand%d" % k, "color": Color.GRAY, "seq": 100 + k}
		if lab == "pregame_ready":
			Net.players[950] = {"name": "Bot", "color": Color.GRAY, "seq": 150, "bot": true}
	if game._state != "intro" and not practicing and _lab_phase < 9 and not lab in ["pregame_practice", "pregame_replay"]:
		return
	match lab:
		"pregame_ready":
			_lab_at(2.0, func():
				ask(901, "ready")
				ask(902, "ready")
				ask(1, "ready")
				_lab_log["after_some"] = snappedf(t, 0.1)
				_lab_log["bot_ready"] = ready.has(950))
			_lab_at(4.0, func():
				ask(903, "ready")
				_lab_log["after_all"] = snappedf(t, 0.1))
		"pregame_force":
			_lab_at(2.0, func():
				ask(901, "practice")
				ask(902, "practice")
				ask(903, "practice")
				_lab_log["majority_yes"] = wants_practice()
				ask(901, "start")   # not the host: nothing
				_lab_log["start_by_guest"] = game._state
				ask(1, "practice")   # host: YES
				ask(1, "practice")   # host: NO
				_lab_log["host_no"] = wants_practice()
				ask(1, "start"))
		"pregame_off":
			_lab_at(2.0, func():
				for pid in [1, 901, 902, 903]:
					ask(pid, "practice")
				_lab_log["votes"] = votes.size()
				_lab_log["hud_offer"] = hud().offer
				ask(1, "start"))
		"pregame_practice":
			if game._state == "intro" and _lab_phase == 1:
				_lab_phase = 2
				ask(901, "practice")
				_lab_log["one_vote"] = wants_practice()
				ask(902, "practice")
				ask(903, "practice")
				_lab_log["three_votes"] = wants_practice()
				_lab_log["hud_offer"] = hud().offer
				ask(1, "start")
			elif _lab_phase == 3 and game._state == "intro":
				# the real match's pre-game, after practice
				_lab_phase = 4
				_lab_log["after_t"] = snappedf(t, 0.1)
				_lab_log["after_offer"] = hud().offer
				_lab_log["after_level"] = str(game.mode.level_key())
				ask(901, "practice")
				_lab_log["after_votes"] = votes.size()
				ask(1, "start")
			elif _lab_phase == 4 and game._state == "play":
				_lab_phase = 5
				game.mode.time_left = 0.5   # end the real match: it records a round
			elif _lab_phase == 5 and game._state == "results":
				_lab_phase = 9
				_lab_log["rounds_after_match"] = Net.rounds_played
				_lab_finish(_lab_log.get("practice_rounds", -1) == 0 and _lab_log.rounds_after_match == 1
					and _lab_log.get("practice_results", true) == false and _lab_log.three_votes and not _lab_log.one_vote
					and _lab_log.after_t <= AFTER_PRACTICE + 0.1 and _lab_log.after_t > ALL_READY and not _lab_log.after_offer
					and _lab_log.after_votes == 0)
		"pregame_replay":
			if game._state == "intro" and _lab_phase == 1:
				_lab_phase = 2
				ask(1, "practice")   # the host: YES
				_lab_log["host_yes"] = wants_practice()
				ask(1, "start")
			elif _lab_phase == 3 and practicing and _lab_clock > 1.0:
				_lab_phase = 4
				game.end_request(1)   # the host's End match: ends the practice, not the match
			elif _lab_phase == 4 and game._state == "intro":
				_lab_phase = 9
				var lvl := str(game.mode.level_key())
				_lab_log["real_level"] = lvl
				_lab_log["same_plan"] = game.mode.team_plan == _lab_log.get("plan", {})
				_lab_finish(_lab_log.host_yes and lvl != "" and lvl == _lab_log.practice_level and _lab_log.same_plan
					and Net.rounds_played == 0 and t == AFTER_PRACTICE)
	if _lab_clock > 120.0:
		_lab_finish(false)


func _lab_at(when: float, f: Callable) -> void:
	if _lab_clock - get_physics_dt() < when and _lab_clock >= when:
		f.call()


func get_physics_dt() -> float:
	return 1.0 / float(Engine.physics_ticks_per_second)


## The pre-game just ended (_go).
func _lab_go() -> void:
	if not Net.lab.begins_with("pregame"):
		return
	if map_lab != null:
		map_lab.went()
		return
	_lab_log["went_at"] = snappedf(_lab_clock, 0.1)
	_lab_log["how"] = how
	_lab_log["practice"] = practicing
	match Net.lab:
		"pregame_timer":
			_lab_finish(not practicing and how == "time" and _lab_clock > TIME - 1.0 and _lab_clock < TIME + 1.0
				and _lab_log.start_t == TIME)
		"pregame_ready":
			_lab_finish(how == "ready" and _lab_log.bot_ready and _lab_log.after_some > ALL_READY + 20.0
				and _lab_log.after_all <= ALL_READY and _lab_clock < 4.0 + ALL_READY + 0.5)
		"pregame_force":
			_lab_finish(how == "host" and not practicing and _lab_log.majority_yes and not _lab_log.host_no
				and _lab_log.start_by_guest == "intro" and _lab_clock < 2.5)
		"pregame_off":
			_lab_finish(not practicing and _lab_log.votes == 0 and not _lab_log.hud_offer and how == "host")
		"pregame_practice", "pregame_replay":
			if _lab_phase == 2:
				if not practicing:
					_lab_finish(false)
					return
				_lab_phase = 3
				_lab_log["practice_level"] = str(game.mode.level_key())
				_lab_log["plan"] = game.mode.team_plan.duplicate()
				if Net.lab == "pregame_practice":
					game.mode.time_left = 0.5   # the practice "match" ends: is_over() -> practice over, no results


func _lab_practice_over() -> void:
	if Net.lab != "pregame_practice":
		return
	_lab_log["practice_rounds"] = Net.rounds_played
	_lab_log["practice_results"] = game._state == "results"


func _lab_finish(ok: bool) -> void:
	_lab_phase = 99
	_lab_log["ok"] = ok
	print("LAB %s %s %s" % [Net.lab, "PASS" if ok else "FAIL", JSON.stringify(_lab_log)])
	game.get_tree().quit()
