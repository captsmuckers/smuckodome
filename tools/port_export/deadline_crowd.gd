extends RefCounted
## Golden cases: the server half of games/deadline/crowd.gd (C#: port/core/Deadline/CrowdSim.cs, CrowdSim.Move.cs,
## CrowdWire.cs; tests: port/tests/Deadline/DeadlineCrowdTests.cs, cards P4-DL-12/13/14). Card P4-DL-11, part
## `deadline_crowd` (the round/downs sessions of game.gd are still to do: see port/PHASE4.md).
##   sessions: 10 seeded runs (global seed(s) first: spawn's randf_range, damage's randf). The real walk grid with a
##             seeded set of doors open; 1-4 standing targets (some moving every tick); coworkers spawned at
##             windows / vents / the stairs (game.gd's entry shapes) with kinds, hp and speeds from the session RNG;
##             then 360 ticks of 1/60 s of tick() with, every 37th tick, a damage(), every 91st a blast(), a lure now
##             and then and one kill(); clear_all() at the end. "in" lists every op; "out" has a snapshot of z every
##             30 ticks, every mode callback in order (the fake mode answers crowd_grab_tick / crowd_grab_start /
##             crowd_sees from the scripted bools in "in"), and every packet send() built (as bytes).
## crowd.gd extends Node3D and names the Net autoload: _cut.gd lifts the server functions into a RefCounted (send's
## delivery is swapped for appending the packet to `sent`).

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://games/deadline/crowd.gd"
const SRC := "games/deadline/crowd.gd"
const FUNCS := ["spawn", "alive", "tick", "_walk_cell", "_nearest_target", "_step", "_on_feet", "_lure_at", "_pursue",
	"_idle", "_move_grid", "_move_free", "_face", "_separate", "_nudge", "damage", "kill", "blast", "send", "clear_all"]
const CONSTS := ["KIND_NAMES", "KINDS", "SWIPE_R", "WALK", "JOG", "SPRINT", "SEND_HZ", "FLOW_HZ", "TEAR_T", "CRAWL_HP",
	"CRAWL_CHANCE", "CRAWL_SPD"]
const VARS := ["mode", "grid", "z", "targets", "flow", "lures", "_next_id", "_send_t", "_flow_t", "_deaths", "_ndeaths",
	"dance_t", "last_packet", "packets", "crawlers"]

const SHIMS := """
const Floor = preload("res://games/deadline/floor.gd")
var sent: Array = []


class FakeMode:
	var boards: Array = []
	var calls: Array = []
	var answers: Array = []   # scripted bools for crowd_grab_tick / crowd_grab_start / crowd_sees, in order (empty: false)
	func _a() -> bool:
		return bool(answers.pop_front()) if not answers.is_empty() else false
	func tear_board(w: int, d: Dictionary) -> void:
		calls.append(["tear_board", w, d.id])
		boards[w] = maxi(0, int(boards[w]) - 1)
	func crowd_landed(d: Dictionary) -> void:
		calls.append(["landed", d.id])
	func crowd_swipe(d: Dictionary) -> void:
		calls.append(["swipe", d.id])
	func crowd_attack(d: Dictionary) -> void:
		calls.append(["attack", d.id, d.tgt])
	func crowd_grab_tick(d: Dictionary, dt: float) -> bool:
		var a := _a()
		calls.append(["grab_tick", d.id, a])
		return a
	func crowd_charge_hits(d: Dictionary) -> void:
		calls.append(["charge_hits", d.id])
	func crowd_crash(d: Dictionary) -> void:
		calls.append(["crash", d.id])
	func crowd_pop(d: Dictionary, tgt: int) -> void:
		calls.append(["pop", d.id, tgt])
	func crowd_grab_start(d: Dictionary, tgt: int) -> bool:
		var a := _a()
		calls.append(["grab_start", d.id, tgt, a])
		return a
	func crowd_sees(d: Dictionary, tgt) -> bool:
		var a := _a()
		calls.append(["sees", d.id, a])
		return a
	func crowd_charge_start(d: Dictionary) -> void:
		calls.append(["charge_start", d.id])
	func crowd_boss(d: Dictionary, tgt, td: float, dt: float) -> void:
		calls.append(["boss", d.id, snappedf(td, 0.0001)])
	func crowd_legless(d: Dictionary) -> void:
		calls.append(["legless", d.id])
	func crowd_died(d: Dictionary, by: int, how: String, push: Vector2) -> void:
		calls.append(["died", d.id, by, how, [push.x, push.y]])
"""


static func _j(v):
	if v is Vector2:
		return [v.x, v.y]
	if v is Vector3:
		return [v.x, v.y, v.z]
	if v is PackedByteArray or v is PackedInt32Array:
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
	var c = Cut.new()
	var body: String = c.cut(PATH, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS,
		"swaps": {"send": [["\tif not Net.dedicated:\n\t\t_c_crowd(buf)\n\tfor pid in Net.players.keys():\n\t\tif pid != 1 and multiplayer.get_peers().has(pid):\n\t\t\trpc_id(pid, \"_c_crowd\", buf)", "\tsent.append(Array(buf))"]]}})
	var src := FileAccess.get_file_as_string(PATH)
	var enums := PackedStringArray()
	for l in src.split("\n"):
		if l.begins_with("enum {"):
			enums.append(l)
	var scr: GDScript = c.build("deadline_crowd", ["extends RefCounted", SHIMS, "\n".join(enums), body])
	if scr == null:
		return
	var Floor = preload("res://games/deadline/floor.gd")
	var Grid = preload("res://games/deadline/grid.gd")
	var g := RandomNumberGenerator.new()
	g.seed = 52617
	var items: Array = []
	for k in 10:
		var cr = scr.new()
		var mode = scr.get_script_constant_map()["FakeMode"].new()
		mode.boards.resize(Floor.WINDOWS.size())
		mode.boards.fill(Floor.BOARDS)
		cr.mode = mode
		cr.grid = Grid.new()
		var doors: Array = []
		for d in Floor.DOORS.size() + 1:
			if g.randf() < 0.5:
				doors.append(d)
				cr.grid.set_door(d, true)
		for j in 30:
			mode.answers.append(g.randf() < 0.4)
		var targets: Array = []
		for j in g.randi_range(1, 4):
			var tp := Vector2(snappedf(g.randf_range(-20.0, 20.0), 0.1), snappedf(g.randf_range(-6.0, 4.0), 0.1))
			targets.append([j + 1, tp])
		var moves: Array = []
		for t in targets:
			moves.append([snappedf(g.randf_range(-0.03, 0.03), 0.001), snappedf(g.randf_range(-0.03, 0.03), 0.001)])
		var spawns: Array = []
		for j in g.randi_range(3, 12):
			var kind: String = ["window", "window", "vent", "stairs"][g.randi_range(0, 3)]
			var e := {"kind": kind}
			if kind == "window":
				var wi := g.randi_range(0, Floor.WINDOWS.size() - 1)
				var geo: Array = Floor.window_geo(wi)
				e = {"kind": "window", "w": wi, "room": Floor.WINDOWS[wi][0], "pos": geo[0] - (geo[1] as Vector2) * 0.8}
			elif kind == "vent":
				var v: Array = Floor.VENTS[g.randi_range(0, Floor.VENTS.size() - 1)]
				e = {"kind": "vent", "room": v[0], "pos": Vector2(v[1], v[2])}
			else:
				e = {"kind": "stairs", "room": Floor.STAIRS[0], "pos": Vector2(Floor.STAIRS[1], Floor.STAIRS[2])}
			spawns.append([g.randi_range(0, 5), e, snappedf(g.randf_range(50.0, 800.0), 0.1), snappedf(g.randf_range(1.0, 4.5), 0.01), g.randi_range(0, 200)])
		var sd := 52000 + k
		var ops: Array = []
		var snaps: Array = []
		seed(sd)
		cr.targets = targets.duplicate(true)
		for step in 360:
			for sp in spawns:
				if int(sp[4]) == step:
					cr.spawn(int(sp[0]), sp[1], float(sp[2]), float(sp[3]))
			for i in cr.targets.size():
				cr.targets[i][1] = (cr.targets[i][1] as Vector2) + Vector2(moves[i][0], moves[i][1])
			if step % 37 == 20 and not cr.z.is_empty():
				var id: int = cr.z.keys()[step % cr.z.size()]
				var how: String = ["gun", "boom", "head", "melee"][step % 4]
				var r: int = cr.damage(id, 40.0 + step, Vector2(1.5, -0.5), 1 + step % 3, how, 0.5 if step % 2 == 0 else 0.0)
				ops.append(["damage", step, id, how, r])
			if step % 91 == 50:
				var hit: Array = cr.blast(Vector2(0.0, 0.0), 6.0, 120.0, 4.0, 2, "boom")
				ops.append(["blast", step, hit])
			if step == 120:
				cr.lures.append([Vector2(-5.0, 2.0), 8.0, 3.0, "cake"])
			if step == 200 and not cr.z.is_empty():
				var kid: int = cr.z.keys()[0]
				cr.kill(kid, Vector2(0.0, 2.0), 3, "melee")
				ops.append(["kill", step, kid])
			if step == 250:
				cr.dance_t = 1.0
			cr.tick(1.0 / 60.0)
			if step % 30 == 29:
				var zs: Array = []
				for id in cr.z:
					zs.append(_j(cr.z[id]))
				snaps.append([step, zs, Array(cr.flow).reduce(func(a, b): return a + b, 0), cr.crawlers])
		cr.clear_all()
		cr.send()
		items.append({"id": "crowd#%d" % k, "in": {"seed": sd, "doors": doors, "answers": mode.answers.duplicate(), "targets": _j(targets),
			"moves": moves, "spawns": _j(spawns), "boards": Floor.BOARDS},
			"out": {"ops": ops, "snaps": snaps, "calls": mode.calls, "sent": cr.sent, "packets": cr.packets, "boards": mode.boards, "after": randi()}})
	w.write_case("sessions", SRC, items)
