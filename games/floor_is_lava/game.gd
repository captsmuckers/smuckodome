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
			"Touch it once and your pants catch fire. Twice, you're toast and you lurk in the lava: drag them in.",
		],
		"tip": "The fan switch is by the door. Your friends are on the fan.",
		"team": "Free-for-all",
	},
	"shot_cam": "0,7.5,12.5,0,0.8,-1",
	"labs": ["lava_float", "lava_touch"],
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
	"stove": {"name": "Stove", "size": Vector3(0.8, 0.9, 0.7), "mass": 70.0, "sink": true, "hot": true, "model": "furniture/kitchenStove", "color": WHITE},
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
		[Vector3(-6.75, 0.35, 2.6), Vector3(0.5, 0.7, 1.2)]],                                     # shelf, shelf, radiator
	[[Vector3(0.0, 0.45, 0.0), Vector3(2.8, 0.9, 1.1)], [Vector3(-4.25, 1.9, -4.775), Vector3(4.5, 0.8, 0.45)],
		[Vector3(6.775, 1.5, -1.75), Vector3(0.45, 0.12, 2.5)]],                                  # island, wall cabinets, shelf
	[[Vector3(-6.825, 2.4, -3.0), Vector3(0.35, 0.1, 1.6)], [Vector3(-0.9, 0.42, -4.75), Vector3(1.0, 0.84, 0.5)],
		[Vector3(6.8, 1.6, 1.2), Vector3(0.4, 0.12, 1.6)]],                                        # towel rail, vanity, shelf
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
			col = Color(0.92, 0.9, 0.85)   # the island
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
	# The fan switch by the door.
	Build.box(self, Vector3(0.06, 2.1, 1.0), c + Vector3(-HX + 0.03, 1.05, 4.0), DARK_WOOD, Vector3.ZERO, false)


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
	_clock = 0.0
	lava_y = 0.0
	for p in players():
		_reset_player(p)
	var t := _tier(_headcount())
	speed = [1.0, 1.0, 1.1, 1.15][t]
	surges = [20.0, 31.0 + randf_range(-1.0, 1.0), 42.0 + randf_range(-1.0, 1.0), 50.0]
	if Net.lab == "lava_float":
		round_time = 999.0
		_lab_float_setup()
	elif Net.lab == "lava_touch":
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
	if Net.lab == "lava_touch":
		_lab_touch_tick(dt)
	elif Net.lab.begins_with("lava_shot"):
		lava_y = minf(_clock * 0.5, 0.7)   # screenshots: pinned at 0.7 m, nobody gets toasted
		return
	else:
		lava_y = lava_at(_design_t())
		_events_tick()
	_touch_tick(dt)
	if Net.lab == "lava_touch":
		return
	_bounds_tick()
	var alive := alive_ids()
	var n := players().size()
	if n >= 2 and alive.size() <= 1:
		_round_lens.append(snappedf(_clock, 0.1))
		end_round(alive if not alive.is_empty() else _fell_now.duplicate())
	elif n == 1 and alive.is_empty():
		_round_lens.append(snappedf(_clock, 0.1))
		end_round([])


func _events_tick() -> void:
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
	if pc.wet:
		pc.b = minf(1.0, pc.b + dt / pc.burn)
	if pc.b <= 0.0:
		return
	e.health = clampf(0.2 + pc.b * 0.8, 0.0, 1.0)
	e.state = 1 if pc.b < 0.35 else 2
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
		var s: Vector3 = pc.s
		var r := minf(s.x, s.z) * 0.5 if not pc.tipped else minf(s.x, minf(s.y, s.z)) * 0.5
		out.append({"p": Vector3(e.global_position.x, top_of_piece(pc), e.global_position.z), "r": r, "pc": pc})
	for L in LEDGES[room]:
		var c: Vector3 = _rc() + L[0]
		out.append({"p": c + Vector3(0, L[1].y * 0.5, 0), "r": minf(L[1].x, L[1].z) * 0.5, "pc": null, "len": maxf(L[1].x, L[1].z), "ax": L[1].x >= L[1].z})
	return out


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
		if toast.has(pid):
			continue
		_immune[pid] = maxf(0.0, float(_immune.get(pid, 0.0)) - dt)
		var feet: float = p.global_position.y - 0.85
		var wet := feet < lava_y + 0.05
		var hot := false
		if not wet:
			var g = p._ground()
			if g != null and is_instance_valid(g):
				var pc = _piece_of(g)
				if pc != null and (pc.b >= 0.35 or KINDS[pc.k].get("hot", false) and _said.has("stove")):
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


func _hotfoot(p) -> void:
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
	var pid: int = p.peer_id
	if toast.has(pid):
		return
	toast[pid] = true
	fire.erase(pid)
	_fell_now.append(pid)
	_toasts_total += 1
	if toast.size() == 1 and players().size() >= 3:
		first_in[pid] = first_in.get(pid, 0) + 1
	var by := ""
	var sh: Array = last_shove.get(pid, [0, -100.0])
	if _clock - float(sh[1]) < 3.0 and int(sh[0]) != pid and int(sh[0]) != 0 and not toast.has(int(sh[0])):
		pushed_in[int(sh[0])] = pushed_in.get(int(sh[0]), 0) + 1
		by = " (thanks to %s)" % pname_of(int(sh[0]))
	game.fx("poof", p.global_position, 1.2)
	game.fx("steam", p.global_position, 1.0)
	var left := alive_ids().size()
	game.announce("%s is %s%s%s" % [pname_of(pid), how, by, ("  ·  %d dry" % left) if left > 1 else ""], left <= 2)
	_to_bench(p)
	_send_state()


## (M1) Out players watch from the bench outside. M3 turns them into lurkers.
func _to_bench(p) -> void:
	respawn(p, _rc() + Vector3(randf_range(-5.0, 5.0), 1.2, BENCH_Z))
	p.eliminated = true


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
		if absf(lp.x) > HX + 0.4 or absf(lp.z) > HZ + 0.4 or pos.y < -1.0:
			_toast(p, "out of the house")


func timeout_winners() -> Array:
	_round_lens.append(snappedf(_clock, 0.1))
	_timeouts.append(alive_ids().size())
	return alive_ids()   # everyone still dry shares the round


func on_player_fell(p) -> void:
	if phase == "play" and not toast.has(p.peer_id):
		_toast(p, "lost")
	else:
		_to_bench(p)


func on_player_spawned(p) -> void:
	if round_n > 0 and phase == "play":
		toast[p.peer_id] = true   # joined mid-round: out until the next one
		_to_bench(p)


func on_slap(a, b) -> void:
	if a != null and b != null and b.get("peer_id") != null:
		last_shove[b.peer_id] = [a.peer_id, _clock]


func voice_fx(pid: int) -> String:
	if phase in ["play", "post"] and toast.has(pid):
		return "muffled"
	if phase == "play" and fire.has(pid):
		return "panic"
	return super(pid)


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
		return "=Toasted! Back in the next room."
	if pid in _cl.get("f", []):
		return "PANTS ON FIRE: one more touch and you're toast"
	if float(_cl.get("y", 0.0)) > 0.0 and float(_cl.get("t", 99.0)) < GRACE_END:
		return "GET UP! Get off the floor"
	return ""


func extra_results() -> Array:
	var lines: Array = []
	award(lines, pushed_in, "Pushed a friend in: %s (%d toasts)", "shame")
	award(lines, first_in, "First one in: %s (%d times)", "shame")
	award(lines, hotfoots, "Pants on fire: %s (%d hot-foots)", "shame")
	return lines


# ------------------------------------------------------------------ net: mode state (10 Hz)

func _send_state() -> void:
	_send_t = 0.1
	var d := {"y": snappedf(lava_y, 0.01), "r": room, "t": snappedf(_design_t(), 0.1) if phase == "play" else -1.0,
		"f": fire.keys(), "o": toast.keys(), "s": surging() and phase == "play"}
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
	_pants_tick()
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


func _bubbles_tick(dt: float, r: int) -> void:
	if _cl_y <= 0.005:
		return
	_bub_t -= dt * (2.0 if _cl.get("s", false) else 1.0)
	if _bub_t > 0.0:
		return
	_bub_t = randf_range(0.25, 0.6)
	var at := _rc(r) + Vector3(randf_range(-HX + 0.5, HX - 0.5), _cl_y + 0.05, randf_range(-HZ + 0.5, HZ - 0.5))
	Fx.spawn(self, "fire", at, randf_range(0.25, 0.45))


func _exit_tree() -> void:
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
	if phase != "play" or toast.has(pid):
		return {"m": Vector2(sin(t * 0.5 + pid), cos(t * 0.4 + pid)) * 0.2 if phase != "play" else Vector2.ZERO, "b": 0}
	var pos: Vector3 = p.global_position
	var feet := pos.y - 0.85
	var tg: Array = _bot_tgt.get(pid, [])
	if tg.is_empty() or t > float(tg[1]):
		tg = [_bot_pick(p, pid), t + 0.6 + _hash01(pid + t) * 0.5]
		_bot_tgt[pid] = tg
	var target: Vector3 = tg[0]
	var to := Vector3(target.x - pos.x, 0, target.z - pos.z)
	var on_it := to.length() < 0.5 and absf(target.y - feet) < 0.35
	var mv := Vector3.ZERO if on_it else to.normalized() * clampf(to.length() * 1.5, 0.0, 1.0)
	var b := 0
	if to.length() > 2.5:
		b |= 16
	var grounded = p._ground() != null
	if grounded and not on_it and target.y > feet + 0.2 and to.length() < 2.4:
		b |= 1
	# floor = lava: hop about when there's nowhere better to go
	if grounded and feet < lava_y + 0.2 and fmod(t + pid * 0.37, 0.7) < 0.1:
		b |= 1
	var aim := mv
	# shove a neighbour on a crowded perch now and then
	if p.slap_cd <= 0.0 and _hash01(floor(t * 1.5) + pid * 1.7) < 0.3:
		var near := 0
		var who = null
		for o in players():
			if o == p or toast.has(o.peer_id):
				continue
			var d: Vector3 = o.global_position - pos
			if Vector2(d.x, d.z).length() < 1.2 and absf(d.y) < 0.6:
				near += 1
				who = o
		if who != null and (near >= 2 or _hash01(t * 0.3 + pid) < 0.3):
			var d: Vector3 = who.global_position - pos
			aim = Vector3(d.x, 0, d.z).normalized()
			b |= 4
	return {"m": Vector2(mv.x, mv.z).limit_length(1.0), "a": aim if aim.length() > 0.01 else Vector3.FORWARD, "b": b}


## Best perch to head for: high above the lava, near, reachable, not burning, not crowded.
func _bot_pick(p, pid: int) -> Vector3:
	var pos: Vector3 = p.global_position
	var feet := pos.y - 0.85
	var best := pos
	var bs := -1e9
	for q in perches():
		var tp: Vector3 = q.p
		var flat := Vector2(tp.x - pos.x, tp.z - pos.z).length()
		var up := tp.y - feet
		if up > 1.15 and flat < 3.0:
			continue   # too high from here
		var sc := (tp.y - lava_y) * 2.0 - flat * 0.35 - maxf(up - 0.9, 0.0) * 3.0
		if tp.y < lava_y + 0.1:
			sc -= 6.0
		var pc = q.pc
		if pc != null:
			if pc.b >= 0.35:
				sc -= 4.0
			if pc.sink and pc.wet:
				sc -= 0.8
		for o in players():
			if o != p and not toast.has(o.peer_id) and o.global_position.distance_to(tp + Vector3.UP * 0.9) < 0.9:
				sc -= 1.0
		sc += _hash01(pid * 3.1 + tp.x * 0.7 + tp.z) * 0.8
		if sc > bs:
			bs = sc
			best = tp
			# aim for a spot along long ledges, not their exact middle
			if q.has("len"):
				var along := (_hash01(pid * 1.3) - 0.5) * float(q.len) * 0.7
				best += Vector3(along, 0, 0) if q.ax else Vector3(0, 0, along)
	return best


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


## lava_touch: the host stands in live lava: hot-foot (pop + pants on fire), then the second touch toasts.
func _lab_touch_tick(_dt: float) -> void:
	var host = game.players_by_peer.get(1)
	if host == null:
		return
	if not lab_m.has("_placed"):
		lab_m["_placed"] = true
		respawn(host, _rc() + Vector3(0, 1.0, 0))
	lava_y = START_Y
	_clock = maxf(_clock, GRACE_END + 0.01)
	if fire.has(1) and not lab_m.has("hot_t"):
		lab_m["hot_t"] = _clock
		lab_m["pop_vy"] = host.linear_velocity.y
	if toast.has(1) and not lab_m.has("toast_t"):
		lab_m["toast_t"] = _clock
		lab_m["gap_s"] = _clock - float(lab_m.get("hot_t", _clock))
	if lab_m.has("toast_t") and _clock > float(lab_m.toast_t) + 0.5:
		var fails: Array = []
		if not lab_m.has("hot_t"):
			fails.append("no hot-foot")
		if float(lab_m.get("pop_vy", 0.0)) < 4.0:
			fails.append("the hot-foot didn't pop you up")
		if float(lab_m.get("gap_s", 0.0)) < IMMUNE - 0.05:
			fails.append("toasted before the hot-foot immunity ran out")
		lab_m["out_after"] = alive_ids().is_empty()
		if not lab_m.out_after:
			fails.append("toasted but still counted as dry")
		if not fails.is_empty():
			lab_m["FAIL"] = "; ".join(PackedStringArray(fails))
		lab_report()
	elif _clock > 30.0:
		lab_m["FAIL"] = "timeout"
		lab_report()


func is_over() -> bool:
	var over := super.is_over()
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
		lab_report()
	return over
