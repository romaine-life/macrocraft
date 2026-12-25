shader_type spatial;
// Every flat effect in one draw call. INSTANCE_CUSTOM: shape, its parameter, how additive it is, brightness.
render_mode unshaded, blend_premul_alpha, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
varying flat vec4 k;
varying flat vec4 tint;
varying vec2 ground;
uniform vec3 zones[32]; // where something is about to blow up: the middle and how far it reaches
uniform float light; // 1 on a table that is nearly as light as the marks: there a warning gets deeper towards the blast and not brighter
float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float noise(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y); }
void vertex() {
	k = INSTANCE_CUSTOM; tint = vec4(pow(COLOR.rgb, vec3(2.2)), COLOR.a); ground = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
	vec4 at = MODELVIEW_MATRIX * vec4(VERTEX, 1.0); POSITION = PROJECTION_MATRIX * at;
	// A puff of smoke is a flat picture facing the camera. Its lower half dips under the table and would be cut off there in a straight line, so that half counts as nearer than it is.
	if (int(k.x + 0.5) == 3) { at.z += max(0.0, MODELVIEW_MATRIX[3].y - at.y) * 0.95; vec4 near = PROJECTION_MATRIX * at; POSITION.z = near.z / near.w * POSITION.w; }
}
void fragment() {
	vec2 p = clamp(UV, 0.0, 1.0) * 2.0 - 1.0; // edge pixels can extrapolate outside the quad
	float r = length(p), w = fwidth(r) + 0.001, a = 0.0, hot = 0.0;
	int shape = int(k.x + 0.5); float add = k.z, bright = k.w;
	if (shape == 0) { a = pow(max(0.0, 1.0 - r), 2.0); }
	else if (shape == 1) { float s = max(0.0, 1.0 - r); vec2 q = abs(p); a = clamp(pow(s, 3.0) * 1.5 + s * max(0.0, 1.0 - min(q.x, q.y) * 14.0), 0.0, 1.0); hot = pow(s, 4.0); }
	else if (shape == 2) { a = (1.0 - smoothstep(1.0 - w, 1.0, r)) * smoothstep(1.0 - k.y - w, 1.0 - k.y, r); }
	else if (shape == 3) { float n = noise(p * 2.2 + k.y * 37.0) * 0.6 + noise(p * 5.0 + k.y * 11.0) * 0.4; a = smoothstep(1.0, 0.45, r + (n - 0.4) * 0.75); hot = (0.5 - UV.y) * 0.3; }
	else if (shape == 4) { float y = max(0.0, 1.0 - abs(p.y)); a = y * y * smoothstep(k.y - 0.25, k.y + 0.25, UV.x) * (1.0 - smoothstep(0.96, 1.0, UV.x)); hot = pow(y, 6.0) * 0.8; }
	else if (shape == 5) {
		// k.z says how many circles were drawn before this one. Ground that one of them covers already is not filled again.
		float late = smoothstep(0.45, 1.0, k.y), wide = 0.045 + 0.075 * late, inside = 1.0 - smoothstep(1.0 - w, 1.0, r), once = 1.0;
		for (int i = 0; i < min(int(k.z + 0.5), 32); i++) if (distance(ground, zones[i].xy) < zones[i].z) once = 0.0;
		float rim = inside * smoothstep(1.0 - wide - w, 1.0 - wide, r); a = max(rim * (0.88 + 0.12 * late), inside * once * 0.13); hot = rim * late * 0.18 * (1.0 - light); add = 0.05; bright = mix(1.12, 1.0 - 0.45 * late, light);
	}
	else if (shape == 6) { float an = atan(p.y, p.x); float n = noise(vec2(an * 5.0, k.y * 91.0)) * 0.35 + noise(p * 6.0 + k.y * 13.0) * 0.25; a = smoothstep(1.0, 0.2, r + n) * 0.8; }
	else if (shape == 7) { float an = abs(atan(p.y, p.x)) / k.y; a = smoothstep(1.0, 0.3, an) * smoothstep(0.62, 0.9, r) * (1.0 - smoothstep(1.0 - w * 2.0, 1.0, r)); }
	else if (shape == 8) { a = 1.0 - smoothstep(0.55, 1.0, r); }
	else if (shape == 14) {
		// A cross in chalk: two quick strokes that skip over the grain.
		vec2 d = vec2(p.x + p.y, p.x - p.y) * 0.7071; float n = noise(p * 15.0 + k.y * 53.0) * 0.65 + noise(p * 5.0 + k.y * 19.0) * 0.45;
		float one = smoothstep(0.15, 0.07, abs(d.x + 0.05 * sin(d.y * 4.0 + k.y * 9.0))) * smoothstep(0.98, 0.84, abs(d.y)), two = smoothstep(0.15, 0.07, abs(d.y + 0.05 * sin(d.x * 3.0 + k.y * 5.0))) * smoothstep(0.90, 0.76, abs(d.x));
		a = max(one, two) * smoothstep(0.24, 0.56, n);
	}
	else {
		// Marks painted on the table. k.z is the width of the line here, and k.y how strong the fill is or how much of the clock is left.
		add = 0.3; float wide = k.z, inside = 1.0 - smoothstep(1.0 - w, 1.0, r), line = inside * smoothstep(1.0 - wide - w, 1.0 - wide, r), an = atan(p.x, p.y) / 6.2831853 + 0.5; // from the top, clockwise, once 0.5 is added
		if (shape == 9) {
			float tick = smoothstep(0.09, 0.05, abs(fract(an * 24.0 + TIME * 0.12) - 0.5)) * smoothstep(1.0 - wide * 4.0, 1.0 - wide * 3.6, r) * step(r, 1.0 - wide);
			a = max(max(line, tick * 0.55), inside * (k.y * (0.15 + 0.55 * r * r) + step(0.001, k.y) * 0.18 * smoothstep(1.0 - wide * 7.0, 1.0, r))); hot = line * 0.12;
		}
		else if (shape == 10) { a = line * smoothstep(0.30, 0.26, abs(fract(an * 30.0 - TIME * 0.2) - 0.5)); }
		else if (shape == 11) { float have = smoothstep(k.y + 0.002, k.y - 0.002, fract(an + 0.5)); a = line * mix(0.16, 1.0, have); hot = line * have * 0.1; }
		else if (shape == 13) {
			// A strip across a road, with slanted stripes. k.z and k.w are the width of its border along each side.
			vec2 q = abs(p), b = vec2(k.z, k.w), e = fwidth(p) + 0.001; float rim = max(smoothstep(1.0 - b.x - e.x, 1.0 - b.x, q.x), smoothstep(1.0 - b.y - e.y, 1.0 - b.y, q.y));
			float stripe = smoothstep(0.20, 0.30, abs(fract((p.x / b.x + p.y / b.y) * 0.07 - TIME * 0.12) - 0.5)); a = max(rim, k.y * (0.5 + 1.1 * stripe)); hot = rim * 0.12; bright = 1.0;
		}
		else { vec2 q = abs(p); a = smoothstep(1.0, 0.80, q.x) * smoothstep(1.0, 0.55, q.y); }
	}
	a *= tint.a;
	ALBEDO = (tint.rgb + vec3(hot)) * a * bright;
	ALPHA = a * (1.0 - add);
}
