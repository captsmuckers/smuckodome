extends RefCounted
## ./lab.sh procgen_helpers (lab mode, no bodies, ~1 s): unit checks of the shared procgen helpers.
##   walk.gd: walls, doors, body-radius alleys (0.6 m shut, 1.2 m open), turned boxes, low walls (walk, not
##            sight), all_connected / unreachable, path, sees(), visible_cells() cones, mirrored distances,
##            and the time for a sweep-sized grid (24k cells, 40 obstacles, BFS + sight) per seed;
##   level_seed.gd: the resolution order (replay > --level-seed > LEVEL_SEED > --<p>-seed > <P>_SEED > lab
##            classic > random), opt-in labs, level_key / from_key / label;
##   seeded.gd: mirror_x / mirror_z / rotate_n / ring / yaw helpers, and the old streams unchanged.

const Walk = preload("res://scripts/procgen/walk.gd")
const LevelSeed = preload("res://scripts/procgen/level_seed.gd")
const Seeded = preload("res://scripts/procgen/seeded.gd")

static var fails: Array = []


static func run(_mode) -> Dictionary:
	fails = []
	var m := {}
	m["walk"] = _walk()
	m["seed"] = _seed()
	m["sym"] = _sym()
	m["fails"] = fails
	m["ok"] = fails.is_empty()
	return m


static func want(cond: bool, what: String) -> void:
	if not cond:
		fails.append(what)


static func near(a: float, b: float, eps := 1e-4) -> bool:
	return absf(a - b) <= eps


# ------------------------------------------------------------------ walk.gd

static func _walk() -> Dictionary:
	var out := {}
	var B := Rect2(-10, -5, 20, 10)
	var a := Vector2(-6, 0)
	var b := Vector2(6, 0)
	# a full wall down the middle, then a 2 m door in it
	var g = Walk.new(B, 0.5, 0.35)
	g.block_border()
	g.block_rect(Rect2(-0.25, -5, 0.5, 10))
	want(not g.connected(a, b), "walk: a sealed wall still lets a through")
	want(g.unreachable([a, b, Vector2(-3, 3)]) == [1], "walk: unreachable() should be [1], got %s" % str(g.unreachable([a, b, Vector2(-3, 3)])))
	want(g.reach_count(a) < g.free_count() and g.reach_count(a) > 0, "walk: reach_count with a wall")
	g.clear_rect(Rect2(-1, -1, 2, 2))
	want(g.connected(a, b), "walk: no way through the door")
	want(g.all_connected([a, b, Vector2(-3, 3), Vector2(4, -3)]), "walk: all_connected with a door")
	var d: float = g.dist(a, b)
	out["door_dist"] = d
	want(d >= 12.0 and d <= 14.0, "walk: door distance %s not ~12 m" % d)
	var pth: PackedVector2Array = g.path(a, b)
	want(pth.size() == int(d / 0.5) + 1 and pth[0].distance_to(a) < 0.5 and pth[pth.size() - 1].distance_to(b) < 0.5, "walk: path ends / length")
	var thru := false
	for p in pth:
		if absf(p.x) < 0.3:
			thru = p.y > -1.0 and p.y < 1.0
	want(thru, "walk: path doesn't use the door")
	# body-radius alleys: blocks from z -5..-0.3 and 0.3..5 leave 0.6 m (shut for a 0.35 m body), then 1.2 m
	for gap in [0.6, 1.2]:
		var ga = Walk.from_rects(B, [Rect2(-0.5, -5, 1, 5 - gap * 0.5), Rect2(-0.5, gap * 0.5, 1, 5 - gap * 0.5)], 0.35, 0.25)
		want(ga.connected(a, b) == (gap > 1.0), "walk: %.1f m alley %s" % [gap, "open" if gap < 1.0 else "shut"])
	# a 45 degree plank: centre blocked, a corner of its axis-aligned box free, its far end blocked
	var gr = Walk.new(B, 0.25, 0.3)
	gr.block_box(Vector2(0, 0), Vector2(8, 0.4), PI / 4.0)
	var tip := Vector2(cos(PI / 4.0), -sin(PI / 4.0)) * 3.8   # local +x end in (x, z) under rotation.y
	want(not gr.is_free(Vector2.ZERO) and not gr.is_free(tip), "walk: turned box centre / tip not blocked")
	want(gr.is_free(Vector2(2.8, 2.8)) and gr.is_free(Vector2(-2.8, -2.8)), "walk: turned box blocks its bounding box corners")
	want(gr.is_free(-tip * 1.0 + Vector2(1.0, 1.0)), "walk: free beside the plank")
	# sight: a full wall blocks both; a low wall (sight = false) blocks walking only
	var gs = Walk.new(B, 0.5, 0.35)
	gs.block_rect(Rect2(-0.25, -5, 0.5, 10), false)
	want(not gs.connected(a, b) and gs.sees(a, b), "walk: low wall should block walking, not sight")
	gs.block_rect(Rect2(3, -1, 0.3, 2))
	want(not gs.sees(a, b) and gs.sees(a, Vector2(6, 3)), "walk: a high wall should block that sight line only")
	want(gs.sees(Vector2(3.2, 0), Vector2(5, 0)), "walk: standing inside a wall cell, looking out")
	# visible cells: an open field, a 90 degree cone, and a wall in front
	var go = Walk.new(Rect2(-20, -20, 40, 40), 0.5, 0.35)
	var all360: int = go.visible_cells(Vector2.ZERO, Vector2(0, -1), 360.0, 8.0).size()
	var cone: int = go.visible_cells(Vector2.ZERO, Vector2(0, -1), 90.0, 8.0).size()
	out["vis_360"] = all360
	out["vis_90"] = cone
	var disc := PI * 64.0 / 0.25
	want(absf(all360 - disc) / disc < 0.05, "walk: 360 visible %d not ~%d" % [all360, int(disc)])
	want(absf(cone * 4.0 - all360) / all360 < 0.08, "walk: 90 degree cone %d not ~1/4 of %d" % [cone, all360])
	var fwd_ok := true
	for c in go.centers(go.visible_cells(Vector2.ZERO, Vector2(1, 0), 60.0, 8.0)):
		fwd_ok = fwd_ok and c.x > 0.0 and absf(atan2(c.y, c.x)) <= deg_to_rad(30.0) + 0.05
	want(fwd_ok, "walk: cone cells outside the cone")
	go.block_rect(Rect2(-4, -3.2, 8, 0.4))   # a wall 3 m ahead (looking -z)
	var behind := 0
	for c in go.centers(go.visible_cells(Vector2.ZERO, Vector2(0, -1), 60.0, 8.0)):
		if c.y < -3.5:
			behind += 1
	want(behind == 0, "walk: %d cells seen through a wall" % behind)
	# mirrored layout -> mirrored distances equal (a team-fair check)
	var rs: Array = []
	var rng := Seeded.new(77, ["walk_lab"])
	for k in 8:
		var r := Rect2(rng.f(-9, -1), rng.f(-4, 3), rng.f(0.5, 3), rng.f(0.5, 2))
		rs.append(r)
		rs.append(Seeded.mirror_x(r))
	var gm = Walk.from_rects(B, rs, 0.35, 0.5)
	var pairs := 0
	var diffs: Array = []
	for k in 12:
		var sa := Vector2(rng.f(-9.4, -0.6), rng.f(-4.4, 4.4))
		var goal := Vector2(rng.f(-9.4, 9.4), rng.f(-4.4, 4.4))
		if not gm.is_free(sa) or not gm.is_free(goal):
			continue
		pairs += 1
		var d1: float = gm.dist(sa, goal)
		var d2: float = gm.dist(Seeded.mirror_x(sa), Seeded.mirror_x(goal))
		if d1 != d2:
			diffs.append([d1, d2])
	out["mirror_pairs"] = pairs
	want(pairs >= 4 and diffs.is_empty(), "walk: mirrored walks differ %s (%d pairs)" % [str(diffs), pairs])
	# Vector3 points work too
	want(g.connected(Vector3(-6, 1, 0), Vector3(6, 1, 0)), "walk: Vector3 points")
	# a sweep-sized grid: 100 x 60 m at 0.5 m, 40 obstacles, 3 spawns + 4 goals, 300 sight checks, per seed
	var t0 := Time.get_ticks_usec()
	var seeds := 20
	for s in seeds:
		var r2 := Seeded.new(s + 1, ["walk_perf"])
		var big = Walk.new(Rect2(-50, -30, 100, 60), 0.5, 0.35)
		big.block_border()
		for k in 40:
			big.block_box(Vector2(r2.f(-45, 45), r2.f(-25, 25)), Vector2(r2.f(1, 8), r2.f(0.5, 3)), r2.f(-PI, PI), r2.chance(0.7))
		var pts: Array = []
		for k in 7:
			pts.append(Vector2(r2.f(-45, 45), r2.f(-25, 25)))
		big.all_connected(pts)
		for k in 3:
			for j in range(3, 7):
				big.dist(pts[k], pts[j])
		for k in 300:
			big.sees(Vector2(r2.f(-45, 45), r2.f(-25, 25)), Vector2(r2.f(-45, 45), r2.f(-25, 25)))
		big.visible_cells(pts[0], Vector2(1, 0), 90.0, 15.0)
	var per_ms := (Time.get_ticks_usec() - t0) / 1000.0 / seeds
	out["sweep_ms_per_seed"] = snappedf(per_ms, 0.1)
	want(per_ms < 400.0, "walk: %.0f ms per sweep seed (want < 400)" % per_ms)
	return out


# ------------------------------------------------------------------ level_seed.gd

static func _seed() -> Dictionary:
	var out := {}
	var full := {"replay": "fil:12", "lab": "", "args": ["--level-seed=34", "--fil-seed=56"], "env": {"LEVEL_SEED": "78", "FIL_SEED": "90"}}
	var steps := [["replay", 12], ["level arg", 34], ["level env", 78], ["prefix arg", 56], ["prefix env", 90]]
	var ctx := full.duplicate(true)
	for st in steps:
		var got := LevelSeed.resolve("fil", ctx)
		want(got == int(st[1]), "seed: %s should win (%d), got %d" % [st[0], int(st[1]), got])
		# drop the winner, the next one must win
		match str(st[0]):
			"replay":
				ctx.replay = ""
			"level arg":
				ctx.args = ["--fil-seed=56"]
			"level env":
				(ctx.env as Dictionary).erase("LEVEL_SEED")
			"prefix arg":
				ctx.args = []
			"prefix env":
				(ctx.env as Dictionary).erase("FIL_SEED")
	want(LevelSeed.resolve("fil", ctx) == -1, "seed: nothing set should be -1 (random)")
	want(LevelSeed.resolve("fil", {"replay": "pb:3"}) == -1, "seed: another prefix's replay key used")
	want(LevelSeed.resolve("fil", {"replay": "filx:3"}) == -1, "seed: replay prefix must end at ':'")
	want(LevelSeed.resolve("dl", {"args": ["--fil-seed=5"], "env": {"FIL_SEED": "6"}}) == -1, "seed: another prefix's arg used")
	want(LevelSeed.resolve("fil", {"args": ["--fil-seed=-4"]}) == 0, "seed: negative seed not clamped to 0")
	want(LevelSeed.resolve("fil", {"args": ["--fil-seed=abc"], "env": {"FIL_SEED": "7"}}) == 7, "seed: bad arg not skipped")
	want(LevelSeed.resolve("fil", {"args": ["--fil-seed=0"]}) == 0, "seed: --fil-seed=0 (classic)")
	# labs: classic unless opted in; a forced seed beats the lab default
	want(LevelSeed.resolve("fil", {"lab": "lava_moves"}) == 0, "seed: a lab should default to 0")
	want(LevelSeed.resolve("fil", {"lab": "lava_procgen"}, {"seeded_labs": ["lava_procgen"]}) == -1, "seed: opted-in lab")
	want(LevelSeed.resolve("fil", {"lab": "walls_floor_is_lava"}, {"classic_labs": "lava_"}) == -1, "seed: classic_labs prefix")
	want(LevelSeed.resolve("fil", {"lab": "lava_moves", "args": ["--fil-seed=9"]}) == 9, "seed: forced should beat the lab default")
	want(LevelSeed.resolve("fil", {"lab": "lava_moves", "replay": "fil:8"}) == 8, "seed: replay should beat the lab default")
	# pick() on this process: we are in a lab, so 0, unless opted in (then random 1..999999 or a forced one)
	var forced := LevelSeed.forced("zz")
	var p0 := LevelSeed.pick(null, "zz")
	var p1 := LevelSeed.pick(null, "zz", {"seeded_labs": ["procgen_helpers"]})
	out["pick"] = [p0, p1]
	if forced < 0:
		want(p0 == 0, "seed: pick() in a lab should be 0, got %d" % p0)
		want(p1 >= 1 and p1 <= 999999, "seed: pick() opted in should be random, got %d" % p1)
	# keys and labels
	want(LevelSeed.level_key("fil", 482913) == "fil:482913" and LevelSeed.level_key("fil", -1) == "", "seed: level_key")
	want(LevelSeed.from_key("fil", "fil:482913") == 482913 and LevelSeed.from_key("fil", "pb:1") == -1, "seed: from_key")
	want(LevelSeed.resolve("fil", {"replay": LevelSeed.level_key("fil", 0)}) == 0, "seed: classic replay round trip")
	want(LevelSeed.label(482913, "Tower") == "Tower 482913" and LevelSeed.label(0, "Tower") == "Classic tower"
		and LevelSeed.label(-1, "Tower") == "" and LevelSeed.label(0, "City", "Old town") == "Old town", "seed: label")
	return out


# ------------------------------------------------------------------ seeded.gd symmetry

static func _facing(yaw: float) -> Vector3:
	return Basis(Vector3.UP, yaw) * Vector3(0, 0, -1)


static func _sym() -> Dictionary:
	var out := {}
	# the streams FIL builds from are unchanged (values recorded before the symmetry helpers were added)
	var r := Seeded.new(5, ["a", 3])
	want(r.seed_used == 905680044 and r.i(0, 1000000) == 796960, "sym: Seeded stream changed")
	var v := Vector3(1.5, 2, -3)
	want(Seeded.mirror_x(v) == Vector3(-1.5, 2, -3) and Seeded.mirror_x(v, 5.0) == Vector3(8.5, 2, -3), "sym: mirror_x Vector3")
	want(Seeded.mirror_z(v) == Vector3(1.5, 2, 3) and Seeded.mirror_z(Vector2(1, 2), 1.0) == Vector2(1, 0), "sym: mirror_z")
	want(Seeded.mirror_x(Seeded.mirror_x(v, 2.0), 2.0) == v, "sym: mirror twice")
	want(Seeded.mirror_x(Rect2(1, 0, 2, 1)) == Rect2(-3, 0, 2, 1) and Seeded.mirror_z(Rect2(0, 1, 1, 2)) == Rect2(0, -3, 1, 2), "sym: mirror Rect2")
	want(Seeded.mirror_x(AABB(Vector3(1, 0, 0), Vector3(2, 1, 1))) == AABB(Vector3(-3, 0, 0), Vector3(2, 1, 1)), "sym: mirror AABB")
	want(Seeded.mirror_x([Vector2(1, 1), Vector3(2, 0, 0)]) == [Vector2(-1, 1), Vector3(-2, 0, 0)], "sym: mirror Array")
	want(Seeded.rotate_n(Vector3(1, 0, 0), 1, 4) == Vector3(0, 0, -1), "sym: quarter turn of +x is -z (rotation.y +90)")
	want(Seeded.rotate_n(Vector2(1, 0), 1, 4) == Vector2(0, -1), "sym: Vector2 quarter turn")
	want(Seeded.rotate_n(Vector3(3, 1, 0), 2, 4, Vector3(1, 0, 0)) == Vector3(-1, 1, 0), "sym: half turn round a centre")
	want(Seeded.rotate_n(Rect2(1, 2, 3, 1), 1, 4).size.is_equal_approx(Vector2(1, 3)), "sym: Rect2 quarter turn")
	var p := Vector3(2.3, 0.5, -1.1)
	var ok3 := true
	var okyaw := true
	var okm := true
	for n in [2, 3, 4, 5, 6]:
		for k in n:
			var q3: Vector3 = Seeded.rotate_n(p, k, n)
			var q2: Vector2 = Seeded.rotate_n(Vector2(p.x, p.z), k, n)
			ok3 = ok3 and near(q3.x, q2.x) and near(q3.z, q2.y) and near(q3.length(), p.length())
			var yaw := 0.7
			okyaw = okyaw and _facing(Seeded.yaw_rotate_n(yaw, k, n)).is_equal_approx(Seeded.rotate_n(_facing(yaw), k, n))
	for yaw in [0.0, 0.7, -2.1, PI]:
		okm = okm and _facing(Seeded.yaw_mirror_x(yaw)).is_equal_approx(Seeded.mirror_x(_facing(yaw)))
		okm = okm and _facing(Seeded.yaw_mirror_z(yaw)).is_equal_approx(Seeded.mirror_z(_facing(yaw)))
	want(ok3, "sym: 2D and 3D rotate_n disagree")
	want(okyaw, "sym: yaw_rotate_n doesn't turn the facing with the position")
	want(okm, "sym: yaw_mirror_x / _z don't mirror the facing")
	var seats: Array = Seeded.ring(Vector3(10, 0, 2), 6, Vector3(10, 0, 0))
	var sum := Vector3.ZERO
	var radii_ok := true
	for s in seats:
		sum += s
		radii_ok = radii_ok and near((s as Vector3).distance_to(Vector3(10, 0, 0)), 2.0)
	want(seats.size() == 6 and seats[0] == Vector3(10, 0, 2) and radii_ok and (sum / 6.0).is_equal_approx(Vector3(10, 0, 0)), "sym: ring of 6")
	want(Seeded.layout_hash(Seeded.ring(p, 4)) == Seeded.layout_hash(Seeded.ring(p, 4)), "sym: ring hash stable")
	out["checks"] = "ok" if fails.is_empty() else "see fails"
	return out
