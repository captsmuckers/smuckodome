extends RefCounted
## Golden cases: the crowd's callbacks into the mode, games/deadline/game.gd:4009-4171 (C#: port/core/Deadline/
## DeadlineRules.CrowdHooks.cs; test: port/tests/Deadline/DeadlineCrowdHookTests.cs, card P4-DL-19). Card P4-DL-11,
## part `deadline_hooks`.
##   sessions: 60 seeded squads (global seed(s) first) with the real walk grid (seeded doors) and open rooms, coworkers of
##             every kind near the players; a script of hook calls: tear_board, crowd_landed, crowd_attack, crowd_swipe,
##             crowd_pop, _reply_all, crowd_grab_start, crowd_grab_tick (a run of ticks), crowd_charge_start,
##             crowd_charge_hits, crowd_crash, crowd_legless. After each: the hook's return, boards, every player's
##             st / hp / grabbed_by / blame, the coworker (x, z, yaw, grab, dmg_grab, drag_to, drag_t, hit), swipes and the
##             call log (_hurt runs for real: card P4-DL-17).
## crowd_sees (4137, a physics ray: IDeadlineHost.Ray) and crowd_boss (4174-4219, throws desk props) are not covered
## here: the engine mode's lab tests take them (P4-DL-32 / 54). crowd._walk_cell is crowd.gd's own function, cut in.

const G = preload("res://tools/port_export/_deadline_game.gd")
const Cut = preload("res://tools/port_export/_cut.gd")
const SRC := "games/deadline/game.gd"

const CONSTS := ["START_MONEY", "FIRST_BREAK", "HITS", "WEAPONS", "NADE_START", "SLOTS", "BLEED_T", "DOWN_RES"]
const VARS := ["pl", "stage", "round_no", "boards", "room_open", "swipes", "grid", "_hurt_kind", "down_log", "_last_down",
	"stats", "double_t", "_now"]
const FUNCS := ["tear_board", "crowd_landed", "crowd_attack", "crowd_swipe", "crowd_pop", "_reply_all", "crowd_grab_start",
	"crowd_grab_tick", "crowd_charge_start", "crowd_charge_hits", "crowd_crash", "crowd_legless", "_hurt", "_go_down",
	"_shift_n", "_pstate", "_weapon", "mag_of", "res_of", "_fill", "_earn"]
const SWAPS := {"crowd_grab_start": [["crowd._walk_cell(Vector2(d.x, d.z))", "_crowd_walk_cell(Vector2(d.x, d.z))"],
	["var c: int = crowd._walk_cell(inside)", "var c: int = _crowd_walk_cell(inside)"],
	["d.drag_field = grid.bfs([crowd._walk_cell(best)])", "d.drag_field = grid.bfs([_crowd_walk_cell(best)])"]]}

const EXTRA := """
func players() -> Array:
	return game.players_by_peer.values()


func _c_hurt(from: Vector3) -> void:
	log.append(["c_hurt", [from.x, from.y, from.z]])
"""


static func _j(v):
	if v is Vector2:
		return [v.x, v.y]
	if v is Vector3:
		return [v.x, v.y, v.z]
	if v is PackedInt32Array:
		return Array(v)
	if v is Array:
		return v.map(func(x): return _j(x))
	if v is Dictionary:
		var d := {}
		for k in v:
			d[str(k)] = _j(v[k])
		return d
	return v


func run(w) -> void:
	var walk := Cut.func_src(FileAccess.get_file_as_string("res://games/deadline/crowd.gd"), "_walk_cell").replace("func _walk_cell(", "func _crowd_walk_cell(")
	if walk == "":
		printerr("port_export deadline_hooks: crowd.gd _walk_cell not found")
		return
	var scr: GDScript = G.new().build("deadline_hooks", {"consts": CONSTS, "vars": VARS, "funcs": FUNCS, "swaps": SWAPS}, EXTRA + "\n\n" + walk)
	if scr == null:
		return
	var Floor = preload("res://games/deadline/floor.gd")
	var g := RandomNumberGenerator.new()
	g.seed = 4009
	var items: Array = []
	for k in 60:
		var m = scr.new()
		m.Net.lab = ""
		m.Net.dedicated = k % 2 == 0
		m.grid = m.Grid.new()
		var doors: Array = []
		for d in Floor.DOORS.size():
			if g.randf() < 0.5:
				doors.append(d)
				m.grid.set_door(d, true)
		m.boards.resize(Floor.WINDOWS.size())
		m.boards.fill(Floor.BOARDS)
		m.room_open.resize(Floor.ROOMS.size())
		var opened: Array = []
		for r in Floor.ROOMS.size():
			m.room_open[r] = r == Floor.FARM or g.randf() < 0.5
			opened.append(m.room_open[r])
		var players: Array = []
		var cx: float = snappedf(g.randf_range(-15.0, 15.0), 0.1)
		var cz: float = snappedf(g.randf_range(-5.0, 3.0), 0.1)
		for j in g.randi_range(1, 4):
			var pid: int = [1, 2, 3, 940][j - 1]
			var pos := Vector3(cx + snappedf(g.randf_range(-2.5, 2.5), 0.1), 1.0, cz + snappedf(g.randf_range(-2.5, 2.5), 0.1))
			var p = G.add_player(m, pid, pos)
			p.eliminated = g.randf() < 0.1
			if pid < 940:
				m.Net.peers.append(pid)
			var s: Dictionary = m._pstate(pid)
			s.st = [0, 0, 0, 1, 2][g.randi_range(0, 4)]
			s.hit_t = 9.0
			players.append([pid, G.v3(pos), p.eliminated, s.st])
		var pids: Array = m.pl.keys()
		var d := {"id": 7, "k": g.randi_range(0, 4), "x": cx + snappedf(g.randf_range(-2.0, 2.0), 0.1), "z": cz + snappedf(g.randf_range(-2.0, 2.0), 0.1),
			"y": 0.0, "yaw": 0.0, "r": 0.45, "tgt": pids[g.randi_range(0, pids.size() - 1)], "max": 300.0, "dmg_grab": 0.0, "hit": {},
			"dir": Vector2(1, 0) if g.randf() < 0.5 else Vector2(0, -1), "e": {"kind": "window", "w": g.randi_range(0, Floor.WINDOWS.size() - 1)}}
		m.crowd.z[7] = d
		var d0 = _j(d)
		var ops: Array = []
		for j in g.randi_range(3, 8):
			var hook: String = ["tear_board", "landed", "attack", "swipe", "pop", "reply_all", "grab_start", "grab_tick", "charge_start",
				"charge_hits", "crash", "legless"][g.randi_range(0, 11)]
			ops.append([hook, pids[g.randi_range(0, pids.size() - 1)], g.randi_range(0, Floor.WINDOWS.size() - 1)])
		var sd := 40090 + k
		seed(sd)
		var steps: Array = []
		for op in ops:
			var ret = null
			match str(op[0]):
				"tear_board":
					m.tear_board(op[2], d)
				"landed":
					m.crowd_landed(d)
				"attack":
					m.crowd_attack(d)
				"swipe":
					m.crowd_swipe(d)
				"pop":
					m.crowd_pop(d, op[1])
					m.crowd.z[7] = d   # (the pop killed it in the fake crowd: keep it for the next hooks)
				"reply_all":
					m._reply_all(d, op[1])
				"grab_start":
					ret = m.crowd_grab_start(d, op[1])
				"grab_tick":
					var r: Array = []
					for t in 30:
						r.append(m.crowd_grab_tick(d, 1.0 / 10.0))
					ret = r
				"charge_start":
					m.crowd_charge_start(d)
				"charge_hits":
					m.crowd_charge_hits(d)
				"crash":
					m.crowd_crash(d)
				"legless":
					m.crowd_legless(d)
			var ps: Array = []
			for pid in m.pl:
				var s2: Dictionary = m.pl[pid]
				ps.append([pid, s2.st, s2.hp, s2.get("grabbed_by", 0), s2.blame])
			steps.append({"ret": ret, "boards": m.boards.duplicate(), "players": ps, "swipes": m.swipes, "hurt_kind": m._hurt_kind,
				"zed": {"x": d.x, "z": d.z, "yaw": d.yaw, "grab": d.get("grab", 0), "dmg_grab": d.dmg_grab, "drag_to": _j(d.get("drag_to", null)),
					"drag_t": d.get("drag_t", null), "hit": _j(d.hit)}, "log": _j(m.log)})
			m.log.clear()
		items.append({"id": "hooks#%d" % k, "in": {"seed": sd, "dedicated": m.Net.dedicated, "doors": doors, "open": opened,
			"players": players, "zed": d0, "ops": ops}, "out": {"steps": steps, "after": randi()}})
	w.write_case("sessions", SRC, items)
