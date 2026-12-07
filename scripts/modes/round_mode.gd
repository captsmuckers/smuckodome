extends "res://scripts/modes/mode.gd"
## Base for short best-of-3 mini-games (add-on games in games/<id>/ usually extend this).
## It runs the rounds: banner, countdown, timer, round winners, match winner, HUD, results and
## awards. The game only says what happens inside a round.
##
## Override (all optional except round_tick):
##   setup_round(n)          reset the level for round n (1..ROUNDS); players were just respawned
##   round_tick(dt)          the game; call end_round([winner peer ids]) once the round is decided
##   timeout_winners()       who wins when the clock runs out (default: highest round_points)
##   round_spawn(pid, i)     where a player starts each round (default: spawn_point)
##   round_lines()           extra HUD lines (scores, who's IT...)
##   round_banner()          the banner as a round starts (default "ROUND n")
##   bot_input(pid, t)       what a test bot presses ({"m": Vector2, "b": int}); default random
##   overtime_begin(tied)    FFA: the clock ran out with 2+ timeout_winners(). Return true if your game runs
##                           its own sudden-death phase (raise the water, shrink the ring...): the round goes
##                           on with `overtime` true and no clock until one of `tied` is left (alive_ids()),
##                           you call end_round, or OVERTIME_MAX passes. Default false: overtime_pick decides.
##   overtime_pick(tied)     the generic tie-break: [the one of `tied` closest to overtime_center()]
##   overtime_center()       the middle of the arena for overtime_pick (default spawn_center)
##   recompute_target()      optional: a player left; resize targets/quotas sized for the old head count
##   bench_spot(p)           where a player sitting out goes (mid-round joiner, not in a sudden-death round);
##                           default null = stays where they are (they're flagged eliminated + benched)
##   practice_reset()        practice warm-up (mode.practicing): the match was decided and starts over at round 1;
##                           reset any match-long state of your own here (scores and rounds are already cleared)
##   freeze_in_countdown(pid) whether this player is frozen during the round countdown (default
##                           countdown_freeze; hide-and-seek games return is_it(pid) so hiders can hide)
##
## Formats (META.type): "Free-for-all" (a player wins rounds), "Teams" (RED/BLUE; the whole team
## wins the round), "1 vs All" (it_ids() rotate every round; with 8+ players two are IT; scores points:
## a crowd win = 1 to each winner, an IT win = IT_WIN_POINTS to each IT + 1 to each helper who made a
## tag (call credit_helper(pid))). Who's been IT is remembered for the whole session (it_turns).
##
## Pre-match settings (docs/designs/prematch_screen.md 4.2), opt in from META "settings":
##   {"use": "rounds"}  ROUNDS: round_count() replaces ROUNDS (best of N for FFA / Teams: a majority ends it early;
##                      1 vs All plays all N). Without the row a game plays ROUNDS (3), as before.
##   {"use": "it"}      IT (1 vs All): FAIR TURNS (fewest turns first, the default) or RANDOM. Round 1's IT is picked
##                      when the level loads, so the row is "applies": "level" (a change reloads the level).
##   {"use": "level"}   LEVEL (procgen games): build from level_seed_for(prefix, opts) instead of LevelSeed.pick.
## The <id>_settings lab (scripts/modes/round_settings_lab.gd) proves each non-default value changes the game.
##
## Ties: a FFA match tied on round wins after the last round (or a Teams series level, 1-1 or 0-0) plays ONE
## sudden-death round (`sudden_death` true, round_n = ROUNDS + 1, SUDDEN_DEATH_TIME of round_time). FFA: only
## the tied players play; everyone else sits out (benched). Still tied: FFA shares, Teams draws. tie_round =
## false turns it off.
##
## Who's in the round: everyone() / alive_ids() / crowd_ids() only list players in this round (in_round(pid)).
## Someone who joins during play (or a player not in a sudden-death round) is benched until the next round:
## p.eliminated and p.benched are set (benched slaps don't knock or shove players) and bench_spot(p) is
## used. Use everyone() rather than players() for anything that counts players (targets, chairs, alive).

const ROUNDS := 3              # the default round count; a game with a ROUNDS setting row: round_count()
const COUNTDOWN := 3.0
const POST := 3.0
const SUDDEN_DEATH_TIME := 0.6   # the tie-break round lasts this share of round_time
const OVERTIME_MAX := 20.0       # a game's own overtime phase gets this long before overtime_pick decides
const IT_WIN_POINTS := 2         # 1 vs All: points for each IT when the IT wins the round
const HELPER_POINTS := 1         # 1 vs All: points for each helper who made a tag when the IT wins
const TWO_ITS_FROM := 8          # 1 vs All: this many players or more = two ITs

## 1 vs All: rounds each player (by name, so a rejoin keeps it) has been IT this session, all games.
static var it_turns := {}

var round_time := 60.0       # seconds per round (set in _init)
var quiet_go := false        # opt-in: no "GO!" banner when a round starts (The Floor Is Lava: no on-screen text)
var round_n := 0             # 1..ROUNDS
var round_left := 0.0
var round_wins := {}         # peer -> rounds won
var team_wins := [0, 0]      # Teams format
var round_points := {}       # peer -> points this round (cleared every round); timeout_winners uses it
var phase := "countdown"     # countdown, play, post, done
var _phase_t := 0.0
var _last_winners: Array = []
var _its: Array = []         # 1 vs All: who's IT this round
var _was_it: Array = []
var _bots: Array = []        # smoke-test bots
var countdown_freeze := true # players frozen (no move, jump, grab, slap) during the round countdown
var tie_round := true        # tied FFA match / level Teams series: one sudden-death round
var sudden_death := false    # this round is the tie-break round
var overtime := false        # the clock ran out on a FFA tie and the game's overtime phase is running
var overtime_t := 0.0
var _sd_played := false
var _sd_tied: Array = []     # FFA: who plays the sudden-death round
var _ot_tied: Array = []     # overtime: the tied players
var _round_ids := {}         # peer -> true: playing this round
var _roster_built := false   # (a game that never runs _next_round or a countdown: everyone is in)
var _benched := {}           # peer -> true: we benched them (sitting this round out)
var _helper_tags := {}       # 1 vs All: peer -> tags made as a helper this round (credit_helper)
const RoundLab = preload("res://scripts/modes/round_lab.gd")
var _rlab = null             # lab.sh round_* / knock_immune (scripts/modes/round_lab.gd)
var _setlab = null           # <id>_settings (scripts/modes/round_settings_lab.gd)
var lab_quiet := false       # (labs) the game's round_tick doesn't run; the lab ends the rounds
var _lab_tw = null           # (labs) what timeout_winners() says
var _lab_joiners := {}       # (labs) bots that join like people (benched mid-round)


func _meta() -> Dictionary:
	var s = get_script()
	var m = s.get_script_constant_map().get("META") if s != null else null
	return m if m is Dictionary else {}


func format() -> String:
	return str(_meta().get("type", "Free-for-all"))


func _init() -> void:
	title = str(_meta().get("name", title))


## Games that override _init() without super() skipped the line above and showed "MODE" on the HUD.
## _notification runs at every level of the script hierarchy, so this catches them.
func _notification(what: int) -> void:
	if what == NOTIFICATION_PARENTED and title == "MODE":
		title = str(_meta().get("name", title))


# ------------------------------------------------------------------ hooks (override these)

func setup_round(_n: int) -> void:
	pass


func round_tick(_dt: float) -> void:
	pass


func timeout_winners() -> Array:
	if format() == "1 vs All":
		return crowd_ids()   # the IT has to *win*; surviving the clock is the crowd's win
	if round_points.is_empty():
		return []
	var best: float = round_points.values().max()
	if format() == "Teams":
		var tp := [0.0, 0.0]
		for pid in round_points:
			tp[team_of(pid)] += round_points[pid]
		if tp[0] == tp[1]:
			return []
		return team_ids(0 if tp[0] > tp[1] else 1)
	var out: Array = []
	for pid in round_points:
		if round_points[pid] == best and best > 0 and in_round(pid) and _live(pid):
			out.append(pid)
	return out


## FFA timeout tie: return true to run your own sudden-death phase (see the header). Default: no phase.
func overtime_begin(_tied: Array) -> bool:
	return false


## The generic tie-break: the tied player standing closest to overtime_center().
func overtime_pick(tied: Array) -> Array:
	var best := 0
	var bd := INF
	var c := overtime_center()
	for pid in tied:
		var p = game.players_by_peer.get(pid)
		if p == null or not is_instance_valid(p):
			continue
		var d: float = Vector2(p.global_position.x - c.x, p.global_position.z - c.z).length()
		if d < bd:
			bd = d
			best = pid
	return [best] if best != 0 else []


func overtime_center() -> Vector3:
	return spawn_center


## Where a benched player waits (null = where they are).
func bench_spot(_p):
	return null


func freeze_in_countdown(_pid: int) -> bool:
	return countdown_freeze


func round_spawn(pid: int, i: int) -> Vector3:
	return spawn_point(pid, i)


func round_lines() -> Array:
	return []


## The big banner as round n starts (default "ROUND 2"; a game with stages can name the stage too).
func round_banner() -> String:
	return "ROUND %d" % round_n


func bot_input(_pid: int, t: float) -> Dictionary:
	var a := t * 0.7 + _pid
	return {"m": Vector2(cos(a), sin(a)), "b": (1 if fmod(t, 2.0) < 0.1 else 0) | (2 if fmod(t, 3.0) < 1.5 else 0) | (4 if fmod(t, 1.7) < 0.1 else 0)}


# ------------------------------------------------------------------ helpers for games

## Ends the current round. winners: peer ids (empty = nobody / draw).
func end_round(winners: Array) -> void:
	if phase != "play":
		return
	winners = winners.filter(func(pid): return _live(pid) and in_round(pid))
	_last_winners = winners
	if Net.lab == "smoke":
		_smoke.rounds = round_n
		_smoke.round_winners.append(winners.size())
	var one_v_all := format() == "1 vs All"
	var it_won := one_v_all and not winners.is_empty() and is_it(winners[0])
	for pid in winners:
		round_wins[pid] = round_wins.get(pid, 0) + (IT_WIN_POINTS if one_v_all and is_it(pid) else 1)
	if it_won:
		for pid in _helper_tags:
			if not winners.has(pid) and not is_it(pid) and _live(pid):
				round_wins[pid] = round_wins.get(pid, 0) + HELPER_POINTS
	if format() == "Teams" and not winners.is_empty():
		team_wins[team_of(winners[0])] += 1
	overtime = false
	game.announce(_round_result_text(), true)
	phase = "post"
	_phase_t = POST


func add_points(pid: int, n: float) -> void:
	round_points[pid] = round_points.get(pid, 0.0) + n
	bump(match_points, pid, n)   # (MVP tie-break, mode.gd match_pay)


## MVP (mode.gd match_pay): equal award points are split by points over the whole match.
var match_points := {}


func mvp_tiebreak() -> Dictionary:
	return match_points if not match_points.is_empty() else super()


## 1 vs All: a crowd member working for the IT (caught, turned...) made a tag this round. If the IT wins the
## round, each helper with a tag scores HELPER_POINTS.
func credit_helper(pid: int) -> void:
	_helper_tags[pid] = int(_helper_tags.get(pid, 0)) + 1


## Playing this round (not a mid-round joiner, not sitting out a sudden-death round).
func in_round(pid: int) -> bool:
	return not _roster_built or _round_ids.has(pid) or (not sudden_death and (phase == "countdown" or not _joins(pid)))


## Joiners who get benched are people (Net.players). Bots a game spawns itself mid-round (filler bots,
## lab bots) are the game's business and play at once (except outside a sudden-death round).
func _joins(pid: int) -> bool:
	return Net.players.has(pid) or _lab_joiners.has(pid)


## Everyone playing this round (mode.everyone() minus the benched).
func everyone() -> Array:
	var out: Array = []
	for pid in super():
		if in_round(pid):
			out.append(pid)
	return out


## Sitting this round out (joined mid-round / not in the sudden-death round).
func benched_ids() -> Array:
	return _benched.keys()


func _live(pid: int) -> bool:
	return game.players_by_peer.has(pid)


func it_ids() -> Array:
	return _its


func is_it(pid: int) -> bool:
	return _its.has(pid)


func crowd_ids() -> Array:
	var out: Array = []
	for pid in everyone():
		if not _its.has(pid):
			out.append(pid)
	return out


func alive_ids() -> Array:
	return everyone()


## Out of the round (not in alive_ids) = ghost voice, while the round runs and just after it.
func voice_fx(pid: int) -> String:
	if phase in ["play", "post"] and everyone().has(pid) and not alive_ids().has(pid):
		return "ghost"
	return super(pid)


# ------------------------------------------------------------------ the round machine

func spawn_data(pid: int) -> Dictionary:
	return team_spawn_data(pid) if format() == "Teams" else {}


func server_start() -> void:
	if Net.short_rounds:
		round_time = minf(round_time, 12.0)
	if Net.lab == "smoke":
		_spawn_bots()
	_next_round()


## A player left: forget them everywhere the machine keeps ids, then let the game resize its targets.
## (_its keeps them: games check who's present with their own _present_its().)
func on_player_left(pid: int) -> void:
	round_points.erase(pid)
	round_wins.erase(pid)
	_round_ids.erase(pid)
	_benched.erase(pid)
	_helper_tags.erase(pid)
	_sd_tied.erase(pid)
	_ot_tied.erase(pid)
	_last_winners.erase(pid)
	if has_method("recompute_target"):
		call("recompute_target")


func _next_round() -> void:
	if round_n == 0 and _rlab == null and (Net.lab.begins_with("round_") or Net.lab == "knock_immune"):
		_rlab = RoundLab.new(self)
		_rlab.start()
	round_n += 1
	round_points.clear()
	_helper_tags.clear()
	_last_winners = []
	overtime = false
	# Who plays: everyone here (a sudden-death round: only the tied players, FFA).
	_round_ids.clear()
	_roster_built = true
	for pid in super.everyone():
		if not (sudden_death and format() == "Free-for-all") or _sd_tied.has(pid):
			_round_ids[pid] = true
	for pid in _benched:
		var b = game.players_by_peer.get(pid)
		if b != null and is_instance_valid(b):
			b.eliminated = false
			b.benched = false
	_benched.clear()
	if format() == "1 vs All" and not sudden_death:
		_pick_its()
	var i := 0
	for p in players():
		respawn(p, round_spawn(p.peer_id, i) + Vector3.UP * 0.5)
		i += 1
	setup_round(round_n)
	round_left = round_time * (SUDDEN_DEATH_TIME if sudden_death else 1.0)
	phase = "countdown"
	_phase_t = COUNTDOWN
	_bench_tick()
	if sudden_death:
		game.announce("SUDDEN DEATH" + ("   " + _names(_sd_tied) if format() == "Free-for-all" else ""), true)
	else:
		game.announce(round_banner() + ("   IT: " + _names(_its) if not _its.is_empty() else ""), true)


func _it_key(pid: int) -> String:
	return str(Net.players[pid].name) if Net.players.has(pid) else "#%d" % pid


## Fewest turns as IT this session first (it_turns), random among equals; AWAY people last (scripts/prematch.gd).
## The IT setting RANDOM: any order (AWAY people still last).
func _pick_its() -> void:
	var ids := _it_order(everyone())
	var want := 2 if ids.size() >= TWO_ITS_FROM else 1
	_its = ids.slice(0, mini(want, ids.size()))
	_was_it.append_array(_its)
	for pid in _its:
		var k := _it_key(pid)
		it_turns[k] = int(it_turns.get(k, 0)) + 1


## Who'd be IT first, in order (_pick_its; the settings lab).
func _it_order(ids: Array) -> Array:
	ids = ids.duplicate()
	ids.shuffle()
	var fair := str(setting("it")) != "random"
	ids.sort_custom(func(a, b): return _it_rank(a, fair) < _it_rank(b, fair))
	return ids


func _it_rank(pid: int, fair: bool) -> int:
	return (int(it_turns.get(_it_key(pid), 0)) if fair else 0) + (1000 if is_away(pid) else 0)


## How many rounds this match: the ROUNDS setting where the game has the row, else ROUNDS.
func round_count() -> int:
	var v = setting("rounds")
	return maxi(int(v), 1) if v != null else ROUNDS


## Round wins that take the match early (FFA / Teams): a majority of round_count() (2 of 3, 3 of 5, 1 of 1).
func wins_needed() -> int:
	return round_count() / 2 + 1


## The LEVEL setting (procgen games): the seed to build, server side. A typed seed or CLASSIC wins; GENERATED
## falls through to LevelSeed.pick (a practice round's level again, the command line, labs' classic level, else a
## random seed), except that a level loaded as CLASSIC and switched to GENERATED on the screen gets a new one.
func level_seed_for(prefix: String, opts := {}) -> int:
	var LS = preload("res://scripts/procgen/level_seed.gd")
	var v = setting("level")
	if v != null and int(v) >= 0:
		return int(v)
	if v != null and Net.lab == "" and game != null and str(game.replay_level) == prefix + ":0" and LS.forced(prefix) < 0:
		return preload("res://scripts/procgen/seeded.gd").random_seed()
	return LS.pick(game, prefix, opts)


## Bench anyone here who isn't in the round (joined mid-round); freeze for the countdown.
func _bench_tick() -> void:
	var fz := phase == "countdown"
	for p in players():
		var pid: int = p.peer_id
		p.frozen = fz and freeze_in_countdown(pid)
		if _benched.has(pid) and in_round(pid):
			_benched.erase(pid)   # (a game that runs its own _next_round: the countdown lets them back in)
			p.eliminated = false
			p.benched = false
		elif not in_round(pid) and not _benched.has(pid):
			_benched[pid] = true
			p.eliminated = true
			p.benched = true
			var at = bench_spot(p)
			if at != null:
				respawn(p, at)


func server_tick(dt: float) -> void:
	_drive_bots(dt)
	if _rlab != null:
		_rlab.tick(dt)
	if _setlab == null and Net.lab != "" and Net.lab == str(_meta().get("id", "")) + "_settings":
		_setlab = load("res://scripts/modes/round_settings_lab.gd").new(self)
	if _setlab != null:
		_setlab.tick(dt)
	_phase_t -= dt
	match phase:
		"countdown":
			if _phase_t <= 0.0:
				phase = "play"
				if not sudden_death:
					_roster_built = true
					for pid in super.everyone():
						_round_ids[pid] = true   # whoever joined during the countdown plays
				if not quiet_go:
					game.announce("GO!", true)
		"play":
			if not overtime:
				round_left -= dt
			if not lab_quiet:
				round_tick(dt)
			if phase == "play":
				if overtime:
					_overtime_tick(dt)
				elif round_left <= 0.0:
					round_left = 0.0
					_timeout()
		"post":
			if _phase_t <= 0.0:
				if _match_decided():
					if practicing:
						_practice_again()   # (practice: the match "win" starts it over, scripts/prematch.gd)
					elif _wants_tie_round():
						_start_sudden_death()
					else:
						phase = "done"
						if _rlab != null:
							_rlab.tick(0.0)   # (the game stops ticking a finished mode: let the lab see "done")
				else:
					_next_round()
	_bench_tick()


## The clock ran out. FFA with 2+ winners: no shared round; the game's overtime phase or overtime_pick.
func _timeout() -> void:
	var w: Array = timeout_winners() if _lab_tw == null else _lab_tw
	w = w.filter(func(pid): return _live(pid) and in_round(pid))
	if format() != "Free-for-all" or w.size() < 2:
		end_round(w)
		return
	_ot_tied = w
	if overtime_begin(w):
		overtime = true
		overtime_t = 0.0
		game.announce("OVERTIME", true)
	else:
		end_round(overtime_pick(w))


func _overtime_tick(dt: float) -> void:
	overtime_t += dt
	var alive := alive_ids()
	var left: Array = _ot_tied.filter(func(pid): return alive.has(pid) and _live(pid))
	if left.size() == 1:
		end_round(left)
	elif left.is_empty() or overtime_t >= OVERTIME_MAX:
		end_round(overtime_pick(_ot_tied if left.is_empty() else left))


## After the last round: a tie that should be played off?
func _wants_tie_round() -> bool:
	if not tie_round or _sd_played:
		return false
	if format() == "Free-for-all":
		return _tied_for_first().size() >= 2
	if format() == "Teams":
		return match_winners().is_empty() and not team_ids(0).is_empty() and not team_ids(1).is_empty()
	return false


## FFA: who shares the lead (nobody won a round: everyone playing).
func _tied_for_first() -> Array:
	var w := match_winners()
	if w.is_empty() and _connected_wins().is_empty():
		w = super.everyone()
	return w


func _start_sudden_death() -> void:
	_sd_played = true
	sudden_death = true
	_sd_tied = _tied_for_first() if format() == "Free-for-all" else []
	if Net.lab == "smoke":
		_smoke["sudden_death"] = _sd_tied.size() if format() == "Free-for-all" else 2
	_next_round()


func _connected_wins() -> Dictionary:
	var d := {}
	for pid in round_wins:
		if _live(pid):
			d[pid] = round_wins[pid]
	return d


func _match_decided() -> bool:
	if round_n >= round_count():
		return true
	if format() == "1 vs All":
		return false   # everyone gets a turn at being IT
	if format() == "Teams":
		return team_wins.max() >= wins_needed()
	return not round_wins.is_empty() and round_wins.values().max() >= wins_needed()


func is_over() -> bool:
	return phase == "done"


## Practice (scripts/prematch.gd): a decided match starts over at round 1 (no sudden death, scores cleared).
## A game with its own match-long state resets it in practice_reset().
func _practice_again() -> void:
	round_n = 0
	round_wins.clear()
	team_wins = [0, 0]
	match_points.clear()
	sudden_death = false
	_sd_played = false
	_sd_tied = []
	practice_reset()
	_next_round()


func practice_reset() -> void:
	pass


func match_winners() -> Array:
	if format() == "Teams":
		if team_wins[0] == team_wins[1]:
			return []
		return team_ids(0 if team_wins[0] > team_wins[1] else 1)
	var wins := _connected_wins()
	if wins.is_empty():
		# Nobody won a round, not even the sudden-death round: the tied players share it.
		return _sd_tied.filter(func(pid): return _live(pid)) if sudden_death else []
	var best: int = wins.values().max()
	var out: Array = []
	for pid in wins:
		if wins[pid] == best:
			out.append(pid)
	return out


func results_text() -> String:
	var w := match_winners()
	var lines: Array = []
	if format() == "Teams":
		lines.append("%s WINS  %d - %d" % [TEAM_NAMES[team_of(w[0])], team_wins.max(), team_wins.min()] if not w.is_empty() else "DRAW  %d - %d" % team_wins)
	elif w.is_empty():
		lines.append("Nobody won. Impressive.")
	else:
		var n: int = round_wins.get(w[0], 0)
		var unit := "point" if format() == "1 vs All" else "round"
		lines.append("WINNER: %s  (%d %s%s)" % [_names(w), n, unit, "" if n == 1 else "s"])
	note_all(w, "%s winner" % title.capitalize())
	if format() != "Teams" and _connected_wins().size() > 1:
		lines.append("")
		lines.append_array(ranking(_connected_wins(), "%d"))
	var extra := extra_results()
	if not extra.is_empty():
		lines.append("")
		lines.append_array(extra)
	return "\n".join(PackedStringArray(lines))


## Extra lines for the results screen (awards: award(lines, dict, "Title: %s (%d)")).
func extra_results() -> Array:
	return []


## The results card (scripts/results.gd): rounds won (1 vs All: points), RED - BLUE rounds in Teams.
func results_rank() -> Dictionary:
	return _connected_wins()


func results_unit() -> String:
	return "PTS" if format() == "1 vs All" else "ROUNDS"


func team_score() -> Array:
	return team_wins.duplicate() if format() == "Teams" else []


func hud() -> Dictionary:
	var lines: Array = ["SUDDEN DEATH" if sudden_death else "ROUND %d of %d" % [maxi(round_n, 1), round_count()]]
	if format() == "Teams":
		lines.append("RED %d   BLUE %d" % team_wins)
	elif not _connected_wins().is_empty():
		var parts: Array = []
		var wins := _connected_wins()
		for pid in wins:
			parts.append("%s %d" % [pname_of(pid), wins[pid]])
		lines.append(("Points: " if format() == "1 vs All" else "Rounds: ") + "  ".join(PackedStringArray(parts)))
	if not _its.is_empty():
		lines.append("IT: " + _names(_its))
	lines.append_array(round_lines())
	var center := ""
	if phase == "countdown":
		center = "%s  ·  %d" % ["SUDDEN DEATH" if sudden_death else "ROUND %d" % round_n, ceili(_phase_t)]
	elif overtime:
		center = "OVERTIME"
	# (post phase: the result is already the big announcement; repeating it here showed it twice)
	return {"title": title, "timer": round_left if phase == "play" else -1.0, "lines": lines, "center": center}


func _round_result_text() -> String:
	if sudden_death and not _last_winners.is_empty() and format() != "Teams":
		return "SUDDEN DEATH: %s" % _names(_last_winners)
	if _last_winners.is_empty():
		return "Round %d: nobody wins" % round_n
	if format() == "Teams":
		return "Round %d: %s" % [round_n, TEAM_NAMES[team_of(_last_winners[0])]]
	if format() == "1 vs All":
		return "Round %d: %s" % [round_n, "IT wins!" if _its.has(_last_winners[0]) else "the crowd wins!"]
	return "Round %d: %s" % [round_n, _names(_last_winners)]


func _names(ids: Array) -> String:
	var n: Array = []
	for pid in ids:
		n.append(pname_of(pid))
	return ", ".join(PackedStringArray(n))


# ------------------------------------------------------------------ smoke test (tools/check_game.sh)
## --lab=smoke: three bots join, everyone presses things for the whole match, and the match must end.

var _bot_t := 0.0
var _smoke := {"rounds": 0, "round_winners": []}


func _spawn_bots() -> void:
	for k in 3:
		var pid := 900 + k
		var d := spawn_data(pid)
		d.merge({"peer": pid, "name": "Bot%d" % k, "color": Color.from_hsv(k * 0.27, 0.6, 0.9)})
		game.spawn("player", spawn_point(pid, k + 1) + Vector3.UP, d)
		_bots.append(pid)


func _drive_bots(dt: float) -> void:
	if _bots.is_empty():
		return
	_bot_t += dt
	for pid in _bots:
		game.inputs[pid] = bot_input(pid, _bot_t)
	game.inputs[1] = bot_input(1, _bot_t)
	if phase == "done" or (phase == "post" and _phase_t <= dt and _match_decided() and not _wants_tie_round()):
		_smoke["winners"] = match_winners().size()
		_smoke["t"] = snappedf(_bot_t, 0.1)
		if format() == "Free-for-all" and (int(_smoke.winners) == 0 or int(_smoke.winners) > 2):
			_smoke["FAIL"] = "the match ended with %d winners (FFA: 1 or 2)" % int(_smoke.winners)
		_smoke["results_chars"] = results_text().length()
		print("LAB smoke %s" % JSON.stringify(_smoke))
		_bots.clear()
		game.get_tree().quit()
	elif _bot_t > (round_count() + 1) * (round_time + COUNTDOWN + POST) + OVERTIME_MAX + 30.0:
		print("LAB smoke FAIL: the match never ended (%.0f s)" % _bot_t)
		_bots.clear()
		game.get_tree().quit()


# ------------------------------------------------------------------ unstuck (mode.gd, scripts/bugs.gd)
## Round games: back to where you start the round (round_spawn), on solid floor.
func unstuck_point(p) -> Vector3:
	var idx := maxi(0, Net.players.keys().find(p.peer_id))
	var cands: Array = []
	for i in 8:
		cands.append(round_spawn(p.peer_id, (idx + i) % 12))
	return safe_spot(p, cands)


func debug_summary(p) -> String:
	return "round %d/%d, phase %s, %.1f s left, round points %s, it %s" % [round_n, round_count(), phase, round_left,
		str(round_points.get(p.peer_id, 0)), str(is_it(p.peer_id))]
