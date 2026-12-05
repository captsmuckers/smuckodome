extends RefCounted
## A 2D occupancy grid of a floor plan (x, z) for procedural-level validators and simple bot routing:
## "can every spawn reach every objective", "how far is each team's walk", "who can see this spot".
## Guide: docs/designs/procgen.md. Precedents (left as they are): FIL _nav_grid / _nav_dir, games/deadline/grid.gd.
##
##   var w := Walk.new(Rect2(-20, -15, 40, 30), 0.5, 0.35)   # bounds (x, z), cell size m, body radius m
##   w.block_border()                                          # the bounds are walls
##   w.block_rect(Rect2(-2, -1, 4, 2))                         # a table: blocks walking AND sight
##   w.block_box(Vector2(5, 3), Vector2(4, 0.3), 0.6, false)   # a low hedge turned 0.6 rad: walking only
##   w.all_connected([spawn_a, spawn_b, flag])  ;  w.dist(spawn_a, flag)  ;  w.sees(guard, door)
##
## Two layers per cell:
##   WALK: the cell centre is within `radius` (the body) of an obstacle: a body standing there would overlap it.
##         Narrow gaps close on their own: a 0.6 m alley with radius 0.35 is not walkable.
##   SIGHT: the obstacle itself (no body inflation; any cell it touches), unless the obstacle was added with
##         sight = false (low walls, tables, water). Line of sight only looks at this layer.
## Cells are indexed c = cz * w + cx; cell_center(c) gives its middle. Points are Vector2(x, z); a Vector3 is
## accepted everywhere a point is (its x, z). Point queries snap a point standing in a WALK cell to the nearest
## free cell within `snap` m (default 1.0: spawns placed hard against a wall still count); none -> unreachable.
## Distances are 4-neighbour grid steps * cell (an upper bound: diagonals cost up to 1.41x): fine for comparing
## two teams' walks on a mirrored map, which is what validators do.
## Cost: building is O(cells under each obstacle); one BFS is O(cells) (100 x 60 = 6000 cells: ~2-4 ms in
## GDScript); distances() results are cached per start cell until the grid changes, so many queries from one
## spawn cost one BFS. Fine for 200-seed sweeps; build one Walk per floor per seed, not per query.

const WALK := 1
const SIGHT := 2

var origin := Vector2.ZERO      # world x, z of the grid's corner (bounds.position)
var cell := 0.5
var radius := 0.35
var w := 0
var h := 0
var snap := 1.0
var grid := PackedByteArray()   # per cell: WALK | SIGHT bits
var _bfs := {}                  # start cell -> PackedInt32Array of steps (-1 unreachable)


func _init(bounds: Rect2, cell_size := 0.5, body_radius := 0.35) -> void:
	origin = bounds.position
	cell = cell_size
	radius = body_radius
	w = maxi(int(ceil(bounds.size.x / cell - 0.0001)), 1)
	h = maxi(int(ceil(bounds.size.y / cell - 0.0001)), 1)
	grid.resize(w * h)


## A grid from a list: each item a Rect2 (blocks walk + sight), or {"rect": Rect2} / {"c": Vector2, "s":
## Vector2, "yaw": float} with optional "sight": false. border = true blocks along the bounds.
static func from_rects(bounds: Rect2, rects: Array, body_radius := 0.35, cell_size := 0.5, border := true):
	var g = load("res://scripts/procgen/walk.gd").new(bounds, cell_size, body_radius)
	if border:
		g.block_border()
	for r in rects:
		if r is Rect2:
			g.block_rect(r)
		elif r is Dictionary and r.has("rect"):
			g.block_rect(r.rect, bool(r.get("sight", true)))
		elif r is Dictionary:
			g.block_box(r.c, r.s, float(r.get("yaw", 0.0)), bool(r.get("sight", true)))
	return g


# ------------------------------------------------------------------ building

## An axis-aligned obstacle (x, z rect).
func block_rect(r: Rect2, sight := true) -> void:
	block_box(r.get_center(), r.size, 0.0, sight)


## A box of `size` (x, z) centred at c, turned by yaw (Node3D.rotation.y, radians). Exact round-cornered body
## inflation (the Minkowski sum with the body's circle), for any angle.
func block_box(c, size: Vector2, yaw := 0.0, sight := true) -> void:
	var cc := _p(c)
	var hx := size.x * 0.5
	var hz := size.y * 0.5
	var cs := cos(yaw)
	var sn := sin(yaw)
	var ext := Vector2(absf(hx * cs) + absf(hz * sn), absf(hx * sn) + absf(hz * cs)) + Vector2.ONE * (radius + cell)
	var touch := cell * 0.7072   # (a cell's half diagonal: the obstacle touches the cell)
	_each_cell(Rect2(cc - ext, ext * 2.0), func(k: int, p: Vector2) -> void:
		var d := p - cc
		# into the box's frame: local x axis is (cos, -sin) in (x, z), local z is (sin, cos) (rotation.y)
		var lx := absf(d.x * cs - d.y * sn) - hx
		var lz := absf(d.x * sn + d.y * cs) - hz
		var out := Vector2(maxf(lx, 0.0), maxf(lz, 0.0)).length()
		if out <= radius:
			grid[k] |= WALK
		if sight and out < touch:
			grid[k] |= SIGHT)
	_bfs.clear()


## A round obstacle (a tree, a pillar).
func block_circle(c, r: float, sight := true) -> void:
	var cc := _p(c)
	var e := Vector2.ONE * (r + radius + cell)
	var touch := cell * 0.7072
	_each_cell(Rect2(cc - e, e * 2.0), func(k: int, p: Vector2) -> void:
		var out := p.distance_to(cc) - r
		if out <= radius:
			grid[k] |= WALK
		if sight and out < touch:
			grid[k] |= SIGHT)
	_bfs.clear()


## The bounds are walls: cells within the body radius of the edge can't be stood in (sight is untouched).
func block_border() -> void:
	for k in w * h:
		var p := cell_center(k)
		var e := minf(minf(p.x - origin.x, origin.x + w * cell - p.x), minf(p.y - origin.y, origin.y + h * cell - p.y))
		if e <= radius:
			grid[k] |= WALK
	_bfs.clear()


## Carve: cells whose centre is in r become free (a door through a wall); `layers` = WALK | SIGHT by default.
func clear_rect(r: Rect2, layers := WALK | SIGHT) -> void:
	_each_cell(r, func(k: int, p: Vector2) -> void:
		if r.has_point(p):
			grid[k] &= ~layers)
	_bfs.clear()


func _each_cell(r: Rect2, fn: Callable) -> void:
	var x0 := clampi(int(floor((r.position.x - origin.x) / cell)), 0, w - 1)
	var x1 := clampi(int(floor((r.end.x - origin.x) / cell)), 0, w - 1)
	var z0 := clampi(int(floor((r.position.y - origin.y) / cell)), 0, h - 1)
	var z1 := clampi(int(floor((r.end.y - origin.y) / cell)), 0, h - 1)
	for cz in range(z0, z1 + 1):
		for cx in range(x0, x1 + 1):
			var k := cz * w + cx
			fn.call(k, cell_center(k))


# ------------------------------------------------------------------ cells

static func _p(v) -> Vector2:
	return Vector2(v.x, v.z) if v is Vector3 else v


## The cell a point is in; -1 outside the grid.
func cell_at(pt) -> int:
	var p := _p(pt)
	var cx := int(floor((p.x - origin.x) / cell))
	var cz := int(floor((p.y - origin.y) / cell))
	if cx < 0 or cz < 0 or cx >= w or cz >= h:
		return -1
	return cz * w + cx


func cell_center(k: int) -> Vector2:
	return origin + Vector2((k % w + 0.5) * cell, (k / w + 0.5) * cell)


func walkable(k: int) -> bool:
	return k >= 0 and k < w * h and grid[k] & WALK == 0


func is_free(pt) -> bool:
	return walkable(cell_at(pt))


## The walkable cell for a point: its own, else the nearest within `snap` m (ring by ring); -1 if none.
func free_cell_near(pt, max_r := -1.0) -> int:
	var p := _p(pt)
	var k := cell_at(p)
	if walkable(k):
		return k
	var rr := snap if max_r < 0.0 else max_r
	var best := -1
	var bd := INF
	var n := int(ceil(rr / cell)) + 1
	var cx := int(floor((p.x - origin.x) / cell))
	var cz := int(floor((p.y - origin.y) / cell))
	for dz in range(-n, n + 1):
		for dx in range(-n, n + 1):
			var x := cx + dx
			var z := cz + dz
			if x < 0 or z < 0 or x >= w or z >= h:
				continue
			var q := z * w + x
			if grid[q] & WALK:
				continue
			var d := cell_center(q).distance_to(p)
			if d <= rr and d < bd:
				bd = d
				best = q
	return best


func free_count() -> int:
	var n := 0
	for k in w * h:
		if grid[k] & WALK == 0:
			n += 1
	return n


# ------------------------------------------------------------------ walking (BFS, 4 neighbours)

## Steps from a start cell to every cell (-1 = can't get there). Cached until the grid changes: don't edit it.
func distances_from_cell(s: int) -> PackedInt32Array:
	if _bfs.has(s):
		return _bfs[s]
	var dist := PackedInt32Array()
	dist.resize(w * h)
	dist.fill(-1)
	if walkable(s):
		dist[s] = 0
		var q := PackedInt32Array()
		q.resize(w * h)
		q[0] = s
		var head := 0
		var tail := 1
		while head < tail:
			var u: int = q[head]
			head += 1
			var du: int = dist[u] + 1
			var ux := u % w
			if ux > 0 and dist[u - 1] < 0 and grid[u - 1] & WALK == 0:
				dist[u - 1] = du
				q[tail] = u - 1
				tail += 1
			if ux < w - 1 and dist[u + 1] < 0 and grid[u + 1] & WALK == 0:
				dist[u + 1] = du
				q[tail] = u + 1
				tail += 1
			if u >= w and dist[u - w] < 0 and grid[u - w] & WALK == 0:
				dist[u - w] = du
				q[tail] = u - w
				tail += 1
			if u + w < w * h and dist[u + w] < 0 and grid[u + w] & WALK == 0:
				dist[u + w] = du
				q[tail] = u + w
				tail += 1
	_bfs[s] = dist
	return dist


## distances_from_cell() from a point (snapped); all -1 if the point has no free cell near it.
func distances(from) -> PackedInt32Array:
	var s := free_cell_near(from)
	if s < 0:
		var none := PackedInt32Array()
		none.resize(w * h)
		none.fill(-1)
		return none
	return distances_from_cell(s)


## Walking distance in metres (grid steps * cell); -1 if b can't be reached from a.
func dist(a, b) -> float:
	var s := free_cell_near(a)
	var t := free_cell_near(b)
	if s < 0 or t < 0:
		return -1.0
	var d: int = distances_from_cell(s)[t]
	return float(d) * cell if d >= 0 else -1.0


func connected(a, b) -> bool:
	return dist(a, b) >= 0.0


## Every point reachable from every other (one BFS from the first).
func all_connected(points: Array) -> bool:
	return unreachable(points).is_empty()


## Indices of the points that can't be reached from points[0] (or have no free cell near them).
func unreachable(points: Array) -> Array:
	var out: Array = []
	if points.is_empty():
		return out
	var s := free_cell_near(points[0])
	if s < 0:
		return range(points.size())
	var d := distances_from_cell(s)
	for i in range(1, points.size()):
		var t := free_cell_near(points[i])
		if t < 0 or d[t] < 0:
			out.append(i)
	return out


## How many free cells can be walked to from a point (compare with free_count() for sealed-off pockets).
func reach_count(from) -> int:
	var n := 0
	for v in distances(from):
		if v >= 0:
			n += 1
	return n


## A walking route a -> b as cell centres (a's cell first); empty if none. For bots: aim at path[3] or so.
func path(a, b) -> PackedVector2Array:
	var out := PackedVector2Array()
	var s := free_cell_near(b)   # BFS from the goal, then walk downhill from the start
	var t := free_cell_near(a)
	if s < 0 or t < 0:
		return out
	var d := distances_from_cell(s)
	if d[t] < 0:
		return out
	var u := t
	out.append(cell_center(u))
	while d[u] > 0:
		var ux := u % w
		for v in [u - 1 if ux > 0 else -1, u + 1 if ux < w - 1 else -1, u - w, u + w]:
			if v >= 0 and v < w * h and d[v] == d[u] - 1:
				u = v
				break
		out.append(cell_center(u))
	return out


# ------------------------------------------------------------------ sight

## Grid line of sight a -> b: no SIGHT cell on the segment (every cell it passes through, Amanatides-Woo).
## The two end cells are not checked (someone standing against a wall can still look out).
func sees(a, b) -> bool:
	var p := (_p(a) - origin) / cell
	var q := (_p(b) - origin) / cell
	var x := int(floor(p.x))
	var z := int(floor(p.y))
	var ex := int(floor(q.x))
	var ez := int(floor(q.y))
	var d := q - p
	var sx := 1 if d.x > 0.0 else -1
	var sz := 1 if d.y > 0.0 else -1
	var tdx := absf(1.0 / d.x) if d.x != 0.0 else INF
	var tdz := absf(1.0 / d.y) if d.y != 0.0 else INF
	var tx: float = ((floor(p.x) + 1.0 - p.x) if sx > 0 else (p.x - floor(p.x))) * tdx if d.x != 0.0 else INF
	var tz: float = ((floor(p.y) + 1.0 - p.y) if sz > 0 else (p.y - floor(p.y))) * tdz if d.y != 0.0 else INF
	if x == ex and z == ez:
		return true
	var guard := absi(ex - x) + absi(ez - z) + 2
	while guard > 0:
		guard -= 1
		if tx < tz:
			x += sx
			tx += tdx
		else:
			z += sz
			tz += tdz
		if x == ex and z == ez:
			return true
		if x >= 0 and z >= 0 and x < w and z < h and grid[z * w + x] & SIGHT:
			return false
	return true


## The cells seen from `from` looking along `dir` (x, z), within fov_deg (full cone angle; 360 = all round)
## and max_dist m: cell centres in the cone that sees() reaches. Cost ~ cells in the cone * their distance.
func visible_cells(from, dir, fov_deg: float, max_dist: float) -> PackedInt32Array:
	var out := PackedInt32Array()
	var p := _p(from)
	var fwd := _p(dir).normalized() if _p(dir).length() > 0.0 else Vector2(0, -1)
	var cos_half := cos(deg_to_rad(clampf(fov_deg, 0.0, 360.0) * 0.5))
	var md2 := max_dist * max_dist
	var x0 := clampi(int(floor((p.x - max_dist - origin.x) / cell)), 0, w - 1)
	var x1 := clampi(int(floor((p.x + max_dist - origin.x) / cell)), 0, w - 1)
	var z0 := clampi(int(floor((p.y - max_dist - origin.y) / cell)), 0, h - 1)
	var z1 := clampi(int(floor((p.y + max_dist - origin.y) / cell)), 0, h - 1)
	for cz in range(z0, z1 + 1):
		for cx in range(x0, x1 + 1):
			var k := cz * w + cx
			var c := cell_center(k)
			var v := c - p
			var l2 := v.length_squared()
			if l2 > md2:
				continue
			if l2 > 1e-6 and fov_deg < 360.0 and v.dot(fwd) < cos_half * sqrt(l2):
				continue
			if sees(p, c):
				out.append(k)
	return out


## Cell indices -> their centres.
func centers(cells: PackedInt32Array) -> PackedVector2Array:
	var out := PackedVector2Array()
	for k in cells:
		out.append(cell_center(k))
	return out


## For a failing lab: the grid as text ('#' walk+sight, 'o' walk only, '.' free; marks = {cell: char}).
func ascii(marks := {}) -> String:
	var lines: Array = []
	for cz in h:
		var row := ""
		for cx in w:
			var k := cz * w + cx
			row += str(marks[k]) if marks.has(k) else ("#" if grid[k] & SIGHT else ("o" if grid[k] & WALK else "."))
		lines.append(row)
	return "\n".join(PackedStringArray(lines))
