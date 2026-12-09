extends RefCounted
## Golden cases: scripts/procgen/walk.gd (C#: port/core/Procgen/Walk.cs, tests: port/tests/Procgen/WalkTests.cs).
## Each scene: a grid (bounds, cell, radius), a list of build ops, then queries. Ops:
##   ["border"], ["rect", px, pz, sx, sz, sight], ["box", cx, cz, sx, sz, yaw, sight], ["circle", cx, cz, r, sight],
##   ["clear", px, pz, sx, sz, layers]
## The grid is written as one digit (0-3: WALK=1 | SIGHT=2) per cell, rows joined by "/".

const Walk = preload("res://scripts/procgen/walk.gd")
const SRC := "scripts/procgen/walk.gd"


static func _grid_text(wk) -> String:
	var rows: Array = []
	for cz in wk.h:
		var row := ""
		for cx in wk.w:
			row += str(wk.grid[cz * wk.w + cx])
		rows.append(row)
	return "/".join(PackedStringArray(rows))


static func _v2(v: Vector2) -> Array:
	return [v.x, v.y]


static func _apply(wk, op: Array) -> void:
	match str(op[0]):
		"border":
			wk.block_border()
		"rect":
			wk.block_rect(Rect2(op[1], op[2], op[3], op[4]), op[5])
		"box":
			wk.block_box(Vector2(op[1], op[2]), Vector2(op[3], op[4]), op[5], op[6])
		"box3":   # the same through a Vector3 centre (x, y, z): only x, z count
			wk.block_box(Vector3(op[1], 1.5, op[2]), Vector2(op[3], op[4]), op[5], op[6])
		"circle":
			wk.block_circle(Vector2(op[1], op[2]), op[3], op[4])
		"clear":
			wk.clear_rect(Rect2(op[1], op[2], op[3], op[4]), op[5])


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 1717
	var items: Array = []
	for n in 160:
		var cell: float = [0.5, 0.5, 0.5, 1.0, 0.25, 0.75, 0.4][n % 7]
		var radius: float = [0.35, 0.35, 0.0, 0.5, 0.2, 0.9][n % 6]
		var bx: float = snappedf(g.randf_range(-15.0, 5.0), 0.5) if n % 5 != 4 else g.randf_range(-15.0, 5.0)
		var bz := snappedf(g.randf_range(-15.0, 5.0), 0.5)
		var maxs := 24.0 if cell >= 0.5 else 10.0
		var bw: float = snappedf(g.randf_range(1.0, maxs), 0.25) if n > 2 else [0.3, 1.0, 2.6][n]
		var bh: float = snappedf(g.randf_range(1.0, maxs * 0.75), 0.25) if n > 2 else [0.3, 4.0, 0.1][n]
		var bounds := Rect2(bx, bz, bw, bh)
		var wk = Walk.new(bounds, cell, radius)
		var ops: Array = []
		if g.randf() < 0.8:
			ops.append(["border"])
		var rx := func() -> float: return snappedf(g.randf_range(bx - 1.0, bx + bw + 1.0), 0.05)
		var rz := func() -> float: return snappedf(g.randf_range(bz - 1.0, bz + bh + 1.0), 0.05)
		for k in g.randi_range(0, 9):
			var sight := g.randf() < 0.7
			match g.randi_range(0, 4):
				0:
					ops.append(["rect", rx.call(), rz.call(), snappedf(g.randf_range(0.0, 5.0), 0.1), snappedf(g.randf_range(0.0, 5.0), 0.1), sight])
				1:
					var yaw: float = [0.0, PI / 2.0, PI / 4.0, 0.6, -1.3, g.randf_range(-PI, PI)][g.randi_range(0, 5)]
					ops.append(["box", rx.call(), rz.call(), snappedf(g.randf_range(0.1, 6.0), 0.1), snappedf(g.randf_range(0.1, 3.0), 0.1), yaw, sight])
				2:
					ops.append(["box3", rx.call(), rz.call(), snappedf(g.randf_range(0.1, 4.0), 0.1), snappedf(g.randf_range(0.1, 4.0), 0.1), g.randf_range(-3.0, 3.0), sight])
				3:
					ops.append(["circle", rx.call(), rz.call(), snappedf(g.randf_range(0.0, 2.0), 0.05), sight])
				4:
					ops.append(["clear", rx.call(), rz.call(), snappedf(g.randf_range(0.0, 4.0), 0.1), snappedf(g.randf_range(0.0, 4.0), 0.1), [1, 2, 3][g.randi_range(0, 2)]])
		for op in ops:
			_apply(wk, op)
		# query points (inside, near the edge and outside the bounds)
		var pts: Array = []
		for k in 7:
			pts.append([rx.call(), rz.call()])
		pts.append([bx + 0.01, bz + 0.01])
		var P := func(p: Array) -> Vector2: return Vector2(p[0], p[1])
		var cells: Array = []
		for p in pts:
			var v: Vector2 = P.call(p)
			cells.append({"cell_at": wk.cell_at(v), "cell_at3": wk.cell_at(Vector3(v.x, 7.0, v.y)), "is_free": wk.is_free(v),
				"near": wk.free_cell_near(v), "near2": wk.free_cell_near(v, 2.0), "near0": wk.free_cell_near(v, 0.0)})
		var pairs: Array = []
		for k in 6:
			var a: int = g.randi_range(0, pts.size() - 1)
			var b: int = g.randi_range(0, pts.size() - 1)
			var va: Vector2 = P.call(pts[a])
			var vb: Vector2 = P.call(pts[b])
			var path: Array = []
			for c in wk.path(va, vb):
				path.append(_v2(c))
			pairs.append({"a": a, "b": b, "dist": wk.dist(va, vb), "connected": wk.connected(va, vb), "path": path,
				"sees": wk.sees(va, vb), "sees3": wk.sees(Vector3(va.x, 0, va.y), Vector3(vb.x, 0, vb.y))})
		var vpts: Array = []
		for p in pts:
			vpts.append(P.call(p))
		var vis: Array = []
		for k in 2:
			var from: Vector2 = vpts[g.randi_range(0, vpts.size() - 1)]
			var dir := Vector2(g.randf_range(-1.0, 1.0), g.randf_range(-1.0, 1.0)) if k == 0 else Vector2.ZERO
			var fov: float = [360.0, 90.0, 45.0, 120.0, 0.0, 400.0][g.randi_range(0, 5)]
			var md := snappedf(g.randf_range(0.0, 12.0), 0.5)
			vis.append({"from": _v2(from), "dir": _v2(dir), "fov": fov, "max": md,
				"cells": Array(wk.visible_cells(from, dir, fov, md))})
		var marks := {}
		marks[0] = "A"
		marks[wk.w * wk.h - 1] = "B"
		var ks: Array = [0, wk.w * wk.h - 1, wk.w, g.randi_range(0, wk.w * wk.h - 1)]
		var centers: Array = []
		for k in ks:
			centers.append(_v2(wk.cell_center(k)))
		items.append({"id": "walk#%d %dx%d" % [n, wk.w, wk.h],
			"in": {"bounds": [bx, bz, bw, bh], "cell": cell, "radius": radius, "ops": ops, "points": pts,
				"vis": vis.map(func(x): return {"from": x.from, "dir": x.dir, "fov": x.fov, "max": x.max}), "ks": ks},
			"out": {"w": wk.w, "h": wk.h, "grid": _grid_text(wk), "free_count": wk.free_count(), "cells": cells,
				"pairs": pairs.map(func(x): return {"dist": x.dist, "connected": x.connected, "path": x.path, "sees": x.sees, "sees3": x.sees3}),
				"pair_idx": pairs.map(func(x): return [x.a, x.b]),
				"unreachable": wk.unreachable(vpts), "all_connected": wk.all_connected(vpts),
				"reach_count": wk.reach_count(vpts[0]), "distances": Array(wk.distances(vpts[0])),
				"visible": vis.map(func(x): return x.cells), "centers": centers,
				"centers_of": _centers(wk, Array(wk.visible_cells(vpts[0], Vector2(0, -1), 360.0, 3.0))),
				"ascii": wk.ascii(marks)}})
	w.write_case("scenes", SRC, items)

	# from_rects: Rect2 items, {"rect": Rect2, "sight"} and {"c", "s", "yaw", "sight"} dictionaries, border on / off.
	items = []
	for n in 40:
		var bounds := Rect2(-10, -8, 20, 16)
		var spec: Array = []
		var objs: Array = []
		for k in g.randi_range(0, 6):
			match g.randi_range(0, 3):
				0:
					var r := [snappedf(g.randf_range(-10, 8), 0.5), snappedf(g.randf_range(-8, 6), 0.5), snappedf(g.randf_range(0.5, 4), 0.5), snappedf(g.randf_range(0.5, 4), 0.5)]
					spec.append({"kind": "rect2", "r": r})
					objs.append(Rect2(r[0], r[1], r[2], r[3]))
				1:
					var r := [snappedf(g.randf_range(-10, 8), 0.5), snappedf(g.randf_range(-8, 6), 0.5), snappedf(g.randf_range(0.5, 4), 0.5), snappedf(g.randf_range(0.5, 4), 0.5)]
					var sight := g.randf() < 0.5
					spec.append({"kind": "rect", "r": r, "sight": sight})
					objs.append({"rect": Rect2(r[0], r[1], r[2], r[3]), "sight": sight})
				2:
					var c := [snappedf(g.randf_range(-9, 9), 0.25), snappedf(g.randf_range(-7, 7), 0.25)]
					var s := [snappedf(g.randf_range(0.2, 5), 0.1), snappedf(g.randf_range(0.2, 2), 0.1)]
					var yaw := g.randf_range(-PI, PI)
					var sight := g.randf() < 0.5
					spec.append({"kind": "box", "c": c, "s": s, "yaw": yaw, "sight": sight})
					objs.append({"c": Vector2(c[0], c[1]), "s": Vector2(s[0], s[1]), "yaw": yaw, "sight": sight})
				3:
					var c := [snappedf(g.randf_range(-9, 9), 0.25), snappedf(g.randf_range(-7, 7), 0.25)]
					var s := [snappedf(g.randf_range(0.2, 5), 0.1), snappedf(g.randf_range(0.2, 2), 0.1)]
					spec.append({"kind": "box_default", "c": c, "s": s})   # no yaw, no sight key: 0.0 and true
					objs.append({"c": Vector2(c[0], c[1]), "s": Vector2(s[0], s[1])})
		var radius: float = [0.35, 0.5, 0.0][n % 3]
		var cell: float = [0.5, 1.0][n % 2]
		var border := n % 4 != 3
		var wk = Walk.from_rects(bounds, objs, radius, cell, border)
		items.append({"id": "from_rects#%d" % n, "in": {"items": spec, "radius": radius, "cell": cell, "border": border},
			"out": {"w": wk.w, "h": wk.h, "grid": _grid_text(wk)}})
	w.write_case("from_rects", SRC, items)


static func _centers(wk, cells: Array) -> Array:
	var out: Array = []
	for c in wk.centers(PackedInt32Array(cells)):
		out.append(_v2(c))
	return out
