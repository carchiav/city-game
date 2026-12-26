shader_type spatial;
render_mode skip_vertex_transform, cull_back;
#include "res://shaders/far_car.gdshaderinc"
varying flat vec3 v_col; varying flat float v_glass;

void vertex() {
	vec3 p, d; bool on = far_car(MODEL_MATRIX, INSTANCE_CUSTOM, COLOR.a, p, d); vec3 to = CAMERA_POSITION_WORLD - p; float dist = length(to), px = dist * 2.0 / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y);
	// The mesh is a car: a body and a cabin (UV.x) with glass around it (UV.y). A truck is one box: its cabin covers all of it.
	bool truck = INSTANCE_CUSTOM.w > 7.0; vec3 form = VERTEX; if (truck && UV.x > 0.5) form.xz = sign(form.xz) * 0.5; v_glass = truck ? 0.0 : UV.y;
	// Never thinner than about a pixel, or far traffic would flicker instead of drive.
	float w = max(INSTANCE_CUSTOM.z, px * 1.5), l = max(INSTANCE_CUSTOM.w, px * 2.5); vec3 left = vec3(d.z, 0.0, -d.x); // left, up and forward make a right-handed set: the other way round every car is inside out and looks hollow
	vec3 v = p + left * form.x * w + d * form.z * l + vec3(0.0, 0.12 + (form.y + 0.5) * (truck ? 3.6 : 1.42), 0.0); v += to / dist * min(dist * 0.004, 7.0);
	if (!on) v = vec3(0.0, -9000.0, 0.0);
	VERTEX = (VIEW_MATRIX * vec4(v, 1.0)).xyz; NORMAL = normalize((VIEW_MATRIX * vec4(left * NORMAL.x + d * NORMAL.z + vec3(0.0, NORMAL.y, 0.0), 0.0)).xyz); v_col = COLOR.rgb;
}

void fragment() { ALBEDO = mix(mix(v_col, vec3(0.55, 0.58, 0.62), 0.03) /* roofs mirror a little sky; more than this makes every black car gray, and one sees where the driving cars end */, vec3(0.02, 0.024, 0.03), v_glass); ROUGHNESS = mix(0.45, 0.3, v_glass); SPECULAR = 0.4; }
