extends RefCounted
## The lobby yard's layout: where every toy area sits, and the static scenery for them
## (built on every peer from Lobby.build_static). Behaviour lives in toys.gd, courts.gd and throws.gd.
##
##   north (house)                 z = -20
##   THROW GAMES (NW)   HALL OF FAME   HOUSE   BASKETBALL (NE)
##   KART TRACK (W)     mirror  SPAWN  TOY RACK      BOWLING (E, runs north-south)
##   GARAGE (SW)        tubs                trampoline
##   south (street)                z = 28

const Build = preload("res://scripts/build.gd")

const X0 := -32.0
const X1 := 32.0
const Z0 := -20.0
const Z1 := 28.0
const CENTER := Vector3((X0 + X1) * 0.5, 0, (Z0 + Z1) * 0.5)
const SIZE := Vector3(X1 - X0, 0, Z1 - Z0)

# Toy rack: a workbench facing the spawn (+Z), balloons tied to a post at its east end.
const RACK := Vector3(8, 0, -4)
const BENCH_H := 0.85
const BALLOON_POST := Vector3(12.8, 0, -3.8)
const TRAMP := Vector3(10, 0, 9)
const TRAMP_R := 1.5
const TRAMP_TOP := 0.6

# Garage: open to the north, along the south fence. Seven bays.
const GARAGE := Vector3(-23, 0, 24.6)
const GARAGE_W := 15.0
const GARAGE_D := 6.0
const BAY_X := [-29.0, -27.0, -25.0, -23.0, -21.0, -19.0, -17.0]
const TRACK := Vector3(-23, 0, 8)       # dirt oval with a tyre island in the middle
const TRACK_SIZE := Vector2(16, 19)
const ISLAND := Vector3(9, 0.7, 4)      # x, height, z size... (size of the tyre island)

# Basketball half-court (NE), hoop on the north side facing south.
const COURT := Vector3(23, 0, -13)
const COURT_SIZE := Vector2(13, 12.5)
const HOOP := Vector3(23, 2.9, -18.4)   # rim centre
const RIM_R := 0.5   # a bit bigger than real: party hoops
const BACKBOARD_Z := -18.95

# Bowling lane (E), bowled from the south end toward the pins in the north.
const LANE_X := 28.0
const LANE_W := 2.0
const FOUL_Z := 20.0
const LANE_END_Z := 6.2                 # pit starts here
const BACKSTOP_Z := 5.0
const PIN_Z := 8.2                      # head pin
const PIN_GAP := 0.46
const BALL_HOME := Vector3(30.2, 0.62, 21.5)

# Throw games (NW): cornhole and tin cans on a plank, thrown at from one line (beanbags).
const THROW_LINE_Z := -6.0
const HOLE_BOARD := Vector3(-27.0, 0, -13.0)   # cornhole board centre (top at BOARD_H)
const BOARD_SIZE := Vector2(1.3, 2.2)          # x, z
const BOARD_H := 0.3
const HOLE := Vector3(-27.0, 0, -13.6)         # hole centre (far half of the board)
const HOLE_W := 0.42
const CAN_PLANK := Vector3(-20.0, 1.0, -13.0)  # top of the plank the cans stand on
const CAN_N := 5

const SIGN := Color(0.95, 0.91, 0.8)
const WOOD := Color(0.55, 0.38, 0.22)
const DARK := Color(0.32, 0.2, 0.12)
const DIRT := Color(0.55, 0.42, 0.28)
const ASPHALT := Color(0.26, 0.3, 0.36)   # court blue-grey (exact road asphalt would paint road lines)
const LANE_WOOD := Color(0.82, 0.62, 0.36)


static func build(m: Node3D) -> void:
	_rack(m)
	_garage(m)
	_court(m)
	_lane(m)
	_throws(m)
	# Signpost at the spawn: which way to everything (no key names: the HUD prompts do that).
	Build.board(m, "TOY RACK  >\nHOOPS + BOWLING  >\n<  GARAGE + KARTS\n<  CORNHOLE + CANS", Vector3(2.6, 0, 1.2), 0.0, 26)


static func _rack(m: Node3D) -> void:
	var r := RACK
	Build.box(m, Vector3(7.2, 0.1, 1.1), r + Vector3(0, BENCH_H, 0), WOOD)
	for lx in [-3.4, 3.4]:
		for lz in [-0.45, 0.45]:
			Build.box(m, Vector3(0.12, BENCH_H, 0.12), r + Vector3(lx, BENCH_H * 0.5, lz), DARK, Vector3.ZERO, false)
	# Pegboard behind the bench
	Build.box(m, Vector3(7.2, 1.7, 0.08), r + Vector3(0, BENCH_H + 1.0, -0.62), Color(0.78, 0.62, 0.42))
	Build.board(m, "TOY RACK", r + Vector3(0, BENCH_H + 1.95, -0.6), 0.0, 40, Build.SIGN_INK, Build.SIGN_FACE, 0.0)
	Build.hint(m, "grab a toy, it comes back by itself", r + Vector3(0, 1.6, 0.6), 24, Color(1, 1, 0.9), 11.0)
	# Balloon post (they hover tied to it)
	Build.cyl(m, 0.07, 1.5, BALLOON_POST + Vector3(0, 0.75, 0), Color(0.9, 0.9, 0.9))
	Build.hint(m, "balloons: grab one or three, float up", BALLOON_POST + Vector3(0, 2.9, 0.4), 24, Color(1, 0.9, 1), 11.0)
	# Trampoline: a frame and a dark mat on a solid drum
	var t := TRAMP
	Build.cyl(m, TRAMP_R, TRAMP_TOP, t + Vector3(0, TRAMP_TOP * 0.5, 0), Color(0.2, 0.45, 0.85))
	Build.cyl(m, TRAMP_R - 0.15, 0.04, t + Vector3(0, TRAMP_TOP + 0.01, 0), Color(0.1, 0.1, 0.12), Vector3.ZERO, false)


static func _garage(m: Node3D) -> void:
	var g := GARAGE
	var hw := GARAGE_W * 0.5
	var hd := GARAGE_D * 0.5
	Build.box(m, Vector3(GARAGE_W, 0.04, GARAGE_D), g + Vector3(0, 0.02, 0), Color(0.6, 0.6, 0.6), Vector3.ZERO, false)
	Build.box(m, Vector3(GARAGE_W + 0.4, 3.0, 0.25), g + Vector3(0, 1.5, hd + 0.1), Color(0.8, 0.3, 0.25))
	for s in [-1, 1]:
		Build.box(m, Vector3(0.25, 3.0, GARAGE_D), g + Vector3(s * (hw + 0.1), 1.5, 0), Color(0.8, 0.3, 0.25))
	# Roof is visual only, so balloon people can float out of the garage
	Build.box(m, Vector3(GARAGE_W + 0.8, 0.2, GARAGE_D + 0.6), g + Vector3(0, 3.1, 0.2), Color(0.35, 0.35, 0.38), Vector3.ZERO, false)
	Build.board(m, "GARAGE", g + Vector3(0, 3.2, -hd - 0.1), 0.0, 48, Build.SIGN_INK, Build.SIGN_FACE, 0.0)
	Build.hint(m, "hop in a kart. Wrecks drive themselves home", g + Vector3(0, 2.2, -hd - 0.4), 24, Color(1, 1, 0.9), 12.0)
	for i in BAY_X.size() - 1:   # painted bay lines
		Build.box(m, Vector3(0.08, 0.01, GARAGE_D - 0.6), Vector3((BAY_X[i] + BAY_X[i + 1]) * 0.5, 0.045, g.z), Color(0.95, 0.85, 0.3), Vector3.ZERO, false)
	# Dirt oval in front of the garage, a tyre island in the middle to drive round
	var tr := TRACK
	Build.box(m, Vector3(TRACK_SIZE.x, 0.03, TRACK_SIZE.y), tr + Vector3(0, 0.015, 0), DIRT, Vector3.ZERO, false)
	Build.box(m, Vector3(ISLAND.x, 0.04, ISLAND.z), tr + Vector3(0, 0.03, 0), Color(0.36, 0.62, 0.28), Vector3.ZERO, false)
	Build.collider(m, Vector3(ISLAND.x, ISLAND.y, ISLAND.z), tr + Vector3(0, ISLAND.y * 0.5, 0))
	var n := 0
	for ix in range(-4, 5):
		for side in [-1.0, 1.0]:
			n += 1
			if Build.model(m, "car/debris-tire", tr + Vector3(ix * 1.0, 0, side * (ISLAND.z * 0.5 - 0.3)), Vector3(0, 0.7, 0), n * 37.0) == null:
				Build.cyl(m, 0.35, 0.7, tr + Vector3(ix * 1.0, 0.35, side * (ISLAND.z * 0.5 - 0.3)), Color(0.1, 0.1, 0.1), Vector3.ZERO, false)
	for c in [Vector3(-3.5, 0, -6.5), Vector3(3.5, 0, -6.5), Vector3(-3.5, 0, 6.5), Vector3(3.5, 0, 6.5)]:
		Build.model(m, "car/cone", tr + c, Vector3(0, 0.7, 0))
	Build.paint(m, "KART TRACK", tr + Vector3(0, 0.04, -8.0), 90, Color(0.95, 0.92, 0.8))


static func _court(m: Node3D) -> void:
	var c := COURT
	Build.box(m, Vector3(COURT_SIZE.x, 0.04, COURT_SIZE.y), c + Vector3(0, 0.02, 0), ASPHALT, Vector3.ZERO, false)
	var w := Color(0.95, 0.95, 0.92)
	# The key and the free-throw line
	var kz0 := BACKBOARD_Z + 0.4
	var kz1 := kz0 + 5.0
	for sx in [-1.0, 1.0]:
		Build.box(m, Vector3(0.08, 0.01, kz1 - kz0), Vector3(HOOP.x + sx * 1.8, 0.045, (kz0 + kz1) * 0.5), w, Vector3.ZERO, false)
	Build.box(m, Vector3(3.6, 0.01, 0.08), Vector3(HOOP.x, 0.045, kz1), w, Vector3.ZERO, false)
	Build.box(m, Vector3(COURT_SIZE.x, 0.01, 0.08), Vector3(c.x, 0.045, c.z + COURT_SIZE.y * 0.5 - 0.1), w, Vector3.ZERO, false)
	# Pole, backboard (solid), rim (a ring of small solid blocks), net (visual)
	Build.box(m, Vector3(0.2, HOOP.y + 0.9, 0.2), Vector3(HOOP.x, (HOOP.y + 0.9) * 0.5, BACKBOARD_Z - 0.5), Color(0.3, 0.3, 0.33))
	Build.box(m, Vector3(0.2, 0.15, 0.5), Vector3(HOOP.x, HOOP.y + 0.6, BACKBOARD_Z - 0.25), Color(0.3, 0.3, 0.33), Vector3.ZERO, false)
	Build.box(m, Vector3(1.8, 1.1, 0.08), Vector3(HOOP.x, HOOP.y + 0.45, BACKBOARD_Z), Color(0.97, 0.97, 0.97))
	Build.box(m, Vector3(0.6, 0.45, 0.02), Vector3(HOOP.x, HOOP.y + 0.3, BACKBOARD_Z + 0.05), Color(0.9, 0.3, 0.2), Vector3.ZERO, false)
	for i in 10:
		var a := TAU * i / 10.0
		var p := HOOP + Vector3(cos(a), 0, sin(a)) * RIM_R
		Build.collider(m, Vector3(0.28, 0.05, 0.05), p, rad_to_deg(-a) + 90.0)
	Build.box(m, Vector3(0.1, 0.05, 0.5), Vector3(HOOP.x, HOOP.y, (BACKBOARD_Z + HOOP.z - RIM_R) * 0.5), Color(0.95, 0.45, 0.1), Vector3.ZERO, false)
	# Throws aimed near the rim go for it, dropping in from above (scripts/aim.gd).
	preload("res://scripts/aim.gd").add_target(m, HOOP + Vector3(0, 0.2, 0), 0.8, true)
	if not Net.dedicated:
		var rim := MeshInstance3D.new()
		var tm := TorusMesh.new()
		tm.inner_radius = RIM_R - 0.025
		tm.outer_radius = RIM_R + 0.025
		rim.mesh = tm
		rim.material_override = Build.mat(Color(0.95, 0.45, 0.1))
		rim.position = HOOP
		m.add_child(rim)
		var net := MeshInstance3D.new()
		var cm := CylinderMesh.new()
		cm.top_radius = RIM_R
		cm.bottom_radius = RIM_R * 0.65
		cm.height = 0.45
		cm.cap_top = false
		cm.cap_bottom = false
		net.mesh = cm
		var nm := StandardMaterial3D.new()
		nm.albedo_color = Color(1, 1, 1, 0.55)
		nm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		nm.cull_mode = BaseMaterial3D.CULL_DISABLED
		net.material_override = nm
		net.position = HOOP + Vector3(0, -0.24, 0)
		m.add_child(net)
	Build.board(m, "HOOPS", Vector3(c.x - COURT_SIZE.x * 0.5 + 0.6, 0, c.z + 4.5), -50.0, 40)


static func _lane(m: Node3D) -> void:
	var x := LANE_X
	var z0 := BACKSTOP_Z
	var z1 := FOUL_Z + 3.5
	var ln := FOUL_Z + 1.0 - LANE_END_Z
	# Lane: slick wood with bumpers both sides (kids' bowling: no gutter balls)
	var lane := Build.box(m, Vector3(LANE_W, 0.06, ln), Vector3(x, 0.03, LANE_END_Z + ln * 0.5), LANE_WOOD)
	if lane is StaticBody3D:
		var pm := PhysicsMaterial.new()
		pm.friction = 0.15
		(lane as StaticBody3D).physics_material_override = pm
	for s in [-1.0, 1.0]:
		Build.box(m, Vector3(0.16, 0.32, z1 - z0 - 3.0), Vector3(x + s * (LANE_W * 0.5 + 0.08), 0.16, z0 + (z1 - z0 - 3.0) * 0.5), Color(0.25, 0.4, 0.85))
	Build.box(m, Vector3(LANE_W + 0.4, 1.2, 0.25), Vector3(x, 0.6, z0), DARK)
	Build.box(m, Vector3(LANE_W, 0.02, LANE_END_Z - z0), Vector3(x, 0.01, (z0 + LANE_END_Z) * 0.5), Color(0.15, 0.15, 0.15), Vector3.ZERO, false)
	Build.box(m, Vector3(LANE_W, 0.01, 0.08), Vector3(x, 0.07, FOUL_Z), Color(0.9, 0.2, 0.2), Vector3.ZERO, false)
	for i in 3:   # aiming arrows
		Build.box(m, Vector3(0.12, 0.01, 0.4), Vector3(x - 0.5 + i * 0.5, 0.065, FOUL_Z - 3.0), Color(0.4, 0.25, 0.12), Vector3.ZERO, false)
	# Ball return: a little stand next to the approach
	Build.box(m, Vector3(0.7, 0.4, 0.7), BALL_HOME - Vector3(0, 0.42, 0), Color(0.3, 0.3, 0.33))
	Build.board(m, "BOWLING", Vector3(x - 2.2, 0, FOUL_Z + 1.5), -90.0, 40)


static func _throws(m: Node3D) -> void:
	Build.box(m, Vector3(15.0, 0.03, 15.5), Vector3(-24.0, 0.015, -11.75), Color(0.42, 0.66, 0.32), Vector3.ZERO, false)
	Build.box(m, Vector3(12.0, 0.01, 0.1), Vector3(-23.5, 0.035, THROW_LINE_Z), Color(0.95, 0.95, 0.9), Vector3.ZERO, false)
	Build.paint(m, "THROW LINE", Vector3(-23.5, 0.03, THROW_LINE_Z + 0.6), 40, Color(1, 1, 0.9))
	# Cornhole: a raised board with a square hole (four solid pieces round the hole)
	var c := HOLE_BOARD
	var hx0 := HOLE.x - HOLE_W * 0.5
	var hx1 := HOLE.x + HOLE_W * 0.5
	var hz0 := HOLE.z - HOLE_W * 0.5
	var hz1 := HOLE.z + HOLE_W * 0.5
	var x0 := c.x - BOARD_SIZE.x * 0.5
	var x1 := c.x + BOARD_SIZE.x * 0.5
	var z0 := c.z - BOARD_SIZE.y * 0.5
	var z1 := c.z + BOARD_SIZE.y * 0.5
	var col := Color(0.85, 0.7, 0.45)
	for r in [[x0, hx0, z0, z1], [hx1, x1, z0, z1], [hx0, hx1, z0, hz0], [hx0, hx1, hz1, z1]]:
		Build.box(m, Vector3(r[1] - r[0], BOARD_H, r[3] - r[2]), Vector3((r[0] + r[1]) * 0.5, BOARD_H * 0.5, (r[2] + r[3]) * 0.5), col)
	Build.box(m, Vector3(HOLE_W, 0.02, HOLE_W), Vector3(HOLE.x, 0.01, HOLE.z), Color(0.08, 0.08, 0.08), Vector3.ZERO, false)
	Build.box(m, Vector3(BOARD_SIZE.x, 0.01, 0.12), Vector3(c.x, BOARD_H + 0.005, z1 - 0.3), Color(0.85, 0.2, 0.2), Vector3.ZERO, false)
	Build.board(m, "CORNHOLE", c + Vector3(-1.6, 0, 0.6), 30.0, 34)
	# Tin cans: a plank on two sawhorses
	var p := CAN_PLANK
	Build.box(m, Vector3(3.0, 0.1, 0.45), p + Vector3(0, -0.05, 0), Color(0.6, 0.45, 0.3))
	for sx in [-1.2, 1.2]:
		Build.box(m, Vector3(0.15, p.y - 0.1, 0.5), Vector3(p.x + sx, (p.y - 0.1) * 0.5, p.z), DARK)
	Build.box(m, Vector3(4.0, 1.6, 0.1), p + Vector3(0, -0.2, -1.6), Color(0.9, 0.9, 0.85))   # backstop
	Build.board(m, "TIN CANS", p + Vector3(2.4, -1.0, 0.6), -30.0, 34)
