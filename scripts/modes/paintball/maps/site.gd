extends "res://scripts/modes/paintball/pb_map.gd"
## HALF-BUILT HOUSE (medium): a building site. In the middle, a house that is only framing: stud walls you
## shoot through but can't walk through, door gaps, a half second floor reached by stairs inside and by
## the scaffolding on each end. Round it: stacked lumber and pipes, a cement mixer (north), a big dirt
## pile you can run up (south), port-a-potties, pallets, cones and barrels. Mirrored on x = 0.

const Kit = preload("res://scripts/modes/paintball/maps/pb_kit.gd")

const DIRT := Color(0.6, 0.48, 0.34)
const SLAB := Color(0.72, 0.71, 0.68)
const STUD := Color(0.86, 0.7, 0.48)
const PLY := Color(0.78, 0.62, 0.4)
const WOOD := Color(0.55, 0.38, 0.22)
const DARK_WOOD := Color(0.32, 0.2, 0.12)
const STEEL := Color(0.55, 0.58, 0.62)
const ORANGE := Color(1.0, 0.55, 0.12)
const YELLOW := Color(0.98, 0.8, 0.15)

const HX := 7.0      # house half length (x)
const HZ := 6.0      # house half depth (z)
const UP := 3.0      # second floor (z < -0.5 only)
const DECK_Z := -0.5
const SC_X := Vector2(7.1, 9.0)   # scaffold |x| range
const PILE := Vector3(0, 0, -12.6)
const MIXER := Vector3(0, 0, 12.5)
const LUMBER := [[Vector3(13.0, 0, -8.0), Vector3(4.2, 1.1, 1.3)], [Vector3(4.6, 0, 10.0), Vector3(1.3, 1.1, 3.6)], [Vector3(14.5, 0, 4.5), Vector3(1.3, 1.5, 3.4)]]
const PIPES := [Vector3(11.5, 0, -12.5), Vector3(15.0, 0, -1.5)]


func _init() -> void:
	id = "site"
	name = "HALF-BUILT HOUSE"
	blurb = "Shoot through the framing, take the scaffolding, hold the dirt pile."
	size = "medium"
	round_time = 95.0
	max_team = 6
	half = Vector2(22, 18)
	bases = [Vector3(-19.5, 0, 0), Vector3(19.5, 0, 0)]
	base_r = 3.4
	for t in 2:
		var s := -1.0 if t == 0 else 1.0
		buckets.append(Vector3(s * 20.8, 0, -3.4))
	deck_z = 20.5
	deck_x = 12.0
	deck_y = 3.2
	jugs = [Vector3(0, 0, 4.0), Vector3(-11.5, 0, 9.0), Vector3(11.5, 0, 9.0)]
	weapons = [[Vector3(0, UP, -4.0), "slugger"], [Vector3(0, 0, 14.0), "splatter"], [Vector3(0, 1.95, PILE.z), "splatter"]]
	crate_box = Rect2(-12, -8, 24, 16)
	dog_start = Vector3(0, 0.6, 8.0)
	cam_shot = "0,32,36,0,0,-1"
	for s in [-1.0, 1.0]:
		for l in LUMBER:
			add_cover(Vector3(s * l[0].x, 0, l[0].z), l[1])
		for pp in PIPES:
			add_cover(Vector3(s * pp.x, 0, pp.z), Vector3(3.0, 2.0, 2.4))
		add_cover(Vector3(s * 12.5, 0, 12.8), Vector3(2.6, 2.3, 1.3))          # port-a-potties
		add_cover(Vector3(s * 3.5, 0, -6.0 - 2.2), Vector3(1.2, 1.0, 1.2))     # pallets by the back wall
		for z in [-3.5, 3.0]:
			cover.append([Vector3(s * (HX - 0.8), 0, z), Vector3(s * HX, 0, z)])          # inside the end walls
			cover.append([Vector3(s * (HX + 0.8), 0, z), Vector3(s * HX, 0, z)])          # outside them
		cover.append([Vector3(s * 3.0, UP, -1.4), Vector3(s * 3.0, UP, DECK_Z + 0.2)])   # up top, behind the deck edge
		cover.append([Vector3(s * 8.4, UP, -1.0), Vector3(s * 9.4, UP, -1.0)])          # scaffold rail
		cover.append([Vector3(s * 2.0, 0, 9.4), Vector3(0, 0, MIXER.z)])                  # mixer
		cover.append([Vector3(s * 2.2, 0, -7.6), Vector3(s * 2.2, 0, PILE.z)])            # dirt pile, house side
	add_cover(MIXER, Vector3(2.2, 1.8, 1.6))
	# Waypoints: door gaps (both sides), the inner stairs, the scaffold ramps and decks, round the outside
	var pts := [
		Vector3(5.0, 0, 7.2), Vector3(5.0, 0, 5.0), Vector3(1.8, 0, 7.2), Vector3(1.8, 0, 5.0),   # front door gaps
		Vector3(2.0, 0, -7.2), Vector3(2.0, 0, -5.0),                                           # back door gap
		Vector3(HX + 1.0, 0, 1.8), Vector3(HX - 1.0, 0, 1.8),                                   # end door gap
		Vector3(3.0, 0, 5.6), Vector3(4.6, 0, 3.0),                                             # inner stairs bottom (+z), inside
		Vector3(3.0, UP, DECK_Z - 0.9), Vector3(4.5, UP, -3.5), Vector3(0.0, UP, -3.0),           # stairs top, deck
		Vector3(6.2, UP, -3.2), Vector3(8.05, UP, -3.2), Vector3(8.05, UP, 4.6),                    # deck -> scaffold
		Vector3(8.05, 0, 13.4), Vector3(10.6, 0, 13.4),                                            # scaffold ramp bottom
		Vector3(11.0, 0, 0.0), Vector3(11.0, 0, -5.0), Vector3(11.0, 0, 8.0), Vector3(16.0, 0, 9.0),
		Vector3(16.5, 0, -6.0), Vector3(8.5, 0, -10.0), Vector3(6.0, 0, 14.5), Vector3(16.0, 0, -10.0),
		Vector3(19.0, 0, 13.5), Vector3(5.5, 0, -16.5), Vector3(6.0, 0, -8.0),
	]
	for p in pts:
		nav.append(p)
		nav.append(Vector3(-p.x, p.y, p.z))
	nav.append(Vector3(0, 0, -6.8))
	nav.append(Vector3(0, 1.95, PILE.z))
	nav.append(Vector3(0, 0, 9.0))
	nav.append(Vector3(0, 0, 15.5))
	nav.append(Vector3(0, 0, 0.0))


func spawn_point(t: int, k: int) -> Vector3:
	var s := -1.0 if t == 0 else 1.0
	k = k % 9
	return Vector3(s * (19.0 + (k / 3) * 1.1), 1.3, (k % 3 - 1) * 2.0 + randf_range(-0.2, 0.2))


func build(m) -> void:
	m.wall_in(Vector3(-25, -3, -24), Vector3(25, 0, 24))
	ground = Build.box(m, Vector3(52, 1, 50), Vector3(0, -0.5, 0), DIRT) as StaticBody3D
	ground.physics_material_override = PhysicsMaterial.new()
	var mm := Kit.Batch.new()
	# tyre tracks and gravel patches (visual)
	for z in [-3.0, 3.0]:
		Build.box(m, Vector3(44, 0.01, 0.5), Vector3(0, 0.006, z + 10.5 * signf(z)), DIRT.darkened(0.15), Vector3.ZERO, false)
	_house(m)
	for s in [-1.0, 1.0]:
		_scaffold(m, s)
		# chain-link site fence behind the bases and along the sides
		_chain(m, true, s * 18.2, -22.5, 22.5)
		_chain(m, false, s * 22.4, -18.2, 18.2)
		Kit.deck(m, s, deck_z, 16.0, 2.2, STEEL.darkened(0.2), STEEL, "")
		# lumber stacks: a box collider, planks drawn on top of each other
		for l in LUMBER:
			var c := Vector3(s * l[0].x, 0, l[0].z)
			var sz: Vector3 = l[1]
			Build.collider(m, sz, c + Vector3(0, sz.y * 0.5, 0))
			var along_x := sz.x > sz.z
			var rows := int(sz.y / 0.18)
			for r in rows:
				for k in int((sz.z if along_x else sz.x) / 0.32):
					var off := -((sz.z if along_x else sz.x) * 0.5) + 0.16 + k * 0.32
					var pp := c + Vector3(0 if along_x else off, 0.09 + r * 0.18, off if along_x else 0)
					Build.box(m, Vector3(sz.x, 0.16, 0.3) if along_x else Vector3(0.3, 0.16, sz.z), pp, PLY.lightened(0.05 * (r % 2)), Vector3.ZERO, false)
			Build.box(m, Vector3(sz.x + 0.05, 0.08, 0.08) if along_x else Vector3(0.08, 0.08, sz.z + 0.05), c + Vector3(0, sz.y * 0.55, 0), ORANGE, Vector3.ZERO, false)
		# concrete pipes: two on the ground, one on top
		for pp in PIPES:
			var c := Vector3(s * pp.x, 0, pp.z)
			for k in [[-0.6, 0.6], [0.6, 0.6], [0.0, 1.6]]:
				Build.cyl(m, 0.62, 3.0, c + Vector3(0, k[1], k[0]), SLAB, Vector3(0, 0, 90))
				Build.cyl(m, 0.45, 3.05, c + Vector3(0, k[1], k[0]), Color(0.3, 0.3, 0.3), Vector3(0, 0, 90), false)
		# port-a-potties (2 a side, doors toward the middle)
		for k in [-0.65, 0.65]:
			var pc := Vector3(s * (12.5 + k * 2.0), 0, 12.8)
			Build.box(m, Vector3(1.25, 2.3, 1.25), pc + Vector3(0, 1.15, 0), Color(0.25, 0.55, 0.85) if k < 0 else Color(0.3, 0.7, 0.35))
			Build.box(m, Vector3(1.35, 0.12, 1.35), pc + Vector3(0, 2.36, 0), Color(0.9, 0.9, 0.9))
			Build.box(m, Vector3(0.8, 1.9, 0.04), pc + Vector3(0, 1.05, -0.64), Color(0.9, 0.9, 0.9), Vector3.ZERO, false)
			Build.box(m, Vector3(0.3, 0.12, 0.05), pc + Vector3(0.2, 1.4, -0.67), Color(0.2, 0.75, 0.3), Vector3.ZERO, false)
		# pallets, cones, barrels, a wheelbarrow-ish cart, tyres
		var pal := Vector3(s * 3.5, 0, -8.2)
		Build.box(m, Vector3(1.2, 1.0, 1.2), pal + Vector3(0, 0.5, 0), Color(0.75, 0.62, 0.42))
		Build.box(m, Vector3(1.0, 0.5, 1.0), pal + Vector3(0, 1.25, 0), Color(0.85, 0.85, 0.8))   # cement bags
		for cp in [Vector3(9.5, 0, 6.5), Vector3(10.2, 0, 7.4), Vector3(18.0, 0, -9.0), Vector3(6.5, 0, -14.5)]:
			Kit.solid(m, "car/cone", Vector3(s * cp.x, 0, cp.z), Vector3(0, 0.7, 0), 0.0, false, mm)
		for bp in [Vector3(17.5, 0, 6.5), Vector3(18.3, 0, 7.2)]:
			Kit.solid(m, "survival/barrel", Vector3(s * bp.x, 0, bp.z), Vector3(0, 1.0, 0), 0.0, false, mm, {}, [Vector3(0.7, 1.0, 0.7), Vector3(s * bp.x, 0.5, bp.z)])
		for tp in [Vector3(20.5, 0, 10.5), Vector3(20.5, 0.55, 10.5)]:
			Kit.solid(m, "car/debris-tire", Vector3(s * tp.x, tp.y, tp.z), Vector3(0, 0, 1.0), 0.0, false, mm, {}, [Vector3(1.0, 0.55, 1.0), Vector3(s * tp.x, tp.y + 0.275, tp.z)])
		# a dumpster behind each base corner
		var dp := Vector3(s * 19.5, 0, -12.5)
		Build.box(m, Vector3(3.2, 1.6, 1.8), dp + Vector3(0, 0.8, 0), Color(0.25, 0.45, 0.3))
		Build.box(m, Vector3(3.3, 0.1, 1.9), dp + Vector3(0, 1.65, 0), Color(0.15, 0.3, 0.2), Vector3(-6, 0, 0))
	for t in 2:
		Kit.base(m, self, t, Vector2(3.6, 7.0))
	# Dirt pile (south): run up it for a look over the site
	Kit.mound(m, PILE, [[5.2, 0.0], [3.6, 0.75], [2.2, 1.4], [1.0, 1.85], [0.0, 1.95]], DIRT.darkened(0.08))
	Kit.solid(m, "nature/rock_largeA", PILE + Vector3(3.6, 0.4, 1.5), Vector3(0.9, 0, 0), 30.0, false, mm)
	Kit.solid(m, "nature/rock_largeA", PILE + Vector3(-3.6, 0.4, 1.5), Vector3(0.9, 0, 0), -30.0, false, mm)
	# Cement mixer (north)
	_mixer(m)
	# The site sign over the street side
	Build.board(m, "COMING SOON:\nA HOUSE", Vector3(0, 0, 18.0), 180.0, 34)
	mm.flush(m)
	Build.surround(m, Vector3(0, 0, 0), Vector2(26, 24), 53, "nswe")


## The house: a slab, framed walls (door gaps front, back and at both ends), a plywood deck over the
## back half at y = 3 with stairs up from inside, joists over the front half, a few roof trusses.
func _house(m) -> void:
	Build.box(m, Vector3(HX * 2 + 0.6, 0.06, HZ * 2 + 0.6), Vector3(0, 0.03, 0), SLAB)
	var h := UP - 0.12
	# ground floor walls
	Kit.frame_wall(m, true, HZ, -HX, HX, 0.06, h, STUD, [[1.0, 2.6], [-2.6, -1.0], [4.3, 5.7], [-5.7, -4.3]])
	Kit.frame_wall(m, true, -HZ, -HX, HX, 0.06, h, STUD, [[1.2, 2.8], [-2.8, -1.2]])
	for s in [-1.0, 1.0]:
		Kit.frame_wall(m, false, s * HX, -HZ, HZ, 0.06, h, STUD, [[1.0, 2.6]])
	Kit.frame_wall(m, false, 0.0, -HZ, -1.6, 0.06, h, STUD, [[-3.6, -2.4]])   # an inner wall, back half
	# second floor: plywood deck over the back half, joists over the front half
	Build.box(m, Vector3(HX * 2 + 0.3, 0.16, HZ + DECK_Z + 0.15), Vector3(0, UP - 0.08, (-HZ + DECK_Z) * 0.5), PLY)
	for i in 12:
		var x := -HX + 0.6 + i * (HX * 2 - 1.2) / 11.0
		Build.box(m, Vector3(0.1, 0.22, HZ - DECK_Z), Vector3(x, UP - 0.11, (HZ + DECK_Z) * 0.5), STUD.darkened(0.08))
	Build.box(m, Vector3(HX * 2, 0.22, 0.2), Vector3(0, UP - 0.11, HZ), STUD.darkened(0.08))   # rim joist (a ledge, nothing to stand on; it was invisible)
	# second floor walls: the back and the ends (with a gap to the scaffold), a low rail along the deck edge
	Kit.frame_wall(m, true, -HZ, -HX, HX, UP, 2.4, STUD, [[-1.0, 1.0]])
	for s in [-1.0, 1.0]:
		Kit.frame_wall(m, false, s * HX, -HZ, DECK_Z, UP, 2.4, STUD, [[-4.2, -2.2]])
		Build.box(m, Vector3(HX - 3.8, 0.1, 0.1), Vector3(s * (HX + 3.8) * 0.5 + s * 0.0, UP + 1.0, DECK_Z), YELLOW)
		Build.box(m, Vector3(0.1, 1.0, 0.1), Vector3(s * 3.8, UP + 0.5, DECK_Z), YELLOW, Vector3.ZERO, false)
		Build.box(m, Vector3(0.1, 1.0, 0.1), Vector3(s * (HX - 0.1), UP + 0.5, DECK_Z), YELLOW, Vector3.ZERO, false)
		# stairs inside: up from the front half (+z) to the deck edge
		Kit.stairs(m, Vector3(s * 3.0, 0.06, 5.0), Vector3(s * 3.0, UP, DECK_Z + 0.1), 1.3, PLY.darkened(0.1))
	# roof trusses (visual) and a little flag on the top
	for i in 5:
		var x := -HX + 1.0 + i * (HX * 2 - 2.0) / 4.0
		for k in [-1.0, 1.0]:
			Build.box(m, Vector3(0.12, 0.16, HZ + 0.7), Vector3(x, UP + 2.4 + 1.0, k * HZ * 0.5), STUD, Vector3(k * -18.0, 0, 0), false)
	Build.cyl(m, 0.05, 1.6, Vector3(0, UP + 4.4, 0), DARK_WOOD, Vector3.ZERO, false)
	Build.box(m, Vector3(0.7, 0.45, 0.04), Vector3(0.38, UP + 4.95, 0), Color(0.2, 0.7, 0.3), Vector3.ZERO, false)


## Scaffolding on each end of the house: a plank walkway at deck height along the end wall, a guard rail
## on the outside, a ramp up from the +z end, poles and cross braces (visual).
func _scaffold(m, s: float) -> void:
	var xc := s * (SC_X.x + SC_X.y) * 0.5
	var w := SC_X.y - SC_X.x
	Build.box(m, Vector3(w, 0.14, HZ * 2 + 0.6), Vector3(xc, UP - 0.07, 0), PLY.darkened(0.15))
	# guard rails: the rails and poles stop paint, a players-only wall keeps people on the planks (it used
	# to be a solid invisible 1.1 m wall: paint stopped between the rails)
	Build.box(m, Vector3(0.08, 0.08, HZ * 2 + 0.6), Vector3(s * SC_X.y, UP + 1.05, 0), YELLOW)
	Build.barrier(m, Vector3(0.12, 1.1, HZ * 2 + 0.6), Vector3(s * SC_X.y, UP + 0.55, 0))
	Build.box(m, Vector3(0.08, 0.08, HZ * 2 + 0.6), Vector3(s * SC_X.y, UP + 0.5, 0), YELLOW)
	Build.barrier(m, Vector3(w, 1.1, 0.12), Vector3(xc, UP + 0.55, -HZ - 0.3))
	Build.box(m, Vector3(w, 0.08, 0.08), Vector3(xc, UP + 1.05, -HZ - 0.3), YELLOW)
	Build.box(m, Vector3(w, 0.08, 0.08), Vector3(xc, UP + 0.5, -HZ - 0.3), YELLOW)
	for z in [-HZ - 0.3, -2.0, 2.0, HZ + 0.3]:
		for x in [SC_X.x + 0.05, SC_X.y]:
			Build.cyl(m, 0.05, UP + 1.1, Vector3(s * x, (UP + 1.1) * 0.5, z), STEEL)
	for k in 3:
		var z0 := -HZ - 0.3 + k * (HZ * 2 + 0.6) / 3.0
		var ln := (HZ * 2 + 0.6) / 3.0
		Build.box(m, Vector3(0.05, 0.05, sqrt(ln * ln + UP * UP)), Vector3(s * SC_X.y, UP * 0.5, z0 + ln * 0.5), STEEL, Vector3(rad_to_deg(atan2(UP, ln)) * (1 if k % 2 == 0 else -1), 0, 0), false)
	# ramp up from the +z end (rises toward -z)
	Kit.stairs(m, Vector3(xc, 0, 12.6), Vector3(xc, UP, HZ + 0.3), w - 0.1, PLY.darkened(0.15))
	var ang := rad_to_deg(atan2(UP, 12.6 - HZ - 0.3))
	var ln2 := sqrt(pow(12.6 - HZ - 0.3, 2) + UP * UP)
	Build.box(m, Vector3(0.06, 0.06, ln2), Vector3(s * SC_X.y, UP * 0.5 + 0.9, (12.6 + HZ + 0.3) * 0.5), YELLOW, Vector3(-ang, 0, 0), false)


func _mixer(m) -> void:
	var c := MIXER
	# (its parts are what stops paint: it used to be one invisible 2.2 x 1.8 x 1.6 box)
	Build.box(m, Vector3(2.2, 0.25, 1.2), c + Vector3(0, 0.55, 0), Color(0.3, 0.3, 0.32))
	for x in [-0.8, 0.8]:
		Build.cyl(m, 0.35, 0.2, c + Vector3(x, 0.35, 0.7), Color(0.12, 0.12, 0.12), Vector3(90, 0, 0))
		Build.cyl(m, 0.35, 0.2, c + Vector3(x, 0.35, -0.7), Color(0.12, 0.12, 0.12), Vector3(90, 0, 0))
	Build.cyl(m, 0.7, 1.4, c + Vector3(0.2, 1.3, 0), ORANGE, Vector3(0, 0, 60))
	Build.cyl(m, 0.45, 0.4, c + Vector3(-0.55, 1.75, 0), ORANGE.darkened(0.2), Vector3(0, 0, 60))
	Build.box(m, Vector3(1.4, 0.08, 0.08), c + Vector3(1.6, 0.6, 0), Color(0.3, 0.3, 0.32))
	# a splash of wet cement
	Build.cyl(m, 1.1, 0.02, c + Vector3(-1.4, 0.012, 1.0), Color(0.6, 0.6, 0.58), Vector3.ZERO, false)


## A chain-link fence (visual posts + a see-through panel); the hard walls are wall_in.
func _chain(m, along_x: bool, at: float, lo: float, hi: float) -> void:
	var ln := hi - lo
	var mid := (lo + hi) * 0.5
	Build.box(m, Vector3(ln, 1.9, 0.04) if along_x else Vector3(0.04, 1.9, ln), Vector3(mid, 1.0, at) if along_x else Vector3(at, 1.0, mid), Color(0.7, 0.72, 0.75, 0.35))
	var n := int(ln / 3.0)
	for i in n + 1:
		var t := lo + ln * float(i) / n
		Build.cyl(m, 0.05, 2.0, Vector3(t, 1.0, at) if along_x else Vector3(at, 1.0, t), STEEL, Vector3.ZERO, false)
	Build.cyl(m, 0.03, ln, Vector3(mid, 1.95, at) if along_x else Vector3(at, 1.95, mid), STEEL, Vector3(0, 0, 90) if along_x else Vector3(90, 0, 0), false)
