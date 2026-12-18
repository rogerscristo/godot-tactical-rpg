shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_add;

// Procedural rotating tactical magic circle / floor rune sigil
uniform vec4 core_color : source_color = vec4(1.0, 0.98, 0.85, 1.0);
uniform vec4 primary_color : source_color = vec4(0.25, 0.78, 1.0, 1.0);
uniform float emission_strength = 2.6;
uniform float progress = 1.0;
uniform float spin_speed = 0.8;
uniform float ring_count = 3.0;
uniform float star_points = 6.0;
uniform float pulse_speed = 4.0;
uniform float time_offset = 0.0;

const float VFX_PI = 3.14159265359;
const float VFX_TAU = 6.28318530718;

float hash11(float p) {
	p = fract(p * 0.1031);
	p *= p + 33.33;
	p *= p + p;
	return fract(p);
}

float aa_stroke(float d, float half_width) {
	float aa = max(fwidth(d), 0.0025);
	return 1.0 - smoothstep(half_width, half_width + aa, abs(d));
}

// Exact SDF to a chord spanning [-half_span, +half_span] on circle of radius R
float sd_chord(float r, float theta, float R, float half_span) {
	float c = cos(half_span);
	float s = sin(half_span);
	float d_perp = abs(r * cos(theta) - R * c);
	float excess = max(abs(r * sin(theta)) - R * s, 0.0);
	return length(vec2(d_perp, excess));
}

void fragment() {
	float t = TIME + time_offset;
	vec2 p = UV - vec2(0.5);
	float r = length(p);
	float a = (r > 0.0001) ? atan(p.y, p.x) : 0.0;

	// Never show a hard square quad border
	float quad_fade = 1.0 - smoothstep(0.455, 0.49, r);

	float prog = clamp(progress, 0.0, 1.0);
	float reveal_r = mix(0.04, 0.50, smoothstep(0.0, 0.72, prog));
	float reveal_mask = 1.0 - smoothstep(max(reveal_r - 0.05, 0.0), reveal_r, r);
	float reveal_flash = aa_stroke(r - reveal_r, 0.008) * smoothstep(0.0, 0.15, prog) * (1.0 - smoothstep(0.65, 1.0, prog));

	float N = max(floor(star_points + 0.5), 3.0);
	float seg = VFX_TAU / N;
	float ar = a + t * spin_speed;
	float fa = mod(ar + seg * 0.5, seg) - seg * 0.5;

	// 1. Concentric rings (outer rim + dynamic inner rings based on ring_count)
	float rings = 0.0;
	float outer_r = 0.435;
	rings = max(rings, aa_stroke(r - outer_r, 0.0055));
	rings = max(rings, aa_stroke(r - 0.455, 0.0022) * 0.7);

	float r_cnt = clamp(floor(ring_count + 0.5), 1.0, 6.0);
	for (int i = 1; i < 6; i++) {
		if (float(i) < r_cnt) {
			float frac = float(i) / r_cnt;
			float rr = mix(0.36, 0.13, frac);
			float w = (i == 1) ? 0.004 : 0.0028;
			rings = max(rings, aa_stroke(r - rr, w) * 0.9);
		}
	}

	// 2. Rotating star polygon & sacred geometry lines
	float poly_r = 0.355;
	float star_mask = 0.0;
	if (N >= 5.0) {
		float step_k = (N >= 10.0) ? floor(N * 0.34) : 2.0;
		float half_span = seg * 0.5 * step_k;
		float fa2 = mod(ar + seg * 0.5 * mod(step_k, 2.0) + seg * 0.5, seg) - seg * 0.5;
		float d_c = sd_chord(r, fa2, poly_r, half_span);
		float d_l = sd_chord(r, fa2 + seg, poly_r, half_span);
		float d_r = sd_chord(r, fa2 - seg, poly_r, half_span);
		float d_star = min(d_c, min(d_l, d_r));
		if (N >= 9.0) {
			float d_c2 = sd_chord(r, fa2 + seg * 2.0, poly_r, half_span);
			float d_r2 = sd_chord(r, fa2 - seg * 2.0, poly_r, half_span);
			d_star = min(d_star, min(d_c2, d_r2));
		}
		star_mask = max(star_mask, aa_stroke(d_star, 0.0042));
		// Outer bounding polygon connecting tips
		float d_poly = sd_chord(r, fa, poly_r, seg * 0.5);
		star_mask = max(star_mask, aa_stroke(d_poly, 0.0028) * 0.72);
	} else if (N > 3.5) {
		// 4-point: dual counter-rotated interlocking squares (octagram seal)
		float d_sq1 = sd_chord(r, fa, poly_r, seg * 0.5);
		float fa_rot = mod(ar + seg * 0.5 + seg * 0.5, seg) - seg * 0.5;
		float d_sq2 = sd_chord(r, fa_rot, poly_r, seg * 0.5);
		star_mask = max(star_mask, aa_stroke(min(d_sq1, d_sq2), 0.0042));
	} else {
		// 3-point: primary triangle + inner inverted triangle
		float d_tri1 = sd_chord(r, fa, poly_r, seg * 0.5);
		float fa_inv = mod(ar + VFX_PI + seg * 0.5, seg) - seg * 0.5;
		float d_tri2 = sd_chord(r, fa_inv, poly_r * 0.56, seg * 0.5);
		star_mask = max(star_mask, aa_stroke(d_tri1, 0.0045));
		star_mask = max(star_mask, aa_stroke(d_tri2, 0.0032) * 0.85);
	}

	// Radial spokes / clock-dial markers at star vertices
	float spoke_d = abs(r * sin(fa));
	float spoke_radial = step(0.11, r) * (1.0 - step(poly_r, r));
	float spokes = aa_stroke(spoke_d, 0.0022) * spoke_radial * 0.55;

	// 3. Procedural annulus tick & glyph ring (counter-rotating)
	float a_glyph = a - t * spin_speed * 0.65;
	float tick_count = max(N * 4.0, 24.0);
	float tick_seg = VFX_TAU / tick_count;
	float tick_idx = floor((a_glyph + VFX_PI) / tick_seg);
	float tick_fa = mod(a_glyph + tick_seg * 0.5, tick_seg) - tick_seg * 0.5;

	float annulus_band = smoothstep(0.365, 0.372, r) * (1.0 - smoothstep(0.422, 0.43, r));
	float is_major = 1.0 - step(0.25, fract(tick_idx * 0.25 + 0.05));
	float major_tick = aa_stroke(r * tick_fa, 0.0028) * is_major;
	float glyph_active = step(0.38, hash11(tick_idx * 1.37 + N));
	float glyph_bar = aa_stroke(r - 0.396, 0.009) * (1.0 - smoothstep(tick_seg * 0.24, tick_seg * 0.32, abs(tick_fa))) * glyph_active;
	float glyph_dot = (1.0 - smoothstep(0.006, 0.011, length(vec2(r - 0.396, r * tick_fa)))) * (1.0 - glyph_active);
	float glyphs = (major_tick + glyph_bar * 0.75 + glyph_dot * 0.85) * annulus_band;

	// Center sigil node
	float center_node = aa_stroke(r - 0.075, 0.0035) + (1.0 - smoothstep(0.012, 0.025, r)) * 0.85;

	// Pulse and progress envelope
	float pulse = 0.84 + 0.16 * sin(t * pulse_speed);
	float prog_fade = smoothstep(0.0, 0.2, prog);

	float line_energy = clamp(max(max(rings, star_mask), max(spokes, max(glyphs, center_node))) + reveal_flash * 1.2, 0.0, 1.5);
	float core_blend = clamp(star_mask * 0.55 + center_node * 0.75 + reveal_flash + max(line_energy - 0.85, 0.0), 0.0, 1.0);

	vec3 col = mix(primary_color.rgb, core_color.rgb, core_blend);
	float alpha = clamp(line_energy * quad_fade * reveal_mask * prog_fade * pulse * primary_color.a, 0.0, 1.0);

	ALBEDO = col * emission_strength;
	ALPHA = alpha;
}
