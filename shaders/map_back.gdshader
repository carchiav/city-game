shader_type spatial;
render_mode cull_disabled, ambient_light_disabled, specular_disabled, fog_disabled, shadows_disabled;
// Land and sea beyond the edge of the map, in the colours of the web map.
#include "env_common.gdshaderinc"
#include "map_common.gdshaderinc"

varying vec3 v_world;
varying vec3 v_normal;

void vertex() { v_world = VERTEX; v_normal = NORMAL; }

void fragment() {
	float wet = clamp(0.5 - v_world.y / max(fwidth(v_world.y), 0.0001), 0.0, 1.0), lit = dot(normalize(v_normal), vec3(-0.44, 0.0, -0.53));
	vec3 c = map_rgb(0xF1EFEB); c = lit < 0.0 ? mix(c, c * map_rgb(0xD5D1CA), min(-lit * 1.5, 1.0)) : mix(c, vec3(1.0), min(lit, 1.0) * 0.45);
	c = map_haze(mix(c, map_rgb(0xAFD9F2), wet), distance(v_world, env_cam));
	ALBEDO = c * MAP_SHADE; EMISSION = c * (1.0 - MAP_SHADE);
}