shader_type spatial;
// Painted miniature: vertex colour is the paint, UV holds roughness and metal, alpha below 1 glows.
instance uniform float flash = 0.0; // above 0: struck. Below 0: out of the fight.
uniform sampler2D grain : filter_linear_mipmap, repeat_enable;
varying vec3 op;
void vertex() { op = VERTEX; }
void fragment() {
	vec3 c = pow(max(COLOR.rgb, vec3(0.0)), vec3(2.2)); // edge pixels can extrapolate below zero
	float g = texture(grain, op.xz * 0.9 + op.yy * vec2(0.7, 0.4)).r - 0.5;
	c *= 1.0 + g * 0.35;
	float hit = max(flash, 0.0), gone = max(-flash, 0.0);
	c = mix(c, vec3(dot(c, vec3(0.3, 0.6, 0.1))) * 0.6, gone * 0.7);
	ALBEDO = mix(c, vec3(1.0, 0.95, 0.85), hit * 0.55);
	ROUGHNESS = clamp(UV.x + g * 0.25, 0.05, 1.0);
	METALLIC = clamp(UV.y, 0.0, 1.0);
	SPECULAR = 0.4;
	float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	EMISSION = c * clamp(1.0 - COLOR.a, 0.0, 1.0) * 2.0 * (1.0 - gone) + c * rim * 0.5 * (1.0 - gone) + vec3(1.0, 0.85, 0.65) * hit * 0.32;
}
