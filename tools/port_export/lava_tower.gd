extends RefCounted
## Golden cases: THE FLOOR IS LAVA tower generator, games/floor_is_lava/procgen.gd (C#: port/core/FloorIsLava/LavaProcgen*.cs,
## tests: port/tests/FloorIsLava/LavaTowerTests.cs). Card L1-23b. The room layouts themselves (rooms.gd) are area
## lava_procgen.
##   floorgen  a floor laid out step by step as _try_floor does it, without the validation: the ways up (_way: safe,
##             long1/2, fast), the false chains, the room's furniture groups (_room_group), the wall fills (_fill_walls);
##             every item and the generator's state after it
##   check     validate() + the walk check (_check_with) on those floors
##   tower     generate(seed): every floor (theme, holes, records, routes, decoys, the check's numbers, attempt, fails)
## procgen.gd does not compile under --script (reach.gd -> player.gd): _fil_load.gd loads the real source with a shim.

const FilLoad = preload("res://tools/port_export/_fil_load.gd")
const Rooms = preload("res://games/floor_is_lava/rooms.gd")
const Seeded = preload("res://scripts/procgen/seeded.gd")
const SRC := "games/floor_is_lava/procgen.gd"


## Godot values -> plain JSON shapes (Vector2 -> [x, z], Vector3 -> [x, y, z], Rect2 -> [x, y, w, h], Color -> [r, g, b, a]).
static func j(v):
	match typeof(v):
		TYPE_VECTOR2:
			return [v.x, v.y]
		TYPE_VECTOR3:
			return [v.x, v.y, v.z]
		TYPE_RECT2:
			return [v.position.x, v.position.y, v.size.x, v.size.y]
		TYPE_COLOR:
			return [v.r, v.g, v.b, v.a]
		TYPE_ARRAY:
			var out: Array = []
			for x in v:
				out.append(j(x))
			return out
		TYPE_DICTIONARY:
			var d := {}
			for k in v:
				d[str(k)] = j(v[k])
			return d
	return v


static func state(pg) -> Dictionary:
	var high: Array = []
	for r in pg._high:
		high.append([j(r), pg._high[r]])
	var uses: Array = []
	for m in pg._rm.uses:
		uses.append([m, pg._rm.uses[m]])
	var idn: Array = []
	for m in pg._rm.idn:
		idn.append([m, pg._rm.idn[m]])
	return {"iso": j(pg._iso), "wayp": j(pg._wayp), "elev": j(pg._elev), "high": high, "uses": uses, "idn": idn}


func run(w) -> void:
	var L = FilLoad.new()
	var P: GDScript = L.load_procgen()
	var H: Array = L.holes()
	if P == null or L.err != "":
		printerr("port_export lava_tower: %s: fix tools/port_export/_fil_load.gd" % L.err)
		return
	var g := RandomNumberGenerator.new()
	g.seed = 2609
	var seeds: Array = [1, 2, 3, 7, 42, 77, 1234, 99991, -5, 2147483648]
	for k in 10:
		seeds.append(g.randi_range(1, 999999))
	# the FIL sweep's seeds (1000 + i * 7919) that once disagreed with C# on a retried floor's attempt count
	seeds.append_array([16838, 32676, 96028, 143542, 151461, 167299, 175218, 198975, 206894, 294003])

	# ---- floorgen + check: one floor per seed and k (its theme from floor_order), laid out like _try_floor
	var items: Array = []
	var checks: Array = []
	for s in seeds:
		var order: Array = P.floor_order(s)
		var below: Array = []
		for k in 7:
			var theme: int = order[k]
			var pg = P.new(H)
			var rng = Seeded.new(s, ["fil", "gen", k])
			var reserved: Array = []
			for h in below:
				reserved.append(P.hole_rect(h).grow(1.0))
			for a: Vector2 in P.arrivals(k, below):
				reserved.append(Rect2(a - Vector2(0.7, 0.7), Vector2(1.4, 1.4)))
			if k == 0:
				reserved.append(P.SPAWN)
			for cam in P.CAM_KEEP:
				reserved.append(Rect2(cam - Vector2(0.9, 0.9), Vector2(1.8, 1.8)))
			pg._iso = []
			pg._wayp = []
			pg._elev = []
			pg._rm = Rooms.new(theme, rng)
			pg._high = {}
			var used: Array = []
			var route_rects: Array = []
			var holes: Array = []
			var recs: Array = []
			var routes: Array = []
			var ways: Array = []
			var extra: Array = []
			var steps: Array = []
			var kinds: Array = (P.WAYS[k] as Array).duplicate()
			kinds.sort_custom(func(a, b): return int(P.WAY_ORDER[a]) < int(P.WAY_ORDER[b]))
			for kd in kinds:
				var it: Dictionary = pg._way(rng, k, theme, kd, used, reserved, holes, route_rects)
				steps.append({"what": "way." + kd, "item": j(it), "rng": rng.rng.state})
				if not it.is_empty():
					used.append_array(it.rects)
					route_rects.append_array(it.rects)
					holes.append(it.hole)
					recs.append_array(it.recs)
					routes.append_array(it.routes)
					ways.append(kd)
			for q in int(P.FALSE_N[k]):
				var it: Dictionary = pg._way(rng, k, theme, "false", used, reserved, holes, route_rects)
				steps.append({"what": "false", "item": j(it), "rng": rng.rng.state})
				if not it.is_empty():
					used.append_array(it.rects)
					extra.append(it)
			var sets: Array = []
			for gi in (Rooms.PLAN[theme] as Array).size():
				var grp: Array = Rooms.PLAN[theme][gi]
				var it: Dictionary = pg._room_group(rng, k, theme, grp, used, reserved, holes, route_rects, sets)
				steps.append({"what": "group %d" % gi, "item": j(it), "rng": rng.rng.state})
				if not it.is_empty():
					used.append_array(it.rects)
					extra.append(it)
					if str(grp[0]) == "set":
						sets.append(it.rects[0])
			var fills: Array = pg._fill_walls(rng, theme, used, reserved, route_rects)
			steps.append({"what": "fill", "item": j(fills), "rng": rng.rng.state})
			extra.append_array(fills)
			var ok := holes.size() == 3
			items.append({"id": "floorgen s=%d k=%d" % [s, k], "in": {"s": s, "k": k, "theme": theme, "below": below, "reserved": j(reserved)},
				"out": {"steps": steps, "state": state(pg)}})
			if ok:
				var reps: Array = []
				for m in [0, extra.size() / 2, extra.size()]:
					var rep: Dictionary = pg._check_with(k, recs, [], extra, m, holes, routes, ways, below)
					reps.append(j(rep))
				checks.append({"id": "check s=%d k=%d" % [s, k], "in": {"s": s, "k": k, "theme": theme, "below": below}, "out": {"reps": reps, "n": extra.size()}})
				below = holes
	w.write_case("floorgen", SRC, items)
	w.write_case("check", SRC, checks)

	# ---- tower: generate(seed)
	items = []
	for s in seeds:
		var t: Dictionary = P.new(H).generate(s)
		items.append({"id": "tower s=%d" % s, "in": {"s": s}, "out": j(t)})
	w.write_case("tower", SRC, items)
