shader_type spatial;
// Whoever stands on the far side of the table. The same paint as on the miniatures, but the light of the room never reaches it:
// there is only what the lamps behind them catch, a little of the lamp over the table from below, and their eyes.
render_mode fog_disabled, ambient_light_disabled;
uniform sampler2D grain : filter_linear_mipmap, repeat_enable;
uniform vec3 tint = vec3(1.0, 0.4, 0.2);
uniform float glow = 3.0;   // the eyes, and whatever else shines by itself
uniform float ink = 0.55;   // how much of their own colours is left in this light
uniform float waist = 0.55; // below this height, in their own size, they sink into the dark
uniform float edge = 0.6;   // the light that bends round them from the haze behind
varying vec3 op; varying vec3 on;
void vertex() { op = VERTEX; on = NORMAL; }
void fragment() {
	vec3 c = pow(max(COLOR.rgb, vec3(0.0)), vec3(2.2));
	float g = texture(grain, op.xz * 0.9 + op.yy * vec2(0.7, 0.4)).r - 0.5;
	float fine = texture(grain, op.xy * 2.3 + op.zz * vec2(1.7, 0.6)).r - 0.5;
	float metal = clamp(UV.y, 0.0, 1.0), rough = UV.x, lamp = clamp(1.0 - COLOR.a, 0.0, 1.0);
	float low = smoothstep(waist - 0.55, waist + 0.75, op.y);
	c = mix(vec3(dot(c, vec3(0.3, 0.6, 0.1))), c, ink) * (1.0 + g * 0.4);
	ALBEDO = c * low;
	ROUGHNESS = clamp(max(rough, 0.46) + g * 0.3 + fine * 0.15, 0.34, 1.0); // smoother than this and the lamps burn holes into the picture
	METALLIC = metal * 0.8;
	SPECULAR = 0.4 * low;
	// Only where they turn away from the eye and up or outward, as the haze is behind and above them.
	float turn = pow(1.0 - clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0), 3.5), out_ = smoothstep(-0.35, 0.75, on.y * 0.8 + abs(on.z) * 0.6);
	EMISSION = mix(c, tint * (0.4 + dot(c, vec3(0.5))), 0.6) * lamp * glow + tint * turn * out_ * edge * low * (0.55 + dot(c, vec3(1.2))) * (1.0 + g * 0.7);
}
