extends RefCounted
## Client-side effects. Purely visual, never networked state.
## spawn(): one-shot puffs. Fire / Water: persistent emitters that props attach (data "fx", hoses).

static var _soft: Texture2D = null
static var _flame: Texture2D = null
static var _mats := {}


## Soft round sprite shared by every particle effect.
static func soft_tex() -> Texture2D:
	if _soft == null:
		var g := Gradient.new()
		g.set_color(0, Color(1, 1, 1, 1))
		g.set_color(1, Color(1, 1, 1, 0))
		g.add_point(0.45, Color(1, 1, 1, 0.55))
		var t := GradientTexture2D.new()
		t.gradient = g
		t.fill = GradientTexture2D.FILL_RADIAL
		t.fill_from = Vector2(0.5, 0.5)
		t.fill_to = Vector2(1.0, 0.5)
		t.width = 64
		t.height = 64
		_soft = t
	return _soft


## Cartoon flame tongue: solid in the middle, quick soft edge.
static func flame_tex() -> Texture2D:
	if _flame == null:
		var g := Gradient.new()
		g.set_color(0, Color(1, 1, 1, 1))
		g.set_color(1, Color(1, 1, 1, 0))
		g.add_point(0.55, Color(1, 1, 1, 0.95))
		g.add_point(0.8, Color(1, 1, 1, 0.45))
		var t := GradientTexture2D.new()
		t.gradient = g
		t.fill = GradientTexture2D.FILL_RADIAL
		t.fill_from = Vector2(0.5, 0.5)
		t.fill_to = Vector2(1.0, 0.5)
		t.width = 64
		t.height = 64
		_flame = t
	return _flame


## Billboard particle material: "add" glows (halos, sparks), "mix" for flames, smoke, water and steam.
static func sprite_mat(blend: String, tex := "soft") -> StandardMaterial3D:
	var key := blend + tex
	if _mats.has(key):
		return _mats[key]
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.blend_mode = BaseMaterial3D.BLEND_MODE_ADD if blend == "add" else BaseMaterial3D.BLEND_MODE_MIX
	m.billboard_mode = BaseMaterial3D.BILLBOARD_PARTICLES
	m.vertex_color_use_as_albedo = true
	m.albedo_texture = flame_tex() if tex == "flame" else soft_tex()
	m.depth_draw_mode = BaseMaterial3D.DEPTH_DRAW_DISABLED
	_mats[key] = m
	return m


static func ramp(points: Array) -> GradientTexture1D:
	var g := Gradient.new()
	g.offsets = PackedFloat32Array(points.map(func(p): return p[0]))
	g.colors = PackedColorArray(points.map(func(p): return p[1]))
	var t := GradientTexture1D.new()
	t.gradient = g
	return t


static func curve(a: float, b: float, mid := -1.0) -> CurveTexture:
	var c := Curve.new()
	c.add_point(Vector2(0, a))
	if mid >= 0.0:
		c.add_point(Vector2(0.3, mid))
	c.add_point(Vector2(1, b))
	var t := CurveTexture.new()
	t.curve = c
	return t


## A particle emitter. o: amount, life, blend, vel [min,max], dir, spread, grav, scale [min,max],
## scale_curve, colors (ramp points), box / sphere emission, one_shot, local.
static func emitter(o: Dictionary) -> GPUParticles3D:
	var p := GPUParticles3D.new()
	p.amount = int(o.get("amount", 16))
	p.lifetime = float(o.get("life", 1.0))
	p.local_coords = bool(o.get("local", false))
	p.one_shot = bool(o.get("one_shot", false))
	p.explosiveness = float(o.get("burst", 0.0))
	p.randomness = 0.5
	p.fixed_fps = 30
	p.visibility_aabb = AABB(Vector3(-8, -8, -8), Vector3(16, 16, 16))
	var pm := ParticleProcessMaterial.new()
	var v: Array = o.get("vel", [1.0, 2.0])
	pm.initial_velocity_min = v[0]
	pm.initial_velocity_max = v[1]
	pm.direction = o.get("dir", Vector3.UP)
	pm.spread = float(o.get("spread", 15.0))
	pm.gravity = o.get("grav", Vector3(0, -9.8, 0))
	pm.damping_min = float(o.get("damp", 0.0))
	pm.damping_max = float(o.get("damp", 0.0))
	var s: Array = o.get("scale", [0.5, 1.0])
	pm.scale_min = s[0]
	pm.scale_max = s[1]
	if o.has("scale_curve"):
		pm.scale_curve = o["scale_curve"]
	if o.has("colors"):
		pm.color_ramp = ramp(o["colors"])
	pm.angle_min = -180.0
	pm.angle_max = 180.0
	if o.has("box"):
		pm.emission_shape = ParticleProcessMaterial.EMISSION_SHAPE_BOX
		pm.emission_box_extents = o["box"]
	elif o.has("sphere"):
		pm.emission_shape = ParticleProcessMaterial.EMISSION_SHAPE_SPHERE
		pm.emission_sphere_radius = o["sphere"]
	if o.get("collide", false):
		pm.collision_mode = ParticleProcessMaterial.COLLISION_HIDE_ON_CONTACT
		p.collision_base_size = 0.05
	p.process_material = pm
	var q := QuadMesh.new()
	q.size = o.get("quad", Vector2.ONE)
	q.material = sprite_mat(o.get("blend", "mix"), o.get("tex", "soft"))
	p.draw_pass_1 = q
	return p


static var _puff_mesh: SphereMesh = null


## One-shot effects (boom, poof, splash, fire, steam...).
static func spawn(parent: Node, kind: String, pos: Vector3, size := 1.0) -> void:
	match kind:
		"steam", "fire", "molotov", "splash":
			_burst(parent, kind, pos, size)
			if kind != "molotov":
				return
	var mi := MeshInstance3D.new()
	if _puff_mesh == null:   # (one shared sphere: a new SphereMesh per puff was a mesh build + upload each time)
		_puff_mesh = SphereMesh.new()
		_puff_mesh.radius = 0.5
		_puff_mesh.height = 1.0
	mi.mesh = _puff_mesh
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	var color := Color(1, 1, 1, 0.8)
	var grow := 2.0
	var life := 0.4
	match kind:
		"boom":
			color = Color(1.0, 0.55, 0.1, 0.9)
			grow = 7.0
			life = 0.55
		"molotov":
			color = Color(1.0, 0.6, 0.15, 0.85)
			grow = 3.2
			life = 0.35
		"poof":
			# (softer grey and thinner, 2026-12-05 PC run: the 2 m pure-white sphere over-bloomed on a real GPU)
			color = Color(0.8, 0.8, 0.82, 0.42)
			grow = 2.5
		"tape":
			color = Color(0.75, 0.75, 0.8, 0.9)
			grow = 1.2
			life = 0.3
		"splat":
			color = Color(1.0, 0.95, 0.85, 0.95)
			grow = 2.2
			life = 0.35
	m.albedo_color = color
	mi.material_override = m
	parent.add_child(mi)
	mi.global_position = pos
	mi.scale = Vector3.ONE * 0.2 * size
	var tw := mi.create_tween()
	tw.set_parallel(true)
	tw.tween_property(mi, "scale", Vector3.ONE * grow * size, life).set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_CUBIC)
	tw.tween_property(m, "albedo_color:a", 0.0, life)
	tw.chain().tween_callback(mi.queue_free)


static func _burst(parent: Node, kind: String, pos: Vector3, size: float) -> void:
	var o := {"one_shot": true, "burst": 0.9}
	match kind:
		"steam":
			o.merge({"amount": 18, "life": 1.6, "vel": [1.0, 2.5], "spread": 50.0, "grav": Vector3(0, 1.2, 0), "damp": 1.5,
				"scale": [0.4, 0.8], "scale_curve": curve(0.5, 2.0), "sphere": 0.4,
				"colors": [[0.0, Color(1, 1, 1, 0.0)], [0.15, Color(0.92, 0.94, 0.97, 0.7)], [1.0, Color(0.85, 0.87, 0.9, 0.0)]]})
		"fire", "molotov":
			o.merge({"amount": 28, "life": 0.8, "vel": [2.0, 5.5], "spread": 70.0, "grav": Vector3(0, 2.0, 0), "damp": 3.0,
				"scale": [0.5, 1.0], "scale_curve": curve(1.0, 0.1), "sphere": 0.3, "tex": "flame",
				"colors": [[0.0, Color(1, 0.92, 0.45, 1)], [0.35, Color(1, 0.5, 0.1, 1)], [0.75, Color(0.85, 0.2, 0.05, 0.8)], [1.0, Color(0.3, 0.06, 0.02, 0)]]})
		"splash":
			o.merge({"amount": 30, "life": 0.8, "vel": [2.0, 5.0], "spread": 60.0, "scale": [0.12, 0.3], "sphere": 0.3,
				"colors": [[0.0, Color(0.85, 0.95, 1, 0.9)], [1.0, Color(0.6, 0.8, 1, 0)]]})
	var p := emitter(o)
	parent.add_child(p)
	p.global_position = pos
	p.scale = Vector3.ONE * size
	p.emitting = true
	p.finished.connect(p.queue_free)


# ------------------------------------------------------------------ fire

## A fire that a prop carries. kind "window": flames out of a window, glow, soot on the wall.
## "ground": a burning puddle. "wick": the little flame on a molotov.
class Fire extends Node3D:
	var kind := "window"
	var flames: GPUParticles3D
	var smoke: GPUParticles3D = null
	var embers: GPUParticles3D = null
	var halo: GPUParticles3D = null
	var light: OmniLight3D = null
	var glow: MeshInstance3D = null
	var soot: MeshInstance3D = null
	var _glow_mat: StandardMaterial3D
	var _soot_mat: StandardMaterial3D
	var _i := 0.0
	var _t := 0.0

	func _init(k: String) -> void:
		kind = k
		var F = load("res://scripts/fx.gd")
		var flame_cols := [[0.0, Color(1, 0.9, 0.45, 0.0)], [0.05, Color(1, 0.82, 0.25, 1)], [0.22, Color(1, 0.5, 0.06, 1)],
			[0.55, Color(0.95, 0.25, 0.03, 0.95)], [0.85, Color(0.55, 0.08, 0.02, 0.6)], [1.0, Color(0.2, 0.04, 0.02, 0)]]
		if kind == "wick":
			flames = F.emitter({"amount": 10, "life": 0.4, "vel": [0.4, 0.9], "spread": 10.0, "grav": Vector3(0, 1.5, 0),
				"scale": [0.1, 0.16], "scale_curve": F.curve(1.0, 0.1), "sphere": 0.02, "tex": "flame", "quad": Vector2(0.7, 1.1), "colors": flame_cols})
			add_child(flames)
			flames.emitting = true
			return
		var big := kind == "window"
		flames = F.emitter({"amount": 34 if big else 24, "life": 0.9, "vel": [1.0, 2.2], "spread": 12.0, "grav": Vector3(0, 2.0, 0),
			"damp": 0.5, "scale": [0.4, 0.7], "scale_curve": F.curve(0.7, 0.15, 1.0), "tex": "flame", "quad": Vector2(0.7, 1.2),
			"colors": flame_cols, "box": Vector3(0.7, 0.35, 0.1) if big else Vector3(0.9, 0.05, 0.9)})
		flames.position = Vector3(0, -0.1, 0.1) if big else Vector3.ZERO
		add_child(flames)
		halo = F.emitter({"amount": 4, "life": 0.7, "vel": [0.2, 0.5], "spread": 20.0, "grav": Vector3.ZERO, "scale": [2.2, 2.8],
			"blend": "add", "sphere": 0.2, "colors": [[0.0, Color(1, 0.5, 0.1, 0)], [0.3, Color(1, 0.5, 0.15, 0.22)], [1.0, Color(1, 0.4, 0.1, 0)]]})
		halo.position = Vector3(0, 0.4, 0.2)
		add_child(halo)
		smoke = F.emitter({"amount": 26 if big else 12, "life": 4.0, "vel": [1.4, 2.2], "spread": 14.0, "grav": Vector3(0.4, 0.4, 0),
			"damp": 0.3, "scale": [1.0, 1.5], "scale_curve": F.curve(0.6, 3.8), "box": Vector3(0.6, 0.2, 0.2), "tex": "flame",
			"colors": [[0.0, Color(0.08, 0.07, 0.07, 0)], [0.08, Color(0.1, 0.09, 0.09, 0.85)], [0.5, Color(0.2, 0.19, 0.19, 0.6)], [1.0, Color(0.38, 0.38, 0.38, 0)]]})
		smoke.position = Vector3(0, 1.1 if big else 0.6, 0.1)
		add_child(smoke)
		embers = F.emitter({"amount": 10, "life": 1.6, "vel": [1.5, 3.5], "spread": 35.0, "grav": Vector3(0.3, 0.8, 0), "damp": 0.5,
			"scale": [0.05, 0.09], "blend": "add", "box": Vector3(0.7, 0.3, 0.2),
			"colors": [[0.0, Color(1, 0.85, 0.4, 1)], [0.7, Color(1, 0.4, 0.05, 1)], [1.0, Color(1, 0.2, 0, 0)]]})
		add_child(embers)
		light = OmniLight3D.new()
		light.light_color = Color(1.0, 0.55, 0.2)
		light.omni_range = 6.0
		light.shadow_enabled = false
		light.position = Vector3(0, 0.3, 0.6)
		add_child(light)
		if big:
			# Glow in the window pane, soot on the wall above it.
			_glow_mat = StandardMaterial3D.new()
			_glow_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
			_glow_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
			_glow_mat.albedo_color = Color(1.0, 0.55, 0.15, 0.0)
			glow = MeshInstance3D.new()
			var q := QuadMesh.new()
			q.size = Vector2(1.7, 1.3)
			glow.mesh = q
			glow.material_override = _glow_mat
			glow.position = Vector3(0, 0, -0.25)
			add_child(glow)
			_soot_mat = StandardMaterial3D.new()
			_soot_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
			_soot_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
			_soot_mat.albedo_texture = F.soft_tex()
			_soot_mat.albedo_color = Color(0.05, 0.04, 0.04, 0.0)
			soot = MeshInstance3D.new()
			var sq := QuadMesh.new()
			sq.size = Vector2(3.0, 2.4)
			soot.mesh = sq
			soot.material_override = _soot_mat
			soot.position = Vector3(0, 0.7, -0.24)
			add_child(soot)
		drive(0.0, 0.0)

	## intensity 0..1 (0 = out), burnt 0..1 (soot left behind).
	func drive(intensity: float, burnt := 0.0) -> void:
		_i = intensity
		var on := intensity > 0.02
		flames.emitting = on
		if kind == "wick":
			return
		flames.amount_ratio = clampf(0.35 + intensity * 0.65, 0.0, 1.0)
		flames.scale = Vector3.ONE * lerpf(0.55, 1.35, intensity)
		smoke.emitting = on
		smoke.amount_ratio = clampf(0.3 + intensity, 0.0, 1.0)
		embers.emitting = on and intensity > 0.4
		halo.emitting = on
		light.visible = on
		if glow:
			_glow_mat.albedo_color.a = intensity * 0.9
			_soot_mat.albedo_color.a = clampf(burnt, 0.0, 1.0) * 0.85

	func _process(dt: float) -> void:
		_t += dt
		if light and light.visible:
			light.light_energy = _i * (1.2 + sin(_t * 17.0) * 0.2 + sin(_t * 7.3) * 0.3)


# ------------------------------------------------------------------ water

## A hose's stream: a shimmering tube along the arc, droplets, and a splash where it lands.
class Water extends Node3D:
	const SEG := 18
	static var _shader: Shader = null
	var tube: MeshInstance3D
	var im: ImmediateMesh
	var drops: GPUParticles3D
	var splash: GPUParticles3D
	var mist: GPUParticles3D
	var _on := false

	func _init() -> void:
		var F = load("res://scripts/fx.gd")
		top_level = true
		im = ImmediateMesh.new()
		tube = MeshInstance3D.new()
		tube.mesh = im
		tube.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		# (one Shader shared by every hose: a new Shader per stream was a fresh GPU compile, a hitch each time
		# someone picked up a hose; 2026-12-05 perf pass)
		if _shader == null:
			_shader = Shader.new()
			_shader.code = """shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_mix;
void fragment() {
	float rim = 1.0 - abs(dot(NORMAL, VIEW));
	float s = 0.5 + 0.5 * sin(UV.x * 55.0 - TIME * 38.0 + UV.y * 6.2832);
	ALBEDO = mix(vec3(0.3, 0.62, 1.0), vec3(0.85, 0.95, 1.0), s * 0.45 + rim * 0.25);
	ALPHA = clamp((0.25 + 0.2 * s + rim * 0.4) * (1.0 - UV.x * 0.5), 0.0, 0.8);
}"""
		var sm := ShaderMaterial.new()
		sm.shader = _shader
		tube.material_override = sm
		add_child(tube)
		drops = F.emitter({"amount": 90, "life": 1.1, "vel": [13.0, 16.0], "spread": 4.5, "scale": [0.08, 0.18],
			"scale_curve": F.curve(0.6, 1.5), "collide": true,
			"colors": [[0.0, Color(0.6, 0.82, 1, 0.9)], [1.0, Color(0.5, 0.75, 1, 0.35)]]})
		add_child(drops)
		splash = F.emitter({"amount": 40, "life": 0.7, "vel": [2.0, 4.5], "spread": 65.0, "scale": [0.1, 0.25], "sphere": 0.25,
			"colors": [[0.0, Color(0.9, 0.97, 1, 0.9)], [1.0, Color(0.7, 0.85, 1, 0)]]})
		add_child(splash)
		mist = F.emitter({"amount": 6, "life": 1.0, "vel": [0.5, 1.2], "spread": 80.0, "grav": Vector3(0, 0.4, 0), "damp": 1.0,
			"scale": [0.5, 0.8], "scale_curve": F.curve(0.6, 1.6), "sphere": 0.25,
			"colors": [[0.0, Color(1, 1, 1, 0)], [0.2, Color(0.85, 0.93, 1, 0.3)], [1.0, Color(0.85, 0.93, 1, 0)]]})
		add_child(mist)
		set_on(false)

	func set_on(on: bool) -> void:
		_on = on
		tube.visible = on
		drops.emitting = on
		splash.emitting = on
		mist.emitting = on

	## pts: the arc from the nozzle; cut short where it hits something.
	func show_arc(nozzle: Transform3D, pts: Array, hit_i: int, hit_pos: Vector3, up: float) -> void:
		var fwd := -nozzle.basis.z
		fwd.y = 0.0
		fwd = fwd.normalized()
		drops.global_transform = Transform3D(Basis.looking_at(fwd, Vector3.UP), nozzle.origin + fwd * 0.5)
		(drops.process_material as ParticleProcessMaterial).direction = Vector3(0, up, -1).normalized()
		var path: Array = [nozzle.origin + fwd * 0.45]
		for i in pts.size():
			if i >= hit_i:
				path.append(hit_pos)
				break
			path.append(pts[i])
		splash.global_position = hit_pos
		mist.global_position = hit_pos
		im.clear_surfaces()
		if path.size() < 2:
			return
		im.surface_begin(Mesh.PRIMITIVE_TRIANGLES)
		var n := path.size()
		var sides := 6
		var rings: Array = []
		for i in n:
			var a: Vector3 = path[i]
			var b: Vector3 = path[mini(i + 1, n - 1)] if i < n - 1 else path[i]
			var tng: Vector3 = (b - a) if i < n - 1 else (a - (path[i - 1] as Vector3))
			tng = tng.normalized()
			var side := tng.cross(Vector3.UP)
			if side.length() < 0.01:
				side = Vector3.RIGHT
			side = side.normalized()
			var upv := side.cross(tng).normalized()
			var r := lerpf(0.06, 0.2, float(i) / (n - 1))
			var ring: Array = []
			for k in sides:
				var ang := TAU * k / sides
				ring.append(a + (side * cos(ang) + upv * sin(ang)) * r)
			rings.append(ring)
		for i in n - 1:
			var u0 := float(i) / (n - 1)
			var u1 := float(i + 1) / (n - 1)
			for k in sides:
				var k2 := (k + 1) % sides
				var v0 := float(k) / sides
				var v1 := float(k + 1) / sides
				var p00: Vector3 = rings[i][k]
				var p01: Vector3 = rings[i][k2]
				var p10: Vector3 = rings[i + 1][k]
				var p11: Vector3 = rings[i + 1][k2]
				var c0: Vector3 = path[i]
				var c1: Vector3 = path[i + 1]
				for tri in [[p00, u0, v0, c0], [p10, u1, v0, c1], [p11, u1, v1, c1], [p00, u0, v0, c0], [p11, u1, v1, c1], [p01, u0, v1, c0]]:
					im.surface_set_normal(((tri[0] as Vector3) - (tri[3] as Vector3)).normalized())
					im.surface_set_uv(Vector2(tri[1], tri[2]))
					im.surface_add_vertex(tri[0])
		im.surface_end()
