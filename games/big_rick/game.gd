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
	"players": [2, 12],
	"author": "Claude",
	"card": {
		"goal": "Feed Big Rick until he passes out, before the after-party.",
		"how": [
			"Grab food with {grab}, hold {slap} to wind up, and throw it in his MOUTH. A glowing mouth = double.",
			"Red on the ground = he's about to hit there. Get out. A friend {slap}s you up if you go down.",
			"Main course: pump the kegs and hose beer in his mouth until he falls over. Dessert: bring him the cake.",
		],
		"tip": "If he grabs your friend, you could save them. Or you could throw another friend in. It's 12 damage.",
		"team": "Co-op",
	},
	"shot_cam": "0,9,22,0,4.5,-4",
	"labs": ["boss_mouth", "boss_tells"],
}

const Audio = preload("res://scripts/audio.gd")
const Rick = preload("res://games/big_rick/rick.gd")

# ------------------------------------------------------------------ tuning knobs
const COURSES := ["APPETIZERS", "MAIN COURSE", "DESSERT: LAST CALL"]
const COURSE_TIME := [60.0, 70.0, 75.0]
const NOTCH := [0.66, 0.33, 0.0]          # a course ends early when AWAKE reaches its notch
const MOUTH_R := 1.1                      # mouth hit radius (m) ...
const WIDE_R := 2.0                       # ... during a WIDE OPEN window (and the damage doubles)
const HEAD_R := 1.9                       # a hit inside this (but not the mouth) is a boop
const BOOP := 0.5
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
const AGGRO_BOOP := 3.0
const AGGRO_ANKLE := 4.0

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

# ------------------------------------------------------------------ client state
var _cl := {}
var _cdec: Array = []           # [kind, pos, yaw, a, b, T, age]
var _stars := {}
var _dec_nodes: Array = []
var _cl_t := 0.0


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
	for k in KEGS:
		_build_keg(k)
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


func _build_keg(k: Vector3) -> void:
	Build.model(self, "survival/barrel", k, Vector3(1.1, 1.4, 1.1))
	Build.collider(self, Vector3(1.0, 1.4, 1.0), k + Vector3(0, 0.7, 0))
	Build.box(self, Vector3(0.5, 0.3, 0.5), k + Vector3(0, 1.5, 0), Color(0.6, 0.6, 0.62), Vector3.ZERO, false)
	Build.board(self, "BEER", k + Vector3(0, 0, 1.0 if k.z < 0 else -1.0), 0.0, 28, Build.SIGN_INK, Build.SIGN_FACE, 0.6)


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
const VOICE := {"swat": ["oof", 0.5], "inhale": ["steam", 0.5], "burp": ["steam", 0.3], "laugh": ["oof", 0.65],
	"stomp": ["oof", 0.45], "grab": ["oof", 0.6], "chew": ["splat", 0.5], "blegh": ["oof", 0.4], "whoa": ["oof", 0.55],
	"chug": ["splash", 0.5], "cannon": ["oof", 0.5], "snore": ["steam", 0.4], "order": ["oof", 0.7]}


func _voice(n: String) -> void:
	var v: Array = VOICE.get(n, ["oof", 0.5])
	_sound(v[0], rick.head_world(), 2.5, v[1])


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
	_attacks_on = Net.lab != "boss_mouth"
	if Net.lab == "boss_tells":
		_lab_bots(5)
	super.server_start()


func _lab_bots(n: int) -> void:
	for k in n:
		var pid := 900 + k
		game.spawn("player", round_spawn(pid, k + 1), {"peer": pid, "name": "Bot" + "ABCDEFGHIJK"[k], "color": Color.from_hsv(k * 0.27, 0.6, 0.9)})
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
		return "LAST CALL! Rick's off to the after-party..."
	return "%s done. Rick goes inside for more beer..." % COURSES[_course_i()].capitalize()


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
	if n == 1:
		var crew := maxf(players().size(), 2.0)
		total = 30.0 + 22.0 * pow(crew, 0.85)
		if Net.lab == "boss_mouth":
			total = 100000.0
		awake = total
		_match_t = 0.0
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


func round_tick(dt: float) -> void:
	_match_t += dt
	_tick_rick(dt)
	_tick_food(dt)
	_tick_supply(dt)
	_tick_players(dt)
	_tick_downs(dt)
	if Net.lab == "boss_mouth":
		_lab_mouth(dt)
	elif Net.lab == "boss_tells":
		_lab_tells(dt)
	for p in players():
		_prev_b[p.peer_id] = int(game.inputs.get(p.peer_id, {}).get("b", 0))
	var ci := _course_i()
	if ci < 2 and awake <= total * NOTCH[ci] + 0.001:
		_notch_hit[ci] = snappedf(_match_t, 0.1)
		end_round([])
	elif ci == 2 and awake <= 0.0:
		_win("food")


func server_tick(dt: float) -> void:
	_now += dt
	super.server_tick(dt)
	if phase != "play":
		_tick_idle(dt)
	_push_rick()
	_status_t -= dt
	if _status_t <= 0.0:
		_status_t = 0.2
		_send_status()


func _win(how: String) -> void:
	if _won:
		return
	_won = true
	_finish = how
	awake = 0.0
	end_round(everyone())


# ================================================================== Rick (server)

## Between courses and after the match: Rick idles (or passes out, or leaves for the party).
func _tick_idle(dt: float) -> void:
	if phase == "done" or (phase == "post" and _match_decided()):
		if _won:
			_set_pose("out")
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


## States added by later courses (walk, grab, chew, tipped, chug, flop, cannonball, finale).
func _tick_state(_dt: float) -> void:
	_to_idle()


func _to_idle() -> void:
	_st = "idle"
	_st_t = 0.0
	_atk = {}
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


## Course 2+: stagger toward the target. Returns true while walking.
func _idle_move(_dt: float, _tp) -> bool:
	return false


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


func _start_more(_id: String, _tp, _T: float) -> void:
	_to_idle()


func _tell(_dt: float) -> void:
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


func _hit_more(_id: String) -> void:
	pass


func _hittable(p) -> bool:
	return p.peer_id != _held_pid and p.peer_id != _eaten_pid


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
	if _down.has(pid) or not _hittable(p):
		return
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
			_down.erase(pid)
	var ps := players()
	if ps.is_empty() or not _attacks_on:
		return
	for p in ps:
		if not _down.has(p.peer_id):
			return
	# WIPE: everyone's on the lawn. Rick celebrates with a chug, and everyone gets up.
	_down.clear()
	awake = minf(total, awake + total * WIPE_HEAL)
	wipes += 1
	game.announce("WIPE! Rick celebrates with a chug (+8%)", true)
	_voice("laugh")
	for p in ps:
		p.knocked = 0.0


func on_slap(a, b) -> void:
	if b == null or not b.has_meta("is_player"):
		return
	var pid: int = b.peer_id
	if _down.has(pid):
		_down[pid]["slaps"] = int(_down[pid]["slaps"]) + 1
		if int(_down[pid]["slaps"]) >= 2:
			_down.erase(pid)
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
	return 8 + 2 * players().size()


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
			elif not st["boop"] and (_seg_dist(a, pos, head) < HEAD_R or _near_body(pos)):
				st["boop"] = true
				_boop(st["by"], pos)
			var lv: Vector3 = e.linear_velocity
			if (lv.length() < 2.0 and pos.y < 1.5) or (pos.y < 0.5 and lv.y > -1.0) or _now - float(st.get("t0", _now)) > 4.0:
				st["fly"] = false
				st["flip"] = false
		st["prev"] = pos


func _near_body(pos: Vector3) -> bool:
	var r: Vector3 = rick.global_position
	return _flat(pos - r).length() < 2.3 and pos.y < 5.2


func _airborne(pid: int) -> bool:
	var p = _player(pid)
	return p != null and p.global_position.y > 2.6 and _now - float(_tramp_t.get(pid, -99.0)) < 2.0


## Soft aim assist: if the throw's path passes near the mouth, bend it the rest of the way.
func _assist(e, m: Vector3) -> void:
	var p0: Vector3 = e.global_position
	var v: Vector3 = e.linear_velocity
	var best_t := -1.0
	var best_d := 1e9
	var t := 0.0
	while t < 2.6:
		t += 0.02
		var q := p0 + v * t + Vector3(0, -4.9, 0) * t * t
		var d := q.distance_to(m)
		if d < best_d:
			best_d = d
			best_t = t
	if best_t < 0.1 or best_d > ASSIST_R:
		return
	var want := (m - p0 - Vector3(0, -4.9, 0) * best_t * best_t) / best_t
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
	game.fx("splat", m, 1.0)
	_sound("oof", m, 1.4, 0.45)
	_fx_all("_c_jiggle", [0.6])
	if Net.lab == "boss_mouth":
		_lab_m_hit("mouth")
	_drop_food(e.eid)


func _boop(by: int, pos: Vector3) -> void:
	_damage(by, BOOP)
	_aggro_add(by, AGGRO_BOOP)
	game.fx("splat", pos, 0.6)
	_sound("impact_light", pos, 1.0, 0.6)
	if Net.lab == "boss_mouth":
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
	var lines: Array = ["%s   %d/3" % [COURSES[ci], ci + 1]]
	lines.append("AWAKE %s %d%%" % [_bar(awake / maxf(total, 1.0)), ceili(100.0 * awake / maxf(total, 1.0))])
	if _target != 0 and phase == "play":
		lines.append("Rick's mad at: %s" % pname_of(_target))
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
	award(lines, medic, "Medic: %s (%d slap-revives)", "fame")
	award(lines, downs, "Appetizer: %s (downed %d times)", "shame")
	award(lines, mad_s, "Rick's Favourite: %s (%d s with his aggro)", "shame")
	award(lines, burped, "Burp Victim: %s (%d burped back)", "shame")
	if wipes > 0:
		lines.append("Wipes: %d (Rick chugged %d%% back)" % [wipes, wipes * 8])
	return lines


# ================================================================== sync (server -> clients)

func _add_decal(k: String, p: Vector3, yaw: float, a: float, b: float, T: float) -> void:
	_decals.append({"k": k, "p": p, "yaw": yaw, "a": a, "b": b, "t": T, "T": T})
	_fx_all("_c_decal", [k, p, yaw, a, b, T])


## The boss bar numbers, only when they change (at most 4 times a second).
func _send_status() -> void:
	var d := {"aw": snappedf(awake / maxf(total, 1.0), 0.002), "c": _course_i(), "ph": phase, "el": int(round_time - round_left),
		"dn": _down.keys(), "agg": pname_of(_target) if _target != 0 else "", "st": _st}
	if d == _status_last:
		return
	_status_last = d
	_fx_all("_c_status", [d])


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_status(d: Dictionary) -> void:
	_cl.merge(d, true)


## A ground mark (attack tell or landing ring): kind, centre, yaw, size a, size b, seconds. Aged locally.
@rpc("authority", "call_remote", "reliable")
func _c_decal(k: String, p: Vector3, yaw: float, a: float, b: float, T: float) -> void:
	_cdec.append([k, p, yaw, a, b, T, 0.0])


@rpc("authority", "call_remote", "unreliable")
func _c_sound(event: String, pos: Vector3, size: float, pitch: float) -> void:
	Audio.at(event, pos, size, pitch)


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
		l.global_position = p.global_position + Vector3(0, 1.2 + 0.08 * sin(_cl_t * 6.0), 0)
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


static func _food_names() -> Array:
	var out: Array = []
	for k in FOOD:
		out.append(FOOD[k]["name"])
	return out


func prompt_for(p) -> String:
	if _cl.is_empty():
		return ""
	var dn: Array = _cl.get("dn", [])
	if dn.has(p.peer_id):
		return "=DOWN. Mash {jump}, or wait for a slap"
	for pid in dn:
		var q = game.players_by_peer.get(pid)
		if q != null and is_instance_valid(q) and q != p and q.global_position.distance_to(p.global_position) < 2.2:
			return "{slap} Slap %s awake" % str(q.pname)
	if _held_food(p):
		return "=Hold {slap} to wind up, aim for his MOUTH    {grab} Put it down"
	if int(_cl.get("c", 0)) == 0 and float(_cl.get("el", 99.0)) < 12.0 and not (int(p.net_flags) & 1):
		return "Grab food from the grill or the tables"
	return ""


# ================================================================== bots

var _bs := {}   # bot pid -> brain


func bot_input(pid: int, t: float) -> Dictionary:
	var p = _player(pid)
	if Net.lab == "boss_tells":
		return _lt_in.get(pid, {})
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
	# 2. A friend is DOWN nearby: go slap them awake.
	for dpid in _down:
		var q = _player(dpid)
		if q == null or q == p or _flat(q.global_position - pos).length() > 8.0 or p.grab_target != null:
			continue
		var to: Vector3 = q.global_position - pos
		if _flat(to).length() < 1.1:
			return {"m": Vector2.ZERO, "a": _flat3(to).normalized(), "b": 4 if fmod(t * 3.0 + pid, 1.0) < 0.2 else 0}
		return _go(pos, q.global_position, 0)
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
	for pi in 16:
		var ang := -0.5 + pi * 0.1
		var av: Vector3 = (p.aim_flat * cos(ang) + Vector3.UP * sin(ang)).normalized()
		for ci in 11:
			var c := 0.3 + ci * 0.07
			p.aim = av
			var e := _closest(t.global_position, p.throw_velocity(minf(c, 1.0), t), target)
			if e < best_e:
				best_e = e
				best_aim = av
				best_c = minf(c, 1.0)
	p.aim = best_aim
	p.throw(best_c)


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
## plus a pass aimed at his belly (must count as boops, never the mouth).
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
					target = rick.global_position + Vector3(0, 2.0, 0) + rick.forward() * 1.0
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


## boss_tells: every attack fires at bots standing still in its red mark (must be hit), bots that walk out
## when the tell starts (must be safe) and a bot outside the mark (must be safe). Reports each tell's length.
var _lt := {"i": 0, "st": "setup", "t": 0.0, "res": {}, "hits": {}, "role": {}}
var _lt_in := {}
const LT_ATTACKS := ["swat", "burp"]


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
				_lt["st"] = "tell"
				_lt["t"] = 0.0
		"tell":
			if float(_lt["t"]) > 0.2:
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
	_start(id, _player(900))


func _lt_after(_id: String) -> float:
	return 1.5


## Walkers leave sideways (wedges, rects) or straight out (circles).
func _lt_walk_dir(_id: String, pos: Vector3) -> Vector3:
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
	return []
