extends "res://scripts/modes/round_mode.gd"
## JUST A LAMP: a SmuckoDome mini-game (1 vs All, best of 3). Made with the mini-game kit: docs/MINIGAMES.md.
##
## Prop hunt in a cluttered suburban house with no roof (garage, kitchen, living room, bathroom, patio,
## gnome garden). PROPS look at a piece of scenery and press {use} to BECOME it: its model, a matching
## box collider and a speed to match (a fridge waddles, a bucket scoots). {grab} locks you in place
## (no wobble, no turning). Standing still is silent; shuffling near a hunter SCRAPES (sound + dust).
## Every prop TAUNTS on its own every 20 s (squeak, giggle, honk, boing, kazoo), every 10 s for the last
## quarter of props alive and the last 20 s of the round. {slap} taunts on purpose (resets your timer).
## The HUNTER (7+ players: two) counts on the driveway with a black screen for the head start, then
## hunts. {grab} checks a suspect: a real prop-player is TAGGED (they pop back into a person with a cone
## hat and help hunt); a real piece of scenery BUZZES and stuns the hunter (1.5 s, +0.75 s per miss this
## round, max 4.5 s), so grabbing everything is a losing plan. Hunters can also throw tennis balls (pile
## on the driveway): a ball that hits a prop-player makes it squeak and knocks it over (unless locked).
## All props tagged: the hunters win the round. Anyone still hidden at the buzzer: they win it.
##
## Why 1 vs All (not Teams): it's the kit's rotating format, so 3 rounds give 3 (or 6) different
## hunters, tagged props stay in the game as helpers, and 1-2 hunters vs a crowd of fakes is what makes
## the house feel full. With Teams, 6 v 6 hunters would sweep 90 objects in seconds.
##
## Sync: the disguise is mode state, not new entity data. The server broadcasts {pid: kind index} in
## this mode's 10 Hz state packet (a handful of ints) and once more right away on every change; each
## client builds the model under that player's puppet and hides the body (player._visual). The collider
## swap (a BoxShape3D on the player's own CollisionShape3D) only happens on the server, where the
## physics runs. Unfound props' name tags are hidden from hunters with the render-layer trick from Ready
## or Not (Label3D.layers = 0; player.gd never touches it).
##
## What to tune: ROUND_TIME, HEADSTART, TAUNT_*, STUN_*, KINDS (sizes / speed), LAYOUT (where things are).
## A new house every round (2026-12-05, procgen.gd): the server generates the round's PLAN (where the living-room
## set, the kitchen table, the patio table and the car stand, where the two inner doorways are, the carpet /
## kitchen floor / wall colours) and its scenery (LAYOUT's clusters slide, move to other walls and rooms, swap
## kinds inside a footprint family, counts +-15% per room), validated with walk.gd (doors connect, every piece
## in a hunter's reach, enough hiding spots). The match seed comes from LevelSeed ("ph": --level-seed=N /
## --ph-seed=N / PH_SEED; labs: 0 = the classic house every round); round 1 uses it as is, later rounds derive
## one. Scenery is entities; the plan (9 small ints) rides in the state packet ("hp") and every peer rebuilds
## the round's floors, walls and big furniture from it (_build_dressing).
## Labs: ph_disguise (become a chair, change into a plant, lock; collider + speed + client visual),
## ph_wrong (grabbing real scenery stuns the hunter, nobody tagged), ph_tag (grabbing a disguised prop
## tags it, the hunter wins), ph_taunt (taunts fire on their own, faster for the last prop), ph_hide (a
## still, locked prop next to its cluster survives a hunter circling 3 m away and wins), ph_match
## (8 players, 2 hunters, a whole bot match ends with a winner), ph_rules (disguise mass, single move scaling,
## talking scrapes, a ball on real scenery stuns, helper credit, card).
## Debug (screenshots, server side): --ph-bots=N (N bot players), --ph-it=host|client|bots (who hunts),
## --ph-auto (every prop instantly disguises next to a cluster and locks), --ph-kind=gnome (that cluster),
## --ph-headstart=S, --ph-host-bot (bots drive the host), --ph-me=gnome@-12,4.4 (the host becomes that, there, locked).
## ph_step (2026-12-05): small disguises (gnome, bucket, microwave, box, cone) walk from the grass onto the patio.
## Review 3.25: a prop talking near a hunter (voice_level) scrapes like moving does; a disguised prop weighs
## what it copies; a hunter's ball that hits real scenery stuns the thrower; the move input is scaled once.
## Not done: grab reach on a fake vs the real thing (player._size_of, a shared file). Bot hunters never throw balls.

const Interp = preload("res://scripts/interp.gd")   # where bodies are drawn (physics interpolation)
const META := {
	"id": "prop_hunt",
	"name": "JUST A LAMP",
	"type": "1 vs All",
	"music": "sneaky",   # scripts/music.gd
	"quick": false,
	"players": [3, 16],
	"author": "Claude",
	"card": {
		"goal": "Props: be furniture until the clock runs out. Hunter: grab every fake.",
		"how": [
			"Props: look at a chair, lamp, gnome... and {use} to become it; {grab} locks you in place.",
			"Still and quiet is silent; moving or talking near a hunter scrapes, and every prop taunts every 20 s ({slap}: now).",
			"Hunter: {grab} a suspect: a fake is tagged and hunts with you; real furniture stuns you, and so does a ball that hits it.",
			"All found: the hunters win. Anyone hidden when the clock runs out wins. 3 rounds, IT points.",
		],
		"tip": "Three identical lamps in a corner is a lamp shop. Four is a hiding spot.",
		"score": "Hunters find every fake, or the hidden props win at the clock. {rounds}. A wrong grab stuns.",
		"controls": [["{move}", "Move"], ["{use}", "Prop: become what you look at"], ["{grab}", "Prop: lock in place (hunter: grab)"], ["{slap}", "Prop: taunt now"], ["{jump}", "Jump"]],
		"team": "1 vs All",
	},
	"settings": [
		{"use": "level"},
		{"use": "it", "label": "HUNTER", "applies": "level", "choices": [["fair", "FAIR TURNS"], ["random", "RANDOM"]], "help": "Who hunts first: fewest turns first, or anyone."},
		{"use": "rounds", "choices": [[1, "1 ROUND"], [3, "3 ROUNDS"], [5, "5 ROUNDS"]], "help": "Every round has a new IT; points add up over all of them."},
		{"id": "round_time", "label": "ROUND TIME", "applies": "level", "default": 90, "choices": [[90, "90 S"], [120, "120 S"]], "help": "Each round, with the hunter's head start."},
		{"use": "bots", "advanced": true},
	],
	"shot_cam": "2,24,20,-2,0,-4",
	"labs": ["ph_disguise", "ph_wrong", "ph_tag", "ph_taunt", "ph_hide", "ph_match", "ph_rules", "ph_procgen", "ph_step", "ph_bots", "prop_hunt_settings"],
}

const Audio = preload("res://scripts/audio.gd")
const BotBrain = preload("res://scripts/bot_brain.gd")   # per-bot skill (docs/designs/bots.md)
const Fx = preload("res://scripts/fx.gd")
const Models = preload("res://scripts/models.gd")
const ModelHull = preload("res://scripts/model_hull.gd")
const Procgen = preload("res://games/prop_hunt/procgen.gd")   # a fresh scenery layout every round (seed 0 = LAYOUT)
const LevelSeed = preload("res://scripts/procgen/level_seed.gd")
const Seeded = preload("res://scripts/procgen/seeded.gd")
const DIR := "res://games/prop_hunt/"

# ---------------------------------------------------------------- tuning knobs
const ROUND_TIME := 90.0      # includes the head start
const HEADSTART := 16.0       # seconds after GO the hunter still counts (plus the 3 s countdown) (review 3.25: was 22)
const TAUNT_T := 20.0         # every prop taunts this often...
const TAUNT_FAST := 10.0      # ...this often for the last quarter alive, and in the last LATE_T seconds
const LATE_T := 20.0
const TAUNT_MIN_GAP := 2.0    # {slap} taunts at most this often
const STUN_BASE := 1.5        # wrong grab: stunned this long...
const STUN_STEP := 0.75       # ...plus this per earlier miss this round...
const STUN_MAX := 4.5         # ...up to this
const SCRAPE_SPEED := 1.3     # a disguised prop moving faster than this...
const SCRAPE_R := 10.0        # ...this close to a hunter scrapes
const SCRAPE_CD := 0.8
const USE_R := 4.5            # {use} reaches things this far (and within USE_ANG of where you look)
const USE_ANG := 26.0
const USE_CD := 0.8
const BALL_HIT_V := 5.5
const BALL_MISS_STUN := 0.75  # a hunter's ball that hits real scenery stuns the thrower (review 3.25 S1)
const TALK_LEVEL := 0.03      # a prop's voice louder than this near a hunter scrapes (review 3.25 S2)
const N_BALLS := 6

# ---------------------------------------------------------------- what you can be
## size = the box (and the collider of a disguised player); model fits inside it, uniformly scaled.
const GNOME_PARTS := [
	{"shape": "cyl", "radius": 0.17, "height": 0.34, "offset": Vector3(0, -0.205, 0), "color": Color(0.25, 0.4, 0.85)},
	{"shape": "cyl", "radius": 0.176, "height": 0.04, "offset": Vector3(0, -0.07, 0), "color": Color(0.12, 0.1, 0.08), "nocol": true},
	{"shape": "sphere", "radius": 0.12, "offset": Vector3(0, 0.07, 0), "color": Color(0.98, 0.8, 0.66)},
	{"shape": "sphere", "radius": 0.1, "offset": Vector3(0, 0.0, -0.08), "color": Color(0.97, 0.97, 0.95), "nocol": true},
	{"shape": "sphere", "radius": 0.035, "offset": Vector3(0, 0.08, -0.12), "color": Color(0.95, 0.55, 0.5), "nocol": true},
	{"shape": "cyl", "radius": 0.115, "height": 0.14, "offset": Vector3(0, 0.24, 0), "color": Color(0.88, 0.15, 0.12)},
	{"shape": "cyl", "radius": 0.06, "height": 0.065, "offset": Vector3(0, 0.3425, 0), "color": Color(0.88, 0.15, 0.12), "nocol": true},
]
const GRILL_PARTS := [
	{"shape": "box", "size": Vector3(0.5, 0.04, 0.5), "offset": Vector3(0, -0.455, 0), "color": Color(0.5, 0.5, 0.52)},
	{"shape": "cyl", "radius": 0.025, "height": 0.45, "offset": Vector3(0.2, -0.25, 0.12), "color": Color(0.15, 0.15, 0.16), "nocol": true},
	{"shape": "cyl", "radius": 0.025, "height": 0.45, "offset": Vector3(-0.2, -0.25, 0.12), "color": Color(0.15, 0.15, 0.16), "nocol": true},
	{"shape": "cyl", "radius": 0.025, "height": 0.45, "offset": Vector3(0, -0.25, -0.22), "color": Color(0.15, 0.15, 0.16), "nocol": true},
	{"shape": "cyl", "radius": 0.33, "height": 0.28, "offset": Vector3(0, 0.12, 0), "color": Color(0.12, 0.12, 0.13)},
	{"shape": "sphere", "radius": 0.3, "offset": Vector3(0, 0.17, 0), "color": Color(0.14, 0.14, 0.15), "nocol": true},
	{"shape": "box", "size": Vector3(0.18, 0.04, 0.05), "offset": Vector3(0, 0.44, 0), "color": Color(0.8, 0.8, 0.82), "nocol": true},
]
const KINDS := [
	{"id": "chair", "label": "Chair", "model": "furniture/chair", "size": Vector3(0.43, 1.0, 0.43), "mass": 12.0, "speed": 0.95},
	{"id": "lamp", "label": "Lamp", "model": "furniture/lampRoundFloor", "size": Vector3(0.28, 1.6, 0.33), "mass": 10.0, "speed": 0.9},
	{"id": "toilet", "label": "Toilet", "model": "furniture/toilet", "size": Vector3(0.56, 0.81, 0.86), "mass": 40.0, "speed": 0.75},
	{"id": "bin", "label": "Trash can", "model": "furniture/trashcan", "size": Vector3(0.5, 1.03, 0.56), "mass": 14.0, "speed": 0.9},
	{"id": "plant", "label": "Plant", "model": "furniture/pottedPlant", "size": Vector3(0.36, 1.11, 0.41), "mass": 14.0, "speed": 0.9},
	{"id": "box", "label": "Box", "model": "furniture/cardboardBoxClosed", "size": Vector3(0.51, 0.67, 0.51), "mass": 10.0, "speed": 1.0},
	{"id": "fridge", "label": "Fridge", "model": "furniture/kitchenFridge", "size": Vector3(0.86, 1.84, 0.58), "mass": 90.0, "speed": 0.55},
	{"id": "stove", "label": "Stove", "model": "furniture/kitchenStove", "size": Vector3(0.86, 0.9, 0.9), "mass": 70.0, "speed": 0.6},
	{"id": "washer", "label": "Washer", "model": "furniture/washer", "size": Vector3(0.78, 0.94, 0.78), "mass": 70.0, "speed": 0.6},
	{"id": "tv", "label": "TV", "model": "furniture/televisionVintage", "size": Vector3(0.82, 0.54, 0.54), "mass": 18.0, "speed": 0.85},
	{"id": "speaker", "label": "Speaker", "model": "furniture/speaker", "size": Vector3(0.27, 1.15, 0.27), "mass": 12.0, "speed": 0.95},
	{"id": "barrel", "label": "Barrel", "model": "survival/barrel", "size": Vector3(0.61, 0.89, 0.61), "mass": 40.0, "speed": 0.75},
	{"id": "bucket", "label": "Bucket", "model": "survival/bucket", "size": Vector3(0.32, 0.42, 0.32), "mass": 6.0, "speed": 1.05},
	{"id": "cone", "label": "Cone", "model": "car/cone", "size": Vector3(0.57, 0.71, 0.57), "mass": 6.0, "speed": 1.0},
	{"id": "tire", "label": "Tire", "model": "car/debris-tire", "size": Vector3(0.39, 0.66, 0.66), "mass": 15.0, "speed": 0.9},
	{"id": "gnome", "label": "Gnome", "parts": GNOME_PARTS, "size": Vector3(0.36, 0.75, 0.36), "mass": 14.0, "speed": 1.0},
	{"id": "grill", "label": "Grill", "parts": GRILL_PARTS, "size": Vector3(0.7, 0.95, 0.7), "mass": 30.0, "speed": 0.8},
	{"id": "lounger", "label": "Lounge chair", "model": "furniture/loungeChair", "size": Vector3(0.88, 0.83, 0.74), "mass": 16.0, "speed": 0.8},
	{"id": "microwave", "label": "Microwave", "model": "furniture/kitchenMicrowave", "size": Vector3(0.58, 0.36, 0.46), "mass": 14.0, "speed": 1.0},
]
enum { CHAIR, LAMP, TOILET, BIN, PLANT, BOX, FRIDGE, STOVE, WASHER, TV, SPEAKER, BARREL, BUCKET, CONE, TIRE, GNOME, GRILL, LOUNGER, MICROWAVE }

# ---------------------------------------------------------------- the house (no roof) and yard
const H := 2.4               # wall height
const X0 := -17.0
const X1 := 17.0
const ZB := -13.0            # back wall of the house
const ZF := -1.0             # front wall of the house (patio side)
const ZY := 13.0             # yard fence (street side)
const COUNTER_TOP := 0.9
const CAB_TOP := 0.62
const KITCHEN_TABLE := Vector3(-2.0, 0, -6.5)
const PATIO_TABLE := Vector3(-6.0, 0, 1.7)
const BALLS_AT := Vector3(11.8, 0, 9.8)
const COUNT_Z := 11.6
const COUNT_X := [[9.0], [8.0, 10.0]]
const TAUNTS := ["taunt_squeak", "taunt_giggle", "taunt_honk", "taunt_boing", "taunt_kazoo"]
## Doors in the front wall (x of the middle, half width) per room, for bot routing.
const DOORS := {"living": [-12.0, 1.5], "kitchen": [-2.0, 1.5], "garage": [10.0, 3.5]}
const BATH_DOOR := Vector3(-13.8, 0, -9.0)
const WANDER := [Vector3(-12, 0, -6), Vector3(-15, 0, -11), Vector3(-2, 0, -9), Vector3(-2, 0, -3), Vector3(8, 0, -9),
	Vector3(14, 0, -4), Vector3(-12, 0, 2), Vector3(-1, 0, 2), Vector3(-9, 0, 8), Vector3(3, 0, 9), Vector3(14, 0, 9), Vector3(-14, 0, 10)]

## Every piece of real scenery: [kind, x, z, yaw, base_y (optional: on a counter / cabinet)]
const LAYOUT := [
	# Living room: chairs along the west wall, lamps in the corners, plants, TVs and speakers, moving boxes.
	[CHAIR, -16.4, -7.0, -90.0], [CHAIR, -16.4, -6.2, -90.0], [CHAIR, -16.4, -5.4, -90.0], [CHAIR, -15.4, -4.4, 180.0],
	[LAMP, -16.5, -8.3, 0.0], [LAMP, -7.6, -12.5, 0.0], [LAMP, -7.6, -1.6, 0.0], [LAMP, -16.5, -1.6, 0.0], [LAMP, -9.0, -12.5, 0.0],
	[PLANT, -14.3, -1.6, 0.0], [PLANT, -9.7, -1.6, 0.0], [PLANT, -7.6, -4.0, 0.0], [PLANT, -7.6, -9.6, 0.0],
	[TV, -12.0, -12.55, 0.0, CAB_TOP], [TV, -9.6, -10.9, 20.0], [TV, -10.5, -10.6, -15.0],
	[SPEAKER, -13.5, -12.55, 0.0], [SPEAKER, -10.5, -12.55, 0.0], [SPEAKER, -8.3, -12.5, 0.0],
	[BOX, -15.8, -3.2, 10.0], [BOX, -15.1, -2.9, -20.0], [BOX, -15.6, -2.4, 40.0],
	# Bathroom.
	[TOILET, -16.45, -10.5, -90.0], [PLANT, -13.5, -12.5, 0.0], [BIN, -16.5, -9.55, 0.0],
	# Kitchen: stoves and a row of fridges on the back wall, microwaves on the counters, table and chairs.
	[STOVE, -3.95, -12.5, 0.0], [STOVE, -3.05, -12.5, 0.0], [FRIDGE, 0.05, -12.6, 0.0], [FRIDGE, 0.95, -12.6, 0.0], [FRIDGE, 1.85, -12.6, 0.0],
	[MICROWAVE, -6.0, -12.5, 0.0, COUNTER_TOP], [MICROWAVE, -5.2, -12.5, 0.0, COUNTER_TOP], [MICROWAVE, -1.5, -12.5, 0.0, COUNTER_TOP],
	[CHAIR, -2.6, -5.55, 0.0], [CHAIR, -1.4, -5.55, 0.0], [CHAIR, -2.6, -7.45, 180.0], [CHAIR, -1.4, -7.45, 180.0],
	[CHAIR, -3.45, -6.5, -90.0], [CHAIR, -0.55, -6.5, 90.0],
	[BIN, -6.4, -2.0, 0.0], [BIN, -5.75, -1.9, 0.0], [PLANT, 2.4, -1.8, 0.0], [BIN, 2.5, -10.6, 0.0],
	# Garage: boxes in front of the shelves, barrels, tires, buckets, cones, washers, bins, junk.
	[BOX, 4.6, -11.6, 0.0], [BOX, 5.25, -11.55, 15.0], [BOX, 5.9, -11.65, -10.0], [BOX, 4.9, -10.9, 30.0],
	[BOX, 5.65, -10.85, 0.0], [BOX, 6.5, -10.95, -25.0], [BOX, 7.4, -11.6, 5.0],
	[BARREL, 15.9, -12.1, 0.0], [BARREL, 15.9, -11.3, 0.0], [BARREL, 15.15, -12.15, 0.0], [BARREL, 15.95, -10.5, 0.0],
	[TIRE, 8.6, -11.7, 0.0], [TIRE, 9.25, -11.7, 0.0], [TIRE, 8.7, -10.95, 80.0], [TIRE, 9.6, -10.9, 95.0],
	[BUCKET, 4.4, -3.0, 0.0], [BUCKET, 4.9, -2.6, 30.0], [BUCKET, 4.3, -2.2, 0.0], [BUCKET, 5.4, -3.3, 60.0],
	[CONE, 15.6, -3.0, 0.0], [CONE, 15.95, -2.2, 0.0], [CONE, 15.2, -2.35, 0.0],
	[WASHER, 15.9, -7.6, -90.0], [WASHER, 15.9, -6.7, -90.0], [BIN, 15.9, -5.3, 0.0], [BIN, 15.9, -4.6, 0.0],
	[TOILET, 7.8, -4.0, 160.0], [LAMP, 4.0, -9.2, 0.0], [CHAIR, 8.7, -3.3, 30.0],
	# Patio: grills, loungers, the patio set, plants.
	[GRILL, 0.6, 0.8, 0.0], [GRILL, 1.7, 0.7, 0.0], [GRILL, 2.5, 1.8, 0.0],
	[LOUNGER, -15.5, 2.6, 0.0], [LOUNGER, -14.3, 2.6, 0.0], [LOUNGER, -13.1, 2.6, 0.0],
	[CHAIR, -6.6, 0.8, 0.0], [CHAIR, -5.4, 0.8, 0.0], [CHAIR, -6.6, 2.6, 180.0], [CHAIR, -5.4, 2.6, 180.0],
	[PLANT, -9.4, -0.2, 0.0], [PLANT, -8.6, -0.2, 0.0], [PLANT, -16.4, -0.2, 0.0], [GNOME, -10.2, 3.6, 20.0], [BIN, 2.6, 3.5, 0.0],
	# Yard: the gnome garden, buckets by the hose, cones on the driveway, bins at the curb.
	[GNOME, -11.0, 8.2, 10.0], [GNOME, -10.1, 9.6, -25.0], [GNOME, -9.2, 8.4, 5.0], [GNOME, -8.3, 9.8, 30.0],
	[GNOME, -7.4, 8.3, -10.0], [GNOME, -10.7, 10.6, 15.0], [GNOME, -7.8, 10.7, -30.0], [GNOME, -9.2, 11.2, 0.0],
	[PLANT, -2.6, 6.2, 0.0], [PLANT, -1.9, 6.6, 0.0], [BUCKET, 2.8, 9.5, 0.0], [BUCKET, 3.3, 9.9, 40.0],
	[CONE, 5.4, 4.0, 0.0], [CONE, 5.4, 7.0, 0.0], [CONE, 5.4, 10.0, 0.0],
	[BIN, 15.8, 11.7, 0.0], [BIN, 15.05, 11.8, 0.0], [BIN, 16.0, 10.9, 0.0],
]

const CARPET := Color(0.62, 0.48, 0.42)
const TILE := Color(0.86, 0.86, 0.82)
const CONCRETE := Color(0.6, 0.6, 0.62)
const BATH_TILE := Color(0.7, 0.82, 0.88)
const STONE := Color(0.7, 0.67, 0.62)
const DRIVE := Color(0.42, 0.42, 0.44)
const COUNTER := Color(0.82, 0.8, 0.76)
const SOIL := Color(0.38, 0.27, 0.18)
const BALL := Color(0.8, 0.95, 0.25)
## The round's colours (procgen.gd plan; index 0 = classic).
const CARPETS := [CARPET, Color(0.45, 0.56, 0.42), Color(0.33, 0.39, 0.6), Color(0.76, 0.62, 0.32), Color(0.56, 0.36, 0.47)]
const TILES := [TILE, Color(0.72, 0.8, 0.88), Color(0.94, 0.82, 0.62), Color(0.62, 0.76, 0.62)]
const WALLS_C := [WALL, Color(0.96, 0.8, 0.6), Color(0.72, 0.87, 0.78), Color(0.94, 0.75, 0.76), Color(0.72, 0.8, 0.95)]
const UMBRELLAS := [Color(0.95, 0.4, 0.3), Color(0.3, 0.6, 0.9), Color(0.95, 0.8, 0.25), Color(0.4, 0.75, 0.4), Color(0.85, 0.45, 0.8)]

# ---------------------------------------------------------------- server state
var found: Array = []          # tagged props this round (they help hunt)
var _disg := {}                # pid -> kind index (disguised props)
var _locked := {}              # pid -> true
var _orig_shape := {}          # pid -> [Shape3D, Vector3]
var _taunt_t := {}             # pid -> seconds to the next forced taunt
var _last_taunt := {}          # pid -> _now of the last taunt
var _use_cd := {}
var _scrape_cd := {}
var _miss := {}                # pid -> wrong grabs this round
var _raw_b := {}               # pid -> last raw buttons seen (edge detection)
var _decoys: Array = []        # eids of the real scenery
var _balls: Array = []
var _noises: Array = []        # [{pos, t}] recent taunts / scrapes / squeaks (bot hunters listen)
var _bs := {}                  # bot brains
var _slots := {}               # pid -> slot pos (bot props)
var _play_t := 0.0
var _released := false
var _st_t := 0.0
var _now := 0.0
var _shot_bots: Array = []
var _shot_t := 0.0
var _headstart := HEADSTART
var _raw_m := {}              # pid -> the last fresh move input (unscaled)
var _orig_mass := {}          # pid -> body mass before the disguise
var _lab_talk := {}           # (labs) pid -> true: counts as talking
var layout: Array = LAYOUT    # this round's real scenery, [kind, x, z, yaw, base_y] (procgen.gd; seed 0 = LAYOUT)
var ph_seed := -1             # the match's seed (LevelSeed: --level-seed / --ph-seed / PH_SEED; labs: 0)
var round_seeds: Array = []   # the layout seed of each round so far (results details)
var _gen = null               # procgen.gd (server, made once)
var plan: Array = Procgen.CLASSIC_PLAN   # this round's house plan (procgen.gd; every peer: _build_dressing)
var _dress: Node3D = null      # what _build_dressing built
var _dress_key := ""
# results
var tags_by := {}
var survived := {}
var wrong_by := {}
var taunts_by := {}
var hit_by := {}
var _side := {"it": 0, "crowd": 0}

# ---------------------------------------------------------------- client state
var _cl := {}
var _blind: CanvasLayer = null
var _blind_lbl: Label = null
var _cones := {}
var _tag_hidden := {}
var _looks := {}               # pid -> [kind, holder]
var _me_arrow: MeshInstance3D = null
var _cam_round := -1
var _was_hiding := false
var _streams := {}
var _sfx_players: Array = []
var _sfx_i := 0


func _init() -> void:
	super._init()
	process_physics_priority = 50   # (_physics_process: after the players' own step)
	round_time = ROUND_TIME
	cam_dist = 8.0
	cam_pitch = -42.0
	spawn_center = Vector3(0, 1.0, 6.0)
	kill_y = -6.0


# ================================================================== the level (every peer)

func build_static() -> void:
	wall_in(Vector3(-20, -3, -16), Vector3(20, 0, 16))   # hard walls: nobody leaves the map (playtest 2026-11-28)
	# (the grass top sits 1 cm under the floors: at 5 cm a disguised gnome snagged on the patio's edge, playtest 2026-12-05)
	Build.box(self, Vector3(X1 - X0 + 6.0, 1, ZY - ZB + 6.0), Vector3(0, -0.51, 0), GRASS)
	Build.surround(self, Vector3(0, 0, 0), Vector2(X1 + 0.5, ZY + 0.5), 41, "swe")
	# Floors outside (top at y = 0); the rooms' floors are the round's (_build_dressing).
	Build.box(self, Vector3(20.0, 0.1, 5.0), Vector3(-7.0, -0.05, 1.5), STONE)
	Build.box(self, Vector3(8.0, 0.1, 14.0), Vector3(10.0, -0.05, 6.0), DRIVE)
	_build_walls()
	_build_fixtures()
	_build_yard()
	_build_dressing(Procgen.CLASSIC_PLAN)


## The collider of a _deco() model, fitted to its mesh (scripts/model_hull.gd; 2026-12-05 hitbox pass: the
## sofa's box was a metre of air over the seat, the car's over the hood). Without the model: the old box.
func _fitted(name: String, pos: Vector3, fit: Vector3, yaw: float, box: Vector3, box_c: Vector3, opts := {"slice": 0.5, "band": 0.3}, parent: Node = self) -> void:
	ModelHull.solid(parent, name, pos, fit, yaw, false, opts, [box, box_c])


func _deco(name: String, pos: Vector3, fit: Vector3, yaw := 0.0, fallback := Color(0, 0, 0, 0), stretch := false, parent: Node = self) -> void:
	if Build.model(parent, name, pos, fit, yaw, stretch) == null and not Net.dedicated and fallback.a > 0.0:
		Build.box(parent, fit, pos + Vector3(0, fit.y * 0.5, 0), fallback, Vector3(0, yaw, 0), false)


## The shell: the see-through front wall, barriers and fences (the solid walls are the round's: _build_dressing).
func _build_walls() -> void:
	for seg in [[X0, -13.5], [-10.5, -3.5], [-0.5, 6.5], [13.5, X1]]:
		Build.wall(self, seg[0], ZF, seg[1], ZF, 0.0, H, WALL_SEE, 0.2)
	# Nobody climbs out: player-only barriers over the walls and fences.
	Build.barrier(self, Vector3(X1 - X0, 6.0, 0.3), Vector3(0, 3.0, ZB))
	Build.barrier(self, Vector3(X1 - X0, 6.0, 0.3), Vector3(0, 3.0, ZY))
	for sx in [X0, X1]:
		Build.barrier(self, Vector3(0.3, 6.0, ZY - ZB), Vector3(sx, 3.0, (ZY + ZB) * 0.5))
		Build.fence_wall(self, Vector3(0.2, 1.4, ZY - ZF), Vector3(sx, 0.7, (ZY + ZF) * 0.5))
	Build.fence_wall(self, Vector3(X1 - X0, 1.4, 0.2), Vector3(0, 0.7, ZY))
	Build.board(self, "GARAGE", Vector3(15.0, 0, -0.4), 0.0, 30)


## The furniture that never moves: the bookcase, the tub, the counters, the garage shelves and workbench.
func _build_fixtures() -> void:
	_deco("furniture/bookcaseOpen", Vector3(-16.6, 0, -11.6), Vector3(0, 2.0, 0), -90.0, WOOD)
	Build.collider(self, Vector3(0.6, 2.0, 1.0), Vector3(-16.6, 1.0, -11.6))
	_deco("furniture/bathtub", Vector3(-15.0, 0, -12.4), Vector3(2.2, 0, 0), 0.0, WHITE)
	_fitted("furniture/bathtub", Vector3(-15.0, 0, -12.4), Vector3(2.2, 0, 0), 0.0, Vector3(2.2, 0.8, 1.05), Vector3(-15.0, 0.4, -12.4))
	for c in [[-6.6, -4.45], [-2.55, -0.45]]:
		var w: float = c[1] - c[0]
		Build.box(self, Vector3(w, COUNTER_TOP, 0.9), Vector3((c[0] + c[1]) * 0.5, COUNTER_TOP * 0.5, -12.5), COUNTER)
	Build.box(self, Vector3(5.0, 2.0, 0.5), Vector3(6.0, 1.0, -12.7), DARK_WOOD)
	for y in [0.6, 1.3]:
		Build.box(self, Vector3(5.0, 0.06, 0.55), Vector3(6.0, y, -12.4), WOOD, Vector3.ZERO, false)
	Build.box(self, Vector3(2.4, 0.9, 0.8), Vector3(12.2, 0.45, -12.5), WOOD)


## The round's house (procgen.gd plan, on every peer): room floors in its colours, the solid walls with its
## inner doorways, and the furniture groups where it puts them. Rebuilt only when the plan changes (the
## server in setup_round, a client when the state packet brings a new "hp"). Old and new overlap for one
## frame (queue_free), so nothing ever stands on no floor.
func _build_dressing(pl: Array) -> void:
	if not Procgen.plan_ok(pl):
		return
	var key := str(pl)
	if key == _dress_key:
		return
	_dress_key = key
	plan = pl.duplicate()
	if game != null and not game.is_server:
		Net.log_line("Just a Lamp house plan %s built" % key)   # (a client: the host logs it with the round's numbers)
	if _dress != null and is_instance_valid(_dress):
		_dress.queue_free()
	var d := Node3D.new()
	d.name = "Dressing"
	add_child(d)
	_dress = d
	var wc: Color = WALLS_C[int(pl[Procgen.P_COLOR + 2])]
	Build.box(d, Vector3(10.0, 0.1, 12.0), Vector3(-12.0, -0.05, -7.0), CARPETS[int(pl[Procgen.P_COLOR])])
	Build.box(d, Vector3(4.0, 0.12, 4.0), Vector3(-15.0, -0.04, -11.0), BATH_TILE)
	Build.box(d, Vector3(10.0, 0.1, 12.0), Vector3(-2.0, -0.05, -7.0), TILES[int(pl[Procgen.P_COLOR + 1])])
	Build.box(d, Vector3(14.0, 0.1, 12.0), Vector3(10.0, -0.05, -7.0), CONCRETE)
	# Back and side walls; the inner walls with this plan's doorways; the bathroom in the living room's corner.
	Build.wall(d, X0, ZB, X1, ZB, 0.0, H, wc, 0.2)
	Build.wall(d, X0, ZB, X0, ZF, 0.0, H, wc, 0.2)
	Build.wall(d, X1, ZB, X1, ZF, 0.0, H, wc, 0.2)
	for w in Procgen.inner_walls(pl):
		Build.wall(d, w[0], w[1], w[0], w[2], 0.0, H, wc, 0.2)
	Build.wall(d, X0, -9.0, -14.6, -9.0, 0.0, H, wc, 0.2)
	Build.wall(d, -13.0, ZB, -13.0, -9.0, 0.0, H, wc, 0.2)
	# Living room: TV cabinet, the sofa facing it, the rug (group 0).
	var xf := Procgen.group_xf(pl, 0)
	var t: float = xf[2]
	var p := _gp(xf, -12.0, -12.6)
	_deco("furniture/cabinetTelevision", p, Vector3(2.0, 0, 0), t, WOOD, false, d)
	Build.collider(d, Vector3(2.0, CAB_TOP, 0.62), p + Vector3(0, CAB_TOP * 0.5, 0), t)
	p = _gp(xf, -12.0, -6.6)
	_deco("furniture/loungeSofaLong", p, Vector3(3.0, 0, 0), 180.0 + t, Color(0.4, 0.55, 0.7), false, d)
	_fitted("furniture/loungeSofaLong", p, Vector3(3.0, 0, 0), 180.0 + t, Vector3(3.0, 0.9, 1.1), p + Vector3(0, 0.45, 0), {"slice": 0.5, "band": 0.3}, d)
	_deco("furniture/rugRectangle", _gp(xf, -12.0, -9.4, 0.01), Vector3(3.4, 0, 0), t, Color(0, 0, 0, 0), false, d)
	# Kitchen table (group 1).
	xf = Procgen.group_xf(pl, 1)
	p = _gp(xf, KITCHEN_TABLE.x, KITCHEN_TABLE.z)
	_deco("furniture/table", p, Vector3(2.0, 0, 0), xf[2], WOOD, false, d)
	Build.collider(d, Vector3(2.0, 0.78, 1.05), p + Vector3(0, 0.39, 0), xf[2])
	# Patio umbrella table (group 2).
	xf = Procgen.group_xf(pl, 2)
	p = _gp(xf, PATIO_TABLE.x, PATIO_TABLE.z)
	_deco("furniture/tableRound", p, Vector3(1.4, 0, 0), xf[2], WOOD, false, d)
	Build.collider(d, Vector3(1.2, 0.75, 1.2), p + Vector3(0, 0.38, 0), xf[2])
	Build.cyl(d, 0.05, 2.4, p + Vector3(0, 1.2, 0), WHITE, Vector3.ZERO, false)
	Build.cyl(d, 1.5, 0.1, p + Vector3(0, 2.4, 0), UMBRELLAS[int(pl[Procgen.P_COLOR]) % UMBRELLAS.size()], Vector3.ZERO, false)
	# The car (group 3).
	xf = Procgen.group_xf(pl, 3)
	p = _gp(xf, 11.5, -7.2)
	_deco("car/sedan", p, Vector3(0, 0, 4.2), xf[2], Color(0.7, 0.2, 0.2), false, d)
	_fitted("car/sedan", p, Vector3(0, 0, 4.2), xf[2], Vector3(1.9, 1.4, 4.2), p + Vector3(0, 0.7, 0), {"slice": 0.6, "band": 0.35}, d)


## Classic point (x, z) of a group, where this plan puts it.
static func _gp(xf: Array, x: float, z: float, y := 0.0) -> Vector3:
	var q: Vector2 = Procgen.move_pt(xf, Vector2(x, z))
	return Vector3(q.x, y, q.y)


func _build_yard() -> void:
	Build.box(self, Vector3(5.6, 0.08, 4.4), Vector3(-9.2, -0.02, 9.6), SOIL, Vector3.ZERO, false)
	for f in [[-11.6, 7.6, "nature/flower_redA"], [-6.9, 7.8, "nature/flower_yellowA"], [-6.9, 11.4, "nature/flower_purpleA"], [-11.6, 11.5, "nature/flower_yellowA"]]:
		_deco(str(f[2]), Vector3(f[0], 0, f[1]), Vector3(0, 0.5, 0))
	Build.board(self, "GNOME GARDEN", Vector3(-9.2, 0, 7.0), 0.0, 30)
	_deco("nature/tree_oak", Vector3(-14.5, 0, 10.0), Vector3(0, 6.0, 0), 0.0, Color(0.3, 0.55, 0.25))
	Build.cyl(self, 0.35, 3.0, Vector3(-14.5, 1.5, 10.0), DARK_WOOD, Vector3.ZERO, true).visible = false
	for b in [[-3.5, 11.9], [-1.5, 12.0], [0.5, 11.9]]:
		_deco("nature/plant_bushLarge", Vector3(b[0], 0, b[1]), Vector3(1.6, 1.2, 1.4), 0.0, Color(0.25, 0.5, 0.22))
		_fitted("nature/plant_bushLarge", Vector3(b[0], 0, b[1]), Vector3(1.6, 1.2, 1.4), 0.0, Vector3(1.5, 1.1, 1.2), Vector3(b[0], 0.55, b[1]), {"slice": 0.35, "band": 0.25})
	_deco("survival/bucket", BALLS_AT + Vector3(1.0, 0, 0.4), Vector3(0, 0.5, 0))
	Build.paint(self, "BALLS", BALLS_AT + Vector3(0, 0.03, 0.9), 44, WHITE)


# ================================================================== helpers (both sides)

static func _flat(a: Vector3, b: Vector3) -> float:
	return Vector2(a.x - b.x, a.z - b.z).length()


static func room_of(p: Vector3) -> String:
	if p.z >= ZF:
		return "yard"
	if p.x < -7.0:
		return "bath" if p.x < -13.0 and p.z < -9.0 else "living"
	return "kitchen" if p.x < 3.0 else "garage"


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


func is_hunter(pid: int) -> bool:
	return is_it(pid) or found.has(pid)


func _props() -> Array:
	var out: Array = []
	for p in players():
		if not is_hunter(p.peer_id) and in_round(p.peer_id):
			out.append(p)
	return out


func _hunters() -> Array:
	var out: Array = []
	for p in players():
		if is_hunter(p.peer_id) and in_round(p.peer_id):
			out.append(p)
	return out


## A player who joins mid-round sits it out (round machine) on the driveway by the ball pile.
func bench_spot(_p):
	return Vector3(13.4, 1.0, COUNT_Z)


func hiding() -> bool:
	return phase == "countdown" or (phase == "play" and not _released)


## round_mode countdown_freeze: the countdown is hiding time, so only the seekers wait frozen.
func freeze_in_countdown(pid: int) -> bool:
	return is_it(pid)


static func kind_of(e) -> int:
	var d = e.get("data")
	if d is Dictionary and (d as Dictionary).has("kind"):
		return int(d["kind"])
	return -1


func _arg(name: String) -> String:
	for a in OS.get_cmdline_user_args():
		if a == "--" + name:
			return "1"
		if a.begins_with("--" + name + "="):
			return a.substr(name.length() + 3)
	return ""


func _fx_all(method: String, args: Array) -> void:
	if not Net.dedicated:
		callv(method, args)
	for pid in Net.players.keys():
		if pid != 1:
			callv("rpc_id", [pid, method] + args)


func _count_spot(k: int) -> Vector3:
	var xs: Array = COUNT_X[clampi(_its.size(), 1, 2) - 1]
	return Vector3(xs[mini(k, xs.size() - 1)], 0.95, COUNT_Z)


func _prop_spot(i: int) -> Vector3:
	return Vector3(-4.0 + (i % 6) * 1.6, 1.0, 5.2 + float(i / 6 % 3) * 1.6)   # 18 spots (16 players)


## What {use} would copy from pos looking along aim: the best real-scenery object in reach (or null).
## Horizontal aim only (the orbit camera looks down a lot). Both sides (the client shows the prompt).
func use_target(pos: Vector3, aim: Vector3):
	var chest := pos + Vector3.UP * 0.3
	var af := Vector3(aim.x, 0, aim.z)
	if af.length() < 0.05:
		return null
	af = af.normalized()
	var best = null
	var bs := INF
	for e in game.entities.values():
		if not is_instance_valid(e) or kind_of(e) < 0:
			continue
		var to: Vector3 = e.global_position - chest
		var flat := Vector3(to.x, 0, to.z)
		var d := flat.length()
		if d > USE_R or absf(to.y) > 2.5:
			continue
		var ang := 0.0 if d < 0.05 else af.angle_to(flat / d)
		if ang > deg_to_rad(USE_ANG) and d > 1.3:
			continue
		var sc := ang * 3.0 + d * 0.25
		if sc < bs:
			bs = sc
			best = e
	return best


# ================================================================== round machine hooks

func server_start() -> void:
	round_time = float(setting("round_time"))   # the pre-match ROUND TIME row (90 / 120 s; labs below may shorten it)
	match Net.lab:
		"ph_disguise", "ph_wrong", "ph_tag", "ph_hide", "ph_step": _lab_bots(1)
		"ph_taunt": _lab_bots(2)
		"ph_match": _lab_bots(7)
		"ph_bots": _lab_bots(int(_arg("ph-lab-n")) - 1 if _arg("ph-lab-n") != "" else 7)
		"ph_rules": _lab_bots(2)
	if Net.lab in ["ph_disguise", "ph_wrong", "ph_tag", "ph_hide", "ph_taunt", "ph_rules", "ph_step"]:
		_headstart = 3.0
	if _arg("ph-headstart") != "":
		_headstart = float(_arg("ph-headstart"))
	if Net.lab == "ph_hide":
		round_time = _headstart + 25.0
	elif Net.lab == "ph_taunt":
		round_time = _headstart + 66.0
	super.server_start()
	if Net.short_rounds:
		_headstart = minf(_headstart, round_time * 0.3)
	var n := int(_arg("ph-bots"))
	for k in n:
		var pid := 950 + k
		game.spawn("player", _prop_spot(k + 1), {"peer": pid, "name": "Kid%d" % (k + 1), "color": Color.from_hsv(k * 0.27, 0.6, 0.9)})
		_shot_bots.append(pid)


func _lab_bots(n: int) -> void:
	for k in n:
		var pid := 900 + k
		game.spawn("player", _prop_spot(k + 1), {"peer": pid, "name": "Bot" + "ABCDEFGHIJK"[k], "color": Color.from_hsv(k * 0.27, 0.6, 0.9)})
		_bots.append(pid)


func _forced_its() -> Array:
	match Net.lab:
		"ph_wrong", "ph_tag", "ph_rules": return [1]
		"ph_disguise", "ph_hide", "ph_step": return [900]
		"ph_taunt": return [901]
	match _arg("ph-it"):
		"host": return [1]
		"bots": return _shot_bots.slice(0, 1)
		"client":
			for pid in everyone():
				if pid != 1 and not _shot_bots.has(pid):
					return [pid]
	return []


func _pick_its() -> void:
	super._pick_its()
	var f := _forced_its()
	if not f.is_empty():
		var other: Array = _its.filter(func(x): return not f.has(x))
		_its = f if _its.size() < 2 or other.is_empty() else [f[0], other[0]]


## The clock ran out: every prop still unfound wins the round.
func timeout_winners() -> Array:
	var out: Array = []
	for p in _props():
		out.append(p.peer_id)
	return out


func round_spawn(pid: int, i: int) -> Vector3:
	var k := _its.find(pid)
	if k >= 0:
		return _count_spot(k)
	return _prop_spot(i)


func spawn_point(pid: int, idx: int) -> Vector3:
	return round_spawn(pid, idx)


func on_player_spawned(p) -> void:
	# (Joined mid-round: the round machine benches them until the next round; they no longer join the hunt.)
	if in_round(p.peer_id):
		respawn(p, round_spawn(p.peer_id, players().size()))


func on_player_fell(p) -> void:
	respawn(p, _prop_spot(randi() % 12))


func on_prop_fell(prop) -> void:
	if _balls.has(prop.eid):
		reset_prop(prop, BALLS_AT + Vector3(randf_range(-0.6, 0.6), 0.4, randf_range(-0.4, 0.4)))


func setup_round(_n: int) -> void:
	for p in players():
		_undisguise(p)
	found.clear()
	_disg.clear()
	_locked.clear()
	_taunt_t.clear()
	_last_taunt.clear()
	_use_cd.clear()
	_scrape_cd.clear()
	_miss.clear()
	_noises.clear()
	_bs.clear()
	_slots.clear()
	_play_t = 0.0
	_released = false
	_new_layout(_n)
	_reset_scenery()
	_broadcast_state()


## The front doors, WANDER points, the bathroom door, the count spots and the ball pile: procgen.gd's validator
## proves a generated layout leaves them all connected.
static func walk_points() -> Array:
	var pts: Array = [Vector3(-12.0, 0, ZF + 1.0)]
	for r in DOORS:
		pts.append(Vector3(DOORS[r][0], 0, ZF - 1.0))
		pts.append(Vector3(DOORS[r][0], 0, ZF + 1.0))
	pts.append_array(WANDER)
	pts.append_array([BATH_DOOR + Vector3(0, 0, -1.0), BATH_DOOR + Vector3(0, 0, 1.0),
		Vector3(8.0, 0, COUNT_Z), Vector3(10.0, 0, COUNT_Z), BALLS_AT])   # (+ this plan's inner doorways: procgen.gd)
	return pts


func procgen():
	if _gen == null:
		_gen = Procgen.new(LAYOUT, KINDS, walk_points())
	return _gen


## Round n's layout seed: the match seed for round 1 (so --level-seed=N repeats layout N), then one derived
## from it per round (a new house every round). 0 stays 0 (every round classic).
static func round_seed(match_seed: int, n: int) -> int:
	if match_seed <= 0 or n <= 1:
		return maxi(match_seed, 0)
	return 1 + Seeded.derive(match_seed, ["ph_round", n]) % 999999


func _new_layout(n: int) -> void:
	if ph_seed < 0:
		ph_seed = level_seed_for("ph", {"seeded_labs": PROCGEN_LABS})   # (the pre-match LEVEL row, round_mode.gd)
	var s := round_seed(ph_seed, n)
	var g: Dictionary = procgen().generate(s)
	layout = g["rows"]
	round_seeds.append(s)
	_build_dressing(g["plan"])
	Net.log_line("Just a Lamp round %d house %d (%s): plan %s, %d pieces, %d swaps, %d slides, %d moved, %d dropped, try %d%s" % [n, s,
		"classic" if s == 0 else "generated", str(g["plan"]), layout.size(), int(g["swaps"]), int(g["slides"]), int(g["moves"]), int(g["drops"]),
		int(g["attempt"]), ", FALLBACK" if g["fallback"] else ""])


const PROCGEN_LABS := ["ph_procgen", "ph_bots"]   # (ph_bots: generated houses, where bot hunters can't go by memory)


## Real scenery where this round's layout puts it (spawned once; a piece of another kind, or a missing one,
## is respawned; pieces the layout no longer has are removed).
func _reset_scenery() -> void:
	var live: Array = []
	for i in layout.size():
		var row: Array = layout[i]
		var k: int = row[0]
		var kd: Dictionary = KINDS[k]
		var size: Vector3 = kd["size"]
		var base: float = float(row[4]) if row.size() > 4 else 0.0
		var xf := Transform3D(Basis(Vector3.UP, deg_to_rad(float(row[3]))), Vector3(row[1], base + size.y * 0.5 + 0.02, row[2]))
		var e = game.entities.get(_decoys[i]) if i < _decoys.size() else null
		if e != null and is_instance_valid(e) and kind_of(e) != k:
			game.despawn(e.eid)
			e = null
		if e == null or not is_instance_valid(e):
			var d := {"name": kd["label"], "kind": k, "mass": kd["mass"], "fragility": 0.0, "friction": 0.9,
				"damp": 0.4, "adamp": 1.5, "bounce": 0.0}
			if kd.has("model"):
				d["parts"] = [{"shape": "box", "size": size, "color": Color(0.7, 0.7, 0.7)}]
				d["model"] = kd["model"]
				d["model_uniform"] = true
			else:
				d["parts"] = kd["parts"]
			e = game.spawn("prop", xf, d)
			e.set_meta("decoy", true)
		else:
			e.global_transform = xf
			e.linear_velocity = Vector3.ZERO
			e.angular_velocity = Vector3.ZERO
			e.last_v = Vector3.ZERO
		live.append(e.eid)
	for i in range(layout.size(), _decoys.size()):
		var gone = game.entities.get(_decoys[i])
		if gone != null and is_instance_valid(gone):
			game.despawn(gone.eid)
	_decoys = live
	var bl: Array = []
	for i in N_BALLS:
		var b = game.entities.get(_balls[i]) if i < _balls.size() else null
		var at := BALLS_AT + Vector3(-0.9 + (i % 3) * 0.45, 0.2, -0.3 + (i / 3) * 0.45)
		if b == null or not is_instance_valid(b):
			b = game.spawn("prop", at, {"name": "Tennis ball", "parts": [{"shape": "sphere", "radius": 0.12, "color": BALL}],
				"mass": 0.6, "fragility": 0.0, "bounce": 0.55, "ball": true})
		else:
			reset_prop(b, at)
		bl.append(b.eid)
	_balls = bl


## Round 1 of the base class picks the hunter before anyone has spawned: pick once people are here.
func _ensure_its() -> void:
	if phase == "done" or phase == "post":
		return
	if _its.is_empty() and everyone().size() >= 2:
		if _arg("ph-it") == "client" and _forced_its().is_empty():
			return   # (debug) wait for the screenshot client
		_pick_its()
		var i := 0
		for p in players():
			respawn(p, round_spawn(p.peer_id, i) + Vector3.UP * 0.3)
			i += 1
		game.announce("HUNTER: " + _names(_its), true)
	elif phase == "play" and not _its.is_empty() and _present_its().is_empty() and not Net.lab.begins_with("ph_"):
		end_round(timeout_winners())   # the hunter left


func server_tick(dt: float) -> void:
	_now += dt
	if Net.lab == "ph_procgen":
		_lab_procgen()
		return
	_ensure_its()
	if _arg("ph-auto") != "" and (phase == "countdown" or phase == "play") and not _released and not _its.is_empty():
		var want := -1
		for k in KINDS.size():
			if KINDS[k]["id"] == _arg("ph-kind"):
				want = k
		for p in _props():
			if not _disg.has(p.peer_id):
				auto_hide(p, want)
	# (screenshots) --ph-me=gnome@-12,4.4: the host becomes that, standing there, locked
	var me_arg := _arg("ph-me")
	var host = _player(1)
	if me_arg.contains("@") and host != null and not is_hunter(1) and (phase == "countdown" or phase == "play") and not _disg.has(1):
		var xz := me_arg.get_slice("@", 1).split(",")
		for k in KINDS.size():
			if KINDS[k]["id"] == me_arg.get_slice("@", 0):
				respawn(host, Vector3(float(xz[0]), 1.0, float(xz[1])))
				_disguise(host, k)
				_set_lock(host, true)
	super.server_tick(dt)
	_st_t -= dt
	if _st_t <= 0.0:
		_st_t = 0.1
		_broadcast_state()


## After every player's physics step (process_physics_priority, _ready): a prop's grab candidate is cleared
## from net_flags, so neither the crosshair's grab ring nor player.gd's yellow arrow suggests {grab} on the
## lamp you'd rather BECOME ({grab} locks you; _update_marker points the arrow at the {use} target instead).
func _physics_process(_dt: float) -> void:
	if game == null or not game.is_server:
		return
	for p in players():
		if not is_hunter(p.peer_id) and (int(p.net_flags) & 1) == 0:
			p.net_flags = int(p.net_flags) & 0xFF


func _drive_bots(dt: float) -> void:
	super._drive_bots(dt)
	if phase != "done":
		_shot_t += dt
		for pid in _shot_bots:
			game.inputs[pid] = bot_input(pid, _shot_t)
		if not _shot_bots.is_empty() and _arg("ph-host-bot") != "":
			game.inputs[1] = bot_input(1, _shot_t)
		_lab_drive(dt)
	_hold_hunters()
	_filter_inputs(dt)


## While props hide, hunters can't move or press anything and stay on the counting spot.
func _hold_hunters() -> void:
	if not hiding():
		return
	for k in _its.size():
		var p = _player(_its[k])
		if p == null:
			continue
		game.inputs[p.peer_id] = {"m": Vector2.ZERO, "r": Vector2.ZERO, "a": Vector3(0, 0, 1), "b": 0, "_f": true}
		var spot := _count_spot(k)
		if p.grab_target != null:
			p._release()
		if _flat(p.global_position, spot) > 0.35 or p.global_position.y > 2.0:
			respawn(p, spot)
		p.facing = Vector3(0, 0, 1)


## Every player's buttons pass through here before player.gd sees them. Props: {use} disguises, {grab}
## locks, {slap} taunts; none of them reach player.gd (props never grab or slap). Movement is scaled by
## what you are. Hunters: no empty-handed slap (it would be a free, penalty-free test).
func _filter_inputs(_dt: float) -> void:
	if phase == "done":
		return
	for p in players():
		var pid: int = p.peer_id
		var inp: Dictionary = game.inputs.get(pid, {})
		if inp.is_empty():
			continue
		var fresh := not inp.has("_f")
		var b: int = int(inp.get("b", 0))
		var raw: int = b if fresh else int(_raw_b.get(pid, 0))
		var pressed := (raw & ~int(_raw_b.get(pid, 0))) if fresh else 0
		_raw_b[pid] = raw
		var out := inp.duplicate()
		out["_f"] = true
		if is_hunter(pid):
			if p.grab_target == null:
				b &= ~4
			out["b"] = b
			game.inputs[pid] = out
			continue
		if phase == "play" or phase == "countdown":
			if pressed & 8:
				_try_disguise(p)
			if (pressed & 2) and _disg.has(pid):
				_set_lock(p, not _locked.has(pid))
			if (pressed & 4) and _released and _now - float(_last_taunt.get(pid, -99.0)) > TAUNT_MIN_GAP:
				_taunt(p, true)
		b &= ~(2 | 4 | 8)
		# Scale the RAW stick, never an already-scaled one (review 3.25 S4: a tick with no fresh input
		# re-scaled the stored move, so remote props slowed down under jitter).
		if fresh:
			_raw_m[pid] = inp.get("m", Vector2.ZERO)
		var m: Vector2 = _raw_m.get(pid, inp.get("m", Vector2.ZERO))
		if _disg.has(pid):
			var kd: Dictionary = KINDS[_disg[pid]]
			m *= float(kd["speed"])
			if float(kd["speed"]) < 0.7:
				b &= ~1   # fridges don't jump
		if _locked.has(pid):
			m = Vector2.ZERO
			b &= ~(1 | 16)
			if p.grab_target != null:
				p._release()
		out["m"] = m
		out["b"] = b
		game.inputs[pid] = out


func _try_disguise(p) -> void:
	var pid: int = p.peer_id
	if _now < float(_use_cd.get(pid, 0.0)) or p.knocked > 0.0:
		return
	var aim: Vector3 = p.aim if p.aim.length() > 0.1 else p.facing
	var t = use_target(p.global_position, aim)
	if t == null:
		return
	_use_cd[pid] = _now + USE_CD
	_disguise(p, kind_of(t), t)


## (labs) The size of a disguise collider: its points' bounding box.
static func _shape_size(cs: CollisionShape3D) -> Vector3:
	var lo := Vector3.INF
	var hi := -Vector3.INF
	for q in (cs.shape as ConvexPolygonShape3D).points:
		lo = lo.min(q)
		hi = hi.max(q)
	return (hi - lo).snappedf(0.001)


func _shape_of(p) -> CollisionShape3D:
	for c in p.get_children():
		if c is CollisionShape3D:
			return c
	return null


func _disguise(p, k: int, src = null) -> void:
	var pid: int = p.peer_id
	var cs := _shape_of(p)
	if cs == null:
		return
	if not _orig_shape.has(pid):
		_orig_shape[pid] = [cs.shape, cs.position]
	var size: Vector3 = KINDS[k]["size"]
	cs.shape = disguise_shape(size)
	cs.position = Vector3(0, -0.85 + size.y * 0.5, 0)
	var was: bool = _disg.has(pid)
	_disg[pid] = k
	# Weigh what you copy (review 3.25 S1): bumping a "bucket" that doesn't budge was a free test.
	# (player.gd scales its walk force and jump by mass, so speed doesn't change.)
	if not _orig_mass.has(pid):
		_orig_mass[pid] = p.mass
	p.mass = float(KINDS[k]["mass"])
	if src != null and is_instance_valid(src):
		var f: Vector3 = -src.global_basis.z
		f.y = 0.0
		if f.length() > 0.1:
			f = f.normalized()
			p.facing = f
			p.global_basis = Basis(Vector3.UP, atan2(-f.x, -f.z))
			p.angular_velocity = Vector3.ZERO
	if _locked.has(pid):
		_set_lock(p, false)
	_sound("poof", p.global_position, 0.8, 1.3)
	_fx_all("_c_puff", [p.global_position, "poof"])
	if not was:
		_taunt_t[pid] = randf_range(8.0, TAUNT_T)
	lab_m["disguises"] = int(lab_m.get("disguises", 0)) + 1
	_broadcast_state()


## A disguised player's collider: the thing's box (a bit narrower) with its bottom edges cut off (CHAMFER),
## so it rides over a lip like the capsule does. A plain box's flat bottom edge caught on the 5 cm step from
## the grass onto the patio and stopped a gnome dead (playtest 2026-12-05). Centred like the box.
const CHAMFER := 0.12
static func disguise_shape(size: Vector3) -> ConvexPolygonShape3D:
	var h := size * Vector3(0.95, 1.0, 0.95) * 0.5
	var c := minf(CHAMFER, minf(h.x, h.z) * 0.45)
	var pts := PackedVector3Array()
	for sx in [-1.0, 1.0]:
		for sz in [-1.0, 1.0]:
			pts.append(Vector3(sx * h.x, h.y, sz * h.z))                       # top corners
			pts.append(Vector3(sx * h.x, -h.y + c, sz * h.z))                  # where the chamfer starts
			pts.append(Vector3(sx * (h.x - c), -h.y, sz * (h.z - c)))          # the (smaller) bottom face
	var sh := ConvexPolygonShape3D.new()
	sh.points = pts
	return sh


func _undisguise(p) -> void:
	var pid: int = p.peer_id
	var cs := _shape_of(p)
	if cs != null and _orig_shape.has(pid):
		cs.shape = _orig_shape[pid][0]
		cs.position = _orig_shape[pid][1]
	if _orig_mass.has(pid):
		p.mass = float(_orig_mass[pid])
		_orig_mass.erase(pid)
	_disg.erase(pid)
	_set_lock(p, false)


func _set_lock(p, on: bool) -> void:
	var pid: int = p.peer_id
	if on:
		_locked[pid] = true
		p.angular_velocity = Vector3.ZERO
		p.global_basis = Basis(Vector3.UP, p.global_rotation.y)
	else:
		_locked.erase(pid)
	p.axis_lock_angular_x = on
	p.axis_lock_angular_y = on
	p.axis_lock_angular_z = on


func end_round(winners: Array) -> void:
	if phase != "play":
		return
	var it_won := not winners.is_empty() and is_it(winners[0])
	_side["it" if it_won else "crowd"] += 1
	for pid in winners:
		if not is_it(pid):
			survived[pid] = survived.get(pid, 0) + 1
	super.end_round(winners)
	_lab_round_end(winners, it_won)


# ================================================================== the game (server)

func round_tick(dt: float) -> void:
	_play_t += dt
	if not _released and _play_t >= _headstart:
		_released = true
		game.announce("READY OR NOT... THE HUNT IS ON!", true)
		for p in _hunters():
			_sound("jingle", p.global_position, 1.2, 0.8)
		for p in _props():
			if not _taunt_t.has(p.peer_id):
				_taunt_t[p.peer_id] = randf_range(8.0, TAUNT_T)
	if _released:
		_tick_checks()
		_tick_taunts(dt)
		_tick_scrapes(dt)
		_tick_balls()
	_lab_measure(dt)
	if phase == "play" and _released and _props().is_empty() and not _present_its().is_empty():
		game.announce("EVERY PROP FOUND!", true)
		end_round(_present_its())


## A hunter holding something: a prop-player is tagged, real scenery buzzes and stuns the hunter.
func _tick_checks() -> void:
	for h in _hunters():
		var t = h.grab_target
		if t == null or not is_instance_valid(t):
			continue
		if t.has_meta("is_player"):
			var tid: int = int(t.peer_id)
			if not is_hunter(tid):
				h._release()
				_tag(tid, h.peer_id)
				if not is_it(h.peer_id):
					credit_helper(h.peer_id)   # 1 vs All: a found prop hunting with the IT made a tag
		elif t.has_meta("decoy"):
			_wrong(h, t)


func _wrong(h, t) -> void:
	var pid: int = h.peer_id
	var n: int = int(_miss.get(pid, 0))
	_miss[pid] = n + 1
	wrong_by[pid] = wrong_by.get(pid, 0) + 1
	var stun := minf(STUN_BASE + STUN_STEP * n, STUN_MAX)
	h.knock(stun)   # (knock lets go of it too)
	_play_sfx("buzz", t.global_position + Vector3.UP * 0.5, 1.0)
	_fx_all("_c_puff", [t.global_position + Vector3.UP * 0.4, "dust"])
	_tell(pid, "JUST A %s" % str(KINDS[kind_of(t)]["label"]).to_upper())
	lab_m["wrong"] = int(lab_m.get("wrong", 0)) + 1
	lab_m["last_stun"] = stun


func _tag(pid: int, by: int) -> void:
	if found.has(pid):
		return
	found.append(pid)
	tags_by[by] = tags_by.get(by, 0) + 1
	var p = _player(pid)
	if p != null:
		var was: int = int(_disg.get(pid, -1))
		_undisguise(p)
		p.knock(0.6)
		p.apply_central_impulse(Vector3.UP * 3.0 * p.mass)
		_play_sfx("ding", p.global_position + Vector3.UP, 1.0)
		_fx_all("_c_puff", [p.global_position + Vector3.UP * 0.6, "tag"])
		var what: String = (" (the %s)" % str(KINDS[was]["label"]).to_lower()) if was >= 0 else ""
		var left := _props().size()
		game.announce("FOUND %s%s! (by %s)  %d still hiding" % [_nm(pid), what, _nm(by), left], left > 0)
	_bs.erase(pid)
	_taunt_t.erase(pid)
	lab_m["tags"] = int(lab_m.get("tags", 0)) + 1
	_broadcast_state()


func _taunt_gap() -> float:
	var alive := _props().size()
	var total := alive + found.size()
	if alive <= maxi(1, ceili(total * 0.25)) and total > 1 or round_left <= LATE_T:
		return TAUNT_FAST
	return TAUNT_T


func _tick_taunts(dt: float) -> void:
	var gap := _taunt_gap()
	for p in _props():
		var pid: int = p.peer_id
		var t := float(_taunt_t.get(pid, gap)) - dt
		t = minf(t, gap)   # the pace picks up the moment you're one of the last
		if t <= 0.0:
			_taunt(p, false)
			t = gap
		_taunt_t[pid] = t


func _taunt(p, on_purpose: bool) -> void:
	var pid: int = p.peer_id
	var pos: Vector3 = p.global_position + Vector3.UP * 0.2
	var s: String = TAUNTS[randi() % TAUNTS.size()]
	_play_sfx(s, pos, randf_range(0.9, 1.15))
	_fx_all("_c_puff", [pos + Vector3.UP * 0.4, "note"])
	_noises.append({"pos": p.global_position, "t": _now})
	_last_taunt[pid] = _now
	_taunt_t[pid] = _taunt_gap()
	if on_purpose:
		taunts_by[pid] = taunts_by.get(pid, 0) + 1
	var tl: Array = lab_m.get("_taunts", [])
	tl.append([pid, snappedf(_play_t, 0.01), on_purpose])
	lab_m["_taunts"] = tl


## Shuffling near a hunter scrapes (sound + dust). Standing still is silent.
func _tick_scrapes(dt: float) -> void:
	_noises = _noises.filter(func(n): return _now - float(n["t"]) < 6.0)
	var hs := _hunters()
	for p in _props():
		var pid: int = p.peer_id
		_scrape_cd[pid] = float(_scrape_cd.get(pid, 0.0)) - dt
		if not _disg.has(pid) or float(_scrape_cd[pid]) > 0.0:
			continue
		var talking := voice_level(pid) > TALK_LEVEL or _lab_talk.has(pid)
		if Vector2(p.linear_velocity.x, p.linear_velocity.z).length() < SCRAPE_SPEED and not talking:
			continue
		var near := false
		for h in hs:
			if h.global_position.distance_to(p.global_position) < SCRAPE_R:
				near = true
		if not near:
			continue
		_scrape_cd[pid] = SCRAPE_CD
		_noises.append({"pos": p.global_position, "t": _now})
		_play_sfx("scrape", p.global_position, randf_range(0.85, 1.2))
		_fx_all("_c_puff", [p.global_position + Vector3.DOWN * 0.7, "dust"])
		lab_m["scrapes"] = int(lab_m.get("scrapes", 0)) + 1


## A thrown ball that hits a prop-player: squeak, puff, and it falls over (unless locked).
func _tick_balls() -> void:
	for id in _balls:
		var b = game.entities.get(id)
		if b == null or not is_instance_valid(b) or int(b.get_meta("grabbers", 0)) > 0:
			continue
		if b.linear_velocity.length() < BALL_HIT_V or _now < float(b.get_meta("hit_cd", 0.0)):
			continue
		var by: int = int(b.get_meta("last_toucher", 0))
		if not is_hunter(by):
			continue
		for p in _props():
			if not _disg.has(p.peer_id):
				continue
			var size: Vector3 = KINDS[_disg[p.peer_id]]["size"]
			var lp: Vector3 = p.global_transform.affine_inverse() * b.global_position - Vector3(0, -0.85 + size.y * 0.5, 0)
			var half := size * 0.5 + Vector3.ONE * 0.2
			if absf(lp.x) < half.x and absf(lp.y) < half.y and absf(lp.z) < half.z:
				b.set_meta("hit_cd", _now + 0.6)
				hit_by[by] = hit_by.get(by, 0) + 1
				_play_sfx("taunt_squeak", p.global_position, 1.5)
				_fx_all("_c_puff", [p.global_position + Vector3.UP * 0.3, "note"])
				_noises.append({"pos": p.global_position, "t": _now})
				if not _locked.has(p.peer_id):
					p.knock(0.5)
				lab_m["ball_hits"] = int(lab_m.get("ball_hits", 0)) + 1
				break
		if _now < float(b.get_meta("hit_cd", 0.0)):
			continue
		# A ball that hits real scenery: the thrower is stunned a moment (review 3.25 S1: balls were free tests).
		for did in _decoys:
			var e = game.entities.get(did)
			if e == null or not is_instance_valid(e):
				continue
			var size: Vector3 = KINDS[kind_of(e)]["size"]
			var lp: Vector3 = e.global_transform.affine_inverse() * b.global_position
			var half := size * 0.5 + Vector3.ONE * 0.16
			if absf(lp.x) < half.x and absf(lp.y) < half.y and absf(lp.z) < half.z:
				b.set_meta("hit_cd", _now + 0.6)
				var h = _player(by)
				if h != null and h.knocked <= 0.0:
					h.knock(BALL_MISS_STUN)
					_play_sfx("buzz", e.global_position + Vector3.UP * 0.5, 1.3)
					lab_m["ball_misses"] = int(lab_m.get("ball_misses", 0)) + 1
				break


func round_lines() -> Array:
	# Only what you need now (owner): how many props are left. The hiding countdown is the big centre number.
	return ["PROPS LEFT %d" % _props().size()]


func hud() -> Dictionary:
	var d := super.hud()
	if phase == "play" and not _released:
		d["center"] = "HIDE!  %d" % ceili(_headstart - _play_t)
	return d


func extra_results() -> Array:
	var lines: Array = ["Hunter rounds: %d   Prop rounds: %d" % [_side["it"], _side["crowd"]]]
	award(lines, survived, "Best in show: %s (%d rounds never found)")
	award(lines, tags_by, "Bloodhound: %s (%d tags)")
	award(lines, taunts_by, "Show-off: %s (%d taunts on purpose)")
	award(lines, hit_by, "Good arm: %s (%d ball hits)")
	award(lines, wrong_by, "Hands off the lamp: %s (%d wrong grabs)", "shame")
	if not round_seeds.is_empty():   # (the card's details, hold Tab: --ph-seed=N rebuilds round 1's house)
		lines.append("Houses: " + ", ".join(PackedStringArray(round_seeds.map(func(x): return LevelSeed.label(int(x), "House")))))
	return lines


# ================================================================== sync + client side

func _broadcast_state() -> void:
	var hl := 0.0
	if phase == "countdown":
		hl = _headstart + _phase_t
	elif phase == "play" and not _released:
		hl = _headstart - _play_t
	var tt := {}
	for pid in _taunt_t:
		tt[pid] = ceili(float(_taunt_t[pid]))
	_fx_all("_c_state", [{"its": _its, "f": found, "d": _disg, "lk": _locked.keys(), "tt": tt, "hl": snappedf(hl, 0.1),
		"hide": hiding(), "ph": phase, "n": round_n, "hp": plan}])


func _sound(event: String, pos: Vector3, size := 1.0, pitch := 1.0) -> void:
	_fx_all("_c_sound", [event, pos, size, pitch])


func _play_sfx(name: String, pos: Vector3, pitch: float) -> void:
	_fx_all("_c_sfx", [name, pos, pitch])


## A one-line message on one player's screen.
func _tell(pid: int, text: String) -> void:
	if pid == 1 and not Net.dedicated:
		_c_tell(text)
	elif Net.players.has(pid) and pid != 1:
		rpc_id(pid, "_c_tell", text)


@rpc("authority", "call_remote", "reliable")
func _c_tell(text: String) -> void:
	if game != null and game.hud != null:
		game.hud.announce(text, false)


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_state(d: Dictionary) -> void:
	_cl = d
	if d.has("hp") and not (game != null and game.is_server):
		_build_dressing(d["hp"])   # this round's house (late joiners too: it's in every packet)


@rpc("authority", "call_remote", "unreliable")
func _c_sound(event: String, pos: Vector3, size: float, pitch: float) -> void:
	Audio.at(event, pos, size, pitch)


## This game's own sounds (taunts, buzzer, ding, scrape: synthesised .ogg files in this folder), loaded
## from raw bytes so they work in content updates too.
@rpc("authority", "call_remote", "unreliable")
func _c_sfx(name: String, pos: Vector3, pitch: float) -> void:
	if Net.dedicated or not is_inside_tree():
		return
	if not _streams.has(name):
		var bytes := FileAccess.get_file_as_bytes(DIR + name + ".ogg")
		_streams[name] = AudioStreamOggVorbis.load_from_buffer(bytes) if not bytes.is_empty() else null
	var st = _streams[name]
	if st == null:
		Audio.at("poof", pos, 0.8, 1.6)
		return
	if _sfx_players.is_empty():
		for k in 6:
			var ap := AudioStreamPlayer3D.new()
			ap.bus = "SFX" if AudioServer.get_bus_index("SFX") >= 0 else "Master"
			ap.unit_size = 7.0
			ap.max_distance = 45.0
			add_child(ap)
			_sfx_players.append(ap)
	var ap: AudioStreamPlayer3D = _sfx_players[_sfx_i]
	_sfx_i = (_sfx_i + 1) % _sfx_players.size()
	ap.stream = st
	ap.global_position = pos
	ap.pitch_scale = pitch
	ap.play()


@rpc("authority", "call_remote", "unreliable")
func _c_puff(pos: Vector3, kind: String) -> void:
	if Net.dedicated or not is_inside_tree():
		return
	var cols: Array
	var o := {"one_shot": true, "burst": 0.95, "life": 0.9, "sphere": 0.4, "spread": 70.0, "grav": Vector3(0, -2.5, 0), "damp": 2.0}
	match kind:
		"note":
			cols = [[0.0, Color(1.0, 0.95, 0.4, 1.0)], [0.5, Color(1.0, 0.5, 0.8, 0.9)], [1.0, Color(0.5, 0.8, 1.0, 0.0)]]
			o.merge({"amount": 14, "vel": [2.0, 3.5], "scale": [0.12, 0.22], "colors": cols, "grav": Vector3(0, 1.0, 0), "life": 1.2})
		"dust":
			cols = [[0.0, Color(0.75, 0.68, 0.55, 0.7)], [1.0, Color(0.7, 0.65, 0.55, 0.0)]]
			o.merge({"amount": 10, "vel": [0.8, 1.6], "scale": [0.3, 0.6], "colors": cols, "grav": Vector3(0, 0.5, 0)})
		"poof":
			cols = [[0.0, Color(0.85, 0.85, 0.88, 0.5)], [1.0, Color(0.8, 0.8, 0.88, 0.0)]]   # (toned down: over-bloomed on the PC's GPU)
			o.merge({"amount": 14, "vel": [1.5, 3.0], "scale": [0.3, 0.6], "colors": cols, "grav": Vector3(0, 0.5, 0), "sphere": 0.6})
		_:
			cols = [[0.0, Color(1.0, 0.6, 0.15, 0.95)], [1.0, Color(1.0, 0.9, 0.4, 0.0)]]
			o.merge({"amount": 20, "vel": [2.5, 4.5], "scale": [0.15, 0.3], "colors": cols})
	var p := Fx.emitter(o)
	add_child(p)
	p.global_position = pos
	p.emitting = true
	p.finished.connect(p.queue_free)


func _my_id() -> int:
	return Net.my_id() if multiplayer.has_multiplayer_peer() else 1


func _cl_hunter(pid: int) -> bool:
	return (_cl.get("its", []) as Array).has(pid) or (_cl.get("f", []) as Array).has(pid)


func _cl_kind(pid: int) -> int:
	var d: Dictionary = _cl.get("d", {})
	return int(d.get(pid, -1))


## Every answer starts with "=", so player.gd's own "[LMB] grab Lamp" never shows here: a prop never grabs
## ({grab} locks), and before the hunter is picked or between rounds nobody does anything but walk
## (playtest 2026-12-05: "UI keeps telling me to click LMB to grab a prop... I need E to swap").
func prompt_for(p) -> String:
	if _cl.is_empty():
		return "="
	var pid: int = p.peer_id
	var its: Array = _cl.get("its", [])
	if its.is_empty() or _cl.get("ph", "") in ["post", "done"]:
		return "="
	var hl := ceili(float(_cl.get("hl", 0.0)))
	var hiding_now: bool = _cl.get("hide", false)
	if _cl_hunter(pid):
		if its.has(pid) and hiding_now:
			return ""   # (the blackout's own COUNTING number says it: owner, no repeated text lines)
		if p.net_flags & 1:
			return ""   # holding a ball: the usual throw prompt
		var cid: int = p.net_flags >> 8
		var c = game.entities.get(cid) if cid > 0 else null
		var lead := ""
		if c != null and is_instance_valid(c):
			var k := kind_of(c)
			if c.has_meta("is_player"):
				k = _cl_kind(c.peer_id)
				if k < 0:
					return "=%s{grab} tag %s" % [lead, c.pname]
			if k >= 0:
				return "=%s{grab} check %s" % [lead, str(KINDS[k]["label"]).to_upper()]
			return "=%s{grab} ball" % lead
		return "=" + lead
	var k := _cl_kind(pid)
	var tt: int = int((_cl.get("tt", {}) as Dictionary).get(pid, -1))
	var taunt := ("    taunt %d s" % tt) if tt >= 0 and not hiding_now else ""
	var cand = use_target(p.global_position, game.rig.aim() if game.rig != null else p.facing) if _cl.get("ph", "") in ["countdown", "play"] else null
	var change := ""
	if cand != null and kind_of(cand) != k:
		change = "{use} become %s    " % str(KINDS[kind_of(cand)]["label"]).to_upper()
	if k < 0:
		if change != "":
			return "=" + change + ("%d s" % hl if hiding_now else "")
		return "=HIDE" + ("    %d s" % hl if hiding_now else "")
	if (_cl.get("lk", []) as Array).has(pid):
		return "={grab} unlock    %s{slap} taunt%s" % [change, taunt]
	return "={grab} lock    %s{slap} taunt%s" % [change, taunt]


func _process(_dt: float) -> void:
	if game == null or Net.dedicated or _cl.is_empty():
		return
	var me := _my_id()
	var its: Array = _cl.get("its", [])
	var done: bool = _cl.get("ph", "") == "done"
	_update_blind(its.has(me) and bool(_cl.get("hide", false)) and not done)
	_update_tags(_cl_hunter(me) and not done and not its.is_empty())
	_update_looks(done)
	_update_cones(done)
	_update_marker(me)
	var rn: int = int(_cl.get("n", 0))
	if rn != _cam_round and game.rig != null and not its.is_empty():
		_cam_round = rn
		game.rig.yaw = PI if its.has(me) else 0.0
		game.rig.pitch = -10.0 if its.has(me) else cam_pitch
		if its.has(me) and game.hud != null:
			game.hud.announce("YOU'RE THE HUNTER", true)
	var hide_now: bool = bool(_cl.get("hide", false))
	if game.rig != null and its.has(me):
		if hide_now:
			game.rig.yaw = PI
		elif _was_hiding:
			game.rig.yaw = 0.0   # eyes open: turn around to the house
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
		box.mouse_filter = Control.MOUSE_FILTER_IGNORE
		bg.add_child(box)
		box.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
		box.anchor_top = 0.6
		_blind_lbl = Label.new()
		_blind_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		_blind_lbl.add_theme_font_size_override("font_size", 64)
		_blind_lbl.add_theme_color_override("font_color", Color(1.0, 0.85, 0.4))
		box.add_child(_blind_lbl)
	_blind.visible = on
	if on:
		var hl := ceili(float(_cl.get("hl", 0.0)))
		_blind_lbl.text = "COUNTING...  %d" % hl if hl > 0 else "READY OR NOT..."


## Hunters never see an unfound prop's name tag (it would float over the lamp). Render layer 0 = drawn
## by no camera; player.gd only ever changes the tag's visible/modulate, so this sticks.
func _update_tags(i_hunt: bool) -> void:
	var want := {}
	if i_hunt:
		for p in game.players_by_peer.values():
			if is_instance_valid(p) and not _cl_hunter(p.peer_id) and p.peer_id != _my_id():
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


## Disguised players: their body hidden, the object built under their puppet (same fit as the scenery).
func _update_looks(done: bool) -> void:
	var me := _my_id()
	for p in game.players_by_peer.values():
		if not is_instance_valid(p):
			continue
		var pid: int = p.peer_id
		var want := -1 if done or _cl_hunter(pid) else _cl_kind(pid)
		var cur: Array = _looks.get(pid, [-1, null])
		if int(cur[0]) == want and (want < 0 or is_instance_valid(cur[1])):
			continue
		if cur[1] != null and is_instance_valid(cur[1]):
			cur[1].queue_free()
		var vis = p.get("_visual")
		if want < 0:
			_looks.erase(pid)
			if vis is Node3D:
				vis.visible = true
			continue
		if vis is Node3D:
			vis.visible = false
		_looks[pid] = [want, make_look(p, want)]
	for pid in _looks.keys():
		if _player(pid) == null:
			_looks.erase(pid)
	# Your own disguise gets a small arrow over it (on your screen only), so you can find yourself.
	var mine = _player(me)
	var show := mine != null and _looks.has(me)
	if show and _me_arrow == null:
		_me_arrow = MeshInstance3D.new()
		var cm := CylinderMesh.new()
		cm.top_radius = 0.12
		cm.bottom_radius = 0.0
		cm.height = 0.24
		cm.radial_segments = 4
		_me_arrow.mesh = cm
		var mm := StandardMaterial3D.new()
		mm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		mm.albedo_color = Color(1, 1, 1, 0.75)
		mm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		_me_arrow.material_override = mm
		_me_arrow.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		_me_arrow.top_level = true
		add_child(_me_arrow)
	if _me_arrow != null:
		_me_arrow.visible = show
		if show:
			var size: Vector3 = KINDS[int(_looks[me][0])]["size"]
			_me_arrow.global_position = Interp.drawn_pos(mine) + Vector3.UP * (-0.85 + size.y + 0.45 + sin(Time.get_ticks_msec() * 0.005) * 0.05)


## The yellow "you'd grab this" arrow (player.gd, your own screen only). Props: it points at what {use}
## would turn you into instead. Hunters: over a disguised player it sits where it would over the real
## thing (player.gd puts it over the body's centre, which would float higher than over real scenery).
func _update_marker(me: int) -> void:
	var p = _player(me)
	if p == null or not (p.get("_marker") is MeshInstance3D):
		return
	var mk: MeshInstance3D = p._marker
	Interp.off(mk)   # placed every frame here (player.gd places it per tick elsewhere)
	var bob := sin(Time.get_ticks_msec() * 0.006) * 0.06
	if not _cl_hunter(me):
		var c = use_target(p.global_position, game.rig.aim() if game.rig != null else p.facing) if _cl.get("ph", "") in ["countdown", "play"] else null
		mk.visible = c != null and kind_of(c) != _cl_kind(me)
		if mk.visible:
			mk.global_position = Interp.drawn_pos(c) + Vector3.UP * (0.4 + float(c.radius) + bob)
		return
	if not mk.visible:
		return
	var cid: int = p.net_flags >> 8
	var c = game.entities.get(cid) if cid > 0 else null
	if c != null and is_instance_valid(c) and c.has_meta("is_player") and _cl_kind(c.peer_id) >= 0:
		var kd: Dictionary = KINDS[_cl_kind(c.peer_id)]
		var size: Vector3 = kd["size"]
		var r: float = Build.parts_radius(kd["parts"]) if kd.has("parts") else size.length() * 0.5
		mk.global_position = Interp.drawn_pos(c) + Vector3.UP * (-0.85 + size.y * 0.5 + 0.4 + r + bob)


func make_look(p: Node3D, k: int) -> Node3D:
	var kd: Dictionary = KINDS[k]
	var size: Vector3 = kd["size"]
	var holder := Node3D.new()
	holder.name = "Disguise"
	p.add_child(holder)
	holder.position = Vector3(0, -0.85 + size.y * 0.5, 0)
	if kd.has("model"):
		if Models.place(holder, str(kd["model"]), Vector3(0, -size.y * 0.5, 0), size, 0.0, false) == null:
			Build.add_parts(holder, [{"shape": "box", "size": size, "color": Color(0.7, 0.7, 0.7), "nocol": true}], true)
	else:
		var parts: Array = []
		for pt in kd["parts"]:
			var q: Dictionary = (pt as Dictionary).duplicate()
			q["nocol"] = true
			parts.append(q)
		Build.add_parts(holder, parts, true)
	return holder


## Hunters and helpers wear a traffic-cone hat (no floating text needed).
func _update_cones(done: bool) -> void:
	for pid in _cones.keys():
		var p = game.players_by_peer.get(pid)
		if done or p == null or not is_instance_valid(p) or not _cl_hunter(pid):
			_cones[pid].queue_free()
			_cones.erase(pid)
	if done:
		return
	for p in game.players_by_peer.values():
		if not is_instance_valid(p) or not _cl_hunter(p.peer_id):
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
	if is_hunter(pid):
		return _bot_hunter(pid, p, t)
	return _bot_prop(pid, p, t)


func _brain(pid: int) -> Dictionary:
	if not _bs.has(pid):
		_bs[pid] = {"slot": {}, "tgt": 0, "checked": {}, "goal": Vector3.INF, "re": 0.0, "since": 0.0, "stuck": 0.0, "noise_t": -10.0, "tick": 0}
	return _bs[pid]


## Next point to walk to from pos toward goal, through the room doors (the walls have few gaps).
func _route(pos: Vector3, goal: Vector3) -> Vector3:
	var a := room_of(pos)
	var b := room_of(goal)
	if a == b:
		return goal
	if a == "bath":
		return BATH_DOOR + Vector3(0, 0, -0.9) if pos.z < -9.6 and absf(pos.x - BATH_DOOR.x) > 0.5 else BATH_DOOR + Vector3(0, 0, 1.0)
	if b == "bath" and a == "living":
		return BATH_DOOR + Vector3(0, 0, 1.0) if pos.z > -8.6 and absf(pos.x - BATH_DOOR.x) > 0.5 else BATH_DOOR + Vector3(0, 0, -1.0)
	if a != "yard":
		var d: Array = DOORS[a]
		if pos.z < ZF - 0.8 and absf(pos.x - float(d[0])) > float(d[1]) - 0.5:
			return Vector3(d[0], 0, ZF - 1.0)
		return Vector3(d[0], 0, ZF + 1.0)
	var dd: Array = DOORS["living" if b == "bath" else b]
	if pos.z > ZF + 0.3 and absf(pos.x - float(dd[0])) > float(dd[1]) - 0.5:
		return Vector3(dd[0], 0, ZF + 1.0)
	return Vector3(dd[0], 0, ZF - 1.2)


func _steer(br: Dictionary, p, goal: Vector3, sprint: bool) -> Dictionary:
	var pos: Vector3 = p.global_position
	var to := _route(pos, goal)
	var d := Vector2(to.x - pos.x, to.z - pos.z)
	if d.length() < 0.3:
		return {"m": Vector2.ZERO, "a": p.facing, "b": 0}
	var m := d.normalized() * clampf(d.length() / 1.0, 0.3, 1.0)
	var b := 16 if sprint and d.length() > 2.0 else 0
	var hv := Vector2(p.linear_velocity.x, p.linear_velocity.z).length()
	br["stuck"] = float(br["stuck"]) + 0.0167 if hv < 0.35 else 0.0
	if float(br["stuck"]) > 0.8:
		b |= 1
		br["stuck"] = -0.4
		m = m.rotated(randf_range(-1.3, 1.3))
	return {"m": m, "a": Vector3(m.x, 0, m.y), "b": b}


func _decoy_nodes() -> Array:
	var out: Array = []
	for id in _decoys:
		var e = game.entities.get(id)
		if e != null and is_instance_valid(e):
			out.append(e)
	return out


## A free spot next to a cluster of the same thing: {"src": decoy, "kind": k, "pos": Vector3}.
func find_slot(pid: int, want_kind := -1, near := Vector3.INF, away := false) -> Dictionary:
	var ds := _decoy_nodes()
	var cands: Array = []
	for e in ds:
		var k := kind_of(e)
		if want_kind >= 0 and k != want_kind:
			continue
		var n := 0
		for o in ds:
			if o != e and kind_of(o) == k and _flat(o.global_position, e.global_position) < 3.5:
				n += 1
		if n >= 2:
			cands.append(e)
	cands.shuffle()
	if near != Vector3.INF and away:
		cands = cands.filter(func(c): return _flat(c.global_position, near) > 6.0)   # (bots moving on after a taunt)
	elif near != Vector3.INF:
		cands.sort_custom(func(a, b): return _flat(a.global_position, near) < _flat(b.global_position, near))
	var space: PhysicsDirectSpaceState3D = get_world_3d().direct_space_state
	for e in cands:
		var k := kind_of(e)
		var size: Vector3 = KINDS[k]["size"]
		var r := maxf(size.x, size.z) + 0.25
		var a0 := randf() * TAU
		for i in 10:
			var a := a0 + TAU * i / 10.0
			var pos: Vector3 = e.global_position + Vector3(cos(a), 0, sin(a)) * r
			pos.y = 0.0
			if pos.x < X0 + 0.6 or pos.x > X1 - 0.6 or pos.z < ZB + 0.6 or pos.z > ZY - 0.6 or absf(pos.z - ZF) < 0.7:
				continue
			var taken := false
			for q in _slots:
				if q != pid and _flat(_slots[q], pos) < 1.1:
					taken = true
			if taken:
				continue
			var qp := PhysicsShapeQueryParameters3D.new()
			var bs := BoxShape3D.new()
			bs.size = size + Vector3(0.1, -0.1, 0.1)
			qp.shape = bs
			qp.transform = Transform3D(Basis(), pos + Vector3(0, size.y * 0.5 + 0.08, 0))
			qp.collision_mask = 1
			var blocked := false
			for h in space.intersect_shape(qp, 8):
				if not (h["collider"] as Node).has_meta("is_player"):
					blocked = true
			if blocked:
				continue
			_slots[pid] = pos
			return {"src": e, "kind": k, "pos": pos}
	return {}


## Debug / labs: disguise as k next to a cluster of k right now, and lock.
func auto_hide(p, want_kind := -1, near := Vector3.INF) -> bool:
	var s := find_slot(p.peer_id, want_kind, near)
	if s.is_empty():
		return false
	respawn(p, (s["pos"] as Vector3) + Vector3.UP * 0.9)
	_disguise(p, s["kind"], s["src"])
	_set_lock(p, true)
	_brain(p.peer_id)["slot"] = s
	return true


## Bot props (docs/designs/bots.md): walk to a cluster of one kind of thing, become one more of it, step into
## the gap, lock. Then:
## - after your own taunt gives you away, if no hunter is near (moving near one scrapes), sharp props slip off
##   to another cluster at least 6 m away and lock there;
## - a hunter right next to you: sharp props hold still, sloppy ones sometimes lose their nerve and bolt.
func _bot_prop(pid: int, p, _t: float) -> Dictionary:
	var br := _brain(pid)
	var sk := BotBrain.skill(pid) if not Net.lab.begins_with("ph_") or Net.lab == "ph_bots" else 0.7
	br["tick"] = int(br["tick"]) + 1
	var s: Dictionary = br["slot"]
	if s.is_empty() or not is_instance_valid(s.get("src")):
		s = find_slot(pid, -1, br.get("away_from", Vector3.INF), br.has("away_from"))
		br["slot"] = s
		br["since"] = 0.0
		if s.is_empty():
			return {"m": Vector2.ZERO, "b": 0}
	var src = s["src"]
	if not _disg.has(pid):
		var sp: Vector3 = src.global_position
		if _flat(p.global_position, sp) > 1.6 or room_of(p.global_position) != room_of(sp):
			return _steer(br, p, sp, true)
		var to: Vector3 = sp - p.global_position
		return {"m": Vector2.ZERO, "a": to.normalized(), "b": 8 if int(br["tick"]) % 2 == 0 else 0}
	var slot: Vector3 = s["pos"]
	br["since"] = float(br["since"]) + 0.0167
	var near_h := 99.0
	for h in _hunters():
		near_h = minf(near_h, _flat(h.global_position, p.global_position))
	if _locked.has(pid) and _released and (Net.lab == "" or Net.lab == "ph_bots"):
		# Relocate after my taunt (it just told everyone where I am), when it's safe to move.
		var heard_me := _now - float(_last_taunt.get(pid, -99.0)) < 1.0
		if heard_me and near_h > 15.0 and not bool(br.get("moved_on", false)) and randf() < sk * 0.7:
			br["moved_on"] = true
			br["away_from"] = p.global_position
			_slots.erase(pid)
			br["slot"] = {}
			return {"m": Vector2.ZERO, "b": 2}   # unlock
		if not heard_me:
			br["moved_on"] = false
		# Nerves: a hunter at arm's length.
		if near_h < 3.0 and randf() < (1.0 - sk) * 0.02:
			br["away_from"] = p.global_position
			_slots.erase(pid)
			br["slot"] = {}
			br["bolt_until"] = _now + 2.0
			return {"m": Vector2.ZERO, "b": 2}
	if _now < float(br.get("bolt_until", -1.0)) and not _locked.has(pid):
		var away := Vector3.ZERO
		for h in _hunters():
			away += (p.global_position - h.global_position).normalized()
		return {"m": Vector2(away.x, away.z).normalized(), "b": 16}
	if _flat(p.global_position, slot) > 0.35 and not _locked.has(pid) and float(br["since"]) < 12.0:
		if near_h < 14.0 and _released and (Net.lab == "" or Net.lab == "ph_bots") and sk > 0.5:
			return {"m": Vector2.ZERO, "b": 2 if int(br["tick"]) % 2 == 0 else 0}   # a hunter in earshot: lock where I am
		var out := _steer(br, p, slot, false)
		if _flat(p.global_position, slot) < 1.0:
			out["m"] = (out["m"] as Vector2) * 0.5
		return out
	if not _locked.has(pid):
		return {"m": Vector2.ZERO, "b": 2 if int(br["tick"]) % 2 == 0 else 0}
	return {"m": Vector2.ZERO, "b": 0}


## Bot hunters (docs/designs/bots.md) search like a person: no peeking at who is a player.
## - They HEAR: every taunt, scrape and ball squeak lands in their memory at a spot off by up to a couple of
##   metres (skill and distance); several sounds from one place make it a hot spot.
## - They SEE: something moving that should stand still (a disguised prop walking in plain view, line of
##   sight) is suspect number one; a person in the open is chased.
## - They REMEMBER the classic house (seed 0): a thing where the classic house has none of its kind is odd.
##   Generated houses they don't know, so there they go by sound and sight.
## - Tools: a tennis ball from the pile probes a lukewarm suspect from range (a squeak = got one; scenery
##   stuns the thrower briefly); {grab} only on a hot suspect (a wrong grab stuns, longer each time).
## - No lead: sweep the rooms in turn (the nearest unvisited one), listening.
const SWEEP := [Vector3(-12, 0, -6), Vector3(-15, 0, -11), Vector3(-3, 0, -9), Vector3(-2, 0, -3), Vector3(8, 0, -8),
	Vector3(13, 0, -4), Vector3(-12, 0, 2), Vector3(-1, 0, 2), Vector3(-9, 0, 9), Vector3(3, 0, 8), Vector3(14, 0, 9)]
const HOT := -3.5          # suspicion score at or below this: walk up and grab
const WARM := -0.8         # ...this: worth a ball


func _bot_hunter(pid: int, p, t: float) -> Dictionary:
	var out := _bot_hunt(pid, p, t)
	var held = p.grab_target
	if held != null and is_instance_valid(held) and _balls.has(held.eid) and not out.has("_drop"):
		out["b"] = int(out.get("b", 0)) | 2   # keep the ball in hand
	out.erase("_drop")
	return out


func _bot_hunt(pid: int, p, _t: float) -> Dictionary:
	var br := _brain(pid)
	var sk := BotBrain.skill(pid) if not Net.lab.begins_with("ph_") or Net.lab == "ph_bots" else 0.7
	if hiding() or p.knocked > 0.0 or Net.lab in ["ph_step", "ph_disguise"]:   # (those labs walk the host about in the open)
		br["tgt"] = 0
		return {"m": Vector2.ZERO, "b": 0}
	var pos: Vector3 = p.global_position
	_bot_listen(br, p, sk)
	_bot_look(br, p)
	var held = p.grab_target
	var holding_ball: bool = held != null and is_instance_valid(held) and _balls.has(held.eid)
	# A ball in the air: see what it hit (a squeak near the target = got one; nothing = scenery or a miss).
	if br.has("probe"):
		var pr: Dictionary = br["probe"]
		if _now - float(pr["t"]) > 1.4:
			var e = game.entities.get(int(pr["eid"]))
			if e != null and is_instance_valid(e):
				var hit := false
				for n in br["heard"]:
					if float(n["t"]) >= float(pr["t"]) and _flat(n["pos"], e.global_position) < 1.8:
						hit = true
				if hit:
					(br["hot"] as Dictionary)[e.eid] = _now
				else:
					(br["checked"] as Dictionary)[e.eid] = true
			br.erase("probe")
	br["re"] = float(br["re"]) - 0.0167
	var tgt = game.entities.get(int(br["tgt"])) if int(br["tgt"]) != 0 else null
	if tgt != null and (not is_instance_valid(tgt) or tgt.has_meta("is_player") and (is_hunter(tgt.peer_id) or found.has(tgt.peer_id))):
		tgt = null
		br["tgt"] = 0
	if float(br["re"]) <= 0.0:
		br["re"] = lerpf(0.7, 0.25, sk)
		var pick := _bot_suspect(br, pos, sk)
		if not pick.is_empty() and (tgt == null or float(pick["score"]) < float(br.get("tgt_score", 0.0)) - 1.0):
			tgt = pick["e"]
			br["tgt"] = tgt.eid
			br["tgt_score"] = pick["score"]
			br["since"] = 0.0
	# No ball yet and the pile is close (the hunters count next to it): take one first.
	if not holding_ball and held == null and tgt == null and not bool(br.get("no_ball", false)):
		var ball = _bot_ball_near(pos, 7.0)
		if ball != null:
			var to: Vector3 = ball.global_position - pos
			to.y = 0.0
			if to.length() < 1.0:
				return {"m": Vector2(to.x, to.z).normalized() * 0.3, "a": (to.normalized() + Vector3(0, -0.5, 0)).normalized(), "b": 2}
			return _steer(br, p, ball.global_position, true)
		br["no_ball"] = true
	if tgt != null:
		br["since"] = float(br["since"]) + 0.0167
		var tp: Vector3 = tgt.global_position
		var score := float(br.get("tgt_score", 0.0))
		if (br["hot"] as Dictionary).has(tgt.eid):
			score = HOT - 5.0
		var undisguised: bool = tgt.has_meta("is_player") and not _disg.has(tgt.peer_id)
		if float(br["since"]) > 10.0:
			(br["checked"] as Dictionary)[tgt.eid] = true
			br["tgt"] = 0
			return {"m": Vector2.ZERO, "b": 0}
		# Lukewarm and holding a ball: throw it from a few metres.
		if holding_ball and score > HOT and not undisguised:
			var d := _flat(pos, tp)
			if d < 7.0 and room_of(pos) == room_of(tp) and not br.has("probe"):
				p.throw_at(tp + Vector3(0, 0.3, 0) + BotBrain.aim_error(pid, 0.8))
				br["probe"] = {"eid": tgt.eid, "t": _now}
				br["tgt"] = 0
				br["no_ball"] = false
				lab_m["bot_balls"] = int(lab_m.get("bot_balls", 0)) + 1
				return {"m": Vector2.ZERO, "b": 0, "_drop": true}
			return _steer(br, p, tp, true)
		if score > HOT and not undisguised:
			br["tgt"] = 0   # not sure enough to put a hand on it: keep listening
			return _bot_sweep(br, p, pos)
		if holding_ball:
			return {"m": Vector2.ZERO, "b": 0, "_drop": true}   # drop the ball: hands free to grab
		if p.grab_target == tgt:
			(br["checked"] as Dictionary)[tgt.eid] = true
			br["tgt"] = 0
			return {"m": Vector2.ZERO, "b": 0}
		if _flat(pos, tp) < 1.2 and room_of(pos) == room_of(tp):
			var to2: Vector3 = tp - pos
			return {"m": Vector2(to2.x, to2.z).normalized() * 0.25, "a": Vector3(to2.x, 0, to2.z).normalized(), "b": 2}
		return _steer(br, p, tp, true)
	# Nothing hot: go where the last sound came from, else sweep.
	for n in br["heard"]:
		if float(n["t"]) > float(br["noise_t"]) and _flat(n["pos"], pos) < 30.0:
			br["noise_t"] = n["t"]
			br["goal"] = n["pos"]
	var goal: Vector3 = br["goal"]
	if goal != Vector3.INF and _flat(goal, pos) > 2.0:
		return _steer(br, p, goal, true)
	br["goal"] = Vector3.INF
	return _bot_sweep(br, p, pos)


## Sounds the hunter hears, where it thinks they came from (off by up to ~2.5 m, less for sharp bots).
func _bot_listen(br: Dictionary, p, sk: float) -> void:
	if not br.has("heard"):
		br["heard"] = []
		br["hot"] = {}
		br["moving"] = {}
		br["seen_t"] = -1.0
	var heard: Array = br["heard"]
	for n in _noises:
		if float(n["t"]) <= float(br["seen_t"]):
			continue
		var d := _flat(n["pos"], p.global_position)
		if d > 22.0 or randf() < (1.0 - sk) * 0.4:
			continue   # too far, or not listening (a person misses some)
		var err := (0.9 + (1.0 - sk) * 2.0) * clampf(d / 10.0, 0.4, 1.5)
		if room_of(n["pos"]) != room_of(p.global_position):
			err *= 1.6   # through a wall
		heard.append({"pos": (n["pos"] as Vector3) + Vector3(randf_range(-err, err), 0, randf_range(-err, err)), "t": n["t"]})
	if not _noises.is_empty():
		br["seen_t"] = maxf(float(br["seen_t"]), float(_noises[-1]["t"]))
	br["heard"] = heard.filter(func(n): return _now - float(n["t"]) < 12.0)


## Things the hunter sees moving that shouldn't (a disguised prop walking, in plain view), and people out in the open.
func _bot_look(br: Dictionary, p) -> void:
	if int(br.get("tick", 0)) % 6 != 0:
		br["tick"] = int(br.get("tick", 0)) + 1
		return
	br["tick"] = int(br.get("tick", 0)) + 1
	var eye: Vector3 = p.global_position + Vector3.UP * 0.6
	var space := get_world_3d().direct_space_state
	for q in _props():
		var d := _flat(q.global_position, p.global_position)
		var mv := Vector2(q.linear_velocity.x, q.linear_velocity.z).length()
		var open := not _disg.has(q.peer_id)
		if d > 13.0 or (mv < 0.5 and not open):
			continue
		var rq := PhysicsRayQueryParameters3D.create(eye, q.global_position + Vector3.UP * 0.2)
		rq.exclude = [p.get_rid(), q.get_rid()]
		rq.collision_mask = 1
		if space.intersect_ray(rq).is_empty():
			if not open and not (br["moving"] as Dictionary).has(q.eid):
				lab_m["seen_moving"] = int(lab_m.get("seen_moving", 0)) + 1
			(br["moving"] as Dictionary)[q.eid] = _now
			if open:
				(br["hot"] as Dictionary)[q.eid] = _now


## The most suspicious thing near the hunter: {"e", "score"} (lower = likelier), or {}.
func _bot_suspect(br: Dictionary, pos: Vector3, sk: float) -> Dictionary:
	var checked: Dictionary = br["checked"]
	var hot: Dictionary = br["hot"]
	var moving: Dictionary = br["moving"]
	var classic := not round_seeds.is_empty() and int(round_seeds[-1]) == 0
	var cands: Array = _decoy_nodes()
	for q in _props():
		cands.append(q)   # (to the bot a disguised prop is just another thing in the room)
	var best = null
	var bs := 1e9
	for e in cands:
		if checked.has(e.eid):
			continue
		var ep: Vector3 = e.global_position
		var d := _flat(ep, pos)
		var is_p: bool = e.has_meta("is_player")
		var sc := 0.0
		if hot.has(e.eid) and _now - float(hot[e.eid]) < 20.0:
			sc -= 10.0
		if moving.has(e.eid) and _now - float(moving[e.eid]) < 15.0:
			sc -= 7.0
		if d > 12.0 and sc > -5.0:
			continue
		for n in br["heard"]:
			var nd := _flat(n["pos"], ep)
			if nd < 2.5:
				sc -= (2.5 - nd) * 1.1 * clampf(1.2 - (_now - float(n["t"])) / 12.0, 0.2, 1.0)
		if classic and _off_spot(e):
			sc -= 2.5   # "there weren't five chairs here before" (fooled by knocked-over furniture too)
		if sc > -0.5:
			continue   # nothing points at it: not worth a look
		sc += d * 0.12 + randf() * (1.0 - sk) * 2.0
		if sc < bs:
			bs = sc
			best = e
	if best == null or bs > WARM:
		return {}
	return {"e": best, "score": bs}


func _bot_ball_near(pos: Vector3, r: float):
	var best = null
	var bd := r
	for id in _balls:
		var b = game.entities.get(id)
		if b == null or not is_instance_valid(b) or int(b.get_meta("grabbers", 0)) > 0 or b.linear_velocity.length() > 1.0:
			continue
		var d := _flat(b.global_position, pos)
		if d < bd:
			bd = d
			best = b
	return best


func _bot_sweep(br: Dictionary, p, pos: Vector3) -> Dictionary:
	var visited: Dictionary = br.get("visited", {})
	br["visited"] = visited
	var i := int(br.get("sweep_i", -1))
	if i < 0 or _flat(SWEEP[i], pos) < 1.5:
		if i >= 0:
			visited[i] = _now
		var bi := -1
		var bd := 1e9
		for k in SWEEP.size():
			if _now - float(visited.get(k, -99.0)) < 25.0:
				continue
			var d := _flat(SWEEP[k], pos) + randf() * 4.0
			if d < bd:
				bd = d
				bi = k
		if bi < 0:
			visited.clear()
			bi = randi() % SWEEP.size()
		br["sweep_i"] = bi
		i = bi
	return _steer(br, p, SWEEP[i], false)


## Is this thing somewhere real scenery of its kind doesn't start? (Bot hunters remember the classic house.)
func _off_spot(e) -> bool:
	var k := kind_of(e) if not e.has_meta("is_player") else int(_disg.get(e.peer_id, -1))
	if k < 0:
		return true
	for row in layout:
		if int(row[0]) == k and _flat(e.global_position, Vector3(row[1], 0, row[2])) < 0.6:
			return false
	return true


# ================================================================== labs

func _lab_drive(_dt: float) -> void:
	if not Net.lab.begins_with("ph_"):
		return
	var host = _player(1)
	var ht := _play_t - _headstart
	match Net.lab:
		"ph_rules":
			_lab_rules(host, ht)
		"ph_step":
			_lab_step(host)
		"ph_disguise":
			var inp := {"m": Vector2.ZERO, "b": 0}
			if phase == "play" and host != null:
				var t := _play_t
				var chair := Vector3(-1.4, 0, -5.55)
				if t < 0.6:
					respawn(host, Vector3(-1.4, 0.95, -3.6))
				elif t < 1.4:
					inp = {"m": Vector2.ZERO, "a": (chair - host.global_position).normalized(), "b": 8 if t > 1.0 else 0}
				elif t > 3.0 and t < 3.1:
					respawn(host, Vector3(1.6, 0.95, -2.4))
				elif t > 3.3 and t < 4.2:
					var plant := Vector3(2.4, 0, -1.8)
					inp = {"m": Vector2.ZERO, "a": (plant - host.global_position).normalized(), "b": 8 if t > 3.8 else 0}
				elif t > 5.0 and t < 5.6:
					inp = {"m": Vector2(-1, 0) if t < 5.5 else Vector2.ZERO, "b": 0}
				elif t > 5.6 and t < 6.0:
					inp = {"m": Vector2.ZERO, "b": 2 if t < 5.8 else 0}
				elif t > 6.2:
					inp = {"m": Vector2(0, 1), "b": 0}   # locked: this should do nothing
			game.inputs[1] = inp
		"ph_wrong", "ph_tag":
			game.inputs[900] = {"m": Vector2.ZERO, "b": 0}
			var bot = _player(900)
			if phase == "play" and bot != null and not _disg.has(900) and not found.has(900):
				respawn(bot, (Vector3(-8.0, 0.95, 4.0) if Net.lab == "ph_wrong" else Vector3(-2.0, 0.95, -4.75)))
				_disguise(bot, CHAIR, null)
				_set_lock(bot, true)
			var inp := {"m": Vector2.ZERO, "b": 0}
			if _released and host != null:
				if ht < 0.1:
					respawn(host, Vector3(-2.0, 0.95, -3.6))
				else:
					var target: Vector3 = Vector3(-2.6, 0, -5.55) if Net.lab == "ph_wrong" else bot.global_position
					var to: Vector3 = target - host.global_position
					to.y = 0.0
					var m := Vector2(to.x, to.z).normalized() * 0.4 if to.length() > 1.0 else Vector2.ZERO
					inp = {"m": m, "a": to.normalized(), "b": 2 if ht > 0.6 and ht < 0.9 else 0}
			game.inputs[1] = inp
		"ph_taunt":
			game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
			game.inputs[900] = {"m": Vector2.ZERO, "b": 0}
			game.inputs[901] = {"m": Vector2.ZERO, "b": 0}
			if phase == "play" and host != null and not _disg.has(1) and not found.has(1):
				auto_hide(host, CHAIR)
				var b = _player(900)
				if b != null:
					auto_hide(b, GNOME)
			if _released and ht > 42.0 and not found.has(900) and _player(900) != null:
				_tag(900, 901)
				lab_m["tagged_at"] = snappedf(_play_t, 0.01)
		"ph_hide":
			game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
			if phase == "play" and host != null and not _disg.has(1):
				auto_hide(host, CHAIR, PATIO_TABLE)
				lab_m["host_kind"] = KINDS[_disg.get(1, 0)]["id"]
			var bot = _player(900)
			if bot != null and _released and host != null and not lab_m.has("_moved_in"):
				lab_m["_moved_in"] = true
				respawn(bot, Vector3(host.global_position.x, 0.95, host.global_position.z + 3.2))
			if bot != null and _released and host != null:
				var c := Vector3(host.global_position.x, 0, host.global_position.z)
				var rel: Vector3 = bot.global_position - c
				var ang := atan2(rel.z, rel.x) + 0.6
				var goal := c + Vector3(cos(ang), 0, sin(ang)) * 3.0
				var to: Vector3 = goal - bot.global_position
				var m := Vector2(to.x, to.z).limit_length(1.0)
				game.inputs[900] = {"m": m, "a": Vector3(m.x, 0, m.y), "b": 0}
			elif bot != null:
				game.inputs[900] = {"m": Vector2.ZERO, "b": 0}


## ph_step (playtest 2026-12-05: "as a gnome I get stuck moving from the grass onto the tiles"): the host
## becomes each small thing in turn on the grass south of the patio and walks north for STEP_T s; each must
## get up onto the patio (z < 3.5; the patio's edge is at z 4.5, it starts at z 6.2).
const STEP_KINDS := [GNOME, BUCKET, MICROWAVE, BOX, CONE]
const STEP_T := 3.5
func _lab_step(host) -> void:
	if phase != "play" or host == null or lab_m.has("result"):
		return
	var t := _play_t - 0.5
	if t < 0.0:
		return
	var k := int(t / STEP_T)
	if k >= STEP_KINDS.size():
		var ok := true
		for kk in STEP_KINDS:
			ok = ok and float(lab_m.get(str(KINDS[kk]["id"]) + "_z", 99.0)) < 3.5
		lab_m["result"] = "ok" if ok else "FAIL"
		if not ok:
			lab_m["FAIL"] = "a small disguise didn't get from the grass onto the patio"
		lab_report()
		return
	var tk := fmod(t, STEP_T)
	if int(lab_m.get("_k", -1)) != k:
		lab_m["_k"] = k
		_undisguise(host)
		respawn(host, Vector3(-12.0, 1.0, 6.2))
		_disguise(host, STEP_KINDS[k])
	var go := tk > 0.4 and tk < STEP_T - 0.15
	game.inputs[1] = {"m": Vector2(0, -1) if go else Vector2.ZERO, "a": Vector3(0, 0, -1), "b": 0}
	if tk >= STEP_T - 0.15:
		lab_m[str(KINDS[STEP_KINDS[k]]["id"]) + "_z"] = snappedf(host.global_position.z, 0.01)


func _lab_measure(_dt: float) -> void:
	if not Net.lab.begins_with("ph_"):
		return
	var host = _player(1)
	var ht := _play_t - _headstart
	match Net.lab:
		"ph_disguise":
			if host == null:
				return
			if _play_t > 2.6 and not lab_m.has("first"):
				lab_m["first"] = KINDS[_disg.get(1, 0)]["id"] if _disg.has(1) else "none"
				var cs := _shape_of(host)
				lab_m["collider"] = str(_shape_size(cs)) if cs != null and cs.shape is ConvexPolygonShape3D else "capsule"
				lab_m["body_hidden"] = host.get("_visual") != null and not host._visual.visible
				lab_m["look_built"] = host.has_node("Disguise")
				lab_m["synced_kind"] = _cl_kind(1)
			if _play_t > 4.8 and not lab_m.has("second"):
				lab_m["second"] = KINDS[_disg.get(1, 0)]["id"] if _disg.has(1) else "none"
				lab_m["synced_kind2"] = _cl_kind(1)
				var cs := _shape_of(host)
				lab_m["collider2"] = str(_shape_size(cs)) if cs != null and cs.shape is ConvexPolygonShape3D else "capsule"
				lab_m["_p0"] = host.global_position
			if _play_t > 5.45 and not lab_m.has("plant_walk_mps"):
				lab_m["plant_walk_mps"] = Vector2(host.linear_velocity.x, host.linear_velocity.z).length()
			if _play_t > 6.2 and not lab_m.has("locked"):
				lab_m["locked"] = _locked.has(1) and host.axis_lock_angular_y
				lab_m["_p1"] = host.global_position
			if _play_t > 7.5:
				lab_m["moved_while_locked_m"] = _flat(host.global_position, lab_m["_p1"])
				var ok: bool = lab_m["first"] == "chair" and lab_m["second"] == "plant" and lab_m["body_hidden"] and lab_m["look_built"] \
					and int(lab_m["synced_kind"]) == CHAIR and int(lab_m["synced_kind2"]) == PLANT and lab_m["locked"] \
					and float(lab_m["moved_while_locked_m"]) < 0.15 and float(lab_m["plant_walk_mps"]) > 3.5 and float(lab_m["plant_walk_mps"]) < 5.2
				if not ok:
					lab_m["FAIL"] = "disguise / sync / lock didn't work"
				lab_report()
		"ph_wrong":
			if _released and ht > 2.2 and host != null:
				lab_m["host_found_anything"] = found.size()
				lab_m["holding"] = host.grab_target != null
				if int(lab_m.get("wrong", 0)) != 1 or not lab_m.has("_stunned") or found.size() != 0:
					lab_m["FAIL"] = "grabbing a real chair should stun the hunter once and tag nobody"
				lab_report()
			elif _released and host != null and host.knocked > 0.5:
				lab_m["_stunned"] = true
				lab_m["stunned_s"] = maxf(float(lab_m.get("stunned_s", 0.0)), snappedf(host.knocked, 0.01))
		"ph_tag":
			if _released and ht > 6.0:
				lab_m["FAIL"] = "the hunter never tagged the disguised prop"
				lab_report()
		"ph_hide":
			var bot = _player(900)
			if host == null or bot == null or not _released:
				return
			if ht > 2.0:
				lab_m["closest_m"] = minf(float(lab_m.get("closest_m", 99.0)), _flat(bot.global_position, host.global_position))
			lab_m["host_moved_m"] = maxf(float(lab_m.get("host_moved_m", 0.0)), _flat(host.global_position, lab_m.get("_p0", host.global_position)))
			if not lab_m.has("_p0"):
				lab_m["_p0"] = host.global_position


func _lab_round_end(winners: Array, it_won: bool) -> void:
	var tl: Array = lab_m.get("_taunts", [])
	match Net.lab:
		"ph_tag":
			lab_m["winner"] = "hunter" if it_won else "props"
			lab_m["found"] = found.size()
			lab_m["tag_s_after_release"] = snappedf(_play_t - _headstart, 0.01)
			if not it_won or found.size() != 1 or int(lab_m.get("wrong", 0)) != 0 or _disg.has(900):
				lab_m["FAIL"] = "a grab on the disguised prop didn't tag it / win the round"
			lab_report()
		"ph_hide":
			lab_m["winner"] = "props" if not it_won else "hunter"
			lab_m["host_won"] = winners.has(1)
			lab_m["scrapes"] = int(lab_m.get("scrapes", 0))
			lab_m["host_taunts"] = tl.filter(func(x): return x[0] == 1).size()
			if not winners.has(1) or int(lab_m["scrapes"]) != 0 or int(lab_m["host_taunts"]) < 1 \
					or float(lab_m.get("closest_m", 99.0)) > 4.0 or float(lab_m.get("host_moved_m", 0.0)) > 0.3:
				lab_m["FAIL"] = "a still, locked prop should survive a close hunter (and stay silent apart from taunts)"
			lab_report()
		"ph_taunt":
			var tag_t := float(lab_m.get("tagged_at", 999.0))
			var mine: Array = tl.filter(func(x): return x[0] == 1).map(func(x): return float(x[1]))
			var bot: Array = tl.filter(func(x): return x[0] == 900).map(func(x): return float(x[1]))
			lab_m["host_taunts_at"] = mine
			lab_m["bot_taunts_at"] = bot
			var before: Array = mine.filter(func(x): return x < tag_t)
			var after: Array = mine.filter(func(x): return x > tag_t)
			var gaps_before: Array = []
			for i in range(1, before.size()):
				gaps_before.append(snappedf(before[i] - before[i - 1], 0.01))
			var gaps_after: Array = []
			for i in range(1, after.size()):
				gaps_after.append(snappedf(after[i] - after[i - 1], 0.01))
			lab_m["gaps_before"] = gaps_before
			lab_m["gaps_after"] = gaps_after
			var ok := before.size() >= 1 and bot.size() >= 1 and after.size() >= 2 and winners.has(1)
			for g in gaps_before:
				ok = ok and absf(g - TAUNT_T) < 0.3
			for g in gaps_after:
				ok = ok and absf(g - TAUNT_FAST) < 0.3
			if not ok:
				lab_m["FAIL"] = "taunts should fire every %d s, every %d s for the last prop" % [TAUNT_T, TAUNT_FAST]
			lab_report()
		"ph_bots":
			# Bots only (docs/designs/bots.md): 8 players, generated houses, every round played out. The hunters must
			# really search (tags, balls, few wrong grabs) and every round must be decided by play.
			lab_m["players"] = everyone().size()
			lab_m["r%d" % round_n] = "%s %d/%d found, %d wrong, %d balls, %d s" % ["HUNTERS" if it_won else "props", found.size(),
				found.size() + _props().size(), int(lab_m.get("wrong", 0)), int(lab_m.get("bot_balls", 0)), int(_play_t)]
			lab_m["found_total"] = int(lab_m.get("found_total", 0)) + found.size()
			lab_m["wrong_total"] = int(lab_m.get("wrong_total", 0)) + int(lab_m.get("wrong", 0))
			lab_m["balls_total"] = int(lab_m.get("balls_total", 0)) + int(lab_m.get("bot_balls", 0))
			lab_m["hunter_rounds"] = int(lab_m.get("hunter_rounds", 0)) + (1 if it_won else 0)
			lab_m["wrong"] = 0
			lab_m["bot_balls"] = 0
			lab_m["_taunts"] = []
			if round_n >= ROUNDS:
				var w := match_winners()
				lab_m["match_winners"] = w.size()
				lab_m["houses"] = round_seeds
				if w.is_empty() or int(lab_m["found_total"]) < 3 or int(lab_m["wrong_total"]) > 15 * ROUNDS or int(lab_m["balls_total"]) < 1:
					lab_m["FAIL"] = "bot hunters should find props (3+ a match) with few wrong grabs and use balls"
				lab_report()
		"ph_match":
			lab_m["players"] = everyone().size()
			lab_m["hunters"] = _its.size()
			lab_m["r%d" % round_n] = ("hunters" if it_won else "props") + " (%d found, %d left, %d wrong grabs, %d taunts)" % [found.size(), _props().size(), int(lab_m.get("wrong", 0)), tl.size()]
			lab_m["wrong"] = 0
			lab_m["_taunts"] = []
			lab_m["hunter_rounds"] = int(lab_m.get("hunter_rounds", 0)) + (1 if it_won else 0)
			lab_m["prop_rounds"] = int(lab_m.get("prop_rounds", 0)) + (0 if it_won else 1)
			lab_m["layout_" + str(round_n)] = int(round_seeds[-1]) if not round_seeds.is_empty() else -1
			lab_m["pieces_r%d" % round_n] = layout.size()
			if round_n >= ROUNDS:
				var w := match_winners()
				lab_m["match_winners"] = w.size()
				lab_m["disguises"] = int(lab_m.get("disguises", 0))
				if w.is_empty() or _its.size() != 2 or int(lab_m["disguises"]) < 6:
					lab_m["FAIL"] = "no match winner (or not two hunters with 8 players, or bots never disguised)"
				lab_report()


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## Back to the start (round_spawn). Not while disguised (popping out on the patio would give you away)
## or as the hunter during the head start.
func unstuck_allowed(p) -> String:
	if _disg.has(p.peer_id) or _locked.has(p.peer_id):
		return "You're disguised: drop the disguise first."
	if is_it(p.peer_id) and not _released:
		return "Wait for the head start to end."
	return ""


## ph_rules (review 3.25): (a) a disguised prop weighs what it copies, and 60 kg again after; (b) a move
## input that isn't fresh isn't scaled twice; (c) a still prop talking near the hunter scrapes; (d) a
## hunter's ball that hits real scenery stuns the hunter; (e) a found prop who tags another scores as a
## helper (credit_helper); (f) the card's taunt period is TAUNT_T.
func _lab_rules(host, ht: float) -> void:
	game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
	game.inputs[900] = {"m": Vector2.ZERO, "b": 0}
	game.inputs[901] = {"m": Vector2.ZERO, "b": 0}
	var b0 = _player(900)
	var b1 = _player(901)
	if host == null or b0 == null or b1 == null or not _released or lab_m.has("result"):
		return
	if not lab_m.has("_a"):
		lab_m["_a"] = true
		respawn(host, Vector3(-2.0, 0.95, 3.0))
		respawn(b0, Vector3(-4.0, 0.95, 5.0))
		respawn(b1, Vector3(-1.0, 0.95, 5.0))
		var m0: float = b0.mass
		_disguise(b0, CHAIR, null)
		lab_m["chair_mass"] = b0.mass
		_disguise(b0, FRIDGE, null)
		lab_m["fridge_mass"] = b0.mass
		# (b) a fresh move, then the same input again (no new packet): scaled once.
		game.inputs[900] = {"m": Vector2(1, 0), "b": 0}
		_filter_inputs(0.0)
		_filter_inputs(0.0)
		lab_m["stale_move_x"] = snappedf(float(game.inputs[900]["m"].x), 0.001)
		game.inputs[900] = {"m": Vector2.ZERO, "b": 0}
		_undisguise(b0)
		lab_m["back_mass"] = b0.mass
		lab_m["_m0"] = m0
		# (c) a still, talking prop 2-3 m from the hunter.
		_disguise(b1, CHAIR, null)
		_set_lock(b1, true)
		_scrape_cd.erase(901)
		lab_m["_s0"] = int(lab_m.get("scrapes", 0))
		_lab_talk[901] = true
		lab_m["_t0"] = ht
		return
	var t: float = ht - float(lab_m._t0)
	if t > 0.5 and not lab_m.has("talk_scraped"):
		_lab_talk.erase(901)
		lab_m["talk_scraped"] = int(lab_m.get("scrapes", 0)) > int(lab_m._s0)
		# (d) a hunter's ball flying through a real chair.
		var e = null
		for id in _decoys:
			var d = game.entities.get(id)
			if d != null and is_instance_valid(d) and kind_of(d) == CHAIR:
				e = d
				break
		var ball = game.entities.get(_balls[0])
		if e != null and ball != null:
			var size: Vector3 = KINDS[CHAIR]["size"]
			ball.global_position = e.global_position + Vector3(0, size.y * 0.5 + 0.08, 0)
			ball.linear_velocity = Vector3(8, 0, 0)
			ball.set_meta("last_toucher", 1)
			ball.set_meta("hit_cd", 0.0)
		return
	if t > 0.8 and not lab_m.has("ball_stunned"):
		lab_m["ball_stunned"] = host.knocked > 0.0 or int(lab_m.get("ball_misses", 0)) > 0
		# (e) the found prop 900 grabs prop 901.
		_set_lock(b1, false)
		_tag(900, 1)
		b0._grab(b1)
		_tick_checks()
		lab_m["helper_tags"] = int(_helper_tags.get(900, 0))
		var how: Array = META.card.how
		lab_m["card_taunt"] = str(how[1]).contains("every %d s" % int(TAUNT_T))
		var bad: Array = []
		if absf(float(lab_m.chair_mass) - float(KINDS[CHAIR]["mass"])) > 0.01 or absf(float(lab_m.fridge_mass) - float(KINDS[FRIDGE]["mass"])) > 0.01 or absf(float(lab_m.back_mass) - float(lab_m._m0)) > 0.01:
			bad.append("disguise mass")
		if absf(float(lab_m.stale_move_x) - float(KINDS[FRIDGE]["speed"])) > 0.01:
			bad.append("move scaled twice")
		if not lab_m.talk_scraped:
			bad.append("talking prop")
		if not lab_m.ball_stunned:
			bad.append("ball on scenery")
		if int(lab_m.helper_tags) != 1:
			bad.append("helper credit")
		if not lab_m.card_taunt:
			bad.append("card")
		for k in ["_a", "_t0", "_s0", "_m0"]:
			lab_m.erase(k)
		lab_m.erase("_taunts")
		lab_m["result"] = "ok" if bad.is_empty() else "FAIL: " + ", ".join(PackedStringArray(bad))
		lab_report()


## ph_procgen: the generator + validator on N seeds (PH_SWEEP_N, default 200), nothing spawned. Checks every
## generated layout again with validate(), determinism (a seed twice, and on a second generator), the
## fallback rate, the variety, and that seed 0 is LAYOUT and itself valid.
func _lab_procgen() -> void:
	var env := OS.get_environment("PH_SWEEP_N")
	var n := int(env) if env.is_valid_int() else 200
	var g = procgen()
	var g2 = Procgen.new(LAYOUT, KINDS, walk_points())
	var t0 := Time.get_ticks_msec()
	var first := 0
	var atts := 0
	var fb := 0
	var bad: Array = []
	var nondet: Array = []
	var hashes := {}
	var why := {}
	var slow := 0
	var tot_min := 999
	var tot_max := 0
	var tot_sum := 0
	var swaps := 0
	var slides := 0
	var kinds_moved := 0
	var off_classic := 0.0
	var plans := {}
	var groups_moved := 0
	var doors_moved := 0
	var moves := 0
	var drops := 0
	var spots_sum := 0
	for i in n:
		var s := 1000 + i * 7919
		var t1 := Time.get_ticks_msec()
		var L: Dictionary = g.generate(s)
		slow = maxi(slow, Time.get_ticks_msec() - t1)
		var rows: Array = L["rows"]
		var h := Seeded.layout_hash(rows)
		if i < 20 and (h != Seeded.layout_hash(g.generate(s)["rows"]) or h != Seeded.layout_hash(g2.generate(s)["rows"])):
			nondet.append(s)
		hashes[h] = true
		plans[str(L["plan"])] = true
		for gi in Procgen.GROUPS.size():
			groups_moved += 1 if int(L["plan"][gi]) != 0 else 0
		for k in Procgen.INNER_X.size():
			doors_moved += 1 if int(L["plan"][Procgen.P_DOOR + k]) != 1 else 0
		moves += int(L.get("moves", 0))
		drops += int(L.get("drops", 0))
		spots_sum += Procgen.count_spots(rows)
		atts += int(L["attempt"]) + 1
		if int(L["attempt"]) == 0:
			first += 1
		for w in L["fails"]:
			why[w] = int(why.get(w, 0)) + int(L["fails"][w])
		if bool(L["fallback"]):
			fb += 1
			continue
		var v: String = g.validate(rows, L["plan"])
		if v != "":
			bad.append("%d %s" % [s, v])
		tot_min = mini(tot_min, rows.size())
		tot_max = maxi(tot_max, rows.size())
		tot_sum += rows.size()
		swaps += int(L["swaps"])
		slides += int(L["slides"])
		# how far the house moved: the mean distance from each piece to the nearest LAYOUT piece of its kind
		var dsum := 0.0
		for r in rows:
			var best := 99.0
			for c in LAYOUT:
				if int(c[0]) == int(r[0]):
					best = minf(best, Vector2(float(c[1]) - float(r[1]), float(c[2]) - float(r[2])).length())
			dsum += best
			if best > 50.0:
				kinds_moved += 1
		off_classic += dsum / rows.size()
	var ok_n := maxi(n - fb, 1)
	var secs := float(Time.get_ticks_msec() - t0) / 1000.0
	var c0: Dictionary = g.generate(0)
	var classic_same := Seeded.layout_hash(c0["rows"]) == Seeded.layout_hash(Procgen.new(LAYOUT, KINDS, walk_points()).classic)
	var classic_valid: String = g.validate(c0["rows"], c0["plan"])
	var unreach: Array = []
	if classic_valid == "unreachable_piece":   # (say which)
		var gw = g.grid(c0["rows"])
		var dd: PackedInt32Array = gw.distances(g.points[0])
		for r in c0["rows"]:
			if not Procgen.reachable(gw, dd, Vector2(r[1], r[2])):
				unreach.append(str(r))
	lab_m = {"seeds": n, "first_try_pct": int(round(100.0 * first / n)), "mean_attempts": snappedf(float(atts) / n, 0.01),
		"fallbacks": fb, "invalid": bad.size(), "nondeterministic": nondet.size(), "variety": hashes.size(),
		"pieces_classic": LAYOUT.size(), "pieces_mean": snappedf(float(tot_sum) / ok_n, 0.1), "pieces_min": tot_min, "pieces_max": tot_max,
		"swaps_mean": snappedf(float(swaps) / ok_n, 0.1), "slides_mean": snappedf(float(slides) / ok_n, 0.1),
		"mean_m_from_classic_spot": snappedf(off_classic / ok_n, 0.01), "clusters": (g.clusters as Array).size(),
		"distinct_plans": plans.size(), "groups_moved_mean": snappedf(float(groups_moved) / ok_n, 0.01), "doors_moved_mean": snappedf(float(doors_moved) / ok_n, 0.01),
		"clusters_moved_mean": snappedf(float(moves) / ok_n, 0.1), "clusters_dropped_mean": snappedf(float(drops) / ok_n, 0.1),
		"spots_classic": g.spots_classic, "spots_mean": snappedf(float(spots_sum) / ok_n, 0.1),
		"classic_is_layout": classic_same, "classic_valid": classic_valid if classic_valid != "" else "ok", "classic_unreachable": unreach,
		"sweep_s": snappedf(secs, 0.1), "per_seed_ms": int(secs * 1000.0 / maxf(n, 1)), "slowest_ms": slow}
	var modes := {}
	for c in g.clusters:
		modes[c.mode] = int(modes.get(c.mode, 0)) + 1
	lab_m["cluster_modes"] = modes
	var top: Array = why.keys()
	top.sort_custom(func(a, b): return int(why[a]) > int(why[b]))
	var whys := {}
	for w in top.slice(0, 6):
		whys[w] = why[w]
	lab_m["rerolls"] = whys
	var f: Array = []
	if not nondet.is_empty():
		f.append("nondeterministic seeds %s" % str(nondet.slice(0, 5)))
	if not bad.is_empty():
		f.append("invalid layouts %s" % str(bad.slice(0, 5)))
	if fb > n * 0.02:
		f.append("%d fallbacks to LAYOUT (max 2%%)" % fb)
	if not classic_same:
		f.append("seed 0 is not LAYOUT")
	if hashes.size() < n - fb:
		f.append("only %d distinct layouts" % hashes.size())
	if float(groups_moved) / ok_n < 2.0:
		f.append("the furniture barely moves (%.2f groups a house)" % (float(groups_moved) / ok_n))
	if float(off_classic) / ok_n < 1.0:
		f.append("the scenery barely moves (%.2f m from a classic spot)" % (float(off_classic) / ok_n))
	if not f.is_empty():
		lab_m["FAIL"] = "; ".join(PackedStringArray(f))
	lab_report()
