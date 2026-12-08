extends "res://scripts/modes/mode.gd"
## LUNCH WARS (Teams, the long "main event", 20 min): a MOBA with a bit of economy (the rework in
## docs/designs/lunch_wars_moba.md; DESIGN.md section 11).
##
## Pick a kid hero at the HERO LOCKERS (aim + {grab}). Waves of toys walk out of both teams' TOY CHESTS down the
## MAIN ROAD and the BACK ALLEY every 30 s and fight. Each lane has 2 towers a side (OUTER, INNER) and every
## clubhouse a ROOF SPRINKLER. Take a lane's 2 towers (the lane is BROKEN), then break the clubhouse walls,
## then steal their LUNCH and carry it to your PICNIC BLANKET. No steal by the bell: more walls standing, then
## more towers, then more KOs.
##
## One wallet per kid: allowance, toy bounties (shared by kids near, +25% for the last hit), KOs and assists,
## towers, walls. Spend it at the SNACK SHACK (items, home only) or on SENDS at your TOY CHESTS: extra toys in
## that lane's next wave, and more allowance for the rest of the match. Heroes, levels and abilities:
## lunch_heroes.gd; items: lunch_items.gd; HUD: lunch_ui.gd.
##
## Bots fill every empty slot (real player bodies with fake inputs, peer ids < 0). A joining player takes over a
## bot's hero, level, items and wallet.

const LunchHeroes = preload("res://scripts/modes/lunch_heroes.gd")
const LunchItems = preload("res://scripts/modes/lunch_items.gd")
const LunchUI = preload("res://scripts/modes/lunch_ui.gd")

const MATCH_TIME := 1200.0
const PICK_TIME := 45.0             # hero pick: the yard gates open after this
const FIRST_WAVE := 60.0
const WAVE_EVERY := 30.0
const RECESS_LEFT := 240.0          # SUDDEN RECESS for the last 4 minutes
const FORTIFY_UNTIL := 180.0        # towers take half damage before 3:00
const SCALE_FROM := 300.0           # lane toys +4% HP and damage a minute from 5:00
const TICK := 10.0                  # allowance period
const ALLOWANCE := 6.0
const START_MONEY := 150.0
const RANDOM_BONUS := 50.0
const SEND_CAP := 24                # sent toys alive per lane per team
const SEND_RATE := 3.0              # a kid may send once every 3 s
const BOSS_CD := 90.0
const SUPPLY_MAX := 130             # every toy a team has (lane + sent + summons), a safety cap
const PIECE_HP := 500.0
const LUNCH_BACK := 10.0
const LUNCH_BACK_LATE := 20.0
const BOUNTY_R := 12.0
const XP_R := 14.0
const LAST_HIT := 0.25
const SENT_BOUNTY := 0.4
const ASSIST_T := 10.0
const ASSIST_R := 15.0
const PASSIVE_XP := 5.0             # every allowance tick (30 a minute)
const BUYBACK_CD := 180.0
const RECALL_T := 3.0
const FOUNTAIN := 0.08              # the fountain heals 8% max HP and energy a second
const FOUNTAIN_R := 9.5             # ... within this of your NAP TENT (the tent and the SNACK SHACK corner, not the clubhouse)
const TOY_KID_MUL := 0.6            # toys hit kids softer
const NAP_BASE := 4.0
const NAP_LV := 1.4
const NAP_TEAM := 0.1                # naps x(1 + 0.1 a kid a side above 3): 6v6 x1.3 (six defenders all back at once held every steal off)
const NAP_LATE := 3.5                # +3.5 s of nap a minute from 10:00 (Dota / League: late deaths cost more, fights end games)

# ------------------------------------------------------------------ layout (ax = distance from the middle line)
const HOME := Vector2(45, 0)         # clubhouse centre / lunch pedestal
const CLUB := 3.0                    # clubhouse half size
const TABLE := Vector2(39, 5.5)      # picnic blanket: bring their lunch here
const NAP_TENT := Vector2(50, 12)
const ROAD_Z := 6.0
const ALLEY_Z := -16.25
const POOL := Vector2(0, -12.0)
const POOL_R := 1.6
const SANDBOX := Vector2(4.0, 5.0)    # half size, centred on the middle of the road
const LANES := ["MAIN ROAD", "BACK ALLEY"]
## TOY CHESTS (one per lane): where the box stands; its console faces -z (you stand on the lane side of it).
const CHEST := [Vector2(35.6, 9.7), Vector2(35.6, -12.1)]
const CHEST_W := 3.1
## Towers: [where, lane (-1 = the clubhouse), kind]. OUTER on each lane, INNER at the lane mouth, ROOF behind the clubhouse.
const TOWERS := [[Vector2(16.0, 4.2), 0, "outer"], [Vector2(28.5, 4.6), 0, "inner"], [Vector2(16.0, -17.75), 1, "outer"],
	[Vector2(27.5, -17.75), 1, "inner"], [Vector2(49.8, 0.0), -1, "roof"]]
const TOWER_HP := {"outer": 1400.0, "inner": 1800.0, "roof": 1800.0}   # (roof: the doc says 2400; bot matches stalled at it, 2026-12-03)
const XP_BIG_TEAM := 0.1             # shared XP / (1 + 0.1 per kid a side above 3; 0.15 left 6v6 at level 12 by 14:00)
const TOWER_PER_KID := 0.2           # tower HP +20% per kid a side above 3 (6v6: +60%; at +36% the first fell at 3:53)
const TOWER_RANGE := {"outer": 9.0, "inner": 9.0, "roof": 10.0}
const TOWER_KIDS_YARD := 17.0        # the roof sprinkler reaches enemy kids anywhere in its yard
const LOCKER_X := 53.7
const LOCKER_Z0 := -6.3
const LOCKER_DZ := 1.8
const SHOP := Vector2(42.0, 10.6)    # the SNACK SHACK counter (its front faces -z)

# ------------------------------------------------------------------ toys
const TREE_COLORS := [Color(0.98, 0.78, 0.2), Color(1.0, 0.6, 0.82), Color(0.4, 0.9, 0.62), Color(0.62, 0.78, 1.0)]
## Send toys and bosses by look (0 blocks, 1 plushies, 2 science, 3 arts) and tier. gold / xp: their bounty.
const UNITS := [
	[
		{"name": "Brick Buddy", "hp": 60, "dmg": 8, "atk": "bonk", "arm": "hard", "spd": 2.2, "rng": 1.2, "cd": 1.0, "mass": 14, "size": Vector3(0.6, 0.6, 0.6), "sup": 1, "gold": 9, "xp": 10},
		{"name": "Brick Lobber", "hp": 70, "dmg": 9, "atk": "smash", "arm": "hard", "spd": 2.0, "rng": 6.0, "cd": 2.0, "mass": 16, "size": Vector3(0.65, 0.8, 0.65), "sup": 2, "ranged": true, "gold": 9, "xp": 12},
		{"name": "Brick Tank", "hp": 230, "dmg": 16, "atk": "smash", "arm": "hard", "spd": 1.5, "rng": 1.4, "cd": 1.4, "mass": 40, "size": Vector3(1.0, 0.8, 1.2), "sup": 3, "gold": 25, "xp": 30},
		{"name": "BRICK GOLEM", "hp": 700, "dmg": 40, "atk": "smash", "arm": "hard", "spd": 1.4, "rng": 1.8, "cd": 1.6, "mass": 80, "size": Vector3(1.3, 2.0, 1.3), "sup": 6, "boss": true, "gold": 60, "xp": 80},
	],
	[
		{"name": "Fluff Pup", "hp": 30, "dmg": 5, "atk": "bonk", "arm": "soft", "spd": 3.0, "rng": 1.0, "cd": 0.7, "mass": 6, "size": Vector3(0.5, 0.5, 0.5), "sup": 1, "small": true, "gold": 5, "xp": 6},
		{"name": "Bouncy Bunny", "hp": 70, "dmg": 9, "atk": "bonk", "arm": "soft", "spd": 2.8, "rng": 1.1, "cd": 0.9, "mass": 9, "size": Vector3(0.6, 0.7, 0.6), "sup": 2, "hop": true, "gold": 9, "xp": 10},
		{"name": "Healing Teddy", "hp": 130, "dmg": 4, "atk": "bonk", "arm": "soft", "spd": 2.0, "rng": 1.2, "cd": 1.0, "mass": 16, "size": Vector3(0.8, 0.9, 0.8), "sup": 3, "heal": 7.0, "gold": 16, "xp": 18},
		{"name": "MEGA TEDDY", "hp": 900, "dmg": 25, "atk": "bonk", "arm": "soft", "spd": 1.5, "rng": 1.9, "cd": 1.4, "mass": 70, "size": Vector3(1.6, 1.9, 1.6), "sup": 6, "boss": true, "hug": true, "gold": 60, "xp": 80},
	],
	[
		{"name": "Wind-up Robot", "hp": 55, "dmg": 9, "atk": "bonk", "arm": "elec", "spd": 2.2, "rng": 1.2, "cd": 0.9, "mass": 12, "size": Vector3(0.55, 0.75, 0.5), "sup": 1, "small": true, "gold": 8, "xp": 14},
		{"name": "Soda Rocket", "hp": 45, "dmg": 45, "atk": "smash", "arm": "hard", "spd": 3.2, "rng": 7.0, "cd": 1.0, "mass": 8, "size": Vector3(0.4, 0.9, 0.4), "sup": 2, "ranged": true, "once": true, "gold": 8, "xp": 10},
		{"name": "Magnet Tank", "hp": 210, "dmg": 12, "atk": "bonk", "arm": "elec", "spd": 1.6, "rng": 1.4, "cd": 1.2, "mass": 40, "size": Vector3(1.0, 0.7, 1.1), "sup": 3, "magnet": true, "gold": 25, "xp": 30},
		{"name": "MECHA-DINO", "hp": 750, "dmg": 30, "atk": "smash", "arm": "elec", "spd": 1.5, "rng": 2.0, "cd": 1.8, "mass": 80, "size": Vector3(1.2, 1.8, 2.0), "sup": 6, "boss": true, "stomp": true, "gold": 60, "xp": 80},
	],
	[
		{"name": "Paper Plane", "hp": 28, "dmg": 6, "atk": "pop", "arm": "fly", "spd": 4.0, "rng": 1.2, "cd": 0.8, "mass": 3, "size": Vector3(0.5, 0.25, 0.7), "sup": 1, "fly": 1.3, "small": true, "gold": 5, "xp": 6},
		{"name": "Glue Gunner", "hp": 80, "dmg": 7, "atk": "squirt", "arm": "soft", "spd": 2.2, "rng": 5.0, "cd": 1.5, "mass": 12, "size": Vector3(0.6, 0.8, 0.6), "sup": 2, "ranged": true, "glue": true, "gold": 10, "xp": 12},
		{"name": "Paper Crane", "hp": 40, "dmg": 8, "atk": "pop", "arm": "fly", "spd": 3.4, "rng": 1.5, "cd": 0.9, "mass": 3, "size": Vector3(0.5, 0.3, 0.6), "sup": 1, "fly": 2.4, "gold": 6, "xp": 8},
		{"name": "ORIGAMI DRAGON", "hp": 600, "dmg": 30, "atk": "smash", "arm": "fly", "spd": 1.8, "rng": 4.0, "cd": 1.8, "mass": 40, "size": Vector3(1.4, 0.8, 2.2), "sup": 6, "boss": true, "fly": 3.2, "ranged": true, "gold": 60, "xp": 80},
	],
]
## The automatic lane wave: [look, unit]. ROBOT melee, LOBBER ranged, TANK siege (x2 vs buildings).
const WAVE_ROBOT := {"name": "Wind-up Robot", "hp": 55, "dmg": 9, "atk": "bonk", "arm": "elec", "spd": 2.2, "rng": 1.2, "cd": 0.9, "mass": 12, "size": Vector3(0.55, 0.75, 0.5), "sup": 1, "gold": 8, "xp": 14}
const WAVE_LOBBER := {"name": "Brick Lobber", "hp": 70, "dmg": 9, "atk": "smash", "arm": "hard", "spd": 2.0, "rng": 6.0, "cd": 2.0, "mass": 16, "size": Vector3(0.65, 0.8, 0.65), "sup": 1, "ranged": true, "gold": 9, "xp": 12}
const WAVE_TANK := {"name": "Brick Tank", "hp": 230, "dmg": 16, "atk": "smash", "arm": "hard", "spd": 1.5, "rng": 1.4, "cd": 1.4, "mass": 40, "size": Vector3(1.0, 0.8, 1.2), "sup": 2, "gold": 25, "xp": 30}
## Closing out a game (League's super minions / Dota's mega creeps, and League's Hand of Baron):
## - Each wave on a lane whose enemy towers are both down (a BROKEN lane) brings a MEGA ROBOT: a big siege toy
##   (x2 vs buildings) whose rally makes the lane toys within 6 m of it hit 25% harder.
## - Both of the enemy's lanes broken: MEGA WAVES, every robot and lobber of ours +50% HP and damage.
## - SUGAR RUSH (the ICE CREAM TRUCK): for 120 s the team's waves leave the chests SUGARED (a cone hat): +40%
##   damage, 35% less damage taken, 20% faster.
const WAVE_MEGA := {"name": "MEGA ROBOT", "hp": 700, "dmg": 30, "atk": "smash", "arm": "hard", "spd": 1.8, "rng": 1.6, "cd": 1.2, "mass": 70, "size": Vector3(1.0, 1.4, 0.9), "sup": 2, "gold": 45, "xp": 45, "mega": true}
const MEGA_RALLY := 0.25
const MEGA_RALLY_R := 6.0
const MEGA_WAVE := 1.5
const RUSH_T := 120.0
const RUSH_DMG := 1.4
const RUSH_TAKEN := 0.65
const RUSH_SPD := 1.2
const GUARD_R := 6.0       # our toys near our lunch carrier go for enemy kids within this of it
## Summons (hero abilities).
const TURRET := {"name": "Block Turret", "hp": 300, "dmg": 0, "atk": "smash", "arm": "hard", "spd": 0.0, "rng": 6.0, "cd": 0.5, "mass": 30, "size": Vector3(0.7, 0.9, 0.7), "sup": 0, "turret": true, "gold": 20, "xp": 20}
## SENDS (the TOY CHEST buttons): units = [[look, tier, count]]; inc = allowance per tick for good; at = unlock clock.
const SENDS := [
	{"key": "pups", "name": "FLUFF PUPS", "units": [[1, 1, 4]], "cost": 35, "inc": 1, "at": 45.0},
	{"key": "bricks", "name": "BRICK BUDDIES", "units": [[0, 1, 3]], "cost": 70, "inc": 2, "at": 45.0},
	{"key": "planes", "name": "PAPER PLANES", "units": [[3, 1, 4]], "cost": 70, "inc": 2, "at": 180.0},
	{"key": "gunners", "name": "GLUE GUNNERS", "units": [[3, 2, 2]], "cost": 105, "inc": 3, "at": 300.0},
	{"key": "teddy", "name": "HEALING TEDDY", "units": [[1, 3, 1], [1, 1, 2]], "cost": 140, "inc": 4, "at": 420.0},
	{"key": "magnet", "name": "MAGNET TANK", "units": [[2, 3, 1]], "cost": 175, "inc": 5, "at": 540.0},
	{"key": "boss", "name": "BOSS", "units": [], "cost": 400, "inc": 8, "at": 720.0},
]
const BOSS_LOOKS := [0, 1, 2, 3]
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
var slots: Array = [[], []]           # per team: {pid, bot, name, wallet, inc, body, brain, send_t}
var pieces: Array = [[], []]          # per team: {pos, size, eid, hp, max, on, door}
var piece_of := {}                    # eid -> [team, index]
var lunch: Array = [null, null]
var lunch_state := [0, 0]             # 0 home, 1 carried by the enemy, 2 dropped
var lunch_drop_t := [0.0, 0.0]
var lunch_carriers: Array = [[], []]
var toys := {}                        # eid -> toy dict
var supply := [0, 0, 0]               # (index 2: neutral camps)
var towers: Array = [[null, null, null, null, null], [null, null, null, null, null]]   # per TOWERS index: {eid, kind, lane, hp, max, cd, tgt, ramp, force, force_t}
var kid_hp := {}
var kid_hurt := {}                    # pid -> clock of the last hit
var heroes = null                     # server: levels, energy, abilities, items (lunch_heroes.gd)
var nap_until := {}                   # pid -> clock when the nap ends
var team_kos := [0, 0]
var chest_q: Array = [[[], []], [[], []]]   # per team, per lane: queued sends [[look, tier, owner]]
var boss_at: Array = [[0.0, 0.0], [0.0, 0.0]]   # per team, per lane: the next BOSS send's clock
var boss_n: Array = [[0, 0], [0, 0]]
var gates: Array = []                 # the yard gates' eids (pick phase)
var zones: Array = []                 # ground effects: puddles, marbles, suds, volcanoes
var pets := {}                        # WOOF WES pid -> {bis (eid), bis_at (respawn clock), order {}, big_until, units [eids]}
var wrecks: Array = []                # broken toys of the last 8 s: [{pos, u, look, t}] (GOOD AS NEW)
var _later: Array = []                # [clock, Callable]
var _clock := 0.0
var _tick_t := TICK
var _wave_at := FIRST_WAVE
var _waves := 0
var _winner := -1
var _win_text := ""
var _bot_seq := 0
var _cs := {}                          # client state (also used by the host's own UI)
var _cs_t := 0.0
var _recess := false
var _gates_open := false
var _first_blood := false
var _peak_toys := [0, 0]
var _push: Array = [{}, {}]            # per team: the bots' group push (see _push_tick)
var steal_tries := [0, 0]              # per team: times it picked up the other lunch (labs)
var tab_board := false                 # hud.gd: Tab shows our scoreboard (lunch_ui.gd) once the pick is over
var cursor_mode := false               # client: the mouse is free (shop open, or Alt held): hud.gd reads it

# results / awards (peer -> count)
var thief_pid := 0
var returns := {}
var repairs := {}
var toy_kills := {}
var drops := {}
var spent := {}
var sent_n := {}
var walls_torn := [0, 0]
var truck_n := [0, 0]                 # per team: ICE CREAM TRUCKs beaten (labs)
var walkies := [0, 0]                 # per team: bot WALKIE-TALKIE jumps (labs)
var rush_until := [0.0, 0.0]          # per team: SUGAR RUSH waves until this clock (the ICE CREAM TRUCK)
var towers_down := [0, 0]
var toys_made := [0, 0, 0]
var toys_broken := [0, 0, 0]
var first_tower_t := -1.0
var first_broken_t := -1.0
var first_steal_t := -1.0
var lv_at := {}                        # labs: minute -> highest level


func _init() -> void:
	title = "LUNCH WARS"
	blurb = "Pick a kid hero, push two lanes with your toy waves, take their towers,\nthen steal their LUNCH and carry it to your PICNIC BLANKET."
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


## Which half a point is in: 0 = RED's side, 1 = BLUE's.
func _side(pos: Vector3) -> int:
	return 0 if pos.x < 0.0 else 1


func _in_yard(pos: Vector3, t: int) -> bool:
	return _side(pos) == t and absf(pos.x) > 30.6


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
		return [_at(t, Vector2(31, off * 0.5)), Vector3(0, 0, off), _at(e, Vector2(33, off * 0.5)), _at(e, Vector2(HOME.x - CLUB - 1.5, off * 0.4))]
	return [_at(t, Vector2(32, ALLEY_Z + off * 0.3)), _at(e, Vector2(33, ALLEY_Z + off * 0.3)), _at(e, Vector2(40, -7)), _at(e, Vector2(HOME.x, -CLUB - 1.3))]


## Where a lane's wave leaves its chest (in front of the console, on the lane side).
func _chest_out(t: int, lane: int) -> Vector3:
	var c: Vector2 = CHEST[lane]
	return _at(t, Vector2(c.x - 2.2, c.y - 1.9))


func _locker_pos(t: int, i: int) -> Vector3:
	return _at(t, Vector2(LOCKER_X, LOCKER_Z0 + i * LOCKER_DZ))


func spawn_point(pid: int, idx: int) -> Vector3:
	var t: int = teams.get(pid, idx % 2)
	return _at(t, NAP_TENT + Vector2((idx % 3) * 1.3 - 1.3, (idx / 3 % 3) * 1.1 - 1.1), 1.2)


var ui = null     # client presentation (HUD, floating HP bars, shop); null on a dedicated server


## Pre-match SETTINGS (docs/designs/prematch_screen.md 4.2), read with setting(id) on the server. (The hero
## pick stays PICK_TIME: the client's pick chip counts it down itself.)
static func settings() -> Array:
	return [
		{"id": "match_time", "label": "MATCH LENGTH", "default": int(MATCH_TIME), "applies": "level", "choices": [[900, "15 MIN"], [1200, "20 MIN"], [1800, "30 MIN"]],
			"help": "When the bell rings. No LUNCH BOX stolen by then: more walls, then more towers, then more KOs win."},
		{"use": "bots"},
	]


func build_static() -> void:
	if game != null and game.is_server:
		time_left = float(setting("match_time"))   # (here, before game.gd's short-rounds cut and the labs' own clocks)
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
		# Road side of the back yard (the jungle): a 2 m gap at x 19-21 (GARDEN GNOMES behind it).
		Build.box(self, Vector3(13, hh, 0.6), Vector3(s * 12.5, hh * 0.5, -ROAD_Z - 1.0), hedge)
		Build.box(self, Vector3(9, hh, 0.6), Vector3(s * 25.5, hh * 0.5, -ROAD_Z - 1.0), hedge)
		Build.box(self, Vector3(0.6, hh, 7.0), Vector3(s * 6.0, hh * 0.5, -10.5), hedge)       # playground sides
		# Alley north (a gap in the middle, and a 2 m gap at x 9-11 into the back yard: the WASP NEST).
		Build.box(self, Vector3(7.5, hh, 0.6), Vector3(s * 5.25, hh * 0.5, -14.0), hedge)
		Build.box(self, Vector3(19, hh, 0.6), Vector3(s * 20.5, hh * 0.5, -14.0), hedge)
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
			Build.model(self, "nature/tree_default", Vector3(s * (13.5 + i * 6.0), 0, -11.8 + (i % 2) * 2.6), Vector3(0, 4, 0), i * 50.0)
	# The playground: sandbox on the road, kiddie pool in the pocket between the road and the alley.
	Build.box(self, Vector3(SANDBOX.x * 2, 0.04, SANDBOX.y * 2), Vector3(0, 0.02, 0), Color(0.93, 0.83, 0.55), Vector3.ZERO, false)
	Build.cyl(self, POOL_R, 0.3, Vector3(POOL.x, 0.15, POOL.y), Color(0.3, 0.65, 0.95), Vector3.ZERO, false)
	Build.paint(self, "MAIN ROAD", Vector3(-15, 0.02, 0), 120, Color(1, 1, 1, 0.7), -90.0)
	Build.paint(self, "MAIN ROAD", Vector3(15, 0.02, 0), 120, Color(1, 1, 1, 0.7), 90.0)
	Build.paint(self, "BACK ALLEY", Vector3(-12, 0.02, ALLEY_Z), 90, Color(0.95, 0.9, 0.75, 0.8), -90.0)
	Build.paint(self, "BACK ALLEY", Vector3(12, 0.02, ALLEY_Z), 90, Color(0.95, 0.9, 0.75, 0.8), 90.0)
	for t in 2:
		var col: Color = TEAM_COLORS[t]
		var tn: String = TEAM_NAMES[t]
		# Yard ground tint.
		Build.box(self, Vector3(24, 0.02, 34), _at(t, Vector2(43, -3), 0.012), col.lerp(GRASS, 0.82), Vector3.ZERO, false)
		Build.banner(self, tn + " CLUBHOUSE", _at(t, HOME + Vector2(-CLUB - 1.2, -CLUB - 1.8)), col, 90.0 if t == 0 else -90.0, 64)
		# Lunch pedestal inside the clubhouse, and the floor.
		Build.box(self, Vector3(CLUB * 2, 0.04, CLUB * 2), _at(t, HOME, 0.02), WOOD.lightened(0.2), Vector3.ZERO, false)
		Build.cyl(self, 0.45, 0.8, _at(t, HOME, 0.4), WHITE)
		# The alarm bell on the clubhouse (rings when the lunch is lifted).
		Build.box(self, Vector3(0.12, 0.9, 0.12), _at(t, HOME + Vector2(-CLUB - 0.25, CLUB + 0.25), 2.65), WOOD, Vector3.ZERO, false)
		Build.cyl(self, 0.22, 0.28, _at(t, HOME + Vector2(-CLUB - 0.25, CLUB + 0.25), 3.15), Color(0.95, 0.78, 0.25), Vector3.ZERO, false)
		# Picnic blanket: where you bring THEIR lunch. Flat (walk right onto it), checkered in team colours.
		var tp := _at(t, TABLE)
		for ix in 4:
			for iz in 4:
				var chk: Color = col if (ix + iz) % 2 == 0 else WHITE
				Build.box(self, Vector3(0.9, 0.03, 0.9), tp + Vector3(-1.35 + ix * 0.9, 0.02, -1.35 + iz * 0.9), chk, Vector3.ZERO, false)
		Build.model(self, "food/pie", tp + Vector3(0.9, 0.03, 0.9), Vector3(0.5, 0, 0))
		Build.model(self, "food/soda-can", tp + Vector3(-1.0, 0.03, 1.0), Vector3(0, 0.25, 0))
		# Nap tent.
		var nt := _at(t, NAP_TENT)
		Build.box(self, Vector3(4.2, 0.03, 3.6), nt + Vector3(0, 0.015, 0), col.darkened(0.5), Vector3.ZERO, false)
		for sx in [-1.0, 1.0]:
			Build.box(self, Vector3(0.1, 1.6, 0.1), nt + Vector3(sx * 2.0, 0.8, 1.7), WOOD, Vector3.ZERO, false)
		Build.box(self, Vector3(4.2, 0.06, 0.4), nt + Vector3(0, 1.6, 1.7), col.lightened(0.2), Vector3.ZERO, false)
		_build_chests(t)
		_build_lockers(t)
		_build_shop(t)
	Build.surround(self, Vector3(0, 0, -3), Vector2(55, 18), 23)
	wall_in(Vector3(-56, -3, -22), Vector3(56, 0, 16))   # hard walls round the grass: nobody leaves the map


## A TOY CHEST: a big toy box with a slanted console of 7 SEND buttons and a price LED under each, plus a
## status LED on top (the next wave, the queue, a BROKEN lane).
func _build_chests(t: int) -> void:
	for lane in 2:
		var c := _at(t, CHEST[lane])
		var col: Color = TEAM_COLORS[t]
		Build.box(self, Vector3(CHEST_W, 0.85, 1.0), c + Vector3(0, 0.425, 0), Color(0.55, 0.36, 0.2))
		Build.box(self, Vector3(CHEST_W + 0.1, 0.12, 1.1), c + Vector3(0, 0.9, 0), col.darkened(0.15), Vector3.ZERO, false)
		Build.box(self, Vector3(CHEST_W + 0.12, 0.1, 0.08), c + Vector3(0, 0.5, -0.51), col.lightened(0.2), Vector3.ZERO, false)
		var n := Vector3(0, 0.82, -0.57).normalized()
		var up := Vector3(0, 0.57, 0.82).normalized()
		var con := c + Vector3(0, 0.98, -0.18)
		Build.box(self, Vector3(CHEST_W - 0.1, 0.05, 0.42), con, Color(0.16, 0.15, 0.17), Vector3(-35, 0, 0), false)
		var gap := (CHEST_W - 0.3) / SENDS.size()
		for i in SENDS.size():
			var x := -(CHEST_W - 0.3) * 0.5 + gap * (i + 0.5)
			var sx: float = -x     # (the cheap sends on the left as you stand at the console)
			var bid := "send.%d.%d.%d" % [t, lane, i]
			var bc: Color = [Color(1, 0.6, 0.82), Color(0.98, 0.78, 0.2), Color(0.62, 0.78, 1.0), Color(0.5, 0.75, 1.0), Color(1, 0.5, 0.7), Color(0.4, 0.9, 0.62), Color(0.85, 0.35, 0.95)][i]
			buttons.add(self, bid, self, WorldButtons.face(con + Vector3(sx, 0.03, 0) + n * 0.02, n, up),
				{"label": SENDS[i].name, "glyph": str(i + 1), "color": bc, "size": Vector3(0.3, 0.07, 0.24), "team": t, "led": bid})
			buttons.led(self, bid, self, WorldButtons.face(c + Vector3(sx, 0.55, -0.505), Vector3(0, 0, -1), Vector3.UP),
				{"size": Vector2(gap - 0.06, 0.2), "text_h": 0.085, "text": "$%d" % SENDS[i].cost})
		# Status LED on a little sign above the chest.
		Build.box(self, Vector3(0.08, 0.7, 0.08), c + Vector3(-CHEST_W * 0.5 + 0.1, 1.25, 0.3), WOOD, Vector3.ZERO, false)
		Build.box(self, Vector3(0.08, 0.7, 0.08), c + Vector3(CHEST_W * 0.5 - 0.1, 1.25, 0.3), WOOD, Vector3.ZERO, false)
		Build.box(self, Vector3(CHEST_W, 0.42, 0.06), c + Vector3(0, 1.72, 0.3), col.darkened(0.45), Vector3.ZERO, false)
		buttons.led(self, "chest.%d.%d" % [t, lane], self, WorldButtons.face(c + Vector3(0, 1.72, 0.265), Vector3(0, 0, -1), Vector3.UP),
			{"size": Vector2(CHEST_W - 0.2, 0.32), "text_h": 0.15, "text": LANES[lane], "bezel": false})


## The HERO LOCKERS: one per playable hero and a RANDOM one, along the back fence of the yard, doors facing
## the clubhouse. A PICK button on each door, the hero's name and role on an LED above it.
func _build_lockers(t: int) -> void:
	var ids: Array = LunchHeroes.playable_idx()
	var n := Vector3(_f(t), 0, 0)      # (doors face the middle of the map)
	for i in ids.size() + 1:
		var at := _locker_pos(t, i)
		var rnd := i == ids.size()
		var h: Dictionary = {} if rnd else LunchHeroes.HEROES[ids[i]]
		var c: Color = Color(0.7, 0.7, 0.75) if rnd else h.c
		Build.box(self, Vector3(0.6, 2.0, 1.5), at + Vector3(0, 1.0, 0), Color(0.42, 0.48, 0.55))
		Build.box(self, Vector3(0.05, 1.8, 1.32), at + Vector3(n.x * 0.31, 1.0, 0), c.darkened(0.25), Vector3.ZERO, false)
		for k in 3:   # door vents
			Build.box(self, Vector3(0.02, 0.04, 0.7), at + Vector3(n.x * 0.34, 1.62 - k * 0.09, 0), c.darkened(0.6), Vector3.ZERO, false)
		var bid := ("random.%d" % t) if rnd else ("pick.%d.%d" % [t, ids[i]])
		buttons.add(self, bid, self, WorldButtons.face(at + Vector3(n.x * 0.34, 1.05, 0), n, Vector3.UP),
			{"label": "RANDOM HERO" if rnd else str(h.name), "glyph": "?" if rnd else "PICK", "color": c, "size": Vector3(0.4, 0.08, 0.3), "team": t, "led": bid, "glyph_h": 0.08})
		buttons.led(self, bid, self, WorldButtons.face(at + Vector3(n.x * 0.34, 1.52, 0), n, Vector3.UP),
			{"size": Vector2(1.25, 0.34), "text_h": 0.12, "text": "RANDOM\n+$%d" % int(RANDOM_BONUS) if rnd else "%s\n%s" % [h.name, h.role]})
		if not rnd:   # a little figure of the hero on top: a body in its colour and a head
			Build.box(self, Vector3(0.3, 0.36, 0.22), at + Vector3(0, 2.2, 0), c, Vector3.ZERO, false)
			Build.cyl(self, 0.12, 0.2, at + Vector3(0, 2.48, 0), Color(0.95, 0.8, 0.65), Vector3.ZERO, false)


## The SNACK SHACK: a counter with a striped awning and one SHOP button (it opens the shop panel).
func _build_shop(t: int) -> void:
	var c := _at(t, SHOP)
	var col := Color(1.0, 0.45, 0.55)
	Build.box(self, Vector3(2.6, 1.0, 0.8), c + Vector3(0, 0.5, 0), WOOD)
	Build.box(self, Vector3(2.7, 0.06, 0.9), c + Vector3(0, 1.03, 0), col.darkened(0.2), Vector3.ZERO, false)
	for sx in [-1.25, 1.25]:
		Build.box(self, Vector3(0.08, 1.4, 0.08), c + Vector3(sx, 1.7, 0.3), WOOD, Vector3.ZERO, false)
	for k in 6:
		Build.box(self, Vector3(0.46, 0.06, 1.0), c + Vector3(-1.15 + k * 0.46, 2.42, 0.0), col if k % 2 == 0 else WHITE, Vector3(-12, 0, 0), false)
	Build.model(self, "food/soda-can", c + Vector3(-0.8, 1.06, 0.1), Vector3(0, 0.25, 0))
	Build.model(self, "food/pie", c + Vector3(0.85, 1.06, 0.1), Vector3(0.4, 0, 0))
	buttons.add(self, "shop.%d" % t, self, WorldButtons.face(c + Vector3(0, 0.62, -0.41), Vector3(0, 0, -1), Vector3.UP),
		{"label": "SNACK SHACK", "glyph": "SHOP", "color": col, "size": Vector3(0.6, 0.08, 0.3), "team": t, "glyph_h": 0.1})
	buttons.led(self, "shop.%d" % t, self, WorldButtons.face(c + Vector3(0, 1.85, 0.36), Vector3(0, 0, -1), Vector3.UP),
		{"size": Vector2(2.2, 0.36), "text_h": 0.2, "text": "SNACK SHACK", "color": Color(1, 0.85, 0.5), "bezel": false})


# ------------------------------------------------------------------ setup

## BOTS ON / OFF (the yard's BOTS box, scripts/bots.gd), read at the start. OFF: spare slots stay empty
## (no body, no AI).
var _bots_on := true


func server_start() -> void:
	heroes = LunchHeroes.new(self)
	var humans := Net.players.size()
	team_size = clampi(maxi(team_size, ceili(humans / 2.0)), 1, 6)
	_bots_on = preload("res://scripts/bots.gd").on()
	if not _bots_on:
		team_size = clampi(ceili(humans / 2.0), 1, 6)   # BOTS OFF (the yard's BOTS box): a spare slot stays empty
	for t in 2:
		while slots[t].size() < team_size:   # (a host who spawned first already has a slot)
			slots[t].append(_new_slot(t, slots[t].size()))
		_build_clubhouse(t)
		_spawn_lunch(t)
		for i in TOWERS.size():
			_build_tower(t, i)
		_close_gate(t)
	_camps_setup()
	_lab_setup()


func _new_slot(t: int, _i: int) -> Dictionary:
	_bot_seq += 1
	var bid := -_bot_seq
	var nm: String = "Bot " + BOT_NAMES[(_bot_seq - 1) % BOT_NAMES.size()]
	teams[bid] = t
	return {"pid": bid, "bot": true, "name": nm, "wallet": START_MONEY, "inc": 0.0, "body": false, "brain": {}, "send_t": 0.0}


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
			teams[pid] = t   # both teams full of people: a helper with no wallet
	var tt: int = teams.get(pid, 0)
	return {"team": tt, "hat": TEAM_COLORS[tt]}


## Taking over a bot keeps its hero, level, items and wallet.
func _take_bot_slot(t: int, pid: int):
	for i in range(slots[t].size() - 1, -1, -1):
		var s: Dictionary = slots[t][i]
		if s.bot:
			var old: int = s.pid
			if game.players_by_peer.has(old):
				game.despawn(game.players_by_peer[old].eid)
			game.inputs.erase(old)
			teams.erase(old)
			if heroes != null and heroes.k.has(old):
				heroes.k[pid] = heroes.k[old]
				heroes.k.erase(old)
			s.pid = pid
			s.bot = false
			s.name = pname_of(pid)
			s.brain = {}
			teams[pid] = t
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


func on_player_spawned(p) -> void:
	if heroes != null:
		kid_hp[p.peer_id] = max_hp(p.peer_id)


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
	game.spawn("player", pos, {"peer": s.pid, "name": s.name, "color": col, "look": "", "outfit": {}, "team": t, "hat": TEAM_COLORS[t]})
	s.body = true
	kid_hp[s.pid] = max_hp(s.pid)


## Slots whose person left become bots (keeping the hero); bot slots without a body get one.
func _slots_tick() -> void:
	for t in 2:
		for s in slots[t]:
			if not s.bot and s.pid > 0 and not game.players_by_peer.has(s.pid) and not Net.players.has(s.pid):
				_bot_seq += 1
				var old: int = s.pid
				s.pid = -_bot_seq
				s.bot = true
				s.name = "Bot " + BOT_NAMES[(_bot_seq - 1) % BOT_NAMES.size()]
				s.body = false
				teams[s.pid] = t
				if heroes.k.has(old):
					heroes.k[s.pid] = heroes.k[old]
					heroes.k.erase(old)
				heroes.bot_learn(s.pid)
			if s.bot and _bots_on and not game.players_by_peer.has(s.pid):
				_spawn_bot_body(t, s)


# ------------------------------------------------------------------ hero pick

func hero_of_pid(pid: int) -> int:
	return int(heroes.kid(pid).hero) if heroes != null else -1


## Which heroes team t has picked.
func _team_heroes(t: int) -> Array:
	var out: Array = []
	for s in slots[t]:
		var h := hero_of_pid(s.pid)
		if h >= 0:
			out.append(h)
	return out


## May pid (team t) pick hero hi? Each hero once per team, unless the team has more kids than heroes left.
func _can_pick(t: int, hi: int) -> bool:
	var taken := _team_heroes(t)
	if not taken.has(hi):
		return true
	for h in LunchHeroes.playable_idx():
		if not taken.has(h):
			return false
	return true


func _pick_hero(t: int, pid: int, hi: int, bonus := 0.0) -> void:
	if hero_of_pid(pid) >= 0:
		return
	heroes.set_hero(pid, hi)
	var s = _slot_of(pid)
	if s != null:
		s.wallet = float(s.wallet) + bonus
	if pid < 0 or Net.is_bot(pid) or (pid == 1 and _autopilot):
		heroes.bot_learn(pid)
	var p = game.players_by_peer.get(pid)
	if p != null:
		game.fx("tape", p.global_position + Vector3.UP, 1.4)


## A random hero this team hasn't got (any, if it has them all).
func _random_hero(t: int) -> int:
	var free: Array = []
	for h in LunchHeroes.playable_idx():
		if _can_pick(t, h) and not _team_heroes(t).has(h):
			free.append(h)
	if free.is_empty():
		free = LunchHeroes.playable_idx()
	return free[randi() % free.size()]


## A bot's pick: the team's first missing role, else random.
func _bot_hero(t: int) -> int:
	if Net.lab.begins_with("lunch") and OS.has_environment("LW_FULL"):
		return _random_hero(t)   # (whole bot matches for the balance passes: every hero shows up, on both sides)
	var taken := _team_heroes(t)
	for id in LunchHeroes.ROLE_ORDER:
		var hi := LunchHeroes.hero_idx(id)
		if LunchHeroes.PLAYABLE.has(id) and not taken.has(hi):
			return hi
	return _random_hero(t)


func _pick_tick() -> void:
	for t in 2:
		for s in slots[t]:
			if hero_of_pid(s.pid) >= 0:
				continue
			var bot: bool = s.bot or Net.is_bot(s.pid) or (s.pid == 1 and _autopilot)
			if bot and not s.brain.has("pick_at"):
				s.brain["pick_at"] = randf_range(2.0, 14.0) if not Net.lab.begins_with("lunch") else 0.3
			if _clock >= PICK_TIME or (bot and _clock > float(s.brain.get("pick_at", 0.0))):
				_pick_hero(t, s.pid, _bot_hero(t) if bot else _random_hero(t))


func _close_gate(t: int) -> void:
	for g in [[Vector3(0.4, 2.2, 13.6), Vector2(30.4, 0.3)], [Vector3(0.4, 2.2, 4.4), Vector2(30.4, -16.4)]]:
		var e = game.spawn("prop", _at(t, g[1], 1.1), {"size": g[0], "color": TEAM_COLORS[t].lerp(WHITE, 0.5), "frozen": true, "nograb": true,
			"mass": 50.0, "fragility": 0.0, "name": "%s gate" % TEAM_NAMES[t]})
		gates.append(e.eid)


func _open_gates() -> void:
	_gates_open = true
	for id in gates:
		var e = game.entities.get(id)
		if e != null:
			game.fx("poof", e.global_position, 2.0)
		game.despawn(id)
	gates.clear()


# ------------------------------------------------------------------ world buttons (lockers, chests, the shop)

func on_button(pid: int, bid: String) -> void:
	var parts := bid.split(".")
	var t := int(parts[1])
	match parts[0]:
		"pick":
			_pick_hero(t, pid, int(parts[2]))
		"random":
			_pick_hero(t, pid, _random_hero(t), RANDOM_BONUS)
		"send":
			_send(t, int(parts[2]), int(parts[3]), pid)
		"shop":
			if pid == Net.my_id():
				_c_shop()
			else:
				rpc_id(pid, "_c_shop")


func button_enabled(pid: int, bid: String) -> bool:
	var parts := bid.split(".")
	var t := int(parts[1])
	match parts[0]:
		"pick":
			return _clock < PICK_TIME and hero_of_pid(pid) < 0 and _can_pick(t, int(parts[2]))
		"random":
			return _clock < PICK_TIME and hero_of_pid(pid) < 0
		"send":
			return _send_why(t, int(parts[2]), int(parts[3]), pid) == ""
	return true


func button_refused(pid: int, bid: String, why: String) -> void:
	var parts := bid.split(".")
	if why != "disabled":
		return
	match parts[0]:
		"pick", "random":
			buttons.flash(pid, "m", bid, "TAKEN" if _clock < PICK_TIME and hero_of_pid(pid) < 0 else "CLOSED")
		"send":
			var w := _send_why(int(parts[1]), int(parts[2]), int(parts[3]), pid)
			buttons.flash(pid, "m", bid, {"money": "NEED $", "locked": "LOCKED", "rate": "WAIT", "boss": "COOLDOWN", "hero": "PICK A HERO"}.get(w, "NO"))


## Client: lit = worth pressing for me now.
func button_lit(bid: String) -> bool:
	if _cs.is_empty():
		return true
	var parts := bid.split(".")
	var me := Net.my_id()
	match parts[0]:
		"pick":
			if not bool(_cs.get("pick", false)) or _cl_hero(me) >= 0:
				return false
			var t := int(parts[1])
			for pid in _cs.kids:
				if int(_cs.kids[pid].h) == int(parts[2]) and _cl_team(pid) == t:
					return false
			return true
		"random":
			return bool(_cs.get("pick", false)) and _cl_hero(me) < 0
		"send":
			var i := int(parts[3])
			var mine: Dictionary = _cs.get("me", {})
			return float(_cs.clk) >= float(SENDS[i].at) and int(mine.get("w", 0)) >= int(SENDS[i].cost) and (i < SENDS.size() - 1 or float(_cs.boss[int(parts[1])][int(parts[2])]) <= float(_cs.clk))
	return true


func _cl_hero(pid: int) -> int:
	var k = _cs.get("kids", {}).get(pid)
	return int(k.h) if k != null else -1


func _cl_team(pid: int) -> int:
	var p = game.players_by_peer.get(pid)
	return int(p.team) if p != null and is_instance_valid(p) else -1


## Client: LED texts from the client state.
func led_text(lid: String):
	if _cs.is_empty():
		return null
	var parts := lid.split(".")
	var ok := Color(0.55, 1.0, 0.55)
	var short := Color(1.0, 0.4, 0.3)
	var dim := Color(0.6, 0.6, 0.6)
	var clk: float = float(_cs.clk)
	match parts[0]:
		"send":
			var i := int(parts[3])
			var sd: Dictionary = SENDS[i]
			if clk < float(sd.at):
				return [_mmss(int(sd.at)), dim]
			if i == SENDS.size() - 1:
				var ready: float = float(_cs.boss[int(parts[1])][int(parts[2])])
				if ready > clk:
					return [str(ceili(ready - clk)), dim]
			var w := int(_cs.get("me", {}).get("w", 0))
			return ["$%d" % int(sd.cost), ok if w >= int(sd.cost) else short]
		"chest":
			var t := int(parts[1])
			var lane := int(parts[2])
			var line: String = LANES[lane]
			if _cs.broken[1 - t][lane]:
				line += "  ·  BROKEN"
			var q: int = _cs.q[t][lane]
			var nw: int = maxi(0, ceili(float(_cs.wave) - clk))
			return ["%s\nNEXT %d%s" % [line, nw, ("  ·  +%d" % q) if q > 0 else ""], Color(1, 0.9, 0.6)]
		"pick":
			var hi := int(parts[2])
			var h: Dictionary = LunchHeroes.HEROES[hi]
			var t2 := int(parts[1])
			for pid in _cs.kids:
				if int(_cs.kids[pid].h) == hi and _cl_team(pid) == t2:
					return ["%s\n%s" % [h.name, pname_of(pid).to_upper().left(12)], (TEAM_COLORS[t2] as Color).lightened(0.4)]
			return ["%s\n%s" % [h.name, h.role], Color(1, 0.9, 0.6) if bool(_cs.get("pick", false)) else dim]
	return null


static func _mmss(s: int) -> String:
	return "%d:%02d" % [s / 60, s % 60]


## Client: the shop panel opens (the SNACK SHACK button).
@rpc("authority", "call_remote", "reliable")
func _c_shop() -> void:
	if ui != null:
		ui.open_shop()


# ------------------------------------------------------------------ clubhouse and lunch

func _build_clubhouse(t: int) -> void:
	var lay := _wall_layout()
	for i in lay.size():
		var l: Array = lay[i]
		var pos := _at(t, l[0], 1.1)
		pieces[t].append({"pos": pos, "size": l[1], "eid": 0, "hp": PIECE_HP, "max": PIECE_HP, "on": true, "door": l[2]})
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


## Clubhouse walls (and the roof sprinkler) can be hurt once one of the team's lanes is broken.
func walls_open(t: int) -> bool:
	return lane_broken(t, 0) or lane_broken(t, 1)


func lane_broken(t: int, lane: int) -> bool:
	for i in 4:
		if int(TOWERS[i][1]) == lane and towers[t][i] != null:
			return false
	return true


func _damage_piece(t: int, i: int, dmg: float, by_team: int, by_pid := 0) -> void:
	var pc: Dictionary = pieces[t][i]
	if not pc.on or not walls_open(t):
		return
	if _recess:
		dmg *= 1.5
	pc.hp -= dmg
	var e = game.entities.get(pc.eid)
	if e == null or not is_instance_valid(e):
		return
	e.state = _hp_state(pc.hp, pc.max)
	if pc.hp > 0.0:
		# Thuds while it holds, cracks once it's badly hurt (state 3-4); its team hears the alarm (8 s cooldown).
		if _snd_ok(["wall", t, i], 0.22):
			sfx("lw_wall_crack" if int(e.state) >= 3 else "lw_wall_hit", e.global_position, 0.9 + 0.1 * int(e.state), 1.0 - 0.04 * int(e.state))
		if _snd_ok(["alert", t, "club"], 8.0):
			team_cue(t, "lw_alert", 0.7)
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
		sfx("lw_wall_break", e.global_position, 1.3)
		walls_torn[by_team] += 1
		for s in slots[by_team]:
			earn(s, 30.0)
		feed("wall", by_pid, -1, by_team)


## A team's loose wall, carried near any gap in its own clubhouse, snaps back in at 50% HP.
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
		# Contested: no taping a gap back with an enemy kid within 6 m of it (sieges used to be undone as fast
		# as they broke in: one 6v6 bot match tore 48 slabs off a clubhouse that ended with 10 of 12 up).
		var contested := false
		for p in players():
			if teams.get(p.peer_id, -1) == 1 - t and not napping(p.peer_id) and _near2(p.global_position, pieces[t][best].pos, 6.0):
				contested = true
		if contested:
			continue
		for p in players():
			if p.grab_target == e:
				p._release()
		# The piece takes the gap's place (pieces are interchangeable within a team).
		var q: Dictionary = pieces[t][best]
		if info[1] != best:
			var other: int = q.eid
			pieces[t][info[1]].eid = other
			if piece_of.has(other):
				piece_of[other] = [t, info[1]]
		piece_of.erase(eid)
		game.despawn(eid)
		q.max = PIECE_HP
		q.hp = q.max * 0.5
		q.on = true
		_spawn_piece(t, best)
		var ne = game.entities.get(q.eid)
		if ne != null:
			ne.state = _hp_state(q.hp, q.max)
		repairs[holder] = repairs.get(holder, 0) + 1
		game.fx("tape", q.pos, 1.2)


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
	if lunch_state[t] != 0:   # back from a steal: a bright sting for its team, a deflating one for the thieves
		team_cue(t, "lw_saved", 0.8)
		team_cue(1 - t, "lw_denied", 0.7)
	if lunch_state[t] != 0 and OS.has_environment("LW_DEBUG"):
		print("RETURN t=%d team%d's lunch at x=%.0f" % [int(_clock), t, e.global_position.x])
	for p in players():
		if p.grab_target == e:
			p._release()
	reset_prop(e, _at(t, HOME, 1.1))
	lunch_state[t] = 0
	e.state = 0
	lunch_carriers[t] = []


## The lunch carrier's speed (on top of player.gd's x0.7 for holding anything): x0.9 (63%) with the clubhouse whole,
## lighter with every wall piece torn off, up to x1/0.7 (the kid's full speed) with all 12 gone. Like Dota's
## barracks and League's inhibitors: each building you take makes the end easier (a wrecked clubhouse can't keep
## a lone chaser from catching the thief). SUDDEN RECESS: at least x1.0 (70%). Repairs make it heavy again.
func carry_mul(p) -> float:
	var g = p.grab_target
	var t: int = int(g.get_meta("lunch", 0)) if g != null and is_instance_valid(g) else 0
	var torn := 1.0 - float(_pieces_up(t)) / maxf(1.0, float(pieces[t].size()))
	var mul: float = LunchHeroes.CARRY_SPEED + (1.0 / 0.7 - LunchHeroes.CARRY_SPEED) * torn
	return maxf(mul, LunchHeroes.CARRY_RECESS) if _recess else mul


func carrying_lunch(p) -> bool:
	return p.grab_target != null and is_instance_valid(p.grab_target) and p.grab_target.has_meta("lunch")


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
			_lunch_home(t)
			continue
		if not holders.is_empty():
			if lunch_state[t] != 1:
				steal_tries[1 - t] += 1
				if OS.has_environment("LW_DEBUG"):
					print("STEAL t=%d team%d up=%d/%d edge=%.2f" % [int(_clock), 1 - t, _kids_up(1 - t), _kids_up(t), _edge(1 - t, 8.0)])
				if first_steal_t < 0.0:
					first_steal_t = _clock
				feed("alarm", holders[0].peer_id, -1, 1 - t)
				game.fx("boom", _at(t, HOME + Vector2(-CLUB - 0.25, CLUB + 0.25), 3.2), 0.6)   # the alarm bell
			lunch_state[t] = 1
			e.state = 1
			var ids: Array = []
			for p in holders:
				ids.append(p.peer_id)
				# Heavy: the carrier walks slowly (two carriers share the load).
				var hv := Vector3(p.linear_velocity.x, 0, p.linear_velocity.z)
				p.apply_central_force(-hv * (1.6 if holders.size() == 1 else 0.5) * p.mass)
			lunch_carriers[t] = ids
			if OS.has_environment("LW_DEBUG") and fmod(_clock, 2.0) < dt:
				var c0 = holders[0]
				print("CARRY t=%d team%d x=%.0f z=%.0f hp=%d%% chasers=%d escorts=%d" % [int(_clock), 1 - t, c0.global_position.x, c0.global_position.z,
					int(100 * _hp_frac(c0.peer_id)), _kids_near(t, c0.global_position, 10.0), _kids_near(1 - t, c0.global_position, 10.0) - 1])
		elif lunch_state[t] == 1:
			lunch_state[t] = 2
			e.state = 2
			lunch_drop_t[t] = 0.0
			for pid in lunch_carriers[t]:
				drops[pid] = drops.get(pid, 0) + 1
		# Scored? Their lunch on our picnic blanket.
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
					_lunch_home(t)
					break
			if lunch_state[t] == 2 and lunch_drop_t[t] > (LUNCH_BACK_LATE if _recess else LUNCH_BACK):
				_lunch_home(t)
		elif lunch_state[t] == 0 and pos.distance_to(home) > 1.5 and int(e.get_meta("grabbers", 0)) == 0:
			reset_prop(e, home)


# ------------------------------------------------------------------ toys

func _toy_parts(t: int, look: int, u: Dictionary) -> Array:
	var s: Vector3 = u.size
	var tc: Color = TEAM_COLORS[t]
	if look >= 4:
		return _pet_parts(t, look, u)
	var c: Color = TREE_COLORS[look]
	var band := {"size": Vector3(s.x * 1.04, s.y * 0.2, s.z * 1.04), "offset": Vector3(0, -s.y * 0.05, 0), "color": tc, "nocol": true}
	if u.get("turret", false):
		return [{"size": s, "color": Color(0.98, 0.78, 0.2)}, band,
			{"size": Vector3(s.x * 0.5, s.y * 0.3, s.z * 0.5), "offset": Vector3(0, s.y * 0.62, 0), "color": Color(0.95, 0.35, 0.3), "nocol": true},
			{"shape": "cyl", "radius": 0.07, "height": 0.5, "offset": Vector3(0, s.y * 0.65, -0.3), "rot": Vector3(90, 0, 0), "color": BLACK, "nocol": true}]
	match look:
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


## Toy strength over time: lane toys (and sends) gain 4% HP and damage a minute from 5:00.
func _toy_scale() -> float:
	return 1.0 + 0.04 * maxf(0.0, (_clock - SCALE_FROM) / 60.0)


## Spawn a toy. extra: "sent" (a send: 40% bounty to the enemy), "turret", "until" (expires), "hp" (override).
## A sent toy wears its sender's colour: a ribbon round the middle and a bow on top (the colour on the
## player list; the hero's colour for bots without one).
func _ribbon_parts(u: Dictionary, pid: int) -> Array:
	var c: Color = Net.players.get(pid, {}).get("color", Color(0, 0, 0, 0))
	if c.a <= 0.0:
		var h: Dictionary = heroes.hero_of(pid) if heroes != null else {}
		c = h.get("c", Color(1, 0.85, 0.3))
	var sz: Vector3 = u.size
	var top: float = sz.y * 0.5
	if u.has("fly"):
		return [{"size": Vector3(sz.x * 0.5, 0.08, sz.z * 1.05), "offset": Vector3(0, top * 0.3, 0), "color": c, "nocol": true}]
	return [{"size": Vector3(sz.x * 1.08, sz.y * 0.14, sz.z * 1.08), "offset": Vector3(0, sz.y * 0.18, 0), "color": c, "nocol": true},
		{"size": Vector3(0.1, 0.1, 0.1), "offset": Vector3(0, top + 0.06, 0), "color": c, "nocol": true, "keep": true},
		{"size": Vector3(0.22, 0.12, 0.05), "offset": Vector3(-0.13, top + 0.08, 0), "rot": Vector3(0, 0, 20), "color": c.lightened(0.2), "nocol": true, "keep": true},
		{"size": Vector3(0.22, 0.12, 0.05), "offset": Vector3(0.13, top + 0.08, 0), "rot": Vector3(0, 0, -20), "color": c.lightened(0.2), "nocol": true, "keep": true}]


## MEGA ROBOT extras: shoulder plates and a team-coloured crown with a red beacon.
func _mega_parts(t: int, u: Dictionary) -> Array:
	var s: Vector3 = u.size
	var tc: Color = TEAM_COLORS[t]
	return [{"size": Vector3(s.x * 1.3, s.y * 0.14, s.z * 0.6), "offset": Vector3(0, s.y * 0.36, 0), "color": tc.darkened(0.2), "nocol": true},
		{"shape": "cyl", "radius": s.x * 0.32, "height": 0.2, "offset": Vector3(0, s.y * 0.5 + 0.1, 0), "color": tc, "nocol": true},
		{"shape": "sphere", "radius": 0.13, "offset": Vector3(0, s.y * 0.5 + 0.3, 0), "color": Color(1.0, 0.25, 0.2), "nocol": true}]


## SUGARED toys (SUGAR RUSH waves): an ice cream cone hat.
func _sugar_parts(u: Dictionary) -> Array:
	var s: Vector3 = u.size
	var top: float = s.y * 0.5
	return [{"shape": "cyl", "radius": 0.1, "height": 0.22, "offset": Vector3(0, top + 0.12, 0), "color": Color(0.9, 0.7, 0.4), "nocol": true, "keep": true},
		{"shape": "sphere", "radius": 0.13, "offset": Vector3(0, top + 0.28, 0), "color": Color(1.0, 0.62, 0.8), "nocol": true, "keep": true}]


## Round 5 (the owner didn't like the block toys): CC0 models (models/lunch, Quaternius via poly.pizza, see
## models/CREDITS.txt) drawn in place of the primitives, fitted to the same box; the collider stays the box.
## The team shows as a tint and outline on the model (Teams.dress, lunch_feel.gd); hats, crowns and bows
## ("keep" parts) stay drawn on top. Units not listed keep their primitive look (bricks, teddies, paper).
const TOY_MODELS := {
	"Wind-up Robot": "lunch/windup-robot", "Brick Lobber": "lunch/lobber-bot", "Brick Tank": "lunch/toy-tank",
	"MEGA ROBOT": "lunch/mega-mech", "Magnet Tank": "lunch/toy-tank", "Fluff Pup": "lunch/pup", "Bouncy Bunny": "lunch/bunny",
	"MECHA-DINO": "lunch/dino", "ORIGAMI DRAGON": "lunch/paper-dragon", "BISCUIT": "lunch/pup", "BIG BISCUIT": "lunch/pup",
	"Neighbour Dog": "lunch/pup", "Alley Cat": "lunch/alley-cat",
}


func _spawn_toy(t: int, look: int, u: Dictionary, pos: Vector3, owner: int, lane := -1, extra := {}) -> int:
	if supply[t] >= SUPPLY_MAX and not extra.has("force"):
		return 0
	var parts := _toy_parts(t, look, u)
	if u.get("mega", false):
		parts.append_array(_mega_parts(t, u))
	if extra.get("sugar", false):
		parts.append_array(_sugar_parts(u))
	if extra.has("mul"):   # MEGA WAVES: a second, lighter team band
		var s2: Vector3 = u.size
		parts.append({"size": Vector3(s2.x * 1.06, s2.y * 0.12, s2.z * 1.06), "offset": Vector3(0, s2.y * 0.3, 0), "color": TEAM_COLORS[t].lightened(0.3), "nocol": true})
	if bool(extra.get("sent", false)) and owner != 0:
		parts.append_array(_ribbon_parts(u, owner))
	var d := {"parts": parts, "mass": float(u.mass), "fragility": 0.0, "lock_tilt": true, "friction": 0.4,
		"adamp": 3.0, "name": "%s %s" % [TEAM_NAMES[t], u.name], "label_h": u.size.y * 0.5 + 0.3}
	if TOY_MODELS.has(u.name) and not OS.get_cmdline_user_args().has("--lunch-old-toys"):
		d["model"] = TOY_MODELS[u.name]
		d["model_yaw"] = 180.0     # (the models face +z; a toy walks along its -z)
		d["model_uniform"] = true
		d["model_fit_h"] = true    # (as tall as the box: their T-pose arms and tails would shrink them in a box fit)
		if not u.has("fly"):   # a toy on its team-coloured stand (reads at a glance which side it's on)
			var sz: Vector3 = u.size
			parts.append({"shape": "cyl", "radius": maxf(sz.x, sz.z) * 0.5, "height": 0.05, "offset": Vector3(0, -sz.y * 0.5 + 0.03, 0),
				"color": TEAM_COLORS[t], "nocol": true, "keep": true})
	var y: float = u.size.y * 0.5 + 0.05
	if u.has("fly"):
		d["gravity"] = 0.0
		d["damp"] = 0.6
		y = u.fly
	if u.get("turret", false):
		d["frozen"] = true
		d["nograb"] = true
	var e = game.spawn("prop", Vector3(pos.x, y, pos.z), d)
	e.net_sync = false     # positions go out in our own compact toy stream (_send_toys), not the 30 Hz snapshot
	if lane < 0:
		lane = 0 if absf(pos.z - ALLEY_Z) > 6.0 else 1
	var off := randf_range(-3.0, 3.0) if lane == 0 else randf_range(-1.0, 1.0)
	var sc: float = (_toy_scale() if not u.get("turret", false) else 1.0) * float(extra.get("mul", 1.0))
	var hp: float = float(extra.get("hp", float(u.hp) * sc))
	toys[e.eid] = {"b": e, "t": t, "look": look, "u": u, "hp": hp, "max": hp, "lane": lane, "dmul": sc,
		"wp": 0, "pts": _lane_pts(t, lane, off), "cd": randf() * 0.5, "tgt": null, "re": 0.0, "owner": owner, "stuck": 0.0, "hop": randf() * 2.0,
		"sent": bool(extra.get("sent", false)), "until": float(extra.get("until", 0.0)), "force": null, "force_t": 0.0}
	if extra.has("dmg"):
		toys[e.eid].dmg = float(extra.dmg)
	if extra.get("sugar", false):
		toys[e.eid].sugar = true
	e.set_meta("toy", t)
	supply[t] += 1
	toys_made[t] += 1
	return e.eid


func _kill_toy(id: int, by_team: int, by_pid := 0, pay := true) -> void:
	var d: Dictionary = toys[id]
	toys.erase(id)
	supply[d.t] = maxi(0, supply[d.t] - 1)
	toys_broken[d.t] += 1
	var e = d.b
	var at: Vector3 = e.global_position if is_instance_valid(e) else Vector3.ZERO
	if is_instance_valid(e):
		game.fx("poof", at, 0.6 + 0.2 * float(d.u.size.y))
		var big: bool = float(d.u.size.y) >= 1.4 or d.u.get("boss", false) or d.u.get("mega", false) or d.u.get("turret", false)
		sfx("lw_toy_crunch" if big else "lw_toy_pop", at, 1.2 if big else 0.8, randf_range(0.9, 1.15) / (1.0 if big else clampf(float(d.u.size.y), 0.6, 1.4)))
		game.despawn(e.eid)
	if by_pid != 0:
		toy_kills[by_pid] = toy_kills.get(by_pid, 0) + 1
	if d.get("pet", false):
		_pet_gone(d)
	elif not d.u.get("turret", false) and not d.u.get("boss", false) and is_instance_valid(e):
		wrecks.append({"pos": at, "u": d.u, "look": d.look, "t": _clock})   # (WOOF WES can raise it for 8 s)
	if pay and by_team >= 0 and by_team <= 1 and by_team != d.t:
		var gold: float = float(d.u.get("gold", 6)) * (SENT_BOUNTY if d.sent else 1.0)
		_share_bounty(by_team, at, gold, by_pid)
		_share_xp(by_team, at, XP_R, float(d.u.get("xp", 8)))


## A toy's bounty: shared by the team's kids within BOUNTY_R; the kid who landed the killing blow gets +25%.
## Nobody near: lost (it rewards being in lane).
func _share_bounty(t: int, at: Vector3, gold: float, by_pid: int) -> void:
	var near: Array = []
	for p in players():
		if teams.get(p.peer_id, -1) == t and not napping(p.peer_id) and _near2(p.global_position, at, BOUNTY_R):
			near.append(p.peer_id)
	if by_pid > 0 or by_pid < 0:
		if not near.has(by_pid) and game.players_by_peer.has(by_pid):
			near.append(by_pid)
	if near.is_empty():
		return
	var each := gold / near.size()
	for pid in near:
		var s = _slot_of(pid)
		if s != null:
			earn(s, each + (gold * LAST_HIT if pid == by_pid else 0.0), at, pid == by_pid)


## XP for the team's kids within r: each gets xp x (1 + 0.25 x (n - 1)) / n.
func _share_xp(t: int, at: Vector3, r: float, xp: float, only: Array = []) -> void:
	# Bigger teams make more toys, KOs and shares: XP from these sources shrinks so a 6v6 levels at the 3v3 pace.
	xp /= 1.0 + XP_BIG_TEAM * maxi(0, slots[t].size() - 3)
	var near: Array = only.duplicate()
	if near.is_empty():
		for p in players():
			if teams.get(p.peer_id, -1) == t and not napping(p.peer_id) and _near2(p.global_position, at, r):
				near.append(p.peer_id)
	if near.is_empty():
		return
	var each := xp * (1.0 + 0.25 * (near.size() - 1)) / near.size()
	for pid in near:
		heroes.give_xp(pid, each)


func _armor_of(tgt) -> String:
	if tgt.has_meta("is_player"):
		return "kid"
	if toys.has(tgt.eid):
		return toys[tgt.eid].u.arm
	return "bldg"


## Controller layout (client, called by game.gd's input sender): the shared map puts both E (`use`) and R
## (`reload`) on X, and the learn modifier (`crouch`) on B. In Lunch Wars on a pad, R is B and learning is
## LB + the ability button (only while you have a point; otherwise LB is just sprint). Keyboard is untouched.
## F / 1-6 / recall / shop on the pad are raw buttons in lunch_ui.gd (Y, D-pad + R-stick click, L-stick click).
const _Controls = preload("res://scripts/controls.gd")


func local_input_bits(b: int) -> int:
	if not _Controls.using_pad:
		return b
	b &= ~(128 | 256)
	for dev in Input.get_connected_joypads():
		if Input.is_joy_button_pressed(dev, JOY_BUTTON_B):
			b |= 128
	if (b & 16) and int(_cs.get("me", {}).get("pts", 0)) > 0:
		b |= 256
	return b


## Can team t hurt this building now? (inner towers after the outer, the roof and walls after a broken lane)
func bldg_open(b) -> bool:
	if b.has_meta("tower"):
		var ti: Array = b.get_meta("tower")
		return tower_open(ti[0], ti[1])
	if b.has_meta("piece"):
		var info = piece_of.get(b.eid)
		return info != null and pieces[info[0]][info[1]].on and walls_open(info[0])
	return false


func tower_open(t: int, i: int) -> bool:
	var kind: String = TOWERS[i][2]
	if kind == "outer":
		return true
	if kind == "inner":
		return towers[t][i - 1] == null
	return walls_open(t)


## What a toy wants to hit (League-style): a kid who just hit one of our kids nearby (2 s), the lunch thief,
## then enemy toys, then towers and walls, then kids.
func _pick_target(d: Dictionary, pos: Vector3):
	var t: int = d.t
	var u: Dictionary = d.u
	var e := 1 - t
	if d.force != null and _clock < float(d.force_t) and _valid_target(d, d.force) and _near2(d.force.global_position, pos, 9.0):
		return d.force
	if lunch_state[t] == 1:
		for pid in lunch_carriers[t]:
			var c = game.players_by_peer.get(pid)
			if c != null and is_instance_valid(c) and c.global_position.distance_to(pos) < 25.0:
				return c
	# The mirror rule: our kid has THEIR lunch, so our toys within 12 m of the carrier go for the enemy kid
	# closing in on it (League's "call for help", before the hit: the wave walks the lunch home).
	if lunch_state[e] == 1 and not lunch_carriers[e].is_empty():
		var cr = game.players_by_peer.get(int(lunch_carriers[e][0]))
		if cr != null and is_instance_valid(cr) and teams.get(cr.peer_id, -1) == t and _near2(cr.global_position, pos, 12.0):
			var chaser = _nearest_kid(e, cr.global_position, GUARD_R, t)
			if chaser != null:
				return chaser
	var melee: bool = not u.get("ranged", false) and not u.has("fly") and not u.get("turret", false)
	var best = null
	var bd := 1e9
	var toy_r: float = 5.0 if melee else float(u.rng) + 1.0
	for id in toys:
		var o: Dictionary = toys[id]
		if o.t == t or not is_instance_valid(o.b) or o.has("camp"):
			continue
		if melee and float(o.u.get("fly", 0.0)) >= 2.0:
			continue    # ground melee can't reach high fliers
		var dd: float = o.b.global_position.distance_to(pos)
		if dd < toy_r and dd < bd:
			bd = dd
			best = o.b
	if best != null:
		return best
	var sieging: bool = d.wp >= d.pts.size()
	var smash: bool = u.atk == "smash"
	var bldg_r := 30.0 if sieging else (9.0 if smash else 7.0)
	if u.get("turret", false):
		bldg_r = float(u.rng) + 1.0
	for i in TOWERS.size():
		var tw = towers[e][i]
		if tw == null or not tower_open(e, i):
			continue
		var b = game.entities.get(tw.eid)
		if b == null:
			continue
		var dd: float = b.global_position.distance_to(pos)
		if dd < bldg_r and dd < bd:
			bd = dd
			best = b
	if walls_open(e) and (sieging or _near2(pos, _at(e, HOME), 12.0) or u.get("turret", false)):
		for i in pieces[e].size():
			var pc: Dictionary = pieces[e][i]
			if not pc.on:
				continue
			var dd: float = pc.pos.distance_to(pos) + (0.0 if pc.door else 1.0)
			if dd < bldg_r and dd < bd:
				bd = dd
				best = game.entities.get(pc.eid)
	if best != null:
		return best
	var kid_r: float = 4.5 if melee else float(u.rng) + 0.5
	for p in players():
		if teams.get(p.peer_id, -1) != e or p.knocked > 0.0 or in_tent(p) or not can_see(t, p):
			continue
		var dd: float = p.global_position.distance_to(pos)
		if dd < kid_r and dd < bd:
			bd = dd
			best = p
	return best


func _valid_target(d: Dictionary, tgt) -> bool:
	if tgt == null or not is_instance_valid(tgt):
		return false
	if tgt.has_meta("is_player"):
		return tgt.knocked <= 0.0 and teams.get(tgt.peer_id, -1) == 1 - d.t and can_see(d.t, tgt)
	if tgt.has_meta("toy"):
		return toys.has(tgt.eid)
	return bldg_open(tgt)


func stun_toy(id: int, secs: float) -> void:
	if toys.has(id):
		toys[id].b.set_meta("stun", _clock + secs)


func _toys_tick(dt: float) -> void:
	for id in toys.keys():
		if not toys.has(id):
			continue
		var d: Dictionary = toys[id]
		var e = d.b
		if not is_instance_valid(e):
			toys.erase(id)
			supply[d.t] = maxi(0, supply[d.t] - 1)
			continue
		var u: Dictionary = d.u
		var t: int = d.t
		if float(d.until) > 0.0 and _clock >= float(d.until):
			_kill_toy(id, -1, 0, false)
			continue
		if d.has("camp"):
			_camp_tick(id, d, dt)
			continue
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
		# Held by kids: it dangles, but only if they can actually lift it (about 40 kg per kid) and never a boss.
		var gr := int(e.get_meta("grabbers", 0))
		if gr > 0 and not u.get("boss", false) and float(u.mass) <= 40.0 * gr:
			continue
		if e.has_meta("stun") and float(e.get_meta("stun")) > _clock:
			e.linear_velocity = Vector3(0, e.linear_velocity.y, 0)
			continue
		if d.get("pet", false):
			_pet_tick(id, d, dt)
			continue
		# Healing teddy.
		if u.has("heal"):
			heal_toys(t, pos, 4.0, float(u.heal) * dt)
			for p in players():
				if teams.get(p.peer_id, -1) == t and p.global_position.distance_to(pos) < 4.0:
					heroes.heal(p.peer_id, float(u.heal) * 0.6 * dt)
		# Magnet tank: drags enemy toys (and a dropped lunch box) in.
		if u.get("magnet", false):
			for oid in toys:
				var o: Dictionary = toys[oid]
				if o.t != t and is_instance_valid(o.b) and not o.u.get("turret", false):
					var to: Vector3 = pos - o.b.global_position
					if to.length() < 6.0 and to.length() > 1.2:
						o.b.apply_central_force(Vector3(to.x, 0, to.z).normalized() * 6.0 * o.b.mass)
			var lb = lunch[1 - t]
			if lunch_state[1 - t] == 2 and is_instance_valid(lb) and lb.global_position.distance_to(pos) < 6.0:
				var to2: Vector3 = pos - lb.global_position
				lb.apply_central_force(Vector3(to2.x, 0, to2.z).normalized() * 8.0 * lb.mass)
		d.cd -= dt
		d.re -= dt
		# Look around on a timer (or at once when the current target is gone).
		if d.re <= 0.0 or (d.tgt != null and not _valid_target(d, d.tgt)):
			d.re = randf_range(0.3, 0.5)
			d.tgt = _pick_target(d, pos)
		var tgt = d.tgt
		var rally: float = float(d.get("rally", 0.0)) if _clock < float(d.get("rally_t", 0.0)) else 0.0
		if u.get("turret", false):
			if _valid_target(d, tgt) and _near2(pos, tgt.global_position, float(u.rng) + _radius_of(tgt)) and d.cd <= 0.0:
				d.cd = float(u.cd)
				var dmg: float = float(d.get("dmg", 20.0)) * float(u.cd)
				if not tgt.has_meta("is_player") and not tgt.has_meta("toy"):
					dmg *= 2.0
				shot_fx(pos + Vector3.UP * 0.6, tgt.global_position + Vector3.UP * 0.3, 0.15, "block")
				_deal(tgt, dmg, t, int(d.owner), pos, {})
			continue
		var goal: Vector3
		var spd: float = float(u.spd) * (1.0 + rally) * (RUSH_SPD if d.get("sugar", false) else 1.0)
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
					_attack(id, d, tgt, 1.0 + rally)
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


## A MEGA ROBOT of team t within MEGA_RALLY_R of pos (its rally: lane toys near it hit harder).
func _mega_near(t: int, pos: Vector3) -> bool:
	for id in toys:
		var o: Dictionary = toys[id]
		if o.t == t and o.u.get("mega", false) and is_instance_valid(o.b) and _near2(o.b.global_position, pos, MEGA_RALLY_R):
			return true
	return false


func _radius_of(tgt) -> float:
	if tgt.has_meta("tower"):
		return 0.8
	if tgt.has_meta("piece"):
		return 1.1
	if toys.has(tgt.eid):
		var s: Vector3 = toys[tgt.eid].u.size
		return maxf(s.x, s.z) * 0.5
	return 0.5


func _attack(id: int, d: Dictionary, tgt, mul := 1.0) -> void:
	var u: Dictionary = d.u
	var dmg: float = float(d.get("dmg", float(u.dmg) * float(d.dmul))) * float(MULT[u.atk][_armor_of(tgt)]) * mul
	if d.get("sugar", false):
		dmg *= RUSH_DMG
	if int(d.lane) >= 0 and not u.get("mega", false) and not d.has("camp") and _mega_near(d.t, d.b.global_position):
		dmg *= 1.0 + MEGA_RALLY
	if tgt.has_meta("is_player"):
		dmg *= TOY_KID_MUL
	var pos: Vector3 = d.b.global_position
	if u.get("ranged", false):
		shot_fx(pos + Vector3.UP * 0.4, tgt.global_position + Vector3.UP * 0.4, 0.3, "glue" if u.get("glue", false) else "brick")
	if u.get("stomp", false):
		game.fx("boom", pos, 1.2)
		for oid in toys.keys():
			var o: Dictionary = toys[oid]
			if o.t != d.t and is_instance_valid(o.b) and o.b.global_position.distance_to(pos) < 3.0 and o.b != tgt:
				_hurt_toy(oid, dmg * 0.5, d.t, d.owner)
	_deal(tgt, dmg, d.t, d.owner, pos, u)
	if tgt.has_meta("is_player") and toys.has(id) and heroes.item_stat(tgt.peer_id, "thorns") > 0.0:   # SPIKY BACKPACK
		_hurt_toy(id, dmg * LunchHeroes.THORNS, 1 - d.t, tgt.peer_id)
	if u.get("once", false) and toys.has(id):
		_kill_toy(id, 1 - d.t, 0, false)


## Damage anything: an enemy toy, kid, tower or clubhouse piece. by_pid: the kid it counts for (their toys too).
func _deal(tgt, dmg: float, by_team: int, by_pid: int, from: Vector3, u := {}) -> void:
	if tgt.has_meta("is_player"):
		var push: Vector3 = tgt.global_position - from
		push.y = 0.0
		var big: bool = u.get("boss", false)
		tgt.apply_central_impulse((push.normalized() * (3.0 if big else 0.8) + Vector3.UP * (2.0 if big else 0.3)) * tgt.mass)
		if u.get("hug", false):
			tgt.knock(1.5)
		elif big:
			tgt.knock(0.6)
		if u.get("glue", false):
			heroes.slow(tgt.peer_id, 0.7, 1.5)
		_hurt_kid(tgt, dmg, by_team, by_pid, false)
	elif tgt.has_meta("toy"):
		var push2: Vector3 = tgt.global_position - from
		push2.y = 0.0
		if not toys.has(tgt.eid) or not toys[tgt.eid].u.get("turret", false):
			tgt.apply_central_impulse((push2.normalized() * 1.5 + Vector3.UP * 0.6) * minf(tgt.mass, 30.0))
		if u.get("glue", false):
			tgt.set_meta("glued", _clock + 3.0)
		_hurt_toy(tgt.eid, dmg, by_team, by_pid)
	else:
		hit_building(tgt, dmg, by_team, by_pid)


## A kid's (or ability's) damage on a toy: the push, then the damage.
func hit_toy(id: int, dmg: float, by_team: int, by_pid: int, from: Vector3, push := false) -> void:
	if not toys.has(id):
		return
	var e = toys[id].b
	if push and is_instance_valid(e) and not toys[id].u.get("turret", false):
		var p: Vector3 = e.global_position - from
		p.y = 0.0
		e.apply_central_impulse((p.normalized() * 2.5 + Vector3.UP * 1.0) * minf(e.mass, 30.0))
	_hurt_toy(id, dmg, by_team, by_pid)


func heal_toys(t: int, pos: Vector3, r: float, amt: float) -> void:
	for id in toys:
		var o: Dictionary = toys[id]
		if o.t == t and o.hp < o.max and is_instance_valid(o.b) and o.b.global_position.distance_to(pos) < r:
			o.hp = minf(o.max, o.hp + amt)
			o.b.state = _hp_state(o.hp, o.max)


## Abilities vs buildings: the enemy's wall pieces and towers within r of pos (inside a cone of half-angle
## deg around fwd; 180 = all round) take dmg. At most `most` of them, nearest first.
func hit_buildings(t: int, pos: Vector3, fwd: Vector3, r: float, deg: float, dmg: float, most: int, by_pid := 0) -> int:
	var e := 1 - t
	var cosv := cos(deg_to_rad(deg))
	var hits: Array = []
	if walls_open(e):
		for i in pieces[e].size():
			var pc: Dictionary = pieces[e][i]
			if not pc.on:
				continue
			var to: Vector3 = pc.pos - pos
			to.y = 0.0
			var dd := maxf(0.0, to.length() - 0.6)
			if dd < r and (deg >= 180.0 or to.length() < 0.8 or fwd.dot(to.normalized()) >= cosv):
				hits.append([dd, "piece", i])
	for i in TOWERS.size():
		var tw = towers[e][i]
		if tw == null or not tower_open(e, i):
			continue
		var b = game.entities.get(tw.eid)
		if b == null:
			continue
		var to2: Vector3 = b.global_position - pos
		to2.y = 0.0
		var dd2 := maxf(0.0, to2.length() - 0.8)
		if dd2 < r and (deg >= 180.0 or fwd.dot(to2.normalized()) >= cosv):
			hits.append([dd2, "tower", b])
	hits.sort_custom(func(a, b): return a[0] < b[0])
	var n := 0
	var bm := (LunchHeroes.BOT_BLDG if by_pid < 0 else 1.0) * (1.5 if hero_of_pid(by_pid) == LunchHeroes.hero_idx("bea") else 1.0)
	for h in hits:
		if n >= most:
			break
		n += 1
		if h[1] == "piece":
			_damage_piece(e, h[2], dmg * bm, t, by_pid)
		else:
			_damage_tower(h[2], dmg * bm, t, by_pid)
	return n


func hit_building(b, dmg: float, by_team: int, by_pid := 0) -> void:
	if b.has_meta("piece"):
		var info = piece_of.get(b.eid)
		if info != null:
			_damage_piece(info[0], info[1], dmg, by_team, by_pid)
	elif b.has_meta("tower"):
		_damage_tower(b, dmg, by_team, by_pid)


## Returns true if the toy broke.
func _hurt_toy(id: int, dmg: float, by_team: int, by_pid := 0) -> bool:
	if not toys.has(id):
		return true
	var d: Dictionary = toys[id]
	if by_team == d.t:
		return false
	if d.has("camp"):
		_camp_aggro(int(d.camp), by_pid)
	if d.get("sugar", false):
		dmg *= RUSH_TAKEN
	d.hp -= dmg
	if by_pid != 0 and dmg >= 1.0 and is_instance_valid(d.b):
		hit_fx(1, id, d.b.global_position, int(roundf(dmg)), hit_flags | (LunchHeroes.HF_KILL if d.hp <= 0.0 else 0), by_pid, 0)
	if d.hp <= 0.0:
		_kill_toy(id, by_team, by_pid)
		return true
	d.b.state = _hp_state(d.hp, d.max)
	return false


# ------------------------------------------------------------------ waves and sends

func _waves_tick() -> void:
	if _clock < _wave_at or _quiet:
		return
	_wave_at += WAVE_EVERY
	_waves += 1
	for t in 2:
		var n: int = slots[t].size()
		for lane in 2:
			var robots := 3 + maxi(0, n - 3) + (2 if _recess else 0)
			var lobbers := 2 + maxi(0, n - 3) / 2
			var tanks := 1 if _waves % 3 == 0 else 0
			var megas := 1 if lane_broken(1 - t, lane) else 0
			var mega_wave: bool = lane_broken(1 - t, 0) and lane_broken(1 - t, 1)
			var sugar: bool = _clock < float(rush_until[t])
			var base := _chest_out(t, lane)
			var k := 0
			for list in [[WAVE_ROBOT, 2, robots], [WAVE_LOBBER, 0, lobbers], [WAVE_TANK, 0, tanks], [WAVE_MEGA, 2, megas]]:
				for i in int(list[2]):
					var at := base + Vector3(_f(t) * -(k % 3) * 0.9, 0, -(k / 3) * 0.9 + randf_range(-0.2, 0.2))
					var ex := {}
					if mega_wave and list[0] != WAVE_MEGA and list[0] != WAVE_TANK:
						ex["mul"] = MEGA_WAVE
					if sugar:
						ex["sugar"] = true
					_spawn_toy(t, int(list[1]), list[0], at, 0, lane, ex)
					k += 1
			# Queued sends join this wave (up to the cap of sent toys alive on the lane).
			var alive := 0
			for id in toys:
				if toys[id].t == t and toys[id].lane == lane and toys[id].sent:
					alive += 1
			var q: Array = chest_q[t][lane]
			while not q.is_empty() and alive < SEND_CAP:
				var it: Array = q.pop_front()
				var u: Dictionary = UNITS[it[0]][int(it[1]) - 1]
				_spawn_toy(t, int(it[0]), u, base + Vector3(randf_range(-1.2, 1.2), 0, randf_range(-1.0, 0.5)), int(it[2]), lane, {"sent": true})
				alive += 1
			game.fx("poof", base + Vector3.UP * 0.6, 1.5)


func _send_why(t: int, lane: int, i: int, pid: int) -> String:
	var s = _slot_of(pid)
	if s == null or teams.get(pid, -1) != t:
		return "team"
	if hero_of_pid(pid) < 0:
		return "hero"
	var sd: Dictionary = SENDS[i]
	if _clock < float(sd.at):
		return "locked"
	if i == SENDS.size() - 1 and _clock < float(boss_at[t][lane]):
		return "boss"
	if _clock < float(s.send_t):
		return "rate"
	if float(s.wallet) < float(sd.cost):
		return "money"
	return ""


## A send: its toys join the next wave out of that chest; the sender's allowance goes up for good.
func _send(t: int, lane: int, i: int, pid: int) -> String:
	var why := _send_why(t, lane, i, pid)
	if why != "":
		return why
	var s = _slot_of(pid)
	var sd: Dictionary = SENDS[i]
	pay(s, float(sd.cost))
	s.inc = float(s.inc) + float(sd.inc)
	s.send_t = _clock + SEND_RATE
	sent_n[pid] = sent_n.get(pid, 0) + 1
	var q: Array = chest_q[t][lane]
	if i == SENDS.size() - 1:
		boss_at[t][lane] = _clock + BOSS_CD
		var look: int = BOSS_LOOKS[boss_n[t][lane] % BOSS_LOOKS.size()]
		boss_n[t][lane] += 1
		q.append([look, 4, pid])
	else:
		for g in sd.units:
			for k in int(g[2]):
				q.append([int(g[0]), int(g[1]), pid])
	game.fx("tape", _at(t, CHEST[lane], 1.2), 1.0)
	return ""


# ------------------------------------------------------------------ towers

func _build_tower(t: int, i: int) -> void:
	var kind: String = TOWERS[i][2]
	var col: Color = TEAM_COLORS[t]
	var parts: Array
	var h := 3.0
	if kind == "roof":
		h = 3.4
		parts = [{"size": Vector3(1.1, h, 1.1), "color": Color(0.82, 0.8, 0.75)},
			{"size": Vector3(1.4, 0.3, 1.4), "offset": Vector3(0, h * 0.5 - 0.1, 0), "color": col, "nocol": true},
			{"shape": "cyl", "radius": 0.5, "height": 0.25, "offset": Vector3(0, h * 0.5 + 0.15, 0), "color": Color(0.3, 0.6, 0.9), "nocol": true},
			{"shape": "cyl", "radius": 0.1, "height": 0.5, "offset": Vector3(0, h * 0.5 + 0.45, 0), "color": WHITE, "nocol": true}]
	elif kind == "inner":
		parts = [{"shape": "cyl", "radius": 0.65, "height": h, "color": Color(0.35, 0.6, 0.85)},
			{"shape": "cyl", "radius": 0.85, "height": 0.25, "offset": Vector3(0, h * 0.5 - 0.1, 0), "color": col, "nocol": true},
			{"shape": "cyl", "radius": 0.12, "height": 0.6, "offset": Vector3(0, h * 0.5 + 0.3, 0), "color": WHITE, "nocol": true},
			{"shape": "cyl", "radius": 0.4, "height": 0.08, "offset": Vector3(0, h * 0.5 + 0.6, 0), "color": Color(0.5, 0.8, 1.0), "nocol": true}]
	else:
		parts = [{"size": Vector3(1.1, h, 1.1), "color": Color(0.85, 0.85, 0.9)},
			{"size": Vector3(1.45, 0.45, 1.45), "offset": Vector3(0, h * 0.5 - 0.1, 0), "color": col, "nocol": true},
			{"shape": "cyl", "radius": 0.12, "height": 1.0, "offset": Vector3(0, h * 0.5 + 0.1, -0.55), "rot": Vector3(90, 0, 0), "color": BLACK, "nocol": true}]
	var names := {"outer": "OUTER TOWER", "inner": "INNER TOWER", "roof": "ROOF SPRINKLER"}
	var e = game.spawn("prop", _at(t, TOWERS[i][0], h * 0.5), {"parts": parts, "frozen": true, "nograb": true, "mass": 80.0,
		"fragility": 0.0, "name": "%s %s" % [TEAM_NAMES[t], names[kind]], "status": HP_TEXT, "status_near": 24.0, "label_h": h * 0.5 + 0.6})
	e.set_meta("tower", [t, i])
	var mx: float = TOWER_HP[kind] * (1.0 + TOWER_PER_KID * maxi(0, team_size - 3))   # (bigger teams, bigger waves: sturdier towers)
	towers[t][i] = {"eid": e.eid, "kind": kind, "lane": int(TOWERS[i][1]), "hp": mx, "max": mx, "cd": 1.0, "tgt": null, "tgt2": null,
		"ramp": 0, "force": null, "force_t": 0.0}


func _damage_tower(b, dmg: float, by_team: int, by_pid := 0) -> void:
	var ti: Array = b.get_meta("tower")
	var t: int = ti[0]
	var tw = towers[t][ti[1]]
	if tw == null or tw.eid != b.eid or by_team == t or not tower_open(t, ti[1]):
		return
	if _clock < FORTIFY_UNTIL:
		dmg *= 0.5
	# Backdoor protection: with none of the attackers' toys within 10 m, a tower takes 75% less.
	if _toys_near(by_team, b.global_position, 16.0 if tw.kind == "roof" else 10.0) == 0:   # (the roof stands behind the clubhouse: attackers' toys stop in front)
		dmg *= 0.25
	if _recess:
		dmg *= 1.5
	tw.hp -= dmg
	b.state = _hp_state(tw.hp, tw.max)
	if tw.hp > 0.0:
		if _snd_ok(["tower", b.eid], 0.25):
			sfx("lw_tower_hit", b.global_position + Vector3.UP, 1.0, 1.0 - 0.05 * int(b.state))
		if _snd_ok(["alert", t, ti[1]], 8.0):
			team_cue(t, "lw_alert", 0.8)
	if tw.hp <= 0.0:
		towers[t][ti[1]] = null
		towers_down[by_team] += 1
		game.fx("boom", b.global_position, 1.6)
		sfx("lw_wall_break", b.global_position + Vector3.UP, 1.6, 0.8)
		team_cue(t, "lw_lost", 0.9)
		team_cue(by_team, "lw_gain", 0.8)
		game.despawn(b.eid)
		if first_tower_t < 0.0:
			first_tower_t = _clock
		for s in slots[by_team]:
			earn(s, 120.0 + (50.0 if s.pid == by_pid else 0.0))
		_share_xp(by_team, b.global_position, 20.0, 100.0 * 1.0, [])
		feed("tower", by_pid, -1, by_team)
		var lane := int(TOWERS[ti[1]][1])
		if lane >= 0 and lane_broken(t, lane) and first_broken_t < 0.0:
			first_broken_t = _clock


func _towers_tick(dt: float) -> void:
	for t in 2:
		for i in TOWERS.size():
			var tw = towers[t][i]
			if tw == null:
				continue
			var b = game.entities.get(tw.eid)
			if b == null:
				towers[t][i] = null
				continue
			tw.cd -= dt
			if tw.cd > 0.0:
				# the charge-up whine before a shot at a target still in range (pitch climbs as it ramps on a kid)
				var tg = tw.tgt
				if tw.cd <= TOWER_CHARGE and tw.cd + dt > TOWER_CHARGE and tg != null and is_instance_valid(tg) and _near2(tg.global_position, b.global_position, _tower_range(tw, tg) + 0.5):
					sfx("lw_tower_charge", b.global_position + Vector3.UP * 1.7, 0.8, 1.0 + 0.12 * int(tw.ramp))
				continue
			var pos: Vector3 = b.global_position
			var tgt = _tower_target(t, tw, pos, null)
			if tgt == null:
				tw.ramp = 0
				continue
			tw.cd = 1.0
			_tower_shoot(t, tw, pos, tgt)
			if tw.kind == "roof":   # two targets at once
				var t2 = _tower_target(t, tw, pos, tgt)
				if t2 != null:
					_tower_shoot(t, tw, pos, t2)


const TOWER_CHARGE := 0.3


func _tower_range(tw: Dictionary, q) -> float:
	var r: float = TOWER_RANGE[tw.kind]
	if tw.kind == "roof" and q != null and q.has_meta("is_player") and _in_yard(q.global_position, 1 - teams.get(q.peer_id, 0)):
		r = TOWER_KIDS_YARD
	return r


## Tower aggro, League-style: a kid who just hit one of our kids in range, else the current target while it
## stays in range, else the nearest enemy toy, else the nearest enemy kid.
func _tower_target(t: int, tw: Dictionary, pos: Vector3, skip):
	var e := 1 - t
	var f = tw.force
	if f != null and f != skip and _clock < float(tw.force_t) and is_instance_valid(f) and f.knocked <= 0.0 and _near2(f.global_position, pos, _tower_range(tw, f) + 0.5):
		return f
	var cur = tw.tgt
	if cur != null and cur != skip and is_instance_valid(cur) and _tower_ok(t, cur) and _near2(cur.global_position, pos, _tower_range(tw, cur) + 0.5):
		return cur
	var best = null
	var bd := 1e9
	for id in toys:
		var o: Dictionary = toys[id]
		if o.t != e or not is_instance_valid(o.b) or o.b == skip:
			continue
		var dd: float = o.b.global_position.distance_to(pos)
		if dd < TOWER_RANGE[tw.kind] + 0.5 and dd < bd:
			bd = dd
			best = o.b
	if best == null:
		for p in players():
			if p == skip or not _tower_ok(t, p):
				continue
			var dd: float = Vector2(p.global_position.x - pos.x, p.global_position.z - pos.z).length()
			if dd < _tower_range(tw, p) and dd < bd:
				bd = dd
				best = p
	return best


func _tower_ok(t: int, q) -> bool:
	if q.has_meta("is_player"):
		return teams.get(q.peer_id, -1) == 1 - t and q.knocked <= 0.0 and not in_tent(q) and can_see(t, q)
	return toys.has(q.eid)


func _tower_shoot(t: int, tw: Dictionary, pos: Vector3, tgt) -> void:
	if tgt == tw.tgt and tgt.has_meta("is_player"):
		tw.ramp = mini(int(tw.ramp) + 1, 3)
	else:
		tw.ramp = 0
	if tw.tgt != tgt and tgt != tw.get("tgt2"):
		tw.tgt = tgt
	var top := pos + Vector3.UP * 1.7
	var to: Vector3 = tgt.global_position + Vector3.UP * 0.3
	shot_fx(top, to, top.distance_to(to) / 26.0, "dart" if tw.kind == "outer" else "water")
	var kid: bool = tgt.has_meta("is_player")
	var dmg: float = (45.0 if tw.kind == "roof" else (40.0 if kid else 50.0))
	if kid:
		dmg *= 1.0 + 0.3 * int(tw.ramp)
		hit_flags = LunchHeroes.HF_TOWER
		_hurt_kid(tgt, dmg, t, 0)
		hit_flags = 0
	elif toys.has(tgt.eid):
		var u: Dictionary = toys[tgt.eid].u
		dmg *= 2.0 if u.has("fly") else (0.7 if u.get("boss", false) else 1.0)
		_hurt_toy(tgt.eid, dmg, t)
	if tw.kind == "inner":   # the sprinkler: a 2 m splash with knockback
		var at: Vector3 = to
		game.fx("splash", at, 0.9)
		for id in toys.keys():
			if toys.has(id) and toys[id].t == 1 - t and is_instance_valid(toys[id].b) and toys[id].b != tgt and _near2(toys[id].b.global_position, at, 2.0):
				var mb = toys[id].b
				mb.apply_central_impulse((Vector3(mb.global_position.x - at.x, 0, mb.global_position.z - at.z).normalized() * 2.5 + Vector3.UP) * minf(mb.mass, 30.0))
				_hurt_toy(id, dmg * 0.4, t)


# ------------------------------------------------------------------ hero summons and ground effects

## BEA's BLOCK TURRET: a toy that doesn't move and shoots (x2 vs buildings). The oldest goes past the cap.
func turret(t: int, spot: Vector3, dps: float, pid: int, most: int) -> void:
	var mine: Array = []
	for id in toys:
		if toys[id].owner == pid and toys[id].u.get("turret", false):
			mine.append(id)
	while mine.size() >= most:
		var oldest: int = mine.pop_front()
		_kill_toy(oldest, -1, 0, false)
	_spawn_toy(t, 0, TURRET, spot, pid, -1, {"until": _clock + 20.0, "dmg": dps, "force": true})
	game.fx("poof", spot + Vector3.UP * 0.5, 1.2)


## BEA's BIG BLOCK BUDDY: a BRICK GOLEM on her side walks down the nearest lane.
func golem(t: int, pos: Vector3, hp: float, secs: float, pid: int) -> void:
	var lane := 0 if absf(pos.z - ALLEY_Z) > absf(pos.z) else 1
	var id := _spawn_toy(t, 0, UNITS[0][3], pos + _at(t, Vector2(-1.5, 0)) - _at(t, Vector2.ZERO), pid, lane, {"until": _clock + secs, "hp": hp, "force": true})
	if toys.has(id):
		# Start it at the nearest point of its lane.
		var d: Dictionary = toys[id]
		var best := 0
		var bd := 1e9
		for i in d.pts.size():
			var dd: float = (d.pts[i] as Vector3).distance_to(pos)
			if dd < bd:
				bd = dd
				best = i
		d.wp = best
	game.fx("boom", pos, 1.5)


## BEA's RALLY: her team's toys near her get faster and hit harder.
func rally(t: int, pos: Vector3, r: float, add: float, secs: float) -> void:
	for id in toys:
		var o: Dictionary = toys[id]
		if o.t == t and is_instance_valid(o.b) and o.b.global_position.distance_to(pos) < r:
			o.rally = add
			o.rally_t = _clock + secs


## KEV's FORT TIME: 4 cardboard panels in a ring round the spot, for secs.
func fort(t: int, spot: Vector3, secs: float, _pid: int) -> void:
	for k in 4:
		var a := TAU * k / 4.0 + PI * 0.25
		var at := spot + Vector3(cos(a), 0, sin(a)) * 2.0
		var e = game.spawn("prop", at + Vector3.UP * 0.9, {"size": Vector3(2.6, 1.8, 0.2), "color": Color(0.78, 0.62, 0.42), "frozen": true, "nograb": true,
			"mass": 40.0, "fragility": 0.0, "name": "%s fort" % TEAM_NAMES[t]})
		e.global_basis = Basis(Vector3.UP, -a + PI * 0.5)
		var id: int = e.eid
		later(secs, func(): game.despawn(id))
	game.fx("boom", spot, 1.2)


## BO's bubbles: a kid floats up, helpless.
func float_kid(q, secs: float, by_team: int, by_pid: int) -> void:
	if q == null or not is_instance_valid(q) or teams.get(q.peer_id, -1) != 1 - by_team or q.knocked > 0.0 and napping(q.peer_id):
		return
	q.knock(secs)
	var d: Dictionary = heroes.kid(q.peer_id)
	d.float_t = _clock + secs
	q.apply_central_impulse(Vector3.UP * 5.0 * q.mass)
	game.fx("splash", q.global_position + Vector3.UP, 1.0)
	zone_fx(q.global_position, 0.9, secs, "bubble")
	heroes.mitigate(q.peer_id, 0.0, by_pid)


## A ground effect: {pos, r, t, until, dps, by, slow?, kind, toss?, ally_haste?, ground?}.
func add_zone(z: Dictionary) -> void:
	z["next"] = _clock
	zones.append(z)
	zone_fx(z.pos, z.r, float(z.until) - _clock, str(z.kind))


func _zones_tick(dt: float) -> void:
	for i in range(zones.size() - 1, -1, -1):
		var z: Dictionary = zones[i]
		if _clock > float(z.until):
			zones.remove_at(i)
			continue
		var t: int = z.t
		var tick := _clock >= float(z.next)
		if tick:
			z.next = _clock + 0.5
		for id in toys.keys():
			var o: Dictionary = toys.get(id, {})
			if o.is_empty() or o.t == t or not is_instance_valid(o.b) or not _near2(o.b.global_position, z.pos, z.r):
				continue
			if o.u.has("fly") and z.get("ground", false):
				continue
			if z.has("slow"):
				o.b.set_meta("glued", _clock + 0.3)
			if tick:
				hit_flags = LunchHeroes.HF_ABIL
				_hurt_toy(id, float(z.dps) * 0.5, t, int(z.by))
				hit_flags = 0
				if z.get("toss", false) and toys.has(id):
					o.b.apply_central_impulse(Vector3.UP * 3.0 * minf(o.b.mass, 20.0))
		for q in players():
			if not _near2(q.global_position, z.pos, z.r):
				continue
			var qt: int = teams.get(q.peer_id, -1)
			if qt == t and z.has("ally_haste"):
				heroes.haste(q.peer_id, float(z.ally_haste), 0.3)
			if qt != 1 - t:
				continue
			if z.has("slow"):
				heroes.slow(q.peer_id, float(z.slow), 0.3)
			if tick:
				hit_flags = LunchHeroes.HF_ABIL
				_hurt_kid(q, float(z.dps) * 0.5, t, int(z.by))
				hit_flags = 0
				if z.get("toss", false):
					q.apply_central_impulse(Vector3.UP * 4.0 * q.mass)
	if not zones.is_empty():
		var any := false
		for z in zones:
			if z.kind == "volcano":
				any = true
		if any and fmod(_clock, 0.5) < dt:
			for z in zones:
				if z.kind == "volcano":
					game.fx("fire", z.pos + Vector3(randf_range(-1, 1), 0.3, randf_range(-1, 1)), 1.0)


# ------------------------------------------------------------------ kids

func max_hp(pid: int) -> float:
	return heroes.max_hp(pid) if heroes != null else 250.0


func in_tent(p) -> bool:
	return _near2(p.global_position, _at(teams.get(p.peer_id, 0), NAP_TENT), 3.0)


func napping(pid: int) -> bool:
	return nap_until.has(pid) and _clock < float(nap_until[pid])


## Team t can see kid q (PJ PIP's SNEAK hides him from towers, toys and targeting further than 4 m).
func can_see(t: int, q) -> bool:
	if heroes == null or not heroes.sneaking(q.peer_id):
		return true
	for p in players():
		if teams.get(p.peer_id, -1) == t and _near2(p.global_position, q.global_position, 4.0):
			return true
	return false


## A kid's hit on a kid (basic attacks and abilities): tower and toy aggro, then the damage.
func hit_kid(p, dmg: float, by_team: int, by_pid: int) -> void:
	_hurt_kid(p, dmg, by_team, by_pid, true)


func _hurt_kid(p, dmg: float, by_team: int, by_pid: int, kid_hit := false) -> void:
	var pid: int = p.peer_id
	var t: int = teams.get(pid, -1)
	if t == by_team or t < 0 or napping(pid) or heroes == null:
		return
	if kid_hit and by_pid != 0:
		_aggro(game.players_by_peer.get(by_pid), p)
	dmg = heroes.mitigate(pid, dmg, by_pid)
	if heroes.timed_out(pid):
		return
	kid_hurt[pid] = _clock
	kid_hp[pid] = float(kid_hp.get(pid, max_hp(pid))) - dmg
	if dmg >= 1.0:
		var hf: int = hit_flags
		if dmg >= 0.12 * max_hp(pid):
			hf |= LunchHeroes.HF_BIG
		if kid_hp[pid] <= 0.0 and not heroes.nonap(pid):
			hf |= LunchHeroes.HF_KILL
		hit_fx(0, pid, p.global_position, int(roundf(dmg)), hf, by_pid, pid)
	if kid_hp[pid] > 0.0:
		return
	if heroes.nonap(pid):
		kid_hp[pid] = 1.0
		return
	_ko(p, by_team, by_pid)


## A kid hit one of our kids: our towers in range of both, and our toys near the attacker, go for them (2 s).
func _aggro(attacker, victim) -> void:
	if attacker == null or not is_instance_valid(attacker):
		return
	var vt: int = teams.get(victim.peer_id, 0)
	for i in TOWERS.size():
		var tw = towers[vt][i]
		if tw == null:
			continue
		var b = game.entities.get(tw.eid)
		if b == null:
			continue
		var r: float = _tower_range(tw, attacker)
		if _near2(b.global_position, victim.global_position, r) and _near2(b.global_position, attacker.global_position, r):
			tw.force = attacker
			tw.force_t = _clock + 2.0
	for id in toys:
		var o: Dictionary = toys[id]
		if o.t == vt and is_instance_valid(o.b) and _near2(o.b.global_position, attacker.global_position, 8.0):
			o.force = attacker
			o.force_t = _clock + 2.0
			o.re = 0.0


## Knocked out: the KO bounty and XP (killer and assisters), K / D / A, then a nap in the tent.
func _ko(p, by_team: int, by_pid: int) -> void:
	var pid: int = p.peer_id
	var t: int = teams.get(pid, 0)
	var d: Dictionary = heroes.kid(pid)
	var lv := int(d.lv)
	var pos: Vector3 = p.global_position
	var killer := by_pid if by_pid != 0 and teams.get(by_pid, -1) == 1 - t and game.players_by_peer.has(by_pid) else 0
	var hitters: Array = []
	var last_t := -1e9
	for q in d.hitby:
		if _clock - float(d.hitby[q]) < ASSIST_T and teams.get(q, -1) == 1 - t and game.players_by_peer.has(q):
			hitters.append(q)
			if killer == 0 and float(d.hitby[q]) > last_t:
				last_t = float(d.hitby[q])
	if killer == 0 and not hitters.is_empty():
		for q in hitters:
			if is_equal_approx(float(d.hitby[q]), last_t):
				killer = q
	var assists: Array = []
	for q in hitters:
		if q != killer and _near2(game.players_by_peer[q].global_position, pos, ASSIST_R):
			assists.append(q)
	var first := killer != 0 and not _first_blood
	var vstreak := int(d.streak)
	if killer != 0:
		var gold := 60.0 + 6.0 * lv + clampf(20.0 * (int(d.streak) - 2), 0.0, 100.0) + (50.0 if not _first_blood else 0.0)
		_first_blood = true
		var ks = _slot_of(killer)
		if ks != null:
			earn(ks, gold, pos)
		var kd: Dictionary = heroes.kid(killer)
		kd.kills = int(kd.kills) + 1
		kd.streak = int(kd.streak) + 1
		for a in assists:
			var s = _slot_of(a)
			if s != null:
				earn(s, 40.0 / assists.size(), pos)
			heroes.kid(a).assists = int(heroes.kid(a).assists) + 1
		_share_xp(1 - t, pos, 0.0, 60.0 + 14.0 * lv, [killer] + assists)
	elif by_team >= 0 and by_team <= 1:
		_share_xp(by_team, pos, ASSIST_R, (60.0 + 14.0 * lv) * 0.5)
	if by_team >= 0 and by_team <= 1:
		team_kos[by_team] += 1
	d.deaths = int(d.deaths) + 1
	d.streak = 0
	d.hitby = {}
	d.chan = {}
	feed("ko", killer, pid, 1 - t)
	callout(killer, pid, first, vstreak)
	game.fx("poof", pos, 1.0)
	p._release()
	respawn(p, _at(t, NAP_TENT + Vector2(randf_range(-1.4, 1.4), randf_range(-1.0, 1.0)), 1.2))
	var nap: float = NAP_BASE + NAP_LV * lv + NAP_LATE * maxf(0.0, (_clock - 600.0) / 60.0) + (3.0 if _recess else 0.0)
	nap *= 1.0 + NAP_TEAM * maxi(0, team_size - 3)
	p.knock(nap)
	nap_until[pid] = _clock + nap
	kid_hp[pid] = max_hp(pid)


func _kids_tick(dt: float) -> void:
	for p in players():
		var pid: int = p.peer_id
		var t: int = teams.get(pid, 0)
		if not kid_hp.has(pid):
			kid_hp[pid] = max_hp(pid)
		kid_hp[pid] = minf(float(kid_hp[pid]), max_hp(pid))
		var pos: Vector3 = p.global_position
		if nap_until.has(pid) and _clock >= float(nap_until[pid]):   # the nap is over: up and at 'em
			nap_until.erase(pid)
			sfx("lw_respawn", pos + Vector3.UP, 0.9, 1.0, t, pid)
		# The fountain: the tent corner of your yard heals HP and energy fast. (The whole yard used to: defenders
		# healed 8% a second while fighting at their clubhouse, and full bot matches never ended in a steal.)
		if _near2(pos, _at(t, NAP_TENT), FOUNTAIN_R):
			heroes.heal(pid, max_hp(pid) * FOUNTAIN * dt)
			var d: Dictionary = heroes.kid(pid)
			d.en = minf(heroes.max_energy(pid), float(d.en) + heroes.max_energy(pid) * FOUNTAIN * dt)
		# Sandbox drags your feet.
		if absf(pos.x) < SANDBOX.x and absf(pos.z) < SANDBOX.y:
			var hv := Vector3(p.linear_velocity.x, 0, p.linear_velocity.z)
			p.apply_central_force(-hv * 9.0 * p.mass)


## A thrown kid counts as a hit on them (tower and toy aggro), no damage.
func on_slap(a, b) -> void:
	var ta: int = teams.get(a.peer_id, -1)
	var tb: int = teams.get(b.peer_id, -1)
	if ta >= 0 and tb >= 0 and ta != tb:
		_aggro(a, b)


# ------------------------------------------------------------------ targeting helpers (heroes use these)

## Enemy kids (awake, seen, not in their tent) and enemy toys within r of pos, inside a cone of half-angle deg.
func enemies_in(t: int, pos: Vector3, fwd: Vector3, r: float, deg: float) -> Array:
	var out: Array = []
	var cosv := cos(deg_to_rad(deg))
	for id in toys.keys():
		var o: Dictionary = toys[id]
		if o.t == t or not is_instance_valid(o.b):
			continue
		var to: Vector3 = o.b.global_position - pos
		if absf(to.y) > 2.5:
			continue
		to.y = 0.0
		if to.length() < r + _radius_of(o.b) and (deg >= 180.0 or to.length() < 0.6 or fwd.dot(to.normalized()) >= cosv):
			out.append(o.b)
	for q in players():
		if teams.get(q.peer_id, -1) != 1 - t or q.knocked > 0.0 and napping(q.peer_id) or in_tent(q) or not can_see(t, q):
			continue
		var to2: Vector3 = q.global_position - pos
		to2.y = 0.0
		if to2.length() < r + 0.35 and (deg >= 180.0 or to2.length() < 0.6 or fwd.dot(to2.normalized()) >= cosv):
			out.append(q)
	return out


## The basic attack's target: an enemy kid, toy or open building within reach, nearest the aim (angle first,
## then distance).
func target_at_aim(t: int, pos: Vector3, fa: Vector3, rng: float, deg: float):
	var best = null
	var bs := 1e9
	var cands: Array = enemies_in(t, pos, fa, rng, deg)
	for i in TOWERS.size():
		var tw = towers[1 - t][i]
		if tw != null and tower_open(1 - t, i):
			var b = game.entities.get(tw.eid)
			if b != null:
				cands.append(b)
	if walls_open(1 - t):
		for pc in pieces[1 - t]:
			if pc.on:
				var pe = game.entities.get(pc.eid)
				if pe != null:
					cands.append(pe)
	for c in cands:
		var to: Vector3 = c.global_position - pos
		to.y = 0.0
		var r := _radius_of(c) if not c.has_meta("is_player") else 0.35
		if to.length() > rng + r:
			continue
		var ang := 0.0 if to.length() < r + 0.6 else rad_to_deg(fa.angle_to(to.normalized()))
		if ang > deg:
			continue
		var score := ang + to.length() * 2.0
		if score < bs:
			bs = score
			best = c
	return best


## The first enemy along a line (kids; toys too if toys_block), within `width` of it.
func first_in_line(t: int, pos: Vector3, dir: Vector3, length: float, width: float, toys_block: bool):
	var best = null
	var bd := length
	for c in enemies_in(t, pos, dir, length, 90.0):
		if not toys_block and not c.has_meta("is_player"):
			continue
		var to: Vector3 = c.global_position - pos
		to.y = 0.0
		var along := to.dot(dir)
		var side := (to - dir * along).length()
		var r := 0.35 if c.has_meta("is_player") else _radius_of(c)
		if along > 0.0 and along < bd and side < width + r:
			bd = along
			best = c
	return best


func toys_near(t: int, pos: Vector3, r: float) -> int:
	return _toys_near(t, pos, r)


func _toys_near(t: int, pos: Vector3, r: float) -> int:
	var n := 0
	for id in toys:
		var d: Dictionary = toys[id]
		if d.t == t and is_instance_valid(d.b) and _near2(d.b.global_position, pos, r):
			n += 1
	return n


## WALKIE-TALKIE: your team's tower or toy nearest the crosshair (any distance).
func walkie_target(t: int, p):
	var fa: Vector3 = heroes.flat_aim(p)
	var pos: Vector3 = p.global_position
	var best = null
	var ba := 30.0
	var cands: Array = []
	for i in TOWERS.size():
		if towers[t][i] != null:
			var b = game.entities.get(towers[t][i].eid)
			if b != null:
				cands.append(b.global_position)
	for id in toys:
		if toys[id].t == t and is_instance_valid(toys[id].b):
			cands.append(toys[id].b.global_position)
	for c in cands:
		var to: Vector3 = c - pos
		to.y = 0.0
		if to.length() < 3.0:
			continue
		var ang := rad_to_deg(fa.angle_to(to.normalized()))
		if ang < ba:
			ba = ang
			best = c
	return best


## A finished channel: WALKIE-TALKIE or recall.
func channel_done(p, c: Dictionary) -> void:
	var t: int = teams.get(p.peer_id, 0)
	match str(c.kind):
		"walkie":
			var to: Vector3 = c.to
			var side := _at(t, Vector2(1.6, 0)) - _at(t, Vector2.ZERO)
			respawn(p, Vector3(to.x + side.x, 1.2, to.z + randf_range(-0.8, 0.8)))
			game.fx("poof", to, 1.2)
		"recall":
			respawn(p, _at(t, NAP_TENT, 1.2))
			game.fx("tape", p.global_position + Vector3.UP, 1.2)


## Cast sounds: each ability's icon -> [audio/<event>/ folder (Kenney CC0 sounds already in the repo), pitch].
const CAST_SFX := {
	"bash": ["impact_heavy", 1.0], "tape": ["tape", 1.0], "flop": ["impact_heavy", 0.75], "fort": ["clunk", 1.0],
	"hug": ["puff", 1.2], "sticker": ["clink", 1.3], "juice": ["gulp", 1.0], "notnap": ["bell", 1.1],
	"peas": ["kart_pop", 1.4], "hop": ["jump", 1.1], "marbles": ["clink", 0.85], "slingshot": ["kart_boost", 0.8],
	"pillow": ["puff", 1.0], "sneak": ["poof", 1.3], "tackle": ["oof", 1.0], "pillowfight": ["puff", 0.85],
	"geyser": ["steam", 1.0], "fizzbomb": ["steam", 1.35], "socks": ["kart_charge", 1.2], "volcano": ["boom", 0.8],
	"glue": ["splat", 1.0], "turret": ["clunk", 1.25], "rally": ["whistle", 1.0], "golem": ["impact_heavy", 0.65],
	"bubble": ["kart_pop", 0.8], "boost": ["kart_boost", 1.2], "suds": ["splash", 1.2], "giantbubble": ["kart_pop", 0.6],
	"fetch": ["whistle", 1.3], "treat": ["gulp", 1.3], "raise": ["jingle", 1.0], "dogs": ["whistle", 0.85],
	"taunt": ["lw_taunt", 1.0],
}
const _Audio = preload("res://scripts/audio.gd")


func on_cast(pid: int, slot: int) -> void:
	var p = game.players_by_peer.get(pid)
	var hero: Dictionary = heroes.hero_of(pid) if heroes != null else {}
	if p == null or not is_instance_valid(p) or hero.is_empty():
		return
	# The cast flash: a ring in the hero's colour bursts out of the caster (an ultimate: bigger, a shake for them).
	var foot: Vector3 = p.global_position
	if ui != null:
		ui.cast_fx(pid, slot, foot, hero.c)
	_bcast_mode("_c_cast", [pid, slot, foot, hero.c])
	var sx: Array = CAST_SFX.get(str(LunchHeroes.ab_of(hero, slot).get("icon", "")), [])
	if sx.is_empty():
		return
	var at: Vector3 = p.global_position + Vector3.UP * 0.8
	var t: int = teams.get(pid, 0)
	if slot == 3:   # ultimates sound BIG: a sub hit with a crash and a long tail under the hero's own cast sound
		sfx("lw_ult", at, 1.5, sx[1] if sx[0] != "lw_taunt" else 1.0, t, pid)
	sfx(sx[0], at, 1.5 if slot == 3 else 1.0, sx[1], t, pid)


@rpc("authority", "call_remote", "unreliable")
func _c_cast(pid: int, slot: int, at: Vector3, c: Color) -> void:
	if ui != null:
		ui.cast_fx(pid, slot, at, c)


@rpc("authority", "call_remote", "unreliable")
func _c_sfx(event: String, at: Vector3, size: float, pitch: float) -> void:
	_Audio.at(event, at, size, pitch)


## Server: a sound everyone hears at a place (the host's own window too). team >= 0: a kid's or a team's sound,
## LoL / Dota readability: an enemy's is louder for you, a teammate's softer, your own full.
var sfx_log := {}           # labs: event -> how many times the server played it (team cues too)
var _snd_t := {}            # key -> clock: per-wall / per-tower rate limits (thuds) and team alert cooldowns


func sfx(event: String, at: Vector3, size := 1.0, pitch := 1.0, team := -1, by_pid := 0) -> void:
	if Net.lab != "":
		sfx_log[event] = int(sfx_log.get(event, 0)) + 1
	if not Net.dedicated:
		_c_sfx_t(event, at, size, pitch, team, by_pid)
	_bcast_mode("_c_sfx_t", [event, at, size, pitch, team, by_pid])


@rpc("authority", "call_remote", "unreliable")
func _c_sfx_t(event: String, at: Vector3, size: float, pitch: float, team: int, by_pid: int) -> void:
	var me := Net.my_id()
	if team >= 0 and by_pid != me:
		var mt := _cl_team(me)
		if mt >= 0:
			size *= ENEMY_LOUD if mt != team else MATE_SOFT
	_Audio.at(event, at, size, pitch)


const ENEMY_LOUD := 1.3
const MATE_SOFT := 0.8


## Server: true at most once per gap seconds for key (thuds on one wall piece, a team's alert).
func _snd_ok(key, gap: float) -> bool:
	if _clock - float(_snd_t.get(key, -1e9)) < gap:
		return false
	_snd_t[key] = _clock
	return true


## Server: a flat cue for one team's kids only (your tower under attack, lost, taken; the lunch back home).
func team_cue(t: int, event: String, vol := 0.8) -> void:
	if Net.lab != "":
		sfx_log[event] = int(sfx_log.get(event, 0)) + 1
	var peers := multiplayer.get_peers()
	for pid in Net.audience():
		if teams.get(pid, -1) != t:
			continue
		if pid == 1:
			if not Net.dedicated:
				_Audio.ui(event, vol)
		elif peers.has(pid):
			rpc_id(pid, "_c_cue", event, vol)


## Server: a flat cue for one kid (shop buy / sell).
func cue_to(pid: int, event: String, vol := 0.8) -> void:
	if Net.lab != "":
		sfx_log[event] = int(sfx_log.get(event, 0)) + 1
	if pid == 1:
		if not Net.dedicated:
			_Audio.ui(event, vol)
	elif multiplayer.get_peers().has(pid):
		rpc_id(pid, "_c_cue", event, vol)


@rpc("authority", "call_remote", "unreliable")
func _c_cue(event: String, vol: float) -> void:
	_Audio.ui(event, vol)


## Run f after secs (server clock).
func later(secs: float, f: Callable) -> void:
	_later.append([_clock + secs, f, hit_flags])   # (the hit flags of the cast that made it: ability, ultimate)


func _later_tick() -> void:
	if _later.is_empty():
		return
	var due: Array = []
	for i in range(_later.size() - 1, -1, -1):
		if _clock >= float(_later[i][0]):
			due.append(_later[i])
			_later.remove_at(i)
	for l in due:
		var f: Callable = l[1]
		if f.is_valid():
			hit_flags = int(l[2]) if (l as Array).size() > 2 else 0
			f.call()
			hit_flags = 0


# ------------------------------------------------------------------ economy

func earn(s: Dictionary, amount: float, at := Vector3.INF, last_hit := false) -> void:
	if amount <= 0.0:
		return
	s.wallet = float(s.wallet) + amount
	if at.is_finite() and s.pid > 0 and amount >= 1.0:
		coin_fx(s.pid, at, int(roundf(amount)), last_hit)


func pay(s: Dictionary, amount: float) -> void:
	s.wallet = float(s.wallet) - amount
	spent[s.pid] = spent.get(s.pid, 0.0) + amount


func income(s: Dictionary) -> float:
	return ALLOWANCE + float(s.inc)


func _allowance_tick(dt: float) -> void:
	_tick_t -= dt
	if _tick_t > 0.0:
		return
	_tick_t = TICK
	for t in 2:
		for s in slots[t]:
			s.wallet = float(s.wallet) + income(s) * _econ
			if hero_of_pid(s.pid) >= 0 and _gates_open:
				heroes.give_xp(s.pid, PASSIVE_XP)


# ------------------------------------------------------------------ player actions (lunch_ui.gd raw keys -> RPC)
## kind: 0 ultimate (F), 1 learn a slot (arg; Ctrl+F or a "+" click), 2 use item slot arg (1-6), 3 recall /
## buyback (B), 4 buy shop item arg (LunchItems.ORDER index), 5 sell item slot arg.
@rpc("any_peer", "call_remote", "reliable")
func _s_act(kind: int, arg: int) -> void:
	act(multiplayer.get_remote_sender_id(), kind, arg)


## The host's own keys call this directly. "" = done, else why not (labs).
func act(pid: int, kind: int, arg: int) -> String:
	var p = game.players_by_peer.get(pid)
	var s = _slot_of(pid)
	if p == null or not is_instance_valid(p) or heroes == null or s == null or hero_of_pid(pid) < 0:
		return "no kid"
	match kind:
		0:
			return heroes.cast(p, 3)
		1:
			return "" if heroes.rank_up(pid, clampi(arg, 0, 3)) else "can't"
		2:
			return LunchItems.use(heroes, p, arg)
		3:
			if napping(pid):
				return _buyback(p, s)
			if p.knocked > 0.0 or carrying_lunch(p):
				return "busy"
			heroes.channel(pid, "recall", RECALL_T)
			sfx("lw_recall", p.global_position + Vector3.UP, 0.9, 1.0, teams.get(pid, 0), pid)
			return ""
		4:
			if not _in_yard(p.global_position, teams.get(pid, 0)) or arg < 0 or arg >= LunchItems.ORDER.size():
				return "not home"
			var why := LunchItems.buy(heroes, pid, s, LunchItems.ORDER[arg])
			if why == "":
				cue_to(pid, "lw_buy", 0.7)
			return why
		5:
			if not _in_yard(p.global_position, teams.get(pid, 0)):
				return "not home"
			if not LunchItems.sell(heroes, pid, s, arg):
				return "empty"
			cue_to(pid, "lw_sell", 0.8)
			return ""
	return "?"


## Dota-style: a base price, more per level and a share of the kid's net worth (a fed kid pays more).
func buyback_cost(pid: int) -> int:
	if heroes == null:
		return 0
	var s = _slot_of(pid)
	return 100 + 10 * int(heroes.kid(pid).lv) + (int(net_worth(s) / 15.0) if s != null else 0)


## MOM'S PICK-UP: pay to wake up in the tent now (3 minute cooldown).
func _buyback(p, s: Dictionary) -> String:
	var pid: int = p.peer_id
	var d: Dictionary = heroes.kid(pid)
	if _clock < float(d.bb_t):
		return "cooldown"
	var c := buyback_cost(pid)
	if float(s.wallet) < c:
		return "money"
	pay(s, c)
	d.bb_t = _clock + BUYBACK_CD
	nap_until.erase(pid)
	p.knocked = 0.0
	kid_hp[pid] = max_hp(pid)
	game.fx("tape", p.global_position + Vector3.UP, 1.5)
	sfx("lw_respawn", p.global_position + Vector3.UP, 1.0, 1.0, teams.get(pid, 0), pid)
	return ""


# ------------------------------------------------------------------ client effects (projectiles, ground rings, coins, the kill feed)

func shot_fx(from: Vector3, to: Vector3, dur: float, kind: String) -> void:
	if ui != null:
		ui.shot(from, to, dur, kind)
	_bcast_mode("_c_shot_u", [from, to, dur, kind])


func zone_fx(pos: Vector3, r: float, dur: float, kind: String) -> void:
	if ui != null:
		ui.zone(pos, r, dur, kind)
	_bcast_mode("_c_zone_u", [pos, r, dur, kind])


func coin_fx(pid: int, at: Vector3, amount: int, last_hit := false) -> void:
	if pid == Net.my_id():
		if ui != null:
			ui.coin(at, amount, last_hit)
	elif Net.players.has(pid) and multiplayer.get_peers().has(pid):
		rpc_id(pid, "_c_coin", at, amount, last_hit)


## The kill feed: kind ko / tower / wall / alarm; a = who did it (0 = toys or a tower), b = who got it.
func feed(kind: String, a: int, b: int, team: int) -> void:
	var an := pname_of(a) if a != 0 else ""
	var bn := pname_of(b) if b != 0 and b != -1 else ""
	var ah := hero_of_pid(a) if a != 0 else -1
	var bh := hero_of_pid(b) if b != 0 and b != -1 else -1
	if ui != null:
		ui.feed(kind, an, ah, bn, bh, team)
	_bcast_mode("_c_feed", [kind, an, ah, bn, bh, team])


func _bcast_mode(method: String, args: Array) -> void:
	var peers := multiplayer.get_peers()
	for pid in Net.audience():
		if pid != 1 and peers.has(pid):
			callv("rpc_id", [pid, method] + args)


@rpc("authority", "call_remote", "unreliable")
func _c_shot_u(from: Vector3, to: Vector3, dur: float, kind: String) -> void:
	if ui != null:
		ui.shot(from, to, dur, kind)


@rpc("authority", "call_remote", "unreliable")
func _c_zone_u(pos: Vector3, r: float, dur: float, kind: String) -> void:
	if ui != null:
		ui.zone(pos, r, dur, kind)


@rpc("authority", "call_remote", "reliable")
func _c_feed(kind: String, an: String, ah: int, bn: String, bh: int, team: int) -> void:
	if ui != null:
		ui.feed(kind, an, ah, bn, bh, team)


# ------------------------------------------------------------------ pings
## PINGS (League's smart ping / Dota's alt-click): G or middle click (pad: LB + R-stick click) marks the ground under
## the crosshair for your team, and the icon says what it means without words: on an enemy kid, toy or building it's
## GO (red, crossed swords), on one of your towers or your clubhouse it's DEFEND (blue shield), anywhere else HERE
## (yellow diamond). 3 pings a kid every 6 s. Your team's bots answer: the two nearest (people's pings only) drop
## farming and go there for 15 s (COMING! when it's far) and answer with an ON MY WAY ping (green arrow) on the spot.
## Urgent jobs still come first (hurt, our lunch, our clubhouse).
const PING_RATE := 3
const PING_WINDOW := 6.0
const PING_BOT_T := 15.0
const PING_KINDS := ["go", "defend", "here", "omw"]
var _ping_log := {}                    # pid -> [clocks of its last pings]
var pings_sent := []                   # labs: [team, kind, pid]


@rpc("any_peer", "call_remote", "reliable")
func _s_ping(at: Vector3) -> void:
	ping(multiplayer.get_remote_sender_id(), at)


## A kid pings `at` (the host's own key calls this). Returns the kind, or why not.
func ping(pid: int, at: Vector3) -> String:
	var t: int = teams.get(pid, -1)
	if t < 0 or not game.players_by_peer.has(pid):
		return "team"
	var log: Array = _ping_log.get(pid, [])
	log = log.filter(func(c): return _clock - float(c) < PING_WINDOW)
	if log.size() >= PING_RATE:
		_ping_log[pid] = log
		return "rate"
	log.append(_clock)
	_ping_log[pid] = log
	at = Vector3(clampf(at.x, -55.0, 55.0), 0.0, clampf(at.z, -21.0, 15.0))
	var kind := _ping_kind(t, at)
	_send_ping(t, kind, at, pid)
	if not (_slot_of(pid) != null and bool(_slot_of(pid).bot)) and not Net.is_bot(pid) and not (pid == 1 and _autopilot):
		_bots_answer(t, kind, at)
	return kind


func _ping_kind(t: int, at: Vector3) -> String:
	var e := 1 - t
	for q in players():
		if teams.get(q.peer_id, -1) == e and q.knocked <= 0.0 and _near2(q.global_position, at, 2.5) and can_see(t, q):
			return "go"
	for id in toys:
		var o: Dictionary = toys[id]
		if o.t != t and is_instance_valid(o.b) and _near2(o.b.global_position, at, 2.0):
			return "go"
	for side in [e, t]:
		for i in TOWERS.size():
			if towers[side][i] != null:
				var b = game.entities.get(towers[side][i].eid)
				if b != null and _near2(b.global_position, at, 3.0):
					return "go" if side == e else "defend"
		if _near2(_at(side, HOME), at, CLUB + 3.0):
			return "go" if side == e else "defend"
	return "here"


func _send_ping(t: int, kind: String, at: Vector3, pid: int) -> void:
	pings_sent.append([t, kind, pid])
	var k := PING_KINDS.find(kind)
	for q in players():
		if teams.get(q.peer_id, -1) != t:
			continue
		if q.peer_id == Net.my_id():
			if ui != null:
				ui.show_ping(k, at, pid)
		elif q.peer_id > 1 and not Net.is_bot(q.peer_id) and not bool(_slot_of(q.peer_id).get("bot", false) if _slot_of(q.peer_id) != null else false):
			rpc_id(q.peer_id, "_c_ping", k, at, pid)


@rpc("authority", "call_remote", "reliable")
func _c_ping(k: int, at: Vector3, pid: int) -> void:
	if ui != null:
		ui.show_ping(k, at, pid)


## The two nearest awake bots of team t go to a person's ping (the first answers ON MY WAY).
func _bots_answer(t: int, kind: String, at: Vector3) -> void:
	var cands: Array = []
	for sl in slots[t]:
		if not (sl.bot or Net.is_bot(sl.pid)) or napping(sl.pid):
			continue
		var q = game.players_by_peer.get(sl.pid)
		if q == null or not is_instance_valid(q) or carrying_lunch(q):
			continue
		cands.append([q.global_position.distance_to(at), sl])
	cands.sort_custom(func(a, b): return a[0] < b[0])
	for i in mini(2, cands.size()):
		var sl: Dictionary = cands[i][1]
		sl.brain["ping"] = {"at": at, "kind": kind, "until": _clock + PING_BOT_T, "arrived": -1.0}
		if sl.brain.has("think"):
			sl.brain["think"] = minf(float(sl.brain.think), randf_range(0.3, 0.8))   # (a moment to react)
		if i == 0:
			later(randf_range(0.6, 1.2), func(): _send_ping(t, "omw", at, sl.pid))


## A bot answering a ping: walk (or COMING!) there and fight what's on it. True when it set the job.
func _bot_ping_plan(t: int, s: Dictionary, p, br: Dictionary) -> bool:
	var pg: Dictionary = br.get("ping", {})
	if pg.is_empty():
		return false
	var pos: Vector3 = p.global_position
	var at: Vector3 = pg.at
	if _clock > float(pg.until) or float(pg.arrived) > 0.0 and _clock - float(pg.arrived) > 5.0:
		br.ping = {}
		return false
	if _near2(pos, at, 7.0) and float(pg.arrived) < 0.0:
		pg.arrived = _clock
	var foe = _nearest_enemy(t, at, 9.0)
	if foe != null and _near2(pos, at, 16.0):
		br.do = "fight"
		br.tgt = foe
		br.foe = foe
		pg.arrived = -1.0 if not _near2(pos, at, 7.0) else _clock   # (still a fight on it: stay)
		return true
	if str(pg.kind) == "go":
		for i in TOWERS.size():
			var tw = towers[1 - t][i]
			if tw != null and tower_open(1 - t, i):
				var b = game.entities.get(tw.eid)
				if b != null and _near2(b.global_position, at, 4.0) and _near2(pos, at, 16.0):
					br.do = "fight"
					br.tgt = b
					return true
	br.do = "lane"
	br.goal = at
	br.tgt = _bot_lane_target(t, s, pos)
	return true


@rpc("authority", "call_remote", "unreliable")
func _c_coin(at: Vector3, amount: int, last_hit := false) -> void:
	if ui != null:
		ui.coin(at, amount, last_hit)


# ------------------------------------------------------------------ bots
## Bots are player bodies with fake inputs: the same heroes, levels, items and abilities as people, a bit
## weaker (x0.85 damage) and clumsy (a random delay on every decision). They lane behind their wave, last-hit
## most of the time, fight when they have the numbers, go home hurt, shop at home, send from the chests,
## push lanes together (towers, then walls) and steal through a gap.

func _bots_tick(dt: float) -> void:
	if OS.has_environment("LW_DEBUG") and fmod(_clock, 5.0) < dt and _clock > STEAL_AT:
		for t in 2:
			var hist := {}
			var near := 0
			for sl in slots[t]:
				var k := str(sl.brain.get("do", "?"))
				hist[k] = int(hist.get(k, 0)) + 1
				var q = game.players_by_peer.get(sl.pid)
				if q != null and not napping(sl.pid) and _near2(q.global_position, _at(1 - t, HOME), 30.0):
					near += 1
			print("END t=%d team%d push=%s up=%d/%d near=%d gap=%s window=%s edge=%.2f do=%s" % [int(_clock), t, _push[t].get("on", false), _kids_up(t),
				_kids_up(1 - t), near, _nearest_gap(1 - t, _at(1 - t, HOME)) != Vector3.INF, _steal_window(t), _edge(t, 8.0), hist])
	for t in 2:
		_push_tick(t)
		for s in slots[t]:
			if (s.bot and _bots_on) or (s.pid == 1 and _autopilot) or Net.is_bot(s.pid):   # (--bot clients too)
				_bot(t, s, dt)


func _bot_lane(t: int, s: Dictionary) -> int:
	return slots[t].find(s) % 2


func _bot(t: int, s: Dictionary, dt: float) -> void:
	var p = game.players_by_peer.get(s.pid)
	if p == null or not is_instance_valid(p):
		return
	var br: Dictionary = s.brain
	if not br.has("think"):
		br.merge({"think": randf() * 1.0, "goal": p.global_position, "do": "", "tgt": null, "pb": 0, "front": randf_range(-1.5, 1.5),
			"ab_t": randf_range(0.5, 1.5), "shop_t": 0.0, "send_t": randf_range(20.0, 40.0)})
	var pos: Vector3 = p.global_position
	var b := 0
	if hero_of_pid(s.pid) < 0 or not _gates_open and not Net.lab.begins_with("lunch_"):
		game.inputs[s.pid] = {"m": Vector2.ZERO, "r": Vector2.ZERO, "a": p.facing, "b": 0}
		return
	br.think -= dt
	if br.think <= 0.0:
		br.think = randf_range(0.35, 0.7)
		_bot_plan(t, s, p, br)
		_bot_walkie(t, s, p, br)
	var goal: Vector3 = br.goal
	var tgt = br.tgt
	var hero: Dictionary = heroes.hero_of(s.pid)
	var rng: float = heroes.attack_range(s.pid)
	var in_reach := false
	if tgt != null and is_instance_valid(tgt) and br.do in ["fight", "lane", "push"]:
		var keep: float = (rng - 1.0) if hero.ranged else 0.9
		var tp: Vector3 = tgt.global_position
		var d2 := Vector2(tp.x - pos.x, tp.z - pos.z).length()
		in_reach = d2 <= rng + (_radius_of(tgt) if not tgt.has_meta("is_player") else 0.35) - 0.1
		if br.do != "push" or br.get("chase", false) or in_reach:
			goal = tp if d2 > keep else pos
	if br.do in ["steal", "steal_run"]:
		goal = _steal_goal(t, pos, br)
	elif br.do == "repair_go" and _in_box(goal, t) and not _in_box(pos, t):
		# A slab that fell inside our clubhouse: in through the gap (round the walls to it first).
		var door := _gap_door(t, pos)
		if door == Vector3.INF or _near2(pos, door, 1.4):
			pass
		else:
			goal = _detour(pos, door)
	elif br.do == "push" and _in_box(pos, 1 - t):
		pass    # (walking through a gap: no detours)
	else:
		goal = _bot_route(pos, goal)
	var to := Vector3(goal.x - pos.x, 0, goal.z - pos.z)
	var m := Vector2.ZERO
	var close := 0.5 if br.do in ["press", "repair_go", "lunch", "steal", "steal_run", "home"] else 1.0
	if to.length() > close:
		m = Vector2(to.x, to.z).normalized() * (0.85 if s.bot else 1.0)
	if br.do in ["recall", "walkie"]:
		m = Vector2.ZERO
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
	# Attack what's in reach (the hero module times the swings).
	if in_reach:
		var ta: Vector3 = tgt.global_position - pos
		ta.y = 0.0
		if ta.length() > 0.05:
			aim = ta.normalized()
		b |= 4
	# Abilities, now and then.
	br.ab_t = float(br.ab_t) - dt
	if br.ab_t <= 0.0:
		br.ab_t = randf_range(0.4, 1.0) if s.bot else 0.3
		var foe = br.get("foe")
		if foe == null or not is_instance_valid(foe):
			foe = tgt if tgt != null and is_instance_valid(tgt) else null
		heroes.bot_cast(p, foe, br)
		heroes.bot_items(p, foe, br)
	match br.do:
		"press":
			var key: String = br.get("key", "")
			if key != "" and buttons.pos_of(key).distance_to(pos) < 2.6:
				var pr: String = buttons.press(s.pid, "m", key.get_slice("|", 1))
				br.key = ""
				br.do = "done"
				br.think = 0.3
				br.pressed = pr
		"repair_go":
			var pe = game.entities.get(int(br.get("piece", 0)))
			if pe != null and is_instance_valid(pe) and _near2(pos, pe.global_position, 1.6):
				b |= 2
		"repair_carry":
			b |= 2
		"push":
			# A wall (br.wall): face it and hit.
			if br.get("wall", Vector3.INF) != Vector3.INF and _near2(pos, br.wall, rng + 1.1):
				var tw := Vector3(br.wall.x - pos.x, 0, br.wall.z - pos.z)
				if tw.length() > 0.05:
					aim = tw.normalized()
				if _near2(pos, br.wall, 1.6):
					m = Vector2.ZERO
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
	if absf(p.x) > 6.3 and absf(p.x) < 29.7 and p.z < -7.3 and p.z > -13.7:
		return "jg"
	if p.z < -13.6:
		return "alley"
	if absf(p.x) < 6.0 and p.z < -6.6:
		return "pocket"
	return "road"


## Next point to walk to on the way to goal: lanes join only at the yard mouths and the playground.
func _bot_route(pos: Vector3, goal: Vector3) -> Vector3:
	var a := _zone(pos)
	var b := _zone(goal)
	# The back yards (jungle): in and out through their hedge gaps (road side x 20, alley side x 10).
	if b == "jg" and a != "jg":
		var sx := signf(goal.x)
		var alley := a == "alley"
		var gap := Vector3(sx * (10.0 if alley else 20.0), 0, -15.0 if alley else -5.8)
		var inside := Vector3(gap.x, 0, -12.6 if alley else -8.3)
		if _near2(pos, gap, 1.0):
			return inside
		if a == "road" or a == "alley":
			return gap
		return _bot_route(pos, gap)
	if a == "jg" and b != "jg":
		var sx2 := signf(pos.x)
		var alley2 := b == "alley"
		var gap2 := Vector3(sx2 * (10.0 if alley2 else 20.0), 0, -15.0 if alley2 else -5.8)
		var inside2 := Vector3(gap2.x, 0, -12.6 if alley2 else -8.3)
		return gap2 if _near2(pos, inside2, 1.0) or (absf(pos.x - gap2.x) < 0.8) else inside2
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
	# Already alongside the box on that side: on to the corner nearer the goal. (Picking "the nearer corner"
	# every think sent bots back and forth between the two corners, stuck at the clubhouse side.)
	if absf(pos.z) >= CLUB + 0.6 and signf(pos.z) == s:
		return c2 if absf(goal.x - c2.x) < absf(goal.x - c1.x) else c1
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


func _hp_frac(pid: int) -> float:
	return float(kid_hp.get(pid, 1.0)) / maxf(1.0, max_hp(pid))


func _bot_plan(t: int, s: Dictionary, p, br: Dictionary) -> void:
	var pos: Vector3 = p.global_position
	var pid: int = s.pid
	br.tgt = null
	br.foe = null
	br.chase = false
	br.sieging = false
	if br.do in ["recall", "walkie"] and not (heroes.kid(pid).chan as Dictionary).is_empty():
		return
	if napping(pid):
		br.do = "nap"
		_bot_buyback(t, s, p)
		return
	# Carrying a wall: take it to the nearest gap.
	if p.grab_target != null and is_instance_valid(p.grab_target) and p.grab_target.has_meta("piece") and int(p.grab_target.get_meta("piece")) == t:
		var gap := _nearest_gap(t, pos)
		var held: int = p.grab_target.eid
		if br.get("do", "") != "repair_carry" or int(br.get("held", 0)) != held:
			br.held = held
			br.carry_since = _clock
		# Stuck with it for 20 s (wedged on a corner, a clubhouse full of toys): drop it and skip it a while.
		if gap != Vector3.INF and _clock - float(br.get("carry_since", _clock)) > 20.0:
			if not br.has("rep_skip"):
				br.rep_skip = {}
			br.rep_skip[held] = _clock + 30.0
			gap = Vector3.INF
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
		for cid in lunch_carriers[t]:
			var c = game.players_by_peer.get(cid)
			if c != null and c.global_position.distance_to(pos) < 40.0:
				br.do = "fight"
				br.tgt = c
				br.foe = c
				return
	if lunch_state[t] == 2 and is_instance_valid(lb) and lb.global_position.distance_to(pos) < 45.0:
		br.do = "lunch"
		br.goal = lb.global_position
		return
	var hp := _hp_frac(pid)
	var home := _at(t, HOME)
	var in_yard := _in_yard(pos, t)
	# Hurt: go home (recall when it's quiet), heal at the fountain, shop. Not while their team is mostly napping
	# and ours is pushing: that's the moment to end the game (unless nearly out).
	if bool(br.get("healing", false)) and hp >= 0.15 and bool(_push[t].get("on", false)) and _edge(t, 8.0) >= CRUSH_EDGE and not in_yard:
		br.healing = false
	if hp < (0.15 if bool(_push[t].get("on", false)) and _edge(t, 8.0) >= CRUSH_EDGE else 0.3) or (br.get("healing", false) and hp < 0.92):
		br.healing = true
		if in_yard:
			_bot_shop(t, s, br)
			br.do = "home"
			br.goal = _at(t, NAP_TENT + Vector2(-2.5, -3.0))
			return
		if _nearest_enemy(t, pos, 12.0) == null and pos.distance_to(home) > 22.0 and randf() < 0.7:
			if act(pid, 3, 0) == "":
				br.do = "recall"
				return
		br.do = "home"
		br.goal = _at(t, NAP_TENT)
		return
	br.healing = false
	if in_yard:
		_bot_shop(t, s, br)
	# Enemy toys or kids at our clubhouse: defend.
	var threat = _nearest_enemy(t, home, 14.0)
	if threat != null and (pos.distance_to(home) < 28.0 or _walkie_ready(pid) and _kids_near(t, home, 20.0) < 2 and (threat.has_meta("is_player") or _toys_near(1 - t, home, 14.0) >= 3)):   # (far away with COMING! up: jump home to defend)
		br.do = "fight"
		br.tgt = threat
		br.foe = threat
		return
	# A person's ping (see PINGS): after the urgent jobs above.
	if _bot_ping_plan(t, s, p, br):
		return
	# Fallen walls near home: pick one up.
	var all_in: bool = bool(_push[t].get("on", false)) and bool(_push[t].get("all", false))
	if not all_in and randf() < 0.6 and _pieces_up(t) < pieces[t].size() and (str(br.get("do", "")) == "repair_go" or _repairers(t) < (2 if slots[t].size() >= 5 else 1)):
		var best = null
		var bd := 18.0
		for eid in piece_of:
			var info: Array = piece_of[eid]
			if info[0] != t or pieces[t][info[1]].on:
				continue
			var pe = game.entities.get(eid)
			if pe == null or _clock < float(br.get("rep_skip", {}).get(eid, 0.0)) or _mate_repairs(t, s, eid):
				continue
			var dd: float = pe.global_position.distance_to(pos)
			if dd < bd and int(pe.get_meta("grabbers", 0)) == 0:
				bd = dd
				best = pe
		if best != null:
			# Give up on a slab it can't reach in 15 s (stuck on a ledge, wedged in a corner): skip it for 30 s.
			if br.get("do", "") != "repair_go" or int(br.get("piece", 0)) != best.eid:
				br.rep_since = _clock
			elif _clock - float(br.get("rep_since", _clock)) > 15.0:
				if not br.has("rep_skip"):
					br.rep_skip = {}
				br.rep_skip[best.eid] = _clock + 30.0
				br.do = ""
				return
			br.do = "repair_go"
			br.piece = best.eid
			br.goal = best.global_position
			return
	# The team is pushing a lane: go with the group, towers, walls, steal.
	if _bot_push_plan(t, s, p, br):
		return
	# A send from a TOY CHEST now and then (when the wallet's still fat after shopping).
	if br.do == "press" and str(br.get("key", "")) != "" and _clock < float(br.get("press_until", 0.0)) and not all_in:
		return
	if (in_yard or float(s.wallet) > 800.0) and _clock > float(br.send_t) and _bot_send(t, s, br):   # (rich: walk to a chest)
		return
	br.wall = Vector3.INF
	# The ICE CREAM TRUCK: from 8:00, a team with 2+ more kids up than the other goes for it together, or 1+
	# after a won fight (League teams take Baron off one pick: its SUGAR RUSH waves are how they close).
	var up_d := _kids_up(t) - _kids_up(1 - t)
	if truck_up() and (up_d >= 2 or up_d >= 1 and _edge(t, 20.0) >= WON_EDGE) and _nearest_kid(1 - t, pos, 9.0, t) == null:
		var tr = toys.get(int(camps[camps.size() - 1].ids[0]))
		if tr != null:
			br.do = "fight"
			br.tgt = tr.b
			return
	# Jungle: WES clears his side's camps between fights; anyone takes a camp right next to them.
	var jr := 40.0 if is_wes(pid) else 6.0
	var camp = _camp_for(t, pos, jr)
	if camp != null and _nearest_kid(1 - t, pos, 10.0, t) == null and hp > 0.5:
		br.do = "fight"
		br.tgt = camp
		return
	# A fight: an enemy kid near and we have the numbers (or they're hurt).
	var foe = _nearest_kid(1 - t, pos, 7.5, t)
	if foe != null:
		var mates := _kids_near(t, foe.global_position, 9.0)
		var them := _kids_near(1 - t, foe.global_position, 9.0)
		if mates >= them or _hp_frac(foe.peer_id) < 0.4:
			br.do = "fight"
			br.tgt = foe
			br.foe = foe
			return
	# The lane: behind our wave's front, hitting toys (last hits mostly), out of enemy tower range alone.
	br.do = "lane"
	var lane := _bot_lane(t, s)
	var hero: Dictionary = heroes.hero_of(pid)
	var back: float = (heroes.attack_range(pid) - 1.0) if hero.ranged else 1.5
	var fx: float = _front_x(t, lane) - _f(t) * (back + float(br.front))
	fx = clampf(fx, -27.5, 27.5)
	if _rating(t) < BEHIND and fx * _f(t) > 4.0:
		fx = _f(t) * 4.0   # (behind: farm on our half, under our towers)
	var gz: float = clampf(pos.z, -3.5, 3.5) if lane == 0 else ALLEY_Z
	var goal := Vector3(fx, 0, gz)
	# Don't stand under an enemy tower without toys to tank it.
	for i in TOWERS.size():
		var tw = towers[1 - t][i]
		if tw == null:
			continue
		var tb = game.entities.get(tw.eid)
		if tb != null and _near2(tb.global_position, goal, 10.0) and _toys_near(t, tb.global_position, 9.0) < 2:
			goal.x = tb.global_position.x - _f(t) * 10.5
	br.goal = goal
	br.tgt = _bot_lane_target(t, s, pos)


## WALKIE-TALKIE (COMING!) like a Dota TP scroll: a bot whose job is far away (45 m+: back to lane after shopping,
## joining a push, defending the clubhouse, chasing our stolen lunch) and nothing to fight here channels to the
## tower or toy of ours nearest that job, when it saves 25 m+ of walking. Not while hurt, carrying or fighting.
const WALKIE_FAR := 45.0
const WALKIE_SAVE := 25.0
const WALKIE_LAND := 18.0
func _walkie_ready(pid: int) -> bool:
	var d: Dictionary = heroes.kid(pid)
	var slot := LunchItems.has(d, "walkie")
	return slot >= 0 and _clock >= float(d.items[slot].cd) and _hp_frac(pid) >= 0.6


func _bot_walkie(t: int, s: Dictionary, p, br: Dictionary) -> void:
	var pid: int = s.pid
	if p.knocked > 0.0 or p.grab_target != null or napping(pid) or not (heroes.kid(pid).chan as Dictionary).is_empty():
		return
	if not str(br.get("do", "")) in ["lane", "push", "fight", "lunch", "home"]:
		return
	var slot := LunchItems.has(heroes.kid(pid), "walkie")
	if slot < 0 or _clock < float(heroes.kid(pid).items[slot].cd):
		return
	var pos: Vector3 = p.global_position
	var want: Vector3 = br.goal
	var tg = br.get("tgt")
	if str(br.do) == "fight" and tg != null and is_instance_valid(tg):
		want = tg.global_position
	if str(br.do) == "home":
		# Hurt and walking home: only when the fight is far behind (the recall does the same job; it's on B).
		return
	var far := Vector2(want.x - pos.x, want.z - pos.z).length()
	if far < WALKIE_FAR or _nearest_enemy(t, pos, 12.0) != null or _hp_frac(pid) < 0.6:
		return
	var best := Vector3.INF
	var bd := WALKIE_LAND
	for i in TOWERS.size():
		if towers[t][i] != null:
			var b = game.entities.get(towers[t][i].eid)
			if b != null and _near2(b.global_position, want, bd):
				bd = Vector2(b.global_position.x - want.x, b.global_position.z - want.z).length()
				best = b.global_position
	for id in toys:
		var o: Dictionary = toys[id]
		if o.t == t and int(o.lane) >= 0 and not o.has("camp") and is_instance_valid(o.b) and _near2(o.b.global_position, want, bd):
			bd = Vector2(o.b.global_position.x - want.x, o.b.global_position.z - want.z).length()
			best = o.b.global_position
	if best == Vector3.INF or far - bd < WALKIE_SAVE or _near2(best, pos, 3.0):
		return
	if LunchItems.use(heroes, p, slot, best) == "":
		br.do = "walkie"
		br.goal = pos
		br.tgt = null
		walkies[t] += 1
		if OS.has_environment("LW_DEBUG"):
			print("WALKIE t=%d team%d %s from x=%.0f z=%.0f to x=%.0f z=%.0f (job x=%.0f z=%.0f)" % [int(_clock), t, pname_of(pid), pos.x, pos.z, best.x, best.z, want.x, want.z])


## MOM'S PICK-UP like a Dota team: only to save the game (our lunch is being carried off, or their kids are at
## our clubhouse with its walls open) or to join a steal window of ours, with 12 s+ of nap left.
func _bot_buyback(t: int, s: Dictionary, p) -> void:
	var pid: int = s.pid
	if float(nap_until.get(pid, 0.0)) - _clock < 12.0 or _clock < float(heroes.kid(pid).bb_t) or float(s.wallet) < buyback_cost(pid):
		return
	var e := 1 - t
	var save: bool = lunch_state[t] == 1 or walls_open(t) and _kids_near(e, _at(t, HOME), 14.0) >= 2
	var go: bool = bool(_push[t].get("on", false)) and walls_open(e) and _edge(t, 4.0) >= WON_EDGE
	if (save or go) and randf() < 0.5:
		act(pid, 3, 0)


## A lane target: an enemy toy in reach; a dying one first most of the time (the last hit).
func _bot_lane_target(t: int, s: Dictionary, pos: Vector3):
	var rng: float = heroes.attack_range(s.pid) + 2.5
	var dmg: float = heroes.attack_dmg(s.pid)
	var best = null
	var bs := 1e9
	var last_hit := randf() < 0.7
	for id in toys:
		var o: Dictionary = toys[id]
		if o.t == t or o.has("camp") or not is_instance_valid(o.b) or float(o.u.get("fly", 0.0)) >= 2.0 and not heroes.hero_of(s.pid).ranged:
			continue
		var dd: float = o.b.global_position.distance_to(pos)
		if dd > rng:
			continue
		var score := dd
		if last_hit and o.hp <= dmg:
			score -= 50.0
		if score < bs:
			bs = score
			best = o.b
	if best == null:
		best = target_at_aim(t, pos, Vector3(_f(t), 0, 0), heroes.attack_range(s.pid) + 1.5, 180.0)
		if best != null and best.has_meta("is_player"):
			best = null
	return best


## Shopping at home: the next thing on the build list, if the wallet covers it.
func _bot_shop(t: int, s: Dictionary, br: Dictionary) -> void:
	if _clock < float(br.get("shop_t", 0.0)):
		return
	br.shop_t = _clock + randf_range(1.0, 3.0)
	var d: Dictionary = heroes.kid(s.pid)
	var hid := str(heroes.hero_of(s.pid).id)
	var fed := _enemy_fed(t, s.pid)
	for k in 4:
		var step: Array = LunchItems.bot_step(d, hid, float(s.wallet), fed)
		if step.is_empty():
			return
		if step[0] == "sell":
			if act(s.pid, 5, int(step[1])) != "":
				return
		elif act(s.pid, 4, LunchItems.idx(str(step[1]))) != "":
			return


## A fed enemy (Dota: someone on a streak): a kid of the other team 4+ KOs ahead of their naps, or 3+ levels
## above this bot. Bots then buy GOALIE PADS sooner.
func _enemy_fed(t: int, pid: int) -> bool:
	var my_lv := int(heroes.kid(pid).lv)
	for sl in slots[1 - t]:
		var d: Dictionary = heroes.kid(sl.pid)
		if int(d.kills) - int(d.deaths) >= 4 or int(d.lv) >= my_lv + 3:
			return true
	return false


## A send: the best unlocked one it can afford (after 14:00 only the BOSS) on the lane where its team's front is
## furthest forward. It walks to that chest and presses the button.
func _bot_send(t: int, s: Dictionary, br: Dictionary) -> bool:
	br.send_t = _clock + (3.5 if float(s.wallet) > 450.0 else randf_range(15.0, 35.0))   # (rich: keep sending)
	var keep := 100.0 if LunchItems.bot_next(heroes.kid(s.pid), str(heroes.hero_of(s.pid).id), _enemy_fed(t, s.pid)) != "" else 0.0   # (build done: spend it all on sends)
	if randf() < 0.35:
		keep = 20.0   # (sometimes a send before the next item: an economy that grows)
	var key := ""
	var lane := 0 if _front_x(t, 0) * _f(t) >= _front_x(t, 1) * _f(t) else 1
	var best := -1
	for i in range(SENDS.size() - 1, -1, -1):
		if i < SENDS.size() - 1 and _clock > 840.0 and float(s.wallet) < 600.0:   # (late: BOSS sends, unless rich)
			continue
		if _send_why(t, lane, i, s.pid) == "" and float(s.wallet) >= float(SENDS[i].cost) + keep:
			best = i
			break
	if best < 0:
		return false
	key = "m|send.%d.%d.%d" % [t, lane, best]
	br.do = "press"
	br.key = key
	br.press_until = _clock + 25.0
	br.goal = buttons.spot_for(key, 1.0)
	return true


func _nearest_kid(team: int, pos: Vector3, r: float, seen_by: int):
	var best = null
	var bd := r
	for q in players():
		if teams.get(q.peer_id, -1) != team or q.knocked > 0.0 or in_tent(q) or not can_see(seen_by, q):
			continue
		var dd: float = q.global_position.distance_to(pos)
		if dd < bd:
			bd = dd
			best = q
	return best


func _kids_near(team: int, pos: Vector3, r: float) -> int:
	var n := 0
	for q in players():
		if teams.get(q.peer_id, -1) == team and q.knocked <= 0.0 and _near2(q.global_position, pos, r):
			n += 1
	return n


# ------------------------------------------------------------------ bots: group pushes, towers, walls, steals
## Every 35-70 s (the first push 2.5-3.5 minutes in) a team's bots PUSH one lane together (the one with the
## fewest enemy towers left) for 100 s (longer while they're breaking in): they walk with the group, hit the
## lane's next tower when their toys tank it, and once the lane is broken hit the nearest wall piece. With a
## gap open and their lunch at home, ONE bot (the team's thief) goes in, grabs it and carries it home while
## the others escort. One bot stays home on guard when a team has 4+ bots.
const PUSH_FIRST := Vector2(150.0, 210.0)
const PUSH_GAP := Vector2(35.0, 70.0)
const PUSH_LEN := 100.0
const PUSH_MAX := 150.0
const STEAL_AT := 600.0     # bots only go for the lunch 10 minutes in (at 7:00 6v6 bot matches ended at 8-10 min)
const WON_EDGE := 1.5       # a won fight: the kids up of ours are 1.5x what's up of theirs (levels + items)
const LOST_EDGE := 0.6      # a lost fight: a push backs off under this (3v3: one of us napping is 0.67, two is 0.33)
const SIEGE_EDGE := 0.75    # at their clubhouse with a gap open: fight the defenders over this, back off under it
const GO_EDGE := 0.9        # a push on the timer or a wave starts only with this much of us up (no 2v3 dives)
const CARRY_T := 20.0       # a carry takes ~25 s: kids of theirs awake within this count against a steal window
const CRUSH_EDGE := 2.0     # their team mostly napping: hurt kids keep pushing, a hurt thief still goes in
const BEHIND := 0.8         # a team under 80% of the other's strength farms and defends (no timer pushes)
const AHEAD := 1.2          # ... over 120%: its pushes take the whole team (6v6's home guard too)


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
		elif a > -28.0:
			sum += a
			n += 1
	pu.gx = sum / n if n > 0 else -999.0
	pu.n = n
	var up_them := _kids_up(e)
	var rating := _rating(t)
	var edge := _edge(t, 8.0)
	if not pu.on:
		# Group up and push (like a real team): after a won fight (they have kids napping and what's left of
		# them is clearly weaker than us), on the timer, with a big wave of ours on a lane, or when our toys are
		# at their clubhouse. A team that's behind (levels and items) only goes after a won fight: it farms and
		# defends otherwise (no feeding dives).
		var won: bool = up_them < slots[e].size() and edge >= WON_EDGE and _clock > PICK_TIME + 120.0
		var behind: bool = rating < BEHIND
		var wave_lane := _big_wave_lane(t)
		if _clock > PICK_TIME + 30.0 and (won or not behind and edge >= GO_EDGE and (_clock >= pu.next or sieging or wave_lane >= 0)):
			pu.on = true
			pu.why = "won" if won else ("wave" if wave_lane >= 0 and _clock < pu.next else "timer")
			# The whole team goes (6v6's home guard too) after a won fight or when clearly ahead.
			pu.all = won or rating >= AHEAD
			_dbg_push(t, "START " + str(pu.why))
			pu.start = _clock
			pu.until = _clock + PUSH_LEN
			pu.thief = 0
			pu.pushes += 1
			# The lane with the fewest enemy towers left (ties: where our toys are furthest ahead).
			var left := [0, 0]
			for i in 4:
				if towers[e][i] != null:
					left[int(TOWERS[i][1])] += 1
			if left[0] != left[1]:
				pu.lane = 0 if left[0] < left[1] else 1
			elif wave_lane >= 0:
				pu.lane = wave_lane
			else:
				pu.lane = 1 if _front_x(t, 1) * _f(t) > _front_x(t, 0) * _f(t) + 4.0 else 0
		return
	# A lost fight (what's up of us is clearly weaker than what's up of them): back off and regroup, unless
	# the lunch is already on its way.
	if _edge(t, 4.0) < LOST_EDGE and lunch_state[e] != 1 and _clock - float(pu.start) > 10.0:
		pu.until = minf(pu.until, _clock)
	# Winning in their yard: keep at it (the steal window is now).
	elif walls_open(e) and busy > 0 and _edge(t, 4.0) >= 1.0:
		pu.until = minf(pu.start + PUSH_MAX * 1.5, maxf(pu.until, _clock + 10.0))
	if busy > 0 or sieging or lunch_state[e] != 0:
		pu.until = minf(pu.start + PUSH_MAX, maxf(pu.until, _clock + 8.0))
	if _clock > pu.until:
		pu.on = false
		pu.next = _clock + randf_range(PUSH_GAP.x, PUSH_GAP.y)
		_dbg_push(t, "END")
	if int(pu.thief) != 0:
		var th = game.players_by_peer.get(int(pu.thief))
		if th == null or not is_instance_valid(th) or th.knocked > 0.0 or not _in_yard(th.global_position, e):
			pu.thief = 0


## LW_DEBUG: a line per push start / end with both teams' strength (labs, full bot matches).
func _dbg_push(t: int, what: String) -> void:
	if not OS.has_environment("LW_DEBUG"):
		return
	var pu: Dictionary = _push[t]
	print("PUSH t=%d team%d %s lane=%d all=%s rating=%.2f edge=%.2f up=%d/%d walls=%d/%d towers=%d/%d win=%s" % [int(_clock), t, what, int(pu.lane),
		pu.get("all", false), _rating(t), _edge(t, 8.0), _kids_up(t), _kids_up(1 - t), _pieces_up(t), _pieces_up(1 - t), _towers_up(t), _towers_up(1 - t),
		_steal_window(t)])


## How many of team t's bots are fetching or carrying a wall slab now.
func _repairers(t: int) -> int:
	var n := 0
	for sl in slots[t]:
		if str(sl.brain.get("do", "")) in ["repair_go", "repair_carry"]:
			n += 1
	return n


## Is another of our bots already on its way to this slab? (one fetcher a slab, the rest keep playing)
func _mate_repairs(t: int, me: Dictionary, eid: int) -> bool:
	for sl in slots[t]:
		if sl != me and str(sl.brain.get("do", "")) == "repair_go" and int(sl.brain.get("piece", 0)) == eid:
			return true
	return false


## What an escort hits: the enemy kid chasing our carrier (within 14 m of it: one slap drops the lunch) first, else a toy right on it.
func _escort_target(t: int, cr):
	var k = _nearest_kid(1 - t, cr.global_position, 14.0, t)
	return k if k != null else _nearest_enemy(t, cr.global_position, 4.0)


## Is now a good time for team t's thief to go in? Like a real team ending the game: more of us at their
## clubhouse than they can bring to the carry (every kid of theirs up, or awake within CARRY_T, can chase it: one
## slap drops the lunch, so a carry with their whole team up never made it).
func _steal_window(t: int) -> bool:
	var e := 1 - t
	var threats := 0
	for sl in slots[e]:
		if not game.players_by_peer.has(sl.pid) or napping(sl.pid) and float(nap_until[sl.pid]) - _clock > CARRY_T:
			continue
		threats += 1
	if threats == 0:
		return true
	# Their ROOF SPRINKLER shoots carriers anywhere in its yard, but toys first: go with our wave on it (or once
	# it's down, or with their team mostly napping). 3v3 thieves died in the yard to it.
	var roof = towers[e][4]
	var rb = game.entities.get(roof.eid) if roof != null else null
	if rb != null and _toys_near(t, rb.global_position, TOWER_RANGE.roof) < 3 and _edge(t, CARRY_T) < CRUSH_EDGE:
		return false
	var c := _at(e, HOME)
	var ours := 0
	for sl in slots[t]:
		var q = game.players_by_peer.get(sl.pid)
		if q != null and is_instance_valid(q) and q.knocked <= 0.0 and not napping(sl.pid) and _near2(q.global_position, c, 30.0):
			ours += 1
	# A big wave of ours at their clubhouse (a MEGA ROBOT, SUGARED toys) guards the carrier like one more kid
	# (our toys go for kids closing in on it), once one of theirs is napping.
	if ours >= 2 and threats < slots[e].size() and _wave_power(t, c, 14.0) >= 6.0:   # (not with their whole team up: 3-chaser carries all died)
		ours += 1
	return ours >= threats + 1 or ours >= 2 and (ours >= threats and _edge(t, CARRY_T) >= WON_EDGE or _edge(t, CARRY_T) >= CRUSH_EDGE)


## Team t's toys within r of pos, weighted: a MEGA ROBOT counts 3, a SUGARED toy 1.5, others 1.
func _wave_power(t: int, pos: Vector3, r: float) -> float:
	var v := 0.0
	for id in toys:
		var o: Dictionary = toys[id]
		if o.t == t and int(o.lane) >= 0 and not o.has("camp") and not o.get("pet", false) and is_instance_valid(o.b) and _near2(o.b.global_position, pos, r):
			v += 3.0 if o.u.get("mega", false) else (1.5 if o.get("sugar", false) else 1.0)
	return v


## Team strength (levels, items, gold) in dollars: what a kid brings to a fight. Levels count $120 each.
func _kid_power(s: Dictionary) -> float:
	return 120.0 * int(heroes.kid(s.pid).lv) + float(net_worth(s)) - 0.5 * float(s.wallet)


## Team t's strength: every kid, or (up_only) only the kids up now or awake within `soon` seconds.
func _team_power(t: int, up_only := false, soon := 0.0) -> float:
	var v := 0.0
	for sl in slots[t]:
		if not game.players_by_peer.has(sl.pid):
			continue
		if up_only and napping(sl.pid) and float(nap_until[sl.pid]) - _clock > soon:
			continue
		v += _kid_power(sl)
	return v


## Whole-team strength against the other team (1 = even): who's ahead on levels and items.
func _rating(t: int) -> float:
	return _team_power(t) / maxf(1.0, _team_power(1 - t))


## Strength of the kids up now (or back within `soon` s) against theirs: a won fight shows up here.
func _edge(t: int, soon := 0.0) -> float:
	return _team_power(t, true, soon) / maxf(1.0, _team_power(1 - t, true, soon))


## A lane where team t has a big wave past the middle (a push worth joining), else -1.
func _big_wave_lane(t: int) -> int:
	var n := [0, 0]
	for id in toys:
		var o: Dictionary = toys[id]
		if o.t == t and int(o.lane) >= 0 and int(o.lane) <= 1 and not o.has("camp") and is_instance_valid(o.b) and o.b.global_position.x * _f(t) > 2.0:
			n[int(o.lane)] += 1
	var want := 12 + 3 * maxi(0, slots[t].size() - 3)   # (9 + 2 kept every team pushing from 3:00: first towers at 3:30)
	if n[0] >= want or n[1] >= want:
		return 0 if n[0] >= n[1] else 1
	return -1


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


## The carrier's way home: down the lane with fewer of their towers left (their towers shoot carriers: the
## road was always taken, and carriers died under its outer tower).
func _carry_route(t: int, pos: Vector3) -> Vector3:
	var e := 1 - t
	var road := int(towers[e][0] != null) + int(towers[e][1] != null)
	var alley := int(towers[e][2] != null) + int(towers[e][3] != null)
	var zn := _zone(pos)
	if alley < road and zn != "yard%d" % t:
		if zn == "yard%d" % e:
			return _detour(pos, Vector3(signf(pos.x) * 29.0, 0, ALLEY_Z))
		if zn == "alley":
			return Vector3(_f(t) * -32.0, 0, ALLEY_Z)
	return _bot_route(pos, _at(t, TABLE))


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
		var g := _carry_route(t, pos)
		if _zone(pos) == "road":
			g.z = clampf(g.z, -2.5, 2.5)   # (down the middle of the road: carriers snagged on the hedge gaps at its edge)
		return g
	var lp: Vector3 = lb.global_position
	if not _near2(pos, _at(e, HOME), CLUB + 3.5):
		br.inside = false
	if lunch_state[e] != 0 or _in_box(pos, e) or door == Vector3.INF or br.get("inside", false) or _near2(pos, door, 1.4):
		br.inside = true
		return Vector3(lp.x, 0, lp.z)
	return _bot_route(pos, door)


## The push / siege part of a bot's plan. True when it set the bot's job.
func _bot_push_plan(t: int, s: Dictionary, p, br: Dictionary) -> bool:
	var pu: Dictionary = _push[t]
	var e := 1 - t
	var pos: Vector3 = p.global_position
	# Our thief has their lunch: everyone within 35 m escorts, push or not (peel the chasers off the carrier).
	if lunch_state[e] == 1 and not lunch_carriers[e].is_empty():
		var cr = game.players_by_peer.get(int(lunch_carriers[e][0]))
		if cr != null and is_instance_valid(cr) and cr != p and teams.get(cr.peer_id, -1) == t and _near2(cr.global_position, pos, 35.0):
			br.do = "push"
			br.wall = Vector3.INF
			br.tgt = _escort_target(t, cr)
			br.foe = br.tgt
			br.chase = br.tgt != null
			br.goal = cr.global_position + Vector3(_f(t) * 2.0, 0, randf_range(-1.5, 1.5)) if br.tgt == null else br.tgt.global_position
			return true
	if pu.is_empty() or not pu.on:
		return false
	var bots: Array = slots[t].filter(func(q): return q.bot)
	if bots.size() >= 4 and bots[0] == s and not _in_yard(pos, e) and not pu.get("all", false):
		return false
	var c := _at(e, HOME)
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
			br.tgt = _escort_target(t, carrier)
			br.foe = br.tgt
			br.chase = br.tgt != null
			br.goal = carrier.global_position + Vector3(_f(t) * 2.0, 0, randf_range(-1.5, 1.5))
			return true
	br.do = "push"
	br.tgt = null
	br.chase = false
	br.sieging = true
	if walls_open(e) and (_in_yard(pos, e) or _near2(pos, c, 16.0)):
		var door := _gap_door(e, pos)
		if int(pu.thief) == s.pid and lunch_state[e] == 0 and (_hp_frac(s.pid) < 0.35 or not _steal_window(t) and not _near2(pos, c, CLUB + 1.0)):
			pu.thief = 0   # (the window shut before it got there: no lone dive)
		var roof = towers[e][4]
		if door != Vector3.INF and lunch_state[e] == 0 and _clock >= STEAL_AT and (int(pu.thief) == s.pid or int(pu.thief) == 0 and _hp_frac(s.pid) > (0.3 if _edge(t, 15.0) >= CRUSH_EDGE else 0.55) and _steal_window(t)):
			pu.thief = s.pid
			br.do = "steal"
			br.wall = Vector3.INF
			return true
		# No steal window yet: the ROOF SPRINKLER (it shoots carriers anywhere in its yard), round the clubhouse to
		# it: with our wave soaking it, to finish it, or while their team is mostly napping.
		var rb = game.entities.get(roof.eid) if roof != null else null
		if rb != null and lunch_state[e] != 1 and (_toys_near(t, rb.global_position, 12.0) >= 2 or float(roof.hp) < float(roof.max) * 0.35 or _edge(t, 8.0) >= CRUSH_EDGE):
			var close_r = _nearest_enemy(t, pos, 2.6)
			if close_r != null and close_r.has_meta("is_player"):
				br.tgt = close_r
				br.foe = close_r
				br.chase = true
				br.goal = close_r.global_position
				return true
			br.tgt = rb
			br.goal = rb.global_position + Vector3(0, 0, 1.6 if pos.z >= 0.0 else -1.6)
			return true
		# A gap is open but no steal window: take the fight to their defenders (the teamfight decides it; standing
		# round their clubhouse stalled bot matches for minutes).
		if door != Vector3.INF and lunch_state[e] == 0:
			var dk = _nearest_kid(e, pos, 14.0, t)
			if dk != null and _edge(t, 4.0) < SIEGE_EDGE:
				pu.until = minf(pu.until, _clock)   # (clearly weaker there: back off instead of standing round)
			elif dk != null:
				br.tgt = dk
				br.foe = dk
				br.chase = true
				br.wall = Vector3.INF
				br.goal = dk.global_position
				return true
		var close_e = _nearest_enemy(t, pos, 2.6)
		if close_e != null and (close_e.has_meta("is_player") or br.get("wall", Vector3.INF) == Vector3.INF or not _near2(pos, br.wall, 1.6)):
			br.tgt = close_e
			br.foe = close_e
			br.chase = true
			br.wall = Vector3.INF
			br.goal = close_e.global_position
			return true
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
	br.wall = Vector3.INF
	# The lane's next enemy tower: hit it while our toys tank it, else wait behind them. With their walls open and a
	# won fight (their kids napping long), skip towers and go straight for the clubhouse (Dota: after a wipe you go
	# up the high ground, not round the map; bot teams stood at the other lane's towers while the window closed).
	var lane: int = pu.lane
	var tower_b = null
	var rush: bool = walls_open(e) and _edge(t, CARRY_T) >= WON_EDGE
	for i in TOWERS.size():
		if not rush and int(TOWERS[i][1]) == lane and towers[e][i] != null and tower_open(e, i):
			tower_b = game.entities.get(towers[e][i].eid)
			break
	if tower_b == null and not walls_open(e):
		pu.until = minf(pu.until, _clock)   # (nothing to do on this lane)
	var near = _nearest_enemy(t, pos, 3.0)
	if near != null:
		br.tgt = near
		br.foe = near
		br.chase = near.has_meta("is_player")
		if br.chase:
			br.goal = near.global_position
			return true
	if tower_b != null:
		var tp: Vector3 = tower_b.global_position
		if _toys_near(t, tp, 9.0) >= 2 or _pieces_up(e) < pieces[e].size():
			br.tgt = tower_b
			br.goal = tp - Vector3(_f(t), 0, 0) * 1.5
			return true
		br.goal = Vector3(tp.x - _f(t) * 10.5, 0, clampf(pos.z, -3.5, 3.5) if lane == 0 else ALLEY_Z)
		br.tgt = _bot_lane_target(t, s, pos)
		return true
	var a: float = pos.x * _f(t)
	var target_a: float = HOME.x - CLUB - 2.0
	if float(pu.gx) > -900.0 and not rush:
		target_a = minf(target_a, float(pu.gx) + 6.0)
	if a > target_a + 2.0 and not _in_yard(pos, e):
		target_a = a - 1.0
	var gz: float = clampf(pos.z, -3.5, 3.5) if lane == 0 else ALLEY_Z
	if absf(target_a) >= 30.0:
		gz = clampf(pos.z, -5.0, 5.0)
	br.goal = Vector3(_f(t) * target_a, 0, gz)
	br.tgt = _bot_lane_target(t, s, pos)
	return true


func _wall_hp(t: int) -> float:
	var hp := 0.0
	for pc in pieces[t]:
		if pc.on:
			hp += pc.hp
	return hp


## How far this team's toys have pushed (x), per lane. Defaults to just before its outer tower.
func _front_x(t: int, lane: int) -> float:
	var best := -_f(t) * 18.0
	for id in toys:
		var d: Dictionary = toys[id]
		if d.t == t and d.lane == lane and is_instance_valid(d.b) and not d.u.get("turret", false) and not d.get("pet", false):
			var x: float = d.b.global_position.x
			if (x - best) * _f(t) > 0.0:
				best = x
	return best


func _nearest_enemy(t: int, pos: Vector3, r: float):
	var best = null
	var bd := r
	for id in toys:
		var d: Dictionary = toys[id]
		if d.t == t or d.has("camp") or not is_instance_valid(d.b) or float(d.u.get("fly", 0.0)) >= 2.0:
			continue
		var dd: float = d.b.global_position.distance_to(pos)
		if dd < bd:
			bd = dd
			best = d.b
	for p in players():
		if teams.get(p.peer_id, -1) == 1 - t and p.knocked <= 0.0 and can_see(t, p) and not in_tent(p):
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
var _quiet := false        # labs: no bots moving, no waves
var _no_bots := false      # labs: waves but no bots
var _tick_us := 0          # labs: how long the last server_tick took


func server_tick(dt: float) -> void:
	var us0 := Time.get_ticks_usec()
	_server_tick(dt)
	_tick_us = Time.get_ticks_usec() - us0


var _shot_done := false
var shot_clock := FIRST_WAVE + 15.0


## Screenshots only: --lunch-at=x,z (a yard spot, ax / z) puts the host there with a hero (--lunch-hero=id,
## default bea) at level 7 with ranks, three items, money and a few cooldowns running, 75 s into the match.
func _shot_setup() -> void:
	_shot_done = true
	var at := ""
	var hid := "bea"
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--lunch-at="):
			at = a.substr(11)
		elif a.begins_with("--lunch-clock="):
			shot_clock = float(a.substr(14))
		elif a.begins_with("--lunch-hero="):
			hid = a.substr(13)
	var host = game.players_by_peer.get(1)
	var s = _slot_of(1)
	if at == "" or host == null or s == null:
		return
	var v := at.split(",")
	var t: int = teams.get(1, 0)
	_clock = maxf(_clock, shot_clock)
	# Keep the bell clock and the wave count in step with the jumped clock (a match that really ran this long).
	time_left = minf(time_left, maxf(0.0, MATCH_TIME - _clock))
	if _clock >= FIRST_WAVE:
		_waves = int((_clock - FIRST_WAVE) / WAVE_EVERY)
		_wave_at = FIRST_WAVE + _waves * WAVE_EVERY
	_open_gates()
	var d: Dictionary = heroes.kid(1)
	d.hero = -1
	_pick_hero(t, 1, LunchHeroes.hero_idx(hid))
	heroes.give_xp(1, float(LunchHeroes.XP_TOTAL[6]) + 60.0)
	d.ranks = [2, 2, 1, 1] if LunchHeroes.HEROES[d.hero].sig != "q" else [1, 2, 2, 1]
	s.wallet = 400.0
	for key in ["pads", "skates", "bandaids"]:
		LunchItems.buy(heroes, 1, s, key)
	s.wallet = 233.0
	s.inc = 3.0
	d.ready[1] = _clock + 6.0
	d.ready[2] = _clock + 2.5
	d.en = 61.0
	kid_hp[1] = max_hp(1) * 0.72
	shield(1)
	respawn(host, _at(t, Vector2(float(v[0]), float(v[1])), 1.0))
	if OS.get_cmdline_user_args().has("--lunch-pings") and ui != null:   # (one ping of each kind ahead of the host, held on screen)
		ui.ping_life = 120.0
		var fwd := Vector3(_f(t), 0, 0)
		var base: Vector3 = host.global_position + fwd * 7.0
		for k in 4:
			ui.show_ping(k, base + Vector3(fwd.x * k * 1.2, 0, -4.5 + k * 3.0), 1)
	if OS.get_cmdline_user_args().has("--lunch-mega"):   # (a MEGA ROBOT, a MEGA WAVE robot and SUGARED toys ahead of the host)
		var ahead: Vector3 = host.global_position + Vector3(_f(t), 0, 0) * 5.0
		_spawn_toy(t, 2, WAVE_MEGA, ahead + Vector3(0, 0, -1.5), 0, 0)
		_spawn_toy(t, 2, WAVE_ROBOT, ahead + Vector3(0, 0, 0.5), 0, 0, {"mul": MEGA_WAVE})
		_spawn_toy(t, 2, WAVE_ROBOT, ahead + Vector3(-_f(t) * 1.2, 0, 1.8), 0, 0, {"sugar": true})
		_spawn_toy(t, 0, WAVE_LOBBER, ahead + Vector3(-_f(t) * 1.2, 0, -3.0), 0, 0, {"sugar": true})
		for id in toys:
			toys[id].b.set_meta("stun", _clock + 999.0)
	if OS.get_cmdline_user_args().has("--lunch-lineup"):   # (every toy look in two rows ahead: model checks; --lunch-old-toys = the old blocks)
		var fwd2 := Vector3(_f(t), 0, 0)
		var row := [[2, WAVE_ROBOT], [0, WAVE_LOBBER], [0, WAVE_TANK], [2, WAVE_MEGA], [2, UNITS[2][2]],
			[1, UNITS[1][0]], [1, UNITS[1][1]], [2, UNITS[2][3]], [3, UNITS[3][3]], [5, PET_CAT]]
		for k in row.size():
			var at2: Vector3 = host.global_position + fwd2 * (3.4 if k < 5 else 6.2) + Vector3(0, 0, -3.2 + 1.6 * (k % 5))
			var id2 := _spawn_toy(1 - t if k % 2 == 0 else t, int(row[k][0]), row[k][1], at2, 0, 0)
			if toys.has(id2):
				toys[id2].b.set_meta("stun", _clock + 999.0)
				toys[id2].b.rotation.y = atan2(fwd2.x, fwd2.z)   # (facing the camera)
		if game.rig != null:
			game.rig.yaw = atan2(-fwd2.x, -fwd2.z)
			game.rig.pitch = -16.0
			game.rig.dist = 6.0
	if OS.get_cmdline_user_args().has("--lunch-fight"):   # (combat moments: an enemy wave and kid ahead, the host swinging and casting)
		_shot_fight(host, t)
	if OS.get_cmdline_user_args().has("--lunch-send"):   # (a few sent toys in the next road wave: ribbons)
		for k in 3:
			chest_q[t][0].append([0, 1, 1])
		for k in 2:
			chest_q[t][0].append([1, 1, 1])


## Screenshots (--lunch-fight): enemy toys (robot, lobber, tank, MEGA) held 3-5 m ahead, an enemy kid held 2 m
## ahead, the camera looking down the lane at them; the host swings every attack cooldown and casts Q (and an
## ultimate now and then), so any frame is mid-fight: wind-ups, hits, numbers, flashes, a KO banner.
func _shot_fight(host, t: int) -> void:
	var fwd := Vector3(_f(t), 0, 0)
	var base: Vector3 = host.global_position
	var u_list := [[2, WAVE_ROBOT], [2, WAVE_ROBOT], [0, WAVE_LOBBER], [0, WAVE_TANK], [2, WAVE_MEGA]]
	for k in u_list.size():
		var at: Vector3 = base + fwd * (3.0 + 1.1 * (k % 3)) + Vector3(0, 0, -3.6 + 1.1 * k)
		var id := _spawn_toy(1 - t, int(u_list[k][0]), u_list[k][1], at, 0, 0)
		if toys.has(id):
			toys[id].b.set_meta("stun", _clock + 999.0)
			toys[id].hp = toys[id].max * 20.0   # (they don't break mid-shot)
			toys[id].max = toys[id].hp
	_shot_x["foe"] = slots[1 - t][0].pid if not slots[1 - t].is_empty() else 0
	if game.rig != null:
		game.rig.yaw = atan2(-fwd.x, -fwd.z) + 0.15
		game.rig.pitch = -14.0
		game.rig.dist = 4.6
	_shot_fight_tick(t, 0)


var _shot_x := {}


func _shot_fight_tick(t: int, n: int) -> void:
	var host = game.players_by_peer.get(1)
	if host == null:
		return
	var fwd := Vector3(_f(t), 0, 0)
	var foe = game.players_by_peer.get(int(_shot_x.get("foe", 0)))
	if foe != null:
		respawn(foe, host.global_position + fwd * 2.0 + Vector3(0, 0.2, -0.5))
		nap_until.erase(foe.peer_id)
		foe.knocked = 0.0
		kid_hp[foe.peer_id] = maxf(float(kid_hp.get(foe.peer_id, 0.0)), 60.0) if n % 9 != 8 else 5.0   # (every ~4 s a KO)
	var d: Dictionary = heroes.kid(1)
	d.en = 999.0
	host.knocked = 0.0
	kid_hp[1] = maxf(float(kid_hp.get(1, 0.0)), max_hp(1) * 0.6)
	var inp: Dictionary = game.inputs.get(1, {})
	inp["a"] = (fwd + Vector3(0, -0.25, 0.15)).normalized()
	game.inputs[1] = inp
	if n % 4 == 3:
		d.ready[0] = 0.0
		heroes.cast(host, 0, host.global_position + fwd * 3.0, foe)
	elif n % 13 == 12 and int(d.ranks[3]) > 0:
		d.ready[3] = 0.0
		heroes.cast(host, 3, host.global_position + fwd * 3.0, foe)
	else:
		d.atk = 0.0
		if heroes.has_method("_release"):
			heroes.attack(host, foe if n % 2 == 0 else null)
		else:
			heroes.attack(host)
	later(0.45, _shot_fight_tick.bind(t, n + 1))


func shield(pid: int) -> void:
	heroes.shield(pid, 60.0, 30.0)


func _server_tick(dt: float) -> void:
	_clock += dt
	if not _shot_done and _clock > 1.0:
		_shot_setup()
	if Net.lab.begins_with("lunch"):
		_lab_tick(dt)    # first, so scripted inputs are seen this tick
	if _winner < 0:
		time_left = maxf(0.0, time_left - dt)
	_slots_tick()
	if not _recess and time_left <= RECESS_LEFT:
		_recess = true
	_pick_tick()
	if not _gates_open and _clock >= PICK_TIME:
		_open_gates()
	if not _quiet and not _no_bots:
		_bots_tick(dt)
	heroes.tick(dt)
	_allowance_tick(dt)
	_camps_tick(dt)
	_waves_tick()
	_toys_tick(dt)
	_towers_tick(dt)
	_zones_tick(dt)
	_pets_tick()
	_kids_tick(dt)
	_later_tick()
	_repair_tick()
	_lunch_tick(dt)
	for t in 2:
		_peak_toys[t] = maxi(_peak_toys[t], supply[t])
	var mn := int(_clock / 60.0)
	if not lv_at.has(mn):
		var hi := 1
		for pid in heroes.k:
			hi = maxi(hi, int(heroes.k[pid].lv))
		lv_at[mn] = hi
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
## Toys are most of what moves. They stream here instead of the generic snapshot: 11 bytes each, 10 times a
## second (eid u32, x/z i16 in 5 mm, height u8 in 5 cm, yaw u8, HP % u8).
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
		_kill_toy(prop.eid, 1 - toys[prop.eid].t, 0, false)
		return
	super.on_prop_fell(prop)


func _exit_tree() -> void:
	if game == null:
		return
	for k in game.inputs.keys():
		if int(k) < 0:
			game.inputs.erase(k)


# ------------------------------------------------------------------ HUD and client state

## The generic HUD only gets the title, the clock, a short alert and each team's wall bar. Everything else is
## our own client UI (lunch_ui.gd).
func hud() -> Dictionary:
	var center := ""
	for t in 2:
		if lunch_state[t] == 1:
			center = "%s'S LUNCH IS STOLEN!" % TEAM_NAMES[t]
		elif lunch_state[t] == 2 and center == "":
			center = "%s'S LUNCH IS DOWN!" % TEAM_NAMES[t]
	var bars: Array = []
	for t in 2:
		var n: int = maxi(1, pieces[t].size())
		bars.append({"text": "%s clubhouse %d/%d" % [TEAM_NAMES[t], _pieces_up(t), n], "v": float(_pieces_up(t)) / n, "c": TEAM_COLORS[t]})
	return {"title": title, "timer": time_left, "lines": [], "center": center, "bars": bars}


## Status bits per kid: 1 shield, 2 slowed, 4 sneaking, 8 floating / stunned, 16 ultimate ready, 32 NOT NAP
## TIME, 64 channeling.
func _kid_flags(pid: int) -> int:
	var d: Dictionary = heroes.kid(pid)
	var f := 0
	if _clock < float(d.shield_t) and float(d.shield) > 0.0:
		f |= 1
	if _clock < float(d.slow_t):
		f |= 2
	if _clock < float(d.sneak_t):
		f |= 4
	if _clock < float(d.float_t):
		f |= 8
	if int(d.ranks[3]) > 0 and _clock >= float(d.ready[3]):
		f |= 16
	if _clock < float(d.nonap_t):
		f |= 32
	if not (d.chan as Dictionary).is_empty():
		f |= 64
	return f


func _me_record(pid: int) -> Dictionary:
	var s = _slot_of(pid)
	if s == null or heroes == null:
		return {}
	var d: Dictionary = heroes.kid(pid)
	var ird: Array = []
	for sl in d.items:
		ird.append(float(sl.get("cd", 0.0)) if not (sl as Dictionary).is_empty() else 0.0)
	var ch: Dictionary = d.chan
	var prog := 0
	if not ch.is_empty():
		prog = clampi(int(100.0 * (_clock - float(ch.start)) / maxf(0.1, float(ch.secs))), 0, 100)
	return {"w": int(s.wallet), "inc": int(income(s)), "en": int(d.en), "emx": int(heroes.max_energy(pid)), "rk": (d.ranks as Array).duplicate(),
		"pts": heroes.points(pid), "rd": (d.ready as Array).duplicate(), "ird": ird, "xp": heroes.xp_pct(pid),
		"ch": (1 if str(ch.get("kind", "")) == "recall" else 2) if not ch.is_empty() else 0, "chp": prog,
		"bb": float(d.bb_t), "bbc": buyback_cost(pid), "home": 1 if _in_yard_pid(pid) else 0, "pet": pet_card(pid)}


## Net worth for the Tab scoreboard (Dota-style): wallet + what the kid's items cost, in $50 steps (so the
## reliable SLOW channel doesn't resend on every coin).
func net_worth(s: Dictionary) -> int:
	var v := float(s.wallet)
	for sl in heroes.kid(s.pid).items:
		if not (sl as Dictionary).is_empty() and LunchItems.ITEMS.has(str(sl.k)):
			var it: Dictionary = LunchItems.ITEMS[str(sl.k)]
			v += LunchItems.total(str(sl.k)) * (float(sl.get("n", 1)) / float(it.stack) if it.has("stack") else 1.0)
	return clampi(int(v / 50.0), 0, 255) * 50


func _in_yard_pid(pid: int) -> bool:
	var p = game.players_by_peer.get(pid)
	return p != null and is_instance_valid(p) and _in_yard(p.global_position, teams.get(pid, 0))


func _client_state() -> Dictionary:
	var kids := {}
	var hp := {}
	var naps := {}
	var fl := {}
	for t in 2:
		for s in slots[t]:
			var d: Dictionary = heroes.kid(s.pid)
			var it: Array = []
			var st: Array = []
			for sl in d.items:
				it.append(LunchItems.idx(sl.k) + 1 if not (sl as Dictionary).is_empty() else 0)
				st.append(int(sl.get("n", 0)))
			kids[s.pid] = {"h": int(d.hero), "t": t, "lv": int(d.lv), "k": int(d.kills), "d": int(d.deaths), "a": int(d.assists), "it": it, "st": st,
				"nw": net_worth(s)}
	for p in players():
		var pid: int = p.peer_id
		var pc := clampi(int(ceilf(100.0 * float(kid_hp.get(pid, max_hp(pid))) / max_hp(pid))), 0, 100)
		if pc < 100:
			hp[pid] = pc
		var nl := ceili(float(nap_until.get(pid, 0.0)) - _clock)
		if nl > 0:
			naps[pid] = nl
		var f := _kid_flags(pid)
		if f != 0:
			fl[pid] = f
	var tw := [[], []]
	var broken := [[false, false], [false, false]]
	for t in 2:
		for i in TOWERS.size():
			tw[t].append(-1 if towers[t][i] == null else clampi(int(ceilf(100.0 * towers[t][i].hp / towers[t][i].max)), 1, 100))
		for lane in 2:
			broken[t][lane] = lane_broken(t, lane)
	var q := [[chest_q[0][0].size(), chest_q[0][1].size()], [chest_q[1][0].size(), chest_q[1][1].size()]]
	return {"clk": _clock, "tl": ceili(time_left), "kos": team_kos.duplicate(), "wave": _wave_at, "wn": _waves, "pick": _clock < PICK_TIME, "recess": _recess,
		"ls": lunch_state.duplicate(), "walls": [_pieces_up(0), _pieces_up(1)], "tw": tw, "broken": broken, "q": q,
		"boss": [boss_at[0].duplicate(), boss_at[1].duplicate()], "kids": kids, "truck": _truck_back(), "hp": hp, "nap": naps, "fl": fl,
		"me": _me_record(Net.my_id())}


# ------------------------------------------------------------------ the client state on the wire
## The host reads _cs (the Dictionary above) directly. Remote peers get it in two packed byte channels and
## rebuild the same Dictionary, so the HUD code doesn't care which it is:
##   FAST, 4 Hz, unreliable, per recipient: clocks, KOs, your own record (wallet, energy, ranks, cooldowns,
##     items' cooldowns, channel, buyback), and per kid [pid s32, hp %, nap s, flags], changed ones only
##     (every 8th send, 2 s, is a keyframe with all of them).
##   SLOW, reliable, only when it changes: lunch states, walls, towers' HP, broken lanes, chest queues, boss
##     cooldowns, and per kid [pid, hero, team, level, K, D, A, 6 items, 6 stacks].
const NET_KEY_EVERY := 8
var _fast_prev := {}        # server: recipient -> {kid pid -> record bytes last sent}
var _fast_n := {}           # server: recipient -> sends since the last keyframe
var _slow_sent := {}        # server: recipient -> slow bytes last sent
var _net_stat := {"n": 0, "fast": 0, "slow": 0, "key_max": 0}   # (labs)
# client
var _cl := {"hp": {}, "nap": {}, "fl": {}}
var _cl_fast := {}
var _cl_slow := {}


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
	for t in 2:
		var at := b.size()
		b.resize(at + 13)
		b.encode_u8(at, lunch_state[t])
		b.encode_u8(at + 1, _pieces_up(t))
		for i in TOWERS.size():
			b.encode_u8(at + 2 + i, int(_cs.tw[t][i]) + 1)
		b.encode_u8(at + 7, mini(255, chest_q[t][0].size()))
		b.encode_u8(at + 8, mini(255, chest_q[t][1].size()))
		b.encode_u16(at + 9, _tenths(boss_at[t][0]))
		b.encode_u16(at + 11, _tenths(boss_at[t][1]))
	var kids: Dictionary = _cs.kids
	b.append(kids.size())
	for pid in kids:
		var k: Dictionary = kids[pid]
		var at := b.size()
		b.resize(at + 23)
		b.encode_s32(at, pid)
		b.encode_s8(at + 4, int(k.h))
		b.encode_u8(at + 5, int(k.t))
		b.encode_u8(at + 6, int(k.lv))
		b.encode_u8(at + 7, mini(255, int(k.k)))
		b.encode_u8(at + 8, mini(255, int(k.d)))
		b.encode_u8(at + 9, mini(255, int(k.a)))
		for i in 6:
			b.encode_u8(at + 10 + i, int(k.it[i]))
			b.encode_u8(at + 16 + i, mini(255, int(k.st[i])))
		b.encode_u8(at + 22, clampi(int(k.nw) / 50, 0, 255))
	b.append_array(PackedByteArray([0, 0]))
	b.encode_u16(b.size() - 2, _tenths(_truck_back()))
	return b


func _pack_fast(to: int, key: bool) -> PackedByteArray:
	var b := PackedByteArray()
	b.resize(13)
	b.encode_u8(0, (1 if key else 0) | (2 if _recess else 0) | (4 if _clock < PICK_TIME else 0))
	b.encode_u16(1, _tenths(_clock))
	b.encode_u16(3, clampi(ceili(time_left), 0, 65535))
	b.encode_u16(5, clampi(team_kos[0], 0, 65535))
	b.encode_u16(7, clampi(team_kos[1], 0, 65535))
	b.encode_u16(9, _tenths(_wave_at))
	b.encode_u16(11, clampi(_waves, 0, 65535))
	var me := _me_record(to)
	if me.is_empty():
		b.append(0)
	else:
		var at := b.size()
		b.resize(at + 41)
		b.encode_u8(at, 1)
		b.encode_u16(at + 1, clampi(int(me.w), 0, 65535))
		b.encode_u8(at + 3, clampi(int(me.inc), 0, 255))
		b.encode_u8(at + 4, clampi(int(me.en), 0, 255))
		b.encode_u8(at + 5, clampi(int(me.emx), 0, 255))
		b.encode_u16(at + 6, int(me.rk[0]) | (int(me.rk[1]) << 4) | (int(me.rk[2]) << 8) | (int(me.rk[3]) << 12))
		b.encode_u8(at + 8, clampi(int(me.pts), 0, 255))
		for i in 4:
			b.encode_u16(at + 9 + i * 2, _tenths(float(me.rd[i])))
		for i in 6:
			b.encode_u16(at + 17 + i * 2, _tenths(float(me.ird[i])))
		b.encode_u8(at + 29, int(me.xp))
		b.encode_u8(at + 30, int(me.ch))
		b.encode_u8(at + 31, int(me.chp))
		b.encode_u16(at + 32, _tenths(float(me.bb)))
		b.encode_u16(at + 34, clampi(int(me.bbc), 0, 65535))
		b.encode_u8(at + 36, int(me.home))
		for i in 3:
			b.encode_u8(at + 37 + i, int(me.pet[i]))
		b.encode_u8(at + 40, 0)
	# Kids: changed records only (all on a keyframe).
	var prev: Dictionary = _fast_prev.get(to, {})
	var now := {}
	var recs := PackedByteArray()
	var n := 0
	for p in players():
		var pid: int = p.peer_id
		var r := PackedByteArray()
		r.resize(7)
		r.encode_s32(0, pid)
		r.encode_u8(4, int(_cs.hp.get(pid, 100)))
		r.encode_u8(5, clampi(int(_cs.nap.get(pid, 0)), 0, 255))
		r.encode_u8(6, int(_cs.fl.get(pid, 0)))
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
	if b.size() < 27:
		return
	var d := {}
	var tw := [[], []]
	var ls := [0, 0]
	var walls := [0, 0]
	var q := [[0, 0], [0, 0]]
	var boss := [[0.0, 0.0], [0.0, 0.0]]
	for t in 2:
		var at := t * 13
		ls[t] = b.decode_u8(at)
		walls[t] = b.decode_u8(at + 1)
		for i in TOWERS.size():
			tw[t].append(b.decode_u8(at + 2 + i) - 1)
		q[t] = [b.decode_u8(at + 7), b.decode_u8(at + 8)]
		boss[t] = [b.decode_u16(at + 9) / 10.0, b.decode_u16(at + 11) / 10.0]
	var broken := [[false, false], [false, false]]
	for t in 2:
		for lane in 2:
			var up := false
			for i in 4:
				if int(TOWERS[i][1]) == lane and int(tw[t][i]) >= 0:
					up = true
			broken[t][lane] = not up
	var kids := {}
	var o := 26
	var nk := b.decode_u8(o)
	o += 1
	for k in nk:
		if o + 23 > b.size():
			break
		var it: Array = []
		var st: Array = []
		for i in 6:
			it.append(b.decode_u8(o + 10 + i))
			st.append(b.decode_u8(o + 16 + i))
		kids[b.decode_s32(o)] = {"h": b.decode_s8(o + 4), "t": b.decode_u8(o + 5), "lv": b.decode_u8(o + 6), "k": b.decode_u8(o + 7),
			"d": b.decode_u8(o + 8), "a": b.decode_u8(o + 9), "it": it, "st": st, "nw": b.decode_u8(o + 22) * 50}
		o += 23
	var truck := 0.0
	if o + 2 <= b.size():
		truck = b.decode_u16(o) / 10.0
	d.merge({"ls": ls, "walls": walls, "tw": tw, "broken": broken, "q": q, "boss": boss, "kids": kids, "truck": truck})
	_cl_slow = d
	_cl_rebuild()


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_fast(b: PackedByteArray) -> void:
	if b.size() < 15:
		return
	var flags := b.decode_u8(0)
	if flags & 1:
		for k in _cl:
			(_cl[k] as Dictionary).clear()
	var f := {}
	f.clk = b.decode_u16(1) / 10.0
	f.tl = b.decode_u16(3)
	f.kos = [b.decode_u16(5), b.decode_u16(7)]
	f.wave = b.decode_u16(9) / 10.0
	f.wn = b.decode_u16(11)
	f.recess = (flags & 2) != 0
	f.pick = (flags & 4) != 0
	var o := 13
	var me := {}
	if b.decode_u8(o) == 1 and o + 41 <= b.size():
		var rk := b.decode_u16(o + 6)
		var rd: Array = []
		for i in 4:
			rd.append(b.decode_u16(o + 9 + i * 2) / 10.0)
		var ird: Array = []
		for i in 6:
			ird.append(b.decode_u16(o + 17 + i * 2) / 10.0)
		me = {"w": b.decode_u16(o + 1), "inc": b.decode_u8(o + 3), "en": b.decode_u8(o + 4), "emx": b.decode_u8(o + 5),
			"rk": [rk & 15, (rk >> 4) & 15, (rk >> 8) & 15, (rk >> 12) & 15], "pts": b.decode_u8(o + 8), "rd": rd, "ird": ird,
			"xp": b.decode_u8(o + 29), "ch": b.decode_u8(o + 30), "chp": b.decode_u8(o + 31), "bb": b.decode_u16(o + 32) / 10.0,
			"bbc": b.decode_u16(o + 34), "home": b.decode_u8(o + 36), "pet": [b.decode_u8(o + 37), b.decode_u8(o + 38), b.decode_u8(o + 39)]}
		o += 41
	else:
		o += 1
	f.me = me
	var nk := b.decode_u8(o)
	o += 1
	for i in nk:
		if o + 7 > b.size():
			break
		var pid := b.decode_s32(o)
		var hp := b.decode_u8(o + 4)
		var nap := b.decode_u8(o + 5)
		var fl := b.decode_u8(o + 6)
		if hp < 100:
			_cl.hp[pid] = hp
		else:
			_cl.hp.erase(pid)
		if nap > 0:
			_cl.nap[pid] = nap
		else:
			_cl.nap.erase(pid)
		if fl != 0:
			_cl.fl[pid] = fl
		else:
			_cl.fl.erase(pid)
		o += 7
	_cl_fast = f
	_cl_rebuild()


## Client: the fast and slow channels back into the Dictionary the HUD reads (as _client_state builds it).
func _cl_rebuild() -> void:
	if _cl_fast.is_empty() or _cl_slow.is_empty():
		return
	var d := _cl_slow.duplicate()
	d.merge({"clk": _cl_fast.clk, "tl": _cl_fast.tl, "kos": _cl_fast.kos, "wave": _cl_fast.wave, "wn": _cl_fast.wn, "pick": _cl_fast.pick, "recess": _cl_fast.recess,
		"me": _cl_fast.me, "hp": _cl.hp, "nap": _cl.nap, "fl": _cl.fl})
	_cs = d


## Max HP as the client sees it (the hero and level from the slow channel, items' HP).
func client_max_hp(pid: int) -> int:
	var k = _cs.get("kids", {}).get(pid) if not _cs.is_empty() else null
	if k == null or int(k.h) < 0:
		return 250
	var h: Dictionary = LunchHeroes.HEROES[int(k.h)]
	var mx := float(h.hp) + float(h.hpl) * (int(k.lv) - 1)
	for i in k.it:
		if int(i) > 0:
			mx += float(LunchItems.ITEMS[LunchItems.ORDER[int(i) - 1]].stats.get("hp", 0.0))
	return int(mx)


## The prompt pill: only key chips for what you hold.
func prompt_for(p) -> String:
	if _cs.is_empty() or p.team < 0:
		return ""
	var held = game.entities.get(p.net_flags >> 8) if (p.net_flags & 1) else null
	if held != null and is_instance_valid(held):
		var nm := str(held.get("pname"))
		if nm.ends_with("LUNCH BOX") and nm.begins_with(TEAM_NAMES[1 - p.team]):
			return "=RUN HOME!"
		if nm.begins_with(TEAM_NAMES[p.team]) and (nm.ends_with("wall") or nm.ends_with("door")):
			return "carry to a GAP"
	return ""


# ------------------------------------------------------------------ results

func _sad_lunch() -> String:
	return "%s %s %s" % [SAD_ADJ[randi() % SAD_ADJ.size()], SAD_FOOD[randi() % SAD_FOOD.size()], SAD_DETAIL[randi() % SAD_DETAIL.size()]]


func _humans(d: Dictionary) -> Dictionary:
	var out := {}
	for k in d:
		if int(k) > 0:
			out[k] = d[k]
	return out


func _towers_up(t: int) -> int:
	var n := 0
	for tw in towers[t]:
		if tw != null:
			n += 1
	return n


## The bell's tie-break: more walls standing, then more towers, then more KOs. -1 = a draw.
func _bell_winner() -> int:
	for v in [[_pieces_up(0), _pieces_up(1)], [_towers_up(0), _towers_up(1)], [team_kos[0], team_kos[1]]]:
		if v[0] != v[1]:
			return 0 if v[0] > v[1] else 1
	return -1


func results_text() -> String:
	var lines: Array = []
	var w := _winner
	if w < 0:
		w = _bell_winner()
		if w >= 0:
			lines.append("THE BELL! %s WINS (walls %d-%d, towers %d-%d, KOs %d-%d)" % [TEAM_NAMES[w], _pieces_up(0), _pieces_up(1), _towers_up(0), _towers_up(1), team_kos[0], team_kos[1]])
		else:
			lines.append("THE BELL! A DRAW. Everyone eats their own sad lunch.")
	else:
		lines.append("%s WINS! %s" % [TEAM_NAMES[w], _win_text])
		lines.append("%s stole: %s." % [TEAM_NAMES[w], _sad_lunch()])
	if w >= 0:
		var ids: Array = []
		for pid in team_ids(w):
			if pid > 0:
				ids.append(pid)
		note_all(ids, "Lunch Wars win")
	lines.append("Towers taken: RED %d, BLUE %d.  Walls torn off: RED %d, BLUE %d.  KOs: RED %d, BLUE %d" % [towers_down[0], towers_down[1], walls_torn[0], walls_torn[1], team_kos[0], team_kos[1]])
	lines.append("")
	if thief_pid > 0:
		lines.append("Lunch thief: %s" % pname_of(thief_pid))
		note(thief_pid, "Lunch thief", "fame")
	var kos := {}
	var deaths := {}
	if heroes != null:
		for pid in heroes.k:
			if pid > 0:
				kos[pid] = int(heroes.k[pid].kills)
				deaths[pid] = int(heroes.k[pid].deaths)
	award(lines, kos, "Top kid: %s (%d KOs)")
	award(lines, _humans(returns), "Recess monitor: %s (%d lunch returns)")
	award(lines, _humans(sent_n), "Toy tycoon: %s (%d sends)")
	award(lines, _humans(repairs), "Contractor: %s (%d walls taped back on)")
	award(lines, _humans(toy_kills), "Toy breaker: %s (%d toys)")
	award(lines, _humans(drops), "Dropped the lunch: %s (%d times)", "shame")
	award(lines, deaths, "Nap champion: %s (%d naps)", "shame")
	return "\n".join(PackedStringArray(lines))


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


# ------------------------------------------------------------------ labs (headless tests)

var _lab_done := false
var _lab_phase := 0
var _lab_clk := 0.0
var _lab_x := {}
var _lab_kids: Array = []


func _lab_setup() -> void:
	if not Net.lab.begins_with("lunch"):
		return
	_lab_done = false
	match Net.lab:
		"lunch", "lunch_bots":
			_autopilot = true
			time_left = 180.0 if Net.lab == "lunch_bots" else 130.0
			if Net.lab == "lunch_bots" and OS.has_environment("LW_BOTS_T"):
				time_left = float(OS.get_environment("LW_BOTS_T"))
		"lunch_6v6":
			_autopilot = true
			time_left = 110.0
			if OS.has_environment("LW_FULL"):   # a whole 20-minute match (run by hand)
				time_left = MATCH_TIME
		"lunch_lane", "lunch_endgame":
			_autopilot = true
			time_left = MATCH_TIME
		"lunch_siege", "lunch_sends", "lunch_jungle":
			_no_bots = true    # waves on, no bots
		_:
			_quiet = true


func _lab_tick(dt: float) -> void:
	_lab_clk += dt
	var host = game.players_by_peer.get(1)
	match Net.lab:
		"lunch", "lunch_bots", "lunch_6v6":
			_lab_match()
		"lunch_lane":
			_lab_lane()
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
			_lab_items(host)
		"lunch_combat":
			_lab_kits(host)
		"lunch_sends":
			_lab_sends(host)
		"lunch_jungle":
			_lab_jungle(host)
		"lunch_steal":
			_lab_steal(host, dt)
		"lunch_endgame":
			_lab_endgame()
		"lunch_ping":
			_lab_ping(host, dt)
		"lunch_walkie":
			_lab_walkie(host, dt)
		"lunch_feel":
			_lab_feel(host)
		"lunch_sound":
			_lab_sound(host)
		"lunch_settings":
			pass   # (scripts/mode_settings_lab.gd)
		_:
			lab_m["ok"] = false
			lab_m["why"] = "unknown lunch lab"
			_lab_done = true
			lab_report()


## Lab only: knock down a team's towers on a lane (so walls open).
func _lab_break_lane(t: int, lane: int) -> void:
	for i in 4:
		if int(TOWERS[i][1]) == lane and towers[t][i] != null:
			game.despawn(towers[t][i].eid)
			towers[t][i] = null


func _lab_give_hero(pid: int, id: String, lv := 1) -> void:
	var d: Dictionary = heroes.kid(pid)
	d.hero = -1
	heroes.set_hero(pid, LunchHeroes.hero_idx(id))
	d.lv = lv
	d.xp = float(LunchHeroes.XP_TOTAL[lv - 1])
	d.ranks = [0, 0, 0, 0]
	d.ready = [0.0, 0.0, 0.0, 0.0]
	d.en = heroes.max_energy(pid)
	kid_hp[pid] = max_hp(pid)


## Round 5 combat feel + kit / item rework (lunch_feel): the press-to-hit wind-up (metric: press_to_hit),
## hit events and their flags, SADIE's BIG ROCK crit, KEV's taunt, TIME-OUT CARD, SOUR WARHEADS, SPIKY
## BACKPACK, BUBBLE BOOST's float, FOAM BAT's cleave, KO callouts, the last-hit flag.
func _lab_feel(host) -> void:
	var foe = game.players_by_peer.get(slots[1][0].pid)
	var here := _at(0, Vector2(30.0, -6.0), 1.0)
	var fwd := Vector3(_f(0), 0, 0)
	var place := func(dist: float, me_id: String, foe_id: String):
		_lab_give_hero(1, me_id, 9)
		heroes.kid(1).ranks = [4, 4, 4, 1]
		_lab_give_hero(foe.peer_id, foe_id, 9)
		heroes.kid(foe.peer_id).ranks = [4, 4, 4, 1]
		heroes.kid(foe.peer_id).items = [{}, {}, {}, {}, {}, {}]
		heroes.kid(1).items = [{}, {}, {}, {}, {}, {}]
		for q in [1, foe.peer_id]:
			for key in ["timeout_t", "taunt_t", "float_t", "sour_t", "pop_t", "wind_t", "shield"]:
				heroes.kid(q)[key] = 0.0
		respawn(host, here)
		host.knocked = 0.0
		respawn(foe, here + fwd * dist)
		foe.knocked = 0.0
		nap_until.erase(foe.peer_id)
		nap_until.erase(1)
		game.inputs[1] = {"m": Vector2.ZERO, "a": (fwd + Vector3.DOWN * 0.2).normalized(), "b": 0}
		game.inputs[foe.peer_id] = {"m": Vector2.ZERO, "a": -fwd, "b": 0}
		hit_log.clear()
	var foe_hits := func(flag: int) -> int:
		var n := 0
		for h in hit_log:
			if int(h[0]) == 0 and int(h[1]) == foe.peer_id and int(h[4]) == 1 and (flag == 0 or (int(h[3]) & flag)):
				n += 1
		return n
	match _lab_phase:
		0:
			if _clock < 0.5:
				return
			place.call(1.4, "pip", "kev")
			_lab_x["hp0"] = float(kid_hp[foe.peer_id])
			_lab_x["press"] = _clock
			_lab_x["x0"] = host.global_position.x
			heroes.attack(host, foe)
			_lab_x["hit_at"] = -1.0
			_lab_phase = 1
			_lab_clk = 0.0
		1:
			if float(_lab_x.hit_at) < 0.0 and float(kid_hp[foe.peer_id]) < float(_lab_x.hp0):
				_lab_x.hit_at = _clock
			if _lab_clk < 0.6:
				return
			lab_m["press_to_hit"] = snappedf(float(_lab_x.hit_at) - float(_lab_x.press), 0.001)
			lab_m["wind_ok"] = float(lab_m.press_to_hit) >= LunchHeroes.WIND_MELEE - 0.02 and float(lab_m.press_to_hit) <= LunchHeroes.WIND_MELEE + 0.06
			lab_m["lunge"] = snappedf((host.global_position.x - float(_lab_x.x0)) * _f(0), 0.01)
			lab_m["hit_event"] = foe_hits.call(0)
			# SADIE: BIG_ROCK_EVERY shots, the last a crit.
			place.call(5.0, "sadie", "kev")
			heroes.kid(1).shots = 0
			_lab_x["n"] = 0
			_lab_phase = 2
			_lab_clk = 0.0
		2:
			if _lab_clk < 0.7:
				return
			if int(_lab_x.n) < LunchHeroes.BIG_ROCK_EVERY:
				heroes.kid(1).atk = 0.0
				kid_hp[foe.peer_id] = max_hp(foe.peer_id)
				heroes.attack(host, foe)
				_lab_x.n = int(_lab_x.n) + 1
				_lab_clk = 0.0
				return
			lab_m["sadie_hits"] = foe_hits.call(0)
			lab_m["sadie_crits"] = foe_hits.call(LunchHeroes.HF_CRIT)
			# KEV taunts PIP: PIP can't cast and swings at KEV.
			place.call(1.6, "kev", "pip")
			_lab_x["hp_kev"] = float(kid_hp[1])
			lab_m["taunt_cast"] = heroes.cast(host, 1)
			lab_m["taunted_cast"] = heroes.cast(foe, 2, Vector3.INF, host)
			_lab_phase = 3
			_lab_clk = 0.0
		3:
			if _lab_clk < 0.8:
				return
			lab_m["taunt_hit_kev"] = float(kid_hp[1]) < float(_lab_x.hp_kev) or float(heroes.kid(1).shield) < 149.0
			# TIME-OUT CARD: nothing hurts for 1.5 s.
			place.call(1.6, "finn", "pip")
			heroes.kid(1).items[0] = {"k": "timeout", "n": 1, "cd": 0.0}
			lab_m["timeout_use"] = LunchItems.use(heroes, host, 0)
			var hp1 := float(kid_hp[1])
			hit_kid(host, 120.0, 1, foe.peer_id)
			lab_m["timeout_safe"] = is_equal_approx(float(kid_hp[1]), hp1)
			lab_m["timeout_cast"] = heroes.cast(host, 0)
			# SOUR WARHEADS: the kid you hit heals half.
			place.call(1.4, "pip", "kev")
			heroes.kid(1).items[0] = {"k": "sour", "n": 1, "cd": 0.0}
			heroes.kid(1).atk = 0.0
			heroes.attack(host, foe)
			_lab_phase = 4
			_lab_clk = 0.0
		4:
			if _lab_clk < 0.4:
				return
			kid_hp[foe.peer_id] = 100.0
			heroes.heal(foe.peer_id, 100.0)
			lab_m["sour_heal"] = snappedf(float(kid_hp[foe.peer_id]) - 100.0, 0.1)
			# SPIKY BACKPACK: a quarter of the hit comes back.
			place.call(1.4, "pip", "kev")
			heroes.kid(foe.peer_id).items[0] = {"k": "backpack", "n": 1, "cd": 0.0}
			kid_hp[foe.peer_id] = max_hp(foe.peer_id)
			_lab_x["hp_me"] = float(kid_hp[1])
			_lab_x["hp_foe"] = float(kid_hp[foe.peer_id])
			heroes.kid(1).atk = 0.0
			heroes.attack(host, foe)
			_lab_phase = 5
			_lab_clk = 0.0
		5:
			if _lab_clk < 0.4:
				return
			var took := float(_lab_x.hp_foe) - float(kid_hp[foe.peer_id])
			var back := float(_lab_x.hp_me) - float(kid_hp[1])
			lab_m["thorns"] = snappedf(back / maxf(1.0, took), 0.01)
			# BUBBLE BOOST on itself, then a hit floats the foe.
			place.call(5.0, "bo", "kev")
			lab_m["boost"] = heroes.cast(host, 1, Vector3.INF, host)
			heroes.kid(1).atk = 0.0
			heroes.attack(host, foe)
			_lab_phase = 6
			_lab_clk = 0.0
		6:
			if _lab_clk < 0.5:
				return
			lab_m["pop_float"] = float(heroes.kid(foe.peer_id).float_t) > _clock - 0.3
			# FOAM BAT: a melee hit on a toy splashes the toy next to it.
			place.call(9.0, "pip", "kev")
			heroes.kid(1).items[0] = {"k": "bat", "n": 1, "cd": 0.0}
			for tid in toys.keys():
				_kill_toy(tid, -1, 0, false)
			var a := _spawn_toy(1, 2, WAVE_ROBOT, here + fwd * 1.3 + Vector3(0, -0.6, 0), 0, 0)
			var b := _spawn_toy(1, 2, WAVE_ROBOT, here + fwd * 1.9 + Vector3(0, -0.6, 0.8), 0, 0)
			for tid in [a, b]:
				if toys.has(tid):
					toys[tid].b.set_meta("stun", _clock + 999.0)
					toys[tid].hp = 500.0
			_lab_x["toys"] = [a, b]
			heroes.kid(1).atk = 0.0
			heroes.attack(host, toys[a].b if toys.has(a) else null)
			_lab_phase = 7
			_lab_clk = 0.0
		7:
			if _lab_clk < 0.4:
				return
			var tb: int = _lab_x.toys[1]
			lab_m["cleave"] = toys.has(tb) and float(toys[tb].hp) < 500.0
			# KO callouts: FIRST BLOOD, then a DOUBLE KO; the killing blow flagged; a toy's last hit flagged.
			place.call(1.4, "pip", "kev")
			callouts.clear()
			_first_blood = false
			kid_hp[foe.peer_id] = 1.0
			hit_kid(foe, 50.0, 0, 1)
			lab_m["kill_flag"] = foe_hits.call(LunchHeroes.HF_KILL)
			respawn(foe, here + fwd * 1.4)
			nap_until.erase(foe.peer_id)
			foe.knocked = 0.0
			kid_hp[foe.peer_id] = 1.0
			hit_kid(foe, 50.0, 0, 1)
			var words: Array = []
			for c in callouts:
				words.append(c[0])
			lab_m["callouts"] = words
			var ta: int = _lab_x.toys[0]
			if toys.has(ta):
				toys[ta].hp = 1.0
				hit_toy(ta, 10.0, 0, 1, host.global_position)
			var toy_kill := 0
			for h in hit_log:
				if int(h[0]) == 1 and int(h[1]) == ta and (int(h[3]) & LunchHeroes.HF_KILL):
					toy_kill += 1
			lab_m["toy_kill_flag"] = toy_kill
			lab_m["ok"] = bool(lab_m.wind_ok) and float(lab_m.lunge) > 0.05 and int(lab_m.hit_event) >= 1 \
				and int(lab_m.sadie_hits) == LunchHeroes.BIG_ROCK_EVERY and int(lab_m.sadie_crits) == 1 \
				and lab_m.taunt_cast == "" and lab_m.taunted_cast == "taunted" and bool(lab_m.taunt_hit_kev) \
				and lab_m.timeout_use == "" and bool(lab_m.timeout_safe) and lab_m.timeout_cast == "busy" \
				and is_equal_approx(float(lab_m.sour_heal), 100.0 * LunchHeroes.SOUR_HEAL) \
				and absf(float(lab_m.thorns) - LunchHeroes.THORNS) < 0.03 \
				and lab_m.boost == "" and bool(lab_m.pop_float) and bool(lab_m.cleave) \
				and int(lab_m.kill_flag) == 1 and words == ["FIRST BLOOD", "DOUBLE KO"] and toy_kill == 1
			_lab_done = true
			lab_report()


## The sound pass (docs/designs/sound_audit.md): every combat cue fires once through the server's sfx() /
## team_cue() / cue_to() (counted in sfx_log): KEV's NYAH NYAH!, each hero's basic attack, an ultimate, a tower's
## charge-up at a target, tower hits + the team alert (once per 8 s) + lost / taken, wall thuds / cracks / the
## break, shop buy / sell, recall start + ticks, the nap ending, the lunch box back home, a toy breaking. Every
## lw_* event it played (and every projectile sound in lunch_ui.shot_sfx) must have 2+ ogg variants in audio/.
const SOUND_EVENTS := ["lw_taunt", "lw_swing_heavy", "lw_swing_pillow", "lw_swing_fizz", "lw_swing_tool", "lw_sling", "lw_toss",
	"lw_bubble", "lw_squeak", "lw_ult", "lw_tower_charge", "lw_tower_hit", "lw_alert", "lw_lost", "lw_gain", "lw_wall_hit",
	"lw_wall_crack", "lw_wall_break", "lw_buy", "lw_sell", "lw_recall", "lw_recall_tick", "lw_respawn", "lw_saved", "lw_denied",
	"lw_toy_pop"]


func _lab_sound(host) -> void:
	var foe = game.players_by_peer.get(slots[1][0].pid)
	var here := _at(0, Vector2(30.0, -6.0), 1.0)
	var fwd := Vector3(_f(0), 0, 0)
	var me = _slot_of(1)
	match _lab_phase:
		0:
			if _clock < 0.5:
				return
			sfx_log.clear()
			_lab_give_hero(1, "kev", 9)
			heroes.kid(1).ranks = [4, 4, 4, 1]
			_lab_give_hero(foe.peer_id, "pip", 9)
			respawn(host, here)
			host.knocked = 0.0
			respawn(foe, here + fwd * 1.5)
			foe.knocked = 0.0
			nap_until.erase(foe.peer_id)
			game.inputs[1] = {"m": Vector2.ZERO, "a": fwd, "b": 0}
			lab_m["taunt"] = heroes.cast(host, 1)
			lab_m["ult"] = heroes.cast(host, 3, here + fwd * 4.0)
			# A RED robot parked by BLUE's lane-1 outer tower: the tower charges up and shoots at it.
			var tb = game.entities.get(towers[1][2].eid)
			var rid := _spawn_toy(0, 2, WAVE_ROBOT, tb.global_position + Vector3(-2.0, 0, -1.5), 0, 0)
			toys[rid].b.set_meta("stun", _clock + 999.0)
			toys[rid].hp = 9999.0
			toys[rid].max = 9999.0
			_lab_x["hi"] = 0
			_lab_phase = 1
			_lab_clk = 0.0
		1:   # every hero's basic attack
			if _lab_clk < 0.35:
				return
			var ids: Array = LunchHeroes.PLAYABLE
			if int(_lab_x.hi) < ids.size():
				_lab_give_hero(1, ids[int(_lab_x.hi)], 9)
				respawn(host, here)
				host.knocked = 0.0
				respawn(foe, here + fwd * (1.4 if not LunchHeroes.HEROES[LunchHeroes.hero_idx(ids[int(_lab_x.hi)])].ranged else 5.0))
				foe.knocked = 0.0
				kid_hp[foe.peer_id] = max_hp(foe.peer_id)
				heroes.kid(1).atk = 0.0
				heroes.attack(host, foe)
				_lab_x.hi = int(_lab_x.hi) + 1
				_lab_clk = 0.0
				return
			# towers: hit (thud + BLUE's alert, once), then down (BLUE: lost, RED: taken)
			var tb = game.entities.get(towers[1][3].eid) if towers[1][3] != null else null
			_damage_tower(game.entities.get(towers[1][2].eid), 10.0, 0, 1)
			_damage_tower(game.entities.get(towers[1][2].eid), 10.0, 0, 1)
			lab_m["alerts_after_2_hits"] = int(sfx_log.get("lw_alert", 0))
			_damage_tower(game.entities.get(towers[1][2].eid), 99999.0, 0, 1)
			lab_m["inner_opened"] = tb != null and tower_open(1, 3)
			# walls (BLUE's lane 0 broken open): a thud, a crack on a badly hurt piece, a break
			_lab_break_lane(1, 0)
			_damage_piece(1, 0, 10.0, 0, 1)
			pieces[1][1].hp = float(pieces[1][1].max) * 0.2
			_damage_piece(1, 1, 5.0, 0, 1)
			_damage_piece(1, 2, 99999.0, 0, 1)
			# the shop at home
			respawn(host, _at(0, NAP_TENT, 1.0))
			me.wallet = 5000.0
			lab_m["buy"] = act(1, 4, 0)
			var sl := -1
			for k in (heroes.kid(1).items as Array).size():
				if not (heroes.kid(1).items[k] as Dictionary).is_empty():
					sl = k
			lab_m["sell"] = act(1, 5, sl)
			# the lunch box back home after a steal; a toy breaking; the nap ending
			lunch_state[0] = 2
			_lunch_home(0)
			var tid := _spawn_toy(1, 2, WAVE_ROBOT, here + fwd * 3.0, 0, 0)
			_kill_toy(tid, 0, 1)
			nap_until[foe.peer_id] = _clock + 0.05
			# recall from mid-lane, standing still
			respawn(host, here)
			host.knocked = 0.0
			game.inputs[1] = {"m": Vector2.ZERO, "a": fwd, "b": 0}
			lab_m["recall"] = act(1, 3, 0)
			_lab_phase = 2
			_lab_clk = 0.0
		2:
			if _lab_clk < 2.3:
				return
			var missing: Array = []
			for ev in SOUND_EVENTS:
				if int(sfx_log.get(ev, 0)) <= 0:
					missing.append(ev)
			var evs: Array = sfx_log.keys()
			for k in ["dart", "water", "brick", "glue", "pebble"]:
				for sx in LunchUI.shot_sfx(k, 0.5):
					evs.append(sx[0])
			var thin: Array = []
			for ev in evs:
				if str(ev).begins_with("lw_") and _Audio.load_event(str(ev)).size() < 2:
					thin.append(ev)
			lab_m["missing"] = missing
			lab_m["thin"] = thin
			lab_m["counts"] = sfx_log
			lab_m["ok"] = missing.is_empty() and thin.is_empty() and lab_m.taunt == "" and lab_m.ult == "" and lab_m.buy == "" \
				and lab_m.sell == "" and lab_m.recall == "" and int(lab_m.alerts_after_2_hits) == 1
			_lab_done = true
			lab_report()


## Whole bot matches (bots on both sides, the host on the bot brain): numbers for tuning.
func _lab_match() -> void:
	if time_left > 0.0 and _winner < 0:
		return
	lab_m["t"] = int(_clock)
	lab_m["winner"] = _winner
	lab_m["walls"] = [_pieces_up(0), _pieces_up(1)]
	lab_m["towers"] = [_towers_up(0), _towers_up(1)]
	lab_m["kos"] = team_kos.duplicate()
	lab_m["made"] = toys_made.duplicate()
	lab_m["peak"] = _peak_toys.duplicate()
	lab_m["first_tower"] = int(first_tower_t)
	lab_m["first_broken"] = int(first_broken_t)
	lab_m["first_steal"] = int(first_steal_t)
	lab_m["lv_by_min"] = lv_at
	lab_m["heroes"] = heroes.summary()
	var gold: Array = []
	var items := 0
	for t in 2:
		for s in slots[t]:
			gold.append(int(s.wallet) + int(spent.get(s.pid, 0.0)))
			items += LunchItems.count(heroes.kid(s.pid))
	lab_m["gold_per_kid"] = gold
	lab_m["items"] = items
	lab_m["sends"] = sent_n.values().reduce(func(a, b): return a + b, 0)
	lab_m["pushes"] = [_push[0].get("pushes", 0), _push[1].get("pushes", 0)]
	lab_m["cs_bytes"] = int((int(_net_stat.fast) + int(_net_stat.slow)) / maxi(1, int(_net_stat.n)))
	lab_m["cs_key_max"] = _net_stat.key_max
	var picked := 0
	for t in 2:
		for s in slots[t]:
			if hero_of_pid(s.pid) >= 0:
				picked += 1
	lab_m["ok"] = picked == slots[0].size() + slots[1].size() and int(heroes.stats.casts) > 0 and int(heroes.stats.attacks) > 0 and toys_broken[0] + toys_broken[1] > 0
	_lab_hero_stats()
	if OS.has_environment("LW_FULL"):   # a whole match must end in a steal before the bell
		lab_m["ok"] = bool(lab_m.ok) and _winner >= 0
	_lab_done = true
	lab_report()


## Full bot matches: who won, which heroes were on each side and each kid's final build (the balance passes
## add these up over many runs; tools: grep the LAB line).
func _lab_hero_stats() -> void:
	var sides := [[], []]
	var builds := {}
	var kda := {}
	for t in 2:
		for sl in slots[t]:
			var h: Dictionary = heroes.hero_of(sl.pid)
			var id := str(h.get("id", "?"))
			sides[t].append(id)
			var its: Array = []
			for it in heroes.kid(sl.pid).items:
				if not (it as Dictionary).is_empty():
					its.append(str(it.k))
			builds["%d:%s" % [t, id]] = its
			var kd: Dictionary = heroes.kid(sl.pid)
			kda["%d:%s" % [t, id]] = [int(kd.kills), int(kd.deaths), int(kd.assists)]
	lab_m["sides"] = sides
	lab_m["builds"] = builds
	lab_m["kda"] = kda
	lab_m["bell_winner"] = _bell_winner()
	lab_m["steals"] = steal_tries.duplicate()
	lab_m["walkies"] = walkies.duplicate()
	lab_m["trucks"] = truck_n.duplicate()
	lab_m["thief"] = pname_of(thief_pid) if thief_pid != 0 else ""


## One bot per side would be 1v1; this is the default 3v3 bots, sampled at 4:00 (the pace check: levels and
## gold by then). The whole match length runs only with LW_FULL.
func _lab_lane() -> void:
	if OS.has_environment("LW_DEBUG") and fmod(_clock, 30.0) < 1.0 / 60.0:
		var hist := {}
		for t in 2:
			for s in slots[t]:
				var k := "%d:%s" % [t, s.brain.get("do", "?")]
				hist[k] = hist.get(k, 0) + 1
		var tws: Array = []
		for t in 2:
			for i in TOWERS.size():
				tws.append(-1 if towers[t][i] == null else int(towers[t][i].hp))
		print("DBG t=%d towers=%s push=%s/%s lanes=%s do=%s toys=%s kos=%s sends=%d wallets=%s" % [int(_clock), tws,
			_push[0].get("on", false), _push[1].get("on", false), [_push[0].get("lane", -1), _push[1].get("lane", -1)], hist, supply, team_kos,
			sent_n.values().reduce(func(a, b): return a + b, 0), slots[0].map(func(q): return int(q.wallet)) + slots[1].map(func(q): return int(q.wallet))])
	_dbg2()
	if _clock < 240.0:
		return
	if not lab_m.has("lv_4min"):
		var lvs: Array = []
		var gold: Array = []
		for t in 2:
			for s in slots[t]:
				lvs.append(int(heroes.kid(s.pid).lv))
				gold.append(int(s.wallet) + int(spent.get(s.pid, 0.0)))
		lab_m["lv_4min"] = lvs
		lab_m["gold_4min"] = gold
		var lo := 99
		var hi := 0
		for v in lvs:
			lo = mini(lo, v)
			hi = maxi(hi, v)
		var g := 0
		for v in gold:
			g += v
		lab_m["avg_gold"] = g / maxi(1, gold.size())
		lab_m["ok"] = hi >= 4 and hi <= 7 and lo >= 2 and int(lab_m.avg_gold) >= 250 and int(lab_m.avg_gold) <= 700
		if OS.has_environment("LW_FULL"):
			return
	if OS.has_environment("LW_FULL") and time_left > 0.0 and _winner < 0:
		return
	_lab_match_extra()


func _lab_match_extra() -> void:
	lab_m["first_tower"] = int(first_tower_t)
	lab_m["first_broken"] = int(first_broken_t)
	lab_m["first_steal"] = int(first_steal_t)
	lab_m["towers"] = [_towers_up(0), _towers_up(1)]
	lab_m["walls"] = [_pieces_up(0), _pieces_up(1)]
	lab_m["lv_by_min"] = lv_at
	lab_m["winner"] = _winner
	lab_m["t"] = int(_clock)
	lab_m["kos"] = team_kos.duplicate()
	_lab_hero_stats()
	if OS.has_environment("LW_FULL"):   # a whole match must end in a steal before the bell
		lab_m["ok"] = bool(lab_m.get("ok", false)) and _winner >= 0
	_lab_done = true
	lab_report()


## LW_DEBUG=2: every 10 s once a lane is broken, each bot's job, spot, HP, target and goal.
func _dbg2() -> void:
	if OS.get_environment("LW_DEBUG") != "2" or first_broken_t < 0.0 or fmod(_clock, 10.0) >= 1.0 / 60.0:
		return
	for t in 2:
		var parts: Array = []
		for s in slots[t]:
			var q = game.players_by_peer.get(s.pid)
			if q == null:
				continue
			var bq: Dictionary = s.brain
			var tg = bq.get("tgt")
			var tn := "-"
			if tg != null and is_instance_valid(tg):
				tn = "kid" if tg.has_meta("is_player") else ("tw" if tg.has_meta("tower") else ("wall" if tg.has_meta("piece") else "toy"))
			var g = bq.get("goal", Vector3.ZERO)
			parts.append("%s@%.0f,%.0f>%.0f,%.0f hp%d %s%s" % [bq.get("do", "?"), q.global_position.x, q.global_position.z, g.x if g is Vector3 else 0.0,
				g.z if g is Vector3 else 0.0, int(100 * _hp_frac(s.pid)), tn, " NAP" if napping(s.pid) else ""])
		var tws: Array = []
		for i in TOWERS.size():
			tws.append(-1 if towers[t][i] == null else int(towers[t][i].hp))
		print("DBG2 t=%d team%d ls=%s pieces=%d tw=%s push=%s %s" % [int(_clock), t, lunch_state, _pieces_up(t), tws, _push[t].get("on", false),
			" | ".join(PackedStringArray(parts))])


## The end game, fast (LW_DEBUG=2 prints every bot): bots at 10:00, level 10, $1500, BLUE's BACK ALLEY already
## broken. Pass: a team steals the other's lunch before the bell (10 minutes).
func _lab_endgame() -> void:
	match _lab_phase:
		0:
			if _lab_clk > 1.0:
				_clock = 600.0
				time_left = MATCH_TIME - _clock
				_waves = int((_clock - FIRST_WAVE) / WAVE_EVERY)
				_wave_at = FIRST_WAVE + _waves * WAVE_EVERY
				_open_gates()
				for t in 2:
					for sl in slots[t]:
						if hero_of_pid(sl.pid) < 0:
							_pick_hero(t, sl.pid, _bot_hero(t))
						heroes.give_xp(sl.pid, float(LunchHeroes.XP_TOTAL[9]) + 10.0)
						sl.wallet = 1500.0
				_lab_break_lane(1, 1)
				first_broken_t = _clock
				_lab_phase = 1
		1:
			_dbg2()
			if _winner >= 0 or time_left <= 0.0:
				lab_m["winner"] = _winner
				lab_m["steal_t"] = int(_clock) if _winner >= 0 else -1
				lab_m["tries"] = steal_tries.duplicate()
				lab_m["towers"] = [_towers_up(0), _towers_up(1)]
				lab_m["walls"] = [_pieces_up(0), _pieces_up(1)]
				lab_m["kos"] = team_kos.duplicate()
				lab_m["ok"] = _winner >= 0
				_lab_done = true
				lab_report()


## The first waves: composition (3 robots + 2 lobbers a lane at 3v3), both lanes, both teams, and they meet
## and fight in the middle. Then a tank on the 3rd wave.
func _lab_siege() -> void:
	if OS.has_environment("LW_DEBUG") and fmod(_clock, 5.0) < 1.0 / 60.0:
		var xs: Array = []
		for id in toys:
			var o: Dictionary = toys[id]
			xs.append("%d/%d:%.0f,%.0f%s" % [o.t, o.lane, o.b.global_position.x, o.b.global_position.z, "*" if o.tgt != null else ""])
		print("DBG t=%.0f %s" % [_clock, " ".join(PackedStringArray(xs.slice(0, 12)))])
	if not lab_m.has("wave1") and _waves >= 1:
		var n := [[0, 0], [0, 0]]
		for id in toys:
			n[toys[id].t][toys[id].lane] += 1
		lab_m["wave1"] = n
	if _clock > FIRST_WAVE + 40.0 and not lab_m.has("broken_by_40s"):
		lab_m["broken_by_40s"] = toys_broken[0] + toys_broken[1]
	if _waves >= 3 and _clock > FIRST_WAVE + WAVE_EVERY * 2 + 1.0:
		var tanks := 0
		for id in toys:
			if toys[id].u.name == "Brick Tank":
				tanks += 1
		lab_m["tanks"] = tanks
		lab_m["supply"] = supply.duplicate()
		var w1: Array = lab_m.wave1
		lab_m["ok"] = int(w1[1][0]) == 5 and int(w1[1][1]) == 5 and int(w1[0][0]) >= 5 and int(w1[0][1]) == 5 and int(lab_m.broken_by_40s) >= 2 and tanks >= 2
		_lab_done = true
		lab_report()


## HERO LOCKERS through the real button path: pick KEV; a teammate's hero is refused; the enemy may take the
## same one; RANDOM gives +$50; anyone without a hero at 0:45 gets one.
func _lab_pick(host) -> void:
	match _lab_phase:
		0:
			if _clock > 0.5:
				var kev := LunchHeroes.hero_idx("kev")
				var bri := LunchHeroes.hero_idx("bri")
				for t in 2:
					for s in slots[t]:
						if s.pid != 1:
							heroes.kid(s.pid).hero = -1
							s.brain["pick_at"] = 1e9
				# A RED bot already took BRI; a BLUE bot took KEV.
				var red_bot: int = slots[0][1].pid
				var blue_bot: int = slots[1][0].pid
				heroes.set_hero(red_bot, bri)
				heroes.set_hero(blue_bot, kev)
				var key := "m|pick.0.%d" % bri
				respawn(host, buttons.spot_for(key, 1.0))
				_lab_x["w0"] = float(_slot_of(1).wallet)
				_lab_phase = 1
				_lab_clk = 0.0
		1:
			if _lab_clk > 0.4:
				lab_m["teammate_refused"] = buttons.press(1, "m", "pick.0.%d" % LunchHeroes.hero_idx("bri"))
				respawn(host, buttons.spot_for("m|pick.0.%d" % LunchHeroes.hero_idx("kev"), 1.0))
				_lab_phase = 2
				_lab_clk = 0.0
		2:
			if _lab_clk > 0.4:
				lab_m["enemy_same_ok"] = buttons.press(1, "m", "pick.0.%d" % LunchHeroes.hero_idx("kev"))
				lab_m["hero"] = LunchHeroes.HEROES[hero_of_pid(1)].id if hero_of_pid(1) >= 0 else "none"
				lab_m["again"] = buttons.press(1, "m", "random.0")
				# A second RED kid: RANDOM (+$50).
				var bot2: int = slots[0][0].pid
				var bp = game.players_by_peer.get(bot2)
				if bp != null:
					respawn(bp, buttons.spot_for("m|random.0", 1.0))
				_lab_x["bot2"] = bot2
				_lab_x["bw0"] = float(_slot_of(bot2).wallet)
				_lab_phase = 3
				_lab_clk = 0.0
		3:
			if _lab_clk > 0.4:
				var bot2: int = _lab_x.bot2
				lab_m["random_press"] = buttons.press(bot2, "m", "random.0")
				lab_m["random_bonus"] = int(float(_slot_of(bot2).wallet) - float(_lab_x.bw0))
				lab_m["random_hero"] = hero_of_pid(bot2)
				_lab_phase = 4
		4:
			if _clock > PICK_TIME + 0.5:
				var all_picked := true
				for t in 2:
					for s in slots[t]:
						if hero_of_pid(s.pid) < 0:
							all_picked = false
				lab_m["all_picked"] = all_picked
				lab_m["gates_open"] = _gates_open and gates.is_empty()
				lab_m["late_pick"] = buttons.press(1, "m", "random.0")
				lab_m["ok"] = lab_m.teammate_refused == "disabled" and lab_m.enemy_same_ok == "" and lab_m.hero == "kev" and lab_m.again != "" \
					and lab_m.random_press == "" and int(lab_m.random_bonus) == int(RANDOM_BONUS) and int(lab_m.random_hero) >= 0 and all_picked and lab_m.gates_open
				_lab_done = true
				lab_report()


## Rip BLUE's door off (its lane broken first), start next to BLUE's lunch, grab it and carry it home.
func _lab_heist(host, dt: float) -> void:
	var ln = lunch[1]
	match _lab_phase:
		0:
			if _lab_clk > 0.5:
				_open_gates()
				_lab_break_lane(1, 0)
				for i in pieces[1].size():
					if pieces[1][i].door:
						_damage_piece(1, i, 99999.0, 0)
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
			elif _lab_clk > 3.0:
				lab_m["grabbed"] = false
				lab_m["ok"] = false
				_lab_done = true
				lab_report()
		2:
			var goal := _bot_route(host.global_position, _at(0, TABLE))
			if host.global_position.x > HOME.x - CLUB - 0.5:
				goal = _at(1, Vector2(HOME.x - CLUB - 2.0, 0))
			var to2: Vector3 = goal - host.global_position
			game.inputs[1] = {"m": Vector2(to2.x, to2.z).normalized(), "a": Vector3(to2.x, 0, to2.z).normalized(), "b": 2}
			if _lab_clk > 8.0 and _lab_clk < 8.0 + dt * 1.5:
				lab_m["carry_speed"] = Vector2(host.linear_velocity.x, host.linear_velocity.z).length()
				lab_m["no_cast"] = heroes.cast(host, 0) == "busy" or hero_of_pid(1) < 0
			if _winner >= 0 or _lab_clk > 70.0:
				lab_m["winner"] = _winner
				lab_m["thief"] = thief_pid
				lab_m["carry_time"] = _lab_clk
				lab_m["alarm"] = steal_tries[0]
				lab_m["ok"] = _winner == 0 and thief_pid == 1 and steal_tries[0] >= 1
				_lab_done = true
				lab_report()


## Walls are locked until a lane is broken; then knock a RED wall off, pick it up and walk it back: it snaps in at 50%.
func _lab_repair(host) -> void:
	match _lab_phase:
		0:
			if _lab_clk > 0.5:
				_damage_piece(0, 6, 99999.0, 1)
				lab_m["locked"] = pieces[0][6].on
				_lab_break_lane(0, 1)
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
				lab_m["ok"] = false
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
				lab_m["ok"] = false
				_lab_done = true
				lab_report()
		4:
			lab_m["snapped"] = _pieces_up(0) == pieces[0].size()
			lab_m["repairs"] = repairs.get(1, 0)
			lab_m["hp"] = pieces[0][6].hp / pieces[0][6].max
			lab_m["ok"] = bool(lab_m.locked) and lab_m.snapped and is_equal_approx(float(lab_m.hp), 0.5)
			_lab_done = true
			lab_report()


## Tower rules on BLUE's road OUTER tower: it shoots toys first; it switches to a kid who hits a kid under it;
## fortified before 3:00 (half damage); backdoor (no attacking toys near: -75%); the INNER and the walls are
## locked until the order is met.
func _lab_tower(host) -> void:
	var tw = towers[1][0]
	var tb = game.entities.get(tw.eid) if tw != null else null
	match _lab_phase:
		0:
			if _lab_clk > 0.5:
				_lab_give_hero(1, "kev", 5)
				var victim: int = slots[1][0].pid
				_lab_give_hero(victim, "bri", 5)
				_lab_x["victim"] = victim
				# A RED robot right next to the tower, the host and a BLUE kid 5 m from it.
				var at: Vector3 = tb.global_position
				var rid := _spawn_toy(0, 2, WAVE_ROBOT, at + Vector3(-2.0, 0, -1.5), 0, 0)
				toys[rid].b.set_meta("stun", _clock + 999.0)
				toys[rid].hp = 9999.0
				toys[rid].max = 9999.0
				_lab_x["robot"] = rid
				respawn(host, at + Vector3(-5.0, 1.0, -2.5))
				var vp = game.players_by_peer.get(victim)
				respawn(vp, at + Vector3(-4.2, 1.0, -2.5))
				kid_hp[1] = 999.0
				_lab_phase = 1
				_lab_clk = 0.0
		1:
			if _lab_clk > 2.6:
				lab_m["shoots_toy_first"] = tw.tgt != null and tw.tgt.has_meta("toy")
				# The host hits the BLUE kid under the tower.
				var vp = game.players_by_peer.get(int(_lab_x.victim))
				hit_kid(vp, 5.0, 0, 1)
				_lab_phase = 2
				_lab_clk = 0.0
		2:
			if _lab_clk > 1.1:
				lab_m["switched_to_kid"] = tw.tgt == host
				lab_m["host_hit"] = float(kid_hp.get(1, 0.0)) < 999.0
				# Damage rules: fortified (clock < 3:00) with toys near: 50%.
				var hp0: float = tw.hp
				_damage_tower(tb, 100.0, 0, 1)
				lab_m["fortified_dmg"] = snappedf(hp0 - tw.hp, 0.1)
				_clock = FORTIFY_UNTIL + 1.0
				hp0 = tw.hp
				_damage_tower(tb, 100.0, 0, 1)
				lab_m["open_dmg"] = snappedf(hp0 - tw.hp, 0.1)
				_kill_toy(int(_lab_x.robot), -1, 0, false)
				hp0 = tw.hp
				_damage_tower(tb, 100.0, 0, 1)
				lab_m["backdoor_dmg"] = snappedf(hp0 - tw.hp, 0.1)
				# The inner tower and the walls are locked while the outer stands.
				var inner = towers[1][1]
				var ib = game.entities.get(inner.eid)
				var ih0: float = inner.hp
				_damage_tower(ib, 500.0, 0, 1)
				lab_m["inner_locked"] = is_equal_approx(inner.hp, ih0)
				var ph0: float = pieces[1][1].hp
				_damage_piece(1, 1, 300.0, 0, 1)
				lab_m["walls_locked"] = is_equal_approx(pieces[1][1].hp, ph0)
				_damage_tower(tb, 99999.0, 0, 1)
				lab_m["outer_down"] = towers[1][0] == null
				_damage_tower(ib, 500.0, 0, 1)
				lab_m["inner_open"] = inner.hp < ih0
				_damage_tower(ib, 99999.0, 0, 1)
				lab_m["lane_broken"] = lane_broken(1, 0)
				_damage_piece(1, 1, 300.0, 0, 1)
				lab_m["walls_open"] = pieces[1][1].hp < ph0
				lab_m["ok"] = lab_m.shoots_toy_first and lab_m.switched_to_kid and is_equal_approx(float(lab_m.fortified_dmg), 50.0) \
					and is_equal_approx(float(lab_m.open_dmg), 100.0) and is_equal_approx(float(lab_m.backdoor_dmg), 25.0) \
					and lab_m.inner_locked and lab_m.walls_locked and lab_m.outer_down and lab_m.inner_open and lab_m.lane_broken and lab_m.walls_open
				_lab_done = true
				lab_report()


## SENDS through the chest buttons: locked before its time, too poor refused; a send waits for the next wave
## out of that chest, on that lane, and raises the sender's income.
func _lab_sends(host) -> void:
	var s = _slot_of(1)
	match _lab_phase:
		0:
			if _clock > 0.5:
				_lab_give_hero(1, "bea", 1)
				respawn(host, buttons.spot_for("m|send.0.1.0", 1.0))
				_lab_phase = 1
				_lab_clk = 0.0
		1:
			if _lab_clk > 0.4:
				lab_m["before_unlock"] = buttons.press(1, "m", "send.0.1.0")
				_clock = maxf(_clock, PICK_TIME + 1.0)
				s.wallet = 20.0
				lab_m["too_poor"] = buttons.press(1, "m", "send.0.1.0")
				s.wallet = 200.0
				_lab_x["inc0"] = income(s)
				lab_m["press"] = buttons.press(1, "m", "send.0.1.0")
				lab_m["rate"] = buttons.press(1, "m", "send.0.1.0")
				lab_m["queued"] = chest_q[0][1].size()
				lab_m["planes_locked"] = buttons.press(1, "m", "send.0.1.2")
				lab_m["income_up"] = income(s) - float(_lab_x.inc0)
				lab_m["wallet"] = int(s.wallet)
				_wave_at = _clock + 1.0
				_lab_phase = 2
				_lab_clk = 0.0
		2:
			if _lab_clk > 1.5:
				var pups := 0
				var wrong := 0
				for id in toys:
					var o: Dictionary = toys[id]
					if o.sent:
						if o.t == 0 and o.lane == 1 and o.owner == 1:
							pups += 1
						else:
							wrong += 1
				lab_m["sent_spawned"] = pups
				lab_m["wrong"] = wrong
				lab_m["queue_after"] = chest_q[0][1].size()
				lab_m["ok"] = lab_m.before_unlock == "disabled" and lab_m.too_poor == "disabled" and lab_m.press == "" and lab_m.rate == "disabled" \
					and int(lab_m.queued) == 4 and lab_m.planes_locked == "disabled" and is_equal_approx(float(lab_m.income_up), 1.0) and int(lab_m.wallet) == 165 \
					and pups == 4 and wrong == 0 and int(lab_m.queue_after) == 0
				_lab_done = true
				lab_report()


## The SNACK SHACK (lunch_pot): parts, a finished item for its fee only, sell for half, an active (and its
## cooldown), 6 slots, and home only.
func _lab_items(host) -> void:
	var s = _slot_of(1)
	match _lab_phase:
		0:
			if _clock > 0.5:
				_lab_give_hero(1, "kev", 3)
				respawn(host, _at(0, SHOP + Vector2(0, -1.5), 1.0))
				_lab_phase = 1
				_lab_clk = 0.0
		1:
			if _lab_clk > 0.3:
				s.wallet = 100.0
				lab_m["candy"] = act(1, 4, LunchItems.idx("candy"))
				lab_m["candy2"] = act(1, 4, LunchItems.idx("candy"))
				lab_m["dmg_2candy"] = snappedf(heroes.attack_dmg(1) - (22.0 + 2.0 * 2), 0.1)
				s.wallet = 70.0
				lab_m["bat"] = act(1, 4, LunchItems.idx("bat"))
				lab_m["bat_wallet"] = int(s.wallet)
				lab_m["bat_slots"] = LunchItems.count(heroes.kid(1))
				lab_m["dmg_bat"] = snappedf(heroes.attack_dmg(1) - (22.0 + 2.0 * 2), 0.1)
				s.wallet = 1000.0
				var hp0 := max_hp(1)
				lab_m["pads"] = act(1, 4, LunchItems.idx("pads"))
				lab_m["pads_hp"] = int(max_hp(1) - hp0)
				for key in ["skates", "glass", "firstaid", "walkie"]:
					act(1, 4, LunchItems.idx(key))
				lab_m["seventh"] = act(1, 4, LunchItems.idx("squirt"))
				lab_m["slots"] = LunchItems.count(heroes.kid(1))
				var w0 := float(s.wallet)
				lab_m["sell"] = act(1, 5, LunchItems.has(heroes.kid(1), "skates"))
				lab_m["sell_back"] = int(float(s.wallet) - w0)
				# Actives: BRACE halves damage, then its cooldown.
				var pj := LunchItems.has(heroes.kid(1), "pads")
				lab_m["brace"] = act(1, 2, pj)
				lab_m["brace_again"] = act(1, 2, pj)
				var hp1 := float(kid_hp[1])
				_hurt_kid(host, 100.0, 1, 0)
				lab_m["braced_dmg"] = snappedf(hp1 - float(kid_hp[1]), 0.1)
				lab_m["bot_builds"] = _lab_bot_builds()
				lab_m["pad_sell"] = _lab_pad_sell()
				lab_m["pad_y"] = _lab_pad_y()
				# Away from home: no shopping.
				respawn(host, Vector3(0, 1.0, 0))
				_lab_phase = 2
				_lab_clk = 0.0
		2:
			if _lab_clk > 0.3:
				lab_m["away"] = act(1, 4, LunchItems.idx("bandaids"))
				lab_m["ok"] = lab_m.candy == "" and lab_m.candy2 == "" and is_equal_approx(float(lab_m.dmg_2candy), 16.0) and lab_m.bat == "" \
					and int(lab_m.bat_wallet) == 0 and int(lab_m.bat_slots) == 1 and is_equal_approx(float(lab_m.dmg_bat), 22.0) \
					and lab_m.pads == "" and int(lab_m.pads_hp) == 180 and lab_m.seventh == "slots full" and int(lab_m.slots) == 6 \
					and lab_m.sell == "" and int(lab_m.sell_back) == 80 and lab_m.brace == "" and lab_m.brace_again == "cooldown" \
					and is_equal_approx(float(lab_m.braced_dmg), 100.0 * 0.88 * 0.5) and lab_m.away == "not home" and str(lab_m.bot_builds) == "ok" \
					and str(lab_m.pad_sell) in ["ok", "no ui"] \
					and str(lab_m.pad_y) in ["ok", "no ui"]
				_lab_done = true
				lab_report()


## Bot shopping (lunch_pot): every hero's bot, shopping step by step with money coming in ($60 at a time), ends
## with its six finished items (no part or BAND-AIDS left in a slot), SNEAKERS among its first two buys; against
## a fed enemy GOALIE PADS are among the first three finished items. "ok" or what went wrong.
func _lab_bot_builds() -> String:
	var s = _slot_of(1)
	for fed in [false, true]:
		for id in LunchHeroes.PLAYABLE:
			_lab_give_hero(1, id, 10)
			var d: Dictionary = heroes.kid(1)
			d.items = [{}, {}, {}, {}, {}, {}]
			s.wallet = 150.0
			var buys: Array = []
			var fin: Array = []
			for step_n in 200:
				var st: Array = LunchItems.bot_step(d, id, float(s.wallet), fed)
				if st.is_empty():
					if LunchItems.bot_next(d, id, fed) == "":
						break
					s.wallet = float(s.wallet) + 60.0
					continue
				var why: String = act(1, 5, int(st[1])) if st[0] == "sell" else act(1, 4, LunchItems.idx(str(st[1])))
				if why != "":
					return "%s %s: %s %s" % [id, st, why, buys]
				if st[0] == "buy":
					buys.append(st[1])
					if not (LunchItems.ITEMS[st[1]].parts as Array).is_empty():
						fin.append(st[1])
			var have: Array = []
			for sl in d.items:
				if not (sl as Dictionary).is_empty():
					have.append(sl.k)
			var plan: Array = LunchItems.bot_plan(id, fed)
			have.sort()
			plan.sort()
			if have != plan:
				return "%s fed=%s ends with %s" % [id, fed, have]
			if not buys.slice(0, 2).has("sneakers") and not fin.slice(0, 1).has("walkie"):
				return "%s: no early boots %s" % [id, buys]
			if fed and not fin.slice(0, 3).has("pads"):
				return "%s: pads late vs fed %s" % [id, fin]
	return "ok"


## Controller selling (lunch_pot): shop open on a pad, D-pad down from the shop's last row lands on your own
## item slots, R-stick click sells the highlighted one, D-pad up goes back to the shop.
func _lab_pad_sell() -> String:
	if ui == null:
		return "no ui"
	var was: bool = _Controls.using_pad
	_Controls.using_pad = true
	ui.open_shop()
	var n := LunchItems.ORDER.size()
	ui._pad_shop = n - 2
	var press := func(b: int):
		var ev := InputEventJoypadButton.new()
		ev.button_index = b
		ev.pressed = true
		ui._pad_button(ev)
	press.call(JOY_BUTTON_DPAD_DOWN)
	var out := "ok"
	if int(ui._pad_shop) < n:
		out = "down stayed in the shop (%d)" % ui._pad_shop
	else:
		var k: int = int(ui._pad_shop) - n
		var n0 := LunchItems.count(heroes.kid(1))
		var had: bool = not (heroes.kid(1).items[k] as Dictionary).is_empty()
		press.call(JOY_BUTTON_RIGHT_STICK)
		if had and LunchItems.count(heroes.kid(1)) != n0 - 1:
			out = "R3 didn't sell slot %d" % k
		elif not had:
			out = "slot %d was empty" % k
		press.call(JOY_BUTTON_DPAD_UP)
		if int(ui._pad_shop) >= n:
			out = "up stayed on the slots"
	ui.close_shop()
	_Controls.using_pad = was
	return out


## Pad Y (lunch_pot): the ultimate and the global vote button. During an end-match vote the first Y is the
## vote's (not the ultimate's), the next one is the ultimate again; no vote, Y is the ultimate.
func _lab_pad_y() -> String:
	if ui == null:
		return "no ui"
	if not ui._playing() or game.hud.blocking():
		return "not playing (ui %s)" % ui._ui.visible
	var was: bool = _Controls.using_pad
	_Controls.using_pad = true
	var y := func(down: bool):
		var ev := InputEventJoypadButton.new()
		ev.button_index = JOY_BUTTON_Y
		ev.pressed = down
		ui._input(ev)
	var out := "ok"
	game.hud._endvote_on = true
	y.call(true)
	if bool(ui._f_held) or not bool(ui._y_vote_down):
		out = "1st Y in a vote went to the ultimate"
	y.call(false)
	y.call(true)
	if out == "ok" and not bool(ui._f_held):
		out = "2nd Y in a vote didn't aim the ultimate"
	y.call(false)
	game.hud._endvote_on = false
	y.call(true)
	if out == "ok" and not bool(ui._f_held):
		out = "Y without a vote didn't aim the ultimate"
	y.call(false)
	_Controls.using_pad = was
	return out


## Hero kits (lunch_combat): rank rules (signature locked before 3, ultimate at 6 / 11 / 15, 15 points = all
## maxed), then every built hero casts every ability next to a BLUE dummy kid and a few toys: each one costs
## energy, starts its cooldown and does something (damage, a heal, a shield, a summon).
func _lab_kits(host) -> void:
	match _lab_phase:
		0:
			if _clock < 0.5:
				return
			# Rank rules on KEV.
			_lab_give_hero(1, "kev", 1)
			var r := []
			r.append(heroes.rank_up(1, 0))   # signature at level 1: no
			r.append(heroes.rank_up(1, 2))   # R: yes
			r.append(heroes.rank_up(1, 1))   # no points left
			heroes.give_xp(1, float(LunchHeroes.XP_TOTAL[2]))   # -> level 3
			r.append(heroes.kid(1).lv)
			r.append(heroes.rank_up(1, 0))   # signature at 3: yes
			r.append(heroes.rank_up(1, 3))   # ult at 3: no
			heroes.give_xp(1, float(LunchHeroes.XP_TOTAL[5] - LunchHeroes.XP_TOTAL[2]))   # -> 6
			r.append(heroes.rank_up(1, 3))   # ult at 6: yes
			r.append(heroes.rank_up(1, 3))   # rank 2 at 6: no
			heroes.give_xp(1, 99999.0)
			var spent_all := 0
			for k in 20:
				for slot in 4:
					if heroes.rank_up(1, slot):
						spent_all += 1
			r.append(heroes.kid(1).ranks)
			r.append(heroes.points(1))
			lab_m["ranks"] = r
			lab_m["rank_ok"] = r[0] == false and r[1] == true and r[2] == false and int(r[3]) == 3 and r[4] == true and r[5] == false \
				and r[6] == true and r[7] == false and r[8] == [4, 4, 4, 3] and int(r[9]) == 0
			_lab_x["heroes"] = LunchHeroes.PLAYABLE.duplicate()
			_lab_x["res"] = {}
			_lab_phase = 1
			_lab_clk = 0.0
		1:
			var list: Array = _lab_x.heroes
			if list.is_empty():
				var bad: Array = []
				for k in _lab_x.res:
					if str(_lab_x.res[k]) != "ok":
						bad.append("%s=%s" % [k, _lab_x.res[k]])
				lab_m["bad"] = bad
				lab_m["casts"] = (_lab_x.res as Dictionary).size()
				lab_m["ok"] = lab_m.rank_ok and bad.is_empty() and int(lab_m.casts) == LunchHeroes.PLAYABLE.size() * 4
				_lab_done = true
				lab_report()
				return
			if _lab_clk < 0.3:
				return
			var id: String = list.pop_front()
			_lab_kit_one(host, id)
			_lab_clk = 0.0


func _lab_kit_one(host, id: String) -> void:
	var here := _at(0, Vector2(40.0, -6.0), 1.0)
	var mate_p = game.players_by_peer.get(slots[0][1].pid)
	var foe_p = game.players_by_peer.get(slots[1][0].pid)
	for slot in 4:
		for tid in toys.keys():
			_kill_toy(tid, -1, 0, false)
		_lab_give_hero(1, id, 15)
		heroes.kid(1).ranks = [4, 4, 4, 3]
		_lab_give_hero(foe_p.peer_id, "kev", 5)
		_lab_give_hero(mate_p.peer_id, "kev", 5)
		respawn(host, here)
		host.knocked = 0.0
		host.facing = Vector3(-_f(0), 0, 0) * -1.0
		var fwd := Vector3(_f(0), 0, 0)
		respawn(foe_p, here + fwd * 2.5)
		foe_p.knocked = 0.0
		respawn(mate_p, here - fwd * 1.5)
		kid_hp[mate_p.peer_id] = 50.0
		pets.erase(1)
		_pets_tick()   # (WES: BISCUIT at his side)
		for k in 4:
			var tid := _spawn_toy(1 if k < 3 else 0, 2, WAVE_ROBOT, here + fwd * (2.0 + k * 0.7 if k < 3 else -1.0) + Vector3(0, -0.6, 0.8), 0, 0)
			if toys.has(tid):
				toys[tid].b.set_meta("stun", _clock + 999.0)
		game.inputs[1] = {"m": Vector2.ZERO, "a": (fwd + Vector3.DOWN * 0.3).normalized(), "b": 0}
		var foe_hp0 := float(kid_hp.get(foe_p.peer_id, 0.0))
		var toy_hp0 := 0.0
		for tid in toys:
			toy_hp0 += toys[tid].hp
		var mate_hp0 := float(kid_hp.get(mate_p.peer_id, 0.0))
		var ent0: int = game.entities.size()
		var en0 := float(heroes.kid(1).en)
		var res: String = heroes.cast(host, slot, here + fwd * 2.5, foe_p if LunchHeroes.ab_of(LunchHeroes.HEROES[LunchHeroes.hero_idx(id)], slot).aim == "enemy" else null)
		# Let delayed effects land (projectiles, bombs, ticks).
		var t_end := _clock + 1.3
		while not _later.is_empty() and _clock < t_end:
			var nxt: float = 1e9
			for l in _later:
				nxt = minf(nxt, float(l[0]))
			_clock = maxf(_clock, nxt)
			_later_tick()
		for z in zones:
			z.next = _clock
		_zones_tick(0.1)
		var d: Dictionary = heroes.kid(1)
		var did := float(kid_hp.get(foe_p.peer_id, 0.0)) < foe_hp0 or float(kid_hp.get(mate_p.peer_id, 0.0)) > mate_hp0
		var toy_now := 0.0
		for tid in toys:
			if toys[tid].t == 1:
				toy_now += toys[tid].hp
		did = did or toy_now < toy_hp0 or game.entities.size() != ent0 or float(d.shield) > 0.0 or float(d.next) > 0.0 \
			or float(d.sneak_t) > _clock or not zones.is_empty() or foe_p.knocked > 0.0 or float(heroes.kid(mate_p.peer_id).shield) > 0.0 \
			or float(heroes.kid(mate_p.peer_id).haste_t) > _clock or not (heroes.kid(mate_p.peer_id).hots as Array).is_empty() \
			or float(d.haste_t) > _clock or not (d.hots as Array).is_empty()
		for tid in toys:
			if toys[tid].t == 0 and (float(toys[tid].get("rally_t", 0.0)) > _clock or float(toys[tid].get("frenzy_t", 0.0)) > _clock):
				did = true
		var key := "%s.%s" % [id, LunchHeroes.SLOTS[slot]]
		if res != "":
			_lab_x.res[key] = res
		elif float(d.en) >= en0:
			_lab_x.res[key] = "no energy cost"
		elif float(d.ready[slot]) <= _clock:
			_lab_x.res[key] = "no cooldown"
		elif not did:
			_lab_x.res[key] = "no effect"
		else:
			_lab_x.res[key] = "ok"
		zones.clear()
		_later.clear()
		d.shield = 0.0
		d.next = 0.0
		d.sneak_t = 0.0
		heroes.kid(mate_p.peer_id).shield = 0.0
		heroes.kid(mate_p.peer_id).hots = []
		heroes.kid(mate_p.peer_id).haste_t = 0.0
		nap_until.erase(foe_p.peer_id)
		foe_p.knocked = 0.0


## Network cost of a full field: a real headless client joins over ENet, both teams are topped up to
## LW_NET_TOYS toys (default 80) marching down both lanes, and we count what the server sends for 10 s.
func _lab_net(_dt: float) -> void:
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
			elif _lab_clk > 120.0:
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
					var u: Dictionary = [WAVE_ROBOT, WAVE_LOBBER, WAVE_TANK][(n + k) % 3]
					var lane_x := randf_range(10.0, 26.0)
					_spawn_toy(t, 0, u, _at(t, Vector2(lane_x, randf_range(-3, 3) if k % 3 else ALLEY_Z)), 0)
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
					lab_m["cs_bytes"] = int((int(_net_stat.fast) + int(_net_stat.slow)) / maxi(1, int(_net_stat.n)))
					lab_m["cs_key_max"] = _net_stat.key_max
					lab_m["toys"] = int(lab_m["_toys"]) / maxi(1, int(lab_m["_n"]))
					lab_m["bytes_per_s_per_player"] = int((_enet_sent() - int(_lab_x["b0"])) / _lab_clk / clients)
					lab_m["ents"] = game.entities.size()
					lab_m["phys_ms"] = float(lab_m["_phys"]) / maxi(1, int(lab_m["_n"]))
					lab_m["mode_ms"] = float(lab_m["_mode"]) / maxi(1, int(lab_m["_n"]))
					lab_m["ok"] = int(lab_m.bytes_per_s_per_player) < 40000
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


## A bot push that reaches BLUE's yard with BLUE's road broken and its door gone, 7+ minutes in: the host (on
## the bot brain) should go in through the gap, grab the lunch and carry it home. (No other bots, no toys.)
func _lab_steal(host, dt: float) -> void:
	var s = _slot_of(1)
	if host == null or s == null:
		return
	match _lab_phase:
		0:
			if _lab_clk > 0.5:
				_lab_give_hero(1, "kev", 6)
				_open_gates()
				_lab_break_lane(1, 0)
				_lab_break_lane(1, 1)
				game.despawn(towers[1][4].eid)     # (the roof sprinkler: a real push brings toys to soak it)
				towers[1][4] = null
				for i in 3:
					_damage_piece(1, i, 99999.0, 0)
				_lab_phase = 5
		5:
			if _lab_clk > 3.0:
				_clock = maxf(_clock, STEAL_AT + 1.0)
				respawn(host, _at(1, Vector2(41.6, 4.6), 1.0))     # (the clubhouse corner, where thieves got stuck)
				for sl in slots[1]:   # (a steal window: BLUE just lost a fight, they're napping)
					nap_until[sl.pid] = _clock + 300.0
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
			if OS.has_environment("LW_DEBUG") and fmod(_lab_clk, 2.0) < dt:
				print("DBG t=%.1f do=%s pos=%s goal=%s lunch=%s state=%d held=%s hp=%d" % [_lab_clk, s.brain.get("do", ""), host.global_position, s.brain.get("goal"), lunch[1].global_position, lunch_state[1], host.grab_target, int(kid_hp.get(1, 0))])
			if lunch_state[1] == 1 and not lab_m.has("grab_t"):
				lab_m["grab_t"] = snappedf(_lab_clk, 0.1)
			if _winner >= 0 or _lab_clk > 170.0:
				lab_m["winner"] = _winner
				lab_m["t"] = snappedf(_lab_clk, 0.1)
				lab_m["ok"] = _winner == 0 and lab_m.has("grab_t")
				_lab_done = true
				lab_report()


## PINGS: the host (RED) pings BLUE's road outer tower = GO and both RED bots answer (one ON MY WAY) and walk
## there; the enemy's bots don't; its own inner tower = DEFEND; open ground = HERE; a 4th ping inside 6 s is refused.
func _lab_ping(host, dt: float) -> void:
	if host == null:
		return
	match _lab_phase:
		0:
			if _lab_clk > 0.5:
				var ids := ["kev", "bri", "sadie"]
				for t in 2:
					for i in slots[t].size():
						_lab_give_hero(slots[t][i].pid, ids[i % 3], 6)
				_open_gates()
				_clock = maxf(_clock, PICK_TIME + 1.0)
				_lab_phase = 1
		1:
			if _lab_clk > 1.5:
				var b0 = game.entities.get(towers[1][0].eid)
				lab_m["go"] = ping(1, b0.global_position + Vector3(1.0, 0, 0.5))
				var ans := 0
				var d0 := 0.0
				for sl in slots[0]:
					if sl.pid != 1 and not (sl.brain.get("ping", {}) as Dictionary).is_empty():
						ans += 1
						d0 += game.players_by_peer[sl.pid].global_position.distance_to(b0.global_position)
				lab_m["answered"] = ans
				lab_m["d0"] = snappedf(d0, 0.1)
				var enemy_ans := 0
				for sl in slots[1]:
					if not (sl.brain.get("ping", {}) as Dictionary).is_empty():
						enemy_ans += 1
				lab_m["enemy_answered"] = enemy_ans
				_lab_phase = 2
				_lab_clk = 0.0
		2:
			for sl in slots[0]:
				if sl.pid != 1:
					_bot(0, sl, dt)
			if _lab_clk > 12.0:
				var b0 = game.entities.get(towers[1][0].eid)
				var d1 := 0.0
				for sl in slots[0]:
					if sl.pid != 1:
						d1 += game.players_by_peer[sl.pid].global_position.distance_to(b0.global_position)
				lab_m["d1"] = snappedf(d1, 0.1)
				var omw := 0
				for ps in pings_sent:
					if ps[1] == "omw" and ps[0] == 0:
						omw += 1
				lab_m["omw"] = omw
				_ping_log.clear()
				var inner = game.entities.get(towers[0][1].eid)
				lab_m["defend"] = ping(1, inner.global_position)
				lab_m["here"] = ping(1, Vector3(0, 0, -9.5))
				lab_m["third"] = ping(1, Vector3(-5, 0, -9.5))
				lab_m["rate"] = ping(1, Vector3(-6, 0, -9.5))
				lab_m["ok"] = lab_m.go == "go" and int(lab_m.answered) == 2 and int(lab_m.enemy_answered) == 0 and float(lab_m.d1) < float(lab_m.d0) - 10.0 \
					and int(lab_m.omw) == 1 and lab_m.defend == "defend" and lab_m.here == "here" and lab_m.rate == "rate"
				_lab_done = true
				lab_report()


## WALKIE-TALKIE bots: a RED bot with a WALKIE-TALKIE at home, its lane's front far away, uses COMING! (3 s, standing
## still) and lands by a toy or tower of ours near the job; one without it walks.
func _lab_walkie(host, dt: float) -> void:
	match _lab_phase:
		0:
			if _lab_clk > 0.5:
				for t in 2:
					for i in slots[t].size():
						_lab_give_hero(slots[t][i].pid, ["kev", "bri", "bo"][i % 3], 8)
				_open_gates()
				_clock = maxf(_clock, PICK_TIME + 1.0)
				var sl: Dictionary = slots[0][2]
				var d: Dictionary = heroes.kid(sl.pid)
				d.items[0] = {"k": "walkie", "cd": 0.0}
				# Our toys far up the road (the job) and the bot at home.
				for k in 4:
					_spawn_toy(0, 2, WAVE_ROBOT, _at(0, Vector2(-8.0 - k * 0.8, 1.0)), 0, 0)
				respawn(game.players_by_peer[sl.pid], _at(0, Vector2(44.0, 8.0), 1.0))
				sl.brain.clear()
				sl.wallet = 0.0   # (no shopping or sends on the way)
				_lab_phase = 1
				_lab_clk = 0.0
		1:
			var sl: Dictionary = slots[0][2]
			_bot(0, sl, dt)
			var q = game.players_by_peer[sl.pid]
			for id in toys:   # (keep the job's toys standing still)
				toys[id].b.linear_velocity = Vector3.ZERO
			if str(sl.brain.get("do", "")) == "walkie" and not lab_m.has("walkie_t"):
				lab_m["walkie_t"] = snappedf(_lab_clk, 0.1)
				lab_m["from_x"] = snappedf(q.global_position.x * _f(0), 0.1)
			if lab_m.has("walkie_t") and not lab_m.has("landed_x") and (heroes.kid(sl.pid).chan as Dictionary).is_empty() and _lab_clk > float(lab_m.walkie_t) + 0.5:
				lab_m["landed_x"] = snappedf(q.global_position.x * _f(0), 0.1)
				lab_m["landed_t"] = snappedf(_lab_clk, 0.1)
				lab_m["cd_set"] = _clock < float(heroes.kid(sl.pid).items[0].cd)
			if _lab_clk > 12.0:
				lab_m["walkies"] = walkies[0]
				lab_m["ok"] = lab_m.has("landed_x") and float(lab_m.from_x) < -30.0 and float(lab_m.landed_x) > 0.0 and float(lab_m.landed_x) < 15.0 \
					and float(lab_m.landed_t) - float(lab_m.walkie_t) >= 2.9 and bool(lab_m.cd_set) and int(lab_m.walkies) == 1
				_lab_done = true
				lab_report()


# ------------------------------------------------------------------ WOOF WES's pets (toys with a "pet" flag)
## BISCUIT follows Wes from the start (stats grow with Wes's level, +30% of his item HP and damage). Summons
## (raised toys, ALLEY CATS, the ult's neighbourhood dogs) come and go. At most 6 units a Wes (BISCUIT + 5).
## Pets live in `toys` with Wes's team and owner, so towers, toys and kids treat them as toys; they ride the
## toy stream. AI: a FETCH! target or guard spot, else whoever hit Wes (3 s), else what Wes hit (2 s), else the
## nearest enemy toy within 6 m of Wes, else follow him. Further than 18 m from Wes: back to him.
const PET_BISCUIT := {"name": "BISCUIT", "hp": 220, "dmg": 14, "atk": "bonk", "arm": "soft", "spd": 6.2, "rng": 1.3, "cd": 0.8, "mass": 14,
	"size": Vector3(0.5, 0.45, 0.85), "sup": 0, "gold": 25, "xp": 40, "kind": "biscuit"}
const PET_BIG := {"name": "BIG BISCUIT", "hp": 440, "dmg": 22, "atk": "bonk", "arm": "soft", "spd": 6.2, "rng": 1.8, "cd": 0.8, "mass": 40,
	"size": Vector3(1.0, 0.9, 1.7), "sup": 0, "gold": 25, "xp": 40, "kind": "big"}
const PET_DOG := {"name": "Neighbour Dog", "hp": 220, "dmg": 22, "atk": "bonk", "arm": "soft", "spd": 6.0, "rng": 1.3, "cd": 0.8, "mass": 14,
	"size": Vector3(0.45, 0.42, 0.8), "sup": 0, "gold": 20, "xp": 20, "kind": "dog"}
const PET_CAT := {"name": "Alley Cat", "hp": 80, "dmg": 10, "atk": "bonk", "arm": "soft", "spd": 6.0, "rng": 1.1, "cd": 0.8, "mass": 6,
	"size": Vector3(0.32, 0.3, 0.6), "sup": 0, "gold": 10, "xp": 10, "kind": "cat"}
const PET_MAX := 6


func _pet_parts(t: int, look: int, u: Dictionary) -> Array:
	var s: Vector3 = u.size
	var tc: Color = TEAM_COLORS[t]
	var c := Color(0.78, 0.55, 0.28)    # BISCUIT's golden brown
	if look == 5:
		c = [Color(0.55, 0.55, 0.58), Color(0.95, 0.6, 0.25), Color(0.15, 0.15, 0.17)][randi() % 3]
	elif look == 6:
		c = [Color(0.95, 0.95, 0.95), Color(0.45, 0.3, 0.2), Color(0.5, 0.52, 0.55)][randi() % 3]
	var hx := s.x * 0.8
	var parts: Array = [{"size": Vector3(s.x, s.y * 0.7, s.z * 0.75), "offset": Vector3(0, 0, s.z * 0.05), "color": c},
		{"size": Vector3(hx, s.y * 0.6, s.z * 0.35), "offset": Vector3(0, s.y * 0.35, -s.z * 0.45), "color": c.lightened(0.05), "nocol": true},
		{"size": Vector3(hx * 0.5, s.y * 0.25, s.z * 0.2), "offset": Vector3(0, s.y * 0.22, -s.z * 0.68), "color": c.lightened(0.15), "nocol": true},
		{"shape": "sphere", "radius": s.x * 0.09, "offset": Vector3(0, s.y * 0.3, -s.z * 0.79), "color": BLACK, "nocol": true},
		{"size": Vector3(s.x * 1.02, s.y * 0.12, s.z * 0.12), "offset": Vector3(0, s.y * 0.18, -s.z * 0.28), "color": tc, "nocol": true}]
	for sx in [-1.0, 1.0]:
		if look == 5:   # pointy cat ears
			parts.append({"size": Vector3(hx * 0.22, s.y * 0.3, s.z * 0.06), "offset": Vector3(sx * hx * 0.3, s.y * 0.72, -s.z * 0.45), "color": c.darkened(0.2), "nocol": true})
		else:   # floppy dog ears
			parts.append({"size": Vector3(hx * 0.18, s.y * 0.4, s.z * 0.15), "offset": Vector3(sx * hx * 0.55, s.y * 0.3, -s.z * 0.42), "color": c.darkened(0.3), "nocol": true})
		for sz in [-1.0, 1.0]:
			parts.append({"shape": "cyl", "radius": s.x * 0.1, "height": s.y * 0.5, "offset": Vector3(sx * s.x * 0.32, -s.y * 0.42, sz * s.z * 0.28), "color": c.darkened(0.15), "nocol": true})
	parts.append({"shape": "cyl", "radius": s.x * 0.06, "height": s.z * (0.6 if look == 5 else 0.35), "offset": Vector3(0, s.y * 0.3, s.z * 0.5), "rot": Vector3(-55, 0, 0), "color": c.darkened(0.1), "nocol": true})
	if look == 6 and c.r > 0.9:   # a dalmatian's spots
		for k in 3:
			parts.append({"shape": "sphere", "radius": s.x * 0.12, "offset": Vector3((k - 1) * s.x * 0.3, s.y * 0.33, (k - 1) * s.z * 0.15), "color": BLACK, "nocol": true})
	return parts


func is_wes(pid: int) -> bool:
	return hero_of_pid(pid) == LunchHeroes.hero_idx("wes")


func _pets_of(pid: int) -> Dictionary:
	if not pets.has(pid):
		pets[pid] = {"bis": 0, "bis_at": 0.0, "order": {}, "big_until": 0.0, "units": []}
	return pets[pid]


## Every Wes gets BISCUIT back at his side when his nap clock runs out; BIG BISCUIT shrinks back.
func _pets_tick() -> void:
	for i in range(wrecks.size() - 1, -1, -1):
		if _clock - float(wrecks[i].t) > 8.0:
			wrecks.remove_at(i)
	for pid in pets.keys():
		if not is_wes(pid) or not game.players_by_peer.has(pid):
			for id in (pets[pid].units as Array).duplicate() + [int(pets[pid].bis)]:
				if toys.has(id):
					_kill_toy(id, -1, 0, false)
			pets.erase(pid)
	for p in players():
		var pid: int = p.peer_id
		if not is_wes(pid):
			continue
		var pt := _pets_of(pid)
		if int(pt.bis) != 0 and not toys.has(int(pt.bis)):
			pt.bis = 0
		if float(pt.big_until) > 0.0 and _clock >= float(pt.big_until):
			pt.big_until = 0.0
			if toys.has(int(pt.bis)):
				_swap_biscuit(pid, false)
		if int(pt.bis) == 0 and _clock >= float(pt.bis_at) and not napping(pid):
			_spawn_biscuit(pid, false)


func _biscuit_stats(pid: int, big: bool) -> Array:
	var lv := int(heroes.kid(pid).lv)
	var hp: float = 220.0 + 18.0 * (lv - 1) + 0.3 * heroes.item_stat(pid, "hp")
	var bite: float = 14.0 + 1.5 * (lv - 1) + 0.3 * heroes.item_stat(pid, "dmg")
	if big:
		hp *= 2.0
		bite *= 1.6
	return [hp, bite]


func _spawn_biscuit(pid: int, big: bool, hp_frac := 1.0) -> void:
	var p = game.players_by_peer.get(pid)
	if p == null:
		return
	var t: int = teams.get(pid, 0)
	var st := _biscuit_stats(pid, big)
	var at: Vector3 = p.global_position + Vector3(randf_range(-1, 1), 0, randf_range(-1, 1))
	var id := _spawn_toy(t, 4, PET_BIG if big else PET_BISCUIT, at, pid, -1, {"hp": float(st[0]), "dmg": float(st[1]), "force": true})
	if toys.has(id):
		toys[id].pet = true
		toys[id].hp = float(st[0]) * hp_frac
		_pets_of(pid).bis = id
		game.fx("poof", at, 0.8)


## The ultimate: BISCUIT grows (same HP share), or shrinks back.
func _swap_biscuit(pid: int, big: bool) -> void:
	var pt := _pets_of(pid)
	var frac := 1.0
	var at = null
	if toys.has(int(pt.bis)):
		var d: Dictionary = toys[int(pt.bis)]
		frac = clampf(d.hp / maxf(1.0, d.max), 0.1, 1.0)
		at = d.b.global_position
		toys.erase(int(pt.bis))
		supply[d.t] = maxi(0, supply[d.t] - 1)
		game.despawn(d.b.eid)
	pt.bis = 0
	_spawn_biscuit(pid, big, frac)
	if at != null and toys.has(int(pt.bis)):
		toys[int(pt.bis)].b.global_position = at + Vector3.UP * (0.4 if big else 0.0)


## A pet broke: BISCUIT naps (20 s, -1 s every 2 Wes levels), summons just go.
func _pet_gone(d: Dictionary) -> void:
	var pid: int = d.owner
	if not pets.has(pid):
		return
	var pt: Dictionary = pets[pid]
	var eid: int = d.b.eid if is_instance_valid(d.b) else -1
	(pt.units as Array).erase(eid)
	if int(pt.bis) == eid and eid != -1:
		pt.bis = 0
		pt.big_until = 0.0
		pt.bis_at = _clock + maxf(8.0, 20.0 - floorf(int(heroes.kid(pid).lv) / 2.0))


## A summon (a raised toy, a cat, a dog): past the cap of 6 units the oldest summon goes (never BISCUIT).
func _summon(pid: int, look: int, u: Dictionary, at: Vector3, secs: float, extra := {}) -> int:
	var pt := _pets_of(pid)
	var units: Array = pt.units
	for i in range(units.size() - 1, -1, -1):
		if not toys.has(int(units[i])):
			units.remove_at(i)
	while units.size() >= PET_MAX - 1:
		var old: int = units.pop_front()
		if toys.has(old):
			_kill_toy(old, -1, 0, false)
	var x := extra.duplicate()
	x["until"] = _clock + secs
	x["force"] = true
	var id := _spawn_toy(teams.get(pid, 0), look, u, at, pid, -1, x)
	if toys.has(id):
		toys[id].pet = true
		units.append(id)
	return id


func _pet_ids(pid: int) -> Array:
	var pt := _pets_of(pid)
	var out: Array = []
	if toys.has(int(pt.bis)):
		out.append(int(pt.bis))
	for id in pt.units:
		if toys.has(int(id)):
			out.append(int(id))
	return out


func _pet_tick(id: int, d: Dictionary, dt: float) -> void:
	var e = d.b
	var wes = game.players_by_peer.get(int(d.owner))
	if wes == null or not is_instance_valid(wes):
		_kill_toy(id, -1, 0, false)
		return
	var t: int = d.t
	var u: Dictionary = d.u
	var pos: Vector3 = e.global_position
	var wpos: Vector3 = wes.global_position
	var pt := _pets_of(int(d.owner))
	var o: Dictionary = pt.order
	var tgt = null
	var goal := pos
	var spd: float = float(u.spd)
	var frenzy: bool = _clock < float(d.get("frenzy_t", 0.0))
	d.cd -= dt
	var okind := str(o.get("kind", "")) if _clock < float(o.get("until", 0.0)) else ""
	if not _near2(pos, wpos, 18.0) or okind == "heel":
		goal = wpos
		spd *= 1.5
	elif okind == "fetch" and o.tgt != null and _valid_target(d, o.tgt):
		tgt = o.tgt
	elif okind == "guard":
		tgt = _pet_near(t, o.spot, 5.0)
		if tgt == null:
			goal = o.spot
	else:
		var wd: Dictionary = heroes.kid(int(d.owner))
		for by in wd.hitby:
			if _clock - float(wd.hitby[by]) < 3.0:
				var q = game.players_by_peer.get(by)
				if q != null and _valid_target(d, q) and _near2(q.global_position, wpos, 12.0):
					tgt = q
		var lt = wd.get("last_tgt")
		if tgt == null and lt != null and _clock - float(wd.get("last_t", -9.0)) < 2.0 and _valid_target(d, lt):
			tgt = lt
		if tgt == null:
			tgt = _pet_near(t, wpos, 6.0, true)
		if tgt == null:
			var behind: Vector3 = wpos - Vector3(wes.facing.x, 0, wes.facing.z).normalized() * 2.5
			goal = behind if not _near2(pos, behind, 1.5) else pos
	if tgt != null and _in_box(tgt.global_position, 1 - t):
		tgt = null   # (never into the enemy clubhouse)
		goal = wpos
	var stop := false
	if tgt != null:
		goal = tgt.global_position
		var reach: float = float(u.rng) + (0.5 if tgt.has_meta("is_player") else _radius_of(tgt))
		if _near2(pos, goal, reach):
			stop = true
			if d.cd <= 0.0:
				d.cd = float(u.cd) / ((1.0 + float(d.get("frenzy", 0.0))) if frenzy else 1.0)
				if str(u.get("kind", "")) == "big" and tgt.has_meta("is_player"):
					tgt.knock(0.5)
				_attack(id, d, tgt)
				if not toys.has(id):
					return
	var to := Vector3(goal.x - pos.x, 0, goal.z - pos.z)
	var hv := Vector3(e.linear_velocity.x, 0, e.linear_velocity.z)
	var want := Vector3.ZERO if stop or to.length() < 0.4 else to.normalized() * spd
	e.apply_central_force((want - hv) * 8.0 * e.mass)
	var fwd: Vector3 = -e.global_basis.z
	fwd.y = 0.0
	if to.length() > 0.2 and fwd.length() > 0.1:
		e.angular_velocity.y = clampf(fwd.normalized().signed_angle_to(to.normalized(), Vector3.UP) * 5.0, -6.0, 6.0)
	if not stop and want.length() > 1.0 and hv.length() < 0.4:
		d.stuck += dt
		if d.stuck > 1.0:
			d.stuck = 0.0
			e.apply_central_impulse((Vector3.UP * 3.5 + Vector3(-to.z, 0, to.x).normalized() * 2.0) * e.mass)
	else:
		d.stuck = maxf(0.0, d.stuck - dt)


## The nearest enemy (a toy; kids too unless toys_only) within r of at that a pet may bite.
func _pet_near(t: int, at: Vector3, r: float, toys_only := false):
	var best = null
	var bd := r
	for id in toys:
		var o: Dictionary = toys[id]
		if o.t == t or not is_instance_valid(o.b) or float(o.u.get("fly", 0.0)) >= 2.0:
			continue
		var dd: float = o.b.global_position.distance_to(at)
		if dd < bd:
			bd = dd
			best = o.b
	if not toys_only:
		for q in players():
			if teams.get(q.peer_id, -1) == 1 - t and q.knocked <= 0.0 and can_see(t, q) and not in_tent(q):
				var dd: float = q.global_position.distance_to(at)
				if dd < bd:
					bd = dd
					best = q
	return best


# ------------------------------------------------------------------ WOOF WES's abilities (lunch_heroes.gd calls these)

## FETCH!: BISCUIT charges the enemy nearest the crosshair (a knockdown and the bite), then keeps at it 5 s;
## nothing there: he guards the spot 8 s.
func pet_fetch(pid: int, tgt, spot: Vector3, pw: float) -> String:
	var pt := _pets_of(pid)
	if not toys.has(int(pt.bis)):
		return "no biscuit"
	var b = toys[int(pt.bis)].b
	if tgt != null:
		pt.order = {"kind": "fetch", "tgt": tgt, "until": _clock + 5.0}
		var to: Vector3 = tgt.global_position - b.global_position
		to.y = 0.0
		b.apply_central_impulse((to.normalized() * clampf(to.length() * 1.6, 4.0, 14.0) + Vector3.UP * 2.0) * b.mass)
		var t: int = teams.get(pid, 0)
		var bis := int(pt.bis)
		var tgt_id: int = tgt.get_instance_id()   # (an id, not the node: a lambda holding a freed node errors)
		var fn := func():
			var tg = instance_from_id(tgt_id)
			if tg != null and is_instance_valid(tg) and toys.has(bis):
				_deal(tg, pw, t, pid, toys[bis].b.global_position, {})
				if tg.has_meta("is_player"):
					tg.knock(0.6)
		later(clampf(to.length() / 12.0, 0.15, 0.9), fn)
	else:
		pt.order = {"kind": "guard", "spot": spot, "until": _clock + 8.0}
	game.fx("poof", b.global_position, 0.5)
	return ""


## HEEL (FETCH! again while it's on cooldown): every pet runs back to Wes fast. Free.
func pet_heel(pid: int) -> void:
	_pets_of(pid).order = {"kind": "heel", "until": _clock + 2.5}


## GOOD BOY!: a treat for BISCUIT and every summon within 8 m (heal, faster bites 4 s); BISCUIT napping: the
## WHISTLE takes 8 s off his nap.
func pet_treat(pid: int, pw: float, frenzy: float) -> String:
	var pt := _pets_of(pid)
	if not toys.has(int(pt.bis)):
		pt.bis_at = float(pt.bis_at) - 8.0
		return ""
	var p = game.players_by_peer.get(pid)
	for id in _pet_ids(pid):
		var d: Dictionary = toys[id]
		if id == int(pt.bis) or (p != null and d.b.global_position.distance_to(p.global_position) < 8.0):
			d.hp = minf(d.max, d.hp + pw)
			d.frenzy = frenzy
			d.frenzy_t = _clock + 4.0
			game.fx("tape", d.b.global_position + Vector3.UP * 0.5, 0.6)
	return ""


## GOOD AS NEW: broken toys (either team's) within 8 m in the last 8 s get up on Wes's side for 15 s at half
## HP and damage. No wreckage: 2 ALLEY CATS.
func pet_raise(pid: int, n: int, pos: Vector3) -> String:
	var got := 0
	for i in range(wrecks.size() - 1, -1, -1):
		if got >= n:
			break
		var w: Dictionary = wrecks[i]
		if not _near2(w.pos, pos, 8.0):
			continue
		var u: Dictionary = w.u
		_summon(pid, int(w.look), u, w.pos, 15.0, {"hp": float(u.hp) * 0.5, "dmg": float(u.dmg) * 0.5})
		game.fx("tape", w.pos + Vector3.UP * 0.5, 0.9)
		wrecks.remove_at(i)
		got += 1
	if got == 0:
		for k in 2:
			_summon(pid, 5, PET_CAT, pos + Vector3(randf_range(-1.5, 1.5), 0, randf_range(-1.5, 1.5)), 15.0)
	return ""


## THE WHOLE STREET'S DOGS: BIG BISCUIT for secs and n neighbourhood dogs; all on the target (an enemy kid
## near the crosshair) if there is one.
func pet_ult(pid: int, secs: float, n: int, tgt) -> String:
	var pt := _pets_of(pid)
	var p = game.players_by_peer.get(pid)
	if p == null:
		return "no kid"
	if toys.has(int(pt.bis)):
		_swap_biscuit(pid, true)
		pt.big_until = _clock + secs
	for k in n:
		var a := TAU * k / maxf(1.0, n)
		_summon(pid, 6, PET_DOG, p.global_position + Vector3(cos(a), 0, sin(a)) * 2.0, secs)
	if tgt != null:
		pt.order = {"kind": "fetch", "tgt": tgt, "until": _clock + secs}
	game.fx("boom", p.global_position, 1.2)
	return ""


## Wes's HUD card: [BISCUIT HP %, 255 = none; nap seconds; summons].
func pet_card(pid: int) -> Array:
	if heroes == null or not is_wes(pid):
		return [255, 0, 0]
	var pt := _pets_of(pid)
	var hp := 255
	if toys.has(int(pt.bis)):
		hp = clampi(int(ceilf(100.0 * toys[int(pt.bis)].hp / maxf(1.0, toys[int(pt.bis)].max))), 0, 100)
	var nap := maxi(0, ceili(float(pt.bis_at) - _clock)) if hp == 255 else 0
	return [hp, mini(255, nap), mini(255, _pet_ids(pid).size() - (0 if hp == 255 else 1))]


func wrecks_near(pos: Vector3, r: float) -> int:
	var n := 0
	for w in wrecks:
		if _near2(w.pos, pos, r):
			n += 1
	return n


# ------------------------------------------------------------------ the jungle: camps and the ICE CREAM TRUCK
## Each team side's back yard (the square between the lanes, hedge gaps from both lanes) has GARDEN GNOMES by the
## road gap and a WASP NEST by the alley gap. The playground pocket has the ICE CREAM TRUCK. They're neutral
## toys (team 2): kids, abilities and pets hit them; lane toys and towers ignore them. They stay home, fight
## whoever hurts them (the whole camp), and reset (full HP) when nobody is near or they're pulled 6 m away.
##   GARDEN GNOMES: 2 gnomes + a big gnome, $45 / 90 XP in all, back 60 s after they're cleared (from 2:00).
##   WASP NEST: 400 HP, its wasps sting everyone within 3 m; $40 / 80 XP + LEMONADE (90 s: +3 HP/s, +3 energy/s)
##     for the kids near it, back 120 s after.
##   ICE CREAM TRUCK (from 8:00): 3000 HP, a slam every 4 s (3 m, 60); $60 and 150 XP to every kid of the team
##     that beat it + SUGAR RUSH (120 s, living kids: +15% damage, +10% speed); back 5:00 after.
const CAMP_FIRST := 120.0
const TRUCK_FIRST := 480.0
const TRUCK_BACK := 300.0
const TRUCK_POS := Vector2(0.0, -8.9)
const GNOME := {"name": "Garden Gnome", "hp": 120, "dmg": 10, "atk": "bonk", "arm": "hard", "spd": 2.6, "rng": 1.2, "cd": 1.0, "mass": 12,
	"size": Vector3(0.45, 0.7, 0.45), "sup": 0, "gold": 10, "xp": 20}
const BIG_GNOME := {"name": "Garden Gnome KING", "hp": 300, "dmg": 18, "atk": "bonk", "arm": "hard", "spd": 2.2, "rng": 1.4, "cd": 1.1, "mass": 25,
	"size": Vector3(0.7, 1.1, 0.7), "sup": 0, "gold": 25, "xp": 50}
const NEST := {"name": "Wasp Nest", "hp": 400, "dmg": 6, "atk": "pop", "arm": "soft", "spd": 0.0, "rng": 3.0, "cd": 1.0, "mass": 20,
	"size": Vector3(0.9, 1.1, 0.9), "sup": 0, "gold": 40, "xp": 80, "still": true}
const TRUCK := {"name": "ICE CREAM TRUCK", "hp": 3000, "dmg": 60, "atk": "smash", "arm": "hard", "spd": 0.0, "rng": 3.0, "cd": 4.0, "mass": 200,
	"size": Vector3(3.2, 1.7, 1.6), "sup": 0, "gold": 0, "xp": 0, "still": true}
var camps: Array = []      # [{kind, side, pos (Vector3), ids [], back (clock), killer (team)}]


func _camps_setup() -> void:
	for side in 2:
		camps.append({"kind": "gnomes", "side": side, "pos": _at(side, Vector2(22.5, -9.8)), "ids": [], "back": CAMP_FIRST, "killer": -1})
		camps.append({"kind": "wasps", "side": side, "pos": _at(side, Vector2(10.0, -11.8)), "ids": [], "back": CAMP_FIRST, "killer": -1})
	camps.append({"kind": "truck", "side": -1, "pos": Vector3(TRUCK_POS.x, 0, TRUCK_POS.y), "ids": [], "back": TRUCK_FIRST, "killer": -1})


func _camp_parts(u: Dictionary) -> Array:
	var s: Vector3 = u.size
	match u.name:
		"Wasp Nest":
			return [{"shape": "sphere", "radius": s.x * 0.5, "offset": Vector3(0, s.y * 0.1, 0), "color": Color(0.62, 0.55, 0.42)},
				{"shape": "sphere", "radius": s.x * 0.38, "offset": Vector3(0, s.y * 0.38, 0), "color": Color(0.7, 0.62, 0.48), "nocol": true},
				{"shape": "cyl", "radius": 0.12, "height": 0.06, "offset": Vector3(0, -s.y * 0.05, -s.z * 0.45), "rot": Vector3(90, 0, 0), "color": BLACK, "nocol": true},
				{"size": Vector3(0.12, s.y * 0.9, 0.12), "offset": Vector3(0, -s.y * 0.25, 0), "color": WOOD, "nocol": true}]
		"ICE CREAM TRUCK":
			return [{"size": s, "color": Color(0.97, 0.97, 1.0)},
				{"size": Vector3(s.x * 1.01, s.y * 0.18, s.z * 1.01), "offset": Vector3(0, -s.y * 0.1, 0), "color": Color(1.0, 0.55, 0.75), "nocol": true},
				{"size": Vector3(s.x * 0.28, s.y * 0.5, s.z * 0.9), "offset": Vector3(-s.x * 0.62, -s.y * 0.25, 0), "color": Color(0.95, 0.95, 1.0), "nocol": true},
				{"size": Vector3(s.x * 0.2, s.y * 0.25, s.z * 0.85), "offset": Vector3(-s.x * 0.62, 0.05, 0), "color": Color(0.5, 0.75, 0.95), "nocol": true},
				{"shape": "sphere", "radius": 0.32, "offset": Vector3(0.2, s.y * 0.5 + 0.55, 0), "color": Color(1.0, 0.75, 0.85), "nocol": true},
				{"shape": "cyl", "radius": 0.16, "height": 0.5, "offset": Vector3(0.2, s.y * 0.5 + 0.22, 0), "color": Color(0.9, 0.7, 0.4), "nocol": true}] \
				+ [[-1, -1], [-1, 1], [1, -1], [1, 1]].map(func(w): return {"shape": "cyl", "radius": 0.3, "height": 0.25,
					"offset": Vector3(w[0] * s.x * 0.36, -s.y * 0.5, w[1] * s.z * 0.5), "rot": Vector3(90, 0, 0), "color": Color(0.15, 0.15, 0.17), "nocol": true})
	var big: bool = u.name.ends_with("KING")
	return [{"size": Vector3(s.x, s.y * 0.55, s.z), "offset": Vector3(0, -s.y * 0.2, 0), "color": Color(0.3, 0.45, 0.85)},
		{"shape": "sphere", "radius": s.x * 0.36, "offset": Vector3(0, s.y * 0.18, 0), "color": Color(0.98, 0.82, 0.7), "nocol": true},
		{"shape": "sphere", "radius": s.x * 0.3, "offset": Vector3(0, s.y * 0.06, -s.z * 0.2), "color": WHITE, "nocol": true},
		{"size": Vector3(s.x * 0.7, s.y * 0.22, s.z * 0.7), "offset": Vector3(0, s.y * 0.4, 0), "color": Color(0.9, 0.2, 0.2), "nocol": true},
		{"size": Vector3(s.x * 0.36, s.y * 0.2, s.z * 0.36), "offset": Vector3(0, s.y * 0.58, 0), "color": Color(0.95, 0.85, 0.2) if big else Color(0.9, 0.2, 0.2), "nocol": true}]


func _spawn_camp_toy(ci: int, u: Dictionary, at: Vector3) -> int:
	var d := {"parts": _camp_parts(u), "mass": float(u.mass), "fragility": 0.0, "lock_tilt": true, "friction": 0.6, "adamp": 3.0,
		"name": u.name, "label_h": u.size.y * 0.5 + 0.4}
	if u.get("still", false):
		d["frozen"] = true
		d["nograb"] = true
	var e = game.spawn("prop", Vector3(at.x, u.size.y * 0.5 + 0.05, at.z), d)
	e.net_sync = false
	toys[e.eid] = {"b": e, "t": 2, "look": -1, "u": u, "hp": float(u.hp), "max": float(u.hp), "lane": -1, "dmul": 1.0, "wp": 0, "pts": [],
		"cd": 0.5, "tgt": null, "re": 0.0, "owner": 0, "stuck": 0.0, "hop": 0.0, "sent": false, "until": 0.0, "force": null, "force_t": 0.0,
		"camp": ci, "home": Vector3(at.x, 0, at.z), "angry_t": 0.0}
	e.set_meta("toy", 2)
	return e.eid


func _camps_tick(dt: float) -> void:
	if camps.is_empty() or _quiet:
		return
	for ci in camps.size():
		var c: Dictionary = camps[ci]
		var ids: Array = c.ids
		for i in range(ids.size() - 1, -1, -1):
			if not toys.has(int(ids[i])):
				ids.remove_at(i)
		if ids.is_empty() and float(c.back) <= 0.0:
			_camp_cleared(ci)
		if ids.is_empty() and float(c.back) > 0.0 and _clock >= float(c.back):
			c.back = 0.0
			c.killer = -1
			var at: Vector3 = c.pos
			match str(c.kind):
				"gnomes":
					ids.append(_spawn_camp_toy(ci, GNOME, at + Vector3(-0.9, 0, 0.5)))
					ids.append(_spawn_camp_toy(ci, GNOME, at + Vector3(0.9, 0, 0.5)))
					ids.append(_spawn_camp_toy(ci, BIG_GNOME, at + Vector3(0, 0, -0.6)))
				"wasps":
					ids.append(_spawn_camp_toy(ci, NEST, at))
				"truck":
					ids.append(_spawn_camp_toy(ci, TRUCK, at))
					game.fx("tape", at + Vector3.UP * 2.0, 2.0)


## A camp's last monster broke: the rewards and the respawn clock.
func _camp_cleared(ci: int) -> void:
	var c: Dictionary = camps[ci]
	var t: int = c.killer
	c.back = _clock + {"gnomes": 60.0, "wasps": 120.0, "truck": TRUCK_BACK}[c.kind]
	if t < 0 or t > 1:
		return
	match str(c.kind):
		"wasps":
			for p in players():
				if teams.get(p.peer_id, -1) == t and _near2(p.global_position, c.pos, 15.0):
					heroes.kid(p.peer_id).buffs["lemon"] = _clock + 90.0
		"truck":
			rush_until[t] = _clock + RUSH_T
			truck_n[t] += 1
			if OS.has_environment("LW_DEBUG"):
				print("TRUCK t=%d team%d" % [int(_clock), t])
			for s in slots[t]:
				earn(s, 60.0, c.pos)
				heroes.give_xp(s.pid, 150.0)
				if not napping(s.pid):
					heroes.kid(s.pid).buffs["sugar"] = _clock + 120.0
			feed("truck", 0, -1, t)
			game.fx("boom", c.pos + Vector3.UP, 2.0)


func _camp_aggro(ci: int, by_pid: int) -> void:
	if ci < 0 or ci >= camps.size():
		return
	var c: Dictionary = camps[ci]
	var tt: int = teams.get(by_pid, -1)
	if tt >= 0:
		c.killer = tt
	for id in c.ids:
		if toys.has(int(id)):
			toys[int(id)].angry_t = _clock + 5.0


func _camp_tick(id: int, d: Dictionary, dt: float) -> void:
	var e = d.b
	var u: Dictionary = d.u
	var pos: Vector3 = e.global_position
	var home: Vector3 = d.home
	d.cd -= dt
	var still: bool = u.get("still", false)
	var angry: bool = _clock < float(d.angry_t)
	if not _near2(pos, home, 6.0) and not still:
		angry = false
		d.angry_t = 0.0
	if not angry:
		d.hp = minf(d.max, d.hp + d.max * 0.2 * dt)   # reset when left alone
		e.state = _hp_state(d.hp, d.max)
		if not still:
			var to0 := Vector3(home.x - pos.x, 0, home.z - pos.z)
			var hv0 := Vector3(e.linear_velocity.x, 0, e.linear_velocity.z)
			var want0 := to0.normalized() * float(u.spd) if to0.length() > 0.4 else Vector3.ZERO
			e.apply_central_force((want0 - hv0) * 8.0 * e.mass)
		return
	# The nearest kid or pet near home.
	var best = null
	var bd := 7.0
	for q in players():
		if teams.get(q.peer_id, -1) < 0 or q.knocked > 0.0:
			continue
		var dd: float = q.global_position.distance_to(pos)
		if dd < bd and _near2(q.global_position, home, 7.0):
			bd = dd
			best = q
	for oid in toys:
		var o: Dictionary = toys[oid]
		if o.get("pet", false) and is_instance_valid(o.b):
			var dd2: float = o.b.global_position.distance_to(pos)
			if dd2 < bd and _near2(o.b.global_position, home, 7.0):
				bd = dd2
				best = o.b
	if best == null:
		return
	if still:   # wasps sting everyone near; the truck slams round itself
		if d.cd <= 0.0 and bd <= float(u.rng):
			d.cd = float(u.cd)
			var r: float = u.rng
			if u.name == "ICE CREAM TRUCK":
				game.fx("boom", pos, 1.4)
			else:
				game.fx("splat", pos + Vector3.UP * 0.5, 0.8)
			for q in players():
				if teams.get(q.peer_id, -1) >= 0 and _near2(q.global_position, pos, r + 0.6):
					if u.name == "ICE CREAM TRUCK":
						var push: Vector3 = q.global_position - pos
						push.y = 0.0
						q.apply_central_impulse((push.normalized() * 5.0 + Vector3.UP * 3.0) * q.mass)
					_hurt_kid(q, float(u.dmg), 2, 0)
			for oid in toys.keys():
				if toys.has(oid) and toys[oid].get("pet", false) and _near2(toys[oid].b.global_position, pos, r + 0.6):
					_hurt_toy(oid, float(u.dmg), 2, 0)
		return
	var goal: Vector3 = best.global_position
	var reach: float = float(u.rng) + (0.5 if best.has_meta("is_player") else 0.4)
	var stop := _near2(pos, goal, reach)
	if stop and d.cd <= 0.0:
		d.cd = float(u.cd)
		_deal(best, float(u.dmg), 2, 0, pos, {})
		if not toys.has(id):
			return
	var to := Vector3(goal.x - pos.x, 0, goal.z - pos.z)
	var hv := Vector3(e.linear_velocity.x, 0, e.linear_velocity.z)
	var want := Vector3.ZERO if stop else to.normalized() * float(u.spd)
	e.apply_central_force((want - hv) * 8.0 * e.mass)


## Bots: a live camp on this team's side (WES jungles; anyone takes one right next to them).
func _camp_for(t: int, pos: Vector3, r: float):
	for c in camps:
		if int(c.side) == t and not (c.ids as Array).is_empty() and _near2(c.pos, pos, r):
			for id in c.ids:
				if toys.has(int(id)):
					return toys[int(id)].b
	return null


func truck_up() -> bool:
	return not camps.is_empty() and not (camps[camps.size() - 1].ids as Array).is_empty()


func _kids_up(t: int) -> int:
	var n := 0
	for s in slots[t]:
		if game.players_by_peer.has(s.pid) and not napping(s.pid):
			n += 1
	return n


## The jungle: camps appear at 2:00, pay their bounty (last hit +25%) and come back 60 s later; a hurt camp
## left alone heals back up; the ICE CREAM TRUCK at 8:00 pays every kid of the team $60 and gives SUGAR RUSH.
func _lab_jungle(host) -> void:
	var s = _slot_of(1)
	match _lab_phase:
		0:
			if _clock > 0.5:
				_lab_give_hero(1, "kev", 8)
				_clock = CAMP_FIRST + 0.1
				_lab_phase = 1
				_lab_clk = 0.0
		1:
			if _lab_clk > 0.3:
				var c: Dictionary = camps[0]   # RED's gnomes
				lab_m["gnomes"] = (c.ids as Array).size()
				respawn(host, c.pos + Vector3(0, 1.0, 2.0))
				_lab_x["w0"] = float(s.wallet)
				_lab_x["xp0"] = float(heroes.kid(1).xp)
				_lab_phase = 2
				_lab_clk = 0.0
		2:
			if _lab_clk > 0.3:
				for id in (camps[0].ids as Array).duplicate():
					hit_toy(int(id), 9999.0, 0, 1, host.global_position)
				_lab_phase = 3
				_lab_clk = 0.0
		3:
			if _lab_clk > 0.3:
				lab_m["gnome_gold"] = snappedf(float(s.wallet) - float(_lab_x.w0), 0.1)
				lab_m["gnome_xp"] = snappedf(float(heroes.kid(1).xp) - float(_lab_x.xp0), 0.1)
				lab_m["back_in"] = snappedf(float(camps[0].back) - _clock, 1.0)
				# Hurt the wasp nest, walk away: it heals back.
				var nest = toys.get(int(camps[1].ids[0]))
				hit_toy(nest.b.eid, 150.0, 0, 1, host.global_position)
				lab_m["nest_hurt"] = int(nest.hp)
				respawn(host, _at(0, Vector2(40, 8), 1.0))
				_lab_phase = 4
				_lab_clk = 0.0
		4:
			if _lab_clk > 8.0:
				var nest = toys.get(int(camps[1].ids[0]))
				lab_m["nest_healed"] = int(nest.hp)
				_clock = TRUCK_FIRST + 0.1
				_lab_phase = 5
				_lab_clk = 0.0
		5:
			if _lab_clk > 0.3:
				var tc: Dictionary = camps[camps.size() - 1]
				lab_m["truck"] = (tc.ids as Array).size()
				respawn(host, tc.pos + Vector3(0, 1.0, 3.0))
				_lab_x["w1"] = float(_slot_of(slots[0][0].pid).wallet)
				for id in (tc.ids as Array).duplicate():
					hit_toy(int(id), 99999.0, 0, 1, host.global_position)
				_lab_phase = 6
				_lab_clk = 0.0
		6:
			if _lab_clk > 0.3:
				var mate = _slot_of(slots[0][0].pid)
				lab_m["truck_pay_mate"] = int(float(mate.wallet) - float(_lab_x.w1))
				lab_m["sugar"] = heroes.sugar(1)
				lab_m["truck_back"] = snappedf(float(camps[camps.size() - 1].back) - _clock, 1.0)
				lab_m["ok"] = int(lab_m.gnomes) == 3 and is_equal_approx(float(lab_m.gnome_gold), 56.3) and float(lab_m.gnome_xp) >= 90.0 \
					and is_equal_approx(float(lab_m.back_in), 60.0) and int(lab_m.nest_hurt) == 250 and int(lab_m.nest_healed) == 400 \
					and int(lab_m.truck) == 1 and int(lab_m.truck_pay_mate) >= 60 and is_equal_approx(float(lab_m.sugar), 1.15) \
					and is_equal_approx(float(lab_m.truck_back), TRUCK_BACK)
				_lab_done = true
				lab_report()


## Hit feedback (round 5): every hit a kid lands or takes goes to the clients near it (HIT_FX_R) and always to
## the kid who dealt it and the kid who took it. The client flashes the target, freezes both for a few frames
## (hit stop), pops the number (white; orange CRIT; violet abilities; red on yourself), plays the impact and
## shakes the screen on big ones. kind 0 = a kid (id = peer), 1 = a toy (id = eid). flags: LunchHeroes.HF_*.
const HIT_FX_R := 40.0
var hit_flags := 0          # server: set around a hit by its source (crit, ability, tower), read by _hurt_*
var hit_log: Array = []     # labs: the last 64 hit events [kind, id, amount, flags, by, victim]


func hit_fx(kind: int, id: int, at: Vector3, amount: int, flags: int, by_pid: int, victim: int) -> void:
	if Net.lab != "":
		hit_log.append([kind, id, amount, flags, by_pid, victim])
		if hit_log.size() > 64:
			hit_log.pop_front()
	if ui != null:
		ui.hit(kind, id, at, amount, flags, by_pid, victim)
	var peers := multiplayer.get_peers()
	for pid in Net.audience():
		if pid == 1 or not peers.has(pid):
			continue
		var q = game.players_by_peer.get(pid)
		if pid == by_pid or pid == victim or (q != null and is_instance_valid(q) and _near2(q.global_position, at, HIT_FX_R)):
			rpc_id(pid, "_c_hit", kind, id, at, amount, flags, by_pid, victim)


@rpc("authority", "call_remote", "unreliable")
func _c_hit(kind: int, id: int, at: Vector3, amount: int, flags: int, by_pid: int, victim: int) -> void:
	if ui != null:
		ui.hit(kind, id, at, amount, flags, by_pid, victim)


## A ground line everyone sees (telegraphs: SUPER SLINGSHOT's aim).
func line_fx(from: Vector3, to: Vector3, width: float, dur: float, kind: String) -> void:
	if ui != null:
		ui.line(from, to, width, dur, kind)
	_bcast_mode("_c_line", [from, to, width, dur, kind])


@rpc("authority", "call_remote", "unreliable")
func _c_line(from: Vector3, to: Vector3, width: float, dur: float, kind: String) -> void:
	if ui != null:
		ui.line(from, to, width, dur, kind)


## KO callouts (League's announcer, as a HUD banner: two portraits and one or two words, no sentences):
## FIRST BLOOD, DOUBLE / TRIPLE KO (the same kid within 10 s), ON A ROLL (a 3 streak), SHUT DOWN (a kid on a
## 3+ streak taken out), KO otherwise. Everyone gets it; the killer and the victim also get a shake.
const MULTI_T := 10.0
var _multi := {}            # server: killer -> [count, clock of the last KO]
var callouts: Array = []    # labs: [word, killer, victim]


func callout(killer: int, victim: int, first: bool, victim_streak: int) -> void:
	var word := "KO"
	if killer != 0:
		var mk: Array = _multi.get(killer, [0, -100.0])
		var n: int = (int(mk[0]) + 1) if _clock - float(mk[1]) < MULTI_T else 1
		_multi[killer] = [n, _clock]
		var streak: int = int(heroes.kid(killer).streak)
		if first:
			word = "FIRST BLOOD"
		elif n >= 3:
			word = "TRIPLE KO"
		elif n == 2:
			word = "DOUBLE KO"
		elif victim_streak >= 3:
			word = "SHUT DOWN"
		elif streak >= 3:
			word = "ON A ROLL"
	callouts.append([word, killer, victim])
	var kt: int = teams.get(victim, 0)
	var args := [word, pname_of(killer) if killer != 0 else "", hero_of_pid(killer) if killer != 0 else -1, pname_of(victim), hero_of_pid(victim), 1 - kt, killer, victim]
	if ui != null:
		ui.callout.callv(args)
	_bcast_mode("_c_callout", args)


@rpc("authority", "call_remote", "reliable")
func _c_callout(word: String, an: String, ah: int, bn: String, bh: int, team: int, killer: int, victim: int) -> void:
	if ui != null:
		ui.callout(word, an, ah, bn, bh, team, killer, victim)


## When the ICE CREAM TRUCK is next up (0 = it is up now).
func _truck_back() -> float:
	if camps.is_empty() or truck_up():
		return 0.0
	return float(camps[camps.size() - 1].back)
