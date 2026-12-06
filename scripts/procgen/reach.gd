extends RefCounted
## Reachability for climbing levels (any mode with the parkour moves of scripts/entities/player.gd).
## Pure data, no nodes: a level is described as
##   surfaces: [{"r": Rect2 (x, z footprint of the top), "y": top, "y0": bottom}]   things you stand on
##   climbs:   [{"r": Rect2, "y0": bottom, "y1": top}]                                ladders, ropes, holds
##   goals:    [{"r": Rect2, "y": rim}]                                               exits (hatches)
## build() links them with the moves a body can make (limits from the PK_* / MANTLE_* / CLIMB_* constants)
## and search() is a breadth-first search: the fewest moves from the start nodes to everything.
## Two sets of limits:
##   safe(): what a bot (and an ordinary player) does every time: the proof that a route exists.
##   best(): what a great player can do with a sprint jump: the proof that a dead end really is one.
## Move kinds: "step" (walk / jump up and pull over an edge next to you), "jump" (a gap), "drop" (down),
## "grab" (onto a climb), "off" (off a climb onto a surface), "hop" (climb to climb), "exit" (into a goal).
## First user: Floor Is Lava (games/floor_is_lava/procgen.gd).

const Player = preload("res://scripts/entities/player.gd")
const FEET_TO_CENTRE := 0.85   # a standing body's centre over its feet (player.gd capsule; FIL's feet = y - 0.85)


static func gravity() -> float:
	return float(ProjectSettings.get_setting("physics/3d/default_gravity", 9.8))


## What the movement constants allow on paper (reported next to the limits; the limits stay under these).
static func theory() -> Dictionary:
	var g := gravity()
	var up := g * Player.PK_G_UP
	var v0 := Player.PK_JUMP
	var rise := (v0 * v0 - Player.PK_APEX_V * Player.PK_APEX_V) / (2.0 * up) + Player.PK_APEX_V * Player.PK_APEX_V / (2.0 * g * Player.PK_G_APEX)
	var t_up := (v0 - Player.PK_APEX_V) / up + Player.PK_APEX_V / (g * Player.PK_G_APEX)
	var t_down := sqrt(2.0 * rise / (g * Player.PK_G_FALL))
	var sprint := Player.SPEED * Player.SPRINT
	return {
		"jump_rise": snappedf(rise, 0.01),                                   # held jump, centre rise
		"tap_rise": snappedf(Player.PK_JUMP_CUT * Player.PK_JUMP_CUT / (2.0 * up), 0.01),
		"stand_reach": FEET_TO_CENTRE + Player.MANTLE_UP,                    # a ledge your hands catch standing
		"mantle_max": snappedf(FEET_TO_CENTRE + rise + Player.MANTLE_UP, 0.01), # ... at the top of a held jump
		"air_t": snappedf(t_up + t_down, 0.01),
		"sprint_gap": snappedf(sprint * (t_up + t_down), 0.01),              # flat, sprinting, no mantle
		"walk_gap": snappedf(Player.SPEED * (t_up + t_down), 0.01),
		"climb_top_leap": snappedf(Player.CLIMB_LEAP.y * Player.CLIMB_LEAP.y / (2.0 * up), 0.01),
	}


## The moves a bot makes every time (calibrated on the hand-built Floor Is Lava routes that lab lava_routes
## climbs: 1.8 m pull-ups, 1.4 m gaps rising 1.6 m, ropes jumped to from 1.55 m away; all well inside theory()).
static func safe() -> Dictionary:
	var stand := snappedf(FEET_TO_CENTRE + Player.MANTLE_UP, 0.01) + 0.02   # 1.82: the highest ledge you pull up onto (+2 cm for rounding)
	return {
		"name": "safe",
		"step": stand,                    # rise onto a surface (jump + mantle; gap at most mantle_gap)
		"mantle_gap": 0.6,
		"jump": [[0.0, 2.2], [0.8, 1.9], [stand, 1.45]],   # [rise up to, gap up to]: jumps across
		"drop_bonus": 0.4,                # more gap per metre you drop (max 3 m of it)
		"grab_near": 0.7, "grab_up": 2.1, # onto a climb next to you, its bottom up to this over your feet
		"grab_far": 1.6, "grab_far_up": 2.0,   # a jump to a rope / ladder further out (chest reaches it)
		"off_gap": 1.0, "off_up": 0.4,    # off a climb (at its top) onto a surface
		"hop": 1.0,                       # climb to climb
		"rim_up": 2.2, "rim_gap": 0.2,    # jump up through a goal over you and pull over its rim
		"climb_goal_gap": 0.9, "climb_goal_dy": 0.0,   # a climb that goes up into a goal
	}


## A great player with a sprint jump (the old lava_decoys rule: 5.5 m flat, 1.8 m less per metre up,
## nothing over 2.8 m up; a goal within 3.3 m over you and 1.2 m to the side counts).
static func best() -> Dictionary:
	return {
		"name": "best",
		"step": 2.8,
		"mantle_gap": 0.8,
		"jump": [[0.0, 5.5], [1.0, 3.7], [2.0, 1.9], [2.8, 0.46]],
		# x this off a surface shorter than [m] (lava_jump_feel: sprint 6.15 m, walking 4.39 m; off a perch
		# under a metre long there's no run-up at all)
		"runup": [[1.0, 0.55], [2.5, 0.8]],
		"drop_bonus": 0.6,
		"grab_near": 1.0, "grab_up": 2.9,   # the hands-sphere (CLIMB_REACH over the feet) at the top of a held jump
		"grab_far": 2.6, "grab_far_up": 2.4,
		"grab_jump": 1.55, "grab_max": 3.0,   # or a jump from the table at the height that puts your hands-sphere on its bottom
		"off_gap": 1.8, "off_up": 1.0,
		"hop": 1.8,
		"rim_up": 3.3, "rim_gap": 1.2,
		"climb_goal_gap": 1.2, "climb_goal_dy": 3.3,
	}


static func rect_gap(a: Rect2, b: Rect2) -> float:
	var dx := maxf(maxf(b.position.x - a.end.x, a.position.x - b.end.x), 0.0)
	var dz := maxf(maxf(b.position.y - a.end.y, a.position.y - b.end.y), 0.0)
	return Vector2(dx, dz).length()


static func _contains(outer: Rect2, inner: Rect2) -> bool:
	return outer.grow(0.05).encloses(inner)


## The gap you can jump rising dy (interpolated in the limits' table; dy <= 0 also gets the drop bonus),
## from a surface `run` metres long (best(): no sprint off a narrow shelf; see "runup").
static func jump_gap(L: Dictionary, dy: float, run := 99.0) -> float:
	var tab: Array = L.jump
	var f := 1.0
	for row in L.get("runup", []):
		if run < float(row[0]):
			f = float(row[1])
			break
	if dy <= 0.0:
		return (float(tab[0][1]) + float(L.drop_bonus) * minf(-dy, 3.0)) * f
	var prev: Array = tab[0]
	for row in tab:
		if dy <= float(row[0]):
			var t := (dy - float(prev[0])) / maxf(float(row[0]) - float(prev[0]), 0.001)
			return lerpf(float(prev[1]), float(row[1]), clampf(t, 0.0, 1.0)) * f
		prev = row
	return -1.0


## How long a run-up a surface gives (its longer side).
static func runway(r: Rect2) -> float:
	return maxf(r.size.x, r.size.y)


## Nodes: surfaces 0..S-1, climbs S..S+C-1, goals after. Returns {"adj": [[[to, kind], ...] per node],
## "lvl": the height each node stands for (surface top, climb top, goal rim), "S", "C", "G"}.
static func build(surfaces: Array, climbs: Array, goals: Array, L: Dictionary) -> Dictionary:
	var S := surfaces.size()
	var C := climbs.size()
	var adj: Array = []
	var lvl: Array = []
	for s in surfaces:
		adj.append([])
		lvl.append(float(s.y))
	for c in climbs:
		adj.append([])
		lvl.append(float(c.y1))
	for g in goals:
		adj.append([])
		lvl.append(float(g.y))
	# (quick reject first: no surface move rises more than L.step or crosses more than the longest jump
	# (a drop's) gap; 2026-12-05, FIL floors went from ~20 surfaces to ~100)
	var x0 := PackedFloat64Array()
	var z0 := PackedFloat64Array()
	var x1 := PackedFloat64Array()
	var z1 := PackedFloat64Array()
	var ys := PackedFloat64Array()
	for s in surfaces:
		var r: Rect2 = s.r
		x0.append(r.position.x)
		z0.append(r.position.y)
		x1.append(r.end.x)
		z1.append(r.end.y)
		ys.append(float(s.y))
	var stp := float(L.step)
	var gmax := maxf(jump_gap(L, -3.0), float(L.mantle_gap)) + 0.01
	for i in S:
		var A: Dictionary = surfaces[i]
		var ra: Rect2 = A.r
		for j in S:
			if i == j or ys[j] - ys[i] > stp:
				continue
			if x0[j] - x1[i] > gmax or x0[i] - x1[j] > gmax or z0[j] - z1[i] > gmax or z0[i] - z1[j] > gmax:
				continue
			var B: Dictionary = surfaces[j]
			var kind := _ss(A, B, L)
			if kind != "":
				adj[i].append([j, kind])
		for c in C:
			var Cl: Dictionary = climbs[c]
			var gap := rect_gap(ra, Cl.r)
			var h_lo := float(Cl.y0) - float(A.y)
			if float(Cl.y1) < float(A.y) + 0.3:
				pass
			elif gap <= float(L.grab_near) and h_lo <= float(L.grab_up) or gap <= float(L.grab_far) and h_lo <= float(L.grab_far_up):
				adj[i].append([S + c, "grab"])
			elif L.has("grab_jump") and h_lo <= float(L.grab_max) and gap <= jump_gap(L, maxf(h_lo - float(L.grab_jump), 0.0), runway(ra)) + 0.45:
				adj[i].append([S + c, "grab"])   # a running jump at it, catching it with your hands (best())
			# off the climb onto this surface
			if gap <= float(L.off_gap) and float(A.y) <= float(Cl.y1) + float(L.off_up) and float(A.y) >= float(Cl.y0) - 3.0:
				adj[S + c].append([i, "off"])
		for g in goals.size():
			var G: Dictionary = goals[g]
			if float(A.y) >= float(G.y) - float(L.rim_up) and float(A.y) < float(G.y) and rect_gap(ra, G.r) <= float(L.rim_gap):
				adj[i].append([S + C + g, "exit"])
	for c in C:
		var Cl: Dictionary = climbs[c]
		for d in C:
			if c == d:
				continue
			var D: Dictionary = climbs[d]
			if rect_gap(Cl.r, D.r) <= float(L.hop) and float(D.y0) <= float(Cl.y1) and float(D.y1) >= float(Cl.y0) + 0.5:
				adj[S + c].append([S + d, "hop"])
		for g in goals.size():
			var G: Dictionary = goals[g]
			if float(Cl.y1) >= float(G.y) - float(L.climb_goal_dy) and rect_gap(Cl.r, G.r) <= float(L.climb_goal_gap):
				adj[S + c].append([S + C + g, "exit"])
	return {"adj": adj, "lvl": lvl, "S": S, "C": C, "G": goals.size()}


## Surface to surface: the kind of move, or "".
static func _ss(A: Dictionary, B: Dictionary, L: Dictionary) -> String:
	var ra: Rect2 = A.r
	var rb: Rect2 = B.r
	var dy := float(B.y) - float(A.y)
	if dy > float(L.step):
		return ""
	var gap := rect_gap(ra, rb)
	if gap <= 0.0:
		if dy > 0.3:
			# B over A: you get up onto it from where A sticks out from under it (not from under its middle)
			return "" if _contains(rb, ra) else "step"
		if dy < -0.3:
			return "" if _contains(ra, rb) else "drop"   # walk off A's edge onto B (not when A covers B)
		return "step"
	var run := runway(ra)
	if dy > 0.3:
		if gap <= float(L.mantle_gap):
			return "step"
		return "jump" if gap <= jump_gap(L, dy, run) else ""
	if dy < -0.3:
		if gap <= float(L.mantle_gap):
			return "drop"
		return "jump" if gap <= jump_gap(L, dy, run) else ""
	if gap <= 0.35:
		return "step"
	return "jump" if gap <= jump_gap(L, dy, run) else ""


## Breadth-first from `starts` (node ids). Nodes whose level is under min_lvl are left out (a dead-end check
## that may not go back down). Returns {"dist": [moves or -1], "prev": [node], "how": [kind]}.
static func search(g: Dictionary, starts: Array, min_lvl := -INF) -> Dictionary:
	var n: int = (g.adj as Array).size()
	var dist: Array = []
	var prev: Array = []
	var how: Array = []
	dist.resize(n)
	prev.resize(n)
	how.resize(n)
	dist.fill(-1)
	prev.fill(-1)
	how.fill("")
	var q: Array = []
	for s in starts:
		dist[s] = 0
		q.append(s)
	var head := 0
	while head < q.size():
		var u: int = q[head]
		head += 1
		for e in g.adj[u]:
			var v: int = e[0]
			if dist[v] >= 0:
				continue
			if float(g.lvl[v]) < min_lvl and v < int(g.S) + int(g.C):
				continue
			dist[v] = int(dist[u]) + 1
			prev[v] = u
			how[v] = e[1]
			q.append(v)
	return {"dist": dist, "prev": prev, "how": how}


## The move kinds along the found way to `node` (first move first).
static func path_kinds(res: Dictionary, node: int) -> Array:
	var out: Array = []
	var v := node
	while v >= 0 and int(res.prev[v]) >= 0:
		out.push_front(str(res.how[v]))
		v = int(res.prev[v])
	return out


## The node ids along the way to `node` (start first).
static func path_nodes(res: Dictionary, node: int) -> Array:
	var out: Array = []
	var v := node
	while v >= 0:
		out.push_front(v)
		v = int(res.prev[v])
	return out


## A way up made only of steps and drops (no gap, no climb): a staircase.
static func is_staircase(kinds: Array) -> bool:
	for k in kinds:
		if k in ["jump", "grab", "hop", "off"]:
			return false
	return true
