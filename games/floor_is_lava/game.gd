extends "res://scripts/modes/round_mode.gd"
## THE FLOOR IS LAVA: a cutaway dollhouse floods with cartoon lava that rises in surges. Couches float and
## tip, fridges sink, wood burns. Touch it once and your pants catch fire; twice and you're toast.
## Last one dry wins the round, best of 3. Design: docs/designs/floor_is_lava.md.
##
## Builder's notes (2026-11-28)
## - Three rooms are built side by side in build_static (ROOM_X); round n plays in room n-1. The furniture is
##   spawned per round from LAYOUT (the first 8/12/16/20 pieces, by player count).
## - The lava is one number, `lava_y` (server). Clients get it in the 10 Hz mode state (_c_state) and move
##   their own shader plane; it has no collider. Touching it is worked out in code (_touch_tick).
## - Furniture is plain props with a lava profile from KINDS: floaters get 9-point buoyancy (_float_tick:
##   8 hull corners + centre, so things tip and fall over by themselves), sinkers are frozen kinematic and
##   slide down into the lava (_sink_tick), burners burn while wet (prop health = flame size, then shatter).
##   Stable on Jolt with heavy damping (lava_float: the sofa tips ~30 deg under three people and rights itself).
## - Touching: first touch = HOT FOOT (pop up toward a dry perch, pants on fire, 1.5 s immunity), second =
##   TOAST. Standing on burning wood or the lit stove counts too.
## - Hanging is mode-side (_hang_tick): hold {grab} with your hands near a grip (hang_defs: fan blades,
##   curtain ropes, pot-rack chains, the sliding shower curtain) and the server keeps your hands on a rope
##   of length L with gravity on, so you swing; {move} pumps; let go to fling; 6 s grip. The fan switch by
##   the living-room door spins it to HIGH and flings everyone off.
## - Toasted players are LURKERS (_lurk_tick): own physics layer (they hit furniture, not people), {grab}
##   drags a raft corner down, {slap} lobs a blob that shoves. SWAP (_try_swap): a lurker's hit within 3 s
##   of a toast puts the lurker back up at the victim's last perch, pants on fire. Once per lurker per round.
## - Events (_events_more): surges, burps, power cut (round 2/3), aftershock, the cat (round 1/2); room
##   gimmicks (_room_events): stove burners, fridge door, washer spin, toilet burp, leaky tub.
## - Bots: a perch graph (_bot_pick: hops <= 1.0 m up, <= 1.8 m gaps, 3 steps deep), they hang now and
##   then, lurker bots drag the busiest raft. They're clumsier than people (rounds 20-40 s).
## - Labs: lava_float, lava_touch, lava_hang, lava_match(_kitchen/_bath), lava_events, lava_scale. Not
##   gated: --lab=lava_shot(_kitchen/_bath) pins the lava at 0.7 m with bots on perches, for screenshots.
##   LAVA_DEBUG=1 prints bot positions and every hot-foot/toast.
## - Unfinished / ideas: no level.png or screenshots yet (needs a display); no new sound files (uses steam,
##   fire, poof, impact); no hang arm pose (needs a player.gd flag); no char tint on sinking furniture.

const Interp = preload("res://scripts/interp.gd")   # where bodies are drawn (physics interpolation)
const META := {
	"id": "floor_is_lava",
	"name": "THE FLOOR IS LAVA",
	"type": "Free-for-all",
	"quick": true,
	"players": [2, 12],
	"author": "Claude",
	"card": {
		"goal": "Don't touch the lava. It keeps rising. Last one dry wins the round. Best of 3.",
		"how": [
			"{jump} from furniture to furniture. Couches float, fridges sink, wood burns.",
			"Hold {grab} in the air to hang on the fan or the curtains. {slap} shoves people off.",
			"Touch it once and your pants catch fire. Twice, you're toast and you lurk in the lava: {grab} drags furniture under, {slap} splashes, and once you can pull someone in to swap places and climb out.",
		],
		"tip": "The fan switch is by the door. Your friends are on the fan.",
		"team": "Free-for-all",
	},
	"shot_cam": "0,7.5,12.5,0,0.8,-1",
	"labs": ["lava_float", "lava_touch", "lava_hang", "lava_match", "lava_match_kitchen", "lava_match_bath", "lava_events", "lava_scale"],
}

# ------------------------------------------------------------------ the house
const ROOM_X := [0.0, 40.0, 80.0]
const HX := 7.0               # half size inside the walls
const HZ := 5.0
const CEIL := 3.4
const WALL_T := 0.3
const ROOM_NAMES := ["THE LIVING ROOM", "THE KITCHEN", "THE BATHROOM"]
const FLOOR_COLS := [Color(0.62, 0.45, 0.3), Color(0.82, 0.82, 0.78), Color(0.88, 0.92, 0.95)]
const WALL_COLS := [Color(0.93, 0.86, 0.72), Color(0.95, 0.93, 0.85), Color(0.8, 0.9, 0.92)]

# ------------------------------------------------------------------ the lava
const LAVA_SECS := 65.0       # the schedule is written for a 65 s round (short rounds squeeze it)
const GRACE_END := 6.0        # 0-6 s: ankle-deep but harmless ("GET UP!")
const START_Y := 0.05
const CREEP := 0.022          # m/s between surges
const SURGE_RISE := 0.35
const BOIL_AT := 55.0
const BOIL := 0.1             # m/s after BOIL_AT
const TOUCH_T := 0.15         # feet in the lava this long = a touch
const IMMUNE := 1.5           # after a hot-foot (and between hot-surface touches)
const RAMP := 0.4             # buoyancy: a hull point is fully "in" this deep
const SINK_K := 0.08          # sinkers go down at up to this (m/s), more the deeper they are
const CURRENT := 0.3          # slow swirl around the room (m/s)
const FURN_LAYER := 32        # furniture is also on this layer (lurkers collide with it, not with people)
const BENCH_Z := HZ + 4.0
const LURK_LAYER := 16        # lurkers are only on this layer, and only see FURN_LAYER
const LURK_DEPTH := 0.45      # lurker body centre this far under the surface (head and shoulders out)
const LURK_SPEED := 3.5
const DRAG_F := 1500.0        # N, a lurker pulling a corner down
const DRAG_T := 4.0           # drag this long, then rest DRAG_CD
const DRAG_CD := 4.0
const SPLASH_CD := 3.0
const SWAP_WINDOW := 3.0

## Lava profiles. size = the physics hull (the model is stretched over it). lift = kg it can hold up when
## fully in (floaters); sink = frozen and slides under; burn = seconds in the lava until it shatters;
## tall = gets a shove at the first touch so it falls over; grab = light enough to pick up and throw.
const KINDS := {
	"sofa": {"name": "Sofa", "size": Vector3(2.2, 0.5, 0.95), "mass": 35.0, "lift": 450.0, "model": "furniture/loungeSofaLong", "color": Color(0.35, 0.5, 0.78)},
	"loveseat": {"name": "Loveseat", "size": Vector3(1.5, 0.5, 0.9), "mass": 25.0, "lift": 330.0, "model": "furniture/loungeSofa", "color": Color(0.75, 0.4, 0.35)},
	"armchair": {"name": "Armchair", "size": Vector3(0.95, 0.5, 0.9), "mass": 14.0, "lift": 200.0, "burn": 12.0, "grab": true, "model": "furniture/loungeChair", "color": Color(0.6, 0.55, 0.4)},
	"ctable": {"name": "Coffee table", "size": Vector3(1.3, 0.45, 0.75), "mass": 10.0, "lift": 150.0, "burn": 8.0, "model": "furniture/table", "color": WOOD},
	"tvcab": {"name": "TV cabinet", "size": Vector3(1.6, 0.55, 0.5), "mass": 50.0, "sink": true, "model": "furniture/cabinetTelevision", "color": DARK_WOOD},
	"tv": {"name": "TV", "size": Vector3(0.9, 0.55, 0.15), "mass": 9.0, "lift": 35.0, "grab": true, "model": "furniture/televisionModern", "color": BLACK},
	"bookcase": {"name": "Bookcase", "size": Vector3(1.2, 1.9, 0.4), "mass": 40.0, "lift": 250.0, "burn": 22.0, "tall": true, "model": "furniture/bookcaseOpen", "color": WOOD},
	"lamp": {"name": "Floor lamp", "size": Vector3(0.35, 1.6, 0.35), "mass": 5.0, "lift": 40.0, "tall": true, "grab": true, "model": "furniture/lampRoundFloor", "color": WHITE},
	"side": {"name": "Side table", "size": Vector3(0.55, 0.5, 0.55), "mass": 6.0, "lift": 90.0, "burn": 9.0, "grab": true, "model": "furniture/sideTable", "color": WOOD},
	"chair": {"name": "Chair", "size": Vector3(0.5, 0.85, 0.5), "mass": 6.0, "lift": 90.0, "burn": 10.0, "grab": true, "model": "furniture/chair", "color": WOOD},
	"cushion": {"name": "Cushion", "size": Vector3(0.7, 0.2, 0.7), "mass": 2.0, "lift": 70.0, "grab": true, "color": Color(0.9, 0.6, 0.3)},
	"fridge": {"name": "Fridge", "size": Vector3(0.8, 1.8, 0.75), "mass": 100.0, "sink": true, "model": "furniture/kitchenFridge", "color": WHITE},
	"stove": {"name": "Stove", "size": Vector3(0.8, 0.9, 0.7), "mass": 70.0, "sink": true, "hot": true, "model": "furniture/kitchenStove", "color": WHITE, "status": ["", "BURNERS ON!"]},
	"fdoor": {"name": "Fridge door", "size": Vector3(0.8, 0.1, 0.55), "mass": 20.0, "sink": true, "color": Color(0.92, 0.92, 0.95)},
	"cat": {"name": "The cat", "size": Vector3(0.25, 0.25, 0.5), "mass": 4.0, "lift": 30.0, "grab": true, "color": Color(0.95, 0.6, 0.25),
		"parts": [{"shape": "sphere", "radius": 0.14, "offset": Vector3(0, 0.12, -0.3), "color": Color(0.95, 0.6, 0.25), "nocol": true},
			{"size": Vector3(0.06, 0.08, 0.03), "offset": Vector3(-0.07, 0.27, -0.32), "color": Color(0.7, 0.4, 0.15), "nocol": true},
			{"size": Vector3(0.06, 0.08, 0.03), "offset": Vector3(0.07, 0.27, -0.32), "color": Color(0.7, 0.4, 0.15), "nocol": true},
			{"shape": "cyl", "radius": 0.03, "height": 0.35, "offset": Vector3(0, 0.22, 0.32), "rot": Vector3(35, 0, 0), "color": Color(0.8, 0.45, 0.2), "nocol": true}]},
	"rtable": {"name": "Kitchen table", "size": Vector3(1.2, 0.75, 1.2), "mass": 15.0, "lift": 220.0, "burn": 14.0, "model": "furniture/tableRound", "color": WOOD},
	"micro": {"name": "Microwave", "size": Vector3(0.5, 0.3, 0.38), "mass": 4.0, "lift": 25.0, "grab": true, "model": "furniture/kitchenMicrowave", "color": WHITE},
	"trash": {"name": "Trash can", "size": Vector3(0.45, 0.7, 0.45), "mass": 4.0, "lift": 50.0, "grab": true, "model": "furniture/trashcan", "color": Color(0.5, 0.55, 0.5)},
	"box": {"name": "Box", "size": Vector3(0.6, 0.5, 0.6), "mass": 3.0, "lift": 60.0, "burn": 7.0, "grab": true, "model": "furniture/cardboardBoxClosed", "color": Color(0.75, 0.6, 0.4)},
	"tub": {"name": "Bathtub", "size": Vector3(1.8, 0.6, 0.85), "mass": 60.0, "lift": 600.0, "model": "furniture/bathtub", "color": WHITE},
	"washer": {"name": "Washer", "size": Vector3(0.75, 0.9, 0.7), "mass": 80.0, "sink": true, "spin": true, "model": "furniture/washer", "color": WHITE},
	"dryer": {"name": "Dryer", "size": Vector3(0.75, 0.9, 0.7), "mass": 75.0, "sink": true, "model": "furniture/dryer", "color": WHITE},
	"toilet": {"name": "Toilet", "size": Vector3(0.5, 0.8, 0.7), "mass": 40.0, "sink": true, "burp": true, "model": "furniture/toilet", "color": WHITE},
	"bed": {"name": "Bed", "size": Vector3(1.0, 0.5, 2.0), "mass": 40.0, "lift": 450.0, "model": "furniture/bedSingle", "color": Color(0.5, 0.6, 0.85)},
	"basket": {"name": "Laundry basket", "size": Vector3(0.6, 0.45, 0.45), "mass": 3.0, "lift": 60.0, "grab": true, "model": "furniture/cardboardBoxOpen", "color": Color(0.85, 0.85, 0.9)},
	"towels": {"name": "Towels", "size": Vector3(0.5, 0.35, 0.4), "mass": 3.0, "lift": 50.0, "grab": true, "color": Color(0.4, 0.75, 0.85)},
	"tallshelf": {"name": "Linen shelf", "size": Vector3(1.0, 1.9, 0.45), "mass": 40.0, "lift": 240.0, "burn": 20.0, "tall": true, "model": "furniture/bookcaseClosedWide", "color": WHITE},
}

## Per room: [kind, x, z, yaw, lift above the floor], most important first. The first 8/12/16/20 are used.
## The front strip (z > 3.4) is kept clear: that's where everyone starts.
const LAYOUT := [
	[   # the living room
		["sofa", 0.0, -2.2, 0.0, 0.0], ["bookcase", -5.0, -4.6, 0.0, 0.0], ["ctable", 0.0, 0.2, 0.0, 0.0],
		["armchair", -3.2, 0.5, 30.0, 0.0], ["armchair", 3.2, 0.5, -30.0, 0.0], ["tvcab", 3.0, -4.55, 0.0, 0.0],
		["lamp", 5.6, -4.3, 0.0, 0.0], ["side", -2.0, -3.7, 0.0, 0.0],
		["loveseat", -4.6, 2.4, 0.0, 0.0], ["chair", 2.0, 2.6, 0.0, 0.0], ["side", 5.2, 2.2, 0.0, 0.0], ["tv", 3.0, -4.55, 0.0, 0.56],
		["bookcase", 6.55, 0.6, 90.0, 0.0], ["chair", -1.6, 1.8, 15.0, 0.0], ["ctable", 4.6, -1.2, 90.0, 0.0], ["lamp", -6.3, -1.8, 0.0, 0.0],
		["armchair", 0.4, 2.6, 180.0, 0.0], ["chair", -5.6, -0.6, 0.0, 0.0], ["side", 1.6, -0.9, 0.0, 0.0], ["cushion", -1.2, -1.0, 0.0, 0.0],
	],
	[   # the kitchen
		["fridge", -1.4, -4.6, 0.0, 0.0], ["stove", 2.2, -4.6, 0.0, 0.0], ["rtable", 4.0, 1.4, 0.0, 0.0], ["chair", 4.0, 2.6, 180.0, 0.0],
		["chair", 2.8, 1.4, 90.0, 0.0], ["micro", 0.6, 0.0, 0.0, 0.9], ["trash", -5.8, 2.6, 0.0, 0.0], ["chair", -3.0, 1.6, 0.0, 0.0],
		["chair", 5.2, 1.4, -90.0, 0.0], ["box", -4.4, 0.4, 0.0, 0.0], ["rtable", -4.0, 2.2, 0.0, 0.0], ["chair", -2.6, 2.6, 0.0, 0.0],
		["box", 5.6, -1.2, 20.0, 0.0], ["chair", 1.2, 2.4, 0.0, 0.0], ["trash", 6.2, 2.8, 0.0, 0.0], ["box", -0.6, -2.4, 0.0, 0.0],
		["chair", -5.6, -1.0, 0.0, 0.0], ["micro", -0.6, 0.0, 0.0, 0.9], ["box", 3.0, -2.6, 0.0, 0.0], ["chair", 0.0, 2.8, 0.0, 0.0],
	],
	[   # the bathroom + laundry
		["tub", 4.2, -4.3, 0.0, 0.0], ["washer", -2.4, -4.6, 0.0, 0.0], ["toilet", 0.6, -4.55, 0.0, 0.0], ["bed", -4.4, 1.8, 0.0, 0.0],
		["tallshelf", -6.5, -1.0, 90.0, 0.0], ["dryer", -3.3, -4.6, 0.0, 0.0], ["basket", 1.6, 1.2, 0.0, 0.0], ["towels", -1.0, 0.6, 0.0, 0.0],
		["basket", 3.6, 1.6, 30.0, 0.0], ["box", 5.6, 0.4, 0.0, 0.0], ["chair", 2.0, -1.6, 0.0, 0.0], ["towels", 0.0, 2.4, 0.0, 0.0],
		["box", -1.8, -2.0, 0.0, 0.0], ["basket", 5.0, 2.6, 0.0, 0.0], ["chair", -0.8, -1.4, 0.0, 0.0], ["towels", 2.8, 2.8, 0.0, 0.0],
		["box", 6.0, -1.8, 0.0, 0.0], ["basket", -2.6, 2.8, 0.0, 0.0], ["chair", 4.4, -0.6, 0.0, 0.0], ["cushion", -0.2, -0.4, 0.0, 0.0],
	],
]

## Static ledges per room: [centre (room-local), size]. They never move; the lava just covers them.
const LEDGES := [
	[[Vector3(-5.0, 2.2, -4.775), Vector3(3.0, 0.12, 0.45)], [Vector3(6.775, 2.3, -2.75), Vector3(0.45, 0.12, 2.5)],
		[Vector3(-6.75, 0.35, 2.6), Vector3(0.5, 0.7, 1.2)],                                      # shelf, shelf, radiator
		[Vector3(-3.0, 0.5, -4.72), Vector3(1.2, 1.0, 0.55)], [Vector3(6.5, 0.7, -0.6), Vector3(0.9, 1.4, 0.9)],
		[Vector3(5.45, 0.3, -0.6), Vector3(0.5, 0.6, 0.5)]],                                      # sideboard, hi-fi stack, speaker
	[[Vector3(0.0, 0.45, 0.0), Vector3(2.8, 0.9, 1.1)], [Vector3(-4.25, 1.9, -4.775), Vector3(4.5, 0.8, 0.45)],
		[Vector3(6.775, 1.5, -1.75), Vector3(0.45, 0.12, 2.5)],                                   # island, wall cabinets, shelf
		[Vector3(0.4, 0.45, -4.7), Vector3(2.3, 0.9, 0.6)], [Vector3(6.45, 0.45, 1.0), Vector3(0.9, 0.9, 1.4)]],   # counters
	[[Vector3(-6.825, 2.4, -3.0), Vector3(0.35, 0.1, 1.6)], [Vector3(-0.9, 0.42, -4.75), Vector3(1.0, 0.84, 0.5)],
		[Vector3(6.8, 1.6, 1.2), Vector3(0.4, 0.12, 1.6)],                                         # towel rail, vanity, shelf
		[Vector3(-6.5, 0.5, 0.25), Vector3(0.7, 1.0, 0.7)], [Vector3(6.5, 0.45, -0.6), Vector3(0.8, 0.9, 0.8)]],   # hamper, cabinet
]

const BOT_NAMES := ["Toasty", "Ember", "Magma", "Couch Potato", "Hot Foot", "Crispy", "Sizzle", "Cinder", "Pumice", "Obsidian", "Lurky"]

# ------------------------------------------------------------------ server state
var room := 0
var lava_y := 0.0
var speed := 1.0
var _clock := 0.0             # play seconds this round
var surges: Array = []        # design-seconds a surge starts
var pieces: Array = []        # {"e", "k", "s", "lift", "b" burn 0..1, "wet", "tipped"}
var fire := {}                # pid -> true: pants on fire (one touch left)
var toast := {}               # pid -> true: out this round
var _touch := {}              # pid -> seconds with feet in the lava
var _immune := {}             # pid -> seconds left
var _fell_now: Array = []
var _said := {}               # announcements made this round
var last_shove := {}          # victim -> [pid, clock]
var my_bots: Array = []
var last_hit := {}            # living pid -> [lurker pid, clock] (drag or splash)
var swap_used := {}           # lurker pid -> true (this round)
var _drag := {}               # lurker pid -> {"t", "cd"}
var _splash_cd := {}
var _lprev_b := {}
var _last_perch := {}         # pid -> last high and dry position
var swaps := {}               # pid -> swaps (match)
var lurker_toasts := {}       # pid -> toasts caused as a lurker (match)
var splashes := {}
var splash_hits := {}
var _bt := 0.0
var _send_t := 0.0
# match stats (awards + labs)
var hotfoots := {}            # pid -> hot-foots
var first_in := {}            # pid -> first toast of a round
var pushed_in := {}           # pid -> toasts caused while alive
var _round_lens: Array = []
var _timeouts: Array = []
var _toasts_total := 0
var _max_y := 0.0
var _wall_bad := 0

# ------------------------------------------------------------------ client state
var _cl := {}
var _lava_nodes: Array = []
var _lava_light: OmniLight3D = null
var _cl_y := 0.0
var _pants := {}              # pid -> Fx.Fire on that player's back
var _bub_t := 0.0
var _fan_node: Node3D = null
var _cl_fan := 0.0
var _ropes := {}              # "room:i" -> [rope mesh, handle mesh]
const Fx = preload("res://scripts/fx.gd")
const Audio = preload("res://scripts/audio.gd")


func _init() -> void:
	round_time = LAVA_SECS
	cam_dist = 9.0
	cam_pitch = -30.0
	spawn_center = Vector3(0, 1.0, 4.0)
	kill_y = -6.0


func _rc(r := -1) -> Vector3:
	return Vector3(ROOM_X[room if r < 0 else r], 0, 0)


# ------------------------------------------------------------------ level (every computer)

func build_static() -> void:
	for r in 3:
		_build_room(r)


func _build_room(r: int) -> void:
	var c := _rc(r)
	var wc: Color = WALL_COLS[r]
	# Floor, the yard around the house, walls (the camera side is open), an invisible ceiling and front.
	Build.box(self, Vector3(HX * 2, 0.2, HZ * 2), c + Vector3(0, -0.1, 0), FLOOR_COLS[r])
	Build.box(self, Vector3(36, 0.2, 30), c + Vector3(0, -0.32, 3.0), GRASS)
	wall_in(c + Vector3(-18, -3, -12), c + Vector3(18, 0, 18))   # hard walls round each room's yard (playtest 2026-11-28)
	Build.box(self, Vector3(HX * 2 + WALL_T * 2, CEIL, WALL_T), c + Vector3(0, CEIL * 0.5, -HZ - WALL_T * 0.5), wc)
	for s in [-1.0, 1.0]:
		Build.box(self, Vector3(WALL_T, CEIL, HZ * 2), c + Vector3(s * (HX + WALL_T * 0.5), CEIL * 0.5, 0), wc)
		Build.box(self, Vector3(WALL_T + 0.04, 0.12, HZ * 2), c + Vector3(s * (HX + WALL_T * 0.5), CEIL + 0.06, 0), WHITE, Vector3.ZERO, false)
	Build.box(self, Vector3(HX * 2 + WALL_T * 2 + 0.04, 0.12, WALL_T + 0.04), c + Vector3(0, CEIL + 0.06, -HZ - WALL_T * 0.5), WHITE, Vector3.ZERO, false)
	Build.collider(self, Vector3(HX * 2 + 1, 0.4, HZ * 2 + 1), c + Vector3(0, CEIL + 0.2, 0))
	Build.collider(self, Vector3(HX * 2 + 1, CEIL + 2.0, 0.4), c + Vector3(0, CEIL * 0.5, HZ + 0.2))
	# Skirting boards and the height scale on the back wall (a mark every 0.5 m).
	Build.box(self, Vector3(HX * 2, 0.12, 0.04), c + Vector3(0, 0.06, -HZ + 0.02), WHITE, Vector3.ZERO, false)
	var sx := c.x + HX - 0.7
	Build.box(self, Vector3(0.06, 3.0, 0.03), Vector3(sx, 1.5, -HZ + 0.02), Color(0.25, 0.2, 0.18), Vector3.ZERO, false)
	for k in 7:
		var y := k * 0.5
		Build.box(self, Vector3(0.3 if k % 2 == 0 else 0.18, 0.04, 0.03), Vector3(sx, y, -HZ + 0.03), Color(0.25, 0.2, 0.18), Vector3.ZERO, false)
		if k % 2 == 0 and k > 0 and not Net.dedicated:
			var l := Build.label(self, "%d m" % (k / 2), Vector3(sx + 0.32, y, -HZ + 0.04), 28, Color(0.25, 0.2, 0.18), false)
			l.outline_size = 0
	# Ledges (static perches).
	for L in LEDGES[r]:
		var col := WOOD if r != 2 else Color(0.85, 0.88, 0.9)
		if r == 1 and L[0].y < 1.0:
			col = Color(0.92, 0.9, 0.85)   # the island and counters
		elif L[1].y > 0.5 and r == 0:
			col = DARK_WOOD
		Build.box(self, L[1], c + L[0], col)
	Build.board(self, ROOM_NAMES[r], c + Vector3(-HX + 1.5, 0, HZ + 1.6), 0.0, 40)
	match r:
		0:
			_build_living(c)
		1:
			_build_kitchen(c)
		2:
			_build_bath(c)
	# The lava plane (looks only; the server works out who touches it).
	if not Net.dedicated:
		var mi := MeshInstance3D.new()
		var pm := PlaneMesh.new()
		pm.size = Vector2(HX * 2, HZ * 2)
		pm.subdivide_width = 28
		pm.subdivide_depth = 20
		mi.mesh = pm
		mi.material_override = _lava_mat()
		mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		add_child(mi)
		mi.position = c + Vector3(0, -0.5, 0)
		mi.visible = false
		_lava_nodes.append(mi)


func _build_living(c: Vector3) -> void:
	if not Net.dedicated:
		Build.model(self, "furniture/rugRectangle", c + Vector3(0, 0.01, -0.8), Vector3(5.0, 0, 3.4))
	# Window and curtains on the back wall.
	Build.box(self, Vector3(3.0, 1.5, 0.05), c + Vector3(3.0, 1.75, -HZ + 0.03), Color(0.6, 0.8, 0.95), Vector3.ZERO, false)
	Build.box(self, Vector3(3.6, 0.06, 0.06), c + Vector3(3.0, 3.05, -HZ + 0.25), Color(0.3, 0.25, 0.2), Vector3.ZERO, false)
	for x in [1.35, 4.65]:
		Build.box(self, Vector3(0.5, 2.6, 0.08), c + Vector3(x, 1.75, -HZ + 0.15), Color(0.8, 0.3, 0.3), Vector3.ZERO, false)
	# The door, and the fan switch next to it.
	Build.box(self, Vector3(0.06, 2.1, 1.0), c + Vector3(-HX + 0.03, 1.05, 4.2), DARK_WOOD, Vector3.ZERO, false)
	Build.box(self, Vector3(0.04, 0.3, 0.2), c + SWITCH, WHITE, Vector3.ZERO, false)
	Build.box(self, Vector3(0.06, 0.1, 0.06), c + SWITCH + Vector3(0.02, 0.04, 0), Color(0.9, 0.2, 0.15), Vector3.ZERO, false)
	if not Net.dedicated:
		var sl := Build.label(self, "FAN\nLOW / HIGH", c + SWITCH + Vector3(0.05, 0.36, 0), 22, Color(0.25, 0.2, 0.18), false)
		sl.rotation_degrees = Vector3(0, 90, 0)
		sl.outline_size = 0
	# The ceiling fan: a rod to the ceiling, a hub and four blades (spun on every computer from the mode state).
	Build.cyl(self, 0.04, CEIL - FAN_C.y, c + FAN_C + Vector3(0, (CEIL - FAN_C.y) * 0.5, 0), Color(0.3, 0.3, 0.32), Vector3.ZERO, false)
	_fan_node = Node3D.new()
	add_child(_fan_node)
	_fan_node.position = c + FAN_C
	Build.cyl(_fan_node, 0.2, 0.16, Vector3.ZERO, Color(0.85, 0.8, 0.7), Vector3.ZERO, false)
	for i in 4:
		var a := i * TAU / 4.0
		var bl := Build.box(_fan_node, Vector3(FAN_R, 0.035, 0.24), Vector3(cos(a), 0, sin(a)) * FAN_R * 0.55, Color(0.55, 0.38, 0.25), Vector3.ZERO, false)
		bl.rotation.y = -a


func _build_kitchen(c: Vector3) -> void:
	Build.box(self, Vector3(2.9, 0.06, 1.2), c + Vector3(0, 0.93, 0), Color(0.3, 0.3, 0.32), Vector3.ZERO, false)
	for x in [-5.9, -4.8, -3.7, -2.6]:
		Build.box(self, Vector3(0.9, 0.7, 0.02), c + Vector3(x, 1.9, -HZ + 0.46), Color(0.85, 0.82, 0.75), Vector3.ZERO, false)
	Build.box(self, Vector3(1.6, 1.0, 0.05), c + Vector3(4.5, 1.8, -HZ + 0.03), Color(0.6, 0.8, 0.95), Vector3.ZERO, false)


func _build_bath(c: Vector3) -> void:
	Build.box(self, Vector3(0.9, 0.7, 0.05), c + Vector3(-0.9, 1.5, -HZ + 0.03), Color(0.75, 0.85, 0.95), Vector3.ZERO, false)
	Build.box(self, Vector3(4.2, 0.05, 0.05), c + Vector3(4.2, 3.2, -3.7), Color(0.75, 0.75, 0.78), Vector3.ZERO, false)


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

// x: distance to the nearest cell point, y: to the second nearest, z: a random value for the cell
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
	// small bubbles of brighter lava drifting the other way
	vec3 b = cells(wpos.xz * 1.6 - vec2(TIME * 0.09, 0.0), TIME);
	if (b.x < 0.09 + 0.04 * w) col = mix(col, hot, 0.7);
	// glowing collar where the lava meets furniture and people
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
	if n <= 6:
		return 1
	if n <= 9:
		return 2
	return 3


func round_spawn(_pid: int, i: int) -> Vector3:
	var r := _room_for(round_n)
	var row := i / 6
	var col := i % 6
	if Net.lab.begins_with("lava_shot") and i > 0:
		var tops := [[0.0, -2.2], [0.0, 0.2], [-3.2, 0.5], [3.2, 0.5], [-5.0, -4.6], [2.0, 2.6]]
		var tp: Array = tops[i % tops.size()]
		return _rc(r) + Vector3(tp[0], 2.4, tp[1])
	return _rc(r) + Vector3(-5.0 + col * 2.0 + row * 1.0, 1.0, 3.9 + row * 0.7)


## Round n plays in room n-1 (labs ending in _kitchen / _bath start in that room).
func _room_for(n: int) -> int:
	var off := 1 if Net.lab.ends_with("_kitchen") else (2 if Net.lab.ends_with("_bath") else 0)
	return (clampi(n - 1, 0, 2) + off) % 3


func setup_round(n: int) -> void:
	room = _room_for(n)
	if n == 1 and my_bots.is_empty():
		if Net.lab == "lava_float":
			_spawn_my_bots(3)
		elif Net.lab == "lava_hang":
			_spawn_my_bots(5)
		elif Net.lab == "lava_touch":
			_spawn_my_bots(3)
		elif Net.lab == "lava_events":
			_spawn_my_bots(3)
		elif Net.lab.begins_with("lava_match"):
			_spawn_my_bots(7)
	if Net.lab.begins_with("lava_shot") and n == 1 and my_bots.is_empty():
		_spawn_my_bots(5)
	_clear_pieces()
	fire.clear()
	toast.clear()
	_touch.clear()
	_immune.clear()
	_said.clear()
	last_shove.clear()
	_events_setup()
	_clock = 0.0
	lava_y = 0.0
	_hang_reset()
	last_hit.clear()
	swap_used.clear()
	_drag.clear()
	_splash_cd.clear()
	_last_perch.clear()
	_bot_tgt.clear()
	_bot_hold.clear()
	for p in players():
		_reset_player(p)
	var t := _tier(_headcount())
	speed = [1.0, 1.0, 1.1, 1.15][t]
	surges = [20.0, 31.0 + randf_range(-1.0, 1.0), 42.0 + randf_range(-1.0, 1.0), 50.0]
	if Net.lab == "lava_scale":
		_lab_scale()
		return
	if Net.lab == "lava_events":
		cat_round = 1
		power_round = 2
	if Net.lab == "lava_float":
		round_time = 999.0
		_lab_float_setup()
	elif Net.lab == "lava_touch" or Net.lab == "lava_hang":
		round_time = 999.0
	else:
		var want: int = [8, 12, 16, 20][t]
		var lay: Array = LAYOUT[room]
		for i in mini(want, lay.size()):
			var L: Array = lay[i]
			_spawn_piece(L[0], Vector3(L[1], L[4], L[2]), L[3])
	game.announce("ROUND %d: %s" % [n, ROOM_NAMES[room]], true)
	_send_state()


func _reset_player(p) -> void:
	if p.collision_layer == LURK_LAYER:
		_unlurk(p)
	p.eliminated = false
	p.gravity_scale = 1.0


func _clear_pieces() -> void:
	for pc in pieces:
		if is_instance_valid(pc.e) and not pc.e.dead:
			game.despawn(pc.e.eid)
	pieces.clear()


func _spawn_piece(kind: String, lp: Vector3, yaw: float):
	var d: Dictionary = KINDS[kind]
	var s: Vector3 = d.size
	var pos := _rc() + Vector3(lp.x, s.y * 0.5 + 0.02 + lp.y, lp.z)
	var data := {"parts": [{"size": s, "color": d.get("color", WOOD)}], "mass": d.mass, "fragility": 0.0,
		"friction": 0.9, "damp": 0.1, "adamp": 0.6, "bounce": 0.0}
	if d.has("model"):
		data["model"] = d.model
	if d.has("parts"):
		data.parts.append_array(d.parts)
	if d.has("status"):
		data["status"] = d.status
	if not d.get("grab", false):
		data["nograb"] = true
	if d.has("burn"):
		data["fx"] = "ground"
		data["fx_at"] = Vector3(0, s.y * 0.5, 0)
		data["status"] = ["", "smoking", "ON FIRE!"]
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
		"burn": float(d.get("burn", 0.0)), "wet": false, "tipped": false, "wet_t": -1.0}
	pieces.append(pc)
	return pc


func server_tick(dt: float) -> void:
	_bt += dt
	for pid in my_bots:
		game.inputs[pid] = bot_input(pid, _bt) if Net.lab.begins_with("lava_match") else {"m": Vector2.ZERO, "b": 0}
	if Net.lab.begins_with("lava_match"):
		game.inputs[1] = bot_input(1, _bt)
	super.server_tick(dt)
	if phase == "post":
		_lurk_tick(dt)   # lurkers keep swimming while the result shows
	_pieces_tick(dt)
	_send_t -= dt
	if _send_t <= 0.0:
		_send_state()


func _design_t() -> float:
	return _clock * LAVA_SECS / maxf(round_time, 1.0) * speed if round_time < 900.0 else _clock


## The lava level at design-time t (seconds into a 65 s round).
func lava_at(t: float) -> float:
	if t < GRACE_END:
		return START_Y
	var y := START_Y + 0.3 * clampf((t - GRACE_END) / 14.0, 0.0, 1.0)
	if t > 20.0:
		y += CREEP * (minf(t, BOIL_AT) - 20.0)
	for st in surges:
		y += SURGE_RISE * smoothstep(float(st), float(st) + 3.0, t)
	if t > BOIL_AT:
		y += BOIL * (t - BOIL_AT)
	return minf(y, 3.1)


func surging() -> bool:
	var t := _design_t()
	for st in surges:
		if t > float(st) - 2.0 and t < float(st) + 3.0:
			return true
	return false


func round_tick(dt: float) -> void:
	_clock += dt
	_fell_now.clear()
	if Net.lab == "lava_float":
		_lab_float_tick()
		return
	if Net.lab == "lava_hang":
		lava_y = 0.0
		_lab_hang_tick()
		_fan_tick(dt)
		_hang_tick(dt)
		return
	if Net.lab == "lava_events":
		_lab_events_tick()
	if Net.lab == "lava_touch":
		_lab_touch_tick(dt)
	elif Net.lab.begins_with("lava_shot"):
		lava_y = minf(_clock * 0.5, 0.7)   # screenshots: pinned at 0.7 m, nobody gets toasted
		return
	else:
		lava_y = lava_at(_design_t())
		_events_tick(dt)
	_fan_tick(dt)
	_hang_tick(dt)
	_lurk_tick(dt)
	_touch_tick(dt)
	if Net.lab == "lava_touch":
		return
	_bounds_tick()
	if OS.has_environment("LAVA_DEBUG") and fmod(_clock, 2.0) < dt:
		var parts: Array = []
		for p in players():
			if toast.has(p.peer_id):
				continue
			var g = p._ground()
			var tg: Array = _bot_tgt.get(p.peer_id, [Vector3.ZERO])
			parts.append("%s f%.2f %s tg(%.1f,%.1f,%.1f)%s" % [p.pname.substr(0, 4), p.global_position.y - 0.85, (g.get("pname") if g != null and g.get("pname") else ("-" if g == null else "S")), (tg[0] as Vector3).x - _rc().x, (tg[0] as Vector3).y, (tg[0] as Vector3).z, "F" if fire.has(p.peer_id) else ""])
		print("t%.0f lava %.2f | %s" % [_clock, lava_y, " | ".join(PackedStringArray(parts))])
	var alive := alive_ids()
	var n := players().size()
	if n >= 2 and alive.size() <= 1:
		_round_lens.append(snappedf(_clock, 0.1))
		end_round(alive if not alive.is_empty() else _fell_now.duplicate())
	elif n == 1 and alive.is_empty():
		_round_lens.append(snappedf(_clock, 0.1))
		end_round([])


func _events_tick(dt: float) -> void:
	_events_more(dt)
	var t := _design_t()
	if t >= 0.0 and not _said.has("lava"):
		_said["lava"] = true
		game.announce("THE FLOOR IS LAVA!", true)
	if t >= 2.5 and not _said.has("up"):
		_said["up"] = true
		game.announce("GET UP!", true)
	if surging() and not _said.has("surge"):
		_said["surge"] = true
		game.announce("SURGE! The lava is rising", false)
	if t >= BOIL_AT and not _said.has("boil"):
		_said["boil"] = true
		game.announce("BOIL-OVER!", true)


# ------------------------------------------------------------------ events and room gimmicks (server)

const BURP_FROM := 15.0
const BURP_EVERY := 10.0
const POWER_AT := 30.0
const POWER_T := 6.0
const SHOCK_AT := 40.0
const CAT_AT := 12.0
const LEAK_AT := 45.0

var _burp_next := BURP_FROM
var _burp: Dictionary = {}    # {"pc", "t", "fx"} while a burp is telegraphed
var power := 0                # 0 lights on, 1 flickering, 2 dark (synced)
var _power_t := -1.0
var power_round := 2
var cat_round := 1
var _shock_at := SHOCK_AT
var cat_pc = null
var _cat_holder := 0
var saved_cat := {}           # pid -> cats saved (match)
var threw_cat := {}           # pid -> cats thrown
var high_t := {}              # pid -> seconds above 2 m (match)
var _spin_t := 0.0


func _events_setup() -> void:
	_burp_next = BURP_FROM + randf_range(0.0, 2.0)
	_burp = {}
	power = 0
	_power_t = -1.0
	_shock_at = SHOCK_AT + randf_range(-3.0, 3.0)
	cat_pc = null
	_cat_holder = 0
	if round_n == 1:
		power_round = 2 + randi() % 2
		cat_round = 1 + randi() % 2


func _events_more(dt: float) -> void:
	var t := _design_t()
	# LAVA BURP: a ring of bubbles under a raft for 1.5 s, then a geyser throws it (and its riders) up.
	if t >= _burp_next and _burp.is_empty():
		_burp_next = t + BURP_EVERY + randf_range(-2.0, 2.0)
		var opts: Array = []
		for pc in pieces:
			if not pc.sink and pc.wet and is_instance_valid(pc.e) and not pc.e.dead and pc != cat_pc:
				opts.append(pc)
		if not opts.is_empty():
			_burp = {"pc": opts[randi() % opts.size()], "t": 1.5, "fx": 0.0}
	if not _burp.is_empty():
		var pc: Dictionary = _burp.pc
		_burp.t = float(_burp.t) - dt
		_burp.fx = float(_burp.fx) - dt
		if not is_instance_valid(pc.e) or pc.e.dead:
			_burp = {}
		elif float(_burp.t) <= 0.0:
			_launch(pc.e, 7.0)
			game.fx("fire", Vector3(pc.e.global_position.x, lava_y + 0.2, pc.e.global_position.z), 2.0)
			if not _said.has("burp"):
				_said["burp"] = true
				game.announce("LAVA BURP!", false)
			_burp = {}
		elif float(_burp.fx) <= 0.0:
			_burp.fx = 0.3
			var e = pc.e
			for k in 3:
				var a := randf() * TAU
				game.fx("steam", Vector3(e.global_position.x + cos(a) * 0.9, lava_y + 0.05, e.global_position.z + sin(a) * 0.9), 0.7)
	# POWER CUT (round 2 or 3): the lights flicker twice, then 6 s lit only by the lava.
	if round_n == power_round and t >= POWER_AT and _power_t < 0.0 and not _said.has("power"):
		_said["power"] = true
		_power_t = 0.0
		game.announce("POWER CUT!", true)
	if _power_t >= 0.0:
		_power_t += dt
		power = 1 if _power_t < 0.9 else (2 if _power_t < 0.9 + POWER_T else 0)
		if _power_t >= 0.9 + POWER_T:
			_power_t = -1.0
			power = 0
	# AFTERSHOCK: everything floating lurches one way; tall things fall.
	if t >= _shock_at and not _said.has("shock"):
		_said["shock"] = true
		game.announce("AFTERSHOCK!", false)
		var a := randf() * TAU
		var dir := Vector3(cos(a), 0, sin(a))
		for pc in pieces:
			if pc.sink or not pc.wet or not is_instance_valid(pc.e):
				continue
			pc.e.apply_central_impulse(dir * 2.2 * pc.e.mass)
			pc.e.apply_torque_impulse(dir.cross(Vector3.UP) * pc.e.mass * (1.5 if KINDS[pc.k].get("tall", false) else 0.4))
	# CAT ON A CUSHION (round 1 or 2)
	if round_n == cat_round and t >= CAT_AT and not _said.has("cat") and room < 2:
		_said["cat"] = true
		_spawn_cat()
	_cat_tick(dt)
	_room_events(dt, t)
	for p in players():
		if not toast.has(p.peer_id) and p.global_position.y - 0.85 > 2.0:
			high_t[p.peer_id] = high_t.get(p.peer_id, 0.0) + dt


## Throw a piece (and everyone standing on it) up out of the lava.
func _launch(e, vy: float) -> void:
	e.apply_central_impulse(Vector3.UP * vy * e.mass)
	for q in players():
		if not toast.has(q.peer_id) and (q._ground() == e or Vector2(q.global_position.x - e.global_position.x, q.global_position.z - e.global_position.z).length() < 0.8 and q.global_position.y > e.global_position.y):
			q.linear_velocity = Vector3(q.linear_velocity.x, vy + 0.8, q.linear_velocity.z)
			q.last_v = q.linear_velocity


func _room_events(dt: float, t: float) -> void:
	_spin_t -= dt
	for pc in pieces:
		var e = pc.e
		if not is_instance_valid(e) or e.dead:
			continue
		var d: Dictionary = KINDS[pc.k]
		var base: float = e.global_position.y - pc.s.y * 0.5
		# kitchen: the stove's burners come on at 0:20 (standing on it = a touch)
		if d.get("hot", false) and t >= 20.0 and e.state == 0:
			e.state = 1
			_said["stove"] = true
			game.fx("fire", e.global_position + Vector3.UP * pc.s.y * 0.5, 0.8)
			game.announce("The stove's burners came on!", false)
		# kitchen: the fridge door flies open once the lava is at it: a second ledge, halfway up
		if pc.k == "fridge" and not pc.get("door", false) and lava_y > base + 0.3:
			pc["door"] = true
			_said["door"] = true
			var at: Vector3 = e.global_position - _rc()
			_spawn_piece("fdoor", Vector3(at.x, at.y + 0.2, at.z + pc.s.z * 0.5 + KINDS.fdoor.size.z * 0.5 + 0.02), 0.0)
			game.fx("poof", e.global_position + Vector3(0, 0.3, 0.5), 0.6)
			game.announce("The fridge door flew open!", false)
		# laundry: the washer's spin cycle shakes its riders off
		if d.get("spin", false) and lava_y > base + 0.45 and lava_y < base + pc.s.y:
			e.state = 1
			if not _said.has("spin"):
				_said["spin"] = true
				game.announce("SPIN CYCLE! The washer is shaking", false)
			if _spin_t <= 0.0:
				for q in players():
					if not toast.has(q.peer_id) and q._ground() == e:
						var a := randf() * TAU
						q.apply_central_impulse(Vector3(cos(a) * 3.5, 1.5, sin(a) * 3.5) * q.mass)
						q.knock(0.3)
		# bathroom: the toilet burps once
		if d.get("burp", false) and not pc.get("burped", false) and lava_y > base + 0.3:
			pc["burped"] = true
			_said["toilet"] = true
			for q in players():
				if not toast.has(q.peer_id) and Vector2(q.global_position.x - e.global_position.x, q.global_position.z - e.global_position.z).length() < 1.3:
					q.linear_velocity = Vector3(q.linear_velocity.x, 8.5, q.linear_velocity.z)
					q.last_v = q.linear_velocity
			game.fx("fire", e.global_position + Vector3.UP * pc.s.y * 0.5, 2.2)
			game.announce("The toilet did a LAVA BURP!", false)
		# bathroom: the tub springs a leak at 0:45 and slowly goes under
		if pc.k == "tub" and t >= LEAK_AT:
			if not _said.has("leak"):
				_said["leak"] = true
				game.announce("The tub sprang a leak!", false)
			pc.lift = maxf(float(pc.lift) - 25.0 * dt, 110.0)
	if _spin_t <= 0.0:
		_spin_t = 0.35


func _spawn_cat() -> void:
	var at := Vector3(0.0, 0.0, -1.0) if room == 0 else Vector3(-2.2, 0.0, 1.8)
	var cush = _spawn_piece("cushion", at, 0.0)
	cat_pc = _spawn_piece("cat", at + Vector3(0, KINDS.cushion.size.y + 0.05, 0), randf() * 360.0)
	game.fx("poof", cush.e.global_position, 0.8)
	game.announce("Meow? A CAT on a cushion! Carry it up high", true)


func _cat_tick(_dt: float) -> void:
	if cat_pc == null or not is_instance_valid(cat_pc.e) or cat_pc.e.dead:
		_cat_holder = 0
		return
	var cat = cat_pc.e
	var holder := 0
	for q in players():
		if q.grab_target == cat and not toast.has(q.peer_id):
			holder = q.peer_id
	if holder == 0 and _cat_holder != 0 and cat.linear_velocity.length() > 5.0:
		threw_cat[_cat_holder] = threw_cat.get(_cat_holder, 0) + 1
		game.announce("%s THREW THE CAT!" % pname_of(_cat_holder).to_upper(), false)
	_cat_holder = holder


## At the end of a round, whoever is dry and holding the cat saved it.
func _cat_round_end() -> void:
	if _cat_holder != 0 and not toast.has(_cat_holder):
		saved_cat[_cat_holder] = saved_cat.get(_cat_holder, 0) + 1
		game.announce("%s saved the cat!" % pname_of(_cat_holder), false)
		_cat_holder = 0


func end_round(winners: Array) -> void:
	if phase == "play":
		_cat_round_end()
	super(winners)


# ------------------------------------------------------------------ power cut + the room lit from below (client)

var _lights := {}     # DirectionalLight3D -> its own energy
var _amb := -1.0


func _power_vis(dt: float) -> void:
	var pw := int(_cl.get("pw", 0))
	var tm := Time.get_ticks_msec() * 0.001
	var k := 1.0 - clampf(_cl_y / 2.6, 0.0, 1.0) * 0.4      # the room gets darker as the lava rises
	if pw == 1:
		k *= 0.15 if fmod(tm, 0.45) < 0.2 else 1.0
	elif pw == 2:
		k *= 0.08
	if _lights.is_empty():
		for l in get_tree().root.find_children("*", "DirectionalLight3D", true, false):
			_lights[l] = l.light_energy
	for l in _lights.keys():
		if is_instance_valid(l):
			l.light_energy = lerpf(l.light_energy, float(_lights[l]) * k, 1.0 - exp(-10.0 * dt))
	var env := _env()
	if env != null:
		if _amb < 0.0:
			_amb = env.ambient_light_energy
		env.ambient_light_energy = _amb * (0.25 + 0.75 * k)
	if _lava_light != null:
		_lava_light.light_energy *= 1.0 + (1.0 - k) * 1.5


func _env() -> Environment:
	var w := get_viewport().find_world_3d() if get_viewport() != null else null
	if w != null and w.environment != null:
		return w.environment
	for we in get_tree().root.find_children("*", "WorldEnvironment", true, false):
		return we.environment
	return null


func _power_restore() -> void:
	for l in _lights.keys():
		if is_instance_valid(l):
			l.light_energy = _lights[l]
	_lights.clear()
	var env := _env() if is_inside_tree() else null
	if env != null and _amb >= 0.0:
		env.ambient_light_energy = _amb
	_amb = -1.0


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
		if pc.burn > 0.0:
			_burn_tick(pc, dt)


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
				# tall things fall over once the lava has them (not always the same way)
				var side := Vector3(randf_range(-1, 1), 0, randf_range(-1, 1)).normalized()
				e.apply_torque_impulse(side * e.mass * 1.2)
		var off := Vector3(com.x - _rc().x, 0, com.z)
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
	# no burning in the grace; ankle-deep lava (under 0.2 m) only chars it slowly
	if pc.wet and (_design_t() >= GRACE_END or Net.lab == "lava_float"):
		pc.b = minf(1.0, pc.b + dt / pc.burn * (0.25 if lava_y < 0.2 else 1.0))
	if pc.b <= 0.0:
		return
	e.health = clampf(0.2 + pc.b * 0.8, 0.0, 1.0)
	e.state = 1 if pc.b < 0.6 else 2
	if pc.b >= 1.0:
		game.fx("fire", e.global_position, 1.0)
		e._shatter()


func burning(e) -> bool:
	for pc in pieces:
		if pc.e == e:
			return pc.b >= 0.35
	return false


func _piece_of(e):
	for pc in pieces:
		if pc.e == e:
			return pc
	return null


## Top of a piece's hull in the world (works when it has tipped over).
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
		# the hull's widest flat axis in the world, and its two shortest flat extents
		var ext := [Vector3(b.x.x, 0, b.x.z) * s.x, Vector3(b.y.x, 0, b.y.z) * s.y, Vector3(b.z.x, 0, b.z.z) * s.z]
		ext.sort_custom(func(u, v): return u.length() > v.length())
		var long: Vector3 = ext[0]
		var r := clampf(ext[1].length() * 0.5, 0.2, 1.0)
		if ext[1].length() < 0.4:
			continue   # a lamp standing up is not somewhere to stand
		var top := Vector3(e.global_position.x, top_of_piece(pc), e.global_position.z)
		_add_perch(out, top, long, r, pc)
	for L in LEDGES[room]:
		var c: Vector3 = _rc() + L[0] + Vector3(0, L[1].y * 0.5, 0)
		var long := Vector3(L[1].x, 0, 0) if L[1].x >= L[1].z else Vector3(0, 0, L[1].z)
		_add_perch(out, c, long, minf(L[1].x, L[1].z) * 0.5, null)
	return out


## Long things (the sofa, shelves) become a row of perch nodes about 1 m apart.
func _add_perch(out: Array, top: Vector3, long: Vector3, r: float, pc) -> void:
	var ln := long.length()
	var n := maxi(1, int(round(ln / 1.0)))
	for k in n:
		var f := (k + 0.5) / n - 0.5
		out.append({"p": top + long * f * (ln - 0.4) / maxf(ln, 0.01), "r": r, "pc": pc})


# ------------------------------------------------------------------ touching the lava (server)

func alive_ids() -> Array:
	var ids: Array = []
	for p in players():
		if not toast.has(p.peer_id):
			ids.append(p.peer_id)
	return ids


func _touch_tick(dt: float) -> void:
	var live := _design_t() >= GRACE_END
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
				if pc != null and (pc.b >= 0.6 or KINDS[pc.k].get("hot", false) and _said.has("stove")):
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
	var g = p._ground()
	var lp: Vector3 = p.global_position - _rc()
	print("  %s %s t%.1f at (%.1f,%.2f,%.1f) lava %.2f on %s tgt %s" % [what, p.pname, _clock, lp.x, lp.y - 0.85, lp.z, lava_y,
		(str(g.get("pname")) if g != null and g.get("pname") != null else ("air" if g == null else "static")), str(_bot_tgt.get(p.peer_id, [Vector3.ZERO])[0] - _rc())])


func _hotfoot(p) -> void:
	_dbg_touch(p, "HOT")
	var pid: int = p.peer_id
	fire[pid] = true
	_immune[pid] = IMMUNE
	hotfoots[pid] = hotfoots.get(pid, 0) + 1
	# Pop up, a bit toward the nearest perch that's still dry.
	var pos: Vector3 = p.global_position
	var best := Vector3.ZERO
	var bd := 5.0
	for q in perches():
		var tp: Vector3 = q.p
		if tp.y < lava_y + 0.3 or tp.y > pos.y + 1.6:
			continue
		var d := Vector2(tp.x - pos.x, tp.z - pos.z).length()
		if d < bd:
			bd = d
			best = Vector3(tp.x - pos.x, 0, tp.z - pos.z)
	var side := best.normalized() * clampf(best.length() * 1.6, 0.0, 3.2)
	p.linear_velocity = Vector3(side.x, 6.5, side.z)
	p.last_v = p.linear_velocity
	game.fx("fire", pos + Vector3.DOWN * 0.6, 0.8)
	game.announce("OW! %s's pants are on fire!" % pname_of(pid))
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
	if hang.has(pid):
		_unhang(p, "toast")
	if lurker_did != 0:
		lurker_toasts[lurker_did] = lurker_toasts.get(lurker_did, 0) + 1
	if swapped == 0:
		_fell_now.append(pid)
	_toasts_total += 1
	if toast.size() == 1 and players().size() >= 3:
		first_in[pid] = first_in.get(pid, 0) + 1
	var by := ""
	if lurker_did != 0:
		by = " (dragged in by %s)" % pname_of(lurker_did)
	var sh: Array = last_shove.get(pid, [0, -100.0])
	if lurker_did == 0 and _clock - float(sh[1]) < 3.0 and int(sh[0]) != pid and int(sh[0]) != 0 and not toast.has(int(sh[0])):
		pushed_in[int(sh[0])] = pushed_in.get(int(sh[0]), 0) + 1
		by = " (thanks to %s)" % pname_of(int(sh[0]))
	game.fx("poof", p.global_position, 1.2)
	game.fx("steam", p.global_position, 1.0)
	var left := alive_ids().size()
	if swapped == 0:
		game.announce("%s is %s%s%s" % [pname_of(pid), how, by, ("  ·  %d dry" % left) if left > 1 else ""], left <= 2)
	_to_lurker(p)
	_send_state()


## Labs: park someone outside, out of the way.
func _to_bench(p) -> void:
	respawn(p, _rc() + Vector3(randf_range(-5.0, 5.0), 1.2, BENCH_Z))


## Out players become LAVA LURKERS: they swim in the lava (chest under, head out), no gravity, and only
## collide with furniture (their own physics layer), so swimming into a raft shoves it.
func _to_lurker(p, at = null) -> void:
	var pos: Vector3 = at if at != null else p.global_position
	var lp := pos - _rc()
	lp.x = clampf(lp.x, -HX + 0.5, HX - 0.5)
	lp.z = clampf(lp.z, -HZ + 0.5, HZ - 0.5)
	respawn(p, _rc() + Vector3(lp.x, lava_y - LURK_DEPTH, lp.z))
	p.eliminated = true
	p.gravity_scale = 0.0
	p.collision_layer = LURK_LAYER
	p.collision_mask = FURN_LAYER
	p.set_meta("nograb", true)
	if p.grab_target != null:
		p._release()
	_drag.erase(p.peer_id)


## Back to a normal body (a swap, or the next round).
func _unlurk(p) -> void:
	p.gravity_scale = 1.0
	p.collision_layer = 1
	p.collision_mask = 3
	p.remove_meta("nograb")
	p.eliminated = false
	p.grab_lock = false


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
		p.grab_lock = true            # no normal grabbing from the lava...
		p.slap_cd = maxf(p.slap_cd, 0.5)   # ...or slapping: {grab} drags, {slap} splashes
		if p.grab_target != null:
			p._release()
		var pos: Vector3 = p.global_position
		var lp := pos - _rc()
		var want := Vector3(m.x, 0, m.y).limit_length(1.0) * LURK_SPEED
		if absf(lp.x) > HX - 0.4:
			want.x = -signf(lp.x) * 2.0
		if absf(lp.z) > HZ - 0.4:
			want.z = -signf(lp.z) * 2.0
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


## The floating piece right above a lurker (within reach of its hull), or null.
func _drag_target(p):
	var pos: Vector3 = p.global_position
	var best = null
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
			best = pc
	return best


## Pull down on the corner of the piece nearest the lurker (and slow its drift). Everyone on it gets the blame.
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


## {slap} as a lurker: lob a blob of lava at the living player closest to where you aim. It shoves, it doesn't burn.
func lurker_splash(p, aim: Vector3) -> void:
	var pid: int = p.peer_id
	_splash_cd[pid] = SPLASH_CD * _cd_scale()
	var from: Vector3 = p.global_position + Vector3.UP * (LURK_DEPTH + 0.7)
	var af: Vector3 = Vector3(aim.x, 0, aim.z).normalized() if Vector2(aim.x, aim.z).length() > 0.05 else p.aim_flat
	var best = null
	var bs := 1e9
	for q in players():
		if toast.has(q.peer_id):
			continue
		var to: Vector3 = q.global_position - from
		var flat := Vector3(to.x, 0, to.z)
		if flat.length() > 11.0 or flat.length() < 0.3:
			continue
		var ang := af.angle_to(flat.normalized())
		if ang > deg_to_rad(65.0):
			continue
		var sc := ang * 3.0 + flat.length() * 0.1
		if sc < bs:
			bs = sc
			best = q
	var vel := af * 7.0 + Vector3.UP * 4.0
	if best != null:
		var to: Vector3 = best.global_position + Vector3.UP * 0.2 - from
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
	# a bit more shove than a pie: about 4 m/s toward the edge
	var v: Vector3 = prop.last_v
	body.apply_central_impulse(Vector3(v.x, 0, v.z).normalized() * 2.0 * body.mass)
	last_hit[body.peer_id] = [by, _clock]
	if hang.has(body.peer_id):
		_unhang(body, "splash")
	splash_hits[by] = splash_hits.get(by, 0) + 1


## Where each living player last stood high and dry (a swapped-out lurker climbs out there).
func _last_perch_tick(p) -> void:
	var g = p._ground()
	if g != null and p.global_position.y - 0.85 > lava_y + 0.15:
		_last_perch[p.peer_id] = p.global_position


## SWAP: the lurker whose drag or splash was the last thing to touch `victim` (within 3 s) climbs out at the
## victim's last perch with their pants on fire, and the victim goes in. Once per lurker per round, not in the
## last 10 s. Returns the lurker's pid (0 = no swap).
func _try_swap(victim) -> int:
	var vid: int = victim.peer_id
	var lh: Array = last_hit.get(vid, [0, -100.0])
	var by := int(lh[0])
	if by == 0 or by == vid or _clock - float(lh[1]) > SWAP_WINDOW or not toast.has(by) or swap_used.has(by):
		return 0
	if _design_t() > LAVA_SECS - 10.0 and Net.lab != "lava_touch":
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
	game.announce("%s PULLED %s IN AND CLIMBED OUT!" % [pname_of(by).to_upper(), pname_of(vid).to_upper()], true)
	return by


func _dry_spot_near(at: Vector3) -> Vector3:
	var best := at
	var bd := 1e9
	for q in perches():
		var tp: Vector3 = q.p
		if tp.y < lava_y + 0.3:
			continue
		var d := Vector2(tp.x - at.x, tp.z - at.z).length() - tp.y * 0.5
		if d < bd:
			bd = d
			best = tp + Vector3.UP * 0.9
	return best


## Lurker bots: swim under the most crowded raft and drag it; splash the nearest living player on cooldown.
func _lurker_bot(p, pid: int, t: float) -> Dictionary:
	var pos: Vector3 = p.global_position
	var best = null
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
			best = pc
	var to := Vector3.ZERO
	if best != null:
		to = best.e.global_position - pos
		to.y = 0.0
	var mv := to.normalized() if to.length() > 0.4 else Vector3(sin(t + pid), 0, cos(t * 0.7 + pid)) * 0.3
	var b := 2 if to.length() < 1.2 and best != null else 0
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
	for p in players():
		var pid: int = p.peer_id
		var pos: Vector3 = p.global_position
		var lp := pos - _rc()
		_max_y = maxf(_max_y, pos.y)
		if toast.has(pid):
			continue
		if pos.y > CEIL + 0.6:
			_wall_bad += 1
			respawn(p, _dry_spot_near(pos))   # never stand on the roof
		if absf(lp.x) > HX + 0.4 or absf(lp.z) > HZ + 0.4 or pos.y < -1.0:
			_toast(p, "out of the house")


func timeout_winners() -> Array:
	_round_lens.append(snappedf(_clock, 0.1))
	_timeouts.append(alive_ids().size())
	var dry := alive_ids()
	if Net.lab == "lava_events":
		return []   # (so all three rooms get played)
	if dry.size() > 1 and dry.has(_cat_holder):
		game.announce("%s has the cat: the tie is theirs" % pname_of(_cat_holder), false)
		return [_cat_holder]   # the cat breaks ties
	return dry   # everyone still dry shares the round


func on_player_fell(p) -> void:
	if phase == "play" and not toast.has(p.peer_id):
		_toast(p, "lost")
	elif toast.has(p.peer_id):
		_to_lurker(p, _rc())
	else:
		respawn(p, round_spawn(p.peer_id, randi() % 6) + Vector3.UP * 0.5)


func on_player_spawned(p) -> void:
	if round_n > 0 and phase == "play":
		toast[p.peer_id] = true   # joined mid-round: lurk until the next one
		_to_lurker(p, _rc())


func on_slap(a, b) -> void:
	_hang_slapped(b)
	if a != null and b != null and b.get("peer_id") != null:
		last_shove[b.peer_id] = [a.peer_id, _clock]


func voice_fx(pid: int) -> String:
	if phase in ["play", "post"] and toast.has(pid):
		return "muffled"
	if phase == "play" and fire.has(pid):
		return "panic"
	return super(pid)


# ------------------------------------------------------------------ hanging (server; the client draws it)

const HANG_T := 6.0           # grip lasts this long, then you slip (touching a perch resets it)
const HANG_REACH := 0.9       # hands this close to a grip point = you latch (holding {grab})
const HAND_UP := 0.95         # hands above the body centre when hanging
const FAN_C := Vector3(0.0, 3.15, -0.5)
const FAN_R := 1.15
const FAN_LOW := 0.7          # rad/s
const FAN_HIGH := 7.0
const FAN_HIGH_T := 6.0
const SWITCH := Vector3(-HX + 0.08, 1.3, 3.2)

var hang := {}                # pid -> {"i": def index, "t": seconds}
var grip := {}                # pid -> grip seconds left
var fan_ang := 0.0
var fan_spd := FAN_LOW
var fan_high_t := 0.0
var _fan_by := 0
var fan_club := {}            # pid -> people flung by their fan switch
var rail_x := {}              # def index -> where the sliding anchor is (room-local x)
var _prev_b := {}


## Hang points per room: k fan (a blade tip), rope (a fixed anchor), rail (an anchor that slides along x).
static func hang_defs(r: int) -> Array:
	match r:
		0:
			var out: Array = []
			for i in 4:
				out.append({"k": "fan", "i": i, "L": 0.35})
			out.append({"k": "rope", "a": Vector3(1.9, 3.05, -4.6), "L": 0.9})
			out.append({"k": "rope", "a": Vector3(4.1, 3.05, -4.6), "L": 0.9})
			return out
		1:
			return [{"k": "rope", "a": Vector3(-0.6, 3.35, 0.0), "L": 1.0}, {"k": "rope", "a": Vector3(0.6, 3.35, 0.0), "L": 1.0}]
		2:
			return [{"k": "rail", "a": Vector3(4.2, 3.2, -3.7), "L": 0.9, "x0": 2.3, "x1": 6.2}]
	return []


## Where hang point i's anchor is now (world). ang = fan angle, rx = rail positions.
func anchor_of(r: int, i: int, ang: float, rx: Dictionary) -> Vector3:
	var d: Dictionary = hang_defs(r)[i]
	var c := _rc(r)
	match str(d.k):
		"fan":
			var a := ang + int(d.i) * TAU / 4.0
			return c + FAN_C + Vector3(cos(a) * FAN_R, 0, sin(a) * FAN_R)
		"rail":
			var a: Vector3 = d.a
			return c + Vector3(float(rx.get(i, a.x)), a.y, a.z)
	return c + (d.a as Vector3)


func _hang_reset() -> void:
	for pid in hang.keys():
		var p = game.players_by_peer.get(pid)
		if p != null and is_instance_valid(p):
			p.gravity_scale = 1.0
	hang.clear()
	grip.clear()
	rail_x.clear()
	fan_spd = FAN_LOW
	fan_high_t = 0.0


func _fan_tick(dt: float) -> void:
	if room != 0:
		return
	fan_high_t = maxf(0.0, fan_high_t - dt)
	var want := FAN_HIGH if fan_high_t > 0.0 else FAN_LOW
	fan_spd = move_toward(fan_spd, want, (5.0 if want > fan_spd else 2.5) * dt)
	fan_ang = fmod(fan_ang + fan_spd * dt, TAU)
	if fan_spd > 3.5:
		for pid in hang.keys():
			var d: Dictionary = hang_defs(room)[int(hang[pid].i)]
			if d.k != "fan":
				continue
			var p = game.players_by_peer.get(pid)
			if p == null:
				continue
			var a := anchor_of(room, int(hang[pid].i), fan_ang, rail_x)
			var out := (a - (_rc() + FAN_C)).normalized()
			var tang := out.cross(Vector3.UP)
			_unhang(p, "fan", tang * fan_spd * FAN_R + out * 2.5 + Vector3.UP * 2.0)
			if _fan_by != 0 and _fan_by != pid:
				fan_club[_fan_by] = fan_club.get(_fan_by, 0) + 1
				last_shove[pid] = [_fan_by, _clock]


func fan_switch(by: int) -> void:
	if room != 0 or fan_high_t > 0.0:
		return
	fan_high_t = FAN_HIGH_T
	_fan_by = by
	game.fx("poof", _rc() + SWITCH, 0.4)
	game.announce("%s turned the fan on HIGH!" % pname_of(by), not _said.has("fan"))
	_said["fan"] = true


func _hang_tick(dt: float) -> void:
	var defs := hang_defs(room)
	for p in players():
		var pid: int = p.peer_id
		var b: int = int(game.inputs.get(pid, {}).get("b", 0))
		var pressed := b & ~int(_prev_b.get(pid, 0))
		_prev_b[pid] = b
		if toast.has(pid):
			continue
		if room == 0 and (pressed & 8) and p.global_position.distance_to(_rc() + SWITCH) < 1.6:
			fan_switch(pid)
		if hang.has(pid):
			_hang_step(p, dt, b, defs)
			continue
		if p._ground() != null:
			grip[pid] = HANG_T
		if not (b & 2) or p.knocked > 0.0 or float(grip.get(pid, HANG_T)) < 0.5:
			continue
		var hand: Vector3 = p.global_position + Vector3.UP * HAND_UP
		for i in defs.size():
			if _taken(i):
				continue
			if defs[i].k == "fan" and fan_spd > 2.0:
				continue
			var g := anchor_of(room, i, fan_ang, rail_x) + Vector3.DOWN * float(defs[i].L)
			if hand.distance_to(g) < HANG_REACH:
				latch(p, i)
				break


func _taken(i: int) -> bool:
	for pid in hang:
		if int(hang[pid].i) == i:
			return true
	return false


func latch(p, i: int) -> void:
	var pid: int = p.peer_id
	if p.grab_target != null:
		p._release()
	p.grab_lock = true
	hang[pid] = {"i": i, "t": 0.0}
	if not grip.has(pid):
		grip[pid] = HANG_T
	_send_state()


var _unhung := {}   # pid -> [why, speed, clock] (labs)


func _unhang(p, why: String, vel = null) -> void:
	var pid: int = p.peer_id
	_unhung[pid] = [why, (vel as Vector3).length() if vel != null else p.linear_velocity.length(), _clock]
	hang.erase(pid)
	p.gravity_scale = 1.0
	if vel != null:
		p.linear_velocity = vel
		p.last_v = vel
	_send_state()


func _hang_step(p, dt: float, b: int, defs: Array) -> void:
	var pid: int = p.peer_id
	var h: Dictionary = hang[pid]
	var i := int(h.i)
	h.t = float(h.t) + dt
	grip[pid] = float(grip.get(pid, HANG_T)) - dt
	if not (b & 2) or p.knocked > 0.0 or float(grip[pid]) <= 0.0:
		var v0: Vector3 = p.linear_velocity
		if not (b & 2) and float(grip[pid]) > 0.0 and v0.length() > 2.0 and defs[i].k != "fan":
			# letting go mid-swing flings you (a bit of extra oomph so a good swing crosses the room)
			v0 = v0 * 1.35 + Vector3.UP * 1.2
		_unhang(p, "slip" if float(grip[pid]) <= 0.0 else "drop", v0)
		return
	p.grab_lock = true
	var d: Dictionary = defs[i]
	var L: float = d.L
	var a := anchor_of(room, i, fan_ang, rail_x)
	var va := Vector3.ZERO
	if d.k == "fan":
		va = (a - (_rc() + FAN_C)).cross(Vector3.UP) * fan_spd
	elif d.k == "rail":
		# the curtain rings slide after you: the anchor follows your hands along the rail
		var lx: float = (p.global_position - _rc()).x
		var ax: float = float(rail_x.get(i, (d.a as Vector3).x))
		var nx := clampf(move_toward(ax, lx, 2.2 * dt), float(d.x0), float(d.x1))
		va = Vector3((nx - ax) / maxf(dt, 0.001), 0, 0)
		rail_x[i] = nx
		a = anchor_of(room, i, fan_ang, rail_x)
	var hand: Vector3 = p.global_position + Vector3.UP * HAND_UP
	var r := hand - a
	var dist := r.length()
	var v: Vector3 = p.linear_velocity
	if dist > L and dist > 0.01:
		var n := r / dist
		var rel := v - va
		var vr := rel.dot(n)
		if vr > 0.0:
			rel -= n * vr
		rel -= n * minf(dist - L, 0.5) * 10.0
		p.linear_velocity = va + rel.limit_length(6.5)
	# player.gd's air control brakes you to the stick; take most of that back, so a swing keeps swinging
	var inp: Dictionary = game.inputs.get(pid, {})
	var m: Vector2 = inp.get("m", Vector2.ZERO)
	if p._ground() == null:
		var mv := Vector3(m.x, 0, m.y)
		var hv := Vector3(p.linear_velocity.x, 0, p.linear_velocity.z)
		p.apply_central_force((hv - mv * 5.5 * 0.7) * 3.0 * p.mass)


## A slap knocks a hanging player off.
func _hang_slapped(b) -> void:
	if b != null and b.get("peer_id") != null and hang.has(b.peer_id):
		_unhang(b, "slap")


# ------------------------------------------------------------------ HUD, prompts, results

func round_lines() -> Array:
	if phase != "play":
		return []
	var t := _design_t()
	var st := "GET UP!" if t < GRACE_END else ("SURGE!" if surging() else ("BOIL-OVER!" if t > BOIL_AT else "rising"))
	return ["LAVA %.1f m (%s)" % [lava_y, st], "DRY %d of %d" % [alive_ids().size(), players().size()]]


func prompt_for(player) -> String:
	var pid: int = player.peer_id
	if pid in _cl.get("o", []):
		return "={grab} drag under    {slap} splash    swap %s" % ("used" if pid in _cl.get("sw", []) else "READY")
	var r := int(_cl.get("r", 0))
	var hh: Dictionary = _cl.get("h", {})
	for i in hh:
		if int(hh[i]) == pid:
			return "=%s{grab} let go: drop" % ("GRIP SLIPPING!    " if pid in _cl.get("lo", []) else "")
	var pos: Vector3 = player.global_position
	if r == 0 and pos.distance_to(_rc(0) + SWITCH) < 1.6 and float(_cl.get("fs", 0.0)) < 2.0:
		return "{use} fan HIGH"
	var defs := hang_defs(r)
	for i in defs.size():
		if hh.has(i) or defs[i].k == "fan" and float(_cl.get("fs", 0.0)) > 2.0:
			continue
		var g := anchor_of(r, i, _cl_fan, _cl.get("rx", {})) + Vector3.DOWN * float(defs[i].L)
		if (pos + Vector3.UP * HAND_UP).distance_to(g) < 1.7:
			return "{grab} hang"
	if pid in _cl.get("f", []):
		return "PANTS ON FIRE"
	if float(_cl.get("y", 0.0)) > 0.0 and float(_cl.get("t", 99.0)) < GRACE_END:
		return "GET UP!"
	return ""


func extra_results() -> Array:
	var lines: Array = []
	var deep := {}
	for pid in swaps:
		deep[pid] = deep.get(pid, 0) + swaps[pid] * 2
	for pid in lurker_toasts:
		deep[pid] = deep.get(pid, 0) + lurker_toasts[pid]
	award(lines, deep, "Lurker of the deep: %s (%d points of dragging people in)")
	award(lines, high_t, "Highest perch: %s (%d s above 2 m)")
	award(lines, saved_cat, "Saved the cat: %s (%d times)")
	award(lines, fan_club, "Fan club: %s (%d people flung off the fan)")
	award(lines, pushed_in, "Pushed a friend in: %s (%d toasts)", "shame")
	award(lines, threw_cat, "Threw the cat: %s (%d times)", "shame")
	award(lines, first_in, "First one in: %s (%d times)", "shame")
	award(lines, hotfoots, "Pants on fire: %s (%d hot-foots)", "shame")
	return lines


# ------------------------------------------------------------------ net: mode state (10 Hz)

func _send_state() -> void:
	_send_t = 0.1
	var d := {"y": snappedf(lava_y, 0.01), "r": room, "t": snappedf(_design_t(), 0.1) if phase == "play" else -1.0,
		"f": fire.keys(), "o": toast.keys(), "s": surging() and phase == "play",
		"fa": snappedf(fan_ang, 0.01), "fs": snappedf(fan_spd, 0.01), "rx": rail_x.duplicate()}
	var hh := {}
	var lo: Array = []
	for pid in hang:
		hh[int(hang[pid].i)] = pid
		if float(grip.get(pid, HANG_T)) < 2.0:
			lo.append(pid)
	d["h"] = hh
	d["lo"] = lo
	d["sw"] = swap_used.keys()
	d["pw"] = power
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


# ------------------------------------------------------------------ client visuals

func _process(dt: float) -> void:
	if Net.dedicated or game == null or _lava_nodes.is_empty() or _cl.is_empty():
		return
	var r := int(_cl.get("r", 0))
	var want := float(_cl.get("y", 0.0))
	_cl_y = lerpf(_cl_y, want, 1.0 - exp(-6.0 * dt)) if absf(_cl_y - want) < 1.0 else want
	for i in _lava_nodes.size():
		var mi: MeshInstance3D = _lava_nodes[i]
		mi.visible = i == r and _cl_y > 0.005
		if mi.visible:
			mi.position.y = _cl_y
	_light_tick(r)
	_power_vis(dt)
	_fan_vis_tick(dt)
	_ropes_tick(r)
	_pants_tick()
	_eyes_tick()
	_bubbles_tick(dt, r)


func _light_tick(r: int) -> void:
	if _lava_light == null:
		_lava_light = OmniLight3D.new()
		_lava_light.light_color = Color(1.0, 0.45, 0.15)
		_lava_light.omni_range = 10.0
		_lava_light.shadow_enabled = false
		add_child(_lava_light)
	_lava_light.visible = _cl_y > 0.005
	_lava_light.global_position = _rc(r) + Vector3(0, _cl_y + 0.5, 0)
	var tm := Time.get_ticks_msec() * 0.001
	_lava_light.light_energy = 1.1 + sin(tm * 7.0) * 0.12 + sin(tm * 2.3) * 0.18


func _fan_vis_tick(dt: float) -> void:
	if _fan_node == null:
		return
	var want := float(_cl.get("fa", 0.0))
	_cl_fan = fmod(_cl_fan + float(_cl.get("fs", FAN_LOW)) * dt, TAU)
	_cl_fan += wrapf(want - _cl_fan, -PI, PI) * minf(1.0, 4.0 * dt)
	_fan_node.rotation.y = -_cl_fan


## Ropes, chains and the shower curtain: from the anchor to whoever hangs on it (or hanging straight down).
func _ropes_tick(r: int) -> void:
	var defs := hang_defs(r)
	var hh: Dictionary = _cl.get("h", {})
	var rx: Dictionary = _cl.get("rx", {})
	var tm := Time.get_ticks_msec() * 0.001
	for i in defs.size():
		var d: Dictionary = defs[i]
		if d.k == "fan":
			continue
		var key := "%d:%d" % [r, i]
		if not _ropes.has(key):
			var rope := MeshInstance3D.new()
			var cm := CylinderMesh.new()
			cm.top_radius = 0.035 if d.k == "rope" else 0.02
			cm.bottom_radius = cm.top_radius
			cm.height = 1.0
			rope.mesh = cm
			rope.material_override = Build.mat(Color(0.85, 0.75, 0.5) if r == 0 else Color(0.6, 0.6, 0.62))
			rope.top_level = true
			add_child(rope)
			var hd := MeshInstance3D.new()
			var bm := BoxMesh.new()
			bm.size = Vector3(0.9, 1.5, 0.04) if d.k == "rail" else Vector3(0.22, 0.12, 0.22)
			hd.mesh = bm
			hd.material_override = Build.mat(Color(0.95, 0.95, 1.0, 0.85) if d.k == "rail" else (Color(0.8, 0.3, 0.3) if r == 0 else Color(0.35, 0.35, 0.38)))
			hd.top_level = true
			add_child(hd)
			_ropes[key] = [rope, hd]
		var a := anchor_of(r, i, _cl_fan, rx)
		var who = game.players_by_peer.get(int(hh.get(i, 0))) if hh.has(i) else null
		var end := a + Vector3(sin(tm * 0.8 + i) * 0.05, -float(d.L), 0)
		if who != null and is_instance_valid(who):
			end = Interp.drawn_pos(who) + Vector3.UP * HAND_UP
		var rope: MeshInstance3D = _ropes[key][0]
		var hd: MeshInstance3D = _ropes[key][1]
		var ln := a.distance_to(end)
		var y := (end - a) / maxf(ln, 0.01)
		var x := y.cross(Vector3.FORWARD if absf(y.z) < 0.9 else Vector3.RIGHT).normalized()
		rope.global_transform = Transform3D(Basis(x, y * ln, x.cross(y)), (a + end) * 0.5)
		if d.k == "rail":
			hd.global_transform = Transform3D(Basis(), a + Vector3(0, -0.85, 0))   # the curtain itself
		else:
			hd.global_transform = Transform3D(Basis(), end)
	for key in _ropes.keys():
		var vis := str(key).begins_with("%d:" % r)
		for n in _ropes[key]:
			n.visible = vis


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


var _eyes := {}   # pid -> Node3D (two glowing dots on a lurker's face)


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
var _was_surge := false


func _bubbles_tick(dt: float, r: int) -> void:
	if _embers == null:
		_embers = Fx.emitter({"amount": 40, "life": 2.6, "vel": [0.4, 1.2], "spread": 25.0, "grav": Vector3(0, 0.5, 0), "damp": 0.3,
			"scale": [0.04, 0.08], "blend": "add", "box": Vector3(HX - 0.3, 0.05, HZ - 0.3),
			"colors": [[0.0, Color(1, 0.85, 0.4, 0)], [0.15, Color(1, 0.7, 0.25, 1)], [0.7, Color(1, 0.35, 0.05, 0.8)], [1.0, Color(0.8, 0.15, 0, 0)]]})
		add_child(_embers)
	_embers.emitting = _cl_y > 0.005
	_embers.global_position = _rc(r) + Vector3(0, _cl_y + 0.05, 0)
	var surge: bool = _cl.get("s", false)
	if surge and not _was_surge and Audio.i != null:
		Audio.at("impact_heavy", _rc(r) + Vector3(0, _cl_y, 0), 1.6)   # the rumble before a surge
	_was_surge = surge
	if _cl_y <= 0.005:
		return
	_bub_t -= dt * (2.0 if _cl.get("s", false) else 1.0)
	if _bub_t > 0.0:
		return
	_bub_t = randf_range(0.25, 0.6)
	var at := _rc(r) + Vector3(randf_range(-HX + 0.5, HX - 0.5), _cl_y + 0.05, randf_range(-HZ + 0.5, HZ - 0.5))
	Fx.spawn(self, "fire", at, randf_range(0.25, 0.45))


func _exit_tree() -> void:
	_power_restore()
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


var _bot_tgt := {}   # pid -> [target top Vector3, until]


func bot_input(pid: int, t: float) -> Dictionary:
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p):
		return {}
	if phase == "play" and toast.has(pid):
		return _lurker_bot(p, pid, t)
	if phase not in ["play", "countdown"] or toast.has(pid):
		return {"m": Vector2(sin(t * 0.5 + pid), cos(t * 0.4 + pid)) * 0.2 if phase != "play" else Vector2.ZERO, "b": 0}
	var pos: Vector3 = p.global_position
	var feet := pos.y - 0.85
	var hb := _bot_hang_input(p, pid, t)
	if not hb.is_empty():
		return hb
	var tg: Array = _bot_tgt.get(pid, [])
	if tg.is_empty() or t > float(tg[1]) and p._ground() != null:
		tg = [_bot_pick(p, pid), t + 0.35 + _hash01(pid + t) * 0.3]
		_bot_tgt[pid] = tg
	var target: Vector3 = tg[0]
	var to := Vector3(target.x - pos.x, 0, target.z - pos.z)
	var on_it := to.length() < 0.35 and absf(target.y - feet) < 0.3
	var mv := Vector3.ZERO if on_it else to.normalized() * clampf(to.length() * 2.0, 0.35, 1.0)
	var b := 0
	var grounded = p._ground() != null
	if to.length() > 2.5 and grounded:
		b |= 16
	# jump up onto the next perch, or across the lava to it
	if grounded and not on_it and to.length() < 1.6 and (target.y > feet + 0.15 or to.length() > 0.7 and target.y > feet - 0.6):
		b |= 1
	# nowhere to go and the floor is lava: hop about
	if grounded and feet < lava_y + 0.12 and target.distance_to(pos) < 0.1 and fmod(t + pid * 0.37, 0.6) < 0.1:
		b |= 1
	var aim := mv
	# shove a neighbour on a crowded perch now and then
	if p.slap_cd <= 0.0 and _hash01(floor(t * 1.5) + pid * 1.7) < 0.25:
		var near := 0
		var who = null
		for o in players():
			if o == p or toast.has(o.peer_id):
				continue
			var d: Vector3 = o.global_position - pos
			if Vector2(d.x, d.z).length() < 1.2 and absf(d.y) < 0.6:
				near += 1
				who = o
		if who != null and phase == "play" and (near >= 2 or _hash01(floor(t * 1.5) * 0.7 + pid) < 0.12):
			var d: Vector3 = who.global_position - pos
			aim = Vector3(d.x, 0, d.z).normalized()
			b |= 4
	return {"m": Vector2(mv.x, mv.z).limit_length(1.0), "a": aim if aim.length() > 0.01 else Vector3.FORWARD, "b": b}


var _bot_hold := {}   # pid -> until when it keeps holding grab (jumping for / hanging on a grip)


## Bots hang now and then: when a grip is right above them (and their perch is getting low), jump and hold
## grab; let go after a couple of seconds, swinging toward their next perch.
func _bot_hang_input(p, pid: int, t: float) -> Dictionary:
	var pos: Vector3 = p.global_position
	var until := float(_bot_hold.get(pid, -1.0))
	var tg: Array = _bot_tgt.get(pid, [])
	var target: Vector3 = tg[0] if not tg.is_empty() else pos
	var to := Vector3(target.x - pos.x, 0, target.z - pos.z)
	var mv := to.normalized() if to.length() > 0.3 else Vector3.ZERO
	if hang.has(pid):
		if t < until and float(grip.get(pid, 0.0)) > 0.4:
			return {"m": Vector2(mv.x, mv.z), "a": mv if mv.length() > 0.1 else Vector3.FORWARD, "b": 2}
		_bot_hold.erase(pid)
		_bot_tgt.erase(pid)   # re-plan from the air
		return {"m": Vector2(mv.x, mv.z), "b": 0}
	if t < until:
		# on the way up: keep holding (and jump on the first frame)
		return {"m": Vector2.ZERO, "b": 2 | (1 if until - t > 2.2 else 0)}
	if p._ground() == null or float(grip.get(pid, HANG_T)) < 1.0:
		return {}
	var feet := pos.y - 0.85
	var low := feet - lava_y < 0.7
	if not low and _hash01(floor(t * 0.5) * 1.3 + pid) > 0.12:
		return {}
	var defs := hang_defs(room)
	var hand := pos + Vector3.UP * HAND_UP
	for i in defs.size():
		if _taken(i):
			continue
		var g := anchor_of(room, i, fan_ang, rail_x) + Vector3.DOWN * float(defs[i].L)
		var flat := Vector2(g.x - hand.x, g.z - hand.z).length()
		if flat < 0.7 and g.y - hand.y < 1.25 and g.y - hand.y > -0.4:
			_bot_hold[pid] = t + 2.3 + _hash01(pid + t) * 2.0
			return {"m": Vector2.ZERO, "b": 3}
	return {}


## Where to step next: a small search over the perch graph (a hop is at most 1.0 m up and a 1.8 m gap)
## for the best spot within 3 hops: high above the lava, not burning, sinking or crowded. Returns the next
## node on the way there (or where the bot already stands).
func _bot_pick(p, pid: int) -> Vector3:
	var pos: Vector3 = p.global_position
	var feet := pos.y - 0.85
	var P := perches()
	var n := P.size()
	var val: Array = []
	var cur := -1
	var cd := 1e9
	for i in n:
		var tp: Vector3 = P[i].p
		var sc := (tp.y - lava_y) * 2.0
		if tp.y < lava_y + 0.1:
			sc -= 8.0
		var pc = P[i].pc
		if pc != null:
			if pc.b >= 0.35:
				sc -= 4.0
			elif pc.b > 0.0:
				sc -= 1.5
			if pc.sink and pc.wet:
				sc -= 0.6
		for o in players():
			if o != p and not toast.has(o.peer_id) and Vector2(o.global_position.x - tp.x, o.global_position.z - tp.z).length() < 0.6 and absf(o.global_position.y - 0.85 - tp.y) < 0.4:
				sc -= 1.2
		sc += _hash01(pid * 3.1 + tp.x * 0.7 + tp.z * 1.3) * 0.5
		val.append(sc)
		var fd := Vector2(tp.x - pos.x, tp.z - pos.z).length()
		if absf(tp.y - feet) < 0.35 and fd < float(P[i].r) + 0.45 and fd < cd:
			cd = fd
			cur = i
	# Relax the edges 3 times. From the floor (cur = -1) anything up to 1.0 m up can be walked to.
	var cost: Array = []
	var first: Array = []
	for i in n:
		cost.append(INF)
		first.append(-1)
	if cur >= 0:
		cost[cur] = 0.0
		first[cur] = cur
	else:
		for j in n:
			var tp: Vector3 = P[j].p
			if tp.y - feet <= 1.05:
				cost[j] = Vector2(tp.x - pos.x, tp.z - pos.z).length() * 0.25
				first[j] = j
	for _round in 3:
		for i in n:
			if cost[i] == INF:
				continue
			var a: Vector3 = P[i].p
			for j in n:
				if j == i:
					continue
				var c: Vector3 = P[j].p
				if c.y - a.y > 1.0:
					continue
				var gap := Vector2(c.x - a.x, c.z - a.z).length() - float(P[i].r) - float(P[j].r)
				if gap > 1.8:
					continue
				var nc: float = cost[i] + 0.35 + maxf(gap, 0.0) * 0.3 + maxf(c.y - a.y, 0.0) * 0.2
				if nc < cost[j]:
					cost[j] = nc
					first[j] = first[i] if i != cur else j
	var best := -1
	var bs := -1e9
	for j in n:
		if cost[j] == INF:
			continue
		var sc: float = val[j] - cost[j] * 0.8 + (0.6 if j == cur else 0.0)
		if sc > bs:
			bs = sc
			best = j
	if best < 0:
		return pos
	var step: int = first[best]
	if step < 0:
		step = best
	return P[step].p


func _spawn_my_bots(k_n: int) -> void:
	for k in k_n:
		var pid := 950 + k
		var d := spawn_data(pid)
		d.merge({"peer": pid, "name": BOT_NAMES[k], "color": Color.from_hsv(fmod(k * 0.14 + 0.05, 1.0), 0.65, 0.95)})
		game.spawn("player", round_spawn(pid, k + 1), d)
		my_bots.append(pid)
	var i := 0
	for p in players():
		respawn(p, round_spawn(p.peer_id, i) + Vector3.UP * 0.5)
		i += 1


# ------------------------------------------------------------------ labs

var _lab := {}


## lava_float: one of each kind in 0.6 m of lava, no players in the way (the host waits outside).
func _lab_float_setup() -> void:
	_lab = {}
	_lab["sofa"] = _spawn_piece("sofa", Vector3(-3.0, 0, 0), 0.0)
	_lab["fridge"] = _spawn_piece("fridge", Vector3(3.0, 0, -3.0), 0.0)
	_lab["chair"] = _spawn_piece("armchair", Vector3(3.0, 0, 1.5), 0.0)
	_lab["bookcase"] = _spawn_piece("bookcase", Vector3(-3.0, 0, -3.5), 0.0)
	_lab["tub"] = _spawn_piece("tub", Vector3(0.5, 0, 2.5), 0.0)


func _lab_float_tick() -> void:
	lava_y = minf(0.6, 0.05 + _clock * 0.3)
	var host = game.players_by_peer.get(1)
	if host != null and _clock < 0.1:
		respawn(host, _rc() + Vector3(0, 1.2, BENCH_Z))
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
		var on := 0
		for pid in my_bots:
			var b = game.players_by_peer.get(pid)
			if b != null and b.global_position.y - 0.85 > lava_y + 0.05:
				on += 1
		lab_m["_dry_min"] = mini(int(lab_m.get("_dry_min", 9)), on)
	if _clock >= 9.0 and not lab_m.has("_off"):
		lab_m["_off"] = true
		for pid in my_bots:
			var b = game.players_by_peer.get(pid)
			if b != null:
				respawn(b, _rc() + Vector3(-5 + pid % 3, 1.2, BENCH_Z))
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


## lava_touch: the host stands in live lava: hot-foot (pop + pants on fire), then the second touch toasts and
## the host becomes a lurker. Then bot L (a lurker) splashes V (pants on fire) just before V's toast: they
## swap. L lands in the lava again; L's splash on W before W's toast does not swap (once per lurker).
var _lab_safe := {}


func _lab_touch_tick(_dt: float) -> void:
	var host = game.players_by_peer.get(1)
	if host == null or my_bots.size() < 3:
		return
	var L = game.players_by_peer.get(my_bots[0])
	var V = game.players_by_peer.get(my_bots[1])
	var W = game.players_by_peer.get(my_bots[2])
	if not lab_m.has("_placed"):
		lab_m["_placed"] = true
		respawn(host, _rc() + Vector3(0, 1.0, 0))
		for q in [L, V, W]:
			_to_bench(q)
			_lab_safe[q.peer_id] = true
	lava_y = START_Y
	_clock = maxf(_clock, GRACE_END + 0.01)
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
	# B: L splashes V, V is toasted, they swap
	if t > t0 + 1.0 and not lab_m.has("_b"):
		lab_m["_b"] = t
		_lab_safe.erase(L.peer_id)
		_lab_safe.erase(V.peer_id)
		_toast(L, "lab")
		_to_lurker(L, _rc() + Vector3(-3.0, 0, 0))
		respawn(V, _rc() + Vector3(0, 1.0, 0))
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
	# C: L (pants on fire, standing in lava) goes back in; then L splashes W: no second swap
	if lab_m.has("_c_wait") and not toast.has(L.peer_id) and t > float(lab_m["_c_wait"]) + 0.5:
		_toast(L, "lab")   # (it climbed out onto a dry perch: put it back in for part C)
	if lab_m.has("_c_wait") and toast.has(L.peer_id) and not lab_m.has("_c"):
		lab_m["_c"] = t
		_lab_safe.erase(W.peer_id)
		_to_lurker(L, _rc() + Vector3(-3.0, 0, 2.0))
		respawn(W, _rc() + Vector3(0, 1.0, 2.0))
		fire[W.peer_id] = true
		_immune[W.peer_id] = 3.8
	if lab_m.has("_c") and not lab_m.has("once_ok"):
		var tc := float(lab_m["_c"])
		if t > tc + 2.75 and t < tc + 2.85:   # (the splash cooldown, x1.5 with this many lurkers, is still running from part B)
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


## lava_hang: A jumps up and latches on a fan blade, then pumps a curtain rope and lets go at the top of
## the swing. B and C hang on the fan when E flips the switch to HIGH: both get flung. D just hangs on: the
## grip slips after HANG_T.
func _lab_hang_tick() -> void:
	if my_bots.size() < 5:
		return
	var host = game.players_by_peer.get(1)
	var A = game.players_by_peer.get(my_bots[0])
	var B = game.players_by_peer.get(my_bots[1])
	var C = game.players_by_peer.get(my_bots[2])
	var D = game.players_by_peer.get(my_bots[3])
	var E = game.players_by_peer.get(my_bots[4])
	var bench := _rc() + Vector3(0, 1.2, BENCH_Z)
	if not lab_m.has("_placed"):
		lab_m["_placed"] = true
		respawn(host, bench)
		for q in [B, C, D, E]:
			respawn(q, bench + Vector3(randf_range(-4, 4), 0, 0.5))
		var g := anchor_of(room, 0, fan_ang + FAN_LOW * 0.45, rail_x)
		respawn(A, Vector3(g.x, 0.9, g.z))
	var t := _clock
	var ia := {"m": Vector2.ZERO, "b": 0}
	if t > 0.5 and t < 2.0:
		ia.b = 3 if t < 0.6 else 2
		if hang.has(A.peer_id) and not lab_m.has("fan_latch_s"):
			lab_m["fan_latch_s"] = t - 0.5
	if t >= 2.5 and not lab_m.has("_rope"):
		lab_m["_rope"] = true
		_hang_place(A, 5)
		_hang_place(B, 1)
		_hang_place(C, 2)
		_hang_place(D, 4)
		lab_m["_d_on"] = t
	if lab_m.has("_rope"):
		if hang.has(A.peer_id):
			var vx: float = A.linear_velocity.x
			lab_m["swing_speed"] = maxf(float(lab_m.get("swing_speed", 0.0)), A.linear_velocity.length())
			ia = {"m": Vector2(1.0 if vx >= 0.0 else -1.0, 0.3), "b": 2}
			if t > 5.0 and A.global_position.x - (_rc().x + 4.1) > 0.25 and vx > 2.5 and A.linear_velocity.y > 0.0:
				ia.b = 0
				lab_m["_rel"] = A.global_position
		elif lab_m.has("_rel") and not lab_m.has("swing_dist") and A._ground() != null:
			var rp: Vector3 = lab_m["_rel"]
			lab_m["swing_dist"] = Vector2(A.global_position.x - rp.x, A.global_position.z - rp.z).length()
			lab_m["swing_why"] = _unhung.get(A.peer_id, [""])[0]
			lab_m["swing_rel"] = [snappedf(rp.x, 0.1), snappedf(rp.y, 0.1), snappedf(rp.z, 0.1)]
	game.inputs[A.peer_id] = ia
	for q in [B, C, D]:
		game.inputs[q.peer_id] = {"m": Vector2.ZERO, "b": 2 if t >= 2.5 else 0}
	if t >= 4.0 and not lab_m.has("_sw"):
		lab_m["_sw"] = true
		respawn(E, _rc() + SWITCH + Vector3(0.7, -0.3, 0))
	game.inputs[E.peer_id] = {"m": Vector2.ZERO, "b": 8 if t > 4.3 and t < 4.4 else 0}
	if lab_m.has("_sw") and not lab_m.has("flung"):
		var n := 0
		for q in [B, C]:
			var u: Array = _unhung.get(q.peer_id, [])
			if not u.is_empty() and u[0] == "fan" and float(u[1]) > 4.0:
				n += 1
		if n == 2 or t > 9.0:
			lab_m["flung"] = n
			lab_m["fan_club"] = int(fan_club.get(E.peer_id, 0))
	var ud: Array = _unhung.get(D.peer_id, [])
	if lab_m.has("_d_on") and not ud.is_empty() and not lab_m.has("grip_s"):
		lab_m["grip_s"] = float(ud[2]) - float(lab_m["_d_on"])
		lab_m["grip_why"] = ud[0]
	if t > 13.0:
		var fails: Array = []
		if not lab_m.has("fan_latch_s"):
			fails.append("jumping with grab held under the fan didn't latch")
		if int(lab_m.get("flung", 0)) != 2:
			fails.append("the fan on HIGH didn't fling both hangers")
		if absf(float(lab_m.get("grip_s", 0.0)) - HANG_T) > 0.3 or lab_m.get("grip_why", "") != "slip":
			fails.append("the grip didn't slip after %.0f s" % HANG_T)
		if float(lab_m.get("swing_speed", 0.0)) < 3.0:
			fails.append("pumping the rope didn't build a swing")
		if float(lab_m.get("swing_dist", 0.0)) < 1.5:
			fails.append("letting go at the top of the swing didn't fling you")
		if not fails.is_empty():
			lab_m["FAIL"] = "; ".join(PackedStringArray(fails))
		lab_report()


func _hang_place(p, i: int) -> void:
	var g := anchor_of(room, i, fan_ang, rail_x) + Vector3.DOWN * (float(hang_defs(room)[i].L) + HAND_UP - 0.05)
	respawn(p, g)
	latch(p, i)


## lava_events: three full 65 s rounds (one per room) where nobody can be toasted; every event and room
## gimmick has to happen.
const EVENTS_WANT := [["surge", "burp", "shock", "boil", "cat"], ["surge", "burp", "stove", "door", "power", "boil"],
	["surge", "burp", "toilet", "spin", "leak", "boil"]]


func _lab_events_tick() -> void:
	for p in players():
		_lab_safe[p.peer_id] = true
	var key := "room%d" % room
	var got: Array = lab_m.get(key, [])
	for k in _said.keys():
		if not got.has(k):
			got.append(k)
	lab_m[key] = got
	if power == 2:
		lab_m["power_seen"] = true


## lava_scale: for 2, 6 and 12 players, in every room, every ledge can be reached from the floor by hops
## (at most 1.0 m up and a 1.8 m gap) or a swing from a hang point, and every piece has a neighbour.
func _lab_scale() -> void:
	var fails: Array = []
	for r in 3:
		room = r
		for n in [2, 6, 12]:
			_clear_pieces()
			var lay: Array = LAYOUT[r]
			for i in mini([8, 12, 16, 20][_tier(n)], lay.size()):
				var L: Array = lay[i]
				_spawn_piece(L[0], Vector3(L[1], L[4], L[2]), L[3])
			var res := _reach_check()
			lab_m["r%d_n%d" % [r, n]] = res
			if int(res.unreachable) > 0:
				fails.append("room %d, %d players: %s" % [r, n, str(res.which)])
	_clear_pieces()
	if not fails.is_empty():
		lab_m["FAIL"] = "; ".join(PackedStringArray(fails))
	lab_report()


func _reach_check() -> Dictionary:
	var P := perches()
	var n := P.size()
	var ok: Array = []
	for i in n:
		ok.append((P[i].p as Vector3).y <= 1.05)
	var grips: Array = []
	var defs := hang_defs(room)
	for i in defs.size():
		grips.append(anchor_of(room, i, 0.0, {}) + Vector3.DOWN * float(defs[i].L))
	var lonely := 0
	for _k in 6:
		for i in n:
			if not ok[i]:
				continue
			var a: Vector3 = P[i].p
			for j in n:
				if ok[j]:
					continue
				var c: Vector3 = P[j].p
				var gap := Vector2(c.x - a.x, c.z - a.z).length() - float(P[i].r) - float(P[j].r)
				if c.y - a.y <= 1.0 and gap <= 1.8:
					ok[j] = true
			# swing: a grip you can jump to from here reaches dry tops within 3 m below it
			for g in grips:
				if Vector2(g.x - a.x, g.z - a.z).length() < 1.5 and g.y - (a.y + 1.8) < 1.3:
					for j in n:
						var c: Vector3 = P[j].p
						if not ok[j] and Vector2(c.x - g.x, c.z - g.z).length() < 3.0 and c.y < g.y - 0.3:
							ok[j] = true
	var which: Array = []
	for i in n:
		if not ok[i]:
			var pc = P[i].pc
			which.append("%s %.1f m" % [KINDS[pc.k].name if pc != null else "ledge", (P[i].p as Vector3).y])
		var near := false
		for j in n:
			if j != i and P[j].pc != P[i].pc or (j != i and P[i].pc == null):
				var gap := Vector2((P[j].p as Vector3).x - (P[i].p as Vector3).x, (P[j].p as Vector3).z - (P[i].p as Vector3).z).length() - float(P[i].r) - float(P[j].r)
				if gap <= 2.4:
					near = true
					break
		if not near:
			lonely += 1
	return {"nodes": n, "unreachable": which.size(), "which": which, "lonely": lonely}


func is_over() -> bool:
	var over := super.is_over()
	if over and Net.lab == "lava_events" and not lab_m.has("_done"):
		lab_m["_done"] = true
		var miss: Array = []
		for r in 3:
			for k in EVENTS_WANT[r]:
				if not (lab_m.get("room%d" % r, []) as Array).has(k):
					miss.append("%s in room %d" % [k, r])
		if not lab_m.get("power_seen", false):
			miss.append("the lights never went out")
		if not miss.is_empty():
			lab_m["FAIL"] = "never happened: " + ", ".join(PackedStringArray(miss))
		lab_report()
	if over and Net.lab.begins_with("lava_match") and not lab_m.has("_done"):
		lab_m = {"_done": true, "rounds": round_n, "winners": match_winners().size(), "round_lens": _round_lens,
			"timeout_survivors": _timeouts, "toasts": _toasts_total, "players": players().size(),
			"max_y": snappedf(_max_y, 0.1), "above_ceiling": _wall_bad}
		if match_winners().is_empty():
			lab_m["FAIL"] = "no match winner"
		elif _toasts_total < players().size():
			lab_m["FAIL"] = "hardly anyone got toasted"
		elif _wall_bad > 0:
			lab_m["FAIL"] = "someone got above the ceiling"
		else:
			var early := 0
			for l in _round_lens:
				if float(l) < round_time - 0.5:
					early += 1
			if early == 0:
				lab_m["FAIL"] = "every round went to the buzzer"
			for l in _round_lens:
				if float(l) < 12.0:
					lab_m["FAIL"] = "round over in %.1f s: the bots can't get off the floor" % l
		lab_report()
	return over


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## In play: the dry perch nearest you (never the floor: that's lava). Lurkers swim under it, so no.
func unstuck_point(p) -> Vector3:
	if phase == "play" and not toast.has(p.peer_id):
		var at: Vector3 = _last_perch.get(p.peer_id, p.global_position)
		if at.y - 0.85 < lava_y + 0.1:
			at = _dry_spot_near(at)
		return at + Vector3.UP * 0.1
	return super(p)


func unstuck_allowed(p) -> String:
	var pid: int = p.peer_id
	if phase == "play" and toast.has(pid):
		return "You're a lurker: swim around under there!"
	if hang.has(pid):
		return "Let go of the rope first."
	if float(_immune.get(pid, 0.0)) > 0.0:
		return "Wait a second..."
	return ""
