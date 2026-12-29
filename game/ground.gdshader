// The battle map's floor: kinds of ground blend with ragged edges, and the fog of war lies softly over them.
shader_type spatial;
render_mode cull_back, diffuse_lambert, specular_disabled;

// Four texels to a tile, each naming the ground there: 0 grass, 1 soil, 2 road, 3 concrete, 4 planks, 5 deck, 6 water.
uniform sampler2D splat : filter_nearest;
// One texel to a tile: red is explored, green is in sight.
uniform sampler2D fog : filter_linear, repeat_disable;
uniform sampler2D grass : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D soil : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D road : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D concrete : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D planks : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D deck : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D water : source_color, filter_linear_mipmap, repeat_enable;
uniform vec2 tiles;
uniform float tile_size = 2.0;
uniform bool upper = false;

varying vec3 world;

void vertex() { world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }

float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
}

int kind(ivec2 at) {
	ivec2 size = textureSize(splat, 0);
	return int(texelFetch(splat, clamp(at, ivec2(0), size - 1), 0).r * 255.0 + 0.5);
}

vec3 surface(int k, vec2 at) {
	if (k == 0) return texture(grass, at / 8.0).rgb;
	if (k == 1) return texture(soil, at / 8.0).rgb;
	if (k == 2) return texture(road, at / 8.0).rgb;
	if (k == 3) return texture(concrete, at / 8.0).rgb;
	if (k == 4) return texture(planks, at / 8.0).rgb;
	if (k == 5) return texture(deck, at / 4.0).rgb;
	return texture(water, at / 6.0).rgb;
}

void fragment() {
	vec2 at = world.xz;
	vec2 tile = at / tile_size + 0.5;
	int here = kind(ivec2(floor(tile * 4.0)));
	vec3 colour;
	// Laid floors keep straight edges; open ground does not.
	if (here >= 3 && here <= 5) {
		colour = surface(here, at);
	} else {
		vec2 wobble = vec2(noise(at * 1.3), noise(at * 1.3 + 17.0)) - 0.5;
		wobble += (vec2(noise(at * 5.0), noise(at * 5.0 + 31.0)) - 0.5) * 0.4;
		vec2 sub = tile * 4.0 - 0.5 + wobble * 2.6;
		ivec2 i = ivec2(floor(sub));
		vec2 f = smoothstep(0.2, 0.8, fract(sub));
		vec4 weight = vec4((1.0 - f.x) * (1.0 - f.y), f.x * (1.0 - f.y), (1.0 - f.x) * f.y, f.x * f.y);
		colour = vec3(0.0);
		for (int n = 0; n < 4; n++) {
			int k = kind(i + ivec2(n % 2, n / 2));
			if (k >= 3 && k <= 5) k = here;
			colour += surface(k, at) * weight[n];
		}
	}
	// Broad patches of light and dark, so the pictures do not visibly repeat.
	float strength = here == 0 || here == 1 ? 1.0 : 0.35;
	colour *= 1.0 + (noise(at * 0.11) * 0.24 + noise(at * 0.37) * 0.12 - 0.18) * strength;

	vec2 seen = texture(fog, tile / tiles).rg;
	if (upper && texelFetch(fog, ivec2(floor(tile)), 0).r < 0.5) discard;
	float shown = smoothstep(0.15, 0.85, seen.r);
	float lit = smoothstep(0.1, 0.9, seen.g);
	ALBEDO = colour * shown * mix(vec3(0.36, 0.40, 0.52), vec3(1.0), lit);
	ROUGHNESS = 1.0;
}
