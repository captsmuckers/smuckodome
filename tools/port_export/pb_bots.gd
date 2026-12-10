extends RefCounted
## Golden cases: the waypoint graph of scripts/modes/paintball/pb_bots.gd 236-410 (card P4-PB-01b; C#:
## port/core/Paintball/PbNav.cs, tests: port/tests/Paintball/PbNavTests.cs), over each map's real nav points.
## _walkable (236-254) casts physics rays, so here it is a scripted world (the I<Mode>World rule of PHASE4.md 3.0):
## every query (a, b) is answered by a fixed set of seeded 2D wall segments per map, and every query with its answer ([ax, ay, az, bx, by, bz, ok])
## is written to the map's "walk" table. The C# test answers IPbNavWorld.Walkable(a, b) from that table (and fails
## on a query Godot never made).
##   links:   _links(m) per map (+ the map's walk table: every query of all cases of that map; and the map's
##            bases, buckets and cover, which refill / cover read).
##   near:    _near(m, pos) for random feet points (some on upper floors, some off the graph).
##   path:    _path(m, from, goal) for random pairs (nav points, jittered points, unreachable goals).
##   refill:  _nearest_refill(m, p) with random jugs on the field (some taken: ent null or despawned).
##   cover:   _cover_spot(m, p, enemy) with random bodies (enemy null half the time: the enemy base).
## Text swaps (the composite only): `is_instance_valid(` -> `_x_valid(`.

const Cut = preload("res://tools/port_export/_cut.gd")
const Maps = preload("res://scripts/modes/paintball/maps.gd")
const PATH := "res://scripts/modes/paintball/pb_bots.gd"
const SRC := "scripts/modes/paintball/pb_bots.gd"
const MAP_IDS := ["backyard", "culdesac", "park", "site", "mall"]

const SHIMS := """
class FakeE:
	var global_position := Vector3.ZERO
	var _x_dead := false


class FakeP:
	var team := 0
	var global_position := Vector3.ZERO
	var _x_dead := false


class FakeM:
	var map = null
	var _pickups: Array = []
	var walls: Array = []        # [[Vector2 a, Vector2 b], ...]
	var walk := {}               # "ax,ay,az|bx,by,bz" -> [a, b, answer] (every query, first answer)
	var walk_order: Array = []
	func _x_walk(a: Vector3, b: Vector3) -> bool:
		var ok := true
		var a2 := Vector2(a.x, a.z)
		var b2 := Vector2(b.x, b.z)
		for w in walls:
			if Geometry2D.segment_intersects_segment(a2, b2, w[0], w[1]) != null:
				ok = false
				break
		if absf(b.y - a.y) > 2.5:
			ok = false
		var key := (var_to_bytes(a) + var_to_bytes(b)).hex_encode()
		if not walk.has(key):
			walk[key] = [a.x, a.y, a.z, b.x, b.y, b.z, ok]
			walk_order.append(key)
		return ok


static func _x_valid(e) -> bool:
	return e != null and not e._x_dead


static func _walkable(m, a: Vector3, b: Vector3) -> bool:
	return m._x_walk(a, b)
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var body: String = c.cut(PATH, {"consts": ["NAV_LINK"], "funcs": ["_links", "_path", "_near", "_nearest_refill", "_cover_spot"]})
	body = body.replace("is_instance_valid(", "_x_valid(")
	S = c.build("pb_bots", ["extends RefCounted", SHIMS, body])
	return S != null


static func _v(v: Vector3) -> Array:
	return [v.x, v.y, v.z]


func _q(g: RandomNumberGenerator, a: float, b: float) -> float:
	return roundf(g.randf_range(a, b) * 16.0) / 16.0


func run(w) -> void:
	if not _build():
		return
	var g := RandomNumberGenerator.new()
	g.seed = 2701
	var links_items: Array = []
	var near_items: Array = []
	var path_items: Array = []
	var refill_items: Array = []
	var cover_items: Array = []
	for id in MAP_IDS:
		var m = S.FakeM.new()
		m.map = Maps.make(id)
		var hx: float = m.map.half.x
		var hz: float = m.map.half.y
		var walls: Array = []
		for i in 10:
			var a := Vector2(_q(g, -hx, hx), _q(g, -hz, hz))
			var ang := g.randf_range(0.0, PI)
			var ln := _q(g, 1.0, 6.0)
			var b := a + Vector2(cos(ang), sin(ang)) * ln
			b = Vector2(roundf(b.x * 16.0) / 16.0, roundf(b.y * 16.0) / 16.0)
			m.walls.append([a, b])
			walls.append([[a.x, a.y], [b.x, b.y]])
		var nav: Array = m.map.nav
		var links: Array = S._links(m)
		var lo: Array = []
		for l in links:
			lo.append(l.duplicate(true))
		# a second call returns the cache (no new queries)
		var again: bool = S._links(m) == links
		var levels: Array = [0.0]
		for p in nav:
			if not levels.has(p.y):
				levels.append(p.y)
		for k in 40:
			var pos := Vector3(_q(g, -hx, hx), levels[g.randi_range(0, levels.size() - 1)] + _q(g, -0.5, 1.6), _q(g, -hz, hz))
			near_items.append({"id": "near %s #%d" % [id, k], "in": {"map": id, "pos": _v(pos)}, "out": S._near(m, pos)})
		for k in 60:
			var a: Vector3
			var b: Vector3
			if k % 3 == 0 and not nav.is_empty():
				a = nav[g.randi_range(0, nav.size() - 1)]
				b = nav[g.randi_range(0, nav.size() - 1)]
			else:
				a = Vector3(_q(g, -hx, hx), levels[g.randi_range(0, levels.size() - 1)], _q(g, -hz, hz))
				b = Vector3(_q(g, -hx, hx), levels[g.randi_range(0, levels.size() - 1)], _q(g, -hz, hz))
			if k % 17 == 5:
				b.y += 30.0   # no waypoint near the goal
			path_items.append({"id": "path %s #%d" % [id, k], "in": {"map": id, "from": _v(a), "goal": _v(b)}, "out": S._path(m, a, b)})
		for k in 40:
			var p = S.FakeP.new()
			p.team = g.randi_range(0, 1) if k % 13 != 0 else [-1, 2][k % 2]
			p.global_position = Vector3(_q(g, -hx, hx), 1.0, _q(g, -hz, hz))
			m._pickups = []
			var pks: Array = []
			for i in g.randi_range(0, 4):
				var st := g.randi_range(0, 2)   # 0 live, 1 null, 2 despawned
				var e = null
				var at := Vector3(_q(g, -hx, hx), 0.3, _q(g, -hz, hz))
				if st != 1:
					e = S.FakeE.new()
					e.global_position = at
					e._x_dead = st == 2
				var kind: String = "jug" if g.randf() < 0.8 else "slugger"
				m._pickups.append({"kind": kind, "pos": at, "ent": e, "t": 0.0})
				pks.append([kind, st, _v(at)])
			var r: Vector3
			if p.team >= 0 and p.team <= 1:
				r = S._nearest_refill(m, p)
				refill_items.append({"id": "refill %s #%d" % [id, k], "in": {"map": id, "team": p.team, "pos": _v(p.global_position),
					"pickups": pks}, "out": _v(r)})
			var en = null
			var enp = null
			if g.randf() < 0.5:
				en = S.FakeP.new()
				en.global_position = Vector3(_q(g, -hx, hx), 1.0, _q(g, -hz, hz))
				enp = _v(en.global_position)
			var pt: int = clampi(p.team, 0, 1)
			p.team = pt
			p.global_position.y = levels[g.randi_range(0, levels.size() - 1)] + 0.85 + _q(g, -0.3, 0.3)
			var cs: Vector3 = S._cover_spot(m, p, en)
			cover_items.append({"id": "cover %s #%d" % [id, k], "in": {"map": id, "team": pt, "pos": _v(p.global_position),
				"enemy": enp}, "out": null if cs == Vector3.INF else _v(cs)})
		var table: Array = []
		for key in m.walk_order:
			table.append(m.walk[key])
		var cov: Array = []
		for c in m.map.cover:
			cov.append([_v(c[0]), _v(c[1])])
		links_items.append({"id": "links %s" % id, "in": {"map": id, "nav": _vs(nav), "bases": _vs(m.map.bases),
			"buckets": _vs(m.map.buckets), "cover": cov, "walls": walls, "walk": table},
			"out": {"links": lo, "cached": again}})
	w.write_case("links", SRC, links_items)
	w.write_case("near", SRC, near_items)
	w.write_case("path", SRC, path_items)
	w.write_case("refill", SRC, refill_items)
	w.write_case("cover", SRC, cover_items)


static func _vs(a: Array) -> Array:
	var out: Array = []
	for v in a:
		out.append(_v(v))
	return out
