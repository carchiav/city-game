shader_type spatial;
render_mode cull_back, ambient_light_disabled, specular_disabled, fog_disabled;
// The ground of the web map: pale land with soft hills, woods faintly green, flat blue water wherever the land is below zero.
#include "env_common.gdshaderinc"
#include "env_terrain_shape.gdshaderinc"
#include "map_common.gdshaderinc"
#include "env_real.gdshaderinc"

uniform sampler2D map_land_tex : filter_linear, repeat_disable; // R light on the hills (0.5 is level ground), G woods, B 1 dry land, 0 water, 0.5 near a shore; one texel every 8 m
uniform sampler2D overlay_tex : source_color, filter_linear, repeat_disable;
uniform float overlay_strength = 0.0;
uniform float grid_strength = 0.0;
uniform vec2 grid_center;
uniform float grid_radius = 200.0;

void fragment() {
	vec3 t = texture(map_land_tex, v_world.xz / map_dims.x).rgb; float lit = t.r * 2.0 - 1.0, wet = 1.0 - step(0.5, t.b);
	vec2 p = v_world.xz * 0.25, f = fract(p); float per = max(fwidth(p.x), fwidth(p.y));
	if (t.b > 0.01 && t.b < 0.99) {
		// The shore comes from the finest heights, so it keeps its shape however far away it is.
		ivec2 i = ivec2(floor(p)); vec4 q = vec4(height_at(i), height_at(i + ivec2(1, 0)), height_at(i + ivec2(0, 1)), height_at(i + ivec2(1, 1)));
		vec2 u = mix(q.xz, q.yw, f.x); float h = mix(u.x, u.y, f.y), steep = length(vec2(mix(q.y - q.x, q.w - q.z, f.y), u.y - u.x));
		wet = clamp(0.5 - h / max(steep * per, 0.001), 0.0, 1.0);
	}
	vec3 c = mix(map_rgb(0xF5F3EF), map_rgb(0xDCEBD2), smoothstep(0.12, 0.45, t.g) * 0.85);
	vec2 real = real_here(v_world.xz, 0.0); c = mix(mix(c, map_rgb(0xCFE8C0), real.x), map_rgb(0xF6EBC4), real.y);
	c = lit < 0.0 ? mix(c, c * map_rgb(0xDAD7D1), min(-lit * 1.2, 1.0)) : mix(c, vec3(1.0), min(lit, 1.0) * 0.45);
	c = mix(c, map_rgb(0xAFD9F2), wet);
	if (overlay_strength > 0.0) { vec4 o = texture(overlay_tex, v_world.xz / map_dims.x); c = mix(c, o.rgb, o.a * overlay_strength * 0.8); }
	if (grid_strength > 0.0) {
		float r = distance(v_world.xz, grid_center);
		if (r < grid_radius) {
			vec2 g = v_world.xz / 8.0, w = max(fwidth(g), vec2(1e-5)), a = abs(fract(g - 0.5) - 0.5), l = 1.0 - smoothstep(w * 0.3 + 0.004, w * 1.1 + 0.010, a);
			c = mix(c, map_rgb(0x9FB4C8), max(l.x, l.y) * clamp(0.35 / max(w.x, w.y), 0.0, 1.0) * (1.0 - smoothstep(0.45, 1.0, r / grid_radius)) * 0.7 * grid_strength);
		}
	}
	c = map_haze(c, distance(v_world, env_cam));
	ALBEDO = c * MAP_SHADE; EMISSION = c * (1.0 - MAP_SHADE);
}