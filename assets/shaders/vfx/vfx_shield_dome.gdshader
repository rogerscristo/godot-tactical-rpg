shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_add;

// Hexagonal / crystalline Fresnel barrier dome (Protect, Shell, Aegis, Ice Cage, Time Bubble)
uniform vec4 core_color : source_color = vec4(0.85, 0.98, 1.0, 1.0);
uniform vec4 primary_color : source_color = vec4(0.2, 0.65, 1.0, 1.0);
uniform float emission_strength = 2.0;
uniform float alpha_scale = 0.85;
uniform float hex_scale = 8.0;
uniform float fresnel_power = 2.5;
uniform float pulse_speed = 3.0;
uniform float dissolve = 0.0;

const float VFX_PI = 3.14159265359;
const float VFX_TAU = 6.28318530718;

float hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

float value_noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	float a = hash21(i);
	float b = hash21(i + vec2(1.0, 0.0));
	float c = hash21(i + vec2(0.0, 1.0));
	float d = hash21(i + vec2(1.0, 1.0));
	return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

float hex_dist(vec2 p) {
	p = abs(p);
	float c = dot(p, normalize(vec2(1.0, 1.7320508)));
	return max(c, p.x);
}

// Returns vec4(cell_uv.x, cell_uv.y, edge_distance, cell_hash)
vec4 hex_coords(vec2 uv) {
	vec2 r = vec2(1.0, 1.7320508);
	vec2 h = r * 0.5;
	vec2 a = mod(uv, r) - h;
	vec2 b = mod(uv - h, r) - h;
	vec2 gv = (dot(a, a) < dot(b, b)) ? a : b;
	float edge_d = 0.5 - hex_dist(gv);
	vec2 id = uv - gv;
	return vec4(gv.x, gv.y, edge_d, hash21(floor(id * 2.0 + 0.5)));
}

void fragment() {
	// 2:1 aspect on sphere UV.x so hex cells remain proportional
	vec2 hex_uv = vec2(UV.x * hex_scale * 2.0, UV.y * hex_scale);
	vec4 hx = hex_coords(hex_uv);

	// Crisp hex grid border + subtle inner facet line
	float hex_line = 1.0 - smoothstep(0.025, 0.075, hx.z);
	float hex_inner = (1.0 - smoothstep(0.015, 0.04, abs(hx.z - 0.14))) * 0.35;

	// Strong Fresnel rim illumination (cull_disabled safe)
	float ndotv = clamp(abs(dot(normalize(NORMAL), normalize(VIEW))), 0.0, 1.0);
	float fresnel = pow(clamp(1.0 - ndotv, 0.0001, 1.0), max(fresnel_power, 0.01));

	// Animated vertical scanline shimmer & cell pulse
	float scanline = 0.5 + 0.5 * sin(UV.y * 22.0 - TIME * pulse_speed);
	float sweep = pow(clamp(0.5 + 0.5 * sin(UV.y * VFX_PI * 2.0 - TIME * pulse_speed * 0.5), 0.0001, 1.0), 4.0);
	float cell_shimmer = 0.5 + 0.5 * sin(TIME * pulse_speed + hx.w * VFX_TAU);

	// Clean hex-tile + noise dissolve
	float diss = clamp(dissolve, 0.0, 1.0);
	float diss_field = mix(hx.w, value_noise(UV * 6.0), 0.35);
	float diss_mask = (diss < 0.999) ? smoothstep(diss, diss + 0.14, diss_field) : 0.0;
	float diss_rim = (smoothstep(diss, diss + 0.04, diss_field) - diss_mask) * smoothstep(0.0, 0.06, diss);

	float grid_energy = hex_line * (0.28 + 0.72 * fresnel + 0.30 * sweep) + hex_inner * fresnel;
	float shell_glow = fresnel * (0.58 + 0.22 * scanline + 0.16 * cell_shimmer) + sweep * 0.14;
	float total = clamp(grid_energy + shell_glow + diss_rim * 1.1, 0.0, 1.25);

	float core_mix = clamp(hex_line * (0.35 + 0.55 * fresnel) + pow(clamp(fresnel, 0.0001, 1.0), 2.4) * 0.65 + diss_rim, 0.0, 1.0);
	vec3 col = mix(primary_color.rgb, core_color.rgb, core_mix);

	float alpha = clamp(total * diss_mask * alpha_scale * 0.72 * primary_color.a, 0.0, 1.0);
	ALBEDO = col * (emission_strength * 0.75);
	ALPHA = alpha;
}
