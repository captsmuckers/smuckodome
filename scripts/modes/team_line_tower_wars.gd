extends "res://scripts/modes/mode.gd"
## TEAM LINE TOWER WARS (Teams, to the last team standing). Our take on the team line-tower-wars custom maps.
##
## Every player owns one BACKYARD (a lane: a 7 x 16 lawn grid). Pests come in through the back
## gate and try to reach the patio door of your house. Each one that gets in knocks over one or
## more of your team's plastic FLAMINGOS (shared team lives). Out of flamingos = your team loses.
##
## Controls are RTS style (cursor_mode: the mouse is free, scripts/ui/ltw_hud.gd runs the cursor, the
## camera and the 6 x 2 command card): pick a kit on the card (or 1-4), its ghost follows the cursor over
## your team's lawns (green / red), LMB builds it (Shift keeps placing), RMB / Esc cancels; click a tower to
## select it (the card upgrades / sells it). GARDEN HOSE (cheap blocker, hits drones), SPRINKLER (soaks
## everything near: slow), BBQ GRILL (big damage, ground only), TRAMPOLINE (bounces pests back up the
## yard). Pests walk the shortest way round your stuff, so you build a maze. You may never close the path.
##
## Money: everyone gets their INCOME every 12 s. Sending pests at the other team costs gold now
## but raises your income for the rest of the match. The card's bottom row sends into the enemy yard
## straight across from the team yard your kid stands in (walk into a teammate's yard to pile on their
## opposite number). Kills pay a bounty to whoever owns the tower's yard (or slapped the pest).
##
## The street's double yellow line is a player-only wall: nobody crosses to the other team's yards.
## Team play: shared flamingos, build and upgrade in ANY yard of your team with your own gold,
## the HOA BOARD (the card's last button: chip-in team buys: WATER PRESSURE, MORE FLAMINGOS, BLOCK PARTY
## sends into every enemy yard, HELP A NEIGHBOR gives gold to your poorest teammate).
## Neighborhood waves hit every yard on both teams every 45 s so idle yards still get tested.
## 14:00 BLOCK PARTY: waves every 25 s, pests get tougher every minute. No clock: from 20:00 the waves bring tier-II / III pests
## and the HP growth compounds, so the last team with flamingos wins.
##
## Bots own every empty yard (real player bodies, peer ids < 0); a joining player takes one over.
##
## Network: towers are frozen props (spawn log = late joiners get them, never in snapshots).
## Pests are NOT entities: the server simulates them on the grid and sends one packed byte array
## (10 bytes per pest) 8 times a second; clients draw and interpolate them. Deaths are a reliable
## batched list. Tower shots ride along with the snapshot as pairs of ints (drawn as streams).

const Audio = preload("res://scripts/audio.gd")
const Fx = preload("res://scripts/fx.gd")
const Models = preload("res://scripts/models.gd")

## No match clock (owner, 2026-12-03; WC3 LTW plays to the last team standing). BLOCK PARTY from 14:00:
## waves every 25 s, income x1.5, pests +8% HP a minute; from OVERTIME_AT that growth compounds (+15% a
## minute) and the waves bring tier-II / tier-III pests, so every match ends.
const PARTY_AT := 840.0          # clock: BLOCK PARTY
const OVERTIME_AT := 1200.0      # clock: the waves and HP growth get serious
const LATE_GOLD := 40.0          # a yard that opens mid-match starts with this much more per minute played
const HOME_PAN := 8.0           # the RTS camera rests this far up the yard from your kid
const INCOME_T := 12.0
const BASE_INCOME := 10
const START_GOLD := 80
const WAVE_T := 45.0
const WAVE_T_PARTY := 25.0
const FIRST_WAVE := 60.0
const LIVES_BASE := 20
const LIVES_PER_YARD := 15
const LANE_CAP := 40             # pests alive per yard (more wait at the gate)
const SPAWN_GAP := 0.45
const SELL_HOLD := 0.9
const SELL_BACK := 0.75          # (WC3 LTW: 75%)
## WC3 build / upgrade time (as solo): a new tower is a construction site for BUILD_T, an upgrade takes
## UP_T[the level it reaches]; it blocks its square at once but doesn't shoot until done. SELL while it
## works = CANCEL (whoever paid gets it all back).
const BUILD_T := 1.5
const UP_T := [0.0, 0.0, 2.0, 3.0, 4.0]
const MANY_MAX := 48             # towers one group order (drag box / select all) can touch
const SNAP_T := 0.125

const COLS := 7
const ROWS := 16
const N := COLS * ROWS
const CELL := 1.5
const STREET := 7.0
const PITCH := 13.0
const GRID_TOP := -14.0
const GRID_BOT := GRID_TOP + ROWS * CELL     # 10
const PATIO_Z := 12.3                         # the patio (where the send pads used to be)
const WALK_Z := 16.0                          # sidewalk
const MAX_LANES := 8
const PAD_R := 0.85
const HOA_X := 3.4
const HOA_Z := [-4.5, -1.5, 1.5, 4.5]
const PAD_X := [-4.0, -2.0, 0.0, 2.0, 4.0]
const PAD_NAMES := ["GNOMES", "RACCOONS", "MOWER", "DRONES", "HOA PREZ"]

## BUILDER RACES (WC3 LTW): each player picks a race at the start (scripts/modes/ltw_races.gd). Race 0 = the
## four backyard towers below (kinds 0-3); race r >= 1 = kinds 4 + 5 (r - 1) .. 8 + 5 (r - 1), converted to
## Team units (Races.team_tower). TOWERS / BRANCH / RESEARCH_COST below hold every race (index = kind).
const Races = preload("res://scripts/modes/ltw_races.gd")
## The backyard race's towers: costs are [build, upgrade to 2, upgrade to 3].
const TOWERS0 := [
	{"id": "hose", "name": "GARDEN HOSE", "cost": [10, 15, 30], "dmg": [7.0, 14.0, 26.0], "rate": 0.55, "rng": 3.2, "air": true, "dt": "water",
		"blurb": "cheap blocker, hits drones"},
	{"id": "sprinkler", "name": "SPRINKLER", "cost": [30, 35, 70], "dmg": [4.0, 8.0, 14.0], "rate": 1.1, "rng": 2.6, "air": true, "dt": "water",
		"slow": [0.35, 0.45, 0.55], "soak": true, "blurb": "soaks everything near (slow)"},
	{"id": "bbq", "name": "BBQ GRILL", "cost": [45, 50, 100], "dmg": [32.0, 66.0, 125.0], "rate": 1.25, "rng": 4.2, "air": false, "dt": "fire",
		"splash": [0.9, 0.4], "blurb": "big damage, ground only"},
	{"id": "tramp", "name": "TRAMPOLINE", "cost": [35, 40, 80], "dmg": [8.0, 14.0, 22.0], "rate": [4.0, 3.2, 2.4], "rng": 1.75, "air": false, "dt": "impact",
		"back": [2, 3, 4], "blurb": "bounces pests back up the yard"},
]
## Pests. n = how many one send buys; inc = income it adds; at = unlock time (clock seconds).
const CREEPS := [
	{"id": "gnome", "name": "GARDEN GNOMES", "n": 3, "cost": 10, "inc": 1, "hp": 55.0, "spd": 1.7, "bounty": 2, "lives": 1, "at": 0.0, "arm": "ceramic", "stock": 15, "rs": 1.0},
	{"id": "raccoon", "name": "RACCOONS", "n": 2, "cost": 20, "inc": 2, "hp": 80.0, "spd": 3.0, "bounty": 3, "lives": 1, "at": 0.0, "arm": "fur", "stock": 10, "rs": 1.5},
	{"id": "mower", "name": "RIDING MOWER", "n": 1, "cost": 40, "inc": 3, "hp": 520.0, "spd": 1.25, "bounty": 9, "lives": 2, "at": 120.0, "armor": 0.1, "arm": "metal", "stock": 6, "rs": 3.0},
	{"id": "drone", "name": "DELIVERY DRONES", "n": 2, "cost": 55, "inc": 4, "hp": 170.0, "spd": 2.1, "bounty": 7, "lives": 2, "at": 240.0, "air": true, "arm": "metal", "stock": 5, "rs": 4.0},
	{"id": "hoa", "name": "HOA PRESIDENT", "n": 1, "cost": 130, "inc": 8, "hp": 3000.0, "spd": 1.0, "bounty": 40, "lives": 5, "at": 420.0, "boss": true, "arm": "plain", "stock": 2, "rs": 30.0},
	# TIER II / III (WC3 LTW Reforged's send tiers: the card's I / II / III tabs). Bigger versions of the five
	# (vis = the model, sc = extra scale, col = body colour); HEAVY ones can't be bounced and take half the slow.
	{"id": "gnome2", "name": "GNOME KINGS", "n": 2, "cost": 70, "inc": 5, "hp": 520.0, "spd": 1.6, "bounty": 5, "lives": 2, "at": 420.0, "arm": "ceramic", "stock": 8, "rs": 3.0, "vis": 0, "sc": 1.4, "crown": true},
	{"id": "raccoon2", "name": "RACCOON GANG", "n": 4, "cost": 120, "inc": 8, "hp": 300.0, "spd": 3.0, "bounty": 4, "lives": 1, "at": 450.0, "arm": "fur", "stock": 6, "rs": 4.0, "vis": 1, "sc": 1.2},
	{"id": "mower2", "name": "LAWN TRACTOR", "n": 1, "cost": 200, "inc": 12, "hp": 3400.0, "spd": 1.1, "bounty": 14, "lives": 3, "at": 480.0, "armor": 0.15, "arm": "metal", "stock": 5, "rs": 6.0, "vis": 2, "sc": 1.3, "heavy": true},
	{"id": "drone2", "name": "CARGO DRONES", "n": 2, "cost": 220, "inc": 13, "hp": 850.0, "spd": 1.9, "bounty": 10, "lives": 2, "at": 510.0, "air": true, "arm": "metal", "stock": 4, "rs": 6.0, "vis": 3, "sc": 1.4},
	{"id": "hoa2", "name": "CODE INSPECTOR", "n": 1, "cost": 650, "inc": 36, "hp": 15000.0, "spd": 1.0, "bounty": 60, "lives": 8, "at": 540.0, "boss": true, "arm": "plain", "stock": 2, "rs": 30.0, "vis": 4, "sc": 1.25, "col": Color(0.25, 0.25, 0.3)},
	{"id": "gnome3", "name": "GARDEN GIANT", "n": 1, "cost": 350, "inc": 18, "hp": 5500.0, "spd": 1.5, "bounty": 20, "lives": 3, "at": 600.0, "arm": "ceramic", "stock": 6, "rs": 4.0, "vis": 0, "sc": 2.2, "crown": true, "heavy": true},
	{"id": "raccoon3", "name": "BLACK BEAR", "n": 1, "cost": 500, "inc": 25, "hp": 7000.0, "spd": 2.4, "bounty": 26, "lives": 4, "at": 630.0, "arm": "fur", "stock": 5, "rs": 5.0, "vis": 1, "sc": 2.0, "col": Color(0.16, 0.13, 0.12), "heavy": true},
	{"id": "mower3", "name": "COMBINE HARVESTER", "n": 1, "cost": 900, "inc": 42, "hp": 21000.0, "spd": 0.9, "bounty": 45, "lives": 5, "at": 660.0, "armor": 0.2, "arm": "metal", "stock": 4, "rs": 8.0, "vis": 2, "sc": 1.8, "heavy": true},
	{"id": "drone3", "name": "BLIMP", "n": 1, "cost": 800, "inc": 38, "hp": 9500.0, "spd": 1.3, "bounty": 40, "lives": 4, "at": 690.0, "air": true, "arm": "metal", "stock": 3, "rs": 9.0, "vis": 3, "sc": 2.4},
	{"id": "hoa3", "name": "THE WHOLE HOA BOARD", "n": 1, "cost": 2600, "inc": 110, "hp": 65000.0, "spd": 0.9, "bounty": 150, "lives": 12, "at": 720.0, "boss": true, "arm": "plain", "stock": 2, "rs": 30.0, "vis": 4, "sc": 1.5, "col": Color(0.55, 0.15, 0.2)},
]
const TIER_N := 5                 # sends per tier (the card's bottom row; slot 6 is the HOA board)
const TIERS := 3
const TIER_NAMES := ["I", "II", "III"]


static func vis_of(k: int) -> int:
	return int(CREEPS[k].get("vis", k))
## stock / rs: WC3-style send stock per player (banked sends, one more every rs seconds once unlocked).
## Damage type vs armour (WC3 attack / armour types; the same table as solo Line Tower Wars, plus toxic).
const MULT := Races.MULT
## WC3 tech tree: a researched level-3 tower upgrades in place into one of two level-4 BRANCHES (the tower's
## level byte 4 / 5). Research is per player (the card's RESEARCH page: gold + RESEARCH_T); whoever pays
## for the branch needs it. Keys replace the base tower's (splash = [radius, share of the damage]).
const BRANCH0 := [
	[{"name": "FIRE HOSE", "cost": 110, "dmg": 70.0, "rate": 0.6, "rng": 3.6, "air": true, "dt": "water", "blurb": "big single blasts, hits drones"},
	 {"name": "SOAKER CANNON", "cost": 110, "dmg": 38.0, "rate": 0.5, "rng": 3.4, "air": true, "dt": "water", "chill": 0.35, "blurb": "chills what it hits (slow), hits drones"}],
	[{"name": "IMPACT SPRINKLER", "cost": 130, "dmg": 30.0, "rate": 1.0, "rng": 3.2, "air": true, "dt": "water", "slow": 0.55, "soak": true, "blurb": "soaks everything near harder"},
	 {"name": "ICE MISTER", "cost": 130, "dmg": 14.0, "rate": 1.0, "rng": 3.4, "air": true, "dt": "water", "slow": 0.72, "soak": true, "blurb": "slows everything near a lot"}],
	[{"name": "SMOKER", "cost": 220, "dmg": 190.0, "rate": 1.3, "rng": 4.2, "air": false, "dt": "fire", "splash": [1.8, 0.7], "blurb": "huge smoky splash, ground only"},
	 {"name": "BUG ZAPPER", "cost": 220, "dmg": 150.0, "rate": 1.0, "rng": 4.4, "air": true, "dt": "zap", "chain": 3, "blurb": "zaps jump to 3 pests, drones too"}],
	[{"name": "BOUNCE HOUSE", "cost": 160, "dmg": 20.0, "rate": 3.0, "rng": 2.0, "air": false, "dt": "impact", "back": 4, "multi": true, "blurb": "bounces EVERY pest in range"},
	 {"name": "SUPER TRAMPOLINE", "cost": 160, "dmg": 50.0, "rate": 2.2, "rng": 1.9, "air": false, "dt": "impact", "back": 7, "blurb": "bounces one pest a long way back"}],
]
const RESEARCH0 := [120, 150, 200, 160]
static var TOWERS: Array = _race_table(0)
static var BRANCH: Array = _race_table(1)
static var RESEARCH_COST: Array = _race_table(2)
static var TOWER_COL: Array = _race_table(3)
static var TOWER_ROLE: Array = _race_table(4)
const RESEARCH_T := 20.0
const A_RESEARCH := 96           # card action: research tower k (A_RESEARCH + k)
const A_BRANCH_B := 35           # card action: upgrade the selected level-3 tower into its second branch
## HOA board (team chip-in pads, per team): water pressure, more flamingos, block party, help a neighbor.
const PRESSURE_COST := [120, 220, 360]
const PRESSURE_BONUS := 0.15
const FLAMINGO_COST := 140
const FLAMINGO_ADD := 6
const FLAMINGO_MAX := 3
const PARTY_COST := 180
const PARTY_AT_UNLOCK := 180.0
const CHIP := 40
const GIFT := 25
const HOA_NAMES := ["WATER PRESSURE", "MORE FLAMINGOS", "BLOCK PARTY", "HELP A NEIGHBOR"]
const BOT_NAMES := ["Barb", "Doug", "Linda", "Gary", "Sheryl", "Hank", "Donna", "Rusty", "Pam", "Earl", "Kathy", "Wayne", "Trish", "Dale", "Connie", "Butch"]
const NEUTRAL := Color(0.35, 0.62, 0.3)
## UI colours: one per tower kit, pest (send pad) and HOA buy, used on the pads and in the HUD.
const TOWER_COL0 := [Color(0.3, 0.72, 1.0), Color(0.3, 0.9, 0.85), Color(1.0, 0.45, 0.2), Color(0.78, 0.5, 1.0)]
const CREEP_COL := [Color(0.95, 0.3, 0.25), Color(0.62, 0.64, 0.7), Color(0.35, 0.8, 0.3), Color(0.35, 0.75, 1.0), Color(1.0, 0.78, 0.2)]
const HOA_COL := [Color(0.4, 0.75, 1.0), Color(1.0, 0.5, 0.75), Color(1.0, 0.85, 0.3), Color(0.55, 0.95, 0.5)]
const TOWER_ROLE0 := ["cheap blocker, hits drones", "slows everything near", "big damage, ground only", "bounces pests back"]

static var next_team_size := 0   # the lobby may set this before loading (0 = automatic)

## RTS controls: hud.gd frees the mouse, the camera rig stops orbiting, the LTW HUD runs the cursor.
var cursor_mode := true
var cam_dist_max := 40.0

var team_size := 3
var slots: Array = []            # [L] -> slot dict or null (closed yard). L = t * 6 + i
var grid: Array = []             # [L] -> PackedByteArray (0 empty, kind + 1)
var dist: Array = []             # [L] -> PackedInt32Array (steps to the patio, -1 blocked/unreachable)
var towers := {}                 # L * N + ci -> tower dict
var creeps := {}                 # id -> pest dict
var lane_q: Array = []           # [L] -> Array of pending pests
var lane_qt: Array = []
var lane_n: Array = []           # [L] -> pests alive in that yard
var lane_log: Array = []         # [L] -> last sends into this yard (strings)
var closed_props: Array = []     # [L] -> [eids]
var tlives := [0, 0]
var stolen := [0, 0]             # flamingos stood back up by leaks (WC3 life stealing)
var max_lives := [0, 0]
var pressure := [0, 0]
var flamingos_bought := [0, 0]
var hoa_fund: Array = [[0, 0, 0], [0, 0, 0]]
var feed: Array = []             # last sends, everyone sees them
var _next_id := 1
var _clock := 0.0
var _inc_t := INCOME_T
var _wave_t := FIRST_WAVE
var _wave_n := 0
var _party := false
var _winner := -1
var _banner := ""
var _banner_t := 0.0
var _snap_t := 0.0
var _cs_t := 0.0
var _cs := {}
var _shots := PackedInt32Array()
var _dead := PackedInt32Array()
var _prev_b := {}
var _slap_cd := {}
var _leak_note := [0.0, 0.0]
var _leak_acc := [0, 0]
var _bot_seq := 0
var _pace := 1.0                 # labs: everything on the clock runs this much faster
var _autopilot := false
var _quiet := false              # labs: no bots thinking, no waves
var _build_now := false          # labs / the screenshot demo: towers build and upgrade instantly
var _shot_at: Array = (func():   # --tltw-at=dx,z: screenshots of the UI in your yard / on your patio
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--tltw-at="):
			return Array(a.substr(10).split_floats(","))
	return []).call()
var _synced_ids := {}
# Stats (awards)
var race_kills := {}             # race -> pests killed (labs)
var _picking := false            # the race pick (WC3 builder pick) runs before the clock does
var _pick_t := 0.0
var kills := {}
var built := {}
var sent_gold := {}
var chipped := {}
var leaks_in := {}               # yard owner -> pests that got in
var team_kills := [0, 0]
var team_leaks := [0, 0]
var peak_creeps := 0


func _init() -> void:
	title = "TEAM LINE TOWER WARS"
	blurb = "Backyard lane defense. Maze your yard, send pests at theirs, keep your flamingos standing."
	time_left = -1.0   # (no clock; a forced end, e.g. the pre-game's, sets it and it counts down)
	kill_y = -6.0
	cam_dist = 27.0
	cam_pitch = -58.0
	cam_dist_max = 40.0
	cam_offset = Vector3(0, 24, 18)
	allow_place = true
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--team-size="):
			team_size = clampi(int(a.substr(12)), 1, MAX_LANES)
			next_team_size = 0
	if next_team_size > 0:
		team_size = clampi(next_team_size, 1, MAX_LANES)
	if Net.lab == "tltw_6v6":
		team_size = MAX_LANES
	if Net.lab == "tltw_match6":
		team_size = 6
	if Net.lab == "tltw_races":
		team_size = 5
	if Net.lab == "tltw_match" and OS.has_environment("TLTW_SIZE"):   # (measuring runs)
		team_size = int(OS.get_environment("TLTW_SIZE"))
	for L in 2 * MAX_LANES:
		slots.append(null)
		var g := PackedByteArray()
		g.resize(N)
		grid.append(g)
		dist.append(PackedInt32Array())
		lane_q.append([])
		lane_qt.append(0.0)
		lane_n.append(0)
		lane_log.append([])
		closed_props.append([])


# ------------------------------------------------------------------ geometry (same on every peer)

## RED (team 0) lives on -x, BLUE on +x. Yard 0 is next to the street.
func _f(t: int) -> float:
	return -1.0 if t == 0 else 1.0


func _lane_x(L: int) -> float:
	return _f(L / MAX_LANES) * (STREET + PITCH * (L % MAX_LANES + 0.5))


func _cell_xz(L: int, ci: int) -> Vector2:
	return Vector2(_lane_x(L) + (ci % COLS - 3) * CELL, GRID_TOP + (ci / COLS + 0.5) * CELL)


func _cell_pos(L: int, ci: int, y := 0.0) -> Vector3:
	var v := _cell_xz(L, ci)
	return Vector3(v.x, y, v.y)


## Yard under a point (or -1).
func _lane_at(x: float) -> int:
	var t := 0 if x < 0.0 else 1
	var ax := absf(x) - STREET
	if ax < 0.0:
		return -1
	var i := int(ax / PITCH)
	if i >= MAX_LANES:
		return -1
	return t * MAX_LANES + i


## Grid cell under a point of yard L (or -1).
func _ci_at(L: int, x: float, z: float) -> int:
	var c := int(floor((x - _lane_x(L)) / CELL + 3.5))
	var r := int(floor((z - GRID_TOP) / CELL))
	if c < 0 or c >= COLS or r < 0 or r >= ROWS:
		return -1
	return r * COLS + c


func _pad_pos(L: int, k: int) -> Vector3:
	return Vector3(_lane_x(L) + PAD_X[k % PAD_X.size()], 0, PATIO_Z)


func _hoa_pos(t: int, k: int) -> Vector3:
	return Vector3(_f(t) * HOA_X, 0, HOA_Z[k])


func _near2(a: Vector3, b: Vector3, r: float) -> bool:
	return Vector2(a.x - b.x, a.z - b.z).length_squared() < r * r


func _on(p, at: Vector3, r := PAD_R) -> bool:
	return _near2(p.global_position, at, r) and p.global_position.y < 2.5


## The grid cell in front of a player (what {use} builds on), as L * N + ci, or -1.
func _front_key(pos: Vector3, fwd: Vector3) -> int:
	fwd.y = 0.0
	if fwd.length() < 0.1:
		return -1
	var at := pos + fwd.normalized() * 1.15
	var L := _lane_at(at.x)
	if L < 0:
		return -1
	var ci := _ci_at(L, at.x, at.z)
	if ci < 0:
		return -1
	return L * N + ci


## A tower's stats at level byte lvl (1-3 levels, 4 / 5 = branch 0 / 1).
func _ts(k: int, lvl: int) -> Dictionary:
	var u: Dictionary = TOWERS[k]
	var out := {"name": u.name, "blurb": u.blurb, "dmg": _lv(u.dmg, lvl), "rate": _lv(u.rate, lvl), "rng": float(u.rng), "air": u.air, "dt": u.dt}
	if lvl >= 4 and k < 4:
		out.merge(BRANCH[k][lvl - 4], true)   # (the backyard race's branches list every extra they keep)
		return out
	for key in u:
		if not out.has(key) and key != "cost" and key != "id":
			var v = u[key]
			out[key] = v if not (v is Array) or key == "splash" else (v[mini(lvl, 3) - 1])
	if out.has("back"):
		out.back = int(out.back)
	if lvl >= 4:
		out.merge(BRANCH[k][lvl - 4], true)   # (the other races' branches keep the tower's extras)
	return out


## TOWERS / BRANCH / RESEARCH_COST / TOWER_COL / TOWER_ROLE over every race (what 0..4), index = kind.
static func _race_table(what: int) -> Array:
	var out: Array = [TOWERS0, BRANCH0, RESEARCH0, TOWER_COL0, TOWER_ROLE0][what].duplicate()
	for r in range(1, Races.N):
		for s in Races.SLOTS:
			var T: Dictionary = Races.TOWERS[r - 1][s]
			match what:
				0:
					out.append(Races.team_tower(T))
				1:
					out.append([Races.team_branch(Races.BRANCH[r - 1][s][0]), Races.team_branch(Races.BRANCH[r - 1][s][1])])
				2:
					out.append(Races.RESEARCH[r - 1][s])
				3:
					out.append(Races.dt_color(str(T.dt)).lerp(Races.RACES[r].col, 0.45))
				4:
					out.append(str(T.tip))
	return out


## Race r's tower in card slot s (-1: race 0 has only 4).
static func kind_for(r: int, s: int) -> int:
	if r <= 0:
		return s if s < 4 else -1
	return 4 + (r - 1) * Races.SLOTS + s


static func race_of_kind(k: int) -> int:
	return 0 if k < 4 else 1 + (k - 4) / Races.SLOTS


static func slot_of(k: int) -> int:
	return k if k < 4 else (k - 4) % Races.SLOTS


static func race_slots(r: int) -> int:
	return 4 if r <= 0 else Races.SLOTS


## Bot roles -> card slot per race (the maze plan is written in roles: 0 wall, 1 slow, 2 damage, 3 special,
## 4 the far end of a wall; the backyard race keeps its old layout: hose, sprinkler, grill, trampoline, grill).
static func role_kind(r: int, role: int) -> int:
	if r <= 0:
		return [0, 1, 2, 3, 2][role]
	return kind_for(r, [0, 3, 2, 4, 1][role])


func _spent_at(k: int, lvl: int) -> int:
	var n := 0
	for i in mini(lvl, 3):
		n += int(TOWERS[k].cost[i])
	if lvl >= 4:
		n += int(BRANCH[k][lvl - 4].cost)
	return n


func _lv(v, lvl: int) -> float:
	return float(v[mini(lvl, 3) - 1]) if v is Array else float(v)


func spawn_point(pid: int, idx: int) -> Vector3:
	var s = _slot_of(pid)
	var L: int = s.L if s != null else (teams.get(pid, idx % 2) * MAX_LANES)
	return Vector3(_lane_x(L) + randf_range(-3.0, 3.0), 1.2, PATIO_Z + 1.4)


# ------------------------------------------------------------------ static level

var _signs: Array = []          # [L] -> Label3D (client)
var _flamingos: Array = [[], []]
var _lives_lbl: Array = []
var _ghost: MeshInstance3D = null
var _stream_pool: Array = []
var _stream_i := 0


func build_static() -> void:
	var half_w := STREET + PITCH * MAX_LANES
	wall_in(Vector3(-half_w - 6, -3, -23), Vector3(half_w + 6, 0, 23))
	Build.box(self, Vector3(half_w * 2 + 12, 1, 46), Vector3(0, -0.5, 0), GRASS)
	Build.box(self, Vector3(half_w * 2 + 12, 0.2, 18), Vector3(0, -0.1, 32), GRASS, Vector3.ZERO, false)
	# The street between the teams, the sidewalk along every patio, the back alley along every gate.
	Build.box(self, Vector3(STREET * 2, 0.02, 46), Vector3(0, 0.01, 0), ASPHALT, Vector3.ZERO, false)
	# The middle of the street is the team line: a double yellow line and a tall player-only wall
	# (pests and thrown things go through; players can't run over and meddle in the other team's yards).
	for s in [-0.14, 0.14]:
		Build.box(self, Vector3(0.12, 0.03, 44), Vector3(s, 0.02, 0), Color(0.95, 0.85, 0.3), Vector3.ZERO, false)
	Build.barrier(self, Vector3(0.3, 45.0, 48), Vector3(0, 22.5, 0))
	Build.box(self, Vector3(half_w * 2, 0.03, 3.0), Vector3(0, 0.015, WALK_Z), Color(0.78, 0.76, 0.72), Vector3.ZERO, false)
	Build.box(self, Vector3(half_w * 2, 0.025, 3.0), Vector3(0, 0.012, GRID_TOP - 2.5), Color(0.55, 0.5, 0.44), Vector3.ZERO, false)
	# Outer fences.
	Build.fence_wall(self, Vector3(half_w * 2 + 4, 1.4, 0.2), Vector3(0, 0.7, GRID_TOP - 4.2))
	Build.fence_wall(self, Vector3(half_w * 2 + 4, 1.4, 0.2), Vector3(0, 0.7, WALK_Z + 2.6))
	Build.fence_wall(self, Vector3(0.2, 1.4, 40), Vector3(-half_w - 1.5, 0.7, 0))
	Build.fence_wall(self, Vector3(0.2, 1.4, 40), Vector3(half_w + 1.5, 0.7, 0))
	for t in 2:
		var col: Color = TEAM_COLORS[t]
		var f := _f(t)
		# Yard boundary fences (gate end open; patio end open to the sidewalk).
		for k in MAX_LANES + 1:
			var x := f * (STREET + PITCH * k)
			Build.fence_wall(self, Vector3(0.2, 1.2, GRID_BOT - GRID_TOP + 5.0), Vector3(x, 0.6, (GRID_TOP + GRID_BOT + 4.5) * 0.5 - 0.25))
		for i in MAX_LANES:
			var L := t * MAX_LANES + i
			var lx := _lane_x(L)
			# Lawn with mowing stripes, a stone edge and the patio.
			for r in ROWS:
				var g := Color(0.4, 0.68, 0.3) if r % 2 == 0 else Color(0.34, 0.6, 0.26)
				Build.box(self, Vector3(COLS * CELL, 0.02, CELL), Vector3(lx, 0.012, GRID_TOP + (r + 0.5) * CELL), g, Vector3.ZERO, false)
			Build.box(self, Vector3(COLS * CELL + 0.4, 0.015, 0.25), Vector3(lx, 0.02, GRID_BOT + 0.12), Color(0.7, 0.68, 0.64), Vector3.ZERO, false)
			Build.box(self, Vector3(COLS * CELL + 0.4, 0.015, 0.25), Vector3(lx, 0.02, GRID_TOP - 0.12), Color(0.55, 0.42, 0.3), Vector3.ZERO, false)
			Build.box(self, Vector3(PITCH - 0.4, 0.02, 4.4), Vector3(lx, 0.014, (GRID_BOT + WALK_Z - 1.5) * 0.5), Color(0.8, 0.62, 0.48), Vector3.ZERO, false)
			Build.box(self, Vector3(PITCH - 0.4, 0.025, 0.3), Vector3(lx, 0.02, GRID_BOT + 0.35), col.lerp(WHITE, 0.3), Vector3.ZERO, false)
			# The house behind the sidewalk (its back door is where pests try to go).
			Build.model(self, "suburban/" + Build.HOUSES[(L * 5 + 3) % Build.HOUSES.size()], Vector3(lx, 0, WALK_Z + 14.0), Vector3(10.0, 0, 0), 180.0)
			# Back gate posts and the yard sign (owner name, filled in by the client state).
			for s in [-1.0, 1.0]:
				Build.box(self, Vector3(0.3, 1.6, 0.3), Vector3(lx + s * (COLS * CELL * 0.5 + 0.3), 0.8, GRID_TOP - 0.3), WOOD)
			var sg := Build.label(self, "", Vector3(lx, 2.6, GRID_TOP - 0.6), 96, col.lightened(0.35))
			_signs.append(sg)
		# Flamingo lawn: one plastic flamingo per team life (the client hides fallen ones).
		var fl_c := Color(1.0, 0.45, 0.7)
		for k in 60:
			var fp := Vector3(f * (1.2 + (k % 6) * 0.9), 0, -17.5 + (k / 6) * 0.95)
			var n := Node3D.new()
			n.position = fp
			add_child(n)
			Build.cyl(n, 0.02, 0.5, Vector3(0, 0.25, 0), Color(0.2, 0.2, 0.2), Vector3.ZERO, false)
			Build.box(n, Vector3(0.18, 0.16, 0.32), Vector3(0, 0.58, 0), fl_c, Vector3.ZERO, false)
			Build.box(n, Vector3(0.05, 0.3, 0.05), Vector3(0, 0.78, -0.13), fl_c, Vector3.ZERO, false)
			Build.box(n, Vector3(0.09, 0.08, 0.14), Vector3(0, 0.94, -0.17), fl_c, Vector3.ZERO, false)
			_flamingos[t].append(n)
		_lives_lbl.append(Build.label(self, "", Vector3(f * 3.5, 2.4, -14.0), 64, col.lightened(0.25)))
	Build.surround(self, Vector3(0, 0, 0), Vector2(half_w + 2, 20), 31, "ns", 14.0)
	if not Net.dedicated:
		_build_client_bits()


func _build_client_bits() -> void:
	_ghost = MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = Vector3(CELL * 0.95, 0.12, CELL * 0.95)
	_ghost.mesh = bm
	var gm := StandardMaterial3D.new()
	gm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	gm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	_ghost.material_override = gm
	_ghost.visible = false
	add_child(_ghost)
	_build_ui()
	for k in 48:
		var mi := MeshInstance3D.new()
		var cm := CylinderMesh.new()
		cm.top_radius = 0.05
		cm.bottom_radius = 0.05
		cm.height = 1.0
		mi.mesh = cm
		mi.visible = false
		add_child(mi)
		_stream_pool.append([mi, 0.0])


# ------------------------------------------------------------------ slots, teams, bots

## BOTS ON / OFF (the yard's BOTS box, scripts/bots.gd), read at the start. OFF: bot yards stay empty.
var _bots_on := true

func server_start() -> void:
	var humans := Net.players.size()
	team_size = clampi(maxi(team_size, ceili(humans / 2.0)), 1, MAX_LANES)
	_bots_on = preload("res://scripts/bots.gd").on()
	if not _bots_on:
		team_size = clampi(ceili(humans / 2.0), 1, MAX_LANES)   # BOTS OFF (the yard's BOTS box): a spare yard stays empty
	var lv := LIVES_BASE + LIVES_PER_YARD * team_size
	tlives = [lv, lv]
	max_lives = [lv, lv]
	_picking = _wants_pick()
	_pick_t = Races.PICK_T
	for t in 2:
		for i in MAX_LANES:
			var L := t * MAX_LANES + i
			dist[L] = _flow(grid[L])
			if i < team_size:
				slots[L] = _new_bot_slot(L)
			else:
				_close_lane(L)
	_lab_setup()
	if OS.get_cmdline_user_args().has("--tltw-demo"):
		_demo()


## --tltw-demo (screenshots): half-built mazes everywhere and a parade of every pest in the RED yards.
func _demo() -> void:
	_quiet = true
	_build_now = true
	for L in slots.size():
		var s = slots[L]
		if s == null:
			continue
		s.gold = 9999.0
		var plan: Array = _plan()
		var race := maxi(0, int(s.race))
		for j in 22:
			var it: Array = plan[j]
			_build(s, L, it[1] * COLS + it[0], role_kind(race, it[2]))
		_res_init(s)
		var n := 0
		for key in towers.keys():
			if towers[key].L == L and slot_of(towers[key].k) != 0:
				_upgrade(s, key)
				if race > 0:   # (the other races' screenshots: levels 3 and both branches)
					_upgrade(s, key)
					s.res[towers[key].k] = 2
					if n % 2 == 0:
						_upgrade(s, key, (n / 2) % 2)
					n += 1
		s.gold = 140.0
	var parade := [0, 0, 1, 0, 2, 0, 1, 3, 0, 0, 4, 1, 0, 0, 1, 2, 0, 0]
	if OS.get_cmdline_user_args().has("--tltw-tiers"):   # (screenshots: 12:40 in, tier III on the card, big pests)
		_clock = 760.0 / _pace
		_tier = 2
		_tier_seen[2] = true
		parade = [5, 7, 10, 12, 6, 11, 8, 13, 9, 14]
	for i in team_size:
		for k in parade:
			_queue(i, k, 1 if k != 3 else 2, 0, 3.0 if k < TIER_N else 1.0)
	for n in 160:   # let the parade walk into the mazes
		_creeps_tick(0.1)
	tlives = max_lives.duplicate()
	team_leaks = [0, 0]


## Pre-match SETTINGS (docs/designs/prematch_screen.md 4.2), read with setting(id) on the server. FREE-FOR-ALL /
## TEAMS is still the vote card's pick (ltw / tltw); races stay each player's pick in the match.
static func settings() -> Array:
	return [
		{"id": "gold", "label": "STARTING GOLD", "default": "normal", "applies": "level", "choices": [["normal", "NORMAL"], ["rich", "RICH (x2)"]],
			"help": "RICH: every yard starts with twice the gold, for a faster first maze."},
		{"use": "bots"},
	]


## The STARTING GOLD setting as a factor (RICH = x2).
func start_gold_x() -> float:
	return 2.0 if str(setting("gold")) == "rich" else 1.0


func _new_bot_slot(L: int) -> Dictionary:
	_bot_seq += 1
	var bid := -_bot_seq
	teams[bid] = L / MAX_LANES
	return {"pid": bid, "bot": true, "name": BOT_NAMES[(_bot_seq - 1) % BOT_NAMES.size()], "L": L, "gold": float(START_GOLD) * start_gold_x(),
		"inc": BASE_INCOME, "kit": 0, "body": false, "brain": {}, "plan": _plan(), "spent_b": 0.0,
		"race": -1 if _picking else _forced_race(L, _bot_race() if _bots_pick_races() or _clock > 0.0 else 0), "rnd": false}


# ------------------------------------------------------------------ the race pick (server)
## WC3 LTW: every player picks a builder race in the first seconds (the pick card, Races.PICK_T s or until
## every human locked in); the clock, waves, income and sends wait for it. Bots pick a few seconds in.
## Labs skip it (yards start as BACKYARD, bots too, except the bot-match labs), unless --tltw-pick or a
## tltw_race_pick lab.

func _wants_pick() -> bool:
	var args := OS.get_cmdline_user_args()
	if args.has("--tltw-demo"):
		return false
	if args.has("--tltw-pick") or Net.lab.begins_with("tltw_race_pick"):
		return true
	return Net.lab == ""


func _bots_pick_races() -> bool:
	return Net.lab in ["tltw_3v3", "tltw_6v6", "tltw_net", "tltw_match", "tltw_match6"]


## TLTW_RACES=r or r0,r1,... (tuning, by yard index L) / --tltw-races=... (screenshots) force races.
func _forced_race(L: int, dflt: int) -> int:
	var spec := OS.get_environment("TLTW_RACES")
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--tltw-races="):
			spec = a.substr(13)
	if spec == "":
		return dflt
	var parts := spec.split(",")
	return clampi(int(parts[L % parts.size()]), 0, Races.N - 1)


## A bot's pick: random, leaning toward races its team doesn't have yet.
func _bot_race(t := -1) -> int:
	var n := []
	n.resize(Races.N)
	n.fill(0)
	for x in slots:
		if x != null and int(x.get("race", -1)) >= 0 and (t < 0 or x.L / MAX_LANES == t):
			n[int(x.race)] += 1
	var lo: int = n.min()
	var opts: Array = range(Races.N).filter(func(r): return n[r] == lo)
	return opts[randi() % opts.size()] if randf() < 0.7 else randi() % Races.N


@rpc("any_peer", "call_remote", "reliable")
func _s_pick(r: int) -> void:
	_srv_pick(multiplayer.get_remote_sender_id(), r)


func _srv_pick(pid: int, r: int) -> String:
	var s = _slot_of(pid)
	if s == null or not _picking:
		return "no pick"
	if int(s.race) >= 0:
		return "already picked"
	if r < 0 or r > Races.RANDOM:
		return "?"
	s.rnd = r == Races.RANDOM
	s.race = randi() % Races.N if s.rnd else r
	return ""


func _pick_tick(dt: float) -> void:
	_pick_t -= dt
	var waiting := false
	for s in slots:
		if s == null or int(s.race) >= 0:
			continue
		if s.bot or Net.is_bot(s.pid):
			if not s.has("pick_at"):
				s.pick_at = randf_range(1.0, 4.0)
			if Races.PICK_T - _pick_t >= float(s.pick_at):
				s.race = _forced_race(s.L, _bot_race(s.L / MAX_LANES))
		else:
			waiting = true
	if _pick_t <= 0.0 or not waiting:
		_end_pick()


func _end_pick() -> void:
	var names: Array = []
	for s in slots:
		if s == null:
			continue
		if int(s.race) < 0:
			s.race = randi() % Races.N
			s.rnd = true
		names.append("%s %s" % [s.name, Races.RACES[int(s.race)].name])
	_picking = false
	print("%s: races %s" % [title, ", ".join(PackedStringArray(names))])


## The race a slot shows: -1 = not picked yet, Races.RANDOM = a RANDOM pick (hidden until the pick ends).
func _race_shown(s: Dictionary) -> int:
	if int(s.race) < 0:
		return -1
	return Races.RANDOM if _picking and s.rnd else int(s.race)


func _close_lane(L: int) -> void:
	var lx := _lane_x(L)
	var ids: Array = []
	var f = game.spawn("prop", Vector3(lx, 0.6, GRID_BOT + 4.2), {"size": Vector3(PITCH - 0.6, 1.2, 0.25), "color": Color(0.92, 0.92, 0.88),
		"frozen": true, "nograb": true, "fragility": 0.0, "name": ""})
	f.net_sync = false
	ids.append(f.eid)
	var s = game.spawn("prop", Vector3(lx, 1.2, GRID_BOT + 3.9), {"parts": [
		{"size": Vector3(0.12, 2.4, 0.12), "offset": Vector3(-1.0, 0, 0), "color": WOOD},
		{"size": Vector3(0.12, 2.4, 0.12), "offset": Vector3(1.0, 0, 0), "color": WOOD, "nocol": true},
		{"size": Vector3(2.4, 1.0, 0.08), "offset": Vector3(0, 0.7, 0), "color": Color(0.85, 0.15, 0.12), "nocol": true},
		{"size": Vector3(2.0, 0.3, 0.09), "offset": Vector3(0, 0.75, 0), "color": WHITE, "nocol": true}],
		"frozen": true, "nograb": true, "fragility": 0.0, "name": ""})
	s.net_sync = false
	ids.append(s.eid)
	closed_props[L] = ids


func _open_lane(L: int) -> void:
	for id in closed_props[L]:
		game.despawn(id)
	closed_props[L] = []
	slots[L] = _new_bot_slot(L)
	slots[L].gold = float(START_GOLD) * start_gold_x() + LATE_GOLD * _clock * _pace / 60.0   # (the waves have grown)
	grid[L].fill(0)
	dist[L] = _flow(grid[L])


## A human gets the yard of a bot on the team with fewer humans. Full? Open a new pair of yards.
func spawn_data(pid: int) -> Dictionary:
	var s = _slot_of(pid)
	if s == null:
		var hn := [0, 0]
		for x in slots:
			if x != null and not x.bot:
				hn[x.L / MAX_LANES] += 1
		var t := 0 if hn[0] <= hn[1] else 1
		s = _take_bot_slot(t, pid)
		if s == null:
			s = _take_bot_slot(1 - t, pid)
		if s == null and team_size < MAX_LANES:
			_open_lane(team_size)
			_open_lane(MAX_LANES + team_size)
			team_size += 1
			for k in 2:
				max_lives[k] += LIVES_PER_YARD
				tlives[k] += LIVES_PER_YARD
			s = _take_bot_slot(t, pid)
		if s == null:
			teams[pid] = t
	var tt: int = teams.get(pid, 0)
	return {"team": tt, "hat": TEAM_COLORS[tt]}


func _take_bot_slot(t: int, pid: int):
	for i in MAX_LANES:
		var s = slots[t * MAX_LANES + i]
		if s != null and s.bot:
			var old: int = s.pid
			if game.players_by_peer.has(old):
				game.despawn(game.players_by_peer[old].eid)
			game.inputs.erase(old)
			teams.erase(old)
			var was: String = s.name
			s.pid = pid
			s.bot = false
			s.name = pname_of(pid)
			s.brain = {}
			teams[pid] = t
			if _picking:
				s.race = -1   # (they pick their own)
				s.rnd = false
			elif _clock <= 0.0 and (Net.lab != "" or OS.get_cmdline_user_args().has("--tltw-demo")) and not _bots_pick_races():
				s.race = _forced_race(s.L, 0)   # (labs: a human yard is BACKYARD unless told otherwise)
			if _clock <= 0.0:
				for a in OS.get_cmdline_user_args():
					if a.begins_with("--tltw-race="):   # (screenshots: the host's race)
						s.race = clampi(int(a.substr(12)), 0, Races.N - 1)
			if _clock > 1.0:
				game.announce("%s took over %s's yard" % [s.name, was])
			return s
	return null


func _slot_of(pid: int):
	for s in slots:
		if s != null and s.pid == pid:
			return s
	return null


func pname_of(pid: int) -> String:
	if pid < 0:
		var s = _slot_of(pid)
		return "Bot " + str(s.name) if s != null else "a bot"
	return super.pname_of(pid)


func _owner_name(L: int) -> String:
	var s = slots[L]
	if s == null:
		return ""
	return ("Bot " + str(s.name)) if s.bot else str(s.name)


## Yards whose person left go back to a bot; bot yards without a body get one.
func _slots_tick() -> void:
	for s in slots:
		if s == null:
			continue
		if not s.bot and s.pid > 0 and not Net.players.has(s.pid):
			var was: String = s.name
			_bot_seq += 1
			s.pid = -_bot_seq
			s.bot = true
			s.name = BOT_NAMES[(_bot_seq - 1) % BOT_NAMES.size()]
			s.body = false
			s.brain = {}
			teams[s.pid] = s.L / MAX_LANES
			game.announce("%s left: Bot %s takes over the yard" % [was, s.name])
		if s.bot and _bots_on and not game.players_by_peer.has(s.pid):
			var t: int = s.L / MAX_LANES
			var pos := Vector3(_lane_x(s.L) + randf_range(-3, 3), 1.2, PATIO_Z + 1.4)
			game.spawn("player", pos, {"peer": s.pid, "name": "Bot " + str(s.name), "color": Color.from_hsv(randf(), 0.5, 0.9),
				"look": "", "outfit": {}, "team": t, "hat": TEAM_COLORS[t]})
			s.body = true


func on_player_fell(p) -> void:
	var s = _slot_of(p.peer_id)
	var L: int = s.L if s != null else teams.get(p.peer_id, 0) * MAX_LANES
	respawn(p, Vector3(_lane_x(L), 1.2, PATIO_Z + 1.4))


func _exit_tree() -> void:
	if game == null:
		return
	for k in game.inputs.keys():
		if int(k) < 0:
			game.inputs.erase(k)


# ------------------------------------------------------------------ the grid

## Steps from each cell to the patio (bottom row = 0), walking 4 ways round towers. extra: one more blocked cell.
func _flow(g: PackedByteArray, extra := -1) -> PackedInt32Array:
	var d := PackedInt32Array()
	d.resize(N)
	d.fill(-1)
	var q := PackedInt32Array()
	for c in COLS:
		var ci := (ROWS - 1) * COLS + c
		if g[ci] == 0 and ci != extra:
			d[ci] = 0
			q.append(ci)
	var h := 0
	while h < q.size():
		var ci := q[h]
		h += 1
		var c := ci % COLS
		var r := ci / COLS
		for nb in [ci - COLS if r > 0 else -1, ci + COLS if r < ROWS - 1 else -1, ci - 1 if c > 0 else -1, ci + 1 if c < COLS - 1 else -1]:
			if nb >= 0 and d[nb] < 0 and g[nb] == 0 and nb != extra:
				d[nb] = d[ci] + 1
				q.append(nb)
	return d


func _entry_open(d: PackedInt32Array) -> bool:
	for c in COLS:
		if d[c] >= 0:
			return true
	return false


## "" if team t may build on L's cell ci now, else why not.
func _build_problem(L: int, ci: int) -> String:
	if slots[L] == null:
		return "nobody lives here"
	if grid[L][ci] != 0:
		return "taken"
	var d := _flow(grid[L], ci)
	if not _entry_open(d):
		return "that would close the path (pests always need a way in)"
	for id in creeps:
		var cr: Dictionary = creeps[id]
		if cr.L != L or cr.air:
			continue
		var here := _ci_at(L, cr.x, cr.z)
		if here == ci or cr.wc == ci:
			return "a pest is standing there"
		if (here >= 0 and d[here] < 0) or (cr.wc >= 0 and d[cr.wc] < 0):
			return "that would trap a pest"
	return ""


func _tower_parts(k: int, lvl: int, t: int, busy := 0) -> Array:
	var tc: Color = TEAM_COLORS[t]
	var out: Array = []
	var scf: Array = []   # (the scaffold goes on after the model: the first part is the collider)
	if busy != 0:
		# WC3 construction look: wooden scaffold poles and rails round the tower.
		for a in 4:
			scf.append({"size": Vector3(0.08, 1.5, 0.08), "offset": Vector3(0.62 if a % 2 == 0 else -0.62, 0.55, 0.62 if a < 2 else -0.62), "color": WOOD, "nocol": true})
		for z in [0.62, -0.62]:
			scf.append({"size": Vector3(1.3, 0.07, 0.07), "offset": Vector3(0, 1.0, z), "color": WOOD, "nocol": true})
		for x in [0.62, -0.62]:
			scf.append({"size": Vector3(0.07, 0.07, 1.3), "offset": Vector3(x, 0.45, 0), "color": WOOD, "nocol": true})
	match k:
		0:
			out = [{"size": Vector3(1.2, 0.5, 1.2), "color": Color(0.6, 0.45, 0.3)},
				{"shape": "cyl", "radius": 0.36, "height": 0.26, "offset": Vector3(0, 0.55, 0), "rot": Vector3(0, 0, 90), "color": Color(0.15, 0.6, 0.2), "nocol": true},
				{"shape": "cyl", "radius": 0.1, "height": 0.32, "offset": Vector3(0, 0.55, 0), "rot": Vector3(0, 0, 90), "color": Color(1, 0.85, 0.2), "nocol": true},
				{"size": Vector3(0.1, 0.1, 0.45), "offset": Vector3(0, 0.35, -0.6), "color": Color(1, 0.85, 0.2), "nocol": true}]
		1:
			out = [{"shape": "cyl", "radius": 0.58, "height": 0.4, "color": Color(0.6, 0.6, 0.62)},
				{"shape": "cyl", "radius": 0.06, "height": 0.8, "offset": Vector3(0, 0.6, 0), "color": Color(0.3, 0.3, 0.32), "nocol": true},
				{"shape": "cyl", "radius": 0.24, "height": 0.12, "offset": Vector3(0, 1.0, 0), "color": Color(1, 0.8, 0.15), "nocol": true},
				{"size": Vector3(0.9, 0.04, 0.06), "offset": Vector3(0, 1.08, 0), "color": Color(0.5, 0.8, 1.0), "nocol": true}]
		2:
			out = [{"size": Vector3(1.1, 0.35, 1.1), "color": Color(0.62, 0.3, 0.24)},
				{"shape": "sphere", "radius": 0.42, "offset": Vector3(0, 0.55, 0), "color": Color(0.1, 0.1, 0.1), "nocol": true},
				{"size": Vector3(0.9, 0.05, 0.9), "offset": Vector3(0, 0.6, 0), "color": Color(0.35, 0.35, 0.35), "nocol": true},
				{"size": Vector3(0.28, 0.07, 0.07), "offset": Vector3(0, 0.99, 0), "color": Color(0.8, 0.8, 0.8), "nocol": true},
				{"size": Vector3(0.12, 0.12, 0.12), "offset": Vector3(0.18, 0.7, -0.1), "color": Color(1, 0.4, 0.1), "nocol": true}]
		3:
			out = [{"shape": "cyl", "radius": 0.66, "height": 0.45, "color": Color(0.12, 0.12, 0.14)},
				{"shape": "cyl", "radius": 0.72, "height": 0.08, "offset": Vector3(0, 0.22, 0), "color": Color(0.2, 0.55, 1.0), "nocol": true},
				{"shape": "cyl", "radius": 0.58, "height": 0.03, "offset": Vector3(0, 0.25, 0), "color": Color(0.05, 0.05, 0.06), "nocol": true}]
		_:
			# The other races (ltw_races.gd): a low collider block (the prop's origin, 0.2 up) and the
			# model standing on that plinth, 1.15x to fill Team's bigger squares.
			var rr := race_of_kind(k)
			var sl := slot_of(k)
			out = [{"size": Vector3(1.2, 0.4, 1.2), "color": (Races.RACES[rr].col as Color).lerp(Color(0.45, 0.4, 0.35), 0.6)}]
			var ps: Array = Races.parts(rr, sl)
			if lvl >= 4:
				ps = ps + Races.branch_parts(rr, sl, lvl - 4)
			var sc := 1.15 * (1.0 + 0.1 * (mini(lvl, 3) - 1))
			for p in ps:
				var q: Dictionary = p.duplicate()
				q.offset = Vector3(q.offset.x * sc, q.offset.y * sc + 0.2, q.offset.z * sc)   # (on top of the plinth)
				if q.has("size"):
					q.size = q.size * sc
				if q.has("radius"):
					q.radius = float(q.radius) * sc
				if q.has("height"):
					q.height = float(q.height) * sc
				q.nocol = true
				out.append(q)
	out.append_array(scf)
	var base_h: float = 0.5 if k == 0 else (0.4 if k == 1 else (0.35 if k == 2 else (0.45 if k == 3 else 0.4)))
	out.append({"size": Vector3(1.26, 0.08, 1.26), "offset": Vector3(0, -base_h * 0.5 + 0.06, 0), "color": tc, "nocol": true})
	for s in mini(lvl, 3) - 1:
		out.append({"size": Vector3(0.16, 0.16, 0.16), "offset": Vector3(-0.2 + s * 0.4, base_h * 0.5 + 0.1, 0.45), "color": Color(1, 0.9, 0.2), "nocol": true})
	if lvl >= 4:
		var top := base_h * 0.5
		out.append({"size": Vector3(0.18, 0.18, 0.18), "offset": Vector3(0.45, top + 0.1, 0.45), "rot": Vector3(45, 45, 0), "nocol": true,
			"color": Color(1.0, 0.45, 0.85) if lvl == 5 else Color(0.4, 1.0, 1.0)})
		match [k if k < 4 else -1, lvl - 4]:
			[0, 0]:   # fire hose: a red reel
				out.append({"shape": "cyl", "radius": 0.3, "height": 0.2, "offset": Vector3(0, top + 0.45, 0), "rot": Vector3(0, 0, 90), "color": Color(0.85, 0.15, 0.1), "nocol": true})
			[0, 1]:   # soaker cannon: a big orange water gun barrel
				out.append({"size": Vector3(0.22, 0.22, 0.8), "offset": Vector3(0, top + 0.5, -0.1), "color": Color(1.0, 0.55, 0.1), "nocol": true})
			[1, 0]:   # impact sprinkler: a tall red head
				out.append({"shape": "cyl", "radius": 0.08, "height": 0.6, "offset": Vector3(0, top + 1.0, 0), "color": Color(0.85, 0.2, 0.15), "nocol": true})
			[1, 1]:   # ice mister: a white cap
				out.append({"shape": "sphere", "radius": 0.28, "offset": Vector3(0, top + 1.05, 0), "color": Color(0.92, 0.97, 1.0), "nocol": true})
			[2, 0]:   # smoker: a chimney and a puff
				out.append({"shape": "cyl", "radius": 0.1, "height": 0.7, "offset": Vector3(0.25, top + 0.9, 0), "color": Color(0.25, 0.25, 0.28), "nocol": true})
				out.append({"shape": "sphere", "radius": 0.2, "offset": Vector3(0.25, top + 1.35, 0), "color": Color(0.75, 0.75, 0.75), "nocol": true})
			[2, 1]:   # bug zapper: a blue lantern
				out.append({"size": Vector3(0.35, 0.5, 0.35), "offset": Vector3(0, top + 1.0, 0), "color": Color(0.45, 0.55, 1.0), "nocol": true})
			[3, 0]:   # bounce house: a red castle on the mat
				out.append({"size": Vector3(0.75, 0.45, 0.75), "offset": Vector3(0, top + 0.3, 0), "color": Color(0.95, 0.3, 0.25), "nocol": true})
			[3, 1]:   # super trampoline: a net ring
				out.append({"shape": "cyl", "radius": 0.7, "height": 0.06, "offset": Vector3(0, top + 0.6, 0), "color": Color(0.2, 0.85, 0.4), "nocol": true})
	return out


func _tower_y(k: int) -> float:
	return [0.25, 0.2, 0.175, 0.225][k] if k < 4 else 0.2


## owner: the builder's yard (slot index): it survives a bot / human takeover of that yard.
func _spawn_tower_prop(L: int, ci: int, k: int, lvl: int, owner: int, busy := 0) -> int:
	var t: int = L / MAX_LANES
	var e = game.spawn("prop", _cell_pos(L, ci, _tower_y(k)), {"parts": _tower_parts(k, lvl, t, busy), "frozen": true, "nograb": true,
		"fragility": 0.0, "mass": 50.0, "name": "", "tw": [L, ci, k, lvl, owner, busy]})
	e.net_sync = false
	return e.eid


## Start a tower's construction / upgrade (to = the level it ends at, pay = what a cancel gives back to
## slot ps). The prop is respawned with scaffolding (the tw data's 6th byte: 1 building, 2 upgrading).
func _start_work(tw: Dictionary, t: float, to: int, pay: int, ps: int) -> void:
	tw.to = to
	tw.pay = pay
	tw.ps = ps
	tw.bt = 0.0 if _build_now else t
	if tw.bt <= 0.0:
		_finish_work(tw)
		return
	tw.busy = 1 if to == 1 else 2
	game.despawn(tw.eid)
	tw.eid = _spawn_tower_prop(tw.L, tw.ci, tw.k, tw.lvl, tw.os, tw.busy)


func _finish_work(tw: Dictionary) -> void:
	_aura_dirty = true
	tw.bt = 0.0
	tw.busy = 0
	if int(tw.to) > 1:
		tw.spent += int(tw.pay)
	tw.lvl = int(tw.to)
	tw.pay = 0
	tw.cd = minf(float(tw.cd), 0.2)
	game.despawn(tw.eid)
	tw.eid = _spawn_tower_prop(tw.L, tw.ci, tw.k, tw.lvl, tw.os)


func _work_tick(dt: float) -> void:
	for key in towers:
		var tw: Dictionary = towers[key]
		if float(tw.get("bt", 0.0)) > 0.0:
			tw.bt = float(tw.bt) - dt * _pace
			if float(tw.bt) <= 0.0:
				_finish_work(tw)
				game.fx("splat", _cell_pos(tw.L, tw.ci, 0.8), 0.5)


static func is_busy(tw: Dictionary) -> bool:
	return float(tw.get("bt", 0.0)) > 0.0


## Build (server). by: the paying slot. Returns "" or the reason it can't.
func _build(s: Dictionary, L: int, ci: int, k: int) -> String:
	if L / MAX_LANES != s.L / MAX_LANES:
		return "not your team's yard"
	var why := _build_problem(L, ci)
	if why != "":
		return why
	if _picking or k < 0 or k >= TOWERS.size() or race_of_kind(k) != int(s.get("race", 0)):
		return "not one of your race's towers"
	var cost: int = TOWERS[k].cost[0]
	if s.gold < cost:
		return "need $%d" % cost
	s.gold -= cost
	grid[L][ci] = k + 1
	_aura_dirty = true
	dist[L] = _flow(grid[L])
	var key := L * N + ci
	towers[key] = {"L": L, "ci": ci, "k": k, "lvl": 1, "os": s.L, "cd": 0.3, "spent": cost, "eid": _spawn_tower_prop(L, ci, k, 1, s.L),
		"pos": _cell_xz(L, ci), "bt": 0.0, "busy": 0, "to": 1, "pay": 0}
	_start_work(towers[key], BUILD_T, 1, cost, s.L)
	built[s.pid] = built.get(s.pid, 0) + 1
	game.fx("poof", _cell_pos(L, ci, 0.5), 0.6)
	return ""


func _upgrade(s: Dictionary, key: int, b := 0) -> String:
	var tw = towers.get(key)
	if tw == null:
		return "nothing there"
	if tw.L / MAX_LANES != s.L / MAX_LANES:
		return "not your team's"
	if is_busy(tw):
		return "still building" if int(tw.busy) == 1 else "already upgrading"
	if tw.lvl >= 4:
		return "maxed"
	_res_init(s)
	var cost: int
	if tw.lvl == 3:
		if int(s.res[tw.k]) != 2:
			return "research it first"
		cost = int(BRANCH[tw.k][clampi(b, 0, 1)].cost)
	else:
		cost = TOWERS[tw.k].cost[tw.lvl]
	if s.gold < cost:
		return "need $%d" % cost
	s.gold -= cost
	_start_work(tw, float(UP_T[mini(tw.lvl + 1, 4)]), tw.lvl + 1 if tw.lvl < 3 else 4 + clampi(b, 0, 1), cost, s.L)
	game.fx("splat", _cell_pos(tw.L, tw.ci, 0.8), 0.6)
	return ""


func _res_init(s: Dictionary) -> void:
	if not s.has("res"):
		s.res = []
		s.res_t = []
		for k in TOWERS.size():
			s.res.append(0)
			s.res_t.append(0.0)


## Research tower k's branches (WC3 Research Center), per player: gold now, done after RESEARCH_T.
func _research(s: Dictionary, k: int) -> String:
	_res_init(s)
	if k < 0 or k >= TOWERS.size() or race_of_kind(k) != int(s.get("race", 0)):
		return "?"
	if int(s.res[k]) == 2:
		return "already researched"
	if int(s.res[k]) == 1:
		return "already researching"
	if s.gold < RESEARCH_COST[k]:
		return "need $%d" % RESEARCH_COST[k]
	s.gold -= RESEARCH_COST[k]
	s.res[k] = 1
	s.res_t[k] = RESEARCH_T
	return ""


func _research_tick(dt: float) -> void:
	for s in slots:
		if s == null or not s.has("res"):
			continue
		for k in TOWERS.size():
			if int(s.res[k]) == 1:
				s.res_t[k] = float(s.res_t[k]) - dt * _pace
				if float(s.res_t[k]) <= 0.0:
					s.res[k] = 2
					_tell(int(s.pid), "%s research done" % TOWERS[k].name)


func _sell(s: Dictionary, key: int) -> void:
	var tw = towers.get(key)
	if tw == null:
		return
	_aura_dirty = true
	if is_busy(tw):
		# WC3 cancel: whoever paid for the construction / upgrade gets it all back.
		if int(tw.get("ps", tw.os)) != s.L:
			return
		s.gold += int(tw.pay)
		if int(tw.busy) == 2:
			tw.to = tw.lvl
			tw.pay = 0
			_finish_work(tw)
			return
		game.despawn(tw.eid)
		towers.erase(key)
		grid[tw.L][tw.ci] = 0
		dist[tw.L] = _flow(grid[tw.L])
		game.fx("poof", _cell_pos(tw.L, tw.ci, 0.4), 0.8)
		return
	if tw.os != s.L:
		return
	s.gold += floorf(tw.spent * SELL_BACK)
	game.despawn(tw.eid)
	towers.erase(key)
	grid[tw.L][tw.ci] = 0
	dist[tw.L] = _flow(grid[tw.L])
	game.fx("poof", _cell_pos(tw.L, tw.ci, 0.4), 0.8)


# ------------------------------------------------------------------ pests

func _queue(L: int, k: int, st: int, from: int, hpm := 1.0) -> void:
	lane_q[L].append([k, st, from, hpm])


func _spawn_creep(L: int, k: int, st: int, from: int, hpm: float) -> void:
	var u: Dictionary = CREEPS[k]
	var d: PackedInt32Array = dist[L]
	var cols: Array = []
	for c in COLS:
		if d[c] >= 0:
			cols.append(c)
	if cols.is_empty():
		return
	var c: int = cols[randi() % cols.size()]
	var id := _next_id
	_next_id = _next_id % 65000 + 1
	var x := _lane_x(L) + (c - 3) * CELL
	var hp: float = u.hp * hpm
	var cr := {"id": id, "k": k, "st": st, "L": L, "x": x, "z": GRID_TOP - 1.0, "y": 0.0, "hp": hp, "mx": hp, "spd": float(u.spd),
		"air": u.get("air", false), "boss": u.get("boss", false) or u.get("heavy", false), "armor": float(u.get("armor", 0.0)), "wc": c, "exit": false,
		"dir": Vector2i(0, 1), "slow_t": 0.0, "slow_f": 0.0, "b": null, "from": from, "prog": 999, "wx": x, "wz": GRID_TOP - 1.0,
		"dot": 0.0, "dot_t": 0.0, "dot_by": 0, "amp": 0.0, "amp_t": 0.0, "stun_t": 0.0, "stun_imm": 0.0}
	if cr.air:
		cr.y = 2.4
		cr.wc = -1
		cr.exit = true
		cr.wx = x + randf_range(-1.0, 1.0)
		cr.wz = GRID_BOT + 0.6
	else:
		var w := _cell_xz(L, c)
		cr.wx = w.x
		cr.wz = w.y
		cr.prog = d[c]
	creeps[id] = cr
	lane_n[L] += 1


## Next waypoint for a walking pest that just reached the centre of cell cr.wc. False = it got in.
func _next_wp(cr: Dictionary) -> bool:
	if cr.exit:
		return false
	var L: int = cr.L
	var d: PackedInt32Array = dist[L]
	var ci: int = cr.wc
	var r := ci / COLS
	var c := ci % COLS
	if r == ROWS - 1:
		cr.exit = true
		cr.wx = cr.x
		cr.wz = GRID_BOT + 0.6
		cr.prog = 0
		return true
	var here: int = d[ci]
	var best := -1
	var best_v := 1 << 30
	var opts: Array = []
	for dv in [Vector2i(0, 1), Vector2i(1, 0), Vector2i(-1, 0), Vector2i(0, -1)]:
		var nc: int = c + dv.x
		var nr: int = r + dv.y
		if nc < 0 or nc >= COLS or nr < 0 or nr >= ROWS:
			continue
		var ni := nr * COLS + nc
		var v: int = d[ni]
		if v < 0:
			continue
		if here >= 0 and v == here - 1:
			opts.append([ni, dv])
		elif here < 0 and v < best_v:
			best_v = v
			best = ni
	if not opts.is_empty():
		var pick: Array = opts[randi() % opts.size()]
		for o in opts:
			if o[1] == cr.dir:
				pick = o     # keep going straight when that's just as short
		best = pick[0]
		cr.dir = pick[1]
	if best < 0:
		return true   # boxed in somehow (shouldn't happen): wait for a path
	cr.wc = best
	cr.prog = d[best]
	var w := _cell_xz(L, best)
	cr.wx = w.x
	cr.wz = w.y
	return true


func _creeps_tick(dt: float) -> void:
	for L in lane_q.size():
		if lane_q[L].is_empty():
			continue
		lane_qt[L] -= dt
		if lane_qt[L] <= 0.0 and lane_n[L] < LANE_CAP:
			lane_qt[L] = SPAWN_GAP
			var e: Array = lane_q[L].pop_front()
			_spawn_creep(L, e[0], e[1], e[2], e[3])
	var leaked: Array = []
	for id in creeps.keys():
		var cr = creeps.get(id)
		if cr == null:
			continue
		cr.amp_t -= dt
		cr.stun_imm -= dt
		if cr.dot_t > 0.0:   # poison / burn (race specials)
			cr.dot_t -= dt
			_hurt(cr, float(cr.dot) * dt, int(cr.dot_by))
			if not creeps.has(id):
				continue
		if cr.stun_t > 0.0 and cr.b == null:   # stunned: stands still
			cr.stun_t -= dt
			continue
		if cr.b != null:
			var b: Dictionary = cr.b
			b.t += dt
			var s := clampf(b.t / 0.6, 0.0, 1.0)
			cr.x = lerpf(b.fx, cr.wx, s)
			cr.z = lerpf(b.fz, cr.wz, s)
			cr.y = 4.0 * 2.2 * s * (1.0 - s)
			if s >= 1.0:
				cr.b = null
				cr.y = 0.0
			continue
		var mul := 1.0
		if cr.slow_t > 0.0:
			cr.slow_t -= dt
			mul = 1.0 - cr.slow_f * (0.5 if cr.boss else 1.0)
		var step: float = cr.spd * mul * dt
		var guard := 0
		while step > 0.0 and guard < 4:
			guard += 1
			var to := Vector2(cr.wx - cr.x, cr.wz - cr.z)
			var dl := to.length()
			if dl > step:
				cr.x += to.x / dl * step
				cr.z += to.y / dl * step
				step = 0.0
			else:
				cr.x = cr.wx
				cr.z = cr.wz
				step -= dl
				if cr.air or not _next_wp(cr):
					leaked.append(id)
					break
	for id in leaked:
		_leak(creeps[id])


func _leak(cr: Dictionary) -> void:
	var L: int = cr.L
	var t: int = L / MAX_LANES
	var u: Dictionary = CREEPS[cr.k]
	var cost: int = u.lives if cr.st != 2 else (3 if u.get("boss", false) else 1)   # neighborhood waves cost 1 (the president 3)
	tlives[t] = maxi(0, tlives[t] - cost)
	team_leaks[t] += 1
	var s = slots[L]
	if s != null:
		leaks_in[s.pid] = leaks_in.get(s.pid, 0) + 1
		if int(s.pid) > 0:
			game.sfx("ltw_leak", Vector3.ZERO, 0.8, 1.0, int(s.pid))   # your yard's alarm
		if s.bot:
			s.brain["leak_t"] = _clock
	# WC3 LTW: a leak STEALS lives: the sending team's knocked-over flamingos stand back up (up to its
	# max). Neighborhood waves (st 2) steal for nobody.
	if cr.st != 2 and int(cr.st) != t:
		var got := clampi(max_lives[cr.st] - tlives[cr.st], 0, cost)
		tlives[cr.st] += got
		stolen[cr.st] += got
	_remove_creep(cr, true)
	game.fx("boom", Vector3(cr.x, 0.5, GRID_BOT + 0.8), 0.6)
	_leak_acc[t] += cost
	if _clock - _leak_note[t] > 3.0:
		_leak_note[t] = _clock
		game.announce("%s: pests got into %s's house! -%d flamingo%s (%d left)" % [TEAM_NAMES[t], _owner_name(L), _leak_acc[t], "" if _leak_acc[t] == 1 else "s", tlives[t]])
		_leak_acc[t] = 0


## Who gets a tower's bounty: whoever owns the builder's yard now.
func _tw_pid(tw: Dictionary) -> int:
	var o = slots[int(tw.os)] if int(tw.os) >= 0 and int(tw.os) < slots.size() else null
	return int(o.pid) if o != null else 0


func _remove_creep(cr: Dictionary, leak: bool) -> void:
	creeps.erase(cr.id)
	lane_n[cr.L] = maxi(0, lane_n[cr.L] - 1)
	_dead.append(cr.id | ((1 if leak else 0) << 16))


func _hurt(cr: Dictionary, dmg: float, by_pid: int, dt := "") -> void:
	if not creeps.has(cr.id):
		return
	if dt != "":
		dmg *= float(MULT[dt].get(str(CREEPS[cr.k].get("arm", "plain")), 1.0))
	if float(cr.get("amp_t", 0.0)) > 0.0:
		dmg *= 1.0 + float(cr.amp)   # painted (race specials: amp)
	cr.hp -= dmg * (1.0 - cr.armor)
	if cr.hp <= 0.0:
		var u: Dictionary = CREEPS[cr.k]
		var bounty: int = u.bounty
		var s = _slot_of(by_pid)
		if s != null:
			s.gold += bounty
			race_kills[int(s.get("race", 0))] = int(race_kills.get(int(s.get("race", 0)), 0)) + 1
		kills[by_pid] = kills.get(by_pid, 0) + 1
		team_kills[cr.L / MAX_LANES] += 1
		_remove_creep(cr, false)


## The race specials a hit leaves on a pest (ltw_races.gd): chill, poison / burn, paint, stun.
func _on_hit(cr: Dictionary, u: Dictionary, mul: float, who: int) -> void:
	if not creeps.has(cr.id):
		return
	if Net.lab == "tltw_races":   # (the lab counts which specials each race used)
		var ws = _slot_of(who)
		for key in ["chill", "dot", "amp", "stun", "slow"]:
			if ws != null and float(u.get(key, 0.0)) > 0.0:
				_lab_x["%s%d" % [key, int(ws.race)]] = true
	if float(u.get("chill", 0.0)) > 0.0:
		cr.slow_f = maxf(cr.slow_f, u.chill) if cr.slow_t > 0.0 else float(u.chill)
		cr.slow_t = 1.6
	if float(u.get("dot", 0.0)) > 0.0:
		var dps: float = float(u.dot) * mul   # (poison / burns ignore armour types)
		if cr.dot_t <= 0.0 or dps >= float(cr.dot):
			cr.dot = dps
			cr.dot_by = who
		cr.dot_t = Races.DOT_T
	if float(u.get("amp", 0.0)) > 0.0:
		cr.amp = maxf(float(u.amp), float(cr.amp) if cr.amp_t > 0.0 else 0.0)
		cr.amp_t = Races.AMP_T
	if float(u.get("stun", 0.0)) > 0.0 and not CREEPS[cr.k].get("boss", false) and cr.stun_imm <= 0.0:
		cr.stun_t = maxf(cr.stun_t, float(u.stun) * (0.5 if cr.boss else 1.0))
		cr.stun_imm = cr.stun_t + Races.STUN_IMMUNE


## Auras (workbench, lifeguard) per tower key: Vector2(damage x, cooldown x). Recomputed when towers change.
var _aura := {}
var _aura_dirty := true


func _auras() -> void:
	_aura_dirty = false
	_aura.clear()
	var src: Array = []
	for key in towers:
		var tw: Dictionary = towers[key]
		if tw.k < 4 or is_busy(tw):
			continue
		var u := _ts(tw.k, tw.lvl)
		if float(u.get("aura", 0.0)) > 0.0 or float(u.get("haste", 0.0)) > 0.0:
			src.append([tw.L, tw.pos, float(u.rng), float(u.get("aura", 0.0)), float(u.get("haste", 0.0)), key])
	if src.is_empty():
		return
	for key in towers:
		var tw: Dictionary = towers[key]
		var a := 0.0
		var h := 0.0
		for e in src:
			if int(e[0]) == int(tw.L) and int(e[5]) != key and (tw.pos as Vector2).distance_to(e[1]) <= float(e[2]) + 0.01:
				a = maxf(a, float(e[3]))
				h = maxf(h, float(e[4]))
		if a > 0.0 or h > 0.0:
			_aura[key] = Vector2(1.0 + a, 1.0 / (1.0 + h))


## Towers fire at pests in their own yard. Shots go to clients with the snapshot. Every race's towers go
## through the same keys (ltw_races.gd): soak / pulse (everything near), splash, chain, back (bounce), and
## the hit specials in _on_hit.
func _towers_tick(dt: float) -> void:
	if _aura_dirty:
		_auras()
	var by_lane := {}
	for id in creeps:
		var cr: Dictionary = creeps[id]
		if not by_lane.has(cr.L):
			by_lane[cr.L] = []
		by_lane[cr.L].append(cr)
	for key in towers:
		var tw: Dictionary = towers[key]
		tw.cd -= dt
		if tw.cd > 0.0 or is_busy(tw):
			continue
		var list = by_lane.get(tw.L)
		if list == null:
			tw.cd = 0.1
			continue
		var u := _ts(tw.k, tw.lvl)
		if not Races.shoots(u):
			tw.cd = 1.0
			continue
		var boost: Vector2 = _aura.get(key, Vector2.ONE)
		var rng: float = u.rng
		var air_ok: bool = u.air
		var back := int(u.get("back", 0))
		var area: bool = u.get("soak", false) or u.get("pulse", false)
		var best = null
		var bp := 1 << 30
		var near: Array = []
		var p: Vector2 = tw.pos
		for cr in list:
			if cr.air and not (air_ok and not u.get("pulse", false)):
				continue
			if not creeps.has(cr.id):
				continue
			var dx: float = cr.x - p.x
			var dz: float = cr.z - p.y
			if dx * dx + dz * dz > rng * rng:
				continue
			near.append(cr)
			if back > 0 and (cr.b != null or cr.air):
				continue
			var pr: int = cr.prog
			if back > 0 and cr.boss:
				pr += 1000   # trampolines would rather bounce something they can lift
			if pr < bp:
				bp = pr
				best = cr
		if best == null and not (area and not near.is_empty()):
			tw.cd = 0.1
			continue
		var t: int = tw.L / MAX_LANES
		var mul: float = boost.x * (1.0 + PRESSURE_BONUS * pressure[t])
		var dmg: float = float(u.dmg) * mul
		tw.cd = float(u.rate) * boost.y
		var who := _tw_pid(tw)
		if area:
			# Sprinkler (soak: a hit on everything near, drones too) / the races' pulse gadgets (every
			# walking pest near, every 0.25 s: their damage is per second).
			var per: float = dmg if u.get("soak", false) else dmg * float(u.rate)
			var sf: float = float(u.get("slow", 0.0))
			for cr in near:
				if sf > 0.0:
					cr.slow_f = maxf(cr.slow_f, sf) if cr.slow_t > 0.0 else sf
					cr.slow_t = 1.6 if u.get("soak", false) else 0.5
				_on_hit(cr, u, mul, who)
				_hurt(cr, per, who, u.dt)
			if u.get("soak", false) and _shots.size() < 160 and best != null:
				_shots.append(key | (tw.k << 12))
				_shots.append(best.id)
			continue
		if _shots.size() < 160:
			_shots.append(key | (tw.k << 12))
			_shots.append(best.id)
		if int(u.get("chain", 0)) > 1:
			# Bug zapper / jumper cables: the zap jumps on to the nearest pests (within 2.5 m of the last one).
			var hit := [best]
			var last: Dictionary = best
			for j in int(u.chain) - 1:
				var nb = null
				var nd := 6.25
				for cr in list:
					if creeps.has(cr.id) and not hit.has(cr) and (air_ok or not cr.air):
						var dd := Vector2(cr.x - last.x, cr.z - last.z).length_squared()
						if dd < nd:
							nd = dd
							nb = cr
				if nb == null:
					break
				hit.append(nb)
				last = nb
			for cr in hit:
				_on_hit(cr, u, mul, who)
				_hurt(cr, dmg, who, u.dt)
		elif back > 0:
			if best.boss:
				_hurt(best, dmg * 2.0, who, u.dt)
			else:
				for cr in (near if u.get("multi", false) else [best]):
					if creeps.has(cr.id) and not cr.boss and not cr.air and cr.b == null:
						_bounce(cr, back)
						_hurt(cr, dmg, who, u.dt)
		elif u.has("splash") and float(u.splash[0]) > 0.0:
			var sp: Array = u.splash
			for cr in near:
				if cr == best:
					_on_hit(cr, u, mul, who)
					_hurt(cr, dmg, who, u.dt)
				elif cr.air == best.air and Vector2(cr.x - best.x, cr.z - best.z).length() < float(sp[0]):
					_on_hit(cr, u, mul, who)
					_hurt(cr, dmg * float(sp[1]), who, u.dt)
		else:
			_on_hit(best, u, mul, who)
			_hurt(best, dmg, who, u.dt)


## Trampoline: launch a walking pest back up its yard (a few cells further from the patio).
func _bounce(cr: Dictionary, back: int) -> void:
	var L: int = cr.L
	var d: PackedInt32Array = dist[L]
	var ci := _ci_at(L, cr.x, cr.z)
	if ci < 0 or d[ci] < 0:
		return
	for k in back:
		var c := ci % COLS
		var r := ci / COLS
		var nxt := -1
		for dv in [Vector2i(0, -1), Vector2i(1, 0), Vector2i(-1, 0), Vector2i(0, 1)]:
			var nc: int = c + dv.x
			var nr: int = r + dv.y
			if nc < 0 or nc >= COLS or nr < 0 or nr >= ROWS:
				continue
			var ni := nr * COLS + nc
			if d[ni] == d[ci] + 1:
				nxt = ni
				break
		if nxt < 0:
			break
		ci = nxt
	var w := _cell_xz(L, ci)
	cr.b = {"t": 0.0, "fx": cr.x, "fz": cr.z}
	cr.wc = ci
	cr.wx = w.x
	cr.wz = w.y
	cr.exit = false
	cr.prog = d[ci]


# ------------------------------------------------------------------ money and sending

func _unlock_at(k: int) -> float:
	return float(CREEPS[k].at) / _pace


## Send kind k into the enemy yard straight across from yard L (L is on the sender's team).
func _send(s: Dictionary, L: int, k: int) -> String:
	var u: Dictionary = CREEPS[k]
	if _clock < _unlock_at(k):
		return "unlocks at %d:%02d" % [int(_unlock_at(k)) / 60, int(_unlock_at(k)) % 60]
	_stock_init(s)
	if int(s.stock[k]) <= 0:
		return "out of stock (next in %ds)" % ceili((float(u.rs) - float(s.st_t[k])) / _pace)
	if s.gold < u.cost:
		return "need $%d" % u.cost
	var t: int = L / MAX_LANES
	var target: int = (1 - t) * MAX_LANES + L % MAX_LANES
	if slots[target] == null:
		return "nobody lives there"
	s.gold -= u.cost
	s.stock[k] = int(s.stock[k]) - 1
	s.inc += u.inc
	sent_gold[s.pid] = sent_gold.get(s.pid, 0) + u.cost
	for n in u.n:
		_queue(target, k, t, s.pid, _hp_mul())
	var who := ("Bot " + str(s.name)) if s.bot else str(s.name)
	var line := "%s sent %d %s -> %s" % [who, u.n, u.name, _owner_name(target)]
	feed.push_front([t, line])
	if feed.size() > 4:
		feed.resize(4)
	lane_log[target].push_front("%s: %d %s" % [who, u.n, u.name])
	if lane_log[target].size() > 3:
		lane_log[target].resize(3)
	game.fx("poof", _pad_pos(L, k) + Vector3.UP * 0.6, 0.7)
	return ""


## WC3 send stock: each player banks up to `stock` sends of a kind, one more every `rs` s once unlocked.
func _stock_init(s: Dictionary) -> void:
	if s.has("stock"):
		return
	s.stock = []
	s.st_t = []
	for u in CREEPS:
		s.stock.append(int(u.stock))
		s.st_t.append(0.0)


func _stock_tick(dt: float) -> void:
	for s in slots:
		if s == null:
			continue
		_stock_init(s)
		for k in CREEPS.size():
			if int(s.stock[k]) >= int(CREEPS[k].stock) or _clock < _unlock_at(k):
				s.st_t[k] = 0.0
				continue
			s.st_t[k] = float(s.st_t[k]) + dt * _pace
			if float(s.st_t[k]) >= float(CREEPS[k].rs):
				s.st_t[k] = 0.0
				s.stock[k] = int(s.stock[k]) + 1


## Pests get tougher late: +8% a minute after the block party starts; from OVERTIME_AT +15% a minute on top,
## compounding (there's no clock: this is what ends a match between two teams that both hold).
func _hp_mul() -> float:
	return _hp_mul_at(_clock * _pace)


func _hp_mul_at(t: float) -> float:
	var over := clampf(t - PARTY_AT, 0.0, OVERTIME_AT - PARTY_AT)
	var m := 1.0 + 0.08 * over / 60.0
	if t > OVERTIME_AT:
		m *= pow(1.15, (t - OVERTIME_AT) / 60.0)
	return m


func _income_tick(dt: float) -> void:
	_inc_t -= dt
	if _inc_t > 0.0:
		return
	_inc_t = INCOME_T / _pace
	var mul := 1.5 if _party else 1.0
	for s in slots:
		if s != null:
			s.gold += s.inc * mul
	# Economy towers (sunflowers, the snack bar) pay whoever built them.
	for key in towers:
		var tw: Dictionary = towers[key]
		if tw.k >= 4 and not is_busy(tw):
			var g := int(_ts(tw.k, tw.lvl).get("gold", 0))
			if g > 0:
				var o = slots[int(tw.os)] if int(tw.os) >= 0 and int(tw.os) < slots.size() else null
				if o != null:
					o.gold += g


func _waves_tick(dt: float) -> void:
	_wave_t -= dt
	if _wave_t > 0.0:
		return
	_wave_t = (WAVE_T_PARTY if _party else WAVE_T) / _pace
	_wave_n += 1
	var w := _wave_n
	var hpm := (1.0 + 0.12 * w) * _hp_mul()
	var pack: Array = []
	if w % 7 == 0:
		pack = [[3, 2 + w / 14]]
	elif w % 5 == 0:
		pack = [[2, 1 + w / 10]]
	elif w % 3 == 0:
		pack = [[1, 2 + w / 4]]
	else:
		pack = [[0, 3 + w / 2]]
	if w >= 16 and w % 4 == 0:
		pack.append([4, 1])
	# No clock (owner, 2026-12-03): past OVERTIME_AT the waves bring tier-II pests, and tier III later.
	var t := _clock * _pace
	if t >= OVERTIME_AT:
		pack.append([TIER_N + [2, 0, 3][w % 3], 1 + int((t - OVERTIME_AT) / 300.0)])
	if t >= OVERTIME_AT + 300.0 and w % 2 == 0:
		pack.append([2 * TIER_N + [2, 0, 1][w % 3], 1])
	for L in slots.size():
		if slots[L] == null:
			continue
		for pk in pack:
			for n in pk[1]:
				_queue(L, pk[0], 2, 0, hpm if pk[0] != 4 else _hp_mul())
	var names: Array = []
	for pk in pack:
		names.append("%d %s" % [pk[1], CREEPS[pk[0]].name])
	game.announce("NEIGHBORHOOD WAVE %d: %s in every yard" % [w, ", ".join(PackedStringArray(names))])


## HOA board pad k (team t). Returns what happened (for prompts / bots).
func _hoa(s: Dictionary, t: int, k: int) -> String:
	match k:
		0:
			if pressure[t] >= 3:
				return "maxed"
			return _chip(s, t, 0, hoa_price(PRESSURE_COST[pressure[t]], team_size))
		1:
			if flamingos_bought[t] >= FLAMINGO_MAX:
				return "no room on the lawn"
			return _chip(s, t, 1, hoa_price(FLAMINGO_COST, team_size))
		2:
			if _clock < PARTY_AT_UNLOCK / _pace:
				return "unlocks at 3:00"
			return _chip(s, t, 2, hoa_price(PARTY_COST, team_size))
		3:
			var poor = null
			for x in slots:
				if x != null and x != s and x.L / MAX_LANES == t and (poor == null or x.gold < poor.gold):
					poor = x
			if poor == null or s.gold < 1.0:
				return "nobody to help"
			var g := minf(float(GIFT), floorf(s.gold))
			s.gold -= g
			poor.gold += g
			chipped[s.pid] = chipped.get(s.pid, 0) + int(g)
			for q in [s.pid, poor.pid]:
				game.sfx("cash", Vector3.ZERO, 0.8, 1.0, int(q))   # the gift: both hear the till
			game.announce("%s gave $%d to %s" % [pname_of(s.pid), int(g), _owner_name(poor.L)])
	return ""


## HOA prices are for 3-yard teams; bigger teams pay more (the effects scale with yards), smaller less.
static func hoa_price(base: int, ts: int) -> int:
	return maxi(20, int(round(base * maxf(1.0, ts) / 3.0 / 10.0)) * 10)


func _chip(s: Dictionary, t: int, k: int, cost: int) -> String:
	var need: int = cost - hoa_fund[t][k]
	var give := mini(need, mini(CHIP, int(s.gold)))
	if give < 1:
		return "no gold"
	s.gold -= give
	hoa_fund[t][k] += give
	chipped[s.pid] = chipped.get(s.pid, 0) + give
	if k == 2:
		s.inc += maxi(1, give / 25)   # a team send raises the income of whoever paid for it
	if hoa_fund[t][k] < cost:
		return ""
	hoa_fund[t][k] = 0
	match k:
		0:
			pressure[t] += 1
			game.announce("%s: WATER PRESSURE %d! All their towers hit %d%% harder" % [TEAM_NAMES[t], pressure[t], int(PRESSURE_BONUS * 100 * pressure[t])], true)
		1:
			flamingos_bought[t] += 1
			tlives[t] += FLAMINGO_ADD
			max_lives[t] += FLAMINGO_ADD
			game.announce("%s planted %d more flamingos" % [TEAM_NAMES[t], FLAMINGO_ADD], true)
		2:
			var e := 1 - t
			for i in MAX_LANES:
				var L := e * MAX_LANES + i
				if slots[L] == null:
					continue
				for n in 5:
					_queue(L, 0, t, s.pid, _hp_mul() * 1.5)
				for n in 2:
					_queue(L, 1, t, s.pid, _hp_mul() * 1.5)
				if _clock > 360.0 / _pace:
					_queue(L, 2, t, s.pid, _hp_mul())
				lane_log[L].push_front("%s BLOCK PARTY" % TEAM_NAMES[t])
			feed.push_front([t, "%s threw a BLOCK PARTY: pests in every %s yard!" % [TEAM_NAMES[t], TEAM_NAMES[e]]])
			game.announce("%s threw a BLOCK PARTY! Pests in every %s yard" % [TEAM_NAMES[t], TEAM_NAMES[e]], true)
	return ""


# ------------------------------------------------------------------ players' buttons
## Building, sending and the HOA board are the cursor and the command card (_srv_req). The kid can still
## slap pests ({slap}, right click). Grab / use are masked for people: clicking the lawn shouldn't make
## your kid grab the air.

func _interact_tick(dt: float) -> void:
	for p in players():
		var pid: int = p.peer_id
		if pid > 0 and not Net.is_bot(pid):
			p.button_mask = ~(2 | 8)
		var b: int = game.inputs.get(pid, {}).get("b", 0)
		var prev: int = _prev_b.get(pid, 0)
		var pressed := b & ~prev
		_prev_b[pid] = b
		_slap_cd[pid] = float(_slap_cd.get(pid, 0.0)) - dt
		if p.knocked > 0.0:
			continue
		if (pressed & 4) and p.grab_target == null and _slap_cd[pid] <= 0.0:
			_slap_cd[pid] = 0.45
			_slap_creeps(p)


func _slap_creeps(p) -> void:
	var t: int = teams.get(p.peer_id, -1)
	var at: Vector3 = p.global_position + p.aim_flat * 0.8
	for id in creeps.keys():
		var cr = creeps.get(id)
		if cr == null or cr.L / MAX_LANES != t or cr.y > 1.6:
			continue
		if Vector2(cr.x - at.x, cr.z - at.z).length() < 1.0:
			_hurt(cr, 12.0, p.peer_id)


# ------------------------------------------------------------------ bots

## Serpentine maze for a bot yard: walls on rows 14, 11, 8, 5, 2 with the gap switching sides.
## The classic WC3 LTW maze: a wall on every other row (13, 11 ... 1), open at alternate ends, so pests walk
## a one-square corridor across the yard seven times. Walls go up one at a time from the house end; the
## middle square is a grill (it covers the corridors on both sides), a sprinkler slows the turn by the gap,
## two walls get a trampoline.
## Plan items are [col, row, role] (role_kind() maps a role to the yard owner's race: 0 wall, 1 slow by the
## gap, 2 damage in the middle, 3 special, 4 the far end: the backyard race's grill, the others' anti-air).
func _plan() -> Array:
	var out: Array = []
	var walls := [13, 11, 9, 7, 5, 3, 1]
	for wi in walls.size():
		var r: int = walls[wi]
		var gap := 0 if wi % 2 == 0 else COLS - 1
		for c in [3, 2, 4, 1, 5, 0, 6]:
			if c == gap:
				continue
			var k := 0
			if c == 3:
				k = 2
			elif absi(c - gap) == 1:
				k = 1
			elif absi(c - gap) == 5:
				k = 4
			elif c == 4 and (wi == 2 or wi == 4):
				k = 3
			out.append([c, r, k])
	return out


func _bots_tick(dt: float) -> void:
	for s in slots:
		if s != null and ((s.bot and _bots_on) or (s.pid == 1 and _autopilot) or Net.is_bot(s.pid)):   # (--bot clients too)
			_bot(s, dt)


func _bot(s: Dictionary, dt: float) -> void:
	var p = game.players_by_peer.get(s.pid)
	if p == null or not is_instance_valid(p):
		return
	var br: Dictionary = s.brain
	if br.is_empty():
		br.merge({"think": randf_range(0.5, 2.0), "act": {}, "goal": Vector3(_lane_x(s.L), 0, PATIO_Z + 1.0), "pb": 0, "leak_t": -99.0, "stuck": 0.0})
	br.think -= dt
	if br.think <= 0.0:
		br.think = randf_range(1.0, 2.2) / sqrt(_pace)
		_bot_plan(s, br)
	var act: Dictionary = br.act
	if act.get("type", "") == "build":
		var L: int = act.L
		var ci: int = act.ci
		var cp := _cell_pos(L, ci)
		act.t = float(act.get("t", 0.0)) + dt
		if _near2(p.global_position, cp, 3.2) or act.t > 8.0 / sqrt(_pace):
			if grid[L][ci] == 0:
				_build(s, L, ci, act.k)
			elif towers.has(L * N + ci) and act.get("up", false):
				_upgrade(s, L * N + ci, int(act.get("b", 0)))
			br.act = {}
		else:
			br.goal = _walk_next(L, p.global_position, ci)
	var pos: Vector3 = p.global_position
	var to := Vector3(br.goal.x - pos.x, 0, br.goal.z - pos.z)
	var m := Vector2.ZERO
	if to.length() > 0.4:
		m = Vector2(to.x, to.z).normalized() * 0.85
	var b := 0
	var hv := Vector2(p.linear_velocity.x, p.linear_velocity.z).length()
	if m.length() > 0.3 and hv < 0.4 and p.knocked <= 0.0:
		br.stuck += dt
	else:
		br.stuck = maxf(0.0, br.stuck - dt)
	if br.stuck > 1.0:
		br.stuck = 0.0
		if (int(br.pb) & 1) == 0:
			b |= 1
		m = Vector2(-m.y, m.x)
	# Slap a pest that walks right past.
	if randf() < 0.05:
		for id in creeps:
			var cr: Dictionary = creeps[id]
			if cr.L / MAX_LANES == teams.get(s.pid, -1) and not cr.air and Vector2(cr.x - pos.x, cr.z - pos.z).length() < 1.4:
				if (int(br.pb) & 4) == 0:
					b |= 4
				m = Vector2(cr.x - pos.x, cr.z - pos.z).normalized() * 0.3
				break
	br.pb = b
	var aim: Vector3 = Vector3(m.x, 0, m.y).normalized() if m.length() > 0.1 else p.facing
	game.inputs[s.pid] = {"m": m, "r": m, "a": aim, "b": b}


func _bot_plan(s: Dictionary, br: Dictionary) -> void:
	if not br.act.is_empty():
		return
	var L: int = s.L
	var t: int = L / MAX_LANES
	var leaking: bool = _clock - float(br.leak_t) < 20.0 / _pace
	var spent_b: float = float(s.get("spent_b", 0.0))
	var spent_s: float = float(sent_gold.get(s.pid, 0))
	var share := 0.15 if leaking else (0.5 if towers_in(L) >= 16 else 0.35)
	var opening := towers_in(L) < 6
	# Team buys when rich.
	if s.gold > 260 and randf() < 0.35:
		var k: int = [0, 2, 1][randi() % 3]
		if k == 1 and tlives[t] > max_lives[t] * 0.6:
			k = 0
		if _hoa(s, t, k) == "":
			return
	if tlives[t] < max_lives[t] * 0.35 and s.gold > 60 and flamingos_bought[t] < FLAMINGO_MAX and randf() < 0.3:
		_hoa(s, t, 1)
	# Send?
	var rich: bool = s.gold > 250.0 and not leaking
	if (not opening and spent_s < (spent_s + spent_b) * share + 1.0) or rich:
		_stock_init(s)
		# The top two open send tiers (late, tier I just clogs the gate); often save for the newest one.
		var top := 0
		for ti in TIERS:
			if _clock >= _unlock_at(ti * TIER_N):
				top = ti
		var lo := top - 1 if randf() < 0.45 else top
		# Send what the yard across is weak against (its towers' damage types vs the pest's armour; WC3).
		var vs := _defence_vs(L)
		for n in (3 if rich else 1):
			var best := -1
			var bw := 0.0
			for k in CREEPS.size():
				if k / TIER_N >= lo and _clock >= _unlock_at(k) and CREEPS[k].cost <= s.gold * 0.8 and int(s.stock[k]) > 0:
					var m: float = vs.get(str(CREEPS[k].arm), 1.0)
					var w: float = (1.0 + CREEPS[k].cost / 30.0) / maxf(0.4, m * m) * randf_range(0.7, 1.3)
					if w > bw:
						bw = w
						best = k
			if best < 0:
				break
			if _send(s, L, best) == "":
				br.goal = _pad_pos(L, best) + Vector3(0, 0, 0.3)
		return
	# Build the next maze piece (or upgrade).
	var plan: Array = s.plan
	var race := int(s.get("race", 0))
	for item in plan:
		var ci: int = item[1] * COLS + item[0]
		if grid[L][ci] != 0:
			continue
		var bk0 := role_kind(race, item[2])
		var cost: int = TOWERS[bk0].cost[0]
		if s.gold < cost:
			return
		if _build_problem(L, ci) != "":
			continue
		s.spent_b = spent_b + cost
		br.act = {"type": "build", "L": L, "ci": ci, "k": bk0, "t": 0.0}
		return
	var cand = null
	for key in towers:
		var tw: Dictionary = towers[key]
		if tw.L != L or tw.lvl >= 3 or is_busy(tw):
			continue
		var tsl := slot_of(tw.k)
		var trc := race_of_kind(tw.k)
		var pri: float = tw.lvl * 10.0 - (6.0 if tsl == 2 or (trc > 0 and tsl == 1) else (3.0 if (trc == 0 and tsl == 1) or (trc > 0 and tsl == 3) else 0.0))
		if cand == null or pri < cand[0]:
			cand = [pri, key]
	if cand != null:
		var tw: Dictionary = towers[cand[1]]
		var cost: int = TOWERS[tw.k].cost[tw.lvl]
		if s.gold >= cost:
			s.spent_b = spent_b + cost
			br.act = {"type": "build", "L": L, "ci": tw.ci, "k": tw.k, "up": true, "t": 0.0}
		return
	# Everything in the yard is level 3: research what we have most of, then branch (a favourite per tower).
	_res_init(s)
	if not br.has("fav"):
		br.fav = []
		for k in TOWERS.size():
			br.fav.append(randi() % 2)
	var n3 := []
	n3.resize(TOWERS.size())
	n3.fill(0)
	for key in towers:
		if towers[key].L == L and towers[key].lvl == 3:
			n3[towers[key].k] += 1
	var bk := -1
	for k in TOWERS.size():
		if n3[k] > 0 and int(s.res[k]) == 0 and race_of_kind(k) == race and (bk < 0 or n3[k] > n3[bk]):
			bk = k
	if bk >= 0:
		if int(s.res.count(1)) == 0 and s.gold >= RESEARCH_COST[bk]:
			_research(s, bk)
			s.spent_b = spent_b + RESEARCH_COST[bk]
		return
	for key in towers:
		var tw: Dictionary = towers[key]
		if tw.L == L and tw.lvl == 3 and int(s.res[tw.k]) == 2 and not is_busy(tw):
			var b: int = br.fav[tw.k]
			if s.gold >= BRANCH[tw.k][b].cost:
				s.spent_b = spent_b + BRANCH[tw.k][b].cost
				br.act = {"type": "build", "L": L, "ci": tw.ci, "k": tw.k, "up": true, "b": b, "t": 0.0}
			return


## What the towers of the yard a send from yard `from` lands in do to each armour (damage-weighted MULT).
func _defence_vs(from: int) -> Dictionary:
	var to := (from + MAX_LANES) % (2 * MAX_LANES)
	var by_dt := {}
	var tot := 0.0
	for key in towers:
		var tw: Dictionary = towers[key]
		if tw.L != to:
			continue
		var u := _ts(tw.k, tw.lvl)
		var dps: float = float(u.dmg) / maxf(0.2, float(u.rate))
		by_dt[u.dt] = float(by_dt.get(u.dt, 0.0)) + dps
		tot += dps
	if tot <= 0.0:
		return {}
	var out := {}
	for arm in ["plain", "ceramic", "fur", "metal"]:
		var m := 0.0
		for dt in by_dt:
			m += float(by_dt[dt]) / tot * float(MULT[dt][arm])
		out[arm] = m
	return out


func towers_in(L: int) -> int:
	var n := 0
	for key in towers:
		if towers[key].L == L:
			n += 1
	return n


## Where a bot body should walk next to reach a cell next to `goal` (4-way over free cells; the patio is row ROWS).
func _walk_next(L: int, pos: Vector3, goal: int) -> Vector3:
	var g: PackedByteArray = grid[L]
	var W := COLS * (ROWS + 1)
	var d := PackedInt32Array()
	d.resize(W)
	d.fill(-1)
	var q := PackedInt32Array()
	var gc := goal % COLS
	var gr := goal / COLS
	for dv in [Vector2i(0, 1), Vector2i(0, -1), Vector2i(1, 0), Vector2i(-1, 0)]:
		var nc: int = gc + dv.x
		var nr: int = gr + dv.y
		if nc < 0 or nc >= COLS or nr < 0 or nr > ROWS:
			continue
		var ni := nr * COLS + nc
		if nr == ROWS or g[ni] == 0:
			d[ni] = 0
			q.append(ni)
	var h := 0
	while h < q.size():
		var ci := q[h]
		h += 1
		var c := ci % COLS
		var r := ci / COLS
		for dv in [Vector2i(0, 1), Vector2i(0, -1), Vector2i(1, 0), Vector2i(-1, 0)]:
			var nc: int = c + dv.x
			var nr: int = r + dv.y
			if nc < 0 or nc >= COLS or nr < 0 or nr > ROWS:
				continue
			var ni := nr * COLS + nc
			if d[ni] < 0 and (nr == ROWS or g[ni] == 0):
				d[ni] = d[ci] + 1
				q.append(ni)
	var mc := clampi(int(floor((pos.x - _lane_x(L)) / CELL + 3.5)), 0, COLS - 1)
	var mr := clampi(int(floor((pos.z - GRID_TOP) / CELL)), 0, ROWS)
	var me := mr * COLS + mc
	var cell_pt := func(ci: int) -> Vector3:
		var cc := ci % COLS
		var rr := ci / COLS
		return Vector3(_lane_x(L) + (cc - 3) * CELL, 0, GRID_TOP + (rr + 0.5) * CELL if rr < ROWS else GRID_BOT + 1.0)
	if d[me] <= 0:
		return cell_pt.call(me) if d[me] == 0 else Vector3(_lane_x(L), 0, GRID_BOT + 1.5)
	var best := me
	for dv in [Vector2i(0, 1), Vector2i(0, -1), Vector2i(1, 0), Vector2i(-1, 0)]:
		var nc: int = mc + dv.x
		var nr: int = mr + dv.y
		if nc < 0 or nc >= COLS or nr < 0 or nr > ROWS:
			continue
		var ni := nr * COLS + nc
		if d[ni] >= 0 and d[ni] < d[best]:
			best = ni
	return cell_pt.call(best)


# ------------------------------------------------------------------ the server loop

func server_tick(dt: float) -> void:
	var t0 := Time.get_ticks_usec()
	_server_tick(dt)
	if Net.lab == "tltw_6v6":
		var us := Time.get_ticks_usec() - t0
		lab_m["_us"] = int(lab_m.get("_us", 0)) + us
		lab_m["max_ms"] = maxf(float(lab_m.get("max_ms", 0.0)), us / 1000.0)


func _server_tick(dt: float) -> void:
	_clock += dt
	if Net.lab.begins_with("tltw"):
		_lab_tick(dt)
	if _winner < 0 and time_left > 0.0:   # (a forced end counting down; there's no match clock)
		time_left = maxf(0.0, time_left - dt)
	_slots_tick()
	if _shot_at.size() == 2 and _clock > 2.0:   # --tltw-at=dx,z (screenshots): put the host there once
		var hp = game.players_by_peer.get(1)
		var hs = _slot_of(1)
		if hp != null and hs != null:
			respawn(hp, Vector3(_lane_x(hs.L) + _shot_at[0], 1.0, _shot_at[1]))
		_shot_at = []
	if _picking:
		_pick_tick(dt)
		_clock -= dt   # (the clock waits for the pick)
		_cs_t -= dt
		if _cs_t <= 0.0:
			_cs_t = 0.25
			_cs = _client_state()
			if not Net.dedicated:
				_state_sounds()
			_send_state()
		return
	if not _party and _clock >= PARTY_AT / _pace:
		_party = true
		_wave_t = minf(_wave_t, 3.0)
		_banner = "BLOCK PARTY! Waves every 25 s, pests get tougher every minute, income x1.5"
		_banner_t = 6.0
		game.announce(_banner, true)
	if not _quiet:
		_bots_tick(dt)
		_waves_tick(dt)
	_interact_tick(dt)
	_income_tick(dt)
	_stock_tick(dt)
	_research_tick(dt)
	_work_tick(dt)
	_creeps_tick(dt)
	_towers_tick(dt)
	peak_creeps = maxi(peak_creeps, creeps.size())
	_banner_t -= dt
	if _winner < 0 and (tlives[0] <= 0 or tlives[1] <= 0):
		if tlives[0] <= 0 and tlives[1] <= 0:
			_winner = _tiebreak()   # both out on the same tick
		else:
			_winner = 0 if tlives[1] <= 0 else 1
		if _winner >= 0:
			game.announce("%s is out of flamingos! %s WINS" % [TEAM_NAMES[1 - _winner], TEAM_NAMES[_winner]], true)
		else:
			_winner = 2   # a true draw
	_snap_t -= dt
	if _snap_t <= 0.0:
		_snap_t = SNAP_T
		_send_creeps()
	_net_clk += dt
	_cs_t -= dt
	if _cs_t <= 0.0:
		_cs_t = 0.25
		_cs = _client_state()
		if not Net.dedicated:
			_state_sounds()
		_send_state()


func is_over() -> bool:
	if Net.lab.begins_with("tltw") and not _lab_done:
		return false
	return _winner >= 0 or time_left == 0.0   # (time_left only reaches 0 on a forced end)


## 10 bytes a pest: u16 id, u8 kind | sender team << 4, u8 hp, s16 x, s16 z (1/20 m), u8 height, u8 flags.
## Chunks stay under STATE_MAX bytes with the shots (140 pests a chunk was 1.4 KB + up to 640 B of shots).
func _send_creeps() -> void:
	var ids := creeps.keys()
	var chunks: Array = []
	var i := 0
	while i < ids.size() or chunks.is_empty():
		var room := STATE_MAX - 100 - (_shots.size() * 4 if chunks.is_empty() else 0)   # (the first chunk carries the shots)
		var n := mini(maxi(30, room / 10), ids.size() - i)
		var data := PackedByteArray()
		data.resize(n * 10)
		for j in n:
			var cr: Dictionary = creeps[ids[i + j]]
			var o := j * 10
			data.encode_u16(o, cr.id)
			data.encode_u8(o + 2, cr.k | (cr.st << 4))
			data.encode_u8(o + 3, clampi(int(cr.hp / cr.mx * 255.0), 1, 255))
			data.encode_s16(o + 4, int(round(cr.x * 20.0)))
			data.encode_s16(o + 6, int(round(cr.z * 20.0)))
			data.encode_u8(o + 8, clampi(int(cr.y * 20.0), 0, 255))
			data.encode_u8(o + 9, 1 if cr.slow_t > 0.0 else 0)
		chunks.append(data)
		i += n
		if n == 0:
			break
	var peers := multiplayer.get_peers()
	for c in chunks.size():
		var shots := _shots if c == 0 else PackedInt32Array()
		_nb([chunks[c], shots])
		if Net.lab in ["tltw_net", "tltw_6v6"]:
			lab_m["snap_max"] = maxi(int(lab_m.get("snap_max", 0)), var_to_bytes([chunks[c], shots]).size())
		for pid in Net.audience():   # (spectators too)
			if pid != 1 and peers.has(pid):
				rpc_id(pid, "_c_creeps", chunks[c], shots)
		if not Net.dedicated:
			_c_creeps(chunks[c], shots)
	if not _dead.is_empty():
		_nb([_dead])
		for pid in Net.audience():   # (spectators too)
			if pid != 1 and peers.has(pid):
				rpc_id(pid, "_c_dead", _dead)
		if not Net.dedicated:
			_c_dead(_dead)
	_shots = PackedInt32Array()
	_dead = PackedInt32Array()


# ------------------------------------------------------------------ client: pests, shots, HUD bits

var _gone := {}         # id -> when it died (late snapshots must not bring it back)
var _cv := {}           # id -> {"n", "body", "bar", "pos", "vel", "at", "k", "seen"}
var _fx_budget := 0
var _now := 0.0


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_creeps(data: PackedByteArray, shots: PackedInt32Array) -> void:
	_now = Time.get_ticks_msec() / 1000.0
	for j in data.size() / 10:
		var o := j * 10
		var id := data.decode_u16(o)
		var kk := data.decode_u8(o + 2)
		var hp := data.decode_u8(o + 3)
		var pos := Vector3(data.decode_s16(o + 4) / 20.0, data.decode_u8(o + 8) / 20.0, data.decode_s16(o + 6) / 20.0)
		if _gone.has(id) and _now - float(_gone[id]) < 1.0:
			continue
		var v = _cv.get(id)
		if v == null:
			if _snd_ready and not Net.dedicated and CREEPS[kk & 15].get("boss", false):
				Sfx.boss(pos, _in_my_yard(pos), "whistle")   # the HOA board walks in
			v = _make_creep(kk & 15, kk >> 4)
			v.n.position = pos
			v.pos = pos
			v.vel = Vector3.ZERO
			_cv[id] = v
		else:
			var dv: Vector3 = pos - v.pos
			v.vel = dv / SNAP_T if dv.length() < 2.0 else Vector3.ZERO
			if dv.length() >= 2.0:
				v.n.position = pos
			v.pos = pos
		v.at = _now
		v.hp = hp
		var bar: MeshInstance3D = v.bar
		bar.visible = hp < 250
		bar.scale.x = maxf(0.05, hp / 255.0)
		bar.position.x = -(1.0 - bar.scale.x) * 0.3
	for j in shots.size() / 2:
		var key := shots[j * 2] & 0xFFF
		var k := shots[j * 2] >> 12
		var tgt = _cv.get(shots[j * 2 + 1])
		if tgt == null:
			continue
		var L := key / N
		var from := _cell_pos(L, key % N, 1.0)
		_stream(from, tgt.n.position + Vector3.UP * 0.35, k)
		if not Net.dedicated and k > 0 and k < TOWERS.size():
			var tw = _occ.get(key)
			var u := _ts(k, int(tw[3]) if tw != null else 1)
			Sfx.fire(from, u)
			Sfx.hit(tgt.n.position + Vector3.UP * 0.35, u)   # (a stream: lands at once)
	_snd_ready = true


@rpc("authority", "call_remote", "reliable")
func _c_dead(ids: PackedInt32Array) -> void:
	for x in ids:
		var id := x & 0xFFFF
		_gone[id] = Time.get_ticks_msec() / 1000.0
		var v = _cv.get(id)
		if v == null:
			continue
		_cv.erase(id)
		if not Net.dedicated:
			var at: Vector3 = v.n.position + Vector3.UP * 0.3
			if not x >> 16:   # (a leak's alarm comes from the server, to the yard's owner)
				Sfx.pest_died(at, _in_my_yard(at))
		if _fx_budget < 8 and not Net.dedicated:
			_fx_budget += 1
			Fx.spawn(self, "boom" if x >> 16 else "poof", v.n.position + Vector3.UP * 0.3, 0.5 if x >> 16 == 0 else 0.7)
		v.n.queue_free()


const Sfx = preload("res://scripts/modes/ltw_sfx.gd")
var _snd_ready := false   # (the first pest packet after joining doesn't honk for trucks already walking)
var _snd := {}            # last state seen: payout clock, wave, team flamingos, research


## Is this point in our own yard? (client)
func _in_my_yard(at: Vector3) -> bool:
	var m := _mine()
	return not m.is_empty() and absf(at.x - _lane_x(int(m[3]))) < PITCH * 0.5


## Client: payouts, research done, a new wave, our team losing flamingos (from the state packets).
func _state_sounds() -> void:
	var m := _mine()
	if m.is_empty() or _cs.is_empty():
		_snd.clear()
		return
	var t := int(m[3]) / MAX_LANES
	var now := {"inc": int(_cs.get("inc_t", 0)), "wave": int(_cs.get("wave_n", 0)), "fl": int(_cs.team[t][0]) if t < _cs.team.size() else 0,
		"res": (m[6] as Array).duplicate()}
	if not _snd.is_empty() and not _picking:
		if now.inc > int(_snd.inc) + 2:
			Sfx.income()
		if now.wave > int(_snd.wave):
			Audio.ui("ltw_wave", 0.8)
		if now.fl < int(_snd.fl):
			Audio.ui("ltw_flamingo", 0.8)
		var r0: Array = _snd.res
		if r0.size() == (now.res as Array).size():
			for j in r0.size():
				if int(r0[j]) == 1 and int(now.res[j]) == 2:
					Sfx.research_done()
	_snd = now


func _stream(a: Vector3, b: Vector3, k: int) -> void:
	if _stream_pool.is_empty():
		return
	var e: Array = _stream_pool[_stream_i]
	_stream_i = (_stream_i + 1) % _stream_pool.size()
	var mi: MeshInstance3D = e[0]
	var d := b - a
	if d.length() < 0.1:
		return
	mi.material_override = Build.mat([Color(0.6, 0.85, 1.0, 0.8), Color(0.75, 0.92, 1.0, 0.6), Color(1.0, 0.5, 0.1, 0.9), Color(0.3, 0.6, 1.0, 0.6)][k] if k < 4 else Races.dt_color(str(TOWERS[k].dt)))
	mi.position = (a + b) * 0.5
	var up := d.normalized()
	var side := up.cross(Vector3.UP if absf(up.y) < 0.95 else Vector3.RIGHT).normalized()
	var w := 1.0 + (k * 0.6 if k < 4 else (1.0 if TOWERS[k].has("splash") else 0.3))
	mi.basis = Basis(side * w, up * d.length(), side.cross(up) * w)
	mi.visible = true
	e[1] = 0.14


func _make_creep(k: int, st: int) -> Dictionary:
	var root := Node3D.new()
	add_child(root)
	var body := Node3D.new()
	root.add_child(body)
	var tc: Color = TEAM_COLORS[st] if st < 2 else NEUTRAL
	var h := 0.8
	var u: Dictionary = CREEPS[k]
	match vis_of(k):
		0:   # garden gnome
			_p(body, "cyl", Vector3(0.2, 0.38, 0.12), Vector3(0, 0.19, 0), tc)
			_p(body, "sphere", Vector3(0.11, 0, 0), Vector3(0, 0.47, 0), Color(1, 0.8, 0.65))
			_p(body, "sphere", Vector3(0.1, 0, 0), Vector3(0, 0.41, -0.07), WHITE)
			_p(body, "cyl", Vector3(0.13, 0.32, 0.0), Vector3(0, 0.68, 0), Color(0.95, 0.15, 0.1))
			h = 0.85
		1:   # raccoon
			_p(body, "box", Vector3(0.28, 0.24, 0.5), Vector3(0, 0.2, 0), Color(0.45, 0.45, 0.48))
			_p(body, "sphere", Vector3(0.14, 0, 0), Vector3(0, 0.3, -0.3), Color(0.5, 0.5, 0.52))
			_p(body, "box", Vector3(0.27, 0.06, 0.06), Vector3(0, 0.33, -0.41), BLACK)
			_p(body, "box", Vector3(0.3, 0.05, 0.08), Vector3(0, 0.25, -0.2), tc)
			_p(body, "cyl", Vector3(0.06, 0.42, 0.06), Vector3(0, 0.33, 0.35), Color(0.3, 0.3, 0.32), Vector3(55, 0, 0))
			h = 0.55
		2:   # riding mower
			var m := Build.model(body, "car/tractor", Vector3.ZERO, Vector3(0, 0.95, 0), 180.0)
			if m == null:
				_p(body, "box", Vector3(0.7, 0.4, 1.0), Vector3(0, 0.3, 0), Color(0.2, 0.6, 0.25))
			_p(body, "box", Vector3(0.75, 0.08, 0.3), Vector3(0, 0.12, -0.55), Color(0.3, 0.3, 0.3))
			_p(body, "cyl", Vector3(0.02, 0.9, 0.02), Vector3(0.3, 1.0, 0.35), WOOD)
			_p(body, "box", Vector3(0.3, 0.2, 0.02), Vector3(0.45, 1.35, 0.35), tc)
			h = 1.5
		3:   # delivery drone
			_p(body, "box", Vector3(0.45, 0.1, 0.45), Vector3(0, 0.0, 0), Color(0.85, 0.85, 0.88))
			for sx in [-1.0, 1.0]:
				for sz in [-1.0, 1.0]:
					_p(body, "cyl", Vector3(0.15, 0.02, 0.15), Vector3(sx * 0.28, 0.08, sz * 0.28), Color(0.15, 0.15, 0.15))
			_p(body, "box", Vector3(0.28, 0.22, 0.28), Vector3(0, -0.2, 0), Color(0.72, 0.55, 0.35))
			_p(body, "sphere", Vector3(0.06, 0, 0), Vector3(0, 0.06, -0.24), tc)
			h = 0.4
		_:   # HOA president
			var c := Build.model(body, "characters/character-female-c", Vector3.ZERO, Vector3(0, 1.75, 0), 180.0)
			if c != null:
				Models.play(c, "walk")
			else:
				_p(body, "box", Vector3(0.5, 1.6, 0.3), Vector3(0, 0.8, 0), Color(0.3, 0.3, 0.5))
			_p(body, "box", Vector3(0.24, 0.32, 0.03), Vector3(0.32, 1.0, -0.22), Color(0.6, 0.45, 0.3))
			_p(body, "box", Vector3(0.6, 0.12, 0.33), Vector3(0, 1.2, 0), tc)
			h = 2.0
	# Tier II / III: the tier-I model, recoloured (col), crowned, scaled up (sc).
	if u.has("col") and body.get_child_count() > 0:
		var b0 = body.get_child(0)
		if b0 is MeshInstance3D:
			(b0 as MeshInstance3D).material_override = Build.mat(u.col)
	if u.get("crown", false):
		_p(body, "cyl", Vector3(0.15, 0.1, 0.17), Vector3(0, 0.56, 0), Color(1.0, 0.82, 0.2))
	var sc: float = [1.35, 1.4, 1.1, 1.6, 1.1][vis_of(k)] * float(u.get("sc", 1.0))
	body.scale = Vector3.ONE * sc
	h *= sc
	var bar := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = Vector3(0.6, 0.06, 0.06)
	bar.mesh = bm
	bar.material_override = Build.mat(Color(0.3, 1.0, 0.3))
	bar.position = Vector3(0, h + 0.15, 0)
	root.add_child(bar)
	return {"n": root, "body": body, "bar": bar, "k": k, "pos": Vector3.ZERO, "vel": Vector3.ZERO, "at": 0.0, "hp": 255}


func _p(parent: Node3D, shape: String, s: Vector3, pos: Vector3, c: Color, rot := Vector3.ZERO) -> void:
	var mi := MeshInstance3D.new()
	match shape:
		"box":
			var bm := BoxMesh.new()
			bm.size = s
			mi.mesh = bm
		"sphere":
			var sm := SphereMesh.new()
			sm.radius = s.x
			sm.height = s.x * 2.0
			sm.radial_segments = 10
			sm.rings = 6
			mi.mesh = sm
		_:
			var cm := CylinderMesh.new()
			cm.bottom_radius = s.x
			cm.top_radius = s.z
			cm.height = s.y
			cm.radial_segments = 10
			mi.mesh = cm
	mi.material_override = Build.mat(c)
	mi.position = pos
	mi.rotation_degrees = rot
	parent.add_child(mi)


func _process(dt: float) -> void:
	if Net.dedicated or game == null:
		return
	_fx_budget = 0
	var now := Time.get_ticks_msec() / 1000.0
	if _gone.size() > 400:
		for gid in _gone.keys():
			if now - float(_gone[gid]) > 1.0:
				_gone.erase(gid)
	var t_mov := 1.0 - exp(-dt * 14.0)
	for id in _cv.keys():
		var v: Dictionary = _cv[id]
		var root: Node3D = v.n
		if now - float(v.at) > 1.5:
			root.queue_free()
			_cv.erase(id)
			continue
		var age := minf(now - float(v.at), 0.16)
		var want: Vector3 = v.pos + v.vel * age
		var old := root.position
		root.position = old.lerp(want, t_mov)
		var mv := Vector3(v.vel.x, 0, v.vel.z)
		if mv.length() > 0.2:
			var body: Node3D = v.body
			body.rotation.y = lerp_angle(body.rotation.y, atan2(-mv.x, -mv.z), t_mov)
		if v.k == 3:
			v.body.position.y = sin(now * 5.0 + id) * 0.06
	for e in _stream_pool:
		if e[1] > 0.0:
			e[1] -= dt
			if e[1] <= 0.0:
				e[0].visible = false
	_client_tick(dt)


var _occ_t := 0.0
var _occ := {}          # L * N + ci -> [L, ci, k, lvl, owner yard]


func _client_tick(dt: float) -> void:
	_occ_t -= dt
	if _occ_t <= 0.0:
		_occ_t = 0.25
		_occ.clear()
		for e in game.entities.values():
			if is_instance_valid(e) and e.get("data") is Dictionary and e.data.has("tw"):
				var tw: Array = e.data["tw"]
				_occ[int(tw[0]) * N + int(tw[1])] = tw
		for key in _busy_seen.keys():
			if not _occ.has(key) or _busy(key) != int(_busy_seen[key][2]):
				_busy_seen.erase(key)
		for key in _occ:
			var b := _busy(key)
			if b != 0 and not _busy_seen.has(key):
				_busy_seen[key] = [Time.get_ticks_msec(), BUILD_T if b == 1 else float(UP_T[mini(int(_occ[key][3]) + 1, 4)]), b]
		if not _many.is_empty():
			_many = _many.filter(func(k2): return _occ.has(k2))
			if _many.size() <= 1:
				_many.clear()
		_refresh_world_bits()
	var me = game.players_by_peer.get(Net.my_id())
	_shot_tick()
	_ui_tick(dt, me)


## Client: a tower's construction state from its prop (0 idle, 1 building, 2 upgrading).
func _busy(key: int) -> int:
	var tw: Array = _occ.get(key, [])
	return int(tw[5]) if tw.size() > 5 else 0


## Client: seconds of work left on the tower at key (0 = idle; counted from when its scaffold showed up).
func work_left(key: int) -> float:
	if not _busy_seen.has(key):
		return 0.0
	var w: Array = _busy_seen[key]
	return maxf(0.0, float(w[1]) - (Time.get_ticks_msec() - int(w[0])) / 1000.0 * _pace)


func _client_can_build(key: int) -> bool:
	if _occ.has(key):
		return false
	var L := key / N
	var lanes: Dictionary = _cs.get("lanes", {})
	if not lanes.has(L):
		return false
	var g := PackedByteArray()
	g.resize(N)
	for k2 in _occ:
		if k2 / N == L:
			g[k2 % N] = 1
	return _entry_open(_flow(g, key % N))


func _refresh_world_bits() -> void:
	if _cs.is_empty():
		return
	var lanes: Dictionary = _cs.get("lanes", {})
	for L in _signs.size():
		var sg: Label3D = _signs[L]
		if lanes.has(L):
			sg.text = "%s'S YARD" % str(lanes[L][0]).to_upper()
		else:
			sg.text = "SOLD\n(nobody home)"
	var tm: Array = _cs.get("team", [])
	for t in mini(2, tm.size()):
		var lv: int = tm[t][0]
		for k in _flamingos[t].size():
			_flamingos[t][k].visible = k < lv
		if t < _lives_lbl.size():
			_lives_lbl[t].text = "%s FLAMINGOS: %d" % [TEAM_NAMES[t], lv]


# ------------------------------------------------------------------ on-screen UI (clients)
# The shared Line Tower Wars HUD (scripts/ui/ltw_hud.gd) draws everything and runs the RTS cursor:
# here we say what to show (from the 4 Hz client state _cs, the towers we can see and the pests we draw),
# draw the tower ghost it asks for, answer its hover questions and turn its picks into requests
# (_s_req: build kind at a square / upgrade / sell a square / send a pest / chip in) the server checks.

const LtwHud = preload("res://scripts/ui/ltw_hud.gd")

var _ui = null                  # LtwHud
var _rcard = null               # the race pick card (scripts/ui/ltw_race_card.gd)
var _ui_t := 0.0
var _cur_view := -1             # client: the controller's card cursor (for the portrait)
var _tier := 0                  # client: the send tier tab the bottom row shows
var _tier_seen := {0: true}     # client: tiers looked at since they opened (a new one's tab glows)
var _sel := -1                  # client: the selected tower (L * N + ci), -1 = none
var _many: Array = []           # client: a group selection (drag box / select all): keys of one yard, kind and level, _sel first
var _grp_mm: MultiMeshInstance3D = null
var _busy_seen := {}            # client: key -> [local msec the work showed up, seconds it takes]
var _page := 0                  # client: the card's bottom row: 0 = sends, 1 = the HOA board
var _tpage := 0                 # client: the card's top row: 0 = build, 1 = the RESEARCH page
var _ghosts := {}               # client: kind -> ghost model
var _gmat: StandardMaterial3D = null
var _ring: MeshInstance3D = null


func _build_ui() -> void:
	_ui = LtwHud.new()
	_ui.game = game
	_ui.map_src = _map_data
	_ui.ghost_src = _ui_ghost
	_ui.hover_src = _ui_hover
	_ui.map_hover_src = _ui_map_hover
	_ui.cursor_on = cursor_mode
	_ui.home_pan = Vector3(0, 0, -HOME_PAN)
	add_child(_ui)
	_ui.command.connect(_cmd_local)
	_ui.cursor.connect(func(a: int): _cur_view = a)
	_ui.place.connect(_ui_place)
	_ui.pick.connect(_ui_pick)
	_ui.pick_all.connect(_ui_pick_all)
	_ui.pick_box.connect(_ui_pick_box)
	_ui.unpick.connect(func():
		_sel = -1
		_many.clear())
	var makers := {}
	for k in TOWERS.size():
		makers["t%d" % k] = _icon_tower.bind(k)
		for b in 2:
			makers["t%d_%d" % [k, b]] = _icon_tower.bind(k, 4 + b)
	for k in CREEPS.size():
		makers["c%d" % k] = _icon_creep.bind(k)
	makers["flamingo"] = _icon_flamingo
	_ui.render_icons(makers)
	# The race pick card (the first seconds of the match).
	_rcard = load("res://scripts/ui/ltw_race_card.gd").new()
	_rcard.game = game
	add_child(_rcard)
	var tl: Array = []
	for r in Races.N:
		var row: Array = []
		for j in race_slots(r):
			var k := kind_for(r, j)
			row.append(["t%d" % k, TOWERS[k].name, _cap1(str(TOWER_ROLE[k]))])
		tl.append(row)
	_rcard.setup(Races.RACES, tl)
	_rcard.icons = _ui.icons
	_rcard.chosen.connect(func(r: int):
		if game.is_server:
			_srv_pick(Net.my_id(), r)
		else:
			rpc_id(1, "_s_pick", r))
	_ring = MeshInstance3D.new()
	var tm := TorusMesh.new()
	tm.inner_radius = 0.96
	tm.outer_radius = 1.0
	tm.rings = 48
	_ring.mesh = tm
	var rm := StandardMaterial3D.new()
	rm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	rm.albedo_color = Color(1, 1, 1, 0.6)
	rm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	_ring.material_override = rm
	_ring.visible = false
	add_child(_ring)
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	var gb := BoxMesh.new()
	gb.size = Vector3(CELL * 0.92, 0.03, CELL * 0.92)
	mm.mesh = gb
	mm.instance_count = MANY_MAX
	mm.visible_instance_count = 0
	_grp_mm = MultiMeshInstance3D.new()
	_grp_mm.multimesh = mm
	var gmm := StandardMaterial3D.new()
	gmm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	gmm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	gmm.albedo_color = Color(1.0, 0.85, 0.2, 0.45)
	_grp_mm.material_override = gmm
	add_child(_grp_mm)


func _icon_tower(k: int, lvl := 1) -> Node3D:
	var n := Node3D.new()
	var parts := _tower_parts(k, lvl, 0)
	parts[-1] = parts[-1].duplicate()
	parts[-1].color = Color(0.82, 0.76, 0.66)
	for p in parts:
		p["nocol"] = true
	Build.add_parts(n, parts)
	return n


func _icon_creep(k: int) -> Node3D:
	var d := _make_creep(k, 2)
	var root: Node3D = d.n
	remove_child(root)
	d.bar.free()
	return root


func _icon_flamingo() -> Node3D:
	var n := Node3D.new()
	var c := Color(1.0, 0.45, 0.7)
	Build.cyl(n, 0.02, 0.5, Vector3(0, 0.25, 0), Color(0.2, 0.2, 0.2), Vector3.ZERO, false)
	Build.box(n, Vector3(0.18, 0.16, 0.32), Vector3(0, 0.58, 0), c, Vector3.ZERO, false)
	Build.box(n, Vector3(0.05, 0.3, 0.05), Vector3(0, 0.78, -0.13), c, Vector3.ZERO, false)
	Build.box(n, Vector3(0.09, 0.08, 0.14), Vector3(0, 0.94, -0.17), c, Vector3.ZERO, false)
	return n


func _me():
	var me = game.players_by_peer.get(Net.my_id()) if multiplayer.has_multiplayer_peer() else null
	return me if me != null and is_instance_valid(me) else null


## Our own [gold, income, kit, yard] from the client state (empty if we have no yard).
func _mine() -> Array:
	if _cs.is_empty() or not multiplayer.has_multiplayer_peer():
		return []
	return _cs.me.get(Net.my_id(), [])


## A request to the server: the host runs it straight away, a client asks (reliable, a few bytes).
func _req(a: int, arg: int) -> void:
	if game.is_server:
		_srv_req(Net.my_id(), a, arg)
	else:
		rpc_id(1, "_s_req", a, arg)


## Card picks that aren't builds (the HUD places those itself).
func _cmd_local(a: int) -> void:
	if (a == LtwHud.A_UPGRADE or a == LtwHud.A_SELL or a == A_BRANCH_B) and _many.size() > 1:
		var keys: Array = _many.duplicate() if a != A_BRANCH_B else _many.map(func(k2): return k2 + 2 * MAX_LANES * N)
		_req_many(LtwHud.A_UPGRADE if a == A_BRANCH_B else a, keys)
		if a == LtwHud.A_SELL:
			_sel = -1
			_many.clear()
	elif a == LtwHud.A_UPGRADE or a == LtwHud.A_SELL:
		if _sel >= 0:
			var cancel_up: bool = a == LtwHud.A_SELL and _busy(_sel) == 2
			_req(a, _sel)
			if a == LtwHud.A_SELL and not cancel_up:
				_sel = -1
	elif a == A_BRANCH_B:
		if _sel >= 0:
			_req(LtwHud.A_UPGRADE, _sel + 2 * MAX_LANES * N)
	elif a == LtwHud.A_ALL:
		_select_like()
	elif a == LtwHud.A_DESELECT:
		_sel = -1
		_many.clear()
		_tpage = 0
	elif a >= LtwHud.A_PAGE and a < LtwHud.A_PAGE + 2:
		_page = a - LtwHud.A_PAGE
	elif a >= LtwHud.A_PAGE + 2 and a < LtwHud.A_PAGE + 4:
		_tpage = a - LtwHud.A_PAGE - 2
		_sel = -1
	elif a >= A_RESEARCH and a < A_RESEARCH + Races.SLOTS:
		_req(a, 0)
	elif a >= LtwHud.A_SEND and a < LtwHud.A_SEND + TIER_N:
		_req(a, _tier)   # (the slot + the tier tab: the server picks the kind)
	elif a >= LtwHud.A_TIER and a < LtwHud.A_TIER + TIERS:
		_tier = a - LtwHud.A_TIER
		_tier_seen[_tier] = true
	elif a >= LtwHud.A_HOA and a < LtwHud.A_HOA + 4:
		_req(a, 0)


## Which team yard + square is under a ground point: L * N + ci, or -1.
func _key_at(at: Vector3) -> int:
	var L := _lane_at(at.x)
	if L < 0:
		return -1
	var ci := _ci_at(L, at.x, at.z)
	return L * N + ci if ci >= 0 else -1


## The ghost of tower (action a) under the cursor: a see-through model, the square and its range.
## Green = it can go there, red = it can't (and why). a < 0 hides it.
func _ui_ghost(a: int, at: Vector3) -> Dictionary:
	for k in _ghosts:
		(_ghosts[k] as Node3D).visible = false
	if _ghost != null:
		_ghost.visible = false
	if _ring != null:
		_ring.visible = false
	var me = _me()
	if a < 0 or not at.is_finite() or me == null:
		return {}
	var k := _card_kind(a - LtwHud.A_BUILD)
	if k < 0:
		return {"ok": false, "why": ""}
	var key := _key_at(at)
	if key < 0 or (key / N) / MAX_LANES != me.team or not _cs.lanes.has(key / N):
		return {"ok": false, "why": "Build in your team's yards"}
	var why := ghost_problem(key, k)
	var ok := why == ""
	var pos := _cell_pos(key / N, key % N)
	(_ghost.material_override as StandardMaterial3D).albedo_color = Color(0.3, 1.0, 0.4, 0.45) if ok else Color(1.0, 0.3, 0.25, 0.45)
	_ghost.position = pos + Vector3.UP * 0.08
	_ghost.visible = true
	if not _ghosts.has(k):
		_ghosts[k] = _make_ghost(k)
	var g: Node3D = _ghosts[k]
	g.position = pos + Vector3.UP * _tower_y(k)
	g.visible = not _occ.has(key)
	_gmat.albedo_color = Color(0.45, 1.0, 0.5, 0.62) if ok else Color(1.0, 0.3, 0.25, 0.62)
	_ring.scale = Vector3(TOWERS[k].rng, 1, TOWERS[k].rng)
	_ring.position = pos + Vector3.UP * 0.1
	_ring.visible = true
	return {"ok": ok, "why": why, "key": key}


## Client-side check of a build (the server checks again): "" = fine.
func ghost_problem(key: int, k: int) -> String:
	if _occ.has(key):
		return "Something's already there"
	var mine := _mine()
	if mine.is_empty():
		return "No yard"
	var cost: int = TOWERS[k].cost[0]
	if int(mine[0]) < cost:
		return "Need $%d more" % (cost - int(mine[0]))
	if not _client_can_build(key):
		return "That would close the path"
	var pos := _cell_xz(key / N, key % N)
	for id in _cv:
		var v: Dictionary = _cv[id]
		var np: Vector3 = (v.n as Node3D).position
		if int(v.k) != 3 and absf(np.x - pos.x) < CELL * 0.9 and absf(np.z - pos.y) < CELL * 0.9:
			return "A pest is in the way"
	return ""


func _make_ghost(k: int) -> Node3D:
	if _gmat == null:
		_gmat = StandardMaterial3D.new()
		_gmat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		_gmat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		_gmat.cull_mode = BaseMaterial3D.CULL_DISABLED
	var n := Node3D.new()
	var parts := _tower_parts(k, 1, 0)
	for p in parts:
		p["nocol"] = true
	Build.add_parts(n, parts)
	var stack: Array = [n]
	while not stack.is_empty():
		var x = stack.pop_back()
		stack.append_array(x.get_children())
		if x is CollisionObject3D:
			(x as CollisionObject3D).collision_layer = 0
		if x is MeshInstance3D:
			(x as MeshInstance3D).material_override = _gmat
			(x as MeshInstance3D).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	n.visible = false
	add_child(n)
	return n


## LMB with a ghost up: build there (the HUD already checked the ghost was green).
func _ui_place(a: int, at: Vector3) -> void:
	var key := _key_at(at)
	if key >= 0:
		_req(a, key)


## LMB on the world: select a tower in one of your team's yards, or nothing.
func _ui_pick(at: Vector3) -> void:
	var me = _me()
	_sel = -1
	_many.clear()
	var key := _key_at(at)
	if me != null and key >= 0 and _occ.has(key) and (key / N) / MAX_LANES == me.team:
		_sel = key


## Double-click / Ctrl+click (WC3): every tower of the same kind and level in that yard.
func _ui_pick_all(at: Vector3) -> void:
	_ui_pick(at)
	_select_like()


## The card's SELECT ALL (the controller's way to a group) / a double-click: every tower like _sel in its yard.
func _select_like() -> void:
	if _sel < 0 or not _occ.has(_sel):
		return
	var L := _sel / N
	var out: Array = [_sel]
	for key in _occ:
		if key != _sel and key / N == L and int(_occ[key][2]) == int(_occ[_sel][2]) and int(_occ[key][3]) == int(_occ[_sel][3]) and out.size() < MANY_MAX:
			out.append(key)
	_many = out if out.size() > 1 else []


## WC3 drag box: your team's towers inside the screen rectangle; the group is the most common yard + kind
## + level in it (one order fits one kind; double-click picks another).
func _ui_pick_box(r: Rect2) -> void:
	var me = _me()
	var cam := get_viewport().get_camera_3d()
	_sel = -1
	_many.clear()
	if me == null or cam == null:
		return
	var groups := {}
	for key in _occ:
		if (key / N) / MAX_LANES != me.team:
			continue
		var wp := _cell_pos(key / N, key % N, 0.3)
		if cam.is_position_behind(wp) or not r.has_point(cam.unproject_position(wp)):
			continue
		var g: int = (key / N) * 64 + int(_occ[key][2]) * 8 + int(_occ[key][3])
		if not groups.has(g):
			groups[g] = []
		if groups[g].size() < MANY_MAX:
			groups[g].append(key)
	var best: Array = []
	for g in groups:
		var arr: Array = groups[g]
		if arr.size() > best.size() or (arr.size() == best.size() and (g / 8) % 8 != 0):
			best = arr
	if best.is_empty():
		return
	_sel = best[0]
	_many = best if best.size() > 1 else []


## A group order to the server: one request, every tower in it.
func _req_many(a: int, keys: Array) -> void:
	var pk := PackedInt32Array(keys)
	if game.is_server:
		_srv_req_many(Net.my_id(), a, pk)
	else:
		rpc_id(1, "_s_req_many", a, pk)


@rpc("any_peer", "call_remote", "reliable")
func _s_req_many(a: int, keys: PackedInt32Array) -> void:
	_srv_req_many(multiplayer.get_remote_sender_id(), a, keys)


## Server: a group order (WC3: upgrade / sell every selected tower). One request of the rate limit; each
## tower is checked like a single order, in the order given, until the gold runs out.
func _srv_req_many(pid: int, a: int, keys: PackedInt32Array) -> String:
	if (a != LtwHud.A_UPGRADE and a != LtwHud.A_SELL) or keys.is_empty():
		return "?"
	var first := _srv_req(pid, a, keys[0])
	if first == "slow down" or first == "no yard":
		return first
	var s = _slot_of(pid)
	if s == null:
		return "no yard"
	var n := mini(keys.size(), MANY_MAX)
	var done := 1 if first == "" else 0
	var why := first
	for j in range(1, n):
		var arg: int = keys[j]
		var key := arg % (2 * MAX_LANES * N)
		var tw = towers.get(key)
		if arg < 0 or tw == null:
			continue
		var w := ""
		if a == LtwHud.A_UPGRADE:
			w = _upgrade(s, key, arg / (2 * MAX_LANES * N))
		elif (is_busy(tw) and int(tw.get("ps", tw.os)) == s.L) or (not is_busy(tw) and tw.os == s.L):
			_sell(s, key)
		else:
			w = "only whoever built it can sell it"
		if w == "":
			done += 1
		elif why == "":
			why = w
	if a == LtwHud.A_UPGRADE and done > 0 and done < n:
		_tell(pid, "%d of %d upgrading (%s)" % [done, n, why])
	return "" if done > 0 else why


## What's under the cursor: a pest (nearest to the ray) or a tower (any yard). {} = nothing.
func _ui_hover(at: Vector3, o: Vector3, d: Vector3) -> Dictionary:
	var best := -1
	var bd := 0.8
	for id in _cv:
		var v: Dictionary = _cv[id]
		var pos: Vector3 = (v.n as Node3D).position + Vector3.UP * (0.3 if int(v.k) != 4 else 0.8)
		var r := (pos - o).length() * sin(d.angle_to(pos - o))
		if r < bd:
			bd = r
			best = id
	if best >= 0:
		return pest_tip(int(_cv[best].k), float(_cv[best].get("hp", 255)) / 255.0)
	var key := _key_at(at)
	if key < 0 or not _occ.has(key):
		return {}
	return tower_tip(key)


func _owner_l(tw: Array) -> String:
	var lanes: Dictionary = _cs.get("lanes", {})
	return str(lanes[int(tw[4])][0]) if lanes.has(int(tw[4])) else "a neighbor"


func tower_tip(key: int) -> Dictionary:
	var tw: Array = _occ[key]
	var k: int = tw[2]
	var lvl: int = tw[3]
	var tk: Dictionary = TOWERS[k]
	var spent := _spent_at(k, lvl)
	var lines: Array = _tower_tip(k, lvl)
	var me = _me()
	var ours: bool = me != null and (key / N) / MAX_LANES == me.team
	var cost := (("Upgrade $%d" % tk.cost[lvl]) if lvl < 3 else ("Branches at level 4" if lvl == 3 else "Max level")) + " · sells $%d" % int(floorf(spent * SELL_BACK))
	return {"title": ("%s  lv %d" % [tk.name, lvl]) if lvl < 4 else str(_ts(k, lvl).name), "c": TOWER_COL[k], "lines": lines, "cost": cost if ours else "Built by %s" % _owner_l(tw),
		"hint": ("Built by %s · click to select" % _owner_l(tw)) if ours else ""}


## "slow, ceramic" -> "Slow, ceramic" (String.capitalize() would do every word).
static func _cap1(t: String) -> String:
	return t if t == "" else t[0].to_upper() + t.substr(1)


func pest_tip(k: int, hp: float) -> Dictionary:
	var u: Dictionary = CREEPS[k]
	var lines: Array = ["HP %d%% of %d · speed %.1f" % [int(hp * 100), int(u.hp), u.spd], _armor_line(str(u.arm)), "Knocks over %d flamingo%s" % [u.lives, "" if u.lives == 1 else "s"]]
	if u.has("air"):
		lines.append("Flies over the maze (hoses and sprinklers hit it)")
	if u.has("armor"):
		lines.append("Armored: %d%% less damage" % int(u.armor * 100))
	if u.get("boss", false) or u.get("heavy", false):
		lines.append(("Boss" if u.get("boss", false) else "Heavy") + ": too heavy to bounce, half slow")
	var nm: String = u.name
	if u.n > 1:
		nm = nm.trim_suffix("S") if nm.ends_with("S") else nm
	return {"title": nm, "c": CREEP_COL[vis_of(k)], "lines": lines, "cost": "Bounty $%d" % u.bounty}


## The minimap: the yard under the cursor.
func _ui_map_hover(xz: Vector2) -> Dictionary:
	var L := _lane_at(xz.x)
	var lanes: Dictionary = _cs.get("lanes", {})
	if L < 0 or not lanes.has(L):
		return {}
	var ln: Array = lanes[L]
	var t: int = L / MAX_LANES
	var tm: Array = _cs.get("team", [])
	var lines: Array = ["%s team · %d flamingos" % [TEAM_NAMES[t], tm[t][0] if t < tm.size() else 0], "%d pests in, %d at the gate" % [ln[2], ln[3]]]
	return {"title": str(ln[0]), "c": TEAM_COLORS[t], "lines": lines, "hint": "Click: look there"}


## The yard your sends go from: the team yard your kid stands in (to gang up on its opposite number),
## else your own.
func _send_from(s: Dictionary, pos: Vector3) -> int:
	var L := _lane_at(pos.x)
	if L >= 0 and L / MAX_LANES == s.L / MAX_LANES and slots[L] != null:
		return L
	return s.L


@rpc("any_peer", "call_remote", "reliable")
func _s_req(a: int, arg: int) -> void:
	_srv_req(multiplayer.get_remote_sender_id(), a, arg)


var _rate := {}                 # server: pid -> [tokens, last time]
var _req_seen := {}             # server: peers whose requests arrived (logged once each)


## Server: a request from a player's UI. Everything is checked here: your team's yard, the square, the
## gold, the path (_build), who built it (sell), and a rate limit (about 12 a second, bursts of 20).
func _srv_req(pid: int, a: int, arg: int) -> String:
	var s = _slot_of(pid)
	var p = game.players_by_peer.get(pid)
	if s == null:
		return "no yard"
	if not _req_seen.has(pid):
		_req_seen[pid] = true
		print("%s: first UI request %d from peer %d" % [title, a, pid])
	var now := Time.get_ticks_msec() / 1000.0
	var rt: Array = _rate.get(pid, [20.0, now])
	rt[0] = minf(20.0, float(rt[0]) + (now - float(rt[1])) * 12.0)
	rt[1] = now
	_rate[pid] = rt
	if rt[0] < 1.0:
		return "slow down"
	rt[0] -= 1.0
	var t: int = s.L / MAX_LANES
	var why := ""
	var k := kind_for(maxi(0, int(s.get("race", 0))), a - LtwHud.A_BUILD) if a - LtwHud.A_BUILD >= 0 and a - LtwHud.A_BUILD < Races.SLOTS else -1
	if k >= 0:
		var L := arg / N
		if arg < 0 or L >= slots.size():
			why = "not on a lawn"
		else:
			why = _build(s, L, arg % N, k)
			if why == "":
				s.kit = k
	elif a == LtwHud.A_UPGRADE:
		var key := arg % (2 * MAX_LANES * N)   # (+ 2 * MAX_LANES * N = the second branch)
		why = _upgrade(s, key, arg / (2 * MAX_LANES * N)) if towers.has(key) else "nothing there"
	elif a >= A_RESEARCH and a < A_RESEARCH + Races.SLOTS:
		var rk := kind_for(maxi(0, int(s.get("race", 0))), a - A_RESEARCH)
		why = _research(s, rk) if rk >= 0 else "?"
	elif a == LtwHud.A_SELL:
		var tw = towers.get(arg)
		if tw == null:
			why = "nothing there"
		elif is_busy(tw) and int(tw.get("ps", tw.os)) != s.L:
			why = "only whoever paid can cancel it"
		elif not is_busy(tw) and tw.os != s.L:
			why = "only whoever built it can sell it"
		else:
			_sell(s, arg)
	elif a >= LtwHud.A_SEND and a < LtwHud.A_SEND + TIER_N:
		var pos: Vector3 = p.global_position if p != null and is_instance_valid(p) else Vector3(_lane_x(s.L), 0, PATIO_Z)
		why = _send(s, _send_from(s, pos), a - LtwHud.A_SEND + TIER_N * clampi(arg, 0, TIERS - 1))   # arg = the tier tab
	elif a >= LtwHud.A_HOA and a < LtwHud.A_HOA + 4:
		why = _hoa(s, t, a - LtwHud.A_HOA)
	else:
		why = "?"
	if why != "":
		_tell(pid, why)
	return why


func _tell(pid: int, text: String) -> void:
	if pid == 1:
		_c_tell(text)
	elif pid > 0 and multiplayer.get_peers().has(pid):
		rpc_id(pid, "_c_tell", text)


@rpc("authority", "call_remote", "reliable")
func _c_tell(text: String) -> void:
	if _ui != null and text != "":
		_ui.flash(text[0].to_upper() + text.substr(1))


## Every frame on clients; the view is rebuilt 10x a second.
func _ui_tick(dt: float, me) -> void:
	if _ui == null or _cs.is_empty():
		return
	if _ui.placing < 0 and _ring != null:
		_ring.visible = false
		if _sel >= 0 and not _occ.has(_sel):
			_sel = -1
		if _sel >= 0:
			var tw: Array = _occ[_sel]
			var r: float = _ts(int(tw[2]), int(tw[3])).rng
			_ring.scale = Vector3(r, 1, r)
			_ring.position = _cell_pos(_sel / N, _sel % N, 0.1)
			_ring.visible = true
			(_ghost.material_override as StandardMaterial3D).albedo_color = Color(1.0, 0.85, 0.2, 0.4)
			_ghost.position = _cell_pos(_sel / N, _sel % N, 0.08)
			_ghost.visible = true
		else:
			_ghost.visible = false
	_ui.selected = _sel >= 0
	if _grp_mm != null:
		var mm: MultiMesh = _grp_mm.multimesh
		mm.visible_instance_count = _many.size()
		for j in _many.size():
			mm.set_instance_transform(j, Transform3D(Basis(), _cell_pos(_many[j] / N, _many[j] % N, 0.62)))   # (over the tower: tints the group gold)
	_ui_t -= dt
	if _ui_t > 0.0:
		return
	_ui_t = 0.1
	var pick := int(_cs.get("pick", -1))
	if _rcard != null:
		var picks: Array = []
		var lanes: Dictionary = _cs.get("lanes", {})
		var my_r := -1
		for L in lanes:
			var row: Array = lanes[L]
			var rr: int = int(row[6]) if row.size() > 6 else -1
			if rr >= 0:
				picks.append([str(row[0]).trim_prefix("Bot "), TEAM_COLORS[int(L) / MAX_LANES], rr])
			if int(row[1]) == Net.my_id():
				my_r = rr
		_rcard.show_pick(pick if not _mine().is_empty() else -1, my_r, picks)
		if _bot_keys and pick >= 0 and my_r < 0 and randf() < 0.2:   # (--bot clients pick too)
			rpc_id(1, "_s_pick", randi() % (Races.N + 1))
	if pick >= 0:
		return   # (the card owns the screen until the pick ends)
	_ui.show_view(_view(me))
	if _bot_keys and randf() < 0.05 and not _mine().is_empty():   # --bot clients (tools/net_smoke.sh) use the card now and then
		var k := randi() % 12
		if k < 5:
			var L: int = _mine()[3]
			_req(LtwHud.A_BUILD + k, L * N + randi() % N)
		else:
			_ui.press(k)


var _bot_keys := OS.get_cmdline_user_args().has("--bot")


func _mmss(s: int) -> String:
	return "%d:%02d" % [s / 60, s % 60]


## Seconds left on the match clock, read off the generic HUD (the server keeps it in sync).
## Game time played (there's no match clock any more; the medallion counts up, WC3 style).
func _clock_left() -> int:
	return int(_cs.get("el", -1))


func _view(me) -> Dictionary:
	var tm: Array = _cs.get("team", [])
	var lanes: Dictionary = _cs.get("lanes", {})
	var v := {}
	var lives: Array = []
	for t in mini(2, tm.size()):
		lives.append({"text": "%s  %d flamingos" % [TEAM_NAMES[t], tm[t][0]], "v": float(tm[t][0]) / maxf(1.0, float(tm[t][1])), "c": TEAM_COLORS[t]})
	v.lives = lives
	var el := _clock_left()
	v.clock = el
	v.clock_sub = "WAVE %d in %ds" % [int(_cs.get("wave_n", 1)), int(_cs.get("wave_t", 0))]
	if el >= int(OVERTIME_AT):
		v.status = ["BLOCK PARTY · pests x%.1f" % _hp_mul_at(el), Color(0.85, 0.15, 0.3)]
	elif bool(_cs.get("party", false)):
		v.status = ["BLOCK PARTY  x1.5", Color(0.95, 0.3, 0.6)]
	elif el >= 0:
		v.status = ["BLOCK PARTY in %s" % _mmss(maxi(0, int(PARTY_AT) - el)), Color(0.23, 0.6, 0.4)]
	v.next = int(_cs.get("inc_t", 0))
	var feed_l: Array = []
	for f in _cs.get("feed", []):
		feed_l.append([str(f[1]), (TEAM_COLORS[clampi(int(f[0]), 0, 1)] as Color).lightened(0.55)])
	v.feed = feed_l
	var my_pid: int = me.peer_id if me != null and is_instance_valid(me) else Net.my_id()
	# Scoreboard: each team (flamingos, pests in its yards, income), then its yards.
	var rows: Array = []
	for t in mini(2, tm.size()):
		rows.append({"name": "%s  %d flamingos" % [TEAM_NAMES[t], tm[t][0]], "c": TEAM_COLORS[t], "v": [tm[t][6], "+%d" % int(tm[t][5])], "head": true, "out": int(tm[t][0]) <= 0})
		for L in range(t * MAX_LANES, (t + 1) * MAX_LANES):
			if not lanes.has(L):
				continue
			var ln: Array = lanes[L]
			rows.append({"name": str(ln[0]), "c": TEAM_COLORS[t], "v": [int(ln[2]) + int(ln[3]), "+%d" % int(ln[5])], "me": int(ln[1]) == my_pid})
	v.board = {"title": "YARDS", "cols": ["Pests", "Income"], "rows": rows}
	var mine: Array = _cs.me.get(my_pid, [])
	if me == null or not is_instance_valid(me) or mine.is_empty():
		v.res = []
		v.port = {"glyph": "face", "c": Color(0.8, 0.8, 0.85), "title": "Watching", "sub": "No yard of your own this match"}
		v.card = {"title": "", "items": []}
		return v
	var gold: int = mine[0]
	var L: int = mine[3]
	var t: int = me.team
	var ln: Array = lanes.get(L, ["", 0, 0, 0, []])
	var inside: int = ln[2]
	var gate: int = ln[3]
	var hot := inside + gate > 0
	v.res = [["gold", "$%d" % gold, LtwHud.GOLD], ["income", "+%d" % int(mine[1]), LtwHud.GREEN],
		["pests", "%d/%d" % [inside + gate, LANE_CAP], LtwHud.RED if hot else LtwHud.CREAM]]
	var items: Array = []
	items.resize(12)
	var port := {}
	var title := "BUILD  ·  SEND"
	if _sel >= 0 and _occ.has(_sel):
		port = _card_group(items, gold, L, me) if _many.size() > 1 else _card_tower(items, gold, L, me)
		title = ("%d x " % _many.size() if _many.size() > 1 else "") + str(_ts(int(_occ[_sel][2]), int(_occ[_sel][3])).name)
	elif _tpage == 1:
		port = _card_research(items, gold, mine)
		title = "RESEARCH"
	else:
		port = _card_build(items, gold)
	var bp := {}
	if _page == 1 and t >= 0 and t < tm.size():
		bp = _card_hoa(items, t, gold, tm[t])
		title = "HOA BOARD" if _sel < 0 else title
	else:
		bp = _card_sends(items, _send_from_client(me, L), gold, mine)
	if port.is_empty():
		port = bp
	v.card = {"title": title, "items": items}
	if _page != 1:
		v.card.tiers = _tier_tabs()
		v.card.tier = _tier
	if port.is_empty():
		port = {"glyph": "face", "c": (TEAM_COLORS[clampi(t, 0, 1)] as Color).lightened(0.2), "title": pname_of(my_pid),
			"sub": "%s team  ·  your yard: %s" % [TEAM_NAMES[clampi(t, 0, 1)], ("%d pests in, %d at the gate" % [inside, gate]) if hot else "all quiet"],
			"stats": [["Gold", "$%d" % gold], ["Income", "+%d" % int(mine[1])], ["Pests", "%d" % (inside + gate)]],
			"bar": [1.0 - float(_cs.inc_t) / INCOME_T, "+$%d income in %ds" % [int(mine[1]), int(_cs.inc_t)], Color(0.3, 0.7, 0.35)]}
	v.port = port
	return v


## The yard a send would go from (client view of _send_from).
func _send_from_client(me, own: int) -> int:
	var L := _lane_at(me.global_position.x)
	if L >= 0 and L / MAX_LANES == me.team and _cs.lanes.has(L):
		return L
	return own


## WC3-style armour line for tooltips: what hits it hard / soft.
func _armor_line(arm: String) -> String:
	var strong: Array = []
	var weak: Array = []
	for dt in MULT:
		var m: float = MULT[dt].get(arm, 1.0)
		if m > 1.05:
			strong.append(str(dt))
		elif m < 0.95:
			weak.append(str(dt))
	var s := "%s armour" % arm
	if not strong.is_empty():
		s += " (weak to %s" % "/".join(PackedStringArray(strong))
		s += ("; resists %s)" % "/".join(PackedStringArray(weak))) if not weak.is_empty() else ")"
	elif not weak.is_empty():
		s += " (resists %s)" % "/".join(PackedStringArray(weak))
	return s


## WC3-style damage line: what this damage type is strong / weak against.
func _dmg_line(dt: String) -> String:
	var strong: Array = []
	var weak: Array = []
	for arm in MULT[dt]:
		var m: float = MULT[dt][arm]
		if m > 1.05:
			strong.append(str(arm))
		elif m < 0.95:
			weak.append(str(arm))
	var s := "%s damage" % dt
	if not strong.is_empty():
		s += ": strong vs %s" % "/".join(PackedStringArray(strong))
	if not weak.is_empty():
		s += ("; weak vs %s" if not strong.is_empty() else ": weak vs %s") % "/".join(PackedStringArray(weak))
	return s


func _tower_tip(k: int, lvl: int) -> Array:
	var u := _ts(k, lvl)
	var out := [_cap1(str(u.blurb)) + "."]
	if Races.shoots(u):
		out.append("Damage %d%s · range %.1f · every %.2f s" % [int(u.dmg), "/s" if u.get("pulse", false) else "", u.rng, u.rate])
		out.append(_dmg_line(str(u.dt)))
	else:
		out.append("Range %.1f" % u.rng)
	if float(u.get("slow", 0.0)) > 0.0:
		out.append("Slows %d%%" % int(u.slow * 100))
	if float(u.get("chill", 0.0)) > 0.0:
		out.append("Chills: slows what it hits %d%%" % int(u.chill * 100))
	if int(u.get("back", 0)) > 0:
		out.append("Bounces %s %d squares back" % ["every pest in range" if u.get("multi", false) else "pests", u.back])
	if int(u.get("chain", 0)) > 1:
		out.append("Zap jumps to %d pests" % u.chain)
	if (lvl >= 4 or k >= 4) and u.has("splash") and float(u.splash[0]) > 0.0:
		out.append("Splash %.1f m" % u.splash[0])
	out.append_array(Races.special_lines(u))
	if Races.shoots(u):
		out.append("Hits drones too" if u.air and not u.get("pulse", false) else "Ground only")
	return out


## The local player's race (0 before the pick ends).
func _my_race() -> int:
	var mine: Array = _cs.get("me", {}).get(Net.my_id(), [])
	return clampi(int(mine[8]), 0, Races.N - 1) if mine.size() > 8 else 0


## The card's build slot j: the kind of my race (-1 = none: the backyard race has four).
func _card_kind(j: int) -> int:
	if j < 0 or j >= Races.SLOTS:
		return -1
	return kind_for(_my_race(), j)


## My research state for tower kind k (0 for another race's towers: you can't branch those).
func _my_res(mine: Array, k: int) -> int:
	if mine.size() <= 8 or race_of_kind(k) != clampi(int(mine[8]), 0, Races.N - 1):
		return 0
	return int(mine[6][slot_of(k)])


## Top row, nothing selected: the four kits (pick one, then click a square in one of your team's yards).
func _card_build(items: Array, gold: int) -> Dictionary:
	var placing: int = _card_kind(_ui.placing - LtwHud.A_BUILD) if _ui != null and _ui.placing >= 0 else -1
	var race := _my_race()
	for j in race_slots(race):
		var k := kind_for(race, j)
		var tk: Dictionary = TOWERS[k]
		var cost: int = tk.cost[0]
		items[j] = {"a": LtwHud.A_BUILD + j, "icon": "t%d" % k, "c": TOWER_COL[k], "name": tk.name, "cost": "$%d" % cost, "state": 1 if gold < cost else 0,
			"tip": _tower_tip(k, 1), "why": ("Need $%d more" % (cost - gold)) if gold < cost else ""}
	items[5] = {"a": LtwHud.A_PAGE + 3, "glyph": "research", "c": Color(0.55, 0.9, 1.0), "name": "RESEARCH", "cost": "", "state": 0,
		"tip": ["Research a tower's level-4 branches: two ways to upgrade a level-3 tower in place (your own research)."]}
	if placing < 0 or placing >= TOWERS.size():
		return {}
	var tk: Dictionary = TOWERS[placing]
	return {"icon": "t%d" % placing, "c": TOWER_COL[placing], "title": tk.name, "sub": _cap1(str(tk.blurb)), "pips": [3, 1],
		"stats": [["Damage", "%d" % int(_lv(tk.dmg, 1))], ["Range", "%.1f" % tk.rng], ["Rate", "%.2f s" % _lv(tk.rate, 1)], ["Hits", "air + ground" if tk.air else "ground"]],
		"bar": [minf(1.0, float(gold) / tk.cost[0]), "$%d / $%d" % [mini(gold, tk.cost[0]), tk.cost[0]], Color(0.3, 0.7, 0.35) if gold >= tk.cost[0] else Color(0.75, 0.3, 0.3)]}


## Top row on the RESEARCH page: one research per tower (yours: gold + RESEARCH_T), BACK.
func _card_research(items: Array, gold: int, mine: Array) -> Dictionary:
	var res: Array = mine[6] if mine.size() > 7 else [0, 0, 0, 0, 0]   # (by card slot: your race's towers)
	var left: Array = mine[7] if mine.size() > 7 else [0, 0, 0, 0, 0]
	var race := _my_race()
	var busy := -1
	var busy_j := 0
	for j in race_slots(race):
		var k := kind_for(race, j)
		var cost: int = RESEARCH_COST[k]
		var st: int = int(res[j])
		var B: Array = BRANCH[k]
		if st == 1:
			busy = k
			busy_j = j
		items[j] = {"a": A_RESEARCH + j, "icon": "t%d" % k, "c": TOWER_COL[k], "name": "RESEARCH %s" % TOWERS[k].name,
			"cost": "DONE" if st == 2 else "$%d" % cost, "state": 3 if st == 2 else (2 if st == 1 else (1 if gold < cost else 0)),
			"tip": ["Lets a level-3 %s become:" % TOWERS[k].name, "%s: %s" % [B[0].name, B[0].blurb], "%s: %s" % [B[1].name, B[1].blurb], "Takes %d s." % int(RESEARCH_T)],
			"note": "%ds" % int(left[j]) if st == 1 else "", "sel": st == 1,
			"why": "" if st == 2 else ("Researching: %ds" % int(left[j]) if st == 1 else (("Need $%d more" % (cost - gold)) if gold < cost else ""))}
	items[5] = {"a": LtwHud.A_PAGE + 2, "glyph": "back", "c": LtwHud.MUTED, "name": "BACK", "cost": "", "state": 0, "tip": ["Back to building."]}
	if busy < 0:
		return {"glyph": "research", "c": Color(0.55, 0.9, 1.0), "title": "RESEARCH", "sub": "Unlock level-4 branches", "stats": [["Done", "%d / %d" % [res.count(2), race_slots(race)]]]}
	return {"icon": "t%d" % busy, "c": TOWER_COL[busy], "title": "Researching %s" % TOWERS[busy].name, "sub": "%s or %s" % [BRANCH[busy][0].name, BRANCH[busy][1].name],
		"bar": [1.0 - float(left[busy_j]) / maxf(1.0, RESEARCH_T / float(_cs.get("pace", 1.0))), "%ds" % int(left[busy_j]), Color(0.4, 0.75, 1.0)]}


## Top row with a tower selected: upgrade (anyone on the team), sell (whoever built it), back.
func _card_tower(items: Array, gold: int, my_l: int, me) -> Dictionary:
	var tw: Array = _occ[_sel]
	var k: int = tw[2]
	var lvl: int = tw[3]
	var tk: Dictionary = TOWERS[k]
	var own: bool = int(tw[4]) == my_l
	var spent := _spent_at(k, lvl)
	var mine: Array = _cs.me.get(me.peer_id if me != null and is_instance_valid(me) else Net.my_id(), [])
	var res: int = _my_res(mine, k)
	var like := 0
	for key in _occ:
		if key / N == _sel / N and int(_occ[key][2]) == k and int(_occ[key][3]) == lvl:
			like += 1
	items[3] = {"a": LtwHud.A_ALL, "glyph": "all", "c": TOWER_COL[k], "name": "SELECT ALL", "cost": "x%d" % like, "state": 0 if like > 1 else 3,
		"tip": ["Select every %s at this level in this yard (%d), then upgrade or sell them all at once." % [str(_ts(k, lvl).name), like],
			"Mouse: double-click or Ctrl+click one, or drag a box over them."], "why": "It's the only one" if like <= 1 else ""}
	var busy := _busy(_sel)
	if busy != 0:
		# WC3: a construction site / an upgrade in progress can only be cancelled (whoever paid: all back).
		var left := work_left(_sel)
		var pay: int = tk.cost[0] if busy == 1 else (int(tk.cost[lvl]) if lvl < 3 else int(BRANCH[k][0].cost))
		items[0] = {"a": LtwHud.A_UPGRADE, "glyph": "up", "c": LtwHud.GREEN, "name": "BUILDING" if busy == 1 else "UPGRADING", "cost": "%ds" % ceili(left), "state": 3,
			"tip": ["%s: %d s left. It doesn't shoot until it's done." % ["Under construction" if busy == 1 else "Upgrading", ceili(left)]],
			"why": "%s: %ds left" % ["Building" if busy == 1 else "Upgrading", ceili(left)]}
		items[1] = {"a": LtwHud.A_SELL, "glyph": "cancel", "c": LtwHud.RED, "name": "CANCEL", "cost": "+$%d" % pay, "state": 0,
			"tip": ["Cancel the %s: whoever paid gets all $%d back." % ["construction" if busy == 1 else "upgrade", pay]]}
		items[5] = {"a": LtwHud.A_DESELECT, "glyph": "back", "c": LtwHud.MUTED, "name": "BACK", "cost": "", "state": 0, "tip": ["Back to building (or RMB / Esc)."]}
		var tt: float = BUILD_T if busy == 1 else float(UP_T[mini(lvl + 1, 4)])
		return {"icon": "t%d" % k if lvl < 4 else "t%d_%d" % [k, lvl - 4], "c": TOWER_COL[k], "title": str(_ts(k, lvl).name), "pips": [4, mini(lvl, 4)],
			"sub": "Under construction" if busy == 1 else "Upgrading", "stats": [["Level", "%d" % mini(lvl, 4)], ["Cancel", "+$%d" % pay]],
			"bar": [clampf(1.0 - left / tt, 0.0, 1.0), "%s  %ds" % ["Building" if busy == 1 else "Upgrading", ceili(left)], Color(0.45, 0.9, 0.5)]}
	if lvl == 3:
		# WC3 tech tree: two level-4 branches, once YOU researched it (the RESEARCH page).
		for b in 2:
			var B: Dictionary = BRANCH[k][b]
			var uc: int = B.cost
			var tip: Array = _tower_tip(k, 4 + b)
			if res != 2:
				tip.append("Needs your %s research (RESEARCH page)." % tk.name)
			items[0 if b == 0 else 2] = {"a": LtwHud.A_UPGRADE if b == 0 else A_BRANCH_B, "icon": "t%d_%d" % [k, b], "c": LtwHud.GREEN, "name": "UPGRADE to %s" % B.name,
				"cost": "$%d" % uc, "state": 2 if res != 2 else (1 if gold < uc else 0), "note": "RES" if res == 0 else ("%ds" % int(mine[7][slot_of(k)]) if res == 1 else ""),
				"tip": tip, "why": ("Research %s first" % tk.name) if res != 2 else (("Need $%d more" % (uc - gold)) if gold < uc else "")}
	elif lvl < 3:
		var uc: int = tk.cost[lvl]
		var nxt := _tower_tip(k, lvl + 1)
		items[0] = {"a": LtwHud.A_UPGRADE, "glyph": "up", "c": LtwHud.GREEN, "name": "UPGRADE to level %d" % (lvl + 1), "cost": "$%d" % uc, "state": 1 if gold < uc else 0,
			"tip": ["Level %d: %s" % [lvl + 1, nxt[1]], "Anyone on the team can pay for it."], "why": ("Need $%d more" % (uc - gold)) if gold < uc else ""}
	else:
		items[0] = {"a": LtwHud.A_UPGRADE, "glyph": "up", "c": LtwHud.GREEN, "name": "UPGRADE", "cost": "MAX", "state": 3, "tip": ["%s is the top of the tree." % _ts(k, lvl).name], "why": "Already maxed"}
	items[1] = {"a": LtwHud.A_SELL, "glyph": "sell", "c": LtwHud.GOLD, "name": "SELL", "cost": "+$%d" % int(floorf(spent * SELL_BACK)), "state": 0 if own else 3, "confirm": true,
		"tip": ["Sell it for %d%% of what it cost." % int(SELL_BACK * 100)], "why": "" if own else "Only whoever built it can sell it"}
	items[5] = {"a": LtwHud.A_DESELECT, "glyph": "back", "c": LtwHud.MUTED, "name": "BACK", "cost": "", "state": 0, "tip": ["Back to building (or RMB / Esc)."]}
	var u := _ts(k, lvl)
	var stats := [["Damage", "%d" % int(u.dmg)], ["Range", "%.1f" % u.rng], ["Rate", "%.2f s" % u.rate], ["Type", str(u.dt)], ["Hits", "air + ground" if u.air else "ground"]]
	if u.has("slow"):
		stats.append(["Slow", "%d%%" % int(u.slow * 100)])
	if u.has("chill"):
		stats.append(["Chill", "%d%%" % int(u.chill * 100)])
	if u.has("back"):
		stats.append(["Bounce", "%d squares%s" % [u.back, " (all)" if u.get("multi", false) else ""]])
	if u.has("chain"):
		stats.append(["Chain", "%d" % u.chain])
	stats.append(["Sells for", "$%d" % int(floorf(spent * SELL_BACK))])
	var bar_t := ("Upgrade to level %d: $%d" % [lvl + 1, tk.cost[lvl]]) if lvl < 3 else ("Pick a branch" if lvl == 3 else "MAX")
	return {"icon": "t%d" % k if lvl < 4 else "t%d_%d" % [k, lvl - 4], "c": TOWER_COL[k], "title": str(u.name), "pips": [4, mini(lvl, 4)], "sub": "Built by %s" % _owner_l(tw),
		"stats": stats, "bar": [mini(lvl, 4) / 4.0, bar_t, Color(0.85, 0.65, 0.15)]}


## Top row with a group selected (drag box / select all: one yard, kind and level): UPGRADE ALL (or
## both branches), SELL ALL of your own (press twice), BACK. Towers still working are skipped.
func _card_group(items: Array, gold: int, _my_l: int, me) -> Dictionary:
	var k: int = _occ[_sel][2]
	var lvl: int = _occ[_sel][3]
	var tk: Dictionary = TOWERS[k]
	var mine: Array = _cs.me.get(me.peer_id if me != null and is_instance_valid(me) else Net.my_id(), [])
	var res: int = _my_res(mine, k)
	var my_l: int = int(mine[3]) if mine.size() > 3 else -1
	var idle := 0
	var own := 0
	var back := 0
	for key in _many:
		var tw: Array = _occ[key]
		var b := _busy(key)
		if b == 0:
			idle += 1
		if int(tw[4]) == my_l:
			own += 1
			back += int(floorf(_spent_at(k, int(tw[3])) * SELL_BACK)) if b == 0 else (int(tk.cost[0]) if b == 1 else (int(tk.cost[mini(int(tw[3]), 2)]) if int(tw[3]) < 3 else int(BRANCH[k][0].cost)))
	var n := _many.size()
	if lvl < 3:
		var uc: int = tk.cost[lvl]
		items[0] = {"a": LtwHud.A_UPGRADE, "glyph": "up", "c": LtwHud.GREEN, "name": "UPGRADE ALL to level %d" % (lvl + 1), "cost": "$%d" % (uc * idle), "note": "x%d" % idle,
			"state": 3 if idle == 0 else (1 if gold < uc else 0),
			"tip": ["Upgrade all %d to level %d: $%d each, as many as your gold covers." % [idle, lvl + 1, uc], "Level %d: %s" % [lvl + 1, _tower_tip(k, lvl + 1)[1]]],
			"why": "They're all busy" if idle == 0 else (("Need $%d for one" % uc) if gold < uc else "")}
	elif lvl == 3:
		for b in 2:
			var B: Dictionary = BRANCH[k][b]
			var uc: int = B.cost
			items[0 if b == 0 else 2] = {"a": LtwHud.A_UPGRADE if b == 0 else A_BRANCH_B, "icon": "t%d_%d" % [k, b], "c": LtwHud.GREEN, "name": "ALL to %s" % B.name,
				"cost": "$%d" % (uc * idle), "note": "x%d" % idle, "state": 2 if res != 2 else (3 if idle == 0 else (1 if gold < uc else 0)),
				"tip": ["Turn all %d into %s: $%d each, as many as your gold covers." % [idle, B.name, uc], _cap1(str(B.blurb)) + "."],
				"why": ("Research %s first" % tk.name) if res != 2 else ("They're all busy" if idle == 0 else (("Need $%d for one" % uc) if gold < uc else ""))}
	else:
		items[0] = {"a": LtwHud.A_UPGRADE, "glyph": "up", "c": LtwHud.GREEN, "name": "UPGRADE", "cost": "MAX", "state": 3, "tip": ["Top of the tree."], "why": "Already maxed"}
	items[1] = {"a": LtwHud.A_SELL, "glyph": "sell", "c": LtwHud.GOLD, "name": "SELL ALL", "cost": "+$%d" % back, "note": "x%d" % own, "state": 0 if own > 0 else 3, "confirm": true,
		"tip": ["Sell the %d you built for %d%% of what they cost (any still working: cancelled, all back)." % [own, int(SELL_BACK * 100)]],
		"why": "" if own > 0 else "Only whoever built them can sell them"}
	items[5] = {"a": LtwHud.A_DESELECT, "glyph": "back", "c": LtwHud.MUTED, "name": "BACK", "cost": "", "state": 0, "tip": ["Back to building (or RMB / Esc)."]}
	var u := _ts(k, lvl)
	return {"icon": "t%d" % k if lvl < 4 else "t%d_%d" % [k, lvl - 4], "c": TOWER_COL[k], "title": "%d x %s" % [n, str(u.name)], "pips": [4, mini(lvl, 4)],
		"sub": "Group: every order goes to all of them", "stats": [["Selected", "%d" % n], ["Busy", "%d" % (n - idle)], ["Yours", "%d" % own], ["Sell yours", "$%d" % back]],
		"bar": [float(idle) / n, "%d ready for orders" % idle, Color(0.85, 0.65, 0.15)]}


## Bottom row: the five sends (into the enemy yard straight across from yard L) and the HOA board.
## The send-tier tabs in the card's header (WC3 LTW Reforged's tier buttons): open once the tier's
## first send unlocks; a newly opened one glows until you look at it.
func _tier_tabs() -> Array:
	var out: Array = []
	var unl_all: Array = Array(_cs.get("unl", []))
	for t in TIERS:
		var k0 := t * TIER_N
		var unl := int(unl_all[k0]) if k0 < unl_all.size() else 0
		var names: Array = []
		for s in TIER_N:
			names.append(str(CREEPS[k0 + s].name).capitalize())
		out.append({"text": TIER_NAMES[t], "state": 2 if unl > 0 else 0, "new": unl <= 0 and not _tier_seen.has(t), "name": "SEND TIER %s" % TIER_NAMES[t],
			"tip": [", ".join(PackedStringArray(names)) + ".", "Opens at %s · ` (LB) switches tiers" % _mmss(int(float(CREEPS[k0].at) / float(_cs.get("pace", 1.0))))],
			"why": ("Opens in %s" % _mmss(unl)) if unl > 0 else ""})
	return out


func _card_sends(items: Array, L: int, gold: int, mine: Array = []) -> Dictionary:
	var lanes: Dictionary = _cs.lanes
	var target: int = (1 - L / MAX_LANES) * MAX_LANES + L % MAX_LANES
	var tname: String = str(lanes[target][0]) if lanes.has(target) else "nobody"
	var stock: Array = Array(mine[4]) if mine.size() > 5 else []
	var rf: Array = Array(mine[5]) if mine.size() > 5 else []
	var pace := float(_cs.get("pace", 1.0))
	for slot in TIER_N:
		var k := _tier * TIER_N + slot
		var u: Dictionary = CREEPS[k]
		var unl := int(_cs.unl[k]) if k < _cs.unl.size() else 0
		var st := int(stock[k]) if k < stock.size() else int(u.stock)
		var stt := 2 if unl > 0 else (3 if st <= 0 else (1 if gold < u.cost else 0))
		var refill := ceili(float(u.rs) / pace * (1.0 - (float(rf[k]) / 100.0 if k < rf.size() else 0.0)))
		var tip := ["Into %s's yard (across from the yard you're in)." % tname, "HP %d · speed %.1f · %s" % [int(u.hp), u.spd, _armor_line(str(u.arm))],
			"Steals %d flamingo%s if it gets in · +%d income for you" % [u.lives, "" if u.lives == 1 else "s", u.inc],
			"Stock %d / %d, one more every %ds" % [st, int(u.stock), int(float(u.rs) / pace)]]
		if u.has("air"):
			tip.append("Flies over the maze (only hoses and sprinklers hit it).")
		if u.get("heavy", false):
			tip.append("Heavy: can't be bounced, slows work half as well.")
		items[6 + slot] = {"a": LtwHud.A_SEND + slot, "icon": "c%d" % k, "c": CREEP_COL[vis_of(k)], "name": "SEND %d %s" % [u.n, u.name], "cost": "$%d" % u.cost, "state": stt,
			"note": _mmss(unl), "tip": tip, "stock": st if unl <= 0 else -1,
			"cd": (float(rf[k]) / 100.0 if k < rf.size() else 0.0) if unl <= 0 and st < int(u.stock) else 0.0,
			"why": ("Unlocks in %s" % _mmss(unl)) if unl > 0 else (("Out of stock: one more in %ds" % refill) if st <= 0 else (("Need $%d more" % (u.cost - gold)) if gold < u.cost else ""))}
	items[11] = {"a": LtwHud.A_PAGE + 1, "glyph": "water", "c": HOA_COL[0], "name": "HOA BOARD", "cost": "", "state": 0,
		"tip": ["Team buys everyone chips in for: water pressure, more flamingos, a block party, help a neighbor."]}
	var k := -1
	if LtwHud.Controls.using_pad and _cur_view >= LtwHud.A_SEND and _cur_view < LtwHud.A_SEND + TIER_N:
		k = _tier * TIER_N + _cur_view - LtwHud.A_SEND
	if k < 0:
		return {}
	var u: Dictionary = CREEPS[k]
	var unl := int(_cs.unl[k]) if k < _cs.unl.size() else 0
	var bar := [0.0, "Opens in %s" % _mmss(unl), Color(0.5, 0.5, 0.55)]
	if unl <= 0:
		bar = [minf(1.0, float(gold) / u.cost), "$%d / $%d" % [mini(gold, u.cost), u.cost], Color(0.3, 0.7, 0.35) if gold >= u.cost else Color(0.75, 0.3, 0.3)]
	return {"icon": "c%d" % k, "c": CREEP_COL[vis_of(k)], "title": "%d %s" % [u.n, u.name], "sub": "Into %s's yard" % tname,
		"stats": [["HP", "%d" % int(u.hp)], ["Speed", "%.1f" % u.spd], ["Flamingos", "%d" % u.lives], ["Bounty", "$%d" % u.bounty], ["Income", "+%d" % u.inc], ["Flies", "yes" if u.has("air") else "no"]],
		"bar": bar}


## Bottom row on the HOA page: the four team buys and BACK to the sends.
func _card_hoa(items: Array, t: int, gold: int, tm: Array) -> Dictionary:
	var fund: Array = tm[4]
	var give := mini(CHIP, gold)
	var lv: int = tm[2]
	var pu := int(_cs.party_unl)
	var ts := int(_cs.get("ts", 3))
	var defs := [
		["glyph", "water", "WATER PRESSURE %d" % mini(3, lv + 1), lv >= 3, hoa_price(PRESSURE_COST[mini(lv, 2)], ts), fund[0], ["All your team's towers hit %d%% harder." % int(PRESSURE_BONUS * 100)]],
		["icon", "flamingo", "MORE FLAMINGOS", int(tm[3]) >= FLAMINGO_MAX, hoa_price(FLAMINGO_COST, ts), fund[1], ["+%d flamingos (team lives)." % FLAMINGO_ADD]],
		["glyph", "party", "BLOCK PARTY", false, hoa_price(PARTY_COST, ts), fund[2], ["Pests into every enemy yard at once.", "Raises your income too."]],
		["glyph", "gift", "HELP A NEIGHBOR", false, 0, 0, ["Gives $%d to your poorest teammate." % GIFT]],
	]
	for k in 4:
		var d: Array = defs[k]
		var locked: bool = k == 2 and pu > 0
		var stt := 3 if d[3] else (2 if locked else (1 if gold <= 0 else 0))
		var tip: Array = d[6].duplicate()
		if k < 3 and not d[3]:
			tip.append("Team fund: $%d / $%d  (you chip in $%d)" % [d[5], d[4], give])
		items[6 + k] = {"a": LtwHud.A_HOA + k, d[0]: d[1], "c": HOA_COL[k], "name": d[2], "cost": "$%d" % (give if k < 3 else mini(GIFT, gold)), "state": stt,
			"note": _mmss(pu), "tip": tip, "why": ("Opens in %s" % _mmss(pu)) if locked else ("Full" if d[3] else ("You're broke" if gold <= 0 else ""))}
	items[11] = {"a": LtwHud.A_PAGE, "glyph": "back", "c": LtwHud.MUTED, "name": "BACK", "cost": "", "state": 0, "tip": ["Back to the sends."]}
	var k := 0
	if _cur_view >= LtwHud.A_HOA and _cur_view < LtwHud.A_HOA + 4:
		k = _cur_view - LtwHud.A_HOA
	var d: Array = defs[k]
	var port := {d[0]: d[1], "c": HOA_COL[k], "title": d[2], "sub": "%s HOA BOARD  ·  the whole team chips in" % TEAM_NAMES[t],
		"stats": [["Water", "level %d" % lv], ["Flamingos", "+%d bought" % (int(tm[3]) * FLAMINGO_ADD)]], "pips": [3, lv]}
	if k < 3 and not d[3]:
		port.bar = [float(d[5]) / d[4], "Fund $%d / $%d" % [d[5], d[4]], (HOA_COL[k] as Color).darkened(0.2)]
	return port


## Screenshots of the cursor UI (--tltw-shot=ghost|tower|pest|select|hoa): point the cursor for the camera.
var _ui_shot: String = (func():
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--tltw-shot="):
			return a.substr(12)
	return "").call()
var _shot_x := {}


func _shot_tick() -> void:
	var mine := _mine()
	if _ui_shot == "" or _ui == null or mine.is_empty() or _cs.is_empty():
		return
	var L: int = mine[3]
	var cam := get_viewport().get_camera_3d()
	if cam == null or _clock_left() < 0:
		return
	var mid := get_viewport().get_visible_rect().size * Vector2(0.5, 0.42)
	var near := func(keys: Array) -> int:
		var best := -1
		var bd := INF
		for key in keys:
			var d := cam.unproject_position(_cell_pos(key / N, key % N)).distance_to(mid)
			if d < bd:
				bd = d
				best = key
		return best
	match _ui_shot:
		"ghost":
			_ui.placing = LtwHud.A_BUILD + 2
			if _clock_left() % 2 == 0 or not _shot_x.has("k"):   # (again while the camera settles)
				var free: Array = []
				for ci in N:
					if ghost_problem(L * N + ci, 2) == "":
						free.append(L * N + ci)
				_shot_x["k"] = near.call(free)
			_ui._mouse = cam.unproject_position(_cell_pos(int(_shot_x.k) / N, int(_shot_x.k) % N))
		"tower", "select":
			if not _shot_x.has("k") or not _occ.has(int(_shot_x.k)):
				var tw: Array = []
				for key in _occ:
					if key / N == L and int(_occ[key][2]) != 0:
						tw.append(key)
				_shot_x["k"] = near.call(tw)
			if int(_shot_x.k) >= 0:
				if _ui_shot == "select":
					_sel = int(_shot_x.k)
					_ui._mouse = mid + Vector2(260, 140)
				else:
					_ui._mouse = cam.unproject_position(_cell_pos(int(_shot_x.k) / N, int(_shot_x.k) % N, 0.5))
		"group":   # every level-1 hose in the yard selected: the group card, the cursor on UPGRADE ALL
			if _many.is_empty():
				var hoses: Array = []
				for key in _occ:
					if key / N == L and int(_occ[key][2]) == 0 and int(_occ[key][3]) == 1:
						hoses.append(key)
				var k0: int = near.call(hoses)
				if k0 >= 0:
					_sel = k0
					_select_like()
			_ui._mouse = _ui._rect_of(_ui._cells[0].p).get_center()
		"hoa":
			_page = 1
			_ui._mouse = _ui._rect_of(_ui._cells[7].p).get_center()
		"research":   # the RESEARCH page, the cursor on the grill's research
			_tpage = 1
			_ui._mouse = _ui._rect_of(_ui._cells[2].p).get_center()
		"pest":
			if not _shot_x.has("id") or not _cv.has(int(_shot_x.id)):
				var best := -1
				var bd := INF
				for id in _cv:
					var n: Node3D = _cv[id].n
					if _lane_at(n.position.x) != L:
						continue
					var d := cam.unproject_position(n.position).distance_to(mid)
					if d < bd:
						bd = d
						best = id
				_shot_x["id"] = best
			if _cv.has(int(_shot_x.id)):
				var v: Dictionary = _cv[int(_shot_x.id)]
				_ui._mouse = cam.unproject_position((v.n as Node3D).position + Vector3.UP * 0.3)


## The minimap: open yards (lawn + patio), the street, towers, pests and players. All of it is what
## this client already draws, so it costs nothing on the wire.
func _map_data() -> Dictionary:
	if _cs.is_empty():
		return {}
	var lanes: Dictionary = _cs.get("lanes", {})
	var reach := 1
	for L in lanes:
		reach = maxi(reach, int(L) % MAX_LANES + 1)
	var xm := STREET + PITCH * reach + 0.5
	var out := {"bounds": Rect2(-xm, GRID_TOP - 1.0, xm * 2.0, WALK_Z + 1.5 - GRID_TOP + 1.0)}
	var my_pid := Net.my_id()
	var rects: Array = [[Rect2(-STREET + 1.0, GRID_TOP - 1.0, STREET * 2.0 - 2.0, WALK_Z + 2.5 - GRID_TOP), Color(0.3, 0.29, 0.33), null]]
	var w := COLS * CELL
	for L in lanes:
		var lx := _lane_x(L)
		var mine: bool = int(lanes[L][1]) == my_pid
		var tc: Color = TEAM_COLORS[int(L) / MAX_LANES]
		rects.append([Rect2(lx - w * 0.5, GRID_BOT + 0.3, w, WALK_Z - GRID_BOT - 1.0), Color(0.72, 0.56, 0.44), null])
		rects.append([Rect2(lx - w * 0.5, GRID_TOP, w, ROWS * CELL), Color(0.36, 0.62, 0.28), Color(1, 0.85, 0.25) if mine else tc])
	out.rects = rects
	var tws: Array = []
	for key in _occ:
		var tw: Array = _occ[key]
		tws.append([_cell_xz(int(tw[0]), int(tw[1])), TOWER_COL[int(tw[2])], CELL * 0.8])
	out.towers = tws
	var dots: Array = []
	for id in _cv:
		var n: Node3D = _cv[id].n
		var boss: bool = int(_cv[id].k) == 4
		dots.append([Vector2(n.position.x, n.position.z), Color(1, 0.85, 0.2) if boss else Color(1, 0.3, 0.25), 3.0 if boss else 1.7])
	for pid in game.players_by_peer:
		var p = game.players_by_peer[pid]
		if is_instance_valid(p) and pid != my_pid:
			dots.append([Vector2(p.global_position.x, p.global_position.z), (TEAM_COLORS[clampi(p.team, 0, 1)] as Color).lightened(0.35), 2.6])
	out.dots = dots
	var me = game.players_by_peer.get(my_pid)
	if me != null and is_instance_valid(me):
		out.me = Vector2(me.global_position.x, me.global_position.z)
	return out

func _client_state() -> Dictionary:
	var me := {}
	var lanes := {}
	for L in slots.size():
		var s = slots[L]
		if s == null:
			continue
		_stock_init(s)
		var rf: Array = []
		for k in CREEPS.size():
			rf.append(int(float(s.st_t[k]) / float(CREEPS[k].rs) * 100.0))
		_res_init(s)
		var rl: Array = []
		for j in Races.SLOTS:   # (your race's towers, by card slot)
			var k := kind_for(maxi(0, int(s.race)), j)
			rl.append(ceili(float(s.res_t[k]) / _pace) if k >= 0 and int(s.res[k]) == 1 else 0)
		var rs: Array = []
		for j in Races.SLOTS:
			var kk := kind_for(maxi(0, int(s.race)), j)
			rs.append(int(s.res[kk]) if kk >= 0 else 0)
		me[s.pid] = [int(s.gold), int(s.inc * (1.5 if _party else 1.0)), s.kit, L, PackedByteArray(s.stock), PackedByteArray(rf), rs, rl, int(s.race)]
		lanes[L] = [_owner_name(L), s.pid, lane_n[L], lane_q[L].size(), lane_log[L].duplicate(), int(me[s.pid][1]), _race_shown(s)]
	var tm: Array = []
	for t in 2:
		var inc := 0
		var cn := 0
		for L in range(t * MAX_LANES, (t + 1) * MAX_LANES):
			if slots[L] != null:
				inc += slots[L].inc
				cn += lane_n[L]
		tm.append([tlives[t], max_lives[t], pressure[t], flamingos_bought[t], hoa_fund[t].duplicate(), inc, cn])
	var unl := PackedInt32Array()   # (packed: 15 kinds, tltw_net budget)
	for k in CREEPS.size():
		unl.append(maxi(0, ceili(_unlock_at(k) - _clock)))
	var cs := {"me": me, "lanes": lanes, "team": tm, "ts": team_size, "inc_t": ceili(_inc_t), "unl": unl, "pace": _pace, "party_unl": maxi(0, ceili(PARTY_AT_UNLOCK / _pace - _clock)),
		"wave_t": ceili(_wave_t), "wave_n": _wave_n + 1, "party": _party, "feed": feed.duplicate(true), "el": int(_clock * _pace)}
	if _picking:
		cs.pick = ceili(_pick_t)
	return cs


## The state goes out in two parts (it was one ~2.8 KB dictionary every 0.25 s in a 3v3, more at 6v6: over
## the unreliable packet-size warning, so ENet split it and one lost piece lost the lot):
##   _c_state  unreliable, every 0.25 s, per peer: only YOUR yard record (the others' only fed the
##             scoreboard income, which rides in the lane row now); lanes and teams packed into int arrays.
##             Under STATE_MAX bytes at 6v6 (tltw_net and tltw_6v6 check it).
##   _c_text   reliable, only when it changed and at most once a TEXT_T: yard names, each yard's send log, the feed.
## The client puts them back together into the same _cs the HUD always read (_client_state's shape).
const STATE_MAX := 1100
const TEXT_T := 1.0
const LAB_PEER := -999   # (labs: a stand-in client, measured but not sent)
var _net_clk := 0.0
var _text_sent := {}    # server: peer -> [hash of the text part they have, _net_clk when it went]
var _text := {}         # client: the last text part ({"names", "logs", "feed"})


func _send_state() -> void:
	var text := {"names": {}, "logs": {}, "feed": _cs.feed}
	for L in _cs.lanes:
		text.names[L] = _cs.lanes[L][0]
		text.logs[L] = _cs.lanes[L][4]
	var th := hash(text)
	var peers := multiplayer.get_peers()
	var to: Array = []
	for pid in Net.audience():   # (spectators too)
		if pid != 1 and peers.has(pid):
			to.append(pid)
	if Net.lab in ["tltw_net", "tltw_6v6"]:
		to.append(LAB_PEER)
	for pid in to:
		var pkt := _peer_state(_cs, _lab_peer() if pid == LAB_PEER else pid)
		var tx: Array = _text_sent.get(pid, [0, -100.0])
		var send_text := int(tx[0]) != th and _net_clk - float(tx[1]) >= TEXT_T
		if send_text:
			_text_sent[pid] = [th, _net_clk]
		if pid == LAB_PEER:
			_nb([pkt])
			lab_m["state_max"] = maxi(int(lab_m.get("state_max", 0)), var_to_bytes([pkt]).size())
			if send_text:
				_nb([text])
			continue
		if send_text:
			rpc_id(pid, "_c_text", text)
		rpc_id(pid, "_c_state", pkt)


## Labs: a bot's yard (not the host's) stands in for a client's.
func _lab_peer() -> int:
	for sl in slots:
		if sl != null and int(sl.pid) != 1:
			return int(sl.pid)
	return 1


## _client_state packed for one peer (see _send_state).
func _peer_state(cs: Dictionary, pid: int) -> Dictionary:
	var d := cs.duplicate()
	d.erase("feed")
	d.erase("lanes")
	var me := {}
	if cs.me.has(pid):
		var r: Array = cs.me[pid]
		me[pid] = [r[0], r[1], r[2], r[3], r[4], r[5], PackedByteArray(r[6]), PackedInt32Array(r[7]), r[8]]
	d.me = me
	var ln := PackedInt32Array()
	for L in cs.lanes:
		var row: Array = cs.lanes[L]
		ln.append_array([L, row[1], row[2], int(row[3]) | ((int(row[6]) + 1) << 20), row[5]])   # (the race rides in the queue count's high bits)
	d.ln = ln
	var tm := PackedInt32Array()
	for row in cs.team:
		var f: Array = row[4]
		tm.append_array([row[0], row[1], row[2], row[3], f[0], f[1], f[2], row[5], row[6]])
	d.team = tm
	return d


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_state(d: Dictionary) -> void:
	for pid in d.me:
		var r: Array = d.me[pid]
		r[6] = Array(r[6])
		r[7] = Array(r[7])
	var names: Dictionary = _text.get("names", {})
	var logs: Dictionary = _text.get("logs", {})
	var lanes := {}
	var ln: PackedInt32Array = d.ln
	for i in range(0, ln.size() - 4, 5):
		var L := ln[i]
		lanes[L] = [str(names.get(L, "")), ln[i + 1], ln[i + 2], ln[i + 3] & 0xFFFFF, logs.get(L, []), ln[i + 4], (ln[i + 3] >> 20) - 1]
	d.erase("ln")
	d.lanes = lanes
	var tm: Array = []
	var tp: PackedInt32Array = d.team
	for i in range(0, tp.size() - 8, 9):
		tm.append([tp[i], tp[i + 1], tp[i + 2], tp[i + 3], [tp[i + 4], tp[i + 5], tp[i + 6]], tp[i + 7], tp[i + 8]])
	d.team = tm
	d.feed = _text.get("feed", [])
	_cs = d
	if not Net.dedicated:
		_state_sounds()


@rpc("authority", "call_remote", "reliable")
func _c_text(t: Dictionary) -> void:
	_text = t
	if _cs.is_empty():
		return
	_cs.feed = t.feed
	for L in _cs.lanes:
		_cs.lanes[L][0] = str(t.names.get(L, ""))
		_cs.lanes[L][4] = t.logs.get(L, [])


## The generic HUD only gets the title, clock and banner (our HUD shows the clock in its medallion
## and hides the title); everything else is the shared LTW HUD, fed by _client_state.
func hud() -> Dictionary:
	var center := _banner if _banner_t > 0.0 else ""
	if _picking:
		return {"title": "", "timer": -1.0, "lines": [], "center": ""}   # (the race card has the screen)
	return {"title": title, "timer": time_left, "lines": [], "center": center}


## Key chips only (the card, the ghost and the tooltips say the rest).
func prompt_for(_p) -> String:
	if _ui == null or _cs.is_empty():
		return ""
	if _ui.placing >= 0:
		return "{grab} place    {slap} cancel" if LtwHud.Controls.using_pad else "{grab} place    [Shift] keep placing    {slap} cancel"   # (a pad has no keep-placing modifier)
	if _sel >= 0:
		return "{slap} back" if LtwHud.Controls.using_pad else "[Esc] back"
	return ""


# ------------------------------------------------------------------ results

func _humans(d: Dictionary) -> Dictionary:
	var out := {}
	for k in d:
		if int(k) > 0:
			out[k] = d[k]
	return out


func _final_winner() -> int:
	if _winner >= 0:
		return _winner if _winner < 2 else -1
	if tlives[0] != tlives[1]:
		return 0 if tlives[0] > tlives[1] else 1
	return _tiebreak()


## Same flamingos: more income wins, then more pests stopped.
func _tiebreak() -> int:
	var inc := [0, 0]
	for s in slots:
		if s != null:
			inc[s.L / MAX_LANES] += s.inc
	if inc[0] != inc[1]:
		return 0 if inc[0] > inc[1] else 1
	if team_kills[0] != team_kills[1]:
		return 0 if team_kills[0] > team_kills[1] else 1
	return -1


func results_text() -> String:
	var lines: Array = []
	var w := _final_winner()
	if w < 0:
		lines.append("A DRAW. Both yards are a mess.")
	elif _winner >= 0 and tlives[w] > 0:
		lines.append("%s WINS! %s ran out of flamingos." % [TEAM_NAMES[w], TEAM_NAMES[1 - w]])
	elif _winner >= 0:
		lines.append("%s WINS! Both lawns emptied at once; %s earned more." % [TEAM_NAMES[w], TEAM_NAMES[w]])
	else:
		lines.append("TIME! %s WINS with %d flamingos standing (vs %d)" % [TEAM_NAMES[w], tlives[w], tlives[1 - w]])
	if w >= 0:
		var ids: Array = []
		for pid in team_ids(w):
			if pid > 0:
				ids.append(pid)
		note_all(ids, "Team Line Tower Wars win")
	lines.append("Pests stopped: RED %d, BLUE %d.  Pests that got in: RED %d, BLUE %d" % [team_kills[0], team_kills[1], team_leaks[0], team_leaks[1]])
	lines.append("")
	award(lines, _humans(kills), "Pest control: %s (%d pests)")
	award(lines, _humans(built), "Landscaper: %s (%d things built)")
	award(lines, _humans(sent_gold), "Mail-order menace: %s ($%d of pests sent)")
	var inc := {}
	for s in slots:
		if s != null and not s.bot:
			inc[s.pid] = s.inc
	award(lines, inc, "Tycoon: %s (+%d income)")
	award(lines, _humans(chipped), "Good neighbor: %s ($%d chipped in)")
	award(lines, _humans(leaks_in), "Left the gate open: %s (%d pests got in)", "shame")
	return "\n".join(PackedStringArray(lines))


# ------------------------------------------------------------------ labs (headless tests)
## tltw_path:   walls that would close the yard are refused; pests still walk the maze to the patio.
## tltw_build:  build rules through the requests: own / teammate yard ok, enemy refused, towers belong to the yard.
## tltw_towers: a bot-style maze kills a stack of sends (and hoses hit drones, grills can't).
## tltw_send:   card sends raise income and land across (from the yard you stand in); a BLOCK PARTY fills every enemy yard.
## tltw_3v3:    a 3v3 bot match on a fast clock ends with a winning team.
## tltw_6v6:    perf with 12 yards; the per-peer state packet stays under STATE_MAX bytes.
## tltw_keys:   the RTS controls through the HUD: hotkeys, the ghost, clicks to place / select, Shift, RMB, sends,
##              the HOA page; a controller walks the card with the D-pad and sends with {use}; L-stick click
##              folds and unfolds the YARDS board.
## tltw_ghost:  the ghost is green / red for the right reasons; the server refuses the same; floods are dropped.
## tltw_tips:   hover tooltips over a tower, a pest, the minimap and a card button.
## tltw_econ:   WC3 economy: send stock (the 16th gnome send refused, refills), a leak steals a flamingo back
##              for the sending team, damage types vs armour (fire roasts raccoons, chips at gnomes).
## tltw_branch: WC3 tech tree: no branch before your research (through the card requests), then a BUG ZAPPER
##              zaps 3 (a drone too), a BOUNCE HOUSE bounces 2, a SOAKER CANNON chills.
## tltw_net:    bytes/s one client gets from the mode in a busy 3v3 (state, pests, deaths); the per-peer state packet stays under STATE_MAX bytes.

var _lab_done := false
var _lab_clk := 0.0
var _lab_phase := 0
var _lab_x := {}


func _lab_setup() -> void:
	if not Net.lab.begins_with("tltw"):
		return
	match Net.lab:
		"tltw_3v3", "tltw_match", "tltw_match6":
			_autopilot = true
			_pace = 2.0
			_wave_t = FIRST_WAVE / _pace
			_inc_t = INCOME_T / _pace
		"tltw_net":
			_autopilot = true
			_pace = 2.0
			_wave_t = 5.0
		"tltw_6v6":
			_autopilot = true
			_pace = 4.0
			_wave_t = 2.0
		"tltw_work":
			_quiet = true
		_:
			_quiet = true
			_build_now = true   # (labs written before build times set their yards up in one go)


func _lab_tick(dt: float) -> void:
	_lab_clk += dt
	var host = game.players_by_peer.get(1)
	match Net.lab:
		"tltw_path":
			_lab_path()
		"tltw_build":
			_lab_build(host)
		"tltw_towers":
			_lab_towers()
		"tltw_send":
			_lab_send(host)
		"tltw_keys":
			_lab_keys(host)
		"tltw_ghost":
			_lab_ghost()
		"tltw_tips":
			_lab_tips(host)
		"tltw_econ":
			_lab_econ()
		"tltw_branch":
			_lab_branch()
		"tltw_work":
			_lab_work(game.players_by_peer.get(1))
		"tltw_races":
			_lab_races()
		"tltw_sfx":
			_lab_sfx()
		"tltw_race_pick":
			_lab_race_pick()
		"tltw_3v3", "tltw_match", "tltw_match6":
			if OS.has_environment("TLTW_DEBUG") and fmod(_clock * _pace, 30.0) < dt * _pace:
				var g: Array = []
				for x in slots:
					if x != null:
						g.append("%d/%d/%d" % [int(x.gold), x.inc, towers_in(x.L)])
				print("DBG %.1fmin lives=%s pests=%d leaks=%s kills=%s wave=%d  gold/inc/towers=%s" % [_clock * _pace / 60.0, tlives, creeps.size(), team_leaks, team_kills, _wave_n, " ".join(PackedStringArray(g))])
			if _winner >= 0 or _clock * _pace > 3600.0:
				var tw := [0, 0]
				var lv := [0, 0]
				for key in towers:
					var x: Dictionary = towers[key]
					tw[x.L / MAX_LANES] += 1
					lv[x.L / MAX_LANES] += x.lvl
				var inc := [0, 0]
				for s in slots:
					if s != null:
						inc[s.L / MAX_LANES] += s.inc
				lab_m["winner"] = _final_winner()
				lab_m["by"] = "lives" if _winner >= 0 else "time"
				lab_m["lives"] = tlives.duplicate()
				lab_m["towers"] = tw
				lab_m["tower_levels"] = lv
				lab_m["income"] = inc
				lab_m["kills"] = team_kills.duplicate()
				lab_m["leaks"] = team_leaks.duplicate()
				lab_m["sent"] = sent_gold.values().reduce(func(a, b): return a + b, 0)
				lab_m["waves"] = _wave_n
				lab_m["pressure"] = pressure.duplicate()
				lab_m["peak_pests"] = peak_creeps
				lab_m["game_min"] = snappedf(_clock * _pace / 60.0, 0.1)
				var rs: Array = []
				for s in slots:
					if s != null:
						rs.append(int(s.race))
				lab_m["races"] = rs
				lab_m["race_kills"] = race_kills
				# No clock (owner, 2026-12-03): the match has to end by flamingos, in a sensible time.
				lab_m["ok"] = _winner >= 0 and _winner < 2 and tw[0] > 10 and tw[1] > 10 and team_kills[0] + team_kills[1] > 50 \
					and _clock * _pace <= 40.0 * 60.0
				_lab_done = true
				lab_report()
		"tltw_net":
			if _lab_clk < 20.0:
				_netb = 0
			elif _lab_clk >= 80.0:
				lab_m["bytes_s"] = int(_netb / (_lab_clk - 20.0))
				lab_m["pests"] = creeps.size()
				lab_m["towers"] = towers.size()
				lab_m["ok"] = creeps.size() > 10 and int(lab_m.bytes_s) < 11000 and int(lab_m.get("state_max", 0)) > 0 and int(lab_m.state_max) < STATE_MAX and int(lab_m.get("snap_max", 0)) < STATE_MAX
				_lab_finish()
		"tltw_6v6":
			lab_m["_n"] = lab_m.get("_n", 0) + 1
			if _lab_clk >= 90.0:
				lab_m["avg_ms"] = float(lab_m.get("_us", 0)) / 1000.0 / maxf(1.0, float(lab_m._n))
				lab_m["yards"] = slots.filter(func(s): return s != null).size()
				lab_m["peak_pests"] = peak_creeps
				lab_m["ents"] = game.entities.size()
				lab_m["towers"] = towers.size()
				lab_m["snap_bytes"] = creeps.size() * 10
				lab_m["ok"] = slots.filter(func(s): return s != null).size() == 2 * MAX_LANES and peak_creeps > 50 and lab_m.avg_ms < 8.0 and int(lab_m.get("state_max", 0)) > 0 and int(lab_m.state_max) < STATE_MAX and int(lab_m.get("snap_max", 0)) < STATE_MAX
				_lab_done = true
				lab_report()


## tltw_net: what one client receives from the mode (state + pests + deaths), bytes/s (labs only).
var _netb := 0


func _nb(args: Array) -> void:
	if Net.lab == "tltw_net":
		_netb += var_to_bytes(args).size()


## tltw_sfx: the sounds, counted on the host's client side (ltw_sfx.gd): towers fire and land, pests pop
## (gold tick in your yard), the boss walks in (whistle), it gets in (your leak alarm + the flamingo squeak),
## a wave starts, a payout, research done, HELP A NEIGHBOR's till for giver and neighbor.
func _lab_sfx() -> void:
	var s = _host_slot()
	if s == null:
		return
	var L: int = s.L
	match _lab_phase:
		0:
			if _lab_clk < 0.5:
				return
			_lab_phase = 1
			s.gold = 99999.0
			for item in _plan():
				_build(s, L, item[1] * COLS + item[0], item[2])
			lab_m["research"] = _research(s, 2)
			s.res_t[2] = 1.0
			for n in 4:
				_queue(L, 0, 1, 0, 0.5)
			var boss := -1
			for k in CREEPS.size():
				if CREEPS[k].get("boss", false) and boss < 0:
					boss = k
			_queue(L, boss, 1, 0, 40.0)   # (tough enough to get in)
			_wave_t = 0.0
			_waves_tick(0.0)
			_inc_t = 2.0
			lab_m["gift"] = _hoa(s, L / MAX_LANES, 3)
			s.gold = 0.0
			_lab_x["t0"] = _lab_clk
			_lab_x["fl0"] = tlives[L / MAX_LANES]
		1:
			var t: float = _lab_clk - float(_lab_x.t0)
			if t > 120.0 or (t > 6.0 and lane_n[L] == 0 and lane_q[L].is_empty() and tlives[L / MAX_LANES] < int(_lab_x.fl0)):
				_lab_phase = 2
				var sfx := {}
				for e in ["ltw_water", "ltw_impact", "ltw_fire", "ltw_zap", "ltw_toxic", "ltw_hit", "ltw_splash", "splash", "ltw_pop", "ltw_gold",
						"ltw_leak", "ltw_flamingo", "whistle", "ltw_wave", "ltw_income", "ltw_research", "cash"]:
					sfx[e] = int(Audio.tally.get(e, 0))
				lab_m["sfx"] = sfx
				lab_m["flamingos_lost"] = int(_lab_x.fl0) - tlives[L / MAX_LANES]
				lab_m["leaks_in_yard"] = int(leaks_in.get(s.pid, 0))
				lab_m["t"] = t
				var fired: int = sfx.ltw_water + sfx.ltw_impact + sfx.ltw_fire + sfx.ltw_zap + sfx.ltw_toxic
				lab_m["ok"] = lab_m.research == "" and lab_m.gift == "" and fired >= 3 and sfx.ltw_pop >= 1 and sfx.ltw_gold >= 1 \
					and sfx.ltw_leak >= 1 and sfx.ltw_flamingo >= 1 and sfx.whistle >= 1 and sfx.ltw_wave >= 1 and sfx.ltw_income >= 1 \
					and sfx.ltw_research >= 1 and sfx.cash >= 1
				_lab_finish()


func _lab_finish() -> void:
	_lab_done = true
	lab_report()


func _host_slot():
	return _slot_of(1)


func _lab_path() -> void:
	if _lab_phase == 0 and _lab_clk > 0.5:
		_lab_phase = 1
		var s: Dictionary = _host_slot()
		s.gold = 99999.0
		var L: int = s.L
		# A full wall across row 8: the seventh piece must be refused.
		var refused := 0
		var ok := 0
		for c in COLS:
			if _build(s, L, 8 * COLS + c, 0) == "":
				ok += 1
			else:
				refused += 1
		lab_m["wall_built"] = ok
		lab_m["wall_refused"] = refused
		# Clear it, then a serpentine maze (bot plan, hoses only so nothing dies fast).
		for c in COLS:
			var key: int = L * N + 8 * COLS + c
			if towers.has(key):
				_sell(s, key)
		for item in _plan():
			_build(s, L, item[1] * COLS + item[0], 0)
		var d: PackedInt32Array = dist[L]
		var longest := 0
		for c in COLS:
			longest = maxi(longest, d[c])
		lab_m["maze_steps"] = longest
		lab_m["towers"] = towers_in(L)
		# Tough gnomes walk it.
		for n in 5:
			_queue(L, 0, 1, 0, 1000.0)
		_lab_x["L"] = L
		_lab_x["t0"] = _lab_clk
	if _lab_phase == 1:
		var L: int = _lab_x.L
		# Mid-walk, try to wall a pest in: refused.
		if not _lab_x.has("trap") and lane_n[L] > 0:
			for id in creeps:
				var cr: Dictionary = creeps[id]
				if cr.L == L and cr.wc >= 0 and cr.wc / COLS > 3:
					_lab_x["trap"] = _build(_host_slot(), L, cr.wc, 0)
					break
		if team_leaks[0] >= 5 or _lab_clk - _lab_x.t0 > 120.0:
			lab_m["leaked"] = team_leaks[0]
			lab_m["walk_s"] = snappedf(_lab_clk - _lab_x.t0, 0.1)
			lab_m["trap_refused"] = str(_lab_x.get("trap", "none"))
			lab_m["ok"] = lab_m.wall_refused >= 1 and lab_m.wall_built == COLS - 1 and team_leaks[0] == 5 and lab_m.maze_steps > 40 \
				and str(lab_m.trap_refused) != "" and lab_m.walk_s > 25.0
			_lab_finish()


## tltw_build: the build rules through the server requests: your own yard and a teammate's yard are
## fine, the enemy's is refused; a teammate may upgrade your tower but not sell it; towers belong to the
## yard, so whoever takes the yard over can sell them (games review 3.12 S1).
func _lab_build(host) -> void:
	if host == null or _lab_phase != 0 or _lab_clk < 0.8:
		return
	_lab_phase = 1
	var s: Dictionary = _host_slot()
	s.gold = 1000.0
	var L: int = s.L
	var mate: int = L + 1 if slots[L + 1] != null and (L + 1) / MAX_LANES == L / MAX_LANES else L - 1
	var enemy: int = (1 - L / MAX_LANES) * MAX_LANES + L % MAX_LANES
	var a := LtwHud.A_BUILD
	lab_m["own"] = _srv_req(1, a + 0, L * N + 8 * COLS + 1)
	lab_m["mate"] = _srv_req(1, a + 1, mate * N + 8 * COLS + 2)
	lab_m["enemy"] = _srv_req(1, a + 0, enemy * N + 8 * COLS + 1)
	var ms: Dictionary = slots[mate]
	ms.gold = 1000.0
	lab_m["mate_upgrades_mine"] = _srv_req(ms.pid, LtwHud.A_UPGRADE, L * N + 8 * COLS + 1) if ms.pid > 0 else _upgrade(ms, L * N + 8 * COLS + 1)
	var key := L * N + 8 * COLS + 1
	var before := towers.has(key)
	_sell(ms, key)
	lab_m["mate_cant_sell"] = towers.has(key) and before
	lab_m["level"] = int(towers[key].lvl) if towers.has(key) else 0
	# A takeover: the yard gets a new owner id; the tower is still the yard's.
	var old_pid: int = s.pid
	s.pid = -77
	_sell(s, key)
	lab_m["new_owner_sells"] = not towers.has(key)
	s.pid = old_pid
	lab_m["ok"] = lab_m.own == "" and lab_m.mate == "" and lab_m.enemy != "" and lab_m.mate_upgrades_mine == "" and lab_m.mate_cant_sell \
		and lab_m.level == 2 and lab_m.new_owner_sells
	_lab_finish()


func _lab_towers() -> void:
	if _lab_phase == 0 and _lab_clk > 0.5:
		_lab_phase = 1
		var s: Dictionary = _host_slot()
		s.gold = 99999.0
		var L: int = s.L
		for item in _plan():
			_build(s, L, item[1] * COLS + item[0], item[2])
		for key in towers.keys():
			if towers[key].k == 2:
				_upgrade(s, key)
		s.gold = 0.0
		var e := (1 - L / MAX_LANES) * MAX_LANES + L % MAX_LANES
		var sb: Dictionary = slots[e]
		sb.gold = 99999.0
		for k in [0, 0, 0, 1, 1, 0, 1]:
			_send(sb, e, k)
		_lab_x["L"] = L
		_lab_x["sent_n"] = lane_q[L].size()
		_lab_x["t0"] = _lab_clk
		# Drones in the second yard: one with only grills (can't hit air), one with hoses.
	if _lab_phase == 1:
		var L: int = _lab_x.L
		if (lane_n[L] == 0 and lane_q[L].is_empty()) or _lab_clk - _lab_x.t0 > 100.0:
			lab_m["sent"] = _lab_x.sent_n
			lab_m["killed"] = team_kills[0]
			lab_m["leaked"] = team_leaks[0]
			lab_m["bounty"] = int(_host_slot().gold)
			lab_m["towers"] = towers_in(L)
			_lab_phase = 2
			# Drone test: grills only vs hoses only in two fresh yards.
			var s2 = slots[1]
			var s3 = slots[2]
			if s2 == null or s3 == null:
				lab_m["ok"] = false
				_lab_finish()
				return
			s2.gold = 99999.0
			s3.gold = 99999.0
			for c in COLS:
				if c != 3:
					_build(s2, 1, 8 * COLS + c, 2)
					_build(s3, 2, 8 * COLS + c, 0)
					_upgrade(s3, 2 * N + 8 * COLS + c)
			for n in 4:
				_queue(1, 3, 1, 0, 0.4)
				_queue(2, 3, 1, 0, 0.4)
			_lab_x["t1"] = _lab_clk
			_lab_x["k0"] = team_kills[0]
			_lab_x["l0"] = team_leaks[0]
	if _lab_phase == 2:
		if (lane_n[1] + lane_n[2] == 0 and lane_q[1].is_empty() and lane_q[2].is_empty()) or _lab_clk - _lab_x.t1 > 60.0:
			lab_m["drone_kills_hoses"] = int(kills.get(slots[2].pid, 0))
			lab_m["drone_kills_grills"] = int(kills.get(slots[1].pid, 0))
			lab_m["drones_leaked"] = team_leaks[0] - int(_lab_x.l0)
			lab_m["ok"] = lab_m.killed >= lab_m.sent * 0.8 and lab_m.leaked <= lab_m.sent * 0.2 and lab_m.drone_kills_grills == 0 and lab_m.drone_kills_hoses >= 3
			_lab_finish()


func _lab_econ() -> void:
	if _lab_phase == 0 and _lab_clk > 0.5:
		_lab_phase = 1
		var s: Dictionary = _host_slot()
		var L: int = s.L
		var t: int = L / MAX_LANES
		var e: int = (1 - t) * MAX_LANES + L % MAX_LANES
		s.gold = 9999.0
		var n := 0
		for i in 16:
			if _send(s, L, 0) == "":
				n += 1
		lab_m["gnome_sends"] = n
		lab_m["refused"] = _send(s, L, 0)
		lane_q[e].clear()
		# A leak from this team into the enemy yard: the enemy loses a flamingo, this team gets one back.
		tlives[t] = max_lives[t] - 3
		var t0 := [tlives[0], tlives[1]]
		_spawn_creep(e, 1, t, s.pid, 1.0)
		var cr: Dictionary = creeps[_next_id - 1]
		cr.exit = true
		cr.wx = cr.x
		cr.z = GRID_BOT + 0.5
		cr.wz = GRID_BOT + 0.6
		_lab_x["t0"] = t0
		_lab_x["t"] = t
		_lab_x["clk"] = _lab_clk
		# Damage types: 100 fire into a raccoon (fur x1.6) and a gnome (ceramic x0.7).
		_spawn_creep(L, 1, 2, 0, 10.0)
		var rc: Dictionary = creeps[_next_id - 1]
		_hurt(rc, 100.0, 0, "fire")
		lab_m["fire_vs_fur"] = int(rc.mx - rc.hp)
		_spawn_creep(L, 0, 2, 0, 10.0)
		var gn: Dictionary = creeps[_next_id - 1]
		_hurt(gn, 100.0, 0, "fire")
		lab_m["fire_vs_ceramic"] = int(gn.mx - gn.hp)
	elif _lab_phase == 1 and _lab_clk - float(_lab_x.clk) > 2.0:
		var t: int = _lab_x.t
		lab_m["stock_refilled"] = int(_host_slot().stock[0])
		lab_m["my_team"] = tlives[t] - int(_lab_x.t0[t])
		lab_m["their_team"] = tlives[1 - t] - int(_lab_x.t0[1 - t])
		lab_m["ok"] = lab_m.gnome_sends == 15 and str(lab_m.refused).begins_with("out of stock") and lab_m.stock_refilled >= 1 \
			and lab_m.my_team == 1 and lab_m.their_team == -1 and lab_m.fire_vs_fur == 160 and lab_m.fire_vs_ceramic == 70
		_lab_finish()


func _lab_pest(L: int, k: int, at: Vector2) -> Dictionary:
	_spawn_creep(L, k, 2, 0, 10.0)
	var cr: Dictionary = creeps[_next_id - 1 if _next_id > 1 else 65000]
	cr.x = at.x
	cr.z = at.y
	cr.wx = at.x
	cr.wz = at.y
	return cr


## tltw_work: WC3 construction and group orders in Team LTW. A new grill is a construction site for
## BUILD_T (scaffold on its prop, it doesn't shoot a pest beside it), then shoots; cancelling a
## construction or an upgrade gives whoever paid all of it back; an upgrade lands after UP_T. Through the
## HUD: a drag box over a wall of hoses selects them, 1 upgrades all of them in one request, 2 2 sells
## them; a double-click on a grill selects both grills.
func _lab_work(host) -> void:
	var s = _host_slot()
	if s == null or host == null or _ui == null:
		if _lab_clk > 6.0 and not _lab_done:
			lab_m["ok"] = false
			lab_m["why"] = "no slot / HUD"
			_lab_done = true
			lab_report()
		return
	var L: int = s.L
	var x: Dictionary = _lab_x
	var t := _lab_clk - float(x.get("t", 0.0))
	var step := func(n: int) -> void:
		_lab_phase = n
		x["t"] = _lab_clk
	var c1 := 3 * COLS + 3
	var k1 := L * N + c1
	var row := 9
	match _lab_phase:
		0:
			if _lab_clk > 0.8:
				s.gold = 3000.0
				_build(s, L, c1, 2)
				var tw: Dictionary = towers[k1]
				lab_m["site_busy"] = is_busy(tw) and int(tw.busy) == 1 and grid[L][c1] == 3
				var cp := _cell_xz(L, c1 + 1)
				x["g"] = _lab_pest(L, 0, cp)
				x["hp0"] = float(x.g.hp)
				x.g.spd = 0.0   # (it stands next to the site)
				_build(s, L, c1 + 2, 1)
				var g0: float = s.gold
				_sell(s, L * N + c1 + 2)
				lab_m["cancel_build_refund"] = int(s.gold - g0)
				lab_m["cancel_build_gone"] = grid[L][c1 + 2] == 0 and not towers.has(L * N + c1 + 2)
				step.call(1)
		1:
			var g: Dictionary = x.g
			if t > 0.6 and not x.has("seen"):
				x["seen"] = true
				lab_m["client_sees_busy"] = _busy(k1) == 1
			if t > BUILD_T - 0.4 and not x.has("mid"):
				x["mid"] = true
				lab_m["no_fire_while_building"] = creeps.has(g.id) and float(g.hp) >= float(x.hp0)
			if t > BUILD_T + 1.0:
				lab_m["built_then_fires"] = not is_busy(towers[k1]) and (not creeps.has(g.id) or float(g.hp) < float(x.hp0))
				if creeps.has(g.id):
					_remove_creep(g, false)
				lab_m["up_started"] = _upgrade(s, k1) == "" and int(towers[k1].busy) == 2 and int(towers[k1].lvl) == 1
				lab_m["up_twice"] = _upgrade(s, k1)
				var g0: float = s.gold
				_srv_req(1, LtwHud.A_SELL, k1)
				lab_m["cancel_up_refund"] = int(s.gold - g0)
				lab_m["cancel_up_kept"] = towers.has(k1) and int(towers[k1].lvl) == 1 and not is_busy(towers[k1])
				_upgrade(s, k1)
				step.call(2)
		2:
			if t > 0.5 and not x.has("up_mid"):
				x["up_mid"] = true
				lab_m["up_level_during"] = int(towers[k1].lvl)
			if t > float(UP_T[2]) + 0.4:
				lab_m["up_level_after"] = int(towers[k1].lvl)
				lab_m["up_spent"] = int(towers[k1].spent)
				_build_now = true
				for col in range(1, 7):
					_build(s, L, row * COLS + col, 0)
				_build(s, L, 12 * COLS + 3, 2)
				_upgrade(s, L * N + 12 * COLS + 3)   # (level 2, like the first grill: a double-click selects both)
				_build_now = false
				_ui.look_at_world(_cell_pos(L, row * COLS + 3))
				step.call(3)
		3:
			if t > 1.2:
				var a := _lab_screen(L, row * COLS + 1) + Vector2(-25, -25)
				var b := _lab_screen(L, row * COLS + 6) + Vector2(25, 25)
				_lab_drag(a, b)
				step.call(4)
		4:
			if t > 0.4:
				lab_m["box_selected"] = _many.size()
				lab_m["box_kind"] = int(_occ[_sel][2]) if _sel >= 0 and _occ.has(_sel) else -1
				x["g1"] = s.gold
				_lab_key(KEY_1)
				step.call(5)
		5:
			if t > 0.3:
				var n := 0
				for col in range(1, 7):
					var tw = towers.get(L * N + row * COLS + col)
					if tw != null and int(tw.get("busy", 0)) == 2:
						n += 1
				lab_m["group_upgrading"] = n
				lab_m["group_paid"] = int(float(x.g1) - s.gold)
				step.call(6)
		6:
			if t > float(UP_T[2]) + 0.6:
				var n := 0
				for col in range(1, 7):
					var tw = towers.get(L * N + row * COLS + col)
					if tw != null and int(tw.lvl) == 2:
						n += 1
				lab_m["group_level2"] = n
				lab_m["still_selected"] = _many.size()
				_lab_key(KEY_2)
				step.call(7)
		7:
			if t > 0.3:
				_lab_key(KEY_2)
				step.call(8)
		8:
			if t > 0.5:
				var n := 0
				for col in range(1, 7):
					if grid[L][row * COLS + col] != 0:
						n += 1
				lab_m["group_left_after_sell"] = n
				var p := _lab_screen(L, 12 * COLS + 3)
				_ui.look_at_world(_cell_pos(L, 12 * COLS + 3))
				step.call(9)
		9:
			if t > 0.8:
				var p := _lab_screen(L, 12 * COLS + 3)
				_lab_mouse(p)
				_lab_mouse(p, MOUSE_BUTTON_LEFT, false, true)
				step.call(10)
		10:
			if t > 0.4:
				lab_m["dbl_selected"] = _many.size()
				lab_m["ok"] = lab_m.site_busy and lab_m.cancel_build_refund == TOWERS[1].cost[0] and lab_m.cancel_build_gone and lab_m.client_sees_busy \
					and lab_m.no_fire_while_building and lab_m.built_then_fires and lab_m.up_started and str(lab_m.up_twice) == "already upgrading" \
					and lab_m.cancel_up_refund == TOWERS[2].cost[1] and lab_m.cancel_up_kept and lab_m.up_level_during == 1 and lab_m.up_level_after == 2 \
					and lab_m.up_spent == TOWERS[2].cost[0] + TOWERS[2].cost[1] and lab_m.box_selected == 6 and lab_m.box_kind == 0 \
					and lab_m.group_upgrading == 6 and lab_m.group_paid == 6 * TOWERS[0].cost[1] and lab_m.group_level2 == 6 and lab_m.still_selected == 6 \
					and lab_m.group_left_after_sell == 0 and lab_m.dbl_selected == 2
				_lab_done = true
				lab_report()


## A mouse drag (LMB down at a, moves, up at b), through Input like a real one (labs).
func _lab_drag(a: Vector2, b: Vector2) -> void:
	var ft := get_viewport().get_final_transform()
	var pts := [a, a.lerp(b, 0.3), a.lerp(b, 0.7), b]
	for j in pts.size():
		var p: Vector2 = ft * pts[j]
		var mv := InputEventMouseMotion.new()
		mv.position = p
		mv.global_position = p
		mv.button_mask = MOUSE_BUTTON_MASK_LEFT if j > 0 else 0
		Input.parse_input_event(mv)
		if j == 0 or j == pts.size() - 1:
			var e := InputEventMouseButton.new()
			e.button_index = MOUSE_BUTTON_LEFT
			e.position = p
			e.global_position = p
			e.pressed = j == 0
			Input.parse_input_event(e)


func _lab_branch() -> void:
	var s = _host_slot()
	if s == null:
		return
	var L: int = s.L
	var kz: int = L * N + 8 * COLS + 3
	var kt: int = L * N + 3 * COLS + 3
	var kh: int = L * N + 13 * COLS + 3
	if _lab_phase == 0 and _lab_clk > 0.5:
		_lab_phase = 1
		s.gold = 9999.0
		for e in [[kz, 2], [kt, 3], [kh, 0]]:
			_build(s, L, int(e[0]) % N, e[1])
			_upgrade(s, e[0])
			_upgrade(s, e[0])
		lab_m["before_research"] = _upgrade(s, kz, 1)
		lab_m["research"] = _srv_req(1, A_RESEARCH + 2, 0)
		lab_m["again"] = _research(s, 2)
		_research(s, 3)
		_research(s, 0)
		for k in TOWERS.size():
			if int(s.res[k]) == 1:
				s.res_t[k] = 0.1
		_lab_x["clk"] = _lab_clk
	elif _lab_phase == 1 and _lab_clk - float(_lab_x.clk) > 0.6:
		_lab_phase = 2
		lab_m["researched"] = [s.res[2], s.res[3], s.res[0]]
		lab_m["branch_req"] = _srv_req(1, LtwHud.A_UPGRADE, kz + 2 * MAX_LANES * N)
		_upgrade(s, kt, 0)
		_upgrade(s, kh, 1)
		lab_m["levels"] = [towers[kz].lvl, towers[kt].lvl, towers[kh].lvl]
		lab_m["names"] = [_ts(2, towers[kz].lvl).name, _ts(3, towers[kt].lvl).name, _ts(0, towers[kh].lvl).name]
		lab_m["maxed"] = _upgrade(s, kz, 0)
		for key in towers:
			towers[key].cd = 9.0
		# Zapper: 2 raccoons + a drone next to it, one shot.
		var at: Vector2 = towers[kz].pos
		var ps := [_lab_pest(L, 1, at + Vector2(1.2, 0)), _lab_pest(L, 1, at + Vector2(-1.2, 0)), _lab_pest(L, 3, at + Vector2(0, 1.2))]
		towers[kz].cd = 0.0
		_towers_tick(0.016)
		var hurt := 0
		for cr in ps:
			if not creeps.has(cr.id) or cr.hp < cr.mx:
				hurt += 1
			_remove_creep(cr, false)
		lab_m["zapped"] = hurt
		towers[kz].cd = 9.0
		# Bounce house: two gnomes in range both fly back.
		var bt: Vector2 = towers[kt].pos
		var g1 := _lab_pest(L, 0, bt + Vector2(0, 1.0))
		var g2 := _lab_pest(L, 0, bt + Vector2(0.8, 1.0))
		towers[kt].cd = 0.0
		_towers_tick(0.016)
		lab_m["bounced"] = int(g1.b != null) + int(g2.b != null)
		_remove_creep(g1, false)
		_remove_creep(g2, false)
		towers[kt].cd = 9.0
		# Soaker cannon: a mower gets chilled.
		var m := _lab_pest(L, 2, towers[kh].pos + Vector2(1.2, 0))
		towers[kh].cd = 0.0
		_towers_tick(0.016)
		lab_m["chilled"] = m.slow_t > 0.0 and m.slow_f > 0.3
		_remove_creep(m, false)
		lab_m["ok"] = lab_m.before_research == "research it first" and lab_m.research == "" and lab_m.again != "" and lab_m.researched == [2, 2, 2] \
			and lab_m.branch_req == "" and lab_m.levels == [5, 4, 5] and lab_m.maxed == "maxed" and lab_m.zapped == 3 and lab_m.bounced == 2 and lab_m.chilled
		_lab_finish()


## tltw_send: sends and the HOA board from the command card (no pads): a send from your own patio lands
## in the yard across; standing in a teammate's yard it lands across from THAT yard; a BLOCK PARTY chip
## from the card fills every enemy yard once teammates cover the rest; HOA prices scale with team size.
func _lab_send(host) -> void:
	if host == null:
		return
	var s: Dictionary = _host_slot()
	var L: int = s.L
	var t: int = L / MAX_LANES
	var e: int = (1 - t) * MAX_LANES + L % MAX_LANES
	var mate: int = L + 1 if slots[L + 1] != null and (L + 1) / MAX_LANES == t else L - 1
	var me2: int = (1 - t) * MAX_LANES + mate % MAX_LANES
	match _lab_phase:
		0:
			if _lab_clk > 0.6:
				_lab_phase = 1
				s.gold = 500.0
				_lab_x["inc0"] = s.inc
				respawn(host, Vector3(_lane_x(L), 1.2, PATIO_Z + 1.4))
				_lab_x["t"] = _lab_clk
		1:
			if _lab_clk - float(_lab_x.t) > 0.5:
				_lab_phase = 2
				_srv_req(1, LtwHud.A_SEND + 1, 0)
				lab_m["income_up"] = s.inc - int(_lab_x.inc0)
				lab_m["across"] = lane_q[e].size() + lane_n[e]
				respawn(host, Vector3(_lane_x(mate), 1.2, GRID_TOP + 6.0))
				_lab_x["t"] = _lab_clk
		2:
			if _lab_clk - float(_lab_x.t) > 0.5:
				_lab_phase = 3
				_srv_req(1, LtwHud.A_SEND + 0, 0)
				lab_m["across_mate"] = lane_q[me2].size() + lane_n[me2]
				lab_m["log"] = lane_log[me2].duplicate()
				# Block party: the host chips in from the card (anywhere), teammates cover the rest.
				_clock = maxf(_clock, PARTY_AT_UNLOCK + 1.0)
				_lab_x["inc1"] = s.inc
				lab_m["chip"] = _srv_req(1, LtwHud.A_HOA + 2, 0)
				lab_m["party_chip"] = hoa_fund[t][2]
				for x in slots:
					if x != null and x != s and x.L / MAX_LANES == t:
						x.gold = 500.0
						while hoa_fund[t][2] > 0 and _hoa(x, t, 2) == "":
							pass
				var filled := 0
				for i in MAX_LANES:
					var EL := (1 - t) * MAX_LANES + i
					if slots[EL] != null and lane_q[EL].size() + lane_n[EL] >= 7:
						filled += 1
				lab_m["party_yards"] = filled
				lab_m["host_income_party"] = s.inc - int(_lab_x.inc1)
				lab_m["price_3"] = hoa_price(PARTY_COST, 3)
				lab_m["price_6"] = hoa_price(PARTY_COST, 6)
				lab_m["price_1"] = hoa_price(PARTY_COST, 1)
				lab_m["ok"] = lab_m.income_up == CREEPS[1].inc and lab_m.across == CREEPS[1].n and lab_m.across_mate == CREEPS[0].n and lab_m.chip == "" \
					and lab_m.party_chip == CHIP and filled == team_size and lab_m.host_income_party >= 1 \
					and lab_m.price_3 == PARTY_COST and lab_m.price_6 == PARTY_COST * 2 and lab_m.price_1 == 60
				_lab_finish()


## Presses a key (or a pad button) the way a player would: through Input, so the HUD's own handler runs.
func _lab_key(code: int, pad := false) -> void:
	for down in [true, false]:
		var e: InputEvent
		if pad:
			e = InputEventJoypadButton.new()
			e.button_index = code
		else:
			e = InputEventKey.new()
			e.physical_keycode = code
		e.pressed = down
		Input.parse_input_event(e)


## A mouse click (or just a move, button 0) at a screen point, through Input like a real one.
func _lab_mouse(at: Vector2, button := MOUSE_BUTTON_LEFT, shift := false, dbl := false) -> void:
	at = get_viewport().get_final_transform() * at   # (events arrive in window pixels)
	var mv := InputEventMouseMotion.new()
	mv.position = at
	mv.global_position = at
	Input.parse_input_event(mv)
	if button == 0:
		return
	for down in [true, false]:
		var ev := InputEventMouseButton.new()
		ev.button_index = button
		ev.position = at
		ev.global_position = at
		ev.shift_pressed = shift
		ev.double_click = dbl and down
		ev.pressed = down
		Input.parse_input_event(ev)


func _lab_screen(L: int, ci: int) -> Vector2:
	var cam := get_viewport().get_camera_3d()
	return cam.unproject_position(_cell_pos(L, ci)) if cam != null else Vector2(-1, -1)


## tltw_keys: the RTS controls end to end through the HUD: 2 picks a sprinkler, a click builds it, a
## click selects it, 1 upgrades it, 2 2 sells it; 1 + Shift-clicks build two hoses and keep placing, RMB
## cancels; 8 sends raccoons; = opens the HOA BOARD page and 7 chips in for water pressure; a controller
## walks the card with D-pad right and sends gnomes with {use}.
func _lab_keys(host) -> void:
	if host == null or _ui == null:
		return
	var s: Dictionary = _host_slot()
	var L: int = s.L
	var e: int = (1 - L / MAX_LANES) * MAX_LANES + L % MAX_LANES
	var t: int = L / MAX_LANES
	var ci := 8 * COLS + 3
	var c2 := 8 * COLS + 0
	var c3 := 8 * COLS + 1
	var key := L * N + ci
	var x: Dictionary = _lab_x
	var dt := _lab_clk - float(x.get("t", 0.0))
	var step := func(n: int) -> void:
		_lab_phase = n
		x["t"] = _lab_clk
	match _lab_phase:
		0:
			if _lab_clk > 0.8:
				s.gold = 1000.0
				_ui.look_at_world(_cell_pos(L, ci))
				step.call(1)
		1:
			if dt > 1.0:
				_lab_key(KEY_2)
				step.call(2)
		2:
			if dt > 0.3:
				lab_m["placing"] = _ui.placing == LtwHud.A_BUILD + 1
				_lab_mouse(_lab_screen(L, ci), 0)
				step.call(3)
		3:
			if dt > 0.3:
				lab_m["ghost_green"] = bool(_ui._ghost.get("ok", false))
				_lab_mouse(_lab_screen(L, ci))
				step.call(4)
		4:
			if dt > 0.6:
				var tw = towers.get(key)
				lab_m["built"] = TOWERS[tw.k].id if tw != null else "none"
				_lab_mouse(_lab_screen(L, ci))
				step.call(5)
		5:
			if dt > 0.4:
				lab_m["selected"] = _sel == key
				_lab_key(KEY_1)
				step.call(6)
		6:
			if dt > 0.5:
				var tw = towers.get(key)
				lab_m["level"] = tw.lvl if tw != null else 0
				step.call(7)
		7:
			if dt > 0.5:   # (the selected prop got respawned by the upgrade: wait for _occ)
				_lab_key(KEY_2)
				x["sold_after_1"] = not towers.has(key)
				step.call(8)
		8:
			if dt > 0.3:
				_lab_key(KEY_2)
				step.call(9)
		9:
			if dt > 0.5:
				lab_m["sold"] = not towers.has(key) and not bool(x.sold_after_1)
				_lab_key(KEY_1)
				step.call(10)
		10:
			if dt > 0.3:
				_lab_mouse(_lab_screen(L, c2), MOUSE_BUTTON_LEFT, true)
				step.call(11)
		11:
			if dt > 0.6:
				_lab_mouse(_lab_screen(L, c3), MOUSE_BUTTON_LEFT, true)
				step.call(12)
		12:
			if dt > 0.6:
				lab_m["shift_built"] = int(towers.has(L * N + c2)) + int(towers.has(L * N + c3))
				lab_m["still_placing"] = _ui.placing == LtwHud.A_BUILD
				_lab_mouse(_lab_screen(L, ci), MOUSE_BUTTON_RIGHT)
				step.call(13)
		13:
			if dt > 0.3:
				lab_m["rmb_cancel"] = _ui.placing == -1
				x["inc0"] = s.inc
				x["q0"] = lane_q[e].size() + lane_n[e]
				_lab_key(KEY_8)
				step.call(14)
		14:
			if dt > 0.5:
				lab_m["send_income"] = s.inc - int(x.inc0)
				lab_m["send_pests"] = lane_q[e].size() + lane_n[e] - int(x.q0)
				_lab_key(KEY_EQUAL)
				step.call(15)
		15:
			if dt > 0.4:
				lab_m["hoa_page"] = _page == 1
				x["f0"] = hoa_fund[t][0]
				_lab_key(KEY_7)
				step.call(16)
		16:
			if dt > 0.5:
				lab_m["chipped"] = hoa_fund[t][0] - int(x.f0)
				_lab_key(KEY_EQUAL)   # BACK to the sends
				step.call(17)
		17:
			if dt > 0.4:
				lab_m["back"] = _page == 0
				x["inc1"] = s.inc
				x["k"] = 0
				step.call(18)
		18:
			# Controller: D-pad right walks the card (0, 1, 2, 3, 5 = RESEARCH, then the gnomes: slot 4 is empty).
			if dt > 0.15:
				x["t"] = _lab_clk
				_lab_key(JOY_BUTTON_DPAD_RIGHT, true)
				x["k"] = int(x.k) + 1
				if int(x.k) >= 6:
					step.call(19)
		19:
			if dt > 0.3:
				lab_m["cursor"] = _cur_view - LtwHud.A_SEND
				_lab_key(JOY_BUTTON_X, true)
				step.call(20)
		20:
			if dt > 0.5:
				lab_m["pad_send_income"] = s.inc - int(x.inc1)
				_lab_key(JOY_BUTTON_LEFT_STICK, true)   # L-stick click folds the YARDS board (B)
				step.call(21)
		21:
			if dt > 0.3:
				lab_m["l3_folds"] = not _ui._board_open and "(L3)" in str(_ui._board_head[0].text)
				_lab_key(JOY_BUTTON_LEFT_STICK, true)
				step.call(22)
		22:
			if dt > 0.3:
				lab_m["l3_unfolds"] = _ui._board_open
				lab_m["ok"] = lab_m.l3_folds and lab_m.l3_unfolds and lab_m.placing and lab_m.ghost_green and lab_m.built == "sprinkler" and lab_m.selected and lab_m.level == 2 and lab_m.sold \
					and lab_m.shift_built == 2 and lab_m.still_placing and lab_m.rmb_cancel and lab_m.send_income == CREEPS[1].inc \
					and lab_m.send_pests == CREEPS[1].n and lab_m.hoa_page and lab_m.chipped == CHIP and lab_m.back and lab_m.cursor == 0 \
					and lab_m.pad_send_income == CREEPS[0].inc
				_lab_finish()


## tltw_ghost: the ghost is green on a free square of your own or a teammate's yard and red (with the
## reason) in the enemy's yard, on a taken square, on a square that would close the path and when you
## can't pay; the server refuses the same things when asked directly, and rate-limits a flood.
func _lab_ghost() -> void:
	if _ui == null:
		return
	var s: Dictionary = _host_slot()
	var L: int = s.L
	var t: int = L / MAX_LANES
	var mate: int = L + 1 if slots[L + 1] != null and (L + 1) / MAX_LANES == t else L - 1
	var enemy: int = (1 - t) * MAX_LANES + L % MAX_LANES
	var a := LtwHud.A_BUILD
	var x: Dictionary = _lab_x
	var dt := _lab_clk - float(x.get("t", 0.0))
	match _lab_phase:
		0:
			if _lab_clk > 0.8:
				s.gold = 1000.0
				for c in COLS - 1:
					_build(s, L, 8 * COLS + c, 0)   # a wall with one gap at the right edge
				_build(s, L, 12 * COLS + 2, 0)
				_lab_phase = 1
				x["t"] = _lab_clk
		1:
			if dt > 0.6:   # (_occ refreshes 4x a second)
				var g := {}
				g["free"] = _ui_ghost(a, _cell_pos(L, 3 * COLS + 3))
				g["mate"] = _ui_ghost(a, _cell_pos(mate, 3 * COLS + 3))
				g["enemy"] = _ui_ghost(a, _cell_pos(enemy, 3 * COLS + 3))
				g["taken"] = _ui_ghost(a, _cell_pos(L, 12 * COLS + 2))
				g["block"] = _ui_ghost(a, _cell_pos(L, 8 * COLS + COLS - 1))
				for k in g:
					lab_m["ghost_" + k] = [bool(g[k].get("ok", false)), str(g[k].get("why", ""))]
				lab_m["srv_block"] = _srv_req(1, a, L * N + 8 * COLS + COLS - 1)
				lab_m["srv_enemy"] = _srv_req(1, a, enemy * N + 3 * COLS + 3)
				lab_m["srv_bad"] = _srv_req(1, a, 99999)
				lab_m["srv_sell_empty"] = _srv_req(1, LtwHud.A_SELL, L * N + 3 * COLS + 3)
				s.gold = 3.0
				_lab_phase = 2
				x["t"] = _lab_clk
		2:
			if dt > 0.6:
				var g: Dictionary = _ui_ghost(a, _cell_pos(L, 3 * COLS + 3))
				lab_m["ghost_poor"] = [bool(g.get("ok", false)), str(g.get("why", ""))]
				lab_m["srv_poor"] = _srv_req(1, a, L * N + 3 * COLS + 3)
				_ui_ghost(-1, Vector3.INF)
				s.gold = 100000.0
				var slow := 0
				for k in 40:
					if _srv_req(1, LtwHud.A_SEND, 0) == "slow down":
						slow += 1
				lab_m["flood_dropped"] = slow
				var m: Dictionary = lab_m
				lab_m["ok"] = m.ghost_free[0] and m.ghost_mate[0] and not m.ghost_enemy[0] and not m.ghost_taken[0] and not m.ghost_block[0] and not m.ghost_poor[0] \
					and str(m.ghost_block[1]).contains("close") and str(m.ghost_poor[1]).contains("Need") and m.srv_block != "" and m.srv_enemy != "" and m.srv_bad != "" \
					and m.srv_sell_empty != "" and m.srv_poor != "" and slow >= 10 and slow <= 30 and grid[L][8 * COLS + COLS - 1] == 0
				_lab_finish()


## tltw_tips: hover tooltips through the HUD: over a tower, over a pest, over the minimap, over a card button.
func _lab_tips(host) -> void:
	if _ui == null or host == null:
		return
	var s: Dictionary = _host_slot()
	var L: int = s.L
	var ci := 8 * COLS + 3
	var pc := 12 * COLS + 3
	var x: Dictionary = _lab_x
	var dt := _lab_clk - float(x.get("t", 0.0))
	var step := func(n: int) -> void:
		_lab_phase = n
		x["t"] = _lab_clk
	if x.has("cid") and creeps.has(int(x.cid)):   # keep the pest standing still (and alive)
		var cr: Dictionary = creeps[int(x.cid)]
		var p2 := _cell_xz(L, pc)
		cr.x = p2.x
		cr.z = p2.y
		cr.hp = cr.mx
	match _lab_phase:
		0:
			if _lab_clk > 0.8:
				s.gold = 1000.0
				_build(s, L, ci, 2)
				_upgrade(s, L * N + ci)
				_ui.look_at_world(_cell_pos(L, ci))
				step.call(1)
		1:
			if dt > 1.0:
				_lab_mouse(_lab_screen(L, ci), 0)
				step.call(2)
		2:
			if dt > 0.3:
				lab_m["tower_tip"] = _ui._tip_title.text if _ui._tip.visible else ""
				_spawn_creep(L, 2, 1, 0, 50.0)
				x["cid"] = _next_id - 1
				step.call(3)
		3:
			if dt > 0.8 and _cv.has(int(x.cid)):
				var cam := get_viewport().get_camera_3d()
				_lab_mouse(cam.unproject_position((_cv[int(x.cid)].n as Node3D).position + Vector3.UP * 0.3), 0)
				step.call(4)
		4:
			if dt > 0.3:
				lab_m["pest_tip"] = _ui._tip_title.text if _ui._tip.visible else ""
				var mr: Rect2 = _ui._rect_of(_ui._map)
				var d: Dictionary = _map_data()
				var b: Rect2 = d.bounds
				var sz: Vector2 = _ui._map.size
				var sc := minf(sz.x / b.size.x, sz.y / b.size.y)
				var off: Vector2 = (sz - b.size * sc) * 0.5 - b.position * sc
				var enemy: int = (1 - L / MAX_LANES) * MAX_LANES + L % MAX_LANES
				x["enemy"] = enemy
				_lab_mouse(mr.position + (Vector2(_lane_x(enemy), 0.0) * sc + off) * _ui._s, 0)
				step.call(5)
		5:
			if dt > 0.3:
				lab_m["map_tip"] = _ui._tip_title.text if _ui._tip.visible else ""
				_lab_mouse(_ui._rect_of(_ui._cells[6].p).get_center(), 0)
				step.call(6)
		6:
			if dt > 0.3:
				lab_m["card_tip"] = _ui._tip_title.text if _ui._tip.visible else ""
				lab_m["card_cost"] = _ui._tip_cost.text
				lab_m["ok"] = str(lab_m.tower_tip).begins_with(TOWERS[2].name) and str(lab_m.pest_tip).begins_with("RIDING MOWER") \
					and str(lab_m.map_tip).begins_with(_owner_name(int(x.enemy))) and str(lab_m.card_tip).begins_with("SEND %d %s" % [CREEPS[0].n, CREEPS[0].name]) \
					and str(lab_m.card_cost) == "$%d" % CREEPS[0].cost
				_lab_finish()


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## Your own yard's patio.
func unstuck_point(p) -> Vector3:
	var s = _slot_of(p.peer_id)
	var L: int = s.L if s != null else teams.get(p.peer_id, 0) * MAX_LANES
	var x: float = _lane_x(L)
	return safe_spot(p, [Vector3(x, 1.2, PATIO_Z + 1.4), Vector3(x - 2.0, 1.2, PATIO_Z + 1.4), Vector3(x + 2.0, 1.2, PATIO_Z + 1.4)])


## Builder races in Team: five RED yards, one per race, each builds its maze (every role), upgrades to level 3,
## researches, takes both branches, and kills a mixed wave; every special shows up (poison / burn, stuns,
## paint, auras, gold).
func _lab_races() -> void:
	match _lab_phase:
		0:
			if _lab_clk < 0.5:
				return
			_lab_phase = 1
			for L in 5:
				var s = slots[L]
				s.race = L % Races.N
				s.gold = 99999.0
				var built := 0
				for item in _plan().slice(0, 30):
					if _build(s, L, item[1] * COLS + item[0], role_kind(int(s.race), item[2])) == "":
						built += 1
				for j in race_slots(int(s.race)):
					var has := false
					for key in towers:
						has = has or (towers[key].L == L and towers[key].k == kind_for(int(s.race), j))
					if not has:
						for ci in [15 * COLS + 1, 15 * COLS + 5, 0 * COLS + 1, 0 * COLS + 5]:
							if grid[L][ci] == 0 and _build(s, L, ci, kind_for(int(s.race), j)) == "":
								built += 1
								break
				var mine: Array = towers.keys().filter(func(key): return towers[key].L == L)
				for key in mine:
					_upgrade(s, key)
					_upgrade(s, key)
				_res_init(s)
				for j in race_slots(int(s.race)):
					s.res[kind_for(int(s.race), j)] = 2
				var branched := 0
				var n := 0
				for key in mine:
					if _upgrade(s, key, n % 2) == "":
						branched += 1
					n += 1
				_lab_x["built%d" % L] = built
				_lab_x["branched%d" % L] = branched
				_lab_x["towers%d" % L] = mine.size()
				s.gold = 0.0
				# Every tower fires once at a raccoon beside it (its specials get counted).
				for key in mine:
					for k2 in towers:
						towers[k2].cd = 9.0
					towers[key].cd = 0.0
					var cr := _lab_pest(L, 1, (towers[key].pos as Vector2) + Vector2(0.0, 1.0))
					_towers_tick(0.016)
					if creeps.has(cr.id):
						_remove_creep(cr, false)
				for k2 in towers:
					towers[k2].cd = 0.5
			race_kills.clear()
			_lab_x["lives"] = tlives[0]
			for L in 5:
				for k in [0, 1, 3, 2, 0, 5, 6, 8, 7, 1, 3]:
					for m in int(CREEPS[k].n):
						_queue(L, k, 1, 0, 1.5)
			_lab_x["t0"] = _lab_clk
		1:
			var left := 0
			for L in 5:
				left += lane_q[L].size() + lane_n[L]
			for L in 5:
				if int(_ts_gold(L)) > 0:
					_lab_x["gold%d" % int(slots[L].race)] = true
			for key in _aura:
				if towers.has(key) and towers[key].L < 5:
					_lab_x["aura%d" % int(slots[towers[key].L].race)] = true
			if (left == 0 and _lab_clk - float(_lab_x.t0) > 5.0) or _lab_clk - float(_lab_x.t0) > 150.0:
				_lab_phase = 2
				var rows: Array = []
				var ok := true
				for L in 5:
					var r: int = int(slots[L].race)
					var kl: int = int(race_kills.get(r, 0))
					rows.append("%s built %d branched %d kills %d" % [Races.RACES[r].id, _lab_x["built%d" % L], _lab_x["branched%d" % L], kl])
					ok = ok and int(_lab_x["built%d" % L]) >= 26 and int(_lab_x["branched%d" % L]) == int(_lab_x["towers%d" % L]) and kl >= 12
				lab_m["races"] = rows
				lab_m["lost"] = int(_lab_x.lives) - tlives[0]
				var sp := {}
				for key in ["dot", "stun", "amp", "aura", "gold", "slow", "chill"]:
					var have: Array = []
					for r in Races.N:
						if _lab_x.has("%s%d" % [key, r]):
							have.append(Races.RACES[r].id)
					sp[key] = have
				lab_m["specials"] = sp
				ok = ok and "garden" in sp.dot and "garden" in sp.gold and "garage" in sp.amp and "garage" in sp.aura \
					and "kitchen" in sp.dot and "kitchen" in sp.stun and "pool" in sp.aura and sp.slow.size() >= 4
				lab_m["ok"] = ok
				_lab_finish()


## Gold per payout from yard L's economy towers (labs).
func _ts_gold(L: int) -> int:
	var g := 0
	for key in towers:
		var tw: Dictionary = towers[key]
		if tw.L == L and tw.k >= 4 and not is_busy(tw):
			g += int(_ts(tw.k, tw.lvl).get("gold", 0))
	return g


## The race pick in Team: the clock and the waves wait; the card picks on keys and on a controller; bots
## pick by themselves; the pick ends once every human locked in; the card then builds that race's towers.
func _lab_race_pick() -> void:
	var s = _host_slot()
	var x: Dictionary = _lab_x
	match _lab_phase:
		0:
			if _lab_clk > 0.6 and s != null and _rcard != null and int(_cs.get("pick", -1)) >= 0:
				lab_m["picking"] = _picking
				lab_m["card_up"] = _rcard.visible
				_rcard.lab_key(KEY_RIGHT)
				lab_m["key_focus"] = _rcard.focus()
				_rcard.lab_pad(JOY_BUTTON_DPAD_RIGHT)
				lab_m["pad_focus"] = _rcard.focus()
				x["t"] = _lab_clk
				_lab_phase = 1
		1:
			if _lab_clk - float(x.t) > 5.0:
				lab_m["clock_waits"] = _clock < 0.5 and _wave_n == 0
				var bots_in := true
				for sl in slots:
					if sl != null and sl.bot:
						bots_in = bots_in and int(sl.race) >= 0
				lab_m["bots_picked"] = bots_in
				_rcard.lab_key(KEY_ENTER)
				x["t"] = _lab_clk
				_lab_phase = 2
		2:
			if _lab_clk - float(x.t) > 1.0:
				lab_m["host_race"] = int(s.race)
				lab_m["pick_over"] = not _picking
				x["t"] = _lab_clk
				_lab_phase = 3
		3:
			if _lab_clk - float(x.t) > 1.0:
				lab_m["card_gone"] = not _rcard.visible
				lab_m["clock_runs"] = _clock > 0.5
				var items: Array = []
				items.resize(12)
				_card_build(items, 999)
				lab_m["card4"] = str(items[4].name) if items[4] != null else ""
				s.gold = 500.0
				lab_m["build"] = _srv_req(1, LtwHud.A_BUILD + 4, s.L * N + 8 * COLS + 2)
				lab_m["built_kind"] = int(grid[s.L][8 * COLS + 2]) - 1
				lab_m["other_race"] = _build(s, s.L, 8 * COLS + 4, 0)
				var want := 2
				lab_m["ok"] = lab_m.picking and lab_m.card_up and lab_m.key_focus == 1 and lab_m.pad_focus == want and lab_m.clock_waits and lab_m.bots_picked \
					and lab_m.host_race == want and lab_m.pick_over and lab_m.card_gone and lab_m.clock_runs and lab_m.card4 == TOWERS[kind_for(want, 4)].name \
					and lab_m.build == "" and lab_m.built_kind == kind_for(want, 4) and lab_m.other_race != ""
				_lab_finish()
	if _lab_clk > 60.0 and not _lab_done:
		lab_m["ok"] = false
		_lab_finish()
