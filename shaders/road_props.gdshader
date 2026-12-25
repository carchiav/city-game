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
	// The left-turn head is only there when the junction gives an arrow to this side.
	float l0 = floor(INSTANCE_CUSTOM.w / 32.0 + 0.001), l1 = INSTANCE_CUSTOM.w - l0 * 32.0, mine = INSTANCE_CUSTOM.z > 0.0 ? l0 : l1; if ((COLOR.a > 0.93 && COLOR.a < 0.97 || COLOR.a > 0.27 && COLOR.a < 0.39) && mine < 0.5) VERTEX = vec3(0.0, -50.0, 0.0);
}

void fragment() {
	vec3 alb = COLOR.rgb; float a = COLOR.a; vec3 em = vec3(0.0); float rough = 0.45, metal = 0.0;
	if (a > 0.9) { metal = 0.3; }
	else if (a > 0.7) { em = vec3(1.0, 0.80, 0.52) * night * 9.0; alb = vec3(0.8); }
	else if (a > 0.27) {
		// The same round as SignalPhase: arrow, green, yellow 3, red 1, then the other road.
		float cycle = max(v_d.y, 20.0), g0 = abs(v_d.z), l0 = floor(v_d.w / 32.0 + 0.001), l1 = v_d.w - l0 * 32.0; bool side = v_d.z < 0.0; float g1 = cycle - l0 - l1 - 8.0 - g0;
		float start = side ? l0 + g0 + 4.0 + l1 : l0, len = side ? g1 : g0, mine = side ? l1 : l0, t = mod(signal_time + v_d.x, cycle) - start;
		int on = t < 0.0 ? 0 : (t < len ? 2 : (t < len + 3.0 ? 1 : 0)), lens;
		if (v_d.y < 0.0) on = int(v_d.x + 0.5); // a crosswalk with a button, see RoadView.Blink
		if (a < 0.395) { lens = a > 0.36 ? 0 : (a > 0.32 ? 1 : 2); float u = t + mine; on = u < 0.0 || u >= mine ? 0 : (u < mine - 1.5 ? 2 : 1); }
		else lens = a > 0.55 ? 0 : (a > 0.45 ? 1 : 2);
		float lit = on == lens ? 1.0 : 0.0;
		em = COLOR.rgb * lit * mix(3.5, 5.0, night); alb = COLOR.rgb * mix(0.12, 0.6, lit); rough = 0.3;
	} else { rough = 0.92; }
	alb = mix(alb, vec3(0.72), 0.85 * data_view);
	ALBEDO = alb; ROUGHNESS = rough; METALLIC = metal; EMISSION = em * (1.0 - data_view);
}
