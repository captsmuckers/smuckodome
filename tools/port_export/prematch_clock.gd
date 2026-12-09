extends RefCounted
## Golden cases: the pre-match screen's ready-up state machine in scripts/prematch.gd (:133-300 and the screen
## requests / practice-vote parts it drives; C#: port/core/Modes/PrematchClock.cs, tests:
## port/tests/Modes/PrematchClockTests.cs).
##   scenarios: seeded random screen visits. A roster (people and bots, a host), then ticks, READY / HOLD / START /
##              PRACTICE / vote / take-over requests, settings changes (the store's answer is scripted), joins,
##              leaves, the labs' clock pokes (t, open_t), and a new visit after every start (sometimes with
##              changed settings, so repeats happen). After every op: the whole clock state, the lab events and
##              what _go handed on.
## prematch.gd preloads the map vote, the settings store, round_mode and lobby, so it does not compile under
## --script. Like rounds.gd it is cut by name out of the REAL source (tools/port_export/_cut.gd) plus shims:
##   - Net (players, is_bot, is_host, host_id, log_line), game (_state, mode_id);
##   - maps / store: the map vote is never active, store.ask answers from the scenario ("game" / "ok" / ""),
##     store.refit is false, level_changed is "" (those are SettingsStore / MapVote, ported elsewhere);
##   - _go_now (the play-side start), _suggest (store rows), cur_map, _role_game and the practice-running
##     requests are stand-ins that record the call (they are outside the ready-up machine).

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://scripts/prematch.gd"
const SRC := "scripts/prematch.gd"

const CONSTS := ["CLOCK", "HARD_CAP", "MOST", "HOST_KEEP", "COUNTDOWN", "REPEAT", "RESTART", "PRAC_IN", "BACK_IN",
	"PVOTE", "EPVOTE", "AFK", "TAKE_OFFER", "SUGGEST_COOL", "WARN"]
const VARS := ["t", "open_t", "most", "most_t", "auto", "away", "ready", "go_t", "go_why", "how", "allowed",
	"pv_t", "pv_by", "pv_yes", "pv_no", "pv_used", "pv_last", "prac_in_t", "prac_why", "practicing", "back_t",
	"ep_yes", "ep_t", "switched_from", "carry", "post_practice", "acting_host", "host_idle", "take", "suggest", "_sug_cool", "switching"]
const FUNCS := ["_open", "_sig", "clock_left", "roster", "humans", "ready_people", "all_ready", "tick", "_countdown",
	"_settings_changed", "_cancel_ready_countdown", "editor", "ask", "_ready_upgrade", "_offer_take", "_pv_vote",
	"_pv_count", "_pv_check", "_pv_settle", "_pv_pass", "_pv_fail", "_practice_in", "_go", "_lab_go"]

const SHIMS := """
class FakeNet:
	var players := {}
	var host_id := 0
	var lab := ""
	var logs: Array = []
	func is_bot(pid: int) -> bool:
		return bool(players.get(pid, {}).get("bot", false))
	func is_host(pid: int) -> bool:
		return pid != 0 and pid == host_id
	func log_line(s: String) -> void:
		logs.append(s)


class FakeGame:
	var _state := "intro"
	var mode_id := "bombs"
	var mode = null
	var replay_level := ""
	func request_mode(_id: String) -> void:
		pass


class FakeMaps:
	func begin(_id: String, _n: int) -> void:
		pass
	func refit(_n: int) -> void:
		pass
	func active() -> bool:
		return false
	func ask(_pid: int, _what: String, _host: bool, _cur: String) -> void:
		pass
	func winner(_hs: Array, _cur: String) -> String:
		return ""


class FakeS:
	func row(_m: String, _id: String) -> Dictionary:
		return {}


class FakeStore:
	var values := {}
	var S = FakeS.new()
	var answer := ""
	var asked: Array = []
	func refit(_n: int) -> bool:
		return false
	func tick(_dt: float) -> void:
		pass
	func ask(pid: int, what: String, ed: bool, n: int, _cur: String) -> String:
		asked.append([pid, what, ed, n])
		return answer
	func level_changed(_hs: Array) -> String:
		return ""


class MapVote:
	static func has_maps(_m: String) -> bool:
		return false
	static func default_ok(_m: String, _id: String) -> bool:
		return false
	static func set_default(_m: String, _id: String) -> void:
		pass


class PrematchSettings:
	static func import_old(_d: Dictionary) -> Array:
		return []


var Net = FakeNet.new()
var game = FakeGame.new()
var maps = FakeMaps.new()
var store = FakeStore.new()
var played := {}
var _x_replay := ""
var lab = null
var _x_events: Array = []
var _x_calls: Array = []


func _lab_event(what: String) -> void:
	_x_events.append(what)


func _go_now(practice: bool) -> void:
	game._state = "play"
	_x_calls.append(["go_now", practice])
	_lab_go()


func _suggest(pid: int, kv: String) -> void:
	_x_calls.append(["suggest", pid, kv])


func _ep_vote(pid: int) -> void:
	_x_calls.append(["ep_vote", pid])


func start_now(why: String) -> void:
	_x_calls.append(["start_now", why])


func back_to_screen(why: String) -> void:
	_x_calls.append(["back_to_screen", why])


func cur_map() -> String:
	return ""


func _role_game() -> bool:
	return false


func _plan_with_away() -> Dictionary:
	return {}
"""

const ASKS := ["ready", "ready", "ready", "ready_on", "hold", "unready", "start", "practice", "practice", "practice_yes",
	"practice_no", "take_over", "set:bots:off", "set:rounds:5", "lock:bots", "default:bots", "reset", "suggest:bots:off",
	"map:mall", "practice_on", "nonsense"]

var S = null


func _build() -> bool:
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS})
	S = c.build("prematch_clock", ["extends RefCounted", SHIMS, body])
	return S != null


static func _st(m) -> Dictionary:
	var take: Array = []
	for k in m.take:
		take.append([k, m.take[k]])
	return {"t": m.t, "open_t": m.open_t, "most": m.most, "most_t": m.most_t, "auto": m.auto, "away": m.away.keys(),
		"ready": m.ready.keys(), "go_t": m.go_t, "go_why": m.go_why, "how": m.how, "pv_t": m.pv_t, "pv_by": m.pv_by,
		"pv_yes": m.pv_yes.keys(), "pv_no": m.pv_no.keys(), "pv_used": m.pv_used, "pv_last": m.pv_last,
		"prac_in_t": m.prac_in_t, "prac_why": m.prac_why, "acting": m.acting_host, "host_idle": m.host_idle,
		"take": take, "state": m.game._state, "clock_left": m.clock_left(), "all_ready": m.all_ready(),
		"ready_people": m.ready_people(), "played": m.played.get(m.game.mode_id, "")}


func _drain(m) -> Dictionary:
	var d := {"ev": m._x_events.duplicate(), "calls": m._x_calls.duplicate(), "logs": m.Net.logs.duplicate(),
		"asked": m.store.asked.duplicate()}
	m._x_events.clear()
	m._x_calls.clear()
	m.Net.logs.clear()
	m.store.asked.clear()
	return d


func run(w) -> void:
	if not _build():
		return
	var g := RandomNumberGenerator.new()
	g.seed = 6061
	var items: Array = []
	for sc in 48:
		items.append(_scenario(g, sc))
	w.write_case("scenarios", SRC, items)


func _scenario(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	m.allowed = sc % 7 != 3
	var roster: Array = []
	var n := g.randi_range(1, 6) if sc > 0 else 1
	for k in n:
		var pid := 1 if k == 0 else 900 + k
		var bot := k > 0 and g.randf() < 0.25
		roster.append([pid, bot])
		m.Net.players[pid] = {"name": "P%d" % pid, "bot": bot} if bot else {"name": "P%d" % pid}
	m.Net.host_id = 0 if sc % 11 == 5 else 1
	if sc % 13 == 4:   # a roster of bots only
		for pid in m.Net.players:
			m.Net.players[pid]["bot"] = true
		for r in roster:
			r[1] = true
	var ops: Array = []
	var steps: Array = []
	var sig0 := {"bots": "on"} if g.randf() < 0.5 else {}
	m.store.values = sig0.duplicate()
	var sig0s: String = m._sig()
	if g.randf() < 0.3:
		m.played[m.game.mode_id] = m._sig()   # a repeat from the start
	m._open()
	steps.append({"x": _drain(m), "s": _st(m)})
	var nops := g.randi_range(20, 80)
	var next_pid := 950
	for k in nops:
		var op: Array
		var pids: Array = m.Net.players.keys()
		if m.game._state == "play":
			var vals := {}
			var r := g.randf()
			if r < 0.4:
				vals = m.store.values.duplicate()   # same settings: a repeat
			elif r < 0.7:
				vals = {"bots": ["on", "off"][g.randi_range(0, 1)]}
			if g.randf() < 0.2:
				m.played.clear()
			m.store.values = vals
			m.game._state = "intro"
			m._open()
			op = ["visit", m._sig(), m.played.has(m.game.mode_id)]
		else:
			var roll := g.randf()
			if roll < 0.5:
				var dt := 1.0 / 60.0 if g.randf() < 0.3 else g.randf_range(0.1, 2.5)
				if sc % 4 == 1 and g.randf() < 0.2:
					dt = g.randf_range(10.0, 30.0)
				m.tick(dt)
				op = ["tick", dt]
			elif roll < 0.85 and not pids.is_empty():
				var pid: int = pids[g.randi_range(0, pids.size() - 1)]
				if g.randf() < 0.03:
					pid = 777   # not in the roster
				var what: String = ASKS[g.randi_range(0, ASKS.size() - 1)]
				if sc % 4 == 1 and g.randf() < 0.3:   # (more of the take-over path)
					what = ["take_over", "set:bots:off", "suggest:bots:off"][g.randi_range(0, 2)]
				var ans: String = ["game", "ok", ""][g.randi_range(0, 2)]
				m.store.answer = ans
				m.ask(pid, what)
				op = ["ask", pid, what, ans]
			elif roll < 0.89:
				var pid := next_pid
				next_pid += 1
				var bot := g.randf() < 0.3
				m.Net.players[pid] = {"name": "P%d" % pid, "bot": bot} if bot else {"name": "P%d" % pid}
				op = ["join", pid, bot]
			elif roll < 0.92 and pids.size() > 1:
				var pid: int = pids[g.randi_range(1, pids.size() - 1)]
				m.Net.players.erase(pid)
				op = ["leave", pid]
			elif roll < 0.95:
				m.t = [0.2, 9.0, 50.0][g.randi_range(0, 2)]
				op = ["set_t", m.t]
			elif roll < 0.96:
				m.open_t = [m.HARD_CAP - 0.3, 100.0][g.randi_range(0, 1)]
				op = ["set_open", m.open_t]
			else:
				var dt := g.randf_range(20.0, 50.0)
				m.tick(dt)
				op = ["tick", dt]
		ops.append(op)
		steps.append({"x": _drain(m), "s": _st(m)})
	return {"id": "prematch#%d players=%d" % [sc, n], "in": {"roster": roster, "host": m.Net.host_id,
		"allowed": m.allowed, "sig0": sig0s, "played0": steps[0].s.played, "ops": ops}, "out": {"steps": steps}}

