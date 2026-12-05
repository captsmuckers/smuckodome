extends RefCounted
## JUST A LAMP: a fresh scenery layout every round (docs/designs/procgen.md, "Just a Lamp").
## The house itself (walls, fixtures, doors, the driveway, each room's theme) never changes; only the real
## scenery (game.gd LAYOUT: [kind, x, z, yaw, base_y]) is shuffled, so the hunter (and the bot hunter's
## _off_spot memory) can't learn where the five chairs "should" be. Scenery is entities, so nothing goes over
## the network: the server generates, validates and spawns. Seed 0 = LAYOUT exactly.
##
## How a layout is made (generate):
##  1. LAYOUT is split into clusters once (same kind, same room, chained within LINK m). A cluster is
##     "top" (on a counter / cabinet: never moves), "table" (chairs round a table: never moves), "wall"
##     (every member within WALL_D of one wall line: it slides along that wall) or "free" (it jitters).
##  2. Swap: a cluster may turn into another kind of the same footprint FAMILY that SUITS its room
##     (lamp <-> plant <-> speaker, box <-> bucket <-> bin). A cluster stays one kind, so a prop still has
##     look-alikes to hide next to (bot props need 2+). A swap never takes a kind below MIN_COPIES or out
##     of every room that suits it.
##  3. Count: each region (living, bath, kitchen, garage, patio, yard) gets round(n * U(1 - COUNT_VAR,
##     1 + COUNT_VAR)) pieces: members come off the end of big clusters (or singles), new ones go on the end
##     of a cluster, one step further along it.
##  4. Place: fixed clusters first, then wall clusters slide (up to SLIDE_MAX m, shrinking each try, the last
##     try is 0) and free ones jitter (JITTER m); every piece gets a yaw jitter (YAW_JIT degrees).
##     A piece must stay in its room, overlap no wall, fixture or other piece (2D boxes, exact for turns)
##     and keep out of the doorways, the hunter's driveway corner and the props' start rows.
##  5. validate(): every kind has MIN_COPIES and one in a suiting room; the total is within TOTAL_VAR of
##     LAYOUT's; walk.gd proves every door, WANDER point, the bathroom door, the count spots and the ball
##     pile connect. A failure rerolls the whole layout (attempt + 1); MAX_ATT failures: LAYOUT.
## Lab: ph_procgen (200 seeds, validator + determinism). Sweep: tools/seed_sweep.py --mode=prop_hunt --labs=ph_match.

const Seeded = preload("res://scripts/procgen/seeded.gd")
const Walk = preload("res://scripts/procgen/walk.gd")

enum { CHAIR, LAMP, TOILET, BIN, PLANT, BOX, FRIDGE, STOVE, WASHER, TV, SPEAKER, BARREL, BUCKET, CONE, TIRE, GNOME, GRILL, LOUNGER, MICROWAVE }
const N_KINDS := 19

const MAX_ATT := 12
const LINK := 1.4          # m: same-kind pieces this close are one cluster
const WALL_D := 1.0        # m: every member this close to one wall line: a wall cluster
const SWAP_P := 0.5
const SLIDE_MAX := 3.0
const SLIDE_TRIES := 8
const JITTER := 0.6
const YAW_JIT := 15.0
const YAW_JIT_TOP := 5.0
const YAW_JIT_WALL := 6.0  # (against a wall: a big turn pokes a corner into it)
const COUNT_VAR := 0.15
const TOTAL_VAR := 0.12
const MIN_COPIES := 2
const GAP := 0.03          # m: two footprints may touch / overlap this much (models are a bit smaller than boxes)
const WALL_GAP := 0.08     # m: the same against a wall (LAYOUT's stoves sit 5 cm into the back wall)
## A piece still on a LAYOUT spot (any kind) is "home": LAYOUT's own quirks (the stoves in the back wall, the
## bathroom plant inside the speaker by the bathroom wall) are allowed between home pieces, nowhere else.
const HOME_EPS := 0.02

## Footprint families (similar sizes): a cluster swaps only inside its family.
const FAMILIES := [[LAMP, PLANT, SPEAKER], [BOX, BUCKET, BIN]]
## What each room is (the theme): a swap target must suit the room; every kind keeps a copy in such a room.
const SUITS := {
	"living": [CHAIR, LAMP, PLANT, TV, SPEAKER, BOX],
	"bath": [TOILET, PLANT, BIN, BUCKET],
	"kitchen": [STOVE, FRIDGE, MICROWAVE, CHAIR, BIN, PLANT],
	"garage": [BOX, BARREL, TIRE, BUCKET, CONE, WASHER, BIN, LAMP, TOILET, CHAIR, SPEAKER],
	"yard": [GRILL, LOUNGER, CHAIR, PLANT, GNOME, BIN, BUCKET, CONE],
}
const REGIONS := ["living", "bath", "kitchen", "garage", "patio", "yard"]

# ---------------------------------------------------------------- the house (copied from game.gd builders)
const X0 := -17.0
const X1 := 17.0
const ZB := -13.0
const ZF := -1.0
const ZY := 13.0
const T := 0.2   # wall thickness
## Wall and fence footprints (game.gd _build_walls), as Rect2 (x, z).
const WALLS := [
	Rect2(X0, ZB - 0.1, X1 - X0, T), Rect2(X0 - 0.1, ZB, T, ZF - ZB), Rect2(X1 - 0.1, ZB, T, ZF - ZB),
	Rect2(X0, ZF - 0.1, 3.5, T), Rect2(-10.5, ZF - 0.1, 7.0, T), Rect2(-0.5, ZF - 0.1, 7.0, T), Rect2(13.5, ZF - 0.1, 3.5, T),
	Rect2(-7.1, ZB, T, 5.0), Rect2(-7.1, -6.0, T, 5.0), Rect2(2.9, ZB, T, 5.0), Rect2(2.9, -6.0, T, 5.0),
	Rect2(X0, -9.1, 2.4, T), Rect2(-13.1, ZB, T, 4.0),
	Rect2(X0 - 0.1, ZF, T, ZY - ZF), Rect2(X1 - 0.1, ZF, T, ZY - ZF), Rect2(X0, ZY - 0.1, X1 - X0, T),
]
## Fixtures (game.gd _build_fixtures / _build_yard): [centre x, z, size x, z].
const FIXTURES := [
	[-12.0, -12.6, 2.0, 0.62], [-12.0, -6.6, 3.0, 1.1], [-16.6, -11.6, 0.6, 1.0], [-15.0, -12.4, 2.2, 1.05],
	[-5.525, -12.5, 2.15, 0.9], [-1.5, -12.5, 2.1, 0.9], [-2.0, -6.5, 2.0, 1.05],
	[6.0, -12.6, 5.0, 0.7], [11.5, -7.2, 1.9, 4.2], [12.2, -12.5, 2.4, 0.8],
	[-6.0, 1.7, 1.2, 1.2], [-14.5, 10.0, 0.7, 0.7], [-3.5, 11.9, 1.5, 1.2], [-1.5, 12.0, 1.5, 1.2], [0.5, 11.9, 1.5, 1.2],
	[15.0, -0.4, 1.2, 0.3], [-9.2, 7.0, 1.2, 0.3],
]
const TABLES := [Vector2(-2.0, -6.5), Vector2(-6.0, 1.7)]   # KITCHEN_TABLE, PATIO_TABLE: chairs round them stay
## Nothing new goes here (a piece at its LAYOUT spot may stay): doorways, the hunter's driveway corner
## (count spots + ball pile), the props' start rows (_prop_spot).
const KEEP := [
	Rect2(-13.5, ZF - 1.2, 3.0, 2.4), Rect2(-3.5, ZF - 1.2, 3.0, 2.4), Rect2(6.5, ZF - 1.2, 7.0, 2.4),
	Rect2(-8.3, -8.2, 2.6, 2.4), Rect2(1.7, -8.2, 2.6, 2.4), Rect2(-14.9, -10.3, 2.2, 2.6),
	Rect2(7.0, 8.6, 6.5, 4.0), Rect2(-4.6, 4.6, 9.2, 4.4),
]
## Wall lines a cluster can slide along: [axis (0: along x at z = at, 1: along z at x = at), at, lo, hi].
const LINES := [
	[0, ZB, X0, X1], [1, X0, ZB, ZF], [1, X1, ZB, ZF], [1, -7.0, ZB, ZF], [1, 3.0, ZB, ZF],
	[0, -9.0, X0, -13.0], [1, -13.0, ZB, -9.0], [0, ZF, X0, X1],
	[1, X0, ZF, ZY], [1, X1, ZF, ZY], [0, ZY, X0, X1],
]

var classic: Array = []     # LAYOUT rows, normalised to [k, x, z, yaw, base_y]
var sizes: Array = []       # kind -> Vector2(size x, size z)
var clusters: Array = []    # [{"m": [row indices], "mode": "top"|"table"|"wall"|"free", "line": int}]
var walk_points: Array = [] # must all connect (validate)
var cell := 0.25            # validator grid


## layout = game.gd LAYOUT, kinds = game.gd KINDS (sizes), points = what must connect (doors, WANDER...).
func _init(layout: Array, kinds: Array, points: Array) -> void:
	for row in layout:
		classic.append([int(row[0]), float(row[1]), float(row[2]), float(row[3]), float(row[4]) if row.size() > 4 else 0.0])
	for kd in kinds:
		var s: Vector3 = kd["size"]
		sizes.append(Vector2(s.x, s.z))
	walk_points = points
	_make_clusters()


static func room_of(x: float, z: float) -> String:
	if z >= ZF:
		return "yard"
	if x < -7.0:
		return "bath" if x < -13.0 and z < -9.0 else "living"
	return "kitchen" if x < 3.0 else "garage"


static func region_of(x: float, z: float) -> String:
	var r := room_of(x, z)
	return "patio" if r == "yard" and z < 4.5 else r


func _make_clusters() -> void:
	var n := classic.size()
	var parent: Array = range(n)
	for a in n:
		for b in range(a + 1, n):
			var ra: Array = classic[a]
			var rb: Array = classic[b]
			if ra[0] != rb[0] or room_of(ra[1], ra[2]) != room_of(rb[1], rb[2]) or (ra[4] > 0.0) != (rb[4] > 0.0):
				continue
			if Vector2(ra[1] - rb[1], ra[2] - rb[2]).length() < LINK:
				var pa: int = _root(parent, a)
				var pb: int = _root(parent, b)
				if pa != pb:
					parent[maxi(pa, pb)] = mini(pa, pb)
	var by_root := {}
	for i in n:
		var r: int = _root(parent, i)
		if not by_root.has(r):
			by_root[r] = []
			clusters.append({"m": by_root[r], "mode": "free", "line": -1})
		(by_root[r] as Array).append(i)
	for c in clusters:
		var m: Array = c.m
		var mode := "free"
		for i in m:
			if float(classic[i][4]) > 0.0:
				mode = "top"
		if mode == "free" and int(classic[m[0]][0]) == CHAIR:
			for t in TABLES:
				if Vector2(classic[m[0]][1], classic[m[0]][2]).distance_to(t) < 1.8:
					mode = "table"
		if mode == "free":
			var best := -1
			var bd := WALL_D
			for li in LINES.size():
				var L: Array = LINES[li]
				var worst := 0.0
				for i in m:
					var along: float = classic[i][1] if int(L[0]) == 0 else classic[i][2]
					var across: float = classic[i][2] if int(L[0]) == 0 else classic[i][1]
					var d := absf(across - float(L[1]))
					if along < float(L[2]) - 0.5 or along > float(L[3]) + 0.5:
						d = INF
					worst = maxf(worst, d)
				if worst <= bd:
					bd = worst
					best = li
			if best >= 0:
				mode = "wall"
				c["line"] = best
		c["mode"] = mode


static func _root(parent: Array, i: int) -> int:
	while int(parent[i]) != i:
		i = parent[i]
	return i


# ================================================================== generate

## {"rows": [[k, x, z, yaw, base_y]...], "attempt", "fallback", "fails": {why: n}, "swaps", "slides"}.
func generate(s: int) -> Dictionary:
	if s == 0:
		return {"rows": classic.duplicate(true), "attempt": 0, "fallback": false, "fails": {}, "swaps": 0, "slides": 0}
	var fails := {}
	for att in MAX_ATT:
		var r := _try(s, att)
		if r.has("why"):
			fails[r.why] = int(fails.get(r.why, 0)) + 1
			continue
		r["attempt"] = att
		r["fallback"] = false
		r["fails"] = fails
		return r
	return {"rows": classic.duplicate(true), "attempt": MAX_ATT, "fallback": true, "fails": fails, "swaps": 0, "slides": 0}


func _try(s: int, att: int) -> Dictionary:
	var rs := Seeded.new(s, ["ph_swap", att])
	var rc := Seeded.new(s, ["ph_count", att])
	var rp := Seeded.new(s, ["ph_place", att])
	# working copy: per cluster, its members as [k, x, z, yaw, base_y, classic index (-1 = added)]
	var cl: Array = []
	for c in clusters:
		var mem: Array = []
		for i in c.m:
			var row: Array = classic[i]
			mem.append([row[0], row[1], row[2], row[3], row[4], i])
		cl.append({"mem": mem, "mode": c.mode, "line": c.line, "kind": int(classic[c.m[0]][0]), "orig": int(classic[c.m[0]][0]),
			"room": room_of(classic[c.m[0]][1], classic[c.m[0]][2]), "reg": region_of(classic[c.m[0]][1], classic[c.m[0]][2])})
	# 1. swaps (cluster order shuffled on the stream)
	var swaps := 0
	for ci in rs.shuffled(range(cl.size())):
		var c: Dictionary = cl[ci]
		var fam: Array = []
		for f in FAMILIES:
			if (f as Array).has(c.kind):
				fam = f
		var go := rs.chance(SWAP_P)
		var opts: Array = []
		for k in fam:
			if k != c.kind and (SUITS[c.room] as Array).has(k):
				opts.append(k)
		var to = rs.pick(opts) if not opts.is_empty() else null
		if c.mode in ["top", "table"] or fam.is_empty() or not go or to == null:
			continue
		var before: int = c.kind
		c["kind"] = int(to)
		for m in c.mem:
			m[0] = int(to)
		if _kind_ok(cl, before):
			swaps += 1
		else:
			c["kind"] = before
			for m in c.mem:
				m[0] = before
	# 2. counts per region: removals now (additions after placing)
	var want := {}
	var have := {}
	for reg in REGIONS:
		have[reg] = 0
	for c in cl:
		have[c.reg] = int(have[c.reg]) + (c.mem as Array).size()
	for reg in REGIONS:
		want[reg] = roundi(float(have[reg]) * rc.f(1.0 - COUNT_VAR, 1.0 + COUNT_VAR))
	for reg in REGIONS:
		var guard := 40
		while int(have[reg]) > int(want[reg]) and guard > 0:
			guard -= 1
			var cands: Array = []
			for ci in cl.size():
				var c: Dictionary = cl[ci]
				var n: int = (c.mem as Array).size()
				if c.reg == reg and not c.mode in ["top", "table"] and (n >= 4 or n == 1) and _kind_ok(cl, c.kind, 1):
					cands.append(ci)
			if cands.is_empty():
				break
			var c2: Dictionary = cl[rc.pick(cands)]
			(c2.mem as Array).pop_back()
			have[reg] = int(have[reg]) - 1
	# 3. place: fixed first, then the rest in order
	var placed: Array = []   # [c (Vector2), half (Vector2), yaw rad, base_y]
	var slides := 0
	for pass_i in 2:
		for c in cl:
			var fixed: bool = c.mode in ["top", "table"]
			if fixed != (pass_i == 0) or (c.mem as Array).is_empty():
				continue
			var jit: float = YAW_JIT_TOP if c.mode == "top" else (YAW_JIT_WALL if c.mode == "wall" else YAW_JIT)
			for m in c.mem:
				m[3] = float(m[3]) + rp.f(-jit, jit)
			var tries := 1 if fixed else SLIDE_TRIES
			var done := false
			for t in tries:
				var off := Vector2.ZERO
				var last := t == tries - 1
				if not last:
					var sc := 1.0 - float(t) / float(tries)
					if c.mode == "wall":
						var L: Array = LINES[int(c.line)]
						var a := rp.f(-SLIDE_MAX, SLIDE_MAX) * sc
						off = Vector2(a, 0) if int(L[0]) == 0 else Vector2(0, a)
					else:
						off = Vector2(rp.f(-JITTER, JITTER), rp.f(-JITTER, JITTER)) * sc
				var ok := true
				for m in c.mem:
					if not _fits(m, off, placed):
						ok = false
						break
				if not ok and last and c.kind != c.orig:
					c["kind"] = c.orig   # (the swapped kind doesn't fit where the old one stood: put it back)
					for m in c.mem:
						m[0] = c.orig
					ok = true
					for m in c.mem:
						if not _fits(m, off, placed):
							ok = false
				if ok or last:
					for m in c.mem:
						m[1] = float(m[1]) + off.x
						m[2] = float(m[2]) + off.y
						placed.append(_fp(m))
					if off.length() > 0.05:
						slides += 1
					done = true
					break
			if not done:
				return {"why": "place"}
	# 4. additions: one step further along a cluster
	for reg in REGIONS:
		var guard := 30
		while int(have[reg]) < int(want[reg]) and guard > 0:
			guard -= 1
			var cands: Array = []
			for ci in cl.size():
				var c: Dictionary = cl[ci]
				if c.reg == reg and not c.mode in ["top", "table"] and not (c.mem as Array).is_empty():
					cands.append(ci)
			if cands.is_empty():
				break
			var c3: Dictionary = cl[rc.pick(cands)]
			var mem: Array = c3.mem
			var tail: Array = mem[-1]
			var step := Vector2(rc.f(-1, 1), rc.f(-1, 1)).normalized() * 0.8
			if mem.size() >= 2:
				step = Vector2(float(tail[1]) - float(mem[-2][1]), float(tail[2]) - float(mem[-2][2]))
			elif c3.mode == "wall":
				var L: Array = LINES[int(c3.line)]
				step = (Vector2(0.8, 0) if int(L[0]) == 0 else Vector2(0, 0.8)) * (1.0 if rc.chance(0.5) else -1.0)
			step = step.normalized() * clampf(step.length(), maxf(sizes[c3.kind].x, sizes[c3.kind].y) + 0.12, 1.1)
			var nm := [c3.kind, float(tail[1]) + step.x + rc.f(-0.1, 0.1), float(tail[2]) + step.y + rc.f(-0.1, 0.1), float(tail[3]) + rc.f(-YAW_JIT, YAW_JIT), 0.0, -1]
			if room_of(nm[1], nm[2]) != c3.room or not _fits(nm, Vector2.ZERO, placed):
				var head: Array = mem[0]   # the other end
				nm[1] = float(head[1]) - step.x
				nm[2] = float(head[2]) - step.y
				if room_of(nm[1], nm[2]) != c3.room or not _fits(nm, Vector2.ZERO, placed):
					continue
				mem.push_front(nm)
			else:
				mem.append(nm)
			placed.append(_fp(nm))
			have[reg] = int(have[reg]) + 1
	var rows: Array = []
	for c in cl:
		for m in c.mem:
			rows.append([int(m[0]), snappedf(float(m[1]), 0.01), snappedf(float(m[2]), 0.01), snappedf(wrapf(float(m[3]), -180.0, 180.0), 0.1), float(m[4])])
	var why := validate(rows)
	if why != "":
		return {"why": why}
	return {"rows": rows, "swaps": swaps, "slides": slides}


## Would the kinds still be fine with `drop` fewer copies of kind k? (MIN_COPIES, one in a suiting room)
func _kind_ok(cl: Array, k: int, drop := 0) -> bool:
	var n := -drop
	var suited := -drop
	for c in cl:
		if c.kind != k:
			continue
		n += (c.mem as Array).size()
		if (SUITS[c.room] as Array).has(k):
			suited += (c.mem as Array).size()
	return n >= MIN_COPIES and suited >= 1


func _fp(m: Array) -> Array:
	return [Vector2(m[1], m[2]), sizes[int(m[0])] * 0.5, deg_to_rad(float(m[3])), float(m[4]), is_home(float(m[1]), float(m[2]))]


## Is (x, z) a LAYOUT spot?
func is_home(x: float, z: float) -> bool:
	for c in classic:
		if absf(float(c[1]) - x) < HOME_EPS and absf(float(c[2]) - z) < HOME_EPS:
			return true
	return false


## Can piece m (moved by off) stand there: same room, inside the house / yard, clear of walls, fixtures,
## keep-out zones (unless it is at its LAYOUT spot) and every piece placed so far.
func _fits(m: Array, off: Vector2, placed: Array) -> bool:
	var p := Vector2(float(m[1]), float(m[2])) + off
	var ci: int = int(m[5])
	if ci >= 0 and room_of(p.x, p.y) != room_of(classic[ci][1], classic[ci][2]):
		return false
	if p.x < X0 + 0.2 or p.x > X1 - 0.2 or p.y < ZB + 0.2 or p.y > ZY - 0.2:
		return false
	var h: Vector2 = sizes[int(m[0])] * 0.5
	var yaw := deg_to_rad(float(m[3]))
	var top := float(m[4]) > 0.0
	var home := is_home(p.x, p.y)
	if not home:
		for w in WALLS:
			if obb_overlap(p, h, yaw, (w as Rect2).get_center(), (w as Rect2).size * 0.5, 0.0, WALL_GAP):
				return false
	if not top:
		for f in FIXTURES:
			if obb_overlap(p, h, yaw, Vector2(f[0], f[1]), Vector2(f[2], f[3]) * 0.5, 0.0, GAP):
				return false
		if not home:
			for r in KEEP:
				if obb_overlap(p, h, yaw, (r as Rect2).get_center(), (r as Rect2).size * 0.5, 0.0, 0.0):
					return false
	for q in placed:
		if bool(float(q[3]) > 0.0) != top or (home and bool(q[4])):
			continue
		if obb_overlap(p, h, yaw, q[0], q[1], q[2], GAP):
			return false
	return true


## Two turned boxes (centre, half size, yaw = rotation.y) overlap by more than `gap` (separating axes).
static func obb_overlap(c1: Vector2, h1: Vector2, y1: float, c2: Vector2, h2: Vector2, y2: float, gap := 0.0) -> bool:
	var axes: Array = []
	for y in [y1, y2]:
		axes.append(Vector2(cos(y), -sin(y)))
		axes.append(Vector2(sin(y), cos(y)))
	var u1 := Vector2(cos(y1), -sin(y1))
	var v1 := Vector2(sin(y1), cos(y1))
	var u2 := Vector2(cos(y2), -sin(y2))
	var v2 := Vector2(sin(y2), cos(y2))
	var d := c2 - c1
	for a in axes:
		var r1: float = h1.x * absf(u1.dot(a)) + h1.y * absf(v1.dot(a))
		var r2: float = h2.x * absf(u2.dot(a)) + h2.y * absf(v2.dot(a))
		if absf(d.dot(a)) >= r1 + r2 - gap:
			return false
	return true


# ================================================================== validate

## "" when the layout is fine, else why not (rerolls). Used on every generated layout and by the lab.
func validate(rows: Array) -> String:
	var n := {}
	var suited := {}
	for r in rows:
		var k: int = r[0]
		n[k] = int(n.get(k, 0)) + 1
		if (SUITS[room_of(r[1], r[2])] as Array).has(k):
			suited[k] = int(suited.get(k, 0)) + 1
	for k in N_KINDS:
		if int(n.get(k, 0)) < MIN_COPIES:
			return "kind_count"
		if int(suited.get(k, 0)) < 1:
			return "kind_room"
	if absf(float(rows.size()) / float(classic.size()) - 1.0) > TOTAL_VAR:
		return "total"
	var homes: Array = []
	for r in rows:
		homes.append(is_home(r[1], r[2]))
	for i in rows.size():
		var a: Array = rows[i]
		var top := float(a[4]) > 0.0
		var pa := Vector2(a[1], a[2])
		for w in WALLS:
			if not homes[i] and obb_overlap(pa, sizes[a[0]] * 0.5, deg_to_rad(a[3]), (w as Rect2).get_center(), (w as Rect2).size * 0.5, 0.0, WALL_GAP):
				return "wall_overlap"
		if not top:
			for f in FIXTURES:
				if obb_overlap(pa, sizes[a[0]] * 0.5, deg_to_rad(a[3]), Vector2(f[0], f[1]), Vector2(f[2], f[3]) * 0.5, 0.0, GAP):
					return "fixture_overlap"
		for j in range(i + 1, rows.size()):
			var b: Array = rows[j]
			if (float(b[4]) > 0.0) != top or homes[i] and homes[j]:
				continue
			if obb_overlap(pa, sizes[a[0]] * 0.5, deg_to_rad(a[3]), Vector2(b[1], b[2]), sizes[b[0]] * 0.5, deg_to_rad(b[3]), GAP):
				return "piece_overlap"
	var w = grid(rows)
	if not w.unreachable(walk_points).is_empty():
		return "blocked"
	return ""


## The walk grid of the house with this scenery (walls, fixtures, every floor piece).
func grid(rows: Array):
	var g = Walk.new(Rect2(X0 - 0.5, ZB - 0.5, X1 - X0 + 1.0, ZY - ZB + 1.0), cell, 0.3)
	for w in WALLS:
		g.block_rect(w)
	for f in FIXTURES:
		g.block_box(Vector2(f[0], f[1]), Vector2(f[2], f[3]), 0.0)
	for r in rows:
		if float(r[4]) <= 0.0:
			g.block_box(Vector2(r[1], r[2]), sizes[r[0]], deg_to_rad(r[3]))
	return g
