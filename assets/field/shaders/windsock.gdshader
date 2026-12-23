shader_type spatial;
render_mode cull_disabled;
#include "color.gdshaderinc"
uniform float speed = 2.0;
void vertex() {
	float a = COLOR.a;                                  // 0 at the mouth, 1 at the tail
	VERTEX.y += sin(TIME * (3.0 + speed) - a * 7.0) * 0.06 * a * min(speed, 8.0) * 0.3;
	VERTEX.x += sin(TIME * (2.3 + speed * 0.7) - a * 5.0) * 0.07 * a * min(speed, 8.0) * 0.3;
}
void fragment() { vec3 k = HEX_LIN(COLOR.rgb); ALBEDO = OUT_COL(k); ROUGHNESS = 0.9; BACKLIGHT = OUT_COL(k * 0.5); }
