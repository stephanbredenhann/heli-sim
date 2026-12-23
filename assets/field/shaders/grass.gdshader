shader_type spatial;
render_mode cull_disabled, specular_disabled;
#include "color.gdshaderinc"
// Tufts: COLOR.r = height along the blade, INSTANCE_CUSTOM = (height, tint, phase, mown?)
uniform sampler2D noise_tex : filter_linear_mipmap, repeat_enable;
uniform sampler2D shade_tex : filter_linear, repeat_disable;
uniform float cloud_cover = 0.0;
uniform float shade_half = 260.0;
uniform float shadow_distance = 0.0;
uniform vec3 wind = vec3(2.0, 0.0, 0.0);
uniform vec4 wash = vec4(0.0, 0.0, 1.0, 0.0); // rotor wash: centre x and z, reach in metres, strength 0..1
uniform float near_end = 0.0;     // this LOD starts here...
uniform float range_end = 50.0;   // ...and has shrunk to nothing here
uniform vec3 mown_root = vec3(0.22, 0.31, 0.12);
uniform vec3 mown_tip = vec3(0.40, 0.50, 0.23);
uniform vec3 long_root = vec3(0.24, 0.30, 0.11);
uniform vec3 long_tip = vec3(0.52, 0.55, 0.27);
// Root and tip colours are per blade and mixed per pixel with a clamp: a plain varying overshoots at the edge of thin blades under MSAA (black and white specks).
varying flat vec3 tint_root;
varying flat vec3 tint_tip;
varying float up;
void vertex() {
	vec3 o = MODEL_MATRIX[3].xyz;
	vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	float d = distance(o, CAMERA_POSITION_WORLD);
	float k = (1.0 - smoothstep(range_end * 0.72, range_end, d)) * step(near_end, d);
	if (max(abs(o.x), abs(o.z)) < 2.08) k = 0.0;                       // landing pad
	if (length(o.xz - vec2(0.0, 9.0)) < 0.8) k = 0.0;                  // pilot's feet
	float path = abs(o.x - 1.2 - 5.2 * smoothstep(9.0, 21.0, o.z));       // worn path, as in ground.gdshaderinc
	if (path < 0.95 && o.z > 1.9 && o.z < 22.5) k = 0.0;
	if (abs(o.x - 9.0) < 3.6 && abs(o.z - 25.0) < 1.9) k = 0.0;         // shelter floor
	up = COLOR.r;
	float gust = textureLod(noise_tex, o.xz * 0.012 - wind.xz * TIME * 0.012, 0.0).b;
	float speed = length(wind.xz);
	vec2 dir = wind.xz / max(speed, 0.01);
	float len = max(w.y - o.y, 0.0);
	float bend = clamp(speed * 0.10 * (0.35 + 1.5 * gust), 0.0, 1.1);
	bend += sin(TIME * (3.0 + speed * 0.5) + INSTANCE_CUSTOM.b * 6.28 + o.x * 0.7) * 0.05 * min(speed, 6.0) * 0.4;
	vec2 push = dir * bend; float ripple = 0.0;
	if (wash.w > 0.01) {                                               // air hits the ground under the rotor and races outward
		vec2 out_ = o.xz - wash.xy; float q = length(out_) / wash.z;
		float jet = wash.w * smoothstep(0.0, 0.9, q) * (1.0 - smoothstep(1.2, 7.5, q));
		ripple = jet * sin(q * 9.0 - TIME * 24.0 + INSTANCE_CUSTOM.b * 2.0 + gust * 8.0);
		push += out_ / max(length(out_), 0.05) * jet * (1.15 + 0.35 * ripple);
	}
	push /= max(1.0, length(push) / 1.25);
	w.xz += push * len * up;
	w.y -= dot(push, push) * len * up * 0.35;
	w = mix(o - vec3(0.0, 0.02, 0.0), w, k);
	VERTEX = (inverse(MODEL_MATRIX) * vec4(w, 1.0)).xyz;
	vec4 n1 = textureLod(noise_tex, o.xz * 0.0113, 0.0);
	vec4 n2 = textureLod(noise_tex, o.xz * 0.00171, 0.0);
	float mown = INSTANCE_CUSTOM.a;
	vec3 root = HEX_LIN(mix(long_root, mown_root, mown)); root = mix(vec3(dot(root, vec3(0.2126, 0.7152, 0.0722))), root, 0.8);                 // the four colours are written as sRGB
	vec3 tip = HEX_LIN(mix(long_tip, mown_tip, mown)); tip = mix(vec3(dot(tip, vec3(0.2126, 0.7152, 0.0722))), tip, 0.8);
	vec3 c = vec3(1.0);
	float dry = smoothstep(0.42, 0.72, n1.g * 0.55 + n2.r * 0.45);
	c = mix(c, c * vec3(1.32, 1.12, 0.72), dry * mix(0.75, 0.4, mown));
	c *= (0.82 + 0.36 * n1.b) * (0.8 + 0.4 * INSTANCE_CUSTOM.g);
	c = turf(vec3(1.0), textureLod(noise_tex, o.xz * 0.031 + 0.4, 0.0).r * 0.6 + textureLod(noise_tex, o.zx * 0.0067, 0.0).b * 0.4) * c;
	float rw = step(abs(o.x), 72.0) * step(abs(o.z + 26.0), 6.0);
	float s = mix(o.x, o.z + 1.0, rw);
	c *= 1.0 + mown * ((step(0.0, sin(s * 3.14159 / 2.0)) * 2.0 - 1.0) * 0.07 + rw * 0.13);
	vec2 shade = textureLod(shade_tex, o.xz / (2.0 * shade_half) + 0.5, 0.0).rg;
	float baked = mix(1.0, shade.r, smoothstep(shadow_distance * 0.8, shadow_distance + 0.01, d));
	c *= mix(0.38, 1.0, baked) * mix(0.55, 1.0, shade.g);
	c *= cloud_shade(noise_tex, o.xz, TIME, cloud_cover);
	c *= 1.0 + 0.30 * ripple;                                          // bent blades catch the light
	tint_root = c * root;
	tint_tip = c * tip;
	// Light like the ground it stands on, with a little variation: no sparkling.
	NORMAL = normalize(vec3(0.0, 1.0, 0.0) + NORMAL * 0.25);
}
void fragment() {
	float t = clamp(up, 0.0, 1.0);
	vec3 tint = mix(tint_root, tint_tip, t);
	ALBEDO = OUT_COL(tint);
	ROUGHNESS = 1.0;
	NORMAL = normalize(mat3(VIEW_MATRIX) * vec3(0.0, 1.0, 0.0) + (FRONT_FACING ? 0.15 : -0.15) * NORMAL);
	BACKLIGHT = OUT_COL(tint * vec3(0.95, 0.85, 0.40) * t);
}
