extends "res://scripts/modes/mode.gd"
## Backyard pool deck. A lit bomb drops in; it burns your hands if you hold it too long,
## so you throw it at your friends. When it blows, everyone nearby gets launched.
## Fall off the deck (or eat the blast point-blank) = lose a life. Last one with lives wins.

const LIVES := 3
const HALF := 8.0
const LAWN := Vector3(0, 0.5, -15.0)
const HOLD_LIMIT := 2.0

var bombs := {}       # entity id -> fuse seconds left
var _bomb_wait := 1.5
var _hold := {}       # peer -> seconds holding a bomb
var _begun := false
var started_with := 0


func _init() -> void:
	title = "HOT POTATO"
	blurb = "Throw the bomb at your friends.\nGet blown off the deck = lose a life."
	kill_y = -3.0
	time_left = 150.0
	cam_fixed = true
	cam_focus = Vector3(0, 0, 1.0)
	cam_offset = Vector3(0, 15, 12)


func spawn_point(_pid: int, idx: int) -> Vector3:
	var a := idx * TAU / 8.0
	return Vector3(cos(a) * 5.0, 1.3, sin(a) * 5.0)


func build_static() -> void:
	Build.box(self, Vector3(HALF * 2, 0.4, HALF * 2), Vector3(0, -0.2, 0), Color(0.62, 0.45, 0.3))
	for i in 9:
		Build.box(self, Vector3(0.05, 0.02, HALF * 2), Vector3(-HALF + 2.0 * i, 0.01, 0), Color(0.5, 0.35, 0.22), Vector3.ZERO, false)
	Build.box(self, Vector3(60, 0.1, 50), Vector3(0, -2.4, 5), Color(0.3, 0.65, 0.95), Vector3.ZERO, false)
	# Spectator lawn
	Build.box(self, Vector3(14, 1, 5), LAWN + Vector3(0, -1.0, 0), GRASS)
	Build.label(self, "BLOWN UP", LAWN + Vector3(0, 2.2, -1.5), 64, Color(1, 0.5, 0.3))
	# Deck furniture to hide behind (static so it doesn't get launched into orbit)
	Build.cyl(self, 0.12, 2.2, Vector3(-4, 1.1, -3), Color(0.9, 0.9, 0.9))
	Build.cyl(self, 1.3, 0.1, Vector3(-4, 2.25, -3), Color(0.95, 0.3, 0.3), Vector3.ZERO, false)
	Build.box(self, Vector3(2.0, 0.7, 0.8), Vector3(3.5, 0.35, 3.5), Color(0.95, 0.95, 0.95))
	Build.box(self, Vector3(0.8, 0.9, 2.0), Vector3(-3.5, 0.45, 3.0), Color(0.3, 0.5, 0.8))
	Build.cyl(self, 0.6, 0.9, Vector3(4.0, 0.45, -3.5), BLACK)


func server_start() -> void:
	for i in 4:
		game.spawn("prop", Vector3(randf_range(-6, 6), 0.5, randf_range(-6, 6)), {
			"shape": "sphere", "radius": 0.4, "mass": 1.0, "bounce": 0.8, "fragility": 0.0,
			"color": [Color(1, 0.3, 0.3), Color(0.3, 0.6, 1), Color(1, 0.9, 0.2), Color(0.4, 0.9, 0.4)][i]})


func on_player_spawned(p) -> void:
	if _begun:
		lives[p.peer_id] = 0
		_bench(p)
	else:
		lives[p.peer_id] = LIVES


func _bench(p) -> void:
	p.eliminated = true
	respawn(p, LAWN + Vector3(randf_range(-5, 5), 0.8, 0))


func _lose_life(p, why: String) -> void:
	if p.eliminated:
		return
	lives[p.peer_id] = maxi(0, lives.get(p.peer_id, 1) - 1)
	if lives[p.peer_id] <= 0:
		game.announce("%s is OUT (%s)" % [p.pname, why], true)
		_bench(p)
	else:
		game.announce("%s %s! %d left" % [p.pname, why, lives[p.peer_id]])


func on_player_fell(p) -> void:
	if p.eliminated:
		_bench(p)
		return
	game.fx("splash", Vector3(p.global_position.x, -2.3, p.global_position.z), 1.0)
	_lose_life(p, "went for a swim")
	if not p.eliminated:
		respawn(p, spawn_point(p.peer_id, randi() % 8))


func server_tick(dt: float) -> void:
	super.server_tick(dt)
	if not _begun:
		if lives.is_empty():
			return
		_begun = true
		started_with = lives.size()
	# Keep one bomb live per four players.
	var want := 1 + (alive_count() - 1) / 4
	if bombs.size() < want:
		_bomb_wait -= dt
		if _bomb_wait <= 0.0:
			_bomb_wait = 2.0
			_spawn_bomb()
	for id in bombs.keys():
		var b = game.entities.get(id)
		if b == null or not is_instance_valid(b):
			bombs.erase(id)
			continue
		bombs[id] -= dt
		b.state = 1 if bombs[id] < 3.0 else 0
		if bombs[id] <= 0.0:
			_explode(b)
			bombs.erase(id)
	# Hot hands: holding a bomb too long burns.
	for p in players():
		var holding := false
		if p.grab_target != null and is_instance_valid(p.grab_target) and bombs.has(p.grab_target.eid):
			holding = true
		if holding:
			_hold[p.peer_id] = _hold.get(p.peer_id, 0.0) + dt
			if _hold[p.peer_id] > HOLD_LIMIT:
				p.knock(0.6)
				p.grab_lock = true
				game.announce("%s: OW, HOT" % p.pname)
				_hold[p.peer_id] = 0.0
		else:
			_hold[p.peer_id] = 0.0


func _spawn_bomb() -> void:
	var b = game.spawn("prop", Vector3(randf_range(-3, 3), 7.0, randf_range(-3, 3)), {"parts": [
		{"shape": "sphere", "radius": 0.32, "color": Color(0.1, 0.1, 0.12)},
		{"shape": "cyl", "radius": 0.05, "height": 0.25, "offset": Vector3(0, 0.38, 0), "color": Color(0.8, 0.7, 0.5), "nocol": true},
	], "mass": 4.0, "bounce": 0.35, "fragility": 0.0, "label_h": 0.6, "status": ["*hiss*", "!!! BOOM SOON !!!"]})
	bombs[b.eid] = randf_range(7.0, 12.0)
	game.announce("BOMB INCOMING")


func _explode(b) -> void:
	var pos: Vector3 = b.global_position
	game.fx("boom", pos, 1.0)
	for p in players():
		if p.eliminated:
			continue
		var to: Vector3 = p.global_position - pos
		var d := to.length()
		if d > 4.5:
			continue
		to.y = 0.0
		var dir := to.normalized() if to.length() > 0.05 else Vector3(randf_range(-1, 1), 0, randf_range(-1, 1)).normalized()
		var power := lerpf(15.0, 5.0, d / 4.5)
		p.apply_central_impulse((dir * power + Vector3.UP * power * 0.5) * p.mass)
		p.knock(1.8)
		if d < 1.3:
			_lose_life(p, "ate the blast")
	for n in game.entities.values():
		if is_instance_valid(n) and n is RigidBody3D and not n.has_meta("is_player") and n != b:
			var to2: Vector3 = n.global_position - pos
			if to2.length() < 4.5:
				n.apply_central_impulse((to2.normalized() * 8.0 + Vector3.UP * 4.0) * n.mass)
	game.despawn(b.eid)


func on_prop_fell(prop) -> void:
	bombs.erase(prop.eid)
	super.on_prop_fell(prop)


func is_over() -> bool:
	if not _begun:
		return false
	if time_left == 0.0:
		return true
	if started_with >= 2:
		return alive_count() <= 1
	return alive_count() == 0


func hud() -> Dictionary:
	return {"title": title, "timer": time_left, "lines": ["Lives: " + lives_text()]}


func results_text() -> String:
	var lines: Array = ["HOT POTATO", ""]
	var standing: Array = []
	for pid in lives:
		if lives[pid] > 0 and game.players_by_peer.has(pid):
			standing.append(pname_of(pid))
	if standing.size() == 1 and started_with >= 2:
		lines.append("WINNER: %s" % standing[0])
		lines.append("")
	lines.append("Lives left:")
	lines.append_array(ranking(lives))
	return "\n".join(PackedStringArray(lines))
