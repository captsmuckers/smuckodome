extends RefCounted
## Golden cases: the engine-free core of scripts/modes/mode.gd (awards, titles, MVP, match pay, ranking, teams) and the
## whole round machine of scripts/modes/round_mode.gd (C#: port/core/Modes/Scoring.cs, RoundMachine.cs; tests:
## port/tests/Modes/ModeScoringTests.cs, RoundMachineGoldenTests.cs).
##
## mode.gd and round_mode.gd are Node3D scripts that name the Net autoload and preload engine-side scripts, so they do not
## compile under --script. This export builds ONE flat script from the REAL function sources (cut out of both files by
## name, every line kept as written) plus a few shims for the engine-side parts:
##   - `Net` and `game` are small fake objects (roster, lab, short_rounds, POINTS, Wallet; players_by_peer, announce);
##   - a player body is a fake object (peer_id, pname, frozen, benched, eliminated, global_position);
##   - respawn() only counts respawns (positions come from the scenario's "move" ops), setting() / is_away() / _meta()
##     read scenario values, and the game hooks overtime_begin / alive_ids / freeze_in_countdown / recompute_target
##     answer from scenario switches (they are the game's overrides, not machine logic);
##   - round_mode's overrides keep their names; the mode.gd versions they call with super are renamed _m_<name>
##     (everyone, voice_fx, mvp_tiebreak), so dispatch is exactly as in the class hierarchy.
## Any function or line missing from the sources fails the export loudly. Array.shuffle (_it_order) uses the global
## generator: every scenario calls seed(s) first (s is in "in"; C#: new GodotGlobalRandom(s)).

const MODE_SRC := "res://scripts/modes/mode.gd"
const ROUND_SRC := "res://scripts/modes/round_mode.gd"
const SRC := "scripts/modes/round_mode.gd"
const SRC_MODE := "scripts/modes/mode.gd"

const MODE_FUNCS := ["pname_of", "players", "blame_lines", "top_of", "bump", "is_bot_id", "award", "note", "note_all",
	"count_play_time", "mvp_score", "match_humans", "match_pay", "team_ids", "add_score", "ranking", "alive_count",
	"lives_text", "team_of", "team_name", "spawn_point"]
const MODE_RENAMED := ["everyone", "voice_fx", "mvp_tiebreak"]   # overridden in round_mode.gd: kept as _m_<name>
const MODE_VARS := ["damage_by", "credit_by", "scores", "lives", "teams", "practicing", "awarded", "award_detail",
	"play_time", "pays_length", "pays_mvp", "team_plan", "title", "spawn_center"]
const MODE_CONSTS := ["TEAM_NAMES", "TEAM_COLORS"]
const ROUND_FUNCS := ["format", "timeout_winners", "overtime_pick", "overtime_center", "bench_spot", "round_spawn",
	"round_lines", "round_banner", "end_round", "add_points", "mvp_tiebreak", "credit_helper", "in_round", "_joins",
	"everyone", "benched_ids", "_live", "it_ids", "is_it", "crowd_ids", "voice_fx", "server_start", "on_player_left",
	"_next_round", "_it_key", "_pick_its", "_it_order", "_it_rank", "round_count", "wins_needed", "_bench_tick",
	"server_tick", "_timeout", "_overtime_tick", "_wants_tie_round", "_tied_for_first", "_start_sudden_death",
	"_connected_wins", "_match_decided", "is_over", "_practice_again", "practice_reset", "match_winners",
	"results_text", "extra_results", "results_unit", "team_score", "hud", "_round_result_text", "_names", "debug_summary"]
const ROUND_CONSTS := ["ROUNDS", "COUNTDOWN", "POST", "SUDDEN_DEATH_TIME", "OVERTIME_MAX", "IT_WIN_POINTS",
	"HELPER_POINTS", "TWO_ITS_FROM"]
const ROUND_VARS := ["round_time", "quiet_go", "round_n", "round_left", "round_wins", "team_wins", "round_points", "phase",
	"_phase_t", "_last_winners", "_its", "_was_it", "_bots", "countdown_freeze", "tie_round", "sudden_death", "overtime",
	"overtime_t", "_sd_played", "_sd_tied", "_ot_tied", "_round_ids", "_roster_built", "_benched", "_helper_tags",
	"_rlab", "_setlab", "lab_quiet", "_lab_tw", "_lab_joiners", "match_points", "_smoke"]

const SHIMS := """
class FakeNet:
	var players := {}
	var bots := {}
	var lab := ""
	var short_rounds := false
	var POINTS := {"win": 3, "fame": 1, "shame": 0}
	var Wallet = preload("res://scripts/wallet.gd")
	func is_bot(pid: int) -> bool:
		return bots.has(pid)


class FakeGame:
	var players_by_peer := {}
	var said: Array = []
	func announce(text: String, big := false) -> void:
		said.append([text, big])


class FakeP:
	var peer_id := 0
	var pname := ""
	var frozen := false
	var benched := false
	var eliminated := false
	var global_position := Vector3.ZERO
	var respawns := 0


var Net = FakeNet.new()
var game = FakeGame.new()
var RoundLab = null
var _x_meta := {}
var _x_settings := {}
var _x_away := {}
var _x_ot_begin := false
var _x_alive = null
var _x_freeze_it := false
var _x_recompute := 0
var _x_setups: Array = []
var _x_ot_calls: Array = []
static var it_turns := {}


func setting(id: String):
	return _x_settings.get(id)


func is_away(pid: int) -> bool:
	return _x_away.get(pid, false)


func _meta() -> Dictionary:
	return _x_meta


func respawn(p, where = null) -> void:
	p.respawns += 1


func overtime_begin(tied: Array) -> bool:
	_x_ot_calls.append(tied.duplicate())
	return _x_ot_begin


func alive_ids() -> Array:
	return everyone() if _x_alive == null else everyone().filter(func(pid): return _x_alive.has(pid))


func freeze_in_countdown(pid: int) -> bool:
	return is_it(pid) if _x_freeze_it else countdown_freeze


func recompute_target() -> void:
	_x_recompute += 1


func setup_round(n: int) -> void:
	_x_setups.append(n)


func round_tick(_dt: float) -> void:
	pass


func _drive_bots(_dt: float) -> void:
	pass


func _spawn_bots() -> void:
	pass
"""

var M = null   # the built script
var _err := ""


static func _func_src(src: String, fname: String) -> String:
	var lines := src.split("\n")
	for i in lines.size():
		if lines[i].begins_with("func %s(" % fname):
			var out := PackedStringArray([lines[i]])
			var j := i + 1
			while j < lines.size() and (lines[j] == "" or lines[j].begins_with("\t")):
				out.append(lines[j])
				j += 1
			while out.size() > 1 and out[out.size() - 1].strip_edges() == "":
				out.remove_at(out.size() - 1)
			return "\n".join(out)
	return ""


static func _decl(src: String, kw: String, name: String) -> String:
	var re := RegEx.new()
	re.compile("(?m)^%s %s\\b.*$" % [kw, name])
	var m := re.search(src)
	return m.get_string() if m != null else ""


func _need(s: String, what: String) -> String:
	if s == "":
		_err += "missing %s; " % what
	return s


func _swap(s: String, a: String, b: String, what: String) -> String:
	if not a in s:
		_err += "no '%s' in %s; " % [a, what]
	return s.replace(a, b)


func _build() -> bool:
	var ms := FileAccess.get_file_as_string(MODE_SRC)
	var rs := FileAccess.get_file_as_string(ROUND_SRC)
	var parts := PackedStringArray(["extends RefCounted", SHIMS])
	for c in MODE_CONSTS:
		parts.append(_need(_decl(ms, "const", c), "mode.gd const " + c))
	for v in MODE_VARS:
		parts.append(_need(_decl(ms, "var", v), "mode.gd var " + v))
	for c in ROUND_CONSTS:
		parts.append(_need(_decl(rs, "const", c), "round_mode.gd const " + c))
	for v in ROUND_VARS:
		parts.append(_need(_decl(rs, "var", v), "round_mode.gd var " + v))
	for f in MODE_FUNCS:
		parts.append(_need(_func_src(ms, f), "mode.gd func " + f))
	for f in MODE_RENAMED:
		var s := _need(_func_src(ms, f), "mode.gd func " + f)
		parts.append(s.replace("func %s(" % f, "func _m_%s(" % f))
	for f in ROUND_FUNCS:
		var s := _need(_func_src(rs, f), "round_mode.gd func " + f)
		match f:
			"mvp_tiebreak":
				s = _swap(s, "super()", "_m_mvp_tiebreak()", f)
			"everyone":
				s = _swap(s, "super()", "_m_everyone()", f)
			"voice_fx":
				s = _swap(s, "super(pid)", "_m_voice_fx(pid)", f)
			"_next_round", "server_tick", "_tied_for_first":
				s = _swap(s, "super.everyone()", "_m_everyone()", f)
		parts.append(s)
	if _err != "":
		printerr("port_export rounds: the sources changed shape: %s fix tools/port_export/rounds.gd" % _err)
		return false
	var scr := GDScript.new()
	scr.source_code = "\n\n\n".join(parts) + "\n"
	if scr.reload() != OK:
		printerr("port_export rounds: the composite mode/round_mode script did not compile")
		return false
	M = scr
	return true


# ------------------------------------------------------------------ a fresh mode

func _new_mode(cfg: Dictionary):
	var m = M.new()
	m.it_turns.clear()
	m._x_meta = {"type": cfg.get("format", "Free-for-all"), "name": cfg.get("title", "TEST GAME")}
	m.title = str(cfg.get("title", "TEST GAME"))
	for k in ["round_time", "quiet_go", "countdown_freeze", "tie_round"]:
		if cfg.has(k):
			m.set(k, cfg[k])
	m.Net.short_rounds = bool(cfg.get("short_rounds", false))
	m._x_freeze_it = bool(cfg.get("freeze_it_only", false))
	return m


func _join(m, pid: int, pname: String, kind: String) -> void:
	if kind == "human" or kind == "botclient":
		m.Net.players[pid] = {"name": pname}
	if kind == "botclient":
		m.Net.bots[pid] = true
	var p = m.FakeP.new()
	p.peer_id = pid
	p.pname = pname if kind == "bot" else ""
	m.game.players_by_peer[pid] = p
	if m.format() == "Teams":
		m.team_of(pid)   # (game.gd spawn: spawn_data -> team_spawn_data -> team_of)


func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out


func _snap(m, extra: Dictionary) -> Dictionary:
	var flags: Array = []
	var voice: Array = []
	var dbg: Array = []
	for pid in m.game.players_by_peer:
		var p = m.game.players_by_peer[pid]
		flags.append([pid, p.frozen, p.benched, p.eliminated, p.respawns])
		voice.append([pid, m.voice_fx(pid)])
		dbg.append(m.debug_summary(p))
	var h: Dictionary = m.hud()
	var s := {"ph": m.phase, "rn": m.round_n, "rl": m.round_left, "pt": m._phase_t, "sd": m.sudden_death,
		"ot": m.overtime, "ott": m.overtime_t, "rw": _pairs(m.round_wins), "tw": m.team_wins.duplicate(),
		"rp": _pairs(m.round_points), "mp": _pairs(m.match_points), "its": m.it_ids().duplicate(),
		"ev": m.everyone(), "bn": m.benched_ids(), "cr": m.crowd_ids(), "over": m.is_over(), "mw": m.match_winners(),
		"cw": _pairs(m._connected_wins()), "lw": m._last_winners.duplicate(), "ann": m.game.said.duplicate(),
		"hud": [h.title, h.timer, h.lines, h.center], "flags": flags, "voice": voice, "dbg": dbg,
		"turns": _pairs(m.it_turns), "rc": m._x_recompute, "setups": m._x_setups.duplicate(),
		"otc": m._x_ot_calls.duplicate(), "teams": _pairs(m.teams), "unit": m.results_unit(), "ts": m.team_score(),
		"rcount": m.round_count(), "wn": m.wins_needed()}
	m.game.said.clear()
	m._x_setups.clear()
	m._x_ot_calls.clear()
	s.merge(extra)
	return s


## Runs ops on a fresh mode; one snapshot after each op.
func _run(cfg: Dictionary, ops: Array) -> Dictionary:
	seed(int(cfg.get("seed", 1)))
	var m = _new_mode(cfg)
	var snaps: Array = []
	for op in ops:
		var extra := {}
		match str(op[0]):
			"join":
				_join(m, int(op[1]), str(op[2]), str(op[3]))
			"leave":
				var pid := int(op[1])
				m.Net.players.erase(pid)
				m.Net.bots.erase(pid)
				m.game.players_by_peer.erase(pid)
				m.on_player_left(pid)
			"start":
				m.server_start()
			"tick":
				for k in int(op[1]):
					m.server_tick(float(op[2]))
			"end":
				m.end_round(op[1].duplicate())
			"end_its":   # (labs: rm.end_round(its) / rm.end_round(crowd), whoever they are this round)
				m.end_round(m.it_ids().duplicate())
			"end_crowd":
				m.end_round(m.crowd_ids())
			"helper_crowd":   # the first crowd member who isn't the host makes a tag (round_points lab)
				for pid in m.crowd_ids():
					if pid != 1:
						m.credit_helper(pid)
						break
			"pts":
				m.add_points(int(op[1]), float(op[2]))
			"helper":
				m.credit_helper(int(op[1]))
			"set":
				m._x_settings[str(op[1])] = op[2]
			"away":
				m._x_away[int(op[1])] = bool(op[2])
			"move":
				m.game.players_by_peer[int(op[1])].global_position = Vector3(float(op[2]), 1.0, float(op[3]))
			"tw":
				m._lab_tw = op[1]
			"otb":
				m._x_ot_begin = bool(op[1])
			"alive":
				m._x_alive = op[1]
			"practicing":
				m.practicing = bool(op[1])
			"quiet":
				m.lab_quiet = bool(op[1])
			"plan":
				m.team_plan[int(op[1])] = int(op[2])
			"pick_its":
				m._pick_its()
			"it_order":
				extra["io"] = m._it_order(op[1].duplicate())
			"turns_set":
				m.it_turns[str(op[1])] = int(op[2])
			"results":
				extra["res"] = m.results_text()
				var aw: Array = []
				for a in m.awarded:
					aw.append([a[0], a[1], a[2]])
				extra["aw"] = aw
		snaps.append(_snap(m, extra))
	m.it_turns.clear()
	return {"snaps": snaps}


# ------------------------------------------------------------------ scenarios

func _people(n: int, first := 1) -> Array:
	var ops: Array = []
	var names := ["Ann", "Bob", "Cy", "Dee", "Ed", "Flo", "Gus", "Hal", "Ivy", "Jo", "Kat", "Lu", "Mo", "Ned", "Ola", "Pip"]
	for k in n:
		ops.append(["join", first + k, names[k % names.size()], "human"])
	return ops


func _scenarios() -> Array:
	var sc: Array = []
	var go := ["tick", 181, 1.0 / 60.0]        # countdown 3 s -> play
	var post := ["tick", 181, 1.0 / 60.0]      # post 3 s -> next
	# --- FFA: plain best-of-3, one player takes 2 rounds (round 3 never played)
	sc.append(["ffa_2_0", {"format": "Free-for-all", "round_time": 20.0}, _people(3) + [["start"], go, ["end", [1]], post, go, ["end", [1]], post, ["tick", 5, 0.1]]])
	# --- round_tie lab: 1-1-0 -> sudden death for the two tied, 60% clock, others benched; clock out -> nearest centre
	sc.append(["round_tie", {"format": "Free-for-all", "round_time": 20.0},
		[["join", 1, "Lab", "human"], ["join", 900, "Bot0", "bot"], ["join", 901, "Bot1", "bot"], ["join", 902, "Bot2", "bot"],
		["quiet", true], ["start"], go, ["end", [1]], post, go, ["end", [900]], post, go, ["end", []], post,
		go, ["tw", [1, 900]], ["move", 900, 0.0, 0.0], ["move", 1, 6.0, 0.0], ["tick", 600, 1.0 / 60.0], ["tick", 200, 1.0 / 60.0], post]])
	# --- round_share lab: nobody wins the sudden-death round: the tied share
	sc.append(["round_share", {"format": "Free-for-all", "round_time": 20.0},
		[["join", 1, "Lab", "human"], ["join", 900, "Bot0", "bot"], ["join", 901, "Bot1", "bot"], ["join", 902, "Bot2", "bot"],
		["quiet", true], ["start"], go, ["end", [1]], post, go, ["end", [900]], post, go, ["end", []], post, go, ["end", []], post]])
	# --- nobody wins any round: everyone plays the sudden-death round; then still nobody: everyone shares
	sc.append(["ffa_nobody", {"format": "Free-for-all", "round_time": 10.0}, _people(3) + [["start"], go, ["end", []], post, go, ["end", []], post, go, ["end", []], post, go, ["end", []], post]])
	# --- tie_round off: tied FFA ends straight away
	sc.append(["ffa_no_tie_round", {"format": "Free-for-all", "round_time": 10.0, "tie_round": false}, _people(3) + [["start"], go, ["end", [1]], post, go, ["end", [2]], post, go, ["end", []], post]])
	# --- shared round win (two winners at once) and sudden death between them
	sc.append(["ffa_shared_round", {"format": "Free-for-all", "round_time": 10.0}, _people(4) + [["start"], go, ["end", [1, 2]], post, go, ["end", [2, 1]], post, go, ["end", [3]], post]])
	# --- timeout: default timeout_winners from round points; single top scorer wins; then a tie -> overtime_pick
	sc.append(["ffa_timeout_points", {"format": "Free-for-all", "round_time": 5.0}, _people(3) + [["move", 1, 3.0, 0.0], ["move", 2, -1.0, 0.5], ["move", 3, 9.0, 9.0], ["start"], go,
		["pts", 2, 3.0], ["pts", 1, 1.5], ["pts", 2, -1.0], ["tick", 400, 1.0 / 60.0], post, go, ["pts", 1, 2.0], ["pts", 2, 2.0], ["pts", 3, 0.5], ["tick", 400, 1.0 / 60.0], post, ["tick", 5, 0.1]]])
	# --- timeout with zero / negative points: nobody wins
	sc.append(["ffa_timeout_zero", {"format": "Free-for-all", "round_time": 2.0}, _people(2) + [["start"], go, ["pts", 1, 0.0], ["pts", 2, -2.0], ["tick", 130, 1.0 / 60.0]]])
	# --- overtime phase (the game runs its own): ends when one of the tied is left alive
	sc.append(["ffa_overtime_alive", {"format": "Free-for-all", "round_time": 2.0}, _people(3) + [["otb", true], ["start"], go,
		["pts", 1, 1.0], ["pts", 2, 1.0], ["tick", 130, 1.0 / 60.0], ["tick", 30, 1.0 / 60.0], ["alive", [2, 3]], ["tick", 1, 1.0 / 60.0], ["alive", null], post]])
	# --- overtime runs out (OVERTIME_MAX) -> overtime_pick among those left; and everyone gone -> pick among all tied
	sc.append(["ffa_overtime_max", {"format": "Free-for-all", "round_time": 2.0}, _people(3) + [["otb", true], ["move", 2, 0.5, 0.0], ["move", 1, 4.0, 0.0], ["start"], go,
		["pts", 1, 1.0], ["pts", 2, 1.0], ["tick", 130, 1.0 / 60.0], ["tick", 1210, 1.0 / 60.0], post, go,
		["pts", 1, 1.0], ["pts", 3, 1.0], ["tick", 130, 1.0 / 60.0], ["alive", [2]], ["tick", 1, 1.0 / 60.0], ["alive", null]]])
	# --- round_teams lab: Teams 1-1 -> sudden death with everyone, then BLUE wins
	sc.append(["round_teams", {"format": "Teams", "round_time": 20.0},
		[["join", 1, "Lab", "human"], ["join", 900, "Bot0", "bot"], ["join", 901, "Bot1", "bot"], ["join", 902, "Bot2", "bot"],
		["quiet", true], ["start"], go, ["end", [1, 901]], post, go, ["end", [900, 902]], post, go, ["end", []], post, go, ["end", [902, 900]], post]])
	# --- Teams: planned teams, a 2-0 sweep; team timeout by summed round points; a draw
	sc.append(["teams_plan_timeout", {"format": "Teams", "round_time": 3.0}, [["plan", 1, 1], ["plan", 2, 1], ["plan", 3, 0], ["plan", 4, 0]] + _people(5) + [["start"], go,
		["pts", 1, 1.0], ["pts", 3, 2.0], ["pts", 4, 0.5], ["tick", 190, 1.0 / 60.0], post, go, ["pts", 2, 4.0], ["pts", 3, 2.0], ["tick", 190, 1.0 / 60.0], post, go, ["pts", 1, 1.0], ["pts", 3, 1.0], ["tick", 190, 1.0 / 60.0], post, ["tick", 3, 0.1]]])
	# --- Teams draw with tie_round off
	sc.append(["teams_draw", {"format": "Teams", "round_time": 3.0, "tie_round": false}, _people(4) + [["start"], go, ["end", [1]], post, go, ["end", [2]], post, go, ["end", []], post]])
	# --- round_points lab: 1 vs All, 8 players -> 2 ITs; IT win 2 + helper 1; crowd win 1; session turns; 7 -> 1 IT
	sc.append(["round_points", {"format": "1 vs All", "round_time": 20.0, "seed": 77},
		[["turns_set", "Lab", 5], ["start"], ["join", 1, "Lab", "human"]] + _people(7, 900).map(func(o): return [o[0], o[1], "Bot%d" % (int(o[1]) - 900), "bot"]) +
		[["quiet", true], go, ["end", []], post, go, ["helper_crowd"], ["end_its"], post, go, ["end_crowd"], post, ["leave", 906], ["pick_its"]]])
	# --- 1 vs All with real IT win and helper credit, the IT winning
	sc.append(["onevall_it_wins", {"format": "1 vs All", "round_time": 10.0, "seed": 5}, _people(5) + [["start"], go, ["helper", 2], ["helper", 3], ["helper", 2]] +
		[["tick", 1, 1.0 / 60.0]] + [["end_its"], post, go, ["helper", 5], ["end", [1, 2, 3, 4, 5]], post, go, ["tick", 700, 1.0 / 60.0], post]])
	# --- 1 vs All, AWAY people last, RANDOM setting, explicit it_order calls, hide-and-seek freeze
	sc.append(["onevall_away_random", {"format": "1 vs All", "round_time": 4.0, "seed": 1234, "freeze_it_only": true}, _people(6) + [["away", 1, true], ["away", 2, true],
		["start"], ["tick", 2, 0.1], ["it_order", [1, 2, 3, 4, 5, 6]], ["set", "it", "random"], ["it_order", [1, 2, 3, 4, 5, 6]], ["it_order", [1, 2, 3, 4, 5, 6]],
		go, ["end", [3]], post, ["tick", 2, 0.1], go, ["end", [4]], post]])
	# --- the rounds setting: ONE ROUND, BEST OF 5, and junk values
	sc.append(["rounds_one", {"format": "Free-for-all", "round_time": 3.0}, [["set", "rounds", 1]] + _people(3) + [["start"], go, ["end", [2]], post]])
	sc.append(["rounds_five", {"format": "Free-for-all", "round_time": 3.0}, [["set", "rounds", 5]] + _people(3) + [["start"], go, ["end", [2]], post, go, ["end", [2]], post, go, ["end", [2]], post, ["tick", 3, 0.1]]])
	sc.append(["rounds_zero_and_float", {"format": "Teams", "round_time": 3.0}, [["set", "rounds", 0]] + _people(2) + [["start"], ["set", "rounds", 4.0], ["tick", 1, 0.1], ["set", "rounds", "7"], ["tick", 1, 0.1]]])
	# --- round_join lab: a mid-round joiner is benched, can't win, plays the next round; a countdown joiner plays
	sc.append(["round_join", {"format": "Free-for-all", "round_time": 20.0},
		[["join", 1, "Lab", "human"], ["join", 900, "Bot0", "bot"], ["join", 901, "Bot1", "bot"], ["join", 902, "Bot2", "bot"],
		["quiet", true], ["start"], go, ["tick", 30, 1.0 / 60.0], ["join", 950, "Late", "human"], ["tick", 2, 1.0 / 60.0],
		["end", [950, 900]], ["tick", 180, 1.0 / 60.0], ["tick", 2, 1.0 / 60.0], ["join", 951, "Late2", "human"], ["tick", 1, 1.0 / 60.0], go, ["tick", 1, 1.0 / 60.0],
		["join", 960, "FillerBot", "bot"], ["tick", 1, 1.0 / 60.0]]])
	# --- round_freeze lab: frozen in the countdown, free after GO; countdown_freeze off
	sc.append(["round_freeze", {"format": "Free-for-all", "round_time": 20.0}, [["join", 1, "Lab", "human"], ["join", 900, "Bot0", "bot"], ["start"], ["tick", 1, 1.0 / 60.0], go]])
	sc.append(["no_countdown_freeze", {"format": "Free-for-all", "round_time": 20.0, "countdown_freeze": false, "quiet_go": true}, _people(2) + [["start"], ["tick", 1, 1.0 / 60.0], go]])
	# --- round_leave lab: a leaver is purged everywhere, recompute_target runs, stale winner lists drop them
	sc.append(["round_leave", {"format": "1 vs All", "round_time": 20.0, "seed": 9},
		[["join", 1, "Lab", "human"], ["join", 900, "Bot0", "bot"], ["join", 901, "Bot1", "bot"], ["join", 902, "Bot2", "bot"],
		["quiet", true], ["start"], go, ["end_crowd"], post, go, ["pts", 902, 3.0], ["pts", 901, 1.0], ["leave", 902], ["tick", 1, 1.0 / 60.0],
		["end", [900, 901, 902]], post, go, ["end_crowd"], post]])
	# --- someone leaves during overtime and during the sudden-death round
	sc.append(["leave_in_overtime", {"format": "Free-for-all", "round_time": 2.0}, _people(4) + [["otb", true], ["start"], go,
		["pts", 1, 1.0], ["pts", 2, 1.0], ["pts", 3, 1.0], ["tick", 130, 1.0 / 60.0], ["leave", 3], ["tick", 1, 1.0 / 60.0], ["leave", 2], ["tick", 1, 1.0 / 60.0], post]])
	sc.append(["leave_in_sudden_death", {"format": "Free-for-all", "round_time": 6.0}, _people(4) + [["start"], go, ["end", [1]], post, go, ["end", [2]], post, go, ["end", [3]], post,
		["tick", 10, 1.0 / 60.0], ["leave", 3], go, ["leave", 2], ["end", []], post]])
	sc.append(["match_winner_left", {"format": "Free-for-all", "round_time": 6.0}, _people(3) + [["start"], go, ["end", [1]], post, go, ["end", [1]], ["leave", 1], post]])
	# --- practice: a decided match starts over at round 1, then practice ends and the match runs to done
	sc.append(["practice_again", {"format": "Free-for-all", "round_time": 5.0}, _people(3) + [["practicing", true], ["start"], go, ["pts", 1, 2.0], ["end", [1]], post, go, ["end", [1]], post, ["tick", 5, 0.1],
		go, ["end", [2]], ["practicing", false], post, go, ["end", [2]], post]])
	sc.append(["practice_teams_sd", {"format": "Teams", "round_time": 5.0}, _people(4) + [["practicing", true], ["start"], go, ["end", [1]], post, go, ["end", [2]], post, go, ["end", []], post, go]])
	# --- short rounds, bot clients (never titled), a body-only filler bot, joiners during countdown
	sc.append(["short_rounds_bots", {"format": "Free-for-all", "round_time": 45.0, "short_rounds": true},
		[["join", 1, "Host", "human"], ["join", 2, "BotC", "botclient"], ["join", 800, "Filler", "bot"], ["start"], ["tick", 60, 1.0 / 60.0], ["join", 3, "Cd", "human"], ["join", 801, "Filler2", "bot"],
		go, ["tick", 30, 1.0 / 60.0], ["join", 802, "MidBot", "bot"], ["tick", 1, 1.0 / 60.0], ["tick", 600, 1.0 / 60.0], post]])
	# --- a game that starts with nobody (server_start runs before the bodies spawn, as in game.gd)
	sc.append(["start_before_spawn", {"format": "1 vs All", "round_time": 6.0, "seed": 31}, [["start"]] + _people(4) + [["tick", 1, 1.0 / 60.0], go, ["end", []], post, ["tick", 2, 0.1]]])
	# --- 1 vs All with 9 players: two ITs
	sc.append(["onevall_big", {"format": "1 vs All", "round_time": 3.0, "seed": 4242}, _people(9) + [["start"], go, ["end", []], post]])
	sc.append(["onevall_rejoin_keeps_turns", {"format": "1 vs All", "round_time": 3.0, "seed": 8}, _people(3) + [["start"], go, ["end", []], ["leave", 1], ["join", 7, "Ann", "human"], post, go, ["end", []], post, go]])
	return sc


## Results texts (round_mode results_text: uses String.capitalize; a separate case so its C# test can wait for it).
func _results() -> Array:
	var sc: Array = []
	var go := ["tick", 181, 1.0 / 60.0]
	var post := ["tick", 181, 1.0 / 60.0]
	sc.append(["res_ffa", {"format": "Free-for-all", "title": "LAWN CHAIRS"}, _people(3) + [["start"], go, ["end", [1]], post, go, ["end", [2]], post, go, ["end", [1]], post, ["results"]]])
	sc.append(["res_ffa_one", {"format": "Free-for-all", "title": "musical_chairs"}, [["set", "rounds", 1]] + _people(2) + [["start"], go, ["end", [2]], post, ["results"]]])
	sc.append(["res_nobody", {"format": "Free-for-all", "title": "Fuse Box", "tie_round": false}, _people(2) + [["start"], go, ["end", []], post, go, ["end", []], post, go, ["end", []], post, ["results"]]])
	sc.append(["res_share", {"format": "Free-for-all", "title": "BigRick"}, _people(3) + [["start"], go, ["end", [1]], post, go, ["end", [2]], post, go, ["end", []], post, go, ["end", []], post, ["results"]]])
	sc.append(["res_teams", {"format": "Teams", "title": "BUCKET BRIGADE"}, _people(4) + [["start"], go, ["end", [2]], post, go, ["end", [4]], post, ["results"]]])
	sc.append(["res_teams_draw", {"format": "Teams", "title": "x", "tie_round": false}, _people(4) + [["start"], go, ["end", [1]], post, go, ["end", [2]], post, go, ["end", []], post, ["results"]]])
	sc.append(["res_onevall", {"format": "1 vs All", "title": "GRANDMA'S NAP", "seed": 3}, _people(4) + [["start"], go, ["end", []], post, go, ["end", []], post, go, ["end", []], post, ["results"]]])
	sc.append(["res_onevall_points", {"format": "1 vs All", "title": "prop hunt", "seed": 11}, _people(4) + [["start"], go, ["helper_crowd"], ["end_its"], post, go, ["end_crowd"], post, go, ["end_crowd"], post, ["results"]]])
	return sc


func run(w) -> void:
	if not _build():
		return
	var items: Array = []
	for s in _scenarios():
		items.append({"id": s[0], "in": {"cfg": s[1], "ops": s[2]}, "out": _run(s[1], s[2])})
	w.write_case("round_scenarios", SRC, items)
	items = []
	for s in _results():
		items.append({"id": s[0], "in": {"cfg": s[1], "ops": s[2]}, "out": _run(s[1], s[2])})
	w.write_case("round_results", SRC, items)
	_scoring(w)


# ------------------------------------------------------------------ mode.gd scoring (pure parts)

const NAMES := ["Ann", "Bob", "Cy", "Dee", "Ed", "Flo", "Zoë", "日本"]
const FMTS := ["Most Outs: %s (%d outs)", "Slowpoke: %s", "Butterfingers: %s (%d drops)", "Hoarder: %s (%s things)",
	"Speedy: %s (%.1f s)", "Ace:%s(%d)", "No colon %s %d", "Clean Sheet: %s (%d%%)", "Odd: %s (x%d y)", "Two: %s - %s"]


## A mode with a random roster: humans in Net.players, bot clients, and body-only bots; lab on or off.
func _roster(g: RandomNumberGenerator, m) -> Array:
	var r: Array = []
	var n := g.randi_range(0, 7)
	m.Net.lab = "round_x" if g.randf() < 0.3 else ""
	for k in n:
		var pid: int = [1, 2, 3, 900, 901, 950, 77, 4][k]
		var kind: String = ["human", "human", "human", "bot", "botclient", "ghost", "human", "bot"][g.randi_range(0, 7)]
		var nm: String = NAMES[g.randi_range(0, NAMES.size() - 1)]
		if kind == "human" or kind == "botclient":
			m.Net.players[pid] = {"name": nm}
		if kind == "botclient":
			m.Net.bots[pid] = true
		if kind != "ghost":   # (a ghost: named in a dictionary, but neither in the roster nor in the game)
			var p = m.FakeP.new()
			p.peer_id = pid
			p.pname = nm + "B" if kind != "human" else ""
			m.game.players_by_peer[pid] = p
		r.append([pid, kind, nm])
	return r


func _dict(g: RandomNumberGenerator, ids: Array, ints: bool) -> Dictionary:
	var d := {}
	for pid in ids:
		if g.randf() < 0.75:
			var v = g.randi_range(-2, 6) if ints else snappedf(g.randf_range(-2.0, 30.0), 0.25)
			d[pid] = v
	return d


func _scoring(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 3838
	var items: Array = []
	for k in 400:
		var m = _new_mode({})
		var roster := _roster(g, m)
		var ids: Array = [1, 2, 3, 900, 901, 950, 77, 4, 5]
		var ints := g.randf() < 0.4
		var d := _dict(g, ids, ints)
		var d0 := _pairs(d)
		var ops: Array = []
		# bumps reorder d
		for b in g.randi_range(0, 4):
			var pid: int = ids[g.randi_range(0, ids.size() - 1)]
			var n := float(g.randi_range(0, 3))
			ops.append([pid, n])
			if ints:
				d[pid] = d.get(pid, 0) + int(n)
				var v = d[pid]
				d.erase(pid)
				d[pid] = v
			else:
				m.bump(d, pid, n)
		var fmt: String = FMTS[g.randi_range(0, FMTS.size() - 1)]
		var kind: String = ["fame", "shame", "win"][g.randi_range(0, 2)]
		var lines: Array = []
		var top = m.top_of(d)
		var won = m.award(lines, d, fmt, kind)
		m.damage_by = _dict(g, ids, false)
		var dd = m.damage_by.duplicate()
		var rk_fmt: String = ["%d", "%s", "%.1f"][g.randi_range(0, 2)]
		var lives := _dict(g, ids, true)
		m.lives = lives
		var aw: Array = []
		for a in m.awarded:
			aw.append([a[0], a[1], a[2]])
		var bots: Array = []
		for pid in ids:
			bots.append(m.is_bot_id(pid))
		items.append({"id": "score#%d" % k,
			"in": {"lab": m.Net.lab, "roster": roster, "ints": ints, "d": d0, "bumps": ops, "fmt": fmt, "kind": kind,
				"damage": _pairs(dd), "rk_fmt": rk_fmt, "lives": _pairs(lives)},
			"out": {"d": _pairs(d), "top": top, "won": won, "lines": lines, "awarded": aw, "detail": _pairs(m.award_detail), "bots": bots,
				"blame": m.blame_lines(), "ranking": m.ranking(d, rk_fmt), "alive": m.alive_count(), "lives_text": m.lives_text()}})
	w.write_case("scoring", SRC_MODE, items)

	# match pay: play time, awards, teams, mvp tiebreak by scores / credit; pays_length / pays_mvp switches
	items = []
	for k in 300:
		var m = _new_mode({})
		var roster := _roster(g, m)
		var ids: Array = [1, 2, 3, 900, 901, 950, 77, 4]
		var pt := {}
		for pid in ids:
			if g.randf() < 0.7:
				pt[pid] = snappedf(g.randf_range(0.0, 1500.0), 0.5)
		m.play_time = pt
		var notes: Array = []
		for a in g.randi_range(0, 6):
			var pid: int = ids[g.randi_range(0, ids.size() - 1)]
			var kd: String = ["win", "fame", "shame", "pay:7"][g.randi_range(0, 3)]
			notes.append([pid, "T%d" % a, kd])
			m.note(pid, "T%d" % a, kd)
		var tb_scores := g.randf() < 0.5
		var tb := _dict(g, ids, false)
		if tb_scores:
			m.scores = tb
		else:
			m.credit_by = tb
		var teams := {}
		if g.randf() < 0.5:
			for pid in ids:
				if g.randf() < 0.8:
					teams[pid] = g.randi_range(-1, 1) if g.randf() < 0.2 else g.randi_range(0, 1)
		m.teams = teams
		m.pays_length = g.randf() < 0.8
		m.pays_mvp = g.randf() < 0.85
		var mvps: Array = []
		for pid in ids:
			mvps.append(m.mvp_score(pid))
		var humans = m.match_humans()
		var lines = m.match_pay()
		var aw: Array = []
		for a in m.awarded:
			aw.append([a[0], a[1], a[2]])
		items.append({"id": "pay#%d" % k,
			"in": {"lab": m.Net.lab, "roster": roster, "play_time": _pairs(pt), "notes": notes, "tb_scores": tb_scores, "tb": _pairs(tb),
				"teams": _pairs(teams), "pays_length": m.pays_length, "pays_mvp": m.pays_mvp},
			"out": {"mvp_scores": mvps, "humans": humans, "lines": lines, "awarded": aw}})
	w.write_case("match_pay", SRC_MODE, items)

	# team_of / team_name / count_play_time
	items = []
	for k in 200:
		var m = _new_mode({})
		var plan := {}
		var teams := {}
		var seq: Array = []
		for i in g.randi_range(0, 8):
			var pid := g.randi_range(1, 9)
			if g.randf() < 0.3:
				plan[pid] = g.randi_range(0, 1)
			if g.randf() < 0.2:
				teams[pid] = g.randi_range(0, 1)
		for i in g.randi_range(1, 10):
			seq.append(g.randi_range(1, 12))
		m.team_plan = plan
		m.teams = teams.duplicate()
		var got: Array = []
		for pid in seq:
			got.append(m.team_of(pid))
		var names: Array = []
		for t in [-3, -1, 0, 1, 2, 5]:
			names.append(m.team_name(t))
		items.append({"id": "team#%d" % k, "in": {"plan": _pairs(plan), "teams": _pairs(teams), "seq": seq},
			"out": {"got": got, "teams": _pairs(m.teams), "names": names}})
	w.write_case("team_of", SRC_MODE, items)
