extends RefCounted
## Golden cases: the rest of games/deadline/floor.gd's data and pure helpers (C#: port/core/Deadline/Floor.Tables.cs,
## Floor.Rules.cs; tests: port/tests/Deadline/DeadlineFloorTests.cs). Card P4-DL-02 (for P4-DL-03 / 04).
##   tables:  SHORT, WINDOWS, BOARDS, VENTS, STAIRS, CUBES, TALL, WALLBUYS, PERKS, PERK_SHORT, GUN_SHORT, TRAP_SHORT,
##            PERK_COL, BREAKER .. START, JUNK, BOX_SPOTS, TRAPS, ELEVATOR_DOOR, FARM_CEIL, WALL_H, DEBRIS_D, LO/HI
##            (floor.gd:23-26, 54-56, 82, 103-247, 347, 369-372, 496), Vector2/3 and Color as arrays.
##   helpers: room_center, door_center (every door + the elevator door), window_geo, door_far_room (both sides),
##            short_name, ceiling_y, _gaps_for (every WALLS / OUTER line) (floor.gd:269-290, 300-310, 499-503, 564-581).
##   rules:   door_costs (from every room x max_door), box_start_spots, box_start (seeds -3..200 + big ones),
##            classic_perks, perk_order (seeds x shuffle on/off), perk_order_ok (seeded shuffles + bad sizes)
##            (floor.gd:317-415).
## floor.gd compiles under --script (it only preloads build/models/gunlook/seeded), so the real file is called.

const Floor = preload("res://games/deadline/floor.gd")
const SRC := "games/deadline/floor.gd"


static func _j(v):
	if v is Vector2:
		return [v.x, v.y]
	if v is Vector3:
		return [v.x, v.y, v.z]
	if v is Color:
		return [v.r, v.g, v.b, v.a]
	if v is Array:
		var out: Array = []
		for x in v:
			out.append(_j(x))
		return out
	if v is Dictionary:
		var d := {}
		for k in v:
			d[str(k)] = _j(v[k])
		return d
	return v


func run(w) -> void:
	var t := {}
	var consts: Dictionary = (Floor as GDScript).get_script_constant_map()
	for nm in ["SHORT", "WINDOWS", "BOARDS", "VENTS", "STAIRS", "CUBES", "TALL", "WALLBUYS", "PERKS", "PERK_SHORT",
			"GUN_SHORT", "TRAP_SHORT", "PERK_COL", "BREAKER", "COPIER", "BOX_SPOTS", "TRAPS", "SHAFT_LO", "SHAFT_HI",
			"PA_MIC", "CAB_LO", "CAB_HI", "BALCONY_Y", "BALCONY_LO", "BALCONY_HI", "SECURITY", "LOBBY", "START", "JUNK",
			"ELEVATOR_DOOR", "FARM_CEIL", "WALL_H", "DEBRIS_D", "LO", "HI", "BOX_START_MAX", "PERK_SHUFFLE", "PERK_CORE",
			"PERK_CORE_MAX", "PERK_TRIES"]:
		t[nm] = _j(consts[nm])
	w.write_case("tables", SRC, [{"id": "tables", "in": {}, "out": t}])

	var items: Array = []
	for r in Floor.ROOMS.size():
		items.append({"id": "room %d" % r, "in": {"room": r},
			"out": {"center": _j(Floor.room_center(r)), "short": Floor.short_name(r), "ceiling": Floor.ceiling_y(r)}})
	var doors: Array = Floor.DOORS + [Floor.ELEVATOR_DOOR]
	for d in doors.size():
		var dd: Array = doors[d]
		items.append({"id": "door %d" % d, "in": {"door": d},
			"out": {"center": _j(Floor.door_center(dd)), "far_pos": Floor.door_far_room(dd, 1.0), "far_neg": Floor.door_far_room(dd, -1.0)}})
	for k in Floor.WINDOWS.size():
		items.append({"id": "window %d" % k, "in": {"window": k}, "out": {"geo": _j(Floor.window_geo(k))}})
	var lines: Array = Floor.WALLS + Floor.OUTER
	for k in lines.size():
		items.append({"id": "gaps %d" % k, "in": {"line": k}, "out": {"gaps": _j(Floor._gaps_for(lines[k]))}})
	w.write_case("helpers", SRC, items)

	items = []
	for r in Floor.ROOMS.size():
		for mx in [-1, 1499, 1250, 1000, 999, 750, 500, 0]:
			var c: Array = Floor.door_costs(r) if mx < 0 else Floor.door_costs(r, mx)
			items.append({"id": "costs %d max %d" % [r, mx], "in": {"from": r, "max": mx}, "out": {"costs": c}})
	items.append({"id": "box_start_spots", "in": {"spots": true}, "out": {"spots": Floor.box_start_spots(), "classic": Floor.classic_perks()}})
	var seeds: Array = range(-3, 201) + [999999, 123456789, 2147483647, 9007199254740991]
	for s in seeds:
		var po: Array = Floor.perk_order(s, true)
		var pf: Array = Floor.perk_order(s, false)
		items.append({"id": "seed %d" % s, "in": {"seed": s},
			"out": {"box": Floor.box_start(s), "perks": po[0], "tries": po[1], "fixed": pf[0], "fixed_tries": pf[1]}})
	var g := RandomNumberGenerator.new()
	g.seed = 1313
	var classic: Array = Floor.classic_perks()
	for k in 120:
		var names: Array = classic.duplicate()
		for i in range(names.size() - 1, 0, -1):
			var j := g.randi_range(0, i)
			var tmp = names[i]
			names[i] = names[j]
			names[j] = tmp
		if k % 15 == 7:
			names.pop_back()
		elif k % 15 == 11:
			names[g.randi_range(0, names.size() - 1)] = "ADRENAL SHOT"
		items.append({"id": "ok#%d" % k, "in": {"names": names}, "out": {"why": Floor.perk_order_ok(names)}})
	w.write_case("rules", SRC, items)
