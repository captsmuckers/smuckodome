extends RefCounted
## Golden cases: games/grandmas_nap/procgen.gd (C#: port/core/GrandmasNap/, tests: port/tests/GrandmasNap).
## Part A (no walk grid): wall_rects, gen_rows, rows_ok, gen_cover, foot, seg_hits_rect, judge.
## Part B (walk grid, needs Walk.cs): measure, generate, bot_route.

const P = preload("res://games/grandmas_nap/procgen.gd")
const SRC := "games/grandmas_nap/procgen.gd"


## Godot values -> plain JSON shapes (Vector2 -> [x, z], Rect2 -> [x, y, w, h]).
static func j(v):
	match typeof(v):
		TYPE_VECTOR2:
			return [v.x, v.y]
		TYPE_VECTOR3:
			return [v.x, v.y, v.z]
		TYPE_RECT2:
			return [v.position.x, v.position.y, v.size.x, v.size.y]
		TYPE_ARRAY, TYPE_PACKED_INT32_ARRAY, TYPE_PACKED_VECTOR2_ARRAY:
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


static func cover_j(cov: Array) -> Array:
	var out: Array = []
	for c in cov:
		out.append({"k": c.k, "p": j(c.p), "yaw": float(c.yaw), "r": str(c.get("r", "living"))})
	return out


static func m_j(m: Dictionary) -> Dictionary:
	var d := {"doors": bool(m.doors), "seen_frac": float(m.seen_frac), "route_m": float(m.route_m),
		"expo_m": float(m.expo_m), "pockets": int(m.pockets), "sealed": int(m.sealed), "keep": bool(m.keep),
		"route": j(m._route)}
	if m.has("trip_m"):
		d["trip_m"] = float(m.trip_m)
		d["trip_expo_m"] = float(m.trip_expo_m)
	return d


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 1919
	var pg = P.new()
	var items: Array

	# ---- A: wall_rects
	w.write_case("walls", SRC, [{"id": "wall_rects", "in": {}, "out": j(P.wall_rects())}])

	# ---- A: gen_rows(s)
	items = []
	var seeds: Array = [1, 2, 3, 7, 42, 999999, 123456, -5, 2147483648]
	for k in 400:
		seeds.append(g.randi_range(1, 999999))
	for s in seeds:
		items.append({"id": "rows s=%d" % s, "in": {"s": s}, "out": P.gen_rows(s)})
	w.write_case("rows", SRC, items)

	# ---- A: rows_ok(rows)
	items = []
	items.append({"id": "classic", "in": {"rows": P.CLASSIC_ROWS}, "out": P.rows_ok(P.CLASSIC_ROWS)})
	items.append({"id": "empty", "in": {"rows": []}, "out": P.rows_ok([])})
	for k in 500:
		var n := 12 if k % 10 != 0 else g.randi_range(10, 13)
		var rows: Array = [g.randi_range(0, 2)]
		for c in range(1, n):
			if g.randf() < 0.03:
				rows.append(g.randi_range(0, 2))   # may jump 2 rows
			else:
				rows.append(clampi(int(rows[-1]) + g.randi_range(-1, 1) * (1 if g.randf() < 0.55 else 0), 0, 2))
		items.append({"id": "rows_ok#%d" % k, "in": {"rows": rows}, "out": P.rows_ok(rows)})
	for k in 150:   # generated paths (true) and one-cell mutations of them
		var rows: Array = P.gen_rows(g.randi_range(1, 999999))
		if k % 2 == 1:
			rows[g.randi_range(0, rows.size() - 1)] = g.randi_range(0, 2)
		items.append({"id": "rows_ok gen#%d" % k, "in": {"rows": rows}, "out": P.rows_ok(rows)})
	w.write_case("rows_ok", SRC, items)

	# ---- A: gen_cover(s, att) (empty = did not fit)
	items = []
	var covers: Array = []   # non-empty ones, for foot / measure below
	for k in 240:
		var s: int = [1, 2, 3, 42][k] if k < 4 else g.randi_range(1, 999999)
		var att: int = k % 5 if k >= 4 else 0
		var cov: Array = pg.gen_cover(s, att)
		if not cov.is_empty():
			covers.append(cov)
		items.append({"id": "cover s=%d att=%d" % [s, att], "in": {"s": s, "att": att}, "out": cover_j(cov)})
	w.write_case("cover", SRC, items)

	# ---- A: foot(c)
	items = []
	var kinds: Array = P.KINDS.keys()
	for k in 300:
		var c := {"k": kinds[g.randi_range(0, kinds.size() - 1)],
			"p": Vector2(snappedf(g.randf_range(-19.0, 18.0), 0.25), snappedf(g.randf_range(-8.0, 4.0), 0.25)),
			"yaw": float([0, 90, 180, 270, -90, 0.0, 45.0, 135.0, -180.0][g.randi_range(0, 8)]), "r": "living"}
		items.append({"id": "foot#%d" % k, "in": {"c": cover_j([c])[0]}, "out": j(P.foot(c))})
	for cov in covers.slice(0, 20):
		for c in cov:
			items.append({"id": "foot gen %s" % c.k, "in": {"c": cover_j([c])[0]}, "out": j(P.foot(c))})
	w.write_case("foot", SRC, items)

	# ---- A: seg_hits_rect(a, b, r)
	items = []
	for k in 600:
		var a := Vector2(g.randf_range(-6, 6), g.randf_range(-6, 6))
		var b := Vector2(g.randf_range(-6, 6), g.randf_range(-6, 6))
		if k % 7 == 0:
			b.x = a.x   # vertical segment (the 1e-9 branch)
		if k % 11 == 0:
			b.y = a.y
		if k % 13 == 0:
			b = a
		var r := Rect2(g.randf_range(-4, 3), g.randf_range(-4, 3), g.randf_range(0.2, 3), g.randf_range(0.2, 3))
		items.append({"id": "seg#%d" % k, "in": {"a": j(a), "b": j(b), "r": j(r)}, "out": P.seg_hits_rect(a, b, r)})
	w.write_case("seg", SRC, items)

	# ---- A: judge(m) on synthetic numbers (every branch and the edges)
	items = []
	for k in 500:
		var route: Array = [] if g.randf() < 0.08 else [1, 2, 3]
		var m := {"doors": g.randf() > 0.06, "keep": g.randf() < 0.06, "sealed": 0 if g.randf() > 0.08 else g.randi_range(1, 9),
			"_route": route, "pockets": g.randi_range(0, 4),
			"expo_m": [P.EXPO_MIN, P.EXPO_MAX, snappedf(g.randf_range(1.0, 10.0), 0.25)][g.randi_range(0, 2)] if k % 3 else snappedf(g.randf_range(2.0, 9.0), 0.25),
			"seen_frac": [P.SEEN_MIN, P.SEEN_MAX, g.randf_range(0.7, 1.0)][g.randi_range(0, 2)]}
		var inp := {"doors": m.doors, "keep": m.keep, "sealed": m.sealed, "route": route, "pockets": m.pockets,
			"expo_m": float(m.expo_m), "seen_frac": float(m.seen_frac)}
		items.append({"id": "judge#%d" % k, "in": inp, "out": P.judge(m)})
	w.write_case("judge", SRC, items)

	# ---- B: measure(cover, full)
	items = []
	var mlist: Array = [P.CLASSIC.duplicate(true)]
	mlist.append_array(covers.slice(0, 40))
	# early returns: a piece in a kept area (keep), a sofa across the arch / a hallway door (doors), a nook (sealed)
	var bad: Array = [{"k": "table", "p": Vector2(-2.4, -1.4), "yaw": 0.0, "r": "living"},
		{"k": "sofa", "p": Vector2(0.0, 0.6), "yaw": 0.0, "r": "living"},
		{"k": "sofa", "p": Vector2(-15.25, 1.6), "yaw": 0.0, "r": "play"},
		{"k": "bookcase", "p": Vector2(-3.0, -7.5), "yaw": 0.0, "r": "living"},
		{"k": "sofa", "p": Vector2(-4.4, -4.25), "yaw": 90.0, "r": "living"}]
	bad.append([{"k": "sofa", "p": Vector2(11.5, -4.25), "yaw": 90.0, "r": "dining"},
		{"k": "sofa", "p": Vector2(13.75, 1.0), "yaw": 0.0, "r": "dining"}])   # the kitchen cut off
	for b in bad:
		var cov: Array = P.CLASSIC.duplicate(true)
		if b is Array:
			cov.append_array(b)
		else:
			cov.append(b)
		mlist.append(cov)
	for i in mlist.size():
		var full := i % 4 == 0
		items.append({"id": "measure#%d full=%s" % [i, full], "in": {"cover": cover_j(mlist[i]), "full": full},
			"out": m_j(pg.measure(mlist[i], full))})
	w.write_case("measure", SRC, items)

	# ---- B: generate(s)
	items = []
	var gseeds: Array = [0, 1, 2, 3, 42, 7777, 999999]
	for k in 28:
		gseeds.append(g.randi_range(1, 999999))
	for s in gseeds:
		var L: Dictionary = pg.generate(s)
		items.append({"id": "generate s=%d" % s, "in": {"s": s}, "out": {"seed": L.seed, "rows": L.rows, "safe": L.safe,
			"cover": cover_j(L.cover), "attempt": L.attempt, "fallback": L.fallback, "fails": j(L.fails), "m": m_j(L.m)}})
	w.write_case("generate", SRC, items)

	# ---- B: bot_route(cover)
	items = []
	for i in mini(8, mlist.size()):
		items.append({"id": "bot_route#%d" % i, "in": {"cover": cover_j(mlist[i])}, "out": j(pg.bot_route(mlist[i]))})
	w.write_case("bot_route", SRC, items)
