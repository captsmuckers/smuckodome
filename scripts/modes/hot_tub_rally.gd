extends "res://scripts/modes/mode.gd"
## Co-op crew racing. A hot tub on wheels, four seats, one winding suburban hill.
## Driver drives like a car (gas/brake + steer, Jump = boost). Crew presses Grab (left click / RT) to PADDLE: in sync
## and you fly. Crew can shove each other overboard (Slap / right click). Fell out? Run after it and hop back in (Use / E).
## Three heats per crew (the driver rotates); the best heat counts. Every crew member still aboard at the
## finish takes 1.5 s off. Moving hazards: cars backing across the road, giant sprinklers, rolling bins.

const WP := [
	Vector3(0, 20, 0), Vector3(0, 17.5, -30), Vector3(18, 15, -48), Vector3(18, 12.5, -76),
	Vector3(-6, 10, -94), Vector3(-6, 7.5, -116), Vector3(14, 5, -132), Vector3(14, 3, -154),
	Vector3(-2, 1.4, -170), Vector3(-2, 0, -190),
]
const HEATS := 3
const HEAT_MAX := 75.0     # longer than this = DNF for that heat
const ROAD_W := 9.0
const CREW_BONUS := 1.5
## [segment, t along it, lateral offset, kind]
const OBSTACLES := [
	[0, 0.8, 2.5, "cans"],
	[1, 0.5, 0.0, "ramp"],
	[2, 0.3, 2.5, "car"], [2, 0.75, -2.5, "boxes"],
	[3, 0.25, 1.0, "pool"], [3, 0.75, -2.0, "cans"],
	[4, 0.7, -2.5, "car"], [4, 0.75, 2.0, "boxes"],
	[5, 0.35, 0.0, "ramp"],
	[6, 0.3, -2.0, "cans"], [6, 0.8, 2.6, "car"],
	[7, 0.55, 0.0, "boxes"],
]
## Moving hazards: [segment, t, kind]
##   crosser: a car backing out across the road and back; spinner: a giant lawn sprinkler arm;
##   roller: garbage bins rolling down the hill at you every few seconds.
const DYNAMIC := [
	[0, 0.45, "crosser"], [1, 0.15, "roller"], [2, 0.55, "spinner"], [3, 0.5, "crosser"],
	[5, 0.15, "roller"], [5, 0.7, "spinner"], [6, 0.55, "crosser"], [7, 0.3, "spinner"], [8, 0.2, "roller"],
]
## Which side curbs exist per segment [left, right] (gaps = shortcuts into the void)
const CURBS := [[1, 1], [1, 0], [0, 1], [1, 1], [1, 0], [0, 1], [1, 1], [1, 0], [1, 1]]

var tubs: Array = []       # vehicle nodes
var crews: Array = []      # per tub: Array of peer ids
var tub_state: Array = []  # "count" | "run" | "done"
var tub_t: Array = []      # count-down or run time
var heat_n: Array = []     # heats run per tub
var best := {}             # tub index -> best adjusted time
var best_line := {}        # tub index -> description
var shoves := {}           # peer -> crewmates shoved overboard
var synced := {}           # peer -> synced paddles
var _assigned := {}        # peer -> tub index
var times: Array = []      # per tub: Array of heat times (-1 = DNF)
var movers: Array = []     # [kinematic node, kind, base Transform3D, right Vector3, phase]
var _roll_t := 0.0
var _hz_t := 0.0


func _init() -> void:
	cam_dist = 9.0
	cam_pitch = -16.0
	title = "HOT TUB RALLY"
	blurb = "Driver drives. Crew: left click / RT to paddle (in sync = FAST).\nRight click shoves a crewmate out. Fell out? Run after it and hop back in (E)."
	kill_y = -25.0
	time_left = 420.0
	cam_offset = Vector3(0, 12, 11)


func _seg_frame(i: int) -> Dictionary:
	var a: Vector3 = WP[i]
	var b: Vector3 = WP[i + 1]
	var f := Vector3(b.x - a.x, 0, b.z - a.z)
	var horiz := f.length()
	f /= horiz
	return {"a": a, "b": b, "f": f, "right": Vector3(-f.z, 0, f.x), "len": horiz}


func road_point(i: int, t: float, lat: float) -> Vector3:
	var fr := _seg_frame(i)
	return (fr.a as Vector3).lerp(fr.b, t) + (fr.right as Vector3) * lat


func build_static() -> void:
	var asphalt := Color(0.3, 0.3, 0.33)
	for i in WP.size() - 1:
		var fr := _seg_frame(i)
		var a: Vector3 = fr.a
		var b: Vector3 = fr.b
		var back := -(fr.f as Vector3)
		var yaw := rad_to_deg(atan2(-back.x, -back.z))
		var mid := (a + b) * 0.5 + Vector3.DOWN * 0.1
		Build.ramp(self, ROAD_W, fr.len, a.y - b.y, mid, yaw, asphalt)
		# centre line
		var ang := rad_to_deg(atan2(a.y - b.y, fr.len))
		var bx := Basis.from_euler(Vector3(deg_to_rad(ang), deg_to_rad(yaw), 0))
		var slope := sqrt(fr.len * fr.len + (a.y - b.y) * (a.y - b.y))
		Build.box(self, Vector3(0.15, 0.02, slope * 0.9), mid + bx.y * 0.11, Color(0.95, 0.85, 0.2), Vector3(ang, yaw, 0), false)
		for side in 2:
			if CURBS[i][side] == 0:
				continue
			var off := bx.x * (ROAD_W * 0.5) * (-1.0 if side == 0 else 1.0) + bx.y * 0.3
			Build.box(self, Vector3(0.4, 0.5, slope), mid + off, Color(0.85, 0.85, 0.8), Vector3(ang, yaw, 0))
		# lawns and houses either side, far below the road so falling off hurts
		for side in [-1.0, 1.0]:
			var hp: Vector3 = (a + b) * 0.5 + (fr.right as Vector3) * side * 13.0
			if Build.model(self, "suburban/" + Build.HOUSES[(i * 3 + int(side + 1)) % Build.HOUSES.size()], Vector3(hp.x, hp.y - 6.0, hp.z), Vector3(7, 0, 0), yaw + (90.0 if side > 0 else -90.0)) != null:
				Build.collider(self, Vector3(5, 4, 6), Vector3(hp.x, hp.y - 4.0, hp.z), yaw)
			else:
				Build.box(self, Vector3(5, 4, 6), Vector3(hp.x, hp.y - 4.0, hp.z), [WALL, Color(0.8, 0.85, 0.95), Color(0.95, 0.85, 0.75)][i % 3], Vector3(0, yaw, 0))
	for i in range(1, WP.size() - 1):
		Build.cyl(self, ROAD_W * 0.5, 0.2, WP[i] + Vector3.DOWN * 0.1, asphalt)
	# Start and finish pads
	Build.box(self, Vector3(12, 0.4, 10), WP[0] + Vector3(0, -0.2, 4.0), asphalt)
	Build.label(self, "START", WP[0] + Vector3(0, 4.0, 2.0), 90, Color(1, 1, 0.6))
	var fin: Vector3 = WP[WP.size() - 1]
	Build.box(self, Vector3(16, 0.4, 16), fin + Vector3(0, -0.2, -4), Color(0.4, 0.4, 0.42))
	Build.box(self, Vector3(16, 0.05, 1.0), fin + Vector3(0, 0.03, 0), WHITE, Vector3.ZERO, false)
	Build.label(self, "FINISH", fin + Vector3(0, 4.5, 0), 110, Color(1, 0.5, 0.8))
	Build.box(self, Vector3(0.3, 4, 0.3), fin + Vector3(-7.5, 2, 0), WHITE)
	Build.box(self, Vector3(0.3, 4, 0.3), fin + Vector3(7.5, 2, 0), WHITE)
	Build.box(self, Vector3(16, 0.6, 0.3), fin + Vector3(0, 4, 0), Color(1, 0.4, 0.7))
	# The valley floor
	Build.box(self, Vector3(200, 0.2, 260), Vector3(5, -12, -80), GRASS, Vector3.ZERO, false)
	# Static obstacles
	for o in OBSTACLES:
		var pos := road_point(o[0], o[1], o[2])
		var fr := _seg_frame(o[0])
		var yaw := rad_to_deg(atan2(-(fr.f as Vector3).x, -(fr.f as Vector3).z))
		match o[3]:
			"car":
				Build.box(self, Vector3(1.8, 1.2, 4.0), pos + Vector3.UP * 0.6, [Color(0.8, 0.2, 0.2), Color(0.2, 0.4, 0.8), Color(0.9, 0.9, 0.9)][int(o[0]) % 3], Vector3(0, yaw, 0))
				Build.box(self, Vector3(1.6, 0.6, 2.0), pos + Vector3.UP * 1.5, Color(0.6, 0.8, 0.95), Vector3(0, yaw, 0))
			"ramp":
				Build.box(self, Vector3(4.0, 0.2, 3.0), pos + Vector3.UP * 0.35, Color(0.7, 0.45, 0.2), Vector3(14, yaw, 0))
			"pool":
				Build.cyl(self, 1.6, 0.3, pos + Vector3.UP * 0.15, Color(0.3, 0.7, 1.0))


func server_start() -> void:
	_spawn_hazards()
	for o in OBSTACLES:
		var pos := road_point(o[0], o[1], o[2])
		match o[3]:
			"cans":
				for k in 4:
					game.spawn("prop", pos + Vector3((k % 2) * 0.8 - 0.4, 0.6, (k / 2) * 0.8), {"shape": "cyl", "radius": 0.35, "height": 0.9,
						"color": Color(0.35, 0.45, 0.35), "mass": 6.0, "fragility": 0.0})
			"boxes":
				for k in 6:
					game.spawn("prop", pos + Vector3((k % 3) * 0.6 - 0.6, 0.35 + (k / 3) * 0.55, 0), {"size": Vector3(0.5, 0.5, 0.5),
						"color": Color(0.72, 0.56, 0.36), "mass": 4.0, "fragility": 0.0})


func _spawn_hazards() -> void:
	for dz in DYNAMIC:
		var pos := road_point(dz[0], dz[1], 0.0)
		var fr := _seg_frame(dz[0])
		var right: Vector3 = fr.right
		var fwd: Vector3 = fr.f
		var yaw := atan2(-fwd.x, -fwd.z)
		match dz[2]:
			"crosser":
				var k = game.spawn("kinematic", Transform3D(Basis(Vector3.UP, yaw + PI * 0.5), pos + Vector3.UP * 0.7), {"parts": [
					{"size": Vector3(4.0, 1.0, 1.8), "color": Color(0.85, 0.3, 0.25)},
					{"size": Vector3(2.0, 0.6, 1.6), "offset": Vector3(-0.3, 0.8, 0), "color": Color(0.6, 0.8, 0.95)},
				]})
				movers.append([k, "crosser", Transform3D(Basis(Vector3.UP, yaw + PI * 0.5), pos + Vector3.UP * 0.7), right, randf() * TAU])
			"spinner":
				var k2 = game.spawn("kinematic", Transform3D(Basis(), pos + Vector3.UP * 0.55), {"parts": [
					{"size": Vector3(ROAD_W - 1.0, 0.25, 0.3), "color": Color(0.95, 0.85, 0.2)},
					{"shape": "cyl", "radius": 0.35, "height": 0.6, "offset": Vector3(0, -0.2, 0), "color": Color(0.3, 0.3, 0.32)},
				]})
				movers.append([k2, "spinner", Transform3D(Basis(), pos + Vector3.UP * 0.55), right, randf() * TAU])
			"roller":
				movers.append([null, "roller", Transform3D(Basis(Vector3.UP, yaw), pos + Vector3.UP * 1.2), fwd, randf() * 3.0])


## Moving hazards, every server tick.
func _hazard_tick(dt: float) -> void:
	_hz_t += dt
	for m in movers:
		match m[1]:
			"crosser":
				# backs out across the road and pulls back in, pausing at each end
				var s := clampf(sin(_hz_t * 0.9 + m[4]) * 1.6, -1.0, 1.0)
				m[0].global_transform = Transform3D((m[2] as Transform3D).basis, (m[2] as Transform3D).origin + (m[3] as Vector3) * s * 3.2)
			"spinner":
				m[0].global_transform = Transform3D(Basis(Vector3.UP, _hz_t * 1.3 + m[4]), (m[2] as Transform3D).origin)
			"roller":
				m[4] -= dt
				if m[4] <= 0.0:
					m[4] = randf_range(3.5, 6.0)
					var xf: Transform3D = m[2]
					var lat: Vector3 = Vector3(-(m[3] as Vector3).z, 0, (m[3] as Vector3).x) * randf_range(-2.5, 2.5)
					game.spawn("prop", xf.origin + lat, {"shape": "cyl", "radius": 0.42, "height": 0.95, "rot": Vector3(0, 0, 90),
						"color": Color(0.3, 0.42, 0.32), "mass": 25.0, "fragility": 0.0, "life": 12.0, "name": "",
						"model": "furniture/trashcan", "vel": (m[3] as Vector3) * 6.0})


func _start_xf(ti: int) -> Transform3D:
	var off := Vector3((ti - (tubs.size() - 1) * 0.5) * 3.5, 0.9, 1.5)
	return Transform3D(Basis(), WP[0] + off)


func _ensure_tub(ti: int) -> void:
	while tubs.size() <= ti:
		var idx := tubs.size()
		var v = game.spawn("vehicle", WP[0] + Vector3(idx * 3.5, 0.9, 1.5), {"kind": "hottub", "color": [Color(0.55, 0.38, 0.25), Color(0.3, 0.35, 0.5), Color(0.5, 0.25, 0.3)][idx % 3]})
		tubs.append(v)
		crews.append([])
		tub_state.append("wait")
		tub_t.append(0.0)
		heat_n.append(0)
		times.append([])


func spawn_point(_pid: int, idx: int) -> Vector3:
	return WP[0] + Vector3((idx % 4) * 1.4 - 2.1, 1.3, 5.5 + (idx / 4) * 1.4)


func on_player_spawned(p) -> void:
	var ti := _assigned.size() / 4
	_assigned[p.peer_id] = ti
	_ensure_tub(ti)
	crews[ti].append(p.peer_id)
	if tub_state[ti] == "wait" or tub_state[ti] == "count":
		_reset_heat(ti)


## Put the whole crew back in their tub at the top; the driver rotates every heat.
func _reset_heat(ti: int) -> void:
	var v = tubs[ti]
	v.eject_all(false)
	var xf := _start_xf(ti)
	v.global_transform = xf
	v.linear_velocity = Vector3.ZERO
	v.angular_velocity = Vector3.ZERO
	v.last_v = Vector3.ZERO
	var crew: Array = []
	for pid in crews[ti]:
		var p = game.players_by_peer.get(pid)
		if p != null and is_instance_valid(p):
			crew.append(p)
	if crew.is_empty():
		tub_state[ti] = "wait"
		return
	var d: int = heat_n[ti] % crew.size()
	var order: Array = crew.slice(d) + crew.slice(0, d)
	for p in order:
		if p.vehicle != null and is_instance_valid(p.vehicle):
			p.vehicle.remove(p, false)
		p.global_transform = Transform3D(Basis(), xf.origin + Vector3.UP * 1.5)
		v.enter(p)
	v.freeze = true
	tub_state[ti] = "count"
	tub_t[ti] = 3.5
	if order.size() > 0:
		game.announce("Heat %d: %s drives" % [heat_n[ti] + 1, order[0].pname])


func _nearest_wp(pos: Vector3) -> int:
	var bi := 0
	var bd := 1e9
	for i in WP.size():
		var d := Vector2(pos.x - WP[i].x, pos.z - WP[i].z).length()
		if d < bd:
			bd = d
			bi = i
	return bi


func _road_y(pos: Vector3) -> float:
	# Height of the road near pos: project onto the closest segment.
	var best_y: float = WP[0].y
	var bd := 1e9
	for i in WP.size() - 1:
		var fr := _seg_frame(i)
		var a: Vector3 = fr.a
		var rel := Vector3(pos.x - a.x, 0, pos.z - a.z)
		var t := clampf(rel.dot(fr.f) / fr.len, 0.0, 1.0)
		var p := road_point(i, t, 0.0)
		var d := Vector2(pos.x - p.x, pos.z - p.z).length()
		if d < bd:
			bd = d
			best_y = p.y
	return best_y


func _rescue_point(pos: Vector3) -> Vector3:
	var i := _nearest_wp(pos)
	return WP[i] + Vector3.UP * 1.4


var _lab_wp := 1
var _auto_t := 0.0
var _stuck := []


## Headless test (--lab=tub): autopilot the host down the course and report the run.
func _lab_drive(dt: float) -> void:
	if not Net.lab.begins_with("tub") or tubs.is_empty():
		return
	if Net.lab == "tub_crew" and _auto_t == 0.0:
		for k in 3:
			var d = game.spawn("player", WP[0] + Vector3(k, 2, 4), {"peer": 900 + k, "name": "Crew%d" % k, "color": Color.GRAY})
			crews[0].append(900 + k)
		_reset_heat(0)
	if Net.lab == "tub_crew":
		# Crew paddles together twice a second.
		for k in 3:
			game.inputs[900 + k] = {"m": Vector2.ZERO, "b": 1 if fmod(_auto_t, 0.5) < 0.05 else 0}
	_auto_t += dt
	var v = tubs[0]
	var me = game.players_by_peer.get(1)
	if me == null:
		return
	if me.vehicle == null and tub_state[0] == "run":
		# thrown out by a hazard: a real player runs back and hops in; the autopilot just hops in
		lab_m["ejected"] = lab_m.get("ejected", 0) + 1
		respawn(me, v.global_position + Vector3.UP * 1.5)
		v.enter(me)
	var tgt: Vector3 = WP[mini(_lab_wp, WP.size() - 1)]
	var to := Vector2(tgt.x - v.global_position.x, tgt.z - v.global_position.z)
	if to.length() < 6.0 and _lab_wp < WP.size() - 1:
		_lab_wp += 1
	# Dodge the next parked car / ramp on this segment.
	var seg := _lab_wp - 1
	for o in OBSTACLES:
		if o[0] != seg or not (o[3] in ["car", "pool"]):
			continue
		var op := road_point(o[0], o[1], o[2])
		var ahead := Vector2(op.x - v.global_position.x, op.z - v.global_position.z)
		var fr := _seg_frame(seg)
		var along := ahead.dot(Vector2(fr.f.x, fr.f.z))
		if along > -2.0 and along < 14.0:
			var lat := -2.6 * signf(o[2]) if absf(o[2]) > 0.5 else 2.6
			var aim := road_point(seg, clampf(o[1] + 0.05, 0.0, 1.0), lat)
			to = Vector2(aim.x - v.global_position.x, aim.z - v.global_position.z)
			break
	var b := 1 if fmod(_auto_t, 3.0) < 0.1 else 0
	game.inputs[1] = {"m": to.normalized(), "b": b}
	lab_m["max_speed"] = maxf(lab_m.get("max_speed", 0.0), v.linear_velocity.length())
	lab_m["wp_reached"] = _lab_wp
	lab_m["driver_seated"] = me.vehicle == v
	if tub_state[0] == "done" or _auto_t > 60.0:
		lab_m["finished"] = tub_state[0] == "done"
		lab_m["best"] = best.get(0, -1.0)
		lab_m["run_time"] = _auto_t
		lab_m["aboard"] = v.crew().size()
		lab_report()


func server_tick(dt: float) -> void:
	super.server_tick(dt)
	_lab_drive(dt)
	_hazard_tick(dt)
	for ti in tubs.size():
		var v = tubs[ti]
		match tub_state[ti]:
			"count":
				var before := ceili(tub_t[ti])
				tub_t[ti] -= dt
				if ceili(tub_t[ti]) != before and tub_t[ti] > 0.0 and before <= 3:
					game.announce("%d" % ceili(tub_t[ti]))
				if tub_t[ti] <= 0.0:
					v.freeze = false
					tub_state[ti] = "run"
					tub_t[ti] = 0.0
					game.announce("GO GO GO", true)
			"run":
				tub_t[ti] += dt
				if tub_t[ti] > HEAT_MAX:
					game.announce("Tub %d: out of time (DNF)" % (ti + 1), true)
					times[ti].append(-1.0)
					tub_state[ti] = "done"
					tub_t[ti] = 3.0
					continue
				# Wedged on a parked car? Give it a shove back onto the road.
				while _stuck.size() <= ti:
					_stuck.append(0.0)
				_stuck[ti] = _stuck[ti] + dt if v.linear_velocity.length() < 0.6 and v.driver != null else 0.0
				if _stuck[ti] > 2.5:
					_stuck[ti] = 0.0
					var i := mini(_nearest_wp(v.global_position) + 1, WP.size() - 1)
					var aim: Vector3 = WP[i] - v.global_position
					v.apply_central_impulse((Vector3(aim.x, 0, aim.z).normalized() * 3.0 + Vector3.UP * 5.0) * v.mass)
					v.apply_torque_impulse(Vector3.UP * 0.6 * v.mass)
					game.announce("*heave-ho* (unstuck)")
				var fin: Vector3 = WP[WP.size() - 1]
				if Vector2(v.global_position.x - fin.x, v.global_position.z - fin.z).length() < 7.5 and v.global_position.z < fin.z + 1.0:
					_finish(ti)
				elif v.global_position.y < _road_y(v.global_position) - 4.0:
					game.announce("The hot tub went over the edge!")
					lab_m["resets"] = lab_m.get("resets", 0) + 1
					var rp := _rescue_point(v.global_position)
					reset_prop(v, rp + Vector3.UP * 0.2)
			"done":
				tub_t[ti] -= dt
				if tub_t[ti] <= 0.0:
					heat_n[ti] += 1
					if heat_n[ti] >= HEATS:
						tub_state[ti] = "over"
						v.eject_all(false)
						game.announce("Tub %d is done: best %s" % [ti + 1, ("%.1fs" % best[ti]) if best.has(ti) else "no finish"], true)
					else:
						_reset_heat(ti)
	for p in players():
		if p.vehicle == null and p.global_position.y < _road_y(p.global_position) - 5.0:
			respawn(p, _rescue_point(p.global_position))


func _finish(ti: int) -> void:
	var v = tubs[ti]
	var aboard: int = v.crew().size()
	var raw: float = tub_t[ti]
	var adj := maxf(0.0, raw - aboard * CREW_BONUS)
	var who: Array = []
	for p in v.crew():
		who.append(p.pname)
	var line := "%.1fs (raw %.1fs, %d aboard: %s)" % [adj, raw, aboard, ", ".join(PackedStringArray(who))]
	game.announce("FINISH! %.1fs with %d aboard" % [adj, aboard], true)
	times[ti].append(adj)
	if not best.has(ti) or adj < best[ti]:
		best[ti] = adj
		best_line[ti] = line
		game.announce("NEW BEST!")
	tub_state[ti] = "done"
	tub_t[ti] = 4.0
	v.linear_damp = 3.0
	await get_tree().create_timer(1.5).timeout
	if is_instance_valid(v):
		v.linear_damp = 0.45


func is_over() -> bool:
	if time_left == 0.0:
		return true
	if tubs.is_empty():
		return false
	for st in tub_state:
		if st != "over" and st != "wait":
			return false
	return tub_state.has("over")


func on_player_fell(p) -> void:
	respawn(p, _rescue_point(p.global_position))


func on_prop_fell(prop) -> void:
	if prop.has_meta("is_vehicle"):
		reset_prop(prop, _rescue_point(prop.global_position))
	else:
		super.on_prop_fell(prop)


func on_shove(a, b) -> void:
	shoves[a.peer_id] = shoves.get(a.peer_id, 0) + 1
	game.announce("%s shoved %s overboard!" % [a.pname, b.pname])


func on_paddle(p, _v, n: int) -> void:
	lab_m["paddles"] = lab_m.get("paddles", 0) + 1
	if n > 0:
		synced[p.peer_id] = synced.get(p.peer_id, 0) + 1


func hud() -> Dictionary:
	var lines: Array = []
	for ti in tubs.size():
		var v = tubs[ti]
		var st: String = tub_state[ti]
		var t := "%.1fs" % tub_t[ti] if st == "run" else ("starting" if st == "count" else ("finished" if st == "done" else ("all heats done" if st == "over" else "waiting")))
		lines.append("Tub %d  heat %d/%d: %s   aboard %d   best %s" % [ti + 1, mini(heat_n[ti] + 1, HEATS), HEATS, t, v.crew().size(), ("%.1fs" % best[ti]) if best.has(ti) else "-"])
	return {"title": title, "timer": time_left, "lines": lines}


func results_text() -> String:
	var lines: Array = ["HOT TUB RALLY", ""]
	if best.is_empty():
		lines.append("Nobody finished. The tub is somewhere in the valley.")
	var order := best.keys()
	order.sort_custom(func(a, b): return best[a] < best[b])
	for ti in order:
		var hs: Array = []
		for x in times[ti]:
			hs.append("DNF" if x < 0.0 else "%.1fs" % x)
		lines.append("Tub %d: best %s   heats: %s" % [ti + 1, best_line[ti], "  ".join(PackedStringArray(hs))])
	lines.append("")
	if order.size() > 1:
		var win: int = order[0]
		lines.append("TUB %d WINS" % (win + 1))
		lines.append("")
		var ids: Array = []
		for pid in crews[win]:
			if game.players_by_peer.has(pid):
				ids.append(pid)
		note_all(ids, "Won the rally")
	elif not best.is_empty():
		note_all(everyone(), "Finished the rally")
	award(lines, synced, "Paddle captain: %s (%d synced strokes)")
	award(lines, shoves, "Mutineer: %s (shoved %d crewmates overboard)", "shame")
	return "\n".join(PackedStringArray(lines))
