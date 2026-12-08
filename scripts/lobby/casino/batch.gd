extends RefCounted
## Static batching for SMUCKO'S (perf 2026-12-07). The casino is built from ~8,300 small MeshInstance3D boxes and
## cylinders (Build.box / Build.cyl): on the owner's PC drawing them was ~3 ms of render CPU a frame, one
## instance (and with the ink outline, two draws) each. After the build, every part nobody can touch any more is
## folded into a MultiMeshInstance3D per (place, shape, material look): same mesh, same material settings except
## the colour, which goes in the per-instance colour. The look stays the same:
##   - each instance keeps its own transform, so the triplanar surface textures (object space) map as before;
##   - the colour goes through vertex_color_use_as_albedo + vertex_color_is_srgb (the same albedo_color maths);
##   - the ink outline gets a copy of its shader that reads the box's half size from the instance's custom data.
## A part is left alone when anything could change it later: a script variable holds it (or a node between it
## and its anchor), it has a name (get_node / find_child), children, a script, it's hidden, it's transparent, or
## its material is held by a script (blinking lamps). The MultiMesh goes under the part's anchor: the nearest
## ancestor that is named, scripted or held by a script, so whatever moves or hides that ancestor still moves
## or hides the batch. --no-batch switches it off (comparison shots).

const Build = preload("res://scripts/build.gd")

static var enabled: bool = not OS.get_cmdline_user_args().has("--no-batch")
static var _base_mats := {}     # material signature -> the shared colour-from-instance copy
static var _sig_cache := {}     # material -> signature ("" = not batchable)
static var _ink_mm: ShaderMaterial = null

const SCAN_PARTS := 8           # the scan and the fold each run as this many build steps (casino.gd build_steps)
const FOLD_PARTS := 4
var stats := {"meshes": 0, "candidates": 0, "batched": 0, "multimeshes": 0, "freed_wrappers": 0, "ms": 0.0}
var root: Node
var _held_ids := {}
var _parts: Array = []          # root's children, split into SCAN_PARTS
var _groups := {}               # anchor id|key -> [anchor, group data, [mi...]]
var _keys: Array = []


## The batch as [name, step] build parts: who holds what, the scan in parts, the folding in parts.
static func steps_for(r: Node) -> Array:
	var b = load("res://scripts/lobby/casino/batch.gd").new()
	b.root = r
	if not enabled or Net.dedicated:
		return []
	var out: Array = [["batch.held", b._step_held]]
	for i in SCAN_PARTS:
		out.append(["batch.scan%d" % i, b._step_scan.bind(i)])
	for i in FOLD_PARTS:
		out.append(["batch.fold%d" % i, b._step_fold.bind(i)])
	r.set_meta("batch", b)
	return out


func _timed(t0: int) -> void:
	stats.ms = snappedf(float(stats.ms) + (Time.get_ticks_usec() - t0) / 1000.0, 0.1)


func _step_held() -> void:
	var t0 := Time.get_ticks_usec()
	_held_ids = _held(root)
	_parts = root.get_children()
	_timed(t0)


func _step_scan(part: int) -> void:
	var t0 := Time.get_ticks_usec()
	var stack: Array = []
	for i in _parts.size():
		if i % SCAN_PARTS == part and is_instance_valid(_parts[i]):
			stack.append(_parts[i])
	while not stack.is_empty():
		var n: Node = stack.pop_back()
		if n is Node3D and not (n as Node3D).visible:
			continue   # (hidden: whatever shows it again later must find it as it is)
		for c in n.get_children():
			stack.append(c)
		if n is MeshInstance3D:
			stats.meshes += 1
			var g = _candidate(n as MeshInstance3D, _held_ids, root)
			if g == null:
				continue
			stats.candidates += 1
			var key: String = "%d|%s" % [(g[0] as Node).get_instance_id(), g[1]]
			if not _groups.has(key):
				_groups[key] = [g[0], g[2], []]
				_keys.append(key)
			_groups[key][2].append(n)
	_timed(t0)


func _step_fold(part: int) -> void:
	var t0 := Time.get_ticks_usec()
	for i in _keys.size():
		if i % FOLD_PARTS != part:
			continue
		var e: Array = _groups[_keys[i]]
		if (e[2] as Array).size() >= 2 and is_instance_valid(e[0]):
			_fold(e[0], e[1], e[2])
	if part == FOLD_PARTS - 1:
		_groups.clear()
		_keys.clear()
		_held_ids.clear()
		_parts.clear()
		if root.has_meta("batch"):
			root.remove_meta("batch")
	_timed(t0)


## Every node (and material) a script under root holds in a variable, at any depth of arrays, dictionaries and
## helper objects (Keypad, button entries...).
static func _held(root: Node) -> Dictionary:
	var held := {}
	var seen := {}
	var stack: Array = [root]
	while not stack.is_empty():
		var n: Node = stack.pop_back()
		for c in n.get_children():
			stack.append(c)
		if n.get_script() != null:
			_scan_obj(n, held, seen, 0)
	return held


static func _scan_obj(o: Object, held: Dictionary, seen: Dictionary, depth: int) -> void:
	if seen.has(o.get_instance_id()):
		return
	seen[o.get_instance_id()] = true
	for p in o.get_property_list():
		if not (int(p.usage) & PROPERTY_USAGE_SCRIPT_VARIABLE):
			continue
		_scan_val(o.get(p.name), held, seen, depth)


static func _scan_val(v, held: Dictionary, seen: Dictionary, depth: int) -> void:
	if depth > 6:
		return
	match typeof(v):
		TYPE_OBJECT:
			if v == null or not is_instance_valid(v):
				return
			if v is Node:
				held[(v as Node).get_instance_id()] = true
			elif v is Material:
				held[(v as Material).get_instance_id()] = true
			elif v is RefCounted and (v as Object).get_script() != null:
				_scan_obj(v, held, seen, depth + 1)   # (a helper object: what it holds counts too)
		TYPE_ARRAY:
			for x in v:
				_scan_val(x, held, seen, depth + 1)
		TYPE_DICTIONARY:
			for k in v:
				_scan_val(k, held, seen, depth + 1)
				_scan_val(v[k], held, seen, depth + 1)


## [anchor, group key, group data] if mi can be folded, else null.
static func _candidate(mi: MeshInstance3D, held: Dictionary, root: Node):
	if not _loose(mi, held) or mi.get_child_count() > 0:
		return null
	var mesh := mi.mesh
	if not (mesh is BoxMesh or mesh is CylinderMesh or mesh is SphereMesh or mesh is TorusMesh):
		return null
	if mesh.get_surface_count() != 1 or mi.get_surface_override_material(0) != null:
		return null
	var mat = mi.material_override
	if mat == null or not (mat is StandardMaterial3D) or held.has(mat.get_instance_id()):
		return null
	var sig := _sig(mat)
	if sig == "":
		return null
	var ov = mi.material_overlay
	if ov != null and ov != Build.outline_mat():
		return null
	if mi.transparency != 0.0 or mi.layers != 1 or mi.cast_shadow != GeometryInstance3D.SHADOW_CASTING_SETTING_ON \
			or mi.gi_mode != GeometryInstance3D.GI_MODE_STATIC or mi.lod_bias != 1.0 or mi.extra_cull_margin != 0.0 \
			or mi.sorting_offset != 0.0 or mi.custom_aabb != AABB():
		return null
	# Up from mi: every node on the way must be a loose wrapper (unnamed, no script, nobody holds it, shown); the
	# first one that isn't is the anchor.
	var anchor: Node = mi.get_parent()
	while anchor != root and _loose(anchor, held) and (anchor is Node3D) and anchor.get_parent() is Node3D:
		anchor = anchor.get_parent()
	if not (anchor is Node3D):
		return null
	var vr := "%s,%s,%s,%s,%d" % [mi.visibility_range_begin, mi.visibility_range_end, mi.visibility_range_begin_margin,
		mi.visibility_range_end_margin, mi.visibility_range_fade_mode]
	var key := "%s|%s|%s|%s" % [_mesh_key(mesh), sig, "ink" if ov != null else "", vr]
	return [anchor, key, {"mesh": mesh, "mat": mat, "ink": ov != null, "mi": mi}]


## Unnamed, no script, nobody holds it, shown, and a plain node (a mesh, a Node3D, a StaticBody3D: nothing that
## moves by itself).
static func _loose(n: Node, held: Dictionary) -> bool:
	return str(n.name).begins_with("@") and n.get_script() == null and not held.has(n.get_instance_id()) \
		and n.get_class() in ["MeshInstance3D", "Node3D", "StaticBody3D"] and (n as Node3D).visible \
		and n.get_meta_list().is_empty() and n.get_groups().is_empty()


static func _mesh_key(m: Mesh) -> String:
	if m is BoxMesh:
		var b := m as BoxMesh
		return "box%s/%d,%d,%d" % [b.size, b.subdivide_width, b.subdivide_height, b.subdivide_depth]
	if m is CylinderMesh:
		var c := m as CylinderMesh
		return "cyl%s,%s,%s,%d,%d,%s,%s" % [c.top_radius, c.bottom_radius, c.height, c.radial_segments, c.rings, c.cap_top, c.cap_bottom]
	if m is SphereMesh:
		var s := m as SphereMesh
		return "sph%s,%s,%d,%d,%s" % [s.radius, s.height, s.radial_segments, s.rings, s.is_hemisphere]
	var t := m as TorusMesh
	return "tor%s,%s,%d,%d" % [t.inner_radius, t.outer_radius, t.rings, t.ring_segments]


## A material's settings without its albedo colour ("" = can't take the colour from the instance). The settings
## compared are every StandardMaterial3D property the game's code sets anywhere (tools: grep), plus the ones a
## glance at the look depends on; the rest stay at their defaults in code-built materials.
const SIG_PROPS := ["render_priority", "transparency", "blend_mode", "cull_mode", "depth_draw_mode", "no_depth_test",
	"shading_mode", "diffuse_mode", "specular_mode", "albedo_texture", "albedo_texture_force_srgb", "metallic",
	"metallic_specular", "metallic_texture", "roughness", "roughness_texture", "emission_enabled", "emission",
	"emission_energy_multiplier", "emission_operator", "emission_texture", "normal_enabled", "normal_texture", "rim_enabled",
	"rim", "rim_tint", "clearcoat_enabled", "clearcoat", "clearcoat_roughness", "ao_enabled", "heightmap_enabled",
	"uv1_scale", "uv1_offset", "uv1_triplanar", "uv1_triplanar_sharpness", "uv1_world_triplanar", "uv2_scale",
	"texture_filter", "texture_repeat", "billboard_mode", "grow", "grow_amount", "fixed_size", "use_point_size",
	"disable_receive_shadows", "disable_ambient_light", "disable_fog", "distance_fade_mode", "proximity_fade_enabled",
	"detail_enabled", "subsurf_scatter_enabled", "backlight_enabled", "refraction_enabled", "anisotropy_enabled",
	"alpha_antialiasing_mode", "shadow_to_opacity", "stencil_mode", "vertex_color_use_as_albedo", "next_pass"]


static func _sig(m: StandardMaterial3D) -> String:
	if _sig_cache.has(m):
		return _sig_cache[m]
	var s := ""
	if m.transparency == BaseMaterial3D.TRANSPARENCY_DISABLED and not m.vertex_color_use_as_albedo and m.albedo_color.a >= 0.999 \
			and m.next_pass == null:
		var parts: PackedStringArray = []
		for p in SIG_PROPS:
			var v = m.get(p)
			parts.append(str(v.get_instance_id()) if v is Object else str(v))
		s = "|".join(parts)
	_sig_cache[m] = s
	return s


## The shared copy of a material that takes its colour from the instance.
static func _base(m: StandardMaterial3D) -> StandardMaterial3D:
	var sig := _sig(m)
	if not _base_mats.has(sig):
		var b := m.duplicate() as StandardMaterial3D
		b.albedo_color = Color(1, 1, 1, 1)
		b.vertex_color_use_as_albedo = true
		b.vertex_color_is_srgb = true
		_base_mats[sig] = b
	return _base_mats[sig]


## The ink outline for a batch: the same shader, the box's half size from INSTANCE_CUSTOM.
static func _ink() -> ShaderMaterial:
	if _ink_mm == null:
		var src := Build.outline_mat()
		var code: String = src.shader.code
		code = code.replace("instance uniform vec3 half_ext = vec3(0.0);", "")
		code = code.replace("void vertex() {", "void vertex() {\n\tvec3 half_ext = INSTANCE_CUSTOM.xyz;")
		var sh := Shader.new()
		sh.code = code
		_ink_mm = ShaderMaterial.new()
		_ink_mm.shader = sh
		for p in ["ink", "width"]:
			var v = src.get_shader_parameter(p)
			if v != null:
				_ink_mm.set_shader_parameter(p, v)
	return _ink_mm


func _fold(anchor: Node3D, d: Dictionary, mis: Array) -> void:
	var mi0: MeshInstance3D = d.mi
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.use_colors = true
	mm.use_custom_data = bool(d.ink)
	mm.mesh = d.mesh
	mm.instance_count = mis.size()
	var inv := anchor.global_transform.affine_inverse()
	for i in mis.size():
		var mi: MeshInstance3D = mis[i]
		mm.set_instance_transform(i, inv * mi.global_transform)
		mm.set_instance_color(i, (mi.material_override as StandardMaterial3D).albedo_color)
		if d.ink:
			var he = mi.get_instance_shader_parameter("half_ext")
			mm.set_instance_custom_data(i, Color(he.x, he.y, he.z, 0.0) if he is Vector3 else Color(0, 0, 0, 0))
	var mmi := MultiMeshInstance3D.new()
	mmi.multimesh = mm
	mmi.material_override = _base(d.mat)
	if d.ink:
		mmi.material_overlay = _ink()
	mmi.visibility_range_begin = mi0.visibility_range_begin
	mmi.visibility_range_end = mi0.visibility_range_end
	mmi.visibility_range_begin_margin = mi0.visibility_range_begin_margin
	mmi.visibility_range_end_margin = mi0.visibility_range_end_margin
	mmi.visibility_range_fade_mode = mi0.visibility_range_fade_mode
	if Net.lab == "casino_area_batch_client":   # (the batching lab: headless MultiMeshes keep no data to read back)
		var lab_parts: Array = []
		for i in mis.size():
			lab_parts.append([inv * (mis[i] as MeshInstance3D).global_transform,
				((mis[i] as MeshInstance3D).material_override as StandardMaterial3D).albedo_color])
		mmi.set_meta("lab_parts", lab_parts)
	anchor.add_child(mmi)
	stats.multimeshes += 1
	stats.batched += mis.size()
	for mi in mis:
		var p: Node = mi.get_parent()
		p.remove_child(mi)
		mi.free()
		# an empty plain wrapper (Build.box(..., collide = false)) goes too; a StaticBody3D keeps its collider
		while p != anchor and p.get_child_count() == 0 and p.get_class() == "Node3D" and str(p.name).begins_with("@"):
			var up: Node = p.get_parent()
			up.remove_child(p)
			p.free()
			stats.freed_wrappers += 1
			p = up
