extends RefCounted
## Golden cases: the Tower Wars grids (P4-TW-02). C#: port/core/TowerWars/LtwGrid*.cs, TltwGrid*.cs; tests:
## port/tests/TowerWars/LtwGrid*Tests.cs, TltwGrid*Tests.cs.
##   ltw_cells:  line_tower_wars.gd cell_center (every cell) and cell_at (random + edge points).
##   ltw_dist:   compute_dist over seeded grids (empty, random, mazes, blocked door). INF is written "inf".
##   ltw_path:   compute_next(kinds, dist), path_cells(nxt), path_len(dist) over the same grids.
##   tltw_geo:   team_line_tower_wars.gd _lane_x, _cell_xz, _lane_at, _ci_at.
##   tltw_flow:  _flow(g, extra) + _entry_open over seeded grids.
##   tltw_wp:    _next_wp(cr) on seeded creeps; global seed(s) before each call, one randi() after it ("after").
## Both modes extend mode.gd (Net autoload, engine scripts), so the real functions are cut out with _cut.gd.

const Cut = preload("res://tools/port_export/_cut.gd")
const LTW := "res://scripts/modes/line_tower_wars.gd"
const TLTW := "res://scripts/modes/team_line_tower_wars.gd"
const SRC_LTW := "scripts/modes/line_tower_wars.gd"
const SRC_TLTW := "scripts/modes/team_line_tower_wars.gd"

var A = null   # LTW pieces (static funcs)
var B = null   # TLTW pieces (instance)


func _build() -> bool:
	var c = Cut.new()
	A = c.build("tw_grid", ["extends RefCounted", c.cut(LTW, {"consts": ["COLS", "ROWS", "CELL", "HALF_W", "HALF_L", "ENTRY", "EXIT"],
		"funcs": ["cell_center", "cell_at", "compute_dist", "compute_next", "path_cells", "path_len"]})])
	if A == null:
		return false
	var c2 = Cut.new()
	B = c2.build("tw_grid", ["extends RefCounted", "var dist: Array = []", c2.cut(TLTW, {"consts": ["COLS", "ROWS", "N", "CELL",
		"STREET", "PITCH", "GRID_TOP", "GRID_BOT", "MAX_LANES"],
		"funcs": ["_f", "_lane_x", "_cell_xz", "_lane_at", "_ci_at", "_flow", "_entry_open", "_next_wp"]})])
	return B != null


func run(w) -> void:
	if not _build():
		return
	var g := RandomNumberGenerator.new()
	g.seed = 7171
	_ltw(w, g)
	_tltw(w, g)


static func _fl(a) -> Array:
	var out: Array = []
	for x in a:
		out.append("inf" if is_inf(x) else float(x))
	return out


func _ltw_grids(g: RandomNumberGenerator) -> Array:
	var cols: int = A.COLS
	var rows: int = A.ROWS
	var n := cols * rows
	var out: Array = []
	var e := PackedByteArray()
	e.resize(n)
	out.append(["empty", e])
	for k in 70:
		var kinds := PackedByteArray()
		kinds.resize(n)
		var dens: float = [0.04, 0.1, 0.18, 0.26, 0.4][k % 5]
		for c in n:
			if g.randf() < dens:
				kinds[c] = g.randi_range(1, 25)
		if k % 7 == 3:
			kinds[A.EXIT] = 0
		if k % 11 == 5:
			kinds[A.ENTRY] = 3
		out.append(["rnd%d" % k, kinds])
	# serpentine mazes: full rows with one gap, alternating sides (the bots' plan), some with diagonal squeezes
	for k in 12:
		var kinds := PackedByteArray()
		kinds.resize(n)
		for r in range(2, rows - 2, 3):
			var gap := 0 if (r / 3 + k) % 2 == 0 else cols - 1
			for c in cols:
				if c != gap:
					kinds[r * cols + c] = 1 + (k % 5)
			if k % 3 == 1 and r + 1 < rows:   # a diagonal pinch next to the gap
				kinds[(r + 1) * cols + (1 if gap == 0 else cols - 2)] = 2
		if k % 4 == 2:
			kinds[A.EXIT] = 7
		out.append(["maze%d" % k, kinds])
	# a full row: no way through
	var wall := PackedByteArray()
	wall.resize(n)
	for c in cols:
		wall[9 * cols + c] = 1
	out.append(["wall", wall])
	# only a diagonal gap (no corner cutting: blocked)
	var diag := PackedByteArray()
	diag.resize(n)
	for c in cols:
		if c != 4:
			diag[9 * cols + c] = 1
		if c != 5:
			diag[10 * cols + c] = 1
	out.append(["diag", diag])
	return out


func _ltw(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	for c in A.COLS * A.ROWS:
		items.append({"id": "center %d" % c, "in": {"c": c}, "out": Cut.v2(A.cell_center(c))})
	var pts: Array = []
	for x in [-A.HALF_W - 0.001, -A.HALF_W, -A.HALF_W + 0.001, 0.0, A.CELL, A.HALF_W - 0.0001, A.HALF_W, A.HALF_W + 0.3]:
		for z in [-A.HALF_L - 0.01, -A.HALF_L, 0.0, -0.65, 0.65, A.HALF_L - 1e-9, A.HALF_L, 13.5]:
			pts.append([x, z])
	for k in 300:
		pts.append([g.randf_range(-9.0, 9.0), g.randf_range(-14.0, 14.0)])
	for p in pts:
		items.append({"id": "at %s,%s" % [p[0], p[1]], "in": {"lx": p[0], "lz": p[1]}, "out": A.cell_at(p[0], p[1])})
	w.write_case("ltw_cells", SRC_LTW, items)

	var dists: Array = []
	var paths: Array = []
	for gr in _ltw_grids(g):
		var kinds: PackedByteArray = gr[1]
		var dist: PackedFloat32Array = A.compute_dist(kinds)
		dists.append({"id": gr[0], "in": {"kinds": Array(kinds)}, "out": _fl(dist)})
		var nxt: PackedInt32Array = A.compute_next(kinds, dist)
		var pl: float = A.path_len(dist)
		paths.append({"id": gr[0], "in": {"kinds": Array(kinds), "dist": _fl(dist)},
			"out": {"next": Array(nxt), "cells": A.path_cells(nxt), "len": "inf" if is_inf(pl) else pl}})
	w.write_case("ltw_dist", SRC_LTW, dists)
	w.write_case("ltw_path", SRC_LTW, paths)


func _tltw_grid(g: RandomNumberGenerator, n: int, dens: float) -> PackedByteArray:
	var gr := PackedByteArray()
	gr.resize(n)
	for c in n:
		if g.randf() < dens:
			gr[c] = g.randi_range(1, 30)
	return gr


func _tltw(w, g: RandomNumberGenerator) -> void:
	var o = B.new()
	var cols: int = B.COLS
	var rows: int = B.ROWS
	var n: int = B.N
	var items: Array = []
	for L in 2 * B.MAX_LANES:
		items.append({"id": "lane_x %d" % L, "in": {"op": "lane_x", "L": L}, "out": o._lane_x(L)})
	for k in 150:
		var L := g.randi_range(0, 2 * B.MAX_LANES - 1)
		var ci := g.randi_range(0, n - 1)
		items.append({"id": "cell_xz %d" % k, "in": {"op": "cell_xz", "L": L, "ci": ci}, "out": Cut.v2(o._cell_xz(L, ci))})
	var xs: Array = [0.0, -0.0, 7.0, -7.0, 6.999, -7.001, 20.0, 19.999, -20.0, 111.0, 110.999, -111.0, 1e-9, -1e-9]
	for k in 150:
		xs.append(g.randf_range(-125.0, 125.0))
	for x in xs:
		items.append({"id": "lane_at %s" % x, "in": {"op": "lane_at", "x": x}, "out": o._lane_at(x)})
	for k in 250:
		var L := g.randi_range(0, 2 * B.MAX_LANES - 1)
		var cx: Vector2 = o._cell_xz(L, 0)
		var x: float = o._lane_x(L) + g.randf_range(-6.5, 6.5)
		var z: float = g.randf_range(B.GRID_TOP - 1.0, B.GRID_BOT + 1.0)
		if k % 10 == 0:
			x = o._lane_x(L) - 3.5 * B.CELL   # the exact left edge
		if k % 10 == 1:
			z = B.GRID_TOP + B.CELL * g.randi_range(0, rows)   # exact row edges
		items.append({"id": "ci_at %d" % k, "in": {"op": "ci_at", "L": L, "x": x, "z": z}, "out": o._ci_at(L, x, z)})
	w.write_case("tltw_geo", SRC_TLTW, items)

	items = []
	var grids: Array = []
	for k in 60:
		var gr := _tltw_grid(g, n, [0.0, 0.1, 0.25, 0.4, 0.55][k % 5])
		if k % 9 == 4:   # the bottom row all blocked but one
			for c in cols:
				gr[(rows - 1) * cols + c] = 0 if c == k % cols else 2
		if k % 13 == 6:   # a full wall
			for c in cols:
				gr[7 * cols + c] = 1
		grids.append(gr)
		var extra := -1 if k % 3 == 0 else g.randi_range(-1, n - 1)
		var d: PackedInt32Array = o._flow(gr, extra)
		items.append({"id": "flow %d" % k, "in": {"g": Array(gr), "extra": extra}, "out": {"d": Array(d), "open": o._entry_open(d)}})
		var d2: PackedInt32Array = o._flow(gr)
		items.append({"id": "flow %d (no extra)" % k, "in": {"g": Array(gr), "extra": -1}, "out": {"d": Array(d2), "open": o._entry_open(d2)}})
	w.write_case("tltw_flow", SRC_TLTW, items)

	items = []
	var dirs := [Vector2i(0, 1), Vector2i(1, 0), Vector2i(-1, 0), Vector2i(0, -1), Vector2i(0, 0)]
	for k in 400:
		var gr: PackedByteArray = grids[k % grids.size()]
		var L := g.randi_range(0, 2 * B.MAX_LANES - 1)
		var d: PackedInt32Array = o._flow(gr)
		o.dist = []
		for i in 2 * B.MAX_LANES:
			o.dist.append(d if i == L else PackedInt32Array())
		var wc := g.randi_range(0, n - 1)
		var dv: Vector2i = dirs[g.randi_range(0, dirs.size() - 1)]
		var cr := {"exit": g.randf() < 0.05, "L": L, "wc": wc, "x": g.randf_range(-100.0, 100.0), "z": g.randf_range(-14.0, 10.0),
			"wx": 0.0, "wz": 0.0, "prog": -7, "dir": dv}
		var inp := {"d": Array(d), "exit": cr.exit, "L": L, "wc": wc, "x": cr.x, "z": cr.z, "dir": [dv.x, dv.y], "seed": 900 + k}
		seed(900 + k)
		var r: bool = o._next_wp(cr)
		var after := randi()
		items.append({"id": "wp %d" % k, "in": inp, "out": {"ret": r, "exit": cr.exit, "wc": cr.wc, "wx": float(cr.wx), "wz": float(cr.wz),
			"prog": int(cr.prog), "dir": [cr.dir.x, cr.dir.y], "after": after}})
	w.write_case("tltw_wp", SRC_TLTW, items)
