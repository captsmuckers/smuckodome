extends RefCounted
## DEADLINE: the walk grid over floor.gd's layout (server: the coworkers' flow field and the bots' paths).

const Floor = preload("res://games/deadline/floor.gd")

## Bits of open edges per cell: 1 east (+x), 2 west (-x), 4 south (+z), 8 north (-z).
## Built once per peer; door edges are listed per door so they can open later.
var room := PackedInt32Array()     # cell -> room (-1 = not floor)
var open := PackedInt32Array()     # cell -> open-edge bits
var door_edges: Array = []         # door index -> [[cell, bit, other cell, other bit], ...] (last = elevator)

func _init() -> void:
	var n: int = Floor.W * Floor.H
	room.resize(n)
	open.resize(n)
	for c in n:
		var p: Vector2 = Floor.center(c)
		room[c] = Floor.room_at(p.x, p.y)
	var blocked := {}
	for b in Floor.blocks():
		for x in range(b[0], b[1]):
			for z in range(b[2], b[3]):
				var c := Floor.cell_at(x + 0.5, z + 0.5)
				if c >= 0:
					blocked[c] = true
	for c in n:
		if room[c] < 0 or blocked.has(c):
			continue
		var i: int = c % Floor.W
		var j: int = c / Floor.W
		var bits := 0
		if i + 1 < Floor.W and _ok(c + 1, blocked):
			bits |= 1
		if i > 0 and _ok(c - 1, blocked):
			bits |= 2
		if j + 1 < Floor.H and _ok(c + Floor.W, blocked):
			bits |= 4
		if j > 0 and _ok(c - Floor.W, blocked):
			bits |= 8
		open[c] = bits
	for wl in Floor.WALLS + Floor.OUTER:
		_close_line(wl[0], int(wl[1]), int(wl[2]), int(wl[3]))
	for d in Floor.DOORS + [Floor.ELEVATOR_DOOR]:
		var edges: Array = []
		for k in range(int(d[6]), int(d[7])):
			var e := _edge(d[4], int(d[5]), k)
			if not e.is_empty() and room[e[0]] >= 0 and room[e[2]] >= 0 and not blocked.has(e[0]) and not blocked.has(e[2]):
				edges.append(e)
		door_edges.append(edges)

func _ok(c: int, blocked: Dictionary) -> bool:
	return room[c] >= 0 and not blocked.has(c)

## The edge across a wall line at one metre step k: [cell a, bit a->b, cell b, bit b->a]
func _edge(axis: String, coord: int, k: int) -> Array:
	if axis == "z":
		var a := Floor.cell_at(k + 0.5, coord - 0.5)
		var b := Floor.cell_at(k + 0.5, coord + 0.5)
		if a < 0 or b < 0:
			return []
		return [a, 4, b, 8]
	var a2 := Floor.cell_at(coord - 0.5, k + 0.5)
	var b2 := Floor.cell_at(coord + 0.5, k + 0.5)
	if a2 < 0 or b2 < 0:
		return []
	return [a2, 1, b2, 2]

func _close_line(axis: String, coord: int, from: int, to: int) -> void:
	for k in range(from, to):
		var e := _edge(axis, coord, k)
		if e.is_empty():
			continue
		open[e[0]] &= ~int(e[1])
		open[e[2]] &= ~int(e[3])

func set_door(d: int, is_open: bool) -> void:
	for e in door_edges[d]:
		if is_open:
			open[e[0]] |= int(e[1])
			open[e[2]] |= int(e[3])
		else:
			open[e[0]] &= ~int(e[1])
			open[e[2]] &= ~int(e[3])

func walkable(c: int) -> bool:
	return c >= 0 and open[c] != 0

## Breadth-first distances (in cells) from every source cell, through open edges.
func bfs(sources: Array) -> PackedInt32Array:
	var dist := PackedInt32Array()
	dist.resize(Floor.W * Floor.H)
	dist.fill(1 << 20)
	var q := PackedInt32Array()
	for s in sources:
		if s >= 0 and dist[s] > 0:
			dist[s] = 0
			q.append(s)
	var head := 0
	while head < q.size():
		var c: int = q[head]
		head += 1
		var bits: int = open[c]
		var nd: int = dist[c] + 1
		if bits & 1 and dist[c + 1] > nd:
			dist[c + 1] = nd
			q.append(c + 1)
		if bits & 2 and dist[c - 1] > nd:
			dist[c - 1] = nd
			q.append(c - 1)
		if bits & 4 and dist[c + Floor.W] > nd:
			dist[c + Floor.W] = nd
			q.append(c + Floor.W)
		if bits & 8 and dist[c - Floor.W] > nd:
			dist[c - Floor.W] = nd
			q.append(c - Floor.W)
	return dist

## Downhill direction on a distance field from (x, z): toward the lowest neighbour (diagonals
## only when both sides are open). ZERO when already at a source or nowhere to go.
func downhill(dist: PackedInt32Array, x: float, z: float) -> Vector2:
	var c := Floor.cell_at(x, z)
	if c < 0 or dist[c] >= (1 << 20):
		return Vector2.ZERO
	if dist[c] == 0:
		return Vector2.ZERO
	var bits: int = open[c]
	var best := c
	var bd: int = dist[c]
	for st in [[1, 1], [2, -1], [4, Floor.W], [8, -Floor.W]]:
		if bits & int(st[0]) and dist[c + int(st[1])] < bd:
			bd = dist[c + int(st[1])]
			best = c + int(st[1])
	# diagonals: east/west then south/north both open on both paths
	for dx in [[1, 1, 2], [2, -1, 1]]:
		for dz in [[4, Floor.W, 8], [8, -Floor.W, 4]]:
			if not (bits & int(dx[0]) and bits & int(dz[0])):
				continue
			var cx: int = c + int(dx[1])
			var cz: int = c + int(dz[1])
			var diag: int = c + int(dx[1]) + int(dz[1])
			if open[cx] & int(dz[0]) and open[cz] & int(dx[0]) and dist[diag] < bd:
				bd = dist[diag]
				best = diag
	if best == c:
		return Vector2.ZERO
	return (Floor.center(best) - Vector2(x, z)).normalized()

## Move from (x, z) by (dx, dz) without crossing closed edges; keeps `margin` from closed sides.
func slide(x: float, z: float, dx: float, dz: float, margin := 0.3) -> Vector2:
	var c := Floor.cell_at(x, z)
	if c < 0 or open[c] == 0:
		return Vector2(x + dx, z + dz)   # off the grid (outside a window): free movement
	var nx := x + dx
	var c2 := Floor.cell_at(nx, z)
	if c2 != c:
		var bit := 1 if nx > x else 2
		if not (open[c] & bit):
			nx = (floorf(x) + 1.0 - margin) if bit == 1 else (floorf(x) + margin)
		else:
			c = c2
	var nz := z + dz
	var c3 := Floor.cell_at(nx, nz)
	if c3 != c:
		var bit2 := 4 if nz > z else 8
		if not (open[c] & bit2):
			nz = (floorf(z) + 1.0 - margin) if bit2 == 4 else (floorf(z) + margin)
		else:
			c = c3
	# stay clear of closed sides of the cell we ended in
	var fx := floorf(nx)
	var fz := floorf(nz)
	var bits: int = open[c] if c >= 0 else 15
	if not (bits & 1):
		nx = minf(nx, fx + 1.0 - margin)
	if not (bits & 2):
		nx = maxf(nx, fx + margin)
	if not (bits & 4):
		nz = minf(nz, fz + 1.0 - margin)
	if not (bits & 8):
		nz = maxf(nz, fz + margin)
	return Vector2(nx, nz)


