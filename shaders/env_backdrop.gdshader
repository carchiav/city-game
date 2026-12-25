shader_type spatial;
render_mode cull_disabled, diffuse_lambert, specular_disabled;
// Land beyond the strip around the map: the same ground in the same light, with painted woods instead of real trees.
#include "env_ground.gdshaderinc"
#include "env_woods.gdshaderinc"

varying vec3 v_world;
varying vec3 v_normal;
varying float v_hollow;

void vertex() {
	v_world = VERTEX;
	v_normal = NORMAL;
	v_hollow = COLOR.r;
	VERTEX.y -= 14.0 * COLOR.g;         // the hem behind the last patches keeps the colour of the ground it hangs from
}

void fragment() {
	vec3 n = normalize(v_normal);
	vec3 col; float rough, ao = 1.0;
	vec2 wood = wood_here(v_world.xz);
	ground_surface(v_world, n, v_hollow, wood.x * 0.5, col, rough);
	wood_paint(v_world, wood, n, col, rough, ao);
	ALBEDO = col;
	ROUGHNESS = rough;
	SPECULAR = 0.25;                    // as on the map (env_terrain), or the sky makes one side paler
	AO = (1.0 - 0.22 * wood.x) * mix(1.0, 0.72, v_hollow) * ao;
	NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
}
