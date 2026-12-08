extends "res://scripts/modes/round_mode.gd"
## TEIEN SENTAI YARDRANGER vs KAIJU: a SmuckoDome mini-game (1 vs All). Design: docs/designs/sentai_kaiju.md.
##
## One match is ONE continuous fight in three phases (nothing resets; the city meter carries through):
##   1 STREET FIGHT  the heroes transform ("FIGHT!!") and brawl the human-size kaiju through the streets: punch
##                   chains end in a LAUNCHER, juggles, a signature SPECIAL per colour (pose, then punch), team
##                   attacks; the kaiju flings heroes with claw and tail sweeps.
##   2 GIANT BATTLE  KYODAIKA (it grows) and GATTAI (the squad combines into DAI-YARDOH, one limb each). Slow,
##                   telegraphed, heavy blows. Beating the giant doesn't win: it falls ...
##   3 FINAL FORM    ... and rises from the city's wreckage, bigger and glowing, with a sweeping breath beam.
##                   GOLD's cannon docks (SUPER GATTAI) and only now can the squad land the FINAL ATTACK.
## The kaiju wins when the city's flattened share reaches CITY_TARGET (any phase). After MATCH_T the city starts
## burning on its own (one building a second) so the match always ends on one of those two conditions.
##
## Wire format: giants and the robot are not entities. The players' own bodies are parked (frozen kinematic)
## inside them, so their snapshots carry the position and each pilot's camera follows its own body. The rest
## is one small state dict at 15 Hz (_c_st), reliable one-offs for captions/effects/sounds (_c_cap, _c_fx, _c_snd),
## and the full list of flattened buildings whenever it changes (_c_flat_all). The city is built in build_static.
## Hit-stop, impact frames, speed lines, camera shake and the FOV punch are client-side only (v3: the camera is never taken
## for a shot any more): they are
## triggered by "hit" / "card" / "shot" effects from the server and never touch physics (view.gd).
##
## Sound (audio/st_*, made by games/sentai/gen_sfx.py): one-off actions go out as reliable _c_snd messages from
## the server (_snd / _snd_ui) so every client hears them; anything a client already draws from the state
## (footsteps, limbs locking on, the saber, the beat, buildings falling) is timed on the client (_play).
## Voices (audio/st_vo_*, made by games/sentai/gen_voices.py with VOICEVOX; credits in audio/CREDITS.txt): each
## hero colour slot has its own voice in both squads (VOICE), the squad's big calls are RED's, then the kaiju's and
## the narrator's lines. Timed ones go through _snd_later.

const META := {
	"id": "sentai",
	"name": "SENTAI vs KAIJU",
	"type": "1 vs All",
	"quick": false,
	"music": "sporty",
	"players": [2, 12],
	"author": "Claude",
	"card": {
		"goal": "Kaiju: flatten the cardboard city. Squad: beat it in the street, as a giant, then in its FINAL FORM, and land the FINAL ATTACK.",
		"how": [
			"Street: {slap} punch (4th hit = LAUNCHER; hold = HEAVY; in the air = DIVE KICK), {grab} blaster, {crouch} dodge roll, {jump} while flying = land on your feet. {use} POSE, then {slap} = your colour's SPECIAL.",
			"It grows giant: everyone {use} on the beat TOGETHER to GATTAI. Legs {move}, arms {slap} punch / {grab} guard (just in time = PARRY), head and cannon {slap} fire. Gauge full: {use} EMBLEM BUSTER.",
			"Hit at the same moment for a FULL BURST. Beat the giant and it rises as its FINAL FORM: SUPER GATTAI, then everyone {use} for the FINAL ATTACK.",
			"Kaiju: {slap} claw, {use} tail sweep / sneeze / breath beam, {jump} body slam.",
		],
		"tip": "Every building DAI-YARDOH steps on counts for the kaiju. Legs, please talk to each other.",
		"team": "1 vs All",
		"score": "Kaiju: flatten 70% of the city. Squad: land the FINAL ATTACK on its FINAL FORM first.",
		"controls": [["{move}", "Move / walk the giant's legs"], ["{slap}", "Punch (hold: HEAVY)"], ["{grab}", "Blaster / guard"],
			["{crouch}", "Dodge roll"], ["{jump}", "Jump / land on your feet"], ["{use}", "POSE, GATTAI, FINAL ATTACK"],
			["{slap}", "Kaiju: claw"], ["{use}", "Kaiju: tail sweep / beam"]],
	},
	# Pre-match SETTINGS (docs/designs/prematch_screen.md 4.2), read with setting(id) on the server. (Who plays the
	# kaiju stays round_mode's fair turns until the shared IT row is wired.)
	"settings": [
		{"use": "level", "label": "CITY", "help": "GENERATED: a new city every match. CLASSIC: the hand-built one. SEED: replay one."},
		{"use": "bots", "label": "FILL SQUAD", "help": "Bots fill the squad up to 6 (1 kaiju + 5 heroes)."},
	],
	"shot_cam": "26,22,34,0,2,0",
	"labs": ["sentai_city", "sentai_foot", "sentai_hits", "sentai_grow", "sentai_combine", "sentai_robot", "sentai_mech", "sentai_final", "sentai_super", "sentai_finish", "sentai_scale", "sentai_net", "sentai_voices", "sentai_procgen", "sentai_seed_net", "sentai_face", "sentai_settings"],
}

const Look = preload("res://games/sentai/look.gd")
const BotBrain = preload("res://scripts/bot_brain.gd")   # per-bot skill (docs/designs/bots.md)
const SentaiUI = preload("res://games/sentai/ui.gd")
const View = preload("res://games/sentai/view.gd")
const Labs = preload("res://games/sentai/labs.gd")
const Interp = preload("res://scripts/interp.gd")
const Audio = preload("res://scripts/audio.gd")
const MusicLib = preload("res://scripts/music.gd")
const Procgen = preload("res://games/sentai/procgen.gd")
const Seeded = preload("res://scripts/procgen/seeded.gd")
const LevelSeed = preload("res://scripts/procgen/level_seed.gd")

# ------------------------------------------------------------------ the match
const MATCH_T := 420.0           # after this the city burns (BURN_EVERY): the match always ends on a win condition
const BURN_EVERY := 0.8          # seconds per building the fires take
const HARD_CAP := 540.0          # (the round machine's clock: never reached in practice; the kaiju if it is)
const CITY_TARGET := 0.7         # share of the city's value flattened = kaiju win
const GROW_TIME := 100.0         # phase 1: the grow meter fills on its own in this long ...
const GROW_PER_CITY := 0.8       # ... plus this much per share of the city flattened
const GROW_ANIM := 3.0
const RISE_T := 5.5              # phase 2 -> 3: it falls, pulls in the wreckage, rises as the FINAL FORM
const GIANT_Y := 6.0             # a parked body sits this high inside its giant (the camera follows it)
const GIANT_SCALE := 5.0
const FINAL_SCALE := 6.5
const FINAL_Y := 8.0
const SMALL_HP := [1050.0, 360.0] # base + per hero in the squad (v3: x1.9, the heroes hit much harder now)
const GIANT_HP := [1300.0, 100.0]   # (v3: nearly flat: DAI-YARDOH hits as hard with 2 pilots as with 5 (the autopilot),
                                   #  so a squad of 2-3 used to win every bot match; sweeps in the design doc)
const FINAL_HP := [1100.0, 90.0]
# (2026-12-06 owner playtest, people on the dedicated server: "the fight took way too long, the kaiju is super
#  tanky". The HP above was tuned on bot-only matches; people land far fewer hits than the bots. Two fixes, both
#  only for the people in a squad, so a squad of bots plays exactly as v3 did:)
const PERSON_W := 0.55           # the HP above is for a squad of bots; each PERSON in the squad counts this much of
                                 # a bot (the kaiju's HP x the squad's mean weight: 5 people = 0.55, 3 people + 2 bots = 0.73)
const TIRE := [[45.0, 12.0], [60.0, 15.0], [55.0, 15.0]]   # per phase (street, giant, final): after this many seconds
                                 # of it the kaiju TIRES: it takes +1x damage per the second number of seconds more,
                                 # times the squad's share of people (no text: a phase just can't grind on)

# ------------------------------------------------------------------ street fight
const PUNCH := [4.0, 5.0, 6.0]   # the chain's first three hits; the fourth is the LAUNCHER
const LAUNCH_DMG := 9.0
const LAUNCH_UP := 9.5
const JUGGLE_DMG := 5.0
const CHAIN_T := 1.3             # a chain breaks if you don't land the next hit within this
const AIR_T := 1.4               # a launched kaiju counts as airborne (juggles) this long after each pop
const PUNCH_CD := 0.3
const POSE_CD := 4.0
const POSE_FREEZE := 0.6
const SPECIAL_ARM := 4.0         # a pose arms your SPECIAL for this long (your next {slap})
const MAX_AFTER := 1.8           # pose this soon after a chain / launcher: the special is MAX
const SP_DMG := 13.0
const SP_MAX := 1.6
const TEAM_T := 0.8              # 3+ different heroes connect within this (or 2 specials within SP_TEAM_T) ...
const SP_TEAM_T := 1.5
const TEAM_CD := 10.0            # ... = RAINBOW BURST (team attack), once per this
const TEAM_DMG := 18.0
const TEAM_POSE_DMG := 10.0
const SWIPE_CD := 0.6
const SWEEP_CD := 3.0
const SWEEP_WIND := 0.35
## Each colour slot's special (the second squad's colours do the same move under their own name).
const SPECIALS := ["KICK", "SPLASH", "THUNDER", "CYCLONE", "HEART ARROW", "BUSTER"]
# v3 moveset (owner 2026-12-05: "needs more attacks; way too hard with just punches since the kaiju can launch us")
const HEAVY_T := 0.3             # hold {slap} this long and it charges a HEAVY (let go to swing; the jab still came out)
const HEAVY_FULL := 1.0          # held this long: full charge
const HEAVY_DMG := [11.0, 24.0]  # damage at the least / the full charge
const HEAVY_CD := 0.6
const BLAST_CD := 0.38           # {grab} HERO BLASTER: hold to keep firing where you aim
const BLAST_DMG := 2.6
const BLAST_R := 16.0
const ROLL_T := 0.3              # {crouch} DODGE ROLL: a dash with invulnerability
const ROLL_SPEED := 10.5
const ROLL_CD := 0.75
const ROLL_INV := 0.42
const DIVE_T := 0.55             # {slap} in the air: DIVE KICK down where you aim
const DIVE_DMG := 9.0
const TECH_AFTER := 0.12         # flung: {jump} after this long = UKEMI (you flip upright, air control back)
const TECH_INV := 0.6
const WAKE_INV := 0.7            # up again after a fling: this long the kaiju can't fling you again
const FOOT_MASK := ~(2 | 4 | 8 | 256)   # the body's own grab / slap / use / crouch are off: the mode reads those buttons
## What a hero on foot is doing (synced "mv" kind) -> [Kenney animation each screen plays, seconds shown].
const MV_ANIM := {1: ["attack-melee-right", 0.3], 2: ["attack-melee-right", 0.3], 3: ["attack-kick-right", 0.36], 4: ["attack-swing", 0.45],
	5: ["crouch", 9.0], 6: ["attack-swing", 0.45], 7: ["interact-right", 0.3], 8: ["crouch", 0.34], 9: ["attack-kick-right", 0.6],
	10: ["jump", 0.35], 11: ["attack-kick-right", 0.5], 12: ["emote-yes", 0.6]}

# ------------------------------------------------------------------ combine and robot
const BEAT := 1.5                # the sync ring's period
const SYNC_WIN := 1.0            # everyone's press within this (s) = in sync ...
const SYNC_WIN_LATE := 2.0       # ... this after SYNC_LOOSEN s of trying
const SYNC_LOOSEN := 12.0
const SYNC_FORCE := 20.0         # the producer gives up: combine anyway
const ASSEMBLE_T := 3.0
const SUPER_T := 3.0             # SUPER GATTAI: GOLD's cannon flies in and docks
const COMBINE_CD := 10.0         # after the robot falls apart
const ROBOT_HP := 220.0
const ROBOT_SPEED := 3.4
const ROBOT_ACCEL := 6.0         # m/s per second: it gets going (and stops) like something that weighs 2000 t
const ROBOT_TURN := 1.6          # rad/s at full turn ...
const ROBOT_TURN_ACC := 4.5      # ... reached this fast (rad/s per second)
const TRIP_T := 0.6
const TRIP_STAGGER := 1.5
const ARM_CD := 0.95
const ARM_WIND := 0.42           # an arm punch winds back this long (look.gd PUNCH_WIND draws the same) ...
const ARM_LAND := 0.54           # ... and lands once the fist is all the way out (the hit-stop then holds it there)
const ARM_LUNGE := 1.1           # a landing punch steps the robot this far in
const ARM_REACH := 8.5
const ARM_DMG := 7.0
const PARRY_T := 0.35            # {grab} block pressed this soon before a blow lands: a PARRY (no damage, the kaiju reels)
const BLOCK_CUT := 0.4           # each blocking arm takes this share off a blow from the front
const GAUGE_PER_DMG := 1.0 / 70.0   # the robot's damage fills the EMBLEM gauge; full: any pilot's {use} fires the EMBLEM BUSTER
const BUST_WIND := 0.9           # the emblem charges (arms flung wide) ...
const BUST_T := 1.1              # ... then the beam pours out of the chest this long
const BUST_DMG := 30.0
const BUST_R := 34.0
const DOUBLE_T := 0.45
const DOUBLE_DMG := 10.0
const BEAM_CD := 2.2
const BEAM_DMG := 5.0
const CANNON_CD := 1.4
const CANNON_DMG := 3.0
const SUPER_CANNON := 1.8        # the cannon's damage after SUPER GATTAI
const SUPER_POW := 1.4           # the arms' and the visor beam's after SUPER GATTAI
const BURST_T := 1.0             # pilots acting within this of each other ...
const BURST_CD := 8.0            # ... = FULL BURST (a named bigger move), once per this
const BURST_DMG := 16.0

# ------------------------------------------------------------------ giant kaiju
const GIANT_SPEED := 3.6
const WADE_T := 1.7              # a walking giant knocks the buildings at its feet once per this (1 hp each)
const CLAW_CD := 1.6
const CLAW_WIND := 0.55
const CLAW_DMG := 7.0
const SNEEZE_CD := 13.0
const SNEEZE_WIND := 1.1
const SNEEZE_DMG := 13.0
const SLAM_CD := 6.5
const SLAM_WIND := 0.9
const SLAM_DMG := 8.0
const FINAL_POW := 1.35          # the final form hits this much harder
const BEAM_SWEEP_CD := 13.0      # the final form's sweeping breath beam
const BEAM_SWEEP_WIND := 1.3
const BEAM_SWEEP_T := 2.0
const BEAM_SWEEP_ARC := 1.1      # radians each side of where it faces
const BEAM_SWEEP_R := 28.0
const BEAM_SWEEP_DPS := 9.0
const DOWN_T := 8.0
const FINISH_MAJORITY_AT := 4.0  # seconds into the down window: a majority of the pilots is enough
const FINISH_ANIM := 3.6         # the FINAL ATTACK's TV sequence (cut-in, slow slash, freeze frame), then the boom;
                                 # st_vo_final (3.4 s) ends just before it
const FILL_TO := 6               # filler bots make up a full squad (1 kaiju + 5 heroes)
const FILLER_NAMES := ["Suit Actor", "Boom Mic", "Key Grip", "Stunt Double", "Extra #2", "Gaffer", "Script Girl", "Pyro Guy", "Cue Cards", "Craft Services", "Clapper", "Wire Guy"]

const SLOTS := ["head", "arm_r", "arm_l", "leg_r", "leg_l", "cannon"]
const SLOT_NAMES := {"head": "HEAD", "arm_r": "RIGHT ARM", "arm_l": "LEFT ARM", "leg_r": "RIGHT LEG", "leg_l": "LEFT LEG", "cannon": "CANNON"}
const PAL := [
	[Color(0.92, 0.12, 0.1), Color(0.12, 0.35, 0.95), Color(1.0, 0.82, 0.08), Color(0.1, 0.72, 0.25), Color(1.0, 0.45, 0.75), Color(0.95, 0.75, 0.25)],
	[Color(0.12, 0.12, 0.14), Color(0.95, 0.95, 0.97), Color(1.0, 0.5, 0.1), Color(0.55, 0.2, 0.85), Color(0.7, 0.72, 0.78), Color(0.95, 0.75, 0.25)],
]
const COLOR_NAMES := [["RED", "BLUE", "YELLOW", "GREEN", "PINK", "GOLD"], ["BLACK", "WHITE", "ORANGE", "PURPLE", "SILVER", "GOLD"]]
## Each colour slot's voice, the same in both squads (BLACK speaks like RED): st_vo_<voice>_kiai / _yatta / _nani.
## red 青山龍星 熱血 (also every big squad call), blue 白上虎太郎, yellow 九州そら, green 冥鳴ひまり, pink 四国めたん,
## gold 青山龍星 不機嫌. Roll calls and specials are per colour: st_vo_call_<colour>, st_vo_sp_<colour>.
## Kaiju 玄野武宏, narrator 麒ヶ島宗麟.
const VOICE := ["red", "blue", "yellow", "green", "pink", "gold"]
const ROLL_CALL_P := 0.35        # a pose shouts the hero's roll call (else a kiai); always on their first pose
const KAIJU := [   # name, skin, belly, spikes
	["MOWGARON", Color(0.3, 0.55, 0.22), Color(0.75, 0.8, 0.45), Color(0.9, 0.85, 0.3)],
	["BINBORAGON", Color(0.35, 0.38, 0.45), Color(0.6, 0.62, 0.6), Color(0.2, 0.6, 0.3)],
	["SPRINKLOID", Color(0.2, 0.45, 0.65), Color(0.6, 0.85, 0.95), Color(0.95, 0.95, 1.0)],
	["GNOMEGUL", Color(0.75, 0.25, 0.2), Color(0.95, 0.8, 0.6), Color(0.25, 0.4, 0.85)],
	["HOSEDRA", Color(0.2, 0.6, 0.35), Color(0.9, 0.9, 0.5), Color(0.95, 0.5, 0.1)],
	["GRILLGANTUA", Color(0.25, 0.22, 0.2), Color(0.85, 0.45, 0.2), Color(0.95, 0.25, 0.1)],
]
## Kaiju states: 0 human size (phase 1), 1 growing, 2 giant (form 1: phase 2, form 2: phase 3), 3 on its knees
## (final form only: the FINAL ATTACK window), 4 defeated, 5 falling and rising as the final form.
## Wind-ups (k.wind): 1 claw, 2 sneeze, 3 body slam, 4 sweeping beam, 5 tail sweep.

# ------------------------------------------------------------------ the level
const FLOOR_HALF := 40.0
const CITY_HALF := 30.0
const BLOCK := 12.0
const KAIJU_SPAWN := Vector3(0, 1, -26)   # (the classic city's; a generated city turns it: procgen.gd spawn_at)
const ALLEY := 1.2             # the narrowest gap between a block's buildings (a body is 0.76 m wide)
const PLAZA := Vector3(0, 1, 0)

var city: Array = []   # [{p, s, v, hp, up, node, body, rubble}] (every peer, from build_static / _c_seed)
var city_total := 0.0

# The procedural city (procgen.gd; design doc "Procedural city"). The host picks `level_seed` and sends it (_c_seed);
# every peer builds the same city from it. Seed 0 = the classic city.
const SEED_PREFIX := "sentai"
const PROCGEN_LABS := ["sentai_procgen", "sentai_seed_net"]
var level_seed := -1          # -1 until known (a client waits for _c_seed)
var layout := {}              # procgen.gd generate(level_seed)
var layout_hash := ""         # what was generated (sentai_seed_net compares peers)
var built_hash := ""          # what was built (the colliders)
var sky_mats: Array = []   # the painted backdrop's materials (the view repaints them per phase)

# ------------------------------------------------------------------ server state
var K := {}            # kaiju pid -> state (setup_round)
var SQ: Array = []     # squads (see _new_squad)
var HR := {}           # hero pid -> state (see _new_hero)
var _prev := {}        # pid -> last buttons
var _now := 0.0        # seconds into the match's play
var _flat := 0.0       # city value flattened
var _flat_list: Array = []
var _send_t := 0.0
var _fill: Array = []  # filler bot pids
var _lab_host_bot := false
var _ending := -1.0    # > 0: the match ends when it runs out (the explosion plays first)
var _end_ids: Array = []
var _burn_t := 0.0
var _burning := false
var _pend: Array = []  # [seconds left, Callable]: wind-ups that land later (server)

# stats (awards)
var dealt := {}
var poses := {}
var collateral := {}
var smashed := {}
var trips := {}
var finishers := {}
var combos := {}
var specials := {}
var flung := {}

# ------------------------------------------------------------------ client
var _cl := {}
var view = null        # view.gd: everything drawn (models, effects, camera, UI); not on a dedicated server
var lab_c := {}        # (net lab, client side) what the client saw
var snd_n := {}        # event -> times this peer played it (labs count these: Audio is silent there)
var labs = null        # labs.gd (Net.lab sentai_*)


func _init() -> void:
	round_time = HARD_CAP
	cam_dist = 9.0
	cam_pitch = -25.0
	spawn_center = PLAZA
	countdown_freeze = true
	quiet_go = true   # (the round machine's "GO!" banner stacked on our own FIGHT!! title card)


func pname_of(pid: int) -> String:
	var p = game.players_by_peer.get(pid) if game != null else null
	if p != null and is_instance_valid(p) and not Net.players.has(pid):
		return str(p.pname)
	return super(pid)


## One match = one fight: there is no second round (the kaiju rotates between matches).
func _match_decided() -> bool:
	return true


func round_banner() -> String:
	return "TEIEN SENTAI YARDRANGER"


func _round_result_text() -> String:
	if _last_winners.is_empty():
		return "Nobody wins"
	return "THE KAIJU WINS!" if is_it(_last_winners[0]) else "THE SQUAD WINS!"


## The clock (HARD_CAP) is a backstop only: the city has been burning since MATCH_T, so the kaiju has it.
func timeout_winners() -> Array:
	return it_ids()


func hud() -> Dictionary:
	var d := super.hud()
	d["lines"] = ["IT: " + _names(_its)] if not _its.is_empty() else []
	if phase == "play":
		d["timer"] = maxf(0.0, MATCH_T - _now)
	if phase == "countdown":
		d["center"] = "%d" % ceili(_phase_t)
	return d


# ================================================================== the level (every peer)

func build_static() -> void:
	# The TV studio stage and the city's base board.
	Build.box(self, Vector3(FLOOR_HALF * 2 + 20, 1, FLOOR_HALF * 2 + 20), Vector3(0, -0.5, 0), Color(0.18, 0.18, 0.2))
	Build.box(self, Vector3(CITY_HALF * 2 + 6, 0.06, CITY_HALF * 2 + 6), Vector3(0, 0.03, 0), Color(0.42, 0.42, 0.45), Vector3.ZERO, false)
	# The city: on the server now, on a client when the server says which seed (_c_seed).
	if game == null or game.is_server:
		_build_city(LevelSeed.pick(game, SEED_PREFIX, {"classic_labs": "sentai_", "seeded_labs": PROCGEN_LABS}))
		LevelSeed.send_all(self, level_seed)   # (not labs' stand-ins)
	_backdrop()
	wall_in(Vector3(-FLOOR_HALF, -1, -FLOOR_HALF), Vector3(FLOOR_HALF, 30, FLOOR_HALF))


## The sidewalk squares, parks, car parks, SMUCKO TOWER and every building, from the seed (procgen.gd; 0 = the
## classic city). Every peer, once. Buildings come out in the layout's order: `city` indices match on every peer.
func _build_city(s: int) -> void:
	if level_seed >= 0:
		return
	level_seed = s
	layout = Procgen.generate(s)
	var bld: Array = layout.bld
	var n := 0
	for bi in layout.blocks.size():
		var blk: Dictionary = layout.blocks[bi]
		var c := Procgen.block_center(blk.b)
		# Sidewalk squares under each block (painted card).
		Build.box(self, Vector3(BLOCK - 3.2, 0.12, BLOCK - 3.2), c + Vector3(0, 0.06, 0), Color(0.62, 0.62, 0.6), Vector3.ZERO, false)
		match str(blk.t):
			"plaza":
				_plaza(c)
			"park":
				_park_block(c)
			"parking":
				_lot_block(c, bool(blk.get("lot", false)))
		while n < bld.size() and int(bld[n].blk) == bi:
			var e: Dictionary = bld[n]
			_building(e.at, e.s, e.tint, int(e.hp))
			if str(e.kind) == "tower" and not Net.dedicated:
				Build.paint(self, "SMUCKO TOWER", c + Vector3(0, 0.15, 3.9), 64, Color(1, 1, 1))
			n += 1
	layout_hash = str(layout.hash)
	var built: Array = []
	for b in city:
		built.append([(b.body as StaticBody3D).position, ((b.body as StaticBody3D).get_child(0).shape as BoxShape3D).size])
	built_hash = Seeded.layout_hash(built)
	Net.log_line("SENTAI city %d (%s%s): layout %s built %s" % [s, "classic" if s == 0 else "generated", ", fell back to classic" if bool(layout.fallback) else "",
		layout_hash.substr(0, 8), built_hash.substr(0, 8)])
	for i in _cl_flat:   # (a client: flattened buildings the server listed before the seed came)
		if int(i) < city.size():
			_show_building(int(i), false, false)


@rpc("authority", "call_remote", "reliable")
func _c_seed(s: int) -> void:
	_build_city(s)


## The practice round and a restart build the same city again (game.replay_level "sentai:N").
func level_key() -> String:
	return LevelSeed.level_key(SEED_PREFIX, level_seed)


## "City 482913" (--level-seed=482913 or --sentai-seed=482913 builds it again) or "Classic city".
func city_name() -> String:
	return LevelSeed.label(level_seed, "City")


func on_player_spawned(p) -> void:
	super(p)
	if Net.players.has(p.peer_id):
		LevelSeed.send(self, p.peer_id, level_seed)   # late joiners build the same city (a second copy is ignored)
		if _repick and Net.players.keys().all(func(q): return game.players_by_peer.has(q)):
			_repick_kaiju()


## The kaiju is picked again with everyone's body in the match (see server_start). Before the first play tick
## only: the pre-game, and a person who joins during it, can still change who it is; the fight itself can't.
var _repick := false
var repicks := 0   # (labs)
var kept := 0      # (labs) roster changes that kept the kaiju
var _picked_from: Array = []
func _repick_kaiju() -> void:
	if phase != "countdown" or round_n != 1 or format() != "1 vs All" or players().is_empty():
		return
	var here := everyone()
	here.sort()
	# The pre-match screen's AWAY rule (round_mode _pick_its: AWAY people last): a kaiju who turned out AWAY at
	# the start is drawn again while anyone here isn't AWAY.
	var away_kaiju := _its.any(func(q): return is_away(q)) and not here.all(func(q): return is_away(q))
	if here == _picked_from and not away_kaiju:
		return   # (nobody new since the last pick)
	# Once picked with the people here, the kaiju stays theirs: a non-kaiju who leaves or joins during the
	# pre-match only re-deals the heroes (v0.25.2 review: everyone saw "IT: Dave" all pre-game, then GO named
	# someone else). A new draw only when a kaiju left or went AWAY, or the count changes (2 from TWO_ITS_FROM).
	var keep := not _picked_from.is_empty() and not _its.is_empty() and _its.all(func(q): return here.has(q)) \
		and _its.size() == (2 if here.size() >= TWO_ITS_FROM else 1) and not away_kaiju
	_picked_from = here
	var was := _names(_its)
	if not keep:
		for pid in _its:   # the first pick's turn didn't happen
			var key := _it_key(pid)
			it_turns[key] = maxi(0, int(it_turns.get(key, 0)) - 1)
			_was_it.erase(pid)
		_pick_its()
		repicks += 1
	else:
		kept += 1
	var i := 0
	for p in players():
		respawn(p, round_spawn(p.peer_id, i) + Vector3.UP * 0.5)
		i += 1
	_quiet_setup = true
	setup_round(round_n)
	_quiet_setup = false
	_bench_tick()
	Net.log_line("SENTAI kaiju: %s (%d heroes)" % [_names(_its), crowd_ids().size()])
	if _names(_its) != was and not _its.is_empty():
		game.announce(round_banner() + "   IT: " + _names(_its), true)   # (the same banner, now with the right kaiju)


func on_spectator_joined(pid: int) -> void:
	LevelSeed.send(self, pid, level_seed)


## The how-to-play card (Tab), with the city's number small in its corner chip (no line on the screen).
func tab_card() -> Dictionary:
	if level_seed < 0:
		return {}
	var c: Dictionary = (META.card as Dictionary).duplicate(true)
	c["id"] = "sentai:%d" % level_seed
	c["title"] = title if title != "" else str(META.name)
	c["team"] = "%s  ·  %s" % [str(META.card.team), city_name()]
	return c


func _building(at: Vector3, s: Vector3, tint: Color, hp: int) -> void:
	var i := city.size()
	var body := StaticBody3D.new()
	var cs := CollisionShape3D.new()
	var sh := BoxShape3D.new()
	sh.size = s
	cs.shape = sh
	body.add_child(cs)
	body.position = at + Vector3(0, s.y * 0.5, 0)
	add_child(body)
	var node: Node3D = null
	var rubble: Node3D = null
	if not Net.dedicated:
		node = Node3D.new()
		node.position = at
		add_child(node)
		var mi := MeshInstance3D.new()
		var bm := BoxMesh.new()
		bm.size = s
		mi.mesh = bm
		mi.position.y = s.y * 0.5
		mi.material_override = Look.building_mat(tint)
		Build.ink(mi, maxf(s.x, s.z), s * 0.5)
		node.add_child(mi)
		Look.part(node, Look.boxm(Vector3(s.x + 0.2, 0.18, s.z + 0.2)), Vector3(0, s.y + 0.09, 0), tint.darkened(0.25))
		if s.y > 5.0:   # a water tank / antenna on the tall ones
			Look.part(node, Look.cylm(0.35, 0.35, 0.7), Vector3(s.x * 0.2, s.y + 0.5, 0), Color(0.55, 0.4, 0.3))
		rubble = Node3D.new()
		rubble.position = at
		rubble.visible = false
		add_child(rubble)
		Look.part(rubble, Look.boxm(Vector3(s.x * 1.15, 0.28, s.z * 1.1)), Vector3(0, 0.14, 0), tint.darkened(0.15), Vector3.ONE, Vector3(0, 12, 3))
		Look.part(rubble, Look.boxm(Vector3(s.x * 0.7, 0.2, s.z * 0.5)), Vector3(0.3, 0.38, -0.2), tint, Vector3.ONE, Vector3(8, -20, -6))
		Look.part(rubble, Look.boxm(Vector3(0.6, 0.5, 0.4)), Vector3(-s.x * 0.3, 0.3, s.z * 0.3), tint.darkened(0.3), Vector3.ONE, Vector3(20, 30, 10))
	var v := s.y * (s.x * s.z) / 10.0
	city.append({"p": at, "s": s, "v": v, "hp": hp, "hp0": hp, "up": true, "node": node, "body": body, "rubble": rubble})
	city_total += v


func _plaza(c: Vector3) -> void:
	if Net.dedicated:
		return
	Look.part(self, Look.cylm(2.2, 2.4, 0.3), c + Vector3(0, 0.2, 0), Color(0.75, 0.75, 0.72))
	Look.part(self, Look.cylm(1.8, 1.8, 0.05), c + Vector3(0, 0.37, 0), Color(0.35, 0.65, 0.9))
	# (worn white road paint, not the call-out's yellow: on the 2026-12-05 PC run "YARDRANGER HQ" under the
	# players read as a faint ghost of the big YARDRANGER!! call-out)
	Build.paint(self, "YARDRANGER HQ", c + Vector3(0, 0.15, 4.0), 56, Color(0.92, 0.92, 0.88, 0.55))


func _park_block(c: Vector3) -> void:
	if Net.dedicated:
		return
	Look.part(self, Look.boxm(Vector3(BLOCK - 3.6, 0.14, BLOCK - 3.6)), c + Vector3(0, 0.13, 0), Color(0.35, 0.65, 0.3))
	for k in 5:
		var at := c + Vector3(sin(k * 2.4) * 3.0, 0, cos(k * 1.7) * 3.0)
		Look.part(self, Look.cylm(0.12, 0.15, 1.0), at + Vector3(0, 0.6, 0), Color(0.45, 0.3, 0.2))
		Look.part(self, Look.sph(0.8), at + Vector3(0, 1.5, 0), Color(0.25, 0.55, 0.25))


## A car park: tarmac and painted bays (the attendant's booth is a building in the layout).
func _lot_block(c: Vector3, along_x: bool) -> void:
	if Net.dedicated:
		return
	Look.part(self, Look.boxm(Vector3(BLOCK - 3.6, 0.14, BLOCK - 3.6)), c + Vector3(0, 0.13, 0), Color(0.3, 0.3, 0.33))
	for row in [-1, 1]:
		for k in 6:
			var u := -3.4 + k * 1.36
			var line := Vector3(0.08, 0.02, 2.4) if along_x else Vector3(2.4, 0.02, 0.08)
			var at := Vector3(u, 0.21, row * 2.2) if along_x else Vector3(row * 2.2, 0.21, u)
			Look.part(self, Look.boxm(line), c + at, Color(0.92, 0.92, 0.88))


## The painted backdrop behind the set: sky, mountains, a sun. Cardboard, of course.
func _backdrop() -> void:
	if Net.dedicated:
		return
	var z := -FLOOR_HALF - 6.0
	sky_mats.clear()
	_sky_part(Look.boxm(Vector3(130, 40, 0.4)), Vector3(0, 18, z))
	for k in 7:
		var w := 22.0 + (k % 3) * 6.0
		Look.part(self, Look.boxm(Vector3(w, w, 0.3)), Vector3(-54 + k * 18, 2.0, z + 0.5), Color(0.35, 0.45, 0.55).lightened(0.05 * (k % 3)), Vector3.ONE, Vector3(0, 0, 45))
	for side in [-1, 1]:   # the side flats: more painted sky and hills, so no camera sees past the set
		_sky_part(Look.boxm(Vector3(0.4, 40, 110)), Vector3(side * (FLOOR_HALF + 7), 18, 4))
		for k in 5:
			var w := 18.0 + (k % 2) * 7.0
			Look.part(self, Look.boxm(Vector3(0.3, w, w)), Vector3(side * (FLOOR_HALF + 6.5), 1.0, -40 + k * 20), Color(0.38, 0.5, 0.42).lightened(0.06 * (k % 2)), Vector3.ONE, Vector3(45, 0, 0))
	Look.part(self, Look.cylm(5, 5, 0.3), Vector3(26, 24, z + 0.6), Color(1.0, 0.6, 0.25), Vector3.ONE, Vector3(90, 0, 0), 0.6)
	for side in [-1, 1]:   # studio light rigs
		Look.part(self, Look.boxm(Vector3(0.4, 14, 0.4)), Vector3(side * (FLOOR_HALF + 2), 7, -FLOOR_HALF + 4), Color(0.15, 0.15, 0.15))
		Look.part(self, Look.boxm(Vector3(1.6, 1.0, 1.0)), Vector3(side * (FLOOR_HALF + 2), 14.2, -FLOOR_HALF + 4), Color(0.2, 0.2, 0.2))


## A building's hit points from its height (procgen.gd bhp; a generated city adds a footprint bonus: city[i].hp0).
func _bhp(h: float) -> int:
	return Procgen.bhp(h)


## Footprint distance from a point to building i (0 inside).
func _bdist(i: int, at: Vector3) -> float:
	var b: Dictionary = city[i]
	var p: Vector3 = b.p
	var s: Vector3 = b.s
	var dx := maxf(0.0, absf(at.x - p.x) - s.x * 0.5)
	var dz := maxf(0.0, absf(at.z - p.z) - s.z * 0.5)
	return Vector2(dx, dz).length()


## Shows building i standing or flattened (every peer).
func _show_building(i: int, up: bool, anim := true) -> void:
	var b: Dictionary = city[i]
	b.up = up
	(b.body as StaticBody3D).collision_layer = 1 if up else 0
	(b.body as StaticBody3D).collision_mask = 1 if up else 0
	if b.node == null:
		return
	var node: Node3D = b.node
	var rub: Node3D = b.rubble
	if up:
		node.visible = true
		node.scale = Vector3.ONE
		rub.visible = false
		return
	rub.visible = true
	if anim and node.visible and is_inside_tree():
		var tw := node.create_tween()
		tw.tween_property(node, "scale", Vector3(1.15, 0.05, 1.15), 0.35).set_ease(Tween.EASE_IN)
		tw.tween_callback(func(): node.visible = false)
		var hgt := float((b.s as Vector3).y)
		_play("st_collapse", (b.p as Vector3) + Vector3.UP * 0.5, clampf(0.8 + hgt * 0.12, 0.8, 1.7), clampf(1.2 - hgt * 0.05, 0.85, 1.2))
		var fx := preload("res://scripts/fx.gd")
		fx.spawn(self, "poof", (b.p as Vector3) + Vector3.UP * 0.8, 1.6 + float((b.s as Vector3).y) * 0.2)
	else:
		node.visible = false


## A piece of painted sky with its own material (the view repaints the sky per phase: day, sunset, red night).
func _sky_part(mesh: Mesh, at: Vector3) -> void:
	var mi := Look.part(self, mesh, at, Color(0.55, 0.78, 0.95))
	var m := StandardMaterial3D.new()
	m.albedo_color = Color(0.55, 0.78, 0.95)
	m.roughness = 0.9
	mi.material_override = m
	sky_mats.append(m)


# ================================================================== round machine hooks (server)

func server_start() -> void:
	if Net.lab.begins_with("sentai_"):
		labs = Labs.new(self)
		_lab_host_bot = true
		match Net.lab:
			"sentai_procgen":
				labs.procgen_sweep()   # (nothing built, no match: prints the LAB line and quits)
				return
			"sentai_seed_net":
				_fill_to(FILL_TO)   # (a match runs, the bots idle; a client joins, then a late one: labs.seed_net_host)
			"sentai_scale":
				_fill_to(12)
			"sentai_face":
				_fill_to(9)   # 2 kaiju (8 bodies at the pick, the host spawns after): one driven like a person, one by its bot (labs.gd _face)
			"sentai_voices":
				_fill_to(14)   # 2 kaiju + two full squads of 6: every colour slot in both squads
			"sentai_net":
				_fill_to(FILL_TO)
				labs.net_wait = true
				return   # the match starts when the --join client is in (server_tick)
			_:
				_fill_to(lab_fill())   # (--sentai-fill=N: a smaller squad, for the balance sweeps)
		if Net.lab.begins_with("sentai_shot") and Net.lab != "sentai_shot_kaiju":
			it_turns[_it_key(1)] = 9   # (screenshots: the host plays a hero)
	elif preload("res://scripts/bots.gd").fill_ok() or (Net.lab.begins_with("prematch_sentai") and preload("res://scripts/bots.gd").on()):
		_fill_to(FILL_TO)   # (a real game with BOTS ON, a bots_ lab, or a prematch_sentai_* lab with bots on: scripts/bots.gd)
	super.server_start()
	# The round machine picked the kaiju just now, before game.gd spawned the people's bodies (server_load_mode
	# spawns them after server_start): it could only pick a filler bot, or nobody with BOTS OFF, and with no
	# kaiju the match ended at once (owner playtest 2026-12-06: "the game ended immediately"; practice only
	# worked because its restart picked again with everyone there). Pick again once the people are in.
	_repick = not Net.lab.begins_with("sentai_")   # (the sentai_ labs set their roles up around the old order)
	if Net.lab == "sentai_shot_kaiju":   # (screenshot: the host is the kaiju, walking like a person drives it)
		it_turns[_it_key(1)] = 0
		for pid in _fill:
			it_turns[_it_key(pid)] = 9
		_repick = true


## (labs) how many players the bots fill up to: --sentai-fill=N (3 = 2 heroes ... 6 = the normal 5), else FILL_TO.
static func lab_fill() -> int:
	for a in OS.get_cmdline_user_args():
		if str(a).begins_with("--sentai-fill="):
			return clampi(int(str(a).split("=")[1]), 2, 12)
	return FILL_TO


func server_tick(dt: float) -> void:
	if _repick:   # (the first play tick: someone never spawned, a spectator in Net.players say: pick with who's here)
		_repick_kaiju()
		_repick = false   # (the round machine ticks from here on: this pick is the match's)
	if labs != null and labs.net_wait:
		for pid in Net.players:
			if pid != 1 and game.players_by_peer.has(pid):
				labs.net_wait = false
				for q in [1, pid]:
					it_turns[_it_key(q)] = 9   # (the bots take the kaiju: the client plays a hero)
				super.server_start()
		return
	_later_tick(dt)
	super.server_tick(dt)
	if phase == "countdown":
		_assign_late()
	if labs != null:
		labs.server_after(dt)


## Filler bots (TV crew) so a small lobby still gets a full squad. Not network peers.
func _fill_to(n: int) -> void:
	var have: int = game.players_by_peer.size()
	for pid in Net.players:
		if not game.players_by_peer.has(pid):
			have += 1   # (a person whose body isn't spawned yet: the host at server_start)
	while have > n and not _fill.is_empty():
		var pid: int = _fill.pop_back()
		var b = game.players_by_peer.get(pid)
		game.inputs.erase(pid)
		if b != null and is_instance_valid(b):
			game.despawn(b.eid)
		have -= 1
	while have < n:
		var pid := 940
		while game.players_by_peer.has(pid) or _fill.has(pid):
			pid += 1
		var k := pid - 940
		game.spawn("player", PLAZA + Vector3(k * 1.5 - 4.0, 0.5, 6.0), {"peer": pid, "name": FILLER_NAMES[k % FILLER_NAMES.size()],
			"color": Color.from_hsv(fmod(k * 0.23 + 0.05, 1.0), 0.5, 0.85)})
		_fill.append(pid)
		have += 1


## The kaiju start at the north edge of town (phase 1's district); the squad at HQ in the middle.
func round_spawn(pid: int, i: int) -> Vector3:
	if is_it(pid):
		var k := it_ids().find(pid)
		if Net.lab.begins_with("sentai_shot"):
			return Vector3(0, 1, -7.5)   # (screenshots: the fight starts right by HQ)
		return Procgen.spawn_at(layout, k, it_ids().size()) if not layout.is_empty() else KAIJU_SPAWN
	var a := TAU * i / 12.0
	return PLAZA + Vector3(cos(a) * 3.2, 0, -4.0 + sin(a) * 2.0)


var _quiet_setup := false
func setup_round(_n: int) -> void:
	_release_all()
	K.clear()
	SQ.clear()
	HR.clear()
	_prev.clear()
	_pend.clear()
	_now = 0.0
	_ending = -1.0
	_end_ids = []
	_flat = 0.0
	_flat_list.clear()
	_burn_t = 0.0
	_burning = false
	for i in city.size():
		city[i].hp = int(city[i].hp0)
		city[i].erase("crush_t")
		_show_building(i, true, false)
	_fx_all("_c_flat_all", [[]])
	if not _quiet_setup:
		_snd_ui("st_vo_title", 0.9)   # the narrator over the countdown: "TEIEN SENTAI... YARDRANGER!!"
	var its := it_ids()
	var heroes: Array = crowd_ids()
	heroes.sort()
	var nsq := maxi(1, its.size())
	for k in nsq:
		SQ.append(_new_squad())
	for i in heroes.size():
		SQ[i % nsq].ids.append(heroes[i])
	for k in nsq:
		var ids: Array = SQ[k].ids
		for j in ids.size():
			HR[ids[j]] = _new_hero(k, mini(j, 5))
	_lab_people.clear()
	if Net.lab.begins_with("sentai_"):   # (balance sweeps: --sentai-people=N heroes count as people, --sentai-dmg=X)
		for a in OS.get_cmdline_user_args():
			if str(a).begins_with("--sentai-dmg="):
				_lab_dmg = float(str(a).split("=")[1])
			elif str(a).begins_with("--sentai-people="):
				var want := int(str(a).split("=")[1])
				for pid in heroes:
					if _lab_people.size() < want and _fill.has(pid):
						_lab_people[pid] = true
	var base := randi() % KAIJU.size()
	for j in its.size():
		var n: int = SQ[mini(j, nsq - 1)].ids.size()
		var hp: float = (SMALL_HP[0] + SMALL_HP[1] * n) * _squad_w(mini(j, nsq - 1))
		K[its[j]] = {"st": 0, "t": 0.0, "hp": hp, "hpmax": hp, "form": 0, "grow": 0.0, "pos": Vector3.ZERO, "yaw": 0.0,
			"cd": [0.0, 0.0, 0.0], "sq": mini(j, nsq - 1), "nm": (base + j * 3) % KAIJU.size(), "n": n, "sw": 0, "br": 0, "sl": 0,
			"by_hp": false, "fin": 0, "wind": 0, "wind_t": 0.0, "wind_len": 1.0, "beam_t": -1.0, "beam_a": 0.0, "beam_n": 0,
			"air": 0.0, "jn": 0, "launch_cd": 0.0, "mood": randf_range(0.45, 0.85), "pt": 0.0}
	if labs != null:
		labs.setup()


func _new_hero(k: int, ci: int) -> Dictionary:
	return {"sq": k, "ci": ci, "pose_cd": 0.0, "pose_t": 0.0, "cd": 0.0, "sp": 0.0, "sp_max": false, "chain": 0, "chain_t": -9.0,
		"combo_t": -9.0, "hit_t": -9.0, "sp_t": -9.0, "hold": -1.0, "mv": 0, "mv_n": 0, "inv": 0.0, "roll_t": 0.0, "roll_cd": 0.0,
		"roll_d": Vector3.ZERO, "dive_t": 0.0, "blast_cd": 0.0, "ko_t": 0.0, "flung": false, "face_t": 0.0, "heavy_cd": 0.0}


## Someone in the match with no role (their body spawned after setup_round: the host at the very start, a
## joiner during the countdown) joins the smallest squad with the next free colour.
func _assign_late() -> void:
	if SQ.is_empty():
		return
	for pid in everyone():
		if K.has(pid) or HR.has(pid) or is_it(pid):
			continue
		var k := 0
		for j in SQ.size():
			if SQ[j].ids.size() < SQ[k].ids.size():
				k = j
		var used := {}
		for q in SQ[k].ids:
			if HR.has(q):
				used[int(HR[q].ci)] = true
		var ci := 0
		while used.has(ci) and ci < 5:
			ci += 1
		SQ[k].ids.append(pid)
		HR[pid] = _new_hero(k, ci)


func _new_squad() -> Dictionary:
	return {"ids": [], "st": 0, "t": 0.0, "hp": ROBOT_HP, "pos": Vector3.ZERO, "yaw": 0.0, "yoff": 0.0, "lean": 0.0,
		"slots": {}, "pc": {}, "block": {}, "cd": {}, "press": {}, "open": 0, "open_t": 0.0, "ccd": 0.0,
		"trip": 0.0, "stag": 0.0, "last_arm": {"arm_l": -9.0, "arm_r": -9.0}, "aw": {}, "act": {}, "walk": 0.0, "down_t": 0.0,
		"forced": false, "sup": false, "sup_t": 0.0, "burst_t": -99.0, "team_t": -99.0, "team_pose": -9.0,
		"vel": Vector2.ZERO, "yv": 0.0, "blk_t": {}, "gauge": 0.0, "bust_t": -1.0, "bust_hit": false, "parry_t": -9.0}


func end_round(winners: Array) -> void:
	if phase != "play":
		return
	_release_all()
	if labs != null:
		labs.on_end(winners)
	super.end_round(winners)
	_send_state()   # (clients see the match is over: ph "post")
	# "NEXT TIME, ON YARDRANGER... STAY TUNED!" after the result's sting, like the end of a TV episode
	_snd_later(1.6, "st_vo_jikai", null, 0.9)


func _exit_tree() -> void:
	if game != null and game.is_server:
		_release_all()
	if view != null:
		view.cleanup()


func on_player_left(pid: int) -> void:
	super.on_player_left(pid)
	_fill.erase(pid)
	K.erase(pid)
	HR.erase(pid)
	for s in SQ:
		s.ids.erase(pid)
		for slot in s.slots.keys():
			if int(s.slots[slot]) == pid:
				s.slots[slot] = 0
	# the kaiju left during round 1's countdown (after the first play tick's pick): pick again from who's here,
	# or the round would end at once with no kaiju (v0.25.2 review)
	if game != null and game.is_server and phase == "countdown" and round_n == 1 and format() == "1 vs All" and _its.has(pid):
		_its.erase(pid)
		if _its.is_empty():
			_repick_kaiju()


## Everyone back to a normal body (match end, mode end).
func _release_all() -> void:
	if game == null:
		return
	for p in players():
		p.button_mask = -1   # (the fight's masks: the body's own slap / grab / use come back)
		p.face_aim = false
		if p.freeze:
			_park(p, false)
			if p.is_inside_tree() and p.global_position.y > 3.0:
				p.global_position.y = 1.2


func _park(p, on: bool) -> void:
	if on:
		p.freeze_mode = RigidBody3D.FREEZE_MODE_KINEMATIC
		p.freeze = true
		p.linear_velocity = Vector3.ZERO
	else:
		p.freeze = false
		p.linear_velocity = Vector3.ZERO
		p.last_v = Vector3.ZERO


## Bodies inside a giant or the robot, and posing heroes, can't walk, jump or slap on their own.
func _bench_tick() -> void:
	super._bench_tick()
	if phase != "play":
		return
	for pid in K:
		var p = _pl(pid)
		if p != null and int(K[pid].st) != 0:
			p.frozen = true
	for pid in HR:
		var p = _pl(pid)
		if p != null and (float(HR[pid].pose_t) > 0.0 or _pilot_sq(pid) >= 0):
			p.frozen = true


func _pl(pid: int):
	var p = game.players_by_peer.get(pid)
	return p if p != null and is_instance_valid(p) else null


func _pilot_sq(pid: int) -> int:
	if not HR.has(pid):
		return -1
	var k: int = HR[pid].sq
	if k < SQ.size() and int(SQ[k].st) in [1, 2, 3]:
		return k
	return -1


## Which phase a kaiju's fight is in: 1 street, 2 giant, 3 final form.
func kphase(k: Dictionary) -> int:
	match int(k.st):
		0:
			return 1
		1:
			return 2
		5, 3, 4:
			return 3
	return 2 if int(k.form) <= 1 else 3


# ================================================================== the match (server)

func round_tick(dt: float) -> void:
	if _now == 0.0:
		# the heroes transform: "HENSHIN!" over the FIGHT!! card; then the villain sends this week's monster
		_cap("FIGHT!!", "", Color(1.0, 0.85, 0.2), "st_vo_henshin")
		var j := 0
		for kp in K:
			_snd_later(1.2 + 2.2 * j, "st_vo_summon_" + str(KAIJU[int(K[kp].nm)][0]).to_lower(), null, 0.9)
			j += 1
	_now += dt
	_assign_late()
	for pid in _fill:
		if game.players_by_peer.has(pid):
			game.inputs[pid] = bot_input(pid, _now)
	if _lab_host_bot and game.players_by_peer.has(1):
		game.inputs[1] = bot_input(1, _now)
	if labs != null:
		labs.tick(dt)
	var pressed := {}
	for pid in everyone():
		var b: int = int(game.inputs.get(pid, {}).get("b", 0))
		pressed[pid] = b & ~int(_prev.get(pid, 0))
		_prev[pid] = b
	_pend_tick(dt)
	for pid in K.keys():
		_kaiju_tick(pid, dt, int(pressed.get(pid, 0)))
	for pid in HR.keys():
		_hero_tick(pid, dt, int(pressed.get(pid, 0)))
	for k in SQ.size():
		_squad_tick(k, dt, pressed)
	_check_end(dt)
	_send_t -= dt
	if _send_t <= 0.0:
		_send_t = 1.0 / 15.0
		_send_state()


func _check_end(dt: float) -> void:
	if _ending > 0.0:
		_ending -= dt
		if _ending <= 0.0:
			end_round(_end_ids)
		return
	if city_total > 0.0 and _flat / city_total >= CITY_TARGET:
		_cap("THE CITY HAS FALLEN!", "", Color(0.9, 0.3, 0.9), "st_defeat")
		_snd_later(0.5, "st_vo_laugh", null, 0.9)
		_end_in(1.5, it_ids())
		return
	var alive := 0
	for pid in K:
		if _pl(pid) != null and int(K[pid].st) != 4:
			alive += 1
	if alive == 0:
		_end_in(2.5 if not K.is_empty() else 0.1, crowd_ids())
		return
	# The clock: past MATCH_T the city starts burning, a building at a time, until one side wins.
	if _now >= MATCH_T:
		if not _burning:
			_burning = true
			_cap("THE CITY BURNS!!", "", Color(1.0, 0.4, 0.1), "st_alarm")
		_burn_t -= dt
		if _burn_t <= 0.0:
			_burn_t = BURN_EVERY
			var up: Array = []
			for i in city.size():
				if city[i].up:
					up.append(i)
			if not up.is_empty():
				var i: int = up[randi() % up.size()]
				_fx("boom", (city[i].p as Vector3) + Vector3.UP * 1.5, Vector3.ZERO, Color(1.0, 0.45, 0.1), 1.4)
				_flatten(i, 0)


func _end_in(t: float, ids: Array) -> void:
	_ending = t
	_end_ids = ids.duplicate()


## Wind-ups land later: [seconds left, kaiju or squad id, what]. Whatever happened meanwhile is checked on landing.
func _pend_tick(dt: float) -> void:
	var due: Array = []
	for e in _pend:
		e[0] = float(e[0]) - dt
		if float(e[0]) <= 0.0:
			due.append(e)
	for e in due:
		_pend.erase(e)
		_land(e[1], str(e[2]))


func _wind(pid: int, kind: int, t: float, what: String) -> void:
	var k: Dictionary = K[pid]
	k.wind = kind
	k.wind_t = t
	k.wind_len = t
	_pend.append([t, pid, what])


# ------------------------------------------------------------------ kaiju

func _kaiju_tick(pid: int, dt: float, pr: int) -> void:
	var k: Dictionary = K[pid]
	var p = _pl(pid)
	if p == null:
		return
	var cd: Array = k.cd
	for i in 3:
		cd[i] = maxf(0.0, float(cd[i]) - dt)
	k.wind_t = maxf(0.0, float(k.wind_t) - dt)
	if float(k.wind_t) <= 0.0 and float(k.beam_t) < 0.0:
		k.wind = 0
	k.air = maxf(0.0, float(k.air) - dt)
	k.launch_cd = maxf(0.0, float(k.launch_cd) - dt)
	if int(k.st) in [0, 2]:
		k.pt = float(k.pt) + dt   # (seconds into this phase's fight: TIRE)
	var inp: Dictionary = game.inputs.get(pid, {})
	match int(k.st):
		0:
			k.grow = minf(1.0, float(k.grow) + dt / GROW_TIME)
			p.button_mask = ~(2 | 4 | 8)   # (its body's own slap knocked heroes down on top of the claw; no grabbing heroes either)
			p.grab_immune = maxf(float(p.grab_immune), 0.3)
			var stunned: bool = float(p.knocked) > 0.0 or float(k.air) > 0.0
			if pr & 4 and float(cd[0]) <= 0.0 and not stunned:
				cd[0] = SWIPE_CD
				k.sw = int(k.sw) + 1
				var f: Vector3 = p.aim_flat
				_snd("st_swipe", p.global_position + f * 0.8 + Vector3.UP, 1.0)
				if int(k.sw) % 3 == 1:
					_snd("st_roar", p.global_position + Vector3.UP * 1.5, 0.8, randf_range(1.3, 1.5))   # (a small rubber-suit roar)
				for i in city.size():
					if city[i].up and _bdist(i, p.global_position) < 2.4 and _front(p.global_position, f, city[i].p, 0.1):
						_hit_building(i, 1, pid)
				for h in _small_heroes():
					var hp = _pl(h)
					if hp.global_position.distance_to(p.global_position) < 2.8 and _front(p.global_position, f, hp.global_position, 0.2):
						_fling(hp, hp.global_position - p.global_position, 8.5, pid, 0.5)
			if pr & 8 and float(cd[1]) <= 0.0 and not stunned:
				cd[1] = SWEEP_CD
				k.sl = int(k.sl) + 1
				_wind(pid, 5, SWEEP_WIND, "sweep")
				_snd("st_swipe", p.global_position + Vector3.UP, 1.3, 0.7)
			if float(k.hp) <= 0.0:
				k.grow = 1.0
				k.by_hp = true
				_snd("st_ko", p.global_position + Vector3.UP * 1.5, 1.3)
			if float(k.grow) >= 1.0 and float(k.air) <= 0.0:
				_start_grow(pid)
		1:
			k.t = float(k.t) - dt
			p.global_position = (k.pos as Vector3) + Vector3.UP * lerpf(1.0, GIANT_Y, 1.0 - float(k.t) / GROW_ANIM)
			if float(k.t) <= 0.0:
				k.st = 2
				k.form = 1
				k.hp = (GIANT_HP[0] + GIANT_HP[1] * int(k.n)) * _squad_w(int(k.sq))
				k.hpmax = k.hp
				k.pt = 0.0
				_snd("st_roar", (k.pos as Vector3) + Vector3.UP * 10.0, 2.0, 0.9)   # it has arrived
		2:
			_giant_tick(pid, k, p, dt, pr, inp)
		3:
			k.t = float(k.t) - dt
			p.global_position = (k.pos as Vector3) + Vector3.UP * FINAL_Y
			if float(k.t) <= 0.0 and int(k.fin) == 0:
				k.st = 2
				k.hp = float(k.hpmax) * 0.3
				_cap("IT'S BACK UP!", "", Color(0.9, 0.3, 0.9))
				_snd("st_roar", (k.pos as Vector3) + Vector3.UP * 12.0, 2.0, 0.8)
		4:
			p.global_position = (k.pos as Vector3) + Vector3.UP * FINAL_Y
		5:   # falls, pulls the wreckage in, rises as the FINAL FORM
			k.t = float(k.t) - dt
			p.global_position = (k.pos as Vector3) + Vector3.UP * lerpf(GIANT_Y, FINAL_Y, clampf(1.0 - float(k.t) / RISE_T, 0.0, 1.0))
			if float(k.t) <= 0.0:
				k.st = 2
				k.form = 2
				k.hp = (FINAL_HP[0] + FINAL_HP[1] * int(k.n)) * _squad_w(int(k.sq))
				k.hpmax = k.hp
				k.pt = 0.0
				k.cd = [0.0, 2.0, 2.0]
				_snd("st_roar", (k.pos as Vector3) + Vector3.UP * 14.0, 2.4, 0.7)
				_fx("boom", (k.pos as Vector3) + Vector3.UP * 4.0, Vector3.ZERO, Color(0.85, 0.15, 0.6), 7.0)
				_hit((k.pos as Vector3) + Vector3.UP * 8.0, 2.5, "rise", pid, 0, Color(0.9, 0.2, 0.6))
				_fx("shot", k.pos, Vector3(pid, int(k.sq), 0), Color(0.9, 0.2, 0.6), 2.6, "rise")
				for i in city.size():   # the shockwave of its rising takes the block around it
					if city[i].up and _bdist(i, k.pos) < 3.0:
						_crush(i, pid)


func _giant_tick(pid: int, k: Dictionary, p, dt: float, pr: int, inp: Dictionary) -> void:
	var fin := int(k.form) >= 2
	var sc := FINAL_SCALE / GIANT_SCALE if fin else 1.0
	var m: Vector2 = inp.get("m", Vector2.ZERO)
	m = m.limit_length(1.0)
	var pos: Vector3 = k.pos
	var busy := int(k.wind) != 0
	if m.length() > 0.15:
		pos += Vector3(m.x, 0, m.y) * GIANT_SPEED * dt * (0.35 if busy else 1.0)
		if float(k.beam_t) < 0.0:
			k.yaw = rotate_toward(float(k.yaw), atan2(-m.x, -m.y), (0.8 if busy else 2.5) * dt)
		pos = _clamp_city(pos, 2.0)
		k.wade = float(k.get("wade", 0.0)) - dt
		if float(k.wade) <= 0.0:   # it wades through the blocks: anything at its feet takes a knock every WADE_T
			k.wade = WADE_T
			for i in city.size():
				if city[i].up and _bdist(i, pos) < 1.4 * sc:
					_hit_building(i, 1, pid)
		for h in _small_heroes():
			var hp = _pl(h)
			var d: Vector3 = hp.global_position - pos
			if Vector2(d.x, d.z).length() < 2.6 * sc:
				_fling(hp, d, 9.0, pid, 0.5)
	else:
		var a: Vector3 = inp.get("a", Vector3.ZERO)
		if Vector2(a.x, a.z).length() > 0.3 and not busy:
			k.yaw = rotate_toward(float(k.yaw), atan2(-a.x, -a.z), 1.5 * dt)
	k.pos = pos
	var cd: Array = k.cd
	if not busy:
		if pr & 4 and float(cd[0]) <= 0.0:
			cd[0] = CLAW_CD
			k.sw = int(k.sw) + 1
			_wind(pid, 1, CLAW_WIND, "claw")
			if int(k.sw) % 3 == 1:
				_snd("st_roar", pos + Vector3.UP * 10.0, 1.8, randf_range(0.85, 1.1) * (0.85 if fin else 1.0))
		elif pr & 8 and float(cd[1]) <= 0.0:
			k.br = int(k.br) + 1
			if fin:   # the final form's sweeping breath beam: it charges, then sweeps across the city
				cd[1] = BEAM_SWEEP_CD
				_wind(pid, 4, BEAM_SWEEP_WIND, "beam")
				_snd_later(0.0, "st_vo_kaiju_beam", pos + Vector3.UP * 12.0, 2.2)
				_snd("st_grow", pos + Vector3.UP * 12.0, 1.6, 1.4)
			else:   # "aah... AAH... CHOO!": the sneeze clip builds through the wind-up
				cd[1] = SNEEZE_CD
				_wind(pid, 2, SNEEZE_WIND, "sneeze")
				_snd("st_sneeze", pos + Vector3.UP * 10.0, 2.0)
		elif pr & 1 and float(cd[2]) <= 0.0:
			cd[2] = SLAM_CD
			k.sl = int(k.sl) + 1
			_wind(pid, 3, SLAM_WIND, "slam")
			_snd("st_robot_swing", pos + Vector3.UP * 8.0, 1.8, 0.6)
	if float(k.beam_t) >= 0.0:
		_beam_tick(pid, k, dt)
	p.global_position = pos + Vector3.UP * (FINAL_Y if fin else GIANT_Y)
	if float(k.hp) <= 0.0:
		_pend = _pend.filter(func(e): return int(e[1]) != pid)   # (a wind-up in progress never lands)
		k.wind = 0
		k.beam_t = -1.0
		if not fin:   # phase 2 -> 3: it falls ... and rises from the wreckage
			k.st = 5
			k.t = RISE_T
			_snd("st_roar", pos + Vector3.UP * 8.0, 1.6, 1.6)
			_hit(pos + Vector3.UP * 6.0, 2.0, "fall", 0, pid, Color(1, 0.6, 0.2))
			_cap("FINAL FORM!!", "", Color(0.9, 0.15, 0.55), "st_vo_final_form")
			_fx("shot", pos, Vector3(pid, int(k.sq), 0), Color(0.9, 0.2, 0.6), RISE_T, "fall")
			if labs != null:
				labs.note("fell_at", _now)
		else:
			k.st = 3
			k.t = DOWN_T
			_cap("NOW!!", "", Color(1.0, 0.85, 0.2), "st_alarm")
			_snd("st_roar", pos + Vector3.UP * 8.0, 1.6, 1.6)   # (a dizzy whimper)
			_snd_later(1.0, "st_vo_kaiju_nani", null, 0.85)   # "NANI?!"


## A wind-up lands (kaiju attacks only; robot arms land in _robot_tick).
func _land(id: int, what: String) -> void:
	if not K.has(id):
		return
	var k: Dictionary = K[id]
	var p = _pl(id)
	if p == null:
		return
	if what == "sweep":   # human size: the tail sweep flings everyone round it across the street
		if int(k.st) != 0:
			return
		var at: Vector3 = p.global_position
		_fx("boom", at + Vector3(0, -0.6, 0), at, Color(1.0, 0.6, 0.2), 1.3)
		_snd("st_tail_stomp", at, 1.4)
		_hit(at, 0.9, "sweep", id, 0, Color(1.0, 0.7, 0.3))
		for i in city.size():
			if city[i].up and _bdist(i, at) < 3.2:
				_hit_building(i, 1, id)
		for h in _small_heroes():
			var hp = _pl(h)
			if hp.global_position.distance_to(at) < 3.9:
				_fling(hp, hp.global_position - at, 13.0, id, 1.1)
		return
	if int(k.st) != 2:
		return
	var fin := int(k.form) >= 2
	var sc := FINAL_SCALE / GIANT_SCALE if fin else 1.0
	var pw := FINAL_POW if fin else 1.0
	var pos: Vector3 = k.pos
	var fwd := Vector3(-sin(float(k.yaw)), 0, -cos(float(k.yaw)))
	match what:
		"claw":
			_snd("st_claw", pos + fwd * 5.0 * sc + Vector3.UP * 6.0, 2.0, 0.9 if fin else 1.0)
			_area(id, pos, fwd, 7.5 * sc, 70.0, CLAW_DMG * pw, 7.0, 1, 1)
			_fx("dust", pos + fwd * 5.0 * sc, Vector3.ZERO, Color(0.85, 0.78, 0.6), 1.2 * sc)
		"sneeze":
			_fx("beam", pos + Vector3.UP * 10.5 + fwd * 2.0, pos + fwd * 18.0 + Vector3.UP * 1.0, Color(0.6, 1.0, 0.5), 1.6)
			_area(id, pos, fwd, 18.0, 20.0, SNEEZE_DMG, 0.0, 2, 1)
			_hit(pos + fwd * 9.0 + Vector3.UP * 5.0, 1.4, "sneeze", id, 0, Color(0.6, 1.0, 0.5))
		"slam":
			_fx("boom", pos + Vector3.UP * 0.5, pos, Color(1.0, 0.55, 0.15), 4.0 * sc)
			_fx("dust", pos, Vector3.ZERO, Color(0.85, 0.78, 0.6), 2.4 * sc)
			_snd("st_slam", pos + Vector3.UP * 1.0, 2.0 * sc, 0.85 if fin else 1.0)
			_hit(pos + Vector3.UP * 2.0, 2.0 * pw, "slam", id, 0, Color(1.0, 0.6, 0.2))
			_area(id, pos, fwd, 7.5 * sc, 180.0, SLAM_DMG * pw, 10.0 * sc, 2, 1)
		"beam":
			if labs != null:
				labs.count("sweeps")
			k.beam_t = BEAM_SWEEP_T
			k.beam_n = 0
			k.wind = 4
			_snd("st_visor_beam", pos + Vector3.UP * 12.0, 2.5, 0.5)


## The final form's sweeping breath beam: its angle goes from one side to the other; robots in it burn, and the
## buildings under it go (at most 3 a sweep).
func _beam_tick(pid: int, k: Dictionary, dt: float) -> void:
	k.beam_t = float(k.beam_t) - dt
	var u := 1.0 - clampf(float(k.beam_t) / BEAM_SWEEP_T, 0.0, 1.0)
	k.beam_a = lerpf(-BEAM_SWEEP_ARC, BEAM_SWEEP_ARC, u)
	var yaw := float(k.yaw) + float(k.beam_a)
	var dir := Vector3(-sin(yaw), 0, -cos(yaw))
	var pos: Vector3 = k.pos
	if int(k.beam_n) < 3:
		for step in range(3, int(BEAM_SWEEP_R), 2):
			var at := pos + dir * float(step)
			for i in city.size():
				if city[i].up and _bdist(i, at) < 0.8 and _crush(i, pid):
					k.beam_n = int(k.beam_n) + 1
					_fx("boom", at + Vector3.UP, Vector3.ZERO, Color(0.95, 0.3, 0.8), 1.4)
					break
	for j in SQ.size():
		var s: Dictionary = SQ[j]
		if int(s.st) != 2:
			continue
		var to: Vector3 = (s.pos as Vector3) - pos
		to.y = 0.0
		if to.length() < BEAM_SWEEP_R and absf(angle_difference(atan2(-to.x, -to.z), yaw)) < 0.16:
			_robot_hit(j, BEAM_SWEEP_DPS * dt, to.normalized(), pid, false)
			if fmod(_now, 0.3) < dt:
				_hit((s.pos as Vector3) + Vector3.UP * 8.0, 0.6, "beam", pid, 0, Color(0.95, 0.3, 0.8))
	if float(k.beam_t) < 0.0:
		k.beam_t = -1.0
		k.wind = 0


func _start_grow(pid: int) -> void:
	var k: Dictionary = K[pid]
	var p = _pl(pid)
	k.st = 1
	k.t = GROW_ANIM
	k.wind = 0
	k.pos = _clamp_city(Vector3(p.global_position.x, 0, p.global_position.z), 3.0)
	k.yaw = atan2(-p.aim_flat.x, -p.aim_flat.z)
	_park(p, true)
	_cap("KYODAIKA!!", "", Color(0.9, 0.3, 0.9), "st_vo_kyodaika")
	_fx("boom", (k.pos as Vector3) + Vector3.UP, k.pos, Color(0.8, 0.3, 1.0), 3.0)
	_fx("shot", k.pos, Vector3(pid, int(k.sq), 0), Color(0.8, 0.3, 1.0), GROW_ANIM, "grow")
	_snd("st_grow", (k.pos as Vector3) + Vector3.UP * 3.0, 2.0)
	var seen := _present(SQ[int(k.sq)].ids) if int(k.sq) < SQ.size() else []
	if not seen.is_empty():
		_hero_vo(seen[randi() % seen.size()], "nani", 1.4)   # a hero looks up: "NANI?!"
	for h in _small_heroes():
		var hp = _pl(h)
		var d: Vector3 = hp.global_position - (k.pos as Vector3)
		if Vector2(d.x, d.z).length() < 7.0:
			_fling(hp, d, 11.0, 0, 0.8)
	if labs != null:
		labs.note("grew_at", _now)


## A giant's attack: everything in a cone (half-angle deg) out to r. Robots take dmg; buildings fall;
## small heroes within knock_r get flung.
func _area(pid: int, pos: Vector3, fwd: Vector3, r: float, half: float, dmg: float, knock_r: float, most := 3, bdmg := 2) -> void:
	var c := cos(deg_to_rad(half))
	var hit: Array = []   # [distance, index]: only the `most` nearest buildings take `bdmg` (lab sentai_match tunes these)
	for i in city.size():
		if not city[i].up:
			continue
		var to: Vector3 = (city[i].p as Vector3) - pos
		var d := Vector2(to.x, to.z).length()
		if _bdist(i, pos) < r and (half >= 180.0 or d < 1.0 or Vector2(to.x, to.z).normalized().dot(Vector2(fwd.x, fwd.z)) > c):
			hit.append([d, i])
	hit.sort_custom(func(a, b): return a[0] < b[0])
	for e in hit.slice(0, most):
		_hit_building(int(e[1]), bdmg, pid)
	for k in SQ.size():
		var s: Dictionary = SQ[k]
		if int(s.st) != 2:
			continue
		var to: Vector3 = (s.pos as Vector3) - pos
		var d := Vector2(to.x, to.z).length()
		if d < r + 1.5 and (half >= 180.0 or d < 1.0 or Vector2(to.x, to.z).normalized().dot(Vector2(fwd.x, fwd.z)) > c):
			_robot_hit(k, dmg, to.normalized(), pid)
	if knock_r > 0.0:
		for h in _small_heroes():
			var hp = _pl(h)
			var to: Vector3 = hp.global_position - pos
			if Vector2(to.x, to.z).length() < knock_r:
				_fling(hp, to, 13.0, pid, 0.8)


func _clamp_city(p: Vector3, margin: float) -> Vector3:
	var lim := FLOOR_HALF - margin
	return Vector3(clampf(p.x, -lim, lim), p.y, clampf(p.z, -lim, lim))


func _front(from: Vector3, f: Vector3, at: Vector3, min_dot: float) -> bool:
	var d := Vector2(at.x - from.x, at.z - from.z)
	if d.length() < 0.6:
		return true
	return d.normalized().dot(Vector2(f.x, f.z).normalized()) > min_dot


func _knock(p, dir: Vector3, speed: float, t: float) -> void:
	if p == null or p.freeze or _invuln(p.peer_id):
		return
	var d := Vector3(dir.x, 0, dir.z)
	d = d.normalized() if d.length() > 0.05 else Vector3(1, 0, 0)
	if HR.has(p.peer_id) and _now - float(HR[p.peer_id].get("ow_t", -9.0)) > 0.8:   # (a giant wading through knocks every tick)
		HR[p.peer_id]["ow_t"] = _now
		_snd("st_hero_hit", p.global_position + Vector3.UP, 1.0, randf_range(0.9, 1.15))
	p.knock(t)
	p.linear_velocity = d * speed + Vector3.UP * speed * 0.45
	p.last_v = p.linear_velocity   # (the body's own "hit hard" check mustn't knock it again on top)
	if HR.has(p.peer_id):
		var h: Dictionary = HR[p.peer_id]
		h.flung = true
		h.hold = -1.0
		h.roll_t = 0.0
		h.dive_t = 0.0


## A hero rolling, teching or just back up from a fling can't be flung (no stun-lock by a kaiju swiping on repeat).
func _invuln(pid: int) -> bool:
	return HR.has(pid) and (float(HR[pid].inv) > 0.0 or float(HR[pid].roll_t) > 0.0)


## The kaiju hits a hero theatrically: flung across the street, tumbling (knocked = ragdoll), in a spark burst.
## v3: shorter tumbles (0.55-0.9 s), and the hero can UKEMI out of it ({jump}).
func _fling(p, dir: Vector3, speed: float, by: int, strength: float) -> void:
	if p == null or p.freeze:
		return
	if _invuln(p.peer_id):
		if labs != null:
			labs.count("dodged")
		return
	var fresh: bool = float(p.knocked) <= 0.2
	_knock(p, dir, speed, 0.55 + 0.3 * strength)
	p.linear_velocity += Vector3.UP * speed * 0.2
	p.last_v = p.linear_velocity
	if fresh:
		_hit(p.global_position + Vector3.UP * 0.9, strength, "fling", by, p.peer_id, Color(1.0, 0.85, 0.3))
		_fx("spark", p.global_position + Vector3.UP * 0.9, Vector3(dir.x, 0, dir.z).normalized(), Color(1.0, 0.85, 0.3), 1.0 + strength)
		if by != 0:
			bump(flung, by)


func _small_heroes() -> Array:
	var out: Array = []
	for pid in HR:
		if _pilot_sq(pid) < 0 and _pl(pid) != null:
			out.append(pid)
	return out


func _hit_building(i: int, dmg: int, by: int) -> void:
	city[i].hp = int(city[i].hp) - dmg
	if int(city[i].hp) <= 0:
		_flatten(i, by)
	else:
		_fx("poof", (city[i].p as Vector3) + Vector3.UP * 1.0, Vector3.ZERO, Color.WHITE, 0.8)
		_snd("st_bhit", (city[i].p as Vector3) + Vector3.UP * 1.0, 1.0)


## A giant's step, a trip, the breath beam, the final form rising: CRUSH damage, at most once a second per building.
## Every classic building has at most CRUSH hit points, so in the classic city it flattens at once (as it always
## did); a generated city's big office or long building (procgen.gd: hit points by footprint) takes a few.
## True when it landed.
const CRUSH := 5
func _crush(i: int, by: int) -> bool:
	if not city[i].up or _now - float(city[i].get("crush_t", -9.0)) < 1.0:
		return false
	city[i]["crush_t"] = _now
	_hit_building(i, CRUSH, by)
	return true


func _flatten(i: int, by: int) -> void:
	if not city[i].up:
		return
	_show_building(i, false, true)
	_flat += float(city[i].v)
	_flat_list.append(i)
	if labs != null:
		labs.count("flat_kaiju%d" % kphase(K[by]) if K.has(by) else ("flat_fire" if by == 0 else "flat_robot"))
	if K.has(by):
		bump(smashed, by)
		var k: Dictionary = K[by]
		if int(k.st) == 0:
			k.grow = minf(1.0, float(k.grow) + float(city[i].v) / city_total * GROW_PER_CITY)
	elif by > 0:
		bump(collateral, by)
	_fx_all("_c_flat_all", [_flat_list.duplicate()])


func _damage_kaiju(pid: int, dmg: float, by: int) -> void:
	if not K.has(pid):
		return
	var k: Dictionary = K[pid]
	if not int(k.st) in [0, 2]:
		return
	dmg *= tire(k) * _lab_dmg
	k.hp = maxf(0.0, float(k.hp) - dmg)
	if by != 0:
		bump(dealt, by, dmg)
	var sq := int(k.sq)
	if int(k.st) == 2 and sq < SQ.size() and int(SQ[sq].st) == 2 and float(SQ[sq].bust_t) < 0.0:
		SQ[sq].gauge = minf(1.0, float(SQ[sq].gauge) + dmg * GAUGE_PER_DMG)   # (the robot's EMBLEM gauge)


## A hit, for the screens: hit-stop, impact flash, shake, speed lines (strength >= 1.2), scaled by strength.
## Client-side visuals only (view.gd); by / victim let the people involved feel it most.
func _hit(at: Vector3, strength: float, kind: String, by: int, victim: int, c: Color) -> void:
	_fx("hit", at, Vector3(by, victim, 0), c, strength, kind)


# ------------------------------------------------------------------ heroes on foot

## A hero on foot (v3 moveset):
##   {slap}   punch chain (jab, cross, kick, the 4th = LAUNCHER); hold it = charge a HEAVY, let go to swing it;
##            in the air = DIVE KICK; after a pose = your colour's SPECIAL
##   {grab}   HERO BLASTER (hold: keeps firing where you aim)
##   {crouch} DODGE ROLL (a dash, invulnerable while it lasts)
##   {jump}   jump; while flung = UKEMI (flip upright in the air, brief invulnerability)
##   {use}    POSE (arms the special)
func _hero_tick(pid: int, dt: float, pr: int) -> void:
	var h: Dictionary = HR[pid]
	var n0 := int(h.mv_n)
	_hero_acts(pid, dt, pr)
	var p = _pl(pid)
	if p != null and int(h.mv_n) != n0 and int(h.mv) in [1, 2, 3, 4, 6, 7, 9, 11] and not p.freeze and float(p.knocked) <= 0.0:
		var f: Vector3 = p.aim_flat   # every attack snaps the hero round to where they aim (no slow turn before a punch)
		p.global_basis = Basis(Vector3.UP, atan2(-f.x, -f.z))
		p.facing = f


func _hero_acts(pid: int, dt: float, pr: int) -> void:
	var h: Dictionary = HR[pid]
	h.pose_cd = maxf(0.0, float(h.pose_cd) - dt)
	h.pose_t = maxf(0.0, float(h.pose_t) - dt)
	h.cd = maxf(0.0, float(h.cd) - dt)
	h.sp = maxf(0.0, float(h.sp) - dt)
	h.inv = maxf(0.0, float(h.inv) - dt)
	h.roll_cd = maxf(0.0, float(h.roll_cd) - dt)
	h.blast_cd = maxf(0.0, float(h.blast_cd) - dt)
	h.heavy_cd = maxf(0.0, float(h.heavy_cd) - dt)
	h.face_t = maxf(0.0, float(h.face_t) - dt)
	if _pilot_sq(pid) >= 0:
		h.hold = -1.0
		return
	var p = _pl(pid)
	if p == null:
		return
	p.button_mask = FOOT_MASK
	p.grab_immune = maxf(float(p.grab_immune), 0.3)   # (nobody grabs a hero mid-fight; the HUD offered "grab" on everyone)
	p.face_aim = float(h.face_t) > 0.0 or float(h.hold) >= HEAVY_T
	var b: int = int(game.inputs.get(pid, {}).get("b", 0))
	var s: Dictionary = SQ[int(h.sq)]
	if pr & 8 and int(s.open) == 1:
		s.press[pid] = _now
	# ---- flung: UKEMI with {jump}; up again = a moment of invulnerability
	if float(p.knocked) > 0.0:
		h.ko_t = float(h.ko_t) + dt
		h.hold = -1.0
		if pr & 1 and float(h.ko_t) >= TECH_AFTER and bool(h.flung):
			_tech(pid, h, p)
		return
	if float(h.ko_t) > 0.0:
		if bool(h.flung):
			h.inv = maxf(float(h.inv), WAKE_INV)
		h.ko_t = 0.0
		h.flung = false
	# ---- rolling / diving: nothing else until it's over
	if float(h.roll_t) > 0.0:
		h.roll_t = float(h.roll_t) - dt
		var rd: Vector3 = h.roll_d
		p.linear_velocity = Vector3(rd.x * ROLL_SPEED, minf(p.linear_velocity.y, 1.5), rd.z * ROLL_SPEED)
		p.last_v = p.linear_velocity
		if float(h.roll_t) <= 0.0:
			p.linear_velocity = Vector3(rd.x * 3.0, p.linear_velocity.y, rd.z * 3.0)
			p.last_v = p.linear_velocity
		return
	if float(h.dive_t) > 0.0:
		_dive_tick(pid, h, p, dt)
		return
	if pr & 256 and float(h.roll_cd) <= 0.0:
		_roll(pid, h, p)
		return
	if pr & 8 and int(s.open) != 1 and float(h.pose_cd) <= 0.0:
		h.hold = -1.0
		_pose(pid)
		return
	# ---- {grab}: the blaster (hold to keep firing)
	if b & 2 and float(h.blast_cd) <= 0.0 and float(h.hold) < HEAVY_T:
		_blast(pid, h, p)
	# ---- {slap}: tap = the chain; hold = a heavy; in the air = a dive kick; armed = the special
	if pr & 4 and float(h.cd) <= 0.0:
		h.cd = PUNCH_CD
		if float(h.sp) > 0.0:
			h.hold = -1.0
			_special(pid)
			return
		if float(p._air_t) > 0.12 and float(p.global_position.y) > 0.9:
			h.hold = -1.0
			_dive(pid, h, p)
			return
		h.hold = 0.0
		_punch(pid, h, p)
	elif b & 4 and float(h.hold) >= 0.0:
		var was := float(h.hold)
		h.hold = was + dt
		if was < HEAVY_T and float(h.hold) >= HEAVY_T:
			_mv(h, 5)   # charging: crouched, a glow builds in the hero's colour (view.gd)
			_snd("st_grow", p.global_position + Vector3.UP, 0.6, 2.2)
		if float(h.hold) >= HEAVY_FULL + 0.6:
			_heavy(pid, h, p)   # (held far past full: it swings by itself)
	elif not (b & 4) and float(h.hold) >= 0.0:
		if float(h.hold) >= HEAVY_T and float(h.heavy_cd) <= 0.0:
			_heavy(pid, h, p)
		elif int(h.mv) == 5:
			_mv(h, 0)
		h.hold = -1.0


## The hero's current move, for every screen's animation (MV_ANIM); a new number every time it starts.
func _mv(h: Dictionary, kind: int) -> void:
	h.mv = kind
	h.mv_n = int(h.mv_n) + 1
	if kind != 0:
		h.face_t = 0.45


## UKEMI: flung, the hero flips upright in the air and gets control back.
func _tech(pid: int, h: Dictionary, p) -> void:
	p.knocked = 0.0
	var v: Vector3 = p.linear_velocity
	p.linear_velocity = Vector3(v.x * 0.3, maxf(v.y * 0.4, 4.0), v.z * 0.3)
	p.last_v = p.linear_velocity
	p.angular_velocity = Vector3.ZERO
	h.inv = TECH_INV
	h.ko_t = 0.0
	h.flung = false
	_mv(h, 10)
	_fx("spark", p.global_position + Vector3.UP * 0.8, Vector3.UP, _hero_color(pid), 0.7)
	_snd("st_whiff", p.global_position + Vector3.UP, 1.0, 1.5)
	if labs != null:
		labs.count("techs")


## DODGE ROLL: a quick dash along the stick (no stick: a back-step away from where you aim), invulnerable.
func _roll(pid: int, h: Dictionary, p) -> void:
	var m: Vector2 = game.inputs.get(pid, {}).get("m", Vector2.ZERO)
	var d := Vector3(m.x, 0, m.y)
	d = d.normalized() if d.length() > 0.2 else -(p.aim_flat as Vector3)
	h.roll_d = d
	h.roll_t = ROLL_T
	h.roll_cd = ROLL_CD
	h.inv = maxf(float(h.inv), ROLL_INV)
	h.hold = -1.0
	_mv(h, 8)
	h.face_t = 0.0
	_fx("dust", p.global_position - Vector3.UP * 0.8, Vector3.ZERO, Color(0.85, 0.8, 0.7), 0.35)
	_snd("st_whiff", p.global_position + Vector3.UP * 0.5, 0.9, 0.8)
	if labs != null:
		labs.count("rolls")


## HERO BLASTER: a quick shot in the hero's colour where they aim (3D: you can shoot up at a launched kaiju).
func _blast(pid: int, h: Dictionary, p) -> void:
	h.blast_cd = BLAST_CD
	_mv(h, 7)
	var col := _hero_color(pid)
	var f0: Vector3 = p.aim_flat
	var from: Vector3 = p.global_position + Vector3.UP * 0.3 + f0 * 0.55 + Vector3(-f0.z, 0, f0.x) * 0.18   # (the pointing right hand)
	var aim: Vector3 = game.inputs.get(pid, {}).get("a", p.aim_flat)
	aim = aim.normalized() if aim.length() > 0.1 else p.aim_flat
	var end := from + aim * BLAST_R
	var best := 0
	var bt := INF
	for kp in K:
		var k: Dictionary = K[kp]
		var kb = _pl(kp)
		if kb == null or not int(k.st) in [0, 2]:
			continue
		var c: Vector3 = kb.global_position + Vector3.UP * 0.3 if int(k.st) == 0 else (k.pos as Vector3) + Vector3.UP * 4.0
		var rad := 1.0 if int(k.st) == 0 else 3.5 * (FINAL_SCALE / GIANT_SCALE if int(k.form) >= 2 else 1.0)
		var along := (c - from).dot(aim)
		if along < 0.0 or along > BLAST_R + rad:
			continue
		if (from + aim * along).distance_to(c) < rad and along < bt:
			bt = along
			best = kp
	if best != 0:
		end = from + aim * bt
		_damage_kaiju(best, BLAST_DMG * (1.0 if int(K[best].st) == 0 else 0.5), pid)
		_fx("boom", end, Vector3.ZERO, col, 0.3)
		_hit(end, 0.25, "blast", pid, best, col)
		h.hit_t = _now
		if labs != null:
			labs.count("blasts_hit")
	_fx("beam", from, end, col, 0.14)
	_snd("st_visor_beam", from, 0.6, 1.7)
	if labs != null:
		labs.count("blasts")


## HEAVY: the charged swing. Big damage, shoves the kaiju back and breaks its tail-sweep wind-up.
func _heavy(pid: int, h: Dictionary, p) -> void:
	var u := clampf((float(h.hold) - HEAVY_T) / (HEAVY_FULL - HEAVY_T), 0.0, 1.0)
	h.hold = -1.0
	h.heavy_cd = HEAVY_CD
	h.cd = maxf(float(h.cd), 0.35)
	_mv(h, 6)
	var f: Vector3 = p.aim_flat
	var me: Vector3 = p.global_position
	p.linear_velocity += f * 4.0
	p.last_v = p.linear_velocity
	var col := _hero_color(pid)
	_snd("st_robot_swing", me + Vector3.UP, 0.8, 1.6)
	if labs != null:
		labs.count("heavies")
	for kp in K:
		var k: Dictionary = K[kp]
		var kb = _pl(kp)
		if kb == null:
			continue
		if int(k.st) == 0:
			var to: Vector3 = kb.global_position - me
			if Vector2(to.x, to.z).length() < 2.9 and absf(to.y) < 2.2 and _front(me, f, kb.global_position, 0.1):
				var dmg := lerpf(HEAVY_DMG[0], HEAVY_DMG[1], u)
				_damage_kaiju(kp, dmg, pid)
				var at: Vector3 = kb.global_position + Vector3.UP * 0.6
				_pend = _pend.filter(func(e): return int(e[1]) != kp)   # (its tail sweep never lands)
				k.wind = 0
				k.wind_t = 0.0
				kb.knock(0.45 + 0.45 * u)
				var away := Vector3(to.x, 0, to.z).normalized() if Vector2(to.x, to.z).length() > 0.1 else f
				kb.linear_velocity = away * (6.0 + 7.0 * u) + Vector3.UP * (2.0 + 2.0 * u)
				_snd("st_combo", at, 1.2 + 0.4 * u, 0.85)
				_fx("boom", at, Vector3.ZERO, col, 0.8 + 0.8 * u)
				_hit(at, 0.9 + 0.9 * u, "heavy", pid, kp, col)
				if u >= 0.99:
					_fx("pop", at + Vector3.UP * 1.6, Vector3.ZERO, col, 1.0, "SMASH!")
				_connect(pid, kp, false)
				if labs != null:
					labs.count("heavies_hit")
				return
		elif int(k.st) == 2:
			var d: Vector3 = (k.pos as Vector3) - me
			if Vector2(d.x, d.z).length() < 4.8 * (FINAL_SCALE / GIANT_SCALE if int(k.form) >= 2 else 1.0):
				_damage_kaiju(kp, 3.0, pid)
				_hit(me + f * 0.6 + Vector3.UP * 0.5, 0.5, "toe", pid, kp, col)
				_snd("st_punch", me + f * 0.6 + Vector3.UP * 0.5, 0.9, 0.9)
				return


## DIVE KICK: from the air, down and forward where you aim; it bounces you back up off the kaiju (juggle it on the
## way down, or knock it flat).
func _dive(pid: int, h: Dictionary, p) -> void:
	h.dive_t = DIVE_T
	h.roll_d = p.aim_flat
	_mv(h, 9)
	_snd("st_swipe", p.global_position + Vector3.UP, 1.0, 1.4)
	if labs != null:
		labs.count("dives")


func _dive_tick(pid: int, h: Dictionary, p, dt: float) -> void:
	h.dive_t = float(h.dive_t) - dt
	var f: Vector3 = h.roll_d
	p.linear_velocity = f * 11.0 + Vector3.DOWN * 7.5
	p.last_v = p.linear_velocity
	var me: Vector3 = p.global_position
	var landed: bool = float(h.dive_t) < DIVE_T - 0.08 and float(p._air_t) <= 0.0
	var col := _hero_color(pid)
	for kp in K:
		var k: Dictionary = K[kp]
		var kb = _pl(kp)
		if kb == null or int(k.st) != 0:
			continue
		var to: Vector3 = kb.global_position - me
		if to.length() < 1.8 or (landed and Vector2(to.x, to.z).length() < 2.4 and absf(to.y) < 1.5):
			h.dive_t = 0.0
			var at: Vector3 = kb.global_position + Vector3.UP * 0.4
			_damage_kaiju(kp, DIVE_DMG, pid)
			if float(k.air) > 0.0 and int(k.jn) < 5:   # it's up there: the kick pops it again
				k.jn = int(k.jn) + 1
				k.air = AIR_T * 0.8
				kb.knock(AIR_T)
				kb.linear_velocity = Vector3(kb.linear_velocity.x * 0.3, maxf(kb.linear_velocity.y, 5.0), kb.linear_velocity.z * 0.3)
				_fx("pop", at + Vector3.UP * 1.8, Vector3.ZERO, col, 0.8, "JUGGLE x%d!" % (int(k.jn) + 1))
			else:
				kb.knock(0.6)
				kb.linear_velocity = Vector3(f.x, 0, f.z) * 5.0 + Vector3.UP * 2.0
			p.linear_velocity = -f * 3.0 + Vector3.UP * 6.5   # bounce off it
			p.last_v = p.linear_velocity
			_snd("st_punch", at, 1.3, 0.8)
			_fx("boom", at, Vector3.ZERO, col, 0.9)
			_hit(at, 1.1, "dive", pid, kp, col)
			_connect(pid, kp, false)
			if labs != null:
				labs.count("dives_hit")
			return
	if landed or float(h.dive_t) <= 0.0:
		h.dive_t = 0.0
		p.linear_velocity = f * 2.0
		p.last_v = p.linear_velocity
		_fx("dust", me - Vector3.UP * 0.8, Vector3.ZERO, Color(0.85, 0.8, 0.7), 0.5)


func _punch(pid: int, h: Dictionary, p) -> void:
	var f: Vector3 = p.aim_flat
	var me: Vector3 = p.global_position
	for kp in K:
		var k: Dictionary = K[kp]
		var kb = _pl(kp)
		if kb == null:
			continue
		if int(k.st) == 0:
			var to: Vector3 = kb.global_position - me
			var flat := Vector2(to.x, to.z).length()
			var air: bool = float(k.air) > 0.0 and kb.global_position.y > 1.6
			if air and flat < 2.9 and to.y < 4.5 and int(k.jn) < 5:
				# a juggle: hit it while it's up there and it pops back up
				k.jn = int(k.jn) + 1
				k.air = AIR_T * 0.8
				kb.knock(AIR_T)
				kb.linear_velocity = Vector3(kb.linear_velocity.x * 0.3, maxf(kb.linear_velocity.y, 5.5), kb.linear_velocity.z * 0.3)
				_mv(h, 4)
				_damage_kaiju(kp, JUGGLE_DMG, pid)
				_snd("st_punch", kb.global_position, 1.1, 1.3 + 0.06 * int(k.jn))
				_hit(kb.global_position + Vector3.UP * 0.6, 0.8, "juggle", pid, kp, _hero_color(pid))
				_fx("pop", kb.global_position + Vector3.UP * 2.2, Vector3.ZERO, _hero_color(pid), 0.8, "JUGGLE x%d!" % (int(k.jn) + 1))
				_connect(pid, kp, false)
				if labs != null:
					labs.count("juggles")
				return
			if flat < 2.4 and absf(to.y) < 1.8 and _front(me, f, kb.global_position, 0.25):
				if _now - float(h.chain_t) > CHAIN_T:
					h.chain = 0
				h.chain = int(h.chain) + 1
				h.chain_t = _now
				_mv(h, mini(int(h.chain), 4))   # jab, cross, kick, launcher
				var at: Vector3 = kb.global_position + Vector3.UP * 0.6
				if int(h.chain) >= 4:
					h.chain = 0
					h.combo_t = _now
					bump(combos, pid)
					_damage_kaiju(kp, LAUNCH_DMG, pid)
					_snd("st_combo", at, 1.4)
					if _launch(kp, f, pid):
						_fx("pop", at + Vector3.UP * 1.6, Vector3.ZERO, _hero_color(pid), 1.2, "LAUNCHER!")
						_hit(at, 1.6, "launch", pid, kp, _hero_color(pid))
					else:
						kb.knock(0.4)
						_hit(at, 1.2, "heavy", pid, kp, _hero_color(pid))
				else:
					_damage_kaiju(kp, PUNCH[int(h.chain) - 1], pid)
					_snd("st_punch", at, 1.0, 1.0 + 0.14 * (int(h.chain) - 1))   # each hit of the chain a little higher
					_hit(at, 0.3 + 0.15 * int(h.chain), "punch", pid, kp, Color(1, 0.95, 0.6))
					_fx("boom", at, Vector3.ZERO, Color(1, 0.95, 0.6), 0.25 + 0.08 * int(h.chain))
				_connect(pid, kp, false)
				return
		elif int(k.st) == 2:
			var d: Vector3 = (k.pos as Vector3) - me
			if Vector2(d.x, d.z).length() < 4.5 * (FINAL_SCALE / GIANT_SCALE if int(k.form) >= 2 else 1.0):   # punching a giant's toe
				_mv(h, 1)
				_damage_kaiju(kp, 1.0, pid)
				_snd("st_punch", me + f * 0.6 + Vector3.UP * 0.5, 0.6, 1.35)
				_hit(me + f * 0.6 + Vector3.UP * 0.5, 0.2, "toe", pid, kp, Color(1, 0.95, 0.6))
				return
	_mv(h, 1 + int(h.mv_n) % 2)
	_snd("st_whiff", me + Vector3.UP, 0.8, randf_range(0.95, 1.1))


## The chain's finisher: the kaiju goes up in the air (once per 4 s), where the squad can juggle it.
func _launch(kp: int, f: Vector3, by: int) -> bool:
	var k: Dictionary = K[kp]
	var kb = _pl(kp)
	if kb == null or float(k.launch_cd) > 0.0 or int(k.st) != 0:
		return false
	k.launch_cd = 4.0
	k.air = AIR_T
	k.jn = 0
	kb.knock(AIR_T + 0.4)
	kb.linear_velocity = Vector3(f.x, 0, f.z).normalized() * 1.5 + Vector3.UP * LAUNCH_UP
	_fx("launch", kb.global_position, Vector3(by, kp, 0), _hero_color(by) if HR.has(by) else Color(1, 0.85, 0.2), 1.0)
	if labs != null:
		labs.count("launches")
	return true


## A hero connected with the kaiju: three different heroes within TEAM_T (or two specials within SP_TEAM_T) set off
## the squad's team attack.
func _connect(pid: int, kp: int, special: bool) -> void:
	var h: Dictionary = HR[pid]
	h.hit_t = _now
	if special:
		h.sp_t = _now
	var s: Dictionary = SQ[int(h.sq)]
	if _now - float(s.team_t) < TEAM_CD:
		return
	var n := 0
	var nsp := 0
	for q in s.ids:
		if HR.has(q):
			if _now - float(HR[q].hit_t) <= TEAM_T:
				n += 1
			if _now - float(HR[q].sp_t) <= SP_TEAM_T:
				nsp += 1
	if n >= 3 or nsp >= 2:
		_team_attack(int(h.sq), kp, pid)


func _team_attack(k: int, kp: int, by: int) -> void:
	var s: Dictionary = SQ[k]
	s.team_t = _now
	var kb = _pl(kp)
	if kb == null:
		return
	var at: Vector3 = kb.global_position
	_cap("RAINBOW BURST!!", "", Color(1.0, 0.85, 0.2), "st_vo_rainbow")
	_snd("st_team_pose", at + Vector3.UP * 1.5, 2.0)
	for c in 6:
		var a := TAU * c / 6.0
		_fx("boom", at + Vector3(cos(a) * 2.2, 1.0 + c * 0.3, sin(a) * 2.2), Vector3.ZERO, PAL[k % 2][c], 1.6)
	_damage_kaiju(kp, TEAM_DMG, by)
	_hit(at + Vector3.UP, 2.2, "team", by, kp, Color(1.0, 0.85, 0.2))
	if not _launch(kp, Vector3.FORWARD, by):
		kb.knock(1.0)
	if labs != null:
		labs.count("team_attacks")


## A pose: the hero freezes in a heroic stance and a coloured explosion goes off behind them, for no reason.
## It arms their SPECIAL (the next {slap}); posing right after a chain or a launcher makes it MAX.
func _pose(pid: int) -> void:
	var h: Dictionary = HR[pid]
	var p = _pl(pid)
	h.pose_cd = POSE_CD
	h.pose_t = POSE_FREEZE
	h.sp = SPECIAL_ARM
	h.sp_max = _now - float(h.combo_t) < MAX_AFTER
	h["posed_at"] = _now
	_mv(h, 12)
	bump(poses, pid)
	var f: Vector3 = p.aim_flat
	var col := _hero_color(pid)
	var big := 1.4 * (1.5 if bool(h.sp_max) else 1.0)
	_fx("boom", p.global_position - f * 1.8 + Vector3.UP * 0.9, Vector3.ZERO, col, big)
	_fx("pop", p.global_position + Vector3.UP * 1.6, Vector3.ZERO, col, 0.6, COLOR_NAMES[int(h.sq) % 2][int(h.ci)] + ("!! MAX" if bool(h.sp_max) else "!"))
	# the hero's roll call ("AKARANGER!") on their first pose and now and then, else a kiai, in their colour's voice
	_hero_vo(pid, "call" if not h.has("called") or randf() < ROLL_CALL_P else "kiai")
	h["called"] = true
	_snd("st_pose_boom", p.global_position - f * 1.8 + Vector3.UP * 0.9, 1.4, randf_range(0.92, 1.08))
	# Team pose: three or more of the squad posing within a second = a rainbow wall of explosions.
	var s: Dictionary = SQ[int(h.sq)]
	var n := 0
	for q in s.ids:
		if HR.has(q) and absf(float(HR[q].get("posed_at", -9.0)) - _now) < 1.0:
			n += 1
	if n >= 3 and _now - float(s.team_pose) > 3.0:
		s.team_pose = _now
		_cap("YARDRANGER!!", "", Color(1.0, 0.85, 0.2), "st_vo_team")
		_snd("st_team_pose", p.global_position + Vector3.UP * 1.5, 2.0)
		for q in s.ids:
			var qp = _pl(q)
			if qp != null:
				_fx("boom", qp.global_position - qp.aim_flat * 2.5 + Vector3.UP * 1.5, Vector3.ZERO, _hero_color(q), 2.2)
		for kp in K:
			var kb = _pl(kp)
			if kb != null and int(K[kp].st) == 0 and kb.global_position.distance_to(p.global_position) < 12.0:
				_damage_kaiju(kp, TEAM_POSE_DMG, pid)
				kb.knock(1.0)


## Each colour's signature special (pose, then {slap}): a named move, shouted in the hero's own voice.
func _special(pid: int) -> void:
	var h: Dictionary = HR[pid]
	var p = _pl(pid)
	h.sp = 0.0
	var ci := int(h.ci)
	var col := _hero_color(pid)
	var mult := SP_MAX if bool(h.sp_max) else 1.0
	h.sp_max = false
	var name: String = "%s %s!!" % [COLOR_NAMES[int(h.sq) % 2][ci], SPECIALS[ci]]
	_mv(h, 11)
	bump(specials, pid)
	_hero_vo(pid, "sp")
	_fx("card", p.global_position + Vector3.UP * 1.8, Vector3(pid, int(h.sq), mult), col, mult, name)
	_snd("st_pose_boom", p.global_position + Vector3.UP, 1.3, 1.15)
	if labs != null:
		labs.count("specials")
	var me: Vector3 = p.global_position
	var f: Vector3 = p.aim_flat
	var aim: Vector3 = (game.inputs.get(pid, {}).get("a", f) as Vector3)
	aim = aim.normalized() if aim.length() > 0.1 else f
	var dmg := SP_DMG * mult
	var hit_any := false
	for kp in K:
		var k: Dictionary = K[kp]
		var kb = _pl(kp)
		if kb == null or not int(k.st) in [0, 2]:
			continue
		var small := int(k.st) == 0
		var tgt: Vector3 = kb.global_position if small else (k.pos as Vector3) + Vector3.UP * 1.5
		var to := tgt - me
		var flat := Vector2(to.x, to.z).length()
		var dirok := Vector2(to.x, to.z).normalized().dot(Vector2(f.x, f.z).normalized()) if flat > 0.3 else 1.0
		var reach := 0.0 if small else 3.5   # (a giant: the special hits its feet)
		var hit := false
		match ci:
			0:   # KICK: a flying kick forward that launches
				p.linear_velocity = f * 15.0 + Vector3.UP * 3.0
				p.last_v = p.linear_velocity   # (not a hit: the body's own check would knock RED flat)
				hit = flat < 5.0 + reach and dirok > 0.3
			1:   # SPLASH: a wave in front that shoves it down the street
				hit = flat < 5.5 + reach and dirok > 0.4
			2:   # THUNDER: lightning from the sky on the nearest kaiju
				hit = flat < 9.0 + reach
			3:   # CYCLONE: a spin all round
				hit = flat < 3.8 + reach
			4, 5:   # HEART ARROW / BUSTER: a shot where you aim
				hit = flat < 15.0 + reach and Vector2(to.x, to.z).normalized().dot(Vector2(aim.x, aim.z).normalized()) > 0.95
		match ci:
			1:
				_fx("beam", me + Vector3.UP * 0.8, me + f * 5.5 + Vector3.UP * 0.6, col, 1.6)
			2:
				_fx("beam", tgt + Vector3.UP * 16.0, tgt, col, 0.9)
			3:
				_fx("boom", me + Vector3.UP * 0.8, Vector3.ZERO, col, 1.4 * mult)
			4, 5:
				_fx("beam", me + Vector3.UP * 1.2, (tgt if hit else me + aim * 15.0) + Vector3.UP * 0.3, col, 0.5 if ci == 4 else 0.8)
		if not hit:
			continue
		hit_any = true
		_damage_kaiju(kp, dmg * (1.0 if small else 0.3) * (1.15 if ci >= 4 else 1.0), pid)
		_fx("boom", tgt + Vector3.UP * 0.6, Vector3.ZERO, col, 1.3 * mult)
		_hit(tgt + Vector3.UP * 0.6, 1.4 * mult, "special", pid, kp, col)
		if small:
			match ci:
				0, 3:
					if not _launch(kp, f, pid):
						kb.knock(0.8)
				1, 5:
					kb.knock(0.8)
					var away := Vector3(to.x, 0, to.z).normalized()
					kb.linear_velocity = away * 11.0 + Vector3.UP * 3.0
				_:
					kb.knock(1.0)
		_connect(pid, kp, true)
	if hit_any:
		_snd("st_combo", me + Vector3.UP, 1.4, 0.9)
	elif ci in [4, 5]:
		_snd("st_cannon" if ci == 5 else "st_visor_beam", me + Vector3.UP, 1.0, 1.3)


func _hero_color(pid: int) -> Color:
	if not HR.has(pid):
		return Color.WHITE
	return PAL[int(HR[pid].sq) % 2][int(HR[pid].ci)]


# ------------------------------------------------------------------ the squad: combine, robot, SUPER GATTAI, finisher

func _target_of(k: int) -> int:
	var best := 0
	var bd := INF
	for pid in K:
		var st: int = K[pid].st
		if not st in [2, 3, 5] or _pl(pid) == null:
			continue
		var d: float = ((K[pid].pos as Vector3) - (SQ[k].pos as Vector3)).length() - (50.0 if int(K[pid].sq) == k else 0.0)
		if d < bd:
			bd = d
			best = pid
	return best


## How much the kaiju's damage taken is multiplied by: 1 until TIRE's time into the phase, then up 1 per ramp,
## times the share of people in its squad (a squad of bots hits steadily: the v3 bot balance stays as it was).
func tire(k: Dictionary) -> float:
	var tr: Array = TIRE[kphase(k) - 1]
	return 1.0 + maxf(0.0, float(k.get("pt", 0.0)) - float(tr[0])) / float(tr[1]) * _people_share(int(k.sq))


func _people_share(sq: int) -> float:
	if sq < 0 or sq >= SQ.size():
		return 0.0
	var ids := _present(SQ[sq].ids)
	if ids.is_empty():
		return 0.0
	return float(ids.filter(func(q): return _person(q)).size()) / ids.size()


## The squad's weight for the kaiju's HP: bots 1, people PERSON_W, the mean over who's there.
func _squad_w(sq: int) -> float:
	if sq < 0 or sq >= SQ.size():
		return 1.0
	var ids := _present(SQ[sq].ids)
	if ids.is_empty():
		return 1.0
	var w := 0.0
	for pid in ids:
		w += PERSON_W if _person(pid) else 1.0
	return w / ids.size()


## A person plays this hero (not a filler, a --bot client or the lab host the bots drive; --sentai-people=N:
## a lab's first N filler heroes count as people, for the balance sweeps).
func _person(pid: int) -> bool:
	if _lab_people.has(pid):
		return true
	if _fill.has(pid) or Net.is_bot(pid) or (_lab_host_bot and pid == 1):
		return false
	return Net.players.has(pid)


var _lab_people := {}
var _lab_dmg := 1.0   # (labs: --sentai-dmg=X scales the squad's damage, to stand in for a squad of people)


func _present(ids: Array) -> Array:
	return ids.filter(func(q): return _pl(q) != null)


func _sync_ok(s: Dictionary, ids: Array, win: float) -> bool:
	if ids.is_empty():
		return true
	var lo := INF
	var hi := -INF
	for q in ids:
		if not s.press.has(q):
			return false
		var t: float = s.press[q]
		lo = minf(lo, t)
		hi = maxf(hi, t)
	return hi - lo <= win and _now - lo <= win + 0.05


## A final-form kaiju is out (or rising): the robot goes SUPER.
func _final_out() -> bool:
	for pid in K:
		if int(K[pid].form) >= 2 or int(K[pid].st) == 5:
			if _pl(pid) != null and int(K[pid].st) != 4:
				return true
	return false


func _squad_tick(k: int, dt: float, pressed: Dictionary) -> void:
	var s: Dictionary = SQ[k]
	s.ccd = maxf(0.0, float(s.ccd) - dt)
	var ids := _present(s.ids)
	match int(s.st):
		0:
			var giant := false
			for pid in K:
				if int(K[pid].st) in [2, 3, 5] and _pl(pid) != null:
					giant = true
			if giant and float(s.ccd) <= 0.0 and not ids.is_empty():
				if int(s.open) != 1:
					s.open = 1
					s.open_t = 0.0
					s.press = {}
					_cap("GATTAI!?", "", Color(0.3, 0.8, 1.0), "st_vo_gattai_q")
				s.open_t = float(s.open_t) + dt
				var win := SYNC_WIN if float(s.open_t) < SYNC_LOOSEN else SYNC_WIN_LATE
				if _sync_ok(s, ids, win) or float(s.open_t) >= SYNC_FORCE:
					s.forced = float(s.open_t) >= SYNC_FORCE
					_combine(k, ids)
			else:
				s.open = 0
		1:
			s.t = float(s.t) - dt
			_park_pilots(k)
			if float(s.t) <= 0.0:
				s.st = 2
				_snd_ui("st_vo_kansei", 0.9)   # "DAI-YARDOH, KANSEI!" with the fanfare
				_fx("shot", s.pos, Vector3(-1, k, 0), Color(0.3, 0.8, 1.0), 2.4, "robot")   # the low shot looking up at it
		2:
			if float(s.sup_t) > 0.0:   # SUPER GATTAI: GOLD's cannon flies in and docks (the robot holds still)
				s.sup_t = float(s.sup_t) - dt
				_park_pilots(k)
				if float(s.sup_t) <= 0.0:
					s.sup = true
					s.hp = ROBOT_HP
					_snd_ui("st_vo_super_kansei", 0.9)   # "SUPER DAI-YARDOH, KANSEI!"
					_fx("shot", s.pos, Vector3(-1, k, 0), Color(1.0, 0.8, 0.3), 2.2, "robot")
					if labs != null:
						labs.note("super_at", _now)
				return
			if not bool(s.sup) and _final_out():
				s.sup_t = SUPER_T
				_cap("SUPER GATTAI!!", "", Color(1.0, 0.8, 0.25), "st_vo_super_gattai")
				return
			_robot_tick(k, dt, pressed)
			_park_pilots(k)
		3:
			s.t = float(s.t) - dt
			var ft: int = s.get("fin_target", 0)
			if K.has(ft) and float(s.t) > FINISH_ANIM - 1.6:   # the charge: DAI-YARDOH runs at it, saber up
				var to: Vector3 = (K[ft].pos as Vector3) - (s.pos as Vector3)
				to.y = 0.0
				s.yaw = atan2(-to.x, -to.z)
				s.yoff = 0.0
				if to.length() > 7.5:
					s.pos = (s.pos as Vector3) + to.normalized() * minf(to.length() - 7.5, 14.0 * dt)
					s.walk = 1.0
			else:
				s.walk = 0.0
			_park_pilots(k)
			if float(s.t) <= 0.0:
				var tp: int = s.get("fin_target", 0)
				if K.has(tp):
					var at: Vector3 = (K[tp].pos as Vector3) + Vector3.UP * 7.0
					K[tp].st = 4
					_fx("boom", at, Vector3.ZERO, Color(1.0, 0.4, 0.1), 10.0)
					_hit(at, 3.0, "final", -1, tp, Color(1.0, 0.85, 0.3))
					_snd("st_final_boom", at, 2.4)
					_snd_ui("st_victory", 0.9)
					var cheer := _present(s.ids)
					cheer.shuffle()
					for i in mini(3, cheer.size()):   # "YATTA!" from the cockpit, a few voices at once
						_hero_vo(cheer[i], "yatta", 0.5 + 0.15 * i)
					for c in 6:
						_fx("boom", at + Vector3(sin(c * 1.3) * 6.0, -3.0 + c * 2.0, cos(c * 1.3) * 6.0), Vector3.ZERO, PAL[k % 2][c], 5.0)
				s.st = 2
				s.open = 0


func _combine(k: int, ids: Array) -> void:
	var s: Dictionary = SQ[k]
	var c := Vector3.ZERO
	for q in ids:
		c += _pl(q).global_position
	c /= float(ids.size())
	c.y = 0.0
	s.pos = _clamp_city(c, 6.0)
	var tp := _target_of(k)
	s.yaw = 0.0
	if tp != 0:
		var d: Vector3 = (K[tp].pos as Vector3) - (s.pos as Vector3)
		s.yaw = atan2(-d.x, -d.z)
	s.st = 1
	s.t = ASSEMBLE_T
	s.hp = ROBOT_HP
	s.open = 0
	s.press = {}
	s.slots = {}
	s.pc = {}
	s.cd = {}
	s.block = {}
	s.aw = {}
	s.act = {}
	s.stag = 0.0
	s.trip = 0.0
	s.yoff = 0.0
	s.sup = false
	s.sup_t = 0.0
	s.vel = Vector2.ZERO
	s.yv = 0.0
	s.blk_t = {}
	s.gauge = 0.0
	s.bust_t = -1.0
	for slot in SLOTS:
		s.slots[slot] = 0
		s.pc[slot] = 0
		s.cd[slot] = 0.0
	for q in ids:
		var ci: int = HR[q].ci
		s.slots[SLOTS[ci]] = q
		_park(_pl(q), true)
	_cap("GATTAI!!", "", Color(0.3, 0.8, 1.0), "st_vo_gattai")
	if labs != null:
		labs.note("combined_at", _now)
		labs.m["combined_forced"] = bool(s.forced)


func _park_pilots(k: int) -> void:
	var s: Dictionary = SQ[k]
	for slot in s.slots:
		var p = _pl(int(s.slots[slot]))
		if p != null:
			if not p.freeze:
				_park(p, true)
			p.global_position = (s.pos as Vector3) + Vector3.UP * GIANT_Y


## A slot is a person or bot (their input) or empty (autopilot).
func _pilot_of(s: Dictionary, slot: String) -> int:
	var q: int = int(s.slots.get(slot, 0))
	return q if q != 0 and _pl(q) != null else 0


func _robot_tick(k: int, dt: float, pressed: Dictionary) -> void:
	var s: Dictionary = SQ[k]
	var tp := _target_of(k)
	var pos: Vector3 = s.pos
	var to := Vector3.ZERO
	var dist := INF
	var tsc := 1.0
	if tp != 0:
		to = (K[tp].pos as Vector3) - pos
		to.y = 0.0
		dist = to.length()
		tsc = FINAL_SCALE / GIANT_SCALE if int(K[tp].form) >= 2 else 1.0
	var reach := ARM_REACH * (1.0 + (tsc - 1.0) * 0.6)
	for slot in SLOTS:
		s.cd[slot] = maxf(0.0, float(s.cd[slot]) - dt)
	s.stag = maxf(0.0, float(s.stag) - dt)
	# ---- legs: the robot goes where the two legs agree
	var legs := []
	for slot in ["leg_l", "leg_r"]:
		var q := _pilot_of(s, slot)
		var v := Vector2.ZERO
		if q != 0:
			v = (game.inputs.get(q, {}).get("m", Vector2.ZERO) as Vector2).limit_length(1.0)
		elif tp != 0 and dist > reach - 1.5:
			v = Vector2(to.x, to.z).normalized() * 0.7
		legs.append(v)
	var vl: Vector2 = legs[0]
	var vr: Vector2 = legs[1]
	if vl.length() > 0.5 and vr.length() > 0.5 and vl.dot(vr) < -0.2:
		s.trip = float(s.trip) + dt
	else:
		s.trip = maxf(0.0, float(s.trip) - dt)
	if float(s.trip) > TRIP_T and float(s.stag) <= 0.0:
		s.trip = 0.0
		s.stag = TRIP_STAGGER
		_robot_hit(k, 4.0, Vector3.ZERO, 0)
		for leg in ["leg_l", "leg_r"]:
			if _pilot_of(s, leg) != 0:
				bump(trips, _pilot_of(s, leg))
		_fx("pop", pos + Vector3.UP * 12.0, Vector3.ZERO, Color(1, 0.5, 0.2), 3.0, "TRIP!")
		_fx("dust", pos, Vector3.ZERO, Color(0.85, 0.78, 0.6), 1.6)
		_snd("st_trip", pos + Vector3.UP * 6.0, 2.0)
		for i in city.size():
			if city[i].up and _bdist(i, pos) < 4.0:
				_crush(i, _pilot_of(s, "leg_l") if _pilot_of(s, "leg_l") != 0 else _pilot_of(s, "leg_r"))
	var want_v := (vl + vr) * 0.5 * ROBOT_SPEED
	var busting := float(s.bust_t) >= 0.0
	if float(s.stag) > 0.0 or int(s.st) != 2 or busting:
		want_v = Vector2.ZERO
	# weight: it builds up speed and slows down over about half a second (stopping a little quicker)
	var vel: Vector2 = (s.vel as Vector2).move_toward(want_v, (ROBOT_ACCEL if want_v.length() > (s.vel as Vector2).length() else ROBOT_ACCEL * 1.5) * dt)
	s.vel = vel
	s.walk = clampf(vel.length() / ROBOT_SPEED, 0.0, 1.0)
	pos += Vector3(vel.x, 0, vel.y) * dt
	pos = _clamp_city(pos, 4.0)
	s.pos = pos
	s.lean = lerpf(float(s.lean), clampf((vl.length() - vr.length()) * 0.25 + float(s.yoff) * 0.6 + (0.3 if float(s.stag) > 0.0 else 0.0), -0.45, 0.45), 1.0 - exp(-4.0 * dt))
	if vel.length() > 0.4:
		var who := _pilot_of(s, "leg_l") if _pilot_of(s, "leg_l") != 0 else _pilot_of(s, "leg_r")
		for i in city.size():
			if city[i].up and _bdist(i, pos) < 2.2 and _crush(i, who if who != 0 else -1):
				if labs != null:
					labs.count("collateral")
		for h in _small_heroes():
			var hp = _pl(h)
			var d: Vector3 = hp.global_position - pos
			if Vector2(d.x, d.z).length() < 2.6:
				_knock(hp, d, 6.0, 0.8)
	# ---- facing: turn toward the kaiju, plus the arms' recoil
	var want := float(s.yaw)
	if tp != 0 and dist > 0.5:
		want = atan2(-to.x, -to.z)
	elif vel.length() > 0.3:
		want = atan2(-vel.x, -vel.y)
	# heavy but responsive: the turn speeds up and eases off (angular velocity with its own acceleration)
	var err := angle_difference(float(s.yaw), want)
	var want_yv := clampf(err * 2.5, -ROBOT_TURN, ROBOT_TURN) * (0.35 if busting else 1.0)
	s.yv = move_toward(float(s.yv), want_yv, ROBOT_TURN_ACC * dt)
	s.yaw = float(s.yaw) + float(s.yv) * dt
	s.yoff = float(s.yoff) * exp(-3.0 * dt)
	var face := float(s.yaw) + float(s.yoff)
	var fwd := Vector3(-sin(face), 0, -cos(face))
	var in_front := tp != 0 and int(K[tp].st) in [2, 3] and dist < reach and (dist < 1.0 or Vector2(to.x, to.z).normalized().dot(Vector2(fwd.x, fwd.z)) > cos(deg_to_rad(65.0)))
	var chest: Vector3 = (K[tp].pos as Vector3) + Vector3.UP * 6.0 * tsc if tp != 0 else Vector3.ZERO
	var threat := tp != 0 and int(K[tp].st) == 2 and int(K[tp].wind) in [1, 3] and dist < reach + 4.0
	# ---- arms: press = wind back (ARM_WIND), then the punch lands; {grab} held = guard (pressed just before a
	# blow lands = PARRY). With no pilot the arm jabs when the kaiju is in front and guards when it winds up.
	for slot in ["arm_l", "arm_r"]:
		var q := _pilot_of(s, slot)
		var go := false
		if q != 0:
			go = int(pressed.get(q, 0)) & 4 != 0
			s.block[slot] = int(game.inputs.get(q, {}).get("b", 0)) & 2 != 0
			if int(pressed.get(q, 0)) & 2:
				s.blk_t[slot] = _now
		else:
			var was := bool(s.block.get(slot, false))
			s.block[slot] = threat and not s.aw.has(slot)
			if bool(s.block[slot]) and not was:
				s.blk_t[slot] = _now
			go = in_front and not threat and fmod(_now + (0.0 if slot == "arm_l" else 0.7), 1.6) < dt * 1.01
		if busting:
			s.block[slot] = false
			go = false
		if go and float(s.cd[slot]) <= 0.0 and float(s.stag) <= 0.0 and not s.aw.has(slot):
			s.cd[slot] = ARM_CD
			s.pc[slot] = int(s.pc[slot]) + 1
			s.aw[slot] = ARM_LAND
		if s.aw.has(slot):
			s.aw[slot] = float(s.aw[slot]) - dt
			if float(s.aw[slot]) <= 0.0:
				s.aw.erase(slot)
				_arm_lands(k, slot, q, tp, in_front, pos, fwd, chest)
	# ---- EMBLEM BUSTER: the gauge is full and any pilot presses {use} (not in the FINAL ATTACK window): the robot
	# plants its feet, flings its arms wide, the chest emblem charges, then a huge beam pours out of it.
	if not busting and float(s.gauge) >= 1.0 and int(s.open) != 2 and float(s.stag) <= 0.0:
		var who := 0
		for slot in SLOTS:
			var q := _pilot_of(s, slot)
			if q != 0 and int(pressed.get(q, 0)) & 8:
				who = q
		if who != 0:
			s.gauge = 0.0
			s.bust_t = 0.0
			s.bust_hit = false
			s.aw = {}
			s["bust_by"] = who
			_snd("st_final_charge", pos + Vector3.UP * 8.0, 2.0, 1.2)
			_fx("card", pos + Vector3.UP * 12.0, Vector3(who, k, 1.0), Color(1.0, 0.85, 0.25), 1.0, "EMBLEM BUSTER!!")
			_hero_vo(who, "sp")
			if labs != null:
				labs.count("busts")
	if float(s.bust_t) >= 0.0:
		s.bust_t = float(s.bust_t) + dt
		if float(s.bust_t) >= BUST_WIND:
			var bt := float(s.bust_t) - BUST_WIND
			var from := pos + Vector3.UP * 7.9 + fwd * 1.6
			var on := tp != 0 and int(K[tp].st) in [2, 3] and dist < BUST_R and (dist < 1.0 or Vector2(to.x, to.z).normalized().dot(Vector2(fwd.x, fwd.z)) > cos(deg_to_rad(28.0)))
			if not bool(s.bust_hit):
				s.bust_hit = true
				_snd("st_visor_beam", from, 2.6, 0.55)
				if on:
					_snd("st_final_boom", chest, 2.0, 1.1)
			if on:   # it pours its damage in over the beam's life, with a big hit at the start
				var dmg := BUST_DMG * (SUPER_POW if bool(s.sup) else 1.0)
				_damage_kaiju(tp, dmg * dt / BUST_T, int(s.get("bust_by", 0)))
				if fmod(bt, 0.25) < dt:
					_hit(chest, 2.0 if bt < dt * 1.5 else 0.9, "buster", int(s.get("bust_by", 0)), tp, Color(1.0, 0.85, 0.3))
					_fx("boom", chest + Vector3(randf_range(-1, 1), randf_range(-1, 1), randf_range(-1, 1)), Vector3.ZERO, Color(1.0, 0.85, 0.3), 2.2)
			if bt >= BUST_T:
				s.bust_t = -1.0
				if on:
					_act(k, "head", tp)
	# ---- head beam, shoulder cannon, leg stomps
	for slot in ["head", "cannon"]:
		var q := _pilot_of(s, slot)
		var cdv := BEAM_CD if slot == "head" else CANNON_CD
		var dmg := BEAM_DMG * (SUPER_POW if bool(s.sup) else 1.0) if slot == "head" else CANNON_DMG * (SUPER_CANNON if bool(s.sup) else 1.0)
		var from := pos + Vector3.UP * (10.3 if slot == "head" else 9.8) + (Vector3(-fwd.z, 0, fwd.x) * 1.6 if slot == "cannon" else Vector3.ZERO)
		var fire := false
		var aim := fwd
		if q != 0:
			fire = int(pressed.get(q, 0)) & 4 != 0
			var a: Vector3 = game.inputs.get(q, {}).get("a", fwd)
			aim = a.normalized() if a.length() > 0.1 else fwd
		elif tp != 0:
			fire = fmod(_now + (0.0 if slot == "head" else 1.1), cdv * 1.8) < dt * 1.01
			aim = (chest - from).normalized()
			dmg *= 0.6
		if fire and float(s.cd[slot]) <= 0.0 and float(s.bust_t) < 0.0:
			s.cd[slot] = cdv
			s.pc[slot] = int(s.pc[slot]) + 1
			var end := from + aim * 40.0
			var col := Color(0.4, 0.9, 1.0) if slot == "head" else Color(1, 0.75, 0.3)
			if tp != 0 and int(K[tp].st) in [2, 3]:
				if aim.angle_to(chest - from) < deg_to_rad(18.0) and from.distance_to(chest) < 45.0:
					end = chest
					_damage_kaiju(tp, dmg, q)
					_fx("boom", chest, Vector3.ZERO, col, 1.2 * (1.6 if slot == "cannon" and bool(s.sup) else 1.0))
					_snd("st_hit_boom", chest, 1.6)
					_hit(chest, 0.7, "beam", q, tp, col)
					_act(k, slot, tp)
			_fx("beam", from, end, col, (0.5 if slot == "head" else 0.35) * (2.2 if slot == "cannon" and bool(s.sup) else 1.0))
			_snd("st_visor_beam" if slot == "head" else "st_cannon", from, 1.7, 0.8 if slot == "cannon" and bool(s.sup) else 1.0)
	for slot in ["leg_l", "leg_r"]:
		var q := _pilot_of(s, slot)
		if q != 0 and int(pressed.get(q, 0)) & 4 and float(s.cd[slot]) <= 0.0:
			s.cd[slot] = 2.0
			s.pc[slot] = int(s.pc[slot]) + 1
			_fx("boom", pos + Vector3.UP * 0.4, Vector3.ZERO, Color(0.9, 0.8, 0.6), 2.0)
			_fx("dust", pos, Vector3.ZERO, Color(0.85, 0.78, 0.6), 1.2)
			_snd("st_robot_stomp", pos + Vector3.UP * 0.5, 1.8)
			_hit(pos + Vector3.UP, 0.8, "stomp", q, 0, Color(0.9, 0.8, 0.6))
			if tp != 0 and dist < 6.5 * tsc:
				_damage_kaiju(tp, 4.0, q)
				_act(k, slot, tp)
	# ---- the finisher: the final form is on its knees, the robot is SUPER, everyone presses together
	if tp != 0 and int(K[tp].st) == 3 and bool(s.sup):
		if int(s.open) != 2:
			s.open = 2
			s.press = {}
			s.down_t = 0.0
		s.down_t = float(s.down_t) + dt
		var pilots: Array = []
		for slot in SLOTS:
			var q := _pilot_of(s, slot)
			if q != 0:
				pilots.append(q)
				if int(pressed.get(q, 0)) & 8:
					s.press[q] = _now
		var ok := _sync_ok(s, pilots, SYNC_WIN)
		if not ok and float(s.down_t) >= FINISH_MAJORITY_AT and pilots.size() >= 2:
			var inwin := pilots.filter(func(q): return s.press.has(q) and _now - float(s.press[q]) <= SYNC_WIN)
			ok = inwin.size() * 2 > pilots.size()
		if ok:
			s.st = 3
			s.t = FINISH_ANIM
			s.open = 0
			s["fin_target"] = tp
			K[tp].fin = 1
			K[tp].t = FINISH_ANIM + 1.0
			for q in pilots:
				bump(finishers, q)
			_cap("FINAL ATTACK!!", "", Color(1.0, 0.85, 0.2), "st_vo_final")
			_snd("st_final_charge", pos + Vector3.UP * 10.0, 2.0)
			_fx("shot", K[tp].pos, Vector3(tp, k, 0), Color(1.0, 0.85, 0.3), FINISH_ANIM, "final")
			if labs != null:
				labs.note("finisher_at", _now)
	elif int(s.open) == 2:
		s.open = 0


func _arm_lands(k: int, slot: String, q: int, tp: int, in_front: bool, pos: Vector3, fwd: Vector3, chest: Vector3) -> void:
	var s: Dictionary = SQ[k]
	s.yoff = float(s.yoff) + (0.16 if slot == "arm_r" else -0.16)
	var other := "arm_l" if slot == "arm_r" else "arm_r"
	# the punch carries the robot's weight: it steps in (view.gd: the torso twists into it, the arm snaps out)
	s.pos = _clamp_city(pos + fwd * ARM_LUNGE, 4.0)
	var side := Vector3(-fwd.z, 0, fwd.x) * (1.4 if slot == "arm_r" else -1.4)
	var fist := pos + fwd * (5.2 + ARM_LUNGE) + side + Vector3.UP * 8.3
	if tp != 0 and in_front:
		fist = fist.lerp(chest, 0.35)   # (the impact where fist meets kaiju)
	if not in_front:
		_snd("st_robot_swing", fist, 1.5)
		s.last_arm[slot] = _now
		return
	var dmg := ARM_DMG * (1.0 if q != 0 else 0.6) * (SUPER_POW if bool(s.sup) else 1.0)
	if _now - float(s.last_arm[other]) < DOUBLE_T:
		dmg += DOUBLE_DMG
		_fx("pop", chest + Vector3.UP * 5.0, Vector3.ZERO, Color(0.3, 0.8, 1.0), 3.0, "DOUBLE PUNCH!")
		_snd("st_double_punch", fist, 2.0)
		_hit(fist, 1.8, "double", q, tp, Color(0.4, 0.85, 1.0))
		if labs != null:
			labs.count("doubles")
	else:
		_snd("st_robot_punch", fist, 1.8, randf_range(0.92, 1.08))
		_hit(fist, 1.1, "robot_punch", q, tp, Color(1, 0.95, 0.6))
	_damage_kaiju(tp, dmg, q)
	_fx("boom", fist, Vector3.ZERO, Color(1, 0.95, 0.6), 1.6)
	if labs != null:
		labs.count("arm_hits")
	s.last_arm[slot] = _now
	_act(k, slot, tp)


## A limb connected: if enough different limbs connect within BURST_T, the pilots were in sync: FULL BURST.
func _act(k: int, slot: String, tp: int) -> void:
	var s: Dictionary = SQ[k]
	s.act[slot] = _now
	if tp == 0 or _now - float(s.burst_t) < BURST_CD or not int(K[tp].st) in [2, 3]:
		return
	var piloted := 0
	for sl in SLOTS:
		if _pilot_of(s, sl) != 0:
			piloted += 1
	var need := clampi(piloted, 3, 4)
	var n := 0
	for sl in s.act:
		if _now - float(s.act[sl]) <= BURST_T and (piloted < 3 or _pilot_of(s, sl) != 0):
			n += 1
	if n < need:
		return
	s.burst_t = _now
	var at: Vector3 = (K[tp].pos as Vector3) + Vector3.UP * 7.0
	_cap("FULL BURST!!", "", Color(0.3, 0.85, 1.0), "st_vo_full_burst")
	_damage_kaiju(tp, BURST_DMG, _pilot_of(s, slot))
	for c in 5:
		_fx("boom", at + Vector3(sin(c * 1.9) * 3.0, c * 0.8 - 1.0, cos(c * 1.9) * 3.0), Vector3.ZERO, PAL[k % 2][c], 2.8)
	_snd("st_final_boom", at, 1.6, 1.25)
	_hit(at, 2.4, "burst", -1, tp, Color(0.4, 0.9, 1.0))
	_fx("shot", K[tp].pos, Vector3(tp, k, 0), Color(0.4, 0.9, 1.0), 1.6, "clash")
	if labs != null:
		labs.count("bursts")


func _robot_hit(k: int, dmg: float, from_dir: Vector3, by: int, fx := true) -> void:
	var s: Dictionary = SQ[k]
	if int(s.st) != 2 or float(s.sup_t) > 0.0:
		return
	var face := float(s.yaw) + float(s.yoff)
	var fwd := Vector3(-sin(face), 0, -cos(face))
	if from_dir.length() > 0.1 and fwd.dot(-from_dir) > 0.3:
		var blocks := 0
		var parry := false
		for arm in ["arm_l", "arm_r"]:
			if bool(s.block.get(arm, false)):
				blocks += 1
				if fx and _now - float(s.blk_t.get(arm, -9.0)) <= PARRY_T:
					parry = true
		if parry:   # just in time: the blow glances off and the kaiju reels (its attacks wait)
			s.parry_t = _now
			var guard := _pilot_of(s, "arm_l") if bool(s.block.get("arm_l", false)) else _pilot_of(s, "arm_r")
			var at: Vector3 = (s.pos as Vector3) + fwd * 3.0 + Vector3.UP * 9.0
			_fx("spark", at, -from_dir, Color(0.6, 0.95, 1.0), 3.0)
			_fx("boom", at, Vector3.ZERO, Color(0.6, 0.95, 1.0), 1.6)
			_snd("st_limb_lock", at, 2.2, 1.3)
			_hit(at, 1.5, "parry", guard, by, Color(0.6, 0.95, 1.0))
			if K.has(by):
				var cd: Array = K[by].cd
				for i in 3:
					cd[i] = maxf(float(cd[i]), 1.4)
			if labs != null:
				labs.count("parries")
			return
		if blocks > 0:
			dmg *= 1.0 - BLOCK_CUT * blocks
			if fx:
				_snd("st_limb_lock", (s.pos as Vector3) + fwd * 3.0 + Vector3.UP * 9.0, 1.8, 0.9)
				if labs != null:
					labs.count("blocks")
	s.hp = float(s.hp) - dmg
	if fx and dmg >= 3.0:   # the blow rocks it back a little
		s.yoff = float(s.yoff) + randf_range(-0.12, 0.12)
		s.pos = _clamp_city((s.pos as Vector3) + from_dir.normalized() * minf(dmg * 0.08, 0.8) if from_dir.length() > 0.1 else (s.pos as Vector3), 4.0)
	if by != 0:
		bump(dealt, by, dmg)
	if fx and dmg >= 3.0:
		_hit((s.pos as Vector3) + Vector3.UP * 8.0, clampf(dmg / 7.0, 0.6, 2.2), "robot_hit", by, -1, Color(1.0, 0.6, 0.3))
	if float(s.hp) <= 0.0:
		s.hp = 0.0
		s.st = 0
		s.ccd = COMBINE_CD
		s.open = 0
		s.sup = false
		s.aw = {}
		s.bust_t = -1.0
		_cap("DAI-YARDOH IS DOWN!", "", Color(0.95, 0.35, 0.25))
		_fx("boom", (s.pos as Vector3) + Vector3.UP * 6.0, Vector3.ZERO, Color(1.0, 0.5, 0.1), 5.0)
		_snd("st_robot_down", (s.pos as Vector3) + Vector3.UP * 6.0, 2.0)
		_snd_later(0.8, "st_vo_laugh", null, 0.9)   # the kaiju gloats
		var i := 0
		for slot in s.slots:
			var p = _pl(int(s.slots[slot]))
			if p != null:
				_park(p, false)
				var a := TAU * i / 6.0
				p.global_position = (s.pos as Vector3) + Vector3(cos(a) * 4.0, 1.0, sin(a) * 4.0)
				_knock(p, Vector3(cos(a), 0, sin(a)), 6.0, 1.5)
				i += 1
		if labs != null:
			labs.count("robot_broke")


# ================================================================== sync (server -> clients)

func _send_state() -> void:
	var ks: Array = []
	for pid in K:
		var k: Dictionary = K[pid]
		var wp := 0.0
		if int(k.wind) != 0 and float(k.beam_t) < 0.0:
			wp = 1.0 - float(k.wind_t) / maxf(float(k.wind_len), 0.01)
		ks.append([pid, int(k.st), snappedf(float(k.hp) / maxf(float(k.hpmax), 1.0), 0.01), snappedf(float(k.grow), 0.01), snappedf(float(k.yaw), 0.01),
			int(k.sw), int(k.br), KAIJU[int(k.nm)][0], int(k.sl), snappedf(float(k.t), 0.05), int(k.nm),
			int(k.form), int(k.wind), snappedf(wp, 0.02), snappedf(float(k.beam_a), 0.01) if float(k.beam_t) >= 0.0 else -9.0,
			float(k.air) > 0.0, kphase(k), int(k.sq)])
	var ss: Array = []
	for k in SQ.size():
		var s: Dictionary = SQ[k]
		var slots: Array = []
		var pcs: Array = []
		var blk: Array = []
		for slot in SLOTS:
			slots.append(int(s.slots.get(slot, 0)))
			pcs.append(int(s.pc.get(slot, 0)))
			blk.append(bool(s.block.get(slot, false)))
		var pips: Array = []
		if int(s.open) != 0:
			var who: Array = _present(s.ids) if int(s.open) == 1 else slots.filter(func(q): return q != 0 and _pl(q) != null)
			var win := SYNC_WIN if int(s.open) == 2 or float(s.open_t) < SYNC_LOOSEN else SYNC_WIN_LATE
			for q in who:
				pips.append([q, _hero_color(q).to_html(), s.press.has(q) and _now - float(s.press[q]) <= win])
		var face := float(s.yaw) + float(s.yoff)
		var sup := 2 if bool(s.sup) else (1 if float(s.sup_t) > 0.0 else 0)
		ss.append([int(s.st), snappedf(float(s.hp) / ROBOT_HP, 0.01), (s.pos as Vector3).snappedf(0.01), snappedf(face, 0.01), snappedf(float(s.lean), 0.01),
			slots, pcs, blk, int(s.open), pips, snappedf(float(s.t), 0.05), snappedf(float(s.walk), 0.05),
			sup, snappedf(1.0 - float(s.sup_t) / SUPER_T, 0.02) if sup == 1 else 0.0,
			snappedf(float(s.gauge), 0.02), snappedf(float(s.bust_t), 0.02), snappedf(minf(_now - float(s.parry_t), 9.0), 0.02),
			snappedf((s.vel as Vector2).dot(Vector2(-sin(face), -cos(face))) / ROBOT_SPEED, 0.02)])   # [14] gauge [15] buster time [16] since parry [17] forward speed
	var hs := {}
	for pid in HR:
		var h: Dictionary = HR[pid]
		var chg := clampf((float(h.hold) - HEAVY_T) / (HEAVY_FULL - HEAVY_T), 0.0, 1.0) if float(h.hold) >= HEAVY_T else -1.0
		# [squad, colour, special armed, MAX, move kind (MV_ANIM), move number, heavy charge (-1 none), invulnerable]
		hs[pid] = [int(h.sq), int(h.ci), float(h.sp) > 0.0, bool(h.sp_max) and float(h.sp) > 0.0, int(h.mv), int(h.mv_n),
			snappedf(chg, 0.05), _invuln(pid)]
	var d := {"k": ks, "s": ss, "h": hs, "ct": snappedf(_flat / maxf(city_total, 1.0), 0.005), "tg": CITY_TARGET,
		"rt": snappedf(_now, 0.01), "bt": BEAT, "ph": phase, "bn": _burning}
	_fx_all("_c_st", [d])


func _fx_all(method: String, args: Array) -> void:
	if not Net.dedicated:
		callv(method, args)
	var peers := multiplayer.get_peers()
	for pid in Net.audience():
		if pid != 1 and peers.has(pid):
			callv("rpc_id", [pid, method] + args)


## A telop (caption) on every screen, with a sting; vo = a shouted word over it ("" = the sting alone).
## Big one-word anime title cards only: never instructions.
func _cap(text: String, sub: String, c: Color, vo := "") -> void:
	if labs != null:
		labs.caption(text)
	_fx_all("_c_cap", [text, sub, c, vo])


## A one-off sound at a spot, on every client (reliable: a punch you landed must make its noise).
func _snd(ev: String, at: Vector3, size := 1.0, pitch := 1.0) -> void:
	_fx_all("_c_snd", [ev, at, size, pitch, false])


## A one-off interface sound (stingers) on every client.
func _snd_ui(ev: String, vol := 1.0) -> void:
	_fx_all("_c_snd", [ev, Vector3.ZERO, vol, 1.0, true])


var _later: Array = []   # [seconds left, event, where (null = interface), size, pitch] (server)

## A one-off sound t seconds from now (a voice line after the sting it answers). at = null: an interface sound.
func _snd_later(t: float, ev: String, at, size := 1.0, pitch := 1.0) -> void:
	if t <= 0.0:
		if at == null:
			_snd_ui(ev, size)
		else:
			_snd(ev, at, size, pitch)
		return
	_later.append([t, ev, at, size, pitch])


func _later_tick(dt: float) -> void:
	var due: Array = []
	for e in _later:
		e[0] = float(e[0]) - dt
		if float(e[0]) <= 0.0:
			due.append(e)
	for e in due:
		_later.erase(e)
		_snd_later(0.0, e[1], e[2], e[3], e[4])


## A hero's own line in their colour's voice (VOICE), from where they stand: "call" (their roll call), "sp" (their
## special's name), "kiai", "yatta", "nani". The second squad's voices sit a touch lower, so RED and BLACK don't
## sound like twins.
func _hero_vo(pid: int, line: String, delay := 0.0) -> void:
	var p = _pl(pid)
	if p == null or not HR.has(pid):
		return
	var sq := int(HR[pid].sq) % 2
	var ci := int(HR[pid].ci)
	var ev := ""
	match line:
		"call":
			ev = "st_vo_call_" + str(COLOR_NAMES[sq][ci]).to_lower()
		"sp":
			ev = "st_vo_sp_" + str(COLOR_NAMES[sq][ci]).to_lower()
		_:
			ev = "st_vo_%s_%s" % [VOICE[ci], line]
	if labs != null:
		labs.vo(COLOR_NAMES[sq][ci], line, ev)
	_snd_later(delay, ev, p.global_position + Vector3.UP * 1.4, 1.0, 0.96 if sq == 1 and ci != 5 else 1.0)


func _fx(kind: String, a: Vector3, b: Vector3, c: Color, size := 1.0, word := "") -> void:
	if labs != null:
		labs.count("fx_" + kind)
	_fx_all("_c_fx", [kind, a, b, c, size, word])


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_st(d: Dictionary) -> void:
	_cl = d
	if Net.lab == "sentai_net_client":
		lab_c["states"] = int(lab_c.get("states", 0)) + 1


@rpc("authority", "call_remote", "reliable")
func _c_cap(text: String, sub: String, c: Color, vo: String) -> void:
	if Net.lab == "sentai_net_client":
		lab_c["caps"] = int(lab_c.get("caps", 0)) + 1
		var seen: Array = lab_c.get("cap_list", [])
		seen.append(text)
		lab_c["cap_list"] = seen
	if Net.dedicated or game == null:
		return
	_ensure_view()
	view.caption(text, sub, c)
	if vo in ["st_defeat", "st_alarm"]:
		_play(vo, null)   # (a sting of its own)
		return
	_play("st_telop", null, 0.7 if vo != "" else 0.9)
	if vo != "":
		_play(vo, null, 0.9)


@rpc("authority", "call_remote", "reliable")
func _c_snd(ev: String, at: Vector3, size: float, pitch: float, ui: bool) -> void:
	if Net.dedicated or game == null or not is_inside_tree():
		return
	_play(ev, null if ui else at, size, pitch)


## Plays one sound on this peer (at = null: interface) and counts it (labs check the counts; Audio is muted
## or absent there).
func _play(ev: String, at, size := 1.0, pitch := 1.0) -> void:
	snd_n[ev] = int(snd_n.get(ev, 0)) + 1
	if at == null:
		Audio.ui(ev, size)
	else:
		Audio.at(ev, at, size, pitch)


@rpc("authority", "call_remote", "reliable")
func _c_fx(kind: String, a: Vector3, b: Vector3, c: Color, size: float, word: String) -> void:
	if Net.lab == "sentai_net_client":
		lab_c["fx_" + kind] = int(lab_c.get("fx_" + kind, 0)) + 1
	if Net.dedicated or game == null or not is_inside_tree():
		return
	_ensure_view()
	view.fx(kind, a, b, c, size, word)


var _cl_flat := {}     # building index -> true (shown flattened)


@rpc("authority", "call_remote", "reliable")
func _c_flat_all(list: Array) -> void:
	if Net.lab == "sentai_net_client":
		lab_c["flat_max"] = maxi(int(lab_c.get("flat_max", 0)), list.size())
	var want := {}
	for i in list:
		want[int(i)] = true
	if game != null and game.is_server:
		_cl_flat = want
		return
	for i in city.size():
		var f := want.has(i)
		if f != _cl_flat.has(i):
			_show_building(i, not f, true)
	_cl_flat = want


# ================================================================== client

func _ensure_view() -> void:
	if view == null and not Net.dedicated:
		view = View.new(self)


func _process(dt: float) -> void:
	if labs != null:
		labs.process(dt)
	elif Net.lab == "sentai_net_client" or Net.lab == "sentai_seed_client":
		labs = Labs.new(self)
	if Net.dedicated or game == null or _cl.is_empty():
		return
	_ensure_view()
	view.process(dt)


## Key chips for what you can do right now.
func prompt_for(player) -> String:
	if _cl.is_empty():
		return ""
	var me: int = player.peer_id
	for k in _cl.get("k", []):
		if int(k[0]) == me:
			match int(k[1]):
				0:
					return "{slap} claw · {use} tail sweep"
				2:
					return "{slap} claw · {use} %s · {jump} body slam" % ("BREATH BEAM" if int(k[11]) >= 2 else "sneeze")
			return ""
	var hs: Dictionary = _cl.get("h", {})
	var hd = hs.get(me, hs.get(str(me), null))
	if hd == null:
		return ""
	var ss: Array = _cl.get("s", [])
	if int(hd[0]) >= ss.size():
		return ""
	var s: Array = ss[int(hd[0])]
	if int(s[8]) == 1:
		return "{use} GATTAI! together"
	if int(s[8]) == 2:
		return "{use} FINAL ATTACK! together"
	if int(s[0]) in [1, 2, 3]:
		var slots: Array = s[5]
		var j := slots.find(me)
		var bust := "{use} EMBLEM BUSTER · " if s.size() > 14 and float(s[14]) >= 1.0 and int(s[0]) == 2 else ""
		match SLOTS[j] if j >= 0 else "":
			"leg_l", "leg_r":
				return bust + "%s: {move} walk (agree!) · {slap} stomp" % SLOT_NAMES[SLOTS[j]]
			"arm_l", "arm_r":
				return bust + "%s: {slap} punch · {grab} guard" % SLOT_NAMES[SLOTS[j]]
			"head":
				return bust + "HEAD: {slap} visor beam"
			"cannon":
				return bust + "CANNON: {slap} fire"
		return ""
	if bool(hd[2]):
		return "{slap} %s %s!" % [COLOR_NAMES[int(hd[0]) % 2][int(hd[1])], SPECIALS[int(hd[1])]]
	return "{slap} punch (hold: heavy) · {grab} blaster · {crouch} roll · {use} pose"


# ================================================================== bots (server)

func _pulse(t: float, period: float, off: float) -> bool:
	return fmod(t + off, period) < 0.1


## Pseudo-random jitter for a bot's sync press on beat n (the same for the whole beat).
func _jit(pid: int, n: int, span: float) -> float:
	var h := absi(hash(Vector2i(pid, n))) % 1000
	return span * float(h) / 1000.0


func bot_input(pid: int, t: float) -> Dictionary:
	var p = _pl(pid)
	if p == null or phase != "play":
		return {}
	t = _now
	var off := float(pid % 7) * 0.31
	if labs != null:
		var o = labs.bot_override(pid)
		if o != null:
			return o
	if K.has(pid):
		return _bot_kaiju(pid, p, t, off)
	if HR.has(pid):
		return _bot_hero(pid, p, t, off)
	return {}


func _bot_kaiju(pid: int, p, t: float, off: float) -> Dictionary:
	var k: Dictionary = K[pid]
	var b := 0
	var m := Vector2.ZERO
	var aim: Vector3 = p.aim_flat
	if int(k.st) == 0:
		var tgt := _nearest_building(p.global_position)
		var hero = _nearest_small_hero(p.global_position)
		var goal := Vector3.ZERO
		if hero != null and hero.global_position.distance_to(p.global_position) < 2.6:
			goal = hero.global_position
			b |= 4 if _pulse(t, 0.7, off) else 0
		elif tgt >= 0:
			goal = city[tgt].p
			if _bdist(tgt, p.global_position) < 1.8:
				b |= 4 if _pulse(t, 0.8, off) else 0
		var near := 0
		for h in _small_heroes():
			if _pl(h).global_position.distance_to(p.global_position) < 3.4:
				near += 1
		if near >= 2:
			b |= 8 if _pulse(t, 1.0, off) else 0
		var d: Vector3 = goal - p.global_position
		m = _steer(p.global_position, Vector2(d.x, d.z).limit_length(1.0)) if Vector2(d.x, d.z).length() > 1.2 else Vector2.ZERO
		aim = Vector3(d.x, 0, d.z).normalized() if Vector2(d.x, d.z).length() > 0.1 else aim
	elif int(k.st) == 2:
		var pos: Vector3 = k.pos
		var fin := int(k.form) >= 2
		var robot := -1
		var rd := INF
		for i in SQ.size():
			if int(SQ[i].st) == 2:
				var dd := ((SQ[i].pos as Vector3) - pos).length()
				if dd < rd:
					rd = dd
					robot = i
		# Fight or wreck, decided from the state of the fight (docs/designs/bots.md; it used to be a coin of a "mood"
		# per match, which decided most matches): the city nearly down -> go for the win; the robot on top of it ->
		# hit back while it can take it; losing the brawl -> break off and wreck; the robot far -> wreck. A change of
		# plan sticks for a few seconds (quicker for a sharp kaiju).
		var fight := _bot_kaiju_fights(pid, k, robot, rd, t)
		if fight:
			var to: Vector3 = (SQ[robot].pos as Vector3) - pos
			m = Vector2(to.x, to.z).normalized() if rd > 7.0 else Vector2.ZERO
			aim = to.normalized()
			b |= 4 if _pulse(t, 1.6, off) and rd < 9.5 else 0
			b |= 8 if _pulse(t, 2.0, off) and rd < (24.0 if fin else 15.0) else 0
			b |= 1 if _pulse(t, 2.5, off + 0.5) and rd < 8.0 else 0
		else:
			var tgt := _nearest_building(pos + Vector3(-sin(float(k.yaw)), 0, -cos(float(k.yaw))) * 6.0)
			if tgt >= 0:
				var to: Vector3 = (city[tgt].p as Vector3) - pos
				m = Vector2(to.x, to.z).limit_length(1.0)
				aim = to.normalized()
				b |= 8 if _pulse(t, 3.0, off) and to.length() < (20.0 if fin else 14.0) else 0
				b |= 4 if _pulse(t, 1.4, off) and to.length() < 7.0 else 0
	return {"m": m, "r": m, "a": aim, "b": b}


func _bot_kaiju_fights(pid: int, k: Dictionary, robot: int, rd: float, t: float) -> bool:
	var sk := BotBrain.skill(pid)
	var share := _flat / maxf(city_total, 1.0)
	var mine := float(k.hp) / maxf(float(k.hpmax), 1.0)
	var theirs := float(SQ[robot].hp) / ROBOT_HP if robot >= 0 else 1.0
	var mode := str(k.get("bmode", "wreck"))
	var want := mode
	if robot < 0 or rd > 18.0 or CITY_TARGET - share < 0.1:
		want = "wreck"   # nothing to fight, or the city's nearly down: finish it
	elif mine < 0.4 and theirs > mine:
		want = "wreck"   # losing the brawl: break off, every building still counts
	elif rd < 10.0:
		want = "fight"   # it's on me: hit back (ignoring it is free damage)
	elif rd > 12.0:
		want = "wreck"
	if want != mode and t - float(k.get("bmode_t", -99.0)) > lerpf(4.5, 1.5, sk):
		k["bmode"] = want
		k["bmode_t"] = t
		mode = want
	return mode == "fight"


func _bot_hero(pid: int, p, t: float, off: float) -> Dictionary:
	var h: Dictionary = HR[pid]
	var s: Dictionary = SQ[int(h.sq)]
	var b := 0
	var m := Vector2.ZERO
	var aim: Vector3 = p.aim_flat
	var sync_press := func() -> int:
		var n := int(t / BEAT)
		var j := _jit(pid, n, 1.25)
		var ph := fmod(t, BEAT)
		return 8 if ph >= j and ph < j + 0.12 else 0
	if _pilot_sq(pid) >= 0:
		var tp := _target_of(int(h.sq))
		var slot: String = ""
		for sl in s.slots:
			if int(s.slots[sl]) == pid:
				slot = sl
		if tp == 0:
			return {"m": Vector2.ZERO, "b": 0}
		var to: Vector3 = (K[tp].pos as Vector3) - (s.pos as Vector3)
		var dist := Vector2(to.x, to.z).length()
		if int(K[tp].st) == 3:
			return {"m": Vector2.ZERO, "b": sync_press.call()}
		# Every ~7 s the pilots try to hit together (a FULL BURST, about one try in two works); otherwise their
		# own rhythm.
		var cue := fmod(t, 7.0) < 0.12 + _jit(pid, int(t / 7.0), 0.5)
		var reach := ARM_REACH * (1.2 if int(K[tp].form) >= 2 else 1.0)
		match slot:
			"leg_l", "leg_r":
				m = Vector2(to.x, to.z).normalized() * 0.9 if dist > reach - 2.5 else Vector2.ZERO
				b |= 4 if cue and dist < 7.0 else 0
			"arm_l", "arm_r":
				var kk: Dictionary = K[tp]
				var wind := int(kk.wind) in [1, 3] and float(kk.beam_t) < 0.0
				var wp := 1.0 - float(kk.wind_t) / maxf(float(kk.wind_len), 0.01)
				if wind and dist < reach + 4.0:
					# guard as the blow comes: a quick reader gets the PARRY (pressed < PARRY_T before it lands)
					var react := 0.25 + _jit(pid, int(kk.sw) + int(kk.sl) * 7, 0.6)
					b |= 2 if wp >= react else 0
				else:
					var o := 0.0 if slot == "arm_r" else (0.65 if int(t / 5.2) % 3 != 0 else 0.05)
					b |= 4 if (_pulse(t, 1.4, o) or cue) and dist < reach else 0
			"head", "cannon":
				aim = ((K[tp].pos as Vector3) + Vector3.UP * 6.0 - ((s.pos as Vector3) + Vector3.UP * 10.0)).normalized()
				b |= 4 if _pulse(t, 2.4 if slot == "head" else 1.6, off) or cue else 0
		# the EMBLEM gauge is full: the head (or whoever's first) calls it when the kaiju is in front and close
		if float(s.gauge) >= 1.0 and float(s.bust_t) < 0.0 and dist < BUST_R * 0.8:
			var first := ""
			for sl in SLOTS:
				if first == "" and _pilot_of(s, sl) != 0:
					first = sl
			if slot == first and _pulse(t, 0.5, off):
				b |= 8
		return {"m": m, "r": m, "a": aim, "b": b}
	if int(s.open) == 1:
		if labs != null and labs.out_of_sync(s):
			# (lab) out of sync: everyone presses on their own 3 s cycle, spread out
			var ph := fmod(t + float(int(h.ci)) * 0.7, 3.0)
			return {"m": Vector2.ZERO, "a": aim, "b": 8 if ph < 0.1 else 0}
		return {"m": Vector2.ZERO, "a": aim, "b": sync_press.call()}
	var kp := 0
	var kd := INF
	for q in K:
		var kb = _pl(q)
		if kb != null and int(K[q].st) == 0:
			var dd: float = kb.global_position.distance_to(p.global_position)
			if dd < kd:
				kd = dd
				kp = q
	if kp != 0:
		var kb = _pl(kp)
		var d: Vector3 = kb.global_position - p.global_position
		var flat := Vector2(d.x, d.z).length()
		if float(p.knocked) > 0.0:   # flung: UKEMI as soon as a person would (a quick one or a slow one)
			if float(h.ko_t) > 0.15 + _jit(pid, int(t / 3.0), 0.35):
				b |= 1 if fmod(t, 0.2) < 0.1 else 0
			return {"m": Vector2.ZERO, "r": Vector2.ZERO, "a": aim, "b": b}
		var wp := _route(pid, p.global_position, kb.global_position)   # (round the block when one's in the way)
		var dw := Vector2(wp.x - p.global_position.x, wp.z - p.global_position.z)
		m = _steer(p.global_position, dw.limit_length(1.0) if wp == kb.global_position else dw.normalized()) if flat > 1.6 else Vector2.ZERO
		aim = Vector3(d.x, 0, d.z).normalized()
		var airborne := float(K[kp].air) > 0.0
		# the tail sweep winds up: roll out of it (most of the time)
		if int(K[kp].wind) == 5 and flat < 4.6 and float(h.roll_cd) <= 0.0 and _jit(pid, int(K[kp].sl), 1.0) < 0.75:
			var away := Vector2(-d.x, -d.z).normalized()
			return {"m": away, "r": away, "a": aim, "b": 256}
		var cyc := fmod(t + off * 2.3, 7.0)
		if cyc < 0.8 and flat < 2.8 and not airborne:
			b |= 4 if cyc < 0.7 else 0   # hold: the HEAVY, let go at 0.7 s
		elif cyc >= 3.5 and cyc < 4.0 and flat < 3.4 and not airborne:
			b |= 1 if cyc < 3.6 else 0   # jump ...
			b |= 4 if cyc >= 3.78 and cyc < 3.86 else 0   # ... and DIVE KICK
		elif flat < (2.7 if airborne else 2.2):
			b |= 4 if _pulse(t, 0.36, off) else 0
		elif flat > 3.8 and flat < BLAST_R - 1.0:
			b |= 2   # the blaster on the way in
			var chest3: Vector3 = kb.global_position + Vector3.UP * 0.3 - (p.global_position + Vector3.UP * 0.5)
			aim = chest3.normalized()
		if bool(h.sp > 0.0) and flat < (8.0 if int(h.ci) in [2, 4, 5] else 3.5):
			b = (b & ~2) | (4 if _pulse(t, 0.3, off) else 0)
		# pose: after a chain (MAX special) or now and then
		var after_chain: bool = t - float(h.combo_t) < 1.2
		if kd < 6.0 and float(h.pose_cd) <= 0.0 and float(h.sp) <= 0.0 and (after_chain or fmod(t + off * 3.0, 4.0) < 0.1):
			b |= 8
		if labs != null and Net.lab == "sentai_net" and not h.has("posed_at") and t > 4.0:
			b |= 8   # (lab) pose once early so the client hears st_pose_boom
	else:
		for q in K:
			if int(K[q].st) in [1, 2, 3, 5]:
				var d: Vector3 = (K[q].pos as Vector3) - p.global_position
				var want := d.normalized() * (d.length() - 9.0)
				m = _steer(p.global_position, Vector2(want.x, want.z).limit_length(1.0)) if absf(d.length() - 9.0) > 1.5 else Vector2.ZERO
				aim = Vector3(d.x, 0, d.z).normalized()
				if d.length() < 11.0 and int(K[q].st) == 2:
					b |= 4 if _pulse(t, 0.6, off) else 0
	return {"m": m, "r": m, "a": aim, "b": b}


## Where a bot on foot heads to reach `goal`: straight there when no standing building is in the way, else the
## street corner that starts the shortest walk round the blocks. (2026-12-05: heroes walked straight at a kaiju
## behind a block; _steer's probe then turned them back and forth against the wall for good, sentai_foot timed
## out about one run in four.) The streets between the blocks are always clear, so a walk between two corners is
## the Manhattan distance along them; only the legs from you to a corner and from a corner to the goal are checked.
const STREETS := [-30.0, -18.0, -6.0, 6.0, 18.0, 30.0]   # the street lines (x and z), between the blocks
const ROUTE_R := 0.45          # a body's half-width and a little: narrower gaps between buildings don't count
const ROUTE_EVERY := 0.4       # seconds between route picks (per bot)
var _routes := {}              # pid -> [time picked, waypoint]


func _route(pid: int, from: Vector3, goal: Vector3) -> Vector3:
	var r: Array = _routes.get(pid, [])
	if not r.is_empty() and _now >= float(r[0]) and _now - float(r[0]) < ROUTE_EVERY and ((r[1] as Vector3) - from).length() > 1.0:
		return r[1]
	_routes.erase(pid)
	if _clear_line(from, goal):
		return goal
	var to := goal
	var best := INF
	var gs: Array = _corners(goal).filter(func(g): return _clear_line(g, goal))
	for g in gs:   # (a street point the goal can be reached from, and I can walk straight to it)
		var d0: float = Vector2(g.x - from.x, g.z - from.z).length() + Vector2(goal.x - g.x, goal.z - g.z).length()
		if d0 < best and _clear_line(from, g):
			best = d0
			to = g
	for c in _corners(from):
		if Vector2(c.x - from.x, c.z - from.z).length() < 1.5 or not _clear_line(from, c):
			continue
		for g in gs:
			var d: float = Vector2(c.x - from.x, c.z - from.z).length() + absf(g.x - c.x) + absf(g.z - c.z) + Vector2(goal.x - g.x, goal.z - g.z).length()
			if d < best:
				best = d
				to = c
	if to != goal:
		_routes[pid] = [_now, to]
	return to


## The street points round a point: every crossing within a block of it (up to 3 x 3), and the nearest point on
## each street line beside it (straight out of an alley onto the street).
func _corners(at: Vector3) -> Array:
	var out: Array = []
	for x in STREETS:
		if absf(x - at.x) <= BLOCK + 0.5:
			out.append(Vector3(x, at.y, clampf(at.z, STREETS[0], STREETS[-1])))
			for z in STREETS:
				if absf(z - at.z) <= BLOCK + 0.5:
					out.append(Vector3(x, at.y, z))
	for z in STREETS:
		if absf(z - at.z) <= BLOCK + 0.5:
			out.append(Vector3(clampf(at.x, STREETS[0], STREETS[-1]), at.y, z))
	return out


## No standing building within ROUTE_R of the walk from a to b (a building you're already closer to than that,
## pressed against its wall, counts only as close as you are: sliding along it is fine, going nearer isn't).
func _clear_line(a: Vector3, b: Vector3) -> bool:
	for i in city.size():
		var c: Dictionary = city[i]
		if not c.up:
			continue
		var rr := minf(ROUTE_R, minf(_bdist(i, a), _bdist(i, b)) - 0.02)
		if rr < 0.0:
			continue   # (one end inside its footprint: rubble, or the goal itself stands against it)
		var p: Vector3 = c.p
		var h: Vector3 = (c.s as Vector3) * 0.5 + Vector3(rr, 0, rr)
		if _seg_box(Vector2(a.x - p.x, a.z - p.z), Vector2(b.x - p.x, b.z - p.z), Vector2(h.x, h.z)):
			return false
	return true


## Does the segment a-b cross the box |x| < h.x, |y| < h.y? (slab test)
static func _seg_box(a: Vector2, b: Vector2, h: Vector2) -> bool:
	var t0 := 0.0
	var t1 := 1.0
	var d := b - a
	for k in 2:
		if absf(d[k]) < 0.000001:
			if absf(a[k]) >= h[k]:
				return false
			continue
		var u := (-h[k] - a[k]) / d[k]
		var v := (h[k] - a[k]) / d[k]
		t0 = maxf(t0, minf(u, v))
		t1 = minf(t1, maxf(u, v))
		if t0 > t1:
			return false
	return true


## Bots walk the streets: a building right ahead turns the move toward whichever side is clear.
func _steer(from: Vector3, m: Vector2) -> Vector2:
	if m.length() < 0.1:
		return m
	var d := m.normalized()
	for ang in [0.0, 0.8, -0.8, 1.5, -1.5, 2.3, -2.3]:
		var r := d.rotated(ang)
		var probe := from + Vector3(r.x, 0, r.y) * 1.4
		var clear := true
		for i in city.size():
			if city[i].up and _bdist(i, probe) < 0.55:
				clear = false
				break
		if clear:
			return r * m.length()
	return m


func _nearest_building(at: Vector3) -> int:
	var best := -1
	var bd := INF
	for i in city.size():
		if city[i].up:
			var d := _bdist(i, at)
			if d < bd:
				bd = d
				best = i
	return best


func _nearest_small_hero(at: Vector3):
	var best = null
	var bd := INF
	for h in _small_heroes():
		var hp = _pl(h)
		var d: float = hp.global_position.distance_to(at)
		if d < bd:
			bd = d
			best = hp
	return best


# ================================================================== results

func extra_results() -> Array:
	var lines: Array = []
	award(lines, dealt, "Hero of the Episode: %s (%d damage)", "fame")
	award(lines, smashed, "Kaiju of the Week: %s (%d buildings)", "fame")
	award(lines, specials, "Special Move Showoff: %s (%d specials)", "fame")
	award(lines, combos, "Launch Master: %s (%d launchers)", "fame")
	award(lines, flung, "Hero Flinger: %s (%d heroes flung)", "fame")
	award(lines, collateral, "Collateral Damage: %s (%d buildings stepped on)", "shame")
	award(lines, trips, "Two Left Feet: %s (%d trips)", "shame")
	lines.append(city_name())   # (the card's details, hold Tab: a good city can be played again with --sentai-seed)
	return lines


func round_lines() -> Array:
	return []


func unstuck_allowed(p) -> String:
	if p.freeze:
		return "you're inside something big"
	return ""


## (sentai_seed_net) a --join client's report: [seed, layout hash, built hash].
@rpc("any_peer", "call_remote", "reliable")
func _lab_seed_rep(s: int, lh: String, bh: String) -> void:
	if multiplayer.is_server() and Net.lab == "sentai_seed_net" and labs != null:
		labs.seed_rep(multiplayer.get_remote_sender_id(), [s, lh, bh])


@rpc("any_peer", "call_remote", "reliable")
func _s_net_report(d: Dictionary) -> void:
	if not multiplayer.is_server() or Net.lab != "sentai_net" or labs == null:
		return
	labs.net_report(multiplayer.get_remote_sender_id(), d)
