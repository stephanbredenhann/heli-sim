shader_type spatial;
render_mode blend_mix, cull_disabled, unshaded, shadows_disabled, depth_draw_never;
#include "res://assets/field/shaders/color.gdshaderinc"
// Spinning props as the eye and a small camera see them: a faint tinted disc, denser near the hub, with a beat that drifts.
uniform vec3 tint = vec3(0.95, 0.25, 0.02); uniform float strength = 0.5; uniform float phase = 0.0; uniform float blades = 3.0; uniform float light = 1.0;
varying vec2 q;
void vertex() { q = VERTEX.xz; }
void fragment() {
	float r = length(q) * 2.0; float a = atan(q.y, q.x);
	float cover = smoothstep(0.08, 0.16, r) * (1.0 - smoothstep(0.985, 1.0, r)) * mix(0.42, 0.13, smoothstep(0.1, 0.95, r)) + 0.10 * smoothstep(0.93, 0.98, r) * (1.0 - smoothstep(0.985, 1.0, r));
	cover *= 0.80 + 0.35 * sin(a * blades + phase);
	ALBEDO = OUT_COL(tint * light); ALPHA = clamp(cover * strength * 1.3, 0.0, 0.9);
}
