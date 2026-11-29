extends "res://scripts/modes/mode.gd"
## TEAM LINE TOWER WARS (Teams, 12-20 min). Our take on the team line-tower-wars custom maps.
##
## Every player owns one BACKYARD (a lane: a 7 x 16 lawn grid). Pests come in through the back
## gate and try to reach the patio door of your house. Each one that gets in knocks over one or
## more of your team's plastic FLAMINGOS (shared team lives). Out of flamingos = your team loses.
##
## You build yard stuff on the grid ({use} on the cell in front of you; {rotate} picks the kit):
## GARDEN HOSE (cheap blocker, hits drones), SPRINKLER (soaks everything near: slow), BBQ GRILL
## (big damage, ground only), TRAMPOLINE (bounces pests back up the yard). Pests walk the shortest
## way round your stuff, so you build a maze. You may never close the path (the build is refused).
##
## Money: everyone gets their INCOME every 12 s. Sending pests at the other team costs gold now
## but raises your income for the rest of the match. Each patio has 5 SEND pads: they send into
## the enemy yard straight across from THAT yard (walk to a teammate's patio to pile on their
## opposite number). Kills pay a bounty to whoever built the tower (or slapped the pest).
##
## The street's double yellow line is a player-only wall: nobody crosses to the other team's yards.
## Team play: shared flamingos, build and upgrade in ANY yard of your team with your own gold,
## the HOA BOARD in the street (chip-in team buys: WATER PRESSURE, MORE FLAMINGOS, BLOCK PARTY
## sends into every enemy yard, HELP A NEIGHBOR gives gold to your poorest teammate).
## Neighborhood waves hit every yard on both teams every 45 s so idle yards still get tested.
## 14:00 BLOCK PARTY: waves every 25 s, pests get tougher every minute. 20:00: more flamingos wins.
##
## Bots own every empty yard (real player bodies, peer ids < 0); a joining player takes one over.
##
## Network: towers are frozen props (spawn log = late joiners get them, never in snapshots).
## Pests are NOT entities: the server simulates them on the grid and sends one packed byte array
## (10 bytes per pest) 8 times a second; clients draw and interpolate them. Deaths are a reliable
## batched list. Tower shots ride along with the snapshot as pairs of ints (drawn as streams).

const Fx = preload("res://scripts/fx.gd")
const Models = preload("res://scripts/models.gd")

const MATCH_TIME := 1200.0
const PARTY_AT := 840.0          # clock: BLOCK PARTY overtime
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
const SELL_BACK := 0.7
const SNAP_T := 0.125

const COLS := 7
const ROWS := 16
const N := COLS * ROWS
const CELL := 1.5
const STREET := 7.0
const PITCH := 13.0
const GRID_TOP := -14.0
const GRID_BOT := GRID_TOP + ROWS * CELL     # 10
const PATIO_Z := 12.3                         # send pads
const WALK_Z := 16.0                          # sidewalk
const MAX_LANES := 6
const PAD_R := 0.85
const HOA_X := 3.4
const HOA_Z := [-4.5, -1.5, 1.5, 4.5]
const PAD_X := [-4.0, -2.0, 0.0, 2.0, 4.0]
const PAD_NAMES := ["GNOMES", "RACCOONS", "MOWER", "DRONES", "HOA PREZ"]

## Towers: costs are [build, upgrade to 2, upgrade to 3].
const TOWERS := [
	{"id": "hose", "name": "GARDEN HOSE", "cost": [10, 15, 30], "dmg": [7.0, 14.0, 26.0], "rate": 0.55, "rng": 3.2, "air": true,
		"blurb": "cheap blocker, hits drones"},
	{"id": "sprinkler", "name": "SPRINKLER", "cost": [30, 35, 70], "dmg": [4.0, 8.0, 14.0], "rate": 1.1, "rng": 2.6, "air": true,
		"slow": [0.35, 0.45, 0.55], "blurb": "soaks everything near (slow)"},
	{"id": "bbq", "name": "BBQ GRILL", "cost": [45, 50, 100], "dmg": [32.0, 66.0, 125.0], "rate": 1.25, "rng": 4.2, "air": false,
		"blurb": "big damage, ground only"},
	{"id": "tramp", "name": "TRAMPOLINE", "cost": [35, 40, 80], "dmg": [8.0, 14.0, 22.0], "rate": [4.0, 3.2, 2.4], "rng": 1.75, "air": false,
		"back": [2, 3, 4], "blurb": "bounces pests back up the yard"},
]
## Pests. n = how many one send buys; inc = income it adds; at = unlock time (clock seconds).
const CREEPS := [
	{"id": "gnome", "name": "GARDEN GNOMES", "n": 3, "cost": 10, "inc": 1, "hp": 55.0, "spd": 1.7, "bounty": 2, "lives": 1, "at": 0.0},
	{"id": "raccoon", "name": "RACCOONS", "n": 2, "cost": 20, "inc": 2, "hp": 80.0, "spd": 3.0, "bounty": 3, "lives": 1, "at": 0.0},
	{"id": "mower", "name": "RIDING MOWER", "n": 1, "cost": 40, "inc": 3, "hp": 520.0, "spd": 1.25, "bounty": 9, "lives": 2, "at": 120.0, "armor": 0.25},
	{"id": "drone", "name": "DELIVERY DRONES", "n": 2, "cost": 55, "inc": 4, "hp": 170.0, "spd": 2.1, "bounty": 7, "lives": 2, "at": 240.0, "air": true},
	{"id": "hoa", "name": "HOA PRESIDENT", "n": 1, "cost": 130, "inc": 8, "hp": 3000.0, "spd": 1.0, "bounty": 40, "lives": 5, "at": 420.0, "boss": true},
]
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
const BOT_NAMES := ["Barb", "Doug", "Linda", "Gary", "Sheryl", "Hank", "Donna", "Rusty", "Pam", "Earl", "Kathy", "Wayne"]
const NEUTRAL := Color(0.35, 0.62, 0.3)
## UI colours: one per tower kit, pest (send pad) and HOA buy, used on the pads and in the HUD.
const TOWER_COL := [Color(0.3, 0.72, 1.0), Color(0.3, 0.9, 0.85), Color(1.0, 0.45, 0.2), Color(0.78, 0.5, 1.0)]
const CREEP_COL := [Color(0.95, 0.3, 0.25), Color(0.62, 0.64, 0.7), Color(0.35, 0.8, 0.3), Color(0.35, 0.75, 1.0), Color(1.0, 0.78, 0.2)]
const HOA_COL := [Color(0.4, 0.75, 1.0), Color(1.0, 0.5, 0.75), Color(1.0, 0.85, 0.3), Color(0.55, 0.95, 0.5)]
const TOWER_ROLE := ["cheap blocker, hits drones", "slows everything near", "big damage, ground only", "bounces pests back"]

static var next_team_size := 0   # the lobby may set this before loading (0 = automatic)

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
var _hold := {}                  # pid -> {"key", "t", "done"}
var _slap_cd := {}
var _leak_note := [0.0, 0.0]
var _leak_acc := [0, 0]
var _bot_seq := 0
var _pace := 1.0                 # labs: everything on the clock runs this much faster
var _autopilot := false
var _quiet := false              # labs: no bots thinking, no waves
var _shot_at: Array = (func():   # --tltw-at=dx,z: screenshots of the UI in your yard / on your patio
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--tltw-at="):
			return Array(a.substr(10).split_floats(","))
	return []).call()
var _synced_ids := {}
# Stats (awards)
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
	time_left = MATCH_TIME
	kill_y = -6.0
	cam_dist = 13.0
	cam_pitch = -46.0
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
	return Vector3(_lane_x(L) + PAD_X[k], 0, PATIO_Z)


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


func _lv(v, lvl: int) -> float:
	return float(v[lvl - 1]) if v is Array else float(v)


func spawn_point(pid: int, idx: int) -> Vector3:
	var s = _slot_of(pid)
	var L: int = s.L if s != null else (teams.get(pid, idx % 2) * MAX_LANES)
	return Vector3(_lane_x(L) + randf_range(-3.0, 3.0), 1.2, PATIO_Z + 1.4)


# ------------------------------------------------------------------ static level

var _signs: Array = []          # [L] -> Label3D (client)
var _flamingos: Array = [[], []]
var _lives_lbl: Array = []
var _ghost: MeshInstance3D = null
var _pad_lbl: Array = []        # [L] -> [Label3D per send pad] (names; the client marks locked ones)
var _hoa_lbl: Array = []        # [t] -> [Label3D per HOA pad] (fund progress, client)
var _stream_pool: Array = []
var _stream_i := 0


func build_static() -> void:
	var half_w := STREET + PITCH * MAX_LANES
	Build.box(self, Vector3(half_w * 2 + 12, 1, 46), Vector3(0, -0.5, 0), GRASS)
	Build.box(self, Vector3(half_w * 2 + 12, 0.2, 18), Vector3(0, -0.1, 32), GRASS, Vector3.ZERO, false)
	# The street between the teams, the sidewalk along every patio, the back alley along every gate.
	Build.box(self, Vector3(STREET * 2, 0.02, 46), Vector3(0, 0.01, 0), ASPHALT, Vector3.ZERO, false)
	# The middle of the street is the team line: a double yellow line and a tall player-only wall
	# (pests and thrown things go through; players can't run over and meddle in the other team's yards).
	for s in [-0.14, 0.14]:
		Build.box(self, Vector3(0.12, 0.03, 44), Vector3(s, 0.02, 0), Color(0.95, 0.85, 0.3), Vector3.ZERO, false)
	Build.barrier(self, Vector3(0.3, 10.0, 48), Vector3(0, 5.0, 0))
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
			# Send pads: one colour per pest, the price painted on the pad, the pest's name above it
			# (staggered so neighbours don't overlap) and a little model of the pest behind it (client).
			var row: Array = []
			for k in CREEPS.size():
				var cr: Dictionary = CREEPS[k]
				var pp := _pad_pos(L, k)
				Build.cyl(self, PAD_R + 0.08, 0.05, pp + Vector3(0, 0.025, 0), Color(0.15, 0.12, 0.1), Vector3.ZERO, false)
				Build.cyl(self, PAD_R, 0.07, pp + Vector3(0, 0.035, 0), CREEP_COL[k], Vector3.ZERO, false)
				var cost := Build.paint(self, "$%d" % cr.cost, pp + Vector3(0, 0.07, 0.05), 64, Color(1, 1, 1))
				cost.outline_size = 10
				cost.outline_modulate = Color(0, 0, 0, 0.85)
				var lb := Build.label(self, "%d %s" % [cr.n, PAD_NAMES[k]], pp + Vector3(0, 1.55 + (k % 2) * 0.5, -0.3), 40, Color(1, 0.97, 0.9))
				lb.outline_size = 16
				lb.outline_modulate = CREEP_COL[k].darkened(0.45)
				row.append(lb)
			_pad_lbl.append(row)
			# The house behind the sidewalk (its back door is where pests try to go).
			Build.model(self, "suburban/" + Build.HOUSES[(L * 5 + 3) % Build.HOUSES.size()], Vector3(lx, 0, WALK_Z + 14.0), Vector3(10.0, 0, 0), 180.0)
			# Back gate posts and the yard sign (owner name, filled in by the client state).
			for s in [-1.0, 1.0]:
				Build.box(self, Vector3(0.3, 1.6, 0.3), Vector3(lx + s * (COLS * CELL * 0.5 + 0.3), 0.8, GRID_TOP - 0.3), WOOD)
			var sg := Build.label(self, "", Vector3(lx, 2.6, GRID_TOP - 0.6), 96, col.lightened(0.35))
			_signs.append(sg)
		# HOA board: team pads in the street.
		Build.box(self, Vector3(0.2, 2.2, 3.2), Vector3(f * (HOA_X + 1.6), 1.1, -7.6), DARK_WOOD)
		Build.label(self, "%s HOA BOARD\nchip in together" % TEAM_NAMES[t], Vector3(f * HOA_X, 3.4, -7.4), 64, col.lightened(0.3))
		var hrow: Array = []
		for k in 4:
			var hp := _hoa_pos(t, k)
			Build.cyl(self, PAD_R + 0.08, 0.05, hp + Vector3(0, 0.025, 0), Color(0.15, 0.12, 0.1), Vector3.ZERO, false)
			Build.cyl(self, PAD_R, 0.07, hp + Vector3(0, 0.035, 0), HOA_COL[k], Vector3.ZERO, false)
			var hl := Build.label(self, HOA_NAMES[k], hp + Vector3(0, 1.5, 0), 40, HOA_COL[k].lightened(0.25))
			hl.outline_size = 12
			var hf := Build.label(self, "", hp + Vector3(0, 1.1, 0), 32, Color(1, 0.95, 0.8))
			hf.outline_size = 10
			hrow.append(hf)
		_hoa_lbl.append(hrow)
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
	# A little model of each pest behind its send pad (the pad's "icon").
	for L in MAX_LANES * 2:
		for k in CREEPS.size():
			var d := _make_creep(k, L / MAX_LANES)
			d.bar.queue_free()
			var root: Node3D = d.n
			root.position = _pad_pos(L, k) + Vector3(0, 0.45 if k == 3 else 0.0, -1.05)
			root.scale = Vector3.ONE * (0.55 if k >= 2 else 0.8)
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

func server_start() -> void:
	var humans := Net.players.size()
	team_size = clampi(maxi(team_size, ceili(humans / 2.0)), 1, MAX_LANES)
	var lv := LIVES_BASE + LIVES_PER_YARD * team_size
	tlives = [lv, lv]
	max_lives = [lv, lv]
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
	for L in slots.size():
		var s = slots[L]
		if s == null:
			continue
		s.gold = 9999.0
		var plan: Array = _plan()
		for j in 22:
			var it: Array = plan[j]
			_build(s, L, it[1] * COLS + it[0], it[2])
		for key in towers.keys():
			if towers[key].L == L and towers[key].k == 2:
				_upgrade(s, key)
		s.gold = 140.0
	for i in team_size:
		for k in [0, 0, 1, 0, 2, 0, 1, 3, 0, 0, 4, 1, 0, 0, 1, 2, 0, 0]:
			_queue(i, k, 1 if k != 3 else 2, 0, 3.0)
	for n in 160:   # let the parade walk into the mazes
		_creeps_tick(0.1)
	tlives = max_lives.duplicate()
	team_leaks = [0, 0]


func _new_bot_slot(L: int) -> Dictionary:
	_bot_seq += 1
	var bid := -_bot_seq
	teams[bid] = L / MAX_LANES
	return {"pid": bid, "bot": true, "name": BOT_NAMES[(_bot_seq - 1) % BOT_NAMES.size()], "L": L, "gold": float(START_GOLD),
		"inc": BASE_INCOME, "kit": 0, "body": false, "brain": {}, "plan": _plan(), "spent_b": 0.0}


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
		if s.bot and not game.players_by_peer.has(s.pid):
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
	_ui_vis(false)   # hand the prompt line back to the generic HUD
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


func _tower_parts(k: int, lvl: int, t: int) -> Array:
	var tc: Color = TEAM_COLORS[t]
	var out: Array = []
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
		_:
			out = [{"shape": "cyl", "radius": 0.66, "height": 0.45, "color": Color(0.12, 0.12, 0.14)},
				{"shape": "cyl", "radius": 0.72, "height": 0.08, "offset": Vector3(0, 0.22, 0), "color": Color(0.2, 0.55, 1.0), "nocol": true},
				{"shape": "cyl", "radius": 0.58, "height": 0.03, "offset": Vector3(0, 0.25, 0), "color": Color(0.05, 0.05, 0.06), "nocol": true}]
	var base_h: float = 0.5 if k == 0 else (0.4 if k == 1 else (0.35 if k == 2 else 0.45))
	out.append({"size": Vector3(1.26, 0.08, 1.26), "offset": Vector3(0, -base_h * 0.5 + 0.06, 0), "color": tc, "nocol": true})
	for s in lvl - 1:
		out.append({"size": Vector3(0.16, 0.16, 0.16), "offset": Vector3(-0.2 + s * 0.4, base_h * 0.5 + 0.1, 0.45), "color": Color(1, 0.9, 0.2), "nocol": true})
	return out


func _tower_y(k: int) -> float:
	return [0.25, 0.2, 0.175, 0.225][k]


func _spawn_tower_prop(L: int, ci: int, k: int, lvl: int, owner: int) -> int:
	var t: int = L / MAX_LANES
	var e = game.spawn("prop", _cell_pos(L, ci, _tower_y(k)), {"parts": _tower_parts(k, lvl, t), "frozen": true, "nograb": true,
		"fragility": 0.0, "mass": 50.0, "name": "", "tw": [L, ci, k, lvl, owner]})
	e.net_sync = false
	return e.eid


## Build (server). by: the paying slot. Returns "" or the reason it can't.
func _build(s: Dictionary, L: int, ci: int, k: int) -> String:
	if L / MAX_LANES != s.L / MAX_LANES:
		return "not your team's yard"
	var why := _build_problem(L, ci)
	if why != "":
		return why
	var cost: int = TOWERS[k].cost[0]
	if s.gold < cost:
		return "need $%d" % cost
	s.gold -= cost
	grid[L][ci] = k + 1
	dist[L] = _flow(grid[L])
	var key := L * N + ci
	towers[key] = {"L": L, "ci": ci, "k": k, "lvl": 1, "owner": s.pid, "cd": 0.3, "spent": cost, "eid": _spawn_tower_prop(L, ci, k, 1, s.pid),
		"pos": _cell_xz(L, ci)}
	built[s.pid] = built.get(s.pid, 0) + 1
	game.fx("poof", _cell_pos(L, ci, 0.5), 0.6)
	return ""


func _upgrade(s: Dictionary, key: int) -> String:
	var tw = towers.get(key)
	if tw == null:
		return "nothing there"
	if tw.L / MAX_LANES != s.L / MAX_LANES:
		return "not your team's"
	if tw.lvl >= 3:
		return "maxed"
	var cost: int = TOWERS[tw.k].cost[tw.lvl]
	if s.gold < cost:
		return "need $%d" % cost
	s.gold -= cost
	tw.spent += cost
	tw.lvl += 1
	game.despawn(tw.eid)
	tw.eid = _spawn_tower_prop(tw.L, tw.ci, tw.k, tw.lvl, tw.owner)
	game.fx("splat", _cell_pos(tw.L, tw.ci, 0.8), 0.6)
	return ""


func _sell(s: Dictionary, key: int) -> void:
	var tw = towers.get(key)
	if tw == null or tw.owner != s.pid:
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
		"air": u.get("air", false), "boss": u.get("boss", false), "armor": float(u.get("armor", 0.0)), "wc": c, "exit": false,
		"dir": Vector2i(0, 1), "slow_t": 0.0, "slow_f": 0.0, "b": null, "from": from, "prog": 999, "wx": x, "wz": GRID_TOP - 1.0}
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
	for id in creeps:
		var cr: Dictionary = creeps[id]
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
		if s.bot:
			s.brain["leak_t"] = _clock
	var snd = _slot_of(cr.from)
	if snd != null:
		snd.gold += 3 * cost
	_remove_creep(cr, true)
	game.fx("boom", Vector3(cr.x, 0.5, GRID_BOT + 0.8), 0.6)
	_leak_acc[t] += cost
	if _clock - _leak_note[t] > 3.0:
		_leak_note[t] = _clock
		game.announce("%s: pests got into %s's house! -%d flamingo%s (%d left)" % [TEAM_NAMES[t], _owner_name(L), _leak_acc[t], "" if _leak_acc[t] == 1 else "s", tlives[t]])
		_leak_acc[t] = 0


func _remove_creep(cr: Dictionary, leak: bool) -> void:
	creeps.erase(cr.id)
	lane_n[cr.L] = maxi(0, lane_n[cr.L] - 1)
	_dead.append(cr.id | ((1 if leak else 0) << 16))


func _hurt(cr: Dictionary, dmg: float, by_pid: int) -> void:
	if not creeps.has(cr.id):
		return
	cr.hp -= dmg * (1.0 - cr.armor)
	if cr.hp <= 0.0:
		var u: Dictionary = CREEPS[cr.k]
		var bounty: int = u.bounty
		var s = _slot_of(by_pid)
		if s != null:
			s.gold += bounty
		kills[by_pid] = kills.get(by_pid, 0) + 1
		team_kills[cr.L / MAX_LANES] += 1
		_remove_creep(cr, false)


## Towers fire at pests in their own yard. Shots go to clients with the snapshot.
func _towers_tick(dt: float) -> void:
	var by_lane := {}
	for id in creeps:
		var cr: Dictionary = creeps[id]
		if not by_lane.has(cr.L):
			by_lane[cr.L] = []
		by_lane[cr.L].append(cr)
	for key in towers:
		var tw: Dictionary = towers[key]
		tw.cd -= dt
		if tw.cd > 0.0:
			continue
		var list = by_lane.get(tw.L)
		if list == null:
			tw.cd = 0.1
			continue
		var u: Dictionary = TOWERS[tw.k]
		var rng: float = u.rng
		var air_ok: bool = u.air
		var best = null
		var bp := 1 << 30
		var near: Array = []
		var p: Vector2 = tw.pos
		for cr in list:
			if cr.air and not air_ok:
				continue
			if not creeps.has(cr.id):
				continue
			var dx: float = cr.x - p.x
			var dz: float = cr.z - p.y
			if dx * dx + dz * dz > rng * rng:
				continue
			near.append(cr)
			if tw.k == 3 and (cr.b != null or cr.air):
				continue
			var pr: int = cr.prog
			if tw.k == 3 and cr.boss:
				pr += 1000   # trampolines would rather bounce something they can lift
			if pr < bp:
				bp = pr
				best = cr
		if best == null:
			tw.cd = 0.1
			continue
		var t: int = tw.L / MAX_LANES
		var dmg: float = _lv(u.dmg, tw.lvl) * (1.0 + PRESSURE_BONUS * pressure[t])
		tw.cd = _lv(u.rate, tw.lvl)
		if _shots.size() < 160:
			_shots.append(key | (tw.k << 12))
			_shots.append(best.id)
		match tw.k:
			0:
				_hurt(best, dmg, tw.owner)
			1:
				var sf := _lv(u.slow, tw.lvl)
				for cr in near:
					cr.slow_f = maxf(cr.slow_f, sf) if cr.slow_t > 0.0 else sf
					cr.slow_t = 1.6
					_hurt(cr, dmg, tw.owner)
			2:
				for cr in near:
					if cr == best:
						_hurt(cr, dmg, tw.owner)
					elif not cr.air and Vector2(cr.x - best.x, cr.z - best.z).length() < 0.9:
						_hurt(cr, dmg * 0.4, tw.owner)
			3:
				if best.boss:
					_hurt(best, dmg * 2.0, tw.owner)
				else:
					_bounce(best, int(_lv(u.back, tw.lvl)))
					_hurt(best, dmg, tw.owner)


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
	if s.gold < u.cost:
		return "need $%d" % u.cost
	var t: int = L / MAX_LANES
	var target: int = (1 - t) * MAX_LANES + L % MAX_LANES
	if slots[target] == null:
		return "nobody lives there"
	s.gold -= u.cost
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


## Pests get tougher late: +8% a minute after the block party starts.
func _hp_mul() -> float:
	var over := maxf(0.0, _clock - PARTY_AT / _pace) * _pace
	return 1.0 + 0.08 * over / 60.0


func _income_tick(dt: float) -> void:
	_inc_t -= dt
	if _inc_t > 0.0:
		return
	_inc_t = INCOME_T / _pace
	var mul := 1.5 if _party else 1.0
	for s in slots:
		if s != null:
			s.gold += s.inc * mul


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
			return _chip(s, t, 0, PRESSURE_COST[pressure[t]])
		1:
			if flamingos_bought[t] >= FLAMINGO_MAX:
				return "no room on the lawn"
			return _chip(s, t, 1, FLAMINGO_COST)
		2:
			if _clock < PARTY_AT_UNLOCK / _pace:
				return "unlocks at 3:00"
			return _chip(s, t, 2, PARTY_COST)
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
			game.announce("%s gave $%d to %s" % [pname_of(s.pid), int(g), _owner_name(poor.L)])
	return ""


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

func _interact_tick(dt: float) -> void:
	for p in players():
		var pid: int = p.peer_id
		var b: int = game.inputs.get(pid, {}).get("b", 0)
		var prev: int = _prev_b.get(pid, 0)
		var pressed := b & ~prev
		_prev_b[pid] = b
		_slap_cd[pid] = float(_slap_cd.get(pid, 0.0)) - dt
		if p.knocked > 0.0:
			_hold.erase(pid)
			continue
		if (pressed & 4) and p.grab_target == null and _slap_cd[pid] <= 0.0:
			_slap_cd[pid] = 0.45
			_slap_creeps(p)
		var s = _slot_of(pid)
		if s == null:
			continue
		if (pressed & 64) and p.grab_target == null:
			s.kit = (s.kit + 1) % TOWERS.size()
		var h = _hold.get(pid)
		if h != null:
			if b & 8:
				h.t += dt
				if h.t >= SELL_HOLD and not h.done:
					h.done = true
					_sell(s, h.key)
			else:
				if not h.done:
					var why := _upgrade(s, h.key)
					if why != "" and why != "maxed":
						_say(p, "Can't upgrade: " + why)
				_hold.erase(pid)
		if (pressed & 8) and p.grab_target == null:
			_use(p, s)


func _say(_p, _text: String) -> void:
	pass   # prompts already show the reason before you press


func _use(p, s: Dictionary) -> void:
	var t: int = s.L / MAX_LANES
	for k in 4:
		if _on(p, _hoa_pos(t, k)):
			_hoa(s, t, k)
			return
	var L := _lane_at(p.global_position.x)
	if L >= 0 and L / MAX_LANES == t and p.global_position.z > GRID_BOT:
		for k in CREEPS.size():
			if _on(p, _pad_pos(L, k)):
				_send(s, L, k)
				return
	var key := _front_key(p.global_position, p.facing)
	if key < 0:
		return
	if towers.has(key):
		_hold[p.peer_id] = {"key": key, "t": 0.0, "done": false}
		return
	_build(s, key / N, key % N, s.kit)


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
func _plan() -> Array:
	var out: Array = []
	var walls := [14, 11, 8, 5, 2]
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
				k = 2
			out.append([c, r, k])
		if wi == 1 or wi == 3:
			out.append([3, r - 1, 3])
	return out


func _bots_tick(dt: float) -> void:
	for s in slots:
		if s != null and (s.bot or (s.pid == 1 and _autopilot) or Net.is_bot(s.pid)):   # (--bot clients too)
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
				_upgrade(s, L * N + ci)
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
		for n in (3 if rich else 1):
			var best := -1
			for k in CREEPS.size():
				if _clock >= _unlock_at(k) and CREEPS[k].cost <= s.gold * 0.8:
					best = k
			if best < 0:
				break
			if best > 0 and randf() < 0.35:
				best -= 1
			if _send(s, L, best) == "":
				br.goal = _pad_pos(L, best) + Vector3(0, 0, 0.3)
		return
	# Build the next maze piece (or upgrade).
	var plan: Array = s.plan
	for item in plan:
		var ci: int = item[1] * COLS + item[0]
		if grid[L][ci] != 0:
			continue
		var cost: int = TOWERS[item[2]].cost[0]
		if s.gold < cost:
			return
		if _build_problem(L, ci) != "":
			continue
		s.spent_b = spent_b + cost
		br.act = {"type": "build", "L": L, "ci": ci, "k": item[2], "t": 0.0}
		return
	var cand = null
	for key in towers:
		var tw: Dictionary = towers[key]
		if tw.L != L or tw.lvl >= 3:
			continue
		var pri: float = tw.lvl * 10.0 - (6.0 if tw.k == 2 else (3.0 if tw.k == 1 else 0.0))
		if cand == null or pri < cand[0]:
			cand = [pri, key]
	if cand != null:
		var tw: Dictionary = towers[cand[1]]
		var cost: int = TOWERS[tw.k].cost[tw.lvl]
		if s.gold >= cost:
			s.spent_b = spent_b + cost
			br.act = {"type": "build", "L": L, "ci": tw.ci, "k": tw.k, "up": true, "t": 0.0}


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
	if _winner < 0:
		time_left = maxf(0.0, time_left - dt)
	_slots_tick()
	if _shot_at.size() == 2 and _clock > 2.0:   # --tltw-at=dx,z (screenshots): put the host there once
		var hp = game.players_by_peer.get(1)
		var hs = _slot_of(1)
		if hp != null and hs != null:
			respawn(hp, Vector3(_lane_x(hs.L) + _shot_at[0], 1.0, _shot_at[1]))
		_shot_at = []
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
	_cs_t -= dt
	if _cs_t <= 0.0:
		_cs_t = 0.25
		_cs = _client_state()
		_nb([_cs])
		for pid in Net.audience():   # (spectators too)
			if pid != 1 and multiplayer.get_peers().has(pid):
				rpc_id(pid, "_c_state", _cs)


func is_over() -> bool:
	if Net.lab.begins_with("tltw") and not _lab_done:
		return false
	return _winner >= 0 or time_left == 0.0


## 10 bytes a pest: u16 id, u8 kind | sender team << 4, u8 hp, s16 x, s16 z (1/20 m), u8 height, u8 flags.
func _send_creeps() -> void:
	var ids := creeps.keys()
	var chunks: Array = []
	var i := 0
	while i < ids.size() or chunks.is_empty():
		var n := mini(140, ids.size() - i)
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


@rpc("authority", "call_remote", "reliable")
func _c_dead(ids: PackedInt32Array) -> void:
	for x in ids:
		var id := x & 0xFFFF
		_gone[id] = Time.get_ticks_msec() / 1000.0
		var v = _cv.get(id)
		if v == null:
			continue
		_cv.erase(id)
		if _fx_budget < 8 and not Net.dedicated:
			_fx_budget += 1
			Fx.spawn(self, "boom" if x >> 16 else "poof", v.n.position + Vector3.UP * 0.3, 0.5 if x >> 16 == 0 else 0.7)
		v.n.queue_free()


func _stream(a: Vector3, b: Vector3, k: int) -> void:
	if _stream_pool.is_empty():
		return
	var e: Array = _stream_pool[_stream_i]
	_stream_i = (_stream_i + 1) % _stream_pool.size()
	var mi: MeshInstance3D = e[0]
	var d := b - a
	if d.length() < 0.1:
		return
	mi.material_override = Build.mat([Color(0.6, 0.85, 1.0, 0.8), Color(0.75, 0.92, 1.0, 0.6), Color(1.0, 0.5, 0.1, 0.9), Color(0.3, 0.6, 1.0, 0.6)][k])
	mi.position = (a + b) * 0.5
	var up := d.normalized()
	var side := up.cross(Vector3.UP if absf(up.y) < 0.95 else Vector3.RIGHT).normalized()
	var w := 1.0 + k * 0.6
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
	match k:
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
	var sc: float = [1.35, 1.4, 1.1, 1.6, 1.1][k]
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
var _occ := {}          # L * N + ci -> [L, ci, k, lvl, owner]


func _client_tick(dt: float) -> void:
	_occ_t -= dt
	if _occ_t <= 0.0:
		_occ_t = 0.25
		_occ.clear()
		for e in game.entities.values():
			if is_instance_valid(e) and e.get("data") is Dictionary and e.data.has("tw"):
				var tw: Array = e.data["tw"]
				_occ[int(tw[0]) * N + int(tw[1])] = tw
		_refresh_world_bits()
	var me = game.players_by_peer.get(multiplayer.get_unique_id())
	_ui_tick(dt, me)
	if _ghost == null:
		return
	_ghost.visible = false
	if me == null or not is_instance_valid(me) or _cs.is_empty():
		return
	var fwd: Vector3 = -me.global_basis.z
	var key := _front_key(me.global_position, fwd)
	if key >= 0 and (key / N) / MAX_LANES == me.team and me.global_position.y < 3.0:
		var ok := _client_can_build(key)
		var c := Color(0.3, 1.0, 0.4, 0.45) if ok else Color(1.0, 0.3, 0.25, 0.45)
		if _occ.has(key):
			c = Color(1.0, 0.9, 0.3, 0.35)
		(_ghost.material_override as StandardMaterial3D).albedo_color = c
		_ghost.position = _cell_pos(key / N, key % N, 0.08 if not _occ.has(key) else 1.15)
		_ghost.visible = true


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
		# HOA pads: fund progress under each name.
		if t < _hoa_lbl.size():
			var fund: Array = tm[t][4]
			var hl: Array = _hoa_lbl[t]
			hl[0].text = "MAXED" if int(tm[t][2]) >= 3 else "$%d / $%d" % [fund[0], PRESSURE_COST[int(tm[t][2])]]
			hl[1].text = "FULL" if int(tm[t][3]) >= FLAMINGO_MAX else "$%d / $%d" % [fund[1], FLAMINGO_COST]
			var pu := int(_cs.get("party_unl", 0))
			hl[2].text = ("opens in %d:%02d" % [pu / 60, pu % 60]) if pu > 0 else "$%d / $%d" % [fund[2], PARTY_COST]
			hl[3].text = "gives $%d" % GIFT
	# Send pads: locked pests show when they open.
	var unl: Array = _cs.get("unl", [])
	for L in _pad_lbl.size():
		for k in mini(unl.size(), _pad_lbl[L].size()):
			var lb: Label3D = _pad_lbl[L][k]
			var u := int(unl[k])
			var txt := "%d %s" % [CREEPS[k].n, PAD_NAMES[k]] + (("\nin %d:%02d" % [u / 60, u % 60]) if u > 0 else "")
			if lb.text != txt:
				lb.text = txt
				lb.modulate = Color(1, 0.97, 0.9) if u <= 0 else Color(0.8, 0.8, 0.8, 0.85)


# ------------------------------------------------------------------ on-screen UI (clients)
# Top: the generic HUD draws the title, the clock and the two flamingo bars; we add each team's
# income under its bar, the next wave under the clock and a BLOCK PARTY tag. Bottom: your gold and
# the four tower cards (the selected one lit, the ones you can't afford greyed), with the prompt
# line above them. Right: your yard badge, and a send / HOA panel while you stand on the patio or
# at the HOA board. Top left: the last few sends. Everything reads the 4 Hz client state (_cs).

const UI = preload("res://scripts/ui/theme.gd")
const PANEL_BG := Color(0.1, 0.08, 0.16, 0.82)

var _ui: Control = null
var _ui_t := 0.0
var _team_inc: Array = []       # [Label, Label] under the flamingo bars
var _wave_lbl: Label
var _party_tag: Control
var _feed_box: VBoxContainer
var _yard: PanelContainer
var _yard_main: Label
var _yard_sub: Label
var _bar: Control
var _gold_lbl: Label
var _inc_lbl: Label
var _cards: Array = []          # [[panel, cost label, name label, role label]]
var _key_lbl: Label
var _prompt_box: Control
var _prompt_lbl: Label
var _side: PanelContainer
var _side_head: Label
var _side_foot: Label
var _rows: Array = []           # [[panel, chip, name, cost, extra, prog bg, prog fill]]


func _sb(bg: Color, border := Color(0, 0, 0, 0), bw := 0, r := 10, pad_h := 10.0, pad_v := 6.0) -> StyleBoxFlat:
	var s := StyleBoxFlat.new()
	s.bg_color = bg
	s.set_corner_radius_all(r)
	s.set_border_width_all(bw)
	s.border_color = border
	s.content_margin_left = pad_h
	s.content_margin_right = pad_h
	s.content_margin_top = pad_v
	s.content_margin_bottom = pad_v
	s.anti_aliasing = true
	return s


func _lbl(parent: Node, size: int, c := Color.WHITE, bold := false, outline := 6) -> Label:
	var l := Label.new()
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", c)
	if outline > 0:
		l.add_theme_constant_override("outline_size", outline)
		l.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.9))
	if bold:
		l.add_theme_font_override("font", UI.bold())
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	parent.add_child(l)
	return l


func _dot(parent: Node, c: Color, sz := 14.0) -> Panel:
	var p := Panel.new()
	p.custom_minimum_size = Vector2(sz, sz)
	p.add_theme_stylebox_override("panel", _sb(c, Color(0, 0, 0, 0.6), 2, int(sz * 0.5), 0, 0))
	p.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	p.mouse_filter = Control.MOUSE_FILTER_IGNORE
	parent.add_child(p)
	return p


func _build_ui() -> void:
	var cl := CanvasLayer.new()
	cl.layer = 2
	add_child(cl)
	_ui = Control.new()
	_ui.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_ui.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ui.visible = false
	cl.add_child(_ui)
	# --- top: team income under each flamingo bar (the bars sit at x = centre -330..-70 / 70..330).
	for i in 2:
		var l := _lbl(_ui, 15, TEAM_COLORS[i].lightened(0.7), false, 6)
		l.anchor_left = 0.5
		l.anchor_right = 0.5
		l.offset_left = -330.0 if i == 0 else 70.0
		l.offset_right = -70.0 if i == 0 else 330.0
		l.offset_top = 86
		l.offset_bottom = 106
		l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		_team_inc.append(l)
	_wave_lbl = _lbl(_ui, 16, Color(1, 0.95, 0.8), true, 6)
	_wave_lbl.anchor_left = 0.5
	_wave_lbl.anchor_right = 0.5
	_wave_lbl.offset_left = -80
	_wave_lbl.offset_right = 80
	_wave_lbl.offset_top = 96
	_wave_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	var pc := CenterContainer.new()
	pc.anchor_left = 0.5
	pc.anchor_right = 0.5
	pc.offset_left = -150
	pc.offset_right = 150
	pc.offset_top = 122
	pc.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ui.add_child(pc)
	var party := PanelContainer.new()
	party.add_theme_stylebox_override("panel", _sb(Color(1.0, 0.35, 0.6, 0.92), Color(1, 0.85, 0.3), 2, 12, 12, 2))
	party.mouse_filter = Control.MOUSE_FILTER_IGNORE
	pc.add_child(party)
	_lbl(party, 15, Color.WHITE, true, 5).text = "BLOCK PARTY  ·  income x1.5"
	_party_tag = pc
	pc.visible = false
	# --- top left: the send feed (small).
	_feed_box = VBoxContainer.new()
	_feed_box.position = Vector2(16, 14)
	_feed_box.add_theme_constant_override("separation", 0)
	_feed_box.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ui.add_child(_feed_box)
	for k in 4:
		_lbl(_feed_box, 15, Color.WHITE, false, 5)
	# --- right: your yard badge.
	_yard = PanelContainer.new()
	_yard.anchor_left = 1.0
	_yard.anchor_right = 1.0
	_yard.offset_left = -236
	_yard.offset_right = -16
	_yard.offset_top = 14
	_yard.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ui.add_child(_yard)
	var yv := VBoxContainer.new()
	yv.add_theme_constant_override("separation", 0)
	_yard.add_child(yv)
	_yard_main = _lbl(yv, 17, Color.WHITE, true, 5)
	_yard_sub = _lbl(yv, 13, Color(1, 0.9, 0.8), false, 4)
	# --- right middle: the send / HOA panel.
	_side = PanelContainer.new()
	_side.anchor_left = 1.0
	_side.anchor_right = 1.0
	_side.anchor_top = 0.5
	_side.anchor_bottom = 0.5
	_side.offset_left = -326
	_side.offset_right = -16
	_side.offset_top = -170
	_side.grow_vertical = Control.GROW_DIRECTION_BOTH
	_side.add_theme_stylebox_override("panel", _sb(PANEL_BG, Color(1, 1, 1, 0.25), 2, 14, 10, 8))
	_side.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_side.visible = false
	_ui.add_child(_side)
	var sv := VBoxContainer.new()
	sv.add_theme_constant_override("separation", 4)
	_side.add_child(sv)
	_side_head = _lbl(sv, 17, Color(1, 0.92, 0.6), true, 5)
	for k in 5:
		var rp := PanelContainer.new()
		rp.mouse_filter = Control.MOUSE_FILTER_IGNORE
		sv.add_child(rp)
		var rv := VBoxContainer.new()
		rv.add_theme_constant_override("separation", 2)
		rp.add_child(rv)
		var rh := HBoxContainer.new()
		rh.add_theme_constant_override("separation", 8)
		rv.add_child(rh)
		var ch := _dot(rh, Color.WHITE, 16)
		var nm := _lbl(rh, 16, Color.WHITE, true, 4)
		nm.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		var co := _lbl(rh, 16, Color(1, 0.85, 0.3), true, 4)
		var ex := _lbl(rh, 14, Color(0.6, 1.0, 0.6), false, 4)
		ex.custom_minimum_size.x = 70
		ex.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
		var pb := Panel.new()
		pb.custom_minimum_size = Vector2(0, 5)
		pb.add_theme_stylebox_override("panel", _sb(Color(1, 1, 1, 0.15), Color(0, 0, 0, 0), 0, 3, 0, 0))
		pb.mouse_filter = Control.MOUSE_FILTER_IGNORE
		rv.add_child(pb)
		var pf := Panel.new()
		pf.anchor_bottom = 1.0
		pf.mouse_filter = Control.MOUSE_FILTER_IGNORE
		pb.add_child(pf)
		_rows.append([rp, ch, nm, co, ex, pb, pf])
	_side_foot = _lbl(sv, 13, Color(1, 1, 1, 0.75), false, 4)
	# --- bottom: the prompt line, then the build bar (gold, four kits, the cycle key).
	var pr := CenterContainer.new()
	pr.anchor_left = 0.0
	pr.anchor_right = 1.0
	pr.anchor_top = 1.0
	pr.anchor_bottom = 1.0
	pr.offset_top = -178
	pr.offset_bottom = -136
	pr.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ui.add_child(pr)
	var pp := PanelContainer.new()
	pp.add_theme_stylebox_override("panel", _sb(PANEL_BG, Color(1, 0.85, 0.3, 0.9), 2, 12, 16, 5))
	pp.mouse_filter = Control.MOUSE_FILTER_IGNORE
	pr.add_child(pp)
	_prompt_lbl = _lbl(pp, 19, Color(1, 0.96, 0.75), true, 0)
	_prompt_box = pr
	var bar := HBoxContainer.new()
	bar.anchor_left = 0.5
	bar.anchor_right = 0.5
	bar.anchor_top = 1.0
	bar.anchor_bottom = 1.0
	bar.offset_left = -440
	bar.offset_right = 440
	bar.offset_top = -128
	bar.offset_bottom = -38
	bar.alignment = BoxContainer.ALIGNMENT_CENTER
	bar.add_theme_constant_override("separation", 8)
	bar.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ui.add_child(bar)
	_bar = bar
	var gp := PanelContainer.new()
	gp.custom_minimum_size.x = 128
	gp.add_theme_stylebox_override("panel", _sb(PANEL_BG, Color(1, 0.85, 0.3, 0.8), 2, 14, 12, 4))
	gp.mouse_filter = Control.MOUSE_FILTER_IGNORE
	bar.add_child(gp)
	var gv := VBoxContainer.new()
	gv.alignment = BoxContainer.ALIGNMENT_CENTER
	gv.add_theme_constant_override("separation", -4)
	gp.add_child(gv)
	_gold_lbl = _lbl(gv, 40, Color(1, 0.85, 0.25), true, 8)
	_gold_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_inc_lbl = _lbl(gv, 14, Color(0.7, 1.0, 0.65), false, 4)
	_inc_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	for k in TOWERS.size():
		var tk: Dictionary = TOWERS[k]
		var cp := PanelContainer.new()
		cp.custom_minimum_size.x = 156
		cp.mouse_filter = Control.MOUSE_FILTER_IGNORE
		bar.add_child(cp)
		var cv := VBoxContainer.new()
		cv.add_theme_constant_override("separation", 1)
		cp.add_child(cv)
		var ch := HBoxContainer.new()
		ch.add_theme_constant_override("separation", 6)
		cv.add_child(ch)
		_dot(ch, TOWER_COL[k], 14)
		var nm := _lbl(ch, 15, Color.WHITE, true, 4)
		nm.text = tk.name
		var co := _lbl(cv, 22, Color(1, 0.85, 0.25), true, 5)
		var ro := _lbl(cv, 12, Color(1, 1, 1, 0.8), false, 3)
		ro.text = TOWER_ROLE[k]
		_cards.append([cp, co, nm, ro])
	var kp := PanelContainer.new()
	kp.add_theme_stylebox_override("panel", _sb(Color(PANEL_BG, 0.6), Color(0, 0, 0, 0), 0, 12, 8, 4))
	kp.mouse_filter = Control.MOUSE_FILTER_IGNORE
	bar.add_child(kp)
	var kv := VBoxContainer.new()
	kv.alignment = BoxContainer.ALIGNMENT_CENTER
	kp.add_child(kv)
	var cap := PanelContainer.new()
	cap.add_theme_stylebox_override("panel", _sb(Color(0.95, 0.93, 0.85), Color(0.2, 0.18, 0.25), 2, 8, 8, 1))
	cap.size_flags_horizontal = Control.SIZE_SHRINK_CENTER
	cap.mouse_filter = Control.MOUSE_FILTER_IGNORE
	kv.add_child(cap)
	_key_lbl = _lbl(cap, 18, Color(0.15, 0.12, 0.22), true, 0)
	_key_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	var nk := _lbl(kv, 12, Color(1, 1, 1, 0.8), false, 3)
	nk.text = "next kit"
	nk.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER


func _ui_vis(on: bool) -> void:
	if _ui != null:
		_ui.visible = on
	var h = game.hud if game != null else null
	if h != null and is_instance_valid(h) and h.get("_prompt") != null:
		h._prompt.modulate.a = 0.0 if on else 1.0   # our prompt pill shows that text instead


## Every frame on clients: show/hide and mirror the prompt line; the rest at 10 Hz.
func _ui_tick(dt: float, me) -> void:
	if _ui == null:
		return
	var h = game.hud
	var vis: bool = h != null and h.visible and not _cs.is_empty() and not OS.get_cmdline_user_args().has("--no-hud")
	if vis and (h._vote.visible or h._results.visible or h._intro.visible or h._picker.visible):
		vis = false
	if vis != _ui.visible:
		_ui_vis(vis)
	if not vis:
		return
	_prompt_lbl.text = h._prompt.text
	_prompt_box.visible = h._prompt.text != ""
	_ui_t -= dt
	if _ui_t > 0.0:
		return
	_ui_t = 0.1
	var tm: Array = _cs.get("team", [])
	for t in mini(2, tm.size()):
		var s := "income +%d" % int(tm[t][5])
		if int(tm[t][2]) > 0:
			s += "  ·  water x%d" % int(tm[t][2])
		_team_inc[t].text = s
	_wave_lbl.text = "WAVE %d in %ds" % [int(_cs.get("wave_n", 1)), int(_cs.get("wave_t", 0))]
	_party_tag.visible = bool(_cs.get("party", false))
	var fd: Array = _cs.get("feed", [])
	for i in _feed_box.get_child_count():
		var l: Label = _feed_box.get_child(i)
		l.visible = i < fd.size()
		if l.visible:
			l.text = str(fd[i][1])
			l.add_theme_color_override("font_color", (TEAM_COLORS[clampi(int(fd[i][0]), 0, 1)] as Color).lightened(0.55))
			l.modulate.a = 1.0 - i * 0.2
	var mine: Array = []
	if me != null and is_instance_valid(me):
		mine = _cs.me.get(me.peer_id, [])
	_bar.visible = not mine.is_empty()
	_yard.visible = not mine.is_empty()
	_side.visible = false
	if mine.is_empty():
		return
	var gold: int = mine[0]
	var L: int = mine[3]
	_gold_lbl.text = "$%d" % gold
	_inc_lbl.text = "+%d in %ds" % [int(mine[1]), int(_cs.inc_t)]
	_key_lbl.text = h.key_of("rotate")
	for k in _cards.size():
		var c: Array = _cards[k]
		var cost: int = TOWERS[k].cost[0]
		var sel: bool = int(mine[2]) == k
		var can := gold >= cost
		var bg := Color(0.24, 0.2, 0.36, 0.95) if sel else PANEL_BG
		var bd: Color = Color(1, 0.85, 0.25) if sel else Color(TOWER_COL[k], 0.6)
		(c[0] as PanelContainer).add_theme_stylebox_override("panel", _sb(bg, bd, 4 if sel else 2, 12, 10, 5))
		c[1].text = "$%d" % cost
		c[1].add_theme_color_override("font_color", Color(1, 0.85, 0.25) if can else Color(1, 0.4, 0.35))
		(c[0] as Control).modulate = Color(1, 1, 1, 1.0 if can else 0.5)
	# Your yard badge (red while pests are in or waiting at the gate).
	var lanes: Dictionary = _cs.lanes
	if lanes.has(L):
		var ln: Array = lanes[L]
		var inside: int = ln[2]
		var gate: int = ln[3]
		_yard_main.text = "YOUR YARD   %d pest%s" % [inside, "" if inside == 1 else "s"]
		var sub := "%d waiting at the gate" % gate
		var logs: Array = ln[4]
		if not logs.is_empty():
			sub += "\nlast: " + str(logs[0])
		_yard_sub.text = sub
		var hot := inside + gate > 0
		_yard.add_theme_stylebox_override("panel", _sb(Color(0.72, 0.12, 0.1, 0.9) if hot else PANEL_BG,
			Color(1, 0.8, 0.3) if hot else Color(1, 1, 1, 0.25), 3 if hot else 2, 12, 12, 6))
	# Send panel (on your team's patio) or HOA panel (at your team's HOA board).
	var t: int = me.team
	if t < 0 or t > 1 or t >= tm.size():
		return
	var pos: Vector3 = me.global_position
	var pl := _lane_at(pos.x)
	if pl >= 0 and pl / MAX_LANES == t and pos.z > GRID_BOT + 0.3 and pos.z < WALK_Z + 1.6:
		_side_sends(pl, gold, me)
	elif absf(pos.x - _f(t) * HOA_X) < 3.0 and pos.z > HOA_Z[0] - 2.5 and pos.z < HOA_Z[3] + 2.5:
		_side_hoa(t, gold, tm[t], me)


func _row(i: int, on: bool, chip: Color, nm: String, cost: String, extra: String, hi: bool, dim: bool, prog := -1.0) -> void:
	var r: Array = _rows[i]
	(r[0] as Control).visible = on
	if not on:
		return
	(r[1] as Panel).add_theme_stylebox_override("panel", _sb(chip, Color(0, 0, 0, 0.6), 2, 8, 0, 0))
	r[2].text = nm
	r[3].text = cost
	r[4].text = extra
	(r[0] as PanelContainer).add_theme_stylebox_override("panel", _sb(Color(1, 0.85, 0.25, 0.22) if hi else Color(1, 1, 1, 0.05),
		Color(1, 0.85, 0.25) if hi else Color(0, 0, 0, 0), 2 if hi else 0, 8, 8, 3))
	(r[0] as Control).modulate = Color(1, 1, 1, 0.5 if dim else 1.0)
	(r[5] as Control).visible = prog >= 0.0
	if prog >= 0.0:
		var f: Panel = r[6]
		f.anchor_right = clampf(prog, 0.0, 1.0)
		f.offset_right = 0
		f.add_theme_stylebox_override("panel", _sb(chip, Color(0, 0, 0, 0), 0, 3, 0, 0))


func _side_sends(L: int, gold: int, me) -> void:
	var lanes: Dictionary = _cs.lanes
	var target: int = (1 - L / MAX_LANES) * MAX_LANES + L % MAX_LANES
	_side.visible = true
	_side_head.text = "SEND PESTS into %s's yard" % (str(lanes[target][0]) if lanes.has(target) else "nobody")
	var on_k := -1
	for k in CREEPS.size():
		if _on(me, _pad_pos(L, k)):
			on_k = k
	for k in CREEPS.size():
		var u: Dictionary = CREEPS[k]
		var unl := int(_cs.unl[k])
		_row(k, true, CREEP_COL[k], "%d %s" % [u.n, PAD_NAMES[k]], "$%d" % u.cost,
			("in %d:%02d" % [unl / 60, unl % 60]) if unl > 0 else "+%d inc" % u.inc, k == on_k, unl > 0 or gold < u.cost)
	_side_foot.text = "Stand on a pad + %s. Sends raise your income." % game.hud.key_of("use")


func _side_hoa(t: int, gold: int, tm: Array, me) -> void:
	_side.visible = true
	_side_head.text = "%s HOA BOARD  ·  chip in $%d" % [TEAM_NAMES[t], mini(CHIP, gold)]
	var fund: Array = tm[4]
	var on_k := -1
	for k in 4:
		if _on(me, _hoa_pos(t, k)):
			on_k = k
	var lv: int = tm[2]
	if lv >= 3:
		_row(0, true, HOA_COL[0], "WATER PRESSURE", "MAX", "+45% dmg", on_k == 0, true, 1.0)
	else:
		_row(0, true, HOA_COL[0], "WATER PRESSURE %d" % (lv + 1), "$%d/%d" % [fund[0], PRESSURE_COST[lv]], "+15% dmg", on_k == 0, false, float(fund[0]) / PRESSURE_COST[lv])
	if int(tm[3]) >= FLAMINGO_MAX:
		_row(1, true, HOA_COL[1], "MORE FLAMINGOS", "FULL", "", on_k == 1, true, 1.0)
	else:
		_row(1, true, HOA_COL[1], "MORE FLAMINGOS", "$%d/%d" % [fund[1], FLAMINGO_COST], "+%d lives" % FLAMINGO_ADD, on_k == 1, false, float(fund[1]) / FLAMINGO_COST)
	var pu := int(_cs.party_unl)
	_row(2, true, HOA_COL[2], "BLOCK PARTY", "$%d/%d" % [fund[2], PARTY_COST], ("in %d:%02d" % [pu / 60, pu % 60]) if pu > 0 else "all yards", on_k == 2, pu > 0, float(fund[2]) / PARTY_COST)
	_row(3, true, HOA_COL[3], "HELP A NEIGHBOR", "$%d" % GIFT, "to poorest", on_k == 3, gold <= 0)
	_row(4, false, Color.WHITE, "", "", "", false, false)
	_side_foot.text = "Stand on a pad + %s. The whole team chips in." % game.hud.key_of("use")


func _client_state() -> Dictionary:
	var me := {}
	var lanes := {}
	for L in slots.size():
		var s = slots[L]
		if s == null:
			continue
		me[s.pid] = [int(s.gold), int(s.inc * (1.5 if _party else 1.0)), s.kit, L]
		lanes[L] = [_owner_name(L), s.pid, lane_n[L], lane_q[L].size(), lane_log[L].duplicate()]
	var tm: Array = []
	for t in 2:
		var inc := 0
		var cn := 0
		for L in range(t * MAX_LANES, (t + 1) * MAX_LANES):
			if slots[L] != null:
				inc += slots[L].inc
				cn += lane_n[L]
		tm.append([tlives[t], max_lives[t], pressure[t], flamingos_bought[t], hoa_fund[t].duplicate(), inc, cn])
	var unl: Array = []
	for k in CREEPS.size():
		unl.append(maxi(0, ceili(_unlock_at(k) - _clock)))
	return {"me": me, "lanes": lanes, "team": tm, "inc_t": ceili(_inc_t), "unl": unl, "pace": _pace, "party_unl": maxi(0, ceili(PARTY_AT_UNLOCK / _pace - _clock)),
		"wave_t": ceili(_wave_t), "wave_n": _wave_n + 1, "party": _party, "feed": feed.duplicate(true)}


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_state(d: Dictionary) -> void:
	_cs = d


## The generic HUD only gets the title, clock, banner and flamingo bars; the rest (team income,
## waves, gold, kits, sends, the feed) is our own client UI, fed by _client_state.
func hud() -> Dictionary:
	var lines: Array = []
	var center := _banner if _banner_t > 0.0 else ""
	var bars: Array = []
	for t in 2:
		bars.append({"text": "%s %d flamingos" % [TEAM_NAMES[t], tlives[t]], "v": float(tlives[t]) / maxf(1.0, float(max_lives[t])), "c": TEAM_COLORS[t]})
	return {"title": title, "timer": time_left, "lines": lines, "center": center, "bars": bars}


## The prompt pill above the build bar: only what {use} does right here (the panels show the rest).
func prompt_for(p) -> String:
	if _cs.is_empty() or p.team < 0:
		return ""
	var t: int = p.team
	var mine: Array = _cs.me.get(p.peer_id, [])
	if mine.is_empty():
		return "Helping out: {slap} pests in your team's yards"
	var gold: int = mine[0]
	var tm: Array = _cs.team[t]
	var pos: Vector3 = p.global_position
	for k in 4:
		if _on(p, _hoa_pos(t, k)):
			var fund: Array = tm[4]
			var give := mini(CHIP, gold)
			if gold <= 0:
				return "You're broke: wait for income"
			match k:
				0:
					if tm[2] >= 3:
						return "WATER PRESSURE is maxed (+45% tower damage)"
					return "[{use}] chip in $%d to WATER PRESSURE %d   ($%d / $%d)" % [give, tm[2] + 1, fund[0], PRESSURE_COST[tm[2]]]
				1:
					if tm[3] >= FLAMINGO_MAX:
						return "No room for more flamingos"
					return "[{use}] chip in $%d to MORE FLAMINGOS   ($%d / $%d)" % [give, fund[1], FLAMINGO_COST]
				2:
					if int(_cs.party_unl) > 0:
						return "BLOCK PARTY unlocks in %d s" % _cs.party_unl
					return "[{use}] chip in $%d to a BLOCK PARTY   ($%d / $%d)" % [give, fund[2], PARTY_COST]
				3:
					return "[{use}] HELP A NEIGHBOR: give $%d to your poorest teammate" % mini(GIFT, gold)
	var L := _lane_at(pos.x)
	if L >= 0 and L / MAX_LANES == t and pos.z > GRID_BOT:
		var target: int = (1 - t) * MAX_LANES + L % MAX_LANES
		var lanes: Dictionary = _cs.lanes
		for k in CREEPS.size():
			if _on(p, _pad_pos(L, k)):
				var u: Dictionary = CREEPS[k]
				if int(_cs.unl[k]) > 0:
					return "%s unlock in %d s" % [u.name, _cs.unl[k]]
				var tname: String = str(lanes[target][0]) if lanes.has(target) else "nobody"
				if gold < u.cost:
					return "Need $%d to send %s" % [u.cost, u.name]
				return "[{use}] SEND %d %s into %s's yard   ($%d, +%d income)" % [u.n, u.name, tname, u.cost, u.inc]
	var key := _front_key(pos, -p.global_basis.z)
	var kit: Dictionary = TOWERS[mine[2]]
	if key >= 0 and (key / N) / MAX_LANES == t:
		if _occ.has(key):
			var tw: Array = _occ[key]
			var tk: Dictionary = TOWERS[tw[2]]
			var lvl: int = tw[3]
			var own: bool = int(tw[4]) == p.peer_id
			var s := "%s lv%d" % [tk.name, lvl]
			if lvl < 3:
				s += ("   [{use}] upgrade ($%d)" if gold >= tk.cost[lvl] else "   upgrade needs $%d") % tk.cost[lvl]
			else:
				s += " (max)"
			if own:
				s += "   hold [{use}] sell"
			return s
		if not _cs.lanes.has(key / N):
			return ""
		if not _client_can_build(key):
			return "Can't build here: it would close the path"
		if gold < kit.cost[0]:
			return "Need $%d for a %s   ([{rotate}] next kit)" % [kit.cost[0], kit.name]
		return "[{use}] BUILD %s here   ($%d)" % [kit.name, kit.cost[0]]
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
## tltw_build:  the host walks into the yard and builds with {use}, {rotate} changes the kit.
## tltw_towers: a bot-style maze kills a stack of sends (and hoses hit drones, grills can't).
## tltw_send:   sends from a patio pad raise income and land in the yard across; a BLOCK PARTY fills every enemy yard.
## tltw_3v3:    a 3v3 bot match on a fast clock ends with a winning team.
## tltw_6v6:    perf with 12 yards.
## tltw_net:    bytes/s one client gets from the mode in a busy 3v3 (state, pests, deaths).

var _lab_done := false
var _lab_clk := 0.0
var _lab_phase := 0
var _lab_x := {}


func _lab_setup() -> void:
	if not Net.lab.begins_with("tltw"):
		return
	match Net.lab:
		"tltw_3v3":
			_autopilot = true
			_pace = 2.0
			time_left = MATCH_TIME / _pace
			_wave_t = FIRST_WAVE / _pace
			_inc_t = INCOME_T / _pace
		"tltw_net":
			_autopilot = true
			_pace = 2.0
			_wave_t = 5.0
		"tltw_6v6":
			_autopilot = true
			_pace = 4.0
			time_left = 90.0
			_wave_t = 2.0
		_:
			_quiet = true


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
		"tltw_3v3":
			if OS.has_environment("TLTW_DEBUG") and fmod(_clock * _pace, 30.0) < dt * _pace:
				var g: Array = []
				for x in slots:
					if x != null:
						g.append("%d/%d/%d" % [int(x.gold), x.inc, towers_in(x.L)])
				print("DBG %.1fmin lives=%s pests=%d leaks=%s kills=%s wave=%d  gold/inc/towers=%s" % [_clock * _pace / 60.0, tlives, creeps.size(), team_leaks, team_kills, _wave_n, " ".join(PackedStringArray(g))])
			if time_left <= 0.0 or _winner >= 0:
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
				lab_m["ok"] = _final_winner() >= 0 and tw[0] > 10 and tw[1] > 10 and team_kills[0] + team_kills[1] > 50
				_lab_done = true
				lab_report()
		"tltw_net":
			if _lab_clk < 20.0:
				_netb = 0
			elif _lab_clk >= 80.0:
				lab_m["bytes_s"] = int(_netb / (_lab_clk - 20.0))
				lab_m["pests"] = creeps.size()
				lab_m["towers"] = towers.size()
				lab_m["ok"] = creeps.size() > 10 and int(lab_m.bytes_s) < 16000
				_lab_finish()
		"tltw_6v6":
			lab_m["_n"] = lab_m.get("_n", 0) + 1
			if time_left <= 0.0:
				lab_m["avg_ms"] = float(lab_m.get("_us", 0)) / 1000.0 / maxf(1.0, float(lab_m._n))
				lab_m["yards"] = slots.filter(func(s): return s != null).size()
				lab_m["peak_pests"] = peak_creeps
				lab_m["ents"] = game.entities.size()
				lab_m["towers"] = towers.size()
				lab_m["snap_bytes"] = creeps.size() * 10
				lab_m["ok"] = slots.filter(func(s): return s != null).size() == 12 and peak_creeps > 50 and lab_m.avg_ms < 8.0
				_lab_done = true
				lab_report()


## tltw_net: what one client receives from the mode (state + pests + deaths), bytes/s (labs only).
var _netb := 0


func _nb(args: Array) -> void:
	if Net.lab == "tltw_net":
		_netb += var_to_bytes(args).size()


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


func _lab_build(host) -> void:
	if host == null:
		return
	var s: Dictionary = _host_slot()
	var L: int = s.L
	match _lab_phase:
		0:
			if _lab_clk > 0.6:
				_lab_phase = 1
				respawn(host, Vector3(_lane_x(L), 1.2, GRID_BOT + 1.2))
				_lab_x["gold0"] = s.gold
				lab_run([[0.6, Vector2(0, -1), 0, "walk"], [0.3, Vector2.ZERO, 0, "stop"], [0.15, Vector2.ZERO, 8, "use"], [0.3, Vector2.ZERO, 0, "rel"],
					[0.15, Vector2.ZERO, 64, "kit"], [0.2, Vector2.ZERO, 0, "rel2"],
					[0.5, Vector2(1, 0), 0, "side"], [0.25, Vector2(0, -1), 0, "face"], [0.3, Vector2.ZERO, 0, "stop2"], [0.15, Vector2.ZERO, 8, "use2"], [0.4, Vector2.ZERO, 0, "rel3"],
					[0.0, Vector2.ZERO, 0, "end"]])
		1:
			var lbl := lab_tick(1.0 / 60.0) if not lab_tl.is_empty() else "end"
			if lbl == "end" or lab_tl.is_empty():
				_lab_phase = 2
				var kinds: Array = []
				for key in towers:
					kinds.append(TOWERS[towers[key].k].id)
				lab_m["towers"] = towers.size()
				lab_m["kinds"] = kinds
				lab_m["kit"] = TOWERS[s.kit].id
				lab_m["spent"] = int(_lab_x.gold0 - s.gold)
				lab_m["ok"] = towers.size() == 2 and kinds.has("hose") and kinds.has("sprinkler")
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


func _lab_send(host) -> void:
	if host == null:
		return
	var s: Dictionary = _host_slot()
	var L: int = s.L
	var e: int = (1 - L / MAX_LANES) * MAX_LANES + L % MAX_LANES
	match _lab_phase:
		0:
			if _lab_clk > 0.6:
				_lab_phase = 1
				s.gold = 500.0
				_lab_x["inc0"] = s.inc
				respawn(host, _pad_pos(L, 1) + Vector3(0, 1.2, 0))
				lab_run([[0.4, Vector2.ZERO, 0, "settle"], [0.15, Vector2.ZERO, 8, "send"], [0.2, Vector2.ZERO, 0, "rel"], [0.15, Vector2.ZERO, 8, "send2"], [0.3, Vector2.ZERO, 0, "rel2"], [0.0, Vector2.ZERO, 0, "end"]])
		1:
			var lbl := lab_tick(1.0 / 60.0) if not lab_tl.is_empty() else "end"
			if lbl == "end" or lab_tl.is_empty():
				_lab_phase = 2
				lab_m["income_before"] = _lab_x.inc0
				lab_m["income_after"] = s.inc
				lab_m["queued_across"] = lane_q[e].size() + lane_n[e]
				lab_m["gold_left"] = int(s.gold)
				lab_m["log"] = lane_log[e].duplicate()
				# Block party: the host chips in from the HOA pad, teammates cover the rest.
				_clock = maxf(_clock, PARTY_AT_UNLOCK + 1.0)
				respawn(host, _hoa_pos(L / MAX_LANES, 2) + Vector3(0, 1.2, 0))
				_lab_x["inc1"] = s.inc
				lab_run([[0.4, Vector2.ZERO, 0, "settle"], [0.15, Vector2.ZERO, 8, "chip"], [0.3, Vector2.ZERO, 0, "rel"], [0.0, Vector2.ZERO, 0, "end"]])
		2:
			var lbl := lab_tick(1.0 / 60.0) if not lab_tl.is_empty() else "end"
			if lbl == "end" or lab_tl.is_empty():
				_lab_phase = 3
				var t: int = L / MAX_LANES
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
				lab_m["ok"] = lab_m.income_after == lab_m.income_before + 4 and lab_m.queued_across == 4 and lab_m.party_chip == CHIP \
					and filled == team_size and lab_m.host_income_party >= 1
				_lab_finish()
