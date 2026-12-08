extends "res://scripts/modes/round_mode.gd"
## BIG RICK: a SmuckoDome mini-game (Co-op boss fight, three courses). Made with the mini-game kit:
## docs/MINIGAMES.md. Design: docs/designs/boss_fight.md, section 2.
##
## Uncle Rick got into the "special" grill sauce and he's 8 m tall. Everyone throws burgers, hot dogs and
## watermelons into his MOUTH until he passes out. One AWAKE bar runs across three courses (the kit's
## best-of-3 rounds): APPETIZERS (ends at 66%), MAIN COURSE (ends at 33%), DESSERT: LAST CALL (0% = WIN).
## A course that runs out of time carries its leftover over. The only loss: DESSERT's clock runs out.
##
## NOTE FOR THE MAINTAINER (kit wiring): the base class treats unknown formats like Free-for-all and ends
## the match at 2 round wins, so courses 1-2 end with end_round([]), DESSERT ends with end_round(everyone())
## or end_round([]), and _match_decided() is overridden to always play all three courses. round_time is
## set per course in setup_round(). _next_round() and _round_result_text() are overridden for the banners.
##
## Rick is not an entity: he's a Node3D built in build_static() on every peer (games/big_rick/rick.gd),
## driven by the server. On the wire he is ONE normal entity (an invisible frozen prop: snapshot position
## + yaw, pose id in its flags); attacks and ground marks are one-off events (_c_decal), and the boss bar
## numbers go out only when they change (_c_status). Food stays normal props, capped at 8 + 2n. The server reads the mouth
## off his skeleton, so the hitbox is where the mouth is drawn.

const META := {
	"id": "big_rick",
	"name": "BIG RICK",
	"type": "Co-op",
	"quick": false,
	"players": [2, 16],
	"author": "Claude",
	"card": {
		"goal": "Feed Big Rick until he passes out: three courses, one AWAKE bar.",
		"how": [
			"{grab} food, hold {slap} to wind up, throw it in his MOUTH (glowing mouth = double).",
			"Red on the ground: get out. A friend DOWN? {slap} them %d times." % REVIVE_SLAPS,
			"MAIN COURSE: {grab} a beer hose, spray his mouth while a friend holds {grab} on the keg's PUMP. Tipped over? {slap} his face.",
			"Win: AWAKE to 0 (last bite: 2-4 of you carry the cake to his lap). Lose: DESSERT's clock runs out.",
		],
		"tip": "If he grabs your friend, you could save them. Or throw another friend in: %d damage." % int(SNACK_DMG),
		"score": "Co-op: drain the AWAKE bar to 0 over three courses. DESSERT's clock running out loses.",
		"controls": [["{move}", "Move"], ["{grab}", "Pick up food / a hose / the PUMP"], ["{slap}", "Hold: wind up, let go: throw"], ["{slap}", "Revive a friend who's DOWN"], ["{use}", "Put the hose down"], ["{jump}", "Jump; grabbed: mash to wriggle free"]],
		"team": "Co-op",
	},
	"settings": [
		{"use": "bots"},
		{"id": "difficulty", "label": "DIFFICULTY", "applies": "level", "default": "normal", "choices": [["easy", "EASY"], ["normal", "NORMAL"], ["hard", "HARD"]], "help": "How much food Big Rick takes: EASY 70%, HARD 135%."},
	],
	"shot_cam": "0,9,22,0,4.5,-4",
	"labs": ["boss_mouth", "boss_mouth_reach", "boss_keg", "boss_tells", "boss_snack", "boss_run", "boss_scale", "boss_scale_16", "boss_leave", "big_rick_settings"],
}

const Audio = preload("res://scripts/audio.gd")
const Rick = preload("res://games/big_rick/rick.gd")
const BossBar = preload("res://games/big_rick/boss_bar.gd")
const CamRig = preload("res://scripts/camera_rig.gd")   # bots and labs aim only where a camera can look
const Interp = preload("res://scripts/interp.gd")   # where bodies are drawn (physics interpolation)

# ------------------------------------------------------------------ tuning knobs
const COURSES := ["APPETIZERS", "MAIN COURSE", "DESSERT: LAST CALL"]
const COURSE_TIME := [60.0, 70.0, 75.0]
const NOTCH := [0.66, 0.33, 0.0]          # a course ends early when AWAKE reaches its notch
const MOUTH_R := 1.1                      # mouth hit radius (m) ...
const WIDE_R := 2.0                       # ... during a WIDE OPEN window (and the damage doubles)
const HEAD_R := 1.9                       # a hit inside this (but not the mouth) is a boop
const BOOP := 0.5
const HP_SCALE := 1.0                     # tune here (boss_run / boss_scale)
const DIFFICULTY_HP := {"easy": 0.7, "normal": 1.0, "hard": 1.35}   # the pre-match DIFFICULTY row: AWAKE x this
const ASSIST_R := 1.8                     # a throw whose path passes this close to the mouth gets nudged in
const ASSIST_K := 0.85
const FLIP_EVERY := [6.0, 8.0]
const TABLE_EVERY := 10.0
const TABLE_STOCK := 6
const OOB_T := 1.5
# Attacks: every one has a voice line, a held windup pose and a red ground mark, then the hit.
const TELL := {"swat": 1.2, "burp": 1.0, "stomp": 1.0, "grab": 1.2, "flop": 1.4, "double": 1.0}
const CALLOUT := {"swat": "SPATULA SWAT!", "burp": "BURP BLAST!", "stomp": "STOMP!", "grab": "GRAB & SNACK!",
	"flop": "BELLY FLOP!", "cannon": "CANNONBAAALL!", "chug": "KEG CHUG!", "double": "DOUBLE STOMP!"}
const SWAT_R := 7.5
const SWAT_HALF := 50.0
const BURP_R := 14.0
const BURP_HALF := 30.0
const LAUGH_T := 2.5
const DOWN_T := [10.0, 10.0, 8.0]
const WIPE_HEAL := 0.08
const REVIVE_SLAPS := 2         # slaps from friends that get a DOWN player up
const UP_GRACE := 1.5           # seconds after getting up before he can put you DOWN again
const AGGRO_BOOP := 3.0
const AGGRO_ANKLE := 4.0
# MAIN COURSE
const WALK_SPEED := [0.0, 2.2, 2.8]
const STOMP_R := 2.5
const GRAB_R := 1.5
const LIFT_T := 3.5
const RESCUE_HITS := 3          # face hits that make him drop his snack (1 in the mouth does it too)
const CHEW_T := 2.0
const SNACK_DMG := 12.0
const SNACK_CAP := 15.0         # one human snack per player per 15 s
const HOSE_TETHER := 7.0
const WOBBLE_RATE := 0.25       # per second of beer in his mouth at full pressure (lab boss_keg)
const SELF_PUMP := 0.5          # flow with nobody on the pump, crews of 3 or less ...
const PSI_UP := 0.8             # seconds of pumping from empty to FULL BLAST (the keg's LED)
const PSI_DOWN := 2.5           # seconds for a full keg to bleed back to nothing once nobody pumps
const TRICKLE := 0.35           # ... and bigger crews (it used to be 0: the hose sprayed nothing at all)
const WOBBLE_DECAY := 0.03
const TIPPED_T := 6.0
const FACE_SLAP := 2.0
const CHUG_HEAL := 1.0
const CHUG_MAX := 8.0
# DESSERT
const FLOP_W := 4.0
const FLOP_L := 10.0
const FLOP_LIE := 3.0
const CANNON_AT := 35.0         # seconds into DESSERT (scaled with its clock)
const CANNON_AIR := 1.2
const POOL_SIT := 5.0
const WAVE_SPEED := 6.5
const WAVE_MAX := 30.0
const WAVE_H := 0.8
const FINISH_AT := 0.10         # AWAKE fraction where he sits down for the cake
const CAKE_SPOT := Vector3(0, 0, -10.5)      # rolls out of the house onto the lawn by the deck
const FINALE_SPOT := Vector3(6.5, 0, -1.5)
const CAKE_R := 2.4
const CAKE_BURP := 4.0

# ------------------------------------------------------------------ the backyard (metres; -Z = north, the house)
const HALF := Vector2(22.0, 17.0)
const GRILL := Vector3(0, 0, -6.5)
const GRILL_SIZE := Vector3(6.0, 1.0, 2.5)
const RICK_HOME := Vector3(0, 0, -3.0)
const DECK_LO := Vector2(-10.0, -17.0)
const DECK_HI := Vector2(10.0, -13.0)
const DECK_Y := 2.5
const TABLES := [Vector3(-12.5, 0, -4.0), Vector3(12.5, 0, -4.0)]
const KEGS := [Vector3(-18.5, 0, -12.5), Vector3(18.5, 0, -12.5)]
const TRAMP := Vector3(-14.0, 0, 9.0)
const TRAMP_R := 2.4
const POOL := Vector3(14.0, 0, 9.0)
const POOL_R := 3.6
const COOLER := Vector3(-5.0, 0, 14.5)

const FOOD := {   # kind: name, model, mass, AWAKE damage, parts
	"burger": {"name": "Burger", "model": "food/burger", "mass": 0.6, "dmg": 4.0,
		"parts": [{"shape": "cyl", "radius": 0.3, "height": 0.24, "color": Color(0.7, 0.45, 0.2)}]},
	"hotdog": {"name": "Hot Dog", "model": "food/hot-dog", "mass": 0.5, "dmg": 4.0,
		"parts": [{"shape": "box", "size": Vector3(0.5, 0.18, 0.2), "color": Color(0.85, 0.4, 0.25)}]},
	"fries": {"name": "Fries", "model": "food/fries", "mass": 0.5, "dmg": 4.0,
		"parts": [{"shape": "box", "size": Vector3(0.26, 0.34, 0.2), "color": Color(0.9, 0.2, 0.15)}]},
	"donut": {"name": "Donut", "model": "food/donut-sprinkles", "mass": 0.4, "dmg": 4.0,
		"parts": [{"shape": "cyl", "radius": 0.24, "height": 0.12, "color": Color(0.9, 0.5, 0.65)}]},
	"soda": {"name": "Soda", "model": "food/soda-can", "mass": 0.4, "dmg": 4.0,
		"parts": [{"shape": "cyl", "radius": 0.11, "height": 0.28, "color": Color(0.85, 0.15, 0.15)}]},
	"pie": {"name": "Pie", "model": "food/pie", "mass": 1.5, "dmg": 5.0,
		"parts": [{"shape": "cyl", "radius": 0.32, "height": 0.14, "color": Color(0.85, 0.65, 0.35)}]},
	"melon": {"name": "Watermelon", "model": "food/watermelon", "mass": 12.0, "dmg": 10.0,
		"parts": [{"shape": "sphere", "radius": 0.45, "color": Color(0.25, 0.6, 0.25)}]},
}
const GRILL_FOOD := ["burger", "burger", "hotdog", "hotdog", "burger"]
const TABLE_FOOD := ["burger", "hotdog", "fries", "donut", "soda", "pie"]

# ------------------------------------------------------------------ server state
var rick: Rick                 # games/big_rick/rick.gd (every peer)
var total := 100.0             # AWAKE units for this crew
var awake := 100.0
var _now := 0.0
var _flip_t := 3.0
var _table_t := 2.0
var _food := {}                # eid -> {k, fly, held, by, flip, prev, t}
var _food_order: Array = []    # oldest first
var _oob := {}                 # pid -> seconds out of bounds
var _won := false
var _finish := ""              # "food" / "cake" / "" (lost)
var _yaw := 0.0
var _pose := "idle"            # rick.gd POSES (synced in his entity's flags)
var _restart := 0
var _rent = null               # Rick's synced entity (an invisible frozen prop)
var _status_last := {}
var _status_t := 0.0
var _decals: Array = []        # [{k, p, yaw, a, b, t, T}] (shown on clients)
var _target := 0               # aggro pid
var _assist_on := true
var _notch_hit := {}           # course -> seconds into the match
var _match_t := 0.0
# results (whole match)
var dealt := {}                # damage
var mouth_hits := {}
var long_shot := {}            # best mouth hit distance (m)
var hero := {}                 # mouth hits while airborne off the trampoline
var friendly := {}             # food that hit teammates
var _tramp_t := {}             # pid -> last bounce time
var medic := {}                # slap-revives
var downs := {}                # times DOWN (shame: Appetizer)
var mad_s := {}                # seconds with Rick's aggro (shame: Rick's Favourite)
var burped := {}               # own food burped back (shame: Burp Victim)
var wipes := 0
# Rick's brain
var _st := "idle"              # idle, tell, recover, laugh (+ later courses' states)
var _st_t := 0.0
var _atk := {}
var _cool := 3.0
var _laugh_cd := 0.0
var _laugh_pending := false
var _seen := {}                # attacks already called out this match
var _last_atk := ""
var _last_atk2 := ""
var _attacks_on := true
var _down := {}                # pid -> {t, slaps}
var _aggro: Array = []         # [time, pid, amount]
var _held_pid := 0             # in Rick's hand
var _eaten_pid := 0            # in Rick's mouth
var _prev_b := {}
var _ankle_t := {}
var _rescuers := {}
var rescues := {}
var _hic_t := 6.0
var _snack_cd := 0.0
var _hold := {}
var _up_t := {}                # pid -> server clock until which they can't be put DOWN again
var _snack_t := {}             # pid -> last time eaten (the human-snack cap)
var _spat := {}                # pid -> time spat out (DOWN on landing)
var _pprev := {}
var _carried := {}
var _hoses: Array = []
var _hose_by := [0, 0]         # keg -> pid holding its hose
var _pumping := [false, false]
var _pump_t := [-9.0, -9.0]   # last on_hold on each keg's PUMP button (server clock)
var _psi := [0.0, 0.0]        # keg pressure 0..1: builds while pumped, bleeds off after
var _unmanned_t := 0.0
var _chug_cd := 10.0
var _wobble := 0.0
var grabbed := {}
var eaten := {}                # shame: Fed to Rick
var fed_friend := {}           # shame (and secretly fame): Fed a Friend to Rick
var pumped := {}
var poured := {}               # fame: Bartender
var face_slaps := {}
var tips := 0
var chugged := 0.0
var _cannon_done := false
var _wave := {}
var _finale := false
var _cake = null
var _cake_bad_t := 0.0
var _burp_t := 0.0
var _finale_burp := 0.0
var cake_boss := {}
var _food_max := 0
var _snore_t := 1.0

# ------------------------------------------------------------------ client state
var _cl := {}
var _cdec: Array = []           # [kind, pos, yaw, a, b, T, age]
var _stars := {}
var _trauma := 0.0
var _bar_layer: CanvasLayer = null
var _bar_ui = null
var _zzz_t := 0.0
var _zs: Array = []
var _hidden := 0
var _beer_done := {}
var _dec_nodes: Array = []
var _cl_t := 0.0
var _handles: Array = []        # the kegs' pump handles (bob while pumped)
var _bob := [0.0, 0.0]          # stroke phase 0..1 per handle


func _init() -> void:
	super._init()
	round_time = COURSE_TIME[0]
	cam_dist = 13.0
	cam_pitch = -12.0
	spawn_center = Vector3(0, 1.0, 9.0)
	kill_y = -8.0


# ================================================================== the level (every peer)

func build_static() -> void:
	Build.box(self, Vector3(HALF.x * 2.0 + 2.0, 1, HALF.y * 2.0 + 2.0), Vector3(0, -0.5, 0), GRASS)
	Build.surround(self, Vector3.ZERO, HALF + Vector2(1, 1), 11, "swe")
	# Fence all round, plus a player-only barrier above it (swats launch people, they shouldn't leave).
	Build.fence_wall(self, Vector3(HALF.x * 2.0, 1.2, 0.2), Vector3(0, 0.6, HALF.y))
	Build.fence_wall(self, Vector3(HALF.x * 2.0, 1.2, 0.2), Vector3(0, 0.6, -HALF.y))
	Build.fence_wall(self, Vector3(0.2, 1.2, HALF.y * 2.0), Vector3(-HALF.x, 0.6, 0))
	Build.fence_wall(self, Vector3(0.2, 1.2, HALF.y * 2.0), Vector3(HALF.x, 0.6, 0))
	for b in [[Vector3(HALF.x * 2.0, 14, 0.2), Vector3(0, 8.2, HALF.y)], [Vector3(HALF.x * 2.0, 14, 0.2), Vector3(0, 8.2, -HALF.y)],
			[Vector3(0.2, 14, HALF.y * 2.0), Vector3(-HALF.x, 8.2, 0)], [Vector3(0.2, 14, HALF.y * 2.0), Vector3(HALF.x, 8.2, 0)]]:
		Build.barrier(self, b[0], b[1])
	# Rick's house, north, with the deck along its back wall.
	Build.model(self, "suburban/building-type-c", Vector3(0, 0, -HALF.y - 7.0), Vector3(24, 0, 0), 0.0)
	_build_deck()
	_build_grill()
	for t in TABLES:
		_build_table(t)
	for i in KEGS.size():
		_build_keg(i)
	_build_tramp()
	_build_pool()
	# The melon cooler (melons sit on top; refilled every course).
	Build.box(self, Vector3(1.4, 0.6, 0.8), COOLER + Vector3(0, 0.3, 0), Color(0.2, 0.45, 0.85))
	Build.box(self, Vector3(1.45, 0.08, 0.85), COOLER + Vector3(0, 0.64, 0), Color(0.95, 0.95, 0.95), Vector3.ZERO, false)
	Build.board(self, "MELONS", COOLER + Vector3(0, 0, 0.9), 0.0, 30)
	Build.board(self, "RICK'S BBQ", Vector3(-4.5, 0, -8.6), 0.0, 44)
	rick = Rick.new()
	rick.name = "Rick"
	add_child(rick)
	rick.build(not Net.dedicated)
	rick.position = RICK_HOME


func _build_deck() -> void:
	var c := (DECK_LO + DECK_HI) * 0.5
	var sz := DECK_HI - DECK_LO
	Build.box(self, Vector3(sz.x, 0.3, sz.y), Vector3(c.x, DECK_Y - 0.15, c.y), WOOD)
	for x in [-9.5, -4.75, 0.0, 4.75, 9.5]:
		Build.box(self, Vector3(0.3, DECK_Y - 0.3, 0.3), Vector3(x, (DECK_Y - 0.3) * 0.5, DECK_HI.y - 0.2), DARK_WOOD, Vector3.ZERO, false)
	# Railing along the front (low, so throws clear it), stairs down both ends.
	Build.box(self, Vector3(sz.x - 0.4, 0.12, 0.12), Vector3(c.x, DECK_Y + 0.9, DECK_HI.y - 0.1), WHITE, Vector3.ZERO, false)
	for x in range(-9, 10, 3):
		Build.box(self, Vector3(0.08, 0.9, 0.08), Vector3(x, DECK_Y + 0.45, DECK_HI.y - 0.1), WHITE, Vector3.ZERO, false)
	Build.ramp(self, 2.6, 5.0, DECK_Y, Vector3(DECK_LO.x - 2.5, DECK_Y * 0.5 - 0.05, c.y), -90.0, WOOD)
	Build.ramp(self, 2.6, 5.0, DECK_Y, Vector3(DECK_HI.x + 2.5, DECK_Y * 0.5 - 0.05, c.y), 90.0, WOOD)
	Build.model(self, "holiday/lights-colored", Vector3(-5, DECK_Y + 1.6, DECK_HI.y - 0.1), Vector3(9.5, 0, 0), 0.0, true)
	Build.model(self, "holiday/lights-colored", Vector3(5, DECK_Y + 1.6, DECK_HI.y - 0.1), Vector3(9.5, 0, 0), 0.0, true)
	Build.model(self, "furniture/loungeChair", Vector3(-7.0, DECK_Y, -16.0), Vector3(0.9, 0, 0), 180.0)
	Build.model(self, "furniture/loungeChair", Vector3(7.0, DECK_Y, -16.0), Vector3(0.9, 0, 0), 180.0)


func _build_grill() -> void:
	var g := GRILL
	Build.box(self, GRILL_SIZE, g + Vector3(0, GRILL_SIZE.y * 0.5, 0), Color(0.16, 0.16, 0.18))
	Build.box(self, Vector3(GRILL_SIZE.x - 0.3, 0.06, GRILL_SIZE.z - 0.3), g + Vector3(0, GRILL_SIZE.y + 0.03, 0), Color(0.42, 0.4, 0.38), Vector3.ZERO, false)
	Build.box(self, Vector3(GRILL_SIZE.x, 1.6, 0.12), g + Vector3(0, GRILL_SIZE.y + 0.75, -GRILL_SIZE.z * 0.5 - 0.25), Color(0.16, 0.16, 0.18), Vector3(-20, 0, 0), false)
	for k in 6:
		var x := -2.2 + k * 0.9
		Build.cyl(self, 0.28, 0.1, g + Vector3(x, GRILL_SIZE.y + 0.1, -0.3 + (k % 2) * 0.6), Color(0.45, 0.25, 0.12), Vector3.ZERO, false)
	if not Net.dedicated:
		var smoke := Fx.emitter({"amount": 18, "life": 3.5, "vel": [1.0, 2.0], "spread": 18.0, "grav": Vector3(0.3, 0.6, 0),
			"damp": 0.3, "scale": [0.8, 1.4], "scale_curve": Fx.curve(0.6, 3.5), "box": Vector3(2.5, 0.1, 0.9),
			"colors": [[0.0, Color(0.6, 0.6, 0.6, 0)], [0.1, Color(0.7, 0.7, 0.7, 0.45)], [1.0, Color(0.85, 0.85, 0.85, 0)]]})
		smoke.position = g + Vector3(0, GRILL_SIZE.y + 0.2, 0)
		add_child(smoke)


const Fx = preload("res://scripts/fx.gd")


func _build_table(t: Vector3) -> void:
	Build.model(self, "furniture/table", t, Vector3(2.4, 0.8, 1.3), 90.0, true)
	Build.collider(self, Vector3(1.3, 0.8, 2.4), t + Vector3(0, 0.4, 0))
	for sx in [-1.0, 1.0]:
		Build.model(self, "holiday/bench", t + Vector3(sx * 1.25, 0, 0), Vector3(2.2, 0.45, 0.5), 90.0, true)
		Build.collider(self, Vector3(0.5, 0.45, 2.2), t + Vector3(sx * 1.25, 0.225, 0))
	Build.box(self, Vector3(1.32, 0.02, 2.42), t + Vector3(0, 0.81, 0), Color(0.9, 0.25, 0.25), Vector3.ZERO, false)


## A keg: the barrel, a pump head on top with a T-handle (it bobs while someone pumps), a big round PUMP
## button on the front (a hold button: keep {grab} down on it) and a pressure LED above it. No floor spot.
func _build_keg(i: int) -> void:
	var k: Vector3 = KEGS[i]
	Build.model(self, "survival/barrel", k, Vector3(1.1, 1.4, 1.1))
	Build.collider(self, Vector3(1.0, 1.4, 1.0), k + Vector3(0, 0.7, 0))
	Build.box(self, Vector3(0.5, 0.3, 0.5), k + Vector3(0, 1.5, 0), Color(0.6, 0.6, 0.62), Vector3.ZERO, false)
	var handle := Node3D.new()
	handle.name = "PumpHandle%d" % i
	handle.position = k + Vector3(0, 1.65, 0)
	add_child(handle)
	Build.cyl(handle, 0.04, 0.5, Vector3(0, 0.25, 0), Color(0.75, 0.75, 0.78), Vector3.ZERO, false)
	Build.cyl(handle, 0.06, 0.6, Vector3(0, 0.52, 0), Color(0.85, 0.2, 0.15), Vector3(0, 0, 90), false)
	_handles.append(handle)
	var front := k + Vector3(0, 0, 0.56)
	buttons.add(self, "pump%d" % i, self, WorldButtons.face(front + Vector3(0, 0.95, 0), Vector3.BACK, Vector3.UP),
		{"label": "KEG PUMP (HOLD)", "glyph": "PUMP", "round": true, "color": Color(0.95, 0.65, 0.12), "hold": true,
		"size": Vector3(0.34, 0.1, 0.34)})
	buttons.led(self, "psi%d" % i, self, WorldButtons.face(k + Vector3(0, 1.5, 0.26), Vector3.BACK, Vector3.UP),
		{"size": Vector2(0.46, 0.2), "text": "OFF", "text_h": 0.11})
	# (the name board stands off to the outer side, so it never hides the button)
	Build.board(self, "BEER", k + Vector3(signf(k.x) * 1.25, 0, 0.5), 0.0, 28, Build.SIGN_INK, Build.SIGN_FACE, 0.6)


func _build_tramp() -> void:
	Build.cyl(self, TRAMP_R + 0.15, 0.1, TRAMP + Vector3(0, 0.75, 0), Color(0.2, 0.45, 0.9), Vector3.ZERO, false)
	Build.cyl(self, TRAMP_R, 0.12, TRAMP + Vector3(0, 0.74, 0), Color(0.1, 0.1, 0.12))
	for k in 6:
		var a := TAU * k / 6.0
		Build.box(self, Vector3(0.12, 0.75, 0.12), TRAMP + Vector3(cos(a), 0, sin(a)) * TRAMP_R + Vector3(0, 0.37, 0), Color(0.5, 0.5, 0.55), Vector3.ZERO, false)
	Build.board(self, "TRAMPOLINE", TRAMP + Vector3(0, 0, TRAMP_R + 0.8), 0.0, 26, Build.SIGN_INK, Build.SIGN_FACE, 0.5)


func _build_pool() -> void:
	var n := 16
	for k in n:
		var a := TAU * k / n
		var p := POOL + Vector3(cos(a), 0, sin(a)) * POOL_R
		Build.box(self, Vector3(POOL_R * TAU / n + 0.1, 1.0, 0.25), p + Vector3(0, 0.5, 0), Color(0.75, 0.85, 0.95), Vector3(0, -rad_to_deg(a) + 90.0, 0))
	Build.cyl(self, POOL_R - 0.1, 0.05, POOL + Vector3(0, 0.82, 0), WATER, Vector3.ZERO, false)
	Build.cyl(self, POOL_R - 0.1, 0.1, POOL + Vector3(0, 0.05, 0), Color(0.55, 0.75, 0.9), Vector3.ZERO, false)


# ================================================================== helpers

func _player(pid: int):
	var p = game.players_by_peer.get(pid)
	return p if p != null and is_instance_valid(p) else null


## The crew playing this course (not a mid-course joiner waiting on the deck: the round machine benches them).
func _in_play() -> Array:
	return players().filter(func(p): return in_round(p.peer_id))


func _crew_n() -> int:
	return everyone().size()


static func _flat(v: Vector3) -> Vector2:
	return Vector2(v.x, v.z)


static func _flat3(v: Vector3) -> Vector3:
	return Vector3(v.x, 0, v.z)


static func _seg_dist(a: Vector3, b: Vector3, c: Vector3) -> float:
	var ab := b - a
	var l2 := ab.length_squared()
	if l2 < 1e-6:
		return a.distance_to(c)
	var t := clampf((c - a).dot(ab) / l2, 0.0, 1.0)
	return (a + ab * t).distance_to(c)


func _fx_all(method: String, args: Array) -> void:
	if not Net.dedicated:
		callv(method, args)
	var peers := multiplayer.get_peers()
	for pid in Net.audience():
		if pid != 1 and peers.has(pid):
			callv("rpc_id", [pid, method] + args)


func _sound(event: String, pos: Vector3, size := 1.0, pitch := 1.0) -> void:
	_fx_all("_c_sound", [event, pos, size, pitch])


## Rick's voice lines (pitched stock sounds until the game folder has its own).
## Rick's voice lines: [this folder's .ogg (games/big_rick/make_sounds.sh), pitch, stock fallback, its pitch].
const VOICE := {"swat": ["whoa", 0.8, "oof", 0.5], "inhale": ["inhale", 0.9, "steam", 0.5], "burp": ["burp", 1.0, "steam", 0.3],
	"laugh": ["laugh", 1.0, "oof", 0.65], "stomp": ["whoa", 0.7, "oof", 0.45], "grab": ["laugh", 1.25, "oof", 0.6],
	"chew": ["chew", 1.0, "splat", 0.5], "blegh": ["blegh", 1.0, "oof", 0.4], "whoa": ["whoa", 1.0, "oof", 0.55],
	"chug": ["gulp", 0.7, "splash", 0.5], "cannon": ["whoa", 0.6, "oof", 0.5], "snore": ["snore", 1.0, "steam", 0.4],
	"hiccup": ["hiccup", 1.0, "jump", 1.4], "gulp": ["gulp", 1.0, "oof", 0.45], "thud": ["stomp", 1.0, "impact_heavy", 0.5],
	"sizzle": ["sizzle", 1.0, "steam", 1.4]}
const DIR := "res://games/big_rick/"


func _voice(n: String, at = null) -> void:
	var v: Array = VOICE.get(n, ["", 1.0, "oof", 0.5])
	var pos: Vector3 = at if at != null else rick.head_world()
	_fx_all("_c_sfx", [str(v[0]), pos, float(v[1]) * randf_range(0.95, 1.05), str(v[2]), float(v[3])])


func _course_i() -> int:
	return clampi(round_n - 1, 0, 2)


func _wide() -> bool:
	return Rick.pose_mouth(_pose) >= 0.5


func _mouth_r() -> float:
	return WIDE_R if _wide() else MOUTH_R


func mouth_pos() -> Vector3:
	return rick.mouth_world()


# ================================================================== round machine hooks

func server_start() -> void:
	_rent = game.spawn("prop", Transform3D(Basis(), RICK_HOME), {"name": "", "rick": true, "frozen": true, "nograb": true,
		"fragility": 0.0, "parts": [{"shape": "sphere", "radius": 0.05, "color": Color(0, 0, 0, 0), "nocol": true}]})
	_attacks_on = not Net.lab.begins_with("boss_mouth") and Net.lab != "boss_keg"
	if Net.lab == "boss_keg":
		_lab_bots(2)   # 900 pumps, 901 stands around (3 players: a small crew)
		round_n = 1   # start at the MAIN COURSE (the kegs)
	elif Net.lab == "boss_tells":
		_lab_bots(5)
	elif Net.lab == "boss_snack":
		_lab_bots(4)
	elif Net.lab == "boss_run":
		_lab_bots(3)
	elif Net.lab.begins_with("boss_scale"):
		_lab_bots(int(_arg("br-crew", "16" if Net.lab == "boss_scale_16" else "12")) - 1)
	elif Net.lab == "boss_leave":
		_lab_bots(3)
	var sd := int(_arg("br-seed", "0"))
	if sd != 0:
		seed(sd)
	_debug_start()
	super.server_start()


func _arg(name: String, def := "") -> String:
	for a in OS.get_cmdline_user_args():
		if a == "--" + name:
			return "1"
		if a.begins_with("--" + name + "="):
			return a.substr(name.length() + 3)
	return def


func _lab_bots(n: int) -> void:
	for k in n:
		var pid := 900 + k
		game.spawn("player", round_spawn(pid, k + 1), {"peer": pid, "name": "Bot" + "ABCDEFGHIJKLMNOP"[k % 16], "color": Color.from_hsv(k * 0.27, 0.6, 0.9)})
		_bots.append(pid)


func _next_round() -> void:
	round_n += 1
	round_points.clear()
	_last_winners = []
	var i := 0
	for p in players():
		respawn(p, round_spawn(p.peer_id, i) + Vector3.UP * 0.5)
		i += 1
	setup_round(round_n)
	round_left = round_time
	phase = "countdown"
	_phase_t = COUNTDOWN
	game.announce(COURSES[_course_i()], true)


func _match_decided() -> bool:
	return round_n >= ROUNDS or _won


func timeout_winners() -> Array:
	return []


func _round_result_text() -> String:
	if _won:
		return "BIG RICK IS OUT COLD!"
	if round_n >= ROUNDS:
		return "LAST CALL: RICK'S OFF TO THE PARTY"
	return "%s DONE" % COURSES[_course_i()]


func round_spawn(_pid: int, i: int) -> Vector3:
	return Vector3(-6.0 + (i % 6) * 2.4, 1.0, 8.0 + (i / 6) * 2.4)


func spawn_point(pid: int, idx: int) -> Vector3:
	return round_spawn(pid, idx)


func setup_round(n: int) -> void:
	var ci := clampi(n - 1, 0, 2)
	round_time = COURSE_TIME[ci]
	if Net.short_rounds:
		round_time = minf(round_time, 12.0)
	if Net.lab.begins_with("boss_") and Net.lab != "boss_run" and not Net.lab.begins_with("boss_scale"):
		round_time = 600.0
	if n == 1 or total == 100.0 and _match_t == 0.0:
		var crew := maxf(_crew_n(), 2.0)
		total = _hp_for(crew)
		if Net.lab.begins_with("boss_mouth"):
			total = 100000.0
		awake = total * (1.0 if n == 1 else NOTCH[ci - 1])
		_match_t = 0.0
	elif not Net.lab.begins_with("boss_mouth"):
		_resize_hp(_hp_for(maxf(_crew_n(), 2.0)))   # people who joined (or left) between courses
	# Fresh food every course: clear what's lying around, stock the tables and the cooler.
	for id in _food.keys():
		game.despawn(id)
	_food.clear()
	_food_order.clear()
	_decals.clear()
	_fx_all("_c_clear", [])
	_down.clear()
	_aggro.clear()
	_st = "idle"
	_st_t = 0.0
	_atk = {}
	_cool = 3.0
	_laugh_pending = false
	_yaw = 0.0
	rick.global_position = RICK_HOME
	rick.rotation.y = 0.0
	if not Net.lab.begins_with("boss_mouth"):
		for t in TABLES:
			_stock_table(t, 4)
		for k in 2:
			_spawn_food("melon", COOLER + Vector3(-0.35 + k * 0.7, 1.2, 0))
	_flip_t = 4.0
	_table_t = TABLE_EVERY
	# Nobody stays in his hand or mouth between courses.
	for pid in [_held_pid, _eaten_pid]:
		var hp = _player(pid)
		if hp != null:
			_freeze(hp, false)
	_held_pid = 0
	_eaten_pid = 0
	_spat.clear()
	_wobble = 0.0
	_psi = [0.0, 0.0]
	_pump_t = [-9.0, -9.0]
	_unmanned_t = 0.0
	_cannon_done = false
	_wave = {}
	_finale = false
	if _cake != null and is_instance_valid(_cake):
		game.despawn(_cake.eid)
	_cake = null
	if ci >= 1 and not Net.lab.begins_with("boss_mouth"):
		_spawn_hoses()
	else:
		_despawn_hoses()


func round_tick(dt: float) -> void:
	_match_t += dt
	_rescale_hp()
	_tick_rick(dt)
	_tick_food(dt)
	_tick_supply(dt)
	_tick_players(dt)
	_tick_downs(dt)
	_tick_kegs(dt)
	_tick_spat()
	_check_snacks()
	_tick_face_slaps()
	_debug_tick(dt)
	if Net.lab == "boss_mouth":
		_lab_mouth(dt)
	elif Net.lab == "boss_mouth_reach":
		_lab_reach(dt)
	elif Net.lab == "boss_keg":
		_lab_keg(dt)
	elif Net.lab == "boss_tells":
		_lab_tells(dt)
	elif Net.lab == "boss_snack":
		_lab_snack(dt)
	for p in players():
		_prev_b[p.peer_id] = int(game.inputs.get(p.peer_id, {}).get("b", 0))
	var ci := _course_i()
	if ci < 2 and awake <= total * NOTCH[ci] + 0.001:
		_notch_hit[ci] = snappedf(_match_t, 0.1)
		end_round([])
	elif ci == 2 and awake <= 0.0:
		_win("food")
	elif ci == 2 and not _finale and awake <= total * FINISH_AT and _st not in ["lift", "chew"]:
		_start_finale()


func server_tick(dt: float) -> void:
	_now += dt
	super.server_tick(dt)
	if phase != "play":
		_tick_idle(dt)
	_push_rick()
	_voice_range()
	_lab_run_report()
	_status_t -= dt
	if _status_t <= 0.0:
		_status_t = 0.2
		_send_status()


func voice_fx(pid: int) -> String:
	if pid == _eaten_pid and pid != 0:
		return "muffled"
	if pid == _held_pid and pid != 0:
		return "panic"
	if _won and _now - _won_t < 3.0:
		return "ghost"
	if _down.has(pid):
		return "zapped"
	return super(pid)


## Being lifted or chewed: everyone hears you, wherever they are.
func _voice_range() -> void:
	var want := {}
	for pid in [_held_pid, _eaten_pid]:
		if pid != 0:
			want[pid] = true
	for pid in _boosted.keys():
		if not want.has(pid):
			voice_range_boost(pid, 0.0)
			_boosted.erase(pid)
	for pid in want:
		if not _boosted.has(pid):
			voice_range_boost(pid, 200.0)
			_boosted[pid] = true


var _boosted := {}
var _won_t := -99.0


## Lab / screenshot bots aren't in Net.players: use their body's name.
func pname_of(pid: int) -> String:
	if Net.players.has(pid):
		return super(pid)
	var p = _player(pid)
	return str(p.pname) if p != null else "someone"


## AWAKE units for a crew of n (a burger is 4 units). The design's 30 + 22 n^0.85 burgers was too much for
## 2 players and about right for 4; boss_run / boss_scale (bots) settled on 50 * (n/2)^0.76 burgers:
## 2p = 200 units (50 burgers), 4p = 339, 8p = 575, 12p = 780. Bots then win about half their matches.
## The DIFFICULTY setting scales it (DIFFICULTY_HP; a change on the pre-match screen reloads the level).
func _hp_for(n: float) -> float:
	return HP_SCALE * float(DIFFICULTY_HP.get(str(setting("difficulty")), 1.0)) * 200.0 * pow(maxf(n, 2.0) / 2.0, 0.76)


## Course 1: people still joining (or bots spawning late) raise his HP, keeping the damage already done.
func _rescale_hp() -> void:
	if round_n != 1 or Net.lab.begins_with("boss_mouth"):
		return
	var want := _hp_for(_crew_n())
	if want > total + 0.01:
		awake += want - total
		total = want


## Rick's HP for a new crew size, keeping how far down AWAKE is.
func _resize_hp(want: float) -> void:
	if absf(want - total) < 0.01:
		return
	awake = awake * want / maxf(total, 1.0)
	total = want


## Round machine: someone left mid-course. A smaller crew gets a smaller Rick (same AWAKE %).
func recompute_target() -> void:
	if Net.lab.begins_with("boss_mouth") or _won:
		return
	_resize_hp(_hp_for(maxf(_crew_n(), 2.0)))
	for j in _jobs.keys():
		if _player(_jobs[j]) == null:
			_jobs.erase(j)


## Mid-course joiners wait on the deck (out of his reach) until the next course.
func bench_spot(p):
	var i := absi(int(p.peer_id)) % 5
	return Vector3(-6.0 + i * 3.0, DECK_Y + 1.0, -15.0)


func _win(how: String) -> void:
	if _won:
		return
	_won = true
	_won_t = _now
	_finish = how
	awake = 0.0
	_shake(0.8, rick.global_position)
	_sound("impact_heavy", rick.global_position, 2.5, 0.4)
	_set_pose("out", true)
	end_round(everyone())


# ================================================================== Rick (server)

## Between courses and after the match: Rick idles (or passes out, or leaves for the party).
func _tick_idle(dt: float) -> void:
	if phase == "done" or (phase == "post" and _match_decided()):
		if _won:
			_set_pose("out")
			_snore_t -= dt
			if _snore_t <= 0.0:
				_snore_t = 2.6
				_voice("snore")
		else:
			_set_pose("party")
			var to := Vector3(HALF.x + 8.0, 0, 6.0) - rick.global_position
			rick.global_position += to.limit_length(2.5 * dt)
			_yaw = atan2(to.x, to.z)
		return
	_set_pose("idle")


func _set_pose(n: String, again := false) -> void:
	if n != _pose or again:
		if again:
			_restart += 1
		_pose = n


## Rick's brain (server). One state at a time; every attack is tell -> hit -> recover.
func _tick_rick(dt: float) -> void:
	_laugh_cd -= dt
	_st_t += dt
	_pick_target()
	if _target != 0:
		mad_s[_target] = mad_s.get(_target, 0.0) + dt
	match _st:
		"idle":
			_idle(dt)
		"tell":
			_tell(dt)
		"recover":
			if _st_t >= float(_atk.get("rec", 0.7)):
				_to_idle()
		"laugh":
			if _st_t >= LAUGH_T:
				_to_idle()
		_:
			_tick_state(dt)


## States added by MAIN COURSE and DESSERT.
func _tick_state(dt: float) -> void:
	match _st:
		"lift":
			_tick_lift(dt)
		"chew":
			_tick_chew(dt)
		"tipped":
			_tick_tipped(dt)
		"chug_walk", "chug":
			_tick_chug(dt)
		"finale_walk":
			_tick_finale_walk(dt)
		_:
			_tick_state_m4(dt)


func _to_idle() -> void:
	_atk = {}
	if _finale:
		_st = "finale"
		_st_t = 0.0
		_set_pose("finale")
		return
	_st = "idle"
	_st_t = 0.0
	var c := _course_i()
	_cool = randf_range([3.2, 2.4, 1.6][c], [4.8, 3.6, 2.6][c])
	if _laugh_pending:
		_start_laugh()


func _set_state(st: String, pose := "", again := false) -> void:
	_st = st
	_st_t = 0.0
	if pose != "":
		_set_pose(pose, again)


func _face(pos: Vector3) -> void:
	_yaw = atan2(pos.x - rick.global_position.x, pos.z - rick.global_position.z)


func _idle(dt: float) -> void:
	if _laugh_pending:
		_start_laugh()
		return
	var tp = _player(_target)
	var moving := false
	if tp != null:
		var to: Vector3 = tp.global_position - rick.global_position
		_yaw = rotate_toward(_yaw, atan2(to.x, to.z), dt * (0.9 if _course_i() == 0 else 1.5))
		moving = _idle_move(dt, tp)
	_set_pose("walk" if moving else "idle")
	if not _attacks_on:
		return
	_cool -= dt
	if _cool <= 0.0:
		_choose_attack()


func _choose_attack() -> void:
	var tp = _player(_target)
	if tp == null:
		_cool = 1.0
		return
	var to: Vector3 = tp.global_position - rick.global_position
	var d := _flat(to).length()
	var ang := absf(rad_to_deg(wrapf(atan2(to.x, to.z) - _yaw, -PI, PI)))
	var opts: Array = _attack_options(tp, d, ang)
	if opts.is_empty():
		_cool = 0.5
		return
	var pick: String = opts[randi() % opts.size()]
	if opts.size() > 1 and pick == _last_atk and pick == _last_atk2:   # not three times in a row
		while pick == _last_atk:
			pick = opts[randi() % opts.size()]
	_last_atk2 = _last_atk
	_last_atk = pick
	_start(pick, tp)


func _attack_options(_tp, d: float, ang: float) -> Array:
	var o: Array = []
	if d < SWAT_R + 0.5 and ang < 70.0:
		o.append_array(["swat", "swat"])
	if d < BURP_R:
		o.append("burp")
	_attack_options_more(o, _tp, d, ang)
	return o


func _tell_len(id: String) -> float:
	var t: float = TELL.get(id, 1.0)
	return maxf(t * (0.75 if _course_i() == 2 else 1.0), 0.75 if _course_i() == 2 else 1.0)


## Start an attack: the voice line, the windup pose, the red decal (the three tells, in that order).
func _start(id: String, tp) -> void:
	var T := _tell_len(id)
	_atk = {"id": id, "T": T, "tgt": tp.peer_id if tp != null else 0, "rec": 0.8}
	if not _seen.has(id):
		_seen[id] = true
		game.announce(CALLOUT.get(id, id.to_upper()))
	match id:
		"swat":
			_face(tp.global_position)
			_atk["yaw"] = _yaw
			_set_state("tell", "swat_tell", true)
			_add_decal("wedge", rick.global_position, _yaw, SWAT_R, SWAT_HALF, T)
			_voice("swat")
		"burp":
			_face(tp.global_position)
			_atk["yaw"] = _yaw
			_set_state("tell", "burp_tell", true)
			_add_decal("wedge", rick.global_position, _yaw, BURP_R, BURP_HALF, T)
			_voice("inhale")
		_:
			_start_more(id, tp, T)


func _tell(dt: float) -> void:
	_tell_more(str(_atk["id"]), dt)
	if _st_t >= float(_atk["T"]):
		_hit(str(_atk["id"]))


func _hit(id: String) -> void:
	_set_state("recover")
	match id:
		"swat":
			_set_pose("swat")
			_sound("impact_heavy", rick.global_position + rick.forward() * 4.0 + Vector3.UP, 1.2, 0.8)
			for p in players():
				if not _hittable(p):
					continue
				if _in_wedge(p.global_position, rick.global_position, _atk["yaw"], SWAT_R + 0.4, SWAT_HALF) and p.global_position.y < 5.0 and not _grill_cover(p.global_position):
					var out := _flat(p.global_position - rick.global_position).normalized()
					p.knock(2.0)
					p.linear_velocity = Vector3(out.x, 0, out.y) * 9.0 + Vector3.UP * 5.0
					_hit_player(p, "swat")
		"burp":
			_set_pose("burp")
			_atk["rec"] = 0.6
			_sound("steam", rick.head_world(), 2.0, 0.35)
			_voice("burp")
			game.fx("steam", mouth_pos(), 2.0)
			for p in players():
				if not _hittable(p):
					continue
				if _in_wedge(p.global_position, rick.global_position, _atk["yaw"], BURP_R, BURP_HALF):
					var out := _flat(p.global_position - rick.global_position).normalized()
					p.knock(0.35)
					p.linear_velocity = Vector3(out.x, 0, out.y) * 10.0 + Vector3.UP * 2.0
					_hit_player(p, "burp")
			# Food flying in the cone comes straight back at you.
			for fid in _food:
				var st: Dictionary = _food[fid]
				var e = game.entities.get(fid)
				if e == null or not st["fly"] or st["flip"]:
					continue
				if _in_wedge(e.global_position, rick.global_position, _atk["yaw"], BURP_R + 2.0, BURP_HALF + 10.0):
					e.linear_velocity = -e.linear_velocity * 0.9 + Vector3.UP * 3.0
					e.last_v = e.linear_velocity
					st["flip"] = true
					burped[st["by"]] = burped.get(st["by"], 0) + 1
		_:
			_hit_more(id)


func _hittable(p) -> bool:
	return p.peer_id != _held_pid and p.peer_id != _eaten_pid and in_round(p.peer_id)


func _in_wedge(pos: Vector3, origin: Vector3, yaw: float, r: float, half_deg: float) -> bool:
	var to := _flat(pos - origin)
	if to.length() > r:
		return false
	if to.length() < 1.2:
		return true
	var a := absf(rad_to_deg(wrapf(atan2(to.x, to.y) - yaw, -PI, PI)))
	return a <= half_deg


## Behind the grill (it's between you and Rick, and you're not up in the air): the swat misses you.
func _grill_cover(pos: Vector3) -> bool:
	if pos.y > 2.2:
		return false
	var a := _flat(rick.global_position)
	var b := _flat(pos)
	var lo := _flat(GRILL) - Vector2(GRILL_SIZE.x, GRILL_SIZE.z) * 0.5 - Vector2(0.2, 0.2)
	var hi := _flat(GRILL) + Vector2(GRILL_SIZE.x, GRILL_SIZE.z) * 0.5 + Vector2(0.2, 0.2)
	for k in 13:
		var q := a.lerp(b, 0.3 + 0.7 * k / 12.0)
		if q.x > lo.x and q.x < hi.x and q.y > lo.y and q.y < hi.y:
			return true
	return false


## A player got hit by an attack (maybe a laugh follows).
func _hit_player(p, how: String) -> void:
	if Net.lab == "boss_tells":
		_lab_t_hit(p.peer_id, how)
	_maybe_laugh()


func _maybe_laugh() -> void:
	if _laugh_cd > 0.0 or not _attacks_on:
		return
	_laugh_cd = 7.0
	_laugh_pending = true


func _start_laugh() -> void:
	_laugh_pending = false
	_set_state("laugh", "laugh", true)
	_voice("laugh")
	_fx_all("_c_jiggle", [1.0])


# ------------------------------------------------------------------ DOWN, revives, wipes, aggro

func down_player(p, by := "") -> void:
	var pid: int = p.peer_id
	if _down.has(pid) or not _hittable(p) or _now < float(_up_t.get(pid, -9.0)):
		return   # (just back up: UP_GRACE seconds before anything can put you DOWN again, no down-locks)
	_down[pid] = {"t": DOWN_T[_course_i()], "slaps": 0}
	p.knock(0.5)
	downs[pid] = downs.get(pid, 0) + 1
	if Net.lab == "boss_tells":
		_lab_t_hit(pid, by)
	_maybe_laugh()


func _tick_downs(dt: float) -> void:
	for pid in _down.keys():
		var p = _player(pid)
		if p == null:
			_down.erase(pid)
			continue
		var d: Dictionary = _down[pid]
		var b: int = game.inputs.get(pid, {}).get("b", 0)
		if (b & 1) and not (int(_prev_b.get(pid, 0)) & 1):
			d["t"] = float(d["t"]) - 0.5
		d["t"] = float(d["t"]) - dt
		p.knock(0.15)
		if float(d["t"]) <= 0.0:
			_back_up(pid)
	var ps := _in_play()
	if ps.is_empty() or not _attacks_on:
		return
	for p in ps:
		if not _down.has(p.peer_id):
			return
	# WIPE: everyone's on the lawn. Rick celebrates with a chug, and everyone gets up.
	for pid in _down.keys():
		_back_up(pid)
	awake = minf(total, awake + total * WIPE_HEAL)
	wipes += 1
	game.announce("WIPE!  +%d%% AWAKE" % roundi(WIPE_HEAL * 100.0), true)
	_voice("laugh")
	for p in ps:
		p.knocked = 0.0


func _back_up(pid: int) -> void:
	_down.erase(pid)
	_up_t[pid] = _now + UP_GRACE


func on_slap(a, b) -> void:
	if b == null or not b.has_meta("is_player"):
		return
	var pid: int = b.peer_id
	if _down.has(pid):
		_down[pid]["slaps"] = int(_down[pid]["slaps"]) + 1
		if int(_down[pid]["slaps"]) >= REVIVE_SLAPS:
			_back_up(pid)
			b.knocked = 0.0
			medic[a.peer_id] = medic.get(a.peer_id, 0) + 1
			game.fx("poof", b.global_position + Vector3.UP, 0.6)


func _aggro_add(pid: int, amt: float) -> void:
	if pid != 0:
		_aggro.append([_now, pid, amt])


## Rick goes after whoever hurt him most in the last 8 s (ties: the nearest one standing).
func _pick_target() -> void:
	_aggro = _aggro.filter(func(e): return _now - float(e[0]) < 8.0)
	var score := {}
	for e in _aggro:
		score[e[1]] = float(score.get(e[1], 0.0)) + float(e[2])
	var best := 0
	var bs := -1.0
	var bd := 1e9
	for p in players():
		if _down.has(p.peer_id) or not _hittable(p):
			continue
		var sc: float = score.get(p.peer_id, 0.0)
		var d: float = _flat(p.global_position - rick.global_position).length()
		if sc > bs + 0.01 or (absf(sc - bs) <= 0.01 and d < bd):
			bs = sc
			bd = d
			best = p.peer_id
	_target = best


func _push_rick() -> void:
	rick.rotation.y = _yaw
	rick.pose = _pose
	rick.restart = _restart
	if _rent != null and is_instance_valid(_rent):
		_rent.global_transform = Transform3D(Basis(Vector3.UP, _yaw), rick.global_position)
		_rent.state = Rick.pose_id(_pose) | ((_restart & 7) << 5)


# ================================================================== food

func _spawn_food(kind: String, pos: Vector3, vel := Vector3.ZERO, flip := false):
	_cap_food(1)
	var f: Dictionary = FOOD[kind]
	var d := {"name": f["name"], "parts": f["parts"], "mass": f["mass"], "fragility": 0.0, "model": f["model"],
		"bounce": 0.1, "friction": 0.9, "damp": 0.05}
	if vel != Vector3.ZERO:
		d["vel"] = vel
	var e = game.spawn("prop", Transform3D(Basis(Vector3.UP, randf() * TAU), pos), d)
	e.set_meta("food", kind)
	_food[e.eid] = {"k": kind, "fly": flip, "held": false, "by": 0, "flip": flip, "prev": pos, "t": _now, "boop": false}
	_food_order.append(e.eid)
	return e


func _food_cap() -> int:
	return 8 + 2 * _crew_n()


## Make room for `need` more: the oldest food that's just lying there goes (poof).
func _cap_food(need: int) -> void:
	var i := 0
	while _food.size() + need > _food_cap() and i < _food_order.size():
		var id: int = _food_order[i]
		var e = game.entities.get(id)
		var st = _food.get(id)
		if e == null or st == null:
			_food_order.remove_at(i)
			_food.erase(id)
			continue
		if int(e.get_meta("grabbers", 0)) > 0 or st["fly"]:
			i += 1
			continue
		game.fx("poof", e.global_position, 0.5)
		_drop_food(id)


func _drop_food(id: int) -> void:
	_food.erase(id)
	_food_order.erase(id)
	game.despawn(id)


func _stock_table(t: Vector3, n: int) -> void:
	var have := 0
	for id in _food:
		var e = game.entities.get(id)
		if e != null and _flat(e.global_position - t).length() < 1.6 and e.global_position.y > 0.7:
			have += 1
	for k in mini(n, TABLE_STOCK - have):
		var kind: String = TABLE_FOOD[randi() % TABLE_FOOD.size()]
		_spawn_food(kind, t + Vector3(randf_range(-0.4, 0.4), 1.15 + k * 0.05, randf_range(-0.9, 0.9)))


## Rick is a messy cook: patties and dogs fly off the grill into the yard, each with a landing ring.
func _grill_flip() -> void:
	var n := randi_range(3, 6)
	_voice("sizzle", GRILL + Vector3.UP)
	_sound("splat", GRILL + Vector3.UP, 0.8, 0.6)
	for k in n:
		var land := Vector3(randf_range(-15, 15), 0.2, randf_range(-1, 13))
		var p0 := GRILL + Vector3(randf_range(-2, 2), 1.3, 0)
		var tf := randf_range(1.3, 1.7)
		var v := (land - p0 - Vector3(0, -4.9, 0) * tf * tf) / tf
		_spawn_food(GRILL_FOOD[randi() % GRILL_FOOD.size()], p0, v, true)
		_add_decal("land", land, 0.0, 0.7, 0.0, tf)


func _tick_supply(dt: float) -> void:
	_flip_t -= dt
	if _flip_t <= 0.0:
		_flip_t = randf_range(FLIP_EVERY[0], FLIP_EVERY[1])
		if not Net.lab.begins_with("boss_mouth"):
			_grill_flip()
	_table_t -= dt
	if _table_t <= 0.0:
		_table_t = TABLE_EVERY
		if not Net.lab.begins_with("boss_mouth"):
			for t in TABLES:
				_stock_table(t, TABLE_STOCK)
	for d in _decals:
		d["t"] = float(d["t"]) - dt
	_decals = _decals.filter(func(d): return float(d["t"]) > 0.0)


func _tick_food(_dt: float) -> void:
	_food_max = maxi(_food_max, _food.size())
	var m := mouth_pos()
	var head: Vector3 = rick.head_world()
	var mr := _mouth_r()
	for id in _food.keys():
		var e = game.entities.get(id)
		if e == null or not is_instance_valid(e):
			_food.erase(id)
			_food_order.erase(id)
			continue
		var st: Dictionary = _food[id]
		var pos: Vector3 = e.global_position
		if int(e.get_meta("grabbers", 0)) > 0:
			st["held"] = true
			st["fly"] = false
			st["flip"] = false
			st["by"] = int(e.get_meta("last_toucher", 0))
			st["prev"] = pos
			continue
		if st["held"]:
			st["held"] = false
			if e.linear_velocity.length() > 3.0:
				st["fly"] = true
				st["boop"] = false
				st["by"] = int(e.get_meta("last_toucher", st["by"]))
				st["p0"] = pos
				st["t0"] = _now
				st["air"] = _airborne(st["by"])
				if _assist_on:
					_assist(e, m)
		if st["fly"]:
			var a: Vector3 = st["prev"]
			if st["flip"]:
				_flip_bonk(e, a, pos)
			elif _seg_dist(a, pos, m) < mr:
				_eat(e, st, m)
				continue
			elif not st.get("ff", false) and _hits_friend(st["by"], a, pos):
				st["ff"] = true
				friendly[st["by"]] = friendly.get(st["by"], 0) + 1
			elif not st["boop"] and (_seg_dist(a, pos, head) < HEAD_R or _near_body(pos)):
				st["boop"] = true
				_boop(st["by"], pos)
			var lv: Vector3 = e.linear_velocity
			if (lv.length() < 2.0 and pos.y < 1.5) or (pos.y < 0.5 and lv.y > -1.0) or _now - float(st.get("t0", _now)) > 4.0:
				st["fly"] = false
				st["flip"] = false
		st["prev"] = pos


func _hits_friend(by: int, a: Vector3, b: Vector3) -> bool:
	if by == 0:
		return false
	for p in players():
		if p.peer_id != by and _seg_dist(a, b, p.global_position + Vector3.UP * 0.2) < 0.6:
			return true
	return false


func _near_body(pos: Vector3) -> bool:
	var r: Vector3 = rick.global_position
	return _flat(pos - r).length() < 2.3 and pos.y < 5.2


func _airborne(pid: int) -> bool:
	var p = _player(pid)
	return p != null and p.global_position.y > 2.6 and _now - float(_tramp_t.get(pid, -99.0)) < 2.0


## Soft aim assist: if the throw's path passes near the mouth, bend it the rest of the way.
func _assist(e, m: Vector3, radius := ASSIST_R) -> void:
	var p0: Vector3 = e.global_position
	var v: Vector3 = e.linear_velocity
	var best_t := -1.0
	var best_d := 1e9
	var t := 0.0
	var q := p0
	var qv := v
	while t < 2.6:
		t += 0.02
		qv = (qv + Vector3(0, -9.8, 0) * 0.02) * (1.0 - 0.15 * 0.02)
		q += qv * 0.02
		var d := q.distance_to(m)
		if d < best_d:
			best_d = d
			best_t = t
	if best_t < 0.1 or best_d > radius:
		return
	var want := (m - p0 - Vector3(0, -4.9, 0) * best_t * best_t) / best_t
	for it in 3:   # correct for air drag (it used to fall about a metre short at 8 m)
		want += (m - _fly(p0, want, best_t)) / best_t
	e.linear_velocity = v.lerp(want, ASSIST_K)
	e.last_v = e.linear_velocity


func _flip_bonk(e, a: Vector3, b: Vector3) -> void:
	if b.y > a.y:
		return
	for p in players():
		var h: Vector3 = p.global_position + Vector3.UP * 0.8
		if _seg_dist(a, b, h) < 0.55 and p.knocked <= 0.0:
			p.knock(0.4)
			game.fx("poof", h, 0.4)


func _eat(e, st: Dictionary, m: Vector3) -> void:
	var kind: String = st["k"]
	var by: int = st["by"]
	var dmg: float = FOOD[kind]["dmg"] * (2.0 if _wide() else 1.0)
	var dist := _flat(m - (st.get("p0", m) as Vector3)).length()
	_damage(by, dmg)
	mouth_hits[by] = mouth_hits.get(by, 0) + 1
	if dist > long_shot.get(by, 0.0):
		long_shot[by] = dist
	if st.get("air", false):
		hero[by] = hero.get(by, 0) + 1
	if _st == "lift":
		_hold["hits"] = RESCUE_HITS
		_rescuers[by] = true
	elif _st == "chug":
		_end_chug(true)
	game.fx("splat", m, 1.0)
	_voice("gulp", m)
	_fx_all("_c_jiggle", [0.6])
	if Net.lab.begins_with("boss_mouth"):
		_lab_m_hit("mouth")
	_drop_food(e.eid)


func _boop(by: int, pos: Vector3) -> void:
	_damage(by, BOOP)
	_aggro_add(by, AGGRO_BOOP)
	var face := pos.distance_to(rick.head_world()) < HEAD_R + 0.5   # a face hit, not his legs (he leans in now)
	if _st == "lift" and face:
		_hold["hits"] = int(_hold["hits"]) + 1
		_rescuers[by] = true
	elif _st == "chug" and face:
		_end_chug(true)
	game.fx("splat", pos, 0.6)
	_sound("impact_light", pos, 1.0, 0.6)
	if Net.lab.begins_with("boss_mouth"):
		_lab_m_hit("boop")


func _damage(by: int, dmg: float) -> void:
	var floor_v := 1.0 if round_n < ROUNDS else 0.0
	awake = maxf(floor_v, awake - dmg)
	if by != 0:
		dealt[by] = dealt.get(by, 0.0) + dmg
		add_points(by, dmg)
		_aggro_add(by, dmg)


# ================================================================== players (server)

func _tick_players(dt: float) -> void:
	for p in players():
		var pid: int = p.peer_id
		var pos: Vector3 = p.global_position
		# Trampoline: land on the mat and it throws you up ~5 m.
		if _flat(pos - TRAMP).length() < TRAMP_R - 0.2 and pos.y < 1.9 and pos.y > 0.9 and p.linear_velocity.y <= 0.5:
			p.linear_velocity.y = 10.0
			_tramp_t[pid] = _now
			_sound("jump", pos, 0.8, 0.7)
		# Slapping his ankle: no damage, but he's mad at you now (the decoy job).
		var b: int = game.inputs.get(pid, {}).get("b", 0)
		if (b & 4) and not (int(_prev_b.get(pid, 0)) & 4) and p.grab_target == null and p.knocked <= 0.0 \
				and _flat(pos - rick.global_position).length() < 3.4 and _now - float(_ankle_t.get(pid, -9.0)) > 0.4:
			_ankle_t[pid] = _now
			_aggro_add(pid, AGGRO_ANKLE)
			game.fx("slap", rick.global_position + Vector3.UP * 0.6 + _flat3(pos - rick.global_position).normalized() * 1.3, 0.8)
		# Out of bounds (over the fence, under the world): back on the lawn.
		var out: bool = absf(pos.x) > HALF.x + 0.3 or absf(pos.z) > HALF.y + 0.3 or pos.y < -1.5
		if out:
			_oob[pid] = float(_oob.get(pid, 0.0)) + dt
			if _oob[pid] > OOB_T:
				_oob[pid] = 0.0
				respawn(p, Vector3(randf_range(-8, 8), 1.5, randf_range(4, 12)))
		else:
			_oob[pid] = 0.0


func on_player_fell(p) -> void:
	respawn(p, Vector3(randf_range(-8, 8), 1.5, randf_range(4, 12)))


func on_prop_fell(prop) -> void:
	if _food.has(prop.eid):
		_drop_food(prop.eid)
	else:
		game.despawn(prop.eid)


# ================================================================== HUD, results

func _bar(v: float, n := 20) -> String:
	var k := clampi(roundi(v * n), 0, n)
	return "[" + "#".repeat(k) + "-".repeat(n - k) + "]"


func hud() -> Dictionary:
	var ci := _course_i()
	var lines: Array = []   # the boss bar (boss_bar.gd) shows the course, AWAKE, WOBBLE and who he is mad at
	var center := ""
	if phase == "countdown":
		center = "%s  ·  %d" % [COURSES[ci], ceili(_phase_t)]
	return {"title": title, "timer": round_left if phase == "play" else -1.0, "lines": lines, "center": center}


func results_text() -> String:
	var lines: Array = []
	var ids := everyone()
	if _won:
		lines.append("BIG RICK IS OUT COLD!  Zzz...")
		lines.append("Finished with %s, %d s left in DESSERT." % ["THE CAKE" if _finish == "cake" else "one last bite", ceili(round_left)])
		note_all(ids, "Fed Big Rick into a food coma")
	else:
		lines.append("BIG RICK WENT TO THE AFTER-PARTY.")
		lines.append("He was still %d%% awake." % ceili(100.0 * awake / maxf(total, 1.0)))
	if not dealt.is_empty():
		lines.append("")
		lines.append("Damage:")
		lines.append_array(ranking(dealt, "%d"))
	var extra := extra_results()
	if not extra.is_empty():
		lines.append("")
		lines.append_array(extra)
	return "\n".join(PackedStringArray(lines))


func extra_results() -> Array:
	var lines: Array = []
	award(lines, dealt, "Head Chef: %s (%d damage)", "fame")
	var far := {}
	for pid in long_shot:
		if long_shot[pid] >= 12.0:
			far[pid] = long_shot[pid]
	award(lines, far, "Pro Feeder: %s (%d m into the mouth)", "fame")
	award(lines, hero, "Hero Play: %s (%d off the trampoline)", "fame")
	award(lines, cake_boss, "Cake Boss: %s", "fame")
	award(lines, medic, "Medic: %s (%d slap-revives)", "fame")
	var pour_pct := {}
	for pid in poured:
		pour_pct[pid] = poured[pid] * 100.0
	award(lines, pour_pct, "Bartender: %s (%d%% WOBBLE poured)", "fame")
	award(lines, rescues, "Lifeguard: %s (%d snack rescues)", "fame")
	award(lines, eaten, "Fed to Rick: %s (eaten %d times)", "shame")
	award(lines, fed_friend, "Fed a Friend to Rick: %s (%d)", "shame")
	award(lines, friendly, "Friendly Fire: %s (%d food hits on friends)", "shame")
	award(lines, downs, "Appetizer: %s (downed %d times)", "shame")
	award(lines, mad_s, "Rick's Favourite: %s (%d s with his aggro)", "shame")
	award(lines, burped, "Burp Victim: %s (%d burped back)", "shame")
	if wipes > 0:
		lines.append("Wipes: %d (Rick chugged %d%% back)" % [wipes, roundi(wipes * WIPE_HEAL * 100.0)])
	if tips > 0:
		lines.append("Tipped him over: %d time%s" % [tips, "" if tips == 1 else "s"])
	return lines


# ================================================================== sync (server -> clients)

func _add_decal(k: String, p: Vector3, yaw: float, a: float, b: float, T: float) -> void:
	_decals.append({"k": k, "p": p, "yaw": yaw, "a": a, "b": b, "t": T, "T": T})
	_fx_all("_c_decal", [k, p, yaw, a, b, T])


## The boss bar numbers, only when they change (at most 4 times a second).
func _send_status() -> void:
	var d := {"aw": snappedf(awake / maxf(total, 1.0), 0.002), "c": _course_i(), "ph": phase, "el": int(round_time - round_left),
		"dn": _down.keys(), "ag": _target, "st": _st,
		"wb": snappedf(_wobble, 0.02), "held": _held_pid, "eat": _eaten_pid, "hb": _hose_by.duplicate(), "pu": _pumping.duplicate(), "pr": [snappedf(_psi[0], 0.05), snappedf(_psi[1], 0.05)],
		"kg": not _hoses.is_empty(), "fin": _finale, "won": _won}
	if d == _status_last:
		return
	_status_last = d
	_fx_all("_c_status", [d])


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_status(d: Dictionary) -> void:
	_cl.merge(d, true)
	if Net.dedicated or game == null:
		return
	if _bar_ui == null:
		_bar_layer = CanvasLayer.new()
		_bar_layer.layer = 5
		add_child(_bar_layer)
		_bar_ui = BossBar.new()
		_bar_layer.add_child(_bar_ui)
	_bar_ui.feed(_cl, Net.my_id() if multiplayer.has_multiplayer_peer() else 1)


## A ground mark (attack tell or landing ring): kind, centre, yaw, size a, size b, seconds. Aged locally.
@rpc("authority", "call_remote", "reliable")
func _c_decal(k: String, p: Vector3, yaw: float, a: float, b: float, T: float) -> void:
	_cdec.append([k, p, yaw, a, b, T, 0.0])


@rpc("authority", "call_remote", "unreliable")
func _c_sound(event: String, pos: Vector3, size: float, pitch: float) -> void:
	Audio.at(event, pos, size, pitch)


var _streams := {}
var _sfx_players: Array = []
var _sfx_i := 0


## This game's own sounds, loaded from the raw .ogg bytes (content updates don't ship Godot's imports).
@rpc("authority", "call_remote", "unreliable")
func _c_sfx(sname: String, pos: Vector3, pitch: float, fallback: String, fb_pitch: float) -> void:
	if Net.dedicated or not is_inside_tree():
		return
	if not _streams.has(sname):
		var bytes := FileAccess.get_file_as_bytes(DIR + sname + ".ogg") if sname != "" else PackedByteArray()
		_streams[sname] = AudioStreamOggVorbis.load_from_buffer(bytes) if not bytes.is_empty() else null
	var st = _streams[sname]
	if st == null:
		Audio.at(fallback, pos, 2.5, fb_pitch)
		return
	if _sfx_players.is_empty():
		for k in 6:
			var ap := AudioStreamPlayer3D.new()
			ap.bus = "SFX" if AudioServer.get_bus_index("SFX") >= 0 else "Master"
			ap.unit_size = 14.0      # he's huge: you hear him across the yard
			ap.max_distance = 90.0
			add_child(ap)
			_sfx_players.append(ap)
	var ap: AudioStreamPlayer3D = _sfx_players[_sfx_i]
	_sfx_i = (_sfx_i + 1) % _sfx_players.size()
	ap.stream = st
	ap.global_position = pos
	ap.pitch_scale = pitch
	ap.play()


@rpc("authority", "call_remote", "unreliable")
func _c_hop(amount: float) -> void:
	if rick != null:
		rick.hop = amount


## Camera shake (game-folder only: jitters the camera's h/v offset, short, fading with distance).
@rpc("authority", "call_remote", "unreliable")
func _c_shake(amount: float, at: Vector3) -> void:
	if game == null or game.rig == null or game.rig.cam == null:
		return
	var d: float = game.rig.cam.global_position.distance_to(at)
	_trauma = maxf(_trauma, amount * clampf(1.4 - d / 40.0, 0.2, 1.0))


@rpc("authority", "call_remote", "reliable")
func _c_clear() -> void:
	_cdec.clear()


@rpc("authority", "call_remote", "unreliable")
func _c_jiggle(amount: float) -> void:
	if rick != null:
		rick.kick_jiggle(amount)


func _process(dt: float) -> void:
	if rick != null:
		if game != null and not game.is_server:
			_follow_rick()
		rick.step(dt)
	if Net.dedicated or game == null:
		return
	_cl_t += dt
	for d in _cdec:
		d[6] = float(d[6]) + dt
	_cdec = _cdec.filter(func(d): return float(d[6]) < float(d[5]))
	_draw_decals()
	_draw_stars()
	_client_fx(dt)
	var pu: Array = _cl.get("pu", [false, false])
	for i in _handles.size():   # the pump handle strokes while someone holds PUMP (from the synced state)
		var on := i < pu.size() and bool(pu[i])
		_bob[i] = fmod(float(_bob[i]) + dt * 2.2, 1.0) if on else move_toward(float(_bob[i]), 0.0, dt * 2.0)
		(_handles[i] as Node3D).position.y = KEGS[i].y + 1.65 - 0.24 * sin(float(_bob[i]) * PI)


func _client_fx(dt: float) -> void:
	if _cl.get("won", false) and rick != null:
		_zzz_t -= dt
		if _zzz_t <= 0.0:
			_zzz_t = 0.8
			var z := Build.label(self, "Z", rick.head_world() + Vector3(randf_range(-1, 1), 1.0, randf_range(-1, 1)), 160, Color(0.85, 0.9, 1.0))
			z.pixel_size = 0.02
			_zs.append([z, 0.0])
		for e in _zs:
			e[1] = float(e[1]) + dt
			var zl: Label3D = e[0]
			zl.position += Vector3(0.3, 1.2, 0) * dt
			zl.modulate.a = clampf(1.0 - float(e[1]) / 3.0, 0.0, 1.0)
		while not _zs.is_empty() and float(_zs[0][1]) > 3.0:
			(_zs[0][0] as Node).queue_free()
			_zs.pop_front()
	# Shake: under 0.4 s, offsets only.
	if game.rig != null and game.rig.cam != null:
		var cam: Camera3D = game.rig.cam
		if _trauma > 0.001:
			var k := _trauma * _trauma
			cam.h_offset = (randf() * 2.0 - 1.0) * 0.6 * k
			cam.v_offset = (randf() * 2.0 - 1.0) * 0.6 * k
			_trauma = maxf(0.0, _trauma - dt * 2.5)
		elif cam.h_offset != 0.0 or cam.v_offset != 0.0:
			cam.h_offset = 0.0
			cam.v_offset = 0.0
	# Whoever is in his mouth is hidden (chewing).
	var eat: int = int(_cl.get("eat", 0))
	if eat != _hidden:
		var old = game.players_by_peer.get(_hidden)
		if old != null and is_instance_valid(old):
			old.visible = true
		_hidden = eat
	if eat != 0:
		var q = game.players_by_peer.get(eat)
		if q != null and is_instance_valid(q):
			q.visible = false
	# Beer hoses spray beer, not water.
	for e in game.entities.values():
		if is_instance_valid(e) and e.get("data") is Dictionary and e.data.get("beer", false) and not _beer_done.has(e.get_instance_id()):
			_beer_done[e.get_instance_id()] = true
			var w = e.get("_water")
			if w != null and w.get("tube") != null and w.tube.material_override is ShaderMaterial:
				var sm: ShaderMaterial = w.tube.material_override
				if _beer_shader == null:   # (one shader for every hose: a new Shader each was a new GPU compile, a hitch)
					_beer_shader = Shader.new()
					_beer_shader.code = BEER_SHADER
				sm.shader = _beer_shader


static var _beer_shader: Shader = null
const BEER_SHADER := """shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_mix;
void fragment() {
	float rim = 1.0 - abs(dot(NORMAL, VIEW));
	float s = 0.5 + 0.5 * sin(UV.x * 55.0 - TIME * 38.0 + UV.y * 6.2832);
	ALBEDO = mix(vec3(0.95, 0.62, 0.12), vec3(1.0, 0.95, 0.8), s * 0.45 + rim * 0.3);
	ALPHA = clamp((0.35 + 0.2 * s + rim * 0.4) * (1.0 - UV.x * 0.4), 0.0, 0.85);
}"""


## Clients: find Rick's entity and copy his pose from its flags.
func _follow_rick() -> void:
	if rick.follow == null or not is_instance_valid(rick.follow):
		rick.follow = null
		for e in game.entities.values():
			if is_instance_valid(e) and e.get("data") is Dictionary and e.data.get("rick", false):
				rick.follow = e
				break
	if rick.follow != null:
		var st: int = int(rick.follow.net_flags) >> 8
		rick.pose = Rick.pose_name(st & 31)
		rick.restart = (st >> 5) & 7


## Marks on the ground, from the decal events: [kind, pos, yaw, a, b, progress 0..1]. Red = he's about to
## hit there (an inner fill grows until it lands); yellow = food landing; dark = his hand coming down.
func _draw_decals() -> void:
	var decs: Array = []
	for d in _cdec:
		decs.append([d[0], d[1], d[2], d[3], d[4], clampf(float(d[6]) / maxf(float(d[5]), 0.01), 0.0, 1.0)])
	while _dec_nodes.size() < decs.size():
		var mi := MeshInstance3D.new()
		mi.material_override = _dec_mat()
		mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		var fill := MeshInstance3D.new()
		fill.material_override = _dec_mat()
		fill.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		fill.position.y = 0.01
		mi.add_child(fill)
		add_child(mi)
		_dec_nodes.append(mi)
	for i in _dec_nodes.size():
		var mi: MeshInstance3D = _dec_nodes[i]
		if i >= decs.size():
			mi.visible = false
			continue
		var d: Array = decs[i]
		var kind: String = d[0]
		mi.visible = true
		var fill: MeshInstance3D = mi.get_child(0)
		var mat: StandardMaterial3D = mi.material_override
		var fmat: StandardMaterial3D = fill.material_override
		var prog: float = d[5]
		var pos: Vector3 = d[1]
		var a: float = d[3]
		var b: float = d[4]
		mi.position = Vector3(pos.x, maxf(pos.y, 0.0) + 0.05 + i * 0.003, pos.z)
		mi.rotation = Vector3(0, float(d[2]), 0)
		mi.scale = Vector3.ONE
		fill.visible = true
		var red := Color(1.0, 0.12, 0.08, 0.28 + 0.12 * sin(_cl_t * 18.0))
		match kind:
			"land":
				mi.mesh = _mesh_for("disc", 0.0)
				mi.scale = Vector3.ONE * a * (1.6 - prog * 0.6)
				mat.albedo_color = Color(1.0, 0.85, 0.3, 0.3 + 0.3 * prog)
				fill.visible = false
			"wedge":
				mi.mesh = _mesh_for("fan", b)
				fill.mesh = mi.mesh
				mi.scale = Vector3(a, 1, a)
				fill.scale = Vector3.ONE * prog
				mat.albedo_color = red
				fmat.albedo_color = Color(1.0, 0.2, 0.1, 0.45)
			"circle", "hand":
				mi.mesh = _mesh_for("disc", 0.0)
				fill.mesh = mi.mesh
				mi.scale = Vector3(a, 1, a)
				fill.scale = Vector3.ONE * prog
				mat.albedo_color = red if kind == "circle" else Color(0.1, 0.03, 0.03, 0.45)
				fmat.albedo_color = Color(1.0, 0.2, 0.1, 0.45) if kind == "circle" else Color(0.05, 0.0, 0.0, 0.55)
			"rect":
				mi.mesh = _mesh_for("rect", 0.0)
				fill.mesh = mi.mesh
				mi.scale = Vector3(a, 1, b)
				fill.scale = Vector3(1, 1, prog)
				fill.position.z = -(1.0 - prog) * 0.5
				mat.albedo_color = red
				fmat.albedo_color = Color(1.0, 0.2, 0.1, 0.45)
			"ring":
				# The cannonball wave: a = start radius, b = speed (m/s). A wall of water on the lawn.
				mi.mesh = _mesh_for("ring", 0.0)
				var r := maxf(0.1, a + b * float(_cdec[i][6]))
				mi.scale = Vector3(r, 1, r)
				mat.albedo_color = Color(0.35, 0.65, 1.0, 0.55)
				fill.visible = false


func _dec_mat() -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	return m


var _meshes := {}


func _mesh_for(kind: String, half_deg: float) -> Mesh:
	var key := "%s%d" % [kind, int(half_deg)]
	if _meshes.has(key):
		return _meshes[key]
	var m: Mesh
	match kind:
		"fan":
			var st := SurfaceTool.new()
			st.begin(Mesh.PRIMITIVE_TRIANGLES)
			var n := 16
			for k in n:
				var a0 := deg_to_rad(-half_deg + 2.0 * half_deg * k / n)
				var a1 := deg_to_rad(-half_deg + 2.0 * half_deg * (k + 1) / n)
				st.add_vertex(Vector3.ZERO)
				st.add_vertex(Vector3(sin(a0), 0, cos(a0)))
				st.add_vertex(Vector3(sin(a1), 0, cos(a1)))
			m = st.commit()
		"rect":
			var bm := BoxMesh.new()
			bm.size = Vector3(1, 0.02, 1)
			m = bm
		"ring":
			var cm := CylinderMesh.new()
			cm.top_radius = 1.0
			cm.bottom_radius = 1.0
			cm.height = 0.8
			cm.cap_top = false
			cm.cap_bottom = false
			cm.radial_segments = 48
			m = cm
		_:
			m = _disc(1.0)
	_meshes[key] = m
	return m


## Dizzy stars over everyone who's DOWN.
func _draw_stars() -> void:
	var dn: Array = _cl.get("dn", [])
	for pid in _stars.keys():
		if not dn.has(pid):
			(_stars[pid] as Node3D).queue_free()
			_stars.erase(pid)
	for pid in dn:
		var p = game.players_by_peer.get(pid)
		if p == null or not is_instance_valid(p):
			continue
		if not _stars.has(pid):
			var l := Build.label(self, "*  *  *", Vector3.ZERO, 64, Color(1, 0.9, 0.2))
			l.pixel_size = 0.006
			_stars[pid] = l
		var l: Label3D = _stars[pid]
		l.global_position = Interp.drawn_pos(p) + Vector3(0, 1.2 + 0.08 * sin(_cl_t * 6.0), 0)
		l.rotation_degrees.z = sin(_cl_t * 4.0) * 12.0


static func _disc(r: float) -> CylinderMesh:
	var cm := CylinderMesh.new()
	cm.top_radius = r
	cm.bottom_radius = r
	cm.height = 0.02
	cm.radial_segments = 32
	return cm


# ------------------------------------------------------------------ prompts (client)

func _held_food(p) -> bool:
	if not (int(p.net_flags) & 1):
		return false
	var c = game.entities.get(int(p.net_flags) >> 8)
	return c != null and is_instance_valid(c) and str(c.get("pname")) in _food_names()


func _cake_node():
	for e in game.entities.values():
		if is_instance_valid(e) and str(e.get("pname")) == "Birthday Cake":
			return e
	return null


static func _food_names() -> Array:
	var out: Array = []
	for k in FOOD:
		out.append(FOOD[k]["name"])
	return out


func prompt_for(p) -> String:
	if _cl.is_empty():
		return ""
	var dn: Array = _cl.get("dn", [])
	if int(_cl.get("held", 0)) == p.peer_id:
		return "={jump} MASH!"
	if int(_cl.get("eat", 0)) == p.peer_id:
		return "=MMMPH!"
	if dn.has(p.peer_id):
		return "={jump} MASH!"
	var hb: Array = _cl.get("hb", [0, 0])
	if hb.has(p.peer_id):
		var pr: Array = _cl.get("pr", [0.0, 0.0])
		if float(pr[hb.find(p.peer_id)]) < 0.5:
			return "{slap} spray    {use} put down"
		return "{slap} FULL BLAST    {use} put down"
	if _cl.get("kg", false) and not (int(p.net_flags) & 1):
		for i in KEGS.size():
			if int(hb[i]) == 0 and p.global_position.distance_to(_hose_home(i)) < 2.3:
				return "{grab} take hose"
	if str(_cl.get("st", "")) == "tipped" and not (int(p.net_flags) & 1):
		if (p.global_position + Vector3.UP * 0.5).distance_to(rick.mouth_world()) < 3.2:
			return "{slap} SLAP HIM"

	for pid in dn:
		var q = game.players_by_peer.get(pid)
		if q != null and is_instance_valid(q) and q != p and q.global_position.distance_to(p.global_position) < 2.2:
			return "{slap} wake %s" % str(q.pname)
	if _cl.get("fin", false):
		var c = _cake_node()
		if c != null:
			if int(p.net_flags) & 1 and (int(p.net_flags) >> 8) == int(c.eid):
				return "=carry to his LAP"
			if c.global_position.distance_to(p.global_position) < 2.6:
				return "{grab} lift CAKE"
	if _held_food(p):
		return "={slap} throw    {grab} put down"
	if int(_cl.get("c", 0)) == 0 and float(_cl.get("el", 99.0)) < 12.0 and not (int(p.net_flags) & 1):
		return ""
	return ""


# ================================================================== bots

var _bs := {}   # bot pid -> brain


func bot_input(pid: int, t: float) -> Dictionary:
	var p = _player(pid)
	if Net.lab in ["boss_tells", "boss_snack", "boss_keg"]:
		return _lt_in.get(pid, {})
	_bot_seen[pid] = _now
	if p == null or phase != "play":
		return {}
	if _down.has(pid) or _held_pid == pid:
		return {"m": Vector2.ZERO, "b": 1 if fmod(t * 5.0 + pid, 1.0) < 0.5 else 0}   # mash {jump}
	if p.knocked > 0.0:
		return {}
	if not _bs.has(pid):
		_bs[pid] = {"food": 0, "spot": Vector3.ZERO, "re": 0.0, "hold": 0.0, "react": randf_range(0.2, 0.9)}
	var bs: Dictionary = _bs[pid]
	var pos: Vector3 = p.global_position
	# 1. Standing in red: get out (after a human-ish reaction delay; sometimes too late).
	for d in _decals:
		if d["k"] in ["wedge", "circle", "rect", "hand"] and float(d["T"]) - float(d["t"]) > float(bs["react"]) and _in_decal(pos, d):
			var away := _flat(pos - (d["p"] as Vector3))
			if d["k"] in ["wedge", "rect"]:
				var side := Vector2(cos(float(d["yaw"])), -sin(float(d["yaw"])))
				away = side * (1.0 if side.dot(away) >= 0.0 else -1.0)
			if away.length() < 0.1:
				away = Vector2(1, 0)
			away = away.normalized()
			return {"m": away, "a": Vector3(away.x, 0, away.y), "b": 16 | (2 if p.grab_target != null else 0)}
	bs["react"] = randf_range(0.2, 0.9)
	# The cannonball wave: jump it (not always in time).
	if not _wave.is_empty():
		var gap := _flat(pos - POOL).length() - float(_wave["r"])
		if gap > 0.0 and gap < 1.1 + float(pid % 3) * 0.15:
			return {"m": Vector2.ZERO, "b": 1}
	# 4. The cake is out: the crew carries it to his lap.
	if _finale and _cake != null and is_instance_valid(_cake) and _cake_crew().has(pid):
		var cp: Vector3 = _cake.global_position
		var lap: Vector3 = rick.lap_world()
		if p.grab_target == _cake:
			var to_lap := _flat(lap - cp)
			return {"m": to_lap.normalized() if to_lap.length() > 0.3 else Vector2.ZERO, "a": _flat3(lap - pos).normalized(), "b": 2}
		if p.grab_target != null:
			return {"m": Vector2.ZERO, "b": 0}
		# Get on the far side of the cake from his lap, then grab on.
		var side := _flat3(cp - lap).normalized()
		var spot := cp + side.rotated(Vector3.UP, (float(pid % 5) - 2.0) * 0.5) * 1.4
		if _flat(spot - pos).length() > 0.6:
			return _go(pos, spot, 0)
		return {"m": Vector2.ZERO, "a": _flat3(cp - pos).normalized(), "b": 2}
	# 2. A friend is DOWN nearby: go slap them awake.
	for dpid in _down:
		var q = _player(dpid)
		if q == null or q == p or _flat(q.global_position - pos).length() > 8.0 or p.grab_target != null:
			continue
		var to: Vector3 = q.global_position - pos
		if _flat(to).length() < 1.1:
			return {"m": Vector2.ZERO, "a": _flat3(to).normalized(), "b": 4 if fmod(t * 3.0 + pid, 1.0) < 0.2 else 0}
		return _go(pos, q.global_position, 0)
	# 3. MAIN COURSE on: work a keg (hose or pump) if that job is free and this bot has it.
	var job := _bot_job(pid)
	if not job.begins_with("pump") and buttons.hover_of(pid) != "":
		buttons.aim_at(pid, "")   # (a stale hover would make its next {grab} the button's)
	if job != "":
		var i := int(job.substr(job.length() - 1))
		if job.begins_with("pump"):
			var pp := _pump_pos(i)
			if _flat(pp - pos).length() > 0.9:
				buttons.aim_at(pid, "")
				return _go(pos, pp, 0)
			return _bot_pump(pid, i, pos)
		if _hose_by[i] == pid:
			var to: Vector3 = mouth_pos() - pos
			var aim := to.normalized()
			aim.y = clampf(aim.y - 0.15 + (0.1 if _flat(to).length() > 10.0 else 0.0), -0.3, sin(deg_to_rad(CamRig.PITCH_MAX)))
			var mv := Vector2.ZERO
			if _flat(to).length() > 11.0 and _flat3(pos - KEGS[i]).length() < HOSE_TETHER - 1.0:
				mv = _flat(to).normalized()
			return {"m": mv, "a": aim, "b": 4}
		var hp := _hose_home(i)
		if _flat(hp - pos).length() > 1.6:
			return _go(pos, hp, 0)
		return {"m": Vector2.ZERO, "a": _flat3(hp - pos).normalized(), "b": 2 if fmod(t * 4.0, 1.0) < 0.5 else 0}
	var held = p.grab_target if is_instance_valid(p.grab_target) else null
	if held != null and held.has_meta("food"):
		bs["hold"] = float(bs["hold"]) + 1.0 / 60.0
		var r: Vector3 = rick.global_position
		var off := _flat(pos - r)
		var dist := off.length()
		var want := 7.5
		if absf(dist - want) > 1.5 and bs["hold"] < 6.0:
			var dir := off.normalized() if dist > 0.1 else Vector2(0, 1)
			var goal := r + Vector3(dir.x, 0, dir.y) * want
			return _go(pos, goal, 2)
		var noise := Vector3(randf_range(-1, 1), randf_range(-1, 1), randf_range(-1, 1)).normalized() * randf_range(0.4, 1.5) * (0.5 if _wide() else 1.0)
		_bot_throw(p, mouth_pos() + noise)
		bs["hold"] = 0.0
		return {"m": Vector2.ZERO, "a": Vector3(0, 0, -1), "b": 0}
	bs["hold"] = 0.0
	# Find food: the nearest loose bit on the ground or a table.
	var best = null
	var bd := 1e9
	for id in _food:
		var e = game.entities.get(id)
		if e == null or not is_instance_valid(e) or _food[id]["fly"] or int(e.get_meta("grabbers", 0)) > 0:
			continue
		if e.global_position.y > 3.5 or (e.global_position.y > 1.6 and _flat(e.global_position - GRILL).length() < 3.5):
			continue
		var d: float = e.global_position.distance_to(pos) + float(e.mass) * 0.3
		if d < bd:
			bd = d
			best = e
	if best == null:
		return _go(pos, Vector3(0, 0, 8), 0)
	var to: Vector3 = best.global_position - pos
	return _go(pos, best.global_position, 2 if _flat(to).length() < 1.3 else 0)


## A bot on keg i's PUMP button: aim at it (what a client's hover says), then press {grab} and keep it down
## (the press has to start on the button to be the button's: scripts/world_buttons.gd).
func _bot_pump(pid: int, i: int, pos: Vector3) -> Dictionary:
	var key := "m|pump%d" % i
	var at: Vector3 = buttons.pos_of(key)
	var aim := (at - (pos + Vector3.UP * 0.65)).normalized()
	if buttons.hover_of(pid) != key:
		buttons.aim_at(pid, key)
		return {"m": Vector2.ZERO, "a": aim, "b": 0}
	return {"m": Vector2.ZERO, "a": aim, "b": 2}


var _bot_seen := {}
var _crew: Array = []
var _crew_t := -9.0


func _cake_crew() -> Array:
	if _now - _crew_t > 2.0 and _cake != null and is_instance_valid(_cake):
		_crew_t = _now
		var cand: Array = []
		for k in _bot_seen:
			var bp = _player(k)
			if bp != null and _now - float(_bot_seen[k]) < 1.0 and not _down.has(k):
				cand.append([bp.global_position.distance_to(_cake.global_position) - (5.0 if _crew.has(k) else 0.0), k])
		cand.sort()
		_crew.clear()
		for c in cand.slice(0, _cake_needed() + 1):
			_crew.append(c[1])
	return _crew
var _jobs := {}                 # job -> pid ("hose0", "hose1", "pump0", "pump1")
var _jobs_t := 0.0


## Keg jobs for bots: one bot per job, at most half the crew, the closest free bot gets it.
func _bot_job(pid: int) -> String:
	if _hoses.is_empty() or _st == "tipped" or (_crew_n() <= 3 and _course_i() == 2):   # small crews: dessert is all hands on food
		return ""
	if _now - _jobs_t > 2.0:
		_jobs_t = _now
		var bots: Array = []
		for k in _bot_seen:
			if _now - float(_bot_seen[k]) < 1.0 and _player(k) != null:
				bots.append(k)
		var want: Array = ["hose0", "hose1"]
		if _crew_n() > 3:
			want = ["hose0", "pump0", "hose1", "pump1"]
		want = want.slice(0, maxi(1, _crew_n() / 2))
		for j in _jobs.keys():
			if not want.has(j) or _player(_jobs[j]) == null or _down.has(_jobs[j]):
				_jobs.erase(j)
		for j in want:
			if _jobs.has(j):
				continue
			var i := int(j.substr(j.length() - 1))
			var at: Vector3 = _pump_pos(i) if j.begins_with("pump") else _hose_home(i)
			var best := 0
			var bd := 1e9
			for b in bots:
				if _jobs.values().has(b) or _down.has(b):
					continue
				var bp = _player(b)
				if bp.grab_target != null:
					continue
				var d: float = bp.global_position.distance_to(at)
				if d < bd:
					bd = d
					best = b
			if best != 0:
				_jobs[j] = best
	for j in _jobs:
		if _jobs[j] == pid:
			return j
	return ""


func _in_decal(pos: Vector3, d: Dictionary) -> bool:
	var c: Vector3 = d["p"]
	match str(d["k"]):
		"wedge":
			return _in_wedge(pos, c, float(d["yaw"]), float(d["a"]) + 0.4, float(d["b"]))
		"circle", "hand":
			return _flat(pos - c).length() < float(d["a"]) + 0.4
		"rect":
			var l := _flat3(pos - c).rotated(Vector3.UP, -float(d["yaw"]))
			return absf(l.x) < float(d["a"]) * 0.5 + 0.4 and absf(l.z) < float(d["b"]) * 0.5 + 0.4
	return false


func _go(pos: Vector3, goal: Vector3, b: int) -> Dictionary:
	var to := goal - pos
	var m := _flat(to)
	var aim := Vector3(to.x, 0, to.z).normalized() if m.length() > 0.05 else Vector3(0, 0, -1)
	return {"m": m.limit_length(1.0) if m.length() > 0.3 else Vector2.ZERO, "a": aim, "b": b | (16 if m.length() > 6.0 else 0)}


## A perfectly judged wind-up toward `target` (in the air): searches the player's own throw (aim + charge)
## for the path that passes closest, then throws with the player's normal throw.
func _bot_throw(p, target: Vector3) -> void:
	var t = p.grab_target
	if t == null or not is_instance_valid(t):
		return
	if not (p.has_method("throw_velocity") and p.has_method("throw")):
		p.throw_at(target)
		return
	var flat := Vector3(target.x - p.global_position.x, 0, target.z - p.global_position.z)
	if flat.length() > 0.05:
		p.aim_flat = flat.normalized()
		p.facing = p.aim_flat
	var best_e := 1e9
	var best_aim: Vector3 = p.aim
	var best_c := 1.0
	for av in _human_aims(p, 6.0):
		for ci in 11:
			var c := 0.3 + ci * 0.07
			p.aim = av
			var e := _closest(t.global_position, p.throw_velocity(minf(c, 1.0), t), target)
			if e < best_e:
				best_e = e
				best_aim = av
				best_c = minf(c, 1.0)
	p.aim = best_aim
	if OS.get_cmdline_user_args().has("--lab-debug"):
		print("throw c=%.2f aim=%s v=%s err=%.2f" % [best_c, best_aim, p.throw_velocity(best_c, t), best_e])
	p.throw(best_c)
	if OS.get_cmdline_user_args().has("--lab-debug"):
		print("  after v=", t.linear_velocity)


## Every aim a player's orbit camera can give (its pitch limits, scripts/camera_rig.gd), every `step` degrees
## from level down to 30 degrees below. Bots throw with these too, so the labs test what people can do.
static func _human_aims(p, step: float) -> Array:
	var out := []
	var deg := float(CamRig.PITCH_MAX)
	while deg >= maxf(float(CamRig.PITCH_MIN), -30.0) - 0.01:
		var r := deg_to_rad(deg)
		out.append((p.aim_flat * cos(r) + Vector3.UP * sin(r)).normalized())
		deg -= step
	return out


## Where a throw is after `t` seconds (gravity and the props' air drag, like _closest).
static func _fly(p0: Vector3, v0: Vector3, t: float) -> Vector3:
	var p := p0
	var v := v0
	var n := int(round(t / 0.02))
	for i in n:
		v = (v + Vector3(0, -9.8, 0) * 0.02) * (1.0 - 0.15 * 0.02)
		p += v * 0.02
	return p


static func _closest(p0: Vector3, v0: Vector3, target: Vector3) -> float:
	var p := p0
	var v := v0
	var best := p.distance_to(target)
	for i in 150:
		v = (v + Vector3(0, -9.8, 0) * 0.02) * (1.0 - 0.15 * 0.02)
		p += v * 0.02
		best = minf(best, p.distance_to(target))
		if p.y < -0.5:
			break
	return best


# ================================================================== labs

## boss_mouth: the host throws burgers from 5, 8 and 12 m and from the deck, with and without aim assist,
## plus a hard pass at his lower belly, well under his (leaning) face: must count as boops, never the mouth.
var _lm := {"i": 0, "st": "place", "t": 0.0, "food": 0, "res": {}, "cur": ""}
const LAB_SETS := [["5m", 5.0, 15, true], ["8m", 8.0, 15, true], ["12m", 12.0, 15, true], ["deck", -1.0, 10, true],
	["5m_raw", 5.0, 15, false], ["8m_raw", 8.0, 15, false], ["12m_raw", 12.0, 15, false], ["belly", 7.0, 10, true]]


func _lab_m_hit(kind: String) -> void:
	if _lm["cur"] == "":
		return
	var r: Dictionary = _lm["res"][_lm["cur"]]
	r[kind] = int(r.get(kind, 0)) + 1
	_lm["got"] = kind


func _lab_mouth(dt: float) -> void:
	var p = _player(1)
	if p == null:
		return
	var to: Vector3 = p.global_position - rick.global_position
	_yaw = atan2(to.x, to.z)
	var set_i: int = _lm["i"]
	if set_i >= LAB_SETS.size():
		var out := {}
		for k in _lm["res"]:
			var r: Dictionary = _lm["res"][k]
			out[k] = snappedf(float(r.get("mouth", 0)) / maxf(float(r.get("n", 1)), 1.0), 0.01)
			if k == "belly":
				out["belly_boops"] = int(r.get("boop", 0))
				out["belly_mouth"] = int(r.get("mouth", 0))
		lab_m = out
		lab_m["mouth_y"] = snappedf(mouth_pos().y, 0.01)
		lab_m["damage"] = snappedf(total - awake, 0.1)
		var ok: bool = out.get("5m", 0.0) >= 0.7 and out.get("8m", 0.0) >= 0.7 and out.get("12m", 0.0) >= 0.35 and out.get("belly_mouth", 1) == 0 and out.get("belly_boops", 0) > 0
		lab_m["result"] = "ok" if ok else "FAIL"
		lab_report()
		return
	var cfg: Array = LAB_SETS[set_i]
	var key: String = cfg[0]
	if not _lm["res"].has(key):
		_lm["res"][key] = {"n": 0}
	_assist_on = cfg[3]
	_lm["t"] = float(_lm["t"]) + dt
	match _lm["st"]:
		"place":
			var spot: Vector3
			if float(cfg[1]) < 0.0:
				spot = Vector3(randf_range(-4, 4), DECK_Y + 1.0, -14.5)
			else:
				var a := randf_range(-0.6, 0.6)
				var fo := _flat(mouth_pos() - rick.global_position).length()
				spot = RICK_HOME + Vector3(sin(a), 0, cos(a)) * (float(cfg[1]) + fo) + Vector3.UP
			respawn(p, spot)
			_lm["st"] = "settle"
			_lm["t"] = 0.0
		"settle":
			var tf: Vector3 = mouth_pos() - p.global_position
			game.inputs[1] = {"m": Vector2.ZERO, "a": Vector3(tf.x, 0, tf.z).normalized(), "b": 0}
			if float(_lm["t"]) > 0.5:
				var e = _spawn_food("burger", p.global_position + p.aim_flat * 0.7 + Vector3.UP * 0.1)
				_lm["food"] = e.eid
				_lm["st"] = "grab"
				_lm["t"] = 0.0
		"grab":
			game.inputs[1] = {"m": Vector2.ZERO, "a": p.aim_flat, "b": 2}
			if is_instance_valid(p.grab_target) and float(_lm["t"]) > 0.3:
				var m := mouth_pos()
				var target := m
				if key == "belly":
					target = rick.global_position + Vector3(0, 0.9, 0) + rick.forward() * 1.0
				else:
					target += Vector3(randf_range(-1, 1), randf_range(-1, 1), randf_range(-1, 1)).normalized() * randf_range(0.4, 1.5)
				_lm["cur"] = key
				_lm["got"] = ""
				_lm["res"][key]["n"] = int(_lm["res"][key]["n"]) + 1
				var fe = p.grab_target
				_bot_throw(p, target)
				if key == "belly" and fe != null:
					var tt := 0.7   # a flat, hard throw straight at the belly
					fe.linear_velocity = (target - fe.global_position - Vector3(0, -4.9, 0) * tt * tt) / tt
				_lm["st"] = "fly"
				_lm["t"] = 0.0
			elif float(_lm["t"]) > 2.0:
				_lm["st"] = "place"
		"fly":
			game.inputs[1] = {"m": Vector2.ZERO, "a": p.aim_flat, "b": 0}
			var f = _food.get(_lm["food"])
			if f == null or not f["fly"] or float(_lm["t"]) > 3.0:
				if OS.get_cmdline_user_args().has("--lab-debug"):
					var fe = game.entities.get(_lm["food"])
					print(key, " got=", _lm.get("got", ""), " food at ", fe.global_position if fe != null else "eaten", " player ", p.global_position, " mouth ", mouth_pos())
				_lm["cur"] = ""
				if _food.has(_lm["food"]):
					_drop_food(_lm["food"])
				if int(_lm["res"][key]["n"]) >= int(cfg[2]):
					_lm["i"] = set_i + 1
				_lm["st"] = "place"
				_lm["t"] = 0.0


## boss_mouth_reach: can PEOPLE reach his mouth? The host stands 3-14 m out (and on the deck) and throws
## burgers using only aims the orbit camera can give. Reports his mouth height in each pose, and per spot:
## reach_y = the highest any throw gets at the mouth's distance (best camera pitch and wind-up, no assist),
## miss = the closest any throw passes the mouth (no assist), hit = the share of real throws (aimed at the
## mouth give or take 0.4 m, assist on as in the game) that he eats.
const REACH_SETS := [["3m", 3.0], ["5m", 5.0], ["8m", 8.0], ["11m", 11.0], ["14m", 14.0], ["deck", -1.0]]
const REACH_N := 12
const REACH_POSES := ["idle", "walk", "swat_tell", "stomp_tell", "burp_tell", "grab_tell", "laugh", "lift",
	"chew", "spit", "chug", "tipped", "flop_lie", "pool_sit", "finale"]
var _lr := {"i": 0, "st": "poses", "t": 0.0, "out": {}}


func _lab_reach(dt: float) -> void:
	var p = _player(1)
	if p == null:
		return
	var to: Vector3 = p.global_position - rick.global_position
	_yaw = atan2(to.x, to.z)
	if _lr["st"] == "poses":
		var ys := {}
		for n in REACH_POSES:
			rick.pose = n
			for k in 150:
				rick.step(1.0 / 60.0)
			ys[n] = snappedf(mouth_pos().y, 0.01)
		rick.pose = "idle"
		for k in 150:
			rick.step(1.0 / 60.0)
		_lr["poses"] = ys
		_lr["st"] = "place"
		return
	var set_i: int = _lr["i"]
	if set_i >= REACH_SETS.size():
		lab_m = _lr["out"].duplicate()
		lab_m["mouth_y"] = snappedf(mouth_pos().y, 0.01)
		lab_m["poses"] = _lr["poses"]
		lab_m["cam_pitch_max"] = CamRig.PITCH_MAX
		var o: Dictionary = _lr["out"]
		var ok: bool = o["5m"]["hit"] >= 0.6 and o["8m"]["hit"] >= 0.6 and o["11m"]["hit"] >= 0.4 and o["deck"]["hit"] >= 0.4
		lab_m["result"] = "ok" if ok else "FAIL"
		lab_report()
		return
	var cfg: Array = REACH_SETS[set_i]
	var key: String = cfg[0]
	if not _lm["res"].has(key):
		_lm["res"][key] = {"n": 0}
	_lr["t"] = float(_lr["t"]) + dt
	match _lr["st"]:
		"place":
			var spot: Vector3
			if float(cfg[1]) < 0.0:
				spot = Vector3(randf_range(-4, 4), DECK_Y + 1.0, -14.5)
			else:
				var a := randf_range(-0.6, 0.6)
				var fo := _flat(mouth_pos() - rick.global_position).length()
				spot = RICK_HOME + Vector3(sin(a), 0, cos(a)) * (float(cfg[1]) + fo) + Vector3.UP
			respawn(p, spot)
			_lr["st"] = "settle"
			_lr["t"] = 0.0
		"settle":
			var tf: Vector3 = mouth_pos() - p.global_position
			game.inputs[1] = {"m": Vector2.ZERO, "a": Vector3(tf.x, 0, tf.z).normalized(), "b": 0}
			if float(_lr["t"]) > 0.5:
				var e = _spawn_food("burger", p.global_position + p.aim_flat * 0.7 + Vector3.UP * 0.1)
				_lr["food"] = e.eid
				_lr["st"] = "grab"
				_lr["t"] = 0.0
		"grab":
			game.inputs[1] = {"m": Vector2.ZERO, "a": p.aim_flat, "b": 2}
			if is_instance_valid(p.grab_target) and float(_lr["t"]) > 0.3:
				var m := mouth_pos()
				var fe = p.grab_target
				if not _lr["out"].has(key):
					_lr["out"][key] = _reach_sweep(p, fe, m)
				_lm["cur"] = key
				_lm["res"][key]["n"] = int(_lm["res"][key]["n"]) + 1
				_bot_throw(p, m + Vector3(randf_range(-1, 1), randf_range(-1, 1), randf_range(-1, 1)).normalized() * randf_range(0.0, 0.4))
				_lr["st"] = "fly"
				_lr["t"] = 0.0
			elif float(_lr["t"]) > 2.0:
				_lr["st"] = "place"
		"fly":
			game.inputs[1] = {"m": Vector2.ZERO, "a": p.aim_flat, "b": 0}
			var f = _food.get(_lr["food"])
			var fe2 = game.entities.get(_lr["food"])
			if fe2 != null:
				_lr["near"] = minf(float(_lr.get("near", 99.0)), fe2.global_position.distance_to(mouth_pos()))
			if f == null or not f["fly"] or float(_lr["t"]) > 3.0:
				if OS.get_cmdline_user_args().has("--lab-debug"):
					print(key, " got=", _lm.get("got", ""), " nearest=%.2f" % float(_lr.get("near", 99.0)), " mouth ", mouth_pos(), " food ", fe2.global_position if fe2 != null else "eaten")
				_lr["near"] = 99.0
				_lm["got"] = ""
				_lm["cur"] = ""
				if _food.has(_lr["food"]):
					_drop_food(_lr["food"])
				var r: Dictionary = _lm["res"][key]
				if int(r["n"]) >= REACH_N:
					_lr["out"][key]["hit"] = snappedf(float(r.get("mouth", 0)) / float(r["n"]), 0.01)
					_lr["i"] = set_i + 1
				_lr["st"] = "place"
				_lr["t"] = 0.0


## Every throw a camera allows (pitch every degree, wind-up every 5 %), no assist: the highest it gets at the
## mouth's distance and the closest it comes to the mouth.
func _reach_sweep(p, t, m: Vector3) -> Dictionary:
	var p0: Vector3 = t.global_position
	var save: Vector3 = p.aim
	var best_y := -99.0
	var best_miss := 1e9
	for av in _human_aims(p, 1.0):
		p.aim = av
		for ci in 21:
			var v: Vector3 = p.throw_velocity(ci * 0.05, t)
			best_miss = minf(best_miss, _closest(p0, v, m))
			best_y = maxf(best_y, _height_at(p0, v, m))
	p.aim = save
	return {"dist": snappedf(_flat(m - p0).length(), 0.1), "from_y": snappedf(p0.y, 0.01), "reach_y": snappedf(best_y, 0.01), "miss": snappedf(best_miss, 0.01)}


## The throw's height where it passes the target's distance (-99 if it comes down short).
static func _height_at(p0: Vector3, v0: Vector3, target: Vector3) -> float:
	var p := p0
	var v := v0
	var want := _flat(target - p0).length()
	for i in 200:
		v = (v + Vector3(0, -9.8, 0) * 0.02) * (1.0 - 0.15 * 0.02)
		p += v * 0.02
		if _flat(p - p0).length() >= want:
			return p.y
		if p.y < -0.5:
			break
	return -99.0


## boss_keg: the MAIN COURSE beer hose, using only aims a camera can give. The host takes keg 0's hose and
## stands at the end of its line, Rick (no attacks) stands 5-17 m away. Per distance: hit = does any camera
## pitch put the stream in his mouth, pitch = the highest such pitch (deg, 0 = level), level_y = the stream's
## height at his mouth's distance when you look level, mouth_y. Then the host sprays him 9 m away and times
## how long he takes to fall over: small = 3 players, nobody pumping (small crews self-pump at half flow),
## pumped = a bot holds {use} on the pump, crowd = 4 players and nobody pumping (the trickle).
const KEG_DISTS := [5.0, 8.0, 11.0, 14.0, 17.0]
const KEG_TIME_D := 9.0
var _lk := {"st": "setup", "t": 0.0, "i": 0, "out": {}, "spot": Vector3.ZERO, "dir": Vector3.ZERO, "rick": Vector3.ZERO}


func _lab_keg(dt: float) -> void:
	var p = _player(1)
	if OS.get_cmdline_user_args().has("--lab-debug") and Engine.get_physics_frames() % 60 == 0:
		print("keg lab ", _lk["st"], " i=", _lk["i"], " round=", round_n, " hoses=", _hoses.size(), " by=", _hose_by, " wob=", _wobble, " st=", _st)
	if p == null or _hoses.is_empty() or not is_instance_valid(_hoses[0]):
		return
	var h = _hoses[0]
	_lk["t"] = float(_lk["t"]) + dt
	if _lk["st"] != "setup":
		rick.global_position = _lk["rick"]
		var to: Vector3 = p.global_position - rick.global_position
		_yaw = atan2(to.x, to.z)
		rick.rotation.y = _yaw
	match _lk["st"]:
		"setup":
			var anchor: Vector3 = h.data["anchor"]
			var dir := _flat3(RICK_HOME - anchor).normalized()
			_lk["dir"] = dir
			_lk["spot"] = Vector3(anchor.x, 1.0, anchor.z) + dir * (HOSE_TETHER - 0.5)
			respawn(p, _lk["spot"])
			_lk["st"] = "place"
		"place":
			var dist: float = KEG_TIME_D if int(_lk["i"]) >= KEG_DISTS.size() else KEG_DISTS[int(_lk["i"])]
			var fo := _flat(mouth_pos() - rick.global_position).length()
			_lk["rick"] = Vector3(_lk["spot"].x, 0, _lk["spot"].z) + (_lk["dir"] as Vector3) * (dist + fo)
			_lk["dist"] = dist
			_lk["st"] = "settle"
			_lk["t"] = 0.0
		"settle":
			var tf: Vector3 = mouth_pos() - p.global_position
			_lt_in[1] = {"m": Vector2.ZERO, "a": _flat3(tf).normalized(), "b": 0}
			if _hose_by[0] != 1:
				_take_hose(0, p)
			if float(_lk["t"]) > 1.0 and _hose_by[0] == 1:
				if int(_lk["i"]) < KEG_DISTS.size():
					_lk["out"]["%dm" % int(_lk["dist"])] = _keg_sweep(p, h)
					_lk["i"] = int(_lk["i"]) + 1
					_lk["st"] = "place"
				else:
					_lk["st"] = "small"
					_lk["t"] = 0.0
					_wobble = 0.0
		"small", "pumped", "crowd":
			var phase: String = _lk["st"]
			var sw: Dictionary = _keg_sweep(p, h)
			var deg: float = float(sw.get("mid", 0.0))
			var tf: Vector3 = _flat3(mouth_pos() - p.global_position).normalized()
			var r := deg_to_rad(deg)
			_lt_in[1] = {"m": Vector2.ZERO, "a": (tf * cos(r) + Vector3.UP * sin(r)).normalized(), "b": 4}
			var bot = _player(900)
			if bot != null:
				if phase == "pumped":
					# The PUMP button: stand in front of the keg, aim at the button, hold {grab}.
					if _flat(bot.global_position - _pump_pos(0)).length() > 1.0:
						respawn(bot, _pump_pos(0) + Vector3.UP * 0.3)
					_lt_in[900] = _bot_pump(900, 0, bot.global_position)
					_lk["psi_max"] = maxf(float(_lk.get("psi_max", 0.0)), float(_psi[0]))
					if not _lk.has("press"):
						_lk["press"] = buttons.press(900, "m", "pump0")   # a click: "" = it works from there
				else:
					# The old pad: standing where the pump spot was and holding {use}, not aimed at it: nothing.
					var old_pad: Vector3 = KEGS[0] + Vector3(0, 0, 1.4)
					if _flat(bot.global_position - old_pad).length() > 0.6:
						respawn(bot, old_pad + Vector3.UP * 0.95)
					buttons.aim_at(900, "")
					_lt_in[900] = {"m": Vector2.ZERO, "a": Vector3(0, 0, 1), "b": 8 if fmod(float(_lk["t"]), 1.0) < 0.5 else 0}
					if _pumping[0]:
						_lk["pad_pumped"] = true
			if _st == "tipped" or float(_lk["t"]) > 40.0:
				_lk["out"][phase + "_s"] = snappedf(float(_lk["t"]), 0.1) if _st == "tipped" else -1.0
				_lk["out"][phase + "_dist"] = sw["dist"]
				_to_idle()
				_set_pose("idle")
				_wobble = 0.0
				_lk["t"] = 0.0
				if phase == "small":
					_lk["st"] = "pumped"
				elif phase == "pumped":
					_pump_t = [-9.0, -9.0]
					_psi = [0.0, 0.0]
					buttons.aim_at(900, "")
					_lt_in[900] = {}
					game.spawn("player", round_spawn(902, 3), {"peer": 902, "name": "BotC", "color": Color(0.5, 0.9, 0.6)})
					_bots.append(902)   # a 4th player: no more self-pumping, nobody on the pump
					_lk["st"] = "crowd"
				else:
					lab_m = _lk["out"].duplicate()
					var o: Dictionary = _lk["out"]
					var ok := true
					for k in ["5m", "8m", "11m", "14m"]:
						ok = ok and o[k]["hit"]
					for k in [["pumped_s", 6.0], ["small_s", 12.0], ["crowd_s", 20.0]]:
						ok = ok and float(o[k[0]]) > 0.0 and float(o[k[0]]) <= k[1]
					lab_m["button_press"] = str(_lk.get("press", "never"))
					lab_m["psi_max"] = snappedf(float(_lk.get("psi_max", 0.0)), 0.01)
					lab_m["held_ticks"] = int(buttons.stats.held)
					lab_m["old_pad_pumps"] = bool(_lk.get("pad_pumped", false))
					ok = ok and lab_m["button_press"] == "" and float(lab_m["psi_max"]) >= 0.99 and not lab_m["old_pad_pumps"]
					lab_m["result"] = "ok" if ok else "FAIL"
					lab_report()


## Every camera pitch (0 = level, down to -60) the hose can be aimed with: which ones reach his mouth.
func _keg_sweep(p, h) -> Dictionary:
	var m := mouth_pos()
	var tf: Vector3 = _flat3(m - p.global_position).normalized()
	p.aim_flat = tf
	_place_hose(p, h, 0.0)
	var hits := []
	var level_y := -99.0
	var want := _flat(m - h.global_position).length()
	for k in 61:
		var deg := -float(k)
		var up := clampf(0.75 + sin(deg_to_rad(deg)) * 1.6, 0.1, 1.8)
		var pts: Array = h.spray_points(h.global_transform, 16, 0.07, up)
		for q in pts:
			if (q as Vector3).distance_to(m) < _mouth_r() + 1.0:
				hits.append(deg)
				break
		if k == 0:
			for q in pts:
				if _flat((q as Vector3) - h.global_position).length() >= want:
					level_y = (q as Vector3).y
					break
	var out := {"hit": not hits.is_empty(), "mouth_y": snappedf(m.y, 0.01), "level_y": snappedf(level_y, 0.01),
		"dist": snappedf(want, 0.1)}
	if not hits.is_empty():
		out["pitch"] = hits[0]
		out["mid"] = (float(hits[0]) + float(hits[hits.size() - 1])) * 0.5
	return out


## boss_tells: every attack fires at bots standing still in its red mark (must be hit), bots that walk out
## when the tell starts (must be safe) and a bot outside the mark (must be safe). Reports each tell's length.
var _lt := {"i": 0, "st": "setup", "t": 0.0, "res": {}, "hits": {}, "role": {}}
var _lt_in := {}
const LT_ATTACKS := ["swat", "burp", "stomp", "grab", "flop", "cannon"]


func _lab_t_hit(pid: int, _how: String) -> void:
	_lt["hits"][pid] = true


func _lab_tells(dt: float) -> void:
	_lt["t"] = float(_lt["t"]) + dt
	var i: int = _lt["i"]
	var ids := [900, 901, 902, 903, 904]
	if i >= LT_ATTACKS.size():
		var ok := true
		for k in _lt["res"]:
			var r: Dictionary = _lt["res"][k]
			ok = ok and r["still_hit"] == r["still"] and r["walk_hit"] == 0 and r["out_hit"] == 0
		lab_m = _lt["res"].duplicate()
		lab_m["result"] = "ok" if ok else "FAIL"
		lab_report()
		return
	var id: String = LT_ATTACKS[i]
	match _lt["st"]:
		"setup":
			_attacks_on = false
			_cool = 99.0
			_cannon_done = false
			_wave = {}
			if _held_pid != 0:
				_drop_held(false)
			_st = "idle"
			_down.clear()
			_lab_reset_rick()
			var spots := _lt_spots(id)
			for k in ids.size():
				var p = _player(ids[k])
				if p != null:
					p.knocked = 0.0
					respawn(p, rick.global_position + spots[k][0] + Vector3.UP)
					_lt["role"][ids[k]] = spots[k][1]
			var host = _player(1)
			if host != null:
				respawn(host, Vector3(-18, 1, 15))
			_lt_in.clear()
			_lt["hits"] = {}
			_lt["st"] = "wait"
			_lt["t"] = 0.0
		"wait":
			if float(_lt["t"]) > 0.8:
				_lab_fire(id)
				_lt["T"] = float(_atk.get("T", 0.0))
				_lt["c"] = _atk.get("c", rick.global_position)
				_lt["st"] = "tell"
				_lt["t"] = 0.0
		"tell":
			if id == "cannon":
				for pid in ids:
					if _lt["role"][pid] == "walk" and not _wave.is_empty():
						var gap := _flat(_player(pid).global_position - POOL).length() - float(_wave["r"])
						_lt_in[pid] = {"m": Vector2.ZERO, "b": 1 if gap > 0.0 and gap < 1.0 else 0}
			elif float(_lt["t"]) > 0.2:
				for pid in ids:
					if _lt["role"][pid] == "walk":
						var p = _player(pid)
						var dir: Vector3 = _lt_walk_dir(id, p.global_position)
						_lt_in[pid] = {"m": Vector2(dir.x, dir.z), "a": dir, "b": 16}
			if float(_lt["t"]) > float(_lt["T"]) + _lt_after(id):
				var r := {"tell": snappedf(float(_lt["T"]), 0.01), "still": 0, "still_hit": 0, "walk_hit": 0, "out_hit": 0}
				for pid in ids:
					var role: String = _lt["role"][pid]
					var hit: bool = _lt["hits"].has(pid)
					if role == "still":
						r["still"] += 1
						r["still_hit"] += 1 if hit else 0
					elif role == "walk":
						r["walk_hit"] += 1 if hit else 0
					else:
						r["out_hit"] += 1 if hit else 0
				_lt["res"][id] = r
				_lt["i"] = i + 1
				_lt["st"] = "setup"
				_lt_in.clear()


func _lab_reset_rick() -> void:
	rick.global_position = RICK_HOME
	_yaw = 0.0
	rick.rotation.y = 0.0


func _lab_fire(id: String) -> void:
	if id == "cannon":
		_start("cannon", _player(900))
		_atk["T"] = 0.0
		return
	if id == "flop":
		_yaw = 0.0
	_start(id, _player(900))


func _lt_after(id: String) -> float:
	return 9.0 if id == "cannon" else (4.0 if id == "flop" else 1.5)


## Walkers leave sideways (wedges, rects) or straight out (circles).
func _lt_walk_dir(id: String, pos: Vector3) -> Vector3:
	if id in ["stomp", "grab", "double"]:
		var r: Vector3 = _flat3(pos - (_lt["c"] as Vector3))
		return r.normalized() if r.length() > 0.1 else Vector3(1, 0, 0)
	var off: Vector3 = pos - rick.global_position
	return Vector3(1, 0, 0) * (1.0 if off.x >= 0.0 else -1.0)


## Where the five lab bots stand for each attack (relative to Rick, who faces +Z): [offset, role].
func _lt_spots(id: String) -> Array:
	match id:
		"swat":
			return [[Vector3(0, 0, 4.0), "still"], [Vector3(1.2, 0, 5.5), "still"], [Vector3(-1.8, 0, 3.8), "walk"],
				[Vector3(2.2, 0, 4.5), "walk"], [Vector3(0, 0, -5.0), "out"]]
		"burp":
			return [[Vector3(0, 0, 6.0), "still"], [Vector3(0.8, 0, 10.0), "still"], [Vector3(-1.5, 0, 5.0), "walk"],
				[Vector3(1.6, 0, 7.0), "walk"], [Vector3(9.0, 0, 6.0), "out"]]
		"stomp":
			return [[Vector3(0, 0, 4.0), "still"], [Vector3(1.0, 0, 4.6), "still"], [Vector3(-1.3, 0, 4.0), "walk"],
				[Vector3(1.2, 0, 3.0), "walk"], [Vector3(-4.8, 0, 4.0), "out"]]
		"grab":
			return [[Vector3(0, 0, 4.0), "still"], [Vector3(-1.0, 0, 4.2), "walk"], [Vector3(1.0, 0, 3.6), "walk"],
				[Vector3(3.5, 0, 4.0), "out"], [Vector3(-3.5, 0, 6.0), "out"]]
		"flop":
			return [[Vector3(0, 0, 5.0), "still"], [Vector3(0.6, 0, 9.0), "still"], [Vector3(-0.8, 0, 6.0), "walk"],
				[Vector3(0.9, 0, 7.5), "walk"], [Vector3(5.0, 0, 6.0), "out"]]
		"cannon":
			var o := POOL - RICK_HOME
			return [[o + Vector3(-8.0, 0, 0), "still"], [o + Vector3(-4.0, 0, 6.5), "still"], [o + Vector3(-6.0, 0, 4.0), "walk"],
				[o + Vector3(0, 0, 7.0), "walk"], [Vector3(-16.0, 0, -6.0), "out"]]
	return []


# ================================================================== MAIN COURSE: walking, stomp, grab & snack, kegs

## Course 2+: stagger toward the target (drunk: a hiccup hop now and then). Returns true while walking.
func _idle_move(dt: float, tp) -> bool:
	if _course_i() == 0:
		return false
	_hic_t -= dt
	if _hic_t <= 0.0:
		_hic_t = randf_range(5.0, 7.0)
		_fx_all("_c_hop", [0.7])
		_voice("hiccup")
	var to: Vector3 = _flat3(tp.global_position - rick.global_position)
	if to.length() < 4.5:
		return false
	_walk_to(tp.global_position, WALK_SPEED[_course_i()] * dt)
	return true


func _walk_to(goal: Vector3, step: float) -> void:
	var to: Vector3 = _flat3(goal - rick.global_position)
	var np: Vector3 = rick.global_position + to.limit_length(step)
	# Stay in the yard, off the deck, and out of the grill.
	np.x = clampf(np.x, -HALF.x + 3.0, HALF.x - 3.0)
	np.z = clampf(np.z, DECK_HI.y + 2.0, HALF.y - 3.0)
	var g := GRILL
	var hx := GRILL_SIZE.x * 0.5 + 1.6
	var hz := GRILL_SIZE.z * 0.5 + 1.6
	if absf(np.x - g.x) < hx and absf(np.z - g.z) < hz:
		if hx - absf(np.x - g.x) < hz - absf(np.z - g.z):
			np.x = g.x + signf(np.x - g.x + 0.001) * hx
		else:
			np.z = g.z + signf(np.z - g.z + 0.001) * hz
	np.y = 0.0
	rick.global_position = np


func _attack_options_more(o: Array, tp, d: float, _ang: float) -> void:
	var c := _course_i()
	if c >= 1:
		if d < 6.0:
			o.append_array(["stomp", "stomp"])
		if d < 7.0 and _snack_cd <= 0.0 and tp.global_position.y < 2.0:
			o.append("grab")
	if c >= 1 and _chug_wanted():
		o.clear()
		o.append("chug")
	_attack_options_m4(o, tp, d, _ang)


func _start_more(id: String, tp, T: float) -> void:
	match id:
		"stomp":
			_face(tp.global_position)
			var c: Vector3 = _flat3(tp.global_position)
			_atk["c"] = c
			_set_state("tell", "stomp_tell", true)
			_add_decal("circle", c, 0.0, STOMP_R, 0.0, T)
			_voice("stomp")
		"grab":
			_face(tp.global_position)
			var c: Vector3 = _flat3(tp.global_position)
			_atk["c"] = c
			_set_state("tell", "grab_tell", true)
			_add_decal("hand", c, 0.0, GRAB_R, 0.0, T)
			_voice("grab")
		"chug":
			_set_state("chug_walk", "walk")
			_atk["keg"] = _nearest_keg()
			if not _seen.has("chug"):
				_seen["chug"] = true
				game.announce(CALLOUT["chug"])
		_:
			_start_m4(id, tp, T)


func _tell_more(id: String, dt: float) -> void:
	if id == "grab":
		# Lean in so the hand comes down on the shadow.
		var c: Vector3 = _atk["c"]
		if _flat(c - rick.global_position).length() > 3.5:
			_walk_to(c, 3.0 * dt)
	elif id == "stomp":
		var c: Vector3 = _atk["c"]
		if _flat(c - rick.global_position).length() > 3.0:
			_walk_to(c, 2.5 * dt)


func _hit_more(id: String) -> void:
	match id:
		"stomp":
			_stomp_at(_atk["c"])
		"grab":
			var c: Vector3 = _atk["c"]
			var best = null
			var bd := GRAB_R + 0.5
			for p in players():
				if not _hittable(p) or _down.has(p.peer_id) or p.global_position.y > 2.6:
					continue
				var d := _flat(p.global_position - c).length()
				if d < bd:
					bd = d
					best = p
			if best != null:
				_grab_player(best)
			else:
				_set_state("recover", "idle")
				_atk["rec"] = 0.5
		_:
			_hit_m4(id)


func _stomp_at(c: Vector3) -> void:
	_set_pose("stomp")
	_voice("thud", c + Vector3.UP * 0.5)
	_shake(0.35, c)
	game.fx("poof", c + Vector3.UP * 0.3, 1.5)
	for p in players():
		if not _hittable(p):
			continue
		var off := _flat(p.global_position - c)
		var d := off.length()
		if d < STOMP_R + 0.3 and p.global_position.y < c.y + 2.0:
			down_player(p, "stomp")
		elif d < 5.0 and p.global_position.y < c.y + 2.0:
			var dir := off.normalized() if d > 0.05 else Vector2(1, 0)
			p.knock(0.3)
			p.linear_velocity = Vector3(dir.x, 0, dir.y) * 4.0 + Vector3.UP * 1.5


# ------------------------------------------------------------------ Grab & Snack

func _grab_player(p) -> void:
	_held_pid = p.peer_id
	_down.erase(p.peer_id)
	if Net.lab == "boss_tells":
		_lab_t_hit(p.peer_id, "grab")
	_hold = {"t": 0.0, "T": LIFT_T, "hits": 0, "wr": 0}
	_rescuers.clear()
	_freeze(p, true)
	_set_state("lift", "lift", true)
	_voice("grab")
	game.announce("GRABBED: %s" % pname_of(p.peer_id).to_upper())
	grabbed[p.peer_id] = grabbed.get(p.peer_id, 0) + 1


func _freeze(p, on: bool) -> void:
	if on:
		p.knock(0.5)
		p.freeze_mode = RigidBody3D.FREEZE_MODE_KINEMATIC
		p.freeze = true
	else:
		p.freeze = false
		p.linear_velocity = Vector3.ZERO
		p.last_v = Vector3.ZERO


func _tick_lift(dt: float) -> void:
	var p = _player(_held_pid)
	if p == null:
		_held_pid = 0
		_to_idle()
		return
	var b: int = game.inputs.get(_held_pid, {}).get("b", 0)
	if (b & 1) and not (int(_prev_b.get(_held_pid, 0)) & 1) and int(_hold["wr"]) < 16:
		_hold["wr"] = int(_hold["wr"]) + 1
		_hold["T"] = float(_hold["T"]) + 0.15   # each wriggle slows the lift
	_hold["t"] = float(_hold["t"]) + dt
	p.knock(0.3)
	var k := clampf(float(_hold["t"]) / float(_hold["T"]), 0.0, 1.0)
	var hand: Vector3 = rick.hand_world()
	var at := hand.lerp(mouth_pos() + rick.forward() * 0.8, smoothstep(0.75, 1.0, k))
	p.global_position = at + Vector3.UP * 0.1 + Vector3(sin(_now * 17.0), 0, cos(_now * 13.0)) * 0.08 * float(_hold["wr"] > 0)
	if OS.get_cmdline_user_args().has("--lab-debug") and Engine.get_physics_frames() % 20 == 0:
		print("lift k=%.2f hand=%s mouth=%s p=%s rick=%s" % [k, hand, mouth_pos(), p.global_position, rick.global_position])
	if int(_hold["hits"]) >= RESCUE_HITS:
		_drop_held(true)
	elif k >= 1.0:
		_swallow(p, 0)


func _drop_held(rescued: bool) -> void:
	var p = _player(_held_pid)
	_held_pid = 0
	if p != null:
		_freeze(p, false)
		p.global_position += rick.forward() * 1.5
		p.knock(1.0)
		if rescued:
			game.announce("SAVED: %s" % pname_of(p.peer_id).to_upper())
			for r in _rescuers:
				if r != 0:
					rescues[r] = rescues.get(r, 0) + 1
	_rescuers.clear()
	_voice("whoa")
	_set_state("recover", "idle")
	_atk = {"rec": 0.8}


## In he goes: 2 s of chewing (muffled screaming), then BLEGH, spat across the yard and DOWN.
func _swallow(p, by: int) -> void:
	if _held_pid == p.peer_id:
		_held_pid = 0
	if _eaten_pid != 0:
		return
	_eaten_pid = p.peer_id
	_freeze(p, true)
	_down.erase(p.peer_id)
	_snack_cd = 6.0
	_snack_t[p.peer_id] = _now
	eaten[p.peer_id] = eaten.get(p.peer_id, 0) + 1
	_damage(by, SNACK_DMG)
	if by != 0:
		fed_friend[by] = fed_friend.get(by, 0) + 1
		game.announce("%s FED %s TO RICK  +%d" % [pname_of(by).to_upper(), pname_of(p.peer_id).to_upper(), int(SNACK_DMG)])
	else:
		game.announce("EATEN: %s" % pname_of(p.peer_id).to_upper())
	_clear_decals()
	_set_state("chew", "chew", true)
	_voice("chew")
	if Net.lab == "boss_snack":
		_ls_event("eaten", p.peer_id)


func _tick_chew(_dt: float) -> void:
	var p = _player(_eaten_pid)
	if p == null:
		_eaten_pid = 0
		_to_idle()
		return
	p.knock(0.3)
	p.global_position = mouth_pos() - rick.forward() * 0.6
	if _st_t >= CHEW_T:
		_spit(p)


func _spit(p) -> void:
	_eaten_pid = 0
	_set_state("recover", "spit", true)
	_atk = {"rec": 1.0}
	_voice("blegh")
	_freeze(p, false)
	var p0 := mouth_pos() + rick.forward() * 1.2
	var dir := rick.forward().rotated(Vector3.UP, randf_range(-0.6, 0.6))
	var land := rick.global_position + dir * randf_range(15.0, 20.0)
	land.x = clampf(land.x, -HALF.x + 2.0, HALF.x - 2.0)
	land.z = clampf(land.z, -HALF.y + 5.0, HALF.y - 2.0)
	land.y = 0.9
	var tf := 1.5
	p.global_position = p0
	p.linear_velocity = (land - p0 - Vector3(0, -4.9, 0) * tf * tf) / tf
	p.last_v = p.linear_velocity
	p.knock(tf + 0.3)
	_spat[p.peer_id] = _now
	game.fx("splat", p0, 1.4)


## Spat-out players go DOWN when they land.
func _tick_spat() -> void:
	for pid in _spat.keys():
		var p = _player(pid)
		if p == null:
			_spat.erase(pid)
			continue
		var age := _now - float(_spat[pid])
		if age > 0.5 and (p.global_position.y < 1.4 and absf(p.linear_velocity.y) < 2.0 or age > 3.0):
			_spat.erase(pid)
			down_player(p, "spat")
			if Net.lab == "boss_snack":
				_ls_event("landed", pid)


## A player thrown into the mouth: the human snack.
func _check_snacks() -> void:
	var m := mouth_pos()
	var r := _mouth_r() + 0.5
	for p in players():
		var pid: int = p.peer_id
		var pos: Vector3 = p.global_position
		var prev: Vector3 = _pprev.get(pid, pos)
		_pprev[pid] = pos
		if pid == _held_pid or pid == _eaten_pid or _spat.has(pid) or p.freeze:
			continue
		var carried := int(p.get_meta("grabbers", 0)) > 0
		if carried:
			_carried[pid] = true
			continue
		if _carried.has(pid):
			_carried.erase(pid)
			if p.linear_velocity.length() > 5.0 and _assist_on:
				_assist(p, m, ASSIST_R + 0.7)   # thrown friends get the same nudge (they're big and slow)
		if p.linear_velocity.length() < 4.0:
			continue
		if _now - float(_snack_t.get(pid, -99.0)) < SNACK_CAP:
			continue
		if _seg_dist(prev, pos, m) < r:
			var by: int = int(p.get_meta("last_toucher", 0))
			if by == pid:
				by = 0
			if _st == "lift":
				_drop_held(false)
			_swallow(p, by)
			return


# ------------------------------------------------------------------ kegs, beer, WOBBLE, tipping over

func _spawn_hoses() -> void:
	_despawn_hoses()
	_jobs.clear()
	for i in KEGS.size():
		var k: Vector3 = KEGS[i]
		var h = game.spawn("prop", Transform3D(Basis(Vector3.UP, PI if k.x < 0 else 0.0), _hose_home(i)), {"parts": [
			{"shape": "cyl", "radius": 0.12, "height": 0.8, "rot": Vector3(90, 0, 0), "color": Color(0.85, 0.65, 0.2)},
			{"shape": "cyl", "radius": 0.08, "height": 0.25, "rot": Vector3(90, 0, 0), "offset": Vector3(0, 0, -0.5), "color": Color(0.7, 0.7, 0.72)},
		], "mass": 6.0, "fragility": 0.0, "tool": "hose", "anchor": k + Vector3(0, 1.5, 0), "label_h": 0.5, "nograb": true,
			"name": "Beer Hose", "beer": true})
		h.set_meta("keg", i)
		_hoses.append(h)
	_hose_by = [0, 0]


func _despawn_hoses() -> void:
	for h in _hoses:
		if is_instance_valid(h):
			game.despawn(h.eid)
	_hoses.clear()
	_hose_by = [0, 0]


func _hose_home(i: int) -> Vector3:
	var k: Vector3 = KEGS[i]
	return k + Vector3(0, 1.0, 0) + Vector3(signf(-k.x) * 0.9, 0, 0.5)


## Where a body stands to work keg i's PUMP button (in front of the barrel).
func _pump_pos(i: int) -> Vector3:
	var at: Vector3 = buttons.spot_for("m|pump%d" % i, 1.1)
	return at if at.is_finite() else KEGS[i] + Vector3(0, 0.95, 1.65)


func _nearest_keg() -> int:
	var r := rick.global_position
	return 0 if r.distance_to(KEGS[0]) < r.distance_to(KEGS[1]) else 1


func _kegs_manned() -> bool:
	return _hose_by[0] != 0 or _hose_by[1] != 0 or _pumping[0] or _pumping[1]


func _chug_wanted() -> bool:
	return _hoses.size() > 0 and _chug_cd <= 0.0 and _unmanned_t > 6.0 and awake < total * 0.9


func _tick_kegs(dt: float) -> void:
	_chug_cd -= dt
	_snack_cd -= dt
	if _hoses.is_empty():
		return
	for i in 2:
		_pumping[i] = _now - float(_pump_t[i]) < 0.1
		_psi[i] = minf(1.0, float(_psi[i]) + dt / PSI_UP) if _pumping[i] else maxf(0.0, float(_psi[i]) - dt / PSI_DOWN)
	var self_pump := _crew_n() <= 3
	for p in players():
		var pid: int = p.peer_id
		var b: int = game.inputs.get(pid, {}).get("b", 0)
		var pressed: int = b & ~int(_prev_b.get(pid, 0))
		var hi := _hose_by.find(pid)
		var busy: bool = p.knocked > 0.0 or _down.has(pid) or pid == _held_pid or pid == _eaten_pid or p.vehicle != null
		if hi >= 0:
			if busy or (pressed & 8) or p.grab_target != null:
				_drop_hose(hi)
			else:
				p.slap_cd = maxf(p.slap_cd, 0.15)   # {slap} sprays now
			continue
		if busy:
			continue
		for i in 2:
			if (pressed & 2) and _hose_by[i] == 0 and p.grab_target == null and i < _hoses.size() \
					and is_instance_valid(_hoses[i]) and _hoses[i].global_position.distance_to(p.global_position) < 2.3:
				_take_hose(i, p)
	for i in _hoses.size():
		var h = _hoses[i]
		if not is_instance_valid(h):
			continue
		var pid: int = _hose_by[i]
		var p = _player(pid) if pid != 0 else null
		if p == null:
			if pid != 0:
				_drop_hose(i)
			h.state = 0
			continue
		# The hose line holds you back past the tether.
		var anchor: Vector3 = h.data["anchor"]
		var off: Vector3 = _flat3(p.global_position - anchor)
		if off.length() > HOSE_TETHER:
			p.apply_central_force(-off.normalized() * (off.length() - HOSE_TETHER) * 1800.0)
		var b: int = game.inputs.get(pid, {}).get("b", 0)
		var flow := maxf(float(_psi[i]), SELF_PUMP if self_pump else TRICKLE)
		var spraying: bool = (b & 4) != 0 and flow > 0.0
		_place_hose(p, h, sin(_now * 5.0 + pid) * 0.1 if spraying else 0.0)
		if spraying:
			_spray(p, h, flow, dt)
		h.state = (1 + int(float(h.get_meta("spray_up", 0.75)) * 40.0)) if spraying else 0
	if _kegs_manned():
		_unmanned_t = 0.0
	else:
		_unmanned_t += dt
	if _wobble >= 0.999 and _st not in ["tipped", "cannon_air", "cannon_run", "finale_walk"]:
		_tip_over()
	elif _st != "tipped":
		_wobble = maxf(0.0, _wobble - WOBBLE_DECAY * dt)


## The kegs' PUMP buttons (scripts/world_buttons.gd): hold {grab} on one to pump it. A click alone is one
## stroke; keep holding and the pressure (the LED) climbs to FULL BLAST in PSI_UP seconds.
func on_button(pid: int, bid: String) -> void:
	on_hold(pid, bid, 1.0 / 60.0)


func on_hold(pid: int, bid: String, dt: float) -> void:
	if not bid.begins_with("pump"):
		return
	var i := int(bid.substr(4))
	var p = _player(pid)
	if p == null or _hoses.is_empty() or p.knocked > 0.0 or _down.has(pid) or pid == _held_pid or pid == _eaten_pid:
		return
	if _hose_by.has(pid):
		return   # (you can't hold the hose and pump at once)
	_pump_t[i] = _now
	pumped[pid] = pumped.get(pid, 0.0) + dt


func button_enabled(_pid: int, bid: String) -> bool:
	return not bid.begins_with("pump") or not _hoses.is_empty()


## Client: the PUMP buttons light during the courses with beer hoses out.
func button_lit(bid: String) -> bool:
	return not bid.begins_with("pump") or bool(_cl.get("kg", false))


## Client: the pressure LED on each keg.
func led_text(lid: String):
	if not lid.begins_with("psi"):
		return null
	var i := int(lid.substr(3))
	if not bool(_cl.get("kg", false)):
		return ["OFF", Color(0.45, 0.45, 0.45)]
	var pr: Array = _cl.get("pr", [0.0, 0.0])
	var v := float(pr[i]) if i < pr.size() else 0.0
	if v >= 0.95:
		return ["FULL", Color(0.4, 1.0, 0.35)]
	if v > 0.02:
		return ["PSI %d" % roundi(v * 100.0), Color(1.0, 0.8, 0.25)]
	return ["PUMP", Color(1.0, 0.45, 0.2) if fmod(_cl_t, 1.0) < 0.6 else Color(0.5, 0.25, 0.1)]


func _take_hose(i: int, p) -> void:
	var h = _hoses[i]
	_hose_by[i] = p.peer_id
	h.freeze_mode = RigidBody3D.FREEZE_MODE_KINEMATIC
	h.freeze = true
	h.collision_layer = 0
	h.collision_mask = 0
	_place_hose(p, h, 0.0)


func _drop_hose(i: int) -> void:
	_hose_by[i] = 0
	if i >= _hoses.size() or not is_instance_valid(_hoses[i]):
		return
	var h = _hoses[i]
	h.state = 0
	h.global_transform = Transform3D(h.global_basis, _hose_home(i))


func _place_hose(p, h, wobble: float) -> void:
	var flat: Vector3 = p.aim_flat if p.aim_flat.length() > 0.01 else p.facing
	flat = flat.rotated(Vector3.UP, wobble)
	h.global_transform = Transform3D(Basis.looking_at(flat, Vector3.UP), p.global_position + flat * 0.55 + Vector3.UP * 0.1)


func _spray(p, h, flow: float, dt: float) -> void:
	var up := clampf(0.75 + float(p.aim.y) * 1.6, 0.1, 1.8)
	h.set_meta("spray_up", up)
	var pts: Array = h.spray_points(h.global_transform, 16, 0.07, up)
	var m := mouth_pos()
	var head: Vector3 = rick.head_world()
	var in_mouth := false
	var on_face := false
	for q in pts:
		var v: Vector3 = q
		if v.distance_to(m) < _mouth_r() + 1.0:
			in_mouth = true
		elif v.distance_to(head) < HEAD_R + 0.5:
			on_face = true
	if in_mouth:
		var add := WOBBLE_RATE * flow * dt * (1.5 if _wide() else 1.0)
		_wobble = minf(1.0, _wobble + add)
		poured[p.peer_id] = poured.get(p.peer_id, 0.0) + add
	if (in_mouth or on_face) and _st == "chug":
		_end_chug(true)
	# Beer shoves people it hits (a little).
	for q2 in pts:
		for o in players():
			if o != p and (o.global_position + Vector3.UP * 0.3).distance_to(q2) < 0.7:
				o.apply_central_force(_flat3(q2 - p.global_position).normalized() * 1400.0)


func _tip_over() -> void:
	if _held_pid != 0:
		_drop_held(true)
	_clear_decals()
	_set_state("tipped", "tipped", true)
	_voice("whoa")
	_shake(0.5, rick.global_position)
	_sound("impact_heavy", rick.global_position, 2.0, 0.6)
	_sound("boom", rick.global_position, 1.0, 0.6)
	tips += 1
	if not _seen.has("tipped"):
		_seen["tipped"] = true
		game.announce("TIPPED OVER!", true)


func _tick_tipped(_dt: float) -> void:
	_wobble = 1.0 - _st_t / TIPPED_T
	if _st_t >= TIPPED_T:
		_wobble = 0.0
		_to_idle()


## Face slaps while he's on his butt.
func _tick_face_slaps() -> void:
	if _st != "tipped":
		return
	var m := mouth_pos()
	for p in players():
		var pid: int = p.peer_id
		var b: int = game.inputs.get(pid, {}).get("b", 0)
		if (b & 4) and not (int(_prev_b.get(pid, 0)) & 4) and p.grab_target == null and p.knocked <= 0.0 \
				and (p.global_position + Vector3.UP * 0.5).distance_to(m) < 3.2:
			_damage(pid, FACE_SLAP)
			face_slaps[pid] = face_slaps.get(pid, 0) + 1
			game.fx("splat", m, 0.5)
			_sound("slap", m, 1.5, 0.8)
			_fx_all("_c_jiggle", [0.4])


func _tick_chug(dt: float) -> void:
	var i: int = _atk.get("keg", 0)
	var k: Vector3 = KEGS[i]
	if _st == "chug_walk":
		var goal := k + _flat3(rick.global_position - k).normalized() * 3.2
		_face(k)
		_walk_to(goal, WALK_SPEED[_course_i()] * 1.3 * dt)
		if _flat(rick.global_position - goal).length() < 0.5 or _st_t > 8.0:
			_set_state("chug", "chug", true)
			_voice("chug")
		return
	_face(k)
	awake = minf(total, awake + CHUG_HEAL * dt)
	chugged += CHUG_HEAL * dt
	if _st_t > CHUG_MAX:
		_end_chug(false)


func _end_chug(stopped: bool) -> void:
	_chug_cd = 15.0
	_unmanned_t = 0.0
	if stopped:
		_voice("whoa")
	_to_idle()


func _clear_decals() -> void:
	_decals = _decals.filter(func(d): return d["k"] == "land")
	_fx_all("_c_clear", [])


func _shake(amount: float, at: Vector3) -> void:
	_fx_all("_c_shake", [amount, at])


## boss_snack: A) Rick grabs a bot, two bots feed his face, he drops it before the lift ends.
## B) nobody helps: eaten, spat out, lands inside the fence, DOWN. C) a bot throws another bot into the
## mouth: 12 damage and a "Fed a Friend" tally.
var _ls := {"case": "A", "st": "setup", "t": 0.0, "res": {}, "ev": {}, "tries": 0}


func _ls_event(kind: String, pid: int) -> void:
	_ls["ev"][kind] = pid
	if kind == "landed":
		var p = _player(pid)
		if p != null:
			_ls["ev"]["land_pos"] = p.global_position


func _lab_snack(dt: float) -> void:
	_ls["t"] = float(_ls["t"]) + dt
	var cs: String = _ls["case"]
	var v = _player(900)
	var f1 = _player(901)
	var f2 = _player(902)
	if cs == "done":
		var r: Dictionary = _ls["res"]
		var ok: bool = r.get("A_rescued", false) and r.get("B_eaten", false) and r.get("B_inside", false) and r.get("B_down", false) \
			and r.get("C_fed", false) and absf(float(r.get("C_dmg", 0.0)) - SNACK_DMG) < 0.6
		lab_m = r.duplicate()
		lab_m["result"] = "ok" if ok else "FAIL"
		lab_report()
		return
	match str(_ls["st"]):
		"setup":
			_attacks_on = false
			_cool = 99.0
			_st = "idle"
			_down.clear()
			_spat.clear()
			_snack_t.clear()
			_snack_cd = 0.0
			_lab_reset_rick()
			_lt_in.clear()
			_ls["ev"] = {}
			for k in 4:
				var q = _player(900 + k)
				if q != null:
					q.knocked = 0.0
					q.freeze = false
			respawn(v, RICK_HOME + Vector3(0, 1, 4.0))
			respawn(f1, RICK_HOME + Vector3(-2.5, 1, 8.5))
			respawn(f2, RICK_HOME + Vector3(2.5, 1, 8.5))
			respawn(_player(903), Vector3(-15, 1, 14))
			if cs == "C":
				respawn(f2, RICK_HOME + Vector3(0.0, 1, 7.0))
				respawn(f1, RICK_HOME + Vector3(0.0, 1, 8.2))
				respawn(v, Vector3(15, 1, 14))
			_ls["st"] = "go"
			_ls["t"] = 0.0
			_ls["aw0"] = awake
		"go":
			if cs in ["A", "B"]:
				if float(_ls["t"]) > 0.6 and _st == "idle" and not _ls.has("fired"):
					_ls["fired"] = true
					_start("grab", v)
				if cs == "A" and _st == "lift":
					for f in [f1, f2]:
						_lab_feed(f)
				if cs == "A" and _ls.has("fired") and _st != "tell" and _held_pid == 0 and float(_ls["t"]) > 2.5:
					_ls["res"]["A_rescued"] = not _ls["ev"].has("eaten") and grabbed.get(900, 0) >= 1
					_ls["res"]["A_lift_t"] = snappedf(float(_hold.get("t", 0.0)), 0.1)
					_ls_next("B")
				elif cs == "B" and _ls["ev"].has("landed"):
					var lp: Vector3 = _ls["ev"]["land_pos"]
					_ls["res"]["B_eaten"] = true
					_ls["res"]["B_inside"] = absf(lp.x) < HALF.x and absf(lp.z) < HALF.y
					_ls["res"]["B_down"] = _down.has(900)
					_ls["res"]["B_land"] = [snappedf(lp.x, 0.1), snappedf(lp.z, 0.1)]
					_ls_next("C")
				elif float(_ls["t"]) > 15.0:
					_ls["res"][cs + "_timeout"] = true
					_ls_next("B" if cs == "A" else "C")
			else:
				# f1 picks up f2 and throws them at the mouth.
				_ls["res"]["C_closest"] = snappedf(minf(float(_ls["res"].get("C_closest", 99.0)), f2.global_position.distance_to(mouth_pos())), 0.1)
				if OS.get_cmdline_user_args().has("--lab-debug") and Engine.get_physics_frames() % 6 == 0:
					print("C t=%.2f f2=%s v=%s f1=%s mouth=%s held=%s" % [_ls["t"], f2.global_position, f2.linear_velocity, f1.global_position, mouth_pos(), f1.grab_target == f2])
				if f1.grab_target == f2:
					if float(_ls["t"]) > 1.0:
						_lt_in[901] = {"m": Vector2.ZERO, "a": Vector3(0, 0, -1), "b": 0}
						_bot_throw(f1, mouth_pos())
						_ls["tries"] = int(_ls["tries"]) + 1
						_ls["t"] = -1.5
				elif float(_ls["t"]) >= 0.0:
					var to: Vector3 = f2.global_position - f1.global_position
					_lt_in[901] = {"m": Vector2.ZERO, "a": _flat3(to).normalized(), "b": 2}
				if _ls["ev"].has("eaten"):
					_ls["res"]["C_fed"] = fed_friend.get(901, 0) >= 1
					_ls["res"]["C_dmg"] = snappedf(float(_ls["aw0"]) - awake, 0.1)
					_ls["res"]["C_tries"] = _ls["tries"]
					_ls_next("done")
				elif int(_ls["tries"]) >= 6 or float(_ls["t"]) > 20.0:
					_ls["res"]["C_tries"] = _ls["tries"]
					_ls_next("done")
				elif float(_ls["t"]) > 0.0 and f1.grab_target == null and _flat(f2.global_position - RICK_HOME).length() > 7.0:
					respawn(f2, RICK_HOME + Vector3(0.0, 1, 7.0))
					respawn(f1, RICK_HOME + Vector3(0.0, 1, 8.2))


func _ls_next(c: String) -> void:
	_ls["case"] = c
	_ls["st"] = "setup"
	_ls["t"] = 0.0
	_ls.erase("fired")
	if _held_pid != 0:
		_drop_held(false)
	var e = _player(_eaten_pid)
	if e != null:
		_spit(e)


## A lab feeder: a burger appears in its hands, then it throws it at his face.
func _lab_feed(f) -> void:
	if f == null:
		return
	var held = f.grab_target if is_instance_valid(f.grab_target) else null
	var to: Vector3 = mouth_pos() - f.global_position
	if held == null:
		if not f.has_meta("lab_cd") or _now - float(f.get_meta("lab_cd")) > 0.6:
			f.set_meta("lab_cd", _now)
			_spawn_food("burger", f.global_position + _flat3(to).normalized() * 0.7 + Vector3.UP * 0.1)
		_lt_in[f.peer_id] = {"m": Vector2.ZERO, "a": _flat3(to).normalized(), "b": 2}
	elif _now - float(f.get_meta("lab_cd", 0.0)) > 0.35:
		_bot_throw(f, mouth_pos() + Vector3(randf_range(-0.3, 0.3), randf_range(-0.3, 0.3), 0))
		_lt_in[f.peer_id] = {"m": Vector2.ZERO, "a": _flat3(to).normalized(), "b": 0}


# ================================================================== DESSERT: belly flop, cannonball, double stomp, the cake

func _attack_options_m4(o: Array, _tp, d: float, ang: float) -> void:
	if _course_i() < 2:
		return
	if d < 10.0 and ang < 40.0:
		o.append_array(["flop", "flop"])
	if _crew_n() >= 7 and d < 7.0:
		o.append("double")
	if not _cannon_done and round_time - round_left > CANNON_AT * round_time / COURSE_TIME[2]:
		o.clear()
		o.append("cannon")


func _start_m4(id: String, tp, T: float) -> void:
	match id:
		"flop":
			_face(tp.global_position)
			_atk["yaw"] = _yaw
			var f := rick.forward()
			_atk["c"] = rick.global_position + f * (FLOP_L * 0.5 + 0.8)
			_set_state("tell", "flop_tell", true)
			_add_decal("rect", _atk["c"], _yaw, FLOP_W, FLOP_L, T)
			_voice("whoa")
		"double":
			_face(tp.global_position)
			var c1: Vector3 = _flat3(tp.global_position)
			var c2 := c1
			var bd := 1e9
			for p in players():
				if p == tp or not _hittable(p) or _down.has(p.peer_id):
					continue
				var dd: float = _flat(p.global_position - tp.global_position).length()
				if dd > 3.0 and dd < bd:
					bd = dd
					c2 = _flat3(p.global_position)
			_atk["c"] = c1
			_atk["c2"] = c2
			_set_state("tell", "stomp_tell", true)
			_add_decal("circle", c1, 0.0, STOMP_R, 0.0, T)
			if c2 != c1:
				_add_decal("circle", c2, 0.0, STOMP_R, 0.0, T)
			_voice("stomp")
		"cannon":
			_cannon_done = true
			_set_state("cannon_run", "run")
			_voice("cannon")
			game.announce(CALLOUT["cannon"], true)
			_seen["cannon"] = true
		_:
			_to_idle()


func _hit_m4(id: String) -> void:
	match id:
		"flop":
			_set_state("flop_lie", "flop_lie", true)
			_sound("impact_heavy", _atk["c"], 2.5, 0.45)
			_sound("boom", _atk["c"], 1.0, 0.5)
			_shake(0.6, _atk["c"])
			for p in players():
				if _hittable(p) and p.global_position.y < 2.2 and _in_decal(p.global_position, {"k": "rect", "p": _atk["c"], "yaw": _atk["yaw"], "a": FLOP_W - 0.8, "b": FLOP_L - 0.8}):
					down_player(p, "flop")
		"double":
			_stomp_at(_atk["c"])
			if _atk["c2"] != _atk["c"]:
				_stomp_at(_atk["c2"])


func _tick_state_m4(dt: float) -> void:
	match _st:
		"flop_lie":
			if _st_t >= FLOP_LIE:
				_set_state("recover", "idle")
				_atk = {"rec": 1.2}
		"cannon_run":
			var edge := POOL + _flat3(rick.global_position - POOL).normalized() * (POOL_R + 3.0)
			_face(POOL)
			_walk_free(edge, 6.0 * dt)
			if _flat(rick.global_position - edge).length() < 0.4 or _st_t > 6.0:
				_atk = {"from": rick.global_position}
				_set_state("cannon_air", "cannon_air", true)
				_add_decal("circle", POOL, 0.0, POOL_R + 0.5, 0.0, CANNON_AIR)
		"cannon_air":
			var k := clampf(_st_t / CANNON_AIR, 0.0, 1.0)
			var from: Vector3 = _atk["from"]
			var p := from.lerp(POOL, k)
			p.y = 7.0 * 4.0 * k * (1.0 - k)
			rick.global_position = p
			if k >= 1.0:
				rick.global_position = POOL
				_splashdown()
		"pool_sit":
			_wave_tick()
			if _st_t >= POOL_SIT:
				rick.global_position = POOL + Vector3(0, 0, -(POOL_R + 2.5))
				_to_idle()
		"finale":
			_tick_finale(dt)
		_:
			_to_idle()


## Like _walk_to but allowed anywhere in the yard (the run to the pool).
func _walk_free(goal: Vector3, step: float) -> void:
	var to: Vector3 = _flat3(goal - rick.global_position)
	var np: Vector3 = rick.global_position + to.limit_length(step)
	np.y = 0.0
	rick.global_position = np


func _splashdown() -> void:
	_set_state("pool_sit", "pool_sit", true)
	game.fx("splash", POOL + Vector3.UP, 4.0)
	_sound("splash", POOL, 2.5, 0.6)
	_sound("boom", POOL, 1.5, 0.7)
	_shake(0.5, POOL)
	_wave = {"r": POOL_R, "hit": {}}
	_add_decal("ring", POOL, 0.0, POOL_R, WAVE_SPEED, WAVE_MAX / WAVE_SPEED)


## The ring of water rolls out from the pool: it knocks you DOWN unless you jump it.
func _wave_tick() -> void:
	if _wave.is_empty():
		return
	var r0: float = _wave["r"]
	_wave["r"] = POOL_R + WAVE_SPEED * _st_t
	var r: float = _wave["r"]
	if r > WAVE_MAX:
		_wave = {}
		return
	for p in players():
		if not _hittable(p) or _wave["hit"].has(p.peer_id):
			continue
		var d := _flat(p.global_position - POOL).length()
		if d > r0 and d <= r:   # the crest passes you this tick
			_wave["hit"][p.peer_id] = true
			if OS.get_cmdline_user_args().has("--lab-debug"):
				print("wave crest at ", p.pname, " y=", p.global_position.y)
			if p.global_position.y < WAVE_H + 0.45 and not _down.has(p.peer_id):
				down_player(p, "wave")
				p.linear_velocity = _flat3(p.global_position - POOL).normalized() * 5.0 + Vector3.UP * 2.0


# ------------------------------------------------------------------ the finisher: the birthday cake

func _cake_needed() -> int:
	var n := _crew_n()
	return 2 if n < 6 else (3 if n < 10 else 4)


func _start_finale() -> void:
	_finale = true
	_clear_decals()
	if _held_pid != 0:
		_drop_held(false)
	var e = _player(_eaten_pid)
	if e != null:
		_spit(e)
	_set_state("finale_walk", "walk")
	_voice("whoa")
	game.announce("BRING HIM THE CAKE!", true)
	_spawn_cake()


func _spawn_cake() -> void:
	if _cake != null and is_instance_valid(_cake):
		game.despawn(_cake.eid)
	var k := _cake_needed()
	_cake = game.spawn("prop", Transform3D(Basis(), CAKE_SPOT + Vector3.UP * 0.6), {"name": "Birthday Cake",
		"parts": [{"shape": "cyl", "radius": 0.95, "height": 0.9, "color": Color(0.98, 0.85, 0.9)}],
		"mass": 40.0 + 15.0 * k, "fragility": 0.0, "model": "food/cake-birthday", "friction": 0.9, "bounce": 0.0,
		"status": _cake_status(k), "status_near": 40.0, "label_h": 1.4})
	_cake_bad_t = 0.0
	_fx_all("_c_sound", ["jingle", CAKE_SPOT, 1.5, 1.0])


## The cake's tag: how many hands are on it out of how many it needs (state = hands on it).
static func _cake_status(k: int) -> Array:
	var out: Array = []
	for i in k + 1:
		out.append("%d/%d" % [i, k])
	return out


func _tick_finale(dt: float) -> void:
	# Burp at the cake every 4 s (blows carriers off), otherwise sit there with the mouth open.
	_burp_t -= dt
	if _cake == null or not is_instance_valid(_cake):
		_spawn_cake()
		return
	var cp: Vector3 = _cake.global_position
	_cake.state = mini(int(_cake.get_meta("grabbers", 0)), _cake_needed())
	_face(cp)
	if _burp_t <= 0.0:
		_burp_t = CAKE_BURP
		_atk = {"id": "burp", "yaw": _yaw, "T": 1.0}
		_add_decal("wedge", rick.global_position, _yaw, BURP_R, BURP_HALF, 1.0)
		_voice("inhale")
		_finale_burp = 1.0
	if _finale_burp > 0.0:
		_finale_burp -= dt
		if _finale_burp <= 0.0:
			_burp_blast()
	# Out of bounds / in the pool for 8 s: a fresh cake comes out.
	var bad: bool = cp.y < -1.0 or absf(cp.x) > HALF.x or absf(cp.z) > HALF.y or _flat(cp - POOL).length() < POOL_R
	_cake_bad_t = _cake_bad_t + dt if bad else 0.0
	if _cake_bad_t > 8.0:
		_spawn_cake()
		return
	var lap: Vector3 = rick.lap_world()
	_cake_best = minf(_cake_best, _flat(cp - lap).length())
	if _flat(cp - lap).length() < CAKE_R:
		# The cake carrier nearest his mouth gets Cake Boss.
		var best := 0
		var bd := 1e9
		var m := mouth_pos()
		for p in players():
			if p.grab_target == _cake or p.global_position.distance_to(cp) < 2.0:
				var d: float = p.global_position.distance_to(m)
				if d < bd:
					bd = d
					best = p.peer_id
		if best != 0:
			cake_boss[best] = 1
		game.despawn(_cake.eid)
		_cake = null
		_voice("chew")
		_win("cake")


func _tick_finale_walk(dt: float) -> void:
	_face(FINALE_SPOT + Vector3(0, 0, -5))
	_walk_free(FINALE_SPOT, WALK_SPEED[2] * dt)
	if _flat(rick.global_position - FINALE_SPOT).length() < 0.3 or _st_t > 6.0:
		rick.global_position = FINALE_SPOT
		_set_state("finale", "finale", true)
		_burp_t = CAKE_BURP


## The burp's push + food reversal (shared with the normal attack).
func _burp_blast() -> void:
	_sound("steam", rick.head_world(), 2.0, 0.35)
	_voice("burp")
	game.fx("steam", mouth_pos(), 2.0)
	for p in players():
		if not _hittable(p):
			continue
		if _in_wedge(p.global_position, rick.global_position, _atk["yaw"], BURP_R, BURP_HALF):
			var out := _flat(p.global_position - rick.global_position).normalized()
			p.knock(0.35)
			p.linear_velocity = Vector3(out.x, 0, out.y) * 10.0 + Vector3.UP * 2.0
			_hit_player(p, "burp")
	for fid in _food:
		var st: Dictionary = _food[fid]
		var e = game.entities.get(fid)
		if e == null or not st["fly"] or st["flip"]:
			continue
		if _in_wedge(e.global_position, rick.global_position, _atk["yaw"], BURP_R + 2.0, BURP_HALF + 10.0):
			e.linear_velocity = -e.linear_velocity * 0.9 + Vector3.UP * 3.0
			e.last_v = e.linear_velocity
			st["flip"] = true
			burped[st["by"]] = burped.get(st["by"], 0) + 1


## boss_run / boss_scale: a whole 3-course match with bots (boss_run: 4 players; boss_scale: --br-crew=N,
## default 12). Prints the notch times, wipes, tips, how it ended and the food count (must stay under the cap).
func _lab_run_report() -> void:
	if Net.lab == "boss_leave":
		_lab_leave()
	if not (Net.lab == "boss_run" or Net.lab.begins_with("boss_scale")) or _run_done:
		return
	if not (phase == "done" or (phase == "post" and _match_decided() and _phase_t <= 0.1)):
		return
	_run_done = true
	lab_m = {"crew": _crew_n(), "hp": snappedf(total, 0.1), "result": "win" if _won else "loss", "finish": _finish if _won else "after-party",
		"notch_66": _notch_hit.get(0, -1.0), "notch_33": _notch_hit.get(1, -1.0), "t": snappedf(_match_t, 0.1),
		"dessert_left": snappedf(round_left, 0.1) if _won else 0.0, "awake_left": snappedf(awake / maxf(total, 1.0), 0.01),
		"wipes": wipes, "tips": tips, "eaten": _sum(eaten), "fed_friend": _sum(fed_friend), "downs": _sum(downs),
		"mouth_hits": _sum(mouth_hits), "food_max": _food_max, "food_cap": _food_cap(), "cake_out": _finale,
		"poured": snappedf(_sumf(poured), 0.01), "pumped_s": int(_sumf(pumped)), "cake_best": snappedf(_cake_best, 0.1), "chugged": int(chugged),
		"spawns_in": _spawns_ok(_crew_n()),
		"verdict": "ok" if _food_max <= _food_cap() and results_text().length() > 0 and _spawns_ok(_crew_n()) else "FAIL"}
	lab_report()


## Every start spot for a crew of n is on the lawn, inside the fence, clear of the grill and of each other.
func _spawns_ok(n: int) -> bool:
	var pts: Array = []
	for i in n:
		var q := round_spawn(0, i)
		if absf(q.x) > HALF.x - 1.0 or absf(q.z) > HALF.y - 1.0 or _flat(q - GRILL).length() < 3.0 or _flat(q - POOL).length() < POOL_R + 0.5 \
				or _flat(q - TRAMP).length() < TRAMP_R + 0.5:
			return false
		for o in pts:
			if _flat(q - o).length() < 1.5:
				return false
		pts.append(q)
	return true


## boss_leave: 4 players; 3 s into APPETIZERS one leaves. Rick's HP shrinks to a 3-crew Rick (recompute_target)
## with the same AWAKE %, and the leaver's keg job goes.
var _ll := {"t": 0.0, "done": false}


func _lab_leave() -> void:
	if phase != "play" or _ll["done"]:
		return
	_ll["t"] = float(_ll["t"]) + 1.0 / 60.0
	if float(_ll["t"]) < 3.0:
		return
	if not _ll.has("before"):
		awake = total * 0.8
		_ll["before"] = [total, awake / total, _crew_n()]
		game._on_player_left(903 if _player(903) != null else 902)
		return
	_ll["done"] = true
	var b: Array = _ll["before"]
	var want := _hp_for(maxf(_crew_n(), 2.0))
	lab_m = {"crew_before": b[2], "crew_after": _crew_n(), "hp_before": snappedf(b[0], 0.1), "hp_after": snappedf(total, 0.1),
		"want": snappedf(want, 0.1), "awake_pct_before": snappedf(b[1], 0.001), "awake_pct_after": snappedf(awake / total, 0.001)}
	var ok: bool = _crew_n() == int(b[2]) - 1 and absf(total - want) < 0.5 and total < float(b[0]) and absf(awake / total - float(b[1])) < 0.002
	lab_m["result"] = "ok" if ok else "FAIL"
	lab_report()


var _run_done := false


var _cake_best := 99.0


static func _sumf(d: Dictionary) -> float:
	var n := 0.0
	for k in d:
		n += float(d[k])
	return n


static func _sum(d: Dictionary) -> int:
	var n := 0.0
	for k in d:
		n += float(d[k])
	return int(n)


## Screenshot helpers (debug flags, server): --br-course=N starts at course N, --br-bots=N adds playing bots,
## --br-pose=NAME holds a pose, --br-do=grab|tip|cake|flop|wave|stomp triggers that moment ~1 s into the course.
var _dbg_do := ""
var _dbg_t := 0.0


func _debug_start() -> void:
	var c := int(_arg("br-course", "1"))
	if c > 1:
		round_n = c - 1
	var nb := int(_arg("br-bots", "0"))
	for k in nb:
		var pid := 950 + k
		game.spawn("player", round_spawn(pid, k + 1), {"peer": pid, "name": ["Alex", "Sam", "Jo", "Max", "Ari", "Kit", "Lee", "Ray", "Ash", "Bo", "Cy"][k % 11], "color": Color.from_hsv(k * 0.27, 0.6, 0.9)})
		_bots.append(pid)
	_dbg_do = _arg("br-do", "")


func _debug_tick(dt: float) -> void:
	if _dbg_do == "" or phase != "play":
		return
	_dbg_t += dt
	if _dbg_t < 1.0:
		return
	var tp = null
	for p in players():
		if p.peer_id != 1:
			tp = p
			break
	match _dbg_do:
		"grab":
			if tp != null:
				_grab_player(tp)
		"tip":
			_wobble = 1.0
		"cake":
			awake = total * FINISH_AT
		"flop", "stomp", "swat", "burp":
			if tp != null:
				_start(_dbg_do, tp)
		"wave":
			_start("cannon", tp)
	_dbg_do = ""


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## The start lawn (round_spawn). Not while Rick has you (hand, mouth, just spat) or you're DOWN.
func unstuck_allowed(p) -> String:
	var pid: int = p.peer_id
	if pid == _held_pid or pid == _eaten_pid:
		return "Big Rick has you! Mash to get free."
	if _spat.has(pid) or _down.has(pid):
		return "You're down: a friend has to slap you back up."
	return ""
