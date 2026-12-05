extends RefCounted
## SENTAI vs KAIJU's procedural city (design: docs/designs/sentai_kaiju.md "Procedural city"; the shared pattern:
## docs/designs/procgen.md). Pure data: generate(seed) -> a layout that game.gd build_static builds on every peer.
##
## Seed 0 is the classic city exactly (the old build_static loop, RandomNumberGenerator seed 7041, same draws in
## the same order). A generated seed (1..999999):
##   - fixed: the 5 x 5 grid of 12 m blocks and the streets between them (the bots' _route / _corners walk those),
##     the plaza (YARDRANGER HQ, the heroes' spawn) in the middle, every building on its block's sidewalk square,
##     ALLEY between any two buildings, CITY_TARGET (game.gd);
##   - varies: the kaiju's entry edge (KAIJU_SPAWN turned a quarter turn 0-3 times about the centre), where SMUCKO
##     TOWER and the two parks go, every other block's type (a cluster of 4, two long buildings, one big office, a
##     parking lot with a booth), sizes, heights and tints.
## One plan stream (Seeded(seed, ["plan", attempt])) picks the rotation and the block types; each block then has
## its own stream (Seeded(seed, ["block", bx, bz, attempt])). The buildings come out block by block in the classic
## iteration order (bx, then bz), so `city` indices (what _c_flat_all sends) are the same on every peer.
## check() validates a layout as data (nothing built); a failure rerolls the whole city with attempt + 1, and after
## ATTEMPTS failures the seed builds the classic city (fallback). Lab: sentai_procgen (games/sentai/labs.gd).

const Seeded = preload("res://scripts/procgen/seeded.gd")
const Walk = preload("res://scripts/procgen/walk.gd")

const BLOCK := 12.0
const ALLEY := 1.2               # the narrowest gap between two buildings (a body is 0.76 m wide)
const WALK_HALF := 4.4           # half a block's sidewalk square (BLOCK - 3.2) / 2: buildings stay on it
const KAIJU_SPAWN := Vector3(0, 1, -26)
const STREETS := [-30.0, -18.0, -6.0, 6.0, 18.0, 30.0]
const TINTS := [Color(0.78, 0.62, 0.42), Color(0.7, 0.55, 0.38), Color(0.82, 0.78, 0.7), Color(0.72, 0.74, 0.78), Color(0.85, 0.7, 0.55), Color(0.6, 0.66, 0.72)]
const TOWER_H := 10.5
const TOWER_TINT := Color(0.75, 0.75, 0.8)
const CLASSIC_RNG := 7041
const CLASSIC_SPREAD := 16.0     # two kaiju: this far apart along their edge (classic)
const GEN_SPREAD := 12.0         # (generated: +-6 m, the streets either side of the spawn block: never in a building)

const ATTEMPTS := 10
const BODY_R := 0.38             # the walk check's body radius (a player is 0.76 m wide)
const CELL := 0.25
const GRID := Rect2(-33.125, -33.125, 66.25, 66.25)   # the base board; cell centres on multiples of 0.25 m (alleys
													 # are centred on block lines, so a 1.2 m one has free cells)
const TOTAL_TOL := 0.08          # the city's total value within +-8% of the classic city's
const NEAR_R := 15.0             # "near the kaiju": footprint within this of its spawn
const NEAR_CAP := 1.1            # ... and the value there at most this x the classic city's
const SPACING := 2               # SMUCKO TOWER and the parks: at least this many blocks apart (Chebyshev)
const SPAWN_CLEAR := 0.5         # no building footprint this close to a kaiju spawn spot (a cluster's middle alley gives 0.6)
const TYPES := ["cluster", "long", "office", "parking"]
const TYPE_W := [0.6, 0.22, 0.1, 0.08]   # (mostly clusters: the city keeps about as many buildings to knock down)
const MAX_LOTS := 2
const TRIM := [0.85, 1.15]       # generated heights are scaled (within this) toward the classic total
const HITS_TOL := 0.12           # the city's hit points (blows to flatten it all) within +-12% of the classic city's
const BIG_HP := 10.24            # a long building or an office takes as many blows as the classic 3.2 x 3.2 m buildings
								 # that would fill its footprint (hit points x footprint / this); clusters: as classic

static var _classic := {}


# ================================================================== generate

## The layout for seed s (0 = classic). Keys: seed, attempt, fallback, rot (quarter turns of the kaiju's edge),
## spawn (the kaiju's spawn), spread, blocks [{b: Vector2i, t: type, lot: bool}], bld [{at, s, tint, kind, blk}],
## total, near, fails {reason: n}, hash.
static func generate(s: int) -> Dictionary:
	if s <= 0:
		return classic()
	var fails := {}
	for a in ATTEMPTS:
		var L := _gen(s, a)
		var why := check(L)
		if why.is_empty():
			L.fails = fails
			return L
		var w: String = why[0]
		fails[w] = int(fails.get(w, 0)) + 1
	var C := classic().duplicate(true)
	C.seed = s
	C.attempt = ATTEMPTS
	C.fallback = true
	C.fails = fails
	return C


## The classic city (the old build_static loop, draw for draw).
static func classic() -> Dictionary:
	if not _classic.is_empty():
		return _classic
	var blocks: Array = []
	var bld: Array = []
	var rng := RandomNumberGenerator.new()
	rng.seed = CLASSIC_RNG
	for bx in range(-2, 3):
		for bz in range(-2, 3):
			var c := Vector3(bx * BLOCK, 0, bz * BLOCK)
			var bi := blocks.size()
			if bx == 0 and bz == 0:
				blocks.append({"b": Vector2i(bx, bz), "t": "plaza"})
				continue
			if (bx == -1 and bz == 1) or (bx == 2 and bz == -1):
				blocks.append({"b": Vector2i(bx, bz), "t": "park"})
				continue
			if (bx == 1 and bz == -1):
				blocks.append({"b": Vector2i(bx, bz), "t": "tower"})
				bld.append({"at": c, "s": Vector3(6.0, TOWER_H, 6.0), "tint": TOWER_TINT, "kind": "tower", "blk": bi, "hp": bhp(TOWER_H)})
				continue
			blocks.append({"b": Vector2i(bx, bz), "t": "cluster"})
			for lx in [-1, 1]:
				for lz in [-1, 1]:
					var fp := Vector3(rng.randf_range(2.6, 3.8), 0, rng.randf_range(2.6, 3.8))
					var h := rng.randf_range(2.0, 7.0) * (1.25 if absi(bx) + absi(bz) <= 2 else 1.0)
					# (2026-12-05: centred 2.2 m out, the wide ones left alleys as narrow as 0.6 m between a block's
					# four buildings, narrower than a body (0.76 m): a launcher could knock the small kaiju into the
					# middle of a block where nobody could walk in or out. A wide building now sits further out, so
					# every alley is at least ALLEY wide; its outer wall still ends on the block's sidewalk.)
					var at := c + Vector3(lx * maxf(2.2, (ALLEY + fp.x) * 0.5), 0, lz * maxf(2.2, (ALLEY + fp.z) * 0.5))
					bld.append({"at": at, "s": Vector3(fp.x, h, fp.z), "tint": TINTS[rng.randi() % TINTS.size()], "kind": "b", "blk": bi})
					bld[-1].hp = bhp(h)
	var L := {"seed": 0, "attempt": 0, "fallback": false, "rot": 0, "spawn": KAIJU_SPAWN, "spread": CLASSIC_SPREAD,
		"blocks": blocks, "bld": bld, "fails": {}}
	_finish(L)
	_classic = L
	return L


static func _gen(s: int, a: int) -> Dictionary:
	var P := Seeded.new(s, ["plan", a])
	var rot := P.i(0, 3)
	var spawn: Vector3 = Seeded.rotate_n(KAIJU_SPAWN, rot, 4)
	var sb := block_of(spawn)
	var cells: Array = []
	for bx in range(-2, 3):
		for bz in range(-2, 3):
			if bx != 0 or bz != 0:
				cells.append(Vector2i(bx, bz))
	var tower: Vector2i = P.pick(cells.filter(func(b): return b != sb))
	var parks: Array = []
	for n in 2:
		var ok: Array = cells.filter(func(b): return b != sb and cheb(b, tower) >= SPACING and parks.all(func(q): return cheb(b, q) >= SPACING))
		if ok.is_empty():
			ok = cells.filter(func(b): return b != sb and b != tower and not parks.has(b))   # (never: the validator rejects it)
		parks.append(P.pick(ok))
	var blocks: Array = []
	var lots := 0
	for bx in range(-2, 3):
		for bz in range(-2, 3):
			var b := Vector2i(bx, bz)
			var t := "cluster"
			if b == Vector2i.ZERO:
				t = "plaza"
			elif b == tower:
				t = "tower"
			elif parks.has(b):
				t = "park"
			elif b == sb:   # (the kaiju's spawn block: one with a clear middle)
				t = "parking" if P.chance(0.25) else "cluster"
			else:
				t = TYPES[P.pick_weighted(TYPE_W)]
			if t == "parking":
				if lots >= MAX_LOTS:
					t = "cluster"
				else:
					lots += 1
			blocks.append({"b": b, "t": t})
	var bld: Array = []
	for bi in blocks.size():
		var b: Vector2i = blocks[bi].b
		var t: String = blocks[bi].t
		var c := Vector3(b.x * BLOCK, 0, b.y * BLOCK)
		var B := Seeded.new(s, ["block", b.x, b.y, a])
		var near := 1.25 if absi(b.x) + absi(b.y) <= 2 else 1.0
		match t:
			"tower":
				bld.append({"at": c, "s": Vector3(6.0, TOWER_H, 6.0), "tint": TOWER_TINT, "kind": "tower", "blk": bi})
			"cluster":
				for lx in [-1, 1]:
					for lz in [-1, 1]:
						var fp := Vector3(B.f(2.6, 3.8), 0, B.f(2.6, 3.8))
						var h := B.f(2.0, 7.0) * near
						var at := c + Vector3(lx * maxf(2.2, (ALLEY + fp.x) * 0.5), 0, lz * maxf(2.2, (ALLEY + fp.z) * 0.5))
						bld.append({"at": at, "s": Vector3(fp.x, h, fp.z), "tint": B.pick(TINTS), "kind": "b", "blk": bi})
			"long":   # two long buildings side by side, an alley between them
				var along_x := B.chance(0.5)
				for side in [-1, 1]:
					var wd := B.f(2.6, 3.6)
					var ln := B.f(6.4, WALK_HALF * 2.0)
					var sl := B.f(-1.0, 1.0) * (WALK_HALF * 2.0 - ln) * 0.5
					var h := B.f(2.5, 6.0) * near
					var off: float = side * maxf(2.2, (ALLEY + wd) * 0.5)
					var at := c + (Vector3(sl, 0, off) if along_x else Vector3(off, 0, sl))
					bld.append({"at": at, "s": Vector3(ln, h, wd) if along_x else Vector3(wd, h, ln), "tint": B.pick(TINTS), "kind": "b", "big": true, "blk": bi})
			"office":   # one big block of an office
				var fx := B.f(5.2, 7.0)
				var fz := B.f(5.2, 7.0)
				var h := B.f(5.0, 8.5) * (1.1 if near > 1.0 else 1.0)
				var at := c + Vector3(B.f(-1.0, 1.0) * (WALK_HALF * 2.0 - fx) * 0.5, 0, B.f(-1.0, 1.0) * (WALK_HALF * 2.0 - fz) * 0.5)
				bld.append({"at": at, "s": Vector3(fx, h, fz), "tint": B.pick(TINTS), "kind": "b", "big": true, "blk": bi})
			"parking":   # a car park: the attendant's booth in one corner (the lot is paint)
				var corner := Vector3(B.pick([-1.0, 1.0]), 0, B.pick([-1.0, 1.0]))
				blocks[bi]["lot"] = B.chance(0.5)   # (stripes along x or z)
				bld.append({"at": c + corner * 3.0, "s": Vector3(2.0, 2.4, 1.6), "tint": B.pick(TINTS), "kind": "booth", "blk": bi})
	# Height trim: scale the ordinary buildings so the city's value lands near the classic city's (sizes and
	# block types stay; the tower and the booths keep theirs).
	var fixed := 0.0
	var scal := 0.0
	for e in bld:
		if str(e.kind) == "b":
			scal += value(e.s)
		else:
			fixed += value(e.s)
	var f := clampf((float(classic().total) - fixed) / maxf(scal, 0.001), TRIM[0], TRIM[1])
	for e in bld:
		if str(e.kind) == "b":
			var sz: Vector3 = e.s
			e.s = Vector3(sz.x, sz.y * f, sz.z)
	for e in bld:
		var sz: Vector3 = e.s
		e.hp = roundi(bhp(sz.y) * sz.x * sz.z / BIG_HP) if e.get("big", false) else bhp(sz.y)
	var L := {"seed": s, "attempt": a, "fallback": false, "rot": rot, "spawn": spawn, "spread": GEN_SPREAD,
		"blocks": blocks, "bld": bld, "fails": {}, "trim": f}
	_finish(L)
	return L


## Totals and the hash (every layout).
static func _finish(L: Dictionary) -> void:
	var total := 0.0
	var near := 0.0
	var hits := 0
	for e in L.bld:
		var v := value(e.s)
		total += v
		hits += int(e.hp)
		if fdist(e.at, e.s, L.spawn) < NEAR_R:
			near += v
	L.total = total
	L.near = near
	L.hits = hits
	var key: Array = [L.seed, L.attempt, L.rot, L.spawn, L.spread]
	for b in L.blocks:
		key.append([b.b, b.t, b.get("lot", false)])
	for e in L.bld:
		key.append([e.at, e.s, e.tint, e.kind, e.blk, e.hp])
	L.hash = Seeded.layout_hash(key)


# ================================================================== check

## The validator: [] = fine, else the reasons (cheap rules first; the walk check runs only when they pass).
##   alley    two buildings closer than ALLEY, or one off its block's sidewalk square
##   spacing  SMUCKO TOWER and the parks not SPACING blocks apart
##   total    the city's value off the classic city's by more than TOTAL_TOL
##   hits     the city's hit points off the classic city's by more than HITS_TOL (how many blows it takes)
##   near     more than NEAR_CAP x the classic value within NEAR_R of the kaiju's spawn
##   spawn    a building on (or within SPAWN_CLEAR of) a kaiju spawn spot
##   reach    from the plaza, with a BODY_R body: a street point, a building face or a spawn spot can't be walked to
static func check(L: Dictionary) -> Array:
	var why: Array = []
	var C := classic()
	var bld: Array = L.bld
	for i in bld.size():
		var e: Dictionary = bld[i]
		var c := block_center(L.blocks[int(e.blk)].b)
		var at: Vector3 = e.at
		var sz: Vector3 = e.s
		if absf(at.x - c.x) + sz.x * 0.5 > WALK_HALF + 0.001 or absf(at.z - c.z) + sz.z * 0.5 > WALK_HALF + 0.001:
			why.append("alley")
			break
		var bad := false
		for j in range(i + 1, bld.size()):
			var o: Dictionary = bld[j]
			if (o.at as Vector3).distance_to(at) < BLOCK + 2.0 and gap(at, sz, o.at, o.s) < ALLEY - 0.001:
				bad = true
				break
		if bad:
			why.append("alley")
			break
	var special: Array = []
	for b in L.blocks:
		if str(b.t) in ["tower", "park"]:
			special.append(b.b)
	for i in special.size():
		for j in range(i + 1, special.size()):
			if cheb(special[i], special[j]) < SPACING:
				if not why.has("spacing"):
					why.append("spacing")
	if absf(float(L.total) / float(C.total) - 1.0) > TOTAL_TOL:
		why.append("total")
	if absf(float(L.hits) / float(C.hits) - 1.0) > HITS_TOL:
		why.append("hits")
	if float(L.near) > float(C.near) * NEAR_CAP:
		why.append("near")
	var spots := spawn_spots(L)
	for p in spots:
		for e in bld:
			if fdist(e.at, e.s, p) < SPAWN_CLEAR:
				if not why.has("spawn"):
					why.append("spawn")
	if why.is_empty():
		var un := unreachable(L)
		if not un.is_empty():
			why.append("reach")
	return why


## The points the walk check wants reachable from the plaza that can't be (labels), with a BODY_R body.
static func unreachable(L: Dictionary) -> Array:
	var w = walk_grid(L)
	var pts: Array = [Vector2.ZERO]
	var names: Array = ["plaza"]
	for x in STREETS:
		for k in 61:
			var z := -30.0 + k
			pts.append(Vector2(x, z))
			names.append("street x%d z%d" % [int(x), int(z)])
			pts.append(Vector2(z, x))
			names.append("street z%d x%d" % [int(x), int(z)])
	for p in spawn_spots(L):
		pts.append(Vector2(p.x, p.z))
		names.append("kaiju spawn %d,%d" % [int(p.x), int(p.z)])
	for i in L.bld.size():
		var e: Dictionary = L.bld[i]
		var at: Vector3 = e.at
		var sz: Vector3 = e.s
		var ox := sz.x * 0.5 + BODY_R + 0.14
		var oz := sz.z * 0.5 + BODY_R + 0.14
		for d in [Vector2(ox, 0), Vector2(-ox, 0), Vector2(0, oz), Vector2(0, -oz)]:
			pts.append(Vector2(at.x, at.z) + d)
			names.append("building %d face %s" % [i, str(d.sign())])
	var out: Array = []
	for k in w.unreachable(pts):
		out.append(names[k])
	return out


## The walk grid of a layout (scripts/procgen/walk.gd): the buildings, the board's edge.
static func walk_grid(L: Dictionary):
	var w = Walk.new(GRID, CELL, BODY_R)
	w.snap = 0.3   # (a face point in a shut alley must not snap out to the street)
	w.block_border()
	for e in L.bld:
		var at: Vector3 = e.at
		var sz: Vector3 = e.s
		w.block_rect(Rect2(at.x - sz.x * 0.5, at.z - sz.z * 0.5, sz.x, sz.z))
	return w


# ================================================================== helpers

## Where the kaiju start: one in the middle of its edge, two either side (spread apart).
static func spawn_spots(L: Dictionary) -> Array:
	var out: Array = [L.spawn]
	for k in 2:
		out.append(spawn_at(L, k, 2))
	return out


## Kaiju k of n's spawn: along its edge, turned with it.
static func spawn_at(L: Dictionary, k: int, n: int) -> Vector3:
	var off: Vector3 = Seeded.rotate_n(Vector3((k - (n - 1) * 0.5) * float(L.spread), 0, 0), int(L.rot), 4)
	return (L.spawn as Vector3) + off


## A building's hit points from its height: 2 (a shed) to 4 (a tower); the city has to last a 6-7 minute fight.
## (Generated buildings add a footprint bonus on top: _gen.)
static func bhp(h: float) -> int:
	return 2 + int(h / 3.5)


static func value(s: Vector3) -> float:
	return s.y * (s.x * s.z) / 10.0


static func block_of(p: Vector3) -> Vector2i:
	return Vector2i(roundi(p.x / BLOCK), roundi(p.z / BLOCK))


static func block_center(b: Vector2i) -> Vector3:
	return Vector3(b.x * BLOCK, 0, b.y * BLOCK)


static func cheb(a: Vector2i, b: Vector2i) -> int:
	return maxi(absi(a.x - b.x), absi(a.y - b.y))


## Footprint distance from p to a building (0 inside): the same as game.gd _bdist.
static func fdist(at: Vector3, s: Vector3, p: Vector3) -> float:
	var dx := maxf(0.0, absf(p.x - at.x) - s.x * 0.5)
	var dz := maxf(0.0, absf(p.z - at.z) - s.z * 0.5)
	return Vector2(dx, dz).length()


## The gap between two footprints (0 when they touch or overlap).
static func gap(a: Vector3, sa: Vector3, b: Vector3, sb: Vector3) -> float:
	var gx := maxf(0.0, absf(a.x - b.x) - (sa.x + sb.x) * 0.5)
	var gz := maxf(0.0, absf(a.z - b.z) - (sa.z + sb.z) * 0.5)
	return Vector2(gx, gz).length()
