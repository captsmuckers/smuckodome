extends RefCounted
## <id>_settings labs for round_mode games (META "labs"; bumper's is in lab.sh): every pre-match settings row the
## game declares (META "settings", docs/designs/prematch_screen.md 4.2) changes the game when it isn't the default.
## Started by round_mode._next_round when Net.lab == "<META id>_settings". Prints "LAB <name> {...}" ("FAIL" on
## a problem). The values go into the server's settings store (game.prematch.store), which mode.setting() reads.
##   ROUNDS  default 3; ONE ROUND: a won round ends the match; BEST OF 5: 2 wins (FFA / Teams) or 3 rounds
##           (1 vs All) don't, and the HUD round line (if the game shows one) says "of 5".
##   IT      FAIR TURNS: the one with the fewest IT turns is always first; RANDOM: someone else comes first too.
##   LEVEL, DIFFICULTY, ROUND TIME (rows that apply when the level loads): the lab sets SEED 4242 / HARD / the
##           longest time and reloads the mode the way the pre-match does (prematch.switching); the reloaded game
##           built seed 4242, a bigger Big Rick, a longer clock.

const S = preload("res://scripts/prematch_settings.gd")
const META_KEY := "_round_settings_lab"   # (game meta: what stage 0 saw, kept across the reload)
const SEED := 4242

var rm
var game
var t := 0.0
var m := {}
var fails: Array = []
var _done := false


func _init(mode) -> void:
	rm = mode
	game = mode.game


func tick(dt: float) -> void:
	t += dt
	if _done or t < 0.5:
		return
	_done = true
	if game.has_meta(META_KEY):
		_after_reload(game.get_meta(META_KEY))
	else:
		_first()


func _id() -> String:
	return str(game.mode_id)


func _store():
	return game.prematch.store


func _put(id: String, v) -> void:
	_store().values[id] = v


func _check(what: String, ok: bool, got = null) -> void:
	m[what] = ok if got == null else got
	if not ok:
		fails.append("%s (got %s)" % [what, str(got)])


func _rows() -> Array:
	return S.schema(_id()).map(func(r): return str(r.id))


func _first() -> void:
	var rows := _rows()
	m["rows"] = ",".join(PackedStringArray(rows))
	if rows.has("rounds"):
		_rounds()
	if rows.has("it"):
		_it()
	var later := {}
	if rows.has("level"):
		_put("level", SEED)
		later["level"] = SEED
	if rows.has("difficulty"):
		later["total"] = float(rm.get("total"))
		_put("difficulty", "hard")
		later["difficulty"] = "hard"
	if rows.has("round_time"):
		var r := S.row(_id(), "round_time")
		var top = r.choices[-1][0]
		later["round_time0"] = rm.round_time
		_put("round_time", top)
		later["round_time"] = top
	if later.is_empty():
		_finish()
		return
	# The pre-match's level reload (scripts/prematch.gd): same settings, the mode builds again.
	later["_m"] = m.duplicate()
	later["_fails"] = fails.duplicate()
	game.set_meta(META_KEY, later)
	game.prematch.switching = true
	game.request_mode(_id())


func _rounds() -> void:
	_check("rounds_default", rm.round_count() == 3, rm.round_count())
	var keep := [rm.round_n, rm.round_wins.duplicate(), rm.team_wins.duplicate(), rm.sudden_death]
	var one_v_all: bool = rm.format() == "1 vs All"
	rm.sudden_death = false
	# The state after round 2 of a match: someone (a team) has won both rounds.
	rm.round_n = 3 if one_v_all else 2
	rm.round_wins = {1: 2}
	rm.team_wins = [2, 0]
	_put("rounds", 3)
	_check("best_of_3_decided", rm._match_decided())
	_put("rounds", 5)
	_check("best_of_5_goes_on", not rm._match_decided())
	var rl: Array = rm.hud().get("lines", []).filter(func(l): return str(l).begins_with("ROUND "))
	if not rl.is_empty():   # (a game with no HUD lines, Fuse Box: nothing to check)
		_check("hud_of_5", str(rl[0]).contains("of 5"), str(rl[0]))
	_put("rounds", 1)
	rm.round_n = 1
	rm.round_wins = {1: 1}
	rm.team_wins = [1, 0]
	_check("one_round_decided", rm._match_decided())
	_put("rounds", 3)
	_check("best_of_3_goes_on_after_1", not rm._match_decided())
	rm.round_n = keep[0]
	rm.round_wins = keep[1]
	rm.team_wins = keep[2]
	rm.sudden_death = keep[3]


func _it() -> void:
	var turns: Dictionary = rm.it_turns.duplicate()
	var ids := [7001, 7002, 7003, 7004]
	rm.it_turns["#7001"] = 0
	for pid in [7002, 7003, 7004]:
		rm.it_turns["#%d" % pid] = 50
	_put("it", "fair")
	var fair_first := 0
	for k in 30:
		if int(rm._it_order(ids)[0]) == 7001:
			fair_first += 1
	_check("it_fair_fewest_first", fair_first == 30, fair_first)
	_put("it", "random")
	var others := 0
	for k in 40:
		if int(rm._it_order(ids)[0]) != 7001:
			others += 1
	_check("it_random_others_first", others > 0 and others < 40, others)
	_put("it", "fair")
	rm.it_turns.clear()
	rm.it_turns.merge(turns)


func _after_reload(later: Dictionary) -> void:
	game.remove_meta(META_KEY)
	m.merge(later.get("_m", {}))
	fails.append_array(later.get("_fails", []))
	game.prematch.switching = false
	m["reloaded"] = true
	if later.has("level"):
		var s = rm.get("level_seed")
		if s == null:
			s = rm.get("ph_seed")
		if s == null:
			s = rm.get("tower_seed")
		_check("level_seed_4242", s != null and int(s) == SEED, s)
	if later.has("difficulty"):
		_check("hard_rick_bigger", float(rm.get("total")) > float(later.total) * 1.1, "%.0f vs %.0f" % [float(rm.get("total")), float(later.total)])
	if later.has("round_time"):
		_check("round_time_longer", is_equal_approx(rm.round_time, float(later.round_time)) and rm.round_time > float(later.round_time0) + 1.0,
			"%.0f (was %.0f)" % [rm.round_time, float(later.round_time0)])
	_finish()


func _finish() -> void:
	m["ok"] = fails.is_empty()
	if not fails.is_empty():
		m["FAIL"] = fails
	rm.lab_m = m
	rm.lab_report()
