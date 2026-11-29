extends "res://scripts/modes/paintball/pb_map.gd"
## MALL PARKING LOT (large): Saturday at the strip mall. The shop fronts run along the north side (the
## hecklers stand on the mall walkway in front of them); the lot: rows of parked cars, cart corrals,
## light poles, a bus shelter on the south edge. In the north middle a parking deck: ramps up from both
## sides to a roof level with a parapet (height and the SLUGGER), pillars and two cars underneath (close
## quarters and a SPLATTER). Bases in the staff parking at the east and west ends. Mirrored on x = 0.

const Kit = preload("res://scripts/modes/paintball/maps/pb_kit.gd")

const ASPHALT := Color(0.22, 0.22, 0.24)
const CONCRETE := Color(0.72, 0.71, 0.68)
const LINE := Color(0.95, 0.95, 0.92)
const STUCCO := Color(0.9, 0.82, 0.68)
const GLASS := Color(0.35, 0.55, 0.75)
const STEEL := Color(0.55, 0.58, 0.62)
const DARK := Color(0.2, 0.21, 0.24)

const DY := 3.2                 # parking deck level
const DECK := Rect2(-9, -18.5, 18, 10)   # x, z, w, d
const RAMP_Z := Vector2(-17.2, -12.8)    # ramp width (z range)
const RAMP_X := 16.5            # ramp foot (|x|); the top meets the deck at |x| = 9
const MODELS := ["car/sedan", "car/suv", "car/hatchback-sports", "car/van", "car/taxi", "car/truck", "car/sedan", "car/police"]
# Car rows (x > 0 side): [x, z from, z to, slots to leave empty]
const ROWS := [[21.5, -18.5, 18.5, [3, 7, 8, 12]], [13.0, 0.5, 18.5, [3]], [5.6, 2.0, 16.5, [2]]]
const CORRALS := [Vector3(17.3, 0, 7.0), Vector3(25.0, 0, -9.0)]
const POLES := [Vector3(17.3, 0, -3.0), Vector3(9.3, 0, 10.0), Vector3(25.0, 0, 9.0), Vector3(17.3, 0, 16.5), Vector3(29.0, 0, -16.0)]


func _init() -> void:
	id = "mall"
	name = "MALL PARKING LOT"
	blurb = "Rows of cars, a parking deck with a view. Watch the long aisles."
	size = "large"
	round_time = 120.0
	max_team = 8
	half = Vector2(34, 22)
	bases = [Vector3(-31, 0, 0), Vector3(31, 0, 0)]
	base_r = 3.8
	for t in 2:
		var s := -1.0 if t == 0 else 1.0
		buckets.append(Vector3(s * 32.5, 0, -3.6))
	deck_z = 24.5
	deck_x = 18.0
	deck_y = 3.2
	jugs = [Vector3(0, 0, 15.0), Vector3(-26.0, 0, -15.0), Vector3(26.0, 0, -15.0)]
	weapons = [[Vector3(0, DY, -13.5), "slugger"], [Vector3(0, 0, -13.5), "splatter"], [Vector3(0, 0, 6.0), "splatter"]]
	crate_box = Rect2(-18, -6, 36, 22)
	dog_start = Vector3(0, 0.6, 8.0)
	cam_shot = "0,48,46,0,0,-2"
	# Cover: both long sides of every parked car, the corrals, poles, pillars, the parapet, the shelter
	for s in [-1.0, 1.0]:
		for c in _cars(s):
			var along_x: bool = absf(sin(deg_to_rad(float(c[1])))) > 0.5
			add_cover(c[0], Vector3(4.2, 1.4, 1.9) if along_x else Vector3(1.9, 1.4, 4.2), 0.65)
			if along_x:   # the row is a wall along z: hide past either end of a car, facing up the lot
				for e in [-1.0, 1.0]:
					cover.append([c[0] + Vector3(e * 2.8, 0, 0), c[0] + Vector3(e * 1.6, 0, 0)])
		for cr in CORRALS:
			add_cover(Vector3(s * cr.x, 0, cr.z), Vector3(1.2, 1.1, 3.4))
		for z in [-16.0, -11.0]:
			for x in [2.5, 6.5]:
				cover.append([Vector3(s * x, 0, z + 0.9), Vector3(s * x, 0, z)])
				cover.append([Vector3(s * x, 0, z - 0.9), Vector3(s * x, 0, z)])
		for x in [3.0, 7.0]:
			cover.append([Vector3(s * x, DY, -9.4), Vector3(s * x, DY, -8.5)])     # behind the deck's south parapet
		cover.append([Vector3(s * 8.0, DY, -11.0), Vector3(s * 9.0, DY, -11.0)])
		cover.append([Vector3(s * 3.0, 0, 18.0), Vector3(s * 1.5, 0, 19.6)])       # bus shelter ends
	cover.append([Vector3(0, 0, 18.3), Vector3(0, 0, 19.6)])
	# Waypoints: up the ramps, on the deck, under it, the aisles between the rows
	var pts := [Vector3(RAMP_X + 1.2, 0, -15.0), Vector3(9.4, DY, -15.0), Vector3(5.0, DY, -11.0), Vector3(5.0, DY, -16.5),
		Vector3(8.5, 0, -10.0), Vector3(1.0, 0, -15.0), Vector3(10.5, 0, -19.5), Vector3(4.5, 0, -7.0),
		Vector3(17.3, 0, -19.5), Vector3(17.3, 0, -8.0), Vector3(17.3, 0, 1.0), Vector3(17.3, 0, 11.5), Vector3(17.3, 0, 19.5),
		Vector3(25.5, 0, -19.5), Vector3(25.5, 0, -3.5), Vector3(25.5, 0, 3.0), Vector3(25.5, 0, 14.0), Vector3(25.5, 0, 19.5),
		Vector3(9.3, 0, -1.0), Vector3(9.3, 0, 6.0), Vector3(9.3, 0, 19.0), Vector3(1.8, 0, 1.0), Vector3(1.8, 0, 15.5),
		Vector3(21.5, 0, -10.4), Vector3(21.5, 0, 1.75), Vector3(21.5, 0, 13.9), Vector3(13.0, 0, 8.6), Vector3(5.6, 0, 7.4), Vector3(29.0, 0, 0.0), Vector3(29.0, 0, -10.0), Vector3(29.0, 0, 10.0)]
	for p in pts:
		nav.append(p)
		nav.append(Vector3(-p.x, p.y, p.z))
	for p in [Vector3(0, DY, -13.5), Vector3(0, 0, -13.5), Vector3(0, 0, -6.5), Vector3(0, 0, 8.5), Vector3(0, 0, 21.0)]:
		nav.append(p)


## The parked cars on one side: [[pos, yaw, model], ...] (deterministic; the same on every peer).
func _cars(s: float) -> Array:
	var out: Array = []
	var k := 0
	for r in ROWS:
		var x: float = r[0]
		var n := int(round((float(r[2]) - float(r[1])) / 2.7)) + 1
		for i in n:
			k += 1
			if i in r[3]:
				continue
			var z: float = float(r[1]) + i * 2.7
			var fwd := 90.0 if (i + k) % 3 != 0 else -90.0
			out.append([Vector3(s * (x + (0.25 if i % 2 == 0 else -0.2)), 0, z), fwd, MODELS[(k * 5 + int(x)) % MODELS.size()]])
	out.append([Vector3(s * 4.3, 0, -13.5), 0.0 if s > 0 else 180.0, "car/hatchback-sports"])   # under the deck
	return out


func spawn_point(t: int, k: int) -> Vector3:
	var s := -1.0 if t == 0 else 1.0
	k = k % 9
	return Vector3(s * (30.4 + (k / 3) * 1.2), 1.3, (k % 3 - 1) * 2.0 + randf_range(-0.2, 0.2))


func build(m) -> void:
	m.wall_in(Vector3(-37, -3, -30), Vector3(37, 0, 29))
	ground = Build.box(m, Vector3(78, 1, 64), Vector3(0, -0.5, 0), ASPHALT) as StaticBody3D
	ground.physics_material_override = PhysicsMaterial.new()
	var mm := Kit.Batch.new()
	var lines: Array = []
	for s in [-1.0, 1.0]:
		# parked cars: one body per side for all of them, the models batched
		var body := StaticBody3D.new()
		m.add_child(body)
		for c in _cars(s):
			Kit.car(m, c[0], c[1], c[2], mm, 4.2, 1.9, body)
		# stall lines either side of every slot of each row
		for r in ROWS:
			var n := int(round((float(r[2]) - float(r[1])) / 2.7)) + 1
			for i in n + 1:
				var z: float = float(r[1]) + (i - 0.5) * 2.7
				for dx in [-1.6, 1.6]:
					lines.append(Vector3(s * (float(r[0]) + dx), 0.012, z))
		# cart corrals: a low rail pen with trolleys nested inside
		for cr in CORRALS:
			var c := Vector3(s * cr.x, 0, cr.z)
			Build.collider(m, Vector3(1.2, 1.1, 3.4), c + Vector3(0, 0.55, 0))
			for k in [-0.6, 0.6]:
				Build.box(m, Vector3(0.06, 0.06, 3.4), c + Vector3(k, 1.05, 0), STEEL, Vector3.ZERO, false)
				Build.box(m, Vector3(0.06, 0.06, 3.4), c + Vector3(k, 0.55, 0), STEEL, Vector3.ZERO, false)
				for z in [-1.7, 0.0, 1.7]:
					Build.box(m, Vector3(0.06, 1.1, 0.06), c + Vector3(k, 0.55, z), STEEL, Vector3.ZERO, false)
			for i in 4:
				var tz := -1.2 + i * 0.7
				Build.box(m, Vector3(0.7, 0.5, 0.75), c + Vector3(0, 0.6, tz), Color(0.75, 0.15, 0.15), Vector3.ZERO, false)
				Build.box(m, Vector3(0.72, 0.04, 0.04), c + Vector3(0, 0.95, tz - 0.38), Color(0.75, 0.15, 0.15), Vector3.ZERO, false)
			var lb := Build.label(m, "CARTS", c + Vector3(0, 1.4, 1.75), 30, Color(1, 1, 1), false)
			lb.outline_size = 8
			lb.double_sided = false
		# light poles (thin colliders, a lamp head)
		for lp in POLES:
			var c := Vector3(s * lp.x, 0, lp.z)
			Build.collider(m, Vector3(0.3, 7.0, 0.3), c + Vector3(0, 3.5, 0))
			Build.cyl(m, 0.12, 7.0, c + Vector3(0, 3.5, 0), DARK, Vector3.ZERO, false)
			Build.cyl(m, 0.4, 0.25, c + Vector3(0, 0.12, 0), CONCRETE, Vector3.ZERO, false)
			Build.box(m, Vector3(1.6, 0.18, 0.5), c + Vector3(0, 7.0, 0), DARK, Vector3.ZERO, false)
			Build.box(m, Vector3(1.4, 0.04, 0.4), c + Vector3(0, 6.89, 0), Color(1.0, 0.97, 0.8), Vector3.ZERO, false)
		# the ramp up to the deck and its parapet
		_ramp(m, s)
		# staff parking at each end: kerb, painted bay
		Build.box(m, Vector3(0.3, 0.15, 44), Vector3(s * 28.0, 0.075, 0), CONCRETE, Vector3.ZERO, false)
		Build.paint(m, "STAFF ONLY", Vector3(s * 33.0, 0.02, 8.0), 70, Color(1, 1, 0.7, 0.8), 90.0 if s < 0 else -90.0)
		# planter islands at the aisle ends (low: shoot over, can't walk through)
		for z in [-5.0]:
			var pc := Vector3(s * 13.0, 0, z)
			Build.box(m, Vector3(3.4, 0.6, 1.4), pc + Vector3(0, 0.3, 0), CONCRETE)
			mm.add("nature/plant_bushLarge", pc + Vector3(-0.8, 0.6, 0), Vector3(0, 0.9, 0), 20.0)
			mm.add("nature/plant_bushLarge", pc + Vector3(0.8, 0.6, 0), Vector3(0, 0.9, 0), 80.0)
		# edge walls: kerbs + low walls behind the bases, the decks (mall walkway north, sidewalk south)
		Build.box(m, Vector3(0.4, 1.2, 46), Vector3(s * 35.2, 0.6, 0), CONCRETE)
		Build.box(m, Vector3(70.8, 1.2, 0.3), Vector3(0, 0.6, s * 22.6), CONCRETE)
		Kit.deck(m, s, deck_z, 22.0, 2.2, CONCRETE.darkened(0.1), CONCRETE.lightened(0.1), "")
	var stall: Array = []
	for p in lines:
		stall.append(p)
	Kit.many(m, Vector3(1.4, 0.012, 0.1), stall, LINE)
	# aisle arrows down the middle
	for z in [-2.0, 10.0]:
		Build.paint(m, "SLOW", Vector3(0, 0.02, z), 80, Color(1, 1, 1, 0.7), 0.0)
	for t in 2:
		Kit.base(m, self, t, Vector2(4.0, 7.5))
	_deck(m)
	_storefront(m)
	_bus_shelter(m)
	mm.flush(m)
	Build.surround(m, Vector3(0, 0, 4), Vector2(38, 26), 91, "swe")


## The parking deck: a slab on pillars, a parapet with gaps where the ramps come in.
func _deck(m) -> void:
	var c := Vector3(DECK.position.x + DECK.size.x * 0.5, 0, DECK.position.y + DECK.size.y * 0.5)
	Build.box(m, Vector3(DECK.size.x, 0.3, DECK.size.y), c + Vector3(0, DY - 0.15, 0), CONCRETE)
	Build.box(m, Vector3(DECK.size.x - 0.4, 0.01, DECK.size.y - 0.4), c + Vector3(0, DY + 0.005, 0), ASPHALT, Vector3.ZERO, false)
	for x in [-6.5, -2.5, 2.5, 6.5]:
		for z in [-16.0, -11.0]:
			Build.box(m, Vector3(0.6, DY - 0.3, 0.6), Vector3(x, (DY - 0.3) * 0.5, z), CONCRETE.darkened(0.05))
	# parapet: south (toward the lot) has two shooting gaps, north solid, the ends open at the ramps
	Kit.wall_x(m, DECK.position.y + DECK.size.y, DECK.position.x, DECK.position.x + DECK.size.x, DY, 1.05, CONCRETE, [[-1.2, 1.2, 0.5, 1.05]], 0.3)
	Kit.wall_x(m, DECK.position.y, DECK.position.x, DECK.position.x + DECK.size.x, DY, 1.05, CONCRETE, [], 0.3)
	for s in [-1.0, 1.0]:
		Kit.wall_z(m, s * 9.0, DECK.position.y, RAMP_Z.x, DY, 1.05, CONCRETE, [], 0.3)
		Kit.wall_z(m, s * 9.0, RAMP_Z.y, DECK.position.y + DECK.size.y, DY, 1.05, CONCRETE, [], 0.3)
	Build.box(m, Vector3(DECK.size.x, 0.12, 0.32), Vector3(0, DY + 0.5, DECK.position.y + DECK.size.y), Color(0.95, 0.75, 0.2), Vector3.ZERO, false)
	Build.paint(m, "LEVEL 2", Vector3(0, DY + 0.02, -16.0), 90, Color(1, 1, 1, 0.75), 0.0)
	for x in [-4.0, 4.0]:
		Build.paint(m, "P", Vector3(x, DY + 0.02, -12.5), 120, Color(1, 1, 1, 0.5), 0.0)


## A ramp up to the deck along x, with the space under it filled in (no wedge to get stuck in) and
## low walls along both edges.
func _ramp(m, s: float) -> void:
	var zc := (RAMP_Z.x + RAMP_Z.y) * 0.5
	var w := RAMP_Z.y - RAMP_Z.x
	Kit.stairs(m, Vector3(s * RAMP_X, 0, zc), Vector3(s * 9.0, DY, zc), w, CONCRETE.darkened(0.05))
	var ln := RAMP_X - 9.0
	var n := 4
	for i in n:
		var x0 := RAMP_X - ln * float(i + 1) / n
		var x1 := RAMP_X - ln * float(i) / n
		var h := DY * float(i) / n
		if h > 0.05:
			Build.box(m, Vector3(x1 - x0, h, w), Vector3(s * (x0 + x1) * 0.5, h * 0.5, zc), CONCRETE.darkened(0.15))
	var ang := rad_to_deg(atan2(DY, ln))
	var sl := sqrt(ln * ln + DY * DY)
	for z in [RAMP_Z.x - 0.15, RAMP_Z.y + 0.15]:
		Build.box(m, Vector3(sl, 0.9, 0.3), Vector3(s * (RAMP_X + 9.0) * 0.5, DY * 0.5 + 0.45, z), CONCRETE, Vector3(0, 0, -s * ang))
		Build.box(m, Vector3(ln, DY * 0.5, 0.3), Vector3(s * (RAMP_X + 9.0) * 0.5, DY * 0.25, z), CONCRETE.darkened(0.1))
	Build.paint(m, "UP", Vector3(s * (RAMP_X - 1.0), 0.45, zc), 90, Color(1, 1, 1, 0.7), -90.0 * s)


## The mall: a long shop front behind the north walkway (where the hecklers stand), shop windows, signs,
## an awning over the walkway.
func _storefront(m) -> void:
	var z := -(deck_z + 2.7)
	Build.box(m, Vector3(76, 9.0, 1.0), Vector3(0, 4.5, z - 0.5), STUCCO)
	Build.box(m, Vector3(76, 0.6, 1.4), Vector3(0, 9.2, z - 0.4), Color(0.75, 0.35, 0.3), Vector3.ZERO, false)
	var shops := [["PRETZEL\nPALACE", Color(0.95, 0.6, 0.2)], ["SOCK\nEMPORIUM", Color(0.6, 0.4, 0.85)], ["BARGAIN BARN", Color(0.85, 0.25, 0.25)],
		["SMUCKO MART", Color(0.25, 0.55, 0.95)], ["PET PALS", Color(0.3, 0.7, 0.4)], ["GAME\nHUT", Color(0.95, 0.8, 0.2)]]
	var xs := [-30.0, -20.0, -9.5, 4.0, 18.5, 29.5]
	for i in shops.size():
		var x: float = xs[i]
		var w := 8.6 if i not in [2, 3] else 11.0
		Build.box(m, Vector3(w - 1.2, 3.0, 0.1), Vector3(x, 4.1, z + 0.02), GLASS, Vector3.ZERO, false)
		Build.box(m, Vector3(1.8, 2.4, 0.12), Vector3(x, 3.4, z + 0.05), Color(0.2, 0.3, 0.38), Vector3.ZERO, false)
		Build.box(m, Vector3(w - 0.6, 1.4, 0.3), Vector3(x, 7.0, z + 0.15), shops[i][1], Vector3.ZERO, false)
		var lb := Build.label(m, shops[i][0], Vector3(x, 7.0, z + 0.32), 110 if "\n" not in shops[i][0] else 72, Color(1, 1, 0.95), false)
		lb.outline_size = 16
		lb.double_sided = false
		Build.box(m, Vector3(0.4, 6.0, 0.4), Vector3(x + w * 0.5, 3.0, z + 0.1), STUCCO.darkened(0.1), Vector3.ZERO, false)
	# awning over the walkway
	Build.box(m, Vector3(76, 0.2, 3.2), Vector3(0, 5.6, z + 1.4), Color(0.75, 0.35, 0.3), Vector3(-8, 0, 0), false)
	for x in range(-34, 35, 8):
		Build.box(m, Vector3(0.2, 3.4, 0.2), Vector3(x, 3.9, z + 2.8), DARK, Vector3.ZERO, false)


## The bus shelter on the south edge: a back panel, a roof, a bench, a timetable.
func _bus_shelter(m) -> void:
	var c := Vector3(0, 0, 19.6)
	Build.box(m, Vector3(5.0, 2.4, 0.12), c + Vector3(0, 1.3, 0.8), Color(0.6, 0.8, 0.95, 0.4))
	for x in [-2.5, 2.5]:
		Build.box(m, Vector3(0.12, 2.6, 1.8), c + Vector3(x, 1.3, 0), Color(0.6, 0.8, 0.95, 0.4))
		Build.box(m, Vector3(0.14, 2.6, 0.14), c + Vector3(x, 1.3, 0.8), DARK, Vector3.ZERO, false)
	Build.box(m, Vector3(5.4, 0.15, 2.2), c + Vector3(0, 2.65, 0.1), DARK)
	Build.box(m, Vector3(3.6, 0.45, 0.5), c + Vector3(0, 0.225, 0.45), Color(0.3, 0.5, 0.75))
	Build.box(m, Vector3(1.4, 0.8, 0.06), c + Vector3(1.6, 1.6, 0.73), Color(0.95, 0.95, 0.9), Vector3.ZERO, false)
	var lb := Build.label(m, "BUS 9\nEVERY\nSO OFTEN", c + Vector3(1.6, 1.6, 0.69), 22, Color(0.15, 0.15, 0.2), false)
	lb.rotation_degrees.y = 180.0
	lb.outline_size = 0
	lb.double_sided = false
	Build.box(m, Vector3(2.8, 0.04, 1.2), c + Vector3(0, 0.02, -1.6), Color(0.95, 0.8, 0.2, 0.9), Vector3.ZERO, false)
	Build.paint(m, "BUS", c + Vector3(0, 0.05, -1.6), 70, Color(0.2, 0.2, 0.2, 0.85), 180.0)
