extends RefCounted
## Golden cases: the round machine of games/deadline/game.gd (C#: port/core/Deadline/DeadlineRules.Round.cs; test:
## port/tests/Deadline/DeadlineRoundTests.cs, card P4-DL-15). Card P4-DL-11, part `deadline_round`.
##   sessions: 16 seeded shifts (global seed(s) first). A squad (pl via _pstate, bodies on the floor), the real entries
##             (_build_entries), seeded open rooms; then rounds: _start_round, _wave_tick at 1/60 s until the round ends
##             (the fake crowd's coworkers are killed by the script: every 10th tick the oldest one; some are marked
##             stuck so _wave_tick re-queues them), up to 1800 ticks a round; after the round, the break is skipped
##             (the elevator / overtime belong to card 16). After every round: the stage, queue, totals, the elevator
##             due / boss flags and the call log (announce, stings, sounds, crowd spawns / kills, and the helpers
##             outside this card, which are logged shims: _fill_squad, _back_to_work, _open_door, _set_wet, note,
##             _drop_effect, _midnight, _past_midnight, _elevator_node).
## Built on tools/port_export/_deadline_game.gd.

const G = preload("res://tools/port_export/_deadline_game.gd")
const SRC := "games/deadline/game.gd"

const CONSTS := ["START_MONEY", "FIRST_BREAK", "HITS", "SPAWN_DELAY", "SPAWN_MIN", "CAP", "WEAPONS", "ROUND_RAMP", "NADE_START",
	"NADE_MAX", "BREAK_T", "DROP_LIFE", "MIDNIGHT", "ELEVATOR_T", "CALLOUTS", "COPY_NAMES"]
const VARS := ["pl", "stage", "stage_t", "round_no", "shift_end", "queue", "round_total", "spawned_round", "spawn_t", "last_t",
	"fire_drill", "_entries", "room_open", "_drops_round", "workaholic_bot", "_lunch_paid", "ceo_id", "_ceo_t", "_seen_kinds",
	"_last_kill", "rides", "elevator_t", "traps", "drops", "door_paid", "power", "grid", "_now"]
const FUNCS := ["_start_round", "_end_round", "_shift_over", "_elevator_due", "_elevator_arrives", "_wave_tick", "_spawn_one",
	"_boss_round", "_spawn_ceo", "_pick_kind", "_pick_speed", "_pick_entry", "_standing_positions", "_on_floor", "count_for",
	"cap_for", "spawn_delay", "hp_for", "is_drill", "speed_roll", "clock_text", "_shift_n", "_say", "_pstate", "_weapon",
	"mag_of", "res_of", "_fill", "_cur_weapon", "_wname"]

const EXTRA := """
var round_n := 0
var _el_warned := false


func _fill_squad(force := false) -> void:
	log.append(["fill_squad", force])


func _back_to_work(pid: int) -> void:
	log.append(["back_to_work", pid])
	pl[pid].st = UP


func _open_door(d: int, by: int) -> void:
	log.append(["open_door", d, by])


func _set_wet(on: bool) -> void:
	log.append(["set_wet", on])


func note(pid: int, title: String, kind: String) -> void:
	log.append(["note", pid, title, kind])


func _drop_effect(k: int, by: int) -> void:
	log.append(["drop_effect", k, by])


func _midnight() -> void:
	log.append(["midnight"])


func _past_midnight() -> void:
	log.append(["past_midnight"])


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
	var scr: GDScript = G.new().build("deadline_round", {"consts": CONSTS, "vars": VARS, "funcs": FUNCS}, EXTRA)
	if scr == null:
		return
	var Floor = preload("res://games/deadline/floor.gd")
	var g := RandomNumberGenerator.new()
	g.seed = 686
	var items: Array = []
	for k in 16:
		var m = scr.new()
		m.Net.lab = ""
		m.Net.short_rounds = k % 5 == 4
		m.grid = m.Grid.new()
		m.shift_end = [8, 8, 4, 2][k % 4]
		m.round_no = [0, 0, 3, 6, 9, 14][k % 6]
		m.workaholic_bot = -1 if k % 3 == 0 else 0
		m.door_paid.resize(Floor.DOORS.size())
		m.door_paid.fill(0)
		var players: Array = []
		for j in g.randi_range(1, 4):
			var pid: int = [1, 2, 940, 941][j]
			G.add_player(m, pid, Vector3(snappedf(g.randf_range(-20.0, 20.0), 0.1), 1.0, snappedf(g.randf_range(-6.0, 4.0), 0.1)))
			if pid < 940:
				m.Net.peers.append(pid)
			var s: Dictionary = m._pstate(pid)
			s.st = [0, 0, 0, 1, 2, 4][g.randi_range(0, 5)]
			players.append([pid, s.st, G.v3(m.game.players_by_peer[pid].global_position)])
		for wi in Floor.WINDOWS.size():
			var geo: Array = Floor.window_geo(wi)
			m._entries.append({"kind": "window", "w": wi, "room": Floor.WINDOWS[wi][0], "pos": geo[0] - (geo[1] as Vector2) * 0.8})
		for v in Floor.VENTS:
			m._entries.append({"kind": "vent", "room": v[0], "pos": Vector2(v[1], v[2])})
		m._entries.append({"kind": "stairs", "room": Floor.STAIRS[0], "pos": Vector2(Floor.STAIRS[1], Floor.STAIRS[2])})
		m.room_open.resize(Floor.ROOMS.size())
		var opened: Array = []
		for r in Floor.ROOMS.size():
			m.room_open[r] = r == Floor.FARM or g.randf() < 0.4
			opened.append(m.room_open[r])
		var sd := 68600 + k
		seed(sd)
		var rounds: Array = []
		for rr in 3:
			m._start_round()
			var after_start := {"round": m.round_no, "stage": m.stage, "queue": m.queue, "total": m.round_total, "fire_drill": m.fire_drill,
				"workaholic": m.workaholic_bot, "ceo_t": m._ceo_t, "boss": m._boss_round(m.round_no), "due": m._elevator_due()}
			var ticks := 0
			while m.stage == "wave" and ticks < 1800:
				m._now += 1.0 / 60.0
				ticks += 1
				if ticks % 10 == 0 and not m.crowd.z.is_empty():
					var id: int = m.crowd.z.keys()[0]
					m._last_kill = Vector2(1.5, -2.5)
					m.crowd.kill(id, Vector2.ZERO, 1, "gun")
				if ticks % 170 == 0 and not m.crowd.z.is_empty():
					m.crowd.z[m.crowd.z.keys()[-1]].stuck = 7.0
				m._wave_tick(1.0 / 60.0)
			var pst: Array = []
			for pid in m.pl:
				pst.append([pid, m.pl[pid].st, m.pl[pid].nades, m.pl[pid].rounds, m.pl[pid].get("best", -1), m.pl[pid].board_cash])
			rounds.append({"start": after_start, "ticks": ticks, "stage": m.stage, "stage_t": m.stage_t, "queue": m.queue,
				"spawned": m.spawned_round, "last_t": m.last_t, "ceo": m.ceo_id, "elevator_t": m.elevator_t, "alive": m.crowd.z.size(),
				"seen": m._seen_kinds.keys(), "drops": _j(m.drops), "players": pst, "log": _j(m.log)})
			m.log.clear()
			if m.stage != "wave":
				m.stage = "break"
		items.append({"id": "shift#%d" % k, "in": {"seed": sd, "short_rounds": m.Net.short_rounds, "shift_end": m.shift_end,
			"round": [0, 0, 3, 6, 9, 14][k % 6], "workaholic": -1 if k % 3 == 0 else 0, "players": players, "open": opened},
			"out": {"rounds": rounds, "after": randi()}})
	w.write_case("sessions", SRC, items)
