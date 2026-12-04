extends "res://scripts/modes/paintball/pb_map.gd"
## THE BACKYARD: the original fenced lawn. Bases east and west, a kiddie pool in the middle, a shed to the
## north, hedges for cover, two trampolines, heckler decks north and south.

const Kit = preload("res://scripts/modes/paintball/maps/pb_kit.gd")

const GRASS := Color(0.36, 0.62, 0.28)
const WOOD := Color(0.55, 0.38, 0.22)
const DARK_WOOD := Color(0.32, 0.2, 0.12)
const WHITE := Color(0.95, 0.95, 0.95)
const BLACK := Color(0.08, 0.08, 0.08)
const TEAM_COLORS := [Color(0.95, 0.25, 0.2), Color(0.25, 0.5, 1.0)]
const TEAM_NAMES := ["RED", "BLUE"]
const SHED := [Vector3(0, 0, -8.8), Vector3(4.0, 2.4, 2.6)]
const TABLE := [Vector3(0, 0, 9.0), Vector3(2.4, 0.8, 1.0)]


func _init() -> void:
	id = "backyard"
	name = "THE BACKYARD"
	half = Vector2(17, 13)
	bases = [Vector3(-15, 0, 0), Vector3(15, 0, 0)]
	for t in 2:
		buckets.append(bases[t] + Vector3((1.0 if t == 0 else -1.0) * -1.3, 0, -3.0))
	deck_z = 16.0
	pool = Vector3.ZERO
	pool_r = 2.1
	tramps = [Vector3(-5, 0, 8.5), Vector3(5, 0, 8.5)]
	sprinklers = [Vector3(-6.5, 0, -4.5), Vector3(6.5, 0, -4.5), Vector3(-6.5, 0, 4.0), Vector3(6.5, 0, 4.0)]
	mower_lanes = [-1.5, 4.5, -6.0, 0.5, 6.5, -3.5]
	hedges = [
		[Vector3(-3.2, 0, -3.5), Vector3(3.2, 1.3, 0.8)], [Vector3(3.2, 0, -3.5), Vector3(3.2, 1.3, 0.8)],
		[Vector3(-8.5, 0, 0.5), Vector3(0.8, 1.3, 3.6)], [Vector3(8.5, 0, 0.5), Vector3(0.8, 1.3, 3.6)],
		[Vector3(-11.5, 0, -6.5), Vector3(2.6, 1.2, 0.8)], [Vector3(11.5, 0, -6.5), Vector3(2.6, 1.2, 0.8)],
		[Vector3(-11.5, 0, 6.5), Vector3(2.6, 1.2, 0.8)], [Vector3(11.5, 0, 6.5), Vector3(2.6, 1.2, 0.8)],
		[Vector3(-2.5, 0, 4.5), Vector3(2.0, 1.2, 0.8)], [Vector3(2.5, 0, 4.5), Vector3(2.0, 1.2, 0.8)],
	]
	jugs = [Vector3(0, 0, 6.6), Vector3(0, 0, -6.3)]
	weapons = [[Vector3(0, 0, -11.4), "slugger"], [Vector3(0, 0, 11.6), "splatter"]]
	# Bots: a spot on each side of every hedge, the shed and the table ([spot, what you hide behind]).
	for h in hedges + [SHED, TABLE]:
		var c: Vector3 = h[0]
		var sz: Vector3 = h[1]
		if sz.x > sz.z:
			for s in [-1.0, 1.0]:
				cover.append([c + Vector3(0, 0, s * (sz.z * 0.5 + 0.7)), c])
		else:
			for s in [-1.0, 1.0]:
				cover.append([c + Vector3(s * (sz.x * 0.5 + 0.7), 0, 0), c])
	crate_box = Rect2(-6, -7, 12, 14)
	dog_start = Vector3(0, 0.6, -6.5)


func build(m) -> void:
	var HALF_X := half.x
	var HALF_Z := half.y
	m.wall_in(Vector3(-HALF_X - 3, -3, -HALF_Z - 5), Vector3(HALF_X + 3, 0, HALF_Z + 5))   # hard walls: nobody leaves the map (playtest 2026-11-28)
	cage(m, HALF_X + 1.3, HALF_Z + 1.4)   # the fences (x) and the low wall under the deck rail (z): no bounce clears them
	ground = Build.box(m, Vector3(HALF_X * 2 + 6, 1, HALF_Z * 2 + 10), Vector3(0, -0.5, 0), GRASS) as StaticBody3D
	ground.physics_material_override = PhysicsMaterial.new()
	# Mowed stripes (visual)
	for i in 9:
		Build.box(m, Vector3(HALF_X * 2, 0.01, 1.6), Vector3(0, 0.006, -HALF_Z + 1.5 + i * 3.0), GRASS.lightened(0.08), Vector3.ZERO, false)
	# Fences (left/right behind the bases), decks north and south for the eliminated
	Kit.fence_wall(m, Vector3(0.2, 1.4, HALF_Z * 2), Vector3(-HALF_X - 1.2, 0.7, 0))
	Kit.fence_wall(m, Vector3(0.2, 1.4, HALF_Z * 2), Vector3(HALF_X + 1.2, 0.7, 0))
	for s in [-1.0, 1.0]:
		var dz: float = s * deck_z
		Build.box(m, Vector3(28, 2.2, 3.2), Vector3(0, 1.1, dz + s * 0.6), WOOD)
		Build.box(m, Vector3(28.4, 0.12, 3.4), Vector3(0, 2.26, dz + s * 0.6), DARK_WOOD, Vector3.ZERO, false)
		Build.box(m, Vector3(HALF_X * 2 + 2.6, 1.2, 0.2), Vector3(0, 0.6, s * (HALF_Z + 1.2)), WHITE)   # low wall under the deck rail
		var rail := Node3D.new()   # (the hecklers' rail: out of play; scripts/hitbox_audit.gd skips it)
		rail.set_meta("hitbox_skip", "deck")
		m.add_child(rail)
		Build.fence_line(rail, Vector3(-14, 2.3, dz - s * 0.9), Vector3(14, 2.3, dz - s * 0.9), "suburban/fence", 1.75, 0.9)
		Build.barrier(m, Vector3(30, 3.0, 0.3), Vector3(0, 3.6, dz - s * 1.0))     # hecklers stay on the deck
		Build.barrier(m, Vector3(0.3, 3.0, 4), Vector3(-14.2, 3.6, dz + s * 0.6))
		Build.barrier(m, Vector3(0.3, 3.0, 4), Vector3(14.2, 3.6, dz + s * 0.6))
		Build.barrier(m, Vector3(30, 3.0, 0.3), Vector3(0, 3.6, dz + s * 2.3))
	# Bases: tarp, paint bucket
	for t in 2:
		var b: Vector3 = bases[t]
		Build.box(m, Vector3(4.0, 0.02, 7.0), b + Vector3(0, 0.012, 0), Color(TEAM_COLORS[t], 0.8), Vector3.ZERO, false)
		var bucket: Vector3 = buckets[t]
		Kit.bucket_body(m, bucket)
		if Build.model(m, "survival/bucket", bucket, Vector3(0, 0.7, 0)) == null:
			Build.cyl(m, 0.35, 0.6, bucket + Vector3(0, 0.3, 0), TEAM_COLORS[t], Vector3.ZERO, false)
		Build.cyl(m, 0.3, 0.05, bucket + Vector3(0, 0.62, 0), TEAM_COLORS[t], Vector3.ZERO, false)
		Build.paint(m, TEAM_NAMES[t] + "\nBASE", b + Vector3(0, 0.012, 0), 110, TEAM_COLORS[t].lightened(0.55), 90.0 if t == 0 else -90.0)
	# Kiddie pool in the middle: slippery, but it washes paint off you
	var pool_floor := Build.box(m, Vector3(pool_r * 2, 0.06, pool_r * 2), pool + Vector3(0, 0.03, 0), Color(0.3, 0.6, 0.95))
	pool_floor.set_meta("slippery", true)
	Build.cyl(m, pool_r - 0.05, 0.3, pool + Vector3(0, 0.15, 0), Color(0.45, 0.75, 1.0, 0.6), Vector3.ZERO, false)
	for i in 10:
		var a := TAU * i / 10.0
		var seg := Build.box(m, Vector3(1.4, 0.45, 0.22), pool + Vector3(cos(a) * pool_r, 0.22, sin(a) * pool_r), Color(0.95, 0.5, 0.75))
		seg.rotation.y = -a + PI * 0.5
	# Garden shed, north middle
	Build.box(m, SHED[1], SHED[0] + Vector3(0, 1.2, 0), Color(0.62, 0.45, 0.3))
	Build.box(m, Vector3(4.6, 0.25, 3.2), Vector3(0, 2.5, -8.8), Color(0.35, 0.22, 0.15), Vector3(0, 0, 0), true)
	Build.box(m, Vector3(1.0, 1.8, 0.05), Vector3(0, 0.9, -7.47), DARK_WOOD, Vector3.ZERO, false)
	# Trampolines
	for tp in tramps:
		Build.cyl(m, tramp_r, tramp_top, tp + Vector3(0, tramp_top * 0.5, 0), Color(0.15, 0.15, 0.18))
		Build.cyl(m, tramp_r + 0.12, 0.06, tp + Vector3(0, tramp_top + 0.02, 0), Color(0.2, 0.55, 0.95), Vector3.ZERO, false)
		Build.paint(m, "BOING", tp + Vector3(0, tramp_top + 0.06, 0), 46, Color(1, 1, 1, 0.8))
	# Sprinkler heads (flush with the lawn until they come on)
	for s in sprinklers:
		Build.cyl(m, 0.12, 0.1, s + Vector3(0, 0.05, 0), Color(0.3, 0.3, 0.3), Vector3.ZERO, false)
	# Trees in the corners (a trunk collider that follows the model's trunk, model on top)
	for c in [Vector3(-14.5, 0, -10.5), Vector3(14.5, 0, 10.5)]:
		Kit.tree(m, c, "nature/tree_oak", 6.5, 0.7)
	# Gary and Linda, the neighbours (blower round)
	for g in [[Vector3(12.5, 2.3, -deck_z - 1.6), 0.0], [Vector3(-12.5, 2.3, deck_z + 1.6), 180.0]]:
		var n := Build.model(m, "characters/character-male-d" if g[1] == 0.0 else "characters/character-female-c", g[0], Vector3(0, 1.7, 0), g[1])
		if n != null:
			Build.Models.play(n, "idle")
			n.set_meta("hitbox_skip", "deck")   # (behind the hecklers' rail: out of play)
	Build.surround(m, Vector3(0, 0, 0), Vector2(HALF_X + 2, deck_z + 3), 27, "nswe")


func props(m) -> void:
	for s in [-1.0, 1.0]:
		# (boxes that follow the models, hitbox audit 2026-12-04: one 0.7 x 0.8 x 1.6 box stopped paint over the seat)
		m.furniture("", {"color": Color(0.95, 0.95, 0.95), "model": "furniture/loungeChair", "model_yaw": 90.0, "mass": 18.0, "fragility": 0.0, "parts": [
			{"size": Vector3(0.7, 0.4, 1.6), "offset": Vector3(0, -0.2, 0), "color": Color(0.95, 0.95, 0.95)},           # seat
			{"size": Vector3(0.15, 0.8, 1.0), "offset": Vector3(-0.275, 0, 0), "color": Color(0.95, 0.95, 0.95)},        # back
			{"size": Vector3(0.7, 0.65, 0.3), "offset": Vector3(0, -0.075, 0.65), "color": Color(0.95, 0.95, 0.95)},     # arms
			{"size": Vector3(0.7, 0.65, 0.3), "offset": Vector3(0, -0.075, -0.65), "color": Color(0.95, 0.95, 0.95)}]}, Vector3(s * 4.5, 0.5, -0.8))
		m.furniture("", {"shape": "cyl", "radius": 0.35, "height": 0.9, "color": Color(0.35, 0.4, 0.38), "model": "furniture/trashcan", "mass": 12.0, "fragility": 0.0}, Vector3(s * 12.5, 0.5, 9.5))
		m.furniture("", {"size": Vector3(0.8, 1.0, 0.8), "color": BLACK, "mass": 30.0, "fragility": 0.0, "parts": [
			{"size": Vector3(0.9, 0.5, 0.6), "offset": Vector3(0, 0.35, 0), "color": Color(0.15, 0.15, 0.15)},
			{"size": Vector3(0.1, 0.6, 0.1), "offset": Vector3(-0.35, -0.2, 0), "color": Color(0.3, 0.3, 0.3)},
			{"size": Vector3(0.1, 0.6, 0.1), "offset": Vector3(0.35, -0.2, 0), "color": Color(0.3, 0.3, 0.3)}]}, Vector3(s * 12.0, 0.6, -10.0))
		m.furniture("", {"size": Vector3(1.0, 1.0, 1.0), "color": Color(0.7, 0.55, 0.35), "model": "survival/box-large", "mass": 15.0, "fragility": 0.0}, Vector3(s * 6.0, 0.6, 10.5))
	var tx: float = TABLE[1].x * 0.5
	m.furniture("", {"color": WOOD, "model": "furniture/table", "mass": 45.0, "fragility": 0.0, "parts": [
		{"size": Vector3(TABLE[1].x, 0.2, TABLE[1].z), "offset": Vector3(0, 0.3, 0), "color": WOOD},                  # top
		{"size": Vector3(0.15, 0.6, 0.1), "offset": Vector3(-tx + 0.075, -0.1, -0.45), "color": WOOD},              # legs
		{"size": Vector3(0.15, 0.6, 0.1), "offset": Vector3(tx - 0.075, -0.1, -0.45), "color": WOOD},
		{"size": Vector3(0.15, 0.6, 0.1), "offset": Vector3(-tx + 0.075, -0.1, 0.45), "color": WOOD},
		{"size": Vector3(0.15, 0.6, 0.1), "offset": Vector3(tx - 0.075, -0.1, 0.45), "color": WOOD},
		{"size": Vector3(TABLE[1].x - 0.2, 0.1, 0.1), "offset": Vector3(0, -0.25, 0), "color": WOOD},               # stretchers
		{"size": Vector3(0.1, 0.1, 0.8), "offset": Vector3(-tx + 0.075, -0.25, 0), "color": WOOD},
		{"size": Vector3(0.1, 0.1, 0.8), "offset": Vector3(tx - 0.075, -0.25, 0), "color": WOOD}]}, TABLE[0] + Vector3(0, 0.5, 0))
