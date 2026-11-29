extends "res://scripts/modes/mode.gd"
## LINE TOWER WARS (free-for-all, 12-20 min). Inspired by the classic "line tower wars" custom maps.
##
## Every player owns one BACKYARD: a long lawn grid. Yard pests (garden gnomes, raccoons, robo mowers, delivery
## drones, flamingo flocks, the ice cream truck) come in through the GATE at the far end and walk to the BACK DOOR
## of your house. Each one that gets in costs you lives. Build yard gadgets on the grid to make a MAZE (they block
## the lawn, but you can never close the path completely) and to knock the pests out.
## SEND pests into the NEXT player's yard from the SEND BOARD on your driveway: it costs gold now and raises your
## INCOME for the rest of the match (paid every 10 s). Last yard standing wins. Bots fill empty yards.
##
## Controls: stand on a lawn tile, {use} opens a small build menu (W/S or the stick to choose, {use}/{jump} OK,
## {slap} close). On a gadget the same menu upgrades or sells it. On the driveway, {use} on a SEND pad sends.
##
## Network: pests are NOT entities. The server simulates them as plain data and sends one packed byte array
## (10 bytes per pest + 4 per shot) ten times a second; every peer draws them itself. Gadgets are a per-yard byte
## grid sent reliably only when it changes. So a dozen yards with 40+ pests each stays cheap.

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
const SEND_Z := [-8.5, -5.2, -1.9, 1.4, 4.7, 8.0]
const PAD_R := 0.85
const MAX_LANES := 12
const MIN_LANES := 4
const START_GOLD := 60.0
const BASE_INCOME := 10.0
const INCOME_T := 12.0
const START_LIVES := 20
const MATCH_TIME := 1200.0
const RUSH_LEFT := 420.0                    # "rush hour" for the last 7 minutes (from 13:00)
const RUSH_T := 20.0
const SPAWN_GAP := 0.4
const MAX_IN_LANE := 70
const SELL_BACK := 0.75
const NET_T := 0.1
const BOLD_T := 300.0                       # +100% pest HP every 5 minutes
const MAX_QUEUE := 40                       # a jammed gate refuses more sends

## Gadgets (tower kinds 1..5). cost[i] = price of level i+1.
const TOWERS := [
	{},
	{"name": "SPRINKLER", "tip": "cheap: build your maze with these", "cost": [10, 20, 40], "dmg": [8.0, 18.0, 40.0], "cd": [0.7, 0.7, 0.7], "rng": [3.2, 3.5, 3.9], "dt": "water", "air": false},
	{"name": "BALL LAUNCHER", "tip": "long range, the only thing that hits DRONES", "cost": [35, 60, 110], "dmg": [26.0, 58.0, 125.0], "cd": [1.1, 1.1, 1.0], "rng": [6.0, 6.6, 7.2], "dt": "impact", "air": true},
	{"name": "BBQ GRILL", "tip": "splash fire, roasts raccoons", "cost": [45, 80, 140], "dmg": [15.0, 32.0, 70.0], "cd": [1.4, 1.4, 1.3], "rng": [3.4, 3.7, 4.0], "dt": "fire", "air": false, "splash": 1.6},
	{"name": "KIDDIE POOL", "tip": "slows every pest nearby", "cost": [30, 50, 90], "dmg": [3.0, 7.0, 14.0], "cd": [0.25, 0.25, 0.25], "rng": [2.6, 3.0, 3.4], "dt": "water", "air": false, "slow": [0.35, 0.5, 0.6]},
	{"name": "TRAMPOLINE", "tip": "bounces a pest back up the path", "cost": [40, 70, 120], "dmg": [8.0, 18.0, 36.0], "cd": [4.0, 3.2, 2.5], "rng": [2.4, 2.7, 3.0], "dt": "impact", "air": false, "back": [2, 3, 4]},
]
const T_SPRINKLER := 1
const T_LAUNCHER := 2
const T_BBQ := 3
const T_POOL := 4
const T_TRAMP := 5

## Pests you send (kinds 0..5). inc = income per payout added for the rest of the match.
const CREEPS := [
	{"name": "GARDEN GNOME", "cost": 6, "inc": 1, "hp": 45.0, "spd": 1.5, "arm": "ceramic", "lives": 1, "bounty": 1, "unlock": 0.0, "n": 1, "tip": "slow, ceramic"},
	{"name": "RACCOON", "cost": 12, "inc": 2, "hp": 60.0, "spd": 2.6, "arm": "fur", "lives": 1, "bounty": 2, "unlock": 45.0, "n": 1, "tip": "fast, furry"},
	{"name": "ROBO MOWER", "cost": 25, "inc": 3, "hp": 260.0, "spd": 1.0, "arm": "metal", "lives": 2, "bounty": 4, "unlock": 150.0, "n": 1, "tip": "tank, metal"},
	{"name": "DELIVERY DRONE", "cost": 30, "inc": 3, "hp": 100.0, "spd": 1.8, "arm": "metal", "lives": 1, "bounty": 5, "unlock": 240.0, "n": 1, "fly": true, "tip": "FLIES over the maze"},
	{"name": "FLAMINGO FLOCK", "cost": 45, "inc": 4, "hp": 40.0, "spd": 2.1, "arm": "plain", "lives": 1, "bounty": 1, "unlock": 330.0, "n": 5, "tip": "5 plastic flamingos"},
	{"name": "ICE CREAM TRUCK", "cost": 200, "inc": 12, "hp": 2200.0, "spd": 0.75, "arm": "metal", "lives": 5, "bounty": 20, "unlock": 540.0, "n": 1, "boss": true, "tip": "BOSS: 5 lives, won't bounce"},
]
const C_GNOME := 0
const C_RACCOON := 1
const C_MOWER := 2
const C_DRONE := 3
const C_FLAMINGO := 4
const C_TRUCK := 5
## Damage type vs armor.
const MULT := {
	"water": {"plain": 1.0, "ceramic": 0.8, "fur": 1.0, "metal": 1.4},
	"impact": {"plain": 1.0, "ceramic": 1.5, "fur": 0.8, "metal": 0.7},
	"fire": {"plain": 1.2, "ceramic": 0.7, "fur": 1.6, "metal": 0.6},
}
const LANE_COLORS := [Color(0.95, 0.3, 0.25), Color(0.25, 0.55, 1.0), Color(0.3, 0.85, 0.35), Color(1.0, 0.8, 0.2),
	Color(0.75, 0.4, 0.95), Color(1.0, 0.55, 0.15), Color(0.2, 0.85, 0.85), Color(1.0, 0.45, 0.7),
	Color(0.6, 0.6, 0.6), Color(0.55, 0.35, 0.2), Color(0.7, 0.95, 0.4), Color(0.3, 0.3, 0.75)]
const BOT_NAMES := ["Doris", "Hank", "Marge", "Earl", "Bev", "Walt", "Phyllis", "Del", "Gladys", "Lou", "Norma", "Gus"]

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
var _prev_b := {}
var _prev_ry := {}
var _raw := {}
var menus := {}              # server: pid -> {type, lane, cell, cur, opts}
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

# labs
var _autopilot := false
var _quiet := false
var _instant := false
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
	time_left = MATCH_TIME
	kill_y = -8.0
	cam_dist = 16.0   # pulled back: you need to see your whole maze
	cam_pitch = -55.0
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
	if Build.model(self, Build.HOUSES[i % Build.HOUSES.size()], Vector3(cx, 0, hz), Vector3(9.5, 0, 5.5), 180.0) == null and not Net.dedicated:
		Build.box(self, Vector3(9.5, 3.5, 5.0), Vector3(cx, 1.75, hz), WALL, Vector3.ZERO, false)
	Build.collider(self, Vector3(9.5, 4.0, 5.0), Vector3(cx, 2.0, hz))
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
	# Send board pads on the driveway.
	for k in CREEPS.size():
		var pz: float = SEND_Z[k]
		var cd: Dictionary = CREEPS[k]
		var pc := Color(1.0, 0.6, 0.2).lerp(Color(1, 0.3, 0.5), k / 5.0)
		Build.cyl(self, PAD_R, 0.06, Vector3(cx + DRIVE_X, 0.04, pz), pc, Vector3.ZERO, false)
		Build.label(self, "%s\n$%d  +%d income" % [cd.name, cd.cost, cd.inc], Vector3(cx + DRIVE_X, 1.45, pz), 30, pc.lightened(0.3))
	if not Net.dedicated:
		var signs := {}
		# Owner sign: up over the house, constant small on-screen size, so it never covers your own yard.
		signs["owner"] = Build.label(self, "", Vector3(cx, 9.5, HALF_L + 9.0), 80, col.lightened(0.25))
		(signs["owner"] as Label3D).fixed_size = true
		(signs["owner"] as Label3D).pixel_size = 0.0006
		signs["gate"] = Build.label(self, "", Vector3(cx, 3.3, GATE_Z - 0.6), 46, Color(1, 0.85, 0.6))
		signs["send"] = Build.label(self, "", Vector3(cx + DRIVE_X, 2.6, -11.6), 40, Color(1, 0.75, 0.4))
		_signs.append(signs)


func spawn_point(pid: int, idx: int) -> Vector3:
	var li := _lane_of_pid(pid)
	if li < 0 or n_lanes <= 0:
		return Vector3((idx % 6) * 1.5 - 3.75, 1.2, -HALF_L - 5.5)
	return _w(li, Vector2(-2.0 + (idx % 3) * 1.6, HALF_L + 1.4), 1.2)


# ------------------------------------------------------------------ setup (server)

func server_start() -> void:
	var humans := Net.players.size()
	var n := MIN_LANES
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--lanes="):
			n = int(a.substr(8))
	match Net.lab:
		"ltw_load":
			n = 12
		"ltw_net":
			n = 8
		"ltw_path", "ltw_kill", "ltw_send", "ltw_menu", "ltw_bots", "ltw_walk", "ltw_keys":
			n = 4
	n = clampi(maxi(n, humans), 2, MAX_LANES)
	_setup_lanes(n)
	for pid in Net.audience():   # (spectators too)
		if pid != 1 and multiplayer.get_peers().has(pid):
			rpc_id(pid, "_c_setup", n)
			_synced[pid] = true   # (anyone not connected yet gets it from _sync_tick)
	_synced[1] = true
	for i in n:
		lanes.append(_new_lane(i))
	_lab_setup()
	if OS.get_cmdline_user_args().has("--ltw-demo"):
		_demo()


## --ltw-demo (screenshots, the vote card): 4 minutes in, half-built mazes, pests on the way.
func _demo() -> void:
	_clock = 250.0
	time_left = MATCH_TIME - _clock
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
		L.gold = 120.0
		for k in [C_GNOME, C_GNOME, C_RACCOON, C_GNOME, C_MOWER, C_RACCOON, C_DRONE, C_GNOME, C_MOWER, C_RACCOON]:
			lanes[L.i].queue.append([k, (L.i + n_lanes - 1) % n_lanes])
		L.inc = 20.0 + L.i * 6.0


func _new_lane(i: int) -> Dictionary:
	var kinds := PackedByteArray()
	kinds.resize(COLS * ROWS)
	var dist := compute_dist(kinds)
	return {"i": i, "pid": -(i + 1), "bot": true, "name": "Bot " + BOT_NAMES[i % BOT_NAMES.size()], "gold": START_GOLD, "inc": 0.0,
		"lives": START_LIVES, "alive": true, "kinds": kinds, "lvls": kinds.duplicate(), "towers": {}, "dist": dist,
		"nxt": compute_next(kinds, dist), "queue": [], "q_t": 0.0, "threat": 0.0, "worth": 0.0, "lost_at": -100.0,
		"brain": {}, "body": false, "count": 0}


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
		for L in lanes:
			if L.bot and L.alive:
				_take_lane(L, pid)
				li = L.i
				break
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
			menus.erase(L.pid)
			if L.alive:
				game.announce("%s left: %s takes over the yard" % [was, L.name])
		if L.bot and L.alive and not game.players_by_peer.has(L.pid):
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
			rpc_id(pid, "_c_grid", L.i, L.kinds, L.lvls)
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
	var cost: int = TOWERS[kind].cost[0]
	if L.gold < cost:
		return "not enough gold ($%d)" % cost
	var why := build_problem(i, c)
	if why != "":
		return why
	L.gold -= cost
	L.kinds[c] = kind
	L.lvls[c] = 1
	L.towers[c] = {"k": kind, "l": 1, "cd": 0.3, "spent": cost}
	L.worth += cost
	_grid_changed(i)
	game.fx("poof", _w(i, cell_center(c), 0.4), 0.6)
	return ""


func upgrade(i: int, c: int) -> String:
	var L: Dictionary = lanes[i]
	if not L.towers.has(c):
		return "nothing here"
	var tw: Dictionary = L.towers[c]
	if tw.l >= 3:
		return "already maxed"
	var cost: int = TOWERS[tw.k].cost[tw.l]
	if L.gold < cost:
		return "not enough gold ($%d)" % cost
	L.gold -= cost
	tw.l += 1
	tw.spent += cost
	L.worth += cost
	L.lvls[c] = tw.l
	_grid_changed(i, false)
	game.fx("poof", _w(i, cell_center(c), 0.8), 0.9)
	return ""


func sell(i: int, c: int) -> void:
	var L: Dictionary = lanes[i]
	if not L.towers.has(c):
		return
	var tw: Dictionary = L.towers[c]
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
	_c_grid(i, L.kinds, L.lvls)
	_nb([i, L.kinds, L.lvls])
	for pid in _synced:
		if pid != 1 and multiplayer.get_peers().has(pid):
			rpc_id(pid, "_c_grid", i, L.kinds, L.lvls)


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
	if L.gold < cd.cost:
		return "not enough gold ($%d)" % cd.cost
	var t := target_of(i)
	if t < 0:
		return "nobody left to send to"
	if lanes[t].queue.size() >= MAX_QUEUE:
		return "%s's gate is jammed, wait a moment" % lanes[t].name
	L.gold -= cd.cost
	L.inc += cd.inc
	sent_gold[L.pid] = sent_gold.get(L.pid, 0) + cd.cost
	lanes[t].threat += cd.cost
	for n in int(cd.n):
		lanes[t].queue.append([k, i])
	return ""


## Pests get bolder as the match goes on: more HP for the same price (so late sends hurt and matches end).
func boldness() -> float:
	return 1.0 + _clock / BOLD_T


func _spawn_creep(i: int, k: int, from: int) -> void:
	var cd: Dictionary = CREEPS[k]
	var hp: float = cd.hp * boldness()
	var id := _next_cid
	_next_cid = (_next_cid % 65000) + 1
	creeps[id] = {"id": id, "lane": i, "k": k, "x": randf_range(-0.5, 0.5), "z": GATE_Z, "hp": hp, "max": hp,
		"slow": 0.0, "slow_t": 0.0, "from": from, "hop": 0.0}
	lanes[i].count += 1


func _queue_tick(dt: float) -> void:
	for L in lanes:
		if not L.alive:
			L.queue.clear()
			continue
		L.q_t -= dt
		if L.q_t > 0.0 or L.queue.is_empty() or L.count >= MAX_IN_LANE:
			continue
		var e: Array = L.queue.pop_front()
		_spawn_creep(L.i, e[0], e[1])
		L.q_t = SPAWN_GAP * (0.5 if e[0] == C_FLAMINGO else 1.0)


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
		var sp: int = lanes[d.from].pid
		leaks_caused[sp] = leaks_caused.get(sp, 0) + n
	game.fx("poof", _w(d.lane, Vector2(0, DOOR_Z), 1.0), 0.8)
	if cd.get("boss", false):
		game.announce("The ICE CREAM TRUCK got into %s's house! (-%d lives)" % [L.name, n])
	if L.lives <= 0:
		_knock_out(L)


func _knock_out(L: Dictionary) -> void:
	L.alive = false
	_out_order.append(L.i)
	for id in creeps.keys():
		if creeps[id].lane == L.i:
			creeps.erase(id)
	L.count = 0
	L.queue.clear()
	menus.erase(L.pid)
	var left := _alive_lanes()
	game.announce("%s's yard is OVERRUN! %d yard%s left" % [L.name, left.size(), "" if left.size() == 1 else "s"], true)
	game.fx("boom", _w(L.i, Vector2(0, DOOR_Z), 1.5), 1.5)


func _alive_lanes() -> Array:
	var out: Array = []
	for L in lanes:
		if L.alive:
			out.append(L.i)
	return out


func _hurt(id: int, dmg: float, by_lane: int) -> void:
	var d: Dictionary = creeps[id]
	d.hp -= dmg
	if d.hp <= 0.0:
		creeps.erase(id)
		var L: Dictionary = lanes[by_lane]
		L.count -= 1
		L.gold += CREEPS[d.k].bounty
		kills[L.pid] = kills.get(L.pid, 0) + 1


func _shot(i: int, c: int, id: int) -> void:
	if _nshots >= 120:
		return
	var o := _shots.size()
	_shots.resize(o + 4)
	_shots.encode_u8(o, i)
	_shots.encode_u8(o + 1, c)
	_shots.encode_u16(o + 2, id)
	_nshots += 1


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
		for c in L.towers:
			var tw: Dictionary = L.towers[c]
			tw.cd -= dt
			if tw.cd > 0.0 or list.is_empty():
				continue
			var T: Dictionary = TOWERS[tw.k]
			var lv: int = tw.l - 1
			var at := cell_center(c)
			var rng: float = T.rng[lv]
			var r2 := rng * rng
			if tw.k == T_POOL:
				tw.cd = T.cd[lv]
				for d in list:
					if creeps.has(d.id) and not CREEPS[d.k].get("fly", false) and at.distance_squared_to(Vector2(d.x, d.z)) < r2:
						d.slow = maxf(d.slow if d.slow_t > 0.0 else 0.0, T.slow[lv])
						d.slow_t = 0.4
						_hurt(d.id, T.dmg[lv] * T.cd[lv] * MULT.water[CREEPS[d.k].arm], L.i)
				continue
			# Everything else: the pest in range closest to the door.
			var best = null
			var bp := INF
			for d in list:
				if not creeps.has(d.id):
					continue
				var cd: Dictionary = CREEPS[d.k]
				if cd.get("fly", false) and not T.air:
					continue
				if tw.k == T_TRAMP and (cd.get("boss", false) or d.hop > 0.0):
					continue
				if at.distance_squared_to(Vector2(d.x, d.z)) > r2:
					continue
				var pr := _progress(d, L)
				if pr < bp:
					bp = pr
					best = d
			if best == null:
				tw.cd = 0.1
				continue
			tw.cd = T.cd[lv]
			_shot(L.i, c, best.id)
			var dmg: float = T.dmg[lv] * MULT[T.dt][CREEPS[best.k].arm]
			if tw.k == T_BBQ:
				var bpos := Vector2(best.x, best.z)
				for d in list:
					if creeps.has(d.id) and not CREEPS[d.k].get("fly", false) and bpos.distance_to(Vector2(d.x, d.z)) < T.splash:
						_hurt(d.id, T.dmg[lv] * MULT.fire[CREEPS[d.k].arm], L.i)
			elif tw.k == T_TRAMP:
				_bounce(best, L, int(T.back[lv]))
				_hurt(best.id, dmg, L.i)
			else:
				_hurt(best.id, dmg, L.i)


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


# ------------------------------------------------------------------ economy + rush hour

func _income_tick(dt: float) -> void:
	_income_t -= dt
	if _income_t > 0.0:
		return
	_income_t = INCOME_T
	for L in lanes:
		if L.alive:
			L.gold += BASE_INCOME + L.inc


func _rush_tick(dt: float) -> void:
	if time_left > RUSH_LEFT:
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
		for k in 2 + _rush_n:
			L.queue.append([C_MOWER, -1])
		for k in _rush_n / 2:
			L.queue.append([C_TRUCK, -1])
		if _rush_n >= 3:
			for k in _rush_n:
				L.queue.append([C_DRONE, -1])
	_rush_n += 1


# ------------------------------------------------------------------ input: use, menus (server)

func _input_of(pid: int) -> Dictionary:
	var inp: Dictionary = game.inputs.get(pid, {})
	if inp.has("_z"):
		return _raw.get(pid, {})
	return inp


func _interact_tick() -> void:
	for p in players():
		var pid: int = p.peer_id
		if pid < 0:
			continue
		var inp := _input_of(pid)
		var b: int = inp.get("b", 0)
		var pressed := b & ~int(_prev_b.get(pid, 0))
		_prev_b[pid] = b
		var r: Vector2 = inp.get("r", inp.get("m", Vector2.ZERO))
		var pry: float = _prev_ry.get(pid, 0.0)
		_prev_ry[pid] = r.y
		if menus.has(pid):
			var mn: Dictionary = menus[pid]
			var nopt: int = mn.opts.size()
			if r.y < -0.5 and pry >= -0.5:
				mn.cur = (mn.cur + nopt - 1) % nopt
				_menu_changed(pid)
			elif r.y > 0.5 and pry <= 0.5:
				mn.cur = (mn.cur + 1) % nopt
				_menu_changed(pid)
			if pressed & (8 | 1):
				_menu_pick(p, mn)
			elif pressed & 4:
				_close_menu(pid)
			if menus.has(pid):
				# Frozen while choosing: the player stands still.
				_raw[pid] = inp
				game.inputs[pid] = {"m": Vector2.ZERO, "r": Vector2.ZERO, "a": inp.get("a", Vector3.FORWARD), "b": 0, "_z": true}
			elif game.inputs.get(pid, {}).has("_z"):
				game.inputs[pid] = inp
			continue
		if game.inputs.get(pid, {}).has("_z"):
			game.inputs[pid] = inp
		if (pressed & 8) and p.knocked <= 0.0 and p.grab_target == null:
			_use(p)


func _use(p) -> void:
	var pid: int = p.peer_id
	var li := _lane_of_pid(pid)
	if li < 0 or not lanes[li].alive:
		return
	var here := lane_of_pos(p.global_position)
	if here != li or p.global_position.y > 2.5:
		return
	var lp := local_of(li, p.global_position)
	for k in CREEPS.size():
		if lp.distance_to(Vector2(DRIVE_X, SEND_Z[k])) < PAD_R + 0.15:
			var why := send(li, k)
			if why != "":
				_tell(pid, why)
			else:
				game.fx("poof", p.global_position + Vector3.UP, 0.5)
			return
	if _use_cursor(p, li, lp):
		return
	var c := cell_at(lp.x, lp.y)
	if c >= 0:
		_open_menu(pid, li, c)


func _open_menu(pid: int, li: int, c: int) -> void:
	var L: Dictionary = lanes[li]
	var mn := {"lane": li, "cell": c, "cur": 0, "opts": []}
	if L.towers.has(c):
		mn.type = "tower"
		mn.cur = 0
	else:
		mn.type = "build"
		mn.cur = clampi(int(L.get("last_kind", 1)) - 1, 0, 4)
	menus[pid] = mn
	_menu_opts(mn)
	_menu_changed(pid)


## Options: [text, enabled]. Rebuilt every time the menu changes (gold moves).
func _menu_opts(mn: Dictionary) -> void:
	var L: Dictionary = lanes[mn.lane]
	var o: Array = []
	if mn.type == "build":
		var why := build_problem(mn.lane, mn.cell)
		for k in range(1, TOWERS.size()):
			var T: Dictionary = TOWERS[k]
			var ok: bool = why == "" and L.gold >= T.cost[0]
			o.append(["%s  $%d   %s" % [T.name, T.cost[0], T.tip], ok, k])
		if why != "":
			o.append(["(can't build here: %s)" % why, false, -1])
		o.append(["Cancel", true, 0])
	else:
		var tw: Dictionary = L.towers[mn.cell]
		var T: Dictionary = TOWERS[tw.k]
		if tw.l < 3:
			var cost: int = T.cost[tw.l]
			var extra := "slow %d%% -> %d%%" % [int(T.slow[tw.l - 1] * 100), int(T.slow[tw.l] * 100)] if tw.k == T_POOL else "damage %d -> %d" % [int(T.dmg[tw.l - 1]), int(T.dmg[tw.l])]
			o.append(["UPGRADE %s to level %d  $%d   (%s, range %.1f)" % [T.name, tw.l + 1, cost, extra, T.rng[tw.l]], L.gold >= cost, 10])
		else:
			o.append(["%s is MAXED (level 3)" % T.name, false, 10])
		o.append(["SELL it  +$%d" % int(floorf(tw.spent * SELL_BACK)), true, 11])
		o.append(["Cancel", true, 0])
	mn.opts = o
	mn.cur = clampi(mn.cur, 0, o.size() - 1)


func _menu_pick(p, mn: Dictionary) -> void:
	var pid: int = p.peer_id
	_menu_opts(mn)
	var opt: Array = mn.opts[mn.cur]
	var act: int = opt[2]
	if act == 0 or act == -1:
		_close_menu(pid)
		return
	var L: Dictionary = lanes[mn.lane]
	var why := ""
	if act >= 1 and act <= 5:
		why = build(mn.lane, mn.cell, act, pid)
		if why == "":
			L.last_kind = act
	elif act == 10:
		why = upgrade(mn.lane, mn.cell)
	elif act == 11:
		sell(mn.lane, mn.cell)
	if why != "":
		_tell(pid, why)
		_menu_opts(mn)
		_menu_changed(pid)
		return
	_close_menu(pid)


func _close_menu(pid: int) -> void:
	menus.erase(pid)
	_menu_changed(pid)


func _menu_changed(pid: int) -> void:
	var d := {}
	if menus.has(pid):
		var mn: Dictionary = menus[pid]
		var texts: Array = []
		var oks: Array = []
		for o in mn.opts:
			texts.append(o[0])
			oks.append(o[1])
		d = {"type": mn.type, "cur": mn.cur, "t": texts, "ok": oks, "lane": mn.lane, "cell": mn.cell}
	if pid == 1:
		_c_menu(d)
	elif pid > 0 and multiplayer.get_peers().has(pid):
		rpc_id(pid, "_c_menu", d)


func _tell(pid: int, text: String) -> void:
	if pid == 1:
		_c_tell(text)
	elif pid > 0 and multiplayer.get_peers().has(pid):
		rpc_id(pid, "_c_tell", text)


# ------------------------------------------------------------------ bots
## Bots walk to the tile (or the send pad) and then act. They follow a serpentine maze plan, keep their
## gadget value in line with what has been sent at them, and spend the rest on sends.

func _bot_plan(i: int) -> Array:
	var flip := randf() < 0.5
	var rows := [8, 5, 11, 2, 14]
	var specials := {2: T_BBQ, 5: T_LAUNCHER, 8: T_POOL, 11: T_LAUNCHER, 14: T_TRAMP}
	var plan: Array = []
	var later: Array = []
	for j in rows.size():
		var r: int = rows[j]
		var gap := 0 if ((r / 3) % 2 == 0) != flip else COLS - 1
		for col in COLS:
			if col == gap:
				continue
			var c: int = r * COLS + col
			if col == 5:
				later.append([c, specials[r]])
			else:
				plan.append([c, T_SPRINKLER])
		if j >= 1 and not later.is_empty():
			plan.append(later.pop_front())
	plan.append_array(later)
	# Extra launchers and grills in the corridors near the door, last.
	plan.append([12 * COLS + 2, T_LAUNCHER])
	plan.append([12 * COLS + 8, T_BBQ])
	plan.append([6 * COLS + 2, T_LAUNCHER])
	plan.append([3 * COLS + 8, T_BBQ])
	return plan


func _bots_tick(dt: float) -> void:
	for L in lanes:
		if L.alive and (L.bot or (_autopilot and L.pid == 1) or Net.is_bot(L.pid)):   # (--bot clients too)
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
		if e[0] == C_DRONE:
			drones += 1
	for id in creeps:
		if creeps[id].lane == L.i and creeps[id].k == C_DRONE:
			drones += 1
	var launchers := 0
	for c in L.towers:
		if L.towers[c].k == T_LAUNCHER:
			launchers += L.towers[c].l
	if (drones > 0 or _clock > 300.0) and launchers < 2 + int(_clock / 200.0):
		var a := _bot_launcher(L)
		if not a.is_empty():
			return a
	if L.worth < want_def or danger and L.gold > 80:
		var d := _bot_defend(L)
		# Nothing left to buy (maze full and maxed) or saving up: send instead once there's plenty.
		if not d.is_empty() or L.gold < 150.0:
			return d
	return _bot_send(L)


func _bot_launcher(L: Dictionary) -> Dictionary:
	var best := -1
	for c in L.towers:
		var tw: Dictionary = L.towers[c]
		if tw.k == T_LAUNCHER and tw.l < 3 and (best < 0 or tw.l < L.towers[best].l):
			best = c
	if best >= 0 and L.gold >= TOWERS[T_LAUNCHER].cost[L.towers[best].l]:
		return {"do": "up", "cell": best, "at": cell_center(best)}
	for e in L.brain.plan:
		if e[1] == T_LAUNCHER and L.kinds[e[0]] == 0 and build_problem(L.i, e[0]) == "":
			if L.gold >= TOWERS[T_LAUNCHER].cost[0]:
				return {"do": "build", "cell": e[0], "kind": T_LAUNCHER, "at": cell_center(e[0])}
			return {}
	return {}


func _bot_defend(L: Dictionary) -> Dictionary:
	var br: Dictionary = L.brain
	var plan: Array = br.plan
	var built: int = L.towers.size()
	# Mostly build the maze first; once it's long, alternate with upgrades.
	var prefer_up := built >= 26 and randf() < 0.5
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
		if tw.l >= 3:
			continue
		var cost: int = TOWERS[tw.k].cost[tw.l] - (5 if tw.k != T_SPRINKLER else 0)
		if cost < bc:
			bc = cost
			best = c
	if best >= 0 and L.gold >= TOWERS[L.towers[best].k].cost[L.towers[best].l]:
		return {"do": "up", "cell": best, "at": cell_center(best)}
	return {}


func _bot_send(L: Dictionary) -> Dictionary:
	var t := target_of(L.i)
	if t < 0:
		return {}
	var tl: Dictionary = lanes[t]
	var air := 0
	for c in tl.towers:
		if tl.towers[c].k == T_LAUNCHER:
			air += tl.towers[c].l
	var opts: Array = []
	var wsum := 0.0
	for k in CREEPS.size():
		if not unlocked(k) or L.gold < CREEPS[k].cost:
			continue
		var w: float = 1.0 + CREEPS[k].cost / 20.0
		if k == C_DRONE and air < 3:
			w *= 3.0
		if k == C_TRUCK:
			w *= 2.0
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
	return {"do": "send", "kind": k, "at": Vector2(DRIVE_X, SEND_Z[k])}


func _bot_do(L: Dictionary, a: Dictionary) -> void:
	match a.do:
		"build":
			build(L.i, a.cell, a.kind)
		"up":
			upgrade(L.i, a.cell)
		"send":
			# Standing at the pad: send a few while it's affordable (keeps a little for defence).
			var n := 0
			while n < 4 and L.gold - CREEPS[a.kind].cost >= 0.0:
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
	_interact_tick()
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
		_c_state(st)
		for pid in _synced:
			if pid != 1 and multiplayer.get_peers().has(pid):
				rpc_id(pid, "_c_state", st)
		for pid in menus:
			_menu_opts(menus[pid])
			_menu_changed(pid)
	_check_end()


func _sim(dt: float) -> void:
	if _winner >= 0:
		return
	_clock += dt
	time_left = maxf(0.0, time_left - dt)
	if not _quiet:
		_bots_tick(dt)
	_income_tick(dt)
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
		_winner = alive[0] if alive.size() == 1 else (_out_order[-1] if not _out_order.is_empty() else 0)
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
	if time_left <= 0.0:
		_winner = _best_of(alive)
		_over_why = "time's up: most lives left"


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


func _shared_state() -> Dictionary:
	var l: Array = []
	var inc: Array = []
	for L in lanes:
		var coming := [0, 0, 0, 0, 0, 0]
		for e in L.queue:
			coming[e[0]] += 1
		inc.append(coming)
		l.append([L.pid, L.name, L.lives, L.alive, int(L.gold), int(BASE_INCOME + L.inc), target_of(L.i), int(path_len(L.dist) * 10.0)])
	for id in creeps:
		var d: Dictionary = creeps[id]
		inc[d.lane][d.k] += 1
	return {"l": l, "c": inc, "it": ceili(_income_t), "el": int(_clock), "rush": time_left <= RUSH_LEFT}


# ------------------------------------------------------------------ HUD + prompts

func hud() -> Dictionary:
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
	if time_left <= RUSH_LEFT:
		lines.append("RUSH HOUR: free pests for everyone every %d s" % int(RUSH_T))
	return {"title": title, "timer": time_left, "lines": lines, "center": ""}


func prompt_for(p) -> String:
	if _cl.is_empty():
		return ""
	if not _menu.is_empty():
		return "={choose}: choose    {use} / {jump}: OK    {slap}: close"
	var li := _lane_of_pid(p.peer_id)
	if li < 0:
		return "You're watching. Next round you get a yard!"
	var me: Array = _cl[li]
	if not me[3]:
		return "Your yard is overrun. Watch the others (or slap them)."
	var here := lane_of_pos(p.global_position)
	if here != li:
		return ""
	var lp := local_of(li, p.global_position)
	var tgt: int = me[6]
	for k in CREEPS.size():
		if lp.distance_to(Vector2(DRIVE_X, SEND_Z[k])) < PAD_R + 0.15:
			var cd: Dictionary = CREEPS[k]
			if _cel < int(cd.unlock):
				return "%s unlocks at %d:%02d" % [cd.name, int(cd.unlock) / 60, int(cd.unlock) % 60]
			var who: String = _cl[tgt][1] if tgt >= 0 else "nobody"
			return "{use} SEND %s%s to %s: $%d, +%d income forever (%s)   you have $%d" % ["5 " if cd.n > 1 else "", cd.name, who, cd.cost, cd.inc, cd.tip, me[4]]
	var c := cell_at(lp.x, lp.y)
	if c >= 0:
		var kinds: PackedByteArray = _vis_kinds[li]
		if kinds[c] != 0:
			var T: Dictionary = TOWERS[kinds[c]]
			return "{use} upgrade / sell this %s (level %d)   $%d" % [T.name, _vis_lvls[li][c], me[4]]
		if c == ENTRY or c == EXIT:
			return "The pests' gate path: keep it clear"
		if _would_block(li, c):
			return "Can't build here: it would BLOCK the path"
		return "{use} build a gadget here   $%d" % me[4]
	if lp.x > HALF_W:
		return "SEND BOARD: stand on a pad and press {use} to send pests to %s" % (_cl[tgt][1] if tgt >= 0 else "nobody")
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
		place.append("%d. %s  (%s, income %d)" % [j + 1, L.name, ("%d lives" % L.lives) if L.alive else "overrun", int(BASE_INCOME + L.inc)])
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
var _menu := {}
var _vis_kinds: Array = []
var _vis_lvls: Array = []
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
var _ui: CanvasLayer = null      # holds the {use} build menu (the rest is the shared LTW HUD)
var _menu_box: VBoxContainer = null
var _my_lives := -1
static var _meshes := {}


@rpc("authority", "call_remote", "reliable")
func _c_grid(i: int, kinds: PackedByteArray, lvls: PackedByteArray) -> void:
	if i >= _vis_kinds.size():
		return
	var path_changed: bool = kinds != _vis_kinds[i]
	_vis_kinds[i] = kinds.duplicate()
	_vis_lvls[i] = lvls.duplicate()
	if path_changed:
		_vis_nxt[i] = compute_next(_vis_kinds[i], compute_dist(_vis_kinds[i]))
	if Net.dedicated:
		return
	_redraw_towers(i)
	if path_changed:
		_redraw_path(i)


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_state(d: Dictionary) -> void:
	_cl = d.l
	_cc = d.c
	_cit = d.it
	_cel = d.el
	_crush = d.rush
	if Net.dedicated:
		return
	if OS.has_environment("LTW_DEBUG") and not game.is_server and _cel % 5 == 0:
		var nt := 0
		for g in _vis_kinds:
			for x in g:
				nt += 1 if x != 0 else 0
		print("LTWC t=%d lanes=%d gadgets=%d pest_visuals=%d menu=%s me=%d" % [_cel, n_lanes, nt, _cv.size(), not _menu.is_empty(), _lane_of_pid(multiplayer.get_unique_id())])
	for i in mini(_signs.size(), _cl.size()):
		var s: Dictionary = _signs[i]
		var me: Array = _cl[i]
		var from := -1
		for j in _cl.size():
			if int(_cl[j][6]) == i and _cl[j][3]:
				from = j
		(s.owner as Label3D).text = "%s'S YARD\n%s" % [str(me[1]).to_upper(), ("%d lives   income %d" % [me[2], me[5]]) if me[3] else "OVERRUN"]
		(s.owner as Label3D).visible = i != _lane_of_pid(multiplayer.get_unique_id())   # your own: the HUD has it
		(s.gate as Label3D).text = ("PESTS FROM %s" % str(_cl[from][1]).to_upper()) if from >= 0 and me[3] else ""
		var t: int = me[6]
		(s.send as Label3D).text = ("SEND BOARD\nto %s >" % str(_cl[t][1]).to_upper()) if t >= 0 and me[3] else "SEND BOARD"


@rpc("authority", "call_remote", "reliable")
func _c_menu(d: Dictionary) -> void:
	_menu = d
	_draw_menu()


@rpc("authority", "call_remote", "reliable")
func _c_tell(text: String) -> void:
	if _hud != null:
		_hud.flash("Can't: " + text)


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
	for c in nodes.keys():
		var e: Array = nodes[c]
		if kinds[c] != e[1] or lvls[c] != e[2]:
			(e[0] as Node3D).queue_free()
			nodes.erase(c)
	for c in COLS * ROWS:
		if kinds[c] != 0 and not nodes.has(c):
			var n := _tower_visual(kinds[c], lvls[c], LANE_COLORS[i % LANE_COLORS.size()])
			var cc := cell_center(c)
			n.position = Vector3(cc.x, 0, cc.y)
			_troots[i].add_child(n)
			nodes[c] = [n, kinds[c], lvls[c]]


func _tower_visual(k: int, lv: int, owner: Color) -> Node3D:
	var n := Node3D.new()
	var s := 1.0 + 0.12 * (lv - 1)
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
	for j in n.get_children():
		if j != base:
			(j as Node3D).position *= Vector3(1, s, 1)
			(j as Node3D).scale = Vector3.ONE * s
	# Level pips.
	for j in lv:
		_part(n, "pip", _sph(0.07), Color(1, 0.85, 0.2), Vector3(-0.4 + j * 0.2, 0.1, 0.5))
	return n


func _creep_visual(k: int) -> Dictionary:
	var n := Node3D.new()
	match k:
		C_GNOME:
			_part(n, "gn_b", _cyl(0.2, 0.4, 0.14), Color(0.25, 0.45, 0.9), Vector3(0, 0.2, 0))
			_part(n, "gn_f", _sph(0.14), Color(1.0, 0.8, 0.65), Vector3(0, 0.48, 0))
			_part(n, "gn_beard", _sph(0.12), Color(0.95, 0.95, 0.95), Vector3(0, 0.4, -0.09))
			_part(n, "gn_h", _cyl(0.15, 0.4, 0.0), Color(0.9, 0.15, 0.15), Vector3(0, 0.75, 0))
		C_RACCOON:
			_part(n, "rc_b", _box(Vector3(0.36, 0.3, 0.6)), Color(0.45, 0.45, 0.48), Vector3(0, 0.2, 0))
			_part(n, "rc_h", _sph(0.17), Color(0.5, 0.5, 0.52), Vector3(0, 0.35, -0.35))
			_part(n, "rc_m", _box(Vector3(0.3, 0.07, 0.05)), Color(0.08, 0.08, 0.08), Vector3(0, 0.38, -0.5))
			_part(n, "rc_t", _cyl(0.07, 0.45), Color(0.15, 0.15, 0.15), Vector3(0, 0.35, 0.45), Vector3(60, 0, 0))
		C_MOWER:
			_part(n, "mw_b", _box(Vector3(0.8, 0.35, 0.95)), Color(0.85, 0.2, 0.15), Vector3(0, 0.28, 0))
			_part(n, "mw_t", _box(Vector3(0.5, 0.2, 0.4)), Color(0.15, 0.15, 0.15), Vector3(0, 0.55, 0.1))
			for wx in [-0.42, 0.42]:
				for wz in [-0.35, 0.35]:
					_part(n, "mw_w", _cyl(0.13, 0.08), Color(0.1, 0.1, 0.1), Vector3(wx, 0.13, wz), Vector3(0, 0, 90))
		C_DRONE:
			_part(n, "dr_b", _box(Vector3(0.4, 0.15, 0.4)), Color(0.9, 0.9, 0.92), Vector3(0, 1.8, 0))
			_part(n, "dr_box", _box(Vector3(0.32, 0.26, 0.32)), Color(0.7, 0.55, 0.35), Vector3(0, 1.55, 0))
			for a in 4:
				var ang := a * PI * 0.5 + PI * 0.25
				_part(n, "dr_r", _cyl(0.16, 0.02), Color(0.2, 0.2, 0.2), Vector3(cos(ang) * 0.3, 1.9, sin(ang) * 0.3))
			_part(n, "dr_sh", _cyl(0.25, 0.01), Color(0, 0, 0, 0.3), Vector3(0, 0.03, 0))
		C_FLAMINGO:
			_part(n, "fl_b", _sph(0.16), Color(1.0, 0.45, 0.65), Vector3(0, 0.55, 0))
			_part(n, "fl_n", _cyl(0.035, 0.35), Color(1.0, 0.45, 0.65), Vector3(0, 0.8, -0.1), Vector3(-20, 0, 0))
			_part(n, "fl_hd", _sph(0.07), Color(1.0, 0.5, 0.7), Vector3(0, 0.98, -0.16))
			_part(n, "fl_l", _cyl(0.015, 0.45), Color(0.3, 0.3, 0.3), Vector3(0, 0.22, 0))
		C_TRUCK:
			_part(n, "tk_b", _box(Vector3(1.0, 0.95, 1.9)), Color(0.98, 0.95, 0.9), Vector3(0, 0.65, 0))
			_part(n, "tk_c", _box(Vector3(0.95, 0.5, 0.6)), Color(0.55, 0.8, 1.0), Vector3(0, 0.55, -1.2))
			_part(n, "tk_cone", _cyl(0.22, 0.5, 0.0), Color(1.0, 0.75, 0.55), Vector3(0, 1.4, 0.3), Vector3(180, 0, 0))
			_part(n, "tk_scoop", _sph(0.24), Color(1.0, 0.6, 0.8), Vector3(0, 1.75, 0.3))
			for wx in [-0.5, 0.5]:
				for wz in [-1.0, 0.6]:
					_part(n, "tk_w", _cyl(0.2, 0.12), Color(0.1, 0.1, 0.1), Vector3(wx, 0.2, wz), Vector3(0, 0, 90))
	var top := 2.1 if k == C_DRONE else (1.95 if k == C_TRUCK else 1.05)
	var bw := 1.0 if k == C_TRUCK else 0.6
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
			v = _creep_visual(k)
			v.k = k
			(v.n as Node3D).position = to
			_cv[id] = v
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


const Fx = preload("res://scripts/fx.gd")


func _projectile(li: int, c: int, k: int, to: Vector3) -> void:
	if _proj.size() > 80:
		return
	var cc := cell_center(c)
	var from := Vector3(lane_x(li, n_lanes) + cc.x, 0.9, cc.y)
	var col := Color(0.4, 0.75, 1.0)
	var r := 0.09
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
	_proj.append([mi, from, to + Vector3.UP * 0.4, 0.0, clampf(from.distance_to(to) / 14.0, 0.08, 0.4)])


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
			mi.queue_free()
			_proj.remove_at(j)
			continue
		mi.position = (pr[1] as Vector3).lerp(pr[2], t) + Vector3.UP * sin(t * PI) * 0.6
	_local_tick(dt)


## The tile under your feet, the range ring, the side panel.
func _local_tick(dt: float) -> void:
	if _hl == null or n_lanes <= 0:
		return
	var pid := multiplayer.get_unique_id() if multiplayer.has_multiplayer_peer() else 1
	var p = game.players_by_peer.get(pid)
	var li := _lane_of_pid(pid)
	_hl.visible = false
	_ring.visible = false
	if p != null and is_instance_valid(p) and li >= 0 and li < _cl.size() and _cl[li][3]:
		var c := -1
		if not _menu.is_empty():
			c = int(_menu.cell)
		elif lane_of_pos(p.global_position) == li and p.global_position.y < 2.5:
			var lp := local_of(li, p.global_position)
			c = cell_at(lp.x, lp.y)
		if c >= 0:
			var cc := cell_center(c)
			_hl.position = Vector3(lane_x(li, n_lanes) + cc.x, 0.05, cc.y)
			_hl.visible = true
			var k: int = _vis_kinds[li][c]
			var col := Color(0.3, 1.0, 0.4)
			if k != 0:
				col = Color(1.0, 0.85, 0.2)
			elif c == ENTRY or c == EXIT or _would_block(li, c):
				col = Color(1.0, 0.25, 0.2)
			_hl_mat.albedo_color = Color(col, 0.55)
			# Range ring: the gadget here, or the one you're about to build.
			var rk := k
			var rl: int = _vis_lvls[li][c]
			if k == 0 and not _menu.is_empty() and _menu.type == "build" and int(_menu.cur) < 5:
				rk = int(_menu.cur) + 1
				rl = 1
			if rk != 0:
				var rr: float = TOWERS[rk].rng[clampi(rl - 1, 0, 2)]
				_ring.scale = Vector3(rr, 1, rr)
				_ring.position = _hl.position + Vector3.UP * 0.02
				_ring.visible = true
	_ui_tick(dt, p, li)


# ------------------------------------------------------------------ on-screen UI (clients)
# The shared Line Tower Wars HUD (scripts/ui/ltw_hud.gd) draws everything; here we only say what to
# show (from the 4 Hz shared state _cl, the grids we draw and the pests we see) and turn its command
# card picks into _s_cmd / _s_cur calls. The {use} build menu stays for controllers.

const LtwHud = preload("res://scripts/ui/ltw_hud.gd")
## Command-card / minimap colours per gadget kind (1..5) and pest kind (0..5).
const TOWER_COL := [Color.WHITE, Color(0.3, 0.72, 1.0), Color(0.95, 0.9, 0.3), Color(1.0, 0.45, 0.2), Color(1.0, 0.55, 0.8), Color(0.55, 0.55, 1.0)]
const CREEP_COL := [Color(0.95, 0.3, 0.25), Color(0.62, 0.64, 0.7), Color(0.9, 0.3, 0.2), Color(0.35, 0.75, 1.0), Color(1.0, 0.5, 0.7), Color(1.0, 0.85, 0.5)]

var _hud = null                 # LtwHud
var _ui_t := 0.0
var _ui_kit := 1                # client: the kit we picked last (lit on the card)
var _cur_view := -1             # client: our controller cursor


func _ui_build() -> void:
	if Net.dedicated:
		return
	_hl_setup()
	if OS.get_cmdline_user_args().has("--no-hud"):
		return
	_ui = CanvasLayer.new()
	_ui.layer = 3
	add_child(_ui)
	_menu_box = VBoxContainer.new()
	_menu_box.set_anchors_preset(Control.PRESET_CENTER_BOTTOM)
	_menu_box.position = Vector2(-330, -440)
	_menu_box.size = Vector2(660, 250)
	_menu_box.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_menu_box.visible = false
	_ui.add_child(_menu_box)
	_hud = LtwHud.new()
	_hud.game = game
	_hud.map_src = _map_data
	add_child(_hud)
	_hud.command.connect(func(a: int): _cmd_local(a, false))
	_hud.cursor.connect(func(a: int): _cmd_local(a, true))
	var makers := {}
	for k in range(1, TOWERS.size()):
		makers["t%d" % k] = _icon_tower.bind(k)
	for k in CREEPS.size():
		makers["c%d" % k] = _icon_creep.bind(k)
	_hud.render_icons(makers)


func _icon_tower(k: int) -> Node3D:
	return _tower_visual(k, 1, Color(0.95, 0.88, 0.75))


func _icon_creep(k: int) -> Node3D:
	var d := _creep_visual(k)
	var n: Node3D = d.n
	remove_child(n)
	var kids := n.get_children()
	for j in 2:   # the health bar and its backing are the last two parts
		kids[kids.size() - 1 - j].free()
	return n


## A card pick: the host runs it straight away, a client asks the server (reliable, a few bytes).
func _cmd_local(a: int, is_cursor: bool) -> void:
	if a >= LtwHud.A_BUILD and a < LtwHud.A_BUILD + TOWERS.size():
		_ui_kit = a - LtwHud.A_BUILD
	if is_cursor:
		_cur_view = a
	if game.is_server:
		_cmd(multiplayer.get_unique_id(), a, is_cursor)
	else:
		rpc_id(1, "_s_cur" if is_cursor else "_s_cmd", a)


var _bot_keys := OS.get_cmdline_user_args().has("--bot")
var _cmd_seen := {}             # server: peers whose card commands arrived (logged once each)


@rpc("any_peer", "call_remote", "reliable")
func _s_cmd(a: int) -> void:
	var pid := multiplayer.get_remote_sender_id()
	if not _cmd_seen.has(pid):
		_cmd_seen[pid] = true
		print("%s: card command %d from peer %d" % [title, a, pid])
	_cmd(pid, a, false)


@rpc("any_peer", "call_remote", "reliable")
func _s_cur(a: int) -> void:
	_cmd(multiplayer.get_remote_sender_id(), a, true)


var _cur := {}                  # server: pid -> the controller cursor's action ({use} off the pads does it)


## Server: a command-card action, checked like {use}: build / upgrade / sell the tile you stand on,
## send from your driveway. An open build menu closes first. is_cursor: only remember it.
func _cmd(pid: int, a: int, is_cursor: bool) -> void:
	var p = game.players_by_peer.get(pid)
	var li := _lane_of_pid(pid)
	if p == null or not is_instance_valid(p) or li < 0 or not lanes[li].alive:
		return
	var L: Dictionary = lanes[li]
	var kind := a - LtwHud.A_BUILD
	if is_cursor:
		_cur[pid] = a
		if kind >= 1 and kind < TOWERS.size():
			L.last_kind = kind
		return
	if p.knocked > 0.0 or lane_of_pos(p.global_position) != li or p.global_position.y > 2.5:
		return
	if menus.has(pid):
		_close_menu(pid)
	var lp := local_of(li, p.global_position)
	var c := cell_at(lp.x, lp.y)
	var why := ""
	if kind >= 1 and kind < TOWERS.size():
		L.last_kind = kind
		if c >= 0 and L.kinds[c] == 0:
			why = build(li, c, kind, pid)
	elif a == LtwHud.A_UPGRADE and c >= 0 and L.towers.has(c):
		why = upgrade(li, c)
	elif a == LtwHud.A_SELL and c >= 0 and L.towers.has(c):
		sell(li, c)
	elif a >= LtwHud.A_SEND and a < LtwHud.A_SEND + CREEPS.size() and lp.x > HALF_W:
		why = send(li, a - LtwHud.A_SEND)
		if why == "":
			game.fx("poof", p.global_position + Vector3.UP, 0.5)
	if why != "":
		_tell(pid, why)


## On the driveway but off the pads, {use} sends what the controller cursor points at.
func _use_cursor(p, li: int, lp: Vector2) -> bool:
	var a := int(_cur.get(p.peer_id, -1))
	if lp.x > HALF_W and a >= LtwHud.A_SEND and a < LtwHud.A_SEND + CREEPS.size():
		var why := send(li, a - LtwHud.A_SEND)
		if why != "":
			_tell(p.peer_id, why)
		return true
	return false


func _ui_tick(dt: float, p, li: int) -> void:
	if _hud == null or _cl.is_empty():
		return
	_ui_t -= dt
	if _ui_t > 0.0:
		return
	_ui_t = 0.1
	_hud.show_view(_view(p, li))
	if _bot_keys and randf() < 0.05:   # --bot clients (tools/net_smoke.sh) press card keys now and then
		_hud.press(randi() % 12)


func _mmss(s: int) -> String:
	return "%d:%02d" % [s / 60, s % 60]


func _clock_left() -> int:
	var h = game.hud
	var p: PackedStringArray = (h._timer.text if h != null else "").split(":")
	return int(p[0]) * 60 + int(p[1]) if p.size() == 2 else -1


func _view(p, li: int) -> Dictionary:
	var v := {}
	var left := _clock_left()
	v.clock = left
	v.next = _cit
	var nxt := ""
	for k in CREEPS.size():
		if _cel < int(CREEPS[k].unlock):
			nxt = "%s in %s" % [CREEPS[k].name, _mmss(int(CREEPS[k].unlock) - _cel)]
			break
	v.clock_sub = ("Next: " + nxt) if nxt != "" else ""
	if _crush:
		v.status = ["RUSH HOUR!", Color(0.95, 0.3, 0.3)]
	elif left >= 0:
		v.status = ["RUSH HOUR in %s" % _mmss(maxi(0, left - int(RUSH_LEFT))), Color(0.23, 0.6, 0.4)]
	var my_pid := multiplayer.get_unique_id()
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
		_hud.flash("A pest got in!  %d lives left" % me[2])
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
	var lp := local_of(li, p.global_position)
	var home: bool = lane_of_pos(p.global_position) == li and p.global_position.y < 2.5
	if not me[3]:
		v.card = {"title": "", "items": []}
	elif home and lp.x > HALF_W:
		port = _card_sends(items, gold, tgt, lp)
		v.card = {"title": "SEND PESTS", "items": items}
	else:
		port = _card_build(items, gold, li, cell_at(lp.x, lp.y) if home else -1)
		v.card = {"title": "BUILD", "items": items}
	if port.is_empty():
		port = {"glyph": "face", "c": mc.lightened(0.2), "title": str(me[1]),
			"sub": ("Coming at you: " + ", ".join(PackedStringArray(parts))) if coming > 0 else "Nothing coming at you (for now)",
			"stats": [["Lives", "%d" % me[2]], ["Gold", "$%d" % gold], ["Income", "+%d" % int(me[5])], ["Maze", "%.1f tiles" % (int(me[7]) / 10.0)],
				["Sends to", str(_cl[tgt][1]) if tgt >= 0 else "-"]],
			"bar": [1.0 - float(_cit) / INCOME_T, "+$%d income in %ds" % [int(me[5]), _cit], Color(0.3, 0.7, 0.35)]}
	v.port = port
	return v


func _tower_tip(k: int, lv: int) -> Array:
	var T: Dictionary = TOWERS[k]
	var i := clampi(lv - 1, 0, 2)
	var out := [str(T.tip).capitalize() + "."]
	out.append("Damage %d  ·  range %.1f  ·  every %.2f s  (%s)" % [int(T.dmg[i]), T.rng[i], T.cd[i], T.dt])
	if T.has("slow"):
		out.append("Slows %d%%" % int(T.slow[i] * 100))
	if T.has("back"):
		out.append("Bounces pests %d tiles back" % T.back[i])
	if T.has("splash"):
		out.append("Splash %.1f m" % T.splash)
	out.append("Hits drones too" if T.air else "Ground only")
	return out


func _card_build(items: Array, gold: int, li: int, c: int) -> Dictionary:
	var kinds: PackedByteArray = _vis_kinds[li]
	var tk: int = kinds[c] if c >= 0 else 0
	var free_cell: bool = c >= 0 and tk == 0
	var bad := ""
	if free_cell and (c == ENTRY or c == EXIT):
		bad = "Keep the gate path clear"
	elif free_cell and _would_block(li, c):
		bad = "That tile would BLOCK the path"
	var sel := _ui_kit
	if not _menu.is_empty() and _menu.type == "build" and int(_menu.cur) < 5:
		sel = int(_menu.cur) + 1
	for k in range(1, TOWERS.size()):
		var T: Dictionary = TOWERS[k]
		var cost: int = T.cost[0]
		var tip := _tower_tip(k, 1)
		tip.append("Builds on the tile you stand on." if free_cell else "Picks this gadget; stand on an empty tile to build.")
		items[k - 1] = {"a": LtwHud.A_BUILD + k, "icon": "t%d" % k, "c": TOWER_COL[k], "name": T.name, "cost": "$%d" % cost, "state": 1 if gold < cost else 0,
			"sel": sel == k, "tip": tip, "why": ("Need $%d more" % (cost - gold)) if gold < cost else bad}
	if tk == 0:
		items[5] = {"a": LtwHud.A_UPGRADE, "glyph": "up", "c": LtwHud.GREEN, "name": "UPGRADE", "cost": "", "state": 3, "tip": ["Upgrade the gadget you stand on (3 levels)."], "why": "Stand on one of your gadgets"}
		items[6] = {"a": LtwHud.A_SELL, "glyph": "sell", "c": LtwHud.GOLD, "name": "SELL", "cost": "", "state": 3, "tip": ["Sell a gadget for %d%% back." % int(SELL_BACK * 100)], "why": "Stand on one of your gadgets"}
		return {}
	var lv: int = _vis_lvls[li][c]
	var T: Dictionary = TOWERS[tk]
	var spent := 0
	for i in lv:
		spent += int(T.cost[i])
	if lv < 3:
		var uc: int = T.cost[lv]
		items[5] = {"a": LtwHud.A_UPGRADE, "glyph": "up", "c": LtwHud.GREEN, "name": "UPGRADE to level %d" % (lv + 1), "cost": "$%d" % uc, "state": 1 if gold < uc else 0,
			"tip": ["Level %d: %s" % [lv + 1, _tower_tip(tk, lv + 1)[1]]], "why": ("Need $%d more" % (uc - gold)) if gold < uc else ""}
	else:
		items[5] = {"a": LtwHud.A_UPGRADE, "glyph": "up", "c": LtwHud.GREEN, "name": "UPGRADE", "cost": "MAX", "state": 3, "tip": ["Level 3 is the top."], "why": "Already maxed"}
	items[6] = {"a": LtwHud.A_SELL, "glyph": "sell", "c": LtwHud.GOLD, "name": "SELL", "cost": "+$%d" % int(floorf(spent * SELL_BACK)), "state": 0, "confirm": true,
		"tip": ["Sell it for %d%% of what it cost." % int(SELL_BACK * 100)]}
	var i := lv - 1
	var stats := [["Damage", "%d" % int(T.dmg[i])], ["Range", "%.1f" % T.rng[i]], ["Rate", "%.2f s" % T.cd[i]], ["Type", str(T.dt)], ["Hits", "air + ground" if T.air else "ground"]]
	if T.has("slow"):
		stats.append(["Slow", "%d%%" % int(T.slow[i] * 100)])
	if T.has("back"):
		stats.append(["Bounce", "%d tiles" % T.back[i]])
	if T.has("splash"):
		stats.append(["Splash", "%.1f m" % T.splash])
	return {"icon": "t%d" % tk, "c": TOWER_COL[tk], "title": T.name, "pips": [3, lv], "sub": str(T.tip).capitalize(), "stats": stats,
		"bar": [lv / 3.0, ("Upgrade to level %d: $%d" % [lv + 1, T.cost[lv]]) if lv < 3 else "MAX LEVEL", Color(0.85, 0.65, 0.15)]}


func _card_sends(items: Array, gold: int, tgt: int, lp: Vector2) -> Dictionary:
	var who: String = str(_cl[tgt][1]) if tgt >= 0 else "nobody"
	var on_k := -1
	for k in CREEPS.size():
		if lp.distance_to(Vector2(DRIVE_X, SEND_Z[k])) < PAD_R + 0.15:
			on_k = k
	var bold := 1.0 + _cel / BOLD_T
	for k in CREEPS.size():
		var cd: Dictionary = CREEPS[k]
		var unl := maxi(0, int(cd.unlock) - _cel)
		var stt := 2 if unl > 0 else (1 if gold < cd.cost else 0)
		var tip := ["To %s's yard: %s." % [who, cd.tip], "HP %d  ·  speed %.1f  ·  %s armor  ·  %d li%s if it gets in" % [int(cd.hp * bold), cd.spd, cd.arm, cd.lives, "fe" if cd.lives == 1 else "ves"],
			"+%d income for the rest of the match." % cd.inc]
		items[k] = {"a": LtwHud.A_SEND + k, "icon": "c%d" % k, "c": CREEP_COL[k], "name": "SEND %s%s" % ["5 " if cd.n > 1 else "", cd.name], "cost": "$%d" % cd.cost, "state": stt,
			"note": _mmss(unl), "sel": k == on_k, "tip": tip,
			"why": ("Unlocks in %s" % _mmss(unl)) if unl > 0 else (("Need $%d more" % (cd.cost - gold)) if gold < cd.cost else "")}
	var k := on_k
	if k < 0 and _cur_view >= LtwHud.A_SEND and _cur_view < LtwHud.A_SEND + CREEPS.size():
		k = _cur_view - LtwHud.A_SEND
	if k < 0:
		return {"glyph": "pests", "c": Color(1, 0.6, 0.4), "title": "SEND BOARD", "sub": "Everything you send goes to %s" % who, "stats": [["Gold", "$%d" % gold], ["Target", who]]}
	var cd: Dictionary = CREEPS[k]
	var unl := maxi(0, int(cd.unlock) - _cel)
	var bar := [0.0, "Unlocks in %s" % _mmss(unl), Color(0.5, 0.5, 0.55)]
	if unl <= 0:
		bar = [minf(1.0, float(gold) / cd.cost), "$%d / $%d" % [mini(gold, cd.cost), cd.cost], Color(0.3, 0.7, 0.35) if gold >= cd.cost else Color(0.75, 0.3, 0.3)]
	return {"icon": "c%d" % k, "c": CREEP_COL[k], "title": ("5 " if cd.n > 1 else "") + cd.name, "sub": "To %s's yard: %s" % [who, cd.tip],
		"stats": [["HP", "%d" % int(cd.hp * bold)], ["Speed", "%.1f" % cd.spd], ["Armor", str(cd.arm)], ["Lives", "%d" % cd.lives], ["Bounty", "$%d" % cd.bounty], ["Income", "+%d" % cd.inc]],
		"bar": bar}


## The minimap: every yard (lawn, driveway), gadgets, pests and players. Only what we already draw.
func _map_data() -> Dictionary:
	if n_lanes <= 0 or _cl.is_empty():
		return {}
	var x0 := lane_x(0, n_lanes) - HALF_W - 1.0
	var x1 := lane_x(n_lanes - 1, n_lanes) + DRIVE_X + 2.0
	var out := {"bounds": Rect2(x0, GATE_Z - 0.5, x1 - x0, DOOR_Z - GATE_Z + 1.0)}
	var my_pid := multiplayer.get_unique_id()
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
		var boss: bool = int(_cv[id].k) == C_TRUCK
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


func _draw_menu() -> void:
	if _menu_box == null:
		return
	for ch in _menu_box.get_children():
		ch.queue_free()
	_menu_box.visible = not _menu.is_empty()
	if _menu.is_empty():
		return
	var head := Label.new()
	head.text = "BUILD A GADGET" if _menu.type == "build" else "THIS GADGET"
	head.add_theme_font_size_override("font_size", 26)
	head.add_theme_constant_override("outline_size", 8)
	head.add_theme_color_override("font_outline_color", Color.BLACK)
	head.add_theme_color_override("font_color", Color(1, 0.9, 0.5))
	_menu_box.add_child(head)
	var texts: Array = _menu.t
	for j in texts.size():
		var l := Label.new()
		var sel: bool = j == int(_menu.cur)
		l.text = ("> " if sel else "   ") + str(texts[j])
		l.add_theme_font_size_override("font_size", 22 if not sel else 24)
		l.add_theme_constant_override("outline_size", 8)
		l.add_theme_color_override("font_outline_color", Color.BLACK)
		var ok: bool = _menu.ok[j]
		l.add_theme_color_override("font_color", (Color(0.55, 1.0, 0.55) if ok else Color(1.0, 0.5, 0.45)) if sel else (Color.WHITE if ok else Color(0.6, 0.6, 0.6)))
		_menu_box.add_child(l)


# ------------------------------------------------------------------ labs (headless tests)

func _lab_setup() -> void:
	if not Net.lab.begins_with("ltw"):
		return
	match Net.lab:
		"ltw_bots":
			_autopilot = true
			_instant = true
			_sim_mult = 6
		"ltw_walk":
			_autopilot = true
		"ltw_load":
			_autopilot = true
			_instant = true
			_sim_mult = 1
		"ltw_net":
			_autopilot = true
			_instant = true
		_:
			_quiet = true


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
		"ltw_menu":
			_lab_menu(host)
		"ltw_keys":
			_lab_keys(host)
		"ltw_bots", "ltw_walk":
			if OS.has_environment("LTW_DEBUG") and int(_clock / 30.0) != int(_lab_x.get("dbg", -1)):
				_lab_x["dbg"] = int(_clock / 30.0)
				var row: Array = []
				for L in lanes:
					row.append("%s L%d g%d i%d w%d th%d c%d" % [L.name.substr(4, 3), L.lives, int(L.gold), int(BASE_INCOME + L.inc), int(L.worth), int(L.threat), L.count + L.queue.size()])
				print("DBG %d:%02d  %s" % [int(_clock) / 60, int(_clock) % 60, " | ".join(PackedStringArray(row))])
			if _winner >= 0 or (_ltw_t > 220.0 and _sim_mult > 1):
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
				lab_m["ok"] = _winner >= 0 and _clock >= 8.0 * 60.0 and _clock <= 21.0 * 60.0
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


## The real controls: walk onto a tile, {use} opens the menu, S moves the cursor, {use} builds a ball launcher;
## {use} again opens the gadget menu, {use} upgrades it, a send pad sends.
func _lab_menu(host) -> void:
	if host == null:
		return
	var L: Dictionary = lanes[_lane_of_pid(1)] if _lane_of_pid(1) >= 0 else {}
	if L.is_empty():
		return
	var li: int = L.i
	var c := 9 * COLS + 3
	var steps := [
		[0.3, Vector2.ZERO, 0], [0.1, Vector2.ZERO, 8], [0.2, Vector2.ZERO, 0],      # open
		[0.1, Vector2(0, 1), 0], [0.2, Vector2.ZERO, 0],                              # cursor down: ball launcher
		[0.1, Vector2.ZERO, 8], [0.3, Vector2.ZERO, 0],                               # build
		[0.1, Vector2.ZERO, 8], [0.2, Vector2.ZERO, 0], [0.1, Vector2.ZERO, 8], [0.3, Vector2.ZERO, 0],  # open + upgrade
		[0.1, Vector2.ZERO, 8], [0.2, Vector2.ZERO, 0], [0.1, Vector2.ZERO, 4], [0.3, Vector2.ZERO, 0],  # open + close with slap
		[0.1, Vector2.ZERO, 0], [0.1, Vector2.ZERO, 8], [0.4, Vector2.ZERO, 0],      # send pad
	]
	if _lab_phase == 0:
		_lab_phase = 1
		L.gold = 300.0
		var cc := cell_center(c)
		respawn(host, _w(li, cc, 1.0))
		_lab_x["k"] = 0
		_lab_x["st"] = 0.0
		_lab_x["moved"] = 0.0
		return
	var k: int = _lab_x.k
	if k >= steps.size():
		lab_m["kind"] = L.kinds[c]
		lab_m["level"] = L.lvls[c]
		lab_m["menu_closed"] = not menus.has(1)
		lab_m["sent"] = int(L.inc)
		lab_m["frozen_drift"] = snappedf(float(_lab_x.moved), 0.01)
		lab_m["ok"] = L.kinds[c] == T_LAUNCHER and L.lvls[c] == 2 and not menus.has(1) and int(lab_m.sent) == 1 and float(_lab_x.moved) < 0.3
		_lab_done = true
		lab_report()
		return
	var st: Array = steps[k]
	if k == 15 and float(_lab_x.st) == 0.0:
		respawn(host, _w(li, Vector2(DRIVE_X, SEND_Z[0]), 1.0))
	if k == 3 and float(_lab_x.st) == 0.0:
		_lab_x["p0"] = host.global_position
	if k == 5 and _lab_x.has("p0"):
		_lab_x["moved"] = Vector2(host.global_position.x - _lab_x.p0.x, host.global_position.z - _lab_x.p0.z).length()
	game.inputs[1] = {"m": st[1], "r": st[1], "a": Vector3.FORWARD, "b": st[2]}
	_lab_x["st"] = float(_lab_x.st) + get_physics_process_delta_time()
	if float(_lab_x.st) >= st[0]:
		_lab_x["k"] = k + 1
		_lab_x["st"] = 0.0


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


## ltw_keys: the command card by hotkey. On a tile: 2 builds a ball launcher, 6 upgrades it, 7 7 sells it
## (one press only arms it). On the driveway (off the pads): 1 sends a gnome; a controller picks the
## gnome with D-pad right and sends it with {use}.
func _lab_keys(host) -> void:
	if host == null:
		return
	var li := _lane_of_pid(1)
	if li < 0:
		return
	var L: Dictionary = lanes[li]
	var c := 9 * COLS + 3
	var x: Dictionary = _lab_x
	var t := _ltw_t - float(x.get("t", 0.0))
	var step := func(n: int) -> void:
		_lab_phase = n
		x["t"] = _ltw_t
	match _lab_phase:
		0:
			if _ltw_t > 0.8:
				L.gold = 1000.0
				respawn(host, _w(li, cell_center(c), 1.0))
				step.call(1)
		1:
			if t > 1.0:
				_lab_key(KEY_2)
				step.call(2)
		2:
			if t > 0.5:
				lab_m["built"] = TOWERS[L.kinds[c]].get("name", "none") if L.kinds[c] != 0 else "none"
				_lab_key(KEY_6)
				step.call(3)
		3:
			if t > 0.5:
				lab_m["level"] = L.lvls[c]
				_lab_key(KEY_7)
				step.call(4)
		4:
			if t > 0.3:
				x["after_1"] = L.kinds[c] != 0
				_lab_key(KEY_7)
				step.call(5)
		5:
			if t > 0.5:
				lab_m["sold"] = L.kinds[c] == 0 and bool(x.after_1)
				respawn(host, _w(li, Vector2(DRIVE_X, (SEND_Z[0] + SEND_Z[1]) * 0.5), 1.0))
				step.call(6)
		6:
			if t > 1.0:
				x["inc0"] = L.inc
				_lab_key(KEY_1)
				step.call(7)
		7:
			if t > 0.5:
				lab_m["send_income"] = int(L.inc - float(x.inc0))
				x["inc1"] = L.inc
				_lab_key(JOY_BUTTON_DPAD_RIGHT, true)
				step.call(8)
		8:
			if t > 0.5:
				lab_m["cursor"] = int(_cur.get(1, -1)) - LtwHud.A_SEND
				x["k"] = 0
				step.call(9)
		9:
			var k: int = x.k
			game.inputs[1] = {"m": Vector2.ZERO, "r": Vector2.ZERO, "a": Vector3.FORWARD, "b": 8 if k < 10 else 0}
			x["k"] = k + 1
			if k > 40:
				lab_m["pad_send_income"] = int(L.inc - float(x.inc1))
				lab_m["menu_open"] = menus.has(1)
				lab_m["ok"] = lab_m.built == TOWERS[T_LAUNCHER].name and lab_m.level == 2 and lab_m.sold and lab_m.send_income == CREEPS[C_GNOME].inc \
					and lab_m.cursor == C_GNOME and lab_m.pad_send_income == CREEPS[C_GNOME].inc and not lab_m.menu_open
				_lab_done = true
				lab_report()


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## Your own yard's patio (no yard: the sidewalk behind the lanes).
func unstuck_point(p) -> Vector3:
	var li := _lane_of_pid(p.peer_id)
	if li < 0:
		return safe_spot(p, [Vector3(0, 1.2, -HALF_L - 5.5)])
	return safe_spot(p, [_w(li, Vector2(0, HALF_L + 1.4), 1.2), _w(li, Vector2(-1.6, HALF_L + 1.4), 1.2), _w(li, Vector2(1.6, HALF_L + 1.4), 1.2)])
