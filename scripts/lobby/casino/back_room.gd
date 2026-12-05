extends RefCounted
## THE BACK ROOM: the casino's second annex (docs/designs/casino.md 3.17), built 2026-12-03 when the owner asked:
## "The craps table is still in the way. Make a new room and move that and the snail race in there." A dim,
## smoky sports-book lounge behind the main room's south wall, WEST of the stairs (the Rec Room's mirror), through
## a doorway between Grandma's blackjack table and the foot of the stairs. The same closed box as the main room
## (panelling, wallpaper, dark plaster up to a pressed-tin ceiling at L.CEIL_H). Built on every peer from
## Layout.build(). The games are their own tables: craps (casino/craps.gd, the north half) and the Snail Derby
## (casino/derby.gd, its track along the south half, the tote board on the far wall).
##
##   north:  the main room's south wall, the DOORWAY (x -6.6..-3.0), "THE BACK ROOM" in neon over it
##   north half:  BACKYARD CRAPS (consoles on its north rail, Dale behind the padded east wall)
##   south half:  the SNAIL DERBY: 4 betting consoles, the 9 m track, the tote board on the south wall
##   corners:     club chairs you can sit in and standing ashtrays (casino/lounge.gd; a cigar lounge too: cigars.gd)

const L = preload("res://scripts/lobby/casino/layout.gd")
const Build = preload("res://scripts/build.gd")

const NAME := "THE BACK ROOM"
const SUB := "v  CRAPS  &  SNAIL DERBY  v"
const SIGN_W := 4.6           # the sign board over the doorway (centred on it, on the main room's face of the wall)
const SIGN_H := 1.3
const SIGN_Y := 3.95          # its middle (the doorway is 3 m high; the panelling's crown rail is at 3.2)


## The chaser bulbs: round the board's frame, outside the text (casino coordinates; labs check them).
static func sign_bulbs() -> Array:
	var ax := (L.BDOOR_X0 + L.BDOOR_X1) * 0.5
	var z := L.HALF.y - 0.13
	var out: Array = []
	var hw := SIGN_W * 0.5 - 0.1
	var hh := SIGN_H * 0.5 - 0.08
	for i in 12:   # top and bottom rows
		var x := ax - hw + hw * 2.0 * float(i) / 11.0
		out.append(Vector3(x, SIGN_Y + hh, z))
		out.append(Vector3(x, SIGN_Y - hh, z))
	for k in 3:    # and up the sides
		var y := SIGN_Y - hh + hh * 2.0 * float(k + 1) / 4.0
		out.append(Vector3(ax - hw, y, z))
		out.append(Vector3(ax + hw, y, z))
	return out
const RUG := Color(0.18, 0.12, 0.2)          # a plum runner down the walkway
const PANEL := Color(0.26, 0.16, 0.1)        # darker wood than the main room (it's the back room)
const PAPER := Color(0.3, 0.12, 0.14)        # oxblood wallpaper


static func build(m: Node3D) -> void:
	var c := L.C
	var x0 := L.BACK_LO.x
	var x1 := L.BACK_HI.x
	var z0 := L.BACK_LO.y
	var z1 := L.BACK_HI.y
	var t := 0.4
	var cx := (x0 + x1) * 0.5
	var cz := (z0 + z1) * 0.5
	var w := x1 - x0
	var d := z1 - z0
	# The floor: the casino carpet on its slab (it runs under the doorway into the main room's floor).
	Build.box(m, Vector3(w + 0.8, 1.0, d + 0.8), c + Vector3(cx, -0.5, cz - 0.2), L.CARPET)
	Build.box(m, Vector3(w + 6.0, 0.4, d + 6.0), c + Vector3(cx, -1.25, cz), Color(0.3, 0.22, 0.16), Vector3.ZERO, false)
	if not Net.dedicated:
		# a runner from the door down the east side, then along the room between the craps pit and the derby
		var dx := (L.BDOOR_X0 + L.BDOOR_X1) * 0.5
		Build.box(m, Vector3(2.4, 0.014, 9.4), c + Vector3(dx + 0.3, 0.007, z0 + 4.7), RUG, Vector3.ZERO, false)
		Build.box(m, Vector3(w - 1.6, 0.014, 2.2), c + Vector3(cx, 0.007, 21.0), RUG, Vector3.ZERO, false)
		for s in [-1.0, 1.0]:
			Build.box(m, Vector3(w - 1.0, 0.012, 0.16), c + Vector3(cx, 0.006, cz + s * (d * 0.5 - 0.6)), L.CARPET_GOLD, Vector3.ZERO, false)
	# Walls: west (the main room's west wall carried on), east (by the stairs) and south. The main room's south
	# wall (with the doorway cut in it) is the north wall.
	var up := L.CEIL_H - L.WALL_H
	var upper := Color(0.13, 0.09, 0.1)
	for side in [[x0 - t * 0.5, "x"], [x1 + t * 0.5, "x"], [z1 + t * 0.5, "z"]]:
		var p: float = side[0]
		var along_z: bool = side[1] == "x"
		# (the side walls start inside the main room's south wall, z 12..12.4: they used to start at z 11.6 and
		# stuck 0.4 m out into the main room as a tall dark post by the stairs, right across the door's neon sign)
		var zs := L.HALF.y + 0.2
		var ln := (z1 + t - zs) if along_z else (w + t * 2.0)
		var mid := Vector3(p, 0, (zs + z1 + t) * 0.5) if along_z else Vector3(cx, 0, p)
		var sz := func(h: float) -> Vector3: return Vector3(t, h, ln) if along_z else Vector3(ln, h, t)
		Build.box(m, sz.call(1.1), c + mid + Vector3(0, 0.55, 0), PANEL)
		Build.box(m, sz.call(L.WALL_H - 1.1), c + mid + Vector3(0, 1.1 + (L.WALL_H - 1.1) * 0.5, 0), PAPER)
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
		for i in range(1, 9):
			Build.box(m, Vector3(w, 0.1, 0.12), c + Vector3(cx, L.CEIL_H - 0.05, z0 + i * d / 9.0), Color(0.3, 0.22, 0.14), Vector3.ZERO, false)
	_door(m)
	_decor(m)
	_lights(m)


## The doorway's trim (brass posts and a lintel, both sides) and the neon sign over it, facing the main room.
static func _door(m: Node3D) -> void:
	var c := L.C
	var z := L.HALF.y
	var ax := (L.BDOOR_X0 + L.BDOOR_X1) * 0.5
	var aw := L.BDOOR_X1 - L.BDOOR_X0
	for s in [-0.03, 0.43]:   # main-room face, Back Room face
		for x in [L.BDOOR_X0, L.BDOOR_X1]:
			Build.box(m, Vector3(0.16, L.BDOOR_H, 0.08), c + Vector3(x, L.BDOOR_H * 0.5, z + s), L.BRASS, Vector3.ZERO, false)
		Build.box(m, Vector3(aw + 0.16, 0.16, 0.08), c + Vector3(ax, L.BDOOR_H, z + s), L.BRASS, Vector3.ZERO, false)
	if Net.dedicated:
		return
	# The sign (2026-12-04, the owner's playtest: the 84 px neon ran off its 4.2 m board, the chaser bulbs ran
	# through the subtitle and the annex wall's end stood across the "H"): a board SIGN_W x SIGN_H with a brass
	# frame, both lines sized to fit inside it (Build.fit_font), and the bulbs round the frame, never on the text.
	var sc := c + Vector3(ax, SIGN_Y, z)
	Build.box(m, Vector3(SIGN_W + 0.12, SIGN_H + 0.12, 0.06), sc + Vector3(0, 0, -0.04), L.BRASS, Vector3.ZERO, false)
	Build.box(m, Vector3(SIGN_W, SIGN_H, 0.1), sc + Vector3(0, 0, -0.08), Color(0.1, 0.06, 0.08), Vector3.ZERO, false)
	var inner := Vector2(SIGN_W - 0.5, SIGN_H - 0.3)
	var fs := Build.fit_font(NAME, Vector2(inner.x, inner.y * 0.62), 0.01, 32, 84)
	var sign := L.neon(m, NAME, sc + Vector3(0, inner.y * 0.18, -0.15), fs, Color(1.0, 0.45, 0.3), 180.0)
	sign.name = "BackRoomSign"
	var fs2 := Build.fit_font(SUB, Vector2(inner.x, inner.y * 0.3), 0.01, 16, 40)
	var sub := L.neon(m, SUB, sc + Vector3(0, -inner.y * 0.33, -0.15), fs2, Color(0.6, 1.0, 0.5), 180.0)
	sub.name = "BackRoomArrow"
	var bulbs := sign_bulbs()
	for i in bulbs.size():
		var b := L.glow(m, Vector3(0.08, 0.08, 0.05), c + (bulbs[i] as Vector3), Color(1, 0.85, 0.4), 3.0)
		b.name = "BackChaser%d" % i
	var back := L.neon(m, "<  BACK TO THE FLOOR", c + Vector3(ax, 3.55, z + 0.47), 36, Color(1.0, 0.55, 0.75))
	back.name = "BackRoomBack"


## Lounge bits: framed snail portraits, plants, lamps on cables (the club chairs: casino/lounge.gd).
static func _decor(m: Node3D) -> void:
	if Net.dedicated:
		return
	var c := L.C
	# (the club chairs and their standing ashtrays are casino/lounge.gd seats now: you can sit in them, 2026-12-04)
	# framed "past champions": a snail in each racing colour, along the west wall
	var cols := [Color(1, 0.4, 0.4), Color(0.4, 0.7, 1), Color(1, 0.85, 0.3), Color(0.6, 1, 0.5)]
	for i in 4:
		var z := 20.0 + i * 1.6
		var fr := c + Vector3(L.BACK_LO.x + 0.05, 2.1, z)
		Build.box(m, Vector3(0.05, 0.7, 0.55), fr, L.BRASS, Vector3.ZERO, false)
		Build.box(m, Vector3(0.06, 0.6, 0.45), fr + Vector3(0.01, 0, 0), Color(0.12, 0.1, 0.1), Vector3.ZERO, false)
		Build.cyl(m, 0.13, 0.04, fr + Vector3(0.05, 0.03, 0), cols[i], Vector3(0, 0, 90), false)
	for pl in [Vector3(L.BACK_LO.x + 0.5, 0, L.BACK_HI.y - 0.5), Vector3(L.BACK_HI.x - 0.5, 0, 18.6)]:
		Build.model(m, "furniture/pottedPlant", c + pl, Vector3(0, 1.3, 0))
	for lp in [L.PIT + Vector3(-1.5, 0, 0), L.PIT + Vector3(1.5, 0, 0), Vector3(-7.0, 0, 21.0), Vector3(-4.8, 0, 14.0),
			Vector3(-6.4, 0, 22.4), Vector3(-11.2, 0, 22.4)]:
		Build.box(m, Vector3(0.02, L.CEIL_H - 4.4, 0.02), c + lp + Vector3(0, (L.CEIL_H + 4.4) * 0.5, 0), Color(0.1, 0.1, 0.1), Vector3.ZERO, false)
		var shade := Build.cyl(m, 0.28, 0.22, c + lp + Vector3(0, 4.3, 0), Color(0.12, 0.3, 0.18), Vector3.ZERO, false)
		for gi in shade.find_children("*", "GeometryInstance3D", true, false):
			(gi as GeometryInstance3D).visibility_range_begin = 3.0
		L.glow(m, Vector3(0.32, 0.05, 0.32), c + lp + Vector3(0, 4.17, 0), Color(1, 0.85, 0.55), 2.5)


## Warm pools of light (client only, no shadows): over the pit, the walkway, the track and the tote board.
static func _lights(m: Node3D) -> void:
	if Net.dedicated or DisplayServer.get_name() == "headless":
		return
	for dd in [[L.PIT + Vector3(0, 3.0, 0), Color(1, 0.85, 0.6), 4.5, 8.0], [Vector3(-4.8, 3.0, 14.5), Color(1, 0.8, 0.6), 3.0, 6.0],
			[Vector3(-8.8, 3.0, 21.0), Color(1, 0.8, 0.65), 3.0, 8.0], [Vector3(-6.0, 2.6, 25.0), Color(1, 0.9, 0.7), 4.0, 7.0],
			[Vector3(-11.6, 2.6, 25.0), Color(1, 0.9, 0.7), 4.0, 7.0], [Vector3(-8.9, 3.4, 28.4), Color(0.75, 1.0, 0.7), 2.5, 6.0]]:
		var o := OmniLight3D.new()
		o.position = L.at(dd[0])
		o.light_color = dd[1]
		o.light_energy = dd[2]
		o.omni_range = dd[3]
		o.shadow_enabled = false
		m.add_child(o)
