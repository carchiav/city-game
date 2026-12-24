// Tracks, platforms and trains of the subway, seen through the ground. Depth is moved towards the camera, so they lie in front of the
// whole city and still hide each other the right way round.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_always, cull_back, fog_disabled, shadows_disabled;

uniform bool car = false; // a train: the color of the line comes with each car
varying vec3 v_at;
varying vec3 v_up;
varying vec3 v_paint;

void vertex() { v_at = VERTEX; v_up = NORMAL; v_paint = car ? INSTANCE_CUSTOM.rgb : COLOR.rgb; }

void fragment() {
	vec3 n = normalize(v_up), c = v_paint; float light = 0.62 + 0.38 * n.y + 0.10 * abs(n.x);
	if (car) {
		float px = fwidth(v_at.y) + 0.0001, side = 1.0 - smoothstep(0.55, 0.75, abs(n.y)), band = clamp((0.48 - abs(v_at.y - 2.2)) / px + 0.5, 0.0, 1.0) * side;
		c = mix(mix(c, vec3(0.80, 0.83, 0.86), 0.62), c * 1.15, clamp((0.42 - abs(v_at.y - 1.2)) / px + 0.5, 0.0, 1.0) * side); c = mix(c, vec3(1.0, 0.86, 0.55), band * 0.9); c = mix(c, vec3(0.05), step(v_at.y, 0.6)); light = mix(light, 1.0, band);
	}
	ALBEDO = c * light; ALPHA = 1.0; DEPTH = min(FRAGCOORD.z * 20.0, 1.0);
}