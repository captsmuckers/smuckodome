extends RigidBody3D
## Any physics object: furniture, cakes, grandmas, bees, debris.
## Takes damage from sudden velocity changes, shatters at 0 health.

const Build = preload("res://scripts/build.gd")
const BREAK_DV := 3.5

var game
var eid := 0
var puppet := false
var net_sync := true
var net_flags := 100

var pname := ""
var value := 0
var fragility := 1.0
var health := 1.0
var state := 0  # mode-defined status (e.g. grandma awake), shown by the status label
var ai := ""
var life := -1.0
var data := {}
var dead := false
var radius := 0.5  # rough size, used by tape and grab logic
var last_v := Vector3.ZERO

var _meshes: Array = []
var _base: Array = []
var _label: Label3D = null
var _status: Label3D = null
var _label_h := 1.2
var _shown_hp := -1
var _shown_state := -1
var _tgt_pos := Vector3.ZERO
var _tgt_rot := Quaternion.IDENTITY
var _ai_t := 0.0
var _water = null          # hose stream (Fx.Water), client visual
var _fire = null           # attached flames (data "fx": window / ground / wick), client visual
const Fx = preload("res://scripts/fx.gd")
var _hose_line: MeshInstance3D = null
var _armed := false
const Audio = preload("res://scripts/audio.gd")
const Models = preload("res://scripts/models.gd")
const ModelHull = preload("res://scripts/model_hull.gd")
var _model: Node3D = null
var _extra: Array = []      # extra models (e.g. Grandma sitting in her recliner)
var _walker := false        # character model that walks when it moves


## Draw a Kenney model in place of the primitive shapes, stretched to the same bounding box
## (the collision shapes stay exactly as they were).
func _use_model(name: String, yaw: float, uniform: bool) -> void:
	var box := AABB()
	var first := true
	var parts: Array = data.get("parts", [])
	for i in _meshes.size():
		if i < parts.size() and parts[i] is Dictionary and parts[i].get("keep", false):
			continue   # (a part marked "keep" stays drawn over the model and doesn't size it: a hat, a crown)
		var m := _meshes[i] as MeshInstance3D
		var b := m.transform * m.get_aabb()
		box = b if first else box.merge(b)
		first = false
	if first:
		return
	var fit := box.size
	if absf(fmod(yaw, 180.0)) > 45.0:
		fit = Vector3(fit.z, fit.y, fit.x)
	if name.begins_with("characters/") or data.get("model_fit_h", false):
		fit = Vector3(0, box.size.y * 1.15, 0)   # people: as tall as the prop, whatever their width
	var h := Models.place(self, name, Vector3(box.get_center().x, box.position.y, box.get_center().z), fit, yaw, not uniform)
	if h == null:
		return
	_model = h
	for i in _meshes.size():
		(_meshes[i] as MeshInstance3D).visible = i < parts.size() and parts[i] is Dictionary and parts[i].get("keep", false)
	if Models.play(h, "idle") != null and ai != "":
		_walker = true
	for e in data.get("extra", []):
		var x := Models.place(self, str(e.name), e.get("pos", Vector3.ZERO), Vector3(0, float(e.get("h", 1.0)), 0), float(e.get("yaw", 0.0)))
		if x != null:
			_extra.append(x)
			if e.has("anim"):
				Models.play(x, str(e.anim))


## data "hull": true (with "model"): the box is swapped for the model's own convex pieces (scripts/
## model_hull.gd), fitted the way _use_model() stretches the model over the box, so a car's hood is a hood
## and not a box up to its roof (2026-12-05 hitbox pass). Same on every peer (the server has the .glb).
## "hull_opts": ModelHull.shapes options (default one slice per metre, 0.5 m bands).
func _hull_shapes(d: Dictionary, parts: Array) -> void:
	var p: Dictionary = parts[0]
	if parts.size() != 1 or str(p.get("shape", "box")) != "box":
		return
	var size: Vector3 = p["size"]
	var off: Vector3 = p.get("offset", Vector3.ZERO)
	var yaw := float(d.get("model_yaw", 0.0))
	var fit := size
	if absf(fmod(yaw, 180.0)) > 45.0:
		fit = Vector3(fit.z, fit.y, fit.x)
	var sh := ModelHull.shapes(str(d["model"]), fit, not bool(d.get("model_uniform", false)), d.get("hull_opts", {"slice": 1.0, "band": 0.5}))
	if sh.is_empty():
		return
	for c in get_children():
		if c is CollisionShape3D:
			remove_child(c)
			c.free()
	ModelHull.add_to(self, sh, Transform3D(Basis(Vector3.UP, deg_to_rad(yaw)), off - Vector3(0, size.y * 0.5, 0)))


func setup(d: Dictionary) -> void:
	data = d
	pname = d.get("name", "")
	value = int(d.get("value", 0))
	fragility = float(d.get("fragility", 1.0))
	ai = d.get("ai", "")
	life = float(d.get("life", -1.0))
	mass = float(d.get("mass", 10.0))
	gravity_scale = float(d.get("gravity", 1.0))
	linear_damp = float(d.get("damp", 0.05))
	angular_damp = float(d.get("adamp", 0.4))
	_label_h = float(d.get("label_h", 1.2))
	var pm := PhysicsMaterial.new()
	pm.friction = float(d.get("friction", 0.7))
	pm.bounce = float(d.get("bounce", 0.05))
	physics_material_override = pm
	if d.get("nograb", false):
		set_meta("nograb", true)
	if d.get("lock_tilt", false):
		axis_lock_angular_x = true
		axis_lock_angular_z = true
	if d.get("frozen", false):
		freeze_mode = RigidBody3D.FREEZE_MODE_STATIC
		freeze = true
	if d.has("tool"):
		set_meta("tool", d["tool"])
	if d.get("splat", false) and not puppet:
		contact_monitor = true
		max_contacts_reported = 2
		body_entered.connect(_on_splat)
	var parts: Array = d.get("parts", [])
	if parts.is_empty():
		parts = [d]
	_meshes = Build.add_parts(self, parts, not Net.dedicated)
	radius = Build.parts_radius(parts)
	if d.get("hull", false) and d.has("model"):
		_hull_shapes(d, parts)
	if d.has("model") and not Net.dedicated:
		_use_model(str(d["model"]), float(d.get("model_yaw", 0.0)), bool(d.get("model_uniform", false)))
	if d.has("vel"):
		linear_velocity = d["vel"]
		last_v = linear_velocity
	if Net.dedicated:
		return
	if value > 0:
		for mi in _meshes:
			var mt: StandardMaterial3D = mi.material_override.duplicate()
			mi.material_override = mt
			_base.append(mt.albedo_color)
		# Price tags only show up close (and never right in the camera's face).
		_label = Build.label(self, "", Vector3.ZERO, 30, Color(1, 1, 0.8, 0.9))
		_label.fixed_size = true   # constant on-screen size: never a wall of text in front of the camera
		_label.pixel_size = 0.0009
		_label.outline_size = 10
		_label.top_level = true
		Build.fade_near(_label, 10.5)   # ~3 m in front of you with the default camera
	if d.has("status"):
		_status = Build.label(self, "", Vector3.ZERO, 34, Color(1, 0.7, 0.9))
		_status.fixed_size = true
		_status.pixel_size = 0.001
		_status.outline_size = 12
		_status.top_level = true
		_status.no_depth_test = true
		if d.get("status_flat", false):   # written on a board: world-sized, faces +Z, hidden behind things
			_status.billboard = BaseMaterial3D.BILLBOARD_DISABLED
			_status.fixed_size = false
			_status.pixel_size = 0.006
			_status.no_depth_test = false
			_status.outline_size = 0
			_status.modulate = Color(0.95, 0.95, 0.88)   # chalk
	if d.get("tool", "") == "hose":
		_water = Fx.Water.new()
		add_child(_water)
	if d.has("fx"):
		_fire = Fx.Fire.new(str(d["fx"]))
		add_child(_fire)
		_fire.position = d.get("fx_at", Vector3.ZERO)
	if d.has("anchor"):
		_hose_line = MeshInstance3D.new()
		var cm := CylinderMesh.new()
		cm.top_radius = 0.05
		cm.bottom_radius = 0.05
		cm.height = 1.0
		_hose_line.mesh = cm
		_hose_line.material_override = Build.mat(Color(0.75, 0.2, 0.15))
		_hose_line.top_level = true
		add_child(_hose_line)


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


func _physics_process(dt: float) -> void:
	_sound_tick(dt, 3.5, mass)
	if _walker:
		Models.play(_model, "walk" if Vector2(_snd_v.x, _snd_v.z).length() > 0.4 else "idle")
	if puppet:
		var a := 1.0 - exp(-18.0 * dt)
		global_position = global_position.lerp(_tgt_pos, a)
		global_basis = Basis(global_basis.get_rotation_quaternion().slerp(_tgt_rot, a))
		_update_visual()
		return
	if dead:
		return
	var dv := (linear_velocity - last_v).length()
	last_v = linear_velocity
	if contact_monitor:
		# Splat only after being thrown (held, then let go) or when spawned already flying.
		if int(get_meta("grabbers", 0)) > 0:
			_armed = false
			set_meta("was_held", true)
		elif get_meta("was_held", false) or data.has("vel"):
			_armed = true
	if dv > 1.2:
		game.on_prop_jolt(self, dv)
	# Bumps while someone is carrying it hurt less than drops and throws.
	var limit := BREAK_DV + (2.0 if int(get_meta("grabbers", 0)) > 0 else 0.0)
	if fragility > 0.0 and dv > limit:
		var before := health
		health = maxf(0.0, health - (dv - limit) * 0.07 * fragility)
		game.on_prop_damaged(self, before - health)
		if health <= 0.0:
			_shatter()
			return
	if life > 0.0:
		life -= dt
		if life <= 0.0:
			dead = true
			game.despawn(eid)
			return
	if ai != "":
		_ai_step(dt)
	net_flags = int(round(health * 100.0)) | (state << 8)
	_update_visual()


## Pies and other thrown junk: splat on whatever they hit once flying fast enough.
func _on_splat(body: Node) -> void:
	if dead or not _armed:
		return
	var v := last_v
	if v.length() < 3.0:
		return
	if body.has_meta("is_player"):
		if body.vehicle == null:
			body.apply_central_impulse((v.normalized() * 3.0 + Vector3.UP * 1.5) * body.mass)
			body.knock(0.7)
	elif body.has_meta("is_vehicle"):
		body.apply_central_impulse(v.normalized() * 2.5 * body.mass)
	game.on_splat(self, body)
	dead = true
	game.fx(str(data.get("splat_fx", "splat")), global_position, 0.8)
	game.despawn(eid)


func _shatter() -> void:
	dead = true
	var c: Color = data.get("color", Color(0.6, 0.6, 0.6))
	var parts: Array = data.get("parts", [])
	if not parts.is_empty():
		c = parts[0].get("color", c)
	for i in 5:
		var dir := Vector3(randf_range(-1, 1), randf_range(0.5, 1.5), randf_range(-1, 1))
		game.spawn("prop", global_position + dir * 0.25, {
			"size": Vector3.ONE * randf_range(0.15, 0.32), "color": c.darkened(0.25),
			"mass": 1.0, "fragility": 0.0, "life": 6.0, "vel": dir * 4.0,
		})
	game.despawn(eid)


func _nearest_player():
	var best = null
	var bd := 1e9
	for p in game.players_by_peer.values():
		if not is_instance_valid(p) or p.eliminated:
			continue
		var d: float = p.global_position.distance_squared_to(global_position)
		if d < bd:
			bd = d
			best = p
	return best


func _ai_step(dt: float) -> void:
	_ai_t -= dt
	match ai:
		"bee":
			var tgt = _nearest_player()
			if tgt == null:
				return
			var to: Vector3 = tgt.global_position + Vector3.UP * 0.4 - global_position
			var k := Time.get_ticks_msec() * 0.008 + eid
			var wob := Vector3(sin(k * 1.3), cos(k * 1.7), sin(k * 2.1))
			apply_central_force((to.normalized() * 14.0 + wob * 8.0) * mass)
			if to.length() < 0.9 and _ai_t <= 0.0:
				_ai_t = 0.5
				var push := Vector3(randf_range(-1, 1), 0.5, randf_range(-1, 1)).normalized()
				tgt.apply_central_impulse(push * 2.5 * tgt.mass)
		"hop":
			if _ai_t <= 0.0:
				_ai_t = randf_range(0.6, 1.4)
				apply_central_impulse(Vector3(randf_range(-3, 3), 5.5, randf_range(-3, 3)) * mass)
				apply_torque_impulse(Vector3(0, randf_range(-2, 2), 0) * mass)
		"wander":
			# Party guests: mill about near home, stay upright unless launched.
			var home: Vector3 = data.get("home", Vector3.ZERO)
			if _ai_t <= 0.0:
				_ai_t = randf_range(1.5, 3.5)
				var a := randf() * TAU
				set_meta("wdir", Vector3(cos(a), 0, sin(a)) if randf() < 0.7 else Vector3.ZERO)
			var wdir: Vector3 = get_meta("wdir", Vector3.ZERO)
			var to_home := home - global_position
			to_home.y = 0.0
			if to_home.length() > 4.0:
				wdir = to_home.normalized()
			var hv := Vector3(linear_velocity.x, 0, linear_velocity.z)
			var up := global_basis.y
			if up.dot(Vector3.UP) > 0.3 or hv.length() < 1.0:
				apply_central_force((wdir * 1.4 - hv) * 3.0 * mass)
			apply_torque(up.cross(Vector3.UP) * mass * 25.0 - angular_velocity * mass * 3.0)
		"chase":
			var t = game.entities.get(int(data.get("target", -1)))
			if t == null or not is_instance_valid(t):
				return
			var to: Vector3 = t.global_position - global_position
			to.y = 0.0
			var hv := Vector3(linear_velocity.x, 0, linear_velocity.z)
			apply_central_force((to.normalized() * 6.5 - hv) * 6.0 * mass)
			if to.length() < 1.6 and _ai_t <= 0.0:
				_ai_t = 1.6
				apply_central_impulse((to.normalized() * 4.0 + Vector3.UP * 4.0) * mass)


func _update_visual() -> void:
	if Net.dedicated:
		return
	var hp: int = (net_flags & 255) if puppet else int(round(health * 100.0))
	var st: int = (net_flags >> 8) if puppet else state
	if not _extra.is_empty() and st != _shown_state:
		for x in _extra:
			Models.play(x, "attack-melee-right" if st == 1 else "sit")
	if hp != _shown_hp and not _base.is_empty():
		_shown_hp = hp
		var dmg := (100 - hp) / 100.0
		for i in _meshes.size():
			_meshes[i].material_override.albedo_color = _base[i].lerp(Color(0.2, 0.1, 0.1), dmg * 0.7)
		if _label:
			_label.text = "%s\n$%d" % [pname, int(value * hp / 100.0)]
	if _label:
		_label.global_position = global_position + Vector3.UP * _label_h
	if _water != null:
		_update_stream(st >= 1)
	if _fire != null:
		_fire.drive(hp / 100.0, st / 100.0)   # fires: health = intensity, state = soot left on the wall
	if _hose_line:
		var a: Vector3 = data["anchor"]
		var b := global_position
		var mid := (a + b) * 0.5
		var ln := a.distance_to(b)
		_hose_line.visible = ln > 0.3
		if _hose_line.visible:
			var y := (b - a) / ln
			var x := y.cross(Vector3.FORWARD if absf(y.z) < 0.9 else Vector3.RIGHT).normalized()
			var z := x.cross(y)
			_hose_line.global_transform = Transform3D(Basis(x, y * ln, z), mid)
	if data.get("hp_scale", false) and not _meshes.is_empty():
		var sc := clampf(hp / 100.0, 0.05, 1.0) * (1.0 + sin(Time.get_ticks_msec() * 0.02 + eid) * 0.08)
		for mi in _meshes:
			mi.scale = Vector3.ONE * sc
	if _status:
		if st != _shown_state:
			_shown_state = st
			var texts: Array = data.get("status", [])
			_status.text = texts[st] if st < texts.size() else ""
			_style_status(st)
		_status.global_position = global_position + Vector3.UP * (_label_h + 0.4)


## Status text is quiet by default: small, and only when you're near (`status_near` m from the camera,
## default 14). An alarm (a later state with a "!", e.g. "!! BOOM SOON !!", "STOLEN!") shows from
## anywhere and a bit bigger. `status_far: true` always shows it (order boards, the lunch in Lunch Wars);
## `status_flat: true` writes it flat on a board facing +Z instead of floating (Cookout Line's orders).
func _style_status(st: int) -> void:
	var alarm := st > 0 and _status.text.contains("!")
	if alarm or data.get("status_far", false):
		_status.visibility_range_end = 0.0
	else:
		Build.fade_near(_status, float(data.get("status_near", 14.0)))
	_status.font_size = 30 if data.get("status_flat", false) else (40 if alarm else 32)


# ------------------------------------------------------------------ hose stream (client visual)

const SPRAY_SPEED := 15.0
const SPRAY_UP := 0.75


static func spray_points(xf: Transform3D, n: int, dt: float, up := SPRAY_UP) -> Array:
	var fwd := -xf.basis.z
	fwd.y = 0.0
	fwd = fwd.normalized()
	var v := (fwd + Vector3.UP * up).normalized() * SPRAY_SPEED
	var p0 := xf.origin + fwd * 0.5
	var out: Array = []
	for i in n:
		var t := (i + 1) * dt
		out.append(p0 + v * t + Vector3.DOWN * 4.9 * t * t)
	return out


func _update_stream(on: bool) -> void:
	# Hose state: 0 off, else 1 + aim height * 40 (set by the mode from the holder's camera).
	if on != _water._on:
		_water.set_on(on)
	if not on:
		return
	var st: int = (net_flags >> 8) if puppet else state
	var up := (st - 1) / 40.0 if st > 1 else SPRAY_UP
	var pts := spray_points(global_transform, 16, 0.07, up)
	# Cut the stream where it hits the world (walls, ground). Same rule as the server's spray.
	var space := get_world_3d().direct_space_state
	var prev := global_position
	var hit_i: int = pts.size()
	var hit_pos: Vector3 = pts[pts.size() - 1]
	for i in pts.size():
		var rq := PhysicsRayQueryParameters3D.create(prev, pts[i])
		rq.exclude = [get_rid()]
		rq.collision_mask = 1
		var hit := space.intersect_ray(rq)
		if not hit.is_empty() and not (hit["collider"] is RigidBody3D):
			hit_i = i
			hit_pos = hit["position"]
			break
		prev = pts[i]
	_water.show_arc(global_transform, pts, hit_i, hit_pos, up)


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
