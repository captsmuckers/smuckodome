extends "res://scripts/modes/round_mode.gd"
## GRANDMA'S NAP: a SmuckoDome mini-game (1 vs All, best of 3). Made with the mini-game kit: docs/MINIGAMES.md.
## Design: jobs/grandmas_nap.md.
##
## One player is Grandma (7+ players: Grandpa too), napping in a recliner she can't leave. Her screen is
## dark while she naps; she hears creaks, sprints, crashes and the cat as pings with a direction. {use}
## opens her eyes (0.6 s stir first, so raiders get a warning); anyone she sees MOVING is sent back to
## bed. {jump} fakes a stir, {slap} pokes with the cane. Everyone else is a grandkid: take cookies from the
## jar in the kitchen and sneak them back to the kids' blanket FORT in the bedroom (one word for it everywhere:
## the FORT; playtest 2026-12-05: "it's not clear Home = Fort").
## The house (2026-12-05, "too small to be a challenge"): 37 x 12 m, five rooms in a row on a long hallway:
## bedroom (the fort) | playroom (toys that clatter) | living room (Grandma) | dining room | kitchen (the jar).
## A trip is about 33 m each way: through Grandma's room (her side doors are wide, she sees into the next
## rooms) or down the hallway's creaky boards (Grandpa watches its far end with 7+ players). ROUND_TIME 90 s.
##
## NOTE FOR THE MAINTAINER: timeout_winners() is overridden on purpose. The kit's 1-vs-All default gives
## the timeout to the crowd; here the raiders win by reaching the cookie target and Grandma wins when the
## clock runs out (she "does something" by catching people and keeping the cookies safe).
##
## What to tune: the constants just below (the design's "Tuning knobs"), and the target formula in
## _calc_target(). Labs: gn_seat, gn_catch, gn_noise, gn_run (cookie pace, use it to tune the target),
## gn_win, gn_scale.
## Pace (gn_run, one uncaught bot kid, 90 s round; 2026-12-05 big house): through the rooms about 7 cookies a round (13 s a
## trip; the old house: 6 a minute, 9 s), down the hallway about 5 (17 s). Target = round(kids x 0.8) + 2 (1 IT) or + 1 (2 ITs), 3..8 (target_for). Against bot Grandmas the 4-player
## smoke match splits rounds; 12 players jam the kitchen (the jar is the chokepoint), so from JAR2_FROM (7) players
## a second jar opens on the dining table. Labs also: gn_rules (target, cane, bed, jar 2, wedge, card).
## Debug (screenshots): --gn-host-it (host is Grandma), --gn-it=950 (the first bot kid is Grandma), --gn-bots=N (N bot kids), --gn-look=T (open
## the host's eyes at T s, skipping the deep sleep).
## Not done / ideas: real creak/snore/meow sounds need add-on audio (audio.gd only reads res://audio/);
## until then sounds reuse existing events with pitch. Round 1 of the base class picks the IT before
## anyone has spawned, so this game picks Grandma on its first tick when needed (_ensure_its).
## Procedural house (2026-12-05, procgen.gd): the host picks a seed (LevelSeed "gn": --level-seed / --gn-seed /
## GN_SEED; labs 0 = classic, except gn_procgen / gn_seed_net), sends it (_c_seed) and every peer builds the
## same hallway silent path, kitchen silent column and living-room cover from it (_build_level). The seed shows
## only on the Tab card chip and in the results details.

const Interp = preload("res://scripts/interp.gd")   # where bodies are drawn (physics interpolation)
const Procgen = preload("res://games/grandmas_nap/procgen.gd")   # the house from a seed (seed 0 = classic)
const LevelSeed = preload("res://scripts/procgen/level_seed.gd")
const Seeded = preload("res://scripts/procgen/seeded.gd")
const META := {
	"id": "grandmas_nap",
	"name": "GRANDMA'S NAP",
	"type": "1 vs All",
	"music": "sneaky",   # scripts/music.gd
	"quick": true,
	"players": [3, 16],
	"author": "Claude",
	"card": {
		"goal": "Kids: steal cookies from the kitchen jar and bring them back to your FORT. Grandma: send them to bed.",
		"how": [
			"Kids: you start at your FORT (the blanket tent in the bedroom). Sneak to the COOKIE JAR in the kitchen, at the far end of the house.",
			"Hold {grab} at the jar for a cookie, carry it back and drop it in the FORT. Enough cookies in the FORT: the kids win.",
			"Grandma naps in the living room in between. When she stirs, FREEZE: moving in her sight (12 m) sends you back to bed.",
			"Grandma: you're blind but hear creaks, toys and crashes. {use} opens your eyes, {jump} fakes a snort, {slap} pokes the cane. The clock runs out: you win.",
		],
		"tip": "Standing perfectly still in front of Grandma is legal. Being slapped into motion by your cousin is not your fault. The hallway is long, but she can't see it.",
		"score": "Kids fill the FORT, or Grandma wins at 90 s. {rounds}. Moving in her sight: back to bed.",
		"controls": [["{move}", "Sneak"], ["{grab}", "Hold at the jar: take a cookie"], ["{sprint}", "Run (noisy)"], ["{use}", "Grandma: open / close your eyes"], ["{jump}", "Grandma: fake snort"], ["{slap}", "Grandma: poke the cane"]],
		"team": "1 vs All",
	},
	"settings": [
		{"use": "level"},
		{"use": "it", "label": "GRANDMA", "applies": "level", "choices": [["fair", "FAIR TURNS"], ["random", "RANDOM"]], "help": "Who plays Grandma: fewest turns first, or anyone."},
		{"use": "rounds", "choices": [[1, "1 ROUND"], [3, "3 ROUNDS"], [5, "5 ROUNDS"]], "help": "Every round has a new IT; points add up over all of them."},
		{"use": "bots"},
	],
	"shot_cam": "0,34,14,0,0,-2",
	"labs": ["gn_seat", "gn_catch", "gn_noise", "gn_run", "gn_win", "gn_scale", "gn_rules", "gn_procgen", "gn_seed_net", "gn_bots", "grandmas_nap_settings"],
}

const Audio = preload("res://scripts/audio.gd")
const BotBrain = preload("res://scripts/bot_brain.gd")   # per-bot skill (docs/designs/bots.md)

# ------------------------------------------------------------------ tuning knobs
const ROUND_TIME := 90.0      # (2026-12-05: was 60 in the 22 m house; a trip is now ~1.7x longer)
const DEEP_SLEEP := 4.0
const STIR := 0.6
const LOOK_MAX := 2.5
const COOL_BASE := 1.0
const COOL_PER_S := 0.8
const COOL_MAX := 3.0
const SNORT_COOL := 2.0
const RESTLESS_AT := 15.0
const RESTLESS_MULT := 0.6
const CONE_HALF := 35.0
const SIGHT_RANGE := 12.0      # (review 3.21 S1: was 16 with an 8 m floor wedge; now both 12)
const SHOVE_GRACE := 1.5       # a kid slapped or caned this recently isn't "moving" (review 3.21 S2)
const JAR2_FROM := 7           # players: a second cookie jar opens on the dining table (review 3.21 S3)
const TARGET_MAX := 8
const MOVE_SPEED := 0.9
const MOVE_VY := 2.0
const SPOT_TIME := 0.15
const GROUNDED := 3.0
const SWIVEL_NAP := 90.0
const SWIVEL_AWAKE := 150.0
const SWIVEL_STARTLE := 300.0
const CANE_REACH := 2.6
const CANE_ARC := 40.0
const CANE_CD := 1.5
const STARTLE_STIR := 0.35
const STARTLE_LOOK := 1.8
const STARTLE_CD := 6.0
const STARTLE_R := 14.0
const STARTLE_SPIN := 0.5
const CREAK_SPEED := 1.2
const SPRINT_NOISE := 6.0
const STEP_GAP := 0.6
const HEAR_CREAK := 10.0
const HEAR_STEP := 8.0
const JAR_R := 1.6
const JAR_HOLD := 0.5
const TARGET_BONUS_1IT := 2
const TARGET_BONUS_2IT := 1
const MAX_COOKIES := 30
const TALK_LOUD := 0.06      # a kid's voice_level above this near her counts as talking loudly (speech ~0.03-0.2)
const TALK_SHOUT := 0.2      # this loud, and the full meter startles her instead of just pinging
const TALK_HEAR := 9.0       # metres from her chair
const TALK_FILL := 1.5       # seconds of loud talking (at TALK_LOUD; louder fills faster, up to 3x) per ping
const TALK_DRAIN := 0.5      # meter drained per second of quiet

# ------------------------------------------------------------------ the house (metres; -Z = north)
const H := 2.6                                   # wall height
const SEATS := [Vector3(0, 0.45, -1.5), Vector3(17.0, 0.45, 2.5)]
const SEAT_YAW := [0.0, PI * 0.5]                # Grandma faces north, Grandpa faces west down the hallway
const EYE_UP := 1.25                             # eyes above the recliner origin (y ~1.7)
const JAR := Vector3(16.8, 0.95, -7.2)
const JAR2 := Vector3(7.0, 0.78, -2.5)            # on the dining table (only with JAR2_FROM+ players)
const FORT_LO := Vector2(-17.0, -7.0)
const FORT_HI := Vector2(-14.0, -4.0)
const FORT_C := Vector3(-15.5, 0.0, -5.5)
const BEDS := [Vector3(-12.0, 1.5, -6.8), Vector3(-18.4, 1.5, -1.0)]
const ROOMS := [["Bedroom", -19.0, -11.0, -8.0, 1.0], ["Playroom", -11.0, -4.0, -8.0, 1.0], ["Living room", -4.0, 4.0, -8.0, 1.0],
	["Dining room", 4.0, 11.0, -8.0, 1.0], ["Kitchen", 11.0, 18.0, -8.0, 1.0], ["Hallway", -19.0, 18.0, 1.0, 4.0]]
const KITCHEN_X := 14.0                           # the kitchen counter's west end (the jar's creak columns start 1.5 m on)
# Hallway creaky boards: 12 columns (x -6..6) x 3 rows. The silent path's row per column; a cell is also
# silent where the path steps from one row to the next, so the path is walkable without diagonals.
const PATH_ROWS := [0, 0, 1, 2, 2, 1, 0, 0, 1, 2, 2, 1]
const HALL_X0 := -6.0
const HALL_Z0 := 1.15
const HALL_ROW := 0.9
# Raider routes (bots): fort -> jar. 0 = through the rooms (playroom, living room, dining room: the middle
# comes from the house's cover, _build_level), 1 = the hallway.
const ROUTES := [
	[Vector3(-15.5, 0, -5.5), Vector3(-12.6, 0, -4.25), Vector3(-11.6, 0, -4.25), Vector3(-10.4, 0, -4.25),
		Vector3(10.4, 0, -4.25), Vector3(11.6, 0, -4.25), Vector3(13.2, 0, -5.0), Vector3(16.75, 0, -6.2)],
	[Vector3(-15.5, 0, -5.5), Vector3(-15.25, 0, -3.0), Vector3(-15.25, 0, 0.4), Vector3(-15.25, 0, 2.5),
		Vector3(13.75, 0, 2.5), Vector3(13.75, 0, 0.4), Vector3(13.6, 0, -1.2), Vector3(13.6, 0, -3.6), Vector3(16.75, 0, -6.2)],
]
const NOISE := {   # kind: [hear range, loud (can startle), ping text, sound event, size, pitch]
	"creak": [HEAR_CREAK, false, "*creak*", "impact", 0.5, 0.55],
	"step": [HEAR_STEP, false, "*thud thud*", "impact_light", 0.4, 0.7],
	"thump": [HEAR_STEP, false, "*thump*", "impact_light", 0.4, 0.7],
	"clink": [99.0, false, "*clink*", "impact_light", 0.4, 1.6],
	"clatter": [10.0, false, "*clatter*", "impact_light", 0.5, 1.3],
	"crash": [99.0, true, "*CRASH*", "impact_heavy", 1.2, 1.0],
	"hiss": [99.0, true, "*HISS*", "steam", 0.8, 1.9],
	"mrrp": [6.0, false, "*mrrp*", "steam", 0.3, 2.4],
	"chatter": [TALK_HEAR + 1.0, false, "*whispering*", "", 0.0, 1.0],   # voice chat (no sound: she hears you)
	"shout": [TALK_HEAR + 1.0, true, "*CHATTER*", "", 0.0, 1.0],
}
const CARPET := Color(0.55, 0.6, 0.75)
const FLOOR_WOOD := Color(0.66, 0.48, 0.3)
const TILE := Color(0.86, 0.84, 0.78)
const HALL_WOOD := Color(0.6, 0.43, 0.27)
const PLAYMAT := Color(0.55, 0.78, 0.62)
const DINING_WOOD := Color(0.56, 0.4, 0.28)
const CREAKY := Color(0.27, 0.16, 0.09)
const COOKIE := Color(0.78, 0.55, 0.3)
## The playroom's noisy toys: [where, name, parts] (procgen.gd keeps the cover off these spots).
const TOYS := [
	[Vector3(-8.0, 0.3, -5.6), "Block tower", [{"shape": "box", "size": Vector3(0.3, 0.3, 0.3), "color": Color(0.9, 0.3, 0.3)},
		{"shape": "box", "size": Vector3(0.25, 0.25, 0.25), "offset": Vector3(0.02, 0.28, 0), "color": Color(0.3, 0.6, 0.95)},
		{"shape": "box", "size": Vector3(0.2, 0.2, 0.2), "offset": Vector3(-0.02, 0.5, 0.01), "color": Color(0.95, 0.85, 0.25)}]],
	[Vector3(-6.0, 0.2, -4.6), "Toy drum", [{"shape": "cyl", "radius": 0.2, "height": 0.25, "color": Color(0.85, 0.25, 0.25)},
		{"shape": "cyl", "radius": 0.21, "height": 0.03, "offset": Vector3(0, 0.13, 0), "color": Color(0.96, 0.94, 0.88), "nocol": true}]],
	[Vector3(-9.6, 0.2, -3.0), "Toy truck", [{"shape": "box", "size": Vector3(0.45, 0.2, 0.25), "color": Color(0.95, 0.75, 0.2)},
		{"shape": "box", "size": Vector3(0.15, 0.15, 0.22), "offset": Vector3(0.12, 0.17, 0), "color": Color(0.3, 0.55, 0.9)}]],
]

# ------------------------------------------------------------------ server state
var _it := {}            # it pid -> state dict (see _new_it)
var _recliners: Array = []
var _rs := {}            # raider pid -> per-round dict (spot meter, noise timers...)
var _cookies: Array = [] # loose cookie eids (oldest first)
var _noisy := {}         # noisy prop eid -> {"tipped", "crash_t"}
var _cats: Array = []
var _cat_st := {}        # cat eid -> {"held", "thrown", "hiss_t", "creak_t"}
var _jolt_t := {}        # eid -> last clatter time
var _slapped_by := {}    # victim pid -> [slapper pid, time]
var _shoved := {}        # pid -> time last slapped or caned (SHOVE_GRACE)
var _jar2 := -1          # the second jar's prop eid (JAR2_FROM+ players), or -1
var cookies := 0
var target := 3
var restless := false
var _now := 0.0
var _st_t := 0.0
var _bed_i := 0
var _bs := {}            # bot pid -> bot brain
var _shot_bots: Array = []
# awards (kept across rounds)
var delivered := {}
var catches := {}
var hidden_s := {}
var wrangler := {}
var busted := {}
var snitch := {}
var eaten := {}
var clumsy := {}
var _tot_cookies := 0
var _tot_busts := 0

# ------------------------------------------------------------------ client state
var _cl := {}            # last _c_state
var _pings: Array = []   # [{kind, pos, loud, room, t}]
var _lids = null         # CanvasLayer (an IT's own screen)
var _lid_ui = null
var _flash := ""
var _flash_t := 0.0
var _cam_saved = null    # [pitch, dist] while the eye-level camera is on
var _wedges: Array = []
var _tags: Array = []
var _cl_t := 0.0
# ------------------------------------------------------------------ the house's seed (every peer)
var level_seed := -1          # -1 until known (a client waits for _c_seed); 0 = the classic house
var path_rows: Array = PATH_ROWS   # this house's hallway silent path
var kitchen_safe := 1         # the silent creak column in front of the jar (0..2)
var cover: Array = []         # the living room's cover pieces (procgen.gd)
var routes: Array = ROUTES    # bot routes (route 0 follows this house's living room)
var layout_hash := ""         # md5 of what was generated (gn_seed_net compares peers)
var built_hash := ""          # md5 of what was built
var gen_info := {}            # (server) procgen numbers: attempt, fallback, validator metrics


func _init() -> void:
	super._init()
	round_time = ROUND_TIME
	cam_dist = 11.0
	cam_pitch = -55.0
	spawn_center = Vector3(-15.5, 0.5, -2.5)
	kill_y = -6.0


# ================================================================== the level (every peer)

func build_static() -> void:
	wall_in(Vector3(-24.5, -3, -18), Vector3(23.5, 0, 14))   # hard walls round the lawn (the big house left a thinner lawn: walls_grandmas_nap)
	Build.box(self, Vector3(50, 1, 34), Vector3(-0.5, -0.55, -2), GRASS)
	Build.surround(self, Vector3(-0.5, 0, -2), Vector2(21.5, 12), 7)
	# Floors (top at y = 0)
	Build.box(self, Vector3(8, 0.2, 9), Vector3(-15.0, -0.1, -3.5), CARPET)
	Build.box(self, Vector3(7, 0.2, 9), Vector3(-7.5, -0.1, -3.5), PLAYMAT)
	Build.box(self, Vector3(8, 0.2, 9), Vector3(0, -0.1, -3.5), FLOOR_WOOD)
	Build.box(self, Vector3(7, 0.2, 9), Vector3(7.5, -0.1, -3.5), DINING_WOOD)
	Build.box(self, Vector3(7, 0.2, 9), Vector3(14.5, -0.1, -3.5), TILE)
	Build.box(self, Vector3(37, 0.2, 3), Vector3(-0.5, -0.1, 2.5), HALL_WOOD)
	# Walls (procgen.gd wall_rects: the validator walks the same ones). The outer ones are tinted see-through,
	# but solid (they block sight too). Player-only barrier above them.
	var rects: Array = Procgen.wall_rects()
	for i in rects.size():
		var r: Rect2 = rects[i]
		if i >= rects.size() - Procgen.ARCH_POSTS.size():
			Build.box(self, Vector3(r.size.x, 2.1, r.size.y), Vector3(r.get_center().x, 1.05, r.get_center().y), WOOD)   # the arch's posts
			continue
		Build.box(self, Vector3(r.size.x, H, r.size.y), Vector3(r.get_center().x, H * 0.5, r.get_center().y), WALL_SEE if i < 4 else WALL)
	var hs: Rect2 = Procgen.HOUSE
	Build.barrier(self, Vector3(hs.size.x + 0.4, 6, 0.2), Vector3(hs.get_center().x, H + 3, hs.position.y))
	Build.barrier(self, Vector3(hs.size.x + 0.4, 6, 0.2), Vector3(hs.get_center().x, H + 3, hs.end.y))
	Build.barrier(self, Vector3(0.2, 6, hs.size.y + 0.4), Vector3(hs.position.x, H + 3, hs.get_center().y))
	Build.barrier(self, Vector3(0.2, 6, hs.size.y + 0.4), Vector3(hs.end.x, H + 3, hs.get_center().y))
	# Lintels over the doors (the arch gets a wooden one)
	for i in range(1, Procgen.ROOM_X.size() - 1):
		var x: float = Procgen.ROOM_X[i]
		var d: Vector2 = Procgen.WIDE_DOOR if absf(x) < 5.0 else Procgen.SIDE_DOOR
		Build.box(self, Vector3(0.2, 0.4, d.y - d.x), Vector3(x, H - 0.2, (d.x + d.y) * 0.5), WALL)
	for gap in Procgen.HALL_GAPS:
		if float(gap[0]) < 0.0 and float(gap[1]) > 0.0:
			continue
		Build.box(self, Vector3(float(gap[1]) - float(gap[0]), 0.4, 0.2), Vector3((float(gap[0]) + float(gap[1])) * 0.5, H - 0.2, 1.0), WALL)
	Build.box(self, Vector3(2.0, 0.5, 0.3), Vector3(0, H - 0.25, 1.0), WOOD)   # the arch
	_build_bedroom()
	_build_playroom()
	_build_living()
	_build_dining()
	_build_kitchen()
	_build_hallway()
	var sign_c := Color(1, 0.95, 0.8)
	Build.hint(self, "BEDROOM", Vector3(-15.0, 2.8, -1.5), 34, sign_c, 14.0)
	Build.hint(self, "PLAYROOM", Vector3(-7.5, 2.8, -1.5), 34, sign_c, 14.0)
	Build.hint(self, "LIVING ROOM", Vector3(0, 2.8, -5.8), 34, sign_c, 14.0)
	Build.hint(self, "DINING ROOM", Vector3(7.5, 2.8, -5.8), 34, sign_c, 14.0)
	Build.hint(self, "KITCHEN", Vector3(14.5, 2.8, -1.5), 34, sign_c, 14.0)
	Build.hint(self, "HALLWAY", Vector3(-6.0, 2.6, 2.5), 30, sign_c, 12.0)
	if game == null or game.is_server:
		_build_level(level_seed_for("gn", {"seeded_labs": PROCGEN_LABS}))   # (the pre-match LEVEL row, round_mode.gd)
		LevelSeed.send_all(self, level_seed)
	# (a client builds the seed's parts when the server says which seed: _c_seed)


const PROCGEN_LABS := ["gn_procgen", "gn_seed_net", "gn_seed_client"]


## The practice round and a restart build the same house again (game.replay_level).
func level_key() -> String:
	return LevelSeed.level_key("gn", level_seed)


@rpc("authority", "call_remote", "reliable")
func _c_seed(s: int) -> void:
	_build_level(s)


## The seed's parts: the creaky boards (hallway path, kitchen column) and the living room's cover. Once.
func _build_level(s: int) -> void:
	if level_seed >= 0:
		return
	level_seed = s
	var g: Dictionary = Procgen.new().generate(s)
	path_rows = g["rows"]
	kitchen_safe = int(g["safe"])
	cover = g["cover"]
	_creaks = creak_rects(path_rows, kitchen_safe)
	routes = ROUTES.duplicate(true)
	var r0: Array = ROUTES[0].slice(0, 3)
	for p in Procgen.new().bot_route(cover):
		r0.append(Vector3(p.x, 0, p.y))
	r0.append_array(ROUTES[0].slice(5))
	routes[0] = r0
	_build_creaks()
	var built: Array = _build_cover()
	gen_info = {"attempt": g["attempt"], "fallback": g["fallback"], "m": g["m"]}
	layout_hash = Seeded.layout_hash([s, path_rows, kitchen_safe, cover])
	built_hash = Seeded.layout_hash([built, _creaks])
	var m: Dictionary = g["m"]
	Net.log_line("Grandma's Nap house %d (%s): layout %s built %s, try %d%s, exposed %.2f m, %d pockets, seen %d%%" % [s,
		"classic" if s == 0 else "generated", layout_hash.substr(0, 8), built_hash.substr(0, 8), int(g["attempt"]),
		", FALLBACK" if g["fallback"] else "", float(m["expo_m"]), int(m["pockets"]), int(round(float(m["seen_frac"]) * 100.0))])


## The living room's cover from `cover` (procgen.gd pieces): model + collider each. Returns [pos, size] built.
func _build_cover() -> Array:
	var built: Array = []
	for c in cover:
		var k: String = c["k"]
		var p := Vector3(c["p"].x, 0, c["p"].y)
		var yaw: float = c["yaw"]
		var f: Rect2 = Procgen.foot(c)
		var sz: Vector3 = Procgen.KINDS[k]["s"]
		var solid := Vector3(f.size.x, sz.y, f.size.y)
		match k:
			"clock":   # grandfather clock: box + face + pendulum (the face on its front, +Z turned by yaw)
				var b := Basis(Vector3.UP, deg_to_rad(yaw))
				Build.box(self, Vector3(0.7, 2.2, 0.5), p + Vector3(0, 1.1, 0), DARK_WOOD, Vector3(0, yaw, 0))
				Build.cyl(self, 0.24, 0.04, p + b * Vector3(0, 1.8, 0.27), Color(0.96, 0.93, 0.85), Vector3(90, yaw, 0), false)
				Build.box(self, Vector3(0.06, 0.6, 0.02), p + b * Vector3(0, 0.9, 0.26), Color(0.85, 0.7, 0.25), Vector3(0, yaw, 0), false)
				built.append([p, solid])
				continue
			"bookcase":
				_deco("furniture/bookcaseClosedWide", p, sz, yaw, solid)
			"plant":
				_deco("furniture/pottedPlant", p, sz, yaw, solid)
			"sofa":
				_deco("furniture/loungeSofaLong", p, sz, yaw, solid)
			"table":
				_deco("furniture/sideTable", p, sz, yaw, solid)
			"toybox":   # a toy chest: painted box, lid, a ball poking out
				var b2 := Basis(Vector3.UP, deg_to_rad(yaw))
				Build.box(self, Vector3(1.0, 0.5, 0.6), p + Vector3(0, 0.25, 0), Color(0.85, 0.35, 0.3), Vector3(0, yaw, 0))
				Build.box(self, Vector3(1.04, 0.08, 0.64), p + Vector3(0, 0.54, 0), Color(0.95, 0.8, 0.3), Vector3(0, yaw, 0), false)
				Build.cyl(self, 0.12, 0.24, p + b2 * Vector3(0.3, 0.6, 0.05), Color(0.3, 0.55, 0.9), Vector3.ZERO, false)
				built.append([p, solid])
				continue
		built.append([p, solid])
	return built


func _build_creaks() -> void:
	for r in creak_rects(path_rows, kitchen_safe):
		var rc: Rect2 = r
		Build.box(self, Vector3(rc.size.x - 0.05, 0.02, rc.size.y - 0.05), Vector3(rc.get_center().x, 0.012, rc.get_center().y), CREAKY, Vector3.ZERO, false)


## Every creaky board as a Rect2 on the floor (x, z). The same list is used to draw them and to hear them.
static func creak_rects(rows: Array = PATH_ROWS, kitchen_col := 1) -> Array:
	var out: Array = []
	for c in rows.size():
		var safe := [rows[c]]
		if c > 0:
			safe.append(rows[c - 1])
		for r in 3:
			if not safe.has(r):
				out.append(Rect2(HALL_X0 + c, HALL_Z0 + r * HALL_ROW, 1.0, HALL_ROW))
	for c in 3:   # kitchen, in front of the jar: one column is safe (the middle one in the classic house)
		if c == kitchen_col:
			continue
		for r in 2:
			out.append(Rect2(KITCHEN_X - 0.5 + c * (2.5 / 3.0), -6.8 + r * 0.5, 2.5 / 3.0, 0.5))
	return out


## The silent path through the hallway boards, west to east (cell centres). Used by the gn_noise lab.
static func silent_path(rows: Array = PATH_ROWS) -> Array:
	var out: Array = []
	for c in rows.size():
		if c > 0 and rows[c] != rows[c - 1]:
			out.append(Vector3(HALL_X0 + c + 0.5, 0, HALL_Z0 + (rows[c - 1] + 0.5) * HALL_ROW))
		out.append(Vector3(HALL_X0 + c + 0.5, 0, HALL_Z0 + (rows[c] + 0.5) * HALL_ROW))
	return out


## The kitchen's silent creak column's middle x (bots line up at the jar there).
func kitchen_safe_x() -> float:
	return KITCHEN_X - 0.5 + (kitchen_safe + 0.5) * (2.5 / 3.0)


func _deco(name: String, pos: Vector3, fit: Vector3, yaw := 0.0, solid := Vector3.ZERO) -> void:
	Build.model(self, name, pos, fit, yaw, true)
	if solid != Vector3.ZERO:
		Build.collider(self, solid, pos + Vector3(0, solid.y * 0.5, 0))


func _build_bedroom() -> void:
	_deco("furniture/bedSingle", Vector3(-12.0, 0, -7.0), Vector3(1.0, 0.55, 2.0), 0.0, Vector3(1.0, 0.55, 2.0))
	_deco("furniture/bedSingle", Vector3(-18.4, 0, -1.0), Vector3(1.0, 0.55, 2.0), 180.0, Vector3(1.0, 0.55, 2.0))
	_deco("furniture/bookcaseClosedWide", Vector3(-11.4, 0, -0.5), Vector3(1.4, 2.0, 0.5), -90.0, Vector3(0.5, 2.0, 1.4))
	_build_fort()


## The kids' FORT (the drop-off): a blanket tent over four chairs, pillow walls, fairy lights, a flag and a
## FORT sign. Nothing but the chairs collides, so cookies drop right in; in_fort() is the floor inside.
func _build_fort() -> void:
	var c := (FORT_LO + FORT_HI) * 0.5
	var lo := FORT_LO
	var hi := FORT_HI
	Build.box(self, Vector3(3.0, 0.04, 3.0), Vector3(c.x, 0.02, c.y), Color(0.98, 0.88, 0.6), Vector3.ZERO, false)   # the soft floor
	# four chairs at the corners, backs out, holding the blanket up (thin colliders: you walk in between)
	for k in 4:
		var x: float = lo.x + 0.25 if k % 2 == 0 else hi.x - 0.25
		var z: float = lo.y + 0.25 if k < 2 else hi.y - 0.25
		var yaw := rad_to_deg(atan2(x - c.x, z - c.y)) + 180.0
		Build.model(self, "furniture/chair", Vector3(x, 0, z), Vector3(0.5, 0.9, 0.5), yaw, true)
		Build.collider(self, Vector3(0.3, 0.9, 0.3), Vector3(x, 0.45, z))
	# the blanket roof (two slopes, a ridge) and the side and back blankets
	var quilt := Color(0.85, 0.3, 0.4)
	var quilt2 := Color(0.3, 0.5, 0.85)
	Build.box(self, Vector3(3.3, 0.04, 1.75), Vector3(c.x, 1.25, c.y - 0.75), quilt, Vector3(-22, 0, 0), false)
	Build.box(self, Vector3(3.3, 0.04, 1.75), Vector3(c.x, 1.25, c.y + 0.75), quilt2, Vector3(22, 0, 0), false)
	Build.box(self, Vector3(0.04, 1.0, 3.1), Vector3(lo.x - 0.02, 0.6, c.y), quilt2, Vector3.ZERO, false)
	Build.box(self, Vector3(3.1, 1.0, 0.04), Vector3(c.x, 0.6, lo.y - 0.02), Color(0.95, 0.75, 0.3), Vector3.ZERO, false)
	# pillow walls along the open sides' corners, and a heap inside
	for pw in [[hi.x + 0.1, c.y - 1.1, 90.0], [hi.x + 0.1, c.y + 1.1, 90.0], [c.x - 1.0, hi.y + 0.1, 0.0], [c.x + 1.0, hi.y + 0.1, 0.0]]:
		Build.box(self, Vector3(0.7, 0.3, 0.3), Vector3(pw[0], 0.15, pw[1]), Color(1, 1, 1), Vector3(0, pw[2], 0), false)
	for k in 3:
		Build.box(self, Vector3(0.5, 0.2, 0.35), Vector3(c.x - 0.8 + k * 0.8, 0.12, c.y - 1.0), Color(0.95, 0.95, 1.0), Vector3(0, k * 25.0, 0), false)
	# fairy lights along the ridge
	for k in 9:
		var bulb: Color = [Color(1, 0.35, 0.3), Color(0.35, 0.9, 0.4), Color(1, 0.85, 0.3), Color(0.4, 0.6, 1)][k % 4]
		Build.cyl(self, 0.06, 0.12, Vector3(lo.x + 0.1 + k * 0.35, 1.64 - 0.05 * (k % 2), c.y), bulb, Vector3.ZERO, false)
	# a flag on a broom handle over the ridge
	Build.cyl(self, 0.025, 1.3, Vector3(lo.x + 0.3, 1.6, c.y), WOOD, Vector3.ZERO, false)
	Build.box(self, Vector3(0.02, 0.35, 0.55), Vector3(lo.x + 0.3, 2.05, c.y + 0.29), Color(1.0, 0.85, 0.2), Vector3.ZERO, false)
	Build.board(self, "FORT", Vector3(hi.x + 0.6, 0, hi.y + 0.4), 0.0, 40)
	Build.hint(self, "BRING COOKIES HERE", Vector3(c.x, 2.3, c.y), 30, Color(1, 0.85, 0.4), 10.0)


## The playroom: a rug, the vase's side table by the living-room door (the cover comes from the seed:
## _build_cover; the toys are noisy props: _spawn_props).
func _build_playroom() -> void:
	_deco("furniture/rugRectangle", Vector3(-7.5, 0.005, -3.5), Vector3(3.0, 0.02, 2.2))
	_deco("furniture/sideTable", Vector3(-4.6, 0, -6.6), Vector3(0.5, 0.55, 0.5), 0.0, Vector3(0.5, 0.55, 0.5))


func _build_living() -> void:
	_deco("furniture/rugRectangle", Vector3(0, 0.005, -1.8), Vector3(3.2, 0.02, 2.4))
	_deco("furniture/cabinetTelevision", Vector3(0, 0, -7.6), Vector3(1.6, 0.6, 0.5), 0.0, Vector3(1.6, 0.6, 0.5))
	_deco("furniture/televisionVintage", Vector3(0, 0.6, -7.6), Vector3(0.9, 0.7, 0.5))
	# The cover (grandfather clock, bookcase, plant, side table, sofa) comes from the seed: _build_cover().


## The dining room: the table (the second jar's spot) and chairs, a hutch on the back wall.
func _build_dining() -> void:
	_deco("furniture/table", Vector3(7.0, 0, -2.5), Vector3(1.6, 0.75, 1.0), 0.0, Vector3(1.6, 0.75, 1.0))
	_deco("furniture/chair", Vector3(5.9, 0, -2.5), Vector3(0.5, 0.9, 0.5), -90.0, Vector3(0.5, 0.5, 0.5))
	_deco("furniture/chair", Vector3(8.1, 0, -2.5), Vector3(0.5, 0.9, 0.5), 90.0, Vector3(0.5, 0.5, 0.5))
	_deco("furniture/bookcaseClosedWide", Vector3(7.5, 0, -7.6), Vector3(1.4, 2.0, 0.5), 0.0, Vector3(1.4, 2.0, 0.5))


func _build_kitchen() -> void:
	Build.box(self, Vector3(4.0, 0.95, 1.2), Vector3(KITCHEN_X + 2.0, 0.475, -7.4), Color(0.92, 0.9, 0.86))
	Build.box(self, Vector3(4.0, 0.05, 1.25), Vector3(KITCHEN_X + 2.0, 0.97, -7.4), Color(0.45, 0.42, 0.4), Vector3.ZERO, false)
	# The cookie jar (static, so it's never grabbed): glass, lid, cookies inside.
	Build.cyl(self, 0.25, 0.4, JAR + Vector3(0, 0.2, 0), Color(0.75, 0.9, 1.0, 0.35))
	Build.cyl(self, 0.27, 0.06, JAR + Vector3(0, 0.43, 0), Color(0.85, 0.25, 0.2), Vector3.ZERO, false)
	for k in 3:
		Build.cyl(self, 0.17, 0.06, JAR + Vector3(0.02 * k, 0.06 + k * 0.08, 0), COOKIE, Vector3(0, 0, 8 * k), false)
	Build.hint(self, "COOKIE JAR", JAR + Vector3(0, 1.0, 0), 40, Color(1, 0.8, 0.45), 30.0)
	_deco("furniture/kitchenStove", Vector3(KITCHEN_X - 0.6, 0, -7.45), Vector3(0.9, 0.95, 0.8), 0.0, Vector3(0.9, 0.95, 0.8))
	_deco("furniture/kitchenFridge", Vector3(17.45, 0, -5.4), Vector3(0.8, 2.0, 0.8), -90.0, Vector3(0.8, 2.0, 0.8))


func _build_hallway() -> void:
	_deco("furniture/plantSmall1", Vector3(17.6, 0, 3.6), Vector3(0.4, 0.5, 0.4))
	_deco("furniture/plantSmall1", Vector3(-18.6, 0, 3.6), Vector3(0.4, 0.5, 0.4))


# ================================================================== helpers (server)

static func _yaw_of(v: Vector3) -> float:
	return atan2(-v.x, -v.z)


static func _fwd(yaw: float) -> Vector3:
	return Vector3(-sin(yaw), 0, -cos(yaw))


static func _flat(v: Vector3) -> Vector2:
	return Vector2(v.x, v.z)


static func room_of(pos: Vector3) -> String:
	for r in ROOMS:
		if pos.x >= r[1] and pos.x <= r[2] and pos.z >= r[3] and pos.z <= r[4]:
			return r[0]
	return "Outside"


static func in_fort(pos: Vector3) -> bool:
	return pos.x >= FORT_LO.x and pos.x <= FORT_HI.x and pos.z >= FORT_LO.y and pos.z <= FORT_HI.y and pos.y < 2.5


func _on_creak(pos: Vector3) -> bool:
	if pos.y > 1.3:
		return false
	var q := Vector2(pos.x, pos.z)
	for r in _creaks:
		if (r as Rect2).has_point(q):
			return true
	return false


var _creaks: Array = creak_rects()   # (this house's: _build_level)


func _player(pid: int):
	var p = game.players_by_peer.get(pid)
	return p if p != null and is_instance_valid(p) else null


func _raiders() -> Array:
	var out: Array = []
	for p in players():
		if not _it.has(p.peer_id) and not is_it(p.peer_id) and in_round(p.peer_id):
			out.append(p)
	return out


## A kid who joins mid-round sits it out (round machine) on the front lawn, outside the house.
func bench_spot(_p):
	return Vector3(-3.0, 1.0, 6.5)


func _present_its() -> Array:
	var out: Array = []
	for pid in _its:
		if _player(pid) != null:
			out.append(pid)
	return out


func _rsd(pid: int) -> Dictionary:
	if not _rs.has(pid):
		_rs[pid] = {"spot": 0.0, "jar": 0.0, "jcd": 0.0, "air": 0.0, "step": 0.3, "creak": 0.0, "hide": 0.0, "prev": 0}
	return _rs[pid]


func _grounded(p) -> bool:
	var q := PhysicsRayQueryParameters3D.create(p.global_position, p.global_position + Vector3.DOWN * 1.1)
	q.exclude = [p.get_rid()]
	return not get_world_3d().direct_space_state.intersect_ray(q).is_empty()


func _hv(b) -> float:
	return Vector2(b.linear_velocity.x, b.linear_velocity.z).length()


func _held_cookie(p):
	var t = p.grab_target
	if t != null and is_instance_valid(t) and t.has_meta("cookie"):
		return t
	return null


## Send an RPC (or a direct call) to one peer: the host calls itself, bots get nothing.
func _send_to(pid: int, method: String, args: Array) -> void:
	if pid == 1:
		if not Net.dedicated:
			callv(method, args)
	elif Net.players.has(pid):
		callv("rpc_id", [pid, method] + args)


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


# ================================================================== round machine hooks

func server_start() -> void:
	match Net.lab:
		"gn_catch": _lab_bots(4)
		"gn_noise": _lab_bots(3)
		"gn_run": _lab_bots(1)
		"gn_win": _lab_bots(3)
		"gn_scale": _lab_bots(11)
		"gn_bots": _lab_bots((int(_arg("gn-lab-n")) if _arg("gn-lab-n") != "" else 6) - 1)
		"gn_rules": _lab_bots(2)
	super.server_start()
	var n := int(_arg("gn-bots"))
	for k in n:
		var pid := 950 + k
		game.spawn("player", round_spawn(pid, k + 1), {"peer": pid, "name": "Kid%d" % (k + 1), "color": Color.from_hsv(k * 0.27, 0.6, 0.9)})
		_shot_bots.append(pid)


func _lab_bots(n: int) -> void:
	for k in n:
		var pid := 900 + k
		game.spawn("player", round_spawn(pid, k + 1), {"peer": pid, "name": "Bot" + "ABCDEFGHIJK"[k], "color": Color.from_hsv(k * 0.27, 0.6, 0.9)})
		_bots.append(pid)


func _forced_it() -> int:
	if (Net.lab.begins_with("gn_") and not Net.lab in ["gn_scale", "gn_bots"]) or _arg("gn-host-it") != "":
		return 1
	return int(_arg("gn-it"))   # debug: --gn-it=950 makes the first --gn-bots kid Grandma


func _pick_its() -> void:
	super._pick_its()
	var f := _forced_it()
	if f != 0:
		var other: Array = _its.filter(func(x): return x != f)
		_its = [f] if _its.size() < 2 or other.is_empty() else [f, other[0]]


func timeout_winners() -> Array:
	return _present_its()   # deliberate: Grandma wins on the clock (see the header)


func round_spawn(pid: int, i: int) -> Vector3:
	var k := _its.find(pid)
	if k >= 0 and k < SEATS.size():
		return SEATS[k] + Vector3.UP
	return Vector3(-17.3 + (i % 4) * 1.05, 1.0, -3.0 + (i / 4 % 4) * 1.05)   # 16 spots in the bedroom, by the fort


func spawn_point(pid: int, idx: int) -> Vector3:
	return round_spawn(pid, idx)


func on_player_spawned(p) -> void:
	if Net.players.has(p.peer_id):
		LevelSeed.send(self, p.peer_id, level_seed)   # late joiners build the same house (a second copy is ignored)
	if is_it(p.peer_id):
		_seat(p.peer_id)
	elif in_round(p.peer_id):
		respawn(p, round_spawn(p.peer_id, players().size()))


func setup_round(_n: int) -> void:
	for id in _recliners + _cookies + _cats + _noisy.keys():
		game.despawn(id)
	_recliners.clear()
	_cookies.clear()
	_cats.clear()
	_noisy.clear()
	_cat_st.clear()
	_jolt_t.clear()
	_rs.clear()
	_bs.clear()
	_slapped_by.clear()
	_shoved.clear()
	_it.clear()
	cookies = 0
	restless = false
	_setup_its()
	_spawn_props()
	_open_jar2()


## A second jar (a frozen prop on the dining table) when the house is busy.
func _open_jar2() -> void:
	if _jar2 >= 0:
		game.despawn(_jar2)
		_jar2 = -1
	if everyone().size() < JAR2_FROM and not Net.lab == "gn_rules":
		return
	var j = game.spawn("prop", JAR2 + Vector3(0, 0.2, 0), {"name": "", "parts": [
		{"shape": "cyl", "radius": 0.25, "height": 0.4, "color": Color(0.75, 0.9, 1.0, 0.35)},
		{"shape": "cyl", "radius": 0.27, "height": 0.06, "offset": Vector3(0, 0.23, 0), "color": Color(0.85, 0.25, 0.2), "nocol": true},
		{"shape": "cyl", "radius": 0.17, "height": 0.12, "offset": Vector3(0, -0.08, 0), "color": COOKIE, "nocol": true}],
		"frozen": true, "nograb": true, "mass": 1.0, "fragility": 0.0})
	_jar2 = j.eid


## Grandma (and Grandpa) states and recliners for this round's ITs.
func _setup_its() -> void:
	for id in _recliners:
		game.despawn(id)
	_recliners.clear()
	_it.clear()
	for k in mini(_its.size(), SEATS.size()):
		var pid: int = _its[k]
		_it[pid] = {"idx": k, "st": "deep", "t": DEEP_SLEEP, "yaw": SEAT_YAW[k], "seat": SEATS[k], "veh": null,
			"look_t": 0.0, "cane": 0.0, "scd": 0.0, "startled": false, "spin": 0.0, "spin_yaw": 0.0,
			"resume": ["nap", 0.0], "raw": {}, "prev": 0, "pressed": 0, "heard": [], "pings": 0}
		var v = game.spawn("vehicle", Transform3D(Basis(Vector3.UP, SEAT_YAW[k]), SEATS[k]),
			{"kind": "chair", "no_exit": true, "model": "furniture/loungeChair", "color": Color(0.55, 0.3, 0.35) if k == 0 else Color(0.3, 0.4, 0.3)})
		v.freeze_mode = RigidBody3D.FREEZE_MODE_KINEMATIC
		v.freeze = true
		v.set_meta("nograb", true)
		_it[pid]["veh"] = v
		_recliners.append(v.eid)
		_seat(pid)
	_calc_target()


## round_mode: someone left mid-round; the target was sized for the old head count.
func recompute_target() -> void:
	_calc_target()


static func target_for(raiders: int, n_its: int) -> int:
	return clampi(roundi(raiders * 0.8) + (TARGET_BONUS_1IT if n_its <= 1 else TARGET_BONUS_2IT), 3, TARGET_MAX)


func _calc_target() -> void:
	var n_its := _present_its().size()
	var raiders := maxi(0, everyone().size() - n_its)
	# Flatter than kids + 2 (review 3.21 S3: 11 cookies for ten kids through one jar); the second jar opens at 7+.
	target = target_for(raiders, n_its)
	if Net.lab == "gn_run":
		target = 99


func _seat(pid: int) -> void:
	var s = _it.get(pid)
	var p = _player(pid)
	if s == null or p == null:
		return
	var v = s["veh"]
	if v == null or not is_instance_valid(v):
		return
	if p.vehicle == v:
		return
	if p.vehicle != null and is_instance_valid(p.vehicle):
		p.vehicle.remove(p, false)
	if v.driver != null and v.driver != p:
		v.remove(v.driver, false)
	v.enter(p)


func _spawn_props() -> void:
	var lamp = game.spawn("prop", Vector3(-1.6, 0.81, -1.2), {"name": "Lamp", "parts": [
		{"shape": "cyl", "radius": 0.18, "height": 1.6, "color": Color(0.9, 0.85, 0.6)}],
		"mass": 6.0, "fragility": 2.0, "value": 80, "model": "furniture/lampRoundFloor", "label_h": 1.9})
	var plates = game.spawn("prop", Vector3(7.55, 0.82, -2.25), {"name": "Plates", "parts": [
		{"shape": "cyl", "radius": 0.15, "height": 0.03, "color": WHITE},
		{"shape": "cyl", "radius": 0.15, "height": 0.03, "offset": Vector3(0, 0.035, 0), "color": WHITE},
		{"shape": "cyl", "radius": 0.15, "height": 0.03, "offset": Vector3(0, 0.07, 0), "color": WHITE}],
		"mass": 3.0, "fragility": 4.0, "value": 40, "model": "food/plate-dinner"})
	var rack = game.spawn("prop", Vector3(-3.0, 0.91, 3.5), {"name": "Coat rack", "parts": [
		{"shape": "cyl", "radius": 0.2, "height": 1.8, "color": WOOD}],
		"mass": 8.0, "fragility": 1.0, "value": 30, "model": "furniture/coatRackStanding", "label_h": 2.1})
	var vase = game.spawn("prop", Vector3(-4.6, 0.72, -6.6), {"name": "Vase", "parts": [
		{"shape": "cyl", "radius": 0.12, "height": 0.32, "color": Color(0.4, 0.6, 0.9)}],
		"mass": 2.0, "fragility": 5.0, "value": 25, "model": "furniture/plantSmall1"})
	var umb = game.spawn("prop", Vector3(8.0, 0.26, 3.4), {"name": "Umbrellas", "parts": [
		{"shape": "cyl", "radius": 0.18, "height": 0.5, "color": Color(0.5, 0.5, 0.55)}],
		"mass": 3.0, "fragility": 0.0, "model": "survival/bucket"})
	for pr in [lamp, plates, rack, vase, umb]:
		_noisy[pr.eid] = {"tipped": false, "crash_t": -10.0}
	# The playroom's toys: kick one and it clatters (on_prop_jolt), tip the tower and it crashes.
	for t in TOYS:
		var toy = game.spawn("prop", t[0], {"name": t[1], "parts": t[2], "mass": 1.0, "fragility": 0.0, "bounce": 0.4})
		_noisy[toy.eid] = {"tipped": false, "crash_t": -10.0}
	if Net.lab in ["gn_catch", "gn_noise", "gn_seat", "gn_win", "gn_run"]:
		return   # no cats: they would wander into the measurements
	_spawn_cat("Biscuit", Vector3(0, 0, -3.5), Color(0.95, 0.55, 0.2))
	if everyone().size() >= 9:
		_spawn_cat("Pickles", Vector3(-2, 0, 2.5), Color(0.55, 0.55, 0.6))


func _spawn_cat(cat_name: String, home: Vector3, c: Color) -> void:
	var cat = game.spawn("prop", home + Vector3.UP * 0.25, {"name": cat_name, "parts": [
		{"shape": "box", "size": Vector3(0.25, 0.25, 0.5), "color": c},
		{"shape": "sphere", "radius": 0.14, "offset": Vector3(0, 0.12, -0.3), "color": c},
		{"shape": "box", "size": Vector3(0.06, 0.08, 0.03), "offset": Vector3(-0.07, 0.27, -0.32), "color": c.darkened(0.3), "nocol": true},
		{"shape": "box", "size": Vector3(0.06, 0.08, 0.03), "offset": Vector3(0.07, 0.27, -0.32), "color": c.darkened(0.3), "nocol": true},
		{"shape": "cyl", "radius": 0.03, "height": 0.35, "offset": Vector3(0, 0.22, 0.32), "rot": Vector3(35, 0, 0), "color": c.darkened(0.2), "nocol": true}],
		"mass": 4.0, "fragility": 0.0, "bounce": 0.3, "ai": "wander", "home": home})
	cat.set_meta("cat", true)
	_cats.append(cat.eid)
	_cat_st[cat.eid] = {"held": false, "thrown": false, "hiss_t": -10.0, "creak_t": 0.0}


## Base round 1 picks the IT before anyone has spawned; pick (and seat) Grandma as soon as there are people.
func _ensure_its() -> void:
	if phase == "done" or phase == "post":
		return
	var need := everyone().size() >= 2 or _forced_it() != 0
	if _its.is_empty() and need and not everyone().is_empty():
		_pick_its()
		_setup_its()
		var i := 0
		for p in players():
			if not is_it(p.peer_id):
				respawn(p, round_spawn(p.peer_id, i))
				i += 1
		game.announce("GRANDMA: " + _names(_its), true)
	elif phase == "play" and not _its.is_empty() and _present_its().is_empty() and not Net.lab.begins_with("gn_"):
		end_round(crowd_ids())   # every IT left


func server_tick(dt: float) -> void:
	_now += dt
	if Net.lab == "gn_procgen":
		_lab_procgen()
		return
	if Net.lab == "gn_seed_net":
		_lab_seed_tick(dt)
		return
	_ensure_its()
	if phase == "countdown" and not _it.is_empty():
		_calc_target()   # people still joining
	super.server_tick(dt)
	_st_t -= dt
	if _st_t <= 0.0:
		_st_t = 0.1
		_broadcast_state()


## Runs at the top of every server tick (all phases): bots, labs, then Grandma's inputs.
func _drive_bots(dt: float) -> void:
	super._drive_bots(dt)
	if phase == "done":
		return
	_bot_t_shot += dt
	for pid in _shot_bots:
		game.inputs[pid] = bot_input(pid, _bot_t_shot)
	_lab_drive(dt)
	_it_inputs(dt)

var _bot_t_shot := 0.0


## Grandma's inputs: remember her buttons, then hand the engine an empty input so the chair never drives,
## boosts or rams (no tells: a snort and a stir look the same). The aim stays, so her camera still turns her.
func _it_inputs(dt: float) -> void:
	for pid in _it:
		var s: Dictionary = _it[pid]
		var p = _player(pid)
		if p == null:
			continue
		_seat(pid)
		var inp: Dictionary = game.inputs.get(pid, {})
		if not inp.get("gn", false):
			s["raw"] = inp
		var raw: Dictionary = s["raw"]
		var b: int = int(raw.get("b", 0))
		s["pressed"] = int(s["pressed"]) | (b & ~int(s["prev"]))
		s["prev"] = b
		var a: Vector3 = raw.get("a", _fwd(s["yaw"]))
		game.inputs[pid] = {"m": Vector2.ZERO, "r": Vector2.ZERO, "a": a, "b": 0, "gn": true}
		# Swivel toward the camera (or snap toward a startling noise).
		var want: float = s["yaw"]
		var rate := SWIVEL_NAP
		if float(s["spin"]) > 0.0:
			want = s["spin_yaw"]
			rate = SWIVEL_STARTLE
		else:
			if Vector2(a.x, a.z).length() > 0.1:
				want = _yaw_of(a)
			if s["st"] in ["stir", "look"]:
				rate = SWIVEL_AWAKE
		var d := wrapf(want - float(s["yaw"]), -PI, PI)
		var step := clampf(d, -deg_to_rad(rate) * dt, deg_to_rad(rate) * dt)
		s["yaw"] = wrapf(float(s["yaw"]) + step, -PI, PI)
		if Net.lab == "gn_seat":
			lab_m["swivel_degps"] = maxf(float(lab_m.get("swivel_degps", 0.0)), absf(rad_to_deg(step)) / maxf(dt, 0.001))
		var v = s["veh"]
		if v != null and is_instance_valid(v):
			v.global_transform = Transform3D(Basis(Vector3.UP, s["yaw"]), s["seat"])
			v.linear_velocity = Vector3.ZERO
			v.angular_velocity = Vector3.ZERO


func end_round(winners: Array) -> void:
	if phase != "play":
		return
	if Net.lab == "smoke":
		_smoke["cookies"] = _tot_cookies
		_smoke["busts"] = _tot_busts
	_lab_round_end(winners)
	super.end_round(winners)


# ================================================================== the game (server)

func round_tick(dt: float) -> void:
	if not restless and round_left <= RESTLESS_AT:
		restless = true
		game.announce("Grandma is getting restless...", true)
	var seen_moving := {}
	for pid in _it.keys():
		_tick_it(pid, dt, seen_moving)
	for r in _raiders():
		var rs := _rsd(r.peer_id)
		if seen_moving.has(r.peer_id):
			rs["spot"] = float(rs["spot"]) + dt
			if float(rs["spot"]) >= SPOT_TIME:
				_bust(r, seen_moving[r.peer_id])
		else:
			rs["spot"] = maxf(0.0, float(rs["spot"]) - 2.0 * dt)
	_tick_raiders(dt)
	_tick_cookies()
	_tick_props()
	_lab_measure(dt)
	if phase == "play" and cookies >= target:
		game.announce("The kids pulled it off!", true)
		end_round(crowd_ids())


func _mult() -> float:
	return RESTLESS_MULT if restless else 1.0


func _tick_it(pid: int, dt: float, seen_moving: Dictionary) -> void:
	var s: Dictionary = _it[pid]
	var p = _player(pid)
	if p == null:
		return
	var pressed: int = s["pressed"]
	s["pressed"] = 0
	s["cane"] = float(s["cane"]) - dt
	s["scd"] = float(s["scd"]) - dt
	s["spin"] = float(s["spin"]) - dt
	var look_at := _arg("gn-look")
	if look_at != "" and s["st"] in ["deep", "nap"] and pid == 1 and round_time - round_left >= float(look_at):
		_stir(s, false)
		s["t"] = 0.0
	match s["st"]:
		"deep":
			s["t"] = float(s["t"]) - dt
			if pressed & 1:
				_snort(s)
			elif float(s["t"]) <= 0.0:
				s["st"] = "nap"
		"nap":
			if pressed & 8:
				_stir(s, false)
			elif pressed & 1:
				_snort(s)
		"stir":
			s["t"] = float(s["t"]) - dt
			if float(s["t"]) <= 0.0:
				s["st"] = "look"
				s["t"] = STARTLE_LOOK if s["startled"] else LOOK_MAX
				s["look_t"] = 0.0
				_sound("hover", s["seat"] + Vector3.UP, 0.8, 0.6)
		"look":
			s["look_t"] = float(s["look_t"]) + dt
			s["t"] = float(s["t"]) - dt
			_see(pid, s, dt, seen_moving)
			if (pressed & 8) or float(s["t"]) <= 0.0:
				_close_eyes(s)
		"cool":
			s["t"] = float(s["t"]) - dt
			if float(s["t"]) <= 0.0:
				s["st"] = "nap"
		"snort":
			s["t"] = float(s["t"]) - dt
			if float(s["t"]) <= 0.0:
				s["st"] = "cool"
				s["t"] = SNORT_COOL * _mult()
	if (pressed & 4) and float(s["cane"]) <= 0.0:
		_cane(pid, s)


func _stir(s: Dictionary, startle: bool) -> void:
	s["st"] = "stir"
	s["t"] = STARTLE_STIR if startle else STIR
	s["startled"] = startle
	_sound("oof", s["seat"] + Vector3.UP, 1.0, 0.5)


func _snort(s: Dictionary) -> void:
	s["st"] = "snort"
	s["t"] = STIR
	_sound("oof", s["seat"] + Vector3.UP, 1.0, 0.5)   # exactly like a stir


func _close_eyes(s: Dictionary) -> void:
	for pid in _rs:
		var rs: Dictionary = _rs[pid]
		if float(rs["hide"]) > 0.0:
			hidden_s[pid] = float(hidden_s.get(pid, 0.0)) + float(rs["hide"])
			rs["hide"] = 0.0
	if s["startled"]:
		s["startled"] = false
		var res: Array = s["resume"]
		s["st"] = res[0]
		s["t"] = res[1]
		if s["st"] == "cool" and float(s["t"]) <= 0.0:
			s["st"] = "nap"
	else:
		s["st"] = "cool"
		s["t"] = minf(COOL_BASE + COOL_PER_S * float(s["look_t"]), COOL_MAX) * _mult()


## Loud noise nearby: she wakes up for free (fast stir, snaps toward it, short look), on its own cooldown.
func _startle(pid: int, pos: Vector3) -> bool:
	var s: Dictionary = _it[pid]
	if float(s["scd"]) > 0.0 or not (s["st"] in ["nap", "cool", "snort"]) or Net.lab in ["gn_win", "gn_run"]:
		return false   # (those labs measure a Grandma who never looks)
	if s["st"] == "cool":
		s["resume"] = ["cool", s["t"]]
	elif s["st"] == "snort":
		s["resume"] = ["cool", SNORT_COOL * _mult()]
	else:
		s["resume"] = ["nap", 0.0]
	_stir(s, true)
	s["spin"] = STARTLE_SPIN
	s["spin_yaw"] = _yaw_of(pos - s["seat"])
	s["scd"] = STARTLE_CD
	_send_to(pid, "_c_startle", [s["spin_yaw"]])
	if Net.lab == "gn_noise":
		lab_m["startled"] = int(lab_m.get("startled", 0)) + 1
	return true


func _eye(s: Dictionary) -> Vector3:
	return s["seat"] + Vector3.UP * EYE_UP


## Who she sees: in the cone, a clear line from her eyes to the head or chest, and moving.
func _see(pid: int, s: Dictionary, dt: float, seen_moving: Dictionary) -> void:
	var eye := _eye(s)
	var fwd := _fwd(s["yaw"])
	var excl: Array = []
	for ip in _it:
		var q = _player(ip)
		if q != null:
			excl.append(q.get_rid())
		var v = _it[ip]["veh"]
		if v != null and is_instance_valid(v):
			excl.append(v.get_rid())
	var space := get_world_3d().direct_space_state
	for r in _raiders():
		var to: Vector3 = r.global_position - eye
		var fl := Vector2(to.x, to.z)
		if fl.length() > SIGHT_RANGE or fl.length() < 0.01:
			continue
		if absf(rad_to_deg(Vector2(fwd.x, fwd.z).angle_to(fl))) > CONE_HALF:
			continue
		var clear := false
		for up in [0.7, 0.1]:
			var rq := PhysicsRayQueryParameters3D.create(eye, r.global_position + Vector3.UP * up)
			rq.exclude = excl + [r.get_rid()]
			rq.collision_mask = 1
			if space.intersect_ray(rq).is_empty():
				clear = true
				break
		if not clear:
			continue
		var moving: bool = _hv(r) > MOVE_SPEED or absf(r.linear_velocity.y) > MOVE_VY or r.knocked > 0.0
		# Not their fault: slapped or caned into motion just now (review 3.21 S2). Not there yet: a busted kid
		# lying in bed can't be seen until they stand up (S4: they were busted again while still knocked).
		var rs0 := _rsd(r.peer_id)
		if _now - float(_shoved.get(r.peer_id, -99.0)) <= SHOVE_GRACE or _now < float(rs0.get("bed_until", -1.0)):
			moving = false
			if Net.lab == "gn_rules":
				lab_m["spared"] = int(lab_m.get("spared", 0)) + 1
		if moving:
			if not seen_moving.has(r.peer_id):
				seen_moving[r.peer_id] = pid
		else:
			var rs := _rsd(r.peer_id)
			rs["hide"] = float(rs["hide"]) + dt


func _bust(r, by: int) -> void:
	var pid: int = r.peer_id
	var c = _held_cookie(r)
	if c != null:
		_cookies.erase(c.eid)
		game.despawn(c.eid)
	game.fx("poof", r.global_position, 1.0)
	_sound("jingle", r.global_position, 1.0, 1.0)
	r.knock(0.05)
	respawn(r, BEDS[_bed_i % BEDS.size()])
	_bed_i += 1
	r.knock(GROUNDED)
	var rs := _rsd(pid)
	rs["bed_until"] = _now + GROUNDED + 0.3   # in bed: unseen until they're up (review 3.21 S4)
	rs["spot"] = 0.0
	rs["hide"] = 0.0
	rs["jar"] = 0.0
	busted[pid] = int(busted.get(pid, 0)) + 1
	if is_it(by):
		catches[by] = int(catches.get(by, 0)) + 1
	_tot_busts += 1
	var blame := ""
	var sl = _slapped_by.get(pid)
	if sl != null and _now - float(sl[1]) <= SHOVE_GRACE + 1.5 and int(sl[0]) != pid:   # (still tumbling after the grace)
		snitch[sl[0]] = int(snitch.get(sl[0], 0)) + 1
		if not is_it(int(sl[0])):
			credit_helper(int(sl[0]))   # 1 vs All: a kid who slapped a cousin into her sight helped Grandma
		blame = "   (thanks, %s)" % _nm(sl[0])
	game.announce("BUSTED! %s → back to bed%s" % [r.pname, blame], true)
	for ip in _it:
		_send_to(ip, "_c_flash", ["BUSTED %s!" % r.pname])
	if _bs.has(pid) and _bs[pid].has("route"):
		_bs[pid]["i"] = 0
		_bs[pid]["dir"] = 1
	if Net.lab != "":
		var bl: Array = lab_m.get("_busts", [])
		bl.append([pid, round_time - round_left])
		lab_m["_busts"] = bl


## Bots (labs, --gn-bots) aren't in Net.players: name them from their body (the HUD's IT line said "someone").
func pname_of(pid: int) -> String:
	var p = _player(pid) if game != null else null
	return p.pname if p != null else super(pid)


func _nm(pid: int) -> String:
	var p = _player(pid)
	return p.pname if p != null else pname_of(pid)


func _cane(pid: int, s: Dictionary) -> void:
	s["cane"] = CANE_CD
	_sound("slap", s["seat"] + _fwd(s["yaw"]) * 1.2 + Vector3.UP, 1.0, 0.8)
	var fwd := _fwd(s["yaw"])
	for r in _raiders():
		var to: Vector3 = r.global_position - s["seat"]
		var fl := Vector2(to.x, to.z)
		if fl.length() > CANE_REACH or absf(rad_to_deg(Vector2(fwd.x, fwd.z).angle_to(fl))) > CANE_ARC:
			continue
		# The cane only knocks, even with her eyes open (review 3.21 S2: the card said so; the code busted).
		r.knock(1.0)   # drops what they hold
		r.apply_central_impulse((Vector3(to.x, 0, to.z).normalized() * 3.0 + Vector3.UP * 1.5) * r.mass)
		_shoved[r.peer_id] = _now
		game.fx("poof", r.global_position, 0.4)


func on_slap(a, b) -> void:
	if b.has_meta("is_player"):
		_slapped_by[b.peer_id] = [a.peer_id, _now]
		_shoved[b.peer_id] = _now


# ------------------------------------------------------------------ noise

## A noise: everyone hears the sound; each IT within range gets a ping; loud ones can startle.
## Returns true if it startled someone.
func _noise(kind: String, pos: Vector3, src := 0) -> bool:
	var n: Array = NOISE[kind]
	if str(n[3]) != "":
		_sound(n[3], pos, n[4], n[5])
	var startled := false
	for pid in _it:
		var s: Dictionary = _it[pid]
		var d: float = _flat(pos - s["seat"]).length()
		if d > float(n[0]):
			continue
		var heard: Array = s["heard"]
		heard.append({"t": _now, "pos": pos, "kind": kind})
		if heard.size() > 8:
			heard.pop_front()
		s["pings"] = int(s["pings"]) + 1
		_send_to(pid, "_c_ping", [str(n[2]), pos, bool(n[1]), room_of(pos)])
		if Net.lab != "" and src != 0:
			var key := "_heard_%d_%s" % [src, kind]
			lab_m[key] = int(lab_m.get(key, 0)) + 1
		if bool(n[1]) and d <= STARTLE_R and _startle(pid, pos):
			startled = true
	if kind == "crash" and Net.lab == "gn_noise":
		lab_m["crash"] = int(lab_m.get("crash", 0)) + 1
		lab_m["_crash_t"] = round_time - round_left
		lab_m["_crash_pos"] = pos
	return startled


func _tick_raiders(dt: float) -> void:
	for r in _raiders():
		var pid: int = r.peer_id
		var rs := _rsd(pid)
		var b: int = int(game.inputs.get(pid, {}).get("b", 0))
		var pressed: int = b & ~int(rs["prev"])
		rs["prev"] = b
		var hv := _hv(r)
		var ground := _grounded(r)
		if not ground:
			rs["air"] = float(rs["air"]) + dt
		else:
			if float(rs["air"]) > 0.5 and r.knocked <= 0.0:
				_noise("thump", r.global_position, pid)
			rs["air"] = 0.0
		if (b & 16) and hv > SPRINT_NOISE and ground:
			rs["step"] = float(rs["step"]) - dt
			if float(rs["step"]) <= 0.0:
				rs["step"] = STEP_GAP
				_noise("step", r.global_position, pid)
		else:
			rs["step"] = STEP_GAP * 0.5
		rs["creak"] = float(rs["creak"]) - dt
		if ground and hv > CREAK_SPEED and float(rs["creak"]) <= 0.0 and _on_creak(r.global_position):
			rs["creak"] = 0.45
			_noise("creak", r.global_position, pid)
		# Voice chat: talking loudly near her chair fills a wake-up meter. Full = a ping; if it was a
		# shout, she startles awake (her own cooldown applies). Bots never talk.
		var lv := voice_level(pid)
		var near_it := false
		for ip in _it:
			if _flat(r.global_position - _it[ip]["seat"]).length() <= TALK_HEAR:
				near_it = true
		if lv > TALK_LOUD and near_it:
			rs["talk"] = float(rs.get("talk", 0.0)) + dt / TALK_FILL * minf(lv / TALK_LOUD, 3.0)
			rs["talk_peak"] = maxf(float(rs.get("talk_peak", 0.0)), lv)
		else:
			rs["talk"] = maxf(0.0, float(rs.get("talk", 0.0)) - TALK_DRAIN * dt)
		if float(rs.get("talk", 0.0)) >= 1.0:
			var shout := float(rs.get("talk_peak", 0.0)) >= TALK_SHOUT
			rs["talk"] = 0.0
			rs["talk_peak"] = 0.0
			_noise("shout" if shout else "chatter", r.global_position, pid)
		# Cookie jar: hold grab next to it.
		rs["jcd"] = float(rs["jcd"]) - dt
		var near_jar := _near_jar(r.global_position) != Vector3.INF
		# At the jar, {grab} means "a cookie", not "the cousin in front of me": let go of people there.
		var gt = r.grab_target
		if near_jar and gt != null and is_instance_valid(gt) and gt.has_meta("is_player") and r.has_method("_release"):
			r._release()
			if "grab_lock" in r:
				r.grab_lock = true
		# (Holding a cousin by accident still counts: the cookie replaces whatever you were holding.)
		if (b & 2) and near_jar and _held_cookie(r) == null and r.knocked <= 0.0 and float(rs["jcd"]) <= 0.0:
			rs["jar"] = float(rs["jar"]) + dt
			if float(rs["jar"]) >= JAR_HOLD:
				rs["jar"] = 0.0
				rs["jcd"] = 0.8
				_take_cookie(r)
		else:
			rs["jar"] = 0.0
		# Eat the evidence.
		var c = _held_cookie(r)
		if c != null and (pressed & 8):
			_cookies.erase(c.eid)
			game.despawn(c.eid)
			eaten[pid] = int(eaten.get(pid, 0)) + 1
			game.announce("%s ate the evidence. Nom." % r.pname)
			_sound("grab", r.global_position, 0.5, 0.7)


## The cookie jars open this round (the second only with JAR2_FROM+ players).
func _jars() -> Array:
	return [JAR, JAR2] if _jar2 >= 0 else [JAR]


func _near_jar(pos: Vector3) -> Vector3:
	for j in _jars():
		if _flat(pos - j).length() <= JAR_R:
			return j
	return Vector3.INF


func _take_cookie(r) -> void:
	var at: Vector3 = r.global_position + r.aim_flat * 0.7 + Vector3.UP * 0.1
	at.y = maxf(at.y, 1.1)
	var c = game.spawn("prop", at, {"name": "Cookie", "parts": [
		{"shape": "cyl", "radius": 0.22, "height": 0.07, "color": COOKIE},
		{"shape": "sphere", "radius": 0.04, "offset": Vector3(0.08, 0.04, 0.02), "color": Color(0.3, 0.17, 0.1), "nocol": true},
		{"shape": "sphere", "radius": 0.04, "offset": Vector3(-0.06, 0.04, 0.07), "color": Color(0.3, 0.17, 0.1), "nocol": true},
		{"shape": "sphere", "radius": 0.04, "offset": Vector3(-0.03, 0.04, -0.09), "color": Color(0.3, 0.17, 0.1), "nocol": true}],
		"mass": 0.6, "fragility": 0.0, "bounce": 0.1, "adamp": 6.0})   # damped: a light disc held off-centre spins out of your hands
	c.set_meta("cookie", true)
	c.set_meta("last_toucher", r.peer_id)
	_cookies.append(c.eid)
	if r.grab_target != null and r.has_method("_release"):
		r._release()
	if r.has_method("_grab") and r.grab_target == null:
		r._grab(c)   # straight into their hands (the engine's hold-to-grab would also find it)
		if r.grab_target == c and "grab_local" in r:
			r.grab_local = Vector3.ZERO   # held by its middle: steady
	var jat := _near_jar(r.global_position)
	_noise("clink", JAR if jat == Vector3.INF else jat, r.peer_id)
	while _cookies.size() > MAX_COOKIES:
		var old = game.entities.get(_cookies[0])
		_cookies.pop_front()
		if old != null and is_instance_valid(old) and int(old.get_meta("grabbers", 0)) == 0:
			game.despawn(old.eid)


func _tick_cookies() -> void:
	var keep: Array = []
	for id in _cookies:
		var c = game.entities.get(id)
		if c == null or not is_instance_valid(c):
			continue
		if in_fort(c.global_position) and int(c.get_meta("grabbers", 0)) == 0:
			_deliver(c)
			continue
		keep.append(id)
	_cookies = keep
	for r in _raiders():
		var c = _held_cookie(r)
		if c != null and in_fort(r.global_position):
			_cookies.erase(c.eid)
			_deliver(c)


func _deliver(c) -> void:
	var who: int = int(c.get_meta("last_toucher", 0))
	game.despawn(c.eid)
	cookies += 1
	_tot_cookies += 1
	if who != 0:
		delivered[who] = int(delivered.get(who, 0)) + 1
		add_points(who, 1)
	_sound("grab", FORT_C + Vector3.UP, 1.0, 1.2)
	game.announce("+1 COOKIE   %s   (%d / %d)" % [_nm(who) if who != 0 else "Somebody", cookies, target])
	if Net.lab == "gn_run":
		var dl: Array = lab_m.get("_deliv", [])
		dl.append(round_time - round_left)
		lab_m["_deliv"] = dl


func _tick_props() -> void:
	for id in _noisy.keys():
		var pr = game.entities.get(id)
		if pr == null or not is_instance_valid(pr):
			_noisy.erase(id)
			continue
		var info: Dictionary = _noisy[id]
		var up: float = pr.global_basis.y.dot(Vector3.UP)
		if up < 0.4 and not info["tipped"]:
			info["tipped"] = true
			_crash(pr)
		elif up > 0.8:
			info["tipped"] = false
	for id in _cats:
		var cat = game.entities.get(id)
		if cat == null or not is_instance_valid(cat):
			continue
		var cs: Dictionary = _cat_st[id]
		var held := int(cat.get_meta("grabbers", 0)) > 0
		if held and not cs["held"]:
			_hiss(cat, false)
		if not held and cs["held"]:
			cs["thrown"] = true   # let go: a hard landing now is a throw
			cs["thrown_t"] = _now
		cs["held"] = held
		if cs["thrown"] and _now - float(cs.get("thrown_t", 0.0)) > 2.0:
			cs["thrown"] = false
		for r in _raiders():
			if _flat(r.global_position - cat.global_position).length() < 0.8 and _hv(r) > 2.0:
				_hiss(cat, true)
				break
		cs["creak_t"] = float(cs["creak_t"]) - 1.0 / 60.0
		if _hv(cat) > CREAK_SPEED and float(cs["creak_t"]) <= 0.0 and _on_creak(cat.global_position):
			cs["creak_t"] = 0.6
			_noise("creak", cat.global_position)


func _hiss(cat, loud: bool) -> void:
	var cs: Dictionary = _cat_st[cat.eid]
	if _now - float(cs["hiss_t"]) < 1.5:
		return
	cs["hiss_t"] = _now
	var startled := _noise("hiss" if loud else "mrrp", cat.global_position)
	if loud and startled and cs["thrown"]:
		var who: int = int(cat.get_meta("last_toucher", 0))
		if who != 0:
			wrangler[who] = int(wrangler.get(who, 0)) + 1


func _crash(pr) -> void:
	var info = _noisy.get(pr.eid)
	if info == null or _now - float(info["crash_t"]) < 3.0:
		return
	info["crash_t"] = _now
	var who: int = int(pr.get_meta("last_toucher", 0))
	if who != 0 and not is_it(who):
		clumsy[who] = int(clumsy.get(who, 0)) + 1
	_noise("crash", pr.global_position, who)


func on_prop_jolt(prop, dv: float) -> void:
	if phase != "play" or dv < 3.0 or int(prop.get_meta("grabbers", 0)) > 0:
		return
	if prop.has_meta("cat"):
		if dv > 4.0:
			_hiss(prop, true)
		return
	if not (prop.has_meta("cookie") or _noisy.has(prop.eid)):
		return
	if _now - float(_jolt_t.get(prop.eid, -10.0)) < 0.5:
		return
	_jolt_t[prop.eid] = _now
	_noise("clatter", prop.global_position, int(prop.get_meta("last_toucher", 0)))


func on_prop_damaged(prop, dollars: float, who: int) -> void:
	super.on_prop_damaged(prop, dollars, who)
	if phase == "play" and dollars > 0.0 and _noisy.has(prop.eid):
		_crash(prop)


func on_prop_fell(prop) -> void:
	_cookies.erase(prop.eid)
	super.on_prop_fell(prop)


# ------------------------------------------------------------------ HUD and results

func _state_word(st: String, tl: float) -> String:
	match st:
		"deep": return "deep sleep (%d)" % ceili(tl)
		"nap": return "zzz"
		"stir", "snort": return "HM?!"
		"look": return "EYES OPEN"
		"cool": return "...zzz"
	return "zzz"


func round_lines() -> Array:
	# Only what you need now (owner): the cookie count. Her state shows over her chair.
	return ["COOKIES %d / %d" % [cookies, target]]


func extra_results() -> Array:
	var lines: Array = []
	award(lines, delivered, "Cookie Monster: %s (%d cookies)", "fame")
	award(lines, catches, "Eagle-Eyed Granny: %s (%d busted)", "fame")
	award(lines, hidden_s, "Hiding in Plain Sight: %s (%d s)", "fame")
	award(lines, wrangler, "Cat Wrangler: %s (%d)", "fame")
	award(lines, busted, "Sent to Bed: %s (%d times)", "shame")
	award(lines, snitch, "Snitch: %s (%d)", "shame")
	award(lines, eaten, "Ate the Evidence: %s (%d)", "shame")
	award(lines, clumsy, "Clumsy: %s (%d crashes)", "shame")
	lines.append(house_name())   # (the card's details, hold Tab: --gn-seed=N builds this house again)
	return lines


func on_spectator_joined(pid: int) -> void:
	LevelSeed.send(self, pid, level_seed)


## "House 482913" (--gn-seed=482913 builds it again) or "Classic house".
func house_name() -> String:
	return LevelSeed.label(level_seed, "House")


## The how-to-play card (Tab), with the house's number small in its corner chip (no line on the screen).
func tab_card() -> Dictionary:
	if level_seed < 0:
		return {}
	var c: Dictionary = (META.card as Dictionary).duplicate(true)
	c["id"] = "grandmas_nap:%d" % level_seed
	c["title"] = title if title != "" else str(META.name)
	c["team"] = "%s  ·  %s" % [str(META.card.team), house_name()]
	return c


func _broadcast_state() -> void:
	var d := {"its": [], "st": [], "yaw": [], "seat": [], "tl": [], "cookies": cookies, "target": target,
		"restless": restless, "ph": phase, "el": round_time - round_left, "j2": _jar2 >= 0}
	for pid in _it:
		var s: Dictionary = _it[pid]
		d["its"].append(pid)
		d["st"].append(s["st"] if phase == "play" else "deep")
		d["yaw"].append(s["yaw"])
		d["seat"].append(s["seat"])
		d["tl"].append(s["t"] if phase == "play" else DEEP_SLEEP + _phase_t)
	_fx_all("_c_state", [d])


# ================================================================== bots

func bot_input(pid: int, t: float) -> Dictionary:
	var p = _player(pid)
	if p == null:
		return {}
	if _it.has(pid):
		return _bot_it(pid, t)
	return _bot_raider(pid, p, t)


func _any_awake() -> bool:
	for pid in _it:
		if _it[pid]["st"] in ["stir", "look", "snort"]:
			return true
	return false


func _bot_raider(pid: int, p, t: float) -> Dictionary:
	if phase != "play" or p.knocked > 0.0:
		return {}
	if not _bs.has(pid) or not _bs[pid].has("route"):
		_bs[pid] = {"route": pid % 2, "i": 0, "dir": 1, "last": p.global_position, "stk_t": 0.0}
	var bs: Dictionary = _bs[pid]
	var route: Array = routes[bs["route"]]
	var holding = _held_cookie(p)
	var b := 0
	var pos: Vector3 = p.global_position
	if bs["dir"] == -1 and holding == null:
		bs["dir"] = 1   # dropped it (or delivered): back to the jar
		if int(bs["i"]) <= 0:
			bs["i"] = 1
	var i: int = clampi(bs["i"], 0, route.size() - 1)
	var tgt: Vector3 = route[i]
	if i == route.size() - 1:
		tgt = Vector3(KITCHEN_X + 2.0 + (pid % 3) * 0.45 + (kitchen_safe - 1) * (2.5 / 3.0), 0, -6.35)   # each bot its own spot at the counter (by the silent column)
	var m := Vector2.ZERO
	var to := _flat(tgt - pos)
	bs["detour_t"] = float(bs.get("detour_t", 0.0)) - 1.0 / 60.0
	var at_jar := _flat(JAR - pos).length() < JAR_R - 0.1
	if bs["dir"] == 1 and i == route.size() - 1 and at_jar:
		var crowded := false
		var away := Vector3.ZERO
		for r in _raiders():
			var d: Vector3 = r.global_position - pos
			if r != p and d.length() < 1.2 and _flat(d).normalized().dot(_flat(JAR - pos).normalized()) > 0.3:
				crowded = true   # someone between me and the jar
				away = r.global_position
		for id in _cookies:
			var ck = game.entities.get(id)
			if ck != null and is_instance_valid(ck) and int(ck.get_meta("grabbers", 0)) > 0 and ck.global_position.distance_to(pos) < 1.8:
				crowded = true   # a cousin's cookie within reach: grabbing now would steal it
				away = ck.global_position
		if not crowded:
			b |= 2   # at the jar: hold grab (polite bots wait so they don't grab a cousin instead)

		if holding != null:
			bs["dir"] = -1
			bs["i"] = route.size() - 2
	elif to.length() < 0.45 and not (bs["dir"] == 1 and i == route.size() - 1):
		bs["i"] = clampi(i + int(bs["dir"]), 0, route.size() - 1)
	elif float(bs["detour_t"]) > 0.0:
		m = _flat(bs["detour"] - pos).limit_length(1.0)   # sidestepping something we got stuck on
	else:
		m = to.normalized()
		if bs["dir"] == 1 and tgt.x > 11.2 and pos.x < 11.2:
			var inside := 0
			for r in _raiders():
				if r != p and room_of(r.global_position) == "Kitchen":
					inside += 1
			if inside >= 2:
				m = Vector2.ZERO   # the kitchen is full: wait outside so the cookie carriers can get out
		if bs["dir"] == 1 and i == route.size() - 1 and _flat(JAR - pos).length() < 3.6:
			for r in _raiders():
				if r != p and _flat(JAR - r.global_position).length() < 2.0:
					m = Vector2.ZERO   # someone's at the jar: queue here (the counter is a tight spot)
					break
	if holding != null:
		b |= 2   # keep holding it
	if _old_bot_lab():
		var reckless := pid % 4 == 2   # one bot in four doesn't freeze reliably, so tests see busts
		if _any_awake() and not (reckless and fmod(t, 4.0) < 2.0):
			m = Vector2.ZERO
		elif holding == null and not _any_awake() and m != Vector2.ZERO:
			b |= 16
	else:
		# Freeze when an awake (or stirring) Grandma's wedge covers me, after my reaction time; otherwise keep
		# going (freezing for every stir anywhere in the house stalled 12-player rounds at 2 cookies).
		# Sprint only out of her earshot (sharp kids) or anywhere (sloppy ones).
		var sk := BotBrain.skill(pid)
		var watched := _bot_watched(pos, sk >= 0.6)
		if not watched:
			bs["seen_t"] = -1.0
		elif float(bs.get("seen_t", -1.0)) < 0.0:
			bs["seen_t"] = _now
			# Not watching her this time (looking at the cookie, a cousin, the cat): a sloppy kid notices late.
			# (a busier house, more cousins in the way: more lapses; two of them in it: kids keep a closer eye out)
			var busy: float = 0.15 + 0.04 * maxi(0, _raiders().size() - 2) if _it.size() < 2 else 0.0
			bs["lapse"] = 1.2 if randf() < busy + (1.0 - sk) * (0.5 if _it.size() < 2 else 0.2) else 0.0
		if watched and _now - float(bs["seen_t"]) >= BotBrain.reaction(pid) + float(bs.get("lapse", 0.0)):
			m = Vector2.ZERO
		elif holding == null and m != Vector2.ZERO and not watched and (sk < 0.5 or _bot_far_from_its(pos, HEAR_CREAK + 1.0)):
			b |= 16
	var tj := _flat(JAR - pos)
	var a := Vector3(m.x, 0, m.y) if m != Vector2.ZERO else Vector3(tj.x, 0, tj.y).normalized()
	if randf() < 0.05 / 60.0 and _flat(JAR - pos).length() > 2.5:
		for r in _raiders():
			if r != p and r.global_position.distance_to(pos) < 1.2:
				b |= 4
				a = (r.global_position - pos).normalized()
				break
	bs["stk_t"] = float(bs["stk_t"]) + 1.0 / 60.0
	if float(bs["stk_t"]) >= 2.0:
		bs["stk_t"] = 0.0
		if m != Vector2.ZERO and pos.distance_to(bs["last"]) < 0.3:
			b |= 1
			if int(bs["i"]) == route.size() - 1:
				bs["i"] = route.size() - 2   # jammed at the jar: back off and try again
			else:
				# Stuck on furniture (the grandfather clock loves this): sidestep for a moment.
				var side := Vector2(-to.y, to.x).normalized() * (1.0 if randf() < 0.5 else -1.0)
				var back := -to.normalized() * 0.5
				bs["detour"] = pos + Vector3(side.x + back.x, 0, side.y + back.y) * 1.2
				bs["detour_t"] = 0.8
		bs["last"] = pos
	return {"m": m, "r": m, "a": a, "b": b}


## Where a bot Grandma (k = 0) and Grandpa (k = 1) look when nothing pings: the kids' ways past them.
const WATCH := [[Vector3(-4.5, 0, -4.25), Vector3(4.5, 0, -4.25), Vector3(0, 0, -6.5), Vector3(-3.0, 0, 2.5)],
	[Vector3(6.0, 0, 2.5), Vector3(11.0, 0, 2.5), Vector3(13.6, 0, -1.5)]]


## The old lab bots (pid-based recklessness, freeze for any stir): the gn_* labs were tuned on them.
func _old_bot_lab() -> bool:
	return Net.lab.begins_with("gn_") and Net.lab != "gn_bots"


## Could an awake (or stirring: it looks the same as a snort) Grandma see this spot? Her wedge on the floor
## shows where she looks, so a kid knows (a little margin, no line-of-sight test: kids play it safe).
## careful: anywhere in her range counts (she swivels fast toward a noise); else only her wedge.
func _bot_watched(pos: Vector3, careful := false) -> bool:
	for ip in _it:
		var s: Dictionary = _it[ip]
		if not (s["st"] in ["stir", "look", "snort"]):
			continue
		var fl := _flat(pos - s["seat"])
		if fl.length() > SIGHT_RANGE + 1.0:
			continue
		var fwd := _fwd(s["yaw"])
		if careful or fl.length() < 1.5 or absf(rad_to_deg(Vector2(fwd.x, fwd.z).angle_to(fl))) < CONE_HALF + 5.0:
			return true
	return false


func _bot_far_from_its(pos: Vector3, r: float) -> bool:
	for ip in _it:
		if _flat(pos - _it[ip]["seat"]).length() < r:
			return false
	return true


func _bot_it(pid: int, t: float) -> Dictionary:
	var s: Dictionary = _it[pid]
	if not _bs.has(pid) or not _bs[pid].has("next"):
		_bs[pid] = {"next": t + randf_range(2.0, 4.0)}
	var bs: Dictionary = _bs[pid]
	var heard: Array = s["heard"]
	var aim := _fwd(t * 0.5 + pid)
	if not _old_bot_lab():
		# No sound to go on: face where kids must pass (her room's doors / the hallway), a new one every few s.
		var pts: Array = WATCH[mini(_its.find(pid), WATCH.size() - 1)] if _its.find(pid) >= 0 else WATCH[0]
		if t >= float(bs.get("watch_t", -1.0)):
			bs["watch_t"] = t + randf_range(2.5, 4.5)
			bs["watch_i"] = randi() % pts.size()
		var tw: Vector3 = (pts[int(bs.get("watch_i", 0))] as Vector3) - s["seat"]
		tw.y = 0.0
		if tw.length() > 0.1:
			aim = tw.normalized()
	var ping = null
	if not heard.is_empty() and _now - float(heard[-1]["t"]) < 3.0:
		ping = heard[-1]
		var to: Vector3 = ping["pos"] - s["seat"]
		to.y = 0.0
		if to.length() > 0.1:
			aim = to.normalized()
	var b := 0
	if phase == "play":
		match s["st"]:
			"nap":
				var aligned: bool = ping != null and _now - float(ping["t"]) < 2.0 and absf(rad_to_deg(Vector2(_fwd(s["yaw"]).x, _fwd(s["yaw"]).z).angle_to(Vector2(aim.x, aim.z)))) < 30.0
				if aligned and (_old_bot_lab() or _now - float(ping["t"]) >= BotBrain.reaction(pid) * 0.7):
					b |= 8
				elif t >= float(bs["next"]):
					bs["next"] = t + (randf_range(4.0, 6.0) if _old_bot_lab() else randf_range(2.5, 4.5))
					b |= 1 if randf() < 0.15 else 8
			"look":
				if float(s["look_t"]) >= 1.5:
					b |= 8
		if float(s["cane"]) <= 0.0:
			for r in _raiders():
				var to: Vector3 = r.global_position - s["seat"]
				if _flat(to).length() < 2.4 and absf(rad_to_deg(Vector2(_fwd(s["yaw"]).x, _fwd(s["yaw"]).z).angle_to(_flat(to)))) < CANE_ARC:
					b |= 4
					break
	return {"m": Vector2.ZERO, "r": Vector2.ZERO, "a": aim, "b": b}


# ================================================================== labs

func _ts() -> float:
	return round_time - round_left


func _bot(k: int):
	return _player(900 + k)


func _place(k: int, pos: Vector3) -> void:
	var b = _bot(k)
	if b != null:
		respawn(b, pos)


## Scripted inputs (after the bots, before Grandma's inputs are read).
func _lab_drive(_dt: float) -> void:
	if not Net.lab.begins_with("gn_"):
		return
	var ts := _ts() if phase == "play" else -1.0
	var still := {"m": Vector2.ZERO, "r": Vector2.ZERO, "a": Vector3(0, 0, -1), "b": 0}
	match Net.lab:
		"gn_rules":
			game.inputs[1] = still.duplicate()
			for k in 2:
				game.inputs[900 + k] = still.duplicate()
		"gn_seat":
			var yaw := 0.0
			if ts > 0.5:
				yaw = clampf(ts - 0.5, 0.0, 1.0) * PI
			var b := 2 if ts > 2.0 and ts < 3.0 else 0
			for k in [[4.5, 8], [5.5, 4], [7.5, 1], [8.2, 8]]:
				if ts >= k[0] and ts < k[0] + 0.05:
					b |= k[1]
			game.inputs[1] = {"m": Vector2(1, 0), "r": Vector2(1, 0), "a": _fwd(yaw), "b": b | 16}
		"gn_catch":
			var b := 8 if ts >= 4.5 and ts < 4.55 else 0
			game.inputs[1] = {"m": Vector2.ZERO, "r": Vector2.ZERO, "a": _fwd(deg_to_rad(30.0)), "b": b}
			for k in 4:
				game.inputs[900 + k] = still.duplicate()
			if ts < 0.0:
				return
			if not lab_m.has("_placed"):
				lab_m["_placed"] = true
				_place(0, Vector3(-1.3, 1.0, -3.7))
				_place(1, Vector3(-1.3, 1.0, -5.0))
				_place(2, Vector3(0, 0, -1.5) + _catch_u() * 4.6 + Vector3.UP)
				_place(3, Vector3(-1.3, 1.0, -5.8))
			if ts >= 4.6 and ts < 6.0:
				game.inputs[900] = {"m": Vector2(0.3, 0), "a": Vector3(1, 0, 0), "b": 0}
			if ts >= 4.3 and ts < 7.5:
				var c = _bot(2)
				var d: Vector3 = (c.global_position - Vector3(0, 0, -1.5)) if c != null else Vector3.ZERO
				var dist := Vector2(d.x, d.z).length()
				var out := 1.0 if int(lab_m.get("_c_dir", 1)) == 1 else -1.0
				if dist > 4.95:
					lab_m["_c_dir"] = -1
				elif dist < 4.6:
					lab_m["_c_dir"] = 1
				var u := _catch_u()
				game.inputs[902] = {"m": Vector2(u.x, u.z) * 0.25 * out, "a": u, "b": 0}
			if ts >= 6.5 and ts < 6.55:
				game.inputs[903] = {"m": Vector2.ZERO, "a": Vector3(0, 0, 1), "b": 4}
			else:
				game.inputs[903] = {"m": Vector2.ZERO, "a": Vector3(0, 0, 1), "b": 0}
		"gn_noise":
			game.inputs[1] = {"m": Vector2.ZERO, "r": Vector2.ZERO, "a": Vector3(0, 0, -1), "b": 0}
			for k in 3:
				game.inputs[900 + k] = still.duplicate()
			if ts < 0.0:
				return
			if not lab_m.has("_placed"):
				lab_m["_placed"] = true
				_place(0, Vector3(-7.0, 1.0, 2.5))
				_place(1, Vector3(-8.0, 1.0, -2.0))
				_place(2, Vector3(-1.6, 1.0, -3.4))
			if ts >= 4.5 and ts < 6.5:
				game.inputs[900] = {"m": Vector2(1, 0), "a": Vector3(1, 0, 0), "b": 16}
			if ts >= 6.8 and not lab_m.has("_f_start"):
				lab_m["_f_start"] = true
				lab_m["_f_i"] = 0
				var sp: Array = silent_path(path_rows)
				_place(1, Vector3(HALL_X0 - 0.6, 1.0, (sp[0] as Vector3).z))
			if lab_m.has("_f_start"):
				var sp: Array = silent_path(path_rows)
				var fi: int = lab_m["_f_i"]
				var f = _bot(1)
				if fi < sp.size() and f != null:
					var to := _flat(sp[fi] - f.global_position)
					if to.length() < 0.25:
						lab_m["_f_i"] = fi + 1
					game.inputs[901] = {"m": to.normalized() * 0.35, "a": Vector3(to.x, 0, to.y).normalized(), "b": 0}
				else:
					lab_m["_f_done"] = true
			if ts >= 9.0 and ts < 9.6:
				game.inputs[902] = {"m": Vector2(0, 1), "a": Vector3(0, 0, 1), "b": 16}
		"gn_run":
			game.inputs[1] = {"m": Vector2.ZERO, "r": Vector2.ZERO, "a": Vector3(0, 0, -1), "b": 0}
			if _bs.has(900):
				_bs[900]["route"] = 0 if round_n == 1 else 1
		"gn_win":
			game.inputs[1] = {"m": Vector2.ZERO, "r": Vector2.ZERO, "a": Vector3(0, 0, -1), "b": 0}
			if round_n >= 2:
				for k in 3:
					game.inputs[900 + k] = still.duplicate()


func _catch_u() -> Vector3:
	return Vector3(-2.6, 0, -2.7).normalized()   # from Grandma's seat through the grandfather clock


func _lab_measure(_dt: float) -> void:
	if OS.get_environment("GN_DEBUG") != "" and fmod(_ts(), 3.0) < 1.0 / 60.0:
		var parts: Array = []
		for r in _raiders():
			var bs: Dictionary = _bs.get(r.peer_id, {})
			parts.append("%s(%.1f,%.1f) i%s d%s %s%s" % [r.pname, r.global_position.x, r.global_position.z, bs.get("i", "-"), bs.get("dir", "-"), "C" if _held_cookie(r) != null else "", "K" if r.knocked > 0 else ""])
		print("DBG t=%.0f %s" % [_ts(), "  ".join(PackedStringArray(parts))])
	if not Net.lab.begins_with("gn_"):
		return
	var ts := _ts()
	match Net.lab:
		"gn_rules":
			_lab_rules(ts)
		"gn_seat":
			var s = _it.get(1)
			var p = _player(1)
			if s == null or p == null:
				return
			var v = s["veh"]
			lab_m["drift_m"] = maxf(float(lab_m.get("drift_m", 0.0)), v.global_position.distance_to(s["seat"]))
			lab_m["drift_m"] = maxf(float(lab_m["drift_m"]), _flat(p.global_position - s["seat"]).length())
			if p.vehicle != v:
				lab_m["ejected"] = true
			if s["st"] == "look":
				lab_m["looked"] = true
			if s["st"] == "snort":
				lab_m["snorted"] = true
			if ts >= 9.0:
				lab_m["seated"] = p.vehicle == v
				var ok: bool = float(lab_m["drift_m"]) < 0.15 and float(lab_m.get("swivel_degps", 0.0)) <= 155.0 and lab_m["seated"] and not lab_m.get("ejected", false) and lab_m.get("looked", false)
				lab_m["result"] = "ok" if ok else "FAIL"
				lab_report()
		"gn_catch":
			if ts >= 8.5:
				var bl: Array = lab_m.get("_busts", [])
				var cm := 0
				var cs := 0
				var ch := 0
				var bs := false
				for e in bl:
					match int(e[0]):
						900: cm += 1
						901:
							if float(e[1]) < 6.5:
								cs += 1
							else:
								bs = true
						902: ch += 1
				lab_m["caught_moving"] = cm
				lab_m["caught_still"] = cs
				lab_m["caught_hidden"] = ch
				lab_m["slapped_busted"] = bs
				lab_m["snitch"] = int(snitch.get(903, 0))
				# (review 3.21 S2: a kid slapped into motion is spared for SHOVE_GRACE, as the card says; was: busted + Snitch)
				var ok := cm == 1 and cs == 0 and ch == 0 and not bs and int(lab_m["snitch"]) == 0
				lab_m["result"] = "ok" if ok else "FAIL"
				lab_report()
		"gn_noise":
			if lab_m.has("_crash_t") and not lab_m.has("turn_err_deg") and ts >= float(lab_m["_crash_t"]) + 0.6:
				var s: Dictionary = _it[1]
				var to: Vector3 = lab_m["_crash_pos"] - s["seat"]
				lab_m["turn_err_deg"] = absf(rad_to_deg(wrapf(_yaw_of(to) - float(s["yaw"]), -PI, PI)))
			if (lab_m.get("_f_done", false) and ts >= 12.0) or ts >= 25.0:
				lab_m["pings_sprint"] = int(lab_m.get("_heard_900_step", 0))
				var silent := 0
				for k in lab_m.keys():
					if str(k).begins_with("_heard_901_"):
						silent += int(lab_m[k])
				lab_m["pings_silent"] = silent
				lab_m["f_path_done"] = lab_m.get("_f_done", false)
				lab_m["crash"] = int(lab_m.get("crash", 0))
				lab_m["startled"] = int(lab_m.get("startled", 0))
				var te: float = lab_m.get("turn_err_deg", 999.0)
				var ok: bool = lab_m["pings_sprint"] >= 2 and silent == 0 and lab_m["f_path_done"] and lab_m["crash"] == 1 and lab_m["startled"] == 1 and te <= 20.0
				lab_m["result"] = "ok" if ok else "FAIL"
				lab_report()
		"gn_scale":
			pass


func _lab_round_end(winners: Array) -> void:
	if not Net.lab.begins_with("gn_"):
		return
	var who := "none"
	if not winners.is_empty():
		who = "it" if is_it(winners[0]) else "crowd"
	match Net.lab:
		"gn_bots":
			# Bots only (docs/designs/bots.md; --gn-lab-n=N players, default 6): Grandma rotates; every round the kids
			# really raid (cookies home) and Grandma really catches someone over the match.
			lab_m["players"] = everyone().size()
			lab_m["target"] = target
			lab_m["r%d" % round_n] = "%s %d/%d cookies, %d s" % [who, cookies, target, int(_ts())]
			lab_m["kid_rounds"] = int(lab_m.get("kid_rounds", 0)) + (1 if who == "crowd" else 0)
			lab_m["grandma_rounds"] = int(lab_m.get("grandma_rounds", 0)) + (1 if who == "it" else 0)
			if round_n >= ROUNDS:
				lab_m["cookies"] = _tot_cookies
				lab_m["busts"] = _tot_busts
				lab_m["match_winners"] = match_winners().size()
				var ok: bool = _tot_cookies >= 3 and _tot_busts >= 1
				lab_m["result"] = "ok" if ok else "FAIL"
				if not ok:
					lab_m["FAIL"] = "bot kids should bring cookies home and bot Grandmas should catch somebody"
				lab_report()
		"gn_run":
			var dl: Array = lab_m.get("_deliv", [])
			var key := "living" if round_n == 1 else "hallway"
			lab_m["cookies_round_" + key] = dl.size()
			lab_m["trip_s_" + key] = snappedf(dl[0], 0.1) if not dl.is_empty() else -1.0
			lab_m["avg_s_" + key] = snappedf(dl[-1] / dl.size(), 0.1) if not dl.is_empty() else -1.0
			lab_m["_deliv"] = []
			if round_n >= 2:
				var ok: bool = int(lab_m["cookies_round_living"]) >= 1 and int(lab_m["cookies_round_hallway"]) >= 1
				lab_m["result"] = "ok" if ok else "FAIL"
				lab_report()
		"gn_win":
			lab_m["r%d_winner" % round_n] = who
			lab_m["r%d_t" % round_n] = snappedf(_ts(), 0.1)
			lab_m["r%d_cookies" % round_n] = cookies
			if round_n >= 2:
				var ok: bool = lab_m["r1_winner"] == "crowd" and float(lab_m["r1_t"]) < round_time and lab_m["r2_winner"] == "it"
				lab_m["result"] = "ok" if ok else "FAIL"
				lab_report()
		"gn_scale":
			lab_m["its"] = _its.size()
			var n_rec := 0
			for id in _recliners:
				if game.entities.has(id):
					n_rec += 1
			lab_m["recliners"] = n_rec
			lab_m["target"] = target
			lab_m["players"] = everyone().size()
			var pings: Array = []
			for pid in _it:
				pings.append(int(_it[pid]["pings"]))
			lab_m["pings"] = pings
			lab_m["cookies"] = cookies
			lab_m["busts"] = _tot_busts
			lab_m["winner"] = who
			lab_m["grandma_won"] = 1 if who == "it" else 0
			lab_m["kids_won"] = 1 if who == "crowd" else 0
			lab_m["house"] = level_seed
			lab_m["t"] = snappedf(_ts(), 0.1)
			var both: bool = pings.size() == 2 and pings.min() > 0
			var ok: bool = lab_m["its"] == 2 and n_rec == 2 and target == target_for(10, 2) and both and _ts() <= round_time + 3.0
			lab_m["result"] = "ok" if ok else "FAIL"
			lab_report()


# ================================================================== client side

@rpc("authority", "call_remote", "unreliable_ordered")
func _c_state(d: Dictionary) -> void:
	_cl = d


@rpc("authority", "call_remote", "reliable")
func _c_ping(text: String, pos: Vector3, loud: bool, room: String) -> void:
	_pings.append({"text": text, "pos": pos, "loud": loud, "room": room, "t": 0.0})
	if _pings.size() > 10:
		_pings.pop_front()


@rpc("authority", "call_remote", "unreliable")
func _c_sound(event: String, pos: Vector3, size: float, pitch: float) -> void:
	Audio.at(event, pos, size, pitch)


@rpc("authority", "call_remote", "reliable")
func _c_startle(yaw: float) -> void:
	if game != null and game.rig != null:
		game.rig.yaw = yaw


@rpc("authority", "call_remote", "reliable")
func _c_flash(text: String) -> void:
	_flash = text
	_flash_t = 1.6



func _my_it_index() -> int:
	if not multiplayer.has_multiplayer_peer():
		return -1
	return (_cl.get("its", []) as Array).find(Net.my_id())


func _cl_st(i: int) -> String:
	var a: Array = _cl.get("st", [])
	return str(a[i]) if i >= 0 and i < a.size() else "deep"


func _process(dt: float) -> void:
	if Net.lab == "gn_seed_client":
		_seed_client_tick()
	if Net.dedicated or game == null or _cl.is_empty():
		return
	_cl_t += dt
	var me := _my_it_index()
	_update_lids(me, dt)
	_update_cam(me)
	var its: Array = _cl.get("its", [])
	for i in its.size():
		_update_wedge(i)
		_update_tag(i, its[i])
	for i in range(its.size(), _wedges.size()):
		_wedges[i].visible = false
		_tags[i].visible = false


func _update_lids(me: int, dt: float) -> void:
	for p in _pings:
		p["t"] = float(p["t"]) + dt
	_pings = _pings.filter(func(p): return float(p["t"]) < 2.5)
	_flash_t -= dt
	if me < 0 or _cl.get("ph", "") == "done":
		if _lids != null:
			_lids.visible = false
		return
	if _lids == null:
		_lids = CanvasLayer.new()
		_lids.layer = 0
		add_child(_lids)
		_lid_ui = Lids.new()
		_lid_ui.mouse_filter = Control.MOUSE_FILTER_IGNORE
		_lid_ui.set_anchors_preset(Control.PRESET_FULL_RECT)
		_lids.add_child(_lid_ui)
	_lids.visible = true
	var st := _cl_st(me)
	var want := 1.0
	var tl: float = (_cl.get("tl", []) as Array)[me] if me < (_cl.get("tl", []) as Array).size() else 0.0
	if st == "stir":
		want = clampf(tl / STIR, 0.0, 1.0)
	elif st == "look":
		want = 0.0
	var ui = _lid_ui
	ui.alpha = lerpf(ui.alpha, want, 1.0 - exp(-(14.0 if want < ui.alpha else 4.0) * dt))
	var cam_yaw: float = game.rig.yaw if game.rig != null else 0.0
	var chair: float = (_cl.get("yaw", []) as Array)[me]
	var seat: Vector3 = (_cl.get("seat", []) as Array)[me]
	ui.chair_rel = wrapf(chair - cam_yaw, -PI, PI)
	ui.bands = st == "look"
	if game.cam != null:
		var vp := get_viewport().get_visible_rect().size
		var hf := atan(tan(deg_to_rad(game.cam.fov * 0.5)) * vp.x / maxf(vp.y, 1.0))
		ui.band_l = _screen_x(chair + deg_to_rad(CONE_HALF) - cam_yaw, hf, vp.x)
		ui.band_r = _screen_x(chair - deg_to_rad(CONE_HALF) - cam_yaw, hf, vp.x)
	var pl: Array = []
	for p in _pings:
		pl.append({"rel": wrapf(_yaw_of(p["pos"] - seat) - cam_yaw, -PI, PI), "loud": p["loud"],
			"text": "%s · %s" % [p["text"], p["room"]], "a": 1.0 - float(p["t"]) / 2.5})
	ui.pings = pl
	var role := "GRANDMA" if me == 0 else "GRANDPA"
	if _cl.get("ph", "") == "countdown":
		ui.title = "You're %s. Listen..." % role
	elif st == "deep":
		ui.title = "Deep sleep... (%d)" % ceili(tl)
	elif st in ["cool", "snort"]:
		ui.title = "Dozing..."
	else:
		ui.title = "z z z"
	ui.flash = _flash if _flash_t > 0.0 else ""
	ui.zt = _cl_t
	ui.queue_redraw()


static func _screen_x(rel: float, half_fov: float, w: float) -> float:
	rel = wrapf(rel, -PI, PI)
	if rel >= PI * 0.49:
		return -1.0
	if rel <= -PI * 0.49:
		return w + 1.0
	return w * 0.5 - tan(rel) / tan(half_fov) * w * 0.5


## Eyes open: her camera drops to eye level, so what she sees is what counts (no peeking over walls).
func _update_cam(me: int) -> void:
	var rig = game.rig
	if rig == null:
		return
	var open: bool = me >= 0 and _cl_st(me) in ["stir", "look"] and _cl.get("ph", "") == "play"
	if open:
		if _cam_saved == null:
			_cam_saved = [rig.pitch, rig.dist]
		rig.pitch = -6.0
		rig.dist = 0.6
	elif _cam_saved != null:
		rig.pitch = _cam_saved[0]
		rig.dist = _cam_saved[1]
		_cam_saved = null


func _exit_tree() -> void:
	if _cam_saved != null and game != null and game.rig != null:
		game.rig.pitch = _cam_saved[0]
		game.rig.dist = _cam_saved[1]


func _update_wedge(i: int) -> void:
	while _wedges.size() <= i:
		var mi := MeshInstance3D.new()
		mi.mesh = _fan_mesh(CONE_HALF, SIGHT_RANGE)
		var m := StandardMaterial3D.new()
		m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		m.cull_mode = BaseMaterial3D.CULL_DISABLED
		m.albedo_color = Color(1, 0.9, 0.2, 0.25)
		mi.material_override = m
		mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		add_child(mi)
		_wedges.append(mi)
		var tag := Build.label(self, "zzz", Vector3.ZERO, 48, Color(0.8, 0.85, 1.0))
		tag.no_depth_test = true
		_tags.append(tag)
	var w: MeshInstance3D = _wedges[i]
	var st := _cl_st(i)
	var seat: Vector3 = (_cl.get("seat", []) as Array)[i]
	w.position = Vector3(seat.x, 0.03, seat.z)
	w.rotation = Vector3(0, (_cl.get("yaw", []) as Array)[i], 0)
	var mat: StandardMaterial3D = w.material_override
	if st == "look":
		w.visible = true
		mat.albedo_color.a = 0.25
	elif st in ["stir", "snort"]:
		w.visible = sin(_cl_t * 30.0) > 0.0
		mat.albedo_color.a = 0.1
	else:
		w.visible = false


func _update_tag(i: int, pid: int) -> void:
	var tag: Label3D = _tags[i]
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p) or (multiplayer.has_multiplayer_peer() and pid == Net.my_id()):
		tag.visible = false   # (not over your own head: it would cover Grandma's screen)
		return
	tag.visible = true
	var st := _cl_st(i)
	tag.text = {"deep": "zzz", "nap": "zzz", "stir": "HM?!", "snort": "HM?!", "look": "EYES OPEN", "cool": "...zzz"}.get(st, "zzz")
	tag.modulate = Color(1, 0.35, 0.25) if st in ["look"] else (Color(1, 0.85, 0.3) if st in ["stir", "snort"] else Color(0.8, 0.85, 1.0))
	tag.global_position = Interp.drawn_pos(p) + Vector3.UP * 1.6


static func _fan_mesh(half_deg: float, length: float) -> ArrayMesh:
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var n := 12
	for k in n:
		var a0 := deg_to_rad(-half_deg + 2.0 * half_deg * k / n)
		var a1 := deg_to_rad(-half_deg + 2.0 * half_deg * (k + 1) / n)
		st.add_vertex(Vector3.ZERO)
		st.add_vertex(Vector3(-sin(a0), 0, -cos(a0)) * length)
		st.add_vertex(Vector3(-sin(a1), 0, -cos(a1)) * length)
	return st.commit()


# ------------------------------------------------------------------ prompts (client)

func _near(p, pos: Vector3, r: float) -> bool:
	return _flat(p.global_position - pos).length() <= r


func prompt_for(p) -> String:
	if _cl.is_empty():
		return ""
	var its: Array = _cl.get("its", [])
	if _cl.get("ph", "") == "play":
		for i in its.size():
			if _cl_st(i) in ["stir", "look", "snort"]:
				return "=FREEZE!"
	if (int(p.net_flags) & 2) and room_of(p.global_position) == "Bedroom":
		return "=GROUNDED"
	if int(p.net_flags) & 1:
		var c = game.entities.get(int(p.net_flags) >> 8)
		if c != null and is_instance_valid(c) and str(c.get("pname")) == "Cookie":
			return "=to the FORT    {slap} throw    {use} eat"
		return ""
	if _near(p, JAR, JAR_R) or (bool(_cl.get("j2", false)) and _near(p, JAR2, JAR_R)):
		return "=hold {grab} COOKIE"
	for s in _cl.get("seat", []):
		if _near(p, s, 2.6):
			return "="
	if _cl.get("ph", "") == "countdown" or float(_cl.get("el", 99.0)) < 6.0:
		return ""
	return ""


## Grandma is seated, so the engine asks for the driving prompt.
func drive_prompt_for(p) -> String:
	var i := (_cl.get("its", []) as Array).find(p.peer_id)
	if i < 0:
		return ""
	if _cl.get("ph", "") == "countdown":
		return "GRANDMA" if i == 0 else "GRANDPA"
	var tl: float = (_cl.get("tl", []) as Array)[i]
	match _cl_st(i):
		"deep": return "asleep %d s    {jump} snort" % ceili(tl)
		"nap": return "{use} open eyes    {jump} fake snort    {slap} cane"
		"stir", "look": return "{use} close eyes    {slap} cane"
	return "dozing %d s    {slap} cane" % ceili(tl)


## Grandma's eyelids: a dark screen with a ring of sound pings; side bands outside her cone when looking.
class Lids extends Control:
	var alpha := 1.0
	var bands := false
	var band_l := 0.0
	var band_r := 0.0
	var chair_rel := 0.0
	var pings: Array = []
	var title := ""
	var flash := ""
	var zt := 0.0

	func _draw() -> void:
		var sz := get_rect().size
		var f := ThemeDB.fallback_font
		var c := sz * 0.5
		if alpha > 0.01:
			draw_rect(Rect2(Vector2.ZERO, sz), Color(0.03, 0.03, 0.06, alpha))
		if bands:
			var dark := Color(0.02, 0.02, 0.04, 0.8)
			if band_l > 0.0:
				draw_rect(Rect2(0, 0, minf(band_l, sz.x), sz.y), dark)
			if band_r < sz.x:
				draw_rect(Rect2(maxf(band_r, 0.0), 0, sz.x - maxf(band_r, 0.0), sz.y), dark)
		var k := clampf(alpha * 1.4 - 0.2, 0.0, 1.0)
		if k > 0.01:
			var rad := 90.0
			draw_arc(c, rad, 0, TAU, 72, Color(1, 1, 1, 0.3 * k), 2.0, true)
			var cv := Vector2(-sin(chair_rel), -cos(chair_rel))
			draw_line(c + cv * (rad - 14), c + cv * (rad + 6), Color(1, 0.85, 0.3, k), 4.0)
			var captioned: Array = []
			for j in range(pings.size() - 1, -1, -1):
				var p: Dictionary = pings[j]
				var v := Vector2(-sin(p["rel"]), -cos(p["rel"]))
				var s := 1.6 if p["loud"] else 1.0
				var a: float = p["a"] * k
				var col := Color(1, 0.35, 0.25, a) if p["loud"] else Color(0.85, 0.9, 1.0, a)
				var perp := Vector2(-v.y, v.x)
				draw_colored_polygon(PackedVector2Array([c + v * (rad + 22 * s), c + v * rad + perp * 9 * s, c + v * rad - perp * 9 * s]), col)
				var dup := false
				for q in captioned:
					if absf(wrapf(float(q) - float(p["rel"]), -PI, PI)) < 0.9 or float(p["a"]) < 0.35:
						dup = true
				if dup:
					continue   # one caption per direction (the newest)
				captioned.append(p["rel"])
				var tp := c + v * (rad + 60)
				draw_string(f, tp + Vector2(-130, 6), p["text"], HORIZONTAL_ALIGNMENT_CENTER, 260, 18 if not p["loud"] else 24, col)
			var zz := "z " .repeat(1 + int(zt * 1.5) % 3)
			draw_string(f, c + Vector2(-200, -150 + sin(zt * 2.0) * 6), title, HORIZONTAL_ALIGNMENT_CENTER, 400, 30, Color(0.75, 0.8, 1.0, k))
			draw_string(f, c + Vector2(-60, 10), zz, HORIZONTAL_ALIGNMENT_CENTER, 120, 26, Color(0.6, 0.65, 0.9, 0.7 * k))
		if flash != "":
			draw_string(f, c + Vector2(-300, 170), flash, HORIZONTAL_ALIGNMENT_CENTER, 600, 44, Color(1, 0.4, 0.3, 1))


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## Raiders: the start by the fort (round_spawn; a carried cookie is dropped where you were). Grandma
## sits in her recliner: nothing to unstick.
func unstuck_allowed(p) -> String:
	if _it.has(p.peer_id) and p.vehicle != null:
		return "You're Grandma: stay in your chair!"
	return ""


## gn_rules (review 3.21): (a) the target formula (flat, capped); (b) the cane knocks but never busts, even
## with her eyes open, and a caned kid isn't "moving" for SHOVE_GRACE; (c) a kid in bed can't be seen, the
## same kid up and moving is; (d) the second jar works; (e) her floor wedge is SIGHT_RANGE long; (f) the card
## says the sight range.
func _lab_rules(ts: float) -> void:
	var s = _it.get(1)
	if s == null or ts < 1.0 or lab_m.has("result"):
		return
	if not lab_m.has("_a"):
		lab_m["_a"] = true
		lab_m["targets"] = [target_for(1, 1), target_for(2, 1), target_for(5, 1), target_for(10, 2), target_for(14, 2)]
		if lab_m.targets != [3, 4, 6, 8, 8]:
			lab_m["result_t"] = "FAIL: target formula"
		# Kid 1 stands where gn_catch's kid stands in plain view; she looks straight at them; kid 0 is in cane reach.
		var at1 := Vector3(-1.3, 1.0, -3.7)
		var d: Vector3 = at1 - s["seat"]
		s["yaw"] = atan2(-d.x, -d.z)
		var fwd := _fwd(s["yaw"])
		var kid0 = _bot(0)
		var kid1 = _bot(1)
		respawn(kid0, s["seat"] + fwd * 1.4 + Vector3(0.5, 0.6, 0))
		respawn(kid1, at1)
		lab_m["_t0"] = ts
		return
	if not lab_m.has("_b") and ts - float(lab_m._t0) > 0.5:
		lab_m["_b"] = true
		var kid0 = _bot(0)
		var kid1 = _bot(1)
		var at1: Vector3 = Vector3(-1.3, 1.0, -3.7) - s["seat"]
		s["yaw"] = atan2(-at1.x, -at1.z)
		s["st"] = "look"
		_cane(1, s)
		lab_m["cane_knocked"] = kid0.knocked > 0.0
		lab_m["cane_busted"] = int(busted.get(kid0.peer_id, 0))
		var seen := {}
		_see(1, s, 1.0 / 60.0, seen)
		lab_m["caned_seen"] = seen.has(kid0.peer_id)
		var rs := _rsd(kid1.peer_id)
		rs["bed_until"] = _now + 2.0
		kid1.linear_velocity = Vector3(3, 0, 0)
		seen = {}
		_see(1, s, 1.0 / 60.0, seen)
		lab_m["in_bed_seen"] = seen.has(kid1.peer_id)
		rs["bed_until"] = -1.0
		_shoved.erase(kid1.peer_id)
		kid1.linear_velocity = Vector3(3, 0, 0)
		seen = {}
		_see(1, s, 1.0 / 60.0, seen)
		lab_m["up_moving_seen"] = seen.has(kid1.peer_id)
		lab_m["jar2_open"] = _jar2 >= 0 and _near_jar(JAR2 + Vector3(0.5, 0, 0)) == JAR2
		var how: Array = META.card.how
		lab_m["card_sight"] = " ".join(PackedStringArray(how)).contains("(%d m)" % int(SIGHT_RANGE))
		return
	if lab_m.has("_b") and ts - float(lab_m._t0) > 1.5:
		var wl := 0.0
		if not _wedges.is_empty():
			var bb: AABB = _wedges[0].mesh.get_aabb()
			wl = bb.size.z   # (the fan points along -z: its length)
		lab_m["wedge_m"] = snappedf(wl, 0.1)
		var bad: Array = []
		if lab_m.has("result_t"):
			bad.append("target formula")
		if not lab_m.cane_knocked or int(lab_m.cane_busted) != 0 or lab_m.caned_seen:
			bad.append("cane")
		if lab_m.in_bed_seen or not lab_m.up_moving_seen:
			bad.append("bed sight")
		if not lab_m.jar2_open:
			bad.append("jar 2")
		if absf(wl - SIGHT_RANGE) > 0.6:
			bad.append("wedge length")
		if not lab_m.card_sight:
			bad.append("card")
		lab_m.erase("result_t")
		for k in ["_a", "_b", "_t0"]:
			lab_m.erase(k)
		lab_m["result"] = "ok" if bad.is_empty() else "FAIL: " + ", ".join(PackedStringArray(bad))
		lab_report()


# ------------------------------------------------------------------ procgen labs

## gn_procgen: the generator + validator on N seeds (GN_SWEEP_N, default 100: the house is 3x the old one, so a seed takes longer), nothing built: pass rates,
## rerolls, fallbacks, variety, the validator's numbers (classic vs generated), determinism, time per seed.
func _lab_procgen() -> void:
	var env := OS.get_environment("GN_SWEEP_N")
	var n := int(env) if env.is_valid_int() else 100
	var g := Procgen.new()
	var g2 := Procgen.new()
	var t0 := Time.get_ticks_msec()
	var c0: Dictionary = g.generate(0)
	var m0: Dictionary = c0["m"]
	var first := 0
	var atts := 0
	var fb := 0
	var nondet: Array = []
	var bad: Array = []
	var why := {}
	var hashes := {}
	var paths := {}
	var safes := [0, 0, 0]
	var kinds := {}
	var slow := 0
	var sums := {"expo_m": 0.0, "pockets": 0.0, "seen_frac": 0.0, "route_m": 0.0, "pieces": 0.0}
	var mins := {"expo_m": 99.0, "pockets": 99.0, "seen_frac": 99.0}
	var maxs := {"expo_m": 0.0, "pockets": 0.0, "seen_frac": 0.0}
	for i in n:
		var s := 1000 + i * 7919
		var t1 := Time.get_ticks_msec()
		var L: Dictionary = g.generate(s)
		slow = maxi(slow, Time.get_ticks_msec() - t1)
		var key := [L["rows"], L["safe"], L["cover"]]
		var h := Seeded.layout_hash(key)
		if i < 12:
			var L2: Dictionary = g2.generate(s)
			var L3: Dictionary = g.generate(s)
			if h != Seeded.layout_hash([L2["rows"], L2["safe"], L2["cover"]]) or h != Seeded.layout_hash([L3["rows"], L3["safe"], L3["cover"]]):
				nondet.append(s)
		hashes[h] = true
		paths[str(L["rows"])] = true
		safes[int(L["safe"])] += 1
		atts += int(L["attempt"]) + 1
		if int(L["attempt"]) == 0:
			first += 1
		for w in L["fails"]:
			why[w] = int(why.get(w, 0)) + int(L["fails"][w])
		if not Procgen.rows_ok(L["rows"]):
			bad.append("%d path" % s)
		if bool(L["fallback"]):
			fb += 1
			continue
		var m: Dictionary = L["m"]
		var j := Procgen.judge(m)
		if j != "":
			bad.append("%d %s" % [s, j])
		for k in ["expo_m", "pockets", "seen_frac", "route_m"]:
			sums[k] = float(sums[k]) + float(m[k])
		for k in mins:
			mins[k] = minf(float(mins[k]), float(m[k]))
			maxs[k] = maxf(float(maxs[k]), float(m[k]))
		sums["pieces"] = float(sums["pieces"]) + (L["cover"] as Array).size()
		for c in L["cover"]:
			kinds[c["k"]] = int(kinds.get(c["k"], 0)) + 1
	var ok_n := maxf(n - fb, 1)
	var secs := float(Time.get_ticks_msec() - t0) / 1000.0
	# the whole trip, fort -> jar, safest way (classic and the first 10 houses; not judged, reported)
	var mf: Dictionary = g.measure(Procgen.CLASSIC.duplicate(true), true)
	var trips: Array = []
	for i in 10:
		var Lt: Dictionary = g.generate(1000 + i * 7919)
		var mt: Dictionary = g.measure(Lt["cover"], true)
		trips.append([snappedf(float(mt.get("trip_m", -1.0)), 0.1), snappedf(float(mt.get("trip_expo_m", -1.0)), 0.1)])
	lab_m = {"seeds": n, "first_try_pct": int(round(100.0 * first / n)), "mean_attempts": snappedf(float(atts) / n, 0.01),
		"fallbacks": fb, "invalid": bad.size(), "nondeterministic": nondet.size(), "variety": hashes.size(), "paths": paths.size(),
		"kitchen_safe_cols": safes, "cover_kinds": kinds, "pieces_mean": snappedf(float(sums["pieces"]) / ok_n, 0.1),
		"classic": {"expo_m": snappedf(float(m0["expo_m"]), 0.01), "pockets": m0["pockets"], "seen_frac": snappedf(float(m0["seen_frac"]), 0.01),
			"route_m": snappedf(float(m0["route_m"]), 0.01), "judge": Procgen.judge(m0) if Procgen.judge(m0) != "" else "ok",
			"sealed": m0.get("sealed", -1), "doors": m0.get("doors", false),
			"trip_m": snappedf(float(mf.get("trip_m", -1.0)), 0.1), "trip_expo_m": snappedf(float(mf.get("trip_expo_m", -1.0)), 0.1)},
		"gen_trips_m_expo": trips,
		"gen_mean": {"expo_m": snappedf(float(sums["expo_m"]) / ok_n, 0.01), "pockets": snappedf(float(sums["pockets"]) / ok_n, 0.01),
			"seen_frac": snappedf(float(sums["seen_frac"]) / ok_n, 0.01), "route_m": snappedf(float(sums["route_m"]) / ok_n, 0.01)},
		"gen_min": mins, "gen_max": maxs,
		"sweep_s": snappedf(secs, 0.1), "per_seed_ms": int(secs * 1000.0 / maxf(n, 1)), "slowest_ms": slow}
	var top: Array = why.keys()
	top.sort_custom(func(a, b): return int(why[a]) > int(why[b]))
	var whys := {}
	for w in top.slice(0, 8):
		whys[w] = why[w]
	lab_m["rerolls"] = whys
	var f: Array = []
	if not nondet.is_empty():
		f.append("nondeterministic seeds %s" % str(nondet.slice(0, 5)))
	if not bad.is_empty():
		f.append("invalid %s" % str(bad.slice(0, 5)))
	if fb > n * 0.02:
		f.append("%d fallbacks to the classic room (max 2%%)" % fb)
	if Procgen.judge(m0) != "":
		f.append("the classic house fails its own validator (%s): recalibrate" % Procgen.judge(m0))
	if hashes.size() < n - fb:
		f.append("only %d distinct houses" % hashes.size())
	if not f.is_empty():
		lab_m["FAIL"] = "; ".join(PackedStringArray(f))
	lab_report()


## gn_seed_net: the host builds a generated house and starts a --join client, then a late joiner 10 s after
## the first is in (--lab=gn_seed_client). Each reports the seed it got, the hash of what it generated and of
## what it built; all three must agree.
var _sn := {"t": 0.0, "kids": [], "logs": [], "rep": {}, "late_t": -1.0}
var _sn_sent := false


func _lab_seed_tick(dt: float) -> void:
	_sn["t"] = float(_sn["t"]) + dt
	var kids: Array = _sn["kids"]
	var rep: Dictionary = _sn["rep"]
	var joined: bool = game.players_by_peer.size() > 1 or rep.size() >= 1
	if kids.size() == 0 or kids.size() == 1 and joined and float(_sn["t"]) > float(_sn.get("t_join", 0.0)) + 10.0:
		if kids.size() == 1 and not _sn.has("t_join"):
			_sn["t_join"] = _sn["t"]
			return
		var i := kids.size()
		var path := ProjectSettings.globalize_path("user://lab_gnseed%d%s.log" % [i, Net.Wallet.lab_tag()])
		DirAccess.remove_absolute(path)
		(_sn["logs"] as Array).append(path)
		var args := PackedStringArray(["--headless", "--fixed-fps", "60", "--log-file", path])
		if OS.has_feature("editor"):
			args.append_array(["--path", ProjectSettings.globalize_path("res://")])
		args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=Seed%d" % i, "--lab=gn_seed_client"])
		kids.append(OS.create_process(OS.get_executable_path(), args))
		if i == 1:
			_sn["late_t"] = _sn["t"]
	if rep.size() >= 2 or (float(_sn["t"]) > 300.0 and Time.get_ticks_msec() > 300000):   # (wall clock too: spawned clients load in real time)
		for kid in kids:
			if int(kid) > 0:
				OS.kill(int(kid))
		var f: Array = []
		if level_seed <= 0:
			f.append("the host built the classic house (want a generated one)")
		if rep.size() < 2:
			f.append("only %d of 2 clients reported" % rep.size())
		for pid in rep:
			var r: Array = rep[pid]
			if int(r[0]) != level_seed:
				f.append("client %d got seed %d, not %d" % [pid, int(r[0]), level_seed])
			if str(r[1]) != layout_hash:
				f.append("client %d generated another house" % pid)
			if str(r[2]) != built_hash:
				f.append("client %d built other colliders" % pid)
		for lp in _sn["logs"]:
			var fa := FileAccess.open(str(lp), FileAccess.READ)
			if fa != null and fa.get_as_text().count("SCRIPT ERROR") > 0:
				f.append("client script errors (%s)" % str(lp).get_file())
		lab_m = {"house": level_seed, "layout": layout_hash.substr(0, 8), "built": built_hash.substr(0, 8), "clients": rep.size(),
			"late_join_at_s": snappedf(float(_sn["late_t"]), 0.1), "cover": cover.size(), "path": str(path_rows), "kitchen_safe": kitchen_safe}
		for pid in rep:
			lab_m["client_%d" % (rep.keys().find(pid) + 1)] = "%d %s %s" % [int(rep[pid][0]), str(rep[pid][1]).substr(0, 8), str(rep[pid][2]).substr(0, 8)]
		if not f.is_empty():
			lab_m["FAIL"] = "; ".join(PackedStringArray(f))
		lab_report()


@rpc("any_peer", "call_remote", "reliable")
func _lab_seed_rep(s: int, lh: String, bh: String) -> void:
	if Net.lab == "gn_seed_net" and multiplayer.is_server():
		(_sn["rep"] as Dictionary)[multiplayer.get_remote_sender_id()] = [s, lh, bh]


## Client side (--lab=gn_seed_client): once the house is built, tell the server what it is.
func _seed_client_tick() -> void:
	if _sn_sent or level_seed < 0 or not multiplayer.has_multiplayer_peer() or multiplayer.is_server():
		return
	_sn_sent = true
	rpc_id(1, "_lab_seed_rep", level_seed, layout_hash, built_hash)
