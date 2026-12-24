shader_type spatial;
render_mode cull_back, diffuse_lambert, specular_disabled;
#include "env_ground.gdshaderinc"

uniform sampler2DArray height_tex : filter_nearest, repeat_disable;
uniform sampler2DArray shape_tex : filter_linear, repeat_disable;   // RG normal, B cavity, A tree cover
uniform float lod_range[6];
uniform sampler2D overlay_tex : source_color, filter_linear, repeat_disable;
uniform float overlay_strength = 0.0;
uniform float grid_strength = 0.0;
uniform vec2 grid_center;
uniform float grid_radius = 200.0;

varying vec3 v_world;

float height_at(ivec2 i) {
	i = clamp(i, ivec2(0), ivec2(2048));
	ivec2 t = min(i >> 7, ivec2(15));
	return texelFetch(height_tex, ivec3(i - t * 128 + 1, t.y * 16 + t.x), 0).r;
}

void vertex() {
	float cell = MODEL_MATRIX[0].x;               // quad size of this patch in metres
	vec2 xz = MODEL_MATRIX[3].xz + VERTEX.xz * cell;
	ivec2 i = ivec2(round(xz * 0.25)), q = ivec2(round(VERTEX.xz));
	int s = int(cell * 0.25 + 0.5);
	float h = height_at(i);
	// near the end of its range a patch slides onto the shape of the next coarser one
	int lod = int(log2(float(s)) + 0.5);
	float d = distance(vec3(xz.x, h, xz.y), env_cam);
	float m = clamp((d / lod_range[lod] - 0.74) / 0.22, 0.0, 1.0);
	bvec2 odd = equal(q & ivec2(1), ivec2(1));
	if (m > 0.0 && (odd.x || odd.y)) {
		ivec2 e = odd.x && odd.y ? ivec2(s, -s) : odd.x ? ivec2(s, 0) : ivec2(0, s);
		h = mix(h, 0.5 * (height_at(i + e) + height_at(i - e)), m);
	}
	v_world = vec3(xz.x, h + VERTEX.y * cell, xz.y);
	VERTEX.y = v_world.y;                          // patches are only moved and scaled in x and z
	NORMAL = vec3(0.0, 1.0, 0.0);
	// far away the ground steps back a little in depth, so roads and houses never sink into a coarser patch
	if (PROJECTION_MATRIX[3][3] == 0.0) {
		vec4 v = VIEW_MATRIX * vec4(v_world, 1.0);
		POSITION = PROJECTION_MATRIX * v;
		vec4 b = PROJECTION_MATRIX * vec4(v.xy, v.z - smoothstep(350.0, 1400.0, d) * d * 0.004, 1.0);
		POSITION.z = b.z / b.w * POSITION.w;
	}
}

void fragment() {
	vec4 sh = texture(shape_tex, env_tile_uv(v_world.xz));
	vec2 e = sh.rg * 2.0 - 1.0; e *= abs(e);
	vec3 n = vec3(e.x, sqrt(max(1.0 - dot(e, e), 0.01)), e.y);
	vec3 col; float rough;
	ground_surface(v_world, n, sh.b, sh.a, col, rough);
	if (overlay_strength > 0.0) {
		vec4 o = texture(overlay_tex, v_world.xz / 8192.0);
		col = mix(col, o.rgb, o.a * overlay_strength);
	}
	if (grid_strength > 0.0) {
		float r = distance(v_world.xz, grid_center);
		if (r < grid_radius) {
			vec2 g = v_world.xz / 8.0, w = max(fwidth(g), vec2(1e-5)), a = abs(fract(g - 0.5) - 0.5);
			vec2 l = 1.0 - smoothstep(w * 0.3 + 0.004, w * 1.1 + 0.010, a);
			float line = max(l.x, l.y) * clamp(0.35 / max(w.x, w.y), 0.0, 1.0) * (1.0 - smoothstep(0.45, 1.0, r / grid_radius));
			col = mix(col, vec3(0.95), line * 0.50 * grid_strength);
			EMISSION = vec3(0.10, 0.12, 0.14) * line * grid_strength * night;
		}
	}
	ALBEDO = col;
	ROUGHNESS = rough;
	SPECULAR = 0.25;
	AO = (1.0 - 0.28 * sh.a) * mix(1.0, 0.72, sh.b);
	NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
}