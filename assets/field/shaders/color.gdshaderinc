// Forward+ works in linear colour. The OpenGL (Compatibility) renderer hands source_color textures over
// as stored (sRGB) and expects ALBEDO, BACKLIGHT and sky COLOR as sRGB too. These helpers let the field
// shaders do all their arithmetic in linear light and look the same on both.
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
#define TEX_LIN(c) ((c) * ((c) * ((c) * 0.305306011 + 0.682171111) + 0.012522878))
#define OUT_COL(c) (max(1.055 * pow(max((c), vec3(0.0)), vec3(0.4166667)) - 0.055, vec3(0.0)))
#else
#define TEX_LIN(c) (c)
#define OUT_COL(c) (c)
#endif
#define HEX_LIN(c) ((c) * ((c) * ((c) * 0.305306011 + 0.682171111) + 0.012522878))

// Turf as photographed in sun is duller and bluer than its textures; patches vary from lush to straw.
vec3 turf(vec3 c, float patch_n) {
	c = mix(vec3(dot(c, vec3(0.2126, 0.7152, 0.0722))), c, 0.82) * vec3(0.90, 1.01, 1.04);
	return c * mix(vec3(0.80, 0.92, 0.88), vec3(1.20, 1.07, 0.98), smoothstep(0.30, 0.70, patch_n));
}

// Slow cloud shadows over the land. The flying area itself stays in the sun, where the model is lit by the full sun too.
float cloud_shade(sampler2D noise, vec2 p, float time, float cover) {
	float n = textureLod(noise, p * 0.0011 + vec2(time * 0.0016, time * 0.0007), 0.0).r * 0.7 + textureLod(noise, p.yx * 0.0031 + vec2(time * 0.0016, 0.0), 0.0).g * 0.3;
	return 1.0 - 0.5 * cover * smoothstep(0.50, 0.66, n) * smoothstep(45.0, 130.0, length(p));
}
