shader_type spatial;
// Painted miniature: vertex colour is the paint, UV holds roughness and metal, alpha below 1 glows.
instance uniform float flash : instance_index(0) = 0.0; // above 0: struck. Below 0: out of the fight. Down to -2: one of the fallen.
uniform float wear = 0.0;
uniform float glow = 3.2; // how bright a glowing part is
uniform sampler2D grain : filter_linear_mipmap, repeat_enable;
varying vec3 op;
void vertex() { op = VERTEX; }
void fragment() {
	vec3 c = pow(max(COLOR.rgb, vec3(0.0)), vec3(2.2)); // edge pixels can extrapolate below zero
	float g = texture(grain, op.xz * 0.9 + op.yy * vec2(0.7, 0.4)).r - 0.5;
	float fine = texture(grain, op.xy * 2.3 + op.zz * vec2(1.7, 0.6)).r - 0.5;
	float metal = clamp(UV.y, 0.0, 1.0), rough = UV.x, lamp = clamp(1.0 - COLOR.a, 0.0, 1.0);
	c *= 1.0 + g * 0.45;
	// Paint is chipped down to the metal here and there, and boots and hems are muddy.
	float chip = smoothstep(0.17, 0.24, g * 0.55 + fine * 0.6) * step(0.01, metal) * (1.0 - lamp);
	c = mix(c, vec3(0.30, 0.29, 0.27), chip * 0.5); metal = mix(metal, 0.85, chip * 0.6); rough = mix(rough, 0.35, chip * 0.5);
	float mud = (1.0 - smoothstep(0.12, 0.62, op.y + g * 0.35)) * wear * (1.0 - lamp);
	c = mix(c, vec3(0.045, 0.034, 0.024), mud * 0.6); metal *= 1.0 - mud * 0.8; rough = mix(rough, 0.95, mud);
	float hit = max(flash, 0.0), gone = clamp(-flash, 0.0, 1.0), cold = clamp(-flash - 1.0, 0.0, 1.0);
	c = mix(c, vec3(dot(c, vec3(0.3, 0.6, 0.1))) * 0.8 + 0.012, gone * 0.75 + cold * 0.1);
	// The fallen go dull, the pale parts most, so that nobody takes them for the living.
	c = mix(c, c * 0.42 / (1.0 + 3.0 * max(c.r, max(c.g, c.b))), cold); metal *= 1.0 - 0.6 * cold; rough = mix(rough, 0.95, cold * 0.7);
	// Whoever is struck lights up in his own colours. White would take away whose he is, just when everybody looks at him.
	ALBEDO = c * (1.0 + hit * 1.2);
	ROUGHNESS = clamp(rough + g * 0.3, 0.08, 1.0);
	METALLIC = metal * (1.0 - hit * 0.5);
	SPECULAR = 0.45;
	float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	EMISSION = c * lamp * glow * (1.0 - gone) + c * rim * 0.35 * (1.0 - gone) + c * hit * 0.9;
}
