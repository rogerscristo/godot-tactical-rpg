shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_add;

// High-impact sword slash / crescent wave / shockwave ribbon
uniform vec4 core_color : source_color = vec4(1.0, 0.98, 0.9, 1.0);
uniform vec4 primary_color : source_color = vec4(0.35, 0.8, 1.0, 1.0);
uniform vec4 secondary_color : source_color = vec4(0.1, 0.25, 0.8, 1.0);
uniform float emission_strength = 3.0;
uniform float progress = 0.5;
uniform float trail_length = 0.45;
uniform float noise_scale = 6.0;
uniform float alpha_scale = 1.0;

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
	v += 0.35 * value_noise(p * 2.1 + vec2(4.1, 8.7));
	return v;
}

void fragment() {
	float t_len = max(trail_length, 0.05);
	float head = clamp(progress, 0.0, 1.0) * (1.0 + t_len * 0.45);
	float d_behind = head - UV.x;

	// Sharp leading arc cut + normalized distance along the trail
	float lead_mask = smoothstep(-0.025, 0.012, d_behind);
	float trail_norm = clamp(1.0 - d_behind / t_len, 0.0, 1.0) * step(-0.03, d_behind);

	// Soft tapered UV.y edges that narrow cleanly toward the tail end
	float y_width = mix(0.32, 0.04, trail_norm);
	float y_taper = smoothstep(0.0, y_width, UV.y) * smoothstep(1.0, 1.0 - y_width, UV.y);

	// Directional high-velocity eroded streaks along UV.x
	vec2 streak_uv = vec2(UV.x * noise_scale * 0.45, UV.y * noise_scale * 2.8);
	float streak_n = fbm(streak_uv);
	float fine_streaks = value_noise(vec2(UV.x * noise_scale * 0.9, UV.y * noise_scale * 6.0));
	float erosion_n = clamp(streak_n * 0.68 + fine_streaks * 0.32, 0.0, 1.0);

	// Keep the leading tip solid while eroding the trailing wake
	float erode_thresh = (1.0 - trail_norm) * 0.85;
	float eroded_trail = smoothstep(erode_thresh, erode_thresh + 0.24, erosion_n + trail_norm * 0.45);

	// Razor-bright leading arc edge
	float head_flash = exp(-max(d_behind, 0.0) * 26.0) * lead_mask;
	float spine_boost = smoothstep(0.2, 0.5, 1.0 - abs(UV.y - 0.5) * 2.0);

	float intensity = clamp((eroded_trail * trail_norm * 0.85 + head_flash * 0.95) * lead_mask * y_taper, 0.0, 1.0);

	// 3-value HDR contrast ramp: secondary_color -> primary_color -> core_color
	vec3 col = mix(secondary_color.rgb, primary_color.rgb, smoothstep(0.12, 0.55, intensity));
	float hot_core = clamp(head_flash * 0.95 + pow(clamp(intensity * spine_boost, 0.0001, 1.0), 1.8) * 0.75, 0.0, 1.0);
	col = mix(col, core_color.rgb, hot_core);

	float alpha = clamp(intensity * alpha_scale * primary_color.a, 0.0, 1.0);
	ALBEDO = col * emission_strength;
	ALPHA = alpha;
}
