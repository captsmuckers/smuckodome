extends "res://scripts/modes/round_mode.gd"
## THE FLOOR IS LAVA: a ten-storey house (garage at the bottom, the roof on top) floods with cartoon lava from
## below. Every floor's hatches in the ceiling stay shut until the lava reaches that floor; then they open
## (green frame, a green ▲) and you climb ladders, ropes, climbing holds and stacked furniture up through them
## before the lava catches you. One climb is the match; the last one dry wins. Design: docs/designs/floor_is_lava.md
## (the tower rework, 2026-12-03) and docs/designs/floor_is_lava_skyrise.md (the earlier tower concept).
##
## Builder's notes (2026-12-03 rework; the 2026-11-28 three-room version is gone)
## - The tower: floor k (0..8) stands on y = 4k, ceilings are 3.7 m clear, slabs 0.3 m; floor 9 is the roof
##   (y 36) with the water tower (tank top 41.4). Built in build_static (every peer) from HOLES (three hatches in
##   every ceiling) and one builder per floor (_f_garage ... _f_roof), which also registers the static perches
##   (fixtures) and the bot ROUTES. Hatch lids are static colliders switched off when they open (state "lk").
## - The lava is one number, `lava_y` (server, 10 Hz to clients). _lava_rate: grace, then per floor a creep to
##   OPEN_H (the hatches open), a PAUSE, then a surge to the next floor. When nobody dry is left below the next
##   floor it runs FAST (nobody waits for nothing). Speeds scale a little with the head count.
## - Climbing uses the core parkour moves (player.gd, opt-in with p.parkour = true): mantle, climb volumes
##   (ladders, ropes, climbing holds are StaticBody3D on CLIMB_LAYER with meta climb_n / climb_top), more air
##   control, no wall friction in the air. Coyote time + the jump buffer are in every mode.
## - Furniture keeps the old lava physics: floaters (9-point buoyancy, tip, drift), sinkers, burners. Each
##   floor's pieces spawn when the floor below opens; floaters that rise into the next ceiling's squeeze go.
## - Touch once: HOT FOOT (pop, pants on fire). Twice: TOAST, you become a LAVA LURKER (drag rafts, splash,
##   one swap). Reaching a new floor for the first time puts your pants out (the sprinkler).
## - Bots: per floor a few hand-built routes (waypoints: go / jump / climb / up), they wait on the route's
##   start until the hatches open, then climb. Lurker bots drag rafts.
## - Labs: lava_moves (parkour metrics), lava_routes (every route by a bot), lava_pace (the schedule),
##   lava_climb / lava_climb_16 (whole matches), lava_float, lava_touch, lava_unstuck, lava_jump_feel (platformer
##   jump numbers), lava_jump_net (a real --join client's held/tapped jumps). Not gated:
##   lava_shot_f<k> (lava pinned on floor k, bots on its perches) and lava_shot_tower, for screenshots.

const Interp = preload("res://scripts/interp.gd")
const PlayerScript = preload("res://scripts/entities/player.gd")
const META := {
	"id": "floor_is_lava",
	"name": "THE FLOOR IS LAVA",
	"type": "Free-for-all",
	"quick": true,
	"players": [2, 16],
	"author": "Claude",
	"card": {
		"goal": "The lava is filling the house from the garage up. Climb floor by floor to the roof. Last one dry wins.",
		"how": [
			"A floor's hatches open (green ▲) when the lava reaches it: climb up through them before it catches you.",
			"Push into a ladder, rope or climbing wall to climb it, {jump} to leap off. Jump at a ledge to pull yourself up.",
			"Touch the lava once and your pants catch fire. Twice, you're toast and lurk in the lava: {grab} drags furniture under, {slap} splashes, and once you can pull someone in to swap places.",
		],
		"tip": "Your pants go out when you reach a new floor.",
		"team": "Free-for-all",
	},
	"shot_cam": "0,19,52,0,19,0",
	"labs": ["lava_moves", "lava_jump_feel", "lava_jump_net", "lava_routes", "lava_pace", "lava_float", "lava_touch", "lava_unstuck", "lava_climb", "lava_climb_16"],
}

# ------------------------------------------------------------------ the tower
const FH := 4.0               # floor to floor
const SLAB := 0.3
const CLEAR := 3.7            # ceiling height
const NF := 9                 # floors 0..8 are inside; floor 9 is the roof
const HX := 8.0               # half size inside the walls
const HZ := 4.5
const WALL_T := 0.3
const ROOF_Y := 36.0
const TANK_TOP := 41.4
const FLOOR_NAMES := ["GARAGE", "KITCHEN", "KIDS' ROOM", "LAUNDRY", "LIVING ROOM", "BATHROOM", "STUDY", "ATTIC", "LOFT", "ROOF"]
const FLOOR_COLS := [Color(0.55, 0.55, 0.56), Color(0.86, 0.84, 0.78), Color(0.55, 0.72, 0.9), Color(0.8, 0.86, 0.88),
	Color(0.62, 0.45, 0.3), Color(0.88, 0.92, 0.95), Color(0.45, 0.32, 0.22), Color(0.6, 0.48, 0.34), Color(0.5, 0.42, 0.36), Color(0.38, 0.38, 0.4)]
const WALL_COLS := [Color(0.72, 0.7, 0.66), Color(0.95, 0.92, 0.82), Color(0.98, 0.86, 0.6), Color(0.78, 0.9, 0.93),
	Color(0.9, 0.82, 0.7), Color(0.75, 0.88, 0.9), Color(0.55, 0.62, 0.5), Color(0.7, 0.6, 0.48), Color(0.66, 0.58, 0.5), Color(0.7, 0.7, 0.7)]
## The hatches in the ceiling of each floor: [x, z, width (x), depth (z)]. Floor k+1 is entered through them.
const HOLES := [
	[[-6.6, -3.95, 1.4, 1.1], [-2.6, 0.6, 1.6, 1.4], [6.9, 1.5, 1.4, 1.6]],     # garage
	[[-0.5, -3.95, 1.4, 1.1], [4.6, 0.9, 1.6, 1.4], [-7.4, 2.4, 1.2, 1.4]],     # kitchen
	[[6.6, -3.95, 1.6, 1.1], [1.5, 2.0, 1.4, 1.4], [-4.5, -1.0, 1.4, 1.4]],     # kids' room
	[[-6.6, -3.95, 1.4, 1.1], [-1.0, 2.2, 1.4, 1.4], [7.4, -1.0, 1.2, 1.4]],    # laundry
	[[1.5, -3.95, 1.4, 1.1], [6.6, 2.4, 1.2, 1.4], [-7.4, 1.0, 1.2, 1.4]],      # living room
	[[-6.6, -3.95, 1.4, 1.1], [4.0, -3.95, 1.4, 1.1], [-1.5, 2.4, 1.4, 1.4]],   # bathroom
	[[7.4, -0.5, 1.2, 1.4], [0.5, -3.95, 1.2, 1.1], [-6.0, 2.4, 1.2, 1.2]],     # study
	[[-7.4, -0.5, 1.2, 1.4], [2.0, 2.4, 1.2, 1.2], [5.5, -3.95, 1.2, 1.1]],     # attic
	[[0.0, -3.95, 1.2, 1.1], [7.4, 2.4, 1.2, 1.2], [-6.5, 1.6, 1.1, 1.1]],      # loft (onto the roof)
]

# ------------------------------------------------------------------ the lava
const LAVA0 := -1.6           # where it starts (under the garage floor)
const GRACE := 5.0            # seconds before it moves
const START_RISE := 0.2       # m/s up to the garage's creep zone
const OPEN_H := -0.15         # a floor's ceiling hatches open when the lava is this far under that floor ...
const CREEP_ZONE := 1.0       # ... the last metre before that it creeps (get to a way up) ...
const CREEP := 0.15
const PAUSE := 3.0            # ... it stops this long when they open, then surges up through the floor
const SURGE0 := 0.25          # m/s from a hatch opening to the next creep zone, on the garage ...
const SURGE_STEP := 0.02      # ... + this per floor up
const FAST := 0.9             # m/s when nobody dry is still below the next floor
const ROOF_RISE := 0.15       # on the roof: no hatches, it just keeps coming
const LAVA_TOP := 46.0
const ROUND_SECS := 300.0
const TOUCH_T := 0.15
const IMMUNE := 1.5
const RAMP := 0.4
const SINK_K := 0.08
const CURRENT := 0.3
const FURN_LAYER := 32
const LURK_LAYER := 16
const LURK_DEPTH := 0.45
const LURK_SPEED := 3.5
const DRAG_F := 1500.0
const DRAG_T := 4.0
const DRAG_CD := 4.0
const SPLASH_CD := 3.0
const SWAP_WINDOW := 3.0
const SQUEEZE := 1.8          # floaters whose top gets this high on their floor go (nobody fits on them any more)

const KINDS := {
	"sofa": {"name": "Sofa", "size": Vector3(2.2, 0.5, 0.95), "mass": 35.0, "lift": 450.0, "model": "furniture/loungeSofaLong", "color": Color(0.35, 0.5, 0.78)},
	"loveseat": {"name": "Loveseat", "size": Vector3(1.5, 0.5, 0.9), "mass": 25.0, "lift": 330.0, "model": "furniture/loungeSofa", "color": Color(0.75, 0.4, 0.35)},
	"armchair": {"name": "Armchair", "size": Vector3(0.95, 0.5, 0.9), "mass": 14.0, "lift": 200.0, "burn": 12.0, "grab": true, "model": "furniture/loungeChair", "color": Color(0.6, 0.55, 0.4)},
	"ctable": {"name": "Coffee table", "size": Vector3(1.3, 0.45, 0.75), "mass": 10.0, "lift": 150.0, "burn": 8.0, "model": "furniture/table", "color": WOOD},
	"tvcab": {"name": "TV cabinet", "size": Vector3(1.6, 0.55, 0.5), "mass": 50.0, "sink": true, "model": "furniture/cabinetTelevision", "color": DARK_WOOD},
	"bookcase": {"name": "Bookcase", "size": Vector3(1.2, 1.9, 0.4), "mass": 40.0, "lift": 250.0, "burn": 22.0, "tall": true, "model": "furniture/bookcaseOpen", "color": WOOD},
	"lamp": {"name": "Floor lamp", "size": Vector3(0.35, 1.6, 0.35), "mass": 5.0, "lift": 40.0, "tall": true, "grab": true, "model": "furniture/lampRoundFloor", "color": WHITE},
	"side": {"name": "Side table", "size": Vector3(0.55, 0.5, 0.55), "mass": 6.0, "lift": 90.0, "burn": 9.0, "grab": true, "model": "furniture/sideTable", "color": WOOD},
	"chair": {"name": "Chair", "size": Vector3(0.5, 0.85, 0.5), "mass": 6.0, "lift": 90.0, "burn": 10.0, "grab": true, "model": "furniture/chair", "color": WOOD},
	"cushion": {"name": "Beanbag", "size": Vector3(0.7, 0.3, 0.7), "mass": 3.0, "lift": 90.0, "grab": true, "color": Color(0.9, 0.6, 0.3)},
	"fridge": {"name": "Fridge", "size": Vector3(0.8, 1.8, 0.75), "mass": 100.0, "sink": true, "model": "furniture/kitchenFridge", "color": WHITE},
	"rtable": {"name": "Kitchen table", "size": Vector3(1.2, 0.75, 1.2), "mass": 15.0, "lift": 220.0, "burn": 14.0, "model": "furniture/tableRound", "color": WOOD},
	"micro": {"name": "Microwave", "size": Vector3(0.5, 0.3, 0.38), "mass": 4.0, "lift": 25.0, "grab": true, "model": "furniture/kitchenMicrowave", "color": WHITE},
	"trash": {"name": "Trash can", "size": Vector3(0.45, 0.7, 0.45), "mass": 4.0, "lift": 50.0, "grab": true, "model": "furniture/trashcan", "color": Color(0.5, 0.55, 0.5)},
	"box": {"name": "Box", "size": Vector3(0.6, 0.5, 0.6), "mass": 3.0, "lift": 60.0, "burn": 7.0, "grab": true, "model": "furniture/cardboardBoxClosed", "color": Color(0.75, 0.6, 0.4)},
	"tub": {"name": "Bathtub", "size": Vector3(1.8, 0.6, 0.85), "mass": 60.0, "lift": 600.0, "model": "furniture/bathtub", "color": WHITE},
	"washer": {"name": "Washer", "size": Vector3(0.75, 0.9, 0.7), "mass": 80.0, "sink": true, "model": "furniture/washer", "color": WHITE},
	"bed": {"name": "Bed", "size": Vector3(1.0, 0.5, 2.0), "mass": 40.0, "lift": 450.0, "model": "furniture/bedSingle", "color": Color(0.5, 0.6, 0.85)},
	"basket": {"name": "Laundry basket", "size": Vector3(0.6, 0.45, 0.45), "mass": 3.0, "lift": 60.0, "grab": true, "model": "furniture/cardboardBoxOpen", "color": Color(0.85, 0.85, 0.9)},
	"towels": {"name": "Towels", "size": Vector3(0.5, 0.35, 0.4), "mass": 3.0, "lift": 50.0, "grab": true, "color": Color(0.4, 0.75, 0.85)},
	"tyre": {"name": "Tyre", "size": Vector3(0.75, 0.3, 0.75), "mass": 8.0, "lift": 120.0, "grab": true, "color": Color(0.12, 0.12, 0.13)},
	"crate": {"name": "Crate", "size": Vector3(0.8, 0.6, 0.8), "mass": 9.0, "lift": 140.0, "burn": 11.0, "color": Color(0.62, 0.46, 0.28)},
}

## Furniture per floor, most important first: [kind, x, z, yaw (deg), lift]. The first 4/6/8/10 by head count.
const FURN := [
	[["sofa", 2.5, 0.0, 0.0, 0.0], ["tyre", 5.0, 1.8, 0.0, 0.0], ["box", 1.2, -2.0, 20.0, 0.0], ["armchair", -6.0, 1.0, 90.0, 0.0],
		["trash", 0.5, 2.2, 0.0, 0.0], ["crate", 4.2, -1.8, 0.0, 0.0], ["cushion", -0.2, -1.6, 0.0, 0.0], ["box", 5.9, -2.6, 0.0, 0.0],
		["side", -6.4, -1.8, 0.0, 0.0], ["tyre", 3.2, 2.4, 0.0, 0.0]],
	[["rtable", -5.0, 0.4, 0.0, 0.0], ["chair", -5.0, 1.6, 180.0, 0.0], ["trash", 0.4, 2.6, 0.0, 0.0], ["chair", 0.6, -1.6, 0.0, 0.0],
		["box", 5.8, -1.6, 0.0, 0.0], ["chair", -6.2, 0.4, 90.0, 0.0], ["cushion", -1.0, 2.6, 0.0, 0.0], ["chair", 5.6, 2.8, 0.0, 0.0],
		["box", -3.8, -2.2, 0.0, 0.0], ["micro", 2.2, 1.0, 0.0, 0.95]],
	[["bed", 3.0, -1.2, 90.0, 0.0], ["cushion", -2.5, 0.5, 0.0, 0.0], ["box", 6.6, -1.0, 0.0, 0.0], ["armchair", -6.0, 0.9, 0.0, 0.0],
		["cushion", -3.0, 2.9, 0.0, 0.0], ["chair", 6.0, 2.6, 0.0, 0.0], ["basket", -2.0, -2.6, 0.0, 0.0], ["box", 2.0, -3.0, 0.0, 0.0],
		["box", 0.4, 0.2, 0.0, 0.0], ["cushion", 6.8, 0.6, 0.0, 0.0]],
	[["tub", 3.0, 2.8, 0.0, 0.0], ["basket", 3.0, -1.5, 0.0, 0.0], ["towels", 4.2, 0.5, 0.0, 0.0], ["chair", -3.0, 0.4, 0.0, 0.0],
		["basket", 5.0, 2.0, 0.0, 0.0], ["box", 0.0, -2.5, 0.0, 0.0], ["towels", -6.0, 1.0, 0.0, 0.0], ["chair", -5.5, 2.8, 0.0, 0.0],
		["box", 1.0, -0.5, 0.0, 0.0], ["basket", -2.2, -2.6, 0.0, 0.0]],
	[["sofa", 2.6, 0.6, 0.0, 0.0], ["armchair", -3.0, 0.0, 20.0, 0.0], ["ctable", 0.2, -0.8, 0.0, 0.0], ["loveseat", -4.0, 3.0, 0.0, 0.0],
		["bookcase", 4.0, -4.1, 0.0, 0.0], ["side", 5.0, -1.6, 0.0, 0.0], ["lamp", -4.6, -3.0, 0.0, 0.0], ["armchair", 0.6, 3.2, 180.0, 0.0],
		["cushion", -1.8, -1.6, 0.0, 0.0], ["tvcab", 5.6, -4.2, 0.0, 0.0]],
	[["tub", 3.4, 1.0, 0.0, 0.0], ["towels", 0.0, 0.0, 0.0, 0.0], ["basket", 2.0, -1.8, 0.0, 0.0], ["chair", -4.5, 0.0, 0.0, 0.0],
		["towels", -3.6, -2.2, 0.0, 0.0], ["cushion", 5.5, 1.2, 0.0, 0.0], ["box", -5.2, 3.0, 0.0, 0.0], ["basket", 1.0, 3.2, 0.0, 0.0],
		["chair", -0.2, -2.2, 0.0, 0.0], ["towels", 4.8, 3.2, 0.0, 0.0]],
	[["rtable", -1.0, -0.4, 0.0, 0.0], ["chair", -1.0, 0.8, 180.0, 0.0], ["box", 3.5, 0.6, 0.0, 0.0], ["armchair", 4.6, 3.0, 180.0, 0.0],
		["chair", 1.8, 2.6, 0.0, 0.0], ["box", -4.0, -1.6, 0.0, 0.0], ["cushion", 2.6, -2.0, 0.0, 0.0], ["lamp", 5.2, -2.6, 0.0, 0.0],
		["box", -3.0, 0.4, 0.0, 0.0], ["side", 3.6, -1.6, 0.0, 0.0]],
	[["crate", -2.8, 0.0, 0.0, 0.0], ["box", 0.0, -1.2, 0.0, 0.0], ["armchair", 4.0, 1.2, 0.0, 0.0], ["crate", -4.2, -2.8, 0.0, 0.0],
		["box", 3.4, -1.6, 0.0, 0.0], ["cushion", -2.0, 2.4, 0.0, 0.0], ["lamp", 0.6, 0.8, 0.0, 0.0], ["box", 6.0, 3.2, 0.0, 0.0],
		["crate", -0.6, 3.2, 0.0, 0.0], ["box", -6.0, -3.0, 0.0, 0.0]],
	[["crate", -1.6, 0.4, 0.0, 0.0], ["box", 2.6, -1.4, 0.0, 0.0], ["crate", 3.6, 0.8, 0.0, 0.0], ["cushion", -3.2, -1.4, 0.0, 0.0],
		["box", 0.8, 1.2, 0.0, 0.0], ["box", -4.4, 3.2, 0.0, 0.0], ["crate", 5.6, -1.4, 0.0, 0.0], ["box", 1.6, -2.6, 0.0, 0.0],
		["cushion", 4.6, 3.4, 0.0, 0.0], ["box", -5.6, -2.4, 0.0, 0.0]],
]

const BOT_NAMES := ["Toasty", "Ember", "Magma", "Couch Potato", "Hot Foot", "Crispy", "Sizzle", "Cinder", "Pumice", "Obsidian", "Lurky", "Scorch", "Blaze", "Fondue", "Smokey", "Kettle"]

# ------------------------------------------------------------------ built on every computer (build_static)
var fixtures: Array = []      # static perches: {"p": top centre (world), "s": size, "k": floor}
var routes: Array = []        # per floor (0..9): routes, each an Array of waypoints {"p", "a", "n", "c"}
var lids: Array = []          # per floor (0..8): [{"cs", "piv", "mat", "arrow", "c"}]
var _route_arrows: Array = []

# ------------------------------------------------------------------ server state
var lava_y := LAVA0
var speed := 1.0
var _clock := 0.0
var lk: Array = []            # per floor 0..8: 0 shut, 1 open
var _pause := 0.0
var _furn_done := {}          # floor -> furniture spawned
var pieces: Array = []        # {"e", "k", "s", "lift", "sink", "b", "burn", "wet", "tipped", "wet_t", "f"}
var fire := {}
var toast := {}
var _touch := {}
var _immune := {}
var _fell_now: Array = []
var _said := {}
var last_shove := {}
var my_bots: Array = []
var last_hit := {}
var swap_used := {}
var _drag := {}
var _splash_cd := {}
var _lprev_b := {}
var _last_perch := {}
var swaps := {}
var lurker_toasts := {}
var splashes := {}
var splash_hits := {}
var best := {}                # pid -> highest floor stood on dry (0..9)
var best_t := {}              # pid -> when they got there
var firsts := {}              # pid -> floors they were first up to
var _first_on := {}           # floor -> pid
var _bt := 0.0
var _send_t := 0.0
var hotfoots := {}
var first_in := {}
var pushed_in := {}
var _round_len := -1.0
var _toasts_total := 0
var _wall_bad := 0
var _open_t := {}             # floor -> clock when its hatches opened (labs)
var _peak_pieces := 0

# ------------------------------------------------------------------ client state
var _cl := {}
var _lava_node: MeshInstance3D = null
var _lava_light: OmniLight3D = null
var _hole_lights: Array = []
var _cl_y := LAVA0
var _pants := {}
var _bub_t := 0.0
var _cl_lk: Array = []
const Fx = preload("res://scripts/fx.gd")
const Audio = preload("res://scripts/audio.gd")


func _init() -> void:
	round_time = ROUND_SECS
	cam_dist = 8.5
	cam_pitch = -16.0
	spawn_center = Vector3(0, 1.0, 3.2)
	kill_y = -6.0
	tie_round = false
	for k in NF:
		lk.append(0)
		_cl_lk.append(0)


func _B(k: int) -> float:
	return k * FH


## The floor a height (feet) is on: 0..9.
static func floor_of(y: float) -> int:
	return clampi(int(floor((y + 0.35) / FH)), 0, NF)


# ------------------------------------------------------------------ level (every computer)

func build_static() -> void:
	routes.clear()
	for k in NF + 1:
		routes.append([])
	# The ground floor slab, the yard and the neighbourhood (it all goes under).
	Build.box(self, Vector3(HX * 2, SLAB, HZ * 2), Vector3(0, -SLAB * 0.5, 0), FLOOR_COLS[0])
	Build.surround(self, Vector3(0, -0.6, 0), Vector2(HX + 6, HZ + 6), 7, "nwe", 10.0)
	Build.box(self, Vector3(HX * 2 + 8, 0.2, 7), Vector3(0, -0.45, HZ + 3.5), ASPHALT, Vector3.ZERO, false)
	# Walls round every floor (the front is open: a dollhouse), the slabs with their hatches.
	for k in NF:
		var B := _B(k)
		var wc: Color = WALL_COLS[k]
		Build.box(self, Vector3(HX * 2 + WALL_T * 2, FH, WALL_T), Vector3(0, B + FH * 0.5 - SLAB, -HZ - WALL_T * 0.5), wc)
		for s in [-1.0, 1.0]:
			Build.box(self, Vector3(WALL_T, FH, HZ * 2), Vector3(s * (HX + WALL_T * 0.5), B + FH * 0.5 - SLAB, 0), wc)
		# a trim along the open front of each ceiling, and the floor's number painted big on the back wall
		Build.box(self, Vector3(HX * 2 + WALL_T * 2 + 0.04, 0.1, 0.1), Vector3(0, B + FH - 0.05, HZ + 0.02), Color(0.95, 0.95, 0.92), Vector3.ZERO, false)
		_slab(k, B + FH, HOLES[k], FLOOR_COLS[k + 1])
		_lids(k)
		if not Net.dedicated:
			var num := Build.label(self, str(k + 1), Vector3(-HX + 0.9, B + 2.7, -HZ + 0.03), 160, Color(1, 1, 1, 0.75), false)
			num.outline_size = 0
			num.modulate = WALL_COLS[k].darkened(0.35)
			var nm := Build.label(self, FLOOR_NAMES[k], Vector3(-HX + 0.9, B + 2.05, -HZ + 0.03), 40, WALL_COLS[k].darkened(0.45), false)
			nm.outline_size = 0
	_f_garage(0)
	_f_kitchen(1)
	_f_kids(2)
	_f_laundry(3)
	_f_living(4)
	_f_bath(5)
	_f_study(6)
	_f_attic(7)
	_f_loft(8)
	_f_roof(9)
	# Hard walls: player-only barriers round the footprint (the front is the open side).
	wall_in(Vector3(-HX, -2.0, -HZ), Vector3(HX, 0, HZ), 50.0)
	if Net.lab in ["lava_moves", "lava_jump_feel", "lava_jump_net", "lava_jump_client"]:
		_build_moves_rig()
	# The lava: one big plane that rises through the tower and over the neighbourhood (looks only).
	if not Net.dedicated:
		var mi := MeshInstance3D.new()
		var pm := PlaneMesh.new()
		pm.size = Vector2(140, 140)
		pm.subdivide_width = 70
		pm.subdivide_depth = 70
		mi.mesh = pm
		mi.material_override = _lava_mat()
		mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		add_child(mi)
		mi.position = Vector3(0, LAVA0, 0)
		_lava_node = mi


## A slab with rectangular holes: the footprint is cut into strips around them.
func _slab(k: int, y_top: float, holes: Array, col: Color) -> void:
	var xs: Array = [-HX, HX]
	for h in holes:
		xs.append(float(h[0]) - float(h[2]) * 0.5)
		xs.append(float(h[0]) + float(h[2]) * 0.5)
	xs.sort()
	for i in xs.size() - 1:
		var x0: float = xs[i]
		var x1: float = xs[i + 1]
		if x1 - x0 < 0.01:
			continue
		var xm := (x0 + x1) * 0.5
		var cuts: Array = []
		for h in holes:
			if absf(xm - float(h[0])) < float(h[2]) * 0.5:
				cuts.append([float(h[1]) - float(h[3]) * 0.5, float(h[1]) + float(h[3]) * 0.5])
		cuts.sort_custom(func(a, b): return a[0] < b[0])
		var z := -HZ
		for c in cuts:
			if c[0] > z + 0.01:
				Build.box(self, Vector3(x1 - x0, SLAB, c[0] - z), Vector3(xm, y_top - SLAB * 0.5, (z + c[0]) * 0.5), col)
			z = maxf(z, c[1])
		if z < HZ - 0.01:
			Build.box(self, Vector3(x1 - x0, SLAB, HZ - z), Vector3(xm, y_top - SLAB * 0.5, (z + HZ) * 0.5), col)


## The hatch lids in floor k's ceiling: shut = a collider and a lid; open = no collider, the lid stands up on
## its hinge. A glowing frame round the hole (red shut, green open) and a ▲ under it.
func _lids(k: int) -> void:
	var out: Array = []
	var y := _B(k) + FH
	for h in HOLES[k]:
		var c := Vector3(float(h[0]), y, float(h[1]))
		var w: float = h[2]
		var d: float = h[3]
		var sb := StaticBody3D.new()
		var cs := CollisionShape3D.new()
		var sh := BoxShape3D.new()
		sh.size = Vector3(w, 0.12, d)
		cs.shape = sh
		sb.add_child(cs)
		sb.position = c + Vector3(0, -0.06, 0)
		add_child(sb)
		var piv := Node3D.new()
		add_child(piv)
		piv.position = c + Vector3(0, -0.02, -d * 0.5)
		var mat: StandardMaterial3D = null
		var arrow: Label3D = null
		if not Net.dedicated:
			Build.box(piv, Vector3(w - 0.04, 0.1, d - 0.04), Vector3(0, -0.05, d * 0.5), Color(0.55, 0.4, 0.25), Vector3.ZERO, false)
			Build.box(piv, Vector3(0.5, 0.04, 0.1), Vector3(0, 0.02, d * 0.75), Color(0.85, 0.75, 0.2), Vector3.ZERO, false)   # handle
			mat = StandardMaterial3D.new()
			mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
			mat.albedo_color = Color(0.9, 0.15, 0.1)
			var yb := y - SLAB - 0.02
			for e in [[Vector3(w + 0.16, 0.04, 0.08), Vector3(0, 0, -d * 0.5 - 0.04)], [Vector3(w + 0.16, 0.04, 0.08), Vector3(0, 0, d * 0.5 + 0.04)],
					[Vector3(0.08, 0.04, d), Vector3(-w * 0.5 - 0.04, 0, 0)], [Vector3(0.08, 0.04, d), Vector3(w * 0.5 + 0.04, 0, 0)]]:
				var mi := MeshInstance3D.new()
				var bm := BoxMesh.new()
				bm.size = e[0]
				mi.mesh = bm
				mi.material_override = mat
				mi.position = Vector3(c.x, yb, c.z) + e[1]
				add_child(mi)
			arrow = Build.label(self, "▲", Vector3(c.x, y - SLAB - 0.45, c.z), 96, Color(0.9, 0.2, 0.15, 0.6))
		out.append({"cs": cs, "piv": piv, "mat": mat, "arrow": arrow, "c": c})
	lids.append(out)


## Static furniture: a block from y0 to top (local to floor k). It's a perch for the bots and the hot-foot.
func _blk(k: int, x: float, z: float, w: float, d: float, top: float, col: Color, y0 := 0.0) -> void:
	var h := top - y0
	var B := _B(k)
	Build.box(self, Vector3(w, h, d), Vector3(x, B + y0 + h * 0.5, z), col)
	fixtures.append({"p": Vector3(x, B + top, z), "s": Vector3(w, h, d), "k": k})


## A thin shelf (top at `top`) with visual legs down to the floor.
func _shelf(k: int, x: float, z: float, w: float, d: float, top: float, col: Color) -> void:
	_blk(k, x, z, w, d, top, col, top - 0.12)
	if Net.dedicated:
		return
	var B := _B(k)
	for sx in [-1.0, 1.0]:
		for sz in [-1.0, 1.0]:
			Build.box(self, Vector3(0.06, top - 0.12, 0.06), Vector3(x + sx * (w * 0.5 - 0.05), B + (top - 0.12) * 0.5, z + sz * (d * 0.5 - 0.05)), col.darkened(0.3), Vector3.ZERO, false)


func _deco(k: int, size: Vector3, local_c: Vector3, col: Color) -> void:
	if not Net.dedicated:
		Build.box(self, size, local_c + Vector3(0, _B(k), 0), col, Vector3.ZERO, false)


func _climb_vol(c: Vector3, size: Vector3, n: Vector3, top: float) -> void:
	var sb := StaticBody3D.new()
	sb.collision_layer = PlayerScript.CLIMB_LAYER
	sb.collision_mask = 0
	var cs := CollisionShape3D.new()
	var sh := BoxShape3D.new()
	sh.size = size
	cs.shape = sh
	sb.add_child(cs)
	sb.position = c
	sb.set_meta("climb_n", n)
	sb.set_meta("climb_top", top)
	add_child(sb)


## Wall the hole touches -> [point on the wall at the hole, outward normal].
func _wall_at(h: Array, wall: String) -> Array:
	match wall:
		"left":
			return [Vector3(-HX + 0.05, 0, float(h[1])), Vector3(1, 0, 0)]
		"right":
			return [Vector3(HX - 0.05, 0, float(h[1])), Vector3(-1, 0, 0)]
	return [Vector3(float(h[0]), 0, -HZ + 0.05), Vector3(0, 0, 1)]


## A ladder against a wall from y0 up through the hatch (to 0.3 m over the next floor).
func _ladder(k: int, at: Vector3, n: Vector3, y0: float, col := Color(0.78, 0.6, 0.35), y1 := FH + 0.3) -> void:
	var B := _B(k)
	var t := n.cross(Vector3.UP)
	var h := y1 - y0
	var c := Vector3(at.x, B + y0 + h * 0.5, at.z) + n * 0.05
	if not Net.dedicated:
		for s in [-1.0, 1.0]:
			Build.box(self, Vector3(0.07, h, 0.07), c + t * 0.27 * s, col, Vector3.ZERO, false)
		var y := y0 + 0.25
		while y < y1 - 0.05:
			Build.box(self, Vector3(absf(t.x) * 0.54 + 0.05, 0.05, absf(t.z) * 0.54 + 0.05), Vector3(c.x, B + y, c.z), col.lightened(0.15), Vector3.ZERO, false)
			y += 0.3
	_climb_vol(c + n * 0.12, Vector3(absf(t.x) * 0.8 + absf(n.x) * 0.45, h, absf(t.z) * 0.8 + absf(n.z) * 0.45), n, B + y1)


## A rope hanging down the middle of a hatch from y0 (local) to just over the next floor.
func _rope(k: int, x: float, z: float, y0: float) -> void:
	var B := _B(k)
	var y1 := FH + 0.3
	var h := y1 - y0
	if not Net.dedicated:
		Build.cyl(self, 0.045, h, Vector3(x, B + y0 + h * 0.5, z), Color(0.85, 0.72, 0.45), Vector3.ZERO, false)
		Build.cyl(self, 0.11, 0.16, Vector3(x, B + y0 + 0.08, z), Color(0.75, 0.6, 0.35), Vector3.ZERO, false)
		var y := y0 + 0.5
		while y < CLEAR - 0.2:
			Build.cyl(self, 0.075, 0.08, Vector3(x, B + y, z), Color(0.75, 0.6, 0.35), Vector3.ZERO, false)
			y += 0.6
	_climb_vol(Vector3(x, B + y0 + h * 0.5, z), Vector3(0.3, h, 0.3), Vector3.ZERO, B + y1)


## A climbing wall: a painted panel with holds on a wall, centre `at` (on the wall), width w, from y0 up
## through the hatch. Where it's under the ceiling you can only go sideways.
func _holds(k: int, at: Vector3, n: Vector3, w: float, y0: float, col: Color) -> void:
	var B := _B(k)
	var t := n.cross(Vector3.UP)
	var y1 := FH + 0.3
	var h := y1 - y0
	var c := Vector3(at.x, B + y0 + h * 0.5, at.z)
	if not Net.dedicated:
		Build.box(self, Vector3(absf(t.x) * w + absf(n.x) * 0.04, CLEAR - y0, absf(t.z) * w + absf(n.z) * 0.04), Vector3(c.x, B + y0 + (CLEAR - y0) * 0.5, c.z) + n * 0.02, col, Vector3.ZERO, false)
		var rng := RandomNumberGenerator.new()
		rng.seed = k * 31 + int(at.x * 10.0)
		var hc := [Color(0.95, 0.3, 0.3), Color(0.3, 0.8, 0.35), Color(0.3, 0.5, 0.95), Color(0.98, 0.85, 0.2), Color(0.85, 0.4, 0.9)]
		var y := y0 + 0.2
		while y < y1 - 0.1:
			var u := -w * 0.5 + 0.2
			while u < w * 0.5 - 0.1:
				var p := Vector3(c.x, B + y + rng.randf_range(-0.08, 0.08), c.z) + t * (u + rng.randf_range(-0.1, 0.1)) + n * 0.07
				Build.box(self, Vector3(0.13, 0.1, 0.13), p, hc[rng.randi() % hc.size()], Vector3.ZERO, false)
				u += 0.45
			y += 0.42
	_climb_vol(c + n * 0.2, Vector3(absf(t.x) * w + absf(n.x) * 0.45, h, absf(t.z) * w + absf(n.z) * 0.45), n, B + y1)


func _wp(k: int, x: float, y: float, z: float, a: String, n := Vector3.ZERO, c := Vector3.ZERO) -> Dictionary:
	return {"p": Vector3(x, _B(k) + y, z), "a": a, "n": n, "c": c}


## A route on floor k: its waypoints, plus a trail of small green ▲ on them (where to go).
func _route(k: int, wps: Array) -> void:
	routes[k].append(wps)
	if Net.dedicated:
		return
	for w in wps:
		if w.a == "up":
			continue
		var p: Vector3 = w.p + Vector3.UP * (1.15 if w.a == "climb" else 0.35)
		var l := Build.label(self, "▲", p, 56, Color(0.35, 1.0, 0.45, 0.85))
		l.outline_size = 8
		_route_arrows.append(l)


## Route kinds. Ladder: a block to stand on, then the ladder in the hatch on its wall.
func _r_ladder(k: int, hi: int, wall: String, y0: float, tk: Array, col: Color) -> void:
	var h: Array = HOLES[k][hi]
	var wa := _wall_at(h, wall)
	var at: Vector3 = wa[0]
	var n: Vector3 = wa[1]
	_ladder(k, at, n, y0)
	_blk(k, tk[0], tk[1], tk[2], tk[3], tk[4], col)
	var stand := Vector2(tk[5], tk[6]) if tk.size() > 5 else Vector2(tk[0], tk[1])
	_route(k, [_wp(k, stand.x, tk[4], stand.y, "go"),
		_wp(k, at.x, maxf(y0, tk[4]), at.z, "climb", n, Vector3(float(h[0]), _B(k) + FH, float(h[1])) + n * 0.9)])


## Rope: a block to stand on, then jump for the rope in the middle of the hatch.
func _r_rope(k: int, hi: int, y0: float, tk: Array, col: Color) -> void:
	var h: Array = HOLES[k][hi]
	_rope(k, h[0], h[1], y0)
	_blk(k, tk[0], tk[1], tk[2], tk[3], tk[4], col)
	var stand := Vector2(tk[5], tk[6]) if tk.size() > 5 else Vector2(tk[0], tk[1])
	_route(k, [_wp(k, stand.x, tk[4], stand.y, "go"),
		_wp(k, float(h[0]), y0 + 0.4, float(h[1]), "climb", Vector3.ZERO, Vector3(float(h[0]), _B(k) + FH, float(h[1])))])


## Stack: steps up to one inside the hatch's column (top <= 1.95 so you fit under the ceiling), then jump up
## and pull yourself over the rim. steps: [x, z, w, d, top, act ("go"/"jump"), stand x, stand z].
func _r_stack(k: int, hi: int, steps: Array, rim: Vector3, col: Color) -> void:
	var wps: Array = []
	for s in steps:
		_blk(k, s[0], s[1], s[2], s[3], s[4], col)
		var sx: float = s[6] if s.size() > 6 else s[0]
		var sz: float = s[7] if s.size() > 7 else s[1]
		wps.append(_wp(k, sx, s[4], sz, s[5]))
	var last: Dictionary = wps[wps.size() - 1]
	var tgt: Vector3 = Vector3(last.p.x, _B(k) + FH, last.p.z) + rim
	wps.append({"p": tgt, "a": "up", "n": Vector3.ZERO, "c": tgt})
	routes[k].append(wps)
	if not Net.dedicated:
		for w in wps:
			if w.a != "up":
				var l := Build.label(self, "▲", w.p + Vector3.UP * 0.35, 56, Color(0.35, 1.0, 0.45, 0.85))
				l.outline_size = 8
				_route_arrows.append(l)


## Climbing holds: a block to stand on in front of the panel, climb, go sideways into the hatch's column.
func _r_holds(k: int, hi: int, wall: String, w: float, off: float, y0: float, tk: Array, col: Color, panel: Color) -> void:
	var h: Array = HOLES[k][hi]
	var wa := _wall_at(h, wall)
	var n: Vector3 = wa[1]
	var t := n.cross(Vector3.UP)
	var at: Vector3 = wa[0] + t * off
	_holds(k, at, n, w, y0, panel)
	_blk(k, tk[0], tk[1], tk[2], tk[3], tk[4], col)
	var stand := Vector2(tk[5], tk[6]) if tk.size() > 5 else Vector2(tk[0], tk[1])
	var wallp: Vector3 = wa[0] + t * ((Vector3(stand.x, 0, stand.y) - wa[0]).dot(t))
	_route(k, [_wp(k, stand.x, tk[4], stand.y, "go"),
		_wp(k, wallp.x, maxf(y0, tk[4]), wallp.z, "climb", n, Vector3(float(h[0]), _B(k) + FH, float(h[1])) + n * 0.5)])


# ------------------------------------------------------------------ the floors

func _f_garage(k: int) -> void:
	var metal := Color(0.45, 0.48, 0.52)
	_r_ladder(k, 0, "back", 0.0, [-5.1, -3.95, 0.9, 0.9, 1.0], Color(0.75, 0.2, 0.18))    # tool chest + ladder
	# the car: hood/trunk 1.1, cabin roof 1.6 right under the middle hatch
	_blk(k, -2.6, 0.6, 4.2, 1.9, 1.1, Color(0.8, 0.18, 0.15), 0.25)
	_blk(k, -2.6, 0.6, 2.0, 1.7, 1.6, Color(0.75, 0.85, 0.95), 1.1)
	for wx in [-4.0, -1.2]:
		for wz in [-0.35, 1.55]:
			Build.cyl(self, 0.32, 0.26, Vector3(wx, _B(k) + 0.32, wz), Color(0.1, 0.1, 0.1), Vector3(90, 0, 0), false)
	_route(k, [_wp(k, -0.9, 1.1, 0.6, "go"), _wp(k, -2.6, 1.6, 0.75, "go"), _wp(k, -2.6, FH, -0.6, "up")])
	_r_stack(k, 2, [[7.3, -1.6, 1.2, 0.8, 0.9, "go"], [7.3, -0.4, 1.2, 0.8, 1.4, "go"], [7.0, 0.9, 1.0, 1.0, 1.9, "go", 7.0, 1.15]],
		Vector3(0, 0, -0.85), metal)
	_blk(k, 4.6, -4.05, 3.0, 0.8, 0.9, WOOD)            # workbench
	_blk(k, 1.2, -3.95, 1.4, 0.9, 0.9, WHITE)           # chest freezer
	_deco(k, Vector3(2.6, 1.2, 0.05), Vector3(4.6, 2.2, -HZ + 0.03), Color(0.75, 0.62, 0.42))   # pegboard
	_deco(k, Vector3(0.2, 3.3, 0.2), Vector3(-HX + 0.1, 1.65, HZ - 0.1), Color(0.9, 0.9, 0.85))
	_deco(k, Vector3(2.4, 0.02, 1.4), Vector3(-2.4, 0.01, 0.6), Color(0.25, 0.25, 0.27))         # oil stain


func _f_kitchen(k: int) -> void:
	var counter := Color(0.92, 0.9, 0.85)
	_blk(k, -3.2, -4.15, 3.6, 0.7, 0.9, counter)                                         # counter
	_blk(k, -0.5, -4.1, 0.9, 0.8, 1.9, WHITE)                                            # fridge (in the hatch's column)
	_route(k, [_wp(k, -2.0, 0.9, -4.0, "go"), _wp(k, -0.5, 1.9, -4.05, "jump"), _wp(k, -0.5, FH, -2.6, "up")])
	_r_rope(k, 1, 1.4, [2.6, 1.0, 2.2, 1.2, 0.95, 3.3, 1.0], Color(0.85, 0.85, 0.82))   # island + pot-rack chain
	_r_ladder(k, 2, "left", 0.0, [-6.2, 2.4, 0.8, 0.8, 1.0], WOOD)                     # step stool + pantry ladder
	_blk(k, 1.6, -4.15, 0.8, 0.7, 0.9, WHITE)                                            # stove
	_blk(k, 3.8, -4.15, 2.6, 0.7, 0.9, counter)                                          # sink counter
	_deco(k, Vector3(1.6, 1.0, 0.05), Vector3(3.8, 1.9, -HZ + 0.03), Color(0.6, 0.8, 0.95))     # window
	_deco(k, Vector3(0.9, 0.06, 0.6), Vector3(1.6, 0.93, -4.15), Color(0.2, 0.2, 0.22))


func _f_kids(k: int) -> void:
	var toy := [Color(0.95, 0.35, 0.3), Color(0.3, 0.7, 0.95), Color(0.98, 0.85, 0.25), Color(0.4, 0.85, 0.4)]
	# bunk bed: toy chest -> top bunk -> ladder
	_blk(k, 4.4, -3.9, 2.0, 1.2, 0.5, Color(0.4, 0.55, 0.85))
	_blk(k, 4.4, -3.9, 2.0, 1.2, 1.7, Color(0.95, 0.6, 0.5), 1.45)
	_deco(k, Vector3(0.1, 1.7, 0.1), Vector3(5.35, 0.85, -3.35), WOOD)
	_deco(k, Vector3(0.1, 1.7, 0.1), Vector3(3.45, 0.85, -3.35), WOOD)
	_blk(k, 4.4, -2.65, 0.9, 0.6, 0.7, toy[1])                                           # toy chest
	_ladder(k, Vector3(6.6, 0, -HZ + 0.05), Vector3(0, 0, 1), 0.4)
	_route(k, [_wp(k, 4.4, 0.7, -2.65, "go"), _wp(k, 4.9, 1.7, -3.9, "go"), _wp(k, 6.6, 1.7, -HZ + 0.05, "climb", Vector3(0, 0, 1), Vector3(6.6, _B(k) + FH, -2.9))])
	# toy blocks up to the middle hatch (the last jump has a gap)
	_r_stack(k, 1, [[-1.4, 2.0, 0.8, 0.8, 0.8, "go"], [-0.2, 2.0, 0.8, 0.8, 1.4, "go"], [1.5, 2.0, 0.8, 0.8, 1.9, "jump"]],
		Vector3(0, 0, -1.4), toy[2])
	# dresser and the swing rope
	_r_rope(k, 2, 1.6, [-6.4, -1.0, 0.9, 0.6, 1.2, -6.2, -1.0], Color(0.95, 0.95, 0.9))
	_deco(k, Vector3(3.0, 0.02, 2.0), Vector3(1.0, 0.01, -0.6), Color(0.95, 0.75, 0.3))         # rug


func _f_laundry(k: int) -> void:
	var appl := Color(0.95, 0.96, 0.97)
	_r_stack(k, 0, [[-5.4, -4.15, 0.8, 0.7, 0.9, "go", -5.4, -4.0], [-6.6, -4.15, 0.8, 0.7, 1.9, "jump", -6.6, -4.05]],
		Vector3(0, 0, 1.4), appl)                                                            # washer -> dryer stack
	_blk(k, -3.4, -4.15, 0.8, 0.7, 0.9, appl)
	_blk(k, -2.5, -4.15, 0.8, 0.7, 0.9, appl)
	_r_rope(k, 1, 1.8, [-2.9, 2.2, 1.2, 0.8, 1.0, -2.65, 2.2], WOOD)                     # folding table + rope
	_r_ladder(k, 2, "right", 0.9, [6.2, 0.4, 0.8, 0.8, 1.1, 6.35, 0.25], Color(0.6, 0.65, 0.7))   # shelf unit + ladder
	_deco(k, Vector3(1.8, 0.04, 0.04), Vector3(1.5, 2.9, -2.0), Color(0.9, 0.9, 0.9))            # clothesline
	_deco(k, Vector3(0.5, 0.6, 0.02), Vector3(1.1, 2.55, -2.0), Color(0.95, 0.5, 0.5))
	_deco(k, Vector3(0.45, 0.5, 0.02), Vector3(1.9, 2.6, -2.0), Color(0.5, 0.7, 0.95))


func _f_living(k: int) -> void:
	_r_holds(k, 0, "back", 2.8, 0.65, 0.6, [-0.2, -3.85, 1.2, 0.8, 0.9, -0.2, -3.75], DARK_WOOD, Color(0.55, 0.38, 0.25))   # bookcase wall
	_r_rope(k, 1, 1.8, [4.7, 2.4, 0.8, 1.0, 1.1, 4.8, 2.4], WOOD)                        # low bookshelf + curtain rope
	_r_stack(k, 2, [[-7.55, -0.7, 0.9, 1.2, 1.0, "go", -7.5, -0.6], [-7.6, 1.0, 0.8, 0.8, 1.9, "jump"]],
		Vector3(0, 0, -1.4), Color(0.65, 0.35, 0.28))                                   # fireplace -> plant stand
	_deco(k, Vector3(0.7, 0.6, 0.05), Vector3(-7.55, 0.4, -0.7 + 0.62), Color(0.15, 0.1, 0.08))
	_deco(k, Vector3(2.0, 1.1, 0.05), Vector3(4.5, 1.7, -HZ + 0.03), Color(0.1, 0.1, 0.12))     # TV on the wall
	_blk(k, -4.5, -4.2, 1.6, 0.6, 0.8, DARK_WOOD)                                       # sideboard
	_blk(k, HX - 0.2, 0.5, 0.4, 1.4, 1.6, WOOD, 1.48)                                   # wall shelf
	_deco(k, Vector3(4.0, 0.02, 2.6), Vector3(2.2, 0.01, 0.4), Color(0.7, 0.3, 0.3))


func _f_bath(k: int) -> void:
	var tile := Color(0.95, 0.97, 0.98)
	_r_ladder(k, 0, "back", 1.2, [-4.6, -3.95, 1.8, 0.9, 0.6, -5.1, -3.95], tile)       # the tub's rim + shower pipes
	_deco(k, Vector3(1.6, 0.05, 0.7), Vector3(-4.6, 0.62, -3.95), Color(0.6, 0.85, 0.95))
	_r_stack(k, 1, [[6.5, -2.6, 1.0, 0.7, 0.9, "go"], [5.6, -4.2, 0.7, 0.6, 1.5, "jump", 5.6, -4.1],
		[4.0, -4.15, 0.7, 0.6, 1.9, "jump", 4.0, -4.05]], Vector3(0, 0, 1.4), tile)     # vanity -> cabinet -> shelf
	_r_rope(k, 2, 1.9, [-3.4, 2.4, 0.8, 0.8, 1.0, -3.3, 2.4], Color(0.6, 0.75, 0.9))   # hamper + towel rope
	_deco(k, Vector3(0.9, 0.7, 0.05), Vector3(6.5, 1.6, -HZ + 0.03), Color(0.75, 0.85, 0.95))   # mirror
	_blk(k, -3.0, -4.2, 0.8, 0.6, 1.6, Color(0.85, 0.9, 0.92))                           # linen cabinet


func _f_study(k: int) -> void:
	_r_holds(k, 0, "right", 3.2, -0.9, 0.8, [7.5, 1.6, 1.0, 1.0, 0.9, 7.35, 1.6], WOOD, Color(0.4, 0.45, 0.38))   # desk + climbing wall
	_r_stack(k, 1, [[-2.2, -4.2, 0.5, 0.6, 0.8, "go", -2.2, -4.1], [-0.95, -4.2, 0.5, 0.6, 1.3, "jump", -0.95, -4.1],
		[0.5, -4.2, 0.5, 0.6, 1.9, "jump", 0.5, -4.1]], Vector3(0, 0, 1.4), Color(0.55, 0.58, 0.6))   # filing cabinets
	_r_rope(k, 2, 2.0, [-3.8, 2.4, 0.8, 0.8, 1.3, -3.85, 2.4], DARK_WOOD)               # bookshelf + rope (a long jump)
	_blk(k, -3.5, -4.1, 2.2, 0.8, 0.75, WOOD)                                            # desk
	_deco(k, Vector3(0.7, 0.45, 0.4), Vector3(-3.5, 0.98, -4.1), Color(0.15, 0.15, 0.17))


func _f_attic(k: int) -> void:
	var beam := Color(0.5, 0.36, 0.22)
	_r_ladder(k, 0, "left", 1.6, [-5.6, -0.5, 0.8, 0.9, 0.9, -5.8, -0.5], Color(0.45, 0.3, 0.2))   # old trunk + pull-down ladder
	_r_stack(k, 1, [[-1.5, 2.4, 0.8, 0.8, 0.9, "go"], [-0.3, 2.4, 0.5, 0.5, 1.4, "jump"], [0.85, 2.4, 0.5, 0.5, 1.6, "jump"],
		[2.0, 2.4, 0.5, 0.5, 1.9, "jump"]], Vector3(0, 0, -1.3), beam)                    # crate + posts
	_r_rope(k, 2, 1.6, [5.5, -1.9, 0.9, 0.8, 1.2], Color(0.6, 0.45, 0.3))               # crate stack + rope
	for x in [-6.0, -2.0, 2.0, 6.0]:
		_deco(k, Vector3(0.25, 0.25, HZ * 2), Vector3(x, CLEAR - 0.13, 0), beam)          # rafters


func _f_loft(k: int) -> void:
	_r_holds(k, 0, "back", 3.6, 1.2, 1.0, [-2.8, -3.9, 0.8, 0.8, 1.0, -2.8, -3.8], Color(0.5, 0.4, 0.32), Color(0.62, 0.32, 0.25))   # chimney breast
	_r_rope(k, 1, 2.0, [5.4, 2.4, 0.5, 0.5, 1.4], Color(0.45, 0.35, 0.25))              # post + rope (long jump)
	_r_stack(k, 2, [[-3.8, 1.6, 0.6, 0.6, 0.8, "go"], [-4.9, 1.6, 0.5, 0.5, 1.4, "jump"], [-6.5, 1.6, 0.5, 0.5, 1.9, "jump"]],
		Vector3(0, 0, -1.2), Color(0.55, 0.45, 0.35))                                    # boxes with gaps
	_blk(k, 3.6, -4.1, 1.2, 0.7, 1.8, Color(0.4, 0.3, 0.22))                             # old wardrobe
	_blk(k, -2.0, 3.0, 0.8, 0.8, 1.2, Color(0.62, 0.46, 0.28))                           # crates


func _f_roof(k: int) -> void:
	var B := _B(k)
	# parapets
	for s in [-1.0, 1.0]:
		_deco(k, Vector3(0.3, 1.0, HZ * 2 + 0.6), Vector3(s * (HX + 0.15), 0.2, 0), Color(0.6, 0.6, 0.62))
	_deco(k, Vector3(HX * 2 + 0.6, 1.0, 0.3), Vector3(0, 0.2, -HZ - 0.15), Color(0.6, 0.6, 0.62))
	_deco(k, Vector3(HX * 2 + 0.6, 0.5, 0.15), Vector3(0, 0.25, HZ + 0.08), Color(0.6, 0.6, 0.62))
	# the water tower: four legs, the tank (top TANK_TOP), a ladder up its front
	var tc := Vector3(-2.5, 0, -1.0)
	for lx in [-1.15, 1.15]:
		for lz in [-1.15, 1.15]:
			Build.box(self, Vector3(0.2, 2.8, 0.2), Vector3(tc.x + lx, B + 1.4, tc.z + lz), Color(0.35, 0.25, 0.2))
	_blk(k, tc.x, tc.z, 2.6, 2.6, TANK_TOP - B, Color(0.62, 0.42, 0.28), 2.8)
	_deco(k, Vector3(2.8, 0.15, 2.8), Vector3(tc.x, 2.85, tc.z), Color(0.3, 0.3, 0.32))
	_ladder(k, Vector3(tc.x, 0, tc.z + 1.32), Vector3(0, 0, 1), 0.0, Color(0.7, 0.7, 0.72), TANK_TOP - B + 0.3)
	if not Net.dedicated:
		var l := Build.label(self, "▲", Vector3(tc.x, B + 3.5, tc.z + 1.6), 72, Color(0.35, 1.0, 0.45, 0.85))
		l.outline_size = 8
	_route(k, [_wp(k, tc.x + 1.4, 0.0, tc.z + 2.2, "go"), _wp(k, tc.x, 0.0, tc.z + 1.32, "climb", Vector3(0, 0, 1), Vector3(tc.x, TANK_TOP, tc.z))])
	# AC units and the chimney
	_blk(k, 3.0, 1.0, 1.4, 1.0, 1.2, Color(0.75, 0.78, 0.8))
	_blk(k, 4.8, -2.5, 1.2, 1.2, 1.2, Color(0.75, 0.78, 0.8))
	_blk(k, 5.0, -3.8, 1.2, 1.2, 3.0, Color(0.62, 0.32, 0.25))
	_blk(k, -6.0, -3.2, 1.0, 1.0, 1.1, Color(0.75, 0.78, 0.8))


# ------------------------------------------------------------------ lava look (client)

const LAVA_SHADER := """
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_always;
uniform sampler2D depth_tex : hint_depth_texture, filter_linear_mipmap;
uniform float rim = 1.0;
varying vec3 wpos;

vec2 h2(vec2 p) {
	p = vec2(dot(p, vec2(127.1, 311.7)), dot(p, vec2(269.5, 183.3)));
	return fract(sin(p) * 43758.5453);
}

vec3 cells(vec2 p, float t) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	float d1 = 8.0;
	float d2 = 8.0;
	float id = 0.0;
	for (int y = -1; y <= 1; y++) {
		for (int x = -1; x <= 1; x++) {
			vec2 g = vec2(float(x), float(y));
			vec2 o = h2(i + g);
			vec2 q = g + 0.5 + 0.38 * sin(t + 6.2831 * o) - f;
			float d = dot(q, q);
			if (d < d1) { d2 = d1; d1 = d; id = o.x; }
			else if (d < d2) { d2 = d; }
		}
	}
	return vec3(sqrt(d1), sqrt(d2), id);
}

void vertex() {
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	VERTEX.y += sin(wpos.x * 0.8 + TIME * 1.3) * 0.025 + cos(wpos.z * 1.1 + TIME * 0.9) * 0.025;
}

void fragment() {
	vec2 p = wpos.xz * 0.55 + vec2(TIME * 0.04, TIME * 0.025);
	vec3 c = cells(p, TIME * 0.35);
	float edge = c.y - c.x;
	vec3 deep = vec3(0.62, 0.06, 0.02);
	vec3 mid = vec3(1.0, 0.36, 0.04);
	vec3 hot = vec3(1.0, 0.86, 0.25);
	vec3 crust = vec3(0.2, 0.06, 0.04);
	float w = 0.5 + 0.5 * sin(TIME * 0.7 + c.z * 30.0);
	vec3 col = c.z > 0.55 ? crust : deep;
	if (edge < 0.22) col = mid;
	if (edge < 0.07 + 0.03 * w) col = hot;
	vec3 b = cells(wpos.xz * 1.6 - vec2(TIME * 0.09, 0.0), TIME);
	if (b.x < 0.09 + 0.04 * w) col = mix(col, hot, 0.7);
	float depth = texture(depth_tex, SCREEN_UV).r;
	vec4 up = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, depth, 1.0);
	float scene_z = -up.z / up.w;
	float diff = scene_z + VERTEX.z;
	float r = 1.0 - smoothstep(0.0, 0.18, diff);
	col = mix(col, hot, r * rim);
	ALBEDO = col * 1.25;
	ALPHA = 1.0;
}
"""

static var _lava_shader: Shader = null


func _lava_mat() -> ShaderMaterial:
	if _lava_shader == null:
		_lava_shader = Shader.new()
		_lava_shader.code = LAVA_SHADER
	var m := ShaderMaterial.new()
	m.shader = _lava_shader
	return m


# ------------------------------------------------------------------ rounds (server)

func _headcount() -> int:
	return maxi(players().size(), Net.players.size())


func _tier(n: int) -> int:
	if n <= 3:
		return 0
	if n <= 7:
		return 1
	if n <= 11:
		return 2
	return 3


func round_spawn(_pid: int, i: int) -> Vector3:
	if Net.lab.begins_with("lava_shot_f"):
		var k := clampi(int(Net.lab.substr(11)), 0, NF)
		var fx: Array = fixtures.filter(func(f): return int(f.k) == k)
		if i == 0:
			return Vector3(0.5, k * FH + 1.0, 3.6)
		if not fx.is_empty():
			return (fx[i % fx.size()].p as Vector3) + Vector3.UP * 1.0
	var row := i / 8
	var col := i % 8
	return Vector3(-5.6 + col * 1.6 + row * 0.8, 1.0, 3.2 + row * 0.8)


func _match_decided() -> bool:
	return true   # one climb is the match


func respawn(p, where = null) -> void:
	super(p, where)
	if p.get("parkour") != null:
		p._parkour_off()


func setup_round(n: int) -> void:
	if n == 1 and my_bots.is_empty():
		match Net.lab:
			"lava_float", "lava_touch":
				_spawn_my_bots(3)
			"lava_climb":
				_spawn_my_bots(7)
			"lava_climb_16":
				_spawn_my_bots(15)
			"lava_routes":
				var nr := 0
				for rs in routes:
					nr += rs.size()
				_spawn_my_bots(nr)
		if Net.lab.begins_with("lava_shot"):
			_spawn_my_bots(5)
	_clear_pieces()
	fire.clear()
	toast.clear()
	_touch.clear()
	_immune.clear()
	_said.clear()
	last_shove.clear()
	best.clear()
	best_t.clear()
	_first_on.clear()
	_clock = 0.0
	_pause = 0.0
	lava_y = LAVA0
	for k in NF:
		lk[k] = 0
	_apply_lids()
	_furn_done.clear()
	last_hit.clear()
	swap_used.clear()
	_drag.clear()
	_splash_cd.clear()
	_last_perch.clear()
	_bot_plan.clear()
	for p in players():
		_reset_player(p)
	var hc := _headcount()
	speed = 1.0 if hc <= 4 else (1.04 if hc <= 8 else (1.08 if hc <= 12 else 1.12))
	if Net.lab == "lava_float" or Net.lab == "lava_touch" or Net.lab == "lava_moves" or Net.lab.begins_with("lava_jump") or Net.lab == "lava_unstuck" or Net.lab == "lava_pace":
		round_time = 999.0
		if Net.lab == "lava_float":
			_lab_float_setup()
		elif Net.lab == "lava_pace":
			_lab_pace()
	elif Net.lab == "lava_routes":
		round_time = 999.0
		_lab_routes_setup()
	else:
		_spawn_floor(0)
	_send_state()


func _reset_player(p) -> void:
	if p.collision_layer == LURK_LAYER:
		_unlurk(p)
	p.eliminated = false
	p.gravity_scale = 1.0
	p.parkour = Net.lab != "lava_moves"


func on_player_spawned(p) -> void:
	p.parkour = Net.lab != "lava_moves"
	if round_n > 0 and phase == "play" and Net.lab != "lava_jump_net":
		toast[p.peer_id] = true
		_to_lurker(p, p.global_position)


## Floor k's furniture (the first 4/6/8/10 pieces by head count), where it isn't blocked.
func _spawn_floor(k: int) -> void:
	if k >= NF or _furn_done.has(k):
		return
	_furn_done[k] = true
	var want: int = [4, 6, 8, 10][_tier(_headcount())]
	var lay: Array = FURN[k]
	for i in mini(want, lay.size()):
		var L: Array = lay[i]
		_spawn_piece(L[0], Vector3(L[1], _B(k) + float(L[4]), L[2]), L[3], k)


func _clear_pieces() -> void:
	for pc in pieces:
		if is_instance_valid(pc.e) and not pc.e.dead:
			game.despawn(pc.e.eid)
	pieces.clear()


func _spawn_piece(kind: String, lp: Vector3, yaw: float, k := 0):
	var d: Dictionary = KINDS[kind]
	var s: Vector3 = d.size
	var pos := Vector3(lp.x, s.y * 0.5 + 0.02 + lp.y, lp.z)
	var data := {"parts": [{"size": s, "color": d.get("color", WOOD)}], "mass": d.mass, "fragility": 0.0,
		"friction": 0.9, "damp": 0.1, "adamp": 0.6, "bounce": 0.0}
	if d.has("model"):
		data["model"] = d.model
	if d.has("status"):
		data["status"] = d.status
	if not d.get("grab", false):
		data["nograb"] = true
	if d.has("burn"):
		data["fx"] = "ground"
		data["fx_at"] = Vector3(0, s.y * 0.5, 0)
	var e = furniture(d.name, data, pos, yaw)
	e.collision_layer = 1 | FURN_LAYER
	var sink: bool = d.get("sink", false)
	if sink:
		e.freeze_mode = RigidBody3D.FREEZE_MODE_KINEMATIC
		e.freeze = true
	else:
		e.can_sleep = false
	if d.has("burn"):
		e.health = 0.0
	var pc := {"e": e, "k": kind, "s": s, "lift": float(d.get("lift", 0.0)), "sink": sink, "b": 0.0,
		"burn": float(d.get("burn", 0.0)), "wet": false, "tipped": false, "wet_t": -1.0, "f": k}
	pieces.append(pc)
	_peak_pieces = maxi(_peak_pieces, pieces.size())
	return pc


func server_tick(dt: float) -> void:
	_bt += dt
	var drive := Net.lab.begins_with("lava_climb") or Net.lab == "lava_routes"
	for pid in my_bots:
		game.inputs[pid] = bot_input(pid, _bt) if drive or Net.lab.begins_with("lava_shot") and phase != "play" else {"m": Vector2.ZERO, "b": 0}
	if Net.lab.begins_with("lava_climb"):
		game.inputs[1] = bot_input(1, _bt)
	super.server_tick(dt)
	if phase == "post":
		_lurk_tick(dt)
	_pieces_tick(dt)
	_send_t -= dt
	if _send_t <= 0.0:
		_send_state()


## How fast the lava rises at height y. below = someone dry is still under the next floor.
func lava_rate(y: float, below: bool) -> float:
	if y >= NF * FH + OPEN_H:
		return ROOF_RISE * speed
	var n := next_open(y)
	if y >= n * FH + OPEN_H - CREEP_ZONE:
		return CREEP * speed
	if n == 0:
		return START_RISE
	var r := (SURGE0 + SURGE_STEP * (n - 1)) * speed
	if not below:
		r = maxf(r, FAST)   # everyone's already up there: don't make them wait (it creeps again near the floor)
	return r


## The next floor whose hatches the lava hasn't opened yet at height y (NF = the roof).
static func next_open(y: float) -> int:
	return clampi(int(floor((y - OPEN_H) / FH)) + 1, 0, NF)


func _lava_tick(dt: float) -> void:
	if _clock < GRACE:
		lava_y = LAVA0
		return
	var n := next_open(lava_y)
	var below := false
	for p in players():
		if not toast.has(p.peer_id) and p.global_position.y - 0.85 < n * FH - 0.3:
			below = true
			break
	if _pause > 0.0:
		_pause -= dt
		if below:
			return
		_pause = 0.0
	var y0 := lava_y
	lava_y = minf(LAVA_TOP, lava_y + lava_rate(lava_y, below) * dt)
	# hatches open when the lava gets OPEN_H deep on their floor
	for f in NF:
		if lk[f] == 0 and lava_y >= f * FH + OPEN_H:
			_open(f)
	if y0 < 0.0 and lava_y >= 0.0 and not _said.has("lava"):
		_said["lava"] = true
		game.announce("THE FLOOR IS LAVA!", true)


func _open(f: int) -> void:
	lk[f] = 1
	_open_t[f] = _clock
	_pause = PAUSE
	_apply_lids()
	_spawn_floor(f + 1)
	game.announce("OPEN!", true)
	for h in HOLES[f]:
		game.fx("poof", Vector3(float(h[0]), f * FH + CLEAR - 0.1, float(h[1])), 0.8)
	_send_state()


## Lid colliders follow lk (server and clients; clients have no player physics but keep them in step).
func _apply_lids() -> void:
	for f in mini(lids.size(), NF):
		for L in lids[f]:
			L.cs.set_deferred("disabled", lk[f] == 1)


func round_tick(dt: float) -> void:
	_clock += dt
	_fell_now.clear()
	if Net.lab == "lava_float":
		_lab_float_tick()
		return
	if Net.lab == "lava_moves":
		_lab_moves_tick(dt)
		return
	if Net.lab == "lava_jump_feel":
		_lab_feel_tick(dt)
		return
	if Net.lab == "lava_jump_net":
		_lab_jnet_tick(dt)
		return
	if Net.lab == "lava_routes":
		_lab_routes_tick(dt)
		return
	if Net.lab == "lava_unstuck":
		_lab_unstuck()
		return
	if Net.lab == "lava_touch":
		_lab_touch_tick(dt)
	elif Net.lab.begins_with("lava_shot"):
		var k := clampi(int(Net.lab.substr(11)), 0, NF - 1) if Net.lab.begins_with("lava_shot_f") else 0
		lava_y = _B(k) + minf(_clock * 0.3, 0.15)
		for f in NF:
			if f <= k and lk[f] == 0:
				lk[f] = 1
				_apply_lids()
		if Net.lab == "lava_shot_tower":
			lava_y = 6.5
		return
	else:
		_lava_tick(dt)
	_lurk_tick(dt)
	_touch_tick(dt)
	_floor_tick()
	if Net.lab == "lava_touch":
		return
	_bounds_tick()
	if OS.has_environment("LAVA_DEBUG") and fmod(_clock, 2.0) < dt:
		var parts: Array = []
		for p in players():
			if toast.has(p.peer_id):
				continue
			var pl: Dictionary = _bot_plan.get(p.peer_id, {})
			parts.append("%s F%d %.1f r%s w%s%s" % [p.pname.substr(0, 4), floor_of(p.global_position.y - 0.85), p.global_position.y - 0.85,
				str(pl.get("r", "-")), str(pl.get("i", "-")), "F" if fire.has(p.peer_id) else ""])
		print("t%.0f lava %.2f | %s" % [_clock, lava_y, " | ".join(PackedStringArray(parts))])
	var alive := alive_ids()
	var n := players().size()
	if n >= 2 and alive.size() <= 1:
		_round_len = _clock
		end_round(alive if not alive.is_empty() else _fell_now.duplicate())
	elif n == 1 and alive.is_empty():
		_round_len = _clock
		end_round([])


## Best floors, the first one up each floor, the sprinkler (a new floor puts your pants out).
func _floor_tick() -> void:
	for p in players():
		var pid: int = p.peer_id
		if toast.has(pid):
			continue
		var feet: float = p.global_position.y - 0.85
		if feet < lava_y + 0.1 or p._ground() == null:
			continue
		var f := floor_of(feet)
		if f > int(best.get(pid, 0)):
			best[pid] = f
			best_t[pid] = _clock
			if not _first_on.has(f):
				_first_on[f] = pid
				firsts[pid] = firsts.get(pid, 0) + 1
			if fire.has(pid):
				fire.erase(pid)
				game.fx("steam", p.global_position + Vector3.UP * 0.5, 0.8)
				game.fx("poof", p.global_position + Vector3.UP * 1.2, 0.5)
				_send_state()
		elif not best.has(pid):
			best[pid] = f


# ------------------------------------------------------------------ furniture in the lava (server)

func _pieces_tick(dt: float) -> void:
	for i in range(pieces.size() - 1, -1, -1):
		var pc: Dictionary = pieces[i]
		var e = pc.e
		if not is_instance_valid(e) or e.dead:
			pieces.remove_at(i)
			continue
		if pc.sink:
			_sink_tick(pc, dt)
		else:
			_float_tick(pc, dt)
			# rising into the ceiling: nobody fits on it any more, it goes
			if pc.wet:
				var top := top_of_piece(pc)
				var f := floor_of(e.global_position.y - 0.5)
				if top > f * FH + SQUEEZE and lava_y > f * FH + 1.0 and f < NF:
					game.fx("steam", e.global_position, 1.0)
					game.despawn(e.eid)
					pieces.remove_at(i)
					continue
		if pc.burn > 0.0:
			_burn_tick(pc, dt)
		if e.global_position.y < lava_y - 3.0 or e.global_position.y < -8.0:
			game.despawn(e.eid)
			pieces.remove_at(i)


func _float_tick(pc: Dictionary, _dt: float) -> void:
	var e = pc.e
	var s: Vector3 = pc.s
	var xf: Transform3D = e.global_transform
	var com: Vector3 = xf.origin
	var per: float = pc.lift * 9.8 / 9.0
	var tot := 0.0
	for i in 9:
		var lp := Vector3.ZERO
		if i < 8:
			lp = Vector3((1.0 if i & 1 else -1.0) * s.x, (1.0 if i & 2 else -1.0) * s.y, (1.0 if i & 4 else -1.0) * s.z) * 0.45
		var wp: Vector3 = xf * lp
		var sub := clampf((lava_y - wp.y) / RAMP, 0.0, 1.0)
		if sub <= 0.0:
			continue
		tot += sub
		var r := wp - com
		var vp: Vector3 = e.linear_velocity + e.angular_velocity.cross(r)
		e.apply_force(Vector3.UP * (per * sub - vp.y * e.mass * 0.7 * sub), r)
	var frac := tot / 9.0
	var wet := frac > 0.01
	var k := minf(frac * 3.0, 1.0)
	e.linear_damp = lerpf(0.1, 2.5, k)
	e.angular_damp = lerpf(0.6, 2.2, k)
	if wet:
		if not pc.wet:
			pc.wet_t = _clock
		if frac > 0.08 and not pc.get("pushed", false):
			pc["pushed"] = true
			if KINDS[pc.k].get("tall", false):
				var side := Vector3(randf_range(-1, 1), 0, randf_range(-1, 1)).normalized()
				e.apply_torque_impulse(side * e.mass * 1.2)
		var off := Vector3(com.x, 0, com.z)
		var cur := Vector3.UP.cross(off).normalized() * CURRENT if off.length() > 0.5 else Vector3.ZERO
		var hv := Vector3(e.linear_velocity.x, 0, e.linear_velocity.z)
		e.apply_central_force((cur - hv) * e.mass * 1.2 * k)
	pc.wet = wet
	if not pc.tipped and e.global_basis.y.dot(Vector3.UP) < 0.5:
		pc.tipped = true


func _sink_tick(pc: Dictionary, dt: float) -> void:
	var e = pc.e
	var s: Vector3 = pc.s
	var base: float = e.global_position.y - s.y * 0.5
	var depth := lava_y - base
	if depth <= 0.0:
		pc.wet = false
		return
	if not pc.wet:
		pc.wet = true
		pc.wet_t = _clock
	e.global_position.y -= SINK_K * clampf(depth / s.y, 0.08, 1.0) * dt
	if e.global_position.y + s.y * 0.5 < lava_y - 0.2:
		game.fx("steam", Vector3(e.global_position.x, lava_y + 0.1, e.global_position.z), 1.2)
		game.despawn(e.eid)


func _burn_tick(pc: Dictionary, dt: float) -> void:
	var e = pc.e
	if pc.wet and (_clock >= GRACE or Net.lab == "lava_float"):
		pc.b = minf(1.0, pc.b + dt / pc.burn * (0.25 if lava_y - floor_of(lava_y) * FH < 0.2 and Net.lab == "lava_float" and lava_y < 0.2 else 1.0))
	if pc.b <= 0.0:
		return
	e.health = clampf(0.2 + pc.b * 0.8, 0.0, 1.0)
	e.state = 1 if pc.b < 0.6 else 2
	if pc.b >= 1.0:
		game.fx("fire", e.global_position, 1.0)
		e._shatter()


func _piece_of(e):
	for pc in pieces:
		if pc.e == e:
			return pc
	return null


func top_of_piece(pc: Dictionary) -> float:
	var e = pc.e
	var b: Basis = e.global_basis
	var h: Vector3 = pc.s * 0.5
	return e.global_position.y + absf(b.x.y) * h.x + absf(b.y.y) * h.y + absf(b.z.y) * h.z


## Everything you can stand on: [{"p": top centre, "r": rough radius, "pc": piece or null}].
func perches() -> Array:
	var out: Array = []
	for pc in pieces:
		if not is_instance_valid(pc.e) or pc.e.dead:
			continue
		var e = pc.e
		var b: Basis = e.global_basis
		var s: Vector3 = pc.s
		var ext := [Vector3(b.x.x, 0, b.x.z) * s.x, Vector3(b.y.x, 0, b.y.z) * s.y, Vector3(b.z.x, 0, b.z.z) * s.z]
		ext.sort_custom(func(u, v): return u.length() > v.length())
		var r := clampf(ext[1].length() * 0.5, 0.2, 1.0)
		if ext[1].length() < 0.4:
			continue
		out.append({"p": Vector3(e.global_position.x, top_of_piece(pc), e.global_position.z), "r": r, "pc": pc})
	for f in fixtures:
		var s: Vector3 = f.s
		out.append({"p": f.p, "r": clampf(minf(s.x, s.z) * 0.5, 0.2, 1.0), "pc": null})
	return out


# ------------------------------------------------------------------ touching the lava (server)

func alive_ids() -> Array:
	var ids: Array = []
	for p in players():
		if not toast.has(p.peer_id):
			ids.append(p.peer_id)
	return ids


func _touch_tick(dt: float) -> void:
	var live := _clock >= GRACE
	for p in players():
		var pid: int = p.peer_id
		if toast.has(pid) or _lab_safe.has(pid):
			continue
		_immune[pid] = maxf(0.0, float(_immune.get(pid, 0.0)) - dt)
		var feet: float = p.global_position.y - 0.85
		var wet := feet < lava_y + 0.05
		var hot := false
		if not wet:
			var g = p._ground()
			if g != null and is_instance_valid(g):
				var pc = _piece_of(g)
				if pc != null and pc.b >= 0.6:
					hot = true
		if (wet or hot) and live:
			_touch[pid] = float(_touch.get(pid, 0.0)) + dt
		else:
			_touch[pid] = 0.0
		if _touch[pid] >= TOUCH_T and _immune[pid] <= 0.0:
			_touch[pid] = 0.0
			if fire.has(pid):
				_toast(p, "toasted" if wet else "burnt to a crisp")
			else:
				_hotfoot(p)


func _dbg_touch(p, what: String) -> void:
	if not OS.has_environment("LAVA_DEBUG"):
		return
	var lp: Vector3 = p.global_position
	print("  %s %s t%.1f at (%.1f,%.2f,%.1f) lava %.2f plan %s" % [what, p.pname, _clock, lp.x, lp.y - 0.85, lp.z, lava_y, str(_bot_plan.get(p.peer_id, {}))])


func _hotfoot(p) -> void:
	_dbg_touch(p, "HOT")
	var pid: int = p.peer_id
	fire[pid] = true
	_immune[pid] = IMMUNE
	hotfoots[pid] = hotfoots.get(pid, 0) + 1
	p._parkour_off()
	var pos: Vector3 = p.global_position
	var bestv := Vector3.ZERO
	var bd := 5.0
	for q in perches():
		var tp: Vector3 = q.p
		if tp.y < lava_y + 0.3 or tp.y > pos.y + 1.6:
			continue
		var d := Vector2(tp.x - pos.x, tp.z - pos.z).length()
		if d < bd:
			bd = d
			bestv = Vector3(tp.x - pos.x, 0, tp.z - pos.z)
	var side := bestv.normalized() * clampf(bestv.length() * 1.6, 0.0, 3.2)
	p.linear_velocity = Vector3(side.x, 6.5, side.z)
	p.last_v = p.linear_velocity
	game.fx("fire", pos + Vector3.DOWN * 0.6, 0.8)
	game.announce("OW! %s" % pname_of(pid))
	_send_state()


func _toast(p, how := "toasted") -> void:
	_dbg_touch(p, "TOAST")
	var pid: int = p.peer_id
	if toast.has(pid):
		return
	var lh: Array = last_hit.get(pid, [0, -100.0])
	var lurker_did := int(lh[0]) if _clock - float(lh[1]) < SWAP_WINDOW and toast.has(int(lh[0])) else 0
	var swapped := _try_swap(p)
	toast[pid] = true
	fire.erase(pid)
	if lurker_did != 0:
		lurker_toasts[lurker_did] = lurker_toasts.get(lurker_did, 0) + 1
	if swapped == 0:
		_fell_now.append(pid)
	_toasts_total += 1
	if toast.size() == 1 and players().size() >= 3:
		first_in[pid] = first_in.get(pid, 0) + 1
	var sh: Array = last_shove.get(pid, [0, -100.0])
	if lurker_did == 0 and _clock - float(sh[1]) < 3.0 and int(sh[0]) != pid and int(sh[0]) != 0 and not toast.has(int(sh[0])):
		pushed_in[int(sh[0])] = pushed_in.get(int(sh[0]), 0) + 1
	game.fx("poof", p.global_position, 1.2)
	game.fx("steam", p.global_position, 1.0)
	var left := alive_ids().size()
	if swapped == 0:
		game.announce("%s %s" % [pname_of(pid).to_upper(), "CRISPY" if how != "toasted" else "TOASTED"], left <= 2)
	_to_lurker(p)
	_send_state()


func _to_bench(p) -> void:
	respawn(p, Vector3(randf_range(0.5, 4.0), _B(6) + 1.2, 3.8))


func _to_lurker(p, at = null) -> void:
	var pos: Vector3 = at if at != null else p.global_position
	pos.x = clampf(pos.x, -HX + 0.5, HX - 0.5)
	pos.z = clampf(pos.z, -HZ + 0.5, HZ - 0.5)
	respawn(p, Vector3(pos.x, lava_y - LURK_DEPTH, pos.z))
	p.eliminated = true
	p.parkour = false
	p.gravity_scale = 0.0
	p.collision_layer = LURK_LAYER
	p.collision_mask = FURN_LAYER
	p.set_meta("nograb", true)
	if p.grab_target != null:
		p._release()
	_drag.erase(p.peer_id)


func _unlurk(p) -> void:
	p.gravity_scale = 1.0
	p.collision_layer = 1
	p.collision_mask = 3
	p.remove_meta("nograb")
	p.eliminated = false
	p.grab_lock = false
	p.parkour = Net.lab != "lava_moves"


func _cd_scale() -> float:
	return 1.5 if toast.size() > 2 * maxi(1, alive_ids().size()) else 1.0


func _lurk_tick(dt: float) -> void:
	for p in players():
		var pid: int = p.peer_id
		if not toast.has(pid):
			_last_perch_tick(p)
			continue
		var inp: Dictionary = game.inputs.get(pid, {})
		var m: Vector2 = inp.get("m", Vector2.ZERO)
		var b: int = int(inp.get("b", 0))
		var pressed := b & ~int(_lprev_b.get(pid, 0))
		_lprev_b[pid] = b
		p.grab_lock = true
		p.slap_cd = maxf(p.slap_cd, 0.5)
		if p.grab_target != null:
			p._release()
		var pos: Vector3 = p.global_position
		var want := Vector3(m.x, 0, m.y).limit_length(1.0) * LURK_SPEED
		if absf(pos.x) > HX - 0.4:
			want.x = -signf(pos.x) * 2.0
		if absf(pos.z) > HZ - 0.4:
			want.z = -signf(pos.z) * 2.0
		var vy := (lava_y - LURK_DEPTH - pos.y) * 6.0
		p.linear_velocity = Vector3(want.x, vy, want.z)
		p.last_v = p.linear_velocity
		var d: Dictionary = _drag.get(pid, {"t": 0.0, "cd": 0.0})
		d.cd = maxf(0.0, float(d.cd) - dt)
		if (b & 2) and float(d.cd) <= 0.0:
			var pc = _drag_target(p)
			if pc != null:
				d.t = float(d.t) + dt
				_drag_piece(p, pc)
				if float(d.t) >= DRAG_T:
					d.t = 0.0
					d.cd = DRAG_CD * _cd_scale()
		elif float(d.t) > 0.0:
			d.t = 0.0
			d.cd = DRAG_CD * 0.5 * _cd_scale()
		_drag[pid] = d
		_splash_cd[pid] = maxf(0.0, float(_splash_cd.get(pid, 0.0)) - dt)
		if (pressed & 4) and float(_splash_cd[pid]) <= 0.0 and phase == "play":
			var aim: Vector3 = inp.get("a", p.aim_flat)
			lurker_splash(p, aim)


func _drag_target(p):
	var pos: Vector3 = p.global_position
	var bestpc = null
	var bd := 1e9
	for pc in pieces:
		if pc.sink or not pc.wet or not is_instance_valid(pc.e) or pc.e.dead:
			continue
		var e = pc.e
		var lp: Vector3 = e.global_transform.affine_inverse() * pos
		var s: Vector3 = pc.s * 0.5 + Vector3.ONE * 0.6
		if absf(lp.x) > s.x or absf(lp.z) > s.z or absf(lp.y) > s.y + 0.8:
			continue
		var d := Vector2(lp.x, lp.z).length()
		if d < bd:
			bd = d
			bestpc = pc
	return bestpc


func _drag_piece(p, pc: Dictionary) -> void:
	var e = pc.e
	var lp: Vector3 = e.global_transform.affine_inverse() * p.global_position
	var h: Vector3 = pc.s * 0.5
	var corner := Vector3(clampf(lp.x, -h.x, h.x), -h.y, clampf(lp.z, -h.z, h.z))
	var wp: Vector3 = e.global_transform * corner
	e.apply_force(Vector3.DOWN * DRAG_F, wp - e.global_position)
	var hv := Vector3(e.linear_velocity.x, 0, e.linear_velocity.z)
	e.apply_central_force(-hv * e.mass * 1.5)
	for q in players():
		if toast.has(q.peer_id):
			continue
		if q._ground() == e or q.global_position.distance_to(wp) < 1.5:
			last_hit[q.peer_id] = [p.peer_id, _clock]


func lurker_splash(p, aim: Vector3) -> void:
	var pid: int = p.peer_id
	_splash_cd[pid] = SPLASH_CD * _cd_scale()
	var from: Vector3 = p.global_position + Vector3.UP * (LURK_DEPTH + 0.7)
	var af: Vector3 = Vector3(aim.x, 0, aim.z).normalized() if Vector2(aim.x, aim.z).length() > 0.05 else p.aim_flat
	var tgt = null
	var bs := 1e9
	for q in players():
		if toast.has(q.peer_id):
			continue
		var to: Vector3 = q.global_position - from
		var flat := Vector3(to.x, 0, to.z)
		if flat.length() > 11.0 or flat.length() < 0.3 or absf(to.y) > 4.0:
			continue
		var ang := af.angle_to(flat.normalized())
		if ang > deg_to_rad(65.0):
			continue
		var sc := ang * 3.0 + flat.length() * 0.1
		if sc < bs:
			bs = sc
			tgt = q
	var vel := af * 7.0 + Vector3.UP * 4.0
	if tgt != null:
		var to: Vector3 = tgt.global_position + Vector3.UP * 0.2 - from
		var T := clampf(Vector3(to.x, 0, to.z).length() / 8.0, 0.35, 1.1)
		vel = to / T + Vector3.UP * 0.5 * 9.8 * T
	var blob = game.spawn("prop", from, {"name": "", "parts": [{"shape": "sphere", "radius": 0.2, "color": Color(1.0, 0.45, 0.08)}],
		"mass": 3.0, "fragility": 0.0, "splat": true, "splat_fx": "fire", "life": 3.0, "nograb": true, "vel": vel, "bounce": 0.0})
	blob.set_meta("lurker", pid)
	blob.set_meta("last_toucher", pid)
	splashes[pid] = splashes.get(pid, 0) + 1


func on_splat(prop, body) -> void:
	if not prop.has_meta("lurker") or body == null or not body.has_meta("is_player"):
		return
	if toast.has(body.peer_id):
		return
	var by: int = int(prop.get_meta("lurker"))
	var v: Vector3 = prop.last_v
	body.apply_central_impulse(Vector3(v.x, 0, v.z).normalized() * 2.0 * body.mass)
	if body.get("parkour") != null:
		body._parkour_off()
	last_hit[body.peer_id] = [by, _clock]
	splash_hits[by] = splash_hits.get(by, 0) + 1


func _last_perch_tick(p) -> void:
	var g = p._ground()
	if g != null and p.global_position.y - 0.85 > lava_y + 0.15:
		_last_perch[p.peer_id] = p.global_position


func _try_swap(victim) -> int:
	var vid: int = victim.peer_id
	var lh: Array = last_hit.get(vid, [0, -100.0])
	var by := int(lh[0])
	if by == 0 or by == vid or _clock - float(lh[1]) > SWAP_WINDOW or not toast.has(by) or swap_used.has(by):
		return 0
	var L = game.players_by_peer.get(by)
	if L == null or not is_instance_valid(L):
		return 0
	swap_used[by] = true
	swaps[by] = swaps.get(by, 0) + 1
	toast.erase(by)
	_unlurk(L)
	var at: Vector3 = _last_perch.get(vid, victim.global_position)
	if at.y - 0.85 < lava_y + 0.1:
		at = _dry_spot_near(at)
	respawn(L, at + Vector3.UP * 0.1)
	fire[by] = true
	_immune[by] = IMMUNE
	_touch[by] = 0.0
	game.fx("fire", at, 1.0)
	game.announce("SWAP! %s" % pname_of(by).to_upper(), true)
	return by


## The nearest dry perch on the floor of `at` or below it (never higher: no free lifts).
func _dry_spot_near(at: Vector3) -> Vector3:
	var res := at
	var bd := 1e9
	var fl := floor_of(at.y - 0.85)
	for q in perches():
		var tp: Vector3 = q.p
		if tp.y < lava_y + 0.3 or floor_of(tp.y) > fl:
			continue
		var d := Vector2(tp.x - at.x, tp.z - at.z).length() + absf(tp.y - at.y) * 0.5
		if d < bd:
			bd = d
			res = tp + Vector3.UP * 0.9
	return res


func _lurker_bot(p, pid: int, t: float) -> Dictionary:
	var pos: Vector3 = p.global_position
	var tgt = null
	var bn := -1
	for pc in pieces:
		if pc.sink or not pc.wet or not is_instance_valid(pc.e) or pc.e.dead:
			continue
		var n := 0
		for q in players():
			if not toast.has(q.peer_id) and q._ground() == pc.e:
				n += 1
		var sc := n * 10 - int(pc.e.global_position.distance_to(pos))
		if sc > bn:
			bn = sc
			tgt = pc
	var to := Vector3.ZERO
	if tgt != null:
		to = tgt.e.global_position - pos
		to.y = 0.0
	var mv := to.normalized() if to.length() > 0.4 else Vector3(sin(t + pid), 0, cos(t * 0.7 + pid)) * 0.3
	var b := 2 if to.length() < 1.2 and tgt != null else 0
	var aim := mv
	if float(_splash_cd.get(pid, 0.0)) <= 0.0 and _hash01(floor(t * 2.0) + pid) < 0.5:
		var near = null
		var nd := 9.0
		for q in players():
			if toast.has(q.peer_id):
				continue
			var d: float = q.global_position.distance_to(pos)
			if d < nd:
				nd = d
				near = q
		if near != null and fmod(t * 4.0 + pid, 2.0) < 1.0:
			aim = (near.global_position - pos).normalized()
			b |= 4
	return {"m": Vector2(mv.x, mv.z), "a": aim if aim.length() > 0.01 else Vector3.FORWARD, "b": b}


func _bounds_tick() -> void:
	var top_open := -1
	for f in NF:
		if lk[f] == 1:
			top_open = f
	for p in players():
		var pid: int = p.peer_id
		if toast.has(pid):
			continue
		var pos: Vector3 = p.global_position
		# above the highest floor whose way up is open: something launched them through a slab
		if floor_of(pos.y - 0.85) > top_open + 1 and _clock > 1.0:
			_wall_bad += 1
			respawn(p, _dry_spot_near(Vector3(pos.x, (top_open + 1) * FH + 1.0, pos.z)))
		elif absf(pos.x) > HX + 0.6 or absf(pos.z) > HZ + 0.8:
			respawn(p, _dry_spot_near(Vector3(clampf(pos.x, -HX + 1, HX - 1), pos.y, clampf(pos.z, -HZ + 1, HZ - 1))))


func timeout_winners() -> Array:
	_round_len = _clock
	return alive_ids()


func on_player_fell(p) -> void:
	if phase == "play" and not toast.has(p.peer_id):
		_toast(p, "lost")
	elif toast.has(p.peer_id):
		_to_lurker(p, Vector3.ZERO)
	else:
		respawn(p, round_spawn(p.peer_id, randi() % 8) + Vector3.UP * 0.5)


func on_slap(a, b) -> void:
	if a != null and b != null and b.get("peer_id") != null:
		last_shove[b.peer_id] = [a.peer_id, _clock]
		if b.get("parkour") != null:
			b._parkour_off()   # a slap knocks you off a ladder or out of a mantle


func voice_fx(pid: int) -> String:
	if phase in ["play", "post"] and toast.has(pid):
		return "muffled"
	if phase == "play" and fire.has(pid):
		return "panic"
	return super(pid)


# ------------------------------------------------------------------ HUD, prompts, results

func hud() -> Dictionary:
	var h := super.hud()
	var lines: Array = h.get("lines", [])
	if not lines.is_empty() and str(lines[0]).begins_with("ROUND"):
		lines.pop_front()
	h["lines"] = lines
	return h


func round_lines() -> Array:
	if phase != "play":
		return []
	var f := floor_of(maxf(lava_y, 0.0))
	return ["LAVA %s" % ("ROOF" if f >= NF else "F%d" % (f + 1)), "DRY %d/%d" % [alive_ids().size(), players().size()]]


func prompt_for(player) -> String:
	var pid: int = player.peer_id
	if pid in _cl.get("o", []):
		return "={grab} drag under    {slap} splash    swap %s" % ("used" if pid in _cl.get("sw", []) else "READY")
	if pid in _cl.get("f", []):
		return "PANTS ON FIRE"
	return ""


func results_rank() -> Dictionary:
	var d := {}
	for pid in best:
		if Net.players.has(pid) or game.players_by_peer.has(pid):
			d[pid] = int(best[pid]) + 1
	return d


func results_unit() -> String:
	return "FLOOR"


func extra_results() -> Array:
	var lines: Array = []
	for pid in best:
		if int(best[pid]) >= NF:
			note(pid, "Made it to the roof")
	award(lines, firsts, "First up: %s (%d floors first)")
	var deep := {}
	for pid in swaps:
		deep[pid] = deep.get(pid, 0) + swaps[pid] * 2
	for pid in lurker_toasts:
		deep[pid] = deep.get(pid, 0) + lurker_toasts[pid]
	award(lines, deep, "Lurker of the deep: %s (%d points of dragging people in)")
	award(lines, pushed_in, "Pushed a friend in: %s (%d toasts)", "shame")
	award(lines, first_in, "First one in: %s (%d times)", "shame")
	return lines


# ------------------------------------------------------------------ net: mode state (10 Hz)

func _send_state() -> void:
	_send_t = 0.1
	var d := {"y": snappedf(lava_y, 0.01), "lk": lk.duplicate(), "f": fire.keys(), "o": toast.keys(), "sw": swap_used.keys(),
		"p": phase == "play"}
	_fx_all("_c_state", [d])


func _fx_all(method: String, args: Array) -> void:
	if not Net.dedicated:
		callv(method, args)
	var peers := multiplayer.get_peers()
	for pid in Net.audience():
		if pid != 1 and peers.has(pid):
			callv("rpc_id", [pid, method] + args)


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_state(d: Dictionary) -> void:
	_cl = d
	var l: Array = d.get("lk", [])
	if not multiplayer.is_server():
		var ch := false
		for f in mini(l.size(), NF):
			ch = ch or lk[f] != int(l[f])
			lk[f] = int(l[f])
		if ch:
			_apply_lids()


# ------------------------------------------------------------------ client visuals

func _process(dt: float) -> void:
	if Net.lab == "lava_jump_client":
		_jnet_client(dt)
	if Net.dedicated or game == null or _lava_node == null or _cl.is_empty():
		return
	var want := float(_cl.get("y", LAVA0))
	_cl_y = lerpf(_cl_y, want, 1.0 - exp(-6.0 * dt)) if absf(_cl_y - want) < 1.0 else want
	_lava_node.position.y = _cl_y
	_lids_tick(dt)
	_light_tick()
	_pants_tick()
	_eyes_tick()
	_bubbles_tick(dt)


func _lids_tick(dt: float) -> void:
	var l: Array = _cl.get("lk", [])
	var top_open := -1
	for f in mini(l.size(), lids.size()):
		var open := int(l[f]) == 1
		if open:
			top_open = f
		for L in lids[f]:
			var piv: Node3D = L.piv
			piv.rotation.x = lerpf(piv.rotation.x, deg_to_rad(-100.0) if open else 0.0, 1.0 - exp(-5.0 * dt))
			if open != (int(_cl_lk[f]) == 1):
				if L.mat != null:
					L.mat.albedo_color = Color(0.2, 1.0, 0.35) if open else Color(0.9, 0.15, 0.1)
				if L.arrow != null:
					L.arrow.modulate = Color(0.3, 1.0, 0.4, 1.0) if open else Color(0.9, 0.2, 0.15, 0.6)
				if open and Audio.i != null:
					Audio.at("clunk", L.c, 1.0)
		_cl_lk[f] = 1 if open else 0
	# light the newest open hatches from above
	if _hole_lights.is_empty():
		for i in 3:
			var ol := OmniLight3D.new()
			ol.light_color = Color(0.6, 1.0, 0.6)
			ol.omni_range = 4.0
			ol.light_energy = 1.4
			ol.shadow_enabled = false
			add_child(ol)
			_hole_lights.append(ol)
	for i in 3:
		var ol: OmniLight3D = _hole_lights[i]
		ol.visible = top_open >= 0 and top_open < NF and i < HOLES[top_open].size()
		if ol.visible:
			var h: Array = HOLES[top_open][i]
			ol.global_position = Vector3(float(h[0]), top_open * FH + CLEAR - 0.6, float(h[1]))


func _light_tick() -> void:
	if _lava_light == null:
		_lava_light = OmniLight3D.new()
		_lava_light.light_color = Color(1.0, 0.45, 0.15)
		_lava_light.omni_range = 11.0
		_lava_light.shadow_enabled = false
		add_child(_lava_light)
	_lava_light.visible = _cl_y > -0.5
	_lava_light.global_position = Vector3(0, _cl_y + 0.6, 0)
	var tm := Time.get_ticks_msec() * 0.001
	_lava_light.light_energy = 1.2 + sin(tm * 7.0) * 0.12 + sin(tm * 2.3) * 0.18


func _pants_tick() -> void:
	var on: Array = _cl.get("f", [])
	for pid in _pants.keys():
		var p = game.players_by_peer.get(pid)
		if not on.has(pid) or p == null or not is_instance_valid(p) or not is_instance_valid(_pants[pid]):
			if is_instance_valid(_pants[pid]):
				_pants[pid].queue_free()
			_pants.erase(pid)
	for pid in on:
		if _pants.has(pid):
			continue
		var p = game.players_by_peer.get(pid)
		if p == null or not is_instance_valid(p):
			continue
		var f := Fx.Fire.new("ground")
		p.add_child(f)
		f.position = Vector3(0, -0.15, 0.3)
		f.scale = Vector3.ONE * 0.45
		f.drive(0.7)
		_pants[pid] = f


var _eyes := {}


func _eyes_tick() -> void:
	var on: Array = _cl.get("o", [])
	for pid in _eyes.keys():
		var p = game.players_by_peer.get(pid)
		if not on.has(pid) or p == null or not is_instance_valid(p) or not is_instance_valid(_eyes[pid]):
			if is_instance_valid(_eyes[pid]):
				_eyes[pid].queue_free()
			_eyes.erase(pid)
	for pid in on:
		if _eyes.has(pid):
			continue
		var p = game.players_by_peer.get(pid)
		if p == null or not is_instance_valid(p):
			continue
		var n := Node3D.new()
		var m := StandardMaterial3D.new()
		m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		m.albedo_color = Color(1.0, 0.85, 0.2)
		for x in [-0.12, 0.12]:
			var mi := MeshInstance3D.new()
			var sm := SphereMesh.new()
			sm.radius = 0.06
			sm.height = 0.12
			mi.mesh = sm
			mi.material_override = m
			mi.position = Vector3(x, 0.62, -0.34)
			n.add_child(mi)
		p.add_child(n)
		_eyes[pid] = n


var _embers: GPUParticles3D = null


func _bubbles_tick(dt: float) -> void:
	if _embers == null:
		_embers = Fx.emitter({"amount": 40, "life": 2.6, "vel": [0.4, 1.2], "spread": 25.0, "grav": Vector3(0, 0.5, 0), "damp": 0.3,
			"scale": [0.04, 0.08], "blend": "add", "box": Vector3(HX - 0.3, 0.05, HZ - 0.3),
			"colors": [[0.0, Color(1, 0.85, 0.4, 0)], [0.15, Color(1, 0.7, 0.25, 1)], [0.7, Color(1, 0.35, 0.05, 0.8)], [1.0, Color(0.8, 0.15, 0, 0)]]})
		add_child(_embers)
	_embers.emitting = _cl_y > -0.5
	_embers.global_position = Vector3(0, _cl_y + 0.05, 0)
	if _cl_y <= -0.5:
		return
	_bub_t -= dt
	if _bub_t > 0.0:
		return
	_bub_t = randf_range(0.25, 0.6)
	Fx.spawn(self, "fire", Vector3(randf_range(-HX + 0.5, HX - 0.5), _cl_y + 0.05, randf_range(-HZ + 0.5, HZ - 0.5)), randf_range(0.25, 0.45))


func _exit_tree() -> void:
	for pid in _eyes:
		if is_instance_valid(_eyes[pid]):
			_eyes[pid].queue_free()
	_eyes.clear()
	for pid in _pants:
		if is_instance_valid(_pants[pid]):
			_pants[pid].queue_free()
	_pants.clear()


# ------------------------------------------------------------------ bots

func _hash01(a: float) -> float:
	return fmod(absf(sin(a) * 43758.5453), 1.0)


var _bot_plan := {}   # pid -> {"k": floor, "r": route, "i": waypoint, "t": seconds on it, "go": clock to start}


func _plan_for(pid: int, k: int) -> Dictionary:
	var pl: Dictionary = _bot_plan.get(pid, {})
	if pl.is_empty() or int(pl.k) != k:
		var rs: Array = routes[k]
		# the least used route on this floor (ties: by a hash, so not everyone picks the same)
		var r := 0
		if not rs.is_empty():
			var use: Array = []
			for i in rs.size():
				use.append(_hash01(pid * 7.3 + k * 1.9 + i) * 0.5)
			for q in _bot_plan:
				var o: Dictionary = _bot_plan[q]
				if q != pid and int(o.get("k", -1)) == k and not toast.has(q) and int(o.r) < rs.size():
					use[int(o.r)] += 1.0
			for i in rs.size():
				if use[i] < use[r]:
					r = i
		pl = {"k": k, "r": r, "i": 0, "t": 0.0, "wait": 0.2 + _hash01(pid * 1.7 + k) * 1.6, "tries": 0}
		_bot_plan[pid] = pl
	return pl


func bot_input(pid: int, t: float) -> Dictionary:
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p):
		return {}
	if phase == "play" and toast.has(pid):
		return _lurker_bot(p, pid, t)
	if phase not in ["play", "countdown"] or toast.has(pid):
		return {"m": Vector2.ZERO, "b": 0}
	var pos: Vector3 = p.global_position
	var feet := pos.y - 0.85
	var k := floor_of(feet)
	var pl := _plan_for(pid, k)
	var rs: Array = routes[k]
	if rs.is_empty():
		return {"m": Vector2.ZERO, "b": 0}
	var route: Array = rs[int(pl.r)]
	var open: bool = k >= NF or lk[k] == 1
	if k >= NF and feet > TANK_TOP - 0.3:
		return {"m": Vector2.ZERO, "b": 0}   # on the water tower: stay put
	var dt := 1.0 / 60.0
	pl.t = float(pl.t) + dt
	var i := int(pl.i)
	if not open:
		i = 0
		pl.i = 0
		pl.t = 0.0
	elif float(pl.wait) > 0.0:
		pl.wait = float(pl.wait) - dt
		i = 0
	if i >= route.size():
		i = route.size() - 1
	var w: Dictionary = route[i]
	var target: Vector3 = w.p
	var to := Vector3(target.x - pos.x, 0, target.z - pos.z)
	var dist := to.length()
	var grounded: bool = p._ground() != null or p._feet_ground() != null
	var mv := Vector3.ZERO
	var b := 0
	match str(w.a):
		"go", "jump":
			var on_it := dist < 0.35 and absf(target.y - feet) < 0.3
			if on_it and grounded:
				if open and float(pl.wait) <= 0.0 and i + 1 < route.size():
					pl.i = i + 1
					pl.t = 0.0
			else:
				mv = to.normalized() * clampf(dist * 1.6, 0.3, 1.0)
				if grounded and (str(w.a) == "jump" and dist < 2.6 and dist > 0.4 or target.y > feet + 0.3 and dist < 1.6):
					b |= 1
		"climb":
			var n: Vector3 = w.n
			var c: Vector3 = w.c
			if p.climbing != null:
				if n == Vector3.ZERO:
					var ax := Vector3(target.x - pos.x, 0, target.z - pos.z)
					mv = ax.normalized() if ax.length() > 0.05 else Vector3.FORWARD
				else:
					var tt := n.cross(Vector3.UP)
					mv = -n + tt * clampf((c - pos).dot(tt) * 2.0, -1.0, 1.0)
					if pos.y > _B(k) + CLEAR - 1.0 and float(pl.t) > 3.0:
						mv = (-n + tt * signf((c - pos).dot(tt))).normalized()
				if float(pl.t) > 4.0:
					var cc := Vector3(c.x - pos.x, 0, c.z - pos.z)
					mv = (mv + cc.normalized()).normalized()
			else:
				mv = to.normalized() if dist > 0.05 else -n
				if grounded and dist < 2.4:
					b |= 1
		"up":
			if grounded:
				if p.linear_velocity.length() < 1.6:
					b |= 1
			elif pos.y > _B(k) + CLEAR - 0.8:
				mv = to.normalized()
	# a jump is held until the top, like a person does (parkour: letting go early cuts the jump short)
	if not grounded and p.climbing == null and p.linear_velocity.y > 0.0 and int(game.inputs.get(pid, {}).get("b", 0)) & 1:
		b |= 1
	# stuck on one waypoint: start the route again (or try another)
	if float(pl.t) > (8.0 if str(w.a) == "climb" else 6.0):
		pl.tries = int(pl.tries) + 1
		pl.i = 0
		pl.t = 0.0
		if int(pl.tries) >= 2:
			pl.r = (int(pl.r) + 1) % rs.size()
			pl.tries = 0
	var aim := mv if mv.length() > 0.01 else Vector3.FORWARD
	# shove a neighbour now and then (not while climbing)
	if p.slap_cd <= 0.0 and grounded and phase == "play" and _hash01(floor(t * 1.5) + pid * 1.7) < 0.08 and Net.lab != "lava_routes":
		for o in players():
			if o == p or toast.has(o.peer_id):
				continue
			var d: Vector3 = o.global_position - pos
			if Vector2(d.x, d.z).length() < 1.1 and absf(d.y) < 0.6:
				aim = Vector3(d.x, 0, d.z).normalized()
				b |= 4
				break
	return {"m": Vector2(mv.x, mv.z).limit_length(1.0), "a": aim, "b": b}


func _spawn_my_bots(k_n: int) -> void:
	for k in k_n:
		var pid := 950 + k
		var d := spawn_data(pid)
		d.merge({"peer": pid, "name": BOT_NAMES[k % BOT_NAMES.size()] + ("" if k < BOT_NAMES.size() else str(k)), "color": Color.from_hsv(fmod(k * 0.14 + 0.05, 1.0), 0.65, 0.95)})
		game.spawn("player", round_spawn(pid, k + 1), d)
		my_bots.append(pid)
	var i := 0
	for p in players():
		respawn(p, round_spawn(p.peer_id, i) + Vector3.UP * 0.5)
		i += 1


# ------------------------------------------------------------------ labs

var _lab := {}
var _lab_safe := {}


## lava_float: one of each kind in 0.6 m of lava on the garage floor, nobody in the way.
func _lab_float_setup() -> void:
	_lab = {}
	_lab["sofa"] = _spawn_piece("sofa", Vector3(2.5, 0, -1.5), 0.0)
	_lab["fridge"] = _spawn_piece("fridge", Vector3(5.5, 0, 1.0), 0.0)
	_lab["chair"] = _spawn_piece("armchair", Vector3(1.0, 0, 2.5), 0.0)
	_lab["bookcase"] = _spawn_piece("bookcase", Vector3(-6.0, 0, 3.0), 0.0)
	_lab["tub"] = _spawn_piece("tub", Vector3(5.0, 0, 3.2), 0.0)


func _lab_float_tick() -> void:
	lava_y = minf(0.6, 0.05 + _clock * 0.3)
	var host = game.players_by_peer.get(1)
	if host != null and _clock < 0.1:
		_to_bench(host)
	var sofa = _lab.sofa.e
	var sofa_tilt := rad_to_deg(acos(clampf(sofa.global_basis.y.dot(Vector3.UP), -1.0, 1.0))) if is_instance_valid(sofa) else 99.0
	if _clock > 3.0 and _clock < 4.0:
		lab_m["sofa_tilt_empty"] = maxf(float(lab_m.get("sofa_tilt_empty", 0.0)), sofa_tilt)
		lab_m["sofa_top_above"] = top_of_piece(_lab.sofa) - lava_y
	if _clock >= 4.0 and not lab_m.has("_dummies"):
		lab_m["_dummies"] = true
		var k := 0
		for pid in my_bots:
			var b = game.players_by_peer.get(pid)
			if b != null:
				respawn(b, sofa.global_position + sofa.global_basis.x * (0.75 - k * 0.15) + Vector3(0, 1.4 + k * 0.05, (k - 1) * 0.3))
			k += 1
	if _clock > 4.5 and _clock < 9.0:
		lab_m["sofa_tilt_loaded"] = maxf(float(lab_m.get("sofa_tilt_loaded", 0.0)), sofa_tilt)
	if _clock >= 9.0 and not lab_m.has("_off"):
		lab_m["_off"] = true
		for pid in my_bots:
			var b = game.players_by_peer.get(pid)
			if b != null:
				_to_bench(b)
	if _clock > 12.0 and _clock < 13.0:
		lab_m["sofa_tilt_after"] = sofa_tilt
	var tub = _lab.tub.e
	if is_instance_valid(tub) and _clock > 3.0 and _clock < 4.0:
		lab_m["tub_top_above"] = top_of_piece(_lab.tub) - lava_y
	var fr = _lab.fridge.e
	if (not is_instance_valid(fr) or fr.dead) and not lab_m.has("fridge_under_s"):
		lab_m["fridge_under_s"] = _clock - float(_lab.fridge.wet_t)
	var ch = _lab.chair.e
	if (not is_instance_valid(ch) or ch.dead) and not lab_m.has("chair_burnt_s"):
		lab_m["chair_burnt_s"] = _clock - float(_lab.chair.wet_t)
	if _lab.bookcase.tipped and not lab_m.has("bookcase_fell_s"):
		lab_m["bookcase_fell_s"] = _clock - float(_lab.bookcase.wet_t)
	var done := lab_m.has("fridge_under_s") and lab_m.has("chair_burnt_s") and lab_m.has("bookcase_fell_s") and lab_m.has("sofa_tilt_after")
	if done or _clock > 60.0:
		var fails: Array = []
		if float(lab_m.get("sofa_tilt_empty", 99.0)) > 8.0:
			fails.append("the empty sofa doesn't float level")
		if float(lab_m.get("sofa_top_above", -1.0)) < 0.15:
			fails.append("the sofa doesn't float")
		if float(lab_m.get("tub_top_above", -1.0)) < 0.15:
			fails.append("the tub doesn't float")
		if float(lab_m.get("sofa_tilt_loaded", 0.0)) < 15.0:
			fails.append("three people on one end didn't tip the sofa")
		if not lab_m.has("fridge_under_s") or float(lab_m.fridge_under_s) < 18.0 or float(lab_m.fridge_under_s) > 36.0:
			fails.append("fridge sink time out of range")
		if not lab_m.has("chair_burnt_s") or float(lab_m.chair_burnt_s) < 9.0 or float(lab_m.chair_burnt_s) > 15.0:
			fails.append("armchair burn time out of range")
		if not lab_m.has("bookcase_fell_s") or float(lab_m.bookcase_fell_s) > 5.0:
			fails.append("the bookcase didn't fall over")
		if not fails.is_empty():
			lab_m["FAIL"] = "; ".join(PackedStringArray(fails))
		lab_report()


## lava_touch: hot-foot then toast for the host; then a lurker splash right before a toast swaps; only once.
func _lab_touch_tick(_dt: float) -> void:
	var host = game.players_by_peer.get(1)
	if host == null or my_bots.size() < 3:
		return
	var L = game.players_by_peer.get(my_bots[0])
	var V = game.players_by_peer.get(my_bots[1])
	var W = game.players_by_peer.get(my_bots[2])
	if not lab_m.has("_placed"):
		lab_m["_placed"] = true
		respawn(host, Vector3(3.0, 1.0, 2.5))
		for q in [L, V, W]:
			_to_bench(q)
			_lab_safe[q.peer_id] = true
	lava_y = 0.05
	_clock = maxf(_clock, GRACE + 0.01)
	var t := _clock
	if fire.has(1) and not lab_m.has("hot_t"):
		lab_m["hot_t"] = t
		lab_m["pop_vy"] = host.linear_velocity.y
	if toast.has(1) and not lab_m.has("toast_t"):
		lab_m["toast_t"] = t
		lab_m["gap_s"] = t - float(lab_m.get("hot_t", t))
		lab_m["out_after"] = not alive_ids().has(1)
	if not lab_m.has("toast_t"):
		if t > 30.0:
			lab_m["FAIL"] = "no toast"
			lab_report()
		return
	var t0 := float(lab_m.toast_t)
	if t > t0 + 0.6 and not lab_m.has("lurker_ok"):
		lab_m["lurker_y"] = host.global_position.y - (lava_y - LURK_DEPTH)
		lab_m["lurker_ok"] = host.gravity_scale == 0.0 and host.collision_layer == LURK_LAYER and absf(float(lab_m.lurker_y)) < 0.2
	var iL := {"m": Vector2.ZERO, "b": 0}
	if t > t0 + 1.0 and not lab_m.has("_b"):
		lab_m["_b"] = t
		_lab_safe.erase(L.peer_id)
		_lab_safe.erase(V.peer_id)
		_toast(L, "lab")
		_to_lurker(L, Vector3(0.0, 0, 2.5))
		respawn(V, Vector3(3.0, 1.0, 2.5))
		fire[V.peer_id] = true
		_immune[V.peer_id] = 1.3
	if lab_m.has("_b") and not lab_m.has("swap_ok"):
		var tb := float(lab_m["_b"])
		if t > tb + 0.25 and t < tb + 0.35:
			iL = {"m": Vector2.ZERO, "a": (V.global_position - L.global_position).normalized(), "b": 4}
		if toast.has(V.peer_id):
			lab_m["swap_ok"] = not toast.has(L.peer_id) and fire.has(L.peer_id)
			lab_m["_c_wait"] = t
		elif t > tb + 5.0:
			lab_m["swap_ok"] = false
	if lab_m.has("_c_wait") and not toast.has(L.peer_id) and t > float(lab_m["_c_wait"]) + 0.5:
		_toast(L, "lab")
	if lab_m.has("_c_wait") and toast.has(L.peer_id) and not lab_m.has("_c"):
		lab_m["_c"] = t
		_lab_safe.erase(W.peer_id)
		_to_lurker(L, Vector3(0.0, 0, 3.5))
		respawn(W, Vector3(3.0, 1.0, 3.5))
		fire[W.peer_id] = true
		_immune[W.peer_id] = 3.8
	if lab_m.has("_c") and not lab_m.has("once_ok"):
		var tc := float(lab_m["_c"])
		if t > tc + 2.75 and t < tc + 2.85:
			iL = {"m": Vector2.ZERO, "a": (W.global_position - L.global_position).normalized(), "b": 4}
		if toast.has(W.peer_id):
			lab_m["once_ok"] = toast.has(L.peer_id) and int(swaps.get(L.peer_id, 0)) == 1
			lab_m["w_hit_by_L"] = int(last_hit.get(W.peer_id, [0])[0]) == L.peer_id
	game.inputs[L.peer_id] = iL
	for q in [V, W]:
		game.inputs[q.peer_id] = {"m": Vector2.ZERO, "b": 0}
	if lab_m.has("once_ok") or t > t0 + 20.0:
		var fails: Array = []
		if not lab_m.has("hot_t"):
			fails.append("no hot-foot")
		if float(lab_m.get("pop_vy", 0.0)) < 4.0:
			fails.append("the hot-foot didn't pop you up")
		if float(lab_m.get("gap_s", 0.0)) < IMMUNE - 0.05:
			fails.append("toasted before the hot-foot immunity ran out")
		if not lab_m.get("out_after", false):
			fails.append("toasted but still counted as dry")
		if not lab_m.get("lurker_ok", false):
			fails.append("a toasted player isn't swimming in the lava as a lurker")
		if not lab_m.get("swap_ok", false):
			fails.append("a lurker splash right before a toast didn't swap them")
		if not lab_m.get("once_ok", false):
			fails.append("a lurker swapped twice (or the second victim wasn't toasted)")
		if not lab_m.get("w_hit_by_L", false):
			fails.append("the second splash didn't hit")
		if not fails.is_empty():
			lab_m["FAIL"] = "; ".join(PackedStringArray(fails))
		lab_report()


## lava_pace: the schedule on its own (pure maths, someone always below): when each floor opens, how long
## each window is, when the lava reaches the roof and when it drowns the water tower.
func _lab_pace() -> void:
	var y := LAVA0
	var t := GRACE
	var opens: Array = []
	var pause := 0.0
	var f_next := 0
	var roof_t := -1.0
	var tank_t := -1.0
	while y < TANK_TOP + 0.5 and t < 1000.0:
		var dt := 0.05
		if pause > 0.0:
			pause -= dt
		else:
			y += lava_rate(y, true) * dt
		t += dt
		if f_next < NF and y >= f_next * FH + OPEN_H:
			opens.append(snappedf(t, 0.1))
			f_next += 1
			pause = PAUSE
		if roof_t < 0.0 and y >= NF * FH + OPEN_H:
			roof_t = t
		if tank_t < 0.0 and y >= TANK_TOP:
			tank_t = t
	var windows: Array = []
	for i in opens.size():
		var next_t: float = opens[i + 1] if i + 1 < opens.size() else roof_t
		windows.append(snappedf(next_t - float(opens[i]), 0.1))
	lab_m = {"opens": opens, "windows": windows, "roof_s": snappedf(roof_t, 0.1), "tank_s": snappedf(tank_t, 0.1),
		"round_time": round_time if round_time < 900 else ROUND_SECS}
	var fails: Array = []
	if roof_t < 150.0 or roof_t > 230.0:
		fails.append("the lava reaches the roof at %.0f s (want 150-230)" % roof_t)
	if tank_t > ROUND_SECS - 10.0:
		fails.append("the clock runs out before the lava tops the water tower")
	for i in windows.size():
		if float(windows[i]) < 12.0:
			fails.append("floor %d's window is only %.1f s" % [i + 1, float(windows[i])])
	for i in range(1, windows.size()):
		if float(windows[i]) > float(windows[i - 1]) + 0.05:
			fails.append("floor %d is slower than the one below" % (i + 1))
	if not fails.is_empty():
		lab_m["FAIL"] = "; ".join(PackedStringArray(fails))
	lab_report()


## lava_routes: one bot on every route of every floor (lava out of the way, hatches open): each must stand on
## the next floor within 20 s.
var _lr := {}


func _lab_routes_setup() -> void:
	for f in NF:
		lk[f] = 1
	_apply_lids()
	lava_y = -20.0
	var bots := my_bots.duplicate()
	var host = game.players_by_peer.get(1)
	if host != null:
		_to_bench(host)
		_lab_safe[1] = true
	var i := 0
	for k in NF + 1:
		for r in routes[k].size():
			if i >= bots.size():
				break
			var pid: int = bots[i]
			var b = game.players_by_peer.get(pid)
			var w0: Dictionary = routes[k][r][0]
			respawn(b, (w0.p as Vector3) + Vector3.UP * 0.95)
			_bot_plan[pid] = {"k": k, "r": r, "i": 0, "t": 0.0, "wait": 0.6, "tries": 0}
			_lr[pid] = {"k": k, "r": r, "done": -1.0}
			_lab_safe[pid] = true
			i += 1


func _lab_routes_tick(_dt: float) -> void:
	lava_y = -20.0
	var left := 0
	for pid in _lr:
		var e: Dictionary = _lr[pid]
		var p = game.players_by_peer.get(pid)
		if p == null:
			continue
		if float(e.done) >= 0.0:
			game.inputs[pid] = {"m": Vector2.ZERO, "b": 0}
			continue
		var k := int(e.k)
		var feet: float = p.global_position.y - 0.85
		if OS.get_environment("LAVA_TRACE") == "F%dr%d" % [k + 1, int(e.r)] and fmod(_clock, 0.2) < _dt:
			var pl0: Dictionary = _bot_plan.get(pid, {})
			print("t%.1f pos(%.2f,%.2f,%.2f) v(%.1f,%.1f,%.1f) clb%s mant%s plan i%s t%.1f in%s" % [_clock, p.global_position.x, feet - k * FH, p.global_position.z,
				p.linear_velocity.x, p.linear_velocity.y, p.linear_velocity.z, p.climbing != null, not p._mantle.is_empty(), str(pl0.get("i")), float(pl0.get("t", 0.0)), str(game.inputs.get(pid, {}))] + " kn%.1f lock%s g%s rise%s tilt%.2f" % [p.knocked, p.axis_lock_angular_x, p._ground() != null, p._pk_rise, p.global_basis.y.angle_to(Vector3.UP)])
		var goal :=TANK_TOP - 0.1 if k >= NF else (k + 1) * FH - 0.1
		if feet >= goal and (p._ground() != null or p._feet_ground() != null):
			e.done = _clock
			_bot_plan[pid] = {"k": 99, "r": 0, "i": 0, "t": 0.0, "wait": 999.0, "tries": 0}
		else:
			# keep the bot on its own route (bot_input re-plans by the floor it's on)
			var pl: Dictionary = _bot_plan.get(pid, {})
			if int(pl.get("k", -1)) != floor_of(feet):
				_bot_plan[pid] = {"k": floor_of(feet), "r": int(e.r) if floor_of(feet) == k else 0, "i": 0, "t": 0.0, "wait": 0.0, "tries": 0}
			pl = _bot_plan[pid]
			if floor_of(feet) == k:
				pl.r = int(e.r)
				pl.tries = 0
			left += 1
	if left == 0 or _clock > 22.0:
		var fails: Array = []
		var times := {}
		for pid in _lr:
			var e: Dictionary = _lr[pid]
			var key := "%s r%d" % ["roof" if int(e.k) >= NF else "F%d" % (int(e.k) + 1), int(e.r)]
			if float(e.done) < 0.0:
				fails.append(key)
				times[key] = -1
			else:
				times[key] = snappedf(float(e.done), 0.1)
		lab_m = {"routes": _lr.size(), "made_it": _lr.size() - fails.size(), "times": times}
		if not fails.is_empty():
			lab_m["FAIL"] = "a bot couldn't climb: " + ", ".join(PackedStringArray(fails))
		lab_report()


## lava_unstuck: unstuck never lifts you to a higher floor, and puts you on a dry perch.
func _lab_unstuck() -> void:
	var host = game.players_by_peer.get(1)
	var fails: Array = []
	var n := 0
	for k in NF:
		lava_y = k * FH + 0.5
		for pt in [Vector3(0, k * FH + 0.95, 0), Vector3(-6.0, k * FH + 0.95, -3.0), Vector3(6.0, k * FH + 0.95, 3.0)]:
			respawn(host, pt)
			_last_perch.erase(1)
			var at := unstuck_point(host)
			n += 1
			if floor_of(at.y - 0.85) > k:
				fails.append("floor %d -> %.1f" % [k + 1, at.y])
			elif at.y - 0.85 < lava_y + 0.1:
				fails.append("floor %d: into the lava" % (k + 1))
	lava_y = LAVA0
	lab_m = {"checked": n}
	if not fails.is_empty():
		lab_m["FAIL"] = "; ".join(PackedStringArray(fails))
	lab_report()


# ------------------------------------------------------------------ lava_moves: the parkour test rig
## A row of test pieces at x = 60 (only built for this lab). The host runs one test after another.
const RIG := Vector3(60, 0, 0)
var _mv_i := -1
var _mv_t := 0.0
var _mv := {}
var _mv_res := {}


func _build_moves_rig() -> void:
	Build.box(self, Vector3(90, 1, 40), RIG + Vector3(15, -0.5, 0), Color(0.5, 0.6, 0.45))
	Build.box(self, Vector3(3, 2.2, 1), RIG + Vector3(0, 1.1, -3), WHITE)            # ledge 2.2
	Build.box(self, Vector3(3, 2.6, 1), RIG + Vector3(5, 1.3, -3), WHITE)            # ledge 2.6
	Build.box(self, Vector3(3, 3.4, 1), RIG + Vector3(10, 1.7, -3), WHITE)           # 3.4: too high
	Build.box(self, Vector3(2, 1.0, 2), RIG + Vector3(15, 0.5, -3), WOOD)            # waist-high box
	Build.box(self, Vector3(2, 1.0, 4), RIG + Vector3(20, 0.5, 0), WOOD)             # ledge for coyote / edge jumps
	Build.box(self, Vector3(3, 6.0, 1), RIG + Vector3(25, 3.0, -3), WHITE)           # ladder wall (top 6)
	_climb_vol(RIG + Vector3(25, 3.15, -2.38), Vector3(0.8, 6.3, 0.45), Vector3(0, 0, 1), 6.3)
	Build.box(self, Vector3(2, 4.5, 2), RIG + Vector3(30, 2.25, -3), WHITE)          # rope tower (top 4.5)
	_climb_vol(RIG + Vector3(30, 2.6, -1.3), Vector3(0.3, 2.8, 0.3), Vector3.ZERO, 4.8)
	Build.box(self, Vector3(3, 6.0, 1), RIG + Vector3(35, 3.0, -3), WHITE)           # wall-stick wall
	Build.box(self, Vector3(0.6, 0.12, 0.6), RIG + Vector3(40, 1.4, -1.6), WOOD)     # a small perch to land on


## [name, parkour, start, seconds, input(t) -> [move Vector2, buttons]]
## Parkour tests hold jump (0.6 s): a parkour jump is as high as you hold it (a 0.06 s tap is a short hop).
func _moves_tests() -> Array:
	var up := Vector2(0, -1)
	return [
		["jump_h", false, RIG + Vector3(0, 0.95, 2), 1.6, func(t): return [Vector2.ZERO, 1 if t > 0.3 and t < 0.36 else 0]],
		["jump_h_pk", true, RIG + Vector3(0, 0.95, 2), 1.6, func(t): return [Vector2.ZERO, 1 if t > 0.3 and t < 0.9 else 0]],
		["mantle_22", true, RIG + Vector3(0, 0.95, -1.6), 2.0, func(t): return [up if t > 0.2 and not _mv.has("stop") else Vector2.ZERO, 1 if t > 0.3 and t < 0.9 else 0]],
		["mantle_26", true, RIG + Vector3(5, 0.95, -1.6), 2.0, func(t): return [up if t > 0.2 and not _mv.has("stop") else Vector2.ZERO, 1 if t > 0.3 and t < 0.9 else 0]],
		["mantle_26_run", true, RIG + Vector3(5, 0.95, 2.5), 2.5, func(t): return [up if t > 0.2 and not _mv.has("stop") else Vector2.ZERO, 1 if t > 0.95 and t < 1.6 else 0]],
		["mantle_34", true, RIG + Vector3(10, 0.95, -1.6), 2.0, func(t): return [up if t > 0.2 and not _mv.has("stop") else Vector2.ZERO, 1 if t > 0.3 and t < 0.9 else 0]],
		["no_mantle_off", false, RIG + Vector3(0, 0.95, -1.6), 2.0, func(t): return [up if t > 0.2 and not _mv.has("stop") else Vector2.ZERO, 1 if t > 0.3 and t < 0.36 else 0]],
		["step_10", true, RIG + Vector3(15, 0.95, 0.2), 2.0, func(t): return [up if t > 0.2 and not _mv.has("stop") else Vector2.ZERO, 0]],
		["coyote", false, RIG + Vector3(20.4, 1.95, 0), 1.6, func(t): return [Vector2(1, 0) if t > 0.2 else Vector2.ZERO, 16 | (1 if _mv.get("left_t", 99.0) + 0.08 < t and t < _mv.get("left_t", 99.0) + 0.14 else 0)]],
		["coyote_late", false, RIG + Vector3(20.4, 1.95, 0), 1.6, func(t): return [Vector2(1, 0) if t > 0.2 else Vector2.ZERO, 16 | (1 if _mv.get("left_t", 99.0) + 0.3 < t and t < _mv.get("left_t", 99.0) + 0.36 else 0)]],
		["buffer", false, RIG + Vector3(0, 0.95, 2), 2.0, func(t): return [Vector2.ZERO, 1 if (t > 0.3 and t < 0.36) or (_mv.get("fall_t", 99.0) < t and t < _mv.get("fall_t", 99.0) + 0.06) else 0]],
		["edge_jump", false, RIG + Vector3(21.12, 1.9, 0), 1.2, func(t): return [Vector2.ZERO, 1 if t > 0.25 and t < 0.31 else 0]],
		["ladder", true, RIG + Vector3(25, 0.95, -1.4), 5.0, func(t): return [up if t > 0.2 and not _mv.has("stop") else Vector2.ZERO, 0]],
		["rope", true, RIG + Vector3(30, 0.95, 0.6), 5.0, func(t): return [up if t > 0.2 and not _mv.has("stop") else Vector2.ZERO, 1 if t > 0.3 and t < 0.9 else 0]],
		["rope_leap", true, RIG + Vector3(30, 0.95, 0.6), 3.0, func(t): return [up if t > 0.2 and t < 1.2 else (Vector2(0, 1) if t >= 1.2 else Vector2.ZERO), 1 if (t > 0.3 and t < 0.9) or (t > 1.2 and t < 1.26) else 0]],
		["air_off", false, RIG + Vector3(45, 0.95, 2), 1.3, func(t): return [Vector2(1, 0) if t > 0.55 and t < 0.85 else Vector2.ZERO, 1 if t > 0.3 and t < 0.36 else 0]],
		["air_pk", true, RIG + Vector3(45, 0.95, 2), 1.3, func(t): return [Vector2(1, 0) if t > 0.55 and t < 0.85 else Vector2.ZERO, 1 if t > 0.3 and t < 0.9 else 0]],
		["wall_off", false, RIG + Vector3(35, 0.95, -1.7), 2.5, func(t): return [up if t > 0.2 and not _mv.has("stop") else Vector2.ZERO, 1 if t > 0.3 and t < 0.36 else 0]],
		["wall_pk", true, RIG + Vector3(35, 0.95, -1.7), 2.5, func(t): return [up if t > 0.2 and not _mv.has("stop") else Vector2.ZERO, 1 if t > 0.3 and t < 0.9 else 0]],
		["perch_land", true, RIG + Vector3(40, 0.95, 0.6), 2.0, func(t): return [up if t > 0.2 and t < 0.75 else Vector2.ZERO, 1 if t > 0.3 and t < 0.9 else 0]],
	]


func _lab_moves_tick(dt: float) -> void:
	var host = game.players_by_peer.get(1)
	if host == null:
		return
	_lab_safe[1] = true
	lava_y = -20.0
	var tests := _moves_tests()
	if _mv_i < 0 or _mv_t > float(tests[_mv_i][3]):
		if _mv_i >= 0:
			_moves_finish(tests[_mv_i][0], host)
		_mv_i += 1
		_mv_t = 0.0
		_mv = {"y0": 0.0, "max_y": -99.0, "jumps0": host.pk_stats.jumps, "mant0": host.pk_stats.mantles}
		if _mv_i >= tests.size():
			_moves_report()
			return
		host.parkour = tests[_mv_i][1]
		host._parkour_off()
		respawn(host, tests[_mv_i][2])
		host.global_basis = Basis()
		_mv["y0"] = (tests[_mv_i][2] as Vector3).y
		_mv["start"] = tests[_mv_i][2]
		return
	_mv_t += dt
	var T: Array = tests[_mv_i]
	var io: Array = (T[4] as Callable).call(_mv_t)
	game.inputs[1] = {"m": io[0], "b": io[1]}
	var pos: Vector3 = host.global_position
	_mv["max_y"] = maxf(float(_mv.max_y), pos.y)
	var g: bool = host._ground() != null
	if OS.has_environment("LAVA_DEBUG") and fmod(_mv_t, 0.1) < dt:
		print("%s t%.2f pos(%.2f,%.2f,%.2f) v(%.1f,%.1f,%.1f) g%s clb%s mant%s in%s" % [T[0], _mv_t, pos.x - RIG.x, pos.y, pos.z, host.linear_velocity.x,
			host.linear_velocity.y, host.linear_velocity.z, g, host.climbing != null, not host._mantle.is_empty(), str(io)])
	if str(T[0]).begins_with("coyote") and not _mv.has("left_t") and pos.x > RIG.x + 21.0 + 0.4 and not g:
		_mv["left_t"] = _mv_t
	if str(T[0]) == "buffer" and _mv_t > 0.5 and not _mv.has("fall_t") and host.linear_velocity.y < -1.0 and pos.y < float(_mv.y0) + 0.5:
		_mv["fall_t"] = _mv_t
	if str(T[0]) == "ladder" and not _mv.has("top_t") and pos.y - 0.85 > 5.9 and g:
		_mv["top_t"] = _mv_t
		_mv["stop"] = true
	if str(T[0]).begins_with("rope") and not _mv.has("top_t") and pos.y - 0.85 > 4.4 and g:
		_mv["top_t"] = _mv_t
		_mv["stop"] = true
	if str(T[0]).begins_with("coyote") and _mv.has("left_t") and host.linear_velocity.y > 3.0 and pos.y > 1.3:
		_mv["air_jump"] = true
	if _mv_t < 0.29:
		_mv["y0"] = pos.y
	if str(T[0]).begins_with("air") and _mv_t > 0.84 and not _mv.has("vx"):
		_mv["vx"] = host.linear_velocity.x
	if str(T[0]).begins_with("wall") and _mv_t > 0.4:
		if g and not _mv.has("down_t"):
			_mv["down_t"] = _mv_t
	if str(T[0]) == "rope_leap" and _mv_t > 1.3 and _mv_t < 1.6:
		_mv["leap_v"] = maxf(float(_mv.get("leap_v", 0.0)), host.linear_velocity.z)
	if str(T[0]).begins_with("mantle") or str(T[0]) == "step_10" or str(T[0]) == "no_mantle_off":
		if not _mv.has("on_t") and g and pos.y - 0.85 > 0.8:
			_mv["on_t"] = _mv_t
			_mv["stop"] = true


func _moves_finish(name: String, host) -> void:
	var feet: float = host.global_position.y - 0.85
	var rise := float(_mv.max_y) - float(_mv.y0)
	var jumps: int = int(host.pk_stats.jumps) - int(_mv.jumps0)
	var r := {}
	match name:
		"jump_h", "jump_h_pk":
			r = {"rise_m": snappedf(rise, 0.01)}
		"mantle_22", "mantle_26", "mantle_26_run", "mantle_34", "no_mantle_off", "step_10":
			r = {"on_top": _mv.has("on_t"), "feet": snappedf(feet, 0.01), "t": snappedf(float(_mv.get("on_t", -1.0)), 0.01), "mantles": int(host.pk_stats.mantles) - int(_mv.mant0)}
		"coyote", "coyote_late":
			r = {"jumped": _mv.has("air_jump"), "rise_after_edge": snappedf(rise, 0.01)}
		"buffer":
			r = {"jumps": jumps}
		"edge_jump":
			r = {"jumped": jumps > 0, "rise": snappedf(rise, 0.01)}
		"ladder", "rope", "rope_leap":
			r = {"top_t": snappedf(float(_mv.get("top_t", -1.0)), 0.01), "feet": snappedf(feet, 0.01)}
			if name == "rope_leap":
				r["leap_vz"] = snappedf(float(_mv.get("leap_v", 0.0)), 0.01)
		"air_off", "air_pk":
			r = {"vx": snappedf(float(_mv.get("vx", 0.0)), 0.01)}
		"wall_off", "wall_pk":
			r = {"down_t": snappedf(float(_mv.get("down_t", 9.0)), 0.01), "rise": snappedf(rise, 0.01)}
		"perch_land":
			r = {"on_perch": feet > 1.3 and feet < 1.6, "feet": snappedf(feet, 0.01)}
	_mv_res[name] = r


func _moves_report() -> void:
	lab_m = _mv_res.duplicate()
	var f: Array = []
	var R := _mv_res
	var jh := float(R.jump_h.rise_m)
	if jh < 1.2 or jh > 1.6:
		f.append("jump height %.2f m" % jh)
	var jp := float(R.jump_h_pk.rise_m)
	if jp < 1.3 or jp > 1.65:
		f.append("parkour jump height %.2f m (held)" % jp)
	if not R.mantle_22.on_top:
		f.append("no mantle onto a 2.2 m ledge")
	if not R.mantle_26.on_top:
		f.append("no mantle onto a 2.6 m ledge")
	if not R.mantle_26_run.on_top:
		f.append("no running mantle onto 2.6 m")
	if R.mantle_34.on_top:
		f.append("mantled a 3.4 m wall (too high)")
	if R.no_mantle_off.on_top:
		f.append("mantle without parkour")
	if not R.step_10.on_top or float(R.step_10.t) > 1.4:
		f.append("walking into a 1 m box doesn't climb it within 1.4 s")
	if not R.coyote.jumped:
		f.append("no coyote jump 0.08 s after the edge")
	if R.coyote_late.jumped:
		f.append("a jump 0.3 s after the edge (coyote too long)")
	if int(R.buffer.jumps) < 2:
		f.append("a jump pressed just before landing was lost (buffer)")
	if not R.edge_jump.jumped:
		f.append("can't jump standing on an edge")
	if float(R.ladder.top_t) < 0.0 or float(R.ladder.top_t) > 4.0:
		f.append("6 m ladder: top at %.2f s" % float(R.ladder.top_t))
	if float(R.rope.top_t) < 0.0 or float(R.rope.top_t) > 4.0:
		f.append("rope: top at %.2f s" % float(R.rope.top_t))
	if float(R.rope_leap.leap_vz) < 2.5:
		f.append("no leap off the rope")
	if float(R.air_pk.vx) < 1.4 * float(R.air_off.vx):
		f.append("parkour air control isn't better")
	for w in ["wall_off", "wall_pk"]:
		if float(R[w].down_t) > 1.6:
			f.append("%s: sticks to the wall" % w)
		if float(R[w].rise) < 0.9 * (jp if w == "wall_pk" else jh):
			f.append("%s: a jump against a wall loses height (%.2f m)" % [w, float(R[w].rise)])
	if not R.perch_land.on_perch:
		f.append("couldn't land on a 0.6 m perch")
	if not f.is_empty():
		lab_m["FAIL"] = "; ".join(PackedStringArray(f))
	lab_report()


# ------------------------------------------------------------------ lava_jump_feel: platformer jump numbers
## Parkour on, on the open ground of the moves rig (lane z = +10, running +x). Each test: a run-up, a jump,
## then what happens up to SETTLE s after landing. [name, start x, seconds, input(t) -> [move, buttons]]
## Measures take-off speed, rise, air time, distance, speed at landing, slide after landing, turnaround.
var _jf_i := -1
var _jf_t := 0.0
var _jf := {}
var _jf_res := {}


func _feel_tests() -> Array:
	var fwd := Vector2(1, 0)
	var J := 1
	var S := 16
	return [
		# standing: hold jump (full height) / tap it (short hop)
		["stand_hold", -20.0, 2.0, func(t): return [Vector2.ZERO, J if t > 0.3 and t < 1.0 else 0]],
		["stand_tap", -20.0, 2.0, func(t): return [Vector2.ZERO, J if t > 0.3 and t < 0.35 else 0]],
		# running jumps: 1.2 s run-up, jump held 0.6 s, stick held forward the whole way
		["walk_jump", -24.0, 3.0, func(t): return [fwd if t < 2.2 else Vector2.ZERO, J if t > 1.2 and t < 1.8 else 0]],
		["sprint_jump", -24.0, 3.0, func(t): return [fwd if t < 2.2 else Vector2.ZERO, S | (J if t > 1.2 and t < 1.8 else 0)]],
		# sprint jump, then let go of everything at take-off (momentum, and the stop after landing)
		["sprint_let_go", -24.0, 3.5, func(t): return [fwd if t < 1.2 else Vector2.ZERO, (S if t < 1.2 else 0) | (J if t > 1.2 and t < 1.8 else 0)]],
		# sprint jump, pull the stick back in the air (air braking)
		["sprint_brake", -24.0, 3.0, func(t): return [fwd if t < 1.25 else -fwd, (S if t < 1.25 else 0) | (J if t > 1.2 and t < 1.8 else 0)]],
		# sprint, then reverse the stick on the ground (turnaround)
		["turnaround", -24.0, 2.5, func(t): return [fwd if t < 1.2 else -fwd, S]],
	]


func _lab_feel_tick(dt: float) -> void:
	var host = game.players_by_peer.get(1)
	if host == null:
		return
	_lab_safe[1] = true
	lava_y = -20.0
	var tests := _feel_tests()
	if OS.has_environment("LAVA_FEEL_ONLY"):   # (frame strips: one test only)
		tests = tests.filter(func(T): return str(T[0]) == OS.get_environment("LAVA_FEEL_ONLY"))
	if _jf_i < 0 or _jf_t > float(tests[_jf_i][2]):
		if _jf_i >= 0:
			_feel_finish(tests[_jf_i][0])
		_jf_i += 1
		_jf_t = 0.0
		if _jf_i >= tests.size():
			if OS.has_environment("LAVA_FEEL_ONLY"):
				lab_m = _jf_res.duplicate()
				lab_report()
				return
			_feel_report()
			return
		host.parkour = true
		host._parkour_off()
		var at := RIG + Vector3(float(tests[_jf_i][1]), 0.95, 10.0)
		respawn(host, at)
		host.global_basis = Basis()
		host.linear_velocity = Vector3.ZERO
		_jf = {"jumps0": int(host.pk_stats.jumps), "y0": at.y, "max_y": -99.0}
		return
	_jf_t += dt
	var T: Array = tests[_jf_i]
	var io: Array = (T[3] as Callable).call(_jf_t)
	game.inputs[1] = {"m": io[0], "b": io[1]}
	var pos: Vector3 = host.global_position
	var v: Vector3 = host.linear_velocity
	var hs := Vector2(v.x, v.z).length()
	var g: bool = host._ground() != null
	_jf["tilt"] = maxf(float(_jf.get("tilt", 0.0)), rad_to_deg(host.global_basis.y.angle_to(Vector3.UP)))
	if OS.has_environment("LAVA_DEBUG") and fmod(_jf_t, 0.05) < dt:
		print("%s t%.2f x%.2f y%.2f v(%.2f,%.2f) g%s in%s" % [T[0], _jf_t, pos.x - RIG.x, pos.y, v.x, v.y, g, str(io)])
	# LAVA_STRIP=dir (a window run, not headless): a frame every 4 ticks from 0.9 s to 2.4 s (run-up, jump, landing)
	if OS.has_environment("LAVA_STRIP") and _jf_t > 0.9 and _jf_t < 2.4 and int(_jf_t * 60.0) % 4 == 0:
		var img := get_viewport().get_texture().get_image()
		img.save_png("%s/%s_%03d.png" % [OS.get_environment("LAVA_STRIP"), str(T[0]), int(_jf_t * 60.0)])
	var jumped: bool = int(host.pk_stats.jumps) > int(_jf.jumps0)
	if not jumped:
		_jf["y0"] = pos.y
		_jf["pre_hs"] = hs
	elif not _jf.has("off_t"):
		_jf["off_t"] = _jf_t
		_jf["off_x"] = pos.x
		_jf["off_hs"] = float(_jf.get("pre_hs", hs))
	if jumped and not _jf.has("land_t"):
		_jf["max_y"] = maxf(float(_jf.max_y), pos.y)
		if _jf_t - float(_jf.off_t) > 0.15:
			_jf["min_air_hs"] = minf(float(_jf.get("min_air_hs", 99.0)), hs)
		if g and v.y <= 0.1 and _jf_t - float(_jf.off_t) > 0.15:
			_jf["land_t"] = _jf_t
			_jf["land_x"] = pos.x
			_jf["land_hs"] = hs
			_jf["land_vx"] = v.x
	if _jf.has("land_t") and not _jf.has("stop_x") and hs < 0.3:
		_jf["stop_x"] = pos.x
		_jf["stop_t"] = _jf_t
	if str(T[0]) == "turnaround":
		if _jf_t < 1.2:
			_jf["top_vx"] = v.x
		elif not _jf.has("back_t") and v.x < -SPEED_WALK * 0.9:
			_jf["back_t"] = _jf_t - 1.2


const SPEED_WALK := 5.5


func _feel_finish(name: String) -> void:
	var r := {}
	if name == "turnaround":
		r = {"top_vx": snappedf(float(_jf.get("top_vx", 0.0)), 0.01), "back_t": snappedf(float(_jf.get("back_t", 9.0)), 0.01)}
	else:
		r = {"rise": snappedf(float(_jf.max_y) - float(_jf.y0), 0.01),
			"air_t": snappedf(float(_jf.get("land_t", 9.0)) - float(_jf.get("off_t", 0.0)), 0.01),
			"off_hs": snappedf(float(_jf.get("off_hs", 0.0)), 0.01),
			"min_air_hs": snappedf(float(_jf.get("min_air_hs", 0.0)), 0.01),
			"land_hs": snappedf(float(_jf.get("land_hs", 0.0)), 0.01),
			"dist": snappedf(float(_jf.get("land_x", 0.0)) - float(_jf.get("off_x", 0.0)), 0.01),
			"slide": snappedf(float(_jf.get("stop_x", 99.0)) - float(_jf.get("land_x", 0.0)), 0.01)}
	r["tilt_deg"] = snappedf(float(_jf.get("tilt", 0.0)), 0.1)
	_jf_res[name] = r


func _feel_report() -> void:
	lab_m = _jf_res.duplicate()
	var R := _jf_res
	var f: Array = []
	if not OS.has_environment("LAVA_FEEL_NOCHECK"):
		var h := float(R.stand_hold.rise)
		if h < 1.35 or h > 1.65:
			f.append("full jump %.2f m (want 1.35-1.65: the tower's steps are built for ~1.4)" % h)
		if float(R.stand_tap.rise) > 0.6 * h:
			f.append("a tap isn't a short hop (%.2f m vs %.2f m)" % [float(R.stand_tap.rise), h])
		if float(R.stand_tap.rise) < 0.25:
			f.append("a tap barely leaves the ground (%.2f m)" % float(R.stand_tap.rise))
		if float(R.stand_hold.air_t) > 1.0:
			f.append("floaty: %.2f s in the air for a standing jump" % float(R.stand_hold.air_t))
		var sj: Dictionary = R.sprint_jump
		if float(sj.land_hs) < 0.9 * float(sj.off_hs):
			f.append("sprint speed lost in the air (%.2f -> %.2f m/s)" % [float(sj.off_hs), float(sj.land_hs)])
		if float(sj.dist) < 1.25 * float(R.walk_jump.dist):
			f.append("a sprint jump doesn't go much further than a walking one (%.2f vs %.2f m)" % [float(sj.dist), float(R.walk_jump.dist)])
		if float(sj.rise) < float(R.stand_hold.rise) - 0.02:
			f.append("a sprint jump is lower than a standing one")
		var lg: Dictionary = R.sprint_let_go
		if float(lg.land_hs) < 0.75 * float(lg.off_hs):
			f.append("no stick in the air brakes you hard (%.2f -> %.2f m/s)" % [float(lg.off_hs), float(lg.land_hs)])
		if float(lg.slide) > 1.0:
			f.append("slides %.2f m after landing" % float(lg.slide))
		if float(R.sprint_brake.dist) > 0.7 * float(sj.dist):
			f.append("pulling back in the air doesn't slow you (%.2f vs %.2f m)" % [float(R.sprint_brake.dist), float(sj.dist)])
		for k in R:
			if float(R[k].tilt_deg) > 3.0:
				f.append("%s: the body tilts %.1f deg (parkour players stand straight)" % [k, float(R[k].tilt_deg)])
		if float(R.turnaround.back_t) > 0.45:
			f.append("slow turnaround on the ground (%.2f s)" % float(R.turnaround.back_t))
	if not f.is_empty():
		lab_m["FAIL"] = "; ".join(PackedStringArray(f))
	lab_report()


# ------------------------------------------------------------------ lava_jump_net: a real --join client
## The host spawns a headless `--join` client (--lab=lava_jump_client) that presses the real "jump" action
## (Input.action_press, so it goes through game.gd's input path and ENet): holds and taps, one jump every
## 1.5 s. The server puts that player on the rig's open ground and measures each jump's rise. Pass: the held
## jumps are full height, the taps are short hops (the release reached the server).
var _jn := {"t": 0.0, "pid": 0, "kid": 0, "jumps": [], "cur": {}, "log": ""}
const JN_SEQ := [0.6, 0.05, 0.6, 0.05, 0.3, 0.6]   # how long the client holds jump, jump by jump
var _jc_t := -1.0


func _lab_jnet_tick(dt: float) -> void:
	_jn.t = float(_jn.t) + dt
	lava_y = -20.0
	if game.players_by_peer.has(1):
		_lab_safe[1] = true
	if int(_jn.kid) == 0:
		var path := ProjectSettings.globalize_path("user://lab_lavajump%s.log" % Net.Wallet.lab_tag())
		DirAccess.remove_absolute(path)
		_jn.log = path
		var args := PackedStringArray(["--headless", "--fixed-fps", "60", "--log-file", path])
		if OS.has_feature("editor"):
			args.append_array(["--path", ProjectSettings.globalize_path("res://")])
		args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=Jumper", "--lab=lava_jump_client"])
		_jn.kid = OS.create_process(OS.get_executable_path(), args)
	if int(_jn.pid) == 0:
		for pid in game.players_by_peer:
			if int(pid) != 1:
				_jn.pid = int(pid)
				var p = game.players_by_peer[pid]
				p.parkour = true
				respawn(p, RIG + Vector3(-20, 0.95, 14))
				_jn["j0"] = int(p.pk_stats.jumps)
				_jn["t_in"] = _jn.t
	else:
		var p = game.players_by_peer.get(int(_jn.pid))
		if p != null:
			_lab_safe[int(_jn.pid)] = true
			var held: bool = int(game.inputs.get(int(_jn.pid), {}).get("b", 0)) & 1
			var c: Dictionary = _jn.cur
			if int(p.pk_stats.jumps) > int(_jn.j0):
				_jn.j0 = int(p.pk_stats.jumps)
				if not c.is_empty():
					(_jn.jumps as Array).append(c)
				c = {"y0": p.global_position.y, "max": p.global_position.y, "held_s": 0.0}
				_jn["t_j"] = _jn.t
				_jn.cur = c
			if not c.is_empty():
				c["max"] = maxf(float(c["max"]), p.global_position.y)
				if held:
					c["held_s"] = float(c["held_s"]) + dt
	var done: bool = (_jn.jumps as Array).size() >= JN_SEQ.size() - 1 and not (_jn.cur as Dictionary).is_empty() and float(_jn.t) - float(_jn.get("t_j", 0.0)) > 1.4
	if done or float(_jn.t) > 200.0:   # (a fresh headless client can take a minute to load the tower)
		if not (_jn.cur as Dictionary).is_empty():
			(_jn.jumps as Array).append(_jn.cur)
		if int(_jn.kid) > 0:
			OS.kill(int(_jn.kid))
		var rises: Array = []
		var held_s: Array = []
		for c in _jn.jumps:
			rises.append(snappedf(float(c["max"]) - float(c["y0"]), 0.01))
			held_s.append(snappedf(float(c["held_s"]), 0.02))
		var f: Array = []
		if rises.size() < JN_SEQ.size():
			f.append("only %d of %d jumps arrived" % [rises.size(), JN_SEQ.size()])
		else:
			# Judged by how long the SERVER saw jump held (two loaded headless processes don't keep the same
			# pace, so the client's schedule isn't what arrives): >= 0.4 s held = full, <= 0.08 s = short hop.
			var n_hold := 0
			var n_tap := 0
			for i in rises.size():
				var r := float(rises[i])
				var hs := float(held_s[i])
				if hs >= 0.4:
					n_hold += 1
					if r < 1.3:
						f.append("jump %d held %.2f s: only %.2f m" % [i + 1, hs, r])
				elif hs <= 0.08:
					n_tap += 1
					if r > 0.6:
						f.append("jump %d tapped (%.2f s): %.2f m (the release didn't cut it)" % [i + 1, hs, r])
			if n_hold == 0 or n_tap == 0:
				f.append("no clean hold / tap arrived (%d / %d)" % [n_hold, n_tap])
		var cl := ""
		var fa := FileAccess.open(str(_jn.log), FileAccess.READ)
		if fa != null:
			cl = fa.get_as_text()
		if cl.count("SCRIPT ERROR") > 0:
			f.append("client script errors")
		lab_m = {"rises": rises, "held_s": held_s, "client_peer": Net.is_peer(int(_jn.pid))}
		if not f.is_empty():
			lab_m["FAIL"] = "; ".join(PackedStringArray(f))
		lab_report()


## Client side: once our body is in, press the real jump action by the JN_SEQ schedule.
func _jnet_client(dt: float) -> void:
	if game == null or not game.players_by_peer.has(Net.my_id()):
		return
	if _jc_t == -1.0:
		_jc_t = -2.0   # (2 s to land on the rig after the server moves us)
	var was := _jc_t
	_jc_t += dt
	for i in JN_SEQ.size():
		var t0 := 1.5 * i
		if _jc_t >= t0 and was < t0:
			Input.action_press("jump")
		var t1 := t0 + float(JN_SEQ[i])
		if _jc_t >= t1 and was < t1:
			Input.action_release("jump")

# ------------------------------------------------------------------ the end of a match (labs)

func is_over() -> bool:
	var over := super.is_over()
	if over and Net.lab.begins_with("lava_climb") and not lab_m.has("_done"):
		var bf: Array = []
		for pid in best:
			bf.append(int(best[pid]) + 1)
		bf.sort()
		var med: int = bf[bf.size() / 2] if not bf.is_empty() else 0
		lab_m = {"_done": true, "len_s": snappedf(_round_len, 0.1), "best_floors": bf, "median_floor": med, "winners": match_winners().size(),
			"toasts": _toasts_total, "players": players().size(), "opens": _open_t.keys().size(), "peak_props": _peak_pieces, "above": _wall_bad,
			"lava_at_end": snappedf(lava_y, 0.1)}
		var fails: Array = []
		if match_winners().is_empty():
			fails.append("no winner")
		if _round_len < 45.0:
			fails.append("over in %.0f s" % _round_len)
		if bf.is_empty() or int(bf[bf.size() - 1]) < 4:
			fails.append("nobody got past floor 3")
		if med < 2:
			fails.append("most bots never left the garage")
		if _wall_bad > 0:
			fails.append("someone got through a shut hatch")
		if _peak_pieces > 40:
			fails.append("%d props at once" % _peak_pieces)
		if not fails.is_empty():
			lab_m["FAIL"] = "; ".join(PackedStringArray(fails))
		lab_report()
	return over


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
func unstuck_point(p) -> Vector3:
	if phase == "play" and not toast.has(p.peer_id):
		var at: Vector3 = _last_perch.get(p.peer_id, p.global_position)
		if at.y - 0.85 < lava_y + 0.1 or floor_of(at.y - 0.85) > floor_of(p.global_position.y - 0.85):
			at = _dry_spot_near(p.global_position)
		return at + Vector3.UP * 0.1
	return super(p)


func unstuck_allowed(p) -> String:
	var pid: int = p.peer_id
	if phase == "play" and toast.has(pid):
		return "You're a lurker: swim around under there!"
	if float(_immune.get(pid, 0.0)) > 0.0:
		return "Wait a second..."
	return ""
