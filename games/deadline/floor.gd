extends RefCounted
## DEADLINE: Floor 13 of SmuckCorp Tower. The layout as data, shared by every peer:
## - build() draws it and makes the colliders (runs in build_static, so it's the same everywhere);
## - the walk grid (1 m cells, walls as closed cell edges) is what the coworkers' flow field and the
##   bots' paths use (server).
##
## Coordinates: the floor is x -40..40, z -31..17 (north = -z). The core (x -24..24, z -17..17) is the
## original floor; round 4 (2026-12-03, "the level isn't large enough") added a west wing (ACCOUNTING, HUMAN
## RESOURCES), an east wing (SALES FLOOR, MAILROOM) and a north band (ARCHIVES, EXECUTIVE SUITE, SERVER
## ROOM). Beside the Cubicle Farm (x +-24..40, z -7..5) are two open light wells: the Farm's windows face them.
## The elevator cab sticks out of the south wall (x -2..2, z 17..21). Rooms, doors, windows and every buyable
## thing are listed below.

const Build = preload("res://scripts/build.gd")
const Models = preload("res://scripts/models.gd")
const Gunlook = preload("res://games/deadline/gunlook.gd")
const Seeded = preload("res://scripts/procgen/seeded.gd")

const X0 := -40
const Z0 := -31
const W := 80            # grid cells along x
const H := 52            # grid cells along z (48 for the floor + 4 for the elevator cab)
const LO := Vector2(-40, -31)   # the floor's bounds (wall_in, labs)
const HI := Vector2(40, 17)
const WALL_H := 2.6
const DEBRIS_D := 0.66      # how deep a debris heap is (it sticks out of the wall on both sides)
const CARPET := Color(0.26, 0.28, 0.31)        # (adult re-theme: a darker, clinical R&D floor)
const TILE := Color(0.62, 0.65, 0.63)
const OFFICE_WALL := Color(0.66, 0.69, 0.67)
const DOOR_COL := Color(0.45, 0.33, 0.24)
const STEEL := Color(0.62, 0.64, 0.68)

enum { FARM, BREAK, RECEPTION, RESTROOMS, COPY, IT, CONFERENCE, CORNER, CAB, ACCOUNTING, HR, ARCHIVES, EXEC, SERVER, SALES, MAIL }
const ROOMS := [   # name, x0, x1, z0, z1
	["CUBICLE FARM", -24, 24, -7, 5],
	["BREAK ROOM", -24, -12, 5, 17],
	["RECEPTION", -12, 12, 5, 17],
	["RESTROOMS", 12, 24, 5, 17],
	["PROTOTYPE LAB", 0, 12, -17, -7],
	["IT CLOSET", 12, 24, -17, -7],
	["CONFERENCE ROOM", -12, 0, -17, -7],
	["CORNER OFFICE", -24, -12, -17, -7],
	["ELEVATOR", -2, 2, 17, 21],
	# round 4: the wings and the north band
	["PHARMACY", -40, -24, -17, -7],
	["QUARANTINE", -40, -24, 5, 17],
	["SPECIMEN VAULT", -40, -12, -31, -17],
	["EXECUTIVE SUITE", -12, 12, -31, -17],
	["SERVER ROOM", 12, 24, -31, -17],
	["SALES FLOOR", 24, 40, -31, -7],
	["MAILROOM", 24, 40, 5, 17],
]
## Short names for door signs (where a door leads)
const SHORT := {"CUBICLE FARM": "FARM", "CONFERENCE ROOM": "CONFERENCE", "CORNER OFFICE": "CORNER OFFICE", "QUARANTINE": "HR",
	"EXECUTIVE SUITE": "EXEC SUITE"}

## name, price, room a, room b, wall axis ("z" = the wall runs along x at constant z), wall coord, gap from, gap to
## [, "debris"] (CoD's debris: a heap of office junk to clear instead of a door; the same rules)
## The progression from the Farm (CoD): $750 next door, $1000 a room further, $1250-1500 for the wings and the band.
const DOORS := [
	["CONFERENCE ROOM", 1000, FARM, CONFERENCE, "z", -7, -7, -5],
	["PROTOTYPE LAB", 1000, FARM, COPY, "z", -7, 5, 7],
	["CORNER OFFICE", 1250, CONFERENCE, CORNER, "x", -12, -13, -11],
	["IT CLOSET", 1250, COPY, IT, "x", 12, -13, -11],
	["BREAK ROOM", 750, FARM, BREAK, "z", 5, -19, -17],
	["RECEPTION", 750, FARM, RECEPTION, "z", 5, -1, 1],
	["RESTROOMS", 750, RECEPTION, RESTROOMS, "x", 12, 10, 12],
	# round 4
	["PHARMACY", 1250, CORNER, ACCOUNTING, "x", -24, -13, -11, "debris"],
	["QUARANTINE", 1000, BREAK, HR, "x", -24, 10, 12],
	["SPECIMEN VAULT", 1000, ACCOUNTING, ARCHIVES, "z", -17, -33, -31],
	["SPECIMEN VAULT", 1250, CORNER, ARCHIVES, "z", -17, -19, -17, "debris"],
	["EXECUTIVE SUITE", 1500, CONFERENCE, EXEC, "z", -17, -4, -2],
	["EXECUTIVE SUITE", 1500, COPY, EXEC, "z", -17, 2, 4],
	["EXECUTIVE SUITE", 1250, ARCHIVES, EXEC, "x", -12, -25, -23, "debris"],
	["SERVER ROOM", 1250, IT, SERVER, "z", -17, 16, 18],
	["SERVER ROOM", 1250, EXEC, SERVER, "x", 12, -25, -23],
	["SALES FLOOR", 1250, SERVER, SALES, "x", 24, -25, -23, "debris"],
	["SALES FLOOR", 1250, IT, SALES, "x", 24, -10, -8],
	["MAILROOM", 1000, RESTROOMS, MAIL, "x", 24, 14, 16],
]
const ELEVATOR_DOOR := ["ELEVATOR", 0, RECEPTION, CAB, "z", 17, -2, 2]

## Interior walls (full lines; door gaps are closed edges that open with the door).
const WALLS := [
	["z", -7, -24, 24], ["z", 5, -24, 24],
	["x", -12, -17, -7], ["x", 0, -17, -7], ["x", 12, -17, -7],
	["x", -12, 5, 17], ["x", 12, 5, 17],
	["x", -2, 17, 21], ["x", 2, 17, 21], ["z", 21, -2, 2],
	# round 4: the old outer walls that are inside now, and the new rooms' walls
	["z", -17, -40, 24],
	["x", -24, -17, -7], ["x", -24, 5, 17], ["x", 24, -31, -7], ["x", 24, 5, 17],
	["x", -12, -31, -17], ["x", 12, -31, -17],
]
const OUTER := [["z", -31, -40, 40], ["z", 17, -40, 40], ["x", -40, -31, -7], ["x", -40, 5, 17], ["x", 40, -31, -7], ["x", 40, 5, 17],
	# the two light wells beside the Cubicle Farm
	["z", -7, -40, -24], ["z", 5, -40, -24], ["x", -24, -7, 5],
	["z", -7, 24, 40], ["z", 5, 24, 40], ["x", 24, -7, 5]]

## Boarded windows: room, wall axis, wall coord, centre along the wall[, outward sign]. Coworkers climb in
## through these. Outward is away from the middle (the sign of the wall coord) unless given: the light-well
## walls face back toward it.
const WINDOWS := [
	[FARM, "x", -24, -4], [FARM, "x", -24, 2], [FARM, "x", 24, -4], [FARM, "x", 24, 2],
	[BREAK, "z", 17, -15],
	[ACCOUNTING, "x", -40, -12], [ACCOUNTING, "z", -7, -32, 1],
	[HR, "x", -40, 11], [HR, "z", 5, -32, -1],
	[ARCHIVES, "z", -31, -34], [ARCHIVES, "z", -31, -18], [ARCHIVES, "x", -40, -24],
	[EXEC, "z", -31, -6], [EXEC, "z", -31, 6],
	[SERVER, "z", -31, 18],
	[SALES, "x", 40, -26], [SALES, "x", 40, -14], [SALES, "z", -31, 32], [SALES, "z", -7, 32, 1],
	[MAIL, "x", 40, 11], [MAIL, "z", 17, 32], [MAIL, "z", 5, 32, -1],
]
const BOARDS := 5
## Ceiling vents (coworkers drop in) and the stairwell door: room, x, z. (Round 4: the Copy Room, the
## Conference Room and the Corner Office lost their windows to the north band: a vent each instead.)
const VENTS := [[BREAK, -15.5, 15.5], [RESTROOMS, 21.5, 15.5], [IT, 15.5, -9.5], [RESTROOMS, 14.5, 6.5],
	[COPY, 2.5, -9.5], [CONFERENCE, -10.5, -8.5], [CORNER, -22.5, -8.5]]
const STAIRS := [RECEPTION, 8.0, 16.2]

## Blocked cells (furniture you can't walk through): x0, x1, z0, z1 (whole metres)
const BLOCKS := [
	# cubicle islands (the training loop)
	[-12, -8, -4, -2], [-2, 2, -4, -2], [8, 12, -4, -2], [-12, -8, 1, 3], [-2, 2, 1, 3], [8, 12, 1, 3],
	[-9, -3, -13, -11],      # conference table
	[7, 10, -17, -15],       # the Big Copier
	[19, 23, -11, -10], [19, 23, -15, -14],   # server racks
	[-20, -16, -13, -11],    # the boss's desk
	[-24, -22, 13, 16],      # break-room counter
	[-3, 3, 9, 10],          # reception desk
	[22, 24, 9, 13],         # restroom stalls
	# round 4 (the first six of CUBES are cubicle islands too: the Sales Floor's training loops)
]
## Cubicle islands (low partitions with desks: you can't walk through, coworkers path round them)
const CUBES := [[28, 31, -27, -24], [33, 36, -27, -24], [28, 31, -15, -12], [33, 36, -15, -12],
	[-36, -32, -14, -12], [-30, -26, -14, -12], [-36, -33, 10, 12], [-30, -27, 10, 12]]
## Tall furniture (shelves, racks, tables): x0, x1, z0, z1, height, colour
const TALL := [
	[-36, -30, -27, -26, 2.2, Color(0.5, 0.4, 0.3)], [-36, -30, -22, -21, 2.2, Color(0.5, 0.4, 0.3)],    # archive shelves
	[-26, -18, -27, -26, 2.2, Color(0.5, 0.4, 0.3)], [-26, -18, -22, -21, 2.2, Color(0.5, 0.4, 0.3)],
	[-4, 4, -26, -24, 0.8, Color(0.3, 0.2, 0.14)],                                                          # the boardroom table
	[14, 22, -28, -27, 2.1, Color(0.15, 0.16, 0.2)], [14, 22, -24, -23, 2.1, Color(0.15, 0.16, 0.2)],     # server racks
	[29, 35, 9, 11, 0.95, Color(0.6, 0.55, 0.45)],                                                           # mail sorting table
]

## Things to buy. Wall weapons: weapon, room, x, z, yaw (facing into the room)
const WALLBUYS := [
	["KR-45 SMG", FARM, -15.0, -6.75, 0.0],
	["BR-3 BURST", FARM, 15.0, -6.75, 0.0],
	["FRAG GRENADES", RECEPTION, -11.75, 8.0, 90.0],
	["MACHETE", CORNER, -23.75, -9.5, 90.0],
	["12G PUMP", BREAK, -14.5, 5.25, 0.0],
	# round 4: the wings sell guns too (CoD has the same wall gun in several places)
	["DMR-14 MARKSMAN", HR, -30.0, 16.75, 180.0],
	["AR-7 RIFLE", EXEC, -10.0, -30.75, 0.0],
	["MK-40 LMG", SALES, 39.75, -20.0, -90.0],
	["KR-45 SMG", MAIL, 39.75, 14.0, -90.0],
	["FRAG GRENADES", ACCOUNTING, -39.75, -9.0, 90.0],
]
## Perk machines (break-room snacks): perk, room, x, z, yaw
const PERKS := [
	["BULWARK BITTERS", BREAK, -23.3, 7.5, 90.0],
	["TRIGGER TONIC", BREAK, -23.0, 14.5, 90.0],
	["LAZARUS PILLS", BREAK, -12.7, 9.0, -90.0],
	["SHOCKWAVE SCHNAPPS", BREAK, -18.5, 16.6, 180.0],
	["PACKHORSE PORTER", IT, 14.5, -16.5, 0.0],
	["QUICKDRAW RYE", RESTROOMS, 16.5, 16.3, 180.0],
	["ADRENAL SHOT", CONFERENCE, -0.7, -9.5, -90.0],
]
const PERK_SHORT := {"BULWARK BITTERS": "TAKE 5 HITS", "TRIGGER TONIC": "SHOOT 30% FASTER", "LAZARUS PILLS": "REVIVE 2X FASTER",
	"SHOCKWAVE SCHNAPPS": "SHOCKWAVE WHEN DOWN", "PACKHORSE PORTER": "CARRY 3 GUNS", "QUICKDRAW RYE": "RELOAD 2X FASTER",
	"ADRENAL SHOT": "RUN FASTER"}
const GUN_SHORT := {"KR-45 SMG": "SMG, FULL AUTO", "BR-3 BURST": "3-ROUND BURST", "FRAG GRENADES": "4 GRENADES",
	"MACHETE": "1-HIT SWING", "12G PUMP": "PUMP SHOTGUN", "AR-7 RIFLE": "ASSAULT RIFLE", "DMR-14 MARKSMAN": "MARKSMAN, PIERCES",
	"MK-40 LMG": "100-ROUND LMG"}
const TRAP_SHORT := ["SOAKS THE FLOOR", "GAS CLOUD", "OPENS THE SHAFT"]


## Perk machine colours (the HUD's perk icons use the same ones)
const PERK_COL := {"BULWARK BITTERS": Color(0.62, 0.1, 0.08), "TRIGGER TONIC": Color(0.88, 0.58, 0.12), "LAZARUS PILLS": Color(0.25, 0.7, 0.4),
	"SHOCKWAVE SCHNAPPS": Color(0.2, 0.45, 0.88), "PACKHORSE PORTER": Color(0.38, 0.24, 0.13), "QUICKDRAW RYE": Color(0.1, 0.62, 0.62),
	"ADRENAL SHOT": Color(0.58, 0.25, 0.8)}
const BREAKER := Vector2(23.6, -12.5)
const COPIER := Vector2(8.5, -14.3)          # where you stand to use it
const BOX_SPOTS := [[CONFERENCE, -10.5, -15.8], [CORNER, -14.0, -15.8], [BREAK, -16.5, 7.0], [RESTROOMS, 19.5, 7.2],
	[ARCHIVES, -26.0, -29.8], [EXEC, 0.0, -29.8], [SALES, 28.0, -29.8], [HR, -37.0, 6.2]]
## Traps: name, room, panel x, z, zone centre x, z, zone radius
const TRAPS := [
	["DECON SHOWERS", FARM, 23.65, -0.5, 0.0, -1.0, 0.0],
	["NERVE GAS", BREAK, -21.0, 12.4, -18.0, 5.0, 2.6],
	["SHAFT DOORS", RECEPTION, -9.5, 16.6, -7.0, 15.9, 0.0],
]
const SHAFT_LO := Vector2(-8.4, 14.9)
const SHAFT_HI := Vector2(-5.6, 17.0)
const PA_MIC := Vector2(0.0, 10.6)
const CAB_LO := Vector2(-1.8, 17.2)
const CAB_HI := Vector2(1.8, 20.8)
const BALCONY_Y := 5.0
const BALCONY_LO := Vector2(-9.0, -7.0)
const BALCONY_HI := Vector2(9.0, -4.0)
const SECURITY := Vector3(0.0, 0.0, 26.0)    # the security office the riders watch from (outside the floor)
const LOBBY := Vector3(4.0, 1.0, 13.0)       # where the shaft drops you back in
const START := Vector3(0.0, 1.0, -0.5)       # the Cubicle Farm, between the cubicle rows

## Throwable office junk: name, model, size, mass, room, x, z
const JUNK := [
	["Monitor", "furniture/computerScreen", Vector3(0.55, 0.4, 0.2), 5.0, FARM, -10.0, -1.5],
	["Monitor", "furniture/computerScreen", Vector3(0.55, 0.4, 0.2), 5.0, FARM, 0.5, -1.4],
	["Monitor", "furniture/computerScreen", Vector3(0.55, 0.4, 0.2), 5.0, FARM, 10.0, 0.0],
	["Desk chair", "furniture/chairDesk", Vector3(0.6, 0.9, 0.6), 10.0, FARM, -14.0, 0.0],
	["Desk chair", "furniture/chairDesk", Vector3(0.6, 0.9, 0.6), 10.0, FARM, 5.0, -5.5],
	["Desk chair", "furniture/chairDesk", Vector3(0.6, 0.9, 0.6), 10.0, FARM, 14.0, 4.0],
	["Potted plant", "furniture/pottedPlant", Vector3(0.45, 0.8, 0.45), 6.0, FARM, -22.5, -6.0],
	["Potted plant", "furniture/pottedPlant", Vector3(0.45, 0.8, 0.45), 6.0, FARM, 22.5, 4.0],
	["Water-cooler jug", "", Vector3(0.36, 0.5, 0.36), 18.0, FARM, -20.0, 4.0],
	["Trash can", "furniture/trashcan", Vector3(0.4, 0.5, 0.4), 4.0, FARM, 4.0, 0.0],
	["Stapler", "", Vector3(0.3, 0.12, 0.1), 0.8, FARM, -6.0, -0.5],
	["Keyboard", "", Vector3(0.5, 0.05, 0.18), 1.2, FARM, 7.0, -0.8],
	["Box of files", "furniture/cardboardBoxClosed", Vector3(0.5, 0.4, 0.4), 6.0, FARM, 18.0, -5.0],
	["Coffee pot", "", Vector3(0.2, 0.3, 0.2), 2.0, BREAK, -22.0, 9.0],
	["Fridge", "furniture/kitchenFridge", Vector3(0.8, 1.7, 0.8), 60.0, BREAK, -14.5, 12.5],
	["Desk chair", "furniture/chairDesk", Vector3(0.6, 0.9, 0.6), 10.0, BREAK, -18.0, 10.0],
	["Potted plant", "furniture/pottedPlant", Vector3(0.45, 0.8, 0.45), 6.0, RECEPTION, -10.5, 15.5],
	["Desk chair", "furniture/chairDesk", Vector3(0.6, 0.9, 0.6), 10.0, RECEPTION, 0.0, 11.5],
	["Monitor", "furniture/computerScreen", Vector3(0.55, 0.4, 0.2), 5.0, RECEPTION, 2.0, 8.3],
	["Paper ream", "", Vector3(0.3, 0.12, 0.22), 2.5, COPY, 3.0, -12.0],
	["Paper ream", "", Vector3(0.3, 0.12, 0.22), 2.5, COPY, 4.0, -9.0],
	["Paper ream", "", Vector3(0.3, 0.12, 0.22), 2.5, COPY, 10.0, -9.0],
	["Desk chair", "furniture/chairDesk", Vector3(0.6, 0.9, 0.6), 10.0, CONFERENCE, -6.0, -9.5],
	["Desk chair", "furniture/chairDesk", Vector3(0.6, 0.9, 0.6), 10.0, CONFERENCE, -6.0, -14.5],
	["Desk chair", "furniture/chairDesk", Vector3(0.6, 0.9, 0.6), 10.0, CONFERENCE, -2.0, -12.0],
	["Trophy", "", Vector3(0.2, 0.4, 0.2), 3.0, CORNER, -22.5, -15.5],
	["Monitor", "furniture/computerScreen", Vector3(0.55, 0.4, 0.2), 5.0, IT, 17.0, -12.5],
	["Box of cables", "furniture/cardboardBoxOpen", Vector3(0.5, 0.4, 0.4), 5.0, IT, 22.0, -8.5],
	["Plunger", "", Vector3(0.15, 0.6, 0.15), 1.5, RESTROOMS, 16.0, 12.0],
	["Trash can", "furniture/trashcan", Vector3(0.4, 0.5, 0.4), 4.0, RESTROOMS, 18.0, 15.0],
	# round 4 rooms
	["Desk chair", "furniture/chairDesk", Vector3(0.6, 0.9, 0.6), 10.0, ACCOUNTING, -31.0, -10.0],
	["Box of files", "furniture/cardboardBoxClosed", Vector3(0.5, 0.4, 0.4), 6.0, ARCHIVES, -28.0, -24.0],
	["Monitor", "furniture/computerScreen", Vector3(0.55, 0.4, 0.2), 5.0, SALES, 32.0, -20.0],
	["Desk chair", "furniture/chairDesk", Vector3(0.6, 0.9, 0.6), 10.0, SALES, 26.5, -10.0],
	["Potted plant", "furniture/pottedPlant", Vector3(0.45, 0.8, 0.45), 6.0, EXEC, 10.5, -19.0],
	["Trash can", "furniture/trashcan", Vector3(0.4, 0.5, 0.4), 4.0, HR, -26.0, 7.0],
]


# ------------------------------------------------------------------ grid

static func cell_at(x: float, z: float) -> int:
	var i := int(floor(x - X0))
	var j := int(floor(z - Z0))
	if i < 0 or j < 0 or i >= W or j >= H:
		return -1
	return j * W + i


static func center(c: int) -> Vector2:
	return Vector2(X0 + (c % W) + 0.5, Z0 + (c / W) + 0.5)


static func room_at(x: float, z: float) -> int:
	for r in ROOMS.size():
		var R: Array = ROOMS[r]
		if x >= R[1] and x <= R[2] and z >= R[3] and z <= R[4]:
			return r
	return -1


static func room_center(r: int) -> Vector2:
	var R: Array = ROOMS[r]
	return Vector2((R[1] + R[2]) * 0.5, (R[3] + R[4]) * 0.5)


static func door_center(d: Array) -> Vector2:
	var mid := (float(d[6]) + float(d[7])) * 0.5
	return Vector2(float(d[5]), mid) if d[4] == "x" else Vector2(mid, float(d[5]))


## Window geometry: [wall point, outward normal, along-wall direction]
static func window_geo(w: int) -> Array:
	var wd: Array = WINDOWS[w]
	var c: float = float(wd[2])
	var a: float = float(wd[3])
	var sg: float = float(wd[4]) if wd.size() > 4 else signf(c)
	if wd[1] == "x":
		return [Vector2(c, a), Vector2(sg, 0), Vector2(0, 1)]
	return [Vector2(a, c), Vector2(0, sg), Vector2(1, 0)]


## Every cell furniture blocks (BLOCKS, CUBES, TALL): [x0, x1, z0, z1]
static func blocks() -> Array:
	var out: Array = BLOCKS.duplicate()
	for b in CUBES + TALL:
		out.append([b[0], b[1], b[2], b[3]])
	return out


## The room on the far side of door d from the side whose outward normal is `sgn` along its axis (the BUY
## plate on that side opens into it).
static func door_far_room(d: Array, sgn: float) -> int:
	var c := door_center(d)
	var a := room_center(int(d[2]))
	var a_side := signf(a.y - c.y) if d[4] == "z" else signf(a.x - c.x)
	return int(d[3]) if a_side == sgn else int(d[2])


static func short_name(r: int) -> String:
	var nm: String = ROOMS[r][0]
	return str(SHORT.get(nm, nm))


# ------------------------------------------------------------------ door costs + the seeded layout picks

## What it costs in doors to reach each room from `from` (Dijkstra over DOORS' prices; a chip-in door counts
## its whole price; two doors into one room: the cheaper path). Doors priced over `max_door` are left out
## (max_door 1250 = "without a $1500 door"). -1 = can't be reached. Indexed like ROOMS.
static func door_costs(from := FARM, max_door := 1 << 30) -> Array:
	var cost: Array = []
	cost.resize(ROOMS.size())
	cost.fill(-1)
	cost[from] = 0
	var done: Array = []
	done.resize(ROOMS.size())
	done.fill(false)
	while true:
		var u := -1
		for r in ROOMS.size():
			if not done[r] and int(cost[r]) >= 0 and (u < 0 or int(cost[r]) < int(cost[u])):
				u = r
		if u < 0:
			break
		done[u] = true
		for d in DOORS:
			if int(d[1]) > max_door:
				continue
			var v := int(d[3]) if int(d[2]) == u else (int(d[2]) if int(d[3]) == u else -1)
			if v < 0 or done[v]:
				continue
			var c := int(cost[u]) + int(d[1])
			if int(cost[v]) < 0 or c < int(cost[v]):
				cost[v] = c
	return cost


## CoD: the box starts at one of a few spots near the start. Ours: BOX_SPOTS in a room other than the Farm
## that $1250 of doors or less opens (today CONFERENCE $1000 and the BREAK ROOM $750).
const BOX_START_MAX := 1250
static func box_start_spots() -> Array:
	var cost := door_costs()
	var out: Array = []
	for i in BOX_SPOTS.size():
		var r := int(BOX_SPOTS[i][0])
		if r != FARM and int(cost[r]) >= 0 and int(cost[r]) <= BOX_START_MAX:
			out.append(i)
	return out


## The box's first spot for a level seed: 0 (CONFERENCE) on seed 0, as before; else one of box_start_spots().
static func box_start(s: int) -> int:
	if s <= 0:
		return 0
	var el := box_start_spots()
	return int(Seeded.new(s, ["deadline_box"]).pick(el)) if not el.is_empty() else 0


## Perk machine shuffle (Der Eisendrache, BO3: the machines swap places every game). ON by default (the owner,
## 2026-12-05). --deadline-perks=fixed / DEADLINE_PERKS=fixed on the server keeps the classic spots (=shuffle forces
## it on). Only the names move: the 7 machine spots stay, so no snack ends up behind a door a spot didn't have.
const PERK_SHUFFLE := true
const PERK_CORE := ["BULWARK BITTERS", "TRIGGER TONIC"]   # Juggernog / Double Tap: one of them within $1000 of doors
const PERK_CORE_MAX := 1000
const PERK_TRIES := 20


## The classic perk names in PERKS order.
static func classic_perks() -> Array:
	var out: Array = []
	for pk in PERKS:
		out.append(str(pk[0]))
	return out


## The perk name at each PERKS position for a seed: seed 0 or shuffle off = classic. Generate, validate,
## reroll (PERK_TRIES), then the classic order. Returns [names, attempts used (0 = classic)].
static func perk_order(s: int, shuffle: bool) -> Array:
	var classic := classic_perks()
	if s <= 0 or not shuffle:
		return [classic, 0]
	for a in PERK_TRIES:
		var names: Array = Seeded.new(s, ["deadline_perks", a]).shuffled(classic)
		if perk_order_ok(names) == "":
			return [names, a + 1]
	return [classic, 0]


## The shuffle's validator: "" if fine, else why not. DONUT or ESPRESSO stands in a room within $1000 of
## doors from the Farm, every perk can be reached, and no perk needs a $1500 door (without one: same cost).
static func perk_order_ok(names: Array) -> String:
	if names.size() != PERKS.size():
		return "size"
	var cost := door_costs()
	var cheap := door_costs(FARM, 1499)
	var core := false
	for i in names.size():
		var r := int(PERKS[i][1])
		if int(cost[r]) < 0:
			return "%s unreachable" % names[i]
		if int(cheap[r]) != int(cost[r]):
			return "%s behind a $1500 door" % names[i]
		if PERK_CORE.has(names[i]) and int(cost[r]) <= PERK_CORE_MAX:
			core = true
	return "" if core else "no BULWARK BITTERS / TRIGGER TONIC within $%d" % PERK_CORE_MAX


## Every peer: restyle the snack machines (out.perks from build()) for these names: colour + the panel.
static func style_perks(machines: Array, names: Array) -> void:
	for i in mini(machines.size(), names.size()):
		var mach: Node3D = machines[i]
		if not is_instance_valid(mach):
			continue
		for c in mach.get_children():
			if c is MeshInstance3D and c.get_meta("perk_body", false):
				(c as MeshInstance3D).material_override = Build.mat(PERK_COL[names[i]])
		var wl = mach.get_meta("panel") if mach.has_meta("panel") else null
		if wl is Label3D:
			(wl as Label3D).text = str(PERK_SHORT.get(names[i], ""))


# ------------------------------------------------------------------ building (every peer)

## Returns the nodes the mode toggles later: {"doors": [StaticBody3D...], "elevator": StaticBody3D,
## "boards": [[plank nodes] per window], "lights": {...}}
static func build(m: Node3D) -> Dictionary:
	var out := {"doors": [], "boards": [], "elevator": null}
	# floor slab (carpet in the work rooms, tiles in the break room / restrooms / reception)
	# one slab per room (the light wells beside the Farm have no floor: it's 13 floors down)
	for r in ROOMS.size():
		if r == CAB:
			continue
		var R0: Array = ROOMS[r]
		var sl: Node3D = Build.box(m, Vector3(R0[2] - R0[1], 0.4, R0[4] - R0[3]), Vector3((R0[1] + R0[2]) * 0.5, -0.2, (R0[3] + R0[4]) * 0.5), CARPET)
		out["floors"] = out.get("floors", []) + [sl]
		if r == FARM:
			out["floor"] = sl
	if not Net.dedicated:
		for r in [BREAK, RESTROOMS, RECEPTION, MAIL]:
			var R: Array = ROOMS[r]
			Build.box(m, Vector3(R[2] - R[1] - 0.1, 0.02, R[4] - R[3] - 0.1), Vector3((R[1] + R[2]) * 0.5, 0.01, (R[3] + R[4]) * 0.5), TILE, Vector3.ZERO, false)
	Build.box(m, Vector3(4, 0.4, 4), Vector3(0, -0.2, 19), STEEL)       # elevator cab floor
	Build.box(m, Vector3(14, 0.4, 8), Vector3(0, -0.2, 26), CARPET)    # security office floor
	_security_office(m)
	# walls with their door / window gaps cut out
	for wl in WALLS:
		_wall_line(m, wl, _gaps_for(wl), OFFICE_WALL, WALL_H)
	for wl in OUTER:
		_wall_line(m, wl, _gaps_for(wl), Color(0.7, 0.74, 0.8), WALL_H + 0.6)
	# an invisible player-only lid over every inside wall up to 4.9 m: from a desk top (1.25 m) a jump or a
	# REPLY-ALL blast cleared the 2.6 m walls into rooms that were still locked (a deadline_shift bot ended
	# up in the Restrooms and could never reach the elevator)
	for wl in WALLS:
		var a: float = float(wl[2])
		var b: float = float(wl[3])
		var c: float = float(wl[1])
		var hgt := 4.9 - (WALL_H - 0.2)
		var y := WALL_H - 0.2 + hgt * 0.5
		if wl[0] == "z":
			Build.barrier(m, Vector3(b - a + 0.3, hgt, 0.3), Vector3((a + b) * 0.5, y, c))
		else:
			Build.barrier(m, Vector3(0.3, hgt, b - a + 0.3), Vector3(c, y, (a + b) * 0.5))
	# doors
	for d in DOORS.size():
		out.doors.append(_door(m, DOORS[d]))
	out.elevator = _door(m, ELEVATOR_DOOR, STEEL)
	# windows: sill, header, a player-only barrier and 5 boards each
	for w in WINDOWS.size():
		out.boards.append(_window(m, w))
	# stairwell door (coworkers walk out of it; players can't go in)
	var st := Vector3(STAIRS[1], 0, 17.0)
	Build.box(m, Vector3(2.0, WALL_H, 0.12), st + Vector3(0, WALL_H * 0.5, 0.12), Color(0.55, 0.15, 0.12))
	Build.barrier(m, Vector3(2.2, 3.0, 0.4), st + Vector3(0, 1.5, -0.1))
	if not Net.dedicated:
		Build.label(m, "STAIRS", st + Vector3(0, 2.25, -0.1), 40, Color(0.95, 0.9, 0.8), false).rotation_degrees.y = 180
	# the elevator shaft (the trap): steel doors in the south wall
	out["shaft"] = Build.box(m, Vector3(2.6, WALL_H, 0.1), Vector3(-7.0, WALL_H * 0.5, 16.88), STEEL, Vector3.ZERO, false)
	if not Net.dedicated:
		Build.box(m, Vector3(2.6, 0.02, 2.0), Vector3(-7.0, 0.012, 16.0), Color(0.9, 0.75, 0.1), Vector3.ZERO, false)
		Build.label(m, "OUT OF ORDER", Vector3(-7.0, 2.35, 16.8), 34, Color(1, 0.85, 0.3), false).rotation_degrees.y = 180
	out["perks"] = _furniture(m)
	_balcony(m)
	_outside(m)
	if not Net.dedicated:
		out["ceil"] = _ceilings(m)
	return out


const FARM_CEIL := 7.0          # the Cubicle Farm is the atrium (the balcony at BALCONY_Y hangs in it)
const CEIL_COL := Color(0.42, 0.43, 0.42)


## How high a room's ceiling is (the camera stays under it: game.gd cam_bounds).
static func ceiling_y(r: int) -> float:
	return FARM_CEIL if r == FARM else WALL_H


## Third person (2026-12-05): ceilings over every room and the Farm's tall upper walls, so the floor reads as
## an inside from shoulder height. Looks only (no colliders); one-sided, facing in, so a view from above
## (the pre-game fly-over, --cam overviews) looks through them; game.gd hides the lot when the camera is
## high. They block the sun (shadows both sides): the rooms are lit by their ceiling lamps (game.gd _lights).
static func _ceilings(m: Node3D) -> Node3D:
	var root := Node3D.new()
	root.name = "Ceilings"
	m.add_child(root)
	var mat := StandardMaterial3D.new()
	mat.albedo_color = CEIL_COL
	mat.roughness = 1.0
	for r in ROOMS.size():
		var R: Array = ROOMS[r]
		var w := float(R[2]) - float(R[1])
		var d := float(R[4]) - float(R[3])
		_quad(root, Vector2(w, d), Vector3((R[1] + R[2]) * 0.5, ceiling_y(r), (R[3] + R[4]) * 0.5), Vector3(90, 0, 0), mat)
	# the security office the riders watch from
	_quad(root, Vector2(14, 8), Vector3(0, WALL_H + 0.6, 26), Vector3(90, 0, 0), mat)
	# the Farm's upper walls (above the 2.6 m office walls round it), facing into the atrium
	var wm := StandardMaterial3D.new()
	wm.albedo_color = Color(0.5, 0.52, 0.55)
	var R2: Array = ROOMS[FARM]
	var h := FARM_CEIL - WALL_H
	var yc := WALL_H + h * 0.5
	var fw := float(R2[2]) - float(R2[1])
	var fd := float(R2[4]) - float(R2[3])
	_quad(root, Vector2(fw, h), Vector3(0, yc, R2[3]), Vector3(0, 0, 0), wm)        # north, facing +z
	_quad(root, Vector2(fw, h), Vector3(0, yc, R2[4]), Vector3(0, 180, 0), wm)      # south, facing -z
	_quad(root, Vector2(fd, h), Vector3(R2[1], yc, (R2[3] + R2[4]) * 0.5), Vector3(0, 90, 0), wm)    # west, facing +x
	_quad(root, Vector2(fd, h), Vector3(R2[2], yc, (R2[3] + R2[4]) * 0.5), Vector3(0, -90, 0), wm)   # east, facing -x
	# dark stains and a few hanging ceiling tiles: the floor has been fought over
	for k in 22:
		var rr := k % ROOMS.size()
		if rr == CAB:
			continue
		var R3: Array = ROOMS[rr]
		var x := lerpf(float(R3[1]) + 1.0, float(R3[2]) - 1.0, fmod(k * 0.618, 1.0))
		var z := lerpf(float(R3[3]) + 1.0, float(R3[4]) - 1.0, fmod(k * 0.382 + 0.2, 1.0))
		var sm := StandardMaterial3D.new()
		sm.albedo_color = Color(0.22, 0.05, 0.04, 0.75) if k % 3 != 0 else Color(0.12, 0.12, 0.1, 0.7)
		sm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		_quad(m, Vector2(0.9 + fmod(k * 0.37, 1.2), 0.7 + fmod(k * 0.53, 1.0)), Vector3(x, 0.015, z), Vector3(-90, k * 37.0, 0), sm)
	return root


## A one-sided quad of `size`, its front facing local +z turned by `rot` (degrees).
static func _quad(parent: Node3D, size: Vector2, pos: Vector3, rot: Vector3, mat: Material) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	var q := QuadMesh.new()
	q.size = size
	mi.mesh = q
	mi.material_override = mat
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_DOUBLE_SIDED
	parent.add_child(mi)
	mi.position = pos
	mi.rotation_degrees = rot
	return mi


static func _gaps_for(wl: Array) -> Array:
	var gaps: Array = []
	for d in DOORS + [ELEVATOR_DOOR]:
		if d[4] == wl[0] and int(d[5]) == int(wl[1]):
			gaps.append([float(d[6]), float(d[7])])
	for w in WINDOWS:
		if w[1] == wl[0] and int(w[2]) == int(wl[1]):
			gaps.append([float(w[3]) - 1.0, float(w[3]) + 1.0])
	if wl[0] == "z" and int(wl[1]) == 17:
		gaps.append([STAIRS[1] - 1.0, STAIRS[1] + 1.0])
	# only the gaps on this stretch of the line: x = 12 has two walls (IT Closet, Restrooms), and the
	# Restrooms door counted as a gap in the IT Closet wall built a phantom wall across the Cubicle Farm
	# (x = 12, z -11..10) that the walk grid didn't know about (bots wedged on it; the east end was cut off)
	var lo: float = float(wl[2])
	var hi: float = float(wl[3])
	return gaps.filter(func(g): return g[1] > lo and g[0] < hi)


static func _wall_line(m: Node3D, wl: Array, gaps: Array, col: Color, h: float) -> void:
	var a: float = float(wl[2])
	var b: float = float(wl[3])
	gaps.sort_custom(func(p, q): return p[0] < q[0])
	var cur := a
	var pieces: Array = []
	for g in gaps:
		if g[0] > cur:
			pieces.append([cur, g[0]])
		cur = maxf(cur, g[1])
		# header above the gap
		pieces.append([g[0], g[1], true])
	if cur < b:
		pieces.append([cur, b])
	var c: float = float(wl[1])
	for p in pieces:
		var lo: float = p[0]
		var hi: float = p[1]
		var header: bool = p.size() > 2
		var y0 := 2.2 if header else 0.0
		var hh := h - y0
		if hh <= 0.05 or hi - lo < 0.01:
			continue
		# a piece overlaps the crossing walls at the line's ends (no seams), but stops flush at a door or
		# window gap: poking 0.15 m into a 2 m doorway caught every capsule walking a door cell's centre
		if not header:
			var ext_lo := 0.15 if is_equal_approx(lo, a) else 0.0
			var ext_hi := 0.15 if is_equal_approx(hi, b) else 0.0
			lo -= ext_lo
			hi += ext_hi
		var mid := (lo + hi) * 0.5
		var size := Vector3(hi - lo, hh, 0.3) if wl[0] == "z" else Vector3(0.3, hh, hi - lo)
		var pos := Vector3(mid, y0 + hh * 0.5, c) if wl[0] == "z" else Vector3(c, y0 + hh * 0.5, mid)
		if header:
			size = Vector3(hi - lo, hh, 0.3) if wl[0] == "z" else Vector3(0.3, hh, hi - lo)
		Build.box(m, size, pos, col)


static func _door(m: Node3D, d: Array, col := DOOR_COL) -> StaticBody3D:
	var c := door_center(d)
	var along := float(d[7]) - float(d[6])
	var debris := d.size() > 8 and str(d[8]) == "debris"
	var size := Vector3(along, 2.2, 0.12) if d[4] == "z" else Vector3(0.12, 2.2, along)
	var sb: StaticBody3D
	if debris:
		# CoD's debris: a heap of junk filling the gap (one collider; the boxes, chairs and planks are looks)
		size = Vector3(along, 2.2, DEBRIS_D) if d[4] == "z" else Vector3(DEBRIS_D, 2.2, along)
		sb = Build.box(m, size, Vector3(c.x, 1.1, c.y), Color(0.42, 0.36, 0.3))
		if not Net.dedicated:
			for ch in sb.get_children():
				if ch is MeshInstance3D:
					(ch as MeshInstance3D).visible = false
			var al := Vector3(1, 0, 0) if d[4] == "z" else Vector3(0, 0, 1)
			var ax := Vector3(0, 0, 1) if d[4] == "z" else Vector3(1, 0, 0)
			var junk := [[-0.55, 0.0, 0.3, Color(0.55, 0.42, 0.28), Vector3(0.7, 0.6, 0.6), 8.0], [0.5, 0.0, -0.2, Color(0.6, 0.47, 0.3), Vector3(0.8, 0.7, 0.55), -12.0],
				[0.0, 0.65, 0.0, Color(0.5, 0.38, 0.25), Vector3(0.9, 0.55, 0.6), 20.0], [-0.45, 1.25, -0.1, Color(0.62, 0.6, 0.55), Vector3(0.6, 0.5, 0.5), -25.0],
				[0.55, 1.1, 0.2, Color(0.25, 0.27, 0.3), Vector3(0.5, 0.45, 0.5), 35.0], [0.1, 1.7, 0.05, Color(0.55, 0.42, 0.28), Vector3(0.7, 0.4, 0.5), -8.0]]
			for j in junk:
				var pos: Vector3 = al * float(j[0]) * (along / 2.0) + Vector3(0, float(j[1]) + (j[4] as Vector3).y * 0.5 - 1.1, 0) + ax * float(j[2]) * 0.6
				Build.box(sb, j[4], pos, j[3], Vector3(0, float(j[5]), 0), false)
			# a backing of stacked boards in the middle (the heap's collider box is hidden), planks across, yellow tape
			Build.box(sb, (al * along * 0.98 + Vector3(0, 1.9, 0) + ax * 0.12).abs(), Vector3(0, -0.15, 0), Color(0.36, 0.28, 0.2), Vector3.ZERO, false)
			Build.box(sb, (al * along * 1.05 + Vector3(0, 0.12, 0) + ax * 0.08).abs(), Vector3(0, 0.25, 0) + ax * 0.3, Color(0.62, 0.45, 0.28), Vector3(0, 0, 0), false)
			Build.box(sb, (al * along * 1.05 + Vector3(0, 0.12, 0) + ax * 0.08).abs(), Vector3(0, -0.35, 0) - ax * 0.3, Color(0.62, 0.45, 0.28), Vector3(0, 0, 0), false)
			for sd in [-1.0, 1.0]:
				Build.box(sb, (al * along * 1.02 + Vector3(0, 0.08, 0) + ax * 0.02).abs(), Vector3(0, 0.55, 0) + ax * (0.34 * sd), Color(1.0, 0.85, 0.1), Vector3.ZERO, false)
	else:
		sb = Build.box(m, size, Vector3(c.x, 1.1, c.y), col)
	if not Net.dedicated and int(d[1]) > 0:
		# each face says where it leads (the room on the other side): "ACCOUNTING" seen from the Corner Office
		for side in [-1.0, 1.0]:
			var far := door_far_room(d, side)
			var depth := (DEBRIS_D * 0.5 + 0.01 if debris else 0.08)
			var off := Vector3(0, 0, side * depth) if d[4] == "z" else Vector3(side * depth, 0, 0)
			var l := Build.label(sb, short_name(far), off + Vector3(0, 0.72 if not debris else 0.98, 0), 34, Color(1, 0.95, 0.75), false)   # (the price: the BUY plate's LED)
			l.pixel_size = 0.007
			l.outline_size = 8
			l.double_sided = false
			var yaw := 0.0 if side > 0 else 180.0
			if d[4] == "x":
				yaw += 90.0
			l.rotation_degrees.y = yaw
	return sb


static func _window(m: Node3D, w: int) -> Array:
	var g := window_geo(w)
	var p: Vector2 = g[0]
	var nrm: Vector2 = g[1]
	var al: Vector2 = g[2]
	var base := Vector3(p.x, 0, p.y)
	var along3 := Vector3(al.x, 0, al.y)
	var size_along := func(len: float, hh: float, th: float) -> Vector3:
		return Vector3(len, hh, th) if al.x != 0.0 else Vector3(th, hh, len)
	# sill and a player-only barrier (thrown junk flies out; people don't)
	Build.box(m, size_along.call(2.0, 0.35, 0.34), base + Vector3(0, 0.175, 0), Color(0.55, 0.57, 0.6))
	Build.barrier(m, size_along.call(2.0, 3.4, 0.5), base + Vector3(0, 1.7, 0))
	var planks: Array = []
	if Net.dedicated:
		return planks
	for k in BOARDS:
		var y := 0.55 + k * 0.33
		var tilt := (k * 37 % 11 - 5) * 2.0
		var rot := Vector3(0, 0, tilt) if al.x != 0.0 else Vector3(tilt, 0, 0)
		var pl: Node3D = Build.box(m, size_along.call(2.15, 0.2, 0.06), base + Vector3(-nrm.x, 0, -nrm.y) * 0.2 + Vector3(0, y, 0), Color(0.62, 0.45, 0.28), rot, false)
		planks.append(pl)
	# glass shards on the frame + the window-washer platform outside
	Build.box(m, size_along.call(2.8, 0.12, 1.4), base + Vector3(nrm.x, 0, nrm.y) * 1.6 + Vector3(0, -0.06, 0), Color(0.5, 0.5, 0.52), Vector3.ZERO, false)
	for s in [-1.0, 1.0]:
		Build.box(m, Vector3(0.05, 3.2, 0.05), base + Vector3(nrm.x, 0, nrm.y) * 1.6 + along3 * (s * 1.3) + Vector3(0, 1.6, 0), Color(0.3, 0.3, 0.3), Vector3.ZERO, false)
	return planks


static func _furniture(m: Node3D) -> Array:
	var machines: Array = []   # the snack machines, PERKS order (out.perks)
	# cubicle islands: low partitions with desks and monitors (static; the loose junk is props)
	for b in BLOCKS.slice(0, 6) + CUBES:
		var cx: float = (b[0] + b[1]) * 0.5
		var cz: float = (b[2] + b[3]) * 0.5
		Build.box(m, Vector3(b[1] - b[0] - 0.2, 1.25, b[3] - b[2] - 0.2), Vector3(cx, 0.625, cz), Color(0.55, 0.6, 0.66))
		if not Net.dedicated:
			for k in 2:
				var dx := -1.0 + k * 2.0
				Build.model(m, "furniture/desk", Vector3(cx + dx, 1.25, cz), Vector3(1.4, 0.0, 0.0), 0.0)
				Build.model(m, "furniture/computerScreen", Vector3(cx + dx, 1.25 + 0.05, cz), Vector3(0.5, 0.0, 0.0), 180.0 * k)
	for t in TALL:
		Build.box(m, Vector3(t[1] - t[0] - 0.1, t[4], t[3] - t[2] - 0.1), Vector3((t[0] + t[1]) * 0.5, t[4] * 0.5, (t[2] + t[3]) * 0.5), t[5])
	if not Net.dedicated:
		_new_rooms_dressing(m)
	Build.box(m, Vector3(5.8, 0.8, 1.8), Vector3(-6, 0.4, -12), Color(0.45, 0.3, 0.2))          # conference table
	Build.box(m, Vector3(2.8, 1.5, 1.8), Vector3(8.5, 0.75, -16.0), Color(0.24, 0.26, 0.28))    # THE AUGMENTOR (CoD's Pack-a-Punch)
	if not Net.dedicated:
		Build.box(m, Vector3(1.6, 0.2, 1.2), Vector3(8.5, 1.6, -16.0), Color(0.1, 0.11, 0.12), Vector3.ZERO, false)
		Build.box(m, Vector3(2.82, 0.06, 1.82), Vector3(8.5, 1.1, -16.0), Color(0.85, 0.6, 0.1), Vector3.ZERO, false)   # a hazard stripe
		Build.label(m, "THE AUGMENTOR", Vector3(8.5, 1.3, -15.08), 34, Color(0.95, 0.75, 0.2), false).outline_size = 0
		Build.label(m, "SMUCKCORP DEFENSE R&D", Vector3(8.5, 0.85, -15.08), 20, Color(0.8, 0.8, 0.8), false).outline_size = 0
	for zc in [-10.5, -14.5]:
		Build.box(m, Vector3(3.8, 2.1, 0.9), Vector3(21, 1.05, zc), Color(0.15, 0.16, 0.2))        # server racks
	Build.box(m, Vector3(3.8, 0.85, 1.8), Vector3(-18, 0.425, -12), Color(0.35, 0.22, 0.14))   # boss's desk
	Build.box(m, Vector3(1.8, 0.95, 2.8), Vector3(-23.1, 0.475, 14.5), Color(0.75, 0.72, 0.66))  # counter
	Build.box(m, Vector3(5.8, 1.05, 0.9), Vector3(0, 0.525, 9.5), Color(0.5, 0.35, 0.25))        # reception desk
	Build.box(m, Vector3(1.8, 2.0, 3.8), Vector3(23.1, 1.0, 11), Color(0.75, 0.8, 0.85))         # stalls
	if not Net.dedicated:
		Build.model(m, "furniture/toilet", Vector3(22.8, 0, 7.6), Vector3(0.5, 0, 0), -90.0)
		Build.model(m, "furniture/kitchenMicrowave", Vector3(-23.1, 0.95, 13.4), Vector3(0.55, 0, 0), 90.0)
		Build.model(m, "furniture/bookcaseClosedWide", Vector3(-12.6, 0, -15.0), Vector3(0, 0, 1.6), -90.0)
		Build.model(m, "furniture/loungeSofa", Vector3(6.0, 0, 15.6), Vector3(2.2, 0, 0), 180.0)
		Build.model(m, "furniture/coatRackStanding", Vector3(-10.8, 0, 6.0), Vector3(0, 1.7, 0), 0.0)
		Build.model(m, "furniture/plantSmall1", Vector3(-17.0, 0.85, -12.0), Vector3(0, 0.4, 0), 0.0)
		Build.model(m, "furniture/computerScreen", Vector3(-18.0, 0.85, -12.3), Vector3(0.6, 0, 0), 180.0)
		Build.model(m, "furniture/radio", Vector3(1.8, 1.05, 9.5), Vector3(0.35, 0, 0), 0.0)
		# the boss's safe and a blank sticky note (the Easter egg's sign is the safe's 0/3 LED, game.gd)
		Build.box(m, Vector3(0.7, 0.7, 0.6), Vector3(-18.0, 0.35, -10.6), Color(0.25, 0.27, 0.3), Vector3.ZERO, false)
		Build.box(m, Vector3(0.18, 0.18, 0.02), Vector3(-17.4, 0.87, -11.5), Color(1.0, 0.95, 0.4), Vector3(-90, 0, 0), false)
		for rp in [Vector2(-22.6, -15.6), Vector2(11.4, -8.0), Vector2(23.0, 15.8)]:
			Build.model(m, "furniture/radio", Vector3(rp.x, 0.0, rp.y), Vector3(0.3, 0, 0), 0.0)
		# room names painted on the carpet near each door (no floating text)
		for r in ROOMS.size():
			if r == CAB:
				continue
			var c := room_center(r)
			Build.paint(m, ROOMS[r][0], Vector3(c.x, 0.0, c.y + (2.5 if r == FARM else 0.0)), 80, Color(1, 1, 1, 0.35))
		Build.paint(m, "CLOCK OUT", Vector3(0, 0.0, 19), 70, Color(1, 0.85, 0.3, 0.8))
		Build.paint(m, "SECURITY OFFICE", Vector3(0, 0.0, 24.0), 70, Color(1, 1, 1, 0.5))
	# perk machines, wall buys, breaker, PA desk, trap panels: simple boxes + signs
	for pk in PERKS:
		var pos := Vector3(pk[2], 0, pk[3])
		var col: Color = PERK_COL[pk[0]]
		var mach := Build.box(m, Vector3(0.9, 1.9, 0.7), pos + Vector3(0, 0.95, 0), col, Vector3(0, pk[4], 0))   # (name + price: its LED, game.gd)
		machines.append(mach)
		for c in mach.get_children():
			if c is MeshInstance3D:
				c.set_meta("perk_body", true)   # (style_perks recolours it for a shuffled machine)
		if not Net.dedicated:
			# what it does, on its front under the coin slot (a white panel so it reads on every colour)
			Build.box(mach, Vector3(0.82, 0.32, 0.02), Vector3(0, -0.2, 0.355), Color(0.95, 0.95, 0.92), Vector3.ZERO, false)
			var wl := Build.label(mach, str(PERK_SHORT.get(pk[0], "")), Vector3(0, -0.2, 0.37), 26, Color(0.1, 0.1, 0.12), false)
			wl.pixel_size = 0.0042
			wl.outline_size = 0
			wl.autowrap_mode = TextServer.AUTOWRAP_WORD
			wl.width = 180
			mach.set_meta("panel", wl)
	if not Net.dedicated:
		for wb in WALLBUYS:
			# (CoD's chalk outline) the gun itself hangs on the sticky note, its name and what it does under it
			var pos := Vector3(wb[2], 1.45, wb[3])
			# (adult re-theme: a dark weapon-rack board with the real gun on two pegs, not a sticky note)
			var note := Build.box(m, Vector3(1.4, 1.0, 0.04), pos, Color(0.12, 0.12, 0.13), Vector3(0, wb[4], 0), false)
			var gun := Gunlook.make(str(wb[0]))
			note.add_child(gun)
			gun.position = Vector3(0, 0.2, 0.1)
			gun.rotation_degrees = Vector3(0, 90, 0)
			gun.scale = Vector3.ONE * (1.0 if str(wb[0]) != "FRAG GRENADES" else 2.2)
			for px in [-0.25, 0.25]:
				Build.box(note, Vector3(0.03, 0.03, 0.1), Vector3(px, 0.12, 0.06), Color(0.5, 0.5, 0.52), Vector3.ZERO, false)
			var l := Build.label(note, wb[0], Vector3(0, -0.14, 0.04), 30, Color(0.92, 0.9, 0.85), false)
			l.pixel_size = 0.0055
			l.outline_size = 0
			var l2 := Build.label(note, str(GUN_SHORT.get(wb[0], "")), Vector3(0, -0.32, 0.04), 22, Color(0.95, 0.7, 0.25), false)
			l2.pixel_size = 0.0055
			l2.outline_size = 0
		Build.box(m, Vector3(0.12, 1.0, 0.8), Vector3(BREAKER.x + 0.3, 1.3, BREAKER.y), Color(0.3, 0.32, 0.35), Vector3.ZERO, false)   # (POWER: its LED)
		for t in TRAPS:
			Build.box(m, Vector3(0.4, 0.5, 0.4), Vector3(t[2], 1.3, t[3]), Color(0.85, 0.15, 0.12), Vector3.ZERO, false)
		Build.cyl(m, 0.04, 0.4, Vector3(PA_MIC.x, 1.25, PA_MIC.y - 0.7), Color(0.15, 0.15, 0.15), Vector3.ZERO, false)
	return machines


## Looks only for the round 4 rooms (the furniture you bump into is CUBES / TALL).
static func _new_rooms_dressing(m: Node3D) -> void:
	# archive shelves: binders and boxes on them
	for t in TALL.slice(0, 4):
		for k in int(t[1] - t[0]):
			for y in [0.55, 1.25, 1.95]:
				var col := Color(0.2 + fmod(k * 0.37 + y, 0.5), 0.3, 0.55 - fmod(k * 0.21, 0.3))
				Build.box(m, Vector3(0.8, 0.45, 1.06), Vector3(t[0] + k + 0.5, y, (t[2] + t[3]) * 0.5), col, Vector3.ZERO, false)
	# the executive suite: chairs round the boardroom table, sofas, a fish tank
	for k in 4:
		Build.model(m, "furniture/chairDesk", Vector3(-3.0 + k * 2.0, 0, -26.8), Vector3(0.6, 0, 0), 0.0)
		Build.model(m, "furniture/chairDesk", Vector3(-3.0 + k * 2.0, 0, -23.2), Vector3(0.6, 0, 0), 180.0)
	Build.model(m, "furniture/loungeSofa", Vector3(8.0, 0, -18.0), Vector3(2.2, 0, 0), 180.0)
	Build.model(m, "furniture/loungeSofa", Vector3(-8.0, 0, -18.0), Vector3(2.2, 0, 0), 180.0)
	Build.box(m, Vector3(2.0, 0.9, 0.6), Vector3(10.5, 0.45, -30.4), Color(0.3, 0.6, 0.85, 0.6), Vector3.ZERO, false)
	# server room: blinking lights on the racks
	for t in TALL.slice(5, 7):
		for k in int(t[1] - t[0]):
			for sd in [-1.0, 1.0]:
				Build.box(m, Vector3(0.5, 0.04, 0.02), Vector3(t[0] + k + 0.5, 1.4 + fmod(k * 0.3, 0.5), (t[2] + t[3]) * 0.5 + sd * 0.46), Color(0.2, 1.0, 0.4) if k % 3 else Color(1, 0.3, 0.2), Vector3.ZERO, false)
	# HR: a filing cabinet row and a motivational poster wall; accounting: adding machines
	for k in 4:
		Build.box(m, Vector3(0.6, 1.3, 0.9), Vector3(-39.55, 0.65, 13.0 + k * 0.95), Color(0.55, 0.57, 0.6), Vector3.ZERO, false)   # filing cabinets
	Build.paint(m, "TEAMWORK", Vector3(-26.0, 0.0, 15.0), 50, Color(1, 0.8, 0.3, 0.4))
	# mailroom: parcels
	for k in 8:
		Build.box(m, Vector3(0.5, 0.4, 0.4), Vector3(30.0 + (k % 4) * 1.4, 1.15, 9.5 + (k / 4) * 0.9), Color(0.7, 0.55, 0.35), Vector3(0, k * 17.0, 0), false)
	for k in 5:
		Build.box(m, Vector3(0.6, 0.5, 0.5), Vector3(38.8, 0.25 + (k % 2) * 0.5, 6.5 + k * 0.6), Color(0.65, 0.5, 0.3), Vector3(0, k * 9.0, 0), false)


static func _balcony(m: Node3D) -> void:
	var lo := BALCONY_LO
	var hi := BALCONY_HI
	var c := Vector3((lo.x + hi.x) * 0.5, BALCONY_Y, (lo.y + hi.y) * 0.5)
	Build.box(m, Vector3(hi.x - lo.x, 0.3, hi.y - lo.y), c - Vector3(0, 0.15, 0), Color(0.75, 0.85, 0.95, 0.55))
	# rails: players can't jump down (pies fly over)
	Build.barrier(m, Vector3(hi.x - lo.x, 2.0, 0.2), Vector3(c.x, BALCONY_Y + 1.0, hi.y))
	Build.barrier(m, Vector3(hi.x - lo.x, 2.0, 0.2), Vector3(c.x, BALCONY_Y + 1.0, lo.y))
	Build.barrier(m, Vector3(0.2, 2.0, hi.y - lo.y), Vector3(lo.x, BALCONY_Y + 1.0, c.z))
	Build.barrier(m, Vector3(0.2, 2.0, hi.y - lo.y), Vector3(hi.x, BALCONY_Y + 1.0, c.z))
	if not Net.dedicated:
		Build.box(m, Vector3(hi.x - lo.x, 0.9, 0.06), Vector3(c.x, BALCONY_Y + 0.45, hi.y), Color(0.7, 0.85, 1.0, 0.35), Vector3.ZERO, false)
		for x in [lo.x + 0.5, hi.x - 0.5]:
			Build.box(m, Vector3(0.3, BALCONY_Y, 0.3), Vector3(x, BALCONY_Y * 0.5, hi.y - 0.3), Color(0.7, 0.72, 0.75), Vector3.ZERO, false)
		Build.paint(m, "ATRIUM BALCONY", Vector3(c.x, BALCONY_Y, c.z), 60, Color(1, 1, 1, 0.5))


static func _security_office(m: Node3D) -> void:
	var c := SECURITY
	Build.barrier(m, Vector3(14, 3, 0.3), c + Vector3(0, 1.5, 4))
	Build.barrier(m, Vector3(0.3, 3, 8), c + Vector3(-7, 1.5, 0))
	Build.barrier(m, Vector3(0.3, 3, 8), c + Vector3(7, 1.5, 0))
	Build.barrier(m, Vector3(14, 3, 0.3), c + Vector3(0, 1.5, -4))
	if not Net.dedicated:
		Build.box(m, Vector3(14, 0.8, 0.2), c + Vector3(0, 0.4, 4), Color(0.4, 0.4, 0.45), Vector3.ZERO, false)
		Build.model(m, "furniture/televisionModern", c + Vector3(-3, 0, 3.3), Vector3(1.4, 0, 0), 180.0)
		Build.model(m, "furniture/televisionModern", c + Vector3(3, 0, 3.3), Vector3(1.4, 0, 0), 180.0)
		Build.model(m, "furniture/loungeSofa", c + Vector3(0, 0, 1.5), Vector3(2.4, 0, 0), 180.0)


## The city 13 floors down, so the window-washer rigs hang over something (looks only).
static func _outside(m: Node3D) -> void:
	if Net.dedicated:
		return
	Build.box(m, Vector3(320, 0.5, 320), Vector3(0, -42, 0), Color(0.3, 0.32, 0.34), Vector3.ZERO, false)
	for k in 14:
		var a := k * 0.4488
		var r := 66.0 + (k * 13 % 5) * 7.0
		var hh := 30.0 + (k * 7 % 6) * 9.0
		Build.box(m, Vector3(14, hh, 14), Vector3(cos(a) * r, -42 + hh * 0.5, sin(a) * r), Color(0.55 + (k % 3) * 0.08, 0.6, 0.68), Vector3.ZERO, false)
