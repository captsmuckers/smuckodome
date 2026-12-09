extends RefCounted
## Golden cases: THE FLOOR IS LAVA tower generator (C#: port/core/FloorIsLava/, tests: port/tests/FloorIsLava).
## Part A (this file): games/floor_is_lava/catalogue.gd (the tables), games/floor_is_lava/rooms.gd (room choice and
## layout: which furniture, at what size, where; runs, sets, things hung up, piles, place()), and procgen.gd's
## floor_order / hole_rect (cut out with _cut.gd: procgen.gd preloads reach.gd -> player.gd, which does not compile
## under --script).
## Every case runs a Rooms object on a Seeded stream through a fixed list of operations (written into "in"), the way
## procgen.gd drives it; "out" has each operation's result plus the uses/idn counters and the stream's final state.

const Cat = preload("res://games/floor_is_lava/catalogue.gd")
const Rooms = preload("res://games/floor_is_lava/rooms.gd")
const Seeded = preload("res://scripts/procgen/seeded.gd")
const Cut = preload("res://tools/port_export/_cut.gd")
const SRC_R := "games/floor_is_lava/rooms.gd"
const SRC_C := "games/floor_is_lava/catalogue.gd"
const SRC_P := "games/floor_is_lava/procgen.gd"
const DIRS := [Vector2(1, 0), Vector2(0, 1), Vector2(-1, 0), Vector2(0, -1)]
const COLS := [Color(0.45, 0.48, 0.52), Color(0.78, 0.16, 0.14), Color(0.95, 0.95, 0.92), Color(0.32, 0.2, 0.12)]


## Godot values -> plain JSON shapes (Vector2 -> [x, z], Rect2 -> [x, y, w, h], Color -> [r, g, b, a]).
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


static func pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([str(k), d[k]])
	return out


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 2608

	# ---- catalogue tables + the static helpers
	var items: Array = []
	for th in 7:
		var rm = Rooms.new(th, Seeded.new(1, []))
		var hrs: Array = []
		for it in Cat.CAT[th]:
			hrs.append(Rooms.hr(it))
		items.append({"id": "cat th=%d" % th, "in": {"th": th}, "out": {"cat": j(Cat.CAT[th]), "hr": hrs, "fmax": rm.fmax(),
			"scale": Rooms.room_scale(th), "plan": Rooms.PLAN[th], "fill": Rooms.FILL[th], "upper": Rooms.UPPER[th], "stacks": Rooms.STACKS[th]}})
	items.append({"id": "dress", "in": {"th": -1}, "out": {"dress": pairs(Cat.DRESS), "hero": pairs(Rooms.HERO), "stack_n": pairs(Rooms.STACK_N)}})
	w.write_case("catalogue", SRC_C, items)

	# ---- static geometry: foot, rect_of, yaw_of, stack_item, place
	items = []
	for k in 300:
		var th := g.randi_range(0, 6)
		var cat: Array = Cat.CAT[th]
		var ii := g.randi_range(0, cat.size() - 1)
		var it: Dictionary = cat[ii]
		var h := snappedf(g.randf_range(0.2, 7.0), 0.01)
		var n := g.randi_range(1, 4)
		var pair := g.randf() < 0.3
		var c := Vector2(snappedf(g.randf_range(-12, 12), 0.05), snappedf(g.randf_range(-7, 7), 0.05))
		var di := g.randi_range(0, 3)
		var f: Vector2 = DIRS[di]
		var fp := Rooms.foot(it, h, n, pair)
		var st: Array = (Rooms.STACKS[th] as Array)[g.randi_range(0, 1)]
		var top := snappedf(g.randf_range(0.3, 4.0), 0.05)
		items.append({"id": "geo#%d" % k, "in": {"th": th, "i": ii, "h": h, "n": n, "pair": pair, "c": j(c), "di": di, "si": (Rooms.STACKS[th] as Array).find(st), "top": top},
			"out": {"foot": j(fp), "rect": j(Rooms.rect_of(c, f, fp)), "yaw": Rooms.yaw_of(f), "stack": j(Rooms.new(th, Seeded.new(1, [])).stack_item(st, top))}})
	w.write_case("geometry", SRC_R, items)

	# ---- the room's plan, group by group (rooms.gd layout + place), then the wall fills: one Rooms per seed + theme
	items = []
	var seeds: Array = [1, 2, 3, 7, 42, 77, 1234, 99991, -5, 2147483648]
	for k in 10:
		seeds.append(g.randi_range(1, 999999))
	for s in seeds:
		for th in 7:
			var rm = Rooms.new(th, Seeded.new(s, ["fil", "rooms", th]))
			var ops: Array = []
			var outs: Array = []
			var plan: Array = Rooms.PLAN[th]
			var fills: Array = Rooms.FILL[th]
			var nops := plan.size() + 6
			for q in nops:
				var op: Array
				if q < plan.size():
					op = ["plan", q]
				else:
					op = ["fill", g.randi_range(0, fills.size() - 1)]
				op.append_array([snappedf(g.randf_range(-10, 10), 0.05), snappedf(g.randf_range(-6, 6), 0.05), g.randi_range(0, 3), g.randi_range(0, 3)])
				ops.append(op)
				var grp: Array = plan[op[1]] if op[0] == "plan" else ["run", fills[op[1]][0], fills[op[1]][1]]
				if str(grp[0]) == "tease":
					var sel: Dictionary = rm.upper_pick("any", false)
					var ur: Array = rm.emit_upper(sel, Vector2(op[2], op[3]), 6.0, DIRS[op[4]], COLS[op[5]]) if not sel.is_empty() else []
					outs.append({"sel": _sel_j(sel), "recs": j(ur)})
					continue
				var lay: Dictionary = rm.layout(grp, COLS[op[5]])
				var o := {"lay": j(lay)}
				if not lay.is_empty() and q % 4 == 0:   # (place() on every fourth: the file stays small)
					o["placed"] = j(Rooms.place(lay, Vector2(op[2], op[3]), DIRS[op[4]]))
				outs.append(o)
			items.append({"id": "plan s=%d th=%d" % [s, th], "in": {"s": s, "th": th, "ops": ops},
				"out": {"ops": outs, "uses": pairs(rm.uses), "idn": pairs(rm.idn), "state": rm.rng.rng.state}})
	w.write_case("plan", SRC_R, items)

	# ---- the ways' pieces: perch_pick + perch_n + emit, alts, upper_pick + emit_upper, piles, mixed
	items = []
	var roles := ["any", "land", "run", "square", "rim"]
	for s in seeds:
		for th in 7:
			var rm = Rooms.new(th, Seeded.new(s, ["fil", "ways", th]))
			var ops: Array = []
			var outs: Array = []
			for q in 24:
				var kind := g.randi_range(0, 4)
				var c := [snappedf(g.randf_range(-10, 10), 0.05), snappedf(g.randf_range(-6, 6), 0.05)]
				var di := g.randi_range(0, 3)
				var ci := g.randi_range(0, 3)
				match kind:
					0, 1:
						var lo := snappedf(g.randf_range(0.0, 6.0), 0.05)
						var hi := snappedf(lo + g.randf_range(0.0, 2.5), 0.05)
						var ml := Rooms.PERCH_MAX if g.randf() < 0.6 else snappedf(g.randf_range(1.0, 6.0), 0.1)
						var pair := g.randf() < 0.2
						var op := ["perch", lo, hi, ml, c[0], c[1], di, ci, pair]
						ops.append(op)
						var pk: Dictionary = rm.perch_pick(lo, hi, ml)
						if pk.is_empty():
							outs.append({"pick": {}})
						else:
							var n: int = rm.perch_n(pk.it, float(pk.h))
							var rec: Dictionary = rm.emit(pk.it, float(pk.h), n, pair, Vector2(c[0], c[1]), DIRS[di], COLS[ci])
							outs.append({"pick": {"it": j(pk.it), "h": pk.h}, "n": n, "rec": j(rec)})
					2:
						var h := snappedf(g.randf_range(0.5, 6.0), 0.05)
						var cat: Array = Cat.CAT[th]
						var nid: String = str(cat[g.randi_range(0, cat.size() - 1)].id) if g.randf() < 0.7 else ""
						var nov := g.randf() < 0.5
						ops.append(["alts", h, nid, nov])
						var al: Array = rm.alts(h, nid, nov)
						outs.append({"alts": j(al)})
					3:
						var role: String = roles[g.randi_range(0, roles.size() - 1)]
						var wall := g.randf() < 0.4
						var top := snappedf(g.randf_range(3.0, 7.4), 0.05)
						ops.append(["upper", role, wall, top, c[0], c[1], di, ci])
						var sel: Dictionary = rm.upper_pick(role, wall)
						var ur: Array = rm.emit_upper(sel, Vector2(c[0], c[1]), top, DIRS[di], COLS[ci]) if not sel.is_empty() else []
						outs.append({"sel": _sel_j(sel), "recs": j(ur)})
					4:
						var lo2 := snappedf(g.randf_range(0.0, 4.0), 0.05)
						var hi2 := snappedf(lo2 + g.randf_range(0.0, 2.0), 0.05)
						ops.append(["piles", lo2, hi2])
						outs.append({"piles": j(rm.piles(lo2, hi2))})
			items.append({"id": "ways s=%d th=%d" % [s, th], "in": {"s": s, "th": th, "ops": ops},
				"out": {"ops": outs, "uses": pairs(rm.uses), "idn": pairs(rm.idn), "state": rm.rng.rng.state}})
	w.write_case("ways", SRC_R, items)

	# ---- procgen.gd floor_order + hole_rect (cut out of the real source)
	var cut = Cut.new()
	var body: String = cut.cut("res://" + SRC_P, {"consts": ["NF"], "funcs": ["floor_order", "hole_rect"]})
	var P: GDScript = cut.build("lava_procgen", ["extends RefCounted", "const Seeded = preload(\"res://scripts/procgen/seeded.gd\")", body])
	if P == null:
		return
	items = []
	var oseeds: Array = [0, 1, 2, 3, 42, -1, 2147483648, 999999]
	for k in 200:
		oseeds.append(g.randi_range(1, 999999))
	for s in oseeds:
		items.append({"id": "order s=%d" % s, "in": {"s": s}, "out": P.floor_order(s)})
	for k in 50:
		var h := [snappedf(g.randf_range(-12, 12), 0.1), snappedf(g.randf_range(-7, 7), 0.1), snappedf(g.randf_range(0.8, 3), 0.1), snappedf(g.randf_range(0.8, 3), 0.1)]
		items.append({"id": "hole#%d" % k, "in": {"h": h}, "out": j(P.hole_rect(h))})
	w.write_case("order", SRC_P, items)


static func _sel_j(sel: Dictionary) -> Dictionary:
	if sel.is_empty():
		return {}
	return {"id": str(sel.o[0]), "w": sel.w, "d": sel.d, "t": sel.t, "lh": sel.lh, "n": sel.n, "s": sel.s}
