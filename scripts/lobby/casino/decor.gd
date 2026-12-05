extends RefCounted
## EARL'S bar and the casino's furniture (2026-12-04, the owner: "now that the snail race has moved from the bar,
## EARL'S is way too long. we should redesign this bar and make better use of the space"; and, for the look, off
## the kids' / toys' style toward "stylized and chunky with real detail and shading", docs/designs/art_direction.md).
## Built from shapes with their own materials: leather that catches the light, brass that shines, glass bottles lit
## from under the shelves, a real mirror behind them, varnished wood. No ink outlines on any of it (the toy look).
##
##   bar(m)                    the static bar (every peer: the colliders; clients: the look). Layout.build() calls it.
##   stool / club_chair / booth   one piece of furniture (client only), local -Z = the way its sitter faces.
## Where the seats are and sitting in them: casino/lounge.gd.

const L = preload("res://scripts/lobby/casino/layout.gd")
const Build = preload("res://scripts/build.gd")

const WOOD := Color(0.26, 0.12, 0.07)        # dark mahogany (Build's wood grain)
const WOOD_TOP := Color(0.42, 0.21, 0.1)     # the varnished counter top
const LEATHER := Color(0.3, 0.075, 0.06)     # oxblood
const BRASS := Color(0.86, 0.62, 0.28)
const IRON := Color(0.07, 0.07, 0.08)

static var _mats := {}


## A material that shades like the thing it is (no toon ramp): rough leather, shiny brass, glass that glows a little.
static func mat(c: Color, rough := 0.6, metal := 0.0, emit := 0.0) -> StandardMaterial3D:
	var k := "%s/%.2f/%.2f/%.2f" % [c.to_html(), rough, metal, emit]
	if not _mats.has(k):
		var m := StandardMaterial3D.new()
		m.albedo_color = c
		m.roughness = rough
		m.metallic = metal
		if c.a < 0.99:
			m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		if emit > 0.0:
			m.emission_enabled = true
			m.emission = Color(c.r, c.g, c.b)
			m.emission_energy_multiplier = emit
		_mats[k] = m
	return _mats[k]


static func leather() -> StandardMaterial3D:
	return mat(LEATHER, 0.42, 0.0)


static func brass() -> StandardMaterial3D:
	return mat(BRASS, 0.28, 0.85)


static func iron() -> StandardMaterial3D:
	return mat(IRON, 0.35, 0.6)


static func wood() -> Material:
	return Build.mat(WOOD)


## Mesh helpers (client only: null on the dedicated server).
static func box(p: Node, size: Vector3, pos: Vector3, m: Material, rot := Vector3.ZERO) -> MeshInstance3D:
	if Net.dedicated:
		return null
	var mi := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = size
	mi.mesh = bm
	mi.material_override = m
	mi.position = pos
	mi.rotation_degrees = rot
	p.add_child(mi)
	return mi


static func cyl(p: Node, r_top: float, r_bot: float, h: float, pos: Vector3, m: Material, rot := Vector3.ZERO, seg := 20) -> MeshInstance3D:
	if Net.dedicated:
		return null
	var mi := MeshInstance3D.new()
	var cm := CylinderMesh.new()
	cm.top_radius = r_top
	cm.bottom_radius = r_bot
	cm.height = h
	cm.radial_segments = seg
	cm.rings = 1
	mi.mesh = cm
	mi.material_override = m
	mi.position = pos
	mi.rotation_degrees = rot
	p.add_child(mi)
	return mi


static func ball(p: Node, r: float, pos: Vector3, m: Material, squash := 1.0) -> MeshInstance3D:
	if Net.dedicated:
		return null
	var mi := MeshInstance3D.new()
	var sm := SphereMesh.new()
	sm.radius = r
	sm.height = r * 2.0 * squash
	sm.radial_segments = 16
	sm.rings = 8
	mi.mesh = sm
	mi.material_override = m
	mi.position = pos
	p.add_child(mi)
	return mi


static func ring(p: Node, r_in: float, r_out: float, pos: Vector3, m: Material, rot := Vector3.ZERO) -> MeshInstance3D:
	if Net.dedicated:
		return null
	var mi := MeshInstance3D.new()
	var tm := TorusMesh.new()
	tm.inner_radius = r_in
	tm.outer_radius = r_out
	tm.rings = 24
	tm.ring_segments = 8
	mi.mesh = tm
	mi.material_override = m
	mi.position = pos
	mi.rotation_degrees = rot
	p.add_child(mi)
	return mi


## A root for one piece of furniture at a floor point, turned so its local -Z faces `yaw` (degrees; 0 = north).
static func root(p: Node, pos: Vector3, yaw: float) -> Node3D:
	var r := Node3D.new()
	r.position = pos
	r.rotation_degrees.y = yaw
	p.add_child(r)
	return r


# ------------------------------------------------------------------ furniture (client only)

## A bar stool: a cast-iron foot, a brass pole and foot ring, a deep buttoned leather seat. Seat top at 0.8.
static func stool(p: Node, pos: Vector3) -> void:
	if Net.dedicated:
		return
	var r := root(p, pos, 0.0)
	cyl(r, 0.2, 0.24, 0.04, Vector3(0, 0.02, 0), iron())
	cyl(r, 0.035, 0.05, 0.7, Vector3(0, 0.39, 0), brass())
	ring(r, 0.15, 0.18, Vector3(0, 0.3, 0), brass())
	for k in 3:   # the ring's spokes
		var a := k * TAU / 3.0
		box(r, Vector3(0.15, 0.015, 0.015), Vector3(cos(a) * 0.09, 0.3, sin(a) * 0.09), brass(), Vector3(0, -rad_to_deg(a), 0))
	cyl(r, 0.2, 0.17, 0.05, Vector3(0, 0.71, 0), iron())
	cyl(r, 0.21, 0.21, 0.07, Vector3(0, 0.76, 0), leather(), Vector3.ZERO, 24)
	ball(r, 0.21, Vector3(0, 0.79, 0), leather(), 0.18)
	ring(r, 0.2, 0.225, Vector3(0, 0.765, 0), mat(LEATHER.darkened(0.35), 0.5))   # piping
	ball(r, 0.015, Vector3(0, 0.81, 0), mat(LEATHER.darkened(0.5), 0.3))          # the button


## A chunky leather club chair (rolled arms, a buttoned back, short turned legs). Seat at 0.45.
static func club_chair(p: Node, pos: Vector3, yaw: float) -> void:
	if Net.dedicated:
		return
	var r := root(p, pos, yaw)
	var lt := leather()
	var dark := mat(LEATHER.darkened(0.4), 0.5)
	for sx in [-0.36, 0.36]:
		for sz in [-0.32, 0.3]:
			cyl(r, 0.035, 0.025, 0.09, Vector3(sx, 0.045, sz), wood())
	box(r, Vector3(0.9, 0.24, 0.82), Vector3(0, 0.21, 0.02), lt)                    # the base
	box(r, Vector3(0.58, 0.13, 0.62), Vector3(0, 0.39, -0.03), lt)                  # the seat cushion
	cyl(r, 0.065, 0.065, 0.58, Vector3(0, 0.385, -0.34), lt, Vector3(0, 0, 90))     # its rounded front
	box(r, Vector3(0.9, 0.6, 0.2), Vector3(0, 0.6, 0.34), lt, Vector3(-8, 0, 0))   # the back
	cyl(r, 0.11, 0.11, 0.9, Vector3(0, 0.9, 0.38), lt, Vector3(0, 0, 90))           # its rolled top
	for bx in [-0.24, 0.0, 0.24]:   # buttons in the back
		for by in [0.55, 0.75]:
			ball(r, 0.018, Vector3(bx, by, 0.235 + (by - 0.55) * 0.12), dark)
	for sx in [-0.39, 0.39]:
		box(r, Vector3(0.15, 0.3, 0.8), Vector3(sx, 0.45, 0.0), lt)               # the arms
		cyl(r, 0.1, 0.1, 0.8, Vector3(sx * 1.03, 0.6, 0.0), lt, Vector3(90, 0, 0))   # rolled
		cyl(r, 0.105, 0.105, 0.03, Vector3(sx * 1.03, 0.6, -0.4), dark, Vector3(90, 0, 0))   # the scroll's end
		for k in 6:   # brass nail heads down the arm fronts
			ball(r, 0.012, Vector3(sx * 1.03, 0.33 + k * 0.045, -0.41), brass())


## A booth bench `length` long (along local x): a wood plinth, a leather seat, a high channel-tufted back with a
## wood cap. Seat at 0.48. (Its sitter faces local -Z.)
static func booth(p: Node, pos: Vector3, yaw: float, length: float) -> void:
	if Net.dedicated:
		return
	var r := root(p, pos, yaw)
	var lt := leather()
	box(r, Vector3(length, 0.34, 0.52), Vector3(0, 0.17, 0.02), wood())
	box(r, Vector3(length - 0.04, 0.14, 0.56), Vector3(0, 0.41, -0.01), lt)
	cyl(r, 0.07, 0.07, length - 0.04, Vector3(0, 0.41, -0.28), lt, Vector3(0, 0, 90))
	box(r, Vector3(length, 1.3, 0.12), Vector3(0, 0.65, 0.33), wood())
	var n := maxi(2, int(length / 0.2))
	var w := (length - 0.1) / n
	for i in n:   # the tufted channels
		var x := -length * 0.5 + 0.05 + w * (i + 0.5)
		box(r, Vector3(w - 0.025, 0.72, 0.1), Vector3(x, 0.86, 0.24), lt)
		cyl(r, w * 0.5 - 0.012, w * 0.5 - 0.012, 0.1, Vector3(x, 1.22, 0.24), lt, Vector3(90, 0, 0))
	box(r, Vector3(length + 0.04, 0.06, 0.22), Vector3(0, 1.32, 0.31), mat(WOOD_TOP, 0.35))


## A low table with a brass rim (the snug and the club corners): round when `len_` is 0, else a slab.
static func table(p: Node, pos: Vector3, h: float, rad: float, len_ := 0.0, yaw := 0.0) -> void:
	if Net.dedicated:
		return
	var r := root(p, pos, yaw)
	var top := mat(WOOD_TOP, 0.25)
	if len_ <= 0.0:
		cyl(r, rad, rad, 0.05, Vector3(0, h - 0.025, 0), top, Vector3.ZERO, 28)
		ring(r, rad - 0.015, rad + 0.01, Vector3(0, h - 0.025, 0), brass())
		cyl(r, 0.05, 0.06, h - 0.05, Vector3(0, (h - 0.05) * 0.5, 0), iron())
		cyl(r, rad * 0.55, rad * 0.6, 0.04, Vector3(0, 0.02, 0), iron())
	else:
		box(r, Vector3(len_, 0.05, rad * 2.0), Vector3(0, h - 0.025, 0), top)
		box(r, Vector3(len_ + 0.02, 0.02, rad * 2.0 + 0.02), Vector3(0, h - 0.055, 0), brass())
		for sx in [-0.5, 0.5]:
			cyl(r, 0.05, 0.06, h - 0.05, Vector3(sx * (len_ - 0.5), (h - 0.05) * 0.5, 0), iron())
			box(r, Vector3(0.1, 0.04, rad * 1.5), Vector3(sx * (len_ - 0.5), 0.02, 0), iron())


## A lamp hanging on a cable at `y`: a brass dome with a warm bulb under it.
static func pendant(p: Node, pos: Vector3, y: float, shade := 0.2, col := Color(1.0, 0.8, 0.5)) -> void:
	if Net.dedicated:
		return
	box(p, Vector3(0.012, L.CEIL_H - y, 0.012), pos + Vector3(0, (L.CEIL_H + y) * 0.5, 0), iron())
	cyl(p, 0.035, shade, shade * 0.9, pos + Vector3(0, y, 0), brass())
	ball(p, 0.05, pos + Vector3(0, y - shade * 0.42, 0), L.glow_mat(col, 3.0))


## Bottles along a shelf: x the shelf's middle (depth), from z0 to z1 at height y (casino coordinates). Mixed shapes
## and colours.
static func bottles(p: Node, x: float, y: float, z0: float, z1: float, seed_n: int) -> void:
	if Net.dedicated:
		return
	var cols := [Color(0.55, 0.28, 0.06, 0.88), Color(0.1, 0.3, 0.14, 0.88), Color(0.85, 0.88, 0.86, 0.55), Color(0.28, 0.12, 0.05, 0.92),
		Color(0.16, 0.24, 0.48, 0.88), Color(0.62, 0.42, 0.12, 0.85)]
	var labels := [Color(0.92, 0.86, 0.7), Color(0.12, 0.1, 0.1), Color(0.75, 0.15, 0.12), Color(0.9, 0.75, 0.35)]
	var rng := RandomNumberGenerator.new()
	rng.seed = seed_n
	var z := z0 + 0.07
	while z < z1 - 0.07:
		var col: Color = cols[rng.randi() % cols.size()]
		var gl := mat(col, 0.08, 0.0, 0.45)
		var kind := rng.randi() % 3
		var h := rng.randf_range(0.2, 0.28) if kind != 2 else 0.14
		var rr := 0.042 if kind == 0 else (0.036 if kind == 1 else 0.05)
		var bx := x + rng.randf_range(-0.05, 0.05)
		if kind == 2:   # a squat square bottle
			box(p, Vector3(rr * 2.0, h, rr * 2.0), L.C + Vector3(bx, y + h * 0.5, z), gl)
		else:
			cyl(p, rr, rr, h, L.C + Vector3(bx, y + h * 0.5, z), gl, Vector3.ZERO, 12)
			cyl(p, rr * 0.4, rr, 0.04, L.C + Vector3(bx, y + h + 0.02, z), gl, Vector3.ZERO, 12)
		cyl(p, 0.014, 0.016, 0.07 if kind != 2 else 0.04, L.C + Vector3(bx, y + h + 0.06, z), gl, Vector3.ZERO, 8)
		cyl(p, 0.018, 0.018, 0.022, L.C + Vector3(bx, y + h + (0.1 if kind != 2 else 0.085), z), mat(labels[rng.randi() % 4], 0.4, 0.3), Vector3.ZERO, 8)
		if kind != 2:   # the label band
			cyl(p, rr + 0.002, rr + 0.002, h * 0.38, L.C + Vector3(bx, y + h * 0.45, z), mat(labels[rng.randi() % 4], 0.7), Vector3.ZERO, 12)
		else:
			box(p, Vector3(0.004, h * 0.5, rr * 1.6), L.C + Vector3(bx - rr - 0.001, y + h * 0.5, z), mat(labels[rng.randi() % 4], 0.7))
		z += rr * 2.0 + rng.randf_range(0.03, 0.06)


# ------------------------------------------------------------------ EARL'S (the static bar)

static func bar(m: Node3D) -> void:
	var c := L.C
	var bh := L.BAR_H
	var front := L.BAR_X - L.BAR_D * 0.5           # the counter's customer face (west), x 11.2
	var back := L.BAR_X + L.BAR_D * 0.5            # the aisle side, x 12.0
	var ln := L.BAR_Z1 - L.BAR_Z0
	var zc := (L.BAR_Z0 + L.BAR_Z1) * 0.5
	var rl := L.RET_X1 - back                      # the return: east from the counter to the back bar
	var rx := (back + L.RET_X1) * 0.5
	var rz := L.BAR_Z0 + L.BAR_D * 0.5
	# The counter (solid) and its slick top (mugs slide down it)
	Build.box(m, Vector3(L.BAR_D, bh - 0.06, ln), c + Vector3(L.BAR_X, (bh - 0.06) * 0.5, zc), WOOD)
	Build.box(m, Vector3(rl, bh - 0.06, L.BAR_D), c + Vector3(rx, (bh - 0.06) * 0.5, rz), WOOD)
	# (the two tops meet without overlapping: coplanar faces would z-fight)
	var rx0 := back + 0.1
	var rx1 := L.RET_X1 + 0.05
	var tops := [[Vector3(L.BAR_D + 0.2, 0.06, ln + 0.2), Vector3(L.BAR_X, bh - 0.03, zc - 0.05), "BarTop"],
		[Vector3(rx1 - rx0, 0.06, L.BAR_D + 0.25), Vector3((rx0 + rx1) * 0.5, bh - 0.03, L.BAR_Z0 + (L.BAR_D + 0.25) * 0.5 - 0.15), "BarTopReturn"]]
	for tp in tops:
		var top := Build.box(m, tp[0], c + (tp[1] as Vector3), WOOD_TOP)
		top.name = tp[2]
		if top is StaticBody3D:
			var pm := PhysicsMaterial.new()
			pm.friction = 0.05
			(top as StaticBody3D).physics_material_override = pm
			top.set_meta("slippery", true)
	# The back bar (solid lower cabinet against the east wall)
	var bz0 := L.BACK_Z0
	var bz1 := L.BACK_Z1
	var bzc := (bz0 + bz1) * 0.5
	var bl := bz1 - bz0
	Build.box(m, Vector3(0.7, 0.95, bl), c + Vector3(L.SHELF_X, 0.475, bzc), WOOD)
	_earl(m)
	if Net.dedicated:
		return
	var wd := wood()
	var top_m := mat(WOOD_TOP, 0.22)
	var dark := Build.mat(WOOD.darkened(0.35))
	# -- the counter's faces: raised panels between pilasters, a dark kick plate, brass foot rails
	var faces := [[Vector3(front - 0.01, 0, L.BAR_Z0), Vector3(front - 0.01, 0, L.BAR_Z1), Vector3(-1, 0, 0)],
		[Vector3(front, 0, L.BAR_Z0 - 0.01), Vector3(L.RET_X1, 0, L.BAR_Z0 - 0.01), Vector3(0, 0, -1)]]
	for f in faces:
		var a: Vector3 = f[0]
		var b: Vector3 = f[1]
		var out: Vector3 = f[2]
		var along := (b - a).normalized()
		var flen := a.distance_to(b)
		var yaw := 0.0 if absf(along.z) > 0.5 else 90.0
		var mid := (a + b) * 0.5
		box(m, Vector3(0.04, 0.12, flen) if yaw == 0.0 else Vector3(flen, 0.12, 0.04), c + mid + out * 0.02 + Vector3(0, 0.06, 0), dark)
		var n := maxi(2, int(flen / 0.95))
		for i in n + 1:
			var pp := a + along * (flen * float(i) / n)
			box(m, Vector3(0.06, bh - 0.2, 0.09) if yaw == 0.0 else Vector3(0.09, bh - 0.2, 0.06), c + pp + out * 0.03 + Vector3(0, 0.12 + (bh - 0.2) * 0.5, 0), wd)
			if i < n:   # a raised panel in each bay
				var pm := a + along * (flen * (float(i) + 0.5) / n)
				var pw := flen / n - 0.2
				box(m, Vector3(0.03, 0.5, pw) if yaw == 0.0 else Vector3(pw, 0.5, 0.03), c + pm + out * 0.015 + Vector3(0, 0.5, 0), wd)
		# the brass foot rail on little brackets
		var rail_at := mid + out * 0.27 + Vector3(0, 0.22, 0)
		cyl(m, 0.028, 0.028, flen - 0.2, c + rail_at, brass(), Vector3(90, 0, 0) if yaw == 0.0 else Vector3(0, 0, 90), 12)
		for i in 4:
			var pp := a + along * (0.3 + (flen - 0.6) * float(i) / 3.0)
			box(m, Vector3(0.24, 0.03, 0.03) if yaw == 0.0 else Vector3(0.03, 0.03, 0.24), c + pp + out * 0.14 + Vector3(0, 0.22, 0), brass())
	# a padded leather bumper along the return's edge (the main run's edge has the drink rail)
	cyl(m, 0.055, 0.055, L.RET_X1 - front, c + Vector3((front + L.RET_X1) * 0.5, bh - 0.01, L.BAR_Z0 - 0.12), leather(), Vector3(0, 0, 90), 14)
	# -- the back bar: cabinet doors, a varnished top, three mirrored bays between wood columns, lit glass shelves
	var face_x := L.SHELF_X - 0.35
	var bays := 3
	var bw := bl / bays
	box(m, Vector3(0.74, 0.05, bl + 0.04), c + Vector3(L.SHELF_X - 0.02, 0.975, bzc), top_m)
	for i in bays:
		var z0 := bz0 + bw * i
		var zb := z0 + bw * 0.5
		for k in 2:   # two doors a bay, each with a brass pull
			var dz := z0 + bw * (0.25 + 0.5 * k)
			box(m, Vector3(0.03, 0.66, bw * 0.5 - 0.1), c + Vector3(face_x - 0.015, 0.5, dz), wd)
			cyl(m, 0.012, 0.012, 0.12, c + Vector3(face_x - 0.045, 0.62, dz + (0.18 if k == 0 else -0.18) * (bw / 2.4)), brass(), Vector3.ZERO, 8)
		# the mirror (its gilt frame), the shelves and their bottles
		box(m, Vector3(0.03, 1.7, bw - 0.24), c + Vector3(L.HALF.x - 0.05, 1.92, zb), brass())
		box(m, Vector3(0.02, 1.62, bw - 0.32), c + Vector3(L.HALF.x - 0.07, 1.92, zb), mat(Color(0.07, 0.075, 0.085), 0.06, 0.4))   # (a smoky old mirror)
		for sy in [1.4, 1.95, 2.5]:
			box(m, Vector3(0.32, 0.025, bw - 0.3), c + Vector3(L.HALF.x - 0.2, sy, zb), mat(Color(0.8, 0.95, 0.95, 0.35), 0.05))
			L.glow(m, Vector3(0.015, 0.012, bw - 0.36), c + Vector3(L.HALF.x - 0.36, sy - 0.02, zb), Color(1.0, 0.72, 0.4), 2.2)
			bottles(m, L.HALF.x - 0.2, sy + 0.0125, z0 + 0.18, z0 + bw - 0.18, int(sy * 10) + i * 7)
		bottles(m, L.SHELF_X + 0.05, 1.0, z0 + 0.15, z0 + bw - 0.15, 91 + i)
	for i in bays + 1:   # the columns between the bays, up to the cornice
		box(m, Vector3(0.16, 1.95, 0.14), c + Vector3(L.HALF.x - 0.1, 1.0 + 0.975, bz0 + bw * i), wd)
		ball(m, 0.05, c + Vector3(L.HALF.x - 0.19, 2.0, bz0 + bw * i), brass())
	box(m, Vector3(0.42, 0.16, bl + 0.2), c + Vector3(L.HALF.x - 0.21, 3.02, bzc), wd)
	box(m, Vector3(0.46, 0.04, bl + 0.26), c + Vector3(L.HALF.x - 0.23, 3.12, bzc), top_m)
	L.glow(m, Vector3(0.02, 0.02, bl), c + Vector3(L.HALF.x - 0.42, 2.92, bzc), Color(1.0, 0.7, 0.4), 2.0)   # under the cornice
	# the sign: EARL'S in amber neon on the dark wall over the cornice, a pink tube under it
	var sign := L.neon(m, "EARL'S", c + Vector3(L.HALF.x - 0.05, 4.1, bzc), 130, Color(1.0, 0.72, 0.25), -90.0)
	sign.name = "EarlsSign"
	L.glow(m, Vector3(0.04, 0.05, 3.4), c + Vector3(L.HALF.x - 0.06, 3.42, bzc), Color(1.0, 0.35, 0.6), 2.5)
	# -- on the counter: the beer taps, a till on the back bar, the tip jar, pendant lamps over the bar
	var tap := c + Vector3(L.BAR_X + 0.18, bh, 2.8)
	box(m, Vector3(0.2, 0.02, 0.7), tap + Vector3(0, 0.01, 0), iron())
	for sz in [-0.3, 0.3]:
		cyl(m, 0.035, 0.045, 0.34, tap + Vector3(0, 0.18, sz), brass())
	cyl(m, 0.04, 0.04, 0.68, tap + Vector3(0, 0.36, 0), brass(), Vector3(90, 0, 0))
	var handles := [Color(0.92, 0.88, 0.78), Color(0.1, 0.08, 0.07), Color(0.6, 0.12, 0.1), Color(0.15, 0.32, 0.18)]
	for k in 4:
		var hz := -0.24 + k * 0.16
		cyl(m, 0.012, 0.012, 0.06, tap + Vector3(0.05, 0.36, hz), brass(), Vector3(0, 0, 90), 8)
		cyl(m, 0.02, 0.014, 0.18, tap + Vector3(0.09, 0.47, hz), mat(handles[k], 0.35), Vector3.ZERO, 10)
		cyl(m, 0.008, 0.01, 0.06, tap + Vector3(-0.03, 0.31, hz), brass(), Vector3.ZERO, 8)   # the spout
	var till := c + Vector3(L.SHELF_X - 0.05, 1.0, bz1 - 0.55)
	box(m, Vector3(0.38, 0.16, 0.4), till + Vector3(0, 0.08, 0), brass())
	box(m, Vector3(0.3, 0.14, 0.34), till + Vector3(0.04, 0.23, 0), brass(), Vector3(0, 0, 25))
	box(m, Vector3(0.02, 0.08, 0.2), till + Vector3(-0.08, 0.34, 0), L.glow_mat(Color(0.5, 1.0, 0.6), 1.2))
	cyl(m, 0.08, 0.075, 0.18, c + Vector3(L.BAR_X + 0.22, bh + 0.09, L.BELL_Z + 0.42), mat(Color(0.8, 0.92, 1.0, 0.4), 0.05))   # the tip jar
	for pz in [0.2, 2.6, 5.0]:
		pendant(m, c + Vector3(L.BAR_X, 0, pz), 2.45)
	pendant(m, c + Vector3(L.BAR_X + 1.3, 0, L.BAR_Z0 + 0.4), 2.45)   # (over the return)


## Grandpa Earl, behind his counter by the taps, looking out at the room (the one NPC the owner kept: "leave Earl,
## he's the bartender so it's fine"). Visual only; bar.gd slides the drinks from here (EARL_Z).
static func _earl(m: Node3D) -> void:
	L.npc(m, "character-male-c", L.C + Vector3(L.EARL_X, 0, 2.0), -90.0)


## The bar's warm light (client only, no shadows): the back bar's glow, the counter, the snug, the jukebox corner.
static func lights(m: Node3D) -> void:
	if Net.dedicated or DisplayServer.get_name() == "headless":
		return
	for d in [[Vector3(13.6, 2.2, 3.0), Color(1.0, 0.72, 0.42), 2.5, 5.0], [Vector3(11.0, 2.3, 2.6), Color(1.0, 0.82, 0.6), 2.5, 6.0],
			[Vector3(13.4, 2.0, -5.0), Color(1.0, 0.78, 0.5), 2.5, 4.5], [Vector3(12.9, 2.2, 9.8), Color(1.0, 0.75, 0.5), 2.5, 5.0]]:
		var o := OmniLight3D.new()
		o.position = L.at(d[0])
		o.light_color = d[1]
		o.light_energy = d[2]
		o.omni_range = d[3]
		o.shadow_enabled = false
		m.add_child(o)
