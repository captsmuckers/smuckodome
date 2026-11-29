extends "res://scripts/modes/mode.gd"
## LUNCH WARS (Teams, the long "main event", 15-20 min). Inspired by tech-war custom maps.
##
## Each player owns one TOY BOX (a factory). It spawns toys that march down two lanes (the wide MAIN
## ROAD and the narrow BACK ALLEY) and fight the other team's toys, kids and towers. Toys open the
## enemy clubhouse walls; only a kid can steal the LUNCH BOX inside and carry it to their own PICNIC
## BLANKET (in front of their own clubhouse). No steal by the bell: the clubhouse with more walls standing wins.
##
## Everything is a pad + interact (no build menus, very little precise placing):
##   TOY STORE pads (pick your tree; later RE-TOOL to another for $15 a tier, keeping the tier), UPGRADE / SEND pads on your factory plot, TOWER plots,
##   REINFORCE / WHISTLE / BELL / SPLIT THE POT / TOY ARMOR / VITAMINS / MERCS pads (team pot). Broken walls
##   fall off; carry one back to any gap in your clubhouse and it snaps in by itself.
## Money: allowance every 10 s, 70% to your wallet, 30% to the team pot. Sends cost money now and
## raise your allowance for the rest of the match. Broken toys and knocked-out kids drop batteries.
## Bots fill every empty slot (real player bodies with fake inputs, peer ids < 0). They are weaker,
## build slowly and wander the lanes; every minute or so a team's bots PUSH a lane together, break walls
## (slaps, belly flops, shoulder bashes) and try to steal the lunch through a gap. A joining player takes
## over a bot's slot.

const MATCH_TIME := 1200.0
const PICK_TIME := 40.0
const RECESS_LEFT := 240.0       # sudden recess for the last 4 minutes
const SUPER_LEFT := 720.0        # super weapons unlock 8 minutes in
const TICK := 10.0               # allowance period
const TEAM_ALLOWANCE := 36.0     # per tick, split between a team's players (same total at 3v3 and 6v6)
const PERSONAL := 0.7             # was 0.6: playtest wallets were always broke while the pot sat over $1k
const BOT_ALLOWANCE := 0.7
const SUPPLY_CAP := 80               # per team (was 30; playtest: "at least doubled"). Sends may go SEND_OVER past it.
const SEND_OVER := 20
const UP_COST := [0, 60, 110, 200]          # [tier] -> price of the next tier
const SEND_COST := [0, 25, 35, 50, 70]      # [tier]
const SEND_BONUS := 2.0                     # allowance per tick, forever
const SWITCH_COST := 15                     # per tier: RE-TOOL your toy box to another tree (free while picking)
const SWITCH_CD := 20.0
const WAVE_T := [0.0, 12.0, 14.0, 16.0, 18.0]
const TOWER_COST := {"dart": 50, "sprinkler": 60}
const REINFORCE_COST := [70, 120, 180]
const SUPER_COST := {"whistle": 100, "bell": 120}
const SUPER_CD := 90.0
# More things the team pot buys (anyone presses the pad; it comes out of the pot).
const SPLIT_SHARE := 0.5            # SPLIT THE POT: half the pot, shared out evenly to every teammate's wallet
const SPLIT_MIN := 60
const SPLIT_CD := 45.0
const ARMOR_COST := [120, 200, 320] # TOY ARMOR: +20% HP for every toy your team makes from now on, per level
const ARMOR_HP := 0.2
const VITAMIN_COST := [100, 180, 280]   # KID VITAMINS: +25 max HP for your team's kids (bots +15), per level
const VITAMIN_HP := 25.0
const MERC_COST := 150              # HIRE MERCS: a squad of tier-3 toys from a random tree marches out
const MERC_N := 4
const MERC_CD := 60.0
const MERC_AT := 180.0              # unlocks 3 minutes in
const KID_HP := 100.0
const BOT_HP := 60.0
const NAP := 5.0
const NAP_LATE := 8.0
const PIECE_HP := 200.0
const TOWER_HP := 450.0
const LUNCH_BACK := 10.0
const LUNCH_BACK_LATE := 20.0

# ------------------------------------------------------------------ layout (ax = distance from the middle line)
const HOME := Vector2(45, 0)         # clubhouse centre / lunch pedestal
const CLUB := 3.0                    # clubhouse half size
const TABLE := Vector2(39, 5.5)      # picnic table: bring their lunch here
const NAP_TENT := Vector2(50, 12)
const PLOTS := [Vector2(35, 11), Vector2(39.5, 11), Vector2(44, 11), Vector2(35, -10.5), Vector2(39.5, -10.5), Vector2(44, -10.5)]
const STORE := [Vector2(51.5, -6.0), Vector2(51.5, -2.0), Vector2(51.5, 2.0), Vector2(51.5, 6.0)]
## The back-alley dart plot sits 1.45 m from both the hedge (x 30.3) and its factory (x 34.1): at x 31.5 it left a
## 0.75 m slot that a kid (0.76 m wide) got stuck in (playtest 2026-11-28).
const TOWER_PLOTS := [[Vector2(31.5, 4.5), "dart"], [Vector2(31.5, -4.5), "sprinkler"], [Vector2(32.2, -12.0), "dart"], [Vector2(38.5, -1.5), "sprinkler"]]
const PAD_REINFORCE := Vector2(49.5, -9.5)
const PAD_WHISTLE := Vector2(49.5, -13.0)
const PAD_BELL := Vector2(49.5, -16.5)
const PAD_SPLIT := Vector2(53.0, -9.5)
const PAD_ARMOR := Vector2(53.0, -13.0)
const PAD_VITAMIN := Vector2(53.0, -16.5)
const PAD_MERC := Vector2(46.5, -16.5)
const SHOP := Vector2(48.0, 7.0)          # the SNACK SHACK (combat items)
const PAD_R := 0.9
const ROAD_Z := 6.0
const ALLEY_Z := -16.25
const POOL := Vector2(0, -10.5)
const POOL_R := 2.3
const SANDBOX := Vector2(4.0, 5.0)    # half size, centred on the middle of the road

# ------------------------------------------------------------------ toys
const TREES := ["BLOCKS", "PLUSHIES", "SCIENCE KIT", "ARTS & CRAFTS"]
const TREE_BLURB := ["sturdy, smash buildings", "cheap bouncy swarms", "robots and rockets", "fliers and glue"]
const TREE_COLORS := [Color(0.98, 0.78, 0.2), Color(1.0, 0.6, 0.82), Color(0.4, 0.9, 0.62), Color(0.62, 0.78, 1.0)]
const UNITS := [
	[
		{"name": "Brick Buddy", "hp": 60, "dmg": 8, "atk": "bonk", "arm": "hard", "spd": 2.2, "rng": 1.2, "cd": 1.0, "mass": 14, "size": Vector3(0.6, 0.6, 0.6), "sup": 1},
		{"name": "Brick Lobber", "hp": 70, "dmg": 9, "atk": "smash", "arm": "hard", "spd": 2.0, "rng": 6.0, "cd": 2.0, "mass": 16, "size": Vector3(0.65, 0.8, 0.65), "sup": 2, "ranged": true},
		{"name": "Brick Tank", "hp": 230, "dmg": 16, "atk": "smash", "arm": "hard", "spd": 1.5, "rng": 1.4, "cd": 1.4, "mass": 40, "size": Vector3(1.0, 0.8, 1.2), "sup": 3},
		{"name": "BRICK GOLEM", "hp": 700, "dmg": 40, "atk": "smash", "arm": "hard", "spd": 1.4, "rng": 1.8, "cd": 1.6, "mass": 80, "size": Vector3(1.3, 2.0, 1.3), "sup": 6, "boss": true},
	],
	[
		{"name": "Fluff Pup", "hp": 30, "dmg": 5, "atk": "bonk", "arm": "soft", "spd": 3.0, "rng": 1.0, "cd": 0.7, "mass": 6, "size": Vector3(0.5, 0.5, 0.5), "sup": 1, "n": 2, "small": true},
		{"name": "Bouncy Bunny", "hp": 70, "dmg": 9, "atk": "bonk", "arm": "soft", "spd": 2.8, "rng": 1.1, "cd": 0.9, "mass": 9, "size": Vector3(0.6, 0.7, 0.6), "sup": 2, "hop": true},
		{"name": "Healing Teddy", "hp": 130, "dmg": 4, "atk": "bonk", "arm": "soft", "spd": 2.0, "rng": 1.2, "cd": 1.0, "mass": 16, "size": Vector3(0.8, 0.9, 0.8), "sup": 3, "heal": 7.0},
		{"name": "MEGA TEDDY", "hp": 900, "dmg": 25, "atk": "bonk", "arm": "soft", "spd": 1.5, "rng": 1.9, "cd": 1.4, "mass": 70, "size": Vector3(1.6, 1.9, 1.6), "sup": 6, "boss": true, "hug": true},
	],
	[
		{"name": "Wind-up Robot", "hp": 55, "dmg": 9, "atk": "bonk", "arm": "elec", "spd": 2.2, "rng": 1.2, "cd": 0.9, "mass": 12, "size": Vector3(0.55, 0.75, 0.5), "sup": 1, "small": true},
		{"name": "Soda Rocket", "hp": 45, "dmg": 45, "atk": "smash", "arm": "hard", "spd": 3.2, "rng": 7.0, "cd": 1.0, "mass": 8, "size": Vector3(0.4, 0.9, 0.4), "sup": 2, "ranged": true, "once": true},
		{"name": "Magnet Tank", "hp": 210, "dmg": 12, "atk": "bonk", "arm": "elec", "spd": 1.6, "rng": 1.4, "cd": 1.2, "mass": 40, "size": Vector3(1.0, 0.7, 1.1), "sup": 3, "magnet": true},
		{"name": "MECHA-DINO", "hp": 750, "dmg": 30, "atk": "smash", "arm": "elec", "spd": 1.5, "rng": 2.0, "cd": 1.8, "mass": 80, "size": Vector3(1.2, 1.8, 2.0), "sup": 6, "boss": true, "stomp": true},
	],
	[
		{"name": "Paper Plane", "hp": 28, "dmg": 6, "atk": "pop", "arm": "fly", "spd": 4.0, "rng": 1.2, "cd": 0.8, "mass": 3, "size": Vector3(0.5, 0.25, 0.7), "sup": 1, "fly": 1.3, "small": true},
		{"name": "Glue Gunner", "hp": 80, "dmg": 7, "atk": "squirt", "arm": "soft", "spd": 2.2, "rng": 5.0, "cd": 1.5, "mass": 12, "size": Vector3(0.6, 0.8, 0.6), "sup": 2, "ranged": true, "glue": true},
		{"name": "Paper Crane", "hp": 40, "dmg": 8, "atk": "pop", "arm": "fly", "spd": 3.4, "rng": 1.5, "cd": 0.9, "mass": 3, "size": Vector3(0.5, 0.3, 0.6), "sup": 1, "n": 3, "fly": 2.4},
		{"name": "ORIGAMI DRAGON", "hp": 600, "dmg": 30, "atk": "smash", "arm": "fly", "spd": 1.8, "rng": 4.0, "cd": 1.8, "mass": 40, "size": Vector3(1.4, 0.8, 2.2), "sup": 6, "boss": true, "fly": 3.2, "ranged": true},
	],
]
## Damage multiplier: attack type -> armour type. "bldg" = walls and towers, "kid" = players.
const MULT := {
	"bonk": {"hard": 1.4, "soft": 1.0, "elec": 1.0, "fly": 0.25, "bldg": 0.5, "kid": 1.0},
	"squirt": {"hard": 0.6, "soft": 1.5, "elec": 1.8, "fly": 1.0, "bldg": 0.3, "kid": 0.8},
	"pop": {"hard": 0.5, "soft": 1.0, "elec": 0.8, "fly": 2.0, "bldg": 0.3, "kid": 0.8},
	"smash": {"hard": 0.7, "soft": 0.6, "elec": 0.7, "fly": 0.4, "bldg": 2.0, "kid": 0.8},
	"slap": {"hard": 0.8, "soft": 1.2, "elec": 1.0, "fly": 1.2, "bldg": 0.4, "kid": 1.0},
}
const HP_TEXT := ["", "[####-]", "[###--]", "[##---]", "[#----]"]
const BOT_NAMES := ["Timmy", "Ava", "Bobby", "Zoe", "Max", "Lily", "Gus", "Ruby", "Ollie", "Mia", "Finn", "Ivy"]
const SAD_ADJ := ["a soggy", "a squashed", "a lukewarm", "a suspicious", "a crustless", "a slightly licked", "a damp", "a very sad"]
const SAD_FOOD := ["tuna sandwich", "PB&J", "banana", "juice box", "cheese stick", "pudding cup", "fish-stick wrap", "egg salad sandwich"]
const SAD_DETAIL := ["and a damp napkin", "that has seen things", "and three cold fries", "and a note from Mom", "crushed flat",
	"and a yogurt that exploded in transit", "with the crusts cut off wrong", "and half a carrot"]

# ------------------------------------------------------------------ server state
static var next_team_size := 0        # set by the lobby before loading (0 = default / command line)
var team_size := 3
var slots: Array = [[], []]           # per team: {pid, bot, name, tree, tier, funded, wallet, bonus, plot, fac, wave_t, waves}
var pot := [0.0, 0.0]
var pieces: Array = [[], []]          # per team: {pos, size, eid, hp, max, on}
var piece_of := {}                    # eid -> [team, index]
var lunch: Array = [null, null]
var lunch_state := [0, 0]             # 0 home, 1 carried by the enemy, 2 dropped
var lunch_drop_t := [0.0, 0.0]
var lunch_carriers: Array = [[], []]
var toys := {}                        # eid -> toy dict
var supply := [0, 0]
var towers: Array = [[null, null, null, null], [null, null, null, null]]   # per plot: {eid, kind, hp, max, cd}
var batteries := {}                   # eid -> $ value
var kid_hp := {}
var kid_hurt := {}                    # pid -> clock of the last hit
var reinforce := [0, 0]
const LunchCombat = preload("res://scripts/modes/lunch_combat.gd")
var combat = null                     # server: levels, energy, abilities, items (lunch_combat.gd)
var nap_until := {}                   # pid -> clock when the nap ends
var team_kos := [0, 0]
var armor := [0, 0]
var vitamins := [0, 0]
var split_at := [0.0, 0.0]            # cooldowns: usable again at this clock
var merc_at := [MERC_AT, MERC_AT]
var super_cd: Array = [{"whistle": 0.0, "bell": 0.0}, {"whistle": 0.0, "bell": 0.0}]
var frozen_until := [0.0, 0.0]        # this team's toys are frozen until...
var bell_until := [0.0, 0.0]          # this team's toys charge until...
var _clock := 0.0
var _tick_t := TICK
var _winner := -1
var _win_by := 0
var _win_text := ""
var _bot_seq := 0
var _prev_b := {}
var _prev_cd := {}
var _cs := {}                          # client state (also used by the host's own prompt)
var _cs_t := 0.0
var _recess := false
var _supers_on := false
var _banner := ""
var _banner_t := 0.0
var _tie_pieces := [0, 0]
var _peak_toys := [0, 0]
var _push: Array = [{}, {}]            # per team: the bots' group push (see _push_tick)
var steal_tries := [0, 0]              # per team: times it picked up the other lunch (labs)

# results / awards (peer -> count)
var thief_pid := 0
var returns := {}
var chipped := {}
var repairs := {}
var bot_kos := {}
var drops := {}
var toy_kills := {}
var kid_kos := {}
var spent := {}
var walls_torn := [0, 0]
var toys_made := [0, 0]
var toys_broken := [0, 0]


func _init() -> void:
	title = "LUNCH WARS"
	blurb = "Toy factories, two lanes, one lunch box. Pick a toy box, upgrade it, send armies,\nthen steal their LUNCH and carry it to your PICNIC TABLE."
	time_left = MATCH_TIME
	kill_y = -6.0
	cam_dist = 12.0
	cam_pitch = -34.0
	cam_offset = Vector3(0, 30, 24)
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--team-size="):
			team_size = clampi(int(a.substr(12)), 1, 6)
	if next_team_size > 0:
		team_size = clampi(next_team_size, 1, 6)
	if Net.lab == "lunch_6v6":
		team_size = 6


# ------------------------------------------------------------------ geometry (same on every peer)

## RED (team 0) lives on -x and attacks toward +x.
func _f(t: int) -> float:
	return 1.0 if t == 0 else -1.0


func _at(t: int, v: Vector2, y := 0.0) -> Vector3:
	return Vector3(-_f(t) * v.x, y, v.y)


func _near2(a: Vector3, b: Vector3, r: float) -> bool:
	return Vector2(a.x - b.x, a.z - b.z).length_squared() < r * r


func _on(p, t: int, v: Vector2, r := PAD_R) -> bool:
	var pos: Vector3 = p.global_position
	return _near2(pos, _at(t, v), r) and pos.y < 2.5


## Which half a point is in: 0 = RED's side, 1 = BLUE's.
func _side(pos: Vector3) -> int:
	return 0 if pos.x < 0.0 else 1


func _in_yard(pos: Vector3, t: int) -> bool:
	return _side(pos) == t and absf(pos.x) > 30.0


func _upgrade_pad(t: int, i: int) -> Vector2:
	var pl: Vector2 = PLOTS[i]
	return pl + Vector2(-1.15, -2.3 * signf(pl.y))


func _send_pad(t: int, i: int) -> Vector2:
	var pl: Vector2 = PLOTS[i]
	return pl + Vector2(1.15, -2.3 * signf(pl.y))


func _slot_pos(t: int, i: int) -> Vector3:
	return pieces[t][i].pos


## Clubhouse wall slots: 3 per side. Front faces the road (the middle one is the door).
func _wall_layout() -> Array:
	var out: Array = []
	var fx := HOME.x - CLUB
	var bx := HOME.x + CLUB
	for z in [-2.0, 0.0, 2.0]:
		out.append([Vector2(fx, z), Vector3(0.3, 2.2, 2.0), z == 0.0])
	for z in [-2.0, 0.0, 2.0]:
		out.append([Vector2(bx, z), Vector3(0.3, 2.2, 2.0), false])
	for x in [HOME.x - 2.0, HOME.x, HOME.x + 2.0]:
		out.append([Vector2(x, CLUB), Vector3(2.0, 2.2, 0.3), false])
		out.append([Vector2(x, -CLUB), Vector3(2.0, 2.2, 0.3), false])
	return out


func _lane_pts(t: int, lane: int, off: float) -> Array:
	var e := 1 - t
	if lane == 0:
		return [_at(t, Vector2(33, off * 0.5)), Vector3(0, 0, off), _at(e, Vector2(33, off * 0.5)), _at(e, Vector2(HOME.x - CLUB - 1.5, off * 0.4))]
	return [_at(t, Vector2(33, ALLEY_Z + off * 0.3)), _at(e, Vector2(33, ALLEY_Z + off * 0.3)), _at(e, Vector2(40, -7)), _at(e, Vector2(HOME.x, -CLUB - 1.3))]


func spawn_point(pid: int, idx: int) -> Vector3:
	var t: int = teams.get(pid, idx % 2)
	return _at(t, NAP_TENT + Vector2((idx % 3) * 1.3 - 1.3, (idx / 3 % 3) * 1.1 - 1.1), 1.2)


const LunchUI = preload("res://scripts/modes/lunch_ui.gd")
var ui = null     # client presentation (HUD panels, floating HP bars, live stand text); null on a dedicated server


func build_static() -> void:
	if not Net.dedicated and ui == null:
		ui = LunchUI.new()
		ui.name = "LunchUI"
		add_child(ui)
		ui.setup(self)
	Build.box(self, Vector3(112, 1, 38), Vector3(0, -0.5, -3), GRASS)
	# Main road (asphalt) and the back alley (gravel).
	Build.box(self, Vector3(62, 0.02, ROAD_Z * 2), Vector3(0, 0.01, 0), ASPHALT, Vector3.ZERO, false)
	Build.box(self, Vector3(62, 0.02, 4.5), Vector3(0, 0.01, ALLEY_Z), Color(0.5, 0.47, 0.42), Vector3.ZERO, false)
	for i in 15:
		Build.box(self, Vector3(1.6, 0.03, 0.15), Vector3(-28 + i * 4.0, 0.02, 0), Color(0.95, 0.85, 0.3), Vector3.ZERO, false)
	var hedge := Color(0.2, 0.45, 0.18)
	var hh := 1.7
	# Hedges between the lanes (the alley has its own fences).
	Build.box(self, Vector3(60, hh, 0.6), Vector3(0, hh * 0.5, ROAD_Z + 1.0), hedge)
	for s in [-1.0, 1.0]:
		Build.box(self, Vector3(24, hh, 0.6), Vector3(s * 18.0, hh * 0.5, -ROAD_Z - 1.0), hedge)
		Build.box(self, Vector3(0.6, hh, 7.0), Vector3(s * 6.0, hh * 0.5, -10.5), hedge)       # playground sides
		Build.box(self, Vector3(28.5, hh, 0.6), Vector3(s * 15.75, hh * 0.5, -14.0), hedge)   # alley north (gap in the middle)
		Build.box(self, Vector3(0.6, hh, 7.0), Vector3(s * 30.0, hh * 0.5, -10.5), hedge)     # closes the block between road and alley
		Build.box(self, Vector3(0.6, hh, 8.0), Vector3(s * 30.0, hh * 0.5, 11.0), hedge)      # north of the road
		Build.box(self, Vector3(0.6, hh, 2.5), Vector3(s * 30.0, hh * 0.5, -19.75), hedge)    # south of the alley
	Build.fence_wall(self, Vector3(60, 1.4, 0.2), Vector3(0, 0.7, ALLEY_Z - 2.25), Color(0.6, 0.5, 0.4))
	# Outer fences.
	Build.fence_wall(self, Vector3(110, 1.4, 0.2), Vector3(0, 0.7, 15.0))
	Build.fence_wall(self, Vector3(110, 1.4, 0.2), Vector3(0, 0.7, -21.0))
	Build.fence_wall(self, Vector3(0.2, 1.4, 36), Vector3(-55, 0.7, -3))
	Build.fence_wall(self, Vector3(0.2, 1.4, 36), Vector3(55, 0.7, -3))
	# Stuff in the blocked-off squares (visual only).
	for s in [-1.0, 1.0]:
		for i in 3:
			Build.model(self, "nature/tree_oak", Vector3(s * (11.0 + i * 7.0), 0, 11.0), Vector3(0, 5, 0), i * 70.0)
			Build.model(self, "nature/tree_default", Vector3(s * (12.0 + i * 6.5), 0, -10.5), Vector3(0, 4, 0), i * 50.0)
	# The playground: sandbox on the road, kiddie pool in the pocket between the road and the alley.
	Build.box(self, Vector3(SANDBOX.x * 2, 0.04, SANDBOX.y * 2), Vector3(0, 0.02, 0), Color(0.93, 0.83, 0.55), Vector3.ZERO, false)
	Build.paint(self, "SANDBOX (slow)", Vector3(0, 0.04, 3.2), 64, Color(0.6, 0.5, 0.3))
	Build.cyl(self, POOL_R, 0.3, Vector3(POOL.x, 0.15, POOL.y), Color(0.3, 0.65, 0.95), Vector3.ZERO, false)
	Build.hint(self, "KIDDIE POOL\n(soaks toys, shorts robots)", Vector3(POOL.x, 1.6, POOL.y), 30, Color(0.7, 0.9, 1.0))
	Build.paint(self, "MAIN ROAD", Vector3(-15, 0.02, 0), 120, Color(1, 1, 1, 0.7), -90.0)
	Build.paint(self, "MAIN ROAD", Vector3(15, 0.02, 0), 120, Color(1, 1, 1, 0.7), 90.0)
	Build.paint(self, "BACK ALLEY", Vector3(-12, 0.02, ALLEY_Z), 90, Color(0.95, 0.9, 0.75, 0.8), -90.0)
	Build.paint(self, "BACK ALLEY", Vector3(12, 0.02, ALLEY_Z), 90, Color(0.95, 0.9, 0.75, 0.8), 90.0)
	var gold := Color(1, 0.9, 0.4)
	for t in 2:
		var col: Color = TEAM_COLORS[t]
		var tn: String = TEAM_NAMES[t]
		# Yard ground tint.
		Build.box(self, Vector3(24, 0.02, 34), _at(t, Vector2(43, -3), 0.012), col.lerp(GRASS, 0.82), Vector3.ZERO, false)
		Build.banner(self, tn + " CLUBHOUSE", _at(t, HOME + Vector2(-CLUB - 1.2, -CLUB - 1.8)), col, 90.0 if t == 0 else -90.0, 64)
		# Lunch pedestal inside the clubhouse, and the floor.
		Build.box(self, Vector3(CLUB * 2, 0.04, CLUB * 2), _at(t, HOME, 0.02), WOOD.lightened(0.2), Vector3.ZERO, false)
		Build.cyl(self, 0.45, 0.8, _at(t, HOME, 0.4), WHITE)
		# Picnic blanket: where you bring THEIR lunch. Flat (walk right onto it), checkered in team colours.
		var tp := _at(t, TABLE)
		for ix in 4:
			for iz in 4:
				var chk: Color = col if (ix + iz) % 2 == 0 else WHITE
				Build.box(self, Vector3(0.9, 0.03, 0.9), tp + Vector3(-1.35 + ix * 0.9, 0.02, -1.35 + iz * 0.9), chk, Vector3.ZERO, false)
		Build.model(self, "food/pie", tp + Vector3(0.9, 0.03, 0.9), Vector3(0.5, 0, 0))
		Build.model(self, "food/soda-can", tp + Vector3(-1.0, 0.03, 1.0), Vector3(0, 0.25, 0))
		Build.board(self, "PICNIC BLANKET\nbring THEIR lunch here!", tp + Vector3(0, 0, 2.5), 180.0, 40, Build.SIGN_INK, col.lerp(WHITE, 0.6), 1.0)
		# Factory plots with their two pads.
		for i in PLOTS.size():
			var pl := _at(t, PLOTS[i])
			Build.box(self, Vector3(3.0, 0.03, 3.0), pl + Vector3(0, 0.015, 0), Color(0.45, 0.32, 0.2), Vector3.ZERO, false)
			var away := Vector2(0, -1.2 * signf(PLOTS[i].y))     # stands sit on the road side of the pads
			_stand("%d:up:%d" % [t, i], t, _upgrade_pad(t, i), away, C_UP, "UPGRADE", "up", -1, true, 32)
			_stand("%d:send:%d" % [t, i], t, _send_pad(t, i), away, C_SEND, "SEND", "send", -1, true, 32)
		# Toy store (pick your toy box).
		Build.board(self, "TOY STORE\npick / switch your toy box", _at(t, Vector2(54.6, 0)), 90.0 if t == 0 else -90.0, 48, Build.SIGN_INK, gold.lerp(WHITE, 0.4), 1.3)
		for i in 4:
			_stand("%d:store:%d" % [t, i], t, STORE[i], Vector2(1.25, 0), TREE_COLORS[i], TREES[i], "store", i)
		# Tower plots.
		for tp2 in TOWER_PLOTS:
			var ppos := _at(t, tp2[0])
			Build.box(self, Vector3(2.0, 0.03, 2.0), ppos + Vector3(0, 0.015, 0), Color(0.5, 0.5, 0.55), Vector3.ZERO, false)
			var ti := TOWER_PLOTS.find(tp2)
			var pl2: Vector2 = tp2[0]
			_stand("%d:tower:%d" % [t, ti], t, pl2, Vector2(0, 1.5 * signf(pl2.y)), C_TOWER, "DART TOWER" if tp2[1] == "dart" else "SPRINKLER", tp2[1], -1, false)
		# Team pads.
		_stand("%d:shop" % t, t, SHOP, Vector2(0, 1.35), Color(1.0, 0.45, 0.55), "SNACK SHACK", "shop")
		for k in TEAM_PADS:
			_stand("%d:%s" % [t, k], t, TEAM_PADS[k][0], Vector2(0, -1.25), TEAM_PADS[k][1], TEAM_PADS[k][2], k)
		Build.board(self, "TEAM POT\nanyone can spend it", _at(t, Vector2(51.25, -19.6)), 0.0, 40, Build.SIGN_INK, Color(0.85, 1.0, 0.8), 1.0)
		# Nap tent.
		var nt := _at(t, NAP_TENT)
		Build.box(self, Vector3(4.2, 0.03, 3.6), nt + Vector3(0, 0.015, 0), col.darkened(0.5), Vector3.ZERO, false)
	Build.surround(self, Vector3(0, 0, -3), Vector2(55, 18), 23)
	wall_in(Vector3(-56, -3, -22), Vector3(56, 0, 16))   # hard walls round the grass: nobody leaves the map


const C_UP := Color(0.4, 0.9, 0.4)
const C_SEND := Color(1.0, 0.55, 0.2)
const C_TOWER := Color(0.7, 0.75, 0.85)
## Team pot pads: key -> [where, colour, big name]. (The order is the order in the HUD panel.)
const TEAM_PADS := {
	"reinforce": [PAD_REINFORCE, Color(0.85, 0.7, 0.45), "REINFORCE"],
	"whistle": [PAD_WHISTLE, Color(0.95, 0.95, 0.4), "WHISTLE"],
	"bell": [PAD_BELL, Color(0.95, 0.5, 0.5), "RECESS BELL"],
	"split": [PAD_SPLIT, Color(0.5, 0.95, 0.5), "SPLIT THE POT"],
	"armor": [PAD_ARMOR, Color(0.75, 0.78, 0.9), "TOY ARMOR"],
	"vitamin": [PAD_VITAMIN, Color(1.0, 0.65, 0.3), "VITAMINS"],
	"merc": [PAD_MERC, Color(0.85, 0.45, 0.95), "HIRE MERCS"],
}


## A station: a coloured pad on the ground (stand on it + {use}) and, beside it, a little counter with an
## icon on top, the name in big outlined letters and a live cost line (the client fills it in from the
## client state, see _stand_texts). The counter is visual only: nothing new to get stuck on.
func _stand(key: String, t: int, v: Vector2, back: Vector2, c: Color, name: String, icon: String, tree := -1, pad := true, size := 40) -> void:
	var at := _at(t, v)
	if pad:
		Build.cyl(self, PAD_R + 0.1, 0.05, at + Vector3(0, 0.025, 0), Color(0.15, 0.12, 0.1), Vector3.ZERO, false)
		Build.cyl(self, PAD_R, 0.07, at + Vector3(0, 0.035, 0), c, Vector3.ZERO, false)
	var sp := _at(t, v + back)
	Build.box(self, Vector3(0.8, 0.5, 0.45), sp + Vector3(0, 0.25, 0), c.darkened(0.4), Vector3.ZERO, false)
	Build.box(self, Vector3(0.88, 0.06, 0.52), sp + Vector3(0, 0.53, 0), c.lightened(0.15), Vector3.ZERO, false)
	_icon(icon, sp + Vector3(0, 0.56, 0), c, t, tree)
	if ui == null:
		return
	var nl := Build.label(self, name, sp + Vector3(0, 1.75, 0), size, Color(1, 0.97, 0.9))
	nl.outline_size = 16
	nl.outline_modulate = c.darkened(0.6)
	Build.fade_near(nl, 42.0)
	var cl := Build.label(self, "", sp + Vector3(0, 1.75 - size * 0.011, 0), size - 4, Color(1, 0.88, 0.35))
	cl.outline_size = 14
	cl.outline_modulate = Color(0, 0, 0, 0.85)
	Build.fade_near(cl, 42.0)
	ui.stand_lbl[key] = cl
	ui.stand_lbl["n:" + key] = nl


## Little icons on the stands, from primitives (visual only).
func _icon(kind: String, at: Vector3, c: Color, t: int, tree: int) -> void:
	var n := Node3D.new()
	n.position = at
	add_child(n)
	var parts: Array = []
	match kind:
		"store":
			parts = _toy_parts(t, tree, UNITS[tree][1])
			n.scale = Vector3.ONE * 0.6
			n.position.y += float(UNITS[tree][1].size.y) * 0.3 + (0.25 if tree == 3 else 0.0)
		"up":   # stairs going up
			for k in 3:
				parts.append({"size": Vector3(0.18, 0.12 + k * 0.12, 0.3), "offset": Vector3(-0.2 + k * 0.2, 0.06 + k * 0.06, 0), "color": c.lightened(0.1 * k)})
		"send":   # an arrow pointing at the enemy
			n.rotation_degrees.y = 0.0 if t == 0 else 180.0
			parts = [{"size": Vector3(0.4, 0.12, 0.14), "offset": Vector3(-0.08, 0.1, 0), "color": c},
				{"size": Vector3(0.2, 0.12, 0.2), "offset": Vector3(0.16, 0.1, 0.07), "rot": Vector3(0, 45, 0), "color": c},
				{"size": Vector3(0.2, 0.12, 0.2), "offset": Vector3(0.16, 0.1, -0.07), "rot": Vector3(0, -45, 0), "color": c}]
		"dart":
			parts = [{"size": Vector3(0.22, 0.5, 0.22), "offset": Vector3(0, 0.25, 0), "color": Color(0.85, 0.85, 0.9)},
				{"size": Vector3(0.3, 0.1, 0.3), "offset": Vector3(0, 0.52, 0), "color": TEAM_COLORS[t]}]
		"sprinkler":
			parts = [{"shape": "cyl", "radius": 0.14, "height": 0.3, "offset": Vector3(0, 0.15, 0), "color": Color(0.3, 0.6, 0.9)},
				{"shape": "cyl", "radius": 0.22, "height": 0.05, "offset": Vector3(0, 0.32, 0), "color": TEAM_COLORS[t]}]
		"reinforce":   # two crossed planks and a roll of tape
			parts = [{"size": Vector3(0.55, 0.06, 0.14), "offset": Vector3(0, 0.05, 0), "rot": Vector3(0, 30, 0), "color": WOOD},
				{"size": Vector3(0.55, 0.06, 0.14), "offset": Vector3(0, 0.11, 0), "rot": Vector3(0, -30, 0), "color": WOOD},
				{"shape": "cyl", "radius": 0.11, "height": 0.08, "offset": Vector3(0.12, 0.2, 0), "color": Color(0.75, 0.75, 0.78)}]
		"whistle":
			parts = [{"shape": "cyl", "radius": 0.1, "height": 0.32, "offset": Vector3(0.05, 0.12, 0), "rot": Vector3(0, 0, 90), "color": c},
				{"shape": "sphere", "radius": 0.14, "offset": Vector3(-0.12, 0.14, 0), "color": c}]
		"bell":
			parts = [{"shape": "cyl", "radius": 0.2, "height": 0.26, "offset": Vector3(0, 0.15, 0), "color": c},
				{"shape": "sphere", "radius": 0.07, "offset": Vector3(0, 0.33, 0), "color": WOOD}]
		"split":   # stacks of coins
			for k in 3:
				parts.append({"shape": "cyl", "radius": 0.11, "height": 0.07 + k * 0.08, "offset": Vector3(-0.2 + k * 0.2, 0.035 + k * 0.04, 0), "color": Color(1, 0.85, 0.25)})
		"armor":   # a shield
			parts = [{"size": Vector3(0.42, 0.46, 0.08), "offset": Vector3(0, 0.25, 0), "color": c},
				{"size": Vector3(0.1, 0.46, 0.1), "offset": Vector3(0, 0.25, 0.01), "color": TEAM_COLORS[t]}]
		"vitamin":   # a pill
			parts = [{"shape": "cyl", "radius": 0.1, "height": 0.26, "offset": Vector3(0, 0.12, 0), "rot": Vector3(0, 0, 90), "color": c},
				{"shape": "sphere", "radius": 0.1, "offset": Vector3(0.13, 0.12, 0), "color": c},
				{"shape": "sphere", "radius": 0.1, "offset": Vector3(-0.13, 0.12, 0), "color": WHITE}]
		"shop":   # a striped awning on poles
			for k2 in 4:
				parts.append({"size": Vector3(0.22, 0.05, 0.5), "offset": Vector3(-0.33 + k2 * 0.22, 0.62, 0), "color": c if k2 % 2 == 0 else WHITE})
			parts.append({"size": Vector3(0.05, 0.6, 0.05), "offset": Vector3(-0.4, 0.3, 0), "color": WOOD})
			parts.append({"size": Vector3(0.05, 0.6, 0.05), "offset": Vector3(0.4, 0.3, 0), "color": WOOD})
		"merc":   # a helmet
			parts = [{"shape": "sphere", "radius": 0.22, "offset": Vector3(0, 0.08, 0), "color": c},
				{"size": Vector3(0.36, 0.06, 0.1), "offset": Vector3(0, 0.12, 0.18), "color": BLACK}]
	for pt in parts:
		pt["nocol"] = true
	Build.add_parts(n, parts, true)


# ------------------------------------------------------------------ setup

func server_start() -> void:
	combat = LunchCombat.new(self)
	var humans := Net.players.size()
	team_size = clampi(maxi(team_size, ceili(humans / 2.0)), 1, 6)
	for t in 2:
		for i in team_size:
			slots[t].append(_new_slot(t, i))
		_build_clubhouse(t)
		_spawn_lunch(t)
	pot = [20.0, 20.0]
	_lab_setup()


func _new_slot(t: int, i: int) -> Dictionary:
	_bot_seq += 1
	var bid := -_bot_seq
	var nm: String = "Bot " + BOT_NAMES[(_bot_seq - 1) % BOT_NAMES.size()]
	teams[bid] = t
	return {"pid": bid, "bot": true, "name": nm, "tree": -1, "tier": 0, "funded": 0.0, "wallet": 15.0, "bonus": 0.0,
		"plot": i, "fac": 0, "wave_t": 4.0, "waves": 0, "body": false, "brain": {}}


## A human gets a team the moment they spawn: the team with fewer humans, taking over one of its bots.
func spawn_data(pid: int) -> Dictionary:
	var s = _slot_of(pid)
	if s == null:
		var hn := [0, 0]
		for t in 2:
			for x in slots[t]:
				if not x.bot:
					hn[t] += 1
		var t := 0 if hn[0] <= hn[1] else 1
		s = _take_bot_slot(t, pid)
		if s == null:
			s = _take_bot_slot(1 - t, pid)
		if s == null:
			teams[pid] = t   # both teams full of people: a helper with no factory
	var tt: int = teams.get(pid, 0)
	return {"team": tt, "hat": TEAM_COLORS[tt]}


func _take_bot_slot(t: int, pid: int):
	for i in range(slots[t].size() - 1, -1, -1):
		var s: Dictionary = slots[t][i]
		if s.bot:
			var old: int = s.pid
			if game.players_by_peer.has(old):
				game.despawn(game.players_by_peer[old].eid)
			game.inputs.erase(old)
			teams.erase(old)
			s.pid = pid
			s.bot = false
			s.name = pname_of(pid)
			s.brain = {}
			teams[pid] = t
			_refresh_factory(t, s)
			if _clock > 0.0:
				game.announce("%s took over %s's toy box" % [s.name, _bot_name_from(old)])
			return s
	if slots[t].size() < 6:
		var s := _new_slot(t, slots[t].size())
		teams.erase(s.pid)
		s.pid = pid
		s.bot = false
		s.name = pname_of(pid)
		teams[pid] = t
		slots[t].append(s)
		return s
	return null


func _bot_name_from(_pid: int) -> String:
	return "a bot"


func on_player_spawned(p) -> void:
	kid_hp[p.peer_id] = _max_hp(p.peer_id)


func _slot_of(pid: int):
	for t in 2:
		for s in slots[t]:
			if s.pid == pid:
				return s
	return null


func _slot_team(s: Dictionary) -> int:
	return 0 if slots[0].has(s) else 1


func pname_of(pid: int) -> String:
	if pid < 0:
		for t in 2:
			for s in slots[t]:
				if s.pid == pid:
					return s.name
		return "a bot"
	return super.pname_of(pid)


func _spawn_bot_body(t: int, s: Dictionary) -> void:
	var pos := _at(t, NAP_TENT + Vector2(randf_range(-1.5, 1.5), randf_range(-1.2, 1.2)), 1.2)
	var col := Color.from_hsv(randf(), 0.55, 0.9)
	var p = game.spawn("player", pos, {"peer": s.pid, "name": s.name, "color": col, "look": "", "outfit": {}, "team": t, "hat": TEAM_COLORS[t]})
	s.body = true
	kid_hp[s.pid] = _max_hp(s.pid)


## Slots whose person left become bots; bot slots without a body get one.
func _slots_tick() -> void:
	for t in 2:
		for s in slots[t]:
			if not s.bot and s.pid > 0 and not game.players_by_peer.has(s.pid) and not Net.players.has(s.pid):
				var was: String = s.name
				_bot_seq += 1
				s.pid = -_bot_seq
				s.bot = true
				s.name = "Bot " + BOT_NAMES[(_bot_seq - 1) % BOT_NAMES.size()]
				s.body = false
				teams[s.pid] = t
				_refresh_factory(t, s)
				game.announce("%s left: %s takes over the toy box" % [was, s.name])
			if s.bot and not game.players_by_peer.has(s.pid):
				_spawn_bot_body(t, s)


# ------------------------------------------------------------------ clubhouse and lunch

func _piece_hp() -> float:
	return PIECE_HP * (0.6 + 0.4 * team_size / 3.0) * (1.0 + 0.25 * 0)


func _build_clubhouse(t: int) -> void:
	var lay := _wall_layout()
	for i in lay.size():
		var l: Array = lay[i]
		var pos := _at(t, l[0], 1.1)
		var mx := _piece_hp()
		pieces[t].append({"pos": pos, "size": l[1], "eid": 0, "hp": mx, "max": mx, "on": true, "door": l[2]})
		_spawn_piece(t, i)


func _spawn_piece(t: int, i: int) -> void:
	var pc: Dictionary = pieces[t][i]
	var col: Color = TEAM_COLORS[t].lerp(WALL, 0.55)
	if pc.door:
		col = WOOD
	var e = game.spawn("prop", pc.pos, {"size": pc.size, "color": col, "frozen": true, "nograb": true, "mass": 15.0,
		"fragility": 0.0, "name": "%s %s" % [TEAM_NAMES[t], "door" if pc.door else "wall"], "status": HP_TEXT, "status_near": 30.0, "label_h": 0.6, "friction": 0.8})
	e.set_meta("piece", t)
	pc.eid = e.eid
	piece_of[e.eid] = [t, i]


func _pieces_up(t: int) -> int:
	var n := 0
	for pc in pieces[t]:
		if pc.on:
			n += 1
	return n


func _hp_state(hp: float, mx: float) -> int:
	if hp >= mx - 0.5:
		return 0
	return clampi(1 + int((1.0 - hp / mx) * 4.0), 1, 4)


func _damage_piece(t: int, i: int, dmg: float, by_team: int) -> void:
	var pc: Dictionary = pieces[t][i]
	if not pc.on:
		return
	if _recess:
		dmg *= 1.5
	pc.hp -= dmg
	var e = game.entities.get(pc.eid)
	if e == null or not is_instance_valid(e):
		return
	e.state = _hp_state(pc.hp, pc.max)
	if pc.hp <= 0.0:
		pc.on = false
		pc.hp = 0.0
		e.state = 0
		e.freeze = false
		e.remove_meta("nograb")
		var out: Vector3 = e.global_position - _at(t, HOME, 1.1)
		out.y = 0.0
		e.apply_central_impulse((out.normalized() * 3.5 + Vector3.UP * 2.5) * e.mass)
		game.fx("poof", e.global_position, 1.2)
		walls_torn[by_team] += 1
		if combat != null:
			combat.on_wall(by_team, pc.pos)
		pot[by_team] += 15.0
		game.announce("%s tore a %s off %s's clubhouse! (%d/%d left)" % [TEAM_NAMES[by_team], "door" if pc.door else "wall", TEAM_NAMES[t], _pieces_up(t), pieces[t].size()])


## A team's loose wall, carried near any gap in its own clubhouse, snaps back in.
func _repair_tick() -> void:
	for eid in piece_of.keys():
		var e = game.entities.get(eid)
		var info: Array = piece_of[eid]
		var t: int = info[0]
		var pc: Dictionary = pieces[t][info[1]]
		if pc.on or e == null or not is_instance_valid(e):
			continue
		var holder := 0
		for p in players():
			if p.grab_target == e and teams.get(p.peer_id, -1) == t:
				holder = p.peer_id
		if holder == 0:
			continue
		var best := -1
		var bd := 2.0
		for j in pieces[t].size():
			var q: Dictionary = pieces[t][j]
			if q.on:
				continue
			var d := Vector2(e.global_position.x - q.pos.x, e.global_position.z - q.pos.z).length()
			if d < bd:
				bd = d
				best = j
		if best < 0:
			continue
		for p in players():
			if p.grab_target == e:
				p._release()
		# The piece takes the gap's place (pieces are interchangeable within a team).
		var q: Dictionary = pieces[t][best]
		if info[1] != best:
			# The gap's own fallen piece (if any) now belongs to this piece's old gap.
			var other: int = q.eid
			pieces[t][info[1]].eid = other
			if piece_of.has(other):
				piece_of[other] = [t, info[1]]
		piece_of.erase(eid)
		game.despawn(eid)
		q.max = _piece_hp() * (1.0 + 0.25 * reinforce[t])
		q.hp = q.max * 0.6
		q.on = true
		_spawn_piece(t, best)
		var ne = game.entities.get(q.eid)
		if ne != null:
			ne.state = _hp_state(q.hp, q.max)
		repairs[holder] = repairs.get(holder, 0) + 1
		game.fx("tape", q.pos, 1.2)
		game.announce("%s taped a wall back on (%s %d/%d)" % [pname_of(holder), TEAM_NAMES[t], _pieces_up(t), pieces[t].size()])


func _spawn_lunch(t: int) -> void:
	var col: Color = TEAM_COLORS[t]
	var tn: String = TEAM_NAMES[t]
	lunch[t] = game.spawn("prop", _at(t, HOME, 1.1), {"parts": [
		{"size": Vector3(0.8, 0.45, 0.5), "color": col},
		{"size": Vector3(0.82, 0.08, 0.52), "offset": Vector3(0, 0.12, 0), "color": WHITE, "nocol": true},
		{"size": Vector3(0.4, 0.1, 0.08), "offset": Vector3(0, 0.3, 0), "color": BLACK},
	], "mass": 20.0, "fragility": 0.0, "name": tn + " LUNCH BOX", "friction": 0.9, "label_h": 0.9,
		"status": [tn + "'S LUNCH", tn + "'S LUNCH: STOLEN!", tn + "'S LUNCH (dropped)"], "status_far": true})
	lunch[t].set_meta("lunch", t)


func _lunch_home(t: int) -> void:
	var e = lunch[t]
	for p in players():
		if p.grab_target == e:
			p._release()
	reset_prop(e, _at(t, HOME, 1.1))
	lunch_state[t] = 0
	e.state = 0
	lunch_carriers[t] = []


func _lunch_tick(dt: float) -> void:
	for t in 2:
		var e = lunch[t]
		if e == null or not is_instance_valid(e):
			_spawn_lunch(t)
			continue
		var holders: Array = []
		var own_touch := 0
		for p in players():
			var pt: int = teams.get(p.peer_id, -1)
			if p.grab_target == e:
				if pt == t:
					own_touch = p.peer_id
				else:
					holders.append(p)
		var pos: Vector3 = e.global_position
		var home := _at(t, HOME, 1.1)
		# Your own team can't run off with it: touching it sends it home.
		if own_touch != 0:
			if lunch_state[t] != 0:
				returns[own_touch] = returns.get(own_touch, 0) + 1
				game.announce("%s saved %s's lunch!" % [pname_of(own_touch), TEAM_NAMES[t]])
			_lunch_home(t)
			continue
		if not holders.is_empty():
			if lunch_state[t] != 1:
				game.announce("%s HAS %s'S LUNCH! (%s)" % [TEAM_NAMES[1 - t], TEAM_NAMES[t], pname_of(holders[0].peer_id)], true)
				steal_tries[1 - t] += 1
			lunch_state[t] = 1
			e.state = 1
			var ids: Array = []
			for p in holders:
				ids.append(p.peer_id)
				# Heavy: the carrier walks slowly (two carriers share the load).
				var hv := Vector3(p.linear_velocity.x, 0, p.linear_velocity.z)
				p.apply_central_force(-hv * (1.6 if holders.size() == 1 else 0.5) * p.mass)
			lunch_carriers[t] = ids
		elif lunch_state[t] == 1:
			lunch_state[t] = 2
			e.state = 2
			lunch_drop_t[t] = 0.0
			for pid in lunch_carriers[t]:
				drops[pid] = drops.get(pid, 0) + 1
		# Scored? Their lunch on our picnic table.
		var u := 1 - t
		if lunch_state[t] != 0 and _near2(pos, _at(u, TABLE), 2.0) and pos.y < 3.0:
			_winner = u
			thief_pid = int(lunch_carriers[t][0]) if not lunch_carriers[t].is_empty() else 0
			_win_text = "%s stole %s's lunch!" % [TEAM_NAMES[u], TEAM_NAMES[t]] + (" (%s carried it home)" % pname_of(thief_pid) if thief_pid != 0 else "")
			game.announce(_win_text, true)
			continue
		if lunch_state[t] == 2:
			lunch_drop_t[t] += dt
			for p in players():
				if teams.get(p.peer_id, -1) == t and p.knocked <= 0.0 and p.global_position.distance_to(pos) < 1.5:
					returns[p.peer_id] = returns.get(p.peer_id, 0) + 1
					game.announce("%s returned %s's lunch!" % [pname_of(p.peer_id), TEAM_NAMES[t]])
					_lunch_home(t)
					break
			if lunch_state[t] == 2 and lunch_drop_t[t] > (LUNCH_BACK_LATE if _recess else LUNCH_BACK):
				game.announce("%s's lunch went back home by itself" % TEAM_NAMES[t])
				_lunch_home(t)
		elif lunch_state[t] == 0 and pos.distance_to(home) > 1.5 and int(e.get_meta("grabbers", 0)) == 0:
			reset_prop(e, home)


# ------------------------------------------------------------------ factories and toys

func _fac_parts(tree: int, t: int) -> Array:
	var c: Color = TREE_COLORS[tree]
	return [
		{"size": Vector3(1.8, 1.2, 1.8), "color": c},
		{"size": Vector3(1.9, 0.25, 1.9), "offset": Vector3(0, 0.7, 0), "color": TEAM_COLORS[t], "nocol": true},
		{"shape": "cyl", "radius": 0.25, "height": 1.0, "offset": Vector3(0.5, 1.2, 0.5), "color": c.darkened(0.3), "nocol": true},
	]


func _refresh_factory(t: int, s: Dictionary) -> void:
	if s.tree < 0:
		return
	if s.fac != 0:
		game.despawn(s.fac)
	var texts: Array = []
	for k in 5:
		texts.append("%s's %s\ntier %d" % [s.name, TREES[s.tree], k] if k > 0 else "")
	var e = game.spawn("prop", _at(t, PLOTS[s.plot], 0.6), {"parts": _fac_parts(s.tree, t), "frozen": true, "nograb": true,
		"mass": 50.0, "fragility": 0.0, "name": "%s's %s" % [s.name, TREES[s.tree]], "status": texts, "label_h": 1.6})
	e.state = s.tier
	s.fac = e.eid


func _pick(t: int, s: Dictionary, tree: int) -> void:
	if s.tree >= 0:
		return
	s.tree = tree
	s.tier = 1
	s.wave_t = 3.0
	_refresh_factory(t, s)
	game.fx("poof", _at(t, PLOTS[s.plot], 1.0), 1.5)
	if not s.bot:
		game.announce("%s picked %s" % [s.name, TREES[tree]])


## Switching trees keeps the tier: the tier is how big your toy box is, not what it makes. A small fee
## (free during the pick phase) and a short cooldown make it a real counter-pick, not a per-wave toggle.
func _switch_cost(s: Dictionary) -> int:
	return 0 if _clock < PICK_TIME else SWITCH_COST * int(s.tier)


func _switch(t: int, s: Dictionary, tree: int) -> void:
	var was: int = s.tree
	s.tree = tree
	s.switch_at = _clock + SWITCH_CD
	s.wave_t = maxf(s.wave_t, 3.0)
	_refresh_factory(t, s)
	game.fx("poof", _at(t, PLOTS[s.plot], 1.0), 1.5)
	game.announce("%s re-tooled: %s -> %s (tier %d)" % [s.name, TREES[was], TREES[tree], s.tier])


func _missing_tree(t: int) -> int:
	var have := [0, 0, 0, 0]
	for s in slots[t]:
		if s.tree >= 0:
			have[s.tree] += 1
	var best := 0
	for i in 4:
		if have[i] < have[best] or (have[i] == have[best] and randf() < 0.3):
			best = i
	return best


func _toy_parts(t: int, tree: int, u: Dictionary) -> Array:
	var s: Vector3 = u.size
	var c: Color = TREE_COLORS[tree]
	var tc: Color = TEAM_COLORS[t]
	var band := {"size": Vector3(s.x * 1.04, s.y * 0.2, s.z * 1.04), "offset": Vector3(0, -s.y * 0.05, 0), "color": tc, "nocol": true}
	match tree:
		0:
			return [{"size": s, "color": c}, band,
				{"shape": "cyl", "radius": s.x * 0.18, "height": 0.12, "offset": Vector3(s.x * 0.22, s.y * 0.55, s.z * 0.22), "color": c.lightened(0.2), "nocol": true},
				{"shape": "cyl", "radius": s.x * 0.18, "height": 0.12, "offset": Vector3(-s.x * 0.22, s.y * 0.55, -s.z * 0.22), "color": c.lightened(0.2), "nocol": true}]
		1:
			return [{"shape": "sphere", "radius": s.y * 0.5, "color": c}, band,
				{"shape": "sphere", "radius": s.y * 0.16, "offset": Vector3(s.x * 0.3, s.y * 0.45, 0), "color": c.darkened(0.15), "nocol": true},
				{"shape": "sphere", "radius": s.y * 0.16, "offset": Vector3(-s.x * 0.3, s.y * 0.45, 0), "color": c.darkened(0.15), "nocol": true}]
		2:
			return [{"size": s, "color": c}, band,
				{"shape": "cyl", "radius": 0.04, "height": 0.4, "offset": Vector3(0, s.y * 0.5 + 0.2, 0), "color": BLACK, "nocol": true},
				{"shape": "sphere", "radius": 0.08, "offset": Vector3(0, s.y * 0.5 + 0.42, 0), "color": Color(1, 0.3, 0.2), "nocol": true}]
		_:
			if u.has("fly"):
				return [{"size": Vector3(s.x * 0.4, s.y, s.z), "color": c},
					{"size": Vector3(s.x * 1.8, 0.05, s.z * 0.55), "color": c.lightened(0.3), "nocol": true},
					{"size": Vector3(s.x * 0.42, s.y * 0.3, s.z * 0.3), "offset": Vector3(0, 0, s.z * 0.45), "color": tc, "nocol": true}]
			return [{"size": s, "color": c}, band,
				{"shape": "cyl", "radius": 0.08, "height": 0.5, "offset": Vector3(0, 0, -s.z * 0.6), "rot": Vector3(90, 0, 0), "color": WHITE, "nocol": true}]


func _spawn_toy(t: int, tree: int, tier: int, pos: Vector3, owner: int) -> void:
	var u: Dictionary = UNITS[tree][tier - 1]
	var d := {"parts": _toy_parts(t, tree, u), "mass": float(u.mass), "fragility": 0.0, "lock_tilt": true, "friction": 0.4,
		"adamp": 3.0, "name": "%s %s" % [TEAM_NAMES[t], u.name], "label_h": u.size.y * 0.5 + 0.3}
	var y: float = u.size.y * 0.5 + 0.05
	if u.has("fly"):
		d["gravity"] = 0.0
		d["damp"] = 0.6
		y = u.fly
	var e = game.spawn("prop", Vector3(pos.x, y, pos.z), d)
	e.net_sync = false     # positions go out in our own compact toy stream (_send_toys), not the 30 Hz snapshot
	var small: bool = u.get("small", false)
	var lane := 1 if small and randf() < 0.4 else 0
	var off := randf_range(-3.0, 3.0) if lane == 0 else randf_range(-1.0, 1.0)
	var hp: float = float(u.hp) * (1.0 + ARMOR_HP * armor[t])
	toys[e.eid] = {"b": e, "t": t, "tree": tree, "tier": tier, "u": u, "hp": hp, "max": hp, "lane": lane,
		"wp": 0, "pts": _lane_pts(t, lane, off), "cd": randf() * 0.5, "tgt": null, "re": 0.0, "owner": owner, "stuck": 0.0, "hop": randf() * 2.0}
	e.set_meta("toy", t)
	supply[t] += int(u.sup)
	toys_made[t] += 1


func _factories_tick(dt: float) -> void:
	for t in 2:
		for s in slots[t]:
			if s.tree < 0:
				continue
			s.wave_t -= dt * (2.0 if _recess else 1.0)
			if s.wave_t > 0.0:
				continue
			var tier: int = s.tier
			if tier == 4 and s.waves % 3 != 2:
				tier = 3      # the boss comes every third wave; tier 3 toys in between
			var u: Dictionary = UNITS[s.tree][tier - 1]
			var n: int = u.get("n", 1)
			if supply[t] + int(u.sup) * n > SUPPLY_CAP:
				s.wave_t = 1.0
				continue
			s.wave_t = WAVE_T[s.tier]
			s.waves += 1
			var base := _at(t, PLOTS[s.plot]) + Vector3(_f(t) * 1.6, 0, -signf(PLOTS[s.plot].y) * 1.6)
			for k in n:
				_spawn_toy(t, s.tree, tier, base + Vector3(randf_range(-0.6, 0.6), 0, randf_range(-0.6, 0.6)), s.pid)


func _send(t: int, s: Dictionary, payer: Dictionary) -> void:
	var tier: int = mini(s.tier, 3)
	var u: Dictionary = UNITS[s.tree][tier - 1]
	var n: int = 3 * int(u.get("n", 1))
	var base := _at(t, PLOTS[s.plot]) + Vector3(_f(t) * 1.6, 0, -signf(PLOTS[s.plot].y) * 1.6)
	for k in n:
		if supply[t] + int(u.sup) > SUPPLY_CAP + SEND_OVER:
			break
		_spawn_toy(t, s.tree, tier, base + Vector3(randf_range(-1, 1), 0, randf_range(-1, 1)), payer.pid)
	payer.bonus += SEND_BONUS
	game.fx("poof", base + Vector3.UP, 1.4)


func _kill_toy(id: int, by_team: int, by_pid := 0, drop := true) -> void:
	var d: Dictionary = toys[id]
	toys.erase(id)
	supply[d.t] = maxi(0, supply[d.t] - int(d.u.sup))
	toys_broken[d.t] += 1
	var e = d.b
	if is_instance_valid(e):
		game.fx("poof", e.global_position, 0.6 + 0.3 * d.tier)
		if drop:
			_battery(e.global_position, 2 + d.tier * (3 if d.u.get("boss", false) else 1))
		game.despawn(e.eid)
	if by_pid != 0:
		toy_kills[by_pid] = toy_kills.get(by_pid, 0) + 1
	if combat != null and is_instance_valid(e):
		combat.on_toy_killed(by_team, e.global_position, d, by_pid)


func _battery(pos: Vector3, value: int) -> void:
	var big := value >= 10
	var e = game.spawn("prop", Vector3(pos.x, 0.5, pos.z), {"parts": [
		{"shape": "cyl", "radius": 0.16 if not big else 0.28, "height": 0.36 if not big else 0.5, "color": Color(0.2, 0.2, 0.22)},
		{"shape": "cyl", "radius": 0.17 if not big else 0.29, "height": 0.12, "offset": Vector3(0, 0.1, 0), "color": Color(1, 0.85, 0.1), "nocol": true},
	], "mass": 1.0, "fragility": 0.0, "nograb": true, "life": 30.0, "name": "$%d" % value})
	batteries[e.eid] = value


func _batteries_tick() -> void:
	for id in batteries.keys():
		var e = game.entities.get(id)
		if e == null or not is_instance_valid(e):
			batteries.erase(id)
			continue
		for p in players():
			if p.knocked <= 0.0 and p.global_position.distance_to(e.global_position) < 1.3:
				var s = _slot_of(p.peer_id)
				if s != null:
					s.wallet += batteries[id]
					_income(s, batteries[id], "battery")
				else:
					pot[teams.get(p.peer_id, 0)] += batteries[id]
				game.fx("tape", e.global_position, 0.5)
				batteries.erase(id)
				game.despawn(id)
				break


func _armor_of(tgt) -> String:
	if tgt.has_meta("is_player"):
		return "kid"
	if toys.has(tgt.eid):
		return toys[tgt.eid].u.arm
	return "bldg"


## What a toy wants to hit: the lunch thief first, then whatever is near.
func _pick_target(d: Dictionary, pos: Vector3):
	var t: int = d.t
	var u: Dictionary = d.u
	var e := 1 - t
	var melee: bool = not u.get("ranged", false) and not u.has("fly")
	if lunch_state[t] == 1:
		for pid in lunch_carriers[t]:
			var c = game.players_by_peer.get(pid)
			if c != null and is_instance_valid(c) and c.global_position.distance_to(pos) < 25.0:
				return c
	var best = null
	var bd := 1e9
	var smash: bool = u.atk == "smash"
	var toy_r: float = 5.0 if not u.get("ranged", false) else u.rng + 1.0
	for id in toys:
		var o: Dictionary = toys[id]
		if o.t == t or not is_instance_valid(o.b):
			continue
		if melee and o.u.get("fly", 0.0) >= 2.0:
			continue    # ground melee can't reach high fliers
		var dd: float = o.b.global_position.distance_to(pos)
		if dd < toy_r and dd + (4.0 if smash else 0.0) < bd:
			bd = dd + (4.0 if smash else 0.0)
			best = o.b
	for p in players():
		if teams.get(p.peer_id, -1) != e or p.knocked > 0.0 or _in_tent(p, e):
			continue
		var dd: float = p.global_position.distance_to(pos)
		if dd < 4.5 and dd + 0.5 < bd:
			bd = dd + 0.5
			best = p
	var sieging: bool = d.wp >= d.pts.size()
	var bldg_r := 30.0 if sieging else (9.0 if smash else 6.0)
	for i in 4:
		var tw = towers[e][i]
		if tw == null:
			continue
		var b = game.entities.get(tw.eid)
		if b == null:
			continue
		var dd: float = b.global_position.distance_to(pos)
		if dd < bldg_r and dd - (3.0 if smash else 0.0) < bd:
			bd = dd - (3.0 if smash else 0.0)
			best = b
	if sieging or _near2(pos, _at(e, HOME), 12.0):
		for i in pieces[e].size():
			var pc: Dictionary = pieces[e][i]
			if not pc.on:
				continue
			var dd: float = pc.pos.distance_to(pos) + (0.0 if pc.door else 1.0)
			if dd < bldg_r and dd - (3.0 if smash else 0.0) < bd:
				bd = dd - (3.0 if smash else 0.0)
				best = game.entities.get(pc.eid)
	return best


func _valid_target(d: Dictionary, tgt) -> bool:
	if tgt == null or not is_instance_valid(tgt):
		return false
	if tgt.has_meta("is_player"):
		return tgt.knocked <= 0.0 and teams.get(tgt.peer_id, -1) == 1 - d.t
	if tgt.has_meta("toy"):
		return toys.has(tgt.eid)
	if tgt.has_meta("piece"):
		var info = piece_of.get(tgt.eid)
		return info != null and pieces[info[0]][info[1]].on
	return tgt.has_meta("tower")


func _toys_tick(dt: float) -> void:
	for id in toys.keys():
		if not toys.has(id):
			continue
		var d: Dictionary = toys[id]
		var e = d.b
		if not is_instance_valid(e):
			toys.erase(id)
			supply[d.t] = maxi(0, supply[d.t] - int(d.u.sup))
			continue
		var u: Dictionary = d.u
		var t: int = d.t
		var pos: Vector3 = e.global_position
		var hv := Vector3(e.linear_velocity.x, 0, e.linear_velocity.z)
		# Fliers hover at their height.
		if u.has("fly"):
			e.apply_central_force(Vector3(0, (float(u.fly) - pos.y) * 30.0 - e.linear_velocity.y * 6.0, 0) * e.mass)
		# Kiddie pool: soaks soft toys, shorts robots.
		if _near2(pos, Vector3(POOL.x, 0, POOL.y), POOL_R) and pos.y < 1.5:
			var soak: float = {"elec": 25.0, "soft": 10.0}.get(u.arm, 3.0)
			if _hurt_toy(id, soak * dt, -1):
				continue
		# Held by kids: it dangles, but only if they can actually lift it (about 40 kg per kid) and never a
		# boss. One kid hugging a golem used to switch it off completely.
		var gr := int(e.get_meta("grabbers", 0))
		if gr > 0 and not u.get("boss", false) and float(u.mass) <= 40.0 * gr:
			continue
		if _clock < frozen_until[t]:
			e.linear_velocity = Vector3(0, e.linear_velocity.y, 0)
			continue
		# Healing teddy.
		if u.has("heal"):
			for oid in toys:
				var o: Dictionary = toys[oid]
				if o.t == t and o.hp < o.max and is_instance_valid(o.b) and o.b.global_position.distance_to(pos) < 4.0:
					o.hp = minf(o.max, o.hp + float(u.heal) * dt)
					o.b.state = _hp_state(o.hp, o.max)
			for p in players():
				if teams.get(p.peer_id, -1) == t and p.global_position.distance_to(pos) < 4.0:
					kid_hp[p.peer_id] = minf(_max_hp(p.peer_id), kid_hp.get(p.peer_id, KID_HP) + float(u.heal) * 0.6 * dt)
		# Magnet tank: drags enemy toys (and a dropped lunch box) in.
		if u.get("magnet", false):
			for oid in toys:
				var o: Dictionary = toys[oid]
				if o.t != t and is_instance_valid(o.b):
					var to: Vector3 = pos - o.b.global_position
					if to.length() < 6.0 and to.length() > 1.2:
						o.b.apply_central_force(Vector3(to.x, 0, to.z).normalized() * 6.0 * o.b.mass)
			var lb = lunch[1 - t]
			if lunch_state[1 - t] == 2 and is_instance_valid(lb) and lb.global_position.distance_to(pos) < 6.0:
				var to2: Vector3 = pos - lb.global_position
				lb.apply_central_force(Vector3(to2.x, 0, to2.z).normalized() * 8.0 * lb.mass)
		d.cd -= dt
		d.re -= dt
		# Look around on a timer (or at once when the current target is gone). A toy with no target used to
		# rescan every frame: 160 toys x O(n) = 15 ms a tick.
		if d.re <= 0.0 or (d.tgt != null and not _valid_target(d, d.tgt)):
			d.re = randf_range(0.3, 0.5)
			d.tgt = _pick_target(d, pos)
		var goal: Vector3
		var tgt = d.tgt
		var spd: float = u.spd * (1.8 if _clock < bell_until[t] else 1.0)
		if absf(pos.x) < SANDBOX.x and absf(pos.z) < SANDBOX.y and not u.has("fly"):
			spd *= 0.5
		if e.has_meta("glued") and float(e.get_meta("glued")) > _clock:
			spd *= 0.45
		var stop := false
		if _valid_target(d, tgt):
			goal = tgt.global_position
			var reach: float = float(u.rng) + (0.5 if tgt.has_meta("is_player") else _radius_of(tgt))
			if _near2(pos, goal, reach) and absf(goal.y - pos.y) < 2.5 + (float(u.fly) if u.has("fly") else 0.0):
				stop = true
				if d.cd <= 0.0:
					d.cd = float(u.cd)
					_attack(id, d, tgt)
					if not toys.has(id):
						continue
		else:
			d.tgt = null
			var pts: Array = d.pts
			while d.wp < pts.size() and _near2(pos, pts[d.wp], 2.5):
				d.wp += 1
			if d.wp < pts.size():
				goal = pts[d.wp]
			else:
				goal = _at(1 - t, HOME)
		var to := Vector3(goal.x - pos.x, 0, goal.z - pos.z)
		var want := Vector3.ZERO if stop or to.length() < 0.3 else to.normalized() * spd
		e.apply_central_force((want - hv) * 8.0 * e.mass)
		# Face where it walks.
		var fwd: Vector3 = -e.global_basis.z
		fwd.y = 0.0
		if to.length() > 0.2 and fwd.length() > 0.1:
			e.angular_velocity.y = clampf(fwd.normalized().signed_angle_to(to.normalized(), Vector3.UP) * 4.0, -4.0, 4.0)
		# Stuck on a fence or a pile of toys: hop.
		d.hop -= dt
		if u.get("hop", false) and d.hop <= 0.0 and not stop:
			d.hop = randf_range(1.2, 2.0)
			e.apply_central_impulse(Vector3.UP * 4.5 * e.mass)
		if not stop and want.length() > 0.5 and hv.length() < 0.3:
			d.stuck += dt
			if d.stuck > 1.5:
				d.stuck = 0.0
				var side := Vector3(-to.z, 0, to.x).normalized() * (1.0 if randf() < 0.5 else -1.0)
				e.apply_central_impulse((Vector3.UP * 3.5 + side * 2.0) * e.mass)
		else:
			d.stuck = maxf(0.0, d.stuck - dt)


func _radius_of(tgt) -> float:
	if tgt.has_meta("piece") or tgt.has_meta("tower"):
		return 1.1
	if toys.has(tgt.eid):
		var s: Vector3 = toys[tgt.eid].u.size
		return maxf(s.x, s.z) * 0.5
	return 0.5


func _attack(id: int, d: Dictionary, tgt) -> void:
	var u: Dictionary = d.u
	var dmg: float = float(u.dmg) * float(MULT[u.atk][_armor_of(tgt)])
	var pos: Vector3 = d.b.global_position
	if u.get("ranged", false):
		game.fx("boom" if u.atk == "smash" and (u.get("once", false) or u.get("boss", false)) else ("splat" if u.get("glue", false) else "poof"), tgt.global_position + Vector3.UP * 0.4, 0.6)
	if u.get("stomp", false):
		game.fx("boom", pos, 1.2)
		for oid in toys.keys():
			var o: Dictionary = toys[oid]
			if o.t != d.t and is_instance_valid(o.b) and o.b.global_position.distance_to(pos) < 3.0 and o.b != tgt:
				_hurt_toy(oid, dmg * 0.5, d.t, d.owner)
	_deal(tgt, dmg, d.t, d.owner, pos, u)
	if u.get("once", false) and toys.has(id):
		_kill_toy(id, 1 - d.t, 0, false)


## Damage anything: an enemy toy, kid, tower or clubhouse piece.
func _deal(tgt, dmg: float, by_team: int, by_pid: int, from: Vector3, u := {}) -> void:
	if tgt.has_meta("is_player"):
		var push: Vector3 = tgt.global_position - from
		push.y = 0.0
		var big: bool = u.get("boss", false)
		tgt.apply_central_impulse((push.normalized() * (3.0 if big else 1.5) + Vector3.UP * (2.0 if big else 0.8)) * tgt.mass)
		if u.get("hug", false):
			tgt.knock(1.5)
		elif big:
			tgt.knock(0.6)
		_hurt_kid(tgt, dmg, by_team, by_pid)
	elif tgt.has_meta("toy"):
		var push2: Vector3 = tgt.global_position - from
		push2.y = 0.0
		tgt.apply_central_impulse((push2.normalized() * 1.5 + Vector3.UP * 0.6) * minf(tgt.mass, 30.0))
		if u.get("glue", false):
			tgt.set_meta("glued", _clock + 3.0)
		_hurt_toy(tgt.eid, dmg, by_team, by_pid)
	elif tgt.has_meta("piece"):
		var info = piece_of.get(tgt.eid)
		if info != null:
			_damage_piece(info[0], info[1], dmg, by_team)
	elif tgt.has_meta("tower"):
		_damage_tower(tgt, dmg, by_team)


## Abilities vs buildings: the enemy's wall pieces and towers within r of pos (inside a cone of half-angle
## deg around fwd; 180 = all round) take dmg. At most `most` of them, nearest first.
func hit_buildings(t: int, pos: Vector3, fwd: Vector3, r: float, deg: float, dmg: float, most: int) -> int:
	var e := 1 - t
	var cosv := cos(deg_to_rad(deg))
	var hits: Array = []
	for i in pieces[e].size():
		var pc: Dictionary = pieces[e][i]
		if not pc.on:
			continue
		var to: Vector3 = pc.pos - pos
		to.y = 0.0
		var dd := maxf(0.0, to.length() - 0.6)
		if dd < r and (deg >= 180.0 or to.length() < 0.8 or fwd.dot(to.normalized()) >= cosv):
			hits.append([dd, "piece", i])
	for i in 4:
		var tw = towers[e][i]
		if tw == null:
			continue
		var b = game.entities.get(tw.eid)
		if b == null:
			continue
		var to2: Vector3 = b.global_position - pos
		to2.y = 0.0
		var dd2 := maxf(0.0, to2.length() - 0.6)
		if dd2 < r and (deg >= 180.0 or fwd.dot(to2.normalized()) >= cosv):
			hits.append([dd2, "tower", b])
	hits.sort_custom(func(a, b): return a[0] < b[0])
	var n := 0
	for h in hits:
		if n >= most:
			break
		n += 1
		if h[1] == "piece":
			_damage_piece(e, h[2], dmg, t)
		else:
			_damage_tower(h[2], dmg, t)
	return n


## Returns true if the toy broke.
func _hurt_toy(id: int, dmg: float, by_team: int, by_pid := 0) -> bool:
	if not toys.has(id):
		return true
	var d: Dictionary = toys[id]
	d.hp -= dmg
	if d.hp <= 0.0:
		_kill_toy(id, by_team, by_pid)
		return true
	d.b.state = _hp_state(d.hp, d.max)
	return false


func _max_hp(pid: int) -> float:
	var v: int = vitamins[teams.get(pid, 0)]
	var bonus: float = combat.bonus_hp(pid) if combat != null else 0.0
	return (BOT_HP + 15.0 * v if pid < 0 else KID_HP + VITAMIN_HP * v) + bonus


func _in_tent(p, t: int) -> bool:
	return _near2(p.global_position, _at(t, NAP_TENT), 3.0)


func _hurt_kid(p, dmg: float, by_team: int, by_pid: int) -> void:
	var pid: int = p.peer_id
	if teams.get(pid, -1) == by_team:
		return
	kid_hurt[pid] = _clock
	kid_hp[pid] = kid_hp.get(pid, _max_hp(pid)) - dmg
	if kid_hp[pid] > 0.0:
		return
	# Knocked out: drop everything, nap in the tent.
	var t: int = teams.get(pid, 0)
	_battery(p.global_position, 12 if pid < 0 else 6)
	if pid < 0 and by_pid > 0:
		bot_kos[by_pid] = bot_kos.get(by_pid, 0) + 1
	if by_pid != 0:
		kid_kos[by_pid] = kid_kos.get(by_pid, 0) + 1
	if by_team >= 0 and by_team <= 1:
		team_kos[by_team] += 1
		if combat != null:
			combat.on_kid_ko(pid, by_team, by_pid, p.global_position)
	game.fx("poof", p.global_position, 1.0)
	p._release()
	respawn(p, _at(t, NAP_TENT + Vector2(randf_range(-1.4, 1.4), randf_range(-1.0, 1.0)), 1.2))
	var nap: float = NAP + (3.0 if _recess else 0.0)
	if combat != null:
		nap = combat.nap_time(pid, nap)
	p.knock(nap)
	nap_until[pid] = _clock + nap
	kid_hp[pid] = _max_hp(pid)
	if pid > 0:
		game.announce("%s got knocked out (nap time)" % pname_of(pid))


func _kids_tick(dt: float) -> void:
	for p in players():
		var pid: int = p.peer_id
		if not kid_hp.has(pid):
			kid_hp[pid] = _max_hp(pid)
		# Heal at home when nobody has hit you for a bit.
		if _clock - float(kid_hurt.get(pid, -10.0)) > 4.0 and _in_yard(p.global_position, teams.get(pid, 0)):
			kid_hp[pid] = minf(_max_hp(pid), kid_hp[pid] + 6.0 * dt)
		# Sandbox drags your feet.
		var pos: Vector3 = p.global_position
		if absf(pos.x) < SANDBOX.x and absf(pos.z) < SANDBOX.y:
			var hv := Vector3(p.linear_velocity.x, 0, p.linear_velocity.z)
			p.apply_central_force(-hv * 9.0 * p.mass)
		# A new slap (slap_cd jumps up): hit toys, towers and walls in front.
		var cd: float = p.slap_cd
		if cd > float(_prev_cd.get(pid, 0.0)) + 0.1:
			_kid_slap(p)
		_prev_cd[pid] = cd


func _kid_slap(p) -> void:
	var t: int = teams.get(p.peer_id, -1)
	if t < 0:
		return
	var reach: float = combat.slap_reach(p.peer_id) if combat != null else 0.0
	var c: Vector3 = p.global_position + p.facing * (0.8 + reach * 0.5)
	var dmg := 14.0 if p.peer_id > 0 else 8.0
	var dmg_b := dmg
	if combat != null:
		dmg = dmg * combat.slap_mul(p.peer_id, "toy")
		dmg_b = dmg_b * combat.slap_mul(p.peer_id, "bldg")
		combat.on_slap(p)
	for id in toys.keys():
		if not toys.has(id):
			continue
		var d: Dictionary = toys[id]
		if d.t == t or not is_instance_valid(d.b):
			continue
		var bp: Vector3 = d.b.global_position
		if _near2(bp, c, 1.0 + reach * 0.5 + _radius_of(d.b)) and absf(bp.y - c.y) < 1.4:
			if combat != null:
				combat.on_slap_hit(p.peer_id, d.b)
			_hurt_toy(id, dmg * float(MULT.slap[d.u.arm]), t, p.peer_id)
	var e := 1 - t
	for i in 4:
		var tw = towers[e][i]
		if tw != null:
			var b = game.entities.get(tw.eid)
			if b != null and _near2(b.global_position, c, 1.6):
				_damage_tower(b, dmg_b * MULT.slap.bldg, t)
	for i in pieces[e].size():
		var pc: Dictionary = pieces[e][i]
		if pc.on and _near2(pc.pos, c, 1.4):
			_damage_piece(e, i, dmg_b * MULT.slap.bldg, t)


func on_slap(a, b) -> void:
	var ta: int = teams.get(a.peer_id, -1)
	var tb: int = teams.get(b.peer_id, -1)
	if ta >= 0 and tb >= 0 and ta != tb:
		var mul: float = combat.slap_mul(a.peer_id, "kid") if combat != null else 1.0
		if combat != null:
			combat.on_slap_hit(a.peer_id, b)
		_hurt_kid(b, (15.0 if a.peer_id > 0 else 9.0) * mul, ta, a.peer_id)


# ------------------------------------------------------------------ towers and team pads

func _build_tower(t: int, i: int) -> void:
	var kind: String = TOWER_PLOTS[i][1]
	var col: Color = TEAM_COLORS[t]
	var parts: Array
	if kind == "dart":
		parts = [{"size": Vector3(0.9, 2.2, 0.9), "color": Color(0.85, 0.85, 0.9)},
			{"size": Vector3(1.2, 0.4, 1.2), "offset": Vector3(0, 1.2, 0), "color": col, "nocol": true},
			{"shape": "cyl", "radius": 0.1, "height": 0.9, "offset": Vector3(0, 1.3, -0.5), "rot": Vector3(90, 0, 0), "color": BLACK, "nocol": true}]
	else:
		parts = [{"shape": "cyl", "radius": 0.5, "height": 1.2, "color": Color(0.3, 0.6, 0.9)},
			{"shape": "cyl", "radius": 0.8, "height": 0.15, "offset": Vector3(0, 0.7, 0), "color": col, "nocol": true},
			{"shape": "cyl", "radius": 0.08, "height": 0.6, "offset": Vector3(0, 1.0, 0), "color": WHITE, "nocol": true}]
	var y := 1.1 if kind == "dart" else 0.6
	var e = game.spawn("prop", _at(t, TOWER_PLOTS[i][0], y), {"parts": parts, "frozen": true, "nograb": true, "mass": 50.0,
		"fragility": 0.0, "name": "%s %s" % [TEAM_NAMES[t], "DART TOWER" if kind == "dart" else "SPRINKLER"], "status": HP_TEXT, "status_near": 20.0, "label_h": 1.2})
	e.set_meta("tower", [t, i])
	_clear_plot(t, i)
	var mx := TOWER_HP * (0.6 + 0.4 * team_size / 3.0)
	towers[t][i] = {"eid": e.eid, "kind": kind, "hp": mx, "max": mx, "cd": 0.5}


## Whoever stood on the plot when the tower went up steps off it, toward the road (never toward a hedge).
func _clear_plot(t: int, i: int) -> void:
	var pl: Vector2 = TOWER_PLOTS[i][0]
	var c := _at(t, pl)
	var out := _at(t, pl + Vector2(0, -signf(pl.y) * 1.45))
	for p in players():
		if _near2(p.global_position, c, 1.05) and p.global_position.y < 3.0:
			respawn(p, Vector3(out.x, maxf(p.global_position.y, 1.0), out.z))


func _damage_tower(b, dmg: float, by_team: int) -> void:
	var ti: Array = b.get_meta("tower")
	var tw = towers[ti[0]][ti[1]]
	if tw == null or tw.eid != b.eid:
		return
	tw.hp -= dmg
	b.state = _hp_state(tw.hp, tw.max)
	if tw.hp <= 0.0:
		towers[ti[0]][ti[1]] = null
		game.fx("boom", b.global_position, 1.0)
		game.despawn(b.eid)
		pot[by_team] += 20.0
		game.announce("%s smashed %s's %s" % [TEAM_NAMES[by_team], TEAM_NAMES[ti[0]], "dart tower" if tw.kind == "dart" else "sprinkler"])


func _towers_tick(dt: float) -> void:
	for t in 2:
		for i in 4:
			var tw = towers[t][i]
			if tw == null:
				continue
			var b = game.entities.get(tw.eid)
			if b == null:
				towers[t][i] = null
				continue
			tw.cd -= dt
			if tw.cd > 0.0:
				continue
			var pos: Vector3 = b.global_position
			if tw.kind == "dart":
				var best = null
				var bd := 10.0
				for id in toys:
					var o: Dictionary = toys[id]
					if o.t == t or not is_instance_valid(o.b):
						continue
					var dd: float = o.b.global_position.distance_to(pos) - (3.0 if o.u.has("fly") else 0.0)
					if dd < bd:
						bd = dd
						best = o
				if best != null:
					tw.cd = 0.8
					game.fx("poof", best.b.global_position, 0.35)
					_hurt_toy(best.b.eid, 20.0 * float(MULT.pop[best.u.arm]), t)
				else:
					for p in players():
						if teams.get(p.peer_id, -1) == 1 - t and p.knocked <= 0.0 and p.global_position.distance_to(pos) < 9.0:
							tw.cd = 1.2
							game.fx("poof", p.global_position, 0.35)
							_hurt_kid(p, 6.0, t, 0)
							break
			else:
				var hit := false
				for id in toys.keys():
					if not toys.has(id):
						continue
					var o: Dictionary = toys[id]
					if o.t == t or not is_instance_valid(o.b):
						continue
					var to: Vector3 = o.b.global_position - pos
					if to.length() < 5.0:
						hit = true
						var arm: String = o.u.arm
						var mb = o.b
						mb.apply_central_impulse((Vector3(to.x, 0, to.z).normalized() * 3.0 + Vector3.UP * 1.0) * minf(mb.mass, 30.0))
						_hurt_toy(id, 18.0 * float(MULT.squirt[arm]), t)
				for p in players():
					var to2: Vector3 = p.global_position - pos
					if teams.get(p.peer_id, -1) == 1 - t and to2.length() < 5.0:
						hit = true
						p.apply_central_impulse((Vector3(to2.x, 0, to2.z).normalized() * 4.0 + Vector3.UP * 2.0) * p.mass)
						p.knock(0.5)
				if hit:
					tw.cd = 1.5
					game.fx("splash", pos + Vector3.UP * 1.0, 1.6)


func _super(t: int, kind: String) -> void:
	super_cd[t][kind] = _clock + SUPER_CD
	if kind == "whistle":
		frozen_until[1 - t] = _clock + 5.0
		_banner = "%s BLEW THE TEACHER'S WHISTLE! %s toys freeze" % [TEAM_NAMES[t], TEAM_NAMES[1 - t]]
	else:
		bell_until[t] = _clock + 15.0
		_banner = "%s RANG THE RECESS BELL! %s toys charge" % [TEAM_NAMES[t], TEAM_NAMES[t]]
	_banner_t = 4.0
	game.announce(_banner, true)


# ------------------------------------------------------------------ interact (pads)

func _interact_tick() -> void:
	for p in players():
		var pid: int = p.peer_id
		var b: int = game.inputs.get(pid, {}).get("b", 0)
		var pressed := b & ~int(_prev_b.get(pid, 0))
		_prev_b[pid] = b
		if (pressed & 8) and p.knocked <= 0.0 and p.grab_target == null:
			_use(p)


func _pay(s: Dictionary, amount: float) -> void:
	s.wallet -= amount
	spent[s.pid] = spent.get(s.pid, 0.0) + amount
	econ_m[_slot_team(s)].w_spent += amount


func _pot_pay(t: int, amount: float) -> void:
	pot[t] -= amount
	econ_m[t].p_spent += amount


## Economy numbers per team (labs and tuning): what went into wallets / the pot and what was spent.
var econ_m := [{"w_in": 0.0, "p_in": 0.0, "w_spent": 0.0, "p_spent": 0.0, "w_sum": 0.0, "p_sum": 0.0, "p_max": 0.0, "n": 0},
	{"w_in": 0.0, "p_in": 0.0, "w_spent": 0.0, "p_spent": 0.0, "w_sum": 0.0, "p_sum": 0.0, "p_max": 0.0, "n": 0}]


func _econ_sample() -> void:
	for t in 2:
		var m: Dictionary = econ_m[t]
		var w := 0.0
		for s in slots[t]:
			w += s.wallet
		m.w_sum += w / maxi(1, slots[t].size())
		m.p_sum += pot[t]
		m.p_max = maxf(m.p_max, pot[t])
		m.n += 1


func _use(p) -> void:
	var pid: int = p.peer_id
	var t: int = teams.get(pid, -1)
	if t < 0:
		return
	var me = _slot_of(pid)
	# Toy store: pick a tree, or later RE-TOOL to another one (keeps your tier and upgrade money).
	for i in 4:
		if _on(p, t, STORE[i]):
			if me != null and me.tree < 0:
				_pick(t, me, i)
			elif me != null and me.tree != i and _clock >= float(me.get("switch_at", 0.0)):
				var cost := _switch_cost(me)
				if me.wallet >= cost:
					_pay(me, cost)
					_switch(t, me, i)
			return
	# Factory plots.
	for s in slots[t]:
		if s.tree < 0:
			continue
		if _on(p, t, _upgrade_pad(t, s.plot)):
			if s.tier >= 4 or me == null:
				return
			var need: float = UP_COST[s.tier] - s.funded
			var give := minf(need, floorf(me.wallet))
			if give < 1.0:
				return
			_pay(me, give)
			s.funded += give
			if me != s:
				chipped[pid] = chipped.get(pid, 0.0) + give
			if s.funded >= UP_COST[s.tier] - 0.01:
				s.funded = 0.0
				s.tier += 1
				s.wave_t = minf(s.wave_t, 2.0)
				var fe = game.entities.get(s.fac)
				if fe != null:
					fe.state = s.tier
				game.fx("poof", _at(t, PLOTS[s.plot], 1.5), 2.0)
				game.announce("%s's %s is tier %d: %s%s" % [s.name, TREES[s.tree], s.tier, UNITS[s.tree][s.tier - 1].name, " (BOSS!)" if s.tier == 4 else ""], s.tier == 4)
			return
		if _on(p, t, _send_pad(t, s.plot)):
			if me == null:
				return
			var cost: int = SEND_COST[s.tier]
			if me.wallet >= cost:
				_pay(me, cost)
				_send(t, s, me)
			return
	# Towers.
	for i in 4:
		if _on(p, t, TOWER_PLOTS[i][0], 1.2) and towers[t][i] == null:
			var cost2: float = TOWER_COST[TOWER_PLOTS[i][1]] * (0.75 if _behind(t) else 1.0)
			if pot[t] >= cost2:
				_pot_pay(t, cost2)
				_build_tower(t, i)
				game.announce("%s built a %s" % [pname_of(pid), "dart tower" if TOWER_PLOTS[i][1] == "dart" else "sprinkler"])
			return
	if _on(p, t, PAD_REINFORCE) and reinforce[t] < 3 and pot[t] >= REINFORCE_COST[reinforce[t]]:
		_pot_pay(t, REINFORCE_COST[reinforce[t]])
		reinforce[t] += 1
		for pc in pieces[t]:
			pc.max = _piece_hp() * (1.0 + 0.25 * reinforce[t])
			if pc.on:
				pc.hp = pc.max
				var pe = game.entities.get(pc.eid)
				if pe != null:
					pe.state = 0
		game.announce("%s reinforced %s's clubhouse (level %d): walls fixed up and tougher" % [pname_of(pid), TEAM_NAMES[t], reinforce[t]])
		return
	for k in [["whistle", PAD_WHISTLE], ["bell", PAD_BELL]]:
		if _on(p, t, k[1]) and _supers_on and _clock >= super_cd[t][k[0]] and pot[t] >= SUPER_COST[k[0]]:
			_pot_pay(t, SUPER_COST[k[0]])
			_super(t, k[0])
			return
	if _on(p, t, PAD_SPLIT):
		_split_pot(t, pid)
		return
	if _on(p, t, PAD_ARMOR) and armor[t] < ARMOR_COST.size() and pot[t] >= ARMOR_COST[armor[t]]:
		_pot_pay(t, ARMOR_COST[armor[t]])
		armor[t] += 1
		game.announce("%s bought TOY ARMOR %d: %s toys have +%d%% HP" % [pname_of(pid), armor[t], TEAM_NAMES[t], int(ARMOR_HP * armor[t] * 100)])
		return
	if _on(p, t, PAD_VITAMIN) and vitamins[t] < VITAMIN_COST.size() and pot[t] >= VITAMIN_COST[vitamins[t]]:
		_pot_pay(t, VITAMIN_COST[vitamins[t]])
		vitamins[t] += 1
		for q in players():
			if teams.get(q.peer_id, -1) == t:
				kid_hp[q.peer_id] = minf(_max_hp(q.peer_id), kid_hp.get(q.peer_id, 0.0) + (15.0 if q.peer_id < 0 else VITAMIN_HP))
		game.announce("%s bought KID VITAMINS %d: %s kids are tougher (%d HP)" % [pname_of(pid), vitamins[t], TEAM_NAMES[t], int(KID_HP + VITAMIN_HP * vitamins[t])])
		return
	if _on(p, t, PAD_MERC) and _clock >= merc_at[t] and pot[t] >= MERC_COST:
		_pot_pay(t, MERC_COST)
		_hire_mercs(t, pid)
		return


## Half the pot, shared evenly between every teammate's wallet (bots too: they spend it on upgrades).
func _split_pot(t: int, by: int) -> void:
	if _clock < split_at[t] or pot[t] < SPLIT_MIN or slots[t].is_empty():
		return
	var share := floorf(pot[t] * SPLIT_SHARE / slots[t].size())
	if share < 1.0:
		return
	for s in slots[t]:
		s.wallet += share
		econ_m[t].w_in += share
		_income(s, share, "split")
	_pot_pay(t, share * slots[t].size())
	split_at[t] = _clock + SPLIT_CD
	game.announce("%s SPLIT THE POT: $%d to every %s wallet" % [pname_of(by), int(share), TEAM_NAMES[t]])


## A squad of tier-3 toys from a random tree, out of the yard mouth on the main road.
func _hire_mercs(t: int, by: int) -> void:
	merc_at[t] = _clock + MERC_CD
	var tree := randi() % TREES.size()
	var u: Dictionary = UNITS[tree][2]
	var n: int = MERC_N * int(u.get("n", 1))
	var base := _at(t, Vector2(33.5, 0))
	for k in n:
		if supply[t] + int(u.sup) > SUPPLY_CAP + SEND_OVER:
			break
		_spawn_toy(t, tree, 3, base + Vector3(randf_range(-1, 1), 0, randf_range(-2.5, 2.5)), by)
	game.fx("poof", base + Vector3.UP, 1.6)
	game.announce("%s hired MERCS: %d %ss march for %s!" % [pname_of(by), n, u.name, TEAM_NAMES[t]])


## Recent money in, per player, for the HUD feed: [[amount, kind, clock], ...] newest first.
var income_log := {}


func _income(s: Dictionary, amount: float, kind: String) -> void:
	if amount < 0.5:
		return
	var l: Array = income_log.get(s.pid, [])
	l.push_front([int(roundf(amount)), kind, _clock])
	if l.size() > 4:
		l.resize(4)
	income_log[s.pid] = l


func _behind(t: int) -> bool:
	return _pieces_up(t) < _pieces_up(1 - t) - 1


# ------------------------------------------------------------------ economy

func _allowance_tick(dt: float) -> void:
	_tick_t -= dt
	if _tick_t > 0.0:
		return
	_tick_t = TICK
	_econ_sample()
	for t in 2:
		var n: int = maxi(1, slots[t].size())
		for s in slots[t]:
			var a: float = _allowance(t, s)
			s.wallet += a * PERSONAL
			_income(s, a * PERSONAL, "allowance")
			pot[t] += a * (1.0 - PERSONAL)
			econ_m[t].w_in += a * PERSONAL
			econ_m[t].p_in += a * (1.0 - PERSONAL)
		if _behind(t):
			pot[t] += 3.0 * (_pieces_up(1 - t) - _pieces_up(t))


func _allowance(t: int, s: Dictionary) -> float:
	var n: int = maxi(1, slots[t].size())
	var extra: float = combat.allowance_bonus(s.pid) if combat != null else 0.0
	return TEAM_ALLOWANCE / n * (BOT_ALLOWANCE if s.bot else 1.0) * _econ + s.bonus + extra


# ------------------------------------------------------------------ bots
## Bots are player bodies with fake inputs. Weaker (slower, less health, clumsy slaps), slow builders,
## wander the lanes, defend and repair, return a dropped lunch, never steal.

func _bots_tick(dt: float) -> void:
	for t in 2:
		_push_tick(t)
		for s in slots[t]:
			if s.bot or (s.pid == 1 and _autopilot) or Net.is_bot(s.pid):   # (--bot clients too)
				_bot(t, s, dt)


func _bot(t: int, s: Dictionary, dt: float) -> void:
	var p = game.players_by_peer.get(s.pid)
	if p == null or not is_instance_valid(p):
		return
	var br: Dictionary = s.brain
	if br.is_empty():
		br.merge({"think": randf() * 1.0, "goal": p.global_position, "do": "", "tgt": null, "slap_t": 0.0, "pb": 0,
			"pick_at": randf_range(3.0, 12.0), "lane": 0 if randf() < 0.75 else 1, "front": randf_range(-4, 2), "wander": 0.0})
	var pos: Vector3 = p.global_position
	var b := 0
	br.think -= dt
	if br.think <= 0.0:
		br.think = randf_range(0.4, 0.8)
		_bot_plan(t, s, p, br)
	var goal: Vector3 = br.goal
	var tgt = br.tgt
	if (br.do == "fight" or (br.do == "push" and br.get("chase", false))) and tgt != null and is_instance_valid(tgt):
		goal = tgt.global_position
	if br.do in ["steal", "steal_run"]:
		goal = _steal_goal(t, pos, br)
	elif br.do == "push" and _in_box(pos, 1 - t):
		pass    # (walking through a gap: no detours)
	else:
		goal = _bot_route(pos, goal)
	var to := Vector3(goal.x - pos.x, 0, goal.z - pos.z)
	var m := Vector2.ZERO
	var close := 0.5 if br.do in ["pad", "repair_go", "lunch", "steal", "steal_run"] else 1.0
	if to.length() > close:
		m = Vector2(to.x, to.z).normalized() * (0.8 if s.bot else 1.0)
	var aim: Vector3 = Vector3(to.x, 0, to.z).normalized() if to.length() > 0.1 else p.facing
	# Stuck on a tower, a fence end or a pile of toys: sidestep and hop.
	var hvb := Vector2(p.linear_velocity.x, p.linear_velocity.z).length()
	if m.length() > 0.3 and hvb < 0.5 and p.knocked <= 0.0 and p.grab_target == null:
		br.stuck = float(br.get("stuck", 0.0)) + dt
	else:
		br.stuck = maxf(0.0, float(br.get("stuck", 0.0)) - dt * 2.0)
	if float(br.stuck) > 1.2:
		br.stuck = 0.0
		br.side_t = 0.9
		br.side = Vector2(-m.y, m.x) * (1.0 if randf() < 0.5 else -1.0)
	if float(br.get("side_t", 0.0)) > 0.0:
		br.side_t -= dt
		m = (br.side as Vector2 + m * 0.3).normalized() * 0.9
		if (int(br.pb) & 1) == 0 and randf() < 0.1:
			b |= 1
	br.slap_t -= dt
	combat.bot_buttons(p, s, br, dt)
	match br.do:
		"pad":
			if str(br.get("buy", "")) != "" and _near2(pos, br.goal, 0.75):
				combat.buy(s.pid, br.buy)
				br.buy = ""
				br.do = "done"
				br.think = 0.5
			elif (int(br.pb) & 8) == 0 and _near2(pos, br.goal, 0.75):
				b |= 8
				br.do = "done"
				br.think = 0.5
		"fight":
			if tgt != null and is_instance_valid(tgt) and _near2(pos, tgt.global_position, 1.4) and br.slap_t <= 0.0:
				br.slap_t = randf_range(0.9, 1.6) if s.bot else 0.6
				aim = Vector3(to.x, 0, to.z).normalized() if to.length() > 0.05 else aim
				if (int(br.pb) & 4) == 0:
					b |= 4
		"repair_go":
			var pe = game.entities.get(int(br.get("piece", 0)))
			if pe != null and is_instance_valid(pe) and _near2(pos, pe.global_position, 1.6):
				b |= 2
		"repair_carry":
			b |= 2
		"push":
			# A wall (br.wall) or something in the way (br.tgt): face it and slap.
			var hit_at: Vector3 = Vector3.INF
			if tgt != null and is_instance_valid(tgt) and _near2(pos, tgt.global_position, 1.4):
				hit_at = tgt.global_position
			elif br.get("wall", Vector3.INF) != Vector3.INF and _near2(pos, br.wall, 1.5):
				hit_at = br.wall
				m = Vector2.ZERO
			if hit_at != Vector3.INF:
				var tw := Vector3(hit_at.x - pos.x, 0, hit_at.z - pos.z)
				if tw.length() > 0.05:
					aim = tw.normalized()
				if br.slap_t <= 0.0:
					br.slap_t = randf_range(0.9, 1.6) if s.bot else 0.6
					if (int(br.pb) & 4) == 0:
						b |= 4
		"steal", "steal_run":
			# Fallen wall slabs lie right in front of the gaps (a 0.3 m ledge): hop over when slowed down.
			if m.length() > 0.3 and hvb < 1.2 and (int(br.pb) & 1) == 0 and randf() < 0.15:
				b |= 1
			var lb = lunch[1 - t]
			if p.grab_target != null and p.grab_target != lb:
				pass    # holding the wrong thing (a loose wall, a toy): let go of it
			elif is_instance_valid(lb) and (p.grab_target == lb or _near2(pos, lb.global_position, 1.6)):
				if p.grab_target != lb:
					var tl: Vector3 = lb.global_position - pos
					aim = Vector3(tl.x, 0, tl.z).normalized()
					m = Vector2.ZERO if _near2(pos, lb.global_position, 0.9) else m
				b |= 2
	br.pb = b
	game.inputs[s.pid] = {"m": m, "r": m, "a": aim, "b": b}


## Where a point is: a yard, the road, the alley, or the playground pocket between them.
func _zone(p: Vector3) -> String:
	if absf(p.x) >= 30.6:
		return "yard0" if p.x < 0.0 else "yard1"
	if p.z < -13.6:
		return "alley"
	if absf(p.x) < 6.0 and p.z < -6.6:
		return "pocket"
	return "road"


## Next point to walk to on the way to goal: lanes join only at the yard mouths and the playground.
func _bot_route(pos: Vector3, goal: Vector3) -> Vector3:
	var a := _zone(pos)
	var b := _zone(goal)
	if a == b:
		return _detour(pos, goal) if a.begins_with("yard") else goal
	if a.begins_with("yard"):
		var lane_z := ALLEY_Z if b == "alley" else clampf(goal.z, -4.5, 4.5)
		if b.begins_with("yard") or b == "pocket":
			lane_z = clampf(pos.z, -4.5, 4.5)
		return _detour(pos, Vector3(signf(pos.x) * 29.0, 0, lane_z))
	if b.begins_with("yard"):
		if a == "pocket":
			return Vector3(clampf(pos.x, -3.0, 3.0), 0, -4.0)
		var z := ALLEY_Z if a == "alley" else clampf(pos.z, -4.5, 4.5)
		return Vector3(signf(goal.x) * 32.0, 0, z)
	match a:
		"road":
			if absf(pos.x) > 4.5:
				return Vector3(clampf(pos.x, -3.0, 3.0), 0, clampf(pos.z, -4.0, 4.0))
			return goal if b == "pocket" else Vector3(0, 0, -8.5)
		"alley":
			if absf(pos.x) > 1.0:
				return Vector3(0, 0, ALLEY_Z)
			return Vector3(0, 0, -9.0) if b == "road" else goal
		_:
			if b == "alley":
				return Vector3(0, 0, -12.0) if absf(pos.x) > 1.0 else Vector3(0, 0, ALLEY_Z - 0.5)
			return Vector3(clampf(pos.x, -3.0, 3.0), 0, -4.0)


## Inside a yard: walk round the clubhouse instead of into it.
func _detour(pos: Vector3, goal: Vector3) -> Vector3:
	var side := _side(pos)
	var c := _at(side, HOME)
	var h := CLUB + 0.7
	if absf(pos.x - c.x) < CLUB and absf(pos.z) < CLUB:
		return goal    # inside (a thief): out through the gap
	if not _seg_hits_box(Vector2(pos.x, pos.z), Vector2(goal.x, goal.z), Vector2(c.x, c.z), h):
		return goal
	var s := signf(pos.z + goal.z)
	if s == 0.0:
		s = 1.0
	var zc := s * (CLUB + 1.4)
	var c1 := Vector3(c.x - (CLUB + 1.4), 0, zc)
	var c2 := Vector3(c.x + (CLUB + 1.4), 0, zc)
	var near := c1 if absf(pos.x - c1.x) < absf(pos.x - c2.x) else c2
	var far := c2 if near == c1 else c1
	return far if _near2(pos, near, 1.2) else near


func _seg_hits_box(a: Vector2, b: Vector2, c: Vector2, h: float) -> bool:
	var lo := c - Vector2(h, h)
	var hi := c + Vector2(h, h)
	var t0 := 0.0
	var t1 := 1.0
	var d := b - a
	for k in 2:
		var dk := d[k]
		if absf(dk) < 1e-6:
			if a[k] < lo[k] or a[k] > hi[k]:
				return false
			continue
		var u0 := (lo[k] - a[k]) / dk
		var u1 := (hi[k] - a[k]) / dk
		if u0 > u1:
			var tmp := u0
			u0 = u1
			u1 = tmp
		t0 = maxf(t0, u0)
		t1 = minf(t1, u1)
		if t0 > t1:
			return false
	return true


func _bot_plan(t: int, s: Dictionary, p, br: Dictionary) -> void:
	var pos: Vector3 = p.global_position
	br.tgt = null
	# Picking a toy box.
	if s.tree < 0:
		if _clock > br.pick_at:
			var tr := _missing_tree(t)
			br.do = "pad"
			br.goal = _at(t, STORE[tr])
			br.pick_tree = tr
		else:
			br.do = "idle"
			br.goal = pos
		return
	# Carrying a wall: take it to the nearest gap.
	if p.grab_target != null and is_instance_valid(p.grab_target) and p.grab_target.has_meta("piece") and int(p.grab_target.get_meta("piece")) == t:
		var gap := _nearest_gap(t, pos)
		if gap != Vector3.INF:
			br.do = "repair_carry"
			var dir := (gap - _at(t, HOME, 1.1))
			dir.y = 0
			br.goal = gap + dir.normalized() * 0.7
			return
	# Carrying THEIR lunch: run it home.
	var their = lunch[1 - t]
	if is_instance_valid(their) and p.grab_target == their:
		br.do = "steal_run"
		return
	# Own lunch in trouble: chase the thief / touch it.
	var lb = lunch[t]
	if lunch_state[t] == 1:
		for pid in lunch_carriers[t]:
			var c = game.players_by_peer.get(pid)
			if c != null and c.global_position.distance_to(pos) < 40.0:
				br.do = "fight"
				br.tgt = c
				return
	if lunch_state[t] == 2 and is_instance_valid(lb) and lb.global_position.distance_to(pos) < 45.0:
		br.do = "lunch"
		br.goal = lb.global_position
		return
	# Enemy toys at our clubhouse: defend.
	var home := _at(t, HOME)
	var threat = _nearest_enemy(t, home, 14.0)
	if threat != null and pos.distance_to(home) < 28.0:   # (was 40: the whole team ran home, pushes never got in)
		br.do = "fight"
		br.tgt = threat
		return
	# Fallen walls near home: pick one up.
	if randf() < 0.6 and _pieces_up(t) < pieces[t].size():
		var best = null
		var bd := 18.0
		for eid in piece_of:
			var info: Array = piece_of[eid]
			if info[0] != t or pieces[t][info[1]].on:
				continue
			var pe = game.entities.get(eid)
			if pe == null:
				continue
			var dd: float = pe.global_position.distance_to(pos)
			if dd < bd and int(pe.get_meta("grabbers", 0)) == 0:
				bd = dd
				best = pe
		if best != null:
			br.do = "repair_go"
			br.piece = best.eid
			br.goal = best.global_position
			return
	# The team is pushing a lane (or our toys are at their clubhouse): go with the group, break walls, steal.
	if _bot_push_plan(t, s, p, br):
		return
	br.wall = Vector3.INF
	# Something to slap right next to us: do that first.
	var close_e = _nearest_enemy(t, pos, 4.0)
	if close_e != null:
		br.do = "fight"
		br.tgt = close_e
		return
	# Shopping (slowly): upgrade when rich, sometimes send, sometimes a tower.
	if br.do == "pad" and _clock < float(br.get("pad_until", 0.0)) and _pad_still_useful(t, s, br.goal):
		return
	br.pad_until = _clock + 18.0
	var rich: float = 1.25 if s.bot else 1.0
	if s.tier < 4 and s.wallet >= (UP_COST[s.tier] - s.funded) * rich and randf() < (0.5 if s.bot else 1.0):
		br.do = "pad"
		br.goal = _at(t, _upgrade_pad(t, s.plot))
		return
	# The SNACK SHACK: a bot buys its next item when that still leaves most of its next tier's money.
	var want: String = combat.bot_wants(s)
	if want != "" and randf() < (0.35 if s.bot else 0.6):
		br.do = "pad"
		br.buy = want
		br.goal = _at(t, SHOP)
		return
	br.buy = ""
	var save: float = (UP_COST[s.tier] - s.funded) if s.tier < 4 else 0.0
	if s.tier >= 2 and s.wallet >= SEND_COST[s.tier] + save * 0.8 and randf() < (0.08 if s.bot else 0.25):
		br.do = "pad"
		br.goal = _at(t, _send_pad(t, s.plot))
		return
	if pot[t] >= 90.0 and randf() < 0.15:
		for i in 4:
			if towers[t][i] == null:
				br.do = "pad"
				br.goal = _at(t, TOWER_PLOTS[i][0])
				return
	if reinforce[t] < 3 and pot[t] >= REINFORCE_COST[reinforce[t]] + 30.0 and _pieces_up(t) >= pieces[t].size() - 1 and _walls_hurt(t) and randf() < 0.2:
		br.do = "pad"
		br.goal = _at(t, PAD_REINFORCE)
		return
	# The newer pot buys: tougher toys and kids first, then mercs, and share out what's left over.
	if randf() < 0.25:
		if armor[t] < ARMOR_COST.size() and pot[t] >= ARMOR_COST[armor[t]] + 40.0:
			br.do = "pad"
			br.goal = _at(t, PAD_ARMOR)
			return
		if vitamins[t] < VITAMIN_COST.size() and pot[t] >= VITAMIN_COST[vitamins[t]] + 40.0:
			br.do = "pad"
			br.goal = _at(t, PAD_VITAMIN)
			return
		if _clock >= merc_at[t] and pot[t] >= MERC_COST + 60.0 and supply[t] < SUPPLY_CAP:
			br.do = "pad"
			br.goal = _at(t, PAD_MERC)
			return
		if _clock >= split_at[t] and pot[t] >= 220.0:
			br.do = "pad"
			br.goal = _at(t, PAD_SPLIT)
			return
	if _supers_on and randf() < 0.2:
		if _clock >= super_cd[t].whistle and pot[t] >= SUPER_COST.whistle + 20 and _nearest_enemy_toy_count(t, _at(t, HOME), 16.0) >= 5:
			br.do = "pad"
			br.goal = _at(t, PAD_WHISTLE)
			return
		if _clock >= super_cd[t].bell and pot[t] >= SUPER_COST.bell + 20 and supply[t] >= 18:
			br.do = "pad"
			br.goal = _at(t, PAD_BELL)
			return
	# Fight in the lane: near our toys' front, slap the nearest enemy thing.
	var near = _nearest_enemy(t, pos, 9.0)
	if near != null:
		br.do = "fight"
		br.tgt = near
		return
	br.do = "walk"
	br.wander -= 0.6
	if br.wander <= 0.0:
		br.wander = randf_range(6.0, 14.0)
		br.lane = 0 if randf() < 0.75 else 1
		br.front = randf_range(-6.0, 6.0)
	var fx: float = _front_x(t, br.lane) + _f(t) * 1.5 + br.front * 0.5
	fx = clampf(fx, -27.0, 27.0)
	br.goal = Vector3(fx, 0, randf_range(-3, 3) if br.lane == 0 else ALLEY_Z)


# ------------------------------------------------------------------ bots: group pushes, walls, steals
## Every 35-70 s (first push 2.5-3.5 minutes in) a team's bots PUSH one lane together for 100 s (longer while
## they're breaking walls): they walk with the group (nobody more than a few metres ahead of the middle),
## slap what's in the way, and once in the enemy yard hit the nearest standing wall piece with slaps,
## belly flops and shoulder bashes. Also on whenever 3+ of our toys are at their clubhouse. With a gap open
## and their lunch at home, ONE bot (the team's thief) goes in through the gap, grabs it and carries it to
## our picnic blanket while the others escort. One bot stays home on guard when a team has 4+ bots.
const PUSH_FIRST := Vector2(150.0, 210.0)
const PUSH_GAP := Vector2(35.0, 70.0)
const PUSH_LEN := 100.0
const PUSH_MAX := 150.0
const STEAL_AT := 420.0     # bots only go for the lunch 7 minutes in (an early gap gets taped back anyway)


func _push_tick(t: int) -> void:
	var pu: Dictionary = _push[t]
	if pu.is_empty():
		pu.merge({"on": false, "next": randf_range(PUSH_FIRST.x, PUSH_FIRST.y), "until": 0.0, "start": 0.0, "lane": 0,
			"thief": 0, "gx": 0.0, "n": 0, "pushes": 0})
	var e := 1 - t
	var sieging := _toys_near(t, _at(e, HOME), 13.0) >= 3
	var busy := 0     # pushers in the enemy yard
	var sum := 0.0
	var n := 0
	for sl in slots[t]:
		var q = game.players_by_peer.get(sl.pid)
		var bq: Dictionary = sl.brain
		if q == null or not is_instance_valid(q) or bq.get("do", "") != "push" or q.knocked > 0.0:
			continue
		var a: float = q.global_position.x * _f(t)
		if _in_yard(q.global_position, e):
			busy += 1
		elif a > -28.0:     # (the group's middle: kids out on the lanes; ones still walking out of our yard catch up)
			sum += a
			n += 1
	pu.gx = sum / n if n > 0 else -999.0
	pu.n = n
	if OS.has_environment("LW_DEBUG") and fmod(_clock, 15.0) < 1.0 / 60.0:
		var th = game.players_by_peer.get(int(pu.thief))
		var ths := "-" if th == null else "%.0f,%.0f" % [th.global_position.x, th.global_position.z]
		print("PUSH t=%.0f team=%d on=%s n=%d gx=%.1f in_yard=%d walls=%d/%d toys=%d thief=%s ls=%d" % [_clock, t, pu.on, n, pu.gx, busy, _pieces_up(e), pieces[e].size(), supply[t], ths, lunch_state[e]])
	if not pu.on:
		if _clock > PICK_TIME + 30.0 and (_clock >= pu.next or sieging):
			pu.on = true
			pu.start = _clock
			pu.until = _clock + PUSH_LEN
			pu.thief = 0
			pu.pushes += 1
			# The lane where our toys are furthest ahead (ties: the main road, mostly).
			var road: float = _front_x(t, 0) * _f(t)
			var alley: float = _front_x(t, 1) * _f(t)
			pu.lane = 1 if alley > road + 4.0 or (absf(alley - road) <= 4.0 and randf() < 0.25) else 0
		return
	if busy > 0 or sieging or lunch_state[e] != 0:
		pu.until = minf(pu.start + PUSH_MAX, maxf(pu.until, _clock + 8.0))
	if _clock > pu.until:
		pu.on = false
		pu.next = _clock + randf_range(PUSH_GAP.x, PUSH_GAP.y)
	# The thief napped or left: someone else may try.
	if int(pu.thief) != 0:
		var th = game.players_by_peer.get(int(pu.thief))
		if th == null or not is_instance_valid(th) or th.knocked > 0.0 or not _in_yard(th.global_position, e):
			pu.thief = 0


func _toys_near(t: int, pos: Vector3, r: float) -> int:
	var n := 0
	for id in toys:
		var d: Dictionary = toys[id]
		if d.t == t and is_instance_valid(d.b) and _near2(d.b.global_position, pos, r):
			n += 1
	return n


## Inside team t's clubhouse box?
func _in_box(pos: Vector3, t: int) -> bool:
	var c := _at(t, HOME)
	return absf(pos.x - c.x) < CLUB - 0.15 and absf(pos.z - c.z) < CLUB - 0.15


## Outside the gap nearest pos in team t's clubhouse (or INF if no gap).
func _gap_door(t: int, pos: Vector3) -> Vector3:
	var g := _nearest_gap(t, pos)
	if g == Vector3.INF:
		return g
	var c := _at(t, HOME)
	var out := Vector3(g.x - c.x, 0, g.z - c.z)
	if absf(out.x) > absf(out.z):
		out = Vector3(signf(out.x), 0, 0)
	else:
		out = Vector3(0, 0, signf(out.z))
	return Vector3(g.x, 0, g.z) + out * 1.3


## Where a thief walks: in through the gap to the lunch, then out through the gap and home to our blanket.
func _steal_goal(t: int, pos: Vector3, br: Dictionary) -> Vector3:
	var e := 1 - t
	var lb = lunch[e]
	if not is_instance_valid(lb):
		return pos
	var door := _gap_door(e, pos)
	if br.do == "steal_run":
		if _in_box(pos, e) and door != Vector3.INF:
			return door + (door - _at(e, HOME)).normalized() * 1.5
		return _bot_route(pos, _at(t, TABLE))
	var lp: Vector3 = lb.global_position
	if not _near2(pos, _at(e, HOME), CLUB + 3.5):
		br.inside = false
	# Once at the gap, commit to going in (it used to dither between the gap and the lunch forever).
	if lunch_state[e] != 0 or _in_box(pos, e) or door == Vector3.INF or br.get("inside", false) or _near2(pos, door, 1.4):
		br.inside = true
		return Vector3(lp.x, 0, lp.z)
	return _bot_route(pos, door)


## The push / siege part of a bot's plan. True when it set the bot's job.
func _bot_push_plan(t: int, s: Dictionary, p, br: Dictionary) -> bool:
	var pu: Dictionary = _push[t]
	if pu.is_empty() or not pu.on:
		return false
	var e := 1 - t
	var pos: Vector3 = p.global_position
	# One guard stays home on a big team.
	var bots: Array = slots[t].filter(func(q): return q.bot)
	if bots.size() >= 4 and bots[0] == s and not _in_yard(pos, e):
		return false
	var c := _at(e, HOME)
	# Their lunch is out (ours is carrying it, or it's on the ground over there): escort / pick it up.
	var their = lunch[e]
	if is_instance_valid(their) and lunch_state[e] == 2 and _near2(their.global_position, pos, 14.0):
		br.do = "steal"
		br.wall = Vector3.INF
		return true
	if lunch_state[e] == 1 and not lunch_carriers[e].is_empty():
		var carrier = game.players_by_peer.get(int(lunch_carriers[e][0]))
		if carrier != null and is_instance_valid(carrier) and teams.get(carrier.peer_id, -1) == t:
			br.do = "push"
			br.wall = Vector3.INF
			br.tgt = _nearest_enemy(t, carrier.global_position, 5.0)
			br.goal = carrier.global_position + Vector3(_f(t) * -1.5, 0, randf_range(-1.5, 1.5))
			return true
	br.do = "push"
	br.tgt = null
	br.chase = false     # (on the way: slap what's in reach but keep walking; a toy jam used to stop the push)
	if _in_yard(pos, e) or _near2(pos, c, 16.0):
		# A gap and their lunch at home: one thief goes in.
		var door := _gap_door(e, pos)
		if door != Vector3.INF and lunch_state[e] == 0 and _clock >= STEAL_AT and (int(pu.thief) == 0 or int(pu.thief) == s.pid):
			pu.thief = s.pid
			br.do = "steal"
			br.wall = Vector3.INF
			return true
		# Something hitting us right here first.
		var close_e = _nearest_enemy(t, pos, 2.6)
		if close_e != null and (close_e.has_meta("is_player") or br.get("wall", Vector3.INF) == Vector3.INF or not _near2(pos, br.wall, 1.6)):
			br.tgt = close_e
			br.chase = true
			br.wall = Vector3.INF
			br.goal = close_e.global_position
			return true
		# The nearest standing wall piece: stand just outside it.
		var best := -1
		var bd := 1e9
		for i in pieces[e].size():
			var pc: Dictionary = pieces[e][i]
			if not pc.on:
				continue
			var dd: float = Vector2(pc.pos.x - pos.x, pc.pos.z - pos.z).length() - (2.0 if pc.door else 0.0)
			if dd < bd:
				bd = dd
				best = i
		if best >= 0:
			var wp: Vector3 = pieces[e][best].pos
			var out := Vector3(wp.x - c.x, 0, wp.z - c.z)
			out = Vector3(signf(out.x), 0, 0) if absf(out.x) > absf(out.z) else Vector3(0, 0, signf(out.z))
			br.wall = Vector3(wp.x, 0, wp.z)
			br.goal = br.wall + out * 0.95 + Vector3(-out.z, 0, out.x) * randf_range(-0.6, 0.6)
			return true
	# On the way: with the group, along the push lane, slapping what's right in the way (enemy kids: chase).
	br.wall = Vector3.INF
	var near = _nearest_enemy(t, pos, 2.5)
	if near != null:
		br.tgt = near
		br.chase = near.has_meta("is_player")
		if br.chase:
			br.goal = near.global_position
			return true
	var a: float = pos.x * _f(t)
	var target_a: float = HOME.x - CLUB - 2.0
	if float(pu.gx) > -900.0:
		target_a = minf(target_a, float(pu.gx) + 6.0)    # don't run off ahead of the group
	if a > target_a + 2.0 and not _in_yard(pos, e):
		target_a = a - 1.0     # (ahead of the group: wait a little)
	var gz: float = clampf(pos.z, -3.5, 3.5) if pu.lane == 0 else ALLEY_Z
	if absf(target_a) >= 30.0:
		gz = clampf(pos.z, -5.0, 5.0)
	br.goal = Vector3(_f(t) * target_a, 0, gz)
	return true


func _pad_still_useful(t: int, s: Dictionary, goal: Vector3) -> bool:
	for i in 4:
		if _near2(goal, _at(t, TOWER_PLOTS[i][0]), 0.5):
			return towers[t][i] == null
	if _near2(goal, _at(t, _upgrade_pad(t, s.plot)), 0.5):
		return s.tier < 4 and s.wallet >= 1.0
	return true


func _wall_hp(t: int) -> float:
	var hp := 0.0
	for pc in pieces[t]:
		if pc.on:
			hp += pc.hp
	return hp


func _walls_hurt(t: int) -> bool:
	var lost := 0.0
	for pc in pieces[t]:
		lost += pc.max - pc.hp
	return lost > _piece_hp() * 1.5


func _nearest_enemy_toy_count(t: int, pos: Vector3, r: float) -> int:
	var n := 0
	for id in toys:
		var d: Dictionary = toys[id]
		if d.t != t and is_instance_valid(d.b) and _near2(d.b.global_position, pos, r):
			n += 1
	return n


## How far this team's toys have pushed (x), per lane. Defaults to just past the middle.
func _front_x(t: int, lane: int) -> float:
	var best := -_f(t) * 8.0
	for id in toys:
		var d: Dictionary = toys[id]
		if d.t == t and d.lane == lane and is_instance_valid(d.b):
			var x: float = d.b.global_position.x
			if (x - best) * _f(t) > 0.0:
				best = x
	return best


func _nearest_enemy(t: int, pos: Vector3, r: float):
	var best = null
	var bd := r
	for id in toys:
		var d: Dictionary = toys[id]
		if d.t == t or not is_instance_valid(d.b) or float(d.u.get("fly", 0.0)) >= 2.0:
			continue
		var dd: float = d.b.global_position.distance_to(pos)
		if dd < bd:
			bd = dd
			best = d.b
	for p in players():
		if teams.get(p.peer_id, -1) == 1 - t and p.knocked <= 0.0:
			var dd: float = p.global_position.distance_to(pos) + 1.5
			if dd < bd:
				bd = dd
				best = p
	return best


func _nearest_gap(t: int, pos: Vector3) -> Vector3:
	var best := Vector3.INF
	var bd := 1e9
	for pc in pieces[t]:
		if pc.on:
			continue
		var dd: float = pc.pos.distance_to(pos)
		if dd < bd:
			bd = dd
			best = pc.pos
	return best


# ------------------------------------------------------------------ the loop

var _econ := 1.0
var _autopilot := false
var _quiet := false        # labs: no bots moving, no toys


var _tick_us := 0     # labs: how long the last server_tick took


func server_tick(dt: float) -> void:
	var us0 := Time.get_ticks_usec()
	_server_tick(dt)
	_tick_us = Time.get_ticks_usec() - us0


var _shot_done := false


## --lunch-at=x,z (screenshots only): the host picks BLOCKS, gets some money and stands at that yard spot.
func _shot_setup() -> void:
	_shot_done = true
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--lunch-at="):
			var v := a.substr(11).split(",")
			var host = game.players_by_peer.get(1)
			var s = _slot_of(1)
			if host == null or s == null or v.size() < 2:
				return
			var t: int = teams.get(1, 0)
			if s.tree < 0:
				_pick(t, s, 0)
			s.wallet = 125.0
			s.funded = 35.0
			pot[t] = 340.0
			kid_hp[1] = 64.0
			if combat != null:
				combat.give_xp(1, 340.0)
				s.wallet = 400.0
				combat.buy(1, "bat")
				combat.buy(1, "juice")
				combat.buy(1, "helmet")
				var kd: Dictionary = combat.kid(1)
				kd.cde = 30.0
				kd.cdq = 20.0
				kd.en = 30.0
				s.wallet = 125.0
			kid_hurt[1] = _clock + 999.0
			respawn(host, _at(t, Vector2(float(v[0]), float(v[1])), 1.0))


func _server_tick(dt: float) -> void:
	_clock += dt
	if not _shot_done and _clock > 1.0:
		_shot_setup()
	if Net.lab.begins_with("lunch"):
		_lab_tick(dt)    # first, so scripted inputs are seen by the pads this tick
	if _winner < 0:
		time_left = maxf(0.0, time_left - dt)
	_slots_tick()
	if not _recess and time_left <= RECESS_LEFT:
		_recess = true
		_banner = "SUDDEN RECESS! Toys spawn twice as fast, walls are weaker"
		_banner_t = 5.0
		game.announce(_banner, true)
	if not _supers_on and time_left <= SUPER_LEFT:
		_supers_on = true
		game.announce("Super weapons unlocked: TEACHER'S WHISTLE and RECESS BELL (team pads)", true)
	# Pick phase: anyone without a toy box by the end gets one.
	if _clock > PICK_TIME and not _quiet:
		for t in 2:
			for s in slots[t]:
				if s.tree < 0:
					_pick(t, s, _missing_tree(t))
					if not s.bot:
						game.announce("%s got %s (pick faster next time!)" % [s.name, TREES[s.tree]])
	if not _quiet:
		_bots_tick(dt)
	_interact_tick()
	combat.tick(dt)
	_allowance_tick(dt)
	if not _quiet:
		_factories_tick(dt)
	_toys_tick(dt)
	_towers_tick(dt)
	_kids_tick(dt)
	_batteries_tick()
	_repair_tick()
	_lunch_tick(dt)
	_banner_t -= dt
	for t in 2:
		_peak_toys[t] = maxi(_peak_toys[t], supply[t])
	_cs_t -= dt
	if _cs_t <= 0.0:
		_cs_t = 0.25
		_cs = _client_state()
		_net_send()
	_toy_t -= dt
	if _toy_t <= 0.0:
		_toy_t = TOY_NET_DT
		_send_toys()


# ------------------------------------------------------------------ the toy stream
## Toys are most of what moves. The generic snapshot sends 36 bytes per moving body 30 times a second
## (160 toys = ~175 KB/s per player). Toys stream here instead: 11 bytes each, 10 times a second
## (eid u32, x/z i16 in 5 mm, height u8 in 5 cm, yaw u8, status u8). Clients' puppet props already
## glide toward their target, so 10 Hz looks smooth.
const TOY_NET_DT := 0.1
const TOY_CHUNK := 120          # 120 * 11 bytes < one 1392-byte packet
var _toy_t := 0.0


func _send_toys() -> void:
	var aud: Array = Net.audience()
	if aud.size() <= 1 and aud.has(1):
		return
	var buf := PackedByteArray()
	var n := 0
	for id in toys:
		var e = toys[id].b
		if not is_instance_valid(e):
			continue
		var at := buf.size()
		buf.resize(at + 11)
		var pos: Vector3 = e.global_position
		var fwd: Vector3 = -e.global_basis.z
		buf.encode_u32(at, id)
		buf.encode_s16(at + 4, clampi(roundi(pos.x * 200.0), -32767, 32767))
		buf.encode_s16(at + 6, clampi(roundi(pos.z * 200.0), -32767, 32767))
		buf.encode_u8(at + 8, clampi(roundi(pos.y * 20.0), 0, 255))
		buf.encode_u8(at + 9, posmod(roundi(atan2(-fwd.x, -fwd.z) / TAU * 256.0), 256))
		buf.encode_u8(at + 10, clampi(int(ceilf(100.0 * toys[id].hp / maxf(1.0, toys[id].max))), 0, 100))
		n += 1
		if n >= TOY_CHUNK:
			_bcast_toys(aud, buf)
			buf = PackedByteArray()
			n = 0
	if n > 0:
		_bcast_toys(aud, buf)


func _bcast_toys(aud: Array, buf: PackedByteArray) -> void:
	for pid in aud:
		if pid != 1:
			rpc_id(pid, "_c_toys", buf)


@rpc("authority", "call_remote", "unreliable_ordered", 2)
func _c_toys(buf: PackedByteArray) -> void:
	if game == null:
		return
	for at in range(0, buf.size() - 10, 11):
		var e = game.entities.get(int(buf.decode_u32(at)))
		if e == null or not is_instance_valid(e) or not e.has_method("net_apply"):
			continue
		var pos := Vector3(buf.decode_s16(at + 4) / 200.0, buf.decode_u8(at + 8) / 20.0, buf.decode_s16(at + 6) / 200.0)
		var yaw := buf.decode_u8(at + 9) / 256.0 * TAU
		# Lead the target a little along the toy's own motion, so the puppet's glide doesn't stutter at 10 Hz.
		var eid: int = e.eid
		var now := Time.get_ticks_msec() / 1000.0
		var last = _toy_last.get(eid)
		var lead := pos
		if last != null and now - float(last[1]) > 0.02 and now - float(last[1]) < 0.4:
			var v: Vector3 = (pos - (last[0] as Vector3)) / (now - float(last[1]))
			lead = pos + v.limit_length(8.0) * TOY_NET_DT * 0.6
		_toy_last[eid] = [pos, now]
		e.net_apply(lead, Quaternion(Vector3.UP, yaw), 100)
		toy_hp[eid] = buf.decode_u8(at + 10)
	if _toy_last.size() > 600:
		var now2 := Time.get_ticks_msec() / 1000.0
		for k in _toy_last.keys():
			if now2 - float(_toy_last[k][1]) > 2.0:
				_toy_last.erase(k)
				toy_hp.erase(k)


var _toy_last := {}    # client: eid -> [last streamed position, when]
var toy_hp := {}       # client: eid -> hp % (thin bars over toys)


## A toy's HP in % for the thin bars (the host reads its own toys; clients the stream).
func toy_hp_pct(eid: int) -> int:
	if toys.has(eid):
		return int(ceilf(100.0 * toys[eid].hp / maxf(1.0, toys[eid].max)))
	return int(toy_hp.get(eid, 100))


func is_over() -> bool:
	if Net.lab.begins_with("lunch") and not _lab_done:
		return false
	return _winner >= 0 or time_left == 0.0


func on_player_fell(p) -> void:
	var t: int = teams.get(p.peer_id, 0)
	respawn(p, _at(t, NAP_TENT, 1.2))


func on_prop_fell(prop) -> void:
	if prop.has_meta("piece"):
		var t: int = prop.get_meta("piece")
		reset_prop(prop, _at(t, HOME + Vector2(-CLUB - 2.0, 0), 1.0))
		return
	if prop.has_meta("lunch"):
		_lunch_home(int(prop.get_meta("lunch")))
		return
	if toys.has(prop.eid):
		_kill_toy(prop.eid, 1 - toys[prop.eid].t)
		return
	super.on_prop_fell(prop)


func _exit_tree() -> void:
	if game == null:
		return
	for k in game.inputs.keys():
		if int(k) < 0:
			game.inputs.erase(k)


# ------------------------------------------------------------------ HUD, client state, prompts

## The generic HUD only gets the title, the clock, the banner and each team's wall bar. Toys, pots, your
## HP, wallet, allowance, the team pot's buys and the income feed are our own client UI (lunch_ui.gd).
func hud() -> Dictionary:
	var center := ""
	for t in 2:
		if lunch_state[t] == 1:
			center = "%s HAS %s'S LUNCH!" % [TEAM_NAMES[1 - t], TEAM_NAMES[t]]
		elif lunch_state[t] == 2 and center == "":
			center = "%s'S LUNCH IS ON THE GROUND!" % TEAM_NAMES[t]
	if center == "" and _banner_t > 0.0:
		center = _banner
	var bars: Array = []
	var lines: Array = []
	if ui == null and not Net.dedicated:   # (no client UI: keep the old text lines; a dedicated server has no UI but its clients do)
		for t in 2:
			lines.append("%s walls %d/%d  toys %d  pot $%d" % [TEAM_NAMES[t], _pieces_up(t), pieces[t].size(), supply[t], int(pot[t])])
	for t in 2:
		var n: int = maxi(1, pieces[t].size())
		bars.append({"text": "%s clubhouse %d/%d" % [TEAM_NAMES[t], _pieces_up(t), n], "v": float(_pieces_up(t)) / n, "c": TEAM_COLORS[t]})
	return {"title": title, "timer": time_left, "lines": lines, "center": center, "bars": bars}


## What the team pot buys, for the HUD: [[label, cost (-1: the label says it all), can buy now, still on the menu]].
func client_pot_buys(t: int) -> Array:
	var out: Array = []
	if _cs.is_empty():
		return out
	var pot_t: int = _cs.pot[t]
	var tw_c := 1 << 30
	for i in 4:
		if not _cs.tw[t][i]:
			tw_c = mini(tw_c, int(TOWER_COST[TOWER_PLOTS[i][1]] * (0.75 if _cs.behind[t] else 1.0)))
	if tw_c < (1 << 30):
		out.append(["TOWER", tw_c, pot_t >= tw_c, true])
	var al: int = _cs.ar[t]
	if al < ARMOR_COST.size():
		out.append(["TOY ARMOR", ARMOR_COST[al], pot_t >= ARMOR_COST[al], true])
	var vl: int = _cs.vit[t]
	if vl < VITAMIN_COST.size():
		out.append(["VITAMINS", VITAMIN_COST[vl], pot_t >= VITAMIN_COST[vl], true])
	var rl: int = _cs.rf[t]
	if rl < REINFORCE_COST.size():
		out.append(["REINFORCE", REINFORCE_COST[rl], pot_t >= REINFORCE_COST[rl], true])
	if int(_cs.merc[t]) <= 0:
		out.append(["MERCS", MERC_COST, pot_t >= MERC_COST, true])
	for k in 2:
		var cdv: int = _cs.sup[t][k]
		if cdv == 0:
			var c: int = SUPER_COST[["whistle", "bell"][k]]
			out.append([["WHISTLE", "BELL"][k], c, pot_t >= c, true])
	if int(_cs.split[t]) <= 0 and pot_t >= SPLIT_MIN:
		out.append(["SPLIT +$%d each" % int(pot_t * SPLIT_SHARE / maxi(1, int(_cs.n[t]))), -1, true, true])
	return out


func _client_state() -> Dictionary:
	var me := {}
	var plots := [[], []]
	for t in 2:
		for i in PLOTS.size():
			plots[t].append([])
		for s in slots[t]:
			me[s.pid] = [int(s.wallet), int(_allowance(t, s)), s.tree, s.tier, 0, maxi(0, ceili(float(s.get("switch_at", 0.0)) - _clock))]
			if s.plot < PLOTS.size():
				plots[t][s.plot] = [s.name, s.tree, s.tier, int(s.funded), s.pid]
	var tw := [[], []]
	for t in 2:
		for i in 4:
			tw[t].append(towers[t][i] != null)
	var sup := [[], []]
	for t in 2:
		for k in ["whistle", "bell"]:
			sup[t].append(-1 if not _supers_on else maxi(0, ceili(super_cd[t][k] - _clock)))
	# HP in whole percent, only for kids who are hurt (a full-HP kid shows no bar): a few bytes each.
	var hp := {}
	for p in players():
		var pid: int = p.peer_id
		var pc := clampi(int(ceilf(100.0 * float(kid_hp.get(pid, _max_hp(pid))) / _max_hp(pid))), 0, 100)
		if pc < 100:
			hp[pid] = pc
	# Recent money in for humans' HUD feeds: [amount, kind (0 allowance, 1 battery, 2 split), age s], last 8 s.
	var inc := {}
	for pid in income_log:
		if pid <= 0:
			continue
		var l: Array = []
		for e in income_log[pid]:
			if _clock - float(e[2]) < 8.0:
				l.append([e[0], ["allowance", "battery", "split"].find(e[1]), int(_clock - float(e[2]))])
		if not l.is_empty():
			inc[pid] = l
	var kk := {}
	var naps := {}
	if combat != null:
		for p in players():
			kk[p.peer_id] = combat.pack(p.peer_id)
			var nl := ceili(float(nap_until.get(p.peer_id, 0.0)) - _clock)
			if nl > 0:
				naps[p.peer_id] = nl
	return {"k": kk, "nap": naps, "kos": team_kos.duplicate(), "hp": hp, "inc": inc, "tick": ceili(_tick_t), "toys": supply.duplicate(), "tl": ceili(time_left), "recess": _recess,
		"pick_t": maxi(0, ceili(PICK_TIME - _clock)), "me": me, "plots": plots, "tw": tw, "pot": [int(pot[0]), int(pot[1])], "rf": reinforce.duplicate(), "sup": sup,
		"pick": _clock < PICK_TIME, "behind": [_behind(0), _behind(1)], "ls": lunch_state.duplicate(),
		"ar": armor.duplicate(), "vit": vitamins.duplicate(),
		"split": [maxi(0, ceili(split_at[0] - _clock)), maxi(0, ceili(split_at[1] - _clock))],
		"merc": [maxi(0, ceili(merc_at[0] - _clock)), maxi(0, ceili(merc_at[1] - _clock))], "n": [slots[0].size(), slots[1].size()]}


# ------------------------------------------------------------------ the client state on the wire
## The host reads _cs (the Dictionary above) directly. Remote peers get it in two packed byte channels and
## rebuild the same Dictionary, so the HUD code doesn't care which it is:
##   FAST, 4 Hz, unreliable, per recipient: clock, KOs, toys, your wallet line, your income feed, and per kid
##     a record [pid s32, hp %, nap s, n, n bytes] where the bytes are the full combat pack for YOU and just
##     the level for everyone else. Only records that changed since the last send go out; every 8th send
##     (2 s) is a keyframe with all of them, so a lost packet heals itself.
##   SLOW, reliable, only when it changes: the team pots and pot buys, towers, plots (names, tiers, funding),
##     lunch states. Cooldowns go as the clock they're ready at, so they don't change every second.
## At 6v6 the old Dictionary was ~2.8 KB per update (~11 KB/s per player); see lunch_net / lunch_6v6.
const NET_KEY_EVERY := 8
var _fast_prev := {}        # server: recipient -> {kid pid -> record bytes last sent}
var _fast_n := {}           # server: recipient -> sends since the last keyframe
var _slow_sent := {}        # server: recipient -> slow bytes last sent
var _net_stat := {"n": 0, "fast": 0, "slow": 0, "key_max": 0}   # (labs)
# client
var _cl := {"k": {}, "hp": {}, "nap": {}}
var _cl_fast := {}
var _cl_slow: PackedByteArray = PackedByteArray()


func _net_send() -> void:
	var aud: Array = Net.audience()
	var sim := false
	if Net.lab == "lunch_6v6" and aud.size() <= 1:
		aud = [1]     # (labs: measure what a client would get)
		sim = true
	var slow := _pack_slow()
	for pid in aud:
		if pid == 1 and not sim:
			continue
		if _slow_sent.get(pid) != slow:
			_slow_sent[pid] = slow
			_net_stat.slow += slow.size()
			if not sim:
				rpc_id(pid, "_c_slow", slow)
		var n: int = _fast_n.get(pid, 0)
		var key := n % NET_KEY_EVERY == 0
		_fast_n[pid] = n + 1
		var fast := _pack_fast(pid, key)
		_net_stat.fast += fast.size()
		_net_stat.n += 1
		if key:
			_net_stat.key_max = maxi(int(_net_stat.key_max), fast.size() + slow.size())
		if not sim:
			rpc_id(pid, "_c_fast", fast)
	if _fast_prev.size() > aud.size():
		for pid in _fast_prev.keys():
			if not aud.has(pid):
				_fast_prev.erase(pid)
				_fast_n.erase(pid)
				_slow_sent.erase(pid)


static func _tenths(clk: float) -> int:
	return clampi(roundi(clk * 10.0), 0, 65534)


func _pack_slow() -> PackedByteArray:
	var b := PackedByteArray()
	b.resize(40)
	var o := 0
	for t in 2:
		b.encode_u16(o, clampi(int(pot[t]), 0, 65535))
		b.encode_u8(o + 2, reinforce[t])
		b.encode_u8(o + 3, armor[t])
		b.encode_u8(o + 4, vitamins[t])
		b.encode_u8(o + 5, (1 if _behind(t) else 0) | (lunch_state[t] << 1))
		b.encode_u8(o + 6, slots[t].size())
		var tw := 0
		for i in 4:
			if towers[t][i] != null:
				tw |= 1 << i
		b.encode_u8(o + 7, tw)
		b.encode_u16(o + 8, 65535 if not _supers_on else _tenths(super_cd[t].whistle))
		b.encode_u16(o + 10, 65535 if not _supers_on else _tenths(super_cd[t].bell))
		b.encode_u16(o + 12, _tenths(split_at[t]))
		b.encode_u16(o + 14, _tenths(merc_at[t]))
		o += 16
	b.resize(o)
	for t in 2:
		var by_plot := {}
		for sl in slots[t]:
			if sl.plot < PLOTS.size():
				by_plot[sl.plot] = sl
		for i in PLOTS.size():
			var sl = by_plot.get(i)
			if sl == null:
				b.append(0)
				continue
			var nm: PackedByteArray = str(sl.name).left(24).to_utf8_buffer()
			var at := b.size()
			b.resize(at + 9 + nm.size())
			b.encode_u8(at, 1 + nm.size())
			b.encode_s8(at + 1, sl.tree)
			b.encode_u8(at + 2, sl.tier)
			b.encode_u16(at + 3, clampi(int(sl.funded), 0, 65535))
			b.encode_s32(at + 5, sl.pid)
			for k in nm.size():
				b[at + 9 + k] = nm[k]
	return b


func _pack_fast(to: int, key: bool) -> PackedByteArray:
	var b := PackedByteArray()
	b.resize(12)
	b.encode_u8(0, (1 if key else 0) | (2 if _recess else 0))
	b.encode_u16(1, _tenths(_clock))
	b.encode_u16(3, clampi(ceili(time_left), 0, 65535))
	b.encode_u8(5, clampi(ceili(_tick_t), 0, 255))
	b.encode_u16(6, clampi(team_kos[0], 0, 65535))
	b.encode_u16(8, clampi(team_kos[1], 0, 65535))
	b.encode_u8(10, clampi(supply[0], 0, 255))
	b.encode_u8(11, clampi(supply[1], 0, 255))
	# Your toy box line: wallet, allowance, tree, tier, re-tool cooldown.
	var mine = _slot_of(to)
	if mine == null:
		b.append(0)
	else:
		var at := b.size()
		b.resize(at + 7)
		b.encode_u8(at, 1)
		b.encode_u16(at + 1, clampi(int(mine.wallet), 0, 65535))
		b.encode_u8(at + 3, clampi(int(_allowance(_slot_team(mine), mine)), 0, 255))
		b.encode_s8(at + 4, mine.tree)
		b.encode_u8(at + 5, mine.tier)
		b.encode_u8(at + 6, clampi(ceili(float(mine.get("switch_at", 0.0)) - _clock), 0, 255))
	# Your income feed (last 8 s).
	var feed: Array = []
	for e in income_log.get(to, []):
		if _clock - float(e[2]) < 8.0:
			feed.append(e)
	feed = feed.slice(maxi(0, feed.size() - 6))
	b.append(feed.size())
	for e in feed:
		var at2 := b.size()
		b.resize(at2 + 4)
		b.encode_u16(at2, clampi(int(e[0]), 0, 65535))
		b.encode_u8(at2 + 2, maxi(0, ["allowance", "battery", "split"].find(e[1])))
		b.encode_u8(at2 + 3, clampi(int(_clock - float(e[2])), 0, 255))
	# Kids: changed records only (all on a keyframe).
	var prev: Dictionary = _fast_prev.get(to, {})
	var now := {}
	var recs := PackedByteArray()
	var n := 0
	for p in players():
		var pid: int = p.peer_id
		var kp: PackedByteArray = _cs.k.get(pid, PackedByteArray()) if _cs.has("k") else PackedByteArray()
		if pid != to and kp.size() > 1:
			kp = kp.slice(0, 1)
		var r := PackedByteArray()
		r.resize(7)
		r.encode_s32(0, pid)
		r.encode_u8(4, int(_cs.hp.get(pid, 100)))
		r.encode_u8(5, clampi(int(_cs.nap.get(pid, 0)), 0, 255))
		r.encode_u8(6, kp.size())
		r.append_array(kp)
		now[pid] = r
		if key or prev.get(pid) != r:
			recs.append_array(r)
			n += 1
	_fast_prev[to] = now
	b.append(n)
	b.append_array(recs)
	return b


@rpc("authority", "call_remote", "reliable")
func _c_slow(b: PackedByteArray) -> void:
	_cl_slow = b
	_cl_rebuild()


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_fast(b: PackedByteArray) -> void:
	if b.size() < 14:
		return
	var flags := b.decode_u8(0)
	if flags & 1:
		for k in _cl:
			(_cl[k] as Dictionary).clear()
	var f := {}
	f.clk = b.decode_u16(1) / 10.0
	f.tl = b.decode_u16(3)
	f.tick = b.decode_u8(5)
	f.kos = [b.decode_u16(6), b.decode_u16(8)]
	f.toys = [b.decode_u8(10), b.decode_u8(11)]
	f.recess = (flags & 2) != 0
	var my_id := multiplayer.get_unique_id()
	var o := 12
	var me := {}
	if b.decode_u8(o) == 1:
		me[my_id] = [b.decode_u16(o + 1), b.decode_u8(o + 3), b.decode_s8(o + 4), b.decode_u8(o + 5), 0, b.decode_u8(o + 6)]
		o += 7
	else:
		o += 1
	f.me = me
	var feed: Array = []
	var nf := b.decode_u8(o)
	o += 1
	for i in nf:
		feed.append([b.decode_u16(o), b.decode_u8(o + 2), b.decode_u8(o + 3)])
		o += 4
	f.inc = {my_id: feed} if not feed.is_empty() else {}
	var nk := b.decode_u8(o)
	o += 1
	for i in nk:
		if o + 7 > b.size():
			break
		var pid := b.decode_s32(o)
		var hp := b.decode_u8(o + 4)
		var nap := b.decode_u8(o + 5)
		var kl := b.decode_u8(o + 6)
		_cl.k[pid] = b.slice(o + 7, o + 7 + kl)
		if hp < 100:
			_cl.hp[pid] = hp
		else:
			_cl.hp.erase(pid)
		if nap > 0:
			_cl.nap[pid] = nap
		else:
			_cl.nap.erase(pid)
		o += 7 + kl
	_cl_fast = f
	_cl_rebuild()


## Client: the fast and slow channels back into the Dictionary the HUD reads (as _client_state builds it).
func _cl_rebuild() -> void:
	if _cl_fast.is_empty() or _cl_slow.size() < 32:
		return
	var f: Dictionary = _cl_fast
	var b := _cl_slow
	var clk: float = f.clk
	var d := {"k": _cl.k, "hp": _cl.hp, "nap": _cl.nap, "kos": f.kos, "inc": f.inc, "tick": f.tick, "toys": f.toys, "tl": f.tl,
		"recess": f.recess, "pick_t": maxi(0, ceili(PICK_TIME - clk)), "pick": clk < PICK_TIME, "me": f.me}
	var pot_v := [0, 0]
	var rf := [0, 0]
	var ar := [0, 0]
	var vit := [0, 0]
	var behind := [false, false]
	var ls := [0, 0]
	var n := [0, 0]
	var tw := [[], []]
	var sup := [[], []]
	var split := [0, 0]
	var merc := [0, 0]
	for t in 2:
		var o := t * 16
		pot_v[t] = b.decode_u16(o)
		rf[t] = b.decode_u8(o + 2)
		ar[t] = b.decode_u8(o + 3)
		vit[t] = b.decode_u8(o + 4)
		behind[t] = (b.decode_u8(o + 5) & 1) != 0
		ls[t] = b.decode_u8(o + 5) >> 1
		n[t] = b.decode_u8(o + 6)
		for i in 4:
			tw[t].append((b.decode_u8(o + 7) & (1 << i)) != 0)
		for k in 2:
			var raw := b.decode_u16(o + 8 + k * 2)
			sup[t].append(-1 if raw == 65535 else maxi(0, ceili(raw / 10.0 - clk)))
		split[t] = maxi(0, ceili(b.decode_u16(o + 12) / 10.0 - clk))
		merc[t] = maxi(0, ceili(b.decode_u16(o + 14) / 10.0 - clk))
	var plots := [[], []]
	var o2 := 32
	for t in 2:
		for i in PLOTS.size():
			if o2 >= b.size():
				plots[t].append([])
				continue
			var ln := b.decode_u8(o2)
			if ln == 0:
				plots[t].append([])
				o2 += 1
				continue
			var nm := b.slice(o2 + 9, o2 + 9 + ln - 1).get_string_from_utf8()
			plots[t].append([nm, b.decode_s8(o2 + 1), b.decode_u8(o2 + 2), b.decode_u16(o2 + 3), b.decode_s32(o2 + 5)])
			o2 += 9 + ln - 1
	d.merge({"pot": pot_v, "rf": rf, "ar": ar, "vit": vit, "behind": behind, "ls": ls, "n": n, "tw": tw, "sup": sup,
		"split": split, "merc": merc, "plots": plots})
	_cs = d


var _stand_t := 0.0


func _process(dt: float) -> void:
	if ui == null or _cs.is_empty():
		return
	_stand_t -= dt
	if _stand_t <= 0.0:
		_stand_t = 0.25
		ui.refresh_stands(_stand_texts())


const COST_C := Color(1, 0.88, 0.35)
const OK_C := Color(0.6, 1.0, 0.55)
const DIM_C := Color(0.8, 0.8, 0.8, 0.7)


## Each stand's live line: [text, colour]. The TOY STORE's lines are about you (pick / yours / switch price).
func _stand_texts() -> Dictionary:
	var out := {}
	var me = game.players_by_peer.get(multiplayer.get_unique_id())
	var mine: Array = _cs.me.get(me.peer_id, []) if me != null and is_instance_valid(me) else []
	for t in 2:
		var pot_t: int = _cs.pot[t]
		var my_team: bool = me != null and is_instance_valid(me) and me.team == t
		for i in 4:
			var k := "%d:store:%d" % [t, i]
			if not my_team or mine.is_empty():
				out[k] = ["", DIM_C]
			elif int(mine[2]) < 0:
				out[k] = ["PICK (free)", OK_C]
			elif int(mine[2]) == i:
				out[k] = ["YOURS (tier %d)" % int(mine[3]), OK_C]
			elif int(mine[5]) > 0:
				out[k] = ["switch in %ds" % int(mine[5]), DIM_C]
			else:
				var sc: int = 0 if _cs.pick else SWITCH_COST * int(mine[3])
				out[k] = ["switch: %s" % ("free" if sc == 0 else "$%d" % sc), COST_C]
		var plots: Array = _cs.plots[t]
		for i in plots.size():
			var pl: Array = plots[i]
			var on := not pl.is_empty() and int(pl[1]) >= 0
			out["n:%d:up:%d" % [t, i]] = ["UPGRADE" if on else "", Color(1, 0.97, 0.9)]
			out["n:%d:send:%d" % [t, i]] = ["SEND" if on else "", Color(1, 0.97, 0.9)]
			if not on:
				out["%d:up:%d" % [t, i]] = ["", DIM_C]
				out["%d:send:%d" % [t, i]] = ["", DIM_C]
				continue
			var tier: int = pl[2]
			out["%d:up:%d" % [t, i]] = ["MAX" if tier >= 4 else "$%d / $%d" % [int(pl[3]), UP_COST[tier]], OK_C if tier >= 4 else COST_C]
			out["%d:send:%d" % [t, i]] = ["3x for $%d" % SEND_COST[tier], COST_C]
		for i in 4:
			var built: bool = _cs.tw[t][i]
			var c := int(TOWER_COST[TOWER_PLOTS[i][1]] * (0.75 if _cs.behind[t] else 1.0))
			out["%d:tower:%d" % [t, i]] = ["BUILT", OK_C] if built else ["$%d pot" % c, COST_C if pot_t >= c else DIM_C]
		var rl: int = _cs.rf[t]
		out["%d:reinforce" % t] = ["MAX", OK_C] if rl >= REINFORCE_COST.size() else ["$%d pot" % REINFORCE_COST[rl], COST_C if pot_t >= REINFORCE_COST[rl] else DIM_C]
		for j in 2:
			var key: String = ["whistle", "bell"][j]
			var cdv: int = _cs.sup[t][j]
			if cdv < 0:
				out["%d:%s" % [t, key]] = ["opens at 8:00", DIM_C]
			elif cdv > 0:
				out["%d:%s" % [t, key]] = ["ready in %ds" % cdv, DIM_C]
			else:
				out["%d:%s" % [t, key]] = ["$%d pot" % SUPER_COST[key], COST_C if pot_t >= SUPER_COST[key] else DIM_C]
		var spc: int = _cs.split[t]
		if spc > 0:
			out["%d:split" % t] = ["ready in %ds" % spc, DIM_C]
		elif pot_t < SPLIT_MIN:
			out["%d:split" % t] = ["needs $%d" % SPLIT_MIN, DIM_C]
		else:
			out["%d:split" % t] = ["+$%d each" % int(pot_t * SPLIT_SHARE / maxi(1, int(_cs.n[t]))), OK_C]
		var al: int = _cs.ar[t]
		out["%d:armor" % t] = ["MAX", OK_C] if al >= ARMOR_COST.size() else ["$%d pot" % ARMOR_COST[al], COST_C if pot_t >= ARMOR_COST[al] else DIM_C]
		var vl: int = _cs.vit[t]
		out["%d:vitamin" % t] = ["MAX", OK_C] if vl >= VITAMIN_COST.size() else ["$%d pot" % VITAMIN_COST[vl], COST_C if pot_t >= VITAMIN_COST[vl] else DIM_C]
		out["%d:shop" % t] = ["items for your kid", COST_C]
		var mc: int = _cs.merc[t]
		out["%d:merc" % t] = ["ready in %ds" % mc, DIM_C] if mc > 0 else ["$%d pot" % MERC_COST, COST_C if pot_t >= MERC_COST else DIM_C]
	return out


## Which station a kid stands on (client or server): [kind, index] or [].
func on_shop(p, t: int) -> bool:
	return _on(p, t, SHOP)


func pad_at(p, t: int) -> Array:
	if _on(p, t, SHOP):
		return ["shop", 0]
	for i in 4:
		if _on(p, t, STORE[i]):
			return ["store", i]
	if not _cs.is_empty():
		var plots: Array = _cs.plots[t]
		for i in plots.size():
			if plots[i].is_empty() or int(plots[i][1]) < 0:
				continue
			if _on(p, t, _upgrade_pad(t, i)):
				return ["up", i]
			if _on(p, t, _send_pad(t, i)):
				return ["send", i]
	for i in 4:
		if _on(p, t, TOWER_PLOTS[i][0], 1.2):
			return ["tower", i]
	for k in TEAM_PADS:
		if _on(p, t, TEAM_PADS[k][0]):
			return [k, 0]
	return []


## The HUD panel for the station you stand on: [title, colour, what it does, [[key, value, colour?]...],
## progress 0..1 (-1 = none), footer].
func client_pad_panel(me, mine: Array) -> Array:
	if _cs.is_empty() or me == null or me.team < 0:
		return []
	var t: int = me.team
	var pad := pad_at(me, t)
	if pad.is_empty():
		return []
	var use: String = game.hud.key_of("use") if game.hud != null else "E"
	var pot_t: int = _cs.pot[t]
	var wallet: int = int(mine[0]) if not mine.is_empty() else 0
	if pad[0] == "shop":
		return []    # (the shop has its own panel)
	var i: int = pad[1]
	var potrow := ["Team pot", "$%d" % pot_t, COST_C]
	match pad[0]:
		"store":
			var rows: Array = []
			for k in 4:
				var u: Dictionary = UNITS[i][k]
				var mark: bool = not mine.is_empty() and int(mine[2]) == i and int(mine[3]) == k + 1
				rows.append(["tier %d%s" % [k + 1, "  (you)" if mark else ""], u.name + (" (boss)" if k == 3 else ""), OK_C if mark else Color.WHITE])
			var foot := ""
			if mine.is_empty():
				foot = "You don't have a toy box (helping out)"
			elif int(mine[2]) < 0:
				foot = "%s: pick %s (free)" % [use, TREES[i]]
			elif int(mine[2]) == i:
				foot = "Your toy box makes these"
			else:
				var sc: int = 0 if _cs.pick else SWITCH_COST * int(mine[3])
				foot = "%s: switch to %s for %s, keep tier %d" % [use, TREES[i], "free" if sc == 0 else "$%d" % sc, int(mine[3])]
			return [TREES[i], TREE_COLORS[i], "%s%s. Your toy box sends a wave of these every few seconds." % [TREE_BLURB[i].left(1).to_upper(), TREE_BLURB[i].substr(1)], rows, -1.0, foot]
		"up":
			var pl: Array = _cs.plots[t][i]
			var tier: int = pl[2]
			var whose: String = "YOUR" if int(pl[4]) == me.peer_id else "%s'S" % str(pl[0]).to_upper()
			if tier >= 4:
				return ["UPGRADE (MAXED)", C_UP, "%s %s is tier 4: a boss every third wave." % [whose, TREES[pl[1]]], [["Now", UNITS[pl[1]][3].name]], 1.0, ""]
			return ["UPGRADE %s %s" % [whose, TREES[pl[1]]], C_UP, "Bigger toys from every wave. Anyone can chip in: {use} puts your wallet toward it.".replace("{use}", use),
				[["Now", "tier %d  %s" % [tier, UNITS[pl[1]][tier - 1].name]], ["Next", "tier %d  %s%s" % [tier + 1, UNITS[pl[1]][tier].name, " (boss)" if tier == 3 else ""], OK_C],
				["Paid so far", "$%d / $%d" % [int(pl[3]), UP_COST[tier]], COST_C], ["Your wallet", "$%d" % wallet]],
				float(pl[3]) / UP_COST[tier], "%s: put up to $%d in" % [use, mini(wallet, UP_COST[tier] - int(pl[3]))]]
		"send":
			var pl: Array = _cs.plots[t][i]
			var st: int = mini(int(pl[2]), 3)
			var cost: int = SEND_COST[int(pl[2])]
			return ["SEND", C_SEND, "Three extra toys march out right now, and your allowance goes up for the rest of the match.",
				[["You send", "3x %s" % UNITS[pl[1]][st - 1].name], ["Cost", "$%d (wallet)" % cost, COST_C], ["Allowance", "+$%s every 10 s" % str(snappedf(SEND_BONUS * PERSONAL, 0.1)), OK_C], ["Your wallet", "$%d" % wallet]],
				-1.0, ("%s: send" % use) if wallet >= cost else "Need $%d" % cost]
		"tower":
			var kind: String = TOWER_PLOTS[i][1]
			var c := int(TOWER_COST[kind] * (0.75 if _cs.behind[t] else 1.0))
			var role := "Pops toys in range; fliers take double. Shoots kids when no toys are near." if kind == "dart" else "Soaks and shoves back toys and kids around it (soft and electric toys hate it)."
			if _cs.tw[t][i]:
				return ["DART TOWER" if kind == "dart" else "SPRINKLER", C_TOWER, role, [["Status", "BUILT", OK_C]], -1.0, ""]
			return ["DART TOWER" if kind == "dart" else "SPRINKLER", C_TOWER, role, [["Cost", "$%d from the team pot" % c, COST_C], potrow], -1.0, ("%s: build it" % use) if pot_t >= c else "The pot needs $%d" % c]
	# Team pot pads.
	var col: Color = TEAM_PADS[pad[0]][1]
	var nm: String = TEAM_PADS[pad[0]][2]
	var rows: Array = []
	var desc := ""
	var foot := ""
	var cost := -1
	match pad[0]:
		"reinforce":
			var rl: int = _cs.rf[t]
			desc = "Fixes every wall on your clubhouse and makes them 25% tougher (3 levels)."
			rows.append(["Level", "%d / 3" % rl])
			if rl < 3:
				cost = REINFORCE_COST[rl]
		"whistle", "bell":
			var j := 0 if pad[0] == "whistle" else 1
			desc = "Freezes the other team's toys for 5 s." if j == 0 else "Your team's toys charge at 1.8x speed for 15 s."
			var cdv: int = _cs.sup[t][j]
			if cdv < 0:
				foot = "Unlocks 8 minutes in"
			elif cdv > 0:
				foot = "Ready in %d s" % cdv
			else:
				cost = SUPER_COST[pad[0]]
		"split":
			var share := int(pot_t * SPLIT_SHARE / maxi(1, int(_cs.n[t])))
			nm = "SPLIT THE POT"
			desc = "Half the team pot goes into every teammate's wallet, evenly (bots too)."
			rows.append(["Everyone gets", "+$%d" % share, OK_C])
			if int(_cs.split[t]) > 0:
				foot = "Ready in %d s" % int(_cs.split[t])
			elif pot_t < SPLIT_MIN:
				foot = "The pot needs $%d" % SPLIT_MIN
			else:
				foot = "%s: split it" % use
		"armor":
			var al: int = _cs.ar[t]
			desc = "Every toy your team makes from now on gets +20% HP per level (3 levels)."
			rows.append(["Level", "%d / 3  (+%d%%)" % [al, int(ARMOR_HP * al * 100)]])
			if al < ARMOR_COST.size():
				cost = ARMOR_COST[al]
		"vitamin":
			var vl: int = _cs.vit[t]
			desc = "Your team's kids get +25 max HP per level (bots +15), 3 levels."
			rows.append(["Kid HP", "%d" % int(KID_HP + VITAMIN_HP * vl)])
			if vl < VITAMIN_COST.size():
				cost = VITAMIN_COST[vl]
		"merc":
			desc = "%d tier-3 toys from a random toy box march out of your yard right now." % MERC_N
			if int(_cs.merc[t]) > 0:
				foot = "Ready in %d s" % int(_cs.merc[t])
			else:
				cost = MERC_COST
	if cost >= 0:
		rows.append(["Cost", "$%d from the team pot" % cost, COST_C])
		if foot == "":
			foot = ("%s: buy it" % use) if pot_t >= cost else "The pot needs $%d" % cost
	elif foot == "" and pad[0] != "split":
		foot = "Maxed out"
	rows.append(potrow)
	return [nm, col, desc, rows, -1.0, foot]


## Max HP as the client sees it (same rule as _max_hp, from the client state's vitamins level).
func client_max_hp(pid: int, t: int) -> int:
	var v: int = int(_cs.get("vit", [0, 0])[t]) if not _cs.is_empty() else 0
	var base: float = BOT_HP + 15.0 * v if pid < 0 else KID_HP + VITAMIN_HP * v
	var kp = _cs.get("k", {}).get(pid) if not _cs.is_empty() else null
	if kp is PackedByteArray and kp.size() >= 9:
		base += LunchCombat.HP_PER_LV * (int(kp[0]) - 1) * (0.5 if pid < 0 else 1.0)
		for i in range(9, kp.size()):
			if int(kp[i]) == LunchCombat.item_idx("helmet"):
				base += 40.0
	return int(base)


## The prompt pill only says what {use} does here: your wallet and allowance are in the HUD bar now.
func prompt_for(p) -> String:
	return _prompt_raw(p).strip_edges()


func _prompt_raw(p) -> String:
	if _cs.is_empty():
		return ""
	var t: int = p.team
	if t < 0:
		return ""
	var mine: Array = _cs.me.get(p.peer_id, [])
	var wal := "" if ui != null else ("$%d (+%d every 10 s)" % [mine[0], int(mine[1] * PERSONAL)] if not mine.is_empty() else "")
	var tree: int = mine[2] if not mine.is_empty() else -1
	var held = game.entities.get(p.net_flags >> 8) if (p.net_flags & 1) else null
	if held != null and is_instance_valid(held):
		if held.has_meta("lunch") or str(held.get("pname")).ends_with("LUNCH BOX"):
			if str(held.get("pname")).begins_with(TEAM_NAMES[1 - t]):
				return "=RUN IT TO YOUR PICNIC BLANKET! (heavy; a slap makes you drop it)"
		if str(held.get("pname")).begins_with(TEAM_NAMES[t]) and (str(held.get("pname")).ends_with("wall") or str(held.get("pname")).ends_with("door")):
			return "Carry it to a GAP in your clubhouse: it snaps in by itself"
	var pot_t: int = _cs.pot[t]
	if _on(p, t, SHOP):
		return "{rotate} next item   {use} buy   hold {sprint} + {use} sell"
	for i in 4:
		if _on(p, t, STORE[i]):
			if tree < 0:
				return "{use} PICK %s (%s)   %s" % [TREES[i], TREE_BLURB[i], wal]
			if tree == i:
				return "Your toy box makes %s   %s" % [TREES[tree], wal]
			if int(mine[5]) > 0:
				return "Re-tool ready in %d s" % int(mine[5])
			var sc: int = 0 if _cs.pick else SWITCH_COST * int(mine[3])
			return "{use} SWITCH to %s (%s): %s, keeps tier %d   %s" % [TREES[i], TREE_BLURB[i], "free" if sc == 0 else "$%d" % sc, int(mine[3]), wal]
	var plots: Array = _cs.plots[t]
	for i in plots.size():
		var pl: Array = plots[i]
		if pl.is_empty() or int(pl[1]) < 0:
			continue
		var whose: String = "your" if int(pl[4]) == p.peer_id else "%s's" % pl[0]
		var tier: int = pl[2]
		if _on(p, t, _upgrade_pad(t, i)):
			if tier >= 4:
				return "%s %s is maxed (tier 4)   %s" % [whose.capitalize(), TREES[pl[1]], wal]
			var cost: int = UP_COST[tier]
			return "{use} put money toward %s tier %d: %s ($%d/$%d)   %s" % [whose, tier + 1, UNITS[pl[1]][tier].name, pl[3], cost, wal]
		if _on(p, t, _send_pad(t, i)):
			var st: int = mini(tier, 3)
			return "{use} SEND 3x %s now ($%d, +$%d allowance for the rest of the game)   %s" % [UNITS[pl[1]][st - 1].name, SEND_COST[tier], int(SEND_BONUS * PERSONAL), wal]
	for i in 4:
		if _on(p, t, TOWER_PLOTS[i][0], 1.2):
			if _cs.tw[t][i]:
				return "Your %s guards this plot   %s" % ["dart tower" if TOWER_PLOTS[i][1] == "dart" else "sprinkler", wal]
			var c: int = int(TOWER_COST[TOWER_PLOTS[i][1]] * (0.75 if _cs.behind[t] else 1.0))
			return "{use} build a %s ($%d from the team pot, $%d in it)" % ["DART TOWER (anti-air)" if TOWER_PLOTS[i][1] == "dart" else "SPRINKLER (soaks + knockback)", c, pot_t]
	if _on(p, t, PAD_REINFORCE):
		var lv: int = _cs.rf[t]
		if lv >= 3:
			return "Walls fully reinforced"
		return "{use} REINFORCE + fix all walls ($%d team pot, $%d in it)" % [REINFORCE_COST[lv], pot_t]
	if _on(p, t, PAD_SPLIT):
		var share := int(pot_t * SPLIT_SHARE / maxi(1, int(_cs.n[t])))
		if int(_cs.split[t]) > 0:
			return "SPLIT THE POT: ready in %d s" % int(_cs.split[t])
		if pot_t < SPLIT_MIN:
			return "SPLIT THE POT needs $%d in the pot ($%d now)" % [SPLIT_MIN, pot_t]
		return "{use} SPLIT THE POT: $%d to every teammate's wallet (half the pot)" % share
	if _on(p, t, PAD_ARMOR):
		var al: int = _cs.ar[t]
		if al >= ARMOR_COST.size():
			return "TOY ARMOR is maxed (+%d%% toy HP)" % int(ARMOR_HP * al * 100)
		return "{use} TOY ARMOR %d: new toys get +%d%% HP ($%d team pot, $%d in it)" % [al + 1, int(ARMOR_HP * (al + 1) * 100), ARMOR_COST[al], pot_t]
	if _on(p, t, PAD_VITAMIN):
		var vl: int = _cs.vit[t]
		if vl >= VITAMIN_COST.size():
			return "KID VITAMINS maxed (%d HP)" % int(KID_HP + VITAMIN_HP * vl)
		return "{use} KID VITAMINS %d: your team's kids get %d HP ($%d team pot, $%d in it)" % [vl + 1, int(KID_HP + VITAMIN_HP * (vl + 1)), VITAMIN_COST[vl], pot_t]
	if _on(p, t, PAD_MERC):
		var mc: int = _cs.merc[t]
		if mc > 0:
			return "HIRE MERCS: ready in %d s" % mc
		return "{use} HIRE MERCS: %d tier-3 toys march out ($%d team pot, $%d in it)" % [MERC_N, MERC_COST, pot_t]
	for k in [[0, PAD_WHISTLE, "TEACHER'S WHISTLE: freeze their toys 5 s", "whistle"], [1, PAD_BELL, "RECESS BELL: your toys charge 15 s", "bell"]]:
		if _on(p, t, k[1]):
			var cdv: int = _cs.sup[t][k[0]]
			if cdv < 0:
				return "%s unlocks 8 minutes in" % k[2]
			if cdv > 0:
				return "%s: ready in %d s" % [k[2], cdv]
			return "{use} %s ($%d team pot, $%d in it)" % [k[2], SUPER_COST[k[3]], pot_t]
	if tree < 0 and _cs.pick:
		return "Go to the TOY STORE behind your clubhouse and pick a toy box ({use} on a pad)   %s" % wal
	if _cs.ls[1 - t] == 0:
		return "%s   {slap} toys for batteries. Break their walls, steal their LUNCH." % wal
	return wal


# ------------------------------------------------------------------ results

func _sad_lunch() -> String:
	return "%s %s %s" % [SAD_ADJ[randi() % SAD_ADJ.size()], SAD_FOOD[randi() % SAD_FOOD.size()], SAD_DETAIL[randi() % SAD_DETAIL.size()]]


func _humans(d: Dictionary) -> Dictionary:
	var out := {}
	for k in d:
		if int(k) > 0:
			out[k] = d[k]
	return out


func results_text() -> String:
	var lines: Array = []
	var w := _winner
	if w < 0:
		var a := _pieces_up(0)
		var b := _pieces_up(1)
		_tie_pieces = [a, b]
		w = 0 if a > b else (1 if b > a else -1)
		var by_hp := false
		if w < 0:   # same wall count: the sturdier clubhouse (more wall health left) wins
			var ha := _wall_hp(0)
			var hb := _wall_hp(1)
			if absf(ha - hb) >= 1.0:
				w = 0 if ha > hb else 1
				by_hp = true
		if by_hp:
			lines.append("THE BELL! %s WINS: same walls (%d each), but their clubhouse is in better shape" % [TEAM_NAMES[w], a])
		elif w >= 0:
			lines.append("THE BELL! %s WINS with more clubhouse standing (%d vs %d)" % [TEAM_NAMES[w], maxi(a, b), mini(a, b)])
		else:
			lines.append("THE BELL! A DRAW (%d walls each). Everyone eats their own sad lunch." % a)
	else:
		lines.append("%s WINS! %s" % [TEAM_NAMES[w], _win_text])
		lines.append("%s stole: %s." % [TEAM_NAMES[w], _sad_lunch()])
	if w >= 0:
		var ids: Array = []
		for pid in team_ids(w):
			if pid > 0:
				ids.append(pid)
		note_all(ids, "Lunch Wars win")
	lines.append("Toys made: RED %d, BLUE %d.  Walls torn off: RED %d, BLUE %d" % [toys_made[0], toys_made[1], walls_torn[0], walls_torn[1]])
	lines.append("")
	if thief_pid > 0:
		lines.append("Lunch thief: %s" % pname_of(thief_pid))
		note(thief_pid, "Lunch thief", "fame")
	award(lines, _humans(returns), "Recess monitor: %s (%d lunch returns)")
	var inc := {}
	for t in 2:
		for s in slots[t]:
			if not s.bot:
				inc[s.pid] = _allowance(t, s)
	award(lines, inc, "Tycoon: %s ($%d allowance)")
	award(lines, _humans(chipped), "Generous: %s ($%d chipped in)")
	award(lines, _humans(repairs), "Contractor: %s (%d walls taped back on)")
	award(lines, _humans(bot_kos), "Bot bully: %s (%d bots knocked out)")
	award(lines, _humans(toy_kills), "Toy breaker: %s (%d toys)")
	award(lines, _humans(drops), "Dropped the lunch: %s (%d times)", "shame")
	return "\n".join(PackedStringArray(lines))


# ------------------------------------------------------------------ labs (headless tests)

var _lab_done := false
var _lab_phase := 0
var _lab_clk := 0.0
var _lab_x := {}


func _lab_setup() -> void:
	if not Net.lab.begins_with("lunch"):
		return
	_lab_done = false
	match Net.lab:
		"lunch", "lunch_bots":
			_autopilot = true
			_econ = 4.0
			time_left = 150.0 if Net.lab == "lunch_bots" else 90.0
			if Net.lab == "lunch_bots" and OS.has_environment("LW_BOTS_T"):
				time_left = float(OS.get_environment("LW_BOTS_T"))   # 300 = a whole 20-minute match of income at 4x
		"lunch_6v6":
			_autopilot = true
			_econ = 4.0
			time_left = 60.0
			if OS.has_environment("LW_FULL"):   # a whole 20-minute match at the normal economy (run by hand)
				_econ = 1.0
				time_left = MATCH_TIME
		_:
			_quiet = true


func _lab_tick(dt: float) -> void:
	_lab_clk += dt
	var host = game.players_by_peer.get(1)
	match Net.lab:
		"lunch", "lunch_bots":
			lab_m["toys_now"] = supply[0] + supply[1]
			if OS.has_environment("LW_DEBUG") and fmod(_clock, 10.0) < dt:
				var hist := {}
				var xs: Array = []
				for t in 2:
					for s in slots[t]:
						var br: Dictionary = s.brain
						hist[br.get("do", "?")] = hist.get(br.get("do", "?"), 0) + 1
						var bp = game.players_by_peer.get(s.pid)
						if bp != null:
							xs.append("%d:%.0f,%.0f/%d" % [t, bp.global_position.x, bp.global_position.z, int(kid_hp.get(s.pid, 0))])
				print("DBG t=%.0f do=%s kids=%s sup=%s pot=%s" % [_clock, hist, " ".join(PackedStringArray(xs)), supply, pot])
			if time_left <= 0.0 or _winner >= 0:
				var tiers: Array = []
				for t in 2:
					for s in slots[t]:
						tiers.append(s.tier)
				lab_m["tiers"] = tiers
				lab_m["made"] = toys_made.duplicate()
				lab_m["broken"] = toys_broken.duplicate()
				lab_m["walls"] = [_pieces_up(0), _pieces_up(1)]
				lab_m["torn"] = walls_torn.duplicate()
				lab_m["steal_tries"] = steal_tries.duplicate()
				lab_m["winner"] = _winner
				lab_m["peak"] = _peak_toys.duplicate()
				lab_m["kos"] = kid_kos.size()
				lab_m["repairs"] = repairs.values().reduce(func(a, b): return a + b, 0)
				lab_m["towers"] = 8 - towers[0].count(null) - towers[1].count(null)
				lab_m["reinforce"] = reinforce.duplicate()
				lab_m["pot"] = [int(pot[0]), int(pot[1])]
				lab_m["t"] = _clock
				lab_m["combat_q_e_buys_avglv_maxlv"] = combat.summary()
				lab_m["team_kos"] = team_kos.duplicate()
				# Wallet vs pot: average wallet per player and average/peak pot (sampled every allowance tick),
				# and how much of each went in and got spent.
				for t in 2:
					var m: Dictionary = econ_m[t]
					var k: String = ["red_", "blue_"][t]
					lab_m[k + "wallet_avg"] = int(m.w_sum / maxi(1, m.n))
					lab_m[k + "pot_avg"] = int(m.p_sum / maxi(1, m.n))
					lab_m[k + "pot_max"] = int(m.p_max)
					lab_m[k + "in_w_p"] = [int(m.w_in), int(m.p_in)]
					lab_m[k + "spent_w_p"] = [int(m.w_spent), int(m.p_spent)]
				_lab_done = true
				lab_report()
		"lunch_6v6":
			var us := Time.get_ticks_usec()
			lab_m["_n"] = lab_m.get("_n", 0) + 1
			if _lab_clk > 1.0 and _lab_phase == 0 and not OS.has_environment("LW_FULL"):
				_lab_phase = 1
				for t in 2:
					for s in slots[t]:
						if s.tree < 0:
							_pick(t, s, _missing_tree(t))
						s.tier = 3
			if time_left <= 0.0 or _winner >= 0:
				lab_m["slots"] = [slots[0].size(), slots[1].size()]
				lab_m["winner"] = _winner
				lab_m["tiers"] = slots[0].map(func(q): return q.tier) + slots[1].map(func(q): return q.tier)
				lab_m["reinforce"] = reinforce.duplicate()
				lab_m["armor_vit"] = [armor.duplicate(), vitamins.duplicate()]
				lab_m["team_kos"] = team_kos.duplicate()
				lab_m["combat_q_e_buys_avglv_maxlv"] = combat.summary()
				lab_m["walls"] = [_pieces_up(0), _pieces_up(1)]
				lab_m["torn"] = walls_torn.duplicate()
				lab_m["steal_tries"] = steal_tries.duplicate()
				lab_m["pushes"] = [_push[0].get("pushes", 0), _push[1].get("pushes", 0)]
				lab_m["repairs"] = repairs.values().reduce(func(a, b): return a + b, 0)
				lab_m["win_by"] = _win_text if _winner >= 0 else ("walls" if _pieces_up(0) != _pieces_up(1) else "tie")
				# Health bars: what the 4 Hz client state costs, and the floating bars the host's UI drew for hurt kids.
				lab_m["cs_dict_bytes"] = var_to_bytes(_cs).size()     # (the old wire format)
				lab_m["cs_bytes"] = int((int(_net_stat.fast) + int(_net_stat.slow)) / maxi(1, int(_net_stat.n)))
				lab_m["cs_key_max"] = _net_stat.key_max
				lab_m["hurt"] = (_cs.get("hp", {}) as Dictionary).size()
				var shown := 0
				if ui != null:
					for pid in ui._bars:
						if (ui._bars[pid].root as Node3D).visible:
							shown += 1
				lab_m["hp_bars"] = shown
				lab_m["peak"] = _peak_toys.duplicate()
				lab_m["ents"] = game.entities.size()
				lab_m["fps"] = Engine.get_frames_per_second()
				lab_m["t"] = _clock
				_lab_done = true
				lab_report()
		"lunch_pick":
			_lab_pick(host)
		"lunch_siege":
			_lab_siege()
		"lunch_heist":
			_lab_heist(host, dt)
		"lunch_repair":
			_lab_repair(host)
		"lunch_tower":
			_lab_tower(host)
		"lunch_net":
			_lab_net(dt)
		"lunch_pot":
			_lab_pot(host)
		"lunch_combat":
			_lab_combat(host)
		"lunch_steal":
			_lab_steal(host, dt)


## BLUE marches tier-1/2 toys and a boss on RED's yard: RED has a dart tower and a sprinkler.
## Towers should break toys; the rest should open RED's walls.
func _lab_siege() -> void:
	match _lab_phase:
		0:
			if _lab_clk > 0.5:
				_build_tower(0, 0)
				_build_tower(0, 3)
				for i in 8:
					_spawn_toy(1, 0, 1, _at(0, Vector2(24 + (i % 4) * 1.2, -2 + (i / 4) * 1.5)), -1)
				for i in 4:
					_spawn_toy(1, 0, 2, _at(0, Vector2(20 + i * 1.2, 2)), -1)
				_spawn_toy(1, 1, 4, _at(0, Vector2(18, 0)), -1)
				for id in toys:
					toys[id].wp = 2
				_lab_phase = 1
				_lab_clk = 0.0
		1:
			if _lab_clk > 45.0 or _pieces_up(0) <= pieces[0].size() - 3:
				lab_m["walls_left"] = _pieces_up(0)
				lab_m["broken"] = toys_broken[1]
				lab_m["towers_left"] = 2 - towers[0].count(null) + 2
				lab_m["alive"] = toys.size()
				lab_m["t"] = _lab_clk
				_lab_done = true
				lab_report()


## Pick a tree on the store pad, fund tier 2 (two presses: half from a bot "teammate"), send a wave.
func _lab_pick(host) -> void:
	var s = _slot_of(1)
	match _lab_phase:
		0:
			if _lab_clk > 0.5:
				respawn(host, _at(0, STORE[2], 1.0))
				_lab_phase = 1
				_lab_clk = 0.0
		1:
			game.inputs[1] = {"m": Vector2.ZERO, "b": 8 if _lab_clk > 0.4 and _lab_clk < 0.5 else 0}
			if _lab_clk > 0.8:
				lab_m["tree"] = TREES[s.tree] if s.tree >= 0 else "none"
				s.wallet = 40.0
				respawn(host, _at(0, _upgrade_pad(0, s.plot), 1.0))
				_lab_phase = 2
				_lab_clk = 0.0
		2:
			game.inputs[1] = {"m": Vector2.ZERO, "b": 8 if (_lab_clk > 0.3 and _lab_clk < 0.4) or (_lab_clk > 0.7 and _lab_clk < 0.8) else 0}
			if _lab_clk > 0.5 and _lab_clk < 0.6:
				lab_m["funded_after_40"] = s.funded
				s.wallet = 100.0
			if _lab_clk > 1.2:
				lab_m["tier"] = s.tier
				lab_m["wallet_left"] = s.wallet
				respawn(host, _at(0, _send_pad(0, s.plot), 1.0))
				lab_m["_sup0"] = supply[0]
				lab_m["_bonus0"] = s.bonus
				_lab_phase = 3
				_lab_clk = 0.0
		3:
			game.inputs[1] = {"m": Vector2.ZERO, "b": 8 if _lab_clk > 0.4 and _lab_clk < 0.5 else 0}
			if _lab_clk > 1.0:
				lab_m["sent_supply"] = supply[0] - int(lab_m["_sup0"])
				lab_m["bonus"] = s.bonus - float(lab_m["_bonus0"])
				lab_m["allowance"] = _allowance(0, s)
				# Re-tool after the pick phase: BLOCKS, keeps tier 2, costs $30; a second switch right away is on cooldown.
				_clock = maxf(_clock, PICK_TIME + 1.0)
				s.wallet = 100.0
				respawn(host, _at(0, STORE[0], 1.0))
				_lab_phase = 4
				_lab_clk = 0.0
		4:
			game.inputs[1] = {"m": Vector2.ZERO, "b": 8 if (_lab_clk > 0.4 and _lab_clk < 0.5) else 0}
			if _lab_clk > 0.8:
				lab_m["switched_to"] = TREES[s.tree]
				lab_m["switch_paid"] = 100.0 - s.wallet
				lab_m["tier_kept"] = s.tier
				respawn(host, _at(0, STORE[3], 1.0))
				_lab_phase = 5
				_lab_clk = 0.0
		5:
			game.inputs[1] = {"m": Vector2.ZERO, "b": 8 if (_lab_clk > 0.4 and _lab_clk < 0.5) else 0}
			if _lab_clk > 0.8:
				lab_m["cooldown_held"] = TREES[s.tree] == "BLOCKS"
				lab_m["ok"] = lab_m.tier == 2 and lab_m.switched_to == "BLOCKS" and int(lab_m.switch_paid) == SWITCH_COST * 2 and lab_m.tier_kept == 2 and lab_m.cooldown_held
				_lab_done = true
				lab_report()


## Rip BLUE's door off, start next to BLUE's lunch, grab it and carry it home through the door and down the road.
func _lab_heist(host, dt: float) -> void:
	var ln = lunch[1]
	match _lab_phase:
		0:
			if _lab_clk > 0.5:
				for i in pieces[1].size():
					if pieces[1][i].door:
						_damage_piece(1, i, 99999.0, 0)
				# Freeze every toy factory out of it: just the carry.
				respawn(host, _at(1, HOME + Vector2(-0.9, 0), 1.0))
				host.facing = Vector3(1, 0, 0)
				_lab_phase = 1
				_lab_clk = 0.0
		1:
			var to: Vector3 = ln.global_position - host.global_position
			game.inputs[1] = {"m": Vector2.ZERO, "a": Vector3(to.x, 0, to.z).normalized(), "b": 2}
			if host.grab_target == ln:
				lab_m["grabbed"] = true
				_lab_phase = 2
				_lab_clk = 0.0
				_lab_x["start"] = host.global_position
			elif _lab_clk > 3.0:
				lab_m["grabbed"] = false
				_lab_done = true
				lab_report()
		2:
			var goal := _bot_route(host.global_position, _at(0, TABLE))
			if host.global_position.x > HOME.x - CLUB - 0.5:
				goal = _at(1, Vector2(HOME.x - CLUB - 2.0, 0))
			var to2: Vector3 = goal - host.global_position
			game.inputs[1] = {"m": Vector2(to2.x, to2.z).normalized(), "a": Vector3(to2.x, 0, to2.z).normalized(), "b": 2}
			if OS.has_environment("LW_DEBUG") and fmod(_lab_clk, 2.0) < dt:
				print("DBG t=%.1f pos=%s goal=%s v=%.2f lunch=%s held=%s" % [_lab_clk, host.global_position, goal, host.linear_velocity.length(), ln.global_position, host.grab_target == ln])
			if _lab_clk > 8.0 and _lab_clk < 8.0 + dt * 1.5:
				lab_m["carry_speed"] = Vector2(host.linear_velocity.x, host.linear_velocity.z).length()
			if _winner >= 0 or _lab_clk > 70.0:
				lab_m["winner"] = _winner
				lab_m["thief"] = thief_pid
				lab_m["carry_time"] = _lab_clk
				lab_m["state"] = lunch_state[1]
				_lab_done = true
				lab_report()


## Knock a RED wall off, pick it up and walk it back to the gap: it should snap in.
func _lab_repair(host) -> void:
	match _lab_phase:
		0:
			if _lab_clk > 0.5:
				_damage_piece(0, 6, 99999.0, 1)   # back-side north piece
				_lab_phase = 1
				_lab_clk = 0.0
		1:
			if _lab_clk > 2.0:
				var e = game.entities.get(pieces[0][6].eid)
				_lab_x["piece"] = e
				lab_m["fell_dist"] = e.global_position.distance_to(pieces[0][6].pos)
				respawn(host, e.global_position + (e.global_position - _at(0, HOME, 1.0)).normalized() * 1.2 + Vector3.UP * 0.2)
				_lab_phase = 2
				_lab_clk = 0.0
		2:
			var e = _lab_x["piece"]
			if not is_instance_valid(e):
				_lab_phase = 4
				return
			var to: Vector3 = e.global_position - host.global_position
			game.inputs[1] = {"m": Vector2.ZERO, "a": Vector3(to.x, 0, to.z).normalized(), "b": 2}
			if host.grab_target == e:
				_lab_phase = 3
				_lab_clk = 0.0
			elif _lab_clk > 3.0:
				lab_m["grabbed"] = false
				_lab_done = true
				lab_report()
		3:
			var gap: Vector3 = pieces[0][6].pos
			var out := (gap - _at(0, HOME, 1.1))
			out.y = 0.0
			var goal := gap + out.normalized() * 0.9
			var to2: Vector3 = goal - host.global_position
			game.inputs[1] = {"m": Vector2(to2.x, to2.z).normalized() * (1.0 if to2.length() > 0.4 else 0.0), "a": -out.normalized(), "b": 2}
			if _pieces_up(0) == pieces[0].size():
				_lab_phase = 4
			elif _lab_clk > 15.0:
				lab_m["snapped"] = false
				_lab_done = true
				lab_report()
		4:
			lab_m["snapped"] = _pieces_up(0) == pieces[0].size()
			lab_m["repairs"] = repairs.get(1, 0)
			lab_m["hp"] = pieces[0][6].hp / pieces[0][6].max
			_lab_done = true
			lab_report()


## Stand on the back-alley dart plot (hedge side), build the tower, then walk out north and south past it.
## RED with the host, then BLUE with a bot body (mirror check).
func _lab_tower(host) -> void:
	var t: int = _lab_x.get("t", 0)
	var p = host if t == 0 else game.players_by_peer.get(slots[1][0].pid)
	if p == null:
		return
	var pl: Vector2 = TOWER_PLOTS[2][0]
	var pre := "red_" if t == 0 else "blue_"
	match _lab_phase:
		0:
			if _lab_clk > 0.5:
				pot[t] = 200.0
				respawn(p, _at(t, pl + Vector2(-0.7, 0.2), 1.0))
				_lab_phase = 1
				_lab_clk = 0.0
		1:
			game.inputs[p.peer_id] = {"m": Vector2.ZERO, "b": 8 if _lab_clk > 0.3 and _lab_clk < 0.4 else 0}
			if _lab_clk > 1.0:
				lab_m[pre + "built"] = towers[t][2] != null
				lab_m[pre + "off_plot"] = snappedf(Vector2(p.global_position.x, p.global_position.z).distance_to(Vector2(_at(t, pl).x, _at(t, pl).z)), 0.01)
				# Out north, then back south squeezing between the tower and the hedge (the old trap), into the alley.
				var gap_x: float = (30.3 + pl.x - 0.45) * 0.5
				_lab_x["goals"] = [_at(t, Vector2(33.0, -7.8)), _at(t, Vector2(gap_x, -10.6)), _at(t, Vector2(gap_x, -13.4)), _at(t, Vector2(32.0, -15.8))]
				_lab_x["gi"] = 0
				_lab_phase = 2
				_lab_clk = 0.0
		2:
			var goals: Array = _lab_x["goals"]
			var gi: int = _lab_x["gi"]
			var g: Vector3 = goals[gi]
			var to := Vector3(g.x - p.global_position.x, 0, g.z - p.global_position.z)
			game.inputs[p.peer_id] = {"m": Vector2(to.x, to.z).normalized(), "a": to.normalized(), "b": 0}
			if to.length() < 0.6 or _lab_clk > 8.0:
				var key: String = pre + ("north" if gi == 0 else "south")
				var took := snappedf(_lab_clk, 0.1) if to.length() < 0.6 else -1.0
				lab_m[key] = took if gi < 2 else (-1.0 if took < 0.0 or float(lab_m[key]) < 0.0 else float(lab_m[key]) + took)
				_lab_clk = 0.0
				if gi < goals.size() - 1:
					_lab_x["gi"] = gi + 1
				elif t == 0:
					_lab_x["t"] = 1
					_lab_phase = 0
				else:
					var ok := true
					for k in ["red_", "blue_"]:
						ok = ok and bool(lab_m.get(k + "built", false)) and float(lab_m.get(k + "north", -1)) > 0.0 and float(lab_m.get(k + "south", -1)) > 0.0
					lab_m["ok"] = ok
					_lab_done = true
					lab_report()


## Network cost of a full field: a real headless client joins over ENet, both teams are topped up to
## LW_NET_TOYS toys (default 80) marching down both lanes, and we count what the server sends for 10 s.
var _lab_kids: Array = []


func _lab_net(dt: float) -> void:
	var want := int(OS.get_environment("LW_NET_TOYS")) if OS.has_environment("LW_NET_TOYS") else 80
	match _lab_phase:
		0:
			if _lab_clk > 0.5:
				var args := PackedStringArray(["--headless", "--path", ProjectSettings.globalize_path("res://"), "--",
					"--join=127.0.0.1", "--port=%d" % Net._port, "--name=NetLab"])
				var kid := OS.create_process(OS.get_executable_path(), args)
				if kid > 0:
					_lab_kids.append(kid)
				_lab_phase = 1
				_lab_clk = 0.0
		1:
			if Net.players.size() >= 2 and _lab_clk > 4.0:
				_lab_phase = 2
				_lab_clk = 0.0
			elif _lab_clk > 30.0:
				lab_m["ok"] = false
				lab_m["why"] = "client never joined"
				_lab_net_end()
		2, 3:
			for t in 2:
				var n := 0
				for id in toys:
					if toys[id].t == t:
						n += 1
				var k := 0
				while n < want and k < 12:
					var tree := (n + k) % 4
					var tier := 2 if n % 3 == 0 else 1
					var lane_x := randf_range(10.0, 26.0)
					_spawn_toy(t, tree, tier, _at(t, Vector2(lane_x, randf_range(-3, 3) if k % 3 else ALLEY_Z)), -1)
					n += 1
					k += 1
			if _lab_phase == 2 and _lab_clk > 4.0:
				_lab_phase = 3
				_lab_clk = 0.0
				_lab_x["b0"] = _enet_sent()
			elif _lab_phase == 3:
				lab_m["_n"] = int(lab_m.get("_n", 0)) + 1
				lab_m["_toys"] = int(lab_m.get("_toys", 0)) + toys.size()
				lab_m["_phys"] = float(lab_m.get("_phys", 0.0)) + Performance.get_monitor(Performance.TIME_PHYSICS_PROCESS) * 1000.0
				lab_m["_mode"] = float(lab_m.get("_mode", 0.0)) + _tick_us / 1000.0
				if _lab_clk > 10.0:
					var clients := maxi(1, Net.players.size() - 1)
					lab_m["cs_dict_bytes"] = var_to_bytes(_cs).size()     # (the old wire format, one update)
					lab_m["cs_bytes"] = int((int(_net_stat.fast) + int(_net_stat.slow)) / maxi(1, int(_net_stat.n)))
					lab_m["cs_key_max"] = _net_stat.key_max
					lab_m["toys"] = int(lab_m["_toys"]) / maxi(1, int(lab_m["_n"]))
					lab_m["bytes_per_s_per_player"] = int((_enet_sent() - int(_lab_x["b0"])) / _lab_clk / clients)
					lab_m["ents"] = game.entities.size()
					lab_m["phys_ms"] = float(lab_m["_phys"]) / maxi(1, int(lab_m["_n"]))
					lab_m["mode_ms"] = float(lab_m["_mode"]) / maxi(1, int(lab_m["_n"]))
					lab_m["ok"] = true
					_lab_net_end()


var _bw_total := 0


func _enet_sent() -> int:
	var mp = multiplayer.multiplayer_peer
	if mp is ENetMultiplayerPeer and mp.host != null:
		_bw_total += mp.host.pop_statistic(ENetConnection.HOST_TOTAL_SENT_DATA)
	return _bw_total


func _lab_net_end() -> void:
	for k in _lab_kids:
		OS.kill(k)
	_lab_kids.clear()
	_lab_done = true
	lab_report()


## The newer pot buys, pressed by the host on RED's pads: SPLIT THE POT (and its cooldown), TOY ARMOR,
## KID VITAMINS, HIRE MERCS.
func _lab_pot(host) -> void:
	var s = _slot_of(1)
	var steps := [PAD_SPLIT, PAD_SPLIT, PAD_ARMOR, PAD_VITAMIN, PAD_MERC]
	var i: int = _lab_phase
	if i >= steps.size():
		var share := floori(200.0 * SPLIT_SHARE / slots[0].size())
		var ok: bool = int(lab_m.split_each) == share and is_equal_approx(float(lab_m.pot_after_split), 200.0 - share * slots[0].size()) and lab_m.split_again_blocked \
			and armor[0] == 1 and vitamins[0] == 1 and int(lab_m.kid_max) == int(KID_HP + VITAMIN_HP) and int(lab_m.mercs) >= MERC_N \
			and float(lab_m.merc_toy_hp) > float(lab_m.merc_base_hp)
		lab_m["ok"] = ok
		_lab_done = true
		lab_report()
		return
	if _lab_clk < 0.01 or host == null or s == null:
		return
	if _lab_x.get("at", -1) != i:
		_lab_x["at"] = i
		respawn(host, _at(0, steps[i], 1.0))
		match i:
			0:
				pot[0] = 200.0
				for q in slots[0]:
					q.wallet = 0.0
			2:
				pot[0] = 1000.0
			4:
				_clock = maxf(_clock, MERC_AT + 1.0)
				_lab_x["sup"] = supply[0]
	game.inputs[1] = {"m": Vector2.ZERO, "b": 8 if _lab_clk > 0.3 and _lab_clk < 0.4 else 0}
	if _lab_clk > 0.7:
		match i:
			0:
				lab_m["split_each"] = int(s.wallet)
				lab_m["pot_after_split"] = pot[0]
			1:
				lab_m["split_again_blocked"] = int(s.wallet) == int(lab_m.split_each)
			3:
				lab_m["kid_max"] = _max_hp(1)
			4:
				var n := 0
				var hp := 0.0
				var base := 0.0
				for id in toys:
					if toys[id].t == 0:
						n += 1
						hp = toys[id].max
						base = float(toys[id].u.hp)
				lab_m["mercs"] = n
				lab_m["merc_toy_hp"] = hp
				lab_m["merc_base_hp"] = base
		_lab_phase += 1
		_lab_clk = 0.0


## Combat phase 1, through the real buttons where there is one:
##   E off-pad = BELLY FLOP (damage, cooldown, energy; a second press on cooldown does nothing),
##   Q = the SODA GEYSER (SCIENCE KIT) on a toy in front, the SNACK SHACK (Q picks, E buys; too poor = refused,
##   twice = refused, 7th item = refused), a level up (+HP, a point, Shift+Q ranks Q up) and the nap timer.
func _lab_combat(host) -> void:
	var s = _slot_of(1)
	if host == null or s == null:
		return
	var c = combat
	var d: Dictionary = c.kid(1)
	var here := _at(0, Vector2(40.0, -5.0), 1.0)
	match _lab_phase:
		0:
			if _lab_clk > 0.5:
				if s.tree < 0:
					_pick(0, s, 2)
				respawn(host, here)
				for i in 3:
					var a := TAU * i / 3.0
					_spawn_toy(1, 0, 1, here + Vector3(cos(a), -1.0, sin(a)) * 1.6, -1)
				for id in toys:
					toys[id].b.set_meta("glued", _clock + 999.0)
				_lab_x["hp0"] = _toy_hps()
				_lab_phase = 1
				_lab_clk = 0.0
		1:   # E twice: one flop, the second is on cooldown
			game.inputs[1] = {"m": Vector2.ZERO, "b": 8 if (_lab_clk > 0.2 and _lab_clk < 0.25) or (_lab_clk > 0.5 and _lab_clk < 0.55) else 0}
			if _lab_clk > 0.8:
				var h0: Array = _lab_x["hp0"]
				var h1 := _toy_hps()
				lab_m["flop_dmg"] = h0[0] - h1[0]
				lab_m["flop_hits"] = h1.size()
				lab_m["flop_cd"] = snappedf(float(d.cde), 0.1)
				lab_m["energy_after_flop"] = int(d.en)
				# Geyser: one fresh toy 2 m straight ahead.
				for id in toys.keys():
					_kill_toy(id, 0, 0, false)
				host.facing = Vector3(1, 0, 0)
				respawn(host, here)
				_spawn_toy(1, 0, 1, here + Vector3(2.0, -0.6, 0), -1)
				for id in toys:
					toys[id].b.set_meta("glued", _clock + 999.0)
				_lab_x["hp0"] = _toy_hps()
				_lab_phase = 2
				_lab_clk = 0.0
		2:
			game.inputs[1] = {"m": Vector2.ZERO, "a": Vector3(1, 0, 0), "b": 64 if _lab_clk > 0.2 and _lab_clk < 0.25 else 0}
			if _lab_clk > 0.6:
				var h0: Array = _lab_x["hp0"]
				var h1 := _toy_hps()
				lab_m["geyser_dmg"] = (h0[0] - h1[0]) if not h1.is_empty() else h0[0]
				lab_m["geyser_cd"] = snappedf(float(d.cdq), 0.1)
				for id in toys.keys():
					_kill_toy(id, 0, 0, false)
				s.wallet = 50.0
				d.sel = 0
				respawn(host, _at(0, SHOP, 1.0))
				_lab_phase = 3
				_lab_clk = 0.0
		3:   # shop: Q once (FOAM BAT), E with $50 (refused), then $200 and E (bought), E again (refused)
			var b := 0
			if _lab_clk > 0.2 and _lab_clk < 0.25:
				b = 64
			elif (_lab_clk > 0.5 and _lab_clk < 0.55) or (_lab_clk > 1.1 and _lab_clk < 1.15) or (_lab_clk > 1.5 and _lab_clk < 1.55):
				b = 8
			game.inputs[1] = {"m": Vector2.ZERO, "b": b}
			if _lab_clk > 0.8 and not lab_m.has("poor_refused"):
				lab_m["poor_refused"] = not c.has_item(1, "bat") and s.wallet < 90.0
				s.wallet = 200.0
			if _lab_clk > 1.8:
				lab_m["bought"] = c.has_item(1, "bat")
				lab_m["wallet_after"] = int(s.wallet)
				lab_m["twice_refused"] = (d.items as Array).count("bat") == 1
				s.wallet = 9999.0
				for key in ["noodle", "helmet", "juice", "socks", "drink"]:
					c.buy(1, key)
				lab_m["seventh"] = c.buy(1, "piggy")
				lab_m["slots"] = (d.items as Array).size()
				lab_m["helmet_hp"] = _max_hp(1)
				# Level up: 120 XP = level 2, a point; Shift+Q puts it in the signature.
				var hp0 := _max_hp(1)
				c.give_xp(1, 120.0)
				lab_m["level"] = d.lv
				lab_m["lv_hp"] = _max_hp(1) - hp0
				respawn(host, here)
				_lab_phase = 4
				_lab_clk = 0.0
		4:
			game.inputs[1] = {"m": Vector2.ZERO, "b": (64 | 16) if _lab_clk > 0.2 and _lab_clk < 0.25 else 0}
			if _lab_clk > 0.5:
				lab_m["q_rank"] = d.rq
				lab_m["points_left"] = d.pts
				_hurt_kid(host, 99999.0, 1, -1)
				lab_m["nap"] = snappedf(float(nap_until.get(1, 0.0)) - _clock, 0.01)
				lab_m["pack_bytes"] = c.pack(1).size()
				# Abilities vs walls: a flop 1 m outside BLUE's door hits the door and both front walls next to it;
				# a bash facing the door hits only the door.
				var at := _at(1, Vector2(HOME.x - CLUB - 1.0, 0.0))
				var hp_door: float = pieces[1][1].hp
				lab_m["wall_flop_hits"] = hit_buildings(0, at, Vector3.FORWARD, float(LunchCombat.FLOP.r), 180.0, 12.0, 99)
				lab_m["wall_bash_hits"] = hit_buildings(0, at, Vector3(1, 0, 0), 4.0, 40.0, 25.0, 1)
				lab_m["door_dmg"] = snappedf(hp_door - float(pieces[1][1].hp), 0.1)
				var ok: bool = int(lab_m.wall_flop_hits) == 3 and int(lab_m.wall_bash_hits) == 1 and is_equal_approx(float(lab_m.door_dmg), 37.0) and  int(lab_m.flop_dmg) == 20 and int(lab_m.flop_hits) == 3 and float(lab_m.flop_cd) > 8.0 and int(lab_m.energy_after_flop) < 75 \
					and int(lab_m.geyser_dmg) == 15 and float(lab_m.geyser_cd) > 11.0 \
					and lab_m.poor_refused and lab_m.bought and int(lab_m.wallet_after) == 110 and lab_m.twice_refused \
					and lab_m.seventh == "slots full" and int(lab_m.slots) == 6 \
					and int(lab_m.level) == 2 and is_equal_approx(float(lab_m.lv_hp), 12.0) and int(lab_m.q_rank) == 2 and int(lab_m.points_left) == 0 \
					and absf(float(lab_m.nap) - (NAP + 1.5) * 0.65) < 0.05
				lab_m["ok"] = ok
				_lab_done = true
				lab_report()


## A bot push that reaches BLUE's yard with BLUE's door broken, 7+ minutes in: the host (on the bot brain)
## should go in through the gap, grab the lunch and carry it home. (No other bots, no toys.)
func _lab_steal(host, dt: float) -> void:
	var s = _slot_of(1)
	if host == null or s == null:
		return
	match _lab_phase:
		0:
			if _lab_clk > 0.5:
				if s.tree < 0:
					_pick(0, s, 0)
				# The door and the walls either side of it: their slabs fall out in front, in the thief's way.
				for i in 3:
					_damage_piece(1, i, 99999.0, 0)
				_lab_phase = 5
		5:
			if _lab_clk > 3.0:
				_clock = maxf(_clock, STEAL_AT + 1.0)
				respawn(host, _at(1, Vector2(41.6, 4.6), 1.0))     # (the clubhouse corner, where thieves got stuck)
				_push[0] = {}
				_push_tick(0)
				_push[0].on = true
				_push[0].until = _clock + 999.0
				_push[0].start = _clock
				_lab_phase = 1
				_lab_clk = 0.0
		1:
			_push_tick(0)
			_bot(0, s, dt)
			if OS.has_environment("LW_DEBUG") and fmod(_lab_clk, 1.0) < dt:
				print("DBG t=%.1f do=%s pos=%s lunch=%s state=%d held=%s" % [_lab_clk, s.brain.get("do", ""), host.global_position, lunch[1].global_position, lunch_state[1], host.grab_target])
			if lunch_state[1] == 1 and not lab_m.has("grab_t"):
				lab_m["grab_t"] = snappedf(_lab_clk, 0.1)
			if _winner >= 0 or _lab_clk > 90.0:
				lab_m["winner"] = _winner
				lab_m["t"] = snappedf(_lab_clk, 0.1)
				lab_m["ok"] = _winner == 0 and lab_m.has("grab_t")
				_lab_done = true
				lab_report()


func _toy_hps() -> Array:
	var out: Array = []
	for id in toys:
		out.append(snappedf(toys[id].hp, 0.1))
	return out


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## Your own clubhouse (beside the lunch pedestal), else the nap tent. Not while carrying a lunch box, and
## not right after getting hurt (home heals: that would be a free escape).
func unstuck_point(p) -> Vector3:
	var t: int = teams.get(p.peer_id, 0)
	return safe_spot(p, [_at(t, HOME + Vector2(-1.8, 1.6), 1.2), _at(t, HOME + Vector2(-1.8, -1.6), 1.2), _at(t, HOME + Vector2(1.8, 0), 1.2), _at(t, NAP_TENT, 1.2)])


func unstuck_allowed(p) -> String:
	if p.peer_id in lunch_carriers[0] or p.peer_id in lunch_carriers[1]:
		return "Not while you're carrying a lunch box!"
	if kid_hurt.has(p.peer_id) and _clock - float(kid_hurt[p.peer_id]) < 4.0:
		return "You just got hit: no free trips home."
	return ""
