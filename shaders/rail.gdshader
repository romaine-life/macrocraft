shader_type canvas_item;
// The bottom of the screen in a fight, made of the same table: its rail along the top, dark table wood under it, and brass at the corners. The panels are set into it.
uniform sampler2D soft : filter_linear_mipmap, repeat_enable;
uniform vec2 size = vec2(1920.0, 208.0); // in pixels, like everything here
uniform float rail = 24.0;
uniform vec2 post = vec2(0.0);           // how wide a second beam down the right side is, and how far down it goes
uniform vec2 plates = vec2(0.0);         // how wide the brass is at the left and at the right end

const vec3 WOOD = vec3(0.054, 0.022, 0.008), GRAIN = vec3(0.276, 0.127, 0.045), BRASS = vec3(0.305, 0.174, 0.0235); // as on the table, in its light

float grain(vec2 p) {
	float warp = texture(soft, p * vec2(0.03, 0.11)).r;
	return texture(soft, vec2(p.x * 0.035, p.y * 0.55 + warp * 0.35)).r * 0.6 + texture(soft, vec2(p.x * 0.09, p.y * 1.9)).r * 0.4;
}
// A beam seen from a little in front: its top, its front, which catches more light, and the dark under it.
vec3 beam(float along, float down, float wide) {
	float q = down / wide, k = mix(0.86, 0.98, q); k = mix(k, 1.22, smoothstep(0.60, 0.66, q)); k = mix(k, 0.42, smoothstep(0.84, 0.92, q)); k += 0.75 * (1.0 - smoothstep(0.0, 1.8, down));
	return mix(WOOD, GRAIN, smoothstep(0.1, 0.95, grain(vec2(along, down) / 33.0))) * k;
}
// How far inside a plate this is, from its edge.
vec3 brass(vec2 p, vec2 z, vec3 c) {
	vec2 in_by = min(p, z - p); float edge = min(in_by.x, in_by.y); if (edge < 0.0) return c;
	vec3 b = BRASS * (0.9 + 0.2 * grain(p / 60.0)); b *= p.y > z.y - 3.5 ? 1.75 : 1.0; b += BRASS * 0.7 * (1.0 - smoothstep(0.6, 1.8, p.y));
	vec2 r = abs(p - z * 0.5) - (z * 0.5 - vec2(8.0, 8.5)); vec2 d = vec2(sign(p.x - z.x * 0.5), sign(p.y - z.y * 0.5)) * r / 3.0; float n = length(d);
	b *= 1.0 - 0.45 * smoothstep(1.7, 1.0, n); if (n < 1.0) b = BRASS * (0.75 + 1.5 * max(0.0, dot(vec3(d, sqrt(1.0 - n * n)), normalize(vec3(-0.45, -0.75, 0.55)))));
	return mix(c * 0.4, b, smoothstep(0.0, 1.0, edge));
}
void fragment() {
	vec2 p = UV * size; vec3 c = mix(vec3(0.012, 0.007, 0.005), vec3(0.060, 0.032, 0.018), smoothstep(0.1, 0.95, grain(p / 40.0))) * 0.62;
	c *= mix(0.25, 1.0, smoothstep(rail, rail + 12.0, p.y));
	if (post.x > 0.0 && p.y < post.y) { float across = p.x - (size.x - post.x); if (across >= 0.0) c = beam(p.y, across, post.x); else c *= mix(0.4, 1.0, smoothstep(0.0, -7.0, across)); }
	if (p.y < rail) c = beam(p.x, p.y, rail);
	if (plates.x > 0.0) c = brass(p + vec2(3.0, 0.0), vec2(plates.x + 3.0, rail + 4.0), c);
	if (plates.y > 0.0) c = brass(vec2(size.x - p.x + 3.0, p.y), vec2(plates.y + 3.0, rail + 4.0), c);
	COLOR = vec4(pow(c, vec3(1.0 / 2.2)), 1.0);
}
