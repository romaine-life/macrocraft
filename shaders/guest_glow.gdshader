shader_type spatial;
// The air behind somebody who is lit from behind: a glow in their colour, haze that drifts through it, and shafts that come round them.
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
uniform sampler2D soft : filter_linear_mipmap, repeat_enable;
uniform vec3 tint = vec3(1.0, 0.4, 0.2);
uniform float power = 1.0;
uniform float wide = 1.7;   // the shape of the square it is drawn on
uniform vec2 heart = vec2(0.5, 0.50); // where the light comes from
uniform float tight = 3.2;  // how close to them it stays
uniform float shafts = 1.0;
uniform float ground = 0.0; // 1 for the mist that lies along the edge of the table
float hash(vec2 p) { return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }
void fragment() {
	vec2 p = (UV - heart) * vec2(wide, 1.0) * 2.0; float r = length(p), a;
	float drift = texture(soft, UV * vec2(0.55, 0.32) + vec2(TIME * 0.010, TIME * 0.004)).r, wisp = texture(soft, UV * vec2(1.3, 0.7) - vec2(TIME * 0.013, 0.0) + drift * 0.15).r;
	float haze = smoothstep(0.25, 0.80, drift * 0.6 + wisp * 0.4);
	if (ground > 0.5) {
		float up = 1.0 - UV.y; a = smoothstep(0.0, 0.16, up) * exp(-up * 3.4) * (1.0 - smoothstep(0.45, 1.0, up)) * (1.0 - smoothstep(0.30, 1.0, abs(UV.x - 0.5) * 2.0)) * (0.25 + 1.1 * haze);
	} else {
		float an = atan(p.x, -p.y) / 6.2831853; // no seam where anybody looks
		float ray = texture(soft, vec2(an * 1.9 + 0.13, TIME * 0.006)).r * 0.6 + texture(soft, vec2(an * 5.3, 0.4 - TIME * 0.009)).r * 0.4;
		ray = smoothstep(0.44, 0.68, ray);
		a = exp(-r * r * tight) * (0.55 + 0.75 * haze) + exp(-r * tight * 0.62) * ray * shafts * (0.25 + 0.9 * haze) * 0.55;
		vec2 q = abs(UV - 0.5) * 2.0; a *= (1.0 - smoothstep(0.55, 1.0, q.x)) * (1.0 - smoothstep(0.55, 1.0, q.y));
	}
	// A little paler where it is strongest, as light through haze is.
	vec3 c = mix(tint, vec3(dot(tint, vec3(0.4, 0.5, 0.1))) * 1.7, clamp(a * 0.22, 0.0, 0.22));
	ALBEDO = c * a * power * (1.0 + (hash(FRAGCOORD.xy) - 0.5) * 0.12);
}
