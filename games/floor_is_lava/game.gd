extends "res://scripts/modes/round_mode.gd"
## THE FLOOR IS LAVA: a seven-storey house (garage at the bottom, the roof on top) floods with cartoon lava from
## below. Every floor is a big closed room (25 x 15 m, 8.7 m to the ceiling) full of things to climb, most of
## them going nowhere; two or three hatches in its ceiling stay shut until the lava reaches that floor, then
## creak open and you find your own way up to one before the lava catches you. One climb is the match; the
## last one dry wins. Design: docs/designs/floor_is_lava.md section 0.
##
## Builder's notes (2026-12-04 rooms rework; the 2026-12-03 dollhouse tower and the 2026-11-28 three rooms are gone)
## - The tower: floor k (0..6) stands on y = 9k, ceilings are 8.7 m clear, slabs 0.3 m; floor 7 is the roof
##   (y 63) with the water tower. Built in build_static (every peer) from HOLES (the hatches in every ceiling)
##   and one builder per floor (_f_garage ... _f_roof), which also registers the static perches (fixtures),
##   the bot ROUTES (the real ways up) and the DECOYS (climbables that lead nowhere; lab lava_decoys).
##   Each floor's furnishing hangs under its own node (_fl[k]); clients only draw the floors next to the camera.
## - Procedural towers (2026-12-05, design doc 0b): the host picks a seed (--fil-seed=N / FIL_SEED, else random;
##   0 = the classic tower above), sends it (_c_seed) and every peer builds the same layout from procgen.gd:
##   hand-made pieces per room, placed and validated (scripts/procgen/reach.gd), rerolled until valid.
## - No guidance on screen or in the world: no arrows, no green lights, no "OPEN". A hatch opening is a lid
##   swinging up with a clunk, a puff of dust and daylight spilling down through the gap.
## - Camera (camera_rig.gd hook cam_bounds): the room you're in is the camera's box; the pivot and the arm
##   stay inside it, so the view never leaves the room (walls and ceilings are real colliders as well).
## - The lava is one number, `lava_y` (server, 10 Hz to clients). lava_rate: grace, then per floor a creep to
##   OPEN_H (the hatches open), a PAUSE (PAUSES, 9-6 s), then a surge to the next floor. When nobody dry is left
##   below the next floor it runs FAST. Speeds scale a little with the head count.
## - Climbing uses the core parkour moves (player.gd, opt-in with p.parkour = true): mantle, climb volumes
##   (ladders, ropes, pipes, climbing holds are StaticBody3D on CLIMB_LAYER with meta climb_n / climb_top),
##   more air control, no wall friction in the air. Coyote time + the jump buffer are in every mode.
## - Furniture keeps the old lava physics: floaters (9-point buoyancy, tip, drift), sinkers, burners. Each
##   floor's pieces spawn when the floor below opens; floaters that rise into the next ceiling's squeeze go.
## - Touch once: HOT FOOT (pop, pants on fire). Twice: TOAST, you become a LAVA LURKER (drag rafts, splash,
##   one swap). Reaching a new floor for the first time puts your pants out (the sprinkler).
## - Bots: per floor the hand-built routes (waypoints: go / jump / climb / up); they climb a route up to its
##   last perch while the hatches are shut, then go. Lurker bots drag rafts.
## - Labs: lava_moves (parkour metrics), lava_routes (every route by a bot), lava_decoys (every floor has dead
##   ends that really are dead ends), lava_cam (the camera never leaves the room), lava_pace (the schedule),
##   lava_climb / lava_climb_16 (whole matches), lava_float, lava_touch, lava_unstuck, lava_jump_feel, lava_jump_net.
##   lava_sfx / lava_sfx_net (the sounds: on the host, and on a real --join client).
##   lava_pk_feel / lava_pk_net (climbing feel: mantle times, catch window, climb gears and jumps, landing; a real
##   --join client with 60 ms lag climbing and mantling: pk_lab.gd). lava_pk_reach (reach_lab.gd: the real jump,
##   catch, lunge and leap limits the tower generator's scripts/procgen/reach.gd best() / designed() come from).
## - Generated towers (2026-12-08, fable review 3 Part 2): every floor has a safe way (short jumps, pull-ups,
##   ropes; one or two long jumps from the middle floors up) and a fast way (lunges between ropes, long jumps),
##   the lava's surge per floor is set from their times (surge_k, procgen.gd timings), bots sprint long jumps
##   (waypoint "long") and lunge between ropes. lava_routes on a generated tower (--level-seed) times them.
##   Not gated: lava_shot_f<k> (lava pinned on floor k, bots climbing its routes) and lava_shot_tower (cutaway).
## - Rooms (2026-12-08): a generated floor's look is decor.gd (real models fitted to every collider, each room's own
##   floor / walls / ceiling / lights, wall decor and dressing); the colliders are built here exactly as before.
##   --fil-old-look draws the old coloured boxes instead (before/after shots, perf comparisons).
## - Critters (2026-12-08): enemies.gd. Floors 2+ may each get one themed, animated critter (from the seed and
##   the CRITTERS setting: OFF / SOME / LOTS) that turns up when the floor below opens, wanders, and knocks people
##   about; server AI, a 10 Hz packet. Hooks here: build_static (the node), setup_round (reset), _open (spawn),
##   server_tick (tick). Labs: en_lab.gd (lava_en_plan / _net / _off / _clean, lava_climb_en).

const Interp = preload("res://scripts/interp.gd")
const PlayerScript = preload("res://scripts/entities/player.gd")
const Procgen = preload("res://games/floor_is_lava/procgen.gd")
const Seeded = preload("res://scripts/procgen/seeded.gd")
const LevelSeed = preload("res://scripts/procgen/level_seed.gd")
const Reach = preload("res://scripts/procgen/reach.gd")
const Decor = preload("res://games/floor_is_lava/decor.gd")
const Enemies = preload("res://games/floor_is_lava/enemies.gd")   # the critters (enemies.gd)
const EnLab = preload("res://games/floor_is_lava/en_lab.gd")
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
			"When the lava reaches your floor, the hatches in its ceiling creak open. Find a way up to one before it catches you: not everything you can climb goes anywhere.",
			"Push into a ladder, rope, pipe or climbing wall to climb it, {jump} to leap off. Jump at a ledge to pull yourself up.",
			"Touch the lava once and your pants catch fire. Twice, you're toast and lurk in the lava: {grab} drags furniture under, {slap} splashes, and once you can pull someone in to swap places.",
		],
		"tip": "Look around while you wait: the lava stops for a few seconds when it reaches your floor. Your pants go out when you reach a new floor.",
		"team": "Free-for-all",
		"score": "Last one dry wins. Touch the lava once: pants on fire. Twice: toast, you lurk in it.",
		"controls": [["{move}", "Move; push into a ladder to climb"], ["{jump}", "Jump; leap off a climb"],
			["{grab}", "Lurker: drag furniture under"], ["{slap}", "Lurker: splash"]],
	},
	# Pre-match SETTINGS (docs/designs/prematch_screen.md 4.2), read with setting(id) on the server. (No FLOORS row
	# yet: the tower is 7 floors + the roof everywhere in this file, NF; a 10-floor tower comes first.)
	"settings": [
		{"use": "level", "label": "TOWER", "help": "GENERATED: a new house every match. CLASSIC: the hand-built one. SEED: replay one."},
		{"id": "enemies", "label": "CRITTERS", "choices": [["off", "OFF"], ["some", "SOME"], ["lots", "LOTS"]], "default": "some",
			"help": "A rat, a wasp, a ghost...: each floor may have one critter that knocks you about. SOME: about a third of the floors. LOTS: most."},
		{"use": "bots"},
	],
	"shot_cam": "-9,1.7,6.5,2,4.5,-6",
	"labs": ["lava_moves", "lava_jump_feel", "lava_jump_net", "lava_routes", "lava_decoys", "lava_cam", "lava_pace", "lava_float", "lava_touch", "lava_unstuck", "lava_climb", "lava_climb_16", "lava_sfx", "lava_sfx_net", "lava_procgen", "lava_seed_net", "floor_is_lava_settings", "lava_pk_feel", "lava_pk_net", "lava_pk_reach", "lava_en_plan", "lava_en_net", "lava_en_off", "lava_en_clean", "lava_climb_en", "lava_en_spots"],
}

# ------------------------------------------------------------------ the tower
const FH := 9.0               # floor to floor
const SLAB := 0.3
const CLEAR := 8.7            # ceiling height
const TOPP := CLEAR - 1.8     # the highest perch you still fit on under the ceiling (a hatch rim is 2.1 over it)
const NF := 7                 # floors 0..6 are inside; floor 7 is the roof
const HX := 12.5              # half size inside the walls (25 x 15 m)
const HZ := 7.5
const WALL_T := 0.3
const ROOF_Y := 63.0
const TANK_TOP := 68.4
const FLOOR_NAMES := ["GARAGE", "KITCHEN", "KIDS' ROOM", "LAUNDRY", "LIVING ROOM", "LIBRARY", "ATTIC", "ROOF"]
const FLOOR_COLS := [Color(0.58, 0.58, 0.6), Color(0.9, 0.87, 0.8), Color(0.45, 0.6, 0.9), Color(0.55, 0.8, 0.95),
	Color(0.6, 0.42, 0.26), Color(0.38, 0.25, 0.15), Color(0.55, 0.4, 0.25), Color(0.3, 0.3, 0.32)]
const WALL_COLS := [Color(0.36, 0.37, 0.4), Color(0.96, 0.9, 0.7), Color(0.98, 0.78, 0.82), Color(0.7, 0.9, 0.88),
	Color(0.55, 0.3, 0.38), Color(0.25, 0.42, 0.4), Color(0.66, 0.52, 0.36), Color(0.7, 0.7, 0.7)]
const LIGHT_COLS := [Color(0.85, 0.92, 1.0), Color(1.0, 0.95, 0.82), Color(1.0, 0.9, 0.95), Color(0.9, 1.0, 1.0),
	Color(1.0, 0.85, 0.65), Color(1.0, 0.82, 0.6), Color(1.0, 0.88, 0.7)]
const SIDING := Color(0.86, 0.83, 0.75)
## The hatches in the ceiling of each floor: [x, z, width (x), depth (z)]. Floor k+1 is entered through them.
## A hatch on a wall touches it (x = +-(HX - w/2) or z = +-(HZ - d/2)).
const HOLES := [
	[[-10.6, -6.8, 1.6, 1.4], [3.4, -2.0, 1.6, 1.6], [10.9, 4.0, 1.4, 1.6]],      # garage: rack ladder, loft rope, shelving rim
	[[-0.2, -6.8, 1.6, 1.4], [-11.9, 1.5, 1.2, 1.6], [6.0, 3.5, 1.6, 1.6]],       # kitchen: cabinet rim, tile holds, pot-rack rope
	[[11.9, -3.6, 1.2, 1.6], [-6.0, 4.0, 1.6, 1.6], [2.5, -4.0, 1.4, 1.4]],       # kids: bunk ladder, toy-block rim, climbing-frame rope
	[[-9.0, -6.8, 1.6, 1.4], [4.0, 6.8, 1.6, 1.4], [9.0, 1.0, 1.4, 1.4]],         # laundry: shelf rim, drying-loft ladder, drain pipe
	[[3.0, -6.8, 1.4, 1.4], [-4.0, 0.5, 1.6, 1.6], [11.8, 4.5, 1.4, 1.6]],        # living: bookcase holds, chandelier rim, chimney ladder
	[[-11.8, -3.0, 1.4, 1.6], [6.4, -1.5, 1.4, 1.4], [-2.0, 6.8, 1.4, 1.4]],      # library: gallery ladder, stacks rim, balcony holds
	[[-6.0, -3.6, 1.4, 1.4], [8.0, 3.5, 1.4, 1.4], [11.8, -5.0, 1.4, 1.6]],       # attic: beam rope, crate rim, chimney ladder
]

# ------------------------------------------------------------------ the lava
const LAVA0 := -1.6           # where it starts (under the garage floor)
const GRACE := 5.0            # seconds before it moves
const START_RISE := 0.3       # m/s up to the garage's creep zone
const OPEN_H := -0.15         # a floor's ceiling hatches open when the lava is this far under that floor ...
const CREEP_ZONE := 1.0       # ... the last metre before that it creeps (get onto something) ...
const CREEP := 0.2
# (2026-12-05 owner: "speed up lava time, 5 second": the pauses were 9 8 8 7 7 6 6 s, the surge 0.30 m/s
# + 0.025 a floor; the windows went from 41-29 s to 30-24 s)
const PAUSES := [5.0, 5.0, 5.0, 5.0, 5.0, 5.0, 5.0]   # ... it stops this long when floor k's hatches open, then surges up through the floor
const SURGE0 := 0.4           # m/s from a hatch opening to the next creep zone, on the garage ...
const SURGE_STEP := 0.03      # ... + this per floor up (the classic tower, and a floor that fell back to its classic room)
## A generated tower (2026-12-08, fable review 3 Part 2): each floor's surge comes from its ways up (procgen.gd
## timings): the lava reaches the top of the safe way SPARE_SAFE later than a player who knows it gets there
## from where they came in, walking (the fast way, sprinting, has ~40% to spare: it is 30%+ quicker).
const SPARE_SAFE := 0.15
const SURGE_MIN := 0.35       # m/s, clamped (a slow floor)
const SURGE_MAX := 2.0        # (a floor whose safe way is quick)
const FAST := 1.2             # m/s when nobody dry is still below the next floor
const ROOF_RISE := 0.12       # on the roof: no hatches, it just keeps coming
const LAVA_TOP := ROOF_Y + 10.0
const ROUND_SECS := 360.0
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
const SQUEEZE := TOPP - 0.1   # floaters whose top gets this high on their floor go (nobody fits on them any more)
const BENCH := Vector3(40.0, 0.0, 0.0)   # labs park people here (a platform outside the house, built only in labs)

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

## Floaters' looks: per room (THEMES index) for the garage, and a model for the kinds that were plain boxes.
const RAFT_LOOK := {0: {"sofa": "kaykit_proto/Pallet_Large", "loveseat": "kaykit_proto/Pallet_Large", "armchair": "survival/box-large",
	"side": "survival/box", "cushion": "props/tires", "ctable": "kaykit_proto/Pallet_Large"}}
const RAFT_MODEL := {"tyre": "props/tires", "crate": "kaykit_dungeon/box_large", "cushion": "kaykit_furniture/pillow_A",
	"towels": "house/Bathroom_Towel"}

## Furniture per floor, most important first: [kind, x, z, yaw (deg), lift]. The first 4/6/8/10 by head count.
## Pieces that would land in a fixture or over a hatch below are skipped (_spawn_floor).
const FURN := [
	[["sofa", 1.5, 3.5, 0.0, 0.0], ["tyre", 4.0, 2.0, 0.0, 0.0], ["box", -2.0, 0.8, 20.0, 0.0], ["armchair", -8.5, 1.5, 90.0, 0.0],
		["trash", 0.0, -5.0, 0.0, 0.0], ["crate", 7.5, 0.5, 0.0, 0.0], ["cushion", -4.5, 4.5, 0.0, 0.0], ["box", 8.5, -3.0, 0.0, 0.0],
		["side", -9.0, -2.5, 0.0, 0.0], ["tyre", 5.5, -5.0, 0.0, 0.0]],
	[["rtable", -5.0, 1.0, 0.0, 0.0], ["chair", -5.0, 2.4, 180.0, 0.0], ["trash", 8.5, 0.5, 0.0, 0.0], ["chair", 1.0, -1.5, 0.0, 0.0],
		["box", 9.0, -3.5, 0.0, 0.0], ["chair", -6.4, 1.0, 90.0, 0.0], ["cushion", -2.0, 6.0, 0.0, 0.0], ["chair", 3.0, 1.5, 0.0, 0.0],
		["box", -8.0, -3.5, 0.0, 0.0], ["micro", 2.5, 5.0, 0.0, 1.05]],
	[["bed", -1.0, 0.5, 90.0, 0.0], ["cushion", 5.5, 1.5, 0.0, 0.0], ["box", 8.0, 4.0, 0.0, 0.0], ["armchair", -9.0, 0.0, 0.0, 0.0],
		["cushion", -3.0, -2.5, 0.0, 0.0], ["chair", 5.0, -1.0, 0.0, 0.0], ["basket", 0.5, 3.0, 0.0, 0.0], ["box", -9.5, -5.5, 0.0, 0.0],
		["box", 6.5, 3.0, 0.0, 0.0], ["cushion", -2.5, 3.5, 0.0, 0.0]],
	[["tub", -1.5, 1.5, 0.0, 0.0], ["basket", 1.5, -1.0, 0.0, 0.0], ["towels", 4.5, 0.0, 0.0, 0.0], ["chair", -4.0, -2.0, 0.0, 0.0],
		["basket", 6.0, -3.5, 0.0, 0.0], ["box", -8.0, -3.0, 0.0, 0.0], ["towels", -3.0, 4.5, 0.0, 0.0], ["chair", 0.0, 4.5, 0.0, 0.0],
		["box", 3.0, 2.0, 0.0, 0.0], ["basket", -6.0, 0.0, 0.0, 0.0]],
	[["sofa", 0.0, 2.0, 0.0, 0.0], ["armchair", 4.0, 0.0, 20.0, 0.0], ["ctable", 0.0, -0.5, 0.0, 0.0], ["loveseat", 6.5, -2.5, 0.0, 0.0],
		["bookcase", -1.0, -6.8, 0.0, 0.0], ["side", 7.5, 1.5, 0.0, 0.0], ["lamp", -10.5, -4.0, 0.0, 0.0], ["armchair", -2.5, 4.0, 180.0, 0.0],
		["cushion", 2.5, -3.0, 0.0, 0.0], ["tvcab", 8.0, -6.8, 0.0, 0.0]],
	[["rtable", -6.0, 2.5, 0.0, 0.0], ["chair", -6.0, 3.9, 180.0, 0.0], ["box", 3.0, 3.0, 0.0, 0.0], ["armchair", 9.0, 2.0, 180.0, 0.0],
		["chair", -4.0, -4.5, 0.0, 0.0], ["box", 9.0, 5.5, 0.0, 0.0], ["cushion", 0.0, 3.5, 0.0, 0.0], ["lamp", 5.0, 5.5, 0.0, 0.0],
		["box", -9.0, 5.5, 0.0, 0.0], ["side", 2.5, -4.5, 0.0, 0.0]],
	[["crate", -2.0, 0.5, 0.0, 0.0], ["box", 2.0, -3.0, 0.0, 0.0], ["armchair", 3.5, 1.0, 0.0, 0.0], ["crate", -9.0, 0.5, 0.0, 0.0],
		["box", 6.0, 6.5, 0.0, 0.0], ["cushion", -5.0, 3.5, 0.0, 0.0], ["lamp", 2.0, 5.5, 0.0, 0.0], ["box", 9.5, 1.0, 0.0, 0.0],
		["crate", -3.0, -5.0, 0.0, 0.0], ["box", -8.0, -2.0, 0.0, 0.0]],
]

const TOY := [Color(0.95, 0.35, 0.3), Color(0.3, 0.7, 0.95), Color(0.98, 0.85, 0.25), Color(0.4, 0.85, 0.4), Color(0.75, 0.45, 0.9)]
const BOT_NAMES := ["Toasty", "Ember", "Magma", "Couch Potato", "Hot Foot", "Crispy", "Sizzle", "Cinder", "Pumice", "Obsidian", "Lurky", "Scorch", "Blaze", "Fondue", "Smokey", "Kettle"]

# ------------------------------------------------------------------ built on every computer (build_static)
var fixtures: Array = []      # static perches: {"p": top centre (world), "s": size, "k": floor}
var routes: Array = []        # per floor (0..NF): routes, each an Array of waypoints {"p", "a", "n", "c", "t", "b"}
var decoys: Array = []        # per floor (0..NF-1): [{"what", "p": the highest point it gets you to (world)}]
var climbs: Array = []        # every climb volume: {"box": AABB (world), "k": floor} (lab lava_decoys)
var lids: Array = []          # per floor (0..NF-1): [{"cs", "piv", "c", "spill"}]
var _fl: Array = []           # per floor (0..NF): the node its furnishing hangs under (clients hide the far ones)
var _fronts: Array = []       # the front (+z) shell walls (the tower cutaway shot hides them)
var _par: Node3D = null       # where the builders put things (the current floor's node)
# Procedural floors (procgen.gd; design doc section 0b). The host picks `tower_seed` and sends it; every peer builds
# the same tower from it. seed 0 = the classic hand-built tower (HOLES + _f_*).
var tower_seed := -1          # -1 until known (a client waits for _c_seed)
var order: Array = [0, 1, 2, 3, 4, 5, 6, 7]   # the theme (room) on each floor; the roof is 7
var holes: Array = []         # per floor (0..NF-1): its hatches [x, z, w, d] (HOLES[theme] on a classic floor)
var layout := {}              # procgen.gd generate(seed) (empty for the classic tower)
var layout_hash := ""         # md5 of what was generated (lab lava_seed_net compares peers)
var surge_k: Array = []       # per floor (0..NF-1): the lava's surge through it (m/s), from the ways up; [] = SURGE0 + SURGE_STEP k
var built_hash := ""          # md5 of the colliders it made (fixtures, climb volumes, hatches)

# ------------------------------------------------------------------ server state
var lava_y := LAVA0
var speed := 1.0
var _clock := 0.0
var lk: Array = []            # per floor 0..NF-1: 0 shut, 1 open
var _pause := 0.0
var _furn_done := {}          # floor -> furniture spawned
var pieces: Array = []        # {"e", "k", "s", "lift", "sink", "b", "burn", "wet", "tipped", "wet_t", "f"}
var fire := {}
var toast := {}
var _touch := {}
var _immune := {}
var _fell_now: Array = []
var _fell_y := {}             # pid -> where they were (y) when the lava got them, this tick (_last_in)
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
var best := {}                # pid -> highest floor stood on dry (0..NF)
var best_t := {}              # pid -> when they got there
var rec_hi := {}              # pid -> highest floor stood on dry in any round (records: 1-based, NF + 1 = the roof)
var rec_roof := {}            # pid -> fastest round clock to the roof (records)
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
var _arr := {}                # floor -> clocks when someone first stood on it (lava_climb: climb time per floor)
var _toast_on := {}           # floor -> toasts there (lava_climb: where bots got stuck)

# ------------------------------------------------------------------ sounds (docs/designs/sound_audit.md, pass 3)
## No banners in this game (quiet_go): sound is the cue. Server -> everyone, positional (game.sfx): fil_surge when
## the lava starts rising (the end of the grace, the end of each pause), fil_land / fil_mantle / fil_climb from the
## parkour moves (_parkour_sfx), fil_sizzle when someone touches the lava (bigger when they're toasted), fil_roof
## when someone first stands on the roof. Clients, from the synced state: fil_hatch as each lid swings up (heard
## across the room, not over it), the fil_lava_loop ambience under you (_amb_tick: louder the closer the lava is).
var _rising := false          # the lava is moving (not in the grace, not paused): its start plays the surge
var _pk_snd := {}             # pid -> {"air", "vy", "m", "clb", "ct"} (_parkour_sfx)
var _amb: AudioStreamPlayer3D = null
var amb_db := -80.0           # the ambience level now (labs read it on headless, where there's no player)
var lab_heard := {}           # lava_sfx_net (server): the --join client's sound tally
var _lab_rep_t := 0.0

# ------------------------------------------------------------------ client state
var _cl := {}
var _lava_node: MeshInstance3D = null
var _lava_light: OmniLight3D = null
var _cl_y := LAVA0
var _pants := {}
var _bub_t := 0.0
var _cl_lk: Array = []
var _vis_k := -99
## --fil-old-look (dev): the generated floors as they looked before decor.gd (coloured boxes): before/after shots, perf.
static var OLD_LOOK: bool = OS.get_cmdline_user_args().has("--fil-old-look")
var enemies = null             # the critters (enemies.gd), every peer
var decor_ms := 0.0           # client time spent on decor.gd (the generated floors' look), for the perf report
const Fx = preload("res://scripts/fx.gd")
const Audio = preload("res://scripts/audio.gd")
const BotBrain = preload("res://scripts/bot_brain.gd")   # per-bot skill (docs/designs/bots.md)


func _init() -> void:
	round_time = ROUND_SECS
	move_profile = "platformer"   # crisp starts / stops, the leading camera (scripts/feel/profiles.gd)
	cam_dist = float(preload("res://scripts/feel/profiles.gd").CAM.platformer.dist)
	cam_pitch = float(preload("res://scripts/feel/profiles.gd").CAM.platformer.pitch)
	spawn_center = Vector3(0, 1.0, 4.5)
	kill_y = -6.0
	tie_round = false
	quiet_go = true   # no GO! banner (the owner wants no on-screen notices in this game)
	for k in NF:
		lk.append(0)
		_cl_lk.append(0)


func _B(k: int) -> float:
	return k * FH


## The floor a height (feet) is on: 0..NF.
static func floor_of(y: float) -> int:
	return clampi(int(floor((y + 0.35) / FH)), 0, NF)


## Camera hook (camera_rig.gd): the room the orbit camera belongs in, from its pivot (about 1.75 m over your
## feet; less 1 m that's well inside the floor you stand on, or the one the lava's on for a lurker).
func cam_bounds(focus: Vector3) -> AABB:
	var k := floor_of(focus.y - 1.0)
	if k >= NF:
		return AABB()
	return AABB(Vector3(-HX, _B(k), -HZ), Vector3(HX * 2.0, CLEAR, HZ * 2.0))


## The pre-game camera (scripts/flyover.gd "mode" plan): inside the garage, the room everyone starts in, not
## round the outside of the house. It glides round the room just under the ceiling (an ellipse 3 m in from
## the walls, clear of the lamps), looking down across the floor: the clutter, the climbs, the shut hatches
## over your head. Nothing points the way (the owner wants no guidance), it just shows the room.
const FLY_T := 36.0           # seconds per lap
const FLY_RX := 9.4
const FLY_RZ := 4.4


func flyover_at(t: float) -> Transform3D:
	var a := TAU * t / FLY_T + 2.4
	var eye := Vector3(cos(a) * FLY_RX, 7.25 + 0.25 * sin(a * 2.0), sin(a) * FLY_RZ)
	# look across the room at the far side, a little ahead of where it's going, at climbing height (so the
	# view takes in the clutter on the floor, the climbs and the ceiling over them)
	var b := a + PI * 0.9
	var at := Vector3(cos(b) * FLY_RX * 0.8, 2.8, sin(b) * FLY_RZ * 0.8)
	return Transform3D(Basis(), eye).looking_at(at, Vector3.UP)


# ------------------------------------------------------------------ level (every computer)

func build_static() -> void:
	routes.clear()
	decoys.clear()
	climbs.clear()
	fixtures.clear()
	lids.clear()
	_fronts.clear()
	_fl.clear()
	for k in NF + 1:
		routes.append([])
		decoys.append([])
		var n := Node3D.new()
		n.name = "Floor%d" % k
		add_child(n)
		_fl.append(n)
	_par = self
	enemies = Enemies.new()   # (every peer: its packets' RPC path)
	enemies.name = "Enemies"
	enemies.mode = self
	add_child(enemies)
	# The ground floor slab, the yard and the neighbourhood (it all goes under).
	Build.box(self, Vector3(HX * 2 + WALL_T * 2, SLAB, HZ * 2 + WALL_T * 2), Vector3(0, -SLAB * 0.5, 0), FLOOR_COLS[0])
	Build.surround(self, Vector3(0, -0.6, 0), Vector2(HX + 6, HZ + 6), 7, "nwe", 10.0)
	Build.box(self, Vector3(HX * 2 + 8, 0.2, 7), Vector3(0, -0.45, HZ + 3.5), ASPHALT, Vector3.ZERO, false)
	# The shell (closed on all four sides; outside it's one house). The slabs with their hatches and every
	# floor's furnishing come with the layout (_build_layout: the seed decides where the hatches are).
	for k in NF:
		var B := _B(k)
		var h := FH
		var yc := B + FH * 0.5 - SLAB
		Build.box(self, Vector3(HX * 2 + WALL_T * 2, h, WALL_T), Vector3(0, yc, -HZ - WALL_T * 0.5), SIDING)
		_fronts.append(Build.box(self, Vector3(HX * 2 + WALL_T * 2, h, WALL_T), Vector3(0, yc, HZ + WALL_T * 0.5), SIDING))
		for s in [-1.0, 1.0]:
			Build.box(self, Vector3(WALL_T, h, HZ * 2), Vector3(s * (HX + WALL_T * 0.5), yc, 0), SIDING)
		Build.box(self, Vector3(HX * 2 + WALL_T * 2 + 0.2, 0.25, HZ * 2 + WALL_T * 2 + 0.2), Vector3(0, B + FH - 0.12, 0), Color(0.95, 0.95, 0.92), Vector3.ZERO, false)
	# Hard walls: player-only barriers round the footprint.
	wall_in(Vector3(-HX, -2.0, -HZ), Vector3(HX, 0, HZ), ROOF_Y + 14.0)
	if Net.lab.begins_with("lava_"):
		Build.box(self, Vector3(8, 1, 8), BENCH + Vector3(0, -0.5, 0), Color(0.5, 0.6, 0.45))   # the labs' bench
	if Net.lab in ["lava_moves", "lava_jump_feel", "lava_jump_net", "lava_jump_client", "lava_climbshot"] or PkLab.wants(Net.lab):
		_build_moves_rig()
		if PkLab.wants(Net.lab):
			_pk_lab().build()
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
	if not Net.dedicated and not OLD_LOOK and DisplayServer.get_name() != "headless":
		Decor.warm()   # (the rooms' models load on worker threads while the tower is generated / the seed comes)
	if game == null or game.is_server:
		_build_layout(_pick_seed())
		LevelSeed.send_all(self, tower_seed)   # (not labs' stand-ins)
	# (a client builds the layout when the server says which seed: _c_seed)


const PROCGEN_LABS := ["lava_procgen", "lava_seed_net", "lava_seed_client", "lava_en_spots"]


## The tower's seed (scripts/procgen/level_seed.gd): the practice round's again (game.replay_level "fil:N"),
## --level-seed=N / LEVEL_SEED, --fil-seed=N / FIL_SEED=N (0 = the classic tower), the classic tower in the
## lava_* labs written for it, else a fresh one (1..999999).
func _pick_seed() -> int:
	return LevelSeed.pick(game, "fil", {"classic_labs": "lava_", "seeded_labs": PROCGEN_LABS})


## The pre-game's practice round and a restart build the same tower again (game.replay_level).
func level_key() -> String:
	return LevelSeed.level_key("fil", tower_seed)


@rpc("authority", "call_remote", "reliable")
func _c_seed(s: int) -> void:
	_build_layout(s)


## The slabs with their hatches, every room's paint, lamps, lids and furnishing, the roof: from the seed
## (procgen.gd), or the classic tower (seed 0). Every peer, once.
func _build_layout(s: int) -> void:
	if tower_seed >= 0:
		return
	tower_seed = s
	var tb := Time.get_ticks_usec()
	var floors: Array = []
	if s == 0:
		layout = {}
		order = [0, 1, 2, 3, 4, 5, 6, 7]
		holes = HOLES.duplicate(true)
	else:
		layout = Procgen.new(HOLES).generate(s)
		floors = layout.floors
		order = (layout.order as Array) + [NF]
		holes = []
		surge_k = []
		for k in floors.size():
			var f: Dictionary = floors[k]
			holes.append(f.holes)
			surge_k.append(-1.0 if bool(f.fallback) else surge_for(float(f.t_safe), float(f.h_safe), float(PAUSES[k])))
	for k in NF:
		_par = self
		_slab(k, _B(k) + FH, holes[k], FLOOR_COLS[int(order[k + 1])])
		_par = _fl[k]
		_room(k, not floors.is_empty() and not bool(floors[k].fallback) and not OLD_LOOK)
		_lids(k)
	for k in NF:
		_par = _fl[k]
		var th := int(order[k])
		var f: Dictionary = floors[k] if not floors.is_empty() else {}
		if f.is_empty() or bool(f.fallback):
			_dress(th, k, [])
			_classic(th, k)
		else:
			if OLD_LOOK:
				_dress(th, k, f.recs)
			_commit(k, f)   # (its look, dressing included: decor.gd)
	_par = _fl[NF]
	_f_roof(NF)
	_par = self
	var gen: Array = []
	for f in floors:
		gen.append([f.theme, f.holes, f.recs, f.routes, f.decoys])
	layout_hash = Seeded.layout_hash([s, order, holes, gen])
	var built: Array = []
	for fx in fixtures:
		built.append([fx.p, fx.s])
	for c in climbs:
		built.append(c.box)
	built_hash = Seeded.layout_hash([built, holes])
	Net.log_line("Floor Is Lava tower %d (%s): layout %s built %s (%d ms, the look %d ms)" % [s, "classic" if s == 0 else "generated", layout_hash.substr(0, 8), built_hash.substr(0, 8), (Time.get_ticks_usec() - tb) / 1000, int(decor_ms)])
	if OS.get_environment("FIL_DEBUG") != "":
		for k in floors.size():
			print("F%d %s try %d: %s holes %s" % [k + 1, Procgen.THEMES[int(floors[k].theme)], int(floors[k].attempt), str(floors[k].get("pieces", "classic")), str(floors[k].holes)])
	if Net.lab == "lava_shot_tower" and not Net.dedicated:   # the cutaway: no front walls
		for w in _fronts:
			for c in (w as Node).get_children():
				if c is MeshInstance3D:
					c.visible = false
		for k in NF:
			for c in (_fl[k] as Node).get_children():
				if c is Node3D and absf((c as Node3D).position.z - (HZ - 0.02)) < 0.03:
					(c as Node3D).visible = false
	if game != null and not game.is_server:
		_apply_lids()
	_vis_k = -99


## The classic hand-built room for a theme, on floor k (the classic tower, or a floor that never validated).
func _classic(th: int, k: int) -> void:
	match th:
		0:
			_f_garage(k)
		1:
			_f_kitchen(k)
		2:
			_f_kids(k)
		3:
			_f_laundry(k)
		4:
			_f_living(k)
		5:
			_f_library(k)
		6:
			_f_attic(k)


## A generated floor's pieces (procgen.gd records), its bot routes and decoys.
func _commit(k: int, f: Dictionary) -> void:
	var B := _B(k)
	# The look is decor.gd's (models fitted to every collider, the room's shell and dressing); the colliders,
	# climbs and routes below are exactly what they were. No decor on a dedicated server (nothing draws).
	var dec = null
	var t0 := Time.get_ticks_usec()
	if not Net.dedicated and not OLD_LOOK:
		dec = Decor.new(_par, k, int(order[k]), B, f.recs, holes[k], holes[k - 1] if k > 0 else [], tower_seed)
	var show := dec == null
	for r in f.recs:
		match str(r.f):
			"blk":
				_blk(k, r.x, r.z, r.w, r.d, r.top, r.col, r.y0, show and not bool(r.get("hide", false)))
			"mdl":
				# a furniture model on a box collider (procgen.gd _thing; the box is the perch)
				_blk(k, r.x, r.z, r.w, r.d, r.top, r.col, 0.0, false)
				if show and not Net.dedicated:   # (--fil-old-look)
					var yw := float(r.yaw)
					var side := absf(fmod(yw, 180.0)) > 45.0
					var fit := Vector3(float(r.d) if side else float(r.w), float(r.top), float(r.w) if side else float(r.d))
					Build.model(_par, str(r.m), Vector3(float(r.x), B, float(r.z)), fit, yw, true)
			"plat":
				_plat(k, r.x, r.z, r.w, r.d, r.top, r.col, show)
			"hang":
				_hang(k, r.x, r.z, r.w, r.d, r.top, r.col, show)
			"tower":
				_tower(k, r.x, r.z, r.s, r.top, r.i, show)
			"wshelf":
				_wshelf_at(k, r.c, r.n, r.w, r.d, r.top, r.col, show)
			"deco":
				if show:
					_deco(k, r.size, r.c, r.col)
			"solid":
				if show:
					_solid(k, r.size, r.c, r.col)
				else:
					Build.collider(_par, r.size, (r.c as Vector3) + Vector3(0, B, 0))
			"cyl":
				if show and not Net.dedicated:
					Build.cyl(_par, r.r, r.h, (r.c as Vector3) + Vector3(0, B, 0), r.col, r.rot, false)
			"ladder":
				_ladder(k, r.at, r.n, r.y0, r.col, r.y1, show)
			"rope":
				_rope(k, r.x, r.z, r.y0, r.y1, r.pipe)
			"holds":
				_holds(k, r.at, r.n, r.w, r.y0, r.col, r.y1, show)
	for rt in f.routes:
		var wps: Array = []
		for w in rt:
			var p: Vector3 = w.p
			match str(w.a):
				"go", "jump", "long":
					wps.append(_wp(k, p.x, p.y, p.z, w.a))
				"climb":
					var c: Vector3 = w.c
					wps.append(_clmb(k, p.x, p.y, p.z, w.n, w.b, w.t, Vector3(c.x, B + c.y, c.z)))
				"up":
					wps.append(_up(k, p.x, p.z))
			# (the generated ways' extras: "jd" where to take off for a jump, "e" / "rb" a long jump's take-off
			# edge and the back of its runway, "lunge" a climb you lunge off at its top, "way" the kind of way)
			var nw: Dictionary = wps[wps.size() - 1]
			for key in ["jd", "lunge", "way", "hs"]:
				if w.has(key):
					nw[key] = w[key]
			for key in ["e", "rb"]:
				if w.has(key):
					nw[key] = (w[key] as Vector3) + Vector3(0, B, 0)
		_route(k, wps)
	for d in f.decoys:
		_decoy(k, d.what, d.p, bool(d.get("soft", false)))
	if dec != null:
		for r in f.recs:
			dec.piece(r)
		dec.shell(self)
		dec.dress()
		decor_ms += (Time.get_ticks_usec() - t0) / 1000.0
		if OS.get_environment("FIL_DECOR_STATS") != "":
			var st: Dictionary = dec.stats()
			print("DECOR F%d %s tris=%d models=%d placed=%s" % [k + 1, Procgen.THEMES[int(order[k])], int(st.tris), (st.used as Dictionary).values().reduce(func(a, b): return a + b, 0), JSON.stringify(st.placed)])


## A floor's room paint and clutter that isn't climbable (the classic rooms' look). On a generated floor
## (recs given) the things that would cut through a hatch or a ladder (the laundry's wall pipes, the attic's
## rafters and ridge) leave gaps for them, and the garage door stays over the spawn area.
func _dress(th: int, k: int, recs: Array) -> void:
	var gen := not recs.is_empty()
	match th:
		0:
			var yel := Color(0.95, 0.78, 0.15)
			_deco(k, Vector3(0.15, 0.02, 6.0), Vector3(-0.5, 0.01, -2.0), yel)
			_deco(k, Vector3(0.15, 0.02, 6.0), Vector3(-9.0, 0.01, -2.0), yel)
			_deco(k, Vector3(2.6, 0.02, 1.6), Vector3(-5.6, 0.01, 0.6), Color(0.25, 0.25, 0.27))
			var dw := 13.0 if gen else 24.8
			var dx := -1.0 if gen else 0.0
			_deco(k, Vector3(dw, 2.2, 0.05), Vector3(dx, 6.0, HZ - 0.05), Color(0.8, 0.8, 0.82))   # roll-up door panels
			for i in 6:
				_deco(k, Vector3(dw, 0.04, 0.08), Vector3(dx, 5.0 + i * 0.42, HZ - 0.08), Color(0.65, 0.65, 0.68))
		1:
			for i in 10:
				for j in 6:
					if (i + j) % 2 == 0:
						_deco(k, Vector3(2.5, 0.02, 2.5), Vector3(-11.25 + i * 2.5, 0.01, -6.25 + j * 2.5), Color(0.25, 0.25, 0.3))
			_deco(k, Vector3(14.0, 1.4, 0.05), Vector3(-3.0, 1.6, -HZ + 0.06), Color(0.5, 0.75, 0.92))
		2:
			_deco(k, Vector3(8.0, 0.02, 5.0), Vector3(-1.0, 0.01, 0.0), Color(0.95, 0.75, 0.3))   # rug
			_deco(k, Vector3(24.8, 0.4, 0.05), Vector3(0, 4.5, -HZ + 0.06), Color(0.95, 0.95, 0.6))  # wallpaper border
		3:
			# pipes along the back wall (on a generated floor: gaps where a hatch or a tall climb is)
			var spans: Array = [[-12.4, 12.4]]
			if gen:
				spans = _free_spans(-12.4, 12.4, _busy_on_back_wall(k, recs, 7.4))
			for sp in spans:
				var w: float = float(sp[1]) - float(sp[0])
				if w < 0.3:
					continue
				for i in 4:
					_deco(k, Vector3(w, 0.14, 0.14), Vector3((float(sp[0]) + float(sp[1])) * 0.5, 7.6 + i * 0.25, -HZ + 0.2), Color(0.55, 0.58, 0.6))
		4:
			_deco(k, Vector3(10.0, 0.02, 6.0), Vector3(0.5, 0.01, 0.5), Color(0.7, 0.3, 0.3))   # rug
			for i in 9:
				_deco(k, Vector3(0.08, CLEAR, 0.05), Vector3(-10.0 + i * 2.5, CLEAR * 0.5, -HZ + 0.07), Color(0.45, 0.22, 0.3))   # wallpaper stripes
		5:
			_deco(k, Vector3(6.0, 0.02, 4.0), Vector3(-6.0, 0.01, -1.0), Color(0.45, 0.12, 0.12))   # rug
		6:
			var beam := Color(0.5, 0.36, 0.22)
			for x in [-10.0, -6.0, -2.0, 2.0, 6.0, 10.0]:
				if gen and _hits_hatch(k, Rect2(x - 0.15, -HZ, 0.3, HZ * 2.0)):
					continue
				_deco(k, Vector3(0.3, 0.3, HZ * 2), Vector3(x, CLEAR - 0.15, 0), beam)          # rafters
			var ridge: Array = [[-HX, HX]]
			if gen:
				var busy: Array = []
				for h in holes[k]:
					var hr := Procgen.hole_rect(h)
					if hr.position.y < 0.15 and hr.end.y > -0.15:
						busy.append([hr.position.x - 0.2, hr.end.x + 0.2])
				ridge = _free_spans(-HX, HX, busy)
			for sp in ridge:
				var w: float = float(sp[1]) - float(sp[0])
				if w > 0.3:
					_deco(k, Vector3(w, 0.3, 0.3), Vector3((float(sp[0]) + float(sp[1])) * 0.5, CLEAR - 0.45, 0), beam)   # ridge


## x spans along the back wall where something tall stands (hatches on it, climbs on it reaching over y).
func _busy_on_back_wall(k: int, recs: Array, y: float) -> Array:
	var out: Array = []
	for h in holes[k]:
		var hr := Procgen.hole_rect(h)
		if hr.position.y < -HZ + 0.5:
			out.append([hr.position.x - 0.2, hr.end.x + 0.2])
	for r in recs:
		var f := str(r.f)
		var c := Rect2()
		if f == "ladder" and float(r.y1) > y:
			c = Procgen.Ctx.ladder_box(r.at, r.n)
		elif f == "holds" and float(r.y1) > y:
			c = Procgen.Ctx.holds_box(r.at, r.n, float(r.w))
		elif f == "rope" and float(r.y1) > y:
			c = Rect2(float(r.x) - 0.2, float(r.z) - 0.2, 0.4, 0.4)
		elif f in ["blk", "hang", "plat"] and float(r.top) > y - 0.3:
			c = Rect2(float(r.x) - float(r.w) * 0.5, float(r.z) - float(r.d) * 0.5, r.w, r.d)
		if c.size != Vector2.ZERO and c.position.y < -HZ + 0.6:
			out.append([c.position.x - 0.15, c.end.x + 0.15])
	return out


## [lo, hi] less the busy spans.
static func _free_spans(lo: float, hi: float, busy: Array) -> Array:
	busy.sort_custom(func(a, b): return float(a[0]) < float(b[0]))
	var out: Array = []
	var x := lo
	for b in busy:
		if float(b[0]) > x:
			out.append([x, minf(float(b[0]), hi)])
		x = maxf(x, float(b[1]))
	if x < hi:
		out.append([x, hi])
	return out


func _hits_hatch(k: int, r: Rect2) -> bool:
	for h in holes[k]:
		if Procgen.hole_rect(h).grow(0.1).intersects(r):
			return true
	return false


## A floor's room: wall paint (just inside the shell), a baseboard, the painted number, ceiling lamps.
func _room(k: int, gen := false) -> void:
	if Net.dedicated:
		return
	var B := _B(k)
	var wc: Color = WALL_COLS[int(order[k])]
	var p: Node3D = _fl[k]
	if gen:
		_room_lights(k, p, wc)   # (walls, floor, ceiling and light fittings: decor.gd shell())
		return
	Build.box(p, Vector3(HX * 2, CLEAR, 0.04), Vector3(0, B + CLEAR * 0.5, -HZ + 0.02), wc, Vector3.ZERO, false)
	Build.box(p, Vector3(HX * 2, CLEAR, 0.04), Vector3(0, B + CLEAR * 0.5, HZ - 0.02), wc, Vector3.ZERO, false)
	for s in [-1.0, 1.0]:
		Build.box(p, Vector3(0.04, CLEAR, HZ * 2), Vector3(s * (HX - 0.02), B + CLEAR * 0.5, 0), wc, Vector3.ZERO, false)
		Build.box(p, Vector3(0.06, 0.18, HZ * 2), Vector3(s * (HX - 0.05), B + 0.09, 0), wc.darkened(0.4), Vector3.ZERO, false)
		Build.box(p, Vector3(HX * 2, 0.18, 0.06), Vector3(0, B + 0.09, s * (HZ - 0.05)), wc.darkened(0.4), Vector3.ZERO, false)
	var num := Build.label(p, str(k + 1), Vector3(HX - 2.0, B + 3.2, -HZ + 0.05), 260, Color(1, 1, 1, 0.75), false)
	num.outline_size = 0
	num.modulate = wc.darkened(0.3)
	# Ceiling lamps: pointed down (they never light the floor above through the slab), no shadows.
	for x in [-7.0, 0.0, 7.0]:
		var sl := SpotLight3D.new()
		sl.light_color = LIGHT_COLS[int(order[k])]
		sl.light_energy = 2.2
		sl.spot_range = 13.0
		sl.spot_angle = 62.0
		sl.spot_attenuation = 0.6
		sl.shadow_enabled = false
		p.add_child(sl)
		sl.position = Vector3(x, B + CLEAR - 0.25, 0.0)
		sl.rotation_degrees = Vector3(-90, 0, 0)
		Build.cyl(p, 0.35, 0.12, Vector3(x, B + CLEAR - 0.08, 0.0), Color(1.0, 0.97, 0.88), Vector3.ZERO, false)


## A generated floor's painted number and its three ceiling spot lights (the same as _room's).
func _room_lights(k: int, p: Node3D, wc: Color) -> void:
	var B := _B(k)
	var num := Build.label(p, str(k + 1), Vector3(HX - 2.0, B + 3.2, -HZ + 0.07), 260, Color(1, 1, 1, 0.75), false)
	num.outline_size = 0
	num.modulate = wc.darkened(0.3)
	for x in [-7.0, 0.0, 7.0]:
		var sl := SpotLight3D.new()
		sl.light_color = LIGHT_COLS[int(order[k])]
		sl.light_energy = 2.2
		sl.spot_range = 13.0
		sl.spot_angle = 62.0
		sl.spot_attenuation = 0.6
		sl.shadow_enabled = false
		p.add_child(sl)
		sl.position = Vector3(x, B + CLEAR - 0.25, 0.0)
		sl.rotation_degrees = Vector3(-90, 0, 0)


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


## The hatch lids in floor k's ceiling: shut = a collider and a plain wooden lid flush with the ceiling;
## open = no collider, the lid stands up on its hinge, and daylight from the floor above spills down the gap.
## Nothing marks them: from below a shut hatch is a square in the ceiling.
func _lids(k: int) -> void:
	var out: Array = []
	var y := _B(k) + FH
	for h in holes[k]:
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
		var spill: SpotLight3D = null
		if not Net.dedicated:
			Build.box(piv, Vector3(w - 0.04, 0.1, d - 0.04), Vector3(0, -0.05, d * 0.5), Color(0.55, 0.4, 0.25), Vector3.ZERO, false)
			Build.box(piv, Vector3(0.12, 0.06, 0.3), Vector3(0, -0.12, d * 0.75), Color(0.35, 0.33, 0.3), Vector3.ZERO, false)   # latch
			spill = SpotLight3D.new()
			spill.light_color = Color(1.0, 0.96, 0.86)
			spill.light_energy = 0.0
			spill.spot_range = 11.0
			spill.spot_angle = 24.0
			spill.shadow_enabled = false
			spill.visible = false
			_fl[k].add_child(spill)
			spill.position = c + Vector3(0, 1.4, 0)
			spill.rotation_degrees = Vector3(-90, 0, 0)
		out.append({"cs": cs, "piv": piv, "c": c, "spill": spill})
	lids.append(out)


## Static furniture: a block from y0 to top (local to floor k). It's a perch for the bots and the hot-foot.
## show = false: the collider only (a model or a cylinder is the look).
func _blk(k: int, x: float, z: float, w: float, d: float, top: float, col: Color, y0 := 0.0, show := true) -> void:
	var h := top - y0
	var B := _B(k)
	if show:
		Build.box(_par, Vector3(w, h, d), Vector3(x, B + y0 + h * 0.5, z), col)
	else:
		Build.collider(_par, Vector3(w, h, d), Vector3(x, B + y0 + h * 0.5, z))
	fixtures.append({"p": Vector3(x, B + top, z), "s": Vector3(w, h, d), "k": k})


## A platform (0.25 thick, top at `top`) on four posts down to the floor (the posts are looks only).
func _plat(k: int, x: float, z: float, w: float, d: float, top: float, col: Color, show := true) -> void:
	_blk(k, x, z, w, d, top, col, top - 0.25, show)
	if Net.dedicated or not show:
		return
	var B := _B(k)
	for sx in [-1.0, 1.0]:
		for sz in [-1.0, 1.0]:
			Build.box(_par, Vector3(0.1, top - 0.25, 0.1), Vector3(x + sx * (w * 0.5 - 0.07), B + (top - 0.25) * 0.5, z + sz * (d * 0.5 - 0.07)), col.darkened(0.3), Vector3.ZERO, false)


## A platform hung from the ceiling on four chains (looks only).
func _hang(k: int, x: float, z: float, w: float, d: float, top: float, col: Color, show := true) -> void:
	_blk(k, x, z, w, d, top, col, top - 0.25, show)
	if Net.dedicated or not show:
		return
	var B := _B(k)
	var ch := CLEAR - top
	for sx in [-1.0, 1.0]:
		for sz in [-1.0, 1.0]:
			Build.box(_par, Vector3(0.04, ch, 0.04), Vector3(x + sx * (w * 0.5 - 0.1), B + top + ch * 0.5, z + sz * (d * 0.5 - 0.1)), Color(0.3, 0.3, 0.32), Vector3.ZERO, false)


## A shelf fixed to a wall ("n" back, "s" front, "w" left, "e" right): u = along the wall, w = length, d = depth.
func _wshelf(k: int, wall: String, u: float, w: float, d: float, top: float, col: Color) -> void:
	var r := _on_wall(wall, u, d * 0.5)
	_wshelf_at(k, r[0], r[1], w, d, top, col)


## The same from its centre c (y 0) and the wall's outward normal n (procgen.gd records these).
func _wshelf_at(k: int, c: Vector3, n: Vector3, w: float, d: float, top: float, col: Color, show := true) -> void:
	var along_x := absf(n.z) > 0.5
	_blk(k, c.x, c.z, w if along_x else d, d if along_x else w, top, col, top - 0.2, show)
	if Net.dedicated or not show:
		return
	var t: Vector3 = n.cross(Vector3.UP)
	for s in [-1.0, 1.0]:
		var bp: Vector3 = c + t * s * (w * 0.5 - 0.2) - n * (d * 0.5 - 0.1)
		Build.box(_par, Vector3(0.08, 0.5, 0.08) + Vector3(absf(n.x), 0, absf(n.z)) * maxf(d - 0.2, 0.1), Vector3(bp.x, _B(k) + top - 0.45, bp.z) + n * (d * 0.5 - 0.15), col.darkened(0.35), Vector3.ZERO, false)


## A stack of toy blocks (s x s) from the floor up to top (a perch); colours start at i.
func _tower(k: int, x: float, z: float, s: float, top: float, i: int, show := true) -> void:
	var y := 0.0
	var j := 0
	while y < top - 0.01:
		var hgt := minf(1.2, top - y)
		if show:
			Build.box(_par, Vector3(s, hgt, s), Vector3(x, _B(k) + y + hgt * 0.5, z), TOY[(i + j) % TOY.size()])
		else:
			Build.collider(_par, Vector3(s, hgt, s), Vector3(x, _B(k) + y + hgt * 0.5, z))
		y += hgt
		j += 1
	fixtures.append({"p": Vector3(x, _B(k) + top, z), "s": Vector3(s, top, s), "k": k})


## A point `off` metres out from a wall at `u` along it -> [point (y 0), outward normal].
func _on_wall(wall: String, u: float, off: float) -> Array:
	match wall:
		"n":
			return [Vector3(u, 0, -HZ + off), Vector3(0, 0, 1)]
		"s":
			return [Vector3(u, 0, HZ - off), Vector3(0, 0, -1)]
		"w":
			return [Vector3(-HX + off, 0, u), Vector3(1, 0, 0)]
	return [Vector3(HX - off, 0, u), Vector3(-1, 0, 0)]


func _deco(k: int, size: Vector3, local_c: Vector3, col: Color) -> void:
	if not Net.dedicated:
		Build.box(_par, size, local_c + Vector3(0, _B(k), 0), col, Vector3.ZERO, false)


## A solid prop that isn't a perch (looks + a collider): obstacles, room clutter.
func _solid(k: int, size: Vector3, local_c: Vector3, col: Color) -> void:
	Build.box(_par, size, local_c + Vector3(0, _B(k), 0), col)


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
	climbs.append({"box": AABB(c - size * 0.5, size), "k": floor_of(c.y - size.y * 0.5)})


## Wall the hole touches -> [point on the wall at the hole, outward normal].
func _wall_at(h: Array, wall: String) -> Array:
	match wall:
		"w":
			return [Vector3(-HX + 0.05, 0, float(h[1])), Vector3(1, 0, 0)]
		"e":
			return [Vector3(HX - 0.05, 0, float(h[1])), Vector3(-1, 0, 0)]
		"s":
			return [Vector3(float(h[0]), 0, HZ - 0.05), Vector3(0, 0, -1)]
	return [Vector3(float(h[0]), 0, -HZ + 0.05), Vector3(0, 0, 1)]


## A ladder on a wall or a face (`at` on it, n its outward normal) from y0 up to y1 (local).
func _ladder(k: int, at: Vector3, n: Vector3, y0: float, col := Color(0.78, 0.6, 0.35), y1 := FH + 0.3, show := true) -> void:
	var B := _B(k)
	var t := n.cross(Vector3.UP)
	var h := y1 - y0
	var c := Vector3(at.x, B + y0 + h * 0.5, at.z) + n * 0.05
	if not Net.dedicated and show:
		for s in [-1.0, 1.0]:
			Build.box(_par, Vector3(0.07, h, 0.07), c + t * 0.27 * s, col, Vector3.ZERO, false)
		var y := y0 + 0.25
		while y < y1 - 0.05:
			Build.box(_par, Vector3(absf(t.x) * 0.54 + 0.05, 0.05, absf(t.z) * 0.54 + 0.05), Vector3(c.x, B + y, c.z), col.lightened(0.15), Vector3.ZERO, false)
			y += 0.3
	_climb_vol(c + n * 0.12, Vector3(absf(t.x) * 0.8 + absf(n.x) * 0.45, h, absf(t.z) * 0.8 + absf(n.z) * 0.45), n, B + y1)


## A rope (or a pipe) hanging from the ceiling (or from over the next floor, through a hatch) down to y0;
## you can climb it from y0 to y1 (local). At y1 you get off onto whatever is within reach, if anything.
func _rope(k: int, x: float, z: float, y0: float, y1 := FH + 0.3, pipe := false) -> void:
	var B := _B(k)
	var vt := maxf(y1, CLEAR)
	var h := vt - y0
	if not Net.dedicated:
		if pipe:
			Build.cyl(_par, 0.09, vt + 0.0, Vector3(x, B + vt * 0.5, z), Color(0.55, 0.58, 0.6), Vector3.ZERO, false)
			var y := 1.0
			while y < vt - 0.3:
				Build.cyl(_par, 0.13, 0.1, Vector3(x, B + y, z), Color(0.45, 0.47, 0.5), Vector3.ZERO, false)
				y += 1.5
		else:
			Build.cyl(_par, 0.045, h, Vector3(x, B + y0 + h * 0.5, z), Color(0.85, 0.72, 0.45), Vector3.ZERO, false)
			Build.cyl(_par, 0.11, 0.16, Vector3(x, B + y0 + 0.08, z), Color(0.75, 0.6, 0.35), Vector3.ZERO, false)
			var y := y0 + 0.5
			while y < vt - 0.4:
				Build.cyl(_par, 0.075, 0.08, Vector3(x, B + y, z), Color(0.75, 0.6, 0.35), Vector3.ZERO, false)
				y += 0.6
	_climb_vol(Vector3(x, B + y0 + (y1 - y0) * 0.5, z), Vector3(0.3, y1 - y0, 0.3), Vector3.ZERO, B + y1)


## A climbing wall: a painted panel with holds on a wall, centre `at` (on the wall), width w, from y0 up to y1.
## Where it's under the ceiling you can only go sideways.
func _holds(k: int, at: Vector3, n: Vector3, w: float, y0: float, col: Color, y1 := FH + 0.3, show := true) -> void:
	var B := _B(k)
	var t := n.cross(Vector3.UP)
	var h := y1 - y0
	var c := Vector3(at.x, B + y0 + h * 0.5, at.z)
	var vt := minf(y1, CLEAR)
	if not Net.dedicated and show:
		Build.box(_par, Vector3(absf(t.x) * w + absf(n.x) * 0.04, vt - y0, absf(t.z) * w + absf(n.z) * 0.04), Vector3(c.x, B + y0 + (vt - y0) * 0.5, c.z) + n * 0.04, col, Vector3.ZERO, false)
		var rng := RandomNumberGenerator.new()
		rng.seed = k * 31 + int(at.x * 10.0) + int(at.z * 7.0)
		var hc := [Color(0.95, 0.3, 0.3), Color(0.3, 0.8, 0.35), Color(0.3, 0.5, 0.95), Color(0.98, 0.85, 0.2), Color(0.85, 0.4, 0.9)]
		var y := y0 + 0.2
		while y < vt - 0.1:
			var u := -w * 0.5 + 0.2
			while u < w * 0.5 - 0.1:
				var p := Vector3(c.x, B + y + rng.randf_range(-0.08, 0.08), c.z) + t * (u + rng.randf_range(-0.1, 0.1)) + n * 0.09
				Build.box(_par, Vector3(0.13, 0.1, 0.13), p, hc[rng.randi() % hc.size()], Vector3.ZERO, false)
				u += 0.45
			y += 0.42
	_climb_vol(c + n * 0.2, Vector3(absf(t.x) * w + absf(n.x) * 0.45, h, absf(t.z) * w + absf(n.z) * 0.45), n, B + y1)


# ------------------------------------------------------------------ routes (bots) and decoys (lab)

func _wp(k: int, x: float, y: float, z: float, a: String, n := Vector3.ZERO, c := Vector3.ZERO) -> Dictionary:
	return {"p": Vector3(x, _B(k) + y, z), "a": a, "n": n, "c": c, "t": INF, "b": _B(k) + y}


## Stand on (x, y, z): walk there (a step, or a jump-and-pull-up when it's higher).
func _go(k: int, x: float, y: float, z: float) -> Dictionary:
	return _wp(k, x, y, z, "go")


## Jump across a gap onto (x, y, z).
func _jp(k: int, x: float, y: float, z: float) -> Dictionary:
	return _wp(k, x, y, z, "jump")


## Climb the ladder / rope / pipe / holds at (x, z) (n = its outward normal, zero for a rope) from standing at
## height y; it's climbable from y0 to top (local). c = where to head on it (default: straight up).
func _clmb(k: int, x: float, y: float, z: float, n: Vector3, y0: float, top: float, c = null) -> Dictionary:
	var w := _wp(k, x, y, z, "climb", n, c if c != null else Vector3(x, _B(k) + top, z))
	w.t = _B(k) + top
	w.b = _B(k) + y0
	return w


## Jump up through the hatch over you and pull yourself over its rim toward (x, z) on the floor above.
func _up(k: int, x: float, z: float) -> Dictionary:
	var p := Vector3(x, _B(k) + FH, z)
	return {"p": p, "a": "up", "n": Vector3.ZERO, "c": p, "t": INF, "b": p.y}


func _route(k: int, wps: Array) -> void:
	routes[k].append(wps)


## A climbable that goes nowhere: `top` (local) is the highest point it gets you to. soft = a generated false
## chain (a dead end for Reach.safe(), not for a great jumper: procgen.gd check).
func _decoy(k: int, what: String, top: Vector3, soft := false) -> void:
	decoys[k].append({"what": what, "p": top + Vector3(0, _B(k), 0), "soft": soft})


## Exits. Ladder up the wall the hatch touches, from y0 (stand at y).
func _x_ladder(k: int, hi: int, wall: String, y0: float, y: float, col := Color(0.78, 0.6, 0.35)) -> Dictionary:
	var h: Array = holes[k][hi]
	var wa := _wall_at(h, wall)
	_ladder(k, wa[0], wa[1], y0, col)
	return _clmb(k, wa[0].x, y, wa[0].z, wa[1], y0, FH + 0.3, Vector3(float(h[0]), _B(k) + FH, float(h[1])) + (wa[1] as Vector3) * 0.9)


## Rope (or pipe) down the middle of a hatch to y0 (stand at y).
func _x_rope(k: int, hi: int, y0: float, y: float, pipe := false) -> Dictionary:
	var h: Array = holes[k][hi]
	_rope(k, h[0], h[1], y0, FH + 0.3, pipe)
	return _clmb(k, h[0], y, h[1], Vector3.ZERO, y0, FH + 0.3, Vector3(float(h[0]), _B(k) + FH, float(h[1])))


## Climbing holds on the wall the hatch touches: a panel w wide, its middle `off` along the wall from the hatch,
## from y0; the climber starts at `from` (local x, z: the bot climbs where it stands) and goes sideways into the hatch.
func _x_holds(k: int, hi: int, wall: String, w: float, off: float, y0: float, y: float, from: Vector2, panel: Color) -> Dictionary:
	var h: Array = holes[k][hi]
	var wa := _wall_at(h, wall)
	var n: Vector3 = wa[1]
	var t := n.cross(Vector3.UP)
	_holds(k, wa[0] + t * off, n, w, y0, panel)
	var wallp: Vector3 = wa[0] + t * ((Vector3(from.x, 0, from.y) - wa[0]).dot(t))
	return _clmb(k, wallp.x, y, wallp.z, n, y0, FH + 0.3, Vector3(float(h[0]), _B(k) + FH, float(h[1])) + n * 0.5)


# ------------------------------------------------------------------ the floors
# Room: x -12.5..12.5, z -7.5 (back, "n") .. 7.5 (front, "s"), floor 0 .. ceiling 8.7. TOPP (6.9) is the
# highest perch you fit on. Bots climb steps of up to ~1.8 m (jump + pull-up), gaps up to ~1.4 m.
# Keep the floor clear for a metre round the hatches of the floor below (people come up there).
# A decoy's top must be out of reach of every exit and of every higher perch of a real route (lab lava_decoys).

func _f_garage(k: int) -> void:
	var metal := Color(0.45, 0.48, 0.52)
	var red := Color(0.78, 0.16, 0.14)
	# (painted floor, parking bays, oil stains, the roll-up door: _dress)
	# A: workbench -> tool cabinet -> pallet rack -> ladder up the back wall into the corner hatch.
	_blk(k, -6.0, -6.9, 3.0, 1.2, 1.0, WOOD)                                        # workbench
	_deco(k, Vector3(3.0, 1.6, 0.05), Vector3(-6.0, 2.2, -HZ + 0.06), Color(0.75, 0.62, 0.42))   # pegboard
	_blk(k, -8.2, -6.95, 1.2, 1.1, 2.6, red)                                         # tool cabinet
	_plat(k, -10.8, -6.0, 3.0, 3.0, 4.4, metal)                                      # pallet rack
	_solid(k, Vector3(1.0, 0.9, 1.0), Vector3(-11.4, 4.85, -5.2), Color(0.75, 0.6, 0.4))   # boxes on the rack
	var xa := _x_ladder(k, 0, "n", 4.4, 4.4, metal)
	_route(k, [_go(k, -6.0, 1.0, -6.6), _go(k, -8.2, 2.6, -6.8), _go(k, -10.0, 4.4, -6.3), xa])
	# B: the car -> the overhead storage lofts -> the rope in the middle hatch.
	_blk(k, -5.8, -2.0, 4.4, 2.0, 1.1, red, 0.3)                                     # the car
	_blk(k, -5.8, -2.0, 2.2, 1.8, 1.7, Color(0.7, 0.82, 0.92), 1.1)
	for wx in [-7.2, -4.4]:
		for wz in [-2.9, -1.1]:
			Build.cyl(_par, 0.34, 0.26, Vector3(wx, _B(k) + 0.34, wz), Color(0.1, 0.1, 0.1), Vector3(90, 0, 0), false)
	_hang(k, -2.6, -2.0, 3.0, 2.0, 3.4, WOOD)                                       # storage loft A
	_hang(k, 0.95, -2.0, 2.9, 2.0, 5.0, WOOD)                                       # storage loft B
	var xb := _x_rope(k, 1, 5.4, 5.0)
	_route(k, [_go(k, -4.4, 1.1, -2.0), _go(k, -5.6, 1.7, -2.0), _go(k, -3.3, 3.4, -2.0), _jp(k, 1.2, 5.0, -2.0), xb])
	# C: tyre stack -> steel shelving -> the drain pipe -> the high shelf under the hatch by the side wall.
	_blk(k, 6.0, 6.2, 1.0, 1.0, 1.0, Color(0.12, 0.12, 0.13))                        # tyres
	_blk(k, 7.8, 6.6, 1.6, 1.0, 2.6, metal)
	_blk(k, 9.9, 6.6, 1.6, 1.0, 4.4, metal)
	_rope(k, 11.3, 5.5, 4.2, TOPP + 0.3, true)                                     # drain pipe
	_blk(k, 11.3, 4.1, 2.4, 1.8, TOPP, metal, TOPP - 0.25)                          # high shelf
	_route(k, [_go(k, 6.0, 1.0, 6.2), _go(k, 7.8, 2.6, 6.6), _go(k, 9.9, 4.4, 6.6),
		_clmb(k, 11.3, 4.4, 5.5, Vector3.ZERO, 4.2, TOPP + 0.3), _go(k, 10.9, TOPP, 4.0), _up(k, 10.9, 2.4)])
	# Decoys: a wall ladder to a shelf of paint tins, a rope from a ceiling hook, pegboard holds up to a ledge,
	# the water heater's flue pipe.
	_ladder(k, Vector3(-HX + 0.05, 0, 1.6), Vector3(1, 0, 0), 0.0, Color(0.7, 0.7, 0.72), 4.3)
	_wshelf(k, "w", 3.0, 1.6, 0.9, 4.0, WOOD)
	_deco(k, Vector3(0.5, 0.4, 1.0), Vector3(-12.1, 4.2, 3.0), Color(0.3, 0.5, 0.8))
	_decoy(k, "paint shelf", Vector3(-12.0, 4.0, 3.0))
	_rope(k, -1.0, 5.0, 1.6, 5.0)
	_decoy(k, "hook rope", Vector3(-1.0, 5.0, 5.0))
	_holds(k, Vector3(8.0, 0, -HZ + 0.05), Vector3(0, 0, 1), 3.0, 0.4, Color(0.7, 0.58, 0.4), 4.3)
	_wshelf(k, "n", 8.0, 3.0, 0.8, 4.0, WOOD)
	_decoy(k, "pegboard ledge", Vector3(8.0, 4.0, -7.1))
	_blk(k, -11.6, 6.6, 1.1, 1.1, 2.2, WHITE)                                        # water heater
	_rope(k, -11.6, 6.6, 2.2, 6.4, true)
	_decoy(k, "flue pipe", Vector3(-11.6, 6.4, 6.6))


func _f_kitchen(k: int) -> void:
	var cab := Color(0.95, 0.95, 0.92)
	var tile := Color(0.5, 0.75, 0.92)
	var top := Color(0.35, 0.35, 0.38)
	# A: counter -> pantry -> upper cabinets (a gap) -> the top shelf under the hatch.
	_blk(k, -7.9, -7.0, 1.8, 1.0, 1.0, cab)
	_deco(k, Vector3(1.8, 0.05, 1.0), Vector3(-7.9, 1.02, -7.0), top)
	_blk(k, -6.4, -7.0, 1.2, 1.0, 2.6, cab)                                          # pantry
	_blk(k, -5.1, -7.15, 1.4, 0.7, 4.2, cab, 3.6)                                    # upper cabinet
	_blk(k, -2.6, -7.15, 1.6, 0.7, 5.6, cab, 5.0)                                    # upper cabinet (a gap)
	_blk(k, -0.2, -6.9, 2.0, 1.2, TOPP, cab, TOPP - 0.3)                             # top shelf
	_route(k, [_go(k, -7.9, 1.0, -7.0), _go(k, -6.4, 2.6, -7.0), _go(k, -5.1, 4.2, -7.15), _jp(k, -2.6, 5.6, -7.15),
		_go(k, -0.2, TOPP, -6.9), _up(k, -0.2, -5.2)])
	# B: bench -> china hutch -> tile climbing wall (holds) sideways into the hatch by the left wall.
	_blk(k, -10.2, 4.4, 1.4, 0.8, 1.0, WOOD)                                         # bench
	_blk(k, -11.8, 4.4, 1.4, 1.6, 2.4, DARK_WOOD)                                    # hutch
	var xb := _x_holds(k, 1, "w", 4.0, 1.2, 3.4, 2.4, Vector2(-11.8, 4.4), tile)
	_route(k, [_go(k, -10.2, 1.0, 4.4), _go(k, -11.6, 2.4, 4.4), xb])
	# C: the island -> baker's rack -> the pot rack (hung) -> the chain in the hatch.
	_blk(k, 2.5, 5.0, 4.0, 2.0, 1.0, cab)                                            # island
	_deco(k, Vector3(4.1, 0.06, 2.1), Vector3(2.5, 1.03, 5.0), top)
	_blk(k, 5.4, 6.2, 1.2, 1.2, 2.6, Color(0.2, 0.2, 0.22))                          # baker's rack
	_hang(k, 7.4, 5.8, 2.0, 1.6, 4.2, Color(0.55, 0.35, 0.2))                       # pot rack
	for i in 3:
		Build.cyl(_par, 0.18, 0.2, Vector3(6.8 + i * 0.6, _B(k) + 3.8, 5.8), Color(0.75, 0.45, 0.25), Vector3.ZERO, false)
	var xc := _x_rope(k, 2, 5.0, 4.2)
	_route(k, [_go(k, 3.8, 1.0, 5.0), _go(k, 5.4, 2.6, 6.2), _go(k, 7.2, 4.2, 5.8), xc])
	# Decoys: step ladder to the top of the tall cabinets, the range hood's duct, pendant lamps over nothing.
	_blk(k, 12.0, -3.5, 1.0, 3.0, 3.5, cab)                                          # tall cabinets
	_ladder(k, Vector3(11.5, 0, -3.5), Vector3(-1, 0, 0), 0.0, Color(0.8, 0.8, 0.82), 3.8)
	_decoy(k, "cabinet top", Vector3(12.0, 3.5, -3.5))
	_blk(k, 9.0, -6.9, 1.4, 1.2, 1.0, Color(0.2, 0.2, 0.22))                         # stove
	_blk(k, 9.0, -7.1, 1.6, 0.8, 2.8, Color(0.75, 0.75, 0.78), 2.2)                  # range hood
	_rope(k, 9.0, -7.2, 2.8, 7.5, true)                                            # duct
	_decoy(k, "hood duct", Vector3(9.0, 7.5, -7.2))
	_hang(k, -1.2, 2.5, 0.9, 0.9, 2.9, Color(0.95, 0.85, 0.5))                       # pendant lamps
	_hang(k, -3.5, 2.0, 0.9, 0.9, 4.4, Color(0.95, 0.85, 0.5))
	_decoy(k, "pendant lamp", Vector3(-3.5, 4.4, 2.0))
	_solid(k, Vector3(1.6, 3.4, 1.4), Vector3(-8.5, 1.7, -1.5), WHITE)               # the big fridge (nothing on it)


func _f_kids(k: int) -> void:
	var toy := TOY
	# A: toy chest -> bunk -> top bunk -> the ladder up the side wall.
	_blk(k, 9.1, -0.3, 1.0, 1.0, 0.8, toy[1])                                        # toy chest
	_plat(k, 11.15, -0.6, 2.7, 2.0, 2.2, Color(0.95, 0.6, 0.5))                       # bunk
	_plat(k, 11.4, -3.7, 2.2, 2.6, 4.0, Color(0.5, 0.75, 0.95))                       # top bunk
	_deco(k, Vector3(2.0, 0.25, 2.4), Vector3(11.4, 4.12, -3.7), Color(0.95, 0.95, 0.85))
	var xa := _x_ladder(k, 0, "e", 4.0, 4.0, WOOD)
	_route(k, [_go(k, 9.1, 0.8, -0.3), _go(k, 11.0, 2.2, -0.6), _go(k, 11.2, 4.0, -2.8), xa])
	# B: giant toy blocks climbing round to the one under the hatch (the last two are jumps).
	var blocks := [[-1.5, 5.8, 1.0], [-3.0, 6.4, 2.4], [-4.6, 6.6, 3.8], [-6.6, 6.2, 5.2], [-6.0, 4.0, TOPP]]
	for i in blocks.size():
		_tower(k, blocks[i][0], blocks[i][1], 1.2, blocks[i][2], i)
	_route(k, [_go(k, -1.5, 1.0, 5.8), _go(k, -3.0, 2.4, 6.4), _go(k, -4.6, 3.8, 6.6), _jp(k, -6.6, 5.2, 6.4),
		_jp(k, -6.0, TOPP, 4.2), _up(k, -6.0, 2.3)])
	# C: dresser -> wardrobe -> the climbing frame -> the rope in the hatch.
	_blk(k, 5.5, -7.1, 1.8, 0.8, 1.2, Color(0.95, 0.95, 0.9))                         # dresser
	_blk(k, 3.5, -7.0, 1.8, 1.0, 2.8, Color(0.6, 0.8, 0.6))                           # wardrobe
	_plat(k, 2.5, -5.6, 1.8, 1.2, 4.4, toy[0])                                       # climbing frame
	var xc := _x_rope(k, 2, 5.2, 4.4)
	_route(k, [_go(k, 5.5, 1.2, -7.1), _go(k, 3.5, 2.8, -7.0), _go(k, 2.5, 4.4, -5.6), xc])
	# Decoys: the swing rope, a bookshelf ladder to the top shelf, a climbing wall to the kite shelf.
	_rope(k, -8.0, -2.0, 1.0, 6.0)
	_deco(k, Vector3(0.9, 0.08, 0.35), Vector3(-8.0, 1.0, -2.0), Color(0.95, 0.35, 0.3))   # swing seat
	_decoy(k, "swing rope", Vector3(-8.0, 6.0, -2.0))
	_blk(k, -12.0, -4.5, 1.0, 3.0, 4.6, Color(0.95, 0.85, 0.5))                       # bookshelf
	_ladder(k, Vector3(-11.5, 0, -4.5), Vector3(1, 0, 0), 0.0, WOOD, 4.9)
	_decoy(k, "bookshelf top", Vector3(-12.0, 4.6, -4.5))
	_holds(k, Vector3(7.5, 0, HZ - 0.05), Vector3(0, 0, -1), 3.0, 0.4, Color(0.6, 0.85, 0.95), 4.8)
	_wshelf(k, "s", 7.5, 3.0, 0.8, 4.5, WOOD)
	_decoy(k, "kite shelf", Vector3(7.5, 4.5, 7.1))


func _f_laundry(k: int) -> void:
	var appl := Color(0.95, 0.96, 0.97)
	# A: washer -> washer+dryer -> wall shelves (a gap) -> the top shelf under the hatch.
	_blk(k, -2.3, -7.05, 1.0, 0.9, 1.0, appl)
	_blk(k, -3.5, -7.05, 1.0, 0.9, 2.6, appl)
	_deco(k, Vector3(0.6, 0.6, 0.05), Vector3(-3.5, 1.9, -6.58), Color(0.3, 0.35, 0.4))
	_wshelf(k, "n", -5.3, 1.8, 0.8, 4.2, WOOD)
	_wshelf(k, "n", -7.3, 0.8, 0.8, 5.6, WOOD)
	_blk(k, -9.0, -6.9, 1.8, 1.2, TOPP, WOOD, TOPP - 0.25)
	_route(k, [_go(k, -2.3, 1.0, -7.0), _go(k, -3.5, 2.6, -7.0), _go(k, -5.3, 4.2, -7.1), _jp(k, -7.3, 5.6, -7.1),
		_go(k, -9.0, TOPP, -6.8), _up(k, -9.0, -5.2)])
	# B: sink -> tall cabinet -> the drying loft against the front wall -> its ladder up into the hatch.
	_blk(k, 8.2, 7.05, 1.6, 0.9, 1.0, appl)                                         # sink
	_blk(k, 6.6, 7.0, 1.2, 1.0, 2.6, Color(0.7, 0.85, 0.85))                         # tall cabinet
	_plat(k, 4.0, 6.65, 2.4, 1.7, 4.2, WOOD)                                       # drying loft
	for i in 4:   # washing on a line under the loft
		_deco(k, Vector3(0.5, 0.7, 0.04), Vector3(3.0 + i * 0.6, 3.2, 5.9), [Color(0.95, 0.5, 0.5), Color(0.5, 0.7, 0.95), WHITE, Color(0.95, 0.85, 0.4)][i])
	var xb := _x_ladder(k, 1, "s", 4.2, 4.2, Color(0.7, 0.7, 0.72))
	_route(k, [_go(k, 8.2, 1.0, 7.0), _go(k, 6.6, 2.6, 7.0), _go(k, 4.9, 4.2, 6.4), xb])
	# C: laundry baskets -> the boiler -> the drain pipe through the hatch.
	_blk(k, 6.0, 4.4, 1.0, 1.0, 1.0, Color(0.85, 0.85, 0.9))                          # baskets
	_blk(k, 7.5, 2.7, 1.4, 1.4, 2.4, Color(0.75, 0.3, 0.2))                           # boiler
	var xc := _x_rope(k, 2, 4.2, 2.4, true)
	_route(k, [_go(k, 6.0, 1.0, 4.4), _go(k, 7.5, 2.4, 2.7), xc])
	# Decoys: a bed-sheet rope, a ladder up the shelving in the corner, a climbing wall to the detergent shelf.
	_rope(k, -10.0, 0.0, 1.6, 6.5)
	_deco(k, Vector3(1.2, 2.0, 0.05), Vector3(-10.0, 4.0, 0.15), Color(0.95, 0.95, 1.0))
	_decoy(k, "bed-sheet rope", Vector3(-10.0, 6.5, 0.0))
	_blk(k, 12.1, -6.75, 0.8, 1.5, 4.6, Color(0.7, 0.85, 0.85))                        # corner shelving
	_ladder(k, Vector3(11.7, 0, -6.75), Vector3(-1, 0, 0), 0.0, Color(0.7, 0.7, 0.72), 4.9)
	_decoy(k, "corner shelving", Vector3(12.1, 4.6, -6.75))
	_holds(k, Vector3(-HX + 0.05, 0, 1.0), Vector3(1, 0, 0), 2.0, 0.3, Color(0.6, 0.85, 0.9), 5.3)
	_wshelf(k, "w", 1.0, 2.0, 0.8, 5.0, WOOD)
	_decoy(k, "detergent shelf", Vector3(-12.1, 5.0, 1.0))


func _f_living(k: int) -> void:
	# A: sofa -> the low bookcase -> the bookcase wall (holds) sideways into the hatch.
	_blk(k, 6.3, -6.0, 2.6, 1.0, 1.0, Color(0.35, 0.5, 0.78))                          # sofa
	_blk(k, 5.6, -7.1, 2.4, 0.8, 2.6, DARK_WOOD)                                       # low bookcase
	var xa := _x_holds(k, 0, "n", 4.2, -1.5, 3.6, 2.6, Vector2(5.6, -7.1), Color(0.4, 0.25, 0.16))
	_route(k, [_go(k, 6.3, 1.0, -6.0), _go(k, 5.6, 2.6, -7.0), xa])
	# B: piano -> cabinet -> curtain rope -> the chandelier under the hatch.
	_blk(k, -9.0, 2.4, 2.0, 1.2, 1.4, Color(0.1, 0.1, 0.12))                           # piano
	_blk(k, -7.2, 2.3, 1.2, 1.4, 3.0, DARK_WOOD)                                       # cabinet
	_rope(k, -5.4, 1.2, 3.4, TOPP + 0.3)
	_hang(k, -4.0, 0.5, 2.2, 2.2, TOPP, Color(0.95, 0.8, 0.35))                        # chandelier
	_route(k, [_go(k, -9.0, 1.4, 2.4), _go(k, -7.2, 3.0, 2.3), _clmb(k, -5.4, 3.0, 1.2, Vector3.ZERO, 3.4, TOPP + 0.3),
		_go(k, -4.0, TOPP, 0.5), _up(k, -4.0, -1.2)])
	# C: armchair -> the mantelpiece -> the niche -> the iron ladder up the chimney into the hatch.
	_blk(k, 10.4, 4.5, 1.0, 1.0, 1.0, Color(0.6, 0.55, 0.4))                           # armchair
	_blk(k, 11.85, 4.5, 1.3, 2.2, 2.4, Color(0.62, 0.32, 0.25))                         # fireplace + mantel
	_deco(k, Vector3(0.05, 0.9, 1.2), Vector3(11.18, 0.6, 4.5), Color(0.12, 0.08, 0.06))
	_blk(k, 12.0, 2.4, 1.0, 1.4, 4.0, Color(0.62, 0.32, 0.25))                          # chimney niche
	var xc := _x_ladder(k, 2, "e", 5.6, 4.0, Color(0.25, 0.25, 0.27))
	_route(k, [_go(k, 10.4, 1.0, 4.5), _go(k, 11.8, 2.4, 4.6), _go(k, 12.0, 4.0, 2.6), xc])
	# Decoys: the curtains, the tall bookcase with its own ladder, the picture-frame wall to a picture ledge.
	for x in [-10.0, -8.6]:
		_rope(k, x, 7.1, 0.8, 6.0)
		_deco(k, Vector3(1.1, 6.0, 0.08), Vector3(x, 4.0, 7.3), Color(0.75, 0.2, 0.25))
	_decoy(k, "curtain", Vector3(-10.0, 6.0, 7.1))
	_blk(k, -12.0, -1.5, 1.0, 3.0, 4.4, DARK_WOOD)                                     # tall bookcase
	_ladder(k, Vector3(-11.5, 0, -1.5), Vector3(1, 0, 0), 0.0, WOOD, 4.7)
	_decoy(k, "tall bookcase", Vector3(-12.0, 4.4, -1.5))
	_holds(k, Vector3(1.5, 0, HZ - 0.05), Vector3(0, 0, -1), 3.0, 0.4, Color(0.85, 0.75, 0.55), 4.7)
	_wshelf(k, "s", 1.5, 3.0, 0.8, 4.4, WOOD)
	_decoy(k, "picture ledge", Vector3(1.5, 4.4, 7.1))


func _f_library(k: int) -> void:
	var books := [Color(0.6, 0.2, 0.2), Color(0.2, 0.35, 0.6), Color(0.25, 0.5, 0.3), Color(0.7, 0.55, 0.2)]
	# A: desk -> filing cabinet -> the gallery along the left wall -> the library ladder into the hatch.
	_blk(k, -8.7, -0.5, 1.8, 1.0, 0.8, WOOD)                                           # desk
	_blk(k, -10.4, -0.8, 0.8, 0.8, 2.6, Color(0.5, 0.52, 0.55))                         # filing cabinet
	_blk(k, -12.05, -2.5, 0.9, 7.0, 4.4, DARK_WOOD, 4.1)                                # gallery
	var xa := _x_ladder(k, 0, "w", 4.4, 4.4, WOOD)
	_route(k, [_go(k, -8.7, 0.8, -0.5), _go(k, -10.4, 2.6, -0.8), _go(k, -12.0, 4.4, -1.0), xa])
	# B: reading chair -> book stacks, each higher, with gaps -> the last stack under the hatch.
	_blk(k, -1.1, -1.5, 1.0, 1.0, 1.0, Color(0.5, 0.25, 0.2))                           # reading chair
	var stacks := [[0.4, 0.8, 1.8, 2.4], [2.3, 0.6, 1.4, 3.8], [4.1, 0.6, 1.4, 5.4], [6.4, 1.2, 1.4, TOPP]]
	for i in stacks.size():
		var s: Array = stacks[i]
		_blk(k, s[0], -1.5, s[1], s[2], s[3], books[i % books.size()])
	_route(k, [_go(k, -1.1, 1.0, -1.5), _go(k, 0.4, 2.4, -1.5), _jp(k, 2.3, 3.8, -1.5), _jp(k, 4.1, 5.4, -1.5),
		_jp(k, 6.4, TOPP, -1.5), _up(k, 6.4, -3.1)])
	# C: footstool -> a rope up to the reading balcony -> the balcony's holds sideways into the hatch.
	_blk(k, 3.4, 5.6, 0.8, 0.8, 0.6, Color(0.5, 0.25, 0.2))                            # footstool
	_rope(k, 2.4, 6.0, 1.8, 4.5)
	_wshelf(k, "s", 1.2, 2.4, 0.9, 4.2, DARK_WOOD)                                      # reading balcony (to x 2.4: you top out from either side of the rope)
	var xc := _x_holds(k, 2, "s", 4.4, 1.6, 5.2, 4.2, Vector2(1.0, 7.0), Color(0.3, 0.2, 0.12))
	_route(k, [_go(k, 3.4, 0.6, 5.6), _clmb(k, 2.4, 0.6, 6.0, Vector3.ZERO, 1.8, 4.5), _go(k, 1.0, 4.2, 7.0), xc])
	# Decoys: the other gallery with its rolling ladder, a loft over the reading nook, a bell rope.
	_blk(k, 12.05, -4.0, 0.9, 4.0, 4.4, DARK_WOOD, 4.1)
	_ladder(k, Vector3(11.55, 0, -4.0), Vector3(-1, 0, 0), 0.0, WOOD, 4.7)
	_decoy(k, "right gallery", Vector3(12.0, 4.4, -4.0))
	_plat(k, 9.5, -6.7, 3.0, 1.6, 4.0, WOOD)                                           # reading loft
	_ladder(k, Vector3(9.5, 0, -5.9), Vector3(0, 0, 1), 0.0, WOOD, 4.3)
	_decoy(k, "reading loft", Vector3(9.5, 4.0, -6.7))
	_rope(k, -8.5, 3.0, 1.8, 6.0)
	_decoy(k, "bell rope", Vector3(-8.5, 6.0, 3.0))
	_solid(k, Vector3(1.0, 1.6, 1.0), Vector3(-5.0, 0.8, 4.5), Color(0.4, 0.3, 0.2))     # the globe stand


func _f_attic(k: int) -> void:
	var beam := Color(0.5, 0.36, 0.22)
	# (rafters and the ridge: _dress)
	# A: trunk -> box pile -> wardrobe -> the collar beam -> the rope through the roof hatch.
	_blk(k, -3.4, -7.0, 1.2, 0.8, 0.8, Color(0.45, 0.3, 0.2))                          # trunk
	_blk(k, -5.0, -7.0, 1.2, 1.0, 2.2, Color(0.75, 0.6, 0.4))                          # boxes
	_blk(k, -6.8, -7.05, 1.2, 0.9, 3.6, Color(0.4, 0.3, 0.22))                         # wardrobe
	_blk(k, -7.0, -5.6, 6.0, 0.6, 5.2, beam, 4.9)                                      # collar beam
	var xa := _x_rope(k, 0, 6.0, 5.2)
	_route(k, [_go(k, -3.4, 0.8, -7.0), _go(k, -5.0, 2.2, -7.0), _go(k, -6.8, 3.6, -7.05), _go(k, -6.8, 5.2, -5.6), xa])
	# B: crate -> dresser -> old wardrobe -> the second beam -> a crate on a hanging shelf under the hatch.
	_blk(k, 1.5, 3.5, 1.0, 1.0, 1.0, Color(0.62, 0.46, 0.28))                          # crate
	_blk(k, 3.4, 3.5, 1.2, 1.2, 2.4, Color(0.55, 0.42, 0.3))                           # dresser
	_blk(k, 5.2, 5.4, 1.0, 1.2, 4.0, Color(0.4, 0.3, 0.22))                            # old wardrobe
	_blk(k, 6.4, 6.05, 0.6, 2.9, 5.6, beam, 5.3)                                       # beam
	_hang(k, 8.0, 3.5, 2.0, 2.0, TOPP, Color(0.62, 0.46, 0.28))                        # hanging shelf
	_route(k, [_go(k, 1.5, 1.0, 3.5), _go(k, 3.4, 2.4, 3.5), _jp(k, 5.2, 4.0, 5.4), _go(k, 6.4, 5.6, 5.4),
		_jp(k, 8.0, TOPP, 3.5), _up(k, 8.0, 1.9)])
	# C: steamer trunks -> a hanging lamp -> the iron rungs up the chimney into the hatch.
	_blk(k, 9.5, -7.05, 1.0, 0.9, 1.2, Color(0.45, 0.3, 0.2))
	_blk(k, 10.8, -7.1, 0.8, 0.8, 2.8, Color(0.5, 0.35, 0.25))
	_hang(k, 10.4, -5.0, 0.8, 0.8, 4.2, Color(0.95, 0.85, 0.5))                       # lamp
	_deco(k, Vector3(0.04, CLEAR, 2.4), Vector3(HX - 0.06, CLEAR * 0.5, -5.0), Color(0.62, 0.32, 0.25))   # chimney breast
	var xc := _x_ladder(k, 2, "e", 6.2, 4.2, Color(0.25, 0.25, 0.27))
	_route(k, [_go(k, 9.5, 1.2, -7.0), _go(k, 10.8, 2.8, -7.1), _jp(k, 10.4, 4.2, -5.0), xc])
	# Decoys: a rope from the ridge, a ladder to a storage platform, a climbing wall to a ledge.
	_rope(k, 0.0, -1.0, 2.0, 6.5)
	_decoy(k, "ridge rope", Vector3(0.0, 6.5, -1.0))
	_plat(k, -11.0, 6.0, 3.0, 3.0, 4.8, WOOD)                                          # storage platform
	_ladder(k, Vector3(-11.0, 0, 4.5), Vector3(0, 0, -1), 0.0, WOOD, 5.1)
	_decoy(k, "storage platform", Vector3(-11.0, 4.8, 6.0))
	_holds(k, Vector3(-HX + 0.05, 0, 1.5), Vector3(1, 0, 0), 2.6, 0.4, Color(0.55, 0.45, 0.35), 4.3)
	_wshelf(k, "w", 1.5, 2.6, 0.8, 4.0, beam)
	_decoy(k, "rafter ledge", Vector3(-12.1, 4.0, 1.5))


func _f_roof(k: int) -> void:
	var B := _B(k)
	# parapets
	for s in [-1.0, 1.0]:
		_deco(k, Vector3(0.3, 1.0, HZ * 2 + 0.6), Vector3(s * (HX + 0.15), 0.2, 0), Color(0.6, 0.6, 0.62))
		_deco(k, Vector3(HX * 2 + 0.6, 1.0, 0.3), Vector3(0, 0.2, s * (HZ + 0.15)), Color(0.6, 0.6, 0.62))
	# the water tower: four legs, the tank (top TANK_TOP), a ladder up its front
	var tc := Vector3(-1.0, 0, 1.0)
	for lx in [-1.15, 1.15]:
		for lz in [-1.15, 1.15]:
			Build.box(_par, Vector3(0.2, 2.8, 0.2), Vector3(tc.x + lx, B + 1.4, tc.z + lz), Color(0.35, 0.25, 0.2))
	_blk(k, tc.x, tc.z, 2.6, 2.6, TANK_TOP - B, Color(0.62, 0.42, 0.28), 2.8)
	_deco(k, Vector3(2.8, 0.15, 2.8), Vector3(tc.x, 2.85, tc.z), Color(0.3, 0.3, 0.32))
	_ladder(k, Vector3(tc.x, 0, tc.z + 1.32), Vector3(0, 0, 1), 0.0, Color(0.7, 0.7, 0.72), TANK_TOP - B + 0.3)
	_route(k, [_go(k, tc.x + 1.4, 0.0, tc.z + 2.2), _clmb(k, tc.x, 0.0, tc.z + 1.32, Vector3(0, 0, 1), 0.0, TANK_TOP - B + 0.3, Vector3(tc.x, TANK_TOP, tc.z))])
	# AC units and the chimney
	_blk(k, 4.0, 3.0, 1.4, 1.0, 1.2, Color(0.75, 0.78, 0.8))
	_blk(k, 5.8, -2.5, 1.2, 1.2, 1.2, Color(0.75, 0.78, 0.8))
	_blk(k, 11.6, 4.8, 1.2, 2.4, 3.0, Color(0.62, 0.32, 0.25))
	_blk(k, -9.0, 4.2, 1.0, 1.0, 1.1, Color(0.75, 0.78, 0.8))


# ------------------------------------------------------------------ lava look (client)

# (cull_back, 2026-12-05 PC run: a ghost on a storey under the lava saw its underside as a glowing lava
# "ceiling" across the room; from below the room's own ceiling shows now)
const LAVA_SHADER := """
shader_type spatial;
render_mode unshaded, cull_back, depth_draw_always;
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
	if Net.lab.begins_with("lava_shot_f") or Net.lab.begins_with("lava_shot_r"):
		var k := _shot_floor()
		var rs: Array = routes[k]
		if i == 0:
			return Vector3(0.0, k * FH + 1.0, 0.0)
		if not rs.is_empty():
			var w0: Dictionary = rs[(i - 1) % rs.size()][0]
			return (w0.p as Vector3) + Vector3.UP * 0.95
	var row := i / 8
	var col := i % 8
	return Vector3(-7.0 + col * 1.6 + row * 0.8, 1.0, 4.2 + row * 0.9)


## Screenshots: lava_shot_f<k> = floor k; lava_shot_r<theme> = wherever that room is in this tower
## (procgen.gd THEMES: 0 garage .. 6 attic), with --cam given as if it were the garage.
func _shot_floor() -> int:
	if Net.lab.begins_with("lava_shot_r"):
		return maxi(order.find(clampi(int(Net.lab.substr(11)), 0, NF - 1)), 0)
	if Net.lab.begins_with("lava_shot_f"):
		return clampi(int(Net.lab.substr(11)), 0, NF)
	return 0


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
			"lava_sfx", "lava_sfx_net":
				_spawn_my_bots(2)
			"lava_climb", "lava_climb_en":
				_spawn_my_bots(7)
			"lava_climb_16":
				_spawn_my_bots(15)
			"lava_routes", "lava_procgen":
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
	_rising = false
	_pk_snd.clear()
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
	enemies.reset(EnLab.level_for(Net.lab, setting("enemies")))
	var hc := _headcount()
	speed = 1.0 if hc <= 4 else (1.04 if hc <= 8 else (1.08 if hc <= 12 else 1.12))
	if Net.lab == "lava_float" or Net.lab == "lava_touch" or Net.lab.begins_with("lava_sfx") or Net.lab == "lava_moves" or Net.lab == "lava_climbshot" or Net.lab.begins_with("lava_jump") or Net.lab == "lava_unstuck" or Net.lab == "lava_pace" or Net.lab == "lava_decoys" or Net.lab == "lava_cam" or Net.lab == "lava_seed_net" or PkLab.wants(Net.lab):
		round_time = 999.0
		if Net.lab == "lava_float":
			_lab_float_setup()
		elif Net.lab == "lava_pace":
			_lab_pace()
		elif Net.lab == "lava_decoys":
			_lab_decoys()
	elif Net.lab == "lava_routes" or Net.lab == "lava_procgen":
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
	var pid: int = p.peer_id
	if Net.players.has(pid):
		LevelSeed.send(self, pid, tower_seed)   # late joiners build the same tower (a second copy is ignored)
	p.parkour = Net.lab != "lava_moves"
	if round_n > 0 and phase == "play" and Net.lab != "lava_jump_net" and Net.lab != "lava_pk_net":
		toast[p.peer_id] = true
		_to_lurker(p, p.global_position)


## Floor k's furniture (the first 4/6/8/10 pieces by head count), where it isn't blocked.
func _spawn_floor(k: int) -> void:
	if k >= NF or _furn_done.has(k):
		return
	_furn_done[k] = true
	var want: int = [4, 6, 8, 10][_tier(_headcount())]
	var lay: Array = FURN[int(order[k])]
	for i in mini(want, lay.size()):
		var L: Array = lay[i]
		if _furn_blocked(k, L):
			continue
		_spawn_piece(L[0], Vector3(L[1], _B(k) + float(L[4]), L[2]), L[3], k)


## A furniture slot that would sit inside a fixture, or over a hatch of the floor below (it'd fall through).
func _furn_blocked(k: int, L: Array) -> bool:
	var s: Vector3 = KINDS[L[0]].size
	var r := maxf(s.x, s.z) * 0.5 + 0.1
	var at := Rect2(float(L[1]) - r, float(L[2]) - r, r * 2.0, r * 2.0)
	for f in fixtures:
		if int(f.k) != k:
			continue
		var fs: Vector3 = f.s
		var fp: Vector3 = f.p
		if fp.y - fs.y > _B(k) + float(L[4]) + s.y + 0.3:
			continue   # high up: it goes under it
		if at.intersects(Rect2(fp.x - fs.x * 0.5, fp.z - fs.z * 0.5, fs.x, fs.z)):
			return true
	if k > 0:
		for h in holes[k - 1]:
			if at.intersects(Rect2(float(h[0]) - float(h[2]) * 0.5 - 0.3, float(h[1]) - float(h[3]) * 0.5 - 0.3, float(h[2]) + 0.6, float(h[3]) + 0.6)):
				return true
	if tower_seed != 0:   # a generated floor: not in front of a ladder, rope or climbing wall either
		for c in climbs:
			var cb: AABB = c.box
			if int(c.k) == k and cb.position.y < _B(k) + float(L[4]) + s.y + 1.0 and at.intersects(Rect2(cb.position.x - 0.3, cb.position.z - 0.3, cb.size.x + 0.6, cb.size.z + 0.6)):
				return true
	return false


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
	# (the look only: the garage's floaters are its own junk, not living-room furniture; the kinds that had no
	# model get one; the physics stays the kind's box)
	var mdl: String = (RAFT_LOOK.get(int(order[k]) if k < order.size() else -1, {}) as Dictionary).get(kind, d.get("model", RAFT_MODEL.get(kind, "")))
	if mdl != "" and not OLD_LOOK:
		data["model"] = mdl
	elif d.has("model"):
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
	var drive := Net.lab.begins_with("lava_climb") or Net.lab == "lava_routes" or Net.lab == "lava_procgen" or Net.lab.begins_with("lava_sfx")
	for pid in my_bots:
		game.inputs[pid] = bot_input(pid, _bt) if drive or Net.lab.begins_with("lava_shot") else {"m": Vector2.ZERO, "b": 0}
	if Net.lab.begins_with("lava_climb"):
		game.inputs[1] = bot_input(1, _bt)
	super.server_tick(dt)
	_parkour_sfx(dt)
	enemies.tick(dt)
	if _pk != null and phase in ["post", "done"]:
		_pk.round_ended(phase)   # (lava_pk_net: report and stop its client if the round ends first)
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
	var r := surge_of(n - 1) * speed
	if not below:
		r = maxf(r, FAST)   # everyone's already up there: don't make them wait (it creeps again near the floor)
	return r


## The lava's surge through floor k (m/s, before the head-count speed-up).
func surge_of(k: int) -> float:
	if k >= 0 and k < surge_k.size() and float(surge_k[k]) > 0.0:
		return float(surge_k[k])
	return SURGE0 + SURGE_STEP * k


## The surge that gets the lava to height h (local, the top of the safe way) SPARE_SAFE after the safe way's
## time t: the hatches open with the lava OPEN_H under the floor, it pauses `pause`, then surges.
static func surge_for(t: float, h: float, pause: float) -> float:
	var d := t / (1.0 - SPARE_SAFE)
	if d - pause <= 0.1:
		return SURGE_MAX
	return clampf((h - OPEN_H) / (d - pause), SURGE_MIN, SURGE_MAX)


## When the lava reaches height h (local) on floor k after its hatches open (s): the deadline of a way whose
## top is at h. (Ignores the head-count speed-up: 1.0 up to 4 players.)
func deadline(k: int, h: float) -> float:
	return float(PAUSES[k]) + (h - OPEN_H) / surge_of(k)


## The next floor whose hatches the lava hasn't opened yet at height y (NF = the roof).
static func next_open(y: float) -> int:
	return clampi(int(floor((y - OPEN_H) / FH)) + 1, 0, NF)


func _lava_tick(dt: float) -> void:
	if _clock < GRACE:
		lava_y = LAVA0
		_rising = false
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
			_rising = false
			return
		_pause = 0.0
	if not _rising and lava_y < LAVA_TOP:
		_surge()
	_rising = true
	lava_y = minf(LAVA_TOP, lava_y + lava_rate(lava_y, below) * dt)
	# hatches open when the lava gets OPEN_H deep on their floor
	for f in NF:
		if lk[f] == 0 and lava_y >= f * FH + OPEN_H:
			_open(f)


## The lava starts rising (after the grace, after each pause): a deep swell from the surface under the room.
func _surge() -> void:
	var k := clampi(floor_of(lava_y + 0.5), 0, NF)
	game.sfx("fil_surge", Vector3(0, maxf(lava_y, _B(k)) + 0.3, 0), 2.0)


## Floor f's hatches open (no banner: the lids swing up with a clunk, dust puffs down, daylight spills in).
func _open(f: int) -> void:
	lk[f] = 1
	_open_t[f] = _clock
	_pause = PAUSES[f]
	_apply_lids()
	_spawn_floor(f + 1)
	enemies.floor_opened(f)
	for h in holes[f]:
		game.fx("poof", Vector3(float(h[0]), f * FH + CLEAR - 0.3, float(h[1])), 0.8)
	_send_state()


## Lid colliders follow lk (server and clients; clients have no player physics but keep them in step).
func _apply_lids() -> void:
	for f in mini(lids.size(), NF):
		for L in lids[f]:
			L.cs.set_deferred("disabled", lk[f] == 1)


func round_tick(dt: float) -> void:
	_clock += dt
	_fell_now.clear()
	_fell_y.clear()
	if EnLab.wants(Net.lab) and _en_lab().tick(dt):
		return
	if Net.lab == "lava_float":
		_lab_float_tick()
		return
	if Net.lab == "lava_moves":
		_lab_moves_tick(dt)
		return
	if Net.lab == "lava_climbshot":
		_lab_climbshot_tick(dt)
		return
	if Net.lab == "lava_jump_feel":
		_lab_feel_tick(dt)
		return
	if Net.lab == "lava_jump_net":
		_lab_jnet_tick(dt)
		return
	if PkLab.wants(Net.lab):
		_pk_lab().tick(dt)
		return
	if Net.lab == "lava_routes" or Net.lab == "lava_procgen":
		_lab_routes_tick(dt)
		return
	if Net.lab == "lava_unstuck":
		_lab_unstuck()
		return
	if Net.lab == "lava_seed_net":
		_lab_seed_tick(dt)
		return
	if Net.lab == "lava_cam":
		_lab_cam_tick()
		return
	if Net.lab == "lava_sfx" or Net.lab == "lava_sfx_net":
		_lab_sfx_tick(dt)
		return
	if Net.lab == "lava_touch":
		_lab_touch_tick(dt)
	elif Net.lab.begins_with("lava_shot"):
		# screenshots: the lava on floor k's floor, its hatches opening after a second, bots climbing its routes
		var k := _shot_floor()
		lava_y = _B(k) + 0.05 if k > 0 or _clock > 1.0 else LAVA0
		if Net.lab.begins_with("lava_shot_r"):
			lava_y = _B(k) - 0.6   # (the room's own floor stays visible)
			if not _lab.has("cam") and game._shot_cam.size() == 6:
				_lab["cam"] = true   # --cam is given on the garage floor: move it up to this room
				game._shot_cam[1] = float(game._shot_cam[1]) + _B(k)
				game._shot_cam[4] = float(game._shot_cam[4]) + _B(k)
		for p in players():
			_lab_safe[p.peer_id] = true
		for f in NF:
			if (f < k or f == k and _clock > 1.0) and lk[f] == 0:
				lk[f] = 1
				_apply_lids()
				_send_state()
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
		end_round(alive if not alive.is_empty() else _last_in(_fell_now))
	elif n == 1 and alive.is_empty():
		_round_len = _clock
		end_round([])


## The last ones went in the same tick (everyone on the water tank when the lava tops it, 2026-12-09: smoke
## ended with 3-4 winners): the one standing highest wins, then the one who got up there first; a real tie
## (same height, same moment) stays shared.
func _last_in(ids: Array) -> Array:
	if ids.size() < 2:
		return ids.duplicate()
	var hi := -INF
	for pid in ids:
		hi = maxf(hi, float(_fell_y.get(pid, -INF)))
	var top: Array = ids.filter(func(pid): return float(_fell_y.get(pid, -INF)) > hi - 0.05)
	if top.size() < 2:
		return top
	var first := INF
	for pid in top:
		first = minf(first, float(best_t.get(pid, INF)))
	return top.filter(func(pid): return float(best_t.get(pid, INF)) <= first + 0.001)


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
			for ff in range(int(best.get(pid, 0)) + 1, f + 1):
				if not _arr.has(ff):
					_arr[ff] = []
				(_arr[ff] as Array).append(_clock)
			best[pid] = f
			best_t[pid] = _clock
			rec_hi[pid] = maxi(int(rec_hi.get(pid, 0)), f + 1)
			if f == NF:
				rec_roof[pid] = minf(float(rec_roof.get(pid, INF)), _clock)
				game.sfx("fil_roof", p.global_position, 1.4)   # made it to the roof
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
			rec_hi[pid] = maxi(int(rec_hi.get(pid, 0)), f + 1)


## Landings, mantles and climbing (parkour is this game's only): from the server's bodies, to everyone near.
## A landing needs a real fall (faster than 4 m/s down); climbing taps once on the grab and then every
## 0.38 s while you move on it.
func _parkour_sfx(dt: float) -> void:
	for p in players():
		var pid: int = p.peer_id
		if not p.parkour or toast.has(pid) or p.collision_layer == LURK_LAYER:
			_pk_snd.erase(pid)
			continue
		var st: Dictionary = _pk_snd.get(pid, {})
		if st.is_empty():
			st = {"air": false, "vy": 0.0, "m": int(p.pk_stats.mantles), "clb": false, "ct": 0.0}
			_pk_snd[pid] = st
		var pos: Vector3 = p.global_position
		if int(p.pk_stats.mantles) > int(st.m):
			game.sfx("fil_mantle", pos + Vector3.UP * 0.4, 1.0)
		st.m = int(p.pk_stats.mantles)
		var clb: bool = p.climbing != null
		if clb and not bool(st.clb):
			game.sfx("fil_climb", pos + Vector3.UP * 0.6, 1.0)
			st.ct = 0.38
		elif clb:
			st.ct = float(st.ct) - dt
			if float(st.ct) <= 0.0 and p.linear_velocity.length() > 0.8:
				game.sfx("fil_climb", pos + Vector3.UP * 0.6, 0.65)
				st.ct = 0.38
		st.clb = clb
		if clb or not p._mantle.is_empty() or p.knocked > 0.0:
			st.air = false
			st.vy = 0.0
		elif float(p._air_t) > 0.12:
			st.air = true
			st.vy = minf(float(st.vy), p.linear_velocity.y)
		elif float(p._air_t) <= 0.0 and bool(st.air):
			if float(st.vy) < -4.0:
				game.sfx("fil_land", pos + Vector3.DOWN * 0.8, clampf(0.45 + (-float(st.vy) - 4.0) / 8.0, 0.45, 1.4))
			st.air = false
			st.vy = 0.0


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
	game.sfx("fil_sizzle", pos + Vector3.DOWN * 0.6, 1.0)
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
	_toast_on[floor_of(p.global_position.y - 0.85)] = int(_toast_on.get(floor_of(p.global_position.y - 0.85), 0)) + 1
	fire.erase(pid)
	if lurker_did != 0:
		lurker_toasts[lurker_did] = lurker_toasts.get(lurker_did, 0) + 1
	if swapped == 0:
		_fell_now.append(pid)
		_fell_y[pid] = p.global_position.y
	_toasts_total += 1
	if toast.size() == 1 and players().size() >= 3:
		first_in[pid] = first_in.get(pid, 0) + 1
	var sh: Array = last_shove.get(pid, [0, -100.0])
	if lurker_did == 0 and _clock - float(sh[1]) < 3.0 and int(sh[0]) != pid and int(sh[0]) != 0 and not toast.has(int(sh[0])):
		pushed_in[int(sh[0])] = pushed_in.get(int(sh[0]), 0) + 1
	game.fx("poof", p.global_position, 1.2)
	game.fx("steam", p.global_position, 1.0)
	game.sfx("fil_sizzle", p.global_position, 1.6, 0.75)
	var left := alive_ids().size()
	if swapped == 0:
		game.announce("%s %s" % [pname_of(pid).to_upper(), "CRISPY" if how != "toasted" else "TOASTED"], left <= 2)
	_to_lurker(p)
	_send_state()


func _to_bench(p) -> void:
	respawn(p, BENCH + Vector3(randf_range(-3.0, 3.0), 1.2, randf_range(-3.0, 3.0)))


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


## Records (scripts/records.gd): the highest floor reached in any round, and the fastest climb to the roof.
func records_stats() -> Dictionary:
	return {"floor": {"label": "Highest floor", "fmt": "int", "prefix": "FLOOR ", "names": {NF + 1: "THE ROOF"}, "by": rec_hi},
		"roof": {"label": "Fastest to the roof", "fmt": "time", "low": true, "by": rec_roof}}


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
	lines.append(tower_name())   # (the card's details, hold Tab: a good tower can be played again with --fil-seed)
	return lines


func on_spectator_joined(pid: int) -> void:
	LevelSeed.send(self, pid, tower_seed)


## The gameplay clip's director (scripts/clip_lab.gd) never follows a toasted lurker down in the lava.
func clip_skip(pid: int) -> bool:
	return toast.has(pid)


## "Tower 482913" (the seed: --fil-seed=482913 builds it again) or "Classic tower".
func tower_name() -> String:
	return LevelSeed.label(tower_seed, "Tower")


## The how-to-play card (Tab), with the tower's number small in its corner chip (no line on the screen).
func tab_card() -> Dictionary:
	var c: Dictionary = (META.card as Dictionary).duplicate(true)
	if tower_seed < 0:
		return {}
	c["id"] = "floor_is_lava:%d" % tower_seed
	c["title"] = title if title != "" else str(META.name)
	c["team"] = "%s  ·  %s" % [str(META.card.team), tower_name()]
	return c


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
	var l: Array = d.get("lk", [])
	if _cl.is_empty():   # (joined mid-match: the hatches already open are no news, no fil_hatch for them)
		for f in mini(l.size(), _cl_lk.size()):
			_cl_lk[f] = int(l[f])
	_cl = d
	if not multiplayer.is_server():
		var ch := false
		for f in mini(l.size(), NF):
			ch = ch or lk[f] != int(l[f])
			lk[f] = int(l[f])
		if ch:
			_apply_lids()


# ------------------------------------------------------------------ client visuals

func _process(dt: float) -> void:
	if Net.lab == "lava_seed_client":
		_seed_client_tick()
	if Net.lab == "lava_jump_client":
		_jnet_client(dt)
	if Net.lab == "lava_pk_client":
		_pk_lab().client(dt)
	if Net.lab == "lava_sfx_client" and multiplayer.has_multiplayer_peer() and not multiplayer.is_server():
		_lab_rep_t -= dt
		if _lab_rep_t <= 0.0:
			_lab_rep_t = 0.5
			rpc_id(1, "_lab_heard", Audio.tally.duplicate())
	if Net.dedicated or game == null or _lava_node == null or _cl.is_empty():
		return
	var want := float(_cl.get("y", LAVA0))
	_cl_y = lerpf(_cl_y, want, 1.0 - exp(-6.0 * dt)) if absf(_cl_y - want) < 1.0 else want
	_lava_node.position.y = _cl_y
	_lids_tick(dt)
	_vis_tick()
	_light_tick()
	_pants_tick()
	_eyes_tick()
	_bubbles_tick(dt)
	_amb_tick()


## The lava ambience: one bubbling loop under you, its level from how far the lava is below your feet (the
## camera's when you're out). No distance falloff of its own: lava_amb_db is the whole curve.
func _amb_tick() -> void:
	var at := Vector3.ZERO
	var me = game.players_by_peer.get(Net.my_id()) if multiplayer.has_multiplayer_peer() else null
	if me != null and is_instance_valid(me) and not (_cl.get("o", []) as Array).has(Net.my_id()):
		at = me.global_position + Vector3.DOWN * 0.85
	elif game.rig != null and game.rig.cam != null:
		at = game.rig.cam.global_position
	else:
		return
	amb_db = lava_amb_db(at.y - _cl_y)
	if _amb == null:
		_amb = Audio.loop_player(self, "fil_lava_loop", -80.0)
		if _amb == null:
			return
		_amb.attenuation_model = AudioStreamPlayer3D.ATTENUATION_DISABLED
		_amb.max_distance = 0.0
	_amb.global_position = Vector3(at.x, _cl_y, at.z)
	_amb.volume_db = lerpf(_amb.volume_db, amb_db, 0.1)
	_amb.pitch_scale = 0.9 + 0.15 * clampf(1.0 - (at.y - _cl_y) / 9.0, 0.0, 1.0)


## Ambience level (dB) with the lava d metres under you: -4 at the surface (or in it), about -18 at 3 m, -34 a
## floor up (9 m: through the slab it's a far-off rumble), silent two floors up.
static func lava_amb_db(d: float) -> float:
	if d <= 0.0:
		return -4.0
	if d <= 12.0:
		return -4.0 - 30.0 * pow(d / 12.0, 0.7)
	return maxf(-80.0, -34.0 - (d - 12.0) * 3.0)


## lava_sfx_net: the --join client's sound tally (labs only; ignored otherwise).
@rpc("any_peer", "call_remote", "reliable")
func _lab_heard(d: Dictionary) -> void:
	if Net.lab == "lava_sfx_net" and multiplayer.is_server():
		lab_heard = d


func _lids_tick(dt: float) -> void:
	var l: Array = _cl.get("lk", [])
	for f in mini(l.size(), lids.size()):
		var open := int(l[f]) == 1
		var was := int(_cl_lk[f]) == 1
		for L in lids[f]:
			var piv: Node3D = L.piv
			piv.rotation.x = lerpf(piv.rotation.x, deg_to_rad(-100.0) if open else 0.0, 1.0 - exp(-2.5 * dt))
			# daylight from the floor above spills down the gap as the lid swings up
			var sp: SpotLight3D = L.spill
			if sp != null:
				sp.visible = open
				sp.light_energy = lerpf(sp.light_energy, 3.0 if open else 0.0, 1.0 - exp(-1.5 * dt))
			if open and not was:
				Audio.at("fil_hatch", L.c, 1.2)   # (the cue that the way up is open: no banner)
		_cl_lk[f] = 1 if open else 0


## Only the floors next to the camera are drawn (closed rooms: you can't see the others anyway; the fly-over
## is inside the garage too). Everything in the tower cutaway shot.
func _vis_tick() -> void:
	var k := 99
	if game.rig != null and game.rig.cam != null and game.hud != null and Net.lab != "lava_shot_tower":
		var cam: Camera3D = game.rig.close_cam if game.rig.close_cam.current else game.rig.cam
		k = floor_of(cam.global_position.y - 1.0)
	if k == _vis_k:
		return
	_vis_k = k
	for i in _fl.size():
		(_fl[i] as Node3D).visible = k == 99 or absi(i - k) <= 1 or (k >= NF - 1 and i == NF)


func _light_tick() -> void:
	if _lava_light == null:
		_lava_light = OmniLight3D.new()
		_lava_light.light_color = Color(1.0, 0.45, 0.15)
		_lava_light.omni_range = 16.0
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
	# (no embers or fire puffs while the lava is just under a floor: they rose through the boards as soft
	# yellow blobs on the floor above)
	var under_floor := fposmod(_cl_y, FH) > FH - 1.3
	_embers.emitting = _cl_y > -0.5 and not under_floor
	_embers.global_position = Vector3(0, _cl_y + 0.05, 0)
	if _cl_y <= -0.5 or under_floor:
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


func _plan_for(pid: int, k: int, pos := Vector3.ZERO) -> Dictionary:
	var pl: Dictionary = _bot_plan.get(pid, {})
	if pl.is_empty() or int(pl.k) != k:
		var rs: Array = routes[k]
		# the least used route on this floor, the nearer the better (ties: by a hash, so not everyone picks the same)
		var r := 0
		if not rs.is_empty():
			var use: Array = []
			for i in rs.size():
				var w0: Vector3 = rs[i][0].p
				use.append(_hash01(pid * 7.3 + k * 1.9 + i) * 0.5 + Vector2(w0.x - pos.x, w0.z - pos.z).length() / 12.0)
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


## The last perch of a route before its exit (bots wait there while the hatches are shut).
## Bots that misjudge (skill): live play, or a lab started with --lava-bot-skill.
func _bot_sloppy() -> bool:
	return Net.lab == "" or "--lava-bot-skill" in OS.get_cmdline_user_args()


func _wait_i(route: Array) -> int:
	var wi := 0
	for j in route.size() - 1:
		if str(route[j].a) in ["go", "jump", "long"]:
			wi = j
	return wi


## How far pos is from a waypoint's perch (its rect, "hs" = half size; else its middle), flat.
static func _wp_gap(w: Dictionary, pos: Vector3) -> float:
	var p: Vector3 = w.p
	if not w.has("hs"):
		return Vector2(p.x - pos.x, p.z - pos.z).length()
	var hs: Vector2 = w.hs
	return Vector2(maxf(absf(pos.x - p.x) - hs.x, 0.0), maxf(absf(pos.z - p.z) - hs.y, 0.0)).length()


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
	var pl := _plan_for(pid, k, pos)
	var rs: Array = routes[k]
	if rs.is_empty():
		return {"m": Vector2.ZERO, "b": 0}
	var route: Array = rs[int(pl.r)]
	var open: bool = k >= NF or lk[k] == 1
	# Skill (docs/designs/bots.md): live bots (and --lava-bot-skill) misjudge; the labs' bots climb like experts
	# (lava_routes / lava_climb / fil_sweep measure the routes, not the bots).
	var sk: float = BotBrain.skill(pid) if _bot_sloppy() else 1.0
	if not pl.has("sk_set"):
		pl["sk_set"] = true
		# a sloppy climber sometimes tries a dead end first (a shelf that leads nowhere) before the real way up
		if sk < 1.0 and k < NF and k < decoys.size() and not (decoys[k] as Array).is_empty() and randf() < (1.0 - sk) * 0.45:
			var dd: Dictionary = decoys[k][randi() % (decoys[k] as Array).size()]
			pl["decoy"] = dd.p
			pl["decoy_t"] = randf_range(3.0, 6.0)
	if open and float(pl.get("decoy_t", 0.0)) > 0.0 and k < NF:
		pl["decoy_t"] = float(pl.decoy_t) - 1.0 / 60.0
		var dp: Vector3 = pl.decoy
		var dto := Vector3(dp.x - pos.x, 0, dp.z - pos.z)
		var dmv := dto.normalized() if dto.length() > 0.3 else Vector3.ZERO
		if feet - _B(k) < 0.4 and dto.length() > 1.6:
			dmv = _nav_dir(pid, k, pos, dp, dmv)
		var dgr: bool = p._ground() != null or p._feet_ground() != null
		var db := 1 if dgr and dto.length() < 1.8 and dp.y > feet + 0.3 and p.linear_velocity.y < 0.5 else 0
		return {"m": Vector2(dmv.x, dmv.z).limit_length(1.0), "a": dmv if dmv.length() > 0.01 else Vector3.FORWARD, "b": db}
	if k >= NF and feet > TANK_TOP - 0.3:
		return {"m": Vector2.ZERO, "b": 0}   # on the water tower: stay put
	var dt := 1.0 / 60.0
	pl.t = float(pl.t) + dt
	var i := int(pl.i)
	if not open:
		# hatches shut: climb as far as the route's last perch and wait there
		var wi := _wait_i(route)
		if i >= wi:
			i = wi
			pl.i = wi
			pl.t = 0.0
	elif float(pl.wait) > 0.0:
		pl.wait = float(pl.wait) - dt
	if i >= route.size():
		i = route.size() - 1
	var w: Dictionary = route[i]
	var target: Vector3 = w.p
	var to := Vector3(target.x - pos.x, 0, target.z - pos.z)
	var dist := to.length()
	var grounded: bool = p._ground() != null or p._feet_ground() != null
	var mv := Vector3.ZERO
	var b := 0
	# already up on a later perch of the route (a jump that carried on into a pull-up, on the generated chains
	# where perches stand close): carry on from there
	if str(w.a) in ["go", "jump", "long"] and grounded:
		var j := i + 1
		while j < route.size() and str(route[j].a) in ["go", "jump", "long"] and (open or j <= _wait_i(route)):
			var pj: Vector3 = route[j].p
			if absf(pj.y - feet) < 0.3 and (_wp_gap(route[j], pos) < 0.2 if route[j].has("hs") else Vector2(pj.x - pos.x, pj.z - pos.z).length() < 1.0):
				i = j
				pl.i = j
				pl.t = 0.0
				w = route[j]
				target = w.p
				to = Vector3(target.x - pos.x, 0, target.z - pos.z)
				dist = to.length()
			j += 1
	if p.climbing != null and str(w.a) != "climb":
		# on a climb that isn't on the way (walked into a rope): down it and off
		var cn: Vector3 = p._climb_n(p.climbing)
		return {"m": Vector2(cn.x, cn.z), "a": cn, "b": 0}
	match str(w.a):
		"go", "jump":
			var on_it := dist < 0.35 and absf(target.y - feet) < 0.3
			if on_it and grounded:
				# (shut: on up to the last perch before the exit and wait there; open: on after a short beat)
				if (open and float(pl.wait) <= 0.0 or not open and i < _wait_i(route)) and i + 1 < route.size():
					pl.i = i + 1
					pl.t = 0.0
					pl.wait = randf() * (1.0 - sk) * 1.4   # (a sloppy climber dithers on the edge)
					pl["jd"] = 2.6 + randf_range(-1.0, 0.6) * (1.0 - sk) * 1.6   # where they take off for the next jump
			else:
				mv = to.normalized() * clampf(dist * 1.6, 0.3, 1.0)
				if feet - _B(k) < 0.4 and dist > 1.6:
					mv = _nav_dir(pid, k, pos, target, mv)   # on the floor, far off: round the furniture
				# (a generated way's jump says where to take off: "jd" from the far perch's middle, just short of the
				# near edge (procgen.gd: its gaps are 2.3-2.7 m); a sloppy bot misjudges it by its own jd's error)
				var jd := float(w.jd) + (float(pl.get("jd", 2.6)) - 2.6) * 0.5 if w.has("jd") else float(pl.get("jd", 2.6))
				var near := _wp_gap(w, pos) < 0.9 if w.has("hs") else dist < 1.6
				if grounded and (str(w.a) == "jump" and dist < jd and dist > 0.4 or target.y > feet + 0.3 and near):
					b |= 1
		"long":
			# a long jump (procgen.gd _long_wp): back to the far end of the runway, then a sprint off its edge "e",
			# jump held to the top
			var e: Vector3 = w.e
			var rbk: Vector3 = w.rb
			var fwd := Vector3(target.x - e.x, 0, target.z - e.z).normalized()
			var on_land := absf(target.y - feet) < 0.3 and (_wp_gap(w, pos) < 0.05 if w.has("hs") else dist < 0.6)
			if grounded and on_land and p.linear_velocity.y <= 0.5:
				pl.erase("lr")
				pl.erase("lj")
				if dist < 0.35:
					if (open and float(pl.wait) <= 0.0 or not open and i < _wait_i(route)) and i + 1 < route.size():
						pl.i = i + 1
						pl.t = 0.0
						pl.wait = randf() * (1.0 - sk) * 1.4
				else:
					mv = to.normalized() * clampf(dist * 1.6, 0.3, 1.0)   # landed: on to its middle
			elif grounded and not pl.has("lj") and absf(feet - e.y) < 0.3:
				if not pl.get("lr", false):
					var tb := Vector3(rbk.x - pos.x, 0, rbk.z - pos.z)
					if tb.length() > 0.3:
						mv = tb.normalized() * clampf(tb.length() * 2.0, 0.3, 1.0)
					else:
						pl["lr"] = true
				if pl.get("lr", false):
					var aim_at := e + fwd * 2.0
					mv = Vector3(aim_at.x - pos.x, 0, aim_at.z - pos.z).normalized()
					b |= 16
					# (sloppy bots take off a little early or late)
					if Vector3(pos.x - e.x, 0, pos.z - e.z).dot(fwd) > -0.2 - (1.0 - sk) * randf_range(-0.3, 0.5):
						b |= 1
						pl["lj"] = true
			elif not grounded and not pl.has("lj"):
				# still in the air off the jump onto the runway (no take-off yet): steer back down the runway, not
				# at the landing (seed 1000 F6: a bot flew the whole short runway and off its edge, again and again)
				var tb2 := Vector3(rbk.x - pos.x, 0, rbk.z - pos.z)
				mv = tb2.normalized() * clampf(tb2.length(), 0.0, 1.0)
			else:
				# in the air (or a tick after the take-off, the feet rays still on the edge): at the landing, jump held
				# while rising, still sprinting (air steering keeps the run's speed)
				mv = to.normalized() if dist > 0.05 else Vector3.ZERO
				b |= 16
				if pl.has("lj") and p.linear_velocity.y > 0.0:
					b |= 1
				if grounded and p.linear_velocity.y <= 0.0 and not on_land and absf(feet - e.y) >= 0.3:
					pl.erase("lj")   # (came down somewhere else: the stuck timer starts the way again)
					pl.erase("lr")
		"climb":
			var n: Vector3 = w.n
			var c: Vector3 = w.c
			if bool(w.get("lunge", false)) and pl.has("lunged") and p.climbing == null and not grounded:
				pl.erase("lunged")   # lunged off the top of this one: on to the next climb (it catches in the air)
				pl.i = i + 1
				pl.t = 0.0
			elif p.climbing == null and p._mantle.is_empty() and grounded and feet > float(w.t) - 0.6 and i + 1 < route.size():
				pl.i = i + 1   # topped out onto the perch it leads to
				pl.t = 0.0
			elif p.climbing != null and bool(w.get("lunge", false)) and pos.y + 0.25 >= float(w.t) - 0.08:
				# at the top of a climb with a gap over it: a lunge up (stick toward it, a fresh jump)
				var ax2 := Vector3(c.x - pos.x, 0, c.z - pos.z)
				mv = ax2.normalized() if ax2.length() > 0.02 else p.facing
				if n != Vector3.ZERO:
					mv = -n
				if not (int(game.inputs.get(pid, {}).get("b", 0)) & 1):
					b |= 1
					pl["lunged"] = true
			elif p.climbing == null and not grounded and n == Vector3.ZERO and Vector2(target.x - pos.x, target.z - pos.z).length() < 1.2 and pos.y > float(w.b) - 0.5:
				# in the air by a rope (after a lunge): a light touch toward it (a full stick carries you past it)
				var ax3 := Vector3(target.x - pos.x, 0, target.z - pos.z)
				mv = (ax3.normalized() if ax3.length() > 0.02 else p.facing) * clampf(ax3.length() * 3.0, 0.32, 1.0)
			elif p.climbing != null:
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
				if feet - _B(k) < 0.4 and dist > 1.6:
					mv = _nav_dir(pid, k, pos, target, mv)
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
	# standing with jump still held (after a mantle or a landing) never jumps again: let go for a tick so the
	# next one is a fresh press (not while rising: that would cut the jump short)
	# (not while a jump is still pending: one pressed during a mantle goes off as it ends, and letting go then
	# would cut it to a hop)
	if grounded and (b & 1) and (int(game.inputs.get(pid, {}).get("b", 0)) & 1) and p.climbing == null and p.linear_velocity.y < 0.5 and p._jump_buf <= 0.0:
		b &= ~1
	# stuck on one waypoint: start the route again (or try another)
	if float(pl.t) > (8.0 if str(w.a) == "climb" else 6.0):
		pl.tries = int(pl.tries) + 1
		pl.i = 0
		pl.t = 0.0
		if int(pl.tries) >= 2:
			pl.r = (int(pl.r) + 1) % rs.size()
			pl.tries = 0
	# wedged (pushing, not moving, on the ground: between two pieces of clutter, against a lip): hop
	if grounded and p.climbing == null and mv.length() > 0.5 and Vector2(p.linear_velocity.x, p.linear_velocity.z).length() < 0.5:
		pl["stall"] = float(pl.get("stall", 0.0)) + dt
		if float(pl.stall) > 0.4 and not (int(game.inputs.get(pid, {}).get("b", 0)) & 1):
			b |= 1
			pl.stall = 0.0
	else:
		pl["stall"] = 0.0
	if str(route[0].get("way", "")) == "fast":
		b |= 16   # (the fast way: sprinting, climbing in the fast gear)
	var aim := mv if mv.length() > 0.01 else Vector3.FORWARD
	# shove a neighbour now and then (not while climbing)
	if p.slap_cd <= 0.0 and grounded and phase == "play" and _hash01(floor(t * 1.5) + pid * 1.7) < 0.08 and not Net.lab in ["lava_routes", "lava_procgen"]:
		for o in players():
			if o == p or toast.has(o.peer_id):
				continue
			var d: Vector3 = o.global_position - pos
			if Vector2(d.x, d.z).length() < 1.1 and absf(d.y) < 0.6:
				aim = Vector3(d.x, 0, d.z).normalized()
				b |= 4
				break
	# a fresh jump is held while rising even the tick or two the feet rays still see the edge it left (else it was
	# cut to a hop: the generated ways' 2.5 m and 5.75 m jumps need the whole arc)
	var held := int(game.inputs.get(pid, {}).get("b", 0)) & 1
	if (b & 1) and not held:
		pl["jh"] = 0.35
	elif float(pl.get("jh", 0.0)) > 0.0:
		pl.jh = float(pl.jh) - dt
		if p.linear_velocity.y > 0.0 and p.climbing == null and held:
			b |= 1
	return {"m": Vector2(mv.x, mv.z).limit_length(1.0), "a": aim, "b": b}


## Bots walking across a room's floor go round the furniture: a 0.5 m grid per floor of what blocks a body
## (anything standing on the floor that is too tall to step onto, grown by the body's radius), a breadth-first
## distance field from the cells near its target, and the bot heads for the cheapest cell it can see straight
## (_nav_dir). Built the first time a floor is asked for.
const NAV_CELL := 0.5
const NAV_W := 50   # (HX * 2 / NAV_CELL)
const NAV_H := 30
var _nav := {}       # floor -> PackedByteArray (1 = blocked)
var _nav_c := {}     # pid -> {"t": clock, "d": Vector3, "k", "goal"}


func _nav_grid(k: int) -> PackedByteArray:
	if _nav.has(k):
		return _nav[k]
	var g := PackedByteArray()
	g.resize(NAV_W * NAV_H)
	var B := _B(k)
	for f in fixtures:
		if int(f.k) != k:
			continue
		var fp: Vector3 = f.p
		var fs: Vector3 = f.s
		var y0 := fp.y - fs.y - B
		if y0 > 1.6 or fp.y - B <= PlayerScript.STEP_MAX:
			continue   # you walk under it, or step onto it
		var r := Rect2(fp.x - fs.x * 0.5, fp.z - fs.z * 0.5, fs.x, fs.z).grow(0.35)
		for cx in NAV_W:
			for cz in NAV_H:
				if r.has_point(Vector2(-HX + (cx + 0.5) * NAV_CELL, -HZ + (cz + 0.5) * NAV_CELL)):
					g[cz * NAV_W + cx] = 1
	# and round the ropes / ladders that hang down to the floor (walking into one, you climb it: 2026-12-08, the
	# generated fast ways' rope columns stand in the open)
	for c in climbs:
		if int(c.k) != k:
			continue
		var cb: AABB = c.box
		if cb.position.y - B > 1.0:
			continue
		var cr := Rect2(cb.position.x, cb.position.z, cb.size.x, cb.size.z).grow(0.35)
		for cx in NAV_W:
			for cz in NAV_H:
				if cr.has_point(Vector2(-HX + (cx + 0.5) * NAV_CELL, -HZ + (cz + 0.5) * NAV_CELL)):
					g[cz * NAV_W + cx] = 1
	_nav[k] = g
	return g


## Which way to walk on floor k from pos toward target (fallback: the straight line `straight`).
func _nav_dir(pid: int, k: int, pos: Vector3, target: Vector3, straight: Vector3) -> Vector3:
	var c: Dictionary = _nav_c.get(pid, {})
	if not c.is_empty() and int(c.k) == k and (c.goal as Vector3).distance_to(target) < 0.1 and _clock - float(c.t) < 0.3:
		return c.d
	var g := _nav_grid(k)
	var sx := clampi(int((pos.x + HX) / NAV_CELL), 0, NAV_W - 1)
	var sz := clampi(int((pos.z + HZ) / NAV_CELL), 0, NAV_H - 1)
	var prev := PackedInt32Array()
	prev.resize(NAV_W * NAV_H)
	prev.fill(-2)
	var s0 := sz * NAV_W + sx
	# (2026-12-09: a distance field from the goal, then the bot heads for the cell in straight sight that is
	# cheapest (its steps to the goal + the straight walk to it). It used to take the 4th cell of one breadth-first
	# path: equal-length paths round a piece of furniture flipped sides as the bot moved, and it shuttled under
	# the piece for seconds (tower 976676 F1: the fast way 10.9 s against 3.6 s).)
	var tg := Vector2(target.x, target.z)
	var q := PackedInt32Array()
	for u in NAV_W * NAV_H:
		if g[u] == 0 and Vector2(-HX + (u % NAV_W + 0.5) * NAV_CELL, -HZ + (u / NAV_W + 0.5) * NAV_CELL).distance_to(tg) < 1.3:
			prev[u] = 0
			q.append(u)
	var head := 0
	while head < q.size():
		var u: int = q[head]
		head += 1
		var ux := u % NAV_W
		var uz := u / NAV_W
		for d in [[1, 0], [-1, 0], [0, 1], [0, -1]]:
			var vx: int = ux + int(d[0])
			var vz: int = uz + int(d[1])
			if vx < 0 or vz < 0 or vx >= NAV_W or vz >= NAV_H:
				continue
			var v := vz * NAV_W + vx
			if prev[v] != -2 or g[v] == 1:
				continue
			prev[v] = prev[u] + 1   # (prev holds the steps to the goal: -2 = unreached)
			q.append(v)
	var dir := straight
	if prev[s0] != 0:
		var p2 := Vector2(pos.x, pos.z)
		var best := -1
		var best_c := INF if prev[s0] < 0 else prev[s0] * NAV_CELL
		for dz in range(-6, 7):
			for dx in range(-6, 7):
				var vx := sx + dx
				var vz := sz + dz
				if vx < 0 or vz < 0 or vx >= NAV_W or vz >= NAV_H:
					continue
				var v := vz * NAV_W + vx
				if prev[v] < 0 or v == s0:
					continue
				var cv := Vector2(-HX + (vx + 0.5) * NAV_CELL, -HZ + (vz + 0.5) * NAV_CELL)
				var cst := prev[v] * NAV_CELL + cv.distance_to(p2)
				if cst < best_c - 0.01 and _nav_sight(g, p2, cv, s0):
					best_c = cst
					best = v
		if best >= 0:
			var d3 := Vector3(-HX + (best % NAV_W + 0.5) * NAV_CELL - pos.x, 0, -HZ + (best / NAV_W + 0.5) * NAV_CELL - pos.z)
			if d3.length() > 0.05:
				dir = d3.normalized()
	_nav_c[pid] = {"t": _clock, "d": dir, "k": k, "goal": target}
	return dir


## A straight walk from a to b crosses no blocked nav cell (the start cell aside: a bot brushing furniture).
static func _nav_sight(g: PackedByteArray, a: Vector2, b: Vector2, s0: int) -> bool:
	var n := int(ceil(a.distance_to(b) / (NAV_CELL * 0.5)))
	for i in range(1, n + 1):
		var p := a.lerp(b, float(i) / n)
		var c := clampi(int((p.y + HZ) / NAV_CELL), 0, NAV_H - 1) * NAV_W + clampi(int((p.x + HX) / NAV_CELL), 0, NAV_W - 1)
		if c != s0 and g[c] == 1:
			return false
	return true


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
			pause = PAUSES[f_next]
			f_next += 1
		if roof_t < 0.0 and y >= NF * FH + OPEN_H:
			roof_t = t
		if tank_t < 0.0 and y >= TANK_TOP:
			tank_t = t
	var windows: Array = []
	for i in opens.size():
		var next_t: float = opens[i + 1] if i + 1 < opens.size() else roof_t
		windows.append(snappedf(next_t - float(opens[i]), 0.1))
	lab_m = {"opens": opens, "windows": windows, "pauses": PAUSES, "roof_s": snappedf(roof_t, 0.1), "tank_s": snappedf(tank_t, 0.1),
		"round_time": round_time if round_time < 900 else ROUND_SECS}
	var fails: Array = []
	if roof_t < 150.0 or roof_t > 260.0:
		fails.append("the lava reaches the roof at %.0f s (want 150-260)" % roof_t)
	if tank_t > ROUND_SECS - 10.0:
		fails.append("the clock runs out before the lava tops the water tower")
	for i in PAUSES.size():
		if float(PAUSES[i]) < 4.0 or float(PAUSES[i]) > 6.0:
			fails.append("floor %d's pause is %.1f s (want 4-6)" % [i + 1, float(PAUSES[i])])
	for i in windows.size():
		if float(windows[i]) < 20.0 or float(windows[i]) > 32.0:
			fails.append("floor %d's window is %.1f s (want 20-32)" % [i + 1, float(windows[i])])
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
	if Net.lab == "lava_procgen":
		_sweep()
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
			var at: Vector3 = (w0.p as Vector3) + Vector3.UP * 0.95
			var way := str(w0.get("way", ""))
			if way != "" and k < NF:
				# a generated way: from where people come onto the floor (beside a hatch of the floor below, or the
				# garage's spawn rows), the way the lava is timed (procgen.gd timings)
				var ar: Array = Procgen.arrivals(k, holes[k - 1] if k > 0 else [])
				var a: Vector2 = ar[r % ar.size()]
				if k == 0:
					a += Vector2((r - 1) * 1.2, 0.0)
				at = Vector3(a.x, _B(k) + 0.95, a.y)
			respawn(b, at)
			_bot_plan[pid] = {"k": k, "r": r, "i": 0, "t": 0.0, "wait": 0.6, "tries": 0}
			_lr[pid] = {"k": k, "r": r, "done": -1.0, "way": way, "from": Vector2(at.x, at.z)}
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
		if OS.get_environment("LAVA_TRACE") == "F%dr%d" % [k + 1, int(e.r)] and not e.has("_shown"):
			e["_shown"] = true
			for w in routes[k][int(e.r)]:
				print("  wp %s p%s %s" % [str(w.a), str((w.p as Vector3) - Vector3(0, _B(k), 0)), str(w.get("jd", "")) + " " + str(w.get("e", "")) + " " + str(w.get("lunge", ""))])
			if OS.has_environment("LAVA_TRACE_NEAR"):
				var nr: PackedStringArray = OS.get_environment("LAVA_TRACE_NEAR").split(",")
				var np := Vector2(float(nr[0]), float(nr[1]))
				for fx in fixtures:
					if int(fx.k) == k and Vector2(fx.p.x, fx.p.z).distance_to(np) < 3.0:
						print("  fixture top %.2f at %s size %s" % [float(fx.p.y) - _B(k), str(fx.p), str(fx.s)])
		if OS.get_environment("LAVA_TRACE") == "F%dr%d" % [k + 1, int(e.r)] and fmod(_clock, float(OS.get_environment("LAVA_TRACE_DT")) if OS.has_environment("LAVA_TRACE_DT") else 0.2) < _dt:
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
	if left == 0 or _clock > 45.0:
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
		lab_m = {"routes": _lr.size(), "made_it": _lr.size() - fails.size(), "times": times, "tower": tower_seed}
		# the slowest route on each floor (lab tools/fil_sweep.sh compares towers)
		var worst: Array = []
		for k in NF + 1:
			var w := 0.0
			for pid in _lr:
				var e: Dictionary = _lr[pid]
				if int(e.k) == k:
					w = maxf(w, float(e.done) if float(e.done) >= 0.0 else 99.0)
			worst.append(snappedf(w, 0.1))
		lab_m["worst_s"] = worst
		if not fails.is_empty():
			lab_m["FAIL"] = "a bot couldn't climb: " + ", ".join(PackedStringArray(fails))
		var tf := _lab_way_times()
		if tf != "":
			lab_m["FAIL"] = (str(lab_m.FAIL) + "; " if lab_m.has("FAIL") else "") + tf
		if Net.lab == "lava_procgen":
			lab_m.merge(_sweep_m, true)
			var sf: Array = []
			if lab_m.has("FAIL"):
				sf.append(str(lab_m.FAIL))
			if _sweep_m.has("SWEEP_FAIL"):
				sf.append(str(_sweep_m.SWEEP_FAIL))
			lab_m.erase("SWEEP_FAIL")
			if not sf.is_empty():
				lab_m["FAIL"] = "; ".join(PackedStringArray(sf))
		lab_report()


## lava_routes / lava_procgen on a generated tower: the bots on its ways, timed from where people come onto each
## floor, against the lava (deadline(): when it reaches the top of the way) and the estimate it was set from
## (procgen.gd timings). The safe ways are climbed by the normal bot (it sprints only the long jumps), the fast
## ways by a bot that sprints all the way. Per floor: the quicker safe way beats the lava (it has ~15% to spare
## when you know it); the quicker fast way has at least FAST_SPARE to spare. "" or why not.
const FAST_SPARE := 0.25


func _lab_way_times() -> String:
	if tower_seed == 0 or layout.is_empty():
		return ""
	var per := {}   # floor -> {"safe": [t, est, deadline, way], "fast": [...]}
	var rows: Array = []
	for pid in _lr:
		var e: Dictionary = _lr[pid]
		var k := int(e.k)
		var way := str(e.get("way", ""))
		if way == "" or k >= NF or float(e.done) < 0.0:
			continue
		var f: Dictionary = layout.floors[k]
		if bool(f.fallback):
			continue
		var inp := Procgen.reach_input(f.recs, f.holes)
		var g := Reach.build(inp.s, inp.c, inp.g, Reach.route())
		var fa: Vector2 = e.from
		var fast := way == "fast"
		var est := Reach.fastest(g, 0, Vector3(fa.x, 0.0, fa.y), fast, 2 if fast else 0, 99 if fast else int(Procgen.HARD_MIN[k]), [] if fast else ["lunge"], int(e.r))
		var h := Procgen._top_level(g, est.get("nodes", [0]))
		var t := float(e.done) - 0.6   # (the bots wait 0.6 s before they set off)
		var dl := deadline(k, h)
		var key := "fast" if fast else ("hand" if way == "hand" else "safe")
		rows.append("F%d r%d %s %.1fs est %.1fs lava %.1fs" % [k + 1, int(e.r), way, t, float(est.get("t", -1.0)), dl])
		if key == "hand":
			continue
		var pf: Dictionary = per.get(k, {})
		if not pf.has(key) or t < float(pf[key][0]):
			pf[key] = [t, float(est.get("t", -1.0)), dl, way]
		per[k] = pf
	lab_m["ways"] = rows
	var spare: Array = []
	var fails: Array = []
	for k in NF:
		var pf: Dictionary = per.get(k, {})
		if not pf.has("safe") or not pf.has("fast"):
			spare.append("-")
			continue
		var ss := 1.0 - float(pf.safe[0]) / float(pf.safe[2])
		var fs := 1.0 - float(pf.fast[0]) / float(pf.fast[2])
		spare.append("%d%%/%d%%" % [int(round(ss * 100.0)), int(round(fs * 100.0))])
		if ss < 0.0:
			fails.append("F%d: the lava catches the safe way (%.1f s, lava %.1f s)" % [k + 1, float(pf.safe[0]), float(pf.safe[2])])
		if fs < FAST_SPARE:
			fails.append("F%d: the fast way has %d%% to spare (want %d%%+)" % [k + 1, int(round(fs * 100.0)), int(FAST_SPARE * 100.0)])
	lab_m["spare_safe_fast"] = spare
	lab_m["surge"] = surge_k.map(func(x): return snappedf(float(x), 0.01))
	return "; ".join(PackedStringArray(fails))


## lava_decoys: every floor has at least three climbables that lead nowhere, and each really is a dead end:
## from the top of it no exit and no higher perch or climb of a real route is in reach (pure geometry, with
## generous reach: a running jump clears 5.5 m on the flat, 1.8 m less per metre up, nothing over 2.8 m up;
## a hatch rim within 3.3 m over you and 1.2 m to the side counts as reachable).
func _lab_decoys() -> void:
	var fails: Array = []
	var per: Array = []
	var ways: Array = []
	var opened: Array = []   # per generated floor: decoys a great jumper leaves for a hatch with a long jump or a lunge
	for k in NF:
		var ds: Array = decoys[k]
		per.append(ds.size())
		ways.append(routes[k].size())
		if ds.size() < 3:
			fails.append("floor %d has only %d decoys" % [k + 1, ds.size()])
		if routes[k].size() < 2:
			fails.append("floor %d has only %d ways up" % [k + 1, routes[k].size()])
		if tower_seed != 0 and not (not layout.is_empty() and bool(layout.floors[k].get("fallback", false))):   # (a fallback floor is a classic room)
			# a generated tower: the generator's own rules (procgen.gd check, Reach.best()) on what was built
			var dec: Array = []
			for d in ds:
				dec.append({"p": (d.p as Vector3) - Vector3(0, _B(k), 0), "what": d.what, "soft": d.get("soft", false)})
			var rep := Procgen.check(k, _reach_input_built(k), holes[k], [], dec, _ways_of(k), Procgen.arrivals(k, holes[k - 1] if k > 0 else []))
			if rep.has("why"):
				fails.append("F%d %s" % [k + 1, rep.why])
			else:
				opened.append(int(rep.get("decoys_open", 0)))
			continue
		for d in ds:
			var why := _decoy_leak(k, d.p)
			if why != "":
				fails.append("F%d %s: %s" % [k + 1, d.what, why])
		# and the generator's rule (2026-12-08): from its top no hatch for a great jumper (Reach.best(), measured)
		# without going back down or a hard move (a long jump, a lunge)
		var inp := _reach_input_built(k)
		var S2: Array = (inp.s as Array).duplicate()
		var nS: int = S2.size()
		for d in ds:
			var P: Vector3 = (d.p as Vector3) - Vector3(0, _B(k), 0)
			S2.append({"r": Rect2(P.x - 0.3, P.z - 0.3, 0.6, 0.6), "y": P.y, "y0": P.y})
		var gb := Reach.build(S2, inp.c, inp.g, Reach.best())
		var base := S2.size() + (inp.c as Array).size()
		var op := 0
		for j in ds.size():
			var Py: float = float(ds[j].p.y) - _B(k)
			var rs := Reach.search(gb, [nS + j], Py - Procgen.DROP_BACK, Reach.HARD)
			var ro := Reach.search(gb, [nS + j], Py - Procgen.DROP_BACK)
			for i in (inp.g as Array).size():
				if int(rs.dist[base + i]) >= 0:
					fails.append("F%d %s: a great jumper leaves it for hatch %d without a long jump or a lunge" % [k + 1, ds[j].what, i])
					break
			for i in (inp.g as Array).size():
				if int(ro.dist[base + i]) >= 0:
					op += 1
					break
		opened.append(op)
	lab_m = {"decoys": per, "routes": ways, "tower": tower_seed}
	if not opened.is_empty():
		lab_m["decoys_left_by_a_hard_move"] = opened
	if not fails.is_empty():
		lab_m["FAIL"] = "; ".join(PackedStringArray(fails))
	lab_report()


## The kind of way up to each hatch of generated floor k (procgen.gd WAYS), [] on the classic tower.
func _ways_of(k: int) -> Array:
	if layout.is_empty() or k >= (layout.floors as Array).size():
		return []
	return layout.floors[k].get("ways", [])


static func _reach(gap: float, dy: float) -> bool:
	if dy > 2.8:
		return false
	return gap <= 5.5 - 1.8 * maxf(dy, 0.0)


static func _rect_dist(p: Vector3, r: Rect2) -> float:
	var dx := maxf(maxf(r.position.x - p.x, 0.0), p.x - r.end.x)
	var dz := maxf(maxf(r.position.y - p.z, 0.0), p.z - r.end.y)
	return Vector2(dx, dz).length()


## Why the top of a decoy at P (world) isn't a dead end, or "".
func _decoy_leak(k: int, P: Vector3) -> String:
	var B := _B(k)
	for i in holes[k].size():
		var h: Array = holes[k][i]
		var hr := Rect2(float(h[0]) - float(h[2]) * 0.5, float(h[1]) - float(h[3]) * 0.5, h[2], h[3])
		if B + FH - P.y <= 3.3 and _rect_dist(P, hr) <= 1.2:
			return "hatch %d in reach" % i
	for r in routes[k].size():
		for w in routes[k][r]:
			var a := str(w.a)
			if a == "go" or a == "jump":
				var wp: Vector3 = w.p
				var dy := wp.y - P.y
				if dy < -0.5:
					continue
				var rr := Rect2(wp.x - 0.3, wp.z - 0.3, 0.6, 0.6)
				for f in fixtures:
					var fp: Vector3 = f.p
					var fs: Vector3 = f.s
					if int(f.k) == k and absf(fp.y - wp.y) < 0.05 and absf(fp.x - wp.x) <= fs.x * 0.5 + 0.01 and absf(fp.z - wp.z) <= fs.z * 0.5 + 0.01:
						rr = Rect2(fp.x - fs.x * 0.5, fp.z - fs.z * 0.5, fs.x, fs.z)
						break
				if _reach(_rect_dist(P, rr) - 0.35, dy):
					return "route %d's perch at %.1f m in reach" % [r, wp.y - B]
			elif a == "climb":
				var box = null
				var bd := 1.0
				var mid := Vector3(w.p.x, (float(w.b) + minf(float(w.t), B + CLEAR)) * 0.5, w.p.z)
				for c in climbs:
					var cb: AABB = c.box
					var d := _rect_dist(mid, Rect2(cb.position.x, cb.position.z, cb.size.x, cb.size.z))
					if d < bd and mid.y >= cb.position.y - 0.5 and mid.y <= cb.end.y + 0.5:
						bd = d
						box = cb
				if box == null:
					return "route %d's climb has no climb volume" % r
				var cb2: AABB = box
				if P.y >= cb2.end.y - 0.3 or cb2.position.y - P.y > 3.0:
					continue
				var gap := _rect_dist(P, Rect2(cb2.position.x, cb2.position.z, cb2.size.x, cb2.size.z)) - 0.35
				if _reach(gap, cb2.position.y - P.y - 1.2):
					return "route %d's climb in reach" % r
	return ""


## lava_cam: the orbit camera (camera_rig.gd + this mode's cam_bounds) never ends up outside the room the
## player is in: in the corners, on every perch of every route, half-way up every climb (against the wall),
## under every hatch, looking down, level and up, all round.
var _cm := {}
const CAM_YAWS := [0.0, 90.0, 180.0, 270.0, 45.0]
const CAM_PITCHES := [-70.0, -25.0, 10.0, 40.0]


func _lab_cam_points() -> Array:
	var out: Array = []
	for k in NF:
		var B := _B(k)
		for sx in [-1.0, 1.0]:
			for sz in [-1.0, 1.0]:
				out.append([k, Vector3(sx * (HX - 0.5), B, sz * (HZ - 0.5)), "corner"])
		for i in holes[k].size():
			var h: Array = holes[k][i]
			out.append([k, Vector3(h[0], B, h[1]), "under hatch %d" % i])
		for r in routes[k].size():
			for w in routes[k][r]:
				var wp: Vector3 = w.p
				if str(w.a) in ["go", "jump"]:
					out.append([k, wp, "perch r%d" % r])
				elif str(w.a) == "climb":
					var y := clampf((float(w.b) + float(w.t)) * 0.5, B + 1.0, B + CLEAR - 1.9)
					out.append([k, Vector3(wp.x, y, wp.z) + (w.n as Vector3) * 0.35, "climbing r%d" % r])
	return out


func _lab_cam_tick() -> void:
	var host = game.players_by_peer.get(1)
	if host == null or _cm.get("done", false):
		return
	if game.rig == null:
		lab_m = {"FAIL": "no camera (dedicated?)"}
		_cm["done"] = true
		lab_report()
		return
	if _cm.is_empty():
		_cm = {"pts": _lab_cam_points(), "i": 0, "a": -1, "f": 0, "n": 0, "bad": [], "worst": 0.0, "short": 0}
	_lab_safe[1] = true
	lava_y = -20.0
	var pts: Array = _cm.pts
	var i := int(_cm.i)
	if i >= pts.size():
		lab_m = {"positions": pts.size(), "views": int(_cm.n), "outside": (_cm.bad as Array).size(), "worst_m": snappedf(float(_cm.worst), 0.01),
			"arm_cut": int(_cm.short)}
		if not (_cm.bad as Array).is_empty():
			lab_m["FAIL"] = "camera outside the room: " + ", ".join(PackedStringArray((_cm.bad as Array).slice(0, 6)))
		_cm["done"] = true
		lab_report()
		return
	var pt: Array = pts[i]
	var k: int = pt[0]
	var feet: Vector3 = pt[1]
	host.global_position = feet + Vector3.UP * 0.85
	host.linear_velocity = Vector3.ZERO
	host.gravity_scale = 0.0
	var f := int(_cm.f)
	var a := int(_cm.a)
	var na := CAM_YAWS.size() * CAM_PITCHES.size()
	if a < 0:
		game.rig.global_position = host.global_position + Vector3.UP * 0.9
		if f >= 6:
			_cm.a = 0
			_cm.f = 0
		else:
			_cm.f = f + 1
		return
	if f == 0:
		game.rig.yaw = deg_to_rad(CAM_YAWS[a % CAM_YAWS.size()])
		game.rig.pitch = CAM_PITCHES[a / CAM_YAWS.size()]
	if f >= 4:
		var cp: Vector3 = game.rig.cam.global_position
		var B := _B(k)
		var out := maxf(maxf(absf(cp.x) - HX, absf(cp.z) - HZ), maxf(B - cp.y, cp.y - (B + CLEAR)))
		_cm.n = int(_cm.n) + 1
		if game.rig.arm.spring_length < game.rig.dist * 0.95:
			_cm.short = int(_cm.short) + 1
		if out > 0.0:
			_cm.worst = maxf(float(_cm.worst), out)
			(_cm.bad as Array).append("F%d %s yaw %d pitch %d (%.2f m out)" % [k + 1, pt[2], int(CAM_YAWS[a % CAM_YAWS.size()]), int(CAM_PITCHES[a / CAM_YAWS.size()]), out])
		a += 1
		_cm.f = 0
		if a >= na:
			_cm.a = -1
			_cm.i = i + 1
			host.gravity_scale = 1.0
		else:
			_cm.a = a
		return
	_cm.f = f + 1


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
	if Net.lab == "lava_climbshot":
		Build.box(self, Vector3(3, 6.0, 1), RIG + Vector3(50, 3.0, -3), WHITE)       # climbing-holds wall
		_holds(0, RIG + Vector3(50, 0, -2.5), Vector3(0, 0, 1), 2.2, 0.1, Color(0.55, 0.7, 0.85), 6.3)
		Build.box(self, Vector3(3, 0.3, 0.3), RIG + Vector3(50, 8.8, 8), WOOD)          # a beam with a rope (nothing round it)
		_rope(0, RIG.x + 50, 8.0, 0.1, 6.5)
		Build.box(self, Vector3(3, 2.6, 1), RIG + Vector3(50, 1.3, 16), WHITE)         # a 2.6 m ledge on its own


## Screenshots of the climbing / mantle poses (climb_pose.gd; not a gated lab): the host climbs the holds wall,
## the rope and pulls up onto the 2.6 m ledge while a side camera follows and frames are saved to
## $CLIMB_SHOTS (a directory) at the times below. Run windowed: see docs/designs/floor_is_lava.md.
var _cs_i := -1
var _cs_t := 0.0
func _lab_climbshot_tick(dt: float) -> void:
	var host = game.players_by_peer.get(1)
	if host == null:
		return
	_lab_safe[1] = true
	lava_y = -20.0
	var up := Vector2(0, -1)
	# [name, start, seconds, input(t), shot times, camera offset from the body (side view)]
	var seqs := [
		["wall", RIG + Vector3(50, 0.95, -1.4), 2.6, func(t): return [up if t > 0.2 and t < 2.0 else Vector2.ZERO, 0], [1.0, 1.06, 1.12, 1.18, 1.24, 1.3, 2.5], Vector3(2.9, 0.8, 2.4)],
		["rope", RIG + Vector3(50, 0.95, 9.0), 2.4, func(t): return [up if t > 0.2 and t < 1.5 else Vector2.ZERO, 1 if t > 0.3 and t < 0.9 else 0], [1.0, 1.06, 1.12, 1.18, 1.24, 1.3, 2.3], Vector3(3.2, 0.5, -1.0)],
		["wall_back", RIG + Vector3(50, 0.95, -1.4), 1.6, func(t): return [up if t > 0.2 else Vector2.ZERO, 0], [1.0, 1.06, 1.12, 1.18, 1.24, 1.3], Vector3(0.8, 0.7, 2.7)],
		["rope_front", RIG + Vector3(50, 0.95, 9.0), 1.5, func(t): return [up if t > 0.2 else Vector2.ZERO, 1 if t > 0.3 and t < 0.9 else 0], [1.0, 1.06, 1.12, 1.18, 1.24, 1.3], Vector3(1.4, 0.4, -2.8)],
		["mantle", RIG + Vector3(50, 0.95, 17.9), 1.6, func(t): return [up if t > 0.2 else Vector2.ZERO, 1 if t > 0.3 and t < 0.9 else 0], [0.4, 0.5, 0.6, 0.7, 0.8, 0.9, 1.1], Vector3(3.8, 0.2, 0.3)],
	]
	if OS.has_environment("CLIMB_ONLY"):   # (one sequence: CLIMB_ONLY=mantle)
		seqs = seqs.filter(func(q): return str(q[0]) in OS.get_environment("CLIMB_ONLY").split(","))
	if _cs_i < 0 or _cs_t > float(seqs[_cs_i][2]):
		_cs_i += 1
		_cs_t = 0.0
		if _cs_i >= seqs.size():
			game.get_tree().quit()
			return
		host._parkour_off()
		respawn(host, seqs[_cs_i][1])
		host.global_basis = Basis()
		return
	var S: Array = seqs[_cs_i]
	var t0 := _cs_t
	_cs_t += dt
	var io: Array = (S[3] as Callable).call(_cs_t)
	game.inputs[1] = {"m": io[0], "b": io[1]}
	var at: Vector3 = host.global_position
	var o: Vector3 = S[5]
	game._shot_cam = [at.x + o.x, at.y + o.y, at.z + o.z, at.x, at.y + 0.3, at.z]
	var dir := OS.get_environment("CLIMB_SHOTS")
	for k in (S[4] as Array).size():
		var ts: float = S[4][k]
		if dir != "" and not Net.dedicated and t0 < ts and _cs_t >= ts:
			var img: Image = game.get_viewport().get_texture().get_image()
			img.save_png("%s/%s_%d.png" % [dir, S[0], k + 1])
			print("climbshot %s_%d t=%.2f y=%.2f climbing=%s mantle=%s" % [S[0], k + 1, ts, at.y, host.climbing != null, not host._mantle.is_empty()])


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
	# (a jump that STARTED above the lower ground: with the faster fall (2026-12-05: every mode) a late press can
	# land and be buffered into a jump off the ground below, which isn't a coyote jump)
	if str(T[0]).begins_with("coyote") and _mv.has("left_t") and int(host.pk_stats.jumps) > int(_mv.jumps0) and not _mv.has("jump_y"):
		_mv["jump_y"] = pos.y
		if pos.y > 1.4:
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
	# (2026-12-05: the platformer air control is every mode's now, parkour or not; it was 3.5 m/s here before)
	if float(R.air_off.vx) < 4.5 or float(R.air_pk.vx) < 4.5:
		f.append("weak air control (%.2f / %.2f m/s)" % [float(R.air_off.vx), float(R.air_pk.vx)])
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


# ------------------------------------------------------------------ lava_pk_feel / lava_pk_net: climbing feel (pk_lab.gd)
var _enl = null
func _en_lab():
	if _enl == null:
		_enl = EnLab.new(self)
	return _enl


const PkLab = preload("res://games/floor_is_lava/pk_lab.gd")
var _pk = null
func _pk_lab():
	if _pk == null:
		_pk = PkLab.new(self)
	return _pk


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
	if done or (float(_jn.t) > 200.0 and Time.get_ticks_msec() > 200000):   # (a fresh headless client can take a minute to load the tower)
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

# ------------------------------------------------------------------ sounds (lava_sfx, lava_sfx_net)

## The real schedule from the end of the grace, sped up: the lava starts (surge), the garage hatches open
## (hatch x3), a 1 s pause, it surges again, rises onto the garage floor: bot B, dropped from 2.5 m (a landing)
## and standing in it, gets hot feet (sizzle), then is put back in and toasted (a bigger sizzle). Bot A climbs
## route 0 meanwhile (climb taps, a mantle). Then the host is put on the roof (the fanfare). The host (on the
## garage floor, never burnt) reads the ambience level before the lava comes and with it at its feet.
## lava_sfx_net: the same while a real --join client listens; its tally must have all of it.
var _ls := {"t": 0.0, "ph": 0}


func _lab_sfx_tick(dt: float) -> void:
	_ls.t = float(_ls.t) + dt
	var t: float = _ls.t
	var ph: int = _ls.ph
	var host = game.players_by_peer.get(1)
	var a = game.players_by_peer.get(my_bots[0]) if my_bots.size() > 0 else null
	var b = game.players_by_peer.get(my_bots[1]) if my_bots.size() > 1 else null
	if host == null or a == null or b == null:
		return
	var net := Net.lab == "lava_sfx_net"
	_lab_safe[1] = true
	_lab_safe[a.peer_id] = true
	game.inputs[b.peer_id] = {"m": Vector2.ZERO, "b": 0}
	if net and int(_ls.get("kid", 0)) == 0 and t > 0.5:
		var args := PackedStringArray(["--headless", "--fixed-fps", "60"])
		if OS.has_feature("editor"):
			args.append_array(["--path", ProjectSettings.globalize_path("res://")])
		args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=Ears", "--lab=lava_sfx_client"])
		_ls["kid"] = OS.create_process(OS.get_executable_path(), args)
	if t > (200.0 if net else 90.0):
		_lab_sfx_done(["timeout in phase %d%s" % [ph, " (the client never reported)" if net and lab_heard.is_empty() else ""]])
		return
	match ph:
		0:   # (net: wait for the client's reports first)
			if t < 0.5:
				return
			if net:
				if lab_heard.is_empty():
					return
				if not _ls.has("heard_t"):
					_ls["heard_t"] = t
				if t - float(_ls.heard_t) < 3.0:
					return
			respawn(host, Vector3(-6, 0.95, 4))
			var w0: Dictionary = routes[0][0][0]
			respawn(a, (w0.p as Vector3) + Vector3.UP * 0.95)
			_bot_plan[a.peer_id] = {"k": 0, "r": 0, "i": 0, "t": 0.0, "wait": 0.6, "tries": 0}
			respawn(b, Vector3(4, 3.4, 3))
			lava_y = LAVA0
			for f in NF:
				lk[f] = 0
			_apply_lids()
			_clock = GRACE - 0.4
			_rising = false
			_ls["base"] = lab_heard.duplicate()
			Audio.tally.clear()
			_ls.ph = 1
			_ls.t = 0.0
		1:
			if t > 0.3 and not _ls.has("amb_far"):
				_ls["amb_far"] = amb_db
			_lava_tick(dt)
			if lk[0] == 1 and not _ls.has("open_t"):
				_ls["open_t"] = t
				_pause = 1.0
			if _ls.has("open_t"):
				lava_y = minf(lava_y, 0.8)
			if lava_y > 0.6 and not _ls.has("amb_near"):
				_ls["amb_near"] = amb_db
			_touch_tick(dt)
			if fire.has(b.peer_id) and not _ls.has("hot_t"):
				_ls["hot_t"] = t
			if _ls.has("hot_t") and not toast.has(b.peer_id) and t - float(_ls.hot_t) > IMMUNE + 0.3:
				respawn(b, Vector3(4, lava_y + 0.6, 3))   # back in: toasted this time
			var moved: bool = int(Audio.tally.get("fil_climb", 0)) >= 1 and int(Audio.tally.get("fil_mantle", 0)) >= 1
			if (toast.has(b.peer_id) and moved and _ls.has("amb_near")) or t > 40.0:
				_ls["toast"] = toast.has(b.peer_id)
				respawn(host, Vector3(8, _B(NF) + 1.0, -4))
				_ls.ph = 2
				_ls.t = 0.0
		2:   # on the roof
			_floor_tick()
			if t > 1.5:
				_ls.ph = 3
				_ls.t = 0.0
		3:   # (net: the client's last reports)
			if t < (2.5 if net else 0.0):
				return
			var want := {"fil_surge": 2, "fil_hatch": 3, "fil_sizzle": 2, "fil_land": 1, "fil_mantle": 1, "fil_climb": 1, "fil_roof": 1}
			var f: Array = []
			var got := {}
			for ev in want:
				got[ev] = int(Audio.tally.get(ev, 0))
				if int(got[ev]) < int(want[ev]):
					f.append("%s: %d (want %d+)" % [ev, int(got[ev]), int(want[ev])])
			lab_m["host_heard"] = got
			if int(got.fil_hatch) != 3:
				f.append("fil_hatch should play once per lid (3), got %d" % int(got.fil_hatch))
			if not bool(_ls.get("toast", false)):
				f.append("bot B never got toasted")
			lab_m["amb_far"] = snappedf(float(_ls.get("amb_far", 0.0)), 0.1)
			lab_m["amb_near"] = snappedf(float(_ls.get("amb_near", -99.0)), 0.1)
			if not (float(lab_m.amb_near) > float(lab_m.amb_far) + 3.0):
				f.append("the ambience isn't louder with the lava at your feet")
			var curve: Array = []
			for d in [0.0, 1.0, 3.0, 9.0, 18.0, 30.0]:
				curve.append(snappedf(lava_amb_db(d), 0.1))
			lab_m["amb_curve"] = curve
			for i in range(1, curve.size()):
				if float(curve[i]) > float(curve[i - 1]):
					f.append("the ambience gets louder further away")
			if float(curve[-1]) > -79.0:
				f.append("the ambience is still on two floors up")
			if net:
				var base: Dictionary = _ls.get("base", {})
				var cl := {}
				for ev in want:
					cl[ev] = int(lab_heard.get(ev, 0)) - int(base.get(ev, 0))
					if int(cl[ev]) < int(want[ev]):
						f.append("client %s: %d (want %d+)" % [ev, int(cl[ev]), int(want[ev])])
				lab_m["client_heard"] = cl
				var cp = null
				for pid in game.players_by_peer:
					if int(pid) != 1 and Net.is_peer(int(pid)):
						cp = pid
				lab_m["client_is_peer"] = cp != null
				if cp == null:
					f.append("no real --join client")
			_lab_sfx_done(f)


func _lab_sfx_done(f: Array) -> void:
	if int(_ls.get("kid", 0)) > 0:
		OS.kill(int(_ls.kid))
		_ls.kid = -1
	if not f.is_empty():
		lab_m["FAIL"] = "; ".join(PackedStringArray(f))
	lab_report()


# ------------------------------------------------------------------ the end of a match (labs)

# ------------------------------------------------------------------ procedural towers (lava_procgen, lava_seed_net)

## lava_procgen, part 1 (then part 2 is lava_routes on the tower this run built: a bot climbs every route):
## the generator and the validator on FIL_SWEEP_N seeds (default 200), nothing built: how often a floor passes
## at the first try, the mean attempts, rerolls by reason, classic fallbacks, the fewest moves to a hatch per
## floor, how many different hatch layouts and route pieces came out, determinism (each seed generated twice,
## by two generators, gives the same hash), and the validator run on the colliders this run really built
## (--fil-seed=0: the classic tower through the same rules).
var _sweep_m := {}


func _sweep() -> void:
	var env := OS.get_environment("FIL_SWEEP_N")
	var n := int(env) if env.is_valid_int() else 40   # (200 until 2026-12-05: a floor is ~4x the work now; 100 until the shrunk-player rooms, 2026-12-09: ~2x again, and lab.sh gives a lab 240 s)
	var gen := Procgen.new(HOLES)
	var gen2 := Procgen.new(HOLES)
	var t0 := Time.get_ticks_msec()
	var first: Array = []
	var atts: Array = []
	var fb: Array = []
	var mv_min: Array = []
	var mv_sum: Array = []
	var ts_sum: Array = []   # the safe and the fast way's estimated times (procgen.gd timings), and the fewest
	var tf_sum: Array = []   # designed hard moves on any way up (HARD_MIN)
	var hmin: Array = []
	var shapes: Array = []
	for k in NF:
		first.append(0)
		atts.append(0)
		fb.append(0)
		mv_min.append(0)
		mv_sum.append(0)
		ts_sum.append(0.0)
		tf_sum.append(0.0)
		hmin.append(99)
		shapes.append({})
	var why := {}
	var pieces := {}
	var orders := {}
	var bad_order := 0
	var nondet: Array = []
	var f32_bad: Array = []   # floors that pass in doubles but fail as built (float32 colliders at their height)
	var slow_ms := 0
	for i in n:
		var s := (int(OS.get_environment("FIL_SWEEP_FROM")) + i) if OS.get_environment("FIL_SWEEP_FROM").is_valid_int() else 1000 + i * 7919   # (FIL_SWEEP_FROM=N: N, N+1 ...)
		var t1 := Time.get_ticks_msec()
		var L := gen.generate(s)
		slow_ms = maxi(slow_ms, Time.get_ticks_msec() - t1)
		var o: Array = L.order
		orders[str(o)] = true
		if int(o[0]) != 0 or int(o[NF - 1]) != 6:
			bad_order += 1
		if i < 12:
			var h1 := Seeded.layout_hash(_gen_key(L))
			if h1 != Seeded.layout_hash(_gen_key(gen.generate(s))) or h1 != Seeded.layout_hash(_gen_key(gen2.generate(s))):
				nondet.append(s)
		for k in NF:
			var f: Dictionary = L.floors[k]
			if int(f.attempt) == 0:
				first[k] += 1
			atts[k] += int(f.attempt) + 1
			for w in f.fails:
				why[w] = int(why.get(w, 0)) + int(f.fails[w])
			if bool(f.fallback):
				fb[k] += 1
				continue
			var rt := _as_built(Procgen.reach_input(f.recs, f.holes), _B(k))
			var dec32: Array = []
			for d in f.decoys:
				var dp: Vector3 = d.p
				dec32.append({"p": Vector3(dp.x, float(Vector3(0, dp.y + _B(k), 0).y) - _B(k), dp.z), "soft": d.get("soft", false)})
			var below: Array = L.floors[k - 1].holes if k > 0 else []
			if Procgen.check(k, rt, f.holes, [], dec32, f.get("ways", []), Procgen.arrivals(k, below)).has("why"):
				f32_bad.append("%d F%d" % [s, k + 1])
			mv_min[k] += int((f.moves as Array).min())
			ts_sum[k] += float(f.t_safe)
			tf_sum[k] += float(f.t_fast)
			hmin[k] = mini(int(hmin[k]), int((f.hard_route as Array).min()) if f.has("hard_route") else 0)
			var tot := 0
			for m in f.moves:
				tot += int(m)
			mv_sum[k] += tot
			var hs: Array = []
			for h in f.holes:
				hs.append("%d,%d" % [int(round(float(h[0]))), int(round(float(h[1])))])
			hs.sort()
			shapes[k][str(f.theme) + ":" + ",".join(PackedStringArray(hs))] = true
			for id in f.get("pieces", []):
				pieces[id] = int(pieces.get(id, 0)) + 1
	var secs := float(Time.get_ticks_msec() - t0) / 1000.0
	var m := {"seeds": n, "sweep_s": snappedf(secs, 0.1), "per_seed_ms": int(secs * 1000.0 / maxf(n, 1)), "slowest_ms": slow_ms}
	var pct: Array = []
	var mean_att: Array = []
	var mmin: Array = []
	var msum: Array = []
	var variety: Array = []
	var fb_tot := 0
	for k in NF:
		pct.append(int(round(100.0 * float(first[k]) / n)))
		mean_att.append(snappedf(float(atts[k]) / n, 0.01))
		var ok := maxi(n - int(fb[k]), 1)
		mmin.append(snappedf(float(mv_min[k]) / ok, 0.1))
		msum.append(snappedf(float(mv_sum[k]) / ok, 0.1))
		variety.append((shapes[k] as Dictionary).size())
		fb_tot += int(fb[k])
	m["first_try_pct"] = pct
	m["mean_attempts"] = mean_att
	m["fallbacks"] = fb
	m["moves_min"] = mmin
	m["moves_sum"] = msum
	var tsm: Array = []
	var tfm: Array = []
	for k in NF:
		var okn := maxi(n - int(fb[k]), 1)
		tsm.append(snappedf(float(ts_sum[k]) / okn, 0.1))
		tfm.append(snappedf(float(tf_sum[k]) / okn, 0.1))
	m["t_safe_mean"] = tsm
	m["t_fast_mean"] = tfm
	m["hard_moves_min"] = hmin
	m["reach_best"] = Reach.best().jump
	m["designed"] = Reach.designed()
	m["this_tower_surge"] = surge_k.map(func(x): return snappedf(float(x), 0.01))
	m["hatch_layouts"] = variety
	m["orders"] = orders.size()
	var top: Array = why.keys()
	top.sort_custom(func(a, b): return int(why[a]) > int(why[b]))
	var whys := {}
	for w in top.slice(0, 8):
		whys[w] = why[w]
	m["rerolls"] = whys
	var unused: Array = []
	var retired: Array = []   # route pieces no generated floor uses (classic only): shorter than the floor's RAMP_MIN, or
	# their room is only ever on floors whose ways all need a hard move (procgen.gd HARD_MIN: hand pieces are safe ways)
	for ti in gen.lib.size():
		var th: Dictionary = gen.lib[ti]
		# the floors this room can be on: the garage the first, the attic the last, the others between
		var fk: Array = [0] if ti == 0 else ([Procgen.NF - 1] if ti == Procgen.NF - 1 else range(1, Procgen.NF - 1))
		var lo := 99
		for k in fk:
			if int(Procgen.HARD_MIN[k]) == 0:
				lo = mini(lo, int(Procgen.RAMP_MIN[k]))
		for pc in (th.routes as Array) + (th.decoys as Array):
			if not Procgen.USE_LIB or str(pc.kind) == "route" and int(pc.moves) < lo:   # (USE_LIB off: no hand pieces on generated floors)
				retired.append(pc.id)
			elif not pieces.has(pc.id):
				unused.append(pc.id)
	m["pieces_used"] = pieces.size()
	m["pieces_retired"] = retired
	m["way_kinds"] = {"safe": int(pieces.get("way.safe", 0)), "long1": int(pieces.get("way.long1", 0)), "long2": int(pieces.get("way.long2", 0)), "fast": int(pieces.get("way.fast", 0))}
	m["pieces_never"] = unused
	# the colliders this run built, through the same rules
	var built: Array = []
	var built_fail: Array = []
	for k in NF:
		var B := _B(k)
		var dec: Array = []
		for d in decoys[k]:
			dec.append({"p": (d.p as Vector3) - Vector3(0, B, 0), "what": d.what, "soft": d.get("soft", false)})
		if not layout.is_empty() and bool(layout.floors[k].fallback):
			built.append(-2)   # (a classic room standing in for a floor that never validated: not built to these rules)
			continue
		var rep := Procgen.check(k, _reach_input_built(k), holes[k], [], dec, _ways_of(k), Procgen.arrivals(k, holes[k - 1] if k > 0 else []))
		if rep.has("why"):
			built_fail.append("F%d %s" % [k + 1, rep.why])
			built.append(-1)
		else:
			built.append(rep.moves)
	m["theory"] = Reach.theory()
	m["this_tower"] = tower_seed
	m["this_tower_moves"] = built
	var f: Array = []
	if fb_tot > int(ceil(n * NF * 0.01)):
		f.append("%d of %d floors fell back to the classic room" % [fb_tot, n * NF])
	if not nondet.is_empty():
		f.append("not deterministic: seeds %s" % str(nondet))
	m["built_mismatch"] = f32_bad
	if not f32_bad.is_empty():
		f.append("valid when generated, not as built: %s" % ", ".join(PackedStringArray(f32_bad)))
	if bad_order > 0:
		f.append("%d towers not garage first / attic last" % bad_order)
	if not built_fail.is_empty() and tower_seed != 0:
		f.append("the built tower fails the validator: " + ", ".join(PackedStringArray(built_fail)))
	if not unused.is_empty() and n >= 100:
		f.append("pieces never used: %s" % ", ".join(PackedStringArray(unused)))
	if tower_seed == 0:
		m["classic_fails"] = built_fail   # (the classic tower wasn't built to these rules: report only)
	if not f.is_empty():
		m["SWEEP_FAIL"] = "; ".join(PackedStringArray(f))
	_sweep_m = m
	print("FIL sweep: ", JSON.stringify(m))


## lava_climb's per-floor numbers (tools/fil_sweep.sh compares towers): climb_s = from floor k's hatches
## opening to the median bot standing on floor k+1; up = how many bots got onto each floor; toasted_on =
## where bots were toasted (a floor where many die is one they got stuck on).
func _climb_stats() -> void:
	var cs: Array = []
	var up: Array = []
	var tn: Array = []
	for k in NF:
		var a: Array = (_arr.get(k + 1, []) as Array).duplicate()
		a.sort()
		up.append(a.size())
		tn.append(int(_toast_on.get(k, 0)))
		if a.is_empty() or not _open_t.has(k):
			cs.append(-1)
		else:
			cs.append(snappedf(float(a[a.size() / 2]) - float(_open_t[k]), 0.1))
	lab_m["climb_s"] = cs
	lab_m["up"] = up
	lab_m["toasted_on"] = tn


## A Reach input as the build sees it: heights through float32 at the floor's world height (Vector3 / AABB),
## rects through float32 (lab lava_procgen: what passes when generated must pass when built).
static func _as_built(inp: Dictionary, B: float) -> Dictionary:
	var y32 := func(y: float) -> float:
		return float(Vector3(0, y + B, 0).y) - B
	var r32 := func(r: Rect2) -> Rect2:
		var a := Vector3(r.position.x, 0, r.position.y)
		var e := Vector3(r.end.x, 0, r.end.y)
		return Rect2(a.x, a.z, e.x - a.x, e.z - a.z)
	var out := {"s": [], "c": [], "g": []}
	for x in inp.s:
		out.s.append({"r": r32.call(x.r), "y": y32.call(float(x.y)), "y0": y32.call(float(x.y0))})
	for x in inp.c:
		out.c.append({"r": r32.call(x.r), "y0": y32.call(float(x.y0)), "y1": y32.call(float(x.y1))})
	for x in inp.g:
		out.g.append({"r": r32.call(x.r), "y": y32.call(float(x.y))})
	return out


## What a generated tower is (for the determinism hash): no Callables, no counters.
static func _gen_key(L: Dictionary) -> Array:
	var out: Array = [L.seed, L.order]
	for f in L.floors:
		out.append([f.theme, f.holes, f.recs, f.routes, f.decoys, f.attempt])
	return out


## Reach input from what was built on floor k (fixtures, climb volumes, hatches), y local.
func _reach_input_built(k: int) -> Dictionary:
	var B := _B(k)
	var S: Array = [{"r": Rect2(-HX, -HZ, HX * 2.0, HZ * 2.0), "y": 0.0, "y0": -0.3}]
	for f in fixtures:
		if int(f.k) != k:
			continue
		var p: Vector3 = f.p
		var sz: Vector3 = f.s
		S.append({"r": Rect2(p.x - sz.x * 0.5, p.z - sz.z * 0.5, sz.x, sz.z), "y": p.y - B, "y0": p.y - B - sz.y})
	var C: Array = []
	for c in climbs:
		if int(c.k) != k:
			continue
		var bx: AABB = c.box
		C.append({"r": Rect2(bx.position.x, bx.position.z, bx.size.x, bx.size.z), "y0": bx.position.y - B, "y1": bx.end.y - B})
	var G: Array = []
	for h in holes[k]:
		G.append({"r": Procgen.hole_rect(h), "y": FH})
	return {"s": S, "c": C, "g": G}


## lava_seed_net: the host builds a random tower and spawns a headless --join client (--lab=lava_seed_client);
## when that one has built its tower it reports its seed and both hashes (what it generated, the colliders it
## made). Then a second client joins late (the match has been running for a while): the same. Pass: all
## three peers agree.
var _sn := {"t": 0.0, "kids": [], "logs": [], "rep": {}, "late_t": -1.0}
var _sn_sent := false


func _lab_seed_tick(_dt: float) -> void:
	# (wall-clock seconds: headless with --fixed-fps the host's game clock runs well ahead of the clients
	# starting up and building their towers; on a loaded PC the game-clock 380 s ran out before the late one
	# reported, 2026-12-09)
	if not _sn.has("t0_ms"):
		_sn["t0_ms"] = Time.get_ticks_msec()
	_sn.t = (Time.get_ticks_msec() - int(_sn.t0_ms)) / 1000.0
	lava_y = -20.0
	for p in players():
		_lab_safe[p.peer_id] = true
	var kids: Array = _sn.kids
	var joined: bool = game.players_by_peer.size() > 1 or (_sn.rep as Dictionary).size() >= 1   # (client 1 is in: start the late one now, so a loaded machine has time for both)
	if joined and not _sn.has("j1"):
		_sn["j1"] = _sn.t
	if kids.size() == 0 or kids.size() == 1 and joined and float(_sn.t) > float(_sn.get("j1", 0.0)) + 2.0:
		var i := kids.size()
		var path := ProjectSettings.globalize_path("user://lab_lavaseed%d%s.log" % [i, Net.Wallet.lab_tag()])
		DirAccess.remove_absolute(path)
		(_sn.logs as Array).append(path)
		var args := PackedStringArray(["--headless", "--fixed-fps", "60", "--log-file", path])
		if OS.has_feature("editor"):
			args.append_array(["--path", ProjectSettings.globalize_path("res://")])
		args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=Seed%d" % i, "--lab=lava_seed_client"])
		kids.append(OS.create_process(OS.get_executable_path(), args))
		if i == 1:
			_sn["late_t"] = _clock
	if (_sn.rep as Dictionary).size() == 1 and not _sn.has("t1"):
		_sn["t1"] = _sn.t
	if (_sn.rep as Dictionary).size() >= 2 or float(_sn.t) > 200.0:
		for kid in kids:
			if int(kid) > 0:
				OS.kill(int(kid))
		var f: Array = []
		var rep: Dictionary = _sn.rep
		if rep.size() < 2:
			f.append("only %d of 2 clients reported" % rep.size())
		for pid in rep:
			var r: Array = rep[pid]
			if int(r[0]) != tower_seed:
				f.append("client %d got seed %d, not %d" % [pid, int(r[0]), tower_seed])
			if str(r[1]) != layout_hash:
				f.append("client %d generated another layout" % pid)
			if str(r[2]) != built_hash:
				f.append("client %d built other colliders" % pid)
		for lp in _sn.logs:
			var fa := FileAccess.open(str(lp), FileAccess.READ)
			if fa != null and fa.get_as_text().count("SCRIPT ERROR") > 0:
				f.append("client script errors (%s)" % str(lp).get_file())
		lab_m = {"tower": tower_seed, "layout": layout_hash.substr(0, 8), "built": built_hash.substr(0, 8), "clients": rep.size(),
			"late_join_at_s": snappedf(float(_sn.late_t), 0.1), "wall_s": snappedf(float(_sn.t), 0.1), "client1_in_wall_s": snappedf(float(_sn.get("j1", -1.0)), 0.1)}
		for pid in rep:
			lab_m["client_%d" % (rep.keys().find(pid) + 1)] = "%d %s %s" % [int(rep[pid][0]), str(rep[pid][1]).substr(0, 8), str(rep[pid][2]).substr(0, 8)]
		if not f.is_empty():
			lab_m["FAIL"] = "; ".join(PackedStringArray(f))
		lab_report()


@rpc("any_peer", "call_remote", "reliable")
func _lab_seed_rep(s: int, lh: String, bh: String) -> void:
	if Net.lab == "lava_seed_net" and multiplayer.is_server():
		(_sn.rep as Dictionary)[multiplayer.get_remote_sender_id()] = [s, lh, bh]


## Client side (--lab=lava_seed_client): once the tower is built, tell the server what it is.
func _seed_client_tick() -> void:
	if _sn_sent or tower_seed < 0 or not multiplayer.has_multiplayer_peer() or multiplayer.is_server():
		return
	_sn_sent = true
	rpc_id(1, "_lab_seed_rep", tower_seed, layout_hash, built_hash)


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
			"lava_at_end": snappedf(lava_y, 0.1), "tower": tower_seed}
		_climb_stats()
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
		if EnLab.wants(Net.lab):
			_en_lab().climb_report(lab_m, fails)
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
