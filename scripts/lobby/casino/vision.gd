extends Node
## Drunk vision (client only, never networked): driven by your own buzz from the server (smoothed).
## A full-screen ColorRect at the back of the HUD layer with a canvas shader on the screen texture
## (warm tint + hue drift, vignette, double vision, edge blur, the nap's fade to black), plus a tiny
## camera roll and FOV "breathing" through camera_rig.extra_roll / extra_fov.
## Caps: roll <= 4 deg, double vision <= 1.2% of the screen, FOV <= 3 deg (raised a little from casino.md 4's
## 3 / 0.9% / 2 when the drinks got stronger after the 2026-11-28 playtest; the effects also start earlier);
## smooth irregular noise only (slow: no rhythm faster than ~0.3 Hz); never any camera yaw/pitch drift (your
## aim stays yours). These are hard clamps: no buzz can go past them.
## Settings > Video > Screen effects: Full / Reduced (tint + vignette only) / Off (nothing; the mug in
## the corner still shows your level). It only changes your own screen.

const Video = preload("res://scripts/video.gd")
const MAX_ROLL := 4.0
const MAX_GHOST := 0.012
const MAX_FOV := 3.0

const SHADER := """
shader_type canvas_item;
uniform sampler2D screen_tex : hint_screen_texture, filter_linear_mipmap;
uniform float tint = 0.0;
uniform float sat = 0.0;
uniform float hue = 0.0;
uniform float ghost = 0.0;
uniform vec2 ghost_dir = vec2(1.0, 0.0);
uniform float blur = 0.0;
uniform float vignette = 0.0;
uniform float black = 0.0;

vec3 hue_shift(vec3 c, float a) {
	const vec3 k = vec3(0.57735);
	float ca = cos(a);
	return c * ca + cross(k, c) * sin(a) + k * dot(k, c) * (1.0 - ca);
}

void fragment() {
	vec2 uv = SCREEN_UV;
	vec3 c = texture(screen_tex, uv).rgb;
	if (ghost > 0.0) {
		c = mix(c, texture(screen_tex, uv + ghost_dir * ghost).rgb, 0.35);
	}
	float edge = length(uv - vec2(0.5)) * 1.414;
	if (blur > 0.0) {
		float r = blur * 0.006 * smoothstep(0.3, 1.0, edge);
		vec3 b = c;
		b += texture(screen_tex, uv + vec2(r, 0.0)).rgb;
		b += texture(screen_tex, uv - vec2(r, 0.0)).rgb;
		b += texture(screen_tex, uv + vec2(0.0, r)).rgb;
		b += texture(screen_tex, uv - vec2(0.0, r)).rgb;
		c = mix(c, b / 5.0, smoothstep(0.25, 0.9, edge));
	}
	float l = dot(c, vec3(0.299, 0.587, 0.114));
	c = mix(vec3(l), c, 1.0 + sat);
	c = hue_shift(c, hue);
	c = mix(c, c * vec3(1.1, 0.97, 0.84), tint);
	c *= 1.0 - vignette * smoothstep(0.45, 1.15, edge);
	c = mix(c, vec3(0.0), black);
	COLOR = vec4(c, 1.0);
}
"""

var casino
var smooth := 0.0             # smoothed buzz (0..100)
var asleep := false
var _rect: ColorRect = null
var _mat: ShaderMaterial = null
var _t := 0.0
var _black := 0.0
var drawn := false            # labs: is anything on screen right now?
var setting := "full"
var _set_t := 0.0


func _process(dt: float) -> void:
	if casino == null or casino.game == null:
		return
	var game = casino.game
	_t += dt
	_set_t -= dt
	if _set_t <= 0.0:
		_set_t = 1.0
		setting = Video.screen_fx()
	var bar = casino.bar
	var target: float = bar.my_buzz() if bar != null else 0.0
	asleep = bar != null and (int(bar.my_flags()) & 1) != 0
	smooth = lerpf(smooth, target, 1.0 - exp(-1.5 * dt))
	if absf(smooth - target) < 0.05:
		smooth = target
	_black = lerpf(_black, 1.0 if asleep else 0.0, 1.0 - exp(-(1.5 if asleep else 0.8) * dt))
	var k := clampf((smooth - 15.0) / 75.0, 0.0, 1.0)   # 0 at sober, 1 at legless
	var lv2 := clampf((smooth - 40.0) / 30.0, 0.0, 1.0)  # buzzed and up
	var lv3 := clampf((smooth - 65.0) / 25.0, 0.0, 1.0)  # wasted and up
	var on := setting != "off" and (k > 0.001 or _black > 0.01)
	var full := setting == "full"
	if game.rig != null:
		var roll := 0.0
		var fov := 0.0
		if on and full:
			var n1 := sin(_t * 0.37) * 0.55 + sin(_t * 0.91 + 1.7) * 0.3 + sin(_t * 1.73 + 0.4) * 0.15
			roll = deg_to_rad(clampf(n1 * (k * 0.8 + lv2 * 1.6 + lv3 * 1.6), -MAX_ROLL, MAX_ROLL))
			fov = clampf((sin(_t * 0.29) * 0.7 + sin(_t * 0.67 + 2.0) * 0.3) * (lv2 * 0.4 + lv3 * 0.6) * MAX_FOV, -MAX_FOV, MAX_FOV)
		game.rig.extra_roll = roll
		game.rig.extra_fov = fov
	if not on:
		if _rect != null:
			_rect.visible = false
		drawn = false
		return
	_ensure()
	if _rect == null:
		return
	_rect.visible = true
	drawn = true
	_mat.set_shader_parameter("tint", minf(k * 1.9, 0.7))
	_mat.set_shader_parameter("sat", 0.12 + lv2 * 0.16 if k > 0.0 else 0.0)
	_mat.set_shader_parameter("vignette", minf(0.2 + k * 0.55, 0.7) if k > 0.0 else 0.0)
	_mat.set_shader_parameter("black", _black)
	if full:
		_mat.set_shader_parameter("hue", sin(_t * 0.21) * 0.16 * lv2)
		var g := clampf(k * 0.002 + lv2 * 0.004 + lv3 * 0.006, 0.0, MAX_GHOST)
		_mat.set_shader_parameter("ghost", g)
		_mat.set_shader_parameter("ghost_dir", Vector2(sin(_t * 0.43) + 0.4 * sin(_t * 1.13), cos(_t * 0.31) * 0.6).normalized())
		_mat.set_shader_parameter("blur", minf(lv2 * 0.4 + lv3 * 0.8, 1.2))
	else:
		_mat.set_shader_parameter("hue", 0.0)
		_mat.set_shader_parameter("ghost", 0.0)
		_mat.set_shader_parameter("blur", 0.0)


func _ensure() -> void:
	if _rect != null:
		return
	var hud = casino.game.hud
	if hud == null:
		return
	_mat = ShaderMaterial.new()
	var sh := Shader.new()
	sh.code = SHADER
	_mat.shader = sh
	_rect = ColorRect.new()
	_rect.name = "DrunkVision"
	_rect.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_rect.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_rect.material = _mat
	hud.add_child(_rect)
	hud.move_child(_rect, 0)   # behind every HUD label: only the 3D view gets the effect


## The HUD's buzz line: a mug that fills with foam in 4 steps, bubbles when you have hiccups.
func mug_text() -> String:
	var bar = casino.bar
	if bar == null:
		return ""
	var b: float = bar.my_buzz()
	var fl: int = bar.my_flags()
	if b <= 0.5 and fl == 0:
		return ""
	var lv: int = 4 if fl & 1 else bar.level_for(b)
	var cups := ""
	for i in 4:
		cups += "#" if i < lv else "-"
	return "BUZZ [%s] %s%s" % [cups, bar.LEVELS[lv][0], "  hic!" if fl & 2 and lv > 0 else ""]


func _exit_tree() -> void:
	if _rect != null and is_instance_valid(_rect):
		_rect.queue_free()
	if casino != null and casino.game != null and is_instance_valid(casino.game) and casino.game.rig != null:
		casino.game.rig.extra_roll = 0.0
		casino.game.rig.extra_fov = 0.0
