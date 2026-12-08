extends RefCounted
## Reachability for climbing levels (any mode with the parkour moves of scripts/entities/player.gd).
## Pure data, no nodes: a level is described as
##   surfaces: [{"r": Rect2 (x, z footprint of the top), "y": top, "y0": bottom}]   things you stand on
##   climbs:   [{"r": Rect2, "y0": bottom, "y1": top}]                                ladders, ropes, holds
##   goals:    [{"r": Rect2, "y": rim}]                                               exits (hatches)
## build() links them with the moves a body can make and search() is a breadth-first search: the fewest moves
## from the start nodes to everything. Four sets of limits (fable review 3, Part 2):
##   safe():     what a bot (and an ordinary player) does every time: short jumps, pull-ups, climbs.
##   route():    safe() + the designed long jump and climb lunge (a bot sprints them): the ways up as built.
##   best():     what a great player can do (lab lava_pk_reach, measured, + 5%): the proof that a dead end
##               really is one. Must never be smaller than what a player can do.
##   designed(): the three moves the tower generator builds every link from (short, long, lunge), at about
##               three quarters of the measured limits, and the band of gaps it never leaves between surfaces.
## Link kinds: "step" (walk / jump up and pull over an edge next to you), "jump" (a gap), "drop" (down),
## "grab" (onto a climb), "off" (off a climb onto a surface), "hop" (climb to climb), "exit" (into a goal).
## Every link is also tagged with its move (move_of): "walk", "mantle", "short", "long", "band" (a gap in the
## forbidden band), "climb", "lunge". HARD = the moves that need skill (long, band, lunge).
## First user: Floor Is Lava (games/floor_is_lava/procgen.gd).

const Player = preload("res://scripts/entities/player.gd")
const Profiles = preload("res://scripts/feel/profiles.gd")
const Climb = preload("res://scripts/feel/climb.gd")
const FEET_TO_CENTRE := 0.85   # a standing body's centre over its feet (player.gd capsule; FIL's feet = y - 0.85)
const PROFILE := "platformer"  # the movement profile climbing levels use (scripts/feel/profiles.gd)
const HARD := ["long", "band", "lunge"]

## Lab lava_pk_reach (games/floor_is_lava/reach_lab.gd), 2026-12-08, platformer profile (walk 6.0 / sprint
## 8.5 m/s) and the climb table of that day. Gaps are edge to edge (m), from a 10 m runway unless said;
## "any" = landed or caught by the hands and pulled up; rises are the far top over the near one.
const MEASURED := {
	"walk_feet": {-2.0: 6.45, -1.0: 5.96, 0.0: 5.31},
	"sprint_feet": {-2.0: 9.23, -1.0: 8.54, 0.0: 7.69},
	"walk_any": {-2.0: 6.65, -1.0: 6.15, 0.0: 6.7, 0.5: 6.72, 1.0: 6.72, 1.5: 6.39, 2.0: 6.02, 2.5: 5.59, 3.0: 4.89},
	"sprint_any": {-2.0: 9.23, -1.0: 8.54, 0.0: 8.88, 0.5: 8.88, 1.0: 8.88, 1.5: 8.59, 2.0: 8.03, 2.5: 7.47, 3.0: 6.62},
	"rise_max": 3.0,         # the highest top caught (3.5 never); theory: 0.85 + 1.61 + 0.95 = 3.41
	"stand_feet": 5.26,      # walking off a 1.2 m perch from its middle
	"run_0.3": 5.13,         # sprinting from a standstill 0.3 m behind the edge
	"run_1.0": 7.67,         # ... 1 m behind it (the crisp controller is at full sprint in 0.2 s)
	"rope_walk": 7.14,       # the furthest rope (edge to its axis) caught with a jump (the rope down to 0.3 m)
	"rope_sprint": 9.96,     # (the full run capped it at 9 m; the gate found 9.96)
	"lunge_rope": 1.94,      # a lunge up from the top of a climb catches the next one this far over its top
	"lunge_wall": 1.81,
	"side_leap": 4.1,        # a leap along a climbing wall catches the next panel across this gap
	"top_up": 2.24,          # at the top of a rope: the highest ledge beside it you get onto (lunge + catch)
	"top_out": {-1.0: 4.22, 0.0: 5.19, 1.0: 4.1},   # leaping off a rope's top: the furthest block, by its rise
}
const MARGIN := 1.05   # best() = measured + 5%


static func gravity() -> float:
	return float(ProjectSettings.get_setting("physics/3d/default_gravity", 9.8))


## Up and back down to the same height, launched at v0 up (s): the platformer arc (PK_G_UP rising, a short
## hang near the top, PK_G_FALL falling). Returns [rise, air time].
static func _arc(v0: float) -> Array:
	var g := gravity()
	var up := g * Player.PK_G_UP
	var a := minf(Player.PK_APEX_V, v0)
	var rise := (v0 * v0 - a * a) / (2.0 * up) + a * a / (2.0 * g * Player.PK_G_APEX)
	var t_up := (v0 - a) / up + a / (g * Player.PK_G_APEX)
	var t_down := sqrt(2.0 * rise / (g * Player.PK_G_FALL))
	return [rise, t_up + t_down]


## What the movement constants allow on paper: the platformer profile's speeds (scripts/feel/profiles.gd) and
## the climb table (scripts/feel/climb.gd). Reported next to the measured limits; not used to build links.
static func theory() -> Dictionary:
	var mv: Dictionary = Profiles.MOVE[PROFILE]
	var walk := float(mv.walk)
	var sprint := walk * float(mv.sprint)
	var w: Array = _arc(Player.PK_JUMP)
	var s: Array = _arc(Player.PK_JUMP + Player.PK_JUMP_RUN)
	var up := gravity() * Player.PK_G_UP
	var catch_up := float(Climb.T.catch_up)
	var reach: Array = Climb.T.catch_reach
	var ls: Vector2 = Climb.T.leap_side
	var lo: Vector2 = Climb.T.leap
	return {
		"walk": walk, "sprint": sprint,
		"jump_rise": snappedf(float(w[0]), 0.01),                            # held jump, centre rise
		"sprint_rise": snappedf(float(s[0]), 0.01),
		"tap_rise": snappedf(Player.PK_JUMP_CUT * Player.PK_JUMP_CUT / (2.0 * up), 0.01),
		"stand_reach": FEET_TO_CENTRE + float(Climb.T.mantle_up),           # a ledge your hands catch standing
		"mantle_max": snappedf(FEET_TO_CENTRE + float(s[0]) + catch_up, 0.01),   # ... at the top of a sprint jump
		"air_t": snappedf(float(w[1]), 0.01),
		"walk_gap": snappedf(walk * float(w[1]), 0.01),                     # centre travel, flat, no catch
		"sprint_gap": snappedf(sprint * float(s[1]), 0.01),
		"catch_out": float(reach[reach.size() - 1]),                         # + this past the centre
		"lunge_rise": float(Climb.T.lunge_rise),
		"lunge_reach": snappedf(float(Climb.T.lunge_rise) + 0.25 + 0.45, 0.01),   # + the climb catch sphere
		"side_leap": snappedf(ls.x * float(_arc(ls.y)[1]), 0.01),            # along the wall, no air steering
		"leap_out": snappedf(lo.x * float(_arc(lo.y)[1]), 0.01),
		"climb": float(Climb.T.climb_speed), "climb_sprint": float(Climb.T.climb_sprint),
	}


## The moves a bot makes every time: short jumps (designed() "short": up to 2.75 m edge to edge rising up to
## 1 m, recalibrated 2026-12-08 from 2.2 m when the bots walked 5.5 m/s), pull-ups, climbs. Hand-built routes
## (lab lava_routes): 1.8 m pull-ups, 1.4 m gaps rising 1.6 m, ropes jumped to from 1.55 m away.
static func safe() -> Dictionary:
	var stand := snappedf(FEET_TO_CENTRE + float(Climb.T.mantle_up), 0.01) + 0.02   # 1.82: the highest ledge you pull up onto (+2 cm for rounding)
	var D := designed()
	var sg := float(D.short.gap) + float(D.short.tol) + 0.05
	return {
		"name": "safe",
		"step": stand,                    # rise onto a surface (jump + mantle; gap at most mantle_gap)
		"mantle_gap": 0.6,
		"jump": [[0.0, sg], [float(D.short.rise), sg], [stand, 1.45]],   # [rise up to, gap up to]: jumps across
		"drop_bonus": 0.4,                # more gap per metre you drop (max 3 m of it)
		"grab_near": 0.7, "grab_up": 2.1, # onto a climb next to you, its bottom up to this over your feet
		"grab_far": 1.6, "grab_far_up": 2.0,   # a jump to a rope / ladder further out (chest reaches it)
		"off_gap": 1.0, "off_up": 0.4,    # off a climb (at its top) onto a surface
		"hop": 1.0,                       # climb to climb
		"rim_up": 2.2, "rim_gap": 0.2,    # jump up through a goal over you and pull over its rim
		"climb_goal_gap": 0.9, "climb_goal_dy": 0.0,   # a climb that goes up into a goal
	}


## safe() and the designed skill moves: a long jump (sprinting, from a runway) and a lunge up between climbs.
## The ways up the generator builds are climbed with these (lab lava_routes: a bot sprints the long jumps).
static func route() -> Dictionary:
	var L := safe()
	var D := designed()
	L.name = "route"
	var lg := float(D.long.gap) + float(D.long.tol) + 0.05
	L["long"] = [[0.0, lg], [float(D.long.rise), lg]]   # [rise up to, gap up to] (gaps over safe()'s)
	L["long_run"] = float(D.long.run) - 0.05            # ... off a surface at least this long
	L["hop_up"] = float(D.lunge.up) + float(D.lunge.tol) + 0.05   # a lunge: the next climb's bottom this far over the top
	return L


## A great player (lab lava_pk_reach, measured 2026-12-08, + 5%): the best of walking and sprinting, landed or
## caught. The proof that a dead end really is one, and that no hatch is two moves from the floor.
static func best() -> Dictionary:
	var M := MEASURED
	var rows: Array = []
	var any: Dictionary = M.sprint_any
	for dy in [-2.0, -1.0, 0.0, 0.5, 1.0, 1.5, 2.0, 2.5, 3.0]:
		var gmax := maxf(float(any[dy]), float((M.walk_any as Dictionary)[dy]))
		if (M.sprint_feet as Dictionary).has(dy):
			gmax = maxf(gmax, float(M.sprint_feet[dy]))
		rows.append([dy, snappedf(gmax * MARGIN, 0.01)])
	# over the highest rise measured, up to what the arc and the hands allow on paper (+ 5 cm): a short way off
	var top := maxf(float(M.rise_max), float(theory().mantle_max)) + 0.05
	rows.append([snappedf(top, 0.01), 1.0])
	var hands := snappedf(FEET_TO_CENTRE + float(theory().sprint_rise) + 0.25 + 0.45 + 0.1, 0.01)   # the climb-catch sphere at the top of a sprint jump
	# off a climb's top: [rise of the surface over the climb's top, gap from the climb's box]
	var to: Dictionary = M.top_out
	var off: Array = [[-1.0, snappedf(float(to[-1.0]) * MARGIN, 0.01)], [0.0, snappedf(float(to[0.0]) * MARGIN, 0.01)],
		[1.0, snappedf(float(to[1.0]) * MARGIN, 0.01)], [snappedf(float(M.top_up) + 0.1, 0.01), 0.6]]
	var lunge := maxf(float(M.lunge_rope), float(M.lunge_wall)) * MARGIN
	return {
		"name": "best",
		"step": snappedf(top, 0.01),
		"mantle_gap": 0.8,
		"jump": rows,
		# x this off a surface shorter than [m] (lava_pk_reach run_0.3: a sprint from 0.3 m behind the edge goes
		# 5.13 m, from 1 m 7.67: the crisp controller needs under a metre to be at full speed)
		"runup": [[0.7, snappedf(float(M["run_0.3"]) / float(M["run_1.0"]) * MARGIN, 0.01)]],
		"drop_bonus": 0.6,                # past the lowest row (-2 m), per metre
		"grab_near": 1.0, "grab_up": hands,
		"grab_far": snappedf(maxf(float(M.rope_walk), float(M.rope_sprint)) * MARGIN, 0.01), "grab_far_up": hands,
		"off": off, "off_gap": float(off[1][1]), "off_up": float(off[3][0]),
		"hop": snappedf(float(M.side_leap) * MARGIN, 0.01),
		"hop_up": snappedf(lunge, 0.01),
		"rim_up": 3.5, "rim_gap": 1.2,
		"climb_goal_gap": 1.2, "climb_goal_dy": snappedf(lunge + 1.2, 0.01),   # a lunge off a climb's top, hands into the rim
	}


## The three moves every generated link is built from, at about 3/4 of the measured limits (lava_pk_reach,
## 2026-12-08): short = a walking jump (5.24 m on your feet; 2.5 m is the review's standing hop, kept: half the
## limit reads as a hop at any ping), long = a sprint jump (7.57 m; 5.75 m is 3/4 of it and over a walking
## jump's 5.24 m, so it needs the run), lunge = up a gap between two climbs (1.81-1.94 m; 1.4 m) or along a wall
## (4.1 m; 3.0 m). Gaps edge to edge; rise = the far top over the near one (a drop counts as its flat length).
## No two surfaces of the generated ways sit between short and long (the band): a gap there is a coin flip.
static func designed() -> Dictionary:
	return {
		"short": {"gap": 2.5, "tol": 0.25, "rise": 1.0, "catch": 2.2},
		"long": {"gap": 5.75, "tol": 0.25, "rise": 0.5, "catch": 1.5, "run": 3.0},
		"lunge": {"up": 1.4, "side": 3.0, "tol": 0.25},
		"band": [3.0, 5.5],
	}


static func rect_gap(a: Rect2, b: Rect2) -> float:
	var dx := maxf(maxf(b.position.x - a.end.x, a.position.x - b.end.x), 0.0)
	var dz := maxf(maxf(b.position.y - a.end.y, a.position.y - b.end.y), 0.0)
	return Vector2(dx, dz).length()


static func _contains(outer: Rect2, inner: Rect2) -> bool:
	return outer.grow(0.05).encloses(inner)


## Interpolates a [[x, y], ...] table (x ascending); x past the ends: -1.0.
static func _lerp_tab(tab: Array, x: float) -> float:
	if tab.is_empty() or x < float(tab[0][0]) - 0.0001 or x > float(tab[tab.size() - 1][0]) + 0.0001:
		return -1.0
	var prev: Array = tab[0]
	for row in tab:
		if x <= float(row[0]):
			var t := (x - float(prev[0])) / maxf(float(row[0]) - float(prev[0]), 0.001)
			return lerpf(float(prev[1]), float(row[1]), clampf(t, 0.0, 1.0))
		prev = row
	return float(tab[tab.size() - 1][1])


## The gap you can jump rising dy (interpolated in the limits' table; below the table's lowest row a drop
## also gets the drop bonus), from a surface `run` metres long (best(): no sprint off a tiny perch; "runup").
static func jump_gap(L: Dictionary, dy: float, run := 99.0) -> float:
	var tab: Array = L.jump
	var f := 1.0
	for row in L.get("runup", []):
		if run < float(row[0]):
			f = float(row[1])
			break
	var lo := float(tab[0][0])
	if dy <= lo:
		return (float(tab[0][1]) + float(L.drop_bonus) * minf(lo - dy, 3.0)) * f
	var g := _lerp_tab(tab, dy)
	return g * f if g >= 0.0 else -1.0


## The designed long jump (route()): the gap allowed rising dy from a surface `run` long, or -1.
static func long_gap(L: Dictionary, dy: float, run: float) -> float:
	if not L.has("long") or run < float(L.long_run):
		return -1.0
	return _lerp_tab(L.long, maxf(dy, 0.0))


## How long a run-up a surface gives (its longer side).
static func runway(r: Rect2) -> float:
	return maxf(r.size.x, r.size.y)


## The move a link is (see the header): kind, the gap (edge to edge, m), dy (the far level over the near one).
static func move_of(kind: String, gap: float, dy: float, extra := 0.0) -> String:
	var band: Array = designed().band
	match kind:
		"step":
			return "mantle" if dy > 0.3 else "walk"
		"drop":
			return "walk"
		"jump":
			if gap <= float(band[0]):
				return "short"
			return "band" if gap < float(band[1]) else "long"
		"grab":
			return "climb" if gap <= float(band[0]) else "long"   # (a running jump at a rope)
		"off":
			return "climb" if gap <= 1.0 and dy <= 0.45 else "lunge"   # (further: a leap or a lunge off its top)
		"hop":
			return "climb" if gap <= 1.0 and extra <= 0.3 else "lunge"   # extra: the next climb's bottom over this top
		"exit":
			return "lunge" if extra > 0.3 else ("climb" if gap < 0.0 else "mantle")
	return "walk"


## Nodes: surfaces 0..S-1, climbs S..S+C-1, goals after. Returns {"adj": [[[to, kind, move, d], ...] per node],
## "lvl": the height each node stands for (surface top, climb top, goal rim), "lo" (surface top, climb bottom,
## goal rim), "pos": a point for each node
## (Vector3: surface / climb top centre, goal centre), "S", "C", "G"}. d = the gap (edge to edge) of the link.
static func build(surfaces: Array, climbs: Array, goals: Array, L: Dictionary) -> Dictionary:
	var S := surfaces.size()
	var C := climbs.size()
	var adj: Array = []
	var lvl: Array = []
	var lo: Array = []
	var pos: Array = []
	for s in surfaces:
		adj.append([])
		lvl.append(float(s.y))
		lo.append(float(s.y))
		var c: Vector2 = (s.r as Rect2).get_center()
		pos.append(Vector3(c.x, float(s.y), c.y))
	for c in climbs:
		adj.append([])
		lvl.append(float(c.y1))
		lo.append(float(c.y0))
		var cc: Vector2 = (c.r as Rect2).get_center()
		pos.append(Vector3(cc.x, float(c.y1), cc.y))
	for g in goals:
		adj.append([])
		lvl.append(float(g.y))
		lo.append(float(g.y))
		var gc: Vector2 = (g.r as Rect2).get_center()
		pos.append(Vector3(gc.x, float(g.y), gc.y))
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
	var gmax := maxf(jump_gap(L, -3.0 + float((L.jump as Array)[0][0])), float(L.mantle_gap)) + 0.01
	if L.has("long"):
		gmax = maxf(gmax, float(L.long[L.long.size() - 1][1]) + 0.01)
	var hop_up := float(L.get("hop_up", 0.0))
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
				var gap := rect_gap(ra, B.r)
				adj[i].append([j, kind, move_of(kind, gap, float(B.y) - float(A.y)), gap])
		for c in C:
			var Cl: Dictionary = climbs[c]
			var gap := rect_gap(ra, Cl.r)
			var h_lo := float(Cl.y0) - float(A.y)
			if float(Cl.y1) < float(A.y) + 0.3:
				pass
			elif gap <= float(L.grab_near) and h_lo <= float(L.grab_up) or gap <= float(L.grab_far) and h_lo <= float(L.grab_far_up):
				adj[i].append([S + c, "grab", move_of("grab", gap, h_lo), gap])
			# off the climb onto this surface
			var up := float(A.y) - float(Cl.y1)
			var reach_off := float(L.off_gap) if up <= float(L.off_up) else -1.0
			if L.has("off"):
				reach_off = _lerp_tab(L.off, clampf(up, float(L.off[0][0]), 99.0))
			if gap <= reach_off and float(A.y) >= float(Cl.y0) - 3.0:
				adj[S + c].append([i, "off", move_of("off", gap, up), gap])
		for g in goals.size():
			var G: Dictionary = goals[g]
			if float(A.y) >= float(G.y) - float(L.rim_up) and float(A.y) < float(G.y) and rect_gap(ra, G.r) <= float(L.rim_gap):
				adj[i].append([S + C + g, "exit", "mantle", rect_gap(ra, G.r)])
	for c in C:
		var Cl: Dictionary = climbs[c]
		for d in C:
			if c == d:
				continue
			var D: Dictionary = climbs[d]
			var gap := rect_gap(Cl.r, D.r)
			var over := float(D.y0) - float(Cl.y1)   # the next climb's bottom over this one's top
			if float(D.y1) < float(Cl.y0) + 0.5:
				continue
			if gap <= float(L.hop) and over <= 0.0 or gap <= 0.5 and over > 0.0 and over <= hop_up:
				adj[S + c].append([S + d, "hop", move_of("hop", gap, 0.0, over), gap])
		for g in goals.size():
			var G: Dictionary = goals[g]
			var short := float(G.y) - float(Cl.y1)
			if short <= float(L.climb_goal_dy) and rect_gap(Cl.r, G.r) <= float(L.climb_goal_gap):
				adj[S + c].append([S + C + g, "exit", move_of("exit", -1.0, 0.0, short), rect_gap(Cl.r, G.r)])
	return {"adj": adj, "lvl": lvl, "lo": lo, "pos": pos, "S": S, "C": C, "G": goals.size()}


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
		return "jump" if gap <= jump_gap(L, dy, run) or gap <= long_gap(L, dy, run) else ""
	if dy < -0.3:
		if gap <= float(L.mantle_gap):
			return "drop"
		return "jump" if gap <= jump_gap(L, dy, run) or gap <= long_gap(L, dy, run) else ""
	if gap <= 0.35:
		return "step"
	return "jump" if gap <= jump_gap(L, dy, run) or gap <= long_gap(L, dy, run) else ""


## Breadth-first from `starts` (node ids). Nodes whose level is under min_lvl are left out (a dead-end check
## that may not go back down). skip: moves not taken (e.g. HARD: is there a way without a long jump?).
## Returns {"dist": [moves or -1], "prev": [node], "how": [kind]}.
static func search(g: Dictionary, starts: Array, min_lvl := -INF, skip: Array = []) -> Dictionary:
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
			if not skip.is_empty() and str(e[2]) in skip:
				continue
			if float(g.lvl[v]) < min_lvl and v < int(g.S) + int(g.C):
				continue
			dist[v] = int(dist[u]) + 1
			prev[v] = u
			how[v] = e[1]
			q.append(v)
	return {"dist": dist, "prev": prev, "how": how}


## The fewest HARD moves (long jumps, band gaps, lunges) on any way from `starts` to each node (0-1 BFS);
## -1 = no way at all.
static func hard_count(g: Dictionary, starts: Array) -> Array:
	var n: int = (g.adj as Array).size()
	var h: Array = []
	h.resize(n)
	h.fill(-1)
	var dq: Array = []
	for s in starts:
		h[s] = 0
		dq.append(s)
	var head := 0
	# (a bucket per hard count: 0, 1, 2, ...)
	var buckets: Array = [dq]
	var b := 0
	while b < buckets.size():
		var q: Array = buckets[b]
		head = 0
		while head < q.size():
			var u: int = q[head]
			head += 1
			if int(h[u]) != b:
				continue
			for e in g.adj[u]:
				var v: int = e[0]
				var w := b + (1 if str(e[2]) in HARD else 0)
				if int(h[v]) >= 0 and int(h[v]) <= w:
					continue
				h[v] = w
				while buckets.size() <= w:
					buckets.append([])
				(buckets[w] as Array).append(v)
		b += 1
	return h


# ------------------------------------------------------------------ route times (the lava is set from these)
## Seconds for one link, estimated for a player who knows the way (calibrated on the bots of lab lava_routes,
## which climb like one): the walk to it at walk / sprint speed, plus the move itself (lab lava_pk_feel /
## lava_jump_feel: air 0.8 s, a pull-up 0.2-0.4 s, climbing 3.5 / 5 m/s).
## (Seconds over the walk at speed between the two points. Calibrated 2026-12-08 on lava_routes' bots, timed from
## where they come onto the floor: a person who knows the way takes about 1.25 x a bot.)
const T_MOVE := {"walk": 0.05, "mantle": 0.15, "short": 0.2, "long": 0.2, "band": 0.2, "climb": 0.2, "lunge": 0.3}
const T_READ := 0.15           # a beat to line up each jump / climb (not a walk), walking ...
const T_READ_FAST := 0.1       # ... and when you're sprinting a way you know


static func link_time(g: Dictionary, u: int, e: Array, sprint: bool, from_pos = null) -> float:
	var v: int = e[0]
	var mv: Dictionary = Profiles.MOVE[PROFILE]
	var speed := float(mv.walk) * (float(mv.sprint) if sprint else 1.0)
	var cv := float(Climb.T.climb_sprint) if sprint else float(Climb.T.climb_speed)
	var a: Vector3 = from_pos if from_pos != null else g.pos[u]
	var b: Vector3 = g.pos[v]
	var flat := Vector2(b.x - a.x, b.z - a.z).length()
	var mvk := str(e[2])
	var t := flat / speed + float(T_MOVE.get(mvk, 0.2))
	if mvk != "walk":
		t += T_READ_FAST if sprint else T_READ
	if mvk == "long" and not sprint:
		t += 1.5 / speed   # (back along the runway for the run-up first)
	var S := int(g.S)
	var C := int(g.C)
	var kind := str(e[1])
	if v >= S and v < S + C:
		# onto a climb: up it to its top (lvl) from where you are
		t += maxf(float(g.lvl[v]) - float(g.lvl[u]) if u < S else 0.0, 0.0) / cv
	elif kind == "exit" and u >= S and u < S + C:
		t += 0.3   # (the top of a climb through the hatch: the climb itself was counted getting on it)
	elif kind == "exit":
		t += 0.45
	return t


## The quickest way from `start` (a node; `start_pos` the point you set off from) to any goal, with between
## h_min and h_max HARD moves on it, none of the moves in skip (goal >= 0: to that goal only).
## Returns {"t", "nodes", "moves", "goal"} or {}.
static func fastest(g: Dictionary, start: int, start_pos: Vector3, sprint: bool, h_min: int, h_max: int, skip: Array = [], goal := -1) -> Dictionary:
	var n: int = (g.adj as Array).size()
	var cap := maxi(h_min, mini(h_max, 3))   # (hard moves counted up to here)
	var S := int(g.S)
	var C := int(g.C)
	var best_t: Array = []
	var prev: Array = []
	best_t.resize(n * (cap + 1))
	best_t.fill(INF)
	prev.resize(n * (cap + 1))
	prev.fill(-1)
	var open: Array = [[0.0, start, 0]]
	best_t[start * (cap + 1)] = 0.0
	var done := {}
	var how: Array = []
	how.resize(n * (cap + 1))
	while not open.is_empty():
		# (small graphs: a linear pick is fine)
		var bi := 0
		for i in open.size():
			if float(open[i][0]) < float(open[bi][0]):
				bi = i
		var cur: Array = open[bi]
		open.remove_at(bi)
		var u: int = cur[1]
		var h: int = cur[2]
		var key := u * (cap + 1) + h
		if done.has(key):
			continue
		done[key] = true
		if u >= S + C:
			if h >= h_min and h <= h_max and (goal < 0 or u - S - C == goal):
				var nodes: Array = []
				var moves: Array = []
				var k2 := key
				while k2 >= 0:
					nodes.push_front(k2 / (cap + 1))
					if how[k2] != null:
						moves.push_front(how[k2])
					k2 = int(prev[k2])
				return {"t": float(cur[0]), "nodes": nodes, "moves": moves, "goal": u - S - C}
			continue
		for e in g.adj[u]:
			var v: int = e[0]
			if not skip.is_empty() and str(e[2]) in skip:
				continue
			var raw := h + (1 if str(e[2]) in HARD else 0)
			if raw > h_max:
				continue
			var h2 := mini(raw, cap)
			var t2 := float(cur[0]) + link_time(g, u, e, sprint, start_pos if u == start else null)
			var k3 := v * (cap + 1) + h2
			if t2 < float(best_t[k3]):
				best_t[k3] = t2
				prev[k3] = key
				how[k3] = str(e[2])
				open.append([t2, v, h2])
	return {}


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
