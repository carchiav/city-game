shader_type spatial;
render_mode cull_back, diffuse_lambert, specular_disabled;
#include "env_ground.gdshaderinc"
#include "env_woods.gdshaderinc"
#include "env_terrain_shape.gdshaderinc"
#include "dis_scar.gdshaderinc"

uniform sampler2DArray shape_tex : filter_linear, repeat_disable;   // RG normal, B cavity, A tree cover
uniform sampler2D overlay_tex : source_color, filter_linear, repeat_disable;
uniform float overlay_strength = 0.0;
uniform float wood_holes = 0.0;      // 1: some land inside the square is not the city's
uniform float grid_strength = 0.0;
uniform vec2 grid_center;
uniform float grid_radius = 200.0;

void fragment() {
	vec4 sh = texture(shape_tex, env_tile_uv(v_world.xz));
	vec2 e = sh.rg * 2.0 - 1.0; e *= abs(e);
	vec3 n = vec3(e.x, sqrt(max(1.0 - dot(e, e), 0.01)), e.y);
	vec3 col; float rough, ao = 1.0;
	bool beyond = v_world.xz != clamp(v_world.xz, vec2(0.0), vec2(map_dims.x));      // the strip around the square: seen, not built on
	vec2 wood = beyond || wood_holes > 0.5 ? wood_here(v_world.xz) : vec2(0.0);
	ground_surface(v_world, n, sh.b, max(sh.a, wood.x * 0.5), col, rough);
	wood_paint(v_world, wood, n, col, rough, ao);
	vec2 sc = scar_here(v_world.xz);
	if (sc.x + sc.y > 0.004) {
		float k = scar_noise(v_world.xz * 0.11) * 0.6 + scar_noise(v_world.xz * 0.55) * 0.4, a = smoothstep(0.10, 0.62, sc.x + (k - 0.5) * 0.55 * smoothstep(0.0, 0.3, sc.x));
		col = mix(col, mix(vec3(0.030, 0.027, 0.025), vec3(0.115, 0.105, 0.095), k), a * 0.93); EMISSION = vec3(1.0, 0.20, 0.02) * sc.y * sc.y * smoothstep(0.30, 1.0, scar_noise(v_world.xz * 0.31 + 7.0) * 0.6 + k * 0.4) * mix(0.30, 0.45, night);
	}
	if (overlay_strength > 0.0 && !beyond) {
		vec4 o = texture(overlay_tex, v_world.xz / map_dims.x);
		col = mix(col, o.rgb, o.a * overlay_strength);
	}
	if (grid_strength > 0.0 && !beyond) {
		float r = distance(v_world.xz, grid_center);
		if (r < grid_radius) {
			vec2 g = v_world.xz / 8.0, w = max(fwidth(g), vec2(1e-5)), a = abs(fract(g - 0.5) - 0.5);
			vec2 l = 1.0 - smoothstep(w * 0.3 + 0.004, w * 1.1 + 0.010, a);
			float line = max(l.x, l.y) * clamp(0.35 / max(w.x, w.y), 0.0, 1.0) * (1.0 - smoothstep(0.45, 1.0, r / grid_radius));
			col = mix(col, vec3(0.95), line * 0.50 * grid_strength);
			EMISSION += vec3(0.10, 0.12, 0.14) * line * grid_strength * night;
		}
	}
	ALBEDO = col;
	ROUGHNESS = rough;
	SPECULAR = 0.25;
	AO = (1.0 - 0.28 * sh.a) * mix(1.0, 0.72, sh.b) * ao;
	NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
}