shader_type spatial;
// Halo of the head and tail lamps at night; never smaller than a pixel or two, so a distant train still reads as moving lights.
render_mode unshaded, blend_add, depth_draw_never, shadows_disabled, cull_disabled, fog_disabled;
global uniform float night;
global uniform float data_view;
varying flat vec3 v_c;

void vertex() {
	// VERTEX.x side, UV corner. INSTANCE_CUSTOM: lamp x, lamp y, lamp z, 1 head or 2 tail
	bool head = INSTANCE_CUSTOM.w < 1.5; vec3 p = (MODEL_MATRIX * vec4(VERTEX.x * INSTANCE_CUSTOM.x, INSTANCE_CUSTOM.y, INSTANCE_CUSTOM.z, 1.0)).xyz;
	vec3 to = CAMERA_POSITION_WORLD - p; float d = max(length(to), 0.01); to /= d; float face = dot(normalize(MODEL_MATRIX[2].xyz), to);
	float px = abs(d * 2.0 / (PROJECTION_MATRIX[1][1] * VIEWPORT_SIZE.y)), s = max(head ? 0.50 : 0.32, px * (head ? 3.0 : 2.2));
	float k = smoothstep(-0.05, 0.75, face) * night * (1.0 - data_view) * min(1.0, 0.25 + 60.0 / d) * mix(1.0, 0.45, smoothstep(12.0, 3.0, d));
	v_c = (head ? vec3(1.0, 0.95, 0.86) * 1.7 : vec3(1.0, 0.05, 0.02)) * k; if (k < 0.002) s = 0.0;
	vec4 v = VIEW_MATRIX * vec4(p + to * 0.45, 1.0); v.xy += (UV * 2.0 - 1.0) * s; POSITION = PROJECTION_MATRIX * v;
}

void fragment() {
	float r = length(UV * 2.0 - 1.0), a = max(0.0, 1.0 - r); a = a * a * a + 0.6 * exp(-r * r * 40.0);
	ALBEDO = v_c * a;
}