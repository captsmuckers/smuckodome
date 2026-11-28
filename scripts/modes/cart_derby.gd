extends "res://scripts/modes/mode.gd"
## Shopping cart demolition derby on a parking garage roof.
## Steer toward where you point. Jump = boost, Slap = ram lunge, Use = hop out / hop in.
## Hard crashes throw you out of your cart. Fall off the roof = lose a life.
## The one free-for-all brawl. Spare rides alternate carts and heavy mowers (Mower Sumo).
## Wrecked players heckle from the balcony with pies.

const LIVES := 3
const HALF := 13.0
const BALCONY := Vector3(0, 3.0, -19.0)

var _begun := false
var started_with := 0
var _spare_t := 0.0
var _spares := 0
var _pie_t := 0.0


func _init() -> void:
	cam_dist = 8.0
	cam_pitch = -18.0
	title = "CART DERBY"
	blurb = "Ram everyone off the roof.\nJump = boost   Slap = ram   Q / Y = hop out or in"
	kill_y = -5.0
	time_left = 150.0
	cam_offset = Vector3(0, 15, 12)


func spawn_point(_pid: int, idx: int) -> Vector3:
	var a := idx * TAU / 8.0 + 0.3
	return Vector3(cos(a) * 9.0, 1.0, sin(a) * 9.0)


func build_static() -> void:
	var concrete := Color(0.55, 0.55, 0.57)
	Build.box(self, Vector3(HALF * 2, 1, HALF * 2), Vector3(0, -0.5, 0), concrete)
	for i in 12:
		Build.box(self, Vector3(0.12, 0.02, 4.5), Vector3(-11 + i * 2.0, 0.01, -9), WHITE, Vector3.ZERO, false)
		Build.box(self, Vector3(0.12, 0.02, 4.5), Vector3(-11 + i * 2.0, 0.01, 9), WHITE, Vector3.ZERO, false)
	# Low curbs on two sides only, so there's always somewhere to fall.
	Build.box(self, Vector3(HALF * 2, 0.3, 0.3), Vector3(0, 0.15, -HALF), Color(0.9, 0.8, 0.2))
	Build.box(self, Vector3(0.3, 0.3, HALF * 2), Vector3(-HALF, 0.15, 0), Color(0.9, 0.8, 0.2))
	for x in [-6.0, 6.0]:
		for z in [-5.0, 5.0]:
			Build.box(self, Vector3(0.9, 3.5, 0.9), Vector3(x, 1.75, z), concrete.darkened(0.15))
	Build.ramp(self, 4.0, 3.0, 0.8, Vector3(0, 0.3, 1.5), 0, Color(0.7, 0.4, 0.2))
	Build.box(self, Vector3(4.0, 0.8, 2.0), Vector3(0, 0.4, -1.0), Color(0.7, 0.4, 0.2))
	Build.ramp(self, 4.0, 3.0, 0.8, Vector3(0, 0.3, -3.5), 180, Color(0.7, 0.4, 0.2))
	# The street far below, for a sense of doom.
	Build.box(self, Vector3(120, 0.2, 120), Vector3(0, -30, 0), ASPHALT, Vector3.ZERO, false)
	# Wrecked-carts balcony
	Build.box(self, Vector3(10, 0.4, 3), BALCONY + Vector3(0, -0.2, 0), concrete)
	Build.box(self, Vector3(10, 1.0, 0.15), BALCONY + Vector3(0, 0.5, 1.45), Color(0.6, 0.6, 0.6))
	Build.label(self, "WRECKED\n(throw pies!)", BALCONY + Vector3(0, 2.6, -0.5), 56, Color(1, 0.5, 0.3))
	Build.barrier(self, Vector3(10, 6, 0.2), BALCONY + Vector3(0, 3.0, 1.6))
	Build.label(self, "LEVEL 5 - ROOF", Vector3(0, 4.5, -HALF), 72, Color(1, 0.9, 0.3))
	# Kenney neighbourhood around the play area (visual only)
	Build.surround(self, Vector3(0, -30.0, 0), Vector2(28, 28), 14)

func server_start() -> void:
	for i in 10:
		game.spawn("prop", Vector3(randf_range(-10, 10), 0.4, randf_range(-10, 10)), {
			"shape": "cyl", "radius": 0.2, "height": 0.7, "mass": 2.0, "fragility": 0.0, "color": Color(1, 0.45, 0.1), "model": "car/cone"})
	for i in 6:
		game.spawn("prop", Vector3(9.0 + (i % 2) * 0.6, 0.3 + (i / 2) * 0.55, -9.0), {
			"size": Vector3(0.5, 0.5, 0.5), "mass": 5.0, "fragility": 0.0, "color": Color(0.7, 0.55, 0.35), "model": "survival/box"})
	game.spawn("vehicle", Transform3D(Basis(Vector3.UP, 0.8), Vector3(-10, 0.7, 10)), {"kind": "cart"})
	game.spawn("vehicle", Transform3D(Basis(Vector3.UP, -0.8), Vector3(10, 0.7, 10)), {"kind": "mower"})


func _face_center(pos: Vector3) -> float:
	return atan2(pos.x, pos.z)  # yaw so local -Z points at the origin


func on_player_spawned(p) -> void:
	if _begun:
		lives[p.peer_id] = 0
		_bench(p)
		return
	lives[p.peer_id] = LIVES
	var pos: Vector3 = p.global_position
	give_vehicle(p, "cart", Vector3(pos.x, 0.7, pos.z), _face_center(pos))


func _bench(p) -> void:
	p.eliminated = true
	respawn(p, BALCONY + Vector3(randf_range(-4, 4), 0.8, 0))


func on_player_fell(p) -> void:
	if p.eliminated:
		_bench(p)
		return
	lives[p.peer_id] = maxi(0, lives.get(p.peer_id, 1) - 1)
	if lives[p.peer_id] <= 0:
		game.announce("%s is WRECKED" % p.pname, true)
		_bench(p)
		return
	game.announce("%s fell off the roof! %d left" % [p.pname, lives[p.peer_id]])
	var pos := spawn_point(p.peer_id, randi() % 8)
	respawn(p, pos)
	give_vehicle(p, "cart", Vector3(pos.x, 0.7, pos.z), _face_center(pos))


func server_tick(dt: float) -> void:
	super.server_tick(dt)
	if not _begun:
		if lives.is_empty():
			return
		_begun = true
		started_with = lives.size()
	# Keep a couple of empty carts around for people who got thrown out.
	_spare_t -= dt
	if _spare_t <= 0.0:
		_spare_t = 4.0
		var empty := 0
		for v in game.vehicles():
			if v.driver == null:
				empty += 1
		if empty < 2:
			var a := randf() * TAU
			var pos := Vector3(cos(a) * 6.0, 2.0, sin(a) * 6.0)
			_spares += 1
			game.spawn("vehicle", Transform3D(Basis(Vector3.UP, _face_center(pos)), pos), {"kind": "mower" if _spares % 2 == 0 else "cart"})
	_pie_t -= dt
	if _pie_t <= 0.0:
		_pie_t = 2.5
		if alive_count() < started_with:
			stock_pies(BALCONY + Vector3(0, 0.1, 0.4), 5, 4.0)


func is_over() -> bool:
	if not _begun:
		return false
	if time_left == 0.0:
		return true
	if started_with >= 2:
		return alive_count() <= 1
	return alive_count() == 0


func on_splat(prop, body) -> void:
	if body.has_meta("is_vehicle") and body.driver != null:
		count_pie_hit(prop, body.driver)
	else:
		count_pie_hit(prop, body)


func hud() -> Dictionary:
	return {"title": title, "timer": time_left, "lines": ["Lives: " + lives_text()]}


func results_text() -> String:
	var lines: Array = ["CART DERBY", ""]
	var standing: Array = []
	for pid in lives:
		if lives[pid] > 0 and game.players_by_peer.has(pid):
			standing.append(pname_of(pid))
	if standing.size() == 1 and started_with >= 2:
		lines.append("LAST CART ROLLING: %s" % standing[0])
		for pid in lives:
			if lives[pid] > 0 and game.players_by_peer.has(pid):
				note(pid, "Last cart rolling", "win")
		lines.append("")
	lines.append("Lives left:")
	lines.append_array(ranking(lives))
	if not pie_hits.is_empty():
		lines.append("")
	award(lines, pie_hits, "Best heckler: %s (%d pies)")
	return "\n".join(PackedStringArray(lines))
