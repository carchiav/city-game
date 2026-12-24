// Plots drawn on the ground. UV.x is the distance to the plot's edge in metres, COLOR the zone colour.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
uniform float fade = 1.0;
global uniform float map_view; // the web map is pale: darker lines there
void fragment() {
	float w = fwidth(UV.x) + 0.0001;
	float line = 1.0 - smoothstep(0.10, 0.10 + w * 1.3, UV.x);
	line *= clamp(0.35 / w, 0.0, 1.0);
	ALBEDO = mix(COLOR.rgb, mix(vec3(1.0), vec3(0.28, 0.38, 0.50), map_view), line * mix(0.55, 0.9, map_view));
	ALPHA = clamp(COLOR.a + line * 0.45, 0.0, 1.0) * fade;
}
