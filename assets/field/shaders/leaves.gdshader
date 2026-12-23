shader_type spatial;
render_mode alpha_to_coverage, cull_disabled, depth_prepass_alpha, diffuse_burley;
#include "color.gdshaderinc"
uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec3 tint = vec3(0.86, 1.0, 0.8);
uniform vec3 wind = vec3(2.0, 0.0, 0.0);
uniform float near_end = 0.0;
uniform float range_end = 100.0;
uniform float is_leaf = 1.0;
varying float hue;
void vertex() {
	vec3 o = MODEL_MATRIX[3].xyz;
	float d = distance(o.xz, MAIN_CAM_INV_VIEW_MATRIX[3].xz);
	float speed = min(length(wind.xz), 12.0);
	vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	float h = max(w.y - o.y, 0.0);
	float sway = h * h * 0.00022 * speed;
	w.xz += normalize(wind.xz + 0.001) * sway * (1.0 + 0.6 * sin(TIME * 0.9 + o.x));
	w += is_leaf * 0.006 * speed * sin(TIME * vec3(3.1, 4.3, 3.7) + w.zxy * 2.1);
	VERTEX = (inverse(MODEL_MATRIX) * vec4(w, 1.0)).xyz;
	if (d < near_end || d >= range_end) VERTEX = vec3(0.0);
	hue = INSTANCE_CUSTOM.r;
}
void fragment() {
	vec4 c = texture(albedo_tex, UV);
	vec3 k = TEX_LIN(c.rgb) * tint * mix(vec3(0.82, 0.9, 0.8), vec3(1.18, 1.08, 0.95), hue) * COLOR.r;
	ALBEDO = OUT_COL(k);
	if (is_leaf > 0.5) {
		ALPHA = c.a;
		ALPHA_SCISSOR_THRESHOLD = 0.5;
#if CURRENT_RENDERER != RENDERER_COMPATIBILITY
	ALPHA_ANTIALIASING_EDGE = 0.35;                               // smooth outlines wherever MSAA is on
	ALPHA_TEXTURE_COORDINATE = UV * vec2(textureSize(albedo_tex, 0));
#endif
		BACKLIGHT = OUT_COL(k * vec3(0.85, 0.75, 0.30));  // sun through the leaf comes out yellower
		if (!FRONT_FACING) NORMAL = -NORMAL;    // undo Godot's back-face flip: cards carry crown normals
	}
	ROUGHNESS = 0.75;
	SPECULAR = 0.25;
}
