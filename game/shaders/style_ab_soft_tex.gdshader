// Deneysel (--test=style_ab Mod 4): hafif doku yumusatma (post-process yok, ~0.1 ms).
// 5 ornekli kenar-koruyan capraz bilateral doku orneklemesi + yumusatilmis normal + tutarli mat-saten roughness + hafif rim.
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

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
		// Kenar-koruyan 5 ornekli algisal bilateral yumusatma: AI mikro gurultusunu sakinlestirir, renk sinirlarini korur.
		vec2 step_uv = clamp(fwidth(UV) * 2.1, vec2(0.0012), vec2(0.012));
		vec4 c0 = texture(albedo_tex, UV, 1.05);
		vec3 s1 = texture(albedo_tex, UV + vec2( step_uv.x,  step_uv.y), 1.05).rgb;
		vec3 s2 = texture(albedo_tex, UV + vec2(-step_uv.x,  step_uv.y), 1.05).rgb;
		vec3 s3 = texture(albedo_tex, UV + vec2( step_uv.x, -step_uv.y), 1.05).rgb;
		vec3 s4 = texture(albedo_tex, UV + vec2(-step_uv.x, -step_uv.y), 1.05).rgb;

		vec3 p0 = sqrt(max(c0.rgb, vec3(0.0)));
		vec3 d1 = sqrt(max(s1, vec3(0.0))) - p0;
		vec3 d2 = sqrt(max(s2, vec3(0.0))) - p0;
		vec3 d3 = sqrt(max(s3, vec3(0.0))) - p0;
		vec3 d4 = sqrt(max(s4, vec3(0.0))) - p0;
		float w1 = exp(-dot(d1, d1) * 18.0);
		float w2 = exp(-dot(d2, d2) * 18.0);
		float w3 = exp(-dot(d3, d3) * 18.0);
		float w4 = exp(-dot(d4, d4) * 18.0);
		vec3 soft = (c0.rgb + s1 * w1 + s2 * w2 + s3 * w3 + s4 * w4) / (1.0 + w1 + w2 + w3 + w4);
		base *= vec4(soft, c0.a);
	}
	if (use_vertex_color) {
		base.rgb *= vertex_linear ? COLOR.rgb : to_linear(COLOR.rgb);
	}
	ALBEDO = base.rgb;
	ROUGHNESS = mix(roughness_value, clamp(roughness_value, 0.64, 0.88), 0.80);
	METALLIC = metallic_value * 0.85;
	if (has_normal_tex) {
		NORMAL_MAP = texture(normal_tex, UV, 0.9).rgb;
		NORMAL_MAP_DEPTH = 0.28;
	}
	// Siluetleri post-process olmadan ayiran cok hafif sicak kenar cilasi
	float fres = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.2);
	EMISSION = ALBEDO * fres * vec3(1.05, 0.98, 0.88) * 0.11;
}
