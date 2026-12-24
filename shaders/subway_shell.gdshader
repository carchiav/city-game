// The glassy tube of a subway tunnel, seen through the ground. Drawn twice: the inner faces first, dark, then trains and platforms, then
// the outer faces, almost clear. TunnelView turns cull_back into cull_front for the inner faces.
shader_type spatial;
render_mode unshaded, blend_mix, depth_test_disabled, depth_draw_never, cull_back, fog_disabled, shadows_disabled;

uniform bool inside = false;
uniform float strength = 1.0;

// COLOR line color (linear), UV.y metres along the tunnel
void fragment() {
	float away = smoothstep(160.0, 620.0, -VERTEX.z); // from far away the tube fills with the color of its line
	float rim = 1.0 - clamp(dot(normalize(NORMAL), VIEW), 0.0, 1.0), px = fwidth(UV.y) + 0.0001;
	float d = abs(fract(UV.y / 8.0 + 0.5) - 0.5) * 8.0, rib = clamp((0.22 - d) / px + 0.5, 0.0, 1.0) * min(1.0, 0.44 / px); // concrete rings, evened out from far away
	if (inside) { ALBEDO = mix(vec3(0.010, 0.016, 0.030), COLOR.rgb, 0.10 + 0.16 * rib + 0.5 * away); ALPHA = 0.80 * strength; }
	else { ALBEDO = mix(COLOR.rgb, vec3(1.0), (0.25 + 0.30 * rib) * (1.0 - 0.75 * away)); ALPHA = clamp(0.07 + 0.70 * rim * rim * rim + 0.16 * rib + 0.66 * away, 0.0, 0.88) * strength; }
}