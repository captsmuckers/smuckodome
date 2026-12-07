extends RefCounted
## The pre-game before every match (owner, 2026-12-03). Server side; game.gd owns one (game._pregame).
##
## Flow: a mode loads -> PRE-GAME (game._state "intro"): a 30 s clock while the camera flies over the level
## (scripts/flyover.gd via camera_rig.gd; the how-to-play card is on Tab). Everyone can READY UP ({jump});
## once everyone is ready the clock drops to 5 s. Players can vote for a PRACTICE round ({vote}); more than
## half of the people voting yes = practice. The host decides on top: {use} starts now, {vote} cycles their
## call on practice (the vote decides -> YES -> NO -> the vote decides). The lobby's host setting
## (vote menu: PRACTICE ON / OFF, saved in the host's settings.cfg) turns practice off completely.
##   practice = a WARM-UP on the real level (owner, 2026-12-04: "it always ended suddenly"): it runs until
##   every person is READY ({vote} = V / pad Y, a toggle; the pause menu's READY too; bots never block), the
##   host starts it (pause menu START MATCH, or a passed end-match vote) or the cap (mode.practice_time(),
##   5 min) runs out (warnings at 1:00 and 0:10). Then a 5 s MATCH IN countdown (play goes on; an un-ready
##   cancels a ready countdown), then the SAME level reloads (game.replay_level, mode.level_key()) with the
##   same teams and the real match starts at once (no second pre-game: everyone has seen the level).
##   The game's own end never ends practice: round_mode starts over at round 1 (mode.practicing), any other
##   mode whose is_over() fires reloads the level and practice goes on (restart). Practice pays nothing and
##   records nothing (finish_match never runs; 1 vs All IT turns are put back).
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
const COUNTDOWN := 5.0         # practice: MATCH IN 5..1, then the real match
const WARN := [60, 10]         # practice: warnings this many seconds before the cap
const RoundMode = preload("res://scripts/modes/round_mode.gd")
const CFG := "user://settings.cfg"

var game
var t := 0.0                   # seconds left
var ready := {}                # peer -> true
var votes := {}                # peer -> true: wants a practice round
var host_call := 0             # 1 = the host says practice, -1 = the host says no, 0 = the vote decides
var offer := false             # this pre-game offers a practice round
var allowed := true            # host setting: practice rounds at all
var practicing := false        # a practice round is running
var practice_t := 0.0          # seconds left before the cap
var go_t := -1.0               # practice: MATCH IN countdown seconds left (-1 = none)
var go_why := ""               # ...why: "ready" (everyone; an un-ready cancels it), "host", "vote", "time"
var restarting := false        # practice: the mode's own end fired: the level reloads, practice goes on
var restarts := 0              # practice restarts (labs)
var _warned := {}              # practice: WARN seconds already announced
var _it_turns := {}            # round_mode's 1 vs All turns before practice (put back after)
var after_practice := false    # the next load is the real match after a practice round
var how := ""                  # how the last pre-game ended: "time", "ready", "host"
var post_practice := false     # this match comes right after practice (no pre-game: it started at once)
var _prev := {}                # peer -> buttons last tick (presses, not holds)
var maps = MapVote.new()       # the map vote (only modes listed in map_vote.gd)
const PrematchStore = preload("res://scripts/prematch_store.gd")
const PrematchSettings = preload("res://scripts/prematch_settings.gd")
var store = PrematchStore.new(maps)   # the pre-match SETTINGS (scripts/prematch_store.gd; mode.setting() reads it)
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
	return Net.lab == "" or Net.lab.begins_with("pregame") or (Net.lab.begins_with("prematch") and not Net.lab.ends_with("_client"))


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
	if restarting:   # practice restart (the mode's own end fired): practice goes on, nothing else changes
		restarting = false
		game._state = "play"
		game.mode.practicing = true
		_prev.clear()
		_lab_event("restart")
		return
	if after_practice:   # the real match after practice: straight on (everyone has seen the level)
		after_practice = false
		post_practice = true
		practicing = false
		offer = false
		ready.clear()
		votes.clear()
		_prev.clear()
		maps.begin("", 0)
		how = go_why
		_go_now(false)
		return
	if switching:   # the map vote's winner just loaded: straight on (no second pre-game)
		switching = false
		maps.begin("", 0)
		_prev.clear()
		practicing = false
		_go_now(carry == 1)
		return
	offer = allowed
	t = TIME
	post_practice = false
	practicing = false
	ready.clear()
	votes.clear()
	host_call = 0
	_prev.clear()
	how = ""
	maps.begin(game.mode_id, roster().size())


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
	store.refit(roster().size())
	store.tick(dt)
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
	if what.begins_with("map_default:"):   # host: "map_default:<mode>:<map id or empty>" (the vote menu's DEFAULT MAP)
		var parts := what.split(":")
		if host and parts.size() == 3 and MapVote.has_maps(parts[1]):
			var mid := parts[2]
			if mid == "" or MapVote.default_ok(parts[1], mid):
				MapVote.set_default(parts[1], mid)
				if store.mode_id == parts[1]:
					store.values["map"] = mid if mid != "" else "rotation"
				Net.log_line("Default map (%s): %s" % [parts[1], mid if mid != "" else "rotation"])
		return
	if what.begins_with("import:"):   # the host's client, once: its old settings.cfg [host] map_<mode> (JSON)
		if host:
			var old = JSON.parse_string(what.substr(7))
			if old is Dictionary:
				var done: Array = PrematchSettings.import_old(old)
				if not done.is_empty():
					Net.log_line("Pre-match: imported the host's old default maps for %s" % ", ".join(PackedStringArray(done)))
		return
	if practicing and game._state == "play":
		match what:
			"ready":   # a toggle in practice (pressed by mistake: press again)
				if ready.has(pid):
					ready.erase(pid)
				else:
					ready[pid] = true
			"start":
				if host:
					start_now("host")
		return
	if game._state != "intro" or game.mode_id == "lobby" or switching or preview:
		return
	if what.begins_with("map"):
		maps.ask(pid, what, host, cur_map())
		return
	if what.begins_with("set:") or what.begins_with("lock:") or what.begins_with("default:") or what == "reset":
		var res: String = store.ask(pid, what, editor(pid), roster().size(), cur_map())
		if res == "game":   # a game-changing change: everyone readies again (1.3)
			for p in ready.keys():
				if not Net.is_bot(p):
					ready.erase(p)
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
	var lc: String = store.level_changed(humans())
	if lc != "":   # a level setting (BOTS...) changed since the level loaded: reload once with it, same teams
		switching = true
		carry = 1 if wants_practice() else 0
		switched_from = cur_map()
		game.replay_level = cur_map()
		Net.log_line("Pre-match: %s changed, the level reloads" % lc)
		game.request_mode(game.mode_id)
		_lab_go()
		return
	_go_now(wants_practice())


## The mode's loaded map ("" for a mode without one).
func cur_map() -> String:
	return str(game.mode.level_key()) if game.mode != null and game.mode.has_method("level_key") else ""


## Server, before a mode loads: the pre-match settings. A fresh mode opens them (default -> remembered ->
## command line); a reload of the same mode (practice, the map vote's switch, a cup's next race) keeps them.
## Then the level rows go in place (scripts/prematch_store.gd apply_level: the DEFAULT MAP, BOTS).
func before_load(id: String) -> void:
	if id == "lobby":
		return
	var n := Net.players.size()
	if not (id == game.mode_id and (after_practice or restarting or switching or preview)) or store.mode_id != id:
		store.open(id, n)
	store.apply_level(game, n)


## The settled value of a settings row (mode.setting()).
func value(id: String):
	return store.value(id, humans(), cur_map())


## Is this the person who may change settings? (The host.)
func editor(pid: int) -> bool:
	return Net.is_host(pid)


func _go_now(practice: bool) -> void:
	game._state = "play"
	if practice and allowed:
		practicing = true
		practice_t = float(game.mode.practice_time())
		go_t = -1.0
		go_why = ""
		restarts = 0
		ready.clear()
		_warned.clear()
		_it_turns = RoundMode.it_turns.duplicate()
		game.mode.practicing = true
		game.announce("PRACTICE!", true)
		Net.log_line("Practice starts (%s)" % how)
	else:
		if game.mode.get("quiet_go") != true:
			game.announce("GO!", true)
		Net.log_line("Round starts (%s)" % how)
	_lab_go()


## Every play tick, after mode.server_tick. True while practice runs (the caller doesn't end the match:
## practice never ends on the mode's own win).
func practice_tick(dt: float) -> bool:
	if not practicing:
		return false
	if restarting:
		return true
	practice_t -= dt
	for pid in roster():
		if Net.is_bot(pid):
			ready[pid] = true
	for pid in ready.keys():
		if not Net.players.has(pid):
			ready.erase(pid)
	_check_warn()
	if go_t < 0.0:
		if practice_t <= COUNTDOWN:
			_countdown("time")
		elif practice_all_ready():
			_countdown("ready")
	elif go_why == "ready" and not practice_all_ready():
		go_t = -1.0   # someone un-readied (or a person joined): no countdown
		go_why = ""
		Net.log_line("Practice countdown stopped")
		_lab_event("cancel")
	if go_t >= 0.0:
		go_t -= dt
		if go_t <= 0.0:
			end_practice()
			return true
	if game.mode.is_over() and go_t < 0.0:
		restart_practice()
	return true


## Every person is ready (bots never block).
func practice_all_ready() -> bool:
	if roster().is_empty():
		return false
	for pid in humans():
		if not ready.has(pid):
			return false
	return true


func _check_warn() -> void:
	for w in WARN:
		if practice_t <= w and not _warned.has(w):
			_warned[w] = true
			if go_t < 0.0 and practice_t > w - 2.0 and practice_t > COUNTDOWN:
				game.announce("PRACTICE  %d:%02d" % [w / 60, w % 60], true)
				_lab_event("warn%d" % w)


func _countdown(why: String) -> void:
	go_t = COUNTDOWN
	go_why = why
	Net.log_line("Practice: match in %d (%s)" % [int(COUNTDOWN), why])
	_lab_event("countdown")


## The host (pause menu START MATCH) or a passed end-match vote: the countdown, and no un-ready stops it.
func start_now(why: String) -> void:
	if not practicing or restarting:
		return
	if go_t < 0.0:
		_countdown(why)
	go_why = why


## Back to the yard from practice (game.gd _end_early): practice stops here, no countdown, no real match.
func abort_practice() -> void:
	practicing = false
	go_t = -1.0
	go_why = ""
	after_practice = false
	restarting = false
	if game.mode != null:
		game.mode.practicing = false
	Net.log_line("Practice: back to the yard")
	_lab_event("yard")


## The mode's own end fired during practice (and it doesn't start over by itself): reload the same level,
## practice goes on (the clock, the ready-ups and the teams carry over).
func restart_practice() -> void:
	restarting = true
	restarts += 1
	game.replay_level = str(game.mode.level_key())
	game.announce("PRACTICE  AGAIN", true)
	Net.log_line("Practice: the match ended, again")
	game.request_mode(game.mode_id)


## The countdown ran out: the same level again, for real (begin() starts it at once).
func end_practice() -> void:
	practicing = false
	go_t = -1.0
	after_practice = true
	RoundMode.it_turns = _it_turns   # (1 vs All: practice IT turns don't count)
	game.replay_level = str(game.mode.level_key())
	Net.log_line("Practice over (%s)" % go_why)
	_lab_event("over")
	game.request_mode(game.mode_id)


## The HUD's "practice" entry (scripts/ui/pregame_hud.gd draws the badge, the ready count and the countdown).
func practice_hud() -> Dictionary:
	var hs := humans()
	return {"t": maxi(ceili(practice_t), 0), "r": hs.filter(func(pid): return ready.has(pid)), "n": hs.size(),
		"go": ceili(go_t) if go_t >= 0.0 else -1, "why": go_why}


## The HUD's "pregame" entry (clients draw scripts/ui/pregame_hud.gd from it).
func hud() -> Dictionary:
	var h := {"t": maxi(ceili(t), 0), "ready": ready.keys(), "n": roster().size(), "pv": votes.keys(),
		"voters": humans().size(), "offer": offer and allowed, "host": host_call, "yes": wants_practice(),
		"after": false}
	if maps.active():
		h["maps"] = maps.hud(humans(), cur_map())
	h["set"] = store.hud(humans(), cur_map())
	return h


# ------------------------------------------------------------------ labs: --lab=pregame_* (lab.sh, in bombs)
## pregame_timer: nobody readies: the match starts when the 30 s run out.
## pregame_ready: 3 stand-ins + a --bot (auto-ready); readying one by one keeps 30, the last drops it to 5.
## pregame_force: the host starts at once; the host's NO beats a yes majority (no practice).
## pregame_practice*, pregame_replay: the practice warm-up (scripts/practice_lab.gd).
## pregame_off: the host setting is off: votes are ignored, no practice key, straight to the match.
const MapVoteLab = preload("res://scripts/map_vote_lab.gd")
const PracticeLab = preload("res://scripts/practice_lab.gd")
var map_lab = null
var prac_lab = null
var _lab_clock := 0.0
var _lab_log := {}
var _lab_phase := 0


const SettingsLab = preload("res://scripts/prematch_settings_lab.gd")
var set_lab = null


func lab_tick(dt: float) -> void:
	if Net.lab.begins_with("prematch_settings"):
		if set_lab == null:
			set_lab = SettingsLab.new(self)
		set_lab.tick(dt)   # the settings labs: scripts/prematch_settings_lab.gd
		return
	if not Net.lab.begins_with("pregame"):
		return
	if Net.lab.begins_with("pregame_map"):
		if map_lab == null:
			map_lab = MapVoteLab.new(self)
		map_lab.tick(dt)   # the map vote's labs: scripts/map_vote_lab.gd
		return
	if Net.lab.begins_with("pregame_sentai"):   # SENTAI: practice -> the real match with real clients
		if prac_lab == null:
			prac_lab = load("res://games/sentai/practice_lab.gd").new(self)
		prac_lab.tick(dt)
		return
	if PracticeLab.handles(Net.lab):
		if prac_lab == null:
			prac_lab = PracticeLab.new(self)
		prac_lab.tick(dt)   # the practice warm-up's labs: scripts/practice_lab.gd
		return
	_lab_clock += dt
	var lab := Net.lab
	if _lab_phase == 0:
		_lab_phase = 1
		_lab_log["start_t"] = snappedf(t, 0.1)
		_lab_log["start_state"] = game._state
		if lab != "pregame_timer":
			for k in 3:
				Net.players[901 + k] = {"name": "Stand%d" % k, "color": Color.GRAY, "seq": 100 + k}
		if lab == "pregame_ready":
			Net.players[950] = {"name": "Bot", "color": Color.GRAY, "seq": 150, "bot": true}
	if game._state != "intro" and not practicing and _lab_phase < 9:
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
	if _lab_clock > 120.0:
		_lab_finish(false)


func _lab_at(when: float, f: Callable) -> void:
	if _lab_clock - get_physics_dt() < when and _lab_clock >= when:
		f.call()


func get_physics_dt() -> float:
	return 1.0 / float(Engine.physics_ticks_per_second)


## The pre-game just ended (_go).
func _lab_go() -> void:
	if set_lab != null:
		set_lab.went()
		return
	if not Net.lab.begins_with("pregame"):
		return
	if map_lab != null:
		map_lab.went()
		return
	if prac_lab != null:
		prac_lab.event("go")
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


## A practice moment (labs): "restart", "countdown", "cancel", "warn60", "warn10", "over".
func _lab_event(what: String) -> void:
	if prac_lab != null:
		prac_lab.event(what)


func _lab_finish(ok: bool) -> void:
	_lab_phase = 99
	_lab_log["ok"] = ok
	print("LAB %s %s %s" % [Net.lab, "PASS" if ok else "FAIL", JSON.stringify(_lab_log)])
	game.get_tree().quit()
