extends "res://scripts/modes/round_mode.gd"
## CRITTER COURT: rocket dodgeball where getting hit turns you into an animal (Teams, best of 3).
## Design: docs/designs/animal_dodgeball.md. Made with the mini-game kit: docs/MINIGAMES.md.
##
## The court: RED (x < 0) and BLUE (x > 0) halves split by a net at x = 0 (a player-only barrier that
## rockets fly over). Everyone carries a foam rocket launcher that belongs to the mode (not a prop):
## {slap} fires where you look (MAG rockets; they come back by themselves, one every REFILL_T), {use} dives. A direct hit (or the 1 m
## inner blast) of an ENEMY rocket turns you into a random animal; the outer splash (1-3 m) only shoves
## and knocks you down. Your own rocket never turns you: its splash is a rocket jump. A catch ({grab}
## pressed in the last 0.3 s before a rocket hits you, facing it) turns the SHOOTER instead. Hold a
## teammate up and they take the hit (human shield).
## Animals go to THE PEN, a raised show ring beside the court: ring out an enemy animal and you come
## back human (once a round, then you wear the cone of shame). A team with nobody human on the court
## loses the round; at the buzzer more humans wins, then more animals made, then it's a draw.
##
## How it's built (networking, see docs/briefs/fable_network_review_answer.md):
## - Rockets are not entities: the server sends a launch event (_c_rocket) and an impact event
##   (_c_boom); clients fly the same arc themselves and draw the landing ring.
## - Animals are the player's own body: the server swaps the capsule for a short one, sets the mass
##   (60 kg x weight) and filters the player's input (speed, no grabbing/slapping); clients hide the
##   body and build the animal look under the puppet from the 10 Hz mode state (_c_state). No extra
##   entities per animal.
## - Golden rockets, stink clouds and webs are mode state / events, not entities.
## - The HUD is widgets (cc_ui.gd): the ammo pips + refill bar, the YOU'RE A <ANIMAL> banner, and in the Pen an
##   arrow over the nearest enemy animal (or Pete) and a glowing ring edge. No text lines (owner, 2026-11-29).
##
## The Pen: ring-outs only. The ring (one cylinder whose radius is synced) loses 1 m every 12 s from
## 20 s, and crumbles 4x faster after 10 s without any ring-out. Past the edge for 1.3 s (a bee hovering,
## a spider clinging) also counts as falling off. Pete the Possum (a mode-driven prop) has one job: the stand-in
## enemy when no enemy animal is in the Pen (alone for ALONE_T); the arrow marks him like an enemy animal.
## A dead-even buzzer (same humans, same animals made) goes to NEXT HIT WINS overtime (OT_T), then a draw.
## One half-time event a round from 40 s: SPRINKLERS, ROCKET RAIN (splash only) or STAMPEDE (4 cow props).
## Animals' voices use the voice.gd presets through voice_fx() (bee/chicken helium, skunk/snail muffled,
## goat panic, spider zapped, pig/beetle radio).
##
## Tuning knobs: the constants below and STATS in animals.gd. SHOVE_K scales every Pen shove at once.
## Labs (META.labs): critter_rocket (the rules of a hit), critter_pen (credit, comeback, cone, DENIED,
## teammates, Pete), critter_balance (every animal pair 1-on-1 with the Pen bots; CC_BAL_N=fights per pair,
## CC_BAL_ONLY=animal), critter_match (6 v 6 bot match: 40-75 s rounds, a comeback and a catch),
## critter_match_2 (1 player filled to 2 v 2), critter_match_3 (3 v 3), critter_match_16 (8 v 8),
## critter_reload (the self-refilling launcher, no rack), critter_ui (the widgets' client state, the arrow's
## target, the short prompts, the card's numbers vs the constants, the overtime). CC_LOG=1 prints a trace.
## cc_procgen (the mirrored cover generator + validator over 200 seeds x 3 courts x 3 rounds) and cc_seed_net (a
## --join client and a late joiner get the seed and see the same cover).
##
## Procedural cover (2026-12-05, procgen.gd; docs/designs/procgen.md): the host picks a match seed (LevelSeed
## "critter": --level-seed / --critter-seed / CRITTER_SEED; labs 0 = the classic cover), sends it (_c_seed, late
## joiners too) and every round lays a new mirrored cover set from it. Seed 0 = the classic set. The seed shows only
## on the Tab card chip and in the results details.

const Interp = preload("res://scripts/interp.gd")   # where bodies are drawn (physics interpolation)
const META := {
	"id": "critter_court",
	"name": "CRITTER COURT",
	"type": "Teams",
	"quick": true,
	"players": [2, 16],
	"author": "Claude",
	"card": {
		"goal": "Rocket the other team until every one of them is an animal.",
		"how": [
			"{slap} fires a rocket where you look: 4 in the launcher, one comes back every 2 s by itself. {use} dives.",
			"{grab} just before a rocket hits you CATCHES it: the shooter turns into the animal instead.",
			"Hit = you're an animal in the Pen: shove an enemy animal (the arrow) off the glowing edge to come back human, once a round.",
			"Ends when a team has nobody human left. At 75 s: more humans wins, then NEXT HIT WINS.",
		],
		"tip": "Hold your teammate up as a shield. They'll understand.",
		"score": "Turn the whole other team into animals to take the round. {rounds}. A caught rocket backfires.",
		"controls": [["{move}", "Move"], ["{slap}", "Fire a rocket (animal: attack)"], ["{grab}", "Catch a rocket / grab a teammate"], ["{use}", "Dive"], ["{jump}", "Jump (bee, chicken: fly)"]],
		"team": "Teams",
	},
	"settings": [
		{"use": "level"},
		{"use": "rounds"},
		{"use": "bots"},
	],
	"shot_cam": "-22,15,14,0,0,-6",
	"labs": ["critter_rocket", "critter_pen", "critter_reload", "critter_ui", "critter_balance", "critter_match", "critter_match_2", "critter_match_3", "critter_match_16", "cc_procgen", "cc_seed_net", "critter_court_settings"],
}

const Animals = preload("res://games/critter_court/animals.gd")
const CcUi = preload("res://games/critter_court/cc_ui.gd")
const CcGen = preload("res://games/critter_court/procgen.gd")
const LevelSeed = preload("res://scripts/procgen/level_seed.gd")
const Seeded = preload("res://scripts/procgen/seeded.gd")
const SEED_PREFIX := "critter"
const SEED_LABS := ["cc_procgen", "cc_seed_net", "cc_seed_client"]
const Fx = preload("res://scripts/fx.gd")
const Audio = preload("res://scripts/audio.gd")

# ---------------------------------------------------------------- the court
const SIZES := [
	{"hx": 9.0, "hz": 7.0, "gold": 2, "pen_r": 4.0},
	{"hx": 12.0, "hz": 9.0, "gold": 4, "pen_r": 5.0},
	{"hx": 15.0, "hz": 11.0, "gold": 6, "pen_r": 6.0},
]
const EDGE_Z := -11.0         # the court's sideline next to the Pen (the same for every size)
const COURT_COLORS := [Color(0.78, 0.42, 0.36), Color(0.38, 0.52, 0.78)]
const LINE := Color(0.96, 0.96, 0.92)

# ---------------------------------------------------------------- the launcher
const R_SPEED := 17.0         # rocket speed (m/s)
const R_G := 3.0              # light gravity on rockets
const R_LIFE := 4.0           # a rocket fizzles after this long
const R_RAD := 0.5            # rocket-body hit radius against a player's capsule axis
const ELEV_BIAS := 20.0       # the default camera pitch (-24) fires almost level; look up to lob
const ASSIST_DEG := 5.0       # soft aim assist cone...
const ASSIST_RANGE := 25.0    # ...and range
const RELOAD := 0.9           # after each shot
const CARRY_MAX := 3          # rockets carried besides the one in the tube
const MAG := 1 + CARRY_MAX    # the launcher holds this many (the card says 4)
const REFILL_T := 2.0         # below MAG, one rocket comes back every this many seconds, by itself (the card says 2 s)
const START_AMMO := 2         # rockets at GO and after a comeback (the widget shows the rest refilling)
const BEHIND_K := 1.5         # a team with fewer humans refills this much faster
const INNER := 1.0            # inner blast: turns you into an animal
const OUTER := 3.0            # outer splash: shove + knockdown
const SPLASH_V := 9.0         # max splash shove (m/s)
const JUMP_V := 7.5           # your own rocket's push (rocket jump)
const GOLD_K := 1.6           # golden rockets: splash x this
const GOLD_X := 2.6           # golden rockets lie this far from the net on each side
const CATCH_WIN := 0.3        # press {grab} this close before impact to catch
const CATCH_ANG := 60.0       # ...with the rocket coming from within this angle of where you face
const DIVE_CD := 1.4
const DIVE_LOW := 0.55        # divers lie low this long
const PROTECT := 1.5          # landing protection after a comeback
const START_PROT := 2.0       # protection from GO (counts down in play only): no opening-volley wipe of a small team
const BEAT := 1.2             # the transformation beat (poof, roulette, carrier)

# ---------------------------------------------------------------- the Pen
const PEN := Vector3(0, 0, -20.0)
const PEN_Y := 1.4            # platform top
const MUD_R := 9.5
const ROUND_TIME := 75.0
const OT_T := 20.0            # a dead-even buzzer: NEXT HIT WINS for this long, then a draw
const SHRINK_AT := 20.0       # the ring loses 1 m of radius at 20 s...
const SHRINK_EVERY := 12.0    # ...and every 12 s after that
const PEN_MIN := 0.6           # (a pedestal for one: two animals can't both stay on it)
const MUD_T := 2.5            # in the mud this long, then back up your team's ladder
const CREDIT_T := 4.0         # the last enemy to shove you within this long gets the ring-out
const DENY_T := 8.0           # DENIED: no comeback for this long
const TUBE_T := 1.5           # in the launch tube before it fires
const FLY_T := 1.7            # the flight back to the court
const ALONE_T := 3.0          # alone in the Pen this long: Pete the Possum waddles in (the arrow marks him)
const PETE_ID := -2
const PETE_SHOVE := 4.5
const BAL_R := 5.0            # the balance lab's ring radius
const STALE_T := 10.0         # no ring-out in the Pen for this long...
const STALE_RATE := 4.0       # ...and the ring's shrink clock runs this much faster
const OUT_T := 1.3            # past the ring's edge this long (hovering, clinging) counts as a ring-out
const SHOVE_K := 1.2         # every animal shove x this (the one knob for how far everything flies)

# ---------------------------------------------------------------- the animals (see animals.gd for looks and stats)
const BASE_SPEED := 5.5       # player.gd's walking speed (animal speeds scale the stick from it)
const ANIMAL_R := 0.42        # animal capsule
const ANIMAL_H := 1.0
const DASH_V := 14.0          # bee sting dash
const DASH_T := 0.36
const BEE_V := 7.5
const HOVER_T := 1.2
const CLOUD_T := 3.0          # skunk
const CLOUD_R := 1.25
const DIZZY_T := 4.0
const PECK_GAP := 0.15        # chicken
const PECK_R := 1.2
const PECK_V := 1.6
const PECK_LAST := 2.6
const FLAP_V := 3.6
const FLAPS := 2
const CHARGE_T := 0.55        # goat
const GOAT_V := 12.0
const SHELL_MAX := 2.0        # snail
const SHELL_POP := 3.0
const SHELL_BOUNCE := 1.0
const SLIME_T := 4.0
const WEB_V := 12.0           # spider
const WEB_RANGE := 6.5
const WEB_ROOT := 0.7
const YANK_V := 3.0
const CLING_T := 1.0
const FLOP_DROP := 12.0       # pig
const PIG_SHOVE := 3.5
const WAVE_R := 3.0
const WAVE_V := 6.0
const BALL_R := 0.55          # dung beetle
const BALL_MASS := 25.0
const BALL_KICK := 10.5
const BALL_BACK := 3.0
const BALL_HIT_MAX := 11.0
const HORN_V := 7.0
const SKUNK_PUSH := 6.0

# ---------------------------------------------------------------- state (server)
var size_i := 2
var ps := {}                  # pid -> player state (see _fresh_state)
var rockets: Array = []       # {id, pos, vel, team, by, t, gold, rid}
var _rid := 1
var golds: Array = []         # [Vector3 pos, team] golden rockets lying on the court
var covers: Array = []        # cover prop entities
var level_seed := -1          # the match's cover seed (procgen.gd); 0 = classic; -1 on a client until _c_seed
var cover_items: Array = []   # this round's cover set ({"k", "x", "z", "yaw"}, RED's half then BLUE's mirror)
var cover_tries: Array = []   # per round: the generator's attempts (0 = the classic set)
var _clock := 0.0
var _round_t := 0.0
var _raw := {}                # pid -> the player's real input (before this mode filters it)
var _rprev := {}              # pid -> raw buttons last tick
var _press := {}              # pid -> raw buttons pressed this tick
var _sync_t := 0.0
var _dirty := false
var feed: Array = []          # [text, time]
var turned := [0, 0]          # animals made by each team this round
var my_bots: Array = []
var _bt := 0.0
var _round_start_t := 0.0
var _last_human_called := [false, false]
# whole-match stats (awards)
var zookeeper := {}
var butterfingers := {}
var shield_holder := {}
var shield_taken := {}
var friendly_fire := {}
var catches := {}
var rocket_jumps := {}
var shots := 0
var round_lengths: Array = []
var catches_total := 0
var comebacks_total := 0
var repeat_rolls := 0

# ---------------------------------------------------------------- state (client)
var _cl := {}                 # pid -> [form, kind, cone, ticket, tube, spare, reloading, prot, gold, beat, in_pen]
var _cl_size := -1
var _cl_golds: Array = []
var _cl_pen_r := 6.0
var _cl_warn := false
var _cl_pete := Vector3.INF   # Pete's position (Vector3.INF = no Pete)
var _cl_ot := false
var ui = null                 # cc_ui.gd (clients): the widgets
var _arrow: Node3D = null      # over the nearest enemy animal while you're in the Pen
var _edge: MeshInstance3D = null   # the Pen ring's glowing edge
var arrow_target := Vector3.INF    # (labs) where the arrow points
var _fly := {}                # rocket id -> {node, vel, t, ring, trail}
var _looks := {}              # pid -> {"key", "look", "extra": [...]}
var _launchers := {}          # pid -> node
var _size_nodes: Array = [[], [], []]   # per court size: [node, ...] (visuals and barriers)
var _size_bars: Array = [[], [], []]    # per court size: barrier bodies
var _gold_nodes: Array = []
var _reticle: MeshInstance3D = null
var _platform: StaticBody3D = null
var _plat_mesh: CylinderMesh = null
var _plat_shape: CylinderShape3D = null
var _warn_ring: MeshInstance3D = null
var _rail: Node3D = null
var _rail_r := -1.0
var _my_ammo := -1
var _told := {}
var _yaw_key := ""


func _init() -> void:
	super()
	round_time = ROUND_TIME
	cam_dist = 8.5
	feel_off = ["upright"]   # the mode owns the axis lock (animals stay on their feet even knocked down)
	cam_pitch = -24.0
	kill_y = -8.0
	spawn_center = Vector3(-6, 1, 0)


# ================================================================ geometry helpers (all peers)

static func size_of(i: int) -> Dictionary:
	return SIZES[clampi(i, 0, SIZES.size() - 1)]


static func court_cz(i: int) -> float:
	return EDGE_Z + float(size_of(i)["hz"])


static func side(t: int) -> float:
	return -1.0 if t == 0 else 1.0


func _size_for(n: int) -> int:
	if n <= 4:
		return 0
	return 1 if n <= 8 else 2


# ================================================================ the level (every peer, deterministic)

func build_static() -> void:
	Build.box(self, Vector3(80, 1, 80), Vector3(0, -0.5, -8), GRASS)
	Build.surround(self, Vector3(0, 0, -6), Vector2(24, 24), 7)
	var big := size_of(2)
	var hx: float = big["hx"]
	var hz: float = big["hz"]
	var cz := court_cz(2)
	# the sport court: team-tinted halves, white lines
	for t in 2:
		Build.box(self, Vector3(hx, 0.06, hz * 2.0), Vector3(side(t) * hx * 0.5, 0.03, cz), COURT_COLORS[t])
	Build.box(self, Vector3(0.12, 0.07, hz * 2.0), Vector3(0, 0.04, cz), LINE, Vector3.ZERO, false)
	for i in 2:
		var s := size_of(i)
		var z0 := court_cz(i)
		for t in 2:
			# smaller courts: painted lines where their hedges stand
			Build.box(self, Vector3(0.08, 0.065, float(s["hz"]) * 2.0), Vector3(side(t) * float(s["hx"]), 0.035, z0), LINE.darkened(0.15), Vector3.ZERO, false)
		Build.box(self, Vector3(float(s["hx"]) * 2.0, 0.065, 0.08), Vector3(0, 0.035, EDGE_Z + float(s["hz"]) * 2.0), LINE.darkened(0.15), Vector3.ZERO, false)
	# the net: low posts and a see-through mesh. Players can't cross (barrier); rockets fly over it.
	for z in [EDGE_Z, EDGE_Z + hz * 2.0]:
		Build.cyl(self, 0.07, 1.3, Vector3(0, 0.65, z), Color(0.3, 0.3, 0.32))
	Build.box(self, Vector3(0.05, 0.55, hz * 2.0), Vector3(0, 0.95, cz), Color(0.95, 0.95, 0.95, 0.45), Vector3.ZERO, false)
	Build.box(self, Vector3(0.07, 0.07, hz * 2.0), Vector3(0, 1.24, cz), WHITE, Vector3.ZERO, false)
	Build.barrier(self, Vector3(1.0, 10.0, hz * 2.0 + 2.0), Vector3(0, 5.0, cz))
	Build.paint(self, "CRITTER COURT", Vector3(0, 0.08, cz + hz - 1.6), 110, Color(1, 1, 1, 0.8))
	# hedges around each court size (only the active one shows and blocks)
	for i in 3:
		_build_hedges(i)
	_build_pen()
	if not Net.dedicated:
		_build_client_fx()
	_apply_size(2)
	if game == null or game.is_server:
		_set_seed(level_seed_for(SEED_PREFIX, {"seeded_labs": SEED_LABS}))   # (the pre-match LEVEL row, round_mode.gd)
		LevelSeed.send_all(self, level_seed)
	# (a client learns the seed from _c_seed: the cover itself is entities, but the Tab chip shows the seed)


@rpc("authority", "call_remote", "reliable")
func _c_seed(s: int) -> void:
	_set_seed(s)


## Once per match (a second copy of the RPC does nothing).
func _set_seed(s: int) -> void:
	if level_seed >= 0:
		return
	level_seed = s


## The practice round and a restart play the same seed again (game.replay_level).
func level_key() -> String:
	return LevelSeed.level_key(SEED_PREFIX, level_seed)


func on_spectator_joined(pid: int) -> void:
	LevelSeed.send(self, pid, level_seed)


## "Court 482913" (--critter-seed=482913 plays the same cover again) or "Classic court".
func court_name() -> String:
	return LevelSeed.label(level_seed, "Court")


## The how-to-play card (Tab), with the court's number small in its corner chip (no line on the screen).
func tab_card() -> Dictionary:
	if level_seed < 0:
		return {}
	var c: Dictionary = (META.card as Dictionary).duplicate(true)
	c["id"] = "critter_court:%d" % level_seed
	c["title"] = title if title != "" else str(META.name)
	c["team"] = "%s  ·  %s" % [str(META.card.team), court_name()]
	return c


func _build_hedges(i: int) -> void:
	var s := size_of(i)
	var hx: float = s["hx"]
	var hz: float = s["hz"]
	var cz := court_cz(i)
	var h := 1.1
	var hedge := Color(0.22, 0.48, 0.2)
	var walls := [
		[Vector3(0.7, h, hz * 2.0 + 0.7), Vector3(-hx - 0.35, h * 0.5, cz)],
		[Vector3(0.7, h, hz * 2.0 + 0.7), Vector3(hx + 0.35, h * 0.5, cz)],
		[Vector3(hx * 2.0 + 1.4, h, 0.7), Vector3(0, h * 0.5, EDGE_Z - 0.35)],
		[Vector3(hx * 2.0 + 1.4, h, 0.7), Vector3(0, h * 0.5, EDGE_Z + hz * 2.0 + 0.35)],
	]
	for w in walls:
		var size: Vector3 = w[0]
		var pos: Vector3 = w[1]
		var n := Build.box(self, size, pos, hedge, Vector3.ZERO, false)
		_size_nodes[i].append(n)
		# tall invisible player-only wall: nobody rocket-jumps off the court (rockets pass through)
		var bar := Build.barrier(self, Vector3(size.x, 7.0, size.z), Vector3(pos.x, 3.5, pos.z))
		_size_bars[i].append(bar)


func _build_pen() -> void:
	# mud moat
	Build.box(self, Vector3(MUD_R * 2.0, 0.08, MUD_R * 2.0), PEN + Vector3(0, 0.04, 0), Color(0.36, 0.24, 0.13), Vector3.ZERO, false)
	# a fence around the mud so nobody wanders off (player-only)
	for a in 12:
		var ang := TAU * a / 12.0
		var p := PEN + Vector3(cos(ang), 0, sin(ang)) * (MUD_R + 0.3)
		var bar := Build.barrier(self, Vector3(5.2, 8.0, 0.6), p + Vector3.UP * 4.0)
		bar.rotation.y = -ang + PI * 0.5
	Build.fence_line(self, PEN + Vector3(-MUD_R - 0.3, 0, -MUD_R - 0.3), PEN + Vector3(MUD_R + 0.3, 0, -MUD_R - 0.3))
	Build.fence_line(self, PEN + Vector3(-MUD_R - 0.3, 0, -MUD_R - 0.3), PEN + Vector3(-MUD_R - 0.3, 0, MUD_R + 0.3))
	Build.fence_line(self, PEN + Vector3(MUD_R + 0.3, 0, -MUD_R - 0.3), PEN + Vector3(MUD_R + 0.3, 0, MUD_R + 0.3))
	# the platform: one cylinder whose radius shrinks during the round
	_platform = StaticBody3D.new()
	var cs := CollisionShape3D.new()
	_plat_shape = CylinderShape3D.new()
	_plat_shape.radius = 6.0
	_plat_shape.height = PEN_Y
	cs.shape = _plat_shape
	_platform.add_child(cs)
	_platform.position = PEN + Vector3(0, PEN_Y * 0.5, 0)
	add_child(_platform)
	_platform.set_meta("pen", true)
	if not Net.dedicated:
		var mi := MeshInstance3D.new()
		_plat_mesh = CylinderMesh.new()
		_plat_mesh.top_radius = 6.0
		_plat_mesh.bottom_radius = 6.0
		_plat_mesh.height = PEN_Y
		mi.mesh = _plat_mesh
		mi.material_override = Build.mat(Color(0.66, 0.5, 0.32))
		_platform.add_child(mi)
		_warn_ring = MeshInstance3D.new()
		var tm := TorusMesh.new()
		tm.inner_radius = 5.0
		tm.outer_radius = 6.0
		_warn_ring.mesh = tm
		_warn_ring.scale = Vector3(1, 0.06, 1)
		_warn_ring.position = Vector3(0, PEN_Y * 0.5 + 0.01, 0)
		var wm := StandardMaterial3D.new()
		wm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		wm.albedo_color = Color(1, 0.85, 0.1)
		_warn_ring.material_override = wm
		_warn_ring.visible = false
		_platform.add_child(_warn_ring)
		# the glowing edge: where enemy animals have to go (shown while you're an animal in the Pen)
		_edge = MeshInstance3D.new()
		var em := TorusMesh.new()
		em.inner_radius = 5.7
		em.outer_radius = 6.0
		_edge.mesh = em
		_edge.scale = Vector3(1, 0.25, 1)
		_edge.position = Vector3(0, PEN_Y * 0.5 + 0.03, 0)
		var gm := StandardMaterial3D.new()
		gm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		gm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		gm.albedo_color = Color(1.0, 0.95, 0.5, 0.9)
		_edge.material_override = gm
		_edge.visible = false
		_platform.add_child(_edge)
		_rail = Node3D.new()
		add_child(_rail)
	# launch tubes (one per team) and the sign
	for t in 2:
		var tp := tube_point(t)
		var tube := Build.cyl(self, 0.6, 2.2, tp + Vector3(0, 1.0, 0), Color(0.7, 0.55, 0.35), Vector3(0, 0, -side(t) * 35.0), false)
		tube.rotation_degrees = Vector3(-30, 0, -side(t) * 25.0)
		Build.cyl(self, 0.66, 0.12, tp + Vector3(0, 0.06, 0), TEAM_COLORS[t])
	Build.board(self, "THE PEN", PEN + Vector3(0, 0, MUD_R + 0.9), 0.0, 60)


## Where a team's launch tube stands (just outside the mud fence on that team's side of the court).
static func tube_point(t: int) -> Vector3:
	return PEN + Vector3(side(t) * 7.4, 0, 4.0)


func _apply_size(i: int) -> void:
	for k in 3:
		for n in _size_nodes[k]:
			if is_instance_valid(n):
				n.visible = k == i
		for b in _size_bars[k]:
			if is_instance_valid(b):
				(b as StaticBody3D).collision_layer = 2 if k == i else 0


# ================================================================ teams and filler bots (server)

const BOT_NAMES := ["Biff", "Moxie", "Tater", "Pickles", "Noodle", "Waffles", "Gizmo", "Pudding", "Sprout", "Bean", "Clover", "Dumpling"]


func _team_goal() -> int:
	match Net.lab:
		"critter_match":
			return 6
		"critter_match_3":
			return 3
		"critter_match_16":
			return 8
	return 2


func _balance() -> void:
	if not preload("res://scripts/bots.gd").on():
		return   # BOTS OFF (the yard's BOTS box, scripts/bots.gd): no filler
	if _solo_lab():
		return
	var per_team := _team_goal()
	for _k in 14:
		var a := [team_ids(0).size(), team_ids(1).size()]
		var big := 0 if a[0] > a[1] else 1
		var small := 1 - big
		if a[0] == a[1] and a[0] >= per_team:
			return
		if a[big] > a[small] and a[big] > per_team:
			var bot := _filler_on(big)
			if bot != 0:
				_remove_bot(bot)
				continue
		if a[0] + a[1] >= 16:
			return
		_add_bot(small if a[small] < a[big] else 0)


func _filler_on(t: int) -> int:
	for pid in my_bots:
		if teams.get(pid, -1) == t and game.players_by_peer.has(pid):
			return pid
	return 0


func _add_bot(t: int) -> int:
	var pid := 940
	while game.players_by_peer.has(pid) or my_bots.has(pid):
		pid += 1
	var k := pid - 940
	teams[pid] = t
	var d := spawn_data(pid)
	d.merge({"peer": pid, "name": "Bot " + BOT_NAMES[k % BOT_NAMES.size()], "color": Color.from_hsv(fmod(k * 0.17 + 0.1, 1.0), 0.55, 0.9)})
	game.spawn("player", round_spawn(pid, k) + Vector3.UP, d)
	my_bots.append(pid)
	game.inputs[pid] = {"b": 1}   # bots are "ready" on the how-to-play card
	return pid


func _remove_bot(pid: int) -> void:
	var b = game.players_by_peer.get(pid)
	my_bots.erase(pid)
	teams.erase(pid)
	game.inputs.erase(pid)
	ps.erase(pid)
	if b != null and is_instance_valid(b):
		game.despawn(b.eid)


## A human who joins while filler bots play takes a bot's team (the bot then leaves).
func spawn_data(pid: int) -> Dictionary:
	if not teams.has(pid) and not my_bots.has(pid) and Net.is_peer(pid):
		for b in my_bots:
			if game.players_by_peer.has(b):
				teams[pid] = teams[b]
				break
	return team_spawn_data(pid)


func on_player_spawned(p) -> void:
	LevelSeed.send(self, p.peer_id, level_seed)   # late joiners: the seed (a second copy is ignored)
	_ensure(p.peer_id)
	if my_bots.has(p.peer_id) or round_n == 0:
		return
	_balance()
	respawn(p, round_spawn(p.peer_id, 0) + Vector3.UP * 0.5)


func spawn_point(pid: int, idx: int) -> Vector3:
	return round_spawn(pid, idx)


func round_spawn(pid: int, i: int) -> Vector3:
	var t := team_of(pid)
	var s := size_of(size_i)
	var hz: float = s["hz"]
	var ids := team_ids(t)
	var n := maxi(ids.size(), 1)
	var k := ids.find(pid)
	if k < 0:
		k = i % n
	var z := court_cz(size_i) + ((float(k) + 0.5) / float(n) * 2.0 - 1.0) * (hz - 1.5)
	var row := 0.0 if n <= 6 else (1.5 if k % 2 == 0 else -1.5)   # big teams: two staggered rows
	return Vector3(side(t) * (float(s["hx"]) * 0.55 + row + randf_range(-0.6, 0.6)), 1.0, z)


## Team identity: the camera starts turned toward the net (the other team).
func home_dir(team: int, _from: Vector3) -> Vector3:
	return Vector3(-side(team), 0, 0)


# ================================================================ rounds (server)

func _fresh_state() -> Dictionary:
	return {"form": 0, "kind": -1, "cone": false, "tube": 1, "spare": START_AMMO - 1, "gold": 0, "reload": 0.0, "prot": 0.0,
		"beat": 0.0, "grab_t": -9.0, "dive_cd": 0.0, "dive_t": 0.0, "refill": 0.0, "last_kind": -1, "in_pen": false,
		"last_shove": 0, "last_shove_t": -99.0, "mud_t": 0.0, "out_t": 0.0, "ticket": false, "launch_t": 0.0,
		"land_t": 0.0, "flying": false, "root_t": 0.0, "dizzy_t": 0.0, "charge_t": 0.0, "charge_dir": Vector3.FORWARD,
		"charge_v": 0.0, "charge_k": 0.0, "wind": 0.0, "dash_t": 0.0, "dash_dir": Vector3.FORWARD, "shell": false,
		"shell_t": 0.0, "atk_cd": 0.0, "flaps": 0, "hover": 0.0, "cling": 0.0, "flop": false, "peck_n": 0, "peck_t": 0.0,
		"denied_t": -99.0, "yank_by": 0, "slime_t": 0.0, "ball": null, "ball_t": 0.0}


func _ensure(pid: int) -> Dictionary:
	if not ps.has(pid):
		ps[pid] = _fresh_state()
	return ps[pid]


## The scripted labs: no filler bots, no win checks, no events, no start protection.
static func _solo_lab() -> bool:
	return Net.lab in ["critter_rocket", "critter_pen", "critter_balance", "critter_reload", "critter_ui", "cc_procgen"]


func server_start() -> void:
	if Net.lab in ["critter_rocket", "critter_pen", "critter_reload", "critter_ui"]:
		round_time = 999.0
	elif Net.lab == "critter_balance":
		round_time = 1e6
	elif Net.lab == "cc_procgen":
		round_time = 999.0
	super()
	if Net.lab == "cc_procgen":
		_lab_procgen()


func _next_round() -> void:
	# pick the court size from the head count before anyone is placed
	_balance()
	size_i = _size_for(players().size())
	_apply_size(size_i)
	super()


func setup_round(_n: int) -> void:
	_round_t = 0.0
	cc_ot = false
	turned = [0, 0]
	_last_human_called = [false, false]
	feed.clear()
	_pen_t = 0.0
	_last_out = _clock
	_alone_t = 0.0
	_event_reset()
	clouds.clear()
	webs.clear()
	slime.clear()
	_bot.clear()
	if pete != null and is_instance_valid(pete):
		game.despawn(pete.eid)
	pete = null
	for r in rockets:
		_fx_all("_c_boom", [r["id"], Vector3.ZERO, 3])
	rockets.clear()
	for p in players():
		var pid: int = p.peer_id
		var keep_last: int = int(_ensure(pid)["last_kind"])
		_make_human(p)
		p.collision_mask = 3
		ps[pid] = _fresh_state()
		ps[pid]["last_kind"] = keep_last
		if not _solo_lab():
			ps[pid]["prot"] = START_PROT
		p.eliminated = false
	if not _solo_lab():
		_lay_cover()
	golds.clear()
	var s := size_of(size_i)
	var n: int = s["gold"]
	for t in 2:
		for k in n / 2:
			var z := court_cz(size_i) + (float(k) + 0.5 - n / 4.0) * (float(s["hz"]) * 1.6 / maxf(n / 2.0, 1.0))
			golds.append([Vector3(side(t) * GOLD_X, 0.35, z), t])
	_dirty = true


func _lay_cover() -> void:
	for e in covers:
		if is_instance_valid(e):
			game.despawn(e.eid)
	covers.clear()
	if level_seed > 0:
		_lay_generated()
		return
	cover_items = CcGen.classic(CcGen.geom(size_i))
	cover_tries.append(0)
	var s := size_of(size_i)
	var hx: float = s["hx"]
	var hz: float = s["hz"]
	var cz := court_cz(size_i)
	for t in 2:
		for k in [-1.0, 1.0]:
			var hp := Vector3(side(t) * hx * 0.45, 0.55, cz + k * hz * 0.45)
			covers.append(game.spawn("prop", Transform3D(Basis(Vector3.UP, PI * 0.5), hp), {"name": "", "parts": [
				{"size": Vector3(2.0, 1.0, 0.6), "color": Color(0.25, 0.52, 0.22)}],
				"mass": 45.0, "fragility": 0.0, "model": "nature/plant_bushLarge"}))
		var cp := Vector3(side(t) * hx * 0.72, 0.45, cz)
		covers.append(game.spawn("prop", Transform3D(Basis(Vector3.UP, side(t) * PI * 0.5), cp), {"name": "", "parts": [
			{"size": Vector3(0.75, 0.85, 1.4), "color": Color(0.9, 0.85, 0.6)}],
			"mass": 14.0, "fragility": 0.0, "model": "furniture/loungeChair"}))


## A generated round: procgen.gd's mirrored set for (seed, round, court size) as props.
func _lay_generated() -> void:
	var gen: Dictionary = CcGen.generate(level_seed, round_n, size_i)
	cover_items = gen["items"]
	cover_tries.append(int(gen["tries"]))
	for k in cover_items.size():
		var it: Dictionary = cover_items[k]
		var kd: Dictionary = CcGen.KINDS[it.k]
		var at := Vector3(float(it.x), float(kd.y), float(it.z))
		covers.append(game.spawn("prop", Transform3D(Basis(Vector3.UP, float(it.yaw)), at), {"name": "", "parts": [
			{"size": kd.size, "color": kd.color}], "mass": kd.mass, "fragility": 0.0, "model": kd.model, "cc": k}))


func server_tick(dt: float) -> void:
	_clock += dt
	_bt += dt
	if fmod(_bt, 0.5) < dt:
		_balance()
	for pid in my_bots:
		if game.players_by_peer.has(pid):
			game.inputs[pid] = bot_input(pid, _bt)
	if Net.lab.begins_with("critter_match"):
		game.inputs[1] = bot_input(1, _bt)
	super(dt)
	if phase != "play":
		_filter_inputs(true)
	_sync_t -= dt
	if _sync_t <= 0.0 or _dirty:
		_sync_t = 0.1
		_dirty = false
		_sync()
	if Net.lab.begins_with("critter_match"):
		_lab_match_tick()
	if Net.lab == "cc_seed_net":
		_lab_seed_tick(dt)


func round_tick(dt: float) -> void:
	_round_t += dt
	if Net.lab == "critter_rocket":
		_lab_rocket_tick(dt)   # (scripts the host's input: before the filter reads it)
	elif Net.lab == "critter_pen":
		_lab_pen_tick(dt)
	elif Net.lab == "critter_balance":
		_lab_balance_tick(dt)
	elif Net.lab == "critter_reload":
		_lab_reload_tick(dt)
	elif Net.lab == "critter_ui":
		_lab_ui_tick(dt)
	_filter_inputs(false)
	_tick_players(dt)
	_tick_rockets(dt)
	_tick_golds()
	_tick_pen(dt)
	_tick_event(dt)
	if not _solo_lab():
		_check_win()
	# NEXT HIT WINS: the first team to make an animal in overtime takes the round
	if cc_ot and phase == "play":
		var d0: int = turned[0] - int(_ot_turned[0])
		var d1: int = turned[1] - int(_ot_turned[1])
		if d0 != d1:
			end_round(team_ids(0 if d0 > d1 else 1))


var comeback_kid := {}
var cc_ot := false            # NEXT HIT WINS overtime is running (a dead-even buzzer)
var _ot_turned := [0, 0]
var ot_rounds := 0            # (labs)


func end_round(winners: Array) -> void:
	# a dead-even buzzer (same humans, same animals made, both teams still in it): NEXT HIT WINS for OT_T
	if phase == "play" and winners.is_empty() and round_left <= 0.0 and not cc_ot and humans_of(0) > 0 and humans_of(1) > 0 \
			and not Net.lab in ["critter_rocket", "critter_pen", "critter_balance", "critter_reload"]:
		cc_ot = true
		ot_rounds += 1
		_ot_turned = turned.duplicate()
		round_left = OT_T
		game.announce("NEXT HIT WINS", true)
		_dirty = true
		return
	if phase == "play":
		for pid in came_back:
			if int(_ensure(pid)["form"]) == 0 and game.players_by_peer.has(pid):
				comeback_kid[pid] = comeback_kid.get(pid, 0) + 1
		came_back.clear()
	if OS.get_environment("CC_LOG") != "" and phase == "play":
		print("[%.1f r%d] END winners %s humans %d/%d players %d/%d" % [_round_t, round_n, winners, humans_of(0), humans_of(1), team_players(0).size(), team_players(1).size()])
	if phase == "play":
		round_lengths.append(snappedf(_round_t, 0.1))
	super(winners)


func humans_of(t: int) -> int:
	var n := 0
	for p in team_players(t):
		var st: Dictionary = _ensure(p.peer_id)
		if int(st["form"]) == 0:
			n += 1
	return n


func _check_win() -> void:
	var h := [humans_of(0), humans_of(1)]
	var n := [team_players(0).size(), team_players(1).size()]
	if n[0] == 0 or n[1] == 0:
		return
	for t in 2:
		if h[t] == 1 and not _last_human_called[t] and n[t] > 1:
			_last_human_called[t] = true
			for p in team_players(t):
				if int(_ensure(p.peer_id)["form"]) == 0:
					game.announce("LAST ONE: %s" % p.pname, true)
		elif h[t] > 1:
			_last_human_called[t] = false
	if h[0] == 0 and h[1] == 0:
		end_round([])
	elif h[0] == 0:
		end_round(team_ids(1))
	elif h[1] == 0:
		end_round(team_ids(0))


func timeout_winners() -> Array:
	var h := [humans_of(0), humans_of(1)]
	if h[0] != h[1]:
		return team_ids(0 if h[0] > h[1] else 1)
	if turned[0] != turned[1]:
		return team_ids(0 if turned[0] > turned[1] else 1)
	return []


# ================================================================ input filter (server)
## The mode owns {slap} (fire), {use} (dive) and, for animals, everything: it keeps each player's real
## input in _raw and hands player.gd a filtered copy (marked "_f" so a stale copy isn't re-filtered).

func _filter_inputs(frozen: bool) -> void:
	for p in players():
		var pid: int = p.peer_id
		var inp: Dictionary = game.inputs.get(pid, {})
		if not inp.has("_f"):
			_raw[pid] = inp
		var raw: Dictionary = _raw.get(pid, {})
		var b: int = int(raw.get("b", 0))
		_press[pid] = b & ~int(_rprev.get(pid, 0))
		_rprev[pid] = b
		var st: Dictionary = _ensure(pid)
		var out := raw.duplicate()
		out["_f"] = true
		var m: Vector2 = raw.get("m", Vector2.ZERO)
		if frozen and phase == "countdown":
			m = Vector2.ZERO
			b = b & 1
		if int(st["form"]) == 0:
			b &= ~8                       # {use} is the dive, not "get in"
			if p.grab_target == null:
				b &= ~4                   # {slap} is the launcher (holding a teammate: it throws them)
			if float(st["beat"]) > 0.0:
				m = Vector2.ZERO
				b = 0
		else:
			b &= ~(2 | 4 | 8 | 16)
			m = _animal_move(p, st, m)
			b = _animal_buttons(p, st, b)
		out["m"] = m
		out["b"] = b
		game.inputs[pid] = out


# ================================================================ players on the court (server)

func _tick_players(dt: float) -> void:
	for p in players():
		var pid: int = p.peer_id
		var st: Dictionary = _ensure(pid)
		var pr: int = int(_press.get(pid, 0))
		var raw_b: int = int(_raw.get(pid, {}).get("b", 0))
		st["dive_cd"] = maxf(0.0, float(st["dive_cd"]) - dt)
		st["dive_t"] = maxf(0.0, float(st["dive_t"]) - dt)
		if float(st["prot"]) > 0.0:
			st["prot"] = maxf(0.0, float(st["prot"]) - dt)
		if pr & 2:
			st["grab_t"] = _clock
		if float(st["beat"]) > 0.0:
			st["beat"] = float(st["beat"]) - dt
			if float(st["beat"]) <= 0.0:
				_to_pen(p)
			continue
		if int(st["form"]) != 0:
			_tick_animal(p, st, dt)
			continue
		if bool(st["flying"]):
			st["land_t"] = float(st["land_t"]) - dt
			_tick_landing(p, st)
		# reload
		if float(st["reload"]) > 0.0:
			st["reload"] = float(st["reload"]) - dt
			if float(st["reload"]) <= 0.0 and int(st["spare"]) > 0 and int(st["tube"]) == 0:
				st["spare"] = int(st["spare"]) - 1
				st["tube"] = 1
				_dirty = true
		# the launcher refills by itself: one rocket every REFILL_T while it isn't full (no rack to walk to)
		if int(st["tube"]) + int(st["spare"]) < MAG:
			st["refill"] = float(st["refill"]) + dt * (BEHIND_K if humans_of(p.team) < humans_of(1 - p.team) else 1.0)
			if float(st["refill"]) >= REFILL_T:
				st["refill"] = 0.0
				_give_rocket(st)
				Audio_at_all("click", p.global_position, 0.6)
			if _refill_q(st) != int(st.get("refill_q", -1)):
				st["refill_q"] = _refill_q(st)
				_dirty = true
		else:
			st["refill"] = 0.0
		# dive
		if (pr & 8) and p.grab_target == null and p.knocked <= 0.0 and float(st["dive_cd"]) <= 0.0:
			var mv: Vector2 = _raw.get(pid, {}).get("m", Vector2.ZERO)
			var d3: Vector3 = Vector3(mv.x, 0, mv.y).normalized() if mv.length() > 0.2 else p.aim_flat
			p.apply_central_impulse((d3 * 7.0 + Vector3.UP * 2.5) * p.mass)
			p.angular_velocity += d3.cross(Vector3.DOWN) * 4.0
			p.knock(DIVE_LOW)
			st["dive_cd"] = DIVE_CD
			st["dive_t"] = DIVE_LOW
		# fire
		if (pr & 4) and p.grab_target == null and p.knocked <= 0.0 and p.vehicle == null:
			if int(st["tube"]) > 0 and float(st["reload"]) <= 0.0:
				_fire(p, st)
		# fell off somehow
		if p.global_position.y < -2.0:
			respawn(p, round_spawn(pid, 0) + Vector3.UP)


## The refill bar in 16 steps (sent in the 10 Hz state; the widget smooths it).
static func _refill_q(st: Dictionary) -> int:
	return clampi(int(float(st["refill"]) / REFILL_T * 15.0), 0, 15)


func _give_rocket(st: Dictionary) -> bool:
	if int(st["tube"]) == 0 and float(st["reload"]) <= 0.0:
		st["tube"] = 1
	elif int(st["spare"]) < CARRY_MAX:
		st["spare"] = int(st["spare"]) + 1
	elif int(st["tube"]) == 0:
		st["spare"] = int(st["spare"]) - 1
		st["tube"] = 1
		st["spare"] = int(st["spare"]) + 1
	else:
		return false
	_dirty = true
	return true


func _tick_golds() -> void:
	if golds.is_empty():
		return
	var keep: Array = []
	for g in golds:
		var gp: Vector3 = g[0]
		var taken := false
		for p in players():
			var st: Dictionary = _ensure(p.peer_id)
			if int(st["form"]) != 0 or float(st["beat"]) > 0.0:
				continue
			if p.global_position.distance_to(gp + Vector3.UP * 0.5) < 1.1 and _give_rocket(st):
				st["gold"] = int(st["gold"]) + 1
				taken = true
				Audio_at_all("jingle", gp, 0.5)
				break
		if not taken:
			keep.append(g)
	if keep.size() != golds.size():
		golds = keep
		_dirty = true


# ================================================================ the launcher (server + client aim)

## Where a shot goes: yaw from the camera, elevation from the camera pitch (+ELEV_BIAS, look up to lob,
## down to rocket-jump), softly snapped onto an enemy human in front of you. cands: [[pos, team], ...].
static func aim_dir(origin: Vector3, aim: Vector3, my_team: int, cands: Array) -> Vector3:
	var flat := Vector3(aim.x, 0, aim.z)
	if flat.length() < 0.05:
		flat = Vector3(0, 0, -1)
	flat = flat.normalized()
	var pitch := asin(clampf(aim.y, -1.0, 1.0))
	var elev := clampf(pitch + deg_to_rad(ELEV_BIAS), deg_to_rad(-85.0), deg_to_rad(55.0))
	if elev > deg_to_rad(-10.0) and elev < deg_to_rad(22.0):
		var best = null
		var ba := deg_to_rad(ASSIST_DEG)
		for c in cands:
			if int(c[1]) == my_team:
				continue
			var to: Vector3 = (c[0] as Vector3) + Vector3.UP * 0.1 - origin
			var tf := Vector3(to.x, 0, to.z)
			var d := tf.length()
			if d < 1.0 or d > ASSIST_RANGE:
				continue
			var ang := flat.angle_to(tf / d)
			if ang < ba:
				ba = ang
				best = to
		if best != null:
			var lob = lob_dir(best)
			if lob != null:
				return lob
	return (flat * cos(elev) + Vector3.UP * sin(elev)).normalized()


## The low launch direction that reaches `to` (relative) at R_SPEED under R_G (null if out of reach).
static func lob_dir(to: Vector3):
	var tf := Vector3(to.x, 0, to.z)
	var dx := tf.length()
	if dx < 0.01:
		return null
	var v2 := R_SPEED * R_SPEED
	var disc := v2 * v2 - R_G * (R_G * dx * dx + 2.0 * to.y * v2)
	if disc < 0.0:
		return null
	var a := atan((v2 - sqrt(disc)) / (R_G * dx))
	var f: Vector3 = tf / dx
	return (f * cos(a) + Vector3.UP * sin(a)).normalized()


func _muzzle(p) -> Vector3:
	return p.global_position + Vector3.UP * 0.5 + p.aim_flat * 0.55


func _cands() -> Array:
	var out: Array = []
	for p in players():
		var st: Dictionary = _ensure(p.peer_id)
		if int(st["form"]) == 0 and float(st["beat"]) <= 0.0:
			out.append([p.global_position, p.team])
	return out


func _fire(p, st: Dictionary) -> void:
	var dir := aim_dir(_muzzle(p), p.aim, p.team, _cands())
	var gold := int(st["gold"]) > 0
	if gold:
		st["gold"] = int(st["gold"]) - 1
	st["tube"] = 0
	st["reload"] = RELOAD
	_dirty = true
	shots += 1
	p.facing = Vector3(dir.x, 0, dir.z).normalized() if Vector3(dir.x, 0, dir.z).length() > 0.1 else p.facing
	launch(p.peer_id, _muzzle(p), dir * R_SPEED, p.team, gold)
	p.apply_central_impulse(-dir * 30.0)


## A rocket starts flying (server). Returns its id.
func launch(by: int, pos: Vector3, vel: Vector3, team: int, gold := false) -> int:
	var p = game.players_by_peer.get(by)
	var r := {"id": _rid, "pos": pos, "vel": vel, "team": team, "by": by, "t": 0.0, "gold": gold,
		"rid": p.get_rid() if p != null and is_instance_valid(p) else RID()}
	_rid += 1
	rockets.append(r)
	_fx_all("_c_rocket", [r["id"], pos, vel, team, gold])
	return int(r["id"])


func _tick_rockets(dt: float) -> void:
	if rockets.is_empty():
		return
	var space := get_world_3d().direct_space_state
	var gone := {}
	# rocket on rocket: both pop
	for i in rockets.size():
		for j in range(i + 1, rockets.size()):
			var a: Dictionary = rockets[i]
			var b: Dictionary = rockets[j]
			if (a["pos"] as Vector3).distance_to(b["pos"]) < 0.7:
				gone[a["id"]] = true
				gone[b["id"]] = true
				var mid: Vector3 = ((a["pos"] as Vector3) + (b["pos"] as Vector3)) * 0.5
				_fx_all("_c_boom", [a["id"], mid, 2])
				_fx_all("_c_boom", [b["id"], mid, 2])
				_announce_feed("ROCKET ON ROCKET!")
	var keep: Array = []
	for r in rockets:
		if gone.has(r["id"]):
			continue
		r["t"] = float(r["t"]) + dt
		var pos: Vector3 = r["pos"]
		var vel: Vector3 = r["vel"]
		vel += Vector3.DOWN * R_G * dt
		var nxt := pos + vel * dt
		r["vel"] = vel
		var done := false
		# people first (forgiving radius against the capsule's axis, so a diver lying flat is low)
		var best = null
		var bd := 1e9
		for p in players():
			if p.peer_id == int(r["by"]) and float(r["t"]) < 0.25:
				continue
			var st: Dictionary = _ensure(p.peer_id)
			if float(st["beat"]) > 0.0:
				continue
			var ax := _axis(p, st)
			var dd := _seg_seg_dist(pos, nxt, ax[0], ax[1])
			if dd < R_RAD:
				var along := pos.distance_to(p.global_position)
				if along < bd:
					bd = along
					best = p
		if best != null:
			done = true
			_hit_body(r, best, nxt)
		else:
			var rq := PhysicsRayQueryParameters3D.create(pos, nxt)
			if r["rid"] is RID and (r["rid"] as RID).is_valid():
				rq.exclude = [r["rid"]]
			rq.collision_mask = 1
			var hit := space.intersect_ray(rq)
			if not hit.is_empty():
				done = true
				var c = hit["collider"]
				if c != null and c.has_meta("is_player"):
					_hit_body(r, c, hit["position"])
				else:
					if c is RigidBody3D and not c.freeze:
						c.apply_impulse(vel.normalized() * 30.0, hit["position"] - c.global_position)
					explode(r, hit["position"], null)
		if not done and (float(r["t"]) > R_LIFE or nxt.y < -3.0):
			done = true
			_fx_all("_c_boom", [r["id"], nxt, 3])
		r["pos"] = nxt
		if not done:
			keep.append(r)
	rockets = keep


## The capsule axis of a body (low when it's lying flat: dives go under rockets).
func _axis(p, st: Dictionary) -> Array:
	var up: Vector3 = p.global_basis.y
	var lo := 0.5 if int(st["form"]) == 0 else 0.15
	var hi := 0.6 if int(st["form"]) == 0 else 0.2
	return [p.global_position - up * lo, p.global_position + up * hi]


static func _seg_seg_dist(p1: Vector3, q1: Vector3, p2: Vector3, q2: Vector3) -> float:
	var pts := Geometry3D.get_closest_points_between_segments(p1, q1, p2, q2)
	return (pts[0] as Vector3).distance_to(pts[1])


## A rocket's body touched a player: maybe a catch, otherwise it goes off on them.
func _hit_body(r: Dictionary, p, at: Vector3) -> void:
	var st: Dictionary = _ensure(p.peer_id)
	var raw_b: int = int(_raw.get(p.peer_id, {}).get("b", 0))
	if int(st["form"]) == 0 and int(r["team"]) != p.team and p.grab_target == null:
		var since: float = _clock - float(st["grab_t"])
		var vflat := Vector3(-(r["vel"] as Vector3).x, 0, -(r["vel"] as Vector3).z)
		var facing_it: bool = vflat.length() > 0.1 and p.aim_flat.angle_to(vflat.normalized()) < deg_to_rad(CATCH_ANG)
		if (raw_b & 2) and since <= CATCH_WIN and facing_it:
			_catch(r, p, st)
			return
		if (raw_b & 2) and since <= 1.2:
			butterfingers[p.peer_id] = butterfingers.get(p.peer_id, 0) + 1
			_announce_feed("BUTTERFINGERS: %s" % p.pname)
	explode(r, at, p)


func _catch(r: Dictionary, p, st: Dictionary) -> void:
	_fx_all("_c_boom", [r["id"], p.global_position + Vector3.UP * 0.4, 1])
	_give_rocket(st)
	catches[p.peer_id] = catches.get(p.peer_id, 0) + 1
	catches_total += 1
	var shooter = game.players_by_peer.get(int(r["by"]))
	var sname := pname_of(int(r["by"]))
	Audio_at_all("grab", p.global_position, 1.0)
	if shooter != null and is_instance_valid(shooter) and int(_ensure(shooter.peer_id)["form"]) == 0 and float(_ensure(shooter.peer_id)["beat"]) <= 0.0:
		var k := _turn(shooter, p.peer_id, "caught")
		game.announce("CATCH! %s" % p.pname, true)
	else:
		game.announce("CATCH! %s" % p.pname, true)


## Boom: transform whoever's in the inner blast (enemy rockets only), shove everyone in the splash.
func explode(r: Dictionary, at: Vector3, direct) -> void:
	_fx_all("_c_boom", [r["id"], at, 0])
	var k := GOLD_K if r["gold"] else 1.0
	var by: int = r["by"]
	var team: int = r["team"]
	var victims: Array = []
	for p in players():
		var st: Dictionary = _ensure(p.peer_id)
		if float(st["beat"]) > 0.0:
			continue
		var ax := _axis(p, st)
		var cp := Geometry3D.get_closest_point_to_segment(at, ax[0], ax[1])
		var d := 0.0 if p == direct else cp.distance_to(at)
		if d > OUTER * k:
			continue
		var own: bool = p.peer_id == by
		var mate: bool = p.team == team and not own
		if int(st["form"]) == 0 and d <= INNER * k and not own and not mate and float(st["prot"]) <= 0.0 and not r.get("soft", false):
			var v = p
			var held = p.grab_target
			if held != null and is_instance_valid(held) and held.has_meta("is_player") and held.team == p.team and int(_ensure(held.peer_id)["form"]) == 0:
				v = held   # human shield!
				shield_holder[p.peer_id] = shield_holder.get(p.peer_id, 0) + 1
				shield_taken[held.peer_id] = shield_taken.get(held.peer_id, 0) + 1
				game.announce("HUMAN SHIELD!", false)
			if not victims.has(v):
				victims.append(v)
			continue
		_shove_splash(p, st, at, d, k, own, mate, by)
	for e in covers:
		if is_instance_valid(e) and e.global_position.distance_to(at) < OUTER * k:
			var dir: Vector3 = (e.global_position - at).normalized()
			e.apply_central_impulse((dir * 5.0 + Vector3.UP * 2.0) * e.mass * k)
	for v in victims:
		_turn(v, by, "hit")


func _shove_splash(p, st: Dictionary, at: Vector3, d: float, k: float, own: bool, mate: bool, by: int) -> void:
	var f := clampf(1.0 - pow(clampf((d - INNER) / (OUTER - INNER), 0.0, 1.0), 1.5), 0.25, 1.0)
	var to: Vector3 = p.global_position - at
	var w := 1.0
	if int(st["form"]) != 0:
		w = float(_stats_of(st)["weight"])
	if own:
		var dir := to.normalized() if to.length() > 0.05 else Vector3.UP
		var add := (dir * JUMP_V * f * k + Vector3.UP * 1.0) / w
		var v: Vector3 = p.linear_velocity
		p.linear_velocity = Vector3(v.x + add.x, maxf(v.y, 0.0) + add.y, v.z + add.z)
		if add.y > 5.0:
			rocket_jumps[by] = rocket_jumps.get(by, 0) + 1
		p.knock(0.35)
		return
	var flat := Vector3(to.x, 0, to.z)
	flat = flat.normalized() if flat.length() > 0.05 else Vector3(randf_range(-1, 1), 0, randf_range(-1, 1)).normalized()
	var add2 := (flat * SPLASH_V * f * k + Vector3.UP * (2.0 + 1.5 * f)) / w
	p.linear_velocity += add2
	p.knock(0.8)
	if mate and int(st["form"]) == 0:
		st["ff_by"] = by
		st["ff_t"] = _clock
	if int(st["form"]) != 0 and by != 0:
		pass   # rockets in the Pen never give ring-out credit


# ================================================================ turning into an animal (server)

## Turns a human into an animal (M1: they sit out on the bench by the Pen). Returns the animal index.
func _turn(p, by: int, why: String) -> int:
	var pid: int = p.peer_id
	var st: Dictionary = _ensure(pid)
	var kind := _roll(p)
	st["form"] = 1
	st["kind"] = kind
	st["ticket"] = not bool(st["cone"])
	st["beat"] = BEAT
	st["tube"] = 0
	st["spare"] = 0
	st["gold"] = 0
	if p.grab_target != null:
		p._release()
	var bp = game.players_by_peer.get(by)
	if bp != null and is_instance_valid(bp) and bp.team != p.team:
		turned[bp.team] += 1
		zookeeper[by] = zookeeper.get(by, 0) + 1
	# friendly fire: a teammate's splash shoved you into this
	if st.has("ff_by") and _clock - float(st.get("ff_t", -99.0)) < 2.0 and int(st["ff_by"]) != by:
		friendly_fire[int(st["ff_by"])] = friendly_fire.get(int(st["ff_by"]), 0) + 1
	_feed("%s → %s (by %s)" % [p.pname.to_upper(), Animals.label(kind), pname_of(by)])
	if OS.get_environment("CC_LOG") != "":
		print("[%.1f r%d] %s team %d turned by %s (%s) humans %d/%d at %s shooter at %s" % [_round_t, round_n, p.pname, p.team, pname_of(by), why, humans_of(0), humans_of(1), p.global_position.snapped(Vector3.ONE * 0.1), bp.global_position.snapped(Vector3.ONE * 0.1) if bp != null and is_instance_valid(bp) else Vector3.ZERO])
	_fx_all("_c_turn", [pid, kind, bp.team if bp != null and is_instance_valid(bp) else p.team, why])
	_dirty = true
	return kind


## Random but not mean: never the same animal twice in a row, never 3 of a kind on one team.
func _roll(p) -> int:
	var st: Dictionary = _ensure(p.peer_id)
	var pool := _animal_pool()
	var count := {}
	for q in team_players(p.team):
		var qs: Dictionary = _ensure(q.peer_id)
		if int(qs["form"]) != 0 and q != p:
			count[int(qs["kind"])] = int(count.get(int(qs["kind"]), 0)) + 1
	var ok: Array = []
	for k in pool:
		if k != int(st["last_kind"]) and int(count.get(k, 0)) < 2:
			ok.append(k)
	if ok.is_empty():
		for k in pool:
			if k != int(st["last_kind"]):
				ok.append(k)
	var pick: int = ok[randi() % ok.size()]
	if pick == int(st["last_kind"]):
		repeat_rolls += 1
	st["last_kind"] = pick
	return pick


## Which animals the roulette can land on.
func _animal_pool() -> Array:
	var all: Array = []
	for k in Animals.KINDS.size():
		all.append(k)
	return all


func _stats_of(st: Dictionary) -> Dictionary:
	return Animals.stats(int(st["kind"]))


## After the beat: the pet carrier drops you into the Pen as your animal.
func _to_pen(p) -> void:
	var st: Dictionary = _ensure(p.peer_id)
	st["in_pen"] = true
	_make_animal(p, int(st["kind"]))
	var drop := _drop_point(p.team)
	respawn(p, drop)
	_fx_all("_c_carrier", [p.peer_id, drop])
	if int(st["kind"]) == 7:
		_give_ball(p, st)
	_dirty = true


func _drop_point(t: int) -> Vector3:
	var r := _pen_r()
	return PEN + Vector3(side(t) * minf(2.0, r * 0.45), PEN_Y + 2.0, randf_range(-0.8, 0.8))


## The player's own body becomes the animal: a short capsule, 60 kg x weight (server physics only).
func _make_animal(p, kind: int) -> void:
	var cs := _shape_node(p)
	if cs != null:
		if not p.has_meta("cc_shape"):
			p.set_meta("cc_shape", cs.shape)
		var cap := CapsuleShape3D.new()
		cap.radius = ANIMAL_R
		cap.height = ANIMAL_H
		cs.shape = cap
	p.mass = 60.0 * float(Animals.stats(kind)["weight"])
	p.eliminated = false
	# animals stay on their feet: a knocked capsule would roll like a log across the ring
	p.global_basis = Basis(Vector3.UP, p.global_rotation.y)
	p.axis_lock_angular_x = true
	p.axis_lock_angular_z = true
	p.set_meta("feel_off", ["jump"])   # flaps, hovers and clings are tuned for plain gravity


func _make_human(p) -> void:
	var st: Dictionary = _ensure(p.peer_id)
	var cs := _shape_node(p)
	if cs != null and p.has_meta("cc_shape"):
		cs.shape = p.get_meta("cc_shape")
		p.remove_meta("cc_shape")
		p.global_position += Vector3.UP * 0.4
	p.mass = 60.0
	p.eliminated = false
	p.axis_lock_angular_x = false
	p.axis_lock_angular_z = false
	p.remove_meta("feel_off")
	_drop_ball(st)


func _shape_node(p) -> CollisionShape3D:
	for c in p.get_children():
		if c is CollisionShape3D:
			return c
	return null


func _animal_move(p, st: Dictionary, m: Vector2) -> Vector2:
	if not bool(st["in_pen"]) or float(st["mud_t"]) > 0.0 or float(st["launch_t"]) > 0.0 or float(st["root_t"]) > 0.0 or bool(st["shell"]):
		return Vector2.ZERO
	if float(st["charge_t"]) > 0.0:
		var cd: Vector3 = st["charge_dir"]
		return Vector2(cd.x, cd.z) * float(st["charge_v"]) / BASE_SPEED
	if float(st["dash_t"]) > 0.0:
		var dd: Vector3 = st["dash_dir"]
		return Vector2(dd.x, dd.z) * DASH_V / BASE_SPEED
	var k: float = float(_stats_of(st)["speed"]) / BASE_SPEED
	if float(st["dizzy_t"]) > 0.0:
		var f := Vector2(p.aim_flat.x, p.aim_flat.z)
		f = f.normalized() if f.length() > 0.1 else Vector2(0, -1)
		m = 2.0 * m.dot(f) * f - m   # left and right swap
		k *= 0.7
	if float(st["wind"]) > 0.0:
		k *= 0.3
	var out := m.limit_length(1.0) * k
	if float(st["slime_t"]) > 0.0:
		var hv := Vector2(p.linear_velocity.x, p.linear_velocity.z) / BASE_SPEED
		out = out.lerp(hv, 0.8)   # slime: you slide, you barely steer
	return out


func _animal_buttons(_p, st: Dictionary, b: int) -> int:
	if not bool(st["in_pen"]) or float(st["mud_t"]) > 0.0 or float(st["launch_t"]) > 0.0 or float(st["root_t"]) > 0.0 or bool(st["shell"]):
		return 0
	if float(st["charge_t"]) > 0.0 or float(st["dash_t"]) > 0.0 or int(st["kind"]) == 4:
		return 0   # snails don't jump
	return b & 1


func _grounded(p) -> bool:
	var q := PhysicsRayQueryParameters3D.create(p.global_position, p.global_position + Vector3.DOWN * (ANIMAL_H * 0.5 + 0.18))
	q.exclude = [p.get_rid()]
	return not p.get_world_3d().direct_space_state.intersect_ray(q).is_empty()


## Everything an animal does, every tick (server).
func _tick_animal(p, st: Dictionary, dt: float) -> void:
	var pid: int = p.peer_id
	for k in ["atk_cd", "root_t", "dizzy_t", "charge_t", "dash_t", "slime_t", "land_t"]:
		st[k] = maxf(0.0, float(st[k]) - dt)
	if not bool(st["in_pen"]):
		return
	# the comeback: in the tube, then fired back onto the court
	if float(st["launch_t"]) > 0.0:
		st["launch_t"] = float(st["launch_t"]) - dt
		p.global_transform = Transform3D(Basis(), tube_point(p.team) + Vector3.UP * 1.6)
		p.linear_velocity = Vector3.ZERO
		if float(st["launch_t"]) <= 0.0:
			_fire_back(p, st)
		return
	# in the mud: climb back in from your team's ladder
	if float(st["mud_t"]) > 0.0:
		st["mud_t"] = float(st["mud_t"]) - dt
		if float(st["mud_t"]) <= 0.0:
			respawn(p, _ladder_point(p.team))
			st["last_shove"] = 0
			st["last_shove_t"] = -99.0
			_dirty = true
		return
	# off the ring: in the mud, or hanging out past the edge for too long (hovering, clinging)
	var radial := Vector2(p.global_position.x - PEN.x, p.global_position.z - PEN.z).length()
	st["out_t"] = float(st["out_t"]) + dt if radial > _pen_r() + 0.7 else 0.0
	if p.global_position.y < PEN_Y - 0.3 or float(st["out_t"]) > OUT_T or _pen_r() < 0.1:
		st["out_t"] = 0.0
		_fell_in_mud(p, st)
		respawn(p, Vector3(p.global_position.x, 0.6, p.global_position.z) if p.global_position.y > PEN_Y - 0.3 else p.global_position)
		return
	# web yank after the root wears off
	if int(st["yank_by"]) != 0 and float(st["root_t"]) <= 0.0:
		var sp = game.players_by_peer.get(int(st["yank_by"]))
		st["yank_by"] = 0
		if sp != null and is_instance_valid(sp):
			var to: Vector3 = sp.global_position - p.global_position
			_shove(p, to, YANK_V, 2.0, sp)
	var ground := _grounded(p)
	var raw: Dictionary = _raw.get(pid, {})
	var rb: int = int(raw.get("b", 0))
	var pr: int = int(_press.get(pid, 0))
	if not _attacks_allowed(st):
		rb = 0
		pr = 0
	var kind: int = st["kind"]
	var fwd: Vector3 = p.facing if p.facing.length() > 0.1 else Vector3(0, 0, -1)
	if ground:
		st["flaps"] = 0
		st["hover"] = 0.0
		st["cling"] = 0.0
	match kind:
		0:   # BEE: sting dash, hover
			if (pr & 4) and float(st["atk_cd"]) <= 0.0:
				st["atk_cd"] = float(_stats_of(st)["cd"])
				st["dash_t"] = DASH_T
				st["dash_dir"] = fwd
				_fx_all("_c_sound", ["kart_boost", p.global_position, 0.6])
			if float(st["dash_t"]) > 0.0:
				var e = _contact(p, 1.0, fwd)
				if e != null:
					_shove(e, fwd, BEE_V, 2.2, p)
					st["dash_t"] = 0.0
			if not ground and (rb & 1) and float(st["hover"]) < HOVER_T:
				st["hover"] = float(st["hover"]) + dt
				var v: Vector3 = p.linear_velocity
				var home := _home_pull(p, 3.2)
				p.linear_velocity = Vector3(lerpf(v.x, home.x, 0.12), lerpf(v.y, 0.4, 0.3), lerpf(v.z, home.z, 0.12))
		1:   # SKUNK: stink cloud
			if (pr & 4) and float(st["atk_cd"]) <= 0.0:
				st["atk_cd"] = float(_stats_of(st)["cd"])
				clouds.append({"pos": p.global_position - fwd * 0.3, "t": CLOUD_T, "team": p.team, "by": pid})
				for e in _near(p, 1.6):
					if _team_of_body(e) != p.team:
						_shove(e, _bpos(e) - p.global_position, SKUNK_PUSH, 1.5, p)
				_fx_all("_c_cloud", [p.global_position - fwd * 0.3, CLOUD_T])
		2:   # CHICKEN: peck flurry, flutter jumps
			if (pr & 4) and float(st["atk_cd"]) <= 0.0:
				st["atk_cd"] = float(_stats_of(st)["cd"])
				st["peck_n"] = 4
				st["peck_t"] = 0.0
			if int(st["peck_n"]) > 0:
				st["peck_t"] = float(st["peck_t"]) - dt
				if float(st["peck_t"]) <= 0.0:
					st["peck_t"] = PECK_GAP
					st["peck_n"] = int(st["peck_n"]) - 1
					var last := int(st["peck_n"]) == 0
					for e in _in_front(p, PECK_R, fwd, 70.0):
						var to: Vector3 = _bpos(e) - p.global_position
						_shove(e, to if to.length() > 0.1 else fwd, PECK_LAST if last else PECK_V, 2.2 if last else 0.9, p)
					_fx_all("_c_sound", ["slap", p.global_position, 0.5 if not last else 0.9])
			if not ground and (pr & 1) and int(st["flaps"]) < FLAPS:
				st["flaps"] = int(st["flaps"]) + 1
				var v2: Vector3 = p.linear_velocity
				var home2 := _home_pull(p, 1.5)
				p.linear_velocity = Vector3(v2.x + home2.x * 0.15, FLAP_V, v2.z + home2.z * 0.15)
				_fx_all("_c_sound", ["jump", p.global_position, 0.5])
		3:   # GOAT: wind up, charge
			if (rb & 4) and float(st["atk_cd"]) <= 0.0 and float(st["charge_t"]) <= 0.0:
				st["wind"] = minf(float(st["wind"]) + dt, 1.0)
			elif float(st["wind"]) > 0.0:
				var w: float = st["wind"]
				st["wind"] = 0.0
				if w > 0.12:
					st["atk_cd"] = float(_stats_of(st)["cd"])
					st["charge_t"] = CHARGE_T
					st["charge_k"] = w
					st["charge_v"] = 6.0 + 5.0 * w
					st["charge_dir"] = fwd
					_fx_all("_c_sound", ["kart_boost", p.global_position, 0.8])
			if float(st["charge_t"]) > 0.0:
				var cdir: Vector3 = st["charge_dir"]
				var e = _contact(p, 1.05, cdir)
				if e != null:
					var ck: float = st["charge_k"]
					_shove(e, cdir, 4.0 + (GOAT_V - 4.0) * ck, 2.5 + 1.5 * ck, p)
					st["charge_t"] = 0.0
		4:   # SNAIL: shell bunker, slime trail
			var w4: float = float(_stats_of(st)["weight"])
			if (rb & 4) and float(st["atk_cd"]) <= 0.0 and float(st["shell_t"]) < SHELL_MAX:
				if not bool(st["shell"]):
					st["shell"] = true
					st["shell_t"] = 0.0
					_dirty = true
				st["shell_t"] = float(st["shell_t"]) + dt
				p.mass = 60.0 * w4 * 12.0
				p.linear_velocity = Vector3(0, minf(p.linear_velocity.y, 0.0), 0)
			elif bool(st["shell"]):
				st["shell"] = false
				st["shell_t"] = 0.0
				st["atk_cd"] = float(_stats_of(st)["cd"])
				p.mass = 60.0 * w4
				_dirty = true
				for e in _near(p, 1.5):
					_shove(e, _bpos(e) - p.global_position, SHELL_POP, 1.5, p)
				_fx_all("_c_sound", ["poof", p.global_position, 0.8])
			st["slime_drop"] = float(st.get("slime_drop", 0.0)) - dt
			if float(st["slime_drop"]) <= 0.0 and Vector2(p.linear_velocity.x, p.linear_velocity.z).length() > 0.8:
				st["slime_drop"] = 0.3
				slime.append([p.global_position - Vector3.UP * 0.45, SLIME_T, p.team])
				if slime.size() > 40:
					slime.pop_front()
		5:   # SPIDER: web shot, cling to the edge
			if (pr & 4) and float(st["atk_cd"]) <= 0.0:
				st["atk_cd"] = float(_stats_of(st)["cd"])
				var dir := fwd
				var tgt = _nearest_enemy(p, WEB_RANGE)
				if tgt != null:
					var to3: Vector3 = _bpos(tgt) - p.global_position
					to3.y = 0.0
					if to3.length() > 0.1 and fwd.angle_to(to3.normalized()) < deg_to_rad(25.0):
						dir = to3.normalized()
				var wb := {"id": _rid, "pos": p.global_position + Vector3.UP * 0.1 + dir * 0.5, "vel": dir * WEB_V, "t": 0.0, "by": pid, "team": p.team}
				_rid += 1
				webs.append(wb)
				_fx_all("_c_web", [wb["id"], wb["pos"], wb["vel"]])
			var off := Vector2(p.global_position.x - PEN.x, p.global_position.z - PEN.z).length() > _pen_r() - 0.2
			if off and not ground and (rb & 1) and float(st["cling"]) < CLING_T:
				st["cling"] = float(st["cling"]) + dt
				var home3 := _home_pull(p, 2.6)
				p.linear_velocity = Vector3(home3.x, maxf(p.linear_velocity.y, 0.6), home3.z)
		6:   # PIG: belly flop shockwave (in the air), shove (on the ground)
			if (pr & 4) and float(st["atk_cd"]) <= 0.0:
				if not ground:
					st["flop"] = true
					p.linear_velocity = Vector3(p.linear_velocity.x * 0.5, -FLOP_DROP, p.linear_velocity.z * 0.5)
				else:
					st["atk_cd"] = 1.0
					for e in _in_front(p, 1.5, fwd, 60.0):
						_shove(e, fwd, PIG_SHOVE, 1.8, p)
					_fx_all("_c_sound", ["slap", p.global_position, 0.8])
			if bool(st["flop"]) and ground:
				st["flop"] = false
				st["atk_cd"] = float(_stats_of(st)["cd"])
				for e in _near(p, WAVE_R):
					var out: Vector3 = _bpos(e) - p.global_position
					var air: bool = e.has_meta("is_player") and not _grounded(e)
					var kpop := 1.6 if air and int(_ensure(e.peer_id)["kind"]) in [0, 2] else 1.0
					_shove(e, out, WAVE_V * kpop, 2.5 * kpop, p)
				_fx_all("_c_wave", [p.global_position + Vector3.DOWN * 0.45])
		7:   # DUNG BEETLE: kick the ball
			var ball = st.get("ball")
			if ball != null and is_instance_valid(ball):
				if (pr & 4) and float(st["atk_cd"]) <= 0.0 and ball.global_position.distance_to(p.global_position) < 2.2:
					st["atk_cd"] = float(_stats_of(st)["cd"])
					var aim3 := fwd
					var tg = _nearest_enemy(p, 10.0)
					if tg != null:
						var tb: Vector3 = _bpos(tg) - ball.global_position
						tb.y = 0.0
						if tb.length() > 0.1 and fwd.angle_to(tb.normalized()) < deg_to_rad(40.0):
							aim3 = tb.normalized()
					ball.linear_velocity = aim3 * BALL_KICK + Vector3.UP * 1.0
					st["ball_t"] = 0.0
					_fx_all("_c_sound", ["impact", ball.global_position, 0.8])
				elif (pr & 4) and float(st["atk_cd"]) <= 0.0:
					st["atk_cd"] = 1.0   # no ball at your feet: a horn butt
					for e in _in_front(p, 1.4, fwd, 60.0):
						_shove(e, fwd, HORN_V, 1.8, p)
					_fx_all("_c_sound", ["slap", p.global_position, 0.8])
			elif bool(st["in_pen"]):
				_give_ball(p, st)


func _attacks_allowed(st: Dictionary) -> bool:
	return float(st["root_t"]) <= 0.0 and float(st["mud_t"]) <= 0.0 and float(st["launch_t"]) <= 0.0


## A pull back toward the middle of the ring (bee hover, spider cling, chicken flutter).
func _home_pull(p, spd: float) -> Vector3:
	var to: Vector3 = PEN - p.global_position
	to.y = 0.0
	return to.normalized() * spd if to.length() > 0.3 else Vector3.ZERO


# ---------------------------------------------------------------- who can be hit in the Pen

## Everybody fighting in the Pen right now: animal players (not in the mud or a tube) and Pete.
func _fighters() -> Array:
	var out: Array = []
	for p in players():
		var st: Dictionary = _ensure(p.peer_id)
		if int(st["form"]) != 0 and bool(st["in_pen"]) and float(st["mud_t"]) <= 0.0 and float(st["launch_t"]) <= 0.0:
			out.append(p)
	if pete != null and is_instance_valid(pete) and float(pete_st.get("mud_t", 0.0)) <= 0.0:
		out.append(pete)
	return out


func _team_of_body(b) -> int:
	if b == pete:
		return -1
	return int(b.team) if b != null and is_instance_valid(b) and b.has_meta("is_player") else -1


func _bpos(b) -> Vector3:
	return b.global_position


func _enemies(p) -> Array:
	var t := _team_of_body(p)
	var out: Array = []
	for e in _fighters():
		if e != p and (_team_of_body(e) != t or t < 0):
			out.append(e)
	return out


func _nearest_enemy(p, max_d: float):
	var best = null
	var bd := max_d
	for e in _enemies(p):
		var d: float = _bpos(e).distance_to(p.global_position)
		if d < bd:
			bd = d
			best = e
	return best


## The first enemy touching the front of p (charges and dashes).
func _contact(p, reach: float, dir: Vector3):
	for e in _enemies(p):
		var to: Vector3 = _bpos(e) - p.global_position
		if absf(to.y) > 1.2:
			continue
		to.y = 0.0
		if to.length() < reach + ANIMAL_R and (to.length() < 0.3 or dir.angle_to(to.normalized()) < deg_to_rad(75.0)):
			return e
	return null


func _in_front(p, reach: float, dir: Vector3, cone: float) -> Array:
	var out: Array = []
	for e in _enemies(p):
		var to: Vector3 = _bpos(e) - p.global_position
		if absf(to.y) > 1.2:
			continue
		to.y = 0.0
		if to.length() < reach + ANIMAL_R and (to.length() < 0.3 or dir.angle_to(to.normalized()) < deg_to_rad(cone)):
			out.append(e)
	return out


## Everybody (any team) near p, except p: shockwaves and shell pops hit teammates too.
func _near(p, r: float) -> Array:
	var out: Array = []
	for e in _fighters():
		if e != p and _bpos(e).distance_to(p.global_position) < r + ANIMAL_R:
			out.append(e)
	return out


## A punched-up shove (on top of the physics), divided by the target's weight. Snails in their shell
## don't budge: the attacker bounces off at 1.5x instead. An enemy's shove is remembered for credit.
func _shove(b, dir: Vector3, spd: float, up: float, by, depth := 0) -> void:
	if b == null or not is_instance_valid(b):
		return
	var flat := Vector3(dir.x, 0, dir.z)
	flat = flat.normalized() if flat.length() > 0.01 else Vector3(randf_range(-1, 1), 0, randf_range(-1, 1)).normalized()
	var w := float(Animals.PETE_STATS["weight"])
	var bst := {}
	if b.has_meta("is_player"):
		bst = _ensure(b.peer_id)
		if bool(bst.get("shell", false)):
			if by != null and is_instance_valid(by) and by != b and depth == 0:
				_shove(by, -flat, spd * SHELL_BOUNCE, 2.0, b, 1)
				_fx_all("_c_sound", ["impact_heavy", b.global_position, 1.0])
			return
		w = float(_stats_of(bst)["weight"]) if int(bst["form"]) != 0 else 1.0
	b.linear_velocity += (flat * spd * SHOVE_K + Vector3.UP * up) / w
	if b.has_meta("is_player"):
		b.knock(clampf(spd / w * 0.07, 0.3, 1.1))
	var bt := _team_of_body(b)
	var at := _team_of_body(by)
	if by != null and is_instance_valid(by) and by != b and (bt != at or bt < 0):
		var who: int = by.peer_id if by.has_meta("is_player") else PETE_ID
		if b.has_meta("is_player"):
			bst["last_shove"] = who
			bst["last_shove_t"] = _clock
		elif b == pete:
			pete_st["last_shove"] = who
			pete_st["last_shove_t"] = _clock
	if b.has_meta("is_player"):
		_fx_all("_c_sound", ["oof", b.global_position, 0.6])


# ---------------------------------------------------------------- ring-outs and comebacks

func _ladder_point(t: int) -> Vector3:
	var r := _pen_r()
	return PEN + Vector3(side(t) * r * 0.55, PEN_Y + 1.0, randf_range(-0.6, 0.6))


func _fell_in_mud(p, st: Dictionary) -> void:
	st["mud_t"] = MUD_T
	st["shell"] = false
	st["charge_t"] = 0.0
	st["wind"] = 0.0
	p.mass = 60.0 * float(_stats_of(st)["weight"])
	_dirty = true
	_fx_all("_c_sound", ["splat", p.global_position, 1.0])
	_last_out = _clock
	var who: int = int(st["last_shove"])
	if OS.get_environment("CC_LOG") != "" and Net.lab == "critter_balance":
		print("  mud: %s (%s) credit %s, r %.1f, at %s" % [p.pname, Animals.label(int(st["kind"])), who != 0 and _clock - float(st["last_shove_t"]) <= CREDIT_T, _pen_r(), (p.global_position - PEN).snapped(Vector3.ONE * 0.1)])
	if who != 0 and _clock - float(st["last_shove_t"]) <= CREDIT_T:
		_ringout(who, p)
	else:
		self_falls[p.peer_id] = self_falls.get(p.peer_id, 0) + 1
		_feed("%s fell off all on their own" % p.pname)
	st["last_shove"] = 0


## `who` knocked `victim` (a player or Pete) into the mud.
func _ringout(who: int, victim) -> void:
	var vname: String = "PETE" if victim == pete else str(victim.pname)
	if who == PETE_ID:
		_feed("PETE THE POSSUM knocked %s off" % vname)
		return
	var p = game.players_by_peer.get(who)
	if p == null or not is_instance_valid(p):
		return
	var st: Dictionary = _ensure(who)
	if int(st["form"]) == 0:
		return
	apex[who] = apex.get(who, 0) + 1
	pen_outs += 1
	if bool(st["ticket"]) and _clock >= float(st["denied_t"]) and float(st["launch_t"]) <= 0.0:
		_comeback(p, st)
		_feed("%s knocked %s off" % [p.pname, vname])
	elif not bool(st["ticket"]):
		denied[who] = denied.get(who, 0) + 1
		if victim != pete and victim.has_meta("is_player"):
			var vs: Dictionary = _ensure(victim.peer_id)
			vs["denied_t"] = _clock + DENY_T
		_feed("DENIED! %s knocked %s off" % [p.pname, vname])
	else:
		_feed("%s knocked %s off (still DENIED)" % [p.pname, vname])


func _comeback(p, st: Dictionary) -> void:
	st["launch_t"] = TUBE_T
	st["ticket"] = false
	st["shell"] = false
	st["charge_t"] = 0.0
	_drop_ball(st)
	comebacks_total += 1
	came_back[p.peer_id] = true
	game.announce("COMEBACK! %s" % p.pname, true)
	_fx_all("_c_sound", ["jingle", p.global_position, 1.0])
	_dirty = true


## Out of the launch tube in a high arc onto your own half, human again, with the cone of shame.
func _fire_back(p, st: Dictionary) -> void:
	_make_human(p)
	st["form"] = 0
	st["kind"] = -1
	st["in_pen"] = false
	st["cone"] = true
	st["tube"] = 1
	st["spare"] = START_AMMO - 1
	st["refill"] = 0.0
	st["reload"] = 0.0
	var start := tube_point(p.team) + Vector3.UP * 2.2
	var s := size_of(size_i)
	var target := Vector3(side(p.team) * float(s["hx"]) * 0.5, 1.0, court_cz(size_i) + randf_range(-2.0, 2.0))
	p.global_transform = Transform3D(Basis(), start)
	var v := (target - start) / FLY_T
	v.y += 0.5 * 9.8 * FLY_T
	p.linear_velocity = v
	p.knock(FLY_T)
	p.collision_mask = 1   # fly over the hedges (the player-only walls)
	st["land_t"] = FLY_T + 0.1
	st["prot"] = PROTECT + FLY_T
	st["flying"] = true
	_fx_all("_c_launch", [p.peer_id, start])
	_dirty = true


func _tick_landing(p, st: Dictionary) -> void:
	if bool(st.get("flying", false)) and float(st["land_t"]) <= 0.0:
		st["flying"] = false
		p.collision_mask = 3
		game.fx("poof", p.global_position, 1.2)


# ---------------------------------------------------------------- the Pen itself (server)

var clouds: Array = []        # {pos, t, team, by}
var webs: Array = []          # {id, pos, vel, t, by, team}
var slime: Array = []         # [pos, t, team]
var pete = null
var pete_st := {}
var _alone_t := 0.0
var _last_out := 0.0         # clock of the last fall into the mud
var _pen_t := 0.0             # clock for the shrinking ring (the round clock; the balance lab resets it)
# match stats
var apex := {}
var denied := {}
var self_falls := {}
var came_back := {}
var pen_outs := 0
var petes := 0


func _pen_r() -> float:
	var base := float(size_of(size_i)["pen_r"])
	if Net.lab == "critter_balance":
		base = BAL_R
	if _pen_t < SHRINK_AT:
		return base
	var steps := int((_pen_t - SHRINK_AT) / SHRINK_EVERY) + 1
	if float(steps) > base - PEN_MIN + 1.0:
		return 0.05   # the last pedestal sinks too: everyone left ends up in the mud
	return maxf(base - float(steps), PEN_MIN)


func _pen_warn() -> bool:
	if _pen_t < SHRINK_AT - 1.5:
		return false
	var next := SHRINK_AT if _pen_t < SHRINK_AT else SHRINK_AT + (floorf((_pen_t - SHRINK_AT) / SHRINK_EVERY) + 1.0) * SHRINK_EVERY
	var base := float(size_of(size_i)["pen_r"]) if Net.lab != "critter_balance" else BAL_R
	var steps_then := int((next - SHRINK_AT) / SHRINK_EVERY) + 1
	return next - _pen_t < 1.5 and base - float(steps_then) >= PEN_MIN - 0.01


func _tick_pen(dt: float) -> void:
	# a stalemate (no ring-out for a while) makes the ring crumble faster
	_pen_t += dt * (STALE_RATE if _clock - _last_out > STALE_T else 1.0)
	if _plat_shape != null:
		_plat_shape.radius = _pen_r()
	# clouds
	var keep: Array = []
	for c in clouds:
		c["t"] = float(c["t"]) - dt
		if float(c["t"]) <= 0.0:
			continue
		keep.append(c)
		for e in _fighters():
			if e == pete or _team_of_body(e) == int(c["team"]):
				continue
			var d: Vector3 = _bpos(e) - (c["pos"] as Vector3)
			if Vector2(d.x, d.z).length() < CLOUD_R and absf(d.y) < 1.5:
				var es: Dictionary = _ensure(e.peer_id)
				if float(es["dizzy_t"]) <= 0.0:
					_dirty = true
				es["dizzy_t"] = DIZZY_T
	clouds = keep
	# webs
	var wk: Array = []
	for w in webs:
		w["t"] = float(w["t"]) + dt
		var pos: Vector3 = w["pos"]
		var nxt: Vector3 = pos + (w["vel"] as Vector3) * dt
		var hit = null
		for e in _fighters():
			if e == game.players_by_peer.get(int(w["by"])) or (_team_of_body(e) == int(w["team"]) and e != pete):
				continue
			if _seg_seg_dist(pos, nxt, _bpos(e) + Vector3.DOWN * 0.3, _bpos(e) + Vector3.UP * 0.3) < 0.6:
				hit = e
				break
		w["pos"] = nxt
		if hit != null:
			_fx_all("_c_web_end", [w["id"], nxt, true])
			if hit == pete:
				pete_st["root_t"] = WEB_ROOT
				pete_st["yank_by"] = int(w["by"])
			else:
				var hs: Dictionary = _ensure(hit.peer_id)
				hs["root_t"] = WEB_ROOT
				hs["yank_by"] = int(w["by"])
				hs["charge_t"] = 0.0
				hs["wind"] = 0.0
				hs["dash_t"] = 0.0
				hit.linear_velocity = Vector3(0, minf(hit.linear_velocity.y, 0.0), 0)
				_dirty = true
			continue
		if float(w["t"]) * WEB_V > WEB_RANGE or nxt.y < PEN_Y - 1.0:
			_fx_all("_c_web_end", [w["id"], nxt, false])
			continue
		wk.append(w)
	webs = wk
	# slime
	var sk: Array = []
	for s in slime:
		s[1] = float(s[1]) - dt
		if float(s[1]) > 0.0:
			sk.append(s)
	slime = sk
	if not slime.is_empty():
		for e in _fighters():
			if e == pete:
				continue
			for s in slime:
				if int(s[2]) == e.team:
					continue
				var d2: Vector3 = _bpos(e) - (s[0] as Vector3)
				if Vector2(d2.x, d2.z).length() < 0.75 and absf(d2.y) < 1.0:
					_ensure(e.peer_id)["slime_t"] = 0.25
					break
	_tick_balls(dt)
	_tick_pete(dt)


# ---------------------------------------------------------------- the dung ball

func _give_ball(p, st: Dictionary) -> void:
	_drop_ball(st)
	var ball = game.spawn("prop", p.global_position + p.facing * 1.1 + Vector3.UP * 0.2, {"name": "", "parts": [
		{"shape": "sphere", "radius": BALL_R, "color": Color(0.45, 0.3, 0.15)},
		{"size": Vector3(0.5, 0.03, 0.05), "offset": Vector3(0.1, BALL_R - 0.02, 0.1), "rot": Vector3(0, 30, 0), "color": Color(0.85, 0.75, 0.35), "nocol": true},
		{"size": Vector3(0.4, 0.03, 0.05), "offset": Vector3(-0.2, 0.2, BALL_R - 0.05), "rot": Vector3(60, -20, 0), "color": Color(0.85, 0.75, 0.35), "nocol": true},
	], "mass": BALL_MASS, "fragility": 0.0, "nograb": true, "bounce": 0.3})
	st["ball"] = ball
	st["ball_t"] = 9.0
	balls[ball.eid] = p.peer_id


func _drop_ball(st: Dictionary) -> void:
	var ball = st.get("ball")
	st["ball"] = null
	if ball != null and is_instance_valid(ball):
		balls.erase(ball.eid)
		game.despawn(ball.eid)


var balls := {}               # ball eid -> beetle pid
var _ball_hit := {}           # "ball:body" -> clock of the last hit


func _tick_balls(dt: float) -> void:
	for eid in balls.keys():
		var ball = game.entities.get(eid)
		var pid: int = balls[eid]
		var p = game.players_by_peer.get(pid)
		if ball == null or not is_instance_valid(ball) or p == null or not is_instance_valid(p):
			balls.erase(eid)
			continue
		var st: Dictionary = _ensure(pid)
		st["ball_t"] = float(st["ball_t"]) + dt
		if ball.global_position.y < PEN_Y - 0.8:
			reset_prop(ball, p.global_position + p.facing * 1.1 + Vector3.UP * 0.8)
			continue
		var to: Vector3 = p.global_position - ball.global_position
		to.y = 0.0
		if float(st["ball_t"]) > BALL_BACK and to.length() > 1.3:
			var hv := Vector3(ball.linear_velocity.x, 0, ball.linear_velocity.z)
			ball.apply_central_force((to.normalized() * 5.0 - hv) * 3.0 * ball.mass)
		var bv: Vector3 = ball.linear_velocity
		var spd := Vector2(bv.x, bv.z).length()
		if spd < 3.0:
			continue
		for e in _fighters():
			var key := "%d:%d" % [eid, e.get_instance_id()]
			if _clock - float(_ball_hit.get(key, -9.0)) < 0.6:
				continue
			if e == p and spd < 6.0:
				continue   # it rolls back to you gently; only a hard bounce flattens its owner
			if _bpos(e).distance_to(ball.global_position) < BALL_R + ANIMAL_R + 0.1:
				_ball_hit[key] = _clock
				_shove(e, bv, minf(spd * 1.0, BALL_HIT_MAX), 2.2, p if e != p else null)


# ---------------------------------------------------------------- Pete the Possum

## Pete's one job: alone in the Pen for ALONE_T (no enemy animals)? He waddles in as the stand-in enemy (the
## arrow marks him; knock him off to come back). He leaves when a real enemy arrives.
func _tick_pete(dt: float) -> void:
	var t_in := [0, 0]
	for p in players():
		var st: Dictionary = _ensure(p.peer_id)
		if int(st["form"]) != 0 and bool(st["in_pen"]) and float(st["launch_t"]) <= 0.0:
			t_in[clampi(p.team, 0, 1)] += 1
	var lonely: bool = (int(t_in[0]) > 0) != (int(t_in[1]) > 0)
	if pete != null and is_instance_valid(pete):
		if not lonely:
			game.fx("poof", pete.global_position, 1.0)
			_feed("PETE THE POSSUM waddles off (a real enemy is here)")
			game.despawn(pete.eid)
			pete = null
		else:
			_drive_pete(dt)
		_alone_t = 0.0
		return
	pete = null
	_alone_t = _alone_t + dt if lonely else 0.0
	if _alone_t >= ALONE_T:
		_alone_t = 0.0
		_spawn_pete()


func _spawn_pete() -> void:
	var lone_team := 0
	for p in players():
		var st: Dictionary = _ensure(p.peer_id)
		if int(st["form"]) != 0 and bool(st["in_pen"]):
			lone_team = p.team
	pete = game.spawn("prop", PEN + Vector3(-side(lone_team) * 1.5, PEN_Y + 1.5, 0), {"name": "", "parts": Animals.prop_parts(Animals.PETE),
		"mass": 60.0 * float(Animals.PETE_STATS["weight"]), "fragility": 0.0, "lock_tilt": true, "damp": 0.4, "nograb": true,
		"status": ["PETE THE POSSUM"]})
	pete_st = {"last_shove": 0, "last_shove_t": -99.0, "mud_t": 0.0, "cd": 1.0, "dead_t": 0.0, "dead_cd": 5.0, "root_t": 0.0, "yank_by": 0}
	petes += 1
	_feed("PETE THE POSSUM waddles in (knock him off to come back)")
	game.fx("poof", pete.global_position, 1.0)


func _drive_pete(dt: float) -> void:
	for k in ["cd", "dead_t", "dead_cd", "root_t"]:
		pete_st[k] = maxf(0.0, float(pete_st[k]) - dt)
	if float(pete_st["mud_t"]) > 0.0:
		pete_st["mud_t"] = float(pete_st["mud_t"]) - dt
		if float(pete_st["mud_t"]) <= 0.0:
			reset_prop(pete, PEN + Vector3(0, PEN_Y + 1.5, 0))
		return
	if pete.global_position.y < PEN_Y - 0.3:
		pete_st["mud_t"] = MUD_T
		var who: int = int(pete_st["last_shove"])
		pete_st["last_shove"] = 0
		if who != 0 and _clock - float(pete_st["last_shove_t"]) <= CREDIT_T:
			_ringout(who, pete)
		_fx_all("_c_sound", ["splat", pete.global_position, 1.0])
		return
	if int(pete_st["yank_by"]) != 0 and float(pete_st["root_t"]) <= 0.0:
		var sp = game.players_by_peer.get(int(pete_st["yank_by"]))
		pete_st["yank_by"] = 0
		if sp != null and is_instance_valid(sp):
			_shove(pete, sp.global_position - pete.global_position, YANK_V, 2.0, sp)
	if float(pete_st["root_t"]) > 0.0:
		return
	var tgt = _nearest_enemy(pete, 30.0)
	if tgt == null:
		return
	var tp: Vector3 = _bpos(tgt)
	var out := Vector3(tp.x - PEN.x, 0, tp.z - PEN.z)
	out = out.normalized() if out.length() > 0.2 else Vector3(1, 0, 0)
	var goal := tp - out * 0.8
	var to: Vector3 = goal - pete.global_position
	to.y = 0.0
	var mypos := Vector3(pete.global_position.x - PEN.x, 0, pete.global_position.z - PEN.z)
	if mypos.length() > _pen_r() - 1.2:
		to += -mypos.normalized() * 2.0
	var hv := Vector3(pete.linear_velocity.x, 0, pete.linear_velocity.z)
	var spd := float(Animals.PETE_STATS["speed"])
	if to.length() > 0.2:
		pete.apply_central_force((to.normalized() * spd - hv) * 6.0 * pete.mass)
		var want := atan2(-(tp - pete.global_position).x, -(tp - pete.global_position).z)
		pete.angular_velocity.y = clampf(wrapf(want - pete.global_rotation.y, -PI, PI) * 6.0, -8.0, 8.0)
	if float(pete_st["cd"]) <= 0.0 and tp.distance_to(pete.global_position) < 1.4:
		pete_st["cd"] = float(Animals.PETE_STATS["cd"])
		_shove(tgt, tp - pete.global_position, PETE_SHOVE, 2.0, pete)
		_fx_all("_c_sound", ["slap", pete.global_position, 0.8])


func on_player_fell(p) -> void:
	var st: Dictionary = _ensure(p.peer_id)
	if int(st["form"]) != 0 and bool(st["in_pen"]):
		respawn(p, PEN + Vector3(side(p.team) * 2.0, PEN_Y + 1.5, 0))
	else:
		respawn(p, round_spawn(p.peer_id, 0) + Vector3.UP)


# ================================================================ HUD and feed (server)

## Animals talk funny (scripts/voice.gd presets): the server polls this 5x a second.
const VOICES := ["helium", "muffled", "helium", "panic", "muffled", "zapped", "radio", "radio"]


func voice_fx(pid: int) -> String:
	var st: Dictionary = ps.get(pid, {})
	if not st.is_empty() and int(st["form"]) != 0 and bool(st["in_pen"]) and phase in ["play", "post"]:
		return VOICES[clampi(int(st["kind"]), 0, VOICES.size() - 1)]
	return ""


## Names for filler bots too (they aren't in Net.players).
func pname_of(pid: int) -> String:
	var p = game.players_by_peer.get(pid) if game != null else null
	if p != null and is_instance_valid(p):
		return str(p.pname)
	return super(pid)


func _feed(text: String) -> void:
	feed.append([text, _clock])
	if feed.size() > 4:
		feed.pop_front()


func _announce_feed(text: String) -> void:
	_feed(text)


## No text lines (owner, 2026-11-29): the team bars, the ammo widget, the banner and the Pen arrow say it all.
func round_lines() -> Array:
	return []


func hud() -> Dictionary:
	var h := super()
	if round_n > 0:
		var bars: Array = []
		for t in 2:
			var n := team_players(t).size()
			var hu := humans_of(t)
			bars.append({"text": "%s  %d/%d" % [TEAM_NAMES[t], hu, n], "v": float(hu) / maxf(n, 1.0), "c": TEAM_COLORS[t]})
		h["bars"] = bars
	if cc_ot and phase == "play":
		h["center"] = "NEXT HIT WINS"
	return h


# ================================================================ results

func extra_results() -> Array:
	var lines: Array = []
	award(lines, zookeeper, "Zookeeper: %s (%d players turned into animals)")
	award(lines, catches, "Safe hands: %s (%d catches)")
	award(lines, rocket_jumps, "Rocket jumper: %s (%d jumps)")
	award(lines, butterfingers, "Butterfingers: %s (%d failed catches)", "shame")
	award(lines, shield_holder, "Human shield: %s (held up a teammate %d times)", "shame")
	award(lines, shield_taken, "Took one for the team: %s (%d times)")
	award(lines, friendly_fire, "Friendly fire: %s (shoved %d teammates into rockets)", "shame")
	award(lines, apex, "Apex predator: %s (%d Pen ring-outs)")
	award(lines, comeback_kid, "Comeback kid: %s (came back and was still human at the buzzer, %d times)")
	award(lines, denied, "Denied: %s (%d comebacks blocked)")
	award(lines, self_falls, "Fell off all on their own: %s (%d times)", "shame")
	award(lines, trampled, "Trampled: %s (bowled over by cows %d times)", "shame")
	award(lines, soaked, "Soaked: %s (%d sprinkler hits)", "shame")
	if level_seed >= 0:
		lines.append(court_name())   # (the card's details, hold Tab: --critter-seed=N lays the same cover again)
	return lines


# ================================================================ sync (server -> clients)

func _tell(pid: int, text: String) -> void:
	if pid == Net.my_id() or (pid == 1 and not Net.dedicated):
		if game.hud != null:
			game.hud.announce(text, false)
	elif Net.players.has(pid) and Net.is_peer(pid):
		rpc_id(pid, "_c_tell", text)


@rpc("authority", "call_remote", "reliable")
func _c_tell(text: String) -> void:
	if game != null and game.hud != null:
		game.hud.announce(text, false)


## Run a client-visual method here (if we draw anything) and on every client.
func _fx_all(method: String, args: Array) -> void:
	if not Net.dedicated:
		callv(method, args)
	var peers := multiplayer.get_peers()
	for pid in Net.players.keys():
		if pid != 1 and peers.has(pid):
			callv("rpc_id", [pid, method] + args)


func Audio_at_all(event: String, pos: Vector3, size := 1.0) -> void:
	_fx_all("_c_sound", [event, pos, size])


@rpc("authority", "call_remote", "unreliable")
func _c_sound(event: String, pos: Vector3, size: float) -> void:
	Audio.at(event, pos, size)


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_state(d: Dictionary) -> void:
	var packed: Dictionary = d.get("p", {})
	_cl = {}
	for pid in packed:
		_cl[pid] = _unpack(int(packed[pid]))
	_cl_golds = d.get("g", [])
	_cl_pen_r = float(d.get("r", 6.0))
	_cl_warn = bool(d.get("w", false))
	_cl_round = int(d.get("n", 0))
	_cl_event = str(d.get("e", ""))
	_cl_jet = float(d.get("j", -1.0))
	_cl_pete = d.get("pt", Vector3.INF)
	_cl_ot = bool(d.get("ot", false))
	var s := int(d.get("s", 2))
	if s != _cl_size:
		_cl_size = s
		if not multiplayer.is_server():
			_apply_size(s)
	if not multiplayer.is_server() and _plat_shape != null:
		_plat_shape.radius = _cl_pen_r
	_ammo_alert()


@rpc("authority", "call_remote", "unreliable")
func _c_rocket(id: int, pos: Vector3, vel: Vector3, team: int, gold: bool) -> void:
	var root := Node3D.new()
	add_child(root)
	root.global_position = pos
	var col: Color = Color(1.0, 0.8, 0.15) if gold else TEAM_COLORS[clampi(team, 0, 1)].lightened(0.25)
	var ball := MeshInstance3D.new()
	var sm := SphereMesh.new()
	sm.radius = 0.24
	sm.height = 0.48
	sm.radial_segments = 12
	sm.rings = 6
	ball.mesh = sm
	ball.scale = Vector3(0.85, 0.85, 1.3)
	ball.material_override = Build.mat(col)
	root.add_child(ball)
	for k in 4:
		var fin := MeshInstance3D.new()
		var bm := BoxMesh.new()
		bm.size = Vector3(0.02, 0.18, 0.18)
		fin.mesh = bm
		fin.position = Vector3(0, 0, 0.3)
		fin.rotation = Vector3(0, 0, k * PI * 0.5)
		fin.material_override = Build.mat(Color(0.95, 0.95, 0.95))
		var holder := Node3D.new()
		holder.rotation = Vector3(0, 0, k * PI * 0.5)
		root.add_child(holder)
		fin.position = Vector3(0, 0.13, 0.28)
		fin.rotation = Vector3.ZERO
		holder.add_child(fin)
	var trail := Fx.emitter({"amount": 24, "life": 0.6, "vel": [0.2, 0.6], "spread": 180.0, "grav": Vector3(0, 0.6, 0),
		"scale": [0.25, 0.45], "scale_curve": Fx.curve(0.6, 1.6),
		"colors": [[0.0, Color(0.95, 0.95, 0.95, 0.7)], [1.0, Color(0.8, 0.8, 0.8, 0.0)]]})
	add_child(trail)
	trail.global_position = pos
	trail.emitting = true
	# the landing ring: fly the same arc ahead of time
	var land := _predict(pos, vel)
	var ring: MeshInstance3D = null
	if land != Vector3.INF:
		ring = _ring_mesh(0.9, Color(1, 0.15, 0.1, 0.85))
		add_child(ring)
		ring.global_position = land + Vector3.UP * 0.06
	_fly[id] = {"node": root, "vel": vel, "t": 0.0, "ring": ring, "trail": trail}
	Audio.at("kart_boost", pos, 0.5)


func _predict(pos: Vector3, vel: Vector3) -> Vector3:
	var space := get_world_3d().direct_space_state
	var p := pos
	var v := vel
	for i in 140:
		var step := 1.0 / 30.0
		v += Vector3.DOWN * R_G * step
		var nxt := p + v * step
		var rq := PhysicsRayQueryParameters3D.create(p, nxt)
		rq.collision_mask = 1
		var hit := space.intersect_ray(rq)
		if not hit.is_empty():
			var c = hit["collider"]
			if c == null or not c.has_meta("is_player"):
				return hit["position"]
		p = nxt
	return Vector3.INF


func _ring_mesh(r: float, c: Color) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	var tm := TorusMesh.new()
	tm.inner_radius = r - 0.12
	tm.outer_radius = r
	tm.rings = 24
	tm.ring_segments = 6
	mi.mesh = tm
	mi.scale = Vector3(1, 0.12, 1)
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.albedo_color = c
	m.no_depth_test = false
	mi.material_override = m
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	return mi


## kind: 0 explosion, 1 caught (no boom), 2 rocket-on-rocket pop, 3 fizzle (no fx)
@rpc("authority", "call_remote", "unreliable")
func _c_boom(id: int, pos: Vector3, kind: int) -> void:
	var f = _fly.get(id)
	if f != null:
		_drop_fly(id)
	if kind == 0:
		Fx.spawn(self, "boom", pos, 0.8)
		Audio.at("boom", pos, 0.7)
		_confetti(pos, Color(1, 0.9, 0.4), 20)
	elif kind == 1:
		Fx.spawn(self, "poof", pos, 0.6)
		Audio.at("grab", pos, 1.0)
	elif kind == 2:
		_confetti(pos, Color(1, 0.4, 0.8), 60)
		Audio.at("poof", pos, 1.2)


func _drop_fly(id: int) -> void:
	var f = _fly.get(id)
	_fly.erase(id)
	if f == null:
		return
	if is_instance_valid(f["node"]):
		f["node"].queue_free()
	if f["ring"] != null and is_instance_valid(f["ring"]):
		f["ring"].queue_free()
	var tr = f["trail"]
	if tr != null and is_instance_valid(tr):
		tr.emitting = false
		get_tree().create_timer(1.0).timeout.connect(tr.queue_free)


func _confetti(pos: Vector3, c: Color, n: int) -> void:
	var e := Fx.emitter({"amount": n, "life": 1.1, "vel": [3.0, 6.5], "spread": 180.0, "grav": Vector3(0, -6, 0), "one_shot": true,
		"burst": 1.0, "scale": [0.12, 0.22], "colors": [[0.0, c], [0.5, c.lightened(0.3)], [1.0, Color(c, 0.0)]]})
	add_child(e)
	e.global_position = pos
	e.emitting = true
	get_tree().create_timer(1.6).timeout.connect(e.queue_free)


## Someone got turned: POOF in the shooter's colour, and the roulette over their head (client).
@rpc("authority", "call_remote", "reliable")
func _c_turn(pid: int, kind: int, team: int, _why: String) -> void:
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p):
		return
	_confetti(p.global_position + Vector3.UP * 0.5, TEAM_COLORS[clampi(team, 0, 1)], 50)
	Fx.spawn(self, "poof", p.global_position, 1.2)
	Audio.at("poof", p.global_position, 1.2)
	var l := Build.label(self, "?", p.global_position + Vector3.UP * 1.6, 72, Color(1, 0.95, 0.4))
	l.no_depth_test = true
	l.outline_size = 16
	var spin := {"label": l, "pid": pid, "kind": kind, "t": 0.0, "last": -1}
	_spins.append(spin)


var _spins: Array = []


func _tick_spins(dt: float) -> void:
	var keep: Array = []
	for s in _spins:
		var l: Label3D = s["label"]
		if not is_instance_valid(l):
			continue
		s["t"] = float(s["t"]) + dt
		var p = game.players_by_peer.get(int(s["pid"]))
		if p != null and is_instance_valid(p):
			l.global_position = Interp.drawn_pos(p) + Vector3.UP * 1.5
		var t: float = s["t"]
		if t < 0.9:
			var step := int(t * 14.0)
			if step != int(s["last"]):
				s["last"] = step
				var pool := Animals.KINDS.size()
				l.text = Animals.label((step * 3 + int(s["pid"])) % pool) + "?"
				Audio.at("click", l.global_position, 0.4)
		elif t < 2.2:
			if l.text.ends_with("?"):
				l.text = Animals.label(int(s["kind"])) + "!"
				l.modulate = Color(1, 1, 1)
				Audio.at("jingle", l.global_position, 0.6)
		else:
			l.queue_free()
			continue
		keep.append(s)
	_spins = keep


# ================================================================ client visuals

func _build_client_fx() -> void:
	_reticle = _ring_mesh(0.55, Color(1, 0.95, 0.3, 0.8))
	add_child(_reticle)
	_reticle.visible = false
	# the Pen arrow: a fat downward cone floating over the enemy animal you should shove off
	_arrow = Node3D.new()
	add_child(_arrow)
	var cone := MeshInstance3D.new()
	var cm := CylinderMesh.new()
	cm.top_radius = 0.42
	cm.bottom_radius = 0.0
	cm.height = 0.8
	cone.mesh = cm
	var am := StandardMaterial3D.new()
	am.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	am.no_depth_test = true
	am.albedo_color = Color(1.0, 0.3, 0.2)
	cone.material_override = am
	cone.position = Vector3(0, 0.4, 0)
	_arrow.add_child(cone)
	_arrow.visible = false
	var layer := CanvasLayer.new()
	layer.layer = 5
	add_child(layer)
	ui = CcUi.new()
	layer.add_child(ui)


## Client: in the Pen as an animal, the arrow floats over the nearest enemy animal there (Pete when there's no
## enemy), and the ring's edge glows. Elsewhere both hide. arrow_target is what the labs read.
func _update_pen_goal() -> void:
	arrow_target = Vector3.INF
	var me = _me()
	var st: Array = _st_of(Net.my_id()) if me != null else []
	var in_pen := me != null and is_instance_valid(me) and not st.is_empty() and int(st[0]) != 0 and bool(st[10]) \
		and not bool(st[13]) and not bool(st[9])
	if in_pen:
		var best := Vector3.INF
		var bd := 1e9
		for pid in game.players_by_peer:
			var q = game.players_by_peer[pid]
			var qs := _st_of(pid)
			if not is_instance_valid(q) or qs.is_empty() or int(qs[0]) == 0 or not bool(qs[10]) or q.team == me.team:
				continue
			var d: float = q.global_position.distance_to(me.global_position)
			if d < bd:
				bd = d
				best = Interp.drawn_pos(q)
		if best == Vector3.INF and _cl_pete != Vector3.INF:
			best = _cl_pete
		arrow_target = best
	if _arrow != null:
		_arrow.visible = arrow_target != Vector3.INF
		if _arrow.visible:
			_arrow.global_position = arrow_target + Vector3.UP * (1.5 + 0.15 * sin(Time.get_ticks_msec() * 0.008))
			_arrow.rotation.y = Time.get_ticks_msec() * 0.003
	if _edge != null:
		_edge.visible = in_pen
		if in_pen:
			(_edge.material_override as StandardMaterial3D).albedo_color.a = 0.55 + 0.4 * sin(Time.get_ticks_msec() * 0.006)


func _process(dt: float) -> void:
	if Net.lab == "cc_seed_client":
		_seed_client_tick()
	if Net.dedicated or game == null:
		return
	for id in _fly.keys():
		var f: Dictionary = _fly[id]
		f["t"] = float(f["t"]) + dt
		if float(f["t"]) > R_LIFE + 0.5 or not is_instance_valid(f["node"]):
			_drop_fly(id)
			continue
		var v: Vector3 = f["vel"]
		v += Vector3.DOWN * R_G * dt
		f["vel"] = v
		var n: Node3D = f["node"]
		n.global_position += v * dt
		if v.length() > 0.1:
			n.look_at(n.global_position - v, Vector3.UP if absf(v.normalized().y) < 0.98 else Vector3.RIGHT)
		var tr = f["trail"]
		if is_instance_valid(tr):
			tr.global_position = n.global_position
		if f["ring"] != null and is_instance_valid(f["ring"]):
			var ring: MeshInstance3D = f["ring"]
			ring.scale = Vector3(1, 0.12, 1) * (1.0 + 0.15 * sin(float(f["t"]) * 18.0))
	_tick_spins(dt)
	_tick_webs_cl(dt)
	_update_event_cl()
	_update_golds()
	_update_people(dt)
	_update_pen_visual()
	_update_pen_goal()
	_update_reticle()
	_aim_camera()


func _update_golds() -> void:
	while _gold_nodes.size() < _cl_golds.size():
		var n := Node3D.new()
		add_child(n)
		var mi := MeshInstance3D.new()
		var sm := SphereMesh.new()
		sm.radius = 0.24
		sm.height = 0.48
		mi.mesh = sm
		mi.scale = Vector3(0.85, 0.85, 1.3)
		var m := Build.mat(Color(1.0, 0.8, 0.15))
		m.emission_enabled = true
		m.emission = Color(1.0, 0.7, 0.1)
		m.emission_energy_multiplier = 0.6
		mi.material_override = m
		n.add_child(mi)
		_gold_nodes.append(n)
	for i in _gold_nodes.size():
		var n: Node3D = _gold_nodes[i]
		n.visible = i < _cl_golds.size()
		if n.visible:
			n.global_position = (_cl_golds[i] as Vector3) + Vector3.UP * (0.15 + 0.1 * sin(Time.get_ticks_msec() * 0.004 + i))
			n.rotation.y = Time.get_ticks_msec() * 0.002 + i


func _st_of(pid: int) -> Array:
	return _cl.get(pid, [])


func _make_launcher(p) -> Node3D:
	var g := Node3D.new()
	p.add_child(g)
	g.position = Vector3(0.3, 0.25, -0.2)
	var tube := MeshInstance3D.new()
	var cm := CylinderMesh.new()
	cm.top_radius = 0.11
	cm.bottom_radius = 0.11
	cm.height = 0.9
	tube.mesh = cm
	tube.rotation_degrees = Vector3(90, 0, 0)
	tube.material_override = Build.mat(Color(0.72, 0.58, 0.38))
	g.add_child(tube)
	var tape := MeshInstance3D.new()
	var tc := CylinderMesh.new()
	tc.top_radius = 0.115
	tc.bottom_radius = 0.115
	tc.height = 0.1
	tape.mesh = tc
	tape.rotation_degrees = Vector3(90, 0, 0)
	tape.position = Vector3(0, 0, 0.15)
	tape.material_override = Build.mat(Color(0.75, 0.75, 0.78))
	g.add_child(tape)
	var mark := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = Vector3(0.02, 0.12, 0.12)
	mark.mesh = bm
	mark.position = Vector3(0.11, 0.0, -0.15)
	mark.material_override = Build.mat(Color(0.1, 0.1, 0.1))
	g.add_child(mark)
	return g


func _make_cone(p) -> Node3D:
	var mi := MeshInstance3D.new()
	var cm := CylinderMesh.new()
	cm.top_radius = 0.5
	cm.bottom_radius = 0.17
	cm.height = 0.4
	cm.cap_top = false
	cm.cap_bottom = false
	mi.mesh = cm
	var m := StandardMaterial3D.new()
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	var t: int = clampi(p.team, 0, 1)
	m.albedo_color = Color(TEAM_COLORS[t].lightened(0.4), 0.55)
	mi.material_override = m
	mi.position = Vector3(0, 0.72, 0)
	p.add_child(mi)
	return mi


func _update_pen_visual() -> void:
	if _plat_mesh == null:
		return
	var r := _cl_pen_r if _cl_size >= 0 else 6.0
	if multiplayer.is_server():
		r = _pen_r()
	_plat_mesh.top_radius = r
	_plat_mesh.bottom_radius = r
	if _warn_ring != null:
		var tm: TorusMesh = _warn_ring.mesh
		if not is_equal_approx(tm.outer_radius, r):
			if r > tm.outer_radius:
				tm.outer_radius = r
				tm.inner_radius = maxf(r - 1.0, 0.2)
			else:
				tm.inner_radius = maxf(r - 1.0, 0.2)
				tm.outer_radius = r
		_warn_ring.visible = _cl_warn and fmod(Time.get_ticks_msec() * 0.001, 0.3) < 0.18
	if _edge != null:
		var em: TorusMesh = _edge.mesh
		if not is_equal_approx(em.outer_radius, r):
			if r > em.outer_radius:
				em.outer_radius = r
				em.inner_radius = maxf(r - 0.3, 0.1)
			else:
				em.inner_radius = maxf(r - 0.3, 0.1)
				em.outer_radius = r
	if absf(r - _rail_r) > 0.01 and _rail != null:
		_rail_r = r
		for c in _rail.get_children():
			c.queue_free()
		var n := int(TAU * r / 1.1)
		for i in n:
			if i % 7 == 3:
				continue   # gaps in the rail
			var a := TAU * i / n
			var post := MeshInstance3D.new()
			var bm := BoxMesh.new()
			bm.size = Vector3(0.08, 0.45, 0.08)
			post.mesh = bm
			post.material_override = Build.mat(WHITE)
			_rail.add_child(post)
			post.position = PEN + Vector3(cos(a) * (r - 0.1), PEN_Y + 0.22, sin(a) * (r - 0.1))
			if i % 7 != 2:
				var rail := MeshInstance3D.new()
				var rb := BoxMesh.new()
				rb.size = Vector3(0.05, 0.06, TAU * r / n)
				rail.mesh = rb
				rail.material_override = Build.mat(WHITE)
				_rail.add_child(rail)
				var a2 := a + PI / n
				rail.position = PEN + Vector3(cos(a2) * (r - 0.1), PEN_Y + 0.4, sin(a2) * (r - 0.1))
				rail.rotation.y = -a2


func _me():
	if game == null or not multiplayer.has_multiplayer_peer():
		return null
	return game.players_by_peer.get(Net.my_id())


func _update_reticle() -> void:
	if _reticle == null:
		return
	var me = _me()
	var st: Array = _st_of(Net.my_id()) if me != null else []
	if me == null or not is_instance_valid(me) or st.is_empty() or int(st[0]) != 0 or game.rig == null or (int(me.net_flags) & 1) or int(st[4]) + int(st[5]) == 0:
		_reticle.visible = false
		return
	var aim: Vector3 = game.rig.aim()
	var flat := Vector3(aim.x, 0, aim.z).normalized()
	var origin: Vector3 = Interp.drawn_pos(me) + Vector3.UP * 0.5 + flat * 0.55
	var cands: Array = []
	for pid in game.players_by_peer:
		var q = game.players_by_peer[pid]
		var qs := _st_of(pid)
		if is_instance_valid(q) and not qs.is_empty() and int(qs[0]) == 0:
			cands.append([q.global_position, q.team])
	var dir := aim_dir(origin, aim, me.team, cands)
	var land := _predict(origin, dir * R_SPEED)
	_reticle.visible = land != Vector3.INF
	if _reticle.visible:
		_reticle.global_position = land + Vector3.UP * 0.07


## Point the camera across the court at the round start (and at the Pen while you're an animal).
func _aim_camera() -> void:
	var me = _me()
	if me == null or not is_instance_valid(me) or game.rig == null:
		return
	var st := _st_of(me.peer_id)
	if st.is_empty():
		return
	var animal := int(st[0]) != 0 and bool(st[10])
	var key := "%d:%d:%s:%d" % [round_n_client(), me.team, animal, _cl_size]
	if key == _yaw_key:
		return
	_yaw_key = key
	if animal:
		game.rig.yaw = atan2(-(PEN.x - me.global_position.x), -(PEN.z - me.global_position.z)) if me.global_position.distance_to(PEN) > 3.0 else (-PI * 0.5 * side(me.team))
	else:
		game.rig.yaw = -PI * 0.5 if me.team == 0 else PI * 0.5


var _cl_round := 0


func round_n_client() -> int:
	return _cl_round


## Client: feed the widgets (cc_ui.gd: the launcher's pips and refill bar, the YOU'RE A <ANIMAL> banner).
func _ammo_alert() -> void:
	if ui == null or game == null or not multiplayer.has_multiplayer_peer():
		return
	var st := _st_of(Net.my_id())
	var nm := Animals.label(int(st[1])).to_upper() if not st.is_empty() and int(st[0]) != 0 and int(st[1]) >= 0 else ""
	ui.feed(st, MAG, nm)


# ================================================================ bots

var _bot := {}   # pid -> {"dodge_t", "react", "catch", "strafe", "target"}
const BOT_ERR := 1.3        # court bots' aim error (m) at point blank...
const BOT_ERR_M := 0.18     # ...plus this per metre
const BOT_GAP := [1.5, 3.5] # seconds between a bot's shots (on top of the reload)
const BOT_LINE := 6.0       # court bots strafe about this far back from the net
const BOT_MIN_D := 7.0      # ...and don't fire at anyone closer than this (they'd never dodge it)


func bot_input(pid: int, t: float) -> Dictionary:
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p):
		return {}
	var st: Dictionary = _ensure(pid)
	var bs: Dictionary = _bot.get(pid, {})
	if bs.is_empty():
		bs = {"dodge_t": -1.0, "catch_t": -1.0, "strafe": randf_range(-1.0, 1.0), "next_fire": t + randf_range(1.5, 3.5), "seen": {}}
		_bot[pid] = bs
	if int(st["form"]) != 0:
		return _pen_bot(p, st, bs, t)
	return _court_bot(p, st, bs, t)


func _court_bot(p, st: Dictionary, bs: Dictionary, t: float) -> Dictionary:
	var pos: Vector3 = p.global_position
	var s := size_of(size_i)
	var hx: float = s["hx"]
	var hz: float = s["hz"]
	var cz := court_cz(size_i)
	var my_side := side(p.team)
	var b := 0
	var goal := Vector3.ZERO
	var ammo: int = int(st["tube"]) + int(st["spare"])
	# 1) ammo: golden rockets in the opening rush (the launcher refills by itself)
	var best_g = null
	var gd := 1e9
	for g in golds:
		if int(g[1]) == p.team:
			var d: float = (g[0] as Vector3).distance_to(pos)
			if d < gd:
				gd = d
				best_g = g[0]
	var rushing := false
	if best_g != null and ammo < 4 and gd < 14.0:
		rushing = true
		goal = best_g
	elif ammo == 0:
		# empty: back off from the net while it refills
		goal = Vector3(my_side * (hx - 2.0), 0, cz + float(bs["strafe"]) * (hz - 1.5))
	else:
		# strafe along a line 3-5 m back from the net
		if randf() < 0.01:
			bs["strafe"] = randf_range(-1.0, 1.0)
		goal = Vector3(my_side * minf(maxf(BOT_LINE, hx * 0.6) + 1.5 * sin(t * 0.3 + p.peer_id), hx - 1.5), 0, cz + float(bs["strafe"]) * (hz - 1.5))
	var to := goal - pos
	to.y = 0.0
	var m := Vector2(to.x, to.z)
	m = m.normalized() if m.length() > 0.6 else Vector2.ZERO
	# 2) pick a target and aim (lead the shot)
	var target = null
	var td := 1e9
	for q in players():
		if q.team == p.team:
			continue
		var qs: Dictionary = _ensure(q.peer_id)
		if int(qs["form"]) != 0 or float(qs["beat"]) > 0.0:
			continue
		var d: float = q.global_position.distance_to(pos)
		var still: float = 0.7 if q.linear_velocity.length() < 1.0 else 1.0
		if d * still < td:
			td = d * still
			target = q
	var aim := Vector3(-my_side, 0, 0)
	if target != null:
		var flight: float = target.global_position.distance_to(pos) / R_SPEED
		var lead: Vector3 = target.global_position + Vector3(target.linear_velocity.x, 0, target.linear_velocity.z) * flight * 0.8
		var err := (BOT_ERR + BOT_ERR_M * td) * (1.8 if team_players(1 - p.team).size() <= 2 else 1.0)
		lead += Vector3(randf_range(-err, err), 0, randf_range(-err, err))
		var muzzle: Vector3 = pos + Vector3.UP * 0.5
		var dir = lob_dir(lead - muzzle)
		if dir != null:
			var dd: Vector3 = dir
			var pitch := asin(clampf(dd.y, -1.0, 1.0)) - deg_to_rad(ELEV_BIAS)
			var fl := Vector3(dd.x, 0, dd.z).normalized()
			aim = fl * cos(pitch) + Vector3.UP * sin(pitch)
			if int(st["tube"]) > 0 and float(st["reload"]) <= 0.0 and t >= float(bs["next_fire"]) and td < 26.0 and td > BOT_MIN_D and not rushing:
				b |= 4
				# filler bots ease off when their team is ahead (keeps rounds from snowballing)
				var ahead := maxi(humans_of(p.team) - humans_of(1 - p.team), 0)
				var last_one := 3.0 if humans_of(1 - p.team) <= 1 else 1.0   # let the last human have their moment
				var small := 2.5 if team_players(1 - p.team).size() <= 2 else (1.6 if team_players(1 - p.team).size() <= 3 else 1.0)   # small games: every hit counts double
				bs["next_fire"] = t + randf_range(BOT_GAP[0], BOT_GAP[1]) * (1.0 + 0.5 * ahead) * last_one * small
	# 3) dodge / catch incoming rockets
	for r in rockets:
		if int(r["team"]) == p.team:
			continue
		var rp: Vector3 = r["pos"]
		var rv: Vector3 = r["vel"]
		var rel := pos - rp
		var tca := rel.dot(rv) / maxf(rv.length_squared(), 0.01)
		if tca < 0.0 or tca > 0.7:
			continue
		var miss := (rp + rv * tca - pos).length()
		if miss > 1.4:
			continue
		var seen: Dictionary = bs["seen"]
		if not seen.has(r["id"]):
			seen[r["id"]] = {"react": t + randf_range(0.15, 0.45), "catch": randf() < 0.15, "err": randf_range(-0.35, 0.25)}
		var plan: Dictionary = seen[r["id"]]
		if bool(plan["catch"]):
			aim = Vector3(-rv.x, 0, -rv.z).normalized()
			m = Vector2.ZERO
			if tca < 0.22 + float(plan["err"]):
				b |= 2
		elif t >= float(plan["react"]):
			var away := Vector3(rv.z, 0, -rv.x).normalized()
			if away.dot(pos - (rp + rv * tca)) < 0.0:
				away = -away
			m = Vector2(away.x, away.z)
			if float(st["dive_cd"]) <= 0.0 and miss < 1.0:
				b |= 8
	if (b & 2) == 0 and (b & 4) and p.grab_target != null:
		b &= ~4
	return {"m": m, "a": aim, "b": b}


## One int per player in the 10 Hz state (it has to fit one packet with 12 players):
## form 1 bit, kind+1 4, cone 1, ticket 1, tube 1, spare 2, reloading 1, prot 1, gold 3, beat 1, in_pen 1,
## act 6, mud 1, launch 1, refill 4 (0-15: the bar toward the next rocket).
static func _pack(a: Array) -> int:
	var v := int(a[0]) & 1
	v |= (clampi(int(a[1]) + 1, 0, 15)) << 1
	v |= (1 if a[2] else 0) << 5
	v |= (1 if a[3] else 0) << 6
	v |= (clampi(int(a[4]), 0, 1)) << 7
	v |= (clampi(int(a[5]), 0, 3)) << 8
	v |= (1 if a[6] else 0) << 10
	v |= (1 if a[7] else 0) << 11
	v |= (clampi(int(a[8]), 0, 7)) << 12
	v |= (1 if a[9] else 0) << 15
	v |= (1 if a[10] else 0) << 16
	v |= (int(a[11]) & 63) << 17
	v |= (1 if a[12] else 0) << 23
	v |= (1 if a[13] else 0) << 24
	v |= (clampi(int(a[14]), 0, 15)) << 25
	return v


static func _unpack(v: int) -> Array:
	return [v & 1, ((v >> 1) & 15) - 1, (v >> 5) & 1 == 1, (v >> 6) & 1 == 1, (v >> 7) & 1, (v >> 8) & 3,
		(v >> 10) & 1 == 1, (v >> 11) & 1 == 1, (v >> 12) & 7, (v >> 15) & 1 == 1, (v >> 16) & 1 == 1,
		(v >> 17) & 63, (v >> 23) & 1 == 1, (v >> 24) & 1 == 1, (v >> 25) & 15]


func _sync() -> void:
	var st := {}
	for p in players():
		var s: Dictionary = _ensure(p.peer_id)
		var act := 0
		if bool(s["shell"]):
			act |= 1
		if float(s["wind"]) > 0.0:
			act |= 2
		if float(s["charge_t"]) > 0.0 or float(s["dash_t"]) > 0.0:
			act |= 4
		if float(s["dizzy_t"]) > 0.0:
			act |= 8
		if float(s["root_t"]) > 0.0:
			act |= 16
		if _clock < float(s["denied_t"]):
			act |= 32
		st[p.peer_id] = _pack([int(s["form"]), int(s["kind"]), bool(s["cone"]), bool(s["ticket"]), int(s["tube"]),
			int(s["spare"]), float(s["reload"]) > 0.0, float(s["prot"]) > 0.0, int(s["gold"]), float(s["beat"]) > 0.0,
			bool(s["in_pen"]), act, float(s["mud_t"]) > 0.0, float(s["launch_t"]) > 0.0, _refill_q(s)])
	var gl: Array = []
	for g in golds:
		gl.append(g[0])
	var d := {"p": st, "s": size_i, "g": gl, "r": _pen_r(), "w": _pen_warn(), "n": round_n, "e": event, "j": _jet_angle() if event == "sprinklers" else -1.0}
	if pete != null and is_instance_valid(pete):
		d["pt"] = pete.global_position
	if cc_ot:
		d["ot"] = true
	_fx_all("_c_state", [d])


## Animals in the Pen: the body is hidden and the animal look is built under the puppet.
func _hides_body(st: Array) -> bool:
	return int(st[0]) != 0 and not bool(st[9]) and bool(st[10])


## Launchers on humans, cones, protection flash; animal looks instead of bodies.
func _update_people(dt: float) -> void:
	var now := Time.get_ticks_msec() * 0.001
	for pid in game.players_by_peer:
		var p = game.players_by_peer[pid]
		if not is_instance_valid(p):
			continue
		var st := _st_of(pid)
		if st.is_empty():
			continue
		var animal := _hides_body(st)
		var vis = p.get("_visual")
		var gun = _launchers.get(pid)
		if gun == null or not is_instance_valid(gun):
			gun = _make_launcher(p)
			_launchers[pid] = gun
		gun.visible = int(st[0]) == 0 and not (int(p.net_flags) & 1)
		var cone = p.get_meta("cc_cone") if p.has_meta("cc_cone") else null
		if bool(st[2]) and int(st[0]) == 0:
			if cone == null or not is_instance_valid(cone):
				cone = _make_cone(p)
				p.set_meta("cc_cone", cone)
			cone.visible = true
		elif cone != null and is_instance_valid(cone):
			cone.visible = false
		if vis is Node3D:
			vis.visible = not animal and not (bool(st[7]) and fmod(now, 0.2) < 0.1)
		# the animal look
		var want := "%d:%d" % [int(st[1]), p.team] if animal else ""
		var cur: Dictionary = _looks.get(pid, {})
		if str(cur.get("key", "")) != want:
			if cur.has("look") and is_instance_valid(cur["look"]["root"]):
				cur["look"]["root"].queue_free()
			if cur.has("ticket") and is_instance_valid(cur["ticket"]):
				cur["ticket"].queue_free()
			if cur.has("fx") and is_instance_valid(cur["fx"]):
				cur["fx"].queue_free()
			_looks.erase(pid)
			cur = {}
			if want != "":
				var look: Dictionary = Animals.build(p, int(st[1]), p.hat)
				cur = {"key": want, "look": look, "ticket": _make_ticket(p, int(st[1])), "fx": _make_status(p)}
				Interp.off(look["root"])   # animated every frame (Animals.animate): rides the drawn body
				Interp.off(cur["ticket"])
				_looks[pid] = cur
		if cur.is_empty():
			continue
		var lk: Dictionary = cur["look"]
		var spd := Vector2(p.global_position.x - float(cur.get("lx", p.global_position.x)), p.global_position.z - float(cur.get("lz", p.global_position.z))).length() / maxf(dt, 0.001)
		cur["lx"] = p.global_position.x
		cur["lz"] = p.global_position.z
		Animals.animate(lk, now + pid, spd)
		var act := int(st[11])
		var root: Node3D = lk["root"]
		root.scale = Vector3(1.15, 0.8, 1.15) if act & 1 else (Vector3(1, 0.92 + 0.05 * sin(now * 30.0), 1.1) if act & 2 else Vector3.ONE)
		for sh in lk.get("shell", []):
			var smi: MeshInstance3D = sh[0]
			if is_instance_valid(smi):
				smi.scale = Vector3.ONE * (1.35 if act & 1 else 1.0)
		var tk = cur["ticket"]
		if is_instance_valid(tk):
			tk.visible = bool(st[3])
			tk.position.y = float(Animals.stats(int(st[1]))["top"]) + 0.35 + 0.05 * sin(now * 4.0)
		var fx: Label3D = cur["fx"]
		if is_instance_valid(fx):
			var t := ""
			if act & 8:
				t = "@ DIZZY @"
			elif act & 16:
				t = "WEBBED"
			elif act & 1:
				t = "SHELL"
			elif act & 32:
				t = "DENIED"
			elif bool(st[12]):
				t = "IN THE MUD"
			fx.text = t
			fx.visible = t != ""


func _make_ticket(p, kind: int) -> Node3D:
	var n := Node3D.new()
	p.add_child(n)
	n.position = Vector3(0, float(Animals.stats(kind)["top"]) + 0.35, 0.1)
	var mi := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = Vector3(0.36, 0.2, 0.03)
	mi.mesh = bm
	var m := StandardMaterial3D.new()
	m.albedo_color = Color(1.0, 0.85, 0.2)
	m.emission_enabled = true
	m.emission = Color(1.0, 0.75, 0.1)
	m.emission_energy_multiplier = 1.2
	mi.material_override = m
	n.add_child(mi)
	var l := Build.label(n, "1 UP", Vector3(0, 0, 0), 30, Color(0.3, 0.15, 0.0))
	l.outline_size = 0
	l.pixel_size = 0.004
	return n


func _make_status(p) -> Label3D:
	var l := Build.label(p, "", Vector3(0, 1.05, 0), 34, Color(0.75, 1.0, 0.5))
	l.outline_size = 10
	l.pixel_size = 0.005
	l.visible = false
	return l


## The pet carrier drops onto a new animal (client).
@rpc("authority", "call_remote", "reliable")
func _c_carrier(_pid: int, at: Vector3) -> void:
	var box := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = Vector3(1.0, 0.8, 1.2)
	box.mesh = bm
	box.material_override = Build.mat(Color(0.75, 0.6, 0.4))
	add_child(box)
	box.global_position = at + Vector3.UP * 3.0
	var grille := MeshInstance3D.new()
	var gm := BoxMesh.new()
	gm.size = Vector3(0.7, 0.5, 0.02)
	grille.mesh = gm
	grille.position = Vector3(0, 0, -0.61)
	grille.material_override = Build.mat(Color(0.2, 0.2, 0.22))
	box.add_child(grille)
	var tw := box.create_tween()
	tw.tween_property(box, "global_position", at + Vector3.UP * 0.2, 0.35).set_ease(Tween.EASE_IN).set_trans(Tween.TRANS_QUAD)
	tw.tween_callback(func(): Audio.at("impact_heavy", at, 0.8))
	tw.tween_interval(0.35)
	tw.tween_property(box, "global_position", at + Vector3.UP * 6.0, 0.4).set_ease(Tween.EASE_IN)
	tw.tween_callback(box.queue_free)
	Fx.spawn(self, "poof", at, 1.0)


@rpc("authority", "call_remote", "unreliable")
func _c_cloud(at: Vector3, life: float) -> void:
	var root := Node3D.new()
	add_child(root)
	root.global_position = at
	for k in 5:
		var mi := MeshInstance3D.new()
		var sm := SphereMesh.new()
		sm.radius = 0.55 + 0.1 * k
		sm.height = sm.radius * 2.0
		mi.mesh = sm
		var m := StandardMaterial3D.new()
		m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		m.albedo_color = Color(0.55, 0.85, 0.25, 0.3)
		mi.material_override = m
		mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		mi.position = Vector3(cos(k * 1.3) * 0.5, 0.2 + 0.15 * k, sin(k * 1.3) * 0.5)
		root.add_child(mi)
	Audio.at("steam", at, 0.8)
	get_tree().create_timer(life).timeout.connect(root.queue_free)


var _webs_cl := {}


@rpc("authority", "call_remote", "unreliable")
func _c_web(id: int, at: Vector3, vel: Vector3) -> void:
	var mi := MeshInstance3D.new()
	var sm := SphereMesh.new()
	sm.radius = 0.16
	sm.height = 0.32
	mi.mesh = sm
	mi.material_override = Build.mat(Color(0.95, 0.95, 0.98))
	add_child(mi)
	mi.global_position = at
	_webs_cl[id] = [mi, vel, 0.0]
	Audio.at("splat", at, 0.4)


@rpc("authority", "call_remote", "unreliable")
func _c_web_end(id: int, at: Vector3, hit: bool) -> void:
	var w = _webs_cl.get(id)
	_webs_cl.erase(id)
	if w != null and is_instance_valid(w[0]):
		w[0].queue_free()
	if hit:
		var mi := MeshInstance3D.new()
		var sm := SphereMesh.new()
		sm.radius = 0.6
		sm.height = 0.8
		mi.mesh = sm
		var m := StandardMaterial3D.new()
		m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		m.albedo_color = Color(1, 1, 1, 0.45)
		mi.material_override = m
		add_child(mi)
		mi.global_position = at
		Audio.at("splat", at, 0.8)
		get_tree().create_timer(1.0).timeout.connect(mi.queue_free)


@rpc("authority", "call_remote", "unreliable")
func _c_wave(at: Vector3) -> void:
	var ring := _ring_mesh(0.6, Color(1, 0.9, 0.7, 0.9))
	add_child(ring)
	ring.global_position = at + Vector3.UP * 0.1
	var tw := ring.create_tween()
	tw.tween_property(ring, "scale", Vector3(5.0, 0.3, 5.0), 0.35)
	tw.tween_callback(ring.queue_free)
	Fx.spawn(self, "poof", at, 1.6)
	Audio.at("impact_heavy", at, 1.2)


@rpc("authority", "call_remote", "reliable")
func _c_launch(_pid: int, at: Vector3) -> void:
	Fx.spawn(self, "boom", at, 1.0)
	Audio.at("boom", at, 1.0)
	_confetti(at, Color(1, 0.85, 0.3), 70)


func _tick_webs_cl(dt: float) -> void:
	for id in _webs_cl.keys():
		var w: Array = _webs_cl[id]
		if not is_instance_valid(w[0]):
			_webs_cl.erase(id)
			continue
		w[2] = float(w[2]) + dt
		(w[0] as Node3D).global_position += (w[1] as Vector3) * dt
		if float(w[2]) > 1.5:
			w[0].queue_free()
			_webs_cl.erase(id)


# ================================================================ prompts (client)

## Key chips only (owner, 2026-11-29): the ammo, the animal and the goal are widgets (cc_ui.gd, the Pen arrow).
func prompt_for(p) -> String:
	var st := _st_of(p.peer_id)
	if st.is_empty():
		return ""
	if int(st[0]) != 0:
		if bool(st[9]) or bool(st[13]) or bool(st[12]) or not bool(st[10]):
			return "="
		return "=" + str(Animals.stats(int(st[1])).get("keys", ""))
	if bool(st[9]):
		return "="
	if int(p.net_flags) & 1:
		return "{slap} throw"
	var parts: Array = ["{slap} fire", "{use} dive"]
	if _round_incoming():
		parts.append("{grab} CATCH")
	return "=" + "    ".join(PackedStringArray(parts))


## Client: is an enemy rocket on its way toward me (for the one-time CATCH hint)?
func _round_incoming() -> bool:
	var me = _me()
	if me == null or not is_instance_valid(me):
		return false
	for id in _fly:
		var f: Dictionary = _fly[id]
		var n: Node3D = f["node"]
		if not is_instance_valid(n):
			continue
		var v: Vector3 = f["vel"]
		var rel: Vector3 = me.global_position - n.global_position
		if rel.length() < 12.0 and rel.dot(v) > 0.0:
			return true
	return false


# ================================================================ Pen bots (also the balance lab)

func _pen_bot(p, st: Dictionary, bs: Dictionary, t: float) -> Dictionary:
	if not bool(st["in_pen"]) or float(st["mud_t"]) > 0.0 or float(st["launch_t"]) > 0.0:
		return {}
	var pos: Vector3 = p.global_position
	var r := _pen_r()
	var from_c := Vector3(pos.x - PEN.x, 0, pos.z - PEN.z)
	var kind: int = st["kind"]
	var b := 0
	var lb: int = int(bs.get("last_b", 0))
	var tgt = _nearest_enemy(p, 30.0)
	var mv := Vector3.ZERO
	var off := from_c.length() > r - 0.15
	if tgt == null:
		mv = -from_c * 0.3
	else:
		var tp: Vector3 = _bpos(tgt)
		var out := Vector3(tp.x - PEN.x, 0, tp.z - PEN.z)
		out = out.normalized() if out.length() > 0.2 else Vector3(1, 0, 0)
		var goal := tp - out * 1.0
		var to_t := Vector3(tp.x - pos.x, 0, tp.z - pos.z)
		var dist := to_t.length()
		var to_goal := Vector3(goal.x - pos.x, 0, goal.z - pos.z)
		mv = to_goal.normalized() if to_goal.length() > 0.4 else to_t.normalized()
		# the far side of the target from the centre: then push straight out (up close: just go at them)
		if to_goal.length() < 0.7 or dist < 2.5:
			mv = to_t.normalized()
		var aligned: bool = dist > 0.1 and p.facing.dot(to_t.normalized()) > 0.7
		match kind:
			0:   # bee: dash when lined up
				if dist < 4.5 and aligned and float(st["atk_cd"]) <= 0.0:
					b |= 4
			1:   # skunk: cloud when they're close, then back off
				if dist < 1.8 and float(st["atk_cd"]) <= 0.0:
					b |= 4
				elif float(st["atk_cd"]) > 1.6 and dist < 2.0:
					mv = -to_t.normalized() * 0.4 + (-from_c.normalized()) * 0.6
			2:   # chicken: peck up close
				if dist < 1.5 and float(st["atk_cd"]) <= 0.0:
					b |= 4
			3:   # goat: wind up at range, charge
				var winding: bool = float(st["wind"]) > 0.0
				if not winding and dist < 1.6 and float(st["atk_cd"]) <= 0.0:
					mv = -to_t.normalized() * 0.8 + (-from_c.normalized()) * 0.4   # room for a run-up
				if float(st["atk_cd"]) <= 0.0 and float(st["charge_t"]) <= 0.0 and ((dist < 5.0 and dist > 1.6) or winding):
					if not winding or float(st["wind"]) < float(bs.get("wind_goal", 0.7)):
						b |= 4
						mv = to_t.normalized()
					if not winding:
						bs["wind_goal"] = randf_range(0.45, 1.0)
			4:   # snail: shell up against chargers and dashers; otherwise lean on them
				var threat := false
				if tgt.has_meta("is_player"):
					var ts: Dictionary = _ensure(tgt.peer_id)
					threat = (float(ts["wind"]) > 0.3 or float(ts["charge_t"]) > 0.0 or float(ts["dash_t"]) > 0.0 or int(ts["peck_n"]) > 0) and dist < 4.5
				if (threat or (bool(st["shell"]) and float(st["shell_t"]) < 0.6)) and float(st["atk_cd"]) <= 0.0:
					b |= 4
				elif dist < 1.3 and float(st["atk_cd"]) <= 0.0 and randf() < 0.02:
					b |= 4
			5:   # spider: keep range, web them when lined up
				if dist < 3.0:
					mv = -to_t.normalized() * 0.7 + (-from_c.normalized()) * 0.5
				elif dist > 7.0:
					mv = to_t.normalized()
				else:
					mv = Vector3(-to_t.z, 0, to_t.x).normalized() * 0.3 + to_t.normalized() * 0.2
				if dist < WEB_RANGE - 1.0 and float(st["atk_cd"]) <= 0.0:
					mv = to_t.normalized() * 0.2
					if aligned:
						b |= 4
			6:   # pig: hop and belly flop next to them, shove up close
				var near_n := 0
				for e in _enemies(p):
					if _bpos(e).distance_to(pos) < WAVE_R:
						near_n += 1
				var air := not _grounded(p)
				if air and float(st["atk_cd"]) <= 0.0 and (near_n >= 1) and p.linear_velocity.y < 1.5:
					b |= 4
				elif not air and dist < 2.2 and float(st["atk_cd"]) <= 0.0 and randf() < 0.3:
					b |= 1
			7:   # beetle: kick the ball when it's lined up with them, horn butt up close
				var ball = st.get("ball")
				if float(st["atk_cd"]) <= 0.0:
					if ball != null and is_instance_valid(ball):
						var bp: Vector3 = ball.global_position
						var to_b := Vector3(bp.x - pos.x, 0, bp.z - pos.z)
						var bt := Vector3(tp.x - bp.x, 0, tp.z - bp.z)
						if to_b.length() < 2.0 and bt.length() < 9.0 and to_b.length() > 0.1 and to_b.normalized().dot(bt.normalized()) > 0.5:
							mv = to_b.normalized()
							b |= 4
						elif dist < 1.7 and to_b.length() > 2.2 and aligned:
							b |= 4
					elif dist < 1.7 and aligned:
						b |= 4
	# keep away from the edge (unless pushing out over it on purpose)
	if from_c.length() > r - 1.0:
		mv += -from_c.normalized() * clampf((from_c.length() - (r - 1.0)) * 1.5, 0.0, 2.0)
	# saving yourself: hover, cling, flutter
	if off and p.global_position.y < PEN_Y + 0.9:
		mv = -from_c.normalized()
		if kind in [0, 5]:
			b |= 1
		elif kind == 2 and (lb & 1) == 0:
			b |= 1
	# taps must let go between presses (except the goat's and snail's holds)
	if kind not in [3, 4] and (b & 4) and (lb & 4):
		b &= ~4
	if kind == 2 and (b & 1) and (lb & 1):
		b &= ~1
	bs["last_b"] = b
	var m := Vector2(mv.x, mv.z).limit_length(1.0)
	return {"m": m, "b": b, "a": Vector3(m.x, -0.3, m.y).normalized() if m.length() > 0.1 else p.aim}


# ================================================================ labs

var _lab := {}


## critter_rocket: the rules of a hit, one scripted scene after another.
func _lab_rocket_tick(dt: float) -> void:
	if _lab.is_empty():
		_lab = {"step": 0, "t": 0.0, "bodies": []}
		for k in 3:
			var pid := 960 + k
			teams[pid] = 0 if k < 2 else 1   # 960, 961 RED (host's team...), 962 BLUE
			var d := spawn_data(pid)
			d.merge({"peer": pid, "name": ["Mate", "Mate2", "Enemy"][k], "color": Color.from_hsv(k * 0.3, 0.6, 0.9)})
			var q = game.spawn("player", Vector3(0, -50, 0), d)
			_lab["bodies"].append(q)
			_ensure(pid)
	var host = game.players_by_peer.get(1)
	if host == null:
		return
	var mate = _lab["bodies"][0]
	var enemy = _lab["bodies"][2]
	_lab["t"] = float(_lab["t"]) + dt
	var t: float = _lab["t"]
	var step: int = _lab["step"]
	var hs: Dictionary = _ensure(1)
	game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
	if host.team != 0:
		# the lab assumes the host is RED
		host.team = 0
		teams[1] = 0
	match step:
		0:   # direct hit: the enemy rocket hits the host square on
			if t < dt * 1.5:
				_lab_reset([host, mate, _lab["bodies"][1], enemy])   # (Mate2 too: its round spawn can stand in the line of fire)
				respawn(host, Vector3(-6, 1.0, 0))
				respawn(enemy, Vector3(6, 1.0, 0))
			if t > 0.5 and not _lab.has("f0"):
				_lab["f0"] = true
				launch(enemy.peer_id, Vector3(5, 1.0, 0), Vector3(-R_SPEED, 0, 0), 1)
			if t > 1.6:
				lab_m["direct_transforms"] = int(hs["form"]) == 1
				_lab_next()
		1:   # outer splash: a rocket hits the ground 2 m from the host: shoved 3-6 m, still human
			if t < dt * 1.5:
				_lab_reset([host, mate, enemy])
				respawn(host, Vector3(-6, 1.0, 0))
				respawn(enemy, Vector3(6, 1.0, 0))
			if t > 0.6 and not _lab.has("f1"):
				_lab["f1"] = true
				_lab["x0"] = host.global_position
				var r := {"id": _rid, "pos": Vector3(-8, 0.2, 0), "vel": Vector3(-1, -1, 0), "team": 1, "by": enemy.peer_id, "t": 0.0, "gold": false, "rid": RID()}
				_rid += 1
				explode(r, Vector3(-8.0, 0.1, 0), null)
			if t > 2.6:
				var moved: float = Vector2(host.global_position.x - (_lab["x0"] as Vector3).x, host.global_position.z - (_lab["x0"] as Vector3).z).length()
				lab_m["splash_m"] = moved
				lab_m["splash_human"] = int(hs["form"]) == 0
				_lab_next()
		2:   # rocket jump: jump, fire at your own feet: 3.5 m or more, no transform
			if t < dt * 1.5:
				_lab_reset([host, mate, enemy])
				respawn(host, Vector3(-6, 1.0, 0))
				_lab["y0"] = 0.0
				_lab["ymax"] = 0.0
			if t > 0.5 and t < 0.6:
				game.inputs[1] = {"m": Vector2.ZERO, "b": 1}
			if t > 0.5 and _lab["y0"] == 0.0:
				_lab["y0"] = host.global_position.y
			if t > 0.75 and not _lab.has("f2"):
				_lab["f2"] = true
				host.aim = Vector3(0.05, -1, 0).normalized()
				var dir := aim_dir(_muzzle(host), host.aim, 0, [])
				launch(1, host.global_position + Vector3.DOWN * 0.2, dir * R_SPEED, 0)
			_lab["ymax"] = maxf(float(_lab["ymax"]), host.global_position.y)
			if t > 2.8:
				lab_m["rocket_jump_m"] = float(_lab["ymax"]) - float(_lab["y0"])
				lab_m["rocket_jump_human"] = int(hs["form"]) == 0
				_lab_next()
		3:   # a teammate's rocket never transforms you
			if t < dt * 1.5:
				_lab_reset([host, mate, enemy])
				respawn(host, Vector3(-3, 1.0, 0))
				respawn(mate, Vector3(-9, 1.0, 0))
			if t > 0.5 and not _lab.has("f3"):
				_lab["f3"] = true
				launch(mate.peer_id, Vector3(-8.2, 1.0, 0), Vector3(R_SPEED, 0, 0), 0)
			if t > 1.6:
				lab_m["teammate_safe"] = int(hs["form"]) == 0
				_lab_next()
		4, 5:   # a timed catch (0.15 s before) turns the shooter; a catch 0.5 s early explodes on you
			var early := step == 5
			if t < dt * 1.5:
				_lab_reset([host, mate, enemy])
				respawn(host, Vector3(-4, 1.0, 0))
				respawn(enemy, Vector3(6, 1.0, 0))
				host.facing = Vector3(1, 0, 0)
				_lab["spare0"] = int(hs["spare"])
			if t > 0.4 and not _lab.has("f%d" % step):
				_lab["f%d" % step] = true
				_lab["fire_t"] = t
				launch(enemy.peer_id, Vector3(5.2, 1.0, 0), Vector3(-R_SPEED, 0, 0), 1)
			var eta := 9.0
			if not rockets.is_empty():
				eta = ((rockets[0]["pos"] as Vector3).x - (host.global_position.x + R_RAD + 0.2)) / R_SPEED
			var press_at := 0.5 if early else 0.15
			if _lab.has("fire_t") and eta < press_at:
				_lab["holding"] = true
			var holding: bool = _lab.get("holding", false)
			game.inputs[1] = {"m": Vector2.ZERO, "b": 2 if holding else 0, "a": Vector3(1, 0, 0)}
			if t > 1.8:
				if early:
					lab_m["early_catch_explodes"] = int(hs["form"]) == 1 and int(_ensure(enemy.peer_id)["form"]) == 0
				else:
					lab_m["catch_turns_shooter"] = int(_ensure(enemy.peer_id)["form"]) == 1 and int(hs["form"]) == 0
					lab_m["catch_adds_rocket"] = int(hs["spare"]) + int(hs["tube"]) > int(_lab["spare0"]) + 1 - 1
				_lab_erase_fire()
				_lab.erase("holding")
				_lab_next()
		6:   # human shield: the host holds a teammate up; the teammate takes the hit
			if t < dt * 1.5:
				_lab_reset([host, mate, enemy])
				respawn(host, Vector3(-5, 1.0, 0))
				respawn(mate, Vector3(-3.9, 1.0, 0))
				host.facing = Vector3(1, 0, 0)
			game.inputs[1] = {"m": Vector2.ZERO, "b": 2 if t > 0.2 else 0, "a": Vector3(1, 0, 0)}
			if t > 1.0 and not _lab.has("f6"):
				_lab["f6"] = true
				lab_m["shield_held"] = host.grab_target == mate
				launch(enemy.peer_id, Vector3(5, 1.0, 0), Vector3(-R_SPEED, 0, 0), 1)
			if t > 2.2:
				lab_m["shield_mate_turned"] = int(_ensure(mate.peer_id)["form"]) == 1
				lab_m["shield_holder_safe"] = int(hs["form"]) == 0
				_lab_next()
		7:   # the net wall: a big splash next to the net never pushes you across
			if t < dt * 1.5:
				_lab_reset([host, mate, enemy])
				respawn(host, Vector3(-1.4, 1.0, 0))
				_lab["maxx"] = -99.0
			if t > 0.4 and not _lab.has("f7"):
				_lab["f7"] = true
				var r := {"id": _rid, "pos": Vector3(-3, 0.2, 0), "vel": Vector3(1, -1, 0), "team": 1, "by": enemy.peer_id, "t": 0.0, "gold": false, "rid": RID()}
				_rid += 1
				explode(r, Vector3(-2.9, 0.3, 0), null)
			_lab["maxx"] = maxf(float(_lab["maxx"]), host.global_position.x)
			if t > 2.4:
				lab_m["net_max_x"] = float(_lab["maxx"])
				lab_m["net_holds"] = float(_lab["maxx"]) < 0.0
				_lab_next()
		_:
			_lab_finish_rocket()


func _lab_erase_fire() -> void:
	_lab.erase("fire_t")


func _lab_next() -> void:
	_lab["step"] = int(_lab["step"]) + 1
	_lab["t"] = 0.0


func _lab_reset(bodies: Array) -> void:
	for r in rockets:
		_fx_all("_c_boom", [r["id"], Vector3.ZERO, 3])
	rockets.clear()
	for q in bodies:
		if q == null or not is_instance_valid(q):
			continue
		if q.grab_target != null:
			q._release()
		var keep := int(_ensure(q.peer_id)["last_kind"])
		_make_human(q)
		ps[q.peer_id] = _fresh_state()
		ps[q.peer_id]["last_kind"] = keep
		respawn(q, Vector3(randf_range(-8, -6), 1.0, randf_range(8, 9)) if q.team == 0 else Vector3(randf_range(6, 8), 1.0, randf_range(8, 9)))
		q.knocked = 0.0


func _lab_finish_rocket() -> void:
	var fails: Array = []
	if not lab_m.get("direct_transforms", false):
		fails.append("direct hit didn't transform")
	if not (float(lab_m.get("splash_m", 0.0)) >= 3.0 and float(lab_m.get("splash_m", 0.0)) <= 6.5) or not lab_m.get("splash_human", false):
		fails.append("splash should shove 3-6 m and not transform")
	if float(lab_m.get("rocket_jump_m", 0.0)) < 3.5 or not lab_m.get("rocket_jump_human", false):
		fails.append("rocket jump under 3.5 m or transformed")
	if not lab_m.get("teammate_safe", false):
		fails.append("teammate rocket transformed")
	if not lab_m.get("catch_turns_shooter", false) or not lab_m.get("catch_adds_rocket", false):
		fails.append("timed catch didn't turn the shooter / add a rocket")
	if not lab_m.get("early_catch_explodes", false):
		fails.append("early catch didn't explode on the catcher")
	if not lab_m.get("shield_mate_turned", false) or not lab_m.get("shield_holder_safe", false):
		fails.append("human shield")
	if not lab_m.get("net_holds", false):
		fails.append("splash pushed someone across the net")
	if not fails.is_empty():
		lab_m["result"] = "FAIL: " + "; ".join(PackedStringArray(fails))
	else:
		lab_m["result"] = "ok"
	lab_report()


## critter_match: a whole bot match; every round 40-75 s.
var _lab_done := false
const MATCH_MIN_ROUND := 40.0
const SMALL_MIN_AVG := 30.0   # 2 v 2 / 3 v 3 average floor
const BIG_MIN_ROUND := 20.0   # 8 v 8: one short round is fine (the match still averages 40 s+)


func _lab_match_tick() -> void:
	if phase != "done" or _lab_done:
		return
	_lab_done = true
	var w := match_winners()
	lab_m = {"players": players().size(), "rounds": round_n, "team_wins": team_wins, "round_s": round_lengths, "shots": shots,
		"catches": catches_total, "comebacks": comebacks_total, "repeat_rolls": repeat_rolls, "events": events_seen, "pen_outs": pen_outs, "petes": petes,
		"winner": TEAM_NAMES[team_of(w[0])] if not w.is_empty() else "draw"}
	var fails: Array = []
	# 2 v 2 and 3 v 3: a couple of hits can end a round, so single rounds swing a lot; there the average must be 40-75 s
	# (and no round under 4 s). 6 v 6: every round 40-75 s. 8 v 8 (critter_match_16): 16 bots firing at once can
	# now and then clear a side early (one round of 25 s in ~20 rounds; most hit the 75 s clock), so there one round
	# may be short (20 s floor) as long as the match averages 40 s or more (2026-12-05).
	var tot := 0.0
	for rl in round_lengths:
		tot += float(rl)
		var lo := 4.0 if Net.lab in ["critter_match_2", "critter_match_3"] else (BIG_MIN_ROUND if Net.lab == "critter_match_16" else MATCH_MIN_ROUND)
		if (float(rl) < lo or float(rl) > ROUND_TIME + OT_T + 0.5) and not Net.short_rounds:
			fails.append("a round took %.1f s (want 40-75)" % float(rl))
			break
	# (2-3 rounds is a small sample: two ordinary quick rounds can average ~37 s, so the small-team floor is 30 s)
	if Net.lab in ["critter_match_2", "critter_match_3"] and not round_lengths.is_empty() and tot / round_lengths.size() < SMALL_MIN_AVG and not Net.short_rounds:
		fails.append("rounds averaged %.1f s (want 30-75)" % (tot / round_lengths.size()))
	if Net.lab == "critter_match_16" and not round_lengths.is_empty() and tot / round_lengths.size() < MATCH_MIN_ROUND and not Net.short_rounds:
		fails.append("rounds averaged %.1f s (want 40-75)" % (tot / round_lengths.size()))
	if repeat_rolls > 0:
		fails.append("the roulette repeated a player's last animal")
	if Net.lab == "critter_match" and not Net.short_rounds and (comebacks_total < 1 or catches_total < 1):
		fails.append("6 v 6 needs at least one comeback and one catch")
	if not fails.is_empty():
		lab_m["result"] = "FAIL: " + "; ".join(PackedStringArray(fails))
	lab_report()


## critter_pen: the comeback rules, one scripted scene after another.
func _lab_pen_tick(dt: float) -> void:
	if _lab.is_empty():
		_lab = {"step": 0, "t": 0.0, "bodies": []}
		for k in 3:
			var pid := 960 + k
			teams[pid] = 0 if k == 0 else 1   # 960 RED (the host's mate), 961 + 962 BLUE
			var d := spawn_data(pid)
			d.merge({"peer": pid, "name": ["Mate", "Enemy", "Enemy2"][k], "color": Color.from_hsv(k * 0.3, 0.6, 0.9)})
			var q = game.spawn("player", Vector3(0, -50, 0), d)
			_lab["bodies"].append(q)
			_ensure(pid)
	var host = game.players_by_peer.get(1)
	if host == null:
		return
	if host.team != 0:
		host.team = 0
		teams[1] = 0
	var mate = _lab["bodies"][0]
	var e1 = _lab["bodies"][1]
	var e2 = _lab["bodies"][2]
	_lab["t"] = float(_lab["t"]) + dt
	var t: float = _lab["t"]
	var first := t < dt * 1.5
	var hs: Dictionary = _ensure(1)
	var r := _pen_r()
	game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
	match int(_lab["step"]):
		0:   # an enemy ring-out within 4 s of your shove: COMEBACK, human on your own half, cone, protection
			if first:
				_lab_reset([host, mate, e1, e2])
				_lab_animal(host, 3, true, PEN + Vector3(r - 2.0, PEN_Y + 0.6, 0))
				_lab_animal(e1, 2, true, PEN + Vector3(r - 0.7, PEN_Y + 0.6, 0))
			if t > 0.5 and not _lab.has("s0"):
				_lab["s0"] = true
				_shove(e1, Vector3(1, 0, 0), 9.0, 3.0, host)
			if int(hs["form"]) == 0 and not _lab.has("landed") and not bool(hs.get("flying", false)) and _lab.has("s0"):
				_lab["landed"] = true
				lab_m["prot_on_land"] = float(hs["prot"]) > 0.0
				lab_m["landed_x"] = host.global_position.x
				lab_m["landed_on_court"] = host.global_position.z > EDGE_Z and host.global_position.y < 2.5
			if t > 5.0:
				lab_m["comeback"] = int(hs["form"]) == 0 and bool(hs["cone"])
				lab_m["comeback_own_half"] = host.global_position.x < 0.0
				_lab_next()
		1:   # hit again while wearing the cone: an animal for the rest of the round
			if first:
				_lab_reset([mate, e1, e2])
				respawn(host, Vector3(-6, 1.0, 0))
				hs["prot"] = 0.0
				respawn(e2, Vector3(6, 1.0, 0))
			if t > 0.5 and not _lab.has("s1"):
				_lab["s1"] = true
				launch(e2.peer_id, Vector3(5, 1.0, 0), Vector3(-R_SPEED, 0, 0), 1)
			if OS.get_environment("CC_LOG") != "" and fmod(t, 0.25) < dt:
				print("step1 t=%.2f host %s form %d prot %.2f knocked %.2f flying %s rockets %d" % [t, host.global_position, int(hs["form"]), float(hs["prot"]), host.knocked, hs["flying"], rockets.size()])
			if t > 2.0:
				lab_m["cone_hit_animal"] = int(hs["form"]) == 1
				lab_m["cone_hit_no_ticket"] = not bool(hs["ticket"])
				_lab_next()
		2:   # a ring-out by an animal with no ticket: DENIED, it stays an animal
			if first:
				_lab_reset([mate, e1, e2])
				hs["beat"] = 0.0
				hs["in_pen"] = true
				_make_animal(host, int(hs["kind"]))
				respawn(host, PEN + Vector3(r - 2.0, PEN_Y + 0.6, 0))
				_lab_animal(e2, 2, true, PEN + Vector3(r - 0.7, PEN_Y + 0.6, 0))
			if t > 0.5 and not _lab.has("s2"):
				_lab["s2"] = true
				_shove(e2, Vector3(1, 0, 0), 9.0, 3.0, host)
			if t > 2.5:
				lab_m["denied_stays_animal"] = int(hs["form"]) == 1 and float(hs["launch_t"]) <= 0.0
				lab_m["denied_counted"] = int(denied.get(1, 0)) >= 1
				lab_m["denied_victim_blocked"] = float(_ensure(e2.peer_id)["denied_t"]) > _clock
				_lab_next()
		3:   # a teammate's ring-out gives nothing
			if first:
				_lab_reset([host, mate, e1, e2])
				_lab_animal(host, 3, true, PEN + Vector3(r - 2.0, PEN_Y + 0.6, 0))
				_lab_animal(mate, 2, true, PEN + Vector3(r - 0.7, PEN_Y + 0.6, 0))
			if t > 0.5 and not _lab.has("s3"):
				_lab["s3"] = true
				_shove(mate, Vector3(1, 0, 0), 9.0, 3.0, host)
			if t > 2.5:
				lab_m["teammate_no_comeback"] = int(hs["form"]) == 1 and float(hs["launch_t"]) <= 0.0 and bool(hs["ticket"])
				lab_m["teammate_fell"] = float(_ensure(mate.peer_id)["mud_t"]) > 0.0 or mate.global_position.y < PEN_Y
				_lab_next()
		4:   # a shove more than 4 s before the fall gives no credit
			if first:
				_lab_reset([host, mate, e1, e2])
				_lab_animal(host, 3, true, PEN + Vector3(r - 2.5, PEN_Y + 0.6, 1.5))
				_lab_animal(e1, 2, true, PEN + Vector3(r - 0.7, PEN_Y + 0.6, 0))
			if t > 0.3 and not _lab.has("s4"):
				_lab["s4"] = true
				_shove(e1, Vector3(0, 0, 1), 0.3, 0.0, host)
			if t > 4.8 and not _lab.has("s4b"):
				_lab["s4b"] = true
				_shove(e1, Vector3(1, 0, 0), 9.0, 3.0, null)
			if t > 6.5:
				lab_m["late_fall_no_credit"] = int(hs["form"]) == 1 and float(hs["launch_t"]) <= 0.0 and bool(hs["ticket"])
				_lab_next()
		5:   # alone in the Pen for ALONE_T: Pete waddles in; he leaves when an enemy animal arrives
			if first:
				_lab_reset([host, mate, e1, e2])
				_alone_t = 0.0
				_lab_animal(host, 4, true, PEN + Vector3(-1.0, PEN_Y + 0.6, 0))
			if t > ALONE_T - 1.0 and t < ALONE_T - 0.9:
				lab_m["no_pete_before_alone_t"] = pete == null or not is_instance_valid(pete)
			if t > ALONE_T + 0.8 and not _lab.has("s5"):
				_lab["s5"] = true
				lab_m["pete_after_alone_t"] = pete != null and is_instance_valid(pete)
				_lab_animal(e1, 2, true, PEN + Vector3(1.0, PEN_Y + 0.6, 0))
			if t > ALONE_T + 1.6:
				lab_m["pete_leaves"] = pete == null or not is_instance_valid(pete)
				_lab_next()
		_:
			var fails: Array = []
			for k in ["comeback", "comeback_own_half", "prot_on_land", "landed_on_court", "cone_hit_animal", "cone_hit_no_ticket",
					"denied_stays_animal", "denied_counted", "denied_victim_blocked", "teammate_no_comeback", "teammate_fell",
					"late_fall_no_credit", "no_pete_before_alone_t", "pete_after_alone_t", "pete_leaves"]:
				if not bool(lab_m.get(k, false)):
					fails.append(k)
			lab_m["result"] = "ok" if fails.is_empty() else "FAIL: " + ", ".join(PackedStringArray(fails))
			lab_report()


static func _hdist(a: Vector3, b: Vector3) -> float:
	return Vector2(a.x - b.x, a.z - b.z).length()


## critter_reload: the launcher refills by itself (no rack). From empty: the first rocket after REFILL_T, full
## (MAG) after MAG x REFILL_T, never more than MAG; a shot takes one; a team with fewer humans refills
## BEHIND_K faster; the card's numbers are the constants.
func _lab_reload_tick(dt: float) -> void:
	var host = game.players_by_peer.get(1)
	if host == null:
		return
	if _lab.is_empty():
		_lab = {"step": 0, "t": 0.0}
		host.team = 0
		teams[1] = 0
	_lab["t"] = float(_lab["t"]) + dt
	var t: float = _lab["t"]
	var hs: Dictionary = _ensure(1)
	var ammo: int = int(hs["tube"]) + int(hs["spare"])
	game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
	hs["prot"] = 0.0
	match int(_lab["step"]):
		0:
			if t > 0.5:
				hs["tube"] = 0
				hs["spare"] = 0
				hs["refill"] = 0.0
				hs["reload"] = 0.0
				_lab["step"] = 1
				_lab["t"] = 0.0
		1:
			if ammo >= 1 and not _lab.has("first"):
				_lab["first"] = t
			if ammo >= MAG and not _lab.has("full"):
				_lab["full"] = t
			_lab["max"] = maxi(int(_lab.get("max", 0)), ammo)
			if _lab.has("full") and t > float(_lab["full"]) + 3.0:
				_lab["step"] = 2
				_lab["t"] = 0.0
			elif t > 20.0:
				_lab["step"] = 2
		2:   # one shot
			if t < dt * 1.5:
				game.inputs[1] = {"m": Vector2.ZERO, "a": Vector3(1, 0.2, 0), "b": 4}
			elif t > 0.3:
				lab_m["after_shot"] = ammo
				# behind: two BLUE humans against the host alone
				for k in 2:
					var pid := 962 + k
					teams[pid] = 1
					var d := spawn_data(pid)
					d.merge({"peer": pid, "name": "Blue%d" % k, "color": Color(0.4, 0.5, 0.9)})
					game.spawn("player", Vector3(8, 1.0, float(k) * 2.0), d)
					_ensure(pid)
				hs["tube"] = 0
				hs["spare"] = 0
				hs["refill"] = 0.0
				hs["reload"] = 0.0
				_lab["step"] = 3
				_lab["t"] = 0.0
		3:
			if ammo >= 1:
				var how: Array = META.card.how
				lab_m["first_s"] = snappedf(float(_lab.get("first", -1.0)), 0.01)
				lab_m["full_s"] = snappedf(float(_lab.get("full", -1.0)), 0.01)
				lab_m["max"] = int(_lab.get("max", 0))
				lab_m["behind_s"] = snappedf(t, 0.01)
				lab_m["no_rack"] = not has_method("rack_points")
				lab_m["card"] = str(how[0]).contains("%d in the launcher" % MAG) and str(how[0]).contains("every %d s" % int(REFILL_T))
				var ok: bool = absf(float(lab_m.first_s) - REFILL_T) < 0.2 and absf(float(lab_m.full_s) - REFILL_T * MAG) < 0.4 \
					and int(lab_m["max"]) == MAG and int(lab_m["after_shot"]) == MAG - 1 \
					and absf(t - REFILL_T / BEHIND_K) < 0.2 and lab_m.no_rack and lab_m.card
				lab_m["result"] = "ok" if ok else "FAIL"
				lab_report()
			elif t > 10.0:
				lab_m["result"] = "FAIL: no rocket while behind"
				lab_report()


## critter_ui: the client side of the widgets on the host. Turned into a snail in the Pen: the banner says
## YOU'RE A SNAIL, the edge glows, the arrow floats over the nearest ENEMY animal (not a teammate's); alone,
## Pete waddles in and the arrow marks him. Human again: no arrow, no edge, the pips = your rockets, the prompt
## is key chips only. Then a dead-even buzzer goes to NEXT HIT WINS and the next animal made decides it.
func _lab_ui_tick(dt: float) -> void:
	var host = game.players_by_peer.get(1)
	if host == null:
		return
	if _lab.is_empty():
		_lab = {"step": 0, "t": 0.0, "bodies": []}
		host.team = 0
		teams[1] = 0
		for k in 3:
			var pid := 960 + k
			teams[pid] = 0 if k == 0 else 1   # 960 RED (a mate), 961, 962 BLUE
			var d := spawn_data(pid)
			d.merge({"peer": pid, "name": ["Mate", "Enemy", "Enemy2"][k], "color": Color.from_hsv(k * 0.3, 0.6, 0.9)})
			_lab["bodies"].append(game.spawn("player", Vector3(6, 1.0, float(k) * 2.0 - 2.0), d))
			_ensure(pid)
	_lab["t"] = float(_lab["t"]) + dt
	var t: float = _lab["t"]
	var hs: Dictionary = _ensure(1)
	game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
	var mate = _lab["bodies"][0]
	var enemy = _lab["bodies"][1]
	var fails: Array = lab_m.get("problems", [])
	match int(_lab["step"]):
		0:   # human for a few state packets, then a snail in the Pen with a RED mate (close) and a BLUE enemy (far)
			if t > 0.6:
				_lab_animal(host, 4, true, PEN + Vector3(0, PEN_Y + 0.5, 0))
				_lab_animal(mate, 0, true, PEN + Vector3(1.0, PEN_Y + 0.5, 0))
				_lab_animal(enemy, 2, true, PEN + Vector3(-2.5, PEN_Y + 0.5, 1.0))
				_lab["step"] = 1
				_lab["t"] = 0.0
		1:
			if t > 0.5:
				lab_m["banner"] = ui.banner if ui != null else ""
				lab_m["edge"] = _edge != null and _edge.visible
				var at: Vector3 = arrow_target
				lab_m["arrow_on_enemy"] = at != Vector3.INF and _hdist(at, enemy.global_position) < 1.0
				if lab_m["banner"] != "YOU'RE A SNAIL" or ui.banner_t <= 0.0:
					fails.append("banner '%s'" % lab_m["banner"])
				if not lab_m["edge"]:
					fails.append("edge")
				if not lab_m["arrow_on_enemy"]:
					fails.append("arrow %s" % str(at))
				lab_m["animal_prompt"] = prompt_for(host)
				# the enemy goes back to the court: only teammates left in the Pen -> Pete
				_make_human(enemy)
				_ensure(enemy.peer_id).merge({"form": 0, "in_pen": false, "kind": -1}, true)
				respawn(enemy, Vector3(8, 1.0, 0))
				_dirty = true
				_lab["step"] = 2
				_lab["t"] = 0.0
		2:
			if pete != null and is_instance_valid(pete) and t > float(_lab.get("pete_t", 1e9)) + 0.4:
				lab_m["pete_after"] = snappedf(float(_lab["pete_t"]), 0.1)
				lab_m["arrow_on_pete"] = arrow_target != Vector3.INF and _hdist(arrow_target, pete.global_position) < 1.5
				if not lab_m["arrow_on_pete"]:
					fails.append("arrow not on Pete")
				# human again
				for q in [host, mate]:
					_make_human(q)
					var st: Dictionary = _ensure(q.peer_id)
					st.merge({"form": 0, "in_pen": false, "kind": -1, "tube": 1, "spare": 1, "ticket": false, "cone": false}, true)
					respawn(q, Vector3(-6, 1.0, q.peer_id % 3))
				_dirty = true
				_lab["step"] = 3
				_lab["t"] = 0.0
			elif pete != null and is_instance_valid(pete) and not _lab.has("pete_t"):
				_lab["pete_t"] = t
			elif t > ALONE_T + 4.0:
				fails.append("no Pete")
				_lab["step"] = 3
				_lab["t"] = 0.0
		3:
			if t > 0.5:
				lab_m["human_arrow"] = arrow_target != Vector3.INF
				lab_m["human_edge"] = _edge != null and _edge.visible
				lab_m["pips"] = ui.loaded if ui != null else -1
				var pr := prompt_for(host)
				lab_m["prompt"] = pr
				if lab_m["human_arrow"] or lab_m["human_edge"]:
					fails.append("arrow/edge while human")
				if int(lab_m["pips"]) != int(hs["tube"]) + int(hs["spare"]):
					fails.append("pips %d" % int(lab_m["pips"]))
				if pr.to_lower().contains("rack") or pr.length() > 50 or round_lines().size() > 0:
					fails.append("prompt '%s'" % pr)
				# the buzzer, dead even (2 humans each side, nobody turned): NEXT HIT WINS
				turned = [0, 0]
				round_left = 0.0
				end_round([])
				lab_m["ot"] = cc_ot and phase == "play" and absf(round_left - OT_T) < 0.1
				if not lab_m["ot"]:
					fails.append("no overtime (cc_ot %s, phase %s, left %.1f)" % [cc_ot, phase, round_left])
				turned[0] += 1   # RED makes an animal
				_lab["step"] = 4
				_lab["t"] = 0.0
		4:
			if t > 0.2:
				lab_m["ot_winner"] = "RED" if team_wins[0] == 1 else "none"
				lab_m["tw"] = team_wins.duplicate()
				lab_m["lw"] = _last_winners.duplicate()
				lab_m["rn"] = round_n
				if lab_m["ot_winner"] != "RED":
					fails.append("overtime didn't end on the next hit")
				lab_m["result"] = "ok" if fails.is_empty() else "FAIL: " + ", ".join(PackedStringArray(fails))
				lab_m.erase("problems")
				lab_report()
				return
	lab_m["problems"] = fails


## Lab helper: make p an animal of `kind` standing in the Pen at `at`.
func _lab_animal(p, kind: int, ticket: bool, at: Vector3) -> void:
	var st: Dictionary = _ensure(p.peer_id)
	st["form"] = 1
	st["kind"] = kind
	st["ticket"] = ticket
	st["cone"] = not ticket
	st["in_pen"] = true
	st["beat"] = 0.0
	_make_animal(p, kind)
	respawn(p, at)
	if kind == 7:
		_give_ball(p, st)
	_dirty = true


## critter_balance: every pair of the 8 animals fights 1-on-1 in the Pen (both driven by the Pen bots),
## BAL_FIGHTS times each with random starting spots. Pass: every animal's win rate is within 50% +- the
## larger of 12 points and 3 standard errors of its sample (16 a pair: ~36-64%; 4 a pair: ~22-78%, a
## broken animal still fails), the median fight is 6-15 s and none lasts over 30 s. Prints the win-rate
## table (CC_LOG=1 prints every fight). The default 4 a pair fits check_game's 400 s on the dev VM (448
## fights took ~14 min there); tune balance with CC_BAL_N=16.
const BAL_FIGHTS := 4
const BAL_MAX := 30.0
var _bal := {}


func _lab_balance_tick(dt: float) -> void:
	var host = game.players_by_peer.get(1)
	if host == null:
		return
	if _bal.is_empty():
		teams[1] = 0
		host.team = 0
		teams[970] = 1
		var d := spawn_data(970)
		d.merge({"peer": 970, "name": "Rival", "color": Color(0.6, 0.6, 0.9)})
		game.spawn("player", PEN + Vector3(0, PEN_Y + 1, 0), d)
		var pairs: Array = []
		var only := OS.get_environment("CC_BAL_ONLY")   # tuning: only the pairs with this animal
		for a in Animals.KINDS.size():
			for b in range(a + 1, Animals.KINDS.size()):
				if only == "" or Animals.KINDS[a] == only or Animals.KINDS[b] == only:
					pairs.append([a, b])
		_bal = {"pairs": pairs, "pi": 0, "n": 0, "t": -1.0, "wins": {}, "games": {}, "times": [], "long": 0, "table": {}}
	var rival = game.players_by_peer.get(970)
	if rival == null:
		return
	var pairs: Array = _bal["pairs"]
	if int(_bal["pi"]) >= pairs.size():
		_lab_balance_report()
		return
	var pair: Array = pairs[int(_bal["pi"])]
	var hs: Dictionary = _ensure(1)
	var rs: Dictionary = _ensure(970)
	if float(_bal["t"]) < 0.0:
		# a new fight: random spots, opposite sides; swap who's who every other fight
		var swap := int(_bal["n"]) % 2 == 1
		var ka: int = pair[1] if swap else pair[0]
		var kb: int = pair[0] if swap else pair[1]
		_bal["ka"] = ka
		_bal["kb"] = kb
		for c in clouds:
			c["t"] = 0.0
		webs.clear()
		slime.clear()
		_pen_t = randf_range(0.0, 20.0)   # fights start at any time of a round (the ring shrinks from 20 s)
		_last_out = _clock
		ps[1] = _fresh_state()
		ps[970] = _fresh_state()
		var ang := randf() * TAU
		var dd := randf_range(1.6, 3.0)
		_lab_animal(host, ka, true, PEN + Vector3(cos(ang) * dd, PEN_Y + 0.6, sin(ang) * dd))
		_lab_animal(rival, kb, true, PEN + Vector3(-cos(ang) * dd, PEN_Y + 0.6, -sin(ang) * dd))
		host.knocked = 0.0
		rival.knocked = 0.0
		_bal["t"] = 0.0
		return
	_bal["t"] = float(_bal["t"]) + dt
	game.inputs[1] = bot_input(1, _clock)
	game.inputs[970] = bot_input(970, _clock)
	if OS.get_environment("CC_TRACE") != "" and fmod(float(_bal["t"]), 0.25) < dt:
		var bl = rs.get("ball") if int(rs["kind"]) == 7 else hs.get("ball")
		print("   t%.2f A %s %s v%.1f kn%.1f | B %s %s v%.1f kn%.1f | ball %s | r %.1f" % [float(_bal["t"]), Animals.KINDS[int(hs["kind"])], (host.global_position - PEN).snapped(Vector3.ONE * 0.1), host.linear_velocity.length(), host.knocked,
			Animals.KINDS[int(rs["kind"])], (rival.global_position - PEN).snapped(Vector3.ONE * 0.1), rival.linear_velocity.length(), rival.knocked, (bl.global_position - PEN).snapped(Vector3.ONE * 0.1) if bl != null and is_instance_valid(bl) else "-", _pen_r()])
	var a_out := float(hs["mud_t"]) > 0.0
	var b_out := float(rs["mud_t"]) > 0.0
	var t: float = _bal["t"]
	if a_out or b_out or t > BAL_MAX + 5.0:
		var ka: int = _bal["ka"]
		var kb: int = _bal["kb"]
		var games: Dictionary = _bal["games"]
		var wins: Dictionary = _bal["wins"]
		games[ka] = int(games.get(ka, 0)) + 1
		games[kb] = int(games.get(kb, 0)) + 1
		var winner := -1
		if a_out and not b_out:
			winner = kb
		elif b_out and not a_out:
			winner = ka
		if winner >= 0:
			wins[winner] = float(wins.get(winner, 0.0)) + 1.0
		else:
			wins[ka] = float(wins.get(ka, 0.0)) + 0.5
			wins[kb] = float(wins.get(kb, 0.0)) + 0.5
		(_bal["times"] as Array).append(t)
		if t > BAL_MAX:
			_bal["long"] = int(_bal["long"]) + 1
		var key := "%s-%s" % [Animals.KINDS[pair[0]], Animals.KINDS[pair[1]]]
		var tb: Dictionary = _bal["table"]
		if not tb.has(key):
			tb[key] = [0, 0]
		var w0: int = pair[0]
		if winner == w0:
			tb[key][0] += 1
		elif winner >= 0:
			tb[key][1] += 1
		if OS.get_environment("CC_LOG") != "":
			print("fight %s vs %s: %s in %.1f s" % [Animals.KINDS[ka], Animals.KINDS[kb], Animals.KINDS[winner] if winner >= 0 else "draw", t])
		_bal["n"] = int(_bal["n"]) + 1
		_bal["t"] = -1.0
		var nf := int(OS.get_environment("CC_BAL_N")) if OS.get_environment("CC_BAL_N") != "" else BAL_FIGHTS
		if int(_bal["n"]) >= nf:
			_bal["n"] = 0
			_bal["pi"] = int(_bal["pi"]) + 1


func _lab_balance_report() -> void:
	var games: Dictionary = _bal["games"]
	var wins: Dictionary = _bal["wins"]
	var rates := {}
	var fails: Array = []
	for k in Animals.KINDS.size():
		var g: int = int(games.get(k, 0))
		var r := float(wins.get(k, 0.0)) / maxf(g, 1.0)
		rates[Animals.KINDS[k]] = snappedf(r * 100.0, 0.1)
		var tol := maxf(0.12, 3.0 * 0.5 / sqrt(maxf(g, 1.0)))
		if absf(r - 0.5) > tol:
			fails.append("%s wins %.0f%%" % [Animals.KINDS[k], r * 100.0])
	var times: Array = (_bal["times"] as Array).duplicate()
	times.sort()
	var med: float = times[times.size() / 2] if not times.is_empty() else 0.0
	if med < 6.0 or med > 15.0:
		fails.append("median fight %.1f s" % med)
	if int(_bal["long"]) > 0:
		fails.append("%d fights over %.0f s" % [int(_bal["long"]), BAL_MAX])
	lab_m = {"win_pct": rates, "median_s": snappedf(med, 0.1), "p90_s": snappedf(times[int(times.size() * 0.9)], 0.1) if not times.is_empty() else 0.0,
		"max_s": snappedf(times[-1], 0.1) if not times.is_empty() else 0.0, "fights": times.size(), "pairs": _bal["table"]}
	lab_m["result"] = "ok" if fails.is_empty() else "FAIL: " + "; ".join(PackedStringArray(fails))
	lab_report()


# ================================================================ the half-time event (one per round, from 40 s)
## SPRINKLERS: a water jet sweeps each half and knocks people over. ROCKET RAIN: 12 rockets drop on
## random spots (red rings first; splash only, they never turn anyone). STAMPEDE: 4 harmless cows walk
## across the court and bowl people over. Picked at random, never two at once.
const EVENTS := ["sprinklers", "rain", "stampede"]
const EVENT_NAMES := {"sprinklers": "SPRINKLERS!", "rain": "ROCKET RAIN!", "stampede": "STAMPEDE!"}
const EVENT_AT := 40.0
const EVENT_T := 12.0
const JET_LEN := 7.0
var event := ""
var _event_t := 0.0
var _event_done := false
var _rain_left := 0
var _rain_cd := 0.0
var cows: Array = []
var _cow_hit := {}
var _cl_event := ""
var _cl_jet := -1.0
var _jets_cl: Array = []


func _event_reset() -> void:
	event = ""
	_event_t = 0.0
	_event_done = false
	for c in cows:
		if is_instance_valid(c):
			game.despawn(c.eid)
	cows.clear()


func _tick_event(dt: float) -> void:
	if _solo_lab():
		return
	if event == "" and not _event_done and _round_t >= EVENT_AT and round_left > 8.0:
		_event_done = true
		event = EVENTS[randi() % EVENTS.size()] if Net.lab != "critter_event" else EVENTS[(round_n - 1) % EVENTS.size()]
		_event_t = EVENT_T
		game.announce(EVENT_NAMES[event], true)
		events_seen.append(event)
		match event:
			"rain":
				_rain_left = 12
				_rain_cd = 0.0
			"stampede":
				_spawn_cows()
	if event == "":
		return
	_event_t -= dt
	match event:
		"sprinklers":
			var a := _jet_angle()
			for p in players():
				var st: Dictionary = _ensure(p.peer_id)
				if int(st["form"]) != 0 or float(st["beat"]) > 0.0:
					continue
				for t in 2:
					var c := _jet_origin(t)
					var dir := Vector3(cos(a), 0, sin(a)) * (1.0 if t == 0 else -1.0)
					var rel: Vector3 = p.global_position - c
					rel.y = 0.0
					var along := rel.dot(dir)
					if along > 0.3 and along < JET_LEN and (rel - dir * along).length() < 0.6 and p.knocked <= 0.0:
						p.linear_velocity += (Vector3(dir.z, 0, -dir.x) * 5.0 + Vector3.UP * 2.0)
						p.knock(0.8)
						soaked[p.peer_id] = soaked.get(p.peer_id, 0) + 1
		"rain":
			_rain_cd -= dt
			if _rain_left > 0 and _rain_cd <= 0.0:
				_rain_cd = 0.6
				_rain_left -= 1
				var s := size_of(size_i)
				var at := Vector3(randf_range(-float(s["hx"]) + 1.0, float(s["hx"]) - 1.0), 14.0, court_cz(size_i) + randf_range(-float(s["hz"]) + 1.0, float(s["hz"]) - 1.0))
				var id := launch(0, at, Vector3(0, -9.0, 0), -1)
				rockets[-1]["soft"] = true
				id = id
		"stampede":
			_tick_cows(dt)
	if _event_t <= 0.0:
		_event_reset()
		_event_done = true


func _jet_origin(t: int) -> Vector3:
	return Vector3(side(t) * float(size_of(size_i)["hx"]) * 0.5, 0.1, court_cz(size_i))


func _jet_angle() -> float:
	return (EVENT_T - _event_t) * 1.4


func _spawn_cows() -> void:
	var s := size_of(size_i)
	for k in 4:
		var x := (float(k) - 1.5) / 1.5 * (float(s["hx"]) - 2.0)
		var z0 := EDGE_Z + 0.8 if k % 2 == 0 else EDGE_Z + float(s["hz"]) * 2.0 - 0.8
		var cow = game.spawn("prop", Transform3D(Basis(Vector3.UP, 0.0 if k % 2 == 0 else PI), Vector3(x, 0.9, z0)), {"name": "", "parts": _cow_parts(),
			"mass": 300.0, "fragility": 0.0, "lock_tilt": true, "nograb": true, "damp": 0.5})
		cow.set_meta("cow_dir", 1.0 if k % 2 == 0 else -1.0)
		cows.append(cow)


func _cow_parts() -> Array:
	var W := Color(0.96, 0.96, 0.94)
	var B := Color(0.1, 0.1, 0.1)
	return [
		{"size": Vector3(0.9, 0.8, 1.6), "color": W},
		{"size": Vector3(0.5, 0.5, 0.5), "offset": Vector3(0, 0.25, -1.0), "color": W, "nocol": true},
		{"size": Vector3(0.52, 0.2, 0.2), "offset": Vector3(0, 0.08, -1.25), "color": Color(1.0, 0.7, 0.75), "nocol": true},
		{"size": Vector3(0.6, 0.45, 0.02), "offset": Vector3(0.46, 0.05, 0.1), "color": B, "nocol": true},
		{"size": Vector3(0.02, 0.4, 0.5), "offset": Vector3(-0.46, 0.1, -0.3), "color": B, "nocol": true},
		{"size": Vector3(0.05, 0.15, 0.05), "offset": Vector3(-0.2, 0.55, -1.0), "color": Color(0.9, 0.85, 0.7), "nocol": true},
		{"size": Vector3(0.05, 0.15, 0.05), "offset": Vector3(0.2, 0.55, -1.0), "color": Color(0.9, 0.85, 0.7), "nocol": true},
		{"size": Vector3(0.15, 0.5, 0.15), "offset": Vector3(-0.3, -0.6, -0.6), "color": W, "nocol": true},
		{"size": Vector3(0.15, 0.5, 0.15), "offset": Vector3(0.3, -0.6, -0.6), "color": W, "nocol": true},
		{"size": Vector3(0.15, 0.5, 0.15), "offset": Vector3(-0.3, -0.6, 0.6), "color": W, "nocol": true},
		{"size": Vector3(0.15, 0.5, 0.15), "offset": Vector3(0.3, -0.6, 0.6), "color": W, "nocol": true},
	]


func _tick_cows(_dt: float) -> void:
	for c in cows:
		if not is_instance_valid(c):
			continue
		var dir := Vector3(0, 0, float(c.get_meta("cow_dir", 1.0)))
		var hv := Vector3(c.linear_velocity.x, 0, c.linear_velocity.z)
		c.apply_central_force((dir * 2.6 - hv) * 4.0 * c.mass)
		for p in players():
			var st: Dictionary = _ensure(p.peer_id)
			if int(st["form"]) != 0:
				continue
			var key := "%d:%d" % [c.eid, p.peer_id]
			if p.global_position.distance_to(c.global_position) < 1.5 and _clock - float(_cow_hit.get(key, -9.0)) > 1.0:
				_cow_hit[key] = _clock
				var away: Vector3 = p.global_position - c.global_position
				away.y = 0.0
				p.linear_velocity += away.normalized() * 6.0 + Vector3.UP * 3.0
				p.knock(1.0)
				trampled[p.peer_id] = trampled.get(p.peer_id, 0) + 1
				_fx_all("_c_sound", ["oof", p.global_position, 1.0])


var events_seen: Array = []
var soaked := {}
var trampled := {}


## Client: the sprinkler jets (12 blobs per half along the jet).
func _update_event_cl() -> void:
	if _jets_cl.is_empty():
		for t in 2:
			var arr: Array = []
			for k in 10:
				var mi := MeshInstance3D.new()
				var sm := SphereMesh.new()
				sm.radius = 0.16
				sm.height = 0.32
				mi.mesh = sm
				var m := StandardMaterial3D.new()
				m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
				m.albedo_color = Color(0.6, 0.85, 1.0, 0.7)
				mi.material_override = m
				mi.visible = false
				add_child(mi)
				arr.append(mi)
			_jets_cl.append(arr)
	var on := _cl_event == "sprinklers" and _cl_jet >= 0.0
	for t in 2:
		var dir := Vector3(cos(_cl_jet), 0, sin(_cl_jet)) * (1.0 if t == 0 else -1.0)
		var c := _jet_origin(t) if _cl_size == size_i or multiplayer.is_server() else Vector3(side(t) * float(size_of(maxi(_cl_size, 0))["hx"]) * 0.5, 0.1, court_cz(maxi(_cl_size, 0)))
		for k in _jets_cl[t].size():
			var mi: MeshInstance3D = _jets_cl[t][k]
			mi.visible = on
			if on:
				var f: float = (k + 1) / 10.0
				mi.global_position = c + dir * JET_LEN * f + Vector3.UP * (0.3 + sin(f * PI) * 1.2)
				mi.scale = Vector3.ONE * (0.7 + f)


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## Your court half (round_spawn); an animal in the pen: the pen's middle, like falling. Not mid ring-out.
func unstuck_point(p) -> Vector3:
	var st: Dictionary = _ensure(p.peer_id)
	if int(st["form"]) != 0 and bool(st["in_pen"]):
		return PEN + Vector3(side(p.team) * 2.0, PEN_Y + 1.5, 0)
	return super(p)


func unstuck_allowed(p) -> String:
	var st: Dictionary = _ensure(p.peer_id)
	if bool(st["in_pen"]) and float(st.get("out_t", 0.0)) > 0.0:
		return "You're being rung out of the pen!"
	return ""


# ================================================================ procedural cover labs (procgen.gd)

## cc_procgen (nothing built): procgen.gd's constants vs this file's, then seeds 1..N (CC_SEEDS, 200) x the 3 court
## sizes x rounds 1-3 through the generator + validator, each checked for an exact mirror (round 1 of each is
## generated twice: determinism). Reports rerolls, fallbacks, variety, kinds, how much of the enemy spawn line the
## cover hides, and the classic set's own verdict per court (it predates the validator).
func _lab_procgen() -> void:
	var f: Array = []
	for i in 3:
		var a := size_of(i)
		var b: Dictionary = CcGen.SIZES[i]
		if str(a) != str(b):
			f.append("procgen.gd SIZES[%d] differs from game.gd" % i)
	if CcGen.EDGE_Z != EDGE_Z or CcGen.GOLD_X != GOLD_X or CcGen.PEN != PEN or CcGen.MUD_R != MUD_R:
		f.append("procgen.gd court constants differ from game.gd")
	var n := int(OS.get_environment("CC_SEEDS")) if OS.get_environment("CC_SEEDS").is_valid_int() else 200
	var t0 := Time.get_ticks_usec()
	var slow := 0.0
	var slow_seed := 0
	var tries := {}
	var why := {}
	var falls := 0
	var nondet: Array = []
	var bad: Array = []
	var hashes := {}
	var kinds := {}
	var pieces := 0
	var sets := 0
	var sight := [0.0, 0.0, 0.0]
	var sight_n := [0, 0, 0]
	var classic_v: Array = []
	for i in 3:
		var cl := CcGen.classic(CcGen.geom(i))
		var v := CcGen.check(cl, i)
		classic_v.append("%s (sight %.2f)" % [v if v != "" else "ok", CcGen.sight_of(cl, i)])
	lab_m["classic_check"] = classic_v
	# the validator must reject: a crate on a spawn, a hedge of bushes across a lane, a lopsided set
	var g2 := CcGen.geom(2)
	var on_spawn: Array = CcGen.classic(g2)
	on_spawn = CcGen.mirrored(on_spawn.slice(0, 3) + [{"k": "crate", "x": -8.25, "z": float(g2.cz), "yaw": 0.0}])
	var wall: Array = []
	for z in [-10.0, -8.0, -6.0, -4.0]:
		wall.append({"k": "bush", "x": -12.0, "z": z, "yaw": PI * 0.5})
	wall = CcGen.mirrored(wall)
	var lop: Array = CcGen.classic(g2)
	lop[5] = {"k": "chair", "x": 9.0, "z": float(g2.cz), "yaw": PI * 0.5}
	var neg := [[on_spawn, "spawn"], [wall, "lane"], [lop, "symmetry"]]
	var neg_v: Array = []
	for ng in neg:
		var v := CcGen.check(ng[0], 2)
		neg_v.append(v)
		if not v.begins_with(str(ng[1])):
			f.append("the validator let a bad set through (%s): '%s'" % [str(ng[1]), v])
	lab_m["rejects"] = neg_v
	for k in n:
		var sd := k + 1
		for i in 3:
			for r in [1, 2, 3]:
				var s0 := Time.get_ticks_usec()
				var g: Dictionary = CcGen.generate(sd, r, i)
				var ms := float(Time.get_ticks_usec() - s0) / 1000.0
				if ms > slow:
					slow = ms
					slow_seed = sd
				if r == 1 and Seeded.layout_hash(g.items) != Seeded.layout_hash(CcGen.generate(sd, r, i).items):
					nondet.append(sd)   # (determinism: round 1 of every seed and court, generated twice)
				sets += 1
				if g.get("fallback", false):
					falls += 1
					continue
				var o := {}
				var v := CcGen.check(g.items, i, o)
				if v != "":
					bad.append("%d/%d/%d %s" % [sd, i, r, v])
				var items: Array = g.items
				var half := items.slice(0, items.size() / 2)
				for h in half.size():
					var m: Dictionary = items[half.size() + h]
					if float(m.x) != -float(half[h].x) or float(m.z) != float(half[h].z) or str(m.k) != str(half[h].k) \
							or float(m.yaw) != -float(half[h].yaw):
						bad.append("%d/%d/%d not mirrored" % [sd, i, r])
						break
				tries[int(g.tries)] = int(tries.get(int(g.tries), 0)) + 1
				for w in g.why:
					why[w] = int(why.get(w, 0)) + int(g.why[w])
				hashes[Seeded.layout_hash(items)] = true
				pieces += half.size()
				for it in half:
					kinds[it.k] = int(kinds.get(it.k, 0)) + 1
				sight[i] += float(o.get("sight", 0.0))
				sight_n[i] += 1
	var att := 0
	var att_n := 0
	for t in tries:
		att += int(t) * int(tries[t])
		att_n += int(tries[t])
	lab_m["seeds"] = n
	lab_m["sets"] = sets
	lab_m["fallbacks"] = falls
	lab_m["first_try"] = "%d%%" % int(round(100.0 * float(tries.get(1, 0)) / maxf(att_n, 1.0)))
	lab_m["mean_tries"] = snappedf(float(att) / maxf(att_n, 1.0), 0.01)
	lab_m["rerolls"] = why
	lab_m["distinct"] = hashes.size()
	lab_m["pieces_per_half"] = snappedf(float(pieces) / maxf(att_n, 1.0), 0.01)
	lab_m["kinds"] = kinds
	lab_m["enemy_line_seen"] = [snappedf(sight[0] / maxf(sight_n[0], 1), 0.01), snappedf(sight[1] / maxf(sight_n[1], 1), 0.01), snappedf(sight[2] / maxf(sight_n[2], 1), 0.01)]
	lab_m["ms_per_set"] = snappedf(float(Time.get_ticks_usec() - t0) / 1000.0 / maxf(sets + sets / 3, 1), 0.01)
	lab_m["slowest_ms"] = "%.1f (seed %d)" % [slow, slow_seed]
	if CcGen.generate(0, 1, 2).items != CcGen.classic(CcGen.geom(2)):
		f.append("seed 0 isn't the classic set")
	if not nondet.is_empty():
		f.append("nondeterministic seeds %s" % str(nondet.slice(0, 5)))
	if not bad.is_empty():
		f.append("invalid %s" % str(bad.slice(0, 4)))
	if falls > sets / 50:
		f.append("%d fallbacks to the classic set (max 2%%)" % falls)
	if hashes.size() < (sets - falls) * 9 / 10:
		f.append("only %d distinct sets" % hashes.size())
	if not f.is_empty():
		lab_m["FAIL"] = "; ".join(PackedStringArray(f))
	lab_report()


## cc_seed_net: the host plays a generated seed and starts a --join client, then a late joiner 10 s after the first
## reports (--lab=cc_seed_client). Each reports the seed it got, the round and court it sees, the hash of the cover
## set it generates from them, and where it sees the cover props; all must agree with the host.
var _sn := {"t": 0.0, "kids": [], "logs": [], "rep": {}, "late_t": -1.0}
var _sn_sent := false


func _lab_seed_tick(dt: float) -> void:
	_sn["t"] = float(_sn["t"]) + dt
	var kids: Array = _sn["kids"]
	var rep: Dictionary = _sn["rep"]
	if kids.size() == 0 and float(_sn["t"]) > 1.0 or kids.size() == 1 and rep.size() >= 1 and float(_sn["t"]) > float(_sn.get("t1", 0.0)) + 10.0:
		var i := kids.size()
		var path := ProjectSettings.globalize_path("user://lab_ccseed%d%s.log" % [i, Net.Wallet.lab_tag()])
		DirAccess.remove_absolute(path)
		(_sn["logs"] as Array).append(path)
		var args := PackedStringArray(["--headless", "--fixed-fps", "60", "--log-file", path])
		if OS.has_feature("editor"):
			args.append_array(["--path", ProjectSettings.globalize_path("res://")])
		args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=Seed%d" % i, "--lab=cc_seed_client"])
		kids.append(OS.create_process(OS.get_executable_path(), args))
		if i == 1:
			_sn["late_t"] = _sn["t"]
	if rep.size() == 1 and not _sn.has("t1"):
		_sn["t1"] = _sn["t"]
	if rep.size() < 2 and float(_sn["t"]) < 200.0:
		return
	if bool(_sn.get("done", false)):
		return
	_sn["done"] = true
	for kid in kids:
		if int(kid) > 0:
			OS.kill(int(kid))
	var f: Array = []
	if level_seed <= 0:
		f.append("the host played the classic set (want a generated one)")
	if rep.size() < 2:
		f.append("only %d of 2 clients reported" % rep.size())
	var mine := Seeded.layout_hash(cover_items)
	var by_k := {}
	for pid in rep:
		var r: Dictionary = rep[pid]
		if int(r.seed) != level_seed:
			f.append("client %d got seed %d, not %d" % [pid, int(r.seed), level_seed])
		var hg := Seeded.layout_hash(CcGen.generate(level_seed, int(r.round), int(r.size)).items)
		if str(r.hash) != hg:
			f.append("client %d generated another set" % pid)
		if int(r.round) == round_n and int(r.size) == size_i and str(r.hash) != mine:
			f.append("client %d: same round, another set than the host's" % pid)
		# where it saw the cover: each piece within 0.35 m of the set (the late joiner: 1.5 m, bots may have shoved it)
		var tol := 0.35 if rep.keys().find(pid) == 0 else 1.5
		var items: Array = CcGen.generate(level_seed, int(r.round), int(r.size)).items
		var seen: Dictionary = r.props
		if seen.size() != items.size():
			f.append("client %d sees %d cover props, the set has %d" % [pid, seen.size(), items.size()])
		for k in seen:
			if int(k) >= items.size():
				continue
			var it: Dictionary = items[int(k)]
			var d: float = (seen[k] as Vector2).distance_to(Vector2(float(it.x), float(it.z)))
			by_k[pid] = maxf(float(by_k.get(pid, 0.0)), d)
			if d > tol:
				f.append("client %d sees piece %d %.2f m off" % [pid, int(k), d])
		if str(r.chip).find(court_name()) < 0:
			f.append("client %d Tab chip '%s'" % [pid, str(r.chip)])
	for lp in _sn["logs"]:
		var fa := FileAccess.open(str(lp), FileAccess.READ)
		if fa != null and fa.get_as_text().count("SCRIPT ERROR") > 0:
			f.append("client script errors (%s)" % str(lp).get_file())
	lab_m = {"seed": level_seed, "round": round_n, "size": size_i, "set": mine.substr(0, 8), "pieces": cover_items.size(),
		"clients": rep.size(), "late_join_at_s": snappedf(float(_sn["late_t"]), 0.1), "max_off_m": by_k.values()}
	if not f.is_empty():
		lab_m["FAIL"] = "; ".join(PackedStringArray(f.slice(0, 8)))
	lab_report()


@rpc("any_peer", "call_remote", "reliable")
func _lab_seed_rep(v: Dictionary) -> void:
	if Net.lab == "cc_seed_net" and multiplayer.is_server():
		(_sn["rep"] as Dictionary)[multiplayer.get_remote_sender_id()] = v


## Client side (--lab=cc_seed_client): once the seed and a round's cover are in, say what it sees.
func _seed_client_tick() -> void:
	if _sn_sent or level_seed < 0 or _cl_round < 1 or _cl_size < 0 or not multiplayer.has_multiplayer_peer() or multiplayer.is_server():
		return
	var props := {}
	for e in game.entities.values():
		if is_instance_valid(e) and e.get("data") is Dictionary and (e.data as Dictionary).has("cc"):
			if not _sn.has("first"):
				_sn["first"] = {}
			var first: Dictionary = _sn["first"]
			if not first.has(e.eid):
				first[e.eid] = Vector2(e.global_position.x, e.global_position.z)   # (where it was made)
			props[int(e.data["cc"])] = first[e.eid]
	var want: Array = CcGen.generate(level_seed, _cl_round, _cl_size).items
	if props.size() < want.size():
		return
	_sn_sent = true
	var c := tab_card()
	rpc_id(1, "_lab_seed_rep", {"seed": level_seed, "round": _cl_round, "size": _cl_size, "hash": Seeded.layout_hash(want),
		"props": props, "chip": str(c.get("team", ""))})
