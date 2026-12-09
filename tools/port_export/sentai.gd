extends RefCounted
## Golden cases: games/sentai/procgen.gd (C#: port/core/Sentai/, tests: port/tests/Sentai).
## Part A (no walk grid): classic, _gen, _finish (hash), the helpers. Part B (walk grid): check, unreachable, generate.

const P = preload("res://games/sentai/procgen.gd")
const SRC := "games/sentai/procgen.gd"


static func j(v):
	match typeof(v):
		TYPE_VECTOR2:
			return [v.x, v.y]
		TYPE_VECTOR2I:
			return [v.x, v.y]
		TYPE_VECTOR3:
			return [v.x, v.y, v.z]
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


static func layout_j(L: Dictionary) -> Dictionary:
	var blocks: Array = []
	for b in L.blocks:
		blocks.append({"b": j(b.b), "t": b.t, "lot": bool(b.get("lot", false))})
	var bld: Array = []
	for e in L.bld:
		bld.append({"at": j(e.at), "s": j(e.s), "tint": j(e.tint), "kind": e.kind, "blk": int(e.blk), "hp": int(e.hp),
			"big": bool(e.get("big", false))})
	return {"seed": L.seed, "attempt": L.attempt, "fallback": L.fallback, "rot": L.rot, "spawn": j(L.spawn),
		"spread": float(L.spread), "blocks": blocks, "bld": bld, "total": float(L.total), "near": float(L.near),
		"hits": int(L.hits), "fails": j(L.fails), "trim": float(L.get("trim", -1.0)), "hash": L.hash}


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 4242
	var items: Array

	# ---- A: classic()
	w.write_case("classic", SRC, [{"id": "classic", "in": {}, "out": layout_j(P.classic())}])

	# ---- A: _gen(s, a) (before check)
	items = []
	var gens: Array = [[1, 0], [2, 0], [3, 1], [999999, 9]]
	for k in 36:
		gens.append([g.randi_range(1, 999999), g.randi_range(0, 9)])
	for sa in gens:
		items.append({"id": "gen s=%d a=%d" % sa, "in": {"s": sa[0], "a": sa[1]}, "out": layout_j(P._gen(sa[0], sa[1]))})
	w.write_case("gen", SRC, items)

	# ---- A: helpers
	items = []
	for k in 400:
		var at := Vector3(g.randf_range(-33, 33), 0, g.randf_range(-33, 33))
		var s := Vector3(g.randf_range(1, 8), g.randf_range(1, 11), g.randf_range(1, 8))
		var p := Vector3(g.randf_range(-33, 33), g.randf_range(0, 2), g.randf_range(-33, 33))
		if k % 5 == 0:
			p = at + Vector3(g.randf_range(-2, 2), 0, g.randf_range(-2, 2))   # inside / near
		var at2 := at + Vector3(g.randf_range(-9, 9), 0, g.randf_range(-9, 9))
		var s2 := Vector3(g.randf_range(1, 8), g.randf_range(1, 11), g.randf_range(1, 8))
		var h: float = g.randf_range(0.0, 12.0) if k % 9 else [0.0, 3.5, 7.0, 10.5, 3.4999][k % 5]
		var b1 := Vector2i(g.randi_range(-3, 3), g.randi_range(-3, 3))
		var b2 := Vector2i(g.randi_range(-3, 3), g.randi_range(-3, 3))
		var bp := Vector3([6.0, -6.0, 18.0, -18.0, 0.0, 30.0][k % 6], 0, g.randf_range(-33, 33))
		items.append({"id": "help#%d" % k, "in": {"at": j(at), "s": j(s), "p": j(p), "at2": j(at2), "s2": j(s2), "h": h,
			"b1": j(b1), "b2": j(b2), "bp": j(bp)},
			"out": {"bhp": P.bhp(h), "value": P.value(s), "fdist": P.fdist(at, s, p), "gap": P.gap(at, s, at2, s2),
				"block_of": j(P.block_of(bp)), "block_of_p": j(P.block_of(p)), "block_center": j(P.block_center(b1)), "cheb": P.cheb(b1, b2)}})
	w.write_case("helpers", SRC, items)

	# ---- A: spawn_spots / spawn_at per layout
	items = []
	for sa in gens.slice(0, 60):
		var L: Dictionary = P._gen(sa[0], sa[1])
		var at: Array = []
		for n in range(1, 5):
			for k in n:
				at.append(j(P.spawn_at(L, k, n)))
		items.append({"id": "spawns s=%d a=%d" % sa, "in": {"s": sa[0], "a": sa[1]}, "out": {"spots": j(P.spawn_spots(L)), "at": at}})
	w.write_case("spawns", SRC, items)

	# ---- B: check / unreachable on _gen(s, a) layouts, some mutated, then _finish(L) again. Ops:
	#   ["none"], ["scale", f] (every "b" building's height x f), ["move", i, dx, dz] (building i's at += (dx, 0, dz)),
	#   ["grow", i, f] (building i's footprint x and z times f).
	items = []
	var cg: Array = gens.duplicate()
	for k in 180:
		cg.append([g.randi_range(1, 999999), g.randi_range(0, 9)])
	for idx in cg.size():
		var sa: Array = cg[idx]
		var L: Dictionary = P._gen(sa[0], sa[1])
		var op: Array = ["none"]
		var kind := idx % 5
		if kind == 1:
			op = ["scale", [0.8, 0.9, 1.1, 1.25, 1.5][g.randi_range(0, 4)]]
		elif kind == 2:
			op = ["move", g.randi_range(0, L.bld.size() - 1), snappedf(g.randf_range(-3, 3), 0.25), snappedf(g.randf_range(-3, 3), 0.25)]
		elif kind == 3:
			op = ["grow", g.randi_range(0, L.bld.size() - 1), [1.3, 1.6, 2.0, 2.5][g.randi_range(0, 3)]]
		if op[0] == "scale":
			for e in L.bld:
				if str(e.kind) == "b":
					e.s = Vector3(e.s.x, e.s.y * float(op[1]), e.s.z)
		elif op[0] == "move":
			L.bld[op[1]].at = L.bld[op[1]].at + Vector3(op[2], 0, op[3])
		elif op[0] == "grow":
			var e: Dictionary = L.bld[op[1]]
			e.s = Vector3(e.s.x * float(op[2]), e.s.y, e.s.z * float(op[2]))
		P._finish(L)
		items.append({"id": "check s=%d a=%d %s" % [sa[0], sa[1], str(op)], "in": {"s": sa[0], "a": sa[1], "op": op},
			"out": {"why": P.check(L), "unreachable": P.unreachable(L), "hash": L.hash}})
	items.append({"id": "check classic", "in": {"s": 0, "a": 0, "op": ["none"]},
		"out": {"why": P.check(P.classic()), "unreachable": P.unreachable(P.classic()), "hash": P.classic().hash}})
	w.write_case("check", SRC, items)

	# ---- B: generate(s)
	items = []
	var gs: Array = [0, -4, 1, 2, 3, 42, 999999]
	for k in 15:
		gs.append(g.randi_range(1, 999999))
	for s in gs:
		items.append({"id": "generate s=%d" % s, "in": {"s": s}, "out": layout_j(P.generate(s))})
	w.write_case("generate", SRC, items)
