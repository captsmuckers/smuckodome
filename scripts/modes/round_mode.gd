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
##
## Formats (META.type): "Free-for-all" (a player wins rounds), "Teams" (RED/BLUE; the whole team
## wins the round), "1 vs All" (it_ids() rotate every round; with 7+ players two are IT).

const ROUNDS := 3
const COUNTDOWN := 3.0
const POST := 3.0

var round_time := 60.0       # seconds per round (set in _init)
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
		if round_points[pid] == best and best > 0:
			out.append(pid)
	return out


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
	_last_winners = winners
	if Net.lab == "smoke":
		_smoke.rounds = round_n
		_smoke.round_winners.append(winners.size())
	for pid in winners:
		round_wins[pid] = round_wins.get(pid, 0) + 1
	if format() == "Teams" and not winners.is_empty():
		team_wins[team_of(winners[0])] += 1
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


func _next_round() -> void:
	round_n += 1
	round_points.clear()
	_last_winners = []
	if format() == "1 vs All":
		_pick_its()
	var i := 0
	for p in players():
		respawn(p, round_spawn(p.peer_id, i) + Vector3.UP * 0.5)
		i += 1
	setup_round(round_n)
	round_left = round_time
	phase = "countdown"
	_phase_t = COUNTDOWN
	game.announce(round_banner() + ("   IT: " + _names(_its) if not _its.is_empty() else ""), true)


func _pick_its() -> void:
	var ids := everyone()
	var want := 2 if ids.size() >= 7 else 1
	var fresh: Array = []
	for pid in ids:
		if not _was_it.has(pid):
			fresh.append(pid)
	if fresh.size() < want:
		_was_it.clear()
		fresh = ids.duplicate()
	fresh.shuffle()
	_its = fresh.slice(0, mini(want, fresh.size()))
	_was_it.append_array(_its)


func server_tick(dt: float) -> void:
	_drive_bots(dt)
	_phase_t -= dt
	match phase:
		"countdown":
			if _phase_t <= 0.0:
				phase = "play"
				game.announce("GO!", true)
		"play":
			round_left -= dt
			round_tick(dt)
			if phase == "play" and round_left <= 0.0:
				end_round(timeout_winners())
		"post":
			if _phase_t <= 0.0:
				if _match_decided():
					phase = "done"
				else:
					_next_round()


func _match_decided() -> bool:
	if round_n >= ROUNDS:
		return true
	if format() == "1 vs All":
		return false   # everyone gets a turn at being IT
	if format() == "Teams":
		return team_wins.max() >= 2
	return not round_wins.is_empty() and round_wins.values().max() >= 2


func is_over() -> bool:
	return phase == "done"


func match_winners() -> Array:
	if format() == "Teams":
		if team_wins[0] == team_wins[1]:
			return []
		return team_ids(0 if team_wins[0] > team_wins[1] else 1)
	if round_wins.is_empty():
		return []
	var best: int = round_wins.values().max()
	var out: Array = []
	for pid in round_wins:
		if round_wins[pid] == best:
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
		lines.append("WINNER: %s  (%d round%s)" % [_names(w), round_wins[w[0]], "" if round_wins[w[0]] == 1 else "s"])
	note_all(w, "%s winner" % title.capitalize())
	if format() != "Teams" and round_wins.size() > 1:
		lines.append("")
		lines.append_array(ranking(round_wins, "%d"))
	var extra := extra_results()
	if not extra.is_empty():
		lines.append("")
		lines.append_array(extra)
	return "\n".join(PackedStringArray(lines))


## Extra lines for the results screen (awards: award(lines, dict, "Title: %s (%d)")).
func extra_results() -> Array:
	return []


func hud() -> Dictionary:
	var lines: Array = ["ROUND %d of %d" % [maxi(round_n, 1), ROUNDS]]
	if format() == "Teams":
		lines.append("RED %d   BLUE %d" % team_wins)
	elif not round_wins.is_empty():
		var parts: Array = []
		for pid in round_wins:
			parts.append("%s %d" % [pname_of(pid), round_wins[pid]])
		lines.append("Rounds: " + "  ".join(PackedStringArray(parts)))
	if not _its.is_empty():
		lines.append("IT: " + _names(_its))
	lines.append_array(round_lines())
	var center := ""
	if phase == "countdown":
		center = "ROUND %d  ·  %d" % [round_n, ceili(_phase_t)]
	# (post phase: the result is already the big announcement; repeating it here showed it twice)
	return {"title": title, "timer": round_left if phase == "play" else -1.0, "lines": lines, "center": center}


func _round_result_text() -> String:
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
	if phase == "done" or (phase == "post" and _phase_t <= dt and _match_decided()):
		_smoke["winners"] = match_winners().size()
		_smoke["t"] = snappedf(_bot_t, 0.1)
		_smoke["results_chars"] = results_text().length()
		print("LAB smoke %s" % JSON.stringify(_smoke))
		_bots.clear()
		game.get_tree().quit()
	elif _bot_t > ROUNDS * (round_time + COUNTDOWN + POST) + 30.0:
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
	return "round %d/%d, phase %s, %.1f s left, round points %s, it %s" % [round_n, ROUNDS, phase, round_left,
		str(round_points.get(p.peer_id, 0)), str(is_it(p.peer_id))]
