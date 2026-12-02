// Deneysel (--test=style_ab Mod 2): yalnizca derinlik tabanli ince siluet kenar cizgisi.
// Normal tabanli ic karalama yoktur; 3D kamera onunde (HUD/CanvasLayer'dan ONCE) calisir.
shader_type spatial;
render_mode unshaded, fog_disabled, cull_disabled, depth_test_disabled, depth_draw_never;

uniform sampler2D screen_tex : hint_screen_texture, filter_linear, repeat_disable;
uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;

uniform vec3 outline_color : source_color = vec3(0.11, 0.085, 0.075);
uniform float outline_strength : hint_range(0.0, 1.0) = 0.56;
uniform float depth_rel_threshold = 0.075;
uniform float depth_abs_threshold = 0.24;
uniform float fade_start = 12.0;
uniform float fade_end = 44.0;

void vertex() {
	POSITION = vec4(VERTEX.xy, 1.0, 1.0);
}

float linear_depth(vec2 uv, mat4 inv_proj) {
	float raw = texture(depth_tex, uv).x;
	vec4 view = inv_proj * vec4(uv * 2.0 - 1.0, raw, 1.0);
	return -view.z / max(view.w, 1e-5);
}

void fragment() {
	vec3 col = texture(screen_tex, SCREEN_UV).rgb;
	vec2 px = 1.0 / VIEWPORT_SIZE;
	float dc = linear_depth(SCREEN_UV, INV_PROJECTION_MATRIX);
	float dl = linear_depth(SCREEN_UV + vec2(-px.x, 0.0), INV_PROJECTION_MATRIX);
	float dr = linear_depth(SCREEN_UV + vec2( px.x, 0.0), INV_PROJECTION_MATRIX);
	float du = linear_depth(SCREEN_UV + vec2(0.0, -px.y), INV_PROJECTION_MATRIX);
	float dd = linear_depth(SCREEN_UV + vec2(0.0,  px.y), INV_PROJECTION_MATRIX);

	float min_d = min(dc, min(min(dl, dr), min(du, dd)));
	float jump = max(max(abs(dc - dl), abs(dc - dr)), max(abs(dc - du), abs(dc - dd)));
	float thresh = max(depth_abs_threshold, min_d * depth_rel_threshold);
	float edge = smoothstep(thresh, thresh * 1.9, jump);
	float fade = 1.0 - smoothstep(fade_start, fade_end, min_d);
	float mask = edge * fade * outline_strength;

	ALBEDO = mix(col, outline_color, mask);
}
