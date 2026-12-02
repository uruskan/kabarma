// Deneysel (--test=style_ab Mod 3): hafif Painterly / Yumusak Kuwahara (r=2) + ince Depth-Only Outline.
// Yalniz 3D dunya uzerinde calisir (CanvasLayer HUD/UI'a dokunmaz).
shader_type spatial;
render_mode unshaded, fog_disabled, cull_disabled, depth_test_disabled, depth_draw_never;

uniform sampler2D screen_tex : hint_screen_texture, filter_linear, repeat_disable;
uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;

uniform float painterly_blend : hint_range(0.0, 1.0) = 0.72;
uniform float kuwahara_sharpness = 160.0;
uniform vec3 outline_color : source_color = vec3(0.11, 0.085, 0.075);
uniform float outline_strength : hint_range(0.0, 1.0) = 0.44;
uniform float depth_rel_threshold = 0.078;
uniform float depth_abs_threshold = 0.25;

void vertex() {
	POSITION = vec4(VERTEX.xy, 1.0, 1.0);
}

float linear_depth(vec2 uv, mat4 inv_proj) {
	float raw = texture(depth_tex, uv).x;
	vec4 view = inv_proj * vec4(uv * 2.0 - 1.0, raw, 1.0);
	return -view.z / max(view.w, 1e-5);
}

// Algisal (tone-compressed) parlaklik: HDR parlak yuzeylerde (Pofuduk yunu gibi) koyu benek olusmasini onler.
float perceptual_luma(vec3 c) {
	float y = max(0.0, dot(c, vec3(0.299, 0.587, 0.114)));
	return sqrt(y / (1.0 + y));
}

void quad_stats(vec2 uv, vec2 px, vec2 dir, out vec3 mean_c, out float var_l) {
	vec3 sum = vec3(0.0);
	float lsum = 0.0;
	float l2sum = 0.0;
	// 3x3 bolge (radius = 2): 9 ornek
	for (int j = 0; j <= 2; j++) {
		for (int i = 0; i <= 2; i++) {
			vec2 off = vec2(float(i) * dir.x, float(j) * dir.y) * px;
			vec3 c = texture(screen_tex, uv + off).rgb;
			float l = perceptual_luma(c);
			sum += c;
			lsum += l;
			l2sum += l * l;
		}
	}
	mean_c = sum / 9.0;
	float lm = lsum / 9.0;
	var_l = clamp(l2sum / 9.0 - lm * lm, 0.0, 0.25);
}

void fragment() {
	vec2 px = 1.0 / VIEWPORT_SIZE;
	vec3 orig = texture(screen_tex, SCREEN_UV).rgb;
	float dc = linear_depth(SCREEN_UV, INV_PROJECTION_MATRIX);

	// Gokyuzunu (uzak > 280m) bozma; on/orta plandaki modellerdeki AI gurultusunu yumusat.
	float sky_keep = 1.0 - smoothstep(140.0, 320.0, dc);
	vec3 col = orig;
	if (sky_keep > 0.01) {
		vec3 m0, m1, m2, m3;
		float v0, v1, v2, v3;
		quad_stats(SCREEN_UV, px, vec2(-1.0, -1.0), m0, v0);
		quad_stats(SCREEN_UV, px, vec2( 1.0, -1.0), m1, v1);
		quad_stats(SCREEN_UV, px, vec2(-1.0,  1.0), m2, v2);
		quad_stats(SCREEN_UV, px, vec2( 1.0,  1.0), m3, v3);

		// En dusuk varyansa gore normalize yumusak agirlik (sifira bolme ve koyu benek yok)
		float vmin = min(min(v0, v1), min(v2, v3));
		float w0 = exp(-(v0 - vmin) * kuwahara_sharpness);
		float w1 = exp(-(v1 - vmin) * kuwahara_sharpness);
		float w2 = exp(-(v2 - vmin) * kuwahara_sharpness);
		float w3 = exp(-(v3 - vmin) * kuwahara_sharpness);
		vec3 painted = (m0 * w0 + m1 * w1 + m2 * w2 + m3 * w3) / (w0 + w1 + w2 + w3);
		col = mix(orig, painted, painterly_blend * sky_keep);
	}

	// Yalnizca derinlik tabanli ince dis siluet kenar cizgisi
	float dl = linear_depth(SCREEN_UV + vec2(-px.x, 0.0), INV_PROJECTION_MATRIX);
	float dr = linear_depth(SCREEN_UV + vec2( px.x, 0.0), INV_PROJECTION_MATRIX);
	float du = linear_depth(SCREEN_UV + vec2(0.0, -px.y), INV_PROJECTION_MATRIX);
	float dd = linear_depth(SCREEN_UV + vec2(0.0,  px.y), INV_PROJECTION_MATRIX);
	float min_d = min(dc, min(min(dl, dr), min(du, dd)));
	float jump = max(max(abs(dc - dl), abs(dc - dr)), max(abs(dc - du), abs(dc - dd)));
	float thresh = max(depth_abs_threshold, min_d * depth_rel_threshold);
	float edge = smoothstep(thresh, thresh * 1.9, jump);
	float fade = 1.0 - smoothstep(12.0, 44.0, min_d);

	ALBEDO = mix(col, outline_color, edge * fade * outline_strength);
}
