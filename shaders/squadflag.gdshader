shader_type spatial;
// The small flag a squad carries. It moves far less than a captain's, because its marks have to be read.
render_mode cull_disabled, shadows_disabled, depth_draw_never;
uniform sampler2D cloth : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform vec2 size = vec2(1.35, 0.92);
uniform float hoist = 0.067; // where on the picture the pole is
uniform float phase = 0.0;
uniform float limp = 0.0;    // 1 while its package is jammed: it hangs down
uniform float open = 1.0;    // how much of it has unrolled
uniform float gust = 0.0;    // the snap of a new cloth
uniform float shown = 1.0;   // lower while somebody stands behind it, and while it falls
varying float fold;
void vertex() {
	float x = max(0.0, UV.x - hoist), live = 1.0 - 0.9 * limp, grow = pow(x, 0.8) * live;
	float a = x * 5.6 - phase, b = x * 11.0 - phase * 1.6;
	fold = (-sin(a) * (0.9 + 2.2 * gust) - sin(b) * 0.4) * grow + limp * sin(x * 24.0) * 0.9;
	float turn = -1.18 * limp, l = (UV.x - hoist) * size.x * open; vec2 along = vec2(cos(turn), sin(turn));
	float top = (0.5 - UV.y) * size.y * (1.0 - 0.35 * limp * x);
	VERTEX = vec3(along.x * l, top + along.y * l + sin(a) * (0.035 + 0.05 * gust) * grow, (cos(a) * (0.09 + 0.2 * gust) + cos(b) * 0.03) * grow + limp * sin(x * 24.0) * 0.04);
	NORMAL = normalize(vec3(-fold * 0.5, 0.12, 1.0)); TANGENT = vec3(1.0, 0.0, 0.0); BINORMAL = vec3(0.0, 1.0, 0.0);
}
void fragment() {
	vec4 c = texture(cloth, UV); float shade = 1.0 + clamp(fold, -1.5, 1.5) * 0.15;
	ALBEDO = c.rgb * shade * 0.72; ROUGHNESS = 0.9; SPECULAR = 0.1; if (!FRONT_FACING) NORMAL = -NORMAL;
	// It keeps its colours in any light, so the blue of the player stays the same on every table.
	EMISSION = c.rgb * shade * 0.2; ALPHA = c.a * shown;
}
