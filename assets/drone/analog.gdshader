shader_type canvas_item;
render_mode unshaded;
// An analog 5.8 GHz picture in FPV goggles: wide lens, soft PAL picture, on-screen display, then whatever the radio link does to it.
uniform sampler2D screen : hint_screen_texture, repeat_disable, filter_linear;
uniform sampler2D osd_idx : filter_nearest, repeat_disable;
uniform sampler2D osd_font : filter_nearest, repeat_disable;
uniform float noise = 0.02;     // 0 clean, 1 snow
uniform float ghost = 0.0;      // reflections
uniform float tear = 0.0;       // sync loss
uniform float colour = 1.0;
uniform float lines = 0.0;      // supply noise
uniform float seed = 0.0;       // new every field
uniform float clock = 0.0;
uniform float roll = 0.0;
uniform float window = 1.7778;  // aspect of the window and of the picture in it
uniform float picture = 1.3333;
uniform float lens = 0.5;       // tan(diagonal angle / 4)
uniform vec2 view_tan = vec2(1.0); // tan of the half angles the 3D camera draws
uniform float digital = 0.0;    // 1 = clean picture, for comparison

float h1(float p) { p = fract(p * 0.1031); p *= p + 33.33; p *= p + p; return fract(p); }
float h2(vec2 p) { vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }

vec3 scene(vec2 p) {
	vec2 q = p * 2.0 - 1.0; q.x *= picture; q /= length(vec2(picture, 1.0));
	vec2 t = q * (2.0 * lens / (1.0 - dot(q, q) * lens * lens));
	return textureLod(screen, 0.5 + 0.5 * t / view_tan, 0.0).rgb;
}
const vec3 Y = vec3(0.299, 0.587, 0.114);

void fragment() {
	vec2 p = UV; float a = window / picture;
	if (a > 1.0) p.x = (p.x - 0.5) * a + 0.5; else p.y = (p.y - 0.5) / a + 0.5;
	vec2 inside = step(abs(p - 0.5), vec2(0.5));
	float on = inside.x * inside.y, keep = 1.0 - digital;
	// 576 lines, two fields
	float row = floor(p.y * 576.0), line = floor(row * 0.5);
	float drift = roll; vec2 s = p; s.y = fract(s.y + drift);
	float bar = smoothstep(0.03, 0.0, abs(s.y - 0.985)) * step(0.0001, drift);
	// lines slide sideways when the receiver loses the sync pulses
	float block = floor(row / 14.0), kick = step(0.80 - tear * 0.55, h2(vec2(block, seed)));
	float shift = tear * tear * ((h2(vec2(line, seed)) - 0.5) * 0.05 + kick * (h2(vec2(block, seed + 7.0)) - 0.5) * 0.34);
	shift += (tear + ghost * 0.4) * 0.05 * exp(-p.y * 16.0) * sin(clock * 9.0 + p.y * 60.0) + (h2(vec2(line, seed + 3.0)) - 0.5) * 0.0011;
	s.x += shift * keep;
	const float dx = 1.0 / 560.0;
	vec3 c0 = scene(s), l1 = scene(s - vec2(dx, 0.0)), r1 = scene(s + vec2(dx, 0.0)), l3 = scene(s - vec2(dx * 4.0, 0.0)), r3 = scene(s + vec2(dx * 4.0, 0.0));
	float y0 = dot(c0, Y), y1 = dot(l1 + r1, Y) * 0.5, y3 = dot(l3 + r3, Y) * 0.5;
	float luma = y0 * 0.5 + y1 * 0.5; luma += 0.55 * (luma - (y1 + y3) * 0.5);      // the camera sharpens hard, edges ring
	vec3 wide = (l1 + r1 + l3 + r3 + c0) * 0.2; float wy = dot(wide, Y);
	vec2 uv = vec2(wide.b - wy, wide.r - wy) * vec2(0.493, 0.877) * 1.12;              // blurred colour, as the carrier only has room for that
	// reflections arrive a little later: a pale copy to the right
	if (ghost > 0.01) { luma += (dot(scene(s - vec2(0.022, 0.0)), Y) - 0.45) * ghost * 0.8; luma += (dot(scene(s - vec2(0.051, 0.0)), Y) - 0.45) * -ghost * 0.35; }
	// colour carrier: crawl on edges, hue errors line by line, then gone
	float crawl = (y0 - y1) * sin((p.x * 720.0 + row * 1.5 + seed) * 2.1); uv += crawl * 0.35 * vec2(1.0, -1.0);
	float hue = (1.0 - colour) * 5.0 * (h2(vec2(line, seed + 11.0)) - 0.5) + noise * 0.9 * (h2(vec2(line, seed + 5.0)) - 0.5); uv = mat2(vec2(cos(hue), sin(hue)), vec2(-sin(hue), cos(hue))) * uv * smoothstep(0.0, 0.5, colour);
	luma = luma * 0.93 + 0.035;
	// on-screen display: drawn on the aircraft, so it suffers with the picture
	vec2 cell = s * vec2(30.0, 16.0); vec2 id = floor(cell); float glyph = floor(textureLod(osd_idx, (id + 0.5) / vec2(30.0, 16.0), 0.0).r * 255.0 + 0.5);
	if (glyph > 0.5 && s.x > 0.0 && s.x < 1.0) { vec2 g = (vec2(mod(glyph, 16.0), floor(glyph / 16.0)) + (floor(fract(cell) * vec2(12.0, 18.0)) + 0.5) / vec2(12.0, 18.0)) / vec2(16.0, 8.0); vec2 o = textureLod(osd_font, g, 0.0).rg; luma = mix(mix(luma, 0.02, o.g), 0.97, o.r); uv *= 1.0 - max(o.r, o.g); }
	// supply noise: bands that climb with motor speed, and a slow hum bar
	luma += keep * lines * (0.10 * sin(p.y * 210.0 + clock * 47.0) * (0.5 + 0.5 * sin(p.y * 9.0 - clock * 5.0)) + 0.05 * sin(row * 1.9 + clock * 90.0)) ;
	// receiver noise: fine grain first, then white and black dashes, then snow
	vec2 px = vec2(floor(p.x * 720.0), row); float grain = h2(px + seed * 17.0) - 0.5, soft = h2(vec2(floor(p.x * 260.0), row) + seed * 31.0) - 0.5;
	luma += keep * (grain * 0.10 + soft * 0.10) * (0.35 + noise * 5.0) * 0.55;
	float n2 = noise * noise, len = 40.0 + 90.0 * h2(vec2(row, seed + 1.0)), dash = h2(vec2(floor(p.x * len + 10.0 * h2(vec2(row, seed))), row + seed * 13.0)), burst = 0.6 + 0.8 * step(0.72, h2(vec2(floor(p.y * 34.0), seed + 2.0)));
	float dens = clamp(noise * 0.10 + n2 * 0.55, 0.0, 1.0) * burst; if (dash < dens * keep) { float w = h2(vec2(dash * 991.0, row)); luma = mix(luma, w > 0.42 ? 1.0 : 0.0, 0.55 + 0.45 * noise); uv *= 0.2; }
	float snow = clamp((noise - 0.55) / 0.45, 0.0, 1.0) * keep; luma = mix(luma, h2(vec2(floor(p.x * 380.0), row) + seed * 7.0) * 0.85, snow * 0.92); uv *= 1.0 - snow;
	uv += keep * noise * 0.22 * (vec2(h2(vec2(floor(p.x * 90.0), line + seed * 3.0)), h2(vec2(floor(p.x * 90.0), line + seed * 5.0 + 9.0))) - 0.5);
	luma = mix(luma, 0.0, bar); luma *= 1.0 - 0.055 * keep * mod(row + seed, 2.0);
	vec3 rgb = vec3(luma + uv.y / 0.877, 0.0, luma + uv.x / 0.493); rgb.g = (luma - 0.299 * rgb.r - 0.114 * rgb.b) / 0.587;
	// goggle optics: darker towards the corners, soft frame
	vec2 e = abs(p - 0.5) * 2.0; float v = 1.0 - 0.30 * pow(dot(p - 0.5, p - 0.5) * 2.0, 1.4); vec2 f = smoothstep(vec2(1.0), vec2(0.992), e);
	COLOR = vec4(clamp(rgb, 0.0, 1.0) * v * f.x * f.y * on, 1.0);
}
