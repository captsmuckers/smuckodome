extends RefCounted
## SMUCKO'S, the basement casino (docs/designs/casino.md): where everything sits, and the static room
## (built on every peer from casino.gd build()). The room is a closed box (walls to a ceiling at CEIL_H:
## 2026-11-28 playtest, "close off the walls, we can see the lobby in the distance"), built far from the
## yard at C so it is its own voice room and its own lighting. The ceiling is high enough for the Peg Drop
## and solid to the camera's spring arm, so the orbit camera stays inside and pulls in under it.
##
##   north (z -12)   PRIZE CAGE   CASHIER   KARAOKE STAGE   HIGH ROLLERS        PEG DROP
##   west wall       PACHINKO x3 / SLOTS x4 / POKER    ROULETTE (wheel + betting table)   EARL'S BAR (east wall)
##   SW corner       BIG SPIN (west wall, south of the slots)
##   south (z +12)   BLACKJACK   the doorway to THE BACK ROOM   STAIRS up to the yard   the archway to THE REC ROOM
## THE BACK ROOM (casino/back_room.gd, 2026-12-03, the owner: "The craps table is still in the way. Make a new room
## and move that and the snail race in there"): an annex behind the south wall WEST of the stairs (the Rec Room's
## mirror), through a doorway right by the foot of the stairs, with Uncle Rick at the door. Craps (north half) and
## the Snail Derby on its own 9 m track (south half, the tote board on the far wall). The north-east floor where
## the craps pit stood is open again.
## (2026-11-29, the owner: "Craps needs to move, it's blocking access to the other room": the pit stood
## between the stairs and the Rec Room archway. It's in the open north-east floor now; casino_layout checks
## 2 m walkways from the foot of the stairs to the archway, the bar, the cashier and the exit.)
## (2026-11-28 playtest: "the Spin Wheel and Pachinko are too close": the Big Spin left the NE corner, where it
## stood right next to the Peg Drop's giant pin board, for the far end of the west wall, 16 m from the
## pachinko cabinets and 25 m from the Peg Drop.)
## All positions below are relative to C; use at(v) for world space.

const Build = preload("res://scripts/build.gd")
const Models = preload("res://scripts/models.gd")

const C := Vector3(0, 0, -160)
const HALF := Vector2(15.0, 12.0)
const WALL_H := 3.2             # the panelled + papered part of the walls
const CEIL_H := 10.6            # the walls go on up (dark) to a ceiling here (the Peg Drop's top is at 9.6)

## The way in, in the yard (world space): slanted cellar doors against the house.
const DOOR := Vector3(9.6, 0, -18.0)
const DOOR_SIZE := Vector2(2.4, 1.8)
## Inside: you arrive at the foot of the stairs; the exit is the door on the landing at the top.
const ARRIVE := Vector3(0, 1.0, 4.4)
const RAMP_X := 1.5            # half width
const RAMP_Z0 := 5.4           # foot
const RAMP_Z1 := 10.4          # top
const LANDING_Y := 2.4
const EXIT := Vector3(0, LANDING_Y, 11.2)
const OUTSIDE := Vector3(9.6, 1.0, -15.6)   # where you come out in the yard (world space)

# Slots: 4 machines on the west wall, facing east (the owner cut the bank from 8 to 4 on 2026-11-29).
const SLOT_X := -14.0
const SLOT_Z0 := -5.25
const SLOT_GAP := 1.5
const SLOT_N := 4
const SLOT_MID := SLOT_Z0 + SLOT_GAP * (SLOT_N - 1) * 0.5   # the middle of the row (the sign and the jackpot)
const STOOL_DX := 1.25          # where you stand to play, in front of the machine
## FREE: the west wall south of the slots, kept clear for new tables: x -15..-11, z 0..6.6 (now the poker
## table, casino/poker.gd: centre (-12, 3.2), its places reach x -14..-10 and z 0.5..5.9)
## (the Big Spin's stand starts at z 7.6; Grandma's blackjack places reach x -9.7 at z 5..9.6).
const FREE_LO := Vector2(-15.0, 0.0)
const FREE_HI := Vector2(-11.0, 6.6)
# Pachinko: 3 cabinets on the west wall north of the slots.
const PACH_Z := [-10.2, -8.6, -7.0]
# Prize cage: north wall, west part.
const CAGE := Vector3(-8.5, 0, -10.6)
# Cashier window (casino/cashier.gd): a booth against the north wall, between the cage and the stage.
const CASHIER := Vector3(-5.1, 0, -11.5)
# Karaoke stage, north wall.
const STAGE := Vector3(-1.0, 0, -10.6)
const STAGE_SIZE := Vector3(6.0, 0.4, 2.6)
const HIGH_ROLLERS := Vector3(5.0, 0, -11.75)
# The Peg Drop, north-east corner (board in a plane facing south).
## (x 11.7, not 12: at 12 the board's right brass post stood flush with the east wall's inner face, x 15,
## and the two coplanar faces z-fought: "an insane flicker" on the right of the board, 2026-11-29)
const PEG := Vector3(11.7, 0, -10.6)
# Roulette: wheel on a round platform, the betting table in front of it (south).
const WHEEL := Vector3(0, 0, -4.6)
const PLATFORM_R := 2.7
const PLATFORM_H := 0.6
const WHEEL_R := 2.0
## The betting table in front of the wheel (2026-11-29: it replaced the walk-on floor mat): the felt layout
## with everyone's chip stacks, four betting consoles on its south rail (roulette.gd).
const ROU_TABLE := Vector3(0, 0, 0.6)      # centre of the table
const ROU_SIZE := Vector2(6.2, 1.5)
# Big Spin: upright wheel on the west wall south of the slots, facing east; 5 bet pads in front of it.
const SPIN := Vector3(-14.55, 2.0, 8.9)
const SPIN_R := 1.75
# Earl's bar: the counter along the east wall, open side to the west.
const BAR_X := 11.6
const BAR_Z0 := -4.6            # (longer since the Big Spin left the NE corner: room for PACIFICO)
const BAR_Z1 := 11.4
const BAR_H := 1.1
const BAR_D := 0.8
const EARL_X := 13.2
const SHELF_X := 14.6
const ORDER_Z0 := -4.0          # 11 order spots along the counter, then the bell, then the derby coasters
const ORDER_GAP := 0.95
const BELL_Z := 6.45
const COASTER_Z0 := 7.2
const COASTER_GAP := 0.72
const PATRON_X := 10.5          # where you stand to use the counter
# Craps pit (east end = the padded back wall), Dale's tray at the west end, the consoles on the north rail.
# (In THE BACK ROOM since 2026-12-03: its north half.)
const PIT := Vector3(-9.4, 0, 16.9)
const PIT_SIZE := Vector2(6.0, 3.0)
# Blackjack, dealt by Grandma.
const BJ := Vector3(-7.4, 0, 7.0)   # (east of where it was, so its six places stay clear of the Big Spin stand)
const BJ_R := 1.5
const RICK := Vector3(-2.9, 0, 13.3)   # (Uncle Rick minds the Back Room's door, inside it by the east wall)
# THE REC ROOM (casino/wing.gd): an annex behind the south wall, east of the stairs, through a wide open
# archway; the same closed walls and ceiling. Its five machines (casino/hilo.gd, balloon.gd, keno.gd,
# climb.gd, cross.gd): origin on the floor at the cabinet, facing into the room.
const WING_LO := Vector2(2.6, 12.4)       # interior x, z (the main room's south wall is z 12..12.4)
const WING_HI := Vector2(15.0, 28.4)
const ARCH_X0 := 4.5                      # the archway in the main room's south wall
const ARCH_X1 := 10.0
const ARCH_H := 3.0
const HILO := Vector3(3.0, 0, 15.8)       # west wall, facing east
const KENO := Vector3(3.0, 0, 21.2)
const CLIMB := Vector3(14.6, 0, 15.8)     # east wall, facing west
const CROSS := Vector3(14.6, 0, 21.2)
const BALLOON := Vector3(8.8, 0, 27.1)    # south wall, facing north (its stations in an arc in front)
# THE BACK ROOM (casino/back_room.gd): the annex behind the south wall WEST of the stairs, through a doorway.
const BACK_LO := Vector2(-15.0, 12.4)     # interior x, z
const BACK_HI := Vector2(-2.6, 30.4)
const BDOOR_X0 := -6.6                    # the doorway in the main room's south wall (between blackjack and the stairs)
const BDOOR_X1 := -3.0
const BDOOR_H := 3.0
## The Snail Derby's track (derby.gd): a raised table along x in the Back Room's south half; the snails run
## east to west (left to right as you face the far wall), the betting consoles on its north side.
const TRACK_Z := 26.0                     # the middle of the lanes
const TRACK_X0 := -4.4                    # the start (east end)
const TRACK_X1 := -13.4                   # the finish (west end)
const TRACK_H := 0.95

const CARPET := Color(0.42, 0.08, 0.16)
const CARPET_GOLD := Color(0.78, 0.6, 0.25)
const PANEL := Color(0.32, 0.2, 0.12)       # dark wood (planks)
const WALLPAPER := Color(0.2, 0.32, 0.27)
const FELT := Color(0.08, 0.42, 0.36)
const BRASS := Color(0.85, 0.65, 0.3)
const COUNTER := Color(0.55, 0.38, 0.22)


static func at(v: Vector3) -> Vector3:
	return C + v


static func inside(pos: Vector3) -> bool:
	var d := pos - C
	if d.y <= -3.0 or d.y >= 14.0:
		return false
	return (absf(d.x) < HALF.x + 0.5 and absf(d.z) < HALF.y + 0.5) or in_wing(pos) or in_back(pos)


## In the Rec Room (the annex through the archway).
static func in_wing(pos: Vector3) -> bool:
	var d := pos - C
	return d.x > WING_LO.x - 0.5 and d.x < WING_HI.x + 0.5 and d.z > WING_LO.y - 0.6 and d.z < WING_HI.y + 0.5 and d.y > -3.0 and d.y < 14.0


## In the Back Room (the annex through the doorway west of the stairs).
static func in_back(pos: Vector3) -> bool:
	var d := pos - C
	return d.x > BACK_LO.x - 0.5 and d.x < BACK_HI.x + 0.5 and d.z > BACK_LO.y - 0.6 and d.z < BACK_HI.y + 0.5 and d.y > -3.0 and d.y < 14.0


## The hard (player-only) walls round the whole casino, main room, Rec Room and Back Room (lobby.gd _hard_walls), world space.
static func wall_box() -> AABB:
	var lo := at(Vector3(-HALF.x - 0.4, -2.0, -HALF.y - 0.4))
	var hi := at(Vector3(HALF.x + 0.4, 0.0, maxf(WING_HI.y, BACK_HI.y) + 0.4))
	return AABB(lo, hi - lo)


static func on_door(pos: Vector3) -> bool:
	var d := pos - DOOR
	return absf(d.x) < DOOR_SIZE.x * 0.5 + 0.5 and d.z > -1.6 and d.z < 2.0 and d.y < 2.5


static func at_exit(pos: Vector3) -> bool:
	var d := pos - at(EXIT)
	return absf(d.x) < 1.6 and absf(d.z) < 1.3 and d.y > -0.5 and d.y < 2.0


static func slot_pos(i: int) -> Vector3:
	return at(Vector3(SLOT_X, 0, SLOT_Z0 + i * SLOT_GAP))


static func stool_pos(i: int) -> Vector3:
	return slot_pos(i) + Vector3(STOOL_DX, 0, 0)


static func order_z(i: int) -> float:
	return ORDER_Z0 + i * ORDER_GAP


static func coaster_z(i: int) -> float:
	return COASTER_Z0 + i * COASTER_GAP


## One swappable look per machine / table. Empty = the placeholder built from simple shapes (each game's
## _placeholder). Set a models/ path ("casino/slot_machine") to drop a bought model in: it is placed at the
## same origin (feet on the floor, facing the way the placeholder faces), and the game's gameplay parts
## (reels, buttons, mats, seats) are all offsets from that origin, so nothing else changes.
const MODELS := {"slot_machine": "", "roulette_wheel": "", "craps_table": "", "big_spin": "", "pachinko": "",
	"blackjack_table": "", "peg_drop": "", "bar_counter": "", "prize_cage": ""}


## The visual for one machine at xf (client only; null on the dedicated server). placeholder(root) builds the
## simple-shape look under root and may return a moving part (a wheel disc); a model returns its own root.
static func visual(parent: Node, kind: String, xf: Transform3D, placeholder: Callable) -> Node3D:
	if Net.dedicated:
		return null
	var root := Node3D.new()
	root.name = kind
	root.transform = xf
	parent.add_child(root)
	var mdl := str(MODELS.get(kind, ""))
	if mdl != "" and Models.exists(mdl):
		var n := Models.place(root, mdl, Vector3.ZERO)
		return n if n != null else root
	var part = placeholder.call(root)
	return part if part is Node3D else root


## A box that glows (neon tubes, bulbs, screens). Client only.
static func glow(parent: Node, size: Vector3, pos: Vector3, color: Color, energy := 2.0) -> MeshInstance3D:
	if Net.dedicated:
		return null
	var mi := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = size
	mi.mesh = bm
	mi.material_override = glow_mat(color, energy)
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	mi.position = pos
	parent.add_child(mi)
	return mi


static var _glows := {}
static func glow_mat(color: Color, energy := 2.0) -> StandardMaterial3D:
	var k := "%s/%.2f" % [color.to_html(), energy]
	if not _glows.has(k):
		var m := StandardMaterial3D.new()
		m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		m.albedo_color = color
		m.emission_enabled = true
		m.emission = color
		m.emission_energy_multiplier = energy
		_glows[k] = m
	return _glows[k]


## Neon text: an unshaded label bright enough to bloom.
static func neon(parent: Node, text: String, pos: Vector3, size: int, color: Color, yaw := 0.0) -> Label3D:
	var l := Build.label(parent, text, pos, size, Color(color.r * 1.5, color.g * 1.5, color.b * 1.5), false)
	l.rotation_degrees.y = yaw
	l.outline_size = 6
	l.outline_modulate = Color(color.r * 0.3, color.g * 0.3, color.b * 0.3)
	l.double_sided = false
	return l


## A simple standing character for the cast (visual only).
static func npc(parent: Node, look: String, pos: Vector3, yaw: float, anim := "idle", h := 1.6) -> Node3D:
	if Net.dedicated:
		return null
	var n := Build.model(parent, "characters/" + look, pos, Vector3(0, h, 0), yaw)
	if n != null:
		Models.play(n, anim)
	return n


# ------------------------------------------------------------------ the static room (every peer)

static func build(m: Node3D) -> void:
	_door(m)
	_room(m)
	_stairs(m)
	_bar(m)
	_slots(m)
	_roulette(m)
	_corners(m)
	load("res://scripts/lobby/casino/wing.gd").build(m)   # (THE REC ROOM)
	load("res://scripts/lobby/casino/back_room.gd").build(m)   # (THE BACK ROOM: craps and the Snail Derby)


## The cellar doors in the yard, with the neon marquee.
static func _door(m: Node3D) -> void:
	var d := DOOR
	# Slanted bulkhead doors (two leaves), a low concrete frame. Visual: you can walk onto them.
	Build.box(m, Vector3(DOOR_SIZE.x + 0.4, 0.35, DOOR_SIZE.y + 0.3), d + Vector3(0, 0.17, 0), Color(0.62, 0.62, 0.6), Vector3.ZERO, false)
	for sx in [-1.0, 1.0]:
		Build.box(m, Vector3(DOOR_SIZE.x * 0.5 - 0.05, 0.08, DOOR_SIZE.y), d + Vector3(sx * DOOR_SIZE.x * 0.25, 0.55, 0), Color(0.75, 0.2, 0.18), Vector3(-14, 0, 0), false)
	Build.box(m, Vector3(0.06, 0.1, DOOR_SIZE.y), d + Vector3(0, 0.6, 0), Color(0.3, 0.3, 0.32), Vector3(-14, 0, 0), false)
	Build.collider(m, Vector3(DOOR_SIZE.x + 0.4, 0.3, DOOR_SIZE.y + 0.3), d + Vector3(0, 0.15, 0))
	# Marquee on two poles behind the doors
	var mq := d + Vector3(0, 0, -1.3)
	for sx in [-1.6, 1.6]:
		Build.box(m, Vector3(0.12, 3.4, 0.12), mq + Vector3(sx, 1.7, 0), Color(0.15, 0.15, 0.17), Vector3.ZERO, false)
	Build.box(m, Vector3(3.6, 1.0, 0.2), mq + Vector3(0, 3.0, 0), Color(0.12, 0.08, 0.1), Vector3.ZERO, false)
	neon(m, "SMUCKO'S", mq + Vector3(0, 3.02, 0.12), 72, Color(1.0, 0.35, 0.7))
	for i in 14:   # chaser bulbs round the frame (animated by casino.gd on clients)
		var u := float(i) / 14.0
		var p := Vector3(-1.75 + u * 3.5, 3.48, 0.12) if i % 2 == 0 else Vector3(-1.75 + u * 3.5, 2.52, 0.12)
		var b := glow(m, Vector3(0.1, 0.1, 0.05), mq + p, Color(1, 0.85, 0.4), 3.0)
		if b != null:
			b.name = "Chaser%d" % i
	var arrow := neon(m, "v  DOWN HERE  v", mq + Vector3(0, 2.25, 0.12), 44, Color(0.5, 1.0, 0.9))
	arrow.name = "MarqueeArrow"


static func _room(m: Node3D) -> void:
	var c := C
	var hx := HALF.x
	var hz := HALF.y
	# Floor: burgundy carpet with a gold border, on a slab of "earth" so it reads as a basement box.
	Build.box(m, Vector3(hx * 2 + 0.8, 1.0, hz * 2 + 0.8), c + Vector3(0, -0.5, 0), CARPET)
	Build.box(m, Vector3(hx * 2 + 8.0, 0.4, hz * 2 + 8.0), c + Vector3(0, -1.25, 0), Color(0.3, 0.22, 0.16), Vector3.ZERO, false)
	for s in [-1.0, 1.0]:
		Build.box(m, Vector3(hx * 2 - 1.0, 0.012, 0.18), c + Vector3(0, 0.006, s * (hz - 0.8)), CARPET_GOLD, Vector3.ZERO, false)
		Build.box(m, Vector3(0.18, 0.012, hz * 2 - 1.6), c + Vector3(s * (hx - 0.6), 0.006, 0), CARPET_GOLD, Vector3.ZERO, false)
	if not Net.dedicated:   # a gold diamond pattern down the middle walkway
		for i in 9:
			Build.box(m, Vector3(0.35, 0.01, 0.35), c + Vector3(-7.5, 0.006, -9.0 + i * 2.2), CARPET_GOLD, Vector3(0, 45, 0), false)
			Build.box(m, Vector3(0.35, 0.01, 0.35), c + Vector3(7.5, 0.006, -9.0 + i * 2.2), CARPET_GOLD, Vector3(0, 45, 0), false)
	# Walls: wood panelling below, green wallpaper above, then dark plaster up to the ceiling.
	var t := 0.4
	for s in [-1.0, 1.0]:
		_xwall(m, Vector3(hx * 2 + t * 2, 1.1, t), c + Vector3(0, 0.55, s * (hz + t * 0.5)), PANEL)
		_xwall(m, Vector3(hx * 2 + t * 2, WALL_H - 1.1, t), c + Vector3(0, 1.1 + (WALL_H - 1.1) * 0.5, s * (hz + t * 0.5)), WALLPAPER)
		Build.box(m, Vector3(t, 1.1, hz * 2), c + Vector3(s * (hx + t * 0.5), 0.55, 0), PANEL)
		Build.box(m, Vector3(t, WALL_H - 1.1, hz * 2), c + Vector3(s * (hx + t * 0.5), 1.1 + (WALL_H - 1.1) * 0.5, 0), WALLPAPER)
		# a brass rail along the top of the panelling
		_xwall(m, Vector3(hx * 2, 0.06, 0.08), c + Vector3(0, 1.12, s * (hz - 0.02)), BRASS, false)
		Build.box(m, Vector3(0.08, 0.06, hz * 2), c + Vector3(s * (hx - 0.02), 1.12, 0), BRASS, Vector3.ZERO, false)
	# The upper walls and the ceiling: a closed box, solid (nothing gets thrown out, the camera's spring arm
	# stays in) and seen from inside only as dark plaster and a pressed-tin ceiling. The long walls overlap
	# the short ones at the corners, so there is no gap anywhere.
	var up := CEIL_H - WALL_H
	var upper := Color(0.16, 0.11, 0.12)
	for s in [-1.0, 1.0]:
		Build.box(m, Vector3(hx * 2 + t * 2, up + 0.2, t), c + Vector3(0, WALL_H + up * 0.5, s * (hz + t * 0.5)), upper)
		Build.box(m, Vector3(t, up + 0.2, hz * 2 + t * 2), c + Vector3(s * (hx + t * 0.5), WALL_H + up * 0.5, 0), upper)
		# a brass crown rail where the wallpaper ends
		Build.box(m, Vector3(hx * 2, 0.1, 0.1), c + Vector3(0, WALL_H, s * (hz - 0.03)), BRASS, Vector3.ZERO, false)
		Build.box(m, Vector3(0.1, 0.1, hz * 2), c + Vector3(s * (hx - 0.03), WALL_H, 0), BRASS, Vector3.ZERO, false)
	Build.box(m, Vector3(hx * 2 + t * 4, t, hz * 2 + t * 4), c + Vector3(0, CEIL_H + t * 0.5, 0), Color(0.1, 0.07, 0.08))
	if not Net.dedicated:   # pressed-tin ceiling tiles (a grid of brass-ish beams)
		for i in range(1, 10):
			Build.box(m, Vector3(0.12, 0.1, hz * 2), c + Vector3(-hx + i * hx * 0.2, CEIL_H - 0.05, 0), Color(0.3, 0.22, 0.14), Vector3.ZERO, false)
		for i in range(1, 8):
			Build.box(m, Vector3(hx * 2, 0.1, 0.12), c + Vector3(0, CEIL_H - 0.05, -hz + i * hz * 0.25), Color(0.3, 0.22, 0.14), Vector3.ZERO, false)
	# Hanging lamps on cables from an invisible rig (visual only), a ceiling fan over the wheel.
	if not Net.dedicated:
		for lp in [Vector3(-12.5, 0, 0), Vector3(-7.4, 0, 7), Vector3(0, 0, 1), Vector3(6.5, 0, -7.0), Vector3(10.5, 0, 0), Vector3(10.5, 0, 7),
				Vector3(-8.5, 0, -10), Vector3(-1, 0, -10), Vector3(-12.5, 0, -8.6)]:
			Build.box(m, Vector3(0.02, CEIL_H - 4.4, 0.02), c + lp + Vector3(0, (CEIL_H + 4.4) * 0.5, 0), Color(0.1, 0.1, 0.1), Vector3.ZERO, false)   # (cables to the ceiling)
			var shade := Build.cyl(m, 0.28, 0.22, c + lp + Vector3(0, 4.3, 0), Color(0.1, 0.3, 0.2), Vector3.ZERO, false)
			for gi in shade.find_children("*", "GeometryInstance3D", true, false):
				(gi as GeometryInstance3D).visibility_range_begin = 3.0   # never a lamp shade filling the camera
			glow(m, Vector3(0.32, 0.05, 0.32), c + lp + Vector3(0, 4.17, 0), Color(1, 0.85, 0.55), 2.5)
		var fan := Node3D.new()
		fan.name = "Fan"
		fan.position = c + WHEEL + Vector3(0, 4.4, 0)
		m.add_child(fan)
		Build.box(m, Vector3(0.03, CEIL_H - 4.4, 0.03), c + WHEEL + Vector3(0, (CEIL_H + 4.4) * 0.5, 0), Color(0.1, 0.1, 0.1), Vector3.ZERO, false)
		for k in 4:
			Build.box(fan, Vector3(1.6, 0.03, 0.25), Vector3(cos(k * PI / 2) * 0.8, 0, sin(k * PI / 2) * 0.8), PANEL, Vector3(0, -k * 90, 0), false)
		# Plants and lamps (Kenney furniture)
		for pl in [Vector3(-11.2, 0, 11.3), Vector3(-14.2, 0, -11.2), Vector3(3.0, 0, -11.2)]:
			Build.model(m, "furniture/pottedPlant", c + pl, Vector3(0, 1.3, 0))
	# Big painted sign on the south wall inside (seen as you come down the stairs: no, behind you) and the north wall
	neon(m, "SMUCKO'S", c + Vector3(-1.0, 2.75, -hz + 0.02), 120, Color(1.0, 0.35, 0.7))


## A wall piece along x. On the south wall it leaves the Rec Room's archway (ARCH_X0..ARCH_X1, up to ARCH_H) and
## the Back Room's doorway (BDOOR_X0..BDOOR_X1, up to BDOOR_H) open.
static func _xwall(m: Node3D, size: Vector3, pos: Vector3, col: Color, collide := true) -> void:
	var d := pos - C
	var bot := pos.y - size.y * 0.5
	var top := pos.y + size.y * 0.5
	var gaps := [[BDOOR_X0, BDOOR_X1, BDOOR_H], [ARCH_X0, ARCH_X1, ARCH_H]]
	if d.z < HALF.y - 0.5 or bot >= maxf(ARCH_H, BDOOR_H):
		Build.box(m, size, pos, col, Vector3.ZERO, collide)
		return
	var x := d.x - size.x * 0.5
	var x1 := d.x + size.x * 0.5
	for g in gaps:
		var g0: float = g[0]
		var g1: float = g[1]
		if g0 - x > 0.01:
			Build.box(m, Vector3(g0 - x, size.y, size.z), C + Vector3((x + g0) * 0.5, pos.y, d.z), col, Vector3.ZERO, collide)
		if top > float(g[2]):   # (over the opening)
			Build.box(m, Vector3(g1 - g0, top - float(g[2]), size.z), C + Vector3((g0 + g1) * 0.5, (float(g[2]) + top) * 0.5, d.z), col, Vector3.ZERO, collide)
		x = g1
	if x1 - x > 0.01:
		Build.box(m, Vector3(x1 - x, size.y, size.z), C + Vector3((x + x1) * 0.5, pos.y, d.z), col, Vector3.ZERO, collide)


static func _stairs(m: Node3D) -> void:
	var c := C
	var ln := RAMP_Z1 - RAMP_Z0
	var ramp := Build.ramp(m, RAMP_X * 2, ln, LANDING_Y, c + Vector3(0, LANDING_Y * 0.5 - 0.08, (RAMP_Z0 + RAMP_Z1) * 0.5), 180.0, PANEL)
	ramp.name = "Ramp"
	if not Net.dedicated:   # painted steps on the ramp (visual)
		var n := 8
		for i in n:
			var u := (i + 0.5) / n
			Build.box(m, Vector3(RAMP_X * 2 - 0.1, 0.02, 0.06), c + Vector3(0, LANDING_Y * u + 0.04, RAMP_Z0 + ln * u), BRASS, Vector3(-rad_to_deg(atan2(LANDING_Y, ln)), 0, 0), false)
	# Landing and the door to the yard
	Build.box(m, Vector3(RAMP_X * 2 + 1.0, LANDING_Y, HALF.y - RAMP_Z1), c + Vector3(0, LANDING_Y * 0.5, (RAMP_Z1 + HALF.y) * 0.5), PANEL)
	var slope := sqrt(ln * ln + LANDING_Y * LANDING_Y)
	for sx in [-1.0, 1.0]:   # brass hand rails on posts, and solid side walls under the ramp
		Build.box(m, Vector3(0.07, 0.07, slope), c + Vector3(sx * (RAMP_X + 0.05), LANDING_Y * 0.5 + 0.95, (RAMP_Z0 + RAMP_Z1) * 0.5), BRASS, Vector3(-rad_to_deg(atan2(LANDING_Y, ln)), 0, 0), false)
		for k in 4:
			var u := (k + 0.5) / 4.0
			Build.box(m, Vector3(0.05, 0.95, 0.05), c + Vector3(sx * (RAMP_X + 0.05), LANDING_Y * u + 0.47, RAMP_Z0 + ln * u), BRASS, Vector3.ZERO, false)
		Build.collider(m, Vector3(0.15, 1.2, ln), c + Vector3(sx * (RAMP_X + 0.1), LANDING_Y * 0.5 + 0.4, (RAMP_Z0 + RAMP_Z1) * 0.5))
	Build.box(m, Vector3(1.6, 2.4, 0.12), c + Vector3(0, LANDING_Y + 1.2, HALF.y - 0.05), Color(0.35, 0.16, 0.1), Vector3.ZERO, false)
	glow(m, Vector3(1.2, 0.25, 0.05), c + Vector3(0, LANDING_Y + 2.65, HALF.y - 0.1), Color(0.2, 1.0, 0.4), 2.5)
	var ex := Build.label(m, "EXIT", c + Vector3(0, LANDING_Y + 2.65, HALF.y - 0.14), 40, Color(0.05, 0.2, 0.05), false)
	ex.rotation_degrees.y = 180
	ex.outline_size = 0


static func _bar(m: Node3D) -> void:
	var c := C
	var ln := BAR_Z1 - BAR_Z0
	var zc := (BAR_Z0 + BAR_Z1) * 0.5
	# Counter: a solid front, a slick top (mugs and snails slide), a brass foot rail
	Build.box(m, Vector3(BAR_D, BAR_H - 0.06, ln), c + Vector3(BAR_X, (BAR_H - 0.06) * 0.5, zc), PANEL)
	var top := Build.box(m, Vector3(BAR_D + 0.2, 0.06, ln + 0.1), c + Vector3(BAR_X, BAR_H - 0.03, zc), COUNTER)
	top.name = "BarTop"
	if top is StaticBody3D:
		var pm := PhysicsMaterial.new()
		pm.friction = 0.05
		(top as StaticBody3D).physics_material_override = pm
		top.set_meta("slippery", true)
	Build.box(m, Vector3(0.06, 0.06, ln), c + Vector3(BAR_X - BAR_D * 0.5 - 0.25, 0.25, zc), BRASS, Vector3.ZERO, false)
	# Back shelf of glowing toy bottles (no labels, no brands)
	Build.box(m, Vector3(0.5, 2.2, ln - 2.0), c + Vector3(SHELF_X, 1.1, zc), PANEL)
	if not Net.dedicated:
		var cols := [Color(0.3, 1.0, 0.4), Color(1.0, 0.5, 0.2), Color(0.5, 0.6, 1.0), Color(1.0, 0.3, 0.6), Color(1.0, 0.9, 0.3)]
		for row in 2:
			for i in 16:
				var z := BAR_Z0 + 1.4 + i * ((ln - 2.8) / 15.0)
				var col: Color = cols[(i * 3 + row * 2) % cols.size()]
				var b := MeshInstance3D.new()
				var cm := CylinderMesh.new()
				cm.top_radius = 0.035
				cm.bottom_radius = 0.07
				cm.height = 0.3 + 0.08 * ((i + row) % 3)
				b.mesh = cm
				b.material_override = glow_mat(col, 1.2)
				b.position = c + Vector3(SHELF_X - 0.3, 1.25 + row * 0.6 + cm.height * 0.5, z)
				m.add_child(b)
			Build.box(m, Vector3(0.3, 0.04, ln - 2.0), c + Vector3(SHELF_X - 0.3, 1.23 + row * 0.6, zc), BRASS, Vector3.ZERO, false)
	neon(m, "EARL'S", c + Vector3(HALF.x - 0.05, 2.75, zc - 1.0), 110, Color(1.0, 0.75, 0.25), -90.0)
	# Order spots along the counter: stand at one and press use (drinks painted on the floor + a
	# little sign on the counter). The names come from bar.gd (DRINKS).
	# (built by bar.gd, which knows the menu)
	# Earl
	npc(m, "character-male-c", c + Vector3(EARL_X, 0, 2.0), -90.0)
	# A tip jar
	if not Net.dedicated:
		Build.cyl(m, 0.08, 0.18, c + Vector3(BAR_X + 0.2, BAR_H + 0.09, BELL_Z + 0.5), Color(0.75, 0.9, 1.0, 0.5), Vector3.ZERO, false)


static func _slots(m: Node3D) -> void:
	var c := C
	for i in SLOT_N:   # (the machines themselves are drawn by slots.gd: reels, lever and lights move)
		Build.collider(m, Vector3(0.8, 2.1, 1.05), slot_pos(i) + Vector3(0, 1.05, 0))
	# Jackpot counter above the row
	Build.box(m, Vector3(0.15, 0.7, SLOT_GAP * SLOT_N - 0.3), c + Vector3(-HALF.x + 0.08, 2.75, SLOT_MID), Color(0.08, 0.05, 0.1), Vector3.ZERO, false)
	neon(m, "ONE-ARMED BANDITS", c + Vector3(-HALF.x + 0.2, 2.95, SLOT_MID), 48, Color(1, 0.4, 0.3), 90.0)


## Placeholder slot machine, faces +X (the stool side), origin on the floor at the cabinet's centre.
## slots.gd puts its reels at (0.36, 1.5, -0.28..0.28) from here.
static func slot_look(root: Node3D, col: Color) -> void:
	Build.box(root, Vector3(0.8, 1.15, 1.05), Vector3(0, 0.575, 0), col.darkened(0.25), Vector3.ZERO, false)
	Build.box(root, Vector3(0.7, 0.75, 1.05), Vector3(-0.05, 1.5, 0), col, Vector3.ZERO, false)
	Build.box(root, Vector3(0.75, 0.2, 1.1), Vector3(-0.05, 1.95, 0), col.darkened(0.35), Vector3.ZERO, false)
	Build.box(root, Vector3(0.04, 0.42, 0.85), Vector3(0.33, 1.5, 0), Color(0.95, 0.95, 0.9), Vector3.ZERO, false)
	Build.box(root, Vector3(0.2, 0.08, 0.5), Vector3(0.45, 0.85, 0), Color(0.75, 0.75, 0.78), Vector3.ZERO, false)
	Build.cyl(root, 0.035, 0.6, Vector3(0.1, 1.55, -0.62), Color(0.8, 0.8, 0.85), Vector3.ZERO, false)
	glow(root, Vector3(0.12, 0.12, 0.12), Vector3(-0.05, 2.15, 0), Color(1, 0.3, 0.3), 2.5)
	Build.cyl(root, 0.25, 0.08, Vector3(STOOL_DX, 0.62, 0), Color(0.6, 0.1, 0.15), Vector3.ZERO, false)
	Build.cyl(root, 0.04, 0.6, Vector3(STOOL_DX, 0.3, 0), BRASS, Vector3.ZERO, false)


static func _roulette(m: Node3D) -> void:
	var c := C
	# The raised platform the wheel sits on (solid), with a brass edge
	Build.cyl(m, PLATFORM_R, PLATFORM_H, c + WHEEL + Vector3(0, PLATFORM_H * 0.5, 0), PANEL)
	Build.cyl(m, PLATFORM_R + 0.05, 0.06, c + WHEEL + Vector3(0, PLATFORM_H - 0.02, 0), BRASS, Vector3.ZERO, false)
	# The betting table and its consoles are built by roulette.gd (it knows the squares).


static func _corners(m: Node3D) -> void:
	var c := C
	# Karaoke stage: a low platform, a mic stand, a spotlight cone, a disco ball
	Build.box(m, STAGE_SIZE, c + STAGE + Vector3(0, STAGE_SIZE.y * 0.5, 0), Color(0.15, 0.12, 0.2))
	Build.box(m, Vector3(STAGE_SIZE.x + 0.1, 0.05, 0.08), c + STAGE + Vector3(0, STAGE_SIZE.y, STAGE_SIZE.z * 0.5), BRASS, Vector3.ZERO, false)
	Build.cyl(m, 0.03, 1.4, c + STAGE + Vector3(0, STAGE_SIZE.y + 0.7, 0.3), Color(0.2, 0.2, 0.22), Vector3.ZERO, false)
	Build.cyl(m, 0.06, 0.12, c + STAGE + Vector3(0, STAGE_SIZE.y + 1.45, 0.3), Color(0.1, 0.1, 0.1), Vector3.ZERO, false)
	if not Net.dedicated:
		var ball := MeshInstance3D.new()
		var sm := SphereMesh.new()
		sm.radius = 0.3
		sm.height = 0.6
		ball.mesh = sm
		ball.material_override = glow_mat(Color(0.85, 0.85, 0.95), 0.8)
		ball.position = c + STAGE + Vector3(0, 3.6, 0.6)
		ball.name = "DiscoBall"
		m.add_child(ball)
	neon(m, "KARAOKE", c + STAGE + Vector3(0, 1.55, -STAGE_SIZE.z * 0.5 + 0.05), 56, Color(0.4, 0.8, 1.0))
	# Prize cage: a wire cage (bars) with pegboards
	var cg := CAGE
	Build.box(m, Vector3(4.6, 0.05, 2.4), c + cg + Vector3(0, 0.03, 0), Color(0.3, 0.3, 0.32), Vector3.ZERO, false)
	for i in 12:
		Build.box(m, Vector3(0.03, 2.6, 0.03), c + cg + Vector3(-2.3 + i * 0.42, 1.3, 1.2), Color(0.7, 0.7, 0.72), Vector3.ZERO, false)
	Build.collider(m, Vector3(4.6, 2.6, 0.1), c + cg + Vector3(0, 1.3, 1.2))
	Build.box(m, Vector3(4.4, 1.8, 0.06), c + cg + Vector3(0, 1.5, -1.0), Color(0.78, 0.62, 0.42), Vector3.ZERO, false)
	neon(m, "PRIZES", c + cg + Vector3(0, 2.85, 1.25), 60, Color(1.0, 0.9, 0.3))
	# High Rollers board on the north wall (text filled by casino.gd)
	Build.box(m, Vector3(5.0, 2.4, 0.12), c + HIGH_ROLLERS + Vector3(0, 1.9, 0), Color(0.08, 0.1, 0.08), Vector3.ZERO, false)
	Build.box(m, Vector3(5.2, 2.6, 0.08), c + HIGH_ROLLERS + Vector3(0, 1.9, -0.04), BRASS, Vector3.ZERO, false)
	# The cast that stands around (more in each game's file)
	npc(m, "character-male-e", c + RICK, -120.0)   # (at the Back Room door, looking out at the floor)
	npc(m, "character-female-f", c + BJ + Vector3(0, 0, -BJ_R - 0.5), 0.0)
