extends RefCounted
## THE FLOOR IS LAVA: procedural floors from hand-made pieces (2026-12-05 pilot; design doc section 0b).
## The host picks a seed; every peer runs generate(seed) and builds the same tower (game.gd _build_layout).
## seed 0 = the classic hand-built tower (game.gd _f_*), which stays as it was.
##
## How a floor is made (gen_floor):
##  1. The floor keeps its room (the theme). Garage first, attic last; the five rooms between are shuffled.
##  2. Three ROUTE pieces of that theme (each a hand-made climb that ends in its own hatch: a ladder, a rope or
##     pipe, climbing holds, or a perch under the hatch to pull yourself up) are picked (lower floors lean to
##     the easy ones, higher floors to the hard ones; different exit kinds when the theme has them) and put
##     against a wall: which wall, where along it (a 0.5 m grid), mirrored or not. Hatches end up >= SPREAD
##     apart, clear of the ceiling lamps, of the roof's water tower (attic) and of the landing spots.
##  3. Three or four DECOY pieces (climbables that go nowhere) go in the room's free wall space, away from
##     the routes, plus the odd prop.
##  4. validate(): scripts/procgen/reach.gd proves every hatch can be climbed to from the floor with the
##     movement a bot always manages (Reach.safe()), that no hatch is too easy (RAMP_MIN / RAMP_SUM moves,
##     no plain staircase), that nothing reaches a hatch in two moves even for a great jumper (Reach.best())
##     and that every decoy is a real dead end for that great jumper (it can't reach a hatch from the top of
##     one without going back down). Any failure rerolls the floor with seed + attempt.
##  5. MAX_ATT failures: that floor falls back to its classic hand-built room.
## Pieces are written in the classic room's coordinates (most are the classic routes, unchanged), with the
## wall they stand against (home). Ctx moves them: it rotates the home wall onto the target wall, mirrors,
## slides along it and records boxes / ladders / ropes as plain data (recs). Nothing is built until the whole
## floor is valid; game.gd then builds recs with the same builders the classic rooms use.

const Seeded = preload("res://scripts/procgen/seeded.gd")
const Reach = preload("res://scripts/procgen/reach.gd")

const NF := 7
const THEMES := ["garage", "kitchen", "kids", "laundry", "living", "library", "attic"]
const MAX_ATT := 40           # floor rerolls before the classic room is used
const TRIES := 28             # places tried per piece
const SPREAD := 7.0           # hatches at least this far apart (centres)
const MARGIN := 0.5           # between two pieces
const DECOY_AWAY := 2.5       # between a decoy and a route piece
const LAMPS := [Vector2(-7.0, 0.0), Vector2(0.0, 0.0), Vector2(7.0, 0.0)]   # ceiling lamps (game.gd _room)
const SPAWN := Rect2(-8.0, 3.4, 14.0, 4.1)                                    # the garage spawn rows (round_spawn)
## The roof's fixtures (game.gd _f_roof): the attic's hatches stay clear of them.
const ROOF_KEEP := [Rect2(-2.4, -0.4, 2.8, 2.8), Rect2(3.3, 2.5, 1.4, 1.0), Rect2(5.2, -3.1, 1.2, 1.2), Rect2(11.0, 3.6, 1.2, 2.4), Rect2(-9.5, 3.7, 1.0, 1.0)]
## Difficulty ramp per floor (garage .. attic): the fewest moves (Reach.safe()) to the nearest hatch, and to
## all three together; decoys per floor; how much stretch pieces may be pulled apart (wider gaps).
const RAMP_MIN := [4, 4, 4, 4, 4, 4, 5]
const RAMP_SUM := [13, 13, 14, 14, 14, 15, 16]
const RAMP_DECOYS := [3, 3, 3, 4, 4, 4, 4]
const RAMP_STRETCH := [0.0, 0.03, 0.05, 0.07, 0.09, 0.11, 0.12]

const WOOD := Color(0.55, 0.38, 0.22)
const DARK_WOOD := Color(0.32, 0.2, 0.12)
const WHITE := Color(0.95, 0.95, 0.95)

var classic_holes: Array = []   # game.gd HOLES (the fallback)
var lib: Array = []             # per theme: {"routes": [piece], "decoys": [piece], "props": [piece]}


func _init(holes: Array) -> void:
	classic_holes = holes
	_make_lib()


# ------------------------------------------------------------------ the layout

## The theme on each floor: garage, five shuffled, attic.
static func floor_order(tseed: int) -> Array:
	if tseed == 0:
		return [0, 1, 2, 3, 4, 5, 6]
	var r := Seeded.new(tseed, ["fil", "order"])
	return [0] + r.shuffled([1, 2, 3, 4, 5]) + [6]


## The whole tower: {"seed", "order", "floors": [floor]}. floor = {"theme", "holes": [[x, z, w, d]],
## "recs", "routes", "decoys", "attempt", "fallback", "moves", "fails"}. All plain data; game.gd builds it.
func generate(tseed: int) -> Dictionary:
	var order := floor_order(tseed)
	var floors: Array = []
	var below: Array = []
	for k in NF:
		var f := gen_floor(tseed, k, int(order[k]), below)
		floors.append(f)
		below = f.holes
	return {"seed": tseed, "order": order, "floors": floors}


func gen_floor(tseed: int, k: int, theme: int, below: Array) -> Dictionary:
	var fails := {}
	for att in MAX_ATT:
		var rng := Seeded.new(tseed, ["fil", k, THEMES[theme], att])
		var f := _try_floor(rng, k, theme, below)
		if f.has("why"):
			var w := str(f.why)
			fails[w] = int(fails.get(w, 0)) + 1
			continue
		f["attempt"] = att
		f["fails"] = fails
		return f
	return {"theme": theme, "fallback": true, "holes": classic_holes[theme].duplicate(true), "recs": [], "routes": [],
		"decoys": [], "attempt": MAX_ATT, "fails": fails, "moves": []}


func _try_floor(rng: Seeded, k: int, theme: int, below: Array) -> Dictionary:
	var L: Dictionary = lib[theme]
	var reserved: Array = []
	for h in below:
		reserved.append(hole_rect(h).grow(1.0))   # people come up there: keep the column clear
	if k == 0:
		reserved.append(SPAWN)
	var used: Array = []
	var route_rects: Array = []
	var holes: Array = []
	var recs: Array = []
	var routes: Array = []
	var decoys: Array = []
	var ids: Array = []
	for pc in _pick_routes(rng, L.routes, k):
		var c := _place(rng, pc, k, used, reserved, holes, route_rects)
		if c == null:
			return {"why": "no room for a route"}
		used.append(c.rect)
		route_rects.append(c.rect)
		holes.append(c.holes[0])
		recs.append_array(c.recs)
		routes.append_array(c.routes)
		ids.append(pc.id)
	var want: int = RAMP_DECOYS[k]
	var got := 0
	for pc in rng.shuffled(L.decoys):
		if got >= want:
			break
		var c := _place(rng, pc, k, used, reserved, [], route_rects)
		if c == null:
			continue
		used.append(c.rect)
		recs.append_array(c.recs)
		decoys.append_array(c.decoys)
		ids.append(pc.id)
		got += 1
	if got < 3:
		return {"why": "no room for decoys"}
	for pc in L.props:
		if rng.chance(0.7):
			var c := _place(rng, pc, k, used, reserved, [], route_rects)
			if c != null:
				used.append(c.rect)
				recs.append_array(c.recs)
				ids.append(pc.id)
	var rep := validate(k, recs, holes, routes, decoys)
	if rep.has("why"):
		return {"why": rep.why}
	return {"theme": theme, "fallback": false, "holes": holes, "recs": recs, "routes": routes, "decoys": decoys,
		"moves": rep.moves, "best": rep.best, "pieces": ids}


## Three route pieces: weighted toward the floor's tier, different exits where the theme has them.
func _pick_routes(rng: Seeded, all: Array, k: int) -> Array:
	var want_t := float(k) / 3.0   # 0 on the garage .. 2 in the attic
	var pool := all.duplicate()
	var out: Array = []
	var exits: Array = []
	while out.size() < 3 and not pool.is_empty():
		var w: Array = []
		for pc in pool:
			var x := 1.0 / (1.0 + absf(float(pc.tier) - want_t) * 1.5)
			if str(pc.exit) in exits:
				x *= 0.15
			w.append(x)
		var i := rng.pick_weighted(w)
		out.append(pool[i])
		exits.append(str(pool[i].exit))
		pool.remove_at(i)
	return out


## A place for one piece (or null): a wall it fits on, mirrored or not, slid along on a 0.5 m grid.
func _place(rng: Seeded, pc: Dictionary, k: int, used: Array, reserved: Array, holes: Array, route_rects: Array) -> Ctx:
	var is_route := str(pc.kind) == "route"
	for t in TRIES:
		var wall: String = rng.pick(pc.walls)
		var m := -1.0 if rng.chance(0.5) else 1.0
		var db := 0.0
		if float(pc.slide) > 0.0:
			db = rng.on_grid(-float(pc.slide), float(pc.slide), 0.5)
		var s := 1.0
		if bool(pc.stretch):
			s = 1.0 + snappedf(rng.f(0.0, float(RAMP_STRETCH[k])), 0.01)
		var c := Ctx.new()
		c.setup(str(pc.home), wall, m, 0.0, db, s)
		(pc.fn as Callable).call(c)
		var Lw := Ctx.wall_len(wall)
		var lo := -Lw * 0.5 - c.ext_a.x
		var hi := Lw * 0.5 - c.ext_a.y
		if hi < lo - 0.001 or c.ext_b.x < -0.01 or c.ext_b.y > Ctx.wall_len(Ctx.side_of(wall)) - 0.01:
			continue
		var du := 0.0
		if int(pc.corner) != 0:
			du = lo if int(pc.corner) * m < 0.0 else hi
		else:
			var g0 := ceilf(lo / 0.5 - 0.001) * 0.5
			var g1 := floorf(hi / 0.5 + 0.001) * 0.5
			if g1 < g0:
				continue
			du = g0 + 0.5 * float(rng.i(0, int(round((g1 - g0) / 0.5))))
		var c2 := Ctx.new()
		c2.setup(str(pc.home), wall, m, du, db, s)
		(pc.fn as Callable).call(c2)
		var r := c2.rect
		if not Rect2(-Ctx.HX, -Ctx.HZ, Ctx.HX * 2.0, Ctx.HZ * 2.0).grow(0.02).encloses(r):
			continue
		var ok := true
		for u in used:
			if r.grow(MARGIN).intersects(u):
				ok = false
				break
		for u in reserved:
			if ok and r.intersects(u):
				ok = false
		if ok and is_route:
			var hr := hole_rect(c2.holes[0])
			var hc := hr.get_center()
			for h in holes:
				if hc.distance_to(hole_rect(h).get_center()) < SPREAD:
					ok = false
			for lp in LAMPS:
				if Reach.rect_gap(hr, Rect2(lp - Vector2(0.35, 0.35), Vector2(0.7, 0.7))) < 0.3:
					ok = false
			if k == NF - 1:
				for rk in ROOF_KEEP:
					if hr.intersects((rk as Rect2).grow(1.0)):
						ok = false
		elif ok:
			for rr in route_rects:
				if r.grow(DECOY_AWAY).intersects(rr):
					ok = false
		if ok:
			return c2
	return null


static func hole_rect(h: Array) -> Rect2:
	return Rect2(float(h[0]) - float(h[2]) * 0.5, float(h[1]) - float(h[3]) * 0.5, float(h[2]), float(h[3]))


# ------------------------------------------------------------------ validation (scripts/procgen/reach.gd)

## Reach input from recs: surfaces (the floor first), climbs, goals (this floor's hatches; rim at FH).
static func reach_input(recs: Array, holes: Array) -> Dictionary:
	var S: Array = [{"r": Rect2(-Ctx.HX, -Ctx.HZ, Ctx.HX * 2.0, Ctx.HZ * 2.0), "y": 0.0, "y0": -0.3}]
	var C: Array = []
	for r in recs:
		match str(r.f):
			"blk", "plat", "hang":
				S.append({"r": Rect2(float(r.x) - float(r.w) * 0.5, float(r.z) - float(r.d) * 0.5, r.w, r.d), "y": float(r.top),
					"y0": float(r.y0) if str(r.f) == "blk" else float(r.top) - 0.25})
			"tower":
				S.append({"r": Rect2(float(r.x) - float(r.s) * 0.5, float(r.z) - float(r.s) * 0.5, r.s, r.s), "y": float(r.top), "y0": 0.0})
			"wshelf":
				var n: Vector3 = r.n
				var ax := absf(n.z) > 0.5
				var sx: float = float(r.w) if ax else float(r.d)
				var sz: float = float(r.d) if ax else float(r.w)
				var c: Vector3 = r.c
				S.append({"r": Rect2(c.x - sx * 0.5, c.z - sz * 0.5, sx, sz), "y": float(r.top), "y0": float(r.top) - 0.2})
			"solid":
				var sz3: Vector3 = r.size
				var c3: Vector3 = r.c
				S.append({"r": Rect2(c3.x - sz3.x * 0.5, c3.z - sz3.z * 0.5, sz3.x, sz3.z), "y": c3.y + sz3.y * 0.5, "y0": c3.y - sz3.y * 0.5})
			"ladder":
				var b := Ctx.ladder_box(r.at, r.n)
				C.append({"r": b, "y0": float(r.y0), "y1": float(r.y1)})
			"rope":
				C.append({"r": Rect2(float(r.x) - 0.15, float(r.z) - 0.15, 0.3, 0.3), "y0": float(r.y0), "y1": float(r.y1)})
			"holds":
				C.append({"r": Ctx.holds_box(r.at, r.n, float(r.w)), "y0": float(r.y0), "y1": float(r.y1)})
	var G: Array = []
	for h in holes:
		G.append({"r": hole_rect(h), "y": Ctx.FH})
	return {"s": S, "c": C, "g": G}


## Why a floor is no good ({"why": ...}) or its numbers ({"moves": per hatch, "best": per hatch, "kinds"}).
func validate(k: int, recs: Array, holes: Array, routes: Array, decoys: Array) -> Dictionary:
	return check(k, reach_input(recs, holes), holes, routes, decoys)


## The same on any Reach input (game.gd also runs it on the colliders it built: lab lava_procgen).
static func check(k: int, inp_raw: Dictionary, holes: Array, routes: Array, decoys_raw: Array) -> Dictionary:
	# Everything to the millimetre first: the generator works in doubles, the built colliders come back as
	# float32 (Vector3 / AABB), and a decoy 1.0 m over a perch sat exactly on the "no going back down" line
	# (seed 103613: accepted when generated, a leak when built). Snapped, both see the same numbers.
	var inp := _snap_input(inp_raw)
	var decoys: Array = []
	for d in decoys_raw:
		var dd: Dictionary = (d as Dictionary).duplicate()
		dd["p"] = (d.p as Vector3).snapped(Vector3.ONE * 0.001)
		decoys.append(dd)
	var S: Array = inp.s
	var nS := S.size()
	var nC: int = (inp.c as Array).size()
	# 1. every hatch can be climbed to (the moves a bot always makes), and none too easily
	var g := Reach.build(S, inp.c, inp.g, Reach.safe())
	var res := Reach.search(g, [0])
	if OS.get_environment("FIL_DEBUG") == "1":
		_debug(k, inp, g, res, "safe")
		var g2 := Reach.build(S, inp.c, inp.g, Reach.best())
		_debug(k, inp, g2, Reach.search(g2, [0]), "best")
	var moves: Array = []
	var kinds: Array = []
	var tot := 0
	for i in holes.size():
		var d: int = res.dist[nS + nC + i]
		if d < 0:
			return {"why": "a hatch can't be reached"}
		var pk := Reach.path_kinds(res, nS + nC + i)
		if Reach.is_staircase(pk):
			return {"why": "a staircase"}
		moves.append(d)
		kinds.append(pk)
		tot += d
	if moves.min() < int(RAMP_MIN[k]):
		return {"why": "too easy (a hatch in %d moves)" % moves.min()}
	if tot < int(RAMP_SUM[k]):
		return {"why": "too easy (%d moves in all)" % tot}
	# 2. a great jumper: no hatch within two moves of the floor; every decoy a dead end
	var S2 := S.duplicate()
	for d in decoys:
		var P: Vector3 = d.p
		S2.append({"r": Rect2(P.x - 0.3, P.z - 0.3, 0.6, 0.6), "y": P.y, "y0": P.y})
	var gb := Reach.build(S2, inp.c, inp.g, Reach.best())
	var nS2 := S2.size()
	var rb := Reach.search(gb, [0])
	var best: Array = []
	for i in holes.size():
		var d: int = rb.dist[nS2 + nC + i]
		best.append(d)
		if d >= 0 and d <= 2:
			return {"why": "a hatch two moves from the floor"}
	for j in decoys.size():
		var P2: Vector3 = decoys[j].p
		var rd := Reach.search(gb, [nS + j], P2.y - DROP_BACK)
		for i in holes.size():
			if int(rd.dist[nS2 + nC + i]) >= 0:
				if OS.get_environment("FIL_DEBUG") == "1":
					var inp2 := {"s": S2, "c": inp.c, "g": inp.g}
					print("F%d decoy %s at %s leaks:" % [k + 1, str(decoys[j].get("what", j)), str(P2)])
					_debug(k, inp2, gb, rd, "decoy")
				return {"why": "a decoy that isn't a dead end"}
	# 3. the bots' waypoints stand on something
	for rt in routes:
		for w in rt:
			if str(w.a) in ["go", "jump"]:
				var p: Vector3 = w.p
				var on := false
				for s in S:
					if absf(float(s.y) - p.y) < 0.06 and (s.r as Rect2).grow(0.06).has_point(Vector2(p.x, p.z)):
						on = true
						break
				if not on:
					return {"why": "a bot waypoint in the air"}
	return {"moves": moves, "best": best, "kinds": kinds}


## A dead-end check may go this far back down (a little over 1 m, so a perch exactly 1 m lower counts).
const DROP_BACK := 1.02


static func _snap_input(inp: Dictionary) -> Dictionary:
	var sn := func(r: Rect2) -> Rect2:
		return Rect2(snappedf(r.position.x, 0.001), snappedf(r.position.y, 0.001), snappedf(r.size.x, 0.001), snappedf(r.size.y, 0.001))
	var out := {"s": [], "c": [], "g": []}
	for x in inp.s:
		out.s.append({"r": sn.call(x.r), "y": snappedf(float(x.y), 0.001), "y0": snappedf(float(x.y0), 0.001)})
	for x in inp.c:
		out.c.append({"r": sn.call(x.r), "y0": snappedf(float(x.y0), 0.001), "y1": snappedf(float(x.y1), 0.001)})
	for x in inp.g:
		out.g.append({"r": sn.call(x.r), "y": snappedf(float(x.y), 0.001)})
	return out


## FIL_DEBUG=1: every node, and the way found to each hatch.
static func _debug(k: int, inp: Dictionary, g: Dictionary, res: Dictionary, what: String) -> void:
	var S: Array = inp.s
	var C: Array = inp.c
	var name := func(v: int) -> String:
		if v < S.size():
			return "S%d(y%.1f %s)" % [v, float(S[v].y), str((S[v].r as Rect2))]
		if v < S.size() + C.size():
			var c: Dictionary = C[v - S.size()]
			return "C%d(%.1f-%.1f %s)" % [v - S.size(), float(c.y0), float(c.y1), str(c.r)]
		return "G%d" % (v - S.size() - C.size())
	for i in (inp.g as Array).size():
		var gi: int = S.size() + C.size() + i
		var parts: Array = []
		for v in Reach.path_nodes(res, gi):
			parts.append(name.call(v) + ("<-" + str(res.how[v]) if str(res.how[v]) != "" else ""))
		print("F%d %s hatch %d %s: %d moves: %s" % [k + 1, what, i, str(inp.g[i].r), int(res.dist[gi]), " ".join(PackedStringArray(parts))])


# ------------------------------------------------------------------ a piece, placed (plain data)

class Ctx:
	const HX := 12.5
	const HZ := 7.5
	const FH := 9.0
	const CLEAR := 8.7
	const TOPP := CLEAR - 1.8
	var recs: Array = []
	var holes: Array = []
	var routes: Array = []
	var decoys: Array = []
	var rect := Rect2()
	var _has := false
	var ext_a := Vector2(INF, -INF)
	var ext_b := Vector2(INF, -INF)
	var home := "n"
	var wall := "n"
	var m := 1.0
	var du := 0.0
	var db := 0.0
	var s := 1.0
	var swap := false
	var nh: Array = []   # the hatch, native
	var _tw := 0

	static func O(w: String) -> Vector2:
		match w:
			"s":
				return Vector2(0, HZ)
			"w":
				return Vector2(-HX, 0)
			"e":
				return Vector2(HX, 0)
		return Vector2(0, -HZ)

	static func T(w: String) -> Vector2:
		match w:
			"s":
				return Vector2(-1, 0)
			"w":
				return Vector2(0, -1)
			"e":
				return Vector2(0, 1)
		return Vector2(1, 0)

	static func Nn(w: String) -> Vector2:
		match w:
			"s":
				return Vector2(0, -1)
			"w":
				return Vector2(1, 0)
			"e":
				return Vector2(-1, 0)
		return Vector2(0, 1)

	static func wall_len(w: String) -> float:
		return HX * 2.0 if w == "n" or w == "s" else HZ * 2.0

	## A wall at right angles (its length is the room's depth seen from w).
	static func side_of(w: String) -> String:
		return "e" if w == "n" or w == "s" else "n"

	static func ladder_box(at: Vector3, n: Vector3) -> Rect2:
		var t := n.cross(Vector3.UP)
		var c := at + n * 0.17
		var sx := absf(t.x) * 0.8 + absf(n.x) * 0.45
		var sz := absf(t.z) * 0.8 + absf(n.z) * 0.45
		return Rect2(c.x - sx * 0.5, c.z - sz * 0.5, sx, sz)

	static func holds_box(at: Vector3, n: Vector3, w: float) -> Rect2:
		var t := n.cross(Vector3.UP)
		var c := at + n * 0.2
		var sx := absf(t.x) * w + absf(n.x) * 0.45
		var sz := absf(t.z) * w + absf(n.z) * 0.45
		return Rect2(c.x - sx * 0.5, c.z - sz * 0.5, sx, sz)

	func setup(h: String, w: String, mirror: float, slide_u: float, slide_b: float, stretch: float) -> void:
		home = h
		wall = w
		m = mirror
		du = slide_u
		db = slide_b
		s = stretch
		swap = (h == "n" or h == "s") != (w == "n" or w == "s")

	## Native (classic room) point -> placed.
	func P(x: float, z: float) -> Vector2:
		var d := Vector2(x, z) - O(home)
		var a := d.dot(T(home)) * s * m + du
		var b := d.dot(Nn(home)) + db
		return O(wall) + T(wall) * a + Nn(wall) * b

	func P3(v: Vector3) -> Vector3:
		var p := P(v.x, v.z)
		return Vector3(p.x, v.y, p.y)

	## Native direction -> placed.
	func V(v: Vector3) -> Vector3:
		var d := Vector2(v.x, v.z)
		var r := T(wall) * (d.dot(T(home)) * m) + Nn(wall) * d.dot(Nn(home))
		return Vector3(r.x, v.y, r.y)

	func Sz(w: float, d: float) -> Vector2:
		return Vector2(d, w) if swap else Vector2(w, d)

	func _foot(r: Rect2) -> void:
		rect = r if not _has else rect.merge(r)
		_has = true
		for c in [r.position, r.end, Vector2(r.position.x, r.end.y), Vector2(r.end.x, r.position.y)]:
			var d: Vector2 = c - O(wall)
			var a := d.dot(T(wall))
			var b := d.dot(Nn(wall))
			ext_a = Vector2(minf(ext_a.x, a), maxf(ext_a.y, a))
			ext_b = Vector2(minf(ext_b.x, b), maxf(ext_b.y, b))

	func _box(f: String, x: float, z: float, w: float, d: float, top: float, col: Color, y0: float) -> void:
		var p := P(x, z)
		var sz := Sz(w, d)
		recs.append({"f": f, "x": p.x, "z": p.y, "w": sz.x, "d": sz.y, "top": top, "y0": y0, "col": col})
		_foot(Rect2(p.x - sz.x * 0.5, p.y - sz.y * 0.5, sz.x, sz.y))

	# ---- building blocks (native coordinates, y local to the floor; the same as game.gd's builders)
	func blk(x: float, z: float, w: float, d: float, top: float, col: Color, y0 := 0.0) -> void:
		_box("blk", x, z, w, d, top, col, y0)

	func plat(x: float, z: float, w: float, d: float, top: float, col: Color) -> void:
		_box("plat", x, z, w, d, top, col, top - 0.25)

	func hang(x: float, z: float, w: float, d: float, top: float, col: Color) -> void:
		_box("hang", x, z, w, d, top, col, top - 0.25)

	## A stack of toy blocks (s wide) up to top.
	func tower(x: float, z: float, sz: float, top: float) -> void:
		var p := P(x, z)
		recs.append({"f": "tower", "x": p.x, "z": p.y, "s": sz, "top": top, "i": _tw})
		_tw += 1
		_foot(Rect2(p.x - sz * 0.5, p.y - sz * 0.5, sz, sz))

	func wshelf(wn: String, u: float, w: float, d: float, top: float, col: Color) -> void:
		var r := on_wall(wn, u, d * 0.5)
		var c: Vector3 = r[0]
		var ax := wn == "n" or wn == "s"
		var p := P(c.x, c.z)
		var n := V(r[1])
		recs.append({"f": "wshelf", "c": Vector3(p.x, 0, p.y), "n": n, "w": w, "d": d, "top": top, "col": col})
		var sz := Sz(w if ax else d, d if ax else w)
		_foot(Rect2(p.x - sz.x * 0.5, p.y - sz.y * 0.5, sz.x, sz.y))

	func deco(size: Vector3, c: Vector3, col: Color) -> void:
		_sized("deco", size, c, col)

	func solid(size: Vector3, c: Vector3, col: Color) -> void:
		_sized("solid", size, c, col)

	func _sized(f: String, size: Vector3, c: Vector3, col: Color) -> void:
		var p := P(c.x, c.z)
		var sz := Sz(size.x, size.z)
		recs.append({"f": f, "size": Vector3(sz.x, size.y, sz.y), "c": Vector3(p.x, c.y, p.y), "col": col})
		_foot(Rect2(p.x - sz.x * 0.5, p.y - sz.y * 0.5, sz.x, sz.y))

	## A cylinder (looks only). rot (90, 0, 0) = lying along z (natively); turned with the piece.
	func cyl(r: float, h: float, c: Vector3, col: Color, rot := Vector3.ZERO) -> void:
		var p := P(c.x, c.z)
		var rr := rot
		if swap and rot == Vector3(90, 0, 0):
			rr = Vector3(0, 0, 90)
		recs.append({"f": "cyl", "r": r, "h": h, "c": Vector3(p.x, c.y, p.y), "col": col, "rot": rr})

	func ladder(at: Vector3, n: Vector3, y0: float, col: Color, y1 := FH + 0.3) -> void:
		var p := P(at.x, at.z)
		var nn := V(n)
		recs.append({"f": "ladder", "at": Vector3(p.x, 0, p.y), "n": nn, "y0": y0, "y1": y1, "col": col})
		_foot(ladder_box(Vector3(p.x, 0, p.y), nn))

	func rope(x: float, z: float, y0: float, y1 := FH + 0.3, pipe := false) -> void:
		var p := P(x, z)
		recs.append({"f": "rope", "x": p.x, "z": p.y, "y0": y0, "y1": y1, "pipe": pipe})
		_foot(Rect2(p.x - 0.15, p.y - 0.15, 0.3, 0.3))

	func holds(at: Vector3, n: Vector3, w: float, y0: float, col: Color, y1 := FH + 0.3) -> void:
		var p := P(at.x, at.z)
		var nn := V(n)
		recs.append({"f": "holds", "at": Vector3(p.x, 0, p.y), "n": nn, "w": w, "y0": y0, "y1": y1, "col": col})
		_foot(holds_box(Vector3(p.x, 0, p.y), nn, w))

	## The piece's hatch (in the ceiling).
	func hatch(x: float, z: float, w: float, d: float) -> void:
		nh = [x, z, w, d]
		var p := P(x, z)
		var sz := Sz(w, d)
		holes.append([p.x, p.y, sz.x, sz.y])
		_foot(Rect2(p.x - sz.x * 0.5, p.y - sz.y * 0.5, sz.x, sz.y))

	# ---- native wall helpers (game.gd _on_wall / _wall_at)
	static func on_wall(wn: String, u: float, off: float) -> Array:
		match wn:
			"n":
				return [Vector3(u, 0, -HZ + off), Vector3(0, 0, 1)]
			"s":
				return [Vector3(u, 0, HZ - off), Vector3(0, 0, -1)]
			"w":
				return [Vector3(-HX + off, 0, u), Vector3(1, 0, 0)]
		return [Vector3(HX - off, 0, u), Vector3(-1, 0, 0)]

	func wall_at(wn: String) -> Array:
		match wn:
			"w":
				return [Vector3(-HX + 0.05, 0, float(nh[1])), Vector3(1, 0, 0)]
			"e":
				return [Vector3(HX - 0.05, 0, float(nh[1])), Vector3(-1, 0, 0)]
			"s":
				return [Vector3(float(nh[0]), 0, HZ - 0.05), Vector3(0, 0, -1)]
		return [Vector3(float(nh[0]), 0, -HZ + 0.05), Vector3(0, 0, 1)]

	# ---- exits (game.gd _x_ladder / _x_rope / _x_holds)
	func x_ladder(wn: String, y0: float, y: float, col: Color) -> Dictionary:
		var wa := wall_at(wn)
		ladder(wa[0], wa[1], y0, col)
		return clmb(wa[0].x, y, wa[0].z, wa[1], y0, FH + 0.3, Vector3(float(nh[0]), FH, float(nh[1])) + (wa[1] as Vector3) * 0.9)

	func x_rope(y0: float, y: float, pipe := false) -> Dictionary:
		rope(nh[0], nh[1], y0, FH + 0.3, pipe)
		return clmb(nh[0], y, nh[1], Vector3.ZERO, y0, FH + 0.3, Vector3(float(nh[0]), FH, float(nh[1])))

	func x_holds(wn: String, w: float, off: float, y0: float, y: float, from: Vector2, col: Color) -> Dictionary:
		var wa := wall_at(wn)
		var n: Vector3 = wa[1]
		var t := n.cross(Vector3.UP)
		holds(wa[0] + t * off, n, w, y0, col)
		var wallp: Vector3 = wa[0] + t * ((Vector3(from.x, 0, from.y) - wa[0]).dot(t))
		return clmb(wallp.x, y, wallp.z, n, y0, FH + 0.3, Vector3(float(nh[0]), FH, float(nh[1])) + n * 0.5)

	# ---- bot waypoints (game.gd _go / _jp / _clmb / _up; y local)
	func go(x: float, y: float, z: float) -> Dictionary:
		return {"a": "go", "p": P3(Vector3(x, y, z))}

	func jp(x: float, y: float, z: float) -> Dictionary:
		return {"a": "jump", "p": P3(Vector3(x, y, z))}

	func clmb(x: float, y: float, z: float, n: Vector3, y0: float, top: float, c = null) -> Dictionary:
		var cc: Vector3 = c if c != null else Vector3(x, top, z)
		return {"a": "climb", "p": P3(Vector3(x, y, z)), "n": V(n), "c": P3(cc), "t": top, "b": y0}

	func up(x: float, z: float) -> Dictionary:
		return {"a": "up", "p": P3(Vector3(x, FH, z))}

	func route(wps: Array) -> void:
		routes.append(wps)

	func decoy(what: String, top: Vector3) -> void:
		decoys.append({"what": what, "p": P3(top)})


# ------------------------------------------------------------------ the piece library

## A piece: fn (builds it into a Ctx, in the classic room's coordinates), home (the wall it stands against
## there), walls (where it may go), kind (route / decoy / prop), exit (route: ladder / rope / holds / rim),
## tier (0 easy .. 2 hard), slide (m it may move out from the wall), corner (-1 / +1: its low / high end must
## touch the side wall), stretch (gaps may grow on higher floors).
func _pc(id: String, fn: Callable, home: String, kind: String, extra := {}) -> Dictionary:
	var d := {"id": id, "fn": fn, "home": home, "kind": kind, "walls": ["n", "s", "e", "w"], "exit": "", "tier": 1,
		"slide": 0.0, "corner": 0, "stretch": false}
	d.merge(extra, true)
	return d


func _make_lib() -> void:
	lib = [
		{"routes": [
			_pc("garage.rack", _r_garage_rack, "n", "route", {"exit": "ladder", "tier": 0}),
			_pc("garage.car", _r_garage_car, "n", "route", {"exit": "rope", "tier": 1, "walls": ["n", "s"], "slide": 1.0}),
			_pc("garage.pipe", _r_garage_pipe, "s", "route", {"exit": "rim", "tier": 1}),
			_pc("garage.loft", _r_garage_loft, "n", "route", {"exit": "holds", "tier": 1}),
		], "decoys": [
			_pc("garage.paint", _d_garage_paint, "w", "decoy"),
			_pc("garage.hook", _d_garage_hook, "s", "decoy", {"slide": 2.0}),
			_pc("garage.pegboard", _d_garage_peg, "n", "decoy"),
			_pc("garage.heater", _d_garage_heater, "s", "decoy"),
		], "props": []},
		{"routes": [
			_pc("kitchen.cabinets", _r_kitchen_cab, "n", "route", {"exit": "rim", "tier": 1, "stretch": true}),
			_pc("kitchen.hutch", _r_kitchen_hutch, "w", "route", {"exit": "holds", "tier": 0}),
			_pc("kitchen.potrack", _r_kitchen_pots, "s", "route", {"exit": "rope", "tier": 1, "slide": 1.0}),
			_pc("kitchen.fridge", _r_kitchen_fridge, "n", "route", {"exit": "ladder", "tier": 2}),
		], "decoys": [
			_pc("kitchen.tall", _d_kitchen_tall, "e", "decoy"),
			_pc("kitchen.hood", _d_kitchen_hood, "n", "decoy"),
			_pc("kitchen.pendants", _d_kitchen_pendants, "s", "decoy", {"slide": 2.0}),
			_pc("kitchen.shelves", _d_kitchen_shelves, "n", "decoy"),
		], "props": [_pc("kitchen.bigfridge", _p_kitchen_fridge, "n", "prop")]},
		{"routes": [
			_pc("kids.bunk", _r_kids_bunk, "e", "route", {"exit": "ladder", "tier": 0}),
			_pc("kids.blocks", _r_kids_blocks, "s", "route", {"exit": "rim", "tier": 2, "stretch": true, "walls": ["n", "s"]}),
			_pc("kids.frame", _r_kids_frame, "n", "route", {"exit": "rope", "tier": 1}),
			_pc("kids.climbwall", _r_kids_wall, "w", "route", {"exit": "holds", "tier": 0}),
		], "decoys": [
			_pc("kids.swing", _d_kids_swing, "n", "decoy", {"slide": 2.0}),
			_pc("kids.bookshelf", _d_kids_bookshelf, "w", "decoy"),
			_pc("kids.kite", _d_kids_kite, "s", "decoy"),
			_pc("kids.tower", _d_kids_tower, "n", "decoy"),
		], "props": []},
		{"routes": [
			_pc("laundry.shelves", _r_laundry_shelves, "n", "route", {"exit": "rim", "tier": 1, "stretch": true}),
			_pc("laundry.loft", _r_laundry_loft, "s", "route", {"exit": "ladder", "tier": 0}),
			_pc("laundry.boiler", _r_laundry_boiler, "s", "route", {"exit": "rope", "tier": 0, "slide": 1.5}),
			_pc("laundry.tiles", _r_laundry_tiles, "e", "route", {"exit": "holds", "tier": 1}),
		], "decoys": [
			_pc("laundry.sheet", _d_laundry_sheet, "w", "decoy", {"slide": 1.5}),
			_pc("laundry.corner", _d_laundry_corner, "e", "decoy"),
			_pc("laundry.detergent", _d_laundry_det, "w", "decoy"),
			_pc("laundry.airing", _d_laundry_airing, "n", "decoy"),
		], "props": []},
		{"routes": [
			_pc("living.bookcase", _r_living_holds, "n", "route", {"exit": "holds", "tier": 0}),
			_pc("living.chandelier", _r_living_chandelier, "w", "route", {"exit": "rim", "tier": 2, "slide": 1.0}),
			_pc("living.chimney", _r_living_chimney, "e", "route", {"exit": "ladder", "tier": 1}),
			_pc("living.bellpull", _r_living_bell, "s", "route", {"exit": "rope", "tier": 1}),
		], "decoys": [
			_pc("living.curtains", _d_living_curtains, "s", "decoy"),
			_pc("living.tallcase", _d_living_bookcase, "w", "decoy"),
			_pc("living.picture", _d_living_picture, "s", "decoy"),
			_pc("living.display", _d_living_display, "n", "decoy"),
		], "props": []},
		{"routes": [
			_pc("library.gallery", _r_library_gallery, "w", "route", {"exit": "ladder", "tier": 1}),
			_pc("library.stacks", _r_library_stacks, "n", "route", {"exit": "rim", "tier": 2, "walls": ["n", "s"], "slide": 1.5, "stretch": true}),
			_pc("library.balcony", _r_library_balcony, "s", "route", {"exit": "holds", "tier": 1}),
			_pc("library.lamp", _r_library_lamp, "e", "route", {"exit": "rope", "tier": 2}),
		], "decoys": [
			_pc("library.gallery2", _d_library_gallery2, "e", "decoy"),
			_pc("library.loft", _d_library_loft, "n", "decoy"),
			_pc("library.bell", _d_library_bell, "s", "decoy", {"slide": 2.0}),
			_pc("library.steps", _d_library_steps, "n", "decoy"),
		], "props": [_pc("library.globe", _p_library_globe, "s", "prop", {"slide": 1.5})]},
		{"routes": [
			_pc("attic.beam", _r_attic_beam, "n", "route", {"exit": "rope", "tier": 1}),
			_pc("attic.shelf", _r_attic_shelf, "s", "route", {"exit": "rim", "tier": 2}),
			_pc("attic.chimney", _r_attic_chimney, "e", "route", {"exit": "ladder", "tier": 1, "corner": -1}),
			_pc("attic.gable", _r_attic_gable, "w", "route", {"exit": "holds", "tier": 1}),
		], "decoys": [
			_pc("attic.ridge", _d_attic_ridge, "n", "decoy", {"slide": 2.0}),
			_pc("attic.storage", _d_attic_storage, "s", "decoy"),
			_pc("attic.rafter", _d_attic_rafter, "w", "decoy"),
			_pc("attic.dormer", _d_attic_dormer, "n", "decoy"),
		], "props": []},
	]


# ---- GARAGE
const G_METAL := Color(0.45, 0.48, 0.52)
const G_RED := Color(0.78, 0.16, 0.14)

## Workbench -> tool cabinet -> pallet rack -> a ladder up the wall into the hatch (classic route A).
func _r_garage_rack(c: Ctx) -> void:
	c.blk(-6.0, -6.9, 3.0, 1.2, 1.0, WOOD)
	c.deco(Vector3(3.0, 1.6, 0.05), Vector3(-6.0, 2.2, -Ctx.HZ + 0.06), Color(0.75, 0.62, 0.42))
	c.blk(-8.2, -6.95, 1.2, 1.1, 2.6, G_RED)
	c.plat(-10.8, -6.0, 3.0, 3.0, 4.4, G_METAL)
	c.solid(Vector3(1.0, 0.9, 1.0), Vector3(-11.4, 4.85, -5.2), Color(0.75, 0.6, 0.4))
	c.hatch(-10.6, -6.8, 1.6, 1.4)
	var x := c.x_ladder("n", 4.4, 4.4, G_METAL)
	c.route([c.go(-6.0, 1.0, -6.6), c.go(-8.2, 2.6, -6.8), c.go(-10.0, 4.4, -6.3), x])


## The car -> two hanging storage lofts -> the rope in the hatch (classic route B).
func _r_garage_car(c: Ctx) -> void:
	c.blk(-5.8, -2.0, 4.4, 2.0, 1.1, G_RED, 0.3)
	c.blk(-5.8, -2.0, 2.2, 1.8, 1.7, Color(0.7, 0.82, 0.92), 1.1)
	for wx in [-7.2, -4.4]:
		for wz in [-2.9, -1.1]:
			c.cyl(0.34, 0.26, Vector3(wx, 0.34, wz), Color(0.1, 0.1, 0.1), Vector3(90, 0, 0))
	c.hang(-2.6, -2.0, 3.0, 2.0, 3.4, WOOD)
	c.hang(0.95, -2.0, 2.9, 2.0, 5.0, WOOD)
	c.hatch(3.4, -2.0, 1.6, 1.6)
	var x := c.x_rope(5.4, 5.0)
	c.route([c.go(-4.4, 1.1, -2.0), c.go(-5.6, 1.7, -2.0), c.go(-3.3, 3.4, -2.0), c.jp(1.2, 5.0, -2.0), x])


## Tyres -> steel shelving -> the drain pipe -> a hung shelf under the hatch (classic route C; the shelf
## hangs on chains now, so it stands anywhere).
func _r_garage_pipe(c: Ctx) -> void:
	c.blk(6.0, 6.2, 1.0, 1.0, 1.0, Color(0.12, 0.12, 0.13))
	c.blk(7.8, 6.6, 1.6, 1.0, 2.6, G_METAL)
	c.blk(9.9, 6.6, 1.6, 1.0, 4.4, G_METAL)
	c.rope(11.3, 5.5, 4.2, Ctx.TOPP + 0.3, true)
	c.hang(11.3, 4.1, 2.4, 1.8, Ctx.TOPP, G_METAL)
	c.hatch(10.9, 4.0, 1.4, 1.6)
	c.route([c.go(6.0, 1.0, 6.2), c.go(7.8, 2.6, 6.6), c.go(9.9, 4.4, 6.6),
		c.clmb(11.3, 4.4, 5.5, Vector3.ZERO, 4.2, Ctx.TOPP + 0.3), c.go(10.9, Ctx.TOPP, 4.0), c.up(10.9, 2.4)])


## (new) Workbench -> steel cabinet -> a wall storage loft -> pegboard holds sideways into the hatch.
func _r_garage_loft(c: Ctx) -> void:
	c.blk(4.5, -6.9, 2.4, 1.2, 1.0, WOOD)
	c.deco(Vector3(2.4, 1.2, 0.05), Vector3(4.5, 2.0, -Ctx.HZ + 0.06), Color(0.75, 0.62, 0.42))
	c.blk(2.6, -7.0, 1.2, 1.0, 2.6, G_METAL)
	c.wshelf("n", 0.6, 2.0, 1.2, 4.2, WOOD)
	c.hatch(-2.0, -6.8, 1.6, 1.4)
	var x := c.x_holds("n", 3.0, -0.8, 3.9, 4.2, Vector2(-0.2, -7.0), Color(0.7, 0.58, 0.4))
	c.route([c.go(4.5, 1.0, -6.9), c.go(2.6, 2.6, -7.0), c.go(1.0, 4.2, -6.9), x])


func _d_garage_paint(c: Ctx) -> void:
	c.ladder(Vector3(-Ctx.HX + 0.05, 0, 1.6), Vector3(1, 0, 0), 0.0, Color(0.7, 0.7, 0.72), 4.3)
	c.wshelf("w", 3.0, 1.6, 0.9, 4.0, WOOD)
	c.deco(Vector3(0.5, 0.4, 1.0), Vector3(-12.1, 4.2, 3.0), Color(0.3, 0.5, 0.8))
	c.decoy("paint shelf", Vector3(-12.0, 4.0, 3.0))


func _d_garage_hook(c: Ctx) -> void:
	c.rope(-1.0, 5.0, 1.6, 5.0)
	c.decoy("hook rope", Vector3(-1.0, 5.0, 5.0))


func _d_garage_peg(c: Ctx) -> void:
	c.holds(Vector3(8.0, 0, -Ctx.HZ + 0.05), Vector3(0, 0, 1), 3.0, 0.4, Color(0.7, 0.58, 0.4), 4.3)
	c.wshelf("n", 8.0, 3.0, 0.8, 4.0, WOOD)
	c.decoy("pegboard ledge", Vector3(8.0, 4.0, -7.1))


func _d_garage_heater(c: Ctx) -> void:
	c.blk(-11.6, 6.6, 1.1, 1.1, 2.2, WHITE)
	c.rope(-11.6, 6.6, 2.2, 6.4, true)
	c.decoy("flue pipe", Vector3(-11.6, 6.4, 6.6))


# ---- KITCHEN
const K_CAB := Color(0.95, 0.95, 0.92)
const K_TILE := Color(0.5, 0.75, 0.92)
const K_TOP := Color(0.35, 0.35, 0.38)

## Counter -> pantry -> upper cabinets (a gap) -> the top shelf under the hatch (classic A).
func _r_kitchen_cab(c: Ctx) -> void:
	c.blk(-7.9, -7.0, 1.8, 1.0, 1.0, K_CAB)
	c.deco(Vector3(1.8, 0.05, 1.0), Vector3(-7.9, 1.02, -7.0), K_TOP)
	c.blk(-6.4, -7.0, 1.2, 1.0, 2.6, K_CAB)
	c.blk(-5.1, -7.15, 1.4, 0.7, 4.2, K_CAB, 3.6)
	c.blk(-2.6, -7.15, 1.6, 0.7, 5.6, K_CAB, 5.0)
	c.blk(-0.2, -6.9, 2.0, 1.2, Ctx.TOPP, K_CAB, Ctx.TOPP - 0.3)
	c.hatch(-0.2, -6.8, 1.6, 1.4)
	c.route([c.go(-7.9, 1.0, -7.0), c.go(-6.4, 2.6, -7.0), c.go(-5.1, 4.2, -7.15), c.jp(-2.6, 5.6, -7.15),
		c.go(-0.2, Ctx.TOPP, -6.9), c.up(-0.2, -5.2)])


## Bench -> china hutch -> tile climbing wall sideways into the hatch (classic B).
func _r_kitchen_hutch(c: Ctx) -> void:
	c.blk(-10.2, 4.4, 1.4, 0.8, 1.0, WOOD)
	c.blk(-11.8, 4.4, 1.4, 1.6, 2.4, DARK_WOOD)
	c.hatch(-11.9, 1.5, 1.2, 1.6)
	var x := c.x_holds("w", 4.0, 1.2, 3.4, 2.4, Vector2(-11.8, 4.4), K_TILE)
	c.route([c.go(-10.2, 1.0, 4.4), c.go(-11.6, 2.4, 4.4), x])


## The island -> baker's rack -> the hanging pot rack -> the chain in the hatch (classic C).
func _r_kitchen_pots(c: Ctx) -> void:
	c.blk(2.5, 5.0, 4.0, 2.0, 1.0, K_CAB)
	c.deco(Vector3(4.1, 0.06, 2.1), Vector3(2.5, 1.03, 5.0), K_TOP)
	c.blk(5.4, 6.2, 1.2, 1.2, 2.6, Color(0.2, 0.2, 0.22))
	c.hang(7.4, 5.8, 2.0, 1.6, 4.2, Color(0.55, 0.35, 0.2))
	for i in 3:
		c.cyl(0.18, 0.2, Vector3(6.8 + i * 0.6, 3.8, 5.8), Color(0.75, 0.45, 0.25))
	c.hatch(6.0, 3.5, 1.6, 1.6)
	var x := c.x_rope(5.0, 4.2)
	c.route([c.go(3.8, 1.0, 5.0), c.go(5.4, 2.6, 6.2), c.go(7.2, 4.2, 5.8), x])


## (new) Counter -> the fridge -> the pantry tower -> an upper cabinet (a gap) -> a jump to the ladder.
func _r_kitchen_fridge(c: Ctx) -> void:
	c.blk(4.0, -7.0, 2.0, 1.0, 1.0, K_CAB)
	c.deco(Vector3(2.0, 0.05, 1.0), Vector3(4.0, 1.02, -7.0), K_TOP)
	c.blk(6.0, -6.95, 1.4, 1.1, 2.4, WHITE)                                           # fridge
	c.deco(Vector3(0.06, 0.9, 0.06), Vector3(5.5, 1.4, -6.37), Color(0.6, 0.6, 0.62))   # its handle
	c.blk(7.6, -7.0, 1.0, 1.0, 4.0, K_CAB)                                            # pantry tower
	c.blk(9.6, -7.15, 1.4, 0.7, 5.4, K_CAB, 4.8)                                      # upper cabinet
	c.hatch(11.6, -6.8, 1.4, 1.4)
	var x := c.x_ladder("n", 5.6, 5.4, Color(0.8, 0.8, 0.82))
	c.route([c.go(4.0, 1.0, -7.0), c.go(6.0, 2.4, -6.95), c.go(7.6, 4.0, -7.0), c.jp(9.6, 5.4, -7.15), x])


func _d_kitchen_tall(c: Ctx) -> void:
	c.blk(12.0, -3.5, 1.0, 3.0, 3.5, K_CAB)
	c.ladder(Vector3(11.5, 0, -3.5), Vector3(-1, 0, 0), 0.0, Color(0.8, 0.8, 0.82), 3.8)
	c.decoy("cabinet top", Vector3(12.0, 3.5, -3.5))


func _d_kitchen_hood(c: Ctx) -> void:
	c.blk(9.0, -6.9, 1.4, 1.2, 1.0, Color(0.2, 0.2, 0.22))
	c.blk(9.0, -7.1, 1.6, 0.8, 2.8, Color(0.75, 0.75, 0.78), 2.2)
	c.rope(9.0, -7.2, 2.8, 7.5, true)
	c.decoy("hood duct", Vector3(9.0, 7.5, -7.2))


func _d_kitchen_pendants(c: Ctx) -> void:
	c.hang(-1.2, 2.5, 0.9, 0.9, 2.9, Color(0.95, 0.85, 0.5))
	c.hang(-3.5, 2.0, 0.9, 0.9, 4.4, Color(0.95, 0.85, 0.5))
	c.decoy("pendant lamp", Vector3(-3.5, 4.4, 2.0))


## (new) Open shelving: a step ladder up to the top shelf (spices and nothing else).
func _d_kitchen_shelves(c: Ctx) -> void:
	c.blk(0.0, -7.0, 2.0, 1.0, 1.0, K_CAB)
	c.deco(Vector3(2.0, 0.05, 1.0), Vector3(0.0, 1.02, -7.0), K_TOP)
	c.wshelf("n", 0.0, 2.0, 0.6, 2.6, WOOD)
	c.wshelf("n", 0.0, 2.0, 0.6, 4.1, WOOD)
	c.ladder(Vector3(1.4, 0, -7.45), Vector3(0, 0, 1), 0.0, Color(0.8, 0.8, 0.82), 4.4)
	c.decoy("spice shelf", Vector3(0.0, 4.1, -7.2))


func _p_kitchen_fridge(c: Ctx) -> void:
	c.solid(Vector3(1.6, 3.4, 1.4), Vector3(-8.5, 1.7, -6.8), WHITE)   # the big fridge (nothing on it)


# ---- KIDS' ROOM
const TOY := [Color(0.95, 0.35, 0.3), Color(0.3, 0.7, 0.95), Color(0.98, 0.85, 0.25), Color(0.4, 0.85, 0.4), Color(0.75, 0.45, 0.9)]

## Toy chest -> bunk -> top bunk -> the ladder up the wall (classic A).
func _r_kids_bunk(c: Ctx) -> void:
	c.blk(9.1, -0.3, 1.0, 1.0, 0.8, TOY[1])
	c.plat(11.15, -0.6, 2.7, 2.0, 2.2, Color(0.95, 0.6, 0.5))
	c.plat(11.4, -3.7, 2.2, 2.6, 4.0, Color(0.5, 0.75, 0.95))
	c.deco(Vector3(2.0, 0.25, 2.4), Vector3(11.4, 4.12, -3.7), Color(0.95, 0.95, 0.85))
	c.hatch(11.9, -3.6, 1.2, 1.6)
	var x := c.x_ladder("e", 4.0, 4.0, WOOD)
	c.route([c.go(9.1, 0.8, -0.3), c.go(11.0, 2.2, -0.6), c.go(11.2, 4.0, -2.8), x])


## Giant toy blocks climbing round to the one under the hatch (classic B; the last two are jumps).
func _r_kids_blocks(c: Ctx) -> void:
	var blocks := [[-1.5, 5.8, 1.0], [-3.0, 6.4, 2.4], [-4.6, 6.6, 3.8], [-6.6, 6.2, 5.2], [-6.0, 4.0, Ctx.TOPP]]
	for b in blocks:
		c.tower(b[0], b[1], 1.2, b[2])
	c.hatch(-6.0, 4.0, 1.6, 1.6)
	c.route([c.go(-1.5, 1.0, 5.8), c.go(-3.0, 2.4, 6.4), c.go(-4.6, 3.8, 6.6), c.jp(-6.6, 5.2, 6.4),
		c.jp(-6.0, Ctx.TOPP, 4.2), c.up(-6.0, 2.3)])


## Dresser -> wardrobe -> the climbing frame -> the rope in the hatch (classic C).
func _r_kids_frame(c: Ctx) -> void:
	c.blk(5.5, -7.1, 1.8, 0.8, 1.2, Color(0.95, 0.95, 0.9))
	c.blk(3.5, -7.0, 1.8, 1.0, 2.8, Color(0.6, 0.8, 0.6))
	c.plat(2.5, -5.6, 1.8, 1.2, 4.4, TOY[0])
	c.hatch(2.5, -4.0, 1.4, 1.4)
	var x := c.x_rope(5.2, 4.4)
	c.route([c.go(5.5, 1.2, -7.1), c.go(3.5, 2.8, -7.0), c.go(2.5, 4.4, -5.6), x])


## (new) Beanbag -> desk -> toy shelf -> the kids' climbing wall sideways into the hatch.
func _r_kids_wall(c: Ctx) -> void:
	c.blk(-9.8, -4.0, 1.0, 1.0, 0.6, Color(0.95, 0.6, 0.25))                           # beanbag
	c.blk(-11.7, -4.0, 1.6, 1.4, 1.2, Color(0.95, 0.95, 0.9))                          # desk
	c.blk(-12.0, -6.0, 1.0, 1.4, 2.8, TOY[2])                                          # toy shelf
	c.hatch(-11.9, -3.0, 1.2, 1.4)
	var x := c.x_holds("w", 4.0, -1.5, 3.4, 2.8, Vector2(-12.0, -5.8), Color(0.6, 0.85, 0.95))
	c.route([c.go(-9.8, 0.6, -4.0), c.go(-11.7, 1.2, -4.0), c.go(-12.0, 2.8, -5.8), x])


func _d_kids_swing(c: Ctx) -> void:
	c.rope(-8.0, -2.0, 1.0, 6.0)
	c.deco(Vector3(0.9, 0.08, 0.35), Vector3(-8.0, 1.0, -2.0), TOY[0])
	c.decoy("swing rope", Vector3(-8.0, 6.0, -2.0))


func _d_kids_bookshelf(c: Ctx) -> void:
	c.blk(-12.0, -4.5, 1.0, 3.0, 4.6, Color(0.95, 0.85, 0.5))
	c.ladder(Vector3(-11.5, 0, -4.5), Vector3(1, 0, 0), 0.0, WOOD, 4.9)
	c.decoy("bookshelf top", Vector3(-12.0, 4.6, -4.5))


func _d_kids_kite(c: Ctx) -> void:
	c.holds(Vector3(7.5, 0, Ctx.HZ - 0.05), Vector3(0, 0, -1), 3.0, 0.4, Color(0.6, 0.85, 0.95), 4.8)
	c.wshelf("s", 7.5, 3.0, 0.8, 4.5, WOOD)
	c.decoy("kite shelf", Vector3(7.5, 4.5, 7.1))


## (new) A toy-block tower with a little ladder up its front.
func _d_kids_tower(c: Ctx) -> void:
	c.tower(-1.0, -6.8, 1.2, 4.8)
	c.ladder(Vector3(-1.0, 0, -6.2), Vector3(0, 0, 1), 0.0, WOOD, 5.1)
	c.decoy("block tower", Vector3(-1.0, 4.8, -6.8))


# ---- LAUNDRY
const L_APPL := Color(0.95, 0.96, 0.97)

## Washer -> washer + dryer -> wall shelves (a gap) -> the top shelf under the hatch (classic A).
func _r_laundry_shelves(c: Ctx) -> void:
	c.blk(-2.3, -7.05, 1.0, 0.9, 1.0, L_APPL)
	c.blk(-3.5, -7.05, 1.0, 0.9, 2.6, L_APPL)
	c.deco(Vector3(0.6, 0.6, 0.05), Vector3(-3.5, 1.9, -6.58), Color(0.3, 0.35, 0.4))
	c.wshelf("n", -5.3, 1.8, 0.8, 4.2, WOOD)
	c.wshelf("n", -7.3, 0.8, 0.8, 5.6, WOOD)
	c.blk(-9.0, -6.9, 1.8, 1.2, Ctx.TOPP, WOOD, Ctx.TOPP - 0.25)
	c.hatch(-9.0, -6.8, 1.6, 1.4)
	c.route([c.go(-2.3, 1.0, -7.0), c.go(-3.5, 2.6, -7.0), c.go(-5.3, 4.2, -7.1), c.jp(-7.3, 5.6, -7.1),
		c.go(-9.0, Ctx.TOPP, -6.8), c.up(-9.0, -5.2)])


## Sink -> tall cabinet -> the drying loft -> its ladder up into the hatch (classic B).
func _r_laundry_loft(c: Ctx) -> void:
	c.blk(8.2, 7.05, 1.6, 0.9, 1.0, L_APPL)
	c.blk(6.6, 7.0, 1.2, 1.0, 2.6, Color(0.7, 0.85, 0.85))
	c.plat(4.0, 6.65, 2.4, 1.7, 4.2, WOOD)
	c.deco(Vector3(2.6, 0.03, 0.03), Vector3(3.9, 3.58, 5.9), WHITE)   # the washing line
	var wc := [Color(0.95, 0.5, 0.5), Color(0.5, 0.7, 0.95), WHITE, Color(0.95, 0.85, 0.4)]
	for i in 4:
		c.deco(Vector3(0.5, 0.7, 0.04), Vector3(3.0 + i * 0.6, 3.2, 5.9), wc[i])
	c.hatch(4.0, 6.8, 1.6, 1.4)
	var x := c.x_ladder("s", 4.2, 4.2, Color(0.7, 0.7, 0.72))
	c.route([c.go(8.2, 1.0, 7.0), c.go(6.6, 2.6, 7.0), c.go(4.9, 4.2, 6.4), x])


## Laundry baskets -> the boiler -> the drain pipe through the hatch (classic C).
func _r_laundry_boiler(c: Ctx) -> void:
	c.blk(6.0, 4.4, 1.0, 1.0, 1.0, Color(0.85, 0.85, 0.9))
	c.blk(7.5, 2.7, 1.4, 1.4, 2.4, Color(0.75, 0.3, 0.2))
	c.hatch(9.0, 1.0, 1.4, 1.4)
	var x := c.x_rope(4.2, 2.4, true)
	c.route([c.go(6.0, 1.0, 4.4), c.go(7.5, 2.4, 2.7), x])


## (new) Folding table -> stacked dryers -> a shelf -> tiled holds sideways into the hatch.
func _r_laundry_tiles(c: Ctx) -> void:
	c.blk(10.8, 3.0, 1.2, 2.4, 1.0, WHITE)                                             # folding table
	c.blk(11.9, 0.8, 1.2, 1.0, 2.6, L_APPL)                                            # stacked dryers
	c.deco(Vector3(0.05, 0.6, 0.6), Vector3(11.28, 1.9, 0.8), Color(0.3, 0.35, 0.4))
	c.wshelf("e", -1.4, 1.6, 0.8, 4.2, WOOD)
	c.hatch(11.9, -4.0, 1.2, 1.6)
	var x := c.x_holds("e", 3.6, -1.0, 4.0, 4.2, Vector2(12.1, -1.6), Color(0.6, 0.85, 0.9))
	c.route([c.go(10.8, 1.0, 3.0), c.go(11.9, 2.6, 0.8), c.go(12.1, 4.2, -1.4), x])


func _d_laundry_sheet(c: Ctx) -> void:
	c.rope(-10.0, 0.0, 1.6, 6.5)
	c.deco(Vector3(1.2, 2.0, 0.05), Vector3(-10.0, 4.0, 0.15), Color(0.95, 0.95, 1.0))
	c.decoy("bed-sheet rope", Vector3(-10.0, 6.5, 0.0))


func _d_laundry_corner(c: Ctx) -> void:
	c.blk(12.1, -6.75, 0.8, 1.5, 4.6, Color(0.7, 0.85, 0.85))
	c.ladder(Vector3(11.7, 0, -6.75), Vector3(-1, 0, 0), 0.0, Color(0.7, 0.7, 0.72), 4.9)
	c.decoy("corner shelving", Vector3(12.1, 4.6, -6.75))


func _d_laundry_det(c: Ctx) -> void:
	c.holds(Vector3(-Ctx.HX + 0.05, 0, 1.0), Vector3(1, 0, 0), 2.0, 0.3, Color(0.6, 0.85, 0.9), 5.3)
	c.wshelf("w", 1.0, 2.0, 0.8, 5.0, WOOD)
	c.decoy("detergent shelf", Vector3(-12.1, 5.0, 1.0))


## (new) The airing cupboard, a ladder up its front.
func _d_laundry_airing(c: Ctx) -> void:
	c.blk(0.0, -6.9, 1.6, 1.2, 4.4, WHITE)
	c.ladder(Vector3(0.0, 0, -6.3), Vector3(0, 0, 1), 0.0, Color(0.7, 0.7, 0.72), 4.7)
	c.decoy("airing cupboard", Vector3(0.0, 4.4, -6.9))


# ---- LIVING ROOM
## Sofa -> the low bookcase -> the bookcase wall (holds) sideways into the hatch (classic A).
func _r_living_holds(c: Ctx) -> void:
	c.blk(6.3, -6.0, 2.6, 1.0, 1.0, Color(0.35, 0.5, 0.78))
	c.blk(5.6, -7.1, 2.4, 0.8, 2.6, DARK_WOOD)
	c.hatch(3.0, -6.8, 1.4, 1.4)
	var x := c.x_holds("n", 4.2, -1.5, 3.6, 2.6, Vector2(5.6, -7.1), Color(0.4, 0.25, 0.16))
	c.route([c.go(6.3, 1.0, -6.0), c.go(5.6, 2.6, -7.0), x])


## Piano -> cabinet -> curtain rope -> the chandelier under the hatch (classic B).
func _r_living_chandelier(c: Ctx) -> void:
	c.blk(-9.0, 2.4, 2.0, 1.2, 1.4, Color(0.1, 0.1, 0.12))
	c.blk(-7.2, 2.3, 1.2, 1.4, 3.0, DARK_WOOD)
	c.rope(-5.4, 1.2, 3.4, Ctx.TOPP + 0.3)
	c.hang(-4.0, 0.5, 2.2, 2.2, Ctx.TOPP, Color(0.95, 0.8, 0.35))
	c.hatch(-4.0, 0.5, 1.6, 1.6)
	c.route([c.go(-9.0, 1.4, 2.4), c.go(-7.2, 3.0, 2.3), c.clmb(-5.4, 3.0, 1.2, Vector3.ZERO, 3.4, Ctx.TOPP + 0.3),
		c.go(-4.0, Ctx.TOPP, 0.5), c.up(-4.0, -1.2)])


## Armchair -> the mantelpiece -> the niche -> the iron ladder up the chimney into the hatch (classic C).
func _r_living_chimney(c: Ctx) -> void:
	var brick := Color(0.62, 0.32, 0.25)
	c.blk(10.4, 4.5, 1.0, 1.0, 1.0, Color(0.6, 0.55, 0.4))
	c.blk(11.85, 4.5, 1.3, 2.2, 2.4, brick)
	c.deco(Vector3(0.05, 0.9, 1.2), Vector3(11.18, 0.6, 4.5), Color(0.12, 0.08, 0.06))
	c.blk(12.0, 2.4, 1.0, 1.4, 4.0, brick)
	c.hatch(11.8, 4.5, 1.4, 1.6)
	var x := c.x_ladder("e", 5.6, 4.0, Color(0.25, 0.25, 0.27))
	c.route([c.go(10.4, 1.0, 4.5), c.go(11.8, 2.4, 4.6), c.go(12.0, 4.0, 2.6), x])


## (new) Armchair -> sideboard -> a high shelf -> the bell-pull rope through the hatch.
func _r_living_bell(c: Ctx) -> void:
	c.blk(-2.0, 6.2, 1.0, 1.0, 1.0, Color(0.6, 0.55, 0.4))                              # armchair
	c.blk(0.0, 7.0, 2.0, 1.0, 2.4, DARK_WOOD)                                          # sideboard
	c.deco(Vector3(1.4, 1.0, 0.05), Vector3(0.0, 3.6, Ctx.HZ - 0.06), Color(0.85, 0.7, 0.3))   # a painting
	c.wshelf("s", 2.4, 1.6, 0.8, 4.0, DARK_WOOD)
	c.hatch(4.4, 5.6, 1.4, 1.4)
	var x := c.x_rope(4.6, 4.0)
	c.route([c.go(-2.0, 1.0, 6.2), c.go(0.0, 2.4, 7.0), c.go(2.4, 4.0, 7.1), x])


func _d_living_curtains(c: Ctx) -> void:
	for x in [-10.0, -8.6]:
		c.rope(x, 7.1, 0.8, 6.0)
		c.deco(Vector3(1.1, 6.0, 0.08), Vector3(x, 4.0, 7.3), Color(0.75, 0.2, 0.25))
	c.decoy("curtain", Vector3(-10.0, 6.0, 7.1))


func _d_living_bookcase(c: Ctx) -> void:
	c.blk(-12.0, -1.5, 1.0, 3.0, 4.4, DARK_WOOD)
	c.ladder(Vector3(-11.5, 0, -1.5), Vector3(1, 0, 0), 0.0, WOOD, 4.7)
	c.decoy("tall bookcase", Vector3(-12.0, 4.4, -1.5))


func _d_living_picture(c: Ctx) -> void:
	c.holds(Vector3(1.5, 0, Ctx.HZ - 0.05), Vector3(0, 0, -1), 3.0, 0.4, Color(0.85, 0.75, 0.55), 4.7)
	c.wshelf("s", 1.5, 3.0, 0.8, 4.4, WOOD)
	c.decoy("picture ledge", Vector3(1.5, 4.4, 7.1))


## (new) A display cabinet with a library ladder hooked on it, a mirror over it.
func _d_living_display(c: Ctx) -> void:
	c.blk(0.0, -6.9, 1.6, 1.2, 3.6, DARK_WOOD)
	c.deco(Vector3(1.2, 1.4, 0.05), Vector3(0.0, 5.0, -Ctx.HZ + 0.06), Color(0.75, 0.85, 0.9))
	c.ladder(Vector3(0.0, 0, -6.3), Vector3(0, 0, 1), 0.0, WOOD, 3.9)
	c.decoy("display cabinet", Vector3(0.0, 3.6, -6.9))


# ---- LIBRARY
const BOOKS := [Color(0.6, 0.2, 0.2), Color(0.2, 0.35, 0.6), Color(0.25, 0.5, 0.3), Color(0.7, 0.55, 0.2)]

## Desk -> filing cabinet -> the gallery along the wall -> the library ladder into the hatch (classic A).
func _r_library_gallery(c: Ctx) -> void:
	c.blk(-8.7, -0.5, 1.8, 1.0, 0.8, WOOD)
	c.blk(-10.4, -0.8, 0.8, 0.8, 2.6, Color(0.5, 0.52, 0.55))
	c.blk(-12.05, -2.5, 0.9, 7.0, 4.4, DARK_WOOD, 4.1)
	c.hatch(-11.8, -3.0, 1.4, 1.6)
	var x := c.x_ladder("w", 4.4, 4.4, WOOD)
	c.route([c.go(-8.7, 0.8, -0.5), c.go(-10.4, 2.6, -0.8), c.go(-12.0, 4.4, -1.0), x])


## Reading chair -> book stacks, each higher, with gaps -> the last stack under the hatch (classic B).
func _r_library_stacks(c: Ctx) -> void:
	c.blk(-1.1, -1.5, 1.0, 1.0, 1.0, Color(0.5, 0.25, 0.2))
	var stacks := [[0.4, 0.8, 1.8, 2.4], [2.3, 0.6, 1.4, 3.8], [4.1, 0.6, 1.4, 5.4], [6.4, 1.2, 1.4, Ctx.TOPP]]
	for i in stacks.size():
		var st: Array = stacks[i]
		c.blk(st[0], -1.5, st[1], st[2], st[3], BOOKS[i % BOOKS.size()])
	c.hatch(6.4, -1.5, 1.4, 1.4)
	c.route([c.go(-1.1, 1.0, -1.5), c.go(0.4, 2.4, -1.5), c.jp(2.3, 3.8, -1.5), c.jp(4.1, 5.4, -1.5),
		c.jp(6.4, Ctx.TOPP, -1.5), c.up(6.4, -3.1)])


## Footstool -> a rope up to the reading balcony -> its holds sideways into the hatch (classic C).
func _r_library_balcony(c: Ctx) -> void:
	c.blk(3.4, 5.6, 0.8, 0.8, 0.6, Color(0.5, 0.25, 0.2))
	c.rope(2.4, 6.0, 1.8, 4.5)
	c.wshelf("s", 0.9, 1.8, 0.9, 4.2, DARK_WOOD)
	c.hatch(-2.0, 6.8, 1.4, 1.4)
	var x := c.x_holds("s", 4.4, 1.6, 5.2, 4.2, Vector2(1.0, 7.0), Color(0.3, 0.2, 0.12))
	c.route([c.go(3.4, 0.6, 5.6), c.clmb(2.4, 0.6, 6.0, Vector3.ZERO, 1.8, 4.5), c.go(1.0, 4.2, 7.0), x])


## (new) Armchair -> card catalogue -> bookcase -> a jump to the hanging reading lamp -> the rope.
func _r_library_lamp(c: Ctx) -> void:
	c.blk(10.0, -3.0, 1.0, 1.0, 1.0, Color(0.5, 0.25, 0.2))                            # armchair
	c.blk(11.8, -3.0, 1.4, 1.2, 2.4, WOOD)                                             # card catalogue
	c.blk(12.05, -0.5, 0.9, 2.4, 4.2, DARK_WOOD)                                       # bookcase
	c.hang(9.8, 0.8, 1.2, 1.2, 5.6, Color(0.85, 0.7, 0.3))                             # reading lamp
	c.hatch(8.0, 2.4, 1.4, 1.4)
	var x := c.x_rope(6.2, 5.6)
	c.route([c.go(10.0, 1.0, -3.0), c.go(11.8, 2.4, -3.0), c.go(12.0, 4.2, -0.5), c.jp(9.8, 5.6, 0.8), x])


func _d_library_gallery2(c: Ctx) -> void:
	c.blk(12.05, -4.0, 0.9, 4.0, 4.4, DARK_WOOD, 4.1)
	c.ladder(Vector3(11.55, 0, -4.0), Vector3(-1, 0, 0), 0.0, WOOD, 4.7)
	c.decoy("right gallery", Vector3(12.0, 4.4, -4.0))


func _d_library_loft(c: Ctx) -> void:
	c.plat(9.5, -6.7, 3.0, 1.6, 4.0, WOOD)
	c.ladder(Vector3(9.5, 0, -5.9), Vector3(0, 0, 1), 0.0, WOOD, 4.3)
	c.decoy("reading loft", Vector3(9.5, 4.0, -6.7))


func _d_library_bell(c: Ctx) -> void:
	c.rope(-8.5, 3.0, 1.8, 6.0)
	c.decoy("bell rope", Vector3(-8.5, 6.0, 3.0))


## (new) A tall stack of books against the wall, library steps up its front.
func _d_library_steps(c: Ctx) -> void:
	c.blk(0.0, -7.0, 1.2, 1.0, 4.8, BOOKS[1])
	c.ladder(Vector3(0.0, 0, -6.5), Vector3(0, 0, 1), 0.0, WOOD, 5.1)
	c.decoy("book tower", Vector3(0.0, 4.8, -7.0))


func _p_library_globe(c: Ctx) -> void:
	c.solid(Vector3(1.0, 1.6, 1.0), Vector3(-5.0, 0.8, 4.5), Color(0.4, 0.3, 0.2))


# ---- ATTIC
const BEAM := Color(0.5, 0.36, 0.22)

## Trunk -> box pile -> wardrobe -> the collar beam (on two posts) -> the rope through the roof hatch (classic A).
func _r_attic_beam(c: Ctx) -> void:
	c.blk(-3.4, -7.0, 1.2, 0.8, 0.8, Color(0.45, 0.3, 0.2))
	c.blk(-5.0, -7.0, 1.2, 1.0, 2.2, Color(0.75, 0.6, 0.4))
	c.blk(-6.8, -7.05, 1.2, 0.9, 3.6, Color(0.4, 0.3, 0.22))
	c.blk(-7.0, -5.55, 6.0, 0.9, 5.2, BEAM, 4.9)   # (0.9 deep, not 0.6: bots stopped on it)
	for x in [-10.15, -3.85]:
		c.solid(Vector3(0.3, Ctx.CLEAR, 0.3), Vector3(x, Ctx.CLEAR * 0.5, -5.6), BEAM)
	c.hatch(-6.0, -3.8, 1.4, 1.4)   # (0.2 m nearer the beam than the classic one)
	var x := c.x_rope(6.0, 5.2)
	c.route([c.go(-3.4, 0.8, -7.0), c.go(-5.0, 2.2, -7.0), c.go(-6.8, 3.6, -7.05), c.go(-6.8, 5.2, -5.6), x])


## Crate -> dresser -> old wardrobe -> the beam from the wall -> a crate on a hanging shelf under the hatch (classic B).
func _r_attic_shelf(c: Ctx) -> void:
	c.blk(1.5, 3.5, 1.0, 1.0, 1.0, Color(0.62, 0.46, 0.28))
	c.blk(3.4, 3.5, 1.2, 1.2, 2.4, Color(0.55, 0.42, 0.3))
	c.blk(5.2, 5.4, 1.0, 1.2, 4.0, Color(0.4, 0.3, 0.22))
	c.blk(6.4, 6.05, 0.6, 2.9, 5.6, BEAM, 5.3)
	c.hang(8.0, 3.5, 2.0, 2.0, Ctx.TOPP, Color(0.62, 0.46, 0.28))
	c.hatch(8.0, 3.5, 1.4, 1.4)
	c.route([c.go(1.5, 1.0, 3.5), c.go(3.4, 2.4, 3.5), c.jp(5.2, 4.0, 5.4), c.go(6.4, 5.6, 5.4),
		c.jp(8.0, Ctx.TOPP, 3.5), c.up(8.0, 1.9)])


## Steamer trunks in the corner -> a hanging lamp -> the iron rungs up the chimney into the hatch (classic C).
func _r_attic_chimney(c: Ctx) -> void:
	c.blk(9.5, -7.05, 1.0, 0.9, 1.2, Color(0.45, 0.3, 0.2))
	c.blk(10.8, -7.1, 0.8, 0.8, 2.8, Color(0.5, 0.35, 0.25))
	c.hang(10.4, -5.0, 0.8, 0.8, 4.2, Color(0.95, 0.85, 0.5))
	c.deco(Vector3(0.04, Ctx.CLEAR, 2.4), Vector3(Ctx.HX - 0.06, Ctx.CLEAR * 0.5, -5.0), Color(0.62, 0.32, 0.25))
	c.hatch(11.8, -5.0, 1.4, 1.6)
	var x := c.x_ladder("e", 6.2, 4.2, Color(0.25, 0.25, 0.27))
	c.route([c.go(9.5, 1.2, -7.0), c.go(10.8, 2.8, -7.1), c.jp(10.4, 4.2, -5.0), x])


## (new) Suitcase -> crate stack -> an old dresser -> holds on the gable wall into the hatch.
func _r_attic_gable(c: Ctx) -> void:
	c.blk(-9.8, 1.0, 1.0, 1.4, 0.8, Color(0.45, 0.3, 0.2))                             # suitcase
	c.blk(-11.5, 1.0, 1.4, 1.4, 2.2, Color(0.62, 0.46, 0.28))                          # crates
	c.blk(-11.9, -1.2, 1.2, 1.4, 3.8, DARK_WOOD)                                       # dresser
	c.hatch(-11.9, -4.6, 1.2, 1.4)
	var x := c.x_holds("w", 4.4, 1.5, 4.4, 3.8, Vector2(-12.0, -1.2), Color(0.55, 0.45, 0.35))
	c.route([c.go(-9.8, 0.8, 1.0), c.go(-11.5, 2.2, 1.0), c.go(-11.9, 3.8, -1.2), x])


func _d_attic_ridge(c: Ctx) -> void:
	c.rope(0.0, -1.0, 2.0, 6.5)
	c.decoy("ridge rope", Vector3(0.0, 6.5, -1.0))


func _d_attic_storage(c: Ctx) -> void:
	c.plat(-11.0, 6.0, 3.0, 3.0, 4.8, WOOD)
	c.ladder(Vector3(-11.0, 0, 4.5), Vector3(0, 0, -1), 0.0, WOOD, 5.1)
	c.decoy("storage platform", Vector3(-11.0, 4.8, 6.0))


func _d_attic_rafter(c: Ctx) -> void:
	c.holds(Vector3(-Ctx.HX + 0.05, 0, 1.5), Vector3(1, 0, 0), 2.6, 0.4, Color(0.55, 0.45, 0.35), 4.3)
	c.wshelf("w", 1.5, 2.6, 0.8, 4.0, BEAM)
	c.decoy("rafter ledge", Vector3(-12.1, 4.0, 1.5))


## (new) Trunks stacked up to a dormer ledge.
func _d_attic_dormer(c: Ctx) -> void:
	c.blk(-1.0, -7.05, 1.2, 0.9, 1.0, Color(0.45, 0.3, 0.2))
	c.blk(0.4, -7.05, 1.0, 0.9, 2.4, Color(0.5, 0.35, 0.25))
	c.wshelf("n", 2.2, 1.6, 0.8, 3.8, BEAM)
	c.decoy("dormer ledge", Vector3(2.2, 3.8, -7.1))
