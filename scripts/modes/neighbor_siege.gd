extends "res://scripts/modes/mode.gd"
## Teams. Two back yards, one tall fence, one prized garden gnome each.
## BUILD (45 s): tape a fort around your gnome out of boxes, planks, doors and bins.
## SIEGE: load junk (or a teammate) into your seesaw catapult's bucket, then STOMP the pad (Jump on it).
## One stomper falls short. Two stompers in sync hit the gnome. More overshoots.
## Nobody can climb the fence: the only way into their yard is riding the bucket.
## Knock their gnome off its birdbath to score. First to 3.

const BUILD_TIME := 45.0
const WIN_POINTS := 3
const PIVOT_X := 7.0       # catapult pivot distance from the fence
const GNOME_X := 15.0
const PIVOT_Y := 1.0
const ARM_PAD := 1.6       # pivot -> pad tip (toward the enemy)
const ARM_BUCKET := 2.2    # pivot -> bucket (away from the enemy)
const REST_R := 17.0       # resting arm angle (pad up, bucket down)
const FIRE_R := -28.0
const STOMP_WINDOW := 0.4
const LAUNCH_ANGLE := 55.0
const RELOAD := 2.5
const FENCE_H := 2.0
const BARRIER_H := 4.0
const AMMO_CAP := 34

var cats: Array = []       # per team: {arm, r, swing, cd, stomps, first, f}
var gnomes: Array = [null, null]
var points := [0, 0]
var _build_t := BUILD_TIME
var _clock := 0.0
var _prev_b := {}
var _gnome_reset := [0.0, 0.0]
var _gnome_touch := [[0, -10.0], [0, -10.0]]   # [peer, time] of the last slap on each gnome
var _last_shot := [{}, {}]                     # per team: {"t", "by"}
var _ammo_t := 0.0
var _winner := -1
var _flying: Array = []   # [body, time] launched props flying without air drag
# awards
var gnome_kills := {}
var hand_delivered := {}
var own_goals := {}
var air_miles := {}
var tapes := {}
var rips := {}
var shots := {}


func _init() -> void:
	cam_dist = 11.0
	cam_pitch = -30.0
	title = "NEIGHBOR SIEGE"
	blurb = "BUILD a fort round your gnome (Use = tape). Then load the catapult bucket\nand STOMP the pad together (Jump). Two stompers = on target. Ride it to invade!"
	time_left = 210.0
	kill_y = -6.0
	allow_tape = true
	tape_flex_deg = 5.0
	cam_fixed = true
	cam_focus = Vector3(0, 0, 0)
	cam_offset = Vector3(0, 24, 19)


## RED is on -x and fires toward +x. f = direction toward the enemy.
func _f(t: int) -> float:
	return 1.0 if t == 0 else -1.0


func _pivot(t: int) -> Vector3:
	return Vector3(-_f(t) * PIVOT_X, PIVOT_Y, 0)


func _gnome_home(t: int) -> Vector3:
	return Vector3(-_f(t) * GNOME_X, 1.0, 0)


func spawn_data(pid: int) -> Dictionary:
	return team_spawn_data(pid)


func spawn_point(pid: int, idx: int) -> Vector3:
	var t := team_of(pid)
	return Vector3(-_f(t) * (10.5 + (idx / 2 % 2) * 1.4), 1.3, ((idx / 2) % 3) * 1.6 - 1.6 + 3.0 * (1 if idx % 4 < 2 else -1))


func build_static() -> void:
	Build.box(self, Vector3(42, 1, 24), Vector3(0, -0.5, 0), GRASS)
	# The fence. Props hit it, players can never get past it on foot.
	var fence := Color(0.7, 0.55, 0.38)
	Build.box(self, Vector3(0.2, FENCE_H, 24), Vector3(0, FENCE_H * 0.5, 0), fence)
	for i in 13:
		Build.box(self, Vector3(0.3, FENCE_H + 0.3, 0.15), Vector3(0, (FENCE_H + 0.3) * 0.5, -11.5 + i * 1.92), fence.darkened(0.25))
	Build.barrier(self, Vector3(0.6, BARRIER_H, 24), Vector3(0, BARRIER_H * 0.5, 0))
	# Yard edges: low fences you can fall over.
	for z in [-12.0, 12.0]:
		Build.fence_wall(self, Vector3(42, 0.8, 0.15), Vector3(0, 0.4, z))
	for x in [-21.0, 21.0]:
		Build.fence_wall(self, Vector3(0.15, 0.8, 24), Vector3(x, 0.4, 0))
	for t in 2:
		var f := _f(t)
		var pv := _pivot(t)
		var col: Color = TEAM_COLORS[t]
		Build.label(self, TEAM_NAMES[t] + " YARD", Vector3(-f * 12, 4.5, -9), 100, col)
		# Catapult frame: two posts and an axle.
		for z in [-0.75, 0.75]:
			Build.box(self, Vector3(0.3, PIVOT_Y, 0.2), Vector3(pv.x, PIVOT_Y * 0.5 - 0.1, z), DARK_WOOD)
		# Launch deck next to the pad, with a ramp up from the fence side.
		Build.box(self, Vector3(1.7, 1.45, 2.0), Vector3(pv.x + f * 2.55, 0.725, 0), WOOD)
		Build.ramp(self, 2.0, 2.8, 1.45, Vector3(pv.x + f * 4.8, 0.725, 0), 90.0 if f > 0 else -90.0, WOOD.lightened(0.1))
		Build.label(self, "STOMP\n(jump here together)", Vector3(pv.x + f * 1.4, 3.0, 0), 40, Color(1, 0.9, 0.4))
		Build.label(self, "LOAD", Vector3(pv.x - f * ARM_BUCKET, 2.4, 0), 40, Color(1, 0.9, 0.4))
		# The gnome's birdbath.
		var gh := _gnome_home(t)
		Build.cyl(self, 0.18, 0.9, Vector3(gh.x, 0.45, 0), WHITE)
		Build.cyl(self, 0.6, 0.12, Vector3(gh.x, 0.94, 0), WHITE)
		Build.box(self, Vector3(3.0, 0.02, 3.0), Vector3(gh.x, 0.01, 0), col.darkened(0.3), Vector3.ZERO, false)
	# Kenney neighbourhood around the play area (visual only)
	Build.surround(self, Vector3(0, 0, 0), Vector2(21, 12), 17, "nwe")

func server_start() -> void:
	for t in 2:
		var f := _f(t)
		var arm = game.spawn("kinematic", _arm_xf(t, REST_R), {"parts": [
			{"size": Vector3(ARM_PAD + ARM_BUCKET, 0.14, 0.5), "offset": Vector3((ARM_PAD - ARM_BUCKET) * 0.5, 0.0, 0), "color": WOOD},
			{"size": Vector3(0.9, 0.08, 1.0), "offset": Vector3(ARM_PAD - 0.45, 0.1, 0), "color": TEAM_COLORS[t]},
			{"size": Vector3(1.1, 0.1, 1.2), "offset": Vector3(-ARM_BUCKET, 0.1, 0), "color": DARK_WOOD},
			{"size": Vector3(0.1, 0.45, 1.2), "offset": Vector3(-ARM_BUCKET - 0.55, 0.32, 0), "color": DARK_WOOD},
			{"size": Vector3(0.1, 0.25, 1.2), "offset": Vector3(-ARM_BUCKET + 0.55, 0.22, 0), "color": DARK_WOOD},
			{"size": Vector3(1.1, 0.35, 0.1), "offset": Vector3(-ARM_BUCKET, 0.27, 0.6), "color": DARK_WOOD},
			{"size": Vector3(1.1, 0.35, 0.1), "offset": Vector3(-ARM_BUCKET, 0.27, -0.6), "color": DARK_WOOD},
		]})
		arm.sync_to_physics = false   # teleporting the arm must not sweep people across the yard
		arm.global_transform = _arm_xf(t, REST_R)
		cats.append({"arm": arm, "r": REST_R, "swing": 0.0, "cd": 0.0, "stomps": [], "first": -1.0, "f": f})
		gnomes[t] = game.spawn("prop", _gnome_home(t) + Vector3(0, 0.5, 0), {"name": "%s's Gnome" % TEAM_NAMES[t].capitalize(),
			"parts": [
				{"shape": "cyl", "radius": 0.26, "height": 0.5, "color": Color(0.3, 0.45, 0.9) if t == 1 else Color(0.25, 0.6, 0.3)},
				{"shape": "sphere", "radius": 0.2, "offset": Vector3(0, 0.38, 0), "color": Color(1, 0.8, 0.65)},
				{"shape": "sphere", "radius": 0.17, "offset": Vector3(0, 0.25, -0.12), "color": WHITE, "nocol": true},
				{"shape": "cyl", "radius": 0.15, "height": 0.4, "offset": Vector3(0, 0.68, 0), "color": TEAM_COLORS[t]},
			], "mass": 40.0, "nograb": true, "fragility": 0.0, "friction": 0.9, "label_h": 1.3})
		_fort_kit(t)
		for i in 6:
			_ammo(t, i)


func _arm_xf(t: int, r_deg: float) -> Transform3D:
	var yaw := 0.0 if t == 0 else PI
	return Transform3D(Basis(Vector3.UP, yaw) * Basis(Vector3(0, 0, 1), deg_to_rad(r_deg)), _pivot(t))


func _fort_kit(t: int) -> void:
	var f := _f(t)
	var gx := -f * GNOME_X
	var card := Color(0.78, 0.62, 0.4)
	for i in 8:
		game.spawn("prop", Vector3(gx + f * (1.8 + (i % 2) * 1.0), 0.5 + (i / 4) * 0.95, -4.5 + (i / 2 % 2) * 1.0 + (i / 4) * 0.0), {
			"name": "", "size": Vector3(0.9, 0.9, 0.9), "color": card.darkened(randf() * 0.15), "mass": 3.0, "fragility": 0.0, "model": "furniture/cardboardBoxClosed"})
	for i in 3:
		game.spawn("prop", Vector3(gx - f * 1.5, 0.15 + i * 0.14, 4.5 + i * 0.6), {"name": "", "size": Vector3(2.4, 0.12, 0.4), "color": WOOD, "mass": 10.0, "fragility": 0.0})
	for i in 2:
		game.spawn("prop", Vector3(gx + f * 1.5, 0.1 + i * 0.1, 5.0), {"name": "", "size": Vector3(2.0, 0.08, 0.9), "color": Color(0.9, 0.9, 0.85) if i == 0 else Color(0.6, 0.3, 0.2), "mass": 16.0, "fragility": 0.0})
	for i in 2:
		game.spawn("prop", Vector3(gx - f * 2.5, 0.5, -3.0 + i * 1.0), {"name": "", "shape": "cyl", "radius": 0.35, "height": 0.9, "color": Color(0.3, 0.4, 0.35), "mass": 8.0, "fragility": 0.0, "model": "furniture/trashcan"})


const AMMO := [
	{"name": "", "size": Vector3(0.45, 0.22, 0.22), "color": Color(0.6, 0.6, 0.62), "mass": 15.0},
	{"name": "", "shape": "sphere", "radius": 0.16, "color": Color(0.15, 0.2, 0.5), "mass": 7.0},
	{"name": "", "shape": "sphere", "radius": 0.26, "color": Color(0.2, 0.55, 0.2), "mass": 6.0, "splat": true, "model": "food/watermelon"},
	{"name": "", "shape": "cyl", "radius": 0.35, "height": 0.25, "rot": Vector3(90, 0, 0), "color": Color(0.1, 0.1, 0.1), "mass": 9.0, "bounce": 0.5, "model": "car/debris-tire"},
	{"name": "", "parts": [
		{"shape": "cyl", "radius": 0.03, "height": 0.6, "color": Color(0.2, 0.2, 0.2)},
		{"size": Vector3(0.35, 0.2, 0.12), "offset": Vector3(0, 0.38, 0), "color": Color(1, 0.4, 0.7)},
		{"shape": "cyl", "radius": 0.03, "height": 0.3, "offset": Vector3(0.15, 0.55, 0), "color": Color(1, 0.4, 0.7), "nocol": true},
	], "mass": 2.0},
	{"name": "", "size": Vector3(0.9, 0.9, 0.9), "color": Color(0.5, 0.3, 0.25), "mass": 30.0, "model": "furniture/loungeChair"},
]


func _ammo(t: int, i: int, from_sky := false) -> void:
	var f := _f(t)
	var k: int = i % AMMO.size()
	if i >= AMMO.size() and k == 5:
		k = randi() % 4   # only one recliner per pile
	var d: Dictionary = AMMO[k].duplicate(true)
	d["fragility"] = 0.0
	var pos := Vector3(-f * (PIVOT_X + ARM_BUCKET + 1.6 + (i % 2) * 0.9), 0.4 + (6.0 if from_sky else 0.0), -2.5 + (i / 2 % 3) * 2.5 + randf_range(-0.3, 0.3))
	var p = game.spawn("prop", pos, d)
	p.set_meta("ammo", true)


# ------------------------------------------------------------------ catapults

func _pad_pos(t: int) -> Vector3:
	return cats[t].arm.global_transform * Vector3(ARM_PAD - 0.45, 0.2, 0)


func _bucket_pos(t: int) -> Vector3:
	return cats[t].arm.global_transform * Vector3(-ARM_BUCKET, 0.3, 0)


func _on_pad(p, t: int) -> bool:
	var d: Vector3 = p.global_position - _pad_pos(t)
	return Vector2(d.x, d.z).length() < 0.95 and d.y > -0.2 and d.y < 1.8


func _stomp_tick(dt: float) -> void:
	for p in players():
		var b: int = game.inputs.get(p.peer_id, {}).get("b", 0)
		var pressed: int = b & ~int(_prev_b.get(p.peer_id, 0))
		_prev_b[p.peer_id] = b
		if not (pressed & 1) or p.knocked > 0.0 or p.vehicle != null:
			continue
		for t in 2:
			if _on_pad(p, t):
				var c: Dictionary = cats[t]
				if _build_t > 0.0:
					game.announce("Catapults unlock in %d s. BUILD!" % int(ceil(_build_t)))
				elif c.cd <= 0.0 and not c.stomps.has(p.peer_id):
					c.stomps.append(p.peer_id)
					if c.first < 0.0:
						c.first = _clock
	for t in 2:
		var c: Dictionary = cats[t]
		c.cd = maxf(0.0, c.cd - dt)
		if c.first >= 0.0 and _clock - c.first >= STOMP_WINDOW:
			_fire(t, c.stomps.duplicate())
			c.stomps.clear()
			c.first = -1.0
		# Arm animation: snap forward, ease back.
		if c.swing > 0.0:
			c.swing = maxf(0.0, c.swing - dt)
			var k: float = 1.0 - c.swing / 1.8
			if k < 0.12:
				c.r = lerpf(REST_R, FIRE_R, k / 0.12)
			else:
				c.r = lerpf(FIRE_R, REST_R, smoothstep(0.35, 1.0, k))
			if k > 0.35:
				c.arm.collision_layer = 1
			c.arm.global_transform = _arm_xf(t, c.r)


func _power(n: int) -> float:
	match n:
		1: return 0.55
		2: return 1.0
		3: return 1.3
	return 1.55


func _fire(t: int, by: Array) -> void:
	var c: Dictionary = cats[t]
	var n := by.size()
	var from := _bucket_pos(t)
	var target := _gnome_home(1 - t) + Vector3(0, 0.5, randf_range(-1.2, 1.2))
	var flat := Vector3(target.x - from.x, 0, target.z - from.z)
	var d := flat.length() * _power(n)
	var dir := flat.normalized()
	var th := deg_to_rad(LAUNCH_ANGLE)
	var g: float = ProjectSettings.get_setting("physics/3d/default_gravity", 9.8)
	var dy := target.y - from.y
	var den := 2.0 * cos(th) * cos(th) * (d * tan(th) - dy)
	var v := sqrt(g * d * d / maxf(den, 0.1))
	var vel := dir * v * cos(th) + Vector3.UP * v * sin(th)
	var q := PhysicsShapeQueryParameters3D.new()
	var s := SphereShape3D.new()
	s.radius = 0.95
	q.shape = s
	q.transform = Transform3D(Basis(), from + Vector3.UP * 0.35)
	var flown := 0
	var seen := {}
	for h in get_world_3d().direct_space_state.intersect_shape(q, 32):
		var body = h["collider"]
		if not (body is RigidBody3D) or seen.has(body) or body.freeze or body == gnomes[0] or body == gnomes[1]:
			continue
		seen[body] = true
		if body.has_meta("is_player"):
			if body.vehicle != null:
				continue
			body.knock(2.6)
			air_miles[body.peer_id] = air_miles.get(body.peer_id, 0) + 1
			game.announce("%s is AIR MAIL!" % body.pname, true)
		else:
			if int(body.get_meta("grabbers", 0)) > 0:
				continue
			game.untape(body)
			body.set_meta("was_held", true)   # arms watermelons
			body.set_meta("last_toucher", by[0] if n > 0 else 0)
			body.linear_damp_mode = RigidBody3D.DAMP_MODE_REPLACE
			body.linear_damp = 0.0
			_flying.append([body, _clock])
		body.linear_velocity = vel + Vector3(randf_range(-0.3, 0.3), randf_range(-0.2, 0.2), randf_range(-0.3, 0.3))
		body.angular_velocity = Vector3(randf_range(-4, 4), randf_range(-4, 4), randf_range(-4, 4))
		body.last_v = body.linear_velocity
		flown += 1
	for pid in by:
		shots[pid] = shots.get(pid, 0) + 1
		var p = game.players_by_peer.get(pid)
		if p != null and is_instance_valid(p):
			p.apply_central_impulse(Vector3.DOWN * 2.0 * p.mass)
	_last_shot[t] = {"t": _clock, "by": by}
	c.swing = 1.8
	c.cd = RELOAD
	c.arm.collision_layer = 0   # don't bat the payload while it swings
	game.fx("poof", from, 1.0 + n * 0.3)
	var how: String = ["", "SHORT", "ON TARGET", "LONG", "WAY LONG"][mini(n, 4)]
	if flown == 0:
		game.announce("%s fired an empty bucket. Load it first!" % TEAM_NAMES[t])
	elif n >= 2:
		game.announce("%s: %d-PERSON STOMP! %s" % [TEAM_NAMES[t], n, how])
	else:
		game.announce("%s: solo stomp... %s" % [TEAM_NAMES[t], how])


# ------------------------------------------------------------------ gnomes

func _gnome_tick(dt: float) -> void:
	for t in 2:
		var g = gnomes[t]
		if g == null or not is_instance_valid(g):
			continue
		var who: int = g.get_meta("last_toucher", 0)
		if who != 0:
			_gnome_touch[t] = [who, _clock]
			g.set_meta("last_toucher", 0)
		if _gnome_reset[t] > 0.0:
			_gnome_reset[t] -= dt
			if _gnome_reset[t] <= 0.0:
				reset_prop(g, _gnome_home(t) + Vector3(0, 0.5, 0))
				game.announce("%s's gnome is back on its birdbath" % TEAM_NAMES[t])
			continue
		var home := _gnome_home(t)
		var off := Vector2(g.global_position.x - home.x, g.global_position.z - home.z).length()
		if off > 0.75 or g.global_position.y < home.y - 0.2 or g.global_basis.y.dot(Vector3.UP) < 0.35:
			_gnome_down(t)


func _gnome_down(t: int) -> void:
	var other := 1 - t
	_gnome_reset[t] = 3.0
	game.fx("boom", gnomes[t].global_position, 0.7)
	var credit := ""
	var touch: Array = _gnome_touch[t]
	var shot: Dictionary = _last_shot[other]
	if _clock - float(touch[1]) < 2.5 and game.players_by_peer.has(int(touch[0])):
		var pid: int = touch[0]
		var by_team: int = teams.get(pid, -1)
		if by_team == t:
			own_goals[pid] = own_goals.get(pid, 0) + 1
			credit = "OWN GOAL by %s!" % pname_of(pid)
		else:
			hand_delivered[pid] = hand_delivered.get(pid, 0) + 1
			credit = "hand-delivered by %s" % pname_of(pid)
	elif not shot.is_empty() and _clock - float(shot.t) < 7.0:
		for pid in shot.by:
			gnome_kills[pid] = gnome_kills.get(pid, 0) + 1
		var names: Array = []
		for pid in shot.by:
			names.append(pname_of(pid))
		credit = "air strike by " + " + ".join(PackedStringArray(names))
	points[other] += 1
	game.announce("%s's GNOME IS DOWN! (%s)  %s %d - %d %s" % [TEAM_NAMES[t], credit if credit != "" else "who did that?",
		TEAM_NAMES[0], points[0], points[1], TEAM_NAMES[1]], true)
	if points[other] >= WIN_POINTS:
		_winner = other


# ------------------------------------------------------------------ round

func server_tick(dt: float) -> void:
	super.server_tick(dt)
	_clock += dt
	_lab_siege(dt)
	if _winner >= 0:
		return
	if _build_t > 0.0:
		_build_t -= dt
		if _build_t <= 0.0:
			game.announce("SIEGE! Load the bucket, stomp the pad together.", true)
	_stomp_tick(dt)
	_gnome_tick(dt)
	_land_tick()
	if _build_t <= 0.0:
		_ammo_t -= dt
		if _ammo_t <= 0.0:
			_ammo_t = 10.0
			_resupply()


## Give launched junk its normal drag back once it lands.
func _land_tick() -> void:
	var keep: Array = []
	for fl in _flying:
		var b = fl[0]
		if not is_instance_valid(b):
			continue
		if _clock - float(fl[1]) > 0.5 and (b.linear_velocity.length() < 3.0 or _clock - float(fl[1]) > 5.0):
			b.linear_damp_mode = RigidBody3D.DAMP_MODE_COMBINE
			b.linear_damp = float(b.data.get("damp", 0.05))
		else:
			keep.append(fl)
	_flying = keep


func _resupply() -> void:
	var total := 0
	var per := [0, 0]
	for e in game.entities.values():
		if is_instance_valid(e) and e.has_meta("ammo"):
			total += 1
			per[0 if e.global_position.x < 0 else 1] += 1
	for t in 2:
		if per[t] < 4 and total < AMMO_CAP:
			for i in 3:
				_ammo(t, randi() % 12, true)
			total += 3
			game.announce("A neighbor tossed junk into the %s yard" % TEAM_NAMES[t])


func on_player_fell(p) -> void:
	respawn(p, spawn_point(p.peer_id, randi() % 8))


func on_tape(_a, _b, by := 0) -> void:
	if by != 0:
		tapes[by] = tapes.get(by, 0) + 1


func on_untape(_a, by: int) -> void:
	if by != 0:
		rips[by] = rips.get(by, 0) + 1
		var t: int = teams.get(by, -1)
		if t >= 0 and absf(_a.global_position.x) > 1.0 and (_a.global_position.x > 0) == (t == 0):
			game.announce("%s is ripping up the %s fort!" % [pname_of(by), TEAM_NAMES[1 - t]])


func on_splat(prop, body) -> void:
	if body == gnomes[0] or body == gnomes[1]:
		body.apply_central_impulse(prop.last_v * prop.mass)
	count_pie_hit(prop, body)


## Client prompts: on the stomp pad / in the bucket (geometry only; works on clients).
func prompt_for(p) -> String:
	for t in 2:
		var f := _f(t)
		var pad := _pivot(t) + Vector3(f * (ARM_PAD - 0.45), 0.5, 0)
		var bucket := _pivot(t) + Vector3(-f * ARM_BUCKET, -0.3, 0)
		var d: Vector3 = p.global_position - pad
		if Vector2(d.x, d.z).length() < 1.0 and d.y > -0.5 and d.y < 2.0:
			return "{jump} STOMP!  (2 people at once = on target)"
		var e: Vector3 = p.global_position - bucket
		if Vector2(e.x, e.z).length() < 0.9 and e.y < 2.0:
			return "You're in the bucket: get a teammate to STOMP the pad to launch you!"
	return ""


func is_over() -> bool:
	return _winner >= 0 or time_left == 0.0


func hud() -> Dictionary:
	var lines: Array = ["RED %d  -  %d BLUE   (first to %d)" % [points[0], points[1], WIN_POINTS]]
	if _build_t > 0.0:
		lines.append("BUILD YOUR FORT: %d s  (hold junk against junk + Use = tape)" % int(ceil(_build_t)))
	else:
		lines.append("Load the bucket, stomp the pad TOGETHER. 1 = short, 2 = on target, 3+ = long")
	return {"title": title, "timer": time_left, "lines": lines}


func results_text() -> String:
	var lines: Array = ["NEIGHBOR SIEGE", ""]
	var w := _winner
	if w < 0:
		w = 0 if points[0] > points[1] else (1 if points[1] > points[0] else -1)
	if w >= 0:
		var names: Array = []
		for pid in teams:
			if teams[pid] == w and game.players_by_peer.has(pid):
				names.append(pname_of(pid))
		lines.append("%s WINS %d-%d" % [TEAM_NAMES[w], points[w], points[1 - w]])
		note_all(team_ids(w), "Won the siege")
		lines.append(", ".join(PackedStringArray(names)))
	else:
		lines.append("A DRAW. Both gnomes are judging you.")
	lines.append("")
	award(lines, gnome_kills, "Gnome slayer: %s (%d air strikes)")
	award(lines, hand_delivered, "Hand-delivered: %s (%d gnomes knocked off in person)")
	award(lines, air_miles, "Frequent flyer: %s (launched %d times)")
	award(lines, shots, "Stomp enthusiast: %s (%d stomps)")
	award(lines, tapes, "Architect: %s (%d tape)")
	award(lines, rips, "Saboteur: %s (ripped %d tape)")
	award(lines, own_goals, "OWN GOAL: %s (%d)", "shame")
	return "\n".join(PackedStringArray(lines))


# ------------------------------------------------------------------ headless lab
## --lab=siege       host + 1 teammate stomp together with a cinder block in the bucket
## --lab=siege_solo  host stomps alone
## --lab=siege_ride  host sits in the bucket, a teammate stomps alone

var _lab_proj = null
var _lab_fired := -1.0
var _lab_dummy = null


func _lab_siege(_dt: float) -> void:
	if not Net.lab.begins_with("siege"):
		return
	var me = game.players_by_peer.get(1)
	if me == null or _clock < 0.3:
		return
	if _lab_dummy == null:
		_build_t = 0.0
		teams[1] = 0
		me.team = 0
		var pad := _pad_pos(0)
		var bucket := _bucket_pos(0)
		if Net.lab != "siege_solo":
			teams[900] = 0
			_lab_dummy = game.spawn("player", pad + Vector3(0, 0.9, 0.35), {"peer": 900, "name": "Dummy", "color": Color.GRAY, "team": 0, "hat": TEAM_COLORS[0]})
		else:
			_lab_dummy = me
		if Net.lab == "siege_ride":
			respawn(me, bucket + Vector3(0, 0.9, 0))
			_lab_proj = me
		else:
			respawn(me, pad + Vector3(0, 0.9, -0.35))
			_lab_proj = game.spawn("prop", bucket + Vector3(0, 0.3, 0), {"name": "", "size": Vector3(0.45, 0.22, 0.22), "color": Color.GRAY, "mass": 15.0, "fragility": 0.0})
		lab_m["target_x"] = _gnome_home(1).x
		return
	var stompers: Array = [] if Net.lab == "siege_ride" else [me]
	if _lab_dummy != me:
		stompers.append(_lab_dummy)
	var jump := _clock > 1.5 and _clock < 1.55
	for p in [me, _lab_dummy]:
		game.inputs[p.peer_id] = {"m": Vector2.ZERO, "b": 1 if (jump and stompers.has(p)) else 0}
	if _lab_fired < 0.0 and cats[0].swing > 0.0:
		_lab_fired = _clock
		lab_m["stompers"] = _last_shot[0].get("by", []).size()
	if _lab_fired > 0.0 and is_instance_valid(_lab_proj):
		var pos: Vector3 = _lab_proj.global_position
		lab_m["max_y"] = maxf(lab_m.get("max_y", 0.0), pos.y)
		if absf(pos.x) < 0.4:
			lab_m["y_at_fence"] = pos.y
		if _clock - _lab_fired > 0.4 and _lab_proj.linear_velocity.y > -1.0 and pos.y < lab_m["max_y"] - 2.0 and not lab_m.has("land_x"):
			lab_m["land_x"] = pos.x
			lab_m["land_z"] = pos.z
			lab_m["flight_s"] = _clock - _lab_fired
	if lab_m.has("land_x") and _clock - _lab_fired > lab_m["flight_s"] + 1.5 or _clock > 10.0:
		lab_m["blue_gnome_down"] = points[0]
		lab_m["end_x"] = _lab_proj.global_position.x if is_instance_valid(_lab_proj) else 999.0
		lab_report()
