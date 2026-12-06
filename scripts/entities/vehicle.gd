extends RigidBody3D
## Drivable junk: shopping carts, ride-on mowers, office chairs, bathtubs, tow trucks.
## Arcade handling: the vehicle turns toward where the stick points and drives that way
## (no tank controls, since the camera is fixed). Jump = boost, Slap = vehicle action, Use = get out.
## Hard hits eject the driver.

const Audio = preload("res://scripts/audio.gd")
const Build = preload("res://scripts/build.gd")

const PRESETS := {
	"cart": {
		"mass": 40.0, "speed": 9.0, "accel": 6.0, "turn": 3.4, "grip": 5.0, "ride_h": 0.55,
		"seat": Vector3(0, 1.05, 0.35),
		"parts": [
			{"size": Vector3(0.9, 0.55, 1.3), "offset": Vector3(0, 0.25, 0), "color": Color(0.75, 0.78, 0.8)},
			{"size": Vector3(0.9, 0.05, 1.3), "offset": Vector3(0, -0.25, 0), "color": Color(0.5, 0.5, 0.55), "nocol": true},
			{"size": Vector3(0.9, 0.06, 0.06), "offset": Vector3(0, 0.7, 0.75), "color": Color(0.9, 0.2, 0.2), "nocol": true},
			{"shape": "sphere", "radius": 0.12, "offset": Vector3(-0.38, -0.42, -0.55), "color": Color(0.1, 0.1, 0.1)},
			{"shape": "sphere", "radius": 0.12, "offset": Vector3(0.38, -0.42, -0.55), "color": Color(0.1, 0.1, 0.1)},
			{"shape": "sphere", "radius": 0.12, "offset": Vector3(-0.38, -0.42, 0.55), "color": Color(0.1, 0.1, 0.1)},
			{"shape": "sphere", "radius": 0.12, "offset": Vector3(0.38, -0.42, 0.55), "color": Color(0.1, 0.1, 0.1)},
		],
	},
	"kart": {
		"mass": 60.0, "speed": 13.5, "accel": 4.5, "turn": 2.7, "grip": 7.0, "ride_h": 0.42,
		"seat": Vector3(0, 0.55, 0.15),
		"parts": [
			{"size": Vector3(1.2, 0.35, 1.9), "offset": Vector3(0, -0.02, 0), "color": Color(0.9, 0.3, 0.2)},
			{"shape": "sphere", "radius": 0.22, "offset": Vector3(-0.55, -0.2, -0.7), "color": Color(0.1, 0.1, 0.1)},
			{"shape": "sphere", "radius": 0.22, "offset": Vector3(0.55, -0.2, -0.7), "color": Color(0.1, 0.1, 0.1)},
			{"shape": "sphere", "radius": 0.22, "offset": Vector3(-0.55, -0.2, 0.7), "color": Color(0.1, 0.1, 0.1)},
			{"shape": "sphere", "radius": 0.22, "offset": Vector3(0.55, -0.2, 0.7), "color": Color(0.1, 0.1, 0.1)},
		],
	},
	"mower": {
		"mass": 120.0, "speed": 5.5, "accel": 4.0, "turn": 2.4, "grip": 8.0, "ride_h": 0.5,
		"seat": Vector3(0, 0.95, 0.25),
		"parts": [
			{"size": Vector3(1.1, 0.5, 1.7), "offset": Vector3(0, 0.1, 0), "color": Color(0.2, 0.55, 0.2)},
			{"size": Vector3(0.6, 0.35, 0.6), "offset": Vector3(0, 0.45, -0.45), "color": Color(0.85, 0.75, 0.2), "nocol": true},
			{"shape": "sphere", "radius": 0.28, "offset": Vector3(-0.5, -0.25, 0.55), "color": Color(0.1, 0.1, 0.1)},
			{"shape": "sphere", "radius": 0.28, "offset": Vector3(0.5, -0.25, 0.55), "color": Color(0.1, 0.1, 0.1)},
			{"shape": "sphere", "radius": 0.18, "offset": Vector3(-0.45, -0.35, -0.6), "color": Color(0.1, 0.1, 0.1)},
			{"shape": "sphere", "radius": 0.18, "offset": Vector3(0.45, -0.35, -0.6), "color": Color(0.1, 0.1, 0.1)},
		],
	},
	"chair": {
		"mass": 15.0, "speed": 7.5, "accel": 5.0, "turn": 6.0, "grip": 1.5, "ride_h": 0.45,
		"seat": Vector3(0, 0.85, 0.05),
		"parts": [
			{"shape": "cyl", "radius": 0.35, "height": 0.12, "offset": Vector3(0, 0.15, 0), "color": Color(0.15, 0.15, 0.18)},
			{"size": Vector3(0.6, 0.6, 0.1), "offset": Vector3(0, 0.5, 0.3), "color": Color(0.15, 0.15, 0.18), "nocol": true},
			{"shape": "cyl", "radius": 0.05, "height": 0.4, "offset": Vector3(0, -0.1, 0), "color": Color(0.5, 0.5, 0.5), "nocol": true},
			{"shape": "sphere", "radius": 0.1, "offset": Vector3(0, -0.33, 0), "color": Color(0.1, 0.1, 0.1)},
		],
	},
	"tub": {
		"mass": 90.0, "speed": 7.0, "accel": 4.5, "turn": 2.8, "grip": 3.0, "ride_h": 0.55,
		"seat": Vector3(0, 0.85, 0.1),
		"parts": [
			{"size": Vector3(0.9, 0.55, 1.7), "offset": Vector3(0, 0.15, 0), "color": Color(0.96, 0.96, 0.98)},
			{"size": Vector3(0.7, 0.05, 1.5), "offset": Vector3(0, 0.43, 0), "color": Color(0.5, 0.75, 1.0, 0.8), "nocol": true},
			{"shape": "sphere", "radius": 0.12, "offset": Vector3(-0.35, -0.35, -0.7), "color": Color(0.8, 0.7, 0.2)},
			{"shape": "sphere", "radius": 0.12, "offset": Vector3(0.35, -0.35, -0.7), "color": Color(0.8, 0.7, 0.2)},
			{"shape": "sphere", "radius": 0.12, "offset": Vector3(-0.35, -0.35, 0.7), "color": Color(0.8, 0.7, 0.2)},
			{"shape": "sphere", "radius": 0.12, "offset": Vector3(0.35, -0.35, 0.7), "color": Color(0.8, 0.7, 0.2)},
		],
	},
	"hottub": {
		"mass": 160.0, "speed": 7.5, "accel": 4.0, "turn": 2.6, "grip": 4.0, "ride_h": 0.6,
		"coast": true, "damp": 0.3, "paddle": 0.6, "friction": 0.12,
		"seat": Vector3(-0.5, 1.0, -0.5),
		"seats": [Vector3(0.5, 1.0, -0.5), Vector3(-0.5, 1.0, 0.5), Vector3(0.5, 1.0, 0.5)],
		"parts": [
			{"size": Vector3(2.2, 0.3, 2.2), "offset": Vector3(0, -0.1, 0), "color": Color(0.55, 0.38, 0.25)},
			{"size": Vector3(2.2, 0.7, 0.2), "offset": Vector3(0, 0.4, -1.0), "color": Color(0.55, 0.38, 0.25)},
			{"size": Vector3(2.2, 0.7, 0.2), "offset": Vector3(0, 0.4, 1.0), "color": Color(0.55, 0.38, 0.25)},
			{"size": Vector3(0.2, 0.7, 1.8), "offset": Vector3(-1.0, 0.4, 0), "color": Color(0.55, 0.38, 0.25)},
			{"size": Vector3(0.2, 0.7, 1.8), "offset": Vector3(1.0, 0.4, 0), "color": Color(0.55, 0.38, 0.25)},
			{"size": Vector3(1.8, 0.05, 1.8), "offset": Vector3(0, 0.55, 0), "color": Color(0.4, 0.8, 1.0, 0.7), "nocol": true},
			{"shape": "sphere", "radius": 0.3, "offset": Vector3(-0.85, -0.3, -0.85), "color": Color(0.1, 0.1, 0.1)},
			{"shape": "sphere", "radius": 0.3, "offset": Vector3(0.85, -0.3, -0.85), "color": Color(0.1, 0.1, 0.1)},
			{"shape": "sphere", "radius": 0.3, "offset": Vector3(-0.85, -0.3, 0.85), "color": Color(0.1, 0.1, 0.1)},
			{"shape": "sphere", "radius": 0.3, "offset": Vector3(0.85, -0.3, 0.85), "color": Color(0.1, 0.1, 0.1)},
		],
	},
	"movingtruck": {
		"mass": 900.0, "speed": 8.0, "accel": 2.0, "turn": 1.25, "grip": 10.0, "ride_h": 1.0,
		"seat": Vector3(-0.6, 1.25, -3.1),
		"seats": [Vector3(0.6, 1.25, -3.1)],
		"parts": [
			{"size": Vector3(3.0, 0.25, 6.0), "offset": Vector3(0, 0.0, 1.0), "color": Color(0.85, 0.85, 0.85)},
			{"size": Vector3(3.0, 1.7, 2.2), "offset": Vector3(0, 0.75, -3.1), "color": Color(0.95, 0.95, 0.95)},
			{"size": Vector3(0.2, 1.1, 6.0), "offset": Vector3(-1.5, 0.65, 1.0), "color": Color(0.95, 0.95, 0.95)},
			{"size": Vector3(0.2, 1.1, 6.0), "offset": Vector3(1.5, 0.65, 1.0), "color": Color(0.95, 0.95, 0.95)},
			{"size": Vector3(3.0, 1.1, 0.2), "offset": Vector3(0, 0.65, -1.95), "color": Color(0.95, 0.95, 0.95)},
			{"size": Vector3(3.0, 0.35, 0.15), "offset": Vector3(0, 0.3, 3.95), "color": Color(0.4, 0.4, 0.42)},
			{"size": Vector3(2.8, 0.6, 0.05), "offset": Vector3(0, 1.15, -4.22), "color": Color(0.5, 0.75, 0.95), "nocol": true},
			{"shape": "sphere", "radius": 0.5, "offset": Vector3(-1.3, -0.5, -3.0), "color": Color(0.1, 0.1, 0.1)},
			{"shape": "sphere", "radius": 0.5, "offset": Vector3(1.3, -0.5, -3.0), "color": Color(0.1, 0.1, 0.1)},
			{"shape": "sphere", "radius": 0.5, "offset": Vector3(-1.3, -0.5, 0.6), "color": Color(0.1, 0.1, 0.1)},
			{"shape": "sphere", "radius": 0.5, "offset": Vector3(1.3, -0.5, 0.6), "color": Color(0.1, 0.1, 0.1)},
			{"shape": "sphere", "radius": 0.5, "offset": Vector3(-1.3, -0.5, 3.2), "color": Color(0.1, 0.1, 0.1)},
			{"shape": "sphere", "radius": 0.5, "offset": Vector3(1.3, -0.5, 3.2), "color": Color(0.1, 0.1, 0.1)},
		],
	},
	# Yoga ball (games/bumper): the mode drives it through vehicle_step(), this only sets the body up.
	"ball": {
		"mass": 30.0, "speed": 8.0, "accel": 16.0, "turn": 0.0, "grip": 0.0, "ride_h": 0.8,
		"friction": 0.9, "bounce": 0.35, "damp": 0.12,
		"seat": Vector3(0, 1.45, 0),
		"parts": [
			{"shape": "sphere", "radius": 0.8, "color": Color(0.9, 0.4, 0.6)},
			{"shape": "cyl", "radius": 0.805, "height": 0.08, "offset": Vector3.ZERO, "color": Color(1, 1, 1), "nocol": true},
		],
	},
	"towtruck": {
		"mass": 400.0, "speed": 7.0, "accel": 3.5, "turn": 1.8, "grip": 9.0, "ride_h": 0.7,
		"seat": Vector3(0, 1.55, -0.6),
		"parts": [
			{"size": Vector3(1.8, 0.8, 3.6), "offset": Vector3(0, 0.2, 0), "color": Color(0.9, 0.55, 0.1)},
			{"size": Vector3(1.7, 0.8, 1.2), "offset": Vector3(0, 0.9, -0.8), "color": Color(0.9, 0.55, 0.1)},
			{"size": Vector3(0.2, 1.2, 0.2), "offset": Vector3(0, 1.0, 1.4), "color": Color(0.3, 0.3, 0.3), "nocol": true},
			{"shape": "sphere", "radius": 0.4, "offset": Vector3(-0.8, -0.3, -1.2), "color": Color(0.1, 0.1, 0.1)},
			{"shape": "sphere", "radius": 0.4, "offset": Vector3(0.8, -0.3, -1.2), "color": Color(0.1, 0.1, 0.1)},
			{"shape": "sphere", "radius": 0.4, "offset": Vector3(-0.8, -0.3, 1.2), "color": Color(0.1, 0.1, 0.1)},
			{"shape": "sphere", "radius": 0.4, "offset": Vector3(0.8, -0.3, 1.2), "color": Color(0.1, 0.1, 0.1)},
		],
	},
}

var game
var eid := 0
var puppet := false
var net_sync := true
var net_flags := 0

var kind := "cart"
var locked := false   # server: a mode can park it (Moving Day while loading)
var driver = null
var top_speed := 9.0
var accel := 6.0
var turn_rate := 3.4
var grip := 5.0
var ride_h := 0.55
var seat := Vector3.ZERO
var seats: Array = []       # passenger seat offsets
var passengers: Array = []  # player or null per passenger seat
var _paddle_t := {}         # peer -> time of last paddle
var _shove_cd := 0.0
var _clock := 0.0
var coast := false    # engine never brakes: downhill and paddling build real speed
var paddle_k := 1.0
var radius := 1.0
var boost_t := 0.0
var boost_cd := 0.0
var action_cd := 0.0
var last_v := Vector3.ZERO
var prev_buttons := 0
var data := {}
var _tgt_pos := Vector3.ZERO
var _tgt_rot := Quaternion.IDENTITY
# Sound (every peer with audio): crashes from how the drawn body's speed changes, an engine / rattle loop.
var _snd_pos := Vector3.INF
var _snd_v := Vector3.ZERO
var _snd_cd := 0.0
var _snd_spd := 0.0
var _eng: AudioStreamPlayer3D = null
var _eng_tried := false

## Crash sound per kind (kart: the kart mode plays its own hits) and the loop: [event, idle dB, full dB,
## pitch at rest, pitch at top speed, needs a driver]. Hot tubs, chairs and yoga balls have no loop.
const CRASH := {"cart": "veh_crash_cart", "mower": "veh_crash_metal", "movingtruck": "veh_crash_metal",
	"towtruck": "veh_crash_metal", "tub": "veh_crash_tub", "hottub": "veh_crash_wood", "ball": "veh_bump_ball",
	"chair": "veh_crash_cart"}
const LOOP := {"mower": ["veh_engine_small", -17.0, -9.0, 0.8, 1.5, true],
	"movingtruck": ["veh_engine_big", -15.0, -7.0, 0.75, 1.35, true],
	"towtruck": ["veh_engine_big", -16.0, -8.0, 0.85, 1.45, true],
	"cart": ["veh_rattle", -40.0, -10.0, 0.8, 1.3, false],
	"tub": ["veh_rattle", -40.0, -13.0, 0.6, 0.95, false]}


## Kenney models drawn over each vehicle's physics shapes: [model, yaw]
const LOOKS := {"mower": ["car/tractor", 180.0], "chair": ["furniture/chairDesk", 180.0],
	"tub": ["furniture/bathtub", 90.0], "hottub": ["furniture/bathtub", 90.0], "towtruck": ["car/truck", 180.0],
	"kart": ["car/kart-oodi", 180.0]}
const Models = preload("res://scripts/models.gd")


func _use_model(meshes: Array) -> void:
	if not LOOKS.has(kind) or meshes.is_empty():
		return
	var box := AABB()
	var first := true
	for mi in meshes:
		var m := mi as MeshInstance3D
		var b := m.transform * m.get_aabb()
		box = b if first else box.merge(b)
		first = false
	var yaw: float = LOOKS[kind][1]
	var fit := box.size
	if absf(fmod(yaw, 180.0)) > 45.0:
		fit = Vector3(fit.z, fit.y, fit.x)
	# data "model_len": the model keeps its own proportions, scaled to this length (the kart mode's go-kart:
	# stretching it over the physics box squashed it flat). data "tint": [material names] take the colour.
	# data "model_yaw" turns it (default LOOKS).
	var mname := str(data.get("model", LOOKS[kind][0]))
	var uniform := float(data.get("model_len", 0.0)) > 0.0
	if uniform:
		yaw = float(data.get("model_yaw", yaw))
		var sz := Models.size_of(mname)
		fit = Vector3(float(data.model_len), 0, 0) if sz.x >= sz.z else Vector3(0, 0, float(data.model_len))
	var holder := Models.place(self, mname, Vector3(box.get_center().x, box.position.y, box.get_center().z), fit, yaw, not uniform)
	if holder != null:
		for mi in meshes:
			mi.visible = false
		if data.has("tint") and data.has("color"):
			Models.tint(holder, data.tint, data.color)


## Dark sphere wheels on code-built vehicles -> Kenney tyres (visual only; the sphere stays the physics).
func _tyres(parts: Array, meshes: Array) -> void:
	for i in mini(parts.size(), meshes.size()):
		var p: Dictionary = parts[i]
		var mi := meshes[i] as MeshInstance3D
		if p.get("shape", "box") != "sphere" or not mi.visible or (p.get("color", Color.WHITE) as Color).v > 0.2:
			continue
		var r := float(p["radius"])
		if Models.place(self, "car/debris-tire", p.get("offset", Vector3.ZERO) - Vector3(0, r, 0), Vector3(0, r * 2.0, 0)) != null:
			mi.visible = false


func setup(d: Dictionary) -> void:
	data = d
	kind = d.get("kind", "cart")
	var p: Dictionary = PRESETS[kind]
	mass = p["mass"] * float(d.get("mass_mult", 1.0))
	top_speed = p["speed"]
	accel = p["accel"]
	turn_rate = p["turn"]
	grip = p["grip"]
	ride_h = p["ride_h"]
	seat = p["seat"]
	seats = p.get("seats", [])
	coast = p.get("coast", false)
	paddle_k = p.get("paddle", 1.0)
	linear_damp = p.get("damp", 0.0)
	passengers.resize(seats.size())
	passengers.fill(null)
	can_sleep = false
	angular_damp = 1.5
	var pm := PhysicsMaterial.new()
	pm.friction = p.get("friction", 0.35)
	pm.bounce = p.get("bounce", 0.1)
	physics_material_override = pm
	var parts: Array = p["parts"].duplicate(true)
	if d.has("color"):
		parts[0]["color"] = d["color"]
	var meshes := Build.add_parts(self, parts, not Net.dedicated)
	radius = Build.parts_radius(parts)
	set_meta("is_vehicle", true)
	if not Net.dedicated and not d.get("plain", false):
		_use_model(meshes)
		_tyres(parts, meshes)
	# Optional extras a mode can ask for (Hot Tub Rally: a team flag + a "RED" tag over the tub).
	if not Net.dedicated and d.has("deco"):
		Build.add_parts(self, d["deco"], true)
	if not Net.dedicated and d.has("tag"):
		var l := Build.label(self, str(d["tag"]), Vector3(0, float(d.get("tag_h", 2.6)), 0), 90, d.get("color", Color.WHITE).lightened(0.3))
		l.no_depth_test = true
		l.fixed_size = true   # a small constant-size team tag (the team flag on the tub does the rest)
		l.pixel_size = 0.0011
		l.font_size = 40
		l.outline_size = 12


func make_puppet() -> void:
	freeze_mode = RigidBody3D.FREEZE_MODE_KINEMATIC
	freeze = true
	collision_layer = 0
	collision_mask = 0
	_tgt_pos = global_position
	_tgt_rot = global_basis.get_rotation_quaternion()


func net_apply(p: Vector3, q: Quaternion, fl: int) -> void:
	_tgt_pos = p
	_tgt_rot = q
	net_flags = fl


func enter(p) -> bool:
	if driver == null and not data.get("no_drive", false):
		driver = p
		p.seat_in(self)
		prev_buttons = int(game.inputs.get(p.peer_id, {}).get("b", 0))
		return true
	var i := free_seat()
	if i < 0:
		return false
	passengers[i] = p
	p.seat_in(self)
	return true


func free_seat() -> int:
	for i in passengers.size():
		if passengers[i] == null or not is_instance_valid(passengers[i]):
			return i
	return -1


func crew() -> Array:
	var out: Array = []
	if driver != null and is_instance_valid(driver):
		out.append(driver)
	for q in passengers:
		if q != null and is_instance_valid(q):
			out.append(q)
	return out


## Take one rider out (driver or passenger).
func remove(p, fling: bool) -> void:
	if p == driver:
		driver = null
	else:
		var i := passengers.find(p)
		if i < 0:
			return
		passengers[i] = null
	if is_instance_valid(p):
		p.unseat(fling)


## Forget a rider without moving them (they were despawned or respawned).
func forget(p) -> void:
	if p == driver:
		driver = null
	var i := passengers.find(p)
	if i >= 0:
		passengers[i] = null


func eject(fling: bool) -> void:
	if driver != null:
		remove(driver, fling)


func eject_all(fling: bool) -> void:
	for q in crew():
		remove(q, fling)


func seat_of(p) -> Vector3:
	if p == driver:
		return seat
	var i := passengers.find(p)
	return seats[i] if i >= 0 else seat


## Where a rider lands when they get out: beside their own seat.
func exit_point(p) -> Vector3:
	var s0 := seat_of(p)
	var side := Vector3(signf(s0.x) if absf(s0.x) > 0.05 else 1.0, 0, 0)
	return global_transform * (Vector3(s0.x, 0, s0.z) + side * (radius * 0.6 + 0.4) + Vector3.UP * 0.8)


## Passenger Slap: shove the nearest crewmate overboard.
func shove(p) -> void:
	if _shove_cd > 0.0:
		return
	var me := global_transform * seat_of(p)
	var best = null
	var bd := 1e9
	for q in crew():
		if q == p:
			continue
		var d := me.distance_to(global_transform * seat_of(q))
		if d < bd:
			bd = d
			best = q
	if best == null:
		return
	_shove_cd = 0.5
	remove(best, true)
	game.fx("poof", best.global_position, 0.6)
	game.mode.on_shove(p, best)


## Passenger Jump: paddle. Crewmates paddling in sync push much harder.
func paddle(p) -> void:
	var last: float = _paddle_t.get(p.peer_id, -10.0)
	if _clock - last < 0.35:
		return
	_paddle_t[p.peer_id] = _clock
	var synced := 0
	for q in crew():
		if q != p and _clock - float(_paddle_t.get(q.peer_id, -10.0)) < 0.3:
			synced += 1
	var fwd := -global_basis.z
	fwd.y = 0.0
	var k := paddle_k * (1.0 + synced * 0.8)
	apply_central_impulse(fwd.normalized() * k * mass)
	game.fx("splash", global_transform * seat_of(p) + Vector3.DOWN * 0.3, 0.3 + synced * 0.2)
	game.mode.on_paddle(p, self, synced)


## Slap while driving: a ramming lunge for carts/tubs, a big honk-shove for trucks.
func action() -> void:
	if action_cd > 0.0:
		return
	action_cd = 1.2
	var fwd := -global_basis.z
	apply_central_impulse(fwd * 5.0 * mass + Vector3.UP * 1.0 * mass)
	game.fx("poof", global_position - fwd * 0.8, 0.6)


func _physics_process(dt: float) -> void:
	_sound_tick(dt)
	if puppet:
		var a := 1.0 - exp(-20.0 * dt)
		global_position = global_position.lerp(_tgt_pos, a)
		global_basis = Basis(global_basis.get_rotation_quaternion().slerp(_tgt_rot, a))
		return
	if driver != null and not is_instance_valid(driver):
		driver = null
	for i in passengers.size():
		if passengers[i] != null and not is_instance_valid(passengers[i]):
			passengers[i] = null
	_clock += dt
	# A mode can drive a vehicle itself (yoga balls in games/bumper); true = handled.
	if game.mode != null and game.mode.has_method("vehicle_step") and game.mode.vehicle_step(self, dt):
		return
	_shove_cd = maxf(_shove_cd - dt, 0.0)
	var dv := (linear_velocity - last_v).length()
	last_v = linear_velocity
	if dv > 11.0 and not data.get("no_exit", false):
		eject(true)  # crash!
		for q in passengers.duplicate():
			if q != null and randf() < 0.6:
				remove(q, true)
	boost_t = maxf(boost_t - dt, 0.0)
	boost_cd = maxf(boost_cd - dt, 0.0)
	action_cd = maxf(action_cd - dt, 0.0)

	var av := angular_velocity
	# Mostly self-righting, so you only flip on big hits.
	apply_torque(global_basis.y.cross(Vector3.UP) * mass * 30.0 - Vector3(av.x, 0, av.z) * mass * 5.0)

	var m := Vector2.ZERO
	var raw = null       # player clients send the raw stick: car-style driving
	var b := 0
	if driver != null:
		var inp: Dictionary = game.inputs.get(driver.peer_id, {})
		m = inp.get("m", Vector2.ZERO)
		if inp.has("r"):
			raw = inp["r"]
		b = inp.get("b", 0)
	var pressed := b & ~prev_buttons
	prev_buttons = b

	if _on_ground():
		var fwd := -global_basis.z
		fwd.y = 0.0
		fwd = fwd.normalized()
		var right := Vector3(-fwd.z, 0, fwd.x)
		var mv := Vector3(m.x, 0, m.y)
		var throttle := 0.0
		var want_yaw := 0.0
		if locked:
			raw = null
			mv = Vector3.ZERO
			b = b & ~1
			pressed = pressed & ~1
		if raw != null:
			# W/S = gas / brake + reverse, A/D = steer (reversed when backing up, like a car)
			var r: Vector2 = raw
			throttle = -r.y
			if b & 2:
				throttle = maxf(throttle, 1.0)     # RT / left click = gas
			if b & 32:
				throttle = minf(throttle, -1.0)    # LT = brake / reverse
			if throttle < 0.0:
				throttle *= 0.5
			var steer := -r.x * (1.0 if throttle >= -0.05 else -1.0)
			var spd := absf(linear_velocity.dot(fwd))
			want_yaw = steer * turn_rate * clampf(0.35 + spd / 4.0, 0.35, 1.0)
		elif mv.length() > 0.15:
			# (bots and test autopilots: steer toward a direction)
			var desired := mv.normalized()
			var err := fwd.signed_angle_to(desired, Vector3.UP)
			want_yaw = clampf(err * 4.0, -turn_rate, turn_rate)
			throttle = mv.length() * clampf(cos(err), 0.25, 1.0)
		angular_velocity = Vector3(av.x, lerpf(av.y, want_yaw, 0.2), av.z)
		var vf := linear_velocity.dot(fwd)
		var vr := linear_velocity.dot(right)
		var target := throttle * top_speed * (1.7 if boost_t > 0.0 else 1.0)
		var push := (target - vf) * accel * mass
		if coast:
			if throttle < -0.05:
				push = -vf * 1.2 * mass   # brake
			else:
				push = maxf(push, 0.0) if throttle > 0.0 else 0.0
		apply_central_force(fwd * push)
		apply_central_force(-right * vr * grip * mass)
		if (pressed & 1) and boost_cd <= 0.0 and driver != null:
			boost_t = 0.7
			boost_cd = 2.5
			game.fx("poof", global_position + fwd * -1.0, 0.8)

	if driver != null:
		driver.global_transform = global_transform * Transform3D(Basis(), seat)
	for i in passengers.size():
		if passengers[i] != null:
			passengers[i].global_transform = global_transform * Transform3D(Basis(), seats[i])
	net_flags = 1 if driver != null else 0


## Crashes: the server sees the real velocity (a puppet's smoothed motion would fake hits), so it decides
## and game.sfx plays it on every peer: a sudden loss of speed, louder with the speed lost and the mass.
## The engine / rattle loop runs on each peer with audio from the drawn motion.
func _sound_tick(dt: float) -> void:
	if not puppet and CRASH.has(kind):
		var v := linear_velocity
		var prev := _snd_v
		_snd_v = v
		_snd_cd -= dt
		var dv := (v - prev).length()
		if v.length() < prev.length() - 2.0 and dv > 4.0 and _snd_cd <= 0.0 and game != null:
			_snd_cd = 0.25
			var heft := clampf(0.55 + mass / 300.0, 0.6, 1.6)
			var size := clampf((dv - 4.0) / 8.0, 0.2, 1.4) * heft
			game.sfx(str(CRASH[kind]), global_position, size, clampf(1.2 - mass / 900.0, 0.75, 1.2))
	if Audio.i == null or not LOOP.has(kind):
		return
	var p := global_position
	if _snd_pos == Vector3.INF:
		_snd_pos = p
		return
	var step := p - _snd_pos
	_snd_pos = p
	if step.length() > 4.0:   # teleported (respawn)
		return
	var sp := Vector2(step.x, step.z).length() / maxf(dt, 0.0001)
	_snd_spd = lerpf(_snd_spd, sp, 1.0 - exp(-6.0 * dt))
	_engine_tick()


func _engine_tick() -> void:
	var L: Array = LOOP[kind]
	var driven: bool = (net_flags & 1) != 0 if puppet else driver != null
	var on: bool = driven or not bool(L[5])
	if _eng == null:
		if _eng_tried or not on:
			return
		_eng_tried = true
		_eng = Audio.loop_player(self, str(L[0]))
		if _eng == null:
			return
	var f := clampf(_snd_spd / maxf(1.0, top_speed), 0.0, 1.3)
	var want := -80.0
	if on:
		if bool(L[5]):
			want = lerpf(float(L[1]), float(L[2]), minf(f, 1.0))
		elif _snd_spd > 0.6:
			want = lerpf(float(L[1]), float(L[2]), clampf(f * 1.6, 0.0, 1.0))
	_eng.volume_db = lerpf(_eng.volume_db, want, 0.12)
	_eng.pitch_scale = lerpf(float(L[3]), float(L[4]), minf(f, 1.0))
	if _eng.volume_db < -60.0:
		_eng.stream_paused = true
	elif _eng.stream_paused:
		_eng.stream_paused = false


func _on_ground() -> bool:
	var q := PhysicsRayQueryParameters3D.create(global_position, global_position - global_basis.y * (ride_h + 0.35))
	q.exclude = [get_rid()]
	return not get_world_3d().direct_space_state.intersect_ray(q).is_empty()
