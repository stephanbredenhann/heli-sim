shader_type spatial;
#include "res://assets/field/shaders/color.gdshaderinc"
// The FPV park in one mesh. UV = metres on the face, UV2 = (kind, gate number). Kinds: 0 concrete, 1 gate, 2 container, 3 wood, 4 barrel, 5 slab, 6 banner.
uniform sampler2D noise_tex : filter_linear_mipmap, repeat_enable;
uniform float next_gate = -1.0; uniform float night = 0.0; uniform float detail = 1.0;
varying vec3 wn; varying vec3 wp; varying flat vec2 kind;
void vertex() { wn = NORMAL; wp = VERTEX; kind = UV2; }
void fragment() {
	vec3 tint = HEX_LIN(COLOR.rgb); int k = int(kind.x + 0.5); vec2 m = UV; bool wall = abs(wn.y) < 0.5;
	vec4 big = texture(noise_tex, m * 0.11 + kind.y * 0.17), fine = texture(noise_tex, m * 1.3); vec3 n = wn; vec3 c = tint; float rough = 0.85, metal = 0.0; vec3 glow = vec3(0.0);
	if (k == 0 || k == 5) {
		float stain = texture(noise_tex, vec2(m.x * 0.7, wp.y * 0.045)).g, pores = smoothstep(0.62, 0.75, texture(noise_tex, m * 2.7).a);
		c *= (0.66 + 0.42 * big.r + 0.24 * fine.g); if (wall) c *= 1.0 - 0.42 * smoothstep(0.50, 0.75, stain);
		c *= 1.0 - 0.35 * pores * detail;
		if (wall) { float board = abs(fract(wp.y / 1.17) - 0.5), up = abs(fract(m.x / 2.4) - 0.5); c *= 1.0 - 0.30 * smoothstep(0.490, 0.497, max(board, up)); vec2 tie = vec2(fract(m.x / 1.2) - 0.5, fract(wp.y / 1.17) - 0.5) * vec2(1.2, 1.17); c *= 1.0 - 0.6 * smoothstep(0.022, 0.014, length(tie)); c *= mix(0.60, 1.0, smoothstep(0.0, 0.7, wp.y)); c = mix(c, c * vec3(0.55, 0.68, 0.42), 0.6 * smoothstep(0.7, 0.0, wp.y + big.g - 0.5)); }
		else if (wn.y > 0.5) c = mix(c, c * vec3(0.62, 0.66, 0.50), smoothstep(0.45, 0.65, big.b));
		rough = 0.78 + 0.2 * big.g;
	} else if (k == 2) {
		float rust = smoothstep(0.65, 0.78, big.r * 0.6 + fine.a * 0.45), edge;
		if (wall) { float w = m.x * 22.4; float wave = clamp(sin(w) * 1.7, -1.0, 1.0); vec3 t = normalize(cross(vec3(0.0, 1.0, 0.0), wn)); float slope = abs(sin(w)) < 0.588 ? sign(cos(w)) : 0.0; n = normalize(wn - t * slope * 0.62 * detail); c *= 0.80 + 0.20 * wave; edge = smoothstep(0.10, 0.0, wp.y); }
		c *= 0.78 + 0.35 * fine.r; float streak = smoothstep(0.55, 0.8, texture(noise_tex, vec2(m.x * 1.7, m.y * 0.09)).b); c = mix(c, vec3(0.115, 0.045, 0.018) * (0.6 + 0.9 * fine.g), clamp(rust + 0.35 * streak, 0.0, 0.9)); rough = mix(0.42, 0.9, rust); metal = 0.0;
	} else if (k == 1) {
		float s = step(0.5, fract((wall ? wp.y : m.x) * 0.9 + 0.1)); c = mix(tint, vec3(0.80, 0.81, 0.80), s) * (0.86 + 0.2 * fine.r); rough = 0.55;
		float on = abs(kind.y - next_gate) < 0.5 ? 0.6 + 0.4 * sin(TIME * 7.0) : 0.0; glow = tint * (night * 1.6 + on * mix(0.55, 2.4, night)) * mix(1.0, 0.45, s);
	} else if (k == 6) {
		float on = abs(kind.y - next_gate) < 0.5 ? 0.6 + 0.4 * sin(TIME * 7.0) : 0.0; vec2 ck = floor(m * 4.0); if (COLOR.a < 0.5) c = mix(vec3(0.012), vec3(0.80), mod(ck.x + ck.y, 2.0)); c *= 0.9 + 0.15 * fine.r; glow = c * (night * 0.55 + on * 0.30); rough = 0.8;
	} else if (k == 4) { c *= 0.82 + 0.3 * fine.r; c = mix(c, vec3(0.10, 0.04, 0.015), smoothstep(0.62, 0.75, big.g * 0.6 + fine.a * 0.4)); rough = 0.45; }
	else { c *= 0.62 + 0.4 * big.r + 0.36 * texture(noise_tex, m * vec2(0.9, 0.12)).a; }
	ALBEDO = OUT_COL(c); ROUGHNESS = rough; METALLIC = metal; SPECULAR = 0.35; EMISSION = OUT_COL(glow); NORMAL = normalize((VIEW_MATRIX * vec4(FRONT_FACING ? n : -n, 0.0)).xyz);
}
