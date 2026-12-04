extends "res://scripts/modes/mode.gd"
## Co-op. A backyard birthday party, and bombs keep falling out of the sky.
## Goal: keep the PARTY meter above zero for 2 minutes. Blasts on the deck drain it (more near
## guests and the house); dunking bombs in the pool tops it up. Lobbing from far away = SWISH bonus.
## The round escalates: new bomb types every ~20 s, guests who sabotage you, a MEGA bomb at 1:15.
##   Bombs: normal (hot hands after 2 s), STICKY (sticks to your head: bump a friend or cannonball
##   into the pool), SPLITTER (bursts into 3 minis), BALLOON (floats toward the house: jump + grab
##   to pop it), MEGA (heavy, two carriers).
##   Guests: Birthday Kid steals a bomb and runs off, Uncle Rick dance-charges whoever has a bomb,
##   the Clown throws pies, Aunt Deb hugs you in place (throw the bomb to a friend!).

const Audio = preload("res://scripts/audio.gd")
const HALF := 9.0
const POOL_LO := Vector3(-3.0, -2.0, -1.5)
const POOL_HI := Vector3(3.0, -0.35, 2.5)
const POOL_C := Vector3(0.0, -0.35, 0.5)
const HOUSE_Z := -HALF
const HOLD_LIMIT := 2.0
const ROUND := 120.0
const PARTY_MAX := 100.0
const SWISH_DIST := 6.0
const HEAD := 1.25           # sticky bombs ride this high above a player's centre
const GUESTS := ["Uncle Rick", "Aunt Deb", "The Clown", "Birthday Kid", "Neighbor Gary"]
const GUEST_LOOKS := ["character-male-f", "character-female-e", "character-male-c", "character-female-a", "character-male-a"]
const GUEST_COLORS := [Color(0.3, 0.5, 0.3), Color(0.8, 0.3, 0.6), Color(1, 1, 1), Color(0.3, 0.7, 1), Color(0.6, 0.5, 0.3)]
## Antic per guest (index matches GUESTS) and the label shown above them while they do it.
const ANTICS := ["dance", "hug", "pie", "steal", ""]
const ANTIC_TEXT := ["Uncle Rick\n~ DANCE-OFF! ~", "Aunt Deb\nCOME HERE, SWEETIE!", "The Clown\n*HONK* PIE TIME!", "Birthday Kid\nMINE! hee hee!", ""]
const KINDS := {
	"normal": {"r": 0.32, "mass": 4.0, "color": Color(0.1, 0.1, 0.12), "fuse": [8.0, 12.0], "rad": 4.5, "drain": 5.0,
		"status": ["*hiss*", "!! BOOM SOON !!"]},
	"sticky": {"r": 0.32, "mass": 4.0, "color": Color(0.25, 0.85, 0.2), "fuse": [11.0, 13.0], "rad": 4.5, "drain": 5.0,
		"status": ["STICKY BOMB\n(it sticks to you)", "!! BOOM SOON !!", "*squelch*"]},
	"split": {"r": 0.38, "mass": 5.0, "color": Color(1.0, 0.5, 0.1), "fuse": [7.0, 9.0], "rad": 0.0, "drain": 0.0,
		"status": ["SPLITTER\n(dunk it whole!)", "!! ABOUT TO SPLIT !!"]},
	"mini": {"r": 0.2, "mass": 2.0, "color": Color(0.9, 0.3, 0.05), "fuse": [4.5, 6.0], "rad": 3.0, "drain": 3.0,
		"status": ["mini!", "!! mini !!"]},
	"balloon": {"r": 0.3, "mass": 3.0, "color": Color(0.1, 0.1, 0.12), "fuse": [15.0, 17.0], "rad": 4.5, "drain": 5.0,
		"status": ["BALLOON BOMB\n(jump + grab to pop it)", "!! BOOM SOON !!"]},
	"mega": {"r": 0.55, "mass": 70.0, "color": Color(0.5, 0.05, 0.05), "fuse": [17.0, 17.0], "rad": 7.0, "drain": 10.0,
		"status": ["MEGA BOMB\n(carry it, together)", "!!! MEGA BOOM SOON !!!"]},
}
const FIRST_TIME := {
	"sticky": "NEW: STICKY BOMB!\nBump a friend or cannonball into the pool",
	"split": "NEW: SPLITTER!\nDunk it before it splits in three",
	"balloon": "NEW: BALLOON BOMB!\nJump and grab it to pop it",
	"mega": "MEGA BOMB!\nCarry it to the pool TOGETHER",
}

var party := PARTY_MAX
var bombs := {}        # eid -> {"kind", "fuse", "stuck" (peer), "held", "rel_pos", "cd", "kid"}
var guests: Array = [] # eids, index matches GUESTS
var guest_home := {}   # eid -> Vector3
var antics := {}       # guest eid -> {"kind", "phase" ("warn"/"go"/"hug"/"carry"), "t", "target", "bomb", "n"}
var _hold := {}        # peer -> seconds holding a hot bomb
var _hug := {}         # peer -> [seconds left, pin position, guest eid]
var _bomb_wait := 2.5
var _antic_wait := 0.0
var _met := {}         # guests whose antic has been introduced
var _off := {}         # peer -> seconds spent off the deck (fell onto the lawn)
var _rings := {}       # bomb eid -> landing-ring eid
var _t := 0.0
var _seen := {}        # bomb kinds already announced
var _over_t := -1.0    # party hit zero at this time
var dunks := {}        # peer -> bombs dunked
var swishes := {}      # peer -> longest lob (m)
var launched_by := {}  # peer -> guests launched
var pied := {}         # peer -> times pied by the clown
var guests_launched := 0
var house_hits := 0
var defused := 0
var exploded := 0
var antic_count := 0


func _init() -> void:
	cam_dist = 9.0
	cam_pitch = -30.0
	title = "BOMB SQUAD"
	blurb = "Keep the PARTY alive: throw the bombs in the POOL.\nThe guests are not helping."
	kill_y = -6.0
	time_left = ROUND
	cam_focus = Vector3(0, 0, 0.5)
	cam_offset = Vector3(0, 16, 12)


func spawn_point(_pid: int, idx: int) -> Vector3:
	var a := idx * TAU / 8.0
	return Vector3(cos(a) * 6.0, 1.3, sin(a) * 6.0 + 0.5)


func build_static() -> void:
	wall_in(Vector3(-20, -3, -11), Vector3(20, 0, 35), 48.0, true)   # hard walls: nobody leaves the map (playtest 2026-11-28)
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
	Build.board(self, "DUNK BOMBS HERE", Vector3(POOL_LO.x + 1.2, 0, POOL_LO.z - 0.55), 0.0, 44, Build.SIGN_INK, Color(0.75, 0.9, 1.0), 0.9)
	# Pool rim so the target reads from far away
	var rim := Color(0.92, 0.92, 0.95)
	Build.box(self, Vector3(POOL_HI.x - POOL_LO.x + 0.6, 0.06, 0.3), Vector3(0, 0.03, POOL_LO.z - 0.15), rim, Vector3.ZERO, false)
	Build.box(self, Vector3(POOL_HI.x - POOL_LO.x + 0.6, 0.06, 0.3), Vector3(0, 0.03, POOL_HI.z + 0.15), rim, Vector3.ZERO, false)
	Build.box(self, Vector3(0.3, 0.06, pw), Vector3(POOL_LO.x - 0.15, 0.03, pc), rim, Vector3.ZERO, false)
	Build.box(self, Vector3(0.3, 0.06, pw), Vector3(POOL_HI.x + 0.15, 0.03, pc), rim, Vector3.ZERO, false)
	# The house everyone is partying behind
	Build.box(self, Vector3(HALF * 2, 5, 1), Vector3(0, 2.5, HOUSE_Z - 0.5), WALL)
	Build.box(self, Vector3(HALF * 2 + 1, 0.5, 2.5), Vector3(0, 5.2, HOUSE_Z - 0.3), Color(0.55, 0.2, 0.2))
	for x in [-5.0, 0.0, 5.0]:
		Build.box(self, Vector3(1.8, 1.4, 0.05), Vector3(x, 2.6, HOUSE_Z + 0.03), Color(0.6, 0.8, 1.0), Vector3.ZERO, false)
	Build.box(self, Vector3(6.6, 1.0, 0.05), Vector3(0, 4.3, HOUSE_Z + 0.06), Color(1, 0.97, 0.9), Vector3.ZERO, false)   # banner cloth
	Build.label(self, "HAPPY BIRTHDAY", Vector3(0, 4.3, HOUSE_Z + 0.1), 72, Color(0.95, 0.3, 0.6), false).outline_size = 0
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
		var st: Array = [GUESTS[i]]
		if ANTIC_TEXT[i] != "":
			st.append(ANTIC_TEXT[i])
		var g = game.spawn("prop", home, {"parts": [
			{"shape": "cyl", "radius": 0.3, "height": 1.1, "color": GUEST_COLORS[i]},
			{"shape": "sphere", "radius": 0.25, "offset": Vector3(0, 0.75, 0), "color": Color(1.0, 0.82, 0.7)},
			{"shape": "cyl", "radius": 0.12, "height": 0.35, "offset": Vector3(0, 1.1, 0), "color": Color(1, 0.3, 0.6), "nocol": true},
		], "mass": 50.0, "fragility": 0.0, "ai": "wander", "home": home, "name": "", "label_h": 1.6,
			"status": st, "friction": 0.9, "model": "characters/" + GUEST_LOOKS[i], "model_uniform": true, "model_yaw": 180.0})
		guests.append(g.eid)
		guest_home[g.eid] = home
	for i in (0 if Net.lab in ["bombs", "bombs_guests"] else 3):   # beach balls (not in scripted tests)
		game.spawn("prop", Vector3(randf_range(-6, 6), 0.5, randf_range(3, 7)), {
			"shape": "sphere", "radius": 0.4, "mass": 1.0, "bounce": 0.8, "fragility": 0.0,
			"color": [Color(1, 0.3, 0.3), Color(0.3, 0.6, 1), Color(1, 0.9, 0.2)][i]})


func is_over() -> bool:
	return time_left == 0.0 or (_over_t >= 0.0 and _t - _over_t > 1.5)


# ------------------------------------------------------------------ main loop

func server_tick(dt: float) -> void:
	if _over_t >= 0.0:
		_t += dt
		if Net.lab == "bombs_crowd" or Net.lab == "bombs_solo":
			_lab(dt)
		return
	super.server_tick(dt)
	_t += dt
	if Net.lab.begins_with("bombs"):
		_lab(dt)
	_spawner(dt)
	_tick_bombs(dt)
	_tick_players(dt)
	_tick_guests(dt)


func _spawner(dt: float) -> void:
	if Net.lab != "" and Net.lab != "bombs_crowd" and Net.lab != "bombs_solo":
		return
	var np := maxi(1, players().size())
	var interval := lerpf(5.5, 2.2, clampf(_t / 100.0, 0.0, 1.0))
	var cap := 1 + np / 2 + int(_t / 35.0)
	_bomb_wait -= dt
	if _bomb_wait <= 0.0 and _live_bombs() < cap:
		_bomb_wait = interval
		_spawn_bomb(_pick_kind())
	if not _seen.has("mega") and _t > 85.0:
		_spawn_bomb("mega")
	if absf(_t - 95.0) < dt * 0.5 + 0.001:
		game.announce("FINAL STRETCH: BOMB SHOWER!", true)


func _pick_kind() -> String:
	var r := randf()
	# Playtest: too much arrived too fast. Only normal bombs for the first 30 s, then one new thing
	# at a time, each with a big callout (FIRST_TIME).
	if _t > 65.0 and r < 0.18:
		return "balloon"
	if _t > 50.0 and r < 0.4:
		return "split"
	if _t > 30.0 and r < 0.62:
		return "sticky"
	return "normal"


func _live_bombs() -> int:
	var n := 0
	for id in bombs:
		if bombs[id].kind != "mini":
			n += 1
	return n


func _tick_bombs(dt: float) -> void:
	for id in _rings.keys():
		var bb = game.entities.get(id)
		if bb == null or not is_instance_valid(bb) or bb.global_position.y < 0.9 or int(bb.get_meta("grabbers", 0)) > 0:
			var r = game.entities.get(_rings[id])
			if r != null and is_instance_valid(r):
				game.despawn(r.eid)
			_rings.erase(id)
	for id in bombs.keys():
		var b = game.entities.get(id)
		if b == null or not is_instance_valid(b):
			bombs.erase(id)
			continue
		var s: Dictionary = bombs[id]
		var held := int(b.get_meta("grabbers", 0)) > 0
		if s.held and not held and s.stuck == 0:
			s.rel_pos = b.global_position   # thrown / dropped from here (for SWISH distance)
		s.held = held
		if held:
			s.rel_pos = null
		s.cd = maxf(0.0, s.cd - dt)
		if s.kind == "balloon":
			if held:
				_pop_balloon(b)
				continue
			_float_balloon(b)
		if s.kind == "sticky":
			_tick_sticky(b, s)
		if in_box(b.global_position, POOL_LO, POOL_HI):
			_defuse(b)
			continue
		s.fuse -= dt
		b.state = 1 if s.fuse < 3.0 else (2 if s.stuck != 0 else 0)
		if s.fuse <= 0.0:
			if s.kind == "split":
				_split(b)
			else:
				_explode(b)


func _tick_players(dt: float) -> void:
	for p in players():
		# Hot hands (sticky bombs never stay in your hands, the mega bomb is too heavy to get hot)
		var t = p.grab_target
		if t != null and is_instance_valid(t) and bombs.has(t.eid) and bombs[t.eid].kind != "mega":
			_hold[p.peer_id] = _hold.get(p.peer_id, 0.0) + dt
			if _hold[p.peer_id] > HOLD_LIMIT:
				p.knock(0.6)
				p.grab_lock = true
				game.announce("%s: OW, HOT. THROW IT!" % p.pname)
				_hold[p.peer_id] = 0.0
		else:
			_hold[p.peer_id] = 0.0
		# Aunt Deb's hug pins you in place
		if _hug.has(p.peer_id):
			var h: Array = _hug[p.peer_id]
			h[0] -= dt
			var pin: Vector3 = h[1]
			p.global_position = Vector3(pin.x, p.global_position.y, pin.z)
			p.linear_velocity = Vector3(0, minf(p.linear_velocity.y, 0.0), 0)
			if h[0] <= 0.0:
				_hug.erase(p.peer_id)
		# Knocked off the front edge onto the lawn below: back on the deck after a moment.
		var gp: Vector3 = p.global_position
		if (gp.y < -1.2 or absf(gp.x) > HALF + 1.0 or gp.z > HALF + 1.0) and not in_box(gp, POOL_LO - Vector3(0.2, 1, 0.2), POOL_HI + Vector3(0.2, 0.1, 0.2)):
			_off[p.peer_id] = _off.get(p.peer_id, 0.0) + dt
			if _off[p.peer_id] > 1.0:
				_off.erase(p.peer_id)
				_hug.erase(p.peer_id)
				respawn(p, spawn_point(p.peer_id, randi() % 8))
				game.announce("%s climbed back up" % p.pname)
				continue
		else:
			_off.erase(p.peer_id)
		if in_box(p.global_position, POOL_LO, POOL_HI + Vector3(0, 0.1, 0)):
			var sb = _sticky_on(p.peer_id)
			game.fx("splash", Vector3(p.global_position.x, -0.6, p.global_position.z), 1.0)
			if sb != null:
				game.announce("CANNONBALL! %s dunked it" % p.pname, true)
				_defuse(sb, p.peer_id)
			else:
				game.announce("%s went for a swim" % p.pname)
			_hug.erase(p.peer_id)
			respawn(p, spawn_point(p.peer_id, randi() % 8))


# ------------------------------------------------------------------ bombs

func _spawn_bomb(kind: String, at = null, vel = null, fuse := -1.0):
	var k: Dictionary = KINDS[kind]
	var r: float = k.r
	var pos: Vector3
	if at != null:
		pos = at
	else:
		for i in 10:
			pos = Vector3(randf_range(-7, 7), 9.0, randf_range(-6, 7))
			if kind == "balloon":
				pos = Vector3(randf_range(-6, 6), 7.0, randf_range(4, 7))
			if not in_box(Vector3(pos.x, -1, pos.z), POOL_LO - Vector3(1, 0, 1), POOL_HI + Vector3(1, 0, 1)):
				break
	var parts: Array = [
		{"shape": "sphere", "radius": r, "color": k.color},
		{"shape": "cyl", "radius": 0.05, "height": 0.25, "offset": Vector3(0, r + 0.06, 0), "color": Color(0.8, 0.7, 0.5), "nocol": true},
	]
	var lh := r + 0.5
	if kind == "balloon":
		parts.append({"shape": "cyl", "radius": 0.015, "height": 0.7, "offset": Vector3(0, r + 0.4, 0), "color": WHITE, "nocol": true})
		parts.append({"shape": "sphere", "radius": 0.45, "offset": Vector3(0, r + 1.15, 0), "color": Color(1, 0.2, 0.3), "nocol": true})
		lh = r + 1.9
	if kind == "sticky":
		for j in 4:
			var a := j * TAU / 4.0
			parts.append({"shape": "sphere", "radius": 0.1, "offset": Vector3(cos(a) * r, -0.05, sin(a) * r), "color": Color(0.5, 1.0, 0.3), "nocol": true})
	var d := {"parts": parts, "mass": k.mass, "bounce": 0.3, "fragility": 0.0, "label_h": lh, "status": k.status, "bomb": kind}
	if kind == "balloon":
		d["gravity"] = 0.0
		d["damp"] = 0.6
	if vel != null:
		d["vel"] = vel
	var b = game.spawn("prop", pos, d)
	if at == null and kind != "balloon":
		# A red ring where it will land, so you can see what's coming.
		var ring = game.spawn("prop", Vector3(pos.x, 0.05, pos.z), {"parts": [
			{"shape": "cyl", "radius": 0.9, "height": 0.02, "color": Color(1, 0.15, 0.1, 0.55), "nocol": true},
			{"shape": "cyl", "radius": 0.55, "height": 0.025, "color": Color(1, 0.85, 0.2, 0.6), "nocol": true}],
			"frozen": true, "nograb": true, "fragility": 0.0, "name": ""})
		_rings[b.eid] = ring.eid
	bombs[b.eid] = {"kind": kind, "fuse": fuse if fuse > 0.0 else randf_range(k.fuse[0], k.fuse[1]),
		"stuck": 0, "held": false, "rel_pos": null, "cd": 0.0, "kid": 0}
	if FIRST_TIME.has(kind) and not _seen.has(kind):
		game.announce(FIRST_TIME[kind], true)
	_seen[kind] = true
	return b


func _tick_sticky(b, s: Dictionary) -> void:
	if s.stuck == 0:
		# First hand on it: it's yours now
		for p in players():
			if p.grab_target == b:
				_stick(b, s, p)
				game.announce("%s has a STICKY BOMB on their head!" % p.pname)
				break
		return
	var p = game.players_by_peer.get(s.stuck)
	if p == null or not is_instance_valid(p):
		_unstick(b, s)
		return
	if p.grab_target == b:
		p._release()
		p.grab_lock = true
	b.global_position = p.global_position + Vector3.UP * HEAD
	b.linear_velocity = p.linear_velocity
	b.angular_velocity = Vector3.ZERO
	if s.cd > 0.0:
		return
	# Bump (or slap) a friend to pass it on
	for q in players():
		if q == p or q.vehicle != null:
			continue
		var d: Vector3 = q.global_position - p.global_position
		if Vector2(d.x, d.z).length() < 1.3 and absf(d.y) < 1.2:
			_stick(b, s, q)
			game.announce("%s stuck it on %s!" % [p.pname, q.pname])
			game.fx("splat", b.global_position, 0.5)
			return


func _stick(b, s: Dictionary, p) -> void:
	if p.grab_target == b:
		p._release()
		p.grab_lock = true
	s.stuck = p.peer_id
	s.cd = 0.8
	b.set_meta("last_toucher", p.peer_id)
	if not b.has_meta("col"):
		b.set_meta("col", [b.collision_layer, b.collision_mask])
	b.collision_layer = 0
	b.collision_mask = 0


func _unstick(b, s: Dictionary) -> void:
	s.stuck = 0
	if b.has_meta("col"):
		var c: Array = b.get_meta("col")
		b.collision_layer = c[0]
		b.collision_mask = c[1]


func _sticky_on(pid: int):
	for id in bombs:
		if bombs[id].stuck == pid:
			var b = game.entities.get(id)
			if b != null and is_instance_valid(b):
				return b
	return null


func _float_balloon(b) -> void:
	# Drift toward the party by the house, bobbing just above jump-grab height.
	var tgt := Vector3(clampf(b.global_position.x, -6.0, 6.0), 2.35, HOUSE_Z + 1.6)
	var to: Vector3 = tgt - b.global_position
	var flat := Vector3(to.x, 0, to.z)
	var want := flat.normalized() * minf(0.75, flat.length()) + Vector3.UP * clampf(to.y, -2.0, 1.0)
	want.y += sin(_t * 2.0 + b.eid) * 0.25
	b.apply_central_force((want - b.linear_velocity) * 3.0 * b.mass)


func _pop_balloon(b) -> void:
	var s: Dictionary = bombs[b.eid]
	var holders: Array = []
	for p in players():
		if p.grab_target == b:
			holders.append(p)
	var pos: Vector3 = b.global_position
	var v: Vector3 = b.linear_velocity
	bombs.erase(b.eid)
	game.despawn(b.eid)
	game.fx("poof", pos + Vector3.UP * 1.4, 0.6)
	var nb = _spawn_bomb("normal", pos, v, s.fuse)
	nb.set_meta("last_toucher", b.get_meta("last_toucher", 0))
	for p in holders:
		p._grab(nb)
	game.announce("POP! Now dunk it!")


func _split(b) -> void:
	var pos: Vector3 = b.global_position + Vector3.UP * 0.3
	var who: int = b.get_meta("last_toucher", 0)
	bombs.erase(b.eid)
	game.despawn(b.eid)
	game.fx("poof", pos, 1.2)
	for i in 3:
		var a := randf() * TAU / 3.0 + i * TAU / 3.0
		var m = _spawn_bomb("mini", pos + Vector3(cos(a), 0.2, sin(a)) * 0.45, Vector3(cos(a) * 3.5, 5.0, sin(a) * 3.5))
		m.set_meta("last_toucher", who)
	game.announce("The splitter SPLIT. Three minis!")


func _defuse(b, by := 0) -> void:
	var s: Dictionary = bombs[b.eid]
	var who: int = by if by != 0 else b.get_meta("last_toucher", 0)
	var big: bool = s.kind == "mega"
	var pts := 3 if big else 1
	var heal := 6.0 if big else 2.0
	var msg := "DUNKED%s" % ((" by " + pname_of(who)) if who != 0 else "")
	if s.rel_pos != null and by == 0:
		var rp: Vector3 = s.rel_pos
		var dist := Vector2(rp.x - b.global_position.x, rp.z - b.global_position.z).length()
		if dist >= SWISH_DIST:
			heal += 3.0
			msg = "SWISH! %.1f m lob%s" % [dist, (" by " + pname_of(who)) if who != 0 else ""]
			if who != 0:
				swishes[who] = maxf(swishes.get(who, 0.0), dist)
	if who != 0:
		dunks[who] = dunks.get(who, 0) + pts
	defused += 1
	party = minf(PARTY_MAX, party + heal)
	game.fx("splash", Vector3(b.global_position.x, -0.6, b.global_position.z), 1.5)
	game.fx("steam", b.global_position + Vector3.UP * 0.5, 1.0)
	game.announce(msg, big)
	_drop_bomb(b.eid)


func _drop_bomb(id: int) -> void:
	bombs.erase(id)
	for g in antics:
		if antics[g].get("bomb", 0) == id:
			antics[g].bomb = 0
	game.despawn(id)


func _explode(b) -> void:
	var pos: Vector3 = b.global_position
	var s: Dictionary = bombs[b.eid]
	var k: Dictionary = KINDS[s.kind]
	var big: bool = s.kind == "mega"
	var rad: float = k.rad
	var who: int = b.get_meta("last_toucher", 0)
	exploded += 1
	_drop_bomb(b.eid)
	game.fx("boom", pos, 2.0 if big else (0.6 if s.kind == "mini" else 1.0))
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
		_hug.erase(p.peer_id)
	var hit_guests := 0
	for n in game.entities.values():
		if not is_instance_valid(n) or not (n is RigidBody3D) or n.has_meta("is_player") or n.freeze:
			continue
		var to2: Vector3 = n.global_position - pos
		if to2.length() < rad:
			n.apply_central_impulse((to2.normalized() * 9.0 + Vector3.UP * 6.0) * minf(n.mass, 50.0))
			if guests.has(n.eid):
				hit_guests += 1
	# How much of the party this ruins
	var on_deck := pos.y > -1.0 and absf(pos.x) < HALF + 0.5 and pos.z < HALF + 0.5
	var drain: float = k.drain if on_deck else 1.0
	drain += hit_guests * (4.0 if big else 3.0)
	var house_d := pos.z - HOUSE_Z
	var house := house_d < rad
	if house:
		drain += lerpf(12.0, 4.0, house_d / rad) * (2.0 if big else 1.0)
		house_hits += 1
	if hit_guests > 0:
		guests_launched += hit_guests
		if who != 0:
			launched_by[who] = launched_by.get(who, 0) + hit_guests
	var why: Array = []
	if hit_guests > 0:
		why.append("%d guest%s launched" % [hit_guests, "s" if hit_guests > 1 else ""])
	if house:
		why.append("the house got hit")
	if not on_deck:
		why.append("on the lawn. The neighbors are annoyed")
	_drain(drain, "BOOM! " + (", ".join(PackedStringArray(why)) if not why.is_empty() else "The party gasps"))


func _drain(amount: float, why: String) -> void:
	if players().size() <= 1:
		amount *= 0.8   # solo: one pair of hands, a slightly more forgiving party
	party = maxf(0.0, party - amount)
	if party <= 0.0 and _over_t < 0.0:
		_over_t = _t
		game.announce("PARTY OVER. Everyone went home.", true)
		return
	game.announce("%s  (-%d party)" % [why, int(round(amount))])


func on_prop_fell(prop) -> void:
	if guests.has(prop.eid):
		reset_prop(prop, guest_home[prop.eid])
		game.announce("A guest fell off the deck. They're fine.")
		return
	if bombs.has(prop.eid):
		_drop_bomb(prop.eid)
		return
	super.on_prop_fell(prop)


func on_player_fell(p) -> void:
	_hug.erase(p.peer_id)
	respawn(p, spawn_point(p.peer_id, randi() % 8))


func on_splat(prop, body) -> void:
	if prop.has_meta("clown_pie") and body.has_meta("is_player"):
		pied[body.peer_id] = pied.get(body.peer_id, 0) + 1
		game.announce("%s got PIED by the Clown" % body.pname)


# ------------------------------------------------------------------ guests (saboteurs)

func _tick_guests(dt: float) -> void:
	var start_at := 38.0   # guests join once everyone knows the basics
	if Net.lab != "" and Net.lab != "bombs_crowd" and Net.lab != "bombs_solo":
		start_at = 1e9   # lab scenarios start antics by hand
	if _t > start_at:
		_antic_wait -= dt
		var max_on := 1 if _t < 75.0 else 2
		if _antic_wait <= 0.0 and antics.size() < max_on:
			_antic_wait = lerpf(11.0, 5.0, clampf(_t / 100.0, 0.0, 1.0))
			var order: Array = [0, 1, 2, 3]
			order.shuffle()
			for i in order:
				if not antics.has(guests[i]) and start_antic(i):
					break
	for id in antics.keys():
		var g = game.entities.get(id)
		if g == null or not is_instance_valid(g):
			antics.erase(id)
			continue
		_antic_step(g, antics[id], dt)
	for id in guests:
		var g = game.entities.get(id)
		if g != null and is_instance_valid(g) and in_box(g.global_position, POOL_LO, POOL_HI):
			game.fx("splash", Vector3(g.global_position.x, -0.6, g.global_position.z), 1.2)
			_end_antic(g)
			reset_prop(g, guest_home[id])


## Who the guests pick on: someone with a bomb, else anyone.
func _victim():
	var any: Array = []
	var carrying: Array = []
	for p in players():
		if p.eliminated or p.vehicle != null:
			continue
		any.append(p)
		var t = p.grab_target
		if (t != null and is_instance_valid(t) and bombs.has(t.eid)) or _sticky_on(p.peer_id) != null:
			carrying.append(p)
	if not carrying.is_empty():
		return carrying.pick_random()
	return any.pick_random() if not any.is_empty() else null


func start_antic(i: int, target = null) -> bool:
	var g = game.entities.get(guests[i])
	var kind: String = ANTICS[i]
	if g == null or kind == "" or antics.has(g.eid):
		return false
	var a := {"kind": kind, "phase": "warn", "t": 1.2, "target": 0, "bomb": 0, "n": 0}
	if kind == "steal":
		var best = null
		var bd := 1e9
		for id in bombs:
			var s: Dictionary = bombs[id]
			var b = game.entities.get(id)
			if b == null or s.kind in ["mega", "balloon"] or s.stuck != 0 or s.held or b.global_position.y > 1.5:
				continue
			var d: float = b.global_position.distance_to(g.global_position)
			if d < bd:
				bd = d
				best = b
		if best == null:
			return false
		a.bomb = best.eid
	else:
		var p = target if target != null else _victim()
		if p == null:
			return false
		a.target = p.peer_id
	antics[g.eid] = a
	antic_count += 1
	g.ai = ""
	g.state = 1
	game.fx("poof", g.global_position + Vector3.UP * 1.8, 0.4)
	if not _met.has(kind):
		_met[kind] = true
		game.announce({"steal": "NEW: THE BIRTHDAY KID steals bombs. Tag the kid to make them drop it!",
			"dance": "NEW: UNCLE RICK dance-charges whoever holds a bomb. Throw it before he gets there!",
			"pie": "NEW: THE CLOWN throws pies at you. Keep moving!",
			"hug": "NEW: AUNT DEB hugs you in place. Pass your bomb to a friend!"}[kind], true)
		return true
	match kind:
		"steal": game.announce("The Birthday Kid wants that bomb. hee hee!")
		"dance": game.announce("Uncle Rick wants a DANCE-OFF with %s!" % pname_of(a.target))
		"pie": game.announce("*HONK* The Clown is aiming at %s!" % pname_of(a.target))
		"hug": game.announce("Aunt Deb wants to hug %s!" % pname_of(a.target))
	return true


func _end_antic(g) -> void:
	if not antics.has(g.eid):
		return
	var a: Dictionary = antics[g.eid]
	if a.kind == "steal" and a.phase == "carry" and bombs.has(a.bomb):
		bombs[a.bomb].kid = 0
	antics.erase(g.eid)
	g.ai = "wander"
	g.state = 0


## Walk a guest toward dir at speed, upright, facing where it goes.
func _drive(g, dir: Vector3, speed: float, spin := 0.0) -> void:
	dir.y = 0.0
	var hv := Vector3(g.linear_velocity.x, 0, g.linear_velocity.z)
	g.apply_central_force((dir.normalized() * speed - hv) * 6.0 * g.mass if dir.length() > 0.01 else -hv * 6.0 * g.mass)
	var up: Vector3 = g.global_basis.y
	g.apply_torque(up.cross(Vector3.UP) * g.mass * 25.0 - Vector3(g.angular_velocity.x, 0, g.angular_velocity.z) * g.mass * 3.0)
	var av: Vector3 = g.angular_velocity
	if spin != 0.0:
		g.angular_velocity = Vector3(av.x, spin, av.z)
	elif dir.length() > 0.01:
		var fwd: Vector3 = g.global_basis.z   # Kenney characters face +Z (model_yaw 180 on a -Z prop)
		fwd.y = 0.0
		if fwd.length() > 0.1:
			var err := fwd.normalized().signed_angle_to(dir.normalized(), Vector3.UP)
			g.angular_velocity = Vector3(av.x, clampf(err * 6.0, -6.0, 6.0), av.z)


func _knocked_over(g) -> bool:
	return g.global_basis.y.dot(Vector3.UP) < 0.5


func _antic_step(g, a: Dictionary, dt: float) -> void:
	a.t -= dt
	var tgt = game.players_by_peer.get(a.target) if a.target != 0 else null
	if tgt != null and not is_instance_valid(tgt):
		tgt = null
	if a.kind != "steal" and tgt == null:
		_end_antic(g)
		return
	var to := Vector3.ZERO
	if tgt != null:
		to = tgt.global_position - g.global_position
		to.y = 0.0
	match a.kind:
		"dance":
			if a.phase == "warn":
				_drive(g, Vector3.ZERO, 0.0, 9.0)   # busting a move on the spot
				if a.t <= 0.0:
					a.phase = "go"
					a.t = 3.5
			else:
				_drive(g, to, 6.0, 7.0)
				if to.length() < 1.1 and tgt.knocked <= 0.0:
					tgt.apply_central_impulse((to.normalized() * 5.0 + Vector3.UP * 3.0) * tgt.mass)
					tgt.knock(1.3)
					game.announce("Uncle Rick BUSTED A MOVE on %s!" % tgt.pname)
					_end_antic(g)
				elif a.t <= 0.0:
					_end_antic(g)
		"pie":
			_drive(g, to, 0.0)
			if a.t <= 0.0:
				a.n += 1
				_throw_pie(g, tgt)
				a.t = 1.0
				if a.n >= 2:
					_end_antic(g)
		"hug":
			if a.phase == "warn":
				_drive(g, to, 1.0)
				if a.t <= 0.0:
					a.phase = "go"
					a.t = 5.0
			elif a.phase == "go":
				_drive(g, to, 4.6)
				if to.length() < 1.15:
					a.phase = "hug"
					a.t = 2.5
					_hug[tgt.peer_id] = [2.5, tgt.global_position, g.eid]
					var t = tgt.grab_target
					var has_bomb: bool = t != null and is_instance_valid(t) and bombs.has(t.eid)
					game.announce("Aunt Deb is HUGGING %s!%s" % [tgt.pname, "\nThrow the bomb to a friend!" if has_bomb else ""], true)
				elif a.t <= 0.0:
					_end_antic(g)
			else:
				_drive(g, to, 0.0)
				if a.t <= 0.0 or not _hug.has(tgt.peer_id):
					_hug.erase(tgt.peer_id)
					_end_antic(g)
		"steal":
			var b = game.entities.get(a.bomb) if a.bomb != 0 else null
			if b == null or not is_instance_valid(b) or not bombs.has(a.bomb):
				_end_antic(g)
				return
			var s: Dictionary = bombs[a.bomb]
			if a.phase == "warn" or a.phase == "go":
				if s.held or s.stuck != 0:
					_end_antic(g)
					return
				var tb: Vector3 = b.global_position - g.global_position
				_drive(g, tb, 1.0 if a.phase == "warn" else 4.5)
				if a.t <= 0.0 and a.phase == "warn":
					a.phase = "go"
					a.t = 6.0
				if Vector2(tb.x, tb.z).length() < 1.0 and tb.y < 1.5:
					a.phase = "carry"
					a.t = 7.0
					s.kid = g.eid
					game.announce("The Birthday Kid STOLE a bomb!\nTag the kid!", true)
				elif a.phase == "go" and a.t <= 0.0:
					_end_antic(g)
			else:
				# Run away giggling with it over their head. Get close to make them drop it.
				var near = null
				var nd := 1e9
				for p in players():
					var dd: float = p.global_position.distance_to(g.global_position)
					if dd < nd:
						nd = dd
						near = p
				var away := Vector3(randf_range(-1, 1), 0, randf_range(-1, 1))
				if near != null:
					away = g.global_position - near.global_position
				away.y = 0.0
				away = away.normalized()
				var gp: Vector3 = g.global_position
				# stay on the deck and out of the pool
				var keep := Vector3(-gp.x if absf(gp.x) > 6.5 else 0.0, 0, -gp.z if absf(gp.z) > 6.5 else 0.0) * 0.4
				var pd := Vector3(gp.x - POOL_C.x, 0, gp.z - POOL_C.z)
				if absf(pd.x) < 4.5 and absf(pd.z) < 3.5:
					keep += pd.normalized() * 1.2
				_drive(g, away + keep, 4.2)
				b.global_position = gp + Vector3.UP * 1.6
				b.linear_velocity = g.linear_velocity
				b.angular_velocity = Vector3.ZERO
				var tagged: bool = near != null and nd < 1.4
				if tagged or a.t <= 0.0 or _knocked_over(g) or s.held:
					s.kid = 0
					b.global_position = gp + Vector3.UP * 1.6 + (near.global_position - gp).normalized() * 0.5 * (1.0 if tagged else 0.0)
					b.linear_velocity = Vector3(0, 1.0, 0)
					if tagged:
						game.announce("TAG! %s got the bomb back" % near.pname)
					_end_antic(g)


func _throw_pie(g, tgt) -> void:
	var from: Vector3 = g.global_position + Vector3.UP * 1.4
	var aim: Vector3 = tgt.global_position + Vector3.UP * 0.3
	var flat := Vector3(aim.x - from.x, 0, aim.z - from.z)
	var tt := clampf(flat.length() / 9.0, 0.45, 1.1)
	aim += Vector3(tgt.linear_velocity.x, 0, tgt.linear_velocity.z) * tt
	flat = Vector3(aim.x - from.x, 0, aim.z - from.z)
	from += flat.normalized() * 0.55
	flat = Vector3(aim.x - from.x, 0, aim.z - from.z)
	var v := flat / tt + Vector3.UP * ((aim.y - from.y) / tt + 4.9 * tt)
	var pie = game.spawn("prop", from, {"parts": [
		{"shape": "cyl", "radius": 0.28, "height": 0.1, "color": Color(0.8, 0.6, 0.3)},
		{"shape": "cyl", "radius": 0.24, "height": 0.1, "offset": Vector3(0, 0.08, 0), "color": Color(1, 0.97, 0.9), "nocol": true},
	], "mass": 1.5, "fragility": 0.0, "splat": true, "name": "", "bounce": 0.0, "vel": v, "life": 4.0})
	pie.set_meta("clown_pie", true)
	game.fx("poof", from, 0.3)


# ------------------------------------------------------------------ HUD / prompts

func hud() -> Dictionary:
	var n := int(round(party / 10.0))
	var bar := "|".repeat(n) + ".".repeat(10 - n)
	var lines: Array = [
		"Bombs go in the POOL",
		"Dunked %d   Boom %d" % [defused, exploded],
	]
	# The meter IS the title, top centre, so nobody has to look for it.
	var h := {"title": "PARTY  [%s]  %d%%" % [bar, int(round(party))], "timer": time_left, "lines": lines}
	if _t < 7.0:
		h["center"] = "BOMBS IN THE POOL!"
	elif party < 25.0 and _over_t < 0.0 and int(_t * 2.0) % 2 == 0:
		h["center"] = "THE PARTY IS DYING!"
	return h


## Client prompts (geometry and spawn data only, so they work on clients too).
func prompt_for(p) -> String:
	var head: Vector3 = p.global_position + Vector3.UP * HEAD
	var holding := (int(p.net_flags) & 1) != 0
	for e in game.entities.values():
		if not is_instance_valid(e) or not (e.get("data") is Dictionary):
			continue
		var kind := str(e.data.get("bomb", ""))
		if kind == "":
			continue
		if kind == "sticky" and e.global_position.distance_to(head) < 0.45:
			return "STICKY BOMB!    bump a friend    jump in the POOL"
		if holding and e.global_position.distance_to(p.global_position) < 1.8:
			if kind == "mega":
				return "MEGA BOMB    carry to the POOL"
			return "{slap} throw at the POOL"
	return ""


func results_text() -> String:
	var won := _over_t < 0.0
	var pct := int(round(party))
	var rating := "The party was a disaster. The cake survived, nobody else did."
	if not won:
		var at := ROUND - time_left
		rating = "PARTY OVER at %d:%02d. Everyone went home early." % [int(at) / 60, int(at) % 60]
	elif pct >= 80:
		rating = "Best party ever. Nobody noticed the bombs."
	elif pct >= 50:
		rating = "Great party. A few guests got launched. They'll talk about it for years."
	elif pct >= 20:
		rating = "The party survived. Uncle Rick is not coming next year."
	else:
		rating = "The party limped to the end. It is now a crime scene."
	var lines: Array = ["BOMB SQUAD: " + ("PARTY SAVED" if won else "PARTY OVER"), "",
		"Party meter: %d%%" % pct,
		"Dunked: %d   Exploded: %d   Guests launched: %d   House hits: %d" % [defused, exploded, guests_launched, house_hits],
		rating, ""]
	if won:
		note_all(everyone(), "Party saved")
	award(lines, dunks, "Pool MVP: %s (%d dunks)")
	award(lines, swishes, "Longest lob: %s (%d m)")
	award(lines, launched_by, "Launched the most guests: %s (%d)", "shame")
	award(lines, pied, "The Clown's favourite target: %s (pied %d times)", "shame")
	return "\n".join(PackedStringArray(lines))


# ------------------------------------------------------------------ headless lab
## --lab=bombs         sticky pass + cannonball, aimed lob SWISH, splitter, balloon pop, party drain
## --lab=bombs_guests  every saboteur guest does their thing to the host
## --lab=bombs_show    a busy mid-round moment, for --screenshot runs
## --lab=bombs_solo    the same with one random player
## --lab=bombs_crowd   4 players (3 random bots), full round with the real spawner and antics

var _lab_step := -1
var _lab_st := 0.0
var _lab_b = null
var _lab_bots: Array = []


func _lab_next() -> void:
	_lab_step += 1
	_lab_st = 0.0


func _lab_move(p, pos: Vector3) -> void:
	respawn(p, pos)
	_hug.erase(p.peer_id)


func _lab(dt: float) -> void:
	var me = game.players_by_peer.get(1)
	if me == null or _t < 0.5:
		return
	_lab_st += dt
	match Net.lab:
		"bombs": _lab_bombs(me)
		"bombs_guests": _lab_guests(me)
		"bombs_crowd", "bombs_solo": _lab_crowd(me, dt)
		"bombs_show": _lab_show(me)
		"bombs_lawn": _lab_lawn(me)


## --lab=bombs_lawn: knocked off the front edge onto the lawn, you're back on the deck within ~1 s.
func _lab_lawn(me) -> void:
	if not lab_m.has("dropped_at"):
		respawn(me, Vector3(0, -2.4, 13))
		lab_m["dropped_at"] = snappedf(_t, 0.01)
		return
	if me.global_position.y > -0.5 and absf(me.global_position.z) < HALF:
		lab_m["back_after_s"] = snappedf(_t - float(lab_m.dropped_at), 0.01)
		lab_m["ok"] = float(lab_m.back_after_s) < 2.0
		lab_report()
	elif _t - float(lab_m.dropped_at) > 5.0:
		lab_m["ok"] = false
		lab_report()


func _lab_bombs(me) -> void:
	var lob_aim: float = float(OS.get_environment("BOMB_AIM_Y")) if OS.get_environment("BOMB_AIM_Y") != "" else 0.6
	match _lab_step:
		-1:
			# park the guests by the house so they can't wander into the throws
			for i in guests.size():
				var g = game.entities.get(guests[i])
				g.ai = ""
				reset_prop(g, Vector3(-7.5 + i * 1.2, 0.9, -7.5))
			_lab_bots = [game.spawn("player", Vector3(4, 1.0, -2), {"peer": 900, "name": "Dummy", "color": Color.GRAY})]
			game.inputs[900] = {"m": Vector2.ZERO, "b": 0}
			_lab_move(me, Vector3(-7, 1.0, -2))
			_lab_b = _spawn_bomb("sticky", Vector3(-7, 0.4, -2.75))
			_lab_next()
		0:   # grab the sticky bomb: it jumps to your head
			game.inputs[1] = {"m": Vector2.ZERO, "b": 2, "a": Vector3(0, 0, -1)}
			if _lab_live() and bombs[_lab_b.eid].stuck == 1 and _lab_st > 0.6:
				lab_m["sticky_on_host"] = true
				lab_m["sticky_head_dy"] = _lab_b.global_position.y - me.global_position.y
				game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
				_lab_move(_lab_bots[0], me.global_position + Vector3(1.0, 0, 0))
				_lab_next()
			elif _lab_st > 3.0:
				lab_m["sticky_on_host"] = false
				_lab_step = 2
		1:   # bump the dummy: it moves over
			if _lab_live() and bombs[_lab_b.eid].stuck == 900:
				lab_m["sticky_passed"] = true
				_lab_move(_lab_bots[0], Vector3(0, -0.8, 0.5))   # cannonball!
				_lab_next()
			elif _lab_st > 2.0:
				lab_m["sticky_passed"] = false
				_lab_next()
		2:
			if not _lab_live() or _lab_st > 2.0:
				lab_m["sticky_cannonball"] = not _lab_live() and dunks.get(900, 0) == 1
				_lab_move(_lab_bots[0], Vector3(8, 1.0, -4))   # out of the throwing lane
				_lab_move(me, Vector3(0, 1.0, 8.0))
				_lab_b = _spawn_bomb("normal", Vector3(0, 0.5, 7.2))
				_lab_next()
		3:   # pick it up, then lob it from 7.5 m out
			game.inputs[1] = {"m": Vector2.ZERO, "b": 2, "a": Vector3(0, lob_aim, -1).normalized()}
			if _lab_st > 0.8:
				game.inputs[1] = {"m": Vector2.ZERO, "b": 6, "a": Vector3(0, lob_aim, -1).normalized()}
				lab_m["lob_holding"] = me.grab_target == _lab_b
				lab_m["lob_from_z"] = _lab_b.global_position.z
				lab_m["_dunks_before"] = defused
				_lab_next()
		4:
			game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
			if is_instance_valid(_lab_b):
				lab_m["lob_max_y"] = maxf(lab_m.get("lob_max_y", 0.0), _lab_b.global_position.y)
				lab_m["lob_last_z"] = _lab_b.global_position.z
			if not is_instance_valid(_lab_b) or not _lab_live() or _lab_st > 3.0:
				lab_m["lob_dunked"] = defused == lab_m["_dunks_before"] + 1
				lab_m["lob_swish_m"] = swishes.get(1, 0.0)
				if is_instance_valid(_lab_b):
					lab_m["lob_land_z"] = _lab_b.global_position.z
					_drop_bomb(_lab_b.eid)
				_lab_b = _spawn_bomb("split", Vector3(-6, 0.5, 6), null, 0.5)
				_lab_next()
		5:
			if _lab_st > 1.2:
				var minis := 0
				for id in bombs:
					if bombs[id].kind == "mini":
						minis += 1
				lab_m["split_minis"] = minis
				for id in bombs.keys():
					_drop_bomb(id)
				_lab_move(me, Vector3(5, 1.0, -2))
				_lab_b = _spawn_bomb("balloon", Vector3(5, 2.3, -2.6))
				_lab_next()
		6:   # balloon: floats above standing reach, jump + grab to pop it
			var bl: bool = _lab_live()
			if _lab_st < 1.0:
				lab_m["balloon_y"] = _lab_b.global_position.y if bl else -1.0
				game.inputs[1] = {"m": Vector2.ZERO, "b": 2, "a": Vector3(0, 0, -1)}
				lab_m["balloon_standing_grab"] = me.grab_target != null
			elif _lab_st < 1.15:
				game.inputs[1] = {"m": Vector2.ZERO, "b": 0, "a": Vector3(0, 0, -1)}
			else:
				game.inputs[1] = {"m": Vector2.ZERO, "b": 3 if _lab_st < 1.3 else 2, "a": Vector3(0, 0, -1)}
			if _lab_st > 1.2 and not bl:
				lab_m["balloon_popped"] = true
				lab_m["popped_in_hand"] = me.grab_target != null and bombs.has(me.grab_target.eid) and bombs[me.grab_target.eid].kind == "normal"
				_lab_next()
			elif _lab_st > 3.0:
				lab_m["balloon_popped"] = false
				_lab_next()
		7:   # a bomb going off by the house + guests drains the party
			game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
			if _lab_st > 0.3:
				for id in bombs.keys():
					_drop_bomb(id)
				party = 80.0
				_lab_b = _spawn_bomb("normal", Vector3(-3, 0.4, -6.5), null, 0.2)
				_lab_next()
		8:
			if _lab_st > 1.0:
				lab_m["drain_house_guests"] = 80.0 - party
				lab_m["party"] = party
				lab_m["dunks_total"] = defused
				lab_report()


func _lab_guests(me) -> void:
	# 0 Rick dance, 1 Deb hug, 2 Clown pie, 3 Kid steal
	match _lab_step:
		-1:
			_lab_move(me, Vector3(0, 1.0, 6))
			for i in 4:
				var g = game.entities.get(guests[i])
				reset_prop(g, Vector3(-6 + i * 4.0, 0.9, 3.0))
			start_antic(0, me)
			_lab_next()
		0:
			game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
			if me.knocked > 0.0:
				lab_m["rick_knocked_s"] = _lab_st
				_lab_next()
			elif _lab_st > 6.0:
				lab_m["rick_knocked_s"] = -1.0
				_lab_next()
		1:
			if _lab_st > 1.5:
				_end_antic(game.entities.get(guests[0]))
				_lab_move(me, Vector3(0, 1.0, 6))
				_lab_b = _spawn_bomb("normal", Vector3(0, 0.5, 5.2), null, 30.0)
				_lab_next()
		2:   # holding a bomb when Aunt Deb comes for a hug
			game.inputs[1] = {"m": Vector2.ZERO, "b": 2, "a": Vector3(0, 0, -1)}
			if _lab_st > 0.5 and _lab_st < 0.6:
				_hold[1] = -20.0   # no hot hands for this test
				start_antic(1, me)
			if _hug.has(1):
				lab_m["deb_hug_s"] = _lab_st
				lab_m["_hug_at"] = me.global_position
				_lab_next()
			elif _lab_st > 8.0:
				lab_m["deb_hug_s"] = -1.0
				_lab_next()
		3:   # try to walk away while hugged
			game.inputs[1] = {"m": Vector2(1, 0), "b": 2, "a": Vector3(0, 0, -1)}
			if _lab_st > 1.5:
				var at: Vector3 = lab_m.get("_hug_at", me.global_position)
				lab_m["hug_moved_m"] = Vector2(me.global_position.x - at.x, me.global_position.z - at.z).length()
				lab_m["hug_still_holding"] = me.grab_target == _lab_b
				_lab_next()
		4:
			game.inputs[1] = {"m": Vector2.ZERO, "b": 2, "a": Vector3(0, 0, -1)}
			if _lab_st > 1.5:
				_end_antic(game.entities.get(guests[1]))
				_hug.erase(1)
				_lab_move(me, Vector3(0, 1.0, 6))
				start_antic(2, me)
				_lab_next()
		5:
			game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
			if pied.get(1, 0) > 0:
				lab_m["clown_pied_s"] = _lab_st
				_lab_next()
			elif _lab_st > 5.0:
				lab_m["clown_pied_s"] = -1.0
				_lab_next()
		6:
			if _lab_st > 1.0:
				for id in bombs.keys():
					_drop_bomb(id)
				_lab_move(me, Vector3(7, 1.0, 7))
				var kid = game.entities.get(guests[3])
				reset_prop(kid, Vector3(-3, 0.9, -5))
				_lab_b = _spawn_bomb("normal", Vector3(-3, 0.4, -3), null, 30.0)
				lab_m["kid_started"] = start_antic(3)
				_lab_next()
		7:
			game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
			if _lab_live() and bombs[_lab_b.eid].kid != 0:
				lab_m["kid_stole_s"] = _lab_st
				lab_m["_kid_at"] = game.entities.get(guests[3]).global_position
				_lab_next()
			elif _lab_st > 6.0:
				lab_m["kid_stole_s"] = -1.0
				lab_report()
		8:   # kid runs; then walk right up to them to tag
			var kid = game.entities.get(guests[3])
			if _lab_st > 2.0 and _lab_st < 2.1:
				var at: Vector3 = lab_m["_kid_at"]
				lab_m["kid_ran_m"] = kid.global_position.distance_to(at)
				lab_m["bomb_over_kid"] = _lab_b.global_position.y - kid.global_position.y
				_lab_move(me, kid.global_position + Vector3(0.9, 0.1, 0))
			if _lab_st > 2.1 and (not _lab_live() or bombs[_lab_b.eid].kid == 0):
				lab_m["kid_tagged"] = true
				lab_m["antics"] = antic_count
				lab_report()
			elif _lab_st > 4.0:
				lab_m["kid_tagged"] = false
				lab_report()


func _lab_crowd(me, dt: float) -> void:
	if _lab_step == -1:
		for i in (3 if Net.lab == "bombs_crowd" else 0):
			_lab_bots.append(game.spawn("player", spawn_point(901 + i, i + 2), {"peer": 901 + i, "name": "Bot%d" % (i + 1), "color": Color(0.3 + i * 0.2, 0.6, 0.4)}))
		_lab_next()
	# Everyone plays like game.gd's random bots
	for pid in ([1, 901, 902, 903] if Net.lab == "bombs_crowd" else [1]):
		var key := "_bt%d" % pid
		lab_m[key] = lab_m.get(key, 0.0) - dt
		if lab_m[key] <= 0.0:
			lab_m[key] = randf_range(0.5, 1.5)
			var m := Vector2(randf_range(-1, 1), randf_range(-1, 1)).limit_length(1.0)
			lab_m["_bm%d" % pid] = m
			lab_m["_bb%d" % pid] = (1 if randf() < 0.2 else 0) | (2 if randf() < 0.5 else 0) | (4 if randf() < 0.3 else 0)
		var mv: Vector2 = lab_m["_bm%d" % pid]
		game.inputs[pid] = {"m": mv, "b": lab_m["_bb%d" % pid], "a": Vector3(mv.x, 0.2, mv.y)}
	lab_m["_maxlive"] = maxi(lab_m.get("_maxlive", 0), bombs.size())
	if is_over() or _t > ROUND + 1.0 or _over_t >= 0.0:
		lab_m["party"] = party
		lab_m["survived_s"] = ROUND - time_left
		lab_m["dunked"] = defused
		lab_m["exploded"] = exploded
		lab_m["antics"] = antic_count
		lab_m["kinds"] = ",".join(PackedStringArray(_seen.keys()))
		lab_m["max_live"] = lab_m["_maxlive"]
		lab_report()


func _lab_live() -> bool:
	return is_instance_valid(_lab_b) and bombs.has(_lab_b.eid)


func _lab_show(me) -> void:
	if _lab_step != -1:
		return
	_lab_next()
	_t = 60.0
	time_left = 60.0
	party = 63.0
	_seen = {"sticky": true, "split": true, "balloon": true}
	_lab_move(me, Vector3(-2.5, 1.0, 5.0))
	var b = _spawn_bomb("sticky", me.global_position + Vector3.UP * HEAD)
	_stick(b, bombs[b.eid], me)
	_spawn_bomb("balloon", Vector3(3.5, 2.4, 3.0))
	_spawn_bomb("split", Vector3(4.5, 0.5, 6.0), null, 2.0)
	_spawn_bomb("normal", Vector3(-1.0, 6.0, 0.4))
	var kid = game.entities.get(guests[3])
	reset_prop(kid, Vector3(-5.0, 0.9, 1.0))
	_spawn_bomb("normal", Vector3(-5.0, 0.4, 1.6), null, 9.0)
	start_antic(3)
	start_antic(2, me)


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
func unstuck_allowed(p) -> String:
	if _hug.has(p.peer_id):
		return "Aunt Deb has you: wriggle free first!"
	if _sticky_on(p.peer_id) != null:
		return "There's a bomb stuck to you: pass it on first!"
	return ""


## Client: every bomb's fuse hisses (a quiet loop on the bomb, louder and higher in its last 3 s:
## the prop's synced state is 1 then).
var _fuse_snd := {}


func _process(_dt: float) -> void:
	if Audio.i == null or game == null:
		return
	for e in game.entities.values():
		if not is_instance_valid(e) or not ("data" in e) or not e.data.has("bomb"):
			continue
		var pl = _fuse_snd.get(e.eid)
		if pl == null or not is_instance_valid(pl):
			pl = Audio.loop_player(e, "fuse", -18.0)
			if pl == null:
				return
			_fuse_snd[e.eid] = pl
		var st: int = (int(e.net_flags) >> 8) if e.puppet else int(e.state)
		pl.volume_db = lerpf(pl.volume_db, -8.0 if st == 1 else -18.0, 0.1)
		pl.pitch_scale = 1.35 if st == 1 else 1.0
