shader_type spatial;
// A line of constant width around each miniature, drawn from the back of a slightly larger copy.
render_mode unshaded, cull_front, shadows_disabled;
instance uniform float mark : instance_index(1) = 0.0; // 1 when selected. Below 0 the line gets thinner, and at -1 it is gone: the fallen have none
varying flat float lit;
vec3 unfold(vec2 f) { vec3 d = vec3(f.x, 1.0 - abs(f.x) - abs(f.y), f.y); float t = max(-d.y, 0.0); d.x += d.x >= 0.0 ? -t : t; d.z += d.z >= 0.0 ? -t : t; return normalize(d); }
void vertex() {
	lit = max(mark, 0.0);
	vec4 v = MODELVIEW_MATRIX * vec4(VERTEX, 1.0);
	vec4 near = PROJECTION_MATRIX * v;
	// Set back a little, so it shows around the piece and not between its own arms and body.
	vec4 back = PROJECTION_MATRIX * (v + vec4(normalize(v.xyz) * 0.3, 0.0));
	vec2 o = (PROJECTION_MATRIX * vec4((MODELVIEW_MATRIX * vec4(unfold(UV2), 0.0)).xy, 0.0, 0.0)).xy; // the projection may flip y
	float px = mark < 0.0 ? 1.4 * (1.0 + mark) : 1.4 + mark * 0.35;
	POSITION = vec4(near.xy + normalize(o + vec2(1e-5)) * px * 2.0 / VIEWPORT_SIZE * near.w, back.z / back.w * near.w, near.w);
	if (IN_SHADOW_PASS || mark < -0.97) POSITION = vec4(2.0, 2.0, 2.0, 1.0);
}
void fragment() { ALBEDO = mix(vec3(0.006, 0.006, 0.008), vec3(0.30, 0.40, 0.44), lit); }
