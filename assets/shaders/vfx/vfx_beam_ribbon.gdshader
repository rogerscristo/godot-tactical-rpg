shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_add;

// Directional beam / lightning ribbon / arcane tether / laser ray
uniform vec4 core_color : source_color = vec4(1.0, 0.98, 0.92, 1.0);
uniform vec4 primary_color : source_color = vec4(0.35, 0.75, 1.0, 1.0);
uniform vec4 secondary_color : source_color = vec4(0.15, 0.1, 0.65, 1.0);
uniform float emission_strength = 3.2;
uniform float scroll_speed = 4.0;
uniform float core_width = 0.25;
uniform float jitter_amp = 0.12;
uniform float alpha_scale = 1.0;
uniform float fade_ends = 0.12;
uniform float time_offset = 0.0;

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
	v += 0.65 * value_noise(p);
	v += 0.35 * value_noise(p * 2.15 + vec2(3.1, 6.7));
	return v;
}

void fragment() {
	float t = TIME + time_offset;

	// Soft fade at UV.x beam endpoints
	float end_fade = (fade_ends > 0.0001)
		? smoothstep(0.0, fade_ends, UV.x) * smoothstep(1.0, 1.0 - fade_ends, UV.x)
		: 1.0;

	// Anchor jitter cleanly at endpoints so beam stays locked to source & target
	float anchor = smoothstep(0.0, 0.08, UV.x) * smoothstep(1.0, 0.92, UV.x);

	// Dual-frequency wave + stepped lightning jitter along UV.x
	float wave = (fbm(vec2(UV.x * 7.5 - t * scroll_speed, t * 1.9)) - 0.5) * 2.0;
	float snap_t = floor(t * 20.0) * 0.43;
	float zap = (value_noise(vec2(UV.x * 19.0 - t * scroll_speed * 1.6, snap_t)) - 0.5) * 2.0;
	float offset_y = (wave * 0.62 + zap * 0.38) * jitter_amp * anchor;

	float dist_y = abs((UV.y - 0.5) + offset_y);
	float half_core = max(core_width * 0.5, 0.006);

	// Hot centerline core
	float core = 1.0 - smoothstep(half_core * 0.25, half_core, dist_y);

	// Animated outer plasma halo (broadened for crisp tactical-camera legibility)
	float plasma_n = fbm(vec2(UV.x * 5.5 - t * scroll_speed * 1.25, UV.y * 3.5 + t * 0.4));
	float halo_falloff = exp(-dist_y * (2.1 / max(half_core + 0.22, 0.22)));
	float halo = halo_falloff * (0.55 + 0.65 * plasma_n);

	// Secondary subtle crackle strand when jitter_amp > 0
	float strand_off = (value_noise(vec2(UV.x * 14.0 + t * scroll_speed, snap_t + 9.2)) - 0.5) * 2.0 * jitter_amp * 1.55 * anchor;
	float strand = (1.0 - smoothstep(0.008, 0.032, abs((UV.y - 0.5) + strand_off))) * smoothstep(0.01, 0.08, jitter_amp) * 0.6;

	// Ensure quad edges along UV.y never clip sharply
	float edge_y_fade = 1.0 - smoothstep(0.38, 0.5, abs(UV.y - 0.5));

	float energy = clamp(max(core, strand) + halo * 0.9, 0.0, 1.3);
	vec3 col = mix(secondary_color.rgb, primary_color.rgb, smoothstep(0.10, 0.58, halo));
	col = mix(col, core_color.rgb, clamp(core * 0.85 + strand * 0.55, 0.0, 1.0));

	float alpha = clamp(energy * end_fade * edge_y_fade * alpha_scale * primary_color.a, 0.0, 1.0);
	ALBEDO = col * (emission_strength * 0.78);
	ALPHA = alpha;
}
