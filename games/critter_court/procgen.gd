extends RefCounted
## CRITTER COURT: mirrored procedural cover (2026-12-05). Guide: docs/designs/procgen.md ("Critter Court").
##
## The host picks one match seed (LevelSeed prefix "critter": --level-seed / --critter-seed / CRITTER_SEED; labs get
## 0 = the classic cover, except cc_procgen / cc_seed_net). Every round lays a new cover set from
## Seeded.new(seed, ["cc_cover", round, court size, attempt]). Seed 0 = the classic set (game.gd _lay_cover keeps
## the old code for it, byte for byte).
##
## Generate: RED's half only (x < 0): 2-3 / 3-4 / 3-5 pieces (small / mid / big court) from KINDS, a quarter turn
## plus up to 14 degrees, on a 0.25 m grid. Then BLUE's half is Seeded.mirror_x of it (yaw_mirror_x for the turn),
## so the two halves are exact mirror images. Placement rules (per half, in |x| = distance from the net):
##   - off the net (|x| >= NET_GAP) and 1.2 m inside the hedges;
##   - never in the spawn band (round_spawn's line, its 0.6 m jitter, big teams' second row, plus a body);
##   - 1.0 m clear of the golden rockets, clear of the Pen fence where it pokes into the court's corner;
##   - 1.4 m between pieces (a body is 0.9 m wide), at least one piece in front of the spawn band (between the
##     band and the net) and one behind it.
## Validate (check(), walk.gd, 0.25 m cells, body radius 0.45 = an animal's 0.42 capsule and some):
##   symmetry (exact mirror), every spawn point and its jitter for every team size free, every golden rocket, the
##   comeback landing and the sprinkler free; spawns, golds and landing connected; no sealed pocket; each of three
##   lanes (along z) passable from the net to the baseline inside the lane; mirrored distances equal; nothing
##   within reach of the Pen (animals live there: their flaps, hovers and clings never meet court cover).
## A failed set rerolls (TRIES), then falls back to the classic set.

const Seeded = preload("res://scripts/procgen/seeded.gd")
const Walk = preload("res://scripts/procgen/walk.gd")

# (copies of game.gd's court constants: cc_procgen checks they still agree)
const SIZES := [
	{"hx": 9.0, "hz": 7.0, "gold": 2, "pen_r": 4.0},
	{"hx": 12.0, "hz": 9.0, "gold": 4, "pen_r": 5.0},
	{"hx": 15.0, "hz": 11.0, "gold": 6, "pen_r": 6.0},
]
const EDGE_Z := -11.0
const GOLD_X := 2.6
const PEN := Vector3(0, 0, -20.0)
const MUD_R := 9.5

const BODY := 0.45            # validator body radius (animal capsule 0.42)
const CELL := 0.25
const NET_GAP := 1.25         # pieces keep this far from the net (x = 0)
const EDGE_GAP := 1.25        # ...and from the hedges (both multiples of 0.25: every position is exact in float32,
                              # so a Vector2 / Vector3 copy of a piece is still its exact mirror)
const PIECE_GAP := 1.4        # between two pieces
const GOLD_GAP := 1.0
const JITTER := 0.6           # round_spawn's random x
const TRIES := 30
const PLACE_TRIES := 60
const COUNTS := [[2, 3], [3, 4], [3, 5]]
const TEAM_MAX := [4, 6, 8]   # team sizes checked per court size (spawn lines)
const YAW_JIT := 0.25         # radians (~14 degrees)

## The pieces: footprint size (x, height, z before the turn), prop mass, colour, model, centre height.
const KINDS := {
	"bush": {"size": Vector3(2.0, 1.0, 0.6), "mass": 45.0, "color": Color(0.25, 0.52, 0.22), "model": "nature/plant_bushLarge", "y": 0.55},
	"chair": {"size": Vector3(0.75, 0.85, 1.4), "mass": 14.0, "color": Color(0.9, 0.85, 0.6), "model": "furniture/loungeChair", "y": 0.45},
	"shrub": {"size": Vector3(1.1, 0.95, 1.1), "mass": 30.0, "color": Color(0.22, 0.47, 0.2), "model": "nature/plant_bush", "y": 0.5},
	"logs": {"size": Vector3(1.8, 0.8, 1.0), "mass": 60.0, "color": Color(0.5, 0.33, 0.2), "model": "nature/log_stack", "y": 0.42},
	"crate": {"size": Vector3(1.0, 1.0, 1.0), "mass": 22.0, "color": Color(0.75, 0.58, 0.36), "model": "survival/box", "y": 0.52},
}
const KIND_LIST := ["bush", "chair", "shrub", "logs", "crate"]
const KIND_W := [3.0, 2.0, 3.0, 2.0, 2.0]


static func side(t: int) -> float:
	return -1.0 if t == 0 else 1.0


static func geom(size_i: int) -> Dictionary:
	var s: Dictionary = SIZES[clampi(size_i, 0, SIZES.size() - 1)]
	var hx: float = s["hx"]
	var hz: float = s["hz"]
	var row := 1.5 if TEAM_MAX[size_i] > 6 else 0.0
	var sx := hx * 0.55
	return {"i": size_i, "hx": hx, "hz": hz, "cz": EDGE_Z + hz, "gold": int(s["gold"]),
		"band": Vector2(sx - row - JITTER - BODY - 0.1, sx + row + JITTER + BODY + 0.1)}


## Spawn centres of team t with n players (game.gd round_spawn without its random x).
static func spawns(g: Dictionary, t: int, n: int) -> Array:
	var out: Array = []
	for k in n:
		var z: float = float(g.cz) + ((float(k) + 0.5) / float(n) * 2.0 - 1.0) * (float(g.hz) - 1.5)
		var row := 0.0 if n <= 6 else (1.5 if k % 2 == 0 else -1.5)
		out.append(Vector2(side(t) * (float(g.hx) * 0.55 + row), z))
	return out


## Golden rockets of team t (game.gd setup_round).
static func golds(g: Dictionary, t: int) -> Array:
	var out: Array = []
	var n: int = g.gold
	for k in n / 2:
		var z: float = float(g.cz) + (float(k) + 0.5 - n / 4.0) * (float(g.hz) * 1.6 / maxf(n / 2.0, 1.0))
		out.append(Vector2(side(t) * GOLD_X, z))
	return out


## Where a comeback lands (game.gd _fire_back aims at x = hx / 2, z = cz +- 2) and where the sprinkler stands.
static func landing(g: Dictionary, t: int) -> Array:
	var x := side(t) * float(g.hx) * 0.5
	return [Vector2(x, float(g.cz) - 2.0), Vector2(x, float(g.cz)), Vector2(x, float(g.cz) + 2.0)]


## The classic set as items (what game.gd _lay_cover spawns for seed 0), for the lab's baseline.
static func classic(g: Dictionary) -> Array:
	var out: Array = []
	for t in 2:
		for k in [-1.0, 1.0]:
			out.append({"k": "bush", "x": side(t) * float(g.hx) * 0.45, "z": float(g.cz) + k * float(g.hz) * 0.45, "yaw": PI * 0.5})
		out.append({"k": "chair", "x": side(t) * float(g.hx) * 0.72, "z": float(g.cz), "yaw": side(t) * PI * 0.5})
	return out


## The items' 2D footprint AABB (x, z).
static func rect_of(it: Dictionary) -> Rect2:
	var s: Vector3 = KINDS[it.k]["size"]
	var c := cos(float(it.yaw))
	var n := sin(float(it.yaw))
	var e := Vector2(absf(s.x * 0.5 * c) + absf(s.z * 0.5 * n), absf(s.x * 0.5 * n) + absf(s.z * 0.5 * c))
	return Rect2(Vector2(float(it.x), float(it.z)) - e, e * 2.0)


static func _gap(a: Rect2, b: Rect2) -> float:
	var gx := maxf(maxf(a.position.x - b.end.x, b.position.x - a.end.x), 0.0)
	var gz := maxf(maxf(a.position.y - b.end.y, b.position.y - a.end.y), 0.0)
	return Vector2(gx, gz).length()


static func _pt_gap(r: Rect2, p: Vector2) -> float:
	var gx := maxf(maxf(r.position.x - p.x, p.x - r.end.x), 0.0)
	var gz := maxf(maxf(r.position.y - p.y, p.y - r.end.y), 0.0)
	return Vector2(gx, gz).length()


## The Pen fence's player-only barriers (game.gd _build_pen) that reach into the court, as walk boxes. Built for
## x >= 0 and mirrored, so the grid stays exactly symmetric.
static func fence_boxes() -> Array:
	var out: Array = []
	var right: Array = []
	for a: int in [0, 1, 2, 3]:
		var ang: float = TAU * a / 12.0
		var p := PEN + Vector3(cos(ang), 0, sin(ang)) * (MUD_R + 0.3)
		if p.z + 2.6 < EDGE_Z:
			continue
		var b := {"c": Vector2(p.x, p.z), "s": Vector2(5.2, 0.6), "yaw": -ang + PI * 0.5}
		right.append(b)
	for b in right:
		out.append(b)
		if absf(float(b.c.x)) > 0.001:
			out.append({"c": Seeded.mirror_x(b.c), "s": b.s, "yaw": Seeded.yaw_mirror_x(float(b.yaw))})
	return out


## A set for (seed, round, court size): {"items", "tries" (0 = classic), "why": {reroll reason: n}}.
static func generate(s: int, round_n: int, size_i: int) -> Dictionary:
	var g := geom(size_i)
	var why := {}
	if s <= 0:
		return {"items": classic(g), "tries": 0, "why": why}
	for a in TRIES:
		var r := Seeded.new(s, ["cc_cover", round_n, size_i, a])
		var half := _half(r, g)
		if half.is_empty():
			why["place"] = int(why.get("place", 0)) + 1
			continue
		var items := mirrored(half)
		var bad := check(items, size_i)
		if bad == "":
			return {"items": items, "tries": a + 1, "why": why}
		var key := bad.get_slice(" ", 0)
		why[key] = int(why.get(key, 0)) + 1
	return {"items": classic(g), "tries": 0, "why": why, "fallback": true}


## RED's half + its mirror (BLUE's half), in that order.
static func mirrored(half: Array) -> Array:
	var out := half.duplicate(true)
	for it in half:
		var m: Vector3 = Seeded.mirror_x(Vector3(float(it.x), 0.0, float(it.z)))
		out.append({"k": it.k, "x": m.x, "z": float(it.z), "yaw": Seeded.yaw_mirror_x(float(it.yaw))})
	return out


## RED's pieces (x < 0); [] if they don't fit.
static func _half(r, g: Dictionary) -> Array:
	var hx: float = g.hx
	var hz: float = g.hz
	var band: Vector2 = g.band
	var cnt: Array = COUNTS[int(g.i)]
	var n: int = r.i(int(cnt[0]), int(cnt[1]))
	var gl := golds(g, 0)
	var fence: Array = []
	for b in fence_boxes():
		fence.append(_box_rect(b))
	var out: Array = []
	var rects: Array = []
	var front := 0
	var back := 0
	for k in n:
		var placed := false
		for _t in PLACE_TRIES:
			var kind: String = KIND_LIST[r.pick_weighted(KIND_W)]
			var yaw: float = (PI * 0.5 if r.chance(0.5) else 0.0) + r.f(-YAW_JIT, YAW_JIT)
			var u: float = r.on_grid(NET_GAP, hx - EDGE_GAP, 0.25)
			var z: float = r.on_grid(EDGE_Z + EDGE_GAP, EDGE_Z + hz * 2.0 - EDGE_GAP, 0.25)
			# the last pieces fill whichever zone is still empty
			var need := ""
			if k == n - 1 and front == 0:
				need = "front"
			elif k == n - 1 and back == 0:
				need = "back"
			elif k == n - 2 and front == 0 and back == 0:
				need = "front"
			var it := {"k": kind, "x": -u, "z": z, "yaw": yaw}
			var rc := rect_of(it)
			var umin := -rc.end.x
			var umax := -rc.position.x
			if umin < NET_GAP or umax > hx - EDGE_GAP or rc.position.y < EDGE_Z + EDGE_GAP or rc.end.y > EDGE_Z + hz * 2.0 - EDGE_GAP:
				continue
			if umax > band.x and umin < band.y:
				continue
			var is_front := umax <= band.x
			if need == "front" and not is_front or need == "back" and is_front:
				continue
			var ok := true
			for p in gl:
				if _pt_gap(rc, p) < GOLD_GAP:
					ok = false
			for fr in fence:
				if _gap(rc, fr) < BODY * 2.0:
					ok = false
			for o in rects:
				if _gap(rc, o) < PIECE_GAP:
					ok = false
			if not ok:
				continue
			out.append(it)
			rects.append(rc)
			if is_front:
				front += 1
			else:
				back += 1
			placed = true
			break
		if not placed:
			return []
	return out


static func _box_rect(b: Dictionary) -> Rect2:
	var s: Vector2 = b.s
	var c := cos(float(b.yaw))
	var n := sin(float(b.yaw))
	var e := Vector2(absf(s.x * 0.5 * c) + absf(s.y * 0.5 * n), absf(s.x * 0.5 * n) + absf(s.y * 0.5 * c))
	return Rect2(Vector2(b.c) - e, e * 2.0)


## A query point nudged 1 cm toward the net (a point on a cell edge would snap to different cells on the two
## sides; the nudge keeps the two halves' cells mirror images).
static func _q(p: Vector2) -> Vector2:
	return Vector2(p.x - signf(p.x) * 0.01, p.y + 0.003)


## The court's walk grid with these items.
static func walk_of(items: Array, size_i: int):
	var g := geom(size_i)
	var hx: float = g.hx
	var hz: float = g.hz
	var w = Walk.new(Rect2(-hx, EDGE_Z, hx * 2.0, hz * 2.0), CELL, BODY)
	w.block_border()
	w.block_rect(Rect2(-0.5, EDGE_Z, 1.0, hz * 2.0), false)   # the net's player barrier (see-through)
	for b in fence_boxes():
		w.block_box(b.c, b.s, float(b.yaw), false)
	for it in items:
		var s: Vector3 = KINDS[it.k]["size"]
		w.block_box(Vector2(float(it.x), float(it.z)), Vector2(s.x, s.z), float(it.yaw), true)
	return w


## The validator: "" or why not (the first word is the reason's key). out (optional) gets numbers for the lab.
static func check(items: Array, size_i: int, out := {}) -> String:
	var g := geom(size_i)
	var hx: float = g.hx
	var hz: float = g.hz
	var n := items.size()
	if n % 2 != 0:
		return "symmetry odd count"
	# (compared as footprints: a box turned by yaw or -yaw has the same one, so the classic set counts too)
	var foot := func(arr: Array) -> Array:
		return arr.map(func(it): return [it.k, rect_of(it)])
	if Seeded.layout_hash(foot.call(mirrored(items.slice(0, n / 2)))) != Seeded.layout_hash(foot.call(items)):
		return "symmetry halves differ"
	for it in items:
		var rc := rect_of(it)
		if rc.position.x < -hx or rc.end.x > hx or rc.position.y < EDGE_Z or rc.end.y > EDGE_Z + hz * 2.0:
			return "outside the court"
		if Vector2(float(it.x), float(it.z)).distance_to(Vector2(PEN.x, PEN.z)) < MUD_R + 1.5:
			return "pen cover by the Pen"
	var w = walk_of(items, size_i)
	var starts: Array = []
	var reach_total := 0
	var dists := [[], []]
	for t in 2:
		var pts: Array = []
		for nn in range(1, int(TEAM_MAX[size_i]) + 1):
			for sp in spawns(g, t, nn):
				for dx in [-JITTER, 0.0, JITTER]:
					if not w.is_free(_q(sp + Vector2(dx, 0))):
						return "spawn blocked (team %d, %d players, at %s)" % [t, nn, str(sp)]
				pts.append(_q(sp))
		for p in golds(g, t):
			if not w.is_free(_q(p)):
				return "gold covered at %s" % str(p)
			pts.append(_q(p))
		for p in landing(g, t):
			if not w.is_free(_q(p)):
				return "landing covered at %s" % str(p)
			pts.append(_q(p))
		var front := Vector2(side(t) * 1.0, float(g.cz))
		pts.append(_q(front))
		var un: Array = w.unreachable(pts)
		if not un.is_empty():
			return "cut off: %d points (team %d)" % [un.size(), t]
		starts.append(pts[0])
		reach_total += w.reach_count(pts[0])
		# walking distances from the lone spawn (the BFS above, cached) to the net, each spawn of a 4-player team, the
		# golds and the landing
		var df: PackedInt32Array = w.distances(pts[0])
		for p in [front] + spawns(g, t, 4) + golds(g, t) + landing(g, t):
			dists[t].append(df[w.free_cell_near(_q(p))])
	if reach_total != w.free_count():
		return "sealed %d cells nobody reaches" % (w.free_count() - reach_total)
	if dists[0] != dists[1]:
		return "unfair mirrored distances differ"
	# lanes: three strips along z on each half, each passable from the net to the baseline inside the strip
	for t in 2:
		for l in 3:
			var z0 := EDGE_Z + hz * 2.0 * l / 3.0
			if not _lane_open(w, t, hx, z0, z0 + hz * 2.0 / 3.0):
				return "lane %d walled off (team %d)" % [l, t]
	if out != null:
		out["sight"] = sight_of(items, size_i, w)
	return ""


## Numbers for the lab: the share of RED-spawn -> BLUE-spawn sight lines (4-player teams) the cover leaves open.
static func sight_of(items: Array, size_i: int, w = null) -> float:
	var g := geom(size_i)
	if w == null:
		w = walk_of(items, size_i)
	var seen := 0
	var tot := 0
	for a in spawns(g, 0, 4):
		for b in spawns(g, 1, 4):
			tot += 1
			if w.sees(_q(a), _q(b)):
				seen += 1
	return float(seen) / maxf(tot, 1.0)


## A BFS on the court grid kept inside one strip (z0..z1) of team t's half: from any free cell within 1.5 m of the
## net to any free cell within 1.2 m of the baseline. Cover may narrow a lane, never close it.
static func _lane_open(w, t: int, hx: float, z0: float, z1: float) -> bool:
	# the strip as a cell rectangle: columns of team t's half, rows whose centres lie in z0..z1
	var c0: int = 0 if t == 0 else w.w / 2
	var c1: int = w.w / 2 if t == 0 else w.w
	var r0: int = maxi(int(ceil((z0 - w.origin.y) / w.cell - 0.5)), 0)
	var r1: int = mini(int(floor((z1 - w.origin.y) / w.cell - 0.5)), w.h - 1)
	var near: int = int(1.5 / w.cell)        # columns next to the net
	var far: int = int(1.2 / w.cell)         # ...and the baseline
	var g: PackedByteArray = w.grid
	var cols: int = c1 - c0
	var seen := PackedByteArray()
	seen.resize(cols * (r1 - r0 + 1))
	var q := PackedInt32Array()
	q.resize(cols * (r1 - r0 + 1))
	var tail := 0
	var ww: int = w.w
	for r in range(r0, r1 + 1):
		for j in near:
			var c: int = (ww / 2 - 1 - j) if t == 0 else (ww / 2 + j)
			if g[r * ww + c] & Walk.WALK == 0:
				seen[(r - r0) * cols + c - c0] = 1
				q[tail] = r * ww + c
				tail += 1
	var head := 0
	while head < tail:
		var u: int = q[head]
		head += 1
		var uc: int = u % ww
		var ur: int = u / ww
		var from_base: int = uc if t == 0 else (ww - 1 - uc)
		if from_base < far:
			return true
		# the four neighbours, kept inside the strip
		if uc > c0:
			tail = _lane_push(g, seen, q, tail, u - 1, (ur - r0) * cols + uc - 1 - c0)
		if uc < c1 - 1:
			tail = _lane_push(g, seen, q, tail, u + 1, (ur - r0) * cols + uc + 1 - c0)
		if ur > r0:
			tail = _lane_push(g, seen, q, tail, u - ww, (ur - 1 - r0) * cols + uc - c0)
		if ur < r1:
			tail = _lane_push(g, seen, q, tail, u + ww, (ur + 1 - r0) * cols + uc - c0)
	return false


static func _lane_push(g: PackedByteArray, seen: PackedByteArray, q: PackedInt32Array, tail: int, v: int, si: int) -> int:
	if seen[si] == 0 and g[v] & Walk.WALK == 0:
		seen[si] = 1
		q[tail] = v
		return tail + 1
	return tail
