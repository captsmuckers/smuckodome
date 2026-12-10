extends RefCounted
## Golden cases: THE FLOOR IS LAVA critters' plan, games/floor_is_lava/enemies.gd 122-164 (plan, room_scale_at, sized)
## and 559-651 (_near_route, floor_cells) (card P4-FIL-19; C#: port/core/FloorIsLava/LavaCritters.cs, tests:
## port/tests/FloorIsLava/LavaCrittersTests.cs).
##   plan    plan(seed, order, level, 7) for seeds 1..60 (order = Seeded(s, ["en_lab_order"]).shuffled(0..6)) x off /
##           some / lots, and en_lab.gd digest() over them (lab lava_en_plan); plus the 20 lava_tower seeds' towers
##   sized   sized(kind, scale) for every kind at 6 scales
##   scale   room_scale_at(mode, k) for k -1..8 on 5 towers (seed 0 + 4 generated; built with lava_build.gd's builders)
##   near    _near_route(k, at, pad) on seeded points of those towers
##   cells   floor_cells(k, rad) on floors 1..6 of those towers, the physics answered by a fake world made of the
##           tower's records: _ground_at = the highest of the slabs (floor kk's at kk * FH, not inside a hatch of
##           floor kk - 1) and fixture tops in [to_y, from_y] under (x, z) (-INF if none); the body-box query hits
##           when the box overlaps a fixture's box (both open intervals). The C# test answers it the same way.
## Built from the real source with tools/port_export/_cut.gd (enemies.gd preloads engine scripts).

const Cut = preload("res://tools/port_export/_cut.gd")
const LB = preload("res://tools/port_export/lava_build.gd")
const PATH := "res://games/floor_is_lava/enemies.gd"
const SRC := "games/floor_is_lava/enemies.gd"

const SHIMS := """
const Seeded = preload("res://scripts/procgen/seeded.gd")
const Rooms = preload("res://games/floor_is_lava/rooms.gd")

var mode = null
var _x_fixtures: Array = []


func _prep() -> void:
	pass


func _B(k: int) -> float:
	return k * mode.FH


## The fake world: slabs (with their hatches) and the fixtures' boxes.
func _ground_at(x: float, z: float, from_y: float, to_y: float) -> float:
	var best := -INF
	for kk in 8:
		var y: float = kk * mode.FH
		if y > from_y or y < to_y:
			continue
		var hole := false
		if kk >= 1 and kk - 1 < mode.holes.size():
			for h in mode.holes[kk - 1]:
				if absf(x - float(h[0])) < float(h[2]) * 0.5 and absf(z - float(h[1])) < float(h[3]) * 0.5:
					hole = true
		if not hole:
			best = maxf(best, y)
	for f in mode.fixtures:
		var p: Vector3 = f.p
		var s: Vector3 = f.s
		if p.y > from_y or p.y < to_y:
			continue
		if absf(x - p.x) < s.x * 0.5 and absf(z - p.z) < s.z * 0.5:
			best = maxf(best, p.y)
	return best


func _x_hit(c: Vector3, size: Vector3) -> bool:
	for f in mode.fixtures:
		var p: Vector3 = f.p
		var s: Vector3 = f.s
		var fc := Vector3(p.x, p.y - s.y * 0.5, p.z)
		if absf(c.x - fc.x) < (size.x + s.x) * 0.5 and absf(c.y - fc.y) < (size.y + s.y) * 0.5 and absf(c.z - fc.z) < (size.z + s.z) * 0.5:
			return true
	return false
"""

var S = null
var lb = null


func _build() -> bool:
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": ["CHANCE", "THEME_KINDS", "KIND_IDS", "KINDS", "ROUTE_CLEAR", "R", "WALL_IN", "CELL"],
		"vars": ["_cells"], "funcs": ["plan", "room_scale_at", "sized", "_near_route", "floor_cells"],
		"swaps": {"floor_cells": [["if not _space.intersect_shape(q, 1).is_empty():", "if _x_hit(q.transform.origin, box.size):"],
			["\tq.exclude = _ex\n", ""]]}})
	S = c.build("lava_critters", ["extends RefCounted", SHIMS, body])
	if S == null:
		return false
	lb = LB.new()
	return lb._build()


static func j(v):
	return LB.j(v)


func _towers() -> Array:
	var g := RandomNumberGenerator.new()
	g.seed = 2609
	var seeds: Array = [1, 2, 3, 7, 42, 77, 1234, 99991, -5, 2147483648]
	for k in 10:
		seeds.append(g.randi_range(1, 999999))
	return seeds


func run(w) -> void:
	if not _build():
		return
	var Seeded = preload("res://scripts/procgen/seeded.gd")
	var seeds := _towers()
	# ---- plan
	var items: Array = []
	var all: Array = []
	for s in range(1, 61):
		var order: Array = Seeded.new(s, ["en_lab_order"]).shuffled([0, 1, 2, 3, 4, 5, 6])
		var per := {}
		for lvl in ["off", "some", "lots"]:
			var p: Array = S.plan(s, order, lvl, 7)
			all.append(p)
			per[lvl] = p
		items.append({"id": "plan s=%d" % s, "in": {"s": s, "order": order}, "out": per})
	items.append({"id": "digest", "in": {}, "out": {"digest": Seeded.layout_hash(all)}})
	var P = lb.P
	for s in seeds:
		var order: Array = P.floor_order(s)
		var per := {}
		for lvl in ["off", "some", "lots", "bogus"]:
			per[lvl] = S.plan(s, order + [7], lvl, 7)
		items.append({"id": "tower s=%d" % s, "in": {"s": s, "order": order + [7]}, "out": per})
	w.write_case("plan", SRC, items)
	# ---- sized
	items = []
	for kind in S.KIND_IDS:
		for sc in [0.5, 1.0, 1.0005, 1.002, 2.0, 3.3]:
			var r: Array = S.sized(kind, sc)
			items.append({"id": "%s x%s" % [kind, str(sc)], "in": {"kind": kind, "sc": sc}, "out": {"fit": j(r[0]), "g": r[1]}})
	w.write_case("sized", SRC, items)
	# ---- scale, near, cells on 5 towers
	var scale: Array = []
	var near: Array = []
	var cells: Array = []
	var g := RandomNumberGenerator.new()
	g.seed = 4401
	for s in [0, seeds[0], seeds[4], seeds[10], seeds[12]]:
		var m = lb._mk(true)
		m._build_layout(s)
		var e = S.new()
		e.mode = m
		var sc: Array = []
		for k in range(-1, 9):
			sc.append([k, S.room_scale_at(m, k)])
		scale.append({"id": "scale s=%d" % s, "in": {"s": s}, "out": {"scale": sc}})
		var nr: Array = []
		for i in 200:
			var k := g.randi_range(0, 7)
			var at := Vector3(snappedf(g.randf_range(-12.5, 12.5), 0.01), k * 9.0 + snappedf(g.randf_range(-0.5, 4.0), 0.01), snappedf(g.randf_range(-7.5, 7.5), 0.01))
			var pad: float = [0.0, 0.35, 0.8][i % 3]
			nr.append([k, j(at), pad, e._near_route(k, at, pad)])
		near.append({"id": "near s=%d" % s, "in": {"s": s}, "out": {"near": nr}})
		for k in range(1, 7):
			for rad in [0.35, 0.35 * 1.6]:
				cells.append({"id": "cells s=%d k=%d r=%s" % [s, k, str(rad)], "in": {"s": s, "k": k, "rad": rad}, "out": {"cells": j(e.floor_cells(k, rad))}})
		m.free()
	w.write_case("scale", SRC, scale)
	w.write_case("near", SRC, near)
	w.write_case("cells", SRC, cells)
