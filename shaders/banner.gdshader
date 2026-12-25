shader_type spatial;
// Cloth in the wind. A pennant streams and snaps along its length; a standard hangs from its bar and swings like a weight.
render_mode cull_disabled, shadows_disabled, depth_draw_never;
uniform sampler2D cloth : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform float hanging = 0.0; // 0 pennant, 1 standard
uniform vec2 size = vec2(2.6, 0.95);
uniform float phase = 0.0; // moves on faster in more wind
uniform float limp = 0.0;  // 0 flying, 1 hanging down
uniform float lit = 0.0;   // glows when the horn is up
uniform float thin = 0.0;  // 1 while somebody stands behind it: the plain cloth lets him show, the animal stays
uniform float fallen = 0.0; // 1 on the ground: still, and dull
varying float fold;
void vertex() {
	float x = UV.x, y = UV.y, live = (1.0 - limp) * (1.0 - 0.7 * fallen);
	if (hanging < 0.5) {
		float a = x * 6.6 - phase, b = x * 12.0 - phase * 1.7, grow = pow(x, 0.75);
		float lift = (sin(a) * 0.15 + sin(b) * 0.045) * grow * live, out_ = (cos(a) * 0.26 + cos(b) * 0.07) * grow * live;
		fold = (-sin(a) * 1.72 - sin(b) * 0.84) * grow * live + limp * sin(x * 21.0) * 0.8;
		float turn = -limp * 1.22 - 0.10 * x * live, l = x * size.x; vec2 along = vec2(cos(turn), sin(turn));
		VERTEX = vec3(along.x * l, VERTEX.y * mix(1.0, 1.0 - 0.45 * x, limp) + along.y * l + lift, out_ + limp * sin(x * 21.0) * 0.05);
	} else {
		float swing = sin(phase * 0.42) * (0.16 * live + 0.03), w = sin(phase * 0.8 + x * 3.1) * 0.07 * live;
		fold = cos(phase * 0.8 + x * 3.1) * 0.55 * live * y + sin(x * 12.5) * 0.18 * y + limp * sin(x * 15.0) * 0.5;
		VERTEX.x += swing * y * y * size.y; VERTEX.z += w * y + 0.12 * y * live; VERTEX.y += abs(swing) * y * 0.12;
	}
	NORMAL = normalize(vec3(-fold * 0.55, 0.12, 1.0)); TANGENT = vec3(1.0, 0.0, 0.0); BINORMAL = vec3(0.0, 1.0, 0.0);
}
void fragment() {
	vec4 c = texture(cloth, UV);
	// Folds are shaded here as well, so they show in any light.
	float shade = 1.0 + clamp(fold, -1.6, 1.6) * 0.17;
	ALBEDO = c.rgb * shade; ROUGHNESS = 0.9; SPECULAR = 0.1; if (!FRONT_FACING) NORMAL = -NORMAL;
	// Only the pale parts light up, so the animal stays as clear as it was.
	float pale = smoothstep(0.12, 0.7, dot(c.rgb, vec3(0.33))); EMISSION = c.rgb * shade * (0.30 + lit * 1.35 * pale) + vec3(0.9, 0.30, 0.08) * lit * 0.16 * pale;
	float dull = 1.0 - 0.45 * fallen; ALBEDO *= dull; EMISSION *= dull;
	float mark = hanging < 0.5 ? 1.0 - pale : pale; ALPHA = c.a * mix(1.0, mix(hanging < 0.5 ? 0.5 : 0.3, 0.95, mark), thin);
}
