extends "res://tools/port_export/lunch_world.gd"
## P4-LW-01, area lunch_steer (GameDev's decision for LW-14 / LW-30: the pure half of the toys' steering in Core):
## scripts/modes/lunch_wars.gd 1424-1545 (_toys_tick): expiry, fliers' hover force, the kiddie pool, being held,
## stuns, the healing teddy, the magnet tank, the attack / target timers, turrets, the walk (lane points, the sandbox,
## glue, rally, SUGAR RUSH), facing (the yaw rate), hops and getting unstuck. The same fake world as lunch_world.gd:
## forces, impulses and the yaw rate are recorded (Unity applies them: the physics half), the bodies don't move by
## themselves (the sessions move them). A toy's facing is its basis (set by the "face" op). Pets and camps (LW-21 / 22)
## are recorded hooks; the sessions have none.
##   steer: scripted 3v3 sessions, _toys_tick every 0.1 s with the toys walked along between ticks.

const STEER_SHIMS := """
func _camp_tick(_id: int, _d: Dictionary, _dt: float) -> void:
	game.rec(["camp_tick"])

func _pet_tick(_id: int, _d: Dictionary, _dt: float) -> void:
	game.rec(["pet_tick"])
"""


func run(w) -> void:
	DirAccess.make_dir_recursive_absolute(DIR)
	var isrc := FileAccess.get_file_as_string("res://scripts/modes/lunch_items.gd")
	var hsrc := FileAccess.get_file_as_string("res://scripts/modes/lunch_heroes.gd")
	var f := FileAccess.open(DIR.path_join("lunch_items.gd"), FileAccess.WRITE)
	f.store_string(isrc)
	f.close()
	f = FileAccess.open(DIR.path_join("lunch_heroes.gd"), FileAccess.WRITE)
	f.store_string(hsrc.replace("Net.is_bot(", "m.net_is_bot(").replace("res://scripts/modes/lunch_items.gd", DIR.path_join("lunch_items.gd")))
	f.close()
	heroes_scr = load(DIR.path_join("lunch_heroes.gd"))
	items_scr = load(DIR.path_join("lunch_items.gd"))
	var cut = Cut.new()
	var pieces: Array = [SHIMS + STEER_SHIMS, cut.cut(LW, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS + ["_toys_tick"], "swaps": SWAPS})]
	scr = cut.build("lunch_steer", pieces)
	if scr == null or heroes_scr == null:
		w.failed = true
		return
	w.write_case("steer", SRC, _case_steer())
	scr = null
	heroes_scr = null
	items_scr = null


func _op(o, op: Array):
	match str(op[0]):
		"toys_tick":
			o._clock += float(op[1])
			o._toys_tick(float(op[1]))
			o._later_tick()
			return null
		"face":   # toy n, yaw: its basis
			_by(o, op[1]).global_basis = Basis(Vector3.UP, float(op[2]))
			return null
		"glue":   # toy n, until
			_by(o, op[1]).set_meta("glued", float(op[2]))
			return null
		"near_wp":   # toy n, dist: put it that far (+x) from its next lane point
			var d0: Dictionary = o.toys[_toy_id(o, int(op[1]))]
			var p0: Vector3 = d0.pts[d0.wp]
			d0.b.global_position = Vector3(p0.x + float(op[2]), d0.b.global_position.y, p0.z)
			return null
		"walk":   # every toy steps 0.4 m toward its next lane point (a stand-in for the physics)
			for id in o.toys:
				var d: Dictionary = o.toys[id]
				if not is_instance_valid(d.b) or d.u.get("turret", false):
					continue
				var pts: Array = d.pts
				var goal: Vector3 = pts[d.wp] if d.wp < pts.size() else o._at(1 - d.t, o.HOME)
				var to: Vector3 = goal - d.b.global_position
				to.y = 0.0
				if to.length() > 0.05:
					d.b.global_position += to.normalized() * minf(0.4, to.length())
			return null
	return super._op(o, op)


func _case_steer() -> Array:
	var out: Array = []
	# 1. a lane fight: robots, lobbers, a tank, a flier, a bunny (hops), a healing teddy, a magnet tank, a turret, a
	#    sugared toy and a rallied one, kids in the middle; ticks with the toys walked along
	var ops: Array = [["hero", 1, 0], ["hero", 2, 2], ["hero", -1, 1], ["hero", -4, 0], ["clock", 400.0],
		["move", ["b", 1], [-2.0, 0.9, 3.0]], ["move", ["b", 2], [3.0, 0.9, 2.0]], ["move", ["b", -1], [-6.0, 0.9, 1.0]], ["move", ["b", -4], [6.0, 0.9, 3.0]],
		["toy", 0, 2, 0, [-8.0, 0, 3.0], 0, 0], ["toy", 0, 0, -1, [-10.0, 0, 2.0], 0, 0], ["toy", 0, 0, -2, [-12.0, 0, 3.0], 0, 0],
		["toy", 0, 3, 1, [-9.0, 0, 5.0], 0, 0], ["toy", 0, 1, 2, [-11.0, 0, 4.0], 0, 0], ["toy", 0, 1, 3, [-13.0, 0, 1.0], 0, 0],
		["toy", 1, 2, 0, [-6.9, 0, 3.0], 0, 0, {"sugar": true}], ["toy", 1, 2, 3, [-7.5, 0, 1.0], 0, 0], ["toy", 1, 0, -4, [-5.0, 0, 5.0], 2, -1, {"until": 430.0, "dmg": 20.0, "force": true}],
		["toy", 1, 0, -1, [-4.0, 0, 4.0], 0, 0], ["rally", 1, [-6.0, 0, 3.0], 4.0, 0.3, 10.0],
		["face", ["toy", 0], 0.3], ["face", ["toy", 6], -2.0], ["hp", -1, 100.0], ["hp", 1, 200.0]]
	for i in 60:
		ops.append(["toys_tick", 0.1])
		if i % 3 == 2:
			ops.append(["walk"])
	out.append(_session("lane fight", 81, 3, PEOPLE, ops))
	# 2. the odd states: held (light / heavy / a boss), stunned, glued, in the kiddie pool (soft / robot), the sandbox,
	#    expired, stuck (hop and side push), sieging (past the last lane point), a dropped lunch near a magnet tank
	var ops2: Array = [["hero", 1, 0], ["hero", 2, 2], ["clock", 500.0],
		["toy", 0, 1, 1, [-20.0, 0, 30.0], 0, 0], ["toy", 0, 0, -2, [-22.0, 0, 30.0], 0, 0], ["toy", 0, 0, 4, [-24.0, 0, 30.0], 0, 0],
		["grabbers", ["toy", 0], 1], ["grabbers", ["toy", 1], 1], ["grabbers", ["toy", 2], 2],
		["toy", 0, 2, 0, [-20.0, 0, 34.0], 0, 0], ["stun", -1, 2.0], ["toy", 0, 2, 0, [-22.0, 0, 34.0], 0, 0], ["glue", ["toy", -1], 503.0],
		["toy", 0, 1, 1, [0.3, 0.4, -12.0], 0, 1], ["toy", 0, 2, 0, [-0.5, 0.4, -11.5], 0, 1], ["toy", 0, 2, 0, [1.0, 0, 2.0], 0, 0],
		["toy", 0, 2, 0, [-24.0, 0, 34.0], 0, 0, {"until": 500.2}], ["toy", 0, 1, 2, [-26.0, 0, 34.0], 0, 0], ["toy_set", -1, "hop", 0.05],
		["toy", 0, 2, 0, [-28.0, 0, 34.0], 0, 0], ["toy_set", -1, "wp", 9], ["toy", 0, 2, 3, [-30.0, 0, 34.0], 0, 0],
		["grab", 2, ["lunch", 0]], ["lunch_tick", 0.1], ["grab", 2, null], ["lunch_tick", 0.1], ["move", ["lunch", 0], [-28.0, 1.1, 36.0]],
		["toy", 1, 2, 3, [-29.0, 0, 37.0], 0, 0], ["vel", ["toy", 5], [0.0, 0.0, 0.0]]]
	for i in 40:
		ops2.append(["toys_tick", 0.1])
	ops2 += [["stun", 3, 0.0], ["toys_tick", 0.1], ["toys_tick", 1.0],
		# a healing teddy with a hurt kid and a hurt toy 3.5 m off; a turret on a tower; a flier 3.1 m above its kid;
		# a toy 2.2 m from its lane point; a toy crawling at 0.25 m/s
		["toy", 0, 1, 3, [-40.0, 0, 40.0], 0, 0], ["move", ["b", -1], [-36.5, 0.9, 40.0]], ["hp", -1, 100.0], ["toy", 0, 2, 0, [-40.0, 0, 43.5], 0, 0],
		["hurt_toy", -1, 30.0, 1, 0], ["toy", 1, 0, -4, [-12.0, 0, 4.2], 2, -1, {"until": 900.0, "dmg": 20.0, "force": true}],
		["toy", 1, 3, 1, [-50.0, 0, 50.0], 0, 0], ["move", ["toy", -1], [-50.0, 4.0, 50.0]], ["move", ["b", 1], [-50.8, 0.9, 50.0]],
		["toy", 0, 2, 0, [-30.0, 0, 20.0], 0, 0], ["near_wp", -1, 2.2], ["toy", 0, 2, 0, [-30.0, 0, 24.0], 0, 0], ["vel", ["toy", -1], [0.25, 0.0, 0.0]],
		["toy", 1, 3, 1, [-17.0, 0, 4.2], 0, 0], ["move", ["toy", -1], [-17.0, 4.3, 4.2]]]
	for i in 25:
		ops2.append(["toys_tick", 0.1])
	out.append(_session("odd states", 82, 3, PEOPLE, ops2))
	return out
