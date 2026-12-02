// Deneysel (--test=style_ab Mod 2): yumusak 4 kademeli stilize isik rampasi + sicak/soguk golge tonlama.
// Varsayilan oyunu etkilemez; yalniz StyleAbTest tarafindan gecici olarak uygulanir.
shader_type spatial;
render_mode cull_back;

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap, repeat_enable;
uniform bool has_albedo_tex = false;
uniform vec4 albedo_color : source_color = vec4(1.0);
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap, repeat_enable;
uniform bool has_normal_tex = false;
uniform float roughness_value = 0.78;
uniform float metallic_value = 0.0;
uniform bool use_vertex_color = false;
uniform bool vertex_linear = false;

vec3 to_linear(vec3 c) {
	return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c));
}

void fragment() {
	vec4 base = albedo_color;
	if (has_albedo_tex) {
		// Mikro gurultuyu sakinlestirmek icin hafif +0.45 mip egimi
		base *= texture(albedo_tex, UV, 0.45);
	}
	if (use_vertex_color) {
		base.rgb *= vertex_linear ? COLOR.rgb : to_linear(COLOR.rgb);
	}
	ALBEDO = base.rgb;
	ROUGHNESS = clamp(roughness_value, 0.56, 0.88);
	METALLIC = metallic_value * 0.65;
	if (has_normal_tex) {
		NORMAL_MAP = texture(normal_tex, UV, 0.5).rgb;
		NORMAL_MAP_DEPTH = 0.42;
	}
}

void light() {
	float ndl = dot(NORMAL, LIGHT);
	float lit = ndl * ATTENUATION;
	// 4 yumusak kademe: sert cizgi film degil, sicak resimsel gecis
	float b1 = smoothstep(-0.08, 0.08, lit);
	float b2 = smoothstep(0.22, 0.38, lit);
	float b3 = smoothstep(0.58, 0.76, lit);
	float ramp = 0.24 + b1 * 0.28 + b2 * 0.27 + b3 * 0.21;

	// Golgede hafif serin-lavanta dolgu, isikta sicak krem vurgu
	vec3 shadow_tint = vec3(0.76, 0.78, 0.88);
	vec3 sun_tint = vec3(1.04, 1.01, 0.96);
	vec3 grade = mix(shadow_tint, sun_tint, smoothstep(0.24, 0.88, ramp));

	DIFFUSE_LIGHT += ALBEDO * (LIGHT_COLOR / PI) * ramp * grade;

	// Yalniz isik alan yuzde yumusak stilize kenar parlamasi
	float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.2) * 0.14 * b1;
	SPECULAR_LIGHT += ALBEDO * LIGHT_COLOR * rim * 0.22;
}
