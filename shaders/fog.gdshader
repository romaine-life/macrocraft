shader_type spatial;
// Fog of war, drawn once over the finished table. The picture it reads was taken before any flash or shell was drawn, so nothing that glows in unseen ground shows through.
render_mode unshaded, blend_mix, depth_test_disabled, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
uniform sampler2D screen : hint_screen_texture, repeat_disable, filter_linear;
uniform sampler2D depth : hint_depth_texture, repeat_disable, filter_nearest;
uniform sampler2D seen : repeat_disable, filter_linear; // R seen now, G ever seen
uniform sampler2D soft : repeat_enable, filter_linear_mipmap;
uniform vec2 size;
uniform vec2 pad; // the grid may reach a little past the table
uniform float amount = 1.0;
uniform float dark = 0.6;
void vertex() { POSITION = vec4(VERTEX.xy, 1.0, 1.0); }
void fragment() {
	vec4 v = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, texture(depth, SCREEN_UV).r, 1.0);
	vec3 p = (INV_VIEW_MATRIX * vec4(v.xyz / v.w, 1.0)).xyz, eye = INV_VIEW_MATRIX[3].xyz;
	vec2 at = p.xz;
	float inside = min(min(at.x, size.x - at.x), min(at.y, size.y - at.y));
	inside = smoothstep(-0.55, 0.05, inside);
	// Mist hangs a little above the table, so it slides against the ground as the view moves.
	vec3 ray = p - eye; vec2 air = (eye + ray * ((0.9 - eye.y) / min(ray.y, -0.001))).xz;
	float drift = texture(soft, air * 0.045 + TIME * vec2(0.0050, 0.0021)).r;
	float wisp = texture(soft, air * 0.115 + TIME * vec2(-0.0083, 0.0047) + drift * 0.12).r;
	vec4 m = texture(seen, (at + (vec2(drift, wisp) - 0.5) * 1.3) / pad);
	float hid = (1.0 - smoothstep(0.12, 0.82, m.r)) * inside * amount;
	vec3 c = texture(screen, SCREEN_UV).rgb;
	// The same ground, only darker. It keeps more than half of its own colour, so that a meadow in the fog is still a meadow. Ground seen before is a little lighter than ground never seen.
	vec3 grey = vec3(dot(c, vec3(0.25, 0.60, 0.15)));
	vec3 was = mix(grey, c, 0.72) * (1.0 - 0.86 * dark);
	vec3 never = mix(grey, c, 0.62) * (1.0 - 1.18 * dark + 0.27 * dark * dark);
	float thick = smoothstep(0.34, 0.78, drift * 0.65 + wisp * 0.35);
	vec3 f = mix(max(never, vec3(0.0)), was, m.g) + vec3(0.0085, 0.0090, 0.0088) * thick * mix(1.25, 0.7, m.g) * (0.4 + dark);
	ALBEDO = f; ALPHA = hid;
}
