// Shared by ground.gdshader (full) and ground_lite.gdshader (LITE: old integrated graphics).
render_mode diffuse_burley, specular_schlick_ggx;
#include "color.gdshaderinc"
uniform sampler2D mown_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rough_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D dirt_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D asphalt_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
#ifndef LITE
uniform sampler2D mown_nor : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rough_nor : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D asphalt_nor : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
#endif
uniform sampler2D noise_tex : filter_linear_mipmap, repeat_enable; // 4 independent tileable noises
uniform float cloud_cover = 0.0;
uniform sampler2D shade_tex : filter_linear, repeat_disable;       // r: baked sun, g: occlusion under trees
uniform float shade_half = 260.0;
uniform float shadow_distance = 0.0;   // real-time shadows cover this far; the bake takes over beyond
uniform vec3 mown_tint = vec3(1.0);
uniform vec3 rough_tint = vec3(0.80, 0.93, 0.88);

varying vec3 wpos;
varying vec3 wnor;

void vertex() {
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	wnor = NORMAL;
}

float box(vec2 p, vec2 c, vec2 h) { vec2 d = abs(p - c) - h; return max(d.x, d.y); }
float cover(float d, float w) { return 1.0 - smoothstep(-w, w, d); }

void fragment() {
	vec2 p = wpos.xz;
	float dist = length(wpos - CAMERA_POSITION_WORLD);
	float aa = max(fwidth(p.x) + fwidth(p.y), 0.004) * 0.5;
	vec4 n1 = texture(noise_tex, p * 0.0113);
	vec4 n2 = texture(noise_tex, p * 0.00171);

	// Mown area (matches FlyingField.IsMown), with a ragged edge.
	float mown = cover(box(p, vec2(0.0, -8.0), vec2(88.0, 32.0)) + (n1.r - 0.5) * 1.2, 0.35 + aa);
	float far = smoothstep(18.0, 90.0, dist);

	vec3 m = texture(mown_tex, p * 0.42).rgb;
	vec3 m2 = texture(mown_tex, p.yx * 0.083 + 0.37).rgb;
	m = mix(m, m2, 0.35 + 0.45 * far);
	m = TEX_LIN(m) * mown_tint;
	// Mower stripes: along the runway inside it, across elsewhere.
	float rw = cover(box(p, vec2(0.0, -26.0), vec2(72.0, 6.0)), 0.12 + aa);
	float s = mix(p.x, p.y + 1.0, rw);
	float stripe = smoothstep(-0.12, 0.12, sin(s * 3.14159 / 2.0)) * 2.0 - 1.0;
	stripe *= 1.0 - smoothstep(0.25, 1.0, aa);
	m *= 1.0 + stripe * 0.07 + rw * 0.13;

	vec3 r = texture(rough_tex, p * 0.21).rgb;
	vec3 r2 = texture(rough_tex, p.yx * 0.031 + 0.11).rgb;
	r = mix(r, r2, 0.3 + 0.6 * far);
	r = TEX_LIN(r) * rough_tint;

	vec3 col = mix(r, m, mown);
	// Large patches: drier and lusher grass.
	float dry = smoothstep(0.42, 0.72, n1.g * 0.55 + n2.r * 0.45);
	col = mix(col, col * vec3(1.32, 1.12, 0.72), dry * mix(0.75, 0.4, mown));
	col *= 0.82 + 0.36 * n1.b;
	col = turf(col, texture(noise_tex, p * 0.031 + 0.4).r * 0.6 + texture(noise_tex, p.yx * 0.0067).b * 0.4);

	// Worn path: shelter - pilot line - pad.
	float path = 1.0 - smoothstep(0.35, 1.1, abs(p.x - 1.2 - 5.2 * smoothstep(9.0, 21.0, p.y)) + (n1.a - 0.5) * 1.3);
	path *= smoothstep(1.8, 3.2, p.y) * (1.0 - smoothstep(20.0, 23.0, p.y));
	float worn = clamp(path * 0.8 + cover(length(p - vec2(0.0, 9.0)) - 1.1, 0.7) * 0.6, 0.0, 0.85);
	vec3 dirt = texture(dirt_tex, p * 0.35).rgb;
	dirt = TEX_LIN(dirt) * 0.85;
	col = mix(col, dirt, worn);

	// Distant hills: woods and fields painted into the colour.
	float hill = smoothstep(260.0, 520.0, length(p));
	float woods = smoothstep(0.50, 0.58, n2.g * 0.75 + n1.r * 0.25) * hill;
	col = mix(col, vec3(0.022, 0.040, 0.014) * (0.7 + 0.7 * n1.g), woods * 0.92);

	// Landing pad: 4 x 4 m asphalt with paint.
	float dp = box(p, vec2(0.0), vec2(2.0));
	float pad = cover(dp, 0.012 + aa * 0.5);
	vec3 a = texture(asphalt_tex, p * 0.5).rgb;
	a = TEX_LIN(a) * 0.9;
	float rad = length(p);
	float paint = cover(abs(rad - 1.45) - 0.05, aa * 0.5 + 0.004);
	paint = max(paint, cover(box(vec2(abs(p.x), p.y), vec2(0.42, 0.0), vec2(0.07, 0.6)), aa * 0.5 + 0.004));
	paint = max(paint, cover(box(p, vec2(0.0), vec2(0.4, 0.07)), aa * 0.5 + 0.004));
	paint = max(paint, cover(abs(dp + 0.12) - 0.04, aa * 0.5 + 0.004));
	a = mix(a, vec3(0.62), paint * (0.62 + 0.35 * n1.a) * smoothstep(0.05, 0.2, a.g * 3.0));
	col = mix(col, a, pad);

	// Baked tree shade: occlusion always, sun shadow only past the real-time shadows.
	vec2 suv = p / (2.0 * shade_half) + 0.5;
	vec2 shade = texture(shade_tex, suv).rg;
	float inside = step(0.0, min(min(suv.x, suv.y), 1.0 - max(suv.x, suv.y)));
	shade = mix(vec2(1.0), shade, inside);
	float baked = mix(1.0, shade.r, smoothstep(shadow_distance * 0.8, shadow_distance + 0.01, dist));
	col *= mix(0.38, 1.0, baked) * mix(0.55, 1.0, shade.g);

	col *= cloud_shade(noise_tex, p, TIME, cloud_cover);
	ALBEDO = OUT_COL(col);
	ROUGHNESS = mix(0.95, 0.82, pad);
	SPECULAR = mix(0.12, 0.4, pad);
	vec3 nw = normalize(wnor);
#ifndef LITE
	vec3 tn = mix(texture(rough_nor, p * 0.21).xyz, texture(mown_nor, p * 0.42).xyz, mown);
	tn = mix(tn, texture(asphalt_nor, p * 0.5).xyz, pad) * 2.0 - 1.0;
	tn.xy *= mix(1.0, 0.15, far) * mix(1.0, 0.42, pad);
	nw = normalize(nw + vec3(tn.x, 0.0, -tn.y) * 0.9);
#endif
	NORMAL = normalize((VIEW_MATRIX * vec4(nw, 0.0)).xyz);
}
