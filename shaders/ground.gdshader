shader_type spatial;
// Flocked, painted tabletop. control: R path, G bare earth by rocks, B grass tone, A table edge.
uniform sampler2D control : filter_linear, repeat_disable;
uniform sampler2D soft : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D grit : filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec2 size;
// The paints of this table, darkest first, and how its surface is worked. See game/TableLook.cs.
uniform vec3 deep = vec3(0.036, 0.049, 0.024);
uniform vec3 moss = vec3(0.050, 0.064, 0.028);
uniform vec3 dry = vec3(0.098, 0.090, 0.046);
uniform vec3 earth_dark = vec3(0.066, 0.048, 0.032);
uniform vec3 earth_light = vec3(0.115, 0.086, 0.057);
uniform vec3 pebble = vec3(0.21, 0.18, 0.135);
uniform vec3 lip_light = vec3(0.17, 0.145, 0.082);
uniform vec3 edge = vec3(0.045, 0.034, 0.024);
uniform float speckle = 0.85;
uniform float grain = 0.9;
uniform float swell = 0.9;
uniform float ripple = 0.0;
uniform float sparkle = 0.0;
varying vec2 at;
void vertex() { at = VERTEX.xz + size * 0.5; }
// Wind ripples: long crests that bend and fade in and out.
float waves(vec2 p) { float bend = texture(soft, p * 0.022).r, calm = texture(soft, p * 0.05 + 0.31).r; float w = sin((p.x * 0.55 + p.y) * 7.5 + bend * 46.0); return (w * 0.5 + 0.5) * smoothstep(0.36, 0.60, calm); }
float height(vec2 p, float dirt) { return texture(grit, p * 0.31).r * mix(grain, max(0.55, grain * 0.6), dirt) + texture(soft, p * 0.23).r * swell + (ripple > 0.0 ? waves(p) * 0.16 * ripple * (1.0 - dirt) : 0.0); }
void fragment() {
	vec4 m = texture(control, at / size);
	float big = texture(soft, at * 0.045).r, mid = texture(soft, at * 0.21 + 0.37).r, fine = texture(grit, at * 0.31).r, dots = texture(grit, at * 0.83 + 0.21).r;
	// The brush follows the texture, so borders between paints are ragged instead of blurred.
	float path = smoothstep(0.42, 0.58, m.r + (mid - 0.5) * 0.55 + (fine - 0.5) * 0.35);
	float bare = smoothstep(0.45, 0.62, m.g + (mid - 0.5) * 0.6 + (fine - 0.5) * 0.4);
	float dirt = max(path, bare);
	vec3 grass = mix(deep, moss, smoothstep(0.25, 0.62, m.b + (mid - 0.5) * 0.5));
	grass = mix(grass, dry, smoothstep(0.58, 0.85, m.b * 0.6 + big * 0.55 + (fine - 0.5) * 0.35) * 0.75);
	grass *= 1.0 - 0.45 * speckle + speckle * fine;
	vec3 earth = mix(earth_dark, earth_light, smoothstep(0.25, 0.8, mid * 0.45 + fine * 0.6));
	earth = mix(earth, pebble, smoothstep(0.62, 0.76, dots) * 0.6);
	earth = mix(earth, earth * 0.62, bare * (1.0 - path) * 0.6);
	// Grass still shows through a road: feet have thinned it, they have not dug it up.
	vec3 c = mix(grass, earth, max(path * 0.84, bare));
	// Light dry-brushing where the flock meets bare earth.
	float lip = smoothstep(0.0, 0.5, dirt) * (1.0 - smoothstep(0.5, 1.0, dirt));
	c = mix(c, lip_light, lip * 0.4);
	float e = 0.05, h0 = height(at, dirt);
	vec3 n = normalize(vec3((h0 - height(at + vec2(e, 0), dirt)) * 1.5, 1.0, (h0 - height(at + vec2(0, e), dirt)) * 1.5));
	NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
	c = mix(c, edge, m.a);
	c = mix(vec3(dot(c, vec3(0.3, 0.6, 0.1))), c, 0.8) * 0.9;
	ALBEDO = c;
	ROUGHNESS = 0.95; SPECULAR = 0.15;
	// Frost: single grains that catch the lamp, and move with the eye.
	if (sparkle > 0.0) { float s = texture(grit, at * 2.7).r * texture(grit, at * 2.3 + VIEW.xy * 0.35 + 0.5).r; EMISSION = vec3(0.75, 0.85, 1.0) * smoothstep(0.50, 0.60, s) * 0.5 * sparkle * (1.0 - dirt) * (1.0 - m.a); }
	AO = 0.75 + 0.25 * fine;
}
