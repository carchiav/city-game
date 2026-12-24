shader_type spatial;
// Light that headlamps throw on the road at night.
render_mode unshaded, blend_add, depth_draw_never, shadows_disabled;
global uniform float night;
global uniform float data_view;

void vertex() {
	vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	vec3 c = CAMERA_POSITION_WORLD - w; float d = length(c); w += c / d * min(0.03 + d * 0.004, 0.45 * d);
	POSITION = PROJECTION_MATRIX * (VIEW_MATRIX * vec4(w, 1.0));
}

void fragment() {
	// UV.y 0 at the bumper, 1 far ahead; two overlapping beams
	float z = 1.0 - UV.y, x = UV.x * 2.0 - 1.0, wide = mix(0.16, 0.62, z), a = 0.0;
	for (int i = -1; i <= 1; i += 2) { float u = (x - float(i) * 0.17) / wide; a += exp(-u * u * 2.6); }
	a *= smoothstep(0.0, 0.10, z) * pow(max(0.0, 1.0 - z), 1.6) * (1.0 - smoothstep(0.8, 1.0, abs(x)));
	ALBEDO = vec3(1.0, 0.92, 0.78) * a * 0.15 * night * (1.0 - data_view);
}

