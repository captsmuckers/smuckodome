extends "res://scripts/modes/round_mode.gd"
## DRIVEWAY AVALANCHE: a SmuckoDome mini-game (1 vs All, best of 3). Made with the mini-game kit: docs/MINIGAMES.md.
## Brief: jobs/driveway_avalanche.md.
##
## The IT (7+ players: two ITs) stands on the landing at the top of a steep hillside driveway, in front of
## the garage, with a pile of junk. Everyone else starts down on the street and climbs. Anyone who reaches the
## top and tags an IT (bump into them, or {slap} them from a step away) wins the round for all the climbers.
## The IT wins the round if the clock runs out.
##
## The IT: {slap} rolls the selected junk down the driveway where the camera looks (a dotted guide shows the
## line), {use} cycles BIN / TYRE / BEACH BALL / GRILL (each has its own cooldown and feel), {grab} drops the
## FRIDGE (huge, wide, long cooldown). When a climber is right in front of the IT on the landing, {slap} is a
## SHOVE instead (its own cooldown), the last line of defence. The IT can't leave the landing.
## Climbers: rolling junk that touches you bowls you over and you slide back down a few metres; you then get a
## short grace period (no hits) so nobody is pinned at the bottom. Cover: the parked car (junk bounces off it),
## the fence along the right edge of the driveway with the lawn and bushes behind it (slower, safer), the
## hedge near the top-right. You can {grab} light junk (bin, tyre, beach ball) to catch it: caught junk is harmless.
##
## NOTE FOR THE MAINTAINER: timeout_winners() is overridden on purpose. The kit's 1-vs-All default gives the
## timeout to the crowd; here the crowd must *do* something (tag the IT) and the IT wins by holding out.
##
## What to tune: JUNK (cooldowns, hit size, knockdown time, push), SLIDE_F / SLIDE_MAX / IMMUNE (how far a hit sends
## you, ~5 m for a bin, and the grace after), SHOVE_* (the IT's defence at the top: the biggest balance lever),
## UP_WALK / UP_SPRINT (the uphill speed cap that makes it "steep"), TAG_R / TAG_SLAP_R, ROUND_TIME, RISE / LEN,
## _rate() (cooldowns scale with climbers per IT). Bot matches came out roughly even (IT won ~7 of 15 rounds in
## one batch of 5 matches with these numbers), but it swings a lot with SHOVE_CD and IMMUNE.
## A solo host (or the vote picture) gets a self-rolling "demo avalanche" until a second player joins.
## Labs: da_hit (a rolled bin and then the fridge knock a climber down and he slides back), da_top (reaching the
## top and tagging the IT wins the round for the climbers), da_match (a whole bot match ends with a winner),
## da_scale (12 players: two ITs, faster junk, the round ends), da_rules (shove reach and grace, junk rate floor, card).
## Debug (screenshots): --da-host-it (host is IT), --da-bots=N (N extra bot players), --da-bot-host (a bot plays the host).
## Not done / ideas: no dedicated rumble/roll sound (uses "impact"/"oof"/"boom" from audio/). The roll guide is drawn
## client-side from your own camera, so it is exact for you; the server uses your last sent aim.

const META := {
	"id": "driveway_avalanche",
	"name": "DRIVEWAY AVALANCHE",
	"type": "1 vs All",
	"quick": true,
	"players": [3, 16],
	"author": "Claude",
	"card": {
		"goal": "Climbers: tag the IT at the top of the driveway. IT: roll junk down and hold out.",
		"how": [
			"Climbers: reach the top and tag the IT ({slap} or bump). One tag wins the round for every climber.",
			"Junk bowls you over and you slide back. Use the car and the fence; {grab} catches a bin, tyre or beach ball.",
			"IT: {slap} rolls junk where you look, {use} picks BIN / TYRE / BEACH BALL / GRILL, {grab} drops the FRIDGE; {slap} shoves a climber who reaches you.",
			"The IT wins if the clock (45 s) runs out. 3 rounds, IT points.",
		],
		"tip": "The fridge flattens its whole lane. Everyone knows when it's coming. Nobody moves anyway.",
		"score": "Climbers: one tag on the IT wins the round. IT: last 45 s, worth 2 points. {rounds}.",
		"controls": [["{move}", "Climb"], ["{slap}", "Tag the IT (IT: roll junk)"], ["{grab}", "Catch junk (IT: drop the fridge)"], ["{use}", "IT: pick the junk"], ["{sprint}", "Climb faster"], ["{jump}", "Jump"]],
		"team": "1 vs All",
	},
	"settings": [
		{"use": "it", "label": "IT", "applies": "level", "choices": [["fair", "FAIR TURNS"], ["random", "RANDOM"]], "help": "Who stands at the top: fewest turns first, or anyone."},
		{"use": "rounds", "choices": [[1, "1 ROUND"], [3, "3 ROUNDS"], [5, "5 ROUNDS"]], "help": "Every round has a new IT; points add up over all of them."},
		{"use": "bots"},
	],
	"shot_cam": "13,15,24,0,5,-6",
	"labs": ["da_hit", "da_top", "da_match", "da_scale", "da_rules", "driveway_avalanche_settings"],
}

const Audio = preload("res://scripts/audio.gd")
const ModelHull = preload("res://scripts/model_hull.gd")
const Interp = preload("res://scripts/interp.gd")   # where bodies are drawn (physics interpolation)

# ---------------------------------------------------------------- tuning knobs
const ROUND_TIME := 45.0
## Junk the IT can roll. cd = cooldown (s), r = hit radius, ko = knockdown (s), push = slide-back speed (m/s),
## speed = launch speed (m/s).
const JUNK := {
	"bin": {"label": "BIN", "cd": 0.85, "r": 0.6, "ko": 1.2, "push": 7.0, "speed": 10.0},
	"tyre": {"label": "TYRE", "cd": 0.7, "r": 0.55, "ko": 1.0, "push": 6.0, "speed": 12.0},
	"ball": {"label": "BEACH BALL", "cd": 0.4, "r": 0.65, "ko": 0.6, "push": 3.5, "speed": 8.0},
	"grill": {"label": "GRILL", "cd": 1.6, "r": 0.65, "ko": 1.5, "push": 8.0, "speed": 8.0},
	"fridge": {"label": "FRIDGE", "cd": 8.0, "r": 0.75, "ko": 2.0, "push": 8.0, "speed": 8.0},
}
const MENU := ["bin", "tyre", "ball", "grill"]
const HIT_SPEED := 2.2      # junk slower than this is harmless
const SLIDE_F := 2.0        # extra downhill accel (m/s^2) while you're bowled over
const SLIDE_MAX := 6.0      # but never faster than this (m/s): a hit costs a few metres, not the whole hill
const IMMUNE := 0.8         # grace after you get back up: junk can't bowl you over
const SPREAD_DEG := 38.0    # how far off straight-down the IT can aim
const SHOVE_R := 2.6          # (review 3.22 S1 said 1.6, was 3.0: 1.6 is inside a slap-tag (TAG_SLAP_R 2.0), so the IT never
                              # got a shove in; 0.6 m past it, with a longer cooldown and the grace, it can't pin one climber)
const SHOVE_CD := 3.0         # (was 1.5); scaled by _rate() like the junk, and never on a climber in their grace
const SHOVE_KO := 1.4
const UP_WALK := 3.2         # it's steep: top uphill speed on the slope (m/s)...
const UP_SPRINT := 4.0       # ...and sprinting
const TAG_R := 1.2          # bump into the IT
const TAG_SLAP_R := 2.0     # or slap them from here
const MAX_JUNK := 26
const JUNK_LIFE := 10.0

# ---------------------------------------------------------------- the hill (x: -8..8; street at +z, garage at -z)
const HALF_X := 8.0
const LEN := 30.0           # horizontal length of the slope
const RISE := 9.0           # height of the landing (~16.7 degrees)
const Z_BOT := 15.0         # foot of the driveway
const Z_TOP := -15.0        # the lip
const LAND_BACK := -21.0    # landing ends at the garage door
const STREET_Z := 21.0
const PEN_Z := 15.6         # start pen line (closed during the countdown)
const DRIVE_HALF := 3.6     # driveway (concrete) x -3.6..3.6
const FENCE_X := 3.75       # fence along the right edge (lawn behind it)
const FENCE_RUNS := [[10.5, 5.2], [4.2, -1.3], [-2.3, -8.0]]   # world z from..to (gaps between)
const CAR := Vector3(-1.9, 0, 3.0)   # parked car (world x, z)
const HEDGE_Z := -10.2               # hedge across the right lawn (gap at x ~6.4)
const BUSHES := [Vector2(5.4, 9.0), Vector2(7.0, 6.2), Vector2(5.2, 2.8), Vector2(6.9, -0.6), Vector2(5.0, -4.2), Vector2(6.8, -7.0)]
const TREE := Vector2(-6.2, -3.5)
const HOOP := Vector2(-6.6, 7.5)
const IT_SLOTS := [[0.0], [-3.5, 3.5]]
const IT_Z := -16.6
const CONCRETE := Color(0.66, 0.64, 0.6)
const SIDING := Color(0.86, 0.8, 0.68)
const TRIM := Color(0.95, 0.95, 0.92)
const STONE := Color(0.55, 0.52, 0.48)
const HEDGE_GREEN := Color(0.2, 0.45, 0.2)
const BALL_COLS := [Color(1.0, 0.35, 0.4), Color(0.3, 0.6, 1.0), Color(1.0, 0.85, 0.2), Color(0.4, 0.85, 0.45)]
const BIN_COLS := [Color(0.2, 0.45, 0.25), Color(0.2, 0.3, 0.6), Color(0.35, 0.35, 0.38)]

# Bot routes: [x, z, cover?] from the street to the top. Cover stops wait while junk is coming.
const ROUTES := [
	[[0.9, 11.0, false], [0.6, 0.0, false], [0.3, -9.0, false], [0.0, -14.5, false]],
	[[-1.9, 6.6, true], [-4.9, 2.0, false], [-5.6, -8.0, false], [-3.0, -14.5, false]],
	[[5.6, 11.5, false], [6.2, 4.6, true], [6.2, -2.0, true], [6.4, -9.2, true], [6.4, -11.4, false], [4.5, -14.5, false]],
]

# ---------------------------------------------------------------- server state
var _st := {}             # IT pid -> state (see _setup_its)
var _junk: Array = []     # live junk eids, oldest first
var _pen = null
var _imm := {}            # climber pid -> seconds of grace left
var _slide := {}          # climber pid -> seconds of sliding left
var _prev_b := {}
var _bs := {}             # bot brains
var _bc_t := 0.0
var _demo_t := 0.0
var _shot_bots: Array = []
var _bot_t_shot := 0.0
# results
var bowled := {}          # IT pid -> climbers bowled over
var strikes := {}         # IT pid -> 3+ in one throw
var got_bowled := {}      # climber pid -> times
var fridged := {}         # climber pid -> fridge hits
var tags := {}            # climber pid -> tags
var catches := {}         # climber pid -> caught junk
var shoves := {}          # IT pid -> shoves
var _tot_rolls := 0
var _tot_hits := 0
var _side_wins := {"crowd": 0, "it": 0}

# ---------------------------------------------------------------- client state
var _cl := {}
var _cam_round := -1
var _guide: Array = []


func _init() -> void:
	super._init()
	round_time = ROUND_TIME
	cam_dist = 9.0
	cam_pitch = -22.0
	spawn_center = Vector3(0, 1.0, 18.0)
	kill_y = -6.0


# ================================================================== the hill's geometry (every peer)

static func ang() -> float:
	return atan2(RISE, LEN)


static func surface_y(z: float) -> float:
	if z <= Z_TOP:
		return RISE
	if z >= Z_BOT:
		return 0.0
	return RISE * (Z_BOT - z) / LEN


static func slope_pos(x: float, z: float) -> Vector3:
	return Vector3(x, surface_y(z), z)


## Straight down the slope (unit).
static func downhill() -> Vector3:
	var a := ang()
	return Vector3(0, -sin(a), cos(a))


## Slope frame: local y = up from the surface, local z = down the slope; z_world -> local z.
static func lz(z: float) -> float:
	return z / cos(ang())


# ================================================================== the level (every peer)

func build_static() -> void:
	wall_in(Vector3(-23, -6, -29), Vector3(23, 0, 27), 55.0)   # hard walls: nobody leaves the map (playtest 2026-11-28)
	var a_deg := rad_to_deg(ang())
	var slope := sqrt(LEN * LEN + RISE * RISE)
	# Street and front verge.
	Build.box(self, Vector3(HALF_X * 2 + 30, 1, STREET_Z - Z_BOT + 8), Vector3(0, -0.5, (Z_BOT + STREET_Z) * 0.5 + 2), GRASS)
	Build.box(self, Vector3(HALF_X * 2 + 30, 0.05, 5.5), Vector3(0, 0.025, 18.6), Color(0.3, 0.3, 0.32), Vector3.ZERO, false)
	Build.box(self, Vector3(DRIVE_HALF * 2, 0.06, 2.2), Vector3(0, 0.03, 16.0), CONCRETE, Vector3.ZERO, false)
	Build.surround(self, Vector3(0, 0, -3.0), Vector2(HALF_X + 0.6, 24.0), 23, "swe")
	# The hill: one thick slab (its top face is the slope), the landing block behind it.
	var frame := Node3D.new()
	frame.position = Vector3(0, RISE * 0.5, 0)
	frame.rotation_degrees = Vector3(a_deg, 0, 0)
	add_child(frame)
	Build.box(frame, Vector3(HALF_X * 2, 3.0, slope), Vector3(0, -1.5, 0), GRASS)
	Build.box(frame, Vector3(DRIVE_HALF * 2, 0.04, slope), Vector3(0, 0.02, 0), CONCRETE, Vector3.ZERO, false)
	# Lane stripes (where junk tends to go) and paint.
	for lx in [-1.2, 1.2]:
		var k := -slope * 0.5 + 1.0
		while k < slope * 0.5 - 1.0:
			Build.box(frame, Vector3(0.12, 0.02, 1.2), Vector3(lx, 0.05, k), WHITE, Vector3.ZERO, false)
			k += 2.6
	var pl := Build.paint(frame, "SLOW", Vector3(0.0, 0.03, lz(11.0)), 120, Color(1, 1, 1))
	pl.rotation_degrees = Vector3(-90, 0, 0)
	_build_cover(frame)
	_build_top()
	_build_sides()
	Build.board(self, "PRIVATE DRIVE", Vector3(-5.8, 0, 16.2), 0.0, 40)


func _build_cover(frame: Node3D) -> void:
	# Parked car (junk bounces off it; hide on the downhill side).
	var cz := lz(CAR.z)
	# (its own shape: the old 1.9 x 1.35 x 4.2 box was up to 1 m of air over the hood and boot)
	if ModelHull.body(frame, "car/sedan", Vector3(CAR.x, 0.0, cz), Vector3(1.9, 0, 4.2), 180.0, true, {"slice": 0.6, "band": 0.35}) == null:
		Build.collider(frame, Vector3(1.9, 1.35, 4.2), Vector3(CAR.x, 0.68, cz))
	if Build.model(frame, "car/sedan", Vector3(CAR.x, 0.0, cz), Vector3(1.9, 0, 4.2), 180.0, true) == null and not Net.dedicated:
		Build.box(frame, Vector3(1.9, 1.3, 4.2), Vector3(CAR.x, 0.65, cz), Color(0.75, 0.2, 0.2), Vector3.ZERO, false)
	# Fence along the right edge of the driveway, with gaps.
	for run in FENCE_RUNS:
		var z0 := lz(float(run[0]))
		var z1 := lz(float(run[1]))
		Build.fence_wall(frame, Vector3(0.2, 1.2, absf(z0 - z1)), Vector3(FENCE_X, 0.6, (z0 + z1) * 0.5))
	# Hedge across the right lawn near the top, gap at x ~6.4.
	for seg in [[FENCE_X + 0.1, 5.9], [6.9, HALF_X]]:
		var w: float = seg[1] - seg[0]
		var cx: float = (seg[0] + seg[1]) * 0.5
		Build.collider(frame, Vector3(w, 1.5, 0.9), Vector3(cx, 0.75, lz(HEDGE_Z)))
		if Build.model(frame, "platformer/hedge", Vector3(cx, 0, lz(HEDGE_Z)), Vector3(w, 1.5, 0.9), 0.0, true) == null and not Net.dedicated:
			Build.box(frame, Vector3(w, 1.5, 0.9), Vector3(cx, 0.75, lz(HEDGE_Z)), HEDGE_GREEN, Vector3.ZERO, false)
	# Bushes on the lawn behind the fence (upright, so they're world-space).
	for b in BUSHES:
		var bp := slope_pos(b.x, b.y)
		# (the bush's own round shape: the old 0.9 x 1.6 x 0.9 post stood a metre clear of its sides and top)
		ModelHull.solid(self, "nature/plant_bushLarge", bp + Vector3(0, -0.15, 0), Vector3(0, 1.3, 0), b.x * 40.0, false, {"slice": 0.35, "band": 0.25}, [Vector3(0.9, 1.6, 0.9), bp + Vector3(0, 0.5, 0), 0.0])
		if Build.model(self, "nature/plant_bushLarge", bp + Vector3(0, -0.15, 0), Vector3(0, 1.3, 0), b.x * 40.0) == null and not Net.dedicated:
			Build.cyl(self, 0.5, 1.1, bp + Vector3(0, 0.4, 0), HEDGE_GREEN, Vector3.ZERO, false)
	# A tree and a basketball hoop on the left lawn.
	var tp := slope_pos(TREE.x, TREE.y)
	Build.cyl(self, 0.3, 3.0, tp + Vector3(0, 1.0, 0), DARK_WOOD)
	Build.model(self, "nature/tree_oak", tp + Vector3(0, -0.3, 0), Vector3(0, 5.5, 0), 30.0)
	var hp := slope_pos(HOOP.x, HOOP.y)
	Build.cyl(self, 0.08, 3.4, hp + Vector3(0, 1.4, 0), Color(0.3, 0.3, 0.32))
	Build.box(self, Vector3(1.2, 0.8, 0.06), hp + Vector3(0, 3.2, -0.1), WHITE, Vector3.ZERO, false)
	Build.cyl(self, 0.25, 0.04, hp + Vector3(0, 2.9, 0.25), Color(1.0, 0.45, 0.1), Vector3.ZERO, false)
	# Recycling bins by the street (static).
	for k in 2:
		var rp := slope_pos(-5.5 + k * 0.8, 13.4)
		Build.box(self, Vector3(0.65, 1.0, 0.65), rp + Vector3(0, 0.4, 0), BIN_COLS[k])


func _build_top() -> void:
	# Landing block (and the ground under the garage).
	Build.box(self, Vector3(HALF_X * 2, RISE, -(LAND_BACK - Z_TOP) + 8.0), Vector3(0, RISE * 0.5, (Z_TOP + LAND_BACK - 8.0) * 0.5), CONCRETE)
	# Garage and the house behind.
	Build.box(self, Vector3(10.0, 4.0, 6.0), Vector3(-2.0, RISE + 2.0, LAND_BACK - 3.0), SIDING)
	Build.box(self, Vector3(10.6, 0.3, 6.6), Vector3(-2.0, RISE + 4.15, LAND_BACK - 3.0), Color(0.45, 0.3, 0.25))
	Build.box(self, Vector3(4.2, 2.8, 0.08), Vector3(-2.0, RISE + 1.4, LAND_BACK + 0.03), TRIM, Vector3.ZERO, false)
	for i in 6:
		Build.box(self, Vector3(4.2, 0.04, 0.1), Vector3(-2.0, RISE + 0.3 + i * 0.47, LAND_BACK + 0.07), Color(0.8, 0.8, 0.78), Vector3.ZERO, false)
	Build.box(self, Vector3(6.0, 7.0, 6.0), Vector3(6.0, RISE + 3.5, LAND_BACK - 3.0), Color(0.7, 0.78, 0.86))
	for wx in [4.6, 7.4]:
		Build.box(self, Vector3(1.2, 1.1, 0.08), Vector3(wx, RISE + 4.8, LAND_BACK + 0.03), Color(0.55, 0.75, 0.95), Vector3.ZERO, false)
	Build.box(self, Vector3(1.1, 2.2, 0.08), Vector3(6.0, RISE + 1.1, LAND_BACK + 0.03), DARK_WOOD, Vector3.ZERO, false)
	Build.box(self, Vector3(HALF_X * 2, 6.0, 0.4), Vector3(0, RISE + 3.0, LAND_BACK - 6.2), SIDING)   # back wall (nobody walks behind)
	# The junk pile (looks only): spare bins, a tyre stack, a kiddie pool of beach balls, the fridge on a dolly.
	for k in 3:
		Build.cyl(self, 0.45, 0.3, Vector3(-6.6, RISE + 0.15 + k * 0.3, -19.8), Color(0.1, 0.1, 0.11), Vector3.ZERO, false)
	for k in 2:
		Build.box(self, Vector3(0.7, 1.0, 0.7), Vector3(-5.2 + k * 0.8, RISE + 0.5, -20.3), BIN_COLS[k], Vector3.ZERO, false)
	Build.cyl(self, 1.0, 0.3, Vector3(6.2, RISE + 0.15, -19.4), Color(0.3, 0.65, 0.95), Vector3.ZERO, false)
	for k in 4:
		Build.cyl(self, 0.3, 0.6, Vector3(5.9 + (k % 2) * 0.6, RISE + 0.5, -19.7 + (k / 2) * 0.6), BALL_COLS[k], Vector3.ZERO, false)
	Build.box(self, Vector3(0.9, 1.8, 0.8), Vector3(3.6, RISE + 0.95, -20.4), WHITE, Vector3.ZERO, false)
	Build.box(self, Vector3(0.05, 0.7, 0.05), Vector3(3.3, RISE + 1.3, -19.98), Color(0.4, 0.4, 0.42), Vector3.ZERO, false)
	Build.board(self, "THE TOP", Vector3(-7.2, RISE, -15.6), 0.0, 40)
	Build.hint(self, "JUNK PILE", Vector3(5.0, RISE + 1.8, -19.6), 30)


func _build_sides() -> void:
	# Stepped stone retaining walls down both sides, fences on top, and walls that keep junk and people in.
	var z := Z_BOT
	while z > LAND_BACK - 6.0:
		var h := surface_y(z - 1.0) + 0.3
		for sx in [-1.0, 1.0]:
			Build.box(self, Vector3(0.5, h, 2.0), Vector3(sx * (HALF_X + 0.25), h * 0.5, z - 1.0), STONE, Vector3.ZERO, false)
		z -= 2.0
	for sx in [-1.0, 1.0]:
		Build.fence_line(self, Vector3(sx * (HALF_X + 0.2), 0, Z_BOT), Vector3(sx * (HALF_X + 0.2), RISE, Z_TOP), "suburban/fence", 1.75, 1.0)
		Build.fence_line(self, Vector3(sx * (HALF_X + 0.2), RISE, Z_TOP), Vector3(sx * (HALF_X + 0.2), RISE, LAND_BACK), "suburban/fence", 1.75, 1.0)
		Build.collider(self, Vector3(0.4, RISE + 8.0, STREET_Z - LAND_BACK + 8.0), Vector3(sx * (HALF_X + 0.2), (RISE + 8.0) * 0.5 - 1.0, (STREET_Z + LAND_BACK) * 0.5)).set_meta("hitbox_skip", "boundary")   # (invisible on purpose: junk and people stay on the hill)
	# The street's far curb stops runaway junk.
	Build.collider(self, Vector3(HALF_X * 2 + 1.0, 1.2, 0.4), Vector3(0, 0.6, STREET_Z + 0.2)).set_meta("hitbox_skip", "boundary")   # (on purpose: the far curb catches runaway junk)
	Build.fence_wall(self, Vector3(HALF_X * 2, 1.2, 0.2), Vector3(0, 0.6, STREET_Z + 0.5))
	Build.barrier(self, Vector3(HALF_X * 2, 4.0, 0.3), Vector3(0, 2.0, STREET_Z + 0.5))


# ================================================================== helpers

func _player(pid: int):
	var p = game.players_by_peer.get(pid)
	return p if p != null and is_instance_valid(p) else null


## Bots (labs, debug bots) aren't in Net.players: name them from their body (the HUD said "someone").
func pname_of(pid: int) -> String:
	var p = _player(pid) if game != null else null
	return p.pname if p != null else super(pid)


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


func _climbers() -> Array:
	var out: Array = []
	for p in players():
		if not is_it(p.peer_id) and in_round(p.peer_id):
			out.append(p)
	return out


## A climber who joins mid-round sits it out (round machine) across the street, off the driveway.
func bench_spot(_p):
	return Vector3(-7.5, 1.0, 20.0)


func _flat(a: Vector3, b: Vector3) -> float:
	return Vector2(a.x - b.x, a.z - b.z).length()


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


func _street_spot(i: int) -> Vector3:
	return Vector3(-6.0 + (i % 7) * 2.0, 1.0, 17.2 + float(i / 7 % 3) * 1.3)   # 21 spots (16 players)


## Cooldown multiplier: more climbers per IT = faster junk.
func _rate() -> float:
	var its := maxi(_present_its().size(), 1)
	var per := float(_climbers().size()) / its
	return rate_for(per)


## (review 3.22 S2: the floor was 0.5, so 6 climbers got junk every 0.2 s, then twice as slow at 7 with 2 ITs.)
static func rate_for(per_it: float) -> float:
	return clampf(2.6 / maxf(per_it, 0.5), 0.7, 1.3)


## Where the IT would roll junk: the direction (flat, clamped toward the street) from the IT along its aim.
static func roll_dir(from: Vector3, target: Vector3) -> Vector3:
	var d := Vector3(target.x - from.x, 0, target.z - from.z)
	if d.length() < 0.3 or d.z <= 0.05:
		return Vector3.BACK
	d = d.normalized()
	var lim := deg_to_rad(SPREAD_DEG)
	var a := clampf(atan2(d.x, d.z), -lim, lim)
	return Vector3(sin(a), 0, cos(a))


func _aim_point(p, a: Vector3) -> Vector3:
	var head: Vector3 = p.global_position + Vector3.UP * 0.9
	if a.length() < 0.1:
		a = Vector3(0, -0.35, 1)
	var rq := PhysicsRayQueryParameters3D.create(head, head + a.normalized() * 60.0)
	rq.collision_mask = 1
	var ex: Array = []
	for pid in _its:
		var q = _player(pid)
		if q != null:
			ex.append(q.get_rid())
	rq.exclude = ex
	var hit: Dictionary = p.get_world_3d().direct_space_state.intersect_ray(rq)
	return hit["position"] if not hit.is_empty() else head + a.normalized() * 60.0


# ================================================================== round machine hooks

func server_start() -> void:
	match Net.lab:
		"da_hit", "da_top": _lab_bots(1)
		"da_match": _lab_bots(3)
		"da_scale": _lab_bots(11)
		"da_rules": _lab_bots(2)
	_pen = Build.barrier(self, Vector3(HALF_X * 2, 4.0, 0.3), Vector3(0, 2.0, PEN_Z))
	super.server_start()
	var n := int(_arg("da-bots"))
	for k in n:
		var pid := 950 + k
		game.spawn("player", _street_spot(k + 1), {"peer": pid, "name": "Kid%d" % (k + 1), "color": Color.from_hsv(k * 0.27, 0.6, 0.9)})
		_shot_bots.append(pid)


func _lab_bots(n: int) -> void:
	for k in n:
		var pid := 900 + k
		game.spawn("player", _street_spot(k + 1), {"peer": pid, "name": "Bot" + "ABCDEFGHIJK"[k], "color": Color.from_hsv(k * 0.27, 0.6, 0.9)})
		_bots.append(pid)


func _pick_its() -> void:
	if Net.lab in ["da_hit", "da_top"]:
		_its = [900]
		return
	if Net.lab == "da_rules":
		_its = [1]
		return
	super._pick_its()
	if _arg("da-host-it") != "" and _player(1) != null:
		_its = [1] if _its.size() < 2 else [1, _its.filter(func(x): return x != 1)[0]]


func timeout_winners() -> Array:
	return _present_its()   # deliberate: the IT wins on the clock (see the header)


func round_spawn(pid: int, i: int) -> Vector3:
	var k := _its.find(pid)
	if k >= 0:
		var slots: Array = IT_SLOTS[mini(_its.size(), 2) - 1]
		return Vector3(slots[mini(k, slots.size() - 1)], RISE + 1.0, IT_Z)
	return _street_spot(i)


func spawn_point(pid: int, idx: int) -> Vector3:
	return round_spawn(pid, idx)


func on_player_spawned(p) -> void:
	if in_round(p.peer_id):
		respawn(p, round_spawn(p.peer_id, players().size()))


func on_player_fell(p) -> void:
	respawn(p, round_spawn(p.peer_id, randi() % 7))


func setup_round(_n: int) -> void:
	_clear_junk()
	_imm.clear()
	_slide.clear()
	_bs.clear()
	_setup_its()


func _clear_junk() -> void:
	for id in _junk:
		game.despawn(id)
	_junk.clear()


func _setup_its() -> void:
	_st.clear()
	for pid in _its:
		_st[pid] = {"sel": 0, "cd": {}, "shove": 0.0, "prev": 0, "pressed": 0, "raw": {}}


## Round 1 is set up before anyone has spawned (outside labs): pick the IT once people are here.
func _ensure_its() -> void:
	if phase == "done" or phase == "post":
		return
	if _its.is_empty() and everyone().size() >= 2:
		_pick_its()
		_setup_its()
		_clear_junk()
		var i := 0
		for p in players():
			respawn(p, round_spawn(p.peer_id, i) + Vector3.UP * 0.3)
			i += 1
		game.announce("AT THE TOP: " + _names(_its), true)
	elif phase == "play" and not _its.is_empty() and _present_its().is_empty() and not Net.lab.begins_with("da_"):
		end_round(crowd_ids())   # the IT left


func server_tick(dt: float) -> void:
	_ensure_its()
	if _pen != null:
		_pen.collision_layer = 2 if phase == "countdown" else 0
	super.server_tick(dt)
	_demo(dt)
	_bc_t -= dt
	if _bc_t <= 0.0:
		_bc_t = 0.1
		_broadcast_state()


## Nobody to play against yet (a solo host, or the vote picture): the junk pile rolls itself.
func _demo(dt: float) -> void:
	if not _its.is_empty() or Net.lab != "" or not (phase == "countdown" or phase == "play"):
		return
	if _demo_t == 0.0:
		for k in 9:   # an avalanche already under way
			var z := randf_range(-12.0, 11.0)
			var f := Vector3(randf_range(-6.0, 6.0), surface_y(z) + 0.85, z)
			_roll(0, null, (MENU + ["fridge"])[k % (MENU.size() + 1)], f + Vector3(randf_range(-4.0, 4.0), 0, 12.0), f)
	_demo_t -= dt
	if _demo_t <= 0.0:
		_demo_t = randf_range(0.35, 0.8)
		var kind: String = (MENU + ["fridge"])[randi() % (MENU.size() + 1)]
		var from := Vector3(randf_range(-5.0, 5.0), RISE + 0.85, IT_Z)
		_roll(0, null, kind, Vector3(from.x + randf_range(-6.0, 6.0), 0, 14.0), from)


func _drive_bots(dt: float) -> void:
	super._drive_bots(dt)
	if phase == "done":
		return
	_bot_t_shot += dt
	for pid in _shot_bots:
		game.inputs[pid] = bot_input(pid, _bot_t_shot)
	if not _shot_bots.is_empty() and _arg("da-bot-host") != "":
		game.inputs[1] = bot_input(1, _bot_t_shot)
	_lab_drive(dt)
	_it_inputs()


## The IT's buttons belong to the junk pile: remember them, then hand the engine an input without grab, slap
## or use (no grabbing, no slaps). Moving and aiming stay.
func _it_inputs() -> void:
	for pid in _st:
		var s: Dictionary = _st[pid]
		var p = _player(pid)
		if p == null:
			continue
		var inp: Dictionary = game.inputs.get(pid, {})
		if not inp.get("da", false):
			s["raw"] = inp
		var raw: Dictionary = s["raw"]
		var b: int = int(raw.get("b", 0))
		s["pressed"] = int(s["pressed"]) | (b & ~int(s["prev"]))
		s["prev"] = b
		var out := raw.duplicate()
		out["b"] = b & ~(2 | 4 | 8)
		out["da"] = true
		game.inputs[pid] = out
		p.slap_cd = maxf(p.slap_cd, 0.2)


func end_round(winners: Array) -> void:
	if phase != "play":
		return
	var it_won := not winners.is_empty() and is_it(winners[0])
	_side_wins["it" if it_won else "crowd"] += 1
	if Net.lab == "smoke":
		_smoke["rolls"] = _tot_rolls
		_smoke["hits"] = _tot_hits
	super.end_round(winners)
	_lab_round_end(winners, it_won)


# ================================================================== the game (server)

func round_tick(dt: float) -> void:
	for pid in _st:
		_tick_it(pid, dt)
	_tick_junk()
	for c in _climbers():
		_tick_climber(c, dt)
		if phase != "play":
			return
	_lab_measure(dt)


func _tick_it(pid: int, dt: float) -> void:
	var s: Dictionary = _st[pid]
	var p = _player(pid)
	if p == null:
		return
	# Stay on the landing.
	if p.global_position.z > Z_TOP - 0.4 or p.global_position.y < RISE - 0.5:
		if p.global_position.y < RISE - 1.5:
			respawn(p, round_spawn(pid, 0))
		else:
			p.global_position.z = minf(p.global_position.z, Z_TOP - 0.4)
			p.linear_velocity.z = minf(p.linear_velocity.z, 0.0)
	var raw: Dictionary = s["raw"]
	var pressed: int = int(s["pressed"])
	s["pressed"] = 0
	var cds: Dictionary = s["cd"]
	for k in cds.keys():
		cds[k] = maxf(0.0, float(cds[k]) - dt)
	s["shove"] = maxf(0.0, float(s["shove"]) - dt)
	var a: Vector3 = raw.get("a", p.aim)
	if pressed & 8:
		s["sel"] = (int(s["sel"]) + 1) % MENU.size()
		_sound("grab", p.global_position, 0.5, 1.5)
	if pressed & 4:
		var victim = _shove_target(p, a)
		if victim != null and float(s["shove"]) <= 0.0:
			_shove(pid, p, victim)
			s["shove"] = SHOVE_CD * _rate()
		else:
			var kind: String = MENU[int(s["sel"])]
			if float(cds.get(kind, 0.0)) <= 0.0:
				cds[kind] = float(JUNK[kind]["cd"]) * _rate()
				_roll(pid, p, kind, _aim_point(p, a))
	if (pressed & 2) and float(cds.get("fridge", 0.0)) <= 0.0:
		cds["fridge"] = float(JUNK["fridge"]["cd"]) * _rate()
		_roll(pid, p, "fridge", _aim_point(p, a))
		game.announce("%s drops the FRIDGE!" % _nm(pid), false)


func _shove_target(p, a: Vector3):
	var af := Vector3(a.x, 0, a.z)
	af = af.normalized() if af.length() > 0.1 else Vector3.BACK
	var best = null
	var bd := SHOVE_R
	for c in _climbers():
		var d: Vector3 = c.global_position - p.global_position
		var fl := Vector3(d.x, 0, d.z)
		if float(_imm.get(c.peer_id, 0.0)) > 0.0:
			continue   # just got up: their grace covers shoves too
		if fl.length() < bd and absf(d.y) < 1.6 and c.knocked <= 0.0 and (fl.length() < 1.2 or af.dot(fl.normalized()) > -0.2):
			bd = fl.length()
			best = c
	return best


func _shove(pid: int, p, c) -> void:
	var fl: Vector3 = c.global_position - p.global_position
	fl.y = 0.0
	fl = fl.normalized() if fl.length() > 0.05 else Vector3.BACK
	_bowl(c, (fl * 0.5 + Vector3.BACK).normalized(), 9.0, SHOVE_KO)
	p.slap_anim = 0.25
	p.facing = fl
	shoves[pid] = shoves.get(pid, 0) + 1
	_sound("slap", c.global_position, 1.0, 0.9)
	game.announce("%s SHOVED %s back down!" % [_nm(pid), _nm(c.peer_id)], false)
	lab_m["shoves"] = int(lab_m.get("shoves", 0)) + 1


## Make and launch one piece of junk from in front of the IT toward `target`.
func _roll(pid: int, p, kind: String, target: Vector3, from := Vector3.ZERO) -> void:
	var base: Vector3 = p.global_position if p != null else from
	var dir := roll_dir(base, target)
	var j: Dictionary = JUNK[kind]
	var r: float = j["r"]
	var pos := Vector3(base.x, 0, base.z) + dir * 1.3
	pos.y = surface_y(pos.z) + 0.6
	if kind == "fridge":
		pos += dir * 0.4 + Vector3.UP * 0.1
	var vel: Vector3 = dir * float(j["speed"]) * randf_range(0.9, 1.1)
	var d := _junk_data(kind)
	d["vel"] = vel
	d["life"] = JUNK_LIFE
	var xf := Transform3D(Basis.looking_at(dir, Vector3.UP), pos)
	var o = game.spawn("prop", xf, d)
	o.set_meta("junk", kind)
	o.set_meta("by", pid)
	o.set_meta("hits", {})
	if p != null:
		o.add_collision_exception_with(p)
	# Spin it like it's rolling (cylinders roll around their local X).
	var spin: Vector3 = Vector3.UP.cross(vel) / maxf(r, 0.3)
	match kind:
		"grill": spin = Vector3(randf_range(-4, 4), randf_range(-3, 3), randf_range(-4, 4))
		"ball": spin *= 0.5
		"fridge": spin *= 0.8
	o.angular_velocity = spin
	_junk.append(o.eid)
	while _junk.size() > MAX_JUNK:
		game.despawn(_junk.pop_front())
	_tot_rolls += 1
	if p != null:
		p.slap_anim = 0.25
		p.facing = dir
	_sound("boom" if kind == "fridge" else "grab", pos, 1.2 if kind == "fridge" else 0.7, 0.6 if kind == "fridge" else 1.0)
	lab_m["rolls"] = int(lab_m.get("rolls", 0)) + 1


func _junk_data(kind: String) -> Dictionary:
	match kind:
		"bin":
			var c: Color = BIN_COLS[randi() % BIN_COLS.size()]
			return {"name": "", "mass": 8.0, "fragility": 0.0, "bounce": 0.2, "friction": 0.5, "adamp": 0.1, "parts": [
				{"shape": "cyl", "radius": 0.4, "height": 1.0, "rot": Vector3(0, 0, 90), "color": c},
				{"shape": "cyl", "radius": 0.43, "height": 0.08, "rot": Vector3(0, 0, 90), "offset": Vector3(0.5, 0, 0), "color": c.darkened(0.35), "nocol": true},
				{"shape": "box", "size": Vector3(0.06, 0.1, 0.5), "offset": Vector3(-0.3, 0.42, 0), "color": Color(0.12, 0.12, 0.12), "nocol": true}]}
		"tyre":
			return {"name": "", "mass": 6.0, "fragility": 0.0, "bounce": 0.55, "friction": 0.8, "adamp": 0.1, "parts": [
				{"shape": "cyl", "radius": 0.45, "height": 0.32, "rot": Vector3(0, 0, 90), "color": Color(0.1, 0.1, 0.11)},
				{"shape": "cyl", "radius": 0.22, "height": 0.34, "rot": Vector3(0, 0, 90), "color": Color(0.7, 0.7, 0.72), "nocol": true}]}
		"ball":
			var bc: Color = BALL_COLS[randi() % BALL_COLS.size()]
			return {"name": "", "mass": 1.2, "fragility": 0.0, "bounce": 0.8, "friction": 0.4, "damp": 0.25, "parts": [
				{"shape": "sphere", "radius": 0.55, "color": bc},
				{"shape": "cyl", "radius": 0.555, "height": 0.16, "color": WHITE, "nocol": true}]}
		"grill":
			return {"name": "", "mass": 25.0, "fragility": 0.0, "bounce": 0.15, "friction": 0.5, "nograb": true, "parts": [
				{"shape": "box", "size": Vector3(0.9, 0.7, 0.6), "color": Color(0.14, 0.14, 0.15)},
				{"shape": "cyl", "radius": 0.32, "height": 0.85, "rot": Vector3(0, 0, 90), "offset": Vector3(0, 0.38, 0), "color": Color(0.2, 0.2, 0.22), "nocol": true},
				{"shape": "box", "size": Vector3(0.06, 0.5, 0.06), "offset": Vector3(-0.38, -0.55, 0.2), "color": Color(0.3, 0.3, 0.3), "nocol": true},
				{"shape": "box", "size": Vector3(0.06, 0.5, 0.06), "offset": Vector3(0.38, -0.55, -0.2), "color": Color(0.3, 0.3, 0.3), "nocol": true}]}
		_:   # fridge, lying on its back, tumbling end over end like a log
			return {"name": "FRIDGE", "mass": 60.0, "fragility": 0.0, "bounce": 0.1, "friction": 0.12, "adamp": 0.1, "nograb": true, "parts": [
				{"shape": "box", "size": Vector3(1.9, 0.8, 0.85), "color": Color(0.96, 0.96, 0.93)},
				{"shape": "box", "size": Vector3(0.02, 0.82, 0.87), "offset": Vector3(0.35, 0, 0), "color": Color(0.6, 0.6, 0.6), "nocol": true},
				{"shape": "box", "size": Vector3(0.5, 0.06, 0.06), "offset": Vector3(-0.2, 0.42, 0.25), "color": Color(0.5, 0.5, 0.52), "nocol": true},
				{"shape": "box", "size": Vector3(0.3, 0.06, 0.06), "offset": Vector3(0.6, 0.42, 0.25), "color": Color(0.5, 0.5, 0.52), "nocol": true}]}


## Junk vs climbers: anything fast enough that touches a climber bowls them over (once per climber per piece).
func _tick_junk() -> void:
	var keep: Array = []
	var cl := _climbers()
	for id in _junk:
		var o = game.entities.get(id)
		if o == null or not is_instance_valid(o) or o.dead:
			continue
		var pos: Vector3 = o.global_position
		if pos.z > STREET_Z + 2.0 or pos.y < -4.0:
			game.despawn(id)
			continue
		keep.append(id)
		if int(o.get_meta("grabbers", 0)) > 0:
			if not o.get_meta("caught", false):
				o.set_meta("caught", true)
				for c in cl:
					if c.grab_target == o:
						catches[c.peer_id] = catches.get(c.peer_id, 0) + 1
			continue
		if o.get_meta("caught", false) or o.linear_velocity.length() < HIT_SPEED:
			continue
		var kind: String = o.get_meta("junk")
		var j: Dictionary = JUNK[kind]
		var hits: Dictionary = o.get_meta("hits")
		var n_before := hits.size()
		for c in cl:
			var pid: int = c.peer_id
			if hits.has(pid) or c.vehicle != null or c.global_position.z > Z_BOT + 0.5:
				continue
			if float(_imm.get(pid, 0.0)) > 0.0:
				continue
			var d: Vector3 = c.global_position - pos
			d.y = maxf(0.0, absf(d.y) - 0.45)
			if kind == "fridge":
				# A wide log: measure across its long axis only.
				var ax: Vector3 = o.global_basis.x.normalized()
				d -= ax * clampf(d.dot(ax), -0.95, 0.95)
			if d.length() > float(j["r"]) + 0.4:
				continue
			hits[pid] = true
			var fl := Vector3(o.linear_velocity.x, 0, o.linear_velocity.z)
			fl = fl.normalized() if fl.length() > 0.1 else Vector3.BACK
			_bowl(c, (fl * 0.4 + Vector3.BACK).normalized(), float(j["push"]), float(j["ko"]))
			var by: int = o.get_meta("by")
			if by != 0:
				bowled[by] = bowled.get(by, 0) + 1
			got_bowled[pid] = got_bowled.get(pid, 0) + 1
			if kind == "fridge":
				fridged[pid] = fridged.get(pid, 0) + 1
			_tot_hits += 1
			lab_m["hit_" + kind] = int(lab_m.get("hit_" + kind, 0)) + 1
		if hits.size() >= 3 and n_before < 3 and int(o.get_meta("by")) != 0:
			var by2: int = o.get_meta("by")
			strikes[by2] = strikes.get(by2, 0) + 1
			game.announce("STRIKE! %s bowled over %d climbers with one %s" % [_nm(by2), hits.size(), str(j["label"]).to_lower()], true)
	_junk = keep


## Bowled over: knocked flat, flung back down the hill, then slide a bit. Grace period after.
func _bowl(c, dir: Vector3, push: float, ko: float) -> void:
	var pid: int = c.peer_id
	c.knock(ko)
	c.linear_velocity = dir * push + Vector3.UP * 3.0
	c.angular_velocity = Vector3(randf_range(4, 8), randf_range(-3, 3), randf_range(-3, 3))
	_slide[pid] = minf(ko, 1.3)
	_imm[pid] = ko + IMMUNE
	game.fx("poof", c.global_position, 0.8)
	_sound("oof", c.global_position, 1.0, randf_range(0.9, 1.15))
	_sound("impact", c.global_position, 1.0, 0.8)
	if _bs.has(pid):
		_bs[pid]["wait"] = 0.0
	lab_m["_knocked"] = true


func _tick_climber(c, dt: float) -> void:
	var pid: int = c.peer_id
	var b: int = int(game.inputs.get(pid, {}).get("b", 0))
	var pressed: int = b & ~int(_prev_b.get(pid, 0))
	_prev_b[pid] = b
	_imm[pid] = maxf(0.0, float(_imm.get(pid, 0.0)) - dt)
	var sl: float = float(_slide.get(pid, 0.0))
	if sl > 0.0:
		_slide[pid] = sl - dt
		var v: Vector3 = c.linear_velocity
		if c.global_position.z < Z_BOT and c.global_position.z > Z_TOP - 0.5 and v.length() < SLIDE_MAX:
			c.apply_central_force(downhill() * SLIDE_F * c.mass)
		if v.length() > SLIDE_MAX:
			c.linear_velocity = v * 0.9
		if _slide[pid] <= 0.0:
			c.linear_velocity = v * 0.25   # come to a stop instead of tumbling all the way down
	if c.knocked > 0.0 or c.vehicle != null:
		return
	# It's steep: you can't run up it at full speed.
	if c.global_position.z < Z_BOT and c.global_position.z > Z_TOP:
		var lim := UP_SPRINT if (b & 16) else UP_WALK
		var up_v: float = -c.linear_velocity.z
		if up_v > lim:
			c.apply_central_force(Vector3(0, 0, (up_v - lim) * 14.0 * c.mass))
	# Tag the IT.
	for ip in _its:
		var it = _player(ip)
		if it == null:
			continue
		var d: Vector3 = it.global_position - c.global_position
		var fl := Vector2(d.x, d.z).length()
		if absf(d.y) > 1.6:
			continue
		if fl < TAG_R or ((pressed & 4) and fl < TAG_SLAP_R):
			tags[pid] = tags.get(pid, 0) + 1
			_sound("slap", it.global_position, 1.2, 1.0)
			_sound("jingle", it.global_position, 1.3, 1.0)
			it.knock(1.0)
			it.apply_central_impulse((Vector3(d.x, 0, d.z).normalized() * 3.0 + Vector3.UP * 2.0) * it.mass)
			game.announce("TAG! %s got %s at the top!" % [_nm(pid), _nm(ip)], true)
			end_round(crowd_ids())
			return


func round_lines() -> Array:
	return []   # (owner: only what you need now; the climb is in plain view)


func extra_results() -> Array:
	var lines: Array = []
	lines.append("Rounds: climbers %d, the top %d" % [_side_wins["crowd"], _side_wins["it"]])
	award(lines, tags, "Summit: %s (tagged the IT %d times)")
	award(lines, bowled, "Bowling league: %s (bowled over %d climbers)")
	award(lines, strikes, "STRIKE: %s (%d strikes)")
	award(lines, catches, "Safe hands: %s (caught %d pieces of junk)")
	award(lines, got_bowled, "Bowling pin: %s (bowled over %d times)", "shame")
	award(lines, fridged, "Fridge magnet: %s (flattened by %d fridges)", "shame")
	return lines


# ================================================================== sync + client side

func _broadcast_state() -> void:
	var h := {}
	var rate := _rate()
	for pid in _st:
		var s: Dictionary = _st[pid]
		var cds: Dictionary = s["cd"]
		h[pid] = [int(s["sel"]), snappedf(float(cds.get(MENU[int(s["sel"])], 0.0)), 0.1), snappedf(float(cds.get("fridge", 0.0)), 0.1),
			snappedf(float(s["shove"]), 0.1)]
	var im := {}
	for pid in _imm:
		if _imm[pid] > 0.0:
			im[pid] = snappedf(_imm[pid], 0.1)
	_fx_all("_c_state", [{"its": _its, "h": h, "im": im, "n": round_n, "ph": phase, "rate": rate}])


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_state(d: Dictionary) -> void:
	_cl = d


@rpc("authority", "call_remote", "unreliable")
func _c_sound(event: String, pos: Vector3, size: float, pitch: float) -> void:
	Audio.at(event, pos, size, pitch)


func prompt_for(p) -> String:
	if _cl.is_empty():
		return ""
	var pid: int = p.peer_id
	var its: Array = _cl.get("its", [])
	if its.has(pid):
		var h: Array = _cl.get("h", {}).get(pid, [])
		if h.is_empty():
			return ""
		var kind: String = MENU[int(h[0])]
		var ready: String = "" if float(h[1]) <= 0.0 else " %.1f s" % float(h[1])
		var fr: String = "READY" if float(h[2]) <= 0.0 else "%d s" % ceili(float(h[2]))
		return "={slap} roll %s%s    {use} next    {grab} FRIDGE %s" % [JUNK[kind]["label"], ready, fr]
	if its.is_empty():
		return ""
	if float(_cl.get("im", {}).get(pid, 0.0)) > 0.0 and p.global_position.z < Z_BOT:
		return "BOWLED OVER"
	for ip in its:
		var it = game.players_by_peer.get(ip)
		if it != null and is_instance_valid(it) and _flat(it.global_position, p.global_position) < 4.0:
			return "{slap} TAG %s" % str(it.pname)
	if p.global_position.z > Z_BOT:
		return ""
	return ""


func _process(_dt: float) -> void:
	if game == null or Net.dedicated or not multiplayer.has_multiplayer_peer() or _cl.is_empty():
		return
	var my_id := Net.my_id()
	var me = game.players_by_peer.get(my_id)
	var its: Array = _cl.get("its", [])
	# Turn the camera the right way once per round: ITs look down the hill, climbers look up it.
	var rn: int = int(_cl.get("n", 0))
	if rn != _cam_round and game.rig != null and me != null and is_instance_valid(me) and not its.is_empty():
		_cam_round = rn
		if its.has(my_id):
			game.rig.yaw = PI
			game.rig.pitch = -24.0
			if game.hud != null:
				game.hud.announce("YOU'RE IT", true)
		else:
			game.rig.yaw = 0.0
			game.rig.pitch = cam_pitch
	_guide_tick(me, its.has(my_id))


## The IT's roll guide: a dotted line down the driveway where the next piece will go.
func _guide_tick(me, is_me_it: bool) -> void:
	if _guide.is_empty():
		var mt := StandardMaterial3D.new()
		mt.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		mt.albedo_color = Color(1.0, 0.85, 0.3, 0.8)
		mt.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		var cm := SphereMesh.new()
		cm.radius = 0.2
		cm.height = 0.4
		for i in 10:
			var mi := MeshInstance3D.new()
			mi.mesh = cm
			mi.material_override = mt
			mi.top_level = true
			mi.visible = false
			add_child(mi)
			_guide.append(mi)
	var vis: bool = is_me_it and me != null and is_instance_valid(me) and game.rig != null and str(_cl.get("ph", "")) == "play"
	if not vis:
		for g in _guide:
			g.visible = false
		return
	var at: Vector3 = Interp.drawn_pos(me)   # the guide starts by the drawn body
	var head: Vector3 = at + Vector3.UP * 0.9
	var rq := PhysicsRayQueryParameters3D.create(head, head + game.rig.aim() * 60.0)
	rq.collision_mask = 1
	rq.exclude = [me.get_rid()]
	var hit: Dictionary = me.get_world_3d().direct_space_state.intersect_ray(rq)
	var tgt: Vector3 = hit["position"] if not hit.is_empty() else head + game.rig.aim() * 60.0
	var dir := roll_dir(at, tgt)
	var start: Vector3 = at + dir * 1.3
	for i in _guide.size():
		var q: Vector3 = start + dir * (1.2 + i * 2.6)
		var g: MeshInstance3D = _guide[i]
		g.visible = absf(q.x) < HALF_X - 0.3 and q.z < Z_BOT
		var up := Vector3.UP if q.z <= Z_TOP else Vector3(0, cos(ang()), sin(ang()))
		var bx := up.cross(Vector3.FORWARD).normalized()
		g.global_transform = Transform3D(Basis(bx, up, bx.cross(up)), Vector3(q.x, surface_y(q.z) + 0.35, q.z))


# ================================================================== bots

func bot_input(pid: int, t: float) -> Dictionary:
	var p = _player(pid)
	if p == null:
		return {}
	if is_it(pid):
		return _bot_it(pid, p, t)
	return _bot_climber(pid, p, t)


## IT bot: picks the climber highest up the hill, leads him a little, picks junk by distance, drops the fridge
## when climbers bunch up, shoves anyone who makes it to the top.
func _bot_it(pid: int, p, t: float) -> Dictionary:
	var s: Dictionary = _st.get(pid, {})
	if s.is_empty() or phase != "play":
		return {"m": Vector2.ZERO, "a": Vector3(0, -0.35, 1).normalized(), "b": 0}
	var best = null
	var bz := INF
	var mid := 0
	for c in _climbers():
		var z: float = c.global_position.z + (8.0 if float(_imm.get(c.peer_id, 0.0)) > 0.0 else 0.0) + absf(c.global_position.x - p.global_position.x) * 0.3
		if c.global_position.z < Z_BOT and c.global_position.z > -6.0:
			mid += 1
		if c.global_position.z < Z_BOT + 1.0 and z < bz:
			bz = z
			best = c
	if best == null:
		return {"m": Vector2(0, clampf((IT_Z - p.global_position.z) * 0.8, -1, 1)), "a": Vector3(0, -0.35, 1).normalized(), "b": 0}
	var dist0: float = _flat(best.global_position, p.global_position)
	# Anyone up here? Shove them first.
	for c in _climbers():
		if _flat(c.global_position, p.global_position) < SHOVE_R and c.knocked <= 0.0 and absf(c.global_position.y - p.global_position.y) < 1.6:
			best = c
			break
	var lead: Vector3 = best.global_position + best.linear_velocity * clampf(dist0 / 10.0, 0.2, 1.6) * 0.7
	var head: Vector3 = p.global_position + Vector3.UP * 0.9
	var a: Vector3 = (lead - head).normalized()
	var cds: Dictionary = s["cd"]
	var dist: float = _flat(best.global_position, p.global_position)
	var want := 0   # bin
	if dist < 6.0:
		want = 2    # beach balls up close
	elif dist > 18.0:
		want = 1    # tyres far away
	elif fmod(t + pid, 9.0) < 2.0:
		want = 3    # a grill now and then
	var toggle := int(t * 30.0) % 2 == 0
	var b := 0
	if dist < SHOVE_R and float(s["shove"]) <= 0.0:
		if toggle:
			b |= 4
	elif int(s["sel"]) != want and toggle:
		b |= 8
	elif toggle:
		if float(cds.get(MENU[int(s["sel"])], 0.0)) <= 0.0 and best.global_position.z < Z_BOT - 0.5:
			b |= 4
		if float(cds.get("fridge", 0.0)) <= 0.0 and (mid >= 2 or best.global_position.z < -4.0) and best.global_position.z < Z_BOT - 2.0:
			b |= 2
	var mx := clampf((clampf(best.global_position.x, -6.5, 6.5) - p.global_position.x) * 0.5, -1.0, 1.0)
	var mz := clampf((IT_Z - p.global_position.z) * 0.8, -1.0, 1.0)
	if dist < 3.5:
		# Someone's up here: back off sideways and face them.
		var away: Vector3 = p.global_position - best.global_position
		mx = clampf(away.x, -1.0, 1.0)
		mz = clampf(-0.4 + away.z * 0.2, -1.0, 1.0)
	return {"m": Vector2(mx, mz), "a": a, "b": b}


## Climber bot: follows a route up the hill (driveway, behind the car, or behind the fence), waits at cover
## while junk is coming, sidesteps junk heading at it, then rushes the IT and slaps.
func _bot_climber(pid: int, p, t: float) -> Dictionary:
	var br: Dictionary = _bs.get(pid, {})
	if br.is_empty():
		br = {"route": (pid * 7 + round_n) % ROUTES.size(), "wp": 0, "wait": 0.0, "last": p.global_position, "stuck": 0.0,
			"side": 1.0 if pid % 2 == 0 else -1.0}
		_bs[pid] = br
	if phase != "play":
		return {"m": Vector2.ZERO, "a": Vector3.FORWARD, "b": 0}
	var pos: Vector3 = p.global_position
	var dt := 0.0167
	var b := 16
	var m := Vector2.ZERO
	# Up top: go for the IT.
	if pos.z < Z_TOP + 1.0 and pos.y > RISE - 1.0:
		var tgt = null
		var td := INF
		for ip in _its:
			var it = _player(ip)
			if it != null and _flat(it.global_position, pos) < td:
				td = _flat(it.global_position, pos)
				tgt = it
		if tgt != null:
			var to: Vector3 = tgt.global_position - pos
			m = Vector2(to.x, to.z).normalized()
			if td < TAG_SLAP_R - 0.1 and int(t * 20.0) % 2 == 0:
				b |= 4
			return {"m": m, "a": Vector3(m.x, 0, m.y), "b": b}
	var route: Array = ROUTES[int(br["route"])]
	# Restart the route from wherever you are (after sliding back down).
	var wi: int = mini(int(br["wp"]), route.size() - 1)
	while wi > 0 and float(route[wi - 1][1]) < pos.z - 1.5:
		wi -= 1
	br["wp"] = wi
	var wp: Array = route[wi]
	var goal := Vector3(wp[0], pos.y, wp[1])
	var to: Vector3 = goal - pos
	to.y = 0.0
	# Incoming junk in my column?
	var threat = null
	var tdist := INF
	for id in _junk:
		var o = game.entities.get(id)
		if o == null or not is_instance_valid(o) or o.linear_velocity.z < 1.0:
			continue
		var dz: float = pos.z - o.global_position.z
		var dx: float = pos.x - o.global_position.x
		var w := 1.6 if str(o.get_meta("junk", "")) == "fridge" else 1.0
		if dz > -0.5 and dz < 9.0 and absf(dx - o.linear_velocity.x / maxf(o.linear_velocity.z, 1.0) * dz) < w and dz < tdist:
			tdist = dz
			threat = o
	if to.length() < 0.8 and wi < route.size() - 1:
		if wp[2] and threat != null and float(br["wait"]) < 1.5:
			br["wait"] = float(br["wait"]) + dt
		else:
			br["wait"] = 0.0
			br["wp"] = wi + 1
	else:
		m = Vector2(to.x, to.z).normalized()
	if threat != null and not (wp[2] and to.length() < 0.8):
		var dx2: float = pos.x - threat.global_position.x
		var side := signf(dx2) if absf(dx2) > 0.2 else float(br["side"])
		if absf(pos.x + side * 1.5) > HALF_X - 0.6:
			side = -side
		m = Vector2(side, -0.2).normalized()
	# Stuck: wiggle and hop.
	br["stuck"] = float(br["stuck"]) + dt
	if br["stuck"] > 1.5:
		if pos.distance_to(br["last"]) < 0.6 and m.length() > 0.1:
			m = Vector2(-m.y, m.x) * float(br["side"])
			b |= 1
			br["side"] = -float(br["side"])
		br["stuck"] = 0.0
		br["last"] = pos
	return {"m": m, "a": Vector3(m.x, -0.1, m.y if m.length() > 0.1 else -1.0).normalized(), "b": b}


# ================================================================== labs
## --lab=da_hit    BotA at the top rolls a BIN at the host standing still mid-driveway, then drops the FRIDGE on
##                 him: both must knock him flat and slide him back down the hill.
## --lab=da_top    the host starts at the lip and walks into the (idle) IT: the tag wins the round for the climbers.
## --lab=da_match  4 bots (host included) play the whole match; it must end with a winner.
## --lab=da_scale  12 players: two ITs at the top, faster junk; bots play round 1 to the end.

var _ll_t := 0.0
var _lab_z0 := 0.0


func _lab_drive(dt: float) -> void:
	if Net.lab == "da_rules":
		_lab_rules(dt)
		return
	if not Net.lab.begins_with("da_") or phase != "play":
		if Net.lab in ["da_hit", "da_top"]:
			game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
			for pid in _bots:
				game.inputs[pid] = {"m": Vector2.ZERO, "b": 0}
		return
	var host = _player(1)
	var it = _player(900)
	if host == null or it == null:
		return
	var first := _ll_t == 0.0
	_ll_t += dt
	match Net.lab:
		"da_hit":
			game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
			if first:
				respawn(host, slope_pos(0.0, 0.0) + Vector3.UP * 1.0)
				respawn(it, Vector3(0, RISE + 1.0, IT_Z))
				_lab_z0 = 0.0
			if _ll_t > 4.5 and _ll_t < 4.55:
				respawn(host, slope_pos(0.0, 0.0) + Vector3.UP * 1.0)
				_imm.clear()
				_slide.clear()
				lab_m["_z1"] = host.global_position.z
			var aim: Vector3 = (host.global_position - (it.global_position + Vector3.UP * 0.9)).normalized()
			var bb := 0
			if _ll_t > 0.4 and _ll_t < 0.45:
				bb = 4   # bin
			elif _ll_t > 4.8 and _ll_t < 4.85:
				bb = 2   # fridge
			game.inputs[900] = {"m": Vector2.ZERO, "a": aim, "b": bb}
		"da_top":
			if first:
				respawn(host, Vector3(2.5, RISE + 1.0, Z_TOP + 0.6))
				respawn(it, Vector3(0, RISE + 1.0, IT_Z - 1.0))
			game.inputs[900] = {"m": Vector2.ZERO, "a": Vector3(0, -0.35, 1).normalized(), "b": 0}
			var to: Vector3 = it.global_position - host.global_position
			game.inputs[1] = {"m": Vector2(to.x, to.z).normalized(), "b": 16}
			if _ll_t > 6.0:
				lab_m["FAIL"] = "the host never tagged the IT"
				lab_report()


func _lab_measure(_dt: float) -> void:
	var host = _player(1)
	match Net.lab:
		"da_hit":
			if host == null:
				return
			var z: float = host.global_position.z
			if _ll_t < 4.5:
				lab_m["bin_knocked"] = bool(lab_m.get("bin_knocked", false)) or host.knocked > 0.0
				lab_m["bin_slide_m"] = maxf(float(lab_m.get("bin_slide_m", 0.0)), z - _lab_z0)
			elif _ll_t > 4.6:
				lab_m["fridge_knocked"] = bool(lab_m.get("fridge_knocked", false)) or host.knocked > 0.0
				lab_m["fridge_slide_m"] = maxf(float(lab_m.get("fridge_slide_m", 0.0)), z - float(lab_m.get("_z1", 0.0)))
			if _ll_t > 4.3 and not lab_m.has("bin_back_up_s") and host.knocked <= 0.0 and lab_m.get("bin_knocked", false):
				lab_m["bin_back_up_s"] = _ll_t
			if _ll_t > 10.0:
				lab_m["rolls"] = int(lab_m.get("rolls", 0))
				if not lab_m["bin_knocked"] or float(lab_m["bin_slide_m"]) < 2.0 or int(lab_m.get("hit_bin", 0)) < 1:
					lab_m["FAIL"] = "the bin didn't bowl the climber over and slide him back"
				elif not lab_m.get("fridge_knocked", false) or float(lab_m.get("fridge_slide_m", 0.0)) < 2.0 or int(lab_m.get("hit_fridge", 0)) < 1:
					lab_m["FAIL"] = "the fridge didn't bowl the climber over"
				lab_report()


func _lab_round_end(winners: Array, it_won: bool) -> void:
	match Net.lab:
		"da_top":
			lab_m["winner"] = "IT" if it_won else "climbers"
			lab_m["winners"] = winners.size()
			lab_m["host_won"] = winners.has(1)
			lab_m["tags"] = tags.get(1, 0)
			lab_m["t"] = snappedf(_ll_t, 0.01)
			if it_won or not winners.has(1) or tags.get(1, 0) != 1:
				lab_m["FAIL"] = "reaching the top and tagging didn't win the round for the climbers"
			lab_report()
		"da_match":
			lab_m["r%d" % round_n] = ("IT %s" % _names(_its) if it_won else "climbers") + " (%d rolls, %d hits)" % [_tot_rolls, _tot_hits]
			if round_n >= ROUNDS:
				var w := match_winners()
				lab_m["match_winners"] = _names(w)
				lab_m["climber_rounds"] = _side_wins["crowd"]
				lab_m["top_rounds"] = _side_wins["it"]
				lab_m["rolls"] = _tot_rolls
				lab_m["hits"] = _tot_hits
				lab_m["shoves"] = int(lab_m.get("shoves", 0))
				if w.is_empty():
					lab_m["FAIL"] = "no match winner"
				elif _tot_hits < 3:
					lab_m["FAIL"] = "the junk hardly hit anyone"
				lab_report()
		"da_scale":
			lab_m["players"] = everyone().size()
			lab_m["its"] = _its.size()
			lab_m["rate"] = snappedf(_rate(), 0.01)
			lab_m["winner"] = "IT" if it_won else "climbers"
			lab_m["rolls"] = _tot_rolls
			lab_m["hits"] = _tot_hits
			if _its.size() != 2 or _rate() > 0.8:
				lab_m["FAIL"] = "12 players should mean two ITs and faster junk"
			lab_report()


## da_rules (review 3.22): (a) the IT's shove reaches SHOVE_R (2.6 m), not a climber 3 m away, and never a
## climber in their after-hit grace; (b) the junk rate floor is 0.7 (2 players: 1.3); (c) the card says the
## round time. The host is the IT, two bots climb.
func _lab_rules(dt: float) -> void:
	game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
	for pid in _bots:
		game.inputs[pid] = {"m": Vector2.ZERO, "b": 0}
	if phase != "play" or lab_m.has("result"):
		return
	var host = _player(1)
	var b0 = _player(900)
	var b1 = _player(901)
	if host == null or b0 == null or b1 == null:
		return
	var first := _ll_t == 0.0
	_ll_t += dt
	var at: Vector3 = Vector3(0, RISE + 1.0, IT_Z)
	if first:
		respawn(host, at)
		respawn(b0, at + Vector3(0, 0, 3.0))
		respawn(b1, at + Vector3(0.3, 0, 1.25))
		return
	if _ll_t < 0.8:
		return
	_imm[901] = 1.0
	var t_imm = _shove_target(host, Vector3.BACK)
	_imm.erase(901)
	var t_ok = _shove_target(host, Vector3.BACK)
	var d0: float = _flat(b0.global_position, host.global_position)
	lab_m["far_climber_m"] = snappedf(d0, 0.01)
	lab_m["shove_far_or_immune"] = t_imm != null
	lab_m["shove_near"] = t_ok == b1
	lab_m["rate_floor"] = rate_for(10.0)
	lab_m["rate_two"] = rate_for(1.0)
	var how: Array = META.card.how
	lab_m["card_time"] = str(how[3]).contains("(%d s)" % int(ROUND_TIME))
	var bad: Array = []
	if lab_m.shove_far_or_immune or not lab_m.shove_near or d0 < SHOVE_R:
		bad.append("shove range / grace")
	if absf(float(lab_m.rate_floor) - 0.7) > 0.001 or absf(float(lab_m.rate_two) - 1.3) > 0.001:
		bad.append("junk rate")
	if not lab_m.card_time:
		bad.append("card")
	lab_m["result"] = "ok" if bad.is_empty() else "FAIL: " + ", ".join(PackedStringArray(bad))
	lab_report()
