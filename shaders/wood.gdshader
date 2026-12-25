shader_type spatial;
// Table timber. Planks run along x, or along z when turned.
uniform sampler2D soft : filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec3 dark = vec3(0.030, 0.016, 0.009);
uniform vec3 light = vec3(0.150, 0.080, 0.040);
uniform float plank = 0.0;
uniform float turned = 0.0;
uniform vec4 lamp = vec4(0.0); // the table's middle and half its size: the light falls off outside it
varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
	vec2 p = turned > 0.5 ? wp.zx : wp.xz; p.y += wp.y;
	float gap = 1.0, shift = 0.0;
	if (plank > 0.0) { float id = floor(p.y / plank); float f = fract(p.y / plank); shift = fract(sin(id * 91.7) * 437.5); gap = smoothstep(0.0, 0.012, f) * smoothstep(1.0, 0.988, f); }
	float warp = texture(soft, p * vec2(0.03, 0.11) + shift).r;
	float g = texture(soft, vec2(p.x * 0.035 + shift, p.y * 0.55 + warp * 0.35)).r * 0.6 + texture(soft, vec2(p.x * 0.09, p.y * 1.9 + shift)).r * 0.4;
	vec3 c = mix(dark, light, smoothstep(0.1, 0.95, g)) * (0.8 + 0.4 * shift) * mix(0.25, 1.0, gap);
	if (lamp.z > 0.0) { float out_by = length(max(abs(wp.xz - lamp.xy) - lamp.zw, vec2(0.0))); c *= 0.62 * exp(-out_by * 0.16) + 0.03; }
	ALBEDO = c; ROUGHNESS = 0.42 + 0.25 * g; SPECULAR = 0.2;
}
