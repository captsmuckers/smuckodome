extends "res://scripts/modes/paintball/pb_map.gd"
## CUL-DE-SAC SHOWDOWN (small, close quarters): the Reds and the Blues, two rival families in matching
## two-storey houses across a dead-end street. Each team spawns in its fenced backyard; the house is the
## way through (back door, front door, a side door, stairs to an upstairs with a street balcony), or
## round the side yards through a gate. The street: a moving van parked in the turning circle, parked
## cars and bins. Height: the balconies, the upstairs windows, a treehouse in each side yard.
## Mirrored on x = 0. Layout (one side, x > 0): street |x| < 5, front lawn 5..8, house 8..16 (|z| < 6),
## backyard 16..22, side yards |z| 6..13 (treehouse at +z, driveway at -z).

const Kit = preload("res://scripts/modes/paintball/maps/pb_kit.gd")

const GRASS := Color(0.36, 0.62, 0.28)
const ASPHALT := Color(0.22, 0.22, 0.24)
const CONCRETE := Color(0.72, 0.71, 0.68)
const WOOD := Color(0.55, 0.38, 0.22)
const DARK_WOOD := Color(0.32, 0.2, 0.12)
const WHITE := Color(0.95, 0.95, 0.95)
const FLOOR := Color(0.62, 0.45, 0.3)
const SIDING := [Color(0.93, 0.66, 0.6), Color(0.62, 0.76, 0.93)]   # the Reds' house, the Blues' house
const ROOF := [Color(0.45, 0.2, 0.18), Color(0.2, 0.26, 0.42)]
const TRIM := [Color(0.95, 0.3, 0.25), Color(0.3, 0.52, 1.0)]

const HX0 := 8.0     # house front wall (|x|)
const HX1 := 16.0    # house back wall
const HZ := 6.0      # house half width
const UP := 3.0      # upstairs floor
const WALL_H := 2.7  # wall height per floor
const ST_Z := -5.25  # stairs run along x here (inside the -z wall)
const ST_X0 := 9.4   # stairs bottom ... top (|x|)
const ST_X1 := 15.6
const TH := Vector3(8.0, 2.6, 10.5)   # treehouse platform centre (x > 0 side)
const VAN := [Vector3(0, 0, -2.5), Vector3(2.6, 3.0, 7.2)]


func _init() -> void:
	id = "culdesac"
	name = "CUL-DE-SAC SHOWDOWN"
	blurb = "Two houses, one street. Through the house or round the side."
	size = "small"
	round_time = 80.0
	max_team = 6
	half = Vector2(22, 13)
	bases = [Vector3(-19.6, 0, 0), Vector3(19.6, 0, 0)]
	base_r = 3.2
	for t in 2:
		var s := -1.0 if t == 0 else 1.0
		buckets.append(Vector3(s * 20.8, 0, -3.2))
	deck_z = 15.5
	deck_x = 11.0
	deck_y = 3.2
	tramps = [Vector3(-19.5, 0, -9.6), Vector3(19.5, 0, -9.6)]
	sprinklers = [Vector3(-19.0, 0, 6.0), Vector3(19.0, 0, 6.0), Vector3(-6.6, 0, -9.0), Vector3(6.6, 0, -9.0)]
	jet_len = 6.0
	hedges = []
	for h in [[Vector3(6.4, 0, 4.2), Vector3(0.8, 1.2, 2.6)], [Vector3(6.4, 0, -4.2), Vector3(0.8, 1.2, 2.6)]]:
		hedges.append(h)
		hedges.append([Vector3(-h[0].x, 0, h[0].z), h[1]])
	jugs = [Vector3(0, 0, 9.5), Vector3(0, 0, -11.0)]
	weapons = [[Vector3(0, 0, 4.0), "splatter"], [Vector3(-TH.x, TH.y, TH.z + 0.6), "slugger"], [Vector3(TH.x, TH.y, TH.z + 0.6), "slugger"]]
	crate_box = Rect2(-4, -11, 8, 22)
	dog_start = Vector3(0, 0.6, 8.0)
	cam_shot = "0,30,30,0,0,-1"
	# Cover for the bots: [spot, what it hides behind]
	for h in hedges:
		add_cover(h[0], h[1])
	add_cover(VAN[0], VAN[1], 0.8)
	for s in [-1.0, 1.0]:
		add_cover(Vector3(s * 3.3, 0, 8.0), Vector3(1.9, 1.4, 4.2))           # parked cars on the street
		add_cover(Vector3(s * 11.5, 0, -10.0), Vector3(4.2, 1.4, 1.9))        # cars in the driveways
		add_cover(Vector3(s * 11.5, 0, 2.6), Vector3(0.9, 1.0, 2.4))          # kitchen island
		add_cover(Vector3(s * 5.2, 0, -7.6), Vector3(0.8, 1.0, 1.8))          # bins at the curb
		for z in [-3.5, 3.5]:
			cover.append([Vector3(s * (HX0 + 0.8), 0, z), Vector3(s * HX0, 0, z)])       # downstairs, by the front windows
			cover.append([Vector3(s * (HX0 + 0.8), UP, z), Vector3(s * HX0, UP, z)])     # upstairs, by the front windows
		cover.append([Vector3(s * (HX1 + 0.8), 0, -1.0), Vector3(s * HX1, 0, -1.0)])  # backyard, behind the house
		cover.append([Vector3(s * (TH.x + 0.4), TH.y, TH.z), Vector3(s * (TH.x - 1.4), TH.y, TH.z)])   # treehouse wall
		cover.append([Vector3(s * 14.6, 0, -9.0), Vector3(s * 16.0, 0, -9.0)])        # by the back fence
		cover.append([Vector3(s * 14.6, 0, 7.9), Vector3(s * 16.0, 0, 9.5)])
	# Waypoints: doors (both sides of each), the stairs, the side gates, the street, the treehouse ramp.
	var pts := [
		Vector3(7.0, 0, 0), Vector3(9.0, 0, 0),                       # front door
		Vector3(15.0, 0, 2.25), Vector3(17.0, 0, 2.25),               # back door
		Vector3(13.5, 0, 5.0), Vector3(13.5, 0, 7.2),                 # side door
		Vector3(12.0, 0, -1.0), Vector3(12.5, 0, -3.6),               # downstairs
		Vector3(8.75, 0, ST_Z), Vector3(ST_X1 - 0.4, UP, ST_Z), Vector3(15.0, UP, -3.3),   # stairs bottom, top, landing
		Vector3(12.0, UP, 0.5), Vector3(9.2, UP, 0), Vector3(7.3, UP, 0),           # upstairs, balcony door, balcony
		Vector3(15.0, 0, 7.9), Vector3(17.2, 0, 7.9), Vector3(15.0, 0, -7.9), Vector3(17.2, 0, -7.9),   # side gates
		Vector3(19.5, 0, 0), Vector3(19.0, 0, 9.5), Vector3(19.0, 0, -6.5),         # backyard
		Vector3(11.5, 0, 7.6), Vector3(11.5, 0, -7.4), Vector3(13.0, 0, -12.2), Vector3(7.0, 0, -12.0),  # side yards
		Vector3(15.4, 0, 10.4), Vector3(15.6, 0, 11.6), Vector3(TH.x + 2.0, TH.y, 11.6), Vector3(TH.x, TH.y, TH.z),   # treehouse
		Vector3(6.5, 0, 7.0), Vector3(6.5, 0, -7.2), Vector3(3.6, 0, -9.5), Vector3(3.6, 0, 3.5),   # front lawn / street
		Vector3(3.8, 0, 11.5),
	]
	for p in pts:
		nav.append(p)
		nav.append(Vector3(-p.x, p.y, p.z))
	nav.append(Vector3(0, 0, -10.0))
	nav.append(Vector3(0, 0, 4.0))
	nav.append(Vector3(0, 0, 11.0))


func spawn_point(t: int, k: int) -> Vector3:
	var s := -1.0 if t == 0 else 1.0
	k = k % 9
	return Vector3(s * (19.0 + (k / 3) * 1.1), 1.3, (k % 3 - 1) * 2.0 + randf_range(-0.2, 0.2))


func build(m) -> void:
	m.wall_in(Vector3(-25, -3, -19), Vector3(25, 0, 19))
	cage(m, 22.4, 13.5)   # the back fences (x) and the side fences / street ends (z): no bounce clears them
	ground = Build.box(m, Vector3(52, 1, 40), Vector3(0, -0.5, 0), GRASS) as StaticBody3D
	ground.physics_material_override = PhysicsMaterial.new()
	var mm := Kit.Batch.new()
	# The street: a strip in from the +z edge, a turning circle in the middle, curbs and sidewalks.
	Build.box(m, Vector3(9, 0.04, 16), Vector3(0, 0.02, 5.5), ASPHALT, Vector3.ZERO, false)
	Build.cyl(m, 7.6, 0.04, Vector3(0, 0.021, -3.5), ASPHALT, Vector3.ZERO, false)
	Build.cyl(m, 8.4, 0.03, Vector3(0, 0.012, -3.5), CONCRETE, Vector3.ZERO, false)
	for s in [-1.0, 1.0]:
		Build.box(m, Vector3(1.0, 0.03, 9.5), Vector3(s * 5.0, 0.016, 8.6), CONCRETE, Vector3.ZERO, false)
	for i in 4:
		Build.box(m, Vector3(0.12, 0.012, 1.4), Vector3(0, 0.045, 1.5 + i * 3.0), Color(0.95, 0.85, 0.3), Vector3.ZERO, false)   # centre line
	Build.paint(m, "DEAD END", Vector3(0, 0.05, -9.5), 90, Color(1, 1, 1, 0.75), 0.0)
	# Edges: back fences, the end of the street, a barricade where the road leaves
	for s in [-1.0, 1.0]:
		Build.fence_wall(m, Vector3(0.2, 1.4, 26), Vector3(s * 22.3, 0.7, 0))
		Build.fence_wall(m, Vector3(17.4, 1.4, 0.2), Vector3(s * 13.7, 0.7, -13.2))
		Build.fence_wall(m, Vector3(17.4, 1.4, 0.2), Vector3(s * 13.7, 0.7, 13.2))
		# backyard side fences with a gate gap at |z| 7 .. 8.8
		for zs in [-1.0, 1.0]:
			Build.fence_wall(m, Vector3(0.2, 1.4, 1.0), Vector3(s * HX1, 0.7, zs * 6.5))
			Build.fence_wall(m, Vector3(0.2, 1.4, 4.2), Vector3(s * HX1, 0.7, zs * 10.9))
			Build.box(m, Vector3(0.14, 1.6, 0.14), Vector3(s * HX1, 0.8, zs * 7.0), WHITE)
			Build.box(m, Vector3(0.14, 1.6, 0.14), Vector3(s * HX1, 0.8, zs * 8.8), WHITE)
	Build.box(m, Vector3(10.0, 1.4, 0.3), Vector3(0, 0.7, -13.2), Color(0.85, 0.82, 0.75))
	for x in [-3.0, 0.0, 3.0]:
		Build.box(m, Vector3(2.2, 0.25, 0.12), Vector3(x, 1.0, 13.3), Color(0.95, 0.5, 0.1), Vector3.ZERO, false)
		Build.box(m, Vector3(2.2, 0.25, 0.12), Vector3(x, 0.6, 13.3), WHITE, Vector3.ZERO, false)
	Build.collider(m, Vector3(10.0, 1.4, 0.3), Vector3(0, 0.7, 13.3))
	Build.board(m, "ROAD CLOSED\nFAMILY FEUD", Vector3(0, 1.9, 13.25), 180.0, 30)
	# Heckler decks: the neighbours' porches at both ends of the street
	for s in [-1.0, 1.0]:
		Kit.deck(m, s, deck_z, 14.0, 2.2, WOOD, DARK_WOOD)
	# The two houses
	for t in 2:
		_house(m, t)
		# Nobody lands on the roof: a player-only block over each house from the top of the walls up (a
		# trampoline bounce reached it; pb_lab.gd paintball_tramp_culdesac)
		var top := UP + WALL_H
		Build.barrier(m, Vector3(HX1 - HX0 + 0.9, CAGE_H - top, HZ * 2 + 0.9), Vector3((-1.0 if t == 0 else 1.0) * (HX0 + HX1) * 0.5, top + (CAGE_H - top) * 0.5, 0))
		Kit.base(m, self, t, Vector2(3.6, 7.0))
	# Moving van in the turning circle (big middle cover), boxes behind it
	Build.collider(m, VAN[1], VAN[0] + Vector3(0, VAN[1].y * 0.5, 0))
	if Build.model(m, "car/delivery", VAN[0], Vector3(VAN[1].x, 0, VAN[1].z), 0.0, true) == null:
		Build.box(m, VAN[1], VAN[0] + Vector3(0, VAN[1].y * 0.5, 0), WHITE, Vector3.ZERO, false)
	for k in [-1.0, 1.0]:
		var lb := Build.label(m, "SMUCKO MOVERS", VAN[0] + Vector3(k * 1.33, 2.0, 1.2), 44, Color(1, 0.95, 0.6), false)
		lb.rotation_degrees.y = 90.0 * k
		lb.outline_size = 10
		lb.double_sided = false
	for s in [-1.0, 1.0]:
		Kit.car(m, Vector3(s * 3.3, 0, 8.0), 0.0, "car/sedan" if s < 0 else "car/suv", mm)
		Kit.car(m, Vector3(s * 11.5, 0, -10.0), 90.0, "car/hatchback-sports", mm)
		Build.box(m, Vector3(5.2, 0.03, 3.0), Vector3(s * 11.5, 0.015, -10.0), CONCRETE, Vector3.ZERO, false)   # driveway
		for z in [-8.2, -7.1]:
			Build.collider(m, Vector3(0.7, 1.05, 0.7), Vector3(s * 5.2, 0.52, z))
			if Build.model(m, "furniture/trashcan", Vector3(s * 5.2, 0, z), Vector3(0, 1.05, 0)) == null:
				Build.cyl(m, 0.35, 1.05, Vector3(s * 5.2, 0.52, z), Color(0.3, 0.4, 0.35), Vector3.ZERO, false)
		# Treehouse in the +z side yard: a tree through a platform, a ramp up from the gate side
		_treehouse(m, s, mm)
		# Trampoline in the backyard
		var tp: Vector3 = tramps[0 if s < 0 else 1]
		Build.cyl(m, tramp_r, tramp_top, tp + Vector3(0, tramp_top * 0.5, 0), Color(0.15, 0.15, 0.18))
		Build.cyl(m, tramp_r + 0.12, 0.06, tp + Vector3(0, tramp_top + 0.02, 0), TRIM[0 if s < 0 else 1], Vector3.ZERO, false)
		Build.paint(m, "BOING", tp + Vector3(0, tramp_top + 0.06, 0), 46, Color(1, 1, 1, 0.8))
		# Backyard and front yard trees, bushes along the front
		Kit.tree(m, Vector3(s * 21.0, 0, 11.6), "nature/tree_oak", 6.5, 0.7, mm)
		Kit.tree(m, Vector3(s * 21.0, 0, -11.8), "nature/tree_default", 6.0, 0.7, mm)
		for z in [-11.5, 11.0]:
			mm.add("nature/plant_bushLarge", Vector3(s * 6.6, 0, z), Vector3(0, 1.0, 0), 30.0 * z)
		for sp in sprinklers:
			Build.cyl(m, 0.12, 0.1, sp + Vector3(0, 0.05, 0), Color(0.3, 0.3, 0.3), Vector3.ZERO, false)
	mm.flush(m)
	Build.surround(m, Vector3(0, 0, 0), Vector2(26, 19), 41, "nswe")


## One family's house (team t: RED at -x, BLUE at +x). Front door to the street, back door to the
## backyard, a side door to the treehouse yard, stairs inside the -z wall, an upstairs with big front
## windows and a balcony over the front door, a gable roof.
func _house(m, t: int) -> void:
	var s := -1.0 if t == 0 else 1.0
	var c: Color = SIDING[t]
	var x0 := s * HX0
	var x1 := s * HX1
	var xm := s * (HX0 + HX1) * 0.5
	var dep := HX1 - HX0
	var W := Kit.SILL
	var H := Kit.HEAD
	var D := Kit.DOOR
	# Floors
	Build.box(m, Vector3(dep, 0.1, HZ * 2), Vector3(xm, 0.05, 0), FLOOR)
	# upstairs: everything but the stairwell (|x| ST_X0 .. ST_X1 along the -z wall)
	Build.box(m, Vector3(dep, 0.2, HZ * 2 - 1.6), Vector3(xm, UP - 0.1, 0.8), FLOOR)
	Build.box(m, Vector3(ST_X0 - HX0, 0.2, 1.6), Vector3(s * (HX0 + ST_X0) * 0.5, UP - 0.1, -HZ + 0.8), FLOOR)
	Build.box(m, Vector3(HX1 - ST_X1, 0.2, 1.6), Vector3(s * (ST_X1 + HX1) * 0.5, UP - 0.1, -HZ + 0.8), FLOOR)
	# Ground floor walls: front (door + 2 windows), back (door + window), sides (+z: side door + window)
	Kit.wall_z(m, x0, -HZ, HZ, 0.1, WALL_H, c, [[-0.7, 0.7, 0, D], [-4.6, -2.4, W, H], [2.4, 4.6, W, H]])
	Kit.wall_z(m, x1, -HZ, HZ, 0.1, WALL_H, c, [[1.5, 3.0, 0, D], [-4.0, -2.0, W, H]])
	Kit.wall_x(m, HZ, x0, x1, 0.1, WALL_H, c, [[s * 12.8, s * 14.2, 0, D], [s * 9.6, s * 11.6, W, H]])
	Kit.wall_x(m, -HZ, x0, x1, 0.1, WALL_H, c, [])
	# Upstairs walls (a balcony door at the front)
	Kit.wall_z(m, x0, -HZ, HZ, UP, WALL_H, c, [[-0.8, 0.8, 0, D], [-4.4, -1.8, 0.9, H], [1.8, 4.4, 0.9, H]])
	Kit.wall_z(m, x1, -HZ, HZ, UP, WALL_H, c, [[-1.2, 1.2, W, H]])
	Kit.wall_x(m, HZ, x0, x1, UP, WALL_H, c, [[s * 10.0, s * 12.5, W, H]])
	Kit.wall_x(m, -HZ, x0, x1, UP, WALL_H, c, [[s * 11.0, s * 13.0, W, H]])
	# Team trim: a stripe between the floors, door frames
	Build.box(m, Vector3(0.3, 0.25, HZ * 2 + 0.3), Vector3(x0 - s * 0.05, UP - 0.1, 0), TRIM[t], Vector3.ZERO, false)
	Build.box(m, Vector3(0.3, 0.25, HZ * 2 + 0.3), Vector3(x1 + s * 0.05, UP - 0.1, 0), TRIM[t], Vector3.ZERO, false)
	Build.box(m, Vector3(0.32, 0.18, 1.8), Vector3(x0, D + 0.15, 0), WHITE, Vector3.ZERO, false)
	# Stairs and the rail along the stairwell
	Kit.stairs(m, Vector3(s * ST_X0, 0.1, ST_Z), Vector3(s * ST_X1, UP, ST_Z), 1.3, WOOD)
	Build.box(m, Vector3(ST_X1 - 1.0 - ST_X0, 1.0, 0.12), Vector3(s * (ST_X0 + ST_X1 - 1.0) * 0.5, UP + 0.5, -HZ + 1.6), DARK_WOOD)
	# Balcony over the front door
	Build.box(m, Vector3(1.4, 0.2, 4.0), Vector3(s * (HX0 - 0.7), UP - 0.1, 0), WOOD)
	Build.box(m, Vector3(0.1, 1.0, 4.0), Vector3(s * (HX0 - 1.35), UP + 0.5, 0), WHITE)
	for zz in [-1.95, 1.95]:
		Build.box(m, Vector3(1.4, 1.0, 0.1), Vector3(s * (HX0 - 0.7), UP + 0.5, zz), WHITE)
	for zz in [-1.8, 1.8]:
		Build.box(m, Vector3(0.18, UP, 0.18), Vector3(s * (HX0 - 1.3), UP * 0.5, zz), WHITE)
	# Gable roof (ridge along z)
	var top := UP + WALL_H
	var run := dep * 0.5 + 0.5
	var rise := 1.9
	var ang := rad_to_deg(atan2(rise, run))
	var slab := sqrt(run * run + rise * rise)
	for k in [-1.0, 1.0]:
		Build.box(m, Vector3(slab, 0.25, HZ * 2 + 0.8), Vector3(xm + k * run * 0.5, top + rise * 0.5, 0), ROOF[t], Vector3(0, 0, -k * ang))
	for zz in [-HZ, HZ]:   # gable ends
		for i in 4:
			var f := (i + 0.5) / 4.0
			Build.box(m, Vector3(dep * (1.0 - f) + 0.1, rise / 4.0, 0.2), Vector3(xm, top + rise * f - rise / 8.0, zz), c, Vector3.ZERO, false)
	Build.box(m, Vector3(0.6, 1.4, 0.6), Vector3(xm + s * 1.5, top + 1.8, 2.5), Color(0.55, 0.3, 0.25))   # chimney
	# Inside: a kitchen island, a sofa, a bed and a bookcase upstairs (static: cover you can count on)
	Build.box(m, Vector3(0.9, 0.95, 2.4), Vector3(s * 11.5, 0.575, 2.6), Color(0.85, 0.82, 0.75))
	Build.box(m, Vector3(1.0, 0.06, 2.5), Vector3(s * 11.5, 1.07, 2.6), Color(0.3, 0.3, 0.32), Vector3.ZERO, false)
	Build.collider(m, Vector3(0.95, 0.8, 2.1), Vector3(s * 14.6, 0.5, -1.5))
	Build.model(m, "furniture/loungeSofa", Vector3(s * 14.6, 0.1, -1.5), Vector3(2.1, 0, 0.95), -90.0 * s, true)
	Build.model(m, "furniture/televisionModern", Vector3(s * 12.4, 0.1, -1.5), Vector3(0, 1.0, 0), 90.0 * s)
	Build.model(m, "furniture/kitchenFridge", Vector3(s * 15.4, 0.1, 5.2), Vector3(0, 1.9, 0), -90.0 * s)
	Build.collider(m, Vector3(0.8, 1.9, 0.8), Vector3(s * 15.4, 1.05, 5.2))
	Build.collider(m, Vector3(2.0, 0.6, 1.7), Vector3(s * 14.6, UP + 0.3, 3.8))
	Build.model(m, "furniture/bedDouble", Vector3(s * 14.6, UP, 3.8), Vector3(1.7, 0, 2.0), 90.0 * s, true)
	Build.collider(m, Vector3(0.5, 1.8, 1.6), Vector3(s * 11.0, UP + 0.9, 2.0))
	Build.model(m, "furniture/bookcaseOpen", Vector3(s * 11.0, UP, 2.0), Vector3(1.6, 1.8, 0.5), 90.0 * s, true)
	Build.model(m, "furniture/rugRectangle", Vector3(s * 12.0, 0.11, -1.5), Vector3(2.6, 0, 2.0), 0.0, true)
	Build.paint(m, ["THE REDS", "THE BLUES"][t], Vector3(s * (HX0 - 0.15), 2.55, 0), 40, TRIM[t].lightened(0.3), -90.0 * s)
	Build.box(m, Vector3(0.05, 0.4, 1.8), Vector3(s * (HX0 - 0.14), 2.55, 0), WHITE, Vector3.ZERO, false)
	# A path from the front door to the sidewalk
	Build.box(m, Vector3(3.0, 0.03, 1.4), Vector3(s * 6.5, 0.016, 0), CONCRETE, Vector3.ZERO, false)


func _treehouse(m, s: float, mm) -> void:
	var c := Vector3(s * TH.x, 0, TH.z)
	var y := TH.y
	Build.box(m, Vector3(3.2, 0.2, 3.2), c + Vector3(0, y - 0.1, 0), WOOD)
	for dx in [-1.4, 1.4]:
		for dz in [-1.4, 1.4]:
			Build.box(m, Vector3(0.2, y, 0.2), c + Vector3(dx, y * 0.5, dz), DARK_WOOD, Vector3.ZERO, false)
	# walls: low (1.1 m) on the street side and the far side, open at the ramp (the +z / gate side)
	Build.box(m, Vector3(0.15, 1.1, 3.2), c + Vector3(-s * 1.55, y + 0.55, 0), WOOD)                  # street side
	Build.box(m, Vector3(3.2, 1.1, 0.15), c + Vector3(0, y + 0.55, -1.55), WOOD)                       # -z side
	Build.box(m, Vector3(1.6, 1.1, 0.15), c + Vector3(-s * 0.8, y + 0.55, 1.55), WOOD)                # +z, half (ramp at the other half)
	Build.box(m, Vector3(0.15, 1.1, 1.4), c + Vector3(s * 1.55, y + 0.55, -0.85), WOOD)
	# a little roof on posts
	for dx in [-1.5, 1.5]:
		Build.box(m, Vector3(0.12, 1.9, 0.12), c + Vector3(dx, y + 0.95, -1.5), DARK_WOOD, Vector3.ZERO, false)
	Build.box(m, Vector3(3.6, 0.15, 2.2), c + Vector3(0, y + 2.0, -0.6), Color(0.75, 0.3, 0.25), Vector3(-12, 0, 0), false)
	var lb := Build.label(m, "NO GROWNUPS", c + Vector3(-s * 1.64, y + 0.6, 0), 30, Color(1, 0.95, 0.85), false)
	lb.rotation_degrees.y = -90.0 * s
	lb.outline_size = 8
	lb.double_sided = false
	# ramp from the side yard up to the open side
	Kit.stairs(m, Vector3(s * 15.0, 0, 11.6), Vector3(s * (TH.x + 1.6), y, 11.6), 1.2, WOOD)
	# the tree (trunk next to the platform, canopy over it)
	var tr := c + Vector3(-s * 2.3, 0, -1.6)
	Build.collider(m, Vector3(0.6, 4.5, 0.6), tr + Vector3(0, 2.25, 0))
	mm.add("nature/tree_fat", tr, Vector3(0, 7.5, 0), 40.0 * s)
