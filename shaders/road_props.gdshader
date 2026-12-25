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
	float mine = abs(INSTANCE_CUSTOM.w); if ((COLOR.a > 0.93 && COLOR.a < 0.97 || COLOR.a > 0.27 && COLOR.a < 0.39) && mine < 0.5) VERTEX = vec3(0.0, -50.0, 0.0);
}

void fragment() {
	vec3 alb = COLOR.rgb; float a = COLOR.a; vec3 em = vec3(0.0); float rough = 0.45, metal = 0.0;
	if (a > 0.9) { metal = 0.3; }
	else if (a > 0.7) { em = vec3(1.0, 0.80, 0.52) * night * 9.0; alb = vec3(0.8); }
	else if (a > 0.27) {
		// The same round as SignalPhase.Lamp: it begins with the green of this very lamp, then yellow 3; the arrow comes just before the green, or together with it.
		float cycle = max(v_d.y, 20.0), len = v_d.z, mine = v_d.w;
		float t = mod(signal_time + v_d.x, cycle);
		int on = t < len ? 2 : (t < len + 3.0 ? 1 : 0), lens;
		if (v_d.y < 0.0) on = int(v_d.x + 0.5); // a crosswalk with a button, see RoadView.Blink
		if (a < 0.395) { lens = a > 0.36 ? 0 : (a > 0.32 ? 1 : 2); if (mine > 0.0) { float u = t - cycle + mine; on = u < 0.0 ? 0 : (u < mine - 1.5 ? 2 : 1); } }
		else lens = a > 0.55 ? 0 : (a > 0.45 ? 1 : 2);
		float lit = on == lens ? 1.0 : 0.0;
		em = COLOR.rgb * lit * mix(3.5, 5.0, night); alb = COLOR.rgb * mix(0.12, 0.6, lit); rough = 0.3;
	} else { rough = 0.92; }
	alb = mix(alb, vec3(0.72), 0.85 * data_view);
	ALBEDO = alb; ROUGHNESS = rough; METALLIC = metal; EMISSION = em * (1.0 - data_view);
}
