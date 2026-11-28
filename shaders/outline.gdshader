// Ink outline for the "toy" look (scripts/build.gd ink()). Used as material_overlay: the back faces,
// pushed out along the normal by an amount that grows with distance, so the line stays about the same
// width on screen whatever the model's scale. One extra cheap unlit pass per outlined mesh.
shader_type spatial;
render_mode unshaded, cull_front, depth_draw_opaque, shadows_disabled;

uniform vec4 ink : source_color = vec4(0.2, 0.13, 0.11, 1.0);
uniform float width = 0.0035;

void vertex() {
	vec3 wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	vec3 wn = normalize(mat3(MODEL_MATRIX) * NORMAL);
	float d = clamp(length(CAMERA_POSITION_WORLD - wp), 2.0, 45.0);
	wp += wn * width * d;
	POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(wp, 1.0);
}

void fragment() {
	ALBEDO = ink.rgb;
}
