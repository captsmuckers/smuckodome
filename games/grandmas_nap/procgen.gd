extends RefCounted
## GRANDMA'S NAP: a procedural house per match (docs/designs/procgen.md, "Grandma's Nap").
## The host picks a seed (LevelSeed, prefix "gn"), every peer builds the same house from it in build_static
## (game.gd _build_level). Seed 0 = the classic house. The walls, doors, Grandma's SEATS, the JAR, the fort
## and the sight constants never change. What a seed changes:
##  - the hallway's silent path (PATH_ROWS): a random walk over the 3 rows, at most one row of change per
##    column (the classic shape rule: where it steps, both cells are silent);
##  - which of the 3 kitchen creak columns in front of the jar is the silent one;
##  - the living room's cover: 4..6 pieces (grandfather clock, bookcase, potted plant: tall, they hide you;
##    sofa, side table: low, they only block walking), where they stand and which way they face.
## validate() (walk.gd on the living room, cell CELL):
##  - Grandma's (and Grandpa's) sight: walk.gd sees() from each SEAT, all round (she swivels), SIGHT_RANGE;
##  - the cover route: the safest walk (Dijkstra, a seen cell costs EXPO_W) from the bedroom door to the
##    kitchen door. Its exposed metres must be in [EXPO_MIN, EXPO_MAX] (too safe / too exposed), it must pass
##    POCKETS_MIN cover pockets (a tall piece whose shadow has POCKET_CELLS standing cells within POCKET_R of
##    the route), and the share of the room she sees must be in [SEEN_MIN, SEEN_MAX];
##  - no cover in a doorway, on Grandma's chair, the lamp, the cat's spot or the TV; every free cell of the
##    room is reachable (no sealed nook) and the doors and the arch connect.
## The thresholds come from the classic house (the gn_procgen lab prints its numbers): see the constants.
## A failure rerolls the room (attempt + 1); MAX_ATT failures: the classic room (the hallway / kitchen draws
## stay). Lab gn_procgen: 200 seeds + determinism; gn_seed_net: host, client and late joiner agree.

const Seeded = preload("res://scripts/procgen/seeded.gd")
const Walk = preload("res://scripts/procgen/walk.gd")

const MAX_ATT := 40
const CELL := 0.25
const BODY_R := 0.3
const SIGHT_RANGE := 12.0      # game.gd SIGHT_RANGE
const SEATS := [Vector2(0, -1.5), Vector2(10, 2.5)]   # game.gd SEATS (x, z)
const EXPO_W := 4.0            # Dijkstra: a seen cell costs this much more than a hidden one
const POCKET_R := 1.0
const POCKET_CELLS := 4        # 0.25 m2 of standing room in a piece's shadow
const BAND := Vector2(-5.75, -2.75)   # z range by the cover route (the doors are at z -4.25)
const BAND_P := 0.75
# Calibrated on the classic house (gn_procgen prints it): 5.25 m of the 10.5 m route seen, 2 pockets, 89% of the room seen.
const POCKETS_MIN := 2
const EXPO_MIN := 3.0          # less: walking past Grandma is nearly free (too safe)
const EXPO_MAX := 8.0          # more: no way across without a long dash in the open (too exposed)
const SEEN_MIN := 0.78         # she sees less of the room: too many hiding places
const SEEN_MAX := 0.95         # more: the room is bare

const PATH_COLS := 12
const PATH_MIN_STEPS := 4      # the silent path changes row at least this often...
const PATH_MAX_RUN := 3        # ...stays on one row at most this many columns

## The living room (x -4..4, z -8..1) and what's fixed in it.
const ROOM := Rect2(-4.0, -8.0, 8.0, 9.0)
const INNER := Rect2(-3.9, -7.9, 7.8, 8.8)     # cover footprints stay inside the walls
const GRID := Rect2(-4.5, -8.5, 16.0, 11.0)    # the validator grid: the living room + kitchen side (Grandpa's chair is in it)
const WALLS := [   # game.gd build_static: the room's walls (x, z), with the door gaps and the arch
	Rect2(-4.6, -8.1, 9.2, 0.2), Rect2(-4.1, -8.0, 0.2, 3.0), Rect2(-4.1, -3.5, 0.2, 4.5),
	Rect2(3.9, -8.0, 0.2, 3.0), Rect2(3.9, -3.5, 0.2, 4.5), Rect2(-4.6, 0.9, 3.6, 0.2), Rect2(1.0, 0.9, 3.6, 0.2),
	Rect2(-1.18, 0.85, 0.18, 0.3), Rect2(1.0, 0.85, 0.18, 0.3),
	Rect2(4.6, 0.9, 0.4, 0.2), Rect2(6.5, 0.9, 4.6, 0.2), Rect2(10.9, -8.1, 0.2, 9.1),   # kitchen's hallway wall, east wall
]
const FIXED := [   # the TV cabinet (blocks walking + sight: it's low, so walking only), Grandma's recliner
	{"rect": Rect2(-0.8, -7.85, 1.6, 0.5), "sight": false}, {"rect": Rect2(-0.5, -2.0, 1.0, 1.0), "sight": false},
]
## No cover here: the doors (and the step in), the arch, Grandma's chair and cane reach, the lamp (a noisy
## prop), the cat's home, the TV cabinet.
const KEEP := [
	Rect2(-4.0, -5.4, 0.9, 2.3), Rect2(3.1, -5.4, 0.9, 2.3), Rect2(-1.5, -0.7, 3.0, 1.7),
	Rect2(-1.3, -2.9, 2.6, 2.6), Rect2(-2.1, -1.7, 1.0, 1.0), Rect2(-0.5, -4.0, 1.0, 1.0), Rect2(-1.0, -8.0, 2.0, 1.0),
]
const DOOR_W := Vector2(-4.4, -4.25)   # bedroom door
const DOOR_E := Vector2(4.4, -4.25)    # kitchen door
const ARCH := Vector2(0.0, 0.6)
## Cover kinds: footprint (x, z at yaw 0), height, tall (hides you), the most of it in a room.
const KINDS := {
	"clock": {"s": Vector3(0.7, 2.2, 0.5), "tall": true, "max": 2},
	"bookcase": {"s": Vector3(1.4, 2.0, 0.5), "tall": true, "max": 2},
	"plant": {"s": Vector3(0.6, 1.9, 0.6), "tall": true, "max": 2},
	"sofa": {"s": Vector3(2.0, 0.8, 0.8), "tall": false, "max": 1},
	"table": {"s": Vector3(0.5, 0.55, 0.5), "tall": false, "max": 2},
}
const TALL := ["clock", "bookcase", "plant"]
const LOW := ["sofa", "table"]
## The classic living room (game.gd _build_living before procgen): {k, p (x, z), yaw (degrees)}.
const CLASSIC := [
	{"k": "clock", "p": Vector2(-2.6, -4.2), "yaw": 0.0}, {"k": "bookcase", "p": Vector2(2.6, -6.6), "yaw": 0.0},
	{"k": "plant", "p": Vector2(2.3, -3.0), "yaw": 0.0}, {"k": "table", "p": Vector2(-2.4, -1.4), "yaw": 0.0},
	{"k": "sofa", "p": Vector2(2.6, -0.3), "yaw": 180.0},
]
const CLASSIC_ROWS := [0, 0, 1, 2, 2, 1, 0, 0, 1, 2, 2, 1]   # game.gd PATH_ROWS
const CLASSIC_SAFE := 1


## {"seed", "rows", "safe", "cover", "attempt", "fallback", "fails", "m" (validator numbers)}.
func generate(s: int) -> Dictionary:
	if s == 0:
		var c := {"seed": 0, "rows": CLASSIC_ROWS.duplicate(), "safe": CLASSIC_SAFE, "cover": CLASSIC.duplicate(true), "attempt": 0, "fallback": false, "fails": {}}
		c["m"] = measure(c.cover)
		return c
	var out := {"seed": s, "rows": gen_rows(s), "safe": Seeded.new(s, ["gn_safe"]).i(0, 2)}
	var fails := {}
	for att in MAX_ATT:
		var cov := gen_cover(s, att)
		var why := ""
		var m := {}
		if cov.is_empty():
			why = "place"
		else:
			m = measure(cov)
			why = judge(m)
		if why != "":
			fails[why] = int(fails.get(why, 0)) + 1
			continue
		out["cover"] = cov
		out["m"] = m
		out["attempt"] = att
		out["fallback"] = false
		out["fails"] = fails
		return out
	out["cover"] = CLASSIC.duplicate(true)
	out["m"] = measure(out.cover)
	out["attempt"] = MAX_ATT
	out["fallback"] = true
	out["fails"] = fails
	return out


## The hallway's silent path: a random walk over rows 0..2, at most one row per column, at least
## PATH_MIN_STEPS changes, no row held longer than PATH_MAX_RUN, all three rows used. (Rerolls on its stream.)
static func gen_rows(s: int) -> Array:
	for att in 60:
		var r := Seeded.new(s, ["gn_path", att])
		var rows: Array = [r.i(0, 2)]
		for c in range(1, PATH_COLS):
			var prev: int = rows[-1]
			rows.append(clampi(prev + int(r.pick([-1, 0, 1])), 0, 2))
		if rows_ok(rows):
			return rows
	return CLASSIC_ROWS.duplicate()


static func rows_ok(rows: Array) -> bool:
	if rows.size() != PATH_COLS:
		return false
	var steps := 0
	var run := 1
	for c in range(1, rows.size()):
		var d: int = absi(int(rows[c]) - int(rows[c - 1]))
		if d > 1:
			return false
		if d == 1:
			steps += 1
			run = 1
		else:
			run += 1
			if run > PATH_MAX_RUN:
				return false
	return steps >= PATH_MIN_STEPS and rows.has(0) and rows.has(1) and rows.has(2)


## 4..6 pieces (2..4 tall), each on a 0.25 m grid with a quarter-turn facing; a bookcase usually backs onto a
## wall. Empty if they don't fit.
func gen_cover(s: int, att: int) -> Array:
	var r := Seeded.new(s, ["gn_cover", att])
	var n := r.i(4, 6)
	var n_tall := r.i(2, mini(4, n))
	var kinds: Array = []
	var cnt := {}
	for i in n:
		var pool: Array = TALL if i < n_tall else LOW
		var ok: Array = pool.filter(func(k): return int(cnt.get(k, 0)) < int(KINDS[k].max))
		if ok.is_empty():
			ok = TALL.filter(func(k): return int(cnt.get(k, 0)) < int(KINDS[k].max))
		var k: String = r.pick(ok)
		cnt[k] = int(cnt.get(k, 0)) + 1
		kinds.append(k)
	var out: Array = []
	for k in kinds:
		var placed := false
		for t in 40:
			var yaw := float(r.pick([0, 90, 180, 270]))
			var p := Vector2(r.on_grid(-3.5, 3.5, 0.25), r.on_grid(-7.5, 0.5, 0.25))
			if TALL.has(k) and r.chance(BAND_P):   # most tall pieces stand by the door-to-door walk (cover pockets)
				p = Vector2(r.on_grid(-3.25, 3.25, 0.25), r.on_grid(BAND.x, BAND.y, 0.25))
			if k == "bookcase" and r.chance(0.7):   # against a wall, its back to it
				var side := r.i(0, 2)
				var hd: float = KINDS[k].s.z * 0.5 + 0.02
				if side == 0:
					p = Vector2(r.on_grid(-3.2, 3.2, 0.25), INNER.position.y + hd)
					yaw = 0.0
				else:
					p = Vector2((INNER.position.x + hd) if side == 1 else (INNER.end.x - hd), r.on_grid(-7.2, 0.2, 0.25))
					yaw = 90.0 if side == 1 else -90.0
			var c := {"k": k, "p": p, "yaw": yaw}
			if _fits(c, out):
				out.append(c)
				placed = true
				break
		if not placed:
			return []
	return out


## A piece's footprint (x, z) after its quarter turn.
static func foot(c: Dictionary) -> Rect2:
	var s: Vector3 = KINDS[c.k].s
	var sz := Vector2(s.x, s.z) if int(round(absf(float(c.yaw)) / 90.0)) % 2 == 0 else Vector2(s.z, s.x)
	return Rect2(c.p - sz * 0.5, sz)


func _fits(c: Dictionary, placed: Array) -> bool:
	var f := foot(c)
	if not INNER.encloses(f):
		return false
	for k in KEEP:
		if (k as Rect2).intersects(f):
			return false
	for q in placed:
		if foot(q).grow(0.45).intersects(f):   # 0.9 m between pieces: a kid always fits through
			return false
	return true


## The validator grid of the living room with this cover.
func grid(cover: Array):
	var g = Walk.new(GRID, CELL, BODY_R)
	for w in WALLS:
		g.block_rect(w)
	for f in FIXED:
		g.block_rect(f.rect, f.sight)
	for c in cover:
		g.block_rect(foot(c), bool(KINDS[c.k].tall))
	return g


## The numbers validate() judges: {"seen_frac", "expo_m", "route_m", "pockets", "sealed", "doors", "keep", "seen"}.
func measure(cover: Array) -> Dictionary:
	var g = grid(cover)
	var n: int = g.w * g.h
	var m := {"doors": g.all_connected([DOOR_W, DOOR_E, ARCH]), "seen_frac": 0.0, "route_m": 0.0, "expo_m": 0.0, "pockets": 0, "_route": []}
	var dw: PackedInt32Array = g.distances(DOOR_W)
	var sealed := 0   # standing cells of the room nobody can walk to (a nook behind the cover)
	for k in n:
		if dw[k] < 0 and g.walkable(k) and ROOM.has_point(g.cell_center(k)):
			sealed += 1
	m["sealed"] = sealed
	var keep_hit := false
	for c in cover:
		for kr in KEEP:
			keep_hit = keep_hit or (kr as Rect2).intersects(foot(c))
	m["keep"] = keep_hit
	if not bool(m.doors) or int(m.sealed) > 0 or keep_hit:
		return m   # (no point in the sight lines)
	# what she (and Grandpa) see of the room's standing cells: walk.gd sees(), all round (she swivels), SIGHT_RANGE
	var seen := PackedByteArray()
	seen.resize(n)
	var room_free := 0
	var room_seen := 0
	for k in n:
		if not g.walkable(k):
			continue
		var cc: Vector2 = g.cell_center(k)
		if not ROOM.has_point(cc):
			continue
		room_free += 1
		for e in SEATS:
			if cc.distance_to(e) <= SIGHT_RANGE and g.sees(e, cc):
				seen[k] = 1
				room_seen += 1
				break
	m["seen_frac"] = float(room_seen) / maxf(room_free, 1)
	# the safest route (Dijkstra on cell cost 1, + EXPO_W seen)
	var route := _safe_route(g, seen, DOOR_W, DOOR_E)
	var expo := 0
	for k in route:
		expo += seen[k]
	m["route_m"] = route.size() * CELL
	m["expo_m"] = expo * CELL
	# pockets: tall pieces with a shadow (standing cells hidden only because of that piece) by the route
	var pockets := 0
	var eye: Vector2 = SEATS[0]
	for c in cover:
		if not bool(KINDS[c.k].tall):
			continue
		var f := foot(c)
		var near := 0
		for k in n:
			if seen[k] or not g.walkable(k):
				continue
			var p: Vector2 = g.cell_center(k)
			if p.distance_to(eye) > SIGHT_RANGE or not ROOM.has_point(p) or not seg_hits_rect(eye, p, f):
				continue
			for rk in route:
				if g.cell_center(rk).distance_to(p) <= POCKET_R:
					near += 1
					break
		if near >= POCKET_CELLS:
			pockets += 1
	m["pockets"] = pockets
	m["_route"] = route
	m["_seen"] = seen
	return m


## "" if the numbers are fine, else why not.
static func judge(m: Dictionary) -> String:
	if not bool(m.doors):
		return "doors"
	if bool(m.keep):
		return "keep"
	if int(m.sealed) > 0:
		return "sealed"
	if (m._route as Array).is_empty():
		return "no_route"
	if int(m.pockets) < POCKETS_MIN:
		return "pockets"
	if float(m.expo_m) < EXPO_MIN:
		return "too_safe"
	if float(m.expo_m) > EXPO_MAX:
		return "too_exposed"
	if float(m.seen_frac) < SEEN_MIN:
		return "seen_low"
	if float(m.seen_frac) > SEEN_MAX:
		return "seen_high"
	return ""


## Does segment a-b cross rect r (axis-aligned, x z)? (slab test)
static func seg_hits_rect(a: Vector2, b: Vector2, r: Rect2) -> bool:
	var d := b - a
	var t0 := 0.0
	var t1 := 1.0
	for ax in 2:
		var lo: float = r.position[ax]
		var hi: float = r.end[ax]
		if absf(d[ax]) < 1e-9:
			if a[ax] < lo or a[ax] > hi:
				return false
			continue
		var ta: float = (lo - a[ax]) / d[ax]
		var tb: float = (hi - a[ax]) / d[ax]
		t0 = maxf(t0, minf(ta, tb))
		t1 = minf(t1, maxf(ta, tb))
		if t0 > t1:
			return false
	return true


## Cells of the cheapest walk a -> b (4 neighbours; a step costs 1, + EXPO_W into a seen cell). Empty if none.
static func _safe_route(g, seen: PackedByteArray, a: Vector2, b: Vector2) -> Array:
	var s: int = g.free_cell_near(a)
	var t: int = g.free_cell_near(b)
	if s < 0 or t < 0:
		return []
	var n: int = g.w * g.h
	var cost := PackedFloat32Array()
	cost.resize(n)
	cost.fill(INF)
	var prev := PackedInt32Array()
	prev.resize(n)
	prev.fill(-1)
	cost[s] = 0.0
	# (costs are small integers: a bucket queue)
	var buckets := {0: [s]}
	var cur := 0
	var maxb := 0
	while cur <= maxb:
		var lst: Array = buckets.get(cur, [])
		buckets.erase(cur)
		for u in lst:
			if cost[u] < float(cur):
				continue
			if u == t:
				var out: Array = []
				var v: int = t
				while v >= 0:
					out.push_front(v)
					v = prev[v]
				return out
			var ux: int = u % g.w
			for v in [u - 1 if ux > 0 else -1, u + 1 if ux < g.w - 1 else -1, u - g.w, u + g.w]:
				if v < 0 or v >= n or not g.walkable(v):
					continue
				var c: float = cost[u] + 1.0 + (EXPO_W if seen[v] else 0.0)
				if c < cost[v]:
					cost[v] = c
					prev[v] = u
					var bi := int(c)
					if not buckets.has(bi):
						buckets[bi] = []
					(buckets[bi] as Array).append(v)
					maxb = maxi(maxb, bi)
		cur += 1
	return []


## For the bots: the living-room walk from the bedroom door to the kitchen door, about 1 m apart (x, z).
func bot_route(cover: Array) -> Array:
	var g = grid(cover)
	var pts: Array = []
	var p: PackedVector2Array = g.path(Vector2(-3.6, -4.25), Vector2(3.6, -4.25))
	for i in p.size():
		if i % 4 == 0 or i == p.size() - 1:
			pts.append(p[i])
	return pts
