extends RefCounted
## Backyard Paintball bots: the same inputs a person sends ({"m", "a", "b"}), so they play by the same
## rules (spread, ADS, reloads, ammo). Used by the lab teams (pb_lab.gd) and --bot clients (bot_input).
## - pick the nearest enemy they can see (line of sight), react after a beat, aim with an error that
##   settles while they track (never perfect), fire in bursts, aim down sights at range, crouch sometimes;
## - reload when dry or when nobody is in sight; duck behind cover (map.cover) to reload or when hurt;
## - out of paint: back to the base PAINT BUCKET (aim at it, hold LMB: a world button) or the nearest paint
##   jug; out of the round: lob water balloons.
## - getting somewhere (cover, refills, a hidden enemy): straight when nothing solid is in the way, else
##   along the map's waypoints (map.nav, linked where they see each other: through doors, up stairs).

const Guns = preload("res://scripts/modes/paintball/guns.gd")
const BotBrain = preload("res://scripts/bot_brain.gd")   # per-bot skill (docs/designs/bots.md)
const RANGE_PREF := {"marker": 13.0, "slugger": 19.0, "splatter": 5.0}


static func think(m, p, dt: float) -> Dictionary:
	var pid: int = p.peer_id
	var mem: Dictionary = m.bot_mem.get(pid, {})
	if mem.is_empty():
		mem = {"t": randf() * 3.0, "scan": 0.0, "tgt": null, "react": 0.0, "err": Vector2.ZERO, "seen": 0.0, "cover": Vector3.INF,
			"cover_t": 0.0, "stuck": 0.0, "unstick": 0.0, "last_pos": p.global_position, "burst": 0.0, "crouchy": randf() < 0.5,
			"aimed": 0.0, "head": randf() < 0.12, "pre_b": 0}
		m.bot_mem[pid] = mem
	mem.t = float(mem.t) + dt
	var t: float = mem.t
	if m.out.get(pid, false):
		return _heckle(m, p, mem)
	var s: Dictionary = m._ps(pid)
	var wd := Guns.w(s.w)
	var eye: Vector3 = p.global_position + Vector3.UP * 0.55
	# Who to shoot: re-scan a few times a second.
	mem.scan = float(mem.scan) - dt
	if float(mem.scan) <= 0.0:
		mem.scan = 0.25
		var best = null
		var bd := 1e9
		var vis := false
		for q in m.players():
			if q.team == p.team or q.team < 0 or m.out.get(q.peer_id, false):
				continue
			var d: float = q.global_position.distance_to(p.global_position)
			var sees := _los(m, eye, q.global_position + Vector3.UP * 0.2)
			var score := d - (20.0 if sees else 0.0)
			if score < bd:
				bd = score
				best = q
				vis = sees
		if best != mem.tgt or (vis and float(mem.seen) <= 0.0):
			var sk := BotBrain.skill(pid) if Net.lab == "" else 0.7   # (labs keep their tuned average)
			mem.react = randf_range(0.5, 0.9) * lerpf(1.4, 0.65, sk)   # a beat before they shoot at someone new
			mem.err = Vector2(randf_range(-1, 1), randf_range(-1, 1)).normalized() * randf_range(4.0, 7.0) * lerpf(1.35, 0.7, sk)
			mem.head = randf() < 0.12
		mem.tgt = best
		mem.seen = 1.0 if vis else 0.0
	var tgt = mem.tgt
	if tgt != null and not is_instance_valid(tgt):
		tgt = null
		mem.tgt = null
	var b := 0
	var mv := Vector3.ZERO
	var a: Vector3 = p.aim_flat * 0.97 + Vector3.DOWN * 0.24
	var visible: bool = tgt != null and float(mem.seen) > 0.0
	var dist: float = tgt.global_position.distance_to(p.global_position) if tgt != null else 99.0
	var hp: float = s.hp
	var mag: int = s.mag
	var res: int = s.res
	var reloading: bool = float(s.rl) > 0.0
	# Aim: chest (sometimes the head), with an error that shrinks while they keep tracking.
	if tgt != null:
		var aim_pt: Vector3 = tgt.global_position + Vector3.UP * (0.6 if mem.head else 0.1)
		var to := aim_pt - eye
		var e: Vector2 = mem.err
		if visible:
			mem.react = maxf(0.0, float(mem.react) - dt)
			var floor_deg := 1.8 if Net.lab != "" else lerpf(2.6, 1.3, BotBrain.skill(pid))
			e = e.move_toward(e.normalized() * floor_deg, dt * 1.6)   # settles to ~1.3-2.6 deg by skill, never zero
			mem.err = e
		var dir := to.normalized()
		var side := dir.cross(Vector3.UP).normalized()
		dir = dir.rotated(Vector3.UP, deg_to_rad(e.x + sin(t * 2.1 + pid) * 0.4))
		if side.length() > 0.1:
			dir = dir.rotated(side, deg_to_rad(e.y * 0.5))
		a = dir.normalized()
	# Where to go
	var want_cover: bool = visible and (reloading or (hp < 45.0 and float(s.hurt) > m._clock - 3.0) or (mag == 0 and res > 0))
	var no_paint: bool = mag == 0 and res == 0
	var bkey := "m|bucket%d" % p.team
	var bk: Vector3 = m.map.buckets[p.team] if p.team >= 0 and p.team < m.map.buckets.size() else Vector3.INF
	var at_bucket: bool = bk != Vector3.INF and Vector2(bk.x - p.global_position.x, bk.z - p.global_position.z).length() < 2.0
	var dunking: bool = at_bucket and res < int(wd.reserve) and (no_paint or bool(mem.get("dunk", false)))
	if dunking:
		# At the bucket: look at it and hold LMB until the reserve is full (the click is the bucket's, not a shot)
		mem.dunk = true
		a = (bk + Vector3.UP * 0.68 - eye).normalized()
		_hover(m, pid, mem, bkey)
		b |= 2
	else:
		if bool(mem.get("dunk", false)):
			mem.dunk = false
		_hover(m, pid, mem, "")
	if dunking:
		pass
	elif no_paint:
		mv = _go(m, p, mem, _nearest_refill(m, p))
		b |= 16
	elif want_cover:
		if mem.cover == Vector3.INF or float(mem.cover_t) <= 0.0:
			mem.cover = _cover_spot(m, p, tgt)
			mem.cover_t = 2.5
			mem.in_cover = false
			m.lab_m["_cover_moves"] = int(m.lab_m.get("_cover_moves", 0)) + 1
		mem.cover_t = float(mem.cover_t) - dt
		if mem.cover != Vector3.INF:
			var to_c: Vector3 = mem.cover - p.global_position
			to_c.y = 0.0
			if to_c.length() > 0.8 or absf(mem.cover.y - p.global_position.y) > 1.6:
				mv = _go(m, p, mem, mem.cover)
				b |= 16 if to_c.length() > 3.0 else 0
			else:
				b |= 256   # duck
				if not mem.get("in_cover", false):
					mem.in_cover = true
					m.lab_m["_cover_reached"] = int(m.lab_m.get("_cover_reached", 0)) + 1
	elif tgt != null:
		mem.cover = Vector3.INF
		var pref: float = RANGE_PREF.get(s.w, 12.0)
		var f: Vector3 = tgt.global_position - p.global_position
		f.y = 0.0
		f = f.normalized()
		var strafe := Vector3(-f.z, 0, f.x) * sin(t * 1.1 + pid * 0.7)
		if not visible:
			mv = _go(m, p, mem, tgt.global_position) + strafe * 0.3
			if dist > 14.0:
				b |= 16
		elif dist > pref + 4.0:
			mv = f * 0.8 + strafe * 0.5
		elif dist < pref - 4.0:
			mv = -f * 0.6 + strafe * 0.6
		else:
			mv = strafe * 0.8
		# A weapon pickup close by: go get it (the marker is just the starter)
		if s.w == "marker" and float(s.hurt) < m._clock - 2.0:
			for pk in m._pickups:
				if pk.ent != null and is_instance_valid(pk.ent) and pk.kind != "jug" and pk.ent.global_position.distance_to(p.global_position) < 7.0:
					mv = _go(m, p, mem, pk.ent.global_position)
					break
		# Low on reserve: a jug close by
		if res < int(wd.mag):
			for pk in m._pickups:
				if pk.kind == "jug" and pk.ent != null and is_instance_valid(pk.ent) and pk.ent.global_position.distance_to(p.global_position) < 8.0:
					mv = _go(m, p, mem, pk.ent.global_position)
	mv = mv.limit_length(1.0)
	# Shooting: once they've reacted, in bursts, while in range.
	if dunking:
		pass
	elif visible and not reloading and float(mem.react) <= 0.0 and dist < float(wd.range) * 0.85 and mag > 0:
		mem.burst = float(mem.burst) + dt
		var cyc: float = fmod(float(mem.burst), 1.3)
		if s.w != "marker" or cyc < 0.6:
			b |= 2
		if dist > 9.0 and s.w != "splatter":
			b |= 4   # aim down sights
			if mem.crouchy and mv.length() < 0.9:
				b |= 256
				mv *= 0.3
	elif not visible:
		mem.burst = 0.0
	# Reload: dry, or nobody around and not full
	if not reloading and res > 0 and (mag == 0 or (not visible and mag < int(wd.mag) * 0.6)):
		b |= 128 if (int(mem.pre_b) & 128) == 0 else 0
	# Unstick: walking into something
	var moved: float = p.global_position.distance_to(mem.last_pos)
	mem.last_pos = p.global_position
	if mv.length() > 0.5 and moved < 0.6 * dt:
		mem.stuck = float(mem.stuck) + dt
	else:
		mem.stuck = maxf(0.0, float(mem.stuck) - dt)
	if float(mem.stuck) > 0.8:
		mem.stuck = 0.0
		mem.path = []
		mem.nav_until = m._clock + 2.5
		m.lab_m["_unsticks"] = int(m.lab_m.get("_unsticks", 0)) + 1
		mem.unstick = 0.7
		mem.unstick_dir = Vector3(-mv.z, 0, mv.x) * (1.0 if randf() < 0.5 else -1.0)
	if float(mem.unstick) > 0.0:
		mem.unstick = float(mem.unstick) - dt
		mv = (mem.unstick_dir as Vector3) * 0.9 + mv * 0.3
		b |= 1 if float(mem.unstick) > 0.6 else 0
	# Now and then: a slide into cover (sprint, then crouch)
	if (b & 16) and want_cover and fmod(t + pid, 4.0) < 0.05:
		b |= 256
	mem.pre_b = b
	return {"m": Vector2(mv.x, mv.z), "a": a.normalized(), "b": b}


# ------------------------------------------------------------------ getting around (map.nav)

const NAV_LINK := 24.0     # waypoints further apart than this are never linked
const NAV_REPATH := 1.2    # seconds between path updates per bot


## Which way to walk to reach `goal`: straight if the way is clear, else toward the next waypoint.
static func _go(m, p, mem: Dictionary, goal: Vector3) -> Vector3:
	var nav: Array = m.map.nav
	var from: Vector3 = p.global_position + Vector3.DOWN * 0.85   # feet
	var forced: bool = m._clock < float(mem.get("nav_until", -1.0))   # just got stuck going straight
	if nav.is_empty() or (not forced and absf(goal.y - from.y) < 1.4 and _walkable(m, from, goal)):
		mem.path = []
		return _toward(p, goal)
	var path: Array = mem.get("path", [])
	if path.is_empty() or m._clock - float(mem.get("path_t", -9.0)) > NAV_REPATH or (mem.get("path_goal", Vector3.INF) as Vector3).distance_to(goal) > 3.0:
		path = _path(m, from, goal)
		mem.path = path
		mem.path_t = m._clock
		mem.path_goal = goal
	while not path.is_empty():
		var w: Vector3 = nav[path[0]]
		var dxz := Vector2(w.x - from.x, w.z - from.z).length()
		if dxz < 0.9 and absf(w.y - from.y) < 1.2:
			path.pop_front()
			continue
		if path.size() > 1 and dxz < 3.0 and _walkable(m, from, nav[path[1]]):
			path.pop_front()   # the next one is in sight already: cut the corner
			continue
		break
	if path.is_empty():
		return _toward(p, goal)
	var tw: Vector3 = nav[path[0]] - p.global_position
	tw.y = 0.0
	return tw.normalized() if tw.length() > 0.05 else Vector3.ZERO


## Can a body walk from a to b (feet points) in a straight line? Knee, chest and head rays (the head one
## catches the low end under stairs and ramps), and one each side.
static func _walkable(m, a: Vector3, b: Vector3) -> bool:
	var space: PhysicsDirectSpaceState3D = m.get_world_3d().direct_space_state
	var d := b - a
	d.y = 0.0
	if d.length() < 0.2:
		return true
	var side := Vector3(-d.z, 0, d.x).normalized() * 0.3
	var ex: Array = m._player_rids()
	for o in [[Vector3.UP * 0.45, Vector3.ZERO], [Vector3.UP * 1.3, Vector3.ZERO], [Vector3.UP * 1.75, Vector3.ZERO], [Vector3.UP * 0.6, side], [Vector3.UP * 0.6, -side]]:
		var rq := PhysicsRayQueryParameters3D.create(a + o[0] + o[1], b + o[0] + o[1])
		rq.exclude = ex
		rq.collision_mask = 1 | 2
		var hit: Dictionary = space.intersect_ray(rq)
		if not hit.is_empty() and not (hit["collider"] is RigidBody3D and not hit["collider"].freeze and hit["collider"].mass < 40.0):
			return false
	return true


## Waypoint links (once per map): pairs that can walk to each other; slopes up to stairs steepness.
static func _links(m) -> Array:
	var map = m.map
	if map.nav_links.size() == map.nav.size():
		return map.nav_links
	var nav: Array = map.nav
	var links: Array = []
	for i in nav.size():
		links.append([])
	for i in nav.size():
		for j in range(i + 1, nav.size()):
			var a: Vector3 = nav[i]
			var b: Vector3 = nav[j]
			var flat := Vector2(b.x - a.x, b.z - a.z).length()
			if flat > NAV_LINK or absf(b.y - a.y) > maxf(0.6, flat * 0.62):
				continue
			if _walkable(m, a, b):
				var c := a.distance_to(b)
				links[i].append([j, c])
				links[j].append([i, c])
	map.nav_links = links
	return links


## Shortest waypoint path (indices) from feet point `from` to `goal`, or [] when there is none.
static func _path(m, from: Vector3, goal: Vector3) -> Array:
	var nav: Array = m.map.nav
	var links := _links(m)
	var n := nav.size()
	var dist: Array = []
	var prev: Array = []
	dist.resize(n)
	prev.resize(n)
	dist.fill(1e9)
	prev.fill(-1)
	for i in _near(m, from):
		dist[i] = (nav[i] as Vector3).distance_to(from)
	var ends := {}
	for i in _near(m, goal):
		ends[i] = (nav[i] as Vector3).distance_to(goal)
	if ends.is_empty():
		return []
	var done: Array = []
	done.resize(n)
	done.fill(false)
	var best := -1
	var best_c := 1e9
	while true:
		var u := -1
		var ud := 1e9
		for i in n:
			if not done[i] and dist[i] < ud:
				ud = dist[i]
				u = i
		if u < 0 or ud >= best_c:
			break
		done[u] = true
		if ends.has(u) and ud + float(ends[u]) < best_c:
			best_c = ud + float(ends[u])
			best = u
		for e in links[u]:
			var v: int = e[0]
			if ud + float(e[1]) < dist[v]:
				dist[v] = ud + float(e[1])
				prev[v] = u
	if best < 0:
		return []
	var out: Array = []
	var c := best
	while c >= 0:
		out.push_front(c)
		c = prev[c]
	return out


## Waypoints a body at `pos` can walk to directly (the nearest few).
static func _near(m, pos: Vector3) -> Array:
	var nav: Array = m.map.nav
	var order: Array = []
	for i in nav.size():
		var w: Vector3 = nav[i]
		if absf(w.y - pos.y) < 1.4:
			order.append([Vector2(w.x - pos.x, w.z - pos.z).length(), i])
	order.sort_custom(func(a, b): return a[0] < b[0])
	var out: Array = []
	for o in order:
		if o[0] > NAV_LINK or out.size() >= 4:
			break
		if _walkable(m, pos, nav[o[1]]):
			out.append(o[1])
	return out


static func _los(m, from: Vector3, to: Vector3) -> bool:
	var rq := PhysicsRayQueryParameters3D.create(from, to)
	rq.exclude = m._player_rids()
	rq.collision_mask = 1
	var hit: Dictionary = m.get_world_3d().direct_space_state.intersect_ray(rq)
	return hit.is_empty() or (hit["collider"] is RigidBody3D and not hit["collider"].freeze and hit["collider"].mass < 25.0)


static func _toward(p, pos: Vector3) -> Vector3:
	var d: Vector3 = pos - p.global_position
	d.y = 0.0
	return d.normalized() if d.length() > 0.3 else Vector3.ZERO


## Tell the world buttons what this bot aims at (on the server directly; a --bot client sends it like a
## player's screen does).
static func _hover(m, pid: int, mem: Dictionary, key: String) -> void:
	if str(mem.get("hover", "")) == key:
		return
	mem.hover = key
	if m.game.is_server:
		m.buttons.aim_at(pid, key)
	else:
		m.buttons.rpc_id(1, "s_hover", key)


## The base paint bucket (where a bot stands to dunk) or the nearest paint jug.
static func _nearest_refill(m, p) -> Vector3:
	var best: Vector3 = m.map.bases[p.team]
	if p.team >= 0 and p.team < m.map.buckets.size():
		var bk: Vector3 = m.map.buckets[p.team]
		var to: Vector3 = (m.map.bases[p.team] - bk)
		to.y = 0.0
		best = bk + (to.normalized() if to.length() > 0.1 else Vector3.RIGHT) * 1.1
	var bd: float = best.distance_to(p.global_position)
	for pk in m._pickups:
		if pk.kind == "jug" and pk.ent != null and is_instance_valid(pk.ent):
			var d: float = pk.ent.global_position.distance_to(p.global_position)
			if d < bd:
				bd = d
				best = pk.ent.global_position
	return best


## The nearest spot with cover between it and the enemy (map.cover: [spot, what you hide behind]).
static func _cover_spot(m, p, enemy) -> Vector3:
	var best := Vector3.INF
	var bd := 14.0
	var ep: Vector3 = enemy.global_position if enemy != null and is_instance_valid(enemy) else m.map.bases[1 - p.team]
	for c in m.map.cover:
		var spot: Vector3 = c[0]
		var obst: Vector3 = c[1]
		var to_obst := Vector2(obst.x - spot.x, obst.z - spot.z).normalized()
		var to_enemy := Vector2(ep.x - spot.x, ep.z - spot.z).normalized()
		if to_obst.dot(to_enemy) < 0.4 or absf(spot.y - (p.global_position.y - 0.85)) > 1.5:
			continue   # not between us and them, or on another floor (too slow to get to mid-fight)
		var d: float = spot.distance_to(p.global_position)
		if d < bd:
			bd = d
			best = spot
	return best


## Out: walk to a balloon on the deck, pick it up, lob it at the nearest enemy.
static func _heckle(m, p, mem: Dictionary) -> Dictionary:
	var best = null
	var bd := 1e9
	for q in m.players():
		if q.team != p.team and not m.out.get(q.peer_id, false):
			var d: float = q.global_position.distance_to(p.global_position)
			if d < bd:
				bd = d
				best = q
	var mv := Vector2.ZERO
	var a := Vector3(0, -0.37, -1)
	var b := 0
	if p.grab_target != null and is_instance_valid(p.grab_target):
		if best != null and fmod(float(mem.t) + p.peer_id * 0.5, 1.5) < 0.1:
			var tb: Vector3 = best.global_position - p.global_position
			a = (Vector3(tb.x, 0, tb.z).normalized() + Vector3.UP * 0.2).normalized()
			b = 2 | 4
		else:
			b = 2
	else:
		var nb = null
		var nd := 1e9
		for bl in m._balloons:
			if not is_instance_valid(bl):
				continue
			var dd: float = bl.global_position.distance_to(p.global_position)
			if dd < nd:
				nd = dd
				nb = bl
		if nb != null:
			var tb: Vector3 = nb.global_position - p.global_position
			mv = Vector2(tb.x, tb.z).normalized() * (1.0 if nd > 0.9 else 0.2)
			a = Vector3(tb.x, -0.5, tb.z).normalized()
			b = 2 if nd < 1.6 else 0
	return {"m": mv, "a": a, "b": b}
