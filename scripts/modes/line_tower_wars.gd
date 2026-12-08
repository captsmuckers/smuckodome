extends "res://scripts/modes/mode.gd"
## LINE TOWER WARS (free-for-all, to the last yard standing). Inspired by the classic "line tower wars" custom maps.
##
## Every player owns one BACKYARD: a long lawn grid. Yard pests (garden gnomes, raccoons, robo mowers, delivery
## drones, flamingo flocks, the ice cream truck) come in through the GATE at the far end and walk to the BACK DOOR
## of your house. Each one that gets in costs you lives. Build yard gadgets on the grid to make a MAZE (they block
## the lawn, but you can never close the path completely) and to knock the pests out.
## SEND pests into the NEXT player's yard from the SEND BOARD on your driveway: it costs gold now and raises your
## INCOME for the rest of the match (paid every 12 s). Last yard standing wins. Bots fill empty yards.
##
## Controls (RTS style, cursor_mode: the mouse is free, scripts/ui/ltw_hud.gd runs the cursor and the camera):
## pick a gadget on the command card (or 1-5), its ghost follows the cursor over your lawn (green / red),
## LMB builds it (Shift keeps placing), RMB / Esc cancels. Click one of your gadgets to select it: the card
## then upgrades / sells it. The bottom row of the card (7-=) sends pests. WASD still walks your kid.
##
## Network: pests are NOT entities. The server simulates them as plain data and sends one packed byte array
## (10 bytes per pest + 4 per shot) ten times a second; every peer draws them itself. Gadgets are a per-yard byte
## grid sent reliably only when it changes. So a dozen yards with 40+ pests each stays cheap.

const Audio = preload("res://scripts/audio.gd")
const ModelHull = preload("res://scripts/model_hull.gd")
const COLS := 11
const ROWS := 18
const CELL := 1.3
const SPACING := 21.0
const HALF_W := COLS * CELL * 0.5          # 7.15
const HALF_L := ROWS * CELL * 0.5          # 11.7
const ENTRY := 5                            # cell index (row 0, col 5)
const EXIT := (ROWS - 1) * COLS + 5         # last row, col 5
const GATE_Z := -HALF_L - 1.0               # pests appear here
const DOOR_Z := HALF_L + 2.8                # ...and get in here
const DRIVE_X := HALF_W + 2.5               # the send board (lane-local x)
const SEND_Z := [-8.5, -5.2, -1.9, 1.4, 4.7, 8.0]   # where bots stroll on the driveway when they send
const HOME_PAN := 6.5                       # the RTS camera rests this far up the yard from your kid
const MAX_LANES := 16
const MIN_LANES := 4
const START_GOLD := 60.0
const BASE_INCOME := 10.0
const INCOME_T := 12.0
const START_LIVES := 20
## No match clock (WC3 LTW plays to the last yard standing). RUSH HOUR from 13:00 sends free pests at
## everyone and grows every wave; from 20:00 the pests' HP doubles every OVERTIME_T on top (so a match
## always ends, bots only or not).
const RUSH_AT := 780.0
const OVERTIME_AT := 1200.0
const OVERTIME_T := 300.0
const RUSH_T := 20.0
const SPAWN_GAP := 0.4
const MAX_IN_LANE := 70
const SELL_BACK := 0.75
const NET_T := 0.1
const BOLD_T := 300.0                       # +100% pest HP every 5 minutes
const MAX_QUEUE := 40                       # a jammed gate refuses more sends
const BOUNCE_IMMUNE := 3.0                  # a bounced pest can't be bounced again for this long
const MAX_LIVES := 40                       # leaks STEAL lives for the sender (WC3 LTW), up to this many
## WC3 build / upgrade time: a new gadget is a construction site for BUILD_T, an upgrade takes UP_T[the
## level it reaches] (2, 3, a branch = 4). It blocks its tile at once but doesn't shoot until it's done.
## SELL while it works = CANCEL: the work's full price back (WC3 cancel).
const BUILD_T := 1.5
const UP_T := [0.0, 0.0, 2.0, 3.0, 4.0]
const MANY_MAX := 64                         # gadgets one group order (drag box / select all) can touch

## BUILDER RACES (WC3 LTW): each yard picks a race at the start (scripts/modes/ltw_races.gd). Race 0 =
## the backyard set below (kinds 1-5); race r's gadgets are kinds 1 + 5 r .. 5 + 5 r (TOWERS below is
## every race in one table, so the grid byte, stat() and the visuals just read a kind).
const Races = preload("res://scripts/modes/ltw_races.gd")
## The backyard race's gadgets (tower kinds 1..5). cost[i] = price of level i+1.
const TOWERS0 := [
	{},
	{"name": "SPRINKLER", "tip": "cheap: build your maze with these", "cost": [15, 20, 40], "dmg": [8.0, 18.0, 40.0], "cd": [0.7, 0.7, 0.7], "rng": [3.2, 3.5, 3.9], "dt": "water", "air": false},
	{"name": "BALL LAUNCHER", "tip": "long range, the only thing that hits DRONES", "cost": [35, 60, 110], "dmg": [26.0, 58.0, 125.0], "cd": [1.1, 1.1, 1.0], "rng": [6.0, 6.6, 7.2], "dt": "impact", "air": true},
	{"name": "BBQ GRILL", "tip": "splash fire, roasts raccoons", "cost": [45, 80, 140], "dmg": [15.0, 32.0, 70.0], "cd": [1.4, 1.4, 1.3], "rng": [3.4, 3.7, 4.0], "dt": "fire", "air": false, "splash": 1.6},
	{"name": "KIDDIE POOL", "tip": "slows every pest nearby", "cost": [30, 50, 90], "dmg": [3.0, 7.0, 14.0], "cd": [0.25, 0.25, 0.25], "rng": [2.6, 3.0, 3.4], "dt": "water", "air": false, "slow": [0.35, 0.5, 0.6], "pulse": true},
	{"name": "TRAMPOLINE", "tip": "bounces a pest back up the path", "cost": [40, 70, 120], "dmg": [8.0, 18.0, 36.0], "cd": [4.0, 3.2, 2.5], "rng": [2.4, 2.7, 3.0], "dt": "impact", "air": false, "back": [2, 3, 4]},
]
## WC3-style tech tree: at level 3 a gadget can be upgraded in place into one of two level-4 BRANCHES, once
## its RESEARCH is done (the card's RESEARCH page: gold + a short timer, per yard). Grid level byte 4 / 5 =
## branch 0 / 1. Keys override the base gadget's stats (chill = slow on hit, chain = zaps jump to n pests,
## multi = bounce every pest in range).
const BRANCH0 := [
	[],
	[{"name": "PRESSURE WASHER", "cost": 120, "dmg": 110.0, "cd": 0.8, "rng": 3.8, "dt": "water", "air": false, "tip": "one hard blast at a time"},
	 {"name": "SNOW CONE MACHINE", "cost": 120, "dmg": 45.0, "cd": 0.7, "rng": 4.0, "dt": "water", "air": false, "chill": 0.4, "tip": "chills what it hits (slow)"}],
	[{"name": "PITCHING MACHINE", "cost": 200, "dmg": 105.0, "cd": 0.45, "rng": 7.4, "dt": "impact", "air": true, "tip": "rapid fire, air + ground"},
	 {"name": "BALLOON CANNON", "cost": 200, "dmg": 160.0, "cd": 1.2, "rng": 7.6, "dt": "water", "air": true, "splash": 1.8, "tip": "water balloons: splash, air + ground"}],
	[{"name": "SMOKER", "cost": 240, "dmg": 130.0, "cd": 1.3, "rng": 4.2, "dt": "fire", "air": false, "splash": 2.4, "tip": "huge smoky splash"},
	 {"name": "BUG ZAPPER", "cost": 240, "dmg": 140.0, "cd": 1.0, "rng": 4.6, "dt": "zap", "air": true, "chain": 3, "tip": "zaps jump to 3 pests, drones too"}],
	[{"name": "WAVE POOL", "cost": 160, "dmg": 20.0, "cd": 0.25, "rng": 4.0, "dt": "water", "air": false, "slow": 0.75, "pulse": true, "tip": "slows everything nearby a lot"},
	 {"name": "HOT TUB", "cost": 160, "dmg": 45.0, "cd": 0.25, "rng": 3.6, "dt": "fire", "air": false, "slow": 0.45, "pulse": true, "tip": "slows and cooks everything nearby"}],
	[{"name": "BOUNCE HOUSE", "cost": 200, "dmg": 30.0, "cd": 3.0, "rng": 3.0, "dt": "impact", "air": false, "back": 4, "multi": true, "tip": "bounces EVERY pest in range"},
	 {"name": "SUPER TRAMPOLINE", "cost": 200, "dmg": 90.0, "cd": 2.2, "rng": 3.2, "dt": "impact", "air": false, "back": 7, "tip": "bounces one pest a long way back"}],
]
const RESEARCH0 := [0, 120, 180, 200, 150, 180]
## Every race in one table: kind 0 = nothing, then 5 gadgets per race (index = kind).
static var TOWERS: Array = _race_table(0)
static var BRANCH: Array = _race_table(1)
static var RESEARCH_COST: Array = _race_table(2)
static var TOWER_COL: Array = _race_table(3)
static var ROLE: Array = _race_table(4)
const RESEARCH_T := 20.0
const A_RESEARCH := 64                       # card action: research gadget k (LtwHud.A_HOA + k; solo has no HOA)
const T_SPRINKLER := 1
const T_LAUNCHER := 2
const T_BBQ := 3
const T_POOL := 4
const T_TRAMP := 5

## Pests you send (kinds 0..5). inc = income per payout added for the rest of the match.
## stock / rs: WC3-style send stock: at most `stock` sends banked, one more every `rs` seconds (from the unlock).
const CREEPS := [
	{"name": "GARDEN GNOME", "cost": 6, "inc": 1, "hp": 45.0, "spd": 1.5, "arm": "ceramic", "lives": 1, "bounty": 1, "unlock": 0.0, "n": 1, "stock": 20, "rs": 0.5, "tip": "slow, ceramic"},
	{"name": "RACCOON", "cost": 12, "inc": 2, "hp": 60.0, "spd": 2.6, "arm": "fur", "lives": 1, "bounty": 2, "unlock": 45.0, "n": 1, "stock": 12, "rs": 1.0, "tip": "fast, furry"},
	{"name": "ROBO MOWER", "cost": 25, "inc": 3, "hp": 260.0, "spd": 1.0, "arm": "metal", "lives": 2, "bounty": 4, "unlock": 150.0, "n": 1, "stock": 8, "rs": 2.0, "tip": "tank, metal"},
	{"name": "DELIVERY DRONE", "cost": 30, "inc": 3, "hp": 100.0, "spd": 1.8, "arm": "metal", "lives": 1, "bounty": 5, "unlock": 240.0, "n": 1, "stock": 6, "rs": 2.5, "fly": true, "tip": "FLIES over the maze"},
	{"name": "FLAMINGO FLOCK", "cost": 45, "inc": 4, "hp": 40.0, "spd": 2.1, "arm": "plain", "lives": 1, "bounty": 1, "unlock": 330.0, "n": 5, "stock": 5, "rs": 3.0, "tip": "5 plastic flamingos"},
	{"name": "ICE CREAM TRUCK", "cost": 200, "inc": 12, "hp": 2200.0, "spd": 0.75, "arm": "metal", "lives": 5, "bounty": 20, "unlock": 540.0, "n": 1, "stock": 3, "rs": 12.0, "boss": true, "tip": "BOSS: 5 lives, won't bounce"},
	# TIER II (WC3 LTW's later send tiers: the card's tier tabs). Bigger versions of the six (vis = the model
	# they're built from, sc = its scale): late gold buys HP per pest, since the gate lets one in at a time.
	{"name": "GNOME KING", "cost": 70, "inc": 5, "hp": 1000.0, "spd": 1.4, "arm": "ceramic", "lives": 2, "bounty": 4, "unlock": 420.0, "n": 1, "stock": 10, "rs": 2.0, "vis": 0, "sc": 1.6, "crown": true, "tip": "a crowned gnome, ceramic"},
	{"name": "RACCOON GANG", "cost": 110, "inc": 8, "hp": 340.0, "spd": 2.7, "arm": "fur", "lives": 1, "bounty": 3, "unlock": 450.0, "n": 4, "stock": 6, "rs": 3.0, "vis": 1, "sc": 1.2, "tip": "4 big raccoons, fast, furry"},
	{"name": "RIDING MOWER", "cost": 180, "inc": 12, "hp": 3600.0, "spd": 1.0, "arm": "metal", "lives": 3, "bounty": 10, "unlock": 480.0, "n": 1, "stock": 6, "rs": 4.0, "vis": 2, "sc": 1.4, "col": Color(0.25, 0.6, 0.3), "heavy": true, "tip": "HEAVY tank, metal: won't bounce, half slow"},
	{"name": "CARGO DRONE", "cost": 170, "inc": 11, "hp": 1400.0, "spd": 1.7, "arm": "metal", "lives": 2, "bounty": 9, "unlock": 510.0, "n": 1, "stock": 5, "rs": 4.0, "vis": 3, "sc": 1.6, "fly": true, "tip": "FLIES, carries 2 lives"},
	{"name": "FLAMINGO PARADE", "cost": 220, "inc": 14, "hp": 320.0, "spd": 2.2, "arm": "plain", "lives": 1, "bounty": 2, "unlock": 540.0, "n": 6, "stock": 4, "rs": 6.0, "vis": 4, "sc": 1.3, "tip": "6 big flamingos"},
	{"name": "GARBAGE TRUCK", "cost": 650, "inc": 36, "hp": 14000.0, "spd": 0.7, "arm": "metal", "lives": 8, "bounty": 40, "unlock": 600.0, "n": 1, "stock": 3, "rs": 15.0, "vis": 5, "sc": 1.15, "col": Color(0.35, 0.55, 0.3), "boss": true, "heavy": true, "tip": "BOSS: 8 lives, won't bounce"},
	# TIER III: the end game.
	{"name": "GARDEN GIANT", "cost": 320, "inc": 18, "hp": 8500.0, "spd": 1.3, "arm": "ceramic", "lives": 3, "bounty": 16, "unlock": 600.0, "n": 1, "stock": 8, "rs": 3.0, "vis": 0, "sc": 2.3, "crown": true, "heavy": true, "tip": "HEAVY ceramic giant: won't bounce"},
	{"name": "BLACK BEAR", "cost": 480, "inc": 26, "hp": 10500.0, "spd": 2.1, "arm": "fur", "lives": 4, "bounty": 24, "unlock": 630.0, "n": 1, "stock": 6, "rs": 4.0, "vis": 1, "sc": 2.1, "col": Color(0.16, 0.13, 0.12), "heavy": true, "tip": "HEAVY, fast and furry, 4 lives"},
	{"name": "TRACTOR", "cost": 800, "inc": 40, "hp": 28000.0, "spd": 0.85, "arm": "metal", "lives": 5, "bounty": 40, "unlock": 660.0, "n": 1, "stock": 5, "rs": 6.0, "vis": 2, "sc": 2.0, "col": Color(0.2, 0.55, 0.25), "heavy": true, "tip": "HEAVY metal wall on wheels"},
	{"name": "BLIMP", "cost": 750, "inc": 38, "hp": 13000.0, "spd": 1.2, "arm": "metal", "lives": 4, "bounty": 36, "unlock": 690.0, "n": 1, "stock": 4, "rs": 7.0, "vis": 3, "sc": 2.5, "col": Color(0.75, 0.8, 0.95), "fly": true, "tip": "FLIES, 4 lives"},
	{"name": "FLAMINGO STAMPEDE", "cost": 900, "inc": 44, "hp": 1900.0, "spd": 2.4, "arm": "plain", "lives": 1, "bounty": 6, "unlock": 720.0, "n": 8, "stock": 3, "rs": 9.0, "vis": 4, "sc": 1.6, "tip": "8 giant flamingos"},
	{"name": "MONSTER TRUCK", "cost": 2600, "inc": 110, "hp": 110000.0, "spd": 0.6, "arm": "metal", "lives": 12, "bounty": 150, "unlock": 780.0, "n": 1, "stock": 2, "rs": 25.0, "vis": 5, "sc": 1.35, "col": Color(0.9, 0.25, 0.2), "boss": true, "heavy": true, "tip": "BOSS: 12 lives, won't bounce"},
]
const TIER_N := 6                            # sends per tier (the card's bottom row)
const TIERS := 3
const TIER_NAMES := ["I", "II", "III"]


## The tier-I pest a send is drawn as (its model, its colour, flamingo spacing...).
static func vis_of(k: int) -> int:
	return int(CREEPS[k].get("vis", k))
const C_GNOME := 0
const C_RACCOON := 1
const C_MOWER := 2
const C_DRONE := 3
const C_FLAMINGO := 4
const C_TRUCK := 5
## Damage type vs armor (shared with Team: water, impact, fire, zap, toxic).
const MULT := Races.MULT
const LANE_COLORS := [Color(0.95, 0.3, 0.25), Color(0.25, 0.55, 1.0), Color(0.3, 0.85, 0.35), Color(1.0, 0.8, 0.2),
	Color(0.75, 0.4, 0.95), Color(1.0, 0.55, 0.15), Color(0.2, 0.85, 0.85), Color(1.0, 0.45, 0.7),
	Color(0.6, 0.6, 0.6), Color(0.55, 0.35, 0.2), Color(0.7, 0.95, 0.4), Color(0.3, 0.3, 0.75),
	Color(0.9, 0.9, 0.55), Color(0.45, 0.75, 0.6), Color(0.85, 0.3, 0.55), Color(0.4, 0.6, 0.9)]
const BOT_NAMES := ["Doris", "Hank", "Marge", "Earl", "Bev", "Walt", "Phyllis", "Del", "Gladys", "Lou", "Norma", "Gus", "Irma", "Vern", "Opal", "Clem"]

## RTS controls: hud.gd frees the mouse, the camera rig stops orbiting, the LTW HUD runs the cursor.
var cursor_mode := true
var cam_dist_max := 40.0
var n_lanes := 0
var lanes: Array = []        # server: per yard {pid, bot, name, gold, inc, lives, alive, kinds, lvls, towers, dist, nxt, queue, ...}
var creeps := {}             # server: id -> {id, lane, k, x, z, hp, max, slow, slow_t, from, hop}
var _next_cid := 1
var _clock := 0.0
var _income_t := INCOME_T
var _rush_t := 0.0
var _rush_n := 0
var _net_t := 0.0
var _cs_t := 0.0
var _shots := PackedByteArray()
var _nshots := 0
var _out_order: Array = []   # lanes in the order they were knocked out
var _winner := -1
var _over_why := ""
var _had_humans := false
var _synced := {}            # peers that got the setup + grids

# awards
var kills := {}
var leaks_caused := {}
var lives_lost := {}
var sent_gold := {}
var _tier_sent := [0, 0, 0]   # sends per tier (labs, results)
var race_kills := {}          # race -> pests killed (labs)

# the race pick (WC3 LTW builder pick: the first seconds of the match, before the clock runs)
var _picking := false
var _pick_t := 0.0

# labs
var _autopilot := false
var _quiet := false
var _instant := false
var _build_now := false       # labs / the screenshot demo: gadgets build and upgrade instantly
var _sim_mult := 1
var _shot_at: Array = (func():   # --ltw-at=dx,z: screenshots of the UI on a tile / the driveway
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--ltw-at="):
			return Array(a.substr(9).split_floats(","))
	return []).call()
var _lab_done := false
var _ltw_t := 0.0
var _lab_phase := 0
var _lab_x := {}


func _init() -> void:
	title = "LINE TOWER WARS"
	blurb = "Every player owns a backyard. Maze it with yard gadgets, send pests next door, last yard standing wins."
	time_left = -1.0   # (no clock; a forced end, e.g. the pre-game's, sets it and it counts down)
	kill_y = -8.0
	cam_dist = 27.0   # pulled back: you need to see your whole maze
	cam_pitch = -58.0
	cam_dist_max = 40.0
	cam_offset = Vector3(0, 26, 22)


# ------------------------------------------------------------------ grid geometry (same on every peer)

static func lane_x(i: int, n: int) -> float:
	return (i - (n - 1) * 0.5) * SPACING


func _w(i: int, v: Vector2, y := 0.0) -> Vector3:
	return Vector3(lane_x(i, n_lanes) + v.x, y, v.y)


static func cell_center(c: int) -> Vector2:
	return Vector2((c % COLS - (COLS - 1) * 0.5) * CELL, -HALF_L + (c / COLS + 0.5) * CELL)


## Cell index under a lane-local point (-1 = off the lawn).
static func cell_at(lx: float, lz: float) -> int:
	var col := int(floor((lx + HALF_W) / CELL))
	var row := int(floor((lz + HALF_L) / CELL))
	if col < 0 or col >= COLS or row < 0 or row >= ROWS:
		return -1
	return row * COLS + col


## Which yard a world x is in (-1 = none), and the lane-local point.
func lane_of_pos(pos: Vector3) -> int:
	if n_lanes <= 0:
		return -1
	var i := int(round(pos.x / SPACING + (n_lanes - 1) * 0.5))
	if i < 0 or i >= n_lanes:
		return -1
	return i


func local_of(i: int, pos: Vector3) -> Vector2:
	return Vector2(pos.x - lane_x(i, n_lanes), pos.z)


## Walking distance to the back door from every cell (INF = blocked or cut off), 8 directions, no corner cutting.
static func compute_dist(kinds: PackedByteArray) -> PackedFloat32Array:
	var n := COLS * ROWS
	var dist := PackedFloat32Array()
	dist.resize(n)
	dist.fill(INF)
	if kinds[EXIT] != 0:
		return dist
	dist[EXIT] = 0.0
	var open: Array = [EXIT]
	var done := PackedByteArray()
	done.resize(n)
	while not open.is_empty():
		var bi := 0
		for j in range(1, open.size()):
			if dist[open[j]] < dist[open[bi]]:
				bi = j
		var c: int = open[bi]
		open.remove_at(bi)
		if done[c] == 1:
			continue
		done[c] = 1
		var cx := c % COLS
		var cy := c / COLS
		for dy in [-1, 0, 1]:
			for dx in [-1, 0, 1]:
				if dx == 0 and dy == 0:
					continue
				var nx: int = cx + dx
				var ny: int = cy + dy
				if nx < 0 or nx >= COLS or ny < 0 or ny >= ROWS:
					continue
				var nc: int = ny * COLS + nx
				if kinds[nc] != 0 or done[nc] == 1:
					continue
				var step := 1.0
				if dx != 0 and dy != 0:
					if kinds[cy * COLS + nx] != 0 or kinds[ny * COLS + cx] != 0:
						continue
					step = 1.4142
				var nd: float = dist[c] + step
				if nd < dist[nc]:
					dist[nc] = nd
					open.append(nc)
	return dist


## Next cell on the way to the door from every cell (-1 = none).
static func compute_next(kinds: PackedByteArray, dist: PackedFloat32Array) -> PackedInt32Array:
	var nxt := PackedInt32Array()
	nxt.resize(COLS * ROWS)
	nxt.fill(-1)
	for c in COLS * ROWS:
		if kinds[c] != 0 or dist[c] == INF or c == EXIT:
			continue
		var cx := c % COLS
		var cy := c / COLS
		var best := -1
		var bd: float = dist[c]
		for dy in [-1, 0, 1]:
			for dx in [-1, 0, 1]:
				if dx == 0 and dy == 0:
					continue
				var nx: int = cx + dx
				var ny: int = cy + dy
				if nx < 0 or nx >= COLS or ny < 0 or ny >= ROWS:
					continue
				var nc: int = ny * COLS + nx
				if kinds[nc] != 0:
					continue
				if dx != 0 and dy != 0 and (kinds[cy * COLS + nx] != 0 or kinds[ny * COLS + cx] != 0):
					continue
				var step := 1.4142 if dx != 0 and dy != 0 else 1.0
				if dist[nc] + step <= bd + 0.001 and (best < 0 or dist[nc] < dist[best]):
					best = nc
		nxt[c] = best
	return nxt


## The cells a walking pest takes from the gate to the door.
static func path_cells(nxt: PackedInt32Array) -> Array:
	var out: Array = []
	var c := ENTRY
	var guard := 0
	while c >= 0 and guard < COLS * ROWS:
		out.append(c)
		if c == EXIT:
			break
		c = nxt[c]
		guard += 1
	return out


static func path_len(dist: PackedFloat32Array) -> float:
	return dist[ENTRY]


# ------------------------------------------------------------------ static level + per-yard scenery

func build_static() -> void:
	wall_in(Vector3(-(MAX_LANES * SPACING + 40) * 0.5, -3, -30), Vector3((MAX_LANES * SPACING + 40) * 0.5, 0, 30))
	# The street everyone shares (the yards are built once the server says how many there are).
	Build.box(self, Vector3(MAX_LANES * SPACING + 40, 1, 60), Vector3(0, -0.5, 0), GRASS.darkened(0.15))
	Build.box(self, Vector3(MAX_LANES * SPACING + 40, 0.02, 5.0), Vector3(0, 0.01, -HALF_L - 5.5), ASPHALT, Vector3.ZERO, false)
	_ui_build()


@rpc("authority", "call_remote", "reliable")
func _c_setup(n: int) -> void:
	_setup_lanes(n)


func _setup_lanes(n: int) -> void:
	if n_lanes > 0:
		return
	n_lanes = n
	_vis_kinds.clear()
	_vis_lvls.clear()
	for i in n:
		var z := PackedByteArray()
		z.resize(COLS * ROWS)
		_vis_kinds.append(z)
		_vis_lvls.append(z.duplicate())
		_vis_busy.append(z.duplicate())
		_busy_at.append({})
		_vis_nxt.append(compute_next(z, compute_dist(z)))
		_build_yard(i)
	var w := n * SPACING
	Build.fence_wall(self, Vector3(w + 4, 1.4, 0.2), Vector3(0, 0.7, -HALF_L - 8.3))
	Build.fence_wall(self, Vector3(w + 4, 1.4, 0.2), Vector3(0, 0.7, HALF_L + 9.5))
	Build.fence_wall(self, Vector3(0.2, 1.4, 2 * HALF_L + 17.8), Vector3(-w * 0.5 - 2, 0.7, 0.6))
	Build.fence_wall(self, Vector3(0.2, 1.4, 2 * HALF_L + 17.8), Vector3(w * 0.5 + 2, 0.7, 0.6))
	if not Net.dedicated:
		for i in n:
			_yard_tower_root(i)
			_redraw_path(i)


func _build_yard(i: int) -> void:
	var col: Color = LANE_COLORS[i % LANE_COLORS.size()]
	var cx := lane_x(i, n_lanes)
	# Lawn: a checker texture so every tile is visible.
	if not Net.dedicated:
		var img := Image.create(COLS, ROWS, false, Image.FORMAT_RGB8)
		for r in ROWS:
			for c in COLS:
				var g := Color(0.42, 0.68, 0.3) if (r + c) % 2 == 0 else Color(0.36, 0.6, 0.26)
				if r * COLS + c == ENTRY or r * COLS + c == EXIT:
					g = Color(0.72, 0.62, 0.45)
				img.set_pixel(c, r, g)
		var tex := ImageTexture.create_from_image(img)
		var mi := MeshInstance3D.new()
		var pm := PlaneMesh.new()
		pm.size = Vector2(COLS * CELL, ROWS * CELL)
		mi.mesh = pm
		var m := StandardMaterial3D.new()
		m.albedo_texture = tex
		m.texture_filter = BaseMaterial3D.TEXTURE_FILTER_NEAREST
		m.roughness = 0.9
		mi.material_override = m
		mi.position = Vector3(cx, 0.035, 0)
		add_child(mi)
	# Yard border in the owner's colour, the patio and the driveway.
	Build.box(self, Vector3(COLS * CELL + 0.4, 0.02, ROWS * CELL + 0.4), Vector3(cx, 0.008, 0), col.lerp(GRASS, 0.5), Vector3.ZERO, false)
	Build.box(self, Vector3(COLS * CELL, 0.03, 2.6), Vector3(cx, 0.015, HALF_L + 1.4), Color(0.75, 0.7, 0.62), Vector3.ZERO, false)
	Build.box(self, Vector3(4.2, 0.03, 2 * HALF_L + 4), Vector3(cx + DRIVE_X, 0.015, 0.8), ASPHALT.lightened(0.15), Vector3.ZERO, false)
	# House (the back door is what the pests want) with a solid body so nobody walks into it.
	var hz := HALF_L + 6.0
	if Build.model(self, "suburban/" + Build.HOUSES[i % Build.HOUSES.size()], Vector3(cx, 0, hz), Vector3(9.5, 0, 5.5), 180.0) == null and not Net.dedicated:
		Build.box(self, Vector3(9.5, 3.5, 5.0), Vector3(cx, 1.75, hz), WALL, Vector3.ZERO, false)
	# (fitted to the model: the old 9.5 x 4 x 5 box stood up to 0.5 m clear of the walls and the roof slopes)
	ModelHull.solid(self, "suburban/" + Build.HOUSES[i % Build.HOUSES.size()], Vector3(cx, 0, hz), Vector3(9.5, 0, 5.5), 180.0, false, ModelHull.HOUSE, [Vector3(9.5, 4.0, 5.0), Vector3(cx, 2.0, hz)])
	Build.box(self, Vector3(1.4, 2.2, 0.3), Vector3(cx, 1.1, DOOR_Z + 0.4), col.darkened(0.3), Vector3.ZERO, false)
	# The gate the pests come in by.
	Build.model(self, "toycar/gate-finish", Vector3(cx, 0, GATE_Z - 0.4), Vector3(3.0, 0, 0))
	# Fences: down each side (the street fence and the end fences are shared).
	Build.fence_wall(self, Vector3(0.2, 1.4, 2 * HALF_L + 17.8), Vector3(cx - HALF_W - 0.6, 0.7, 0.6))
	Build.fence_wall(self, Vector3(0.2, 1.4, 2 * HALF_L + 17.8), Vector3(cx + DRIVE_X + 2.4, 0.7, 0.6))
	# Bushes in the strip between yards.
	if i < n_lanes - 1:
		for k in 5:
			Build.model(self, Build.BUSHES[(i + k) % Build.BUSHES.size()], Vector3(cx + SPACING * 0.5 + 0.9, 0, -10.0 + k * 5.0), Vector3(1.3, 0, 0))
	Build.model(self, Build.TREES[i % Build.TREES.size()], Vector3(cx - HALF_W - 1.6, 0, HALF_L + 4.0), Vector3(0, 5.0, 0), i * 40.0)
	if not Net.dedicated:
		var signs := {}
		# Owner sign: up over the house, constant small on-screen size, so it never covers your own yard.
		signs["owner"] = Build.label(self, "", Vector3(cx, 9.5, HALF_L + 9.0), 80, col.lightened(0.25))
		(signs["owner"] as Label3D).fixed_size = true
		(signs["owner"] as Label3D).pixel_size = 0.0006
		signs["gate"] = Build.label(self, "", Vector3(cx, 3.3, GATE_Z - 0.6), 46, Color(1, 0.85, 0.6))
		_signs.append(signs)


func spawn_point(pid: int, idx: int) -> Vector3:
	var li := _lane_of_pid(pid)
	if li < 0 or n_lanes <= 0:
		return Vector3((idx % 6) * 1.5 - 3.75, 1.2, -HALF_L - 5.5)
	return _w(li, Vector2(-2.0 + (idx % 3) * 1.6, HALF_L + 1.4), 1.2)


# ------------------------------------------------------------------ setup (server)

## BOTS ON / OFF (the yard's BOTS box, scripts/bots.gd), read at the start. OFF: bot yards stay empty
## (no body, no AI): their pests come through and they run out of lives.
var _bots_on := true


func server_start() -> void:
	_bots_on = preload("res://scripts/bots.gd").on()
	var humans := Net.players.size()
	var n := MIN_LANES
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--lanes="):
			n = int(a.substr(8))
	match Net.lab:
		"ltw_load":
			n = MAX_LANES
		"ltw_net":
			n = 8
		"ltw_path", "ltw_kill", "ltw_send", "ltw_ghost", "ltw_tips", "ltw_bots", "ltw_walk", "ltw_keys", "ltw_econ", "ltw_branch", "ltw_tiers", "ltw_sfx":
			n = 4
		"ltw_bots8":
			n = 8
		"ltw_races":
			n = Races.N
		"ltw_race_pick":
			n = 4
	if Net.lab.begins_with("ltw_bots") and OS.has_environment("LTW_LANES"):   # (tuning runs)
		n = int(OS.get_environment("LTW_LANES"))
	n = clampi(maxi(n, humans), 2, MAX_LANES)
	if not preload("res://scripts/bots.gd").on():
		n = clampi(humans, 2, MAX_LANES)   # BOTS OFF (the yard's BOTS box): a yard per person; a spare one stays empty
	_picking = _wants_pick()
	_pick_t = Races.PICK_T
	_setup_lanes(n)
	for pid in Net.audience():   # (spectators too)
		if pid != 1 and multiplayer.get_peers().has(pid):
			rpc_id(pid, "_c_setup", n)
			_synced[pid] = true   # (anyone not connected yet gets it from _sync_tick)
	_synced[1] = true
	for i in n:
		lanes.append(_new_lane(i))
	if not _picking:
		for L in lanes:
			L.race = _forced_race(L.i, _bot_race() if _bots_pick_races() else 0)
	_lab_setup()
	if OS.get_cmdline_user_args().has("--ltw-demo"):
		_demo()


# ------------------------------------------------------------------ the race pick (server)
## WC3 LTW: every player picks a builder race in the first seconds (the pick card, PICK_T s or until every
## human locked in); the clock, income and sends wait for it. Bots pick a few seconds in. Labs skip it
## (yards start as BACKYARD, bots too, except the bot-match labs), unless --ltw-pick or an ltw_race lab.

func _wants_pick() -> bool:
	var args := OS.get_cmdline_user_args()
	if args.has("--ltw-demo"):
		return false
	if args.has("--ltw-pick") or Net.lab.begins_with("ltw_race_pick"):
		return true
	return Net.lab == ""


## Bot yards get a random race outside the pick too (bot matches): the labs that measure whole matches.
func _bots_pick_races() -> bool:
	return Net.lab.begins_with("ltw_bots") or Net.lab == "ltw_net" or Net.lab == "ltw_load" or Net.lab == "ltw_walk"


## LTW_RACES=r or r0,r1,... (tuning) / --ltw-races=... (screenshots) force yards' races.
func _forced_race(i: int, dflt: int) -> int:
	var spec := OS.get_environment("LTW_RACES")
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--ltw-races="):
			spec = a.substr(12)
	if spec == "":
		return dflt
	var parts := spec.split(",")
	return clampi(int(parts[i % parts.size()]), 0, Races.N - 1)


## A bot's pick: random, but it leans toward races nobody has yet (a mixed neighbourhood).
func _bot_race() -> int:
	var n := []
	n.resize(Races.N)
	n.fill(0)
	for L in lanes:
		if int(L.get("race", -1)) >= 0:
			n[int(L.race)] += 1
	var lo: int = n.min()
	var opts: Array = range(Races.N).filter(func(r): return n[r] == lo)
	return opts[randi() % opts.size()] if randf() < 0.7 else randi() % Races.N


@rpc("any_peer", "call_remote", "reliable")
func _s_pick(r: int) -> void:
	_srv_pick(multiplayer.get_remote_sender_id(), r)


func _srv_pick(pid: int, r: int) -> String:
	var li := _lane_of_pid(pid)
	if li < 0 or not _picking:
		return "no pick"
	var L: Dictionary = lanes[li]
	if int(L.race) >= 0:
		return "already picked"
	if r < 0 or r > Races.RANDOM:
		return "?"
	L.rnd = r == Races.RANDOM
	L.race = randi() % Races.N if L.rnd else r
	return ""


func _pick_tick(dt: float) -> void:
	_pick_t -= dt
	var waiting := false
	for L in lanes:
		if int(L.race) >= 0:
			continue
		if L.bot or Net.is_bot(L.pid):
			if not L.has("pick_at"):
				L.pick_at = randf_range(1.0, 4.0)
			if Races.PICK_T - _pick_t >= float(L.pick_at):
				L.race = _forced_race(L.i, _bot_race())
		else:
			waiting = true
	if _pick_t <= 0.0 or not waiting:
		_end_pick()


func _end_pick() -> void:
	for L in lanes:
		if int(L.race) < 0:
			L.race = randi() % Races.N
			L.rnd = true
	_picking = false
	var names: Array = []
	for L in lanes:
		names.append("%s %s" % [str(L.name).trim_prefix("Bot "), Races.RACES[int(L.race)].name])
	print("%s: races %s" % [title, ", ".join(PackedStringArray(names))])


## --ltw-demo (screenshots, the vote card): 4 minutes in, half-built mazes, pests on the way.
func _demo() -> void:
	_build_now = true
	_clock = 250.0
	for L in lanes:
		L.gold = 5000.0
		var plan := _bot_plan(L.i)
		for j in mini(plan.size(), 34):
			build(L.i, plan[j][0], plan[j][1])
		var n := 0
		for c in L.towers.keys():
			if n % 3 == 0:
				upgrade(L.i, c)
			n += 1
		# A bit of the tech tree: grills and launchers researched, some maxed into branches, pools researching.
		var rk := func(t: int) -> int: return kind_for(int(L.race), t - 1)
		L.res[rk.call(T_BBQ)] = 2
		L.res[rk.call(T_LAUNCHER)] = 2
		L.res[rk.call(T_TRAMP)] = 2
		L.res[rk.call(T_POOL)] = 1
		L.res_t[rk.call(T_POOL)] = 12.0
		n = 0
		for c in L.towers.keys():
			var tw: Dictionary = L.towers[c]
			if tw.k != rk.call(T_SPRINKLER):
				upgrade(L.i, c)
				upgrade(L.i, c)
				if (tw.k == rk.call(T_BBQ) or tw.k == rk.call(T_LAUNCHER) or tw.k == rk.call(T_TRAMP)) and n % 2 == 0:
					upgrade(L.i, c, (n / 2) % 2)
				n += 1
		L.gold = 120.0
		for k in [C_GNOME, C_GNOME, C_RACCOON, C_GNOME, C_MOWER, C_RACCOON, C_DRONE, C_GNOME, C_MOWER, C_RACCOON]:
			lanes[L.i].queue.append([k, (L.i + n_lanes - 1) % n_lanes])
		L.inc = 20.0 + L.i * 6.0
	_build_now = false
	# A few gadgets mid-upgrade / mid-build (scaffolds in the shots), held there.
	for L in lanes:
		L.gold = 5000.0
		var n := 0
		for c in L.towers.keys():
			if slot_of(L.towers[c].k) == 0 and L.towers[c].l == 2 and n < 3:
				upgrade(L.i, c)
				L.towers[c].bt = 600.0
				n += 1
		var plan := _bot_plan(L.i)
		for j in range(34, 37):
			if build(L.i, plan[j][0], plan[j][1]) == "":
				L.towers[plan[j][0]].bt = 600.0
		L.gold = 120.0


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


func _new_lane(i: int) -> Dictionary:
	var kinds := PackedByteArray()
	kinds.resize(COLS * ROWS)
	var dist := compute_dist(kinds)
	return {"i": i, "pid": -(i + 1), "bot": true, "name": "Bot " + BOT_NAMES[i % BOT_NAMES.size()], "gold": START_GOLD * start_gold_x(), "inc": 0.0,
		"lives": START_LIVES, "alive": true, "kinds": kinds, "lvls": kinds.duplicate(), "towers": {}, "dist": dist,
		"nxt": compute_next(kinds, dist), "queue": [], "rq": [], "q_t": 0.0, "out_at": -1.0, "threat": 0.0, "worth": 0.0, "lost_at": -100.0,
		"brain": {}, "body": false, "count": 0, "stock": _full_stock(), "st_t": _zeros(CREEPS.size()), "stolen": 0,
		"res": _zeros(TOWERS.size()).map(func(_x): return 0), "res_t": _zeros(TOWERS.size()), "busy": kinds.duplicate(),
		"race": 0 if not _picking else -1, "rnd": false, "aura": {}, "tgold": 0}


## A gadget's stats at grid level byte lv (1-3 = levels, 4 / 5 = branch 0 / 1).
static func stat(k: int, lv: int) -> Dictionary:
	var T: Dictionary = TOWERS[k]
	var i := clampi(lv - 1, 0, 2)
	if lv >= 4 and k <= Races.SLOTS:
		# The backyard race's branches list every extra they keep (the pool's keep its pulse).
		var out0 := {"name": T.name, "dmg": T.dmg[i], "cd": T.cd[i], "rng": T.rng[i], "dt": T.dt, "air": T.air, "tip": T.tip}
		out0.merge(BRANCH[k][lv - 4], true)
		return out0
	var out := {}
	for key in T:
		if key != "cost":
			var v = T[key]
			out[key] = v[i] if v is Array else v
	if lv >= 4:
		out.merge(BRANCH[k][lv - 4], true)   # (the other races' branches keep the gadget's extras)
	return out


## TOWERS / BRANCH / RESEARCH_COST / TOWER_COL / ROLE over every race (what: 0..4), index = kind.
static func _race_table(what: int) -> Array:
	var out: Array = [TOWERS0, BRANCH0, RESEARCH0, TOWER_COL0, ROLE0][what].duplicate()
	for r in range(1, Races.N):
		for s in Races.SLOTS:
			var T: Dictionary = Races.TOWERS[r - 1][s]
			match what:
				0:
					out.append(T)
				1:
					out.append(Races.BRANCH[r - 1][s])
				2:
					out.append(Races.RESEARCH[r - 1][s])
				3:
					out.append(Races.dt_color(str(T.dt)).lerp(Races.RACES[r].col, 0.45))
				4:
					out.append(_cap1(str(T.tip)))
	return out


## Race r's gadget in slot s (0-4).
static func kind_for(r: int, s: int) -> int:
	return 1 + r * Races.SLOTS + s


static func race_of_kind(k: int) -> int:
	return (k - 1) / Races.SLOTS


static func slot_of(k: int) -> int:
	return (k - 1) % Races.SLOTS


## A yard's race (server: the lane; client: the shared state). 0 before anyone picked.
func race_of(li: int) -> int:
	if is_server_side():
		return int(lanes[li].race) if li >= 0 and li < lanes.size() else 0
	return int(_cl[li][13]) if li >= 0 and li < _cl.size() and _cl[li].size() > 13 else 0


## The card's build slot (1-5, LtwHud.A_BUILD + slot) for yard li: the kind of its race.
func card_kind(li: int, slot1: int) -> int:
	return kind_for(clampi(race_of(li), 0, Races.N - 1), slot1 - 1)


## Gold put into a gadget at level byte lv.
static func spent_at(k: int, lv: int) -> int:
	var n := 0
	for j in mini(lv, 3):
		n += int(TOWERS[k].cost[j])
	if lv >= 4:
		n += int(BRANCH[k][lv - 4].cost)
	return n


static func _full_stock() -> Array:
	var out: Array = []
	for cd in CREEPS:
		out.append(int(cd.stock))
	return out


static func _zeros(n: int) -> Array:
	var out: Array = []
	out.resize(n)
	out.fill(0.0)
	return out


func _lane_of_pid(pid: int) -> int:
	if is_server_side():
		for L in lanes:
			if L.pid == pid:
				return L.i
		return -1
	for i in _cl.size():
		if int(_cl[i][0]) == pid:
			return i
	return -1


func is_server_side() -> bool:
	return game != null and game.is_server


## A human takes over a bot yard when they spawn (the first free one).
func spawn_data(pid: int) -> Dictionary:
	var li := _lane_of_pid(pid)
	if li < 0 and pid > 0:
		# The free bot yard farthest round the ring from every human (two humans: yards 0 and 2 of 4,
		# so each one is sent at by a bot and a human, not one by a human and one by a bot).
		var best = null
		var bd := -1
		for L in lanes:
			if not (L.bot and L.alive):
				continue
			var d := n_lanes
			for H in lanes:
				if not H.bot:
					var g := absi(int(H.i) - int(L.i))
					d = mini(d, mini(g, n_lanes - g))
			if d > bd:
				bd = d
				best = L
		if best != null:
			_take_lane(best, pid)
			li = best.i
	if li < 0:
		return {}
	return {"hat": LANE_COLORS[li % LANE_COLORS.size()]}


func _take_lane(L: Dictionary, pid: int) -> void:
	var old: int = L.pid
	if game.players_by_peer.has(old):
		game.despawn(game.players_by_peer[old].eid)
	game.inputs.erase(old)
	L.pid = pid
	L.bot = false
	L.name = pname_of(pid)
	L.brain = {}
	L.body = false
	_had_humans = true
	if _picking:
		L.race = -1   # (they pick their own)
		L.rnd = false
	elif _clock <= 0.0 and L.towers.is_empty():
		if not _bots_pick_races() and (Net.lab != "" or OS.get_cmdline_user_args().has("--ltw-demo")):
			L.race = _forced_race(L.i, 0)   # (labs: a human yard is BACKYARD unless told otherwise)
		for a in OS.get_cmdline_user_args():
			if a.begins_with("--ltw-race="):   # (screenshots: the host's race)
				L.race = clampi(int(a.substr(11)), 0, Races.N - 1)
	if _clock > 1.0:
		game.announce("%s took over yard %d" % [L.name, L.i + 1])


func pname_of(pid: int) -> String:
	if pid < 0:
		for L in lanes:
			if L.pid == pid:
				return L.name
		return "the neighborhood"
	return super.pname_of(pid)


func _lanes_tick() -> void:
	for L in lanes:
		if not L.bot and not game.players_by_peer.has(L.pid) and not Net.players.has(L.pid):
			var was: String = L.name
			L.pid = -(L.i + 1) - 100 * (1 + randi() % 50)
			L.bot = true
			L.name = "Bot " + BOT_NAMES[L.i % BOT_NAMES.size()]
			L.body = false
			L.brain = {}
			if L.alive:
				game.announce("%s left: %s takes over the yard" % [was, L.name])
		if L.bot and L.alive and _bots_on and not game.players_by_peer.has(L.pid):
			var pos := _w(L.i, Vector2(randf_range(-2, 2), HALF_L + 1.4), 1.2)
			var c: Color = LANE_COLORS[L.i % LANE_COLORS.size()]
			game.spawn("player", pos, {"peer": L.pid, "name": L.name, "color": c.lerp(Color.WHITE, 0.3), "look": "", "outfit": {}, "hat": c})
			L.body = true


## New peers (late joiners) get the yard count and every grid.
func _sync_tick() -> void:
	for pid in Net.audience():   # (spectators too)
		if pid == 1 or _synced.has(pid):
			continue
		if not multiplayer.get_peers().has(pid):
			continue
		_synced[pid] = true
		rpc_id(pid, "_c_setup", n_lanes)
		for L in lanes:
			rpc_id(pid, "_c_grid", L.i, L.kinds, _lvl_bytes(L))
	for pid in _synced.keys():
		if not Net.audience().has(pid):
			_synced.erase(pid)


# ------------------------------------------------------------------ building (server)

func _creep_near_cell(i: int, c: int) -> bool:
	var cc := cell_center(c)
	for id in creeps:
		var d: Dictionary = creeps[id]
		if d.lane == i and not CREEPS[d.k].get("fly", false):
			if absf(d.x - cc.x) < CELL * 0.95 and absf(d.z - cc.y) < CELL * 0.95:
				return true
	return false


## Why a gadget can't go here ("" = it can).
func build_problem(i: int, c: int) -> String:
	var L: Dictionary = lanes[i]
	if c < 0:
		return "not on the lawn"
	if c == ENTRY or c == EXIT:
		return "keep the gate path clear"
	if L.kinds[c] != 0:
		return "something's already here"
	if _creep_near_cell(i, c):
		return "a pest is in the way"
	var k2: PackedByteArray = L.kinds.duplicate()
	k2[c] = 1
	var d2 := compute_dist(k2)
	if d2[ENTRY] == INF:
		return "that would BLOCK the path (pests must always get through)"
	for id in creeps:
		var d: Dictionary = creeps[id]
		if d.lane != i or CREEPS[d.k].get("fly", false):
			continue
		var cc := cell_at(d.x, d.z)
		if cc >= 0 and d2[cc] == INF:
			return "that would trap a pest"
	return ""


func build(i: int, c: int, kind: int, by := 0) -> String:
	var L: Dictionary = lanes[i]
	if not L.alive:
		return "you're out"
	if _picking or kind < 1 or kind >= TOWERS.size() or race_of_kind(kind) != int(L.race):
		return "not one of your race's gadgets"
	var cost: int = TOWERS[kind].cost[0]
	if L.gold < cost:
		return "not enough gold ($%d)" % cost
	var why := build_problem(i, c)
	if why != "":
		return why
	L.gold -= cost
	L.kinds[c] = kind
	L.lvls[c] = 1
	L.towers[c] = {"k": kind, "l": 1, "cd": 0.3, "spent": cost, "bt": 0.0, "to": 1, "pay": 0}
	L.worth += cost
	_start_work(L, c, BUILD_T, 1, cost)
	_grid_changed(i)
	game.fx("poof", _w(i, cell_center(c), 0.4), 0.6)
	return ""


## Start a gadget's construction / upgrade (to = the level byte it ends at, pay = what a cancel gives back).
func _start_work(L: Dictionary, c: int, t: float, to: int, pay: int) -> void:
	var tw: Dictionary = L.towers[c]
	tw.to = to
	tw.pay = pay
	tw.bt = 0.0 if _build_now else t
	tw.btt = tw.bt
	if tw.bt <= 0.0:
		_finish_work(L, c, false)
	else:
		L.busy[c] = 1 if int(tw.l) == 1 and to == 1 else 2


## Construction / upgrade done: the gadget takes its new level and starts shooting.
func _finish_work(L: Dictionary, c: int, sync := true) -> void:
	var tw: Dictionary = L.towers[c]
	tw.bt = 0.0
	L.busy[c] = 0
	var to: int = tw.to
	if to >= 4:
		tw.b = to - 4
		tw.l = 4
	else:
		tw.l = to
	if to > 1:
		tw.spent += int(tw.pay)
	tw.pay = 0
	L.lvls[c] = to
	tw.cd = minf(float(tw.cd), 0.2)
	if sync:
		_grid_changed(L.i, false)
		game.fx("poof", _w(L.i, cell_center(c), 0.8), 0.7)


## Server: count down construction and upgrades.
func _work_tick(dt: float) -> void:
	for L in lanes:
		if not L.alive:
			continue
		for c in L.towers:
			var tw: Dictionary = L.towers[c]
			if float(tw.get("bt", 0.0)) > 0.0:
				tw.bt = float(tw.bt) - dt
				if float(tw.bt) <= 0.0:
					_finish_work(L, c)


## Is gadget c of yard L under construction / upgrading?
static func busy_of(L: Dictionary, c: int) -> bool:
	return L.towers.has(c) and float(L.towers[c].get("bt", 0.0)) > 0.0


## Upgrade in place: levels 1-3, then (researched) branch b (0 / 1) as level 4.
func upgrade(i: int, c: int, b := 0) -> String:
	var L: Dictionary = lanes[i]
	if not L.towers.has(c):
		return "nothing here"
	var tw: Dictionary = L.towers[c]
	if float(tw.get("bt", 0.0)) > 0.0:
		return "still building" if L.busy[c] == 1 else "already upgrading"
	if tw.l >= 4:
		return "already maxed"
	var cost: int
	if tw.l == 3:
		if int(L.res[tw.k]) != 2:
			return "research it first"
		cost = int(BRANCH[tw.k][clampi(b, 0, 1)].cost)
	else:
		cost = TOWERS[tw.k].cost[tw.l]
	if L.gold < cost:
		return "not enough gold ($%d)" % cost
	L.gold -= cost
	L.worth += cost
	var to: int = tw.l + 1 if tw.l < 3 else 4 + clampi(b, 0, 1)
	_start_work(L, c, float(UP_T[mini(to, 4)]), to, cost)
	_grid_changed(i, false)   # (the scaffold goes up, or the instant upgrade shows)
	if L.busy[c] == 0:
		game.fx("poof", _w(i, cell_center(c), 0.8), 0.9)
	return ""


## Research gadget k's level-4 branches (WC3 Research Center): gold now, done after RESEARCH_T.
func research(i: int, k: int) -> String:
	var L: Dictionary = lanes[i]
	if k < 1 or k >= TOWERS.size() or race_of_kind(k) != int(L.race):
		return "?"
	if int(L.res[k]) == 2:
		return "already researched"
	if int(L.res[k]) == 1:
		return "already researching"
	var cost: int = RESEARCH_COST[k]
	if L.gold < cost:
		return "not enough gold ($%d)" % cost
	L.gold -= cost
	L.worth += cost
	L.res[k] = 1
	L.res_t[k] = RESEARCH_T
	return ""


func _research_tick(dt: float) -> void:
	for L in lanes:
		for k in range(1, TOWERS.size()):
			if int(L.res[k]) == 1:
				L.res_t[k] = float(L.res_t[k]) - dt
				if float(L.res_t[k]) <= 0.0:
					L.res[k] = 2
					_tell(L.pid, "%s research done" % TOWERS[k].name)


func sell(i: int, c: int) -> void:
	var L: Dictionary = lanes[i]
	if not L.towers.has(c):
		return
	var tw: Dictionary = L.towers[c]
	if float(tw.get("bt", 0.0)) > 0.0:
		# WC3 cancel: construction or an upgrade in progress gives its whole price back.
		L.gold += int(tw.pay)
		L.worth -= int(tw.pay)
		if L.busy[c] == 2:
			tw.bt = 0.0
			tw.pay = 0
			L.busy[c] = 0
			_grid_changed(i, false)
			return
		L.busy[c] = 0
		L.towers.erase(c)
		L.kinds[c] = 0
		L.lvls[c] = 0
		_grid_changed(i)
		game.fx("poof", _w(i, cell_center(c), 0.4), 0.6)
		return
	L.gold += floorf(tw.spent * SELL_BACK)
	L.worth -= tw.spent
	L.towers.erase(c)
	L.kinds[c] = 0
	L.lvls[c] = 0
	_grid_changed(i)
	game.fx("poof", _w(i, cell_center(c), 0.4), 0.6)


func _grid_changed(i: int, path := true) -> void:
	var L: Dictionary = lanes[i]
	if path:
		L.dist = compute_dist(L.kinds)
		L.nxt = compute_next(L.kinds, L.dist)
	_auras(L)
	var lb := _lvl_bytes(L)
	var kb: PackedByteArray = L.kinds if path else PackedByteArray()   # (no tile changed: the levels only)
	_c_grid(i, kb, lb)
	_nb([i, kb, lb])
	for pid in _synced:
		if pid != 1 and multiplayer.get_peers().has(pid):
			rpc_id(pid, "_c_grid", i, kb, lb)


## The grid's level bytes as sent: level byte (1-5) | busy (1 building / 2 upgrading) << 4, so the
## construction state costs no extra bytes.
static func _lvl_bytes(L: Dictionary) -> PackedByteArray:
	var out: PackedByteArray = L.lvls.duplicate()
	var busy: PackedByteArray = L.busy
	for c in out.size():
		if busy[c] != 0:
			out[c] = out[c] | (busy[c] << 4)
	return out


# ------------------------------------------------------------------ sending (server)

func target_of(i: int) -> int:
	for s in range(1, n_lanes):
		var j := (i + s) % n_lanes
		if lanes[j].alive:
			return j
	return -1


func unlocked(k: int) -> bool:
	return _clock >= float(CREEPS[k].unlock)


func send(i: int, k: int) -> String:
	var L: Dictionary = lanes[i]
	if not L.alive:
		return "you're out"
	if not unlocked(k):
		return "unlocks at %d:%02d" % [int(CREEPS[k].unlock) / 60, int(CREEPS[k].unlock) % 60]
	var cd: Dictionary = CREEPS[k]
	if int(L.stock[k]) <= 0:
		return "out of stock (next in %ds)" % ceili(float(cd.rs) - float(L.st_t[k]))
	if L.gold < cd.cost:
		return "not enough gold ($%d)" % cd.cost
	var t := target_of(i)
	if t < 0:
		return "nobody left to send to"
	if lanes[t].queue.size() >= MAX_QUEUE:
		return "%s's gate is jammed, wait a moment" % lanes[t].name
	L.gold -= cd.cost
	L.stock[k] = int(L.stock[k]) - 1
	L.inc += cd.inc
	sent_gold[L.pid] = sent_gold.get(L.pid, 0) + cd.cost
	_tier_sent[k / TIER_N] += 1
	lanes[t].threat += cd.cost
	for n in int(cd.n):
		lanes[t].queue.append([k, i])
	return ""


## WC3 stock: every send type refills one at a time once it's unlocked.
func _stock_tick(dt: float) -> void:
	for L in lanes:
		for k in CREEPS.size():
			if int(L.stock[k]) >= int(CREEPS[k].stock) or not unlocked(k):
				L.st_t[k] = 0.0
				continue
			L.st_t[k] = float(L.st_t[k]) + dt
			if float(L.st_t[k]) >= float(CREEPS[k].rs):
				L.st_t[k] = 0.0
				L.stock[k] = int(L.stock[k]) + 1


## Pests get bolder as the match goes on: more HP for the same price (so late sends hurt and matches end).
func boldness() -> float:
	return bold_at(_clock)


## +100% pest HP every BOLD_T; past OVERTIME_AT it doubles every OVERTIME_T as well.
static func bold_at(t: float) -> float:
	var b := 1.0 + minf(t, OVERTIME_AT) / BOLD_T
	if t > OVERTIME_AT:
		b *= pow(2.0, (t - OVERTIME_AT) / OVERTIME_T)
	return b


func _spawn_creep(i: int, k: int, from: int) -> void:
	var cd: Dictionary = CREEPS[k]
	var hp: float = cd.hp * boldness()
	var id := _next_cid
	_next_cid = (_next_cid % 65000) + 1
	creeps[id] = {"id": id, "lane": i, "k": k, "x": randf_range(-0.5, 0.5), "z": GATE_Z, "hp": hp, "max": hp,
		"slow": 0.0, "slow_t": 0.0, "from": from, "hop": 0.0, "imm": 0.0,
		"dot": 0.0, "dot_t": 0.0, "dot_by": i, "amp": 0.0, "amp_t": 0.0, "stun_t": 0.0, "stun_imm": 0.0}
	lanes[i].count += 1


func _queue_tick(dt: float) -> void:
	for L in lanes:
		if not L.alive:
			L.queue.clear()
			L.rq.clear()
			continue
		L.q_t -= dt
		if L.q_t > 0.0 or (L.queue.is_empty() and L.rq.is_empty()) or L.count >= MAX_IN_LANE:
			continue
		# Player sends and rush-hour pests take turns at the gate (rush hour never blocks a send).
		var from_rush: bool = L.queue.is_empty() or (not L.rq.is_empty() and L.get("rush_turn", false))
		L.rush_turn = not from_rush
		var e: Array = L.rq.pop_front() if from_rush else L.queue.pop_front()
		_spawn_creep(L.i, e[0], e[1])
		L.q_t = SPAWN_GAP * (0.5 if vis_of(e[0]) == C_FLAMINGO else 1.0)


# ------------------------------------------------------------------ pests (server)

func _creeps_tick(dt: float) -> void:
	for id in creeps.keys():
		if not creeps.has(id):
			continue
		var d: Dictionary = creeps[id]
		var L: Dictionary = lanes[d.lane]
		var cd: Dictionary = CREEPS[d.k]
		d.slow_t -= dt
		d.hop = maxf(0.0, d.hop - dt)
		d.imm = maxf(0.0, d.imm - dt)
		d.amp_t -= dt
		d.stun_imm -= dt
		if d.dot_t > 0.0:   # poison / burn (race specials)
			d.dot_t -= dt
			_hurt(id, float(d.dot) * dt, int(d.dot_by))
			if not creeps.has(id):
				continue
		if d.stun_t > 0.0:   # stunned: stands still
			d.stun_t -= dt
			continue
		var spd: float = cd.spd * (1.0 - d.slow if d.slow_t > 0.0 else 1.0)
		var tgt: Vector2
		if cd.get("fly", false):
			tgt = Vector2(0, DOOR_Z + 1.0)
		else:
			var c := cell_at(d.x, d.z)
			if c < 0:
				tgt = cell_center(ENTRY) if d.z < 0.0 else Vector2(0, DOOR_Z + 1.0)
			elif c == EXIT or L.nxt[c] < 0:
				tgt = Vector2(0, DOOR_Z + 1.0)
			else:
				tgt = cell_center(L.nxt[c])
		var pos := Vector2(d.x, d.z)
		var to := tgt - pos
		var step := spd * dt
		if to.length() <= step:
			pos = tgt
		else:
			pos += to.normalized() * step
		d.x = pos.x
		d.z = pos.y
		if d.z >= DOOR_Z:
			_leak(id)


func _progress(d: Dictionary, L: Dictionary) -> float:
	if CREEPS[d.k].get("fly", false):
		return (DOOR_Z - d.z) * 0.8
	var c := cell_at(d.x, d.z)
	if c < 0:
		return 999.0 if d.z < 0.0 else 0.0
	return L.dist[c] if L.dist[c] != INF else 0.0


func _leak(id: int) -> void:
	var d: Dictionary = creeps[id]
	creeps.erase(id)
	var L: Dictionary = lanes[d.lane]
	L.count -= 1
	var cd: Dictionary = CREEPS[d.k]
	if not L.alive:
		return
	var n: int = cd.lives
	L.lives = maxi(0, L.lives - n)
	L.lost_at = _clock
	lives_lost[L.pid] = lives_lost.get(L.pid, 0) + n
	if d.from >= 0:
		var S: Dictionary = lanes[d.from]
		leaks_caused[S.pid] = leaks_caused.get(S.pid, 0) + n
		# WC3 LTW: a leak STEALS the lives: the sender gets them (rush-hour pests steal for nobody).
		if S.alive and d.from != d.lane:
			var got := clampi(MAX_LIVES - int(S.lives), 0, n)
			S.lives += got
			S.stolen = int(S.stolen) + got
	game.fx("poof", _w(d.lane, Vector2(0, DOOR_Z), 1.0), 0.8)
	if cd.get("boss", false):
		game.announce("The %s got into %s's house! (-%d lives)" % [cd.name, L.name, n])
	if L.lives <= 0:
		_knock_out(L)


func _knock_out(L: Dictionary) -> void:
	var victim := target_of(L.i)
	L.alive = false
	_out_order.append(L.i)
	_catch_up(victim, L)
	for id in creeps.keys():
		if creeps[id].lane == L.i:
			creeps.erase(id)
	L.count = 0
	L.queue.clear()
	L.rq.clear()
	L.out_at = _clock
	var left := _alive_lanes()
	game.announce("%s's yard is OVERRUN! %d yard%s left" % [L.name, left.size(), "" if left.size() == 1 else "s"], true)
	game.fx("boom", _w(L.i, Vector2(0, DOOR_Z), 1.5), 1.5)


## WC3 LTW catch-up: the yard that the knocked-out player sent to gets a new attacker. If the new one
## has more income than the old one had, the yard gets the difference once, as gold.
func _catch_up(victim: int, old: Dictionary) -> void:
	if victim < 0 or not lanes[victim].alive:
		return
	for A in lanes:
		if A.alive and A.i != victim and target_of(A.i) == victim:
			var bonus := maxf(0.0, float(A.inc) - float(old.inc))
			if bonus > 0.0:
				lanes[victim].gold += bonus
				lanes[victim].catchup = float(lanes[victim].get("catchup", 0.0)) + bonus
				_tell(lanes[victim].pid, "+$%d catch-up gold" % int(bonus))
			return


func _alive_lanes() -> Array:
	var out: Array = []
	for L in lanes:
		if L.alive:
			out.append(L.i)
	return out


func _hurt(id: int, dmg: float, by_lane: int) -> void:
	var d: Dictionary = creeps[id]
	if float(d.get("amp_t", 0.0)) > 0.0:
		dmg *= 1.0 + float(d.amp)   # painted (race specials: amp)
	d.hp -= dmg
	if d.hp <= 0.0:
		creeps.erase(id)
		var L: Dictionary = lanes[by_lane]
		L.count -= 1
		L.gold += CREEPS[d.k].bounty
		kills[L.pid] = kills.get(L.pid, 0) + 1
		race_kills[int(L.race)] = int(race_kills.get(int(L.race), 0)) + 1


func _shot(i: int, c: int, id: int) -> void:
	if _nshots >= 120:
		return
	var o := _shots.size()
	_shots.resize(o + 4)
	_shots.encode_u8(o, i)
	_shots.encode_u8(o + 1, c)
	_shots.encode_u16(o + 2, id)
	_nshots += 1


## The race specials a hit leaves on a pest (ltw_races.gd): chill, poison / burn, paint, stun.
func _on_hit(d: Dictionary, S: Dictionary, mul: float, li: int) -> void:
	if not creeps.has(d.id):
		return
	var cd: Dictionary = CREEPS[d.k]
	var heavy: bool = cd.get("heavy", false)
	if Net.lab == "ltw_races":   # (the lab counts which specials each race used)
		for key in ["chill", "dot", "amp", "stun", "slow"]:
			if float(S.get(key, 0.0)) > 0.0:
				_lab_x["%s%d" % [key, int(lanes[li].race)]] = true
	if float(S.get("chill", 0.0)) > 0.0:
		d.slow = maxf(d.slow if d.slow_t > 0.0 else 0.0, float(S.chill) * (0.5 if heavy else 1.0))
		d.slow_t = 1.5
	if float(S.get("dot", 0.0)) > 0.0:
		var dps: float = float(S.dot) * mul   # (poison / burns ignore armour types)
		if d.dot_t <= 0.0 or dps >= float(d.dot):
			d.dot = dps
			d.dot_by = li
		d.dot_t = Races.DOT_T
	if float(S.get("amp", 0.0)) > 0.0:
		d.amp = maxf(float(S.amp), float(d.amp) if d.amp_t > 0.0 else 0.0)
		d.amp_t = Races.AMP_T
	if float(S.get("stun", 0.0)) > 0.0 and not cd.get("boss", false) and d.stun_imm <= 0.0:
		d.stun_t = maxf(d.stun_t, float(S.stun) * (0.5 if heavy else 1.0))
		d.stun_imm = d.stun_t + Races.STUN_IMMUNE


## Workbench / lifeguard auras and economy gadgets: per yard, recomputed when its grid changes.
## L.aura = {cell: Vector2(damage x, cooldown x)}, L.tgold = gold per payout.
func _auras(L: Dictionary) -> void:
	var src: Array = []
	var gold := 0
	for c in L.towers:
		if busy_of(L, c):
			continue
		var S := stat(L.towers[c].k, int(L.lvls[c]))
		gold += int(S.get("gold", 0))
		if float(S.get("aura", 0.0)) > 0.0 or float(S.get("haste", 0.0)) > 0.0:
			src.append([cell_center(c), float(S.rng), float(S.get("aura", 0.0)), float(S.get("haste", 0.0))])
	L.tgold = gold
	var out := {}
	if not src.is_empty():
		for c in L.towers:
			var at := cell_center(c)
			var a := 0.0
			var h := 0.0
			for e in src:
				if at.distance_to(e[0]) <= float(e[1]) + 0.01 and at != e[0]:
					a = maxf(a, float(e[2]))   # (WC3: the same aura doesn't stack; the best one counts)
					h = maxf(h, float(e[3]))
			if a > 0.0 or h > 0.0:
				out[c] = Vector2(1.0 + a, 1.0 / (1.0 + h))
	L.aura = out


func _towers_tick(dt: float) -> void:
	var by_lane := {}
	for id in creeps:
		var d: Dictionary = creeps[id]
		if not by_lane.has(d.lane):
			by_lane[d.lane] = []
		by_lane[d.lane].append(d)
	for L in lanes:
		if not L.alive:
			continue
		var list: Array = by_lane.get(L.i, [])
		var auras: Dictionary = L.aura
		for c in L.towers:
			var tw: Dictionary = L.towers[c]
			tw.cd -= dt
			if tw.cd > 0.0 or list.is_empty() or float(tw.get("bt", 0.0)) > 0.0:
				continue
			var S: Dictionary = stat(tw.k, int(L.lvls[c]))
			if not Races.shoots(S):
				tw.cd = 1.0
				continue
			var boost: Vector2 = auras.get(c, Vector2.ONE)
			var mul := boost.x
			var at := cell_center(c)
			var rng: float = S.rng
			var r2 := rng * rng
			var dmt: Dictionary = MULT[S.dt]
			if S.get("pulse", false):
				# Kiddie pool / vines / freezer...: everything walking in range, every tick.
				tw.cd = float(S.cd) * boost.y
				for d in list:
					if creeps.has(d.id) and not CREEPS[d.k].get("fly", false) and at.distance_squared_to(Vector2(d.x, d.z)) < r2:
						if float(S.get("slow", 0.0)) > 0.0:
							d.slow = maxf(d.slow if d.slow_t > 0.0 else 0.0, float(S.slow) * (0.5 if CREEPS[d.k].get("heavy", false) else 1.0))
							d.slow_t = 0.4
						_on_hit(d, S, mul, L.i)
						if creeps.has(d.id):
							_hurt(d.id, float(S.dmg) * float(S.cd) * mul * dmt[CREEPS[d.k].arm], L.i)
				continue
			var back := int(S.get("back", 0))
			# Everything else: the pest in range closest to the door.
			var best = null
			var bp := INF
			var inr: Array = []
			for d in list:
				if not creeps.has(d.id):
					continue
				var cd: Dictionary = CREEPS[d.k]
				if cd.get("fly", false) and not S.air:
					continue
				if back > 0 and (cd.get("boss", false) or cd.get("heavy", false) or d.imm > 0.0):
					continue
				if at.distance_squared_to(Vector2(d.x, d.z)) > r2:
					continue
				inr.append(d)
				var pr := _progress(d, L)
				if pr < bp:
					bp = pr
					best = d
			if best == null:
				tw.cd = 0.1
				continue
			tw.cd = float(S.cd) * boost.y
			_shot(L.i, c, best.id)
			var dmg: float = float(S.dmg) * mul
			if float(S.get("splash", 0.0)) > 0.0:
				var bpos := Vector2(best.x, best.z)
				var fly_ok: bool = CREEPS[best.k].get("fly", false)
				for d in list:
					if creeps.has(d.id) and CREEPS[d.k].get("fly", false) == fly_ok and bpos.distance_to(Vector2(d.x, d.z)) < float(S.splash):
						_on_hit(d, S, mul, L.i)
						if creeps.has(d.id):
							_hurt(d.id, dmg * dmt[CREEPS[d.k].arm], L.i)
			elif back > 0:
				for d in (inr if S.get("multi", false) else [best]):
					if creeps.has(d.id):
						_bounce(d, L, back)
						_hurt(d.id, dmg * dmt[CREEPS[d.k].arm], L.i)
			elif int(S.get("chain", 0)) > 1:
				# Bug zapper / jumper cables: the zap jumps to the next nearest pests (within 2.5 m of the last one).
				var hit := [best]
				var last: Dictionary = best
				for j in int(S.chain) - 1:
					var nb = null
					var nd := 6.25
					for d in list:
						if creeps.has(d.id) and not hit.has(d) and (S.air or not CREEPS[d.k].get("fly", false)):
							var dd := Vector2(d.x - last.x, d.z - last.z).length_squared()
							if dd < nd:
								nd = dd
								nb = d
					if nb == null:
						break
					hit.append(nb)
					last = nb
				for d in hit:
					_on_hit(d, S, mul, L.i)
					if creeps.has(d.id):
						_hurt(d.id, dmg * dmt[CREEPS[d.k].arm], L.i)
			else:
				_on_hit(best, S, mul, L.i)
				if creeps.has(best.id):
					_hurt(best.id, dmg * dmt[CREEPS[best.k].arm], L.i)


## Trampoline: throw a pest a few cells back up the path.
func _bounce(d: Dictionary, L: Dictionary, n: int) -> void:
	var c := cell_at(d.x, d.z)
	if c < 0:
		return
	for s in n:
		var cx := c % COLS
		var cy := c / COLS
		var best := -1
		var bd: float = L.dist[c]
		for dy in [-1, 0, 1]:
			for dx in [-1, 0, 1]:
				var nx: int = cx + dx
				var ny: int = cy + dy
				if (dx == 0 and dy == 0) or nx < 0 or nx >= COLS or ny < 0 or ny >= ROWS:
					continue
				var nc: int = ny * COLS + nx
				if L.kinds[nc] == 0 and L.dist[nc] != INF and L.dist[nc] > bd:
					bd = L.dist[nc]
					best = nc
		if best < 0:
			break
		c = best
	var cc := cell_center(c)
	d.x = cc.x
	d.z = cc.y
	d.hop = 0.6
	d.imm = BOUNCE_IMMUNE   # (two trampolines can't juggle a pest forever)


# ------------------------------------------------------------------ economy + rush hour

func _income_tick(dt: float) -> void:
	_income_t -= dt
	if _income_t > 0.0:
		return
	_income_t = INCOME_T
	for L in lanes:
		if L.alive:
			L.gold += BASE_INCOME + L.inc + int(L.tgold)   # (+ sunflowers, snack bars: race economy gadgets)


func _rush_tick(dt: float) -> void:
	if _clock < RUSH_AT:
		return
	if _rush_n == 0:
		_rush_n = 1
		_rush_t = 3.0
		game.announce("RUSH HOUR! The whole neighborhood is sending pests at everyone", true)
	_rush_t -= dt
	if _rush_t > 0.0:
		return
	_rush_t = RUSH_T
	for L in lanes:
		if not L.alive:
			continue
		# A gentler ramp than before (2 + n mowers, n/2 trucks): rush hour ends matches, it shouldn't wipe
		# every yard on the same tick.
		# From the 4th wave (~14:00) the neighbourhood sends tier-II pests (riding mowers, garbage trucks,
		# cargo drones), so late defences that hold tier I still get tested.
		# One more of them each wave from the 4th, so it ramps instead of hitting everyone like a wall.
		var big := maxi(0, _rush_n - 3)
		for k in 2 + _rush_n / 2:
			L.rq.append([C_MOWER + (TIER_N if k < big else 0), -1])
		for k in _rush_n / 3:
			L.rq.append([C_TRUCK + (TIER_N if k < big / 3 else 0), -1])
		if _rush_n >= 4:
			for k in _rush_n / 2:
				L.rq.append([C_DRONE + (TIER_N if k < big / 2 else 0), -1])
		# No clock to end it (owner, 2026-12-03): from the 22nd wave (20:00, OVERTIME_AT) tier-III pests every
		# other wave, one more each time (with the HP doubling, the escalation that replaces the 20-minute end).
		if _rush_n >= 22 and _rush_n % 2 == 0:
			for k in (_rush_n - 20) / 2:
				L.rq.append([[C_GNOME, C_RACCOON, C_DRONE][k % 3] + 2 * TIER_N, -1])
	_rush_n += 1


# ------------------------------------------------------------------ input (server)
## Everything is done with the cursor and the command card (_srv_req). The mouse buttons still reach the
## body as grab / use: mask them for people, so clicking the lawn doesn't make your kid grab the air.
## (Slap stays: right click cancels in the UI and gives a harmless slap.)

func _mask_tick() -> void:
	for p in players():
		if int(p.peer_id) > 0 and not Net.is_bot(p.peer_id):
			p.button_mask = ~(2 | 8)


func _tell(pid: int, text: String) -> void:
	if pid == 1:
		_c_tell(text)
	elif pid > 0 and multiplayer.get_peers().has(pid):
		rpc_id(pid, "_c_tell", text)


# ------------------------------------------------------------------ bots
## Bots walk to the tile (or the send pad) and then act. They follow a serpentine maze plan, keep their
## gadget value in line with what has been sent at them, and spend the rest on sends.

## The classic WC3 LTW maze: a wall on every other row (2, 4 ... 16), each open at alternate ends, so the
## pests walk a one-tile corridor the width of the yard eight times (about 100 tiles instead of 18). Walls
## go up middle first, one at a time (a half wall does nothing); each wall's middle tile is a special,
## which then covers the corridors on both sides of it. Later specials go in the walls' third points.
## Every race fills the same roles (ltw_races.gd): the plan is written in the backyard's kinds (T_*), which
## are the role slots + 1, and mapped to the yard's race.
func _bot_plan(i: int) -> Array:
	var flip := randf() < 0.5
	var race := maxi(0, int(lanes[i].race))
	var rows := [8, 10, 6, 12, 4, 14, 2, 16]
	var mid := {2: T_LAUNCHER, 4: T_BBQ, 6: T_LAUNCHER, 8: T_POOL, 10: T_BBQ, 12: T_LAUNCHER, 14: T_TRAMP, 16: T_BBQ}
	var thirds := {6: [T_BBQ, T_LAUNCHER], 8: [T_LAUNCHER, T_BBQ], 10: [T_POOL, T_LAUNCHER], 12: [T_BBQ, T_TRAMP]}
	var plan: Array = []
	for r in rows:
		var gap := 0 if ((r / 2) % 2 == 0) != flip else COLS - 1
		plan.append([r * COLS + 5, kind_for(race, mid[r] - 1)])
		for d in range(1, COLS):
			for col in [5 - d, 5 + d]:
				if col < 0 or col >= COLS or col == gap:
					continue
				var k: int = T_SPRINKLER
				if thirds.has(r) and (col == 2 or col == 8):
					k = thirds[r][0 if col == 2 else 1]
				plan.append([r * COLS + col, kind_for(race, k - 1)])
	return plan


func _bots_tick(dt: float) -> void:
	for L in lanes:
		if L.alive and ((L.bot and _bots_on) or (_autopilot and L.pid == 1) or Net.is_bot(L.pid)):   # (--bot clients too)
			_bot(L, dt)


func _bot(L: Dictionary, dt: float) -> void:
	var br: Dictionary = L.brain
	if br.is_empty():
		br.merge({"think": randf_range(1.0, 3.0), "plan": _bot_plan(L.i), "pi": 0, "skill": randf_range(0.8, 1.2), "act": {}, "walk": 0.0})
	var p = game.players_by_peer.get(L.pid)
	var act: Dictionary = br.act
	if not act.is_empty():
		br.walk += dt
		var goal: Vector3 = _w(L.i, act.at, 0.0)
		var arrived: bool = _instant or p == null or not is_instance_valid(p) or Vector2(p.global_position.x - goal.x, p.global_position.z - goal.z).length() < 0.55 or br.walk > 7.0
		if not arrived:
			var to: Vector3 = goal - p.global_position
			var m := Vector2(to.x, to.z).normalized() * 0.85
			game.inputs[L.pid] = {"m": m, "r": m, "a": Vector3(m.x, 0, m.y), "b": 0}
			return
		if p != null and is_instance_valid(p) and L.pid < 0:
			game.inputs[L.pid] = {"m": Vector2.ZERO, "r": Vector2.ZERO, "a": Vector3.FORWARD, "b": 0}
		_bot_do(L, act)
		br.act = {}
		br.think = randf_range(0.6, 1.4) / br.skill
		return
	br.think -= dt
	if br.think > 0.0:
		return
	br.think = randf_range(1.2, 2.2) / br.skill
	var a := _bot_decide(L)
	if not a.is_empty():
		br.act = a
		br.walk = 0.0


func _bot_decide(L: Dictionary) -> Dictionary:
	var br: Dictionary = L.brain
	var danger: bool = _clock - float(L.lost_at) < 25.0
	# Keep about half of everything spent in gadgets, more if a lot has been sent at us.
	var want_def: float = maxf(0.5 * br.skill * (float(L.worth) + float(sent_gold.get(L.pid, 0))), float(L.threat) * 0.5) + 40.0
	if danger:
		want_def *= 1.3
	# Drones coming? Make sure there are launchers.
	var drones := 0
	for e in L.queue:
		if CREEPS[e[0]].get("fly", false):
			drones += 1
	for id in creeps:
		if creeps[id].lane == L.i and CREEPS[creeps[id].k].get("fly", false):
			drones += 1
	var launchers := 0
	for c in L.towers:
		var tk: int = L.towers[c].k
		if slot_of(tk) == 1 or (slot_of(tk) != 4 and L.towers[c].l == 4 and bool(stat(tk, int(L.lvls[c])).air)):
			launchers += L.towers[c].l
	if (drones > 0 or _clock > 300.0) and launchers < 2 + int(_clock / 200.0):
		var a := _bot_launcher(L)
		if not a.is_empty():
			return a
	var eco := _bot_econ(L)
	if not eco.is_empty():
		return eco
	if L.worth < want_def or danger and L.gold > 80:
		var d := _bot_defend(L)
		# Nothing left to buy (maze full and maxed) or saving up: send instead once there's plenty.
		if not d.is_empty() or L.gold < 150.0:
			return d
	return _bot_send(L)


func _bot_launcher(L: Dictionary) -> Dictionary:
	var air := kind_for(int(L.race), 1)
	var best := -1
	for c in L.towers:
		var tw: Dictionary = L.towers[c]
		if tw.k == air and tw.l < 3 and not busy_of(L, c) and (best < 0 or tw.l < L.towers[best].l):
			best = c
	if best >= 0 and L.gold >= TOWERS[air].cost[L.towers[best].l]:
		return {"do": "up", "cell": best, "at": cell_center(best)}
	for e in L.brain.plan:
		if e[1] == air and L.kinds[e[0]] == 0 and build_problem(L.i, e[0]) == "":
			if L.gold >= TOWERS[air].cost[0]:
				return {"do": "build", "cell": e[0], "kind": air, "at": cell_center(e[0])}
			return {}
	return {}


## Races with an economy gadget (sunflowers, the snack bar is a branch): a few early, built into the maze
## walls in place of wall pieces (WC3 LTW economy builders bank their gold towers early).
func _bot_econ(L: Dictionary) -> Dictionary:
	var sk := kind_for(int(L.race), 4)
	if int(stat(sk, 1).get("gold", 0)) <= 0 or _clock < 180.0 or _clock > 720.0 or L.towers.size() < 16 or _clock - float(L.lost_at) < 40.0:
		return {}
	var have := 0
	for c in L.towers:
		if L.towers[c].k == sk:
			have += 1
	if have >= mini(4, 1 + int((_clock - 180.0) / 150.0)) or L.gold < TOWERS[sk].cost[0] + 40:
		return {}
	var wall := kind_for(int(L.race), 0)
	var plan: Array = L.brain.plan
	for j in range(int(L.brain.pi), plan.size()):
		var e: Array = plan[j]
		if e[1] == wall and L.kinds[e[0]] == 0 and build_problem(L.i, e[0]) == "":
			return {"do": "build", "cell": e[0], "kind": sk, "at": cell_center(e[0])}
	return {}


func _bot_defend(L: Dictionary) -> Dictionary:
	var br: Dictionary = L.brain
	var plan: Array = br.plan
	var built: int = L.towers.size()
	# Mostly build the maze first (its first four walls); then alternate with upgrades.
	var prefer_up := built >= 40 and randf() < 0.5
	if not prefer_up:
		while br.pi < plan.size():
			var e: Array = plan[br.pi]
			if L.kinds[e[0]] != 0:
				br.pi += 1
				continue
			if build_problem(L.i, e[0]) != "":
				if _creep_near_cell(L.i, e[0]):
					break   # try again later
				br.pi += 1
				continue
			if L.gold >= TOWERS[e[1]].cost[0]:
				return {"do": "build", "cell": e[0], "kind": e[1], "at": cell_center(e[0])}
			return {}
	# Upgrade the cheapest thing (specials first on ties).
	var best := -1
	var bc := 99999
	for c in L.towers:
		var tw: Dictionary = L.towers[c]
		if tw.l >= 3 or busy_of(L, c):
			continue
		var cost: int = TOWERS[tw.k].cost[tw.l] - (5 if slot_of(tw.k) != 0 else 0)
		if cost < bc:
			bc = cost
			best = c
	if best >= 0:
		if L.gold >= TOWERS[L.towers[best].k].cost[L.towers[best].l]:
			return {"do": "up", "cell": best, "at": cell_center(best)}
		return {}
	return _bot_tech(L)


## Everything at level 3: research what we have most of, then turn level-3 gadgets into branches
## (each bot has a favourite branch per gadget).
func _bot_tech(L: Dictionary) -> Dictionary:
	var br: Dictionary = L.brain
	if not br.has("fav"):
		br.fav = []
		for k in TOWERS.size():
			br.fav.append(randi() % 2)
	var n3 := {}
	for c in L.towers:
		if L.towers[c].l == 3:
			n3[L.towers[c].k] = int(n3.get(L.towers[c].k, 0)) + 1
	var bk := -1
	for k in n3:
		if int(L.res[k]) == 0 and (bk < 0 or int(n3[k]) > int(n3[bk])):
			bk = k
	if bk >= 0 and int(L.res.count(1)) == 0:
		if L.gold >= RESEARCH_COST[bk]:
			return {"do": "res", "kind": bk, "at": Vector2(DRIVE_X, 0.0)}
		return {}
	var best := -1
	for c in L.towers:
		var tw: Dictionary = L.towers[c]
		if tw.l == 3 and int(L.res[tw.k]) == 2 and not busy_of(L, c) and (best < 0 or slot_of(tw.k) != 0):
			best = c
	if best < 0:
		return {}
	var b: int = br.fav[L.towers[best].k]
	if L.gold >= BRANCH[L.towers[best].k][b].cost:
		return {"do": "up", "cell": best, "b": b, "at": cell_center(best)}
	return {}


func _bot_send(L: Dictionary) -> Dictionary:
	var t := target_of(L.i)
	if t < 0:
		return {}
	var tl: Dictionary = lanes[t]
	var air := 0
	for c in tl.towers:
		var tw: Dictionary = tl.towers[c]
		if bool(stat(tw.k, int(tl.lvls[c])).air):
			air += mini(int(tw.l), 3)
	var arm_mult := _defence_vs(tl)
	var early := not unlocked(TIER_N)
	var opts: Array = []
	var wsum := 0.0
	# Only the top two open tiers: late, tier-I pests just clog the gate (one pest in every SPAWN_GAP).
	var top := 0
	for ti in TIERS:
		if unlocked(ti * TIER_N):
			top = ti
	# Once a new tier is open, often save up for it rather than spend on the one below (WC3 players do).
	var lo := top - 1
	if top >= 1 and randf() < 0.55:
		lo = top
	for k in CREEPS.size():
		if k / TIER_N < lo or not unlocked(k) or L.gold < CREEPS[k].cost or int(L.stock[k]) <= 0:
			continue
		var cd: Dictionary = CREEPS[k]
		var w: float = 1.0 + cd.cost / 20.0
		if early:
			w *= 0.5 + 6.0 * float(cd.inc) / float(cd.cost)   # tier I: send for income (WC3 openings)
		if cd.get("fly", false) and air < 3 + 2 * (k / TIER_N):
			w *= 3.0
		if cd.get("boss", false):
			w *= 2.0
		# Send what their maze is weak against (their damage types vs its armour).
		var m: float = arm_mult.get(str(cd.arm), 1.0)
		w /= maxf(0.4, m * m)
		opts.append([k, w])
		wsum += w
	if opts.is_empty():
		return {}
	var roll := randf() * wsum
	var k: int = opts[0][0]
	for o in opts:
		roll -= o[1]
		if roll <= 0.0:
			k = o[0]
			break
	return {"do": "send", "kind": k, "at": Vector2(DRIVE_X, SEND_Z[k % TIER_N])}


## What yard tl's gadgets do to each armour on average (damage-weighted MULT), {} with no gadgets.
func _defence_vs(tl: Dictionary) -> Dictionary:
	var by_dt := {}
	var tot := 0.0
	for c in tl.towers:
		var tw: Dictionary = tl.towers[c]
		var S := stat(tw.k, int(tl.lvls[c]))
		var dps: float = float(S.dmg) / maxf(0.2, float(S.cd))
		by_dt[S.dt] = float(by_dt.get(S.dt, 0.0)) + dps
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


func _bot_do(L: Dictionary, a: Dictionary) -> void:
	match a.do:
		"build":
			build(L.i, a.cell, a.kind)
		"up":
			upgrade(L.i, a.cell, int(a.get("b", 0)))
		"res":
			research(L.i, a.kind)
		"send":
			# Standing at the pad: send a few while it's affordable (keeps a little for defence). If the
			# target is already leaking or low, push harder (WC3: pile on a yard that's going under).
			var t := target_of(L.i)
			var weak: bool = t >= 0 and (int(lanes[t].lives) <= 8 or _clock - float(lanes[t].lost_at) < 15.0)
			var n := 0
			while n < (9 if weak else 4) and L.gold - CREEPS[a.kind].cost >= 0.0:
				if send(L.i, a.kind) != "":
					break
				n += 1
				if L.worth < float(L.threat) * 0.4 + 40.0:
					break


# ------------------------------------------------------------------ main loop (server)

func server_tick(dt: float) -> void:
	if Net.lab.begins_with("ltw"):
		_lab_tick(dt)
	if _shot_at.size() == 2 and _clock > 2.0:   # --ltw-at=dx,z (screenshots): put the host there once
		var hp = game.players_by_peer.get(1)
		var hl := _lane_of_pid(1)
		if hp != null and hl >= 0:
			respawn(hp, _w(hl, Vector2(_shot_at[0], _shot_at[1]), 1.0))
		_shot_at = []
	_lanes_tick()
	_sync_tick()
	_mask_tick()
	if _picking:
		_pick_tick(dt)
	else:
		for s in _sim_mult:
			_sim(dt)
	_net_t -= dt
	if _net_t <= 0.0:
		_net_t = NET_T
		_send_creeps()
	_cs_t -= dt
	if _cs_t <= 0.0:
		_cs_t = 0.25
		var st := _shared_state()
		_nb([st])
		_c_state(st.duplicate(true))   # (it unpacks in place; peers get the packed one)
		for pid in _synced:
			if pid != 1 and multiplayer.get_peers().has(pid):
				rpc_id(pid, "_c_state", st)
	_check_end()


func _sim(dt: float) -> void:
	if _winner >= 0:
		return
	_clock += dt
	if time_left > 0.0:   # (a forced end counting down; there's no match clock)
		time_left = maxf(0.0, time_left - dt)
	if not _quiet:
		_bots_tick(dt)
	_income_tick(dt)
	_stock_tick(dt)
	_research_tick(dt)
	_work_tick(dt)
	if not _quiet:
		_rush_tick(dt)
	_queue_tick(dt)
	_creeps_tick(dt)
	_towers_tick(dt)


func _check_end() -> void:
	if _winner >= 0 or _quiet:
		return
	var alive := _alive_lanes()
	if alive.size() <= 1:
		_winner = alive[0] if alive.size() == 1 else _last_out()
		_over_why = "last yard standing"
		return
	if _had_humans and not _autopilot:
		var human_alive := false
		for L in lanes:
			if not L.bot and L.alive:
				human_alive = true
		if not human_alive:
			_winner = _best_of(alive)
			_over_why = "every human yard is overrun; the bots split the block"
			return
	if time_left == 0.0:
		_winner = _best_of(alive)
		_over_why = "time's up: most lives left"


## Everyone left went out on the same tick: whoever held out longest (out_at), then the best income.
func _last_out() -> int:
	var best := -1
	for L in lanes:
		if best < 0 or float(L.out_at) > float(lanes[best].out_at) or (float(L.out_at) == float(lanes[best].out_at) and L.inc > lanes[best].inc):
			best = L.i
	return maxi(best, 0)


func _best_of(ids: Array) -> int:
	var best: int = ids[0]
	for i in ids:
		var a: Dictionary = lanes[i]
		var b: Dictionary = lanes[best]
		if a.lives > b.lives or (a.lives == b.lives and a.inc > b.inc):
			best = i
	return best


func is_over() -> bool:
	if Net.lab.begins_with("ltw") and not _lab_done:
		return false
	return _winner >= 0


func on_player_fell(p) -> void:
	var li := _lane_of_pid(p.peer_id)
	respawn(p, _w(li, Vector2(0, HALF_L + 1.4), 1.2) if li >= 0 else Vector3(0, 1.2, -HALF_L - 5.5))


func _exit_tree() -> void:
	if game == null:
		return
	for k in game.inputs.keys():
		if int(k) < 0:
			game.inputs.erase(k)


# ------------------------------------------------------------------ network: pests + shared state

func _send_creeps() -> void:
	var n := creeps.size()
	var buf := PackedByteArray()
	buf.resize(2 + n * 10)
	buf.encode_u16(0, n)
	var o := 2
	for id in creeps:
		var d: Dictionary = creeps[id]
		buf.encode_u16(o, id)
		buf.encode_u8(o + 2, d.lane)
		buf.encode_u8(o + 3, d.k)
		buf.encode_s16(o + 4, int(d.x * 100.0))
		buf.encode_s16(o + 6, int(d.z * 100.0))
		buf.encode_u8(o + 8, clampi(int(d.hp / d.max * 255.0), 1, 255))
		buf.encode_u8(o + 9, (1 if d.slow_t > 0.0 else 0) | (2 if d.hop > 0.0 else 0))
		o += 10
	var tail := PackedByteArray()
	tail.resize(2)
	tail.encode_u16(0, _nshots)
	buf.append_array(tail)
	buf.append_array(_shots)
	_shots = PackedByteArray()
	_nshots = 0
	_last_packet = buf.size()
	_nb([buf])
	if not Net.dedicated:
		_c_creeps(buf)
	for pid in _synced:
		if pid != 1 and multiplayer.get_peers().has(pid):
			rpc_id(pid, "_c_creeps", buf)


var _last_packet := 0


## Research state / seconds left of the yard's own race, by card slot (0-4).
func _res_left(L: Dictionary) -> Array:
	var out: Array = []
	for s in Races.SLOTS:
		var k := kind_for(maxi(0, int(L.race)), s)
		out.append(ceili(float(L.res_t[k])) if int(L.res[k]) == 1 else 0)
	return out


## The race a yard shows: -1 = not picked yet, Races.RANDOM = picked RANDOM (hidden until the pick ends).
func _race_shown(L: Dictionary) -> int:
	if int(L.race) < 0:
		return -1
	return Races.RANDOM if _picking and L.rnd else int(L.race)


func _shared_state() -> Dictionary:
	var l: Array = []
	var inc: Array = []
	for L in lanes:
		var coming: Array = []
		coming.resize(CREEPS.size())
		coming.fill(0)
		for e in L.queue + L.rq:
			coming[e[0]] += 1
		inc.append(coming)
		# Stock, refill %, research state and seconds left, gadget count: one packed array (ltw_net budget).
		var pk := PackedByteArray()
		for k in CREEPS.size():
			pk.append(clampi(int(L.stock[k]), 0, 255))
		for k in CREEPS.size():
			pk.append(clampi(int(float(L.st_t[k]) / float(CREEPS[k].rs) * 100.0), 0, 100))
		for s in Races.SLOTS:
			pk.append(int(L.res[kind_for(maxi(0, int(L.race)), s)]))
		for v in _res_left(L):
			pk.append(clampi(int(v), 0, 255))
		pk.append(mini(L.towers.size(), 255))
		pk.append(_race_shown(L) + 1)
		l.append([L.pid, L.name, L.lives, L.alive, int(L.gold), int(BASE_INCOME + L.inc + int(L.tgold)), target_of(L.i), int(path_len(L.dist) * 10.0), pk])
	for id in creeps:
		var d: Dictionary = creeps[id]
		inc[d.lane][d.k] += 1
	for j in inc.size():   # (18 kinds per yard: bytes keep ltw_net in budget)
		var pb := PackedByteArray()
		for x in inc[j]:
			pb.append(mini(int(x), 255))
		inc[j] = pb
	var st := {"l": l, "c": inc, "it": ceili(_income_t), "el": int(_clock), "rush": _clock >= RUSH_AT}
	if _picking:
		st.pick = ceili(_pick_t)
	return st


# ------------------------------------------------------------------ HUD + prompts

func hud() -> Dictionary:
	if _picking:
		return {"title": "", "timer": -1.0, "lines": [], "center": ""}   # (the race card has the screen)
	var lines: Array = []
	# Who sends to whom: a ring, 3 yards per line (short names so it stays clear of the title).
	lines.append("WHO SENDS TO WHOM (lives):")
	var ring: Array = []
	for L in lanes:
		ring.append("%s %s" % [str(L.name).trim_prefix("Bot ").left(9), ("%d" % L.lives) if L.alive else "OUT"])
	for j in range(0, ring.size(), 3):
		var chunk := PackedStringArray(ring.slice(j, j + 3))
		lines.append("  " + " > ".join(chunk) + (" >" if j + 3 < ring.size() else " > %s" % str(ring[0]).get_slice(" ", 0)))
	lines.append("Income every %d s  (next in %d s)" % [int(INCOME_T), ceili(_income_t)])
	var nxt := ""
	for k in CREEPS.size():
		if not unlocked(k):
			var s := int(CREEPS[k].unlock - _clock)
			nxt = "Next unlock: %s in %d:%02d" % [CREEPS[k].name, s / 60, s % 60]
			break
	if nxt != "":
		lines.append(nxt)
	if _clock >= RUSH_AT:
		lines.append("RUSH HOUR: free pests for everyone every %d s" % int(RUSH_T))
	return {"title": title, "timer": time_left, "lines": lines, "center": ""}


## Key chips only (the card, the ghost and the tooltips say the rest).
func prompt_for(_p) -> String:
	if _hud == null or _cl.is_empty():
		return ""
	if _hud.placing >= 0:
		return "{grab} place    {slap} cancel" if LtwHud.Controls.using_pad else "{grab} place    [Shift] keep placing    {slap} cancel"   # (a pad has no keep-placing modifier)
	if _sel >= 0:
		return "{slap} back" if LtwHud.Controls.using_pad else "[Esc] back"
	return ""


func _would_block(li: int, c: int) -> bool:
	var k2: PackedByteArray = _vis_kinds[li].duplicate()
	k2[c] = 1
	return compute_dist(k2)[ENTRY] == INF


func results_text() -> String:
	var lines: Array = []
	var w: Dictionary = lanes[_winner] if _winner >= 0 else {}
	if not w.is_empty():
		lines.append("%s WINS! (%s, %d lives left)" % [w.name, _over_why, w.lives])
		if not w.bot:
			note_all([w.pid], "Line Tower Wars win")
	# Placings: the winner, then whoever lasted longest.
	var order: Array = [_winner]
	var rest := _alive_lanes()
	rest.erase(_winner)
	rest.sort_custom(func(a, b): return lanes[a].lives > lanes[b].lives)
	order.append_array(rest)
	var outs := _out_order.duplicate()
	outs.reverse()
	order.append_array(outs)
	var place: Array = []
	for j in order.size():
		var L: Dictionary = lanes[order[j]]
		place.append("%d. %s  (%s, %s, income %d)" % [j + 1, L.name, Races.RACES[clampi(int(L.race), 0, Races.N - 1)].name, ("%d lives" % L.lives) if L.alive else "overrun", int(BASE_INCOME + L.inc)])
	lines.append("  ".join(PackedStringArray(place)))
	lines.append("")
	var inc := {}
	var maze := {}
	for L in lanes:
		if not L.bot:
			inc[L.pid] = BASE_INCOME + L.inc
			maze[L.pid] = path_len(L.dist)
	award(lines, inc, "Tycoon: %s (income %d)")
	award(lines, _humans(kills), "Exterminator: %s (%d pests)")
	award(lines, _humans(leaks_caused), "Worst neighbor: %s (%d lives taken)")
	award(lines, maze, "Architect: %s (a %d-tile maze)")
	award(lines, _humans(lives_lost), "Leaky: %s (%d pests got in)", "shame")
	return "\n".join(PackedStringArray(lines))


func _humans(d: Dictionary) -> Dictionary:
	var out := {}
	for k in d:
		if int(k) > 0:
			out[k] = d[k]
	return out


# ------------------------------------------------------------------ client side: visuals and the panel

var _cl: Array = []          # shared lane state from the server
var _cc: Array = []          # what's coming per lane
var _cit := 0
var _cel := 0
var _crush := false
var _cpick := -1             # the race pick's seconds left (-1 = not picking)
var _rcard = null            # the race pick card (scripts/ui/ltw_race_card.gd)
var _vis_kinds: Array = []
var _vis_lvls: Array = []
var _vis_busy: Array = []    # per lane: 0 / 1 building / 2 upgrading (WC3 construction)
var _busy_at: Array = []     # per lane: {cell: [local msec it started, seconds it takes]}
var _wbars := {}             # Vector2i(lane, cell) -> the little progress bar over a working gadget
var _vis_nxt: Array = []
var _signs: Array = []
var _troots: Array = []      # per lane: Node3D holding gadget visuals
var _tnodes: Array = []      # per lane: {cell: [node, kind, lvl]}
var _paths: Array = []       # per lane: MultiMeshInstance3D
var _cv := {}                # pest id -> {n, to, k, bar, hp, lane}
var _proj: Array = []        # [node, from, to, t, dur]
var _hl: Node3D = null
var _hl_mat: StandardMaterial3D = null
var _ring: MeshInstance3D = null
var _my_lives := -1
static var _meshes := {}


@rpc("authority", "call_remote", "reliable")
func _c_grid(i: int, kinds: PackedByteArray, packed: PackedByteArray) -> void:
	if i >= _vis_kinds.size():
		return
	if kinds.is_empty():
		kinds = _vis_kinds[i]
	var path_changed: bool = kinds != _vis_kinds[i]
	_vis_kinds[i] = kinds.duplicate()
	var lvls := packed.duplicate()
	var busy := PackedByteArray()
	busy.resize(lvls.size())
	for c in lvls.size():
		busy[c] = lvls[c] >> 4
		lvls[c] = lvls[c] & 15
	_vis_lvls[i] = lvls
	var ba: Dictionary = _busy_at[i]
	for c in busy.size():
		if busy[c] == 0:
			ba.erase(c)
		elif busy[c] != _vis_busy[i][c] or not ba.has(c):
			ba[c] = [Time.get_ticks_msec(), work_time(int(busy[c]), int(lvls[c]))]
	_vis_busy[i] = busy.duplicate()
	if path_changed:
		_vis_nxt[i] = compute_next(_vis_kinds[i], compute_dist(_vis_kinds[i]))
	if Net.dedicated:
		return
	_redraw_towers(i)
	if path_changed:
		_redraw_path(i)


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_state(d: Dictionary) -> void:
	for r in d.l:   # unpack the per-yard bytes: [8] stock, [9] refill %, [10] gadgets, [11] research, [12] research s left (by card slot), [13] race
		if r.size() == 9 and r[8] is PackedByteArray:
			var pk: PackedByteArray = r[8]
			var nc := CREEPS.size()
			var nt := Races.SLOTS
			r[8] = Array(pk.slice(0, nc))
			r.append(Array(pk.slice(nc, 2 * nc)))
			r.append(int(pk[2 * nc + 2 * nt]))
			r.append(Array(pk.slice(2 * nc, 2 * nc + nt)))
			r.append(Array(pk.slice(2 * nc + nt, 2 * nc + 2 * nt)))
			r.append(int(pk[2 * nc + 2 * nt + 1]) - 1)
	_cpick = int(d.get("pick", -1))
	_cl = d.l
	_cc = d.c
	_cit = d.it
	_cel = d.el
	_crush = d.rush
	if Net.dedicated:
		return
	_state_sounds()
	if OS.has_environment("LTW_DEBUG") and not game.is_server and _cel % 5 == 0:
		var nt := 0
		for g in _vis_kinds:
			for x in g:
				nt += 1 if x != 0 else 0
		print("LTWC t=%d lanes=%d gadgets=%d pest_visuals=%d me=%d" % [_cel, n_lanes, nt, _cv.size(), _lane_of_pid(Net.my_id())])
	for i in mini(_signs.size(), _cl.size()):
		var s: Dictionary = _signs[i]
		var me: Array = _cl[i]
		var from := -1
		for j in _cl.size():
			if int(_cl[j][6]) == i and _cl[j][3]:
				from = j
		(s.owner as Label3D).text = "%s'S YARD\n%s" % [str(me[1]).to_upper(), ("%d lives   income %d" % [me[2], me[5]]) if me[3] else "OVERRUN"]
		(s.owner as Label3D).visible = i != _lane_of_pid(Net.my_id())   # your own: the HUD has it
		(s.gate as Label3D).text = ("PESTS FROM %s" % str(_cl[from][1]).to_upper()) if from >= 0 and me[3] else ""


## Your own yard: the payout (the income clock wrapping round) and research finishing.
func _state_sounds() -> void:
	var li := _my_lane()
	if li < 0 or li >= _cl.size() or not _cl[li][3]:
		_snd_cit = -1
		return
	if _snd_cit >= 0 and _cit > _snd_cit + 2 and not _picking:
		Sfx.income()
	_snd_cit = _cit
	var res: Array = _cl[li][11] if _cl[li].size() > 11 else []
	if res.size() == _snd_res.size():
		for s in res.size():
			if int(_snd_res[s]) == 1 and int(res[s]) == 2:
				Sfx.research_done()
	_snd_res = res.duplicate()


@rpc("authority", "call_remote", "reliable")
func _c_tell(text: String) -> void:
	if _hud != null and text != "":
		_hud.flash(text[0].to_upper() + text.substr(1))


func _mesh(key: String, make: Callable) -> Mesh:
	if not _meshes.has(key):
		_meshes[key] = make.call()
	return _meshes[key]


func _part(parent: Node3D, key: String, make: Callable, c: Color, pos: Vector3, rot := Vector3.ZERO) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	mi.mesh = _mesh(key, make)
	mi.material_override = Build.mat(c)
	mi.position = pos
	mi.rotation_degrees = rot
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent.add_child(mi)
	return mi


static func _box(s: Vector3) -> Callable:
	return func():
		var m := BoxMesh.new()
		m.size = s
		return m


static func _sph(r: float) -> Callable:
	return func():
		var m := SphereMesh.new()
		m.radius = r
		m.height = r * 2.0
		m.radial_segments = 12
		m.rings = 6
		return m


static func _cyl(r: float, h: float, r2 := -1.0) -> Callable:
	return func():
		var m := CylinderMesh.new()
		m.top_radius = r if r2 < 0.0 else r2
		m.bottom_radius = r
		m.height = h
		m.radial_segments = 12
		return m


func _yard_tower_root(i: int) -> void:
	var root := Node3D.new()
	root.position = Vector3(lane_x(i, n_lanes), 0, 0)
	add_child(root)
	_troots.append(root)
	_tnodes.append({})
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.mesh = _mesh("dot", _box(Vector3(0.22, 0.03, 0.22)))
	mm.instance_count = COLS * ROWS
	mm.visible_instance_count = 0
	var mmi := MultiMeshInstance3D.new()
	mmi.multimesh = mm
	mmi.material_override = Build.mat(Color(1, 1, 1, 0.75))
	mmi.position = Vector3(lane_x(i, n_lanes), 0.04, 0)
	add_child(mmi)
	_paths.append(mmi)


func _redraw_path(i: int) -> void:
	if i >= _paths.size():
		return
	var mm: MultiMesh = _paths[i].multimesh
	var cells := path_cells(_vis_nxt[i])
	mm.visible_instance_count = cells.size()
	for j in cells.size():
		var cc := cell_center(cells[j])
		mm.set_instance_transform(j, Transform3D(Basis(), Vector3(cc.x, 0, cc.y)))


func _redraw_towers(i: int) -> void:
	if i >= _troots.size():
		return
	var nodes: Dictionary = _tnodes[i]
	var kinds: PackedByteArray = _vis_kinds[i]
	var lvls: PackedByteArray = _vis_lvls[i]
	var busy: PackedByteArray = _vis_busy[i]
	for c in nodes.keys():
		var e: Array = nodes[c]
		if kinds[c] != e[1] or lvls[c] != e[2] or busy[c] != e[3]:
			(e[0] as Node3D).queue_free()
			nodes.erase(c)
			_wbars.erase(Vector2i(i, c))
	for c in COLS * ROWS:
		if kinds[c] != 0 and not nodes.has(c):
			var n := _tower_visual(kinds[c], lvls[c], LANE_COLORS[i % LANE_COLORS.size()])
			if busy[c] != 0:
				_wbars[Vector2i(i, c)] = _scaffold(n, busy[c] == 1)
			var cc := cell_center(c)
			n.position = Vector3(cc.x, 0, cc.y)
			_troots[i].add_child(n)
			nodes[c] = [n, kinds[c], lvls[c], busy[c]]


## Seconds a construction (busy 1) / an upgrade from level byte lv (busy 2) takes.
static func work_time(busy: int, lv: int) -> float:
	return BUILD_T if busy == 1 else float(UP_T[mini(lv + 1, 4)])


## Client: seconds of work left on gadget c of yard li (0 = not working).
func work_left(li: int, c: int) -> float:
	if li < 0 or li >= _busy_at.size() or not _busy_at[li].has(c):
		return 0.0
	var w: Array = _busy_at[li][c]
	return maxf(0.0, float(w[1]) - (Time.get_ticks_msec() - int(w[0])) / 1000.0)


## WC3 construction look: wooden scaffold poles round the gadget (a new one sits squashed inside it) and
## a progress bar over it. Returns the bar's fill (scaled by _local_tick).
func _scaffold(n: Node3D, new: bool) -> Node3D:
	if new:
		for j in n.get_children():
			(j as Node3D).scale.y *= 0.45
			(j as Node3D).position.y *= 0.45
	var wood := Color(0.72, 0.52, 0.3)
	for a in 4:
		var x := 0.5 if a % 2 == 0 else -0.5
		var z := 0.5 if a < 2 else -0.5
		_part(n, "scf_p", _box(Vector3(0.07, 1.3, 0.07)), wood, Vector3(x, 0.65, z))
	_part(n, "scf_x", _box(Vector3(1.05, 0.06, 0.06)), wood, Vector3(0, 1.0, 0.5))
	_part(n, "scf_x", _box(Vector3(1.05, 0.06, 0.06)), wood, Vector3(0, 1.0, -0.5))
	_part(n, "scf_z", _box(Vector3(0.06, 0.06, 1.05)), wood, Vector3(0.5, 0.6, 0))
	_part(n, "scf_z", _box(Vector3(0.06, 0.06, 1.05)), wood, Vector3(-0.5, 0.6, 0))
	_part(n, "wbar_bg", _box(Vector3(1.0, 0.1, 0.12)), Color(0.1, 0.08, 0.15), Vector3(0, 1.55, 0))
	var fill := Node3D.new()
	fill.position = Vector3(-0.48, 1.55, 0)
	n.add_child(fill)
	_part(fill, "wbar_f", _box(Vector3(0.96, 0.12, 0.14)), Color(0.45, 1.0, 0.5), Vector3(0.48, 0, 0))
	fill.scale.x = 0.02
	return fill


func _tower_visual(k: int, lv: int, owner: Color) -> Node3D:
	var n := Node3D.new()
	var s := 1.0 + 0.12 * (mini(lv, 3) - 1)
	var base := _part(n, "tbase", _box(Vector3(1.15, 0.08, 1.15)), owner.lerp(Color(0.5, 0.45, 0.4), 0.5), Vector3(0, 0.04, 0))
	match k:
		T_SPRINKLER:
			_part(n, "spr_b", _cyl(0.22, 0.25), Color(0.2, 0.55, 0.25), Vector3(0, 0.2, 0))
			_part(n, "spr_p", _cyl(0.05, 0.5), Color(0.75, 0.75, 0.8), Vector3(0, 0.55, 0))
			_part(n, "spr_h", _box(Vector3(0.6, 0.06, 0.1)), Color(0.25, 0.6, 1.0), Vector3(0, 0.82, 0), Vector3(0, 30, 0))
			_part(n, "hedge", _box(Vector3(1.1, 0.35, 1.1)), Color(0.22, 0.48, 0.2), Vector3(0, 0.25, 0))
		T_LAUNCHER:
			_part(n, "bl_b", _box(Vector3(0.7, 0.7, 0.7)), Color(0.92, 0.9, 0.3), Vector3(0, 0.45, 0))
			_part(n, "bl_t", _cyl(0.14, 0.8), Color(0.2, 0.2, 0.22), Vector3(0, 1.0, -0.15), Vector3(-55, 0, 0))
			_part(n, "bl_ball", _sph(0.12), Color(0.8, 1.0, 0.2), Vector3(0.25, 0.92, 0.25))
		T_BBQ:
			_part(n, "bbq_k", _sph(0.42), Color(0.12, 0.12, 0.12), Vector3(0, 0.85, 0))
			_part(n, "bbq_l", _cyl(0.04, 0.8), Color(0.3, 0.3, 0.3), Vector3(0.25, 0.4, 0.2))
			_part(n, "bbq_l", _cyl(0.04, 0.8), Color(0.3, 0.3, 0.3), Vector3(-0.25, 0.4, 0.2))
			_part(n, "bbq_l", _cyl(0.04, 0.8), Color(0.3, 0.3, 0.3), Vector3(0, 0.4, -0.3))
			_part(n, "bbq_f", _sph(0.16), Color(1.0, 0.5, 0.1), Vector3(0, 1.22, 0))
		T_POOL:
			_part(n, "pool_r", _cyl(0.55, 0.3), Color(0.95, 0.5, 0.7), Vector3(0, 0.15, 0))
			_part(n, "pool_w", _cyl(0.48, 0.05), Color(0.35, 0.7, 1.0), Vector3(0, 0.31, 0))
			_part(n, "pool_duck", _sph(0.1), Color(1.0, 0.9, 0.1), Vector3(0.15, 0.38, 0.1))
		T_TRAMP:
			_part(n, "tr_m", _cyl(0.55, 0.06), Color(0.1, 0.1, 0.12), Vector3(0, 0.55, 0))
			_part(n, "tr_r", _cyl(0.6, 0.08, 0.6), Color(0.2, 0.45, 1.0), Vector3(0, 0.5, 0))
			for a in 4:
				var ang := a * PI * 0.5 + PI * 0.25
				_part(n, "tr_l", _cyl(0.04, 0.5), Color(0.6, 0.6, 0.65), Vector3(cos(ang) * 0.45, 0.25, sin(ang) * 0.45))
		_:   # the other races (ltw_races.gd)
			Build.add_parts(n, Races.parts(race_of_kind(k), slot_of(k)))
			if lv >= 4:
				Build.add_parts(n, Races.branch_parts(race_of_kind(k), slot_of(k), lv - 4))
	if lv >= 4 and k <= Races.SLOTS:
		_branch_bits(n, k, lv - 4)
	for j in n.get_children():
		if j != base:
			(j as Node3D).position *= Vector3(1, s, 1)
			(j as Node3D).scale = Vector3.ONE * s
	# Level pips (a branch: three pips and a star).
	for j in mini(lv, 3):
		_part(n, "pip", _sph(0.07), Color(1, 0.85, 0.2), Vector3(-0.4 + j * 0.2, 0.1, 0.5))
	if lv >= 4:
		_part(n, "pipstar", _box(Vector3(0.16, 0.16, 0.16)), Color(1.0, 0.45, 0.85) if lv == 5 else Color(0.4, 1.0, 1.0), Vector3(0.25, 0.12, 0.5), Vector3(45, 45, 0))
	return n


## What a level-4 branch adds on top of its gadget (so you can read a maze at a glance).
func _branch_bits(n: Node3D, k: int, b: int) -> void:
	match [k, b]:
		[T_SPRINKLER, 0]:   # pressure washer: a yellow pump box and a long lance
			_part(n, "pw_box", _box(Vector3(0.45, 0.35, 0.35)), Color(1.0, 0.8, 0.1), Vector3(0, 0.55, 0.25))
			_part(n, "pw_lance", _cyl(0.04, 0.9), Color(0.2, 0.2, 0.25), Vector3(0, 0.9, -0.1), Vector3(-70, 0, 0))
		[T_SPRINKLER, 1]:   # snow cone machine: a white dome with a pink cone
			_part(n, "sc_dome", _sph(0.3), Color(0.92, 0.97, 1.0), Vector3(0, 0.75, 0))
			_part(n, "sc_cone", _cyl(0.16, 0.3, 0.02), Color(1.0, 0.45, 0.7), Vector3(0, 1.1, 0), Vector3(180, 0, 0))
		[T_LAUNCHER, 0]:   # pitching machine: two wheels
			for sx in [-0.22, 0.22]:
				_part(n, "pm_wheel", _cyl(0.2, 0.08), Color(0.15, 0.15, 0.18), Vector3(sx, 1.05, 0.1), Vector3(0, 0, 90))
		[T_LAUNCHER, 1]:   # balloon cannon: a big blue water balloon on top
			_part(n, "bc_ball", _sph(0.28), Color(0.3, 0.6, 1.0), Vector3(0, 1.15, 0.15))
		[T_BBQ, 0]:   # smoker: a chimney
			_part(n, "sm_pipe", _cyl(0.1, 0.7), Color(0.25, 0.25, 0.28), Vector3(0.2, 1.4, 0))
			_part(n, "sm_puff", _sph(0.2), Color(0.75, 0.75, 0.75), Vector3(0.2, 1.85, 0))
		[T_BBQ, 1]:   # bug zapper: a glowing blue lantern
			_part(n, "bz_lamp", _box(Vector3(0.35, 0.5, 0.35)), Color(0.45, 0.55, 1.0), Vector3(0, 1.55, 0))
			_part(n, "bz_cap", _box(Vector3(0.45, 0.06, 0.45)), Color(0.15, 0.15, 0.18), Vector3(0, 1.83, 0))
		[T_POOL, 0]:   # wave pool: a blue slide
			_part(n, "wp_slide", _box(Vector3(0.18, 0.05, 0.8)), Color(0.3, 0.55, 1.0), Vector3(0.4, 0.5, 0), Vector3(30, 0, 0))
		[T_POOL, 1]:   # hot tub: a wooden rim and steam
			_part(n, "ht_rim", _cyl(0.6, 0.12, 0.6), Color(0.55, 0.35, 0.2), Vector3(0, 0.36, 0))
			_part(n, "ht_steam", _sph(0.18), Color(0.95, 0.95, 0.95), Vector3(0, 0.7, 0))
		[T_TRAMP, 0]:   # bounce house: a red-and-yellow castle on the mat
			_part(n, "bh_body", _box(Vector3(0.7, 0.4, 0.7)), Color(0.95, 0.3, 0.25), Vector3(0, 0.82, 0))
			for a in 4:
				var ang := a * PI * 0.5 + PI * 0.25
				_part(n, "bh_tower", _cyl(0.1, 0.35), Color(1.0, 0.85, 0.2), Vector3(cos(ang) * 0.35, 1.15, sin(ang) * 0.35))
		[T_TRAMP, 1]:   # super trampoline: a safety net ring
			_part(n, "st_net", _cyl(0.62, 0.5, 0.62), Color(0.1, 0.1, 0.12, 1.0), Vector3(0, 0.85, 0))
			_part(n, "st_rim", _cyl(0.66, 0.06), Color(0.2, 0.85, 0.4), Vector3(0, 1.1, 0))


func _creep_visual(k: int) -> Dictionary:
	var n := Node3D.new()
	# Tier II / III sends are a tier-I model (vis), scaled (sc), maybe recoloured (col) or crowned.
	var cd: Dictionary = CREEPS[k]
	var v := vis_of(k)
	var sc := float(cd.get("sc", 1.0))
	var m := Node3D.new()
	m.scale = Vector3.ONE * sc
	n.add_child(m)
	match v:
		C_GNOME:
			_part(m, "gn_b", _cyl(0.2, 0.4, 0.14), Color(0.25, 0.45, 0.9), Vector3(0, 0.2, 0))
			_part(m, "gn_f", _sph(0.14), Color(1.0, 0.8, 0.65), Vector3(0, 0.48, 0))
			_part(m, "gn_beard", _sph(0.12), Color(0.95, 0.95, 0.95), Vector3(0, 0.4, -0.09))
			_part(m, "gn_h", _cyl(0.15, 0.4, 0.0), Color(0.9, 0.15, 0.15), Vector3(0, 0.75, 0))
		C_RACCOON:
			_part(m, "rc_b", _box(Vector3(0.36, 0.3, 0.6)), Color(0.45, 0.45, 0.48), Vector3(0, 0.2, 0))
			_part(m, "rc_h", _sph(0.17), Color(0.5, 0.5, 0.52), Vector3(0, 0.35, -0.35))
			_part(m, "rc_m", _box(Vector3(0.3, 0.07, 0.05)), Color(0.08, 0.08, 0.08), Vector3(0, 0.38, -0.5))
			_part(m, "rc_t", _cyl(0.07, 0.45), Color(0.15, 0.15, 0.15), Vector3(0, 0.35, 0.45), Vector3(60, 0, 0))
		C_MOWER:
			_part(m, "mw_b", _box(Vector3(0.8, 0.35, 0.95)), Color(0.85, 0.2, 0.15), Vector3(0, 0.28, 0))
			_part(m, "mw_t", _box(Vector3(0.5, 0.2, 0.4)), Color(0.15, 0.15, 0.15), Vector3(0, 0.55, 0.1))
			for wx in [-0.42, 0.42]:
				for wz in [-0.35, 0.35]:
					_part(m, "mw_w", _cyl(0.13, 0.08), Color(0.1, 0.1, 0.1), Vector3(wx, 0.13, wz), Vector3(0, 0, 90))
		C_DRONE:
			_part(m, "dr_b", _box(Vector3(0.4, 0.15, 0.4)), Color(0.9, 0.9, 0.92), Vector3(0, 1.8, 0))
			_part(m, "dr_box", _box(Vector3(0.32, 0.26, 0.32)), Color(0.7, 0.55, 0.35), Vector3(0, 1.55, 0))
			for a in 4:
				var ang := a * PI * 0.5 + PI * 0.25
				_part(m, "dr_r", _cyl(0.16, 0.02), Color(0.2, 0.2, 0.2), Vector3(cos(ang) * 0.3, 1.9, sin(ang) * 0.3))
			_part(m, "dr_sh", _cyl(0.25, 0.01), Color(0, 0, 0, 0.3), Vector3(0, 0.03, 0))
		C_FLAMINGO:
			_part(m, "fl_b", _sph(0.16), Color(1.0, 0.45, 0.65), Vector3(0, 0.55, 0))
			_part(m, "fl_n", _cyl(0.035, 0.35), Color(1.0, 0.45, 0.65), Vector3(0, 0.8, -0.1), Vector3(-20, 0, 0))
			_part(m, "fl_hd", _sph(0.07), Color(1.0, 0.5, 0.7), Vector3(0, 0.98, -0.16))
			_part(m, "fl_l", _cyl(0.015, 0.45), Color(0.3, 0.3, 0.3), Vector3(0, 0.22, 0))
		C_TRUCK:
			_part(m, "tk_b", _box(Vector3(1.0, 0.95, 1.9)), Color(0.98, 0.95, 0.9), Vector3(0, 0.65, 0))
			_part(m, "tk_c", _box(Vector3(0.95, 0.5, 0.6)), Color(0.55, 0.8, 1.0), Vector3(0, 0.55, -1.2))
			_part(m, "tk_cone", _cyl(0.22, 0.5, 0.0), Color(1.0, 0.75, 0.55), Vector3(0, 1.4, 0.3), Vector3(180, 0, 0))
			_part(m, "tk_scoop", _sph(0.24), Color(1.0, 0.6, 0.8), Vector3(0, 1.75, 0.3))
			for wx in [-0.5, 0.5]:
				for wz in [-1.0, 0.6]:
					_part(m, "tk_w", _cyl(0.2, 0.12), Color(0.1, 0.1, 0.1), Vector3(wx, 0.2, wz), Vector3(0, 0, 90))
	if cd.has("col"):   # recolour the body (and a bear's head)
		for j in mini(2 if v == C_RACCOON else 1, m.get_child_count()):
			(m.get_child(j) as MeshInstance3D).material_override = Build.mat(cd.col)
	if cd.get("crown", false):
		_part(m, "crown", _cyl(0.17, 0.12, 0.2), Color(1.0, 0.82, 0.2), Vector3(0, 0.62, 0))
	var top := (2.1 if v == C_DRONE else (1.95 if v == C_TRUCK else 1.05)) * sc + (0.0 if sc <= 1.0 else 0.1)
	var bw := (1.0 if v == C_TRUCK else 0.6) * maxf(1.0, sc * 0.8)
	_part(n, "bar_bg%d" % k, _box(Vector3(bw, 0.07, 0.03)), Color(0.1, 0.1, 0.1), Vector3(0, top, 0))
	var bar := _part(n, "bar%d" % k, _box(Vector3(bw, 0.08, 0.04)), Color(0.3, 1.0, 0.3), Vector3(0, top, 0))
	add_child(n)
	return {"n": n, "bar": bar}


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_creeps(buf: PackedByteArray) -> void:
	if Net.dedicated or n_lanes <= 0 or buf.size() < 4:
		return
	var n := buf.decode_u16(0)
	var seen := {}
	var o := 2
	for j in n:
		var id := buf.decode_u16(o)
		var li := buf.decode_u8(o + 2)
		var k := buf.decode_u8(o + 3)
		var x := buf.decode_s16(o + 4) / 100.0
		var z := buf.decode_s16(o + 6) / 100.0
		var hp := buf.decode_u8(o + 8) / 255.0
		var fl := buf.decode_u8(o + 9)
		o += 10
		seen[id] = true
		var to := Vector3(lane_x(li, n_lanes) + x, 0.0, z)
		var v: Dictionary = _cv.get(id, {})
		if v.is_empty() or v.k != k:
			if not v.is_empty():
				(v.n as Node3D).queue_free()
			elif CREEPS[k].get("boss", false) and _snd_ready:
				Sfx.boss(to, li == _my_lane())   # a truck pulled up at the gate
			v = _creep_visual(k)
			v.k = k
			(v.n as Node3D).position = to
			_cv[id] = v
		v.li = li
		v.to = to
		v.hp = hp
		v.fl = fl
		var bar: MeshInstance3D = v.bar
		bar.scale.x = maxf(0.02, hp)
		bar.material_override = Build.mat(Color(0.3, 1.0, 0.3) if hp > 0.5 else (Color(1.0, 0.8, 0.2) if hp > 0.25 else Color(1.0, 0.25, 0.2)))
	for id in _cv.keys():
		if not seen.has(id):
			var v: Dictionary = _cv[id]
			var pos: Vector3 = (v.n as Node3D).position
			var mine: bool = int(v.get("li", -1)) == _my_lane() and _my_lane() >= 0
			if (v.to as Vector3).z >= DOOR_Z - 1.0:   # (the last position it was sent at, not the drawn one)
				if mine:
					Sfx.leak()   # one of yours got in
			elif float(v.hp) < 0.6:
				Sfx.pest_died(pos + Vector3.UP * 0.4, mine)
			if float(v.hp) < 0.6 and pos.z < DOOR_Z - 0.5:
				Fx.spawn(self, "poof", pos + Vector3.UP * 0.4, 0.4)
			(v.n as Node3D).queue_free()
			_cv.erase(id)
	var ns := buf.decode_u16(o)
	o += 2
	for j in ns:
		if o + 4 > buf.size():
			break
		var li := buf.decode_u8(o)
		var c := buf.decode_u8(o + 1)
		var id := buf.decode_u16(o + 2)
		o += 4
		if li < _vis_kinds.size() and _cv.has(id):
			_projectile(li, c, _vis_kinds[li][c], _cv[id].n.position)
	_snd_ready = true


const Fx = preload("res://scripts/fx.gd")
const Sfx = preload("res://scripts/modes/ltw_sfx.gd")
var _snd_ready := false   # (the first pest packet after joining doesn't honk for trucks already walking)
var _snd_cit := -1
var _snd_res: Array = []


func _projectile(li: int, c: int, k: int, to: Vector3) -> void:
	var cc := cell_center(c)
	var from := Vector3(lane_x(li, n_lanes) + cc.x, 0.9, cc.y)
	var S: Dictionary = stat(k, int(_vis_lvls[li][c])) if k > 0 and k < TOWERS.size() else {}
	if not S.is_empty():
		Sfx.fire(from, S)
	if _proj.size() > 80:
		if not S.is_empty():
			Sfx.hit(to + Vector3.UP * 0.4, S)   # (no ball to fly: it lands now)
		return
	var col := Color(0.4, 0.75, 1.0)
	var r := 0.09
	if k > Races.SLOTS:
		col = Races.dt_color(str(TOWERS[k].dt))
		r = 0.15 if float(TOWERS[k].get("splash", 0.0)) > 0.0 else 0.1
	match k:
		T_LAUNCHER:
			col = Color(0.8, 1.0, 0.2)
			r = 0.12
		T_BBQ:
			col = Color(1.0, 0.45, 0.1)
			r = 0.2
		T_TRAMP:
			col = Color(0.3, 0.5, 1.0)
	var mi := MeshInstance3D.new()
	mi.mesh = _mesh("proj%.2f" % r, _sph(r))
	mi.material_override = Build.mat(col)
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	mi.position = from
	add_child(mi)
	_proj.append([mi, from, to + Vector3.UP * 0.4, 0.0, clampf(from.distance_to(to) / 14.0, 0.08, 0.4), S])


func _process(dt: float) -> void:
	if Net.dedicated or game == null:
		return
	var a := 1.0 - exp(-dt * 10.0)
	for id in _cv:
		var v: Dictionary = _cv[id]
		var n: Node3D = v.n
		var to: Vector3 = v.to
		var fl: int = v.get("fl", 0)
		var y := absf(sin(Time.get_ticks_msec() * 0.012 + id)) * 0.9 if fl & 2 else 0.0
		var flat := Vector3(to.x - n.position.x, 0, to.z - n.position.z)
		n.position = Vector3(n.position.x + flat.x * a, lerpf(n.position.y, y, a * 2.0), n.position.z + flat.z * a)
		if flat.length() > 0.02:
			n.rotation.y = lerp_angle(n.rotation.y, atan2(-flat.x, -flat.z), a)
	for j in range(_proj.size() - 1, -1, -1):
		var pr: Array = _proj[j]
		pr[3] += dt
		var t: float = pr[3] / pr[4]
		var mi: MeshInstance3D = pr[0]
		if t >= 1.0:
			if not (pr[5] as Dictionary).is_empty():
				Sfx.hit(pr[2], pr[5])   # lands: splash, chain, stun, chill, boing or a soft hit
			mi.queue_free()
			_proj.remove_at(j)
			continue
		mi.position = (pr[1] as Vector3).lerp(pr[2], t) + Vector3.UP * sin(t * PI) * 0.6
	_local_tick(dt)


## The selected gadget's outline and range ring (the ghost draws its own while placing), the panels.
func _local_tick(dt: float) -> void:
	if _hl == null or n_lanes <= 0:
		return
	var pid := Net.my_id() if multiplayer.has_multiplayer_peer() else 1
	var p = game.players_by_peer.get(pid)
	var li := _lane_of_pid(pid)
	if _hud != null and _hud.placing < 0:
		_hl.visible = false
		_ring.visible = false
		if li >= 0 and _sel >= 0 and _vis_kinds[li][_sel] == 0:
			_sel = -1   # (sold, or gone)
		if li >= 0 and _sel >= 0:
			_outline(li, _sel, Color(1.0, 0.85, 0.2), int(_vis_kinds[li][_sel]), int(_vis_lvls[li][_sel]))
	if _hud != null:
		_hud.selected = _sel >= 0
	for key in _wbars:
		var bar: Node3D = _wbars[key]
		if is_instance_valid(bar):
			var w: Array = _busy_at[key.x].get(key.y, [0, 1.0])
			bar.scale.x = clampf(1.0 - work_left(key.x, key.y) / maxf(0.01, float(w[1])), 0.02, 1.0)
	_group_marks(li)
	_shot_tick()
	_ui_tick(dt, p, li)


## The group selection (drag box / select all): a gold square under every selected gadget.
func _group_marks(li: int) -> void:
	if _grp_mm == null:
		return
	if li < 0:
		_many.clear()
	elif not _many.is_empty():
		_many = _many.filter(func(c): return _vis_kinds[li][c] != 0)
		if _many.size() <= 1:
			_many.clear()
	var mm: MultiMesh = _grp_mm.multimesh
	mm.visible_instance_count = _many.size()
	if _many.is_empty():
		return
	_grp_mm.position = Vector3(lane_x(li, n_lanes), 0.47, 0)   # (on top of the hedges, so it tints the whole group gold)
	for j in _many.size():
		var cc := cell_center(_many[j])
		mm.set_instance_transform(j, Transform3D(Basis(), Vector3(cc.x, 0, cc.y)))


## Outline a tile of yard li (and the range ring of gadget kind k at level lv, if k > 0).
func _outline(li: int, c: int, col: Color, k := 0, lv := 1) -> void:
	var cc := cell_center(c)
	_hl.position = Vector3(lane_x(li, n_lanes) + cc.x, 0.05, cc.y)
	_hl.visible = true
	_hl_mat.albedo_color = Color(col, 0.6)
	_ring.visible = k > 0
	if k > 0:
		var rr: float = stat(k, lv).rng
		_ring.scale = Vector3(rr, 1, rr)
		_ring.position = _hl.position + Vector3.UP * 0.02


# ------------------------------------------------------------------ on-screen UI (clients)
# The shared Line Tower Wars HUD (scripts/ui/ltw_hud.gd) draws everything and runs the RTS cursor:
# here we say what to show (from the 4 Hz shared state _cl, the grids we draw and the pests we see),
# draw the tower ghost it asks for, answer its hover questions and turn its picks into requests
# (_s_req: build kind at a cell / upgrade / sell a cell / send a pest) that the server checks.

const LtwHud = preload("res://scripts/ui/ltw_hud.gd")
## Command-card / minimap colours per gadget kind (1..5) and pest kind (0..5).
const TOWER_COL0 := [Color.WHITE, Color(0.3, 0.72, 1.0), Color(0.95, 0.9, 0.3), Color(1.0, 0.45, 0.2), Color(1.0, 0.55, 0.8), Color(0.55, 0.55, 1.0)]
const CREEP_COL := [Color(0.95, 0.3, 0.25), Color(0.62, 0.64, 0.7), Color(0.9, 0.3, 0.2), Color(0.35, 0.75, 1.0), Color(1.0, 0.5, 0.7), Color(1.0, 0.85, 0.5)]
const ROLE0 := ["", "Cheap maze filler", "Long range; the only anti-air", "Splash fire; roasts raccoons", "Slows every pest nearby", "Bounces a pest back up the path"]

var _hud = null                 # LtwHud
var _ui_t := 0.0
var _sel := -1                  # client: the selected gadget (a cell of our own yard), -1 = none
var _many: Array = []           # client: a group selection (drag box / select all): cells of one kind + level, _sel first; [] = just _sel
var _grp_mm: MultiMeshInstance3D = null
var _page := 0                  # client: the card's top row: 0 = build, 1 = the RESEARCH page
const A_BRANCH_B := 35          # card action: upgrade the selected level-3 gadget into its second branch
var _cur_view := -1             # client: the controller's card cursor
var _tier := 0                  # client: the send tier tab the bottom row shows
var _tier_seen := {0: true}     # client: tiers looked at since they opened (a new one's tab glows)
var _ghosts := {}               # client: kind -> ghost model
var _gmat: StandardMaterial3D = null


func _ui_build() -> void:
	if Net.dedicated:
		return
	_hl_setup()
	if OS.get_cmdline_user_args().has("--no-hud"):
		return
	_hud = LtwHud.new()
	_hud.game = game
	_hud.map_src = _map_data
	_hud.ghost_src = _ui_ghost
	_hud.hover_src = _ui_hover
	_hud.map_hover_src = _ui_map_hover
	_hud.cursor_on = cursor_mode
	_hud.home_pan = Vector3(0, 0, -HOME_PAN)
	add_child(_hud)
	_hud.command.connect(_cmd_local)
	_hud.cursor.connect(func(a: int): _cur_view = a)
	_hud.place.connect(_ui_place)
	_hud.pick.connect(_ui_pick)
	_hud.pick_all.connect(_ui_pick_all)
	_hud.pick_box.connect(_ui_pick_box)
	_hud.unpick.connect(func():
		_sel = -1
		_many.clear())
	var makers := {}
	for k in range(1, TOWERS.size()):
		makers["t%d" % k] = _icon_tower.bind(k)
		for b in 2:
			makers["t%d_%d" % [k, b]] = _icon_branch.bind(k, b)
	for k in CREEPS.size():
		makers["c%d" % k] = _icon_creep.bind(k)
	_hud.render_icons(makers)
	# The race pick card (the first seconds of the match).
	_rcard = load("res://scripts/ui/ltw_race_card.gd").new()
	_rcard.game = game
	add_child(_rcard)
	var tl: Array = []
	for r in Races.N:
		var row: Array = []
		for s in Races.SLOTS:
			var k := kind_for(r, s)
			row.append(["t%d" % k, TOWERS[k].name, ROLE[k]])
		tl.append(row)
	_rcard.setup(Races.RACES, tl)
	_rcard.icons = _hud.icons
	_rcard.chosen.connect(func(r: int):
		if game.is_server:
			_srv_pick(Net.my_id(), r)
		else:
			rpc_id(1, "_s_pick", r))


func _icon_tower(k: int) -> Node3D:
	return _tower_visual(k, 1, Color(0.95, 0.88, 0.75))


func _icon_branch(k: int, b: int) -> Node3D:
	return _tower_visual(k, 4 + b, Color(0.95, 0.88, 0.75))


func _icon_creep(k: int) -> Node3D:
	var d := _creep_visual(k)
	var n: Node3D = d.n
	remove_child(n)
	var kids := n.get_children()
	for j in 2:   # the health bar and its backing are the last two parts
		kids[kids.size() - 1 - j].free()
	return n


func _my_lane() -> int:
	return _lane_of_pid(Net.my_id() if multiplayer.has_multiplayer_peer() else 1)


## A request to the server: the host runs it straight away, a client asks (reliable, a few bytes).
func _req(a: int, arg: int) -> void:
	if game.is_server:
		_srv_req(Net.my_id(), a, arg)
	else:
		rpc_id(1, "_s_req", a, arg)


## Card picks that aren't builds (the HUD places those itself): upgrade / sell the selected gadget, send.
func _cmd_local(a: int) -> void:
	if (a == LtwHud.A_UPGRADE or a == LtwHud.A_SELL or a == A_BRANCH_B) and _many.size() > 1:
		var cells: Array = _many.duplicate() if a != A_BRANCH_B else _many.map(func(c): return c + COLS * ROWS)
		_req_many(LtwHud.A_UPGRADE if a == A_BRANCH_B else a, cells)
		if a == LtwHud.A_SELL:
			_sel = -1
			_many.clear()
	elif a == LtwHud.A_UPGRADE or a == LtwHud.A_SELL:
		if _sel >= 0:
			var li := _my_lane()
			var cancel_up: bool = a == LtwHud.A_SELL and li >= 0 and _vis_busy[li][_sel] == 2
			_req(a, _sel)
			if a == LtwHud.A_SELL and not cancel_up:
				_sel = -1
	elif a == A_BRANCH_B:
		if _sel >= 0:
			_req(LtwHud.A_UPGRADE, _sel + COLS * ROWS)
	elif a == LtwHud.A_ALL:
		_select_like()
	elif a == LtwHud.A_DESELECT:
		_sel = -1
		_many.clear()
		_page = 0
	elif a >= LtwHud.A_PAGE and a < LtwHud.A_PAGE + 2:
		_page = a - LtwHud.A_PAGE
		_sel = -1
	elif a > A_RESEARCH and a <= A_RESEARCH + Races.SLOTS:
		_req(a, 0)
	elif a >= LtwHud.A_SEND and a < LtwHud.A_SEND + TIER_N:
		_req(a, _tier)   # (the slot + the tier tab: the server picks the kind)
	elif a >= LtwHud.A_TIER and a < LtwHud.A_TIER + TIERS:
		_tier = a - LtwHud.A_TIER
		_tier_seen[_tier] = true


## The ghost of gadget (action a) under the cursor: a see-through model, the tile outline and its range.
## Green = it can go there, red = it can't (and why). a < 0 hides it.
func _ui_ghost(a: int, at: Vector3) -> Dictionary:
	for k in _ghosts:
		(_ghosts[k] as Node3D).visible = false
	if a < 0 or not at.is_finite() or _hl == null:
		_hl.visible = false
		_ring.visible = false
		return {}
	var li := _my_lane()
	if li < 0 or a - LtwHud.A_BUILD < 1 or a - LtwHud.A_BUILD > Races.SLOTS:
		return {"ok": false, "why": ""}
	var k := card_kind(li, a - LtwHud.A_BUILD)
	var c := cell_at(at.x - lane_x(li, n_lanes), at.z) if lane_of_pos(at) == li else -1
	if c < 0:
		_hl.visible = false
		_ring.visible = false
		return {"ok": false, "why": "Build in your own yard"}
	var why := ghost_problem(li, c, k)
	var ok := why == ""
	_outline(li, c, Color(0.3, 1.0, 0.4) if ok else Color(1.0, 0.25, 0.2), k, 1)
	if not _ghosts.has(k):
		_ghosts[k] = _make_ghost(k)
	var g: Node3D = _ghosts[k]
	var cc := cell_center(c)
	g.position = Vector3(lane_x(li, n_lanes) + cc.x, 0.02, cc.y)
	g.visible = true
	_gmat.albedo_color = Color(0.45, 1.0, 0.5, 0.62) if ok else Color(1.0, 0.3, 0.25, 0.62)
	return {"ok": ok, "why": why, "cell": c}


## Client-side check of a build (the server checks again): "" = fine.
func ghost_problem(li: int, c: int, k: int) -> String:
	if li >= _cl.size() or not _cl[li][3]:
		return "You're out"
	var kinds: PackedByteArray = _vis_kinds[li]
	if kinds[c] != 0:
		return "Something's already there"
	if c == ENTRY or c == EXIT:
		return "Keep the gate path clear"
	var gold := int(_cl[li][4])
	if gold < int(TOWERS[k].cost[0]):
		return "Need $%d more" % (int(TOWERS[k].cost[0]) - gold)
	if _would_block(li, c):
		return "That would block the path"
	var cc := cell_center(c)
	var cx := lane_x(li, n_lanes)
	for id in _cv:
		var v: Dictionary = _cv[id]
		var pos: Vector3 = (v.n as Node3D).position
		if not CREEPS[int(v.k)].get("fly", false) and absf(pos.x - cx - cc.x) < CELL * 0.95 and absf(pos.z - cc.y) < CELL * 0.95:
			return "A pest is in the way"
	return ""


func _make_ghost(k: int) -> Node3D:
	if _gmat == null:
		_gmat = StandardMaterial3D.new()
		_gmat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		_gmat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		_gmat.cull_mode = BaseMaterial3D.CULL_DISABLED
	var n := _tower_visual(k, 1, Color.WHITE)
	var stack: Array = [n]
	while not stack.is_empty():
		var x = stack.pop_back()
		stack.append_array(x.get_children())
		if x is MeshInstance3D:
			(x as MeshInstance3D).material_override = _gmat
			(x as MeshInstance3D).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	n.visible = false
	add_child(n)
	return n


## LMB with a ghost up: build there (the HUD already checked the ghost was green).
func _ui_place(a: int, at: Vector3) -> void:
	var li := _my_lane()
	if li < 0 or lane_of_pos(at) != li:
		return
	var c := cell_at(at.x - lane_x(li, n_lanes), at.z)
	if c >= 0:
		_req(a, c)


## LMB on the world: select your own gadget there, or nothing.
func _ui_pick(at: Vector3) -> void:
	var li := _my_lane()
	_sel = -1
	_many.clear()
	if li >= 0 and lane_of_pos(at) == li:
		var c := cell_at(at.x - lane_x(li, n_lanes), at.z)
		if c >= 0 and _vis_kinds[li][c] != 0:
			_sel = c


## Double-click / Ctrl+click (WC3): every gadget of the same kind and level in your yard.
func _ui_pick_all(at: Vector3) -> void:
	_ui_pick(at)
	_select_like()


## The card's SELECT ALL (the controller's way to a group) / a double-click: every gadget like _sel.
func _select_like() -> void:
	var li := _my_lane()
	if li < 0 or _sel < 0 or _vis_kinds[li][_sel] == 0:
		return
	var out: Array = [_sel]
	for c in COLS * ROWS:
		if c != _sel and _vis_kinds[li][c] == _vis_kinds[li][_sel] and _vis_lvls[li][c] == _vis_lvls[li][_sel] and out.size() < MANY_MAX:
			out.append(c)
	_many = out if out.size() > 1 else []


## WC3 drag box: your gadgets inside the screen rectangle. The card gives one order to one kind, so the
## group is the most common kind + level inside the box (ties: not sprinklers); double-click picks another.
func _ui_pick_box(r: Rect2) -> void:
	var li := _my_lane()
	var cam := get_viewport().get_camera_3d()
	_sel = -1
	_many.clear()
	if li < 0 or cam == null:
		return
	var groups := {}
	for c in COLS * ROWS:
		if _vis_kinds[li][c] == 0:
			continue
		var wp := _w(li, cell_center(c), 0.3)
		if cam.is_position_behind(wp) or not r.has_point(cam.unproject_position(wp)):
			continue
		var key := int(_vis_kinds[li][c]) * 16 + int(_vis_lvls[li][c])
		if not groups.has(key):
			groups[key] = []
		if groups[key].size() < MANY_MAX:
			groups[key].append(c)
	var best: Array = []
	for key in groups:
		var g: Array = groups[key]
		if g.size() > best.size() or (g.size() == best.size() and slot_of(key / 16) != 0):
			best = g
	if best.is_empty():
		return
	_sel = best[0]
	_many = best if best.size() > 1 else []


## A group order to the server (the drag box / select all): one request, every cell in it.
func _req_many(a: int, cells: Array) -> void:
	var pk := PackedInt32Array(cells)
	if game.is_server:
		_srv_req_many(Net.my_id(), a, pk)
	else:
		rpc_id(1, "_s_req_many", a, pk)


## What's under the cursor: a pest (nearest to the ray) or a gadget (any yard). {} = nothing.
func _ui_hover(at: Vector3, o: Vector3, d: Vector3) -> Dictionary:
	var best := -1
	var bd := 0.75
	for id in _cv:
		var v: Dictionary = _cv[id]
		var pos: Vector3 = (v.n as Node3D).position + Vector3.UP * (1.7 if vis_of(int(v.k)) == C_DRONE else (0.7 if vis_of(int(v.k)) == C_TRUCK else 0.35)) * float(CREEPS[int(v.k)].get("sc", 1.0))
		var r := (pos - o).length() * sin(d.angle_to(pos - o))
		if r < bd:
			bd = r
			best = id
	if best >= 0:
		return pest_tip(int(_cv[best].k), float(_cv[best].hp))
	var li := lane_of_pos(at)
	if li < 0:
		return {}
	var c := cell_at(at.x - lane_x(li, n_lanes), at.z)
	if c < 0 or _vis_kinds[li][c] == 0:
		return {}
	return tower_tip(li, c)


func tower_tip(li: int, c: int) -> Dictionary:
	var k: int = _vis_kinds[li][c]
	var lv: int = _vis_lvls[li][c]
	var T: Dictionary = TOWERS[k]
	var spent := spent_at(k, lv)
	var lines: Array = _tower_tip(k, lv)
	var mine := li == _my_lane()
	var cost := ("Upgrade $%d" % T.cost[lv]) if lv < 3 else ("Branches at level 4" if lv == 3 else "Max level")
	cost += " · sells $%d" % int(floorf(spent * SELL_BACK))
	return {"title": ("%s  lv %d" % [T.name, lv]) if lv < 4 else str(stat(k, lv).name), "c": TOWER_COL[k], "lines": lines,
		"cost": cost if mine else ("%s's yard" % (str(_cl[li][1]) if li < _cl.size() else "?")), "hint": "Click to select" if mine and _sel != c else ""}


## "slow, ceramic" -> "Slow, ceramic" (String.capitalize() would do every word).
static func _cap1(t: String) -> String:
	return t if t == "" else t[0].to_upper() + t.substr(1)


func pest_tip(k: int, hp: float) -> Dictionary:
	var cd: Dictionary = CREEPS[k]
	var mx := int(cd.hp * bold_at(_cel))
	var weak := []
	for dt in MULT:
		if float(MULT[dt][cd.arm]) > 1.05:
			weak.append(dt)
	var lines: Array = [_cap1(str(cd.tip)) + ".", "HP %d / %d · speed %.1f" % [int(mx * hp), mx, cd.spd],
		"Costs %d li%s%s" % [cd.lives, "fe" if cd.lives == 1 else "ves", (" · weak to " + ", ".join(PackedStringArray(weak))) if not weak.is_empty() else ""]]
	if cd.get("heavy", false):
		lines.append("Heavy: no bouncing, half slow")
	return {"title": cd.name, "c": CREEP_COL[vis_of(k)], "lines": lines, "cost": "Bounty $%d" % cd.bounty}


## The minimap: whose yard is under the cursor.
func _ui_map_hover(xz: Vector2) -> Dictionary:
	var i := lane_of_pos(Vector3(xz.x, 0, xz.y))
	if i < 0 or i >= _cl.size():
		return {}
	var r: Array = _cl[i]
	var coming := 0
	if i < _cc.size():
		for x in _cc[i]:
			coming += int(x)
	var t: int = r[6]
	return {"title": "%s%s" % [str(r[1]), "  (you)" if i == _my_lane() else ""], "c": LANE_COLORS[i % LANE_COLORS.size()],
		"lines": [("%d lives · income +%d" % [r[2], r[5]]) if r[3] else "Overrun", "%d pests on the way" % coming, "Sends to %s" % (str(_cl[t][1]) if t >= 0 else "-")],
		"hint": "Click: look there"}


var _bot_keys := OS.get_cmdline_user_args().has("--bot")


@rpc("any_peer", "call_remote", "reliable")
func _s_req(a: int, arg: int) -> void:
	_srv_req(multiplayer.get_remote_sender_id(), a, arg)


@rpc("any_peer", "call_remote", "reliable")
func _s_req_many(a: int, cells: PackedInt32Array) -> void:
	_srv_req_many(multiplayer.get_remote_sender_id(), a, cells)


## Server: a group order (WC3: upgrade / sell every selected gadget). One request of the rate limit; each
## cell is checked like a single order, in the order given, until the gold runs out.
func _srv_req_many(pid: int, a: int, cells: PackedInt32Array) -> String:
	if a != LtwHud.A_UPGRADE and a != LtwHud.A_SELL:
		return "?"
	var li := _lane_of_pid(pid)
	if li < 0 or not lanes[li].alive or cells.is_empty():
		return "no yard"
	var first := _srv_req(pid, a, cells[0])   # (the rate limit, the log line, the first cell)
	if first == "slow down" or first == "no yard":
		return first
	var L: Dictionary = lanes[li]
	var n := mini(cells.size(), MANY_MAX)
	var done := 1 if first == "" else 0
	var why := first
	for j in range(1, n):
		var arg: int = cells[j]
		var c := arg % (COLS * ROWS)
		if arg < 0 or not L.towers.has(c):
			continue
		var w := ""
		if a == LtwHud.A_UPGRADE:
			w = upgrade(li, c, arg / (COLS * ROWS))
		else:
			sell(li, c)
		if w == "":
			done += 1
		elif why == "":
			why = w
	if a == LtwHud.A_UPGRADE and done > 0 and done < n:
		_tell(pid, "%d of %d upgrading (%s)" % [done, n, why])
	return "" if done > 0 else why


var _rate := {}                 # server: pid -> [tokens, last time]
var _req_seen := {}             # server: peers whose requests arrived (logged once each)


## Server: a request from a player's UI. Everything is checked here: your own yard, the cell, the
## gold, the path (build()), and a rate limit (about 12 a second, bursts of 20).
func _srv_req(pid: int, a: int, arg: int) -> String:
	var li := _lane_of_pid(pid)
	if li < 0 or not lanes[li].alive:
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
	var L: Dictionary = lanes[li]
	var why := ""
	var slot1 := a - LtwHud.A_BUILD
	if slot1 >= 1 and slot1 <= Races.SLOTS:
		why = build(li, arg, card_kind(li, slot1), pid) if arg >= 0 and arg < COLS * ROWS else "not on the lawn"
	elif a == LtwHud.A_UPGRADE:
		var c := arg % (COLS * ROWS)
		why = upgrade(li, c, arg / (COLS * ROWS)) if L.towers.has(c) else "nothing there"
	elif a > A_RESEARCH and a <= A_RESEARCH + Races.SLOTS:
		why = research(li, card_kind(li, a - A_RESEARCH))
	elif a == LtwHud.A_SELL:
		if L.towers.has(arg):
			sell(li, arg)
		else:
			why = "nothing there"
	elif a >= LtwHud.A_SEND and a < LtwHud.A_SEND + TIER_N:
		why = send(li, a - LtwHud.A_SEND + TIER_N * clampi(arg, 0, TIERS - 1))   # arg = the tier tab
		if why == "":
			game.fx("poof", _w(li, Vector2(0, GATE_Z + 1.0), 1.2), 0.4)
	else:
		why = "?"
	if why != "":
		_tell(pid, why)
	return why


func _ui_tick(dt: float, p, li: int) -> void:
	if _hud == null or _cl.is_empty():
		return
	_ui_t -= dt
	if _ui_t > 0.0:
		return
	_ui_t = 0.1
	if _rcard != null:
		var picks: Array = []
		for i in _cl.size():
			if race_of(i) >= 0:
				picks.append([str(_cl[i][1]).trim_prefix("Bot "), LANE_COLORS[i % LANE_COLORS.size()], race_of(i)])
		_rcard.show_pick(_cpick if li >= 0 else -1, race_of(li) if li >= 0 else -1, picks)
		if _bot_keys and _cpick >= 0 and li >= 0 and race_of(li) < 0 and randf() < 0.2:   # (--bot clients pick too)
			rpc_id(1, "_s_pick", randi() % (Races.N + 1))
	if _cpick >= 0:
		return   # (the card owns the screen until the pick ends)
	_hud.show_view(_view(p, li))
	if _bot_keys and li >= 0 and randf() < 0.05:   # --bot clients (tools/net_smoke.sh) use the card now and then
		var k := randi() % 12
		if k < 5:
			_req(LtwHud.A_BUILD + 1 + k, randi() % (COLS * ROWS))
		else:
			_hud.press(k)


func _mmss(s: int) -> String:
	return "%d:%02d" % [s / 60, s % 60]


func _clock_left() -> int:
	var h = game.hud
	var p: PackedStringArray = (h._timer.text if h != null else "").split(":")
	return int(p[0]) * 60 + int(p[1]) if p.size() == 2 else -1


func _view(p, li: int) -> Dictionary:
	var v := {}
	v.clock = _cel   # (no match clock: the medallion shows the time played, WC3 style)
	v.next = _cit
	var nxt := ""
	for k in CREEPS.size():
		if _cel < int(CREEPS[k].unlock):
			nxt = "%s in %s" % [CREEPS[k].name, _mmss(int(CREEPS[k].unlock) - _cel)]
			break
	v.clock_sub = ("Next: " + nxt) if nxt != "" else ""
	if _cel >= int(OVERTIME_AT):
		v.status = ["RUSH HOUR · pests x%.0f" % bold_at(_cel), Color(0.85, 0.15, 0.25)]
	elif _crush:
		v.status = ["RUSH HOUR!", Color(0.95, 0.3, 0.3)]
	else:
		v.status = ["RUSH HOUR in %s" % _mmss(maxi(0, int(RUSH_AT) - _cel)), Color(0.23, 0.6, 0.4)]
	var rows: Array = []
	for i in _cl.size():
		var r: Array = _cl[i]
		rows.append({"name": str(r[1]), "c": LANE_COLORS[i % LANE_COLORS.size()], "v": [("%d" % r[2]) if r[3] else "OUT", "+%d" % int(r[5])], "out": not r[3], "me": i == li})
	v.board = {"title": "YARDS", "cols": ["Lives", "Income"], "rows": rows}
	if li < 0 or li >= _cl.size() or p == null or not is_instance_valid(p):
		v.port = {"glyph": "face", "c": Color(0.8, 0.8, 0.85), "title": "Watching", "sub": "Next round you get a yard"}
		v.card = {"title": "", "items": []}
		return v
	var me: Array = _cl[li]
	var gold := int(me[4])
	var tgt: int = me[6]
	if _my_lives >= 0 and int(me[2]) < _my_lives:
		_hud.flash("-%d" % (_my_lives - int(me[2])))
	_my_lives = int(me[2])
	var mc: Color = LANE_COLORS[li % LANE_COLORS.size()]
	v.lives = [{"text": "YOU  %d lives" % me[2] if me[3] else "YOU  OVERRUN", "v": float(me[2]) / START_LIVES, "c": mc}]
	if tgt >= 0 and me[3]:
		v.lives.append({"text": "> %s  %d" % [str(_cl[tgt][1]).trim_prefix("Bot "), _cl[tgt][2]], "v": float(_cl[tgt][2]) / START_LIVES, "c": LANE_COLORS[tgt % LANE_COLORS.size()]})
	var coming := 0
	var parts: Array = []
	if li < _cc.size():
		for k in _cc[li].size():
			coming += int(_cc[li][k])
			if int(_cc[li][k]) > 0:
				parts.append("%d %s" % [_cc[li][k], CREEPS[k].name.to_lower()])
	v.res = [["gold", "$%d" % gold, LtwHud.GOLD], ["income", "+%d" % int(me[5]), LtwHud.GREEN],
		["pests", "%d/%d" % [coming, MAX_IN_LANE], LtwHud.RED if coming > 0 else LtwHud.CREAM]]
	var items: Array = []
	items.resize(12)
	var port := {}
	if not me[3]:
		v.card = {"title": "", "items": []}
	else:
		if _sel >= 0 and _vis_kinds[li][_sel] != 0:
			port = _card_group(items, gold, li) if _many.size() > 1 else _card_tower(items, gold, li, _sel)
		elif _page == 1:
			port = _card_research(items, gold, me)
		else:
			port = _card_build(items, gold)
		var sp := _card_sends(items, gold, tgt, me)
		if port.is_empty():
			port = sp
		var ctitle := "RESEARCH  ·  SEND" if _page == 1 else "BUILD  ·  SEND"
		if _sel >= 0 and _vis_kinds[li][_sel] != 0:
			ctitle = ("%d x " % _many.size() if _many.size() > 1 else "") + str(stat(_vis_kinds[li][_sel], _vis_lvls[li][_sel]).name)
		v.card = {"title": ctitle, "items": items,
			"tiers": _tier_tabs(), "tier": _tier}
	if port.is_empty():
		port = {"glyph": "face", "c": mc.lightened(0.2), "title": str(me[1]),
			"sub": ("Coming at you: " + ", ".join(PackedStringArray(parts))) if coming > 0 else "Nothing coming at you (for now)",
			"stats": [["Lives", "%d" % me[2]], ["Gold", "$%d" % gold], ["Income", "+%d" % int(me[5])], ["Maze", "%.1f tiles" % (int(me[7]) / 10.0)],
				["Sends to", str(_cl[tgt][1]) if tgt >= 0 else "-"]],
			"bar": [1.0 - float(_cit) / INCOME_T, "+$%d income in %ds" % [int(me[5]), _cit], Color(0.3, 0.7, 0.35)]}
	v.port = port
	return v


func _tower_tip(k: int, lv: int) -> Array:
	var S := stat(k, lv)
	var out := [(_cap1(str(S.tip)) if lv >= 4 else ROLE[k]) + "."]
	if Races.shoots(S):
		out.append("Damage %d · range %.1f · every %.2f s" % [int(S.dmg), S.rng, S.cd])
		out.append(_dmg_line(str(S.dt)))
	else:
		out.append("Range %.1f" % S.rng)
	if float(S.get("slow", 0.0)) > 0.0:
		out.append("Slows %d%%" % int(S.slow * 100))
	if float(S.get("chill", 0.0)) > 0.0:
		out.append("Chills: slows what it hits %d%%" % int(S.chill * 100))
	if int(S.get("back", 0)) > 0:
		out.append("Bounces %s %d tiles back" % ["every pest in range" if S.get("multi", false) else "pests", S.back])
	if int(S.get("chain", 0)) > 1:
		out.append("Zap jumps to %d pests" % S.chain)
	if float(S.get("splash", 0.0)) > 0.0:
		out.append("Splash %.1f m" % S.splash)
	out.append_array(Races.special_lines(S))
	if Races.shoots(S):
		out.append("Hits drones too" if S.air else "Ground only")
	return out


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


## Top row, nothing selected: the five gadgets (pick one, then click the lawn). The portrait shows the
## one you're placing.
func _card_build(items: Array, gold: int) -> Dictionary:
	var li := _my_lane()
	var slot1: int = _hud.placing - LtwHud.A_BUILD if _hud != null and _hud.placing >= 0 else -1
	for s in range(1, Races.SLOTS + 1):
		var k := card_kind(li, s)
		var T: Dictionary = TOWERS[k]
		var cost: int = T.cost[0]
		items[s - 1] = {"a": LtwHud.A_BUILD + s, "icon": "t%d" % k, "c": TOWER_COL[k], "name": T.name, "cost": "$%d" % cost, "state": 1 if gold < cost else 0,
			"tip": _tower_tip(k, 1), "why": ("Need $%d more" % (cost - gold)) if gold < cost else ""}
	items[5] = {"a": LtwHud.A_PAGE + 1, "glyph": "research", "c": Color(0.55, 0.9, 1.0), "name": "RESEARCH", "cost": "", "state": 0,
		"tip": ["Research a gadget's level-4 branches: two ways to upgrade a level-3 gadget in place."]}
	if slot1 < 1 or slot1 > Races.SLOTS:
		return {}
	var placing := card_kind(li, slot1)
	var T: Dictionary = TOWERS[placing]
	return {"icon": "t%d" % placing, "c": TOWER_COL[placing], "title": T.name, "sub": ROLE[placing], "pips": [3, 1],
		"stats": [["Damage", "%d" % int(T.dmg[0])], ["Range", "%.1f" % T.rng[0]], ["Rate", "%.2f s" % T.cd[0]], ["Type", str(T.dt)], ["Hits", "air + ground" if T.air else "ground"]],
		"bar": [minf(1.0, float(gold) / T.cost[0]), "$%d / $%d" % [mini(gold, T.cost[0]), T.cost[0]], Color(0.3, 0.7, 0.35) if gold >= T.cost[0] else Color(0.75, 0.3, 0.3)]}


## Top row on the RESEARCH page: one research per gadget (gold + RESEARCH_T), BACK. The portrait shows
## the one the cursor's on (or the one in progress).
func _card_research(items: Array, gold: int, me: Array) -> Dictionary:
	var res: Array = me[11] if me.size() > 12 else [0, 0, 0, 0, 0]   # (by card slot 0-4: your race's gadgets)
	var left: Array = me[12] if me.size() > 12 else [0, 0, 0, 0, 0]
	var li := _my_lane()
	var busy := -1
	var busy_s := 0
	for s in Races.SLOTS:
		var k := card_kind(li, s + 1)
		var cost: int = RESEARCH_COST[k]
		var st: int = int(res[s])
		var B: Array = BRANCH[k]
		var tip := ["Lets a level-3 %s become:" % TOWERS[k].name, "%s: %s" % [B[0].name, B[0].tip], "%s: %s" % [B[1].name, B[1].tip],
			"Takes %d s." % int(RESEARCH_T)]
		if st == 1:
			busy = k
			busy_s = s
		items[s] = {"a": A_RESEARCH + s + 1, "icon": "t%d" % k, "c": TOWER_COL[k], "name": "RESEARCH %s" % TOWERS[k].name,
			"cost": "DONE" if st == 2 else "$%d" % cost, "state": 3 if st == 2 else (2 if st == 1 else (1 if gold < cost else 0)), "tip": tip,
			"note": "%ds" % int(left[s]) if st == 1 else "", "sel": st == 1,
			"why": "" if st == 2 else ("Researching: %ds" % int(left[s]) if st == 1 else (("Need $%d more" % (cost - gold)) if gold < cost else ""))}
	items[5] = {"a": LtwHud.A_PAGE + 0, "glyph": "back", "c": LtwHud.MUTED, "name": "BACK", "cost": "", "state": 0, "tip": ["Back to building."]}
	if busy < 0:
		return {"glyph": "research", "c": Color(0.55, 0.9, 1.0), "title": "RESEARCH", "sub": "Unlock level-4 branches",
			"stats": [["Done", "%d / 5" % res.count(2)]]}
	return {"icon": "t%d" % busy, "c": TOWER_COL[busy], "title": "Researching %s" % TOWERS[busy].name, "sub": "%s or %s" % [BRANCH[busy][0].name, BRANCH[busy][1].name],
		"bar": [1.0 - float(left[busy_s]) / RESEARCH_T, "%ds" % int(left[busy_s]), Color(0.4, 0.75, 1.0)]}


## Top row with a gadget selected: upgrade, sell (press twice), deselect. The portrait shows its stats.
func _card_tower(items: Array, gold: int, li: int, c: int) -> Dictionary:
	var tk: int = _vis_kinds[li][c]
	var lv: int = _vis_lvls[li][c]
	var T: Dictionary = TOWERS[tk]
	var spent := spent_at(tk, lv)
	var me: Array = _cl[li]
	var res: int = int(me[11][slot_of(tk)]) if me.size() > 12 else 0
	var busy: int = _vis_busy[li][c]
	var like := 0
	for j in COLS * ROWS:
		if _vis_kinds[li][j] == tk and _vis_lvls[li][j] == lv:
			like += 1
	items[3] = {"a": LtwHud.A_ALL, "glyph": "all", "c": TOWER_COL[tk], "name": "SELECT ALL", "cost": "x%d" % like, "state": 0 if like > 1 else 3,
		"tip": ["Select every %s at this level in your yard (%d), then upgrade or sell them all at once." % [str(stat(tk, lv).name), like],
			"Mouse: double-click or Ctrl+click one, or drag a box over them."], "why": "It's the only one" if like <= 1 else ""}
	if busy != 0:
		# WC3: a construction site / an upgrade in progress can only be cancelled (the whole price back).
		var left := work_left(li, c)
		var pay: int = T.cost[0] if busy == 1 else (int(T.cost[lv]) if lv < 3 else int(BRANCH[tk][0].cost))
		items[0] = {"a": LtwHud.A_UPGRADE, "glyph": "up", "c": LtwHud.GREEN, "name": "BUILDING" if busy == 1 else "UPGRADING", "cost": "%ds" % ceili(left), "state": 3,
			"tip": ["%s: %d s left. It doesn't shoot until it's done." % ["Under construction" if busy == 1 else "Upgrading", ceili(left)]],
			"why": "%s: %ds left" % ["Building" if busy == 1 else "Upgrading", ceili(left)]}
		items[1] = {"a": LtwHud.A_SELL, "glyph": "cancel", "c": LtwHud.RED, "name": "CANCEL", "cost": "+$%d" % pay, "state": 0,
			"tip": ["Cancel the %s: all $%d back." % ["construction" if busy == 1 else "upgrade", pay]]}
		items[5] = {"a": LtwHud.A_DESELECT, "glyph": "back", "c": LtwHud.MUTED, "name": "BACK", "cost": "", "state": 0, "tip": ["Back to building (or RMB / Esc)."]}
		var tt := work_time(busy, lv)
		return {"icon": "t%d" % tk if lv < 4 else "t%d_%d" % [tk, lv - 4], "c": TOWER_COL[tk], "title": str(stat(tk, lv).name), "pips": [4, mini(lv, 4)],
			"sub": "Under construction" if busy == 1 else "Upgrading", "stats": [["Level", "%d" % mini(lv, 4)], ["Cancel", "+$%d" % pay]],
			"bar": [clampf(1.0 - left / tt, 0.0, 1.0), "%s  %ds" % ["Building" if busy == 1 else "Upgrading", ceili(left)], Color(0.45, 0.9, 0.5)]}
	if lv < 3:
		var uc: int = T.cost[lv]
		items[0] = {"a": LtwHud.A_UPGRADE, "glyph": "up", "c": LtwHud.GREEN, "name": "UPGRADE to level %d" % (lv + 1), "cost": "$%d" % uc, "state": 1 if gold < uc else 0,
			"tip": ["Level %d: %s" % [lv + 1, _tower_tip(tk, lv + 1)[1]]], "why": ("Need $%d more" % (uc - gold)) if gold < uc else ""}
	elif lv == 3:
		# WC3 tech tree: two level-4 branches, once researched (the RESEARCH page).
		for b in 2:
			var B: Dictionary = BRANCH[tk][b]
			var uc: int = B.cost
			var stt := 2 if res != 2 else (1 if gold < uc else 0)
			var tip: Array = _tower_tip(tk, 4 + b)
			if res != 2:
				tip.append("Needs %s research (RESEARCH page)." % T.name)
			items[0 if b == 0 else 2] = {"a": LtwHud.A_UPGRADE if b == 0 else A_BRANCH_B, "icon": "t%d_%d" % [tk, b], "c": LtwHud.GREEN, "name": "UPGRADE to %s" % B.name,
				"cost": "$%d" % uc, "state": stt, "note": "RES" if res == 0 else ("%ds" % int(me[12][slot_of(tk)]) if res == 1 else ""), "tip": tip,
				"why": ("Research %s first" % T.name) if res != 2 else (("Need $%d more" % (uc - gold)) if gold < uc else "")}
	else:
		items[0] = {"a": LtwHud.A_UPGRADE, "glyph": "up", "c": LtwHud.GREEN, "name": "UPGRADE", "cost": "MAX", "state": 3, "tip": ["%s is the top of the tree." % stat(tk, lv).name], "why": "Already maxed"}
	items[1] = {"a": LtwHud.A_SELL, "glyph": "sell", "c": LtwHud.GOLD, "name": "SELL", "cost": "+$%d" % int(floorf(spent * SELL_BACK)), "state": 0, "confirm": true,
		"tip": ["Sell it for %d%% of what it cost." % int(SELL_BACK * 100)]}
	items[5] = {"a": LtwHud.A_DESELECT, "glyph": "back", "c": LtwHud.MUTED, "name": "BACK", "cost": "", "state": 0, "tip": ["Back to building (or RMB / Esc)."]}
	var S := stat(tk, lv)
	var stats := [["Damage", "%d" % int(S.dmg)], ["Range", "%.1f" % S.rng], ["Rate", "%.2f s" % S.cd], ["Type", str(S.dt)], ["Hits", "air + ground" if S.air else "ground"]]
	if S.has("slow"):
		stats.append(["Slow", "%d%%" % int(S.slow * 100)])
	if S.has("chill"):
		stats.append(["Chill", "%d%%" % int(S.chill * 100)])
	if S.has("back"):
		stats.append(["Bounce", "%d tiles%s" % [S.back, " (all)" if S.get("multi", false) else ""]])
	if S.has("splash"):
		stats.append(["Splash", "%.1f m" % S.splash])
	if S.has("chain"):
		stats.append(["Chain", "%d" % S.chain])
	var bar_t := ("Upgrade to level %d: $%d" % [lv + 1, T.cost[lv]]) if lv < 3 else ("Pick a branch" if lv == 3 else "MAX")
	return {"icon": "t%d" % tk if lv < 4 else "t%d_%d" % [tk, lv - 4], "c": TOWER_COL[tk], "title": str(S.name), "pips": [4, mini(lv, 4)], "sub": _cap1(str(S.tip)) if lv >= 4 else ROLE[tk], "stats": stats,
		"bar": [mini(lv, 4) / 4.0, bar_t, Color(0.85, 0.65, 0.15)]}


## Top row with a group selected (drag box / select all: one kind and level): UPGRADE ALL (or both
## branches), SELL ALL (press twice), BACK. Gadgets still building / upgrading are skipped.
func _card_group(items: Array, gold: int, li: int) -> Dictionary:
	var tk: int = _vis_kinds[li][_sel]
	var lv: int = _vis_lvls[li][_sel]
	var T: Dictionary = TOWERS[tk]
	var me: Array = _cl[li]
	var res: int = int(me[11][slot_of(tk)]) if me.size() > 12 else 0
	var idle := 0
	var back := 0
	for c in _many:
		var b: int = _vis_busy[li][c]
		var l2: int = _vis_lvls[li][c]
		if b == 0:
			idle += 1
			back += int(floorf(spent_at(tk, l2) * SELL_BACK))
		else:
			back += int(T.cost[0]) if b == 1 else (int(T.cost[l2]) if l2 < 3 else int(BRANCH[tk][0].cost))
	var n := _many.size()
	if lv < 3:
		var uc: int = T.cost[lv]
		items[0] = {"a": LtwHud.A_UPGRADE, "glyph": "up", "c": LtwHud.GREEN, "name": "UPGRADE ALL to level %d" % (lv + 1), "cost": "$%d" % (uc * idle), "note": "x%d" % idle,
			"state": 3 if idle == 0 else (1 if gold < uc else 0),
			"tip": ["Upgrade all %d to level %d: $%d each, as many as your gold covers." % [idle, lv + 1, uc], "Level %d: %s" % [lv + 1, _tower_tip(tk, lv + 1)[1]]],
			"why": "They're all busy" if idle == 0 else (("Need $%d for one" % uc) if gold < uc else "")}
	elif lv == 3:
		for b in 2:
			var B: Dictionary = BRANCH[tk][b]
			var uc: int = B.cost
			items[0 if b == 0 else 2] = {"a": LtwHud.A_UPGRADE if b == 0 else A_BRANCH_B, "icon": "t%d_%d" % [tk, b], "c": LtwHud.GREEN, "name": "ALL to %s" % B.name,
				"cost": "$%d" % (uc * idle), "note": "x%d" % idle, "state": 2 if res != 2 else (3 if idle == 0 else (1 if gold < uc else 0)),
				"tip": ["Turn all %d into %s: $%d each, as many as your gold covers." % [idle, B.name, uc], _cap1(str(B.tip)) + "."],
				"why": ("Research %s first" % T.name) if res != 2 else ("They're all busy" if idle == 0 else (("Need $%d for one" % uc) if gold < uc else ""))}
	else:
		items[0] = {"a": LtwHud.A_UPGRADE, "glyph": "up", "c": LtwHud.GREEN, "name": "UPGRADE", "cost": "MAX", "state": 3, "tip": ["Top of the tree."], "why": "Already maxed"}
	items[1] = {"a": LtwHud.A_SELL, "glyph": "sell", "c": LtwHud.GOLD, "name": "SELL ALL", "cost": "+$%d" % back, "note": "x%d" % n, "state": 0, "confirm": true,
		"tip": ["Sell all %d for %d%% of what they cost (any still building or upgrading: cancelled, all back)." % [n, int(SELL_BACK * 100)]]}
	items[5] = {"a": LtwHud.A_DESELECT, "glyph": "back", "c": LtwHud.MUTED, "name": "BACK", "cost": "", "state": 0, "tip": ["Back to building (or RMB / Esc)."]}
	var S := stat(tk, lv)
	return {"icon": "t%d" % tk if lv < 4 else "t%d_%d" % [tk, lv - 4], "c": TOWER_COL[tk], "title": "%d x %s" % [n, str(S.name)], "pips": [4, mini(lv, 4)],
		"sub": "Group: every order goes to all of them", "stats": [["Selected", "%d" % n], ["Busy", "%d" % (n - idle)], ["Damage", "%d each" % int(S.dmg)], ["Sell all", "$%d" % back]],
		"bar": [float(idle) / n, "%d ready for orders" % idle, Color(0.85, 0.65, 0.15)]}


## Bottom row: the six sends (they go to the next yard round the ring). The portrait shows the one the
## controller's card cursor is on.
## "5 " for tier-I groups (5 FLAMINGO FLOCK); later tiers' names already say it (RACCOON GANG).
static func _n_of(k: int) -> String:
	return ("%d " % int(CREEPS[k].n)) if int(CREEPS[k].n) > 1 and k < TIER_N else ""


## The send-tier tabs in the card's header (WC3 LTW Reforged's tier buttons): open once the tier's
## first send unlocks; a newly opened one glows until you look at it.
func _tier_tabs() -> Array:
	var out: Array = []
	for t in TIERS:
		var first := float(CREEPS[t * TIER_N].unlock)
		var unl := maxi(0, int(first) - _cel)
		var names: Array = []
		for s in TIER_N:
			names.append(str(CREEPS[t * TIER_N + s].name).capitalize())
		out.append({"text": TIER_NAMES[t], "state": 2 if unl > 0 else 0, "new": unl <= 0 and not _tier_seen.has(t), "name": "SEND TIER %s" % TIER_NAMES[t],
			"tip": [", ".join(PackedStringArray(names)) + ".", "Opens at %s · ` (LB) switches tiers" % _mmss(int(first))], "why": ("Opens in %s" % _mmss(unl)) if unl > 0 else ""})
	return out


func _card_sends(items: Array, gold: int, tgt: int, me: Array = []) -> Dictionary:
	var who: String = str(_cl[tgt][1]) if tgt >= 0 else "nobody"
	var bold := bold_at(_cel)
	var stock: Array = me[8] if me.size() > 9 else []
	var rf: Array = me[9] if me.size() > 9 else []
	for slot in TIER_N:
		var k := _tier * TIER_N + slot
		var cd: Dictionary = CREEPS[k]
		var unl := maxi(0, int(cd.unlock) - _cel)
		var st := int(stock[k]) if k < stock.size() else int(cd.stock)
		var stt := 2 if unl > 0 else (3 if st <= 0 else (1 if gold < cd.cost else 0))
		var refill := ceili(float(cd.rs) * (1.0 - (float(rf[k]) / 100.0 if k < rf.size() else 0.0)))
		var tip := ["To %s: %s." % [who, cd.tip], "HP %d · speed %.1f · %s" % [int(cd.hp * bold), cd.spd, _armor_line(str(cd.arm))],
			"Steals %d li%s if it gets in · +%d income for you" % [cd.lives, "fe" if cd.lives == 1 else "ves", cd.inc],
			"Stock %d / %d, one more every %ds" % [st, int(cd.stock), int(cd.rs)]]
		if cd.get("heavy", false):
			tip.insert(2, "Heavy: trampolines can't bounce it, slows work half as well")
		items[6 + slot] = {"a": LtwHud.A_SEND + slot, "icon": "c%d" % k, "c": CREEP_COL[vis_of(k)], "name": "SEND %s%s" % [_n_of(k), cd.name], "cost": "$%d" % cd.cost, "state": stt,
			"note": _mmss(unl), "tip": tip, "stock": st if unl <= 0 else -1,
			"cd": (float(rf[k]) / 100.0 if k < rf.size() else 0.0) if unl <= 0 and st < int(cd.stock) else 0.0,
			"why": ("Unlocks in %s" % _mmss(unl)) if unl > 0 else (("Out of stock: one more in %ds" % refill) if st <= 0 else (("Need $%d more" % (cd.cost - gold)) if gold < cd.cost else ""))}
	var k := -1
	if LtwHud.Controls.using_pad and _cur_view >= LtwHud.A_SEND and _cur_view < LtwHud.A_SEND + TIER_N:
		k = _tier * TIER_N + _cur_view - LtwHud.A_SEND
	if k < 0:
		return {}
	var cd: Dictionary = CREEPS[k]
	var unl := maxi(0, int(cd.unlock) - _cel)
	var bar := [0.0, "Unlocks in %s" % _mmss(unl), Color(0.5, 0.5, 0.55)]
	if unl <= 0:
		bar = [minf(1.0, float(gold) / cd.cost), "$%d / $%d" % [mini(gold, cd.cost), cd.cost], Color(0.3, 0.7, 0.35) if gold >= cd.cost else Color(0.75, 0.3, 0.3)]
	return {"icon": "c%d" % k, "c": CREEP_COL[vis_of(k)], "title": _n_of(k) + cd.name, "sub": "To %s: %s" % [who, cd.tip],
		"stats": [["HP", "%d" % int(cd.hp * bold)], ["Speed", "%.1f" % cd.spd], ["Armor", str(cd.arm)], ["Lives", "%d" % cd.lives], ["Bounty", "$%d" % cd.bounty], ["Income", "+%d" % cd.inc]],
		"bar": bar}


## Screenshots of the cursor UI (--ltw-shot=ghost|tower|pest|select): point the cursor for the camera.
var _ui_shot: String = (func():
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--ltw-shot="):
			return a.substr(11)
	return "").call()
var _shot_x := {}


func _shot_tick() -> void:
	if _ui_shot == "" or _hud == null or _cl.is_empty():
		return
	var li := _my_lane()
	var cam := get_viewport().get_camera_3d()
	if li < 0 or cam == null or _cel < 1:
		return
	var mid := get_viewport().get_visible_rect().size * Vector2(0.5, 0.42)
	var near := func(cells: Array) -> int:
		var best := -1
		var bd := INF
		for c in cells:
			var d := cam.unproject_position(_w(li, cell_center(c))).distance_to(mid)
			if d < bd:
				bd = d
				best = c
		return best
	var kinds: PackedByteArray = _vis_kinds[li]
	match _ui_shot:
		"ghost":
			_hud.placing = LtwHud.A_BUILD + T_LAUNCHER
			if _cel % 2 == 0 or not _shot_x.has("c"):   # (again while the camera settles)
				var free: Array = []
				for c in COLS * ROWS:
					if ghost_problem(li, c, T_LAUNCHER) == "":
						free.append(c)
				_shot_x["c"] = near.call(free)
			_hud._mouse = cam.unproject_position(_w(li, cell_center(int(_shot_x.c))))
		"tower", "select":
			if not _shot_x.has("c") or kinds[int(_shot_x.c)] == 0:
				var tw: Array = []
				for c in COLS * ROWS:
					if kinds[c] != 0 and kinds[c] != T_SPRINKLER:
						tw.append(c)
				_shot_x["c"] = near.call(tw)
			if int(_shot_x.c) >= 0:
				if _ui_shot == "select":
					_sel = int(_shot_x.c)
					_hud._mouse = mid + Vector2(260, 140)
				else:
					_hud._mouse = cam.unproject_position(_w(li, cell_center(int(_shot_x.c))) + Vector3.UP * 0.4)
		"tiers":   # 13:50 in, tier III on the card (the cursor on the monster truck), big pests walking in
			if not _shot_x.has("t") and game.is_server:
				_shot_x["t"] = true
				_clock = 830.0
				lanes[li].gold = 3000.0
				for k in [6, 8, 12, 13, 9, 14, 7, 10, 15, 11]:
					lanes[li].queue.append([k, (li + 1) % n_lanes])
			_tier = 2
			_tier_seen[2] = true
			var cell: Panel = _hud._cells[11].p
			_hud._mouse = cell.global_position + cell.size * 0.5
		"group":   # a drag box over level-1 sprinklers: the group card, the cursor on UPGRADE ALL
			if _many.is_empty():
				var c0: int = near.call(range(COLS * ROWS).filter(func(c): return kinds[c] == T_SPRINKLER and _vis_lvls[li][c] == 1 and _vis_busy[li][c] == 0))
				if c0 >= 0:
					_sel = c0
					_select_like()
			var cell: Panel = _hud._cells[0].p
			_hud._mouse = cell.global_position + cell.size * 0.5
		"work":   # a gadget under scaffolding selected, the cursor on CANCEL
			if _sel < 0 or _vis_busy[li][_sel] == 0:
				_sel = near.call(range(COLS * ROWS).filter(func(c): return _vis_busy[li][c] != 0))
			var cell: Panel = _hud._cells[1].p
			_hud._mouse = cell.global_position + cell.size * 0.5
		"research":   # the RESEARCH page, the cursor on the grill's research
			_page = 1
			var cell: Panel = _hud._cells[2].p
			_hud._mouse = cell.global_position + cell.size * 0.5
		"branch":   # a level-3 grill or launcher selected, the cursor on its second branch
			if not _shot_x.has("c") or _vis_lvls[li][int(_shot_x.c)] != 3:
				var tw: Array = []
				for c in COLS * ROWS:
					if (kinds[c] == T_BBQ or kinds[c] == T_LAUNCHER) and _vis_lvls[li][c] == 3:
						tw.append(c)
				_shot_x["c"] = near.call(tw)
			if int(_shot_x.c) >= 0:
				_sel = int(_shot_x.c)
				var cell: Panel = _hud._cells[2].p
				_hud._mouse = cell.global_position + cell.size * 0.5
		"pest":
			if not _shot_x.has("id") or not _cv.has(int(_shot_x.id)):
				var best := -1
				var bd := INF
				for id in _cv:
					var n: Node3D = _cv[id].n
					if lane_of_pos(n.position) != li:
						continue
					var d := cam.unproject_position(n.position).distance_to(mid)
					if d < bd:
						bd = d
						best = id
				_shot_x["id"] = best
			if _cv.has(int(_shot_x.id)):
				var v: Dictionary = _cv[int(_shot_x.id)]
				_hud._mouse = cam.unproject_position((v.n as Node3D).position + Vector3.UP * (1.7 if vis_of(int(v.k)) == C_DRONE else 0.35))


## The minimap: every yard (lawn, driveway), gadgets, pests and players. Only what we already draw.
func _map_data() -> Dictionary:
	if n_lanes <= 0 or _cl.is_empty():
		return {}
	var x0 := lane_x(0, n_lanes) - HALF_W - 1.0
	var x1 := lane_x(n_lanes - 1, n_lanes) + DRIVE_X + 2.0
	var out := {"bounds": Rect2(x0, GATE_Z - 0.5, x1 - x0, DOOR_Z - GATE_Z + 1.0)}
	var my_pid := Net.my_id()
	var li := _lane_of_pid(my_pid)
	var rects: Array = []
	var tws: Array = []
	for i in n_lanes:
		var lx := lane_x(i, n_lanes)
		var alive: bool = i < _cl.size() and _cl[i][3]
		var lc: Color = LANE_COLORS[i % LANE_COLORS.size()]
		rects.append([Rect2(lx + HALF_W + 0.6, -HALF_L, 3.2, HALF_L * 2.0), Color(0.6, 0.58, 0.56), null])
		rects.append([Rect2(lx - HALF_W, -HALF_L, HALF_W * 2.0, HALF_L * 2.0), Color(0.36, 0.62, 0.28) if alive else Color(0.3, 0.3, 0.3), Color(1, 0.85, 0.25) if i == li else lc])
		var kinds: PackedByteArray = _vis_kinds[i]
		for c in kinds.size():
			if kinds[c] != 0:
				var cc := cell_center(c)
				tws.append([Vector2(lx + cc.x, cc.y), TOWER_COL[kinds[c]], CELL * 0.8])
	out.rects = rects
	out.towers = tws
	var dots: Array = []
	for id in _cv:
		var n: Node3D = _cv[id].n
		var boss: bool = CREEPS[int(_cv[id].k)].get("boss", false)
		dots.append([Vector2(n.position.x, n.position.z), Color(1, 0.85, 0.2) if boss else Color(1, 0.3, 0.25), 3.0 if boss else 1.7])
	for pid in game.players_by_peer:
		var p = game.players_by_peer[pid]
		if is_instance_valid(p) and pid != my_pid:
			var pl := _lane_of_pid(pid)
			dots.append([Vector2(p.global_position.x, p.global_position.z), (LANE_COLORS[pl % LANE_COLORS.size()] as Color).lightened(0.3) if pl >= 0 else Color.WHITE, 2.6])
	out.dots = dots
	var me = game.players_by_peer.get(my_pid)
	if me != null and is_instance_valid(me):
		out.me = Vector2(me.global_position.x, me.global_position.z)
	return out



func _hl_setup() -> void:
	_hl = Node3D.new()
	_hl_mat = StandardMaterial3D.new()
	_hl_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	_hl_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	_hl_mat.albedo_color = Color(0.3, 1, 0.4, 0.55)
	for e in [[Vector3(CELL, 0.04, 0.1), Vector3(0, 0, -CELL * 0.5)], [Vector3(CELL, 0.04, 0.1), Vector3(0, 0, CELL * 0.5)],
			[Vector3(0.1, 0.04, CELL), Vector3(-CELL * 0.5, 0, 0)], [Vector3(0.1, 0.04, CELL), Vector3(CELL * 0.5, 0, 0)],
			[Vector3(CELL * 0.9, 0.01, CELL * 0.9), Vector3.ZERO]]:
		var mi := MeshInstance3D.new()
		var bm := BoxMesh.new()
		bm.size = e[0]
		mi.mesh = bm
		mi.position = e[1]
		mi.material_override = _hl_mat
		_hl.add_child(mi)
	_hl.visible = false
	add_child(_hl)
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
	mm.mesh = _mesh("grp", _box(Vector3(CELL * 0.92, 0.02, CELL * 0.92)))
	mm.instance_count = MANY_MAX
	mm.visible_instance_count = 0
	_grp_mm = MultiMeshInstance3D.new()
	_grp_mm.multimesh = mm
	var gm: StandardMaterial3D = _hl_mat.duplicate()
	gm.albedo_color = Color(1.0, 0.85, 0.2, 0.5)
	_grp_mm.material_override = gm
	add_child(_grp_mm)


# ------------------------------------------------------------------ labs (headless tests)

func _lab_setup() -> void:
	if not Net.lab.begins_with("ltw"):
		return
	match Net.lab:
		"ltw_bots", "ltw_bots8":
			_autopilot = true
			_instant = true
			_sim_mult = int(OS.get_environment("LTW_SIM")) if OS.has_environment("LTW_SIM") else 6   # (LTW_SIM: faster tuning runs)
		"ltw_walk":
			_autopilot = true
		"ltw_load":
			_autopilot = true
			_instant = true
			_sim_mult = 1
		"ltw_net":
			_autopilot = true
			_instant = true
		"ltw_build":
			_quiet = true
		"ltw_races":
			_quiet = true
			_build_now = true
		_:
			_quiet = true
			_build_now = true   # (labs written before build times set their yards up in one go)


func _lab_tick(dt: float) -> void:
	_ltw_t += dt
	var host = game.players_by_peer.get(1)
	match Net.lab:
		"ltw_path":
			_lab_path()
		"ltw_kill":
			_lab_kill()
		"ltw_send":
			_lab_send()
		"ltw_econ":
			_lab_econ()
		"ltw_branch":
			_lab_branch()
		"ltw_ghost":
			_lab_ghost()
		"ltw_tips":
			_lab_tips(host)
		"ltw_keys":
			_lab_keys(host)
		"ltw_build":
			_lab_build(host)
		"ltw_tiers":
			_lab_tiers(host)
		"ltw_races":
			_lab_races()
		"ltw_sfx":
			_lab_sfx()
		"ltw_race_pick":
			_lab_race_pick(host)
		"ltw_bots", "ltw_bots8", "ltw_walk":
			for L in lanes:
				if not L.alive and not _lab_x.has("out%d" % L.i):
					_lab_x["out%d" % L.i] = snappedf(_clock / 60.0, 0.1)
			if OS.has_environment("LTW_DEBUG") and int(_clock / 30.0) != int(_lab_x.get("dbg", -1)):
				_lab_x["dbg"] = int(_clock / 30.0)
				var row: Array = []
				for L in lanes:
					row.append("%s L%d g%d i%d w%d th%d c%d" % [L.name.substr(4, 3), L.lives, int(L.gold), int(BASE_INCOME + L.inc), int(L.worth), int(L.threat), L.count + L.queue.size()])
				print("DBG %d:%02d  %s" % [int(_clock) / 60, int(_clock) % 60, " | ".join(PackedStringArray(row))])
			if _winner >= 0 or (_ltw_t > 380.0 and _sim_mult > 1):
				lab_m["winner"] = lanes[_winner].name if _winner >= 0 else "none"
				lab_m["why"] = _over_why
				lab_m["sim_min"] = snappedf(_clock / 60.0, 0.1)
				lab_m["outs"] = _out_order.size()
				var incs: Array = []
				var tws: Array = []
				for L in lanes:
					incs.append(int(BASE_INCOME + L.inc))
					tws.append(L.towers.size())
				lab_m["income"] = incs
				lab_m["towers"] = tws
				var outs_at: Array = []
				var banked := 0
				for L in lanes:
					outs_at.append(_lab_x.get("out%d" % L.i, -1))
					if L.alive:
						banked = maxi(banked, int(L.gold))
				lab_m["out_min"] = outs_at
				lab_m["banked"] = banked   # the most gold any surviving yard sat on at the end
				lab_m["tier_sends"] = _tier_sent
				var rs: Array = []
				for L in lanes:
					rs.append(Races.RACES[int(L.race)].id)
				lab_m["races"] = rs
				lab_m["race_kills"] = race_kills
				lab_m["clock"] = time_left   # (-1: there's no match clock)
				# No clock (owner, 2026-12-03): the match ends by elimination, last yard standing, in a sensible
				# time (rush hour + overtime see to it); the big send tiers get used.
				lab_m["ok"] = _winner >= 0 and _clock >= 8.0 * 60.0 and _clock <= 35.0 * 60.0 and time_left < 0.0 \
					and (Net.lab == "ltw_walk" or (_over_why == "last yard standing" and _out_order.size() == n_lanes - 1 and int(_tier_sent[1]) > 0))
				_lab_done = true
				lab_report()
		"ltw_net":
			if _ltw_t > 1.0 and _lab_phase == 0:
				_lab_phase = 1
				_clock = 300.0
				for L in lanes:
					L.gold = 1500.0
			lab_m["peak_pests"] = maxi(int(lab_m.get("peak_pests", 0)), creeps.size())
			if _ltw_t < 20.0:
				_netb = 0
			elif _ltw_t >= 80.0:
				lab_m["bytes_s"] = int(_netb / (_ltw_t - 20.0))
				lab_m["ok"] = int(lab_m.peak_pests) > 30 and int(lab_m.bytes_s) < 16000
				_lab_done = true
				lab_report()
		"ltw_load":
			lab_m["peak_creeps"] = maxi(int(lab_m.get("peak_creeps", 0)), creeps.size())
			lab_m["peak_bytes"] = maxi(int(lab_m.get("peak_bytes", 0)), _last_packet)
			if _ltw_t > 1.0 and _lab_phase == 0:
				_lab_phase = 1
				_clock = 600.0
				for L in lanes:
					L.gold = 3000.0
			if _ltw_t > 40.0:
				lab_m["lanes"] = n_lanes
				lab_m["ents"] = game.entities.size()
				lab_m["fps"] = Engine.get_frames_per_second()
				lab_m["kbps_per_client"] = snappedf(float(lab_m.peak_bytes) * 10.0 / 1024.0, 0.1)
				lab_m["ok"] = game.entities.size() < 40 and int(lab_m.peak_bytes) < 12000
				_lab_done = true
				lab_report()


## ltw_net: what one client receives from the mode (state, pests + shots, grids), bytes/s (labs only).
var _netb := 0


func _nb(args: Array) -> void:
	if Net.lab == "ltw_net":
		_netb += var_to_bytes(args).size()


## A maze: a full wall is refused, the path gets longer, a gnome still walks it to the door.
func _lab_path() -> void:
	if _lab_phase == 0:
		_lab_phase = 1
		var L: Dictionary = lanes[0]
		L.gold = 10000.0
		var refused := 0
		var built := 0
		# Row 6 all the way across: the last tile must be refused.
		for col in COLS:
			if build(0, 6 * COLS + col, T_SPRINKLER) == "":
				built += 1
			else:
				refused += 1
		lab_m["row_built"] = built
		lab_m["row_refused"] = refused
		var empty := PackedByteArray()
		empty.resize(COLS * ROWS)
		lab_m["straight"] = snappedf(path_len(compute_dist(empty)), 0.1)
		# A serpentine (bot plan).
		for e in _bot_plan(0):
			build(0, e[0], e[1])
		lab_m["maze_len"] = snappedf(path_len(L.dist), 0.1)
		lab_m["path_open"] = L.dist[ENTRY] != INF
		lab_m["towers"] = L.towers.size()
		# Sprinklers off: one gnome walks the whole maze.
		for c in L.towers:
			L.towers[c].cd = 1e9
		lanes[3].gold = 100.0
		send(3, C_GNOME)
		_lab_x["t0"] = _clock
	elif _lab_phase == 1:
		if lanes[0].lives < START_LIVES:
			lab_m["gnome_walk_s"] = snappedf(_clock - float(_lab_x.t0), 0.1)
			lab_m["lives"] = lanes[0].lives
			# Now block a pest in: building on the tile it's on must be refused.
			lab_m["ok"] = lab_m.row_refused >= 1 and lab_m.path_open and lab_m.maze_len > lab_m.straight * 2.5
			_lab_done = true
			lab_report()
		elif _clock - float(_lab_x.t0) > 120.0:
			lab_m["ok"] = false
			lab_m["stuck"] = true
			_lab_done = true
			lab_report()


## Gadgets kill: 20 gnomes + 6 raccoons + 3 mowers walk a maze with a few upgrades. Nothing gets in.
func _lab_kill() -> void:
	if _lab_phase == 0:
		_lab_phase = 1
		var L: Dictionary = lanes[0]
		L.gold = 10000.0
		for e in _bot_plan(0):
			build(0, e[0], e[1])
		var n := 0
		for c in L.towers.keys():
			if n < 12:
				upgrade(0, c)
				n += 1
		L.gold = 0.0
		_clock = 200.0
		lanes[3].gold = 10000.0
		for k in 20:
			send(3, C_GNOME)
		for k in 6:
			send(3, C_RACCOON)
		for k in 3:
			send(3, C_MOWER)
		_lab_x["t0"] = _clock
	elif _lab_phase == 1:
		if (lanes[0].queue.is_empty() and lanes[0].count == 0) or _clock - float(_lab_x.t0) > 150.0:
			lab_m["killed"] = kills.get(lanes[0].pid, 0)
			lab_m["lives"] = lanes[0].lives
			lab_m["bounty"] = int(lanes[0].gold)
			lab_m["ok"] = lanes[0].lives == START_LIVES and int(lab_m.killed) == 29
			_lab_done = true
			lab_report()


## Sends: gold goes down, income goes up, the pests turn up in the NEXT yard, and the payout includes it.
func _lab_send() -> void:
	if _lab_phase == 0:
		_lab_phase = 1
		var L: Dictionary = lanes[0]
		L.gold = 100.0
		var ok1 := send(0, C_GNOME) == "" and send(0, C_GNOME) == ""
		_clock = 50.0
		var ok2 := send(0, C_RACCOON) == ""
		lab_m["sent_ok"] = ok1 and ok2
		lab_m["locked_refused"] = send(0, C_TRUCK) != ""
		lab_m["gold_after"] = int(L.gold)
		lab_m["income"] = int(BASE_INCOME + L.inc)
		lab_m["queued_next"] = lanes[1].queue.size()
		lab_m["queued_self"] = L.queue.size()
		_income_t = 0.01
		_lab_x["g"] = L.gold
	elif _lab_phase == 1 and _ltw_t > 0.5:
		_lab_phase = 2
		lab_m["payout"] = int(lanes[0].gold - float(_lab_x.g))
		# Knock out lane 1: lane 0 now sends to lane 2.
		lanes[1].lives = 1
		_spawn_creep(1, C_GNOME, 3)
		creeps[_next_cid - 1].z = DOOR_Z - 0.05
	elif _lab_phase == 2 and _ltw_t > 1.5:
		lab_m["lane1_out"] = not lanes[1].alive
		lab_m["new_target"] = target_of(0)
		lab_m["ok"] = lab_m.sent_ok and lab_m.locked_refused and lab_m.income == int(BASE_INCOME) + 4 and lab_m.queued_next == 3 and lab_m.payout == lab_m.income and lab_m.lane1_out and lab_m.new_target == 2
		_lab_done = true
		lab_report()


## WC3 economy: send STOCK (20 gnomes, the 21st refused, one more after its refill), a leak STEALS the lives
## for the sender, and the catch-up gold when a yard's attacker changes to a richer one.
func _lab_econ() -> void:
	if _lab_phase == 0:
		_lab_phase = 1
		var L: Dictionary = lanes[0]
		L.gold = 1000.0
		var sent := 0
		for n in 21:
			if send(0, C_GNOME) == "":
				sent += 1
		lab_m["gnomes_sent"] = sent
		lab_m["stock_left"] = int(L.stock[C_GNOME])
		lab_m["refused"] = send(0, C_GNOME)
		lanes[1].queue.clear()
		# A pest from yard 0 at yard 1's door.
		_spawn_creep(1, C_MOWER, 0)
		creeps[_next_cid - 1].z = DOOR_Z - 0.05
		_lab_x["t0"] = _clock
	elif _lab_phase == 1 and _clock - float(_lab_x.t0) > 1.3:
		_lab_phase = 2
		lab_m["stock_refilled"] = int(lanes[0].stock[C_GNOME])
		lab_m["victim_lives"] = lanes[1].lives
		lab_m["sender_lives"] = lanes[0].lives
		# Catch-up: yard 1 (income 5) goes out; yard 2's new attacker is yard 0 (income 30): +25 gold.
		lanes[0].inc = 30.0
		lanes[1].inc = 5.0
		lanes[2].gold = 0.0
		lanes[1].lives = 1
		_spawn_creep(1, C_GNOME, -1)
		creeps[_next_cid - 1].z = DOOR_Z - 0.05
		# The steal cap: a yard at MAX_LIVES gets no more.
		lanes[3].lives = MAX_LIVES
		_spawn_creep(0, C_GNOME, 3)
		creeps[_next_cid - 1].z = DOOR_Z - 0.05
	elif _lab_phase == 2 and _clock - float(_lab_x.t0) > 2.0:
		lab_m["lane1_out"] = not lanes[1].alive
		lab_m["catchup_gold"] = int(lanes[2].gold)
		lab_m["capped"] = lanes[3].lives
		lab_m["ok"] = lab_m.gnomes_sent == 20 and str(lab_m.refused).begins_with("out of stock") and lab_m.stock_refilled >= 1 \
			and lab_m.victim_lives == START_LIVES - 2 and lab_m.sender_lives == START_LIVES + 2 \
			and lab_m.lane1_out and lab_m.catchup_gold == 25 and lab_m.capped == MAX_LIVES
		_lab_done = true
		lab_report()


## ltw_build: WC3 construction and group orders. A new sprinkler is a construction site for BUILD_T (it
## blocks its tile, a gnome next to it takes no damage), then shoots; cancelling a construction or an
## upgrade gives the whole price back; an upgrade only lands after UP_T. Then through the HUD: a drag box
## over a row of six sprinklers (and a launcher) selects the six, 1 upgrades all six in one request,
## a group SELL (2 2) sells them; a double-click on a launcher selects every launcher.
func _lab_build(host) -> void:
	if host == null or _hud == null:
		if _ltw_t > 5.0 and not _lab_done:
			lab_m["ok"] = false
			lab_m["why"] = "no HUD"
			_lab_done = true
			lab_report()
		return
	var li := _lane_of_pid(1)
	if li < 0:
		return
	var L: Dictionary = lanes[li]
	var x: Dictionary = _lab_x
	var t := _ltw_t - float(x.get("t", 0.0))
	var step := func(n: int) -> void:
		_lab_phase = n
		x["t"] = _ltw_t
	var c1 := 3 * COLS + 5
	var row := 10
	match _lab_phase:
		0:
			if _ltw_t > 0.8:
				L.gold = 2000.0
				build(li, c1, T_SPRINKLER)
				lab_m["site_busy"] = L.busy[c1] == 1 and busy_of(L, c1) and L.kinds[c1] == T_SPRINKLER
				x["g"] = _lab_pest(li, C_GNOME, cell_center(c1 + 1))
				x["g"].hop = 0.0
				x["hp0"] = float(x.g.hp)
				# Cancel a construction: all back.
				build(li, c1 + 3, T_BBQ)
				var g0: float = L.gold
				sell(li, c1 + 3)
				lab_m["cancel_build_refund"] = int(L.gold - g0)
				lab_m["cancel_build_gone"] = L.kinds[c1 + 3] == 0 and not L.towers.has(c1 + 3)
				step.call(1)
		1:
			var g: Dictionary = x.g
			if creeps.has(g.id):
				g.x = cell_center(c1 + 1).x   # (hold the gnome next to the site)
				g.z = cell_center(c1 + 1).y
			if t > BUILD_T - 0.4 and not x.has("mid"):
				x["mid"] = true
				lab_m["no_fire_while_building"] = creeps.has(g.id) and float(g.hp) >= float(x.hp0)
			if t > BUILD_T + 0.8:
				lab_m["built_then_fires"] = L.busy[c1] == 0 and (not creeps.has(g.id) or float(g.hp) < float(x.hp0))
				if creeps.has(g.id):
					creeps.erase(g.id)
					L.count -= 1
				# Upgrade, cancel (all back, still level 1), upgrade again.
				lab_m["up_started"] = upgrade(li, c1) == "" and L.busy[c1] == 2 and L.lvls[c1] == 1
				lab_m["up_twice"] = upgrade(li, c1)
				var g0: float = L.gold
				sell(li, c1)
				lab_m["cancel_up_refund"] = int(L.gold - g0)
				lab_m["cancel_up_kept"] = L.kinds[c1] == T_SPRINKLER and L.lvls[c1] == 1 and L.busy[c1] == 0
				upgrade(li, c1)
				step.call(2)
		2:
			if t > 0.5 and not x.has("up_mid"):
				x["up_mid"] = true
				lab_m["up_level_during"] = L.lvls[c1]
			if t > float(UP_T[2]) + 0.4:
				lab_m["up_level_after"] = L.lvls[c1]
				lab_m["up_spent"] = int(L.towers[c1].spent)
				# A row of six sprinklers and a launcher at its end, built (instantly) for the HUD part.
				_build_now = true
				for col in range(2, 8):
					build(li, row * COLS + col, T_SPRINKLER)
				build(li, row * COLS + 8, T_LAUNCHER)
				build(li, 13 * COLS + 3, T_LAUNCHER)
				_build_now = false
				_hud.look_at_world(_w(li, cell_center(row * COLS + 5)))
				step.call(3)
		3:
			if t > 1.0:
				# Drag a box from above-left of the row's first tile to below-right of the launcher.
				var a := _lab_screen(li, row * COLS + 2) + Vector2(-25, -25)
				var b := _lab_screen(li, row * COLS + 8) + Vector2(25, 25)
				_lab_drag(a, b)
				step.call(4)
		4:
			if t > 0.4:
				lab_m["box_selected"] = _many.size()
				lab_m["box_kind"] = int(L.kinds[_sel]) if _sel >= 0 else -1
				x["g1"] = L.gold
				_lab_key(KEY_1)
				step.call(5)
		5:
			if t > 0.4:
				var n := 0
				for col in range(2, 8):
					if L.busy[row * COLS + col] == 2:
						n += 1
				lab_m["group_upgrading"] = n
				lab_m["group_paid"] = int(float(x.g1) - L.gold)
				step.call(6)
		6:
			if t > float(UP_T[2]) + 0.3:
				var n := 0
				for col in range(2, 8):
					if L.lvls[row * COLS + col] == 2:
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
			if t > 0.4:
				var n := 0
				for col in range(2, 8):
					if L.kinds[row * COLS + col] != 0:
						n += 1
				lab_m["group_left_after_sell"] = n
				lab_m["launcher_kept"] = L.kinds[row * COLS + 8] == T_LAUNCHER
				var p := _lab_screen(li, row * COLS + 8)
				_lab_mouse(p)
				_lab_mouse(p, MOUSE_BUTTON_LEFT, false, true)   # a double-click
				step.call(9)
		9:
			if t > 0.4:
				lab_m["dbl_selected"] = _many.size()
				lab_m["ok"] = lab_m.site_busy and lab_m.cancel_build_refund == TOWERS[T_BBQ].cost[0] and lab_m.cancel_build_gone \
					and lab_m.no_fire_while_building and lab_m.built_then_fires and lab_m.up_started and str(lab_m.up_twice) == "already upgrading" \
					and lab_m.cancel_up_refund == TOWERS[T_SPRINKLER].cost[1] and lab_m.cancel_up_kept and lab_m.up_level_during == 1 \
					and lab_m.up_level_after == 2 and lab_m.up_spent == TOWERS[T_SPRINKLER].cost[0] + TOWERS[T_SPRINKLER].cost[1] \
					and lab_m.box_selected == 6 and lab_m.box_kind == T_SPRINKLER and lab_m.group_upgrading == 6 \
					and lab_m.group_paid == 6 * TOWERS[T_SPRINKLER].cost[1] and lab_m.group_level2 == 6 and lab_m.still_selected == 6 \
					and lab_m.group_left_after_sell == 0 and lab_m.launcher_kept and lab_m.dbl_selected == 2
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


## Puts a fresh pest of kind k on lane i at local (x, z) (labs).
func _lab_pest(i: int, k: int, at: Vector2) -> Dictionary:
	_spawn_creep(i, k, 3)
	var d: Dictionary = creeps[(_next_cid + 64999) % 65000 if _next_cid == 1 else _next_cid - 1]
	d.x = at.x
	d.z = at.y
	return d


## WC3 tech tree: a level-3 gadget can't branch before its research; research takes gold and time (through
## the card's requests); then both branches work: a BUG ZAPPER's zap jumps to 3 pests (a drone too), a BOUNCE
## HOUSE bounces every pest in range, a SNOW CONE MACHINE chills.
func _lab_branch() -> void:
	var li := _lane_of_pid(1)
	if li < 0:
		return
	var L: Dictionary = lanes[li]
	var cz := 10 * COLS + 5     # zapper
	var ct := 3 * COLS + 5      # bounce house
	var cs := 16 * COLS + 1     # snow cone machine
	if _lab_phase == 0:
		_lab_phase = 1
		L.gold = 9000.0
		for c in [cz, ct, cs]:
			var k: int = T_BBQ if c == cz else (T_TRAMP if c == ct else T_SPRINKLER)
			build(li, c, k)
			upgrade(li, c)
			upgrade(li, c)
		lab_m["before_research"] = upgrade(li, cz, 1)
		lab_m["research"] = _srv_req(1, A_RESEARCH + T_BBQ, 0)
		lab_m["again"] = research(li, T_BBQ)
		lab_m["during"] = upgrade(li, cz, 1)
		research(li, T_TRAMP)
		research(li, T_SPRINKLER)
		for k in TOWERS.size():
			if int(L.res[k]) == 1:
				L.res_t[k] = 0.2
		_lab_x["t0"] = _clock
	elif _lab_phase == 1 and _clock - float(_lab_x.t0) > 0.5:
		_lab_phase = 2
		lab_m["researched"] = [L.res[T_BBQ], L.res[T_TRAMP], L.res[T_SPRINKLER]]
		lab_m["branch_req"] = _srv_req(1, LtwHud.A_UPGRADE, cz + COLS * ROWS)
		upgrade(li, ct, 0)
		upgrade(li, cs, 1)
		lab_m["levels"] = [L.lvls[cz], L.lvls[ct], L.lvls[cs]]
		lab_m["names"] = [stat(T_BBQ, L.lvls[cz]).name, stat(T_TRAMP, L.lvls[ct]).name, stat(T_SPRINKLER, L.lvls[cs]).name]
		lab_m["maxed"] = upgrade(li, cz, 0)
		lab_m["sell_back"] = int(floorf(float(L.towers[cz].spent) * SELL_BACK))
		# Zapper: 2 raccoons + a drone right by it, one shot.
		var at := cell_center(cz)
		var k0: int = kills.get(L.pid, 0)
		var ps := [_lab_pest(li, C_RACCOON, at + Vector2(1.3, 0.0)), _lab_pest(li, C_RACCOON, at + Vector2(-1.3, 0.0)), _lab_pest(li, C_DRONE, at + Vector2(0.0, 1.3))]
		for c in L.towers:
			L.towers[c].cd = 9.0
		L.towers[cz].cd = 0.0
		_towers_tick(0.016)
		var hurt := 0
		for d in ps:
			if not creeps.has(d.id) or d.hp < d.max:
				hurt += 1
		lab_m["zapped"] = hurt
		for d in ps:
			creeps.erase(d.id)
		# Bounce house: two gnomes in range both go back up the path.
		var bt := cell_center(ct)
		var g1 := _lab_pest(li, C_GNOME, bt + Vector2(0.0, 1.3))
		var g2 := _lab_pest(li, C_GNOME, bt + Vector2(1.3, 1.3))
		L.towers[ct].cd = 0.0
		_towers_tick(0.016)
		lab_m["bounced"] = int(g1.hop > 0.0) + int(g2.hop > 0.0)
		creeps.erase(g1.id)
		creeps.erase(g2.id)
		# Snow cone: a mower gets chilled.
		var sc := cell_center(cs)
		var m := _lab_pest(li, C_MOWER, sc + Vector2(1.3, 0.0))
		L.towers[cs].cd = 0.0
		_towers_tick(0.016)
		lab_m["chilled"] = m.slow_t > 0.0 and m.slow > 0.3
		creeps.erase(m.id)
		L.count = 0
		lab_m["ok"] = lab_m.before_research == "research it first" and lab_m.research == "" and lab_m.again != "" and lab_m.during != "" \
			and lab_m.researched == [2, 2, 2] and lab_m.branch_req == "" and lab_m.levels == [5, 4, 5] and lab_m.maxed == "already maxed" \
			and lab_m.zapped == 3 and lab_m.bounced == 2 and lab_m.chilled
		_lab_done = true
		lab_report()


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


## A mouse click (or just a move) at a screen point, through Input like a real one.
func _lab_mouse(at: Vector2, button := MOUSE_BUTTON_LEFT, shift := false, dbl := false) -> void:
	at = get_viewport().get_final_transform() * at   # (events arrive in window pixels)
	var mv := InputEventMouseMotion.new()
	mv.position = at
	mv.global_position = at
	Input.parse_input_event(mv)
	if button == 0:
		return
	for down in [true, false]:
		var e := InputEventMouseButton.new()
		e.button_index = button
		e.position = at
		e.global_position = at
		e.shift_pressed = shift
		e.double_click = dbl and down
		e.pressed = down
		Input.parse_input_event(e)


## Where a tile of yard li is on screen (and pan the camera over it first with look=true).
func _lab_screen(li: int, c: int) -> Vector2:
	var cam := get_viewport().get_camera_3d()
	var cc := cell_center(c)
	return cam.unproject_position(_w(li, cc, 0.0)) if cam != null else Vector2(-1, -1)


## ltw_keys: the RTS controls end to end, through the HUD (keys, clicks, the controller):
## 2 picks a ball launcher (its ghost follows the cursor), a click on the lawn builds it; a click on it
## selects it, 1 upgrades it, 2 2 sells it (one press only arms it); 1 + Shift-clicks build two sprinklers
## and keep placing, RMB cancels; 7 sends a gnome from anywhere; a controller walks the card with D-pad
## right and sends with {use}, L-stick click folds and unfolds the YARDS board. Every one of them goes to the server as a request (_srv_req).
func _lab_keys(host) -> void:
	if host == null or _hud == null:
		if _ltw_t > 5.0 and not _lab_done:
			lab_m["ok"] = false
			lab_m["why"] = "no HUD"
			_lab_done = true
			lab_report()
		return
	var li := _lane_of_pid(1)
	if li < 0:
		return
	var L: Dictionary = lanes[li]
	var c := 9 * COLS + 3
	var c2 := 9 * COLS + 6
	var c3 := 9 * COLS + 7
	var x: Dictionary = _lab_x
	var t := _ltw_t - float(x.get("t", 0.0))
	var step := func(n: int) -> void:
		_lab_phase = n
		x["t"] = _ltw_t
	match _lab_phase:
		0:
			if _ltw_t > 0.8:
				L.gold = 1000.0
				_hud.look_at_world(_w(li, cell_center(c)))
				step.call(1)
		1:
			if t > 1.0:
				_lab_key(KEY_2)
				step.call(2)
		2:
			if t > 0.3:
				lab_m["placing"] = _hud.placing == LtwHud.A_BUILD + T_LAUNCHER
				_lab_mouse(_lab_screen(li, c), 0)
				step.call(3)
		3:
			if t > 0.3:
				lab_m["ghost_green"] = bool(_hud._ghost.get("ok", false))
				_lab_mouse(_lab_screen(li, c))
				step.call(4)
		4:
			if t > 0.5:
				lab_m["built"] = TOWERS[L.kinds[c]].get("name", "none") if L.kinds[c] != 0 else "none"
				lab_m["placing_after"] = _hud.placing
				_lab_mouse(_lab_screen(li, c))   # select it
				step.call(5)
		5:
			if t > 0.3:
				lab_m["selected"] = _sel == c
				step.call(6)
		6:
			if t > 0.3:
				_lab_key(KEY_1)
				step.call(7)
		7:
			if t > 0.5:
				lab_m["level"] = L.lvls[c]
				_lab_key(KEY_2)
				step.call(8)
		8:
			if t > 0.3:
				x["after_1"] = L.kinds[c] != 0
				_lab_key(KEY_2)
				step.call(9)
		9:
			if t > 0.5:
				lab_m["sold"] = L.kinds[c] == 0 and bool(x.after_1)
				lab_m["deselected"] = _sel == -1
				_lab_key(KEY_1)
				step.call(10)
		10:
			if t > 0.3:
				_lab_mouse(_lab_screen(li, c2), MOUSE_BUTTON_LEFT, true)
				step.call(11)
		11:
			if t > 0.4:
				_lab_mouse(_lab_screen(li, c3), MOUSE_BUTTON_LEFT, true)
				step.call(12)
		12:
			if t > 0.4:
				lab_m["shift_built"] = int(L.kinds[c2] == T_SPRINKLER) + int(L.kinds[c3] == T_SPRINKLER)
				lab_m["still_placing"] = _hud.placing == LtwHud.A_BUILD + T_SPRINKLER
				_lab_mouse(_lab_screen(li, c), MOUSE_BUTTON_RIGHT)
				step.call(13)
		13:
			if t > 0.3:
				lab_m["rmb_cancel"] = _hud.placing == -1
				x["inc0"] = L.inc
				respawn(host, _w(li, Vector2(-3, -6), 1.0))   # in the middle of the lawn: sends work from anywhere
				step.call(14)
		14:
			if t > 0.6:
				_lab_key(KEY_7)
				step.call(15)
		15:
			if t > 0.5:
				lab_m["send_income"] = int(L.inc - float(x.inc0))
				x["inc1"] = L.inc
				x["k"] = 0
				step.call(16)
		16:
			# Controller: D-pad right walks the card (0, 1, 2, 3, 4, 5 = RESEARCH, then the gnome).
			if t > 0.15:
				x["t"] = _ltw_t
				_lab_key(JOY_BUTTON_DPAD_RIGHT, true)
				x["k"] = int(x.k) + 1
				if int(x.k) >= 7:
					step.call(17)
		17:
			if t > 0.3:
				lab_m["cursor"] = _cur_view - LtwHud.A_SEND
				_lab_key(JOY_BUTTON_X, true)
				step.call(18)
		18:
			if t > 0.5:
				lab_m["pad_send_income"] = int(L.inc - float(x.inc1))
				_lab_key(JOY_BUTTON_LEFT_STICK, true)   # L-stick click folds the YARDS board (B)
				step.call(19)
		19:
			if t > 0.3:
				lab_m["l3_folds"] = not _hud._board_open and "(L3)" in str(_hud._board_head[0].text)
				_lab_key(JOY_BUTTON_LEFT_STICK, true)
				step.call(20)
		20:
			if t > 0.3:
				lab_m["l3_unfolds"] = _hud._board_open
				lab_m["ok"] = lab_m.l3_folds and lab_m.l3_unfolds and lab_m.placing and lab_m.ghost_green and lab_m.built == TOWERS[T_LAUNCHER].name and lab_m.placing_after == -1 and lab_m.selected \
					and lab_m.level == 2 and lab_m.sold and lab_m.deselected and lab_m.shift_built == 2 and lab_m.still_placing and lab_m.rmb_cancel \
					and lab_m.send_income == CREEPS[C_GNOME].inc and lab_m.cursor == C_GNOME and lab_m.pad_send_income == CREEPS[C_GNOME].inc
				_lab_done = true
				lab_report()


## ltw_tiers: the send-tier tabs (locked until their time, ` cycles the open ones, a click picks one, the
## bottom row then sends that tier) and the WC3 grid hotkeys (4x3 card, QWER... press the slots, WASD
## stops walking while the card is up and comes back after).
func _lab_tiers(host) -> void:
	if host == null or _hud == null:
		if _ltw_t > 5.0 and not _lab_done:
			lab_m["ok"] = false
			lab_m["why"] = "no HUD"
			_lab_done = true
			lab_report()
		return
	var li := _lane_of_pid(1)
	if li < 0:
		return
	var L: Dictionary = lanes[li]
	var x: Dictionary = _lab_x
	var t := _ltw_t - float(x.get("t", 0.0))
	var step := func(n: int) -> void:
		_lab_phase = n
		x["t"] = _ltw_t
	match _lab_phase:
		0:
			if _ltw_t > 0.8:
				L.gold = 20000.0
				lab_m["tabs"] = _hud._v.get("card", {}).get("tiers", []).size()
				_lab_key(KEY_QUOTELEFT)   # tier II is locked at 0:00: stays on I
				step.call(1)
		1:
			if t > 0.4:
				lab_m["locked_stays"] = _tier == 0
				lab_m["locked_refused"] = _srv_req(1, LtwHud.A_SEND + 0, 1) != ""   # (a client that skips the tab)
				_clock = 540.0   # tier II open, III not yet
				step.call(2)
		2:
			if t > 0.6:
				_lab_key(KEY_QUOTELEFT)
				step.call(3)
		3:
			if t > 0.4:
				lab_m["tier_after_key"] = _tier
				x["inc0"] = L.inc
				_lab_key(KEY_7)   # tier II, slot 0: GNOME KING
				step.call(4)
		4:
			if t > 0.5:
				lab_m["tier2_income"] = int(L.inc - float(x.inc0))
				_lab_key(KEY_QUOTELEFT)   # III is locked: wraps round to I
				step.call(5)
		5:
			if t > 0.4:
				lab_m["wrapped"] = _tier == 0
				var tp: Control = _hud._tiers[1].p
				var r: Rect2 = _hud._rect_of(tp)
				_lab_mouse(r.position + r.size * 0.5)
				step.call(6)
		6:
			if t > 0.4:
				lab_m["clicked_tab"] = _tier
				# Grid hotkeys on: the card goes 4x3 with QWER... keys.
				LtwHud.Controls.ltw_grid = true
				step.call(7)
		7:
			if t > 0.4:
				lab_m["grid_cols"] = _hud._card_grid.columns
				lab_m["grid_key0"] = (_hud._cells[0].key as Label).text
				var w_bound := false
				for ev in InputMap.action_get_events("move_up"):
					if ev is InputEventKey and (ev as InputEventKey).physical_keycode == KEY_W:
						w_bound = true
				lab_m["w_lifted"] = not w_bound
				_lab_key(KEY_Q)   # slot 0: SPRINKLER
				step.call(8)
		8:
			if t > 0.4:
				lab_m["q_places"] = _hud.placing == LtwHud.A_BUILD + T_SPRINKLER
				_hud.cancel_place()
				x["inc1"] = L.inc
				_lab_key(KEY_D)   # slot 6: the bottom row's first send (tier II now: GNOME KING)
				step.call(9)
		9:
			if t > 0.5:
				lab_m["d_sends"] = int(L.inc - float(x.inc1))
				LtwHud.Controls.ltw_grid = false
				step.call(10)
		10:
			if t > 0.4:
				var w_back := false
				for ev in InputMap.action_get_events("move_up"):
					if ev is InputEventKey and (ev as InputEventKey).physical_keycode == KEY_W:
						w_back = true
				lab_m["w_back"] = w_back
				lab_m["cols_back"] = _hud._card_grid.columns
				lab_m["key0_back"] = (_hud._cells[0].key as Label).text
				lab_m["ok"] = lab_m.tabs == TIERS and lab_m.locked_stays and lab_m.locked_refused and lab_m.tier_after_key == 1 \
					and lab_m.tier2_income == CREEPS[TIER_N].inc and lab_m.wrapped and lab_m.clicked_tab == 1 and lab_m.grid_cols == 4 \
					and lab_m.grid_key0 == "Q" and lab_m.w_lifted and lab_m.q_places and lab_m.d_sends == CREEPS[TIER_N].inc \
					and w_back and lab_m.cols_back == 6 and lab_m.key0_back == "1"
				_lab_done = true
				lab_report()


## ltw_ghost: the ghost is green on a free tile and red (with the reason) on the gate tile, a taken tile,
## a neighbour's yard, a tile that would close the path and when you can't pay. The server refuses the
## same things when asked directly (a client that skips the ghost), and rate-limits a flood.
func _lab_ghost() -> void:
	if _hud == null:
		return
	var li := _lane_of_pid(1)
	if li < 0:
		return
	var L: Dictionary = lanes[li]
	var x: Dictionary = _lab_x
	var t := _ltw_t - float(x.get("t", 0.0))
	var a := LtwHud.A_BUILD + T_SPRINKLER
	var at := func(lane: int, c: int) -> Vector3:
		return _w(lane, cell_center(c), 0.0)
	match _lab_phase:
		0:
			if _ltw_t > 0.8:
				L.gold = 1000.0
				# A wall across row 6 with one gap at the right edge.
				for col in COLS - 1:
					build(li, 6 * COLS + col, T_SPRINKLER)
				build(li, 10 * COLS + 2, T_SPRINKLER)
				_lab_phase = 1
				x["t"] = _ltw_t
		1:
			if t > 0.5:
				var g := {}
				g["free"] = _ui_ghost(a, at.call(li, 12 * COLS + 4))
				g["gate"] = _ui_ghost(a, at.call(li, ENTRY))
				g["taken"] = _ui_ghost(a, at.call(li, 10 * COLS + 2))
				g["block"] = _ui_ghost(a, at.call(li, 6 * COLS + COLS - 1))
				g["neighbour"] = _ui_ghost(a, at.call((li + 1) % n_lanes, 12 * COLS + 4))
				for k in g:
					lab_m["ghost_" + k] = [bool(g[k].get("ok", false)), str(g[k].get("why", ""))]
				# The server, asked directly.
				lab_m["srv_block"] = _srv_req(1, a, 6 * COLS + COLS - 1)
				lab_m["srv_gate"] = _srv_req(1, a, ENTRY)
				lab_m["srv_bad_cell"] = _srv_req(1, a, 9999)
				lab_m["srv_sell_empty"] = _srv_req(1, LtwHud.A_SELL, 12 * COLS + 4)
				L.gold = 3.0
				_lab_phase = 2
				x["t"] = _ltw_t
		2:
			if t > 0.5:   # (the client sees the new gold with the next 4 Hz state)
				var g: Dictionary = _ui_ghost(a, at.call(li, 12 * COLS + 4))
				lab_m["ghost_poor"] = [bool(g.get("ok", false)), str(g.get("why", ""))]
				lab_m["srv_poor"] = _srv_req(1, a, 12 * COLS + 4)
				_ui_ghost(-1, Vector3.INF)
				# A flood: 40 requests at once, most are dropped.
				L.gold = 100000.0
				var slow := 0
				for k in 40:
					if _srv_req(1, LtwHud.A_SEND + C_GNOME, 0) == "slow down":
						slow += 1
				lab_m["flood_dropped"] = slow
				var gr: Dictionary = lab_m
				lab_m["ok"] = gr.ghost_free[0] and not gr.ghost_gate[0] and not gr.ghost_taken[0] and not gr.ghost_block[0] and not gr.ghost_neighbour[0] \
					and not gr.ghost_poor[0] and str(gr.ghost_block[1]).contains("block") and str(gr.ghost_poor[1]).contains("Need") \
					and gr.srv_block != "" and gr.srv_gate != "" and gr.srv_bad_cell != "" and gr.srv_sell_empty != "" and gr.srv_poor != "" \
					and slow >= 10 and slow <= 30 and L.kinds[6 * COLS + COLS - 1] == 0
				_lab_done = true
				lab_report()


## ltw_tips: hover tooltips. The mouse over one of your gadgets, over a pest and over the minimap pops a
## tooltip with its name; the data has the stats; a card button has its own (cost, what it does).
func _lab_tips(host) -> void:
	if _hud == null or host == null:
		return
	var li := _lane_of_pid(1)
	if li < 0:
		return
	var L: Dictionary = lanes[li]
	var x: Dictionary = _lab_x
	var t := _ltw_t - float(x.get("t", 0.0))
	var c := 9 * COLS + 3
	var step := func(n: int) -> void:
		_lab_phase = n
		x["t"] = _ltw_t
	match _lab_phase:
		0:
			if _ltw_t > 0.8:
				L.gold = 1000.0
				build(li, c, T_LAUNCHER)
				upgrade(li, c)
				_hud.look_at_world(_w(li, cell_center(c)))
				step.call(1)
		1:
			if t > 1.0:
				_lab_mouse(_lab_screen(li, c), 0)
				step.call(2)
		2:
			if t > 0.3:
				lab_m["tower_tip"] = _hud._tip_title.text if _hud._tip.visible else ""
				lab_m["tower_lines"] = _hud._tip_body.text.split("\n").size()
				# A pest standing still in our yard, in view.
				_spawn_creep(li, C_MOWER, -1)
				var d: Dictionary = creeps[_next_cid - 1]
				var cc := cell_center(12 * COLS + 3)
				d.x = cc.x
				d.z = cc.y
				x["pid"] = d.id
				for tw in L.towers.values():
					tw.cd = 1e9   # (don't shoot it)
				step.call(3)
		3:
			if creeps.has(int(x.pid)):
				var d: Dictionary = creeps[int(x.pid)]
				var cc := cell_center(12 * COLS + 3)
				d.x = cc.x
				d.z = cc.y
			if t > 0.8 and _cv.has(int(x.pid)):
				var n: Node3D = _cv[int(x.pid)].n
				var cam := get_viewport().get_camera_3d()
				_lab_mouse(cam.unproject_position(n.position + Vector3.UP * 0.35), 0)
				step.call(4)
		4:
			if creeps.has(int(x.pid)):
				var d: Dictionary = creeps[int(x.pid)]
				var cc := cell_center(12 * COLS + 3)
				d.x = cc.x
				d.z = cc.y
			if t > 0.3:
				lab_m["pest_tip"] = _hud._tip_title.text if _hud._tip.visible else ""
				lab_m["pest_cost"] = _hud._tip_cost.text
				# The minimap: over the next yard.
				var mr: Rect2 = _hud._rect_of(_hud._map)
				var d: Dictionary = _map_data()
				var b: Rect2 = d.bounds
				var sz: Vector2 = _hud._map.size
				var s := minf(sz.x / b.size.x, sz.y / b.size.y)
				var off: Vector2 = (sz - b.size * s) * 0.5 - b.position * s
				var nx := (li + 1) % n_lanes
				var wp := Vector2(lane_x(nx, n_lanes), 0.0)
				_lab_mouse(mr.position + (wp * s + off) * _hud._s, 0)
				x["nx"] = nx
				step.call(5)
		5:
			if t > 0.3:
				lab_m["map_tip"] = _hud._tip_title.text if _hud._tip.visible else ""
				# A card button (top row, slot 1: the ball launcher).
				_lab_mouse(_hud._rect_of(_hud._cells[1].p).get_center(), 0)
				step.call(6)
		6:
			if t > 0.3:
				lab_m["card_tip"] = _hud._tip_title.text if _hud._tip.visible else ""
				lab_m["card_cost"] = _hud._tip_cost.text
				var tt: Dictionary = tower_tip(li, c)
				var pt: Dictionary = pest_tip(C_MOWER, 0.5)
				lab_m["data_ok"] = str(tt.title).contains("lv 2") and str(tt.cost).contains("Upgrade") and str(pt.cost).contains("Bounty") and (pt.lines as Array).size() >= 3
				lab_m["ok"] = str(lab_m.tower_tip).begins_with(TOWERS[T_LAUNCHER].name) and int(lab_m.tower_lines) >= 3 and str(lab_m.pest_tip) == CREEPS[C_MOWER].name \
					and str(lab_m.map_tip).begins_with(str(lanes[int(x.nx)].name)) and str(lab_m.card_tip).begins_with(TOWERS[T_LAUNCHER].name) \
					and str(lab_m.card_cost).contains("$") and lab_m.data_ok
				_lab_done = true
				lab_report()


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## Your own yard's patio (no yard: the sidewalk behind the lanes).
func unstuck_point(p) -> Vector3:
	var li := _lane_of_pid(p.peer_id)
	if li < 0:
		return safe_spot(p, [Vector3(0, 1.2, -HALF_L - 5.5)])
	return safe_spot(p, [_w(li, Vector2(0, HALF_L + 1.4), 1.2), _w(li, Vector2(-1.6, HALF_L + 1.4), 1.2), _w(li, Vector2(1.6, HALF_L + 1.4), 1.2)])


## Builder races: every race (one yard each) builds its maze (every role), upgrades to level 3, researches,
## takes both level-4 branches, and kills a mixed wave (gnomes, raccoons, mowers, drones, flamingos). Its
## specials show up on the way: poison / burn, stuns, paint, auras, gold.
func _lab_races() -> void:
	match _lab_phase:
		0:
			if _ltw_t < 0.5:
				return
			_lab_phase = 1
			for L in lanes:
				L.race = L.i % Races.N
				L.gold = 99999.0
				var plan := _bot_plan(L.i)
				var built := 0
				for j in mini(plan.size(), 44):
					if build(L.i, plan[j][0], plan[j][1]) == "":
						built += 1
				# Every role at least once (the plan has the special late in some yards).
				for s in Races.SLOTS:
					var has := false
					for c in L.towers:
						has = has or L.towers[c].k == kind_for(int(L.race), s)
					if not has:
						for c in [17 * COLS + 2, 17 * COLS + 8, 1 * COLS + 2, 1 * COLS + 8, 17 * COLS + 1]:
							if L.kinds[c] == 0 and build(L.i, c, kind_for(int(L.race), s)) == "":
								built += 1
								break
				for c in L.towers.keys():
					upgrade(L.i, c)
					upgrade(L.i, c)
				for s in Races.SLOTS:
					research(L.i, kind_for(int(L.race), s))
					L.res[kind_for(int(L.race), s)] = 2
				var n := 0
				var branched := 0
				for c in L.towers.keys():
					if upgrade(L.i, c, n % 2) == "":
						branched += 1
					n += 1
				_lab_x["built%d" % L.i] = built
				_lab_x["branched%d" % L.i] = branched
				_lab_x["towers%d" % L.i] = L.towers.size()
				_lab_x["lives0_%d" % L.i] = L.lives
				L.gold = 0.0
				# Every gadget fires once at a raccoon right next to it (its specials get counted).
				for c in L.towers:
					for c2 in L.towers:
						L.towers[c2].cd = 9.0
					L.towers[c].cd = 0.0
					var d := _lab_pest(L.i, C_RACCOON, cell_center(c) + Vector2(0.0, 1.2))
					_towers_tick(0.016)
					if creeps.has(d.id):
						creeps.erase(d.id)
						L.count -= 1
				for c2 in L.towers:
					L.towers[c2].cd = 0.5
			_clock = 420.0
			_lab_x["t0"] = _ltw_t
			for L in lanes:
				for k in [C_GNOME, C_RACCOON, C_DRONE, C_MOWER, C_FLAMINGO, TIER_N + C_GNOME, TIER_N + C_RACCOON, TIER_N + C_MOWER, TIER_N + C_DRONE, TIER_N + C_GNOME, TIER_N + C_FLAMINGO, TIER_N + C_MOWER, 2 * TIER_N + C_GNOME, 2 * TIER_N + C_RACCOON, TIER_N + C_DRONE, TIER_N + C_MOWER]:
					for m in int(CREEPS[k].n):
						L.queue.append([k, -1])
		1:
			for L in lanes:
				if not L.aura.is_empty():
					_lab_x["aura%d" % int(L.race)] = true
				if int(L.tgold) > 0:
					_lab_x["gold%d" % int(L.race)] = true
			var left := 0
			for L in lanes:
				left += L.queue.size() + L.count
			if (left == 0 and _ltw_t - float(_lab_x.t0) > 5.0) or _ltw_t - float(_lab_x.t0) > 150.0:
				_lab_phase = 2
				var rows: Array = []
				var ok := true
				for L in lanes:
					var r: int = int(L.race)
					var lost: int = int(_lab_x["lives0_%d" % L.i]) - int(L.lives)
					var kl: int = int(race_kills.get(r, 0))
					rows.append("%s built %d branched %d kills %d lost %d" % [Races.RACES[r].id, _lab_x["built%d" % L.i], _lab_x["branched%d" % L.i], kl, lost])
					ok = ok and int(_lab_x["built%d" % L.i]) >= 40 and int(_lab_x["branched%d" % L.i]) == int(_lab_x["towers%d" % L.i]) and kl >= 18 and lost <= 12
				lab_m["races"] = rows
				var sp := {}
				for key in ["dot", "stun", "amp", "aura", "gold", "slow", "chill"]:
					var have: Array = []
					for r in Races.N:
						if _lab_x.has("%s%d" % [key, r]):
							have.append(Races.RACES[r].id)
					sp[key] = have
				lab_m["specials"] = sp
				# garden poisons + pays gold, garage paints + aura, kitchen burns + stuns, pool hastes; all slow.
				ok = ok and "garden" in sp.dot and "garden" in sp.gold and "garage" in sp.amp and "garage" in sp.aura \
					and "kitchen" in sp.dot and "kitchen" in sp.stun and "pool" in sp.aura and sp.slow.size() == Races.N
				# Every damage type made its firing sound, and the hit specials theirs (ltw_sfx.gd).
				var sfx := {}
				for e in ["ltw_water", "ltw_impact", "ltw_fire", "ltw_zap", "ltw_toxic", "ltw_chain", "ltw_stun", "ltw_splash", "ltw_chill", "ltw_boing", "ltw_pop"]:
					sfx[e] = int(Audio.tally.get(e, 0))
				lab_m["sfx"] = sfx
				for e in ["ltw_water", "ltw_impact", "ltw_fire", "ltw_zap", "ltw_toxic", "ltw_pop"]:
					ok = ok and int(sfx[e]) > 0
				lab_m["ok"] = ok
				_lab_done = true
				lab_report()


## ltw_sfx: the sounds, counted on the host's client side (scripts/modes/ltw_sfx.gd): gadgets fire with a
## sound per damage type and land with their special, pests pop (a gold tick in your own yard), a leak
## sounds the alarm in your yard, a boss truck honks at the gate, payouts and research finish.
func _lab_sfx() -> void:
	var li := _lane_of_pid(1)
	if li < 0:
		return
	var L: Dictionary = lanes[li]
	match _lab_phase:
		0:
			if _ltw_t < 0.5:
				return
			_lab_phase = 1
			_clock = 560.0   # (the ice cream truck is unlocked)
			L.race = 2       # GARAGE: zaps chain, paint, a wrench that stuns...
			L.gold = 99999.0
			# Two rows of nail guns and jumper cables with a gap in the middle, two paint sprayers.
			for row in [8, 11]:
				for col in [1, 2, 3, 4, 6, 7, 8, 9]:
					build(li, row * COLS + col, kind_for(2, col % 2))
			build(li, 14 * COLS + 3, kind_for(2, 2))
			build(li, 14 * COLS + 7, kind_for(2, 2))
			for c in L.towers.keys():
				upgrade(li, c)
				upgrade(li, c)
			var k := kind_for(2, 2)
			lab_m["research"] = research(li, k)
			L.res_t[k] = 2.0
			L.gold = 0.0
			for m in 6:
				L.queue.append([C_GNOME, -1])
			L.queue.append([C_TRUCK, -1])
			_lab_x["t0"] = _ltw_t
		1:
			if _ltw_t - float(_lab_x.t0) > 4.0 and not _lab_x.has("paid"):
				_lab_x["paid"] = true
				_income_t = 0.01
			for id in creeps:   # the truck (slow) is put near the door once it has honked at the gate
				var d: Dictionary = creeps[id]
				if int(d.k) == C_TRUCK and not _lab_x.has("moved") and _ltw_t - float(_lab_x.get("seen", _ltw_t)) > 1.0:
					_lab_x["moved"] = true
					d.x = 0.0
					d.z = DOOR_Z - 2.0
				elif int(d.k) == C_TRUCK and not _lab_x.has("seen"):
					_lab_x["seen"] = _ltw_t
			if _ltw_t - float(_lab_x.t0) > 40.0 or (_ltw_t - float(_lab_x.t0) > 8.0 and creeps.is_empty() and L.queue.is_empty()):
				_lab_phase = 2
				var sfx := {}
				for e in ["ltw_water", "ltw_impact", "ltw_fire", "ltw_zap", "ltw_toxic", "ltw_hit", "ltw_chain", "ltw_stun", "ltw_splash", "ltw_chill", "ltw_boing", "splash",
						"ltw_pop", "ltw_gold", "ltw_leak", "truck_horn", "ltw_income", "ltw_research"]:
					sfx[e] = int(Audio.tally.get(e, 0))
				lab_m["sfx"] = sfx
				lab_m["lives"] = int(L.lives)
				var fired: int = sfx.ltw_water + sfx.ltw_impact + sfx.ltw_fire + sfx.ltw_zap + sfx.ltw_toxic
				lab_m["ok"] = lab_m.research == "" and fired >= 3 and sfx.ltw_zap >= 1 and sfx.ltw_pop >= 1 and sfx.ltw_gold >= 1 \
					and sfx.ltw_leak >= 1 and sfx.truck_horn >= 1 and sfx.ltw_income >= 1 and sfx.ltw_research >= 1
				_lab_done = true
				lab_report()


## The race pick: the clock waits; the card picks on keys and on a controller; bots pick by themselves;
## RANDOM stays hidden until the pick ends; the pick ends as soon as every human locked in; then the
## command card holds the picked race's gadgets and builds them.
func _lab_race_pick(host) -> void:
	var li := _lane_of_pid(1)
	var x: Dictionary = _lab_x
	match _lab_phase:
		0:
			if _ltw_t > 0.6 and li >= 0 and _rcard != null and _cpick >= 0:
				lab_m["picking"] = _picking
				lab_m["card_up"] = _rcard.visible
				_rcard.lab_key(KEY_D)
				_rcard.lab_key(KEY_D)
				lab_m["key_focus"] = _rcard.focus()
				_rcard.lab_pad(JOY_BUTTON_DPAD_RIGHT)
				_rcard.lab_pad(JOY_BUTTON_DPAD_RIGHT)
				_rcard.lab_pad(JOY_BUTTON_DPAD_LEFT)
				lab_m["pad_focus"] = _rcard.focus()
				# A pretend second human (yard 1) picks RANDOM: it shows as RANDOM while the pick runs.
				var L1: Dictionary = lanes[(li + 1) % n_lanes]
				L1.bot = false
				L1.pid = 999
				lab_m["random"] = _srv_pick(999, Races.RANDOM)
				lab_m["random_hidden"] = _race_shown(L1) == Races.RANDOM and int(L1.race) >= 0
				x["t"] = _ltw_t
				_lab_phase = 1
		1:
			if _ltw_t - float(x.t) > 5.0:   # (bots pick 1-4 s in)
				lab_m["clock_waits"] = _clock == 0.0
				var bots_in := true
				for L in lanes:
					if L.bot:
						bots_in = bots_in and int(L.race) >= 0
				lab_m["bots_picked"] = bots_in
				lab_m["still_picking"] = _picking
				_rcard.lab_pad(JOY_BUTTON_A)   # lock in: the pad's A
				x["t"] = _ltw_t
				_lab_phase = 2
		2:
			if _ltw_t - float(x.t) > 1.0:
				var L: Dictionary = lanes[li]
				lab_m["host_race"] = int(L.race)
				lab_m["again"] = _srv_pick(1, 0)
				lab_m["pick_over"] = not _picking
				lab_m["random_revealed"] = _race_shown(lanes[(li + 1) % n_lanes]) < Races.RANDOM
				x["t"] = _ltw_t
				_lab_phase = 3
		3:
			if _ltw_t - float(x.t) > 1.0:
				lab_m["card_gone"] = not _rcard.visible
				lab_m["clock_runs"] = _clock > 0.5
				var items: Array = []
				items.resize(12)
				_card_build(items, 999)
				lab_m["card0"] = str(items[0].name)
				lanes[li].gold = 500.0
				lab_m["build"] = _srv_req(1, LtwHud.A_BUILD + 1, 9 * COLS + 4)
				lab_m["built_kind"] = int(lanes[li].kinds[9 * COLS + 4])
				lab_m["other_race"] = build(li, 9 * COLS + 6, T_SPRINKLER)
				var want := 3   # (two D presses, pad right, right, left: the 4th card)
				lab_m["ok"] = lab_m.picking and lab_m.key_focus == 2 and lab_m.pad_focus == want and lab_m.random == "" and lab_m.random_hidden \
					and lab_m.clock_waits and lab_m.bots_picked and lab_m.host_race == want and lab_m.pick_over \
					and lab_m.random_revealed and lab_m.again != "" and lab_m.card_gone and lab_m.clock_runs and lab_m.card0 == TOWERS[kind_for(want, 0)].name \
					and lab_m.build == "" and lab_m.built_kind == kind_for(want, 0) and lab_m.other_race != ""
				_lab_done = true
				lab_report()
	if _ltw_t > 60.0 and not _lab_done:
		lab_m["ok"] = false
		_lab_done = true
		lab_report()
