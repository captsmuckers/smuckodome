extends "res://scripts/modes/paintball/pb_map.gd"
## PINECONE PARK (large): a town park. Bases at the two park gates (east and west). A gazebo in the
## middle, a duck pond north of it (wade in to wash paint off), a playground on each side (a climbing
## tower with a slide: height and a SLUGGER on top), a picnic shelter on each side, hedges, trees and
## benches. Long sight lines down the lawns, broken up by trees, hedges and the gazebo. Mirrored on x = 0.

const Kit = preload("res://scripts/modes/paintball/maps/pb_kit.gd")

const GRASS := Color(0.36, 0.62, 0.28)
const PATH := Color(0.8, 0.74, 0.6)
const WOOD := Color(0.55, 0.38, 0.22)
const DARK_WOOD := Color(0.32, 0.2, 0.12)
const WHITE := Color(0.95, 0.95, 0.95)
const TEAM := [Color(0.95, 0.3, 0.25), Color(0.3, 0.52, 1.0)]
const PLAY := [Color(0.98, 0.78, 0.2), Color(0.3, 0.75, 0.9), Color(0.95, 0.45, 0.6)]

const POND := Vector3(0, 0, 13.5)
const POND_R := 5.2
const GZ_R := 3.4                       # gazebo radius
const TOWER := Vector3(15.5, 0, 10.0)   # playground climbing tower (x > 0 side)
const TOWER_Y := 2.4
const SHELTER := Vector3(14.0, 0, -12.0)
const TREES := [Vector3(8, 0, -14), Vector3(9.5, 0, 19.5), Vector3(21, 0, -15.5), Vector3(25.5, 0, 15), Vector3(26, 0, -11),
	Vector3(19, 0, 2.8), Vector3(10.5, 0, -2.6), Vector3(30, 0, 18.5), Vector3(30, 0, -20.5), Vector3(4.5, 0, -21),
	Vector3(13.5, 0, 20.5), Vector3(28.5, 0, 9.0), Vector3(6.5, 0, 7.6)]


func _init() -> void:
	id = "park"
	name = "PINECONE PARK"
	blurb = "Long lawns, a gazebo in the middle, a playground tower each side."
	size = "large"
	round_time = 120.0
	max_team = 8
	half = Vector2(32, 22)
	bases = [Vector3(-29, 0, 0), Vector3(29, 0, 0)]
	base_r = 3.8
	for t in 2:
		var s := -1.0 if t == 0 else 1.0
		buckets.append(Vector3(s * 30.5, 0, -3.6))
	deck_z = 24.5
	deck_x = 16.0
	deck_y = 3.2
	pool = POND
	pool_r = POND_R
	tramps = []
	sprinklers = [Vector3(-10, 0, 5.5), Vector3(10, 0, 5.5), Vector3(-23, 0, -5.5), Vector3(23, 0, -5.5)]
	jet_len = 7.5
	mower_lanes = [-5.5, 5.5, -18.5, 1.0, -5.5, 5.5]
	for h in [[Vector3(7.5, 0, 4.0), Vector3(3.0, 1.3, 0.8)], [Vector3(7.5, 0, -4.0), Vector3(3.0, 1.3, 0.8)],
			[Vector3(21.5, 0, 0.0), Vector3(0.8, 1.3, 4.0)], [Vector3(24.0, 0, 8.5), Vector3(3.2, 1.3, 0.8)],
			[Vector3(24.0, 0, -8.5), Vector3(3.2, 1.3, 0.8)], [Vector3(13.0, 0, -19.0), Vector3(4.0, 1.3, 0.8)],
			[Vector3(4.0, 0, -12.5), Vector3(0.8, 1.3, 3.0)], [Vector3(17.0, 0, -4.5), Vector3(2.6, 1.3, 0.8)]]:
		hedges.append(h)
		hedges.append([Vector3(-h[0].x, 0, h[0].z), h[1]])
	jugs = [Vector3(0, 0, -9.0), Vector3(-19.0, 0, -9.5), Vector3(19.0, 0, -9.5)]
	weapons = [[Vector3(0, 0.2, 0), "splatter"], [Vector3(0, 0, -18.5), "splatter"],
		[Vector3(-TOWER.x, TOWER_Y, TOWER.z), "slugger"], [Vector3(TOWER.x, TOWER_Y, TOWER.z), "slugger"]]
	crate_box = Rect2(-20, -16, 40, 26)
	dog_start = Vector3(0, 0.6, -6.0)
	cam_shot = "0,46,44,0,0,-1"
	# Cover
	for h in hedges:
		add_cover(h[0], h[1])
	for s in [-1.0, 1.0]:
		for tr in TREES:
			var p := Vector3(s * tr.x, 0, tr.z)
			cover.append([p + Vector3(s * 0.9, 0, 0), p])            # the home side of each trunk
			cover.append([p - Vector3(s * 0.9, 0, 0), p])
		for z in [-0.6, 0.6]:
			add_cover(Vector3(s * SHELTER.x + (-1.6 if z < 0 else 1.6), 0, SHELTER.z), Vector3(0.9, 0.8, 2.2))   # picnic tables
		cover.append([Vector3(s * (GZ_R + 0.9), 0, 2.2), Vector3(s * GZ_R, 0, 2.2)])   # gazebo rail, outside
		cover.append([Vector3(s * (GZ_R + 0.9), 0, -2.2), Vector3(s * GZ_R, 0, -2.2)])
		cover.append([Vector3(s * 1.6, 0.2, 1.6), Vector3(s * 2.4, 0, 2.4)])           # inside the gazebo
		cover.append([Vector3(s * 1.6, 0.2, -1.6), Vector3(s * 2.4, 0, -2.4)])
		cover.append([Vector3(s * (TOWER.x + 0.6), TOWER_Y, TOWER.z), Vector3(s * (TOWER.x - 1.5), TOWER_Y, TOWER.z)])
		cover.append([Vector3(s * 27.0, 0, 4.0), Vector3(s * 28.5, 0, 4.0)])           # base: behind the gate pillars
		cover.append([Vector3(s * 27.0, 0, -4.0), Vector3(s * 28.5, 0, -4.0)])
	# Waypoints: round the gazebo, up the towers, round the pond, a coarse lawn grid
	var pts := [Vector3(GZ_R + 1.0, 0, 0), Vector3(0.0, 0.2, 0.0),
		Vector3(TOWER.x, 0, TOWER.z - 7.4), Vector3(TOWER.x, TOWER_Y, TOWER.z - 1.0), Vector3(TOWER.x, TOWER_Y, TOWER.z),
		Vector3(6.5, 0, 12.0), Vector3(6.5, 0, 17.5), Vector3(11.0, 0, -12.0), Vector3(17.0, 0, -12.0),
		Vector3(6.0, 0, -7.0), Vector3(14.0, 0, -7.0), Vector3(22.0, 0, -7.0), Vector3(28.0, 0, -7.0),
		Vector3(6.0, 0, 7.0), Vector3(22.0, 0, 4.5), Vector3(28.0, 0, 7.0), Vector3(12.0, 0, 0.0), Vector3(26.0, 0, 0.0),
		Vector3(7.0, 0, -17.0), Vector3(19.0, 0, -18.0), Vector3(28.0, 0, -16.0), Vector3(20.0, 0, 15.0), Vector3(28.0, 0, 18.0),
		Vector3(12.0, 0, 15.5)]
	for p in pts:
		nav.append(p)
		if absf(p.x) > 0.01:
			nav.append(Vector3(-p.x, p.y, p.z))
	for z in [-GZ_R - 1.0, GZ_R + 1.0, -17.0, 20.0]:
		nav.append(Vector3(0, 0, z))


func spawn_point(t: int, k: int) -> Vector3:
	var s := -1.0 if t == 0 else 1.0
	k = k % 9
	return Vector3(s * (28.4 + (k / 3) * 1.2), 1.3, (k % 3 - 1) * 2.0 + randf_range(-0.2, 0.2))


func build(m) -> void:
	m.wall_in(Vector3(-36, -3, -28), Vector3(36, 0, 28))
	ground = Build.box(m, Vector3(74, 1, 58), Vector3(0, -0.5, 0), GRASS) as StaticBody3D
	ground.physics_material_override = PhysicsMaterial.new()
	var mm := Kit.Batch.new()
	# Mowed stripes and gravel paths: a long one east-west, a loop round the pond, spurs to the shelters
	for i in 11:
		Build.box(m, Vector3(64, 0.01, 2.0), Vector3(0, 0.006, -20 + i * 4.0), GRASS.lightened(0.07), Vector3.ZERO, false)
	Build.box(m, Vector3(60, 0.03, 2.4), Vector3(0, 0.016, 0), PATH, Vector3.ZERO, false)
	Build.box(m, Vector3(2.4, 0.03, 16), Vector3(0, 0.017, -12), PATH, Vector3.ZERO, false)
	Build.cyl(m, POND_R + 2.2, 0.025, POND + Vector3(0, 0.013, 0), PATH, Vector3.ZERO, false)
	# Edges: a hedge wall with a fence behind the bases; low walls under the decks
	for s in [-1.0, 1.0]:
		Build.fence_wall(m, Vector3(0.2, 1.4, 44), Vector3(s * 33.2, 0.7, 0))
		Build.box(m, Vector3(66.6, 1.2, 0.2), Vector3(0, 0.6, s * 22.6), WHITE)
		Kit.deck(m, s, deck_z, 20.0, 2.2, WOOD, DARK_WOOD)
		for x in range(-30, 31, 4):
			mm.add("nature/plant_bushLarge", Vector3(x + 1.0, 0, s * 21.9), Vector3(0, 1.1, 0), x * 25.0)
		# Park gate behind each base: two brick pillars and an arch sign
		for z in [-4.6, 4.6]:
			Build.box(m, Vector3(1.0, 3.2, 1.0), Vector3(s * 32.4, 1.6, z), Color(0.6, 0.33, 0.25))
			Build.box(m, Vector3(1.2, 0.3, 1.2), Vector3(s * 32.4, 3.35, z), Color(0.85, 0.82, 0.75))
		Build.box(m, Vector3(0.3, 0.9, 9.4), Vector3(s * 32.4, 3.9, 0), DARK_WOOD, Vector3.ZERO, false)
		var lb := Build.label(m, "PINECONE PARK", Vector3(s * 32.2, 3.9, 0), 64, Color(1, 0.92, 0.6), false)
		lb.rotation_degrees.y = -90.0 * s
		lb.outline_size = 12
		lb.double_sided = false
	Build.board(m, "PINECONE\nPARK", Vector3(0, 0, -21.2), 0.0, 40)
	for t in 2:
		Kit.base(m, self, t, Vector2(4.0, 7.5))
	_gazebo(m)
	_pond(m, mm)
	for s in [-1.0, 1.0]:
		_tower(m, s)
		_shelter(m, s)
		# swings next to the tower (visual frame; the seats are just for looks)
		var sw := Vector3(s * (TOWER.x + 1.0), 0, TOWER.z + 5.8)
		for dx in [-2.0, 2.0]:
			for dz in [-0.7, 0.7]:
				Build.box(m, Vector3(0.12, 2.6, 0.12), sw + Vector3(dx, 1.25, dz * 0.9), PLAY[1], Vector3(dz * 18.0, 0, 0), false)
		Build.cyl(m, 0.08, 4.2, sw + Vector3(0, 2.5, 0), PLAY[1], Vector3(0, 0, 90), false)
		for dx in [-1.0, 1.0]:
			Build.box(m, Vector3(0.6, 0.06, 0.3), sw + Vector3(dx, 0.55, 0), Color(0.2, 0.2, 0.22), Vector3.ZERO, false)
			for k in [-0.25, 0.25]:
				Build.box(m, Vector3(0.03, 1.95, 0.03), sw + Vector3(dx + k, 1.55, 0), Color(0.5, 0.5, 0.5), Vector3.ZERO, false)
		# Trees (trunks collide), benches and lamp posts along the paths
		for tr in TREES:
			var kinds := ["nature/tree_pineRoundA", "nature/tree_oak", "nature/tree_default", "nature/tree_tall"]
			Kit.tree(m, Vector3(s * tr.x, 0, tr.z), kinds[int(absf(tr.x + tr.z)) % kinds.size()], 7.5, 0.7, mm)
		for bx in [9.0, 24.0]:
			for bz in [-1.9, 1.9]:
				Build.collider(m, Vector3(1.5, 0.8, 0.6), Vector3(s * bx, 0.4, bz))
				mm.add("holiday/bench", Vector3(s * bx, 0, bz), Vector3(1.5, 0, 0.6), 0.0 if bz > 0 else 180.0)
		for lx in [5.0, 16.5, 27.0]:
			Build.collider(m, Vector3(0.25, 3.6, 0.25), Vector3(s * lx, 1.8, -1.6))
			Build.cyl(m, 0.09, 3.6, Vector3(s * lx, 1.8, -1.6), Color(0.18, 0.2, 0.22), Vector3.ZERO, false)
			mm.add("holiday/lantern", Vector3(s * lx, 3.4, -1.6), Vector3(0, 0.9, 0))
		for sp in sprinklers:
			Build.cyl(m, 0.12, 0.1, sp + Vector3(0, 0.05, 0), Color(0.3, 0.3, 0.3), Vector3.ZERO, false)
	mm.flush(m)
	Build.surround(m, Vector3(0, 0, 0), Vector2(37, 28), 77, "nswe")


## The gazebo: a low round floor, 8 posts, chest-high rails between them except the 4 ways in, a roof.
func _gazebo(m) -> void:
	Build.cyl(m, GZ_R, 0.2, Vector3(0, 0.1, 0), Color(0.92, 0.9, 0.85))
	Build.cyl(m, GZ_R + 0.4, 0.08, Vector3(0, 0.04, 0), Color(0.75, 0.72, 0.66), Vector3.ZERO, false)
	for k in 8:
		var a := TAU * (k + 0.5) / 8.0
		var p := Vector3(cos(a), 0, sin(a)) * (GZ_R - 0.15)
		Build.cyl(m, 0.13, 3.0, p + Vector3(0, 1.6, 0), WHITE)
	for k in 8:
		var a := TAU * k / 8.0
		if k % 2 == 0:
			continue   # entrances at 0, 90, 180, 270 degrees
		var p := Vector3(cos(a), 0, sin(a)) * (GZ_R - 0.15) * cos(PI / 8.0)
		var rail := Build.box(m, Vector3(0.12, 0.95, 2.5), p + Vector3(0, 0.67, 0), WHITE)
		rail.rotation.y = -a
	Build.cyl(m, GZ_R + 0.6, 0.22, Vector3(0, 3.2, 0), Color(0.45, 0.62, 0.5))
	Build.cyl(m, GZ_R - 0.6, 0.3, Vector3(0, 3.45, 0), Color(0.45, 0.62, 0.5), Vector3.ZERO, false)
	Build.cyl(m, 1.4, 0.35, Vector3(0, 3.75, 0), Color(0.45, 0.62, 0.5), Vector3.ZERO, false)
	Build.cyl(m, 0.2, 0.7, Vector3(0, 4.2, 0), Color(0.95, 0.8, 0.3), Vector3.ZERO, false)


## The duck pond: shallow water you can wade through (washes paint off), a stone rim, lily pads, ducks.
func _pond(m, mm) -> void:
	Build.cyl(m, POND_R, 0.02, POND + Vector3(0, 0.02, 0), Color(0.18, 0.32, 0.38), Vector3.ZERO, false)
	Build.cyl(m, POND_R - 0.1, 0.32, POND + Vector3(0, 0.16, 0), Color(0.3, 0.6, 1.0, 0.6), Vector3.ZERO, false)
	for i in 14:
		var a := TAU * i / 14.0
		if i == 0 or i == 7:
			continue   # two gaps to wade in east and west
		mm.add("nature/rock_largeA", POND + Vector3(cos(a), 0, sin(a)) * (POND_R + 0.2), Vector3(1.1, 0.45, 0), rad_to_deg(-a))
	for p in [Vector3(-2, 0, 1.5), Vector3(2.4, 0, -1.2), Vector3(-0.6, 0, -2.8), Vector3(1.0, 0, 2.6)]:
		mm.add("nature/lily_large", POND + p + Vector3(0, 0.3, 0), Vector3(0.9, 0, 0), p.x * 50.0)
	for p in [Vector3(-1.0, 0, 0.4), Vector3(1.6, 0, 1.0), Vector3(0.2, 0, -1.6)]:
		var d: Vector3 = POND + p + Vector3(0, 0.38, 0)
		Build.box(m, Vector3(0.34, 0.2, 0.26), d, Color(1.0, 0.85, 0.2), Vector3(0, p.x * 60.0, 0), false)
		Build.box(m, Vector3(0.16, 0.16, 0.16), d + Vector3(0.12, 0.16, 0), Color(1.0, 0.85, 0.2), Vector3(0, p.x * 60.0, 0), false)
		Build.box(m, Vector3(0.08, 0.05, 0.06), d + Vector3(0.23, 0.15, 0), Color(1.0, 0.5, 0.1), Vector3(0, p.x * 60.0, 0), false)
	var lb := Build.paint(m, "DUCK POND\nNO FISHING", POND + Vector3(0, 0.04, -POND_R - 1.5), 54, Color(1, 1, 1, 0.7))
	lb.rotation_degrees.y = 0.0


## A playground climbing tower: a platform on posts, rails, stairs up from the middle side, a slippery
## slide down the outside, monkey bars.
func _tower(m, s: float) -> void:
	var c := Vector3(s * TOWER.x, 0, TOWER.z)
	var y := TOWER_Y
	var col: Color = PLAY[0]
	Build.box(m, Vector3(3.0, 0.2, 3.0), c + Vector3(0, y - 0.1, 0), WOOD)
	for dx in [-1.4, 1.4]:
		for dz in [-1.4, 1.4]:
			Build.box(m, Vector3(0.22, y + 2.5, 0.22), c + Vector3(dx, (y + 2.5) * 0.5, dz), PLAY[2])
	# rails: inner side (toward the centre, -s) solid, the +z side solid, gaps for the stairs (-z) and the slide (+s)
	Build.box(m, Vector3(0.12, 1.0, 2.8), c + Vector3(-s * 1.45, y + 0.5, 0), col)
	Build.box(m, Vector3(2.8, 1.0, 0.12), c + Vector3(0, y + 0.5, 1.45), col)
	Build.box(m, Vector3(0.55, 1.0, 0.12), c + Vector3(-s * 1.17, y + 0.5, -1.45), col)
	Build.box(m, Vector3(0.55, 1.0, 0.12), c + Vector3(s * 1.17, y + 0.5, -1.45), col)
	Build.box(m, Vector3(0.12, 1.0, 0.8), c + Vector3(s * 1.45, y + 0.5, 1.0), col)
	Build.box(m, Vector3(0.12, 1.0, 0.8), c + Vector3(s * 1.45, y + 0.5, -1.0), col)
	# a pointy roof
	Build.box(m, Vector3(3.4, 0.15, 3.4), c + Vector3(0, y + 2.6, 0), PLAY[1])
	Build.cyl(m, 1.2, 0.5, c + Vector3(0, y + 2.9, 0), PLAY[1], Vector3.ZERO, false)
	# stairs up from -z
	Kit.stairs(m, c + Vector3(0, 0, -6.6), c + Vector3(0, y, -1.5), 1.6, col.darkened(0.2))
	for k in [-0.85, 0.85]:
		Build.box(m, Vector3(0.08, 0.1, 5.6), c + Vector3(k, y * 0.5 + 0.95, -4.05), PLAY[2], Vector3(-rad_to_deg(atan2(y, 5.1)), 0, 0), false)
	# slide down the outside (+s): slippery, steep
	var sl := Build.ramp(m, 1.0, 4.2, y, c + Vector3(s * 3.6, y * 0.5 - 0.05, 0), -90.0 * s + 180.0, PLAY[1])
	sl.set_meta("slippery", true)
	for k in [-0.55, 0.55]:
		Build.box(m, Vector3(4.9, 0.3, 0.06), c + Vector3(s * 3.6, y * 0.5 + 0.2, k), PLAY[1].darkened(0.2), Vector3(0, 0, -s * rad_to_deg(atan2(y, 4.2))), false)
	# monkey bars over to a little frame toward the pond side
	var mb := c + Vector3(-s * 3.8, 0, 0.0)
	for dz in [-0.5, 0.5]:
		Build.box(m, Vector3(0.12, 2.2, 0.12), mb + Vector3(-s * 1.0, 1.1, dz), PLAY[2], Vector3.ZERO, false)
		Build.box(m, Vector3(3.6, 0.08, 0.08), mb + Vector3(s * 0.6, 2.2, dz), PLAY[2], Vector3.ZERO, false)
	for i in 6:
		Build.box(m, Vector3(0.06, 0.06, 1.0), mb + Vector3(s * (-0.8 + i * 0.55), 2.22, 0), Color(0.75, 0.75, 0.78), Vector3.ZERO, false)
	Build.collider(m, Vector3(0.3, 2.2, 1.2), mb + Vector3(-s * 1.0, 1.1, 0))
	# wood chips under it all
	Build.box(m, Vector3(12, 0.03, 15), c + Vector3(0, 0.014, -1.0), Color(0.62, 0.45, 0.3), Vector3.ZERO, false)


## A picnic shelter: a roof on four posts, two picnic tables under it.
func _shelter(m, s: float) -> void:
	var c := Vector3(s * SHELTER.x, 0, SHELTER.z)
	for dx in [-2.8, 2.8]:
		for dz in [-1.9, 1.9]:
			Build.box(m, Vector3(0.25, 3.0, 0.25), c + Vector3(dx, 1.5, dz), DARK_WOOD)
	Build.box(m, Vector3(6.6, 0.2, 4.6), c + Vector3(0, 3.1, 0), Color(0.6, 0.26, 0.2))
	for k in [-1.0, 1.0]:
		Build.box(m, Vector3(6.8, 0.2, 2.6), c + Vector3(0, 3.55, k * 1.15), Color(0.6, 0.26, 0.2), Vector3(k * 20.0, 0, 0), false)
	Build.box(m, Vector3(6.6, 0.03, 4.6), c + Vector3(0, 0.016, 0), Color(0.72, 0.71, 0.68), Vector3.ZERO, false)
	for tx in [-1.6, 1.6]:
		var t := c + Vector3(tx, 0, 0)
		Build.collider(m, Vector3(0.9, 0.8, 2.2), t + Vector3(0, 0.4, 0))
		Build.box(m, Vector3(0.9, 0.08, 2.2), t + Vector3(0, 0.78, 0), WOOD, Vector3.ZERO, false)
		for bx in [-0.75, 0.75]:
			Build.box(m, Vector3(0.3, 0.06, 2.2), t + Vector3(bx, 0.45, 0), WOOD, Vector3.ZERO, false)
		for lz in [-0.85, 0.85]:
			Build.box(m, Vector3(1.6, 0.06, 0.08), t + Vector3(0, 0.4, lz), DARK_WOOD, Vector3(0, 0, 25), false)
			Build.box(m, Vector3(1.6, 0.06, 0.08), t + Vector3(0, 0.4, lz), DARK_WOOD, Vector3(0, 0, -25), false)
	var tc := c + Vector3(s * 3.4, 0, 2.6)
	Build.collider(m, Vector3(0.6, 1.0, 0.6), tc + Vector3(0, 0.5, 0))
	Build.model(m, "furniture/trashcan", tc, Vector3(0, 1.0, 0))
