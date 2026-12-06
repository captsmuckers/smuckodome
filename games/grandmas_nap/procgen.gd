extends RefCounted
## GRANDMA'S NAP: a procedural house per match (docs/designs/procgen.md, "Grandma's Nap").
## The host picks a seed (LevelSeed, prefix "gn"), every peer builds the same house from it in build_static
## (game.gd _build_level). Seed 0 = the classic house.
##
## The house (2026-12-05 playtest: "the map is too small for this to be a challenge"; it was 22 x 12 m, three
## rooms): 37 x 12 m, five rooms in a row along a hallway, the kids' FORT at one end and the cookie jar at the
## other, so every trip crosses Grandma's living room or creeps down the long hallway:
##   BEDROOM (the fort) | PLAYROOM | LIVING ROOM (Grandma) | DINING ROOM | KITCHEN (the jar)
##   ================================ HALLWAY (creaky boards; Grandpa at the far end) =========================
## The walls (wall_rects), Grandma's SEATS, the jar, the fort and the sight constants never change. The living
## room's side doors are 2.5 m wide, so from her chair she sees into the playroom and the dining room too.
## What a seed changes:
##  - the hallway's silent path (PATH_ROWS): a random walk over the 3 rows, at most one row of change per
##    column (the classic shape rule: where it steps, both cells are silent);
##  - which of the 3 kitchen creak columns in front of the jar is the silent one;
##  - the cover in the living room (4..6 pieces), the playroom (2..4) and the dining room (2..3): grandfather
##    clock, bookcase, potted plant (tall: they hide you), sofa, side table, toy chest (low: they only block
##    walking), where they stand and which way they face.
## validate() (walk.gd on the whole house, cell CELL):
##  - Grandma's (and Grandpa's) sight: walk.gd sees() from each SEAT, all round (she swivels), SIGHT_RANGE;
##  - the living room's cover route: the safest walk (Dijkstra, a seen cell costs EXPO_W) from its west door
##    to its east door. Its exposed metres must be in [EXPO_MIN, EXPO_MAX] (too safe / too exposed), it must
##    pass POCKETS_MIN cover pockets (a tall piece whose shadow has POCKET_CELLS standing cells within
##    POCKET_R of the route), and the share of the living room she sees must be in [SEEN_MIN, SEEN_MAX];
##  - no cover in a doorway, on Grandma's chair, the lamp, the cat's spot, the TV, the dining table, the toys;
##    no free cell of the house sealed off; the fort, the jar, every door and the arch connect.
## The thresholds come from the classic house (the gn_procgen lab prints its numbers): see the constants.
## A failure rerolls the cover (attempt + 1); MAX_ATT failures: the classic cover (the hallway / kitchen draws
## stay). Lab gn_procgen: 200 seeds + determinism; gn_seed_net: host, client and late joiner agree.

const Seeded = preload("res://scripts/procgen/seeded.gd")
const Walk = preload("res://scripts/procgen/walk.gd")

const MAX_ATT := 40
const CELL := 0.25
const BODY_R := 0.3
const SIGHT_RANGE := 12.0      # game.gd SIGHT_RANGE
const SEATS := [Vector2(0, -1.5), Vector2(17.0, 2.5)]   # game.gd SEATS (x, z)
const EXPO_W := 4.0            # Dijkstra: a seen cell costs this much more than a hidden one
const POCKET_R := 1.0
const POCKET_CELLS := 4        # 0.25 m2 of standing room in a piece's shadow
const BAND := Vector2(-5.75, -2.75)   # z range by the cover route (the doors are at z -4.25)
const BAND_P := 0.75
# Calibrated on the classic house (gn_procgen prints it).
const POCKETS_MIN := 2
const EXPO_MIN := 3.0          # less: walking past Grandma is nearly free (too safe)
const EXPO_MAX := 8.0          # more: no way across without a long dash in the open (too exposed)
const SEEN_MIN := 0.78         # she sees less of the room: too many hiding places
const SEEN_MAX := 0.95         # more: the room is bare

const PATH_COLS := 12
const PATH_MIN_STEPS := 4      # the silent path changes row at least this often...
const PATH_MAX_RUN := 3        # ...stays on one row at most this many columns

# ------------------------------------------------------------------ the house (game.gd builds from these)
const HOUSE := Rect2(-19.0, -8.0, 37.0, 12.0)   # x -19..18, z -8..4
const ROOM_Z := Vector2(-8.0, 1.0)              # the rooms' z range; the hallway is z 1..4
const ROOM_X := [-19.0, -11.0, -4.0, 4.0, 11.0, 18.0]   # bedroom | playroom | living | dining | kitchen
const SIDE_DOOR := Vector2(-5.0, -3.5)          # z range of the doors between rooms...
const WIDE_DOOR := Vector2(-5.5, -3.0)          # ...and of the living room's two (wide: she sees through)
const HALL_GAPS := [[-16.0, -14.5], [-9.0, -7.5], [-1.0, 1.0], [5.0, 6.5], [13.0, 14.5]]   # x ranges in the z = 1 wall (-1..1: the arch)
const ARCH_POSTS := [Rect2(-1.18, 0.85, 0.18, 0.3), Rect2(1.0, 0.85, 0.18, 0.3)]

## The living room (x -4..4, z -8..1): Grandma's room. The sight numbers are measured here.
const ROOM := Rect2(-4.0, -8.0, 8.0, 9.0)
const GRID := Rect2(-19.5, -8.5, 38.0, 13.0)    # the validator grid: the whole house
## Fixed things that block walking (and sight where "sight"): the TV cabinet, Grandma's recliner, the beds,
## the fort's posts, the bedroom bookcase, the dining table and chairs, the hutch, the kitchen counter, stove,
## fridge, Grandpa's recliner (game.gd _build_*).
const FIXED := [
	{"rect": Rect2(-0.8, -7.85, 1.6, 0.5), "sight": false}, {"rect": Rect2(-0.5, -2.0, 1.0, 1.0), "sight": false},
	{"rect": Rect2(-12.5, -8.0, 1.0, 2.0), "sight": false}, {"rect": Rect2(-18.9, -2.0, 1.0, 2.0), "sight": false},
	{"rect": Rect2(-11.65, -1.2, 0.5, 1.4), "sight": true}, {"rect": Rect2(-4.85, -6.85, 0.5, 0.5), "sight": false},
	{"rect": Rect2(6.2, -3.0, 1.6, 1.0), "sight": false}, {"rect": Rect2(5.65, -2.75, 0.5, 0.5), "sight": false},
	{"rect": Rect2(7.85, -2.75, 0.5, 0.5), "sight": false}, {"rect": Rect2(6.8, -7.85, 1.4, 0.5), "sight": true},
	{"rect": Rect2(14.0, -8.0, 4.0, 1.2), "sight": false}, {"rect": Rect2(12.95, -7.85, 0.9, 0.8), "sight": false},
	{"rect": Rect2(17.05, -5.8, 0.8, 0.8), "sight": true}, {"rect": Rect2(16.5, 2.0, 1.0, 1.0), "sight": false},
]
const FORT := Rect2(-17.0, -7.0, 3.0, 3.0)      # game.gd FORT_LO / FORT_HI
const FORT_C := Vector2(-15.5, -5.5)
const JAR_FRONT := Vector2(16.75, -6.2)
## Rooms with procedural cover: the area cover stays in, how many pieces, which kinds, what it keeps clear.
const COVER_ROOMS := [
	{"id": "living", "inner": Rect2(-3.9, -7.9, 7.8, 8.8), "n": [4, 6], "tall": [2, 4], "kinds": ["clock", "bookcase", "plant", "sofa", "table"],
		"keep": [Rect2(-4.0, -5.8, 0.9, 3.1), Rect2(3.1, -5.8, 0.9, 3.1), Rect2(-1.5, -0.7, 3.0, 1.7), Rect2(-1.3, -2.9, 2.6, 2.6),
			Rect2(-2.1, -1.7, 1.0, 1.0), Rect2(-0.5, -4.0, 1.0, 1.0), Rect2(-1.0, -8.0, 2.0, 1.0)]},
	{"id": "play", "inner": Rect2(-10.9, -7.9, 6.8, 8.8), "n": [2, 4], "tall": [1, 2], "kinds": ["bookcase", "plant", "clock", "toybox", "table"],
		"keep": [Rect2(-11.0, -5.4, 0.9, 2.3), Rect2(-4.9, -5.8, 0.9, 3.1), Rect2(-9.4, -0.6, 2.3, 1.6), Rect2(-5.1, -7.0, 1.0, 1.0),
			Rect2(-8.4, -6.0, 0.8, 0.8), Rect2(-6.4, -5.0, 0.8, 0.8), Rect2(-10.0, -3.4, 0.8, 0.8)]},   # (doors, hallway door, the vase's table, the toys)
	{"id": "dining", "inner": Rect2(4.1, -7.9, 6.8, 8.8), "n": [2, 3], "tall": [1, 2], "kinds": ["clock", "plant", "bookcase", "table"],
		"keep": [Rect2(4.0, -5.8, 0.9, 3.1), Rect2(10.1, -5.4, 0.9, 2.3), Rect2(4.6, -0.6, 2.3, 1.6), Rect2(5.2, -3.6, 3.6, 2.2), Rect2(6.6, -8.0, 1.8, 1.0)]},
]
const DOOR_W := Vector2(-4.4, -4.25)   # the living room's west door (from the playroom)
const DOOR_E := Vector2(4.4, -4.25)    # its east door (to the dining room)
const ARCH := Vector2(0.0, 0.6)
## Points that must all connect: the fort, the jar, every room door, the hallway doors, the arch.
const LINKS := [Vector2(-15.5, -5.5), Vector2(16.75, -6.2), Vector2(-11.6, -4.25), Vector2(-10.4, -4.25), Vector2(-4.4, -4.25),
	Vector2(4.4, -4.25), Vector2(10.4, -4.25), Vector2(11.6, -4.25), Vector2(0.0, 0.6), Vector2(0.0, 2.5),
	Vector2(-15.25, 0.4), Vector2(-15.25, 2.5), Vector2(-8.25, 0.4), Vector2(5.75, 0.4), Vector2(13.75, 0.4), Vector2(13.75, 2.5)]
## Cover kinds: footprint (x, z at yaw 0), height, tall (hides you), the most of it in a room.
const KINDS := {
	"clock": {"s": Vector3(0.7, 2.2, 0.5), "tall": true, "max": 2},
	"bookcase": {"s": Vector3(1.4, 2.0, 0.5), "tall": true, "max": 2},
	"plant": {"s": Vector3(0.6, 1.9, 0.6), "tall": true, "max": 2},
	"sofa": {"s": Vector3(2.0, 0.8, 0.8), "tall": false, "max": 1},
	"table": {"s": Vector3(0.5, 0.55, 0.5), "tall": false, "max": 2},
	"toybox": {"s": Vector3(1.0, 0.6, 0.6), "tall": false, "max": 2},
}
const TALL := ["clock", "bookcase", "plant"]
## The classic cover: {k, p (x, z), yaw (degrees), r (room id)}. The living room's is the old classic one.
const CLASSIC := [
	{"k": "clock", "p": Vector2(-2.6, -4.2), "yaw": 0.0, "r": "living"}, {"k": "bookcase", "p": Vector2(2.6, -6.6), "yaw": 0.0, "r": "living"},
	{"k": "plant", "p": Vector2(2.3, -3.0), "yaw": 0.0, "r": "living"}, {"k": "table", "p": Vector2(-2.4, -1.4), "yaw": 0.0, "r": "living"},
	{"k": "sofa", "p": Vector2(2.6, -0.3), "yaw": 180.0, "r": "living"},
	{"k": "bookcase", "p": Vector2(-8.6, -7.6), "yaw": 0.0, "r": "play"}, {"k": "toybox", "p": Vector2(-6.4, -7.55), "yaw": 0.0, "r": "play"},
	{"k": "plant", "p": Vector2(-6.8, -2.2), "yaw": 0.0, "r": "play"},
	{"k": "clock", "p": Vector2(9.6, -7.6), "yaw": 0.0, "r": "dining"}, {"k": "plant", "p": Vector2(5.0, -6.9), "yaw": 0.0, "r": "dining"},
]
const CLASSIC_ROWS := [0, 0, 1, 2, 2, 1, 0, 0, 1, 2, 2, 1]   # game.gd PATH_ROWS
const CLASSIC_SAFE := 1


## The house's walls as Rect2 (x, z), 0.2 m thick: outer walls, the room walls with their doors, the
## hallway wall with its doors and the arch posts. game.gd builds exactly these.
static func wall_rects() -> Array:
	var out: Array = [Rect2(HOUSE.position.x - 0.1, HOUSE.position.y - 0.1, HOUSE.size.x + 0.2, 0.2),
		Rect2(HOUSE.position.x - 0.1, HOUSE.end.y - 0.1, HOUSE.size.x + 0.2, 0.2),
		Rect2(HOUSE.position.x - 0.1, HOUSE.position.y, 0.2, HOUSE.size.y), Rect2(HOUSE.end.x - 0.1, HOUSE.position.y, 0.2, HOUSE.size.y)]
	for i in range(1, ROOM_X.size() - 1):
		var x: float = ROOM_X[i]
		var d: Vector2 = WIDE_DOOR if absf(x) < 5.0 else SIDE_DOOR
		out.append(Rect2(x - 0.1, ROOM_Z.x, 0.2, d.x - ROOM_Z.x))
		out.append(Rect2(x - 0.1, d.y, 0.2, ROOM_Z.y - d.y))
	var x0: float = HOUSE.position.x
	for g in HALL_GAPS:
		out.append(Rect2(x0, ROOM_Z.y - 0.1, float(g[0]) - x0, 0.2))
		x0 = g[1]
	out.append(Rect2(x0, ROOM_Z.y - 0.1, HOUSE.end.x - x0, 0.2))
	out.append_array(ARCH_POSTS)
	return out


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


## Each cover room's pieces, on a 0.25 m grid with a quarter-turn facing; a bookcase usually backs onto a
## wall; most tall living-room pieces stand by the door-to-door walk. Empty if they don't fit. (The living
## room draws first on its own stream, so its cover is what the old 3-room house drew for this seed.)
func gen_cover(s: int, att: int) -> Array:
	var out: Array = []
	for room in COVER_ROOMS:
		var rid: String = room["id"]
		var r := Seeded.new(s, ["gn_cover", att] if rid == "living" else ["gn_cover_" + rid, att])
		var n := r.i(int(room["n"][0]), int(room["n"][1]))
		var n_tall := r.i(int(room["tall"][0]), mini(int(room["tall"][1]), n))
		var allowed: Array = room["kinds"]
		var kinds: Array = []
		var cnt := {}
		for i in n:
			var pool: Array = allowed.filter(func(k): return TALL.has(k) == (i < n_tall))
			var ok: Array = pool.filter(func(k): return int(cnt.get(k, 0)) < int(KINDS[k].max))
			if ok.is_empty():
				ok = allowed.filter(func(k): return TALL.has(k) and int(cnt.get(k, 0)) < int(KINDS[k].max))
			var k: String = r.pick(ok)
			cnt[k] = int(cnt.get(k, 0)) + 1
			kinds.append(k)
		var inner: Rect2 = room["inner"]
		for k in kinds:
			var placed := false
			for t in 40:
				var yaw := float(r.pick([0, 90, 180, 270]))
				var p := Vector2(r.on_grid(inner.position.x + 0.4, inner.end.x - 0.4, 0.25), r.on_grid(inner.position.y + 0.4, inner.end.y - 0.4, 0.25))
				if rid == "living" and TALL.has(k) and r.chance(BAND_P):   # by the door-to-door walk (cover pockets)
					p = Vector2(r.on_grid(-3.25, 3.25, 0.25), r.on_grid(BAND.x, BAND.y, 0.25))
				if k == "bookcase" and r.chance(0.7):   # against a wall, its back to it
					var side := r.i(0, 2)
					var hd: float = KINDS[k].s.z * 0.5 + 0.02
					if side == 0:
						p = Vector2(r.on_grid(inner.position.x + 0.8, inner.end.x - 0.8, 0.25), inner.position.y + hd)
						yaw = 0.0
					else:
						p = Vector2((inner.position.x + hd) if side == 1 else (inner.end.x - hd), r.on_grid(inner.position.y + 0.7, inner.end.y - 0.7, 0.25))
						yaw = 90.0 if side == 1 else -90.0
				var c := {"k": k, "p": p, "yaw": yaw, "r": rid}
				if _fits(c, room, out):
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


static func room_def(rid: String) -> Dictionary:
	for r in COVER_ROOMS:
		if r["id"] == rid:
			return r
	return COVER_ROOMS[0]


func _fits(c: Dictionary, room: Dictionary, placed: Array) -> bool:
	var f := foot(c)
	if not (room["inner"] as Rect2).encloses(f):
		return false
	for k in room["keep"]:
		if (k as Rect2).intersects(f):
			return false
	for fx in FIXED:
		if (fx.rect as Rect2).grow(0.45).intersects(f):
			return false
	for q in placed:
		if foot(q).grow(0.45).intersects(f):   # 0.9 m between pieces: a kid always fits through
			return false
	return true


## The validator grid of the house with this cover.
func grid(cover: Array):
	var g = Walk.new(GRID, CELL, BODY_R)
	for w in wall_rects():
		g.block_rect(w)
	for f in FIXED:
		g.block_rect(f.rect, f.sight)
	for c in cover:
		g.block_rect(foot(c), bool(KINDS[c.k].tall))
	return g


## What she (or Grandpa) sees from her chair, per cell, computed when first asked (-1 unknown, 0, 1).
class Sight:
	var g
	var seen: PackedInt32Array
	func _init(grid_) -> void:
		g = grid_
		seen = PackedInt32Array()
		seen.resize(g.w * g.h)
		seen.fill(-1)
	func at(k: int) -> int:
		if seen[k] < 0:
			var cc: Vector2 = g.cell_center(k)
			seen[k] = 0
			for e in SEATS:
				if cc.distance_to(e) <= SIGHT_RANGE and g.sees(e, cc):
					seen[k] = 1
					break
		return seen[k]


## The numbers validate() judges: {"seen_frac", "expo_m", "route_m", "pockets", "sealed", "doors", "keep"};
## `full`: also the safest whole trip, fort -> jar ("trip_m", "trip_expo_m"; the lab reports it).
func measure(cover: Array, full := false) -> Dictionary:
	var g = grid(cover)
	var n: int = g.w * g.h
	var m := {"doors": g.all_connected(LINKS), "seen_frac": 0.0, "route_m": 0.0, "expo_m": 0.0, "pockets": 0, "_route": []}
	var dw: PackedInt32Array = g.distances(FORT_C)
	var sealed := 0   # standing cells of the house nobody can walk to (a nook behind the cover)
	for k in n:
		if dw[k] < 0 and g.walkable(k) and HOUSE.has_point(g.cell_center(k)):
			sealed += 1
	m["sealed"] = sealed
	var keep_hit := false
	for c in cover:
		for kr in room_def(str(c.get("r", "living")))["keep"]:
			keep_hit = keep_hit or (kr as Rect2).intersects(foot(c))
	m["keep"] = keep_hit
	if not bool(m.doors) or int(m.sealed) > 0 or keep_hit:
		return m   # (no point in the sight lines)
	var sight := Sight.new(g)
	# what she (and Grandpa) see of the living room's standing cells: walk.gd sees(), all round, SIGHT_RANGE
	var room_cells: Array = []   # the living room's standing cells
	var room_seen := 0
	for k in n:
		if not g.walkable(k) or not ROOM.has_point(g.cell_center(k)):
			continue
		room_cells.append(k)
		room_seen += sight.at(k)
	var room_free := room_cells.size()
	m["seen_frac"] = float(room_seen) / maxf(room_free, 1)
	# the safest route through her room (Dijkstra on cell cost 1, + EXPO_W seen)
	var route := _safe_route(g, sight, DOOR_W, DOOR_E)
	var expo := 0
	for k in route:
		expo += sight.at(k)
	m["route_m"] = route.size() * CELL
	m["expo_m"] = expo * CELL
	# pockets: tall living-room pieces with a shadow (standing cells hidden only because of that piece) by the route
	var pockets := 0
	var eye: Vector2 = SEATS[0]
	for c in cover:
		if not bool(KINDS[c.k].tall) or str(c.get("r", "living")) != "living":
			continue
		var f := foot(c)
		var near := 0
		for k in room_cells:
			var p: Vector2 = g.cell_center(k)
			if p.distance_to(eye) > SIGHT_RANGE or sight.at(k) or not seg_hits_rect(eye, p, f):
				continue
			for rk in route:
				if g.cell_center(rk).distance_to(p) <= POCKET_R:
					near += 1
					break
		if near >= POCKET_CELLS:
			pockets += 1
	m["pockets"] = pockets
	m["_route"] = route
	if full:
		var trip := _safe_route(g, sight, FORT_C, JAR_FRONT)
		var te := 0
		for k in trip:
			te += sight.at(k)
		m["trip_m"] = trip.size() * CELL
		m["trip_expo_m"] = te * CELL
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
static func _safe_route(g, sight, a: Vector2, b: Vector2) -> Array:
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
				var c: float = cost[u] + 1.0 + (EXPO_W if sight.at(v) else 0.0)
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


## For the bots: the walk through the rooms from the playroom's west door to the dining room's east door
## (playroom, living room, dining room), about 1 m apart (x, z).
func bot_route(cover: Array) -> Array:
	var g = grid(cover)
	var pts: Array = []
	var p: PackedVector2Array = g.path(Vector2(-10.4, -4.25), Vector2(10.4, -4.25))
	for i in p.size():
		if i % 4 == 0 or i == p.size() - 1:
			pts.append(p[i])
	return pts
