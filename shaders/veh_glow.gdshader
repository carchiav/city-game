shader_type spatial;
// Halo of each head and tail lamp at night; never smaller than a pixel or two, so distant traffic reads as moving lights.
render_mode unshaded, blend_add, depth_draw_never, shadows_disabled, cull_disabled, fog_disabled;
global uniform float night;
global uniform float data_view;
varying flat vec4 v_c;

void vertex() {
	// VERTEX.x side, VERTEX.z +1 head -1 tail; UV corner. INSTANCE_CUSTOM: half lamp spacing, head height, half length, lights + 64 * tail height in cm
	int data = int(INSTANCE_CUSTOM.w + 0.5); bool head = VERTEX.z > 0.0; float tail_y = float(data >> 6) * 0.01;
	vec3 p = (MODEL_MATRIX * vec4(VERTEX.x * INSTANCE_CUSTOM.x, head ? INSTANCE_CUSTOM.y : tail_y, VERTEX.z * INSTANCE_CUSTOM.z, 1.0)).xyz;
	vec3 to = CAMERA_POSITION_WORLD - p; float d = length(to); to /= d; float face = dot(normalize(MODEL_MATRIX[2].xyz), to) * VERTEX.z;
	float px = d * 2.0 / (PROJECTION_MATRIX[1][1] * VIEWPORT_SIZE.y); if (PROJECTION_MATRIX[1][1] < 0.0) px = -px;
	bool brake = (data & 2) != 0; float r = head ? 0.36 : (brake ? 0.30 : 0.20), s = max(r, px * (head ? 2.6 : 2.0));
	vec3 col = head ? vec3(1.0, 0.94, 0.82) * 1.5 : vec3(1.0, 0.05, 0.02) * (brake ? 1.5 : 0.75);
	// From high above both ends show a little, as in far_car_glow.gdshader.
	float k = max(smoothstep(-0.05, 0.75, face), face > -0.35 ? 0.55 * smoothstep(350.0, 1100.0, d) : 0.0) * night * (1.0 - data_view); if ((data & 1) == 0 && !(brake && !head)) k = 0.0;
	k *= max(min(1.0, 0.25 + 60.0 / d), 0.8 * smoothstep(450.0, 1300.0, d)) * mix(1.0, 0.45, smoothstep(12.0, 3.0, d));
	v_c = vec4(col * k, s / px); if (k < 0.002) s = 0.0;
	vec4 v = VIEW_MATRIX * vec4(p + to * 0.30, 1.0); v.xy += (UV * 2.0 - 1.0) * s; POSITION = PROJECTION_MATRIX * v;
}

void fragment() {
	float r = length(UV * 2.0 - 1.0); float a = max(0.0, 1.0 - r); a = a * a * a + 0.6 * exp(-r * r * 40.0);
	ALBEDO = v_c.rgb * a;
}

