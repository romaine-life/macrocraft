shader_type canvas_item;
// Laid over the table and under every panel: what it multiplies by is warm white in the middle and dim and cool in the corners.
render_mode blend_mul, unshaded;
uniform vec2 middle = vec2(0.5, 0.47);
uniform float dark = 0.27;
uniform float reach = 1.0;
void fragment() {
	vec2 q = (UV - middle) / (vec2(0.5, 0.5) + abs(middle - 0.5)); float r = length(q * vec2(0.80, 0.72)) / reach, f = smoothstep(0.28, 1.08, r);
	vec3 c = mix(vec3(1.0, 0.996, 0.985), vec3(0.97, 0.985, 1.0) * (1.0 - dark), f);
	// A grain of noise, so the slope shows no steps.
	c += (fract(sin(dot(FRAGCOORD.xy, vec2(12.9898, 78.233))) * 43758.5453) - 0.5) / 255.0;
	COLOR = vec4(c, 1.0);
}
