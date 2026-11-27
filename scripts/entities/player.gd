extends RigidBody3D
## Wobbly player. The server simulates it as a self-righting rigid body;
## clients show a frozen puppet that follows snapshots.

const Build = preload("res://scripts/build.gd")
const SPEED := 5.0
const STRENGTH := 420.0  # max grab force (N): ~40 kg alone, heavier stuff needs friends
const JUMP := 5.2
const PLAYER_GRAB_LIMIT := 3.0

var game
var eid := 0
var puppet := false
var net_sync := true
var net_flags := 0

var peer_id := 0
var pname := ""
var color := Color.WHITE
var eliminated := false

var facing := Vector3(0, 0, -1)
var knocked := 0.0
var slap_cd := 0.0
var slap_anim := 0.0
var grab_target = null
var grab_local := Vector3.ZERO
var grab_time := 0.0
var prev_buttons := 0
var last_v := Vector3.ZERO

var _visual: Node3D
var _arm_l: Node3D
var _arm_r: Node3D
var _eyes: Node3D
var _pupils: Array = []
var _ko: Label3D
var _label: Label3D
var _tgt_pos := Vector3.ZERO
var _tgt_rot := Quaternion.IDENTITY
var _last_pos := Vector3.ZERO
var _speed := 0.0
var _t := 0.0


func setup(d: Dictionary) -> void:
	peer_id = d["peer"]
	pname = d["name"]
	color = d["color"]
	mass = 60.0
	can_sleep = false
	angular_damp = 1.0
	var pm := PhysicsMaterial.new()
	pm.friction = 0.8
	physics_material_override = pm
	var cs := CollisionShape3D.new()
	var cap := CapsuleShape3D.new()
	cap.radius = 0.38
	cap.height = 1.7
	cs.shape = cap
	add_child(cs)
	set_meta("is_player", true)
	_t = randf() * 10.0
	if not Net.dedicated:
		_build_visual()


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


func knock(t: float) -> void:
	knocked = maxf(knocked, t)
	_release()


# ------------------------------------------------------------------ simulation

func _physics_process(dt: float) -> void:
	_t += dt
	if puppet:
		var a := 1.0 - exp(-18.0 * dt)
		global_position = global_position.lerp(_tgt_pos, a)
		global_basis = Basis(global_basis.get_rotation_quaternion().slerp(_tgt_rot, a))
	else:
		_server_step(dt)
		net_flags = (1 if grab_target else 0) | (2 if knocked > 0 else 0) | (4 if slap_anim > 0 else 0) | (8 if eliminated else 0)
	_animate(dt)


func _server_step(dt: float) -> void:
	var inp: Dictionary = game.inputs.get(peer_id, {})
	var m: Vector2 = inp.get("m", Vector2.ZERO)
	var b: int = inp.get("b", 0)
	var pressed := b & ~prev_buttons
	prev_buttons = b
	var mv := Vector3(m.x, 0, m.y)
	knocked = maxf(knocked - dt, 0.0)
	slap_cd = maxf(slap_cd - dt, 0.0)
	slap_anim = maxf(slap_anim - dt, 0.0)

	# Getting hit hard (car, piano, thrown fridge) knocks you over.
	var dv := (linear_velocity - last_v).length()
	last_v = linear_velocity
	if dv > 7.0 and knocked <= 0.0:
		knock(1.3)

	var ground = _ground()
	if knocked <= 0.0:
		# Self-righting spring. Loose on purpose: the wobble is the game.
		var up := global_basis.y
		apply_torque(up.cross(Vector3.UP) * 1400.0 - angular_velocity * 140.0)
		if mv.length_squared() > 0.01:
			facing = mv.normalized()
		var fwd := -global_basis.z
		fwd.y = 0.0
		if fwd.length_squared() > 0.01:
			var err := fwd.normalized().signed_angle_to(facing, Vector3.UP)
			apply_torque(Vector3.UP * err * 220.0)
		var spd := SPEED * (0.65 if grab_target else 1.0)
		var hv := Vector3(linear_velocity.x, 0, linear_velocity.z)
		var accel := 10.0
		if ground == null:
			accel = 2.5
		elif ground.get_meta("slippery", false):
			accel = 0.8
		apply_central_force((mv * spd - hv) * accel * mass)
		if (pressed & 1) and ground != null:
			apply_central_impulse(Vector3.UP * JUMP * mass)

	# Grab / carry / throw / slap
	if not is_instance_valid(grab_target):
		grab_target = null
	if (b & 2) and knocked <= 0.0:
		if grab_target == null and (pressed & 2):
			_try_grab()
	else:
		_release()
	if grab_target:
		_carry(dt)
		if grab_target and (pressed & 4):
			_throw()
	elif (pressed & 4) and slap_cd <= 0.0 and knocked <= 0.0:
		_slap()


func _ground() -> Object:
	var q := PhysicsRayQueryParameters3D.create(global_position, global_position + Vector3.DOWN * 1.1)
	q.exclude = [get_rid()]
	var hit := get_world_3d().direct_space_state.intersect_ray(q)
	if hit.is_empty():
		return null
	return hit["collider"]


func _query(center: Vector3, r: float) -> Array:
	var q := PhysicsShapeQueryParameters3D.new()
	var s := SphereShape3D.new()
	s.radius = r
	q.shape = s
	q.transform = Transform3D(Basis(), center)
	q.exclude = [get_rid()]
	var seen := {}
	var out: Array = []
	for h in get_world_3d().direct_space_state.intersect_shape(q, 24):
		var c = h["collider"]
		if c is RigidBody3D and not seen.has(c):
			seen[c] = true
			out.append(c)
	return out


func _try_grab() -> void:
	var hand := global_position + facing * 0.75 + Vector3.UP * 0.1
	var best: RigidBody3D = null
	var bd := 1e9
	for c in _query(hand, 0.75):
		if c.get_meta("nograb", false):
			continue
		var d: float = c.global_position.distance_to(hand)
		if d < bd:
			bd = d
			best = c
	if best == null:
		return
	# Grab point: where a ray from the chest toward the object hits its surface.
	var gp := hand
	var q := PhysicsRayQueryParameters3D.create(global_position + Vector3.UP * 0.1, best.global_position)
	q.exclude = [get_rid()]
	var hit := get_world_3d().direct_space_state.intersect_ray(q)
	if not hit.is_empty() and hit["collider"] == best:
		gp = hit["position"]
	grab_target = best
	grab_local = best.to_local(gp)
	grab_time = 0.0
	best.set_meta("grabbers", int(best.get_meta("grabbers", 0)) + 1)
	best.set_meta("last_toucher", peer_id)


func _release() -> void:
	if is_instance_valid(grab_target):
		grab_target.set_meta("grabbers", maxi(0, int(grab_target.get_meta("grabbers", 1)) - 1))
	grab_target = null


func _carry(dt: float) -> void:
	grab_time += dt
	var t = grab_target
	var gp: Vector3 = t.to_global(grab_local)
	var hold := global_position + facing * 0.9 + Vector3.UP * 0.45
	if gp.distance_to(hold) > 2.2:
		_release()
		return
	if t.has_meta("is_player"):
		if grab_time > PLAYER_GRAB_LIMIT:
			_release()
			return
		t.knocked = maxf(t.knocked, 0.25)
	var m: float = t.mass
	var r: Vector3 = gp - t.global_position
	var rel: Vector3 = t.linear_velocity + t.angular_velocity.cross(r) - linear_velocity
	var n := maxi(1, int(t.get_meta("grabbers", 1)))
	var f := (hold - gp) * (120.0 * m) - rel * (18.0 * m) + Vector3.UP * (m * 9.8 / n)
	f = f.limit_length(STRENGTH)
	t.apply_force(f, r)
	apply_central_force(-f * 0.6)
	t.set_meta("last_toucher", peer_id)


func _throw() -> void:
	var t = grab_target
	_release()
	var m := minf(t.mass, 35.0)
	t.apply_central_impulse((facing * 7.0 + Vector3.UP * 3.5) * m)
	if t.has_meta("is_player"):
		t.knock(1.5)
	slap_anim = 0.25


func _slap() -> void:
	slap_cd = 0.45
	slap_anim = 0.25
	for c in _query(global_position + facing * 0.8, 0.7):
		if c.has_meta("is_player"):
			c.apply_central_impulse((facing * 6.0 + Vector3.UP * 2.5) * c.mass)
			c.knock(1.0)
			game.on_slap(self, c)
		else:
			c.apply_central_impulse((facing * 5.0 + Vector3.UP * 2.0) * minf(c.mass, 25.0))
			c.set_meta("last_toucher", peer_id)


# ------------------------------------------------------------------ visuals

func _build_visual() -> void:
	_visual = Node3D.new()
	add_child(_visual)
	_mesh(_visual, _capsule(0.38, 1.15), Vector3(0, -0.27, 0), color)
	_mesh(_visual, _sphere(0.3), Vector3(0, 0.52, 0), color.lightened(0.3))
	_eyes = Node3D.new()
	_visual.add_child(_eyes)
	for sx in [-0.12, 0.12]:
		_mesh(_eyes, _sphere(0.1), Vector3(sx, 0.6, -0.24), Color.WHITE)
		_pupils.append(_mesh(_eyes, _sphere(0.05), Vector3(sx, 0.6, -0.33), Color.BLACK))
	_ko = Label3D.new()
	_ko.text = "x  x"
	_ko.font_size = 56
	_ko.pixel_size = 0.006
	_ko.modulate = Color.BLACK
	_ko.outline_size = 0
	_ko.position = Vector3(0, 0.6, -0.31)
	_ko.rotation_degrees.y = 180
	_ko.visible = false
	_visual.add_child(_ko)
	_arm_l = _arm(-0.46)
	_arm_r = _arm(0.46)
	_label = Build.label(self, pname, Vector3.ZERO, 40, color.lightened(0.5))
	_label.top_level = true
	_label.no_depth_test = true


func _arm(x: float) -> Node3D:
	var pivot := Node3D.new()
	pivot.position = Vector3(x, 0.12, 0)
	_visual.add_child(pivot)
	_mesh(pivot, _capsule(0.1, 0.7), Vector3(0, -0.3, 0), color)
	_mesh(pivot, _sphere(0.13), Vector3(0, -0.65, 0), color.lightened(0.3))
	return pivot


func _mesh(parent: Node3D, mesh: Mesh, pos: Vector3, c: Color) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	mi.mesh = mesh
	mi.position = pos
	mi.material_override = Build.mat(c)
	parent.add_child(mi)
	return mi


static func _sphere(r: float) -> SphereMesh:
	var m := SphereMesh.new()
	m.radius = r
	m.height = r * 2.0
	m.radial_segments = 16
	m.rings = 8
	return m


static func _capsule(r: float, h: float) -> CapsuleMesh:
	var m := CapsuleMesh.new()
	m.radius = r
	m.height = h
	m.radial_segments = 16
	m.rings = 4
	return m


func _animate(dt: float) -> void:
	if _visual == null:
		return
	var spd := (global_position - _last_pos).length() / maxf(dt, 0.0001)
	_last_pos = global_position
	_speed = lerpf(_speed, minf(spd, 12.0), 0.15)
	var grabbing := (net_flags & 1) != 0
	var ko := (net_flags & 2) != 0
	var slapping := (net_flags & 4) != 0
	var out := (net_flags & 8) != 0
	var swing := sin(_t * 11.0) * clampf(_speed / 5.0, 0.0, 1.0) * 0.9
	var tl := swing
	var tr := -swing
	var zl := 0.0
	var zr := 0.0
	if ko:
		tl = sin(_t * 23.0) * 1.5
		tr = cos(_t * 19.0) * 1.5
		zl = -0.8
		zr = 0.8
	elif grabbing:
		tl = PI * 0.5
		tr = PI * 0.5
	if slapping:
		tr = PI * 0.55
		zr = -1.2
	_arm_l.rotation.x = lerpf(_arm_l.rotation.x, tl, 0.3)
	_arm_r.rotation.x = lerpf(_arm_r.rotation.x, tr, 0.4)
	_arm_l.rotation.z = lerpf(_arm_l.rotation.z, zl, 0.3)
	_arm_r.rotation.z = lerpf(_arm_r.rotation.z, zr, 0.4)
	_eyes.visible = not ko
	_ko.visible = ko
	for i in _pupils.size():
		var p: MeshInstance3D = _pupils[i]
		var j := clampf(_speed / 6.0, 0.0, 1.0) * 0.03
		p.position = Vector3((-0.12 if i == 0 else 0.12) + sin(_t * 17.0 + i) * j, 0.6 + cos(_t * 13.0 + i * 2.0) * j, -0.33)
	_label.text = pname + (" (out)" if out else "")
	_label.global_position = global_position + Vector3.UP * 1.35
