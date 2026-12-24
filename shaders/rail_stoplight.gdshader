// Soft light on the ground around a stop at night. UV runs over the lit rectangle.
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, shadows_disabled;
global uniform float night;
global uniform float data_view;

void vertex() {
	vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz, c = CAMERA_POSITION_WORLD - w; float d = length(c);
	w += c / d * min(0.03 + d * 0.004, 0.45 * d); // a little towards the eye, so the ground never hides it
	POSITION = PROJECTION_MATRIX * (VIEW_MATRIX * vec4(w, 1.0));
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0; p.y = sign(p.y) * max(abs(p.y) - 0.35, 0.0) / 0.65; float a = max(0.0, 1.0 - dot(p, p));
	ALBEDO = vec3(1.0, 0.84, 0.60) * a * a * 0.11 * night * (1.0 - data_view);
}