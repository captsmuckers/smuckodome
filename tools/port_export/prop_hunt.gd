extends RefCounted
## Golden cases: games/prop_hunt/procgen.gd (C#: port/core/PropHunt/PropHuntProcgen*.cs,
## tests: port/tests/PropHunt/PropHuntProcgenATests.cs (lines 1-413 + obb_overlap, count_spots, is_home) and
## PropHuntProcgenBTests.cs (generate, _try, _relocate, _fits, validate, ...)).
## The house inputs (game.gd LAYOUT, KINDS sizes, walk_points()) are written once into case "house"; every
## C# test builds its PropHuntProcgen from that item's "in".

const Procgen = preload("res://games/prop_hunt/procgen.gd")
## game.gd itself does not compile in the export (it needs the Net autoload), so its data block (KINDS ..
## LAYOUT) and walk_points() are cut out of the real source text and compiled on their own (_game_data).
const GAME_SRC := "res://games/prop_hunt/game.gd"
var Game
const Seeded = preload("res://scripts/procgen/seeded.gd")
const SRC := "games/prop_hunt/procgen.gd"


static func v2(v: Vector2) -> Array:
	return [v.x, v.y]


static func v3(v: Vector3) -> Array:
	return [v.x, v.y, v.z]


static func rect(r: Rect2) -> Array:
	return [r.position.x, r.position.y, r.size.x, r.size.y]


static func rects(a: Array) -> Array:
	return a.map(func(r): return rect(r))


static func pts3(a: Array) -> Array:
	return a.map(func(p): return v3(p))


static func feet(fp: Array) -> Array:
	return fp.map(func(a): return {"c": v2(a[0]), "half": v2(a[1]), "yaw": float(a[2]), "room": a[3]})


static func xf_json(xf: Array) -> Dictionary:
	return {"pivot": v2(xf[0]), "to": v2(xf[1]), "turn": float(xf[2])}


func _house_in() -> Dictionary:
	var sizes: Array = []
	for kd in Game.KINDS:
		sizes.append(v3(kd["size"]))
	return {"layout": Game.LAYOUT, "kind_sizes": sizes, "points": pts3(Game.walk_points())}


func _state(pg) -> Dictionary:
	return {"fixtures": pg.fixtures, "walls": rects(pg.walls), "keep_strict": rects(pg.keep_strict), "points": pts3(pg.points)}


func _valid_plans(g: RandomNumberGenerator, n: int) -> Array:
	var out: Array = [Procgen.CLASSIC_PLAN.duplicate()]
	for k in n:
		var p: Array = []
		for gi in Procgen.GROUPS.size():
			p.append(g.randi_range(0, (Procgen.GROUPS[gi]["opts"] as Array).size() - 1))
		for d in Procgen.INNER_X.size():
			p.append(g.randi_range(0, Procgen.DOOR_Z.size() - 1))
		p.append(g.randi_range(0, Procgen.N_CARPET - 1))
		p.append(g.randi_range(0, Procgen.N_TILE - 1))
		p.append(g.randi_range(0, Procgen.N_WALL - 1))
		out.append(p)
	return out


func _rand_rows(g: RandomNumberGenerator, n: int) -> Array:
	var rows: Array = []
	for k in n:
		rows.append([g.randi_range(0, 3), snappedf(g.randf_range(-6.0, 6.0), 0.01), snappedf(g.randf_range(-6.0, 6.0), 0.01),
			snappedf(g.randf_range(-180.0, 180.0), 0.1), 0.0])
	return rows


func _game_data():
	var lines := FileAccess.get_file_as_string(GAME_SRC).split("\n")
	var out := PackedStringArray(["extends RefCounted"])
	var on := false
	for ln in lines:
		if ln.begins_with("const KINDS := ["):
			on = true
		elif ln.begins_with("const CARPET :="):
			on = false
		if on:
			out.append(ln.replace("GNOME_PARTS", "[]").replace("GRILL_PARTS", "[]"))
	on = false
	for ln in lines:
		if ln.begins_with("static func walk_points()"):
			on = true
		if on:
			out.append(ln)
			if ln.strip_edges() == "return pts":
				break
	var scr := GDScript.new()
	scr.source_code = "\n".join(out)
	if scr.reload() != OK:
		push_error("prop_hunt export: could not compile the game.gd data block")
	return scr


func run(w) -> void:
	Game = _game_data()
	var g := RandomNumberGenerator.new()
	g.seed = 4417
	var hin := _house_in()
	var pg = Procgen.new(Game.LAYOUT, Game.KINDS, Game.walk_points())
	var items: Array

	# ---------------------------------------------------------------- card A
	# house: what _init builds (classic rows, sizes, clusters, spots_classic) and the CLASSIC_PLAN state.
	var cls: Array = []
	for c in pg.clusters:
		cls.append({"m": c.m, "mode": c.mode, "line": int(c.line), "group": int(c.group)})
	var st := _state(pg)
	st.merge({"classic": pg.classic, "sizes": pg.sizes.map(func(s): return v2(s)), "clusters": cls,
		"spots_classic": pg.spots_classic, "cell": pg.cell})
	w.write_case("house", SRC, [{"id": "house", "in": hin, "out": st}])

	# room_of / region_of over a grid that hits every boundary exactly, plus random points.
	items = []
	var xs: Array = [-18.0, -17.0, -16.5, -13.0001, -13.0, -12.9999, -10.0, -7.0001, -7.0, -6.9999, 0.0, 2.9999, 3.0, 3.0001, 10.0, 17.0, 18.0]
	var zs: Array = [-14.0, -13.0, -11.0, -9.0001, -9.0, -8.9999, -5.0, -1.0001, -1.0, -0.9999, 2.0, 4.4999, 4.5, 4.5001, 10.0, 13.0]
	for x in xs:
		for z in zs:
			items.append({"id": "(%s,%s)" % [x, z], "in": {"x": x, "z": z}, "out": {"room": Procgen.room_of(x, z), "region": Procgen.region_of(x, z)}})
	for k in 200:
		var x := g.randf_range(-18.0, 18.0)
		var z := g.randf_range(-14.0, 14.0)
		items.append({"id": "rnd#%d" % k, "in": {"x": x, "z": z}, "out": {"room": Procgen.room_of(x, z), "region": Procgen.region_of(x, z)}})
	w.write_case("rooms", SRC, items)

	# obb_overlap: random boxes, many near the touching distance; gaps 0, GAP, WALL_GAP, 0.2.
	items = []
	for k in 500:
		var c1 := Vector2(g.randf_range(-2.0, 2.0), g.randf_range(-2.0, 2.0))
		var h1 := Vector2(g.randf_range(0.05, 1.5), g.randf_range(0.05, 1.5))
		var h2 := Vector2(g.randf_range(0.05, 1.5), g.randf_range(0.05, 1.5))
		var y1 := 0.0 if k % 5 == 0 else g.randf_range(-PI, PI)
		var y2 := 0.0 if k % 3 == 0 else g.randf_range(-PI, PI)
		var dir := Vector2(1, 0).rotated(g.randf_range(-PI, PI))
		var dist := (h1.length() + h2.length()) * g.randf_range(0.3, 1.1)
		var c2 := c1 + dir * dist
		var gap: float = [0.0, Procgen.GAP, Procgen.WALL_GAP, 0.2][k % 4]
		items.append({"id": "obb#%d" % k, "in": {"c1": v2(c1), "h1": v2(h1), "y1": y1, "c2": v2(c2), "h2": v2(h2), "y2": y2, "gap": gap},
			"out": Procgen.obb_overlap(c1, h1, y1, c2, h2, y2, gap)})
	w.write_case("obb", SRC, items)

	# count_spots on random small rooms of pieces, and on LAYOUT itself.
	items = [{"id": "classic", "in": {"rows": pg.classic}, "out": Procgen.count_spots(pg.classic)}]
	for k in 150:
		var rows := _rand_rows(g, g.randi_range(0, 14))
		items.append({"id": "spots#%d" % k, "in": {"rows": rows}, "out": Procgen.count_spots(rows)})
	w.write_case("count_spots", SRC, items)

	# plan_ok on good and bad plans.
	items = []
	var bad: Array = [[], [0, 0, 0, 0, 1, 1, 0, 0], [0, 0, 0, 0, 1, 1, 0, 0, 0, 0], [4, 0, 0, 0, 1, 1, 0, 0, 0], [0, 5, 0, 0, 1, 1, 0, 0, 0],
		[0, 0, 3, 0, 1, 1, 0, 0, 0], [0, 0, 0, 4, 1, 1, 0, 0, 0], [-1, 0, 0, 0, 1, 1, 0, 0, 0], [0, 0, 0, 0, 3, 1, 0, 0, 0],
		[0, 0, 0, 0, 1, -1, 0, 0, 0], [0, 0, 0, 0, 1, 1, 5, 0, 0], [0, 0, 0, 0, 1, 1, 0, 4, 0], [0, 0, 0, 0, 1, 1, 0, 0, 5],
		[0, 0, 0, 0, 1, 1, -1, 0, 0], [3, 4, 2, 3, 2, 2, 4, 3, 4]]
	for p in bad:
		items.append({"id": "plan_ok %s" % str(p), "in": {"plan": p}, "out": Procgen.plan_ok(p)})
	for p in _valid_plans(g, 30):
		items.append({"id": "plan_ok %s" % str(p), "in": {"plan": p}, "out": Procgen.plan_ok(p)})
	items.append({"id": "plan_ok null", "in": {"plan": null}, "out": Procgen.plan_ok(null)})
	w.write_case("plan_ok", SRC, items)

	# Static plan geometry: group_xf (every group), move_pt (random points), plan_fixtures, inner_walls, doors.
	items = []
	for p in _valid_plans(g, 80):
		var xfs: Array = []
		var moved: Array = []
		for gi in Procgen.GROUPS.size():
			var xf := Procgen.group_xf(p, gi)
			xfs.append(xf_json(xf))
			var pts: Array = []
			for k in 4:
				var q := Vector2(g.randf_range(-17.0, 17.0), g.randf_range(-13.0, 13.0))
				pts.append({"p": v2(q), "q": v2(Procgen.move_pt(xf, q))})
			moved.append(pts)
		items.append({"id": "geom %s" % str(p), "in": {"plan": p}, "out": {"xf": xfs, "move_pt": moved,
			"fixtures": Procgen.plan_fixtures(p), "inner_walls": Procgen.inner_walls(p), "doors": Procgen.doors(p).map(func(d): return v2(d))}})
	w.write_case("plan_geom", SRC, items)

	# _use_plan: the instance state each plan gives.
	items = []
	for p in _valid_plans(g, 40):
		pg._use_plan(p)
		items.append({"id": "use %s" % str(p), "in": {"plan": p}, "out": _state(pg)})
	pg._use_plan(Procgen.CLASSIC_PLAN)
	w.write_case("use_plan", SRC, items)

	# gen_plan(s, att) for many seeds and attempts (also the instance state it leaves).
	items = []
	for s in range(1, 121):
		var att := s % 5
		var p := pg.gen_plan(s, att)
		items.append({"id": "gen_plan(%d,%d)" % [s, att], "in": {"s": s, "att": att}, "out": p})
	for s in [999999, 123456, 77, 4242]:
		for att in [0, 15]:
			var p := pg.gen_plan(s, att)
			items.append({"id": "gen_plan(%d,%d)" % [s, att], "in": {"s": s, "att": att}, "out": p})
	w.write_case("gen_plan", SRC, items)

	# group_foot / group_fits: every group of random plans, alone (home or not) and against another group's foot.
	items = []
	for p in _valid_plans(g, 50):
		pg._use_plan(p)
		var per: Array = []
		for gi in Procgen.GROUPS.size():
			var fp := pg.group_foot(p, gi)
			var other := pg.group_foot(p, (gi + 1) % Procgen.GROUPS.size())
			per.append({"foot": feet(fp), "fits": pg.group_fits(fp, []), "fits_home": pg.group_fits(fp, [], true),
				"fits_vs_next": pg.group_fits(fp, other)})
		items.append({"id": "foot %s" % str(p), "in": {"plan": p}, "out": per})
	pg._use_plan(Procgen.CLASSIC_PLAN)
	w.write_case("group_foot", SRC, items)

	# is_home: LAYOUT spots, tiny offsets round HOME_EPS, random points.
	items = []
	for k in 60:
		var row: Array = pg.classic[k % pg.classic.size()]
		var off: float = [0.0, 0.0199, 0.0201, -0.019, -0.03, 0.5][k % 6]
		var x := float(row[1]) + off
		var z := float(row[2]) - off * 0.5
		items.append({"id": "home#%d" % k, "in": {"x": x, "z": z}, "out": pg.is_home(x, z)})
	for k in 60:
		var x := g.randf_range(-17.0, 17.0)
		var z := g.randf_range(-13.0, 13.0)
		items.append({"id": "rnd#%d" % k, "in": {"x": x, "z": z}, "out": pg.is_home(x, z)})
	w.write_case("is_home", SRC, items)

	# ---------------------------------------------------------------- card B
	# _inner_normal: every wall line x every room x a few points along it.
	items = []
	for li in Procgen.LINES.size():
		var L: Array = Procgen.LINES[li]
		for room in ["living", "bath", "kitchen", "garage", "yard"]:
			for f in [0.0, 0.15, 0.5, 0.85, 1.0]:
				var a := lerpf(float(L[2]), float(L[3]), f)
				var p := Vector2(a, L[1]) if int(L[0]) == 0 else Vector2(L[1], a)
				items.append({"id": "L%d %s f=%s" % [li, room, f], "in": {"line": li, "room": room, "p": v2(p)},
					"out": v2(Procgen._inner_normal(L, room, p))})
	w.write_case("inner_normal", SRC, items)

	# generate(s): the whole house per seed (seed 0 = classic). One instance, seeds in this order.
	items = []
	var gen_rows: Array = []
	var seeds: Array = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 42, 77, 100, 256, 999, 4242, 12345, 99999, 123456, 777777, 999999]
	for k in 16:
		seeds.append(1 + Seeded.derive(31, ["ph_round", k]) % 999999)
	for s in seeds:
		var r: Dictionary = pg.generate(s)
		gen_rows.append([r["rows"], r["plan"]])
		items.append({"id": "generate(%d)" % s, "in": {"s": s}, "out": {"rows": r["rows"], "plan": r["plan"], "attempt": r["attempt"],
			"fallback": r["fallback"], "fails": r["fails"], "swaps": r["swaps"], "slides": r["slides"], "moves": r["moves"],
			"drops": r["drops"], "layout_hash": Seeded.layout_hash(r["rows"])}})
	w.write_case("generate", SRC, items)

	# validate(rows, plan): generated houses as they are, then broken on purpose (moved, removed, re-kinded pieces).
	items = []
	for k in gen_rows.size():
		var rows: Array = gen_rows[k][0]
		var plan: Array = gen_rows[k][1]
		items.append({"id": "valid#%d" % k, "in": {"rows": rows, "plan": plan}, "out": pg.validate(rows, plan)})
		for j in 2:
			var broken: Array = rows.duplicate(true)
			match (k * 2 + j) % 4:
				0:   # move one piece somewhere random
					var i := g.randi_range(0, broken.size() - 1)
					broken[i][1] = snappedf(g.randf_range(-17.0, 17.0), 0.01)
					broken[i][2] = snappedf(g.randf_range(-13.0, 13.0), 0.01)
				1:   # drop pieces
					for n in g.randi_range(1, 14):
						broken.remove_at(g.randi_range(0, broken.size() - 1))
				2:   # change kinds
					for n in g.randi_range(1, 3):
						broken[g.randi_range(0, broken.size() - 1)][0] = g.randi_range(0, Procgen.N_KINDS - 1)
				3:   # nudge a piece a little (overlaps)
					var i := g.randi_range(0, broken.size() - 1)
					broken[i][1] = snappedf(float(broken[i][1]) + g.randf_range(-0.6, 0.6), 0.01)
					broken[i][3] = snappedf(g.randf_range(-180.0, 180.0), 0.1)
			var plan2: Array = plan if k % 4 != 1 or j != 1 else Procgen.CLASSIC_PLAN
			items.append({"id": "broken#%d.%d" % [k, j], "in": {"rows": broken, "plan": plan2}, "out": pg.validate(broken, plan2)})
	items.append({"id": "classic", "in": {"rows": pg.classic, "plan": Procgen.CLASSIC_PLAN}, "out": pg.validate(pg.classic)})
	# Built to reach the walk checks: fridges across the living-room front door (still passes: a gap is left), a box walled in by
	# fridges in the garage (unreachable), and kinds spread round-robin (spots).
	var specials := {}
	var blk: Array = pg.classic.duplicate(true)
	for x in [-13.2, -12.32, -11.44, -10.56]:
		blk.append([Procgen.FRIDGE, x, -1.6, 0.0, 0.0])
	specials["fridges_front_door"] = blk
	var pen: Array = pg.classic.duplicate(true)
	for q in [[12.0, -9.8, 0.0], [12.88, -9.8, 0.0], [13.76, -9.8, 0.0], [12.0, -11.4, 0.0], [12.88, -11.4, 0.0], [13.76, -11.4, 0.0],
			[11.27, -10.6, 90.0], [14.49, -10.6, 90.0]]:
		pen.append([Procgen.FRIDGE, q[0], q[1], q[2], 0.0])
	pen.append([Procgen.BOX, 12.88, -10.6, 0.0, 0.0])
	specials["boxed_in"] = pen
	for step in [3, 5, 7]:
		var rr: Array = pg.classic.duplicate(true)
		for i in rr.size():
			if i % step == 0 and float(rr[i][4]) <= 0.0:
				rr[i][0] = (i / step) % Procgen.N_KINDS
		specials["round_robin_%d" % step] = rr
	for key in specials:
		for plan in [Procgen.CLASSIC_PLAN, [1, 2, 1, 3, 0, 2, 1, 1, 1]]:
			items.append({"id": "%s %s" % [key, str(plan)], "in": {"rows": specials[key], "plan": plan}, "out": pg.validate(specials[key], plan)})
	w.write_case("validate", SRC, items)
