// The world as a war room shows it: dark sea, shaded land, glowing coasts and a thin grid.
shader_type spatial;
render_mode unshaded;

uniform sampler2D relief : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D land : filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec3 sun;

varying vec3 outward;

void vertex() {
	outward = normalize(VERTEX);
}

float height(vec2 uv) {
	return texture(relief, uv).r;
}

void fragment() {
	vec3 n = normalize(outward);
	vec3 view = normalize(INV_VIEW_MATRIX[3].xyz - n * 5.0);
	vec2 m = texture(land, UV).rg;
	float ashore = smoothstep(0.35, 0.65, m.r);
	vec2 step = vec2(1.0 / 4096.0, 1.0 / 2048.0) * 1.5;

	vec3 sea = mix(vec3(0.003, 0.010, 0.022), vec3(0.008, 0.030, 0.055), height(UV));
	sea += vec3(0.0, 0.09, 0.11) * m.g * (1.0 - ashore);
	vec3 ground = vec3(0.035, 0.070, 0.045) + vec3(0.06, 0.075, 0.035) * height(UV);
	ground *= 1.0 + (height(UV - step) - height(UV + step)) * 4.0;
	vec3 colour = mix(sea, ground, ashore);

	float coast = 1.0 - smoothstep(0.0, 1.4, abs(m.r - 0.5) / max(fwidth(m.r), 0.001));
	colour = mix(colour, vec3(0.20, 0.75, 0.62), coast * 0.85);

	// A line every 15 degrees.
	vec2 grid = UV * vec2(24.0, 12.0);
	vec2 off = abs(fract(grid - 0.5) - 0.5) / max(fwidth(grid), vec2(0.0001));
	colour += vec3(0.02, 0.09, 0.09) * (1.0 - min(min(off.x, off.y), 1.0));

	// Night dims the map but never hides it.
	colour *= 0.95 + 0.55 * smoothstep(-0.3, 0.6, dot(n, sun));
	colour += vec3(0.02, 0.35, 0.36) * pow(1.0 - max(dot(n, view), 0.0), 3.0);
	ALBEDO = colour;
}
