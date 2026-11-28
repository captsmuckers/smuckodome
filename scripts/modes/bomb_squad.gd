extends "res://scripts/modes/mode.gd"
## Co-op. A backyard birthday party, and bombs keep falling out of the sky.
## Throw them in the pool before they blow up the guests and the house.
## A bomb burns your hands after 2 s, so long trips need a pass chain.

const HALF := 9.0
const POOL_LO := Vector3(-3.0, -2.0, -1.5)
const POOL_HI := Vector3(3.0, -0.35, 2.5)
const HOUSE_Z := -HALF
const HOLD_LIMIT := 2.0
const GUESTS := ["Uncle Rick", "Aunt Deb", "The Clown", "Birthday Kid", "Neighbor Gary"]
const GUEST_LOOKS := ["character-male-f", "character-female-e", "character-male-c", "character-female-a", "character-male-a"]
const GUEST_COLORS := [Color(0.3, 0.5, 0.3), Color(0.8, 0.3, 0.6), Color(1, 1, 1), Color(0.3, 0.7, 1), Color(0.6, 0.5, 0.3)]

var bombs := {}        # entity id -> fuse seconds left
var mega := {}         # entity id -> true for mega bombs
var guests: Array = [] # entity ids
var guest_home := {}   # entity id -> Vector3
var _hold := {}        # peer -> seconds holding a bomb
var _bomb_wait := 2.0
var _t := 0.0
var dunks := {}        # peer -> bombs dunked
var launched_by := {} # peer -> guests launched
var house_damage := 0
var guests_launched := 0
var defused := 0
var exploded := 0
var _mega_done := false


func _init() -> void:
	cam_dist = 9.0
	cam_pitch = -30.0
	title = "BOMB SQUAD"
	blurb = "Throw the bombs in the POOL before they blow up the party.\nHot hands: pass it on!"
	kill_y = -6.0
	time_left = 120.0
	cam_fixed = true
	cam_focus = Vector3(0, 0, 0.5)
	cam_offset = Vector3(0, 16, 12)


func spawn_point(_pid: int, idx: int) -> Vector3:
	var a := idx * TAU / 8.0
	return Vector3(cos(a) * 6.0, 1.3, sin(a) * 6.0 + 0.5)


func build_static() -> void:
	var deck := Color(0.62, 0.45, 0.3)
	# Deck with a hole for the pool
	Build.box(self, Vector3(HALF * 2, 0.4, HALF + POOL_LO.z), Vector3(0, -0.2, (-HALF + POOL_LO.z) * 0.5), deck)
	Build.box(self, Vector3(HALF * 2, 0.4, HALF - POOL_HI.z), Vector3(0, -0.2, (HALF + POOL_HI.z) * 0.5), deck)
	var pw := POOL_HI.z - POOL_LO.z
	var pc := (POOL_HI.z + POOL_LO.z) * 0.5
	Build.box(self, Vector3(HALF + POOL_LO.x, 0.4, pw), Vector3((-HALF + POOL_LO.x) * 0.5, -0.2, pc), deck)
	Build.box(self, Vector3(HALF - POOL_HI.x, 0.4, pw), Vector3((HALF + POOL_HI.x) * 0.5, -0.2, pc), deck)
	Build.box(self, Vector3(POOL_HI.x - POOL_LO.x, 0.2, pw), Vector3(0, -2.1, pc), Color(0.3, 0.6, 0.9))
	Build.box(self, Vector3(POOL_HI.x - POOL_LO.x, 0.02, pw), Vector3(0, -0.6, pc), Color(0.35, 0.7, 1.0, 0.55), Vector3.ZERO, false)
	Build.label(self, "POOL\n(bombs go here)", Vector3(0, -0.5, pc), 48, Color(0.8, 0.95, 1.0), false).rotation_degrees.x = -90
	# The house everyone is partying behind
	Build.box(self, Vector3(HALF * 2, 5, 1), Vector3(0, 2.5, HOUSE_Z - 0.5), WALL)
	Build.box(self, Vector3(HALF * 2 + 1, 0.5, 2.5), Vector3(0, 5.2, HOUSE_Z - 0.3), Color(0.55, 0.2, 0.2))
	for x in [-5.0, 0.0, 5.0]:
		Build.box(self, Vector3(1.8, 1.4, 0.05), Vector3(x, 2.6, HOUSE_Z + 0.03), Color(0.6, 0.8, 1.0), Vector3.ZERO, false)
	Build.label(self, "HAPPY BIRTHDAY", Vector3(0, 4.3, HOUSE_Z + 0.1), 72, Color(1, 0.5, 0.8), false)
	# Fence on the sides only; the front edge drops to the lawn below
	Build.fence_wall(self, Vector3(0.2, 1.0, HALF * 2), Vector3(-HALF, 0.5, 0))
	Build.fence_wall(self, Vector3(0.2, 1.0, HALF * 2), Vector3(HALF, 0.5, 0))
	Build.box(self, Vector3(40, 0.2, 30), Vector3(0, -3.0, 20), GRASS)
	# Party stuff
	Build.box(self, Vector3(2.5, 0.8, 1.0), Vector3(-5.5, 0.4, -6.5), Color(0.95, 0.95, 0.95))
	Build.model(self, "food/cake-birthday", Vector3(-5.5, 0.8, -6.5), Vector3(0, 0.55, 0))
	Build.model(self, "food/burger", Vector3(-4.6, 0.8, -6.4), Vector3(0, 0.22, 0))
	Build.model(self, "food/soda-can", Vector3(-6.5, 0.8, -6.3), Vector3(0, 0.22, 0))
	for k in 4:
		Build.model(self, "holiday/" + ["present-a-cube", "present-b-round", "present-a-rectangle", "present-a-cube"][k],
			Vector3(-7.5 + k * 0.7, 0, -7.4 + (k % 2) * 0.4), Vector3(0, 0.45 + (k % 2) * 0.2, 0), k * 37.0)
	Build.cyl(self, 0.5, 0.9, Vector3(6, 0.45, -6.5), BLACK)
	# Kenney neighbourhood around the play area (visual only)
	Build.surround(self, Vector3(0, -3.0, (35.0 - HALF) * 0.5), Vector2(HALF + 6.0, (35.0 + HALF) * 0.5), 12, "swe")

func server_start() -> void:
	for i in GUESTS.size():
		var home := Vector3(-6 + i * 3.0, 0.9, -5.5 if i % 2 == 0 else 5.5)
		var g = game.spawn("prop", home, {"parts": [
			{"shape": "cyl", "radius": 0.3, "height": 1.1, "color": GUEST_COLORS[i]},
			{"shape": "sphere", "radius": 0.25, "offset": Vector3(0, 0.75, 0), "color": Color(1.0, 0.82, 0.7)},
			{"shape": "cyl", "radius": 0.12, "height": 0.35, "offset": Vector3(0, 1.1, 0), "color": Color(1, 0.3, 0.6), "nocol": true},
		], "mass": 50.0, "fragility": 0.0, "ai": "wander", "home": home, "name": "", "label_h": 1.6,
			"status": [GUESTS[i]], "friction": 0.9, "model": "characters/" + GUEST_LOOKS[i], "model_uniform": true, "model_yaw": 180.0})
		guests.append(g.eid)
		guest_home[g.eid] = home
	for i in 3:
		game.spawn("prop", Vector3(randf_range(-6, 6), 0.5, randf_range(3, 7)), {
			"shape": "sphere", "radius": 0.4, "mass": 1.0, "bounce": 0.8, "fragility": 0.0,
			"color": [Color(1, 0.3, 0.3), Color(0.3, 0.6, 1), Color(1, 0.9, 0.2)][i]})


func server_tick(dt: float) -> void:
	super.server_tick(dt)
	_t += dt
	var np := maxi(1, players().size())
	var interval := lerpf(6.0, 2.5, clampf(_t / 100.0, 0.0, 1.0))
	var cap := 1 + np / 2 + int(_t / 40.0)
	_bomb_wait -= dt
	if _bomb_wait <= 0.0 and bombs.size() < cap:
		_bomb_wait = interval
		_spawn_bomb(false)
	if not _mega_done and _t > 75.0:
		_mega_done = true
		_spawn_bomb(true)
	for id in bombs.keys():
		var b = game.entities.get(id)
		if b == null or not is_instance_valid(b):
			bombs.erase(id)
			continue
		if in_box(b.global_position, POOL_LO, POOL_HI):
			_defuse(b)
			continue
		bombs[id] -= dt
		b.state = 1 if bombs[id] < 3.0 else 0
		if bombs[id] <= 0.0:
			_explode(b)
	# Hot hands (the mega bomb is too heavy to get hot: it needs carrying, not passing)
	for p in players():
		var t = p.grab_target
		if t != null and is_instance_valid(t) and bombs.has(t.eid) and not mega.has(t.eid):
			_hold[p.peer_id] = _hold.get(p.peer_id, 0.0) + dt
			if _hold[p.peer_id] > HOLD_LIMIT:
				p.knock(0.6)
				p.grab_lock = true
				game.announce("%s: OW, HOT. PASS IT!" % p.pname)
				_hold[p.peer_id] = 0.0
		else:
			_hold[p.peer_id] = 0.0
		if in_box(p.global_position, POOL_LO, POOL_HI + Vector3(0, 0.1, 0)):
			game.fx("splash", Vector3(p.global_position.x, -0.6, p.global_position.z), 1.0)
			game.announce("%s went for a swim" % p.pname)
			respawn(p, spawn_point(p.peer_id, randi() % 8))
	for id in guests:
		var g = game.entities.get(id)
		if g != null and is_instance_valid(g) and in_box(g.global_position, POOL_LO, POOL_HI):
			game.fx("splash", Vector3(g.global_position.x, -0.6, g.global_position.z), 1.2)
			reset_prop(g, guest_home[id])


func _spawn_bomb(is_mega: bool) -> void:
	var r := 0.55 if is_mega else 0.32
	var b = game.spawn("prop", Vector3(randf_range(-7, 7), 9.0, randf_range(-6, 7)), {"parts": [
		{"shape": "sphere", "radius": r, "color": Color(0.5, 0.05, 0.05) if is_mega else Color(0.1, 0.1, 0.12)},
		{"shape": "cyl", "radius": 0.05, "height": 0.25, "offset": Vector3(0, r + 0.06, 0), "color": Color(0.8, 0.7, 0.5), "nocol": true},
	], "mass": 70.0 if is_mega else 4.0, "bounce": 0.3, "fragility": 0.0, "label_h": r + 0.5,
		"status": ["MEGA BOMB\n(carry it, together)" if is_mega else "*hiss*", "!!! BOOM SOON !!!"]})
	bombs[b.eid] = 16.0 if is_mega else randf_range(8.0, 12.0)
	if is_mega:
		mega[b.eid] = true
		game.announce("MEGA BOMB INCOMING. It's heavy. Carry it to the pool!", true)
	else:
		game.announce("BOMB INCOMING")


func _defuse(b) -> void:
	var who: int = b.get_meta("last_toucher", 0)
	if who != 0:
		dunks[who] = dunks.get(who, 0) + (3 if mega.has(b.eid) else 1)
	defused += 1
	game.fx("splash", Vector3(b.global_position.x, -0.6, b.global_position.z), 1.5)
	game.fx("steam", b.global_position + Vector3.UP * 0.5, 1.0)
	game.announce("DUNKED%s" % ((" by " + pname_of(who)) if who != 0 else ""))
	bombs.erase(b.eid)
	mega.erase(b.eid)
	game.despawn(b.eid)


func _explode(b) -> void:
	var pos: Vector3 = b.global_position
	var big := mega.has(b.eid)
	var rad := 7.0 if big else 4.5
	var who: int = b.get_meta("last_toucher", 0)
	exploded += 1
	bombs.erase(b.eid)
	mega.erase(b.eid)
	game.fx("boom", pos, 2.0 if big else 1.0)
	for p in players():
		var to: Vector3 = p.global_position - pos
		var d := to.length()
		if d > rad or p.vehicle != null:
			continue
		to.y = 0.0
		var dir := to.normalized() if to.length() > 0.05 else Vector3(randf_range(-1, 1), 0, randf_range(-1, 1)).normalized()
		var power := lerpf(15.0, 5.0, d / rad)
		p.apply_central_impulse((dir * power + Vector3.UP * power * 0.6) * p.mass)
		p.knock(1.8)
	var hit_guests := 0
	for n in game.entities.values():
		if not is_instance_valid(n) or not (n is RigidBody3D) or n.has_meta("is_player") or n == b or n.freeze:
			continue
		var to2: Vector3 = n.global_position - pos
		if to2.length() < rad:
			n.apply_central_impulse((to2.normalized() * 9.0 + Vector3.UP * 6.0) * n.mass)
			if guests.has(n.eid):
				hit_guests += 1
	if hit_guests > 0:
		guests_launched += hit_guests
		if who != 0:
			launched_by[who] = launched_by.get(who, 0) + hit_guests
		game.announce("%d guest%s LAUNCHED" % [hit_guests, "s" if hit_guests > 1 else ""], true)
	var house_d := pos.z - HOUSE_Z
	if house_d < rad:
		var dmg := int(lerpf(1500.0, 300.0, house_d / rad)) * (3 if big else 1)
		house_damage += dmg
		game.announce("The house took $%d" % dmg)
	game.despawn(b.eid)


func on_prop_fell(prop) -> void:
	if guests.has(prop.eid):
		reset_prop(prop, guest_home[prop.eid])
		game.announce("A guest fell off the deck. They're fine.")
		return
	bombs.erase(prop.eid)
	mega.erase(prop.eid)
	super.on_prop_fell(prop)


func on_player_fell(p) -> void:
	respawn(p, spawn_point(p.peer_id, randi() % 8))


func hud() -> Dictionary:
	return {"title": title, "timer": time_left, "lines": [
		"Dunked: %d   Exploded: %d" % [defused, exploded],
		"Guests launched: %d" % guests_launched,
		"House damage: $%d" % house_damage,
	]}


func results_text() -> String:
	var score := defused * 100 - guests_launched * 150 - house_damage / 10
	var rating := "Best party ever. Nobody noticed the bombs."
	if guests_launched > 6 or house_damage > 6000:
		rating = "The party is now a crime scene."
	elif guests_launched > 2 or house_damage > 2000:
		rating = "Uncle Rick is not coming next year."
	elif guests_launched > 0 or house_damage > 0:
		rating = "A few guests got launched. They'll talk about it for years."
	var lines: Array = ["BOMB SQUAD", "", "Dunked: %d   Exploded: %d" % [defused, exploded],
		"Guests launched: %d   House damage: $%d" % [guests_launched, house_damage], "Squad score: %d" % score, rating, ""]
	if guests_launched <= 2 and house_damage <= 2000:
		note_all(everyone(), "Party saved")
	award(lines, dunks, "Pool MVP: %s (%d dunks)")
	award(lines, launched_by, "Launched the most guests: %s (%d)", "shame")
	return "\n".join(PackedStringArray(lines))
