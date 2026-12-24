shader_type spatial;
render_mode cull_back, skip_vertex_transform;
// A car so far away that its shape no longer shows: a painted box, never thinner than about a pixel. INSTANCE_CUSTOM: width, height, length, paint.
uniform vec4 paints[24];
varying flat vec3 v_col;

void vertex() {
	vec3 p = MODEL_MATRIX[3].xyz, x = MODEL_MATRIX[0].xyz, y = MODEL_MATRIX[1].xyz, z = MODEL_MATRIX[2].xyz, to = CAMERA_POSITION_WORLD - p; float d = length(to), px = d * 2.0 / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y);
	vec3 v = p + x * VERTEX.x * max(INSTANCE_CUSTOM.x, px * 1.5) + y * (VERTEX.y + 0.5) * INSTANCE_CUSTOM.y + z * VERTEX.z * max(INSTANCE_CUSTOM.z, px * 2.5) + to / d * min(d * 0.002, 4.0);
	VERTEX = (VIEW_MATRIX * vec4(v, 1.0)).xyz; NORMAL = normalize((VIEW_MATRIX * vec4(x * NORMAL.x + y * NORMAL.y + z * NORMAL.z, 0.0)).xyz); v_col = paints[int(INSTANCE_CUSTOM.w + 0.5)].rgb;
}

void fragment() { ALBEDO = mix(v_col, vec3(0.55, 0.58, 0.62), 0.16); /* glass and roofs mirror some sky */ ROUGHNESS = 0.45; SPECULAR = 0.5; }