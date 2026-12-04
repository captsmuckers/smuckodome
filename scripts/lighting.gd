extends RefCounted
## The game's look: afternoon sky, warm sun, sky ambient, AO, fog, tonemap + colour grade, bloom.
## Lighting.setup(parent) adds the WorldEnvironment and the sun (game.gd, the menu backdrop).
## Lighting.apply_quality(tree) re-applies the Graphics quality preset (Settings > Video) to every
## environment and sun. Lighting.for_mode(tree, mode_id) applies a mode's small tweaks (MODE_LOOK).
##
## Quality (Video "quality"): low / medium / high.
##   low:    2 blended shadow cascades over 45 m, hard-ish shadows, no SSAO/SSIL, no bloom.
##   medium: 4 blended cascades over 70 m, soft PCF, half-res SSAO, bloom. (default)
##   high:   4 blended cascades, soft sun (angular size), SSAO + SSIL.
## Shadows (playtest 2026-11-29, tuned on before/after screenshots): every preset blends its cascade
## splits (an unblended split is the line that swept across the lobby houses as you moved). The first
## cascade reaches 12.6 m, past the orbit camera's player (7.5-8 m), so your own shadow uses the sharpest
## map. Bias 0.05 / normal bias 0.5 on Medium/High: the old 1.2 normal bias floated character shadows
## off their feet and stippled window frames; below ~0.04 bias the walls and grass go grainy (acne).
## Low's two coarse 16-bit cascades need 0.12 / 1.0 or the ground turns into a moire.

const Video = preload("res://scripts/video.gd")
const SKY_SHADER = preload("res://scripts/sky.gdshader")

const SUN_ROT := Vector3(-38, 55, 0)         # mid-afternoon, from over the right shoulder: lit fronts, shadows fall back-left
const SUN_COLOR := Color(1.0, 0.88, 0.72)
const SUN_ENERGY := 1.6
const SUN_BIAS := 0.05
const SUN_NORMAL_BIAS := 0.5
const AMBIENT_ENERGY := 0.75
const FOG_COLOR := Color(0.84, 0.85, 0.85)

## Per-mode tweaks (anything missing uses the defaults above). Keys:
##   sun_energy, sun_rot, ambient, fog_begin, fog_end, fog_density, exposure, cover (cloud cover),
##   lights: [{"pos", "at", "color", "energy", "range", "angle"}] spot lights added under the mode node
##   (freed with it; they cast shadows on Medium/High only).
const MODE_LOOK := {
	# Deep open shaft: the sun stands high so it reaches the platform, the walls fall into shade, and a
	# warm work lamp over the platform pools light where the crew is.
	"elevator": {"ambient": 0.65, "sun_energy": 1.2, "fog_begin": 30.0, "fog_end": 150.0, "sun_rot": Vector3(-72, 30, 0),
		"lights": [{"pos": Vector3(0, 10.5, 3.5), "at": Vector3(0, 0, -1.0), "color": Color(1.0, 0.82, 0.6), "energy": 5.0, "range": 18.0, "angle": 38.0}]},
	# Indoor-from-above maps: a higher sun so walls don't throw the rooms into shade.
	"grandmas_nap": {"sun_rot": Vector3(-66, 35, 0)},
	"moving": {"sun_rot": Vector3(-55, 50, 0)},
	# Big map seen from high up: push the fog back so the far bases don't wash out.
	"lunch": {"fog_begin": 70.0, "fog_end": 320.0},
	"siege": {"fog_begin": 60.0, "fog_end": 280.0},
	# Kart tracks are long: fog sits the far streets into the haze, a touch more sky.
	"kart": {"fog_begin": 45.0, "fog_end": 230.0, "fog_density": 0.85},
}


## Settings > Video "quality"; --quality=low|medium|high on the command line overrides it (screenshots/benchmarks).
static func quality() -> String:
	var q := str(Video.get_value("quality"))
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--quality="):
			q = a.substr(10)
	return q if q in ["low", "medium", "high"] else "medium"


static func make_environment() -> Environment:
	var env := Environment.new()
	var sky := Sky.new()
	var sm := ShaderMaterial.new()
	sm.shader = SKY_SHADER
	sky.sky_material = sm
	sky.radiance_size = Sky.RADIANCE_SIZE_128
	sky.process_mode = Sky.PROCESS_MODE_QUALITY
	env.background_mode = Environment.BG_SKY
	env.sky = sky
	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.ambient_light_sky_contribution = 1.0
	env.ambient_light_energy = AMBIENT_ENERGY
	env.reflected_light_source = Environment.REFLECTION_SOURCE_SKY
	# Filmic (white 6): bright sunlit colours roll off instead of clipping, and it keeps the warm,
	# saturated toy look (AgX tested greyer on these flat-coloured models). Then a gentle
	# warm-highlights / cool-shadows grade.
	env.tonemap_mode = Environment.TONE_MAPPER_FILMIC
	env.tonemap_exposure = 1.0
	env.tonemap_white = 6.0
	env.adjustment_enabled = true
	env.adjustment_brightness = 1.0
	env.adjustment_contrast = 1.04
	env.adjustment_saturation = 1.08
	env.adjustment_color_correction = _grade()
	# Depth fog that takes its colour from the sky (aerial perspective): the neighbourhood fades
	# into the afternoon haze instead of ending at a hard edge.
	env.fog_enabled = true
	env.fog_mode = Environment.FOG_MODE_DEPTH
	env.fog_light_color = FOG_COLOR
	env.fog_light_energy = 1.0
	env.fog_sun_scatter = 0.15
	env.fog_density = 0.75
	env.fog_aerial_perspective = 0.6
	env.fog_sky_affect = 0.0
	env.fog_depth_curve = 1.6
	env.fog_depth_begin = 50.0
	env.fog_depth_end = 260.0
	# SSAO / SSIL / glow settings (switched on per quality)
	env.ssao_radius = 1.4
	env.ssao_intensity = 2.6
	env.ssao_power = 1.4
	env.ssao_detail = 0.6
	env.ssao_light_affect = 0.15
	env.ssao_ao_channel_affect = 0.3
	env.ssil_radius = 4.0
	env.ssil_intensity = 0.7
	env.ssil_normal_rejection = 1.0
	env.glow_intensity = 0.5
	env.glow_strength = 1.0
	env.glow_bloom = 0.04
	env.glow_hdr_threshold = 1.1
	env.glow_hdr_scale = 1.6
	env.glow_blend_mode = Environment.GLOW_BLEND_MODE_SOFTLIGHT
	for i in range(1, 8):
		env.set("glow_levels/%d" % i, 0.0)
	env.set("glow_levels/2", 0.6)
	env.set("glow_levels/3", 1.0)
	env.set("glow_levels/4", 0.8)
	env.set("glow_levels/5", 0.4)
	return env


## Per-channel colour curve: lifts the deepest shadows slightly cool, warms the highlights a touch.
static func _grade() -> GradientTexture1D:
	var g := Gradient.new()
	g.offsets = PackedFloat32Array([0.0, 0.5, 1.0])
	g.colors = PackedColorArray([Color(0.025, 0.035, 0.06), Color(0.505, 0.5, 0.48), Color(1.0, 0.985, 0.95)])
	var t := GradientTexture1D.new()
	t.gradient = g
	t.width = 256
	return t


static func make_sun() -> DirectionalLight3D:
	var sun := DirectionalLight3D.new()
	sun.name = "Sun"
	sun.rotation_degrees = SUN_ROT
	sun.light_color = SUN_COLOR
	sun.light_energy = SUN_ENERGY
	sun.set_meta("base_energy", SUN_ENERGY)
	sun.shadow_enabled = true
	sun.shadow_bias = SUN_BIAS
	sun.shadow_normal_bias = SUN_NORMAL_BIAS
	sun.add_to_group("sun")
	sun.add_to_group("main_sun")
	return sun


## Adds the WorldEnvironment and the sun under parent and applies the current quality.
static func setup(parent: Node) -> void:
	var we := WorldEnvironment.new()
	we.name = "WorldEnvironment"
	we.environment = make_environment()
	we.add_to_group("look_env")
	parent.add_child(we)
	parent.add_child(make_sun())
	if parent.is_inside_tree():
		apply_quality(parent.get_tree())


static func apply_quality(tree: SceneTree) -> void:
	# Outlines cost draw calls: off on Low (takes effect when the next level is built).
	preload("res://scripts/build.gd").outlines = quality() != "low"
	if tree == null:
		return
	var q := quality()
	var shadows := bool(Video.get_value("shadows"))
	match q:
		"low":
			RenderingServer.directional_shadow_atlas_set_size(2048, true)
			RenderingServer.directional_soft_shadow_filter_set_quality(RenderingServer.SHADOW_QUALITY_SOFT_VERY_LOW)
			RenderingServer.positional_soft_shadow_filter_set_quality(RenderingServer.SHADOW_QUALITY_SOFT_VERY_LOW)
		"medium":
			RenderingServer.directional_shadow_atlas_set_size(4096, true)
			RenderingServer.directional_soft_shadow_filter_set_quality(RenderingServer.SHADOW_QUALITY_SOFT_LOW)
			RenderingServer.positional_soft_shadow_filter_set_quality(RenderingServer.SHADOW_QUALITY_SOFT_LOW)
			RenderingServer.environment_set_ssao_quality(RenderingServer.ENV_SSAO_QUALITY_LOW, true, 0.5, 2, 40.0, 70.0)
		"high":
			RenderingServer.directional_shadow_atlas_set_size(4096, true)
			RenderingServer.directional_soft_shadow_filter_set_quality(RenderingServer.SHADOW_QUALITY_SOFT_MEDIUM)
			RenderingServer.positional_soft_shadow_filter_set_quality(RenderingServer.SHADOW_QUALITY_SOFT_MEDIUM)
			RenderingServer.environment_set_ssao_quality(RenderingServer.ENV_SSAO_QUALITY_MEDIUM, true, 0.5, 2, 50.0, 90.0)
			RenderingServer.environment_set_ssil_quality(RenderingServer.ENV_SSIL_QUALITY_LOW, true, 0.5, 4, 40.0, 70.0)
	for we in tree.get_nodes_in_group("look_env"):
		var env: Environment = (we as WorldEnvironment).environment
		if env == null:
			continue
		env.ssao_enabled = q != "low"
		env.ssil_enabled = q == "high"
		env.glow_enabled = q != "low"
	for l in tree.get_nodes_in_group("mode_light"):
		(l as Light3D).shadow_enabled = shadows and q != "low"
	for l in tree.get_nodes_in_group("main_sun"):
		var sun := l as DirectionalLight3D
		sun.shadow_enabled = shadows
		if q == "low":
			sun.directional_shadow_mode = DirectionalLight3D.SHADOW_PARALLEL_2_SPLITS
			sun.directional_shadow_max_distance = 45.0
			sun.directional_shadow_split_1 = 0.3
			sun.directional_shadow_blend_splits = true
			sun.shadow_bias = 0.12
			sun.shadow_normal_bias = 1.0
			sun.light_angular_distance = 0.0
			sun.shadow_blur = 1.0
		else:
			sun.directional_shadow_mode = DirectionalLight3D.SHADOW_PARALLEL_4_SPLITS
			sun.directional_shadow_max_distance = 70.0
			sun.directional_shadow_split_1 = 0.18
			sun.directional_shadow_split_2 = 0.34
			sun.directional_shadow_split_3 = 0.55
			sun.directional_shadow_fade_start = 0.85
			sun.directional_shadow_blend_splits = true
			sun.shadow_bias = SUN_BIAS
			sun.shadow_normal_bias = SUN_NORMAL_BIAS
			# A real sun is ~0.5 deg wide: contact-hardening soft shadows on High only (PCSS costs).
			sun.light_angular_distance = 0.6 if q == "high" else 0.0
			sun.shadow_blur = 1.3 if q == "medium" else 1.0
	# Mesh LOD: Low trades a little far detail for speed.
	tree.root.mesh_lod_threshold = 2.5 if q == "low" else 1.0


## Mode-specific tweaks on top of the defaults (and back to defaults for modes without any).
static func for_mode(tree: SceneTree, mode_id: String, mode_node: Node3D = null) -> void:
	if tree == null:
		return
	var m: Dictionary = MODE_LOOK.get(mode_id, {})
	if mode_node != null and DisplayServer.get_name() != "headless":
		for d in m.get("lights", []):
			var sl := SpotLight3D.new()
			sl.light_color = d.get("color", Color.WHITE)
			sl.light_energy = float(d.get("energy", 2.0))
			sl.spot_range = float(d.get("range", 15.0))
			sl.spot_angle = float(d.get("angle", 40.0))
			sl.spot_angle_attenuation = 0.8
			sl.shadow_enabled = quality() != "low" and bool(Video.get_value("shadows"))
			sl.add_to_group("mode_light")
			mode_node.add_child(sl)
			sl.look_at_from_position(d["pos"], d["at"], Vector3.FORWARD if absf((d["pos"] - d["at"]).normalized().y) > 0.99 else Vector3.UP)
	for we in tree.get_nodes_in_group("look_env"):
		var env: Environment = (we as WorldEnvironment).environment
		if env == null:
			continue
		env.ambient_light_energy = float(m.get("ambient", AMBIENT_ENERGY))
		env.fog_depth_begin = float(m.get("fog_begin", 50.0))
		env.fog_depth_end = float(m.get("fog_end", 260.0))
		env.fog_density = float(m.get("fog_density", 0.75))
		if OS.get_cmdline_user_args().has("--clear-air"):   # (tools/level_shots.sh overview pictures: haze pushed far back)
			env.fog_depth_begin = 260.0
			env.fog_depth_end = 900.0
			env.fog_density = 0.5
		env.tonemap_exposure = float(m.get("exposure", 1.0))
		var sm := env.sky.sky_material as ShaderMaterial if env.sky else null
		if sm:
			sm.set_shader_parameter("cloud_cover", float(m.get("cover", 0.42)))
	for l in tree.get_nodes_in_group("main_sun"):
		var sun := l as DirectionalLight3D
		var e := float(m.get("sun_energy", SUN_ENERGY))
		sun.light_energy = e
		sun.set_meta("base_energy", e)
		sun.rotation_degrees = m.get("sun_rot", SUN_ROT)
