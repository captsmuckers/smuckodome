extends RigidBody3D
## Wobbly player. The server simulates it as a self-righting rigid body;
## clients show a frozen puppet that follows snapshots.

const Build = preload("res://scripts/build.gd")
const Audio = preload("res://scripts/audio.gd")
const Models = preload("res://scripts/models.gd")
const Looks = preload("res://scripts/looks.gd")
const Cosmetics = preload("res://scripts/cosmetics.gd")
var look := ""
var outfit := {}   # bought wearables: {"head": id, "face": id, "back": id}
const BODY_H := 1.7   # capsule height: feet at -0.85
const SPEED := 5.5
const ACCEL := 14.0
const AIR_ACCEL := 3.0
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
var team := -1
var hat := Color(0, 0, 0, 0)

var facing := Vector3(0, 0, -1)
var aim := Vector3(0, 0, -1)          # where this player's camera points (server; from input "a")
var aim_flat := Vector3(0, 0, -1)
const SPRINT := 1.45
var knocked := 0.0
var slap_cd := 0.0
var slap_anim := 0.0
var grab_target = null
var grab_local := Vector3.ZERO
var grab_time := 0.0
var grab_yaw := 0.0
var grab_cand = null
var grab_lock := false  # after a throw, let go of the button before grabbing again
var vehicle = null
var prev_buttons := 0
var last_v := Vector3.ZERO

var _visual: Node3D
var _arm_l: Node3D
var _arm_r: Node3D
var _eyes: Node3D
var _pupils: Array = []
var _ko: Label3D
var _label: Label3D
var _marker: Label3D = null
var _tgt_pos := Vector3.ZERO
var _tgt_rot := Quaternion.IDENTITY
var _last_pos := Vector3.ZERO
var _speed := 0.0
var _t := 0.0


func setup(d: Dictionary) -> void:
	peer_id = d["peer"]
	pname = d["name"]
	color = d["color"]
	hat = d.get("hat", Color(0, 0, 0, 0))
	team = int(d.get("team", -1))
	look = str(d.get("look", ""))
	outfit = Cosmetics.clean(d.get("outfit", {}))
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
	collision_mask = 3  # layer 2 = player-only barriers (pies fly over them, people can't)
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
		net_flags = (1 if grab_target else 0) | (2 if knocked > 0 else 0) | (4 if slap_anim > 0 else 0) | (8 if eliminated else 0) | (16 if vehicle != null else 0)
		# High bits: what you're holding (while holding) or what you'd grab. Modes read it client-side.
		var shown = grab_target if is_instance_valid(grab_target) else grab_cand
		if is_instance_valid(shown) and shown.get("eid") != null:
			net_flags |= int(shown.eid) << 8
	_animate(dt)


func _server_step(dt: float) -> void:
	var inp: Dictionary = game.inputs.get(peer_id, {})
	var m: Vector2 = inp.get("m", Vector2.ZERO)
	var b: int = inp.get("b", 0)
	if inp.has("a"):
		aim = inp["a"]
		var af := Vector3(aim.x, 0, aim.z)
		if af.length() > 0.1:
			aim_flat = af.normalized()
	else:
		aim = facing
		aim_flat = facing
	var pressed := b & ~prev_buttons
	prev_buttons = b
	var mv := Vector3(m.x, 0, m.y)
	knocked = maxf(knocked - dt, 0.0)
	slap_cd = maxf(slap_cd - dt, 0.0)
	slap_anim = maxf(slap_anim - dt, 0.0)
	grab_cand = null

	if vehicle != null:
		if not is_instance_valid(vehicle):
			unseat(false)
		elif pressed & 8 and not vehicle.data.get("no_exit", false):
			vehicle.remove(self, false)
		elif vehicle.driver == self:
			if pressed & 4:
				vehicle.action()
		else:
			if pressed & 4:
				vehicle.shove(self)
			if pressed & 3:
				vehicle.paddle(self)   # left click or jump
		return

	# Getting hit hard (car, piano, thrown fridge) knocks you over.
	var dv := (linear_velocity - last_v).length()
	last_v = linear_velocity
	if dv > 9.0 and knocked <= 0.0:
		knock(1.0)

	var ground = _ground()
	if knocked <= 0.0:
		var av := angular_velocity
		# Self-righting spring on pitch/roll only. Loose on purpose: the wobble is the game.
		apply_torque(global_basis.y.cross(Vector3.UP) * 1400.0 - Vector3(av.x, 0, av.z) * 140.0)
		var hauling: bool = grab_target != null and is_instance_valid(grab_target) and grab_target.has_meta("haul")
		if hauling:
			# Ropes: keep facing the rope and walk backwards while you pull.
			var to: Vector3 = grab_target.to_global(grab_local) - global_position
			to.y = 0.0
			if to.length() > 0.1:
				facing = to.normalized()
		elif grab_target != null and is_instance_valid(grab_target) and inp.has("a"):
			facing = aim_flat   # carrying: face where you aim, walk any direction
		elif mv.length_squared() > 0.01:
			facing = mv.normalized()
		# Yaw is driven directly so turning feels instant.
		var fwd := -global_basis.z
		fwd.y = 0.0
		if fwd.length_squared() > 0.01:
			var err := fwd.normalized().signed_angle_to(facing, Vector3.UP)
			angular_velocity = Vector3(av.x, lerpf(av.y, clampf(err * 14.0, -16.0, 16.0), 0.5), av.z)
		var spd := SPEED * (0.7 if grab_target else 1.0)
		if (b & 16) and grab_target == null and ground != null:
			spd *= SPRINT
		var hv := Vector3(linear_velocity.x, 0, linear_velocity.z)
		# Standing on something that moves (a truck bed): move relative to it, so you ride along.
		if ground is RigidBody3D and not ground.has_meta("is_player"):
			var gb: RigidBody3D = ground
			var base: Vector3 = gb.linear_velocity + gb.angular_velocity.cross(global_position - gb.global_position)
			hv -= Vector3(base.x, 0, base.z)
		var accel := ACCEL
		if ground == null:
			accel = AIR_ACCEL
		elif ground.get_meta("slippery", false):
			accel = 0.8
		apply_central_force((mv * spd - hv) * accel * mass)
		if (pressed & 1) and ground != null:
			apply_central_impulse(Vector3.UP * JUMP * mass)

	if not is_instance_valid(grab_target):
		grab_target = null
	# Hold-to-grab: keep reaching while the button is held, so you can walk into things.
	if not (b & 2):
		grab_lock = false
	if (b & 2) and knocked <= 0.0:
		if grab_target == null and not grab_lock:
			var c = _grab_candidate()
			if c != null:
				_grab(c)
	else:
		_release()
	if grab_target:
		_carry(dt)
		var tool: String = grab_target.get_meta("tool", "") if grab_target else ""
		if grab_target and tool != "":
			if b & 4:
				game.mode.on_tool(self, grab_target, dt)
		elif grab_target and (pressed & 4):
			_throw()
		elif grab_target and (pressed & 8) and game.mode.allow_tape:
			# A mode can take over Use-while-holding (Duct Tape Bridge: snap placement).
			if not (game.mode.has_method("on_use_held") and game.mode.on_use_held(self, grab_target)):
				_tape()
	else:
		if knocked <= 0.0:
			grab_cand = _grab_candidate()
		if (pressed & 4) and slap_cd <= 0.0 and knocked <= 0.0:
			_slap()
		elif (pressed & 8) and knocked <= 0.0:
			_try_enter_vehicle()


func strength() -> float:
	# Solo players get double strength so every mode is testable alone.
	return STRENGTH * (2.0 if Net.players.size() <= 1 else 1.0)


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
	for h in get_world_3d().direct_space_state.intersect_shape(q, 32):
		var c = h["collider"]
		if c is RigidBody3D and not seen.has(c):
			seen[c] = true
			out.append(c)
	return out


## Best thing to grab: close and in front. Shown to the player as a marker.
func _grab_candidate():
	var best = null
	var bs := 1e9
	for c in _query(global_position + aim_flat * 0.6 + Vector3.DOWN * 0.1, 1.0):
		if c.get_meta("nograb", false) or c.get("vehicle") != null and c.vehicle != null:
			continue
		var to: Vector3 = c.global_position - global_position
		to.y = 0.0
		var d := to.length()
		var ang := 0.0 if d < 0.05 else aim_flat.angle_to(to / d)
		var score := d + ang * 0.7
		if score < bs:
			bs = score
			best = c
	return best


func _grab(best) -> void:
	var hand := global_position + facing * 0.75 + Vector3.UP * 0.1
	var gp := hand
	var q := PhysicsRayQueryParameters3D.create(global_position + Vector3.UP * 0.1, best.global_position)
	q.exclude = [get_rid()]
	var hit := get_world_3d().direct_space_state.intersect_ray(q)
	if not hit.is_empty() and hit["collider"] == best:
		gp = hit["position"]
	grab_target = best
	grab_local = best.to_local(gp)
	grab_time = 0.0
	grab_yaw = best.global_basis.get_euler().y - _yaw_of(facing)
	if best.has_meta("tool") and not best.has_meta("haul"):
		grab_yaw = 0.0  # tools point where you face (a rope you heave is a tool, but stays a rope)
	best.set_meta("grabbers", int(best.get_meta("grabbers", 0)) + 1)
	best.set_meta("last_toucher", peer_id)


static func _yaw_of(dir: Vector3) -> float:
	return atan2(-dir.x, -dir.z)


func _release() -> void:
	if is_instance_valid(grab_target):
		grab_target.set_meta("grabbers", maxi(0, int(grab_target.get_meta("grabbers", 1)) - 1))
	grab_target = null


func _carry(dt: float) -> void:
	grab_time += dt
	var t = grab_target
	var gp: Vector3 = t.to_global(grab_local)
	var hold := global_position + facing * 0.9 + Vector3.UP * 0.45
	if gp.distance_to(hold) > (3.2 if t.has_meta("haul") else 2.4):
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
	f = f.limit_length(strength())
	t.apply_force(f, r)
	apply_central_force(-f * 0.5)
	t.set_meta("last_toucher", peer_id)
	if t.has_meta("is_player"):
		return
	# Keep the object level, and turning with you when you carry it alone.
	var q_cur: Quaternion = t.global_basis.get_rotation_quaternion()
	var yaw: float = _yaw_of(facing) + grab_yaw if (n == 1 or t.has_meta("tool") and not t.has_meta("haul")) else t.global_basis.get_euler().y
	var q_err := Quaternion(Vector3.UP, yaw) * q_cur.inverse()
	if q_err.w < 0.0:
		q_err = Quaternion(-q_err.x, -q_err.y, -q_err.z, -q_err.w)
	var err := Vector3(q_err.x, q_err.y, q_err.z) * 2.0
	var inertia := m * 0.35
	var tq: Vector3 = (err * 40.0 - t.angular_velocity * 9.0) * inertia
	t.apply_torque(tq.limit_length(strength() * 0.6 / n))


func _throw() -> void:
	var t = grab_target
	_release()
	grab_lock = true
	var m := minf(t.mass, 35.0)
	# Thrown where the camera aims: look up to lob, level to fling.
	var up := 3.5 + clampf(aim.y, -0.3, 0.8) * 8.0
	t.apply_central_impulse((aim_flat * 7.0 + Vector3.UP * up) * m)
	if t.has_meta("is_player"):
		t.knock(1.5)
	slap_anim = 0.25


func _slap() -> void:
	facing = aim_flat   # slap where you're looking
	slap_cd = 0.4
	slap_anim = 0.25
	for c in _query(global_position + facing * 0.8, 0.75):
		if c.has_meta("is_player"):
			if c.vehicle != null:
				continue
			c.apply_central_impulse((facing * 6.0 + Vector3.UP * 2.5) * c.mass)
			c.knock(0.8)
			game.on_slap(self, c)
		else:
			c.apply_central_impulse((facing * 5.0 + Vector3.UP * 2.0) * minf(c.mass, 25.0))
			c.set_meta("last_toucher", peer_id)


## Duct tape: weld the held object to whatever it is touching.
## Nothing new to tape it to? Then rip off the tape that's already on it.
func _tape() -> void:
	var t = grab_target
	if t.has_meta("is_player"):
		return
	var rad: float = t.get("radius") if t.get("radius") != null else 0.6
	var best = null
	var bd := 1e9
	for c in _query(t.global_position, rad + 0.3):
		if c == t or c.has_meta("is_player") or game.taped_together(t, c):
			continue
		var d: float = c.global_position.distance_to(t.global_position)
		if d < bd:
			bd = d
			best = c
	if best == null:
		if int(t.get_meta("taped", 0)) > 0:
			game.untape(t, peer_id)
		else:
			game.announce("Nothing to tape it to!")
		return
	game.tape(t, best, peer_id)


func _try_enter_vehicle() -> void:
	var best = null
	var bd := 2.6
	for v in game.vehicles():
		if v.driver != null or v.data.get("no_drive", false):
			continue
		var d: float = v.global_position.distance_to(global_position)
		if d < bd:
			bd = d
			best = v
	if best:
		best.enter(self)
		return
	# Driver seat taken? Hop in as crew.
	bd = 2.6
	for v in game.vehicles():
		var d: float = v.global_position.distance_to(global_position)
		if d < bd and v.free_seat() >= 0:
			bd = d
			best = v
	if best:
		best.enter(self)


func seat_in(v) -> void:
	_release()
	vehicle = v
	freeze_mode = RigidBody3D.FREEZE_MODE_KINEMATIC
	freeze = true
	collision_layer = 0
	collision_mask = 0


func unseat(fling: bool) -> void:
	var v = vehicle
	vehicle = null
	freeze = false
	collision_layer = 1
	collision_mask = 3
	if is_instance_valid(v):
		global_transform = Transform3D(Basis(), v.exit_point(self) if v.has_method("exit_point") else v.global_position + Vector3.UP * 1.5)
		linear_velocity = v.linear_velocity * 0.8
		if fling:
			linear_velocity += Vector3.UP * 7.0 + v.linear_velocity.normalized() * 3.0
			knock(1.5)
	angular_velocity = Vector3.ZERO
	last_v = linear_velocity


# ------------------------------------------------------------------ visuals

var _char: Node3D = null
var _anim: AnimationPlayer = null
var _cur_anim := ""


## Kenney character (picked from the player's name, so friends keep their look), a ring in the
## player's colour under the feet, and the team hat. Falls back to the capsule people if the
## models aren't there.
func _build_model() -> bool:
	var pick: String = Looks.resolve(look, pname)
	var holder := Models.place(self, "characters/" + pick, Vector3(0, -BODY_H * 0.5, 0), Vector3(0, BODY_H, 0), 180.0)
	if holder == null:
		return false
	_visual = Node3D.new()
	add_child(_visual)
	holder.reparent(_visual, false)
	_char = holder
	Cosmetics.dress(holder, outfit)
	var aps := holder.find_children("*", "AnimationPlayer", true, false)
	if not aps.is_empty():
		_anim = aps[0]
		for n in ["idle", "walk", "sprint", "holding-both", "sit", "drive", "fall"]:
			if _anim.has_animation(n):
				_anim.get_animation(n).loop_mode = Animation.LOOP_LINEAR
	var ring := MeshInstance3D.new()
	var cm := CylinderMesh.new()
	cm.top_radius = 0.42
	cm.bottom_radius = 0.42
	cm.height = 0.02
	ring.mesh = cm
	var rm := StandardMaterial3D.new()
	rm.albedo_color = Color(color, 0.85)
	rm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	rm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	ring.material_override = rm
	ring.position = Vector3(0, -BODY_H * 0.5 + 0.03, 0)
	_visual.add_child(ring)
	if hat.a > 0.0:
		_mesh(_visual, _sphere(0.2), Vector3(0, BODY_H * 0.5 + 0.02, 0), hat).scale = Vector3(1, 0.55, 1)
		_mesh(_visual, CylinderMesh.new(), Vector3(0, BODY_H * 0.5 - 0.04, 0), hat).scale = Vector3(0.5, 0.03, 0.5)
	_label = Build.label(self, pname, Vector3.ZERO, 40, color.lightened(0.5))
	_label.top_level = true
	_label.no_depth_test = true
	return true


## Re-dress this body on this screen only (the mirror's try-on). The real outfit comes from the server.
func redress(o: Dictionary) -> void:
	if _char == null:
		return
	Cosmetics.undress(_char)
	Cosmetics.dress(_char, Cosmetics.clean(o))


func _play(n: String, speed := 1.0) -> void:
	if _anim == null or not _anim.has_animation(n):
		return
	_anim.speed_scale = speed
	if n != _cur_anim:
		_cur_anim = n
		_anim.play(n, 0.15)


func _build_visual() -> void:
	if _build_model():
		return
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
	if hat.a > 0.0:
		_mesh(_visual, _sphere(0.22), Vector3(0, 0.82, 0), hat).scale = Vector3(1, 0.6, 1)
		_mesh(_visual, CylinderMesh.new(), Vector3(0, 0.75, 0), hat).scale = Vector3(0.55, 0.03, 0.55)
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


var _snd_flags := 0


func _animate(dt: float) -> void:
	if _visual == null:
		return
	# Sounds from state changes (same on host and clients: net_flags is what gets synced).
	var dvel := _sound_tick(dt, 7.0, 60.0)
	var rise := net_flags & ~_snd_flags & 0xFF
	_snd_flags = net_flags & 0xFF
	if Audio.i != null:
		var at := global_position + Vector3.UP * 0.6
		if rise & 4:
			Audio.at("slap", at, 0.9)
		if rise & 1:
			Audio.at("grab", at, 0.6)
		if rise & 2:
			Audio.at("oof", at, 1.0)
		if dvel.y > 3.5 and _snd_v.y > 3.0 and not (net_flags & 16):
			Audio.at("jump", global_position, 0.55)
	var spd := (global_position - _last_pos).length() / maxf(dt, 0.0001)
	_last_pos = global_position
	_speed = lerpf(_speed, minf(spd, 12.0), 0.15)
	var grabbing := (net_flags & 1) != 0
	var ko := (net_flags & 2) != 0
	var slapping := (net_flags & 4) != 0
	var out := (net_flags & 8) != 0
	var seated := (net_flags & 16) != 0
	if seated:
		_speed = 0.0
	if _char != null:
		_animate_model(grabbing, ko, slapping, seated, out)
		return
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
	elif grabbing or seated:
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
	_label.visible = peer_id != multiplayer.get_unique_id()   # your own name tag just gets in the way
	_update_marker()


func _animate_model(grabbing: bool, ko: bool, slapping: bool, seated: bool, out: bool) -> void:
	if has_meta("anim_override"):   # screenshot tests (lobby --lab=fitting --fit-anim=...)
		_play(str(get_meta("anim_override")))
		return
	var vy := _snd_v.y
	if ko:
		_play("die")
	elif seated:
		_play("drive" if _anim != null and _anim.has_animation("drive") else "sit")
	elif slapping:
		_play("attack-melee-right", 1.6)
	elif vy > 1.8:
		_play("jump")
	elif vy < -3.0:
		_play("fall")
	elif grabbing:
		_play("holding-both", clampf(_speed / 3.0, 0.4, 1.4))
	elif _speed > 3.8:
		_play("sprint", clampf(_speed / 5.5, 0.7, 1.4))
	elif _speed > 0.5:
		_play("walk", clampf(_speed / 2.5, 0.6, 1.6))
	else:
		_play("idle")
	_char.visible = true
	if out:
		_char.scale = Vector3.ONE * 0.97   # (benched players are shown on the balcony; nothing else needed)
	_label.text = pname + (" (out)" if out else "")
	_label.global_position = global_position + Vector3.UP * 1.35
	_label.visible = peer_id != multiplayer.get_unique_id()   # your own name tag just gets in the way
	_update_marker()


## What you can do right now, as a prompt at the bottom of the screen (your own player only).
func _update_prompt() -> void:
	var hud = game.hud
	if hud == null or hud.blocking():
		return   # a menu (e.g. the mirror picker) owns the prompt line
	var k := func(a: String) -> String: return "[%s]" % hud.key_of(a)
	var parts: Array = []
	var seated := (net_flags & 16) != 0
	if seated:
		var v = _seated_vehicle()
		var driving: bool = v != null and global_position.distance_to(v.global_transform * v.seat) < 0.5
		if driving:
			parts = [hud.drive_text(), "%s Boost" % k.call("jump"), "%s Ram" % k.call("slap"), "%s Get out" % k.call("use")]
		else:
			parts = ["%s Paddle (together!)" % k.call("grab"), "%s Shove a crewmate" % k.call("slap"), "%s Get out" % k.call("use")]
		if game.mode and game.mode.has_method("drive_prompt_for"):
			var dp: String = game.mode.drive_prompt_for(self)   # a mode can own the driving prompt (kart race)
			if dp != "":
				parts = [hud._fill(dp)]
	elif net_flags & 1:
		parts = ["%s Throw (aim with the camera)" % k.call("slap")]
		if game.mode and game.mode.allow_tape and not game.mode.has_method("on_use_held"):
			parts.append("%s Tape it to what it's touching" % k.call("use"))
		parts.append("let go of %s to drop" % hud.key_of("grab"))
	else:
		var cid := net_flags >> 8
		var c = game.entities.get(cid) if cid > 0 else null
		if c != null and is_instance_valid(c):
			var nm: String = str(c.get("pname")) if c.get("pname") else ""
			parts.append("%s Grab %s" % [k.call("grab"), nm if nm != "" else "it"])
		var near_v = _near_vehicle()
		if near_v != null:
			parts.append("%s Hop in" % k.call("use"))
	if not seated and game.mode and game.mode.has_method("prompt_for"):
		var extra: String = game.mode.prompt_for(self)
		if extra.begins_with("="):
			parts.clear()   # "=..." from the mode replaces the default prompt (e.g. a held rope can't be thrown)
			extra = extra.substr(1)
		if extra != "":
			parts.push_front(hud._fill(extra))   # {grab} {slap} {use} {jump} {sprint} {vote} {drive}
	hud.set_prompt("    ".join(PackedStringArray(parts)))


func _seated_vehicle():
	var best = null
	var bd := 3.0
	for e in game.entities.values():
		if is_instance_valid(e) and e.has_meta("is_vehicle"):
			var d: float = e.global_position.distance_to(global_position)
			if d < bd:
				bd = d
				best = e
	return best


func _near_vehicle():
	for e in game.entities.values():
		if is_instance_valid(e) and e.has_meta("is_vehicle") and e.global_position.distance_to(global_position) < 2.6:
			return e
	return null


## Only your own player shows what you're about to grab.
func _update_marker() -> void:
	if peer_id != multiplayer.get_unique_id():
		return
	_update_prompt()
	if _marker == null:
		_marker = Build.label(self, "GRAB", Vector3.ZERO, 36, Color(1, 0.9, 0.2))
		_marker.top_level = true
		_marker.no_depth_test = true
	var cid := net_flags >> 8
	var c = game.entities.get(cid) if cid > 0 else null
	_marker.visible = c != null and is_instance_valid(c) and (net_flags & 1) == 0
	if _marker.visible:
		_marker.global_position = c.global_position + Vector3.UP * 0.9


# ------------------------------------------------------------------ sound (client-side, from motion)
var _snd_pos := Vector3.INF
var _snd_v := Vector3.ZERO
var _snd_cd := 0.0


## Hears its own bumps: a sudden slowdown is a hit. Works for real bodies and network puppets alike.
func _sound_tick(dt: float, min_dv: float, body_mass: float) -> Vector3:
	if Audio.i == null:
		return Vector3.ZERO
	var p := global_position
	if _snd_pos == Vector3.INF:
		_snd_pos = p
		return Vector3.ZERO
	var step := p - _snd_pos
	_snd_pos = p
	if step.length() > 3.0:   # teleported (respawn), not a hit
		_snd_v = Vector3.ZERO
		return Vector3.ZERO
	var v := step / maxf(dt, 0.0001)
	var prev := _snd_v
	_snd_v = v
	_snd_cd -= dt
	var dv := (v - prev).length()
	if v.length() < prev.length() - 2.0 and dv > min_dv and _snd_cd <= 0.0:
		_snd_cd = 0.15
		Audio.impact(p, dv, body_mass)
	return v - prev
