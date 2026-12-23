shader_type spatial;
render_mode cull_disabled, depth_draw_never, shadows_disabled, specular_schlick_ggx;
// Motion-blurred two-blade rotor: opacity is the fraction of the exposure a blade covers each point.
uniform float radius = 0.7; uniform float chord = 0.06; uniform float root = 0.1;
uniform float angle = 0.0; uniform float arc = 1.0; uniform float strength = 1.0;
uniform vec3 blade_color : source_color = vec3(0.035, 0.037, 0.042);
uniform vec3 tip_color : source_color = vec3(0.95, 0.42, 0.06);
uniform float leds = 0.0;                                      // night blades: brightness of the lamps along each blade
uniform vec3 led_a : source_color = vec3(1.0); uniform vec3 led_b : source_color = vec3(1.0);
varying vec3 lp;
void vertex() { lp = VERTEX; }
float cover(float a, float half_w) { // smeared from `a` back over `arc`, softened by the blade width
	a = mod(a + PI, TAU) - PI; float mid = arc * 0.5;
	return smoothstep(mid + half_w, max(mid - half_w, 0.0), abs(a - mid)) * min(1.0, 2.0 * half_w / max(arc, 0.001) + 0.05);
}
uniform float led_arc = 6.2831853;                               // how far round the eye still sees a lamp
float trail(float a) { float t = mod(a, TAU), full = step(TAU - 0.01, led_arc); return step(t, led_arc) * mix(1.0 - t / led_arc, 0.5, full) * 2.0 / max(led_arc, 0.25); }
void fragment() {
	float r = length(lp.xz); float aa = fwidth(r);
	float a = atan(-lp.z, lp.x) - angle; float hw = 0.5 * chord / max(r, 0.01);
	float c = cover(a, hw) + cover(a + PI, hw);
	float ring = smoothstep(root - aa, root + aa, r) * (1.0 - smoothstep(radius - aa * 1.5, radius, r));
	float tip = smoothstep(radius * 0.90, radius * 0.91, r) * (1.0 - smoothstep(radius * 0.97, radius * 0.98, r));
	ALBEDO = mix(blade_color, tip_color, tip); ROUGHNESS = 0.45; SPECULAR = 0.4;
	// The eye reads a thin dark smear as fainter, and the bright tips as stronger, than their true coverage.
	ALPHA = clamp(c * ring * strength * mix(2.4, 0.9, tip), 0.0, 0.92);
	if (leds > 0.0) {                                             // each lamp draws a ring; the two blades carry different colours
		float f = (r / radius - 0.24) / 0.74 * 12.0, w = fwidth(f), in_r = step(0.0, f) * step(f, 12.0);
		float dot_ = mix(smoothstep(0.30 + w, 0.10, abs(fract(f) - 0.5)), 0.38, smoothstep(0.35, 0.9, w)) * in_r;
		vec3 one = mix(mix(led_a * trail(a), led_b * trail(a + PI), step(0.5, fract(f * 0.5))), (led_a * trail(a) + led_b * trail(a + PI)) * 0.5, smoothstep(0.5, 1.0, w)); vec3 e = one * dot_ * leds * strength;
		float g = clamp(max(e.r, max(e.g, e.b)), 0.0, 0.85); ALPHA = max(ALPHA, g); ALBEDO = vec3(0.0); SPECULAR = 0.0; ROUGHNESS = 1.0; EMISSION = e / max(ALPHA, 0.02);
	}
}
