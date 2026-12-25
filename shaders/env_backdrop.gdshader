shader_type spatial;
render_mode cull_disabled, diffuse_lambert, specular_disabled, shadows_disabled;
// Land beyond the map edge: same ground, with painted woods instead of real trees.
#include "env_ground.gdshaderinc"

varying vec3 v_world;
varying vec3 v_normal;

void vertex() {
	v_world = VERTEX;
	v_normal = NORMAL;
}

void fragment() {
	vec3 n = normalize(v_normal);
	float out_by = max(max(-v_world.x, v_world.x - map_dims.x), max(-v_world.z, v_world.z - map_dims.x));
	float wood = gc_noise(v_world.xz * 0.0017 + 11.0) * 0.6 + gc_noise(v_world.xz * 0.0071) * 0.4 + (gc_noise(v_world.xz * 0.05) - 0.5) * 0.12;
	wood = smoothstep(0.50, 0.58, wood) * smoothstep(1.5, 6.0, v_world.y) * smoothstep(0.0, 120.0, out_by);
	wood *= 1.0 - env_region.x;      // no woods in dry country, the ground paints its own scrub
	vec3 col; float rough;
	ground_surface(v_world, n, 0.5, wood * 0.8, col, rough);
	float crowns = gc_noise(v_world.xz * 0.13) * 0.6 + gc_noise(v_world.xz * 0.31) * 0.4;
	col = mix(col, mix(vec3(0.018, 0.034, 0.012), vec3(0.060, 0.092, 0.026), crowns), wood * 0.9 * (1.0 - data_view));
	ALBEDO = col;
	ROUGHNESS = rough;
	NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
}