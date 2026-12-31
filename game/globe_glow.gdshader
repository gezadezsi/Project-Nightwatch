// The glow round the rim of the world: the far side of a slightly larger ball.
shader_type spatial;
render_mode unshaded, cull_front, blend_add, depth_draw_never;

uniform vec3 sun;

varying vec3 outward;

void vertex() {
	outward = normalize(VERTEX);
}

void fragment() {
	vec3 n = normalize(outward);
	vec3 view = normalize(INV_VIEW_MATRIX[3].xyz - n * 5.5);
	float depth = clamp(-dot(n, view), 0.0, 1.0);
	ALBEDO = vec3(0.05, 0.8, 0.7) * pow(depth, 2.2) * 0.7 * (0.35 + 0.65 * smoothstep(-0.4, 0.5, dot(n, sun)));
}
