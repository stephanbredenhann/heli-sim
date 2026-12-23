shader_type spatial;
#include "color.gdshaderinc"
// Vertex colours are sRGB. A little weathering from the shared noise stops flat plastic surfaces.
uniform sampler2D noise_tex : filter_linear_mipmap, repeat_enable;
varying vec3 p;
varying vec3 n;
void vertex() { p = VERTEX; n = abs(NORMAL); }
void fragment() {
	vec2 uv = n.y > 0.6 ? p.xz : (n.x > n.z ? p.zy : p.xy);
	vec4 a = texture(noise_tex, uv * 0.35);
	float grain = texture(noise_tex, uv * vec2(0.9, 0.12)).a;
	vec3 k = HEX_LIN(COLOR.rgb) * (0.62 + 0.4 * a.r + 0.36 * grain);
	ALBEDO = OUT_COL(k);
	ROUGHNESS = 0.7 + 0.25 * a.g;
	SPECULAR = 0.25;
}
