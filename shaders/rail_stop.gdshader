// Bus and streetcar stops. COLOR.rgb is the colour, COLOR.a the part: 1 paint and concrete, 0.8 lamp, 0.6 line colour, 0.4 lit panel, 0.2 metal.
// INSTANCE_CUSTOM: line colour index, bend of the kerb (1 / radius), how much of the detail shows, free.
shader_type spatial;
render_mode cull_back;
global uniform float night;
global uniform float data_view;
uniform vec4 paints[8];
uniform float reach = 500.0;
varying flat vec3 v_paint;

void vertex() {
	v_paint = paints[int(INSTANCE_CUSTOM.x + 0.5) & 7].rgb;
	VERTEX.x += 0.5 * INSTANCE_CUSTOM.y * VERTEX.z * VERTEX.z;
	VERTEX *= 1.0 - smoothstep(0.94, 1.0, distance(MODEL_MATRIX[3].xyz, CAMERA_POSITION_WORLD) / reach);
}

void fragment() {
	vec3 alb = COLOR.rgb, em = vec3(0.0); float a = COLOR.a, rough = 0.85, metal = 0.0;
	if (a < 0.3) { rough = 0.4; metal = 0.6; }
	else if (a < 0.5) { em = alb * night * 1.5; rough = 0.3; }
	else if (a < 0.7) { alb = v_paint; em = alb * night * 0.35; rough = 0.4; }
	else if (a < 0.9) { em = vec3(1.0, 0.86, 0.64) * night * 5.0; }
	alb = mix(alb, vec3(0.72), 0.85 * data_view);
	ALBEDO = alb; ROUGHNESS = rough; METALLIC = metal * (1.0 - data_view); EMISSION = em * (1.0 - data_view);
}