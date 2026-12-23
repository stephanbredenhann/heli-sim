#ifdef SOFT                                                     // blended edges; FlyingField stores the trees far to near
render_mode depth_prepass_alpha, cull_disabled, diffuse_burley, specular_disabled;
#else
render_mode cull_disabled, diffuse_burley, specular_disabled;
#endif
#include "color.gdshaderinc"
// One quad per tree, turned about Y to face the camera, showing the nearest of 8 rendered views.
uniform sampler2D albedo_tex : source_color, filter_linear_mipmap, repeat_disable;
#ifndef LITE
uniform sampler2D normal_tex : filter_linear_mipmap, repeat_disable; // object-space normals of that view
#endif
uniform float near_end = 0.0;
uniform float rows = 3.0;
varying float hue;
varying vec2 cell;                                              // place within this tree's own picture
varying vec3 right_w;
varying vec3 fwd_w;
void vertex() {
	vec3 o = MODEL_MATRIX[3].xyz;
	vec3 cam = MAIN_CAM_INV_VIEW_MATRIX[3].xyz;
	vec3 look = CAMERA_POSITION_WORLD - o;                     // in shadow passes: towards the light
	vec3 f = PROJECTION_MATRIX[3][3] > 0.5 ? CAMERA_DIRECTION_WORLD * -1.0 : look;
	f = normalize(vec3(f.x, 0.0001, f.z));
	vec3 r = normalize(cross(vec3(0.0, 1.0, 0.0), f));
	float scale = length(MODEL_MATRIX[1].xyz);
	float yaw = atan(MODEL_MATRIX[2].x, MODEL_MATRIX[2].z);
	float view = mod(floor((atan(f.x, f.z) - yaw) / TAU * 8.0 + 0.5), 8.0);
	vec3 w = o + (r * VERTEX.x + vec3(0.0, 1.0, 0.0) * VERTEX.y) * scale * INSTANCE_CUSTOM.g;
	// In the sun's view stand the card behind the crown, or the two crossed cards shade half the tree with a hard line.
	if (PROJECTION_MATRIX[3][3] > 0.5) w -= f * 0.30 * scale * INSTANCE_CUSTOM.g;
	if (distance(o.xz, cam.xz) < near_end) w = o;
	VERTEX = (inverse(MODEL_MATRIX) * vec4(w, 1.0)).xyz;
	cell = UV;
	UV = (vec2(view, floor(INSTANCE_CUSTOM.b * 4.0 + 0.5)) + UV) / vec2(8.0, rows);
	right_w = r; fwd_w = f;
	hue = INSTANCE_CUSTOM.r;
}
void fragment() {
	vec4 c = texture(albedo_tex, UV);
	vec2 px = fwidth(cell) * 1.5;                              // the pictures are packed edge to edge: keep the trunk above out of the sky
	if (cell.y < px.y || cell.x < px.x || cell.x > 1.0 - px.x) c.a = 0.0;
	vec3 k = TEX_LIN(c.rgb) * vec3(0.86, 1.0, 0.8) * mix(vec3(0.82, 0.9, 0.8), vec3(1.18, 1.08, 0.95), hue);
	ALBEDO = OUT_COL(k);
#ifdef SOFT
	ALPHA = clamp(c.a * 1.25 - 0.06, 0.0, 1.0);
#else
	ALPHA = c.a;
	ALPHA_SCISSOR_THRESHOLD = 0.45;
#endif
	ROUGHNESS = 1.0;
#ifdef LITE
	vec3 n = normalize(vec3(0.0, 0.75, 0.0) + fwd_w * 0.6);
#else
	vec3 t = texture(normal_tex, UV).xyz * 2.0 - 1.0;          // x right, y up, z to viewer
	vec3 n = normalize(right_w * t.x + vec3(0.0, 1.0, 0.0) * t.y + fwd_w * t.z);
#endif
	NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
	BACKLIGHT = OUT_COL(k * vec3(0.75, 0.68, 0.30));
}
