extends "res://scripts/modes/round_mode.gd"
## PATIO PANIC: a backyard deck of coloured boards over the pool. Dad calls a colour, every board that isn't
## that colour shakes, flashes and drops into the water. In the water = out for the round. Calls speed up,
## dropped boards come back (in new colours). Last one standing wins the round, best of 3. Brief: jobs/patio_panic.md.
##
## Builder's notes (2026-11-28)
## - The boards are kinematic entities spawned per round (server); the deck size follows the player count
##   (5x5 boards for 2-3 players up to 8x8 for 10-12). Board states: 0 up, 1 shaking (warning), 2 falling,
##   3 down (in the water), 4 rising. A board is re-spawned in a new colour while it's under water.
## - The call cycle: calm -> warn (call shown on the 4 corner flags + HUD + big announce, other boards shake
##   and flash) -> drop -> rise -> calm. What to tune: warn_time() / calm_time() (they shrink per call),
##   DOWN_HOLD, RISE, and colours_now() (the palette grows from 4 to 6 colours, so safe boards get scarcer).
##   Later calls prefer the scarcest colour, so the safe ground shrinks and shoving decides it.
## - Out = player centre below OUT_Y (in the water) or outside the pool. An invisible wall on the pool rim
##   keeps the soaked on the lounge and the living on the deck.
## - The shove is a light bump here (playtest: the stock slap ruined it). on_slap() takes back the stock slap
##   (6 m/s + hop and a 0.8 s knockdown, ~4 m) and gives a short BUMP_V glide with no knockdown, ~1.1 m. A bump never
##   carries anyone past the deck edge: near the edge its outward part is dropped (shaking boards still count).
## - Labs: pp_call (standing on the called colour survives, the other board drops and its player is out,
##   only non-called boards drop, all come back), pp_match (8 bots, a whole match ends with a winner),
##   pp_shove (bump distance, no knockdown, an outward bump at the deck edge keeps you dry).
## - Unfinished / ideas: there is no Dad model yet (the lifeguard chair is empty, the flags do the calling);
##   soaked players just watch from the lounge (a pool noodle to bonk the survivors would be fun).

const META := {
	"id": "patio_panic",
	"name": "PATIO PANIC",
	"type": "Free-for-all",
	"quick": true,
	"players": [2, 12],
	"author": "Claude",
	"card": {
		"goal": "Stand on the colour that's called. Everything else drops into the pool. Last one dry wins the round. Best of 3.",
		"how": [
			"Watch the corner flags: get onto a board of that colour before the others stop shaking and drop.",
			"{slap} gives a light bump: nudge someone a step off the safe board. {sprint} when the safe colour is far away.",
			"Calls come faster and the colours get scarcer. Dropped boards come back in new colours.",
		],
		"tip": "There's always room on the blue boards. Until you get there.",
		"team": "Free-for-all",
	},
	"shot_cam": "0,15,15,0,-1,0",
	"labs": ["pp_call", "pp_match", "pp_shove"],
}

const T := 2.0               # board size
const BOARD_H := 0.25
const POOL_H := 9.6          # half size of the pool (fixed; the deck is at most 8 boards = 16 m)
const WATER_Y := -1.3
const FLOOR_Y := -3.2
const DOWN_Y := -3.8         # where dropped boards wait (under the water)
const OUT_Y := -0.4          # player centre below this = in the water
const DOWN_HOLD := 1.8       # how long the dropped boards stay down
const RISE := 1.1
const FALL_G := 16.0         # boards fall faster than people, so you drop off them
const OUT_DELAY := 1.0       # splash, then you're sent to the lounge
const LOUNGE := Vector3(0, 0.0, POOL_H + 4.0)
const COLS := [
	["RED", Color(0.92, 0.2, 0.18)], ["BLUE", Color(0.2, 0.45, 0.98)], ["GREEN", Color(0.25, 0.78, 0.3)],
	["PURPLE", Color(0.62, 0.3, 0.88)], ["PINK", Color(1.0, 0.45, 0.72)], ["WHITE", Color(0.96, 0.96, 0.93)],
]
const SLAP_V := 6.0           # the stock slap in player.gd _slap(): facing * 6 + up * 2.5 (m/s), knock 0.8 s
const SLAP_UP := 2.5
const BUMP_V := 5.5           # our light bump instead: a short glide that starts at this speed (m/s) ...
const BUMP_T := 0.7           # ... and eases to nothing over this long: about 1.2 m, no knockdown
const BUMP_UP := 1.0          # a little hop (m/s), for the feel
const EDGE_KEEP := 0.5        # a bump never carries you closer than this to the deck edge
const IDLE_FLAG := Color(0.3, 0.3, 0.32)
const BOT_NAMES := ["Noodle", "Floatie", "Cannonball", "Chlorine", "Lifeguard", "Belly Flop", "Sunscreen", "Goggles", "Splash", "Towel", "Deep End"]

var grid := 6
var tiles: Array = []        # kinematic entities
var tcol: Array = []         # colour index per board
var tstate: Array = []       # 0 up, 1 shaking, 2 falling, 3 down, 4 rising
var tt: Array = []           # time in state
var flags: Array = []        # the 4 corner flags (kinematic)
var call_col := -1
var cyc := "calm"
var cyc_t := 0.0
var calls := 0
var _clock := 0.0
var out := {}                # pid -> true
var _pending := {}           # pid -> seconds until sent to the lounge
var _fell_now: Array = []
var last_shove := {}         # victim -> [shover, clock]
var shoves_in := {}          # pid -> people shoved into the pool (match)
var survived := {}           # pid -> calls survived (match)
var first_in := {}           # pid -> times first in the pool
var my_bots: Array = []
var _bt := 0.0
var _round_lens: Array = []
var _timeouts: Array = []
var _calls_total := 0
var _outs_total := 0
var _lab_a := -1
var _lab_b := -1
var _lab_inp := {}
var _bumps := {}             # pid -> [direction, seconds]: a light bump in progress


func _init() -> void:
	round_time = 60.0
	cam_dist = 13.0
	cam_pitch = -42.0
	spawn_center = Vector3(0, 1.0, 0)
	kill_y = -8.0


# ------------------------------------------------------------------ level (every computer)

func build_static() -> void:
	wall_in(Vector3(-60, -8, -60), Vector3(60, 0, 60), 55.0)   # hard walls (playtest 2026-11-28); the pool stays inside
	var outer := POOL_H + 0.8
	# The yard around the pool (four slabs, leaving the pool hole) and the stone coping.
	var yard := 60.0
	Build.box(self, Vector3(yard * 2, 1, yard - outer), Vector3(0, -0.5, -(outer + (yard - outer) * 0.5)), GRASS)
	Build.box(self, Vector3(yard * 2, 1, yard - outer), Vector3(0, -0.5, outer + (yard - outer) * 0.5), GRASS)
	Build.box(self, Vector3(yard - outer, 1, outer * 2), Vector3(-(outer + (yard - outer) * 0.5), -0.5, 0), GRASS)
	Build.box(self, Vector3(yard - outer, 1, outer * 2), Vector3(outer + (yard - outer) * 0.5, -0.5, 0), GRASS)
	var stone := Color(0.85, 0.82, 0.75)
	for s in [-1.0, 1.0]:
		Build.box(self, Vector3(outer * 2, 0.3, 0.8), Vector3(0, -0.12, s * (POOL_H + 0.4)), stone)
		Build.box(self, Vector3(0.8, 0.3, POOL_H * 2), Vector3(s * (POOL_H + 0.4), -0.12, 0), stone)
	_scenery()
	# The pool: tiled basin, see-through water (no collider), floor.
	var tile_c := Color(0.55, 0.8, 0.9)
	Build.box(self, Vector3(POOL_H * 2, 0.4, POOL_H * 2), Vector3(0, FLOOR_Y - 0.2, 0), tile_c)
	for s in [-1.0, 1.0]:
		Build.box(self, Vector3(POOL_H * 2, -FLOOR_Y, 0.2), Vector3(0, FLOOR_Y * 0.5, s * (POOL_H + 0.1)), tile_c, Vector3.ZERO, false)
		Build.box(self, Vector3(0.2, -FLOOR_Y, POOL_H * 2), Vector3(s * (POOL_H + 0.1), FLOOR_Y * 0.5, 0), tile_c, Vector3.ZERO, false)
	Build.box(self, Vector3(POOL_H * 2, WATER_Y - FLOOR_Y, POOL_H * 2), Vector3(0, (WATER_Y + FLOOR_Y) * 0.5, 0), Color(0.35, 0.7, 1.0, 0.55), Vector3.ZERO, false)
	# Deck posts standing in the water (looks only).
	for x in [-4.0, 0.0, 4.0]:
		for z in [-4.0, 0.0, 4.0]:
			Build.cyl(self, 0.12, -FLOOR_Y - 0.3, Vector3(x, (FLOOR_Y - 0.3) * 0.5, z), WOOD, Vector3.ZERO, false)
	# Invisible rim wall: the soaked can't get back on, the living can't hop out.
	for s in [-1.0, 1.0]:
		Build.collider(self, Vector3(POOL_H * 2 + 1.0, 8.0, 0.4), Vector3(0, 0.8, s * (POOL_H + 0.25)))
		Build.collider(self, Vector3(0.4, 8.0, POOL_H * 2 + 1.0), Vector3(s * (POOL_H + 0.25), 0.8, 0))
	# Corner flagpoles (the flags are kinematic, they show the call).
	for c in _flag_spots():
		Build.cyl(self, 0.09, 5.0, Vector3(c.x, 2.5, c.z), Color(0.9, 0.9, 0.92))
		Build.cyl(self, 0.14, 0.14, Vector3(c.x, 5.07, c.z), Color(0.95, 0.75, 0.2), Vector3.ZERO, false)
	# Dad's lifeguard chair at the north end.
	var lg := Vector3(0, 0, -(POOL_H + 2.2))
	var white := Color(0.96, 0.96, 0.96)
	for x in [-0.6, 0.6]:
		for z in [-0.4, 0.4]:
			Build.box(self, Vector3(0.12, 2.4, 0.12), lg + Vector3(x, 1.2, z), white)
	Build.box(self, Vector3(1.5, 0.12, 1.0), lg + Vector3(0, 2.4, 0), Color(0.9, 0.25, 0.2))
	Build.box(self, Vector3(1.5, 1.0, 0.1), lg + Vector3(0, 2.95, -0.45), Color(0.9, 0.25, 0.2))
	for k in 4:
		Build.box(self, Vector3(1.3, 0.06, 0.12), lg + Vector3(0, 0.45 + k * 0.5, 0.55), white)
	Build.board(self, "PATIO PANIC", lg + Vector3(-4.5, 0, 0.5), 0.0, 56)
	Build.board(self, "NO RUNNING", lg + Vector3(4.5, 0, 0.5), 0.0, 40)
	# The lounge where the soaked drip dry.
	Build.box(self, Vector3(12, 0.25, 3.6), LOUNGE + Vector3(0, 0.12, 0.6), WOOD)
	Build.board(self, "DRIP DRY", LOUNGE + Vector3(0, 0.25, 2.3), 0.0, 40)
	for x in [-4.5, -1.5, 1.5, 4.5]:
		Build.model(self, "furniture/loungeChair", LOUNGE + Vector3(x, 0.25, 1.2), Vector3(0.9, 0, 0), 180.0)


## Houses and trees around the yard. (Build.surround lays a lawn over the whole area, which would cover the pool.)
func _scenery() -> void:
	if Net.dedicated:
		return
	var rng := RandomNumberGenerator.new()
	rng.seed = 11
	Build.Models.no_ink = true
	for sd in [[Vector3(0, 0, -1), Vector3(1, 0, 0), 0.0], [Vector3(-1, 0, 0), Vector3(0, 0, 1), 90.0], [Vector3(1, 0, 0), Vector3(0, 0, 1), -90.0]]:
		var o: Vector3 = sd[0]
		var along: Vector3 = sd[1]
		var t := -32.0
		while t <= 32.0:
			if rng.randf() < 0.85:
				Build.model(self, "suburban/" + Build.HOUSES[rng.randi() % Build.HOUSES.size()], o * 30.0 + along * t, Vector3(rng.randf_range(11, 14), 0, 0), sd[2])
			Build.model(self, Build.TREES[rng.randi() % Build.TREES.size()], o * 19.0 + along * (t + 8.0 + rng.randf_range(-2, 2)),
				Vector3(0, rng.randf_range(5.0, 8.0), 0), rng.randf() * 360.0)
			for k in 2:
				Build.model(self, Build.BUSHES[rng.randi() % Build.BUSHES.size()], o * rng.randf_range(12.5, 14.5) + along * (t + rng.randf_range(-6, 6)),
					Vector3(0, rng.randf_range(0.6, 1.3), 0), rng.randf() * 360.0)
			t += 16.0
	Build.Models.no_ink = false


func _flag_spots() -> Array:
	var c := POOL_H + 1.2
	return [Vector3(-c, 0, -c), Vector3(c, 0, -c), Vector3(-c, 0, c), Vector3(c, 0, c)]


# ------------------------------------------------------------------ rounds (server)

func _grid_for(n: int) -> int:
	if n <= 3:
		return 5
	if n <= 6:
		return 6
	if n <= 9:
		return 7
	return 8


## Players about to play (the host may not have its body yet when round 1 is set up).
func _headcount() -> int:
	return maxi(players().size(), Net.players.size())


func _tile_pos(i: int) -> Vector3:
	var gx := i % grid
	var gz := i / grid
	var o := (grid - 1) * 0.5
	return Vector3((gx - o) * T, -BOARD_H * 0.5, (gz - o) * T)


func _tile_at(p: Vector3) -> int:
	var o := grid * T * 0.5
	var gx := int(floor((p.x + o) / T))
	var gz := int(floor((p.z + o) / T))
	if gx < 0 or gz < 0 or gx >= grid or gz >= grid:
		return -1
	return gz * grid + gx


func _board_parts(ci: int) -> Array:
	var c: Color = COLS[ci][1]
	var line := c.darkened(0.35)
	var parts: Array = [{"size": Vector3(T - 0.08, BOARD_H, T - 0.08), "color": c}]
	for k in 3:
		parts.append({"size": Vector3(T - 0.12, 0.02, 0.05), "offset": Vector3(0, BOARD_H * 0.5 + 0.005, -0.48 + k * 0.48), "color": line, "nocol": true})
	return parts


func round_spawn(_pid: int, i: int) -> Vector3:
	var n := maxi(players().size(), 1)
	var g := _grid_for(_headcount())
	var r := (g - 1) * T * 0.32
	var a := TAU * i / n + 0.4
	return Vector3(cos(a) * r, 1.0, sin(a) * r)


func setup_round(n: int) -> void:
	if Net.lab == "pp_match" and n == 1 and my_bots.is_empty():
		_spawn_my_bots(7)
	elif Net.lab in ["pp_call", "pp_shove"] and n == 1 and my_bots.is_empty():
		_spawn_my_bots(1)
	for e in tiles + flags:
		if e != null and is_instance_valid(e):
			game.despawn(e.eid)
	tiles = []
	tcol = []
	tstate = []
	tt = []
	flags = []
	grid = _grid_for(_headcount())
	var cols := colours_now(0)
	var bag: Array = []
	for i in grid * grid:
		bag.append(i % cols)
	bag.shuffle()
	for i in grid * grid:
		tcol.append(bag[i])
		tstate.append(0)
		tt.append(0.0)
		tiles.append(game.spawn("kinematic", Transform3D(Basis(), _tile_pos(i)), {"parts": _board_parts(bag[i])}))
	_set_flags(-1)
	call_col = -1
	cyc = "calm"
	cyc_t = 1.5
	calls = 0
	_clock = 0.0
	out.clear()
	_pending.clear()
	last_shove.clear()
	_bumps.clear()
	for p in players():
		p.eliminated = false
	if Net.lab == "pp_call":
		round_time = 999.0
		_lab_a = grid + 1
		for i in tiles.size():
			var d := _tile_pos(i).distance_to(_tile_pos(_lab_a))
			if tcol[i] != tcol[_lab_a] and d > 2.5 * T:
				_lab_b = i
				break
		cyc_t = 3.0   # the host and the bot are placed on their boards when the round starts (round_tick)
	if Net.lab == "pp_shove":
		round_time = 999.0
		cyc_t = 999.0   # no calls: the deck stays up while we measure bumps
	game.announce("ROUND %d: WATCH THE FLAGS" % n, true)


func _set_flags(ci: int) -> void:
	for e in flags:
		if e != null and is_instance_valid(e):
			game.despawn(e.eid)
	flags = []
	var c: Color = IDLE_FLAG if ci < 0 else COLS[ci][1]
	for s in _flag_spots():
		var yaw := atan2(-s.x, -s.z)   # the flag faces the pool
		var xf := Transform3D(Basis(Vector3.UP, yaw), Vector3(s.x, 4.3, s.z))
		flags.append(game.spawn("kinematic", xf, {"parts": [
			{"size": Vector3(2.2, 1.4, 0.08), "offset": Vector3(1.15, 0, 0), "color": c, "nocol": true}]}))


## Colours in play: 4, then a new one every 3 calls, up to 6.
func colours_now(k: int) -> int:
	return mini(4 + k / 3, COLS.size())


func warn_time(k: int) -> float:
	return maxf(1.35, 3.0 - 0.2 * k)


func calm_time(k: int) -> float:
	return maxf(0.7, 2.2 - 0.18 * k)


func _pick_call() -> int:
	var cols := colours_now(calls)
	var count: Array = []
	for c in cols:
		count.append(0)
	for i in tiles.size():
		if tcol[i] < cols:
			count[tcol[i]] += 1
	var opts: Array = []
	for c in cols:
		if count[c] >= 1 and c != call_col:
			opts.append(c)
	if opts.is_empty():
		return tcol[0]
	if calls >= 2:
		# later calls: one of the two scarcest colours
		opts.sort_custom(func(a, b): return count[a] < count[b])
		opts = opts.slice(0, mini(2, opts.size()))
	return opts[randi() % opts.size()]


func server_tick(dt: float) -> void:
	_bt += dt
	for pid in my_bots:
		game.inputs[pid] = bot_input(pid, _bt) if Net.lab != "pp_call" else {"m": Vector2.ZERO, "b": 0}
	if Net.lab == "pp_match":
		game.inputs[1] = bot_input(1, _bt)
	elif Net.lab == "pp_call":
		game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
	elif Net.lab == "pp_shove":
		for pid in my_bots:
			game.inputs[pid] = {"m": Vector2.ZERO, "b": 0}
		game.inputs[1] = _lab_inp if not _lab_inp.is_empty() else {"m": Vector2.ZERO, "b": 0}
	super.server_tick(dt)
	_tiles_tick(dt)
	_bump_tick(dt)
	_pending_tick(dt)


func round_tick(dt: float) -> void:
	_clock += dt
	_fell_now.clear()
	_cycle_tick(dt)
	_out_tick()
	if Net.lab == "pp_call":
		_lab_call_tick()
		return
	if Net.lab == "pp_shove":
		_lab_shove_tick(dt)
		return
	var alive := alive_ids()
	var n := players().size()
	if n >= 2 and alive.size() <= 1:
		_round_lens.append(snappedf(_clock, 0.1))
		end_round(alive if not alive.is_empty() else _fell_now.duplicate())
	elif n == 1 and alive.is_empty():
		_round_lens.append(snappedf(_clock, 0.1))
		end_round([])


func _cycle_tick(dt: float) -> void:
	cyc_t -= dt
	if cyc_t > 0.0:
		return
	match cyc:
		"calm":
			call_col = _pick_call()
			if Net.lab == "pp_call":
				call_col = tcol[_lab_a]
			for i in tiles.size():
				if tstate[i] == 0 and tcol[i] != call_col:
					tstate[i] = 1
					tt[i] = 0.0
			_set_flags(call_col)
			game.announce("%s!" % COLS[call_col][0], true)
			cyc = "warn"
			cyc_t = warn_time(calls)
			_calls_total += 1
		"warn":
			var k := 0
			for i in tiles.size():
				if tstate[i] == 1:
					tstate[i] = 2
					tt[i] = 0.0
					_flag(i, false)
					k += 1
					if k % 4 == 1:
						game.fx("splash", Vector3(_tile_pos(i).x, WATER_Y + 0.2, _tile_pos(i).z), 1.6)
			cyc = "drop"
			cyc_t = DOWN_HOLD + 0.5
		"drop":
			for i in tiles.size():
				if tstate[i] == 3:
					tstate[i] = 4
					tt[i] = 0.0
			cyc = "rise"
			cyc_t = RISE + 0.1
		"rise":
			for pid in alive_ids():
				survived[pid] = survived.get(pid, 0) + 1
			calls += 1
			call_col = -1
			_set_flags(-1)
			cyc = "calm"
			cyc_t = calm_time(calls)
			if calls == 6:
				game.announce("FASTER!", false)


func _tiles_tick(dt: float) -> void:
	for i in tiles.size():
		var e = tiles[i]
		if e == null or not is_instance_valid(e):
			continue
		var base := _tile_pos(i)
		match tstate[i]:
			1:
				tt[i] += dt
				var k := clampf(tt[i] / warn_time(calls), 0.0, 1.0)
				var jit := Vector3(sin(_bt * 57.0 + i * 1.3), 0, cos(_bt * 49.0 + i * 2.1)) * (0.02 + 0.05 * k)
				var tilt := Basis.from_euler(Vector3(sin(_bt * 41.0 + i) * 0.05 * k, 0, cos(_bt * 37.0 + i) * 0.05 * k))
				e.global_transform = Transform3D(tilt, base + jit + Vector3.DOWN * 0.08 * k)
				_flag(i, fmod(tt[i] * (2.5 + 5.0 * k) + i * 0.37, 1.0) < 0.22)   # short blinks: the true colour stays readable
			2:
				tt[i] += dt
				var y: float = base.y - 0.08 - 0.5 * FALL_G * tt[i] * tt[i]
				if y <= DOWN_Y:
					_reskin(i, randi() % colours_now(calls + 1), Vector3(base.x, DOWN_Y, base.z))
					tstate[i] = 3
				else:
					e.global_transform = Transform3D(Basis.from_euler(Vector3(0.15 * tt[i], 0, 0.1 * tt[i])), Vector3(base.x, y, base.z))
			4:
				tt[i] += dt
				var k := smoothstep(0.0, 1.0, clampf(tt[i] / RISE, 0.0, 1.0))
				e.global_transform = Transform3D(Basis(), Vector3(base.x, lerpf(DOWN_Y, base.y, k), base.z))
				if tt[i] >= RISE:
					tstate[i] = 0
					e.global_transform = Transform3D(Basis(), base)
	if phase != "play" and cyc != "calm":
		_reset_boards()


## Between rounds (or when the round ends mid-call), put everything back up.
func _reset_boards() -> void:
	for i in tiles.size():
		if tstate[i] == 1:
			tstate[i] = 0
			_flag(i, false)
			tiles[i].global_transform = Transform3D(Basis(), _tile_pos(i))
		elif tstate[i] == 3:
			tstate[i] = 4
			tt[i] = 0.0
	cyc = "calm"
	call_col = -1
	_set_flags(-1)


func _flag(i: int, on: bool) -> void:
	var e = tiles[i]
	if e == null or not is_instance_valid(e):
		return
	var f := 1 if on else 0
	if e.net_flags != f:
		e.net_flags = f
		if not Net.dedicated:
			e._tint()


func _reskin(i: int, ci: int, pos: Vector3) -> void:
	if tiles[i] != null and is_instance_valid(tiles[i]):
		game.despawn(tiles[i].eid)
	tcol[i] = ci
	tiles[i] = game.spawn("kinematic", Transform3D(Basis(), pos), {"parts": _board_parts(ci)})


func _pending_tick(dt: float) -> void:
	for pid in _pending.keys():
		_pending[pid] -= dt
		if _pending[pid] <= 0.0:
			_pending.erase(pid)
			var p = game.players_by_peer.get(pid)
			if p != null and is_instance_valid(p):
				_to_lounge(p)


func _to_lounge(p) -> void:
	respawn(p, LOUNGE + Vector3(randf_range(-5.0, 5.0), 1.4, randf_range(-0.4, 1.0)))
	p.eliminated = true


func _out_tick() -> void:
	for p in players():
		var pid: int = p.peer_id
		if out.has(pid):
			continue
		var pos: Vector3 = p.global_position
		if pos.y < OUT_Y or absf(pos.x) > POOL_H + 0.6 or absf(pos.z) > POOL_H + 0.6:
			_splash_out(p)


func _splash_out(p) -> void:
	var pid: int = p.peer_id
	out[pid] = true
	_fell_now.append(pid)
	_outs_total += 1
	_pending[pid] = OUT_DELAY
	game.fx("splash", Vector3(p.global_position.x, WATER_Y + 0.2, p.global_position.z), 1.4)
	if out.size() == 1 and players().size() >= 3:
		first_in[pid] = first_in.get(pid, 0) + 1
	var by := ""
	var sh: Array = last_shove.get(pid, [0, -100.0])
	if _clock - float(sh[1]) < 2.5 and int(sh[0]) != pid and int(sh[0]) != 0:
		shoves_in[int(sh[0])] = shoves_in.get(int(sh[0]), 0) + 1
		by = " (shoved by %s!)" % pname_of(int(sh[0]))
	var left := alive_ids().size()
	game.announce("SPLASH! %s is in the pool%s%s" % [pname_of(pid), by, ("  ·  %d left" % left) if left > 1 else ""], left <= 2)


func alive_ids() -> Array:
	var ids: Array = []
	for p in players():
		if not out.has(p.peer_id):
			ids.append(p.peer_id)
	return ids


## In the water = muffled voice (then ghost from the lounge, like any out player).
func voice_fx(pid: int) -> String:
	var p = game.players_by_peer.get(pid)
	if p != null and is_instance_valid(p):
		var pos: Vector3 = p.global_position
		if pos.y < OUT_Y and absf(pos.x) < POOL_H and absf(pos.z) < POOL_H:
			return "muffled"
	return super(pid)


func timeout_winners() -> Array:
	_round_lens.append(snappedf(_clock, 0.1))
	_timeouts.append(alive_ids().size())
	return alive_ids()   # everyone still dry shares the round


func on_player_fell(p) -> void:
	if phase == "play" and not out.has(p.peer_id):
		out[p.peer_id] = true
	_to_lounge(p)


func on_player_spawned(p) -> void:
	if round_n > 0 and phase == "play":
		out[p.peer_id] = true
		_to_lounge(p)   # joined mid-round: watch this one


func on_slap(a, b) -> void:
	if a != null and b != null and b.get("peer_id") != null:
		last_shove[b.peer_id] = [a.peer_id, _clock]
		_light_bump(a, b)


## Swap the stock slap (player.gd: big shove + knockdown) for a light bump: take its impulse back,
## stand them up again and start a short glide (_bump_tick) that stops short of the deck edge.
## (A one-off impulse is eaten by the walking grip in a few frames, so the glide is held for BUMP_T.)
func _light_bump(a, b) -> void:
	var dir: Vector3 = a.facing
	dir.y = 0.0
	if dir.length() < 0.01:
		return
	dir = dir.normalized()
	b.apply_central_impulse(-(dir * SLAP_V + Vector3.UP * SLAP_UP) * b.mass)
	b.apply_central_impulse(Vector3.UP * BUMP_UP * b.mass)
	b.knocked = 0.0
	_bumps[b.peer_id] = [dir, 0.0]


func _bump_tick(dt: float) -> void:
	var lim := grid * T * 0.5 - EDGE_KEEP
	for pid in _bumps.keys():
		var p = game.players_by_peer.get(pid)
		var bt: float = _bumps[pid][1] + dt
		if p == null or not is_instance_valid(p) or bt >= BUMP_T or out.has(pid):
			_bumps.erase(pid)
			continue
		_bumps[pid][1] = bt
		var dir: Vector3 = _bumps[pid][0]
		var pos: Vector3 = p.global_position
		var v: Vector3 = p.linear_velocity
		var want := BUMP_V * (1.0 - bt / BUMP_T)
		for ax in [0, 2]:   # x, z: glide along, but never out past the deck edge
			if absf(pos[ax]) > lim - 0.05 and signf(dir[ax]) == signf(pos[ax]):
				if signf(v[ax]) == signf(pos[ax]):
					v[ax] = 0.0
				continue
			var w: float = dir[ax] * want
			if absf(w) > absf(v[ax]) or signf(w) != signf(v[ax]):
				v[ax] = w
		p.linear_velocity = v


# ------------------------------------------------------------------ HUD, prompts, results

func round_lines() -> Array:
	if phase != "play":
		return []
	var c := "CALL: %s" % COLS[call_col][0] if call_col >= 0 else "Wait for the call..."
	return [c, "On deck: %d of %d" % [alive_ids().size(), players().size()]]


func prompt_for(player) -> String:
	if int(player.net_flags) & 8:
		return "Splash! Drip dry on the lounge. You're back next round."
	return "Get on the colour on the flags  ·  {slap} bumps people"


func extra_results() -> Array:
	var lines: Array = []
	award(lines, shoves_in, "Deck bully: %s (%d people shoved in the pool)")
	award(lines, survived, "Board certified: %s (%d calls survived)")
	award(lines, first_in, "First in the pool: %s (%d times)", "shame")
	return lines


# ------------------------------------------------------------------ bots

func _hash01(a: float) -> float:
	return fmod(absf(sin(a) * 43758.5453), 1.0)


func bot_input(pid: int, t: float) -> Dictionary:
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p):
		return {}
	if out.has(pid) or phase != "play" or tiles.is_empty():
		var idle := Vector2(sin(t * 0.5 + pid), cos(t * 0.4 + pid)) * 0.2 if phase != "play" else Vector2.ZERO
		return {"m": idle, "b": 0}
	var pos: Vector3 = p.global_position
	var half := grid * T * 0.5 - 0.8
	var target := Vector3(sin(t * 0.3 + pid) * half * 0.5, 0, cos(t * 0.27 + pid * 1.3) * half * 0.5)
	var react := 0.3 + 0.6 * _hash01(pid * 1.7 + calls * 3.1)
	var on_tile := _tile_at(pos)
	if call_col >= 0 and (cyc != "warn" or warn_time(calls) - cyc_t > react):
		if on_tile >= 0 and tcol[on_tile] == call_col and tstate[on_tile] == 0:
			target = _tile_pos(on_tile)
		else:
			# head for the nearest safe board (sometimes, in a panic, the second nearest)
			var best := -1
			var second := -1
			var bd := INF
			var sd := INF
			for i in tiles.size():
				if tcol[i] != call_col or tstate[i] != 0:
					continue
				var d := _tile_pos(i).distance_to(Vector3(pos.x, _tile_pos(i).y, pos.z))
				if d < bd:
					second = best
					sd = bd
					best = i
					bd = d
				elif d < sd:
					second = i
					sd = d
			var pick := best
			if second >= 0 and _hash01(pid * 0.37 + calls * 0.618) < 0.15:
				pick = second
			if pick >= 0:
				target = _tile_pos(pick)
	var to := Vector3(target.x - pos.x, 0, target.z - pos.z)
	var mv := to.normalized() * clampf(to.length() * 1.4, 0.0, 1.0) if to.length() > 0.15 else Vector3.ZERO
	var b := 0
	if to.length() > 3.0:
		b |= 16
	var aim := mv
	# shove a neighbour while the boards are shaking or gone
	if call_col >= 0 and p.slap_cd <= 0.0 and _hash01(floor(t * 2.0) + pid * 1.1) < 0.35:
		for o in players():
			if o == p or out.has(o.peer_id):
				continue
			var d: Vector3 = o.global_position - pos
			d.y = 0.0
			if d.length() < 1.3:
				aim = d.normalized()
				mv = aim * 0.6
				b |= 4
				break
	var m := Vector2(mv.x, mv.z).limit_length(1.0)
	return {"m": m, "a": aim if aim.length() > 0.01 else Vector3.FORWARD, "b": b}


func _spawn_my_bots(k_n: int) -> void:
	for k in k_n:
		var pid := 950 + k
		var d := spawn_data(pid)
		d.merge({"peer": pid, "name": BOT_NAMES[k], "color": Color.from_hsv(fmod(k * 0.14 + 0.05, 1.0), 0.65, 0.95)})
		game.spawn("player", round_spawn(pid, k + 1), d)
		my_bots.append(pid)
	grid = _grid_for(_headcount())
	var i := 0
	for p in players():
		respawn(p, round_spawn(p.peer_id, i) + Vector3.UP * 0.5)
		i += 1


# ------------------------------------------------------------------ labs

## pp_call: the host stands on board A, a bot on board B (another colour). The call is A's colour.
func _lab_call_tick() -> void:
	if not lab_m.has("_placed"):
		var host = game.players_by_peer.get(1)
		var bot = game.players_by_peer.get(my_bots[0])
		if host == null or bot == null:
			return
		lab_m["_placed"] = true
		respawn(host, _tile_pos(_lab_a) + Vector3.UP * 1.2)
		respawn(bot, _tile_pos(_lab_b) + Vector3.UP * 1.2)
	if cyc == "warn" and not lab_m.has("_checked"):
		lab_m["_checked"] = true
		var wrong := 0
		var shaking := 0
		for i in tiles.size():
			if tstate[i] == 1:
				shaking += 1
				if tcol[i] == call_col:
					wrong += 1
			elif tcol[i] != call_col:
				wrong += 1
		lab_m["shaking"] = shaking
		lab_m["wrong_boards"] = wrong
		lab_m["boards"] = tiles.size()
	if cyc == "drop":
		lab_m["_dropped"] = true
		var host = game.players_by_peer.get(1)
		lab_m["host_y_min"] = minf(float(lab_m.get("host_y_min", 99.0)), host.global_position.y)
		lab_m["board_a_y"] = tiles[_lab_a].global_position.y
		var bot = game.players_by_peer.get(my_bots[0])
		lab_m["bot_y_min"] = minf(float(lab_m.get("bot_y_min", 99.0)), bot.global_position.y)
	if cyc == "calm" and lab_m.has("_dropped"):
		var back := 0
		for i in tiles.size():
			if tstate[i] == 0 and absf(tiles[i].global_position.y - _tile_pos(i).y) < 0.05:
				back += 1
		lab_m["boards_back"] = back
		lab_m["host_safe"] = not out.has(1)
		lab_m["bot_out"] = out.has(my_bots[0])
		lab_m["bot_on_lounge"] = game.players_by_peer.get(my_bots[0]).global_position.distance_to(LOUNGE) < 8.0
		if int(lab_m.wrong_boards) != 0 or int(lab_m.shaking) == 0:
			lab_m["FAIL"] = "the wrong boards were set to drop"
		elif not lab_m.host_safe:
			lab_m["FAIL"] = "standing on the called colour got you out"
		elif not lab_m.bot_out or not lab_m.bot_on_lounge:
			lab_m["FAIL"] = "standing on another colour didn't drop you in the pool"
		elif back != tiles.size():
			lab_m["FAIL"] = "dropped boards didn't come back"
		lab_report()
	elif _clock > 30.0:
		lab_m["FAIL"] = "timeout"
		lab_report()


## pp_shove: the host bumps a standing bot. Trial "mid" in the middle of the deck, trial "edge" on the edge
## board, outwards. Measures how far the bot goes, whether it was knocked down, and whether it stays dry.
func _lab_shove_tick(dt: float) -> void:
	var host = game.players_by_peer.get(1)
	var bot = game.players_by_peer.get(my_bots[0]) if not my_bots.is_empty() else null
	if host == null or bot == null:
		return
	var k := int(lab_m.get("_trial", 0))
	var half := grid * T * 0.5
	var bx: float = 0.0 if k == 0 else half - 0.6
	var t0 := float(lab_m.get("_t", 0.0)) + dt
	lab_m["_t"] = t0
	var b := 0
	if t0 < dt * 1.5:
		respawn(bot, Vector3(bx, 1.0, 0.5))
		respawn(host, Vector3(bx - 1.0, 1.0, 0.5))
	elif t0 < 0.8:
		lab_m["_start"] = bot.global_position
	elif t0 < 0.85:
		b = 4   # one slap press
	else:
		var st: Vector3 = lab_m["_start"]
		var d := Vector2(bot.global_position.x - st.x, bot.global_position.z - st.z).length()
		var key := "mid" if k == 0 else "edge"
		lab_m[key + "_dist"] = d
		lab_m[key + "_peak"] = maxf(float(lab_m.get(key + "_peak", 0.0)), d)
		lab_m[key + "_rise"] = maxf(float(lab_m.get(key + "_rise", 0.0)), bot.global_position.y - st.y)
		if bot.knocked > 0.0 or (int(bot.net_flags) & 2):
			lab_m[key + "_knocked"] = true
		lab_m[key + "_hit"] = last_shove.has(bot.peer_id)
		lab_m[key + "_out"] = out.has(bot.peer_id)
		lab_m[key + "_x"] = bot.global_position.x
		if t0 > 3.0:
			lab_m["_trial"] = k + 1
			lab_m["_t"] = 0.0
			last_shove.clear()
			if k == 1:
				_lab_shove_verdict()
	_lab_inp = {"m": Vector2.ZERO, "b": b, "a": Vector3.RIGHT}


func _lab_shove_verdict() -> void:
	for key in ["mid", "edge"]:
		if not lab_m.get(key + "_hit", false):
			lab_m["FAIL"] = "%s: the slap didn't reach the bot" % key
		elif lab_m.get(key + "_knocked", false):
			lab_m["FAIL"] = "%s: a bump knocked the bot down" % key
		elif lab_m.get(key + "_out", false):
			lab_m["FAIL"] = "%s: a bump alone put the bot in the pool" % key
	if lab_m.has("FAIL"):
		pass
	elif float(lab_m.mid_dist) < 0.8 or float(lab_m.mid_peak) > 1.6:
		lab_m["FAIL"] = "mid: the bump moved the bot %.2f m (want about 1-1.5)" % float(lab_m.mid_peak)
	elif float(lab_m.edge_x) > grid * T * 0.5 - 0.2:
		lab_m["FAIL"] = "edge: the bump pushed the bot over the deck edge (x %.2f)" % float(lab_m.edge_x)
	elif float(lab_m.mid_rise) > 0.5:
		lab_m["FAIL"] = "the bump threw the bot up %.2f m" % float(lab_m.mid_rise)
	lab_m["grid"] = grid
	lab_report()


func is_over() -> bool:
	var over := super.is_over()
	if over and Net.lab == "pp_match" and not lab_m.has("_done"):
		lab_m = {"_done": true, "rounds": round_n, "winners": match_winners().size(), "round_lens": _round_lens,
			"timeout_survivors": _timeouts, "calls": _calls_total, "outs": _outs_total, "shoved_in": _sum(shoves_in),
			"players": players().size(), "grid": grid}
		if match_winners().is_empty():
			lab_m["FAIL"] = "no match winner"
		elif _outs_total < players().size():
			lab_m["FAIL"] = "hardly anyone fell in"
		for l in _round_lens:
			if float(l) < 8.0 or float(l) > 61.0:
				lab_m["FAIL"] = "round length %.1f s out of range" % l
		lab_report()
	return over


func _sum(d: Dictionary) -> int:
	var s := 0
	for k in d:
		s += int(d[k])
	return s


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## Out: the lounge. Still in: the nearest board that's up, only while it's calm.
func unstuck_point(p) -> Vector3:
	if out.has(p.peer_id) or p.eliminated:
		return safe_spot(p, [LOUNGE + Vector3(0, 1.4, 0.3), LOUNGE + Vector3(2, 1.4, 0.3)])
	var up: Array = []
	for i in mini(tiles.size(), tstate.size()):
		if int(tstate[i]) == 0:
			up.append(_tile_pos(i) + Vector3.UP * 1.0)
	if up.is_empty():
		return super(p)
	var here: Vector3 = p.global_position
	up.sort_custom(func(a, b): return a.distance_to(here) < b.distance_to(here))
	return safe_spot(p, up.slice(0, 6))


func unstuck_allowed(p) -> String:
	if out.has(p.peer_id) or p.eliminated:
		return ""
	if _pending.has(p.peer_id):
		return "Too late: you're going in the pool!"
	if phase == "play" and cyc != "calm":
		return "Not while the boards are moving!"
	return ""
