extends RefCounted
## Golden cases: the shift's end and the wipe in games/deadline/game.gd (C#: port/core/Deadline/DeadlineRules.Shift.cs;
## test: port/tests/Deadline/DeadlineShiftTests.cs, card P4-DL-16). Card P4-DL-11, part `deadline_shift` (round B).
##   sessions: 40 seeded squads (global seed(s) first: the elevator's spawns and the riders' respawn draw randf_range).
##             Players UP / DOWN / BENCH / OUT / HIRE, some standing in the elevator car, some bots, some fillers; then
##             a script of ops: ["elevator", seconds] (_elevator_tick at 1/60 s for that long, from the elevator stage
##             with elevator_t 12), ["midnight"], ["past_midnight"], ["wipe"] (_check_wipe), ["targets"] (_set_targets),
##             ["st", pid, st] (set a state). After each op: the stage, stage_t, queue, rides, rode, ot_crew, laid_off,
##             each player's st / rode_at / workaholic, crowd.targets and the call log (sounds, announce, note, respawn,
##             crowd spawns / kills, _elevator_node). Also spawn_point(pid, idx) for idx 0..20 (game.gd:370-371).
## Built on tools/port_export/_deadline_game.gd; the round machine's own helpers come along (_spawn_one and its picks).

const G = preload("res://tools/port_export/_deadline_game.gd")
const SRC := "games/deadline/game.gd"

const CONSTS := ["START_MONEY", "FIRST_BREAK", "HITS", "SPAWN_DELAY", "SPAWN_MIN", "CAP", "WEAPONS", "ROUND_RAMP", "NADE_START",
	"BREAK_T", "CALLOUTS", "EL_WARN"]
const VARS := ["pl", "stage", "stage_t", "round_no", "queue", "spawn_t", "fire_drill", "_entries", "room_open", "_seen_kinds",
	"rides", "rode", "ot_crew", "_last_down", "laid_off", "fillers", "elevator_t", "grid", "_now", "spawned_round"]
const FUNCS := ["_elevator_tick", "_past_midnight", "_midnight", "_set_targets", "_check_wipe", "spawn_point", "_spawn_one",
	"_pick_kind", "_pick_speed", "_pick_entry", "_standing_positions", "_on_floor", "cap_for", "hp_for", "speed_roll",
	"clock_text", "in_cab", "_shift_n", "_is_bot", "_has_people", "_say", "_pstate", "_weapon", "mag_of", "res_of", "_fill"]

const EXTRA := """
var _el_warned := false
var lab_m := {}


func note(pid: int, title: String, kind: String) -> void:
	log.append(["note", pid, title, kind])


func respawn(p, pos: Vector3) -> void:
	log.append(["respawn", p.peer_id, [pos.x, pos.y, pos.z]])


func _elevator_node(closed: bool) -> void:
	log.append(["elevator_node", closed])
"""


static func _j(v):
	if v is Vector2:
		return [v.x, v.y]
	if v is Vector3:
		return [_j(v.x), _j(v.y), _j(v.z)]
	if v is Array:
		return v.map(func(x): return _j(x))
	if v is Dictionary:
		var d := {}
		for k in v:
			d[str(k)] = _j(v[k])
		return d
	if v is float and is_inf(v):
		return "INF" if v > 0 else "-INF"
	return v


func run(w) -> void:
	var scr: GDScript = G.new().build("deadline_shift", {"consts": CONSTS, "vars": VARS, "funcs": FUNCS}, EXTRA)
	if scr == null:
		return
	var Floor = preload("res://games/deadline/floor.gd")
	var g := RandomNumberGenerator.new()
	g.seed = 822
	var items: Array = []
	for k in 40:
		var m = scr.new()
		m.Net.lab = ""
		m.grid = m.Grid.new()
		m.round_no = g.randi_range(1, 17)
		m.rides = g.randi_range(0, 2)
		var rides0: int = m.rides
		m.stage = "elevator"
		m.elevator_t = 12.0
		m._last_down = 0
		var players: Array = []
		for j in g.randi_range(1, 5):
			var pid: int = [1, 2, 3, 940, 941][j - 1]
			var in_cab := g.randf() < 0.4
			var pos := Vector3(snappedf(g.randf_range(-1.5, 1.5), 0.1), 1.0, snappedf(g.randf_range(17.5, 20.5), 0.1)) if in_cab \
				else Vector3(snappedf(g.randf_range(-20.0, 20.0), 0.1), 1.0, snappedf(g.randf_range(-6.0, 4.0), 0.1))
			var body := g.randf() < 0.9
			if body:
				G.add_player(m, pid, pos)
			if pid < 940 and g.randf() < 0.8:
				m.Net.peers.append(pid)
			if pid >= 940 and g.randf() < 0.5:
				m.fillers.append(pid)
			var s: Dictionary = m._pstate(pid)
			s.st = [0, 0, 0, 1, 2, 3, 4][g.randi_range(0, 6)]
			if g.randf() < 0.2:
				m._last_down = pid
			players.append([pid, body, G.v3(pos), m.Net.peers.has(pid), m.fillers.has(pid), s.st])
		for wi in Floor.WINDOWS.size():
			var geo: Array = Floor.window_geo(wi)
			m._entries.append({"kind": "window", "w": wi, "room": Floor.WINDOWS[wi][0], "pos": geo[0] - (geo[1] as Vector2) * 0.8})
		for v in Floor.VENTS:
			m._entries.append({"kind": "vent", "room": v[0], "pos": Vector2(v[1], v[2])})
		m._entries.append({"kind": "stairs", "room": Floor.STAIRS[0], "pos": Vector2(Floor.STAIRS[1], Floor.STAIRS[2])})
		m.room_open.resize(Floor.ROOMS.size())
		var opened: Array = []
		for r in Floor.ROOMS.size():
			m.room_open[r] = r == Floor.FARM or r == Floor.RECEPTION or g.randf() < 0.3
			opened.append(m.room_open[r])
		var last_down0: int = m._last_down
		var cab_zed := g.randf() < 0.5
		if cab_zed:
			m.crowd.z[500] = {"id": 500, "k": 0, "x": 0.5, "z": 19.0, "stuck": 0.0, "far": 0.0}
		var ops: Array = []
		for j in g.randi_range(2, 6):
			match g.randi_range(0, 6):
				0, 1:
					ops.append(["elevator", [3.0, 13.0][g.randi_range(0, 1)]])
				2:
					ops.append(["midnight"])
				3:
					ops.append(["past_midnight"])
				4:
					ops.append(["wipe"])
				5:
					ops.append(["targets"])
				_:
					var pr: Array = players[g.randi_range(0, players.size() - 1)]
					ops.append(["st", pr[0], g.randi_range(0, 4)])
		var sd := 82200 + k
		seed(sd)
		var steps: Array = []
		for op in ops:
			match str(op[0]):
				"elevator":
					m.stage = "elevator"
					var t := 0.0
					while t < float(op[1]) and m.stage == "elevator":
						m._now += 1.0 / 60.0
						t += 1.0 / 60.0
						m._elevator_tick(1.0 / 60.0)
				"midnight":
					m._midnight()
				"past_midnight":
					m._past_midnight()
				"wipe":
					m._check_wipe()
				"targets":
					m._set_targets()
				"st":
					m.pl[op[1]].st = op[2]
			var ps: Array = []
			for pid in m.pl:
				ps.append([pid, m.pl[pid].st, m.pl[pid].get("rode_at", -1), m.pl[pid].get("workaholic", false)])
			steps.append({"stage": m.stage, "stage_t": m.stage_t, "queue": m.queue, "rides": m.rides, "elevator_t": m.elevator_t,
				"rode": _j(m.rode), "ot_crew": m.ot_crew.duplicate(), "laid_off": m.laid_off, "players": ps,
				"targets": _j(m.crowd.targets), "log": _j(m.log)})
			m.log.clear()
		var spawn_pts: Array = []
		for idx in 21:
			spawn_pts.append(G.v3(m.spawn_point(1, idx)))
		items.append({"id": "shift#%d" % k, "in": {"seed": sd, "round": m.round_no, "rides": rides0, "open": opened, "players": players,
			"cab_zed": cab_zed, "last_down": last_down0, "ops": ops},
			"out": {"steps": steps, "spawn_points": spawn_pts, "after": randi()}})
	w.write_case("sessions", SRC, items)
