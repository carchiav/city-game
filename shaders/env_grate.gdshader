// The iron grate over the roots of a tree that stands in the pavement. UV: metres from the trunk, x away from the kerb, y along it.
shader_type spatial;
#include "env_tree.gdshaderinc"

varying flat vec2 v_fade;
varying flat float v_own;

void vertex() {
	v_fade = lod_fade(distance(MODEL_MATRIX[3].xyz, env_cam)); v_own = INSTANCE_CUSTOM.x;
	if (v_fade.y >= 1.0) { VERTEX = vec3(0.0); }
}

void fragment() {
	if (v_fade.y > 0.0 && env_dither(FRAGCOORD.xy) < v_fade.y) { discard; }
	vec2 a = abs(UV); float px = max(max(length(dFdx(UV)), length(dFdy(UV))), 0.001), r = length(UV), rim = 0.55 - max(a.x, a.y);
	// a frame, bars with a rib across them, and a ring around the hole; from farther away bars and gaps mix
	float bar = mix(smoothstep(0.013 + px, 0.013 - px, abs(fract(UV.y / 0.075) - 0.5) * 0.075 - 0.011), 0.62, smoothstep(0.012, 0.035, px));
	float iron = max(bar, max(smoothstep(0.05 + px, 0.05 - px, rim), max(smoothstep(0.02 + px, 0.02 - px, a.x), smoothstep(0.03 + px, 0.03 - px, abs(r - 0.27)))));
	float earth = smoothstep(0.25 + px, 0.25 - px, r); iron *= 1.0 - earth;
	vec3 c = mix(vec3(0.022, 0.018, 0.014), mix(vec3(0.115, 0.108, 0.100), vec3(0.150, 0.095, 0.062), v_own * 0.7), iron);
	c = mix(c, vec3(0.085, 0.060, 0.038) * (0.75 + 0.5 * env_dither(floor(UV * 60.0))), earth);
	ALBEDO = mix(c, vec3(0.60), 0.85 * data_view); ROUGHNESS = mix(0.95, 0.62, iron); SPECULAR = 0.35 * iron; AO = mix(0.55, 1.0, iron);
}
