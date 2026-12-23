shader_type sky;
#include "color.gdshaderinc"
// Background from a sharp square-root-encoded LDR panorama; reflections and ambient from a small HDR one.
uniform sampler2D ldr : filter_linear, repeat_enable;
uniform sampler2D hdr : filter_linear, repeat_enable;
uniform float ldr_peak = 4.0;
uniform float yaw = 0.0;
uniform float energy = 1.0;
uniform vec3 sun_dir = vec3(0.0, 1.0, 0.0);
uniform vec3 sun_disc = vec3(0.0);     // the photo's own sun is clipped: put its brilliance back, which feeds the glow
uniform vec3 ground_color = vec3(0.10, 0.12, 0.07);
void sky() {
	vec3 d = EYEDIR;
	float u = fract((atan(d.x, -d.z) + yaw) / TAU + 0.5);
	float v = acos(clamp(d.y, -1.0, 1.0)) / PI;
	vec3 c;
	if (AT_CUBEMAP_PASS) {
		c = textureLod(hdr, vec2(u, v), 0.0).rgb;
		c = mix(c, ground_color, smoothstep(0.0, -0.08, d.y));
	} else {
		vec3 e = textureLod(ldr, vec2(u, min(v, 0.497)), 0.0).rgb;
		c = e * e * ldr_peak;
		float a = acos(clamp(dot(d, sun_dir), -1.0, 1.0));
		c += sun_disc * (smoothstep(0.0062, 0.0046, a) + 0.035 * exp(-a * 28.0));
	}
	c *= energy;
	COLOR = OUT_COL(c);
}
