shader_type spatial;
render_mode unshaded, depth_draw_never, shadows_disabled, blend_mix;
uniform float strength = 0.5; uniform float soft = 0.2;
uniform vec2 skid = vec2(0.0);      // contact mode: skid position and half length, in halves of the card
void fragment() {
	vec2 p = (UV - 0.5) * 2.0; float d = length(p);
	float disc = (1.0 - smoothstep(0.8 - soft * 0.6, 0.8 + soft * 0.2, d)) * 0.35;
	float body = (1.0 - smoothstep(0.10, 0.16 + soft * 0.3, abs(p.x) + max(0.0, abs(p.y + 0.05) - 0.25)));
	float boom = (1.0 - smoothstep(0.015, 0.03 + soft * 0.2, abs(p.x))) * step(0.0, p.y) * (1.0 - smoothstep(0.7, 0.78, p.y));
	if (skid.x > 0.0) {                 // close to the ground under real shadows: dark right at the skids, a faint pool between them
		float off = abs(abs(p.x) - skid.x), end = 1.0 - smoothstep(skid.y - 0.04, skid.y + 0.08, abs(p.y));
		disc = 0.0; boom = 0.0; body = max((1.0 - smoothstep(0.02, 0.34, off)) * end, 0.45 * (1.0 - smoothstep(0.2, 1.0, length(p * vec2(1.0, 1.35))))) / (1.0 - soft * 0.6);
	}
	ALBEDO = vec3(0.02, 0.03, 0.02); ALPHA = max(disc, max(body, boom) * (1.0 - soft * 0.6)) * strength;
}
