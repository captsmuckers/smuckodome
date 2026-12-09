extends RefCounted
## Golden cases: games/critter_court/procgen.gd (C#: port/core/CritterCourt/, tests: port/tests/CritterCourt).
## Part A (no walk grid): geom, spawns, golds, landing, classic, rect_of, fence_boxes, mirrored, _half.
## Part B (walk grid, needs Walk.cs): check (+ sight_of), generate.

const P = preload("res://games/critter_court/procgen.gd")
const Seeded = preload("res://scripts/procgen/seeded.gd")
const SRC := "games/critter_court/procgen.gd"


static func j(v):
	match typeof(v):
		TYPE_VECTOR2:
			return [v.x, v.y]
		TYPE_VECTOR3:
			return [v.x, v.y, v.z]
		TYPE_RECT2:
			return [v.position.x, v.position.y, v.size.x, v.size.y]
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


static func items_j(items: Array) -> Array:
	var out: Array = []
	for it in items:
		out.append({"k": it.k, "x": float(it.x), "z": float(it.z), "yaw": float(it.yaw)})
	return out


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 2020
	var items: Array

	# ---- A: geom / spawns / golds / landing / classic per court size
	items = []
	for si in 3:
		var ge := P.geom(si)
		var sp := {}
		for t in 2:
			for n in range(1, 9):
				sp["%d_%d" % [t, n]] = j(P.spawns(ge, t, n))
		items.append({"id": "court size %d" % si, "in": {"size": si}, "out": {"geom": j(ge), "spawns": sp,
			"golds": [j(P.golds(ge, 0)), j(P.golds(ge, 1))], "landing": [j(P.landing(ge, 0)), j(P.landing(ge, 1))],
			"classic": items_j(P.classic(ge)), "side": [P.side(0), P.side(1)]}})
	w.write_case("court", SRC, items)

	# ---- A: fence_boxes
	items = [{"id": "fence_boxes", "in": {}, "out": j(P.fence_boxes())}]
	w.write_case("fence", SRC, items)

	# ---- A: rect_of
	items = []
	for k in 500:
		var it := {"k": P.KIND_LIST[g.randi_range(0, 4)], "x": snappedf(g.randf_range(-15, 15), 0.25),
			"z": snappedf(g.randf_range(-11, 11), 0.25), "yaw": [0.0, PI * 0.5, -PI * 0.5, PI, g.randf_range(-PI, PI)][g.randi_range(0, 4)]}
		items.append({"id": "rect_of#%d" % k, "in": {"it": items_j([it])[0]}, "out": j(P.rect_of(it))})
	w.write_case("rect_of", SRC, items)

	# ---- A: _half(Seeded(s, ["cc_cover", round, size, a]), geom(size)) and mirrored(half); the stream state after
	items = []
	for k in 300:
		var s: int = g.randi_range(1, 999999)
		var rn: int = g.randi_range(1, 5)
		var si: int = k % 3
		var a: int = g.randi_range(0, 3)
		var r := Seeded.new(s, ["cc_cover", rn, si, a])
		var half: Array = P._half(r, P.geom(si))
		items.append({"id": "half s=%d r=%d size=%d a=%d" % [s, rn, si, a], "in": {"s": s, "round": rn, "size": si, "a": a},
			"out": {"half": items_j(half), "mirrored": items_j(P.mirrored(half)), "state": r.rng.state}})
	w.write_case("half", SRC, items)

	# ---- B: check(items, size) -> reason ("" = fine; then also sight_of)
	items = []
	var sets: Array = []
	for si in 3:
		sets.append([P.classic(P.geom(si)), si])
	for k in 150:   # real generated halves (mostly fine)
		var si: int = k % 3
		var half: Array = P._half(Seeded.new(g.randi_range(1, 999999), ["cc_cover", 1, si, 0]), P.geom(si))
		if not half.is_empty():
			sets.append([P.mirrored(half), si])
	for k in 150:   # random mirrored sets ignoring the placement rules (spawn / gold / landing / lane / sealed / pen failures)
		var si: int = k % 3
		var ge := P.geom(si)
		var half: Array = []
		for n in g.randi_range(1, 6):
			half.append({"k": P.KIND_LIST[g.randi_range(0, 4)], "x": -snappedf(g.randf_range(0.0, float(ge.hx)), 0.25),
				"z": snappedf(g.randf_range(P.EDGE_Z, P.EDGE_Z + float(ge.hz) * 2.0), 0.25), "yaw": [0.0, PI * 0.5, g.randf_range(-0.25, 0.25)][g.randi_range(0, 2)]})
		var its: Array = P.mirrored(half)
		match k % 10:
			0:
				its.pop_back()   # odd count
			1:
				its[-1] = {"k": its[-1].k, "x": float(its[-1].x) + 0.5, "z": its[-1].z, "yaw": its[-1].yaw}   # halves differ
			2:
				its.append({"k": "crate", "x": -float(ge.hx), "z": float(ge.cz), "yaw": 0.0})
				its.append({"k": "crate", "x": float(ge.hx), "z": float(ge.cz), "yaw": 0.0})   # outside the court
		sets.append([its, si])
	for k in 500:   # crowded mirrored sets off the spawn band, near golds / landing (cut off, sealed, lanes, unfair)
		var si: int = k % 3
		var ge := P.geom(si)
		var band: Vector2 = ge.band
		var half: Array = []
		for n in g.randi_range(3, 10):
			var u: float = snappedf(g.randf_range(0.75, band.x - 1.0), 0.25) if g.randf() < 0.5 else snappedf(g.randf_range(band.y + 1.0, float(ge.hx) - 1.5), 0.25)
			if g.randf() < 0.15:
				u = snappedf(float(ge.hx) * 0.5, 0.25)   # on the landing line
			half.append({"k": P.KIND_LIST[g.randi_range(0, 4)], "x": -u,
				"z": snappedf(g.randf_range(P.EDGE_Z + 1.25, P.EDGE_Z + float(ge.hz) * 2.0 - 1.25), 0.25), "yaw": [0.0, PI * 0.5][g.randi_range(0, 1)]})
		sets.append([P.mirrored(half), si])
	for st in sets:
		var out := {}
		var why: String = P.check(st[0], st[1], out)
		items.append({"id": "check#%d size=%d" % [items.size(), st[1]], "in": {"items": items_j(st[0]), "size": st[1]},
			"out": {"why": why, "sight": float(out.get("sight", -1.0))}})
	w.write_case("check", SRC, items)

	# ---- B: generate(s, round, size)
	items = []
	var gs: Array = [[0, 1, 0], [0, 2, 2], [-3, 1, 1]]
	for k in 45:
		gs.append([g.randi_range(1, 999999), g.randi_range(1, 4), k % 3])
	for a in gs:
		var L: Dictionary = P.generate(a[0], a[1], a[2])
		items.append({"id": "generate s=%d r=%d size=%d" % a, "in": {"s": a[0], "round": a[1], "size": a[2]},
			"out": {"items": items_j(L.items), "tries": L.tries, "why": j(L.why), "fallback": bool(L.get("fallback", false))}})
	w.write_case("generate", SRC, items)
