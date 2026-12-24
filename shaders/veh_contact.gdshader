shader_type spatial;
// Soft dark patch under people and vehicles where the sky cannot reach the ground.
render_mode unshaded, blend_mix, depth_draw_never, shadows_disabled, fog_disabled;
global uniform float data_view;
varying vec2 v_half;

void vertex() {
	// INSTANCE_CUSTOM: x strength, y edge softness (share of the half width), z corner roundness
	v_half = INSTANCE_CUSTOM.xy;
	// pulled towards the camera so it never fights with the road surface
	vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	vec3 to_cam = CAMERA_POSITION_WORLD - w; float d = length(to_cam);
	w += to_cam / d * min(0.02 + d * 0.004, 0.45 * d);
	POSITION = PROJECTION_MATRIX * (VIEW_MATRIX * vec4(w, 1.0));
}

void fragment() {
	vec2 p = abs(UV * 2.0 - 1.0);
	vec2 q = max(p - (1.0 - v_half.y), 0.0) / v_half.y;
	float k = 1.0 - clamp(length(q), 0.0, 1.0);
	ALBEDO = vec3(0.0); ALPHA = k * k * (3.0 - 2.0 * k) * v_half.x * (1.0 - 0.8 * data_view);
}
