shader_type sky;
// SmuckoDome's afternoon sky: a soft blue dome, a warm haze toward the sun, puffy static clouds and the sun disc.
// Static on purpose (no TIME): the radiance map (ambient light, reflections) only re-renders when the sun moves.

uniform vec3 top_color : source_color = vec3(0.24, 0.45, 0.80);
uniform vec3 horizon_color : source_color = vec3(0.76, 0.83, 0.88);
uniform vec3 haze_color : source_color = vec3(1.0, 0.84, 0.64);
uniform vec3 ground_color : source_color = vec3(0.36, 0.38, 0.32);
uniform vec3 cloud_lit : source_color = vec3(1.0, 0.97, 0.92);
uniform vec3 cloud_shade : source_color = vec3(0.62, 0.68, 0.78);
uniform float cloud_cover : hint_range(0.0, 1.0) = 0.42;
uniform float cloud_scale = 0.55;
uniform float energy = 1.0;
uniform float sun_size = 0.9997;

float hash(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

float noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), u.x), u.y);
}

float fbm(vec2 p) {
	float v = 0.0;
	float a = 0.5;
	for (int i = 0; i < 5; i++) {
		v += a * noise(p);
		p = p * 2.03 + vec2(1.7, 9.2);
		a *= 0.5;
	}
	return v;
}

void sky() {
	vec3 d = EYEDIR;
	float y = d.y;
	float h = clamp(y, 0.0, 1.0);
	vec3 sun = LIGHT0_ENABLED ? LIGHT0_DIRECTION : vec3(0.0, 1.0, 0.0);
	float sd = max(dot(d, sun), 0.0);
	vec3 col = mix(horizon_color, top_color, pow(h, 0.5));
	// warm afternoon haze: strongest low in the sky, toward the sun
	col = mix(col, haze_color, pow(sd, 3.0) * pow(1.0 - h, 2.0) * 0.75);
	if (y < 0.0) {
		col = mix(horizon_color, ground_color, clamp(-y * 5.0, 0.0, 1.0));
	} else if (y > 0.015) {
		vec2 uv = d.xz / (y + 0.12) * cloud_scale;
		float n = fbm(uv + vec2(3.1, 7.7));
		float c = smoothstep(1.0 - cloud_cover, 1.0 - cloud_cover + 0.28, n);
		c *= smoothstep(0.015, 0.22, y);
		// cheap self-shadow: sample a step toward the sun; denser there = shaded underside
		float n2 = fbm(uv + vec2(3.1, 7.7) + sun.xz * 0.18);
		float shade = clamp((n2 - n) * 4.0 + 0.45, 0.0, 1.0);
		vec3 cc = mix(cloud_lit * 1.08, cloud_shade, shade);
		cc = mix(cc, haze_color, pow(sd, 6.0) * 0.35);   // sunlit rims near the sun
		col = mix(col, cc, c * 0.92);
		// clouds hide the sun disc
		sd *= 1.0 - c;
	}
	if (LIGHT0_ENABLED) {
		col += LIGHT0_COLOR * LIGHT0_ENERGY * (smoothstep(sun_size - 0.0003, sun_size, sd) * 8.0 + pow(sd, 90.0) * 0.4);
	}
	COLOR = col * energy;
}
