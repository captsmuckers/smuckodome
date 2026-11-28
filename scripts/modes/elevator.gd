extends "res://scripts/modes/mode.gd"
## A tiny open elevator drops 10 floors in about 75 s, faster every floor. Every floor something
## terrible happens (two things from floor 5 down), and the floor tiles crack and fall away.
## Co-op BALANCE: the platform tilts hard toward wherever the weight is, so the crew has to spread
## out over the tiles that are left. The last floor is a free fall that ends in a SLAM.
## Fall off and you're out, but the balcony has pies to throw at the survivors.

const EVENTS := ["BEES", "PIANO", "TILT", "EARTHQUAKE", "MARIACHI BAND", "GREASED FLOOR", "NO RAILINGS",
	"BOWLING BALL RAIN", "OVERWEIGHT", "FRIDGE DELIVERY", "WIND"]
const TILT_PER_M := 12.0   # degrees of tilt per metre of off-centre weight (one 60 kg player); was 8
const TILT_MAX := 26.0
const TILT_ALL := 28.0
const SLIDE := 2.5         # downhill push on riders, x gravity along the slope     # weight + event tilt together
const RAILS := [
	[Vector3(5.2, 1.0, 0.15), Vector3(0, 0.65, -2.55)],
	[Vector3(5.2, 1.0, 0.15), Vector3(0, 0.65, 2.55)],
	[Vector3(0.15, 1.0, 5.2), Vector3(-2.55, 0.65, 0)],
	[Vector3(0.15, 1.0, 5.2), Vector3(2.55, 0.65, 0)],
]
const BALCONY := Vector3(0, 3.2, -7.2)
const FLOORS := 10
const GRID := 4
const TILE := 1.3
const MIN_TILES := 5
const CRACK_TIME := 1.8    # warning before a cracked tile drops
const START_DELAY := 3.0
const FREEFALL_TIME := 3.2
const SETTLE_TIME := 2.5
const CW_POS := Vector3(-8.6, 0, -13.2)   # counterweight: its spin carries the descent speed to clients
const TILE_COL := Color(0.45, 0.45, 0.5)
const CRACK_COL := Color(0.72, 0.36, 0.22)

var floor_n := FLOORS
var floor_t := START_DELAY
var platform_xf := Transform3D()
var tiles: Array = []        # [GRID*GRID] entity or null
var tile_state: Array = []   # 0 intact, 1 cracked, 2 gone
var tile_crack_t: Array = []
var frame = null             # cables
var counterweight = null
var rails: Array = []
var rail_drop := [0.0, 0.0, 0.0, 0.0]
var rail_gone := -1
var tilt := Vector3.ZERO
var tilt_target := Vector3.ZERO
var tilt_t := 0.0
var grease_t := 0.0
var norail_t := 0.0
var wind_t := 0.0
var wind_dir := Vector3.ZERO
var alive := {}
var started_with := 0
var _begun := false
var _t := 0.0
var event_name := ""
var weight_tilt := Vector3.ZERO
var overweight_t := 0.0
var _pie_t := 0.0
var _cracks_due := 0
var _crack_at := -1.0
var _bag: Array = []
var freefall_t := -1.0       # >0 while falling, then settle
var landed := false
var settle_t := -1.0
var speed := 4.0             # descent speed (visual)
var first_off := 0
var balance_s := {}          # peer -> seconds spent counter-balancing the crowd
var tile_drops := {}         # peer -> tiles that fell out from under them
var _stripes: Array = []
var _cw_node = null          # client: the counterweight puppet
var _vis_speed := 4.0

# lab
var _lab_noevents := false
var _lab_dummies: Array = []
var _lab_started := false
var _lab_events := 0
var _lab_recent := ""
var _lab_floor := 0


func _init() -> void:
	cam_dist = 10.0
	cam_pitch = -40.0
	title = "ELEVATOR OF DOOM"
	blurb = "Ride it down %d floors together.\nIt tilts toward the weight: SPREAD OUT." % FLOORS
	kill_y = -3.0
	cam_fixed = true
	cam_focus = Vector3(0, 0.5, -1.0)
	cam_offset = Vector3(0, 9.5, 9.0)
	spawn_center = Vector3(0, 1.3, 0)


func spawn_point(_pid: int, idx: int) -> Vector3:
	# tile centres (never on a seam): the inner four first, then round the edge
	var c := [Vector2(-0.65, -0.65), Vector2(0.65, 0.65), Vector2(0.65, -0.65), Vector2(-0.65, 0.65),
		Vector2(-1.95, 0.65), Vector2(1.95, -0.65), Vector2(0.65, 1.95), Vector2(-0.65, -1.95)]
	var v: Vector2 = c[idx % c.size()]
	return Vector3(v.x, 1.3, v.y)


func build_static() -> void:
	var shaft := Color(0.25, 0.25, 0.3)
	Build.box(self, Vector3(0.5, 60, 24), Vector3(-10, 0, -4), shaft, Vector3.ZERO, false)
	Build.box(self, Vector3(0.5, 60, 24), Vector3(10, 0, -4), shaft, Vector3.ZERO, false)
	Build.box(self, Vector3(20, 60, 0.5), Vector3(0, 0, -14), shaft.darkened(0.2), Vector3.ZERO, false)
	# Loser balcony
	Build.box(self, Vector3(8, 0.4, 3), BALCONY + Vector3(0, -0.2, 0), Color(0.5, 0.5, 0.55))
	Build.box(self, Vector3(8, 1.0, 0.15), BALCONY + Vector3(0, 0.5, 1.45), Color(0.6, 0.6, 0.6))
	Build.box(self, Vector3(0.15, 1.0, 3), BALCONY + Vector3(-4, 0.5, 0), Color(0.6, 0.6, 0.6))
	Build.box(self, Vector3(0.15, 1.0, 3), BALCONY + Vector3(4, 0.5, 0), Color(0.6, 0.6, 0.6))
	Build.label(self, "HECKLERS\n(throw pies!)", BALCONY + Vector3(0, 2.6, -0.5), 56, Color(1, 0.4, 0.4))
	Build.barrier(self, Vector3(8, 6, 0.2), BALCONY + Vector3(0, 3.0, 1.6))
	Build.model(self, "furniture/trashcan", BALCONY + Vector3(-3.4, 0, -0.9), Vector3(0, 0.8, 0))
	Build.model(self, "furniture/plantSmall1", BALCONY + Vector3(3.4, 0, -0.9), Vector3(0, 0.6, 0))
	Build.model(self, "food/pie", BALCONY + Vector3(0, 0, -1.0), Vector3(0, 0.2, 0))
	# Floor stripes that scroll upward so it feels like falling (visual only, every peer animates its own,
	# at the speed the counterweight's spin reports).
	if not Net.dedicated:
		for i in 12:
			for x in [-9.7, 9.7]:
				_stripes.append(Build.box(self, Vector3(0.1, 0.3, 24), Vector3(x, -20 + i * 4.0, -4), Color(0.9, 0.75, 0.2), Vector3.ZERO, false))
			_stripes.append(Build.box(self, Vector3(19, 0.25, 0.1), Vector3(0, -20 + i * 4.0 + 2.0, -13.7), Color(0.75, 0.6, 0.15), Vector3.ZERO, false))


func _process(dt: float) -> void:
	if Net.dedicated:
		return
	if _cw_node == null or not is_instance_valid(_cw_node):
		_cw_node = null
		for n in game.entities.values():
			if is_instance_valid(n) and n is AnimatableBody3D and absf(n.global_position.x - CW_POS.x) < 0.1 and absf(n.global_position.z - CW_POS.z) < 0.1:
				_cw_node = n
				break
	if _cw_node != null:
		_vis_speed = lerpf(_vis_speed, absf(_cw_node.global_basis.get_euler().y) * 20.0, 1.0 - exp(-4.0 * dt))
	for s in _stripes:
		s.position.y += dt * _vis_speed
		if s.position.y > 28.0:
			s.position.y -= 48.0


func server_start() -> void:
	var parts: Array = []
	for x in [-2.4, 2.4]:
		for z in [-2.4, 2.4]:
			parts.append({"size": Vector3(0.06, 30, 0.06), "color": Color(0.2, 0.2, 0.2), "nocol": true, "offset": Vector3(x, 15, z)})
	# a thin steel frame under the tiles so holes read as holes
	for s in [-1, 1]:
		parts.append({"size": Vector3(5.3, 0.12, 0.12), "color": Color(0.3, 0.3, 0.33), "nocol": true, "offset": Vector3(0, -0.2, s * 2.6)})
		parts.append({"size": Vector3(0.12, 0.12, 5.3), "color": Color(0.3, 0.3, 0.33), "nocol": true, "offset": Vector3(s * 2.6, -0.2, 0)})
	frame = game.spawn("kinematic", Vector3.ZERO, {"parts": parts})
	for i in GRID * GRID:
		tiles.append(game.spawn("kinematic", _tile_local(i), {"parts": [_tile_part(TILE_COL)]}))
		tile_state.append(0)
		tile_crack_t.append(0.0)
	for r in RAILS:
		rails.append(game.spawn("kinematic", r[1], {"parts": [{"size": r[0], "color": Color(0.85, 0.7, 0.2)}]}))
	counterweight = game.spawn("kinematic", CW_POS + Vector3(0, 8, 0), {"parts": [
		{"shape": "cyl", "radius": 0.45, "height": 2.2, "color": Color(0.35, 0.32, 0.3), "nocol": true},
		{"shape": "cyl", "radius": 0.03, "height": 30, "offset": Vector3(0, 16, 0), "color": Color(0.2, 0.2, 0.2), "nocol": true}]})


func _tile_part(c: Color) -> Dictionary:
	return {"size": Vector3(TILE - 0.04, 0.3, TILE - 0.04), "color": c}


func _cracked_parts() -> Array:
	var dark := Color(0.15, 0.1, 0.08)
	return [_tile_part(CRACK_COL),
		{"size": Vector3(1.5, 0.02, 0.06), "offset": Vector3(0, 0.16, 0), "rot": Vector3(0, 40, 0), "color": dark, "nocol": true},
		{"size": Vector3(0.9, 0.02, 0.05), "offset": Vector3(0.2, 0.16, 0.15), "rot": Vector3(0, -55, 0), "color": dark, "nocol": true},
		{"size": Vector3(0.6, 0.02, 0.05), "offset": Vector3(-0.3, 0.16, -0.2), "rot": Vector3(0, 100, 0), "color": dark, "nocol": true}]


func _tile_local(i: int) -> Vector3:
	return Vector3((i % GRID - 1.5) * TILE, 0, (i / GRID - 1.5) * TILE)


func _tile_at(pos: Vector3) -> int:
	var lp := platform_xf.affine_inverse() * pos
	var gx := int(floor(lp.x / TILE + 2.0))
	var gz := int(floor(lp.z / TILE + 2.0))
	if gx < 0 or gx >= GRID or gz < 0 or gz >= GRID:
		return -1
	return gz * GRID + gx


func on_player_spawned(p) -> void:
	if _begun:
		p.eliminated = true
		respawn(p, BALCONY + Vector3(randf_range(-3, 3), 1.2, 0))
	else:
		alive[p.peer_id] = true


func on_player_fell(p) -> void:
	p.gravity_scale = 1.0
	if p.eliminated:
		respawn(p, BALCONY + Vector3(randf_range(-3, 3), 1.2, 0))
		return
	alive.erase(p.peer_id)
	p.eliminated = true
	if Net.lab != "":
		print("ELEV fell %d t=%.1f floor=%d events=%s tiles=%d" % [p.peer_id, _t, floor_n, _lab_recent.replace(" ", "_"), intact_tiles()])
	if first_off == 0:
		first_off = p.peer_id
	game.announce("%s is OUT!" % p.pname)
	respawn(p, BALCONY + Vector3(randf_range(-3, 3), 1.2, 0))


func _riders() -> Array:
	var out: Array = []
	for pid in alive:
		var p = game.players_by_peer.get(pid)
		if p != null and is_instance_valid(p):
			out.append(p)
	return out


func server_tick(dt: float) -> void:
	if Net.lab.begins_with("elev") and not _lab_started:
		if not game.players_by_peer.has(1):
			return
		_lab_started = true
		_lab_setup()
	_tick(dt)
	_lab_tick_elev(dt)


func _tick(dt: float) -> void:
	_t += dt
	if not _begun:
		if alive.is_empty():
			return  # wait for someone to ride
		_begun = true
		started_with = alive.size()
		game.announce("GOING DOWN", true)
	for pid in alive.keys():
		if not game.players_by_peer.has(pid):
			alive.erase(pid)  # disconnected

	_move_platform(dt)
	_tick_tiles(dt)
	_tick_hazards(dt)

	# Hecklers get pies.
	_pie_t -= dt
	if _pie_t <= 0.0:
		_pie_t = 2.0
		if alive.size() < started_with:
			stock_pies(BALCONY + Vector3(0, 0.1, 0.4), 6, 3.0)

	if freefall_t > 0.0:
		_tick_freefall(dt)
		return
	if settle_t > 0.0:
		settle_t -= dt
		return

	floor_t -= dt
	if floor_t <= 0.0:
		floor_n -= 1
		var k := FLOORS - floor_n   # floors passed: 1..FLOORS
		speed = 4.0 + k * 1.6
		if floor_n <= 0:
			_start_freefall()
			return
		floor_t = floor_time(k)
		game.announce("FLOOR %d" % floor_n)
		if not _lab_noevents:
			_event()
			if k >= 5:
				_event()
			if k == 5:
				rail_gone = randi() % 4
				game.announce("THE DOORS ARE STUCK OPEN", true)
			if k >= 2:
				_cracks_due += 1
				_crack_at = _t + 1.5 + randf() * 1.5


## Platform motion: rattle that grows as it speeds up, event tilts, and the tilt toward the weight.
func _move_platform(dt: float) -> void:
	tilt_t -= dt
	if tilt_t <= 0.0:
		tilt_target = Vector3.ZERO
	overweight_t = maxf(0.0, overweight_t - dt)
	var moment := Vector3.ZERO
	for n in game.entities.values():
		if not is_instance_valid(n) or not (n is RigidBody3D) or n.freeze:
			continue
		var pos: Vector3 = n.global_position
		if absf(pos.x) > 2.7 or absf(pos.z) > 2.7 or pos.y < -0.5 or pos.y > 3.0:
			continue
		if n.has_meta("is_player") and n.eliminated:
			continue
		moment += Vector3(pos.x, 0, pos.z) * (n.mass / 60.0)
	# grease already makes you slide on any slope, so the platform leans less while it lasts
	var gain := TILT_PER_M * (2.0 if overweight_t > 0.0 else 1.0) * (0.5 if grease_t > 0.0 else 1.0) / 3.0
	var wt := Vector3(deg_to_rad(clampf(moment.z * gain, -TILT_MAX, TILT_MAX)), 0, deg_to_rad(clampf(-moment.x * gain, -TILT_MAX, TILT_MAX)))
	weight_tilt = weight_tilt.lerp(wt, 1.0 - exp(-3.0 * dt))
	tilt = tilt.lerp(tilt_target, 1.0 - exp(-3.0 * dt))
	var t_all := tilt + weight_tilt
	t_all.x = clampf(t_all.x, -deg_to_rad(TILT_ALL), deg_to_rad(TILT_ALL))
	t_all.z = clampf(t_all.z, -deg_to_rad(TILT_ALL), deg_to_rad(TILT_ALL))
	var amp := 1.0 + minf(speed, 20.0) * 0.06
	var shake := Vector3(sin(_t * 37.0) * 0.02, sin(_t * 23.0) * 0.03, cos(_t * 31.0) * 0.02) * amp
	platform_xf = Transform3D(Basis.from_euler(t_all), shake)
	frame.global_transform = platform_xf
	norail_t = maxf(0.0, norail_t - dt)
	for i in 4:
		var want := 3.0 if (norail_t > 0.0 or i == rail_gone) else 0.0
		rail_drop[i] = move_toward(rail_drop[i], want, dt * 6.0)
		rails[i].global_transform = platform_xf * Transform3D(Basis(), RAILS[i][1] + Vector3.DOWN * rail_drop[i])
	counterweight.global_transform = Transform3D(Basis(Vector3.UP, minf(speed, 60.0) / 20.0), CW_POS + Vector3(0, 8.0 + sin(_t * 0.3) * 3.0, 0))
	# Riders slide downhill: the player controller would otherwise hold any slope.
	var up := platform_xf.basis.y
	var downhill := Vector3.DOWN - up * up.dot(Vector3.DOWN)
	for p in _riders():
		var pos: Vector3 = p.global_position
		if absf(pos.x) < 2.8 and absf(pos.z) < 2.8 and pos.y > -0.5 and pos.y < 1.8 and p.vehicle == null:
			p.apply_central_force(downhill * 9.8 * (0.0 if grease_t > 0.0 else SLIDE) * p.mass)
	# Counter-balancing award: standing on the opposite side of where the weight is.
	if moment.length() > 0.8:
		for p in _riders():
			if Vector3(p.global_position.x, 0, p.global_position.z).dot(moment) < -0.5:
				balance_s[p.peer_id] = balance_s.get(p.peer_id, 0.0) + dt


func _tick_tiles(dt: float) -> void:
	if _cracks_due > 0 and _crack_at >= 0.0 and _t >= _crack_at:
		_cracks_due -= 1
		_crack_at = _t + 0.9
		_crack(_pick_tile())
	for i in tiles.size():
		match tile_state[i]:
			0:
				tiles[i].global_transform = platform_xf * Transform3D(Basis(), _tile_local(i))
			1:
				tile_crack_t[i] -= dt
				var k: float = 1.0 - tile_crack_t[i] / CRACK_TIME
				var jit := Vector3(sin(_t * 61.0 + i), 0, cos(_t * 53.0 + i)) * 0.03 * k
				var sag := Basis.from_euler(Vector3(sin(_t * 40.0) * 0.04 * k, 0, cos(_t * 47.0) * 0.04 * k))
				tiles[i].global_transform = platform_xf * Transform3D(sag, _tile_local(i) + jit + Vector3.DOWN * 0.12 * k)
				if tile_crack_t[i] <= 0.0:
					_drop_tile(i)


func intact_tiles() -> int:
	var n := 0
	for s in tile_state:
		if s == 0:
			n += 1
	return n


## Which tile cracks next: usually one somebody is standing on (move!), otherwise the outer ring first.
func _pick_tile() -> int:
	if intact_tiles() <= MIN_TILES:
		return -1
	var under: Array = []
	for p in _riders():
		var t := _tile_at(p.global_position)
		if t >= 0 and tile_state[t] == 0:
			under.append(t)
	if not under.is_empty() and randf() < 0.6:
		return under[randi() % under.size()]
	var outer: Array = []
	var inner: Array = []
	for i in tiles.size():
		if tile_state[i] != 0:
			continue
		var gx := i % GRID
		var gz := i / GRID
		if gx == 0 or gz == 0 or gx == GRID - 1 or gz == GRID - 1:
			outer.append(i)
		else:
			inner.append(i)
	var pool := outer if not outer.is_empty() else inner
	return pool[randi() % pool.size()] if not pool.is_empty() else -1


func _crack(i: int) -> void:
	if i < 0 or tile_state[i] != 0:
		return
	tile_state[i] = 1
	tile_crack_t[i] = CRACK_TIME
	var xf: Transform3D = tiles[i].global_transform
	game.despawn(tiles[i].eid)
	tiles[i] = game.spawn("kinematic", xf, {"parts": _cracked_parts()})
	if grease_t > 0.0:
		tiles[i].set_slippery(true)
	game.fx("poof", xf.origin + Vector3.UP * 0.2, 0.5)


func _drop_tile(i: int) -> void:
	tile_state[i] = 2
	var xf: Transform3D = tiles[i].global_transform
	for p in _riders():
		if _tile_at(p.global_position) == i:
			tile_drops[p.peer_id] = tile_drops.get(p.peer_id, 0) + 1
	game.despawn(tiles[i].eid)
	tiles[i] = null
	game.spawn("prop", xf, {"parts": [_tile_part(CRACK_COL)], "mass": 40.0, "fragility": 0.0, "life": 3.0,
		"nograb": true, "name": "", "vel": Vector3.DOWN * 2.0})
	game.fx("impact_heavy", xf.origin, 1.0)


func _set_grease(on: bool) -> void:
	for t in tiles:
		if t != null:
			t.set_slippery(on)


func _tick_hazards(dt: float) -> void:
	if grease_t > 0.0:
		grease_t -= dt
		if grease_t <= 0.0:
			_set_grease(false)
	if wind_t > 0.0:
		wind_t -= dt
		var gust := 0.6 + 0.4 * sin(_t * 3.0)
		for p in _riders():
			p.apply_central_force(wind_dir * (2.0 if grease_t > 0.0 else 5.0) * gust * p.mass)


func _start_freefall() -> void:
	freefall_t = FREEFALL_TIME
	_lab_recent = "FREEFALL"
	speed = 45.0
	game.announce("THE CABLE SNAPPED! FREE FALL!", true)
	for p in _riders():
		p.gravity_scale = 0.45
	game.fx("boom", Vector3(0, 9, -12), 1.0)


func _tick_freefall(dt: float) -> void:
	freefall_t -= dt
	# drifting around in near-zero g, the platform yawing on its broken cable
	if randf() < dt * 1.5:
		tilt_target = Vector3(randf_range(-1, 1), 0, randf_range(-1, 1)).normalized() * deg_to_rad(8.0)
		tilt_t = 1.0
	if freefall_t <= 0.0:
		freefall_t = -1.0
		landed = true
		settle_t = SETTLE_TIME
		speed = 0.0
		game.announce("SLAM!", true)
		game.fx("boom", Vector3(0, -0.5, 0), 2.0)
		tilt_target = Vector3(randf_range(-1, 1), 0, randf_range(-1, 1)).normalized() * deg_to_rad(8.0)
		tilt_t = 0.5
		_lab_recent = "SLAM"
		for p in _riders():
			p.gravity_scale = 1.0
			var side := Vector3(randf_range(-1, 1), 0, randf_range(-1, 1)).normalized()
			p.apply_central_impulse((side * 1.0 + Vector3.DOWN * 3.0) * p.mass)


func _next_event() -> String:
	if _bag.is_empty():
		_bag = EVENTS.duplicate()
		_bag.shuffle()
	var e: String = _bag.pop_back()
	if e == event_name and _bag.size() > 0:
		_bag.push_front(e)
		e = _bag.pop_back()
	return e


func _event() -> void:
	var e := _next_event()
	_lab_events += 1
	_lab_recent = e if _lab_recent == "" or _lab_floor != floor_n else _lab_recent + "+" + e
	_lab_floor = floor_n
	event_name = e
	game.announce(e, true)
	var dur := floor_t + 1.0
	match e:
		"BEES":
			for i in 8:
				game.spawn("prop", Vector3(randf_range(-2, 2), 3.0 + randf() * 2.0, randf_range(-2, 2)), {
					"shape": "sphere", "radius": 0.15, "color": Color(1, 0.85, 0.1), "mass": 0.5,
					"ai": "bee", "gravity": 0.0, "damp": 2.0, "life": dur + 2.0, "fragility": 0.0, "name": ""})
		"PIANO":
			game.spawn("prop", Vector3(randf_range(-1.5, 1.5), 12, randf_range(-1.5, 1.5)), {"parts": [
				{"size": Vector3(1.5, 1.2, 0.6), "color": BLACK},
				{"size": Vector3(1.5, 0.06, 0.25), "offset": Vector3(0, 0.1, -0.42), "color": WHITE},
			], "mass": 200.0, "life": dur, "fragility": 0.0, "name": ""})
		"TILT":
			tilt_target = Vector3(randf_range(-1, 1), 0, randf_range(-1, 1)).normalized() * deg_to_rad(14.0)
			tilt_t = 2.5
		"EARTHQUAKE":
			var dir := Vector3(randf_range(-1, 1), 0, randf_range(-1, 1)).normalized()
			for p in _riders():
				p.apply_central_impulse((dir * 3.5 + Vector3.UP * 1.5) * p.mass)
				p.knock(0.6)
		"MARIACHI BAND":
			var who := ["characters/character-male-a", "characters/character-female-b", "characters/character-male-d", "characters/character-female-e"]
			for i in 4:
				game.spawn("prop", Vector3(randf_range(-1.8, 1.8), 2.5, randf_range(-1.8, 1.8)), {"parts": [
					{"size": Vector3(0.45, 1.1, 0.35), "color": Color(0.9, 0.3, 0.2)},
				], "model": who[i], "mass": 10.0, "ai": "hop", "life": dur + 3.0, "bounce": 0.3, "fragility": 0.0, "name": ""})
		"GREASED FLOOR":
			grease_t = minf(dur, 5.0)
			_set_grease(true)
		"NO RAILINGS":
			norail_t = dur
		"OVERWEIGHT":
			overweight_t = dur
			game.announce("BALANCE IT OR ELSE")
		"BOWLING BALL RAIN":
			for i in 5:
				game.spawn("prop", Vector3(randf_range(-2, 2), 8.0 + i * 1.5, randf_range(-2, 2)), {
					"shape": "sphere", "radius": 0.3, "color": Color(0.15, 0.1, 0.3), "mass": 12.0,
					"life": dur + 2.0, "bounce": 0.2, "fragility": 0.0, "name": ""})
		"FRIDGE DELIVERY":
			# 120 kg on one edge: twice a person. Shove it off or counter-balance it.
			var a := randi() % 4
			var spot: Vector3 = [Vector3(-1.9, 0, randf_range(-1.5, 1.5)), Vector3(1.9, 0, randf_range(-1.5, 1.5)),
				Vector3(randf_range(-1.5, 1.5), 0, -1.9), Vector3(randf_range(-1.5, 1.5), 0, 1.9)][a]
			game.spawn("prop", spot + Vector3.UP * 7.0, {"size": Vector3(0.8, 1.7, 0.75), "color": WHITE,
				"model": "furniture/kitchenFridge", "mass": 120.0, "life": 20.0, "fragility": 0.0, "name": "", "friction": 0.9})
		"WIND":
			var ang := randf() * TAU
			wind_dir = Vector3(cos(ang), 0, sin(ang))
			wind_t = dur
			var names := {Vector3.RIGHT: "LEFT", Vector3.LEFT: "RIGHT", Vector3.BACK: "THE BALCONY", Vector3.FORWARD: "THE FRONT"}
			var best := Vector3.RIGHT
			for d in names:
				if d.dot(wind_dir) > best.dot(wind_dir):
					best = d
			game.announce("WIND FROM %s" % names[best])
			# junk blowing through so you can see which way it goes
			for i in 5:
				game.spawn("prop", -wind_dir * 6.0 + Vector3(randf_range(-2, 2), 1.0 + randf() * 2.0, randf_range(-2, 2)), {
					"size": Vector3(0.4, 0.02, 0.3), "color": Color(0.9, 0.9, 0.85), "mass": 0.3, "gravity": 0.1,
					"damp": 0.2, "life": 4.0, "fragility": 0.0, "name": "", "nograb": true, "vel": wind_dir * 7.0})


func is_over() -> bool:
	if (Net.lab == "elev_tilt" or Net.lab == "elev_tiles") and not lab_tl.is_empty():
		return false   # the scripted tests report themselves
	var over := (landed and settle_t <= 0.0) or (started_with >= 1 and alive.is_empty())
	if over and (Net.lab == "elev_run" or Net.lab == "elev_calm") and not lab_tl.is_empty():
		lab_m["survivors"] = alive.size()
		lab_m["landed"] = landed
		lab_m["round_s"] = _t
		lab_m["schedule_s"] = schedule_s()
		lab_report()
	return over


func hud() -> Dictionary:
	var names: Array = []
	for pid in alive:
		names.append(pname_of(pid))
	var lean := rad_to_deg(weight_tilt.length())
	var center := ""
	if freefall_t > 0.0:
		center = "FREE FALL!"
	return {"title": title, "timer": -1.0, "lines": [
		"Floor: %s   Tiles: %d/%d" % ["G" if floor_n <= 0 else str(floor_n), intact_tiles(), GRID * GRID],
		"Riding: %s" % ", ".join(PackedStringArray(names)),
		"Lean: %d deg %s" % [int(lean), "!! SPREAD OUT !!" if lean > 10.0 else ""],
	], "center": center}


func prompt_for(p) -> String:
	if not (int(p.net_flags) & 8):
		return ""
	return "" if (int(p.net_flags) & 1) else "Grab a pie ({grab}), aim, throw it at the riders ({slap})"


func on_splat(prop, body) -> void:
	count_pie_hit(prop, body)


func results_text() -> String:
	for p in players():
		p.gravity_scale = 1.0
	var names: Array = []
	for pid in alive:
		names.append(pname_of(pid))
	var lines: Array = []
	if landed and names.size() > 0:
		lines.append("GROUND FLOOR! %d of %d made it" % [names.size(), started_with])
		lines.append("")
		lines.append("Hazard pay goes to: %s" % ", ".join(PackedStringArray(names)))
		note_all(alive.keys(), "Survived the elevator")
		if names.size() == started_with and started_with > 1:
			lines.append("NOBODY FELL. The inspector is suspicious.")
	else:
		lines.append("NOBODY SURVIVED THE ELEVATOR (made it to floor %d)." % maxi(floor_n, 0))
		lines.append("The building is up for sale.")
	lines.append("")
	var bal := {}
	for pid in balance_s:
		if balance_s[pid] >= 3.0:
			bal[pid] = balance_s[pid]
	award(lines, bal, "Counterweight: %s (%d s balancing the crowd)")
	award(lines, pie_hits, "Heckler of the day: %s (%d pies landed)")
	if first_off != 0 and started_with > 1:
		lines.append("First off the elevator: %s" % pname_of(first_off))
		note(first_off, "First off the elevator", "shame")
	return "\n".join(PackedStringArray(lines))


# ------------------------------------------------------------------ lab (headless)
## elev_tilt: 4 riders bunch on one side, then spread; measures lean and who slides off.
## elev_tiles: crack the tile under the host; it must warn, drop, and take the host with it.
## elev_run: a full round, 4 riders spread out standing still; measures length, tiles left, survivors.

func _lab_setup() -> void:
	_lab_noevents = Net.lab != "elev_run"
	var spots := [Vector3(0.65, 1.3, 0.65), Vector3(0.65, 1.3, -0.65), Vector3(-0.65, 1.3, 0.65)]
	respawn(game.players_by_peer[1], Vector3(-0.65, 1.3, -0.65))
	if Net.lab == "elev_tiles":
		spots = [Vector3(0.65, 1.3, 0.65)]   # a balancing rider so the round doesn't end when the host drops
	for i in spots.size():
		var d = game.spawn("player", spots[i], {"peer": 901 + i, "name": "Rider%d" % i, "color": Color.GRAY})
		alive[901 + i] = true
		_lab_dummies.append(d)
	var z := Vector2.ZERO
	match Net.lab:
		"elev_tilt":
			# balanced on the inner tiles, then the host steps to the edge, then everyone crowds one side with no rails
			lab_run([[2.0, z, 0, "balanced"], [0.35, Vector2(1, 0), 0, "step_out"], [1.5, z, 0, "one_off"],
				[0.1, z, 0, "norails"], [1.0, Vector2(1, 0), 0, "crowd"], [2.5, z, 0, "crowded"]])
		"elev_tiles":
			lab_run([[1.0, z, 0, "settle"], [0.1, z, 0, "crack"], [CRACK_TIME + 1.5, z, 0, "falling"]])
		"elev_run", "elev_calm":
			lab_run([[120.0, z, 0, "ride"]])


func _lab_tick_elev(dt: float) -> void:
	if not Net.lab.begins_with("elev") or lab_tl.is_empty():
		return
	var me = game.players_by_peer.get(1)
	if me == null:
		return
	var phase := lab_tick(dt)
	if phase == "":
		return
	var lean := rad_to_deg(weight_tilt.length())
	match Net.lab:
		"elev_tilt":
			var mv := Vector2(1, 0) if phase == "crowd" else Vector2.ZERO
			for d in _lab_dummies:
				game.inputs[d.peer_id] = {"m": mv, "b": 0}
			if phase == "balanced":
				lab_m["balanced_lean"] = maxf(lab_m.get("balanced_lean", 0.0), lean)
			elif phase == "one_off":
				lab_m["one_off_lean"] = lean
				lab_m["host_x"] = me.global_position.x
			elif phase == "norails":
				norail_t = 6.0
			elif phase == "crowd" or phase == "crowded":
				lab_m["crowded_lean"] = maxf(lab_m.get("crowded_lean", 0.0), lean)
				lab_m["fell_crowded_no_rails"] = 4 - alive.size()
		"elev_tiles":
			if phase == "crack":
				var t := _tile_at(me.global_position)
				lab_m["host_tile"] = t
				if tile_state[t] == 0:
					_crack(t)
				lab_m["_crack_t"] = _t
			elif phase == "falling":
				var t: int = lab_m["host_tile"]
				if tile_state[t] == 2 and not lab_m.has("dropped_after_s"):
					lab_m["dropped_after_s"] = _t - lab_m["_crack_t"]
					lab_m["host_tile_at_drop"] = _tile_at(me.global_position)
				if tile_state[t] == 1:
					lab_m["host_still_on_cracked"] = _tile_at(me.global_position) == t
				lab_m["host_out"] = me.eliminated
				lab_m["tiles_left"] = intact_tiles()
		"elev_run", "elev_calm":
			_lab_bots()
			lab_m["floor"] = floor_n
			lab_m["tiles_left"] = intact_tiles()
			lab_m["survivors"] = alive.size()
			lab_m["max_lean"] = maxf(lab_m.get("max_lean", 0.0), lean)
			lab_m["events"] = _lab_events
			lab_m["t"] = _t


## Simple balancing bots: walk uphill (toward the light side), step off cracked tiles toward the middle.
func _lab_bots() -> void:
	var up := platform_xf.basis.y
	var downhill := Vector3.DOWN - up * up.dot(Vector3.DOWN)
	for p in _riders():
		var pos: Vector3 = p.global_position
		var want := -downhill * 3.0
		var t := _tile_at(pos)
		if t < 0 or tile_state[t] != 0:
			var best := Vector3.ZERO
			var bd := 1e9
			for i in tiles.size():
				if tile_state[i] == 0:
					var c := platform_xf * _tile_local(i)
					var dd := Vector2(c.x - pos.x, c.z - pos.z).length()
					if dd < bd:
						bd = dd
						best = Vector3(c.x - pos.x, 0, c.z - pos.z)
			want = best.normalized() * 2.0
		want += -Vector3(pos.x, 0, pos.z) * 0.3
		var mv := Vector2(want.x, want.z)
		game.inputs[p.peer_id] = {"m": mv.limit_length(1.0) if mv.length() > 0.15 else Vector2.ZERO, "b": 0}


## Seconds from the first floor to the end of the round, by the floor schedule.
func schedule_s() -> float:
	var s := START_DELAY + FREEFALL_TIME + SETTLE_TIME
	for k in range(1, FLOORS):
		s += floor_time(k)
	return s


func floor_time(k: int) -> float:
	return 9.0 - 0.4 * k
