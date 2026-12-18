shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_add;

// Stylized scrolling fire / plasma / arcane energy volume shell (spheres, pillars, cones, vortexes)
uniform vec4 core_color : source_color = vec4(1.0, 0.96, 0.82, 1.0);
uniform vec4 primary_color : source_color = vec4(1.0, 0.42, 0.08, 1.0);
uniform vec4 secondary_color : source_color = vec4(0.45, 0.05, 0.15, 1.0);
uniform float emission_strength = 2.4;
uniform float alpha_scale = 1.0;
uniform float dissolve = 0.0;
uniform float noise_scale = 4.0;
uniform vec2 scroll_speed = vec2(0.0, -1.8);
uniform float fresnel_power = 2.2;
uniform float displace_amp = 0.08;
uniform float time_offset = 0.0;
uniform float vertical_fade = 0.0;
uniform float hollow_center = 0.0;

float hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

float hash31(vec3 p) {
	p = fract(p * vec3(0.1031, 0.1030, 0.0973));
	p += dot(p, p.yxz + 33.33);
	return fract((p.x + p.y) * p.z);
}

float noise3d(vec3 p) {
	vec3 i = floor(p);
	vec3 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);

	float n000 = hash31(i + vec3(0.0, 0.0, 0.0));
	float n100 = hash31(i + vec3(1.0, 0.0, 0.0));
	float n010 = hash31(i + vec3(0.0, 1.0, 0.0));
	float n110 = hash31(i + vec3(1.0, 1.0, 0.0));
	float n001 = hash31(i + vec3(0.0, 0.0, 1.0));
	float n101 = hash31(i + vec3(1.0, 0.0, 1.0));
	float n011 = hash31(i + vec3(0.0, 1.0, 1.0));
	float n111 = hash31(i + vec3(1.0, 1.0, 1.0));

	float nx00 = mix(n000, n100, f.x);
	float nx10 = mix(n010, n110, f.x);
	float nx01 = mix(n001, n101, f.x);
	float nx11 = mix(n011, n111, f.x);

	float nxy0 = mix(nx00, nx10, f.y);
	float nxy1 = mix(nx01, nx11, f.y);

	return mix(nxy0, nxy1, f.z);
}

// Horizontally periodic 2D value noise so UV.x wraps seamlessly on spheres, cones, and pillars
float periodic_noise(vec2 p, float period_x) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);

	float x0 = mod(i.x, period_x);
	float x1 = mod(i.x + 1.0, period_x);

	float a = hash21(vec2(x0, i.y));
	float b = hash21(vec2(x1, i.y));
	float c = hash21(vec2(x0, i.y + 1.0));
	float d = hash21(vec2(x1, i.y + 1.0));

	return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

float periodic_fbm(vec2 p, float period_x) {
	float val = 0.0;
	val += 0.65 * periodic_noise(p, period_x);
	val += 0.35 * periodic_noise(p * 2.0 + vec2(3.7, 7.1), period_x * 2.0);
	return val;
}

void vertex() {
	if (abs(displace_amp) > 0.0001) {
		float t = TIME + time_offset;
		vec3 sample_pos = VERTEX * max(noise_scale * 0.65, 0.5) + vec3(scroll_speed.x, scroll_speed.y, scroll_speed.x * 0.5) * t;
		float disp = (noise3d(sample_pos) - 0.5) * 2.0;
		VERTEX += NORMAL * (disp * displace_amp);
	}
}

void fragment() {
	float t = TIME + time_offset;
	float period_x = max(floor(noise_scale + 0.5), 1.0);
	vec2 base_uv = vec2(UV.x * period_x, UV.y * max(noise_scale, 0.25));

	// Dual-octave scrolling FBM layers for rich billowing plasma/fire motion
	vec2 uv_a = base_uv + vec2(scroll_speed.x * period_x * 0.25, scroll_speed.y) * t;
	vec2 uv_b = base_uv * 1.5 + vec2(scroll_speed.x * period_x * 0.4, scroll_speed.y * 1.55) * t + vec2(1.7, 4.3);

	float n_a = periodic_fbm(uv_a, period_x);
	float n_b = periodic_fbm(uv_b + vec2(n_a * 0.45, 0.0), max(floor(period_x * 1.5 + 0.5), 1.0));
	float n = clamp(n_a * 0.62 + n_b * 0.46, 0.0, 1.0);

	// View-dependent Fresnel edge boost (cull_disabled safe)
	float ndotv = clamp(abs(dot(normalize(NORMAL), normalize(VIEW))), 0.0, 1.0);
	float fresnel = pow(clamp(1.0 - ndotv, 0.0001, 1.0), max(fresnel_power, 0.01));

	// Combine noise volume with Fresnel rim energy (hollow_center keeps dark cores crisp inside additive shells)
	float base_energy = clamp(n * 0.78 + fresnel * 0.52, 0.0, 1.0);
	float rim_only = clamp(fresnel * (0.65 + 0.65 * n), 0.0, 1.0);
	float energy = mix(base_energy, rim_only, clamp(hollow_center, 0.0, 1.0));

	// 3-stop HDR color ramp: secondary_color -> primary_color -> core_color (preserves rich midtone saturation)
	vec3 col = mix(secondary_color.rgb, primary_color.rgb, smoothstep(0.20, 0.65, energy));
	col = mix(col, core_color.rgb, smoothstep(0.68, 0.96, energy));

	// Crisp dissolve threshold and bright eroding rim
	float diss = clamp(dissolve, 0.0, 1.0);
	float edge_mask = (diss < 0.999) ? smoothstep(diss, diss + 0.18, n) : 0.0;
	float hot_rim = (smoothstep(diss, diss + 0.05, n) - edge_mask) * smoothstep(0.0, 0.08, diss);
	col = mix(col, core_color.rgb * 1.25, clamp(hot_rim * 0.85, 0.0, 1.0));

	// Noise-perturbed vertical edge erosion eliminates hard cylinder top/bottom lips
	float v_mask = 1.0;
	if (vertical_fade > 0.001) {
		float v_noise = (n - 0.5) * 0.28;
		float top_fade = smoothstep(0.0, vertical_fade, UV.y + v_noise);
		float bot_fade = smoothstep(0.0, vertical_fade * 0.65, (1.0 - UV.y) + v_noise * 0.6);
		v_mask = top_fade * bot_fade;
	}

	float center_alpha = mix(0.28 + 0.72 * energy, smoothstep(0.08, 0.65, fresnel) * (0.45 + 0.55 * n), clamp(hollow_center, 0.0, 1.0));
	float alpha = clamp(edge_mask * v_mask * center_alpha * alpha_scale * primary_color.a, 0.0, 1.0);
	ALBEDO = col * (emission_strength * 0.72);
	ALPHA = alpha;
}
