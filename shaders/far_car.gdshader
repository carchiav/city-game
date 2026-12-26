shader_type spatial;
render_mode skip_vertex_transform, cull_back;
#include "res://shaders/far_car.gdshaderinc"
varying flat vec3 v_col;

void vertex() {
	vec3 p, d; bool on = far_car(MODEL_MATRIX, INSTANCE_CUSTOM, COLOR.a, p, d); vec3 to = CAMERA_POSITION_WORLD - p; float dist = length(to), px = dist * 2.0 / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y);
	// Never thinner than about a pixel, or far traffic would flicker instead of drive.
	float w = max(INSTANCE_CUSTOM.z, px * 1.5), l = max(INSTANCE_CUSTOM.w, px * 2.5); vec3 side = vec3(-d.z, 0.0, d.x);
	vec3 v = p + side * VERTEX.x * w + d * VERTEX.z * l + vec3(0.0, VERTEX.y * (INSTANCE_CUSTOM.w > 7.0 ? 3.4 : 1.5), 0.0); v += to / dist * min(dist * 0.004, 7.0);
	if (!on) v = vec3(0.0, -9000.0, 0.0);
	VERTEX = (VIEW_MATRIX * vec4(v, 1.0)).xyz; NORMAL = normalize((VIEW_MATRIX * vec4(side * NORMAL.x + d * NORMAL.z + vec3(0.0, NORMAL.y, 0.0), 0.0)).xyz); v_col = COLOR.rgb;
}

void fragment() { ALBEDO = mix(v_col, vec3(0.55, 0.58, 0.62), 0.16); /* glass and roofs mirror some sky */ ROUGHNESS = 0.45; SPECULAR = 0.5; }