extends RefCounted
## THE PRE-MATCH SCREEN before every match (docs/designs/prematch_screen.md). Server side; game.gd owns one
## (game.prematch). The client draws it from the HUD key "prematch" (scripts/ui/prematch_hud.gd).
##
## Flow: the yard's vote picks a game -> the mode loads -> the PRE-MATCH SCREEN (game._state "intro"): the
## title, the how-it-plays clip, the goal and scoring lines, CONTROLS / SETTINGS / TEAMS tabs and the ready bar.
## Nobody plays while it's up (bodies stand still behind a plain background: no fly-over).
##   A REPEAT (owner, after the 2026-12 design review): a game already played this session with the same
##     settings opens on STARTING IN 10, counting down by itself. Anyone's HOLD stops it: the normal READY flow.
##   READY: {vote} (V / pad Y) or the READY button, a toggle. Bots are always ready and never block.
##     everyone READY (people)       -> MATCH IN 5..1 (an un-ready cancels it; a join doesn't)
##     more than half READY          -> a 20 s clock ("STARTING IN 20"); it only stops if the ready count falls
##                                      to a third
##     the host's START              -> MATCH IN 5..1 at once (nothing cancels it)
##     the soft clock (60 s; the host touching a setting keeps 30 s on it) -> MATCH IN 5..1
##   The soft clock keeps running during a countdown (toggling READY can't hold it), and HARD_CAP (180 s) after
##     the screen opened the match starts whatever a guest does (only the host's START / PRACTICE still act).
##   Anyone not READY when the match starts ON THE CLOCK ("time"; a repeat's or the host's start: everyone is here)
##     is AWAY (prematch.away): skipped for IT / kaiju (round_mode), left out of the team balance (team and 1 vs
##     All games reload once with a plan that balances the people who are here; the AWAY ones are added last),
##     a bot plays their artillery turns, and they're back on their first input.
##   SETTINGS (scripts/prematch_store.gd): the host (or the ACTING HOST) edits, everyone sees; the MAP row is
##     everyone's vote (scripts/map_vote.gd). A game-changing change never un-readies anyone: it cancels a
##     running countdown, the row flashes, and the countdown starts again at 10 s if its reason still holds.
##     A non-host's change is a SUGGESTION (a chip on the host's panel, 10 s cooldown); if the host hasn't
##     touched the screen for 45 s (a READY host counts as here) it also offers that player "take over settings?"
##     (acting host for this screen only, no RESET, no 30 s top-up; the host touching anything takes it back).
##   PRACTICE, everyone or nobody (owner, 2026-12-05): the host's PRACTICE sends everyone in (PRACTICE IN 3..1);
##     anyone else's starts a 15 s vote (YES / NO; the caller is YES), one per screen visit: it passes on a
##     majority of the votes cast with at least 2 yes (at once when more than half of the people say yes);
##     the host's PRACTICE during a vote passes it.
##     practice = a warm-up on the real level with the settings as they were: the mode's own end never ends it
##     (round_mode starts over at round 1, other modes reload the level: restart), it pays and records nothing
##     (1 vs All IT turns are put back), a 5 min cap (mode.practice_time()) with warnings at 1:00 and 0:10.
##     Practice ends STRAIGHT INTO THE MATCH: the host's "Start match", a passed vote ({vote} or the pause menu;
##     more than half) or the cap -> MATCH IN 5..1, the same level reloads with the same teams, the match.
##     The host's "Back to settings" (pause menu, host only) instead goes back to the screen (BACK IN 3..1).
##     ("Back to the yard" in the pause menu still ends practice for good: game.gd _end_early.)
## Level settings (MAP, BOTS, ...): applied when the mode loads; if one differs when the match or practice
## starts, the mode reloads on it once (same teams) and starts at once (`switching`).
## Labs, --short and --no-intro skip the screen (the round starts at once), except --lab=prematch_*.

const Intros = preload("res://scripts/intros.gd")
const MapVote = preload("res://scripts/map_vote.gd")
const RoundMode = preload("res://scripts/modes/round_mode.gd")
const PrematchStore = preload("res://scripts/prematch_store.gd")
const PrematchSettings = preload("res://scripts/prematch_settings.gd")
const CLOCK := 60.0            # the soft clock: at zero the match starts (anyone not ready is AWAY)
const HARD_CAP := 180.0        # the screen is up this long at most: then MATCH IN 5..1 ("time"; only the host acts)
const MOST := 20.0             # more than half ready: a 20 s clock
const HOST_KEEP := 30.0        # the host touching settings keeps at least this much on it
const COUNTDOWN := 5.0         # MATCH IN 5..1
const REPEAT := 10.0           # a repeat (same game, same settings): STARTING IN 10, by itself
const RESTART := 10.0          # a setting changed during a countdown: it starts again at 10
const PRAC_IN := 3.0           # PRACTICE IN 3..1
const BACK_IN := 3.0           # practice: BACK IN 3..1
const PVOTE := 15.0            # the practice vote
const EPVOTE := 30.0           # the end-practice vote
const AFK := 45.0              # the host hasn't touched the screen this long: offer "take over"
const TAKE_OFFER := 15.0       # ...the offer stays this long
const SUGGEST_COOL := 10.0
const WARN := [60, 10]         # practice: warnings this many seconds before the cap

var game
var t := 0.0                   # the soft clock: seconds left
var open_t := 0.0              # seconds the screen has been up
var most := false              # more than half are ready: most_t runs
var most_t := -1.0             # ...the 20 s clock
var auto := false              # a repeat: STARTING IN 10 counts down by itself (HOLD stops it)
static var played := {}        # mode id -> the settings it was last played with this session (repeats)
var away := {}                 # peer -> true: wasn't READY when the match started (back on first input)
var ready := {}                # peer -> true
var go_t := -1.0               # MATCH IN countdown seconds left (-1 = none)
var go_why := ""               # ...why: "ready" (an un-ready cancels it), "host", "time", "auto" (HOLD cancels it)
var how := ""                  # how the last screen ended: "ready", "host", "time"
var allowed := true            # practice at all (--no-practice, the prematch_off lab)
# the practice vote
var pv_t := -1.0               # seconds left (-1 = no vote)
var pv_by := 0
var pv_yes := {}
var pv_no := {}
var pv_used := false           # this screen visit's practice vote was called (one per visit)
var pv_last := ""              # "passed" / "failed" (labs)
var prac_in_t := -1.0          # PRACTICE IN 3..1 (-1 = none)
var prac_why := ""             # "host" / "vote"
# practice
var practicing := false        # a practice round is running
var practice_t := 0.0          # seconds left before the cap
var restarting := false        # practice: the mode's own end fired: the level reloads, practice goes on
var restarts := 0              # practice restarts (labs)
var _warned := {}
var _it_turns := {}            # round_mode's 1 vs All turns before practice (put back after)
var back_t := -1.0             # practice: BACK IN 3..1 (-1 = none)
var back_why := ""             # "host" (Back to settings)
var after_practice := false    # practice is over: the level reloads and the match starts at once
var ep_yes := {}               # the end-practice vote: peer -> true
var ep_t := -1.0
var returning := false         # practice is over: the level reloads and the screen opens again
var post_practice := false     # this screen / match came after a practice round
var practices := 0             # practice rounds on this screen (labs)
# the host
var acting_host := 0           # the acting host for this screen (0 = none)
var host_idle := 0.0           # seconds since the host last touched the screen
var take := {}                 # peer -> seconds left on their "take over settings?" offer
var suggest: Array = []        # [{"pid", "row", "value", "t"}] chips on the host's panel
var _sug_cool := {}
# the map vote and the settings
var maps = MapVote.new()       # the map vote (only modes listed in map_vote.gd)
var store = PrematchStore.new(maps)   # the pre-match SETTINGS (scripts/prematch_store.gd; mode.setting() reads it)
var switching := false         # a level setting won: the mode is reloading on it, then starts at once
var carry := -1                # ...and what starts then (1 practice, 0 the match)
var switched_from := ""        # the map the vote replaced (labs)


func _init(g) -> void:
	game = g
	if OS.get_cmdline_user_args().has("--no-practice") or Net.lab == "prematch_off":
		allowed = false


## Does this mode load get a pre-match screen? (Not the yard, not labs, short rounds or --no-intro.)
func wanted(id: String) -> bool:
	if id == "lobby" or not Intros.has_card(id) or Net.short_rounds or OS.get_cmdline_user_args().has("--no-intro"):
		return false
	return Net.lab == "" or (Net.lab.begins_with("prematch") and not Net.lab.ends_with("_client"))


## Kept teams on this reload (practice in / out, a restart, a level switch): game.gd keeps the team plan.
func keeps_plan() -> bool:
	return restarting or switching or returning or after_practice


func begin() -> void:
	game._state = "intro"
	if restarting:   # practice restart (the mode's own end fired): practice goes on, nothing else changes
		restarting = false
		game._state = "play"
		game.mode.practicing = true
		_lab_event("restart")
		return
	if switching:   # a level setting's winner just loaded: straight on (no second screen)
		switching = false
		maps.begin("", 0)
		_go_now(carry == 1)
		return
	if after_practice:   # practice ended into the match: the same level again, for real, at once
		after_practice = false
		post_practice = true
		practicing = false
		ready.clear()
		away.clear()
		maps.begin("", 0)
		go_t = -1.0
		played[game.mode_id] = _sig()
		_go_now(false)
		return
	if returning:   # Back to settings from practice: the same screen again, same settings, nobody ready
		returning = false
		post_practice = true
		_open()
		_lab_event("back")
		return
	post_practice = false
	practices = 0
	_open()


func _open() -> void:
	t = CLOCK
	open_t = 0.0
	most = false
	most_t = -1.0
	auto = false
	ready.clear()
	away.clear()
	go_t = -1.0
	go_why = ""
	how = ""
	pv_used = false
	pv_t = -1.0
	pv_yes.clear()
	pv_no.clear()
	prac_in_t = -1.0
	practicing = false
	back_t = -1.0
	ep_t = -1.0
	ep_yes.clear()
	acting_host = 0
	host_idle = 0.0
	take.clear()
	suggest.clear()
	for pid in roster():
		if Net.is_bot(pid):
			ready[pid] = true
	maps.begin(game.mode_id, roster().size())
	if not post_practice and played.get(game.mode_id, "") == _sig():
		auto = true   # a repeat with the same settings: STARTING IN 10 by itself (anyone's HOLD stops it)
		_countdown("auto", REPEAT)


## The settings as a string (a repeat = the same game with the same settings).
func _sig() -> String:
	var ks: Array = store.values.keys()
	ks.sort()
	return JSON.stringify(ks.map(func(k): return [k, store.values[k]]))


## The clock on screen: the soft clock, or the 20 s "most ready" clock if it's shorter.
func clock_left() -> float:
	return minf(t, most_t) if most else t


## People in the match (the roster: spectators and a mode's own CPU bodies don't count).
func roster() -> Array:
	return Net.players.keys()


func humans() -> Array:
	return roster().filter(func(pid): return not Net.is_bot(pid))


func ready_people() -> int:
	var n := 0
	for pid in humans():
		if ready.has(pid):
			n += 1
	return n


## Every person is ready (bots never block).
func all_ready() -> bool:
	var hs := humans()
	if hs.is_empty():
		return not roster().is_empty()   # (only --bot clients: they're always ready)
	return ready_people() == hs.size()


func tick(dt: float) -> void:
	for pid in roster():
		if Net.is_bot(pid):
			ready[pid] = true
	for d in [ready, pv_yes, pv_no, take, ep_yes, away]:
		for pid in d.keys():
			if not Net.players.has(pid):
				d.erase(pid)
	if acting_host != 0 and not Net.players.has(acting_host):
		acting_host = 0
	maps.refit(roster().size())
	if store.refit(roster().size()):
		_lab_event("refit")
	store.tick(dt)
	host_idle += dt
	for pid in take.keys():
		take[pid] -= dt
		if take[pid] <= 0.0:
			take.erase(pid)
	for pid in _sug_cool.keys():
		_sug_cool[pid] -= dt
		if _sug_cool[pid] <= 0.0:
			_sug_cool.erase(pid)
	for s in suggest.duplicate():
		s.t -= dt
		if s.t <= 0.0:
			suggest.erase(s)
	if pv_t >= 0.0:
		pv_t -= dt
		if pv_t <= 0.0 and pv_last == "":
			_pv_settle()
		else:
			_pv_check()
	if Net.host_id != 0 and ready.has(Net.host_id):
		host_idle = 0.0   # (a READY host is here: nobody is offered the take-over)
	if prac_in_t >= 0.0:
		prac_in_t -= dt
		if prac_in_t <= 0.0:
			prac_in_t = -1.0
			_go(true)
		return
	open_t += dt
	t -= dt   # (the soft clock runs during a countdown too: toggling READY can't hold the screen)
	if go_t >= 0.0:
		_ready_upgrade()
		go_t -= dt
		if go_t <= 0.0:
			go_t = -1.0
			_go(false)
		return
	if open_t >= HARD_CAP:
		_countdown("time")   # the hard cap: nothing a guest does stops this one
		return
	var hs := humans().size()
	var rp := ready_people()
	if most:
		most_t -= dt
		if rp * 3 <= hs:   # (it only stops when the ready count falls to a third)
			most = false
			most_t = -1.0
			_lab_event("most_off")
	elif hs > 1 and rp * 2 > hs and not all_ready():
		most = true
		most_t = MOST
		_lab_event("most")
	if all_ready():
		_countdown("ready")
	elif t <= 0.0 or (most and most_t <= 0.0):
		_countdown("time")


func _countdown(why: String, secs := COUNTDOWN) -> void:
	if go_t >= 0.0:
		if why == "host" or (why == "ready" and go_why == "auto"):
			go_why = why   # (the host's START: nothing cancels it now; everyone ready on a repeat: ready)
			how = why
			auto = false
			go_t = minf(go_t, COUNTDOWN)
		return
	if pv_t >= 0.0:   # a practice vote is running: settle it on the votes cast so far (the host's START: it fails)
		if why == "host":
			_pv_fail()
		else:
			_pv_settle()
			if prac_in_t >= 0.0:
				return   # (it passed: PRACTICE IN 3..1 instead)
	go_t = secs
	go_why = why
	how = why
	pv_t = -1.0
	pv_yes.clear()
	pv_no.clear()
	Net.log_line("Pre-match: match in %d (%s)" % [int(secs), why])
	_lab_event("countdown")


## A game-changing setting changed: nobody is un-readied; a running countdown is cancelled and (if its
## reason still holds) starts again at 10 s. A repeat's STARTING IN 10 becomes the normal READY flow.
func _settings_changed() -> void:
	var why := go_why if go_t >= 0.0 else ""
	auto = false
	if why == "" or open_t >= HARD_CAP:
		return   # (past the hard cap nothing restarts the countdown)
	go_t = -1.0
	go_why = ""
	how = ""
	_lab_event("cd_restart")
	if why == "auto":
		if all_ready():
			_countdown("ready", RESTART)
	elif why != "ready" or all_ready():
		_countdown(why, RESTART)


func _cancel_ready_countdown() -> void:
	if go_t >= 0.0 and go_why == "ready":
		go_t = -1.0
		go_why = ""
		how = ""
		Net.log_line("Pre-match: countdown stopped")
		_lab_event("cancel")


## May this person change settings? (The host, or the acting host.)
func editor(pid: int) -> bool:
	return Net.is_host(pid) or (acting_host != 0 and pid == acting_host)


## A player's request (game.pregame_ask / pregame_local):
##   screen:   "ready" (a toggle), "unready", "start" (host), "practice" (host: go; anyone else: call / back the
##             vote), "practice_yes" / "practice_no", "take_over", "suggest:<id>:<value>", the settings'
##             "set:" / "lock:" / "default:" / "reset" (scripts/prematch_store.gd), the map vote's "map..."
##   practice: "practice_end" (the end-practice vote; anyone), "back" (the host: back to the screen now;
##             anyone else: the vote)
##   any time: "map_default:<mode>:<id>" (host; the vote menu's DEFAULT MAP), "import:<json>" (host's client)
func ask(pid: int, what: String) -> void:
	if not Net.players.has(pid):
		return
	var host := Net.is_host(pid)
	if what in ["practice_on", "practice_off"]:
		return   # (the old vote-menu switch: practice only happens when asked now)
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
			"practice_end":
				_ep_vote(pid)
			"start":
				if host:
					start_now("host")
				else:
					_ep_vote(pid)
			"back":   # Back to settings: the host only
				if host:
					back_to_screen("host")
		return
	if game._state != "intro" or game.mode_id == "lobby" or switching:
		return
	if host:
		host_idle = 0.0
		if acting_host != 0:
			acting_host = 0   # the real host touching anything takes it back
			Net.log_line("Pre-match: the host is back")
	if what.begins_with("map"):
		maps.ask(pid, what, host, cur_map())
		return
	if what.begins_with("set:") or what.begins_with("lock:") or what.begins_with("default:") or what == "reset":
		var row_id := what.get_slice(":", 1)
		var votable: bool = bool(store.S.row(game.mode_id, row_id).get("votable", false)) if what != "reset" else false
		if not editor(pid) and not votable:
			_offer_take(pid)
			if what.begins_with("set:"):
				_suggest(pid, what.substr(4))
		var ed := host if what == "reset" else editor(pid)   # (RESET forgets the remembered settings: the host only)
		var res: String = store.ask(pid, what, ed, roster().size(), cur_map())
		if res == "game" or res == "ok":
			if host:   # (the host isn't racing the clock; an acting host gets no top-up)
				t = maxf(t, HOST_KEEP)
				if most:
					most_t = maxf(most_t, HOST_KEEP)
		if res == "game":   # a game-changing change: the countdown starts again (nobody is un-readied)
			_settings_changed()
		return
	if what.begins_with("suggest:"):
		if not editor(pid):
			_offer_take(pid)
			_suggest(pid, what.substr(8))
		return
	match what:
		"ready":
			if ready.has(pid) and not Net.is_bot(pid):
				ready.erase(pid)
				_cancel_ready_countdown()
			else:
				ready[pid] = true
				_ready_upgrade()
		"ready_on":
			ready[pid] = true
			_ready_upgrade()
		"hold":   # a repeat's STARTING IN 10: stop it, the normal READY flow
			if go_t >= 0.0 and go_why == "auto" and not Net.is_bot(pid):
				go_t = -1.0
				go_why = ""
				auto = false
				t = maxf(t, CLOCK)
				Net.log_line("Pre-match: %s says HOLD" % Net.players[pid].name)
				_lab_event("hold")
		"unready":
			if not Net.is_bot(pid):
				ready.erase(pid)
				_cancel_ready_countdown()
		"start":
			if host:
				prac_in_t = -1.0
				_countdown("host")
		"practice":
			if not allowed:
				return
			if host:
				_practice_in("host")
			else:
				_pv_vote(pid, true)
		"practice_yes":
			_pv_vote(pid, true)
		"practice_no":
			_pv_vote(pid, false)
		"take_over":
			if take.has(pid) and host_idle >= AFK and not Net.is_host(pid):
				acting_host = pid
				take.clear()
				Net.log_line("Pre-match: %s takes over the settings (the host is away)" % Net.players[pid].name)
				_lab_event("acting")


## Everyone READY during a repeat's STARTING IN 10: MATCH IN 5 now.
func _ready_upgrade() -> void:
	if go_t >= 0.0 and go_why == "auto" and all_ready():
		_countdown("ready")


func _offer_take(pid: int) -> void:
	if host_idle >= AFK and acting_host != pid and not Net.is_host(pid):
		take[pid] = TAKE_OFFER


func _suggest(pid: int, kv: String) -> void:
	if _sug_cool.has(pid):
		return
	var id := kv.get_slice(":", 0)
	var r: Dictionary = store.S.row(game.mode_id, id)
	if r.is_empty():
		return
	var v = store.S.parse(game.mode_id, r, kv.substr(id.length() + 1))
	if v == null:
		return
	_sug_cool[pid] = SUGGEST_COOL
	for s in suggest.duplicate():
		if s.pid == pid:
			suggest.erase(s)
	suggest.append({"pid": pid, "row": id, "value": v, "t": 10.0})
	if suggest.size() > 3:
		suggest.pop_front()


# ------------------------------------------------------------------ practice: going in

func _pv_vote(pid: int, yes: bool) -> void:
	if prac_in_t >= 0.0 or go_t >= 0.0 and go_why == "host":
		return
	if pv_t < 0.0:
		if not yes or pv_used or Net.is_bot(pid) or open_t >= HARD_CAP:
			return   # (one practice vote per screen visit; the host can still call practice)
		pv_used = true
		pv_t = PVOTE
		pv_by = pid
		pv_yes.clear()
		pv_no.clear()
		pv_last = ""
		Net.log_line("Pre-match: %s wants PRACTICE" % Net.players[pid].name)
		_lab_event("pvote")
	if yes:
		pv_yes[pid] = true
		pv_no.erase(pid)
	else:
		pv_no[pid] = true
		pv_yes.erase(pid)
	_pv_check()


## [yes, no, not voted yet] among the people.
func _pv_count() -> Array:
	var hs := humans()
	var y := 0
	var no := 0
	for pid in hs:
		if pv_yes.has(pid):
			y += 1
		elif pv_no.has(pid):
			no += 1
	return [y, no, hs.size() - y - no]


## The practice vote passes on a majority of the votes cast with at least 2 yes. Early: more than half of the
## people say yes (it can't lose), or everyone voted, or it can't pass any more.
func _pv_check() -> void:
	if pv_t < 0.0:
		return
	var c := _pv_count()
	var n: int = c[0] + c[1] + c[2]
	if c[0] >= 2 and c[0] * 2 > n:
		_pv_pass()
	elif c[2] == 0 or c[0] + c[2] <= c[1] or c[0] + c[2] < 2:
		_pv_settle()


## The vote's time is up (or everyone voted): a majority of the votes cast, at least 2 yes.
func _pv_settle() -> void:
	var c := _pv_count()
	if c[0] >= 2 and c[0] > c[1]:
		_pv_pass()
	else:
		_pv_fail()


func _pv_pass() -> void:
	pv_t = -1.0
	pv_last = "passed"
	_practice_in("vote")


func _pv_fail() -> void:
	pv_t = -1.0
	pv_last = "failed"
	pv_yes.clear()
	pv_no.clear()
	Net.log_line("Pre-match: the practice vote failed")
	_lab_event("pvote_fail")


## Everyone goes in: PRACTICE IN 3..1 (a vote passed or the host called it). Clears every READY.
func _practice_in(why: String) -> void:
	if prac_in_t >= 0.0 or not allowed:
		return
	pv_t = -1.0
	pv_yes.clear()
	pv_no.clear()
	go_t = -1.0
	go_why = ""
	prac_in_t = PRAC_IN
	prac_why = why
	how = "practice"
	for p in ready.keys():
		if not Net.is_bot(p):
			ready.erase(p)
	Net.log_line("Pre-match: practice in %d (%s)" % [int(PRAC_IN), why])
	_lab_event("practice_in")


## The screen is done: the match (or practice) starts. If the map vote or a level setting won something the
## loaded level isn't, the mode reloads on it first (same teams) and starts at once (begin()).
func _go(practice: bool) -> void:
	if game._state != "intro" or switching:
		return
	if how == "":
		how = "time"
	var level := ""   # reload on this level ("" = no reload)
	var why := ""
	if maps.active():
		var w := maps.winner(humans(), cur_map())
		if w != cur_map() and w != "":
			level = w
			why = "map vote: " + w
	var lc: String = store.level_changed(humans())
	if lc != "" and why == "":   # a level setting (BOTS...) changed since the level loaded: reload with it
		level = cur_map()
		why = lc + " changed"
	if not practice:
		away.clear()
		if how == "time":   # (only the clock running out leaves people behind; a repeat's or the host's start:
			for pid in humans():   # everyone is here)
				if not ready.has(pid):
					away[pid] = true
		played[game.mode_id] = _sig()
		if not away.is_empty():
			Net.log_line("Pre-match: AWAY at the start: %s" % ", ".join(PackedStringArray(away.keys().map(func(p): return str(Net.players[p].name)))))
			if _role_game() and game.mode != null:   # balance the people who are here; the AWAY ones go last
				var plan := _plan_with_away()
				if plan != game.mode.team_plan or why != "":
					game.mode.team_plan = plan
					if why == "":
						level = cur_map()
						why = "AWAY players"
	if why != "":   # reload once (same teams, or the AWAY plan), then start at once (begin(): switching)
		switching = true
		carry = 1 if practice else 0
		switched_from = cur_map()
		game.replay_level = level
		Net.log_line("Pre-match: the level reloads (%s)" % why)
		game.request_mode(game.mode_id)
		_lab_go()
		return
	_go_now(practice)


## A game with sides or an IT (team balance and roles care who is here).
func _role_game() -> bool:
	var ty := str(load("res://scripts/modes/lobby.gd").type_of(game.mode_id))
	if ty == "":
		ty = str(load("res://scripts/registry.gd").meta(game.mode_id).get("type", ""))
	return ty.contains("Teams") or ty == "Crews" or ty == "1 vs All"


## Teams for the people who are here (scripts/teams.gd), then the AWAY ones one by one on the smaller side.
func _plan_with_away() -> Dictionary:
	var here := {}
	for pid in Net.players:
		if not away.has(pid):
			here[pid] = Net.players[pid]
	var plan: Dictionary = load("res://scripts/teams.gd").plan_peers(here)
	for pid in away:
		var n := [0, 0]
		for q in plan:
			n[clampi(int(plan[q]), 0, 1)] += 1
		plan[pid] = 0 if n[0] <= n[1] else 1
	return plan


## AWAY (wasn't ready at the start)? Modes ask through mode.is_away().
func is_away(pid: int) -> bool:
	return away.has(pid)


## Every play tick (practice_tick): an AWAY person is back on their first input.
func _away_tick() -> void:
	for pid in away.keys():
		var i: Dictionary = game.inputs.get(pid, {})
		if int(i.get("b", 0)) != 0 or (i.get("m", Vector2.ZERO) as Vector2).length() > 0.3:
			away.erase(pid)
			Net.log_line("%s is back (was AWAY)" % str(Net.players.get(pid, {}).get("name", pid)))
			_lab_event("away_back")


func _go_now(practice: bool) -> void:
	game._state = "play"
	if practice and allowed:
		practicing = true
		practices += 1
		practice_t = float(game.mode.practice_time())
		back_t = -1.0
		back_why = ""
		ep_t = -1.0
		ep_yes.clear()
		restarts = 0
		ready.clear()
		_warned.clear()
		_it_turns = RoundMode.it_turns.duplicate()
		game.mode.practicing = true
		game.announce("PRACTICE!", true)
		Net.log_line("Practice starts (%s)" % prac_why)
	else:
		practicing = false
		if game.mode.get("quiet_go") != true:
			game.announce("GO!", true)
		Net.log_line("Round starts (%s)" % how)
	_lab_go()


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
	if not (id == game.mode_id and keeps_plan()) or store.mode_id != id:
		store.open(id, n)
	store.apply_level(game, n)


## The settled value of a settings row (mode.setting()).
func value(id: String):
	return store.value(id, humans(), cur_map())


# ------------------------------------------------------------------ practice: running, coming back

## Every play tick, after mode.server_tick. True while practice runs (the caller doesn't end the match:
## practice never ends on the mode's own win).
func practice_tick(dt: float) -> bool:
	if not away.is_empty():
		_away_tick()
	if not practicing:
		return false
	if restarting or returning or after_practice:
		return true
	practice_t -= dt
	for pid in ep_yes.keys():
		if not Net.players.has(pid):
			ep_yes.erase(pid)
	if ep_t >= 0.0:
		ep_t -= dt
		_ep_check()
		if ep_t < 0.0 and back_t < 0.0:
			ep_yes.clear()
			game.announce("Not enough votes: practice goes on")
			_lab_event("ep_fail")
	_check_warn()
	if back_t >= 0.0:
		back_t -= dt
		if back_t <= 0.0:
			_return_to_screen()
		return true
	if go_t >= 0.0:
		go_t -= dt
		if go_t <= 0.0:
			end_practice()
		return true
	if practice_t <= COUNTDOWN:
		start_now("time")
		return true
	if game.mode.is_over():
		restart_practice()
	return true


## Practice ends into the match: MATCH IN 5..1 (the host's Start match, a passed vote, the cap).
func start_now(why: String) -> void:
	if not practicing or restarting or back_t >= 0.0 or go_t >= 0.0:
		return
	go_t = COUNTDOWN
	go_why = why
	ep_t = -1.0
	ep_yes.clear()
	Net.log_line("Practice: match in %d (%s)" % [int(COUNTDOWN), why])
	_lab_event("countdown")


## The countdown ran out: the same level again, for real, same teams (begin(): after_practice).
func end_practice() -> void:
	practicing = false
	go_t = -1.0
	how = go_why
	after_practice = true
	RoundMode.it_turns = _it_turns   # (1 vs All: practice IT turns don't count)
	if game.mode != null:
		game.mode.practicing = false
	game.replay_level = str(game.mode.level_key())
	Net.log_line("Practice over (%s)" % how)
	_lab_event("over")
	game.request_mode(game.mode_id)


func _ep_vote(pid: int) -> void:
	if back_t >= 0.0 or go_t >= 0.0 or Net.is_bot(pid):
		return
	if ep_t < 0.0:
		ep_t = EPVOTE
		ep_yes.clear()
		game.announce("%s wants to START THE MATCH: %s to agree" % [Net.players[pid].name, "V / Y"], true)
		_lab_event("ep_vote")
	ep_yes[pid] = true
	_ep_check()


func _ep_check() -> void:
	var hs := humans()
	var y := 0
	for pid in hs:
		if ep_yes.has(pid):
			y += 1
	if not hs.is_empty() and y * 2 > hs.size():
		ep_t = -1.0
		start_now("vote")


## The host's Back to settings: BACK IN 3..1, then the screen.
func back_to_screen(why: String) -> void:
	if not practicing or back_t >= 0.0 or go_t >= 0.0 or restarting:
		return
	back_t = BACK_IN
	back_why = why
	ep_t = -1.0
	ep_yes.clear()
	Net.log_line("Practice: back to the pre-match (%s)" % why)
	_lab_event("back_in")


## The same level reloads with the same teams and the screen opens again (begin(): returning).
func _return_to_screen() -> void:
	practicing = false
	back_t = -1.0
	returning = true
	RoundMode.it_turns = _it_turns   # (1 vs All: practice IT turns don't count)
	if game.mode != null:
		game.mode.practicing = false
	game.replay_level = str(game.mode.level_key())
	game.request_mode(game.mode_id)


func _check_warn() -> void:
	for w in WARN:
		if practice_t <= w and not _warned.has(w):
			_warned[w] = true
			if back_t < 0.0 and go_t < 0.0 and practice_t > w - 2.0 and practice_t > COUNTDOWN:
				game.announce("PRACTICE  %d:%02d" % [w / 60, w % 60], true)
				_lab_event("warn%d" % w)


## Back to the yard from practice (game.gd _end_early): practice stops here, no screen, no match.
func abort_practice() -> void:
	practicing = false
	back_t = -1.0
	go_t = -1.0
	ep_t = -1.0
	returning = false
	after_practice = false
	restarting = false
	RoundMode.it_turns = _it_turns   # (1 vs All: practice IT turns don't count)
	if game.mode != null:
		game.mode.practicing = false
	Net.log_line("Practice: back to the yard")
	_lab_event("yard")


## The mode's own end fired during practice (and it doesn't start over by itself): reload the same level,
## practice goes on (the clock and the teams carry over).
func restart_practice() -> void:
	restarting = true
	restarts += 1
	game.replay_level = str(game.mode.level_key())
	game.announce("PRACTICE  AGAIN", true)
	Net.log_line("Practice: the match ended, again")
	game.request_mode(game.mode_id)


# ------------------------------------------------------------------ the HUD

## The HUD's "practice" entry (scripts/ui/prematch_hud.gd draws the badge, the end vote and BACK IN).
func practice_hud() -> Dictionary:
	var hs := humans()
	var y := 0
	for pid in hs:
		if ep_yes.has(pid):
			y += 1
	return {"t": maxi(ceili(practice_t), 0), "n": hs.size(), "back": ceili(back_t) if back_t >= 0.0 else -1,
		"go": ceili(go_t) if go_t >= 0.0 else -1, "why": go_why if go_t >= 0.0 else back_why,
		"ep": {"yes": ep_yes.keys(), "y": y, "t": ceili(ep_t)} if ep_t >= 0.0 else {}}


## The HUD's "prematch" entry (clients draw scripts/ui/prematch_hud.gd from it).
func hud() -> Dictionary:
	var bots: Array = roster().filter(func(pid): return Net.is_bot(pid))
	var h := {"t": maxi(ceili(clock_left()), 0), "ready": ready.keys(), "people": humans(), "bots": bots, "n": humans().size(),
		"go": ceili(go_t) if go_t >= 0.0 else -1, "why": go_why, "most": most, "pin": ceili(prac_in_t) if prac_in_t >= 0.0 else -1,
		"offer": allowed, "acting": acting_host, "take": take.keys(), "after": post_practice, "pv_used": pv_used, "auto": auto}
	if pv_t >= 0.0:
		h["pv"] = {"by": pv_by, "yes": pv_yes.keys(), "no": pv_no.keys(), "t": ceili(pv_t)}
	if not suggest.is_empty():
		h["sug"] = suggest.map(func(s): return {"pid": s.pid, "row": s.row, "value": s.value})
	if game.mode != null and not game.mode.team_plan.is_empty() and _team_game():
		var tp: Dictionary = game.mode.team_plan.duplicate()
		for pid in game.mode.teams:   # (the mode's own teams win: people who joined after the plan)
			if Net.players.has(pid):
				tp[pid] = game.mode.teams[pid]
		h["teams"] = tp
	if maps.active():
		h["maps"] = maps.hud(humans(), cur_map())
	h["set"] = store.hud(humans(), cur_map())
	return h


func _team_game() -> bool:
	var ty := str(load("res://scripts/modes/lobby.gd").type_of(game.mode_id))
	return ty.contains("Teams") or ty == "Crews"


# ------------------------------------------------------------------ labs: --lab=prematch_* (lab.sh)
const MapVoteLab = preload("res://scripts/map_vote_lab.gd")
const PracticeLab = preload("res://scripts/practice_lab.gd")
const SettingsLab = preload("res://scripts/prematch_settings_lab.gd")
const FlowLab = preload("res://scripts/prematch_lab.gd")
var lab = null


func lab_tick(dt: float) -> void:
	if not Net.lab.begins_with("prematch"):
		return
	if lab == null:
		if Net.lab.begins_with("prematch_settings"):
			lab = SettingsLab.new(self)   # the settings labs: scripts/prematch_settings_lab.gd
		elif Net.lab.begins_with("prematch_map"):
			lab = MapVoteLab.new(self)   # the map vote's labs: scripts/map_vote_lab.gd
		elif Net.lab.begins_with("prematch_sentai"):   # SENTAI: practice -> the screen -> the real match with real clients
			lab = load("res://games/sentai/practice_lab.gd").new(self)
		elif PracticeLab.handles(Net.lab):
			lab = PracticeLab.new(self)   # the practice warm-up's labs: scripts/practice_lab.gd
		else:
			lab = FlowLab.new(self)   # the screen's flow: scripts/prematch_lab.gd
	lab.tick(dt)


## The screen just ended (_go): a switch is on its way, or the match / practice started.
func _lab_go() -> void:
	if lab != null and lab.has_method("went"):
		lab.went()
	_lab_event("go")


## A moment (labs): "go", "countdown", "cancel", "cd_restart", "hold", "most", "most_off", "practice_in",
## "pvote", "pvote_fail", "back_in", "back", "ep_vote", "ep_fail", "over", "restart", "warn60", "warn10", "yard",
## "acting", "refit", "away_back".
func _lab_event(what: String) -> void:
	if lab != null and lab.has_method("event"):
		lab.event(what)
