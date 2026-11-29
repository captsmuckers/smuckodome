extends "res://scripts/lobby/part.gd"
## Lobby toys: the garage (karts and the old joyride vehicles drive themselves home when flipped or
## left lying around), the toy rack (paint markers, a foam rocket launcher, a leaf blower, frisbees,
## helium balloons) and the trampoline. Rack toys go back to the rack by themselves after a while.
##
## Balloons: grab one and it ties itself to you. 1 floats you up slowly, 3 (the limit) faster, never
## above MAX_H. Use lets one go; with none left you come down gently. Slaps, paint and rockets pop them.
## Paint markers reuse Backyard Paintball's aim (scripts/modes/paintball.gd aim_shot) and paint look:
## cosmetic splats and a nudge, nothing else. Refill by putting the marker back on the rack.

const Paintball = preload("res://scripts/modes/paintball.gd")

const VEH_FLIP_T := 3.0       # upside down this long: back to the garage
const VEH_ABANDON := 25.0     # left empty away from its bay this long: back to the garage
const RACK_IDLE := 15.0       # a rack toy lying around this long goes back
const BALLOON_IDLE := 4.0
const BALLOON_AWAY := 3.5     # a balloon you let go floats off this long, then it's back on the post
const RESPAWN_T := 3.0        # popped/lost toys reappear after this
const MAX_H := 8.0            # balloon ceiling (player centre height)
const RISE := [0.0, 1.0, 1.8, 2.6]   # rise speed (m/s) by number of balloons
const MAX_BALLOONS := 3
const FALL_V := 2.5           # gentle fall after your last balloon
const PAINT_MAX := 25
const PAINT_CD := 0.16
const PAINT_REFILL := 12.0    # per second, at the rack
const RPG_CD := 2.5
const ROCKET_SPEED := 15.0
const ROCKET_LIFE := 3.0
const BLAST_R := 5.0
const BLOWER_LEN := 6.5
const BLOWER_DEG := 32.0
const TRAMP_V := 9.5
const POOL := Vector3(-11, 0, -1)   # the sad kiddie pool washes paint off
const POOL_R := 1.6

const BALLOON_COLS := [Color(1, 0.35, 0.45), Color(1, 0.85, 0.25), Color(0.45, 0.75, 1), Color(0.7, 0.45, 1)]
const KART_LOOKS := [["car/kart-oodi", Color(0.9, 0.25, 0.2)], ["car/kart-ooli", Color(0.25, 0.5, 0.95)],
	["car/kart-oopi", Color(0.3, 0.8, 0.35)], ["car/kart-oodi", Color(0.95, 0.8, 0.2)]]

var slots: Array = []         # {kind "veh"/"toy", data, home: Transform3D, id, idle, flip, wait}
var floats := {}              # pid -> [balloon eids], bottom first
var _fall := {}               # pid -> true while coming down gently
var _prev_b := {}
var _cd := {}                 # pid -> paint cooldown
var _rcd := {}                # rpg slot -> cooldown
var ammo := {}                # paint slot -> paint left (float)
var _dry_t := {}
var _shots: Array = []
var _shot_id := 1
var _rockets := {}            # eid -> {t, by}
var _gust_t := {}
var _painted := {}            # eid -> true (has paint on it)
var _wash_t := 0.0
var _sync_t := 0.0
var _sent := {}
var abandon_v := VEH_ABANDON  # labs shorten these
var rack_idle := RACK_IDLE
var stats := {"paint_shots": 0, "paint_hits": 0, "splats": 0, "rockets": 0, "blasts": 0, "pops": 0, "returns": 0, "let_go": 0}

# client
var _me := {}
var _blobs := {}
var _splats: Array = []
var _paint := {}


# ------------------------------------------------------------------ setup

func server_start() -> void:
	var g := Yard.GARAGE
	for i in 4:
		var lk: Array = KART_LOOKS[i]
		_slot("veh", {"kind": "kart", "model": lk[0], "color": lk[1]}, Vector3(Yard.BAY_X[i], 0.6, g.z), 0.0)
	_slot("veh", {"kind": "cart"}, Vector3(Yard.BAY_X[4], 0.7, g.z), 0.0)
	_slot("veh", {"kind": "chair"}, Vector3(Yard.BAY_X[5], 0.7, g.z), 0.0)
	_slot("veh", {"kind": "mower"}, Vector3(Yard.BAY_X[6], 0.7, g.z), 0.0)
	_slot("veh", {"kind": "tub"}, Vector3(-11.5, 0.8, 23.0), 0.0)
	_slot("veh", {"kind": "hottub"}, Vector3(-7.0, 0.9, 23.0), 0.0)
	var top := Yard.RACK + Vector3(0, Yard.BENCH_H + 0.05, 0.15)
	for i in 2:
		var c: Color = [Color(1, 0.4, 0.75), Color(0.35, 0.9, 0.5)][i]
		_slot("toy", {"toy": "paintgun", "tool": "paintgun", "name": "paint marker", "parts": Paintball._marker_parts(c, false),
			"mass": 1.5, "fragility": 0.0}, top + Vector3(-2.9 + i * 0.9, 0.1, 0), 0.0)
	_slot("toy", {"toy": "rpg", "tool": "rpg", "name": "foam rocket launcher", "mass": 2.5, "fragility": 0.0, "parts": [
		{"shape": "cyl", "radius": 0.11, "height": 0.95, "rot": Vector3(90, 0, 0), "color": Color(0.35, 0.6, 0.3)},
		{"shape": "cyl", "radius": 0.12, "height": 0.08, "rot": Vector3(90, 0, 0), "offset": Vector3(0, 0, -0.46), "color": Color(1, 0.55, 0.15), "nocol": true},
		{"size": Vector3(0.08, 0.22, 0.1), "offset": Vector3(0, -0.16, 0.08), "color": Color(0.15, 0.15, 0.17), "nocol": true},
	]}, top + Vector3(-0.8, 0.12, 0), 90.0)
	_slot("toy", {"toy": "blower", "tool": "blower", "name": "leaf blower", "mass": 3.0, "fragility": 0.0, "parts": [
		{"size": Vector3(0.3, 0.3, 0.4), "color": Color(0.95, 0.5, 0.1)},
		{"shape": "cyl", "radius": 0.07, "height": 0.7, "rot": Vector3(90, 0, 0), "offset": Vector3(0, -0.05, -0.5), "color": Color(0.25, 0.25, 0.27)},
	]}, top + Vector3(0.8, 0.16, 0), 0.0)
	for i in 2:
		_slot("toy", {"toy": "frisbee", "name": "frisbee", "shape": "cyl", "radius": 0.28, "height": 0.05,
			"color": [Color(1, 0.3, 0.3), Color(0.3, 0.6, 1)][i], "mass": 0.3, "gravity": 0.45, "damp": 0.15, "bounce": 0.3,
			"fragility": 0.0}, top + Vector3(2.0 + i * 0.75, 0.04, 0), 0.0)
	for i in 4:
		_slot("toy", {"toy": "balloon", "name": "balloon", "mass": 0.15, "gravity": 0.0, "damp": 2.5, "adamp": 3.0, "fragility": 0.0, "parts": [
			{"shape": "sphere", "radius": 0.36, "color": BALLOON_COLS[i]},
			{"shape": "cyl", "radius": 0.012, "height": 1.3, "offset": Vector3(0, -1.0, 0), "color": Color(0.95, 0.95, 0.95), "nocol": true},
		]}, Yard.BALLOON_POST + Vector3(-0.5 + (i % 2) * 1.0, 2.1 + (i / 2) * 0.45, -0.25 + (i / 2) * 0.5), 0.0)
	for i in slots.size():
		_spawn_slot(i)


func _slot(kind: String, data: Dictionary, pos: Vector3, yaw: float) -> void:
	slots.append({"kind": kind, "data": data, "home": Transform3D(Basis(Vector3.UP, deg_to_rad(yaw)), pos), "id": 0, "idle": 0.0, "flip": 0.0, "wait": -1.0})


func _spawn_slot(i: int) -> void:
	var s: Dictionary = slots[i]
	var e = game.spawn("vehicle" if s.kind == "veh" else "prop", s.home, s.data)
	e.set_meta("slot", i)
	s.id = e.eid
	s.idle = 0.0
	s.flip = 0.0
	s.wait = -1.0
	if s.data.get("toy", "") == "paintgun" and not ammo.has(i):
		ammo[i] = float(PAINT_MAX)


func slot_entity(toy: String, n := 0):
	for s in slots:
		if s.data.get("toy", s.data.get("kind", "")) == toy:
			if n == 0:
				return alive(s.id)
			n -= 1
	return null


func home_of(e) -> Transform3D:
	return slots[int(e.get_meta("slot", 0))].home


# ------------------------------------------------------------------ server tick

func tick(dt: float) -> void:
	for k in _cd.keys():
		_cd[k] = maxf(0.0, _cd[k] - dt)
	for k in _rcd.keys():
		_rcd[k] = maxf(0.0, _rcd[k] - dt)
	_tick_inputs()
	_tick_slots(dt)
	_tick_floats(dt)
	_tick_tramp()
	_tick_shots(dt)
	_tick_rockets(dt)
	_tick_refill(dt)
	_tick_wash(dt)
	_sync(dt)


func _tick_inputs() -> void:
	for p in mode.players():
		var pid: int = p.peer_id
		var b: int = game.inputs.get(pid, {}).get("b", 0)
		var pressed: int = b & ~int(_prev_b.get(pid, 0))
		_prev_b[pid] = b
		# (Use is free while floating: the lobby has no tape, and you can't reach a vehicle up there)
		if (pressed & 8) and p.vehicle == null and not floats.get(pid, []).is_empty():
			let_go(p)


func _tick_slots(dt: float) -> void:
	for i in slots.size():
		var s: Dictionary = slots[i]
		var e = alive(s.id)
		if e == null:
			if s.wait < 0.0:
				s.wait = RESPAWN_T
			s.wait -= dt
			if s.wait <= 0.0:
				_spawn_slot(i)
			continue
		var home: Vector3 = s.home.origin
		if s.kind == "veh":
			s.flip = s.flip + dt if e.global_basis.y.dot(Vector3.UP) < 0.35 else 0.0
			var empty: bool = e.crew().is_empty()
			s.idle = s.idle + dt if empty and e.global_position.distance_to(home) > 3.0 else 0.0
			if s.flip > VEH_FLIP_T or s.idle > abandon_v or e.global_position.y < -3.0:
				_return(s, e)
			continue
		if e.has_meta("float_pid") or held(e):
			s.idle = 0.0
			continue
		var toy: String = s.data.toy
		var limit := rack_idle
		if e.has_meta("let_go"):
			limit = BALLOON_AWAY
		elif toy == "balloon":
			limit = BALLOON_IDLE
		s.idle = s.idle + dt if e.global_position.distance_to(home) > 1.2 or e.has_meta("let_go") else 0.0
		if s.idle > limit:
			_return(s, e)


func _return(s: Dictionary, e) -> void:
	stats.returns += 1
	game.fx("poof", e.global_position, 0.6)
	if s.kind == "veh":
		e.eject_all(false)
	else:
		drop_all(e)
		e.remove_meta("let_go")
		if s.data.toy == "balloon":
			e.gravity_scale = 0.0
			e.linear_damp = 2.5
	put(e, s.home)
	s.idle = 0.0
	s.flip = 0.0
	game.fx("poof", s.home.origin, 0.4)


# ------------------------------------------------------------------ balloons

func balloons_of(pid: int) -> int:
	return floats.get(pid, []).size()


func _tick_floats(dt: float) -> void:
	# Grabbing a balloon ties it to you.
	for p in mode.players():
		var g = p.grab_target
		if g != null and is_instance_valid(g) and toy_of(g) == "balloon" and not g.has_meta("float_pid"):
			p._release()
			p.grab_lock = true
			if balloons_of(p.peer_id) >= MAX_BALLOONS:
				note(p.peer_id, "Three balloons is the limit", false)
			elif p.vehicle == null:
				_attach(p, g)
	var t := Time.get_ticks_msec() * 0.001
	for pid in floats.keys():
		var p = game.players_by_peer.get(pid)
		var list: Array = floats[pid]
		if p == null or not is_instance_valid(p):
			for id in list.duplicate():
				var b = alive(id)
				if b != null:
					_detach(pid, b, false)
			floats.erase(pid)
			continue
		for id in list.duplicate():
			if alive(id) == null:
				list.erase(id)
		if list.is_empty():
			floats.erase(pid)
			_fall[pid] = true
			continue
		for i in list.size():
			var b = alive(list[i])
			var off := [Vector3(0.25, 2.3, 0.1), Vector3(-0.35, 2.15, 0.15), Vector3(0.05, 2.55, -0.2)][i % 3] as Vector3
			off += Vector3(sin(t * 1.3 + i) * 0.08, sin(t * 2.0 + i * 2.0) * 0.06, 0)
			b.global_transform = Transform3D(Basis(Vector3.FORWARD, sin(t * 1.1 + i) * 0.12), p.global_position + off)
		if p.vehicle != null:
			continue
		var y: float = p.global_position.y
		var vy: float = p.linear_velocity.y
		var want: float = RISE[mini(list.size(), MAX_BALLOONS)]
		if y > MAX_H - 1.0:
			want = minf(want, (MAX_H - y) * 1.5)   # eases to a hover at the ceiling
		p.apply_central_force(Vector3.UP * p.mass * (9.8 + (want - vy) * 5.0))
		if y > MAX_H:   # hard ceiling
			p.global_position.y = MAX_H
			if vy > 0.0:
				p.linear_velocity.y = 0.0
	# Coming down gently after the last balloon
	for pid in _fall.keys():
		var p = game.players_by_peer.get(pid)
		if p == null or not is_instance_valid(p) or p.vehicle != null or floats.has(pid) or p._ground() != null:
			_fall.erase(pid)
			continue
		var vy: float = p.linear_velocity.y
		if vy < -FALL_V:
			p.apply_central_force(Vector3.UP * p.mass * (9.8 + (-FALL_V - vy) * 6.0))


func _attach(p, b) -> void:
	var pid: int = p.peer_id
	drop_all(b)
	b.freeze_mode = RigidBody3D.FREEZE_MODE_KINEMATIC
	b.freeze = true
	b.set_meta("float_pid", pid)
	b.set_meta("nograb", true)
	b.remove_meta("let_go")
	var list: Array = floats.get(pid, [])
	list.append(b.eid)
	floats[pid] = list
	_fall.erase(pid)
	sfx("grab", b.global_position, 0.6, 1.6)
	if list.size() == 1:
		note(pid, "Up you go!  {use} lets a balloon go", false)


## Let a balloon go (the top one): it floats off and comes back to the post.
func let_go(p) -> void:
	var list: Array = floats.get(p.peer_id, [])
	if list.is_empty():
		return
	var b = alive(list.back())
	if b != null:
		_detach(p.peer_id, b, false)
	stats.let_go += 1


## Pop one of this player's balloons (slap, paint, rocket). by = who did it.
func pop(p, by: int, which = null) -> void:
	var list: Array = floats.get(p.peer_id, [])
	if list.is_empty():
		return
	var b = which if which != null else alive(list.back())
	if b == null:
		return
	_detach(p.peer_id, b, true)
	stats.pops += 1
	if by != 0 and by != p.peer_id:
		game.announce("%s popped %s's balloon" % [mode.pname_of(by), p.pname])


func _detach(pid: int, b, popped: bool) -> void:
	var list: Array = floats.get(pid, [])
	list.erase(b.eid)
	b.remove_meta("float_pid")
	b.remove_meta("nograb")
	if list.is_empty():
		floats.erase(pid)
		_fall[pid] = true
	if popped:
		game.fx("poof", b.global_position, 0.7)
		sfx("kart_pop", b.global_position, 1.0, 1.3)
		game.despawn(b.eid)   # the slot brings a fresh one back to the post
		return
	b.freeze = false
	b.gravity_scale = -0.25
	b.linear_damp = 0.4
	b.linear_velocity = Vector3(randf_range(-0.4, 0.4), 1.2, randf_range(-0.4, 0.4))
	b.set_meta("let_go", true)


func on_slap(a, b) -> void:
	if b != null and b.has_meta("is_player") and balloons_of(b.peer_id) > 0:
		pop(b, a.peer_id)


# ------------------------------------------------------------------ tools (held + hold Slap)

func on_tool(p, t, dt: float) -> void:
	match toy_of(t):
		"paintgun":
			_fire_paint(p, t)
		"rpg":
			_fire_rocket(p, t)
		"blower":
			_blow(p, t, dt)


## Toward the crosshair (player.gd crosshair: look up to hit high), for a shot at `speed` with gravity `g`.
func _aim_dir(p, origin: Vector3, ex: Array, held = null, speed := Paintball.SHOT_SPEED, g := Paintball.SHOT_G) -> Vector3:
	var xh: Dictionary = p.crosshair(held)
	var res: Array = Paintball.aim_shot(origin, p.aim, -99, [], p.get_world_3d().direct_space_state, ex, xh.get("p"), speed, g)
	return res[0]


func _fire_paint(p, t) -> void:
	var pid: int = p.peer_id
	if _cd.get(pid, 0.0) > 0.0:
		return
	var slot := int(t.get_meta("slot", 0))
	if float(ammo.get(slot, 0.0)) < 1.0:
		_cd[pid] = 0.3
		var now := Time.get_ticks_msec() * 0.001
		if now > float(_dry_t.get(pid, 0.0)):
			_dry_t[pid] = now + 2.5
			note(pid, "OUT OF PAINT!  Put the marker back on the toy rack to refill")
		return
	ammo[slot] = float(ammo[slot]) - 1.0
	_cd[pid] = PAINT_CD
	var origin: Vector3 = t.global_position + p.aim_flat * 0.4 + Vector3.UP * 0.05
	var dir := _aim_dir(p, origin, [p.get_rid(), t.get_rid()], t)
	dir = dir.rotated(Vector3.UP, randf_range(-0.02, 0.02))
	var col: Color = p.color
	var s := {"id": _shot_id, "pos": origin, "vel": dir * Paintball.SHOT_SPEED + p.linear_velocity * 0.3, "by": pid, "t": 0.0,
		"rid": [p.get_rid(), t.get_rid()], "col": col}
	_shot_id += 1
	_shots.append(s)
	stats.paint_shots += 1
	bcast("_c_shot", [s.id, origin, s.vel, col])


func _tick_shots(dt: float) -> void:
	if _shots.is_empty():
		return
	var space: PhysicsDirectSpaceState3D = get_world_3d().direct_space_state
	var ps: Array = mode.players()
	var keep: Array = []
	for s in _shots:
		s.t += dt
		var pos: Vector3 = s.pos
		var vel: Vector3 = s.vel + Vector3.DOWN * Paintball.SHOT_G * dt
		var nxt := pos + vel * dt
		s.vel = vel
		var done := false
		for p in ps:
			if p.peer_id == s.by or p.vehicle != null:
				continue
			if Paintball._seg_seg_dist(pos, nxt, p.global_position + Vector3.DOWN * 0.5, p.global_position + Vector3.UP * 0.6) < 0.5:
				var push := Vector3(vel.x, 0, vel.z).normalized()
				p.apply_central_impulse((push * 2.2 + Vector3.UP * 0.8) * p.mass)   # a nudge, no knockdown
				_painted[p.eid] = true
				stats.paint_hits += 1
				bcast("_c_hit", [s.id, nxt, -push, s.col, p.eid, p.to_local(nxt)])
				done = true
				break
		if not done:
			var rq := PhysicsRayQueryParameters3D.create(pos, nxt)
			rq.exclude = s.rid
			rq.collision_mask = 1
			var hit := space.intersect_ray(rq)
			if not hit.is_empty():
				done = true
				var c = hit.collider
				var hp: Vector3 = hit.position
				var eid := 0
				var local := hp
				if c is RigidBody3D and c.get("eid") != null:
					if c.has_meta("float_pid"):   # shot someone's balloon
						var holder = game.players_by_peer.get(int(c.get_meta("float_pid")))
						if holder != null:
							pop(holder, int(s.by), c)
						bcast("_c_hit", [s.id, hp, hit.normal, s.col, -1, Vector3.ZERO])
						continue
					if not c.freeze:
						c.apply_impulse(vel.normalized() * 2.5, hp - c.global_position)
					eid = c.eid
					local = c.to_local(hp)
					_painted[eid] = true
				stats.splats += 1
				bcast("_c_hit", [s.id, hp, hit.normal, s.col, eid, local])
		if not done and (s.t > 2.5 or nxt.y < -2.0):
			done = true
			bcast("_c_hit", [s.id, Vector3.ZERO, Vector3.ZERO, s.col, -1, Vector3.ZERO])
		s.pos = nxt
		if not done:
			keep.append(s)
	_shots = keep


func _tick_refill(dt: float) -> void:
	for slot in ammo.keys():
		var e = alive(slots[slot].id)
		if e != null and e.global_position.distance_to(slots[slot].home.origin) < 3.0 and ammo[slot] < PAINT_MAX:
			ammo[slot] = minf(PAINT_MAX, ammo[slot] + PAINT_REFILL * dt)


func _tick_wash(dt: float) -> void:
	_wash_t += dt
	if _wash_t < 1.0:
		return
	_wash_t = 0.0
	for p in mode.players():
		var d := Vector2(p.global_position.x - POOL.x, p.global_position.z - POOL.z).length()
		if d < POOL_R and p.global_position.y < 1.6 and _painted.has(p.eid):
			_painted.erase(p.eid)
			game.fx("splash", p.global_position, 0.6)
			bcast("_c_wash", [p.eid])


func _fire_rocket(p, t) -> void:
	var slot := int(t.get_meta("slot", 0))
	if _rcd.get(slot, 0.0) > 0.0:
		return
	_rcd[slot] = RPG_CD
	var dir := _aim_dir(p, t.global_position, [p.get_rid(), t.get_rid()], t, ROCKET_SPEED, 9.8 * 0.2)
	var origin: Vector3 = t.global_position + dir * 0.95 + Vector3.UP * 0.05
	var r = game.spawn("prop", Transform3D(Basis.looking_at(dir, Vector3.UP), origin), {"toy": "rocket", "name": "",
		"mass": 0.8, "gravity": 0.2, "damp": 0.0, "adamp": 2.0, "fragility": 0.0, "splat": true, "splat_fx": "poof",
		"nograb": true, "life": ROCKET_LIFE + 1.0, "vel": dir * ROCKET_SPEED, "parts": [
			{"size": Vector3(0.16, 0.16, 0.5), "color": Color(0.35, 0.6, 0.3)},
			{"shape": "sphere", "radius": 0.13, "offset": Vector3(0, 0, -0.28), "color": Color(1, 0.55, 0.15)},
			{"size": Vector3(0.42, 0.03, 0.14), "offset": Vector3(0, 0, 0.22), "color": Color(1, 0.85, 0.2), "nocol": true},
		]})
	r.set_meta("last_toucher", p.peer_id)
	r.add_collision_exception_with(p)
	r.add_collision_exception_with(t)
	_rockets[r.eid] = {"t": 0.0, "by": p.peer_id}
	p.apply_central_impulse(-dir * 120.0)
	game.fx("poof", origin, 0.5)
	stats.rockets += 1


func _tick_rockets(dt: float) -> void:
	for id in _rockets.keys():
		var r = alive(id)
		if r == null:
			_rockets.erase(id)
			continue
		_rockets[id].t += dt
		if _rockets[id].t > ROCKET_LIFE:
			var by: int = _rockets[id].by
			_rockets.erase(id)
			_blast(r.global_position, by)
			game.despawn(id)


## Rockets splat on whatever they touch (prop.gd "splat"): big comedy blast, no damage.
func on_splat(prop, _body) -> void:
	if toy_of(prop) == "rocket" and _rockets.has(prop.eid):
		var by: int = _rockets[prop.eid].by
		_rockets.erase(prop.eid)
		_blast(prop.global_position, by)


func _blast(pos: Vector3, by: int) -> void:
	stats.blasts += 1
	game.fx("boom", pos, 1.3)
	var victims: Array = []
	for e in game.entities.values():
		if not is_instance_valid(e) or not (e is RigidBody3D) or e.freeze:
			continue
		var to: Vector3 = e.global_position - pos
		var d := to.length()
		if d > BLAST_R or toy_of(e) == "rocket":
			continue
		var k := 1.0 - d / BLAST_R
		var flat := Vector3(to.x, 0, to.z)
		flat = flat.normalized() if flat.length() > 0.1 else Vector3(randf_range(-1, 1), 0, randf_range(-1, 1)).normalized()
		if e.has_meta("is_player"):
			e.apply_central_impulse((flat * 9.0 + Vector3.UP * 7.5) * (0.35 + 0.65 * k) * e.mass)
			e.angular_velocity += Vector3(randf_range(-5, 5), 0, randf_range(-5, 5))
			e.knock(0.6 + 1.2 * k)
			if balloons_of(e.peer_id) > 0:
				pop(e, by)
			if e.peer_id != by:
				victims.append(e.pname)
		elif e.has_meta("is_vehicle"):
			e.apply_central_impulse((flat * 4.0 + Vector3.UP * 3.0) * k * e.mass)
		else:
			e.apply_central_impulse((flat * 6.0 + Vector3.UP * 4.0) * k * minf(e.mass, 20.0))
			e.set_meta("last_toucher", by)
	if not victims.is_empty():
		game.announce("%s foam-rocketed %s" % [mode.pname_of(by), ", ".join(PackedStringArray(victims))])


func _blow(p, t, dt: float) -> void:
	var dir: Vector3 = p.aim_flat
	var origin: Vector3 = t.global_position
	for e in game.entities.values():
		if e == p or e == t or not is_instance_valid(e) or not (e is RigidBody3D) or e.freeze or e.has_meta("is_vehicle"):
			continue
		var to: Vector3 = e.global_position - origin
		var flat := Vector3(to.x, 0, to.z)
		var d := flat.length()
		if d > BLOWER_LEN or d < 0.1 or absf(to.y) > 3.0 or dir.angle_to(flat / d) > deg_to_rad(BLOWER_DEG):
			continue
		var k := 1.0 - d / BLOWER_LEN
		if e.has_meta("is_player"):
			e.apply_central_force((dir * 1100.0 + Vector3.UP * 120.0) * k)
		else:
			e.apply_central_force(dir * minf(e.mass, 15.0) * 30.0 * k)
	p.apply_central_force(-dir * 150.0)
	_gust_t[p.peer_id] = float(_gust_t.get(p.peer_id, 0.0)) - dt
	if _gust_t[p.peer_id] <= 0.0:
		_gust_t[p.peer_id] = 0.12
		bcast("_c_gust", [origin + dir * 0.6, dir])


# ------------------------------------------------------------------ trampoline

func _tick_tramp() -> void:
	var tp := Yard.TRAMP
	for e in game.entities.values():
		if not is_instance_valid(e) or not (e is RigidBody3D) or e.freeze or e.has_meta("is_vehicle"):
			continue
		var d := Vector2(e.global_position.x - tp.x, e.global_position.z - tp.z).length()
		if d > Yard.TRAMP_R:
			continue
		var feet: float = e.global_position.y - (0.85 if e.has_meta("is_player") else 0.25)
		if feet > Yard.TRAMP_TOP - 0.15 and feet < Yard.TRAMP_TOP + 0.35 and e.linear_velocity.y < 1.0:
			e.linear_velocity.y = TRAMP_V
			if e.has_meta("is_player"):
				game.fx("poof", e.global_position + Vector3.DOWN * 0.8, 0.4)


# ------------------------------------------------------------------ what your screen needs to know

func _sync(dt: float) -> void:
	_sync_t += dt
	if _sync_t < 0.15:
		return
	_sync_t = 0.0
	for p in mode.players():
		var pid: int = p.peer_id
		var d := {"bal": balloons_of(pid)}
		var g = p.grab_target
		if g != null and is_instance_valid(g):
			var slot := int(g.get_meta("slot", -1))
			match toy_of(g):
				"paintgun":
					d["ammo"] = int(ammo.get(slot, 0.0))
				"rpg":
					d["rcd"] = snappedf(float(_rcd.get(slot, 0.0)), 0.1)
		if _sent.get(pid, {}) != d:
			_sent[pid] = d
			to_peer(pid, "_c_me", [d])


@rpc("authority", "call_remote", "reliable")
func _c_me(d: Dictionary) -> void:
	_me = d


func prompt(p) -> String:
	var h = held_by(p)
	var bal := int(_me.get("bal", 0))
	var up := ("    {use} Let a balloon go (%d)" % bal) if bal > 0 else ""
	match toy_of(h):
		"paintgun":
			var a := int(_me.get("ammo", PAINT_MAX))
			if a <= 0:
				return "=OUT OF PAINT: put it back on the toy rack    {grab} Put it down" + up
			return "={slap} Fire paint (hold)  %d/%d    {grab} Put it down%s" % [a, PAINT_MAX, up]
		"rpg":
			if float(_me.get("rcd", 0.0)) > 0.0:
				return "=Reloading the rocket...    {grab} Put it down" + up
			return "={slap} Fire a foam rocket    {grab} Put it down" + up
		"blower":
			return "={slap} Blow (hold)    {grab} Put it down" + up
		"frisbee":
			return "Hold {slap} and let go to fling it" + up
	return up.strip_edges()


# ------------------------------------------------------------------ client visuals (every peer that draws)

@rpc("authority", "call_remote", "unreliable")
func _c_shot(id: int, pos: Vector3, vel: Vector3, col: Color) -> void:
	var mi := MeshInstance3D.new()
	var sm := SphereMesh.new()
	sm.radius = 0.09
	sm.height = 0.18
	sm.radial_segments = 8
	sm.rings = 4
	mi.mesh = sm
	mi.material_override = Paintball._paint_mat(col)
	add_child(mi)
	mi.global_position = pos
	_blobs[id] = [mi, vel, 0.0]
	AudioS.at("impact_light", pos, 0.35, 2.4)


@rpc("authority", "call_remote", "unreliable")
func _c_hit(id: int, pos: Vector3, normal: Vector3, col: Color, eid: int, local: Vector3) -> void:
	var b = _blobs.get(id)
	if b != null:
		if is_instance_valid(b[0]):
			b[0].queue_free()
		_blobs.erase(id)
	if eid < 0:
		return
	AudioS.at("splat", pos, 0.5, 1.4)
	var ent = game.entities.get(eid) if eid != 0 else null
	if ent != null and is_instance_valid(ent):
		var blob := MeshInstance3D.new()
		var sm := SphereMesh.new()
		sm.radius = 0.15
		sm.height = 0.18
		blob.mesh = sm
		blob.material_override = Paintball._paint_mat(col)
		ent.add_child(blob)
		blob.position = local
		var list: Array = _paint.get(eid, [])
		list.append(blob)
		while list.size() > 10:
			var old = list.pop_front()
			if is_instance_valid(old):
				old.queue_free()
		_paint[eid] = list
	else:
		_splat_at(pos, normal, col, randf_range(0.22, 0.38))
	Fx.spawn(self, "splat", pos, 0.35)


func _splat_at(pos: Vector3, normal: Vector3, col: Color, r: float) -> void:
	var mi := MeshInstance3D.new()
	var cm := CylinderMesh.new()
	cm.top_radius = r
	cm.bottom_radius = r
	cm.height = 0.02
	cm.radial_segments = 10
	mi.mesh = cm
	mi.material_override = Paintball._paint_mat(col)
	add_child(mi)
	var n := normal.normalized() if normal.length() > 0.1 else Vector3.UP
	var x := n.cross(Vector3.FORWARD if absf(n.z) < 0.9 else Vector3.RIGHT).normalized()
	mi.global_transform = Transform3D(Basis(x, n, x.cross(n)).rotated(n, randf() * TAU), pos + n * 0.015)
	_splats.append(mi)
	while _splats.size() > 150:
		var old = _splats.pop_front()
		if is_instance_valid(old):
			old.queue_free()


@rpc("authority", "call_remote", "reliable")
func _c_wash(eid: int) -> void:
	for b in _paint.get(eid, []):
		if is_instance_valid(b):
			b.queue_free()
	_paint.erase(eid)


@rpc("authority", "call_remote", "unreliable")
func _c_gust(pos: Vector3, dir: Vector3) -> void:
	Fx.spawn(self, "poof", pos + dir * randf_range(0.3, 2.5) + Vector3(0, randf_range(-0.2, 0.3), 0), 0.25)
	if randf() < 0.25:
		AudioS.at("steam", pos, 0.4, 1.6)


func _process(dt: float) -> void:
	if Net.dedicated or _blobs.is_empty():
		return
	for id in _blobs.keys():
		var b: Array = _blobs[id]
		b[2] += dt
		if not is_instance_valid(b[0]) or b[2] > 2.6:
			if is_instance_valid(b[0]):
				b[0].queue_free()
			_blobs.erase(id)
			continue
		var v: Vector3 = b[1] + Vector3.DOWN * Paintball.SHOT_G * dt
		b[1] = v
		b[0].global_position += v * dt
