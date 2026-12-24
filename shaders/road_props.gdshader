shader_type spatial;
// Lamps, signals, signs and piers. COLOR.a picks the part, see RoadView.BuildPropMeshes.
global uniform float night;
global uniform float data_view;
global uniform float signal_time;
varying flat vec4 v_d;
varying float v_y;

void vertex() {
	v_d = INSTANCE_CUSTOM;
	v_y = VERTEX.y;
}

void fragment() {
	vec3 alb = COLOR.rgb; float a = COLOR.a; vec3 em = vec3(0.0); float rough = 0.45, metal = 0.0;
	if (a > 0.9) { metal = 0.3; }
	else if (a > 0.7) { em = vec3(1.0, 0.80, 0.52) * night * 9.0; alb = vec3(0.8); }
	else if (a > 0.3) {
		float g0 = v_d.z * 26.0, g = v_d.y > 0.5 ? 26.0 - g0 : g0; // the same timing as SignalPhase
		float t = mod(signal_time + v_d.x - (v_d.y > 0.5 ? g0 + 3.0 : 0.0), 32.0);
		int on = t < g ? 2 : (t < g + 2.5 ? 1 : 0);
		int lens = a > 0.55 ? 0 : (a > 0.45 ? 1 : 2);
		float lit = on == lens ? 1.0 : 0.0;
		em = COLOR.rgb * lit * mix(3.5, 5.0, night); alb = COLOR.rgb * mix(0.12, 0.6, lit); rough = 0.3;
	} else { rough = 0.92; }
	alb = mix(alb, vec3(0.72), 0.85 * data_view);
	ALBEDO = alb; ROUGHNESS = rough; METALLIC = metal; EMISSION = em * (1.0 - data_view);
}
