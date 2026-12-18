shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_mix;

// Procedural floor decal: 0=scorch+embers, 1=frost crystals, 2=cracked fissure/magma, 3=toxic bubbles, 4=water ripples, 5=void vortex
uniform vec4 primary_color : source_color = vec4(1.0, 0.45, 0.12, 1.0);
uniform vec4 edge_color : source_color = vec4(0.95, 0.2, 0.05, 1.0);
uniform vec4 dark_color : source_color = vec4(0.08, 0.05, 0.04, 1.0);
uniform float emission_strength = 1.8;
uniform float progress = 1.0;
uniform float fade = 1.0;
uniform int pattern_type = 0;
uniform float noise_scale = 5.0;
uniform float time_offset = 0.0;

const float VFX_PI = 3.14159265359;

vec2 hash22(vec2 p) {
	p = vec2(dot(p, vec2(127.1, 311.7)), dot(p, vec2(269.5, 183.3)));
	return fract(sin(p) * 43758.5453123);
}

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

float fbm(vec2 p) {
	float v = 0.0;
	float amp = 0.5;
	for (int i = 0; i < 3; i++) {
		v += amp * value_noise(p);
		p = p * 2.03 + vec2(5.2, 1.3);
		amp *= 0.5;
	}
	return v;
}

// Returns vec3(min_dist, second_min_dist, cell_hash)
vec3 worley_cracks(vec2 p, float jitter) {
	vec2 n = floor(p);
	vec2 f = fract(p);
	float d1 = 8.0;
	float d2 = 8.0;
	float cell_id = 0.0;

	for (int j = -1; j <= 1; j++) {
		for (int i = -1; i <= 1; i++) {
			vec2 g = vec2(float(i), float(j));
			vec2 o = hash22(n + g);
			vec2 pt = g + mix(vec2(0.5), o, jitter) - f;
			float d = length(pt);
			if (d < d1) {
				d2 = d1;
				d1 = d;
				cell_id = o.x;
			} else if (d < d2) {
				d2 = d;
			}
		}
	}
	return vec3(d1, d2, cell_id);
}

void fragment() {
	float t = TIME + time_offset;
	vec2 p = UV - vec2(0.5);
	float r = length(p);
	float a = (r > 0.0001) ? atan(p.y, p.x) : 0.0;

	// Guaranteed circular falloff: 100% invisible at quad corners (r >= 0.48)
	float circle_mask = 1.0 - smoothstep(0.41, 0.48, r);

	float prog = clamp(progress, 0.0, 1.0);
	float n_base = fbm(p * noise_scale + vec2(2.3, 4.1));
	float spread_r = prog * 0.48;
	float spread_mask = (prog > 0.001)
		? (1.0 - smoothstep(max(spread_r - 0.10, 0.0), max(spread_r + 0.01, 0.002), r + (n_base - 0.5) * 0.06))
		: 0.0;

	vec3 col = dark_color.rgb;
	float decal_alpha = 0.0;

	if (pattern_type == 0) {
		// 0: Scorch crater + glowing embers
		float radial_streak = value_noise(vec2(a * 6.0, r * noise_scale * 2.0));
		float soot = (1.0 - smoothstep(0.12, 0.44, r + (n_base - 0.5) * 0.12)) * (0.6 + 0.4 * radial_streak);
		vec3 w = worley_cracks(p * noise_scale * 2.8 + vec2(0.0, -t * 0.25), 0.9);
		float ember_pulse = 0.5 + 0.5 * sin(t * 4.5 + w.z * 20.0);
		float embers = (1.0 - smoothstep(0.04, 0.14, w.x)) * step(0.45, w.z) * ember_pulse * (1.0 - smoothstep(0.20, 0.42, r));
		float rim_glow = (1.0 - smoothstep(0.02, 0.09, abs(r - 0.24 + (n_base - 0.5) * 0.08))) * 0.65;

		vec3 glow = edge_color.rgb * rim_glow + primary_color.rgb * embers * 1.4;
		col = dark_color.rgb * (0.85 + 0.3 * soot) + glow * emission_strength;
		decal_alpha = clamp(max(soot * 0.92, max(embers, rim_glow * 0.8)), 0.0, 1.0);
	} else if (pattern_type == 1) {
		// 1: Spreading frost crystals
		vec2 radial_uv = vec2(cos(a) * r, sin(a) * r) * noise_scale * 1.8;
		vec3 w = worley_cracks(radial_uv, 0.85);
		float crystal_edge = 1.0 - smoothstep(0.02, 0.14, w.y - w.x);
		float shard = smoothstep(0.35, 0.85, n_base * 0.6 + (1.0 - w.x) * 0.5);
		float frost_rim = smoothstep(max(spread_r - 0.14, 0.0), max(spread_r - 0.02, 0.01), r) * (1.0 - smoothstep(max(spread_r - 0.02, 0.01), max(spread_r + 0.01, 0.02), r));
		float glint = pow(clamp(crystal_edge * shard, 0.0001, 1.0), 1.4);

		col = mix(dark_color.rgb, edge_color.rgb, shard * 0.75) + primary_color.rgb * (glint + frost_rim * 0.9) * emission_strength;
		decal_alpha = clamp(max(shard * 0.82, max(crystal_edge * 0.9, frost_rim)), 0.0, 1.0);
	} else if (pattern_type == 2) {
		// 2: Cracked fissure / magma
		vec3 w = worley_cracks(p * noise_scale * 1.65 + (n_base - 0.5) * 0.45, 0.95);
		float crack_dist = w.y - w.x;
		float crack = 1.0 - smoothstep(0.015, 0.11, crack_dist);
		float core_crack = 1.0 - smoothstep(0.0, 0.045, crack_dist);
		float crust = 1.0 - smoothstep(0.18, 0.44, r + (n_base - 0.5) * 0.08);
		float heat_throb = 0.8 + 0.2 * sin(t * 3.0 + w.z * 12.0);

		vec3 magma = mix(edge_color.rgb, primary_color.rgb, core_crack) * crack * heat_throb * emission_strength;
		col = mix(dark_color.rgb, dark_color.rgb * 1.4, w.x) + magma;
		decal_alpha = clamp(max(crust * 0.85, crack), 0.0, 1.0);
	} else if (pattern_type == 3) {
		// 3: Toxic bubbles
		vec2 swirl_p = p * noise_scale * 1.5 + vec2(sin(t * 0.6 + p.y * 8.0), cos(t * 0.5 + p.x * 8.0)) * 0.15;
		vec3 w = worley_cracks(swirl_p * 1.4, 0.9);
		float pool_n = fbm(swirl_p + vec2(0.0, t * 0.25));
		float bubble_phase = fract(t * 0.45 + w.z * 5.7);
		float bubble_r = bubble_phase * 0.34;
		float bubble_ring = (1.0 - smoothstep(0.02, 0.06, abs(w.x - bubble_r))) * (1.0 - bubble_phase) * step(0.32, w.z);
		float puddle = smoothstep(0.28, 0.72, pool_n) * (1.0 - smoothstep(0.26, 0.46, r));

		col = mix(dark_color.rgb, edge_color.rgb * emission_strength * 0.65, puddle) + primary_color.rgb * bubble_ring * emission_strength * 1.25;
		decal_alpha = clamp(max(puddle * 0.88, bubble_ring), 0.0, 1.0);
	} else if (pattern_type == 4) {
		// 4: Water ripples
		float dist_w = r + (n_base - 0.5) * 0.035;
		float wave_in = sin(dist_w * noise_scale * 9.0 - t * 5.5);
		float wave_out = sin(dist_w * noise_scale * 5.5 - t * 3.8 + 1.2);
		float ring_peak = smoothstep(0.35, 0.95, wave_in * 0.65 + wave_out * 0.35);
		float center_fade = smoothstep(0.01, 0.07, r);
		float caustic = smoothstep(0.55, 0.9, fbm(p * noise_scale * 2.2 + vec2(t * 0.35, -t * 0.25)));

		col = mix(dark_color.rgb, edge_color.rgb, caustic * 0.5) + primary_color.rgb * (ring_peak * 0.9 + caustic * 0.45) * emission_strength;
		decal_alpha = clamp((ring_peak * 0.75 + caustic * 0.3) * center_fade, 0.0, 1.0);
	} else {
		// 5: Void vortex (and fallback for sacred/void rifts)
		float twist = a + 7.5 * (0.48 - r) - t * 2.4;
		float arms = 0.5 + 0.5 * sin(twist * 3.0 + n_base * 3.5);
		float tendril = pow(clamp(arms, 0.0001, 1.0), 2.2) * (1.0 - smoothstep(0.28, 0.46, r));
		float horizon = 1.0 - smoothstep(0.07, 0.17, r);
		float horizon_rim = (1.0 - smoothstep(0.01, 0.045, abs(r - 0.13 + (n_base - 0.5) * 0.025)));

		col = mix(dark_color.rgb, edge_color.rgb * emission_strength * 0.75, tendril * (1.0 - horizon)) + primary_color.rgb * (horizon_rim + tendril * 0.4) * emission_strength;
		decal_alpha = clamp(max(horizon * 0.96, max(tendril * 0.85, horizon_rim)), 0.0, 1.0);
	}

	float alpha = clamp(decal_alpha * spread_mask * circle_mask * clamp(fade, 0.0, 1.0), 0.0, 1.0);
	ALBEDO = col;
	ALPHA = alpha;
}
