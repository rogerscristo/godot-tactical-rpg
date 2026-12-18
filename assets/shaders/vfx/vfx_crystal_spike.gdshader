shader_type spatial;
render_mode cull_disabled;

// Faceted ice lance / basalt magma spike / spirit blade / crystal monolith (lit + HDR emissive)
uniform vec4 base_color : source_color = vec4(0.18, 0.58, 0.95, 1.0);
uniform vec4 rim_color : source_color = vec4(0.65, 0.92, 1.0, 1.0);
uniform vec4 core_color : source_color = vec4(0.95, 0.99, 1.0, 1.0);
uniform float emission_strength = 1.6;
uniform float roughness_val = 0.2;
uniform float metallic_val = 0.15;
uniform float alpha_val = 0.92;
uniform float tip_glow = 1.0;
uniform float dissolve = 0.0;

varying vec3 v_local_pos;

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

	return mix(mix(nx00, nx10, f.y), mix(nx01, nx11, f.y), f.z);
}

float fbm3d(vec3 p) {
	float v = 0.0;
	v += 0.65 * noise3d(p);
	v += 0.35 * noise3d(p * 2.15 + vec3(3.1, 5.7, 1.9));
	return v;
}

void vertex() {
	v_local_pos = VERTEX;
}

void fragment() {
	// Optional dissolve discard with glowing fracture rim
	float diss = clamp(dissolve, 0.0, 1.0);
	float diss_n = fbm3d(v_local_pos * 3.8 + vec3(0.0, UV.y * 1.5, 0.0));
	if (diss > 0.001 && diss_n < diss) {
		discard;
	}
	float diss_edge = (diss > 0.001) ? (1.0 - smoothstep(diss, diss + 0.12, diss_n)) : 0.0;

	// NORMAL / VIEW Fresnel rim glow
	float ndotv = clamp(abs(dot(normalize(NORMAL), normalize(VIEW))), 0.0, 1.0);
	float fresnel = pow(clamp(1.0 - ndotv, 0.0001, 1.0), 3.4);

	// Vertical UV tip brightening (restricted to upper spire so crystal bases stay deeply shaded)
	float tip_factor = smoothstep(0.62, 1.0, clamp(UV.y, 0.0, 1.0)) * tip_glow;

	// Inner procedural energy veins flowing upward inside the crystal
	vec3 vein_pos = v_local_pos * 4.5 + vec3(0.0, -TIME * 0.45, 0.0);
	float ridge = 1.0 - abs(fbm3d(vein_pos) * 2.0 - 1.0);
	float veins = pow(clamp(ridge, 0.0001, 1.0), 8.5);

	vec3 shaded_base = base_color.rgb * mix(0.38, 1.0, clamp(UV.y, 0.0, 1.0));
	ALBEDO = mix(shaded_base, rim_color.rgb, fresnel * 0.35);
	ROUGHNESS = clamp(roughness_val, 0.0, 1.0);
	METALLIC = clamp(metallic_val, 0.0, 1.0);

	vec3 em = rim_color.rgb * (fresnel * 0.65)
		+ core_color.rgb * (tip_factor * 0.36 + veins * 0.45 + diss_edge * 1.25);
	EMISSION = em * emission_strength;
	ALPHA = clamp(alpha_val * base_color.a, 0.0, 1.0);
}
