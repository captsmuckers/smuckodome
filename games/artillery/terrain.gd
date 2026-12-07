extends RefCounted
## ARTILLERY (working title): the destructible terrain, a 2D density grid in the x-y plane (design 5.1).
## - Cells are CELL m square; `d` holds a density byte per cell (0 = air, 255 = solid, the surface is where it
##   crosses SOLID). Densities are smooth near the surface, so marching squares (terrain_mesh.gd) draws smooth
##   slopes and the physics (sim.gd) samples the same bilinear field the mesh shows.
## - `m` holds a material byte per cell: SOIL, ROCK (a blast cuts it at ROCK_K of the radius), STEEL (never cut).
## - Blasts are stamped with integer inputs (centre and radius in 1/16 m), so every peer that applies the same
##   events in the same order gets the same bytes. The server sends them as ordered events and checks a hash
##   per CHUNK x CHUNK block after every turn (game.gd); a peer whose chunk differs is sent that chunk.
## - Levels: gen_island() is the seeded generator (LevelSeed / Seeded, scripts/procgen/), gen_test() the
##   hand-built test map. Both are pure functions of their inputs (no randf()).
## The world: x from 0 (left) to width_m(), y from 0 (seabed) up; the sea starts at SEA0.

const Seeded = preload("res://scripts/procgen/seeded.gd")

const CELL := 0.25
const INV := 4.0               # 1 / CELL
const CHUNK := 64              # cells per chunk side (16 m)
const SOLID := 128
const SOIL := 0
const ROCK := 1
const STEEL := 2
const MAT_MASK := 3
const SCORCH := 16             # flag: a blast's rim (drawn as bare dirt, no grass)
const ROCK_K := 0.55           # a blast cuts rock to this share of its radius
const SEA0 := 6.0              # the sea's starting level (m)
const HEIGHT_M := 64.0

var w := 0                     # cells across
var h := 0                     # cells up
var d := PackedByteArray()
var m := PackedByteArray()
var seq := 0                   # last terrain event applied
var map_id := ""
var seed_n := 0
var squads := 0


func setup(wc: int, hc: int) -> void:
	w = wc
	h = hc
	d = PackedByteArray()
	d.resize(w * h)
	d.fill(0)
	m = PackedByteArray()
	m.resize(w * h)
	m.fill(SOIL)
	seq = 0


func width_m() -> float:
	return w * CELL


func height_m() -> float:
	return h * CELL


func chunks_x() -> int:
	return (w + CHUNK - 1) / CHUNK


func chunks_y() -> int:
	return (h + CHUNK - 1) / CHUNK


func dens(i: int, j: int) -> int:
	if i < 0 or j < 0 or i >= w or j >= h:
		return 0
	return d[j * w + i]


func mat(i: int, j: int) -> int:
	if i < 0 or j < 0 or i >= w or j >= h:
		return SOIL
	return m[j * w + i]


## The density field at a point (bilinear between cell centres), 0..255.
func sample(x: float, y: float) -> float:
	var fx := x * INV - 0.5
	var fy := y * INV - 0.5
	var i0 := int(floor(fx))
	var j0 := int(floor(fy))
	var tx := fx - i0
	var ty := fy - j0
	if i0 < 0 or j0 < 0 or i0 + 1 >= w or j0 + 1 >= h:
		var a := float(dens(i0, j0))
		var b := float(dens(i0 + 1, j0))
		var c := float(dens(i0, j0 + 1))
		var e := float(dens(i0 + 1, j0 + 1))
		return lerpf(lerpf(a, b, tx), lerpf(c, e, tx), ty)
	var k := j0 * w + i0
	return lerpf(lerpf(d[k], d[k + 1], tx), lerpf(d[k + w], d[k + w + 1], tx), ty)


func solid(x: float, y: float) -> bool:
	return sample(x, y) >= SOLID


## Outward surface normal at a point (from solid towards air), from the density gradient.
func normal(x: float, y: float) -> Vector2:
	var e := 0.3
	var n := Vector2(sample(x - e, y) - sample(x + e, y), sample(x, y - e) - sample(x, y + e))
	return n.normalized() if n.length() > 0.001 else Vector2.UP


# ------------------------------------------------------------------ stamps (every peer, same ints = same bytes)

## Blast a round hole: centre (qx, qy) and radius qr in 1/16 m. Returns the chunk ids it touched.
func crater_q(qx: int, qy: int, qr: int) -> Array:
	var r := qr / 16.0
	var cx := qx / 16.0
	var cy := qy / 16.0
	var i0 := maxi(0, int(floor((cx - r - 0.5) * INV)))
	var i1 := mini(w - 1, int(ceil((cx + r + 0.5) * INV)))
	var j0 := maxi(0, int(floor((cy - r - 0.5) * INV)))
	var j1 := mini(h - 1, int(ceil((cy + r + 0.5) * INV)))
	if i0 > i1 or j0 > j1:
		return []
	for j in range(j0, j1 + 1):
		var my := j * 4 + 2 - qy
		var row := j * w
		for i in range(i0, i1 + 1):
			var k := row + i
			var cur: int = d[k]
			if cur == 0:
				continue
			var mt: int = m[k] & MAT_MASK
			if mt == STEEL:
				continue
			var mx := i * 4 + 2 - qx
			var dist := sqrt(float(mx * mx + my * my)) / 16.0
			var rr := r * (ROCK_K if mt == ROCK else 1.0)
			var f := int(clampf(128.0 + (dist - rr) * 512.0, 0.0, 255.0))
			if f < cur:
				d[k] = f
			if dist < rr + 0.75:
				m[k] = m[k] | SCORCH
	return chunks_in(i0, j0, i1, j1)


## Add a plate of hard ground (a steel plate): centre (qx, qy), half sizes qhw x qhh, all in 1/16 m. Same ints,
## same bytes on every peer. Returns the chunk ids it touched.
func plate_q(qx: int, qy: int, qhw: int, qhh: int) -> Array:
	var cx := qx / 16.0
	var cy := qy / 16.0
	var hw := qhw / 16.0
	var hh := qhh / 16.0
	var i0 := maxi(0, int(floor((cx - hw - 0.5) * INV)))
	var i1 := mini(w - 1, int(ceil((cx + hw + 0.5) * INV)))
	var j0 := maxi(0, int(floor((cy - hh - 0.5) * INV)))
	var j1 := mini(h - 1, int(ceil((cy + hh + 0.5) * INV)))
	if i0 > i1 or j0 > j1:
		return []
	for j in range(j0, j1 + 1):
		var my := absi(j * 4 + 2 - qy) / 16.0
		for i in range(i0, i1 + 1):
			var mx := absi(i * 4 + 2 - qx) / 16.0
			var inside := minf(hw - mx, hh - my)
			var f := int(clampf(128.0 + inside * 512.0, 0.0, 255.0))
			var k := j * w + i
			if f > d[k]:
				d[k] = f
				if f >= SOLID:
					m[k] = ROCK
	return chunks_in(i0, j0, i1, j1)


## Chunk ids covering the cell box (one cell of margin: marching squares reads the neighbour's first column).
func chunks_in(i0: int, j0: int, i1: int, j1: int) -> Array:
	var out: Array = []
	var cxn := chunks_x()
	for cy in range(maxi(0, (j0 - 1) / CHUNK), mini(chunks_y() - 1, (j1 + 1) / CHUNK) + 1):
		for cx in range(maxi(0, (i0 - 1) / CHUNK), mini(cxn - 1, (i1 + 1) / CHUNK) + 1):
			out.append(cy * cxn + cx)
	return out


static func q(v: float) -> int:
	return int(round(v * 16.0))


# ------------------------------------------------------------------ hashes and transfer

## The hash of one chunk's bytes (density + material).
func chunk_hash(cid: int) -> int:
	return hash(chunk_bytes(cid))


func chunk_bytes(cid: int) -> PackedByteArray:
	var cxn := chunks_x()
	var cx := cid % cxn
	var cy := cid / cxn
	var i0 := cx * CHUNK
	var i1 := mini(w, i0 + CHUNK)
	var out := PackedByteArray()
	for j in range(cy * CHUNK, mini(h, cy * CHUNK + CHUNK)):
		out.append_array(d.slice(j * w + i0, j * w + i1))
	for j in range(cy * CHUNK, mini(h, cy * CHUNK + CHUNK)):
		out.append_array(m.slice(j * w + i0, j * w + i1))
	return out


func set_chunk_bytes(cid: int, b: PackedByteArray) -> void:
	var cxn := chunks_x()
	var cx := cid % cxn
	var cy := cid / cxn
	var i0 := cx * CHUNK
	var n := mini(w, i0 + CHUNK) - i0
	var rows := mini(h, cy * CHUNK + CHUNK) - cy * CHUNK
	if b.size() != n * rows * 2:
		return
	var o := 0
	for r in rows:
		var j := cy * CHUNK + r
		for i in n:
			d[j * w + i0 + i] = b[o]
			o += 1
	for r in rows:
		var j := cy * CHUNK + r
		for i in n:
			m[j * w + i0 + i] = b[o]
			o += 1


func all_hashes() -> PackedInt32Array:
	var out := PackedInt32Array()
	for cid in chunks_x() * chunks_y():
		out.append(chunk_hash(cid))
	return out


func full_hash() -> int:
	return hash(d) ^ (hash(m) * 31)


## The whole grid for a late joiner (a few KB).
func pack() -> Dictionary:
	return {"w": w, "h": h, "seq": seq, "map": map_id, "seed": seed_n, "squads": squads,
		"d": d.compress(FileAccess.COMPRESSION_DEFLATE), "m": m.compress(FileAccess.COMPRESSION_DEFLATE)}


func unpack(p: Dictionary) -> void:
	setup(int(p.w), int(p.h))
	d = (p.d as PackedByteArray).decompress(w * h, FileAccess.COMPRESSION_DEFLATE)
	m = (p.m as PackedByteArray).decompress(w * h, FileAccess.COMPRESSION_DEFLATE)
	seq = int(p.seq)
	map_id = str(p.map)
	seed_n = int(p.seed)
	squads = int(p.squads)


# ------------------------------------------------------------------ levels

## Build a level: "island" (generated from the seed; seed 0 = the hand-built test map) or "test".
func generate(map: String, s: int, n_squads: int) -> void:
	map_id = map
	seed_n = s
	squads = clampi(n_squads, 2, 6)
	if map == "test" or s == 0:
		gen_test()
	else:
		gen_island(s, squads)


## Width grows with the squads: 80 m for 2, 100 m for 4, 120 m for 6 (units stay readable: design review 2026-12-07).
static func island_width(n: int) -> float:
	return 60.0 + 10.0 * clampi(n, 2, 6)


## The seeded generator (design 5.4, the base "island" theme): a 1D height profile from a few octaves of value
## noise, cut into 2-4 islands by sea gaps, with caves and rock pockets from 2D noise.
func gen_island(s: int, n: int) -> void:
	var wm := island_width(n)
	setup(int(wm * INV), int(HEIGHT_M * INV))
	var rng := Seeded.new(s, ["art_land"])
	var oct: Array = []
	for o in [[24.0, 7.0], [9.0, 2.8], [3.2, 0.9]]:
		var pts := PackedFloat32Array()
		for k in int(wm / o[0]) + 3:
			pts.append(rng.f(-1.0, 1.0) * o[1])
		oct.append([o[0], pts])
	var base := rng.f(18.0, 23.0)
	# islands: k gaps through the land, roughly evenly spaced
	var islands := clampi(n / 2 + rng.i(0, 1), 2, 3)
	var gaps: Array = []
	for g in islands - 1:
		var gx := wm * (g + 1) / islands + rng.f(-0.06, 0.06) * wm
		gaps.append([gx, rng.f(2.0, 3.5)])
	var heights := PackedFloat32Array()
	heights.resize(w)
	for i in w:
		var x := (i + 0.5) * CELL
		var hh := base
		for o in oct:
			hh += _vnoise1(o[1], x / float(o[0]))
		for g in gaps:
			var dx := absf(x - float(g[0]))
			var hw := float(g[1])
			if dx < hw + 4.5:
				var t := clampf((dx - hw) / 4.5, 0.0, 1.0)
				hh = lerpf(SEA0 - 4.0, hh, t * t * (3.0 - 2.0 * t))
		var edge := minf(x, wm - x)
		if edge < 8.0:
			var t2 := clampf((edge - 2.0) / 6.0, 0.0, 1.0)
			hh = lerpf(SEA0 - 4.0, hh, t2 * t2 * (3.0 - 2.0 * t2))
		heights[i] = clampf(hh, 1.0, HEIGHT_M - 14.0)
	# 2D noise: caves and rock
	var cave := _grid2(rng, wm, HEIGHT_M, 5.0)
	var rock := _grid2(Seeded.new(s, ["art_rock"]), wm, HEIGHT_M, 7.0)
	for i in w:
		var x := (i + 0.5) * CELL
		var hh: float = heights[i]
		var jt := mini(h, int(ceil((hh + 0.5) * INV)))
		for j in jt:
			var y := (j + 0.5) * CELL
			var depth := hh - y
			var v := clampf(128.0 + depth * 512.0, 0.0, 255.0)
			if depth > 2.5 and y > SEA0 + 1.0:
				var cn := _vnoise2(cave, x / 5.0, y / 5.0)
				var wgt := clampf((depth - 2.5) / 1.5, 0.0, 1.0)
				var cv := clampf(128.0 + (0.7 - cn) * 1400.0, 0.0, 255.0)   # (caves where the noise is high: ~20% of the deep ground)
				v = minf(v, lerpf(255.0, cv, wgt))
			var k := j * w + i
			d[k] = int(v)
			if depth > 3.0 and _vnoise2(rock, x / 7.0, y / 7.0) > 0.45:
				m[k] = ROCK


## The hand-built test map (seed 0): two hills with a tunnel, a sea gap with a bridge over it, a mountain with a
## cave, a rock pillar. 104 m wide whatever the squad count (sized for ~4 squads, so units read at 1080p).
func gen_test() -> void:
	setup(int(104.0 * INV), int(HEIGHT_M * INV))
	var prof := [[0, -2], [6, 12], [14, 16], [24, 17], [29, 24], [34, 25], [38, 15], [42, 14], [45, 2], [53, 2],
		[56, 15], [64, 18], [68, 28], [72, 29], [76, 18], [86, 16], [93, 19], [98, 10], [104, -2]]
	for i in w:
		var x := (i + 0.5) * CELL
		var hh := 0.0
		for k in prof.size() - 1:
			var a: Array = prof[k]
			var b: Array = prof[k + 1]
			if x >= float(a[0]) and x <= float(b[0]):
				var t := (x - float(a[0])) / float(b[0] - a[0])
				t = t * t * (3.0 - 2.0 * t)
				hh = lerpf(float(a[1]), float(b[1]), t)
				break
		var jt := mini(h, int(ceil((hh + 0.5) * INV)))
		for j in jt:
			var y := (j + 0.5) * CELL
			d[j * w + i] = int(clampf(128.0 + (hh - y) * 512.0, 0.0, 255.0))
	_add_rect(Rect2(41.0, 20.0, 16.0, 1.5))     # the bridge over the gap
	_add_rect(Rect2(41.0, 14.0, 1.5, 6.5))      # its piers
	_add_rect(Rect2(55.5, 14.0, 1.5, 6.5))
	_add_circle(Vector2(89.0, 18.0), 3.5)
	for k in 11:   # the tunnel through the first hill
		_carve_circle(Vector2(14.0 + k, 11.5 + k * 0.08), 1.5)
	_carve_circle(Vector2(70.0, 21.0), 3.0)     # the cave in the mountain
	for j in range(int(17.0 * INV), int(26.0 * INV)):   # a rock pillar
		for i in range(int(30.0 * INV), int(32.5 * INV)):
			m[j * w + i] = ROCK


func _add_rect(r: Rect2) -> void:
	for j in range(maxi(0, int((r.position.y - 1.0) * INV)), mini(h, int((r.end.y + 1.0) * INV))):
		for i in range(maxi(0, int((r.position.x - 1.0) * INV)), mini(w, int((r.end.x + 1.0) * INV))):
			var x := (i + 0.5) * CELL
			var y := (j + 0.5) * CELL
			var inside := minf(minf(x - r.position.x, r.end.x - x), minf(y - r.position.y, r.end.y - y))
			var v := int(clampf(128.0 + inside * 512.0, 0.0, 255.0))
			var k := j * w + i
			if v > d[k]:
				d[k] = v


func _add_circle(c: Vector2, r: float) -> void:
	for j in range(maxi(0, int((c.y - r - 1.0) * INV)), mini(h, int((c.y + r + 1.0) * INV))):
		for i in range(maxi(0, int((c.x - r - 1.0) * INV)), mini(w, int((c.x + r + 1.0) * INV))):
			var p := Vector2((i + 0.5) * CELL, (j + 0.5) * CELL)
			var v := int(clampf(128.0 + (r - p.distance_to(c)) * 512.0, 0.0, 255.0))
			var k := j * w + i
			if v > d[k]:
				d[k] = v


func _carve_circle(c: Vector2, r: float) -> void:
	crater_q(q(c.x), q(c.y), q(r))


# ------------------------------------------------------------------ noise (seeded, deterministic)

static func _vnoise1(pts: PackedFloat32Array, t: float) -> float:
	var i := int(floor(t))
	var f := t - i
	f = f * f * (3.0 - 2.0 * f)
	var a := pts[clampi(i, 0, pts.size() - 1)]
	var b := pts[clampi(i + 1, 0, pts.size() - 1)]
	return lerpf(a, b, f)


static func _grid2(rng, wm: float, hm: float, step: float) -> Dictionary:
	var gw := int(wm / step) + 3
	var gh := int(hm / step) + 3
	var v := PackedFloat32Array()
	for k in gw * gh:
		v.append(rng.f(0.0, 1.0))
	return {"w": gw, "h": gh, "v": v}


static func _vnoise2(g: Dictionary, x: float, y: float) -> float:
	var i := clampi(int(floor(x)), 0, int(g.w) - 2)
	var j := clampi(int(floor(y)), 0, int(g.h) - 2)
	var fx := clampf(x - i, 0.0, 1.0)
	var fy := clampf(y - j, 0.0, 1.0)
	fx = fx * fx * (3.0 - 2.0 * fx)
	fy = fy * fy * (3.0 - 2.0 * fy)
	var v: PackedFloat32Array = g.v
	var gw: int = g.w
	return lerpf(lerpf(v[j * gw + i], v[j * gw + i + 1], fx), lerpf(v[(j + 1) * gw + i], v[(j + 1) * gw + i + 1], fx), fy)


# ------------------------------------------------------------------ standing spots and spawns

## Spots a unit can stand on: a surface with ~1.8 m of air above it, flat-ish, well above the sea.
func stand_spots(sea := SEA0) -> Array:
	var out: Array = []
	var x := 2.0
	while x < width_m() - 2.0:
		var y := height_m() - 1.0
		var was_air := true
		var air_run := 0.0
		while y > sea + 2.0:
			var s := solid(x, y)
			if s and was_air and air_run >= 1.8:
				var top := _refine(x, y, y + 0.25)
				if _flat(x, top) and _clear(x, top):
					out.append(Vector2(x, top))
			if s:
				air_run = 0.0
			else:
				air_run += 0.25
			was_air = not s
			y -= 0.25
		x += 0.75
	return out


## The surface between a solid y_lo and an air y_hi (a few bisections).
func _refine(x: float, y_lo: float, y_hi: float) -> float:
	for k in 5:
		var mid := (y_lo + y_hi) * 0.5
		if solid(x, mid):
			y_lo = mid
		else:
			y_hi = mid
	return y_hi


func _flat(x: float, y: float) -> bool:
	for dx in [-0.5, 0.5]:
		if solid(x + dx, y + 0.5) or not solid(x + dx, y - 0.9):
			return false
	return true


func _clear(x: float, y: float) -> bool:
	for yy in [0.4, 0.9, 1.4]:
		for xx in [-0.25, 0.0, 0.25]:
			if solid(x + xx, y + yy):
				return false
	return true


## Spawn spots for n_squads x units, spread out (seeded): returns [[Vector2, ...] per squad].
## Units of different squads are interleaved along the map, as in the genre.
func spawns(s: int, n_squads: int, units: int) -> Array:
	var cands := stand_spots()
	var rng := Seeded.new(s, ["art_spawns", n_squads, units])
	cands = rng.shuffled(cands)
	var need := n_squads * units
	var picked: Array = []
	var gap := 9.0
	while picked.size() < need and gap > 1.0:
		for c in cands:
			if picked.size() >= need:
				break
			var ok := true
			for p in picked:
				if (p as Vector2).distance_to(c) < gap:
					ok = false
					break
			if ok:
				picked.append(c)
		gap *= 0.7
	while picked.size() < need:   # (a broken map: stack them; the lab flags it)
		picked.append(Vector2(width_m() * 0.5, height_m() - 4.0))
	picked.sort_custom(func(a, b): return a.x < b.x)
	var order: Array = []
	for k in need:
		order.append(k % n_squads)
	order = rng.shuffled(order)
	var out: Array = []
	for k in n_squads:
		out.append([])
	for k in need:
		(out[order[k]] as Array).append(picked[k])
	return out


## The top surface at x (the first solid point from the sky down).
func top_at(x: float) -> float:
	var y := height_m() - 0.5
	while y > 0.0 and not solid(x, y):
		y -= 0.25
	return _refine(x, y, y + 0.25)


## The highest solid point on the map (sudden death: the tide must pass it).
func top_y() -> float:
	for j in range(h - 1, -1, -1):
		var row := j * w
		for i in w:
			if d[row + i] >= SOLID:
				return (j + 1) * CELL
	return 0.0
