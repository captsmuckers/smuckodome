extends Node3D
## The menu's background: the lobby yard, a slow orbiting camera, and junk (and smucks) getting launched.
## Purely local; nothing here is networked.

const Build = preload("res://scripts/build.gd")
const LobbyMode = preload("res://scripts/modes/lobby.gd")
const CENTER := Vector3(0, 1.0, -5.0)

var cam: Camera3D
var bodies: Array = []
var _t := 0.0
var _launch_t := 1.0
var _rng := RandomNumberGenerator.new()


func _ready() -> void:
	_rng.randomize()
	var we := WorldEnvironment.new()
	var env := Environment.new()
	var sky := Sky.new()
	var sm := ProceduralSkyMaterial.new()
	sm.sky_top_color = Color(0.32, 0.52, 0.92)
	sm.sky_horizon_color = Color(0.8, 0.88, 1.0)
	sm.ground_horizon_color = Color(0.8, 0.88, 1.0)
	sm.ground_bottom_color = Color(0.3, 0.35, 0.3)
	sky.sky_material = sm
	env.background_mode = Environment.BG_SKY
	env.sky = sky
	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.ambient_light_energy = 0.75
	env.tonemap_mode = Environment.TONE_MAPPER_FILMIC
	we.environment = env
	add_child(we)
	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-50, -40, 0)
	sun.shadow_enabled = true
	sun.add_to_group("sun")
	sun.light_energy = 1.15
	add_child(sun)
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
		if c is Label3D and (c as Label3D).font_size >= 100:
			c.visible = false
	# Junk and smucks.
	var junk := [
		[{"size": Vector3(0.9, 0.9, 0.9), "color": Color(0.78, 0.62, 0.4)}, 4.0],
		[{"size": Vector3(0.7, 0.7, 0.7), "color": Color(0.7, 0.55, 0.35)}, 3.0],
		[{"shape": "cyl", "radius": 0.22, "height": 0.75, "color": Color(1, 0.45, 0.1)}, 2.0],
		[{"shape": "sphere", "radius": 0.28, "color": Color(0.2, 0.55, 0.2)}, 6.0],
		[{"shape": "cyl", "radius": 0.36, "height": 0.26, "rot": Vector3(90, 0, 0), "color": Color(0.1, 0.1, 0.1)}, 9.0],
		[{"size": Vector3(2.0, 0.85, 0.9), "color": Color(0.55, 0.35, 0.6)}, 40.0],
	]
	for i in 10:
		var j: Array = junk[i % junk.size()]
		_add_body([j[0]], j[1], _spot())
	var skins := [Color(1, 0.8, 0.65), Color(0.85, 0.62, 0.45), Color(0.55, 0.38, 0.27)]
	var shirts := [Color("ef476f"), Color("4d9de0"), Color("ffd23f"), Color("3bb273"), Color("ff8c42")]
	for i in 5:
		var skin: Color = skins[i % skins.size()]
		_add_body([
			{"shape": "cyl", "radius": 0.33, "height": 0.85, "color": shirts[i]},
			{"shape": "sphere", "radius": 0.3, "offset": Vector3(0, 0.68, 0), "color": skin},
			{"shape": "sphere", "radius": 0.09, "offset": Vector3(-0.11, 0.74, -0.25), "color": Color.WHITE, "nocol": true},
			{"shape": "sphere", "radius": 0.09, "offset": Vector3(0.11, 0.74, -0.25), "color": Color.WHITE, "nocol": true},
			{"shape": "sphere", "radius": 0.045, "offset": Vector3(-0.11, 0.74, -0.33), "color": Color.BLACK, "nocol": true},
			{"shape": "sphere", "radius": 0.045, "offset": Vector3(0.11, 0.74, -0.33), "color": Color.BLACK, "nocol": true},
		], 60.0, _spot())
	_place_cam(0.0)


func _spot() -> Vector3:
	return Vector3(_rng.randf_range(-9, 9), _rng.randf_range(1.0, 5.0), _rng.randf_range(-12, 4))


func _add_body(parts: Array, m: float, pos: Vector3) -> void:
	var b := RigidBody3D.new()
	b.mass = m
	Build.add_parts(b, parts)
	var pm := PhysicsMaterial.new()
	pm.bounce = 0.25
	pm.friction = 0.7
	b.physics_material_override = pm
	add_child(b)
	b.global_position = pos
	b.rotation = Vector3(_rng.randf() * TAU, _rng.randf() * TAU, 0) * 0.2
	bodies.append(b)


func _place_cam(t: float) -> void:
	var a := t * 0.07 + 0.6
	cam.global_position = CENTER + Vector3(sin(a) * 16.0, 7.0 + sin(t * 0.13) * 0.8, cos(a) * 16.0)
	cam.look_at(CENTER + Vector3(0, 0.5, 0), Vector3.UP)


func _process(dt: float) -> void:
	_t += dt
	_place_cam(_t)


func _physics_process(dt: float) -> void:
	_launch_t -= dt
	if _launch_t <= 0.0:
		_launch_t = _rng.randf_range(0.9, 2.2)
		var b: RigidBody3D = bodies[_rng.randi() % bodies.size()]
		var dir := Vector3(_rng.randf_range(-1, 1), 0, _rng.randf_range(-1, 1)).normalized()
		b.linear_velocity = dir * _rng.randf_range(2.0, 5.0) + Vector3.UP * _rng.randf_range(7.0, 11.0)
		b.angular_velocity = Vector3(_rng.randf_range(-8, 8), _rng.randf_range(-8, 8), _rng.randf_range(-8, 8))
	for b in bodies:
		var p: Vector3 = b.global_position
		if p.y < -5.0 or absf(p.x) > 19.0 or absf(p.z) > 19.0:
			b.linear_velocity = Vector3.ZERO
			b.angular_velocity = Vector3.ZERO
			b.global_position = _spot() + Vector3.UP * 6.0
