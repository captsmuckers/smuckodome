extends RefCounted
## Backyard Paintball labs (./lab.sh paintball_*) and screenshot poses (--pb-pose=hip|ads|hit|reload|board).
## Match labs (bot teams play a whole match): paintball (6v6), paintball_1v1, paintball_3v3,
##   paintball_bots (4v4, checks the bots reload, take cover, aim down sights), paintball_bighead,
##   paintball_dog, paintball_net (bytes per second per client at 6v6).
## Mechanic labs (the host alone with dummies): paintball_spread (hip vs ADS vs crouch vs moving),
##   paintball_aim (a shot lands on the crosshair target), paintball_lag (rewind: hit with lag
##   compensation, miss without), paintball_reload (mag / reserve counts, reload, auto reload, refills),
##   paintball_elim (damage, headshots, elimination, kill feed, regen), paintball_tramp_<map> (every
##   trampoline, bounced off in every direction: never knocked down, never out of the arena cage),
##   paintball_storm (THUNDERSTORM strikes: nobody twice in a row, once per 15 s at most, a shove, never a
##   knock-down), paintball_bucket (hold LMB on the base paint bucket: reserve refills, no shot fired; the
##   other team's bucket refuses), paintball_overtime (time runs out with both teams standing: the drip
##   ends it, one winner), paintball_hitbox_culdesac (paint against the CUL-DE-SAC moving van: lines just
##   over / beside its silhouette pass, just inside hit, real shots over the hood pass and into the side hit),
##   paintball_sfx (the sounds on the host: one fire sound per gun and per shot, never your own echoed back; hit /
##   headshot / kill confirm only for the shooter, the out sting only for the one out; reloads; the dry click),
##   paintball_sfx_net (the same over a real --join client: it hears the host's gun and its own private cues
##   and none of the host's).

const Guns = preload("res://scripts/modes/paintball/guns.gd")
const PbBots = preload("res://scripts/modes/paintball/pb_bots.gd")
const Rig = preload("res://scripts/camera_rig.gd")
const Aim = preload("res://scripts/aim.gd")
const Intros = preload("res://scripts/intros.gd")
const AudioS = preload("res://scripts/audio.gd")
const TEAM_COLORS := [Color(0.95, 0.25, 0.2), Color(0.25, 0.5, 1.0)]
const MATCH := ["paintball", "paintball_1v1", "paintball_3v3", "paintball_bots", "paintball_bighead", "paintball_dog", "paintball_net"]


## Mechanic labs run without problems (no sprinklers knocking the host over) and without a round end.
static func quiet() -> bool:
	# (profile_paintball too: the leaf blower's gust pushes walking bodies again, scripts/feel/profile_lab.gd)
	return (Net.lab.begins_with("paintball") and not _is_match() and Net.lab != "paintball_overtime") or Net.lab == "profile_paintball"


## paintball_map_<id> (4v4) / paintball_map_<id>_6v6: a whole match on that map.
static func _is_match() -> bool:
	return Net.lab in MATCH or Net.lab.begins_with("paintball_map_")


static func tick(m, dt: float) -> void:
	if m.pose != "":
		_pose(m, dt)
		return
	if not Net.lab.begins_with("paintball") or Net.lab == "paintball_settings":   # (that one: scripts/mode_settings_lab.gd)
		return
	if Net.lab == "paintball_fill":
		_lab_fill(m, dt)
		return
	if _is_match():
		_match(m, dt)
	else:
		_mechanic(m, dt)


static func _per_team() -> int:
	if Net.lab.begins_with("paintball_map_"):
		return 8 if Net.lab.ends_with("_8v8") else (6 if Net.lab.ends_with("_6v6") else 4)
	match Net.lab:
		"paintball", "paintball_net":
			return 6
		"paintball_1v1", "paintball_bighead":
			return 1
		"paintball_bots":
			return 4
	return 3


## A constant of paintball.gd (constants aren't reachable through an instance).
static func _k(m, name: String):
	return m.get_script().get_script_constant_map()[name]


static func _spawn_dummies(m, per: int, team_of_k := Callable(), names: Array = []) -> Array:
	var out: Array = []
	var me = m.game.players_by_peer.get(1)
	m.teams[1] = 0
	if me:
		me.team = 0
	for k in per * 2 - 1:
		var pid := 900 + k
		var t := 1 if k % 2 == 0 else 0
		if team_of_k.is_valid():
			t = team_of_k.call(k)
		m.teams[pid] = t
		var nm: String = names[k] if k < names.size() else "D%d" % k
		var d = m.game.spawn("player", m.spawn_point(pid, k), {"peer": pid, "name": nm, "color": Color.GRAY, "team": t, "hat": TEAM_COLORS[t]})
		m._fresh(pid)
		out.append(d)
	return out


# ------------------------------------------------------------------ whole matches with bot teams

static func _match(m, dt: float) -> void:
	var L: Dictionary = m.lab_m
	if not L.has("_dummies"):
		L["_dummies"] = _spawn_dummies(m, _per_team())
		L["players"] = _per_team() * 2
		L["_ads_t"] = 0.0
		L["_crouch_t"] = 0.0
	var all: Array = (L["_dummies"] as Array).duplicate()
	if m.game.players_by_peer.has(1):
		all.append(m.game.players_by_peer[1])
	for p in all:
		if not is_instance_valid(p):
			continue
		var pid: int = p.peer_id
		var inp: Dictionary = PbBots.think(m, p, dt)
		var b: int = inp.b
		if not m.out.get(pid, false):
			if b & 4:
				L["_ads_t"] = float(L["_ads_t"]) + dt
			if b & 256:
				L["_crouch_t"] = float(L["_crouch_t"]) + dt
		if Net.lab == "paintball_bighead" and pid == 1 and m.big_heads == 0 and not m._crates.is_empty() and is_instance_valid(m._crates[0]):
			var tc: Vector3 = m._crates[0].global_position - p.global_position
			inp.m = Vector2(tc.x, tc.z).normalized()   # host runs for the crate
			inp.b = 16
		if Net.lab == "paintball_bighead" and m.big_heads == 0 and pid != 1:
			inp.b = int(inp.b) & ~2   # hold fire until the crate is grabbed
		if Net.lab == "paintball_dog" and pid == 1 and m.dog != null and is_instance_valid(m.dog):
			L["host_dog_dist_min"] = minf(float(L.get("host_dog_dist_min", 99.0)), p.global_position.distance_to(m.dog.global_position))
			if not m.out.get(1, false):
				var td: Vector3 = m.dog.global_position + Vector3.UP * 0.1 - (p.global_position + Vector3.UP * 0.55)
				inp.a = td.normalized()   # host hunts Biscuit
				inp.m = Vector2(td.x, td.z).normalized() * (0.0 if td.length() < 6.0 else 1.0)
				inp.b = 2 | 4
				m._ps(1).hp = 100.0   # (nobody shoots the dog catcher in this lab)
		m.game.inputs[pid] = inp
		_track_stuck(m, L, p, inp)
	L["shots"] = m.shots_fired
	L["hits"] = m.hits_landed
	L["outs"] = m.outs_by.values().reduce(func(x, y): return x + y, 0)
	L["points"] = m.points
	L["t"] = snappedf(m._clock, 0.1)
	if m._winner >= 0 or m._clock > maxf(170.0, (m.round_time() + 5.0) * 5.0 + 10.0):
		L["winner"] = m._winner
		L["reloads"] = m.reloads
		L["heads"] = m.heads.values().reduce(func(x, y): return x + y, 0)
		L["ads_s"] = snappedf(float(L["_ads_t"]), 0.1)
		L["crouch_s"] = snappedf(float(L["_crouch_t"]), 0.1)
		L["cover_moves"] = int(L.get("_cover_moves", 0))
		L["slides"] = m.dives.values().reduce(func(x, y): return x + y, 0)
		L["balloon_hits"] = m.balloon_hits.values().reduce(func(x, y): return x + y, 0)
		L["balloon_splats"] = m.balloon_splats
		L["big_heads"] = m.big_heads
		L["big_head_hits"] = m.big_head_hits
		L["dog_steals"] = m.dog_victims.values().reduce(func(x, y): return x + y, 0)
		L["dog_hits_last"] = m.dog_hits
		L["dog_sent_inside"] = m.dog_catchers.values().reduce(func(x, y): return x + y, 0)
		# Bytes per second per client: this mode's own messages + the HUD dictionary (5 Hz)
		var hud_b: float = (var_to_bytes(["_c_hud", m.hud()]).size() + 8) * 5.0
		L["bps_per_client"] = snappedf(m.net_bytes / maxf(m._clock, 0.1) + hud_b, 1.0)
		var ok: bool = m._winner in [0, 1] and m.hits_landed > 0 and (L.get("rounds", []) as Array).size() >= 2
		match Net.lab:
			"paintball_dog":
				L["dog_ok"] = int(L["dog_sent_inside"]) >= 1 and float(L.get("min_gap_same_player", 999.0)) >= float(_k(m, "DOG_IMMUNE"))
				ok = ok and bool(L["dog_ok"])
			"paintball_bighead":
				ok = ok and m.big_heads >= 1
			"paintball_bots":
				ok = ok and m.reloads >= 3 and int(L["cover_moves"]) >= 1 and float(L["_ads_t"]) > 2.0
			"paintball_net":
				ok = float(L["bps_per_client"]) < 4000.0 and m.hits_landed > 0
		if Net.lab.begins_with("paintball_map_"):
			# A whole match on this map: it ends normally, the bots get to cover, nobody stays stuck.
			L["map"] = m.map_id
			L["cover_reached"] = int(L.get("_cover_reached", 0))
			L["unsticks"] = int(L.get("_unsticks", 0))
			L["max_stuck_s"] = snappedf(float(L.get("_max_stuck", 0.0)), 0.1)
			L["nav"] = m.map.nav.size()
			ok = m._winner >= 0 and m._clock <= (m.round_time() + 5.0) * 5.0 + 10.0 and m.hits_landed > 0 and m.outs_by.size() > 0 \
				and (L.get("rounds", []) as Array).size() >= 2 and int(L["cover_reached"]) >= 2 and float(L["max_stuck_s"]) < 8.0
		L["ok"] = ok
		for k in ["_dummies", "_trk", "_cover_reached", "_unsticks", "_max_stuck", "_cover_moves"]:
			L.erase(k)
		m.lab_report()


## Stuck: a living bot that wants to go somewhere (no enemy in sight: strafing in a firefight doesn't
## count) but stays within 1.5 m of the same spot. Keeps the longest.
static func _track_stuck(m, L: Dictionary, p, inp: Dictionary) -> void:
	if not L.has("_trk"):
		L["_trk"] = {}
	var trk: Dictionary = L["_trk"]
	var pos: Vector3 = p.global_position
	var e: Array = trk.get(p.peer_id, [pos, m._clock])
	var fighting: bool = float(m.bot_mem.get(p.peer_id, {}).get("seen", 0.0)) > 0.0
	var wants: bool = (inp.m as Vector2).length() > 0.5 and not fighting and not m.out.get(p.peer_id, false) and m._pause <= 0.0
	if not wants or pos.distance_to(e[0]) > 1.5:
		e = [pos, m._clock]
	else:
		var st: float = m._clock - float(e[1])
		if st > float(L.get("_max_stuck", 0.0)):
			L["_max_stuck"] = st
			L["stuck_at"] = "%.0f,%.1f,%.0f" % [pos.x, pos.y, pos.z]
	trk[p.peer_id] = e


# ------------------------------------------------------------------ mechanic labs (host + scripted dummies)

static func _host_input(m, aim: Vector3, b: int, cam: Vector3, mv := Vector2.ZERO) -> void:
	m.game.inputs[1] = {"m": mv, "a": aim.normalized(), "b": b, "o": cam}
	if Net.lab in ["paintball_bucket", "paintball_reload"]:
		m.lab_m["_inp"] = m.game.inputs[1].duplicate()   # (paintball.gd wb_pre: the world buttons see it first)


## Camera position + aim for the host looking at `pt` (like the shoulder rig: behind, right, a bit up).
static func _cam_at(p, pt: Vector3, back := 3.2) -> Array:
	var eye: Vector3 = p.global_position + Vector3.UP * 0.9
	var f := (pt - eye)
	var flat := Vector3(f.x, 0, f.z).normalized()
	var right := flat.cross(Vector3.UP).normalized()
	var cam := eye - flat * back + right * 0.6 + Vector3.UP * 0.2
	return [cam, (pt - cam).normalized()]


static func _place(p, pos: Vector3, yaw = null) -> void:
	p.global_position = pos
	p.linear_velocity = Vector3.ZERO
	p.angular_velocity = Vector3.ZERO
	p.global_basis = Basis() if yaw == null else Basis(Vector3.UP, float(yaw))


static func _mechanic(m, dt: float) -> void:
	var L: Dictionary = m.lab_m
	var host = m.game.players_by_peer.get(1)
	if host == null or m.round_n < 1:
		return
	if not L.has("_ph"):
		L["_ph"] = 0
		L["_t"] = 0.0
		L["_n"] = 0
		var per := 2
		L["_d"] = _spawn_dummies(m, per, func(k): return 1 if k < 2 else 0)   # two enemies, one teammate
		m.contested = true
	L["_t"] = float(L["_t"]) + dt
	match Net.lab:
		"paintball_spread":
			_lab_spread(m, L, host, dt)
		"paintball_aim":
			_lab_aim(m, L, host, dt)
		"paintball_lag":
			_lab_lag(m, L, host, dt)
		"paintball_reload":
			_lab_reload(m, L, host, dt)
		"paintball_elim":
			_lab_elim(m, L, host, dt)
		"paintball_storm":
			_lab_storm(m, L, host, dt)
		"paintball_bucket":
			_lab_bucket(m, L, host, dt)
		"paintball_overtime":
			_lab_overtime(m, L, host, dt)
		"paintball_hitbox_culdesac":
			_lab_hitbox(m, L, host, dt)
		"paintball_sfx":
			_lab_sfx(m, L, host, dt)
		"paintball_sfx_net":
			_lab_sfx_net(m, L, host, dt)
		"paintball_gunfeel":
			m.get_node("PbFeelLab").tick(m, L, host, dt)   # (pb_feel_lab.gd: a --join client with fake lag)
		_:
			if Net.lab.begins_with("paintball_tramp_"):
				_lab_tramp(m, L, host, dt)
				return
			print("LAB %s FAIL: unknown paintball scenario" % Net.lab)
			m.game.get_tree().quit()


## The moving van in the CUL-DE-SAC turning circle (playtest 2026-12-04: its box was far bigger than the
## model). A copy of the van's drawn triangles goes on an audit-only layer; then paint rays
## (paintball.gd paint_ray, what shots use) are fired along lines that skim its silhouette, 10 cm outside
## (must pass) and 10 cm inside (must hit, within 10 cm of the drawn surface): over the roof line from
## both sides at every 20 cm along the van, past both ends and both sides, down onto it from above, and
## between the wheels under it. Then real shots (shoot(), no spread): from the kerb over the hood at head
## height (they used to splat on the old box) and into the cargo side (they splat on the van).
const VIS := 1 << 30


static func _lab_hitbox(m, L: Dictionary, host, dt: float) -> void:
	var ds: Array = L["_d"]
	_hold_dummies(m, L, [Vector3(-19, 1.0, -8), Vector3(19, 1.0, 8), Vector3(-19, 1.0, 8)])
	var ph: int = L["_ph"]
	if ph == 0:
		var van: Node3D = null
		for n in m.find_children("delivery", "Node3D", true, false):
			van = n
		if van == null:
			L["ok"] = false
			L["why"] = "no van model"
			m.lab_report()
			L["_ph"] = 99
			return
		var faces := PackedVector3Array()
		for mi in van.find_children("*", "MeshInstance3D", true, false):
			var f: PackedVector3Array = (mi as MeshInstance3D).mesh.get_faces()
			for i in f.size():
				f[i] = (mi as MeshInstance3D).global_transform * f[i]
			faces.append_array(f)
		var ab := AABB(faces[0], Vector3.ZERO)
		for v in faces:
			ab = ab.expand(v)
		var sb := StaticBody3D.new()
		sb.collision_layer = VIS
		sb.collision_mask = 0
		var cs := CollisionShape3D.new()
		var sh := ConcavePolygonShape3D.new()
		sh.set_faces(faces)
		cs.shape = sh
		sb.add_child(cs)
		m.add_child(sb)
		L["_vis"] = sb
		L["_ab"] = ab
		L["van"] = "%s" % ab
		L["_ph"] = 1
		return
	if ph == 1:   # (one physics tick for the copy to land)
		L["_ph"] = 2
		return
	var space: PhysicsDirectSpaceState3D = m.get_world_3d().direct_space_state
	var ab: AABB = L["_ab"]
	var rids: Array = m._player_rids()
	if ph == 2:
		var res := {"lines": 0, "pass_lines": 0, "hit_lines": 0, "bad": []}
		var vis_ray := func(a: Vector3, b: Vector3) -> Dictionary:
			var q := PhysicsRayQueryParameters3D.create(a, b, VIS)
			return space.intersect_ray(q)
		var near_van := func(h: Dictionary) -> bool:
			return not h.is_empty() and ab.grow(0.3).has_point(h.position)
		# a line: the paint ray must agree with the drawn van (both miss, or both hit within 10 cm)
		var check := func(a: Vector3, b: Vector3, want: String) -> void:
			var hv: Dictionary = vis_ray.call(a, b)
			var hp: Dictionary = m.paint_ray(space, a, b, rids)
			var v_hit: bool = near_van.call(hv)
			var p_hit: bool = near_van.call(hp)
			if want == "pass" and v_hit:
				return   # (the line isn't clear of the van after all: skip it)
			if want == "hit" and not v_hit:
				return
			res.lines += 1
			res[want + "_lines"] += 1
			var ok: bool = v_hit == p_hit and (not v_hit or (hv.position as Vector3).distance_to(hp.position) <= 0.1)
			if not ok and (res.bad as Array).size() < 12:
				(res.bad as Array).append("%s %s->%s paint %s" % [want, a.snapped(Vector3.ONE * 0.01), b.snapped(Vector3.ONE * 0.01), hp.get("position", "miss")])
		# the roof line seen from the side: its top at every 20 cm along the van (z), over its width
		var z := ab.position.z - 0.31
		while z <= ab.end.z + 0.3:
			var top := -INF
			var x := ab.position.x + 0.1
			while x < ab.end.x:
				var h: Dictionary = vis_ray.call(Vector3(x, ab.end.y + 2.0, z), Vector3(x, 0.05, z))
				if not h.is_empty():
					top = maxf(top, (h.position as Vector3).y)
				x += 0.2
			for sx in [1.0, -1.0]:
				var a0 := Vector3(sx * (ab.end.x + 3.0), 0, z)
				var b0 := Vector3(-sx * (ab.end.x + 3.0), 0, z)
				if top > -INF:
					check.call(a0 + Vector3.UP * (top + 0.1), b0 + Vector3.UP * (top + 0.1), "pass")
					check.call(a0 + Vector3.UP * (top - 0.1), b0 + Vector3.UP * (top - 0.1), "hit")
				for y in [0.15, 0.7, 1.4, 2.2]:
					check.call(a0 + Vector3.UP * y, b0 + Vector3.UP * y, "pass" if top == -INF else "hit")
			z += 0.2
		# past the ends and the sides: 10 cm outside / inside the footprint, at several heights
		for y in [0.7, 1.2, 1.8, 2.4]:
			for sx in [1.0, -1.0]:
				var xo: float = (ab.end.x if sx > 0 else ab.position.x) + sx * 0.1
				var xi: float = (ab.end.x if sx > 0 else ab.position.x) - sx * 0.1
				check.call(Vector3(xo, y, ab.position.z - 3), Vector3(xo, y, ab.end.z + 3), "pass")
				check.call(Vector3(xi, y, ab.position.z - 3), Vector3(xi, y, ab.end.z + 3), "hit")
			for sz in [1.0, -1.0]:
				var zo: float = (ab.end.z if sz > 0 else ab.position.z) + sz * 0.1
				var zi: float = (ab.end.z if sz > 0 else ab.position.z) - sz * 0.1
				check.call(Vector3(ab.position.x - 3, y, zo), Vector3(ab.end.x + 3, y, zo), "pass")
				check.call(Vector3(ab.position.x - 3, y, zi), Vector3(ab.end.x + 3, y, zi), "hit")
		# from above, on a grid over the footprint and a little round it
		var gx := ab.position.x - 0.32   # (off the box's own edges: a ray exactly along a face proves nothing)
		while gx <= ab.end.x + 0.3:
			var gz := ab.position.z - 0.32
			while gz <= ab.end.z + 0.3:
				var a := Vector3(gx, ab.end.y + 2.0, gz)
				var b := Vector3(gx, 0.05, gz)
				check.call(a, b, "hit" if not (vis_ray.call(a, b) as Dictionary).is_empty() else "pass")
				gz += 0.3
			gx += 0.25
		L["geo"] = {"lines": res.lines, "pass_lines": res.pass_lines, "hit_lines": res.hit_lines, "bad": (res.bad as Array).size()}
		if not (res.bad as Array).is_empty():
			L["bad"] = res.bad
		L["_geo_ok"] = (res.bad as Array).is_empty() and int(res.pass_lines) >= 60 and int(res.hit_lines) >= 60
		L["_ph"] = 3
		L["_t"] = 0.0
		return
	# Real shots: the host at the kerb, the SLUGGER, no spread (shoot() is the mode's own resolution)
	var shots := [
		# [host position, aim point, expect]
		[Vector3(ab.end.x + 5.5, 1.0, ab.end.z - 0.7), Vector3(ab.position.x - 6.0, 1.7, ab.end.z - 0.7), "over the hood"],
		[Vector3(ab.end.x + 5.5, 1.0, ab.get_center().z - 1.5), Vector3(ab.get_center().x, 1.4, ab.get_center().z - 1.5), "into the side"],
		[Vector3(ab.position.x - 5.5, 1.0, ab.end.z - 0.7), Vector3(ab.end.x + 6.0, 1.7, ab.end.z - 0.7), "over the hood (other side)"],
	]
	var k := ph - 3
	if k >= shots.size():
		L["ok"] = bool(L["_geo_ok"]) and bool(L.get("_shots_ok", true))
		m.lab_report()
		L["_ph"] = 99
		return
	var sp: Array = shots[k]
	_place(host, sp[0])
	var ca := _cam_at(host, sp[1])
	m.game.inputs[1] = {"m": Vector2.ZERO, "a": (ca[1] as Vector3).normalized(), "b": 4, "o": ca[0]}
	if float(L["_t"]) < 0.3:
		return
	L["_ends"] = []
	m.shoot(host, 0.0, Guns.w("slugger"), m._clock)
	var e: Vector3 = (L["_ends"] as Array)[0] if not (L["_ends"] as Array).is_empty() else Vector3.INF
	var ok := false
	if str(sp[2]).begins_with("over the hood"):
		ok = e == Vector3.INF or not ab.grow(0.05).has_point(e)   # nothing on the van: lands beyond it
	else:
		# on the van, on its drawn surface (within 10 cm of a drawn triangle)
		var sq := PhysicsShapeQueryParameters3D.new()
		var sph := SphereShape3D.new()
		sph.radius = 0.1
		sq.shape = sph
		sq.transform = Transform3D(Basis(), e if e != Vector3.INF else Vector3(0, -100, 0))
		sq.collision_mask = VIS
		ok = e != Vector3.INF and ab.grow(0.05).has_point(e) and not space.intersect_shape(sq, 1).is_empty()
	var sr: Array = L.get("shots", [])
	sr.append("%s: %s %s" % [sp[2], "ok" if ok else "FAIL", e.snapped(Vector3.ONE * 0.01)])
	L["shots"] = sr
	L["_shots_ok"] = bool(L.get("_shots_ok", true)) and ok
	L["_ph"] = ph + 1
	L["_t"] = 0.0


static func _hold_dummies(m, L: Dictionary, spots: Array) -> void:
	var ds: Array = L["_d"]
	for i in ds.size():
		var d = ds[i]
		if not is_instance_valid(d):
			continue
		if i < spots.size() and spots[i] != null:
			_place(d, spots[i])
		m.game.inputs[d.peer_id] = {}


## Fire single shots (spaced so bloom has gone) at a wall from a standing host; record the angle from
## the aim to each splat, for hip, ADS, crouched and moving. ADS must be much tighter than hip fire.
static func _lab_spread(m, L: Dictionary, host, dt: float) -> void:
	var wall := Vector3(0, 1.2, -7.4)   # the shed's front
	var spots := [Vector3(-12, 1.0, 10), Vector3(12, 1.0, 10), Vector3(-10, 1.0, -11)]
	_hold_dummies(m, L, spots)
	var modes := ["hip", "ads", "crouch", "move"]
	var ph: int = L["_ph"]
	if ph >= modes.size():
		var r: Dictionary = L["res"]
		L["ok"] = float(r.ads) < float(r.hip) * 0.45 and float(r.crouch) < float(r.hip) and float(r.move) > float(r.hip)
		m.lab_report()
		return
	var mode: String = modes[ph]
	var pos := Vector3(0, 1.0, 6.0)
	if mode != "move":
		_place(host, pos)
	elif int(L["_n"]) == 0 and float(L["_t"]) < 0.1:
		_place(host, Vector3(-3, 1.0, 6.0))
	var ca := _cam_at(host, wall + Vector3(0, 0.0, 0))
	var b := 0
	var mv := Vector2.ZERO
	if mode == "ads":
		b |= 4
	if mode == "crouch":
		b |= 256
	if mode == "move":
		mv = Vector2(1 if fmod(float(L["_t"]), 4.0) < 2.0 else -1, 0)
	var s: Dictionary = m._ps(1)
	s.mag = 20
	s.res = 60
	s.bloom = 0.0
	var fire_now: bool = float(L["_t"]) > 0.6 and fmod(float(L["_t"]), 0.35) < dt
	if fire_now:
		b |= 2
		L["_ends"] = []
	_host_input(m, ca[1], b, ca[0], mv)
	# Read back last tick's splat
	if L.has("_ends") and not (L["_ends"] as Array).is_empty() and not fire_now:
		var e: Vector3 = L["_ends"][0]
		L["_ends"] = []
		var ang := rad_to_deg((e - (ca[0] as Vector3)).angle_to(ca[1]))
		var acc: Array = L.get("_" + mode, [])
		acc.append(ang)
		L["_" + mode] = acc
		L["_n"] = int(L["_n"]) + 1
	if int(L["_n"]) >= 24:
		var acc: Array = L["_" + mode]
		var mean: float = acc.reduce(func(x, y): return x + y, 0.0) / acc.size()
		var r: Dictionary = L.get("res", {})
		r[mode] = snappedf(mean, 0.01)
		r[mode + "_max"] = snappedf(acc.max(), 0.01)
		L["res"] = r
		L["_ph"] = ph + 1
		L["_n"] = 0
		L["_t"] = 0.0


## The host aims the camera at a target and fires ADS shots: they must land on it. 1) a dummy 18 m away
## (body hits), off to the side of the marker's line (the shoulder camera), 2) a point on the shed wall
## (the splat lands on the crosshair point within 0.25 m).
static func _lab_aim(m, L: Dictionary, host, dt: float) -> void:
	var ds: Array = L["_d"]
	var target = ds[0]
	var hostpos := Vector3(0, 1.0, 9.5)
	_place(host, hostpos)
	_hold_dummies(m, L, [Vector3(0.6, 1.0, -5.6) if int(L["_ph"]) == 0 else Vector3(12, 1.0, 10), Vector3(-12, 1.0, 10), Vector3(-10, 1.0, -11)])
	var s: Dictionary = m._ps(1)
	s.mag = 20
	s.bloom = 0.0
	for d in ds:
		m._ps(d.peer_id).hp = 100.0
	var ph: int = L["_ph"]
	if ph == 0:
		var pt: Vector3 = target.global_position + Vector3.UP * 0.1
		var ca := _cam_at(host, pt)
		var fire: bool = float(L["_t"]) > 0.5 and fmod(float(L["_t"]), 0.3) < dt
		var before: int = m.hits_landed
		L["_hb"] = before
		_host_input(m, ca[1], 4 | (2 if fire else 0), ca[0])
		if fire:
			L["_n"] = int(L["_n"]) + 1
		L["dist"] = snappedf(host.global_position.distance_to(target.global_position), 0.1)
		if int(L["_n"]) >= 12 and float(L["_t"]) > 4.5:
			L["body_hits"] = m.hits_landed
			L["_ph"] = 1
			L["_t"] = 0.0
			L["_n"] = 0
	elif ph == 1:
		var pt := Vector3(1.1, 1.6, -7.5)   # on the shed's front wall
		var ca := _cam_at(host, pt)
		var xh := Aim.cam_point(m.get_world_3d().direct_space_state, null, ca[0], ca[1], m._player_rids())
		var fire: bool = float(L["_t"]) > 0.5 and int(L["_n"]) == 0
		if fire:
			L["_ends"] = []
			L["_n"] = 1
			L["xh"] = xh.p
		_host_input(m, ca[1], 4 | (2 if fire else 0), ca[0])
		if float(L["_t"]) > 1.0:
			var e: Vector3 = (L["_ends"] as Array)[0] if not (L["_ends"] as Array).is_empty() else Vector3.INF
			var off: float = e.distance_to(L["xh"]) if e != Vector3.INF else 99.0
			L["wall_off_m"] = snappedf(off, 0.01)
			L["xh"] = str(L["xh"])
			L["ok"] = int(L["body_hits"]) >= 11 and off < 0.25
			m.lab_report()


## A dummy runs sideways at 6 m/s; the host has a 150 ms round trip and aims where it SAW the dummy
## (150 ms + 50 ms ago). With lag compensation the shots hit; without, they miss.
static func _lab_lag(m, L: Dictionary, host, dt: float) -> void:
	var ds: Array = L["_d"]
	var runner = ds[0]
	m._lab_rtt[1] = 150.0
	var hostpos := Vector3(-6, 1.0, 9)
	_place(host, hostpos)
	_hold_dummies(m, L, [null, Vector3(-12, 1.0, -11), Vector3(-10, 1.0, -11)])
	m._ps(runner.peer_id).hp = 100.0
	var ph: int = L["_ph"]
	# the runner sweeps x = -8..8 along z = -1
	var x: float = -8.0 + fmod(float(L["_t"]) * 6.0, 16.0)
	runner.global_position = Vector3(x, 1.0, -1.0)
	runner.linear_velocity = Vector3(6, 0, 0)
	runner.angular_velocity = Vector3.ZERO
	runner.global_basis = Basis()
	var seen := Guns.hist_at(m._hist.get(runner.peer_id, []), m._clock - Guns.rewind_for(150.0))
	var pt: Vector3 = (seen[0] if not seen.is_empty() else runner.global_position) + Vector3.UP * 0.1
	var ca := _cam_at(host, pt)
	var s: Dictionary = m._ps(1)
	s.mag = 20
	s.bloom = 0.0
	m.lag_comp = ph == 0
	var live: bool = absf(x) < 6.0 and float(L["_t"]) > 0.6
	var fire: bool = live and fmod(float(L["_t"]), 0.25) < dt
	var before: int = m.hits_landed
	_host_input(m, ca[1], 4 | (2 if fire else 0), ca[0])
	if fire:
		L["_n"] = int(L["_n"]) + 1
	L["_hits_" + str(ph)] = m.hits_landed - int(L.get("_base_" + str(ph), 0))
	if int(L["_n"]) >= 10:
		L["hits_comp"] = int(L.get("_hits_0", 0))
		if ph == 0:
			L["_ph"] = 1
			L["_n"] = 0
			L["_base_1"] = m.hits_landed
		else:
			L["hits_comp"] = int(L["_hits_0"])
			L["hits_nocomp"] = int(L["_hits_1"])
			L["rewind_ms"] = int(Guns.rewind_for(150.0) * 1000.0)
			L["ok"] = int(L["hits_comp"]) >= 8 and int(L["hits_nocomp"]) <= 1
			m.lab_report()
	if before < 0:
		pass


## Magazine and reserve counts through firing, a manual reload, an automatic reload, running dry,
## the base bucket and a paint jug, as the server keeps them and as the clients' state says.
static func _lab_reload(m, L: Dictionary, host, dt: float) -> void:
	_hold_dummies(m, L, [Vector3(12, 1.0, 10), Vector3(12, 1.0, -10), Vector3(-10, 1.0, -11)])
	var s: Dictionary = m._ps(1)
	var wd := Guns.w("marker")
	var t: float = L["_t"]
	var ph: int = L["_ph"]
	var aim := Vector3(0, -0.1, -1).normalized()
	var cam: Vector3 = host.global_position + Vector3(0.6, 1.1, 3.0)
	var b := 0
	var step := func(next_ph: int, check: Dictionary) -> void:
		for k in check:
			L[k] = check[k]
		L["_ph"] = next_ph
		L["_t"] = 0.0
	match ph:
		0:   # away from base: fire 5
			_place(host, Vector3(-6, 1.0, -1))
			if t > 0.3 and t < 0.3 + 4.5 * float(wd.cd):
				b = 2
			if t > 1.5:
				step.call(1, {"after5": [s.mag, s.res]})
		1:   # R: reload from the reserve
			b = 128 if t < 0.1 else 0
			if t > 0.3 and t < 1.2:
				L["reloading"] = bool(L.get("reloading", true)) and float(s.rl) > 0.0
			if t > float(wd.reload) + 0.4:
				step.call(2, {"after_reload": [s.mag, s.res]})
		2:   # hold the trigger: the magazine runs dry, it reloads itself
			b = 2 if t < 3.0 else 0
			if t > 3.0 + float(wd.reload) + 0.3:
				step.call(3, {"after_auto": [s.mag, s.res], "client_state": [int(m._st.get(1, {}).get("mag", -1)), int(m._st.get(1, {}).get("res", -1))]})
		3:   # dry: no reserve, empty magazine: nothing fires
			if t < 0.05:
				s.mag = 0
				s.res = 0
			b = 2
			if t > 1.0:
				step.call(4, {"dry": [s.mag, s.res], "dry_shots": m.shots_fired})
		4:   # the base bucket refills the reserve: aim at it, hold LMB (a world button)
			var bk: Vector3 = m.map.buckets[0]
			var tb: Vector3 = m.map.bases[0] - bk
			tb.y = 0.0
			var stand: Vector3 = bk + tb.normalized() * 1.3 + Vector3(0, 1.0, 0)
			_place(host, stand)
			aim = (bk + Vector3.UP * 0.68 - (stand + Vector3.UP * 0.55)).normalized()
			cam = stand + Vector3.UP * 0.55 - aim * 2.5 + Vector3.UP * 0.4
			m.buttons.aim_at(1, "m|bucket0")
			b = 2 if t > 0.15 else 0   # (a fresh press: the one held from the dry step isn't the bucket's)
			if t > 2.5:
				m.buttons.aim_at(1, "")
				step.call(5, {"at_base": [s.mag, s.res]})
		5:   # a paint jug fills it all the way
			if t < 0.05:
				s.res = 3
			var jug = null
			for pk in m._pickups:
				if pk.kind == "jug" and pk.ent != null and is_instance_valid(pk.ent):
					jug = pk.ent
			if jug != null and t > 0.2 and t < 0.4:
				_place(host, jug.global_position + Vector3(0, 0.3, 0))
			if t > 1.0:
				L["after_jug"] = [s.mag, s.res]
				var a5: Array = L["after5"]
				var ar: Array = L["after_reload"]
				var aa: Array = L["after_auto"]
				L["ok"] = a5 == [15, 60] and ar == [20, 55] and int(aa[0]) == 20 and int(aa[1]) == 35 and bool(L.get("reloading", false)) \
					and (L["dry"] as Array) == [0, 0] and int((L["at_base"] as Array)[1]) > 20 and (L["after_jug"] as Array)[1] == 60 \
					and (L["client_state"] as Array) == aa
				m.lab_report()
	_host_input(m, aim, b, cam)


## Body shots: 20 each (5 to eliminate); a headshot does more; the eliminated goes up on the deck; the
## kill feed gets the entry; paint health comes back after a quiet moment.
static func _lab_elim(m, L: Dictionary, host, dt: float) -> void:
	var ds: Array = L["_d"]
	var e1 = ds[0]
	var e2 = ds[1]
	var hostpos := Vector3(-4, 1.0, 6)
	_place(host, hostpos)
	var ph: int = L["_ph"]
	var t: float = L["_t"]
	if ph == 0:
		_hold_dummies(m, L, [Vector3(4, 1.0, 6), Vector3(4, 1.0, 2), Vector3(-12, 1.0, -11)])
	else:
		_hold_dummies(m, L, [null, Vector3(4, 1.0, 2), Vector3(-12, 1.0, -11)])
	var s: Dictionary = m._ps(1)
	s.mag = 20
	s.bloom = 0.0
	match ph:
		0:   # five body shots on e1
			var ca := _cam_at(host, e1.global_position + Vector3.UP * 0.0)
			var fire: bool = t > 0.4 and fmod(t, 0.3) < dt and int(L["_n"]) < 5
			var b := 4 | (2 if fire else 0)
			_host_input(m, ca[1], b, ca[0])
			if fire:
				L["_n"] = int(L["_n"]) + 1
			var hp: Array = L.get("_hp", [])
			var cur := int(round(float(m._ps(e1.peer_id).hp)))
			if hp.is_empty() or int(hp[-1]) != cur:
				hp.append(cur)
			L["_hp"] = hp
			if t > 2.4:
				L["hp_steps"] = hp
				L["e1_out"] = m.out.get(e1.peer_id, false)
				L["feed"] = m.feed.size()
				L["_ph"] = 1
				L["_t"] = 0.0
				L["_n"] = 0
		1:   # a headshot on e2
			var ca := _cam_at(host, e2.global_position + Vector3.UP * 0.68)
			var fire: bool = t > 0.4 and int(L["_n"]) == 0
			_host_input(m, ca[1], 4 | (2 if fire else 0), ca[0])
			if fire:
				L["_n"] = 1
			if t > 0.8:
				L["head_hp"] = int(round(float(m._ps(e2.peer_id).hp)))
				L["heads"] = m.heads.get(1, 0)
				L["_ph"] = 2
				L["_t"] = 0.0
		2:   # wait: e2's paint health comes back; e1 is on the deck by now
			_host_input(m, Vector3(0, -0.2, -1), 0, host.global_position + Vector3(0.6, 1.1, 3.0))
			if t > float(_k(m, "REGEN_DELAY")) + 2.0:
				L["regen_hp"] = int(round(float(m._ps(e2.peer_id).hp)))
				L["e1_on_deck"] = absf(e1.global_position.z) > m.map.deck_z - 1.5
				var steps: Array = L["hp_steps"]
				L["ok"] = steps == [100, 80, 60, 40, 20, 0] and bool(L["e1_out"]) and int(L["feed"]) >= 1 and int(L["head_hp"]) <= 100 - 30 \
					and int(L["heads"]) == 1 and int(L["regen_hp"]) > int(L["head_hp"]) + 15 and bool(L["e1_on_deck"])
				m.lab_report()


# ------------------------------------------------------------------ screenshot poses (--pb-pose=...)
## Run in a window: xvfb-run -a godot --path . --resolution 1280x720 -- --host --port=7820 --name=Smucko
##   --mode=paintball --no-intro --pb-pose=hip --screenshot=/abs/shot.png --shot-delay=10
## hip: firing from the hip at a group; ads: aiming down sights at one; hit: hit markers, damage numbers,
## a kill in the feed, a hit indicator; reload: low ammo + reloading; board: the scoreboard.

static func _pose(m, dt: float) -> void:
	var L: Dictionary = m.lab_m
	var host = m.game.players_by_peer.get(1)
	if host == null or m.round_n < 1:
		return
	if not L.has("_d"):
		L["_d"] = _spawn_dummies(m, 3, Callable(), ["Ann", "Bob", "Cy", "Dee", "Ed"])
		L["_t"] = 0.0
	L["_t"] = float(L["_t"]) + dt
	var t: float = L["_t"]
	var ds: Array = L["_d"]
	var enemies: Array = ds.filter(func(d): return d.team == 1)
	var mates: Array = ds.filter(func(d): return d.team == 0)
	var hostpos := Vector3(-9, 1.0, 3.0)
	_place(host, hostpos, -PI * 0.5)
	var spots := [Vector3(5, 1.0, 1.0), Vector3(8, 1.0, -2.5), Vector3(10.5, 1.0, 4.5)]
	if m.pose == "ads":
		spots = [Vector3(7, 1.0, 1.5), Vector3(11, 1.0, -3.0), Vector3(12, 1.0, 6.0)]
	for i in enemies.size():
		var e = enemies[i]
		var sp: Vector3 = spots[i % spots.size()]
		if m.pose != "hit" or i != 1 or not m.out.get(e.peer_id, false):
			_place(e, sp + Vector3(0, 0, sin(t * 0.9 + i) * 0.8), PI * 0.5)
			e.facing = Vector3(-1, 0, 0)
		m.game.inputs[e.peer_id] = {"m": Vector2.ZERO, "a": Vector3(-1, -0.1, 0), "b": 256 if i == 2 else 0}
	for i in mates.size():
		_place(mates[i], Vector3(-11.5, 1.0, -3.0 + i * 1.5), -PI * 0.5)
		m.game.inputs[mates[i].peer_id] = {}
	var tgt = enemies[0]
	var aim_pt: Vector3 = tgt.global_position + Vector3.UP * 0.15
	var rig = m.game.rig
	var s: Dictionary = m._ps(1)
	m.pose_b = 0
	match m.pose:
		"hip":
			m.pose_b = 2
			aim_pt = tgt.global_position + Vector3(0.6, 0.3, 0)
			s.res = 60
			if int(s.mag) < 8:
				s.mag = 16
		"ads":
			m.pose_b = 4
		"hit":
			m.pose_b = 2 | 4
			for e in enemies:
				if e != enemies[1]:
					m._ps(e.peer_id).hp = 100.0
			if t > 7.0 and not m.out.get(enemies[1].peer_id, false):
				m._damage(enemies[1], host, 200.0, Vector3(1, 0, 0), true, Guns.w("marker"))
			if fmod(t, 0.35) < dt:
				m._damage(host, enemies[2], 12.0, Vector3(-1, 0, 0), false, Guns.w("marker"))
				m._ps(1).hp = 58.0
			s.mag = maxi(int(s.mag), 12)
		"reload":
			s.mag = 3
			s.res = 57
			if float(s.rl) <= 0.0 or float(s.rl) < Guns.w("marker").reload * 0.45:
				s.rl = float(Guns.w("marker").reload) * 0.58
			m._ps(1).hp = 64.0
			m._ps(1).hurt = m._clock
		"board":
			m.ui.force_board = true
			m.outs_by[1] = 3
			m.tags[1] = 17
			m.dmg_by[1] = 342.0
			m.heads[1] = 2
			m.deaths[enemies[0].peer_id] = 2
			m.outs_by[enemies[0].peer_id] = 1
			m.tags[enemies[0].peer_id] = 9
			m.dmg_by[enemies[0].peer_id] = 187.0
			m.outs_by[mates[0].peer_id] = 2
			m.tags[mates[0].peer_id] = 11
			m.dmg_by[mates[0].peer_id] = 230.0
			m.deaths[mates[1].peer_id] = 1
			m.tags[enemies[1].peer_id] = 6
			m.dmg_by[enemies[1].peer_id] = 120.0
			m._board_dirty = true
	# The pose's buttons go to the server too (the window may not have focus under xvfb).
	var inp: Dictionary = m.game.inputs.get(1, {})
	inp["b"] = int(inp.get("b", 0)) | m.pose_b
	m.game.inputs[1] = inp
	if rig != null:
		var cam: Vector3 = rig.cam.global_position
		var to: Vector3 = aim_pt - (host.global_position + Vector3.UP * 0.9)
		rig.yaw = atan2(-to.x, -to.z)
		var flat := Vector2(to.x, to.z).length()
		var want_pitch := rad_to_deg(atan2(aim_pt.y - cam.y, maxf(flat + 3.0, 0.1)))
		rig.pitch = lerpf(rig.pitch, clampf(want_pitch, -30.0, 20.0), 0.2)
	if t < 0.2:
		m.round_t = 20.0


# ------------------------------------------------------------------ trampolines, storm, bucket, overtime

## Every trampoline on this map: run onto it and off in 12 directions (sprinting, and at dive speed), and
## bounce in place. The host must never be knocked down or tip over, and never land outside the arena cage
## (map.cage_rect, else map.half): playtest 2026-11-29, a bounce took the owner out of the arena.
static func _lab_tramp(m, L: Dictionary, host, dt: float) -> void:
	_hold_dummies(m, L, [Vector3(0, 1.0, -2.0), Vector3(2, 1.0, -2.0), Vector3(-2, 1.0, -2.0)])
	var tramps: Array = m.map.tramps
	var rect: Rect2 = m.map.cage_rect if m.map.cage_rect.has_area() else Rect2(-m.map.half.x, -m.map.half.y, m.map.half.x * 2.0, m.map.half.y * 2.0)
	if tramps.is_empty():
		L["tramps"] = 0
		L["ok"] = false
		L["why"] = "no trampolines on this map: don't list a tramp lab for it"
		m.lab_report()
		return
	# trials: per trampoline, 12 directions x 2 speeds, then one in place
	var per := 12 * 2 + 1
	var i: int = L["_n"]
	if i >= tramps.size() * per:
		L["tramps"] = tramps.size()
		L["trials"] = i
		L["cage"] = [rect.position.x, rect.position.y, rect.end.x, rect.end.y]
		L["ok"] = int(L.get("outs", 0)) == 0 and int(L.get("knocks", 0)) == 0 and float(L.get("min_up", 1.0)) > 0.5 \
			and int(L.get("fell", 0)) == 0 and int(L.get("high", 0)) == 0 and m.tramp_bounces >= i and float(L.get("max_y", 0.0)) > 4.0
		L["bounces"] = m.tramp_bounces
		m.lab_report()
		return
	var tp: Vector3 = tramps[i / per]
	var k: int = i % per
	var still: bool = k == per - 1
	var a := TAU * float(k % 12) / 12.0
	var dir := Vector3(cos(a), 0, sin(a))
	var spd := 0.0 if still else (8.0 if k < 12 else 12.0)
	var t: float = L["_t"]
	if t < dt * 1.5:
		_place(host, tp + Vector3(0, m.map.tramp_top + 0.85 + 0.25, 0) - dir * (0.0 if still else 0.6))
		host.linear_velocity = dir * spd + Vector3.DOWN * 1.0
		host.last_v = host.linear_velocity
		host.knocked = 0.0
		L["_out"] = false
	var mv := Vector2(dir.x, dir.z) if not still else Vector2.ZERO
	_host_input(m, dir + Vector3.DOWN * 0.1, 16 if not still else 0, host.global_position - dir * 3.0 + Vector3.UP * 1.5, mv)
	var pos: Vector3 = host.global_position
	L["max_y"] = maxf(float(L.get("max_y", 0.0)), pos.y)
	var upd: float = host.global_basis.y.dot(Vector3.UP)
	if upd < float(L.get("min_up", 1.0)) and pos.y > 1.7 and spd < 10.0:   # (tipping in the air off a sprint's bounce; crashing into a house corner later is the usual wobble)
		L["min_up"] = upd
		L["min_up_at"] = "%d:%.1f,%.1f,%.1f t%.1f" % [i, pos.x, pos.y, pos.z, t]
	if host.knocked > 0.0 and not bool(L.get("_kn", false)):
		L["_kn"] = true
		L["knocks"] = int(L.get("knocks", 0)) + 1
		L["knock_at"] = "%d:%.0f,%.1f,%.0f" % [i, pos.x, pos.y, pos.z]
	if not rect.grow(0.4).has_point(Vector2(pos.x, pos.z)) and not bool(L["_out"]):
		L["_out"] = true
		L["outs"] = int(L.get("outs", 0)) + 1
		L["out_at"] = "%d:%.1f,%.1f,%.1f" % [i, pos.x, pos.y, pos.z]
	if pos.y < m.kill_y + 1.0:
		L["fell"] = int(L.get("fell", 0)) + 1
	if t > (4.0 if still else 3.2):
		if pos.y > 4.4 and absf(host.linear_velocity.y) < 0.5:
			L["high"] = int(L.get("high", 0)) + 1   # came to rest up high: a roof (upper floors are at 3 m)
			L["high_at"] = "%d:%.1f,%.1f,%.1f" % [i, pos.x, pos.y, pos.z]
		L["_n"] = i + 1
		L["_t"] = 0.0
		L["_kn"] = false


## THUNDERSTORM: four players stand still, spread over the lawn, for 150 s of storm. Every strike's ring
## shows BOLT_WARN s; nobody is aimed at twice in a row; nobody is struck (or aimed at) twice within
## BOLT_PLAYER_CD s; at most about BOLT_AIMED of the strikes are aimed; a strike shoves, never knocks.
static func _lab_storm(m, L: Dictionary, host, dt: float) -> void:
	var spots := [Vector3(-8, 1.0, 4), Vector3(8, 1.0, -4), Vector3(0, 1.0, 8), Vector3(-9, 1.0, -7)]
	var ds: Array = L["_d"]
	var all: Array = [host] + ds
	var t: float = L["_t"]
	if t < dt * 1.5:
		m._bolt_t = 1.0
	m._tick_storm(dt)
	for k in all.size():
		var q = all[k]
		if not is_instance_valid(q):
			continue
		if fmod(t, 1.0) < dt:
			_place(q, spots[k])   # back to the spot once a second (the shove moves them in between)
		m.game.inputs[q.peer_id] = {}
		L["_kn"] = int(L.get("_kn", 0)) + (1 if q.knocked > 0.0 else 0)
		var hv := Vector2(q.linear_velocity.x, q.linear_velocity.z).length()
		L["max_shove"] = maxf(float(L.get("max_shove", 0.0)), hv)
	if t < 150.0:
		return
	# Read the log: [clock, aimed pid, [struck pids]]
	var last_aimed := 0
	var twice := 0
	var aimed := 0
	var gaps := {}
	var min_gap := 999.0
	var struck_n := 0
	for e in m.bolt_log:
		var who: int = int(e[1])
		if who != 0:
			aimed += 1
			if who == last_aimed:
				twice += 1
			last_aimed = who
		var hit: Array = e[2] if e.size() > 2 else []
		var evs: Array = hit.duplicate()
		if who != 0 and not evs.has(who):
			evs.append(who)
		for pid in evs:
			struck_n += 1
			if gaps.has(pid):
				min_gap = minf(min_gap, float(e[0]) - float(gaps[pid]))
			gaps[pid] = float(e[0])
	L["strikes"] = m.bolt_log.size()
	L["aimed"] = aimed
	L["aimed_twice_in_a_row"] = twice
	L["player_events"] = struck_n
	L["min_gap_s"] = snappedf(min_gap, 0.1)
	L["warn_s"] = _k(m, "BOLT_WARN")
	L["knocked_ticks"] = int(L.get("_kn", 0))
	L["ok"] = m.bolt_log.size() >= 20 and twice == 0 and min_gap >= float(_k(m, "BOLT_PLAYER_CD")) - 2.6 - 0.05 \
		and float(aimed) <= m.bolt_log.size() * 0.6 and int(L["knocked_ticks"]) == 0 and float(L["max_shove"]) > 2.0 \
		and float(_k(m, "BOLT_WARN")) >= 2.2 and struck_n >= 4
	m.lab_report()


## The base paint bucket is a world button: aim at it, hold LMB, the reserve refills (no shot fired);
## full = it refuses; the other team's bucket refuses; a passing stroll by the base no longer refills.
static func _lab_bucket(m, L: Dictionary, host, dt: float) -> void:
	_hold_dummies(m, L, [Vector3(12, 1.0, 10), Vector3(12, 1.0, -10), Vector3(-10, 1.0, -11)])
	var s: Dictionary = m._ps(1)
	var t: float = L["_t"]
	var ph: int = L["_ph"]
	var bk: Vector3 = m.map.buckets[0]
	var to_base: Vector3 = m.map.bases[0] - bk
	to_base.y = 0.0
	var stand: Vector3 = bk + to_base.normalized() * 1.3 + Vector3(0, 1.0, 0)
	var eye: Vector3 = stand + Vector3.UP * 0.55
	var aim: Vector3 = (bk + Vector3.UP * 0.68 - eye).normalized()
	var cam: Vector3 = eye - aim * 2.5 + Vector3.UP * 0.4
	var B = m.buttons
	var b := 0
	match ph:
		0:   # standing in the base, not aiming at the bucket: no refill any more (no zone)
			_place(host, m.map.bases[0] + Vector3(0, 1.0, 0))
			if t < 0.05:
				s.mag = 20
				s.res = 5
			B.aim_at(1, "")
			if t > 2.0:
				L["zone_res"] = int(s.res)
				L["_ph"] = 1
				L["_t"] = 0.0
		1:   # aim at our bucket, hold LMB
			_place(host, stand)
			B.aim_at(1, "m|bucket0")
			if t < 0.05:
				L["_shots"] = m.shots_fired
			b = 2
			if t > 0.6 and not L.has("res_mid"):
				L["res_mid"] = int(s.res)
				L["check"] = B._check(1, "m", "bucket0", false)
			if t > 2.5:
				L["res_full"] = int(s.res)
				L["shots_while_dunking"] = m.shots_fired - int(L["_shots"])
				L["holds"] = m.bucket_fills
				L["_ph"] = 2
				L["_t"] = 0.0
		2:   # let go; full now: a press is refused
			_place(host, stand)
			B.aim_at(1, "m|bucket0")
			b = 2 if t > 0.3 and t < 0.5 else 0
			if t > 0.4 and not L.has("refused_full"):
				L["refused_full"] = B.press(1, "m", "bucket0")   # (what a click's RPC does)
			if t > 0.8:
				L["_ph"] = 3
				L["_t"] = 0.0
		3:   # the other team's bucket: refused
			var bk1: Vector3 = m.map.buckets[1]
			var tb1: Vector3 = m.map.bases[1] - bk1
			tb1.y = 0.0
			var st1: Vector3 = bk1 + tb1.normalized() * 1.3 + Vector3(0, 1.0, 0)
			_place(host, st1)
			aim = (bk1 + Vector3.UP * 0.68 - (st1 + Vector3.UP * 0.55)).normalized()
			cam = st1 + Vector3.UP * 0.55 - aim * 2.5 + Vector3.UP * 0.4
			if t < 0.05:
				s.res = 5
			B.aim_at(1, "m|bucket1")
			b = 2 if t > 0.3 else 0
			if t > 0.4 and not L.has("refused_team"):
				L["refused_team"] = B.press(1, "m", "bucket1")
			if t > 1.2:
				L["res_enemy"] = int(s.res)
				L["ok"] = int(L["zone_res"]) == 5 and int(L["res_mid"]) > 5 and int(L["res_mid"]) < 60 and int(L["res_full"]) == 60 \
					and int(L["shots_while_dunking"]) == 0 and str(L["refused_full"]) == "disabled" and str(L["refused_team"]) == "team" and int(L["res_enemy"]) == 5
				L["stats"] = B.stats
				m.lab_report()
	_host_input(m, aim, b, cam)


## Overtime: a 1v1 where nobody shoots. The round clock runs out with both standing: OVERTIME, the paint
## drip takes everyone down, no regen, and the round ends inside OT_MAX with one team winning (here the
## host dealt the only damage, so RED takes it even if both drip out together). The HUD says overtime.
static func _lab_overtime(m, L: Dictionary, host, dt: float) -> void:
	var ds: Array = L["_d"]
	var far := [Vector3(10, 1.0, 8), Vector3(12, 1.0, -8), Vector3(-12, 1.0, -9)]
	if m.round_n >= 1 and m._pause <= 0.0 and not L.has("_hit"):
		L["_hit"] = true
		m._damage(ds[0], host, 10.0, Vector3(1, 0, 0), false, Guns.w("marker"))   # 10 damage dealt by RED
	if not L.has("rounds_seen") and m._pause <= 0.0:
		_place(host, Vector3(-10, 1.0, 0))
		for i in ds.size():
			if is_instance_valid(ds[i]) and not m.out.get(ds[i].peer_id, false):
				_place(ds[i], far[i])
				m.game.inputs[ds[i].peer_id] = {}
		_host_input(m, Vector3(0, -0.3, -1).normalized(), 0, host.global_position + Vector3(0.6, 1.1, 3.0))
	if m.overtime and not L.has("ot_at"):
		L["ot_at"] = snappedf(m.round_t, 0.1)
		L["hud_ot"] = int(m.hud().pb[11])
	if m.overtime:
		L["ot_regen"] = bool(L.get("ot_regen", false)) or bool(m._ps(1).regen)
	if m._round_winner >= 0 or (m._pause > 0.0 and m.round_n >= 1 and L.has("ot_at")):
		L["rounds_seen"] = true
		L["round_winner"] = m._round_winner
		L["ot_len"] = snappedf(m._ot_t, 0.1) if m.overtime else snappedf(m.round_t - float(L["ot_at"]), 0.1)
		# The card's numbers come from the constants (overtime length, regen delay)
		var card := JSON.stringify(Intros.card("paintball"))
		L["card_numbers"] = ("%d s" % int(_k(m, "OT_MAX"))) in card and ("%s s" % str(_k(m, "REGEN_DELAY"))) in card
		L["ok"] = L.has("ot_at") and int(L["hud_ot"]) == 1 and m._round_winner == 0 and float(L["ot_len"]) <= float(_k(m, "OT_MAX")) + 0.5 \
			and not bool(L.get("ot_regen", false)) and bool(L["card_numbers"])
		m.lab_report()
	if m._clock > 120.0:
		L["ok"] = false
		L["why"] = "no end"
		m.lab_report()


## Alone in a match: a bot fills the other team (review 3.9 S2: a one-team match used to end as a draw),
## plays (moves and shoots), and the round can be won.
static func _lab_fill(m, dt: float) -> void:
	var L: Dictionary = m.lab_m
	var host = m.game.players_by_peer.get(1)
	if host == null or m.round_n < 1:
		return
	L["_t"] = float(L.get("_t", 0.0)) + dt
	_host_input(m, Vector3(0, -0.2, -1).normalized(), 0, host.global_position + Vector3(0.6, 1.1, 3.0))
	if not L.has("bots"):
		L["bots"] = m._fill_bots.size()
		L["bot_team"] = int(m._fill_bots[0].team) if not m._fill_bots.is_empty() else -1
		L["host_team"] = int(host.team)
		L["contested"] = m.contested
	if float(L["_t"]) > 20.0:
		L["bot_shots"] = m.shots_fired
		L["ok"] = int(L["bots"]) == 1 and int(L["bot_team"]) == 1 - int(L["host_team"]) and bool(L["contested"]) and m.shots_fired > 0
		m.lab_report()


# ------------------------------------------------------------------ sounds (paintball_sfx, paintball_sfx_net)

static func _tal(ev: String) -> int:
	return int(AudioS.tally.get(ev, 0))


## A server shot from p at a point (the input's aim and camera set just before, as a real shot reads them).
static func _shot_at(m, p, w: String, pt: Vector3) -> void:
	var s: Dictionary = m._ps(p.peer_id)
	s.w = w
	s.mag = maxi(int(s.mag), 3)
	s.rl = 0.0
	s.cd = 0.0
	s.bloom = 0.0
	s.ads = true
	s.ads_k = 1.0   # (fully aimed: the sights blend in over time since the game-feel pass)
	var ca := _cam_at(p, pt)
	m.game.inputs[p.peer_id] = {"m": Vector2.ZERO, "a": (ca[1] as Vector3).normalized(), "b": 0, "o": ca[0]}
	m._fire(p, s, Guns.w(w))
	m._flush_tracers()


static func _sfx_verdict(m, L: Dictionary, f: Array) -> void:
	if int(L.get("_kid", 0)) > 0:
		OS.kill(int(L["_kid"]))
		L["_kid"] = -1
	L["ok"] = f.is_empty()
	if not f.is_empty():
		L["FAIL"] = "; ".join(PackedStringArray(f))
	m.lab_report()


## Host + 3 dummies, everything through the real paths (server _fire / _damage, the host's client side).
static func _lab_sfx(m, L: Dictionary, host, _dt: float) -> void:
	var ds: Array = L["_d"]
	var e1 = ds[0]
	var e2 = ds[1]
	var mate = ds[2]
	var t: float = L["_t"]
	var ph: int = L["_ph"]
	_place(host, Vector3(-4, 1.0, 6))
	_hold_dummies(m, L, [null if m.out.get(e1.peer_id, false) else Vector3(4, 1.0, 6), Vector3(4, 1.0, 2), null if m.out.get(mate.peer_id, false) else Vector3(-12, 1.0, -11)])
	_sfx_step(m, L, host, e1, e2, mate, t, ph)


static func _sfx_step(m, L: Dictionary, host, e1, e2, mate, t: float, ph: int) -> void:
	match ph:
		0:
			if t < 0.6:
				return
			AudioS.tally.clear()
			var sky: Vector3 = e2.global_position + Vector3(-3, 30, -3)
			for w in Guns.IDS:   # an enemy fires each gun once at the sky: one sound per shot (not per pellet)
				_shot_at(m, e2, w, sky)
			L["others_shots"] = [_tal("pnt_marker"), _tal("pnt_slugger"), _tal("pnt_splatter")]
			_shot_at(m, host, "splatter", host.global_position + Vector3(3, 30, -3))   # my own: not echoed back
			L["own_echo"] = _tal("pnt_splatter") - 1
		1:   # a body shot on e1, then the one that takes it out
			if t < 0.3:
				return
			_shot_at(m, host, "marker", e1.global_position)
			L["hit_after_body"] = [_tal("pnt_hit"), _tal("pnt_confirm")]
			m._ps(e1.peer_id).hp = 5.0
			_shot_at(m, host, "marker", e1.global_position)
			L["after_kill"] = [_tal("pnt_hit"), _tal("pnt_confirm"), _tal("pnt_out")]
			L["splats"] = _tal("splat")
		2:   # a headshot on e2; then someone else's kill (e2 takes out my teammate): nothing private for me
			if t < 0.3:
				return
			_shot_at(m, host, "marker", e2.global_position + Vector3.UP * 0.68)
			L["head"] = _tal("pnt_head")
			m._damage(mate, e2, 500.0, Vector3.FORWARD, false, Guns.w("marker"))
			m._hit_mark(e2.peer_id, 500, false, true, mate.global_position)
			L["others_kill"] = [_tal("pnt_confirm"), _tal("pnt_out")]
			# reloads: mine (from my state) and e2's (at its body)
			m._ps(1).rl = 1.0
			m._ps(1).mag = 3
			m._ps(e2.peer_id).rl = 1.0
		3:
			if t < 1.6:
				return
			L["reload"] = [_tal("pnt_reload"), _tal("pnt_reload_done")]
			# dry: no paint at all, the trigger held (the client's predicted shot path)
			m._ps(1).mag = 0
			m._ps(1).res = 0
		4:   # (once my client has the dry state)
			if t < 0.4:
				return
			L["_m0"] = _tal("pnt_marker")
			m.pred_mag = -1
			m.pose_b = 2
		5:
			if t < 0.6:
				return
			m.pose_b = 0
			L["empty"] = _tal("pnt_empty")
			L["fires_while_dry"] = _tal("pnt_marker") - int(L["_m0"])
			m._damage(host, e2, 500.0, Vector3.FORWARD, false, Guns.w("marker"))   # I go out
			L["out"] = _tal("pnt_out")
			var f: Array = []
			if L["others_shots"] != [1, 1, 1]:
				f.append("each gun's shot should sound once: %s" % str(L["others_shots"]))
			if int(L["own_echo"]) != 0:
				f.append("my own shot came back from the tracer")
			if L["hit_after_body"] != [1, 0]:
				f.append("body hit: %s" % str(L["hit_after_body"]))
			if L["after_kill"] != [1, 1, 0]:
				f.append("kill: %s" % str(L["after_kill"]))
			if int(L["head"]) != 1:
				f.append("no headshot marker")
			if L["others_kill"] != [1, 0]:
				f.append("someone else's kill played a private cue: %s" % str(L["others_kill"]))
			if int((L["reload"] as Array)[0]) < 2 or int((L["reload"] as Array)[1]) < 2:
				f.append("reloads (mine + theirs): %s" % str(L["reload"]))
			if int(L["empty"]) < 1 or int(L["fires_while_dry"]) != 0:
				f.append("dry trigger: %d clicks, %d shots" % [int(L["empty"]), int(L["fires_while_dry"])])
			if int(L["out"]) != 1:
				f.append("no out sting when I went out")
			if int(L["splats"]) < 1:
				f.append("no splat at the one going out")
			_sfx_verdict(m, L, f)
			return
	L["_ph"] = ph + 1
	L["_t"] = 0.0


## The same over the network: a real --join client (no --bot) on BLUE. The host takes it out with the MARKER;
## it takes the host out with the SLUGGER. Its tally comes back (paintball.gd _lab_heard) twice a second.
static func _lab_sfx_net(m, L: Dictionary, host, dt: float) -> void:
	var t: float = L["_t"]
	var ph: int = L["_ph"]
	_place(host, Vector3(-4, 1.0, 6))
	_hold_dummies(m, L, [Vector3(12, 1.0, 10), Vector3(4, 1.0, -6), Vector3(-12, 1.0, -11)])
	if not (m.game.inputs.get(1, {}) as Dictionary).has("o"):
		_host_input(m, Vector3(0, -0.1, -1), 0, host.global_position + Vector3(0.6, 1.1, 3.0))
	var cp = null
	for pid in m.game.players_by_peer:
		if int(pid) != 1 and Net.is_peer(int(pid)):
			cp = m.game.players_by_peer[pid]
	var heard: Dictionary = m.lab_heard
	var base: Dictionary = L.get("_base", {})
	if int(L.get("_kid", 0)) == 0 and t > 1.0:
		var args := PackedStringArray(["--headless", "--fixed-fps", "60"])
		if OS.has_feature("editor"):
			args.append_array(["--path", ProjectSettings.globalize_path("res://")])
		args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=Ears", "--lab=paintball_sfx_client"])
		L["_kid"] = OS.create_process(OS.get_executable_path(), args)
	L["_all_t"] = float(L.get("_all_t", 0.0)) + dt
	if float(L["_all_t"]) > 150.0:
		_sfx_verdict(m, L, ["timeout (phase %d, client %s)" % [ph, "in" if cp != null else "never joined"]])
		return
	if cp != null and ph > 0:
		if not m.out.get(cp.peer_id, false):
			_place(cp, Vector3(4, 1.0, 6), PI * 0.5)
		m._lab_rtt[cp.peer_id] = 0.0
	match ph:
		0:   # wait for the client's body, then for its reports to start
			if cp == null or heard.is_empty() or t < 3.0:
				return
			_revive(m, cp, 1)
			L["client_is_peer"] = Net.is_peer(cp.peer_id)
		1:   # let its state settle, then snapshot both tallies
			if t < 1.0:
				return
			L["_base"] = heard.duplicate()
			AudioS.tally.clear()
		2:   # the host paints the client out with the MARKER (hit, hit, out)
			if t < 0.3:
				return
			var n := int(L.get("_n", 0))
			if n >= 2:
				m._ps(cp.peer_id).hp = 5.0
			_shot_at(m, host, "marker", cp.global_position)
			L["_n"] = n + 1
			L["_t"] = 0.0
			if n < 2:
				return
		3:   # another player reloading near it (e2)
			if t < 0.5:
				return
			m._ps((L["_d"] as Array)[1].peer_id).rl = 1.0
		4:   # the client back in; it takes the host out with the SLUGGER
			if t < 2.5:
				return
			_revive(m, cp, 1)
			_place(cp, Vector3(4, 1.0, 6), PI * 0.5)
			m._ps(1).hp = 30.0
			_shot_at(m, cp, "slugger", host.global_position)
			L["host_out"] = m.out.get(1, false)
		5:   # the last reports
			if t < 2.5:
				return
			var cl := {}
			for ev in ["pnt_marker", "pnt_slugger", "pnt_hit", "pnt_head", "pnt_confirm", "pnt_out", "pnt_reload", "splat"]:
				cl[ev] = int(heard.get(ev, 0)) - int(base.get(ev, 0))
			L["client_heard"] = cl
			var hs := {}
			for ev in ["pnt_marker", "pnt_slugger", "pnt_hit", "pnt_confirm", "pnt_out"]:
				hs[ev] = _tal(ev)
			L["host_heard"] = hs
			var f: Array = []
			if not bool(L.get("client_is_peer", false)):
				f.append("the client isn't a real network peer")
			if int(cl.pnt_marker) < 1:
				f.append("the client didn't hear the host's MARKER")
			if int(cl.pnt_out) != 1:
				f.append("the client's out sting: %d" % int(cl.pnt_out))
			if int(cl.pnt_confirm) != 1:
				f.append("the client's kill confirm: %d" % int(cl.pnt_confirm))
			if int(cl.pnt_hit) != 0 or int(cl.pnt_head) != 0:
				f.append("the client heard the host's hit markers")
			if int(cl.pnt_slugger) != 0:
				f.append("the client heard its own SLUGGER echoed back")
			if int(cl.pnt_reload) < 1:
				f.append("the client didn't hear the other player reload")
			if int(cl.splat) < 1:
				f.append("no splat at the client going out")
			if not bool(L.get("host_out", false)):
				f.append("the client's SLUGGER shot didn't take the host out")
			if int(hs.pnt_slugger) < 1:
				f.append("the host didn't hear the client's SLUGGER")
			if int(hs.pnt_hit) < 1 or int(hs.pnt_confirm) != 1:
				f.append("the host's own hit / confirm: %d / %d" % [int(hs.pnt_hit), int(hs.pnt_confirm)])
			if int(hs.pnt_out) != 1:
				f.append("the host's out sting: %d" % int(hs.pnt_out))
			_sfx_verdict(m, L, f)
			return
	L["_ph"] = ph + 1
	L["_t"] = 0.0


static func _revive(m, p, team: int) -> void:
	m.out.erase(p.peer_id)
	m._out_t.erase(p.peer_id)
	p.eliminated = false
	p.knocked = 0.0
	p.team = team
	m.teams[p.peer_id] = team
	m._fresh(p.peer_id)
