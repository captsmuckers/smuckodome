extends RefCounted
## Golden cases: coworker deaths and the per-player voice / records of games/deadline/game.gd (C#:
## port/core/Deadline/DeadlineRules.Deaths.cs; test: port/tests/Deadline/DeadlineDeathsTests.cs, card P4-DL-20).
## Card P4-DL-11, part `deadline_deaths`.
##   deaths:  60 seeded squads (global seed(s) first: crowd_died's sound pitch and the MANAGER keycard roll draw randf /
##            randf_range). A script of crowd_died(d, by, how, push) calls for every coworker kind (CEO -> _ceo_down),
##            with grabbers, HAZARD PAY, the egg's keycard count. After each: kills / money / earn / free_spin /
##            grabbed_by of every player, stats, egg.dropped, drops, _last_kill, _marks_out and the call log
##            (_reply_all and _maybe_drop, cards 19 / 25, are logged shims).
##   voice:   voice_fx(pid) for seeded states and PA / speakerphone times (6842-6858).
##   records: records_stats() (6885-6896). Voice and records are taken before the deaths script runs.
## results_text / extra_results (6862-6931) need mode.gd's award()/awarded: they go with the engine mode's results
## (P4-DL-32, through Core.Modes.Scoring), not here. pname_of (6934) is one line over the round machine's.

const G = preload("res://tools/port_export/_deadline_game.gd")
const SRC := "games/deadline/game.gd"

const CONSTS := ["START_MONEY", "FIRST_BREAK", "HITS", "WEAPONS", "NADE_START", "KILL_PAY", "DROPS", "MARK_RANK"]
const VARS := ["pl", "stage", "round_no", "stats", "_last_kill", "egg", "drops", "ceo_id", "double_t", "_marks_out", "_now"]
const FUNCS := ["crowd_died", "_ceo_down", "voice_fx", "records_stats", "_earn", "_mark", "_pstate", "_weapon", "mag_of",
	"res_of", "_fill"]

const EXTRA := """
func _reply_all(d: Dictionary, by: int) -> void:
	log.append(["reply_all", d.id, by])


func _maybe_drop(d: Dictionary) -> void:
	log.append(["maybe_drop", d.id])
"""


static func _j(v):
	if v is Vector2:
		return [v.x, v.y]
	if v is Vector3:
		return [v.x, v.y, v.z]
	if v is Array:
		return v.map(func(x): return _j(x))
	if v is Dictionary:
		var d := {}
		for k in v:
			d[str(k)] = _j(v[k])
		return d
	return v


func run(w) -> void:
	var scr: GDScript = G.new().build("deadline_deaths", {"consts": CONSTS, "vars": VARS, "funcs": FUNCS}, EXTRA)
	if scr == null:
		return
	var g := RandomNumberGenerator.new()
	g.seed = 4262
	var items: Array = []
	var voice: Array = []
	var records: Array = []
	for k in 60:
		var m = scr.new()
		m.Net.lab = "" if k % 9 != 4 else "deadline_egg"
		m.double_t = 5.0 if k % 5 == 0 else 0.0
		m.egg.dropped = g.randi_range(0, 3)
		m.round_no = g.randi_range(1, 20)
		var players: Array = []
		for j in g.randi_range(1, 4):
			var pid: int = [1, 2, 3, 940][j - 1]
			var s: Dictionary = m._pstate(pid)
			s.st = g.randi_range(0, 4)
			s.kills = g.randi_range(0, 30)
			if g.randf() < 0.5:
				s["best"] = g.randi_range(0, 20)
			if g.randf() < 0.3:
				s.pa_t = snappedf(g.randf_range(-5.0, 5.0), 0.01)
			if g.randf() < 0.3:
				s.speak_t = snappedf(g.randf_range(-1.0, 0.5), 0.01)
			players.append({"pid": pid, "st": s.st, "kills": s.kills, "best": s.get("best", null), "pa_t": s.get("pa_t", null), "speak_t": s.get("speak_t", null)})
		var pids: Array = m.pl.keys()
		var vs: Array = []
		for now in [0.0, 0.2, 3.0]:
			m._now = now
			for pid in pids + [77]:
				vs.append([now, pid, m.voice_fx(pid)])
		voice.append({"id": "voice#%d" % k, "in": {"players": players}, "out": {"voice": vs}})
		records.append({"id": "records#%d" % k, "in": {"round": m.round_no, "players": players}, "out": _j(m.records_stats())})
		m._now = 0.0
		var egg0: int = m.egg.dropped
		var ops: Array = []
		var sd := 42620 + k
		seed(sd)
		var steps: Array = []
		for j in g.randi_range(1, 6):
			var kind := g.randi_range(0, 5)
			var d := {"id": 10 + j, "k": kind, "x": snappedf(g.randf_range(-30.0, 30.0), 0.01), "z": snappedf(g.randf_range(-30.0, 25.0), 0.01)}
			if g.randf() < 0.3:
				d["grab"] = pids[g.randi_range(0, pids.size() - 1)]
				m.pl[d.grab].grabbed_by = d.id
			if kind == 5:
				m.ceo_id = d.id
				m.crowd.z[d.id] = {"x": d.x}
			var by: int = pids[g.randi_range(0, pids.size() - 1)] if g.randf() < 0.8 else 0
			var how: String = ["gun", "head", "prop", "melee", "trap", "boom", "drop", "lab", "laser"][g.randi_range(0, 8)]
			var push := Vector2(snappedf(g.randf_range(-3.0, 3.0), 0.1), snappedf(g.randf_range(-3.0, 3.0), 0.1))
			ops.append([d, by, how, [push.x, push.y]])
			m.crowd_died(d, by, how, push)
			var ps: Array = []
			for pid in m.pl:
				var s2: Dictionary = m.pl[pid]
				ps.append([pid, s2.kills, s2["$"], s2.earn, s2.get("free_spin", 0), s2.get("grabbed_by", 0)])
			var mk := {}
			for key in m._marks_out:
				mk[str(key)] = m._marks_out[key]
			steps.append({"players": ps, "stats": _j(m.stats), "egg_dropped": m.egg.dropped, "drops": _j(m.drops),
				"last_kill": _j(m._last_kill), "marks": mk, "log": _j(m.log)})
			m.log.clear()
		items.append({"id": "deaths#%d" % k, "in": {"seed": sd, "lab": m.Net.lab, "double_t": m.double_t, "egg_dropped": egg0,
			"players": players, "ops": ops}, "out": {"steps": steps, "after": randi()}})
	w.write_case("deaths", SRC, items)
	w.write_case("voice", SRC, voice)
	w.write_case("records", SRC, records)
