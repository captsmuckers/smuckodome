extends RefCounted
## THE REC ROOM: the casino's annex (docs/designs/casino.md 3.11), a wood-panelled basement rec room behind the
## main room's south wall, through a wide open archway east of the stairs. The same closed box as the main
## room (panelling, wallpaper, dark plaster up to a pressed-tin ceiling at L.CEIL_H), so nobody sees the
## yard or the sky. Built on every peer from Layout.build(). Its five machines are their own tables
## (casino/hilo.gd, balloon.gd, keno.gd, climb.gd, cross.gd); the casino's lighting, sound and zone (L.inside)
## cover it.
##
##   north:  the main room's south wall, the ARCHWAY (x 4.5..10) with "THE REC ROOM" in neon over it
##   west:   HI-LO, KENO                      east:  TREEHOUSE CLIMB, CROSS THE STREET
##   south:  BALLOON POP (the pump and its balloon, 4 stations in an arc in front of it)

const L = preload("res://scripts/lobby/casino/layout.gd")
const Build = preload("res://scripts/build.gd")

const NAME := "THE REC ROOM"
const RUG := Color(0.2, 0.36, 0.3)          # a green shag rug down the middle
const KNOTTY := Color(0.56, 0.38, 0.22)     # knotty-pine panelling (rec-room style)


static func build(m: Node3D) -> void:
	var c := L.C
	var x0 := L.WING_LO.x
	var x1 := L.WING_HI.x
	var z0 := L.WING_LO.y
	var z1 := L.WING_HI.y
	var t := 0.4
	var cx := (x0 + x1) * 0.5
	var cz := (z0 + z1) * 0.5
	var w := x1 - x0
	var d := z1 - z0
	# The floor: the casino carpet on its slab (it runs under the archway into the main room's floor).
	Build.box(m, Vector3(w + 0.8, 1.0, d + 0.8), c + Vector3(cx, -0.5, cz - 0.2), L.CARPET)
	Build.box(m, Vector3(w + 6.0, 0.4, d + 6.0), c + Vector3(cx, -1.25, cz), Color(0.3, 0.22, 0.16), Vector3.ZERO, false)
	if not Net.dedicated:
		Build.box(m, Vector3(5.2, 0.014, d - 3.0), c + Vector3(cx, 0.007, cz + 0.4), RUG, Vector3.ZERO, false)
		for s in [-1.0, 1.0]:
			Build.box(m, Vector3(0.14, 0.016, d - 3.0), c + Vector3(cx + s * 2.6, 0.008, cz + 0.4), L.CARPET_GOLD, Vector3.ZERO, false)
			Build.box(m, Vector3(w - 1.0, 0.012, 0.16), c + Vector3(cx, 0.006, cz + s * (d * 0.5 - 0.6)), L.CARPET_GOLD, Vector3.ZERO, false)
	# Walls: west, east (the main room's east wall carried on) and south. The main room's south wall (with the
	# archway cut in it) is the north wall. Knotty pine below, wallpaper, dark plaster up to the ceiling.
	var up := L.CEIL_H - L.WALL_H
	var upper := Color(0.16, 0.11, 0.12)
	for side in [[x0 - t * 0.5, "x"], [x1 + t * 0.5, "x"], [z1 + t * 0.5, "z"]]:
		var p: float = side[0]
		var along_z: bool = side[1] == "x"
		# (the side walls start inside the main room's south wall, z 12..12.4: they used to start at z 11.6 and
		# stuck 0.4 m out into the main room as a tall dark post by the stairs, right across the door's neon sign)
		var zs := L.HALF.y + 0.2
		var ln := (z1 + t - zs) if along_z else (w + t * 2.0)
		var mid := Vector3(p, 0, (zs + z1 + t) * 0.5) if along_z else Vector3(cx, 0, p)
		var sz := func(h: float) -> Vector3: return Vector3(t, h, ln) if along_z else Vector3(ln, h, t)
		Build.box(m, sz.call(1.1), c + mid + Vector3(0, 0.55, 0), KNOTTY)
		Build.box(m, sz.call(L.WALL_H - 1.1), c + mid + Vector3(0, 1.1 + (L.WALL_H - 1.1) * 0.5, 0), L.WALLPAPER)
		Build.box(m, sz.call(up + 0.2), c + mid + Vector3(0, L.WALL_H + up * 0.5, 0), upper)
	if not Net.dedicated:   # brass rails along the panelling and the crown, inside
		for rail in [[1.12, 0.06], [L.WALL_H, 0.1]]:
			var y: float = rail[0]
			var k: float = rail[1]
			Build.box(m, Vector3(k, k, d), c + Vector3(x0 + 0.03, y, cz), L.BRASS, Vector3.ZERO, false)
			Build.box(m, Vector3(k, k, d), c + Vector3(x1 - 0.03, y, cz), L.BRASS, Vector3.ZERO, false)
			Build.box(m, Vector3(w, k, k), c + Vector3(cx, y, z1 - 0.03), L.BRASS, Vector3.ZERO, false)
	# The ceiling and its tin grid
	Build.box(m, Vector3(w + t * 4, t, d + t * 4), c + Vector3(cx, L.CEIL_H + t * 0.5, cz), Color(0.1, 0.07, 0.08))
	if not Net.dedicated:
		for i in range(1, 6):
			Build.box(m, Vector3(0.12, 0.1, d), c + Vector3(x0 + i * w / 6.0, L.CEIL_H - 0.05, cz), Color(0.3, 0.22, 0.14), Vector3.ZERO, false)
		for i in range(1, 8):
			Build.box(m, Vector3(w, 0.1, 0.12), c + Vector3(cx, L.CEIL_H - 0.05, z0 + i * d / 8.0), Color(0.3, 0.22, 0.14), Vector3.ZERO, false)
	_arch(m)
	_decor(m)
	_lights(m)


## The archway's trim (brass posts and a lintel, both sides) and the neon sign over it, facing the main room.
static func _arch(m: Node3D) -> void:
	var c := L.C
	var z := L.HALF.y
	var ax := (L.ARCH_X0 + L.ARCH_X1) * 0.5
	var aw := L.ARCH_X1 - L.ARCH_X0
	for s in [-0.03, 0.43]:   # main-room face, Rec Room face
		for x in [L.ARCH_X0, L.ARCH_X1]:
			Build.box(m, Vector3(0.16, L.ARCH_H, 0.08), c + Vector3(x, L.ARCH_H * 0.5, z + s), L.BRASS, Vector3.ZERO, false)
		Build.box(m, Vector3(aw + 0.16, 0.16, 0.08), c + Vector3(ax, L.ARCH_H, z + s), L.BRASS, Vector3.ZERO, false)
	if Net.dedicated:
		return
	# the sign board over the arch (dark, framed in chaser bulbs) and the neon on it
	Build.box(m, Vector3(5.2, 1.0, 0.1), c + Vector3(ax, 3.85, z - 0.06), Color(0.1, 0.06, 0.1), Vector3.ZERO, false)
	var sign := L.neon(m, NAME, c + Vector3(ax, 3.9, z - 0.13), 96, Color(0.45, 1.0, 0.55), 180.0)
	sign.name = "RecRoomSign"
	var arrow := L.neon(m, "v  MORE GAMES  v", c + Vector3(ax, 3.46, z - 0.13), 40, Color(1.0, 0.8, 0.35), 180.0)
	arrow.name = "RecRoomArrow"
	for i in 16:
		var u := float(i) / 15.0
		var p := Vector3(ax - 2.5 + u * 5.0, 4.32 if i % 2 == 0 else 3.38, z - 0.13)
		var b := L.glow(m, Vector3(0.09, 0.09, 0.05), c + p, Color(1, 0.85, 0.4), 3.0)
		b.name = "RecChaser%d" % i
	# and inside, over the arch, a sign home
	var back := L.neon(m, "<  BACK TO THE FLOOR", c + Vector3(ax, 3.55, z + 0.47), 40, Color(1.0, 0.55, 0.75))
	back.name = "RecRoomBack"


## Rec-room bits: pennants, a dartboard, plants, lamps on cables.
static func _decor(m: Node3D) -> void:
	if Net.dedicated:
		return
	var c := L.C
	var cx := (L.WING_LO.x + L.WING_HI.x) * 0.5
	# a string of pennants along the west and east walls
	var pc := [Color(1, 0.35, 0.3), Color(1, 0.85, 0.3), Color(0.35, 0.75, 1.0), Color(0.5, 0.95, 0.45)]
	for side in [L.WING_LO.x + 0.06, L.WING_HI.x - 0.06]:
		for i in 18:
			var z := L.WING_LO.y + 0.9 + i * 0.85
			var p := Build.box(m, Vector3(0.02, 0.3, 0.3), c + Vector3(side, 2.85, z), pc[i % pc.size()], Vector3(45, 0, 0), false)
			p.scale = Vector3(1, 1, 0.7)
	# a dartboard between the west machines, a jukebox-ish lamp, plants in the corners
	var db := Vector3(L.WING_LO.x + 0.05, 1.75, (L.HILO.z + L.KENO.z) * 0.5)
	for k in 4:
		var r := 0.32 - k * 0.075
		Build.cyl(m, r, 0.03 + k * 0.004, c + db + Vector3(0.02 + k * 0.004, 0, 0), [Color(0.1, 0.1, 0.1), Color(0.85, 0.15, 0.15), Color(0.95, 0.9, 0.8), Color(0.15, 0.6, 0.25)][k], Vector3(0, 0, 90), false)
	for pl in [Vector3(L.WING_LO.x + 0.5, 0, L.WING_HI.y - 0.5), Vector3(L.WING_HI.x - 0.5, 0, L.WING_HI.y - 0.5),
			Vector3(L.WING_LO.x + 0.5, 0, L.WING_LO.y + 0.6), Vector3(L.WING_HI.x - 0.5, 0, L.WING_LO.y + 0.6)]:
		Build.model(m, "furniture/pottedPlant", c + pl, Vector3(0, 1.3, 0))
	for lp in [Vector3(cx - 3.0, 0, 17.5), Vector3(cx + 3.0, 0, 17.5), Vector3(L.HILO.x + 1.6, 0, L.HILO.z), Vector3(L.KENO.x + 1.6, 0, L.KENO.z),
			Vector3(L.CLIMB.x - 1.6, 0, L.CLIMB.z), Vector3(L.CROSS.x - 1.6, 0, L.CROSS.z)]:
		Build.box(m, Vector3(0.02, L.CEIL_H - 4.4, 0.02), c + lp + Vector3(0, (L.CEIL_H + 4.4) * 0.5, 0), Color(0.1, 0.1, 0.1), Vector3.ZERO, false)
		var shade := Build.cyl(m, 0.28, 0.22, c + lp + Vector3(0, 4.3, 0), Color(0.55, 0.25, 0.1), Vector3.ZERO, false)
		for gi in shade.find_children("*", "GeometryInstance3D", true, false):
			(gi as GeometryInstance3D).visibility_range_begin = 3.0
		L.glow(m, Vector3(0.32, 0.05, 0.32), c + lp + Vector3(0, 4.17, 0), Color(1, 0.85, 0.55), 2.5)


## Warm pools of light (client only, no shadows), like the main room's.
static func _lights(m: Node3D) -> void:
	if Net.dedicated or DisplayServer.get_name() == "headless":
		return
	var cx := (L.WING_LO.x + L.WING_HI.x) * 0.5
	for dd in [[Vector3(cx, 3.2, 14.2), Color(1, 0.85, 0.6), 4.0, 8.0], [Vector3(cx, 3.2, 20.5), Color(1, 0.85, 0.65), 4.0, 9.0],
			[Vector3(5.0, 2.6, L.HILO.z), Color(1, 0.8, 0.6), 3.0, 6.0], [Vector3(5.0, 2.6, L.KENO.z), Color(0.8, 0.85, 1.0), 3.0, 6.0],
			[Vector3(12.4, 2.8, L.CLIMB.z), Color(0.85, 1.0, 0.7), 3.0, 7.0], [Vector3(12.4, 2.6, L.CROSS.z), Color(1, 0.85, 0.6), 3.0, 6.0],
			[Vector3(L.BALLOON.x, 3.6, L.BALLOON.z - 2.6), Color(1, 0.75, 0.85), 4.5, 8.0]]:
		var o := OmniLight3D.new()
		o.position = L.at(dd[0])
		o.light_color = dd[1]
		o.light_energy = dd[2]
		o.omni_range = dd[3]
		o.shadow_enabled = false
		m.add_child(o)
