extends RefCounted
## JUST A LAMP: a fresh house every round (docs/designs/procgen.md, "Just a Lamp").
## The shell never changes (outer walls, the front doors, the bathroom, the counters, the driveway, the yard).
## Everything else is the round's PLAN + its scenery. The server generates and validates; the plan (a few
## ints: CLASSIC_PLAN's shape) goes to clients in the mode's state packet and every peer builds the same
## "dressing" (floors, walls, big furniture: game.gd _build_dressing). The scenery is entities. Seed 0 = the
## classic house.
##
## The plan (2026-12-05 playtest: "I didn't notice a different house per round"; the old generator only
## nudged the small props):
##  - GROUPS: the big furniture moves as a set: the living room (TV cabinet + sofa + rug), the kitchen table,
##    the patio table (their chairs and the TV on the cabinet go with them), the car. Each picks one of its
##    options (option 0 = classic); a generated round moves each with GROUP_P.
##  - DOOR_Z: where the doorway in each inner wall (living | kitchen | garage) is: back, middle (classic), front.
##  - Colours: carpet, kitchen floor and walls (game.gd CARPETS / TILES / WALLS_C).
## How the scenery is made (generate):
##  1. LAYOUT is split into clusters once (same kind, same room, chained within LINK m). A cluster is
##     "top" (on a counter / cabinet), "table" (chairs round a table), "wall" (every member within WALL_D of
##     one wall line) or "free". Top and table clusters ride with their group (or stay put).
##  2. Swap: a cluster may turn into another kind of the same footprint FAMILY that SUITS its room
##     (lamp <-> plant <-> speaker, box <-> bucket <-> bin). A cluster stays one kind, so a prop still has
##     look-alikes to hide next to (bot props need 2+). A swap never takes a kind below MIN_COPIES or out
##     of every room that suits it.
##  3. Count: each region (living, bath, kitchen, garage, patio, yard) gets round(n * U(1 - COUNT_VAR,
##     1 + COUNT_VAR)) pieces: members come off the end of big clusters (or singles), new ones go on the end
##     of a cluster, one step further along it.
##  4. Place: wall clusters slide along their wall, free ones jitter; with RELOC_P (or when they no longer
##     fit, e.g. the sofa stands there now) a cluster MOVES: to another wall (or, free ones, anywhere) of its
##     room, or with MOVE_ROOM_P of another room that suits its kind, turned to face the room. A cluster that
##     fits nowhere is dropped if the kinds allow it. A piece must stay in its room, overlap no wall, fixture
##     or other piece (2D boxes, exact for turns) and keep out of the doorways, the hunter's driveway corner
##     and the props' start rows.
##  5. validate(): every kind has MIN_COPIES and one in a suiting room; the total is within TOTAL_VAR of
##     LAYOUT's; at least SPOTS_MIN of the classic house's hiding spots (a piece with 2+ look-alikes within
##     SPOT_R: what bot props look for); walk.gd proves every door (this plan's inner doorways too), WANDER
##     point, the count spots and the ball pile connect, and that a hunter can walk up to every piece.
##     A failure rerolls the whole house (plan and scenery, attempt + 1); MAX_ATT failures: the classic house.
## Lab: ph_procgen (200 seeds, validator + determinism + how different the houses are). Sweep:
## tools/seed_sweep.py --mode=prop_hunt --labs=ph_match.

const Seeded = preload("res://scripts/procgen/seeded.gd")
const Walk = preload("res://scripts/procgen/walk.gd")

enum { CHAIR, LAMP, TOILET, BIN, PLANT, BOX, FRIDGE, STOVE, WASHER, TV, SPEAKER, BARREL, BUCKET, CONE, TIRE, GNOME, GRILL, LOUNGER, MICROWAVE }
const N_KINDS := 19

const MAX_ATT := 16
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
const RELOC_P := 0.35      # a wall / free cluster moves to another wall or spot (always if it no longer fits)
const MOVE_ROOM_P := 0.3   # ...and then to another room that suits its kind
const RELOC_TRIES := 24
const GROUP_P := 0.8       # a generated round moves each furniture group with this chance
const DOOR_P := 0.6        # ...and each inner doorway
const SPOT_R := 3.5        # find_slot (game.gd): a hiding spot is next to a piece with 2+ look-alikes this close
const SPOTS_MIN := 0.7     # of the classic house's count
const REACH_R := 1.6       # m: a hunter grabs a piece from a cell he can walk to this close (player.gd reach ~2 m)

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
## Nothing new goes here (a piece at its LAYOUT spot may stay): the front doorways, the bathroom door, the
## hunter's driveway corner (count spots + ball pile), the props' start rows (_prop_spot). The inner doorways move: keep_strict.
const KEEP := [
	Rect2(-13.5, ZF - 1.2, 3.0, 2.4), Rect2(-3.5, ZF - 1.2, 3.0, 2.4), Rect2(6.5, ZF - 1.2, 7.0, 2.4),
	Rect2(-14.9, -10.3, 2.2, 2.6),
	Rect2(7.0, 8.6, 6.5, 4.0), Rect2(-4.6, 4.6, 9.2, 4.4),
]
## Wall lines a cluster can slide along: [axis (0: along x at z = at, 1: along z at x = at), at, lo, hi].
const LINES := [
	[0, ZB, X0, X1], [1, X0, ZB, ZF], [1, X1, ZB, ZF], [1, -7.0, ZB, ZF], [1, 3.0, ZB, ZF],
	[0, -9.0, X0, -13.0], [1, -13.0, ZB, -9.0], [0, ZF, X0, X1],
	[1, X0, ZF, ZY], [1, X1, ZF, ZY], [0, ZY, X0, X1],
]

## Furniture groups: FIXTURES indices that move together, the classic pivot and the options [x, z, turn deg]
## (option 0 = classic; quarter turns, so the fixtures stay axis-aligned boxes).
const GROUPS := [
	{"id": "living", "fix": [0, 1], "pivot": Vector2(-12.0, -9.6),
		"opts": [[-12.0, -9.6, 0.0], [-10.3, -4.0, -90.0], [-13.7, -6.0, 90.0], [-9.0, -4.4, 180.0]]},
	{"id": "ktable", "fix": [6], "pivot": Vector2(-2.0, -6.5),
		"opts": [[-2.0, -6.5, 0.0], [-4.4, -4.2, 0.0], [-0.2, -4.4, 90.0], [-2.0, -9.4, 0.0], [-4.6, -8.8, 90.0]]},
	{"id": "ptable", "fix": [10], "pivot": Vector2(-6.0, 1.7),
		"opts": [[-6.0, 1.7, 0.0], [-2.2, 2.6, 0.0], [-10.6, 1.9, 0.0]]},
	{"id": "car", "fix": [8], "pivot": Vector2(11.5, -7.2),
		"opts": [[11.5, -7.2, 0.0], [8.8, -7.4, 0.0], [13.4, -6.2, 0.0], [10.6, -5.6, 90.0]]},
]
## The inner walls (x) and where their 2 m doorway can be (z of its middle; index 1 = classic).
const INNER_X := [-7.0, 3.0]
const DOOR_Z := [-10.4, -7.0, -3.6]
const DOOR_W := 2.0
const N_CARPET := 5        # game.gd CARPETS, TILES, WALLS_C
const N_TILE := 4
const N_WALL := 5
## Room rects (x, z) for "anywhere in this room" (room_of() decides; the bathroom is cut out of living).
const ROOM_RECTS := {
	"living": Rect2(X0, ZB, 10.0, ZF - ZB), "bath": Rect2(X0, ZB, 4.0, 4.0), "kitchen": Rect2(-7.0, ZB, 10.0, ZF - ZB),
	"garage": Rect2(3.0, ZB, 14.0, ZF - ZB), "yard": Rect2(X0, ZF, X1 - X0, ZY - ZF),
}
## A plan: [one option per group..., one DOOR_Z index per inner wall..., carpet, tile, wall colour].
const CLASSIC_PLAN := [0, 0, 0, 0, 1, 1, 0, 0, 0]
const P_DOOR := 4          # where the door indices start in a plan
const P_COLOR := 6         # ...and the colours

var classic: Array = []     # LAYOUT rows, normalised to [k, x, z, yaw, base_y]
var sizes: Array = []       # kind -> Vector2(size x, size z)
var clusters: Array = []    # [{"m": [row indices], "mode": "top"|"table"|"wall"|"free", "line": int}]
var walk_points: Array = [] # must all connect (validate), besides this plan's inner doorways
var cell := 0.25            # validator grid
var spots_classic := 0      # hiding spots in LAYOUT (validate wants SPOTS_MIN of it)
# the plan in use (_use_plan): its fixtures, walls, strict keep-out rects (the inner doorways), points that connect
var fixtures: Array = FIXTURES
var walls: Array = WALLS
var keep_strict: Array = []
var points: Array = []


## layout = game.gd LAYOUT, kinds = game.gd KINDS (sizes), points = what must connect (doors, WANDER...).
func _init(layout: Array, kinds: Array, pts: Array) -> void:
	for row in layout:
		classic.append([int(row[0]), float(row[1]), float(row[2]), float(row[3]), float(row[4]) if row.size() > 4 else 0.0])
	for kd in kinds:
		var s: Vector3 = kd["size"]
		sizes.append(Vector2(s.x, s.z))
	walk_points = pts
	_index_homes()
	_make_clusters()
	spots_classic = count_spots(classic)
	_use_plan(CLASSIC_PLAN)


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
		# top / table clusters ride with the group of the fixture they stand on / round
		c["group"] = -1
		var p0 := Vector2(classic[m[0]][1], classic[m[0]][2])
		for gi in GROUPS.size():
			for fi in GROUPS[gi]["fix"]:
				var f: Array = FIXTURES[fi]
				var r := Rect2(f[0] - f[2] * 0.5, f[1] - f[3] * 0.5, f[2], f[3])
				if mode == "top" and r.has_point(p0) or mode == "table" and r.grow(1.6).has_point(p0):
					c["group"] = gi


static func _root(parent: Array, i: int) -> int:
	while int(parent[i]) != i:
		i = parent[i]
	return i


# ================================================================== the plan (every peer builds it)

## A generated round's plan (see CLASSIC_PLAN): each doorway moved with DOOR_P, then each group with
## GROUP_P to one of its options that fits (group_fits: with the doorways and the groups before it), random
## colours. Empty if a group fits nowhere, not even at home (the attempt rerolls).
func gen_plan(s: int, att: int) -> Array:
	var r := Seeded.new(s, ["ph_plan", att])
	var out: Array = []
	for g in GROUPS:
		out.append(0)
	for k in INNER_X.size():
		out.append(r.pick([0, 2]) if r.chance(DOOR_P) else 1)
	out.append(r.i(0, N_CARPET - 1))
	out.append(r.i(0, N_TILE - 1))
	out.append(r.i(0, N_WALL - 1))
	_use_plan(out)   # (the doorways: keep_strict, walls)
	var taken: Array = []   # [centre, half, yaw] of the groups placed so far
	for gi in GROUPS.size():
		var n: int = (GROUPS[gi]["opts"] as Array).size()
		var order: Array = r.shuffled(range(1, n)) if r.chance(GROUP_P) else []
		order.append(0)
		var ok := false
		for o in order:
			out[gi] = o
			var fp := group_foot(out, gi)
			if group_fits(fp, taken, o == 0):
				taken.append_array(fp)
				ok = true
				break
		if not ok:
			return []
	return out


## Group gi's footprint in this plan: its fixtures and the pieces that ride with it, as [centre, half, yaw, room].
func group_foot(plan: Array, gi: int) -> Array:
	var out: Array = []
	var xf := group_xf(plan, gi)
	var fx := plan_fixtures(plan)
	for fi in GROUPS[gi]["fix"]:
		var f: Array = fx[fi]
		var c0: Array = FIXTURES[fi]
		out.append([Vector2(f[0], f[1]), Vector2(f[2], f[3]) * 0.5, 0.0, room_of(c0[0], c0[1])])
	for c in clusters:
		if int(c.group) != gi or c.mode == "top":
			continue
		for i in c.m:
			var row: Array = classic[i]
			var q := move_pt(xf, Vector2(row[1], row[2]))
			out.append([q, sizes[int(row[0])] * 0.5, deg_to_rad(float(row[3]) + float(xf[2])), room_of(row[1], row[2])])
	return out


## Does a group's footprint stand clear: in its room, off the walls, doorways, keep-out zones, the fixtures
## that never move and the groups already placed? `home`: the classic spot (LAYOUT's own quirks, like the TV
## cabinet's corner in the bathroom wall, are allowed: no wall / KEEP checks; the moved doorways still count).
func group_fits(fp: Array, taken: Array, home := false) -> bool:
	var moving: Array = []
	for g in GROUPS:
		moving.append_array(g["fix"])
	for a in fp:
		var p: Vector2 = a[0]
		if room_of(p.x, p.y) != a[3] or p.x < X0 + 0.2 or p.x > X1 - 0.2 or p.y < ZB + 0.2 or p.y > ZY - 0.2:
			return false
		for w in walls:
			if not home and obb_overlap(p, a[1], a[2], (w as Rect2).get_center(), (w as Rect2).size * 0.5, 0.0, WALL_GAP):
				return false
		for r in keep_strict + ([] if home else KEEP):
			if obb_overlap(p, a[1], a[2], (r as Rect2).get_center(), (r as Rect2).size * 0.5, 0.0, 0.0):
				return false
		for fi in FIXTURES.size():
			if moving.has(fi):
				continue
			var f: Array = FIXTURES[fi]
			if obb_overlap(p, a[1], a[2], Vector2(f[0], f[1]), Vector2(f[2], f[3]) * 0.5, 0.0, GAP):
				return false
		for b in taken:
			if obb_overlap(p, a[1], a[2], b[0], b[1], b[2], GAP):
				return false
	return true


## Is this a plan a client can build (the right length, every index in range)?
static func plan_ok(plan) -> bool:
	if not (plan is Array) or (plan as Array).size() != CLASSIC_PLAN.size():
		return false
	for gi in GROUPS.size():
		if int(plan[gi]) < 0 or int(plan[gi]) >= (GROUPS[gi]["opts"] as Array).size():
			return false
	for k in INNER_X.size():
		if int(plan[P_DOOR + k]) < 0 or int(plan[P_DOOR + k]) >= DOOR_Z.size():
			return false
	return int(plan[P_COLOR]) in range(N_CARPET) and int(plan[P_COLOR + 1]) in range(N_TILE) and int(plan[P_COLOR + 2]) in range(N_WALL)


## Where group gi's classic point p (x, z) goes in this plan, and how much it turns (degrees).
static func group_xf(plan: Array, gi: int) -> Array:
	var g: Dictionary = GROUPS[gi]
	var o: Array = g["opts"][int(plan[gi])]
	return [g["pivot"], Vector2(o[0], o[1]), float(o[2])]


static func move_pt(xf: Array, p: Vector2) -> Vector2:
	var d: Vector2 = p - xf[0]
	var v := Vector3(d.x, 0, d.y).rotated(Vector3.UP, deg_to_rad(float(xf[2])))
	return (xf[1] as Vector2) + Vector2(v.x, v.z)


## This plan's fixtures [x, z, size x, size z] (FIXTURES with the groups moved; quarter turns swap the sizes).
static func plan_fixtures(plan: Array) -> Array:
	var out: Array = FIXTURES.duplicate(true)
	for gi in GROUPS.size():
		if int(plan[gi]) == 0:
			continue
		var xf := group_xf(plan, gi)
		var quarter := int(round(absf(float(xf[2])) / 90.0)) % 2 == 1
		for fi in GROUPS[gi]["fix"]:
			var f: Array = FIXTURES[fi]
			var c := move_pt(xf, Vector2(f[0], f[1]))
			out[fi] = [c.x, c.y, f[3] if quarter else f[2], f[2] if quarter else f[3]]
	return out


## The z ranges of the inner walls' solid parts: [[x, z0, z1]...] (two per inner wall, round its doorway).
static func inner_walls(plan: Array) -> Array:
	var out: Array = []
	for k in INNER_X.size():
		var dz: float = DOOR_Z[int(plan[P_DOOR + k])]
		out.append([INNER_X[k], ZB, dz - DOOR_W * 0.5])
		out.append([INNER_X[k], dz + DOOR_W * 0.5, ZF])
	return out


## The middle of each inner doorway (x, z).
static func doors(plan: Array) -> Array:
	var out: Array = []
	for k in INNER_X.size():
		out.append(Vector2(INNER_X[k], DOOR_Z[int(plan[P_DOOR + k])]))
	return out


func _use_plan(plan: Array) -> void:
	fixtures = plan_fixtures(plan)
	walls = WALLS.slice(0, 7) + WALLS.slice(11)   # (WALLS 7..10 are the classic inner walls)
	for w in inner_walls(plan):
		walls.append(Rect2(float(w[0]) - T * 0.5, w[1], T, float(w[2]) - float(w[1])))
	keep_strict = []
	points = walk_points.duplicate()
	for d in doors(plan):
		keep_strict.append(Rect2(d.x - 1.3, d.y - 1.2, 2.6, 2.4))
		points.append(Vector3(d.x - 0.9, 0, d.y))
		points.append(Vector3(d.x + 0.9, 0, d.y))


# ================================================================== generate

## {"rows": [[k, x, z, yaw, base_y]...], "plan", "attempt", "fallback", "fails": {why: n}, "swaps", "slides",
## "moves" (clusters that moved to another wall / room), "drops"}.
func generate(s: int) -> Dictionary:
	if s == 0:
		_use_plan(CLASSIC_PLAN)
		return {"rows": classic.duplicate(true), "plan": CLASSIC_PLAN.duplicate(), "attempt": 0, "fallback": false, "fails": {}, "swaps": 0, "slides": 0, "moves": 0, "drops": 0}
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
	_use_plan(CLASSIC_PLAN)
	return {"rows": classic.duplicate(true), "plan": CLASSIC_PLAN.duplicate(), "attempt": MAX_ATT, "fallback": true, "fails": fails, "swaps": 0, "slides": 0, "moves": 0, "drops": 0}


func _try(s: int, att: int) -> Dictionary:
	var plan := gen_plan(s, att)
	if plan.is_empty():
		return {"why": "plan"}
	_use_plan(plan)
	var rs := Seeded.new(s, ["ph_swap", att])
	var rc := Seeded.new(s, ["ph_count", att])
	var rp := Seeded.new(s, ["ph_place", att])
	# working copy: per cluster, its members as [k, x, z, yaw, base_y, classic index (-1 = added)]
	var cl: Array = []
	for c in clusters:
		var mem: Array = []
		var gi: int = c.group
		var xf: Array = group_xf(plan, gi) if gi >= 0 else []
		for i in c.m:
			var row: Array = classic[i]
			var m := [row[0], row[1], row[2], row[3], row[4], i]
			if gi >= 0 and int(plan[gi]) != 0:   # rides with its furniture group
				var q := move_pt(xf, Vector2(row[1], row[2]))
				m[1] = q.x
				m[2] = q.y
				m[3] = float(row[3]) + float(xf[2])
			mem.append(m)
		var p0 := Vector2(mem[0][1], mem[0][2])
		cl.append({"mem": mem, "mode": c.mode, "line": c.line, "kind": int(classic[c.m[0]][0]), "orig": int(classic[c.m[0]][0]),
			"room": room_of(p0.x, p0.y), "reg": region_of(p0.x, p0.y)})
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
		_set_kind(c, int(to))
		if _kind_ok(cl, before):
			swaps += 1
		else:
			_set_kind(c, before)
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
	# 3. place: fixed first (they ride with their group), then the rest in order
	var placed: Array = []   # [c (Vector2), half (Vector2), yaw rad, base_y, home]
	var slides := 0
	var moves := 0
	var drops := 0
	for pass_i in 2:
		for c in cl:
			var fixed: bool = c.mode in ["top", "table"]
			if fixed != (pass_i == 0) or (c.mem as Array).is_empty():
				continue
			var jit: float = YAW_JIT_TOP if c.mode == "top" else (YAW_JIT_WALL if c.mode == "wall" else YAW_JIT)
			for m in c.mem:
				m[3] = float(m[3]) + rp.f(-jit, jit)
			if fixed:
				for m in c.mem:
					if not _fits(m, Vector2.ZERO, placed, c.room):
						return {"why": "place_fixed"}
				for m in c.mem:
					placed.append(_fp(m))
				continue
			var done := false
			if not rp.chance(RELOC_P):   # stay: slide along the wall / jitter (the last try stands still)
				for t in SLIDE_TRIES:
					var off := Vector2.ZERO
					if t < SLIDE_TRIES - 1:
						var sc := 1.0 - float(t) / float(SLIDE_TRIES)
						if c.mode == "wall":
							var L: Array = LINES[int(c.line)]
							var a := rp.f(-SLIDE_MAX, SLIDE_MAX) * sc
							off = Vector2(a, 0) if int(L[0]) == 0 else Vector2(0, a)
						else:
							off = Vector2(rp.f(-JITTER, JITTER), rp.f(-JITTER, JITTER)) * sc
					if _all_fit(c, off, placed):
						for m in c.mem:
							m[1] = float(m[1]) + off.x
							m[2] = float(m[2]) + off.y
						if off.length() > 0.05:
							slides += 1
						done = true
						break
				if not done and c.kind != c.orig:
					_set_kind(c, c.orig)   # (the swapped kind doesn't fit where the old one stood: put it back)
					done = _all_fit(c, Vector2.ZERO, placed)
			if not done:
				done = _relocate(c, cl, rp, placed)
				if done:
					moves += 1
			if not done:
				if _kind_ok(cl, c.kind, (c.mem as Array).size()):
					c["mem"] = []   # fits nowhere: gone this round
					drops += 1
					continue
				return {"why": "place"}
			for m in c.mem:
				placed.append(_fp(m))
	# region counts after the moves
	for reg in REGIONS:
		have[reg] = 0
	for c in cl:
		have[c.reg] = int(have[c.reg]) + (c.mem as Array).size()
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
			if room_of(nm[1], nm[2]) != c3.room or not _fits(nm, Vector2.ZERO, placed, c3.room):
				var head: Array = mem[0]   # the other end
				nm[1] = float(head[1]) - step.x
				nm[2] = float(head[2]) - step.y
				if room_of(nm[1], nm[2]) != c3.room or not _fits(nm, Vector2.ZERO, placed, c3.room):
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
	var why := validate(rows, plan)
	if why != "":
		return {"why": why}
	return {"rows": rows, "plan": plan, "swaps": swaps, "slides": slides, "moves": moves, "drops": drops}


func _set_kind(c: Dictionary, k: int) -> void:
	c["kind"] = k
	for m in c.mem:
		m[0] = k


func _all_fit(c: Dictionary, off: Vector2, placed: Array) -> bool:
	for m in c.mem:
		if not _fits(m, off, placed, c.room):
			return false
	return true


## Move cluster c: another room that suits its kind (MOVE_ROOM_P) or its own; a wall cluster goes against
## one of that room's walls (keeping each member's distance from the wall, turned to face the room), a free
## one anywhere in it (turned as a whole). On success c's members, room and region are the new ones.
func _relocate(c: Dictionary, cl: Array, rp: Seeded, placed: Array) -> bool:
	var rooms: Array = [c.room]
	if rp.chance(MOVE_ROOM_P):
		var other: Array = []
		for r in ["living", "bath", "kitchen", "garage", "yard"]:
			if r != c.room and (SUITS[r] as Array).has(c.kind):
				other.append(r)
		if not other.is_empty():
			rooms.push_front(rp.pick(other))
	var old: Array = (c.mem as Array).duplicate(true)
	var n_old := Vector2.ZERO
	var along0 := 0.0
	if c.mode == "wall":
		var L0: Array = LINES[int(c.line)]
		n_old = _inner_normal(L0, c.room, Vector2(old[0][1], old[0][2]))
		for m in old:
			along0 += (float(m[1]) if int(L0[0]) == 0 else float(m[2])) / old.size()
	var ctr := Vector2.ZERO
	for m in old:
		ctr += Vector2(m[1], m[2]) / old.size()
	for t in RELOC_TRIES:
		var room: String = rooms[0] if t * 2 < RELOC_TRIES or rooms.size() == 1 else rooms[1]
		var mem: Array = []
		if c.mode == "wall":
			var lines: Array = []   # the wall lines that face this room somewhere
			for lj in LINES.size():
				var Lj: Array = LINES[lj]
				for f in [0.15, 0.5, 0.85]:
					var aj := lerpf(float(Lj[2]), float(Lj[3]), f)
					if _inner_normal(Lj, room, Vector2(aj, Lj[1]) if int(Lj[0]) == 0 else Vector2(Lj[1], aj)) != Vector2.ZERO:
						lines.append(lj)
						break
			if lines.is_empty():
				continue
			var li: int = rp.pick(lines)
			var L: Array = LINES[li]
			var a := rp.f(float(L[2]) + 0.6, float(L[3]) - 0.6)
			var probe := Vector2(a, L[1]) if int(L[0]) == 0 else Vector2(L[1], a)
			var n := _inner_normal(L, room, probe)
			if n == Vector2.ZERO:
				continue
			var turn := Vector3(n_old.x, 0, n_old.y).signed_angle_to(Vector3(n.x, 0, n.y), Vector3.UP) if n_old != Vector2.ZERO else 0.0
			var L0: Array = LINES[int(c.line)]
			for m in old:
				var al: float = (float(m[1]) if int(L0[0]) == 0 else float(m[2])) - along0
				var ac: float = absf((float(m[2]) if int(L0[0]) == 0 else float(m[1])) - float(L0[1]))
				var q: Vector2 = probe + n * ac + (Vector2(al, 0) if int(L[0]) == 0 else Vector2(0, al))
				mem.append([m[0], q.x, q.y, float(m[3]) + rad_to_deg(turn), m[4], m[5]])
		else:
			var rr: Rect2 = ROOM_RECTS[room]
			var at := Vector2(rp.f(rr.position.x + 0.8, rr.end.x - 0.8), rp.f(rr.position.y + 0.8, rr.end.y - 0.8))
			var turn := deg_to_rad(90.0 * rp.i(0, 3))
			for m in old:
				var d := Vector3(float(m[1]) - ctr.x, 0, float(m[2]) - ctr.y).rotated(Vector3.UP, turn)
				mem.append([m[0], at.x + d.x, at.y + d.z, float(m[3]) + rad_to_deg(turn), m[4], m[5]])
		var ok := true
		for m in mem:
			if room_of(m[1], m[2]) != room or not _fits(m, Vector2.ZERO, placed, room, true):
				ok = false
				break
		if ok:
			c["mem"] = mem
			c["room"] = room
			c["reg"] = region_of(mem[0][1], mem[0][2])
			return true
	return false


## The unit normal of wall line L pointing into `room` at point p (x, z), or ZERO if L doesn't face it there.
static func _inner_normal(L: Array, room: String, p: Vector2) -> Vector2:
	for n in ([Vector2(0, 1), Vector2(0, -1)] if int(L[0]) == 0 else [Vector2(1, 0), Vector2(-1, 0)]):
		var q: Vector2 = p + n * 0.6
		if q.x > X0 and q.x < X1 and q.y > ZB and q.y < ZY and room_of(q.x, q.y) == room:
			return n
	return Vector2.ZERO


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
	for c in _homes.get(Vector2i(roundi(x), roundi(z)), []):
		if absf(float(c[1]) - x) < HOME_EPS and absf(float(c[2]) - z) < HOME_EPS:
			return true
	return false


var _homes := {}   # Vector2i(round x, round z) -> LAYOUT rows near there (is_home)
func _index_homes() -> void:
	for c in classic:
		for dx in [-1, 0, 1]:
			for dz in [-1, 0, 1]:
				var k := Vector2i(roundi(float(c[1])) + dx, roundi(float(c[2])) + dz)
				if not _homes.has(k):
					_homes[k] = []
				(_homes[k] as Array).append(c)


## Can piece m (moved by off) stand there: in `room`, inside the house / yard, clear of walls, fixtures,
## keep-out zones (unless it is at its LAYOUT spot; the inner doorways never) and every piece placed so far.
## `moved`: it left its spot (a LAYOUT spot it lands on doesn't make it "home").
func _fits(m: Array, off: Vector2, placed: Array, room: String, moved := false) -> bool:
	var p := Vector2(float(m[1]), float(m[2])) + off
	if room_of(p.x, p.y) != room:
		return false
	if p.x < X0 + 0.2 or p.x > X1 - 0.2 or p.y < ZB + 0.2 or p.y > ZY - 0.2:
		return false
	var h: Vector2 = sizes[int(m[0])] * 0.5
	var yaw := deg_to_rad(float(m[3]))
	var top := float(m[4]) > 0.0
	var home := not moved and is_home(p.x, p.y)
	for w in walls:
		if not home and obb_overlap(p, h, yaw, (w as Rect2).get_center(), (w as Rect2).size * 0.5, 0.0, WALL_GAP):
			return false
	if not top:
		for f in fixtures:
			if obb_overlap(p, h, yaw, Vector2(f[0], f[1]), Vector2(f[2], f[3]) * 0.5, 0.0, GAP):
				return false
		for r in keep_strict:
			if obb_overlap(p, h, yaw, (r as Rect2).get_center(), (r as Rect2).size * 0.5, 0.0, 0.0):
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
	if c1.distance_squared_to(c2) > (h1.length() + h2.length()) * (h1.length() + h2.length()):
		return false   # (far apart: the bounding circles don't touch)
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

## Hiding spots: pieces with 2+ look-alikes (same kind) within SPOT_R (what game.gd find_slot looks for).
static func count_spots(rows: Array) -> int:
	var n := 0
	for a in rows:
		var near := 0
		for b in rows:
			if a != b and int(a[0]) == int(b[0]) and Vector2(float(a[1]) - float(b[1]), float(a[2]) - float(b[2])).length() < SPOT_R:
				near += 1
		if near >= 2:
			n += 1
	return n


## "" when the layout is fine with this plan, else why not (rerolls). Used on every generated house and by the lab.
func validate(rows: Array, plan: Array = CLASSIC_PLAN) -> String:
	_use_plan(plan)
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
	if count_spots(rows) < int(spots_classic * SPOTS_MIN):
		return "spots"
	var homes: Array = []
	for r in rows:
		homes.append(is_home(r[1], r[2]))
	for i in rows.size():
		var a: Array = rows[i]
		var top := float(a[4]) > 0.0
		var pa := Vector2(a[1], a[2])
		for w in walls:
			if not homes[i] and obb_overlap(pa, sizes[a[0]] * 0.5, deg_to_rad(a[3]), (w as Rect2).get_center(), (w as Rect2).size * 0.5, 0.0, WALL_GAP):
				return "wall_overlap"
		if not top:
			for f in fixtures:
				if obb_overlap(pa, sizes[a[0]] * 0.5, deg_to_rad(a[3]), Vector2(f[0], f[1]), Vector2(f[2], f[3]) * 0.5, 0.0, GAP):
					return "fixture_overlap"
			for r in keep_strict:
				if obb_overlap(pa, sizes[a[0]] * 0.5, deg_to_rad(a[3]), (r as Rect2).get_center(), (r as Rect2).size * 0.5, 0.0, 0.0):
					return "doorway"
		for j in range(i + 1, rows.size()):
			var b: Array = rows[j]
			if (float(b[4]) > 0.0) != top or homes[i] and homes[j]:
				continue
			if obb_overlap(pa, sizes[a[0]] * 0.5, deg_to_rad(a[3]), Vector2(b[1], b[2]), sizes[b[0]] * 0.5, deg_to_rad(b[3]), GAP):
				return "piece_overlap"
	var w = grid(rows)
	if not w.unreachable(points).is_empty():
		return "blocked"
	# a hunter can walk up to every piece: a cell he can reach within REACH_R of it
	var d: PackedInt32Array = w.distances(points[0])
	for r in rows:
		if not reachable(w, d, Vector2(r[1], r[2])):
			return "unreachable_piece"
	return ""


## Is there a cell reached in d (walk.gd distances) within REACH_R of p?
static func reachable(w, d: PackedInt32Array, p: Vector2) -> bool:
	var c: int = w.cell_at(p)
	if c < 0:
		return false
	var n := int(ceil(REACH_R / float(w.cell)))
	var cx: int = c % int(w.w)
	var cz: int = c / int(w.w)
	for z in range(maxi(cz - n, 0), mini(cz + n + 1, int(w.h))):
		for x in range(maxi(cx - n, 0), mini(cx + n + 1, int(w.w))):
			var k: int = z * int(w.w) + x
			if d[k] >= 0 and (w.cell_center(k) as Vector2).distance_to(p) <= REACH_R:
				return true
	return false


## The walk grid of the house with this plan (validate / _use_plan) and scenery (walls, fixtures, floor pieces).
func grid(rows: Array):
	var g = Walk.new(Rect2(X0 - 0.5, ZB - 0.5, X1 - X0 + 1.0, ZY - ZB + 1.0), cell, 0.3)
	for w in walls:
		g.block_rect(w)
	for f in fixtures:
		g.block_box(Vector2(f[0], f[1]), Vector2(f[2], f[3]), 0.0)
	for r in rows:
		if float(r[4]) <= 0.0:
			g.block_box(Vector2(r[1], r[2]), sizes[r[0]], deg_to_rad(r[3]))
	return g
