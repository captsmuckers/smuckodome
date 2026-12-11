extends "res://tools/port_export/lunch_world.gd"
## P4-LW-01, area lunch_bots (cards P4-LW-20 pings, 23 bot routes and the driver, 24 the bot plan, 25 pushes and
## steals): scripts/modes/lunch_wars.gd 2697-2830 + 2836-3925, plus the bits of the jungle the plan reads (truck_up,
## _camp_for, is_wes: no camps in these sessions) and _kids_up / _towers_up. The same fake world as lunch_world.gd
## (this extends it), with more functions cut, bot brains, team pushes, the bots' inputs and pings in the snapshot,
## and fake world buttons (a fixed spot per TOY CHEST send button; a press goes through the mode's button_enabled /
## button_refused / on_button, like world_buttons.gd).
##   route:  _zone, _bot_route, _detour, _seg_hits_box, _carry_route over grids of points.
##   plan:   scripted 3v3 sessions: one bot's _bot_plan (and walkie, buyback, lane target, shop, sends) in each
##           situation (napping, carrying a wall, carrying their lunch, ours stolen / dropped, hurt, threats at home,
##           fallen walls, pushes, sends, fights, the lane).
##   push:   _push_tick (timers, won fights, waves, lanes, backing off), _bot_push_plan (escorts, steals, the roof,
##           defenders, walls, towers, the lane), _steal_window / _edge / _rating / _big_wave_lane / gaps / fronts.
##   pings:  ping (rate, kinds, recipients), _bots_answer, _bot_ping_plan.
##   drive:  _bots_tick every 0.1 s for 12 s of a whole 3v3 match moment: plans, inputs, abilities, items, presses.

const MORE_CONSTS := ["WALKIE_FAR", "WALKIE_SAVE", "WALKIE_LAND", "PUSH_FIRST", "PUSH_GAP", "PUSH_LEN", "PUSH_MAX", "STEAL_AT", "WON_EDGE",
	"LOST_EDGE", "SIEGE_EDGE", "GO_EDGE", "CARRY_T", "CRUSH_EDGE", "BEHIND", "AHEAD", "PING_RATE", "PING_WINDOW", "PING_BOT_T", "PING_KINDS"]
const MORE_VARS := ["_push", "walkies", "_ping_log", "pings_sent", "camps"]
const MORE_FUNCS := ["_slot_team", "on_button", "button_enabled", "button_refused", "_can_pick", "_random_hero", "_team_heroes",
	# 20 pings
	"ping", "_ping_kind", "_send_ping", "_bots_answer", "_bot_ping_plan",
	# 23 routes and the driver
	"_bots_tick", "_bot_lane", "_bot", "_zone", "_bot_route", "_detour", "_seg_hits_box", "_hp_frac",
	# 24 the plan
	"_bot_plan", "_walkie_ready", "_bot_walkie", "_bot_buyback", "_bot_lane_target", "_bot_shop", "_enemy_fed", "_bot_send", "_kids_near",
	"truck_up", "_camp_for", "is_wes", "_kids_up",
	# 25 pushes and steals
	"_push_tick", "_dbg_push", "_towers_up", "_repairers", "_mate_repairs", "_escort_target", "_steal_window", "_wave_power", "_kid_power",
	"_team_power", "_rating", "_edge", "_big_wave_lane", "_in_box", "_gap_door", "_carry_route", "_steal_goal", "_bot_push_plan", "_wall_hp",
	"_front_x", "_nearest_enemy", "_nearest_gap"]
const MORE_SWAPS := {
	"on_button": [["rpc_id(pid, \"_c_shop\")", "game.rec([\"c_shop_rpc\", pid])"], ["_c_shop()", "game.rec([\"c_shop_local\", pid])"]],
	"_bots_tick": [["OS.has_environment(\"LW_DEBUG\")", "false"]],
	"_bot_walkie": [["OS.has_environment(\"LW_DEBUG\")", "false"], ["var slot := LunchItems.has(", "var slot: int = LunchItems.has("]],
	"_walkie_ready": [["var slot := LunchItems.has(", "var slot: int = LunchItems.has("]],
	"_dbg_push": [["OS.has_environment(\"LW_DEBUG\")", "false"]],
	"_send_ping": [["\t\t\tif ui != null:\n\t\t\t\tui.show_ping(k, at, pid)", "\t\t\tgame.rec([\"show_ping\", k, game.v(at), pid])"],
		["rpc_id(q.peer_id, \"_c_ping\", k, at, pid)", "game.rec([\"c_ping\", q.peer_id, k, game.v(at), pid])"]],
}

const DEBUG_SHIMS := """# ---- LW_DEBUG prints only (switched off): never called
func _kids_up(_t: int) -> int:
	return 0

func _edge(_t: int, _r: float) -> float:
	return 0.0

func _hp_frac(_pid: int) -> float:
	return 0.0

func _kids_near(_t: int, _pos: Vector3, _r: float) -> int:
	return 0
"""


## The world buttons: a fixed spot per TOY CHEST send key, a press through the mode (world_buttons.gd).
class FakeButtons:
	extends RefCounted
	var g = null
	var mode = null
	func pos_of(key: String) -> Vector3:
		if not key.begins_with("m|send."):
			return Vector3.INF
		var p := key.get_slice("|", 1).split(".")
		var t := int(p[1])
		var lane := int(p[2])
		var i := int(p[3])
		var c: Vector2 = mode.CHEST[lane]
		return mode._at(t, Vector2(c.x - 1.2 + 0.4 * i, c.y - 1.0), 1.0)
	func spot_for(key: String, back := 1.3) -> Vector3:
		var at := pos_of(key)
		if not at.is_finite():
			return Vector3.INF
		var p := at + Vector3.FORWARD * back
		return Vector3(p.x, 0.95, p.z)
	func press(pid: int, tid: String, bid: String) -> String:
		var r := ""
		if not mode.button_enabled(pid, bid):
			mode.button_refused(pid, bid, "disabled")
			r = "disabled"
		else:
			mode.on_button(pid, bid)
		g.rec(["press", pid, tid, bid, r])
		return r
	func flash(pid: int, m: String, bid: String, text: String) -> void:
		g.rec(["flash", pid, m, bid, text])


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
	var shims: String = SHIMS.replace(DEBUG_SHIMS, "") + "\nvar buttons = null\n"
	if shims == SHIMS + "\nvar buttons = null\n":
		printerr("lunch_bots: lunch_world.gd's debug shims changed shape")
		w.failed = true
		return
	var swaps: Dictionary = SWAPS.duplicate()
	for k in MORE_SWAPS:
		swaps[k] = MORE_SWAPS[k]
	var cut = Cut.new()
	var pieces: Array = [shims, cut.cut(LW, {"consts": CONSTS + MORE_CONSTS, "vars": VARS + MORE_VARS, "funcs": FUNCS + MORE_FUNCS, "swaps": swaps})]
	scr = cut.build("lunch_bots", pieces)
	if scr == null or heroes_scr == null:
		w.failed = true
		return
	w.write_case("route", SRC, _case_route())
	for c in ["plan", "push", "pings", "drive", "probes"]:
		w.write_case(c, SRC, call("_case_" + c))
	scr = null
	heroes_scr = null
	items_scr = null


func _world(seed_v: int, size: int, people: Array):
	var o = super._world(seed_v, size, people)
	var b := FakeButtons.new()
	b.g = o.game
	b.mode = o
	o.buttons = b
	return o


func _free(o) -> void:
	o.buttons.mode = null
	o.buttons.g = null
	super._free(o)


## _jv, with Vector3.INF (a brain's "no wall") as the string "INF": JSON has no infinity.
static func _bj(x):
	if typeof(x) == TYPE_VECTOR3 and not (x as Vector3).is_finite():
		return "INF"
	if typeof(x) == TYPE_DICTIONARY:
		var o := {}
		for k in x:
			o[str(k)] = _bj(x[k])
		return o
	if typeof(x) == TYPE_ARRAY:
		return (x as Array).map(func(y): return _bj(y))
	return _jv(x)


func _snap(o) -> Dictionary:
	var s := super._snap(o)
	var brains := {}
	for t in 2:
		for sl in o.slots[t]:
			brains[str(sl.pid)] = _bj(sl.brain)
	s["brains"] = brains
	s["push"] = [_bj(o._push[0]), _bj(o._push[1])]
	var inp := {}
	for pid in o.game.inputs:
		inp[str(pid)] = _bj(o.game.inputs[pid])
	s["inputs"] = inp
	s["walkies"] = o.walkies.duplicate()
	s["pings_sent"] = _bj(o.pings_sent)
	s["ping_log"] = _bj(o._ping_log)
	return s


func _op(o, op: Array):
	var g = o.game
	match str(op[0]):
		"bots_tick":
			o._clock += float(op[1])
			o._bots_tick(float(op[1]))
			o._later_tick()
			return null
		"bot":
			var s0 = o._slot_of(int(op[1]))
			o._bot(o._slot_team(s0), s0, float(op[2]))
			return null
		"brain":   # pid, key, value (refs resolve; "INF" -> Vector3.INF; [x,y,z] -> a Vector3 for goal / wall)
			var v = op[3]
			if v is String and v == "INF":
				v = Vector3.INF
			elif v is Array and v.size() == 3 and str(op[2]) in ["goal", "wall"]:
				v = _v3(v)
			elif v is Array and v.size() == 2 and v[0] is String:
				v = _by(o, v)
			elif v is Dictionary and str(op[2]) == "ping":
				v = (v as Dictionary).duplicate()
				v.at = _v3(v.at)
			o._slot_of(int(op[1])).brain[str(op[2])] = v
			return null
		"push_set":   # t, key, value
			o._push[int(op[1])][str(op[2])] = op[3]
			return null
		"plan":
			var s = o._slot_of(int(op[1]))
			var t: int = o._slot_team(s)
			o._bot_plan(t, s, _p(o, op[1]), s.brain)
			o._bot_walkie(t, s, _p(o, op[1]), s.brain)
			return null
		"push_tick":
			o._push_tick(int(op[1]))
			return null
		"push_plan":
			var s2 = o._slot_of(int(op[1]))
			return o._bot_push_plan(o._slot_team(s2), s2, _p(o, op[1]), s2.brain)
		"lane_target":
			var s3 = o._slot_of(int(op[1]))
			return _ref(o._bot_lane_target(o._slot_team(s3), s3, _p(o, op[1]).global_position))
		"shop":
			var s4 = o._slot_of(int(op[1]))
			o._bot_shop(o._slot_team(s4), s4, s4.brain)
			return null
		"fed":
			var s5 = o._slot_of(int(op[1]))
			return o._enemy_fed(o._slot_team(s5), int(op[1]))
		"send_bot":
			var s6 = o._slot_of(int(op[1]))
			return o._bot_send(o._slot_team(s6), s6, s6.brain)
		"buyback_bot":
			var s7 = o._slot_of(int(op[1]))
			o._bot_buyback(o._slot_team(s7), s7, _p(o, op[1]))
			return null
		"ping":
			return o.ping(int(op[1]), _v3(op[2]))
		"ping_kind":
			return o._ping_kind(int(op[1]), _v3(op[2]))
		"ping_plan":
			var s8 = o._slot_of(int(op[1]))
			return o._bot_ping_plan(o._slot_team(s8), s8, _p(o, op[1]), s8.brain)
		"bot_client":
			o.Net.bots[int(op[1])] = true
			return null
		"strength":   # t: the numbers the pushes read
			var t2 := int(op[1])
			return [o._edge(t2, 0.0), o._edge(t2, 8.0), o._edge(t2, 20.0), o._rating(t2), o._team_power(t2), o._team_power(t2, true, 4.0), o._kids_up(t2),
				o._kids_near(t2, _v3(op[2]), 9.0), o._wave_power(t2, _v3(op[2]), 14.0), o._big_wave_lane(t2), o._steal_window(t2), o._front_x(t2, 0),
				o._front_x(t2, 1), o._wall_hp(t2), o._repairers(t2), o._towers_up(t2), o.truck_up()]
		"gaps":   # t, pos
			var p3 := _v3(op[2])
			return _bj([o._in_box(p3, int(op[1])), o._gap_door(int(op[1]), p3), o._nearest_gap(int(op[1]), p3), _ref(o._nearest_enemy(int(op[1]), p3, 9.0)),
				o._carry_route(int(op[1]), p3)])
		"steal_goal":
			var s9 = o._slot_of(int(op[1]))
			return _bj(o._steal_goal(o._slot_team(s9), _p(o, op[1]).global_position, s9.brain))
		"escort":   # t, carrier pid
			return _ref(o._escort_target(int(op[1]), _p(o, op[2])))
		"me":
			o.Net.me = int(op[1])
			return null
		"clear_items":
			o.heroes.kid(int(op[1])).items = [{}, {}, {}, {}, {}, {}]
			return null
		"lunch_state":
			o.lunch_state[int(op[1])] = int(op[2])
			return null
	return super._op(o, op)


# ------------------------------------------------------------------ cases

func _case_route() -> Array:
	var o = _world(61, 3, PEOPLE)
	var pts: Array = []
	for x in [-50.0, -44.0, -40.5, -31.0, -29.0, -20.0, -15.0, -8.0, -4.0, -1.0, 0.0, 2.0, 5.0, 12.0, 25.0, 30.0, 33.0, 42.0, 46.5, 49.0]:
		for z in [-20.0, -16.25, -14.0, -13.3, -12.6, -10.0, -8.3, -7.0, -5.8, -3.0, 0.0, 2.5, 4.5, 6.0, 10.0]:
			pts.append(Vector3(x, 0.9, z))
	var zones: Array = []
	for p in pts:
		zones.append(o._zone(p))
	var routes: Array = []
	var goals := [Vector3(-45, 0, 0), Vector3(45, 0, 0), Vector3(-15, 0, -10), Vector3(15, 0, -10), Vector3(0, 0, -16.25), Vector3(0, 0, 3),
		Vector3(-39, 0, 5.5), Vector3(48, 0, -3), Vector3(1, 0, -8), Vector3(-10, 0, -11), Vector3(30, 0, 2)]
	for i in pts.size():
		if i % 3 != 0:
			continue
		var p: Vector3 = pts[i]
		var row: Array = []
		for gl in goals:
			row.append(_jv(o._bot_route(p, gl)))
		routes.append(row)
	var detours: Array = []
	for p in [Vector3(-47, 0, -5), Vector3(-47, 0, 3.7), Vector3(-41, 0, 0), Vector3(-45, 0, 4.5), Vector3(-50, 0, 0), Vector3(-44, 0, 1), Vector3(47, 0, 4.4),
		Vector3(40.5, 0, -0.5), Vector3(49.5, 0, 2.0), Vector3(-45.5, 0, -4.4), Vector3(-41.3, 0, 4.4)]:
		var row2: Array = []
		for gl in [Vector3(-39, 0, 5.5), Vector3(-50, 0, 12), Vector3(-29, 0, 0), Vector3(-45, 0, 0), Vector3(50, 0, -3), Vector3(39, 0, 5.5), Vector3(29, 0, -16.25)]:
			row2.append(_jv(o._detour(p, gl)))
		detours.append(row2)
	var segs: Array = []
	for a in [Vector2(-50, 0), Vector2(-45, -10), Vector2(-40, 3.6), Vector2(-45, 0)]:
		for b in [Vector2(-40, 0), Vector2(-45, 10), Vector2(-50, 3.6), Vector2(-30, -5), Vector2(-45, -1)]:
			segs.append(o._seg_hits_box(a, b, Vector2(-45, 0), 3.7))
	var carries: Array = []
	for state in [[], [[1, 0]], [[1, 2], [1, 3]], [[1, 0], [1, 1], [1, 2]]]:
		for k in state:
			_op(o, ["kill_tower", k[0], k[1]])
		o.game.flush()
		var row3: Array = []
		for p in [Vector3(44, 0, 0), Vector3(36, 0, -10), Vector3(20, 0, -16.25), Vector3(20, 0, 3), Vector3(0, 0, -9), Vector3(-35, 0, 2), Vector3(5, 0, -16)]:
			row3.append(_jv(o._carry_route(0, p)))
		carries.append(row3)
	_free(o)
	return [{"id": "zones", "in": {"pts": _jv(pts)}, "out": zones}, {"id": "routes", "in": {"goals": _jv(goals)}, "out": routes},
		{"id": "detours", "in": {}, "out": detours}, {"id": "segs", "in": {}, "out": segs}, {"id": "carry", "in": {}, "out": carries}]


## Bots: RED -1 -2, BLUE -4 -5 (people 1, 2). Heroes: -1 BRI, -2 BEA, -4 KEV, -5 SADIE.
const SETUP := [["hero", 1, 0], ["hero", 2, 2], ["hero", -1, 1], ["hero", -2, 5], ["hero", -4, 0], ["hero", -5, 2], ["gates_open"],
	["bot", -1, 0.0], ["bot", -2, 0.0], ["bot", -4, 0.0], ["bot", -5, 0.0]]


func _case_plan() -> Array:
	var ops: Array = SETUP.duplicate(true)
	ops += [["clock", 100.0],
		# the lane, a fight with the numbers, a fight without, last hits
		["move", ["b", -1], [-10.0, 0.9, 3.0]], ["toy", 0, 2, 0, [-9.0, 0, 3.0], 0, 0], ["toy", 1, 2, 0, [-6.0, 0, 3.0], 0, 0], ["toy", 1, 0, -1, [-7.5, 0, 2.0], 0, 0],
		["plan", -1], ["lane_target", -1], ["hurt_toy", 1, 50.0, 0, 0], ["lane_target", -1], ["move", ["b", -4], [-6.0, 0.9, 4.0]], ["plan", -1],
		["move", ["b", 1], [-9.5, 0.9, 4.0]], ["plan", -1], ["move", ["b", 1], [-40.0, 0.9, 0.0]], ["move", ["b", -5], [-7.0, 0.9, 5.0]], ["plan", -1],
		["hp", -4, 50.0], ["plan", -1], ["move", ["b", -4], [40.0, 0.9, 0.0]], ["move", ["b", -5], [40.0, 0.9, 2.0]],
		# behind on levels: farm our half; under an enemy tower without toys
		["xp", -4, 3000.0], ["xp", -5, 3000.0], ["move", ["b", -1], [10.0, 0.9, 3.0]], ["plan", -1], ["xp", -1, 9000.0], ["xp", -2, 9000.0], ["xp", 1, 9000.0],
		["move", ["toy", 0], [14.0, 0, 4.0]], ["plan", -1],
		# hurt: home / recall / shop (in the yard)
		["move", ["b", -1], [5.0, 0.9, 0.0]], ["hp", -1, 30.0], ["plan", -1], ["hp", -1, 30.0], ["move", ["b", -1], [-45.0, 0.9, 8.0]], ["wallet", -1, 900.0],
		["plan", -1], ["hp", -1, 330.0], ["plan", -1],
		# napping (buyback: our lunch carried off), a wall to carry, their lunch in hand, ours stolen, ours dropped
		["nap", -1, 140.0], ["wallet", -1, 2000.0], ["grab", 2, ["lunch", 0]], ["lunch_tick", 0.1], ["plan", -1], ["buyback_bot", -1], ["grab", 2, null],
		["lunch_tick", 0.1], ["lunch_home", 0], ["nap", -1, 0.0], ["kill_tower", 0, 0], ["kill_tower", 0, 1], ["damage_piece", 0, 1, 600.0, 1, 2],
		["move", ["b", -1], [-42.0, 0.9, 1.0]], ["grab", -1, ["pc", 0, 1]], ["plan", -1], ["clock", 125.0], ["plan", -1], ["grab", -1, null],
		["move", ["b", -1], [-38.0, 0.9, 6.0]], ["plan", -1], ["plan", -1], ["clock", 141.0], ["plan", -1], ["clock", 172.0], ["plan", -1],
		["grab", -1, ["lunch", 1]], ["plan", -1], ["grab", -1, null], ["move", ["b", 2], [-30.0, 0.9, 0.0]], ["grab", 2, ["lunch", 0]], ["lunch_tick", 0.1],
		["plan", -1], ["grab", 2, null], ["lunch_tick", 0.1], ["plan", -1], ["lunch_home", 0],
		# threats at home; the walkie to a far job
		["move", ["b", -1], [-30.0, 0.9, 0.0]], ["toy", 1, 0, 0, [-42.0, 0, 9.0], 0, 0], ["plan", -1], ["kill_toy", -1, 0, 0, false],
		["buy", -1, "walkie"], ["move", ["b", -1], [-48.0, 0.9, 10.0]], ["toy", 0, 2, 0, [10.0, 0, 3.0], 0, 0], ["plan", -1],
		# sends: rich in the yard, the walk to the chest and the press
		["clock", 400.0], ["wallet", -2, 1500.0], ["move", ["b", -2], [-40.0, 0.9, 8.0]], ["brain", -2, "send_t", 0.0], ["fed", -2], ["send_bot", -2],
		["plan", -2], ["shop", -2], ["move", ["b", -2], [-34.4, 0.9, 9.7]], ["bot", -2, 0.1], ["fed", -4], ["kid_set", 1, "streak", 0]]
	return [_session("plan", 71, 3, PEOPLE, ops)]


func _case_push() -> Array:
	var ops: Array = SETUP.duplicate(true)
	ops += [["push_tick", 0], ["push_tick", 1], ["strength", 0, [0.0, 0, 0.0]], ["clock", 80.0], ["push_tick", 0],
		["clock", 300.0], ["push_tick", 0], ["push_set", 0, "next", 250.0], ["push_tick", 0], ["plan", -1], ["plan", -2],
		["move", ["b", -1], [12.0, 0.9, 3.0]], ["move", ["b", -2], [13.0, 0.9, 2.0]], ["toy", 0, 2, 0, [14.0, 0, 4.0], 0, 0], ["toy", 0, 2, 0, [15.0, 0, 3.0], 0, 0],
		["push_plan", -1], ["push_plan", -2], ["push_tick", 0], ["strength", 0, [14.0, 0, 4.0]],
		# a lost fight backs off; the push ends
		["nap", -1, 400.0], ["nap", -2, 400.0], ["clock", 312.0], ["push_tick", 0], ["clock", 420.0], ["push_tick", 0], ["nap", -1, 0.0], ["nap", -2, 0.0],
		# their walls open: the roof, defenders, walls, the steal window and the thief
		["kill_tower", 1, 0], ["kill_tower", 1, 1], ["clock", 700.0], ["nap", 2, 900.0], ["nap", -4, 900.0], ["nap", -5, 900.0], ["push_set", 0, "next", 0.0],
		["push_tick", 0], ["move", ["b", -1], [38.0, 0.9, 1.0]], ["move", ["b", -2], [38.5, 0.9, -1.0]], ["push_plan", -1], ["strength", 0, [45.0, 0, 0.0]],
		["damage_piece", 1, 1, 600.0, 0, 1], ["push_plan", -1], ["push_plan", -2], ["gaps", 1, [38.0, 0.9, 1.0]], ["steal_goal", -1],
		["brain", -1, "do", "steal"], ["bot", -1, 0.1], ["move", ["b", -1], [44.0, 0.9, 0.2]], ["steal_goal", -1], ["bot", -1, 0.1],
		["grab", -1, ["lunch", 1]], ["lunch_tick", 0.1], ["plan", -1], ["steal_goal", -1], ["bot", -1, 0.1], ["push_plan", -2], ["escort", 0, -1],
		["grab", -1, null], ["lunch_tick", 0.1], ["push_plan", -2], ["lunch_home", 1],
		# defenders up: no window; take the fight to them, or back off
		["nap", 2, 0.0], ["nap", -4, 0.0], ["nap", -5, 0.0], ["move", ["b", -4], [41.0, 0.9, 3.0]], ["push_plan", -1], ["strength", 0, [45.0, 0, 0.0]],
		["xp", -4, 9000.0], ["xp", -5, 9000.0], ["xp", 2, 9000.0], ["push_plan", -1], ["push_tick", 0],
		# a lane push on the alley: its next tower, our toys tanking it
		["clock", 900.0], ["push_set", 0, "on", true], ["push_set", 0, "until", 999.0], ["push_set", 0, "lane", 1], ["push_set", 0, "start", 890.0],
		["lunch_home", 1], ["damage_piece", 1, 1, -1000.0, 0, 1], ["move", ["b", -2], [5.0, 0.9, -16.0]], ["push_plan", -2],
		["toy", 0, 2, 0, [15.0, 0, -17.0], 0, 1], ["toy", 0, 2, 0, [15.5, 0, -18.0], 0, 1], ["push_plan", -2], ["push_tick", 1], ["strength", 1, [0.0, 0, 0.0]]]
	return [_session("push", 72, 3, PEOPLE, ops)]


func _case_pings() -> Array:
	var ops: Array = SETUP.duplicate(true)
	ops += [["clock", 200.0], ["move", ["b", -1], [-10.0, 0.9, 0.0]], ["move", ["b", -2], [-20.0, 0.9, -16.0]], ["move", ["b", -4], [5.0, 0.9, 2.0]],
		["ping_kind", 0, [5.0, 0, 2.0]], ["ping_kind", 0, [0.0, 0, 30.0]], ["ping_kind", 0, [16.0, 0, 4.2]], ["ping_kind", 0, [-16.0, 0, 4.2]], ["ping_kind", 0, [-44.0, 0, 1.0]],
		["ping_kind", 0, [44.0, 0, 1.0]], ["toy", 1, 2, 0, [0.0, 0, 8.0], 0, 0], ["ping_kind", 0, [0.5, 0, 8.0]],
		["ping", 1, [5.0, 0, 2.0]], ["ping", 1, [0.0, 0, 3.0]], ["ping", 1, [99.0, 0, -99.0]], ["ping", 1, [1.0, 0, 1.0]], ["clock", 207.0], ["ping", 1, [-16.0, 0, 4.2]],
		["ping", 9, [0.0, 0, 0.0]], ["ping", -1, [0.0, 0, 0.0]], ["bot_client", 2], ["ping", 2, [0.0, 0, 0.0]], ["later_tick", 1.5],
		["ping_plan", -1], ["ping_plan", -2], ["move", ["b", -1], [5.5, 0.9, 2.5]], ["ping_plan", -1], ["move", ["b", -4], [40.0, 0.9, 0.0]], ["ping_plan", -1],
		["clock", 215.0], ["ping_plan", -1], ["clock", 222.0], ["ping_plan", -1], ["ping", 1, [16.0, 0, 4.2]], ["move", ["b", -1], [12.0, 0.9, 4.0]], ["ping_plan", -1],
		["plan", -1], ["plan", -2], ["nap", -2, 999.0], ["clock", 230.0], ["ping", 1, [0.0, 0, 0.0]]]
	return [_session("pings", 73, 3, PEOPLE, ops)]


## One precise situation per threshold the sessions above don't pin down (pings, the driver, the plan, pushes).
func _case_probes() -> Array:
	var ops: Array = SETUP.duplicate(true)
	ops += [["clock", 300.0], ["move", ["b", -1], [-10.0, 0.9, 30.0]], ["move", ["b", -2], [-10.0, 0.9, 34.0]], ["move", ["b", 1], [-10.0, 0.9, 38.0]],
		["move", ["b", -4], [10.0, 0.9, 30.0]], ["move", ["b", -5], [10.0, 0.9, 34.0]], ["move", ["b", 2], [10.0, 0.9, 38.0]],
		# pings: a kid 3 m off, a home 5.5 m off, the clamp, a dedicated host, arrived 5.5 s ago, 6.5 m off, an enemy 8.5 m off
		["ping_kind", 0, [13.0, 0, 30.0]], ["ping_kind", 0, [39.5, 0, 0.0]], ["clock", 310.0], ["ping", 1, [3.0, 0, 20.0]], ["me", 99],
		["ping", 1, [3.0, 0, -2.0]], ["me", 1],
		["brain", -1, "ping", {"at": [-10.0, 0.0, 30.0], "kind": "here", "until": 400.0, "arrived": 304.5}], ["ping_plan", -1],
		["brain", -1, "ping", {"at": [-10.0, 0.0, 23.5], "kind": "here", "until": 400.0, "arrived": -1.0}], ["ping_plan", -1],
		["toy", 1, 2, 0, [-10.0, 0, 15.0], 0, 0], ["brain", -1, "ping", {"at": [-10.0, 0.0, 23.5], "kind": "here", "until": 400.0, "arrived": -1.0}],
		["ping_plan", -1], ["kill_toy", -1, 0, 0, false], ["clock", 330.0],
		# the driver: keep-away range (5.8 m), reach (7.2 m), the close radius (0.55 m), a press 2.3 m off
		["move", ["b", -4], [-4.2, 0.9, 30.0]], ["brain", -1, "do", "fight"], ["brain", -1, "tgt", ["b", -4]], ["brain", -1, "think", 99.0], ["bot", -1, 0.1],
		["move", ["b", -4], [-2.8, 0.9, 30.0]], ["bot", -1, 0.1], ["brain", -1, "do", "home"], ["brain", -1, "tgt", null],
		["brain", -1, "goal", [-10.0, 0.0, 30.55]], ["bot", -1, 0.1], ["move", ["b", -2], [-32.1, 0.9, 8.7]], ["brain", -2, "do", "press"],
		["brain", -2, "key", "m|send.0.0.0"], ["brain", -2, "think", 99.0], ["bot", -2, 0.1], ["brain", -1, "think", 1.0], ["brain", -2, "think", 1.0],
		# pushes: the start window (76 s), the +8 s hold
		["clock", 76.0], ["push_tick", 0], ["push_set", 0, "next", 0.0], ["push_tick", 0], ["push_set", 0, "until", 80.0], ["lunch_state", 1, 1],
		["push_tick", 0], ["lunch_state", 1, 0], ["push_set", 0, "on", false], ["clock", 340.0],
		# the plan: hurt (0.27), still healing (0.85), a threat 12 m from home with the bot 25 m off, a melee lane spot
		["move", ["b", -4], [10.0, 0.9, 30.0]], ["hp", -1, 67.5], ["brain", -1, "healing", false], ["plan", -1], ["brain", -1, "do", ""],
		["kid_set", -1, "chan", {}], ["hp", -1, 212.5],
		["brain", -1, "healing", true], ["plan", -1], ["hp", -1, 250.0], ["brain", -1, "healing", false], ["brain", -1, "do", ""],
		["kid_set", -1, "chan", {}],
		["move", ["b", -1], [-20.0, 0.9, 0.0]], ["toy", 1, 2, 0, [-33.0, 0, 0.0], 0, 0], ["plan", -1], ["kill_toy", -1, 0, 0, false],
		["move", ["b", -2], [-20.0, 0.9, -12.0]], ["plan", -2],
		# gaps and the carry: in the box (2.7 m), a kid 7.8 m off, the road clamp on the way home
		["move", ["b", 1], [34.5, 0.9, 0.0]], ["gaps", 1, [42.3, 0.9, 0.0]], ["move", ["b", 1], [-10.0, 0.9, 38.0]],
		["brain", -1, "do", "steal_run"], ["move", ["b", -1], [10.0, 0.9, -3.8]], ["steal_goal", -1],
		# their walls open: the thief's "inside" (6 m from their home), an escort 30 m off
		["kill_tower", 1, 0], ["kill_tower", 1, 1], ["damage_piece", 1, 0, 600.0, 0, 1], ["brain", -1, "do", "steal"], ["brain", -1, "inside", true],
		["move", ["b", -1], [39.0, 0.9, 0.5]], ["steal_goal", -1], ["move", ["b", 1], [34.5, 0.9, 0.0]], ["grab", 1, ["lunch", 1]], ["lunch_tick", 0.1],
		["move", ["b", -2], [4.5, 0.9, 0.0]], ["push_plan", -2], ["grab", 1, null], ["lunch_tick", 0.1], ["lunch_home", 1],
		# a push at their clubhouse: the roof at 40% HP, the door bias, the lane's advance (with and without the group's front)
		["clock", 400.0], ["push_set", 0, "on", true], ["push_set", 0, "until", 999.0], ["push_set", 0, "start", 400.0], ["push_set", 0, "lane", 0],
		["push_set", 0, "gx", -999.0], ["tower_set", 1, 4, "hp", 720.0], ["move", ["b", -1], [39.5, 0.9, 2.6]], ["push_plan", -1],
		["tower_set", 1, 4, "hp", 1800.0], ["push_plan", -1], ["move", ["b", -1], [25.0, 0.9, 0.0]], ["push_plan", -1], ["push_set", 0, "gx", 20.0],
		["push_plan", -1],
		# the thief's HP bar (0.6) with a steal window: their roof down, 2 of theirs up, 3 of ours there
		["clock", 700.0], ["kill_tower", 1, 4], ["wallet", -1, 150.0], ["wallet", -2, 150.0], ["wallet", 1, 150.0], ["nap", 2, 1999.0],
		["move", ["b", 1], [38.0, 0.9, -4.0]], ["move", ["b", -2], [38.0, 0.9, 4.0]], ["move", ["b", -1], [40.0, 0.9, 3.0]], ["hp", -1, 150.0],
		["push_set", 0, "thief", 0], ["push_plan", -1], ["nap", 2, 0.0],
		# the bots' lane spot when behind, last hits, a walkie to a far job, a buyback 10 s from waking
		["xp", -4, 9000.0], ["xp", -5, 9000.0], ["xp", 2, 9000.0], ["push_set", 0, "on", false], ["move", ["b", -1], [-20.0, 0.9, 0.0]],
		["move", ["b", -2], [-20.0, 0.9, -12.0]], ["move", ["b", 1], [-10.0, 0.9, 38.0]], ["hp", -1, 250.0], ["toy", 0, 2, 0, [12.0, 0, 0.0], 0, 0],
		["plan", -1], ["toy", 1, 2, 0, [-19.0, 0, 0.5], 0, 0], ["toy", 1, 2, 0, [-13.0, 0, 0.0], 0, 0], ["toy_set", -1, "hp", 5.0], ["lane_target", -1],
		["lane_target", -1], ["lane_target", -1], ["lane_target", -1], ["kill_toy", -1, 0, 0, false], ["kill_toy", -1, 0, 0, false],
		["clear_items", -1], ["wallet", -1, 999.0], ["buy", -1, "walkie"], ["wallet", -1, 0.0], ["move", ["b", -1], [-48.0, 0.9, 10.0]], ["plan", -1],
		["brain", -1, "do", ""], ["kid_set", -1, "chan", {}], ["wallet", -1, 5000.0], ["nap", -1, 710.0], ["lunch_state", 0, 1], ["plan", -1], ["lunch_state", 0, 0], ["nap", -1, 0.0]]
	return [_session("probes", 75, 3, PEOPLE, ops)]


func _case_drive() -> Array:
	var ops: Array = SETUP.duplicate(true)
	ops += [["clock", 250.0], ["move", ["b", -1], [-8.0, 0.9, 2.0]], ["move", ["b", -2], [-12.0, 0.9, -16.0]], ["move", ["b", -4], [8.0, 0.9, 2.0]],
		["move", ["b", -5], [12.0, 0.9, -16.0]], ["move", ["b", 1], [-30.0, 0.9, 0.0]], ["move", ["b", 2], [30.0, 0.9, 0.0]],
		["toy", 0, 2, 0, [-4.0, 0, 3.0], 0, 0], ["toy", 0, 2, 0, [-5.0, 0, 1.0], 0, 0], ["toy", 1, 2, 0, [4.0, 0, 3.0], 0, 0], ["toy", 1, 0, -1, [5.0, 0, 1.0], 0, 0],
		["toy", 0, 0, 0, [-4.0, 0, -16.0], 0, 1], ["toy", 1, 0, 0, [4.0, 0, -16.0], 0, 1], ["vel", ["b", -1], [0.0, 0.0, 0.0]]]
	for i in 120:
		ops.append(["bots_tick", 0.1])
		if i % 30 == 29:
			ops.append(["move", ["b", -4], [-1.0 + i * 0.02, 0.9, 2.5]])
	return [_session("drive", 74, 3, PEOPLE, ops)]
