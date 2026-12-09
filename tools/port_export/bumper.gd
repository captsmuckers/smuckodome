extends RefCounted
## Golden cases: the procedural floor of games/bumper/game.gd (C#: port/core/Modes/Bumper/BumperFloor.cs, tests:
## port/tests/Modes/Bumper/BumperFloor*Tests.cs). Pure: the arena layouts and the seeded floor variants.
##   layout:   _layout_of for the 3 arenas x outer 1..3: [ring, origin, basis x / z columns, top part size].
##   seats:    _seats(n, outer).
##   feet:     _feet of every layout, then _foot_dist / _bump_dist of random points, _area.
##   sym:      _ring_sym (d, next) and _ring_ids for each arena / outer / ring / seat count.
##   variants: _variant(seed, map, round, n, outer, layout): tries / fallback / why, and the variant (holes, bumps,
##             crumble order, pattern, d); plus _check of mutated variants (each rejection message).
## Built from the real source with tools/port_export/_cut.gd (game.gd does not compile under --script).

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://games/bumper/game.gd"
const SRC := "games/bumper/game.gd"

const CONSTS := ["MAPS", "MAP_IDS", "RINGS", "SEGS", "SEAT_CLEAR", "MIN_SOLID", "MAX_ORBIT", "VARIANT_TRIES", "Seeded"]
const FUNCS := ["_layout_of", "_boards", "_variant", "_seats", "_feet", "_foot_dist", "_bump_dist", "_area", "_ring_sym",
	"_ring_ids", "_orbit", "_gen", "_near_seat", "_check", "_bump_parts"]

const SHIMS := """
const DARK_WOOD := Color(0.3, 0.2, 0.12)
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": CONSTS, "funcs": FUNCS})
	S = c.build("bumper", ["extends RefCounted", SHIMS, body])
	return S != null


static func _top_size(t: Array) -> Vector3:
	var p: Dictionary = t[2][0]
	if p.has("size"):
		return p.size
	return Vector3(p.radius * 2.0, p.height, p.radius * 2.0)


static func _v(v: Dictionary) -> Dictionary:
	var bumps: Array = []
	for b in v.get("bumps", []):
		bumps.append([b.kind, b.tile, Cut.v2(b.p), Cut.v2(b.tan), b.d])
	var order: Array = []
	for k in v.get("order", {}):
		order.append([k, v.order[k]])
	var pat: Array = []
	for k in v.get("pattern", {}):
		pat.append([k, v.pattern[k]])
	var dd: Array = []
	for k in v.get("d", {}):
		dd.append([k, v.d[k]])
	return {"holes": v.get("holes", []), "bumps": bumps, "order": order, "pattern": pat, "d": dd}


func run(w) -> void:
	if not _build():
		return
	var m = S.new()
	var g := RandomNumberGenerator.new()
	g.seed = 1897
	var items: Array = []
	var lays := {}
	for map in m.MAP_IDS:
		for outer in [1, 2, 3]:
			var lay: Array = m._layout_of(m.MAPS[map], outer)
			lays[[map, outer]] = lay
			var tiles: Array = []
			for t in lay:
				var xf: Transform3D = t[1]
				tiles.append([t[0], Cut.v3(xf.origin), Cut.v3(xf.basis.x), Cut.v3(xf.basis.z), Cut.v3(_top_size(t))])
			items.append({"id": "layout %s outer=%d" % [map, outer], "in": {"map": map, "outer": outer}, "out": {"tiles": tiles}})
	w.write_case("layout", SRC, items)

	items = []
	for outer in [1, 2, 3]:
		for n in range(1, 17):
			items.append({"id": "seats n=%d outer=%d" % [n, outer], "in": {"n": n, "outer": outer}, "out": {"v": m._seats(n, outer).map(func(p): return Cut.v2(p))}})
	w.write_case("seats", SRC, items)

	items = []
	for key in lays:
		var feet: Array = m._feet(m.MAPS[key[0]], lays[key])
		var fo: Array = []
		for f in feet:
			var r: Array = [f.ring, Cut.v2(f.o), f.kind, f.area]
			if f.kind == "sector":
				r.append_array([f.r0, f.r1, f.a0, f.a1])
			elif f.kind == "rect":
				r.append_array([Cut.v2(f.rect.position), Cut.v2(f.rect.size)])
			else:
				r.append(f.r1)
			fo.append(r)
		var pts: Array = []
		for k in 40:
			var p := Vector2(roundf(g.randf_range(-12, 12) * 32.0) / 32.0, roundf(g.randf_range(-12, 12) * 32.0) / 32.0)
			var li := g.randi_range(0, feet.size() - 1)
			pts.append([Cut.v2(p), li, m._foot_dist(feet[li], p)])
		var bd: Array = []
		for k in 20:
			var b := {"kind": "noodle" if g.randf() < 0.5 else "bollard", "p": Vector2(roundf(g.randf_range(-10, 10) * 32.0) / 32.0, roundf(g.randf_range(-10, 10) * 32.0) / 32.0)}
			var a := g.randf_range(0, TAU)
			b["tan"] = Vector2(cos(a), sin(a))
			var p := Vector2(roundf(g.randf_range(-12, 12) * 32.0) / 32.0, roundf(g.randf_range(-12, 12) * 32.0) / 32.0)
			bd.append([b.kind, Cut.v2(b.p), Cut.v2(b.tan), Cut.v2(p), m._bump_dist(b, p)])
		var holes: Array = []
		for k in g.randi_range(0, 6):
			holes.append(g.randi_range(0, feet.size() - 1))
		items.append({"id": "feet %s outer=%d" % key, "in": {"map": key[0], "outer": key[1], "holes": holes},
			"out": {"feet": fo, "pts": pts, "bumps": bd, "area": m._area(feet, []), "area_holes": m._area(feet, holes)}})
	w.write_case("feet", SRC, items)

	items = []
	for key in lays:
		var feet: Array = m._feet(m.MAPS[key[0]], lays[key])
		for k in range(0, key[1] + 1):
			for n in range(2, 17):
				var sym: Dictionary = m._ring_sym(feet, k, n)
				var nx: Array = []
				for li in sym.next:
					nx.append([li, sym.next[li]])
				var orb: Array = []
				if int(sym.d) >= 2:
					orb = m._orbit(sym.next.keys()[0], sym)
				items.append({"id": "sym %s outer=%d k=%d n=%d" % [key[0], key[1], k, n], "in": {"map": key[0], "outer": key[1], "k": k, "n": n},
					"out": {"ids": m._ring_ids(feet, k), "d": sym.d, "next": nx, "orbit": orb}})
	w.write_case("sym", SRC, items)

	items = []
	for c in 240:
		var s := g.randi_range(1, 1 << 30) if c % 40 != 0 else c + 1
		var map: String = m.MAP_IDS[c % 3]
		var rnd := g.randi_range(1, 3)
		var n := g.randi_range(2, 16)
		var outer := g.randi_range(1, 3)
		var lay: Array = lays[[map, outer]]
		var res: Dictionary = m._variant(s, map, rnd, n, outer, lay)
		var muts: Array = []
		var out := {"tries": res.tries, "fallback": res.fallback, "why": res.why, "v": _v(res.v)}
		if not res.v.is_empty():
			var feet: Array = m._feet(m.MAPS[map], lay)
			var seats: Array = m._seats(n, outer)
			var whys: Array = []
			for mi in 6:
				var v: Dictionary = res.v.duplicate(true)
				var kind := g.randi_range(0, 5)
				if kind == 0:
					v.holes.append(g.randi_range(0, feet.size() - 1))
				elif kind == 1 and not v.bumps.is_empty():
					var b: Dictionary = v.bumps[g.randi_range(0, v.bumps.size() - 1)]
					b.p = b.p + Vector2(roundf(g.randf_range(-3, 3) * 8.0) / 8.0, roundf(g.randf_range(-3, 3) * 8.0) / 8.0)
				elif kind == 2:
					var k: int = g.randi_range(1, outer)
					if not (v.order[k] as Array).is_empty():
						v.order[k].pop_back()
				elif kind == 3:
					v.holes.clear()
					var li := g.randi_range(0, feet.size() - 1)
					v.holes.append(li)
				elif kind == 4 and not v.bumps.is_empty():
					v.bumps[0].d = g.randi_range(1, 5)
				muts.append(_v(v))
				whys.append(m._check(v, feet, seats, n, outer))
			out["muts"] = whys
		items.append({"id": "variant#%d seed=%d %s r%d n=%d outer=%d" % [c, s, map, rnd, n, outer], "in": {"seed": s, "map": map, "round": rnd, "n": n, "outer": outer, "muts": muts}, "out": out})
	w.write_case("variants", SRC, items)
