extends "res://scripts/modes/round_mode.gd"
## DEADLINE: co-op wave survival on Floor 13 of SmuckCorp Tower (design: docs/designs/wave_survival.md).
## Adult re-theme (owner, 2026-12-05): Floor 13 is SmuckCorp Biodefense's R&D floor; a trial compound got out
## and the staff turned. Real firearms, perks from the lab's drinks / pills / stims machines, a black-budget
## weapons crate, THE AUGMENTOR (Pack-a-Punch). Third-person, over-the-shoulder camera.
## Each round is an hour of the working day. Survive 9 to 5, then get in the elevator to clock out
## (or stay for overtime). One match is one work shift.
##
## Files: game.gd (this: rules, money, weapons, downs, rounds, HUD, prompts, bots, labs),
## crowd.gd (the infected: server arrays + a 10 Hz packet + client visuals), floor.gd (the map),
## gunlook.gd (the gun models), stings.gd (round music stings). (The code still calls the infected
## "coworkers" and THE AUGMENTOR "the copier".)
##
## It extends the kit's round_mode.gd for META / the card / smoke-test plumbing, but runs its own
## round machine: rounds are hours, not a best of 3.

const META := {
	"id": "deadline",
	"name": "DEADLINE",
	"type": "Co-op",
	"quick": false,
	"length": "LONG",   # endless rounds (CoD-style): a long game in the vote menu; plain Random skips it
	"music": "tense",   # (the shared tense set: Volatile Reaction / Cut and Run, Kevin MacLeod CC BY; not the party set)
	"players": [1, 16],
	"author": "Claude",
	"card": {
		"goal": "Floor 13, SmuckCorp Biodefense: the trial went wrong and the staff turned. Hold out hour by hour; the elevator out comes at 5 PM, then every 2nd hour.",
		"how": [
			"{grab} fires, {slap|rotate} aims down sights, {reload} reloads, {rotate|vote} swaps guns, {grab|slap} melees up close, {vote|sprint} throws a frag, middle click swaps shoulders. Hits pay $10; headshot and melee kills pay most.",
			"Aim at a button and press {use}: the chip under your crosshair says what it does and what it costs. Doors and debris open rooms (start in the Cubicle Farm, work outward); wall guns sell ammo too.",
			"Perk machines sell drinks, pills and stims (4 max, lost when downed). The BLACK BUDGET crate rolls a random weapon. THE AUGMENTOR upgrades yours. They need the BREAKER (IT Closet), like the red trap buttons.",
			"The infected climb in through windows: stand at one and hold {use} to board it up (+$10 a board; the missing boards glow). Hold {use} on a downed friend to revive, {crouch} drags. Downed, you fight on with a pistol; bled out, you watch a teammate ({grab} / {slap} switch) until the next hour.",
			"At 5 PM the elevator arrives (the panel over its doors counts down): get in and press CLOCK OUT to cash out, or stay for overtime (more pay, more danger); it comes back every 2nd hour.",
			"Early hours are slow walkers; runners and sprinters come later. Between hours you get about 20 s (the timer by the clock). Glowing drops are power-ups. Every 4th hour is a CONTAINMENT BREACH. Ends when everyone is down.",
		],
		"tip": "The elevator leaves at 5. Nobody said you had to wait for Kevin.",
		"team": "Co-op: everyone vs the infected",
		"score": "Survive hour by hour; CLOCK OUT in the elevator to cash out. All down: shift over.",
		"controls": [["{move}", "Move"], ["{grab}", "Fire"], ["{slap|rotate}", "Aim down sights"], ["{reload}", "Reload"],
			["{rotate|vote}", "Swap guns"], ["{grab|slap}", "Melee (up close)"], ["{vote|sprint}", "Throw a frag"],
			["{use}", "Buy, board up, revive (hold)"]],
	},
	# Pre-match SETTINGS (docs/designs/prematch_screen.md 4.2), read with setting(id) on the server.
	"settings": [
		{"id": "perks", "label": "PERKS", "default": "shuffle", "choices": [["shuffle", "SHUFFLED"], ["fixed", "CLASSIC"]], "applies": "level",
			"help": "SHUFFLED: the perk machines swap spots every shift. CLASSIC: the same spots every time."},
		{"use": "level", "help": "GENERATED: a new seed every shift (where the box starts, the perk spots). CLASSIC: the classic floor."},
		{"use": "bots", "label": "FILL SQUAD", "help": "Filler coworkers top the squad up to 4."},
	],
	"shot_cam": "0,62,36,0,0,-8",
	"labs": ["deadline_down", "deadline_scale", "deadline_path", "deadline_box", "deadline_trap", "deadline_shift", "deadline_egg", "deadline_buttons", "deadline_cod", "deadline_pad", "deadline_human", "deadline_human_lag", "deadline_spectate", "deadline_elevator", "deadline_box_start", "deadline_perk_shuffle", "deadline_perk_fixed", "deadline_minimap", "deadline_settings", "deadline_gunfeel"],
}

const Floor = preload("res://games/deadline/floor.gd")
const Profiles = preload("res://scripts/feel/profiles.gd")
const BotBrain = preload("res://scripts/bot_brain.gd")   # per-bot skill (docs/designs/bots.md)
const Crowd = preload("res://games/deadline/crowd.gd")
const Grid = preload("res://games/deadline/grid.gd")
const Fx = preload("res://scripts/fx.gd")
const Audio = preload("res://scripts/audio.gd")
const Models = preload("res://scripts/models.gd")
const Interp = preload("res://scripts/interp.gd")   # where bodies are drawn (physics interpolation)
const LevelSeed = preload("res://scripts/procgen/level_seed.gd")
const WF = preload("res://scripts/feel/weapon_feel.gd")         # shooter handling tables (recoil, classes, stages, spread)
const Recoil = preload("res://scripts/feel/recoil.gd")
const Hitmarker = preload("res://scripts/feel/hitmarker.gd")
const LocalShot = preload("res://scripts/feel/local_shot.gd")

# ------------------------------------------------------------------ tuning
const START_MONEY := 500
const HITS := 3                 # hits before you go down
const REGEN_T := 4.0            # no hits for this long = health back
const BLEED_T := 30.0
const REVIVE_T := 4.0
const REVIVE_R := 1.6
const BREAK_T := 60.0           # (owner 2026-12-06: "minimum 60 seconds between deadline levels"; was 22 s, before
                                # that CoD's ~10 s. Time to buy, rebuild, revive and move. A countdown by the HUD clock, ticks at 5 s, a bell)
const FIRST_BREAK := 30.0      # (owner 2026-12-06: 30 s before the first round)
const BOT_READY_T := 6.0        # a squad of only bots (labs, a solo bot match) starts the next hour this far into it
const SPAWN_DELAY := 2.0        # (CoD: 2 s between spawns in round 1, x0.95 a round, never under SPAWN_MIN)
const SPAWN_MIN := 0.1
const CAP := 24
const BOARD_T := 0.9            # seconds per board you put back
const BOARD_CAP := 200          # $ per round per player from boards
const HIT_PAY := 10
## CoD: +10 a hit; a kill pays 50 (body), 100 (headshot), 130 (melee). Thrown junk pays 100 (our physics twist).
const KILL_PAY := {"gun": 50, "head": 100, "prop": 100, "melee": 130, "trap": 50, "boom": 50}
const HEAD_X := 2.0             # headshot damage
const BOT_HEAD := 0.2           # bots (no camera): this share of their shots are headshots

## Weapons (CoD-style: a magazine and a reserve, {reload} moves one into the other; an upgrade doubles both):
## dmg, cooldown, mag (-1 = never runs out: melee, the chainsaw), res (reserve; 0 = no reloads: throwables),
## rl (reload seconds), kind, price (wall), refill (ammo at the same wall), rng (hitscan reach, default 26 m).
## Adult re-theme (owner, 2026-12-05): real firearms, generic designations (no brand names). Zombie HP is
## 100 + 60 a round, so: the pistol is a 3-shot body kill at round 1 (game feel guide 2026-12-07: 1-3 hits early;
## dmg 30 -> 34, it was 4), wall guns carry rounds 3-8, the box
## heavies and the wonder weapons carry the late game; an upgrade (THE AUGMENTOR) doubles the damage.
const WEAPONS := {
	"P9 PISTOL": {"dmg": 34.0, "cd": 0.22, "mag": 12, "res": 84, "rl": 1.3, "kind": "line", "push": 1.5},
	# wall guns
	"KR-45 SMG": {"dmg": 38.0, "cd": 0.075, "mag": 30, "res": 180, "rl": 1.9, "kind": "line", "push": 1.0, "rng": 22.0, "price": 500, "refill": 250},
	"BR-3 BURST": {"dmg": 70.0, "cd": 0.42, "mag": 30, "res": 180, "rl": 2.2, "kind": "burst", "push": 1.5, "price": 750, "refill": 375},
	"12G PUMP": {"dmg": 55.0, "cd": 0.85, "mag": 6, "res": 42, "rl": 3.0, "kind": "pellets", "push": 3.5, "pellets": 8, "price": 1000, "refill": 500},
	"AR-7 RIFLE": {"dmg": 80.0, "cd": 0.11, "mag": 30, "res": 210, "rl": 2.2, "kind": "line", "push": 1.6, "pierce": 2, "price": 1200, "refill": 600},
	"DMR-14 MARKSMAN": {"dmg": 260.0, "cd": 0.45, "mag": 10, "res": 60, "rl": 2.6, "kind": "line", "push": 4.0, "pierce": 4, "rng": 45.0, "price": 1500, "refill": 750},
	"MK-40 LMG": {"dmg": 85.0, "cd": 0.09, "mag": 100, "res": 300, "rl": 4.5, "kind": "line", "push": 1.8, "pierce": 2, "price": 1750, "refill": 875},
	# (round 3: not a gun any more, see _nade_press: the wall in Reception sells a full pack at "price")
	"FRAG GRENADES": {"dmg": 380.0, "cd": 0.8, "mag": 3, "res": 0, "rl": 0.0, "kind": "nade", "push": 9.0, "price": 250, "refill": 250},
	"MACHETE": {"dmg": 520.0, "cd": 0.55, "mag": -1, "res": 0, "rl": 0.0, "kind": "club", "push": 11.0, "price": 1500, "refill": 0},
	# Black Budget crate rolls (box only)
	".50 HAND CANNON": {"dmg": 300.0, "cd": 0.5, "mag": 6, "res": 36, "rl": 2.4, "kind": "line", "push": 8.0, "pierce": 3},
	"FLAMETHROWER": {"dmg": 22.0, "cd": 0.08, "mag": 120, "res": 240, "rl": 3.0, "kind": "cone", "push": 2.5},
	"MINIGUN": {"dmg": 70.0, "cd": 0.05, "mag": 150, "res": 450, "rl": 5.0, "kind": "line", "push": 1.6, "pierce": 2},
	"ROCKET LAUNCHER": {"dmg": 900.0, "cd": 1.1, "mag": 1, "res": 12, "rl": 2.4, "kind": "rocket", "push": 12.0},
	"CHAINSAW": {"dmg": 45.0, "cd": 0.1, "mag": -1, "res": 0, "rl": 0.0, "kind": "shred", "push": 2.0},
	"BEEPER DECOY": {"dmg": 520.0, "cd": 1.0, "mag": 1, "res": 2, "rl": 1.0, "kind": "nade", "push": 10.0},
	"SONIC CANNON": {"dmg": 3.0, "cd": 0.1, "mag": 80, "res": 160, "rl": 2.0, "kind": "speaker", "push": 8.5},
	"FLARE GUN": {"dmg": 0.0, "cd": 0.1, "mag": 150, "res": 300, "rl": 1.5, "kind": "laser", "push": 0.0},
	"DUD GRENADE": {"dmg": 1.0, "cd": 0.5, "mag": 1, "res": 0, "rl": 0.0, "kind": "trophy", "push": 0.5},
	# the wonder weapons (CoD's Ray Gun / Thundergun spot): lab prototypes
	"THE MELTDOWN": {"dmg": 450.0, "cd": 0.7, "mag": 20, "res": 60, "rl": 2.6, "kind": "coffee", "push": 6.0},
	"RIPSAW DISC": {"dmg": 260.0, "cd": 1.7, "mag": 4, "res": 8, "rl": 1.6, "kind": "fax", "push": 7.0},
}
## Gunshots by weapon (audio/dl_*, tools/gen_combat_sfx.py): [event, pitch, size]. An upgrade fires lower
## and louder. The machete, throwables, the flare and the chainsaw keep their own sounds.
const GUN_SFX := {"P9 PISTOL": ["dl_pistol", 1.0, 0.9], "KR-45 SMG": ["dl_smg", 1.0, 0.8], "MINIGUN": ["dl_minigun", 1.0, 0.95],
	"BR-3 BURST": ["dl_rifle", 1.08, 0.95], "AR-7 RIFLE": ["dl_rifle", 1.0, 1.0], "MK-40 LMG": ["dl_rifle", 0.86, 1.15],
	"DMR-14 MARKSMAN": ["dl_sniper", 1.0, 1.3], "12G PUMP": ["dl_shotgun", 1.0, 1.15], ".50 HAND CANNON": ["dl_magnum", 1.0, 1.2],
	"ROCKET LAUNCHER": ["dl_rocket", 1.0, 1.3], "THE MELTDOWN": ["dl_launcher", 0.8, 1.2],
	"DUD GRENADE": ["click", 1.2, 0.5]}
## Black Budget crate: roll, weight. Like CoD's box, it also offers the wall guns, and never one you're holding.
const ROLLS := [[".50 HAND CANNON", 14], ["MINIGUN", 9], ["ROCKET LAUNCHER", 7], ["FLAMETHROWER", 9], ["CHAINSAW", 7],
	["BEEPER DECOY", 11], ["SONIC CANNON", 8], ["FLARE GUN", 7], ["DUD GRENADE", 7], ["THE MELTDOWN", 5], ["RIPSAW DISC", 6],
	["12G PUMP", 8], ["AR-7 RIFLE", 6], ["MK-40 LMG", 6], ["DMR-14 MARKSMAN", 6], ["KR-45 SMG", 5], ["BR-3 BURST", 5], ["MACHETE", 4]]
const COPY_REFILL := 1500       # ammo for an upgrade at its wall (CoD: Pack-a-Punched wall ammo costs a lot more)
const SLOTS := 2                # CoD: two guns (PACKHORSE PORTER, the Mule Kick, makes it three)
const BOX_PRICE := 950
const COPIER_PRICE := 3000      # THE AUGMENTOR (CoD's Pack-a-Punch; the code still calls it the copier)
const TRAP_PRICE := 1000
const TRAP_ON := 25.0
const TRAP_COOL := 60.0
## What THE AUGMENTOR makes of each weapon
const COPY_NAMES := {"P9 PISTOL": "MERCY KILLER", "KR-45 SMG": "BULLET HOSE", "BR-3 BURST": "TRIPLE TAP", "12G PUMP": "MEAT GRINDER",
	"AR-7 RIFLE": "AR-7 REAPER", "DMR-14 MARKSMAN": "HEADHUNTER", "MK-40 LMG": "DEATH METAL", "FRAG GRENADES": "CLUSTER FRAGS",
	"MACHETE": "BUTCHER'S BILL", ".50 HAND CANNON": "JUDGE AND JURY", "FLAMETHROWER": "DRAGON'S BREATH", "MINIGUN": "LEAD STORM",
	"ROCKET LAUNCHER": "WARHEAD", "CHAINSAW": "THE DISMEMBERER", "BEEPER DECOY": "DINNER BELL", "SONIC CANNON": "BANSHEE",
	"FLARE GUN": "SIGNAL FIRE", "DUD GRENADE": "STILL A DUD", "THE MELTDOWN": "CRITICAL MASS", "RIPSAW DISC": "WIDOWMAKER"}
## Power-up drops: name, model, line
## (CoD: Max Ammo, Double Points, Insta-Kill, Nuke, Carpenter, Fire Sale)
const DROPS := [["AMMO CACHE", "survival/box", "FULL AMMO"], ["HAZARD PAY", "", "2x $"],
	["KILL ORDER", "", "1-HIT KILLS"], ["AIRSTRIKE", "", "EVERYONE DROPS"],
	["LOCKDOWN", "wear/hardhat", "WINDOWS FIXED"], ["LIQUIDATION", "survival/box-large", "CRATE $10"]]
const DROP_CHANCE := 0.025      # per kill
const DROPS_PER_ROUND := 4      # CoD's cap
const SURPLUS_PRICE := 10
## New-type callouts (one each, the first time)
const CALLOUTS := {1: "BLOATER: HE POPS", 2: "CHARGER: SIDESTEP HIM", 3: "DRAGGER: HE DRAGS YOU OFF", 5: "PATIENT ZERO"}

## Perks (CoD's perk-a-colas): drinks, pills and stims from the R&D floor's machines. price, "what";
## "look" is the small thing worn on your shoulders: bottle, pills (a pill jar) or shot (an injector).
const PERK_INFO := {
	"BULWARK BITTERS": {"price": 2500, "model": "", "look": "bottle", "what": "take 5 hits instead of 3"},
	"TRIGGER TONIC": {"price": 2000, "model": "", "look": "bottle", "what": "+30% fire rate"},
	"LAZARUS PILLS": {"price": 1500, "model": "", "look": "pills", "what": "revive twice as fast (solo: pick yourself up, 3 times)"},
	"SHOCKWAVE SCHNAPPS": {"price": 2000, "model": "", "look": "bottle", "what": "a shockwave when you go down or reload an empty magazine"},
	"PACKHORSE PORTER": {"price": 4000, "model": "", "look": "bottle", "what": "a third weapon slot ({rotate|vote} swaps)"},
	"QUICKDRAW RYE": {"price": 3000, "model": "", "look": "bottle", "what": "reload twice as fast"},
	"ADRENAL SHOT": {"price": 2000, "model": "", "look": "shot", "what": "run faster"},
}
const MAX_PERKS := 4
## HUD perk icons: a letter on the perk's colour (the machines are painted the same colour)
const PERK_LETTER := {"BULWARK BITTERS": "B", "TRIGGER TONIC": "T", "LAZARUS PILLS": "L", "SHOCKWAVE SCHNAPPS": "S", "PACKHORSE PORTER": "P",
	"QUICKDRAW RYE": "Q", "ADRENAL SHOT": "A"}

enum { UP, DOWN, BENCH, OUT, HIRE }
const ST_NAMES := ["", "OUT COLD", "balcony", "clocked out", "new hire"]

var crowd: Node3D = null
var grid = null
var nodes := {}
var boards: Array = []           # per window: boards left (0..5)
var door_paid: Array = []        # per door: $ paid so far, -1 = open
var room_open: Array = []        # per room
var pl := {}                     # SERVER: pid -> player state
var stage := "break"             # break, wave, elevator, wait, over
var stage_t := FIRST_BREAK
var round_no := 0
var shift_end := 8               # last round of the shift (5 PM after it)
var queue := 0                   # coworkers still to spawn this round
var round_total := 0
var spawned_round := 0
var spawn_t := 0.0
var last_t := 0.0                # how long only one coworker has been left
var laid_off := false
var _now := 0.0
var _st_t := 0.0
var _entries: Array = []
var _bot_goals := {}
var _shot_n := 0
var stats := {"shots": 0, "kills": 0, "downs": 0}
var power := false
var _junk: Array = []            # supply-cabinet slots: [junk index, entity id]
var _junk_t := 0.0
var _nades: Array = []
## The shift's seed (scripts/procgen/level_seed.gd, prefix "deadline"): where the box starts (Floor.box_start)
## and, with the perk shuffle on, which snack stands where (Floor.perk_order). 0 = classic (CONFERENCE box,
## PERKS order); -1 on a client until _c_seed / _c_seed_shuffle arrives.
const SEED_PREFIX := "deadline"
const SEED_LABS := ["deadline_box_start", "deadline_perk_shuffle", "deadline_perk_fixed"]
var level_seed := -1
var perk_shuffle := false        # Floor.PERK_SHUFFLE (on) / --deadline-perks=fixed|shuffle (the server's; clients learn it from the RPC)
var perks: Array = []            # the perk name at each Floor.PERKS position (classic until a shuffled seed says otherwise)
var perk_tries := 0              # how many shuffles the validator looked at (0 = classic)
var box := {"spot": 0, "state": "idle", "t": 0.0, "owner": 0, "item": "", "uses": 0, "limit": 8}
var sale := {}                   # BUDGET SURPLUS (CoD's Fire Sale): spot -> an extra box at every other box spot
var copier := {"state": "idle", "t": 0.0, "owner": 0, "w": {}, "slaps": 0}
var traps: Array = [{"state": "ready", "t": 0.0, "by": 0}, {"state": "ready", "t": 0.0, "by": 0}, {"state": "ready", "t": 0.0, "by": 0}]
var drops: Array = []            # [{"k": index, "pos": Vector2, "t": life}]
var _drop_t := -99.0
var double_t := 0.0
var pink_t := 0.0
var surplus_t := 0.0            # BUDGET SURPLUS (CoD's Fire Sale): the Secret Santa costs $10 and stays put
var _drops_round := 0
var fire_drill := false
var _seen_kinds := {}
var _last_kill := Vector2(9999, 9999)   # where the last coworker fell (the FIRE DRILL's SUPPLY ORDER)
const DROP_LIFE := 26.0
const ELEVATOR_T := 60.0
const MIDNIGHT := 16
var elevator_t := 0.0
var rides := 0                   # elevators so far (0 = the 5 PM one is next)
var ceo_id := 0
var _ceo_props: Array = []
var swipes := 0                  # hits through a window (labs)       # [entity id, despawn time]
var _lunch_paid := false
var rode := {}                   # pid -> clock text of their ride
var ot_crew: Array = []          # who was standing at 5 PM and stayed
var _last_down := 0              # last player to go down (WORKAHOLIC in an overtime wipe)
var workaholic_bot := 0
# The Easter egg (never on the HUD): 3 keycards from Middle Managers -> the Corner Office safe ->
# defend the IT Closet "data upload" for 45 s -> THE PROMOTION. Side secret: slap the 3 desk radios.
const SAFE := Vector2(-18.0, -10.3)
const UPLOAD := Vector2(17.0, -12.5)
const UPLOAD_T := 45.0
const RADIOS := [Vector2(-22.6, -15.6), Vector2(11.4, -8.0), Vector2(23.0, 15.8)]
var egg := {"cards": 0, "dropped": 0, "safe": false, "upload": 0.0, "done": false, "radios": [false, false, false], "dance": 0.0}


func _init() -> void:
	title = "DEADLINE"
	# third person, over the shoulder (owner, 2026-12-05: "not the top down view"): a short arm, nearly level;
	# _ads_cam sets the shoulder offset every frame and cam_bounds keeps the camera under the ceilings
	# (2026-12-05 v2: The Division 2 framing: close, the body in the lower-left third: the shooter camera row)
	move_profile = "shooter"   # crisp starts / stops, faces the aim, strafe / backpedal speeds (scripts/feel/profiles.gd)
	cam_dist = float(Profiles.CAM.shooter.dist)
	cam_pitch = float(Profiles.CAM.shooter.pitch)
	spawn_center = Floor.START
	kill_y = -8.0
	allow_place = true


# ================================================================== level (every peer)

func build_static() -> void:
	wall_in(Vector3(Floor.LO.x, -3, Floor.LO.y), Vector3(Floor.HI.x, 0, 30))   # hard walls: nobody leaves the map (playtest 2026-11-28)
	nodes = Floor.build(self)
	_build_buttons()
	crowd = Crowd.new()
	crowd.name = "Crowd"
	add_child(crowd)
	crowd.mode = self
	boards.resize(Floor.WINDOWS.size())
	boards.fill(Floor.BOARDS)
	door_paid.resize(Floor.DOORS.size())
	door_paid.fill(0)
	room_open.resize(Floor.ROOMS.size())
	room_open.fill(false)
	room_open[Floor.FARM] = true
	if not Net.dedicated:
		_build_overlay()
	if Net.lab.begins_with("deadline_gunfeel"):   # (the gun-feel lab: on both peers, so its RPCs line up)
		_gunlab = load("res://games/deadline/gunfeel_lab.gd").new()
		_gunlab.name = "GunFeelLab"
		_gunlab.m = self
		add_child(_gunlab)
	if game == null or game.is_server:
		perk_shuffle = _perks_shuffled()
		var sd := LevelSeed.pick(game, SEED_PREFIX, {"seeded_labs": SEED_LABS})
		if Net.lab == "deadline_box_start" and LevelSeed.forced(SEED_PREFIX) < 0:
			while Floor.box_start(sd) == 0:
				sd = sd % 999999 + 1   # (the lab's client check means more when the box isn't where it always was)
		_set_seed(sd, perk_shuffle)
		_send_seed(-1)
	# (a client keeps the classic machines until the server says which seed: _c_seed / _c_seed_shuffle)


## The pre-match PERKS row (META.settings; --deadline-perks= is its alias): SHUFFLED (the default) / CLASSIC.
## DEADLINE_PERKS=... and the deadline_perk_* labs still decide through perk_shuffle_on().
func _perks_shuffled() -> bool:
	if game == null or Net.lab.begins_with("deadline_perk") or OS.get_environment("DEADLINE_PERKS") != "":
		return perk_shuffle_on()
	return str(setting("perks")) != "fixed"


## The perk shuffle (server): on by default (Floor.PERK_SHUFFLE). --deadline-perks=fixed, else DEADLINE_PERKS=fixed,
## keeps the classic spots; =shuffle forces it on. The deadline_perk_fixed lab plays fixed; deadline_perk_shuffle
## plays the default (and fails if the default isn't the shuffle).
static func perk_shuffle_on() -> bool:
	if Net.lab == "deadline_perk_fixed":
		return false
	var v := ""
	for a in OS.get_cmdline_user_args():
		if str(a).begins_with("--deadline-perks="):
			v = str(a).substr(17)
	if v == "":
		v = OS.get_environment("DEADLINE_PERKS")
	if v == "fixed":
		return false
	if v == "shuffle":
		return true
	return Floor.PERK_SHUFFLE


## Every peer, once: the seed's perk order on the machines, buttons and LEDs (the box start is server only).
func _set_seed(s: int, shuffle: bool) -> void:
	if level_seed >= 0:
		return
	level_seed = s
	perk_shuffle = shuffle
	var po: Array = Floor.perk_order(s, shuffle)
	perk_tries = int(po[1])
	if po[0] != perks:
		perks = po[0]
		Floor.style_perks(nodes.get("perks", []), perks)
		for i in perks.size():
			var e: Dictionary = buttons.all.get(_bkey("perk.%d" % i), {})
			if not e.is_empty():
				e.label = str(perks[i]).to_upper()


## Server: the seed to one peer (pid) or everyone (-1). The method says whether the perks are shuffled.
func _send_seed(pid: int) -> void:
	var how := "_c_seed_shuffle" if perk_shuffle else LevelSeed.RPC
	if pid < 0:
		LevelSeed.send_all(self, level_seed, how)
	else:
		LevelSeed.send(self, pid, level_seed, how)


@rpc("authority", "call_remote", "reliable")
func _c_seed(s: int) -> void:
	_set_seed(s, false)


@rpc("authority", "call_remote", "reliable")
func _c_seed_shuffle(s: int) -> void:
	_set_seed(s, true)


## A practice round / a restart plays the same seed again (game.replay_level).
func level_key() -> String:
	return LevelSeed.level_key(SEED_PREFIX, level_seed)


func on_spectator_joined(pid: int) -> void:
	_send_seed(pid)


## The aisle between the cubicle islands (z -2..1): 8 a row, two rows = 16 (a third row would be in a cubicle).
func spawn_point(_pid: int, idx: int) -> Vector3:
	return Floor.START + Vector3((idx % 8) * 1.2 - 4.2, 0.2, -0.7 + ((idx / 8) % 2) * 1.2)


# ================================================================== server: start

func server_start() -> void:
	grid = Grid.new()
	crowd.grid = grid
	if Net.lab == "smoke" or Net.short_rounds:
		shift_end = 2
	if Net.lab == "smoke":
		_spawn_bots()
	_build_entries()
	box.spot = Floor.box_start(level_seed)   # (CoD: the box starts at a random spot near the start; seed 0: CONFERENCE)
	_spawn_junk()
	_fill_squad()
	box.limit = randi_range(6, 10)
	if randf() < 0.3:
		workaholic_bot = -1   # picked from the bots at the first round
	_lab_start()
	phase = "play"


func _build_entries() -> void:
	_entries.clear()
	for w in Floor.WINDOWS.size():
		var g := Floor.window_geo(w)
		_entries.append({"kind": "window", "w": w, "room": Floor.WINDOWS[w][0], "pos": g[0] - (g[1] as Vector2) * 0.8})
	for v in Floor.VENTS:
		_entries.append({"kind": "vent", "room": v[0], "pos": Vector2(v[1], v[2])})
	_entries.append({"kind": "stairs", "room": Floor.STAIRS[0], "pos": Vector2(Floor.STAIRS[1], Floor.STAIRS[2])})


## Office junk to throw, refilled from the supply cabinets when a piece is gone (out the window...).
func _spawn_junk() -> void:
	for i in Floor.JUNK.size():
		_junk.append([i, _junk_prop(i)])


func _junk_prop(i: int) -> int:
	var j: Array = Floor.JUNK[i]
	var size: Vector3 = j[2]
	var d := {"name": j[0], "mass": float(j[3]), "fragility": 0.0}
	if j[0] == "Water-cooler jug":
		d["parts"] = [{"shape": "cyl", "radius": 0.18, "height": 0.5, "color": Color(0.45, 0.7, 1.0, 0.85)}]
	elif j[0] == "Coffee pot":
		d["parts"] = [{"shape": "cyl", "radius": 0.1, "height": 0.28, "color": Color(0.3, 0.2, 0.12)}]
	else:
		var col := Color(0.85, 0.85, 0.8)
		match str(j[0]):
			"Stapler": col = Color(0.15, 0.15, 0.17)
			"Keyboard": col = Color(0.2, 0.2, 0.22)
			"Paper ream": col = Color(0.97, 0.97, 0.95)
			"Trophy": col = Color(0.95, 0.78, 0.2)
			"Plunger": col = Color(0.75, 0.15, 0.12)
		d["parts"] = [{"shape": "box", "size": size, "color": col}]
	if str(j[1]) != "":
		d["model"] = j[1]
	if j[0] == "Desk chair":
		d["friction"] = 0.15
	var e: Node3D = game.spawn("prop", Vector3(j[5], size.y * 0.5 + 0.05, j[6]), d)
	return e.eid


func _junk_tick(dt: float) -> void:
	for i in range(_ceo_props.size() - 1, -1, -1):
		if _now > float(_ceo_props[i][1]):
			if game.entities.has(int(_ceo_props[i][0])):
				game.despawn(int(_ceo_props[i][0]))
			_ceo_props.remove_at(i)
	_junk_t -= dt
	if _junk_t > 0.0:
		return
	_junk_t = 15.0
	for slot in _junk:
		if not game.entities.has(int(slot[1])):
			slot[1] = _junk_prop(int(slot[0]))
			return   # one at a time


func _pstate(pid: int) -> Dictionary:
	if not pl.has(pid):
		var p = game.players_by_peer.get(pid)
		pl[pid] = {"$": START_MONEY, "hp": HITS, "max": HITS, "st": UP, "bleed": 0.0, "hit_t": 99.0,
			"slots": [_weapon("P9 PISTOL")], "cur": 0, "perks": [], "cd": 0.0, "prev": 0, "rev": 0.0, "rev_by": 0,
			"board_t": 0.0, "board_cash": 0, "kills": 0, "downs": 0, "revives": 0, "spins": 0, "blame": 0,
			"name": p.pname if p != null else pname_of(pid), "earn": 0, "self_rev": 3, "rounds": 0,
			"nades": NADE_START, "ads": false}
	return pl[pid]


func _weapon(wname: String, up := false) -> Dictionary:
	var w := {"w": wname, "ammo": 0, "res": 0, "up": up}
	_fill(w)
	return w


## Magazine and reserve sizes (a COPY carries twice as much, like a Pack-a-Punched gun).
static func mag_of(w: Dictionary) -> int:
	var spec: Dictionary = WEAPONS.get(str(w.w), WEAPONS["P9 PISTOL"])
	return int(spec.mag) * (2 if int(spec.mag) > 0 and bool(w.get("up", false)) else 1)


static func res_of(w: Dictionary) -> int:
	var spec: Dictionary = WEAPONS.get(str(w.w), WEAPONS["P9 PISTOL"])
	return int(spec.res) * (2 if bool(w.get("up", false)) else 1)


## Full magazine and full reserve (a wall refill, a SUPPLY ORDER).
static func _fill(w: Dictionary) -> void:
	w.ammo = mag_of(w)
	w.res = res_of(w)


static func _full(w: Dictionary) -> bool:
	return int(w.ammo) >= mag_of(w) and int(w.get("res", 0)) >= res_of(w)


## How many guns you can carry: 2, 3 with SECOND MONITOR.
static func _nslots(s: Dictionary) -> int:
	return SLOTS + (1 if (s.perks as Array).has("PACKHORSE PORTER") else 0)


func on_player_spawned(p) -> void:
	if not game.is_server:
		return
	if Net.players.has(p.peer_id):
		_send_seed(p.peer_id)   # late joiners: the same perks (a second copy is ignored)
	var fresh := not pl.has(p.peer_id)
	var s := _pstate(p.peer_id)
	if fresh and round_no >= 1 and stage in ["wave", "elevator"]:
		# late joiner: THE NEW HIRE, from the next round
		s.st = HIRE
		s["$"] = START_MONEY + 150 * round_no
		_to_balcony(p)


func on_player_fell(p) -> void:
	respawn(p, Floor.START + Vector3.UP)


# ================================================================== server: the loop

func server_tick(dt: float) -> void:
	_now += dt
	for p in players():
		if not pl.has(p.peer_id):
			on_player_spawned(p)   # lab / smoke bots are spawned directly, not through game.spawn_player
	_lab_tick(dt)   # (first: lab scripts set this tick's inputs)
	var t0 := Time.get_ticks_usec()
	_drive_bots(dt)
	var t1 := Time.get_ticks_usec()
	_zhist_push()
	_players_tick(dt)
	var t2 := Time.get_ticks_usec()
	match stage:
		"break":
			stage_t -= dt
			if stage_t > 3.0 and stage_t < BREAK_T - BOT_READY_T and not _has_up_people():
				stage_t = 3.0   # (nobody but bots on their feet: they're done shopping, don't wait out the clock)
			if stage_t <= 0.0:
				_start_round()
		"wave":
			_wave_tick(dt)
		"elevator":
			_elevator_tick(dt)
		"wait":
			stage_t -= dt
			if stage_t <= 0.0:
				stage = "over"
	_junk_tick(dt)
	_nade_tick(dt)
	_gamble_tick(dt)
	if Net.lab != "deadline_path":
		_set_targets()
	_place_buttons(door_paid, _box_spots())
	var t3 := Time.get_ticks_usec()
	crowd.tick(dt)
	var t4 := Time.get_ticks_usec()
	_crowd_rules(dt)
	var t5 := Time.get_ticks_usec()
	_check_wipe()
	if not _marks_out.is_empty():
		_send_marks()
	_st_t -= dt
	if _st_t <= 0.0:
		_st_t = 0.25
		_broadcast()
	var t6 := Time.get_ticks_usec()
	# tick cost by part (lab prints it; also cheap enough to keep always)
	for k in [["bots", t1 - t0], ["players", t2 - t1], ["rules_misc", t3 - t2], ["crowd", t4 - t3], ["props", t5 - t4], ["sync", t6 - t5]]:
		prof[k[0]] = float(prof.get(k[0], 0.0)) + float(k[1])
	prof.n = int(prof.get("n", 0)) + 1


var prof := {}
var state_bytes := 0   # biggest state packet so far (deadline_scale checks it fits one packet)


## Average server cost per tick (ms) of each part since the last call.
func prof_text() -> String:
	var n := maxf(1.0, float(prof.get("n", 1)))
	var out: Array = []
	for k in prof:
		if k != "n":
			out.append("%s %.2f" % [k, float(prof[k]) / n / 1000.0])
	prof.clear()
	return "  ".join(PackedStringArray(out))


func is_over() -> bool:
	return stage == "over"


## A CoD squad is 4: filler bots top the team up to SQUAD (real games only; labs pick their own bots). A
## person who joins mid-round is THE NEW HIRE on the balcony; at the next round start a filler bot leaves to
## make room. Filler bots are 940+ and play like the lab bots (bot_input).
const SQUAD := 4
const FILLER_NAMES := ["Gary", "Linda", "Doug", "Trish", "Marv", "Deb", "Stu", "Rhonda"]
var fillers: Array = []


func _fill_squad(force := false) -> void:
	if (Net.lab != "" and not force and not preload("res://scripts/bots.gd").lab_fill()) or not game.is_server:
		return
	if not force and not preload("res://scripts/bots.gd").on():
		return   # BOTS OFF (the yard's BOTS box, scripts/bots.gd): no filler squad
	var n: int = game.players_by_peer.size()
	# too many: the newest filler goes home
	while n > SQUAD and not fillers.is_empty():
		var pid: int = fillers.pop_back()
		var b = game.players_by_peer.get(pid)
		_bots.erase(pid)
		pl.erase(pid)
		game.inputs.erase(pid)
		if b != null and is_instance_valid(b):
			game.despawn(b.eid)
		n -= 1
	while n < SQUAD:
		var pid := 940
		while game.players_by_peer.has(pid) or fillers.has(pid):
			pid += 1
		var k := pid - 940
		game.spawn("player", spawn_point(pid, n) + Vector3.UP * 0.3, {"peer": pid, "name": FILLER_NAMES[k % FILLER_NAMES.size()],
			"color": Color.from_hsv(fmod(k * 0.23 + 0.05, 1.0), 0.5, 0.85)})
		fillers.append(pid)
		_bots.append(pid)
		game.inputs[pid] = {"b": 1}   # (ready on the how-to-play card)
		var st := _pstate(pid)
		if round_no >= 1:
			st["$"] = START_MONEY + 150 * round_no   # joins like THE NEW HIRE (cash for the rounds missed)
		n += 1


## Bots: lab bots and filler bots (not network peers), --bot test clients. People: everyone else.
func _is_bot(pid: int) -> bool:
	return not Net.is_peer(pid) or Net.is_bot(pid) or Net.lab in ["smoke", "deadline_shift", "deadline_squad"]   # (those labs drive the host too)


## Is any person (not a bot) standing (UP) in the squad?
func _has_up_people() -> bool:
	for pid in pl:
		if int(pl[pid].st) == UP and Net.is_peer(pid) and not Net.is_bot(pid) and not _is_bot(pid):
			return true
	return false


func _has_people() -> bool:
	for pid in pl:
		if not _is_bot(pid) and game.players_by_peer.has(pid):
			return true
	return false


func _shift_n() -> int:
	var n := 0
	for pid in pl:
		if game.players_by_peer.has(pid) and int(pl[pid].st) != OUT:
			n += 1
	return maxi(n, 1)


## CoD's round size (WaW/BO1): 24, plus 6 a player after the first (solo: +3), the extra times round / 5 (at
## least 1) and from round 10 times round x 0.15; rounds 1-5 are 25/30/50/70/90% of that. A squad of 4: 10, 12,
## 21, 29, 37 in rounds 1-5, 78 in round 10. (Squads over 8 count as 8: one floor can't hold more.)
const ROUND_RAMP := [0.25, 0.3, 0.5, 0.7, 0.9]
static func count_for(r: int, n: int) -> int:
	var mult := maxf(1.0, r / 5.0)
	if r >= 10:
		mult *= r * 0.15
	var nn := clampi(n, 1, 8)
	var extra := 3.0 if nn == 1 else 6.0 * (nn - 1)
	var total := int(24.0 + extra * mult)
	if r >= 1 and r <= ROUND_RAMP.size():
		total = int(total * float(ROUND_RAMP[r - 1]))
	return maxi(1, total)


## Coworkers on the floor at once (CoD: 24; fewer for 1-2 players so a solo round 1 isn't a wall of them).
static func cap_for(n: int) -> int:
	return mini(CAP, 12 + 4 * n)


## Seconds between spawns (CoD: 2 s in round 1, 5% less every round).
static func spawn_delay(r: int) -> float:
	return maxf(SPAWN_MIN, SPAWN_DELAY * pow(0.95, maxi(r - 1, 0)))


static func hp_for(r: int) -> float:
	var hp := 100.0 + 60.0 * (mini(r, 8) - 1)
	if r > 8:
		hp *= pow(1.12, r - 8)
	return hp


func _start_round() -> void:
	round_no += 1
	round_n = round_no
	var n := _shift_n()
	if Net.lab in ["deadline_shift", "smoke", "deadline_squad"]:
		var info: Array = []
		for pid in pl:
			var q = game.players_by_peer.get(pid)
			info.append("%s $%d %s st%d %s" % [pl[pid].name, int(pl[pid]["$"]), _wname(_cur_weapon(pl[pid])), int(pl[pid].st), str(Vector2(q.global_position.x, q.global_position.z).round()) if q else ""])
		print("ROUND %d doors=%s power=%s | %s" % [round_no, str(door_paid), power, " | ".join(PackedStringArray(info))])
	if workaholic_bot == -1:
		var bots: Array = []
		for pid in pl:
			if not Net.is_peer(pid) or Net.is_bot(pid):
				bots.append(pid)
		workaholic_bot = bots[randi() % bots.size()] if not bots.is_empty() else 0
	fire_drill = is_drill(round_no)
	_fill_squad()
	n = _shift_n()
	round_total = count_for(round_no, n)
	if fire_drill:
		round_total = int(round(round_total * 0.6))
	queue = round_total
	spawned_round = 0
	_drops_round = 0
	last_t = 0.0
	spawn_t = 2.0   # (CoD: the first one a moment after the round sting)
	stage = "wave"
	for pid in pl:
		var s: Dictionary = pl[pid]
		s.board_cash = 0
		if int(s.st) in [BENCH, HIRE]:
			_back_to_work(pid)
		# (CoD: grenades top up every round) +2 TONER, up to 4
		s.nades = mini(NADE_MAX, int(s.get("nades", 0)) + 2)
		if int(s.st) == UP:
			s.rounds += 1
		if int(s.st) in [UP, DOWN]:
			s["best"] = round_no   # (records: the highest round this player was alive in)
	game.announce("%s  ·  ROUND %d" % [clock_text(round_no), round_no], true)
	_fx_all("_c_sting", ["round_start", Vector3.INF, 0.0])   # (CoD) the round's music sting, with the tally flashing
	if round_no == 1 and n >= 9:
		_open_door(4, 0)
		_open_door(5, 0)
	if fire_drill:
		_say("CONTAINMENT BREACH!", true)
		_set_wet(true)
	if round_no == 4 and not _lunch_paid:
		_lunch_paid = true
		for pid in pl:
			if game.players_by_peer.has(pid) and int(pl[pid].st) != OUT:
				note(pid, "MADE IT TO LUNCH", "fame")
		_say("MADE IT TO LUNCH!", false)
	if _boss_round(round_no):
		round_total = int(round(count_for(round_no, n) * 0.5))
		queue = round_total
		ceo_id = 0
		_ceo_t = 6.0


func _end_round() -> void:
	if fire_drill:
		fire_drill = false
		_set_wet(traps[0].state == "on")
		# (CoD: the last dog drops a Max Ammo) the last temp leaves a SUPPLY ORDER where it fell
		if Floor.room_at(_last_kill.x, _last_kill.y) >= 0:
			drops.append({"k": 0, "pos": _last_kill, "t": DROP_LIFE})
		else:
			_drop_effect(0, 0)
	stage = "break"
	stage_t = BREAK_T
	if Net.short_rounds or Net.lab == "smoke":
		stage_t = 3.0
	# Endless, like CoD: the night goes on until everyone is down or every person has clocked out. (The smoke
	# test's short shift still closes the building after one overtime ride so the match ends.)
	if (Net.lab == "smoke" or Net.short_rounds) and round_no >= shift_end + 2:
		_midnight()
		return
	if round_no == MIDNIGHT:
		_past_midnight()
	if _elevator_due():
		_shift_over()
		return
	_fx_all("_c_sting", ["round_end", Vector3.INF, -2.0])   # the round is over (everyone hears it, like CoD's sting)


func _shift_over() -> void:
	_elevator_arrives()


## True after the rounds where the elevator comes: 5 PM (end of the shift), then every second overtime round.
func _elevator_due() -> bool:
	if round_no == shift_end:
		return true
	return round_no > shift_end and (round_no - shift_end) % 2 == 0


func _elevator_arrives() -> void:
	stage = "elevator"
	elevator_t = ELEVATOR_T if not (Net.lab == "smoke" or Net.short_rounds) else 15.0
	queue = 9999
	spawn_t = 2.0
	if door_paid[5] >= 0:
		_open_door(5, 0)   # the building opens the lobby for the ride down
	grid.set_door(Floor.DOORS.size(), true)
	_elevator_node(false)
	if rides == 0:
		game.announce("5:00 PM  ·  THE ELEVATOR", true)
	else:
		game.announce("%s  ·  THE ELEVATOR" % clock_text(round_no + 1), true)
	# (owner 2026-12-06: "The elevator part isn't clear"): the arrival ding, the doors rolling open, the panel
	# over the doors turns green with its countdown, the car's floor lights up (_elevator_vis)
	_fx_all("_c_sound", ["dl_el_arrive", Vector3(0, 2.5, 17), 1.6, 1.0])
	_fx_all("_c_sound", ["dl_el_doors", Vector3(0, 1.5, 17), 1.2, 1.0])
	_el_warned = false


func _elevator_node(closed: bool) -> void:
	var n = nodes.get("elevator")
	if n == null or not is_instance_valid(n):
		return
	n.visible = closed
	for c in n.get_children():
		if c is CollisionShape3D:
			(c as CollisionShape3D).set_deferred("disabled", not closed)


static func in_cab(pos: Vector3) -> bool:
	return pos.x > Floor.CAB_LO.x and pos.x < Floor.CAB_HI.x and pos.z > Floor.CAB_LO.y and pos.z < Floor.CAB_HI.y and pos.y < 3.0


const EL_WARN := 10.0     # the leaving chime this long before the doors shut
const EL_CLOCKOUT := 5.0  # a CLOCK OUT press inside the car: the doors shut this soon
var _el_warned := false


func _elevator_tick(dt: float) -> void:
	elevator_t -= dt
	if elevator_t <= EL_WARN and not _el_warned:
		_el_warned = true
		_fx_all("_c_sound", ["dl_el_leave", Vector3(0, 2.5, 17), 1.6, 1.0])
	var n := _shift_n()
	spawn_t -= dt
	if crowd.alive() < cap_for(n) and spawn_t <= 0.0:
		spawn_t = randf_range(0.5, 1.0)
		_spawn_one()
		queue = 9999
	if elevator_t > 0.0:
		return
	# the doors close: everyone inside clocks out (downed friends dragged in count too)
	var when := clock_text(round_no + 1)
	var riders: Array = []
	for pid in pl:
		var p = game.players_by_peer.get(pid)
		var st := int(pl[pid].st)
		if p != null and st in [UP, DOWN] and in_cab(p.global_position):
			riders.append(pid)
	if Net.lab in ["deadline_shift", "smoke"]:
		print("ELEVATOR at %s: riders %s" % [when, str(riders)])
	_fx_all("_c_sound", ["dl_el_doors", Vector3(0, 1.5, 17), 1.4, 0.9])   # (the doors shut on whoever's left)
	for pid in riders:
		var s: Dictionary = pl[pid]
		s.st = OUT
		s.rode_at = round_no
		rode[pid] = when
		note(pid, "CLOCKED OUT", "win")
		for k in rides:
			note(pid, "OVERTIME", "fame")
		var p = game.players_by_peer.get(pid)
		if p != null:
			p.knocked = 0.0
			p.eliminated = true
			respawn(p, Floor.SECURITY + Vector3(randf_range(-4, 4), 1.0, randf_range(-1.5, 1.5)))
	for id in crowd.z.keys():
		var d: Dictionary = crowd.z[id]
		if Floor.room_at(d.x, d.z) == Floor.CAB:
			crowd.kill(id, Vector2(0, 1), 0, "", true)
	grid.set_door(Floor.DOORS.size(), false)
	_elevator_node(true)
	rides += 1
	var stayers: Array = []
	for pid in pl:
		if game.players_by_peer.has(pid) and int(pl[pid].st) in [UP, DOWN, BENCH, HIRE]:
			stayers.append(pid)
	if rides == 1:
		ot_crew.clear()
		for pid in stayers:
			if int(pl[pid].st) == UP:
				ot_crew.append(pid)
	var names: Array = []
	for pid in riders:
		names.append(pl[pid].name)
	# every person clocked out (only bots would stay): the night is over
	var people_stay := false
	for pid in stayers:
		if not _is_bot(pid):
			people_stay = true
	if stayers.is_empty() or (_has_people() and not people_stay):
		game.announce("CLOCKED OUT: %d" % names.size(), true)
		stage = "wait"
		stage_t = 3.0
		return
	queue = 0
	game.announce("OVERTIME", true)
	stage = "break"
	stage_t = BREAK_T
	if Net.short_rounds or Net.lab == "smoke":
		stage_t = 3.0


## Midnight (the end of round 16): nothing closes any more (CoD rounds are endless), but whoever is still
## standing is a WORKAHOLIC.
func _past_midnight() -> void:
	for pid in pl:
		if game.players_by_peer.has(pid) and int(pl[pid].st) in [UP, DOWN]:
			note(pid, "WORKAHOLIC", "shame")
			pl[pid].workaholic = true
	_say("MIDNIGHT", true)


## The smoke test's short shift: the building closes. Whoever is still standing clocks out (a WORKAHOLIC).
func _midnight() -> void:
	for pid in pl:
		if game.players_by_peer.has(pid) and int(pl[pid].st) in [UP, DOWN]:
			pl[pid].st = OUT
			rode[pid] = "MIDNIGHT"
			note(pid, "CLOCKED OUT", "win")
			for k in rides:
				note(pid, "OVERTIME", "fame")
			note(pid, "WORKAHOLIC", "shame")
			pl[pid].workaholic = true
	game.announce("MIDNIGHT", true)
	stage = "wait"
	stage_t = 3.0


## The wall clock for round r (round 1 = 9 AM). It never stops: midnight, 1 AM... and the next morning is DAY 2.
static func clock_text(r: int) -> String:
	var total := 8 + r
	var h := total % 24
	var day := (total - 9) / 24 + 1
	if h == 0:
		return "MIDNIGHT"
	var ampm := "AM" if h < 12 else "PM"
	var h12 := h % 12
	if h12 == 0:
		h12 = 12
	return ("DAY %d  " % day if day > 1 else "") + "%d:00 %s" % [h12, ampm]


func _wave_tick(dt: float) -> void:
	var n := _shift_n()
	if _boss_round(round_no) and ceo_id == 0:
		_ceo_t -= dt
		if _ceo_t <= 0.0:
			_spawn_ceo()
			if ceo_id == 0:
				_ceo_t = 2.0
	spawn_t -= dt
	if fire_drill:
		if queue > 0 and spawn_t <= 0.0:
			spawn_t = 7.0
			for e in _entries:
				if queue > 0 and room_open[int(e.room)] and crowd.alive() < cap_for(n):
					crowd.spawn(Crowd.TEMP, e, hp_for(round_no) * 0.5, Crowd.SPRINT * 0.92)
					queue -= 1
					spawned_round += 1
	elif queue > 0 and crowd.alive() < cap_for(n) and spawn_t <= 0.0:
		# (CoD: 2 s in round 1, 5% less a round; a little jitter so they don't arrive like a metronome)
		spawn_t = spawn_delay(round_no) * randf_range(0.85, 1.15)
		if Net.lab == "deadline_scale":
			spawn_t = minf(spawn_t, 0.3)   # (the packet/cap lab only needs the cap filled, not the pace)
		_spawn_one()
	# re-queue stuck or lost coworkers at a better entry (COD does this quietly)
	for id in crowd.z.keys():
		var d: Dictionary = crowd.z[id]
		if (float(d.stuck) > 6.0 or float(d.far) > 5.0) and d.k != Crowd.CEO:
			crowd.kill(id, Vector2.ZERO, 0, "", true)
			queue += 1
			spawned_round -= 1
	var left: int = queue + crowd.alive()
	if _boss_round(round_no) and ceo_id == 0:
		left += 1   # he's still coming
	if left == 1:
		last_t += dt
		if last_t > 60.0:
			for d in crowd.z.values():
				if d.k != Crowd.CEO and float(d.spd) < Crowd.SPRINT:
					d.spd = Crowd.SPRINT
	if left == 0:
		_end_round()


func _spawn_one() -> void:
	var e := _pick_entry()
	if e.is_empty():
		return
	var k := _pick_kind()
	var hp := hp_for(round_no) * float(Crowd.KINDS[k][0])
	var spd := _pick_speed(k)
	match k:
		Crowd.TEMP:
			spd = Crowd.SPRINT * 0.92
		Crowd.MANAGER:
			spd = 1.15
		Crowd.REPLY:
			spd = minf(spd, Crowd.JOG)
	crowd.spawn(k, e, hp, spd)
	queue -= 1
	spawned_round += 1
	if not _seen_kinds.has(k) and CALLOUTS.has(k):
		_seen_kinds[k] = true
		_say(CALLOUTS[k], true)


func _pick_kind() -> int:
	if fire_drill:
		return Crowd.TEMP
	var r := round_no
	var x := randf()
	var managers := 0
	for d in crowd.z.values():
		if d.k == Crowd.MANAGER:
			managers += 1
	if r >= 6 and x < 0.06 and managers < 2:
		return Crowd.MANAGER
	if r >= 4 and x < 0.14:
		return Crowd.ITGUY
	if r >= 3 and x < 0.25:
		return Crowd.REPLY
	return Crowd.INTERN


func _boss_round(r: int) -> bool:
	if Net.lab == "deadline_scale":
		return false
	return r == shift_end or (r > shift_end and r % 2 == 0 and r - shift_end >= 2)


var _ceo_t := 0.0


func _spawn_ceo() -> void:
	var e: Dictionary = {}
	for en in _entries:
		if str(en.kind) == "stairs" and room_open[int(en.room)]:
			e = en
	if e.is_empty():
		e = _pick_entry()
	if e.is_empty():
		return
	var n := _shift_n()
	var hp := hp_for(round_no) * (8.0 + 3.0 * n)   # (design: 25 + 10n; trimmed to about a CoD boss zombie: 20x a coworker for a squad of 4)
	if Net.lab in ["smoke", "deadline_shift"] or Net.short_rounds:   # (the shift lab checks he dies, not how long it takes)
		hp = hp_for(round_no) * 4.0
	ceo_id = crowd.spawn(Crowd.CEO, e, hp, 1.35)
	crowd.z[ceo_id].boss = {"stomp": 4.0, "throw": 5.0, "call": 12.0}
	if not _seen_kinds.has(Crowd.CEO):
		_seen_kinds[Crowd.CEO] = true
	game.announce("4:00 PM  ·  PATIENT ZERO" if round_no == shift_end else "PATIENT ZERO IS BACK", true)


## FIRE DRILL (CoD's dog round): round 5, then every 4th round for as long as you last.
static func is_drill(r: int) -> bool:
	return r >= 5 and (r - 5) % 4 == 0


## CoD's move speed (BO2: round x multiplier + 0..35; under 35 it walks, under 70 it runs, else it sprints),
## at 6 a round, counted from round 2: rounds 1-2 all walkers, the first runners in round 3 (~1 in 6), the first
## sprinters in round 8, all sprinters by 14. (Round 4 playtest: "the levels happen too fast".)
static func speed_roll(r: int, x: float) -> float:
	var v := 6.0 * (r - 2) + x * 35.0
	if v < 35.0:
		return Crowd.WALK * (0.9 + 0.25 * fposmod(x * 7.3, 1.0))
	if v < 70.0:
		return Crowd.JOG * (0.95 + 0.1 * fposmod(x * 5.1, 1.0))
	return Crowd.SPRINT * (0.95 + 0.1 * fposmod(x * 3.7, 1.0))


func _pick_speed(_k: int) -> float:
	return speed_roll(round_no, randf())


## Active entries (rooms that are open), weighted toward the players.
func _pick_entry() -> Dictionary:
	var cands: Array = []
	var total := 0.0
	var ps := _standing_positions()
	for e in _entries:
		if not room_open[int(e.room)]:
			continue
		var best := 60.0
		for q in ps:
			best = minf(best, (q as Vector2).distance_to(e.pos))
		var wgt := 1.0 / (1.0 + best / 7.0)
		cands.append([e, wgt])
		total += wgt
	if cands.is_empty():
		return {}
	var x := randf() * total
	for c in cands:
		x -= float(c[1])
		if x <= 0.0:
			return c[0]
	return cands[-1][0]


func _standing_positions() -> Array:
	var out: Array = []
	for pid in pl:
		var p = game.players_by_peer.get(pid)
		if p != null and int(pl[pid].st) == UP and _on_floor(p.global_position):
			out.append(Vector2(p.global_position.x, p.global_position.z))
	return out


func _on_floor(pos: Vector3) -> bool:
	return pos.y < 3.0 and Floor.cell_at(pos.x, pos.z) >= 0 and grid.room[Floor.cell_at(pos.x, pos.z)] >= 0


## Coworkers only chase standing players on the floor (they walk past the downed).
func _set_targets() -> void:
	var t: Array = []
	for pid in pl:
		var p = game.players_by_peer.get(pid)
		if p != null and int(pl[pid].st) == UP and _on_floor(p.global_position):
			t.append([pid, Vector2(p.global_position.x, p.global_position.z)])
	crowd.targets = t


func _check_wipe() -> void:
	if stage in ["wait", "over"] or round_no < 1:
		return
	if not fillers.is_empty():
		var clients := false
		for pid in game.players_by_peer:
			if Net.is_peer(int(pid)) and not fillers.has(int(pid)):
				clients = true
		if not clients:
			stage = "wait"   # everyone left: the filler bots don't play on alone
			stage_t = 1.0
			return
	var present := 0
	var standing := 0
	for pid in pl:
		if not game.players_by_peer.has(pid):
			continue
		var st := int(pl[pid].st)
		if st == OUT:
			continue
		present += 1
		if st == UP:
			standing += 1
	if present > 0 and standing == 0:
		laid_off = true
		if rides > 0:
			for pid in ot_crew:
				if pl.has(pid) and int(pl[pid].st) != OUT:
					note(pid, "LEFT BEHIND", "shame")
			if _last_down != 0 and pl.has(_last_down):
				note(_last_down, "WORKAHOLIC", "shame")
				pl[_last_down].workaholic = true
		game.announce("LAID OFF", true)
		stage = "wait"
		stage_t = 4.0
		if Net.lab == "deadline_down":
			lab_m["game_over"] = true


# ================================================================== server: players

## A player standing in a room that isn't open yet got through a wall (a blast, a door hit hard): out of
## bounds, so back to the nearest open doorway. (The coworkers can't path there, so a round could never
## end: a deadline_squad bot did it.) Every half second.
var _oob_t := 0.0
var oob_moves := 0
var _last_ok := {}   # (labs) pid -> [last in-bounds position, what it was doing, last hit by]


func _oob_tick(dt: float) -> void:
	_oob_t -= dt
	if _oob_t > 0.0 or not stage in ["wave", "break", "elevator"]:
		return
	_oob_t = 0.5
	for pid in pl:
		var p = game.players_by_peer.get(pid)
		if p == null or int(pl[pid].st) != UP or p.global_position.y > 3.0:
			continue
		var r := Floor.room_at(p.global_position.x, p.global_position.z)
		if r < 0 or r == Floor.CAB or room_open[r]:
			_last_ok[pid] = [p.global_position, _wedge_why.get(pid, ""), _hurt_kind]
			continue
		var best := Vector2(Floor.START.x, Floor.START.z)
		var bd := 1e9
		var at := Vector2(p.global_position.x, p.global_position.z)
		for d in Floor.DOORS.size():
			var dd: Array = Floor.DOORS[d]
			if int(dd[2]) != r and int(dd[3]) != r:
				continue
			var other := int(dd[3]) if int(dd[2]) == r else int(dd[2])
			if not room_open[other]:
				continue
			var c := Floor.door_center(dd)
			var o := Floor.room_center(other)
			var side := c + ((Vector2(0, signf(o.y - c.y)) if dd[4] == "z" else Vector2(signf(o.x - c.x), 0)) * 1.2)
			if side.distance_to(at) < bd:
				bd = side.distance_to(at)
				best = side
		respawn(p, Vector3(best.x, 1.0, best.y))
		oob_moves += 1
		if Net.lab != "":
			print("OOB %s in %s at %s (y %.1f) -> %s, last ok %s" % [pl[pid].name, Floor.ROOMS[r][0], str(at.snappedf(0.1)), p.global_position.y, str(best), str(_last_ok.get(pid, []))])


func _players_tick(dt: float) -> void:
	_oob_tick(dt)
	# no flings faster than 12 m/s across the floor: stacked knocks (an IT GUY charge into a REPLY-ALL pop, a
	# body squeezed out of a prop) reached 20+ m/s, fast enough to pass through a 0.3 m wall in one step
	for q in players():
		var hv := Vector2(q.linear_velocity.x, q.linear_velocity.z)
		if hv.length() > 12.0 and q.global_position.y < 4.0:
			hv = hv.limit_length(12.0)
			q.linear_velocity = Vector3(hv.x, q.linear_velocity.y, hv.y)
	for pid in pl.keys():
		var p = game.players_by_peer.get(pid)
		if p == null:
			continue
		var s: Dictionary = pl[pid]
		var inp: Dictionary = game.inputs.get(pid, {})
		var b: int = int(inp.get("b", 0))
		var pressed: int = b & ~int(s.prev)
		var released: int = int(s.prev) & ~b
		s.prev = b
		s.cd = maxf(0.0, float(s.cd) - dt)
		if (released & 4) and int(s.st) in [UP, DOWN]:
			_tell_count(p, s)
		s.hit_t = float(s.hit_t) + dt
		_speed_fx(p, s, b)
		match int(s.st):
			UP:
				s.max = 5 if (s.perks as Array).has("BULWARK BITTERS") else HITS
				if int(s.hp) < int(s.max) and float(s.hit_t) > REGEN_T:
					s.hp = s.max
				# (the input buffer, weapon_feel.gd BUFFER_T: a press a moment too early still happens)
				var buf: Dictionary = s.get_or_add("buf", {})
				for bp in [[4, "fire"], [128, "reload"], [64, "swap"], [MELEE_BIT, "melee"]]:
					if pressed & int(bp[0]):
						WF.buf_press(buf, bp[1], _now)
				if WF.buf_want(buf, "swap", _now) and p.grab_target == null and (s.slots as Array).size() > 1:
					WF.buf_take(buf, "swap")
					_swap(p, s)
				if WF.buf_want(buf, "melee", _now) and _melee_press(p, s):
					WF.buf_take(buf, "melee")
				_ads_tick(p, s, b, dt)
				_sprint_tick(p, s, inp, b, dt)
				if pressed & NADE_BIT:
					_nade_press(p, s)
				_reload_tick(p, s, pressed, dt)
				_fire_tick(p, s, b, pressed, dt)
				_use_tick(p, s, b, pressed, dt)
			DOWN:
				_ads_tick(p, s, 0, dt)   # (no aiming down sights in last stand)
				if pressed & 4:
					WF.buf_press(s.get_or_add("buf", {}), "fire", _now)
				_down_tick(p, s, inp, b, pressed, dt)
			BENCH, HIRE:
				_ads_tick(p, s, 0, dt)
				if p.global_position.y < Floor.BALCONY_Y - 1.0:
					_to_balcony(p)
			OUT:
				pass


## Speed effects on a walking body, as a speed x (the body's mods "boost"; mods "speed" is aiming's, _ads_tick),
## not a force: the shooter profile's crisp controller holds your own speed to the profile, so a force on a
## walking body only drifts it. ADRENAL SHOT: sprinting x ADRENAL_K (the old 9 m/s^2 push settled at about
## +0.64 m/s on the old body: 6.8 x 1.1 is +0.68). MICROWAVED FISH: x STINK_K inside the cloud (the old drag of
## 3 x your speed against the old spring's 14 left about 0.82).
const ADRENAL_K := 1.1
const STINK_K := 0.8
func _speed_fx(p, s: Dictionary, b: int) -> void:
	var k := 1.0
	if int(s.st) == UP and (s.perks as Array).has("ADRENAL SHOT") and (b & 16) and (p.button_mask & 16) \
			and not bool(s.get("ads", false)) and p.grab_target == null and p.knocked <= 0.0:
		k *= ADRENAL_K
	if _now - float(s.get("stink_t", -9.0)) < 0.1:
		k *= STINK_K
	if k != 1.0:
		p.mods["boost"] = k
	elif p.mods.has("boost"):
		p.mods.erase("boost")


# ------------------------------------------------------------------ weapons

## Aim down sights (CoD): hold {slap|rotate} (RMB / LT). Walk at ADS_SPEED, face where you aim, and the
## hip-fire spread goes (HIP_SPREAD). Last stand: you can aim (no speed change: you crawl anyway).
## Not while carrying, knocked or in a vehicle.
## (game feel 2026-12-07) The blend into the sights (s.ads_k, 0..1) takes the weapon class's ads_in and comes
## back in ads_out (weapon_feel.gd CLASSES): the spread and the kick shrink with it, the client's view zooms
## on the same curve. Aiming or firing ends a sprint: {sprint}'s bit is masked off the body (button_mask)
## while you aim and for a moment after a shot, so the run stops and the gun comes up.
const ADS_SPEED: float = Profiles.MOVE.shooter.ads
func _ads_tick(p, s: Dictionary, b: int, dt := 0.0) -> void:
	var ads: bool = (b & ADS_BIT) != 0 and p.grab_target == null and p.knocked <= 0.0 and p.vehicle == null
	s.ads = ads
	s.ads_k = WF.ads_step(float(s.get("ads_k", 0.0)), ads and int(s.st) == UP, WF.DEADLINE, str(_held(s).w), dt)
	var slow := ads and int(s.st) == UP
	if slow and float(p.mods.get("speed", 1.0)) != ADS_SPEED:
		p.mods = {"speed": ADS_SPEED}
	elif not slow and p.mods.has("speed"):
		p.mods = {}
	p.face_aim = ads
	var no_run: bool = int(s.st) == UP and (ads or _now < float(s.get("nosprint", 0.0)))
	p.button_mask = ~16 if no_run else -1


## Sprinting (weapon_feel.gd: the gun is down while you run). Pulling the trigger ends the run; the first shot
## after a run waits for the gun to come up (the class's "raise": 0.15 s light .. 0.3 s heavy; the press is
## buffered, so it fires then). Starting a run cancels what's left of a reload.
func _sprint_tick(p, s: Dictionary, inp: Dictionary, b: int, dt: float) -> void:
	var mv: Vector2 = inp.get("m", Vector2.ZERO)
	if b & 4:
		s.nosprint = _now + 0.35
	var run: bool = (b & 16) != 0 and mv.length() > 0.3 and not bool(s.get("ads", false)) and _now >= float(s.get("nosprint", 0.0)) and p.grab_target == null
	if bool(s.get("sprint", false)) and not run:
		s.raise = maxf(float(s.get("raise", 0.0)), float(WF.cls(WF.DEADLINE, str(_held(s).w)).raise))
	elif run and not bool(s.get("sprint", false)) and float(s.get("rl", 0.0)) > 0.0:
		_cancel_reload(s)
	s.sprint = run
	s.raise = maxf(0.0, float(s.get("raise", 0.0)) - dt)
	s.bloom = float(s.get("bloom", 0.0))
	if _now - float(s.get("bt", -9.0)) > WF.DL_BLOOM_HOLD:
		s.bloom = maxf(0.0, float(s.bloom) - WF.DL_BLOOM_DECAY * dt)


## {rotate}: the next gun. Cancels a reload (what's in already stays in); the new gun fires after its class's
## swap time (weapon_feel.gd: 0.3 s light, 0.45 medium, 0.65 heavy).
func _swap(p, s: Dictionary) -> void:
	s.cur = (int(s.cur) + 1) % (s.slots as Array).size()
	_cancel_reload(s)
	var w := _cur_weapon(s)
	s.cd = maxf(float(s.cd), float(WF.cls(WF.DEADLINE, str(w.w)).swap))
	s.swaps = int(s.get("swaps", 0)) + 1


## Stop a reload where it is (sprint, swap, melee, throw): rounds already in stay in (weapon_feel.gd STAGES).
static func _cancel_reload(s: Dictionary) -> void:
	s.rl = 0.0


## Hip fire spreads (radians either side), aiming down sights doesn't (CoD). Bots have no camera and keep
## their old aim: they count as aiming. Shotguns stay a cone, tighter aimed.
## (game feel 2026-12-07) A person's cone is weapon_feel.gd dl_spread: the hip base (HIP_SPREAD), wider while
## moving, in the air and over sustained fire (bloom), blending to none as the sights come up (ads_k). The
## client's crosshair ticks draw this same number.
const HIP_SPREAD := 0.018   # (radians, ~1 degree: owner 2026-12-06, shots go where the crosshair is; was 0.05)
func _spread(p, s: Dictionary, kind: String) -> float:
	if not p.has_cam:
		return 0.06 if kind == "pellets" else 0.0   # (bots: no camera, they count as aiming)
	var ak := float(s.get("ads_k", 1.0 if bool(s.get("ads", false)) else 0.0))
	if kind == "pellets":
		return lerpf(0.1, 0.06, ak)   # (a cone round the crosshair)
	var hv := Vector2(p.linear_velocity.x, p.linear_velocity.z).length()
	return WF.dl_spread(str(_held(s).w), ak, hv, absf(p.linear_velocity.y) > 2.5, float(s.get("bloom", 0.0)))


## TONER GRENADES (CoD's lethal): their own key ({vote|sprint}: V or G / LB), not a gun slot. You start with
## 2, get 2 more a round, carry 4; the wall in Reception and a SUPPLY ORDER fill you up. Throwing cancels a
## reload and holds the trigger a moment. Not in last stand (CoD).
const NADE_MAX := 4
const NADE_START := 2
const NADE_CD := 0.9
func _nade_press(p, s: Dictionary) -> void:
	if p.grab_target != null or p.knocked > 0.0 or p.vehicle != null or float(s.get("nade_cd", 0.0)) > _now:
		return
	if int(s.get("nades", 0)) <= 0:
		_fx_all("_c_sound", ["click", p.global_position, 0.5, 1.9])
		s.nade_cd = _now + 0.4
		return
	s.nades = int(s.nades) - 1
	s.nade_cd = _now + NADE_CD
	s.rl = 0.0
	s.cd = maxf(float(s.cd), 0.45)
	s.thrown = int(s.get("thrown", 0)) + 1
	_throw_nade(p, "toner", false)


func _cur_weapon(s: Dictionary) -> Dictionary:
	var slots: Array = s.slots
	if slots.is_empty():
		slots.append(_weapon("P9 PISTOL"))
	s.cur = clampi(int(s.cur), 0, slots.size() - 1)
	return slots[int(s.cur)]


const DOWN_DMG := 0.5   # last stand: the loaner P9 does half damage...
const DOWN_RES := 12    # ...with one magazine and this many spare rounds (no refills while down)


## The gun in your hands: your current slot, or the last-stand loaner P9 while you're down.
func _held(s: Dictionary) -> Dictionary:
	if int(s.st) == DOWN and s.has("loaner"):
		return s.loaner
	return _cur_weapon(s)


## {reload}: magazine from the reserve (DRIVE-THRU FRIES: twice as fast). An empty magazine reloads by itself
## when you pull the trigger. Staged (game feel 2026-12-07, weapon_feel.gd STAGES): the magazine goes in at
## the "in" share of the time and the rounds count from then; the rest is chambering. Sprinting, swapping,
## a melee or a throw cancels the rest (_cancel_reload): rounds already in stay in. The press is buffered.
func _reload_tick(p, s: Dictionary, pressed: int, dt: float) -> void:
	var w := _held(s)
	var buf: Dictionary = s.get_or_add("buf", {})
	if pressed & 128:
		WF.buf_press(buf, "reload", _now)
	if float(s.get("rl", 0.0)) > 0.0:
		s.rl = float(s.rl) - dt
		if not bool(s.get("rl_in_done", true)) and float(s.rl_max) - float(s.rl) >= float(s.get("rl_in", 0.0)):
			s.rl_in_done = true
			var take := mini(mag_of(w) - int(w.ammo), int(w.res))
			w.ammo = int(w.ammo) + take
			w.res = int(w.res) - take
			_fx_skip(p.peer_id, "_c_sound", ["dl_reload_done", p.global_position + Vector3.UP * 0.5, 0.6, 1.0])
		if float(s.rl) <= 0.0:
			s.rl = 0.0
		return
	if WF.buf_want(buf, "reload", _now) and _can_reload(w):
		WF.buf_take(buf, "reload")
		_start_reload(p, s, w)


static func _can_reload(w: Dictionary) -> bool:
	return mag_of(w) > 0 and int(w.ammo) < mag_of(w) and int(w.get("res", 0)) > 0 and float(WEAPONS.get(str(w.w), {}).get("rl", 0.0)) > 0.0


func _start_reload(p, s: Dictionary, w: Dictionary) -> void:
	var t: float = float(WEAPONS[str(w.w)].rl) * (0.5 if (s.perks as Array).has("QUICKDRAW RYE") else 1.0)
	var plan := WF.reload_plan(WF.DEADLINE, str(w.w), t)
	s.rl = t
	s.rl_max = t
	s.rl_in = float(plan["in"])
	s.rl_in_done = false
	s.reloads = int(s.get("reloads", 0)) + 1
	_fx_skip(p.peer_id, "_c_sound", ["dl_reload_start", p.global_position + Vector3.UP * 0.5, 0.7, 1.0])
	# OFFICE BURRITO (CoD's Electric Cherry): reloading an empty magazine lets out a little stink blast
	if int(w.ammo) == 0 and (s.perks as Array).has("SHOCKWAVE SCHNAPPS"):
		var at := Vector2(p.global_position.x, p.global_position.z)
		crowd.blast(at, 2.6, 40.0 + 10.0 * round_no, 7.0, p.peer_id, "boom", 0.9)
		_fx_all("_c_boom", [0, p.global_position, "stink"])


## The trigger. A press is buffered (weapon_feel.gd BUFFER_T): a tap a moment before the gun is ready (its
## cooldown, the swap, raising it after a sprint) still fires; a buffered press counts as a fresh pull.
## A pull the server can't honour (reloading, empty, knocked) is told to the shooter's client (_refuse), which
## cut its own predicted flash / sound / tracer short.
func _fire_tick(p, s: Dictionary, b: int, pressed: int, _dt: float) -> void:
	var buf: Dictionary = s.get_or_add("buf", {})
	var fresh: bool = (pressed & 4) != 0 or WF.buf_want(buf, "fire", _now)
	if p.grab_target != null or p.knocked > 0.0 or p.vehicle != null:
		if pressed & 4:
			_refuse(p, s, 1)
		return
	if not ((b & 4) or fresh) or float(s.cd) > 0.0 or float(s.get("raise", 0.0)) > 0.0:
		return
	WF.buf_take(buf, "fire")
	# a coworker right in front of you: the slap is a shove (melee) instead of a shot (it cancels a reload, like a knife)
	if fresh:
		var m := _melee_target(p)
		if m > 0:
			_cancel_reload(s)
			_melee(p, s, m)
			_refuse(p, s, 3)   # (the client may have drawn a shot: no shot left the gun)
			return
	if float(s.get("rl", 0.0)) > 0.0:
		if fresh:
			_refuse(p, s, 2)
		return
	var w := _cur_weapon(s)
	_fire(p, s, w, pressed | (4 if fresh else 0))


## A people's client draws its own shots on the press (game feel tier 1): the server's echo of those (the
## gunshot, the tracer, the dry click, the reload sounds) goes to everyone else. Bots and headless hosts have
## no client drawing for them, so they get the echo as before.
const LOCAL_KINDS := ["line", "burst", "pellets", "rocket", "coffee"]
var _echo_skip := 0          # the shooter whose echo the current shot skips (set round a shot)
var _fired_note := false     # the shot's first tracer also tells its shooter the count (_c_fired)
var refusals := 0            # (labs)


func _predicts(pid: int) -> bool:
	if pid <= 0 or _is_bot(pid):
		return false
	var p = game.players_by_peer.get(pid)
	if p == null or not p.has_cam:
		return false
	return pid != 1 or (not Net.dedicated and not _headless)


## _fx_all without the peer whose client already played it.
func _fx_skip(pid: int, method: String, args: Array) -> void:
	if not _predicts(pid):
		_fx_all(method, args)
		return
	if method == "_c_sound" and Net.lab != "":
		snd_log[args[0]] = int(snd_log.get(args[0], 0)) + 1
	if pid != 1 and not Net.dedicated and not _headless:
		callv(method, args)
	for q in Net.players.keys():
		if q != 1 and q != pid and multiplayer.get_peers().has(q):
			callv("rpc_id", [q, method] + args)
	if method == "_c_shot" and _fired_note and pid == _echo_skip:
		_fired_note = false
		var n := int((pl.get(pid, {}) as Dictionary).get("fired", 0))
		if pid == 1:
			_c_fired(n, args[1], args[2])
		elif multiplayer.get_peers().has(pid):
			rpc_id(pid, "_c_fired", n, args[1], args[2])


## The trigger came up: tell a predicting shooter's client how many shots it really got (a held trigger can
## end a tick apart on the two sides; the client cuts a shot it drew that the server never fired).
func _tell_count(p, s: Dictionary) -> void:
	var pid: int = p.peer_id
	if not _predicts(pid):
		return
	if pid == 1:
		_c_refuse(0, int(_held(s).ammo), int(s.get("fired", 0)))
	elif multiplayer.get_peers().has(pid):
		rpc_id(pid, "_c_refuse", 0, int(_held(s).ammo), int(s.get("fired", 0)))


## Tell a shooter's client its pull didn't fire (why: 1 knocked / carrying, 2 reloading, 3 a melee instead,
## 4 empty), with how many shots the server has fired for it in all: the client stops every shot it drew past
## that count (later pulls in flight would be refused too; one that wasn't shows late through _c_fired).
func _refuse(p, s: Dictionary, why: int) -> void:
	var pid: int = p.peer_id
	if not _predicts(pid) or _now - float(s.get("ref_t", -9.0)) < 0.15:
		return
	s.ref_t = _now if why != 4 else _now - 0.1   # (a dry trigger: still told again soon)
	refusals += 1
	var w := _held(s)
	if pid == 1:
		_c_refuse(why, int(w.ammo), int(s.get("fired", 0)))
	elif multiplayer.get_peers().has(pid):
		rpc_id(pid, "_c_refuse", why, int(w.ammo), int(s.get("fired", 0)))


## The controller's RB (MELEE_BIT, local_input_bits): a shove (the core slap: coworkers, the copier jam, the
## radios) and a melee hit on the nearest one in reach. It never fires.
func _melee_press(p, s: Dictionary) -> bool:
	if p.grab_target != null or p.knocked > 0.0 or p.vehicle != null:
		return false
	if float(p.slap_cd) <= 0.0:
		p._slap()
	if float(s.cd) > 0.0:
		return false   # (buffered: tried again until BUFFER_T runs out)
	var m := _melee_target(p)
	if m > 0:
		_cancel_reload(s)
		_melee(p, s, m)
	return true


## (A person's client decides "shove or shoot" on the coworkers as it draws them (_gf_melee_near): for them the
## server decides on the same view, rewound by the lag the hit test uses (_view_lag / _seen), so a coworker
## stepping into reach during the ping doesn't make the two sides disagree.)
func _melee_target(p) -> int:
	var o := Vector2(p.global_position.x, p.global_position.z)
	var f := Vector2(p.aim_flat.x, p.aim_flat.z).normalized()
	var best := 0
	var bd := 1e9
	var lag := _view_lag(p.peer_id) if _predicts(p.peer_id) else 0.0
	for id in crowd.z:
		var d: Dictionary = _seen(crowd.z[id], lag)
		var rel := Vector2(d.x, d.z) - o
		var dist := rel.length()
		if dist < 1.35 + float(d.r) and dist > 0.01 and f.angle_to(rel / dist) < deg_to_rad(70.0) and dist < bd:
			bd = dist
			best = id
	return best


func _melee(p, s: Dictionary, id: int) -> void:
	s.cd = 0.45
	var d: Dictionary = crowd.z[id]
	var dir := (Vector2(d.x, d.z) - Vector2(p.global_position.x, p.global_position.z)).normalized()
	var dmg := 90.0
	_hit(p.peer_id, id, dmg, dir * 6.0, "melee", 0.7)
	_fx_all("_c_sound", ["slap", Vector3(d.x, 1.2, d.z), 0.9, 0.9])


func _fire(p, s: Dictionary, w: Dictionary, pressed: int) -> void:
	var spec: Dictionary = WEAPONS.get(str(w.w), WEAPONS["P9 PISTOL"])
	if int(w.ammo) == 0:
		# empty: reload if there's a reserve, else click (the gun stays yours until a wall or a SUPPLY ORDER fills it)
		# (owner 2026-12-05: no LOW AMMO text; an empty gun dry-fires with a click, then reloads if it can)
		if pressed & 4:
			_fx_skip(p.peer_id, "_c_sound", ["dl_dryfire", _muzzle(p), 0.55, 1.0])
		_refuse(p, s, 4)   # (a held trigger too: the client may have counted one more round than there was)
		if _can_reload(w):
			_start_reload(p, s, w)
		else:
			s.cd = 0.4
		return
	var kind: String = spec.kind
	if kind in ["nade", "fax", "trophy"] and not (pressed & 4):
		return   # throwables: one per press
	if kind == "shred" and float(s.get("heat_lock", 0.0)) > _now:
		return
	s.cd = float(spec.cd) * (0.77 if (s.perks as Array).has("TRIGGER TONIC") else 1.0)
	if int(w.ammo) > 0:
		w.ammo = int(w.ammo) - 1
	stats.shots += 1
	s.fired = int(s.get("fired", 0)) + 1
	if Net.lab != "":
		shots_by[p.peer_id] = int(shots_by.get(p.peer_id, 0)) + 1
	var up := bool(w.up)
	var dmg: float = float(spec.dmg) * (2.0 if up else 1.0)
	_echo_skip = p.peer_id if kind in LOCAL_KINDS and _predicts(p.peer_id) else 0
	_fired_note = _echo_skip != 0
	s.bloom = minf(WF.DL_SPREAD.bloom_max, float(s.get("bloom", 0.0)) + WF.dl_bloom_add(str(w.w)))
	s.bt = _now
	_gun_sound(p, str(w.w), up)
	_sroll = [int(p.peer_id), int(s.fired), 0]
	_fire_kind(p, s, w, spec, kind, up, dmg)
	_sroll = []
	_echo_skip = 0


func _fire_kind(p, s: Dictionary, w: Dictionary, spec: Dictionary, kind: String, up: bool, dmg: float) -> void:
	match kind:
		"cone":
			_cone(p, 6.0, 30.0, dmg, float(spec.push), 0.3 if not up else 1.0, "gun", 3)
		"nade":
			_throw_nade(p, "cake" if str(w.w) == "BEEPER DECOY" else "toner", up)
		"club":
			_club(p, dmg, float(spec.push))
		"speaker":
			_cone(p, 7.0, 40.0, dmg, float(spec.push), 0.6, "gun", 1)
			s.speak_t = _now
		"laser":
			_laser(p)
		"shred":
			_shred(p, s, dmg, float(spec.push))
		"coffee":
			var end := _shoot_line(p, dmg, float(spec.push), 1, 2, 26.0, _spread(p, s, kind))
			var r := 2.0 * (1.6 if up else 1.0)
			_shot_blast(p, end, r, dmg * 0.4, 5.0, "gun", 0.5)
			if not shot_void:
				_fx_all("_c_boom", [0, end, "coffee"])
		"fax":
			_throw_fax(p, dmg, up)
		"pellets":
			var sp := _spread(p, s, "pellets")
			for k in int(spec.get("pellets", 6)) * (2 if up else 1):
				_shoot_line(p, float(spec.dmg) * (1.5 if up else 1.0), float(spec.push), 1, 0, 11.0, sp)
		"trophy":
			_shoot_line(p, 1.0, 0.5, 1, 0)
			_say("DUD.", false)
			if (s.slots as Array).size() > 1:
				(s.slots as Array).remove_at(int(s.cur))
				s.cur = 0
			else:
				(s.slots as Array)[int(s.cur)] = _weapon("P9 PISTOL")
		"burst":
			# three rounds a pull (the round counted above is the first); fewer if the magazine runs dry
			var hip2 := _spread(p, s, "line")
			var n3 := 1 + mini(2, int(w.ammo))
			w.ammo = int(w.ammo) - (n3 - 1)
			for k in n3:
				_shoot_line(p, dmg, float(spec.push), 2 if up else 1, 0, float(spec.get("rng", 26.0)), hip2 + 0.012 * k)
		"rocket":
			# a hitscan rocket: the warhead bursts on the first thing it meets (a wall, junk or a zombie)
			var end2 := _shoot_line(p, dmg * 0.35, float(spec.push), 1, 3, 30.0, _spread(p, s, kind))
			var r2 := 3.6 * (1.4 if up else 1.0)
			_shot_blast(p, end2, r2, dmg, float(spec.push), "boom", 0.9)
			if not shot_void:
				_fx_all("_c_boom", [0, end2, "rocket"])
		_:
			var hip := _spread(p, s, kind)
			var reach := float(spec.get("rng", 26.0))
			if str(w.w) == "KR-45 SMG" and up:
				_shoot_line(p, dmg * 0.5, float(spec.push), 1, 0, reach, 0.05 + hip)
				_shoot_line(p, dmg * 0.5, float(spec.push), 1, 0, reach, 0.05 + hip)
			else:
				_shoot_line(p, dmg, float(spec.push), 99 if up and int(spec.get("pierce", 1)) > 1 else int(spec.get("pierce", 1)), int(spec.get("vis", 0)), reach, hip)


func _gun_sound(p, wname: String, up: bool) -> void:
	var g: Array = GUN_SFX.get(wname, [])
	if not g.is_empty():
		_fx_skip(_echo_skip, "_c_sound", [g[0], _muzzle(p), float(g[2]) * (1.25 if up else 1.0), float(g[1]) * (0.85 if up else 1.0)])


## A cone in front of you (extinguisher foam, speakerphone): pushes coworkers (and friends) away.
func _cone(p, rng: float, deg: float, dmg: float, push: float, stun: float, how: String, vis: int) -> void:
	var o := Vector2(p.global_position.x, p.global_position.z)
	var f := Vector2(p.aim_flat.x, p.aim_flat.z).normalized()
	p.facing = Vector3(f.x, 0, f.y)
	for id in crowd.z.keys():
		if not crowd.z.has(id):
			continue
		var d: Dictionary = crowd.z[id]
		var rel := Vector2(d.x, d.z) - o
		var dist := rel.length()
		if dist < rng + float(d.r) and dist > 0.05 and absf(f.angle_to(rel / dist)) < deg_to_rad(deg):
			_hit(p.peer_id, id, dmg, (rel / dist) * push, how, stun)
	for q in players():
		if q == p or q.eliminated:
			continue
		var rel2 := Vector2(q.global_position.x, q.global_position.z) - o
		var dist2 := rel2.length()
		if dist2 < rng * 0.8 and dist2 > 0.05 and absf(f.angle_to(rel2 / dist2)) < deg_to_rad(deg):
			q.apply_central_force(Vector3(rel2.x / dist2, 0, rel2.y / dist2) * push * q.mass * 6.0)
	var t := int(_now * 10.0)
	if t % 2 == 0:
		_fx_all("_c_spray", [_muzzle(p), Vector3(f.x, 0, f.y), vis])


## Golf club: a wide swing that launches coworkers.
func _club(p, dmg: float, push: float) -> void:
	var o := Vector2(p.global_position.x, p.global_position.z)
	var f := Vector2(p.aim_flat.x, p.aim_flat.z).normalized()
	var n := 0
	for id in crowd.z.keys():
		if n >= 3 or not crowd.z.has(id):
			continue
		var d: Dictionary = crowd.z[id]
		var rel := Vector2(d.x, d.z) - o
		var dist := rel.length()
		if dist < 2.1 + float(d.r) and dist > 0.05 and absf(f.angle_to(rel / dist)) < deg_to_rad(80.0):
			_hit(p.peer_id, id, dmg, (rel / dist) * push, "melee", 1.2)
			n += 1
	p.slap_anim = 0.25
	_fx_all("_c_sound", ["slap" if n > 0 else "kart_skid", p.global_position, 1.0, 0.7])


## Thrown grenades (toner, cake): one launch event; every client flies the same arc, the server
## sends the boom. Nothing here is a synced entity.
func _throw_nade(p, kind: String, up: bool) -> void:
	var o: Vector3 = p.global_position + Vector3.UP * 0.8 + p.aim_flat * 0.5
	var pitch: float = clampf(p.aim.y + 0.35, 0.1, 0.9)
	var v: Vector3 = p.aim_flat * 10.0 * cos(pitch) + Vector3.UP * (3.0 + 7.0 * sin(pitch))
	_shot_n += 1
	_nades.append({"id": _shot_n, "pos": o, "vel": v, "t": 0.0, "kind": kind, "by": p.peer_id, "up": up, "rest": false})
	_fx_all("_c_nade", [_shot_n, o, v, kind])


func _nade_tick(dt: float) -> void:
	if _nades.is_empty():
		return
	var space := get_world_3d().direct_space_state
	var keep: Array = []
	for nd in _nades:
		nd.t = float(nd.t) + dt
		var pos: Vector3 = nd.pos
		var v: Vector3 = nd.vel
		if str(nd.kind) == "fax":
			if not _fax_step(nd):
				keep.append(nd)
			continue
		if not nd.rest:
			v.y -= 9.8 * dt
			var nxt := pos + v * dt
			var rq := PhysicsRayQueryParameters3D.create(pos, nxt)
			rq.collision_mask = 1
			var hit := space.intersect_ray(rq)
			if not hit.is_empty():
				var nrm: Vector3 = hit.normal
				v = v.bounce(nrm) * 0.4
				nxt = hit.position + nrm * 0.05
			if nxt.y < 0.12:
				nxt.y = 0.12
				v.y = absf(v.y) * 0.3
				v.x *= 0.6
				v.z *= 0.6
				if v.length() < 0.6:
					nd.rest = true
					v = Vector3.ZERO
			pos = nxt
		nd.pos = pos
		nd.vel = v
		if _nade_done(nd):
			continue
		keep.append(nd)
	_nades = keep


## true = it went off (removed)
func _nade_done(nd: Dictionary) -> bool:
	var pos: Vector3 = nd.pos
	match str(nd.kind):
		"toner":
			if float(nd.t) >= 1.4:
				_boom(nd, pos, 3.5 * (1.3 if nd.up else 1.0), 380.0 * (2.0 if nd.up else 1.0), 9.0)
				return true
		"cake":
			# the decoy: every coworker within 12 m stops to eat it, then it goes off in frosting
			if nd.rest and not nd.has("lured"):
				nd.lured = float(nd.t)
				crowd.lures.append([Vector2(pos.x, pos.z), 12.0, 6.0, "cake"])
				_fx_all("_c_sound", ["jingle", pos, 1.0, 1.6])
			if nd.has("lured"):
				var since: float = float(nd.t) - float(nd.lured)
				var booms: int = 3 if nd.up else 1
				var done := int(nd.get("booms", 0))
				if since >= 6.0 + done * 0.8 and done < booms:
					nd.booms = done + 1
					_boom(nd, pos, 4.0, 520.0, 10.0, done + 1 >= booms)
					return done + 1 >= booms
			if float(nd.t) > 14.0:
				_boom(nd, pos, 4.0, 520.0, 10.0)
				return true
		"fax":
			return _fax_step(nd)
	return false


func _boom(nd: Dictionary, pos: Vector3, r: float, dmg: float, push: float, last := true) -> void:
	var by := int(nd.by)
	if str(nd.kind) == "cake":
		for i in range(crowd.lures.size() - 1, -1, -1):
			if (crowd.lures[i][0] as Vector2).distance_to(Vector2(pos.x, pos.z)) < 0.5 and last:
				crowd.lures.remove_at(i)
	for id in crowd.blast(Vector2(pos.x, pos.z), r, dmg, push, by, "boom", 1.0):
		if crowd.z.has(id) and by > 0:
			_earn(by, HIT_PAY)
	_knock_players(Vector2(pos.x, pos.z), r * 0.85, push * 0.7, by)
	_fx_all("_c_boom", [int(nd.id) if last else 0, pos, str(nd.kind)])


## Friendly fire is knockback only: friends get sent sprawling, never hurt. Counts for the blame award.
func _knock_players(at: Vector2, r: float, push: float, by: int) -> void:
	for q in players():
		if q.eliminated:
			continue
		var rel := Vector2(q.global_position.x, q.global_position.z) - at
		var d := rel.length()
		if d < r:
			var dir := rel / d if d > 0.05 else Vector2(1, 0)
			q.apply_central_impulse(Vector3(dir.x, 0.6, dir.y) * push * q.mass * 0.6)
			q.knock(1.0)
			if by > 0 and by != q.peer_id and pl.has(by):
				pl[by].blame = int(pl[by].blame) + 1


func _muzzle(p) -> Vector3:
	return p.global_position + Vector3.UP * 0.35 + p.aim_flat * 0.45


## Third person (owner, 2026-12-05): where the crosshair points. The camera ray (input "o" + "a") goes to the
## first wall, junk or zombie body it meets; the gun then fires from its muzzle toward that point, so the
## crosshair is what you hit, and a wall between the gun and the target (the camera sees past a corner the
## gun can't) stops the shot (_shoot_line's ray). Bots have no camera: their flat aim.
func _cam_dir(p, o: Vector3) -> Vector2:
	var f := Vector2(p.aim_flat.x, p.aim_flat.z).normalized()
	if _cam_state(p) <= 0:
		return f
	var a: Vector3 = (p.aim as Vector3).normalized()
	var co: Vector3 = p.cam_o
	var far := 60.0
	var rq := PhysicsRayQueryParameters3D.create(co, co + a * far)
	rq.exclude = _player_rids()
	rq.collision_mask = 1
	var hit: Dictionary = p.get_world_3d().direct_space_state.intersect_ray(rq)
	if not hit.is_empty():
		far = co.distance_to(hit.position)
	var c2 := Vector2(co.x, co.z)
	var a2 := Vector2(a.x, a.z)
	var al := a2.length()
	if al > 0.05:
		var ad := a2 / al
		for id in crowd.z:
			var d: Dictionary = crowd.z[id]
			var rel := Vector2(d.x, d.z) - c2
			var along := rel.dot(ad)   # (flat metres)
			if along <= 0.0 or absf(rel.cross(ad)) > float(d.r) + 0.1:
				continue
			var t := along / al         # (metres along the 3D ray)
			if t >= far:
				continue
			var y := co.y + a.y * t - float(d.y)
			if y > -0.2 and y < 1.9 * float(Crowd.KINDS[d.k][2]):
				far = t
	var tgt := co + a * far
	var v := Vector2(tgt.x - o.x, tgt.z - o.z)
	if v.length() < 0.8 or v.normalized().dot(f) < 0.2:
		return f   # (right up against something, or the point is behind the gun: straight ahead)
	return v.normalized()


## Aim assist (like paintball's): snap to a coworker within ~10 degrees in front, in sight. Third person:
## around where the crosshair points, and a small cone (3 degrees) for someone aiming with a camera.
func _aim(p, o: Vector3, deg := 10.0, rng := 24.0) -> Vector2:
	var f := _cam_dir(p, o)
	if _cam_state(p) > 0:
		deg = minf(deg, 3.0)
	var best := f
	var ba := deg_to_rad(deg)
	var o2 := Vector2(o.x, o.z)
	var space: PhysicsDirectSpaceState3D = p.get_world_3d().direct_space_state
	for id in crowd.z:
		var d: Dictionary = crowd.z[id]
		var rel := Vector2(d.x, d.z) - o2
		var dist := rel.length()
		if dist < 0.3 or dist > rng:
			continue
		var a := f.angle_to(rel / dist)
		if absf(a) >= ba:
			continue
		var rq := PhysicsRayQueryParameters3D.create(o, Vector3(d.x, o.y, d.z))
		rq.exclude = _player_rids()
		rq.collision_mask = 1
		var hit := space.intersect_ray(rq)
		if not hit.is_empty() and not (hit.collider is RigidBody3D and not hit.collider.freeze):
			continue
		ba = absf(a)
		best = rel / dist
	return best


var _rids_t := -1.0
var _rids: Array = []


func _player_rids() -> Array:
	if _now != _rids_t:
		_rids_t = _now
		_rids = []
		for q in players():
			_rids.append(q.get_rid())
	return _rids


## Hitscan line (staples, shirts): hits the first `pierce` coworkers before a wall. Returns the end point.
func _shoot_line(p, dmg: float, push: float, pierce: int, vis: int, rng := 26.0, spread := 0.0) -> Vector3:
	shot_void = false
	var cst := _cam_state(p)
	if cst > 0:
		return _cam_shot(p, dmg, push, pierce, vis, rng, spread)
	var o := _muzzle(p)
	if cst < 0:
		shot_void = true   # (a camera we can't trust: the shot is blocked, no bot aim to fall back on)
		if Net.lab != "":
			last_shot = {"blocked": true}
		return o
	var dir := _aim(p, o, 10.0 if _is_bot(p.peer_id) else 0.0)   # (aim assist is the bots'; a person gets none)
	if spread > 0.0:
		dir = dir.rotated(randf_range(-spread, spread))
	p.facing = Vector3(dir.x, 0, dir.y)
	var o2 := Vector2(o.x, o.z)
	var space: PhysicsDirectSpaceState3D = p.get_world_3d().direct_space_state
	var rq := PhysicsRayQueryParameters3D.create(o, o + Vector3(dir.x, 0, dir.y) * rng)
	rq.exclude = _player_rids()   # shots pass friends (no friendly fire), stop at walls and junk
	rq.collision_mask = 1
	var hit := space.intersect_ray(rq)
	var wall := rng
	if not hit.is_empty():
		wall = o.distance_to(hit.position)
		var c = hit.collider
		if c is RigidBody3D and not c.freeze:
			c.apply_impulse(Vector3(dir.x, 0, dir.y) * 3.0, hit.position - c.global_position)
	var cands: Array = []
	for id in crowd.z:
		var d: Dictionary = crowd.z[id]
		var rel := Vector2(d.x, d.z) - o2
		var along := rel.dot(dir)
		if along < 0.0 or along > wall:
			continue
		if absf(rel.cross(dir)) < float(d.r) + 0.12:
			cands.append([along, id])
	cands.sort_custom(func(a, b): return a[0] < b[0])
	var end := o + Vector3(dir.x, 0, dir.y) * wall
	var n := 0
	for c in cands:
		if n >= pierce:
			break
		var d: Dictionary = crowd.z[c[1]]
		end = Vector3(d.x, o.y, d.z)
		if _headshot(p, d):
			stats.heads = int(stats.get("heads", 0)) + 1
			_hit(p.peer_id, c[1], dmg * HEAD_X, dir * push, "head", 0.15)
		else:
			_hit(p.peer_id, c[1], dmg, dir * push, "gun", 0.15)
		n += 1
	_fx_skip(_echo_skip, "_c_shot", [o, end, vis])
	return end


## Owner 2026-12-06: "bullets aren't going where I aim. It should shoot where my cursor is so I can go for
## headshots". A person's shot (has_cam): the camera ray through the crosshair (input "o" + "a", the client's
## own, never the body's flat aim) is THE shot. Its first hit (a coworker's head or body, or a wall / junk) is
## the target; the bullet then flies from the muzzle to that point. No aim assist for people. Hip fire wobbles
## the ray a little (_spread), aimed down sights not at all. A wall right at the muzzle (within MUZZLE_BLOCK m:
## the gun pokes into a corner the camera sees past) still stops it; anything further the camera saw past is
## fine. Coworkers past the first (pierce) are hit in order along the same ray, before the wall.
## Before (v0.25.1) the shot was a flat 2D line at chest height, snapped 3 degrees to the nearest body centre,
## with its spread rotating the flat line: a head-aimed shot hit the body or nothing.
const MUZZLE_BLOCK := 1.2
const HEAD_R := 0.26          # head sphere radius (x the type's scale)
var shot_log: Array = []      # (labs) [id, "head" / "body", aimed t] per person's hit
var last_shot := {}           # (labs) the last person's shot: camera ray, wall, candidates


## Where a coworker's head is: the middle of the zombie models' head bone (measured over their walk / run /
## idle / attack clips with the root motion taken out: ~1.42 m up and ~0.22 m ahead of the feet at scale 1;
## crowd.gd draws them at height 1.78 x scale). A CRAWLER's is low and out in front (crowd.gd LEAN).
func _head_pos(d: Dictionary) -> Vector3:
	var sc: float = float(Crowd.KINDS[d.k][2])
	var yaw := float(d.get("yaw", 0.0))
	if not bool(d.get("legs", true)):
		return Vector3(d.x - sin(yaw) * 0.75, 0.45, d.z - cos(yaw) * 0.75)
	return Vector3(d.x - sin(yaw) * 0.22 * sc, float(d.y) + 1.42 * sc, d.z - cos(yaw) * 0.22 * sc)


## Ray (o + a t, |a| = 1) against a sphere: the entry t, or -1.
static func _ray_sphere(o: Vector3, a: Vector3, c: Vector3, r: float) -> float:
	var m := o - c
	var b := m.dot(a)
	var cc := m.dot(m) - r * r
	var disc := b * b - cc
	if disc < 0.0:
		return -1.0
	var t := -b - sqrt(disc)
	return t if t >= 0.0 else (-b + sqrt(disc) if -b + sqrt(disc) >= 0.0 else -1.0)


## Ray against an upright cylinder (centre c2 on the floor plan, radius r, y0..y1): the entry t, or -1.
static func _ray_cyl(o: Vector3, a: Vector3, c2: Vector2, r: float, y0: float, y1: float) -> float:
	var ox := o.x - c2.x
	var oz := o.z - c2.y
	var qa := a.x * a.x + a.z * a.z
	var best := -1.0
	if qa > 1e-6:
		var qb := 2.0 * (ox * a.x + oz * a.z)
		var qc := ox * ox + oz * oz - r * r
		var disc := qb * qb - 4.0 * qa * qc
		if disc >= 0.0:
			var sq := sqrt(disc)
			for t in [(-qb - sq) / (2.0 * qa), (-qb + sq) / (2.0 * qa)]:
				var y: float = o.y + a.y * t
				if t >= 0.0 and y >= y0 and y <= y1:
					best = t
					break
	if absf(a.y) > 1e-5:   # the caps (looking down on a short one)
		for yc in [y1, y0]:
			var t2: float = (yc - o.y) / a.y
			if t2 >= 0.0 and (best < 0.0 or t2 < best):
				var px := ox + a.x * t2
				var pz := oz + a.z * t2
				if px * px + pz * pz <= r * r:
					best = t2
	return best


## A coworker along a camera ray: [t, head?] or [] (missed). The head is tried first: a ray through the head
## is a headshot even where it also clips the shoulders.
func _ray_zombie(o: Vector3, a: Vector3, d: Dictionary) -> Array:
	var sc: float = float(Crowd.KINDS[d.k][2])
	var th := _ray_sphere(o, a, _head_pos(d), HEAD_R * sc)
	var r := float(d.r) * 0.8 + 0.05
	var tb := -1.0
	if bool(d.get("legs", true)):
		tb = _ray_cyl(o, a, Vector2(d.x, d.z), r, float(d.y), float(d.y) + 1.3 * sc)
	else:
		tb = _ray_cyl(o, a, Vector2(d.x, d.z), r, 0.0, 0.6)
	if th >= 0.0 and (tb < 0.0 or th <= tb + 0.35 * sc):
		return [th, true]
	if tb >= 0.0:
		return [tb, false]
	return []


## A random direction within `spread` radians of `a` (hip fire's wobble, a shotgun's pellets). `rng`: the
## shot's own seeded roll (WF.shot_rng), so the shooter's client and the server draw the same deviation.
static func _wobble(a: Vector3, spread: float, rng: RandomNumberGenerator = null) -> Vector3:
	if spread <= 0.0:
		return a
	var side := a.cross(Vector3.UP)
	if side.length() < 0.01:
		side = Vector3.RIGHT
	side = side.normalized()
	var up := side.cross(a).normalized()
	var ang := (rng.randf() if rng != null else randf()) * TAU
	var mag := tan(spread * sqrt(rng.randf() if rng != null else randf()))
	return (a + (side * cos(ang) + up * sin(ang)) * mag).normalized()


## Lag compensation for people's shots: a client draws each coworker one packet (crowd.gd SEND_HZ) behind
## the server, plus the trip there, and its shot arrives a trip later. A person aims at what they SEE, so their
## ray is tested against where the coworkers were then (this history: ~0.5 s of positions, every tick).
var _zhist: Array = []   # [[time, {id: [x, y, z, yaw]}], ...] newest last
const ZHIST_T := 0.5


func _zhist_push() -> void:
	if crowd == null:
		return
	var snap := {}
	for id in crowd.z:
		var d: Dictionary = crowd.z[id]
		snap[id] = [float(d.x), float(d.y), float(d.z), float(d.get("yaw", 0.0))]
	_zhist.append([_now, snap])
	while _zhist.size() > 2 and float(_zhist[0][0]) < _now - ZHIST_T:
		_zhist.pop_front()


## How far back a person's view of the coworkers is (s): one packet period plus the round trip.
func _view_lag(pid: int) -> float:
	var rtt := 0.0
	var mp := multiplayer.multiplayer_peer
	if pid != 1 and mp is ENetMultiplayerPeer and Net.is_peer(pid):
		var pp: ENetPacketPeer = (mp as ENetMultiplayerPeer).get_peer(pid)
		if pp != null:
			rtt = pp.get_statistic(ENetPacketPeer.PEER_ROUND_TRIP_TIME) / 1000.0
	return clampf(1.0 / Crowd.SEND_HZ + rtt, 0.0, ZHIST_T - 0.05) if pid != 1 or Net.dedicated else 1.0 / Crowd.SEND_HZ


## A coworker as this shooter saw it (lag seconds ago): the dict with its old position, or itself.
func _seen(d: Dictionary, lag: float) -> Dictionary:
	if lag <= 0.0 or _zhist.is_empty():
		return d
	var want := _now - lag
	for i in range(_zhist.size() - 1, -1, -1):
		if float(_zhist[i][0]) <= want:
			var old: Array = (_zhist[i][1] as Dictionary).get(d.id, [])
			if old.is_empty():
				return d
			var c := d.duplicate()
			c.x = old[0]
			c.y = old[1]
			c.z = old[2]
			c.yaw = old[3]
			return c
	return d


## How far a person's camera may be from their body (the pivot over it) to be trusted: Deadline's rig is at most
## cam_dist_max (3 m) out plus the shoulder offset (~1 m); the rest is slack for the client drawing the body a
## packet behind. player.gd trusts input "o" up to 18 m (CAM_ORIGIN_MAX, for zoomed-out modes): far too much
## here, where a camera in the next room saw (and shot) through any wall more than MUZZLE_BLOCK from the gun.
const CAM_TRUST := 4.5
var shot_void := false        # the last _shoot_line went nowhere (a blocked camera): no blast
var _cam_ok := {}             # pid -> [_now, state] (one check a tick)


## A shooter's camera: 1 = a trusted camera (the crosshair ray is the shot), 0 = none (a bot: its flat aim), -1 =
## a person's camera that can't be trusted (too far from the body, behind a wall from the head, or input "o"
## sent but dropped by player.gd): the shot is blocked.
func _cam_state(p) -> int:
	var pid: int = p.peer_id
	var c: Array = _cam_ok.get(pid, [])
	if not c.is_empty() and float(c[0]) == _now:
		return int(c[1])
	var st := 0
	if p.has_cam:
		var pivot: Vector3 = p.global_position + Vector3.UP * 0.9
		var co: Vector3 = p.cam_o
		st = 1
		if co.distance_to(pivot) > CAM_TRUST:
			st = -1
		else:
			var rq := PhysicsRayQueryParameters3D.create(pivot, co)
			rq.exclude = _player_rids()
			rq.collision_mask = 1
			var hit: Dictionary = p.get_world_3d().direct_space_state.intersect_ray(rq)
			if not hit.is_empty() and not (hit.collider is RigidBody3D and not hit.collider.freeze) and (hit.position as Vector3).distance_to(co) > 0.3:
				st = -1   # (a static wall between your head and your camera: the rig never puts it there)
	elif (game.inputs.get(pid, {}) as Dictionary).has("o") and not _is_bot(pid):
		st = -1   # (sent one, but player.gd threw it out as too far)
	_cam_ok[pid] = [_now, st]
	return st


## Where a camera ray (o + a t) first leaves the space it can be in above the walls: the office walls are 2.6 m
## (Floor.WALL_H) and their ceilings sit on them; the Cubicle Farm (the atrium) goes up to FARM_CEIL with its
## tall upper walls round it. Those ceilings and upper walls are looks only (no colliders), so a ray aimed over
## a wall top flew on into the rooms beyond (v0.25.2 review: rocket and coffee blasts through walls). Above
## WALL_H a ray may only be inside the Farm's box, under its ceiling. Returns the t it stops at (<= t1).
static func _ceil_clip(o: Vector3, a: Vector3, t0: float, t1: float) -> float:
	var wh := Floor.WALL_H
	# the stretch [ha, hb] of the ray that is above the wall tops
	var ha := -INF
	var hb := INF
	if absf(a.y) < 1e-6:
		if o.y <= wh:
			return t1
	else:
		var tw := (wh - o.y) / a.y
		if a.y > 0.0:
			ha = tw
		else:
			hb = tw
	ha = maxf(ha, t0)
	hb = minf(hb, t1)
	if ha >= hb:
		return t1
	# the stretch [fa, fb] inside the Farm's box, under its ceiling
	var R: Array = Floor.ROOMS[Floor.FARM]
	var lo := Vector3(float(R[1]), -1000.0, float(R[3]))
	var hi := Vector3(float(R[2]), Floor.FARM_CEIL, float(R[4]))
	var fa := -INF
	var fb := INF
	for ax in [0, 1, 2]:
		if absf(a[ax]) < 1e-6:
			if o[ax] < lo[ax] or o[ax] > hi[ax]:
				return ha   # (never in it)
			continue
		var u: float = (lo[ax] - o[ax]) / a[ax]
		var v: float = (hi[ax] - o[ax]) / a[ax]
		fa = maxf(fa, minf(u, v))
		fb = minf(fb, maxf(u, v))
	if fa > ha + 0.001 or fb < ha:
		return ha            # (over a wall top outside the Farm: an office ceiling)
	return minf(t1, fb)      # (in the Farm: it stops at its ceiling or its upper walls)


## Rocket and coffee: the blast where a shot ended, only on coworkers in sight of its middle (no 2D radius
## through a wall into the next room) and near its height. None for a shot that went nowhere, or that stopped
## high in the Farm's ceiling or upper walls (more than BLAST_HIGH over the floor under it).
const BLAST_HIGH := 2.7
func _shot_blast(p, end: Vector3, r: float, dmg: float, push: float, how: String, stun: float) -> void:
	if shot_void:
		return
	var floor_y := Floor.BALCONY_Y if end.y >= Floor.BALCONY_Y - 0.2 and _on_balcony(end) else 0.0
	if end.y - floor_y > BLAST_HIGH:
		return
	# the middle, pulled back off whatever it hit toward the gun (the side it went off on)
	var m := _muzzle(p)
	var back := m - end
	var c := end + back.normalized() * minf(0.35, back.length()) if back.length() > 0.01 else end
	var space: PhysicsDirectSpaceState3D = p.get_world_3d().direct_space_state
	var c2 := Vector2(c.x, c.z)
	for id in crowd.z.keys():
		if not crowd.z.has(id):
			continue
		var d: Dictionary = crowd.z[id]
		var q := Vector2(d.x, d.z)
		var dd := q.distance_to(c2)
		if dd >= r + float(d.r) or absf(float(d.y) + 0.8 - c.y) > r + 1.0:
			continue
		# a wall between (blocked low AND just under the wall tops; a desk or a cubicle partition only blocks low):
		# the blast stays on its side
		var walled := true
		for hy in [clampf(c.y, float(d.y) + 0.3, float(d.y) + 2.2), float(d.y) + Floor.WALL_H - 0.25]:
			var rq := PhysicsRayQueryParameters3D.create(Vector3(c.x, hy, c.z), Vector3(d.x, float(d.y) + (0.9 if hy < float(d.y) + 2.25 else Floor.WALL_H - 0.25), d.z))
			rq.exclude = _player_rids()
			rq.collision_mask = 1
			var hit := space.intersect_ray(rq)
			if hit.is_empty() or (hit.collider is RigidBody3D and not hit.collider.freeze):
				walled = false
				break
		if walled:
			continue
		var dir := (q - c2).normalized() if dd > 0.01 else Vector2(1, 0)
		crowd.damage(id, dmg, dir * push * (1.0 - 0.5 * dd / (r + float(d.r))), p.peer_id, how, stun)
		if Net.lab != "":
			blast_log.append(id)


var blast_log: Array = []   # (labs) coworkers a shot's blast reached
var _sroll: Array = []      # the shot being fired: [pid, its number (s.fired), next ray] (seeds its spread)
var dev_log: Array = []     # (labs) [pid, shot number, ray, WF.dev_of offset] of the people's seeded shots


func _cam_shot(p, dmg: float, push: float, pierce: int, vis: int, rng: float, spread: float) -> Vector3:
	var o := _muzzle(p)
	var co: Vector3 = p.cam_o
	var roll: RandomNumberGenerator = null
	if not _sroll.is_empty() and int(_sroll[0]) == int(p.peer_id):
		roll = WF.shot_rng(int(_sroll[0]), int(_sroll[1]), int(_sroll[2]))
		_sroll[2] = int(_sroll[2]) + 1
	var a0 := (p.aim as Vector3).normalized()
	var a := _wobble(a0, spread, roll)
	if Net.lab != "" and roll != null:
		dev_log.append([int(p.peer_id), int(_sroll[1]), int(_sroll[2]) - 1, WF.dev_of(a0, a)])
		if dev_log.size() > 256:
			dev_log.pop_front()
	var t0 := maxf(0.0, (o - co).dot(a) - 0.2)   # (nothing between the camera and you counts)
	var t1 := t0 + rng
	var space: PhysicsDirectSpaceState3D = p.get_world_3d().direct_space_state
	var rq := PhysicsRayQueryParameters3D.create(co + a * t0, co + a * t1)
	rq.exclude = _player_rids()   # (your own body, and friends: no friendly fire)
	rq.collision_mask = 1
	var hit := space.intersect_ray(rq)
	var wall := t1
	if not hit.is_empty():
		wall = co.distance_to(hit.position)
	var roof := _ceil_clip(co, a, t0, wall)   # (an office ceiling, or the Farm's ceiling / upper walls)
	var roofed := roof < wall - 0.001
	if roofed:
		wall = roof
		hit = {}
	var cands: Array = []
	var lag := _view_lag(p.peer_id)
	for id in crowd.z:
		var d: Dictionary = _seen(crowd.z[id], lag)
		var zr := _ray_zombie(co, a, d)
		if not zr.is_empty() and float(zr[0]) >= t0 and float(zr[0]) <= wall:
			cands.append([float(zr[0]), id, bool(zr[1])])
	cands.sort_custom(func(x, y): return x[0] < y[0])
	var tgt := co + a * (float(cands[0][0]) if not cands.is_empty() else wall)
	# the gun's own line to the target: a wall right at the muzzle stops it (nothing else does)
	var mq := PhysicsRayQueryParameters3D.create(o, tgt)
	mq.exclude = _player_rids()
	mq.collision_mask = 1
	var mh := space.intersect_ray(mq)
	if Net.lab != "":
		var seen: Array = []
		for id in crowd.z:
			var sd := _seen(crowd.z[id], lag)
			seen.append([id, str(_head_pos(sd)), str(_ray_zombie(co, a, sd)), str(lag)])
		last_shot = {"seen": seen, "co": co, "a": a, "wall": snappedf(wall, 0.01), "roof": roofed, "wall_hit": str(hit.collider.name) if not hit.is_empty() and hit.collider is Node else "", "cands": cands.size(), "t0": snappedf(t0, 0.01),
			"muzzle": str(mh.position) if not mh.is_empty() else ""}
	if not mh.is_empty() and o.distance_to(mh.position) < MUZZLE_BLOCK and (mh.position as Vector3).distance_to(tgt) > 0.3:
		_fx_skip(_echo_skip, "_c_shot", [o, mh.position, vis])
		if Net.lab != "":
			last_shot["end"] = mh.position
		return mh.position
	var dir3 := tgt - o
	var dir := Vector2(dir3.x, dir3.z).normalized() if Vector2(dir3.x, dir3.z).length() > 0.05 else Vector2(p.aim_flat.x, p.aim_flat.z).normalized()
	p.facing = Vector3(dir.x, 0, dir.y)
	if hit.is_empty() == false and cands.is_empty():
		var c = hit.collider
		if c is RigidBody3D and not c.freeze:
			c.apply_impulse(a * 3.0, hit.position - c.global_position)
	var end := tgt
	var n := 0
	for c in cands:
		if n >= pierce:
			break
		var id: int = c[1]
		if not crowd.z.has(id):
			continue
		end = co + a * float(c[0])
		var head: bool = bool(c[2])   # (Patient Zero's head counts too, since 2026-12-06)
		if Net.lab != "":
			shot_log.append([id, "head" if bool(c[2]) else "body", float(c[0])])
		if head:
			stats.heads = int(stats.get("heads", 0)) + 1
			_hit(p.peer_id, id, dmg * HEAD_X, dir * push, "head", 0.15)
		else:
			_hit(p.peer_id, id, dmg, dir * push, "gun", 0.15)
		n += 1
	_fx_skip(_echo_skip, "_c_shot", [o, end, vis])
	if Net.lab != "":
		last_shot["end"] = end
	return end


## A headshot: the crosshair's camera ray (input "o" + "a") passes through the coworker's head. Bots have no
## camera: a share of their shots count.
func _headshot(p, d: Dictionary) -> bool:
	if d.k == Crowd.CEO:
		return false
	if not p.has_cam:
		var share := lerpf(0.1, 0.3, BotBrain.skill(p.peer_id)) if _bot_vary() else BOT_HEAD
		return randf() < share if not Net.is_peer(p.peer_id) or Net.is_bot(p.peer_id) else false
	var sc: float = float(Crowd.KINDS[d.k][2])
	var head := _head_pos(d)
	var a: Vector3 = p.aim.normalized()
	var v: Vector3 = head - p.cam_o
	var along := v.dot(a)
	if along < 0.5:
		return false
	return (v - a * along).length() < HEAD_R * sc


## Damage a coworker and pay for it.
func _hit(pid: int, id: int, dmg: float, push: Vector2, how: String, stun := 0.0) -> void:
	if pink_t > 0.0 and crowd.z.has(id) and crowd.z[id].k != Crowd.CEO:
		dmg = 1e6
	var r: int = crowd.damage(id, dmg, push, pid, how, stun)
	if r == 1 and pid > 0:
		_earn(pid, HIT_PAY)
	if r > 0:
		_mark(pid, 4 if how == "head" else 1)   # (a headshot that doesn't kill: its own gold tick and sound)


## LASER POINTER: coworkers near the red dot chase it for as long as you hold it.
func _laser(p) -> void:
	var o := _muzzle(p)
	var dir: Vector3 = p.aim
	if dir.y > -0.05:
		dir.y = -0.12
	dir = dir.normalized()
	var space: PhysicsDirectSpaceState3D = p.get_world_3d().direct_space_state
	var to: Vector3 = o + dir * 20.0
	if to.y < 0.0:
		to = o + dir * (o.y / -dir.y)
	var rq := PhysicsRayQueryParameters3D.create(o, to)
	rq.exclude = _player_rids()
	rq.collision_mask = 1
	var hit := space.intersect_ray(rq)
	if not hit.is_empty():
		to = hit.position
	crowd.lures.append([Vector2(to.x, to.z), 7.0, 0.25, "laser"])
	if int(_now * 10.0) % 2 == 0:
		_fx_all("_c_laser", [o, to])


## PAPER SHREDDER: shreds whatever touches it, overheats after 8 s.
func _shred(p, s: Dictionary, dmg: float, push: float) -> void:
	s.heat = float(s.get("heat", 0.0)) + 0.1
	s.heat_at = _now
	if float(s.heat) >= 8.0:
		s.heat = 0.0
		s.heat_lock = _now + 4.0
		return
	var o := Vector2(p.global_position.x, p.global_position.z)
	var f := Vector2(p.aim_flat.x, p.aim_flat.z).normalized()
	for id in crowd.z.keys():
		if not crowd.z.has(id):
			continue
		var d: Dictionary = crowd.z[id]
		var rel := Vector2(d.x, d.z) - o
		var dist := rel.length()
		if dist < 1.5 + float(d.r) and dist > 0.05 and absf(f.angle_to(rel / dist)) < deg_to_rad(55.0):
			_hit(p.peer_id, id, dmg, (rel / dist) * push, "melee", 0.2)
	if int(_now * 10.0) % 3 == 0:
		_fx_all("_c_spray", [_muzzle(p), Vector3(f.x, 0.3, f.y), 1])


## FAX MACHINE: thrown out ~9 m and it faxes itself home, hitting everything on the way (both ways).
func _throw_fax(p, dmg: float, up: bool) -> void:
	_shot_n += 1
	var f := Vector2(p.aim_flat.x, p.aim_flat.z).normalized()
	_nades.append({"id": _shot_n, "kind": "fax", "by": p.peer_id, "dir": f, "t": 0.0, "dmg": dmg * (1.0 if not up else 1.0), "hit": {},
		"pos": p.global_position, "vel": Vector3.ZERO, "up": up, "rest": false})
	_fx_all("_c_fax", [_shot_n, p.eid, Vector3(f.x, 0, f.y), 1.6])


func _fax_step(nd: Dictionary) -> bool:
	var p = game.players_by_peer.get(int(nd.by))
	var T := 1.6
	if p == null or float(nd.t) >= T:
		return true
	var f: float = float(nd.t) / T
	var dist := sin(f * PI) * (9.0 if not nd.up else 13.0)
	var dir: Vector2 = nd.dir
	var at := Vector2(p.global_position.x, p.global_position.z) + dir * (0.6 + dist)
	var half := 0 if f < 0.5 else 1
	for id in crowd.z.keys():
		if not crowd.z.has(id):
			continue
		var d: Dictionary = crowd.z[id]
		var key := "%d_%d" % [id, half]
		if (nd.hit as Dictionary).has(key):
			continue
		if Vector2(d.x, d.z).distance_to(at) < float(d.r) + 0.6:
			nd.hit[key] = true
			_hit(int(nd.by), id, float(nd.dmg), dir * (7.0 if half == 0 else -5.0), "prop", 0.8)
	return false


# ------------------------------------------------------------------ the gamble: box, copier, drops, traps

## A weighted roll, never one of `skip` (the guns you're holding: CoD's box doesn't offer those).
func _roll(skip: Array = []) -> String:
	var total := 0
	for r in ROLLS:
		if not skip.has(r[0]):
			total += int(r[1])
	if total <= 0:
		return ROLLS[0][0]
	var x := randi() % total
	for r in ROLLS:
		if skip.has(r[0]):
			continue
		x -= int(r[1])
		if x < 0:
			return r[0]
	return ROLLS[0][0]


func box_price() -> int:
	return SURPLUS_PRICE if surplus_t > 0.0 else BOX_PRICE


func _box_pos(spot := -1) -> Vector2:
	var b: Array = Floor.BOX_SPOTS[int(box.spot) if spot < 0 else spot]
	return Vector2(b[1], b[2])


## The box standing at a spot: the real one, a BUDGET SURPLUS one, or {} (nothing there).
func _box_at(spot: int) -> Dictionary:
	if spot == int(box.spot) and str(box.state) != "moving":
		return box
	return sale.get(spot, {})


## Every spot with a box on it now (the buttons and the presents show there).
func _box_spots() -> Array:
	var out: Array = []
	for i in Floor.BOX_SPOTS.size():
		if not _box_at(i).is_empty():
			out.append(i)
	return out


## BUDGET SURPLUS (CoD's Fire Sale): a $10 box appears at every box spot for the 30 s.
func _sale_open() -> void:
	for i in Floor.BOX_SPOTS.size():
		if _box_at(i).is_empty():
			sale[i] = {"spot": i, "state": "idle", "t": 0.0, "owner": 0, "item": "", "uses": 0, "limit": 99, "paid": 0}


func _use_box(p, s: Dictionary, spot := -1) -> void:
	var pid: int = p.peer_id
	var bx: Dictionary = box if spot < 0 else _box_at(spot)
	if bx.is_empty():
		return
	var at := _box_pos(int(bx.spot))
	match str(bx.state):
		"idle":
			var free := int(s.get("free_spin", 0)) > 0
			var price := box_price()
			if not free and not _spend(pid, price):
				_nope(pid, "NEED $%d" % price)
				return
			if free:
				s.free_spin = int(s.free_spin) - 1
			s.spins = int(s.spins) + 1
			bx.uses = int(bx.uses) + 1
			bx.owner = pid
			bx.t = 0.0
			bx.paid = 0 if free else price
			if int(bx.uses) > int(bx.limit) and surplus_t <= 0.0 and is_same(bx, box):
				bx.item = "REDACTED"
			else:
				var held: Array = []
				for w in s.slots:
					held.append(str(w.w))
				bx.item = _roll(held)
			bx.state = "spin"
			_fx_all("_c_sting", ["box", Vector3(at.x, 1, at.y), 0.0])   # (CoD) the box's music-box tune while it rolls
		"offer":
			if pid != int(bx.owner) and float(bx.t) < 8.0:
				_nope(pid, "NOT YOURS")
				return
			_give_weapon(s, str(bx.item))
			if pid != int(bx.owner):
				game.announce("FINDERS KEEPERS!", true)
			bx.state = "idle"
			bx.t = 0.0


func _use_copier(p, s: Dictionary) -> void:
	var pid: int = p.peer_id
	if not power:
		_nope(pid, "NO POWER")
		return
	match str(copier.state):
		"idle":
			var w := _cur_weapon(s)
			if bool(w.up):
				_nope(pid, "UPGRADED")
				return
			if not _spend(pid, COPIER_PRICE):
				_nope(pid, "NEED $%d" % COPIER_PRICE)
				return
			copier.owner = pid
			copier.w = w.duplicate()
			copier.t = 0.0
			copier.slaps = 0
			copier.state = "jam" if randf() < 0.1 or Net.lab == "deadline_box" and bool(_lab.get("force_jam", false)) else "copy"
			copier.jam_at = randf_range(1.5, 4.0)
			if copier.state == "jam":
				copier.state = "copy"
				copier.will_jam = true
			else:
				copier.will_jam = false
			# the gun goes into the machine: you're holding your other one meanwhile
			if (s.slots as Array).size() > 1:
				(s.slots as Array).remove_at(int(s.cur))
				s.cur = 0
			else:
				(s.slots as Array)[int(s.cur)] = _weapon("P9 PISTOL")
			s.rl = 0.0
			s.copies = int(s.get("copies", 0)) + 1
			_fx_all("_c_sting", ["copier", Vector3(Floor.COPIER.x, 1, Floor.COPIER.y - 1), 2.0])
		"jam":
			# (owner v0.25.1 "The Augmentor isn't working": a jam only cleared to SLAPS, and in Deadline LMB fires and
			# RMB aims, so a person had no way to slap: it stayed jammed. Now a press on START is a whack too.)
			_unjam_hit()
		"ready":
			# CoD's Pack-a-Punch: the upgraded gun waits in the tray; take it (only you can) before it's shredded
			if pid != int(copier.owner):
				_nope(pid, "NOT YOURS")
				return
			_give_weapon(s, str(copier.w.w), true)
			copier.state = "idle"
			copier.owner = 0
			copier.t = 0.0
			_fx_all("_c_sound", ["jingle", Vector3(Floor.COPIER.x, 1, Floor.COPIER.y - 1), 0.8, 1.2])


const TRAY_T := 15.0


## One whack on a jammed Augmentor (a press on START, or a slap beside it): three and it finishes the job.
func _unjam_hit() -> void:
	if str(copier.state) != "jam":
		return
	copier.slaps = int(copier.slaps) + 1
	_fx_all("_c_sound", ["slap", Vector3(Floor.COPIER.x, 1.2, Floor.COPIER.y - 1), 1.0, 1.0])
	if int(copier.slaps) >= 3:
		_copier_done()


## The COPY is done: it sits in the output tray for TRAY_T seconds (press TAKE).
func _copier_done() -> void:
	copier.state = "ready"
	copier.t = 0.0
	_fx_all("_c_boom", [0, Vector3(Floor.COPIER.x, 1.4, Floor.COPIER.y - 1.2), "paper"])
	_fx_all("_c_sting", ["copier_done", Vector3(Floor.COPIER.x, 1.4, Floor.COPIER.y - 1.0), 0.0])


func _gamble_tick(dt: float) -> void:
	double_t = maxf(0.0, double_t - dt)
	pink_t = maxf(0.0, pink_t - dt)
	surplus_t = maxf(0.0, surplus_t - dt)
	for i in sale.keys():
		var sb: Dictionary = sale[i]
		_box_step(sb, dt)
		if str(sb.state) == "idle" and surplus_t <= 0.0:
			sale.erase(i)   # the sale is over (a box mid-roll finishes first, like CoD)
	_box_step(box, dt)
	match str(box.state):
		"moving":
			if float(box.t) >= 5.0:
				var spots: Array = []
				for i in Floor.BOX_SPOTS.size():
					if i != int(box.spot):
						spots.append(i)
				box.spot = spots[randi() % spots.size()]
				box.uses = 0
				box.limit = randi_range(6, 10)
				box.state = "idle"
				box.t = 0.0
	copier.t = float(copier.t) + dt
	if str(copier.state) == "copy":
		if bool(copier.get("will_jam", false)) and float(copier.t) >= float(copier.jam_at):
			copier.state = "jam"
			copier.slaps = 0
			_fx_all("_c_sound", ["clunk", Vector3(Floor.COPIER.x, 1.2, Floor.COPIER.y - 1), 1.4, 0.7])   # (the jam: a grinding clunk and the red scan light, no screen text)
		elif float(copier.t) >= 5.0:
			_copier_done()
	elif str(copier.state) == "ready":
		if float(copier.t) >= TRAY_T or not pl.has(int(copier.owner)):
			copier.state = "idle"   # nobody took it: shredded
			copier.owner = 0
			_fx_all("_c_boom", [0, Vector3(Floor.COPIER.x, 1.4, Floor.COPIER.y - 1.2), "paper"])
	elif str(copier.state) == "jam":
		for q in players():
			if q.slap_anim > 0.24 and Vector2(q.global_position.x, q.global_position.z).distance_to(Floor.COPIER) < 2.2:
				_unjam_hit()
	# drops
	for i in range(drops.size() - 1, -1, -1):
		var dr: Dictionary = drops[i]
		dr.t = float(dr.t) - dt
		var taken := 0
		for pid in pl:
			var q = game.players_by_peer.get(pid)
			if q != null and int(pl[pid].st) == UP and Vector2(q.global_position.x, q.global_position.z).distance_to(dr.pos) < 1.4:
				taken = pid
				break
		if taken > 0:
			_fx_all("_c_sound", ["dl_powerup", Vector3(dr.pos.x, 1.0, dr.pos.y), 1.2, 1.0])
			if int(dr.k) >= DROPS.size():
				egg.cards = int(egg.cards) + 1
				game.announce("KEYCARD %d/3" % int(egg.cards), false)
			else:
				_drop_effect(int(dr.k), taken)
			drops.remove_at(i)
		elif float(dr.t) <= 0.0:
			drops.remove_at(i)
	_trap_tick(dt)
	_egg_tick(dt)
	_voice_tick(dt)


func _egg_tick(dt: float) -> void:
	# the radios: slap all three and everyone on the floor dances to elevator music for 10 s
	for i in RADIOS.size():
		if egg.radios[i]:
			continue
		for q in players():
			if q.slap_anim > 0.24 and Vector2(q.global_position.x, q.global_position.z).distance_to(RADIOS[i]) < 1.3:
				egg.radios[i] = true
				_fx_all("_c_sound", ["click", Vector3(RADIOS[i].x, 1, RADIOS[i].y), 1.0, 1.0])
				if not (egg.radios as Array).has(false):
					crowd.dance_t = 10.0
					egg.dance = 10.0
					game.announce("*elevator music* Every infected on the floor stops to dance.", true)
	if float(egg.dance) > 0.0:
		egg.dance = float(egg.dance) - dt
		if int(egg.dance * 2.0) != int((float(egg.dance) + dt) * 2.0):
			_fx_all("_c_sound", ["jingle", Vector3(0, 2, 0), 0.5, 0.8 + randf() * 0.4])
		if float(egg.dance) <= 0.0:
			egg.radios = [false, false, false]
	# the upload: stand in the IT Closet ring for 45 s (the clock only runs while someone is in it)
	if bool(egg.safe) and not bool(egg.done):
		var inside := false
		for pid in pl:
			var q = game.players_by_peer.get(pid)
			if q != null and int(pl[pid].st) == UP and Vector2(q.global_position.x, q.global_position.z).distance_to(UPLOAD) < 2.2:
				inside = true
		if inside:
			egg.upload = float(egg.upload) + dt
			if int(egg.upload) % 15 == 0 and int(egg.upload - dt) % 15 != 0 and float(egg.upload) < UPLOAD_T:
				game.announce("UPLOAD %d%%" % int(float(egg.upload) / UPLOAD_T * 100.0), false)
		if float(egg.upload) >= UPLOAD_T:
			_promotion()


func _open_safe(p) -> void:
	if bool(egg.safe):
		return
	if int(egg.cards) < 3:
		_nope(p.peer_id, "%d/3" % int(egg.cards))
		return
	egg.safe = true
	game.announce("UPLOAD IT: IT CLOSET", true)


## THE PROMOTION: every perk, free, until you next go down, plus a GOLDEN STAPLER.
func _promotion() -> void:
	egg.done = true
	for pid in pl:
		var st := int(pl[pid].st)
		if st == OUT or not game.players_by_peer.has(pid):
			continue
		if st in [BENCH, HIRE]:
			_back_to_work(pid)
		var s2: Dictionary = pl[pid]
		s2.perks = PERK_INFO.keys()
		s2.max = 5
		s2.hp = 5
		_give_weapon(s2, "P9 PISTOL", true)
		note(pid, "THE PROMOTION", "fame")
	game.announce("THE PROMOTION!", true)


## Voice: the downed are heard further (yelling for help), the PA desk mic and the SPEAKERPHONE
## reach the whole floor, clocked-out players talk to everyone over the "walkie".
var _voice_t := 0.0
var _boosts := {}


func _voice_tick(dt: float) -> void:
	_voice_t -= dt
	if _voice_t > 0.0:
		return
	_voice_t = 0.3
	for pid in pl:
		var s2: Dictionary = pl[pid]
		var b := 0.0
		match int(s2.st):
			DOWN:
				b = 12.0
			OUT:
				b = 400.0
		if _now < float(s2.get("pa_t", -9.0)) or _now - float(s2.get("speak_t", -9.0)) < 0.4:
			b = 400.0
		if float(_boosts.get(pid, -1.0)) != b:
			_boosts[pid] = b
			voice_range_boost(pid, b)


func _drop_effect(k: int, by: int) -> void:
	var nm: String = DROPS[k][0]
	match k:
		0:
			for pid in pl:
				for w in pl[pid].slots:
					if mag_of(w) > 0:
						_fill(w)
				pl[pid].nades = NADE_MAX   # (CoD's Max Ammo fills your grenades too)
		1:
			double_t = 30.0
		2:
			pink_t = 30.0
		3:
			for id in crowd.z.keys():
				if crowd.z.has(id) and crowd.z[id].k != Crowd.CEO:
					crowd.kill(id, Vector2(0, 1), 0, "drop")
			for pid in pl:
				if int(pl[pid].st) != OUT:
					_earn(pid, 400)
		4:
			boards.fill(Floor.BOARDS)
			for pid in pl:
				if int(pl[pid].st) != OUT:
					_earn(pid, 200)
		5:
			surplus_t = 30.0
			_sale_open()
	if by > 0:
		game.announce("%s!  %s" % [nm, DROPS[k][2]], true)


## CoD: a kill sometimes drops a power-up, at most 4 a round (and a few seconds apart); it blinks, then goes.
func _maybe_drop(d: Dictionary) -> void:
	if _drops_round >= DROPS_PER_ROUND or _now - _drop_t < 6.0 or randf() > DROP_CHANCE or Floor.room_at(d.x, d.z) < 0:
		return
	_drop_t = _now
	_drops_round += 1
	drops.append({"k": randi() % DROPS.size(), "pos": Vector2(d.x, d.z), "t": DROP_LIFE})


func _use_trap(p, s: Dictionary, i: int) -> void:
	var tr: Dictionary = traps[i]
	if not power:
		_nope(p.peer_id, "NO POWER")
		return
	if str(tr.state) != "ready":
		return
	if not _spend(p.peer_id, TRAP_PRICE):
		_nope(p.peer_id, "NEED $%d" % TRAP_PRICE)
		return
	tr.state = "on"
	tr.t = TRAP_ON
	tr.by = p.peer_id
	s.traps = int(s.get("traps", 0)) + 1
	game.announce("%s!" % Floor.TRAPS[i][0], true)
	if i == 0:
		_set_wet(true)


func _set_wet(on: bool) -> void:
	for f in nodes.get("floors", []):   # (one slab per room since round 4)
		if f == null or not is_instance_valid(f):
			continue
		f.set_meta("slippery", on)
		if f is StaticBody3D:
			if (f as StaticBody3D).physics_material_override == null:
				(f as StaticBody3D).physics_material_override = PhysicsMaterial.new()
			(f as StaticBody3D).physics_material_override.friction = 0.15 if on else 1.0   # wet carpet: everyone slides
	wet = on


var wet := false


func _trap_tick(dt: float) -> void:
	for i in traps.size():
		var tr: Dictionary = traps[i]
		if str(tr.state) == "ready":
			continue
		tr.t = float(tr.t) - dt
		if str(tr.state) == "on":
			_trap_effect(i, int(tr.by), dt)
			if float(tr.t) <= 0.0:
				tr.state = "cool"
				tr.t = TRAP_COOL
				if i == 0:
					_set_wet(fire_drill)
		elif float(tr.t) <= 0.0:
			tr.state = "ready"


func _trap_effect(i: int, by: int, dt: float) -> void:
	match i:
		0:   # FIRE ALARM: the whole Cubicle Farm gets soaked
			for id in crowd.z.keys():
				if not crowd.z.has(id):
					continue
				var d: Dictionary = crowd.z[id]
				if Floor.room_at(d.x, d.z) == Floor.FARM and d.st != Crowd.S_OUT and d.st != Crowd.S_TEAR:
					var slide := Vector2(randf_range(-1, 1), randf_range(-1, 1)) * 3.0 * dt
					_hit_trap(by, id, 40.0 * dt, slide * 20.0)
		1:   # MICROWAVED FISH: a stink cloud in the Break Room doorway
			var t: Array = Floor.TRAPS[1]
			var c := Vector2(t[4], t[5])
			for id in crowd.z.keys():
				if crowd.z.has(id) and Vector2(crowd.z[id].x, crowd.z[id].z).distance_to(c) < float(t[6]):
					_hit_trap(by, id, 160.0 * dt, Vector2.ZERO)
			for q in players():
				if Vector2(q.global_position.x, q.global_position.z).distance_to(c) < float(t[6]) and pl.has(q.peer_id):
					pl[q.peer_id].stink_t = _now   # (slows you: _speed_fx)
		2:   # SHAFT DOORS: an open shaft. Anything shoved in drops.
			var sc := (Floor.SHAFT_LO + Floor.SHAFT_HI) * 0.5
			for id in crowd.z.keys():
				if not crowd.z.has(id):
					continue
				var d: Dictionary = crowd.z[id]
				var q2 := Vector2(d.x, d.z)
				if _in_rect(q2, Floor.SHAFT_LO, Floor.SHAFT_HI):
					crowd.kill(id, Vector2(0, 2), by, "trap")
				elif q2.distance_to(sc) < 3.0:
					d.vx += (sc.x - q2.x) * 2.0 * dt
					d.vz += (sc.y - q2.y) * 2.0 * dt
			for pid in pl:
				var q = game.players_by_peer.get(pid)
				if q != null and int(pl[pid].st) == UP and _in_rect(Vector2(q.global_position.x, q.global_position.z), Floor.SHAFT_LO, Floor.SHAFT_HI) and q.global_position.y < 2.0:
					_shafted(pid, by)


static func _in_rect(v: Vector2, lo: Vector2, hi: Vector2) -> bool:
	return v.x >= lo.x and v.x <= hi.x and v.y >= lo.y and v.y <= hi.y


func _hit_trap(by: int, id: int, dmg: float, push: Vector2) -> void:
	crowd.damage(id, dmg, push, by, "trap")


## Fell down the elevator shaft: an instant down, dropped back in the lobby.
func _shafted(pid: int, by: int) -> void:
	var s: Dictionary = pl[pid]
	var p = game.players_by_peer.get(pid)
	if p != null:
		respawn(p, Floor.LOBBY)
	game.announce("%s: DOWN THE SHAFT" % s.name, false)
	if by > 0 and by != pid and pl.has(by):
		pl[by].blame = int(pl[by].blame) + 1
	s.hp = 0
	_go_down(pid)


# ------------------------------------------------------------------ money

func _earn(pid: int, n: int) -> void:
	if not pl.has(pid) or n == 0:
		return
	var s: Dictionary = pl[pid]
	if double_t > 0.0 and n > 0:
		n *= 2
	s["$"] = int(s["$"]) + n
	s.earn = int(s.earn) + n


func _spend(pid: int, n: int) -> bool:
	var s: Dictionary = pl.get(pid, {})
	if s.is_empty() or int(s["$"]) < n:
		return false
	s["$"] = int(s["$"]) - n
	return true


# ------------------------------------------------------------------ use: revive (the rest is world buttons)

func _use_tick(p, _s: Dictionary, b: int, _pressed: int, dt: float) -> void:
	# hold {use}: revive a downed coworker (a player, not a pad; the only "stand near" action left)
	var downed := _downed_near(p)
	if downed > 0 and (b & 8):
		_revive_tick(p.peer_id, downed, dt)
	elif b & 8:
		_board_tick(p.peer_id, _s, _window_near(p.global_position), dt)   # (CoD: hold {use} at a window)


func _downed_near(p) -> int:
	var best := 0
	var bd := REVIVE_R
	for pid in pl:
		if pid == p.peer_id or int(pl[pid].st) != DOWN:
			continue
		var q = game.players_by_peer.get(pid)
		if q == null:
			continue
		var d: float = q.global_position.distance_to(p.global_position)
		if d < bd:
			bd = d
			best = pid
	return best


func _revive_tick(by: int, pid: int, dt: float) -> void:
	var s: Dictionary = pl[pid]
	if int(s.rev_by) != by:
		s.rev_by = by
		s.rev = 0.0
	var t := REVIVE_T * (0.5 if (pl[by].perks as Array).has("LAZARUS PILLS") else 1.0)
	s.rev = float(s.rev) + dt / t
	s.rev_held = _now
	if float(s.rev) >= 1.0:
		_revive(pid, by)


# ------------------------------------------------------------------ world buttons (scripts/world_buttons.gd)
# 2026-11-29, the owner: "Pads are a terrible design across the board." Every buy / use spot of the old
# CoD-style "stand here and press {use}" list is a button ON its object now: aim the crosshair, click
# ({grab}; {use} works too). Each has an LED with the same id (price, state, a refusal flashes there):
#   door.<d>.<0|1>  BUY on both faces of each locked door     wall.<i>   BUY under each wall weapon's note
#   perk.<i>        the coin slot on each snack machine       breaker    the breaker lever (IT Closet)
#   box.<spot>      the Secret Santa box's lid (where it is)   copier     START on THE BIG COPIER
#   pa              TALK on the reception desk                safe       the boss's safe (the Easter egg)
#   trap.<i>        the red button on each trap panel         win.<w>    FIX beside each window (hold it)
# Doors and the box hang off holders that move out of the world when the door opens / the box is elsewhere
# (on every peer: the server checks reach against the same spot).
const BTN_OK := Color(0.55, 1.0, 0.55)
const BTN_CHIP := Color(1.0, 0.85, 0.3)
const BTN_SHORT := Color(1.0, 0.4, 0.3)
const BTN_DIM := Color(0.6, 0.6, 0.62)
const AWAY := Vector3(0, -120, 0)
var _door_holders: Array = []
var _box_holders: Array = []
var _cur_lid := ""            # server: the LED a refusal flashes on (the button being pressed now)


func _build_buttons() -> void:
	# doors: a BUY plate on each face, beside the handle; the price on an LED above it
	for d in Floor.DOORS.size():
		var dd: Array = Floor.DOORS[d]
		var h := Node3D.new()
		h.name = "DoorBtns%d" % d
		add_child(h)
		_door_holders.append(h)
		var c := Floor.door_center(dd)
		var ax := Vector3(0, 0, 1) if dd[4] == "z" else Vector3(1, 0, 0)
		var al := Vector3(1, 0, 0) if dd[4] == "z" else Vector3(0, 0, 1)
		var deb := dd.size() > 8 and str(dd[8]) == "debris"
		for side in 2:
			var n := ax * (1.0 if side == 0 else -1.0)
			var at := Vector3(c.x, 0, c.y) + n * (Floor.DEBRIS_D * 0.5 + 0.01 if deb else 0.065)
			var bid := "door.%d.%d" % [d, side]
			buttons.add(self, bid, h, WorldButtons.face(at + Vector3(0, 1.0, 0) + al * 0.55, n, Vector3.UP),
				{"label": str(dd[0]), "glyph": "BUY", "color": Color(0.3, 0.8, 0.35), "led": bid, "size": Vector3(0.3, 0.08, 0.24)})
			buttons.led(self, bid, h, WorldButtons.face(at + Vector3(0, 1.38, 0), n, Vector3.UP), {"size": Vector2(0.8, 0.2), "text": "$%d" % dd[1]})
	# wall weapons: a BUY button under the sticky note, the price on an LED between them
	for i in Floor.WALLBUYS.size():
		var wb: Array = Floor.WALLBUYS[i]
		var n := _yaw_n(float(wb[4]))
		var at := Vector3(wb[2], 0, wb[3]) + n * 0.025
		buttons.add(self, "wall.%d" % i, self, WorldButtons.face(at + Vector3(0, 0.6, 0), n, Vector3.UP),
			{"label": str(wb[0]), "glyph": "BUY", "color": Color(1.0, 0.78, 0.2), "led": "wall.%d" % i})
		buttons.led(self, "wall.%d" % i, self, WorldButtons.face(at + Vector3(0, 0.86, 0), n, Vector3.UP), {"size": Vector2(0.7, 0.15), "text": ""})
	# snack machines: the name and price on an LED, a coin slot under it
	if perks.is_empty():
		perks = Floor.classic_perks()
	for i in Floor.PERKS.size():
		var pk: Array = Floor.PERKS[i]
		var n := _yaw_n(float(pk[4]))
		var at := Vector3(pk[2], 0, pk[3]) + n * 0.355
		buttons.add(self, "perk.%d" % i, self, WorldButtons.face(at + Vector3(0, 1.2, 0), n, Vector3.UP),
			{"label": str(perks[i]), "glyph": "$", "round": true, "color": Color(1.0, 0.8, 0.25), "led": "perk.%d" % i})
		buttons.led(self, "perk.%d" % i, self, WorldButtons.face(at + Vector3(0, 1.58, 0), n, Vector3.UP), {"size": Vector2(0.78, 0.3), "text_h": 0.1, "text": str(perks[i])})
	# the breaker (on the panel's face in the IT Closet)
	var bn := Vector3(-1, 0, 0)
	var ba := Vector3(Floor.BREAKER.x + 0.235, 0, Floor.BREAKER.y)
	buttons.add(self, "breaker", self, WorldButtons.face(ba + Vector3(0, 1.1, 0), bn, Vector3.UP),
		{"label": "BREAKER", "glyph": "ON", "color": Color(1.0, 0.85, 0.15), "led": "breaker", "size": Vector3(0.3, 0.1, 0.3)})
	buttons.led(self, "breaker", self, WorldButtons.face(ba + Vector3(0, 1.58, 0), bn, Vector3.UP), {"size": Vector2(0.6, 0.18), "text": "POWER"})
	_sign(ba + Vector3(0, 2.0, 0), bn, "BREAKER\nSNACKS · COPIER · TRAPS", 0.0045, Color(1.0, 0.92, 0.4))
	# the Secret Santa box: a lid button on the present's front (one holder per spot)
	for i in Floor.BOX_SPOTS.size():
		var bs: Array = Floor.BOX_SPOTS[i]
		var h := Node3D.new()
		h.name = "BoxBtns%d" % i
		h.position = Vector3(bs[1], 0, bs[2])
		add_child(h)
		_box_holders.append(h)
		buttons.add(self, "box.%d" % i, h, WorldButtons.face(Vector3(0, 0.42, 0.465), Vector3.BACK, Vector3.UP),
			{"label": "BLACK BUDGET", "glyph": "OPEN", "round": true, "color": Color(0.85, 0.65, 0.15), "led": "box.%d" % i, "size": Vector3(0.3, 0.08, 0.3)})
		buttons.led(self, "box.%d" % i, h, WorldButtons.face(Vector3(0, 0.76, 0.465), Vector3.BACK, Vector3.UP), {"size": Vector2(0.84, 0.16), "text": "$%d" % BOX_PRICE})
		_sign(Vector3(0, 0.16, 0.47), Vector3.BACK, "BLACK BUDGET\nRANDOM GUN", 0.0024, Color(1, 0.95, 0.85), h, 6)
		_takers["box.%d" % i] = _taker(h, "box.%d" % i, Vector3(0, 1.0, 0), Vector3(1.05, 2.0, 1.05))
	# THE BIG COPIER: START on its front, the price on an LED
	var cf := Vector3(Floor.COPIER.x, 0, -15.09)
	buttons.add(self, "copier", self, WorldButtons.face(cf + Vector3(0.95, 0.85, 0), Vector3.BACK, Vector3.UP),
		{"label": "THE AUGMENTOR", "glyph": "START", "color": Color(0.3, 0.85, 0.4), "led": "copier", "size": Vector3(0.32, 0.08, 0.24)})
	buttons.led(self, "copier", self, WorldButtons.face(cf + Vector3(-0.65, 0.82, 0), Vector3.BACK, Vector3.UP), {"size": Vector2(0.95, 0.2), "text": "$%d" % COPIER_PRICE})
	_sign(cf + Vector3(0, 0.45, 0.02), Vector3.BACK, "UPGRADES YOUR GUN", 0.0036, Color(0.15, 0.15, 0.2), self, 0)
	_takers["copier"] = _taker(self, "copier", Vector3(Floor.COPIER.x, 1.05, -14.8), Vector3(2.4, 1.5, 0.55))
	# the elevator: CLOCK OUT inside the car, on its back wall (the panel over the doors: _elevator_vis)
	var en := Vector3(0, 0, -1)
	var ea := Vector3(1.1, 0, Floor.CAB_HI.y + 0.12)
	buttons.add(self, "clockout", self, WorldButtons.face(ea + Vector3(0, 1.15, 0), en, Vector3.UP),
		{"label": "CLOCK OUT", "glyph": "OUT", "round": true, "color": Color(0.3, 0.85, 0.4), "led": "clockout", "size": Vector3(0.32, 0.08, 0.32)})
	buttons.led(self, "clockout", self, WorldButtons.face(ea + Vector3(0, 1.5, 0), en, Vector3.UP), {"size": Vector2(0.7, 0.18), "text": "CLOCK OUT"})
	_sign(ea + Vector3(-1.1, 1.95, 0), en, "CLOCK OUT HERE\nCASH OUT · RIDE DOWN", 0.0045, Color(0.85, 1.0, 0.85))
	# the PA: TALK on the reception desk's front, under the mic
	var pf := Vector3(Floor.PA_MIC.x, 0, 9.96)
	buttons.add(self, "pa", self, WorldButtons.face(pf + Vector3(0.45, 0.78, 0), Vector3.BACK, Vector3.UP),
		{"label": "PA", "glyph": "TALK", "round": true, "color": Color(0.35, 0.6, 1.0), "led": "pa", "cooldown": 1.0})
	buttons.led(self, "pa", self, WorldButtons.face(pf + Vector3(-0.4, 0.78, 0), Vector3.BACK, Vector3.UP), {"size": Vector2(0.6, 0.18), "text": "PA"})
	# the boss's safe (three card slots on its LED: the Easter egg's only sign)
	var sf := Vector3(SAFE.x, 0, -10.295)
	buttons.add(self, "safe", self, WorldButtons.face(sf + Vector3(0.12, 0.3, 0), Vector3.BACK, Vector3.UP),
		{"label": "SAFE", "glyph": "OPEN", "round": true, "color": Color(0.7, 0.72, 0.78), "led": "safe", "size": Vector3(0.24, 0.07, 0.24)})
	buttons.led(self, "safe", self, WorldButtons.face(sf + Vector3(0, 0.58, 0), Vector3.BACK, Vector3.UP), {"size": Vector2(0.5, 0.13), "text": "0/3"})
	# trap panels: a big red button on the face, its state on an LED above
	var tn := [Vector3(-1, 0, 0), Vector3(1, 0, 0), Vector3(0, 0, -1)]
	for i in Floor.TRAPS.size():
		var t: Array = Floor.TRAPS[i]
		var at: Vector3 = Vector3(t[2], 0, t[3]) + (tn[i] as Vector3) * 0.205
		buttons.add(self, "trap.%d" % i, self, WorldButtons.face(at + Vector3(0, 1.21, 0), tn[i], Vector3.UP),
			{"label": str(t[0]), "glyph": "PUSH", "round": true, "color": Color(0.95, 0.2, 0.15), "led": "trap.%d" % i})
		buttons.led(self, "trap.%d" % i, self, WorldButtons.face(at + Vector3(0, 1.45, 0), tn[i], Vector3.UP), {"size": Vector2(0.38, 0.12), "text": "$%d" % TRAP_PRICE})
		_sign(at + Vector3(0, 1.85, 0), tn[i], "%s\n%s" % [t[0], Floor.TRAP_SHORT[i]], 0.0045, Color(1.0, 0.9, 0.85))
	# windows: hold FIX beside each one (inside), the boards left on an LED
	for w in Floor.WINDOWS.size():
		var g := Floor.window_geo(w)
		var p: Vector2 = g[0] - (g[1] as Vector2) * 0.16 + (g[2] as Vector2) * 1.3
		var n := Vector3(-(g[1] as Vector2).x, 0, -(g[1] as Vector2).y)
		buttons.add(self, "win.%d" % w, self, WorldButtons.face(Vector3(p.x, 1.05, p.y), n, Vector3.UP),
			{"label": "FIX WINDOW", "glyph": "FIX", "color": Color(0.85, 0.6, 0.3), "led": "win.%d" % w, "hold": true})
		buttons.led(self, "win.%d" % w, self, WorldButtons.face(Vector3(p.x, 1.42, p.y), n, Vector3.UP), {"size": Vector2(0.4, 0.15), "text": "%d/%d" % [Floor.BOARDS, Floor.BOARDS]})


## The take volumes (owner playtest v0.25.1: "we bought the gun but couldn't get it"): the box's offered gun
## floats a metre over the crate and THE AUGMENTOR's upgrade over its tray, but the only thing the crosshair
## could press was the small OPEN / START button low on the front, so a click on the gun you were looking at
## fired at it instead. While a gun waits for ME, a pick-only volume round the whole crate and the floating
## gun (the copier's front and tray) is that machine's button too: aim anywhere at it, LMB or E takes it.
## Off otherwise (the button under it must stay pressable). Toggled per client in _takers_tick.
var _takers := {}   # bid -> CollisionShape3D (disabled = off)


func _taker(parent: Node3D, bid: String, at: Vector3, size: Vector3) -> CollisionShape3D:
	var body := StaticBody3D.new()
	body.collision_layer = WorldButtons.LAYER
	body.collision_mask = 0
	body.position = at
	body.set_meta("wbtn", _bkey(bid))
	body.set_meta("wface", false)
	var cs := CollisionShape3D.new()
	var sh := BoxShape3D.new()
	sh.size = size
	cs.shape = sh
	cs.disabled = true
	body.add_child(cs)
	parent.add_child(body)
	return cs


## Client: a take volume is on while a gun in it waits for me (the box: mine, or anyone's after 8 s; the tray: mine).
func _takers_tick() -> void:
	if _takers.is_empty() or _cl.is_empty():
		return
	var me := _my_id()
	for bid in _takers:
		var on := false
		if str(bid) == "copier":
			var cp: Array = _cl.get("cp", [])
			on = cp.size() > 1 and str(cp[0]) == "ready" and int(cp[1]) == me
		else:
			var bx: Array = _cl_box(int(str(bid).get_slice(".", 1)))
			on = not bx.is_empty() and str(bx[1]) == "offer" and (int(bx[3]) == me or float(bx[4]) >= 8.0)
		var cs: CollisionShape3D = _takers[bid]
		if cs.disabled == on:
			cs.disabled = not on


## A flat sign facing `n` (clients only): what a thing is and does, on the thing (no screen text).
func _sign(at: Vector3, n: Vector3, text: String, px: float, col: Color, parent: Node3D = null, outline := 8) -> void:
	if Net.dedicated:
		return
	var l := Build.label(parent if parent != null else self, text, at, 32, col, false)
	l.pixel_size = px
	l.outline_size = outline
	l.rotation_degrees.y = rad_to_deg(atan2(n.x, n.z))


## Out of a wall thing's face (yaw 0 = facing +z).
static func _yaw_n(yaw: float) -> Vector3:
	var a := deg_to_rad(yaw)
	return Vector3(sin(a), 0, cos(a))


## A step out from a wall thing, into the room (yaw 0 = facing +z).
static func _face_off(yaw: float) -> Vector2:
	var a := deg_to_rad(yaw)
	return Vector2(sin(a), cos(a)) * 0.7


## One box's roll: spin 4 s, then the offer waits 14 s (8 s for its owner only, then anyone: RE-GIFT).
func _box_step(bx: Dictionary, dt: float) -> void:
	bx.t = float(bx.t) + dt
	match str(bx.state):
		"spin":
			if float(bx.t) >= 4.0:
				bx.t = 0.0
				if str(bx.item) == "REDACTED":
					_earn(int(bx.owner), int(bx.get("paid", BOX_PRICE)))
					game.announce("REDACTED", true)
					bx.state = "moving"
				else:
					bx.state = "offer"
		"offer":
			if float(bx.t) >= 14.0:
				bx.state = "idle"
				bx.t = 0.0


## Every peer: open doors' buttons and the box's buttons where the box isn't go out of the world.
func _place_buttons(dp: Array, spots: Array) -> void:
	for d in mini(dp.size(), _door_holders.size()):
		var h: Node3D = _door_holders[d]
		var want := AWAY if int(dp[d]) < 0 else Vector3.ZERO
		if h.position != want:
			h.position = want
	for i in _box_holders.size():
		var hb: Node3D = _box_holders[i]
		var bs: Array = Floor.BOX_SPOTS[i]
		var want2 := Vector3(bs[1], 0, bs[2]) + (Vector3.ZERO if spots.has(i) else AWAY)
		if hb.position != want2:
			hb.position = want2


func _bkey(bid: String) -> String:
	return "m|" + bid


## Server: a press that passed reach, sight and rate (world_buttons.gd).
func on_button(pid: int, bid: String) -> void:
	var s: Dictionary = pl.get(pid, {})
	var p = game.players_by_peer.get(pid)
	if s.is_empty() or p == null or int(s.st) != UP:
		return
	var parts := bid.split(".")
	_cur_lid = bid
	match parts[0]:
		"door":
			_pay_door(p, s, int(parts[1]))
		"wall":
			_buy_wall(p, s, int(parts[1]))
		"perk":
			_buy_perk(p, s, int(parts[1]))
		"breaker":
			if not power:
				_power_on(pid)
		"box":
			_use_box(p, s, int(parts[1]))
		"copier":
			_use_copier(p, s)
		"pa":
			s.pa_t = _now + 10.0
			buttons.flash(pid, "m", "pa", "ON AIR", 10.0, BTN_OK)
			_fx_all("_c_sound", ["kart_beep", Vector3(0, 2, 10), 1.0, 1.0])
		"safe":
			_open_safe(p)
		"trap":
			_use_trap(p, s, int(parts[1]))
		"clockout":
			_clock_out_press(p)
	_cur_lid = ""


## Server (world_buttons.gd take_box): while a gun waits for this player in the box (theirs, or anyone's after
## 8 s) or in THE AUGMENTOR's tray (theirs), a press on that machine is a take from its pick volume (_taker):
## reach and sight go to the volume, from any side, not to the OPEN / START button's face. AABB() = not a take.
func take_box(pid: int, bid: String) -> AABB:
	var on := false
	if bid == "copier":
		on = str(copier.state) == "ready" and int(copier.owner) == pid
	elif bid.begins_with("box."):
		var bx := _box_at(int(bid.get_slice(".", 1)))
		on = not bx.is_empty() and str(bx.state) == "offer" and (int(bx.owner) == pid or float(bx.t) >= 8.0)
	var cs: CollisionShape3D = _takers.get(bid)
	if not on or cs == null or not is_instance_valid(cs) or not cs.is_inside_tree():
		return AABB()
	var size: Vector3 = (cs.shape as BoxShape3D).size
	return AABB(cs.global_position - size * 0.5, size)


func button_enabled(pid: int, bid: String) -> bool:
	var s: Dictionary = pl.get(pid, {})
	if s.is_empty() or int(s.st) != UP:
		return false
	var parts := bid.split(".")
	match parts[0]:
		"door":
			return door_paid[int(parts[1])] >= 0
		"box":
			return not _box_at(int(parts[1])).is_empty()
		"win":
			return boards[int(parts[1])] < Floor.BOARDS
		"breaker":
			return not power
		"clockout":
			return stage == "elevator"
	return true


## CLOCK OUT (inside the car): you're in, you want down: the leaving chime and the doors shut in EL_CLOCKOUT s
## (anyone else still out on the floor has those seconds to get in, or stays for overtime).
func _clock_out_press(p) -> void:
	if stage != "elevator":
		return
	if not in_cab(p.global_position):
		_nope(p.peer_id, "GET IN")
		return
	if elevator_t > EL_CLOCKOUT:
		elevator_t = EL_CLOCKOUT
		_el_warned = true
		_fx_all("_c_sound", ["dl_el_leave", Vector3(0, 2.5, 17), 1.6, 1.0])
	buttons.flash(p.peer_id, "m", "clockout", "GOING DOWN", 3.0, BTN_OK)


func button_refused(pid: int, bid: String, why: String) -> void:
	if why != "disabled":
		return
	if bid.begins_with("win."):
		buttons.flash(pid, "m", bid, "FULL", 1.0, BTN_OK)


## Server: hold FIX on a window = one board back every BOARD_T (+$10 a board, up to BOARD_CAP a round).
func on_hold(pid: int, bid: String, dt: float) -> void:
	if not bid.begins_with("win."):
		return
	var s: Dictionary = pl.get(pid, {})
	var w := int(bid.get_slice(".", 1))
	if s.is_empty() or int(s.st) != UP:
		return
	_board_tick(pid, s, w, dt)


## Rebuilding (owner v0.25.1: "Need more sign when rebuilding the boards on the windows. It's unclear when
## it's working"). Two ways in: hold LMB / E on the window's FIX button, or (CoD) just hold {use} standing at
## the window inside (REBUILD_R of its middle, no aiming). One board every BOARD_T; each one is told to
## everyone (_c_board: the hammer, the plank flying home, dust, the +$ in the world, a nudge for the builder).
const REBUILD_R := 2.0
func _board_tick(pid: int, s: Dictionary, w: int, dt: float) -> void:
	if w < 0 or boards[w] >= Floor.BOARDS:
		return
	s.board_t = float(s.board_t) + dt
	s.board_w = w
	s.board_at = _now
	if float(s.board_t) >= BOARD_T:
		s.board_t = 0.0
		boards[w] += 1
		stats["boards"] = int(stats.get("boards", 0)) + 1
		var pay := 0
		if int(s.board_cash) < BOARD_CAP:
			s.board_cash = int(s.board_cash) + 10
			pay = 10
			_earn(pid, 10)
		_fx_all("_c_board", [w, boards[w] - 1, pid, pay])


## The window a player stands at (inside, within REBUILD_R of its middle) that's missing boards, or -1.
func _window_near(pos: Vector3) -> int:
	var best := -1
	var bd := REBUILD_R
	var p2 := Vector2(pos.x, pos.z)
	for w in Floor.WINDOWS.size():
		if boards[w] >= Floor.BOARDS:
			continue
		var g := Floor.window_geo(w)
		var inside: Vector2 = (g[0] as Vector2) - (g[1] as Vector2) * 0.6
		var dd := p2.distance_to(inside)
		if dd < bd and (p2 - (g[0] as Vector2)).dot(g[1]) < 0.3:
			bd = dd
			best = w
	return best


## Server: a refusal, on the LED of the button being pressed (a short word), never a line on screen.
func _nope(pid: int, text: String) -> void:
	if _cur_lid != "":
		buttons.flash(pid, "m", _cur_lid, text, 1.4, BTN_SHORT)


## Client: lit = worth pressing for me now (dark: open, elsewhere, full, no power).
func button_lit(bid: String) -> bool:
	if _cl.is_empty():
		return true
	var me := _me()
	if me.is_empty() or int(me[3]) != UP:
		return false
	var parts := bid.split(".")
	var pw := bool(_cl.get("pw", false))
	match parts[0]:
		"win":
			var bd: Array = _cl.get("b", [])
			return int(parts[1]) < bd.size() and int(bd[int(parts[1])]) < Floor.BOARDS
		"breaker":
			return not pw
		"clockout":
			return str(_cl.get("s", "")) == "elevator"
		"perk":
			var pk: String = perks[int(parts[1])]
			var solo := (_cl.get("p", {}) as Dictionary).size() == 1
			return (pw or (solo and pk == "LAZARUS PILLS")) and not _perk_list(me[5]).has(pk)
		"copier":
			var cp: Array = _cl.get("cp", [])
			return pw and (cp.is_empty() or str(cp[0]) in ["idle", "jam"] or (str(cp[0]) == "ready" and int(cp[1]) == _my_id()))
		"trap":
			var tr: Array = _cl.get("tr", [])
			var i := int(parts[1])
			return pw and (tr.size() <= i or str(tr[i][0]) == "ready")
		"box":
			var bx: Array = _cl_box(int(parts[1]))
			return not bx.is_empty() and str(bx[1]) in ["idle", "offer"]
		"safe":
			var eg: Array = _cl.get("egg", [])
			return eg.is_empty() or not bool(eg[1])
	return true


## What each thing does, in a few words (the hover name line and the signs on the objects; round 4: "the
## interactions aren't clear as to what they do / how they work").
## Client: the hover name now (world_buttons.gd): what it is and what it does.
func button_label(bid: String) -> String:
	return str(_hover_info(bid)[0])


## Client: the key chip under it: what a press does and costs, or why not now.
func button_chip(bid: String, _lit: bool) -> String:
	return str(_hover_info(bid)[1])


## [name line, chip] for a button, from the synced state (the same rules as the LEDs and the server).
func _hover_info(bid: String) -> Array:
	var parts := bid.split(".")
	var me := _me()
	var money := int(me[0]) if not me.is_empty() else 0
	var pw := bool(_cl.get("pw", false))
	var use := "{use}"
	var i := int(parts[1]) if parts.size() > 1 else 0
	match parts[0]:
		"door":
			var dd: Array = Floor.DOORS[i]
			var far := Floor.door_far_room(dd, 1.0 if parts.size() > 2 and parts[2] == "0" else -1.0)
			var deb := dd.size() > 8 and str(dd[8]) == "debris"
			var nm := "%s TO %s" % ["DEBRIS" if deb else "DOOR", Floor.ROOMS[far][0]]
			var dp: Array = _cl.get("d", [])
			var paid := int(dp[i]) if i < dp.size() else 0
			var rest := int(dd[1]) - paid
			var verb := "clear" if deb else "open"
			if money >= rest:
				return [nm, "%s %s $%d" % [use, verb, rest]]
			if money >= 250:
				return [nm, "%s chip in $250    $%d / %d" % [use, paid, int(dd[1])]]
			return [nm, "NEED $%d" % rest]
		"wall":
			var wname: String = Floor.WALLBUYS[i][0]
			var spec: Dictionary = WEAPONS[wname]
			var nm2 := "%s  ·  %s" % [wname, Floor.GUN_SHORT.get(wname, "")]
			if wname == "FRAG GRENADES":
				if me.size() > 14 and int(me[14]) >= NADE_MAX:
					return [nm2, "FULL (%d)" % NADE_MAX]
				return [nm2, "%s buy $%d" % [use, int(spec.price)] if money >= int(spec.price) else "NEED $%d" % int(spec.price)]
			var have := _my_gun(wname)
			if have >= 0:
				var rp := COPY_REFILL if have >= 100 else int(spec.refill)
				return ["%s AMMO" % (COPY_NAMES.get(wname, wname) if have >= 100 else wname), "%s ammo $%d" % [use, rp] if money >= rp else "NEED $%d" % rp]
			return [nm2, "%s buy $%d" % [use, int(spec.price)] if money >= int(spec.price) else "NEED $%d" % int(spec.price)]
		"perk":
			var pk: String = perks[i]
			var solo := (_cl.get("p", {}) as Dictionary).size() == 1
			var what: String = "PICK YOURSELF UP" if solo and pk == "LAZARUS PILLS" else str(Floor.PERK_SHORT.get(pk, ""))
			var nm3 := "%s  ·  %s" % [pk, what]
			if not me.is_empty() and _perk_list(me[5]).has(pk):
				return [nm3, "HAVE IT"]
			if not pw and not (solo and pk == "LAZARUS PILLS"):
				return [nm3, "NO POWER"]
			if not me.is_empty() and _perk_list(me[5]).size() >= MAX_PERKS:
				return [nm3, "MAX %d PERKS" % MAX_PERKS]
			var p2 := _perk_price(pk, solo)
			return [nm3, "%s buy $%d" % [use, p2] if money >= p2 else "NEED $%d" % p2]
		"breaker":
			if pw:
				return ["POWER  ·  ON", "ON"]
			return ["POWER  ·  PERKS, AUGMENTOR, TRAPS", "%s turn on" % use]
		"box":
			var bx: Array = _cl_box(i)
			var bp := box_price_cl()
			if not bx.is_empty():
				match str(bx[1]):
					"spin":
						return ["BLACK BUDGET", "ROLLING"]
					"offer":
						if int(bx[3]) == _my_id() or float(bx[4]) >= 8.0:
							return ["BLACK BUDGET  ·  %s" % bx[2], "%s take" % use]
						return ["BLACK BUDGET  ·  %s" % bx[2], "NOT YOURS %d" % ceili(8.0 - float(bx[4]))]
			return ["BLACK BUDGET  ·  RANDOM GUN", "%s spin $%d" % [use, bp] if money >= bp else "NEED $%d" % bp]
		"copier":
			var cp: Array = _cl.get("cp", [])
			var nm4 := "THE AUGMENTOR  ·  UPGRADES YOUR GUN"
			if not pw:
				return [nm4, "NO POWER"]
			if not cp.is_empty():
				match str(cp[0]):
					"copy":
						return [nm4, "AUGMENTING"]
					"jam":
						return [nm4, "%s whack it %d/3" % [use, int(cp[3]) if cp.size() > 3 else 0]]
					"ready":
						return [nm4, "%s take" % use] if int(cp[1]) == _my_id() else [nm4, "NOT YOURS"]
			return [nm4, "%s upgrade $%d" % [use, COPIER_PRICE] if money >= COPIER_PRICE else "NEED $%d" % COPIER_PRICE]
		"trap":
			var nm5 := "%s  ·  %s %d s" % [Floor.TRAPS[i][0], Floor.TRAP_SHORT[i] if i < Floor.TRAP_SHORT.size() else "", int(TRAP_ON)]
			var tr: Array = _cl.get("tr", [])
			if not pw:
				return [nm5, "NO POWER"]
			if tr.size() > i and str(tr[i][0]) == "on":
				return [nm5, "ON"]
			if tr.size() > i and str(tr[i][0]) == "cool":
				return [nm5, "COOLING DOWN"]
			return [nm5, "%s start $%d" % [use, TRAP_PRICE] if money >= TRAP_PRICE else "NEED $%d" % TRAP_PRICE]
		"win":
			var bd: Array = _cl.get("b", [])
			var n := int(bd[i]) if i < bd.size() else Floor.BOARDS
			var nm6 := "WINDOW  ·  %d/%d BOARDS" % [n, Floor.BOARDS]
			if n >= Floor.BOARDS:
				return [nm6, "BOARDED UP"]
			return [nm6, "hold %s rebuild +$10" % use]   # (+$10 a board, up to $%d a round)
		"pa":
			return ["PA  ·  EVERYONE HEARS YOU 10 s", "%s talk" % use]
		"clockout":
			if str(_cl.get("s", "")) != "elevator":
				return ["CLOCK OUT  ·  THE ELEVATOR ISN'T HERE", ""]
			return ["CLOCK OUT  ·  CASH OUT AND RIDE DOWN", "%s leave now" % use]
		"safe":
			return ["SAFE", ""]
	return ["", ""]


## Client: what the Secret Santa costs right now (BUDGET SURPLUS: $10).
func box_price_cl() -> int:
	var fx: Array = _cl.get("fx", [])
	return SURPLUS_PRICE if fx.size() > 2 and float(fx[2]) > 0.0 else BOX_PRICE


## Client: each LED from the synced state (prices go green when you can pay, amber = chip in, red = short).
func led_text(lid: String):
	if _cl.is_empty():
		return null
	var me := _me()
	var money := int(me[0]) if not me.is_empty() else 0
	var pw := bool(_cl.get("pw", false))
	var parts := lid.split(".")
	var pay := func(price: int) -> Color: return BTN_OK if money >= price else BTN_SHORT
	match parts[0]:
		"door":
			var d := int(parts[1])
			var dp: Array = _cl.get("d", [])
			if d >= dp.size():
				return null
			var price: int = Floor.DOORS[d][1]
			var rest := price - int(dp[d])
			var col := BTN_OK if money >= rest else (BTN_CHIP if money >= 250 else BTN_SHORT)
			return ["$%d" % rest if int(dp[d]) == 0 else "$%d / %d" % [int(dp[d]), price], col]
		"wall":
			var wname: String = Floor.WALLBUYS[int(parts[1])][0]
			var spec: Dictionary = WEAPONS[wname]
			if wname == "FRAG GRENADES":
				if me.size() > 14 and int(me[14]) >= NADE_MAX:
					return ["FULL", BTN_DIM]
				return ["$%d" % int(spec.price), pay.call(int(spec.price))]
			var have := _my_gun(wname)
			if have >= 0:
				var rp := COPY_REFILL if have >= 100 else int(spec.refill)
				return ["AMMO $%d" % rp, pay.call(rp)]
			return ["$%d" % int(spec.price), pay.call(int(spec.price))]
		"perk":
			var pk: String = perks[int(parts[1])]
			var solo := (_cl.get("p", {}) as Dictionary).size() == 1
			var nm := pk.replace("OFFICE ", "").replace("SECOND ", "2ND ").replace("DRIVE-THRU ", "")
			if not me.is_empty() and _perk_list(me[5]).has(pk):
				return ["%s\nHAVE IT" % nm, BTN_CHIP]
			if not pw and not (solo and pk == "LAZARUS PILLS"):
				return ["%s\nNO POWER" % nm, BTN_DIM]
			if not me.is_empty() and _perk_list(me[5]).size() >= MAX_PERKS:
				return ["%s\nMAX %d" % [nm, MAX_PERKS], BTN_DIM]
			var p2 := _perk_price(pk, solo)
			return ["%s\n$%d" % [nm, p2], pay.call(p2)]
		"breaker":
			return ["POWER ON", BTN_OK] if pw else ["POWER", BTN_SHORT]
		"box":
			var bx: Array = _cl_box(int(parts[1]))
			if bx.is_empty():
				bx = _cl.get("bx", [])   # (no box at this spot: its hidden LED keeps the price)
			if bx.is_empty():
				return null
			match str(bx[1]):
				"spin":
					return ["?", BTN_CHIP]
				"offer":
					if int(bx[3]) == _my_id():
						return ["TAKE IT", BTN_OK]
					if float(bx[4]) >= 8.0:
						return ["ANYONE", BTN_OK]
					return [str(ceili(8.0 - float(bx[4]))), BTN_CHIP]
			var bp := SURPLUS_PRICE if float((_cl.get("fx", [0, 0, 0]) as Array)[2] if (_cl.get("fx", []) as Array).size() > 2 else 0.0) > 0.0 else BOX_PRICE
			return ["$%d" % bp, pay.call(bp)]
		"copier":
			var cp: Array = _cl.get("cp", [])
			if not pw:
				return ["NO POWER", BTN_DIM]
			if not cp.is_empty():
				match str(cp[0]):
					"copy":
						return ["AUGMENTING", BTN_CHIP]
					"jam":
						return ["JAM %d/3" % int(cp[3]), BTN_SHORT]
					"ready":
						return ["TAKE %d" % ceili(TRAY_T - float(cp[2])), BTN_OK] if int(cp[1]) == _my_id() else ["MOD %d" % ceili(TRAY_T - float(cp[2])), BTN_CHIP]
			return ["$%d" % COPIER_PRICE, pay.call(COPIER_PRICE)]
		"clockout":
			var el := float(_cl.get("el", -1.0))
			if str(_cl.get("s", "")) != "elevator" or el < 0.0:
				return ["NOT HERE", BTN_DIM]
			return ["DOWN IN %d" % ceili(el), BTN_SHORT] if el <= EL_WARN else ["CLOCK OUT", BTN_OK]
		"trap":
			var tr: Array = _cl.get("tr", [])
			var i := int(parts[1])
			if not pw:
				return ["NO POWER", BTN_DIM]
			if tr.size() > i:
				var t: Array = tr[i]
				if str(t[0]) == "on":
					return ["ON %d" % ceili(float(t[1])), BTN_OK]
				if str(t[0]) == "cool":
					return ["%d:%02d" % [int(float(t[1])) / 60, int(float(t[1])) % 60], BTN_DIM]
			return ["$%d" % TRAP_PRICE, pay.call(TRAP_PRICE)]
		"pa":
			return ["PA", BTN_CHIP]
		"safe":
			var eg: Array = _cl.get("egg", [])
			if eg.is_empty():
				return null
			return ["OPEN", BTN_OK] if bool(eg[1]) else ["%d/3" % int(eg[0]), BTN_CHIP if int(eg[0]) >= 3 else BTN_DIM]
		"win":
			var bd: Array = _cl.get("b", [])
			var w := int(parts[1])
			if w >= bd.size():
				return null
			return ["%d/%d" % [int(bd[w]), Floor.BOARDS], BTN_OK if int(bd[w]) >= Floor.BOARDS else BTN_SHORT]
	return null


## Doors: pay the rest if you can, otherwise chip in $250 at a time.
func _pay_door(p, s: Dictionary, d: int) -> void:
	if door_paid[d] < 0:
		return
	var price: int = Floor.DOORS[d][1]
	var rest: int = price - door_paid[d]
	var have := int(s["$"])
	if have >= rest:
		_spend(p.peer_id, rest)
		door_paid[d] = price
		s.chipped = int(s.get("chipped", 0)) + rest
		_open_door(d, p.peer_id)
	elif have >= 250:
		_spend(p.peer_id, 250)
		door_paid[d] += 250
		s.chipped = int(s.get("chipped", 0)) + 250
		_fx_all("_c_sound", ["click", p.global_position, 1.0, 1.2])
	else:
		_nope(p.peer_id, "NEED $250")


func _open_door(d: int, by: int) -> void:
	if door_paid[d] < 0:
		return
	door_paid[d] = -1
	grid.set_door(d, true)
	var dd: Array = Floor.DOORS[d]
	room_open[int(dd[2])] = true
	room_open[int(dd[3])] = true
	_door_node(d, false)
	var c := Floor.door_center(dd)
	game.fx("poof", Vector3(c.x, 1.0, c.y), 1.2)
	_fx_all("_c_sound", ["kart_door", Vector3(c.x, 1.0, c.y), 1.0, 1.0])


## Hide a door and drop its collider (every peer).
func _door_node(d: int, closed: bool) -> void:
	var list: Array = nodes.get("doors", [])
	if d >= list.size():
		return
	var n: Node3D = list[d]
	if not is_instance_valid(n):
		return
	n.visible = closed
	for c in n.get_children():
		if c is CollisionShape3D:
			(c as CollisionShape3D).set_deferred("disabled", not closed)


func _buy_perk(p, s: Dictionary, i: int) -> void:
	var pk: String = perks[i]
	var have: Array = s.perks
	if have.has(pk):
		_nope(p.peer_id, "HAVE IT")
		return
	var solo := _shift_n() == 1
	if not power and not (solo and pk == "LAZARUS PILLS"):
		_nope(p.peer_id, "NO POWER")
		return
	if have.size() >= MAX_PERKS:
		_nope(p.peer_id, "MAX %d" % MAX_PERKS)
		return
	var price := _perk_price(pk, solo)
	if not _spend(p.peer_id, price):
		_nope(p.peer_id, "NEED $%d" % price)
		return
	have.append(pk)
	stats["perks"] = int(stats.get("perks", 0)) + 1   # (labs: bots' perk shopping)
	if pk == "BULWARK BITTERS":
		s.max = 5
		s.hp = 5
	_fx_all("_c_sound", ["jingle", p.global_position, 0.7, 1.5])


static func _perk_price(pk: String, solo: bool) -> int:
	if pk == "LAZARUS PILLS" and solo:
		return 500
	return int(PERK_INFO[pk].price)


func _power_on(by: int) -> void:
	power = true
	game.announce("POWER ON", true)
	if pl.has(by):
		pl[by].power = true
	_fx_all("_c_sound", ["kart_charge", Vector3(Floor.BREAKER.x, 1.5, Floor.BREAKER.y), 1.2, 0.8])


func _buy_wall(p, s: Dictionary, i: int) -> void:
	var wname: String = Floor.WALLBUYS[i][0]
	var spec: Dictionary = WEAPONS[wname]
	if wname == "FRAG GRENADES":
		# (CoD's wall grenades) not a gun any more: a full pack of 4 for the price
		if int(s.get("nades", 0)) >= NADE_MAX:
			_nope(p.peer_id, "FULL")
		elif _spend(p.peer_id, int(spec.price)):
			s.nades = NADE_MAX
			_fx_all("_c_sound", ["click", p.global_position, 1.0, 1.0])
		else:
			_nope(p.peer_id, "NEED $%d" % int(spec.price))
		return
	var owned := -1
	for k in (s.slots as Array).size():
		if str(s.slots[k].w) == wname:
			owned = k
	if owned >= 0:
		var price := COPY_REFILL if bool(s.slots[owned].up) else int(spec.refill)
		if _full(s.slots[owned]):
			_nope(p.peer_id, "FULL")
			return
		if _spend(p.peer_id, price):
			_fill(s.slots[owned])
			_fx_all("_c_sound", ["click", p.global_position, 1.0, 1.0])
		else:
			_nope(p.peer_id, "NEED $%d" % price)
		return
	if _spend(p.peer_id, int(spec.price)):
		_give_weapon(s, wname)
		_fx_all("_c_sound", ["jingle", p.global_position, 0.6, 1.3])
	else:
		_nope(p.peer_id, "NEED $%d" % int(spec.price))


## A new gun: into a free slot, else it replaces the one in your hands (CoD).
func _give_weapon(s: Dictionary, wname: String, up := false) -> void:
	var w := _weapon(wname, up)
	var slots: Array = s.slots
	s.rl = 0.0
	if slots.size() < _nslots(s):
		slots.append(w)
		s.cur = slots.size() - 1
	else:
		slots[int(s.cur)] = w


# ------------------------------------------------------------------ downs

func _hurt(pid: int, n: int, from: Vector2, knock := 0.35, push := 4.0) -> void:
	var s: Dictionary = pl.get(pid, {})
	var p = game.players_by_peer.get(pid)
	if s.is_empty() or p == null or int(s.st) != UP:
		return
	if Net.lab == "deadline_scale" or (Net.lab == "deadline_shift" and n < 9):
		return   # the scale and shift labs' bots can't be hurt (they test the systems; deadline_down tests downs)
	if float(s.hit_t) < 0.5 and n < 9:
		return   # a moment of grace after each hit, so a crowd can't take all your health in one swing
	s.hp = int(s.hp) - n
	s.hit_t = 0.0
	var away := Vector2(p.global_position.x, p.global_position.z) - from
	away = away.normalized() if away.length() > 0.01 else Vector2(1, 0)
	p.apply_central_impulse(Vector3(away.x, 0.3, away.y) * push * p.mass)
	p.knock(knock)
	_fx_all("_c_sound", ["oof", p.global_position, 0.8, 1.0])
	# (game feel: the one hit sees an arc pointing at what hit them, and their view is nudged)
	var from3 := Vector3(from.x, 1.0, from.y)
	if pid == 1 and not Net.dedicated:
		_c_hurt(from3)
	elif Net.is_peer(pid) and multiplayer.get_peers().has(pid):
		rpc_id(pid, "_c_hurt", from3)
	# whoever was reviving someone gets interrupted
	for q in pl:
		if int(pl[q].rev_by) == pid:
			pl[q].rev = 0.0
			pl[q].rev_by = 0
	if int(s.hp) <= 0:
		_go_down(pid)


var _hurt_kind := ""
var down_log: Array = []   # (labs) [round, name, room, what did it, coworkers within 4 m]


func _go_down(pid: int) -> void:
	var s: Dictionary = pl[pid]
	_last_down = pid
	var p = game.players_by_peer.get(pid)
	if p != null and Net.lab == "deadline_squad":
		var pp := Vector2(p.global_position.x, p.global_position.z)
		var near := 0
		for d0 in crowd.z.values():
			if Vector2(d0.x, d0.z).distance_to(pp) < 4.0:
				near += 1
		var rm := Floor.room_at(pp.x, pp.y)
		down_log.append([round_no, str(s.name), str(Floor.ROOMS[rm][0]) if rm >= 0 else "?", _hurt_kind, near])
	s.st = DOWN
	s.bleed = BLEED_T
	s.hb = 0.6
	if p != null:
		_fx_all("_c_sound", ["dl_down", p.global_position + Vector3.UP * 0.5, 1.2, 1.0])
	s.rev = 0.0
	s.rev_by = 0
	s.downs = int(s.downs) + 1
	s.down_t = 0.0
	stats.downs += 1
	s["$"] = int(int(s["$"]) * 0.9)
	if p != null and (s.perks as Array).has("SHOCKWAVE SCHNAPPS"):
		crowd.blast(Vector2(p.global_position.x, p.global_position.z), 5.0, 30.0, 9.0, pid, "boom", 1.6)
		_fx_all("_c_boom", [0, p.global_position, "stink"])
	var solo := _shift_n() == 1
	var keep_energy: bool = solo and (s.perks as Array).has("LAZARUS PILLS") and int(s.self_rev) > 0
	s.perks = ["LAZARUS PILLS"] if keep_energy else []
	# CoD: SECOND MONITOR's third gun goes with the perk
	if (s.slots as Array).size() > SLOTS:
		s.slots = (s.slots as Array).slice(0, SLOTS)
	s.cur = clampi(int(s.cur), 0, (s.slots as Array).size() - 1)
	# last stand (owner 2026-12-06): always the starting P9 PISTOL, whatever you held (your own guns wait,
	# untouched, for the revive): one magazine and a small reserve, half damage (DOWN_DMG), no refills
	s.rl = 0.0
	s.up_cur = int(s.cur)
	s.loaner = _weapon("P9 PISTOL")
	s.loaner.ammo = mag_of(s.loaner)
	s.loaner.res = DOWN_RES
	s.ads = false
	if p != null:
		p.knock(1.5)
		if p.grab_target != null:
			p._release()
	game.announce("%s OUT COLD" % s.name, false)


func _down_tick(p, s: Dictionary, inp: Dictionary, b: int, pressed: int, dt: float) -> void:
	p.knocked = maxf(p.knocked, 0.25)
	s.down_t = float(s.get("down_t", 0.0)) + dt
	# crawl slowly
	var m: Vector2 = inp.get("m", Vector2.ZERO)
	var hv := Vector3(p.linear_velocity.x, 0, p.linear_velocity.z)
	if p.get_meta("grabbers", 0) == 0:
		p.apply_central_force((Vector3(m.x, 0, m.y) * 1.1 - hv) * 5.0 * p.mass)
	# fire the stapler from the floor (it reloads too)
	_reload_tick(p, s, pressed, dt)
	var w := _held(s)
	var fbuf: Dictionary = s.get_or_add("buf", {})
	var trig: bool = (b & 4) != 0 or WF.buf_want(fbuf, "fire", _now)
	if trig and float(s.cd) <= 0.0 and float(s.get("rl", 0.0)) <= 0.0:
		WF.buf_take(fbuf, "fire")
		if int(w.ammo) == 0:
			if _can_reload(w):
				_start_reload(p, s, w)
			s.cd = 0.3
			if pressed & 4:
				_refuse(p, s, 4)
		else:
			w.ammo = int(w.ammo) - 1
			s.cd = WEAPONS["P9 PISTOL"].cd
			stats.shots += 1
			s.fired = int(s.get("fired", 0)) + 1
			if Net.lab != "":
				shots_by[p.peer_id] = int(shots_by.get(p.peer_id, 0)) + 1
			s.down_shots = int(s.get("down_shots", 0)) + 1
			_echo_skip = p.peer_id if _predicts(p.peer_id) else 0
			_fired_note = _echo_skip != 0
			_gun_sound(p, "P9 PISTOL", bool(w.up))
			_sroll = [int(p.peer_id), int(s.fired), 0]
			_shoot_line(p, WEAPONS["P9 PISTOL"].dmg * DOWN_DMG, 1.0, 1, 0, 26.0, _spread(p, s, "line"))
			_sroll = []
			_echo_skip = 0
	elif (pressed & 4) and float(s.get("rl", 0.0)) > 0.0:
		_refuse(p, s, 2)
	# a revive that stopped being held fades
	if int(s.rev_by) != 0 and _now - float(s.get("rev_held", 0.0)) > 0.25:
		s.rev = 0.0
		s.rev_by = 0
	# solo: ENERGY DRINK picks you back up
	if _shift_n() == 1 and (s.perks as Array).has("LAZARUS PILLS") and int(s.self_rev) > 0 and float(s.down_t) > 3.0:
		s.self_rev = int(s.self_rev) - 1
		_revive(p.peer_id, 0)
		if int(s.self_rev) <= 0:
			s.perks.erase("LAZARUS PILLS")
		return
	s.bleed = float(s.bleed) - dt
	s.hb = float(s.get("hb", 0.0)) - dt
	if float(s.hb) <= 0.0:
		s.hb = lerpf(0.45, 1.1, clampf(float(s.bleed) / BLEED_T, 0.0, 1.0))
		_snd_to(p.peer_id, "dl_heartbeat", 0.9)
	if float(s.bleed) <= 0.0:
		_bench(p.peer_id)


func _revive(pid: int, by: int) -> void:
	var s: Dictionary = pl[pid]
	s.st = UP
	s.erase("loaner")
	s.rl = 0.0
	s.cur = clampi(int(s.get("up_cur", s.cur)), 0, (s.slots as Array).size() - 1)
	s.hp = 1
	s.hit_t = 0.0
	s.rev = 0.0
	s.rev_by = 0
	var p = game.players_by_peer.get(pid)
	if p != null:
		p.knocked = 0.0
		p.apply_central_impulse(Vector3.UP * 2.0 * p.mass)
		game.fx("poof", p.global_position, 0.6)
		_fx_all("_c_sound", ["dl_revive", p.global_position + Vector3.UP * 0.5, 1.0, 1.0])
	if by > 0 and pl.has(by):
		pl[by].revives = int(pl[by].revives) + 1
		_earn(by, 50)


## Bled out (owner 2026-12-06: "When dead, make it so I can spectate instead of being up top in that area"):
## you watch a teammate over their shoulder until the next hour brings you back (_back_to_work). Your body is
## parked out of play on the atrium balcony (walled, so it can't fall or wander) and every client hides it;
## the balcony's pie throwing is gone. THE NEW HIRE (a late joiner) waits the same way.
func _bench(pid: int) -> void:
	var s: Dictionary = pl[pid]
	s.st = BENCH
	var p = game.players_by_peer.get(pid)
	if p != null:
		_to_balcony(p)


func _to_balcony(p) -> void:
	p.knocked = 0.0
	p.eliminated = true
	if p.grab_target != null:
		p._release()
	var lo := Floor.BALCONY_LO
	var hi := Floor.BALCONY_HI
	respawn(p, Vector3(randf_range(lo.x + 1, hi.x - 1), Floor.BALCONY_Y + 1.0, randf_range(lo.y + 0.8, hi.y - 0.8)))


# ------------------------------------------------------------------ client: watching a teammate while out

var _watch := 0          # the teammate my camera follows (0 = my own body)
var _watch_lmb := false
var _watch_rmb := false
var _hidden := {}        # pid -> true: bodies hidden (out of play)


## Every frame (client): hide the bodies of the ones out of play; while I'm out, follow a living teammate
## (LMB / RMB, the pad's triggers: the next / previous one).
func _watch_tick() -> void:
	var ps: Dictionary = _cl.get("p", {})
	for pid in ps:
		var o: Array = ps[pid]
		var q = game.players_by_peer.get(pid)
		if q == null or not is_instance_valid(q) or o.size() < 4:
			continue
		var out := int(o[3]) in [BENCH, HIRE]
		if out != bool(_hidden.get(pid, false)):
			_hidden[pid] = out
			(q as Node3D).visible = not out
	var me := _me()
	var rig = game.rig
	if rig == null:
		return
	if me.is_empty() or not (int(me[3]) in [BENCH, HIRE]) or Net.spectating:
		if _watch != 0:
			_watch = 0
			rig.watch_peer = 0
		return
	var alive: Array = []
	for pid in ps:
		var o2: Array = ps[pid]
		if pid != _my_id() and o2.size() >= 4 and int(o2[3]) in [UP, DOWN] and game.players_by_peer.has(pid):
			alive.append(pid)
	alive.sort()
	if alive.is_empty():
		_watch = 0
		rig.watch_peer = 0
		return
	var step := 0
	var focus: bool = get_window().has_focus() and not (game.hud != null and game.hud.blocking())
	var l: bool = focus and Input.is_action_pressed("grab")
	var r: bool = focus and Input.is_action_pressed("slap")
	if l and not _watch_lmb:
		step = 1
	if r and not _watch_rmb:
		step = -1
	_watch_lmb = l
	_watch_rmb = r
	var i := alive.find(_watch)
	if i < 0:
		i = 0
		step = 0
	_watch = alive[posmod(i + step, alive.size())]
	rig.watch_peer = _watch


func _back_to_work(pid: int) -> void:
	var s: Dictionary = pl[pid]
	s.st = UP
	s.hp = s.max
	s.perks = []
	s.slots = [_weapon("P9 PISTOL")]
	s.cur = 0
	s.rl = 0.0
	s.nades = NADE_START   # (CoD: back with the starting loadout)
	s.erase("loaner")
	var p = game.players_by_peer.get(pid)
	if p != null:
		p.eliminated = false
		respawn(p, Floor.START + Vector3(randf_range(-2, 2), 1.0, randf_range(-0.5, 0.5)))


# ================================================================== crowd callbacks (crowd.gd)

func tear_board(w: int, d: Dictionary) -> void:
	boards[w] = maxi(0, boards[w] - 1)
	_fx_all("_c_sound", ["impact", Vector3(d.x, 1.0, d.z), 0.7, 0.9])


func crowd_landed(d: Dictionary) -> void:
	_fx_all("_c_sound", ["impact_heavy", Vector3(d.x, 0.5, d.z), 0.6, 1.1])


func crowd_attack(d: Dictionary) -> void:
	_fx_all("_c_sound", ["dl_swipe", Vector3(d.x, 1.2, d.z), 0.9, 1.25 - 0.1 * float(Crowd.KINDS[int(d.k)][2])])
	var p = game.players_by_peer.get(int(d.tgt))
	if p == null:
		return
	var reach: float = 1.5 + float(d.r)
	var to := Vector2(p.global_position.x, p.global_position.z)
	if to.distance_to(Vector2(d.x, d.z)) <= reach:
		_hurt_kind = Crowd.KIND_NAMES[int(d.k)]
		_hurt(int(d.tgt), 1, Vector2(d.x, d.z))


## (CoD) A coworker at a window swipes through the boards at whoever stands close inside.
func crowd_swipe(d: Dictionary) -> void:
	_fx_all("_c_sound", ["dl_swipe", Vector3(d.x, 1.2, d.z), 0.9, 1.0])
	var p = game.players_by_peer.get(int(d.tgt))
	if p == null:
		return
	if Vector2(p.global_position.x, p.global_position.z).distance_to(Vector2(d.x, d.z)) <= Crowd.SWIPE_R + 0.2:
		_hurt_kind = "WINDOW"
		_hurt(int(d.tgt), 1, Vector2(d.x, d.z), 0.2, 2.5)
		swipes += 1


func crowd_pop(d: Dictionary, _pid: int) -> void:
	crowd.kill(int(d.id), Vector2.ZERO, 0, "pop")


## REPLY-ALL: a paper blast that knocks everyone within 4 m flying. No damage, all comedy.
func _reply_all(d: Dictionary, by: int) -> void:
	var at := Vector2(d.x, d.z)
	crowd.blast(at, 4.0, 0.0, 8.0, by, "boom", 1.2)
	var knocked := 0
	for q in players():
		if q.eliminated:
			continue
		var rel := Vector2(q.global_position.x, q.global_position.z) - at
		var dist := rel.length()
		if dist < 4.0:
			var dir := rel / dist if dist > 0.05 else Vector2(1, 0)
			q.apply_central_impulse(Vector3(dir.x, 0.8, dir.y) * 7.5 * q.mass)
			q.knock(1.3)
			if q.peer_id != by:
				knocked += 1
	if by > 0 and pl.has(by) and knocked > 0:
		pl[by].blame = int(pl[by].blame) + knocked
	_fx_all("_c_boom", [0, Vector3(d.x, 1.0, d.z), "reply"])
	if knocked > 0:
		game.announce("POP!", false)


## MIDDLE MANAGER: grabs a player and drags them back toward a window.
func crowd_grab_start(d: Dictionary, pid: int) -> bool:
	var s: Dictionary = pl.get(pid, {})
	var p = game.players_by_peer.get(pid)
	if s.is_empty() or p == null or int(s.st) != UP or int(s.get("grabbed_by", 0)) != 0:
		return false
	s.grabbed_by = int(d.id)
	d.grab = pid
	d.dmg_grab = 0.0
	# the nearest window by walking (round 4: the Copy Room has no window now, and a straight-line pick dragged
	# you into a wall forever: a round that never ended); open rooms only
	var best := Vector2(d.x, d.z)
	var bd := 1 << 20
	var from: PackedInt32Array = grid.bfs([crowd._walk_cell(Vector2(d.x, d.z))])
	for w in Floor.WINDOWS.size():
		if not room_open[int(Floor.WINDOWS[w][0])]:
			continue
		var g := Floor.window_geo(w)
		var inside: Vector2 = g[0] - (g[1] as Vector2) * 0.9
		var c: int = crowd._walk_cell(inside)
		if c >= 0 and from[c] < bd:
			bd = from[c]
			best = inside
	d.drag_to = best
	d.drag_field = grid.bfs([crowd._walk_cell(best)])
	d.drag_t = 0.0
	game.announce("%s GRABBED" % s.name, false)
	return true


func crowd_grab_tick(d: Dictionary, dt: float) -> bool:
	var pid := int(d.get("grab", 0))
	var s: Dictionary = pl.get(pid, {})
	var p = game.players_by_peer.get(pid)
	var free := s.is_empty() or p == null or int(s.st) != UP or float(d.dmg_grab) >= 0.3 * float(d.max)
	if not free:
		var to: Vector2 = d.drag_to
		var at := Vector2(d.x, d.z)
		var dir := (to - at)
		d.drag_t = float(d.get("drag_t", 0.0)) + dt
		if dir.length() < 0.7 or float(d.drag_t) > 12.0:   # (12 s: a drag that can't get there ends anyway)
			# made it to the window: you're done
			s.grabbed_by = 0
			d.grab = 0
			_hurt_kind = "DRAGGED"
			_hurt(pid, 1, at, 1.2, 6.0)   # (one hit and thrown off; it used to leave you on your last hit)
			return false
		dir = dir.normalized()
		if d.has("drag_field") and at.distance_to(to) > 1.5:
			var fdir: Vector2 = grid.downhill(d.drag_field, d.x, d.z)   # round walls and desks to the window
			if fdir != Vector2.ZERO:
				dir = fdir.normalized()
		var np: Vector2 = grid.slide(d.x, d.z, dir.x * 1.0 * dt, dir.y * 1.0 * dt, 0.3)
		d.x = np.x
		d.z = np.y
		d.yaw = atan2(dir.x, dir.y)
		var hold := Vector3(d.x, p.global_position.y, d.z) - Vector3(dir.x, 0, dir.y) * 0.8
		var pull: Vector3 = hold - p.global_position
		pull.y = 0.0
		p.apply_central_force(pull * p.mass * 30.0 - Vector3(p.linear_velocity.x, 0, p.linear_velocity.z) * p.mass * 4.0)
		p.knocked = maxf(p.knocked, 0.1)
		return true
	if not s.is_empty():
		s.grabbed_by = 0
	d.grab = 0
	return false


func crowd_sees(d: Dictionary, tgt: Array) -> bool:
	var space := get_world_3d().direct_space_state
	var tp: Vector2 = tgt[1]
	var rq := PhysicsRayQueryParameters3D.create(Vector3(d.x, 1.0, d.z), Vector3(tp.x, 1.0, tp.y))
	rq.collision_mask = 1
	var hit := space.intersect_ray(rq)
	return hit.is_empty() or (hit.collider is RigidBody3D)


func crowd_charge_start(d: Dictionary) -> void:
	_fx_all("_c_sound", ["kart_boost", Vector3(d.x, 1, d.z), 0.9, 1.2])


## IT GUY on his chair bowls over everyone in the way.
func crowd_charge_hits(d: Dictionary) -> void:
	for pid in pl:
		if int(pl[pid].st) != UP or (d.hit as Dictionary).has(pid):
			continue
		var q = game.players_by_peer.get(pid)
		if q != null and Vector2(q.global_position.x, q.global_position.z).distance_to(Vector2(d.x, d.z)) < 1.0:
			d.hit[pid] = true
			var dir: Vector2 = d.dir
			q.apply_central_impulse(Vector3(dir.x, 0.5, dir.y) * 8.0 * q.mass)
			_hurt_kind = "CHARGE"
			_hurt(pid, 1, Vector2(d.x, d.z) - dir, 1.2, 2.0)


func crowd_crash(d: Dictionary) -> void:
	_fx_all("_c_sound", ["impact_heavy", Vector3(d.x, 0.6, d.z), 1.0, 1.0])


## (CoD crawlers) a blast took an INTERN's legs: a puff of paper at his knees.
func crowd_legless(d: Dictionary) -> void:
	_fx_all("_c_boom", [0, Vector3(d.x, 0.4, d.z), "paper"])


## THE CEO: stomps (a knockback ring), throws real desks and chairs at people, calls in interns.
func crowd_boss(d: Dictionary, tgt: Array, td: float, dt: float) -> void:
	var b: Dictionary = d.boss
	for k in b.keys():
		b[k] = float(b[k]) - dt
	var at := Vector2(d.x, d.z)
	if float(b.stomp) <= 0.0 and td < 4.5:
		b.stomp = 6.0
		for q in players():
			if q.eliminated:
				continue
			var rel := Vector2(q.global_position.x, q.global_position.z) - at
			var dist := rel.length()
			if dist < 5.0:
				var dir := rel / dist if dist > 0.05 else Vector2(1, 0)
				q.apply_central_impulse(Vector3(dir.x, 0.7, dir.y) * 8.0 * q.mass)
				q.knock(0.9)
				if dist < 2.6:
					_hurt_kind = "STOMP"
					_hurt(q.peer_id, 1, at, 1.0, 2.0)
		crowd.blast(at, 3.0, 0.0, 6.0, 0, "boom", 0.5)
		_fx_all("_c_boom", [0, Vector3(d.x, 0.2, d.z), "stomp"])
	elif float(b.throw) <= 0.0 and td < 18.0 and td > 3.0:
		b.throw = 7.0
		var tp: Vector2 = tgt[1]
		var from := Vector3(d.x, 3.6, d.z) + Vector3((tp - at).normalized().x, 0, (tp - at).normalized().y) * 1.4
		var T := clampf(td / 14.0, 0.5, 1.2)
		var to := Vector3(tp.x, 0.5, tp.y)
		var v := Vector3((to.x - from.x) / T, (to.y - from.y) / T + 0.5 * 9.8 * T, (to.z - from.z) / T)
		var chair := randf() < 0.5
		var pd := {"name": "Desk chair" if chair else "Desk", "mass": 10.0 if chair else 22.0, "fragility": 0.0, "vel": v,
			"parts": [{"shape": "box", "size": Vector3(0.6, 0.9, 0.6) if chair else Vector3(1.2, 0.7, 0.6), "color": Color(0.4, 0.3, 0.2)}],
			"model": "furniture/chairDesk" if chair else "furniture/desk"}
		var e: Node3D = game.spawn("prop", from, pd)
		e.set_meta("last_toucher", 0)
		e.set_meta("ceo", true)
		_ceo_props.append([e.eid, _now + 12.0])
		_fx_all("_c_sound", ["kart_spin", from, 1.0, 0.7])
	elif float(b.call) <= 0.0:
		b.call = 20.0
		var n := 0
		for en in _entries:
			if n >= 4 or not room_open[int(en.room)]:
				continue
			if (en.pos as Vector2).distance_to(at) < 16.0:
				crowd.spawn(Crowd.INTERN, en, hp_for(round_no), Crowd.JOG)
				n += 1


## Hit markers (CoD): 1 hit, 2 kill, 3 headshot kill; the strongest this tick goes to the shooter.
var _marks_out := {}
var hit_marks := 0   # (labs)


const MARK_RANK := [0, 1, 3, 4, 2]   # (1 hit < 4 headshot < 2 kill < 3 headshot kill)
func _mark(pid: int, k: int) -> void:
	if pid > 0 and pl.has(pid):
		var cur := int(_marks_out.get(pid, 0))
		if MARK_RANK[k] > MARK_RANK[cur]:
			_marks_out[pid] = k


func _send_marks() -> void:
	for pid in _marks_out:
		var k: int = _marks_out[pid]
		hit_marks += 1
		if pid == 1 and not Net.dedicated:
			_c_mark(k)
		elif pid != 1 and Net.is_peer(pid):
			rpc_id(pid, "_c_mark", k)
	_marks_out.clear()


var _hm_t := 0.0
var _hm_k := 0
var shots_by := {}   # (labs) pid -> shots the server fired for them


## The server's word on my hit (k: 1 hit, 2 kill, 3 headshot kill, 4 headshot): it confirms the marker my own
## ray predicted on the frame of the shot (scripts/feel/hitmarker.gd), or shows one if nothing was predicted
## (a pellet, a pierce, a blast). The sounds: _gf_sound.
@rpc("authority", "call_remote", "unreliable")
func _c_mark(k: int) -> void:
	_hm_k = k
	_gf_ready()
	if _ghm != null:
		_ghm.confirm(clampi(k, 1, 4))


func crowd_died(d: Dictionary, by: int, how: String, _push: Vector2) -> void:
	stats.kills += 1
	var sc: float = Crowd.KINDS[int(d.k)][2]   # (bigger coworkers: lower and louder)
	_fx_all("_c_sound", ["dl_zdeath", Vector3(d.x, 1.0, d.z), 0.6 + 0.4 * sc, clampf(1.25 - 0.3 * sc, 0.6, 1.2) * randf_range(0.92, 1.08)])
	_last_kill = Vector2(d.x, d.z)
	if d.k == Crowd.CEO:
		_ceo_down(by)
	if d.k == Crowd.REPLY:
		_reply_all(d, by)
	if int(d.get("grab", 0)) != 0 and pl.has(int(d.grab)):
		pl[int(d.grab)].grabbed_by = 0
	if how != "drop" and how != "lab":
		_maybe_drop(d)
	if d.k == Crowd.MANAGER and int(egg.dropped) < 3 and (randf() < 0.34 or Net.lab == "deadline_egg") and Floor.room_at(d.x, d.z) >= 0:
		egg.dropped = int(egg.dropped) + 1
		drops.append({"k": DROPS.size(), "pos": Vector2(d.x, d.z), "t": 60.0})
	if by > 0 and pl.has(by):
		pl[by].kills = int(pl[by].kills) + 1
		_earn(by, int(KILL_PAY.get(how, 60)))
		_mark(by, 3 if how == "head" else 2)


func _ceo_down(by: int) -> void:
	for pid in pl:
		if int(pl[pid].st) == UP:
			_earn(pid, 1000)
		if int(pl[pid].st) != OUT:
			pl[pid].free_spin = int(pl[pid].get("free_spin", 0)) + 1
	stats.ceo = int(stats.get("ceo", 0)) + 1
	game.announce("PATIENT ZERO IS DOWN!", true)
	_fx_all("_c_boom", [0, Vector3(crowd.z.get(ceo_id, {"x": 0}).get("x", 0.0), 1.5, 0), "paper"])


## Rules that touch both coworkers and the physics world, at 20 Hz: thrown junk hits coworkers,
## coworkers shove props, players get nudged out of a crowd.
var _rules_t := 0.0
var _prop_cd := {}


func _crowd_rules(dt: float) -> void:
	_rules_t -= dt
	if _rules_t > 0.0:
		return
	_rules_t = 0.05
	if crowd.z.is_empty():
		return
	var list: Array = crowd.z.values()
	for e in game.entities.values():
		if not is_instance_valid(e) or e.has_meta("is_player") or not (e is RigidBody3D) or e.freeze:
			continue
		var v: Vector3 = e.linear_velocity
		var spd := v.length()
		var ep: Vector3 = e.global_position
		if ep.y > 2.6 or ep.y < -1.0:
			continue
		for d in list:
			var dx: float = ep.x - d.x
			var dz: float = ep.z - d.z
			var rr: float = float(d.r) + float(e.radius) * 0.6
			if dx * dx + dz * dz > rr * rr:
				continue
			if spd > 4.0:
				var key := "%d:%d" % [e.eid, d.id]
				if _now < float(_prop_cd.get(key, 0.0)):
					continue
				_prop_cd[key] = _now + 0.6
				var dmg: float = e.mass * spd * 1.6
				var pie: bool = e.data.get("splat", false)
				if pie:
					dmg = 25.0
				var by: int = e.get_meta("last_toucher", 0)
				var push := Vector2(v.x, v.z) * clampf(e.mass / 15.0, 0.25, 1.4)
				var r: int = crowd.damage(int(d.id), dmg, push, by, "prop", 1.6 if pie else 0.9)
				if r == 1 and by > 0:
					_earn(by, HIT_PAY)
				_fx_all("_c_sound", ["impact", ep, minf(1.0, e.mass / 10.0), 1.0])
				e.linear_velocity *= 0.6
			elif d.st == Crowd.S_WALK and e.get_meta("grabbers", 0) == 0:
				# coworkers shove furniture out of their way (slowly): furniture barricades work, a bit
				var away := Vector3(dx, 0, dz).normalized()
				e.apply_central_impulse(away * minf(e.mass, 30.0) * 0.35)
	if _prop_cd.size() > 400:
		_prop_cd.clear()
	# a crowd leans on players (they're data, so players would walk through them otherwise)
	for p in players():
		var pp: Vector3 = p.global_position
		for d in list:
			var dx2: float = pp.x - d.x
			var dz2: float = pp.z - d.z
			var rr2: float = float(d.r) + 0.4
			var d2 := dx2 * dx2 + dz2 * dz2
			if d2 < rr2 * rr2 and d2 > 0.0001 and absf(pp.y - 0.9 - d.y) < 1.5:
				var dd := sqrt(d2)
				p.apply_central_impulse(Vector3(dx2 / dd, 0, dz2 / dd) * (rr2 - dd) * p.mass * 2.0)


# ================================================================== client sync

static var _headless: bool = DisplayServer.get_name() == "headless"


var snd_log := {}   # (labs) event -> how many times the server sent it


## One player's flat cue (the heartbeat while you bleed out).
func _snd_to(pid: int, event: String, vol: float) -> void:
	if Net.lab != "":
		snd_log[event] = int(snd_log.get(event, 0)) + 1
	if pid == _my_id():
		if not Net.dedicated and not _headless:
			Audio.ui(event, vol)
	elif multiplayer.get_peers().has(pid):
		rpc_id(pid, "_c_ui", event, vol)


func _fx_all(method: String, args: Array) -> void:
	if method == "_c_sound" and Net.lab != "":
		snd_log[args[0]] = int(snd_log.get(args[0], 0)) + 1
	if not Net.dedicated and (not _headless or method == "_c_state"):
		callv(method, args)   # (a headless host, e.g. a lab, skips the eye candy)
	for pid in Net.players.keys():
		if pid != 1 and multiplayer.get_peers().has(pid):
			callv("rpc_id", [pid, method] + args)


func _say(text: String, big := true) -> void:
	game.announce(text, big)


func _private_say(pid: int, text: String) -> void:
	if pid == 1 or not Net.is_peer(pid):
		if pid == 1 and game.hud:
			game.hud.announce(text, false)
		return
	if multiplayer.get_peers().has(pid):
		rpc_id(pid, "_c_private", text)


@rpc("authority", "call_remote", "reliable")
func _c_private(text: String) -> void:
	if game.hud:
		game.hud.announce(text, false)


@rpc("authority", "call_remote", "unreliable")
func _c_sound(event: String, pos: Vector3, size: float, pitch: float) -> void:
	if event.begins_with("dl_") and (event.begins_with("dl_reload") or event == "dl_dryfire" or _GUN_EVENTS.has(event)):
		_gf_echo_check(pos)
	Audio.at(event, pos, size, pitch)


static var _GUN_EVENTS := {}   # GUN_SFX's events (my own echo of them is a doubled shot: labs count it)


const Stings = preload("res://games/deadline/stings.gd")


## A synthesized cue (stings.gd): flat (pos = Vector3.INF: the round stings, hit ticks) or at a place.
@rpc("authority", "call_remote", "unreliable")
func _c_sting(name: String, pos: Vector3, vol_db := 0.0) -> void:
	if Net.dedicated or not is_inside_tree():
		return
	var st := Stings.get_sound(name)
	if pos == Vector3.INF:
		var p := AudioStreamPlayer.new()
		p.stream = st
		p.bus = "UI"
		p.volume_db = vol_db
		add_child(p)
		p.play()
		p.finished.connect(p.queue_free)
	else:
		var p3 := AudioStreamPlayer3D.new()
		p3.stream = st
		p3.bus = "SFX"
		p3.volume_db = vol_db
		p3.unit_size = 6.0
		p3.max_distance = 60.0
		add_child(p3)
		p3.global_position = pos
		p3.play()
		p3.finished.connect(p3.queue_free)


## A sound everyone hears flat (the round cues).
@rpc("authority", "call_remote", "reliable")
func _c_ui(event: String, vol: float) -> void:
	if not Net.dedicated:
		Audio.ui(event, vol)


## 4x a second: everything the clients need for prompts, the HUD overlay and world toggles.
func _broadcast() -> void:
	var ps := {}
	for pid in pl:
		var s: Dictionary = pl[pid]
		var w := _held(s)
		var others: Array = [-1, -1]
		var k := 0
		for i in (s.slots as Array).size():
			if i != int(s.cur) and k < 2:
				others[k] = _wcode(s.slots[i])
				k += 1
		var rl := 1 if float(s.get("rl", 0.0)) > 0.0 else 0
		ps[pid] = [int(s["$"]), int(s.hp), int(s.max), int(s.st), int(ceil(float(s.bleed))), _perk_bits(s.perks), _wcode(w), int(w.ammo),
			int(float(s.rev) * 100.0), others[0], others[1], int(w.get("res", 0)), rl, int(s.get("nades", 0))]
	var st := {"s": stage, "r": round_no, "t": snappedf(stage_t, 0.1), "q": queue + crowd.alive(), "b": PackedByteArray(boards), "d": PackedInt32Array(door_paid), "p": _pack_players(ps)}
	_extra_state(st)
	if Net.lab == "deadline_scale":
		state_bytes = maxi(state_bytes, var_to_bytes(st).size())
	_fx_all("_c_state", [st])
	# money popups for each earner (only to that player)
	for pid in pl:
		var e := int(pl[pid].earn)
		if e != 0:
			pl[pid].earn = 0
			if pid == 1 and not Net.dedicated:
				_c_earn(e)
			elif pid != 1 and multiplayer.get_peers().has(pid):
				rpc_id(pid, "_c_earn", e)


## Perks travel as one small int (the state packet has to fit one network packet with 12 players).
const _WKEYS := ["P9 PISTOL", "KR-45 SMG", "FLAMETHROWER", "FRAG GRENADES", "MACHETE", ".50 HAND CANNON", "RIPSAW DISC",
	"BEEPER DECOY", "SONIC CANNON", "FLARE GUN", "CHAINSAW", "THE MELTDOWN", "DUD GRENADE", "12G PUMP",
	"MINIGUN", "AR-7 RIFLE", "BR-3 BURST", "DMR-14 MARKSMAN", "MK-40 LMG", "ROCKET LAUNCHER"]   # (append only: codes are indices)


## A weapon as one int: its index, +100 for a COPY.
static func _wcode(w: Dictionary) -> int:
	return maxi(0, _WKEYS.find(str(w.w))) + (100 if bool(w.get("up", false)) else 0)


func _wdecode(code: int) -> String:
	if code < 0:
		return ""
	return _wname({"w": _WKEYS[code % 100], "up": code >= 100})


## Every player in one int array, 5 ints each: pid, money, hp|max|state|bleed|perks, weapon|other|other2|toner,
## mag|reserve|revive|reloading.
static func _pack_players(ps: Dictionary) -> PackedInt32Array:
	var out := PackedInt32Array()
	for pid in ps:
		var a: Array = ps[pid]
		out.append(pid)
		out.append(int(a[0]))
		out.append(int(a[1]) | (int(a[2]) << 4) | (int(a[3]) << 8) | (clampi(int(a[4]), 0, 63) << 12) | (int(a[5]) << 18))
		out.append((int(a[6]) + 1) | ((int(a[9]) + 1) << 8) | ((int(a[10]) + 1) << 16) | (clampi(int(a[13]) if a.size() > 13 else 0, 0, 7) << 24))
		out.append(clampi(int(a[7]) + 1, 0, 1023) | (clampi(int(a[11]) + 1, 0, 2047) << 10) | (clampi(int(a[8]), 0, 100) << 21) | (int(a[12]) << 28))
	return out


static func _unpack_players(buf) -> Dictionary:
	if buf is Dictionary:
		return buf
	var out := {}
	var b: PackedInt32Array = buf
	for i in range(0, b.size() - 4, 5):
		var f: int = b[i + 2]
		var g: int = b[i + 4]
		out[b[i]] = PackedInt32Array([b[i + 1], f & 15, (f >> 4) & 15, (f >> 8) & 15, (f >> 12) & 63, (f >> 18) & 255,
			(b[i + 3] & 255) - 1, (g & 1023) - 1, (g >> 21) & 127, ((b[i + 3] >> 8) & 255) - 1, ((b[i + 3] >> 16) & 255) - 1,
			((g >> 10) & 2047) - 1, (g >> 28) & 1, (b[i + 3] >> 24) & 7])
	return out


## Client: the packed per-player ints back into [money, hp, max, state, bleed, perks, weapon, mag, revive 0..1,
## other weapon, third weapon, reserve, reloading, [weapon codes], toner grenades].
func _decode_players(ps: Dictionary) -> Dictionary:
	var out := {}
	for pid in ps:
		var a = ps[pid]
		if a is PackedInt32Array and a.size() >= 13:
			out[pid] = [a[0], a[1], a[2], a[3], a[4], a[5], _wdecode(a[6]), a[7], a[8] / 100.0, _wdecode(a[9]), _wdecode(a[10]), a[11], a[12] == 1,
				[a[6], a[9], a[10]], a[13] if a.size() > 13 else 0]
		else:
			out[pid] = a
	return out


## Client: am I carrying this gun (any slot)? -> its code (+100 = a COPY), or -1.
func _my_gun(wname: String) -> int:
	var me := _me()
	if me.size() < 14:
		return -1
	var i := _WKEYS.find(wname)
	for c in me[13]:
		if int(c) >= 0 and int(c) % 100 == i:
			return int(c)
	return -1


static func _perk_bits(pks: Array) -> int:
	var b := 0
	var keys: Array = PERK_INFO.keys()
	for k in pks:
		b |= 1 << keys.find(k)
	return b


static func _perk_list(bits) -> Array:
	if bits is Array:
		return bits
	var out: Array = []
	var keys: Array = PERK_INFO.keys()
	for i in keys.size():
		if int(bits) & (1 << i):
			out.append(keys[i])
	return out


func _extra_state(st: Dictionary) -> void:
	st["pw"] = power
	st["bx"] = _box_state(box)
	if not sale.is_empty():
		var sx: Array = []
		for i in sale:
			sx.append(_box_state(sale[i]))
		st["sx"] = sx
	st["cp"] = [str(copier.state), int(copier.owner), snappedf(float(copier.t), 0.1), int(copier.slaps), str((copier.w as Dictionary).get("w", ""))]
	var ts: Array = []
	for tr in traps:
		ts.append([str(tr.state), snappedf(float(tr.t), 0.1)])
	st["tr"] = ts
	var dr: Array = []
	for d in drops:
		dr.append([int(d.k), snappedf(d.pos.x, 0.01), snappedf(d.pos.y, 0.01), int(float(d.t) < 6.0)])
	st["dr"] = dr
	st["wet"] = wet
	st["el"] = snappedf(elevator_t, 0.1) if stage == "elevator" else -1.0
	st["se"] = shift_end
	st["egg"] = [int(egg.cards), bool(egg.safe), snappedf(float(egg.upload), 1.0), bool(egg.done)]
	st["fx"] = [snappedf(double_t, 1.0), snappedf(pink_t, 1.0), snappedf(surplus_t, 1.0)]


## One box on the wire: [spot, state, item (on offer; the roll's end while it spins, for the cycling models), owner, t]
static func _box_state(bx: Dictionary) -> Array:
	var item := str(bx.item) if str(bx.state) in ["offer", "spin"] else ""
	return [int(bx.spot), str(bx.state), item, int(bx.owner), snappedf(float(bx.t), 0.1)]


## Client: the box at a spot (the real one or a BUDGET SURPLUS one), as _box_state, or [] (none there).
func _cl_box(spot: int) -> Array:
	var bx: Array = _cl.get("bx", [])
	if not bx.is_empty() and int(bx[0]) == spot and str(bx[1]) != "moving":
		return bx
	for sb in _cl.get("sx", []):
		if int(sb[0]) == spot:
			return sb
	return []


func _cl_box_spots() -> Array:
	var out: Array = []
	for i in Floor.BOX_SPOTS.size():
		if not _cl_box(i).is_empty():
			out.append(i)
	return out


func _wname(w: Dictionary) -> String:
	if bool(w.get("up", false)):
		return str(COPY_NAMES.get(str(w.w), str(w.w) + " +"))
	return str(w.w)


var _cl := {}


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_state(st: Dictionary) -> void:
	var old := _cl
	st = st.duplicate()   # (the host's local call shares the dict that goes out to the clients)
	st["p"] = _decode_players(_unpack_players(st.get("p", {})))
	_cl = st
	if Net.dedicated:
		return
	# boards on the windows
	var bd: Array = st.get("b", [])
	var planks: Array = nodes.get("boards", [])
	for w in mini(bd.size(), planks.size()):
		var list: Array = planks[w]
		for k in list.size():
			(list[k] as Node3D).visible = k < int(bd[w])
	_apply_state(old, st)


func _apply_state(old: Dictionary, st: Dictionary) -> void:
	var dp: Array = st.get("d", [])
	for d in dp.size():
		if int(dp[d]) < 0:
			_door_node(d, false)
	if not multiplayer.is_server():
		_place_buttons(dp, _cl_box_spots())
	if bool(st.get("pw", false)) != bool(old.get("pw", false)) or old.is_empty():
		_lights(bool(st.get("pw", false)))
	_perk_wear(st.get("p", {}))
	_down_marks(st.get("p", {}))
	_box_vis()
	_drop_vis(st.get("dr", []))
	_trap_vis(st.get("tr", []), bool(st.get("wet", false)))
	_egg_vis(st.get("egg", []))


## Before the power: dim, with red emergency lights. After: warm office lights.
var _lamps: Array = []


func _lights(on: bool) -> void:
	if Net.dedicated or not is_inside_tree():
		return
	for l in _lamps:
		if is_instance_valid(l):
			l.queue_free()
	_lamps.clear()
	for l in get_tree().get_nodes_in_group("main_sun"):   # (dusk outside: the floor is lit from inside)
		(l as DirectionalLight3D).light_energy = float(l.get_meta("base_energy", 1.0)) * (0.55 if on else 0.25)
	for we in get_tree().get_nodes_in_group("look_env"):   # (lighting.gd for_mode puts it back for the next mode)
		var env: Environment = (we as WorldEnvironment).environment
		if env != null:
			env.ambient_light_energy = 0.5 if on else 0.32
	if DisplayServer.get_name() == "headless":
		return
	var spots: Array = [Vector3(-12, 2.4, -1), Vector3(12, 2.4, -1), Vector3(0, 2.4, 11), Vector3(-18, 2.4, 11), Vector3(18, 2.4, 11),
		Vector3(-18, 2.4, -12), Vector3(-6, 2.4, -12), Vector3(6, 2.4, -12), Vector3(18, 2.4, -12)]
	for r in range(Floor.ACCOUNTING, Floor.ROOMS.size()):   # (round 4 rooms: one lamp per ~12 m)
		var R: Array = Floor.ROOMS[r]
		var nx := maxi(1, int(round((R[2] - R[1]) / 13.0)))
		var nz := maxi(1, int(round((R[4] - R[3]) / 13.0)))
		for i in nx:
			for j in nz:
				spots.append(Vector3(R[1] + (R[2] - R[1]) * (i + 0.5) / nx, 2.4, R[3] + (R[4] - R[3]) * (j + 0.5) / nz))
	for sp in spots:
		# (third person: the lamps hang under the ceilings, each with a lit panel; the Farm's from its atrium roof)
		var rr := Floor.room_at(sp.x, sp.z)
		var cy := Floor.ceiling_y(rr) if rr >= 0 else Floor.WALL_H
		var ol := OmniLight3D.new()
		ol.light_color = Color(0.85, 0.92, 1.0) if on else Color(1.0, 0.12, 0.08)
		ol.light_energy = (1.3 if on else 1.5) * (1.5 if cy > 3.0 else 1.0)
		ol.omni_range = 11.0 if cy < 3.0 else 15.0
		add_child(ol)
		ol.position = Vector3(sp.x, cy - 0.35, sp.z)
		var pn := MeshInstance3D.new()
		var q := QuadMesh.new()
		q.size = Vector2(1.2, 0.6)
		pn.mesh = q
		var pm := StandardMaterial3D.new()
		pm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		pm.albedo_color = Color(0.9, 0.95, 1.0) if on else Color(0.9, 0.1, 0.06)
		pn.material_override = pm
		pn.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		ol.add_child(pn)
		pn.position = Vector3(0, 0.33, 0)
		pn.rotation_degrees = Vector3(90, 0, 0)
		_lamps.append(ol)


## A downed friend gets a red bobbing marker you can see through walls (no text).
var _marks := {}


func _down_marks(ps: Dictionary) -> void:
	if not is_inside_tree():
		return
	for pid in _marks.keys():
		var o: Array = ps.get(pid, [])
		if o.is_empty() or int(o[3]) != DOWN or not game.players_by_peer.has(pid):
			if is_instance_valid(_marks[pid]):
				(_marks[pid] as Node3D).queue_free()
			_marks.erase(pid)
	for pid in ps:
		var o2: Array = ps[pid]
		if int(o2[3]) == DOWN and not _marks.has(pid) and pid != _my_id():
			var mi := MeshInstance3D.new()
			var sm := SphereMesh.new()
			sm.radius = 0.22
			sm.height = 0.44
			mi.mesh = sm
			var m := StandardMaterial3D.new()
			m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
			m.albedo_color = Color(1.0, 0.15, 0.1)
			m.no_depth_test = true
			m.render_priority = 10
			mi.material_override = m
			add_child(mi)
			_marks[pid] = mi


func _marks_tick() -> void:
	var t := Time.get_ticks_msec() * 0.004
	for pid in _marks:
		var q = game.players_by_peer.get(pid)
		var n = _marks[pid]
		if q != null and is_instance_valid(n):
			(n as Node3D).global_position = Interp.drawn_pos(q) + Vector3.UP * (1.6 + 0.15 * sin(t))


## Snacks you can see: small food props riding on each player's shoulders (client only).
var _worn := {}   # pid -> {perk: node}


func _perk_wear(ps: Dictionary) -> void:
	for pid in ps:
		var p = game.players_by_peer.get(pid)
		if p == null:
			continue
		var pks: Array = _perk_list(ps[pid][5])
		var have: Dictionary = _worn.get(pid, {})
		for k in have.keys():
			if not pks.has(k) or not is_instance_valid(have[k]):
				if is_instance_valid(have[k]):
					(have[k] as Node3D).queue_free()
				have.erase(k)
		var slot := 0
		for k in pks:
			if not have.has(k):
				var holder := Node3D.new()
				p.add_child(holder)
				var info: Dictionary = PERK_INFO.get(k, {})
				var m: Node3D = null
				if str(info.get("model", "")) != "":
					m = Models.place(holder, str(info.model), Vector3.ZERO, Vector3(0.22, 0, 0), 0.0)
				if m == null:   # (a bottle, a pill jar or an injector in the perk's colour)
					var col: Color = Floor.PERK_COL.get(k, Color(0.6, 0.6, 0.6))
					match str(info.get("look", "bottle")):
						"pills":
							Build.cyl(holder, 0.055, 0.12, Vector3(0, 0.06, 0), col, Vector3.ZERO, false)
							Build.cyl(holder, 0.06, 0.03, Vector3(0, 0.135, 0), Color(0.95, 0.95, 0.92), Vector3.ZERO, false)
						"shot":
							Build.cyl(holder, 0.02, 0.16, Vector3(0, 0.08, 0), col, Vector3.ZERO, false)
							Build.cyl(holder, 0.004, 0.06, Vector3(0, 0.19, 0), Color(0.8, 0.82, 0.85), Vector3.ZERO, false)
						_:
							Build.cyl(holder, 0.045, 0.14, Vector3(0, 0.07, 0), col.darkened(0.35), Vector3.ZERO, false)
							Build.cyl(holder, 0.016, 0.07, Vector3(0, 0.175, 0), col.darkened(0.35), Vector3.ZERO, false)
							Build.box(holder, Vector3(0.07, 0.05, 0.005), Vector3(0, 0.07, 0.045), col.lightened(0.3), Vector3.ZERO, false)
				have[k] = holder
			# (adult re-theme: small bottles / jars / injectors on the belt and the back, not snacks on the shoulders)
			var off: Vector3 = [Vector3(0.24, -0.05, 0.06), Vector3(-0.24, -0.05, 0.06), Vector3(0.1, 0.25, 0.2), Vector3(-0.1, 0.25, 0.2)][mini(slot, 3)]
			(have[k] as Node3D).position = off
			(have[k] as Node3D).scale = Vector3.ONE * 0.7
			slot += 1
		_worn[pid] = have


func _my_id() -> int:
	return Net.my_id() if multiplayer.has_multiplayer_peer() else 1


func _me() -> Array:
	return (_cl.get("p", {}) as Dictionary).get(_my_id(), [])


@rpc("authority", "call_remote", "reliable")
func _c_earn(n: int) -> void:
	_pop_amount += n
	_pop_t = 0.8
	_pop_merge = 0.5


@rpc("authority", "call_remote", "unreliable")
func _c_shot(from: Vector3, to: Vector3, vis: int) -> void:
	if Net.dedicated or not is_inside_tree():
		return
	_gf_echo_check(from)
	if _headless:
		return
	_shot_vis(from, to, vis)


## A tracer from `from` to `to` (vis: 0 a bullet tracer, 2 THE MELTDOWN's green bolt, 3 a rocket) with a muzzle
## flash at `from` (flash = false: none). Returns the tracer node.
func _shot_vis(from: Vector3, to: Vector3, vis: int, flash := true) -> Node3D:
	var mi := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = [Vector3(0.025, 0.025, 1.1), Vector3(0.25, 0.25, 0.25), Vector3(0.22, 0.22, 0.22), Vector3(0.12, 0.12, 0.7)][clampi(vis, 0, 3)]
	mi.mesh = bm
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.albedo_color = [Color(1.0, 0.85, 0.45), Color(1, 0.6, 0.3), Color(0.45, 1.0, 0.35), Color(0.25, 0.27, 0.25)][clampi(vis, 0, 3)]
	mi.material_override = m
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(mi)
	mi.global_position = from
	if from.distance_to(to) > 0.05:
		mi.look_at(to, Vector3.UP)
	if flash:
		_flash(from, Color(1.0, 0.75, 0.35) if vis != 2 else Color(0.5, 1.0, 0.4), 0.35 if vis == 0 else 0.6)
	var t := maxf(0.04, from.distance_to(to) / (90.0 if vis == 0 else (22.0 if vis == 3 else 45.0)))
	var tw := mi.create_tween()
	tw.tween_property(mi, "global_position", to, t)
	tw.tween_callback(func():
		Fx.spawn(self, "poof", to, 0.1 if vis == 0 else 0.3)
		mi.queue_free())
	return mi


## Client: a muzzle flash (a short-lived light and a bright blob) at `at`.
var _flashes := 0
func _flash(at: Vector3, col: Color, size: float) -> void:
	if _flashes > 6:
		return
	_flashes += 1
	var f := MeshInstance3D.new()
	var sm := SphereMesh.new()
	sm.radius = size * 0.35
	sm.height = size * 0.7
	f.mesh = sm
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.albedo_color = col
	f.material_override = m
	f.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(f)
	f.global_position = at
	var l := OmniLight3D.new()
	l.light_color = col
	l.light_energy = 2.5
	l.omni_range = 4.0
	f.add_child(l)
	var tw := f.create_tween()
	tw.tween_interval(0.05)
	tw.tween_callback(func():
		_flashes -= 1
		f.queue_free())


@rpc("authority", "call_remote", "unreliable")
func _c_spray(pos: Vector3, dir: Vector3, vis: int) -> void:
	if Net.dedicated or not is_inside_tree():
		return
	var col: Color = [Color(1, 1, 1, 0.8), Color(0.95, 0.95, 1.0, 0.5), Color(0.8, 0.5, 0.25, 0.8), Color(1.0, 0.75, 0.25, 1.0)][clampi(vis, 0, 3)]
	var cols := [[0.0, col], [1.0, Color(col, 0.0)]]
	if vis == 3:   # the FLAMETHROWER: yellow fire going orange, then smoke
		cols = [[0.0, Color(1.0, 0.85, 0.35, 1.0)], [0.35, Color(1.0, 0.4, 0.1, 0.9)], [1.0, Color(0.15, 0.13, 0.12, 0.0)]]
		_flash(pos + dir * 1.5, Color(1.0, 0.55, 0.2), 0.4)
	var p := Fx.emitter({"one_shot": true, "burst": 0.9, "life": 0.6, "sphere": 0.1, "spread": 16.0, "grav": Vector3(0, -1.5 if vis != 3 else 1.5, 0),
		"damp": 2.0, "amount": 10 if vis != 3 else 16, "vel": [6.0, 9.0], "scale": [0.3, 0.6] if vis != 3 else [0.4, 0.9], "dir": dir, "colors": cols})
	add_child(p)
	p.global_position = pos
	p.emitting = true
	p.finished.connect(p.queue_free)
	if vis == 3:
		Audio.at("dl_flame", pos, 0.6, 1.0)
	else:
		Audio.at("steam", pos, 0.35, 1.4)


var _box_ns := {}   # spot -> {"n": the present, "gun": the rising model holder, "cur": model shown, "st", "t"}
const GunLook = preload("res://games/deadline/gunlook.gd")


## Client: a present at every spot that has a box (the real one; every spot in a BUDGET SURPLUS).
func _box_vis() -> void:
	if not is_inside_tree():
		return
	var spots := _cl_box_spots()
	for sp in _box_ns.keys():
		if not spots.has(sp):
			(_box_ns[sp].n as Node3D).queue_free()
			_box_ns.erase(sp)
	var real := int((_cl.get("bx", [0]) as Array)[0])
	for sp in spots:
		var bx := _cl_box(sp)
		if not _box_ns.has(sp):
			_box_ns[sp] = _box_node(sp, sp != real)
		var e: Dictionary = _box_ns[sp]
		var st := str(bx[1])
		if st != str(e.st) or absf(float(e.t) - float(bx[4])) > 0.6:
			e.t = float(bx[4])   # (the box's clock, run on locally between packets)
		e.st = st
		e.item = str(bx[2])


func _box_node(spot: int, sale_box: bool) -> Dictionary:
	var n := Node3D.new()
	add_child(n)
	var b: Array = Floor.BOX_SPOTS[spot]
	n.position = Vector3(b[1], 0, b[2])
	# (adult re-theme) the BLACK BUDGET crate: a black military weapons crate, steel corners, a stencilled lid
	Build.box(n, Vector3(0.9, 0.86, 0.9), Vector3(0, 0.43, 0), Color(0.09, 0.1, 0.09), Vector3.ZERO, false)
	for sx in [-0.44, 0.44]:
		for sz in [-0.44, 0.44]:
			Build.box(n, Vector3(0.06, 0.88, 0.06), Vector3(sx, 0.44, sz), Color(0.45, 0.46, 0.48), Vector3.ZERO, false)
	Build.box(n, Vector3(0.95, 0.08, 0.95), Vector3(0, 0.9, 0), Color(0.16, 0.17, 0.15), Vector3.ZERO, false)   # the lid
	Build.box(n, Vector3(0.92, 0.07, 0.02), Vector3(0, 0.75, 0.455), Color(0.9, 0.7, 0.1), Vector3.ZERO, false)   # a hazard band
	var beam := MeshInstance3D.new()
	var cm := CylinderMesh.new()
	cm.top_radius = 0.5
	cm.bottom_radius = 0.6
	cm.height = 6.0
	beam.mesh = cm
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.albedo_color = Color(0.4, 1.0, 0.45, 0.14) if sale_box else Color(1.0, 0.9, 0.5, 0.12)   # (BUDGET SURPLUS: green)
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	beam.material_override = m
	beam.position.y = 3.0
	n.add_child(beam)
	var gun := Node3D.new()
	gun.position.y = 0.9
	n.add_child(gun)
	return {"n": n, "gun": gun, "cur": "", "st": "", "t": 0.0, "item": ""}


## Client, every frame: CoD's box roll. The lid opens and guns cycle as they rise, fast then slower, landing
## on the roll; the offered gun floats and turns, and sinks back into the box as its 14 s run out.
func _box_anim(dt: float) -> void:
	for sp in _box_ns:
		var e: Dictionary = _box_ns[sp]
		e.t = float(e.t) + dt
		var gun: Node3D = e.gun
		var want := ""
		var t := float(e.t)
		match str(e.st):
			"spin":
				var f := clampf(t / 4.0, 0.0, 1.0)
				gun.position.y = 0.95 + 0.7 * sqrt(f)
				if t >= 3.5 and str(e.item) != "":
					want = str(e.item)
				else:
					var step := 0.07 + 0.25 * f * f   # the cycle slows down near the end
					var k := int(t / step) if step > 0.0 else 0
					want = str(ROLLS[(k * 7 + int(sp)) % ROLLS.size()][0])
			"offer":
				want = str(e.item)
				gun.position.y = 1.65 - 0.65 * clampf((t - 8.0) / 6.0, 0.0, 1.0) + sin(t * 2.5) * 0.04
		gun.rotation.y += dt * (9.0 if str(e.st) == "spin" else 1.5)
		if want != str(e.cur):
			for c in gun.get_children():
				c.queue_free()
			e.cur = want
			if want != "":
				gun.add_child(GunLook.make(want))


var _cp_n: Node3D = null       # THE BIG COPIER's look: a scan light under the lid, the COPY in the tray
var _cp_scan: MeshInstance3D = null
var _cp_gun := ""


## Client, every frame: while it copies a green light sweeps under the lid (red and stuttering when jammed);
## when it's done the COPY rises glowing out of the tray and turns until someone takes it.
func _copier_anim(dt: float) -> void:
	var cp: Array = _cl.get("cp", [])
	if cp.is_empty() or not is_inside_tree():
		return
	if _cp_n == null:
		_cp_n = Node3D.new()
		add_child(_cp_n)
		_cp_n.position = Vector3(Floor.COPIER.x, 0, -16.0)
		_cp_scan = MeshInstance3D.new()
		var bm := BoxMesh.new()
		bm.size = Vector3(0.12, 0.03, 1.1)
		_cp_scan.mesh = bm
		var m := StandardMaterial3D.new()
		m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		m.albedo_color = Color(0.4, 1.0, 0.5)
		_cp_scan.material_override = m
		_cp_scan.position = Vector3(0, 1.515, 0)
		_cp_n.add_child(_cp_scan)
	var st := str(cp[0])
	var t := Time.get_ticks_msec() * 0.001
	_cp_scan.visible = st in ["copy", "jam"]
	if _cp_scan.visible:
		var m2 := _cp_scan.material_override as StandardMaterial3D
		if st == "jam":
			m2.albedo_color = Color(1.0, 0.15, 0.1) if fmod(t, 0.3) < 0.15 else Color(0.3, 0.05, 0.05)
			_cp_scan.position.x = -0.35
		else:
			m2.albedo_color = Color(0.4, 1.0, 0.5)
			_cp_scan.position.x = sin(t * 4.0) * 0.6
	var want := str(cp[4]) if st == "ready" and cp.size() > 4 else ""
	if want != _cp_gun:
		_cp_gun = want
		for c in _cp_n.get_children():
			if c != _cp_scan:
				c.queue_free()
		if want != "":
			var g := GunLook.make(want, true)
			g.position = Vector3(0, 1.1, 1.25)
			_cp_n.add_child(g)
			var gl := OmniLight3D.new()   # (the COPY glows gold, like a fresh Pack-a-Punch)
			gl.light_color = Color(1.0, 0.8, 0.3)
			gl.light_energy = 1.6
			gl.omni_range = 2.5
			g.add_child(gl)
	if _cp_gun != "":
		for c in _cp_n.get_children():
			if c != _cp_scan and c is Node3D:
				var rise := clampf(float(cp[2]) / 1.0, 0.0, 1.0)
				(c as Node3D).position.y = 0.95 + 0.35 * rise + sin(t * 2.0) * 0.03
				(c as Node3D).rotation.y += dt * 1.8


func _cl_name(pid: int) -> String:
	var o: Array = (_cl.get("p", {}) as Dictionary).get(pid, [])
	var q = game.players_by_peer.get(pid)
	return str(q.pname) if q != null else ("someone" if o.is_empty() else "someone")


var _ring: Node3D = null


func _egg_vis(e: Array) -> void:
	if e.size() < 4 or not is_inside_tree():
		return
	var on: bool = bool(e[1]) and not bool(e[3])
	if on and _ring == null:
		_ring = Node3D.new()
		add_child(_ring)
		_ring.position = Vector3(UPLOAD.x, 0.02, UPLOAD.y)
		var mi := MeshInstance3D.new()
		var tm := TorusMesh.new()
		tm.inner_radius = 2.0
		tm.outer_radius = 2.2
		mi.mesh = tm
		var m := StandardMaterial3D.new()
		m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		m.albedo_color = Color(0.3, 0.9, 1.0)
		mi.material_override = m
		_ring.add_child(mi)
		Build.label(_ring, "DATA UPLOAD", Vector3(0, 2.2, 0), 40, Color(0.5, 0.95, 1.0))
	elif not on and _ring != null:
		_ring.queue_free()
		_ring = null


var _drop_ns: Array = []


func _drop_vis(dr: Array) -> void:
	if not is_inside_tree():
		return
	var sig := str(dr)
	if sig == str(get_meta("drop_sig", "")):
		return
	set_meta("drop_sig", sig)
	for n in _drop_ns:
		if is_instance_valid(n):
			n.queue_free()
	_drop_ns.clear()
	for d in dr:
		var h := Node3D.new()
		add_child(h)
		h.position = Vector3(float(d[1]), 0.6, float(d[2]))
		var info: Array = DROPS[int(d[0])] if int(d[0]) < DROPS.size() else ["KEYCARD", "", ""]
		if int(d[0]) >= DROPS.size():
			Build.box(h, Vector3(0.3, 0.02, 0.2), Vector3.ZERO, Color(0.3, 0.9, 1.0), Vector3.ZERO, false)
		elif str(info[1]) == "" or Models.place(h, str(info[1]), Vector3.ZERO, Vector3(0.5, 0, 0)) == null:
			match str(info[0]):
				"HAZARD PAY":   # banded stacks of cash
					for k in 3:
						Build.box(h, Vector3(0.36, 0.08, 0.17), Vector3(0, k * 0.085, 0), Color(0.35, 0.6, 0.3), Vector3(0, k * 20.0, 0), false)
						Build.box(h, Vector3(0.06, 0.085, 0.175), Vector3(0, k * 0.085, 0), Color(0.9, 0.85, 0.7), Vector3(0, k * 20.0, 0), false)
				"KILL ORDER":   # a skull
					Build.cyl(h, 0.16, 0.24, Vector3(0, 0.12, 0), Color(0.92, 0.9, 0.84), Vector3.ZERO, false)
					Build.box(h, Vector3(0.18, 0.1, 0.14), Vector3(0, -0.02, 0.03), Color(0.92, 0.9, 0.84), Vector3.ZERO, false)
					for ex in [-0.06, 0.06]:
						Build.box(h, Vector3(0.06, 0.05, 0.02), Vector3(ex, 0.12, 0.165), Color(0.05, 0.05, 0.05), Vector3.ZERO, false)
				"AIRSTRIKE":    # a bomb
					Build.cyl(h, 0.1, 0.42, Vector3.ZERO, Color(0.25, 0.3, 0.2), Vector3(0, 0, 90), false)
					Build.box(h, Vector3(0.04, 0.22, 0.22), Vector3(-0.24, 0, 0), Color(0.2, 0.24, 0.16), Vector3.ZERO, false)
					Build.box(h, Vector3(0.05, 0.03, 0.21), Vector3(0.1, 0, 0), Color(0.9, 0.75, 0.1), Vector3.ZERO, false)
				_:
					Build.box(h, Vector3(0.4, 0.02, 0.55), Vector3.ZERO, Color(0.8, 0.8, 0.8), Vector3.ZERO, false)
		if int(d[0]) < DROPS.size():
			# what it is and does, floating over it (CoD's power-ups are learnt by heart; ours say it)
			var dl := Build.label(self, "%s\n%s" % [info[0], info[2]], h.position + Vector3(0, 0.75, 0), 34, Color(0.75, 1.0, 0.6))
			dl.pixel_size = 0.006
			dl.outline_size = 10
			dl.no_depth_test = false
			_drop_ns.append(dl)
		var glow := OmniLight3D.new()
		glow.light_color = Color(0.6, 1.0, 0.5)
		glow.omni_range = 3.0
		glow.light_energy = 1.5
		h.add_child(glow)
		h.set_meta("blink", d.size() > 3 and int(d[3]) == 1)
		_drop_ns.append(h)


## Power-ups spin and bob; in their last seconds they blink (CoD).
func _drops_anim() -> void:
	var ms := Time.get_ticks_msec()
	for n in _drop_ns:
		if not is_instance_valid(n) or n is Label3D:
			continue
		var h := n as Node3D
		h.rotation.y = ms * 0.002
		h.position.y = 0.6 + 0.12 * sin(ms * 0.004)
		h.visible = not bool(h.get_meta("blink", false)) or (ms / 150) % 2 == 0


var _rain: GPUParticles3D = null
var _fish: GPUParticles3D = null


func _trap_vis(tr: Array, wet_on: bool) -> void:
	if not is_inside_tree() or tr.size() < 3:
		return
	var sprink := wet_on
	if sprink and _rain == null:
		_rain = Fx.emitter({"amount": 260, "life": 0.9, "box": Vector3(22, 0.2, 6), "dir": Vector3.DOWN, "spread": 5.0,
			"vel": [5.0, 7.0], "scale": [0.05, 0.1], "grav": Vector3(0, -9.8, 0), "colors": [[0.0, Color(0.6, 0.8, 1.0, 0.7)], [1.0, Color(0.6, 0.8, 1.0, 0.2)]]})
		add_child(_rain)
		_rain.position = Vector3(0, 2.9, -1)
		_rain.emitting = true
	elif not sprink and _rain != null:
		_rain.queue_free()
		_rain = null
	var fish := str(tr[1][0]) == "on"
	if fish and _fish == null:
		var t: Array = Floor.TRAPS[1]
		_fish = Fx.emitter({"amount": 40, "life": 1.6, "sphere": 2.0, "spread": 180.0, "vel": [0.2, 0.6], "scale": [0.8, 1.6],
			"grav": Vector3(0, 0.2, 0), "colors": [[0.0, Color(0.55, 0.75, 0.2, 0.45)], [1.0, Color(0.5, 0.6, 0.2, 0.0)]]})
		add_child(_fish)
		_fish.position = Vector3(t[4], 0.8, t[5])
		_fish.emitting = true
	elif not fish and _fish != null:
		_fish.queue_free()
		_fish = null
	var sh = nodes.get("shaft")
	if sh != null and is_instance_valid(sh):
		(sh as Node3D).visible = str(tr[2][0]) != "on"


@rpc("authority", "call_remote", "unreliable")
func _c_laser(from: Vector3, to: Vector3) -> void:
	if Net.dedicated or not is_inside_tree():
		return
	var mi := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = Vector3(0.02, 0.02, maxf(0.05, from.distance_to(to)))
	mi.mesh = bm
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.albedo_color = Color(1, 0.1, 0.1)
	mi.material_override = m
	add_child(mi)
	mi.global_position = (from + to) * 0.5
	if from.distance_to(to) > 0.05:
		mi.look_at(to, Vector3.UP)
	var dot := MeshInstance3D.new()
	var sm := SphereMesh.new()
	sm.radius = 0.08
	sm.height = 0.16
	dot.mesh = sm
	dot.material_override = m
	add_child(dot)
	dot.global_position = to + Vector3.UP * 0.03
	get_tree().create_timer(0.22).timeout.connect(func():
		mi.queue_free()
		dot.queue_free())


var _cl_fax := {}


@rpc("authority", "call_remote", "reliable")
func _c_fax(id: int, owner_eid: int, dir: Vector3, t: float) -> void:
	if Net.dedicated or not is_inside_tree():
		return
	var h := Node3D.new()
	h.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_ON   # moved per tick off its owner: drawn between ticks like the owner
	add_child(h)
	Build.box(h, Vector3(0.5, 0.25, 0.4), Vector3.ZERO, Color(0.85, 0.85, 0.82), Vector3.ZERO, false)
	Build.box(h, Vector3(0.4, 0.04, 0.3), Vector3(0, 0.15, 0), Color(0.2, 0.2, 0.22), Vector3.ZERO, false)
	var o = game.entities.get(owner_eid)
	if o != null and is_instance_valid(o):
		h.global_position = o.global_position + Vector3(0, 0.4, 0) + dir * 0.6
	h.reset_physics_interpolation()   # don't fly in from the origin on the first frame
	_cl_fax[id] = [h, owner_eid, dir, 0.0, t]


var _cl_nades := {}


@rpc("authority", "call_remote", "reliable")
func _c_nade(id: int, pos: Vector3, vel: Vector3, kind: String) -> void:
	if Net.dedicated or not is_inside_tree():
		return
	var mi: Node3D = null
	if kind == "cake":
		mi = Models.place(self, "food/cake-birthday", Vector3.ZERO, Vector3(0.45, 0, 0))
	if mi == null:
		var m := MeshInstance3D.new()
		var bm := BoxMesh.new()
		bm.size = Vector3(0.3, 0.18, 0.18)
		m.mesh = bm
		m.material_override = Build.mat(Color(0.08, 0.08, 0.1) if kind == "toner" else Color(1, 0.85, 0.9))
		add_child(m)
		mi = m
	mi.global_position = pos
	_cl_nades[id] = [mi, vel]


@rpc("authority", "call_remote", "reliable")
func _c_boom(id: int, pos: Vector3, kind: String) -> void:
	if Net.dedicated or not is_inside_tree():
		return
	var e: Array = _cl_nades.get(id, [])
	if not e.is_empty():
		if is_instance_valid(e[0]):
			(e[0] as Node3D).queue_free()
		_cl_nades.erase(id)
	match kind:
		"toner", "rocket":   # a frag grenade / a rocket: fire, smoke and a real bang
			var big := kind == "rocket"
			Fx.spawn(self, "boom", pos, 1.1 if big else 0.8)
			_puff(pos, Color(1.0, 0.55, 0.15, 0.95), 18, 4.0)
			_puff(pos, Color(0.12, 0.12, 0.12, 0.9), 34 if big else 26, 3.0)
			_flash(pos, Color(1.0, 0.6, 0.25), 2.0 if big else 1.4)
			Audio.at("dl_explosion", pos, 1.3 if big else 1.0, 0.9 if big else 1.0)
		"stink":   # SHOCKWAVE SCHNAPPS
			_puff(pos, Color(0.75, 0.72, 0.65, 0.7), 30, 4.5)
			Audio.at("impact_heavy", pos, 1.0, 0.8)
		"cake":    # the BEEPER DECOY's charge goes off
			Fx.spawn(self, "boom", pos, 0.9)
			_puff(pos, Color(1.0, 0.5, 0.15, 0.95), 30, 4.0)
			_puff(pos, Color(0.1, 0.1, 0.1, 0.9), 24, 2.5)
			Audio.at("dl_explosion", pos, 1.2, 0.95)
		"coffee":  # THE MELTDOWN: a green plasma splash
			_puff(pos, Color(0.45, 1.0, 0.3, 0.9), 26, 3.5)
			_flash(pos, Color(0.5, 1.0, 0.4), 1.2)
			Audio.at("ltw_zap", pos, 0.9, 0.7)
		"paper":   # THE AUGMENTOR's sparks
			_puff(pos, Color(1.0, 0.9, 0.5, 1.0), 40, 5.0)
			Audio.at("impact", pos, 1.0, 1.4)
		"stomp":
			_puff(pos, Color(0.6, 0.55, 0.5, 0.8), 40, 7.0)
			Audio.at("impact_heavy", pos, 1.5, 0.6)
		"reply":   # a BLOATER bursts
			_puff(pos, Color(0.4, 0.55, 0.15, 0.95), 40, 6.0)
			_puff(pos, Color(0.45, 0.05, 0.04, 0.95), 26, 5.0)
			Audio.at("splat", pos, 1.3, 0.7)
		_:
			Fx.spawn(self, "boom", pos, 0.6)


# ------------------------------------------------------------------ client: rebuilding a window

var _ghosts := {}        # window -> [ghost plank per board] (glowing outlines of the missing boards)
var _ghost_mat: StandardMaterial3D = null
var _ghost_w := -1       # the window I'm at now (ghosts shown)
var _board_anim: Array = []   # [plank, from xform, to xform, t]
var board_fx := 0        # (labs) boards this client saw go back
var _nudge := 0.0


## One board back (everyone): the hammer, the plank swinging up from the floor and snapping into place, a
## puff of dust, +$10 rising off the window (when it paid), and a small kick for the one hammering it.
@rpc("authority", "call_remote", "reliable")
func _c_board(w: int, k: int, pid: int, pay: int) -> void:
	if Net.dedicated or not is_inside_tree():
		return
	board_fx += 1
	var planks: Array = nodes.get("boards", [])
	var g := Floor.window_geo(w)
	var c: Vector2 = g[0]
	var inn := Vector3(-(g[1] as Vector2).x, 0, -(g[1] as Vector2).y)
	var at := Vector3(c.x, 0.55 + k * 0.33, c.y) + inn * 0.2
	Audio.at("dl_hammer", at, 0.9, randf_range(0.92, 1.08))
	if w < planks.size() and k < (planks[w] as Array).size():
		var pn: Node3D = planks[w][k]
		pn.visible = true
		var to := pn.transform
		var from := to
		from.origin = to.origin + inn * 0.9 + Vector3(0, -0.5, 0)
		from.basis = to.basis * Basis(Vector3.UP, 0.9)
		pn.transform = from
		_board_anim.append([pn, from, to, 0.0])
	_puff(at + inn * 0.05 - Vector3(0, 0.3, 0), Color(0.72, 0.66, 0.55, 0.5), 6, 0.8, 0.12)
	if pay > 0:
		var l := Build.label(self, "+$%d" % pay, at + inn * 0.3 + Vector3(0, 0.25, 0), 36, Color(1.0, 0.9, 0.35), true)
		l.pixel_size = 0.006
		l.outline_size = 10
		var tw := l.create_tween()
		tw.set_parallel(true)
		tw.tween_property(l, "position:y", l.position.y + 0.7, 0.9).set_ease(Tween.EASE_OUT)
		tw.tween_property(l, "modulate:a", 0.0, 0.9).set_delay(0.3)
		tw.chain().tween_callback(l.queue_free)
	if pid == _my_id():
		_nudge = 0.12


## The elevator, in the world (owner 2026-12-06: "The elevator part isn't clear, what do we do for that"):
## a floor indicator over the doors (Reception side): amber "ARRIVES 5:00 PM" while it's away, green "OPEN ·
## LEAVES 0:45" with who's in the car while it waits, red "CLOSING 0:08" at the end; two lamps (green open, red
## away); the car's floor glows green while it's open (stand here); CLOCK OUT inside sends it down early.
var _el_n: Node3D = null
var _el_label: Label3D = null
var _el_lamps: Array = []
var _el_floor: MeshInstance3D = null
var el_text := ""        # (labs, screenshots) what the panel says


func _elevator_vis() -> void:
	if not is_inside_tree():
		return
	if _el_n == null:
		_el_n = Node3D.new()
		add_child(_el_n)
		var face := Vector3(0, 0, Floor.CAB_LO.y - 0.42)   # (out on the Reception face of the wall over the doors)
		# (hung under the ceiling, between the door's top at 2.2 m and the ceiling at WALL_H)
		Build.box(_el_n, Vector3(2.4, 0.38, 0.06), face + Vector3(0, 2.4, 0), Color(0.06, 0.06, 0.07), Vector3.ZERO, false)
		_el_label = Build.label(_el_n, "", face + Vector3(0, 2.4, -0.04), 32, Color(1.0, 0.75, 0.3), false)
		_el_label.pixel_size = 0.0046
		_el_label.outline_size = 6
		_el_label.rotation_degrees.y = 180.0
		for sx in [-1.32, 1.32]:
			var lm := MeshInstance3D.new()
			var sm := SphereMesh.new()
			sm.radius = 0.09
			sm.height = 0.18
			lm.mesh = sm
			var mt := StandardMaterial3D.new()
			mt.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
			lm.material_override = mt
			lm.position = face + Vector3(sx * 1.0, 2.4, -0.05)
			_el_n.add_child(lm)
			_el_lamps.append(mt)
		_el_floor = MeshInstance3D.new()
		var pm := PlaneMesh.new()
		pm.size = Vector2(Floor.CAB_HI.x - Floor.CAB_LO.x, Floor.CAB_HI.y - Floor.CAB_LO.y)
		_el_floor.mesh = pm
		var fm := StandardMaterial3D.new()
		fm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		fm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		fm.albedo_color = Color(0.3, 1.0, 0.45, 0.3)
		_el_floor.material_override = fm
		_el_floor.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		_el_floor.position = Vector3(0, 0.03, (Floor.CAB_LO.y + Floor.CAB_HI.y) * 0.5)
		_el_n.add_child(_el_floor)
	var r := int(_cl.get("r", 0))
	var se := int(_cl.get("se", 8))
	var el := float(_cl.get("el", -1.0))
	var open := str(_cl.get("s", "")) == "elevator" and el >= 0.0
	var col := Color(1.0, 0.75, 0.3)
	if open:
		var names: Array = []
		var ps: Dictionary = _cl.get("p", {})
		for pid in ps:
			var q = game.players_by_peer.get(pid)
			if q != null and int((ps[pid] as Array)[3]) in [UP, DOWN] and in_cab(q.global_position):
				names.append(_cl_name(pid))
		var secs := ceili(el)
		var who := "IN CAR: %s" % (", ".join(PackedStringArray(names)) if not names.is_empty() else "NOBODY")
		if secs <= int(EL_WARN):
			el_text = "CLOSING  0:%02d\n%s" % [secs, who]
			col = Color(1.0, 0.3, 0.25) if fmod(Time.get_ticks_msec() * 0.001, 0.5) < 0.3 else Color(1.0, 0.6, 0.5)
		else:
			el_text = "OPEN  ·  LEAVES %d:%02d\n%s" % [secs / 60, secs % 60, who]
			col = Color(0.45, 1.0, 0.5)
	else:
		# it comes after round `se` (5 PM), then after every 2nd overtime round (_elevator_due)
		var base := maxi(1, r if str(_cl.get("s", "")) == "wave" else r + 1)
		var nxt := se if base <= se else base + (base - se) % 2
		el_text = "ELEVATOR\nARRIVES %s" % clock_text(nxt + 1)
	if _el_label.text != el_text:
		_el_label.text = el_text
	_el_label.modulate = col
	(_el_lamps[0] as StandardMaterial3D).albedo_color = Color(0.3, 1.0, 0.4) if open else Color(0.1, 0.2, 0.1)
	(_el_lamps[1] as StandardMaterial3D).albedo_color = Color(0.15, 0.05, 0.05) if open else Color(1.0, 0.25, 0.2)
	_el_floor.visible = open
	if open:
		(_el_floor.material_override as StandardMaterial3D).albedo_color.a = 0.22 + 0.12 * sin(Time.get_ticks_msec() * 0.006)


## Every frame (client): the flying planks, and the missing boards' glowing outlines at the window I'm at.
func _boards_tick(dt: float) -> void:
	for i in range(_board_anim.size() - 1, -1, -1):
		var e: Array = _board_anim[i]
		var pn: Node3D = e[0]
		e[3] = float(e[3]) + dt
		var f := clampf(float(e[3]) / 0.22, 0.0, 1.0)
		if not is_instance_valid(pn):
			_board_anim.remove_at(i)
			continue
		var ease_f := 1.0 - pow(1.0 - f, 3.0)
		pn.transform = (e[1] as Transform3D).interpolate_with(e[2], ease_f)
		if f >= 1.0:
			pn.transform = e[2]
			_board_anim.remove_at(i)
	if _nudge > 0.0 and game.rig != null:
		_nudge = maxf(0.0, _nudge - dt)
		game.rig.extra_roll = sin(_nudge * 60.0) * 0.012 * (_nudge / 0.12)
	var w := _cl_window_near()
	if w != _ghost_w:
		_show_ghosts(_ghost_w, false)
		_ghost_w = w
	if w >= 0:
		_show_ghosts(w, true)


## Client: the window I'm standing at (inside, in rebuild reach) that's missing boards, or -1 (the server's rule).
func _cl_window_near() -> int:
	var me = game.players_by_peer.get(_my_id())
	var st := _me()
	if me == null or st.is_empty() or int(st[3]) != UP:
		return -1
	var bd: Array = _cl.get("b", [])
	var p2 := Vector2(me.global_position.x, me.global_position.z)
	var best := -1
	var dist := REBUILD_R
	for w in mini(bd.size(), Floor.WINDOWS.size()):
		if int(bd[w]) >= Floor.BOARDS:
			continue
		var g := Floor.window_geo(w)
		var dd := p2.distance_to((g[0] as Vector2) - (g[1] as Vector2) * 0.6)
		if dd < dist and (p2 - (g[0] as Vector2)).dot(g[1]) < 0.3:
			dist = dd
			best = w
	return best


func _show_ghosts(w: int, on: bool) -> void:
	if w < 0:
		return
	var planks: Array = nodes.get("boards", [])
	if w >= planks.size():
		return
	if not _ghosts.has(w):
		if not on:
			return
		if _ghost_mat == null:
			_ghost_mat = StandardMaterial3D.new()
			_ghost_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
			_ghost_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
			_ghost_mat.albedo_color = Color(1.0, 0.85, 0.35, 0.2)
			_ghost_mat.no_depth_test = false
		var gs: Array = []
		for pn in planks[w]:
			var mi := MeshInstance3D.new()
			var bm := BoxMesh.new()
			bm.size = Vector3(2.19, 0.24, 0.08) if absf((Floor.window_geo(w)[2] as Vector2).x) > 0.5 else Vector3(0.08, 0.24, 2.19)
			mi.mesh = bm
			mi.material_override = _ghost_mat
			mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			(pn as Node3D).get_parent().add_child(mi)
			mi.transform = (pn as Node3D).transform
			gs.append(mi)
		_ghosts[w] = gs
	var list: Array = _ghosts[w]
	var pulse := 0.14 + 0.08 * sin(Time.get_ticks_msec() * 0.008)
	if _ghost_mat != null:
		_ghost_mat.albedo_color.a = pulse
	for k in list.size():
		var pn: Node3D = planks[w][k]
		(list[k] as MeshInstance3D).visible = on and not pn.visible


func _puff(pos: Vector3, col: Color, n: int, spd: float, sc := 1.0) -> void:
	var p := Fx.emitter({"one_shot": true, "burst": 0.95, "life": 1.3 * (0.6 + 0.4 * sc), "sphere": 0.5 * sc, "spread": 180.0, "grav": Vector3(0, 0.3, 0),
		"damp": 3.0, "amount": n, "vel": [spd * 0.5, spd], "scale": [0.6 * sc, 1.3 * sc], "colors": [[0.0, col], [1.0, Color(col, 0.0)]]})
	add_child(p)
	p.global_position = pos + Vector3.UP * 0.4
	p.emitting = true
	p.finished.connect(p.queue_free)


func _physics_process(dt: float) -> void:
	# the fax machine flies out and back (same curve as the server)
	for id in _cl_fax.keys():
		var e: Array = _cl_fax[id]
		e[3] = float(e[3]) + dt
		var o = game.entities.get(int(e[1]))
		var h: Node3D = e[0]
		if o == null or float(e[3]) >= float(e[4]) or not is_instance_valid(h):
			if is_instance_valid(h):
				h.queue_free()
			_cl_fax.erase(id)
			continue
		var f: float = float(e[3]) / float(e[4])
		h.global_position = o.global_position + Vector3(0, 0.4, 0) + (e[2] as Vector3) * (0.6 + sin(f * PI) * 9.0)
		h.rotation.y += dt * 14.0
	# client-side arcs for thrown grenades (the server sends the boom)
	for id in _cl_nades.keys():
		var e: Array = _cl_nades[id]
		var n: Node3D = e[0]
		if not is_instance_valid(n):
			_cl_nades.erase(id)
			continue
		var v: Vector3 = e[1]
		v.y -= 9.8 * dt
		var np := n.global_position + v * dt
		if np.y < 0.12:
			np.y = 0.12
			v = Vector3(v.x * 0.6, absf(v.y) * 0.3, v.z * 0.6)
		n.global_position = np
		n.rotation.x += dt * 6.0
		e[1] = v


# ================================================================== client: prompts, HUD

func prompt_for(p) -> String:
	if _cl.is_empty():
		return ""
	var me: Array = (_cl.get("p", {}) as Dictionary).get(p.peer_id, [])
	if me.is_empty():
		return ""
	var st := int(me[3])
	match st:
		DOWN:
			return "=OUT COLD %d    {grab} pistol" % ceili(float(me[4]))
		BENCH, HIRE:
			return "{grab} {slap} watch %s" % _cl_name(_watch) if _watch != 0 else ""
		OUT:
			return ""
	# a downed friend next to you (the one thing that isn't a button: you revive a person)
	for pid in (_cl.get("p", {}) as Dictionary):
		var o: Array = _cl.p[pid]
		if pid == p.peer_id or int(o[3]) != DOWN:
			continue
		var q = game.players_by_peer.get(pid)
		if q != null and q.global_position.distance_to(p.global_position) < REVIVE_R:
			return "{use} revive %d%%    {crouch} drag" % int(float(o[8]) * 100.0)
	var cp: Array = _cl.get("cp", [])
	if not cp.is_empty() and str(cp[0]) == "jam" and Vector2(p.global_position.x, p.global_position.z).distance_to(Floor.COPIER) < 2.2:
		return "{use} unjam %d/3" % int(cp[3])
	var chips: Array = []
	if _cl_window_near() >= 0 and (_wbtn == null or str(_wbtn.hover) == ""):
		chips.append("{use} rebuild")   # (hold it; the missing boards glow at the window)
	if me.size() >= 14 and int(me[7]) >= 0 and int(me[11]) > 0 and int(me[7]) < _full_mag(int(me[13][0])) and not bool(me[12]):
		chips.append("{reload} reload")
	if str(me[9]) != "":
		chips.append("{rotate|vote} swap")
	return "    ".join(PackedStringArray(chips))


# ------------------------------------------------------------------ controller (CoD layout)

const _Controls = preload("res://scripts/controls.gd")
const MELEE_BIT := 512
const ADS_BIT := 1024    # aim down sights (round 3)
const NADE_BIT := 2048   # throw a TONER grenade (round 3: its own key, not a gun slot)
var _x_eaten := false   # client: this X press went to a button or a revive, not a reload
var _lmb_eaten := false # client (keyboard): this left click pressed a world button, so it doesn't fire
var _lmb_was := false
var _cl_ads := false    # client: my ADS input, and the physics frame it was last read
var _cl_ads_f := -99

## Client: the CoD layout on both devices (round 3). Every output bit means the same on the server:
## 4 fire, ADS_BIT aim, MELEE_BIT melee, NADE_BIT grenade, 2 grab (junk, a downed friend, a pie), 64 swap,
## 128 reload, 8 use, 16 sprint.
##   keyboard + mouse          controller
##   LMB    fire (aimed at a button: presses it, no shot until let go)      RT  fire
##   RMB    aim down sights                                                  LT  aim down sights
##   LMB up close: melee (shove)                                             RB  melee / shove (never a shot)
##   V / G  throw toner ({vote}'s bit; G is an extra key)                    LB  throw toner ({sprint}'s bit)
##   C / F  grab junk, drag a downed friend ({crouch}'s bit; F extra)        B   grab ({crouch}'s bit)
##   Q      swap guns                                                        Y   swap ({vote}; not while a vote runs)
##                                                                           D-pad right: swap too (practice: Y is READY)
## In the practice warm-up {vote} (V / Y) votes back to the pre-match (scripts/prematch.gd): G throws, Q / D-pad right swap.
##   E      press / revive, R reload                                         X   press / revive / reload
##   Shift  sprint                                                           L-stick click: sprint
## The extra keys (G, F, the stick click) are Deadline-only actions made here, not in Settings > Controls.
func local_input_bits(b: int) -> int:
	_ensure_actions()
	var h = game.hud
	var voting: bool = h != null and (bool(h.get("_endvote_on")) or bool(h.get("_pregame_on")) or bool(h.get("_practice_on")))
	var vote := Input.is_action_pressed("vote") and not voting
	var grab := b & 256
	if _Controls.using_pad:
		var rt := b & 2
		var rb := b & 4
		var lt := b & (32 | 64)
		var lb := b & 16
		b &= ~(2 | 4 | 16 | 32 | 64 | 256)
		if rt:
			b |= 4
		if rb:
			b |= MELEE_BIT
		if lt:
			b |= ADS_BIT
		if lb:
			b |= NADE_BIT
		if Input.is_action_pressed("dl_sprint"):
			b |= 16
		if vote or Input.is_action_pressed("dl_swap"):
			b |= 64
		if not (b & 128):
			_x_eaten = false
		elif _x_eaten or (_wbtn != null and str(_wbtn.hover) != "") or _cl_downed_near():
			_x_eaten = true   # (until X is let go: a revive that ends under your thumb doesn't reload either)
			b &= ~128
	else:
		var lmb := b & 2
		var rmb := b & 4
		b &= ~(2 | 4 | 256)
		if lmb and not _lmb_was:
			_lmb_eaten = _wbtn != null and str(_wbtn.hover) != ""   # (a click on a button: world_buttons.gd presses it)
		_lmb_was = lmb != 0
		if lmb and not _lmb_eaten:
			b |= 4   # (a held trigger that sweeps over a button keeps firing)
		elif lmb:
			grab = 1   # (a click held on a button: the server's hold (FIX a window) reads {grab} / {use} held; v0.25.1
			           # sent nothing for a held LMB, so holding LMB on FIX did nothing and only E rebuilt)
		if rmb:
			b |= ADS_BIT
		if vote or Input.is_action_pressed("dl_nade"):
			b |= NADE_BIT
		if Input.is_action_pressed("dl_grab"):
			grab = 1
	if grab:
		b |= 2
	_cl_ads = (b & ADS_BIT) != 0
	_cl_ads_f = Engine.get_physics_frames()
	_gun_local(b)   # (game feel tier 1: my shot's flash / sound / tracer / kick on this very frame)
	return b


## The extra Deadline keys as input actions (every device, -1), made once per run: G throws, F grabs,
## the left stick click sprints. Not listed in Settings (controls.gd's list is core).
static func _ensure_actions() -> void:
	if InputMap.has_action("dl_nade"):
		return
	var mk := func(action: String, e: InputEvent) -> void:
		InputMap.add_action(action, 0.3)
		e.device = -1
		InputMap.action_add_event(action, e)
	var g := InputEventKey.new()
	g.physical_keycode = KEY_G
	mk.call("dl_nade", g)
	var f := InputEventKey.new()
	f.physical_keycode = KEY_F
	mk.call("dl_grab", f)
	var l3 := InputEventJoypadButton.new()
	l3.button_index = JOY_BUTTON_LEFT_STICK
	mk.call("dl_sprint", l3)
	var dr := InputEventJoypadButton.new()
	dr.button_index = JOY_BUTTON_DPAD_RIGHT
	mk.call("dl_swap", dr)
	var mm := InputEventMouseButton.new()
	mm.button_index = MOUSE_BUTTON_MIDDLE
	mk.call("dl_shoulder", mm)
	var r3 := InputEventJoypadButton.new()
	r3.button_index = JOY_BUTTON_RIGHT_STICK
	InputMap.action_add_event("dl_shoulder", r3)


## world_buttons.gd: on a pad only X presses a button (RT is the trigger).
func button_actions() -> Array:
	return ["use"] if _Controls.using_pad else ["grab", "use"]


## Client: is a downed coworker (player) within revive reach of me?
func _cl_downed_near() -> bool:
	var me = game.players_by_peer.get(_my_id())
	if me == null or _cl.is_empty():
		return false
	for pid in (_cl.get("p", {}) as Dictionary):
		var o: Array = _cl.p[pid]
		if pid == _my_id() or o.size() < 4 or int(o[3]) != DOWN:
			continue
		var q = game.players_by_peer.get(pid)
		if q != null and q.global_position.distance_to(me.global_position) < REVIVE_R:
			return true
	return false


## HUD (CoD-style, the owner's rule: no sentence lines): the round as a red tally in the bottom-left corner with
## the hour under it, your perk icons above it; points (yours big, the squad's small) and the gun with
## magazine / reserve bottom right; active power-ups as icons with their seconds, bottom centre. The core HUD
## only gets the elevator countdown and the CEO's bar.
func hud() -> Dictionary:
	var center := ""
	var timer := -1.0
	var bars: Array = []
	match stage:
		"wave":
			if ceo_id != 0 and crowd.z.has(ceo_id):
				var c: Dictionary = crowd.z[ceo_id]
				bars.append({"text": "PATIENT ZERO", "v": float(c.hp) / float(c.max), "c": Color(0.85, 0.2, 0.15)})
		"elevator":
			timer = elevator_t   # (the countdown is on the panel over the elevator doors now, not mid-screen)
	return {"title": "DEADLINE", "timer": timer, "lines": [], "center": center, "bars": bars}


# ------------------------------------------------------------------ own overlay (the CoD corners)

const TALLY_RED := Color(0.78, 0.06, 0.04)
var _ov: CanvasLayer = null
var _ov_money: Label = null
var _ov_weapon: Label = null
var _ov_ammo: Label = null
var _tick_w := -1          # (the last-rounds tick: the weapon and magazine last frame)
var _tick_mag := -1
var _ov_pop: Label = null
var _ov_team: Label = null
var _ov_hint: Label = null
var _ov_red: ColorRect = null
var _ov_ls: ColorRect = null
var _ov_fx: Control = null
var _ls_amt := 0.0
var _bleed := 0.0          # my bleed-out seconds left (downed), run down locally between packets
var _rev := 0.0            # my revive progress 0..1
const LAST_STAND_SHADER := """
shader_type canvas_item;
uniform sampler2D screen_tex : hint_screen_texture, filter_linear;
uniform float amount = 0.0;
uniform float pulse = 0.0;
void fragment() {
	vec3 c = texture(screen_tex, SCREEN_UV).rgb;
	float g = dot(c, vec3(0.299, 0.587, 0.114));
	vec3 d = mix(c, vec3(g), 0.8 * amount);
	d = mix(d, d * vec3(1.1, 0.6, 0.55), 0.3 * amount);
	float v = smoothstep(0.42, 0.95, length((SCREEN_UV - 0.5) * vec2(1.3, 1.0)) * 1.25);
	d = mix(d, vec3(0.35, 0.0, 0.0), v * (0.65 + 0.25 * pulse) * amount);
	COLOR = vec4(d, 1.0);
}
"""
var _ov_tally: Control = null
var _ov_round: Label = null
var _ov_clock: Label = null
var _brk_s := 0              # the break's last whole second shown (the countdown's ticks)
var _ov_perks: HBoxContainer = null
var _ov_ups: HBoxContainer = null
var _pop_amount := 0
var _pop_t := 0.0
var _pop_merge := 0.0
var _tally_r := 0
var _tally_t := 0.0          # flashes after a round change (the CoD chalk cue)
var _tally_stage := ""
var _perk_sig := ""
var _ups_sig := ""


func _build_overlay() -> void:
	_ov = CanvasLayer.new()
	_ov.layer = 5
	add_child(_ov)
	_ov_red = ColorRect.new()
	_ov_red.set_anchors_preset(Control.PRESET_FULL_RECT)
	_ov_red.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ov_red.color = Color(0.8, 0.0, 0.0, 0.0)
	_ov.add_child(_ov_red)
	# (CoD) last stand: the world drains of colour, goes red at the edges and pulses
	_ov_ls = ColorRect.new()
	_ov_ls.set_anchors_preset(Control.PRESET_FULL_RECT)
	_ov_ls.mouse_filter = Control.MOUSE_FILTER_IGNORE
	var sh := Shader.new()
	sh.code = LAST_STAND_SHADER
	var sm := ShaderMaterial.new()
	sm.shader = sh
	_ov_ls.material = sm
	_ov_ls.visible = false
	_ov.add_child(_ov_ls)
	# hit markers and the bleed-out ring, drawn round the crosshair
	_ov_fx = Control.new()
	_ov_fx.set_anchors_preset(Control.PRESET_FULL_RECT)
	_ov_fx.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ov_fx.draw.connect(_draw_fx)
	_ov.add_child(_ov_fx)
	# bottom right: points, the squad, the gun
	# (a tall box that grows UP from above the +points line: with 12 players the squad list spilled down over the
	# +points pop, the money and the ammo; 2026-12-05 PC run)
	_ov_team = _ov_corner_label(18, Color(0.85, 0.9, 0.85), true, -760, -228)
	_ov_team.vertical_alignment = VERTICAL_ALIGNMENT_BOTTOM
	_ov_team.clip_text = true
	_ov_team.grow_vertical = Control.GROW_DIRECTION_BEGIN
	_ov_money = _ov_corner_label(40, Color(0.6, 1.0, 0.55), true, -185, -135)
	_ov_weapon = _ov_corner_label(22, Color(1, 1, 1), true, -135, -105)
	_ov_ammo = _ov_corner_label(36, Color(1, 1, 1), true, -105, -60)
	# under the ammo: your TONER grenades as cartridges (CoD's grenade icons)
	_ov_nades = Control.new()
	_ov_nades.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ov_nades.set_anchors_and_offsets_preset(Control.PRESET_BOTTOM_RIGHT)
	_ov_nades.offset_left = -230
	_ov_nades.offset_right = -30
	_ov_nades.offset_top = -58
	_ov_nades.offset_bottom = -30
	_ov_nades.draw.connect(_draw_nades)
	_ov.add_child(_ov_nades)
	# bottom left: the round tally, the hour, perk icons
	_ov_tally = Control.new()
	_ov_tally.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ov_tally.set_anchors_and_offsets_preset(Control.PRESET_BOTTOM_LEFT)
	_ov_tally.offset_left = 30
	_ov_tally.offset_right = 230
	_ov_tally.offset_top = -190
	_ov_tally.offset_bottom = -95
	_ov_tally.draw.connect(_draw_tally)
	_ov.add_child(_ov_tally)
	_ov_round = _ov_corner_label(84, TALLY_RED, false, -200, -90)
	_ov_clock = _ov_corner_label(20, Color(0.95, 0.9, 0.85), false, -92, -64)
	_ov_perks = HBoxContainer.new()
	_ov_perks.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ov_perks.set_anchors_and_offsets_preset(Control.PRESET_BOTTOM_LEFT)
	_ov_perks.offset_left = 30
	_ov_perks.offset_right = 330
	_ov_perks.offset_top = -244
	_ov_perks.offset_bottom = -204
	_ov_perks.add_theme_constant_override("separation", 6)
	_ov.add_child(_ov_perks)
	# bottom centre: power-ups
	_ov_ups = HBoxContainer.new()
	_ov_ups.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ov_ups.set_anchors_and_offsets_preset(Control.PRESET_CENTER_BOTTOM)
	_ov_ups.offset_left = -200
	_ov_ups.offset_right = 200
	_ov_ups.offset_top = -205
	_ov_ups.offset_bottom = -120   # (above the key chips)
	_ov_ups.alignment = BoxContainer.ALIGNMENT_CENTER
	_ov_ups.add_theme_constant_override("separation", 10)
	_ov.add_child(_ov_ups)
	# near the crosshair: +$ and a one-word gun hint (RELOAD / NO AMMO)
	# (CoD: the +points float up beside your score)
	_ov_pop = _ov_corner_label(28, Color(1.0, 0.9, 0.35), true, -222, -188)
	_ov_hint = _ov_label(22, Color(1.0, 0.85, 0.3))
	_ov_hint.set_anchors_and_offsets_preset(Control.PRESET_CENTER)
	_ov_hint.offset_left = -150
	_ov_hint.offset_right = 150
	_ov_hint.offset_top = 40
	_ov_hint.offset_bottom = 70
	_ov_hint.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	preload("res://games/deadline/minimap.gd").attach(self, _ov)   # top-left radar; M: big map / hidden (minimap.gd)


func _ov_label(size: int, col: Color) -> Label:
	var l := Label.new()
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", col)
	l.add_theme_constant_override("outline_size", 10)
	l.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.9))
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ov.add_child(l)
	return l


## A label in a bottom corner (right = right-aligned in the bottom-right one), top..bottom from the screen's bottom.
func _ov_corner_label(size: int, col: Color, right: bool, top: int, bottom: int) -> Label:
	var l := _ov_label(size, col)
	l.set_anchors_and_offsets_preset(Control.PRESET_BOTTOM_RIGHT if right else Control.PRESET_BOTTOM_LEFT)
	if right:
		l.offset_left = -560
		l.offset_right = -30
		l.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	else:
		l.offset_left = 30
		l.offset_right = 400
	l.offset_top = top
	l.offset_bottom = bottom
	return l


var _ov_nades: Control = null


## Your TONER grenades: up to 4 small cartridges, right-aligned under the ammo (black with a magenta band).
func _draw_nades() -> void:
	var me := _me()
	if me.size() < 15 or Net.spectating or int(me[3]) != UP:
		return
	var n := int(me[14])
	var w := 14.0
	var h := 24.0
	for k in NADE_MAX:
		var x := _ov_nades.size.x - (k + 1) * (w + 6.0)
		var r := Rect2(x, 2, w, h)
		if k < n:
			_ov_nades.draw_rect(r.grow(2.0), Color(0, 0, 0, 0.7))
			_ov_nades.draw_rect(r, Color(0.12, 0.12, 0.14))
			_ov_nades.draw_rect(Rect2(x, 2 + h * 0.35, w, h * 0.3), Color(0.9, 0.2, 0.75))
			_ov_nades.draw_rect(Rect2(x + w * 0.3, 0, w * 0.4, 3), Color(0.5, 0.5, 0.55))
		else:
			_ov_nades.draw_rect(r, Color(1, 1, 1, 0.25), false, 1.5)


## The camera (camera_rig.gd) stays inside the room it's looking from, under its ceiling: a room's walls are
## colliders the spring arm already stops at, but the ceilings are looks only (floor.gd). Outside every room
## (the light wells, the security office): no limit.
var cam_dist_max := 3.0
func cam_bounds(focus: Vector3) -> AABB:
	var r := Floor.room_at(focus.x, focus.z)
	if r < 0:
		return AABB()
	var R: Array = Floor.ROOMS[r]
	var top := Floor.ceiling_y(r) + 0.25   # (the rig keeps 0.35 inside: the camera stops just under the ceiling)
	return AABB(Vector3(R[1], -2.0, R[3]), Vector3(float(R[2]) - float(R[1]), top + 2.0, float(R[4]) - float(R[3])))


## Client: the third-person camera. Over the right shoulder (middle mouse / R3 swaps sides), lower while
## you're down; aiming down sights (RMB / LT) pulls in closer with a tighter view and a slower look (CoD).
const ADS_ZOOM := {"12G PUMP": 0.85, "FLAMETHROWER": 0.88, "SONIC CANNON": 0.88, "CHAINSAW": 0.88, "MACHETE": 1.0,
	".50 HAND CANNON": 0.62, "MINIGUN": 0.72, "THE MELTDOWN": 0.62, "DMR-14 MARKSMAN": 0.4, "MK-40 LMG": 0.7, "ROCKET LAUNCHER": 0.7,
	"KR-45 SMG": 0.75, "P9 PISTOL": 0.75}
var _ads_was := false
var _side := 1.0          # +1 right shoulder, -1 left
var _swap_was := false
## (The Division 2 reference, owner 2026-12-05: well off the right shoulder at about head height, so the
## body sits lower-left and the crosshair is clear of it; a slightly narrower view. Low enough for the
## 2.6 m office ceilings: cam_bounds keeps the camera under them, the arm pushes in near walls.)
const SHOULDER: Vector2 = Profiles.CAM.shooter.shoulder
const SHOULDER_ADS: Vector2 = Profiles.CAM.shooter.shoulder_ads
const FOV_TRIM := -8.0          # degrees off the rig's 62
func _ads_cam(me: Array) -> void:
	var rig = game.rig
	if rig == null:
		return
	_ensure_actions()
	var sw := Input.is_action_pressed("dl_shoulder") and get_window().has_focus()
	if sw and not _swap_was:
		_side = -_side
	_swap_was = sw
	var st := int(me[3]) if me.size() >= 14 else -1
	if _watch != 0:   # (bled out: over the shoulder of the teammate I watch)
		rig.extra_fov = FOV_TRIM
		rig.zoom = 0.0
		rig.shoulder = Vector2(SHOULDER.x, SHOULDER.y)
		_ads_was = false
		return
	if me.size() < 14 or Net.spectating or not (st in [UP, DOWN, HIRE]):
		if _ads_was or rig.shoulder != Vector2.ZERO:
			rig.shoulder = Vector2.ZERO
			rig.zoom = 0.0
			rig.extra_fov = 0.0
			_ads_was = false
		return
	rig.extra_fov = FOV_TRIM
	var on: bool = _cl_ads and Engine.get_physics_frames() - _cl_ads_f < 6 and st == UP   # (no ADS in last stand)
	_ads_was = on
	# (game feel: the zoom follows the weapon class's aim-down-sights curve, weapon_feel.gd, the same one the
	# server's spread uses; its own blend is set too, so the rig doesn't ease it a second time)
	var wn: String = _WKEYS[int((me[13] as Array)[0]) % 100] if int((me[13] as Array)[0]) >= 0 else ""
	rig.zoom_fov = float(ADS_ZOOM.get(wn, 0.68))
	rig.zoom_now(float(_g.get("ads", 1.0 if on else 0.0)) if st == UP else 0.0)
	if on:
		rig.shoulder = Vector2(SHOULDER_ADS.x * _side, SHOULDER_ADS.y)
	else:
		rig.shoulder = Vector2(SHOULDER.x * _side, SHOULDER.y if st != DOWN else -0.5)


## The tally: rounds 1-5 as chalk strokes (the fifth across the four), a numeral from 6 on (that's the label).
func _draw_tally() -> void:
	if _tally_r <= 0 or _tally_r > 5:
		return
	var col := _tally_col()
	var h := 80.0
	for k in mini(_tally_r, 4):
		var x := 12.0 + k * 26.0
		var tilt := 4.0 if k % 2 == 0 else -3.0
		_ov_tally.draw_line(Vector2(x + tilt, 6), Vector2(x - tilt * 0.5, h), Color(0, 0, 0, 0.6), 13.0)
		_ov_tally.draw_line(Vector2(x + tilt, 6), Vector2(x - tilt * 0.5, h), col, 8.0)
	if _tally_r == 5:
		_ov_tally.draw_line(Vector2(0, h - 8), Vector2(110, 14), Color(0, 0, 0, 0.6), 13.0)
		_ov_tally.draw_line(Vector2(0, h - 8), Vector2(110, 14), col, 8.0)


func _tally_col() -> Color:
	if _tally_t <= 0.0:
		return TALLY_RED
	return TALLY_RED.lerp(Color(1, 1, 1), 0.5 + 0.5 * sin(_tally_t * 9.0))


func _process(dt: float) -> void:
	if Net.lab == "deadline_seed_client":
		_seed_client_tick(dt)
	elif Net.lab == "deadline_human_client":
		_hc_tick(dt)
	if not Net.dedicated:
		_takers_tick()
		if not _cl.is_empty():
			_watch_tick()
			if not _headless:
				_elevator_vis()
		if not _cl.is_empty():
			_boards_tick(dt)
	if _ov == null:
		return
	if not _marks.is_empty():
		_marks_tick()
	if not _drop_ns.is_empty():
		_drops_anim()
	if not _box_ns.is_empty():
		_box_anim(dt)
	_copier_anim(dt)
	var cn = nodes.get("ceil")
	if cn != null and is_instance_valid(cn):
		var vc := get_viewport().get_camera_3d()
		(cn as Node3D).visible = vc == null or vc.global_position.y < Floor.FARM_CEIL - 0.2
	if _hm_t > 0.0:
		_hm_t -= dt
		_ov_fx.queue_redraw()
	var hide_all: bool = OS.get_cmdline_user_args().has("--no-hud")
	_ov.visible = not hide_all
	# the round tally (everyone sees it, spectators too)
	var r := int(_cl.get("r", 0))
	if r != _tally_r:
		if _tally_r != 0 or r == 1:
			_tally_t = 3.0
		_tally_r = r
		_ov_tally.queue_redraw()
	# (CoD) the round's last kill: the number blinks white through the round-end sting, then turns into the next
	var cs := str(_cl.get("s", ""))
	if cs != _tally_stage:
		if _tally_stage == "wave" and cs in ["break", "elevator"]:
			_tally_t = 4.0
		_tally_stage = cs
	if _tally_t > 0.0:
		_tally_t -= dt
		_ov_tally.queue_redraw()
	_ov_round.text = str(r) if r > 5 else ""
	_ov_round.add_theme_color_override("font_color", _tally_col())
	# the break's countdown to the next hour, beside the clock (owner: "more time between levels with a timer");
	# a tick each of its last 5 s, the shift bell when the hour starts
	var bt := ceili(float(_cl.get("t", 0.0)))
	if cs == "break" and r >= 0 and bt > 0:
		_ov_clock.text = ("%s   " % clock_text(r) if r > 0 else "") + "NEXT 0:%02d" % bt
		_ov_clock.add_theme_color_override("font_color", Color(1.0, 0.75, 0.3) if bt <= 5 else Color(0.95, 0.9, 0.85))
		if bt != _brk_s and bt <= 5:
			Audio.ui("dl_tick", 0.7)
		_brk_s = bt
	else:
		_ov_clock.text = clock_text(r) if r > 0 else ""
		_ov_clock.add_theme_color_override("font_color", Color(0.95, 0.9, 0.85))
		if _brk_s > 0 and cs == "wave":
			Audio.ui("dl_bell", 0.9)
		_brk_s = 0
	_ups_tick()
	_held_guns(dt)
	var me := _me()
	_ads_cam(me)
	_gun_frame(dt, me)
	_ov_nades.queue_redraw()
	if me.size() < 14 or Net.spectating:
		_ov_money.text = ""
		_ov_weapon.text = ""
		_ov_ammo.text = ""
		_ov_team.text = ""
		_ov_hint.text = ""
		_ov_red.color.a = 0.0
		_ov_ls.visible = false
		_set_perk_icons([])
		return
	_ov_money.text = "%d" % int(me[0])
	var team: Array = []
	for pid in (_cl.get("p", {}) as Dictionary):
		if pid != _my_id():
			team.append("%s  %d" % [_cl_name(pid), int(_cl.p[pid][0])])
	_ov_team.text = "\n".join(PackedStringArray(team))
	var mag := int(me[7])
	var res := int(me[11])
	var st := int(me[3])
	_ov_weapon.text = str(me[6]) + ("" if str(me[9]) == "" else "   ·   " + str(me[9])) + ("" if str(me[10]) == "" else "   ·   " + str(me[10]))
	_ov_ammo.text = "" if mag < 0 else ("%d / %d" % [mag, res] if res > 0 or mag > 0 else "0 / 0")
	# low magazine: the counter pulses red (faster and redder when empty) instead of a LOW AMMO notice, and the last
	# rounds tick as they go (owner, 2026-12-05). The label keeps its place (the scoreboard sits above it).
	var low := mag > 0 and mag <= maxi(2, _full_mag(int(me[13][0])) / 5) and not bool(me[12])
	var ac := Color(1, 1, 1)
	if mag == 0:
		ac = Color(1, 1, 1).lerp(Color(1, 0.15, 0.1), 0.6 + 0.4 * sin(Time.get_ticks_msec() * 0.018))
	elif low:
		ac = Color(1, 1, 1).lerp(Color(1, 0.2, 0.12), 0.5 + 0.5 * sin(Time.get_ticks_msec() * 0.012))
	_ov_ammo.add_theme_color_override("font_color", ac)
	var wc := int(me[13][0])
	if wc == _tick_w and mag < _tick_mag and mag >= 1 and mag <= 3 and _full_mag(wc) > 3:
		Audio.ui("dl_lowammo", 0.35)
	_tick_w = wc
	_tick_mag = mag
	if st != UP or str(buttons.hover) != "":   # (down: the bleed-out ring is in the middle; aiming at a button: its name and chip are there)
		_ov_hint.text = ""
	elif bool(me[12]):
		_ov_hint.text = "RELOADING"
	elif mag == 0 and res > 0:
		_ov_hint.text = "RELOAD"
	elif mag == 0 and res == 0:
		_ov_hint.text = "NO AMMO"
	else:
		_ov_hint.text = ""
	_set_perk_icons(_perk_list(me[5]))
	var red := 0.0
	if st == DOWN:
		red = 0.28 + 0.08 * sin(Time.get_ticks_msec() * 0.006)
	elif st == UP and int(me[1]) == 1 and int(me[2]) > 1:
		red = 0.16
	if st == DOWN:
		red = 0.0   # (the last-stand shader does it)
	_ov_red.color.a = lerpf(_ov_red.color.a, red, clampf(dt * 6.0, 0.0, 1.0))
	# last stand: desaturate + red edges, and the bleed-out ring round the crosshair
	_ls_amt = move_toward(_ls_amt, 1.0 if st == DOWN else 0.0, dt * 2.5)
	_ov_ls.visible = _ls_amt > 0.01
	if _ov_ls.visible:
		var mat := _ov_ls.material as ShaderMaterial
		mat.set_shader_parameter("amount", _ls_amt)
		mat.set_shader_parameter("pulse", 0.5 + 0.5 * sin(Time.get_ticks_msec() * 0.006))
	if st == DOWN:
		var b := float(me[4])
		_bleed = b if absf(_bleed - b) > 1.0 or _bleed <= 0.0 else maxf(0.0, _bleed - dt)
		_rev = float(me[8])
		_ov_fx.queue_redraw()
	elif _bleed > 0.0:
		_bleed = 0.0
		_ov_fx.queue_redraw()
	if _pop_t > 0.0:
		_pop_t -= dt
		_pop_merge -= dt
		_ov_pop.text = "+%d" % _pop_amount if _pop_amount >= 0 else "-%d" % -_pop_amount
		_ov_pop.modulate.a = clampf(_pop_t / 0.4, 0.0, 1.0)
		if _pop_t <= 0.0:
			_pop_amount = 0
	else:
		_ov_pop.text = ""


## Client: the gun in everyone's hands (gunlook.gd's real model), held two-handed at the shoulder by
## Backyard Paintball's arm IK (scripts/modes/paintball/pb_grip.gd), pointing where the player aims (your
## own: the camera's pitch). Hidden while you're carrying junk, knocked flat, benched or clocked out.
const PbGrip = preload("res://scripts/modes/paintball/pb_grip.gd")
var _hguns := {}   # pid -> [gun node, weapon code, grip or null]


func _held_guns(dt: float) -> void:
	var ps: Dictionary = _cl.get("p", {})
	for pid in _hguns.keys():
		if not ps.has(pid) or not game.players_by_peer.has(pid) or not is_instance_valid(_hguns[pid][0]):
			if is_instance_valid(_hguns[pid][0]):
				(_hguns[pid][0] as Node3D).queue_free()
			if _hguns[pid].size() > 2 and is_instance_valid(_hguns[pid][2]):
				(_hguns[pid][2] as Node).queue_free()
			_hguns.erase(pid)
	for pid in ps:
		var p = game.players_by_peer.get(pid)
		var a: Array = ps[pid]
		if p == null or not is_instance_valid(p) or a.size() < 14:
			continue
		var code := int((a[13] as Array)[0])
		var g: Array = _hguns.get(pid, [])
		if g.is_empty() or int(g[1]) != code:
			if not g.is_empty() and is_instance_valid(g[0]):
				(g[0] as Node3D).queue_free()
			var nd := Node3D.new()
			nd.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF   # posed every frame by the grip
			p.add_child(nd)
			if code >= 0:
				var look := GunLook.make(_WKEYS[code % 100], code >= 100)
				nd.add_child(look)
				look.position = Vector3(0, 0.02, -0.1)
			nd.position = Vector3(0.3, 0.3, -0.35)
			var grip = g[2] if g.size() > 2 and is_instance_valid(g[2]) else null
			if grip == null:
				grip = _make_grip(p)
			if grip != null:
				grip.gun = nd
				grip.kind = "marker"
			g = [nd, code, grip]
			_hguns[pid] = g
		var st := int(a[3])
		var knocked: bool = (int(p.net_flags) & 2) != 0
		var carrying: bool = (int(p.net_flags) & 1) != 0
		var shown: bool = code >= 0 and st in [UP, DOWN, HIRE] and not carrying
		(g[0] as Node3D).visible = shown and (not knocked or g[2] == null)
		if g[2] != null and is_instance_valid(g[2]):
			g[2].active = shown and not knocked
			var want := 0.0
			if pid == _my_id() and game.rig != null and game.rig.cam != null:
				want = asin(clampf(-game.rig.cam.global_basis.z.y, -1.0, 1.0)) + _gf_gun_pitch()
			g[2].pitch = lerpf(float(g[2].pitch), want, clampf(dt * (30.0 if pid == _my_id() else 14.0), 0.0, 1.0))


## The two-handed hold for a character (pb_grip.gd under its skeleton); null for a body with no skeleton.
func _make_grip(p):
	var ch = p.get("_char")
	if ch == null or not is_instance_valid(ch):
		return null
	var sks: Array = (ch as Node).find_children("*", "Skeleton3D", true, false)
	if sks.is_empty():
		return null
	var grip := PbGrip.new()
	grip.name = "DlGrip"
	grip.body = p
	(sks[0] as Skeleton3D).add_child(grip)
	return grip


## The crosshair layer: CoD's hit marker (white X on a hit, red on a kill, gold on a headshot kill) and, while
## you're down, the bleed-out ring (red, running out) with the revive progress (white) inside it.
func _draw_fx() -> void:
	var c := _ov_fx.size * 0.5
	# (the hit marker moved to scripts/feel/hitmarker.gd: predicted on the shot, confirmed by _c_mark)
	if _bleed > 0.0:
		var at := c
		var f := clampf(_bleed / BLEED_T, 0.0, 1.0)
		_ov_fx.draw_arc(at, 30.0, 0.0, TAU, 48, Color(0, 0, 0, 0.55), 9.0, true)
		_ov_fx.draw_arc(at, 30.0, -PI * 0.5, -PI * 0.5 + TAU * f, 48, Color(0.95, 0.15, 0.1), 6.0, true)
		if _rev > 0.0:
			_ov_fx.draw_arc(at, 20.0, -PI * 0.5, -PI * 0.5 + TAU * clampf(_rev, 0.0, 1.0), 40, Color(1, 1, 1), 5.0, true)
		# a first-aid cross in the middle
		_ov_fx.draw_rect(Rect2(at - Vector2(3, 9), Vector2(6, 18)), Color(1, 1, 1, 0.9))
		_ov_fx.draw_rect(Rect2(at - Vector2(9, 3), Vector2(18, 6)), Color(1, 1, 1, 0.9))


# ------------------------------------------------------------------ the gun in my hands (game feel, client)

## Client: tier-1 local feedback (docs/designs/game_feel_guide.md). On the physics frame my trigger press is
## read (local_input_bits: the same frame that input goes out), this client plays the muzzle flash, the shot,
## the tracer from the muzzle to what the crosshair is on, the recoil kick (weapon_feel.gd patterns) and the
## crosshair's jump, and a predicted hit marker if its own ray meets a coworker it draws; reloads and swaps
## start their sound and the gun's dip at once. It runs the server's gun timers itself (cooldown, magazine,
## staged reload, swap and raise times, the input buffer: WEAPONS + weapon_feel.gd) so it fires when the server
## will. The server still decides hits, damage and ammo. It skips my own echo (_fx_skip), tells me when a pull
## didn't fire (_c_refuse: the predicted shots it never fired are cut, local_shot.gd), and tells me about a
## shot I didn't predict (_c_fired: shown late rather than never).
var _g := {}                 # predicted gun state
var _grc = null              # recoil.gd
var _ghm: Control = null     # hitmarker.gd
var _gls: Node = null        # local_shot.gd
var gf_echo := 0             # (labs) echoes of my own shots / reload / dry click that reached me anyway (must stay 0)
var gf_late := 0             # (labs) shots the server fired that I hadn't predicted (shown late)
var gf_refused := 0          # (labs) refusals received
var gf_press := {}           # (labs) the press being timed: {"us": usec, "f": physics frame}
var gf_delays: Array = []    # (labs) [usec from the press to the flash + sound, physics frames]
var gf_dev: Array = []       # (labs) [shot number, ray, WF.dev_of offset] of my own predicted rays


func _gf_ready() -> void:
	if _ghm != null or Net.dedicated:
		return
	if _GUN_EVENTS.is_empty():
		for k in GUN_SFX:
			_GUN_EVENTS[str(GUN_SFX[k][0])] = true
	_grc = Recoil.new()
	_gls = LocalShot.new()
	_gls.name = "GunFeelShots"
	add_child(_gls)
	_ghm = Hitmarker.attach(self, 3)
	_ghm.ticks_on = true
	_ghm.sound_cb = _gf_sound


## The marker sounds (stings.gd): a tick for a hit (also the predicted one), and their own for a headshot, a
## kill and a headshot kill.
func _gf_sound(kind: int) -> void:
	var nm: String = ["hit", "hit", "kill", "head", "headhit"][clampi(kind, 0, 4)]
	if Audio.tallying:
		Audio.tally["sting_" + nm] = int(Audio.tally.get("sting_" + nm, 0)) + 1
	if not _headless:
		_c_sting(nm, Vector3.INF, -5.0 if kind <= 1 else -1.0)


## (labs) an echo of mine arrived: something at my own gun the server sent me anyway.
func _gf_echo_check(at: Vector3) -> void:
	if not multiplayer.has_multiplayer_peer() or multiplayer.is_server():
		return
	var me = game.players_by_peer.get(_my_id())
	if me != null and is_instance_valid(me) and Interp.drawn_pos(me).distance_to(at) < 2.0:
		gf_echo += 1


func _gf_rtt() -> float:
	var mp = multiplayer.multiplayer_peer
	if multiplayer.is_server() or not (mp is ENetMultiplayerPeer):
		return 0.0
	var pp: ENetPacketPeer = (mp as ENetMultiplayerPeer).get_peer(1)
	return pp.get_statistic(ENetPacketPeer.PEER_ROUND_TRIP_TIME) * 0.001 if pp != null else 0.0   # (the fake-lag proxy is inside it)


func _gun_local(b: int) -> void:
	if Net.dedicated or Net.spectating or not multiplayer.has_multiplayer_peer() or _watch != 0 or game == null:
		return
	var me := _me()
	var body = game.players_by_peer.get(_my_id())
	if me.size() < 14 or body == null or not is_instance_valid(body):
		return
	_gf_ready()
	var g := _g
	var dt := 1.0 / float(Engine.physics_ticks_per_second)
	g.t = float(g.get("t", 0.0)) + dt
	var t: float = g.t
	var pressed := b & ~int(g.get("prev", 0))
	if (int(g.get("prev", 0)) & 4) and not (b & 4):
		var rels: Array = g.get_or_add("rels", [])
		rels.append(Time.get_ticks_usec())
		if rels.size() > 8:
			rels.pop_front()
	g.prev = b
	if not is_same(g.get("cl"), _cl):
		g.cl = _cl
		_gf_reconcile(me, t)
	var st := int(me[3])
	if st != UP and st != DOWN:
		g.rl = 0.0
		g.ads = 0.0
		return
	var code := int(g.get("code", int((me[13] as Array)[0])))
	if st == DOWN:
		code = 0   # (last stand: the loaner P9 throughout (sound, recoil, cooldown, reload), even while a swap of
		           # mine is still on its way and _gf_reconcile hasn't taken the state's code yet)
	var wname: String = _WKEYS[code % 100] if code >= 0 else ""
	var spec: Dictionary = WEAPONS.get(wname, {})
	var fl := int(body.net_flags)
	var carrying := (fl & 1) != 0
	var knocked := (fl & 2) != 0 and st == UP   # (down: always knocked on the server, and you still shoot)
	var buf: Dictionary = g.get_or_add("buf", {})
	for bp in [[4, "fire"], [128, "reload"], [64, "swap"], [MELEE_BIT, "melee"]]:
		if pressed & int(bp[0]):
			WF.buf_press(buf, bp[1], t)
	if pressed & 4 and not gf_press.is_empty() and int(gf_press.get("f", -1)) < 0:
		gf_press.f = Engine.get_physics_frames()
	g.cd = maxf(0.0, float(g.get("cd", 0.0)) - dt)
	var ads_on := (b & ADS_BIT) != 0 and st == UP and not knocked and not carrying
	g.ads = WF.ads_step(float(g.get("ads", 0.0)), ads_on, WF.DEADLINE, wname, dt)
	# sprinting, as the server's _sprint_tick
	var mv := Input.get_vector("move_left", "move_right", "move_up", "move_down")
	if b & 4:
		g.nosprint = t + 0.35
	var run: bool = st == UP and (b & 16) != 0 and mv.length() > 0.3 and not ads_on and t >= float(g.get("nosprint", 0.0)) and not carrying
	if bool(g.get("run", false)) and not run:
		g.raise = maxf(float(g.get("raise", 0.0)), float(WF.cls(WF.DEADLINE, wname).raise))
	elif run and not bool(g.get("run", false)) and float(g.get("rl", 0.0)) > 0.0:
		_gf_stop_reload(t)
	g.run = run
	g.raise = maxf(0.0, float(g.get("raise", 0.0)) - dt)
	if t - float(g.get("bt", -9.0)) > WF.DL_BLOOM_HOLD:
		g.bloom = maxf(0.0, float(g.get("bloom", 0.0)) - WF.DL_BLOOM_DECAY * dt)
	# swap
	var ring: Array = g.get("ring", [])
	if WF.buf_want(buf, "swap", t) and st == UP and not carrying and ring.size() > 1:
		WF.buf_take(buf, "swap")
		ring.push_back(ring.pop_front())
		g.code = int(ring[0])
		g.mag = -1
		g.res = -1
		_gf_stop_reload(t)
		var sw := float(WF.cls(WF.DEADLINE, _WKEYS[int(g.code) % 100]).swap)
		g.cd = maxf(float(g.cd), sw)
		g.swap_until = t + 0.75
		g.anim = ["swap", Time.get_ticks_msec() * 0.001, sw]
		return
	# melee (RB / its buffered press): a coworker in reach takes it, the reload stops
	if WF.buf_want(buf, "melee", t) and st == UP and float(g.cd) <= 0.0:
		WF.buf_take(buf, "melee")
		if _gf_melee_near(body):
			_gf_stop_reload(t)
			g.cd = 0.45
	# reload (staged: the rounds count when the magazine goes in)
	if float(g.get("rl", 0.0)) > 0.0:
		g.rl = float(g.rl) - dt
		if not bool(g.get("rl_in_done", true)) and float(g.rl_max) - float(g.rl) >= float(g.rl_in):
			g.rl_in_done = true
			var full := _full_mag(code)
			var take := mini(full - maxi(0, int(g.get("mag", 0))), maxi(0, int(g.get("res", 0))))
			g.mag = maxi(0, int(g.get("mag", 0))) + take
			g.res = int(g.get("res", 0)) - take
			_gls.end()
			_gls.sound("dl_reload_done", 0.6)
		if float(g.rl) <= 0.0:
			g.rl = 0.0
			g.rl_end = t
	elif WF.buf_want(buf, "reload", t) and _gf_can_reload(code, spec):
		WF.buf_take(buf, "reload")
		_gf_reload(wname, t, me)
	# the trigger
	var kind := str(spec.get("kind", ""))
	var fresh: bool = (pressed & 4) != 0 or WF.buf_want(buf, "fire", t)
	var srv_rl: bool = bool(g.get("srv_rl", false)) and t - float(g.get("rl_end", -9.0)) > 0.7 and float(g.get("rl", 0.0)) <= 0.0
	if not ((b & 4) or fresh) or float(g.cd) > 0.0 or float(g.raise) > 0.0 or knocked or carrying:
		return
	WF.buf_take(buf, "fire")
	if fresh and st == UP and _gf_melee_near(body):
		_gf_stop_reload(t)
		g.cd = 0.45   # (the server shoves instead of shooting)
		return
	if float(g.get("rl", 0.0)) > 0.0 or srv_rl:
		return
	if st == UP and kind in ["nade", "fax", "trophy"] and not fresh:
		return
	var mag := int(g.get("mag", -1))
	if mag == 0:
		# known empty: no shot at all, the click (and the reload, if there's a reserve)
		if fresh and st == UP:
			_gls.end()
			_gls.sound("dl_dryfire", 0.55)
		if int(g.get("res", 0)) != 0 and _gf_can_reload(code, spec):
			_gf_reload(wname, t, me)
		else:
			g.cd = 0.4 if st == UP else 0.3
		return
	var perks := _perk_list(me[5])
	g.cd = float(spec.get("cd", 0.2)) * (0.77 if perks.has("TRIGGER TONIC") and st == UP else 1.0)
	if st == DOWN:
		g.cd = float(WEAPONS["P9 PISTOL"].cd)
		kind = "line"
	if kind in LOCAL_KINDS:
		_gf_shoot(body, wname, code, spec, kind, t)
	elif mag > 0:
		g.mag = mag - 1
		_gf_flew(1)


## Rounds of mine on their way to the server (drawn within the last round trip): a state packet can't show them
## yet (_gf_reconcile).
func _gf_flew(n: int) -> void:
	var fly: Array = _g.get_or_add("fly", [])
	fly.append([Time.get_ticks_msec(), n])
	if fly.size() > 24:
		fly.pop_front()


func _gf_in_flight() -> int:
	var lim := Time.get_ticks_msec() - int((_gf_rtt() + 0.05) * 1000.0)
	var n := 0
	for f in _g.get("fly", []):
		if int(f[0]) > lim:
			n += int(f[1])
	return n


## Client: one shot of mine, right now (see _gun_local).
func _gf_shoot(body, wname: String, code: int, spec: Dictionary, kind: String, t: float) -> void:
	var g := _g
	var up := code >= 100
	var rig = game.rig
	var cam: Camera3D = rig.cam if rig != null else null
	if cam == null:
		return
	var mag := int(g.get("mag", -1))
	var rounds := 1
	if kind == "burst":
		rounds = 1 + mini(2, maxi(0, mag - 1)) if mag > 0 else 3
	if mag > 0:
		g.mag = maxi(0, mag - rounds)
		_gf_flew(mini(mag, rounds))
	var sn: int = _gls.begin()
	var me_id := _my_id()
	var co := cam.global_position
	var a: Vector3 = rig.aim()
	var mz := _gf_muzzle(body, a)
	var v: Vector3 = body.get("_snd_v") if body.get("_snd_v") is Vector3 else Vector3.ZERO
	var spread := lerpf(0.1, 0.06, float(g.ads)) if kind == "pellets" else WF.dl_spread(wname, float(g.ads), Vector2(v.x, v.z).length(), absf(v.y) > 2.5, float(g.get("bloom", 0.0)))
	var rays := rounds
	var reach := float(spec.get("rng", 26.0))
	if kind == "pellets":
		rays = int(spec.get("pellets", 6)) * (2 if up else 1)
		reach = 11.0
	elif kind == "rocket":
		reach = 30.0
	elif wname == "KR-45 SMG" and up:
		rays = 2
	var vis := 2 if kind == "coffee" else (3 if kind == "rocket" else 0)
	var hit := false
	var drawn := _gf_drawn()
	for k in rays:
		var sp := spread + (0.012 * k if kind == "burst" else 0.0) + (0.05 if rays == 2 and kind == "line" else 0.0)
		var wa := _wobble(a, sp, WF.shot_rng(me_id, sn, k))   # (the server rolls the same: _cam_shot)
		if Net.lab != "":
			gf_dev.append([sn, k, WF.dev_of(a, wa)])
			if gf_dev.size() > 128:
				gf_dev.pop_front()
		var r := _gf_ray(co, wa, mz, reach, drawn)
		hit = hit or bool(r[1])
		_gls.track(null if _headless else _shot_vis(mz, r[0], vis, k == 0), "tracer", 0.2)
	var sfx: Array = GUN_SFX.get(wname, [])
	if not sfx.is_empty():
		_gls.sound(str(sfx[0]), float(sfx[2]) * (1.25 if up else 1.0), float(sfx[1]) * (0.85 if up else 1.0))
	_gls.end()
	if not gf_press.is_empty() and not gf_press.has("done"):
		gf_press.done = true
		gf_delays.append([Time.get_ticks_usec() - int(gf_press.us), Engine.get_physics_frames() - int(gf_press.get("f", Engine.get_physics_frames()))])
	if hit:
		_ghm.predict(Hitmarker.window_for(_gf_rtt()))
	_ghm.pulse()
	_grc.shot(rig, WF.DEADLINE, wname, Time.get_ticks_msec() * 0.001, lerpf(1.0, WF.ADS_RECOIL, float(g.ads)))
	g.bloom = minf(WF.DL_SPREAD.bloom_max, float(g.get("bloom", 0.0)) + WF.dl_bloom_add(wname))
	g.bt = t
	g.kick = Time.get_ticks_msec() * 0.001


func _gf_can_reload(code: int, spec: Dictionary) -> bool:
	var mag := int(_g.get("mag", -1))
	return float(spec.get("rl", 0.0)) > 0.0 and int(_g.get("res", 0)) != 0 and (mag < 0 or mag < _full_mag(code))


func _gf_reload(wname: String, t: float, me: Array) -> void:
	var g := _g
	var total := float(WEAPONS[wname].rl) * (0.5 if _perk_list(me[5]).has("QUICKDRAW RYE") else 1.0)
	var plan := WF.reload_plan(WF.DEADLINE, wname, total)
	g.rl = total
	g.rl_max = total
	g.rl_in = float(plan["in"])
	g.rl_in_done = false
	g.rl_seen_by = t + 0.6 + _gf_rtt()
	g.anim = ["reload", Time.get_ticks_msec() * 0.001, total, float(plan["in"])]
	_gls.end()
	_gls.sound("dl_reload_start", 0.7)


func _gf_stop_reload(t: float) -> void:
	if float(_g.get("rl", 0.0)) > 0.0:
		_g.rl = 0.0
		_g.rl_end = t
		_g.anim = []


## The state packet: take the server's weapon / magazine / reserve where mine can't be better.
func _gf_reconcile(me: Array, t: float) -> void:
	var g := _g
	var codes: Array = me[13]
	var ring: Array = []
	for c in codes:
		if int(c) >= 0:
			ring.append(int(c))
	if t < float(g.get("swap_until", 0.0)) and not ring.is_empty() and int(ring[0]) != int(g.get("code", -1)):
		return   # (my swap hasn't reached the state yet)
	g.ring = ring
	var real_mag := int(me[7])
	var real_res := int(me[11])
	g.srv_rl = bool(me[12])
	if int(codes[0]) != int(g.get("code", -999)):
		g.code = int(codes[0])
		g.mag = real_mag
		g.res = real_res
		g.rl = 0.0
		return
	var quiet: bool = t - float(g.get("bt", -9.0)) > 0.45 and float(g.get("rl", 0.0)) <= 0.0
	if int(g.get("mag", -1)) < 0 or real_mag < int(g.mag) or quiet:
		g.mag = real_mag
	else:
		# more than my rounds still on their way can explain: a refill mid-burst (a SUPPLY ORDER), take it now
		var fly := _gf_in_flight()
		if real_mag > int(g.mag) + fly:
			g.mag = real_mag - fly
	if int(g.get("res", -1)) < 0 or quiet:
		g.res = real_res
	# a reload of mine the server never started (refused): stop it
	if not bool(me[12]) and float(g.get("rl", 0.0)) > 0.0 and t > float(g.get("rl_seen_by", 0.0)) and not bool(g.get("rl_in_done", false)):
		_gf_stop_reload(t)


## Where my gun's muzzle is drawn (the held gun's tip; else the shoulder).
func _gf_muzzle(body, aim: Vector3) -> Vector3:
	var hg: Array = _hguns.get(_my_id(), [])
	if not hg.is_empty() and is_instance_valid(hg[0]) and (hg[0] as Node3D).is_visible_in_tree():
		var gn: Node3D = hg[0]
		return gn.global_position - gn.global_basis.z.normalized() * 0.45
	var f := Vector3(aim.x, 0, aim.z).normalized()
	return Interp.drawn_pos(body) + Vector3.UP * 0.35 + f * 0.45


## The coworkers as this client draws them, in the server's dictionary shape (for _ray_zombie / reach tests).
func _gf_drawn() -> Array:
	var out: Array = []
	if not crowd._v.is_empty():
		for id in crowd._v:
			var v: Dictionary = crowd._v[id]
			if not is_instance_valid(v.n):
				continue
			var p: Vector3 = (v.n as Node3D).position - (v.get("off", Vector3.ZERO) as Vector3)
			var k := int(v.k)
			out.append({"x": p.x, "y": p.y, "z": p.z, "k": k, "r": float(Crowd.KINDS[k][1]), "yaw": float(v.get("yaw", 0.0)), "legs": not bool(v.get("legless", false))})
	else:
		for id in crowd.lab_pos:   # (a headless lab client: where a person would see them)
			var p: Vector3 = crowd.lab_drawn(id)
			if p.is_finite():
				out.append({"x": p.x, "y": p.y, "z": p.z, "k": Crowd.INTERN, "r": float(Crowd.KINDS[Crowd.INTERN][1]), "yaw": 0.0, "legs": true})
	return out


## My own camera ray, as the server's _cam_shot runs it: [where it ends, a coworker on it?].
func _gf_ray(co: Vector3, a: Vector3, mz: Vector3, reach: float, drawn: Array) -> Array:
	var t0 := maxf(0.0, (mz - co).dot(a) - 0.2)
	var wall := t0 + reach
	var rids: Array = []
	for q in players():
		rids.append(q.get_rid())
	var rq := PhysicsRayQueryParameters3D.create(co + a * t0, co + a * wall)
	rq.exclude = rids
	rq.collision_mask = 1
	var hit := get_world_3d().direct_space_state.intersect_ray(rq)
	if not hit.is_empty():
		wall = co.distance_to(hit.position)
	wall = minf(wall, _ceil_clip(co, a, t0, wall))
	var best := wall
	var on := false
	for d in drawn:
		var zr := _ray_zombie(co, a, d)
		if not zr.is_empty() and float(zr[0]) >= t0 and float(zr[0]) < best:
			best = float(zr[0])
			on = true
	return [co + a * best, on]


## A coworker within shove reach in front of me (as the server's _melee_target, on the drawn ones).
func _gf_melee_near(body) -> bool:
	var o := Interp.drawn_pos(body)
	var a: Vector3 = game.rig.aim() if game.rig != null else Vector3.FORWARD
	var f := Vector2(a.x, a.z).normalized()
	for d in _gf_drawn():
		var rel := Vector2(d.x - o.x, d.z - o.z)
		var dist := rel.length()
		if dist < 1.35 + float(d.r) and dist > 0.01 and f.angle_to(rel / dist) < deg_to_rad(70.0):
			return true
	return false


@rpc("authority", "call_remote", "reliable")
func _c_refuse(why: int, mag: int, fired: int) -> void:
	_gf_ready()
	if _gls == null:
		return
	var cut := 0
	if why == 0:
		# the trigger-up count: everything I drew before the release it answers was seen by the server
		# (the release it answers is at least a few frames old; a fresher one it can't have seen yet. 0.3 x the
		# round trip: ENet's estimate runs high on a busy machine, and a too-strict cut-off would miss the release)
		var lim := Time.get_ticks_usec() - int(maxf(0.012, _gf_rtt() * 0.3) * 1e6)
		var at := 0
		for r in _g.get("rels", []):
			if int(r) <= lim:
				at = int(r)
		if at > 0:
			cut = _gls.refuse_at(fired, at)
	else:
		gf_refused += 1
		cut = _gls.refuse(fired, 0.0)   # (shots after a refused pull would be refused too: all past its count go)
		_g.mag = mag
	if cut > 0 and _ghm != null:
		_ghm.cancel_pending()
	if why == 2:
		_g.srv_rl = true


## A shot of mine the server fired that I didn't predict (n = its count): its tracer shows now, late, not
## never (no sound: a late bang would read as a second shot).
@rpc("authority", "call_remote", "unreliable")
func _c_fired(n: int, to: Vector3, vis: int) -> void:
	_gf_ready()
	if _gls == null or n <= int(_gls.n):
		return
	_gls.n = n
	gf_late += 1
	var body = game.players_by_peer.get(_my_id())
	if body == null or _headless or game.rig == null:
		return
	_shot_vis(_gf_muzzle(body, game.rig.aim()), to, vis)


## Hit (by a coworker): the arc at the crosshair points at him, the view is nudged.
@rpc("authority", "call_remote", "reliable")
func _c_hurt(from: Vector3) -> void:
	_gf_ready()
	if _ghm == null:
		return
	_ghm.hurt(from)
	var me = game.players_by_peer.get(_my_id())
	if me != null and is_instance_valid(me) and game.rig != null:
		_grc.nudge(game.rig, Interp.drawn_pos(me), from)


## Client, every frame: recoil recovery, the hit nudge, the crosshair ticks (the real spread, projected),
## the view's aim-down-sights curve, the held gun's dip (reload / swap) and kick, controller aim slowdown.
func _gun_frame(dt: float, me: Array) -> void:
	_gf_ready()
	if _ghm == null or game.rig == null:
		return
	var rig = game.rig
	var now := Time.get_ticks_msec() * 0.001
	_grc.tick(rig, dt, now)
	var body = game.players_by_peer.get(_my_id())
	var st := int(me[3]) if me.size() >= 14 else -1
	var alive: bool = body != null and is_instance_valid(body) and (st == UP or st == DOWN) and _watch == 0 and not Net.spectating
	_ghm.set_shown(alive and _ov.visible)
	if not alive or rig.cam == null:
		return
	_ghm.view_cam = rig.cam
	_ghm.view_me = Interp.drawn_pos(body)
	var code := int(_g.get("code", 0))
	var wname: String = _WKEYS[maxi(0, code) % 100]
	var v: Vector3 = body.get("_snd_v") if body.get("_snd_v") is Vector3 else Vector3.ZERO
	var sp := WF.dl_spread(wname, float(_g.get("ads", 0.0)), Vector2(v.x, v.z).length(), absf(v.y) > 2.5, float(_g.get("bloom", 0.0)))
	if str(WEAPONS.get(wname, {}).get("kind", "")) == "pellets":
		sp = lerpf(0.1, 0.06, float(_g.get("ads", 0.0)))
	_ghm.spread_px = tan(sp) / tan(deg_to_rad(rig.cam.fov * 0.5)) * _ghm.get_viewport_rect().size.y * 0.5
	_ghm.dim = float(_g.get("rl", 0.0)) > 0.0 or float(_g.get("raise", 0.0)) > 0.0 or float(_g.get("cd", 0.0)) > 0.3
	if _Controls.using_pad:
		Recoil.aim_slowdown(rig, dt, _gf_over_target())


## The held gun's pitch offset (radians) for my own body: a reload dips it until the magazine is in, a swap
## dips it and brings the new one up, a shot kicks it up a hair. All on the frame of the press.
func _gf_gun_pitch() -> float:
	var now := Time.get_ticks_msec() * 0.001
	var off := 0.12 * clampf(1.0 - (now - float(_g.get("kick", -9.0))) / 0.09, 0.0, 1.0)
	var an: Array = _g.get("anim", [])
	if not an.is_empty():
		var age := now - float(an[1])
		if str(an[0]) == "reload":
			var tin := float(an[3])
			if age < tin:
				off -= 0.7 * clampf(age / 0.12, 0.0, 1.0)
			elif age < float(an[2]):
				off -= 0.7 * clampf(1.0 - (age - tin) / maxf(0.05, float(an[2]) - tin), 0.0, 1.0)
		elif str(an[0]) == "swap":
			var half := float(an[2]) * 0.5
			if age < half:
				off -= 1.0 * clampf(age / 0.08, 0.0, 1.0)
			elif age < float(an[2]):
				off -= 1.0 * (1.0 - (age - half) / half)
	return off


func _gf_over_target() -> bool:
	var rig = game.rig
	if rig == null or rig.cam == null:
		return false
	var co: Vector3 = rig.cam.global_position
	var a: Vector3 = rig.aim()
	for d in _gf_drawn():
		var zr := _ray_zombie(co, a, d)
		if not zr.is_empty() and float(zr[0]) < 30.0:
			return true
	return false


## A perk icon: the snack machine's colour with its letter (rebuilt only when your perks change).
func _set_perk_icons(pks: Array) -> void:
	var sig := str(pks)
	if sig == _perk_sig:
		return
	_perk_sig = sig
	for c in _ov_perks.get_children():
		c.queue_free()
	for k in pks:
		_ov_perks.add_child(_icon(str(PERK_LETTER.get(k, "?")), Floor.PERK_COL.get(k, Color(0.5, 0.5, 0.5)), 40))


func _icon(text: String, col: Color, size: int) -> Control:
	var p := PanelContainer.new()
	p.mouse_filter = Control.MOUSE_FILTER_IGNORE
	var sb := StyleBoxFlat.new()
	sb.bg_color = col
	sb.border_color = Color(1, 1, 1, 0.85)
	sb.set_border_width_all(2)
	sb.set_corner_radius_all(6)
	p.add_theme_stylebox_override("panel", sb)
	p.custom_minimum_size = Vector2(size, size)
	var l := Label.new()
	l.text = text
	l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	l.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	l.add_theme_font_size_override("font_size", int(size * 0.5))
	l.add_theme_constant_override("outline_size", 6)
	l.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.8))
	p.add_child(l)
	return p


## Active power-ups: an icon each with its seconds left (they blink in the last 5, like CoD's).
func _ups_tick() -> void:
	var fx: Array = _cl.get("fx", [])
	var ups: Array = []
	var names := ["2x", "1HIT", "$10"]
	var cols := [Color(0.95, 0.75, 0.15), Color(0.9, 0.2, 0.3), Color(0.3, 0.75, 0.95)]
	for i in mini(fx.size(), 3):
		if float(fx[i]) > 0.0:
			ups.append([i, int(ceil(float(fx[i])))])
	var sig := str(ups)
	if sig != _ups_sig:
		_ups_sig = sig
		for c in _ov_ups.get_children():
			c.queue_free()
		for u in ups:
			var ic := _icon("%s\n%d" % [names[u[0]], u[1]], cols[u[0]], 54)
			ic.set_meta("left", u[1])
			_ov_ups.add_child(ic)
	for c in _ov_ups.get_children():
		var left := int(c.get_meta("left", 99))
		c.modulate.a = 1.0 if left > 5 else (0.35 + 0.65 * absf(sin(Time.get_ticks_msec() * 0.008)))


static func _full_mag(code: int) -> int:
	if code < 0:
		return 0
	return int(WEAPONS.get(_WKEYS[code % 100], {}).get("mag", 0)) * (2 if code >= 100 else 1)


# ================================================================== voice

func voice_fx(pid: int) -> String:
	var s: Dictionary = pl.get(pid, {})
	if s.is_empty():
		return ""
	if _now < float(s.get("pa_t", -9.0)):
		return "radio"   # the PA
	if _now - float(s.get("speak_t", -9.0)) < 0.4:
		return "radio"   # SPEAKERPHONE: a megaphone voice
	match int(s.st):
		DOWN:
			return "panic"
		BENCH, HIRE:
			return "muffled"
		OUT:
			return "radio"
	return ""


# ================================================================== results

func results_text() -> String:
	var lines: Array = []
	if laid_off and rode.is_empty():
		lines.append("EVERYONE GOT LAID OFF")
		lines.append("Made it to %s (round %d)" % [clock_text(round_no), round_no])
	elif laid_off:
		lines.append("THE OVERTIME CREW GOT LAID OFF at %s" % clock_text(round_no))
	else:
		lines.append("SHIFT OVER: made it to %s" % clock_text(round_no + 1))
	var winners: Array = []
	for pid in rode:
		lines.append("%s clocked out at %s" % [pname_of(pid), rode[pid]])
		winners.append(pid)
	for pid in pl:
		if not rode.has(pid) and game.players_by_peer.has(pid):
			lines.append("%s: %s" % [pname_of(pid), "left behind" if ot_crew.has(pid) else "laid off"])
	lines.append("")
	lines.append_array(extra_results())
	lines.append(LevelSeed.label(level_seed, "Shift"))
	return "\n".join(PackedStringArray(lines))


## Records (scripts/records.gd): the latest round the squad reached, and the most kills in one shift.
func records_stats() -> Dictionary:
	var rnd := {}
	var kills := {}
	for pid in pl:   # the highest round each player was alive in (not the last round for everyone present)
		var best := int(pl[pid].get("best", 0))
		if int(pl[pid].st) in [UP, DOWN]:
			best = maxi(best, round_no)   # (still in it at the end: a mid-round joiner too)
		if best > 0:
			rnd[pid] = best
		kills[pid] = int(pl[pid].kills)
	return {"round": {"label": "Highest round", "fmt": "int", "prefix": "ROUND ", "by": rnd},
		"kills": {"label": "Most kills in a shift", "fmt": "int", "suffix": " kills", "by": kills}}


func extra_results() -> Array:
	var lines: Array = []
	var kills := {}
	var revs := {}
	var downs := {}
	for pid in pl:
		kills[pid] = int(pl[pid].kills)
		if int(pl[pid].revives) > 0:
			revs[pid] = int(pl[pid].revives)
		if int(pl[pid].downs) > 0:
			downs[pid] = int(pl[pid].downs)
	award(lines, kills, "EMPLOYEE OF THE MONTH: %s (%d kills)")
	award(lines, revs, "TEAM PLAYER: %s (%d revives)")
	award(lines, downs, "FIRED: %s (down %d times)", "shame")
	var spins := {}
	var blame := {}
	for pid in pl:
		if int(pl[pid].spins) > 0:
			spins[pid] = int(pl[pid].spins)
		if int(pl[pid].blame) > 0:
			blame[pid] = int(pl[pid].blame)
	award(lines, spins, "HIGH ROLLER: %s (%d Black Budget spins)")
	award(lines, blame, "BLOATER POPPER: %s (%d friends knocked flat)", "shame")
	var shown := {}
	for a in awarded:
		var t: String = a[1]
		if t in ["MADE IT TO LUNCH", "WORKAHOLIC", "LEFT BEHIND", "OVERTIME"]:
			var key := "%s:%d" % [t, a[0]]
			if shown.has(key):
				continue
			shown[key] = true
			lines.append("%s: %s" % [t, pname_of(int(a[0]))])
	return lines


func pname_of(pid: int) -> String:
	if pl.has(pid):
		return str(pl[pid].name)
	return super(pid)


# ================================================================== bots

## Test bots (smoke, labs, --bot clients): revive, fight, fix windows, buy, hang out.
## Bots have no camera (flat aim, aim assist, a share of headshots: _cam_dir / _headshot). In live play each one
## also gets a skill (scripts/bot_brain.gd, docs/designs/bots.md): an aim that wanders off the target by up to
## ~16 degrees for a sloppy one (the assist only catches 10), a beat before it opens fire on a new fight, and a
## headshot share of 10-30 %. Labs keep the tuned squad (deadline_shift / deadline_squad: the CoD curve)
## unless --deadline-bot-skill.
func bot_input(pid: int, t: float) -> Dictionary:
	var out := _bot_input_raw(pid, t)
	if out.is_empty() or not _bot_vary():
		return out
	var sk := BotBrain.skill(pid)
	var bm := BotBrain.mem(self, pid)
	var firing := (int(out.get("b", 0)) & 4) != 0
	if firing:
		if _now - float(bm.get("fire_last", -9.0)) > 1.5:
			bm["fire_from"] = _now + BotBrain.reaction(pid)   # a new fight: a beat to react
		bm["fire_last"] = _now
		if _now < float(bm.get("fire_from", 0.0)):
			out["b"] = int(out.b) & ~4
		var a: Vector3 = out.get("a", Vector3.ZERO)
		if a.length() > 0.1:
			out["a"] = a.rotated(Vector3.UP, sin(_now * 0.9 + float(pid % 97)) * (1.0 - sk) * 0.45)
	return out


func _bot_vary() -> bool:
	return Net.lab == "" or "--deadline-bot-skill" in OS.get_cmdline_user_args()


func _bot_input_raw(pid: int, t: float) -> Dictionary:
	var p = game.players_by_peer.get(pid)
	if p == null or not pl.has(pid):
		return {}
	var s: Dictionary = pl[pid]
	var pos := Vector2(p.global_position.x, p.global_position.z)
	var out := {"m": Vector2.ZERO, "a": p.aim_flat, "b": 0}
	var tick := int(t * 10.0) % 2 == 0
	_bwhy = ""
	buttons.aim_at(pid, "")   # (aimed at nothing unless boarding a window below)
	match int(s.st):
		DOWN:
			var z := _nearest_z(pos, 14.0)
			if z > 0:
				var d: Dictionary = crowd.z[z]
				out.a = Vector3(d.x - pos.x, 0, d.z - pos.y).normalized()
				out.b = 4 if tick else 0
			return out
		BENCH, HIRE:
			return _bot_heckle(p, t)
		OUT:
			return out
	# (staying for overtime: out of the cab before the doors close, or it rides anyway)
	if in_cab(p.global_position) and not (stage == "elevator" and _bot_rides(pid)):
		_bwhy = "leave cab"
		out.m = _bot_go(pos, Vector2(0, 15.0))
		return out
	# 5. the elevator: get in when the people do (a bot never leaves a person behind)
	if stage == "elevator" and _bot_rides(pid):
		var cab := Vector2(0, 19.2)
		if not in_cab(p.global_position) or cab.distance_to(pos) > 1.2:
			_bwhy = "cab"
			out.m = _bot_go(pos, cab)
			out.b = 16
			var zc := _nearest_z(pos, 7.0, true)
			if zc > 0:
				var dz: Dictionary = crowd.z[zc]
				out.a = Vector3(dz.x - pos.x, 0, dz.z - pos.y).normalized()
				out.b |= 4 if int(t * 10.0) % 5 != 0 else 0
		else:
			var zc2 := _nearest_z(pos, 10.0, true)
			if zc2 > 0:
				var dz2: Dictionary = crowd.z[zc2]
				out.a = Vector3(dz2.x - pos.x, 0, dz2.z - pos.y).normalized()
				out.b = 4 if tick else 0
		return out
	# 1. revive a downed friend nobody's chewing on
	for q in pl:
		if q == pid or int(pl[q].st) != DOWN:
			continue
		var qp = game.players_by_peer.get(q)
		if qp == null:
			continue
		var qpos := Vector2(qp.global_position.x, qp.global_position.z)
		if qpos.distance_to(pos) < 12.0 and _nearest_z(qpos, 3.0) == 0:
			if qpos.distance_to(pos) < REVIVE_R * 0.8:
				out.b = 8
			else:
				_bwhy = "revive"
				out.m = _bot_go(pos, qpos)
			return out
	# (the FIRE ALARM when the Cubicle Farm is swarming)
	if power and str(traps[0].state) == "ready" and int(s["$"]) >= TRAP_PRICE + 500:
		var nfarm := 0
		for d0 in crowd.z.values():
			if Floor.room_at(d0.x, d0.z) == Floor.FARM:
				nfarm += 1
		var tp := _bot_spot("trap.0")
		if nfarm >= 8 and tp.distance_to(pos) < 10.0:
			if tp.distance_to(pos) < 1.2:
				if tick:
					_bot_press(pid, s, "trap.0")
			else:
				_bwhy = "trap"
				out.m = _bot_go(pos, tp)
			return out
	# (guns: swap off a dry one, reload in a quiet moment)
	var cw := _cur_weapon(s)
	if _dry(cw) and (s.slots as Array).size() > 1 and float(s.get("rl", 0.0)) <= 0.0:
		for k in (s.slots as Array).size():
			if not _dry(s.slots[k]) and k != int(s.cur):
				out.b = 64 if tick else 0   # {rotate}
				break
	else:
		# hold the best gun that has ammo (what a person does: the STAPLER is for emergencies), then reload it
		var best := int(s.cur)
		if float(s.get("rl", 0.0)) <= 0.0:
			for k in (s.slots as Array).size():
				if not _dry(s.slots[k]) and _gun_score(s.slots[k]) > _gun_score(s.slots[best]) * 1.4:
					best = k
		if best != int(s.cur):
			out.b = 64 if tick else 0   # {rotate}
		elif _can_reload(cw) and int(cw.ammo) < mag_of(cw) / 2 and _nearest_z(pos, 7.0, true) == 0 and float(s.get("rl", 0.0)) <= 0.0:
			out.b = 128 if tick else 0     # {reload}
	# my COPY in the tray / my present on offer: take it before it's gone (that beats fighting)
	var mine := ""
	if str(copier.state) == "ready" and int(copier.owner) == pid:
		mine = "copier"
	else:
		for i in _box_spots():
			var bo := _box_at(i)
			if str(bo.state) == "offer" and int(bo.owner) == pid and _bot_wants(s, str(bo.item)):
				mine = "box.%d" % i
	if mine != "":
		var sp := _bot_spot(mine)
		if sp.distance_to(pos) < 1.1:
			if tick:
				_bot_press(pid, s, mine)
		else:
			_bwhy = "take"
			out.m = _bot_go(pos, sp)
			out.b = int(out.b) | 16
		return out
	# 2. fight (the CEO, or a Manager dragging a friend, first)
	var zid := _nearest_z(pos, 18.0, true)
	if _dry(cw):
		var g0 := _bot_spend_goal(pid, s)   # bone dry: go refill first (melee whatever is in the way)
		if not g0.is_empty():
			zid = _nearest_z(pos, 1.8, true)
	for d1 in crowd.z.values():
		if (d1.k == Crowd.CEO or d1.st == Crowd.S_GRAB) and Vector2(d1.x, d1.z).distance_to(pos) < 16.0:
			zid = int(d1.id)
			break
	var dry_all := true
	for w in s.slots:
		if not _dry(w):
			dry_all = false
	if zid > 0 and dry_all:
		# nothing to shoot: walk up and shove (melee pays the most anyway)
		var dm: Dictionary = crowd.z[zid]
		var zm := Vector2(dm.x, dm.z)
		out.a = Vector3(zm.x - pos.x, 0, zm.y - pos.y).normalized()
		if zm.distance_to(pos) > 1.2:
			_bwhy = "melee"
			out.m = _bot_go(pos, _z_spot(dm))
		out.b = int(out.b) | (4 if tick else 0)
		return out
	if zid > 0:
		var d: Dictionary = crowd.z[zid]
		var zp := Vector2(d.x, d.z)
		out.a = Vector3(zp.x - pos.x, 0, zp.y - pos.y).normalized()
		out.b = int(out.b) | (4 if int(t * 10.0) % 5 != 0 else 0)   # hold fire (let go now and then so a shove can land)
		# (CoD) a TONER into a crowd that's coming at you (not one in your face: the blast knocks you too)
		if tick and int(s.get("nades", 0)) > 0 and float(s.get("nade_cd", 0.0)) <= _now and _bot_nade_ok(pos, zp):
			out.b = int(out.b) | NADE_BIT
		# (CoD) buy on the move: nothing in your face, so walk to the next buy, shooting the closest one
		# (a refill when you're down to the STAPLER can't wait for a quiet moment)
		var urgent := str(_cur_weapon(s).w) == "P9 PISTOL" and zp.distance_to(pos) > 3.5
		if (zp.distance_to(pos) > 8.0 or urgent) and Floor.room_at(zp.x, zp.y) >= 0:
			var g2 := _bot_spend_goal(pid, s)
			if not g2.is_empty() and str(g2[1]) != "slap" and not str(g2[1]).begins_with("door") and (not urgent or zp.distance_to(pos) > 8.0 or str(g2[1]).begins_with("wall.")):
				var gp2: Vector2 = g2[0]
				if gp2.distance_to(pos) < 1.1:
					if tick:
						_bot_press(pid, s, str(g2[1]))
				else:
					_bwhy = "goal " + str(g2[1])
					out.m = _bot_go(pos, gp2)
				return out
		var dist := zp.distance_to(pos)
		var threats := 0
		for d2 in crowd.z.values():
			if Vector2(d2.x, d2.z).distance_to(pos) < 4.5 and d2.st != Crowd.S_OUT and d2.st != Crowd.S_TEAR:
				threats += 1
		var tr := _bot_train(pid, pos) if (dist < 3.5 or threats >= 3) else Vector2.ZERO
		if tr != Vector2.ZERO:
			_bwhy = "train"
			out.m = tr                      # (CoD) run the loop round a cubicle island, shooting back
		elif dist < 3.5 or threats >= 3:
			_bwhy = "flee"
			out.m = _bot_flee(pos, zp)      # back off (somewhere you can actually go)
			out.b |= 16
		elif dist > 9.0:
			_bwhy = "approach"
			out.m = _bot_go(pos, _z_spot(d)) * 0.6
		else:
			_bwhy = "strafe"
			var c := _team_center(pid)
			if c.distance_to(pos) > 4.0:
				out.m = _bot_go(pos, c) * 0.5   # (on the walk grid: the team can be round a wall)
			else:
				# side-step, the way that isn't into a wall or a desk
				var side := Vector2(-(zp - pos).y, (zp - pos).x).normalized() * (1.0 if int(t / 3.0 + pid) % 2 == 0 else -1.0)
				for k in 2:
					var np: Vector2 = grid.slide(pos.x, pos.y, side.x * 0.8, side.y * 0.8, 0.45)
					if np.distance_to(pos) > 0.5:
						out.m = side * 0.3
						break
					side = -side
		return out
	# power-ups: grab one that's close
	for dr in drops:
		if (dr.pos as Vector2).distance_to(pos) < 12.0 and _nearest_z(dr.pos, 3.0, true) == 0:
			_bwhy = "drop"
			out.m = _bot_go(pos, dr.pos)
			return out
	# 4. spend
	var goal := _bot_spend_goal(pid, s)
	if not goal.is_empty():
		var gp: Vector2 = goal[0]
		if gp.distance_to(pos) < 1.1:
			if str(goal[1]) == "slap":
				out.b = 4 if tick else 0
			elif tick:
				_bot_press(pid, s, str(goal[1]))   # (the server path: a bot "aims and clicks")
		else:
			_bwhy = "goal " + str(goal[1])
			out.m = _bot_go(pos, gp)
		return out
	# 3. fix a broken window in this room when it's quiet
	var w := _bot_window(pos)
	if w >= 0:
		var spot := _bot_spot("win.%d" % w)
		if spot.distance_to(pos) < 1.2:
			buttons.aim_at(pid, _bkey("win.%d" % w))   # hold FIX: aimed at it, {use} held
			out.b = 8
		else:
			_bwhy = "window"
			out.m = _bot_go(pos, spot)
		return out
	# 6. hang out: with the others, drifting
	# (spread round the team, each at its own angle, and only walking when well off it: bots that all chased
	# the same drifting point kept shouldering each other into walls)
	var c := _team_center(pid) + Vector2.from_angle(t * 0.15 + pid * 1.7) * 2.2
	if c.distance_to(pos) > 1.8:
		_bwhy = "hang"
		out.m = _bot_go(pos, c) * 0.6
	return out


## How good a gun is for a bot (rough damage a second; joke guns ~0). A COPY counts double.
static func _gun_score(w: Dictionary) -> float:
	var spec: Dictionary = WEAPONS.get(str(w.w), {})
	if spec.is_empty():
		return 0.0
	var sc := float(spec.dmg) / maxf(0.05, float(spec.cd)) * float(spec.get("pellets", 1)) * (1.0 + 0.5 * float(int(spec.get("pierce", 1)) - 1))
	match str(spec.kind):
		"cone":
			sc *= 3.0       # (hits a crowd)
		"burst":
			sc *= 3.0       # (three rounds a pull)
		"laser", "trophy", "speaker":
			sc = 1.0
		"club", "shred":
			sc *= 0.5       # (you have to be in their face)
	return sc * (2.0 if bool(w.get("up", false)) else 1.0)


## A bot takes a Secret Santa roll only if it beats the worst gun it would drop (people leave the joke ones).
func _bot_wants(s: Dictionary, item: String) -> bool:
	var new_sc := _gun_score({"w": item})
	if (s.slots as Array).size() < _nslots(s):
		return new_sc > 50.0
	var worst := 1e9
	for w in s.slots:
		worst = minf(worst, 0.0 if _dry(w) else _gun_score(w))
	return new_sc > maxf(worst, 50.0)


## Out of everything (magazine and reserve) and no melee.
static func _dry(w: Dictionary) -> bool:
	return mag_of(w) > 0 and int(w.ammo) == 0 and int(w.get("res", 0)) == 0


static func _owns(s: Dictionary, wname: String) -> bool:
	for w in s.slots:
		if str(w.w) == wname:
			return true
	return false


## Before a bot takes a new gun with full hands, it holds the one it minds losing least (the STAPLER, a dry
## gun), so that's the one replaced (what people do in CoD).
func _bot_free_hand(s: Dictionary, bid: String) -> void:
	var slots: Array = s.slots
	if slots.size() < _nslots(s):
		return
	var taking := bid.begins_with("box.") and str(_box_at(int(bid.get_slice(".", 1))).get("state", "")) == "offer"
	if bid.begins_with("wall."):
		taking = not _owns(s, str(Floor.WALLBUYS[int(bid.get_slice(".", 1))][0]))
	if bid == "copier" and str(copier.state) == "ready":
		taking = true
	if not taking:
		return
	var worst := int(s.cur)
	var ws := 1e9
	for k in slots.size():
		var w: Dictionary = slots[k]
		var score := 0.0 if str(w.w) == "P9 PISTOL" else (1.0 if _dry(w) else 10.0 + (5.0 if bool(w.up) else 0.0))
		if score < ws:
			ws = score
			worst = k
	s.cur = worst


## A bot rides the elevator when every person still in the game is in the cab (or there are no people: then
## all but the one workaholic bot ride). Filler bots stay for the overtime of anyone who stays.
func _bot_rides(pid: int) -> bool:
	if (Net.lab == "deadline_shift" and _lab_stays(pid)) or Net.lab == "deadline_squad":
		return false
	var people := false
	for q in pl:
		if _is_bot(q) or not game.players_by_peer.has(q):
			continue
		var st := int(pl[q].st)
		if st == OUT:
			continue
		people = true
		var qp = game.players_by_peer.get(q)
		if st in [BENCH, HIRE] or not in_cab(qp.global_position):
			return false
	if not people:
		return pid != workaholic_bot
	return true


## CoD's training: in the Cubicle Farm, circle the nearest cubicle island (the BLOCKS loop), each bot its
## own way round; turn back if the way ahead is full of coworkers. ZERO outside the Farm (then: flee).
var _train_dir := {}


func _bot_train(pid: int, pos: Vector2) -> Vector2:
	if Floor.room_at(pos.x, pos.y) != Floor.FARM:
		return Vector2.ZERO
	var best := Vector2.ZERO
	var bd := 1e9
	for b in Floor.BLOCKS.slice(0, 6):
		var ic := Vector2((b[0] + b[1]) * 0.5, (b[2] + b[3]) * 0.5)
		var dd := ic.distance_to(pos)
		if dd < bd:
			bd = dd
			best = ic
	if bd > 6.0:
		return Vector2.ZERO
	var v := pos - best
	var sgn: float = _train_dir.get(pid, 1.0 if pid % 2 == 0 else -1.0)
	var tan := Vector2(-v.y, v.x).normalized() * sgn
	# keep about 3.3 m out from the island's middle (round its 4 x 2 m block, clear of the corners)
	var want := tan + v.normalized() * clampf((3.3 - v.length()) * 0.8, -0.6, 0.6)
	# coworkers in the way ahead: turn round
	var ahead := 0
	for d in crowd.z.values():
		var rel := Vector2(d.x, d.z) - pos
		if rel.length() < 2.6 and rel.normalized().dot(want.normalized()) > 0.6:
			ahead += 1
	var np: Vector2 = grid.slide(pos.x, pos.y, want.normalized().x * 1.2, want.normalized().y * 1.2, 0.4)
	if ahead >= 2 or np.distance_to(pos) < 0.6:
		_train_dir[pid] = -sgn
		want = Vector2(-tan.x, -tan.y) + v.normalized() * 0.3
	return want.normalized()


## The best of 8 directions away from a threat that isn't into a wall (and not away from the team).
func _bot_flee(pos: Vector2, threat: Vector2) -> Vector2:
	var best := (pos - threat).normalized()
	var bs := -1e9
	for k in 8:
		var dir := Vector2.from_angle(k * TAU / 8.0)
		var np: Vector2 = grid.slide(pos.x, pos.y, dir.x * 1.6, dir.y * 1.6, 0.4)
		var moved := np.distance_to(pos)
		if moved < 0.8 or Floor.room_at(np.x, np.y) == Floor.CAB:
			continue   # (never back into the elevator: a staying bot that did rode it)
		var score := np.distance_to(threat) * 2.0 + moved
		for d in crowd.z.values():
			var dd := Vector2(d.x, d.z).distance_to(np)
			if dd < 2.5:
				score -= (2.5 - dd) * 3.0
		if score > bs:
			bs = score
			best = dir
	return best


func _team_center(pid: int) -> Vector2:
	var sum := Vector2.ZERO
	var n := 0
	for q in pl:
		var qp = game.players_by_peer.get(q)
		if qp != null and int(pl[q].st) == UP and _on_floor(qp.global_position):
			sum += Vector2(qp.global_position.x, qp.global_position.z)
			n += 1
	return sum / n if n > 0 else _bot_pos(pid)


func _bot_heckle(p, t: float) -> Dictionary:
	var out := {"m": Vector2.ZERO, "a": Vector3(0, 0, 1), "b": 0}
	_bwhy = "heckle"
	if p.grab_target == null:
		var best = null
		var bd := 1e9
		for id in _pie_pile:
			var e = game.entities.get(id)
			# (only the pies still up on the balcony: walking at one that fell to the floor wedged bots on the rail)
			if e != null and is_instance_valid(e) and e.global_position.y > Floor.BALCONY_Y - 0.3 and _on_balcony(e.global_position):
				var d: float = e.global_position.distance_to(p.global_position)
				if d < bd:
					bd = d
					best = e
		if best != null:
			var to: Vector3 = best.global_position - p.global_position
			out.m = Vector2(to.x, to.z).limit_length(1.0)
			out.b = 2
	else:
		out.b = 2 | (4 if fmod(t, 1.5) < 0.1 else 0)
		var z := _nearest_z(Vector2(p.global_position.x, p.global_position.z), 30.0)
		if z > 0:
			var d2: Dictionary = crowd.z[z]
			out.a = Vector3(d2.x - p.global_position.x, -0.4, d2.z - p.global_position.z).normalized()
	return out


static func _on_balcony(at: Vector3) -> bool:
	return at.x > Floor.BALCONY_LO.x + 0.3 and at.x < Floor.BALCONY_HI.x - 0.3 and at.z > Floor.BALCONY_LO.y + 0.3 and at.z < Floor.BALCONY_HI.y - 0.3


## Where a bot walks to get at a coworker: one still outside a window is reached from inside that window.
func _z_spot(d: Dictionary) -> Vector2:
	if int(d.st) in [Crowd.S_OUT, Crowd.S_TEAR, Crowd.S_SWIPE] and str(d.e.get("kind", "")) == "window":
		var g := Floor.window_geo(int(d.e.w))
		return (g[0] as Vector2) - (g[1] as Vector2) * 1.5
	return Vector2(d.x, d.z)


func _nearest_z(pos: Vector2, rng: float, inside_only := false) -> int:
	var best := 0
	var bd := rng
	for id in crowd.z:
		var d: Dictionary = crowd.z[id]
		if inside_only and d.st == Crowd.S_OUT:
			continue
		var dist := Vector2(d.x, d.z).distance_to(pos)
		if dist < bd:
			bd = dist
			best = id
	return best


func _bot_window(pos: Vector2) -> int:
	var r := Floor.room_at(pos.x, pos.y)
	for w in Floor.WINDOWS.size():
		if boards[w] >= Floor.BOARDS or int(Floor.WINDOWS[w][0]) != r:
			continue
		var g := Floor.window_geo(w)
		if _nearest_z(g[0], 6.0) == 0:
			return w
	return -1


## What a bot buys next: [where to stand, the button to press there] (or [where, "slap"] for the jammed copier).
func _bot_spend_goal(_pid: int, s: Dictionary) -> Array:
	var money := int(s["$"])
	# my present / my copy: stay and take it
	for i in _box_spots():
		var bo := _box_at(i)
		if int(bo.owner) == _pid and (str(bo.state) == "spin" or (str(bo.state) == "offer" and _bot_wants(s, str(bo.item)))):
			return [_bot_spot("box.%d" % i), "box.%d" % i]
	if str(copier.state) == "jam":
		return [Floor.COPIER, "slap"]
	if str(copier.state) == "ready" and int(copier.owner) == _pid:
		return [_bot_spot("copier"), "copier"]
	# low on ammo in any wall gun: refill it at its wall (CoD players top up long before they're dry)
	for k in (s.slots as Array).size():
		var wk: Dictionary = s.slots[k]
		if mag_of(wk) <= 0 or str(wk.w) == "P9 PISTOL" or int(wk.get("res", 0)) > mag_of(wk):
			continue
		for i in Floor.WALLBUYS.size():
			var wbk: Array = Floor.WALLBUYS[i]
			if wbk[0] == str(wk.w) and room_open[int(wbk[1])] and money >= (COPY_REFILL if bool(wk.up) else int(WEAPONS[wbk[0]].refill)) + 300:
				return [_bot_spot("wall.%d" % i), "wall.%d" % i]
	# bone dry: refill at the wall (box guns can't be refilled: hold another gun meanwhile)
	var cw := _cur_weapon(s)
	if _dry(cw):
		for i in Floor.WALLBUYS.size():
			var wb0: Array = Floor.WALLBUYS[i]
			if wb0[0] == str(cw.w) and room_open[int(wb0[1])]:
				if money >= (COPY_REFILL if bool(cw.up) else int(WEAPONS[wb0[0]].refill)):
					return [_bot_spot("wall.%d" % i), "wall.%d" % i]
		for k in (s.slots as Array).size():
			if not _dry(s.slots[k]):
				s.cur = k
				break
	# the next door on the path to the power: Copy Room, then IT Closet (chip in above $500)
	if door_paid[1] >= 0:
		if money > 500:
			return _bot_door(1)
	elif not _owns(s, "KR-45 SMG") and money >= 500:
		return [_bot_spot("wall.0"), "wall.0"]
	elif door_paid[3] >= 0:
		if money > 500:
			return _bot_door(3)
	if not power and door_paid[3] < 0:
		return [_bot_spot("breaker"), "breaker"]
	# the door to the box's room (it starts in the Conference Room or the Break Room), then a first spin
	var bdoor := _bot_box_door()
	if bdoor >= 0 and money > 700 and door_paid[3] < 0:
		return _bot_door(bdoor)
	# the box to go to: the real one, or in a BUDGET SURPLUS the nearest idle one in an open room
	var bspot := int(box.spot)
	var bd := 1e9
	for i in _box_spots():
		var bo := _box_at(i)
		var bpos := _box_pos(i)
		var dd := bpos.distance_to(_bot_pos(_pid))
		if str(bo.state) == "idle" and room_open[int(Floor.BOX_SPOTS[i][0])] and dd < bd:
			bd = dd
			bspot = i
	var box_ok: bool = room_open[int(Floor.BOX_SPOTS[bspot][0])] and str(_box_at(bspot).get("state", "")) == "idle"
	var bk := "box.%d" % bspot
	if box_ok and int(s.spins) == 0 and (money >= BOX_PRICE + 200 or int(s.get("free_spin", 0)) > 0):
		return [_bot_spot(bk), bk]
	if power and round_no >= 6 and money >= COPIER_PRICE and str(copier.state) == "idle" and not bool(_cur_weapon(s).up) and str(_cur_weapon(s).w) != "P9 PISTOL":
		return [_bot_spot("copier"), "copier"]
	if power and door_paid[4] >= 0 and money > 900:
		return _bot_door(4)
	if power and door_paid[4] < 0 and (s.perks as Array).size() < MAX_PERKS:
		for pk in ["BULWARK BITTERS", "LAZARUS PILLS", "QUICKDRAW RYE", "TRIGGER TONIC", "PACKHORSE PORTER", "ADRENAL SHOT"]:
			var i := _perk_index(pk)
			if not (s.perks as Array).has(pk) and money >= int(PERK_INFO[pk].price) and room_open[int(Floor.PERKS[i][1])]:
				return [_bot_spot("perk.%d" % i), "perk.%d" % i]
	# a second real gun: the HOLE PUNCH in the Break Room
	if room_open[Floor.BREAK] and _owns(s, "KR-45 SMG") and _owns(s, "P9 PISTOL") and money >= 1600:
		var hp := 0
		while hp < Floor.WALLBUYS.size() - 1 and not (Floor.WALLBUYS[hp][0] == "12G PUMP" and int(Floor.WALLBUYS[hp][1]) == Floor.BREAK):
			hp += 1
		return [_bot_spot("wall.%d" % hp), "wall.%d" % hp]
	if box_ok and (money >= 2500 or int(s.get("free_spin", 0)) > 0 or (surplus_t > 0.0 and money >= SURPLUS_PRICE and int(s.spins) < 6)):
		return [_bot_spot(bk), bk]
	return []


## A bot's grenade: the target is 6.5-11 m away (a bot's throw lands about 9-10 m out) with 4+ coworkers
## bunched within 2.5 m of it, and no friend within 4.5 m of it (the blast knocks friends down for a second).
func _bot_nade_ok(pos: Vector2, zp: Vector2) -> bool:
	var dist := zp.distance_to(pos)
	if dist < 6.5 or dist > 11.0:
		return false
	for q in players():
		if not q.eliminated and Vector2(q.global_position.x, q.global_position.z).distance_to(zp) < 4.5:
			return false
	var n := 0
	for d in crowd.z.values():
		if Vector2(d.x, d.z).distance_to(zp) < 2.5:
			n += 1
	return n >= 4


## Where a bot stands to press a button (flat; 1 m out from its face).
## A bot presses a world button the way a person would: only when it could work (in reach and sight, enabled,
## affordable, the box not busy with someone else's spin), and never twice in a row after a refusal (it used to
## press every other tick, and the server log filled with "refused ... (rate)" / "(sight)" lines).
func _bot_press(pid: int, s: Dictionary, bid: String) -> void:
	var bm := BotBrain.mem(self, pid)
	var key := "press_" + bid
	if _now < float(bm.get(key, -9.0)):
		return
	if not _bot_press_ok(pid, s, bid):
		bm[key] = _now + 2.0
		return
	_bot_free_hand(s, bid)
	var why: String = buttons.press(pid, "m", bid)
	bm[key] = _now + (0.6 if why == "" else 3.0)


func _bot_press_ok(pid: int, s: Dictionary, bid: String) -> bool:
	var p = game.players_by_peer.get(pid)
	if p == null:
		return false
	var key := _bkey(bid)
	var at: Vector3 = buttons.pos_of(key)
	if not at.is_finite() or p.global_position.distance_to(at) > WorldButtons.REACH - 0.1 or not buttons.sight(p, at, key):
		return false
	if not button_enabled(pid, bid):
		return false
	if bid.begins_with("box."):
		var bo := _box_at(int(bid.get_slice(".", 1)))
		if bo.is_empty():
			return false
		match str(bo.state):
			"offer":
				return int(bo.owner) == pid   # (my present: take it)
			"idle":
				return int(s["$"]) >= box_price() or int(s.get("free_spin", 0)) > 0
			_:
				return false   # spinning or moving: busy
	return true


func _bot_spot(bid: String) -> Vector2:
	var at: Vector3 = buttons.spot_for(_bkey(bid), 1.0)
	return Vector2(at.x, at.z) if at.is_finite() else Vector2.ZERO


## A locked door's BUY plate on room a's side (where the bots come from), and where to stand for it.
func _bot_door(d: int) -> Array:
	var dd: Array = Floor.DOORS[d]
	var c := Floor.door_center(dd)
	var a := Floor.room_center(int(dd[2]))
	var sgn := signf(a.y - c.y) if dd[4] == "z" else signf(a.x - c.x)
	var bid := "door.%d.%d" % [d, 0 if sgn > 0.0 else 1]
	return [_door_side(d, 0), bid]


## The closed door from an open room into the real box's room (-1: it's open, or more than one door away).
func _bot_box_door() -> int:
	var r := int(Floor.BOX_SPOTS[int(box.spot)][0])
	if room_open[r]:
		return -1
	for d in Floor.DOORS.size():
		var dd: Array = Floor.DOORS[d]
		if door_paid[d] >= 0 and int(dd[3]) == r and room_open[int(dd[2])]:
			return d
	return -1


func _perk_index(pk: String) -> int:
	for i in Floor.PERKS.size():
		if perks[i] == pk:
			return i
	return -1


func _bot_pos(pid: int) -> Vector2:
	var p = game.players_by_peer.get(pid)
	return Vector2(p.global_position.x, p.global_position.z) if p != null else Vector2.ZERO


func _room_of_pos(v: Vector2) -> int:
	return Floor.room_at(v.x, v.y)


## The point in front of a door on the side you're on.
func _door_side(d: int, _r: int) -> Vector2:
	var dd: Array = Floor.DOORS[d]
	var c := Floor.door_center(dd)
	var a := Floor.room_center(int(dd[2]))
	var off := Vector2(0, signf(a.y - c.y)) if dd[4] == "z" else Vector2(signf(a.x - c.x), 0)
	return c + off * 0.9


## Path for bots: downhill on a breadth-first field from the goal (cached ~1 s per goal cell).
## A bot that wants to walk but hasn't got 0.35 m anywhere in 1.2 s is wedged (a desk corner, a doorframe,
## a pile of coworkers): it hops sideways for half a second, alternating sides, then tries again. (The
## deadline_shift lab used to teleport a wedged Jess to the 7 PM ride; now it counts unwedges instead.)
var _wedge := {}   # pid -> {"at": Vector3, "t": seconds without progress, "esc": seconds left, "k": escapes}
var unwedges := 0
var wedge_log: Array = []   # [x, z, why] per unwedge (labs print where bots get stuck)
var _bwhy := ""
var _wedge_why := {}            # what the bot being driven is walking for (set in bot_input)


func _unwedge(pid: int, inp: Dictionary, dt: float) -> Dictionary:
	var p = game.players_by_peer.get(pid)
	if p == null or inp.is_empty():
		return inp
	var w: Dictionary = _wedge.get(pid, {"at": p.global_position, "t": 0.0, "esc": 0.0, "k": 0})
	_wedge[pid] = w
	var m: Vector2 = inp.get("m", Vector2.ZERO)
	if float(w.esc) > 0.0:
		w.esc = float(w.esc) - dt
		var side := 1.0 if int(w.k) % 2 == 0 else -1.0
		var mv: Vector2 = (m.normalized() if m.length() > 0.1 else Vector2(0, 1)).rotated(side * PI * 0.5)
		inp["m"] = mv * 0.8 - m.normalized() * 0.4
		inp["b"] = int(inp.get("b", 0)) | (1 if float(w.esc) > 0.3 else 0)
		w.at = p.global_position
		return inp
	if m.length() < 0.3 or p.knocked > 0.0 or p.grab_target != null:
		w.t = 0.0
		w.at = p.global_position
		return inp
	if (p.global_position - (w.at as Vector3)).length() > 0.35:
		w.t = 0.0
		w.at = p.global_position
	else:
		w.t = float(w.t) + dt
		if float(w.t) > 1.2:
			w.t = 0.0
			w.esc = 0.5
			w.k = int(w.k) + 1
			unwedges += 1
			if wedge_log.size() < 400:
				wedge_log.append([snappedf(p.global_position.x, 0.1), snappedf(p.global_position.z, 0.1), _wedge_why.get(pid, ""),
					snappedf(p.global_position.y, 0.1), str(m.normalized().snappedf(0.1)), _wedge_probe(p)])
	return inp


## Nothing between two close points on the walk grid (a wall, a desk): slid along in half-metre steps.
func _clear_line(from: Vector2, to: Vector2) -> bool:
	var n := maxi(1, ceili(from.distance_to(to) / 0.5))
	var step := (to - from) / n
	var p := from
	for k in n:
		p = grid.slide(p.x, p.y, step.x, step.y, 0.4)
	return p.distance_to(to) < 0.25


## (labs) What a wedged bot is touching: the bodies within 0.55 m of its capsule's middle.
func _wedge_probe(p) -> String:
	var q := PhysicsShapeQueryParameters3D.new()
	var sp := SphereShape3D.new()
	sp.radius = 0.55
	q.shape = sp
	q.transform = Transform3D(Basis(), p.global_position)
	q.collision_mask = 0xFFFF
	q.exclude = [p.get_rid()]
	var out: Array = []
	for h in p.get_world_3d().direct_space_state.intersect_shape(q, 8):
		var c = h.collider
		if c == null:
			continue
		var nm: String = str(c.get("pname")) if c.get("pname") != null else (str(c.get_meta("kind", "")) if c.has_meta("kind") else c.get_class())
		if c is Node3D:
			nm += "@%s" % str(Vector2((c as Node3D).global_position.x, (c as Node3D).global_position.z).snappedf(0.1))
			if c is StaticBody3D:
				var cs = (c as Node).get_child(0) if (c as Node).get_child_count() > 0 else null
				nm += "[%s %s %s]" % [str((c as Node).get_path()).get_file(), str((c as Node).get_parent().name), str(cs.shape.size) if cs is CollisionShape3D and cs.shape is BoxShape3D else ""]
		out.append(nm)
	return ",".join(PackedStringArray(out))


func _bot_go(from: Vector2, to: Vector2) -> Vector2:
	# close and nothing in between on the walk grid: straight there (else round the desk / wall on the field)
	if from.distance_to(to) < 2.0 and _clear_line(from, to):
		return (to - from).limit_length(1.0)
	var gc := Floor.cell_at(to.x, to.y)
	var e: Array = _bot_goals.get(gc, [])
	if e.is_empty() or _now - float(e[1]) > 1.0:
		e = [grid.bfs([crowd._walk_cell(to)]), _now]
		_bot_goals[gc] = e
		if _bot_goals.size() > 40:
			_bot_goals.clear()
	var dir: Vector2 = grid.downhill(e[0], from.x, from.y)
	if dir == Vector2.ZERO:
		return (to - from).limit_length(1.0)
	return dir


func _drive_bots(dt: float) -> void:
	_bot_t += dt
	for pid in _bots:
		var bi := bot_input(pid, _bot_t)
		_wedge_why[pid] = _bwhy
		game.inputs[pid] = _unwedge(pid, bi, dt)
	if Net.lab == "smoke":
		game.inputs[1] = bot_input(1, _bot_t)
		if stage == "over" or (stage == "wait" and stage_t <= dt):
			_smoke["rounds"] = round_no
			_smoke["laid_off"] = laid_off
			_smoke["kills"] = stats.kills
			_smoke["shots"] = stats.shots
			_smoke["t"] = snappedf(_bot_t, 0.1)
			_smoke["results_chars"] = results_text().length()
			print("LAB smoke %s" % JSON.stringify(_smoke))
			_bots.clear()
			game.get_tree().quit()
		elif _bot_t > 900.0:
			print("LAB smoke FAIL: the shift never ended (%.0f s)" % _bot_t)
			game.get_tree().quit()


# ================================================================== labs

var _lab := {}


func _lab_bot(pid: int, nm: String, pos: Vector3, driven := true) -> void:
	game.spawn("player", pos, {"peer": pid, "name": nm, "color": Color.from_hsv(fmod(pid * 0.17, 1.0), 0.6, 0.9)})
	if driven:
		_bots.append(pid)


func _lab_start() -> void:
	match Net.lab:
		"deadline_down":
			stage = "lab"
			_lab = {"step": 0, "t": 0.0}
		"deadline_shift":
			seed(13)
			for k in 3:
				_lab_bot(900 + k, ["Kevin", "Jess", "Barb"][k], Floor.START + Vector3(k * 1.3 - 1.3, 0.5, 1.2))
			_lab = {"t": 0.0, "power_r": 0, "spin_r": 0, "copy_r": 0, "elev": []}
			workaholic_bot = 0
		"deadline_squad":
			# the balance run: 4 bots that can be hurt play until they're all down (seed: --seed=N on the command line)
			var sd := 7
			for a in OS.get_cmdline_user_args():
				if str(a).begins_with("--seed="):
					sd = int(str(a).get_slice("=", 1))
			seed(sd)
			for k in 3:
				_lab_bot(900 + k, ["Kevin", "Jess", "Barb"][k], Floor.START + Vector3(k * 1.3 - 1.3, 0.5, 1.2))
			_lab = {"t": 0.0, "seed": sd, "rt": {}, "downs": {}}
			workaholic_bot = 0
		"deadline_buttons", "deadline_cod":
			stage = "lab"
			_lab = {"t": 0.0, "step": 0}
		"deadline_hud":
			stage = "lab"
			_lab = {"t": 0.0}
		"deadline_pad":
			stage = "lab"
			power = true
			_lab = {"t": 0.0}
			_lab_bot(900, "Kevin", Floor.START + Vector3(3.0, 0.5, 0.0), false)
		"deadline_box", "deadline_trap", "deadline_egg":
			stage = "lab"
			power = true
			_lab = {"t": 0.0, "step": 0}
		"deadline_spectate", "deadline_elevator":
			stage = "lab"
			power = true
			_lab = {"t": 0.0, "fails": []}
			_lab_bot(900, "Kevin", Floor.START + Vector3(2.0, 0.5, 0.0), false)
			_lab_bot(901, "Jess", Floor.START + Vector3(-2.0, 0.5, 0.0), false)
		"deadline_gunfeel":
			stage = "lab"
		"deadline_human", "deadline_human_lag":
			stage = "lab"
			_lab = {"t": 0.0, "kid": 0, "si": HUMAN_STEPS.find_custom(func(x): return str(x[0]) == "aim0") if OS.get_cmdline_user_args().has("--aim-only") else 0, "sent": false, "wait": 2.0, "fails": [], "res": {}, "rep": {}, "rep_t": 0.0}
		"deadline_box_start", "deadline_perk_shuffle", "deadline_perk_fixed":
			stage = "lab"
			_lab = {"t": 0.0, "kids": [], "logs": [], "rep": {}, "late_t": -1.0}
			_lab_seed_data()
		"deadline_path":
			stage = "lab"
			# (round 4: the last set opens every door, and tests the new rooms with sprinters)
			_lab = {"sets": [[], [0], [0, 2], [1, 3], [4], [5, 6], range(Floor.DOORS.size())], "si": -1, "rooms": [], "ri": 0, "t": 0.0,
				"fails": [], "tests": 0, "max_stuck": 0.0, "closed_ok": true, "board_ok": true, "times": []}
		"deadline_scale":
			stage = "lab"
			shift_end = 99
			_lab = {"n": 1, "ns": [1, 4, 12, 16], "ni": 0, "r": 0, "t": 0.0, "max_alive": 0, "max_packet": 0,
				"chunks": 0, "snaps": 0, "bytes": 0, "counts": {}, "bad_counts": [], "last": {}}


var _gunlab: Node = null   # games/deadline/gunfeel_lab.gd (deadline_gunfeel)


func _lab_tick(dt: float) -> void:
	match Net.lab:
		"deadline_gunfeel":
			_gunlab.tick(dt)
		"deadline_down":
			_lab_down(dt)
		"deadline_scale":
			_lab_scale(dt)
		"deadline_path":
			_lab_path(dt)
		"deadline_box":
			_lab_box(dt)
		"deadline_shift":
			_lab_shift(dt)
		"deadline_squad":
			_lab_squad(dt)
		"deadline_egg":
			_lab_egg(dt)
		"deadline_trap":
			_lab_trap(dt)
		"deadline_buttons":
			_lab_buttons(dt)
		"deadline_hud":
			_lab_hud(dt)
		"deadline_cod":
			_lab_cod(dt)
		"deadline_pad":
			_lab_pad(dt)
		"deadline_box_start", "deadline_perk_shuffle", "deadline_perk_fixed":
			_lab_seed_net(dt)
		"deadline_human", "deadline_human_lag":
			_lab_human(dt)
		"deadline_spectate":
			_lab_spectate(dt)
		"deadline_elevator":
			_lab_elevator(dt)


const ROOM_SPOTS := {0: Vector2(0, -0.5), 1: Vector2(-18, 10), 2: Vector2(0, 13), 3: Vector2(17, 11), 4: Vector2(4, -12),
	5: Vector2(16, -12.5), 6: Vector2(-6, -9.3), 7: Vector2(-15, -9.3),
	9: Vector2(-30, -10), 10: Vector2(-30, 8), 11: Vector2(-28, -19), 12: Vector2(0, -20), 13: Vector2(18, -20), 14: Vector2(32, -20), 15: Vector2(32, 14)}


## deadline_path (round 4, the bigger map): with every door open, the walk grid reaches every room's every
## floor cell from the Farm (no island cut off by furniture), every room has a way in for coworkers, every door
## joins the two rooms it says, and every window's outside is outside (no window on an inside wall).
func _lab_map_check() -> void:
	var probs: Array = []
	var start := Floor.cell_at(Floor.START.x, Floor.START.z)
	var dist: PackedInt32Array = grid.bfs([start])
	var unreached := {}
	for c in grid.room.size():
		var r: int = grid.room[c]
		if r >= 0 and r != Floor.CAB and grid.walkable(c) and dist[c] >= (1 << 20):
			unreached[Floor.ROOMS[r][0]] = int(unreached.get(Floor.ROOMS[r][0], 0)) + 1
	if not unreached.is_empty():
		probs.append("unreached %s" % str(unreached))
	for r in Floor.ROOMS.size():
		if r == Floor.CAB:
			continue
		var n := 0
		for e in _entries:
			if int(e.room) == r:
				n += 1
		if n == 0:
			probs.append("no way in: %s" % Floor.ROOMS[r][0])
	for d in Floor.DOORS.size():
		var dd: Array = Floor.DOORS[d]
		var c := Floor.door_center(dd)
		var off := Vector2(0, 0.5) if dd[4] == "z" else Vector2(0.5, 0)
		var rs := [Floor.room_at((c - off).x, (c - off).y), Floor.room_at((c + off).x, (c + off).y)]
		if not (rs.has(int(dd[2])) and rs.has(int(dd[3]))):
			probs.append("door %d joins %s" % [d, str(rs)])
		if (grid.door_edges[d] as Array).is_empty():
			probs.append("door %d has no walk edges" % d)
	for w in Floor.WINDOWS.size():
		var g := Floor.window_geo(w)
		var outp: Vector2 = g[0] + (g[1] as Vector2) * 1.5
		var inp: Vector2 = g[0] - (g[1] as Vector2) * 0.5
		if Floor.room_at(outp.x, outp.y) >= 0 or Floor.room_at(inp.x, inp.y) != int(Floor.WINDOWS[w][0]):
			probs.append("window %d" % w)
	lab_m["map_cells"] = grid.room.size()
	lab_m["map_problems"] = probs
	if not probs.is_empty():
		_lab.fails.append("map")


## deadline_path: for each set of open doors and each open room, coworkers from every active entry
## reach a dummy in that room within 25 s; closed doors keep them out; none stays stuck 6 s;
## boarded windows are torn down before anyone climbs through.
func _lab_path(dt: float) -> void:
	_lab.t = float(_lab.t) + dt
	if (_lab.rooms as Array).is_empty() or int(_lab.ri) >= (_lab.rooms as Array).size():
		_lab.si = int(_lab.si) + 1
		if int(_lab.si) >= (_lab.sets as Array).size():
			lab_m["tests"] = _lab.tests
			lab_m["misses"] = _lab.fails
			lab_m["max_stuck_s"] = snappedf(float(_lab.max_stuck), 0.1)
			lab_m["closed_doors_stop_them"] = _lab.closed_ok
			lab_m["boards_first"] = _lab.board_ok
			var tt: Array = _lab.times
			tt.sort()
			lab_m["slowest_s"] = tt[-1] if not tt.is_empty() else 0.0
			var ok: bool = (_lab.fails as Array).is_empty() and bool(_lab.closed_ok) and bool(_lab.board_ok) and float(_lab.max_stuck) < 6.0
			lab_m["result"] = "ok" if ok else "FAIL"
			lab_report()
			return
		# reset doors to this set
		for d in Floor.DOORS.size():
			door_paid[d] = 0
			grid.set_door(d, false)
		room_open.fill(false)
		room_open[Floor.FARM] = true
		for d in _lab.sets[_lab.si]:
			_open_door(d, 0)
		var rooms: Array = []
		var all_open: bool = (_lab.sets[_lab.si] as Array).size() == Floor.DOORS.size()
		for r in Floor.ROOMS.size():
			if room_open[r] and r != Floor.CAB and (r >= Floor.ACCOUNTING or not all_open):
				rooms.append(r)
		_lab.rooms = rooms
		_lab.spd = Crowd.SPRINT if all_open else Crowd.JOG
		if all_open:
			_lab_map_check()
		_lab.ri = 0
		_lab.t = 0.0
		_lab.phase = "new"
		if (_lab.sets[_lab.si] as Array).is_empty():
			_lab.closed_test = true
		return
	var room: int = _lab.rooms[_lab.ri]
	var goal: Vector2 = ROOM_SPOTS[room]
	var host = game.players_by_peer.get(1)
	if host != null and host.global_position.z < 20.0:
		respawn(host, Floor.SECURITY + Vector3(0, 1, 0))
	if str(_lab.phase) == "new":
		crowd.clear_all()
		boards.fill(1)
		for e in _entries:
			if room_open[int(e.room)]:
				crowd.spawn(Crowd.INTERN, e, 9999.0, float(_lab.get("spd", Crowd.JOG)))
		_lab.n = crowd.alive()
		_lab.t = 0.0
		_lab.phase = "run"
		_lab.reached = {}
		return
	crowd.targets = [[1, goal]]
	for id in crowd.z:
		var d: Dictionary = crowd.z[id]
		_lab.max_stuck = maxf(float(_lab.max_stuck), float(d.stuck))
		if float(d.stuck) > 6.0 and float(d.stuck) - dt <= 6.0:
			print("STUCK %s at %.1f,%.1f st=%d entry=%s goal=%s" % [id, d.x, d.z, d.st, str(d.e.pos), str(goal)])
		if d.st == Crowd.S_CLIMB and str(d.e.kind) == "window" and boards[int(d.e.w)] > 0:
			_lab.board_ok = false
		if Vector2(d.x, d.z).distance_to(goal) < 1.8:
			_lab.reached[id] = true
		var cr := Floor.room_at(d.x, d.z)
		if cr >= 0 and cr != Floor.CAB and not room_open[cr]:
			_lab.closed_ok = false
	if (_lab.reached as Dictionary).size() >= int(_lab.n) or float(_lab.t) > 30.0:
		_lab.tests = int(_lab.tests) + 1
		_lab.times.append(snappedf(float(_lab.t), 0.1))
		if (_lab.reached as Dictionary).size() < int(_lab.n):
			_lab.fails.append("doors%s_room%d_%d/%d" % [str(_lab.sets[_lab.si]), room, (_lab.reached as Dictionary).size(), _lab.n])
		# closed-door check: farm only, aim at the (closed) Conference Room: nobody gets in
		if bool(_lab.get("closed_test", false)):
			_lab.closed_test = false
			crowd.clear_all()
			for e in _entries:
				if room_open[int(e.room)]:
					crowd.spawn(Crowd.INTERN, e, 9999.0, Crowd.JOG)
			_lab.phase = "closed"
			_lab.t = 0.0
			return
		_lab.ri = int(_lab.ri) + 1
		_lab.phase = "new"
	if str(_lab.get("phase", "")) == "closed":
		crowd.targets = [[1, ROOM_SPOTS[6]]]


## deadline_box: roll weights; the box moves after 6-10 uses (refund); re-gift after 8 s; the copier
## (5 s, a jam needs 3 slaps).
func _lab_box(dt: float) -> void:
	_lab.t = float(_lab.t) + dt
	var host = game.players_by_peer.get(1)
	if host == null:
		return
	var s := _pstate(1)
	var t: float = _lab.t
	match int(_lab.step):
		0:
			var counts := {}
			for k in 4000:
				var r := _roll()
				counts[r] = int(counts.get(r, 0)) + 1
			var total := 0
			for r in ROLLS:
				total += int(r[1])
			var worst := 0.0
			for r in ROLLS:
				var want: float = float(r[1]) / total
				var got: float = float(counts.get(r[0], 0)) / 4000.0
				worst = maxf(worst, absf(got - want))
			lab_m["roll_worst_err"] = snappedf(worst, 0.001)
			_lab_bot(900, "Thief", host.global_position + Vector3(1, 0.5, 0), false)
			_lab.step = 1
			_lab.uses = 0
			_lab.t = 0.0
			s["$"] = 99999
		1:   # spin until OUT OF OFFICE
			if str(box.state) == "idle":
				_lab_press(host, "box.%d" % int(box.spot))
				_lab.uses = int(_lab.uses) + 1
			elif str(box.state) == "offer":
				_lab_press(host, "box.%d" % int(box.spot))
			elif str(box.state) == "moving":
				lab_m["moved_after_uses"] = int(_lab.uses) - 1
				lab_m["refunded"] = int(s["$"]) == 99999 - (int(_lab.uses) - 1) * BOX_PRICE
				_lab.spot0 = int(box.spot)
				_lab.step = 2
		2:
			if str(box.state) == "idle":
				lab_m["new_spot"] = int(box.spot) != int(_lab.spot0)
				_lab.step = 3
				_lab_press(host, "box.%d" % int(box.spot))
				_lab.t = 0.0
		3:   # someone else can't take it before 8 s, can after
			var thief = game.players_by_peer.get(900)
			var ts := _pstate(900)
			if str(box.state) == "offer":
				var before := str(_cur_weapon(ts).w)
				if float(box.t) > 3.0 and float(box.t) < 3.0 + dt * 1.5:
					_lab_press(thief, "box.%d" % int(box.spot), 0.8)
					lab_m["early_steal_blocked"] = str(box.state) == "offer"
				if float(box.t) > 8.2:
					_lab_press(thief, "box.%d" % int(box.spot), 0.8)
					lab_m["regift_after_8"] = str(box.state) == "idle" and str(_cur_weapon(ts).w) != before
					_lab.step = 4
					_lab.t = 0.0
		4:   # the copier, forced jam
			if t < dt * 1.5:
				s.slots = [_weapon("KR-45 SMG")]
				s.cur = 0
				_lab.force_jam = true
				_lab_press(host, "copier")
				lab_m["copying"] = str(copier.state) == "copy"
			if str(copier.state) == "jam":
				respawn(host, Vector3(Floor.COPIER.x, 1, Floor.COPIER.y + 0.6))
				if int(t * 10) % 5 == 0:
					host.slap_anim = 0.25
			if str(copier.state) == "ready":
				lab_m["tray"] = true
				_lab_press(host, "copier")
			if t > 2.0 and str(copier.state) == "idle":
				var w := _cur_weapon(s)
				lab_m["copy_name"] = _wname(w)
				lab_m["copy_up"] = bool(w.up)
				var ok: bool = float(lab_m.roll_worst_err) < 0.03 and int(lab_m.get("moved_after_uses", 0)) >= 6 and int(lab_m.get("moved_after_uses", 0)) <= 10 \
					and lab_m.get("refunded", false) and lab_m.get("new_spot", false) and lab_m.get("early_steal_blocked", false) and lab_m.get("regift_after_8", false) \
					and lab_m.get("copy_up", false) and str(lab_m.copy_name) == "BULLET HOSE" and lab_m.get("tray", false)
				lab_m["result"] = "ok" if ok else "FAIL"
				lab_report()
			elif t > 15.0:
				lab_m["result"] = "FAIL copier"
				lab_report()


## deadline_trap: SHAFT DOORS kills pay whoever bought the trap; a friend shoved in goes down, is
## dropped in the lobby, and it's blamed on the buyer.
func _lab_trap(dt: float) -> void:
	_lab.t = float(_lab.t) + dt
	var host = game.players_by_peer.get(1)
	if host == null:
		return
	var s := _pstate(1)
	var t: float = _lab.t
	match int(_lab.step):
		0:
			_lab_bot(900, "Kevin", Vector3(-3, 0.5, 13), false)
			respawn(host, Vector3(-3, 1, 11))
			s["$"] = 1000
			_lab_press(host, "trap.2")
			respawn(host, Vector3(-3, 1, 11))
			lab_m["paid"] = int(s["$"]) == 0
			lab_m["on"] = str(traps[2].state) == "on"
			crowd.spawn(Crowd.INTERN, {"kind": "stairs", "pos": Vector2(-4.0, 15.6)}, 9999.0, Crowd.WALK)
			_lab.step = 1
			_lab.t = 0.0
			_lab.money = int(s["$"])
		1:
			crowd.targets = [[1, Vector2(-9.5, 16.0)]]
			for d in crowd.z.values():
				d.vx = -3.0   # shoved toward the shaft
			if crowd.alive() == 0 or t > 6.0:
				lab_m["shaft_kill"] = crowd.alive() == 0
				lab_m["kill_paid"] = int(s["$"]) > int(_lab.money)
				var bot = game.players_by_peer.get(900)
				respawn(bot, Vector3(-7.0, 1.0, 15.9))
				_lab.step = 2
				_lab.t = 0.0
		2:
			if t > 1.0:
				var ks: Dictionary = pl[900]
				var bot2 = game.players_by_peer.get(900)
				lab_m["friend_down"] = int(ks.st) == DOWN
				lab_m["in_lobby"] = Vector2(bot2.global_position.x, bot2.global_position.z).distance_to(Vector2(Floor.LOBBY.x, Floor.LOBBY.z)) < 2.0
				lab_m["blamed"] = int(s.blame) == 1
				var ok: bool = lab_m.paid and lab_m.on and lab_m.shaft_kill and lab_m.kill_paid and lab_m.friend_down and lab_m.in_lobby and lab_m.blamed
				lab_m["result"] = "ok" if ok else "FAIL"
				lab_report()


## deadline_egg: 3 Manager keycards -> the safe -> 45 s upload -> THE PROMOTION; the 3 radios -> a dance.
func _lab_egg(dt: float) -> void:
	_lab.t = float(_lab.t) + dt
	var host = game.players_by_peer.get(1)
	if host == null:
		return
	var s := _pstate(1)
	var t: float = _lab.t
	match int(_lab.step):
		0:
			if t < dt * 1.5:
				for k in 3:
					var id: int = crowd.spawn(Crowd.MANAGER, {"kind": "stairs", "pos": Vector2(-6.0 + k * 3.0, -1.0)}, 10.0, 1.0)
					_hit(1, id, 999.0, Vector2.ZERO, "gun")
				lab_m["cards_dropped"] = int(egg.dropped)
			elif t > 0.5:
				for dr in drops:
					respawn(host, Vector3(dr.pos.x, 1.0, dr.pos.y))
					break
				if drops.is_empty() or t > 6.0:
					lab_m["cards"] = int(egg.cards)
					_lab.step = 1
					_lab.t = 0.0
		1:
			respawn(host, Vector3(SAFE.x, 1.0, SAFE.y + 0.6))
			_lab_press(host, "safe")
			lab_m["safe_open"] = bool(egg.safe)
			_lab.step = 2
			_lab.t = 0.0
		2:
			if host.global_position.distance_to(Vector3(UPLOAD.x, 1.0, UPLOAD.y)) > 1.0:
				respawn(host, Vector3(UPLOAD.x, 1.0, UPLOAD.y))
			if bool(egg.done) or t > UPLOAD_T + 5.0:
				lab_m["upload_s"] = snappedf(t, 0.5)
				lab_m["promoted"] = bool(egg.done)
				lab_m["all_perks"] = (s.perks as Array).size() == PERK_INFO.size()
				lab_m["golden_stapler"] = bool(_cur_weapon(s).up) and str(_cur_weapon(s).w) == "P9 PISTOL"
				var got := false
				for a in awarded:
					if a[0] == 1 and a[1] == "THE PROMOTION":
						got = true
				lab_m["award"] = got
				_lab.step = 3
				_lab.t = 0.0
		3:
			if t < dt * 1.5:
				_lab.zid = crowd.spawn(Crowd.INTERN, {"kind": "stairs", "pos": Vector2(0.0, -1.0)}, 9999.0, Crowd.WALK)
				crowd.targets = [[1, Vector2(10.0, -1.0)]]
			var k := int(t / 0.3)
			if k < RADIOS.size():
				respawn(host, Vector3(RADIOS[k].x, 1.0, RADIOS[k].y))
				host.slap_anim = 0.25
			elif not _lab.has("z0") and crowd.dance_t > 0.0:
				var d: Dictionary = crowd.z.get(int(_lab.zid), {})
				if not d.is_empty():
					_lab.z0 = Vector2(d.x, d.z)
					_lab.zt = t
			elif _lab.has("z0") and t > float(_lab.zt) + 2.0:
				var d2: Dictionary = crowd.z.get(int(_lab.zid), {})
				lab_m["dance"] = not d2.is_empty() and Vector2(d2.x, d2.z).distance_to(_lab.z0) < 0.3
				var ok: bool = int(lab_m.get("cards", 0)) == 3 and lab_m.get("safe_open", false) and lab_m.get("promoted", false) \
					and absf(float(lab_m.get("upload_s", 0.0)) - UPLOAD_T) < 1.5 and lab_m.get("all_perks", false) and lab_m.get("golden_stapler", false) \
					and lab_m.get("award", false) and lab_m.get("dance", false)
				lab_m["result"] = "ok" if ok else "FAIL"
				lab_report()
			elif t > 8.0:
				lab_m["result"] = "FAIL radios"
				lab_report()


## In deadline_shift, Jess (901) rides at 7 PM and Barb (902) never rides.
## deadline_squad (a tuning run, not in META.labs): 4 bots that can go down play the endless night until the
## squad wipes. Prints the round they reached and each round's length. CoD's curve: a squad of 4 should
## usually fall somewhere in rounds 10-20. Run: godot --headless ... --mode=deadline --lab=deadline_squad -- --seed=N
func _lab_squad(dt: float) -> void:
	_lab.t = float(_lab.t) + dt
	game.inputs[1] = _unwedge(1, bot_input(1, _bot_t), dt)
	var rt: Dictionary = _lab.rt
	rt[str(round_no)] = float(rt.get(str(round_no), 0.0)) + dt
	if int(_lab.t / 60.0) != int((_lab.t - dt) / 60.0):
		var hp: Array = []
		for pid in pl:
			var qq = game.players_by_peer.get(pid)
			hp.append("%s:%s$%d%s" % [pl[pid].name, ["UP", "DOWN", "BENCH", "OUT", "HIRE"][int(pl[pid].st)], int(pl[pid]["$"]), str(Vector3i(qq.global_position)) if qq else ""] + "[%s|%s]" % [",".join(PackedStringArray(pl[pid].perks)).replace("SECOND ", "2").left(30), _wname(_cur_weapon(pl[pid]))])
		print("T%d r%d alive=%d queue=%d %s" % [int(_lab.t), round_no, crowd.alive(), queue, " ".join(PackedStringArray(hp))])
	if last_t > 90.0 and not _lab.has("lone"):
		_lab.lone = true   # (a round that won't end: where its last coworker is and what it's doing)
		for d in crowd.z.values():
			print("LONE r%d %s" % [round_no, str({"k": d.k, "st": d.st, "x": snappedf(d.x, 0.1), "z": snappedf(d.z, 0.1), "y": d.y, "e": d.e, "stuck": d.stuck, "far": d.far, "spd": d.spd, "legs": d.legs, "room": Floor.room_at(d.x, d.z)})])
	if stage == "over" or (stage == "wait" and stage_t <= dt) or float(_lab.t) > 3600.0:
		lab_m["seed"] = _lab.seed
		lab_m["wiped_round"] = round_no
		lab_m["laid_off"] = laid_off
		lab_m["game_min"] = snappedf(float(_lab.t) / 60.0, 0.1)
		lab_m["downs"] = stats.downs
		lab_m["kills"] = stats.kills
		var rs := {}
		for k in rt:
			rs[k] = int(rt[k])
		lab_m["round_s"] = rs
		lab_m["unwedges"] = unwedges
		lab_m["swipes"] = swipes
		lab_m["oob"] = oob_moves
		var thrown := 0
		for pid in pl:
			thrown += int(pl[pid].get("thrown", 0))
		lab_m["toner_thrown"] = thrown
		lab_m["crawlers"] = crowd.crawlers
		lab_m["down_log"] = down_log
		lab_m["result"] = "ok"
		print("WEDGES %s" % JSON.stringify(wedge_log))
		lab_report()


func _lab_stays(pid: int) -> bool:
	return (pid == 901 and rides == 0) or pid == 902


## deadline_shift: 4 bots play the whole shift. Power by round 5, a box spin by round 5, a Copier use
## by round 9, the CEO killed, the elevator taken at 5 PM, the right awards. Two workaholic bots
## stay: one rides at 7 PM, the other is wiped in overtime and gets no CLOCKED OUT.
func _lab_shift(dt: float) -> void:
	_lab.t = float(_lab.t) + dt
	if int(_lab.t / 30.0) != int((_lab.t - dt) / 30.0):
		print("T%d r%d stage=%s queue=%d alive=%d ms/tick: %s | engine physics %.2f ms, process %.2f ms, objects %d, nodes %d" % [int(_lab.t), round_no, stage, queue, crowd.alive(), prof_text(),
			Performance.get_monitor(Performance.TIME_PHYSICS_PROCESS) * 1000.0, Performance.get_monitor(Performance.TIME_PROCESS) * 1000.0,
			Performance.get_monitor(Performance.OBJECT_COUNT), Performance.get_monitor(Performance.OBJECT_NODE_COUNT)])
	game.inputs[1] = _unwedge(1, bot_input(1, _bot_t), dt)   # (the host bot hops out of a wedge too: under load it once missed the 5 PM ride)
	if power and int(_lab.power_r) == 0:
		_lab.power_r = round_no
	if int(_lab.spin_r) == 0:
		for pid in pl:
			if int(pl[pid].spins) > 0:
				_lab.spin_r = round_no
	if int(_lab.copy_r) == 0:
		for pid in pl:
			if int(pl[pid].get("copies", 0)) > 0:
				_lab.copy_r = round_no
	if stage == "elevator" and not (_lab.elev as Array).has(round_no):
		_lab.elev.append(round_no)
	# the overtime crew is helped along: invincible until the 7 PM ride, then Barb gets laid off
	if rides >= 1 and rides < 2:
		for pid in [901, 902]:
			if pl.has(pid) and int(pl[pid].st) == DOWN:
				_revive(pid, 0)
			if pl.has(pid):
				pl[pid].hp = pl[pid].max
	# The bots walk to the 7 PM ride themselves: a wedged bot hops sideways out of it (_unwedge).
	# (a last-resort net for a slow machine; jess_teleported in the report says if it was ever needed)
	if rides == 1 and stage == "elevator" and elevator_t < 3.0 and pl.has(901) and int(pl[901].st) == UP:
		var jp = game.players_by_peer.get(901)
		if jp != null and not in_cab(jp.global_position):
			_lab["jess_tp"] = true
			respawn(jp, Vector3(0, 1.0, 19.2))
	if rides >= 2 and pl.has(902) and int(pl[902].st) == UP:
		pl[902].hit_t = 0.0
		_hurt(902, 9, Vector2(0, 0))
	# lab assist: a coworker that has been around 40 s (a crawler in a corner...) just leaves, so a slow
	# headless machine still finishes; the CEO is never helped
	for id in crowd.z.keys():
		if crowd.z[id].k != Crowd.CEO and float(crowd.z[id].life) > 40.0:
			crowd.kill(id, Vector2(0, 1), 0, "lab")
	# Everything is decided once Barb (the second workaholic) is down after the 7 PM ride: stop there instead
	# of playing out his bleed-out. 15 game minutes is the safety cap (a bot that can't reach the elevator).
	var decided: bool = rides >= 2 and pl.has(902) and int(pl[902].st) != UP
	if decided or stage == "over" or (stage == "wait" and stage_t <= dt) or float(_lab.t) > 900.0:
		var titles := {}
		for a in awarded:
			var k := "%s:%d" % [a[1], a[0]]
			titles[k] = int(titles.get(k, 0)) + 1
		lab_m["power_round"] = _lab.power_r
		lab_m["first_spin_round"] = _lab.spin_r
		lab_m["copier_round"] = _lab.copy_r
		lab_m["ceo_kills"] = int(stats.get("ceo", 0))
		lab_m["elevators_at"] = _lab.elev
		lab_m["rode"] = rode.duplicate()
		lab_m["clocked_host"] = titles.has("CLOCKED OUT:1")
		lab_m["lunch_all"] = titles.has("MADE IT TO LUNCH:1") and titles.has("MADE IT TO LUNCH:900") and titles.has("MADE IT TO LUNCH:902")
		lab_m["jess_ot"] = titles.has("CLOCKED OUT:901") and titles.has("OVERTIME:901")
		lab_m["jess_teleported"] = bool(_lab.get("jess_tp", false))
		lab_m["unwedges"] = unwedges
		lab_m["oob"] = oob_moves
		print("WEDGES %s" % JSON.stringify(wedge_log))
		lab_m["barb_no_clockout"] = not titles.has("CLOCKED OUT:902")
		lab_m["barb_left_behind"] = titles.has("LEFT BEHIND:902")
		lab_m["laid_off"] = laid_off
		lab_m["rounds"] = round_no
		lab_m["game_min"] = snappedf(float(_lab.t) / 60.0, 0.1)
		lab_m["downs"] = stats.downs
		lab_m["perks_bought"] = int(stats.get("perks", 0))
		if perks != Floor.classic_perks():
			lab_m["perk_order"] = perks
		# Spin and Copier rounds have a round of slack: the whole shift is one chaotic run, and any change
		# to the level's bodies (e.g. the hard walls) reroutes it; over seeds the bots spin in round 4-5
		# and copy in 6-9.
		var ok: bool = int(_lab.power_r) > 0 and int(_lab.power_r) <= 5 and int(_lab.spin_r) > 0 and int(_lab.spin_r) <= 5 \
			and int(_lab.copy_r) > 0 and int(_lab.copy_r) <= 9 and int(lab_m.ceo_kills) >= 1 and (_lab.elev as Array).has(8) \
			and (_lab.elev as Array).has(10) and lab_m.clocked_host and lab_m.lunch_all and lab_m.jess_ot and lab_m.barb_no_clockout
		lab_m["result"] = "ok" if ok else "FAIL"
		lab_report()


## A lab player presses a button the way a client would: stand at its spot, aim, click (the server path).
func _lab_press(p, bid: String, side := 0.0) -> String:
	respawn(p, buttons.spot_for(_bkey(bid), 1.0) + Vector3(side, 0.1, 0))
	buttons._rate.erase(p.peer_id)   # (a lab presses many buttons in one tick: past the 8-a-second limit)
	buttons.aim_at(p.peer_id, _bkey(bid))
	var r: String = buttons.press(p.peer_id, "m", bid)
	buttons.aim_at(p.peer_id, "")
	return r


## deadline_buttons: every buy / use spot is a world button now (no pads). Each button sits on its object
## (inside the floor, at hand height, none on top of another) with a walkable spot in front; each one does its
## job when pressed from there (doors, wall weapons, snacks, the breaker, the box, the copier, the traps, the
## PA, the safe), refusals change nothing (no power, no money, already have it), one-sided (a door's far plate
## can't be pressed through the door), out of reach = refused; holding FIX boards a window back up (+$10 a
## board); every LED has a text.
func _lab_buttons(dt: float) -> void:
	_lab.t = float(_lab.t) + dt
	var host = game.players_by_peer.get(1)
	if host == null:
		return
	var s := _pstate(1)
	var t: float = _lab.t
	var fails: Array = lab_m.get("problems", [])
	match int(_lab.step):
		0:
			if t < 0.5:
				return   # (let the first state packet reach the host's client side)
			power = false
			# where they are
			var keys: Array = buttons.all.keys()
			lab_m["buttons"] = keys.size()
			for k in keys:
				var at: Vector3 = buttons.pos_of(k)
				var sp: Vector3 = buttons.spot_for(k, 1.0)
				if k.begins_with("m|box.") and not _box_spots().has(int(k.get_slice(".", 1))):
					continue   # (the box's other spots are out of the world until it moves there)
				var in_car: bool = k == "m|clockout" and in_cab(Vector3(at.x, 1.0, at.z - 0.2))   # (CLOCK OUT is in the car, past the floor's edge)
				if at.y < 0.25 or at.y > 2.0 or ((at.x < Floor.LO.x or at.x > Floor.HI.x or at.z < Floor.LO.y or at.z > Floor.HI.y) and not in_car):
					fails.append("place %s %s" % [k, str(at.snapped(Vector3.ONE * 0.01))])
				if not grid.walkable(Floor.cell_at(sp.x, sp.z)):
					fails.append("spot %s %s" % [k, str(sp.snapped(Vector3.ONE * 0.01))])
				for k2 in keys:
					if k2 != k and buttons.pos_of(k2).distance_to(at) < 0.3 and k2.get_slice(".", 0) + k2.get_slice(".", 1) != k.get_slice(".", 0) + k.get_slice(".", 1):   # (a door's two plates are back to back)
						fails.append("overlap %s %s" % [k, k2])
			# refusals: no power, no money
			s["$"] = 99999
			var r0: String = _lab_press(host, "perk.0")
			if r0 != "" or not (s.perks as Array).is_empty():
				fails.append("perk without power: %s" % r0)
			s["$"] = 100
			_lab_press(host, "wall.0")
			if str(_cur_weapon(s).w) != "P9 PISTOL" or int(s["$"]) != 100:
				fails.append("wall buy without money")
			# a chip-in, then the rest
			s["$"] = 300
			_lab_press(host, "door.1.0")
			if door_paid[1] != 250 or int(s["$"]) != 50:
				fails.append("chip-in %d" % door_paid[1])
			s["$"] = 99999
			_lab_press(host, "door.1.0")
			if door_paid[1] >= 0:
				fails.append("door didn't open")
			_place_buttons(door_paid, _box_spots())
			var r1: String = _lab_press(host, "door.1.0")
			if r1 == "":
				fails.append("an open door's button still works")
			# one-sided: the Conference Room door's far plate, from the Cubicle Farm
			respawn(host, Vector3(-6.0, 1.0, -5.6))
			buttons._rate.erase(1)
			var r2: String = buttons.press(1, "m", "door.0.1")
			if r2 != "sight":
				fails.append("far plate through the door: '%s'" % r2)
			# out of reach
			respawn(host, Vector3(0.0, 1.0, -0.5))
			if buttons.press(1, "m", "copier") != "range":
				fails.append("copier from the Cubicle Farm")
			# the rest of the path to the power, then everything that needs it
			_lab_press(host, "wall.0")
			if str(_cur_weapon(s).w) != "KR-45 SMG":
				fails.append("wall buy")
			_lab_press(host, "door.3.1")
			_lab_press(host, "breaker")
			if not power:
				fails.append("breaker")
			_lab_press(host, "perk.0")
			if not (s.perks as Array).has("BULWARK BITTERS"):
				fails.append("donut")
			var before := int(s["$"])
			_lab_press(host, "perk.0")
			if int(s["$"]) != before:
				fails.append("bought the donut twice")
			_lab_press(host, "trap.0")
			if str(traps[0].state) != "on":
				fails.append("trap")
			_lab_press(host, "pa")
			if float(s.get("pa_t", 0.0)) <= _now:
				fails.append("pa")
			_lab_press(host, "safe")
			if bool(egg.safe):
				fails.append("safe opened with no cards")
			_lab_press(host, "box.%d" % int(box.spot))
			if str(box.state) != "spin":
				fails.append("box %s" % box.state)
			_lab_press(host, "copier")
			if str(copier.state) != "copy":
				fails.append("copier %s" % copier.state)
			# a window with 2 boards left: a coworker holds FIX (a lab bot: the host's own input is re-read every frame)
			boards[0] = 2
			_lab_bot(900, "Kevin", buttons.spot_for(_bkey("win.0"), 1.0) + Vector3(0, 0.1, 0), false)
			_lab.money = int(_pstate(900)["$"])
			_lab.step = 1
			_lab.t = 0.0
		1:
			buttons.aim_at(900, _bkey("win.0"))
			game.inputs[900] = {"m": Vector2.ZERO, "a": Vector3(-1, 0, 0), "b": 8 if t > 0.2 else 0}
			if t > BOARD_T * 3.0 + 0.8:
				buttons.aim_at(900, "")
				game.inputs[900] = {"m": Vector2.ZERO, "b": 0}
				lab_m["window_boards"] = boards[0]
				lab_m["window_pay"] = int(_pstate(900)["$"]) - int(_lab.money)
				if boards[0] != Floor.BOARDS or int(lab_m.window_pay) != 30:
					fails.append("window %d boards, $%d" % [boards[0], int(lab_m.window_pay)])
				if str(box.state) == "offer":
					_lab_press(host, "box.%d" % int(box.spot))
				_lab.step = 2
				_lab.t = 0.0
		2:
			if t < 0.6:
				return   # (a state packet with all of the above)
			var empty: Array = []
			for k in buttons.leds:
				var v = led_text(str(buttons.leds[k].lid))
				if v == null or str((v as Array)[0] if v is Array else v) == "":
					empty.append(k)
			if not empty.is_empty():
				fails.append("LEDs without text: %s" % str(empty))
			lab_m["pressed"] = int(buttons.stats.pressed)
			lab_m["refused"] = buttons.stats.refused
			if fails.is_empty():
				lab_m.erase("problems")
				lab_m["result"] = "ok"
			else:
				lab_m["problems"] = fails
				lab_m["result"] = "FAIL"
			lab_report()
			return
	lab_m["problems"] = fails


## A hit that ignores the grace period (labs hit several times in one tick).
func _lab_hurt(pid: int, n: int, from: Vector2) -> void:
	if pl.has(pid):
		pl[pid].hit_t = 99.0
	_hurt(pid, n, from)


func _lab_p(pid: int):
	return game.players_by_peer.get(pid)


## deadline_down: hits, down, crawl, fire, revive (4 s / 2 s ENERGY DRINK), interrupt, bleed out,
## back next round, solo self-revive x3, everyone down = game over.
func _lab_down(dt: float) -> void:
	_lab.t = float(_lab.t) + dt
	var t: float = _lab.t
	var host = _lab_p(1)
	if host == null:
		return
	_pstate(1)
	var s: Dictionary = pl[1]
	var next := func() -> void:
		_lab.step = int(_lab.step) + 1
		_lab.t = 0.0
	match int(_lab.step):
		0:   # solo: ENERGY DRINK self-revives 3 times, the 4th down sticks
			if t < 0.05:
				s.perks = ["LAZARUS PILLS"]
				lab_m["self_revives"] = 0
			if int(s.st) == UP and int(s.get("_was_down", 0)) == 1:
				lab_m["self_revives"] = int(lab_m["self_revives"]) + 1
			if int(s.st) == UP and t > 0.3:
				for k in HITS:
					_lab_hurt(1, 1, Vector2(host.global_position.x + 1, host.global_position.z))
			s._was_down = 1 if int(s.st) == DOWN else 0
			if t > 18.0:
				lab_m["solo_stays_down_4th"] = int(s.st) == DOWN
				_revive(1, 0)
				s.perks = []
				_lab_bot(900, "Helper", host.global_position + Vector3(3, 0.5, 0), false)
				next.call()
		1:   # 2 hits = still up, 3rd = down
			if t > 1.0 and t - dt <= 1.0:
				s.hp = s.max
				_lab_hurt(1, 1, Vector2(0, 5))
				_lab_hurt(1, 1, Vector2(0, 5))
				lab_m["up_after_2"] = int(s.st) == UP
				s.hit_t = 0.0
				_lab_hurt(1, 1, Vector2(0, 5))
				lab_m["down_after_3"] = int(s.st) == DOWN
				_lab.x0 = host.global_position
				s.down_shots = 0
			elif t > 1.0:
				game.inputs[1] = {"m": Vector2(1, 0), "b": 4 if int(t * 10) % 3 == 0 else 0}
				if t > 3.5:
					var moved: float = Vector2(host.global_position.x - _lab.x0.x, host.global_position.z - _lab.x0.z).length()
					lab_m["crawl_m"] = moved
					lab_m["crawls"] = moved > 0.5 and moved < 5.0
					lab_m["fired_down"] = int(s.get("down_shots", 0)) > 0
					game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
					next.call()
		2, 3:   # revive: 4 s plain, then 2 s with ENERGY DRINK
			var bot = _lab_p(900)
			if t < dt * 1.5:
				if int(_lab.step) == 3:
					pl[900].perks = ["LAZARUS PILLS"]
					if int(s.st) == UP:
						s.hit_t = 0.0
						for k in HITS:
							_lab_hurt(1, 1, Vector2(0, 5))
				respawn(bot, host.global_position + Vector3(0.9, 0.3, 0))
				_lab.started = -1.0
			var bs: Dictionary = pl[900]
			bs.hp = bs.max
			if bot.global_position.distance_to(host.global_position) > 1.2:
				respawn(bot, host.global_position + Vector3(0.9, 0.3, 0))
			game.inputs[900] = {"m": Vector2.ZERO, "b": 8}
			if float(_lab.started) < 0.0 and float(s.rev) > 0.0:
				_lab.started = t
			if int(s.st) == UP:
				var took: float = t - maxf(float(_lab.started), 0.0)
				lab_m["revive_s" if int(_lab.step) == 2 else "revive_energy_s"] = snappedf(took, 0.05)
				game.inputs[900] = {"m": Vector2.ZERO, "b": 0}
				next.call()
			elif t > 10.0:
				lab_m["revive_failed_%d" % _lab.step] = true
				next.call()
		4:   # a hit interrupts the revive
			var bot2 = _lab_p(900)
			if t < dt * 1.5:
				pl[900].perks = []
				s.hit_t = 0.0
				for k in HITS:
					_lab_hurt(1, 1, Vector2(0, 5))
				respawn(bot2, host.global_position + Vector3(0.9, 0.3, 0))
			game.inputs[900] = {"m": Vector2.ZERO, "b": 8 if t < 4.5 else 0}
			if bot2.global_position.distance_to(host.global_position) > 1.2:
				respawn(bot2, host.global_position + Vector3(0.9, 0.3, 0))
			if t > 2.0 and t - dt <= 2.0:
				var before := float(s.rev)
				_lab_hurt(900, 1, Vector2(host.global_position.x - 2, host.global_position.z))
				lab_m["interrupted"] = before > 0.3 and float(s.rev) == 0.0
			if t > 5.0:
				game.inputs[900] = {"m": Vector2.ZERO, "b": 0}
				next.call()
		5:   # nobody helps: bleed out to the balcony
			if t > BLEED_T + 1.0:
				lab_m["benched"] = int(s.st) == BENCH
				lab_m["on_balcony"] = host.global_position.y > Floor.BALCONY_Y - 0.5
				_start_round()
				stage = "lab"
				crowd.clear_all()
				queue = 0
				lab_m["back_next_round"] = int(s.st) == UP and host.global_position.y < 3.0
				next.call()
		6:   # everyone down = game over
			if t > 0.5 and t - dt <= 0.5:
				for pid in [1, 900]:
					pl[pid].hit_t = 0.0
					for k in HITS:
						_lab_hurt(pid, 1, Vector2(0, 5))
			if t > 1.0:
				lab_m["game_over"] = bool(lab_m.get("game_over", false))
				var ok: bool = lab_m.get("down_after_3", false) and lab_m.get("up_after_2", false) and lab_m.get("crawls", false) \
					and lab_m.get("fired_down", false) and absf(float(lab_m.get("revive_s", 0)) - REVIVE_T) < 0.35 \
					and absf(float(lab_m.get("revive_energy_s", 0)) - REVIVE_T * 0.5) < 0.35 and lab_m.get("interrupted", false) \
					and lab_m.get("benched", false) and lab_m.get("on_balcony", false) and lab_m.get("back_next_round", false) \
					and lab_m.get("game_over", false) and int(lab_m.get("self_revives", 0)) == 3 and lab_m.get("solo_stays_down_4th", false)
				lab_m["result"] = "ok" if ok else "FAIL"
				lab_report()


## deadline_scale: rounds 1-10 at n = 1, 4 and 12 (bots are invincible, coworkers drop after 9 s):
## counts match the formula, never more than 24 alive, packet <= 400 B, snapshot chunks per tick.
func _lab_scale(dt: float) -> void:
	_lab.t = float(_lab.t) + dt
	if stage == "lab":
		# set up the next n
		var want: int = _lab.ns[_lab.ni]
		var have := players().size()
		for k in range(have, want):
			_lab_bot(900 + k, "Bot%d" % k, spawn_point(0, k) + Vector3(0, 0.3, 0), false)   # (inputs set below: no bot brains to run)
		for pid in _bots:
			_pstate(pid)
		_pstate(1)
		round_no = 0
		_lab.r = 0
		stage = "break"
		stage_t = 0.5
		return
	for pid in pl:
		game.inputs[pid] = {"m": Vector2.ZERO, "b": 0}
	# coworkers drop after a few seconds so rounds move on; once a round has filled the cap (the packet's
	# worst case) the rest of its queue is skipped (its count was checked at the start). It used to play
	# every coworker of rounds 1-10 at 4 squad sizes: ~20 game minutes, over check_game's 400 s under load.
	for id in crowd.z.keys():
		if float(crowd.z[id].life) > 5.0:
			crowd.kill(id, Vector2(1, 0), 0, "lab")
	if stage == "wave" and spawned_round >= cap_for(_shift_n()) + 6:
		queue = 0
	_lab.max_alive = maxi(int(_lab.max_alive), crowd.alive())
	_lab.max_packet = maxi(int(_lab.max_packet), crowd.last_packet)
	if crowd.alive() > CAP:
		_lab.over_cap = true
	# snapshot chunks (same rule as game.gd: entities that moved, 32 per packet), 30 Hz
	_lab.snap_t = float(_lab.get("snap_t", 0.0)) + dt
	if float(_lab.snap_t) >= 1.0 / 30.0:
		_lab.snap_t = 0.0
		var moved := 0
		var last: Dictionary = _lab.last
		for id in game.entities:
			var e = game.entities[id]
			if not is_instance_valid(e) or not e.net_sync:
				continue
			var pos: Vector3 = e.global_position
			if not last.has(id) or (last[id] as Vector3).distance_squared_to(pos) > 0.000004:
				moved += 1
			last[id] = pos
		_lab.chunks = int(_lab.chunks) + ceili(moved / 32.0)
		_lab.snaps = int(_lab.snaps) + 1
	_lab.bytes = int(_lab.bytes) + 0
	if stage == "wave" and int(_lab.r) != round_no:
		_lab.r = round_no
		var n := _shift_n()
		var k := "n%d_r%d" % [n, round_no]
		_lab.counts[k] = round_total
		var want := count_for(round_no, n)
		if is_drill(round_no):
			want = int(round(want * 0.6))   # Fire Drill rounds: fewer, faster temps
		if round_total != want:
			_lab.bad_counts.append(k)
	if stage == "break" and round_no >= 10:
		var n2 := _shift_n()
		lab_m["n%d_max_alive" % n2] = _lab.max_alive
		lab_m["n%d_cap" % n2] = cap_for(n2)
		lab_m["n%d_r10" % n2] = _lab.counts.get("n%d_r10" % n2, 0)
		lab_m["n%d_kbs_per_client" % n2] = snappedf(float(_lab.max_packet) * Crowd.SEND_HZ / 1024.0, 0.01)
		if int(_lab.max_alive) > cap_for(n2):
			_lab.over_cap = true
		_lab.max_alive = 0
		_lab.ni = int(_lab.ni) + 1
		if int(_lab.ni) >= (_lab.ns as Array).size():
			lab_m["max_packet_bytes"] = _lab.max_packet
			lab_m["state_bytes"] = state_bytes
			lab_m["chunks_per_snapshot"] = snappedf(float(_lab.chunks) / maxf(1.0, float(_lab.snaps)), 0.01)
			lab_m["bad_counts"] = _lab.bad_counts
			lab_m["over_cap"] = _lab.get("over_cap", false)
			var ok: bool = (_lab.bad_counts as Array).is_empty() and not bool(lab_m.over_cap) and int(_lab.max_packet) <= 400 and state_bytes < 1300 \
				and float(lab_m.chunks_per_snapshot) <= 1.5
			lab_m["result"] = "ok" if ok else "FAIL"
			lab_report()
			return
		stage = "lab"
		crowd.clear_all()
		queue = 0
	# skip the long breaks
	if stage == "break" and stage_t > 0.5:
		stage_t = 0.5


## deadline_hud (not in META.labs: for screenshots, --lab=deadline_hud): round 7 at 3 PM, 4 perks, two guns
## (one low), two power-ups running, a squad of 4 with points; it never reports.
func _lab_hud(dt: float) -> void:
	_lab.t = float(_lab.t) + dt
	var s := _pstate(1)
	if not _lab.has("set"):
		_lab.set = true
		for k in 3:
			_lab_bot(900 + k, ["Kevin", "Jess", "Barb"][k], Floor.START + Vector3(k * 1.3 - 1.3, 0.5, 1.5), false)
			_pstate(900 + k)["$"] = 1240 + 870 * k
		round_no = 7
		s["$"] = 4730
		s.perks = ["BULWARK BITTERS", "TRIGGER TONIC", "QUICKDRAW RYE", "ADRENAL SHOT"]
		s.slots = [_weapon("P9 PISTOL"), _weapon("MINIGUN", true)]
		s.cur = 1
		s.slots[1].ammo = 17
		s.nades = 3
		for k in 5:
			var zi: int = crowd.spawn(Crowd.INTERN, {"kind": "stairs", "pos": Vector2(-4.0 + k * 2.0, -5.5)}, 9999.0, 0.0)
			if k % 2 == 1:
				crowd.z[zi].legs = false   # (two CRAWLERS)
				crowd.z[zi].st = Crowd.S_CRAWL
		_lab.scene = ""
		for a in OS.get_cmdline_user_args():
			if str(a).begins_with("--scene="):
				_lab.scene = str(a).get_slice("=", 1)
		for a in OS.get_cmdline_user_args():
			if str(a).begins_with("--at="):
				_lab.at = str(a).get_slice("=", 1)
			if str(a).begins_with("--gun="):   # (screenshots: hold this gun; --gun=AR-7_RIFLE, _ for spaces)
				s.slots = [_weapon(str(a).get_slice("=", 1).replace("_", " "))]
				s.cur = 0
			if str(a).begins_with("--stand="):   # (screenshots: stand at x,z facing yaw degrees, every door open, power on)
				var v := str(a).get_slice("=", 1).split(",")
				_lab.stand = Vector3(float(v[0]), float(v[1]), float(v[2]) if v.size() > 2 else 0.0)
				power = true
				for d in Floor.DOORS.size():
					_open_door(d, 0)
				var hs0 = game.players_by_peer.get(1)
				if hs0 != null:
					respawn(hs0, Vector3(_lab.stand.x, 1.0, _lab.stand.y))
		match str(_lab.scene):
			"prompt":
				# (round 4 screenshots) stand at a button and aim at it: --at=wall.0 | door.7.0 | perk.0 | box.0 ...
				var at := str(_lab.get("at", "wall.0"))
				power = not at.begins_with("breaker")
				if at.begins_with("win."):
					boards[int(at.get_slice(".", 1))] = 2
				if at.begins_with("drop"):
					drops.append({"k": 0, "pos": Vector2(Floor.START.x + 1.5, Floor.START.z - 1.2), "t": 999.0})
					drops.append({"k": 2, "pos": Vector2(Floor.START.x - 1.5, Floor.START.z - 1.2), "t": 999.0})
				else:
					for d in Floor.DOORS.size():   # (doors in the way open; the one we look at stays shut)
						if not at.begins_with("door.%d." % d):
							_open_door(d, 0)
					var sp: Vector3 = buttons.spot_for(_bkey(at), 1.0)
					var host = game.players_by_peer.get(1)
					if host != null and sp.is_finite():
						respawn(host, sp + Vector3(0, 0.3, 0))
			"enemies":   # one of each infected in a row in front of you (screenshots)
				for zid in crowd.z.keys():
					crowd.kill(zid, Vector2.ZERO, 0, "", true)
				var kinds := [Crowd.INTERN, Crowd.INTERN, Crowd.REPLY, Crowd.ITGUY, Crowd.MANAGER, Crowd.TEMP, Crowd.CEO]
				for k in kinds.size():
					var zpos := Vector2(3.5 + k * 1.7, -0.5 + (0.6 if k % 2 == 0 else -0.6)) if kinds[k] != Crowd.CEO else Vector2(16.5, -0.5)
					var zi2: int = crowd.spawn(kinds[k], {"kind": "stairs", "pos": zpos}, 9999.0, 0.0)
					if kinds[k] == Crowd.CEO:
						crowd.z[zi2].boss = {"stomp": 999.0, "throw": 999.0, "call": 999.0}
					crowd.z[zi2].yaw = PI * 0.0
			"sale", "copier":
				power = true
				for d in Floor.DOORS.size():
					_open_door(d, 0)
				surplus_t = 999.0
				_sale_open()
	double_t = 24.0
	pink_t = 4.0
	if _lab.has("stand") and not Net.dedicated and game.rig != null and float(_lab.t) < 1.5:
		game.rig.yaw = deg_to_rad(float(_lab.stand.z))
		game.rig.pitch = -5.0
	# --scene=... (screenshots of round 2's looks; --cam aims at them)
	match str(_lab.get("scene", "")):
		"prompt":
			var at2 := str(_lab.get("at", "wall.0"))
			if at2.begins_with("box."):   # (screenshots: the crate open, a gun floating out of it)
				box.spot = int(at2.get_slice(".", 1))
				box.state = "offer"
				box.item = "ROCKET LAUNCHER"
				box.owner = 1
				box.t = 2.0
			if not Net.dedicated and game.rig != null:
				if at2.begins_with("drop"):
					game.rig.override_xf = Transform3D(Basis(), Floor.START + Vector3(0, 3.2, 3.5)).looking_at(Floor.START + Vector3(0, 0.6, -1.2), Vector3.UP)
				else:
					var bp: Vector3 = buttons.pos_of(_bkey(at2))
					var sp2: Vector3 = buttons.spot_for(_bkey(at2), 1.0)
					var back := Vector3(sp2.x - bp.x, 0, sp2.z - bp.z).normalized()
					if bp.is_finite() and back.length() > 0.5:
						var eye := bp + back * 2.5 + Vector3(0, 0.8, 0) + back.cross(Vector3.UP) * 1.5
						var q := PhysicsRayQueryParameters3D.create(bp + back * 0.3, eye)
						if not get_world_3d().direct_space_state.intersect_ray(q).is_empty():   # (a wall that side: the other side)
							eye = bp + back * 2.5 + Vector3(0, 0.8, 0) - back.cross(Vector3.UP) * 1.5
						game.rig.override_xf = Transform3D(Basis(), eye).looking_at(bp, Vector3.UP)
		"sale":
			# BUDGET SURPLUS: a box at every spot; the Conference Room one rolling, the Corner Office one offering
			surplus_t = 999.0
			box.state = "spin"
			box.item = "MINIGUN"
			box.owner = 1
			box.t = 1.0 + fmod(float(_lab.t), 2.5)
			var cb: Dictionary = _box_at(1)
			if not cb.is_empty():
				cb.state = "offer"
				cb.item = ".50 HAND CANNON"
				cb.owner = 900
				cb.t = 2.0
		"copier":
			copier.state = "ready"
			copier.owner = 1
			copier.w = _weapon("KR-45 SMG")
			copier.t = minf(float(_lab.t) * 0.3, 1.5)
		"boxtake", "rebuild", "elevator":
			_shot_scene(s, str(_lab.scene))
		"down":
			s.st = DOWN
			s.bleed = 17.0
			s.rev = 0.45
			s.rev_by = 900
		"ads":
			_cl_ads = true   # (holding RMB / LT: the shoulder camera, zoomed)
			_cl_ads_f = Engine.get_physics_frames()
		"enemies":   # (hold them still, and keep the squad out of the picture)
			for zid in crowd.z:
				crowd.z[zid].spd = 0.0
				crowd.z[zid].vx = 0.0
				crowd.z[zid].vz = 0.0
			for q in players():
				if q.peer_id != 1 and q.global_position.z < 22.0:
					respawn(q, Floor.SECURITY + Vector3(float(q.peer_id % 5) - 2.0, 1.0, 0))
		"hit":
			if fmod(float(_lab.t), 0.3) < dt:
				_mark(1, 2 if fmod(float(_lab.t), 0.9) < 0.3 else 1)
				_send_marks()
		"guns":
			# every weapon's look in a row (gunlook.gd), barrels to the right, for a contact-sheet screenshot
			if not Net.dedicated and game.rig != null and not _lab.has("guns_built"):
				_lab.guns_built = true
				var o := Floor.START + Vector3(0, 2.2, -3.0)
				var keys: Array = WEAPONS.keys()
				for i in keys.size():
					var gn := GunLook.make(str(keys[i]), i == keys.size() - 1)
					add_child(gn)
					gn.global_position = o + Vector3(0, -float(i / 5) * 0.5, (float(i % 5) - 2.0) * 1.25)
					var lb := Label3D.new()
					lb.text = str(keys[i])
					lb.pixel_size = 0.0025
					lb.position = Vector3(0, -0.2, 0)
					lb.rotation_degrees = Vector3(0, 90, 0)
					gn.add_child(lb)
				game.rig.override_xf = Transform3D(Basis(), o + Vector3(4.6, -0.9, 0)).looking_at(o + Vector3(0, -0.9, 0), Vector3.UP)


## deadline_cod: the CoD Zombies rules (docs/designs/wave_survival.md, "CoD Zombies parity"): the endless clock
## and FIRE DRILL schedule; 2 slots (3 with SECOND MONITOR, the third lost on a down; last stand holds the
## STAPLER); reload timing (DRIVE-THRU FRIES halves it), auto-reload on an empty trigger; headshots through the
## camera ray; kill pay 50 / 100 / 130; the box never offers a gun you hold; BUDGET SURPLUS makes it $10; at
## most 4 power-ups a round; the COPY waits in the tray and is shredded after 15 s; filler bots top the squad
## up to 4 and leave for a person; bots ride the elevator only when the people do.
func _lab_cod(dt: float) -> void:
	_lab.t = float(_lab.t) + dt
	var host = game.players_by_peer.get(1)
	if host == null:
		return
	var s := _pstate(1)
	var t: float = _lab.t
	var fails: Array = lab_m.get("problems", [])
	lab_m["problems"] = fails
	var chk := func(ok: bool, what: String) -> void:
		if not ok:
			fails.append(what)
	match int(_lab.step):
		0:
			if t < 0.3:
				return
			# the clock never stops; a FIRE DRILL every 4th round from 5
			chk.call(clock_text(1) == "9:00 AM" and clock_text(16) == "MIDNIGHT" and clock_text(17) == "1:00 AM" and clock_text(25) == "DAY 2  9:00 AM", "clock %s %s %s" % [clock_text(16), clock_text(17), clock_text(25)])
			chk.call(is_drill(5) and is_drill(9) and is_drill(13) and is_drill(17) and is_drill(21) and not is_drill(6) and not is_drill(4), "drill schedule")
			# CoD speeds: walkers in rounds 1-2, runners from 3, sprinters from 8, every one sprints by 14
			var mix := {}
			for r in [1, 2, 3, 8, 14]:
				var c := [0, 0, 0]
				for k in 100:
					var v := speed_roll(r, k / 100.0)
					c[0 if v < Crowd.JOG * 0.9 else (1 if v < Crowd.SPRINT * 0.9 else 2)] += 1
				mix[r] = c
			lab_m["speeds"] = mix
			chk.call(mix[1] == [100, 0, 0] and mix[2] == [100, 0, 0] and int(mix[3][1]) > 0 and int(mix[3][2]) == 0 and int(mix[8][2]) > 0 and mix[14] == [0, 0, 100], "speed mix %s" % str(mix))
			# CoD round sizes, spawn delay, break: (round 4 pacing) a squad of 4: 10, 12, 21, 29, 37 ... 78 at round 10;
			# solo 6, 8, 13, 18, 24; 2 s between spawns in round 1, 5% less a round; 10 s between rounds
			var sizes := [count_for(1, 4), count_for(2, 4), count_for(3, 4), count_for(4, 4), count_for(5, 4), count_for(10, 4),
				count_for(1, 1), count_for(2, 1), count_for(3, 1), count_for(4, 1), count_for(5, 1)]
			lab_m["round_sizes"] = sizes
			chk.call(sizes == [10, 12, 21, 29, 37, 78, 6, 8, 13, 18, 24], "round sizes %s" % str(sizes))
			chk.call(is_equal_approx(spawn_delay(1), 2.0) and absf(spawn_delay(11) - 2.0 * pow(0.95, 10)) < 0.001 and spawn_delay(200) == SPAWN_MIN, "spawn delay")
			chk.call(BREAK_T >= 10.0 and cap_for(4) == 24 and cap_for(1) == 16, "break %.0f cap %d" % [BREAK_T, cap_for(4)])
			# guns: start with a STAPLER (finite ammo), 2 slots, a new gun with full hands replaces the one held
			chk.call((s.slots as Array).size() == 1 and str(s.slots[0].w) == "P9 PISTOL" and int(s.slots[0].ammo) == 12 and int(s.slots[0].res) == 84, "start stapler %s" % str(s.slots))
			_give_weapon(s, "KR-45 SMG")
			chk.call((s.slots as Array).size() == 2 and int(s.cur) == 1, "second slot")
			_give_weapon(s, "12G PUMP")
			chk.call((s.slots as Array).size() == 2 and str(s.slots[0].w) == "P9 PISTOL" and str(s.slots[1].w) == "12G PUMP", "replace held %s" % str(s.slots))
			s.perks = ["PACKHORSE PORTER"]
			_give_weapon(s, "FLAMETHROWER")
			chk.call((s.slots as Array).size() == 3, "third slot")
			var copy := _weapon("KR-45 SMG", true)
			chk.call(mag_of(copy) == 60 and res_of(copy) == 360, "copy ammo %d/%d" % [mag_of(copy), res_of(copy)])
			# a down: perks go, the third gun goes, out comes the STAPLER with a fresh mag; revived: your gun back
			s.cur = 1
			s.slots[0].ammo = 0
			s.slots[0].res = 0
			s.hit_t = 99.0
			_go_down(1)
			chk.call(int(s.st) == DOWN and (s.perks as Array).is_empty() and (s.slots as Array).size() == 2, "down: perks/slots %s %s" % [str(s.perks), str((s.slots as Array).size())])
			chk.call(str(_held(s).w) == "P9 PISTOL" and s.has("loaner") and int(_held(s).ammo) == 12 and int(_held(s).res) == DOWN_RES, "last stand P9 %s" % str(_held(s)))
			_drop_effect(0, 1)   # (an AMMO CACHE doesn't refill the last-stand P9)
			chk.call(int(_held(s).res) == DOWN_RES, "last stand refilled %s" % str(_held(s)))
			_revive(1, 0)
			chk.call(int(s.st) == UP and str(_cur_weapon(s).w) == "12G PUMP", "revived holding %s" % str(_cur_weapon(s).w))
			# a loaner when you have no stapler
			s.slots = [_weapon("KR-45 SMG"), _weapon("12G PUMP")]
			s.cur = 0
			_go_down(1)
			chk.call(s.has("loaner") and str(_held(s).w) == "P9 PISTOL", "loaner")
			_revive(1, 0)
			chk.call(not s.has("loaner") and str(_cur_weapon(s).w) == "KR-45 SMG", "loaner gone")
			# headshots: the camera ray through the head; the body isn't one
			var zid: int = crowd.spawn(Crowd.INTERN, {"kind": "stairs", "pos": Vector2(3.0, -0.5)}, 9999.0, 0.0)
			var d: Dictionary = crowd.z[zid]
			var head := _head_pos(d)
			host.has_cam = true
			host.cam_o = head + Vector3(-6, 2.5, 0)
			host.aim = (head - host.cam_o).normalized()
			chk.call(_headshot(host, d), "headshot")
			host.aim = (Vector3(d.x, 0.6, d.z) - host.cam_o).normalized()
			chk.call(not _headshot(host, d), "body counted as head")
			host.has_cam = false
			crowd.kill(zid, Vector2.ZERO, 0, "", true)
			# kill pay: gun 50, head 100, melee 130 (+10 for a hit that doesn't kill)
			var pays := {}
			for how in ["gun", "head", "melee"]:
				var id2: int = crowd.spawn(Crowd.INTERN, {"kind": "stairs", "pos": Vector2(5.0, -0.5)}, 10.0, 0.0)
				var m0 := int(s["$"])
				_hit(1, id2, 999.0, Vector2.ZERO, how)
				pays[how] = int(s["$"]) - m0
			var id3: int = crowd.spawn(Crowd.INTERN, {"kind": "stairs", "pos": Vector2(5.0, -0.5)}, 1000.0, 0.0)
			var m1 := int(s["$"])
			_hit(1, id3, 1.0, Vector2.ZERO, "gun")
			pays["hit"] = int(s["$"]) - m1
			crowd.kill(id3, Vector2.ZERO, 0, "", true)
			lab_m["pay"] = pays
			chk.call(int(pays.gun) == 50 and int(pays.head) == 100 and int(pays.melee) == 130 and int(pays.hit) == 10, "kill pay %s" % str(pays))
			# the box never offers what you hold
			var held := ["P9 PISTOL", "KR-45 SMG", "12G PUMP"]
			var dup := 0
			for k in 400:
				if held.has(_roll(held)):
					dup += 1
			chk.call(dup == 0, "box offered a held gun %d times" % dup)
			# BUDGET SURPLUS
			chk.call(box_price() == BOX_PRICE, "box price")
			_drop_effect(5, 0)
			chk.call(box_price() == SURPLUS_PRICE, "surplus price %d" % box_price())
			# (CoD's Fire Sale) a box at every box spot, each one rolls on its own
			chk.call(_box_spots().size() == Floor.BOX_SPOTS.size(), "surplus boxes at %s" % str(_box_spots()))
			var other := (int(box.spot) + 1) % Floor.BOX_SPOTS.size()
			var hs: Dictionary = pl[1]
			hs["$"] = 100
			_use_box(game.players_by_peer[1], hs, other)
			chk.call(str(_box_at(other).get("state", "")) == "spin" and int(hs["$"]) == 90 and str(box.state) == "idle", "sale box roll %s $%d" % [str(_box_at(other)), int(hs["$"])])
			surplus_t = 0.0
			_gamble_tick(0.1)
			chk.call(_box_spots().size() == 2 and str(_box_at(other).get("state", "")) == "spin", "after the sale: rolling box stays, idle ones go %s" % str(_box_spots()))
			for k in 200:
				_gamble_tick(0.1)
			chk.call(_box_spots() == [int(box.spot)], "after the roll: only the real box %s" % str(_box_spots()))
			lab_m["sale_boxes"] = Floor.BOX_SPOTS.size()
			# at most 4 power-ups a round
			drops.clear()
			_drops_round = 0
			for k in 3000:
				_drop_t = -99.0
				_maybe_drop({"x": 0.0, "z": -0.5})
			lab_m["drops_capped"] = drops.size()
			chk.call(drops.size() == DROPS_PER_ROUND, "drops in a round: %d" % drops.size())
			drops.clear()
			# filler bots: 2 here -> 2 fillers; a third player -> one filler leaves
			_lab_bot(900, "Kevin", Floor.START + Vector3(2, 0.5, 1), false)
			_fill_squad(true)
			chk.call(game.players_by_peer.size() == SQUAD and fillers.size() == 2, "fill to 4: %d players, %d fillers" % [game.players_by_peer.size(), fillers.size()])
			_lab_bot(901, "Jess", Floor.START + Vector3(-2, 0.5, 1), false)
			_fill_squad(true)
			chk.call(game.players_by_peer.size() == SQUAD and fillers.size() == 1, "a joiner replaces a filler: %d players, %d fillers" % [game.players_by_peer.size(), fillers.size()])
			# the elevator: bots go when the people do
			respawn(host, Floor.START + Vector3.UP)
			chk.call(not _bot_rides(900), "bot rode without the person")
			respawn(host, Vector3(0, 1.0, 19.0))
			chk.call(_bot_rides(900), "bot didn't ride with the person")
			respawn(host, Floor.START + Vector3.UP)
			# next: reload timing
			s.perks = []
			s.slots = [_weapon("P9 PISTOL")]
			s.cur = 0
			s.slots[0].ammo = 0
			_lab.step = 1
			_lab.t = 0.0
		1:   # {reload}: 1.2 s for the STAPLER; the magazine fills from the reserve
			game.inputs[1] = {"m": Vector2.ZERO, "b": 128 if t < 0.1 else 0}
			if t > 0.6 and not _lab.has("mid"):
				_lab.mid = true
				chk.call(int(s.slots[0].ammo) == 0 and float(s.get("rl", 0.0)) > 0.0, "reload too fast")
			if t > 1.45:
				chk.call(int(s.slots[0].ammo) == 12 and int(s.slots[0].res) == 72, "reload %d/%d" % [int(s.slots[0].ammo), int(s.slots[0].res)])
				s.perks = ["QUICKDRAW RYE"]
				s.slots[0].ammo = 0
				_lab.step = 2
				_lab.t = 0.0
		2:   # DRIVE-THRU FRIES: half the time
			game.inputs[1] = {"m": Vector2.ZERO, "b": 128 if t < 0.1 else 0}
			if t > 0.85:
				chk.call(int(s.slots[0].ammo) == 12, "fries reload %d" % int(s.slots[0].ammo))
				s.perks = []
				s.slots[0].ammo = 0
				s.slots[0].res = 5
				_lab.step = 3
				_lab.t = 0.0
		3:   # pulling the trigger on an empty magazine reloads; the last of the reserve goes in
			game.inputs[1] = {"m": Vector2.ZERO, "a": Vector3(0, 0, 1), "b": 4 if t < 0.1 else 0}
			if t > 1.6:
				chk.call(int(s.slots[0].ammo) == 5 and int(s.slots[0].res) == 0, "auto reload %d/%d" % [int(s.slots[0].ammo), int(s.slots[0].res)])
				# the copier: the COPY waits in the tray, then it's shredded
				power = true
				s["$"] = COPIER_PRICE
				s.slots = [_weapon("P9 PISTOL"), _weapon("KR-45 SMG")]
				s.cur = 1
				_use_copier(host, s)
				copier.will_jam = false
				chk.call(str(copier.state) == "copy" and (s.slots as Array).size() == 1, "copier took the gun %s" % copier.state)
				_lab.step = 4
				_lab.t = 0.0
		4:
			if str(copier.state) == "ready" and not _lab.has("ready_t"):
				_lab.ready_t = t
			if _lab.has("ready_t") and str(copier.state) == "idle":
				lab_m["tray_s"] = snappedf(t - float(_lab.ready_t), 0.1)
				chk.call(absf(float(lab_m.tray_s) - TRAY_T) < 0.3 and not _owns(s, "KR-45 SMG"), "tray %s" % str(lab_m.tray_s))
				_lab.step = 5
				_lab.t = 0.0
			elif t > 30.0:
				fails.append("copier stuck %s" % copier.state)
				_lab.step = 5
				_lab.t = 0.0
		5:   # (CoD) a coworker tearing at a window swipes at you through the boards when you stand at it
			if not _lab.has("win_z"):
				boards[0] = Floor.BOARDS
				var g := Floor.window_geo(0)
				_lab.win_z = crowd.spawn(Crowd.INTERN, _entries[0], 100.0, Crowd.WALK)
				var zd: Dictionary = crowd.z[int(_lab.win_z)]
				var outp: Vector2 = (g[0] as Vector2) + (g[1] as Vector2) * 0.75
				zd.x = outp.x
				zd.z = outp.y
				zd.st = Crowd.S_TEAR
				var inp: Vector2 = (g[0] as Vector2) - (g[1] as Vector2) * 1.3
				respawn(host, Vector3(inp.x, 1.0, inp.y))
				s.hp = s.max
				s.hit_t = 99.0
				swipes = 0
			game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
			if swipes > 0 or t > 4.0:
				lab_m["window_swipes"] = swipes
				chk.call(swipes > 0 and int(s.hp) < int(s.max), "no swipe through the window (hp %d/%d)" % [int(s.hp), int(s.max)])
				crowd.kill(int(_lab.win_z), Vector2.ZERO, 0, "", true)
				_lab.step = 6
		6:   # round 3: TONER is its own key and count; CRAWLERS from blasts
			respawn(host, Floor.START + Vector3.UP)
			host.knocked = 0.0
			s.hp = s.max
			var ns := _pstate(950)   # (a fresh player's pack)
			chk.call(int(ns.nades) == NADE_START, "start toner %d" % int(ns.nades))
			pl.erase(950)
			s.nades = 3
			var n_slots := (s.slots as Array).size()
			_nade_press(host, s)
			chk.call(int(s.nades) == 2 and _nades.size() > 0 and (s.slots as Array).size() == n_slots, "toner throw %d" % int(s.nades))
			_nade_press(host, s)
			chk.call(int(s.nades) == 2, "toner cooldown")
			s.nade_cd = 0.0
			s.nades = 0
			var th := int(s.get("thrown", 0))
			_nade_press(host, s)
			chk.call(int(s.get("thrown", 0)) == th and int(s.nades) == 0, "threw with none")
			_nades.clear()   # (they'd go off on the crawler test below)
			# +2 a round up to 4 (CoD), the wall fills the pack, a SUPPLY ORDER fills it
			s.nades = 3
			s.nades = mini(NADE_MAX, int(s.nades) + 2)
			chk.call(int(s.nades) == 4, "round top-up")
			var wi := -1
			for i in Floor.WALLBUYS.size():
				if Floor.WALLBUYS[i][0] == "FRAG GRENADES":
					wi = i
			s.nades = 1
			s["$"] = 1000
			_buy_wall(host, s, wi)
			chk.call(int(s.nades) == NADE_MAX and int(s["$"]) == 1000 - int(WEAPONS["FRAG GRENADES"].price) and not _has_gun(s, "FRAG GRENADES"), "toner wall %d $%d" % [int(s.nades), int(s["$"])])
			_buy_wall(host, s, wi)
			chk.call(int(s["$"]) == 1000 - int(WEAPONS["FRAG GRENADES"].price), "toner wall charged when full")
			s.nades = 0
			_drop_effect(0, 1)
			chk.call(int(s.nades) == NADE_MAX, "supply order toner %d" % int(s.nades))
			# down: no throws
			s.hit_t = 99.0
			_go_down(1)
			s.nade_cd = 0.0
			_nade_press(host, s)
			chk.call(int(s.nades) == NADE_MAX, "threw while down")
			_revive(1, 0)
			# CRAWLERS: blasts that leave an INTERN at <= 60% sometimes take his legs; never a gun, never a TEMP
			seed(5)
			var made := 0
			var gun_crawl := 0
			for k in 20:
				var a: int = crowd.spawn(Crowd.INTERN, {"kind": "stairs", "pos": Vector2(6.0, -0.5)}, 10000.0, Crowd.JOG)
				crowd.damage(a, 5000.0, Vector2.ZERO, 1, "boom", 1.0)
				if crowd.z.has(a) and not bool(crowd.z[a].legs):
					made += 1
					if k == 0 or not _lab.has("crawl_id"):
						_lab.crawl_id = a
						continue
				var g2: int = crowd.spawn(Crowd.INTERN, {"kind": "stairs", "pos": Vector2(6.0, -0.5)}, 10000.0, Crowd.JOG)
				crowd.damage(g2, 5000.0, Vector2.ZERO, 1, "gun", 1.0)
				if crowd.z.has(g2) and not bool(crowd.z[g2].legs):
					gun_crawl += 1
				var tp: int = crowd.spawn(Crowd.TEMP, {"kind": "stairs", "pos": Vector2(6.0, -0.5)}, 10000.0, Crowd.JOG)
				crowd.damage(tp, 5000.0, Vector2.ZERO, 1, "boom", 1.0)
				if crowd.z.has(tp) and not bool(crowd.z[tp].legs):
					gun_crawl += 1
				for id in [a, g2, tp]:
					if crowd.z.has(id):
						crowd.kill(id, Vector2.ZERO, 0, "", true)
			lab_m["crawlers"] = made
			chk.call(made >= 4 and made <= 16 and gun_crawl == 0, "crawlers %d/20 (wrong kind %d)" % [made, gun_crawl])
			_lab.step = 7
			_lab.t = 0.0
		7:   # the crawler gets up as a crawler, slow, and his head is low and in front
			var cid := int(_lab.get("crawl_id", 0))
			game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
			if int(crowd.z.get(cid, {}).get("st", -1)) == Crowd.S_CRAWL:
				_lab.saw_crawl = true   # (the squad's filler bots shoot him too: staggers in between)
			if t > 3.0 or not crowd.z.has(cid):
				var cd: Dictionary = crowd.z.get(cid, {})
				chk.call(not cd.is_empty() and _lab.has("saw_crawl") and crowd._on_feet(cd) == Crowd.S_CRAWL and float(cd.spd) <= Crowd.CRAWL_SPD, "crawler state %s" % str([cd.get("st"), cd.get("spd"), _lab.has("saw_crawl")]))
				if not cd.is_empty():
					var head := Vector3(cd.x - sin(float(cd.yaw)) * 0.75, 0.45, cd.z - cos(float(cd.yaw)) * 0.75)
					host.has_cam = true
					host.cam_o = head + Vector3(-5, 1.5, 0.3)
					host.aim = (head - host.cam_o).normalized()
					var low := _headshot(host, cd)
					host.aim = (Vector3(cd.x, 1.4, cd.z) - host.cam_o).normalized()
					var high := _headshot(host, cd)
					host.has_cam = false
					chk.call(low and not high, "crawler head low %s high %s" % [low, high])
					crowd.kill(cid, Vector2.ZERO, 0, "", true)
				_lab.step = 8
		8:
			# round 4: a MIDDLE MANAGER in the Copy Room (no window of its own now) drags you to a window he can walk
			# to (a Farm window, round the wall), not into the wall toward the nearest one in a straight line
			_open_door(1, 0)   # (Farm - Copy Room)
			var hs := _pstate(1)
			var st0 := int(hs.st)
			hs.st = UP
			hs.grabbed_by = 0
			var mid: int = crowd.spawn(Crowd.MANAGER, {"kind": "stairs", "pos": Vector2(6.0, -13.0)}, 9999.0, 0.0)
			var md: Dictionary = crowd.z[mid]
			var grabbed := crowd_grab_start(md, 1)
			var to: Vector2 = md.get("drag_to", Vector2.ZERO)
			var wr := Floor.room_at(to.x, to.y)
			var field: PackedInt32Array = md.get("drag_field", PackedInt32Array())
			var c0: int = crowd._walk_cell(Vector2(md.x, md.z))
			lab_m["drag_to"] = [snappedf(to.x, 0.1), snappedf(to.y, 0.1)]
			chk.call(grabbed and wr >= 0 and wr != Floor.COPY and room_open[wr] and field.size() > c0 and c0 >= 0 and field[c0] < (1 << 20), "manager drag target %s room %d" % [str(to), wr])
			hs.grabbed_by = 0
			hs.st = st0
			crowd.kill(mid, Vector2.ZERO, 0, "", true)
			_lab.step = 9
		9:
			# the sound pass (docs/designs/sound_audit.md): a gunshot per weapon class, the reload finishing, a
			# coworker's swing and death (sent to everyone), going down + the heartbeat (to you) + the revive, a power-up
			snd_log.clear()
			var hs := _pstate(1)
			hs.st = UP
			hs.hp = hs.max
			for wn in GUN_SFX:
				hs.cd = 0.0
				_fire(host, hs, _weapon(wn), 4)
			var w2 := _weapon("P9 PISTOL")
			w2.ammo = 0
			hs.slots = [w2]
			hs.cur = 0
			_start_reload(host, hs, w2)
			_reload_tick(host, hs, 0, 5.0)
			var zid: int = crowd.spawn(Crowd.INTERN, {"kind": "stairs", "pos": Vector2(host.global_position.x + 1.0, host.global_position.z)}, 10.0, 0.0)
			var zd: Dictionary = crowd.z[zid]
			zd.tgt = 1
			crowd_attack(zd)
			crowd.damage(zid, 999.0, Vector2.ZERO, 1, "gun")
			_go_down(1)
			_down_tick(host, hs, {}, 0, 0, 1.0)
			_revive(1, 0)
			hs.hp = hs.max
			drops.append({"k": 0, "pos": Vector2(host.global_position.x, host.global_position.z), "t": 60.0})
			_lab.t = 0.0
			_lab.step = 10
		10:
			if t < 0.5:
				return
			var want := ["dl_pistol", "dl_smg", "dl_rifle", "dl_shotgun", "dl_launcher", "dl_reload_done", "dl_reload_start", "dl_sniper", "dl_magnum", "dl_rocket", "dl_minigun", "dl_swipe", "dl_zdeath",
				"dl_down", "dl_heartbeat", "dl_revive", "dl_powerup"]
			var got: Array = []
			for ev in want:
				if int(snd_log.get(ev, 0)) > 0:
					got.append(ev)
				else:
					fails.append("no sound " + ev)
			for ev in want + ["dl_groan", "dl_shuffle", "dl_spawn"]:   # (the last three are client ambience in crowd.gd)
				if Audio.load_event(ev).size() < 2:
					fails.append("under 2 variants: " + ev)
			lab_m["sounds"] = got.size()
			_lab.step = 11
		11:
			if fails.is_empty():
				lab_m.erase("problems")
				lab_m["result"] = "ok"
			else:
				lab_m["result"] = "FAIL"
			lab_report()


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## Working: the Cubicle Farm start (spawn). Benched / out / new hire: the balcony. Not while DOWN
## (that's for your team to fix) or riding the elevator.
func unstuck_point(p) -> Vector3:
	var s = pl.get(p.peer_id)
	if s is Dictionary and int(s.get("st", UP)) != UP:
		var lo: Vector2 = Floor.BALCONY_LO
		var hi: Vector2 = Floor.BALCONY_HI
		return safe_spot(p, [Vector3((lo.x + hi.x) * 0.5, Floor.BALCONY_Y + 1.0, (lo.y + hi.y) * 0.5)])
	return super(p)


func unstuck_allowed(p) -> String:
	var s = pl.get(p.peer_id)
	if s is Dictionary and int(s.get("st", UP)) == DOWN:
		return "You're down: a teammate has to revive you."
	if stage == "elevator" and not (s is Dictionary and int(s.get("st", UP)) != UP):
		return "Hold on: you're riding the elevator."
	return ""


# ------------------------------------------------------------------ deadline_pad

## deadline_pad: the CoD controller layout (local_input_bits) with real pad events through Input, as a second
## pad (device 1), through the client path (game.gd's input bits, the world-button hover from the camera):
## RT fires; RB melees (a hit, no shot); X reloads; Y swaps guns (and not while an end-match vote runs);
## (round 3, _lab_pad3) LT aims, LB throws, B grabs, L3 sprints; the keyboard: RMB aims, G / V throw, F grabs,
## LMB fires and presses a button without a shot;
## aimed at a wall gun RT doesn't buy it and X does (no reload); hold X by a downed friend revives (no reload);
## the card and the prompts name the pad's buttons (RT fires, Y swaps, [X] revive, [B] drag), the keyboard's
## too (Left click fires, Right click aims, Q swaps).
func _lab_pad(dt: float) -> void:
	var t0: float = _lab.t
	_lab.t = t0 + dt
	var t: float = _lab.t
	var at := func(x: float) -> bool: return t0 < x and t >= x
	var host = game.players_by_peer.get(1)
	if host == null or game.hud == null:
		return
	var s := _pstate(1)
	if at.call(0.5):
		s["$"] = 20000
		s.slots = [_weapon("P9 PISTOL")]
		s.cur = 0
		s.reloads = 0
		respawn(host, Floor.START + Vector3(0, 0.5, 0))
		lab_m["_shots0"] = stats.shots
	# fire: RT
	if at.call(1.0):
		_pad_axis(JOY_AXIS_TRIGGER_RIGHT, 1.0)
	if at.call(1.3):
		_pad_axis(JOY_AXIS_TRIGGER_RIGHT, 0.0)
	if at.call(1.6):
		lab_m["pad_mode"] = _Controls.using_pad
		lab_m["rt_shots"] = stats.shots - int(lab_m._shots0)
		lab_m["_shots1"] = stats.shots
		var f := Vector2(host.aim_flat.x, host.aim_flat.z).normalized()
		_lab["z"] = crowd.spawn(Crowd.INTERN, {"kind": "stairs", "pos": Vector2(host.global_position.x, host.global_position.z) + f * 1.0}, 9999.0, 0.0)
	# melee: RB (a hit on the one in front, no shot)
	if at.call(1.8):
		_pad_btn(JOY_BUTTON_RIGHT_SHOULDER, true)
	if at.call(1.9):
		_pad_btn(JOY_BUTTON_RIGHT_SHOULDER, false)
	if at.call(2.2):
		var zd: Dictionary = crowd.z.get(int(_lab.z), {})
		lab_m["rb_hit"] = not zd.is_empty() and float(zd.hp) < 9999.0
		lab_m["rb_shots"] = stats.shots - int(lab_m._shots1)
		if not zd.is_empty():
			crowd.kill(int(_lab.z), Vector2.ZERO, 0, "", true)
		s.hp = s.max
		lab_m["_reloads0"] = int(s.get("reloads", 0))
	# reload: tap X
	if at.call(2.6):
		_pad_btn(JOY_BUTTON_X, true)
	if at.call(2.7):
		_pad_btn(JOY_BUTTON_X, false)
	if at.call(2.9):
		lab_m["x_reloads"] = int(s.get("reloads", 0)) - int(lab_m._reloads0)
	# swap: Y (not while an end-match vote runs)
	if at.call(4.4):
		s.rl = 0.0
		_give_weapon(s, "12G PUMP")
		lab_m["_cur0"] = int(s.cur)
	if at.call(4.6):
		_pad_btn(JOY_BUTTON_Y, true)
	if at.call(4.65):
		var h = game.hud
		lab_m["y_bit"] = local_input_bits(0) & 64 != 0
		h._endvote_on = true
		lab_m["y_bit_endvote"] = local_input_bits(0) & 64 != 0
		h._endvote_on = false
	if at.call(4.7):
		_pad_btn(JOY_BUTTON_Y, false)
	if at.call(5.0):
		lab_m["y_swapped"] = int(s.cur) != int(lab_m._cur0)
		s.cur = 0   # (the STAPLER: the wall gun below replaces it)
	# buy a wall gun: aim at it, RT doesn't buy (it fires), X does (and doesn't reload)
	var wk := _bkey("wall.0")
	if t >= 5.5 and t < 8.2:
		var bp: Vector3 = buttons.pos_of(wk)
		if at.call(5.5):
			respawn(host, buttons.spot_for(wk, 1.0) + Vector3(0, 0.1, 0))
		var away: Vector3 = host.global_position - bp
		away.y = 0.0
		var o: Vector3 = bp + away.normalized() * 2.4 + Vector3(0.5, 1.1, 0)   # (behind and above your head, as the orbit camera)
		game.rig.override_xf = Transform3D(Basis.looking_at(bp - o, Vector3.UP), o)
	if at.call(6.8):
		lab_m["hover"] = str(_wbtn.hover) == wk
		lab_m["chip"] = str(_wbtn._ui_last)
		lab_m["_money0"] = int(s["$"])
		lab_m["_shots2"] = stats.shots
		_pad_axis(JOY_AXIS_TRIGGER_RIGHT, 1.0)
	if at.call(7.0):
		_pad_axis(JOY_AXIS_TRIGGER_RIGHT, 0.0)
	if at.call(7.3):
		lab_m["rt_no_buy"] = int(s["$"]) == int(lab_m._money0) and not _has_gun(s, "KR-45 SMG")
		lab_m["rt_fired_on_button"] = stats.shots - int(lab_m._shots2)
		lab_m["_reloads1"] = int(s.get("reloads", 0))
		s.rl = 0.0
		_cur_weapon(s).ammo = 1
	if at.call(7.5):
		_pad_btn(JOY_BUTTON_X, true)
	if at.call(7.6):
		_pad_btn(JOY_BUTTON_X, false)
	if at.call(8.0):
		lab_m["x_bought"] = _has_gun(s, "KR-45 SMG") and int(s["$"]) < int(lab_m._money0)
		lab_m["x_button_reloads"] = int(s.get("reloads", 0)) - int(lab_m._reloads1)
	# revive: hold X by a downed friend
	if at.call(8.2):
		game.rig.override_xf = null
		respawn(host, Floor.START + Vector3(0, 0.5, 0))
		var bot = game.players_by_peer.get(900)
		if bot != null:
			respawn(bot, Floor.START + Vector3(1.0, 0.5, 0))
		_pstate(900)
		_go_down(900)
	if at.call(8.6):
		s.rl = 0.0
		_cur_weapon(s).ammo = 1
		lab_m["_reloads2"] = int(s.get("reloads", 0))
		_pad_btn(JOY_BUTTON_X, true)
	if at.call(9.3):
		lab_m["revive_prompt"] = game.hud.fill_prompt(prompt_for(host))
	if at.call(8.6 + REVIVE_T + 0.6):
		_pad_btn(JOY_BUTTON_X, false)
		lab_m["revived"] = int(_pstate(900).st) == UP
		lab_m["revive_reloads"] = int(s.get("reloads", 0)) - int(lab_m._reloads2)
		# the card on both devices
		var how: Array = META.card.how
		lab_m["card_pad"] = game.hud._fill(str(how[0])).get_slice(".", 0)
		lab_m["buy_pad"] = game.hud._fill(str(how[1])).get_slice(":", 0)
		_Controls.using_pad = false
		lab_m["card_kb"] = game.hud._fill(str(how[0])).get_slice(".", 0)
		lab_m["buy_kb"] = game.hud._fill(str(how[1])).get_slice(":", 0)
		_Controls.using_pad = true
		var cp: String = lab_m.card_pad
		var ck: String = lab_m.card_kb
		var rp: String = lab_m.revive_prompt
		var ok: bool = lab_m.pad_mode and int(lab_m.rt_shots) > 0 and lab_m.rb_hit and int(lab_m.rb_shots) == 0 \
			and int(lab_m.x_reloads) == 1 and lab_m.y_bit and not lab_m.y_bit_endvote and lab_m.y_swapped \
			and lab_m.hover and "[X]" in str(lab_m.chip) and lab_m.rt_no_buy and lab_m.x_bought and int(lab_m.x_button_reloads) == 0 \
			and lab_m.revived and int(lab_m.revive_reloads) == 0 and "[X] revive" in rp and "[B] drag" in rp \
			and cp.begins_with("RT fires") and "Y swaps" in cp and "RB melees" in cp \
			and ck.begins_with("Left click fires") and "Q swaps" in ck and "Right click aims" in ck and "LT aims" in cp \
			and "LB throws a frag" in cp and "V throws a frag" in ck and str(lab_m.buy_pad).ends_with("press X") \
			and str(lab_m.buy_kb).ends_with("press E") and "buy $500" in str(lab_m.chip)   # (round 4: the card names {use}, like the hover chip's [E] buy $500)
		lab_m["base_ok"] = ok
		_pad_btn(JOY_BUTTON_X, false)
	_lab_pad3(t0, t, host, s)


## deadline_pad, round 3: LT aims down sights (the server slows you and faces you where you aim), LB throws a
## TONER, B grabs, the left stick click sprints; then the keyboard: RMB aims, G / V throw, F grabs, LMB fires,
## and LMB aimed at a world button presses it without a shot.
func _lab_pad3(t0: float, t: float, host, s: Dictionary) -> void:
	var at := func(x: float) -> bool: return t0 < x and t >= x
	var T := 8.6 + REVIVE_T + 0.6
	if t < T + 0.2:
		return
	if at.call(T + 0.3):
		respawn(host, Floor.START + Vector3(0, 0.5, 0))
		s.nades = 2
		s.thrown = 0
		_pad_axis(JOY_AXIS_TRIGGER_LEFT, 1.0)
	if at.call(T + 0.7):
		lab_m["lt_ads"] = bool(s.get("ads", false)) and float(host.mods.get("speed", 1.0)) == ADS_SPEED and host.face_aim
		lab_m["lt_spread"] = _spread(host, s, "line")
		lab_m["lt_cam"] = float(game.rig.zoom)
		_pad_axis(JOY_AXIS_TRIGGER_LEFT, 0.0)
	if at.call(T + 1.0):
		lab_m["lt_off"] = not bool(s.get("ads", false)) and not host.mods.has("speed") and not host.face_aim
		host.has_cam = true
		lab_m["hip_spread"] = _spread(host, s, "line")
		_pad_btn(JOY_BUTTON_LEFT_SHOULDER, true)
	if at.call(T + 1.1):
		lab_m["lb_sprint"] = _lab_bits() & 16 != 0
		_pad_btn(JOY_BUTTON_LEFT_SHOULDER, false)
	if at.call(T + 1.4):
		lab_m["lb_nades"] = [int(s.nades), int(s.thrown)]
		_pad_btn(JOY_BUTTON_B, true)
		_pad_btn(JOY_BUTTON_LEFT_STICK, true)
	if at.call(T + 1.5):
		var bb := _lab_bits()
		lab_m["b_grab"] = bb & 2 != 0 and bb & 256 == 0
		lab_m["l3_sprint"] = bb & 16 != 0 and bb & NADE_BIT == 0
		_pad_btn(JOY_BUTTON_B, false)
		_pad_btn(JOY_BUTTON_LEFT_STICK, false)
	# the keyboard and mouse
	if at.call(T + 1.8):
		if host.grab_target != null:
			host._release()   # (B picked up the junk beside you)
		_Controls.using_pad = false
		_lab_mouse(MOUSE_BUTTON_RIGHT, true)
	if at.call(T + 2.2):
		lab_m["rmb_ads"] = bool(s.get("ads", false))
		lab_m["rmb_bits"] = _lab_bits() & (ADS_BIT | 4)
		_lab_mouse(MOUSE_BUTTON_RIGHT, false)
	if at.call(T + 2.3):
		_lab_key(KEY_G, true)
	if at.call(T + 2.4):
		_lab_key(KEY_G, false)
	if at.call(T + 3.6):
		lab_m["g_nades"] = int(s.nades)
		_lab_key(KEY_V, true)
	if at.call(T + 3.7):
		_lab_key(KEY_V, false)
	if at.call(T + 4.0):
		lab_m["v_empty"] = [int(s.nades), int(s.thrown)]
		_lab_key(KEY_F, true)
		lab_m["_shots3"] = stats.shots
	if at.call(T + 4.1):
		lab_m["f_grab"] = _lab_bits() & 2 != 0
		_lab_key(KEY_F, false)
	if at.call(T + 4.25):
		if host.grab_target != null:
			host._release()
		s.rl = 0.0
		s.cd = 0.0
		_cur_weapon(s).ammo = 5
		_lab_mouse(MOUSE_BUTTON_LEFT, true)
	if at.call(T + 4.45):
		_lab_mouse(MOUSE_BUTTON_LEFT, false)
		lab_m["lmb_shots"] = stats.shots - int(lab_m._shots3)
	# LMB on a wall gun's button: a refill, no shot
	var wk := _bkey("wall.0")
	if t >= T + 4.5 and t < T + 7.0:
		var bp: Vector3 = buttons.pos_of(wk)
		if at.call(T + 4.5):
			respawn(host, buttons.spot_for(wk, 1.0) + Vector3(0, 0.1, 0))
		var away: Vector3 = host.global_position - bp
		away.y = 0.0
		var o: Vector3 = bp + away.normalized() * 2.4 + Vector3(0.5, 1.1, 0)
		game.rig.override_xf = Transform3D(Basis.looking_at(bp - o, Vector3.UP), o)
	if at.call(T + 5.8):
		for w in s.slots:
			if str(w.w) == "KR-45 SMG":
				w.ammo = 0
				w.res = 0
		s.cd = 0.0
		lab_m["kb_hover"] = str(_wbtn.hover) == wk
		lab_m["_money3"] = int(s["$"])
		lab_m["_shots4"] = stats.shots
		_lab_mouse(MOUSE_BUTTON_LEFT, true)
	if at.call(T + 6.2):
		_lab_mouse(MOUSE_BUTTON_LEFT, false)
	if at.call(T + 6.6):
		lab_m["lmb_bought"] = int(s["$"]) < int(lab_m._money3)
		lab_m["lmb_button_shots"] = stats.shots - int(lab_m._shots4)
		game.rig.override_xf = null
		_Controls.using_pad = true
		var ok: bool = bool(lab_m.get("base_ok", false)) and lab_m.lt_ads and float(lab_m.lt_spread) == 0.0 and lab_m.lt_off \
			and float(lab_m.hip_spread) > 0.0 and not lab_m.lb_sprint and lab_m.lb_nades == [1, 1] and lab_m.b_grab and lab_m.l3_sprint \
			and lab_m.rmb_ads and int(lab_m.rmb_bits) == ADS_BIT and int(lab_m.g_nades) == 0 and lab_m.v_empty == [0, 2] and lab_m.f_grab \
			and int(lab_m.lmb_shots) > 0 and lab_m.kb_hover and lab_m.lmb_bought and int(lab_m.lmb_button_shots) == 0
		lab_m["result"] = "ok" if ok else "FAIL"
		lab_report()


## (labs) this frame's input bits as game.gd builds them from the actions, through local_input_bits.
func _lab_bits() -> int:
	var b := 0
	var acts := ["jump", "grab", "slap", "use", "sprint", "brake", "rotate", "reload", "crouch"]
	for i in acts.size():
		if Input.is_action_pressed(acts[i]):
			b |= 1 << i
	return local_input_bits(b)


func _lab_mouse(btn: int, down: bool) -> void:
	var e := InputEventMouseButton.new()
	e.button_index = btn
	e.pressed = down
	Input.parse_input_event(e)


func _lab_key(k: Key, down: bool) -> void:
	var e := InputEventKey.new()
	e.physical_keycode = k
	e.keycode = k
	e.pressed = down
	Input.parse_input_event(e)


func _has_gun(s: Dictionary, wname: String) -> bool:
	for w in s.slots:
		if str(w.w) == wname:
			return true
	return false


func _pad_btn(btn: int, down: bool) -> void:
	var e := InputEventJoypadButton.new()
	e.device = 1
	e.button_index = btn
	e.pressed = down
	e.pressure = 1.0 if down else 0.0
	Input.parse_input_event(e)


func _pad_axis(ax: int, v: float) -> void:
	var e := InputEventJoypadMotion.new()
	e.device = 1
	e.axis = ax
	e.axis_value = v
	Input.parse_input_event(e)


# ------------------------------------------------------------------ seeded layout labs (box start, perk shuffle)

## deadline_box_start / deadline_perk_shuffle, part 1 (data only, nothing built): the door costs (Dijkstra over
## Floor.DOORS from the Farm), then 200 seeds: every box start is an eligible spot and every eligible spot comes
## up / every perk order passes the validator, determinism (each seed twice), seed 0 = classic, the flag off =
## classic. Part 2 (_lab_seed_net): a --join client and a late joiner see the same box spot and the same perks.
func _lab_seed_data() -> void:
	var f: Array = []
	var cost := Floor.door_costs()
	var want := {Floor.FARM: 0, Floor.BREAK: 750, Floor.RECEPTION: 750, Floor.CONFERENCE: 1000, Floor.COPY: 1000,
		Floor.RESTROOMS: 1500, Floor.HR: 1750, Floor.CORNER: 2250, Floor.IT: 2250, Floor.MAIL: 2500}
	for r in want:
		if int(cost[r]) != int(want[r]):
			f.append("door cost %s %d, not %d" % [Floor.short_name(r), int(cost[r]), int(want[r])])
	var el := Floor.box_start_spots()
	var spots: Array = []
	for i in Floor.BOX_SPOTS.size():
		var r := int(Floor.BOX_SPOTS[i][0])
		spots.append("%d %s $%d%s" % [i, Floor.short_name(r), int(cost[r]), " START" if el.has(i) else ""])
		if el.has(i) and (r == Floor.FARM or int(cost[r]) > Floor.BOX_START_MAX):
			f.append("spot %d isn't eligible" % i)
	lab_m["box_spots"] = spots
	lab_m["eligible"] = el
	var n := 200
	var t0 := Time.get_ticks_usec()
	if Net.lab == "deadline_box_start":
		if Floor.box_start(0) != 0:
			f.append("seed 0 starts at %d" % Floor.box_start(0))
		var seen := {}
		for k in n:
			var sd := k + 1
			var a := Floor.box_start(sd)
			if a != Floor.box_start(sd):
				f.append("seed %d not deterministic" % sd)
			if not el.has(a):
				f.append("seed %d starts at %d" % [sd, a])
			seen[a] = int(seen.get(a, 0)) + 1
		lab_m["starts"] = seen
		for i in el:
			if not seen.has(i):
				f.append("spot %d never comes up" % i)
		if el.size() < 2:
			f.append("only %d eligible spots" % el.size())
	elif Net.lab == "deadline_perk_fixed":
		# fixed mode: every seed keeps the classic machines (the box start still follows the seed)
		var classic := Floor.classic_perks()
		for k in n:
			if Floor.perk_order(k + 1, false) != [classic, 0]:
				f.append("seed %d moved a perk in fixed mode" % (k + 1))
		if perk_shuffle_on():
			f.append("fixed lab: the shuffle is on")
	else:
		if not Floor.PERK_SHUFFLE:
			f.append("the shuffle isn't the default")
		var classic := Floor.classic_perks()
		if Floor.perk_order_ok(classic) != "":
			f.append("classic order fails: %s" % Floor.perk_order_ok(classic))
		var bad := classic.duplicate()   # DONUT and ESPRESSO only in the IT Closet and the Restrooms
		bad[0] = "PACKHORSE PORTER"
		bad[1] = "QUICKDRAW RYE"
		bad[4] = "BULWARK BITTERS"
		bad[5] = "TRIGGER TONIC"
		if Floor.perk_order_ok(bad) == "":
			f.append("the validator passed BULWARK BITTERS / TRIGGER TONIC only behind $1500+")
		if Floor.perk_order(0, true)[0] != classic:
			f.append("seed 0 shuffled")
		var tries := {}
		var orders := {}
		var falls := 0
		var where := {}
		for k in n:
			var sd := k + 1
			var po: Array = Floor.perk_order(sd, true)
			if Floor.Seeded.layout_hash(po) != Floor.Seeded.layout_hash(Floor.perk_order(sd, true)):
				f.append("seed %d not deterministic" % sd)
			if Floor.perk_order(sd, false)[0] != classic:
				f.append("seed %d shuffled with the flag off" % sd)
			var why := Floor.perk_order_ok(po[0])
			if why != "":
				f.append("seed %d: %s" % [sd, why])
			if int(po[1]) == 0:
				falls += 1
			tries[int(po[1])] = int(tries.get(int(po[1]), 0)) + 1
			orders[str(po[0])] = true
			var dn: Array = po[0]
			var dk := Floor.short_name(int(Floor.PERKS[dn.find("BULWARK BITTERS")][1]))
			where[dk] = int(where.get(dk, 0)) + 1
		lab_m["attempts"] = tries
		lab_m["fallbacks"] = falls
		lab_m["distinct"] = orders.size()
		lab_m["donut_rooms"] = where
		if falls > n / 100:
			f.append("%d fallbacks to classic" % falls)
		if orders.size() < n / 2:
			f.append("only %d distinct orders" % orders.size())
	lab_m["seeds"] = n
	lab_m["ms_per_seed"] = snappedf(float(Time.get_ticks_usec() - t0) / 1000.0 / n, 0.001)
	_lab["fails"] = f


## Part 2: this run's seed (random; the box lab picks one whose box isn't at CONFERENCE) on the host, a headless
## --join client (--lab=deadline_seed_client) and a late joiner; each reports what it sees (_seed_client_tick).
func _lab_seed_net(dt: float) -> void:
	_lab.t = float(_lab.t) + dt
	var kids: Array = _lab.kids
	var rep: Dictionary = _lab.rep
	if kids.size() == 0 and float(_lab.t) > 1.0 or kids.size() == 1 and rep.size() >= 1 and float(_lab.t) > float(_lab.get("t1", 0.0)) + 5.0:
		var i := kids.size()
		var path := ProjectSettings.globalize_path("user://lab_dlseed%d%s.log" % [i, Net.Wallet.lab_tag()])
		DirAccess.remove_absolute(path)
		(_lab.logs as Array).append(path)
		var args := PackedStringArray(["--headless", "--fixed-fps", "60", "--log-file", path])
		if OS.has_feature("editor"):
			args.append_array(["--path", ProjectSettings.globalize_path("res://")])
		args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=Seed%d" % i, "--lab=deadline_seed_client"])
		kids.append(OS.create_process(OS.get_executable_path(), args))
		if i == 1:
			_lab["late_t"] = _lab.t
	if rep.size() == 1 and not _lab.has("t1"):
		_lab["t1"] = _lab.t
	if rep.size() < 2 and float(_lab.t) < 380.0:
		return
	for kid in kids:
		if int(kid) > 0:
			OS.kill(int(kid))
	var f: Array = _lab.get("fails", [])
	if rep.size() < 2:
		f.append("only %d of 2 clients reported" % rep.size())
	if box.spot != Floor.box_start(level_seed):
		f.append("box at %d, the seed says %d" % [int(box.spot), Floor.box_start(level_seed)])
	if Net.lab == "deadline_perk_shuffle" and (perk_tries == 0 or not perk_shuffle):
		f.append("the host didn't shuffle (the default)")
	if Net.lab == "deadline_perk_fixed" and (perk_shuffle or perks != Floor.classic_perks() or level_seed <= 0):
		f.append("fixed mode: shuffle %s, seed %d, perks %s" % [str(perk_shuffle), level_seed, str(perks)])
	var want := _seed_view()
	for i in perks.size():   # (the host's own machines and buttons match its perks)
		if str(want.labels[i]) != str(perks[i]) or str(want.get("cols", [])[i]) != Build.mat(Floor.PERK_COL[perks[i]]).albedo_color.to_html(false) \
				or str(want.get("panels", [])[i]) != str(Floor.PERK_SHORT[perks[i]]):
			f.append("host machine %d %s / %s / %s for %s" % [i, want.labels[i], want.cols[i], want.panels[i], perks[i]])
	for pid in rep:
		var r: Dictionary = rep[pid]
		for k in want:
			if str(r.get(k)) != str(want[k]):
				f.append("client %d %s %s, not %s" % [pid, k, str(r.get(k)), str(want[k])])
		if int(r.get("box", -1)) != int(box.spot) or str(r.get("box_nodes")) != str([int(box.spot)]) or str(r.get("holders")) != str([int(box.spot)]):
			f.append("client %d box %s drawn %s buttons %s, the box is at %d" % [pid, str(r.get("box")), str(r.get("box_nodes")), str(r.get("holders")), int(box.spot)])
	for lp in _lab.logs:
		var fa := FileAccess.open(str(lp), FileAccess.READ)
		if fa != null and fa.get_as_text().count("SCRIPT ERROR") > 0:
			f.append("client script errors (%s)" % str(lp).get_file())
	lab_m["seed"] = level_seed
	lab_m["box"] = int(box.spot)
	lab_m["perks"] = perks
	lab_m["shuffle"] = perk_shuffle
	lab_m["clients"] = rep.size()
	lab_m["late_join_at_s"] = snappedf(float(_lab.late_t), 0.1)
	lab_m["result"] = "ok" if f.is_empty() else "FAIL"
	if not f.is_empty():
		lab_m["problems"] = f.slice(0, 12)
	lab_report()


## What a peer shows: its seed, the flag, the perk names, the machines' colours / panels / button names (and on
## a client: where the box is drawn and which spot's buttons are in the world).
func _seed_view() -> Dictionary:
	var cols: Array = []
	var panels: Array = []
	for mach in nodes.get("perks", []):
		var c := ""
		for ch in (mach as Node).get_children():
			if ch is MeshInstance3D and ch.get_meta("perk_body", false) and (ch as MeshInstance3D).material_override is StandardMaterial3D:
				c = ((ch as MeshInstance3D).material_override as StandardMaterial3D).albedo_color.to_html(false)
		cols.append(c)
		var wl = mach.get_meta("panel") if (mach as Node).has_meta("panel") else null
		panels.append(str(wl.text) if wl is Label3D else "")
	var labels: Array = []
	for i in perks.size():
		labels.append(str((buttons.all.get(_bkey("perk.%d" % i), {}) as Dictionary).get("label", "")))
	var v := {"seed": level_seed, "shuffle": perk_shuffle, "perks": perks, "labels": labels}
	if not Net.dedicated:
		v["cols"] = cols
		v["panels"] = panels
	return v


## Client side (--lab=deadline_seed_client): once the seed and the box's state are in, tell the server what it sees.
var _sc := {"t": 0.0, "sent": false}
func _seed_client_tick(dt: float) -> void:
	if bool(_sc.sent) or level_seed < 0 or not _cl.has("bx") or not multiplayer.has_multiplayer_peer() or multiplayer.is_server():
		return
	_sc.t = float(_sc.t) + dt
	if float(_sc.t) < 1.5:
		return   # (a few state packets: the present gets drawn, the buttons placed)
	_sc.sent = true
	var v := _seed_view()
	v["box"] = int((_cl.bx as Array)[0])
	var bn: Array = _box_ns.keys()
	bn.sort()
	v["box_nodes"] = bn
	var hs: Array = []
	for i in _box_holders.size():
		var bs: Array = Floor.BOX_SPOTS[i]
		if (_box_holders[i] as Node3D).position.distance_to(Vector3(bs[1], 0, bs[2])) < 0.01:
			hs.append(i)
	v["holders"] = hs
	rpc_id(1, "_lab_seed_rep", v)


@rpc("any_peer", "call_remote", "reliable")
func _lab_seed_rep(v: Dictionary) -> void:
	if Net.lab in SEED_LABS and multiplayer.is_server():
		(_lab.rep as Dictionary)[multiplayer.get_remote_sender_id()] = v


# ------------------------------------------------------------------ deadline_human: a real client, aiming like a person

## deadline_human (owner playtest v0.25.1: "we bought the gun but couldn't get it"). The server spawns a headless
## --join client (--lab=deadline_human_client, not a bot). For each machine the server puts the client's body
## in front of it; the CLIENT then turns its own camera rig until the crosshair (the camera's centre ray) is on
## the thing, as a person would with the shoulder camera, and clicks LMB through Input (world_buttons.gd's own
## press path: _pick_now, lit, the RPC, the server's reach / sight / rate checks). The server checks what
## changed: the breaker, a door, a wall gun, its ammo, a perk, a box spin, TAKING the box gun (aimed at the box
## itself, then at the floating gun), the Augmentor and its tray, a trap, and holding FIX on a window.
## [step, button, seconds held, what the crosshair is on ("" = the button), key ("lmb" / "e")]
const HUMAN_STEPS := [["breaker", "breaker", 0.12, "", "lmb"], ["door", "door.0.0", 0.12, "", "lmb"], ["wall", "wall.0", 0.12, "", "lmb"],
	["ammo", "wall.0", 0.12, "", "e"], ["perk", "perk.0", 0.12, "", "lmb"],
	["box_buy", "box", 0.12, "", "lmb"], ["box_take", "box", 0.12, "", "lmb"],
	["box_buy2", "box", 0.12, "", "lmb"], ["box_take_gun", "box", 0.12, "box_gun", "lmb"],
	["box_buy3", "box", 0.12, "", "e"], ["box_take_crate", "box", 0.12, "box_crate", "e"],
	["copier", "copier", 0.12, "", "lmb"], ["copier_take", "copier", 0.12, "copier_gun", "lmb"],
	["copier2", "copier", 0.12, "", "lmb"], ["unjam1", "copier", 0.12, "", "lmb"], ["unjam2", "copier", 0.12, "", "lmb"],
	["unjam3", "copier", 0.12, "", "lmb"], ["copier_take2", "copier", 0.12, "copier_gun", "e"],
	["trap", "trap.0", 0.12, "", "lmb"], ["fix", "win.0", 2.4, "", "lmb"], ["fix_e", "win.0", 2.4, "window", "e"],
	["box_buy4", "box", 0.12, "", "lmb"], ["box_take_side", "box", 0.12, "box_gun", "lmb"],
	["box_buy5", "box", 0.12, "", "lmb"], ["box_take_back", "box", 0.12, "box_gun", "e"],
	["copier3", "copier", 0.12, "", "lmb"], ["copier_take_side", "copier", 0.12, "copier_end_r", "lmb"],
	["copier4", "copier", 0.12, "", "lmb"], ["copier_take_left", "copier", 0.12, "copier_end_l", "e"],
	["aim0", "", 0.1, "", "fire"], ["aim1", "", 0.1, "", "fire"], ["aim2", "", 0.1, "", "fire"], ["aim3", "", 0.1, "", "fire"],
	["aim4", "", 0.1, "", "fire"], ["aim5", "", 0.1, "", "fire"], ["aim6", "", 0.1, "", "fire"], ["aim7", "", 0.1, "", "fire"],
	["aim8", "", 0.1, "", "fire"]]
## The aim steps (owner 2026-12-06: "bullets aren't going where I aim"): the client stands in the Cubicle Farm's
## aisle and puts its crosshair on a coworker's head or body (where its model draws them: _head_pos), hip fire
## or aimed down sights (RMB held), and fires one P9 round with LMB. The hit must land in that zone.
## [kind, metres away, sideways offset, "head" / "body", ads]
const AIM_CASES := [[Crowd.INTERN, 4.0, 0.0, "head", false], [Crowd.INTERN, 4.0, 0.0, "body", false],
	[Crowd.INTERN, 9.0, -1.0, "head", true], [Crowd.INTERN, 9.0, 0.8, "body", true], [Crowd.MANAGER, 6.0, 0.5, "head", true],
	[Crowd.TEMP, 3.0, -0.6, "head", false], [Crowd.CEO, 10.0, 0.0, "head", true], [Crowd.CEO, 10.0, 0.0, "body", false],
	[Crowd.REPLY, 5.0, 0.0, "head", false]]


func _lab_human(dt: float) -> void:
	_lab.t = float(_lab.t) + dt
	if _lab.has("zyaw") and crowd.z.has(int(_lab.get("zid", -1))):
		crowd.z[int(_lab.zid)].yaw = float(_lab.zyaw)
	_lab_pin(dt)
	if Net.lab == "deadline_human_lag":
		_lab_pace()
	var steps: Array = LAG_STEPS if Net.lab == "deadline_human_lag" else HUMAN_STEPS
	var f: Array = _lab.fails
	if int(_lab.kid) == 0 and float(_lab.t) > 1.0:
		var path := ProjectSettings.globalize_path("user://lab_dlhuman%s.log" % Net.Wallet.lab_tag())
		DirAccess.remove_absolute(path)
		_lab.log = path
		# (the lag lab's client runs in real time, so the fake lag and the drawn coworkers are a real far
		# friend's; the server holds its ticks to real time too: _lab_pace)
		var args := PackedStringArray(["--headless", "--log-file", path] if Net.lab == "deadline_human_lag" else ["--headless", "--fixed-fps", "60", "--log-file", path])
		if OS.has_feature("editor"):
			args.append_array(["--path", ProjectSettings.globalize_path("res://")])
		args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=Human", "--lab=deadline_human_client"])
		if Net.lab == "deadline_human_lag":
			args.append("--fake-lag=%s" % LAG_SPEC)   # (a far friend: the round trip, jitter, no loss)
		_lab.kid = OS.create_process(OS.get_executable_path(), args)
	var pid := 0
	for k in game.players_by_peer:
		if int(k) != 1:
			pid = int(k)
	if pid == 0 or not pl.has(pid):
		if float(_lab.t) > 90.0 and Time.get_ticks_msec() > 90000:   # (wall clock: the spawned client loads in real time)
			f.append("the client never joined")
			_lab_human_end()
		return
	var p = game.players_by_peer[pid]
	var s: Dictionary = pl[pid]
	var si := int(_lab.si)
	if si >= steps.size() or (float(_lab.t) > 220.0 and Time.get_ticks_msec() > 220000):   # (wall clock too: --fixed-fps time runs ahead of the real client)
		if si < steps.size():
			f.append("timed out at %s (t %.0f, copier %s, box %s)" % [steps[si][0], float(_lab.t), str(copier.get("state")), str(box.get("state"))])
		_lab_human_end()
		return
	var step: Array = steps[si]
	var what := str(step[0])
	if not bool(_lab.sent):
		if float(_lab.wait) > 0.0:
			_lab.wait = float(_lab.wait) - dt
			return
		s["$"] = 50000
		s.st = UP
		match what:
			"breaker":
				power = false
			"ammo":
				(s.slots[int(s.cur)] as Dictionary).res = 0
				(s.slots[int(s.cur)] as Dictionary).mag = 0
			"box_buy", "box_buy2", "box_buy3", "box_buy4", "box_buy5":
				box.state = "idle"
				box.uses = 0
				box.limit = 99
			"box_take", "box_take_gun", "box_take_crate", "box_take_side", "box_take_back":
				if str(box.state) != "offer":
					return   # (still spinning)
			"copier", "copier2", "copier3", "copier4":
				(s.slots as Array)[int(s.cur)] = _weapon("KR-45 SMG")
			"unjam1":
				copier.state = "jam"   # (a jam, forced: three presses on START clear it)
				copier.slaps = 0
			"copier_take", "copier_take2", "copier_take_side", "copier_take_left":
				if str(copier.state) != "ready":
					return
			"fix", "fix_e":
				boards[0] = 0
		if what.begins_with("aim"):
			_lab_aim_send(pid, p, s, si, int(what.substr(3)))
			return
		if what in SHOT_STEPS:
			_lab_shot_send(pid, p, s, si, what)
			return
		if what == "trust":
			_lab_trust(pid, p, s)
			_lab_next()
			return
		var bid := str(step[1])
		if bid == "box":
			bid = "box.%d" % int(box.spot)
		var aim := str(step[3]) if str(step[3]) != "" else bid
		_lab.bid = bid
		_lab.before = _lab_human_snap(pid)
		var stand: Vector3 = buttons.spot_for(_bkey(bid), 1.6 if not what.begins_with("fix") else 1.3) + Vector3(0, 0.1, 0)
		if what == "fix_e":   # (at the window's middle, inside: not aiming at the FIX button)
			var g := Floor.window_geo(0)
			var ins: Vector2 = (g[0] as Vector2) - (g[1] as Vector2) * 1.1
			stand = Vector3(ins.x, 1.0, ins.y)
		# takes from the side and from behind (v0.25.2 review): the button's face test used to refuse them
		var bxy := _box_pos(int(box.spot))
		match what:
			"box_take_side":   # beside the crate, level with it (behind the OPEN button's face)
				stand = Vector3(bxy.x + 1.3, 1.0, bxy.y - 0.1)
			"box_take_back":   # its back corner (every crate's back is near a wall)
				stand = Vector3(bxy.x - 1.0, 1.0, bxy.y - 0.5)
			"copier_take_side":   # off its right end, beside the machine (behind START's face; its back is on the wall)
				stand = Vector3(Floor.COPIER.x + 1.8, 1.0, -15.4)
			"copier_take_left":   # off its left end, the same
				stand = Vector3(Floor.COPIER.x - 1.8, 1.0, -15.5)
		respawn(p, stand)
		buttons._rate.erase(pid)
		buttons.stats.refused = {}
		_lab.sent = true
		_lab.st = float(_lab.t)
		_lab.rep = {}
		rpc_id(pid, "_lab_hc_go", si, aim, _bkey(bid), float(step[2]), str(step[4]))
		return
	if float(_lab.get("aim_wait", 0.0)) > 0.0:
		_lab.aim_wait = float(_lab.aim_wait) - dt
		if float(_lab.aim_wait) <= 0.0:
			if what in SHOT_STEPS:
				_lab_shot_fire(pid, what)
			else:
				_lab_aim_fire(pid)
		return
	if (_lab.rep as Dictionary).is_empty():
		if float(_lab.t) - float(_lab.st) > 20.0:
			f.append("%s: the client never answered" % what)
			_lab_next()
		return
	if float(_lab.t) - float(_lab.rep_t) < 0.5:
		return
	var rep: Dictionary = _lab.rep
	if what.begins_with("aim"):
		_lab_aim_check(what, rep)
		_lab_next()
		return
	if what in SHOT_STEPS:
		_lab_shot_check(what, rep)
		_lab_next()
		return
	var a: Dictionary = _lab.before
	var b := _lab_human_snap(pid)
	var ok := false
	match what:
		"breaker":
			ok = power
		"door":
			ok = int(door_paid[0]) < 0
		"wall", "ammo":
			var wb: String = Floor.WALLBUYS[0][0]
			ok = _has_gun(s, wb) and (what == "wall" or res_of(_cur_weapon(s)) > 0)
		"perk":
			ok = (s.perks as Array).has(perks[0])
		"box_buy", "box_buy2", "box_buy3", "box_buy4", "box_buy5":
			ok = str(box.state) in ["spin", "offer"] and int(box.owner) == pid
			_lab.item = str(box.item)
		"box_take", "box_take_gun", "box_take_crate", "box_take_side", "box_take_back":
			ok = _has_gun(s, str(_lab.item)) and str(box.state) == "idle"
		"copier", "copier2", "copier3", "copier4":
			ok = str(copier.state) in ["copy", "jam", "ready"] and int(copier.owner) == pid
			if what != "copier2" and str(copier.state) == "jam":
				_copier_done()
			copier.will_jam = false   # (no random jam mid-copy: the unjam steps force their own)
		"unjam1", "unjam2":
			ok = str(copier.state) == "jam" and int(copier.slaps) == (1 if what == "unjam1" else 2)
		"unjam3":
			ok = str(copier.state) == "ready"
		"copier_take", "copier_take2", "copier_take_side", "copier_take_left":
			ok = str(copier.state) == "idle" and bool(_cur_weapon(s).up)
		"trap":
			ok = str(traps[0].state) != "ready"
		"fix", "fix_e":
			ok = int(boards[0]) >= 2
	var line := {"ok": ok, "hover": rep.get("hover", ""), "focus": rep.get("focus"), "refused": buttons.stats.refused.duplicate(), "cash": int(b.cash) - int(a.cash), "where": rep.get("where", "")}
	if what.begins_with("fix"):
		line["boards"] = int(boards[0])
	(_lab.res as Dictionary)[what] = line
	if not ok:
		f.append("%s (%s): %s" % [what, str(_lab.bid), JSON.stringify(line)])
	_lab_next()


## Screenshot scenes (deadline_hud --scene=boxtake | rebuild | elevator), the real shoulder camera (no --cam):
## boxtake: the crosshair on the BLACK BUDGET's floating gun while it waits for you (the take volume lights the
## crate's button, the chip says take); rebuild: standing at a window holding {use}, a board going back every
## BOARD_T with its dust and +$10, the missing ones glowing; elevator: 5 PM, the car open, Kevin inside.
func _shot_scene(s: Dictionary, sc: String) -> void:
	var host = game.players_by_peer.get(1)
	if host == null:
		return
	var aim_at := Vector3.INF
	match sc:
		"boxtake":
			box.state = "offer"
			box.item = "ROCKET LAUNCHER"
			box.owner = 1
			box.t = 2.0
			var bs: Array = Floor.BOX_SPOTS[int(box.spot)]
			if not _lab.has("placed"):
				_lab.placed = true
				respawn(host, Vector3(bs[1] - 0.4, 1.0, bs[2] + 2.0))
			aim_at = Vector3(bs[1], 1.5, bs[2])
		"rebuild":
			var g := Floor.window_geo(0)
			var c: Vector2 = g[0]
			var inn := Vector3(-(g[1] as Vector2).x, 0, -(g[1] as Vector2).y)
			if not _lab.has("placed"):
				_lab.placed = true
				boards[0] = 1
				respawn(host, Vector3(c.x, 1.0, c.y) + inn * 1.2)
				_lab.bt = 0.0
			_lab.bt = float(_lab.bt) + 1.0 / 60.0
			if float(_lab.bt) >= BOARD_T:
				_lab.bt = 0.0
				if boards[0] >= Floor.BOARDS - 1:
					boards[0] = 1
				s.board_t = BOARD_T
				_board_tick(1, s, 0, 0.0)
			aim_at = Vector3(c.x, 1.1, c.y)
		"elevator":
			if not _lab.has("placed"):
				_lab.placed = true
				_lab_bot(900, "Kevin", Vector3(0.6, 1.0, 19.6), false)
				_lab_bot(901, "Jess", Vector3(-0.8, 1.0, 18.6), false)
				round_no = shift_end
				power = true
				for d in Floor.DOORS.size():
					_open_door(d, 0)
				_elevator_arrives()
				respawn(host, Vector3(1.2, 1.0, 11.0))
			stage = "elevator"
			elevator_t = 42.0
			aim_at = Vector3(0, 2.0, 17.0)
	if aim_at.is_finite() and not Net.dedicated and game.rig != null:
		var cam := get_viewport().get_camera_3d()
		if cam != null:
			var d := (aim_at - cam.global_position).normalized()
			game.rig.yaw = atan2(-d.x, -d.z)
			game.rig.pitch = clampf(rad_to_deg(asin(d.y)), -70.0, 40.0)


## deadline_spectate (owner 2026-12-06: "When dead, make it so I can spectate"): the host goes down (still
## crawling, not watching), bleeds out, then watches a teammate over the shoulder with his own body hidden; LMB
## and RMB step through the living ones; the next hour brings him back to work and the camera home.
func _lab_spectate(dt: float) -> void:
	var t0: float = _lab.t
	_lab.t = t0 + dt
	var t: float = _lab.t
	var at := func(x: float) -> bool: return t0 < x and t >= x
	var f: Array = _lab.fails
	var host = game.players_by_peer.get(1)
	if host == null or not pl.has(1):
		return
	var s: Dictionary = pl[1]
	var rig = game.rig
	var chk := func(ok: bool, what: String) -> void:
		lab_m[what] = ok
		if not ok:
			f.append(what)
	if rig == null:
		f.append("no camera rig")
		lab_m["result"] = "FAIL"
		lab_m["problems"] = f
		lab_report()
		return
	if at.call(1.0):
		_go_down(1)
	if at.call(2.0):
		chk.call(int(s.st) == DOWN and int(rig.watch_peer) == 0, "downed_not_watching")
		chk.call(str(_held(s).w) == "P9 PISTOL" and int(_held(s).res) == DOWN_RES, "downed_p9")
		s.bleed = 0.05
	if at.call(3.0):
		chk.call(int(s.st) == BENCH, "bled_out")
		chk.call(int(rig.watch_peer) in [900, 901], "watching_teammate")
		chk.call(not host.visible, "body_hidden")
		lab_m["first"] = int(rig.watch_peer)
	if at.call(3.2):
		_lab_mouse(MOUSE_BUTTON_LEFT, true)
	if at.call(3.3):
		_lab_mouse(MOUSE_BUTTON_LEFT, false)
	if at.call(3.6):
		chk.call(int(rig.watch_peer) in [900, 901] and int(rig.watch_peer) != int(lab_m.get("first", 0)), "lmb_next")
	if at.call(3.8):
		_lab_mouse(MOUSE_BUTTON_RIGHT, true)
	if at.call(3.9):
		_lab_mouse(MOUSE_BUTTON_RIGHT, false)
	if at.call(4.2):
		chk.call(int(rig.watch_peer) == int(lab_m.get("first", 0)), "rmb_back")
	if at.call(4.5):
		_start_round()
		stage = "lab"
	if at.call(5.5):
		chk.call(int(s.st) == UP and int(rig.watch_peer) == 0, "back_to_work")
		chk.call(host.visible and host.global_position.distance_to(Floor.START) < 4.0, "body_back")
		lab_m["result"] = "ok" if f.is_empty() else "FAIL"
		if not f.is_empty():
			lab_m["problems"] = f
		lab_report()


## deadline_elevator (owner 2026-12-06: "The elevator part isn't clear"): 5 PM, the elevator arrives (the ding,
## the panel says OPEN); Kevin, in the car, presses CLOCK OUT: the doors shut in EL_CLOCKOUT s, he clocks out,
## the host (outside) stays: OVERTIME goes on. Two hours later it's back; the host gets in, CLOCK OUT, and with
## every person out the night ends.
func _lab_elevator(dt: float) -> void:
	var t0: float = _lab.t
	_lab.t = t0 + dt
	var t: float = _lab.t
	var at := func(x: float) -> bool: return t0 < x and t >= x
	var f: Array = _lab.fails
	var host = game.players_by_peer.get(1)
	var kev = game.players_by_peer.get(900)
	if host == null or kev == null or not pl.has(900):
		return
	var chk := func(ok: bool, what: String) -> void:
		lab_m[what] = ok
		if not ok:
			f.append(what)
	if at.call(0.5):
		pl[901].st = OUT   # (Jess sits this one out: Kevin is the only bot)
		round_no = shift_end
		stage = "wave"
		_end_round()
		chk.call(stage == "elevator" and elevator_t > 30.0, "arrives_at_5pm")
		chk.call(int(snd_log.get("dl_el_arrive", 0)) == 1, "arrival_ding")
	if at.call(1.0):
		var r := _lab_press(kev, "clockout")
		chk.call(r == "" and elevator_t <= EL_CLOCKOUT + 0.01, "clock_out_press")
		chk.call(not in_cab(host.global_position), "host_outside")
	if at.call(7.0):
		chk.call(int(pl[900].st) == OUT and int(pl[1].st) == UP, "kevin_rode_host_stayed")
		chk.call(stage == "break" and rides == 1, "overtime_goes_on")
		chk.call(int(snd_log.get("dl_el_doors", 0)) >= 2 and int(snd_log.get("dl_el_leave", 0)) >= 1, "door_sounds")
		stage_t = 0.1
	if at.call(8.0):
		chk.call(stage == "wave" and round_no == shift_end + 1, "overtime_round")
		round_no = shift_end + 2
		_end_round()
		chk.call(stage == "elevator", "back_two_hours_later")
		var r2 := _lab_press(host, "clockout")
		chk.call(r2 == "", "host_clock_out")
	if at.call(14.0):
		lab_m["end"] = "%s st%d" % [stage, int(pl[1].st)]
		chk.call(int(pl[1].st) == OUT and stage in ["wait", "over"], "night_over")
		lab_m["result"] = "ok" if f.is_empty() else "FAIL"
		if not f.is_empty():
			lab_m["problems"] = f
		lab_report()


## deadline_human_lag (v0.25.2 review: "bots never have a camera, so no bot run touches _cam_shot, _view_lag,
## _seen"): the same real --join client, through --fake-lag (LAG_SPEC), firing like a person at
##   mov0 / mov1   a coworker walking across the aisle (hip / aimed): the rewind must still give the hit;
##   roof0         a rocket over a 2.6 m office wall into the ceiling (Conference Room -> Corner Office): no
##                 coworker past the wall (under where the old ray would have ended) takes any damage;
##   roof1         a rocket up into the Cubicle Farm's upper wall over the IT Closet: nothing in the closet hurt;
##   touch0        a coworker in contact (0.65 m), the P9 at his body: a hit;
##   trust         server-side (no client): a camera origin 5.5 m out or behind a wall blocks the shot (no
##                 bot-aim fallback), and a person with no camera gets no aim assist.
## Plus aim0 / aim2 from AIM_CASES (still coworkers) under the lag.
const LAG_SPEC := "120,20,0"
const SHOT_STEPS := ["mov0", "mov1", "roof0", "roof1", "touch0"]
const LAG_STEPS := [["aim0", "", 0.1, "", "fire"], ["aim2", "", 0.1, "", "fire"], ["mov0", "", 0.1, "", "fire"],
	["mov1", "", 0.1, "", "fire_ads"], ["touch0", "", 0.1, "", "fire"], ["roof0", "", 0.1, "", "fire_ads"],
	["roof1", "", 0.1, "", "fire_ads"], ["trust", "", 0.1, "", ""]]
const ROOF := {"roof0": [Vector3(-7.5, 1.0, -15.0), Vector3(-14.5, 4.2, -15.0), [Vector2(-13.2, -15.0), Vector2(-18.0, -15.0), Vector2(-22.0, -15.0), Vector2(-30.0, -15.0)]],
	"roof1": [Vector3(14.0, 1.0, -2.0), Vector3(14.0, 5.0, -9.5), [Vector2(14.0, -8.0), Vector2(14.0, -11.0), Vector2(14.5, -14.5)]]}


## --fixed-fps runs ticks flat out: hold each to its 60 Hz slot (games/sentai/practice_lab.gd _pace).
func _lab_pace() -> void:
	var us := Time.get_ticks_usec()
	if int(_lab.get("pace_us", 0)) == 0:
		_lab.pace_us = us
		_lab.pace_n = 0
	_lab.pace_n = int(_lab.pace_n) + 1
	var due: int = int(_lab.pace_us) + int(_lab.pace_n) * 1000000 / 60
	if due > us:
		OS.delay_usec(due - us)
	elif us - due > 200000:
		_lab.pace_us = us
		_lab.pace_n = 0


## (labs) keep the walking coworker on its line each tick: [id, from, velocity, t0]
func _lab_pin(_dt: float) -> void:
	var mv: Array = _lab.get("zmove", [])
	if mv.is_empty() or not crowd.z.has(int(mv[0])):
		return
	var d: Dictionary = crowd.z[int(mv[0])]
	var k := clampf(float(_lab.t) - float(mv[3]), 0.0, 6.0)
	var at: Vector2 = (mv[1] as Vector2) + (mv[2] as Vector2) * k
	d.x = at.x
	d.z = at.y


func _lab_shot_clear() -> void:
	for tr in traps:
		tr.state = "ready"
		tr.t = 0.0
	_set_wet(false)
	for id in crowd.z.keys():
		crowd.kill(id, Vector2.ZERO, 0, "", true)
	_lab.erase("zmove")
	_lab.erase("zyaw")


func _lab_shot_send(_pid: int, p, s: Dictionary, si: int, what: String) -> void:
	_lab_shot_clear()
	s.slots = [_weapon("ROCKET LAUNCHER" if what.begins_with("roof") else "P9 PISTOL")]
	s.cur = 0
	s.cd = 0.0
	s.hp = 99
	var ids: Array = []
	if what.begins_with("roof"):
		var r: Array = ROOF[what]
		respawn(p, r[0])
		for at in r[2]:
			ids.append(crowd.spawn(Crowd.INTERN, {"kind": "stairs", "pos": at}, 9999.0, 0.0))
	else:
		var me := Vector3(-7.0, 1.0, -0.5)
		respawn(p, me)
		var zp := Vector2(me.x + 0.65, me.z) if what == "touch0" else Vector2(me.x + 6.0, me.z - 2.6)
		var id: int = crowd.spawn(Crowd.INTERN, {"kind": "stairs", "pos": zp}, 9999.0, 0.0)
		ids.append(id)
		var d: Dictionary = crowd.z[id]
		d.yaw = atan2(zp.x - me.x, zp.y - me.z)
		_lab.zyaw = float(d.yaw)
		if what.begins_with("mov"):   # (across the aisle at 2.4 m/s, a runner, from 2.6 m left to right: 0.5 m in the lag)
			_lab.zmove = [id, zp, Vector2(0.0, 2.4), float(_lab.t) + 0.6]
	_lab.zids = ids
	_lab.zid = ids[0]
	_lab.zsi = si
	_lab.aim_wait = 1.2
	_lab.sent = true
	_lab.st = float(_lab.t)
	_lab.rep = {}


func _lab_shot_fire(pid: int, what: String) -> void:
	_lab.shots0 = shot_log.size()
	blast_log.clear()
	last_shot = {}
	_lab.sent = true
	_lab.st = float(_lab.t)
	_lab.rep = {}
	var aim := "z:%d:0.7" % int(_lab.zid)   # (the client follows where IT draws him: a person aims at what they see)
	if what.begins_with("roof"):
		var t: Vector3 = ROOF[what][1]
		aim = "pt:%f,%f,%f" % [t.x, t.y, t.z]
	rpc_id(pid, "_lab_hc_go", int(_lab.zsi), aim, "", 0.1, "fire_ads" if what in ["mov1", "roof0", "roof1"] else "fire")


func _lab_shot_check(what: String, rep: Dictionary) -> void:
	var line := {"ads": rep.get("ads", false)}
	var bad := ""
	if what.begins_with("roof"):
		var hurt: Array = []
		for id in _lab.zids:
			var d: Dictionary = crowd.z.get(int(id), {})
			if d.is_empty() or float(d.hp) < float(d.max) or blast_log.has(int(id)):
				hurt.append(int(id))
		var end: Vector3 = last_shot.get("end", Vector3.INF)
		line["roof"] = bool(last_shot.get("roof", false))
		line["end"] = str(end.snapped(Vector3.ONE * 0.01)) if end.is_finite() else "?"
		line["hurt"] = hurt
		var home := end.is_finite() and (Floor.room_at(end.x, end.z) == Floor.CONFERENCE if what == "roof0" else end.z >= -7.02 and end.y > 2.7)
		if not hurt.is_empty():
			bad = "hurt behind the wall"
		elif not bool(line.roof) or not home:
			bad = "the shot didn't stop at the ceiling / upper wall of its own room"
	else:
		var got := ""
		for i in range(int(_lab.shots0), shot_log.size()):
			if int(shot_log[i][0]) == int(_lab.zid):
				got = str(shot_log[i][1])
				break
		line["got"] = got if got != "" else "MISS"
		var d: Dictionary = crowd.z.get(int(_lab.zid), {})
		if not d.is_empty():
			line["z"] = str(Vector3(d.x, d.y, d.z).snapped(Vector3.ONE * 0.01))
		line["lag"] = snappedf(_view_lag(int(_lab_human_pid())), 0.001)
		if got == "":
			line["shot"] = str(last_shot).left(400)
			bad = "missed"
	(_lab.res as Dictionary)[what] = line
	if bad != "":
		(_lab.fails as Array).append("%s: %s %s" % [what, bad, JSON.stringify(line)])
	_lab_shot_clear()


func _lab_human_pid() -> int:
	for k in game.players_by_peer:
		if int(k) != 1:
			return int(k)
	return 0


## (deadline_human_lag) The camera-trust rules, on the real client's body between its packets: a camera 5.5 m
## out, or behind the Conference Room's wall, blocks the shot (a coworker right in front is NOT hit: no bot aim
## to fall back on); input "o" that player.gd dropped blocks it too; no camera at all = a flat shot with no aim
## assist (a coworker 8.5 degrees off isn't snapped to); a camera where the rig puts it is trusted.
func _lab_trust(pid: int, p, _s: Dictionary) -> void:
	_lab_shot_clear()
	var out := {}
	var f: Array = _lab.fails
	var inp: Dictionary = (game.inputs.get(pid, {}) as Dictionary).duplicate()
	var keep_pos: Vector3 = p.global_position
	p.global_position = Vector3(-10.4, 1.0, -15.0)   # (Conference Room, 1.6 m from its west wall)
	var fwd := Vector3(1, 0, 0)
	p.aim_flat = fwd
	p.facing = fwd
	var pivot: Vector3 = p.global_position + Vector3.UP * 0.9
	var zid: int = crowd.spawn(Crowd.INTERN, {"kind": "stairs", "pos": Vector2(-6.4, -15.0)}, 9999.0, 0.0)
	var cases := [["near", pivot + Vector3(-1.2, 0.4, 0.7), true, 1], ["far", pivot + Vector3(-5.5, 0.4, 0.0), true, -1],
		["wall", pivot + Vector3(-2.6, 0.3, 0.0), true, -1], ["dropped", Vector3.ZERO, false, -1], ["none", Vector3.ZERO, false, 0]]
	for c in cases:
		_cam_ok.erase(pid)
		p.has_cam = bool(c[2])
		p.cam_o = c[1]
		var gi: Dictionary = inp.duplicate()
		gi.erase("o")
		if str(c[0]) == "dropped":
			gi["o"] = pivot + Vector3(0, 0, 30)   # (sent, but too far for player.gd: has_cam stays false)
		game.inputs[pid] = gi
		if bool(c[2]):
			p.aim = (Vector3(-6.4, 1.0, -15.0) - (c[1] as Vector3)).normalized()
		var st := _cam_state(p)
		var hp0: float = float(crowd.z[zid].hp)
		_shoot_line(p, 5.0, 0.0, 1, 0)
		var hit: bool = float(crowd.z[zid].hp) < hp0
		out[c[0]] = {"state": st, "hit": hit}
		if st != int(c[3]):
			f.append("trust %s: camera state %d, want %d" % [c[0], st, int(c[3])])
		if st < 0 and hit:
			f.append("trust %s: a blocked camera still hit (the bot path?)" % c[0])
		if str(c[0]) == "near" and not hit:
			f.append("trust near: a trusted camera's shot missed the coworker in front")
	# no camera: a person gets no aim assist (a coworker 8.5 degrees off the flat aim stays unhit); the same
	# shot from a bot's body snaps to him
	crowd.kill(zid, Vector2.ZERO, 0, "", true)
	var off := Vector2(5.0 * cos(deg_to_rad(8.5)), 5.0 * sin(deg_to_rad(8.5)))
	var z2: int = crowd.spawn(Crowd.INTERN, {"kind": "stairs", "pos": Vector2(-10.4 + off.x, -15.0 + off.y)}, 9999.0, 0.0)
	_cam_ok.erase(pid)
	p.has_cam = false
	var gi2: Dictionary = inp.duplicate()
	gi2.erase("o")
	game.inputs[pid] = gi2
	var hp1: float = float(crowd.z[z2].hp)
	var dir := _aim(p, _muzzle(p), 10.0 if _is_bot(pid) else 0.0)
	_shoot_line(p, 5.0, 0.0, 1, 0)
	out["assist"] = {"snapped": absf(dir.angle_to(Vector2(1, 0))) > 0.01, "hit": float(crowd.z[z2].hp) < hp1}
	if bool(out.assist.snapped) or bool(out.assist.hit):
		f.append("trust: a person with no camera got aim assist %s" % str(out.assist))
	var bot_dir := _aim(p, _muzzle(p), 10.0)
	out["bot_snaps"] = absf(bot_dir.angle_to(Vector2(1, 0))) > 0.01
	if not bool(out.bot_snaps):
		f.append("trust: the bots' 10 degree assist didn't snap either (bad setup)")
	crowd.kill(z2, Vector2.ZERO, 0, "", true)
	game.inputs[pid] = inp
	_cam_ok.erase(pid)
	p.global_position = keep_pos
	(_lab.res as Dictionary)["trust"] = out


func _lab_aim_send(pid: int, p, s: Dictionary, si: int, ci: int) -> void:
	var c: Array = AIM_CASES[ci]
	for tr in traps:   # (the trap step left the DECON SHOWERS running in the Farm: they shove coworkers about)
		tr.state = "ready"
		tr.t = 0.0
	_set_wet(false)
	for id in crowd.z.keys():
		crowd.kill(id, Vector2.ZERO, 0, "", true)
	s.slots = [_weapon("P9 PISTOL")]
	s.cur = 0
	s.cd = 0.0
	s.hp = 99
	var me := Vector3(-7.0, 1.0, -0.5)
	respawn(p, me)
	var zp := Vector2(me.x + float(c[1]), me.z + float(c[2]))
	var id: int = crowd.spawn(int(c[0]), {"kind": "stairs", "pos": zp}, 9999.0, 0.0)
	var d: Dictionary = crowd.z[id]
	if int(c[0]) == Crowd.CEO:
		d.boss = {"stomp": 999.0, "throw": 999.0, "call": 999.0}   # (stands still for the shot)
	d.yaw = atan2(zp.x - me.x, zp.y - me.z)   # (facing the shooter: -sin/-cos of yaw points back at him)
	_lab.zyaw = float(d.yaw)   # (held every tick: he'd turn to whoever's nearest)
	var sc: float = float(Crowd.KINDS[int(c[0])][2])
	_lab.zid = id
	_lab.zcase = c
	_lab.zsi = si
	_lab.aim_wait = 1.2   # (let him turn to face the shooter first: the head sits ahead of his feet)
	_lab.sent = true
	_lab.st = float(_lab.t)
	_lab.rep = {}


func _lab_aim_fire(pid: int) -> void:
	var c: Array = _lab.zcase
	var d: Dictionary = crowd.z.get(int(_lab.zid), {})
	if d.is_empty():
		return
	var sc: float = float(Crowd.KINDS[int(c[0])][2])
	var tgt := _head_pos(d) if str(c[3]) == "head" else Vector3(d.x, 0.7 * sc, d.z)
	var si := int(_lab.zsi)
	_lab.shots0 = shot_log.size()
	_lab.heads0 = int(stats.get("heads", 0))
	_lab.sent = true
	_lab.st = float(_lab.t)
	_lab.rep = {}
	rpc_id(pid, "_lab_hc_go", si, "pt:%f,%f,%f" % [tgt.x, tgt.y, tgt.z], "", 0.1, "fire_ads" if bool(c[4]) else "fire")


func _lab_aim_check(what: String, rep: Dictionary) -> void:
	var c: Array = AIM_CASES[int(what.substr(3))]
	var got := ""
	for i in range(int(_lab.shots0), shot_log.size()):
		if int(shot_log[i][0]) == int(_lab.zid):
			got = str(shot_log[i][1])
			break
	var d: Dictionary = crowd.z.get(int(_lab.zid), {})
	var line := {"want": c[3], "got": got if got != "" else "MISS", "ads": rep.get("ads", false), "k": c[0], "m": c[1]}
	if got == "":
		line["shot"] = str(last_shot)
		if not d.is_empty():
			line["z"] = str(Vector3(d.x, d.y, d.z))
			line["head"] = str(_head_pos(d))
	if not d.is_empty():
		line["yaw"] = snappedf(float(d.yaw), 0.01)
	(_lab.res as Dictionary)[what] = line
	if got != str(c[3]) or bool(rep.get("ads", false)) != bool(c[4]):
		(_lab.fails as Array).append("%s: %s" % [what, JSON.stringify(line)])
	if got == "head" and int(stats.get("heads", 0)) <= int(_lab.heads0) and int(c[0]) != Crowd.CEO:
		(_lab.fails as Array).append("%s: a head hit that didn't count as a headshot" % what)


func _lab_next() -> void:
	_lab.si = int(_lab.si) + 1
	_lab.sent = false
	_lab.wait = 0.3


func _lab_human_snap(pid: int) -> Dictionary:
	var s: Dictionary = pl.get(pid, {})
	return {"cash": int(s.get("$", 0))}


func _lab_human_end() -> void:
	if int(_lab.kid) > 0:
		OS.kill(int(_lab.kid))
	var f: Array = _lab.fails
	var lp := str(_lab.get("log", ""))
	if lp != "":
		var fa := FileAccess.open(lp, FileAccess.READ)
		if fa != null and fa.get_as_text().count("SCRIPT ERROR") > 0:
			f.append("client script errors (%s)" % lp.get_file())
	lab_m["steps"] = _lab.res
	lab_m["result"] = "ok" if f.is_empty() else "FAIL"
	if not f.is_empty():
		lab_m["problems"] = f.slice(0, 14)
	lab_report()


@rpc("any_peer", "call_remote", "reliable")
func _lab_hc_rep(si: int, v: Dictionary) -> void:
	if Net.lab in ["deadline_human", "deadline_human_lag"] and multiplayer.is_server() and int(_lab.si) == si:
		_lab.rep = v
		_lab.rep_t = float(_lab.t)


## Client (--lab=deadline_human_client): aim the camera like a person and click.
var _hc := {}


@rpc("authority", "call_remote", "reliable")
func _lab_hc_go(si: int, aim: String, key: String, hold: float, how: String) -> void:
	_hc = {"si": si, "aim": aim, "key": key, "t": 0.0, "hold": hold, "down": false, "hover": "", "how": how}


func _hc_target() -> Vector3:
	var spot := int((_cl.get("bx", [0]) as Array)[0])
	var bs: Array = Floor.BOX_SPOTS[spot]
	if str(_hc.aim).begins_with("pt:"):
		var v := str(_hc.aim).substr(3).split(",")
		return Vector3(float(v[0]), float(v[1]), float(v[2]))
	if str(_hc.aim).begins_with("z:"):   # (a coworker where this client draws him, this high over his feet)
		var zp: Vector3 = crowd.lab_drawn(int(str(_hc.aim).get_slice(":", 1)))
		if zp.is_finite():
			return zp + Vector3.UP * float(str(_hc.aim).get_slice(":", 2))
		return Vector3(0, 1, 0)
	match str(_hc.aim):
		"box_gun":   # the offered gun floating over the crate (what a person points at)
			return Vector3(bs[1], 1.55, bs[2])
		"box_crate":   # the crate's side, nowhere near its OPEN button
			return Vector3(bs[1] + 0.3, 0.7, bs[2] + 0.2)
		"copier_gun":   # the upgraded gun over the Augmentor's tray
			return Vector3(Floor.COPIER.x, 1.25, -14.75)
		"copier_end_r", "copier_end_l":   # the near end of its front (aimed at from beside the machine)
			return Vector3(Floor.COPIER.x + (1.0 if str(_hc.aim) == "copier_end_r" else -1.0), 1.6, -14.8)
		"window":
			var g := Floor.window_geo(0)
			return Vector3((g[0] as Vector2).x, 1.2, (g[0] as Vector2).y)
	return _wbtn.pos_of(str(_hc.key))


func _hc_tick(dt: float) -> void:
	if _hc.is_empty() or game.rig == null or _hc.has("up"):
		return
	_hc.t = float(_hc.t) + dt
	var rig = game.rig
	var cam := get_viewport().get_camera_3d()
	if cam == null:
		return
	# turn the view toward the target (yaw / pitch from where the camera is now; it settles in a few frames)
	var d := _hc_target() - cam.global_position
	if d.length() > 0.01:
		d = d.normalized()
		rig.yaw = atan2(-d.x, -d.z)
		rig.pitch = clampf(rad_to_deg(asin(clampf(d.y, -1.0, 1.0))), rig.PITCH_MIN, rig.PITCH_MAX)
	var t := float(_hc.t)
	var e_key := str(_hc.get("how", "lmb")) == "e"
	if str(_hc.how) == "fire_ads" and not _hc.has("rmb"):
		_hc.rmb = true
		_lab_mouse(MOUSE_BUTTON_RIGHT, true)   # (aim down sights from the start: the view zooms, then settles)
	if t >= 1.2 and not bool(_hc.down):
		_hc.down = true
		_hc.hover = str(_wbtn.hover)
		var mb = game.players_by_peer.get(_my_id())
		_hc.where = "cam %s me %s" % [str(cam.global_position.snapped(Vector3.ONE * 0.01)), str(mb.global_position.snapped(Vector3.ONE * 0.01)) if mb != null else "?"]
		if e_key:
			_lab_key(KEY_E, true)
		else:
			_lab_mouse(MOUSE_BUTTON_LEFT, true)
	if bool(_hc.down) and t >= 1.2 + float(_hc.hold):
		_hc.up = true
		if e_key:
			_lab_key(KEY_E, false)
		else:
			_lab_mouse(MOUSE_BUTTON_LEFT, false)
		var ads := _cl_ads
		if _hc.has("rmb"):
			_lab_mouse(MOUSE_BUTTON_RIGHT, false)
		rpc_id(1, "_lab_hc_rep", int(_hc.si), {"hover": str(_hc.hover), "focus": get_window().has_focus(), "ads": ads, "where": str(_hc.get("where", ""))})
