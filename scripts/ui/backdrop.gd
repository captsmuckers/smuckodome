extends Node3D
## The menu's background: today's toy yard (the lobby's static build) with the neighbours playing in it.
## Kenney characters (scripts/looks.gd) do lobby things on a loop: shooting hoops, catch with a beach
## ball by the spawn, bouncing on the trampoline, floating on three balloons, a kart lap round the dirt
## oval, bowling, flipping burgers at the grill and posing at the mirror. The toys sit where the lobby
## spawns them (karts in the garage, the rack toys, balloons on the post, beanbags, cans, pins).
## A slow camera swings round the spawn from the street side, keeping the house in the back.
## Everything is scripted (no physics) and purely local; nothing here is networked.

const Build = preload("res://scripts/build.gd")
const Models = preload("res://scripts/models.gd")
const LobbyMode = preload("res://scripts/modes/lobby.gd")
const Lighting = preload("res://scripts/lighting.gd")
const Looks = preload("res://scripts/looks.gd")
const Yard = preload("res://scripts/lobby/yard.gd")
const Paintball = preload("res://scripts/modes/paintball.gd")
const Toys = preload("res://scripts/lobby/toys.gd")

const BODY_H := 1.7            # player.gd: the characters are fitted to this height
const FOCUS := Vector3(-1.0, 0.8, 7.0)   # just past the spawn, between the beach-ball pair
const CAM_R := 17.0            # swing radius round FOCUS
const CAM_H := 6.5
const SWING := 1.0             # radians each side of straight-on (from the street, looking at the house)
const SHIFT := 0.42            # tan of how far right the camera looks past FOCUS: the menu card covers the
                               # right half, so the yard's middle sits in the open left half of the screen
const KART_LOOP := Vector2(6.3, 7.6)   # the kart's lap round the tyre island (x, z radii)
const HOOP_T := 3.4            # one hoops cycle (shoot, drop, roll back, pick up)
const CATCH_T := 1.6           # one beach-ball throw
const BOWL_T := 7.0            # one bowling cycle

var cam: Camera3D
var _t := 0.0
var _people := {}      # role -> {"node": Node3D, "anim": AnimationPlayer, "cur": String}
var _bball: Node3D     # basketball
var _beach: Node3D     # beach ball
var _bowl: Node3D      # bowling ball
var _pins: Array = []  # [node, home]
var _kart: Node3D
var _floaty: Node3D    # the balloon rider and her balloons
var _shot_t := -1.0    # (screenshots: --menu-t=S jumps the clock)


func _ready() -> void:
	# Same sky / sun / grade as the game (scripts/lighting.gd), lobby tweaks included.
	Lighting.setup(self)
	Lighting.for_mode(get_tree(), "lobby")
	cam = Camera3D.new()
	cam.fov = 50
	add_child(cam)
	cam.current = true
	# The lobby yard itself (static geometry only).
	var yard = LobbyMode.new()
	add_child(yard)
	yard.build_static()
	# The yard's giant title sign would peek out behind the menu card; the menu has its own logo.
	for c in yard.get_children():
		if c is Label3D and (c as Label3D).font_size >= 64:
			c.visible = false
	_toys()
	_cast()
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--menu-t="):
			_t = float(a.substr(9))
	_step(0.0)


# ------------------------------------------------------------------ the toys, where the lobby keeps them

func _toys() -> void:
	# Karts and the old joyride vehicles in the garage bays (bay 0 is out on the track).
	for i in range(1, 4):
		var lk: Array = Toys.KART_LOOKS[i]
		_kart_model(self, lk[0], Vector3(Yard.BAY_X[i], 0, Yard.GARAGE.z), 0.0)
	Build.model(self, "car/tractor", Vector3(Yard.BAY_X[6], 0, Yard.GARAGE.z), Vector3(1.1, 0, 1.7), 180.0, true)
	Build.model(self, "furniture/chairDesk", Vector3(Yard.BAY_X[5], 0, Yard.GARAGE.z), Vector3(0, 1.2, 0), 180.0)
	Build.model(self, "furniture/bathtub", Vector3(-11.5, 0, 23.0), Vector3(0, 0.9, 0), 90.0)
	# The toy rack: paint markers, the foam rocket launcher, the leaf blower, frisbees.
	var top := Yard.RACK + Vector3(0, Yard.BENCH_H + 0.05, 0.15)
	for i in 2:
		_parts(Paintball._marker_parts([Color(1, 0.4, 0.75), Color(0.35, 0.9, 0.5)][i], true), top + Vector3(-2.9 + i * 0.9, 0.1, 0))
	_parts([{"shape": "cyl", "radius": 0.11, "height": 0.95, "rot": Vector3(90, 90, 0), "color": Color(0.35, 0.6, 0.3)},
		{"shape": "cyl", "radius": 0.12, "height": 0.08, "rot": Vector3(90, 90, 0), "offset": Vector3(-0.46, 0, 0), "color": Color(1, 0.55, 0.15)}],
		top + Vector3(-0.8, 0.12, 0))
	_parts([{"size": Vector3(0.3, 0.3, 0.4), "color": Color(0.95, 0.5, 0.1)},
		{"shape": "cyl", "radius": 0.07, "height": 0.7, "rot": Vector3(90, 0, 0), "offset": Vector3(0, -0.05, -0.5), "color": Color(0.25, 0.25, 0.27)}],
		top + Vector3(0.8, 0.16, 0))
	for i in 2:
		_parts([{"shape": "cyl", "radius": 0.28, "height": 0.05, "color": [Color(1, 0.3, 0.3), Color(0.3, 0.6, 1)][i]}], top + Vector3(2.0 + i * 0.75, 0.04, 0))
	# One balloon left on the post (the rider has the other three).
	_balloon(self, Yard.BALLOON_POST + Vector3(0.0, 2.1, -0.25), Toys.BALLOON_COLS[3])
	# Beanbags at the throw line, one on the cornhole board, cans on the plank.
	var cols := [Color(0.9, 0.3, 0.3), Color(0.3, 0.5, 0.9), Color(0.95, 0.75, 0.2), Color(0.4, 0.8, 0.4)]
	var xs := [-28.0, -26.5, -21.0, -19.5]
	for i in 3:
		_parts([{"size": Vector3(0.32, 0.12, 0.32), "color": cols[i]}], Vector3(xs[i], 0.06, Yard.THROW_LINE_Z + 0.8))
	_parts([{"size": Vector3(0.32, 0.12, 0.32), "color": cols[3]}], Yard.HOLE_BOARD + Vector3(0.2, Yard.BOARD_H + 0.06, 0.5))
	for i in Yard.CAN_N:
		Build.model(self, "food/soda-can", Vector3(Yard.CAN_PLANK.x - 1.0 + i * 0.5, Yard.CAN_PLANK.y, Yard.CAN_PLANK.z), Vector3(0, 0.22, 0))
	# A spare basketball under the hoop, the trash cans, the moving boxes.
	_parts([{"shape": "sphere", "radius": 0.19, "color": Color(0.95, 0.5, 0.15)}], Vector3(Yard.COURT.x + 1.5, 0.19, Yard.COURT.z + 3.5))
	for i in 3:
		Build.model(self, "furniture/trashcan", Vector3(-4 + i * 0.9, 0, 12), Vector3(0, 0.9, 0))
	for i in 6:
		Build.model(self, "furniture/cardboardBoxClosed", Vector3(16 + (i % 3) * 0.6, (i / 3) * 0.5, 4), Vector3(0.5, 0, 0), i * 13.0)
	# Bowling pins (they get knocked over and stood back up).
	const PIN_H := 0.56
	const PIN_R := 0.11
	for i in 3:
		for j in i + 1:
			var home := Vector3(Yard.LANE_X + (j - i * 0.5) * Yard.PIN_GAP, 0.06, Yard.PIN_Z - i * Yard.PIN_GAP * 0.87)
			var pin := _parts([
				{"shape": "cyl", "radius": PIN_R, "height": PIN_H, "offset": Vector3(0, PIN_H * 0.5, 0), "color": Color(0.97, 0.97, 0.95)},
				{"shape": "cyl", "radius": PIN_R + 0.005, "height": 0.05, "offset": Vector3(0, PIN_H * 0.5 + 0.12, 0), "color": Color(0.85, 0.15, 0.15)},
				{"shape": "sphere", "radius": PIN_R * 0.8, "offset": Vector3(0, PIN_H, 0), "color": Color(0.97, 0.97, 0.95)}], home)
			_pins.append([pin, home])
	# The moving balls.
	_bball = _parts([{"shape": "sphere", "radius": 0.19, "color": Color(0.95, 0.5, 0.15)}], Vector3.ZERO)
	_beach = _parts([{"shape": "sphere", "radius": 0.45, "color": Color(1, 0.3, 0.3)}], Vector3.ZERO)
	_bowl = _parts([{"shape": "sphere", "radius": 0.22, "color": Color(0.2, 0.25, 0.75)}], Vector3.ZERO)


## Prop-style parts on a plain node (visual only: no collision shapes).
func _parts(parts: Array, pos: Vector3) -> Node3D:
	var n := Node3D.new()
	add_child(n)
	var vis: Array = []
	for p in parts:
		var q: Dictionary = p.duplicate()
		q["nocol"] = true
		vis.append(q)
	Build.add_parts(n, vis)
	n.position = pos
	return n


func _balloon(parent: Node3D, pos: Vector3, c: Color) -> Node3D:
	var n := Node3D.new()
	parent.add_child(n)
	Build.add_parts(n, [{"shape": "sphere", "radius": 0.36, "color": c, "nocol": true},
		{"shape": "cyl", "radius": 0.012, "height": 1.3, "offset": Vector3(0, -1.0, 0), "color": Color(0.95, 0.95, 0.95), "nocol": true}])
	n.position = pos
	return n


## A kart the way vehicle.gd draws one: the Kenney model stretched over the 1.2 x 1.9 m body, forward -Z.
func _kart_model(parent: Node3D, model: String, pos: Vector3, yaw: float) -> Node3D:
	var k := Node3D.new()
	parent.add_child(k)
	k.position = pos
	k.rotation.y = deg_to_rad(yaw)
	if Models.place(k, model, Vector3.ZERO, Vector3(1.64, 0.57, 2.34), 180.0, true) == null:
		Build.add_parts(k, [{"size": Vector3(1.2, 0.35, 1.9), "offset": Vector3(0, 0.4, 0), "color": Color(0.9, 0.3, 0.2), "nocol": true}])
	return k


# ------------------------------------------------------------------ the neighbours

func _person(role: String, look: String, parent: Node3D, pos: Vector3, yaw := 0.0) -> Node3D:
	var holder := Models.place(parent, "characters/" + look, pos, Vector3(0, BODY_H, 0), yaw)
	if holder == null:
		return null
	holder.scale = Looks.build_of(look)
	var ap: AnimationPlayer = null
	var aps := holder.find_children("*", "AnimationPlayer", true, false)
	if not aps.is_empty():
		ap = aps[0]
		for n in ["idle", "walk", "sprint", "sit", "drive", "fall", "holding-both"]:
			if ap.has_animation(n):
				ap.get_animation(n).loop_mode = Animation.LOOP_LINEAR
	_people[role] = {"node": holder, "anim": ap, "cur": ""}
	_play(role, "idle")
	return holder


## Play an animation on one person (restarts it if again is set, e.g. the next throw).
func _play(role: String, n: String, again := false, speed := 1.0) -> void:
	var p: Dictionary = _people.get(role, {})
	if p.is_empty() or p.anim == null or not (p.anim as AnimationPlayer).has_animation(n):
		return
	if p.cur == n and not again:
		return
	p.cur = n
	var ap: AnimationPlayer = p.anim
	ap.speed_scale = speed
	ap.play(n, 0.15)
	if again:
		ap.seek(0.0, true)


## Yaw (degrees) that turns a model (it faces +Z) toward a point.
static func _face(from: Vector3, to: Vector3) -> float:
	var d := to - from
	return rad_to_deg(atan2(d.x, d.z))


func _cast() -> void:
	var L := Looks.LIST
	# Hoops: a shooter on the free-throw spot facing the hoop.
	var shoot := Vector3(Yard.HOOP.x - 0.6, 0, Yard.HOOP.z + 5.2)
	_person("hoops", L[4][0], self, shoot, _face(shoot, Yard.HOOP))
	# Catch with the beach ball, just past the spawn.
	_person("catch_a", L[1][0], self, Vector3(-3.6, 0, 7.0), _face(Vector3(-3.6, 0, 7.0), Vector3(3.2, 0, 9.0)))
	_person("catch_b", L[8][0], self, Vector3(3.2, 0, 9.0), _face(Vector3(3.2, 0, 9.0), Vector3(-3.6, 0, 7.0)))
	# Trampoline.
	_person("tramp", L[6][0], self, Yard.TRAMP + Vector3(0, Yard.TRAMP_TOP, 0), 20.0)
	# Balloon rider: three balloons over her head, drifting above the rack.
	_floaty = Node3D.new()
	add_child(_floaty)
	_person("floaty", L[7][0], _floaty, Vector3.ZERO, 200.0)
	for i in 3:
		_balloon(_floaty, Vector3(-0.35 + i * 0.35, BODY_H + 1.35 + (0.25 if i == 1 else 0.0), 0.1 * i), Toys.BALLOON_COLS[i])
	# Kart lap (the first garage kart).
	_kart = _kart_model(self, Toys.KART_LOOKS[0][0], Yard.TRACK, 0.0)
	_person("kart", L[2][0], _kart, Vector3(0, 0.12, 0.15), 180.0)
	_play("kart", "drive")
	# Bowling, from the south end of the lane.
	var bowl_at := Vector3(Yard.LANE_X - 0.35, 0, Yard.FOUL_Z + 0.8)
	_person("bowl", L[10][0], self, bowl_at, 180.0)
	# The grill (Uncle Rick's spot) and someone keeping him company.
	_person("grill", L[11][0], self, Vector3(-12, 0, 7.0), 180.0)
	_person("chat", L[3][0], self, Vector3(-13.4, 0, 7.6), _face(Vector3(-13.4, 0, 7.6), Vector3(-12, 0, 7.0)))
	# Mirror: trying on a look.
	_person("mirror", L[5][0], self, LobbyMode.WARDROBE + Vector3(0.6, 0, 0.3), 160.0)


# ------------------------------------------------------------------ the loop

func _process(dt: float) -> void:
	_t += dt
	_step(dt)


func _step(_dt: float) -> void:
	var t := _t
	_place_cam(t)
	_hoops(t)
	_catch(t)
	_tramp(t)
	_float(t)
	_lap(t)
	_bowling(t)
	_idle_loops(t)


func _place_cam(t: float) -> void:
	var a := sin(t * 0.045 + 0.4) * SWING
	cam.global_position = FOCUS + Vector3(sin(a) * CAM_R, CAM_H + sin(t * 0.11) * 0.5, cos(a) * CAM_R)
	var to := FOCUS - cam.global_position
	var right := Vector3(-to.z, 0, to.x).normalized()   # (to the right of the view, on the ground)
	cam.look_at(FOCUS + right * Vector2(to.x, to.z).length() * SHIFT, Vector3.UP)


## Point on a throw arc from a to b, peak h above the higher end, at f in 0..1.
static func _arc(a: Vector3, b: Vector3, h: float, f: float) -> Vector3:
	var p := a.lerp(b, f)
	p.y += 4.0 * h * f * (1.0 - f)
	return p


func _hoops(t: float) -> void:
	var p: Dictionary = _people.get("hoops", {})
	if p.is_empty():
		return
	var at: Vector3 = (p.node as Node3D).position
	var hands := at + Vector3(0, 1.9, 0) + (Yard.HOOP - at).normalized() * Vector3(0.35, 0, 0.35)
	var rim := Yard.HOOP + Vector3(0, 0.25, 0)
	var floor_at := Vector3(Yard.HOOP.x, 0.19, Yard.HOOP.z + 0.9)
	var f := fmod(t, HOOP_T)
	if f < 1.0:   # the shot
		_play("hoops", "jump")
		_bball.position = _arc(hands, rim, 1.6, f)
	elif f < 1.5:   # swish, down to the floor
		_play("hoops", "idle")
		_bball.position = rim.lerp(floor_at, (f - 1.0) / 0.5)
	elif f < 2.8:   # bounces back out to the shooter
		var g := (f - 1.5) / 1.3
		var feet := at + Vector3(0, 0.19, 0) + (Yard.HOOP - at).normalized() * Vector3(0.5, 0, 0.5)
		_bball.position = floor_at.lerp(feet, g)
		_bball.position.y += absf(sin(g * PI * 3.0)) * 0.9 * (1.0 - g)
		if f > 2.4:
			_play("hoops", "pick-up")
	else:   # in hand again
		_play("hoops", "holding-both")
		_bball.position = hands


func _catch(t: float) -> void:
	var pa: Dictionary = _people.get("catch_a", {})
	var pb: Dictionary = _people.get("catch_b", {})
	if pa.is_empty() or pb.is_empty():
		return
	var leg := int(t / CATCH_T)
	var f := fmod(t, CATCH_T) / CATCH_T
	var a: Vector3 = (pa.node as Node3D).position + Vector3(0, 1.5, 0)
	var b: Vector3 = (pb.node as Node3D).position + Vector3(0, 1.5, 0)
	var from := a if leg % 2 == 0 else b
	var to := b if leg % 2 == 0 else a
	_beach.position = _arc(from, to, 2.2, f)
	_beach.rotation = Vector3(t * 3.0, t * 1.3, 0)
	var thrower := "catch_a" if leg % 2 == 0 else "catch_b"
	var catcher := "catch_b" if leg % 2 == 0 else "catch_a"
	_play(thrower, "interact-right" if f < 0.35 else "idle")
	_play(catcher, "holding-both" if f > 0.75 else "idle")


func _tramp(t: float) -> void:
	var p: Dictionary = _people.get("tramp", {})
	if p.is_empty():
		return
	const PERIOD := 1.25
	var f := fmod(t, PERIOD) / PERIOD
	(p.node as Node3D).position.y = Yard.TRAMP_TOP + 4.0 * 2.2 * f * (1.0 - f)
	(p.node as Node3D).rotation.y = deg_to_rad(20.0 + floorf(t / PERIOD) * 35.0)
	_play("tramp", "jump" if f < 0.5 else "fall")


func _float(t: float) -> void:
	if _floaty == null:
		return
	_floaty.position = Yard.BALLOON_POST + Vector3(1.6 + sin(t * 0.21) * 1.2, 2.6 + sin(t * 0.37) * 0.9, 1.8 + cos(t * 0.17) * 0.8)
	_floaty.rotation.y = sin(t * 0.25) * 0.9
	_play("floaty", "fall", false, 0.4)


func _lap(t: float) -> void:
	if _kart == null:
		return
	var a := t * 0.55
	var c := Yard.TRACK
	_kart.position = c + Vector3(cos(a) * KART_LOOP.x, 0, sin(a) * KART_LOOP.y)
	var vel := Vector3(-sin(a) * KART_LOOP.x, 0, cos(a) * KART_LOOP.y)
	_kart.rotation.y = atan2(-vel.x, -vel.z)   # forward is -Z
	_kart.rotation.z = -0.06   # a little lean into the turn


func _bowling(t: float) -> void:
	var p: Dictionary = _people.get("bowl", {})
	if p.is_empty():
		return
	var at: Vector3 = (p.node as Node3D).position
	var start := at + Vector3(0.35, 0.22, -0.7)
	var head := Vector3(Yard.LANE_X, 0.22, Yard.PIN_Z + 0.2)
	var f := fmod(t, BOWL_T)
	if f < 0.8:   # wind-up, ball in hand
		_play("bowl", "attack-swing")
		_bowl.position = at + Vector3(0.3, 0.9, 0.2)
		_bowl.visible = true
	elif f < 3.4:   # down the lane
		_play("bowl", "idle")
		_bowl.position = start.lerp(head + Vector3(0, 0, -1.4), (f - 0.8) / 2.6)
		_bowl.rotation.x -= 0.25
	else:
		_bowl.visible = false
		if f > 4.2 and f < 5.2:
			_play("bowl", "emote-yes")
		elif f >= 5.2:
			_play("bowl", "idle")
	# Pins: knocked over when the ball gets there, stood back up before the next ball.
	var hit := f > 3.15 and f < BOWL_T - 0.6
	for i in _pins.size():
		var pin: Node3D = _pins[i][0]
		var home: Vector3 = _pins[i][1]
		if hit:
			var k := clampf((f - 3.15) * 5.0, 0.0, 1.0)
			var dir := Vector3(sin(i * 2.1) * 0.6, 0, -1.0).normalized()
			pin.position = home + dir * (0.25 + 0.12 * i) * k
			pin.rotation = Vector3(-1.45 * k, i * 0.9, 0)
		else:
			pin.position = home
			pin.rotation = Vector3.ZERO


func _idle_loops(t: float) -> void:
	# Grill: the flip every couple of seconds. Chat: a nod now and then. Mirror: a pose.
	_play("grill", "interact-right" if fmod(t, 2.4) < 1.0 else "idle")
	_play("chat", "emote-yes" if fmod(t + 1.0, 6.0) < 1.6 else "idle")
	_play("mirror", "emote-yes" if fmod(t, 5.0) < 1.8 else "idle")
