// Cartoon water for see-through blue boxes/cylinders (scripts/build.gd water_mat()).
// Two drifting copies of a soft noise make wobbly light lines; edges get a bit brighter.
shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_toon, specular_toon;

uniform vec4 tint : source_color = vec4(0.3, 0.6, 0.95, 0.7);
uniform sampler2D ripples : hint_default_white, filter_linear_mipmap, repeat_enable;

varying vec3 wpos;

void vertex() {
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 uv = wpos.xz * 0.22;
	float a = texture(ripples, uv + TIME * vec2(0.021, 0.013)).r;
	float b = texture(ripples, uv * 1.31 + vec2(0.37, 0.11) - TIME * vec2(0.015, 0.024)).r;
	float x = a + b - 1.0;
	float lines = (1.0 - smoothstep(0.0, 0.04 + fwidth(x) * 1.5, abs(x))) * clamp(1.0 - fwidth(x) * 6.0, 0.0, 1.0);
	float fres = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	float hi = clamp(lines * 0.55 + fres * 0.35, 0.0, 1.0);
	ALBEDO = mix(tint.rgb, vec3(0.9, 0.97, 1.0), hi);
	ALPHA = mix(tint.a, 0.95, hi);
	ROUGHNESS = 0.35;
	SPECULAR = 0.5;
}
