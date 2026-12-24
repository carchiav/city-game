// Glass of the shelters at street stops.
shader_type spatial;
render_mode cull_disabled, depth_draw_never, shadows_disabled;
global uniform float data_view;
uniform float reach = 500.0;

void vertex() {
	VERTEX.x += 0.5 * INSTANCE_CUSTOM.y * VERTEX.z * VERTEX.z;
	VERTEX *= 1.0 - smoothstep(0.94, 1.0, distance(MODEL_MATRIX[3].xyz, CAMERA_POSITION_WORLD) / reach);
}

void fragment() {
	// a frosted band at eye level, the way big panes are marked
	float band = smoothstep(0.02, 0.03, UV.y - 0.62) * (1.0 - smoothstep(0.02, 0.03, UV.y - 0.68));
	ALBEDO = mix(vec3(0.42, 0.52, 0.53), vec3(0.8), band); ROUGHNESS = 0.08; SPECULAR = 0.6; ALPHA = mix(0.20, 0.5, band) * (1.0 - 0.5 * data_view);
}