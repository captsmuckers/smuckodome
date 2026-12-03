extends "res://scripts/modes/round_mode.gd"
## READY OR NOT: a SmuckoDome mini-game (1 vs All, best of 3). Made with the mini-game kit: docs/MINIGAMES.md.
## Brief: jobs/ready_or_not.md.
##
## Backyard hide and seek. The SEEKER (7+ players: two) counts at the back door with a black screen while
## everyone else gets a head start (the 3 s countdown + HEADSTART) to hide: walk-in bushes, a long hedge,
## the shed, a tree house up a plank ramp, behind the laundry sheets (your feet show), behind the sofa...
## Then: "READY OR NOT, HERE I COME!" The seeker tags hiders by GRABBING them. Tagged hiders get a cone
## hat and hunt with the seeker as helpers (they can tag too). Moving inside foliage, or sprinting, near a
## seeker makes NOISE: a rustle sound plus a puff of leaves (or dust) everyone can see. Standing still is
## silent. Everyone found before the clock runs out: the seeker wins the round. Anyone still hidden at the
## end: the hiders still hidden win it (found hiders don't).
##
## Name tags: the engine shows other players' names within ~11 m (player.gd TAG_NEAR, depth-tested, 1.35 m
## above the body, so a tag would stick out of the top of a 2 m bush). This mode hides every unfound
## hider's tag from seekers and helpers on their own screen by putting the Label3D on render layer 0
## (_update_tags). That property is never touched by player.gd, so there's no fight over it each frame.
## Hiders still see each other's tags; everyone sees the seekers' tags.
##
## The blackout: client-side overlay (CanvasLayer 0, under the HUD) on the seeker's screen while hiding is
## on. The server also zeroes the seeker's inputs and snaps him back to the counting spot, so peeking by
## walking off is impossible too. The seeker's camera is also turned to face the house wall.
##
## What to tune: HEADSTART, ROUND_TIME, the NOISE constants, the hide spots (BUSHES/HEDGE/SHED/TREE).
## Labs: ron_blind (seeker frozen + blacked out during the count, hider tags hidden afterwards), ron_tag (a
## grab tags the hider and ends the round for the seeker), ron_hide (a still hider in a bush survives a
## seeker circling 3.4 m away, rustles only while moving, and wins on the clock), ron_match (8 players, two
## seekers, a whole bot match ends with a winner).
## Debug (screenshots): --ron-host-it (host is the seeker), --ron-bots=N (N bot hiders), --ron-bot-host.
## Not done / ideas: bot hiders never use the tree house and bot seekers never check it (humans only).
## Bot hiders only use the listed SPOTS and bot seekers sweep exactly those, so bot seekers win most bot rounds.
## No anti-camping: if real rounds stall, the first thing to try is a "hot/cold" hint for the seeker late.

const Interp = preload("res://scripts/interp.gd")   # where bodies are drawn (physics interpolation)
const META := {
	"id": "ready_or_not",
	"name": "READY OR NOT",
	"type": "1 vs All",
	"music": "sneaky",   # scripts/music.gd
	"quick": false,
	"players": [2, 12],
	"author": "Claude",
	"card": {
		"goal": "Hiders: stay hidden until the clock runs out. Seeker: find (grab) everyone before time's up.",
		"how": [
			"Hiders: the seeker counts with eyes shut. Run and hide: inside bushes, the hedge, the shed, the tree house...",
			"Moving in the leaves or {sprint}ing near a seeker RUSTLES (sound + leaf puff). Stand still and you're silent.",
			"Seeker: {grab} a hider to tag them. Tagged hiders get a cone hat and help you hunt.",
		],
		"tip": "The laundry sheets hide everything but your shoes. Your shoes are very recognisable.",
		"team": "1 vs All",
	},
	"shot_cam": "0,19,22,0,0,0",
	"labs": ["ron_blind", "ron_tag", "ron_hide", "ron_match"],
}

const Audio = preload("res://scripts/audio.gd")
const Fx = preload("res://scripts/fx.gd")

# ---------------------------------------------------------------- tuning knobs
const ROUND_TIME := 70.0     # includes the head start (so ~60 s of seeking)
const HEADSTART := 10.0      # seconds after GO the seeker still counts (plus the 3 s countdown)
const RUSTLE_SPEED := 1.0    # moving faster than this inside foliage rustles...
const RUSTLE_R := 13.0       # ...if a seeker is this close
const STEP_SPEED := 6.4      # sprinting (walk 5.5, sprint 8) in the open makes footsteps...
const STEP_R := 9.0          # ...if a seeker is this close
const NOISE_CD := 0.7        # per hider
const TALK_LEVEL := 0.03     # a hider's voice louder than this (voice_level, speech ~0.03-0.2)...
const TALK_R := 10.0         # ...with a seeker this close rustles too (wherever they hide)
const BOT_SEE_R := 13.0      # bot seekers see an unhidden hider this far (with line of sight)
const BOT_TOUCH_R := 2.3     # and anyone this close, hidden or not
const SHEET_SEE_R := 6.0     # behind the sheets you're only seen up close (feet)
const TRAMP_VY := 9.0

# ---------------------------------------------------------------- the yard (house at -z, back fence at +z)
const HALF_X := 14.0
const Z_N := -11.0           # back wall of the house
const Z_S := 13.5            # back fence
const COUNT_Z := -10.35
const COUNT_X := [[0.0], [-1.4, 1.4]]
# Walk-in bushes: [x, z, radius, height]. No collider: you step inside.
const BUSHES := [[-11.0, -6.0, 1.3, 2.1], [-11.8, 2.5, 1.3, 2.1], [0.0, 7.0, 1.35, 2.15], [11.6, 6.0, 1.3, 2.1],
	[3.0, -1.0, 1.3, 2.1], [-4.0, 3.0, 1.25, 2.05], [7.0, -9.0, 1.2, 2.0], [-7.5, -9.2, 1.2, 2.0]]
const HEDGE := Vector3(4.0, 0, 11.9)
const HEDGE_SIZE := Vector3(12.0, 2.15, 1.7)
const SHED := Vector3(10.6, 0, -4.0)
const SHED_SIZE := Vector3(3.4, 2.6, 3.2)     # door: west side
const TREE := Vector3(-10.5, 0, 9.0)
const DECK_Y := 2.8
const DECK_HALF := 1.75
const TRAMP := Vector3(6.0, 0, 4.0)
const TRAMP_R := 1.5
const TRAMP_TOP := 0.45
const POOL := Vector3(-4.5, 0, -3.5)
const POOL_R := 1.4
const SHEETS_Z := 1.6
const SHEETS_X := [7.6, 9.5, 11.4]
const SOFA := Vector3(-6.5, 0, 6.0)
const LEAF := Color(0.24, 0.5, 0.22)
const LEAF_DARK := Color(0.18, 0.4, 0.18)
const SIDING := Color(0.86, 0.8, 0.68)
const TRIM := Color(0.95, 0.95, 0.92)

# Bot hide spots: [x, z, approach x, approach z, kind] (approach = walk here first; kind for seeing rules).
const SPOTS := [
	[-11.0, -6.0, 99.0, 0.0, "bush"], [-11.8, 2.5, 99.0, 0.0, "bush"], [0.0, 7.0, 99.0, 0.0, "bush"],
	[11.6, 6.0, 99.0, 0.0, "bush"], [3.0, -1.0, 99.0, 0.0, "bush"], [-4.0, 3.0, 99.0, 0.0, "bush"],
	[7.0, -9.0, 99.0, 0.0, "bush"], [-7.5, -9.2, 99.0, 0.0, "bush"],
	[0.0, 11.9, 0.0, 10.0, "hedge"], [4.5, 11.9, 4.5, 10.0, "hedge"], [8.8, 11.9, 8.8, 10.0, "hedge"],
	[11.0, -4.0, 7.9, -4.0, "shed"], [9.5, 2.3, 9.5, 0.6, "sheet"], [-6.5, 7.2, -4.6, 7.4, "behind"],
]

# ---------------------------------------------------------------- server state
var found: Array = []         # tagged hiders this round (helpers)
var _play_t := 0.0            # seconds since GO
var _released := false
var _noise_cd := {}
var _noises: Array = []       # [{pos, t}] recent noises (bot seekers investigate)
var _bs := {}                 # bot brains
var _taken := {}              # spot index -> hider pid (bot hiders)
var _tramp_cd := {}
var _st_t := 0.0
var _now := 0.0
var _shot_bots: Array = []
var _bot_t_shot := 0.0
# results
var tags_by := {}
var survived := {}
var rustles := {}
var first_found := {}
var _side := {"it": 0, "crowd": 0}

# ---------------------------------------------------------------- client state
var _cl := {}
var _blind: CanvasLayer = null
var _blind_lbl: Label = null
var _blind_sub: Label = null
var _cones := {}              # pid -> MeshInstance3D
var _tag_hidden := {}         # pid -> Label3D we put on layer 0
var _cam_round := -1
var _was_hiding := false
var _rustle_stream: AudioStream = null
var _rustle_players: Array = []
var _rp_i := 0


func _init() -> void:
	super._init()
	round_time = ROUND_TIME
	cam_dist = 8.0
	cam_pitch = -28.0
	spawn_center = Vector3(0, 1.0, -7.0)
	kill_y = -6.0


# ================================================================== the level (every peer)

func build_static() -> void:
	wall_in(Vector3(-14, -3, -23), Vector3(14, 0, 14))   # hard walls: nobody leaves the map (playtest 2026-11-28)
	var zc := (Z_N + Z_S) * 0.5
	Build.box(self, Vector3(HALF_X * 2, 1, Z_S - Z_N + 12.0), Vector3(0, -0.5, zc - 6.0), GRASS)
	Build.surround(self, Vector3(0, 0, zc - 4.0), Vector2(HALF_X, (Z_S - Z_N) * 0.5 + 4.0), 23, "swe")
	_build_house()
	_build_fences()
	for b in BUSHES:
		_bush(Vector3(b[0], 0, b[1]), b[2], b[3])
	_build_hedge()
	_build_shed()
	_build_tree_house()
	_build_yard_stuff()
	Build.paint(self, "COUNT HERE", Vector3(0, 0.03, COUNT_Z + 1.4), 70, WHITE)
	Build.board(self, "TREE HOUSE", TREE + Vector3(5.2, 0, -1.4), -90.0, 34)


func _deco(name: String, pos: Vector3, fit: Vector3, yaw := 0.0, fallback := Color(0, 0, 0, 0), stretch := false) -> void:
	if Build.model(self, name, pos, fit, yaw, stretch) == null and not Net.dedicated and fallback.a > 0.0:
		Build.box(self, fit, pos + Vector3(0, fit.y * 0.5, 0), fallback, Vector3.ZERO, false)


func _foliage(pos: Vector3, scale: Vector3, c: Color) -> void:
	if Net.dedicated:
		return
	var mi := MeshInstance3D.new()
	var sm := SphereMesh.new()
	sm.radius = 1.0
	sm.height = 2.0
	sm.radial_segments = 14
	sm.rings = 8
	mi.mesh = sm
	var m := Build.mat(c)
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	mi.material_override = m
	mi.position = pos
	mi.scale = scale
	add_child(mi)


## A bush you can walk into (looks only, no collider): a Kenney bush stretched to size, plus a leafy
## core so there's no gap to see through.
func _bush(c: Vector3, r: float, h: float) -> void:
	_foliage(c + Vector3(0, h * 0.5, 0), Vector3(r * 0.92, h * 0.5, r * 0.92), LEAF_DARK)
	_deco("nature/plant_bushLarge", c, Vector3(r * 2.25, h + 0.15, r * 2.25), fmod(c.x * 37.0 + c.z * 11.0, 360.0), Color(0, 0, 0, 0), true)


func _build_house() -> void:
	var back := Z_N - 8.0
	Build.box(self, Vector3(18.0, 4.4, 8.0), Vector3(0, 2.2, (Z_N + back) * 0.5), SIDING)
	Build.box(self, Vector3(18.6, 0.25, 8.6), Vector3(0, 4.5, (Z_N + back) * 0.5), Color(0.55, 0.32, 0.28))
	Build.box(self, Vector3(1.2, 2.2, 0.08), Vector3(0, 1.1 + 0.15, Z_N + 0.03), DARK_WOOD, Vector3.ZERO, false)
	for wx in [-5.5, -2.8, 2.8, 5.5]:
		Build.box(self, Vector3(1.4, 1.1, 0.08), Vector3(wx, 2.0, Z_N + 0.03), Color(0.55, 0.75, 0.95), Vector3.ZERO, false)
		Build.box(self, Vector3(1.6, 0.12, 0.14), Vector3(wx, 1.4, Z_N + 0.06), TRIM, Vector3.ZERO, false)
	# Patio slab, patio table and chairs, grill.
	Build.box(self, Vector3(10.0, 0.08, 3.2), Vector3(0, 0.04, Z_N + 1.6), Color(0.68, 0.66, 0.62), Vector3.ZERO, false)
	_deco("furniture/tableRound", Vector3(-3.6, 0.08, -8.6), Vector3(1.1, 0, 0), 0.0, WOOD)
	Build.collider(self, Vector3(1.0, 0.75, 1.0), Vector3(-3.6, 0.45, -8.6))
	for k in 3:
		var a := TAU * k / 3.0 + 0.4
		_deco("furniture/chair", Vector3(-3.6, 0.08, -8.6) + Vector3(cos(a), 0, sin(a)) * 1.0, Vector3(0.5, 0, 0), rad_to_deg(-a) - 90.0)
	Build.box(self, Vector3(1.0, 1.05, 0.65), Vector3(3.8, 0.53, -9.8), Color(0.16, 0.16, 0.18))
	Build.cyl(self, 0.52, 0.12, Vector3(3.8, 1.11, -9.8), Color(0.25, 0.25, 0.27), Vector3.ZERO, false)


func _build_fences() -> void:
	var zl := Z_S - Z_N
	var zc := (Z_S + Z_N) * 0.5
	for sx in [-1.0, 1.0]:
		Build.fence_wall(self, Vector3(0.2, 1.4, zl), Vector3(sx * HALF_X, 0.7, zc))
		Build.fence_wall(self, Vector3(HALF_X - 9.0, 1.4, 0.2), Vector3(sx * (HALF_X + 9.0) * 0.5, 0.7, Z_N))
		Build.barrier(self, Vector3(0.3, 6.0, zl), Vector3(sx * HALF_X, 3.0, zc))
		Build.barrier(self, Vector3(HALF_X - 9.0, 6.0, 0.3), Vector3(sx * (HALF_X + 9.0) * 0.5, 3.0, Z_N))
	Build.fence_wall(self, Vector3(HALF_X * 2, 1.4, 0.2), Vector3(0, 0.7, Z_S))
	Build.barrier(self, Vector3(HALF_X * 2, 6.0, 0.3), Vector3(0, 3.0, Z_S))
	Build.barrier(self, Vector3(18.0, 3.0, 8.0), Vector3(0, 6.0, Z_N - 4.0))   # nobody on the house roof


func _build_hedge() -> void:
	_foliage(HEDGE + Vector3(0, HEDGE_SIZE.y * 0.5, 0), Vector3(HEDGE_SIZE.x * 0.5, HEDGE_SIZE.y * 0.5, HEDGE_SIZE.z * 0.5) * 1.02, LEAF_DARK)
	var n := 4
	for i in n:
		var px := HEDGE.x - HEDGE_SIZE.x * 0.5 + HEDGE_SIZE.x * (i + 0.5) / n
		_deco("platformer/hedge", Vector3(px, 0, HEDGE.z), Vector3(HEDGE_SIZE.x / n + 0.1, HEDGE_SIZE.y + 0.1, HEDGE_SIZE.z + 0.1), 0.0, Color(0, 0, 0, 0), true)


func _build_shed() -> void:
	var s := SHED_SIZE
	var c := SHED
	var t := 0.15
	var wood := Color(0.62, 0.42, 0.28)
	Build.box(self, Vector3(s.x, s.y, t), c + Vector3(0, s.y * 0.5, -s.z * 0.5), wood)
	Build.box(self, Vector3(s.x, s.y, t), c + Vector3(0, s.y * 0.5, s.z * 0.5), wood)
	Build.box(self, Vector3(t, s.y, s.z), c + Vector3(s.x * 0.5, s.y * 0.5, 0), wood)
	# West wall with a 1.3 m doorway in the middle.
	var seg := (s.z - 1.3) * 0.5
	for sz in [-1.0, 1.0]:
		Build.box(self, Vector3(t, s.y, seg), c + Vector3(-s.x * 0.5, s.y * 0.5, sz * (1.3 + seg) * 0.5), wood)
	Build.box(self, Vector3(t, 0.5, 1.3), c + Vector3(-s.x * 0.5, s.y - 0.25, 0), wood)
	Build.box(self, Vector3(s.x + 0.5, 0.18, s.z + 0.5), c + Vector3(0, s.y + 0.09, 0), Color(0.35, 0.22, 0.15))
	Build.box(self, Vector3(s.x - 0.3, 0.05, s.z - 0.3), c + Vector3(0, 0.025, 0), DARK_WOOD, Vector3.ZERO, false)
	# Inside: shelves along the back, a mower box, a rake.
	Build.box(self, Vector3(0.5, 1.6, 2.6), c + Vector3(s.x * 0.5 - 0.35, 0.8, 0), DARK_WOOD)
	_deco("furniture/cardboardBoxClosed", c + Vector3(0.3, 0.0, -1.1), Vector3(0.7, 0, 0), 20.0, Color(0.75, 0.6, 0.4))
	_deco("survival/bucket", c + Vector3(-0.8, 0.0, 1.15), Vector3(0.4, 0, 0))
	Build.hint(self, "SHED", c + Vector3(-s.x * 0.5 - 0.1, s.y + 0.6, 0), 30)
	echo_zone(c + Vector3(0, s.y * 0.5, 0), s, 0.7)   # voices echo inside the shed


func _build_tree_house() -> void:
	var trunk := TREE + Vector3(0, 0, 0.4)
	Build.cyl(self, 0.45, 7.5, trunk + Vector3(0, 3.75, 0), Color(0.42, 0.28, 0.16))
	var d := DECK_HALF * 2.0
	Build.box(self, Vector3(d, 0.2, d), TREE + Vector3(0, DECK_Y - 0.1, 0), WOOD)
	for k in 4:
		var px := TREE.x + (-1.0 if k % 2 == 0 else 1.0) * (DECK_HALF - 0.15)
		var pz := TREE.z + (-1.0 if k < 2 else 1.0) * (DECK_HALF - 0.15)
		Build.cyl(self, 0.1, DECK_Y, Vector3(px, DECK_Y * 0.5, pz), DARK_WOOD)
	# Low rail on three sides (the ramp comes up on the +x side).
	Build.box(self, Vector3(d, 0.55, 0.1), TREE + Vector3(0, DECK_Y + 0.27, -DECK_HALF), WOOD)
	Build.box(self, Vector3(d, 0.55, 0.1), TREE + Vector3(0, DECK_Y + 0.27, DECK_HALF), WOOD)
	Build.box(self, Vector3(0.1, 0.55, d), TREE + Vector3(-DECK_HALF, DECK_Y + 0.27, 0), WOOD)
	# Plank ramp up from the lawn (rises toward -x).
	var len := 6.6
	Build.ramp(self, 1.2, len, DECK_Y, Vector3(TREE.x + DECK_HALF + len * 0.5, DECK_Y * 0.5 - 0.05, TREE.z), 90.0, WOOD)
	# Canopy: big leafy blobs around the deck (looks only). Up there you're inside the leaves.
	_foliage(TREE + Vector3(0, DECK_Y + 1.6, 0), Vector3(2.6, 1.9, 2.6), LEAF)
	_foliage(TREE + Vector3(-0.8, DECK_Y + 3.0, 0.6), Vector3(2.0, 1.6, 2.0), LEAF_DARK)
	_foliage(TREE + Vector3(1.0, DECK_Y + 2.7, -0.9), Vector3(1.6, 1.3, 1.6), LEAF)


func _build_yard_stuff() -> void:
	# Kiddie pool (low wall, see-through water) and a pool float.
	Build.cyl(self, POOL_R, 0.4, POOL + Vector3(0, 0.2, 0), Color(0.35, 0.6, 0.95))
	Build.cyl(self, POOL_R - 0.12, 0.05, POOL + Vector3(0, 0.42, 0), WATER, Vector3.ZERO, false)
	Build.cyl(self, 0.45, 0.14, POOL + Vector3(0.4, 0.5, 0.2), Color(1.0, 0.5, 0.7), Vector3.ZERO, false)
	# Trampoline (bounce up to look over the bushes; it's loud and obvious).
	Build.cyl(self, TRAMP_R, TRAMP_TOP, TRAMP + Vector3(0, TRAMP_TOP * 0.5, 0), Color(0.3, 0.32, 0.36))
	Build.cyl(self, TRAMP_R - 0.15, 0.03, TRAMP + Vector3(0, TRAMP_TOP + 0.01, 0), Color(0.12, 0.14, 0.2), Vector3.ZERO, false)
	# Laundry line: sheets you can walk through (they hide you, not your feet).
	for px in [SHEETS_X[0] - 1.2, SHEETS_X[2] + 1.2]:
		Build.cyl(self, 0.06, 2.3, Vector3(px, 1.15, SHEETS_Z), TRIM)
	Build.box(self, Vector3(SHEETS_X[2] - SHEETS_X[0] + 2.4, 0.03, 0.03), Vector3(SHEETS_X[1], 2.2, SHEETS_Z), WHITE, Vector3.ZERO, false)
	var cols := [WHITE, Color(0.7, 0.85, 1.0), Color(1.0, 0.78, 0.82)]
	for i in SHEETS_X.size():
		Build.box(self, Vector3(1.8, 1.6, 0.04), Vector3(SHEETS_X[i], 1.38, SHEETS_Z), cols[i], Vector3.ZERO, false)
	# Lounge sofa facing the house (hide behind it), lounge chairs, umbrella.
	_deco("furniture/loungeSofaLong", SOFA, Vector3(2.6, 0, 0), 0.0, Color(0.4, 0.55, 0.7))
	Build.collider(self, Vector3(2.6, 0.9, 1.0), SOFA + Vector3(0, 0.45, 0))
	Build.cyl(self, 0.05, 2.4, SOFA + Vector3(2.0, 1.2, 0.3), TRIM, Vector3.ZERO, false)
	Build.cyl(self, 1.6, 0.12, SOFA + Vector3(2.0, 2.4, 0.3), Color(0.95, 0.75, 0.25), Vector3.ZERO, false)
	_deco("furniture/loungeChair", Vector3(-1.5, 0, -5.2), Vector3(0.8, 0, 0), 200.0)
	_deco("furniture/loungeChair", Vector3(-0.2, 0, -5.4), Vector3(0.8, 0, 0), 165.0)
	# Woodpile and boxes (solid, behind-able).
	Build.box(self, Vector3(2.2, 1.2, 0.9), Vector3(-12.6, 0.6, -1.5), Color(0.5, 0.33, 0.2))
	_deco("nature/log_stack", Vector3(-12.6, 1.2, -1.5), Vector3(2.0, 0, 0))
	_deco("survival/box-large", Vector3(6.0, 0, -6.3), Vector3(1.2, 0, 0), 15.0, Color(0.6, 0.45, 0.3))
	Build.collider(self, Vector3(1.2, 1.2, 1.2), Vector3(6.0, 0.6, -6.3), 15.0)
	_deco("nature/flower_redA", Vector3(-2.0, 0, -10.4), Vector3(0, 0.5, 0))
	_deco("nature/flower_yellowA", Vector3(2.0, 0, -10.4), Vector3(0, 0.5, 0))
	_deco("nature/stump_round", Vector3(10.5, 0, 10.0), Vector3(0, 0.5, 0))
	_deco("suburban/path-stones-long", Vector3(0, 0.01, -6.0), Vector3(1.2, 0, 0))


# ================================================================== geometry helpers (both sides)

static func _flat(a: Vector3, b: Vector3) -> float:
	return Vector2(a.x - b.x, a.z - b.z).length()


## What hides you at pos: "bush", "hedge", "shed", "tree", "sheet" or "" (out in the open).
static func cover_at(pos: Vector3) -> String:
	var feet := pos.y - 0.85
	for b in BUSHES:
		if _flat(pos, Vector3(b[0], 0, b[1])) < float(b[2]) - 0.1 and feet < 0.6:
			return "bush"
	if absf(pos.x - HEDGE.x) < HEDGE_SIZE.x * 0.5 - 0.15 and absf(pos.z - HEDGE.z) < HEDGE_SIZE.z * 0.5 and feet < 0.6:
		return "hedge"
	if absf(pos.x - SHED.x) < SHED_SIZE.x * 0.5 and absf(pos.z - SHED.z) < SHED_SIZE.z * 0.5 and feet < 1.0:
		return "shed"
	if absf(pos.x - TREE.x) < DECK_HALF + 0.2 and absf(pos.z - TREE.z) < DECK_HALF + 0.2 and feet > DECK_Y - 0.5:
		return "tree"
	if pos.z > SHEETS_Z and pos.z < SHEETS_Z + 1.4 and pos.x > SHEETS_X[0] - 1.0 and pos.x < SHEETS_X[2] + 1.0 and feet < 0.5:
		return "sheet"
	return ""


static func leafy(cover: String) -> bool:
	return cover in ["bush", "hedge", "tree"]


func _player(pid: int):
	var p = game.players_by_peer.get(pid)
	return p if p != null and is_instance_valid(p) else null


func _nm(pid: int) -> String:
	var p = _player(pid)
	return str(p.pname) if p != null else pname_of(pid)


func _names(ids: Array) -> String:
	var n: Array = []
	for pid in ids:
		n.append(_nm(pid))
	return ", ".join(PackedStringArray(n))


func _present_its() -> Array:
	return _its.filter(func(x): return _player(x) != null)


func is_seeker(pid: int) -> bool:
	return is_it(pid) or found.has(pid)


func _hiders() -> Array:
	var out: Array = []
	for p in players():
		if not is_seeker(p.peer_id):
			out.append(p)
	return out


func _seekers() -> Array:
	var out: Array = []
	for p in players():
		if is_seeker(p.peer_id):
			out.append(p)
	return out


func hiding() -> bool:
	return phase == "countdown" or (phase == "play" and not _released)


## round_mode countdown_freeze: the countdown is hiding time, so only the seekers wait frozen.
func freeze_in_countdown(pid: int) -> bool:
	return is_it(pid)


func _fx_all(method: String, args: Array) -> void:
	if not Net.dedicated:
		callv(method, args)
	for pid in Net.players.keys():
		if pid != 1:
			callv("rpc_id", [pid, method] + args)


func _sound(event: String, pos: Vector3, size := 1.0, pitch := 1.0) -> void:
	_fx_all("_c_sound", [event, pos, size, pitch])


func _arg(name: String) -> String:
	for a in OS.get_cmdline_user_args():
		if a == "--" + name:
			return "1"
		if a.begins_with("--" + name + "="):
			return a.substr(name.length() + 3)
	return ""


func _count_spot(k: int) -> Vector3:
	var xs: Array = COUNT_X[clampi(_its.size(), 1, 2) - 1]
	return Vector3(xs[mini(k, xs.size() - 1)], 0.95, COUNT_Z)


func _patio_spot(i: int) -> Vector3:
	return Vector3(-5.0 + (i % 6) * 2.0, 1.0, -7.4 + float(i / 6 % 2) * 1.2)


# ================================================================== round machine hooks

func server_start() -> void:
	match Net.lab:
		"ron_blind": _lab_bots(2)
		"ron_tag": _lab_bots(1)
		"ron_hide": _lab_bots(1)
		"ron_match": _lab_bots(7)
	if Net.lab == "ron_hide":
		round_time = HEADSTART + 18.0
	if Net.lab == "voice_ron":
		round_time = 900.0   # (chat_lab.gd's voice_ron runs on real time; headless labs run faster than that)
	super.server_start()
	var n := int(_arg("ron-bots"))
	for k in n:
		var pid := 950 + k
		game.spawn("player", _patio_spot(k + 1), {"peer": pid, "name": "Kid%d" % (k + 1), "color": Color.from_hsv(k * 0.27, 0.6, 0.9)})
		_shot_bots.append(pid)


func _lab_bots(n: int) -> void:
	for k in n:
		var pid := 900 + k
		game.spawn("player", _patio_spot(k + 1), {"peer": pid, "name": "Bot" + "ABCDEFGHIJK"[k], "color": Color.from_hsv(k * 0.27, 0.6, 0.9)})
		_bots.append(pid)


func _forced_it() -> int:
	if Net.lab in ["ron_blind", "ron_tag", "voice_ron"] or _arg("ron-host-it") != "":
		return 1
	if Net.lab == "ron_hide":
		return 900
	return 0


func _pick_its() -> void:
	super._pick_its()
	var f := _forced_it()
	if f != 0:
		var other: Array = _its.filter(func(x): return x != f)
		_its = [f] if _its.size() < 2 or other.is_empty() else [f, other[0]]


## The clock ran out: every hider still hidden wins the round (found hiders don't).
func timeout_winners() -> Array:
	var out: Array = []
	for h in _hiders():
		out.append(h.peer_id)
	return out


func round_spawn(pid: int, i: int) -> Vector3:
	var k := _its.find(pid)
	if k >= 0:
		return _count_spot(k)
	if Net.lab == "ron_hide" and pid == 1:
		return Vector3(BUSHES[4][0], 0.95, BUSHES[4][1])
	if Net.lab == "ron_tag" and pid == 900:
		return Vector3(1.5, 0.95, -4.0)
	if Net.lab == "ron_blind" and pid >= 900:
		return Vector3(-2.0 + (pid - 900) * 4.0, 0.95, -6.5)
	return _patio_spot(i)


func spawn_point(pid: int, idx: int) -> Vector3:
	return round_spawn(pid, idx)


func on_player_spawned(p) -> void:
	respawn(p, round_spawn(p.peer_id, players().size()))


func on_player_fell(p) -> void:
	respawn(p, _patio_spot(randi() % 12))


func setup_round(_n: int) -> void:
	found.clear()
	_play_t = 0.0
	_released = false
	_noise_cd.clear()
	_noises.clear()
	_bs.clear()
	_taken.clear()
	_tramp_cd.clear()


## Base round 1 picks the IT before anyone has spawned (outside labs): pick once people are here.
func _ensure_its() -> void:
	if phase == "done" or phase == "post":
		return
	if _its.is_empty() and everyone().size() >= 2:
		_pick_its()
		var i := 0
		for p in players():
			respawn(p, round_spawn(p.peer_id, i) + Vector3.UP * 0.3)
			i += 1
		game.announce("SEEKER: " + _names(_its), true)
	elif phase == "play" and not _its.is_empty() and _present_its().is_empty() and not Net.lab.begins_with("ron_") and Net.lab != "voice_ron":
		end_round(timeout_winners())   # the seeker left


func server_tick(dt: float) -> void:
	_now += dt
	_ensure_its()
	super.server_tick(dt)
	_st_t -= dt
	if _st_t <= 0.0:
		_st_t = 0.1
		_broadcast_state()


func _drive_bots(dt: float) -> void:
	super._drive_bots(dt)
	if phase == "done":
		return
	_bot_t_shot += dt
	for pid in _shot_bots:
		game.inputs[pid] = bot_input(pid, _bot_t_shot)
	if not _shot_bots.is_empty() and _arg("ron-bot-host") != "":
		game.inputs[1] = bot_input(1, _bot_t_shot)
	_lab_drive(dt)
	_hold_seekers()


## While hiders hide, the seeker can't move or press anything and stays on the counting spot.
func _hold_seekers() -> void:
	if not hiding():
		return
	for k in _its.size():
		var p = _player(_its[k])
		if p == null:
			continue
		var inp: Dictionary = game.inputs.get(p.peer_id, {})
		if Net.lab == "ron_blind":
			lab_m["_tried"] = bool(lab_m.get("_tried", false)) or (inp.get("m", Vector2.ZERO) as Vector2).length() > 0.1
		game.inputs[p.peer_id] = {"m": Vector2.ZERO, "r": Vector2.ZERO, "a": Vector3(0, 0, -1), "b": 0}
		var spot := _count_spot(k)
		if p.grab_target != null:
			p._release()
		if _flat(p.global_position, spot) > 0.35 or p.global_position.y > 2.0:
			respawn(p, spot)
		p.facing = Vector3(0, 0, -1)


func end_round(winners: Array) -> void:
	if phase != "play":
		return
	var it_won := not winners.is_empty() and is_it(winners[0])
	_side["it" if it_won else "crowd"] += 1
	for pid in winners:
		if not is_it(pid):
			survived[pid] = survived.get(pid, 0) + 1
	if Net.lab == "smoke":
		_smoke["found"] = int(_smoke.get("found", 0)) + found.size()
	super.end_round(winners)
	_lab_round_end(winners, it_won)


# ================================================================== the game (server)

func round_tick(dt: float) -> void:
	_play_t += dt
	if not _released and _play_t >= HEADSTART:
		_released = true
		game.announce("READY OR NOT, HERE I COME!", true)
		for p in _seekers():
			_sound("jingle", p.global_position, 1.2, 0.8)
	for p in players():
		_trampoline(p, dt)
	if _released:
		_tick_tags()
		_tick_noise(dt)
	_lab_measure(dt)
	if phase == "play" and _released and _hiders().is_empty() and not _present_its().is_empty():
		game.announce("EVERYONE FOUND!", true)
		end_round(_present_its())


func _trampoline(p, dt: float) -> void:
	var pid: int = p.peer_id
	_tramp_cd[pid] = maxf(0.0, float(_tramp_cd.get(pid, 0.0)) - dt)
	var feet: float = p.global_position.y - 0.85
	if _flat(p.global_position, TRAMP) < TRAMP_R - 0.1 and feet > TRAMP_TOP - 0.2 and feet < TRAMP_TOP + 0.35 \
			and p.linear_velocity.y < 1.5 and _tramp_cd[pid] <= 0.0 and p.vehicle == null:
		p.linear_velocity = Vector3(p.linear_velocity.x, TRAMP_VY, p.linear_velocity.z)
		_tramp_cd[pid] = 0.6
		_sound("jump", p.global_position, 1.0, 0.7)


## A seeker (or helper) holding a hider tags him: he joins the hunt.
func _tick_tags() -> void:
	for s in _seekers():
		var t = s.grab_target
		if t == null or not is_instance_valid(t) or not t.has_meta("is_player"):
			continue
		var hid: int = int(t.peer_id)
		if is_seeker(hid):
			continue
		_tag(hid, s.peer_id)
		s._release()


func _tag(hid: int, by: int) -> void:
	if found.has(hid):
		return
	if found.is_empty():
		first_found[hid] = first_found.get(hid, 0) + 1
	found.append(hid)
	tags_by[by] = tags_by.get(by, 0) + 1
	var h = _player(hid)
	if h != null:
		_sound("poof", h.global_position + Vector3.UP * 0.5, 1.3, 1.1)
		_fx_all("_c_puff", [h.global_position + Vector3.UP * 0.6, "tag"])
		h.knock(0.6)
	if _bs.has(hid):
		_bs.erase(hid)
	var left := _hiders().size()
	game.announce("FOUND %s! (by %s)  %d still hiding" % [_nm(hid), _nm(by), left], left > 0)
	lab_m["tags"] = int(lab_m.get("tags", 0)) + 1


## Moving in foliage or sprinting near a seeker makes noise everyone can see and hear.
func _tick_noise(dt: float) -> void:
	_noises = _noises.filter(func(n): return _now - float(n["t"]) < 4.0)
	var seekers := _seekers()
	for h in _hiders():
		var pid: int = h.peer_id
		_noise_cd[pid] = float(_noise_cd.get(pid, 0.0)) - dt
		if float(_noise_cd[pid]) > 0.0:
			continue
		var pos: Vector3 = h.global_position
		var sp := Vector2(h.linear_velocity.x, h.linear_velocity.z).length()
		var cov := cover_at(pos)
		var kind := ""
		var r := 0.0
		if leafy(cov) and sp > RUSTLE_SPEED:
			kind = "rustle"
			r = RUSTLE_R
		elif sp > STEP_SPEED:
			kind = "step"
			r = STEP_R
		elif voice_level(pid) > TALK_LEVEL:
			kind = "rustle"   # talking gives you away (bots never talk)
			r = TALK_R
		if kind == "":
			continue
		var near := false
		for s in seekers:
			if s.global_position.distance_to(pos) < r:
				near = true
		if not near:
			continue
		_noise_cd[pid] = NOISE_CD
		if r == TALK_R:
			lab_m["talk_noises"] = int(lab_m.get("talk_noises", 0)) + 1
		_noises.append({"pos": pos, "t": _now})
		if kind == "rustle":
			rustles[pid] = rustles.get(pid, 0) + 1
		lab_m["noises"] = int(lab_m.get("noises", 0)) + 1
		_fx_all("_c_noise", [kind, pos])


func round_lines() -> Array:
	var out: Array = []
	if hiding():
		out.append("Hiding time: %d" % ceili(HEADSTART - _play_t + (_phase_t if phase == "countdown" else 0.0)))
	var hn: Array = []
	for h in _hiders():
		hn.append(str(h.pname))
	out.append("Still hidden: %d" % hn.size())
	if not found.is_empty():
		var fn: Array = []
		for pid in found:
			fn.append(_nm(pid))
		out.append("Found: " + ", ".join(PackedStringArray(fn)))
	return out


func hud() -> Dictionary:
	var d := super.hud()
	if phase == "play" and not _released:
		d["center"] = "READY OR NOT...  %d" % ceili(HEADSTART - _play_t)
	return d


func extra_results() -> Array:
	var lines: Array = ["Seeker rounds: %d   Hider rounds: %d" % [_side["it"], _side["crowd"]]]
	award(lines, tags_by, "Bloodhound: %s (%d tags)")
	award(lines, survived, "Ghost: %s (%d rounds never found)")
	award(lines, rustles, "Loudest leaves: %s (%d rustles)", "shame")
	award(lines, first_found, "Found first: %s (%d times)", "shame")
	return lines


# ================================================================== sync + client side

func _broadcast_state() -> void:
	var hl := 0.0
	if phase == "countdown":
		hl = HEADSTART + _phase_t
	elif phase == "play" and not _released:
		hl = HEADSTART - _play_t
	_fx_all("_c_state", [{"its": _its, "f": found, "hl": snappedf(hl, 0.1), "hide": hiding(), "ph": phase, "n": round_n}])


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_state(d: Dictionary) -> void:
	_cl = d


@rpc("authority", "call_remote", "unreliable")
func _c_sound(event: String, pos: Vector3, size: float, pitch: float) -> void:
	Audio.at(event, pos, size, pitch)


@rpc("authority", "call_remote", "unreliable")
func _c_noise(kind: String, pos: Vector3) -> void:
	if kind == "rustle":
		_play_rustle(pos)
		_c_puff(pos + Vector3.UP * 0.9, "leaf")
	else:
		Audio.at("impact_light", pos, 0.9, 1.3)
		_c_puff(pos + Vector3.DOWN * 0.7, "dust")


@rpc("authority", "call_remote", "unreliable")
func _c_puff(pos: Vector3, kind: String) -> void:
	if Net.dedicated or not is_inside_tree():
		return
	var cols: Array
	var o := {"one_shot": true, "burst": 0.95, "life": 0.9, "sphere": 0.5, "spread": 80.0, "grav": Vector3(0, -2.5, 0), "damp": 2.0}
	match kind:
		"leaf":
			cols = [[0.0, Color(0.35, 0.65, 0.25, 0.95)], [1.0, Color(0.3, 0.5, 0.2, 0.0)]]
			o.merge({"amount": 16, "vel": [2.0, 4.0], "scale": [0.15, 0.3], "colors": cols})
		"dust":
			cols = [[0.0, Color(0.75, 0.68, 0.55, 0.7)], [1.0, Color(0.7, 0.65, 0.55, 0.0)]]
			o.merge({"amount": 10, "vel": [0.8, 1.6], "scale": [0.3, 0.6], "colors": cols, "grav": Vector3(0, 0.5, 0)})
		_:
			cols = [[0.0, Color(1.0, 0.6, 0.15, 0.95)], [1.0, Color(1.0, 0.9, 0.4, 0.0)]]
			o.merge({"amount": 20, "vel": [2.5, 4.5], "scale": [0.15, 0.3], "colors": cols})
	var p := Fx.emitter(o)
	add_child(p)
	p.global_position = pos
	p.emitting = true
	p.finished.connect(p.queue_free)


## The rustle is this game's own sound (rustle.ogg, filtered noise), loaded from raw bytes so it works in
## content updates too.
func _play_rustle(pos: Vector3) -> void:
	if Net.dedicated or not is_inside_tree():
		return
	if _rustle_stream == null:
		var bytes := FileAccess.get_file_as_bytes("res://games/ready_or_not/rustle.ogg")
		if bytes.is_empty():
			Audio.at("poof", pos, 0.8, 1.6)
			return
		_rustle_stream = AudioStreamOggVorbis.load_from_buffer(bytes)
		for k in 4:
			var ap := AudioStreamPlayer3D.new()
			ap.bus = "SFX" if AudioServer.get_bus_index("SFX") >= 0 else "Master"
			ap.unit_size = 6.0
			ap.max_distance = 40.0
			add_child(ap)
			_rustle_players.append(ap)
	var ap: AudioStreamPlayer3D = _rustle_players[_rp_i]
	_rp_i = (_rp_i + 1) % _rustle_players.size()
	ap.stream = _rustle_stream
	ap.global_position = pos
	ap.pitch_scale = randf_range(0.85, 1.2)
	ap.play()


func _my_id() -> int:
	return multiplayer.get_unique_id() if multiplayer.has_multiplayer_peer() else 1


func _cl_seeker(pid: int) -> bool:
	return (_cl.get("its", []) as Array).has(pid) or (_cl.get("f", []) as Array).has(pid)


func prompt_for(p) -> String:
	if _cl.is_empty():
		return ""
	var pid: int = p.peer_id
	var its: Array = _cl.get("its", [])
	if its.is_empty() or _cl.get("ph", "") in ["post", "done"]:
		return ""
	var hl := ceili(float(_cl.get("hl", 0.0)))
	if its.has(pid):
		if _cl.get("hide", false):
			return "=counting %d" % hl
		return ""   # the grab chip shows on a hider
	if (_cl.get("f", []) as Array).has(pid):
		return ""
	if _cl.get("hide", false):
		return "HIDE    %d s" % hl
	var cov := cover_at(p.global_position)
	if cov == "sheet":
		return "=HIDDEN (feet show)"
	if cov != "":
		return "=HIDDEN"
	return "=IN THE OPEN"


func _process(dt: float) -> void:
	if game == null or Net.dedicated or _cl.is_empty():
		return
	var me := _my_id()
	var its: Array = _cl.get("its", [])
	var i_seek := _cl_seeker(me)
	var done: bool = _cl.get("ph", "") == "done"
	_update_blind(its.has(me) and bool(_cl.get("hide", false)) and not done)
	_update_tags(i_seek and not done and not its.is_empty())
	_update_cones(done)
	# Seeker: face the house wall while counting.
	var rn: int = int(_cl.get("n", 0))
	if rn != _cam_round and game.rig != null and not its.is_empty():
		_cam_round = rn
		if its.has(me):
			game.rig.yaw = 0.0
			game.rig.pitch = -10.0
			if game.hud != null:
				game.hud.announce("You're the SEEKER. Count to ten... no peeking!", true)
		else:
			game.rig.yaw = PI
			game.rig.pitch = cam_pitch
	var hide_now: bool = bool(_cl.get("hide", false))
	if game.rig != null and its.has(me):
		if hide_now:
			game.rig.yaw = 0.0
		elif _was_hiding:
			game.rig.yaw = PI   # eyes open: turn around to the yard
			game.rig.pitch = cam_pitch
	_was_hiding = hide_now


func _update_blind(on: bool) -> void:
	if _blind == null:
		if not on:
			return
		_blind = CanvasLayer.new()
		_blind.layer = 0
		add_child(_blind)
		var bg := ColorRect.new()
		bg.color = Color(0.02, 0.02, 0.04, 1.0)
		bg.mouse_filter = Control.MOUSE_FILTER_IGNORE
		bg.set_anchors_preset(Control.PRESET_FULL_RECT)
		_blind.add_child(bg)
		var box := VBoxContainer.new()
		box.set_anchors_preset(Control.PRESET_CENTER)
		box.mouse_filter = Control.MOUSE_FILTER_IGNORE
		box.alignment = BoxContainer.ALIGNMENT_BEGIN
		bg.add_child(box)
		box.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
		box.anchor_top = 0.6   # below the HUD's centre banner
		_blind_lbl = Label.new()
		_blind_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		_blind_lbl.add_theme_font_size_override("font_size", 64)
		_blind_lbl.add_theme_color_override("font_color", Color(1.0, 0.85, 0.4))
		box.add_child(_blind_lbl)
		_blind_sub = Label.new()
		_blind_sub.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		_blind_sub.add_theme_font_size_override("font_size", 26)
		_blind_sub.add_theme_color_override("font_color", Color(0.75, 0.78, 0.9))
		_blind_sub.text = "Eyes shut, face the wall. Listen to where they run."
		box.add_child(_blind_sub)
	_blind.visible = on
	if on:
		var hl := ceili(float(_cl.get("hl", 0.0)))
		_blind_lbl.text = "COUNTING...  %d" % hl if hl > 0 else "READY OR NOT..."


## Seekers never see an unfound hider's name tag (it would poke out of the bush). Render layer 0 = drawn
## by no camera; player.gd only ever changes the tag's visible/modulate, so this sticks.
func _update_tags(i_seek: bool) -> void:
	var want := {}
	if i_seek:
		for p in game.players_by_peer.values():
			if is_instance_valid(p) and not _cl_seeker(p.peer_id) and p.peer_id != _my_id():
				want[p.peer_id] = p
	for pid in _tag_hidden.keys():
		if not want.has(pid):
			var l = _tag_hidden[pid]
			if l != null and is_instance_valid(l):
				l.layers = 1
			_tag_hidden.erase(pid)
	for pid in want:
		var l = want[pid].get("_label")
		if l is Label3D:
			l.layers = 0
			_tag_hidden[pid] = l


func is_tag_hidden(pid: int) -> bool:
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p):
		return false
	var l = p.get("_label")
	return l is Label3D and (l as Label3D).layers == 0


## Seekers and helpers wear a traffic-cone hat (no floating text needed).
func _update_cones(done: bool) -> void:
	for pid in _cones.keys():
		var p = game.players_by_peer.get(pid)
		if done or p == null or not is_instance_valid(p) or not _cl_seeker(pid):
			_cones[pid].queue_free()
			_cones.erase(pid)
	if done:
		return
	for p in game.players_by_peer.values():
		if not is_instance_valid(p) or not _cl_seeker(p.peer_id):
			continue
		var c: MeshInstance3D = _cones.get(p.peer_id)
		if c == null:
			c = _make_cone((_cl.get("its", []) as Array).has(p.peer_id))
			_cones[p.peer_id] = c
		var px := Interp.drawn(p)
		c.global_position = px.origin + Vector3.UP * 1.12
		c.rotation = Vector3(0, px.basis.get_euler().y, 0)


func _make_cone(big: bool) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	var cm := CylinderMesh.new()
	cm.top_radius = 0.03
	cm.bottom_radius = 0.24 if big else 0.18
	cm.height = 0.5 if big else 0.36
	cm.radial_segments = 12
	mi.mesh = cm
	mi.material_override = Build.mat(Color(1.0, 0.45, 0.08))
	var band := MeshInstance3D.new()
	var bm := CylinderMesh.new()
	bm.top_radius = cm.bottom_radius * 0.62
	bm.bottom_radius = cm.bottom_radius * 0.72
	bm.height = cm.height * 0.16
	bm.radial_segments = 12
	band.mesh = bm
	band.material_override = Build.mat(WHITE)
	band.position = Vector3(0, cm.height * 0.08, 0)
	mi.add_child(band)
	mi.top_level = true
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(mi)
	return mi


func _exit_tree() -> void:
	for pid in _tag_hidden:
		var l = _tag_hidden[pid]
		if l != null and is_instance_valid(l):
			l.layers = 1
	_tag_hidden.clear()


# ================================================================== bots

func bot_input(pid: int, t: float) -> Dictionary:
	var p = _player(pid)
	if p == null:
		return {}
	if is_seeker(pid):
		return _bot_seeker(pid, p, t)
	return _bot_hider(pid, p, t)


func _brain(pid: int) -> Dictionary:
	if not _bs.has(pid):
		_bs[pid] = {"spot": -1, "leg": 0, "flee_from": 0, "re": 0.0, "tgt": 0, "goal": Vector3.INF, "visited": [], "stuck": 0.0, "noise_t": -10.0}
	return _bs[pid]


func _spot_pos(i: int) -> Vector3:
	var s: Array = SPOTS[i]
	return Vector3(s[0], 0, s[1])


func _spot_via(i: int) -> Vector3:
	var s: Array = SPOTS[i]
	return Vector3(s[2], 0, s[3]) if float(s[2]) < 90.0 else Vector3.INF


## Walk toward goal (via an approach point first if far from it), with a jump when stuck.
func _steer(br: Dictionary, p, goal: Vector3, via: Vector3, sprint: bool) -> Dictionary:
	var pos: Vector3 = p.global_position
	var to := goal
	if via != Vector3.INF and _flat(pos, goal) > 1.2 and _flat(pos, via) > 0.7 and int(br.get("leg", 0)) == 0:
		to = via
	elif via != Vector3.INF and _flat(pos, via) <= 0.7:
		br["leg"] = 1
	# Leaving the shed: out through the door first (it only has one).
	if cover_at(pos) == "shed" and cover_at(Vector3(goal.x, 0.9, goal.z)) != "shed":
		to = SHED + Vector3(-SHED_SIZE.x * 0.5 - 0.8, 0, 0) if pos.x < SHED.x - 0.6 else SHED + Vector3(-SHED_SIZE.x * 0.5 + 0.4, 0, 0)
	var d := Vector2(to.x - pos.x, to.z - pos.z)
	if d.length() < 0.35:
		return {"m": Vector2.ZERO, "a": p.facing, "b": 0}
	var m := d.normalized() * clampf(d.length() / 1.2, 0.25, 1.0)
	var b := 16 if sprint and d.length() > 2.0 else 0
	var hv := Vector2(p.linear_velocity.x, p.linear_velocity.z).length()
	br["stuck"] = float(br["stuck"]) + 0.0167 if hv < 0.4 else 0.0
	if float(br["stuck"]) > 0.8:
		b |= 1
		br["stuck"] = 0.0
		m = m.rotated(randf_range(-1.2, 1.2))
	return {"m": m, "r": m, "a": Vector3(m.x, 0, m.y), "b": b}


func _bot_hider(pid: int, p, _t: float) -> Dictionary:
	var br := _brain(pid)
	var pos: Vector3 = p.global_position
	if int(br["spot"]) < 0:
		_pick_spot(pid, br, pos, false)
	# Flee if a seeker comes really close (once per approach, coin flip).
	var near = null
	for s in _seekers():
		if _flat(s.global_position, pos) < 2.9:
			near = s
	if near != null and int(br["flee_from"]) == 0 and _released:
		br["flee_from"] = near.peer_id if randf() < 0.4 else -1
		if int(br["flee_from"]) > 0:
			_pick_spot(pid, br, near.global_position, true)
	elif near == null:
		br["flee_from"] = 0
	var i: int = br["spot"]
	var sprint := hiding() or int(br["flee_from"]) > 0
	return _steer(br, p, _spot_pos(i), _spot_via(i), sprint)


func _pick_spot(pid: int, br: Dictionary, from: Vector3, far: bool) -> void:
	if int(br["spot"]) >= 0:
		_taken.erase(int(br["spot"]))
	var best := -1
	var score := -INF
	for i in SPOTS.size():
		if _taken.has(i) or i == int(br["spot"]):
			continue
		var sc := randf() * 10.0
		if far:
			sc = _flat(_spot_pos(i), from) + randf() * 4.0
		if sc > score:
			score = sc
			best = i
	if best < 0:
		best = randi() % SPOTS.size()
	br["spot"] = best
	br["leg"] = 0
	_taken[best] = pid


## Can a bot seeker see this hider? Close = always; otherwise not inside cover, in range, line of sight.
func bot_sees(s, h) -> bool:
	var d: float = s.global_position.distance_to(h.global_position)
	if d < BOT_TOUCH_R:
		return true
	var cov := cover_at(h.global_position)
	if cov == "sheet":
		return d < SHEET_SEE_R
	if cov != "" or d > BOT_SEE_R:
		return false
	var rq := PhysicsRayQueryParameters3D.create(s.global_position + Vector3.UP * 0.7, h.global_position + Vector3.UP * 0.3)
	rq.collision_mask = 1
	rq.exclude = [s.get_rid(), h.get_rid()]
	return s.get_world_3d().direct_space_state.intersect_ray(rq).is_empty()


func _bot_seeker(pid: int, p, _t: float) -> Dictionary:
	var br := _brain(pid)
	if hiding():
		return {"m": Vector2.ZERO, "b": 0}
	var pos: Vector3 = p.global_position
	br["re"] = float(br["re"]) - 0.0167
	var tgt = _player(int(br["tgt"]))
	if tgt != null and is_seeker(tgt.peer_id):
		tgt = null
	if float(br["re"]) <= 0.0:
		br["re"] = 0.25
		tgt = null
		var bd := INF
		for h in _hiders():
			if bot_sees(p, h):
				var d: float = h.global_position.distance_to(pos)
				if d < bd:
					bd = d
					tgt = h
		br["tgt"] = tgt.peer_id if tgt != null else 0
		if tgt == null:
			# A fresh noise nearby beats the sweep.
			for n in _noises:
				if float(n["t"]) > float(br["noise_t"]) and _flat(n["pos"], pos) < 18.0:
					br["noise_t"] = n["t"]
					br["goal"] = n["pos"]
					br["leg"] = 0
	if tgt != null:
		var out := _steer(br, p, tgt.global_position, Vector3.INF, true)
		if tgt.global_position.distance_to(pos) < 2.2:
			out["b"] = int(out["b"]) | 2
			var to: Vector3 = tgt.global_position - pos
			out["a"] = to.normalized()
			out["m"] = Vector2(to.x, to.z).normalized()
		return out
	var goal: Vector3 = br["goal"]
	if goal == Vector3.INF or _flat(goal, pos) < 0.9:
		if goal != Vector3.INF:
			(br["visited"] as Array).append(goal)
		goal = _next_sweep(pid, br, pos)
		br["goal"] = goal
		br["leg"] = 0
	var via := Vector3.INF
	for i in SPOTS.size():
		if _spot_pos(i).is_equal_approx(Vector3(goal.x, 0, goal.z)):
			via = _spot_via(i)
	return _steer(br, p, goal, via, false)


func _next_sweep(pid: int, br: Dictionary, pos: Vector3) -> Vector3:
	var visited: Array = br["visited"]
	var best := Vector3.INF
	var bd := INF
	for i in SPOTS.size():
		var sp := _spot_pos(i)
		var seen := false
		for v in visited:
			if _flat(v, sp) < 1.0:
				seen = true
		if seen:
			continue
		var d := _flat(sp, pos) + float((pid * 7 + i * 13) % 5)
		if d < bd:
			bd = d
			best = sp
	if best == Vector3.INF:
		visited.clear()
		return _spot_pos(randi() % SPOTS.size())
	return best


# ================================================================== labs

func _lab_drive(_dt: float) -> void:
	# Scripted hiders stay put from the very start (the countdown too).
	match Net.lab:
		"ron_hide": game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
		"ron_tag": game.inputs[900] = {"m": Vector2.ZERO, "b": 0}
		"ron_blind":
			game.inputs[900] = {"m": Vector2.ZERO, "b": 0}
			game.inputs[901] = {"m": Vector2.ZERO, "b": 0}
	if not Net.lab.begins_with("ron_") or phase != "play":
		return
	var host = _player(1)
	match Net.lab:
		"ron_blind":
			for pid in [900, 901]:
				game.inputs[pid] = {"m": Vector2.ZERO, "b": 0}
			if _released:
				game.inputs[1] = {"m": Vector2.ZERO, "b": 0}   # stand still: both hiders stay within 11 m
			else:
				game.inputs[1] = {"m": Vector2(0.7, 0.7), "b": 16 | 1 | (2 if fmod(_play_t, 1.0) < 0.5 else 0)}
		"ron_tag":
			game.inputs[900] = {"m": Vector2.ZERO, "b": 0}
			var bot = _player(900)
			if host != null and bot != null:
				var to: Vector3 = bot.global_position - host.global_position
				var m := Vector2(to.x, to.z).normalized()
				game.inputs[1] = {"m": m, "a": to.normalized(), "b": 2 if to.length() < 2.0 else 0}
		"ron_hide":
			var bot = _player(900)
			var c := Vector3(BUSHES[4][0], 0, BUSHES[4][1])
			if bot != null and _released:
				var rel: Vector3 = bot.global_position - c
				var ang := atan2(rel.z, rel.x) + 0.6   # always a point on the circle a bit ahead: circles, never cuts through
				var goal := c + Vector3(cos(ang), 0, sin(ang)) * 3.2
				var to: Vector3 = goal - bot.global_position
				var m := Vector2(to.x, to.z).limit_length(1.0)
				game.inputs[900] = {"m": m, "a": Vector3(m.x, 0, m.y), "b": 0}
			var ht := _play_t - HEADSTART
			var hm := Vector2.ZERO
			if ht > 7.0 and ht < 7.35:
				hm = Vector2(0.4, 0)
			elif ht >= 7.35 and ht < 7.7:
				hm = Vector2(-0.4, 0)
			game.inputs[1] = {"m": hm, "b": 0}


func _lab_measure(_dt: float) -> void:
	if not Net.lab.begins_with("ron_"):
		return
	var host = _player(1)
	var ht := _play_t - HEADSTART
	match Net.lab:
		"ron_blind":
			if host == null:
				return
			if not _released:
				lab_m["seeker_moved_m"] = maxf(float(lab_m.get("seeker_moved_m", 0.0)), _flat(host.global_position, _count_spot(0)))
				if _play_t > 5.0 and not lab_m.has("blackout_during_count"):
					lab_m["blackout_during_count"] = _blind != null and _blind.visible
					lab_m["count_shown"] = _blind_lbl.text if _blind_lbl != null else ""
			elif ht > 1.5:
				lab_m["blackout_after"] = _blind != null and _blind.visible
				var near := 0
				var hidden := 0
				for pid in [900, 901]:
					var b = _player(pid)
					if b != null and b.global_position.distance_to(host.global_position) < 11.0:
						near += 1
						if is_tag_hidden(pid):
							hidden += 1
				lab_m["hiders_within_11m"] = near
				lab_m["hider_tags_hidden"] = hidden
				lab_m["seeker_tried_to_move"] = bool(lab_m.get("_tried", false))
				if not lab_m.get("blackout_during_count", false) or lab_m["blackout_after"] or float(lab_m["seeker_moved_m"]) > 0.4 \
						or near < 1 or hidden != near or not lab_m["seeker_tried_to_move"]:
					lab_m["FAIL"] = "seeker could see / move during the count, or hider tags showed"
				lab_report()
		"ron_tag":
			if _released and ht > 12.0:
				lab_m["FAIL"] = "the seeker never tagged the hider"
				lab_report()
		"ron_hide":
			var bot = _player(900)
			if host == null or bot == null or not _released:
				return
			var d := _flat(bot.global_position, host.global_position)
			if ht > 3.0:
				lab_m["closest_m"] = minf(float(lab_m.get("closest_m", 99.0)), d)
				if bot_sees(bot, host):
					lab_m["seen_ticks"] = int(lab_m.get("seen_ticks", 0)) + 1
			if ht < 7.0:
				lab_m["noise_while_still"] = int(lab_m.get("noises", 0))
			if ht > 9.0 and not lab_m.has("noise_after_move"):
				lab_m["noise_after_move"] = int(lab_m.get("noises", 0))
			lab_m["host_cover"] = cover_at(host.global_position)


func _lab_round_end(winners: Array, it_won: bool) -> void:
	match Net.lab:
		"ron_tag":
			lab_m["winner"] = "seeker" if it_won else "hiders"
			lab_m["found"] = found.size()
			lab_m["tag_s_after_release"] = snappedf(_play_t - HEADSTART, 0.01)
			if not it_won or found.size() != 1:
				lab_m["FAIL"] = "a grab didn't tag the hider / win the round"
			lab_report()
		"ron_hide":
			lab_m["winner"] = "hiders" if not it_won else "seeker"
			lab_m["host_won"] = winners.has(1)
			if not winners.has(1) or int(lab_m.get("seen_ticks", 0)) > 0 or int(lab_m.get("noise_while_still", 0)) != 0 \
					or int(lab_m.get("noise_after_move", 0)) < 1 or float(lab_m.get("closest_m", 99.0)) > 4.0:
				lab_m["FAIL"] = "a still hidden hider should survive (and only rustle when moving)"
			lab_report()
		"ron_match":
			lab_m["players"] = everyone().size()
			lab_m["seekers"] = _its.size()
			lab_m["r%d" % round_n] = ("seeker" if it_won else "hiders") + " (%d found, %d left)" % [found.size(), _hiders().size()]
			lab_m["noises"] = int(lab_m.get("noises", 0))
			if round_n >= ROUNDS:
				var w := match_winners()
				lab_m["match_winners"] = w.size()
				if w.is_empty() or _its.size() != 2:
					lab_m["FAIL"] = "no match winner (or not two seekers with 8 players)"
				lab_report()


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## Back to the start (round_spawn). The seeker waits out the countdown at the counting spot anyway.
func unstuck_allowed(p) -> String:
	if is_it(p.peer_id) and not _released:
		return "No peeking: wait until you're released."
	return ""
